using System;
using System.Numerics;
using System.Runtime.InteropServices;
using Dalamud.Bindings.ImGui;
using PartyPips.Data;
using PartyPips.Game;

namespace PartyPips.Ui;

/// <summary>Draws the duty glyphs with an ImGui draw list.</summary>
public readonly struct ImGuiCanvas(ImDrawListPtr dl) : IGlyphCanvas
{
    public void Poly(ReadOnlySpan<Vector2> convex, Vector4 color) =>
        dl.AddConvexPolyFilled(ref MemoryMarshal.GetReference(convex), convex.Length, ImGui.GetColorU32(color));

    public void Polyline(ReadOnlySpan<Vector2> points, bool closed, Vector4 color, float thickness) =>
        dl.AddPolyline(ref MemoryMarshal.GetReference(points), points.Length, ImGui.GetColorU32(color), closed ? ImDrawFlags.Closed : ImDrawFlags.None, thickness);

    public void Line(Vector2 a, Vector2 b, Vector4 color, float thickness) => dl.AddLine(a, b, ImGui.GetColorU32(color), thickness);

    public void Circle(Vector2 center, float radius, Vector4 color) => dl.AddCircleFilled(center, radius, ImGui.GetColorU32(color));

    public void RoundRect(Vector2 min, Vector2 max, float rounding, Vector4 fill, Vector4 border, float borderThickness)
    {
        dl.AddRectFilled(min, max, ImGui.GetColorU32(fill), rounding);
        if (borderThickness > 0 && border.W > 0)
            dl.AddRect(min, max, ImGui.GetColorU32(border), rounding, ImDrawFlags.None, borderThickness);
    }
}

public static class GlyphUi
{
    /// <summary>The game's content type icon for a duty type. Field ops use the icon of their expansion's field op.</summary>
    public static uint TypeIconId(DutyCategory c, ExpansionKind x = ExpansionKind.Unknown) => c switch
    {
        DutyCategory.Savage => 61802,    // Raids
        DutyCategory.Extreme => 61804,   // Trials
        DutyCategory.Unreal => 61804,    // Trials
        DutyCategory.Ultimate => 61832,  // Ultimate Raids
        DutyCategory.Criterion => 61846, // V&C Dungeon Finder
        DutyCategory.FieldOp => x switch
        {
            ExpansionKind.Stormblood => 61833,  // Eureka
            ExpansionKind.Dawntrail => 61851,   // Occult Crescent
            _ => 61838,                         // Save the Queen
        },
        _ => 61850,                      // Chaotic Alliance Raid
    };

    /// <summary>Draws the game's type icon, or the vector glyph while the icon loads.</summary>
    public static void DrawTypeIcon(ImDrawListPtr dl, DutyCategory c, ExpansionKind x, Vector2 min, float size)
    {
        if (DutyArt.Texture(TypeIconId(c, x)) is { } tex)
            dl.AddImage(tex.Handle, min, min + new Vector2(size));
        else
            DutyGlyphs.Draw(new ImGuiCanvas(dl), c, min, size);
    }

    public static void DrawExpansionIcon(ImDrawListPtr dl, ExpansionKind x, Vector2 min, float size) =>
        DutyGlyphs.DrawExpansion(new ImGuiCanvas(dl), x, min, size);

    /// <summary>
    /// The English expansion word from the game's title screen logo: the texture path and the crop.
    /// Each texture holds a Japanese version (top) and an English version (bottom); the crop is the
    /// English word only. Measured from the game files; the crop is the same for the _hr1 textures.
    /// </summary>
    private static (string Path, Vector2 Uv0, Vector2 Uv1, float Aspect)? Wordmark(ExpansionKind x) => x switch
    {
        ExpansionKind.ARealmReborn => ("ui/uld/Title_Logo_hr1.tex", new(0.0154f, 0.5201f), new(0.9877f, 0.7567f), 6.73f),
        ExpansionKind.Heavensward => ("ui/uld/Title_Logo300_hr1.tex", new(0.0283f, 0.5487f), new(0.9697f, 0.7601f), 7.65f),
        ExpansionKind.Stormblood => ("ui/uld/Title_Logo400_hr1.tex", new(0.0371f, 0.5503f), new(0.9746f, 0.7517f), 8.00f),
        ExpansionKind.Shadowbringers => ("ui/uld/Title_Logo500_hr1.tex", new(0.0680f, 0.5995f), new(0.9328f, 0.7406f), 10.54f),
        ExpansionKind.Endwalker => ("ui/uld/Title_Logo600_hr1.tex", new(0.1695f, 0.5766f), new(0.8344f, 0.7151f), 8.26f),
        ExpansionKind.Dawntrail => ("ui/uld/Title_Logo700_hr1.tex", new(0.1172f, 0.5981f), new(0.9070f, 0.7661f), 8.09f),
        _ => null,
    };

    /// <summary>The wordmark's width at a height, or 0 if the expansion has none.</summary>
    public static float WordmarkWidth(ExpansionKind x, float height) => Wordmark(x) is { } w ? MathF.Round(height * w.Aspect) : 0;

    /// <summary>Draws the expansion's title logo word, loaded from the game. Returns false if it is not available.</summary>
    public static bool DrawWordmark(ImDrawListPtr dl, ExpansionKind x, Vector2 min, float height)
    {
        if (Wordmark(x) is not { } w ||
            !Services.TextureProvider.GetFromGame(w.Path).TryGetWrap(out var tex, out _) || tex == null)
            return false;
        dl.AddImage(tex.Handle, min, min + new Vector2(MathF.Round(height * w.Aspect), height), w.Uv0, w.Uv1);
        return true;
    }

    /// <summary>A type icon as an inline item, a little taller than one text line.</summary>
    public static void InlineType(DutyCategory c, ExpansionKind x)
    {
        var s = MathF.Round(ImGui.GetFontSize() * 1.3f);
        DrawTypeIcon(ImGui.GetWindowDrawList(), c, x, ImGui.GetCursorScreenPos(), s);
        ImGui.Dummy(new Vector2(s));
    }

    public static string MetricDescription(RankMetric m) => m switch
    {
        RankMetric.rdps => "Raid-contributing DPS. Your damage, minus the damage that other players' buffs added to it, plus the damage that your buffs added to others. FFLogs ranks on this by default.",
        RankMetric.pdps => "The FFLogs API metric 'pdps'. Party Pips uses it in place of aDPS, which the API does not offer. aDPS removes the damage from single-target buffs (cards, Dance Partner, Left Eye) that you received; party-wide buffs still count.",
        RankMetric.ndps => "Neutral DPS. Your damage with the damage from all external buffs removed. You get no credit for the buffs you give. It shows your own play, apart from your group.",
        RankMetric.cdps => "Like rDPS, you get credit for the damage your buffs add to others. But damage from single-target buffs that you received (cards, Dance Partner, Left Eye) is removed.",
        _ => string.Empty,
    };

    /// <summary>Draws a glyph as an inline item, the height of one text line plus a little.</summary>
    public static void Inline(DutyCategory category, float? size = null)
    {
        var s = size ?? MathF.Round(ImGui.GetFontSize() * 1.15f);
        var pos = ImGui.GetCursorScreenPos();
        DutyGlyphs.Draw(new ImGuiCanvas(ImGui.GetWindowDrawList()), category, pos, s);
        ImGui.Dummy(new Vector2(s));
    }

    /// <summary>Draws a duty banner as an inline item with rounded corners. Returns false if there is no banner.</summary>
    public static bool Banner(uint image, float width)
    {
        if (DutyArt.Texture(image) is not { } tex)
            return false;
        var size = new Vector2(width, MathF.Round(width / DutyArt.Aspect));
        var pos = ImGui.GetCursorScreenPos();
        ImGui.GetWindowDrawList().AddImageRounded(tex.Handle, pos, pos + size, Vector2.Zero, Vector2.One, 0xFFFFFFFF, size.Y * 0.1f);
        ImGui.Dummy(size);
        return true;
    }

    /// <summary>Spaces wide enough to leave room for a picture of the given width before a label.</summary>
    public static string Pad(float width)
    {
        var space = ImGui.CalcTextSize(" ").X;
        return new string(' ', (int)MathF.Ceiling(width / Math.Max(1f, space)));
    }

    public static string MetricName(RankMetric m) => m switch
    {
        RankMetric.rdps => "rDPS",
        RankMetric.pdps => "pDPS",
        RankMetric.ndps => "nDPS",
        RankMetric.cdps => "cDPS",
        _ => m.ToString(),
    };
}
