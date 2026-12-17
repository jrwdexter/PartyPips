using System.Globalization;
using System.Text;
using Dalamud.Game;
using Lumina.Excel.Sheets;

namespace PartyPips.Data;

/// <summary>Matches game jobs to FFLogs specs ("Black Mage" in game, "BlackMage" on FFLogs).</summary>
public static class Jobs
{
    /// <summary>Lowercase letters only: "Black Mage" and "BlackMage" both give "blackmage".</summary>
    public static string Key(string name)
    {
        var sb = new StringBuilder(name.Length);
        foreach (var ch in name)
        {
            if (char.IsLetter(ch))
                sb.Append(char.ToLowerInvariant(ch));
        }

        return sb.ToString();
    }

    /// <summary>The job key for a ClassJob row id, from the English sheet. Null if unknown.</summary>
    public static string? KeyFor(uint classJobId) => EnglishName(classJobId) is { Length: > 0 } n ? Key(n) : null;

    /// <summary>The job's English name in title case, for example "Black Mage".</summary>
    public static string DisplayName(uint classJobId) =>
        EnglishName(classJobId) is { Length: > 0 } n ? CultureInfo.InvariantCulture.TextInfo.ToTitleCase(n) : "this job";

    /// <summary>Splits an FFLogs spec like "BlackMage" into "Black Mage".</summary>
    public static string SpecDisplay(string spec)
    {
        var sb = new StringBuilder(spec.Length + 4);
        for (var i = 0; i < spec.Length; i++)
        {
            if (i > 0 && char.IsUpper(spec[i]) && !char.IsUpper(spec[i - 1]))
                sb.Append(' ');
            sb.Append(spec[i]);
        }

        return sb.ToString();
    }

    private static string? EnglishName(uint classJobId) =>
        classJobId == 0 ? null
        : Services.DataManager.GetExcelSheet<ClassJob>(ClientLanguage.English).GetRowOrDefault(classJobId)?.Name.ExtractText();
}
