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
