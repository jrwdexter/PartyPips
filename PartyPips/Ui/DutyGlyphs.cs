using System;
using System.Numerics;
using PartyPips.Data;

namespace PartyPips.Ui;

/// <summary>The drawing calls the glyphs need. ImGui draws them in game; a test can draw them to SVG.</summary>
public interface IGlyphCanvas
{
    void Poly(ReadOnlySpan<Vector2> convex, Vector4 color);
    void Polyline(ReadOnlySpan<Vector2> points, bool closed, Vector4 color, float thickness);
    void Line(Vector2 a, Vector2 b, Vector4 color, float thickness);
    void Circle(Vector2 center, float radius, Vector4 color);
    void RoundRect(Vector2 min, Vector2 max, float rounding, Vector4 fill, Vector4 border, float borderThickness);
}

/// <summary>
/// One small vector glyph for each duty type, on a dark rounded tile with a rim in the type color.
/// Shapes are in tile units: the tile spans -1..1 and the glyph stays inside about -0.6..0.6.
/// </summary>
public static class DutyGlyphs
{
    private static readonly Vector4 Tile = new(0.075f, 0.085f, 0.11f, 1f);

    public static Vector4 ColorOf(DutyCategory c) => c switch
    {
        DutyCategory.Savage => Hex(0xE8475E),    // crimson: claw marks
        DutyCategory.Extreme => Hex(0xFF8A3D),   // ember: lightning
        DutyCategory.Ultimate => Hex(0xE5CC80),  // gold: crown
        DutyCategory.Unreal => Hex(0xB49CFF),    // lavender: moon, a dream of an old fight
        DutyCategory.Criterion => Hex(0x3DD6C6), // teal: a gate inside a gate
        DutyCategory.FieldOp => Hex(0x7BD15F),   // green: banner
        _ => Hex(0x8FA3C0),                      // steel: sparkle
    };

    public static void Draw<T>(T cv, DutyCategory category, Vector2 min, float size, float alpha = 1f)
        where T : IGlyphCanvas
    {
        var s = size * 0.5f;
        var c = min + new Vector2(s);
        var col = ColorOf(category).WithAlpha(alpha);

        // The tile is opaque so that the moon's cut-out matches it exactly.
        var fill = Vector4.Lerp(Tile, ColorOf(category), 0.12f) with { W = alpha };
        cv.RoundRect(min, min + new Vector2(size), size * 0.26f, fill, col.WithAlpha(0.6f), Math.Max(1f, size * 0.06f));

        Vector2 P(float x, float y) => c + (new Vector2(x, y) * s);
        Span<Vector2> buf = stackalloc Vector2[20];

        switch (category)
        {
            case DutyCategory.Savage:
                // Three tapered claw marks, the middle one longest.
                for (var k = -1; k <= 1; k++)
                {
                    var len = k == 0 ? 1f : 0.8f;
                    var mid = new Vector2(0.30f * k, 0.02f * Math.Abs(k));
                    var half = new Vector2(0.27f, -0.56f) * len;
                    Lens(cv, buf, P(mid.X + half.X, mid.Y + half.Y), P(mid.X - half.X, mid.Y - half.Y), s * 0.12f, col);
                }

                break;

            case DutyCategory.Extreme:
                // A lightning bolt from two overlapping triangles.
                cv.Poly(Pts(buf, P(0.18f, -0.64f), P(-0.36f, 0.10f), P(0.12f, 0.10f)), col);
                cv.Poly(Pts(buf, P(-0.16f, 0.64f), P(0.38f, -0.12f), P(-0.10f, -0.12f)), col);
                break;

            case DutyCategory.Ultimate:
                // A crown: three points with jewels, on a band.
                cv.Poly(Pts(buf, P(-0.5f, 0f), P(0.5f, 0f), P(0.5f, 0.26f), P(-0.5f, 0.26f)), col);
                cv.Poly(Pts(buf, P(-0.5f, 0.02f), P(-0.5f, -0.32f), P(-0.22f, 0.02f)), col);
                cv.Poly(Pts(buf, P(-0.26f, 0.02f), P(0f, -0.46f), P(0.26f, 0.02f)), col);
                cv.Poly(Pts(buf, P(0.22f, 0.02f), P(0.5f, -0.32f), P(0.5f, 0.02f)), col);
                cv.Poly(Pts(buf, P(-0.5f, 0.36f), P(0.5f, 0.36f), P(0.5f, 0.48f), P(-0.5f, 0.48f)), col);
                cv.Circle(P(-0.5f, -0.38f), s * 0.085f, col);
                cv.Circle(P(0f, -0.53f), s * 0.095f, col);
                cv.Circle(P(0.5f, -0.38f), s * 0.085f, col);
                break;

            case DutyCategory.Unreal:
                // A crescent moon with a small star in its hollow.
                cv.Circle(P(-0.08f, 0.03f), s * 0.52f, col);
                cv.Circle(P(0.16f, -0.12f), s * 0.44f, fill);
                Star(cv, buf, P(0.24f, -0.06f), s * 0.2f, 0.28f, col);
                break;

            case DutyCategory.Criterion:
                // A diamond gate with a gem inside.
                cv.Polyline(Pts(buf, P(0f, -0.58f), P(0.58f, 0f), P(0f, 0.58f), P(-0.58f, 0f)), true, col, s * 0.11f);
                cv.Poly(Pts(buf, P(0f, -0.24f), P(0.24f, 0f), P(0f, 0.24f), P(-0.24f, 0f)), col);
                break;

            case DutyCategory.FieldOp:
                // A swallowtail banner on a pole.
                cv.Line(P(-0.38f, -0.6f), P(-0.38f, 0.6f), col, s * 0.11f);
                cv.Circle(P(-0.38f, -0.62f), s * 0.08f, col);
                cv.Poly(Pts(buf, P(-0.33f, -0.52f), P(0.52f, -0.52f), P(0.24f, -0.28f)), col);
                cv.Poly(Pts(buf, P(-0.33f, -0.52f), P(0.24f, -0.28f), P(-0.33f, -0.04f)), col);
                cv.Poly(Pts(buf, P(-0.33f, -0.04f), P(0.24f, -0.28f), P(0.52f, -0.04f)), col);
                break;

            default:
                // A four-point sparkle with a smaller one beside it.
                Star(cv, buf, P(-0.06f, 0.06f), s * 0.56f, 0.22f, col);
                Star(cv, buf, P(0.4f, -0.4f), s * 0.2f, 0.28f, col);
                break;
        }
    }

    public static Vector4 ColorOf(ExpansionKind x) => x switch
    {
        ExpansionKind.ARealmReborn => Hex(0x5AA9FF),   // crystal blue
        ExpansionKind.Heavensward => Hex(0xA9D2F0),    // Ishgard frost
        ExpansionKind.Stormblood => Hex(0xE5484D),     // Doman crimson
        ExpansionKind.Shadowbringers => Hex(0x9A7BEA), // violet of the First
        ExpansionKind.Endwalker => Hex(0x6FD3D8),      // the star's teal
        ExpansionKind.Dawntrail => Hex(0xF2B04B),      // Tural sunrise
        _ => Hex(0x8FA3C0),
    };

    /// <summary>One emblem for each expansion, on the same tile as the duty glyphs.</summary>
    public static void DrawExpansion<T>(T cv, ExpansionKind expansion, Vector2 min, float size, float alpha = 1f)
        where T : IGlyphCanvas
    {
        var s = size * 0.5f;
        var c = min + new Vector2(s);
        var col = ColorOf(expansion).WithAlpha(alpha);
        var dim = Vector4.Lerp(Tile, ColorOf(expansion), 0.6f) with { W = alpha };
        var fill = Vector4.Lerp(Tile, ColorOf(expansion), 0.12f) with { W = alpha };
        cv.RoundRect(min, min + new Vector2(size), size * 0.26f, fill, col.WithAlpha(0.6f), Math.Max(1f, size * 0.06f));

        Vector2 P(float x, float y) => c + (new Vector2(x, y) * s);
        Span<Vector2> buf = stackalloc Vector2[40];

        switch (expansion)
        {
            case ExpansionKind.ARealmReborn:
                // A crystal: a long hexagon with a darker left facet.
                cv.Poly(Pts(buf, P(0f, -0.64f), P(0.3f, -0.22f), P(0.3f, 0.22f), P(0f, 0.64f), P(-0.3f, 0.22f), P(-0.3f, -0.22f)), col);
                cv.Poly(Pts(buf, P(0f, -0.64f), P(0f, 0.64f), P(-0.3f, 0.22f), P(-0.3f, -0.22f)), dim);
                break;

            case ExpansionKind.Heavensward:
                // A dragoon's lance: spearhead, crossguard and shaft.
                cv.Line(P(0f, -0.2f), P(0f, 0.64f), col, s * 0.11f);
                cv.Poly(Pts(buf, P(0f, -0.66f), P(0.17f, -0.32f), P(0f, -0.16f), P(-0.17f, -0.32f)), col);
                cv.Line(P(-0.3f, -0.12f), P(0.3f, -0.12f), col, s * 0.1f);
                cv.Poly(Pts(buf, P(-0.3f, -0.18f), P(-0.42f, -0.26f), P(-0.36f, -0.06f)), col);
                cv.Poly(Pts(buf, P(0.3f, -0.18f), P(0.36f, -0.06f), P(0.42f, -0.26f)), col);
                break;

            case ExpansionKind.Stormblood:
                // A torii gate.
                cv.Poly(Pts(buf, P(-0.66f, -0.52f), P(0.66f, -0.52f), P(0.58f, -0.38f), P(-0.58f, -0.38f)), col);
                cv.Poly(Pts(buf, P(-0.5f, -0.22f), P(0.5f, -0.22f), P(0.5f, -0.12f), P(-0.5f, -0.12f)), col);
                cv.Poly(Pts(buf, P(-0.42f, -0.38f), P(-0.3f, -0.38f), P(-0.3f, 0.62f), P(-0.42f, 0.62f)), col);
                cv.Poly(Pts(buf, P(0.3f, -0.38f), P(0.42f, -0.38f), P(0.42f, 0.62f), P(0.3f, 0.62f)), col);
                break;

            case ExpansionKind.Shadowbringers:
                // A diamond split into light and dark halves.
                cv.Poly(Pts(buf, P(-0.08f, -0.56f), P(-0.08f, 0.64f), P(-0.56f, 0.04f)), dim);
                cv.Poly(Pts(buf, P(0.08f, -0.64f), P(0.56f, -0.04f), P(0.08f, 0.56f)), col);
                break;

            case ExpansionKind.Endwalker:
                // A planet with a tilted ring.
                cv.Circle(c, s * 0.34f, col);
                const int N = 28;
                for (var i = 0; i < N; i++)
                {
                    var t = i / (float)N * MathF.Tau;
                    var v = new Vector2(MathF.Cos(t) * 0.64f, MathF.Sin(t) * 0.2f);
                    var r = new Vector2((v.X * 0.94f) - (v.Y * -0.34f), (v.X * -0.34f) + (v.Y * 0.94f));
                    buf[i] = P(r.X, r.Y);
                }

                cv.Polyline(buf[..N], true, col, s * 0.08f);
                break;

            case ExpansionKind.Dawntrail:
                // The sun rising over the horizon.
                const int Arc = 14;
                for (var i = 0; i <= Arc; i++)
                {
                    var t = MathF.PI + (i / (float)Arc * MathF.PI);
                    buf[i] = P(MathF.Cos(t) * 0.38f, 0.24f + (MathF.Sin(t) * 0.38f));
                }

                cv.Poly(buf[..(Arc + 1)], col);
                cv.Line(P(-0.62f, 0.32f), P(0.62f, 0.32f), col, s * 0.09f);
                cv.Line(P(-0.4f, 0.52f), P(0.4f, 0.52f), dim, s * 0.07f);
                foreach (var deg in new[] { -160f, -125f, -90f, -55f, -20f })
                {
                    var a = deg * MathF.PI / 180f;
                    cv.Line(P(MathF.Cos(a) * 0.5f, 0.24f + (MathF.Sin(a) * 0.5f)), P(MathF.Cos(a) * 0.66f, 0.24f + (MathF.Sin(a) * 0.66f)), col, s * 0.08f);
                }

                break;

            default:
                cv.Polyline(Pts(buf, P(0f, -0.4f), P(0.4f, 0f), P(0f, 0.4f), P(-0.4f, 0f)), true, col, s * 0.1f);
                break;
        }
    }

    /// <summary>A four-point star from two thin diamonds.</summary>
    private static void Star<T>(T cv, Span<Vector2> buf, Vector2 c, float r, float waist, Vector4 col)
        where T : IGlyphCanvas
    {
        var w = r * waist;
        cv.Poly(Pts(buf, c + new Vector2(0, -r), c + new Vector2(w, 0), c + new Vector2(0, r), c + new Vector2(-w, 0)), col);
        cv.Poly(Pts(buf, c + new Vector2(-r, 0), c + new Vector2(0, -w), c + new Vector2(r, 0), c + new Vector2(0, w)), col);
    }

    /// <summary>A slash that tapers to a point at both ends. The width follows a sine, so the shape stays convex.</summary>
    private static void Lens<T>(T cv, Span<Vector2> buf, Vector2 a, Vector2 b, float halfWidth, Vector4 col)
        where T : IGlyphCanvas
    {
        const int Steps = 8;
        var dir = b - a;
        var n = Vector2.Normalize(new Vector2(-dir.Y, dir.X));
        var count = 0;
        for (var i = 0; i <= Steps; i++)
        {
            var t = i / (float)Steps;
            buf[count++] = a + (dir * t) + (n * halfWidth * MathF.Sin(MathF.PI * t));
        }

        for (var i = Steps - 1; i >= 1; i--)
        {
            var t = i / (float)Steps;
            buf[count++] = a + (dir * t) - (n * halfWidth * MathF.Sin(MathF.PI * t));
        }

        cv.Poly(buf[..count], col);
    }

    private static ReadOnlySpan<Vector2> Pts(Span<Vector2> buf, params ReadOnlySpan<Vector2> pts)
    {
        pts.CopyTo(buf);
        return buf[..pts.Length];
    }

    private static Vector4 Hex(uint rgb) =>
        new(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
}
