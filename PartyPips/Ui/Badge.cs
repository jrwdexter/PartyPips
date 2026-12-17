using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using PartyPips.Data;

namespace PartyPips.Ui;

/// <summary>What one badge shows, computed from the scores and the active encounter.</summary>
public readonly record struct BadgeView(LoadState State, double? Value, int Kills, string Label);

/// <summary>Draws the pip badge: a dark pill with five pips and an optional number.</summary>
public static class Badge
{
    public const int PipCount = 5;

    public static Vector2 Measure(float height, bool showNumber)
    {
        var pad = height * 0.38f;
        var r = height * 0.17f;
        var pipsWidth = (PipCount * 2 * r) + ((PipCount - 1) * r * 0.75f);
        var width = pad + pipsWidth + pad;
        if (showNumber)
            width += (height * 0.3f) + TextWidth("100", height * 0.64f);
        return new Vector2(width, height);
    }

    public static void Draw(ImDrawListPtr dl, Vector2 pos, float height, bool showNumber, BadgeView view, float fade, double time, bool hovered)
    {
        var size = Measure(height, showNumber);
        var rounding = height * 0.5f;
        var pad = height * 0.38f;
        var r = height * 0.17f;
        var gap = r * 0.75f;
        var cy = pos.Y + (height * 0.5f);

        var tier = view.Value is { } v ? ParseColors.For(v) : ParseColors.Muted;
        if (view.State == LoadState.Error || view.State == LoadState.NoCredentials)
            tier = ParseColors.Error;

        // Background pill and a thin border in the tier color.
        var bg = new Vector4(0.07f, 0.08f, 0.10f, hovered ? 0.92f : 0.80f);
        dl.AddRectFilled(pos, pos + size, U32(bg.WithAlpha(fade)), rounding);
        var borderAlpha = view.State == LoadState.Ready ? 0.55f : 0.18f;
        dl.AddRect(pos, pos + size, U32(tier.WithAlpha(borderAlpha * fade)), rounding, ImDrawFlags.None, Math.Max(1f, height * 0.06f));

        var x = pos.X + pad + r;
        if (view.State == LoadState.Loading)
        {
            DrawLoadingPips(dl, x, cy, r, gap, time, fade);
        }
        else
        {
            var filled = view.Value is { } val && view.State == LoadState.Ready ? ParseColors.Pips(val) : 0;
            var glow = view.Value is >= 99;
            var pulse = 0.5f + (0.5f * MathF.Sin((float)time * 3f));
            for (var i = 0; i < PipCount; i++)
            {
                var c = new Vector2(x + (i * ((2 * r) + gap)), cy);
                if (i < filled)
                {
                    if (glow)
                        dl.AddCircleFilled(c, r * (1.55f + (0.15f * pulse)), U32(tier.WithAlpha((0.18f + (0.12f * pulse)) * fade)), 20);
                    dl.AddCircleFilled(c, r, U32(tier.WithAlpha(fade)), 20);
                    // Small highlight to give the pip some depth.
                    dl.AddCircleFilled(c - new Vector2(r * 0.3f, r * 0.3f), r * 0.35f, U32(new Vector4(1, 1, 1, 0.35f * fade)), 12);
                }
                else
                {
                    dl.AddCircle(c, r * 0.85f, U32(ParseColors.Muted.WithAlpha(0.45f * fade)), 20, Math.Max(1f, r * 0.25f));
                }
            }
        }

        if (!showNumber)
            return;

        var textX = pos.X + pad + (PipCount * 2 * r) + ((PipCount - 1) * gap) + (height * 0.3f);
        var fontSize = height * 0.64f;
        var slotW = TextWidth("100", fontSize);
        if (view.State == LoadState.Loading)
        {
            DrawSpinner(dl, new Vector2(textX + (slotW * 0.5f), cy), height * 0.24f, time, fade);
            return;
        }

        var textColor = view.State == LoadState.Ready ? tier : ParseColors.Muted;
        if (view.State is LoadState.Error or LoadState.NoCredentials)
            textColor = ParseColors.Error;
        var tw = TextWidth(view.Label, fontSize);
        var tp = new Vector2(textX + ((slotW - tw) * 0.5f), cy - (fontSize * 0.5f));
        dl.AddText(ImGui.GetFont(), fontSize, tp + new Vector2(1, 1), U32(new Vector4(0, 0, 0, 0.7f * fade)), view.Label, 0f);
        dl.AddText(ImGui.GetFont(), fontSize, tp, U32(textColor.WithAlpha(fade)), view.Label, 0f);
    }

    private static void DrawLoadingPips(ImDrawListPtr dl, float x, float cy, float r, float gap, double time, float fade)
    {
        for (var i = 0; i < PipCount; i++)
        {
            var phase = ((float)time * 5f) - (i * 0.7f);
            var wave = 0.5f + (0.5f * MathF.Sin(phase));
            var c = new Vector2(x + (i * ((2 * r) + gap)), cy - (wave * r * 0.35f));
            dl.AddCircleFilled(c, r * (0.75f + (0.25f * wave)), U32(new Vector4(0.85f, 0.88f, 0.95f, (0.2f + (0.6f * wave)) * fade)), 16);
        }
    }

    private static void DrawSpinner(ImDrawListPtr dl, Vector2 center, float radius, double time, float fade)
    {
        var start = (float)(time * 6.0 % (Math.PI * 2));
        dl.AddCircle(center, radius, U32(new Vector4(1, 1, 1, 0.12f * fade)), 24, Math.Max(1.5f, radius * 0.3f));
        dl.PathClear();
        dl.PathArcTo(center, radius, start, start + 4.2f, 24);
        dl.PathStroke(U32(new Vector4(0.85f, 0.88f, 0.95f, 0.9f * fade)), ImDrawFlags.None, Math.Max(1.5f, radius * 0.3f));
    }

    private static float TextWidth(string text, float fontSize) =>
        ImGui.CalcTextSize(text, false, -1f).X * (fontSize / ImGui.GetFontSize());

    public static uint U32(Vector4 c) => ImGui.ColorConvertFloat4ToU32(c);
}
