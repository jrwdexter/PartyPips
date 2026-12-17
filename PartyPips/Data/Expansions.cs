using System;

namespace PartyPips.Data;

public enum ExpansionKind
{
    Unknown,
    ARealmReborn,
    Heavensward,
    Stormblood,
    Shadowbringers,
    Endwalker,
    Dawntrail,
}

public static class Expansions
{
    /// <summary>Reads an expansion from a name, from FFLogs or from the game ("A Realm Reborn", "Dawntrail").</summary>
    public static ExpansionKind Parse(string? name)
    {
        var n = (name ?? string.Empty).ToLowerInvariant();
        if (n.Contains("dawntrail", StringComparison.Ordinal)) return ExpansionKind.Dawntrail;
        if (n.Contains("endwalker", StringComparison.Ordinal)) return ExpansionKind.Endwalker;
        if (n.Contains("shadowbringers", StringComparison.Ordinal)) return ExpansionKind.Shadowbringers;
        if (n.Contains("stormblood", StringComparison.Ordinal)) return ExpansionKind.Stormblood;
        if (n.Contains("heavensward", StringComparison.Ordinal)) return ExpansionKind.Heavensward;
        if (n.Contains("realm", StringComparison.Ordinal)) return ExpansionKind.ARealmReborn;
        return ExpansionKind.Unknown;
    }
}
