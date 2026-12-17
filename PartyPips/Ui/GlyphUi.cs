using System;
using System.Numerics;
using System.Runtime.InteropServices;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures.TextureWraps;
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
        RankMetric.adps => "aDPS",
        RankMetric.ndps => "nDPS",
        _ => m.ToString(),
    };
}
