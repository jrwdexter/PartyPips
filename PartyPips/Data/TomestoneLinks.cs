using System;
using System.Text;

namespace PartyPips.Data;

/// <summary>
/// Builds Tomestone profile links. The activity format is known for extreme trials:
/// /character/{lodestoneId}/{name-slug}/activity?category=trials&amp;encounter={boss}&amp;expansion={expansion}&amp;zone=trials-extreme
/// </summary>
public static class TomestoneLinks
{
    public static string Build(CharacterRef c, long lodestoneId, EncounterInfo? enc)
    {
        var url = $"https://tomestone.gg/character/{lodestoneId}/{NameSlug(c.Name)}/activity";
        var query = enc == null ? null : Query(enc);
        return query == null ? url : $"{url}?{query}";
    }

    /// <summary>The activity filter for a fight, or null where the Tomestone format is not known.</summary>
    private static string? Query(EncounterInfo enc)
    {
        var (category, zone) = enc.Category switch
        {
            DutyCategory.Extreme => ("trials", "trials-extreme"),
            DutyCategory.Unreal => ("trials", "trials-unreal"), // By analogy with extremes; not confirmed.
            _ => ((string?)null, (string?)null),
        };
        if (category == null || zone == null)
            return null;

        var sb = new StringBuilder();
        sb.Append("category=").Append(category);
        sb.Append("&encounter=").Append(Slug(enc.Name));
        if (enc.ExpansionId != 0 && !string.Equals(enc.Expansion, "Unknown", StringComparison.OrdinalIgnoreCase))
            sb.Append("&expansion=").Append(Slug(enc.Expansion));
        sb.Append("&zone=").Append(zone);
        return sb.ToString();
    }

    /// <summary>"Firstname Lastname" gives "firstname-lastname".</summary>
    public static string NameSlug(string name) => Slug(name.Replace("'", string.Empty));

    /// <summary>Lowercase letters and digits, with single hyphens between words.</summary>
    public static string Slug(string text)
    {
        var sb = new StringBuilder(text.Length);
        var dash = false;
        foreach (var ch in text.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(ch))
            {
                if (dash && sb.Length > 0)
                    sb.Append('-');
                sb.Append(ch);
                dash = false;
            }
            else
            {
                dash = true;
            }
        }

        return Uri.EscapeDataString(sb.ToString());
    }
}
