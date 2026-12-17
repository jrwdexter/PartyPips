using System.Numerics;

namespace PartyPips.Ui;

/// <summary>Standard FFLogs parse colors and the pip count for each tier.</summary>
public static class ParseColors
{
    public static readonly Vector4 Gray = Hex(0x9D9D9D);
    public static readonly Vector4 Green = Hex(0x1EFF00);
    public static readonly Vector4 Blue = Hex(0x0070FF);
    public static readonly Vector4 Purple = Hex(0xA335EE);
    public static readonly Vector4 Orange = Hex(0xFF8000);
    public static readonly Vector4 Pink = Hex(0xE268A8);
    public static readonly Vector4 Gold = Hex(0xE5CC80);
    public static readonly Vector4 Muted = new(0.55f, 0.57f, 0.62f, 1f);
    public static readonly Vector4 Error = new(1f, 0.35f, 0.35f, 1f);

    public static Vector4 For(double pct) => pct switch
    {
        >= 100 => Gold,
        >= 99 => Pink,
        >= 95 => Orange,
        >= 75 => Purple,
        >= 50 => Blue,
        >= 25 => Green,
        _ => Gray,
    };

    /// <summary>Filled pips out of 5: gray 1, green 2, blue 3, purple 4, orange and above 5.</summary>
    public static int Pips(double pct) => pct switch
    {
        >= 95 => 5,
        >= 75 => 4,
        >= 50 => 3,
        >= 25 => 2,
        _ => 1,
    };

    public static string TierName(double pct) => pct switch
    {
        >= 100 => "Gold",
        >= 99 => "Pink",
        >= 95 => "Orange",
        >= 75 => "Purple",
        >= 50 => "Blue",
        >= 25 => "Green",
        _ => "Gray",
    };

    public static Vector4 WithAlpha(this Vector4 c, float a) => new(c.X, c.Y, c.Z, c.W * a);

    private static Vector4 Hex(uint rgb) =>
        new(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
}
