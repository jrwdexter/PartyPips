using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace PartyPips.Data;

/// <summary>Caches FFLogs results per character and zone, and fetches them in the background.</summary>
public sealed class ScoreService : IDisposable
{
    private readonly Configuration config;
    private readonly FFLogsClient client;
    private readonly ConcurrentDictionary<(string Name, string Server, string Region, int Encounter, RankMetric Metric), PlayerScores> cache = new();
    private readonly ConcurrentDictionary<(string, string, string, int, RankMetric), byte> inFlight = new();
    private readonly SemaphoreSlim gate = new(3, 3);
    private readonly CancellationTokenSource cts = new();

    /// <summary>Cancelled when the plugin unloads. Background work started by the UI uses it.</summary>
    public CancellationToken Token => this.cts.Token;

    private Task? zoneTask;
    private DateTime zoneRetryUtc = DateTime.MinValue;

    private readonly ISet<string> ultimateNames;

    public ScoreService(Configuration config, ISet<string> ultimateNames)
    {
        this.config = config;
        this.ultimateNames = ultimateNames;
        this.client = new FFLogsClient(() => (config.FFLogsClientId, config.FFLogsClientSecret));
    }

    public IReadOnlyList<ZoneInfo> Zones { get; private set; } = Array.Empty<ZoneInfo>();
    public string? ZoneError { get; private set; }
    public bool HasCredentials => this.client.HasCredentials;

    /// <summary>Loads the FFLogs zone and encounter list once. Used to map a duty to an encounter.</summary>
    public void EnsureZones()
    {
        if (this.Zones.Count > 0 || !this.HasCredentials || this.zoneTask is { IsCompleted: false })
            return;
        if (this.ZoneError != null && DateTime.UtcNow < this.zoneRetryUtc)
            return; // Do not retry each frame. CredentialsChanged() resets this.

        this.zoneTask = Task.Run(async () =>
        {
            try
            {
                this.Zones = DutyCatalog.Classify(await this.client.GetZonesAsync(this.cts.Token).ConfigureAwait(false), this.ultimateNames);
                this.ZoneError = null;
                Services.Log.Debug($"Loaded {this.Zones.Count} FFLogs zones.");
            }
            catch (Exception ex)
            {
                this.ZoneError = ex.Message;
                this.zoneRetryUtc = DateTime.UtcNow.AddMinutes(2);
                Services.Log.Warning(ex, "Could not load the FFLogs zone list.");
            }
        });
    }

    public void CredentialsChanged()
    {
        this.client.ResetToken();
        this.ZoneError = null;
        this.zoneTask = null;
        this.ClearCache();
    }

    public void ClearCache() => this.cache.Clear();

    public void Invalidate(CharacterRef c)
    {
        foreach (var k in this.cache.Keys.Where(k => k.Name == c.Name && k.Server == c.ServerSlug))
            this.cache.TryRemove(k, out _);
    }

    public async Task<string> TestConnectionAsync()
    {
        this.CredentialsChanged();
        try
        {
            var zones = DutyCatalog.Classify(await this.client.GetZonesAsync(this.cts.Token).ConfigureAwait(false), this.ultimateNames);
            this.Zones = zones;
            var endGame = zones.Count(z => z.Category != DutyCategory.Excluded);
            return $"Connected. {zones.Count} FFLogs zones loaded, {endGame} of them end-game.";
        }
        catch (Exception ex)
        {
            return $"Failed: {ex.Message}";
        }
    }

    /// <summary>Returns the cached scores, or a Loading result and starts a fetch. Call from the draw thread.</summary>
    public PlayerScores Get(CharacterRef c, int encounterId, int? difficulty = null)
    {
        if (!this.HasCredentials)
            return new PlayerScores { State = LoadState.NoCredentials, Character = c, Message = "Set your FFLogs API client in /pips." };

        var metric = this.config.Metric;
        var key = (c.Name, c.ServerSlug, c.Region, encounterId, metric);
        if (this.cache.TryGetValue(key, out var hit) && !this.IsStale(hit))
            return hit;

        if (this.inFlight.TryAdd(key, 0))
            _ = this.FetchAsync(c, encounterId, difficulty, metric, key);

        return hit ?? PlayerScores.Loading(c);
    }

    private bool IsStale(PlayerScores s)
    {
        var ttl = s.State is LoadState.Error ? TimeSpan.FromMinutes(2) : TimeSpan.FromMinutes(Math.Max(1, this.config.CacheMinutes));
        return DateTime.UtcNow - s.FetchedAtUtc > ttl;
    }

    private async Task FetchAsync(CharacterRef c, int encounterId, int? difficulty, RankMetric metric, (string, string, string, int, RankMetric) key)
    {
        try
        {
            await this.gate.WaitAsync(this.cts.Token).ConfigureAwait(false);
            try
            {
                var result = await this.client.GetCharacterAsync(c, encounterId, difficulty, metric, this.cts.Token).ConfigureAwait(false);
                this.cache[key] = result;
            }
            finally
            {
                this.gate.Release();
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            Services.Log.Warning($"FFLogs lookup failed for {c.Name}@{c.WorldName}: {ex.Message}");
            this.cache[key] = new PlayerScores { State = LoadState.Error, Character = c, EncounterId = encounterId, Message = ex.Message };
        }
        finally
        {
            this.inFlight.TryRemove(key, out _);
        }
    }

    /// <summary>Finds Lodestone IDs for Tomestone links when FFLogs has none.</summary>
    public LodestoneLookup Lodestone { get; } = new();

    public void Dispose()
    {
        this.cts.Cancel();
        this.client.Dispose();
        this.Lodestone.Dispose();
        this.cts.Dispose();
    }
}
