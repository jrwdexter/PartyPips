using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace PartyPips.Data;

/// <summary>Minimal FFLogs v2 GraphQL client that uses the client credentials flow.</summary>
public sealed class FFLogsClient : IDisposable
{
    private const string TokenUrl = "https://www.fflogs.com/oauth/token";
    private const string ApiUrl = "https://www.fflogs.com/api/v2/client";

    private readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(20) };
    private readonly SemaphoreSlim tokenLock = new(1, 1);
    private readonly Func<(string Id, string Secret)> credentials;

    private string? token;
    private DateTime tokenExpiresUtc;
    private string tokenOwner = string.Empty;

    public FFLogsClient(Func<(string Id, string Secret)> credentials)
    {
        this.credentials = credentials;
        this.http.DefaultRequestHeaders.UserAgent.ParseAdd("PartyPips-DalamudPlugin/0.1");
    }

    public bool HasCredentials
    {
        get
        {
            var (id, secret) = this.credentials();
            return !string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(secret);
        }
    }

    public void ResetToken() => this.token = null;

    private async Task<string> GetTokenAsync(CancellationToken ct)
    {
        var (id, secret) = this.credentials();
        if (this.token != null && this.tokenOwner == id && DateTime.UtcNow < this.tokenExpiresUtc)
            return this.token;

        await this.tokenLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (this.token != null && this.tokenOwner == id && DateTime.UtcNow < this.tokenExpiresUtc)
                return this.token;

            using var req = new HttpRequestMessage(HttpMethod.Post, TokenUrl);
            req.Headers.Authorization = new AuthenticationHeaderValue(
                "Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{id.Trim()}:{secret.Trim()}")));
            req.Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["grant_type"] = "client_credentials" });

            using var resp = await this.http.SendAsync(req, ct).ConfigureAwait(false);
            var body = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
                throw new FFLogsException($"FFLogs sign-in failed ({(int)resp.StatusCode}). Check the client ID and secret.");

            var json = JsonNode.Parse(body)!;
            this.token = json["access_token"]!.GetValue<string>();
            var expiresIn = json["expires_in"]?.GetValue<long>() ?? 3600;
            this.tokenExpiresUtc = DateTime.UtcNow.AddSeconds(Math.Max(60, expiresIn - 300));
            this.tokenOwner = id;
            return this.token;
        }
        finally
        {
            this.tokenLock.Release();
        }
    }

    private async Task<JsonNode> QueryAsync(string query, JsonObject? variables, CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            var tok = await this.GetTokenAsync(ct).ConfigureAwait(false);
            using var req = new HttpRequestMessage(HttpMethod.Post, ApiUrl);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tok);
            var payload = new JsonObject { ["query"] = query, ["variables"] = variables ?? new JsonObject() };
            req.Content = new StringContent(payload.ToJsonString(), Encoding.UTF8, "application/json");

            using var resp = await this.http.SendAsync(req, ct).ConfigureAwait(false);
            var body = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);

            if (resp.StatusCode == System.Net.HttpStatusCode.Unauthorized && attempt == 0)
            {
                this.ResetToken();
                continue;
            }

            if ((int)resp.StatusCode == 429)
                throw new FFLogsException("FFLogs rate limit reached. Try again later.");
            if (!resp.IsSuccessStatusCode)
                throw new FFLogsException($"FFLogs returned HTTP {(int)resp.StatusCode}.");

            var json = JsonNode.Parse(body) ?? throw new FFLogsException("Empty FFLogs response.");
            if (json["errors"] is JsonArray errors && errors.Count > 0)
                throw new FFLogsException(errors[0]?["message"]?.GetValue<string>() ?? "FFLogs GraphQL error.");
            return json["data"] ?? throw new FFLogsException("FFLogs response has no data.");
        }
    }

    public async Task<IReadOnlyList<ZoneInfo>> GetZonesAsync(CancellationToken ct)
    {
        const string full = "query { worldData { zones { id name frozen expansion { id name } difficulties { id name } encounters { id name } } } }";
        const string basic = "query { worldData { zones { id name frozen encounters { id name } } } }";

        JsonNode data;
        try
        {
            data = await this.QueryAsync(full, null, ct).ConfigureAwait(false);
        }
        catch (FFLogsException ex)
        {
            // Older or changed schema: load without expansion and difficulty data.
            Services.Log.Warning($"FFLogs zone query with expansions failed ({ex.Message}). Using the basic query.");
            data = await this.QueryAsync(basic, null, ct).ConfigureAwait(false);
        }

        var list = new List<ZoneInfo>();
        if (data["worldData"]?["zones"] is not JsonArray zones)
            return list;

        foreach (var z in zones)
        {
            if (z == null) continue;
            var zid = z["id"]!.GetValue<int>();
            var zname = z["name"]?.GetValue<string>() ?? $"Zone {zid}";
            var frozen = z["frozen"]?.GetValue<bool>() ?? false;
            var encs = new List<EncounterInfo>();
            if (z["encounters"] is JsonArray ea)
            {
                foreach (var e in ea)
                {
                    if (e == null) continue;
                    encs.Add(new EncounterInfo(e["id"]!.GetValue<int>(), e["name"]?.GetValue<string>() ?? "?", zid, zname, frozen));
                }
            }

            List<int>? difficulties = null;
            if (z["difficulties"] is JsonArray da)
            {
                difficulties = new List<int>();
                foreach (var d in da)
                {
                    if (d?["id"] != null)
                        difficulties.Add(d["id"]!.GetValue<int>());
                }
            }

            list.Add(new ZoneInfo(zid, zname, frozen, encs)
            {
                ExpansionId = z["expansion"]?["id"]?.GetValue<int>() ?? 0,
                Expansion = z["expansion"]?["name"]?.GetValue<string>() ?? "Unknown",
                Difficulties = difficulties,
            });
        }

        return list;
    }

    /// <summary>Gets a character's zone rankings. A null zone means the FFLogs default (the latest raid tier).</summary>
    private bool lodestoneFieldWorks = true;

    public async Task<PlayerScores> GetCharacterAsync(CharacterRef c, int? zoneId, RankMetric metric, CancellationToken ct)
    {
        try
        {
            return await this.GetCharacterCoreAsync(c, zoneId, metric, this.lodestoneFieldWorks, ct).ConfigureAwait(false);
        }
        catch (FFLogsException ex) when (this.lodestoneFieldWorks && ex.Message.Contains("lodestone", StringComparison.OrdinalIgnoreCase))
        {
            // The schema does not have the field: stop asking for it. Tomestone links then fall back to FFLogs.
            Services.Log.Warning($"FFLogs rejected lodestoneID ({ex.Message}). Tomestone links will open FFLogs.");
            this.lodestoneFieldWorks = false;
            return await this.GetCharacterCoreAsync(c, zoneId, metric, false, ct).ConfigureAwait(false);
        }
    }

    private async Task<PlayerScores> GetCharacterCoreAsync(CharacterRef c, int? zoneId, RankMetric metric, bool withLodestone, CancellationToken ct)
    {
        var zoneArg = zoneId.HasValue ? "zoneID: $zone, " : string.Empty;
        var zoneVar = zoneId.HasValue ? ", $zone: Int" : string.Empty;
        var q = $$"""
            query($name: String!, $server: String!, $region: String!{{zoneVar}}) {
              characterData {
                character(name: $name, serverSlug: $server, serverRegion: $region) {
                  id
                  {{(withLodestone ? "lodestoneID" : string.Empty)}}
                  hidden
                  zoneRankings({{zoneArg}}metric: {{metric}})
                }
              }
            }
            """;
        var vars = new JsonObject { ["name"] = c.Name, ["server"] = c.ServerSlug, ["region"] = c.Region };
        if (zoneId.HasValue)
            vars["zone"] = zoneId.Value;

        var data = await this.QueryAsync(q, vars, ct).ConfigureAwait(false);
        var ch = data["characterData"]?["character"];
        if (ch == null)
            return new PlayerScores { State = LoadState.NotFound, Character = c, ZoneId = zoneId, Message = "No FFLogs character found." };

        long? lodestoneId = Num(ch["lodestoneID"]) is { } lid && lid > 0 ? (long)lid : null;

        if (ch["hidden"]?.GetValue<bool>() == true)
            return new PlayerScores { State = LoadState.Hidden, Character = c, LodestoneId = lodestoneId, ZoneId = zoneId, Message = "This character's logs are hidden." };

        var zr = ch["zoneRankings"];
        if (zr is JsonValue v && v.TryGetValue<string>(out var s))
            zr = JsonNode.Parse(s); // Some clients deliver the JSON scalar as a string.
        if (zr == null)
            return new PlayerScores { State = LoadState.NoLogs, Character = c, LodestoneId = lodestoneId, ZoneId = zoneId };
        if (zr["error"] != null)
            return new PlayerScores { State = LoadState.Error, Character = c, LodestoneId = lodestoneId, ZoneId = zoneId, Message = zr["error"]!.ToString() };

        var encounters = new List<EncounterScore>();
        if (zr["rankings"] is JsonArray ranks)
        {
            foreach (var r in ranks)
            {
                if (r == null) continue;
                encounters.Add(new EncounterScore
                {
                    EncounterId = r["encounter"]?["id"]?.GetValue<int>() ?? 0,
                    Name = r["encounter"]?["name"]?.GetValue<string>() ?? "?",
                    Best = Num(r["rankPercent"]),
                    Median = Num(r["medianPercent"]),
                    Kills = (int)(Num(r["totalKills"]) ?? 0),
                    Spec = r["bestSpec"]?.GetValue<string>() ?? r["spec"]?.GetValue<string>(),
                });
            }
        }

        var any = encounters.Exists(e => e.Kills > 0 || e.Best.HasValue);
        return new PlayerScores
        {
            State = any ? LoadState.Ready : LoadState.NoLogs,
            Character = c,
            LodestoneId = lodestoneId,
            ZoneId = (int?)Num(zr["zone"]) ?? zoneId,
            ZoneBestAverage = Num(zr["bestPerformanceAverage"]),
            ZoneMedianAverage = Num(zr["medianPerformanceAverage"]),
            Encounters = encounters,
        };
    }

    private static double? Num(JsonNode? n)
    {
        if (n is not JsonValue v) return null;
        if (v.TryGetValue<double>(out var d)) return d;
        if (v.TryGetValue<long>(out var l)) return l;
        if (v.TryGetValue<int>(out var i)) return i;
        return null;
    }

    public void Dispose()
    {
        this.http.Dispose();
        this.tokenLock.Dispose();
    }
}

public sealed class FFLogsException(string message) : Exception(message);
