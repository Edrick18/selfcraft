using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Kacheln der Gruppe „Fische“: 0–39 Oberflächen, ab 40 Symbole (nur, wo das aus dem Modell gezeichnete nicht reicht). Je Art vier
/// (<see cref="FishPaint"/>), dahinter Fischfleisch, Gebratenes, Gräten und Haut.
/// </summary>
public static partial class TextureAtlas
{
    private static Texel? FishesTexel(int k, int px, int py)
    {
        const int kinds = FishItems.FirstKinds * FishPaint.PerKind;
        if (k < kinds) return FishPaint.Of((FishKind)(k / FishPaint.PerKind)).Pixel(k % FishPaint.PerKind, px, py);
        double n = Hashing.Unit(971, px, py, k) - 0.5, wide = Hashing.Unit(972, px / 3, py / 3, k) - 0.5;
        // Das Fleisch der Fische liegt in Blättern: helle Linien, die sich zur Mitte hin knicken
        int fold = (px + System.Math.Abs(py - TileSize / 2) / 2) % 6;
        return k switch
        {
            Models.FishFlesh => fold == 0 ? FishTone(244, 214, 198, n * 8) : FishTone(226, 166, 146, n * 10 + wide * 12),
            Models.FishFried => fold == 0 ? FishTone(150, 92, 42, n * 14) : wide > 0.3 ? FishTone(176, 108, 48, n * 14) : FishTone(222, 164, 84, n * 14 + wide * 22),
            Models.FishBone => FishTone(232, 226, 206, n * 10 + wide * 14),
            Models.FishSkin => (px + (py / 3 & 1) * 2) % 4 == 0 ? FishTone(104, 118, 126, n * 10) : FishTone(158, 172, 178, n * 14 + wide * 16),
            _ => null,
        };
    }

    /// <summary>Oberflächen der späteren Arten, in den freien Kacheln der Gruppe „Meiler“.</summary>
    private static Texel? MoreFishesTexel(int k, int px, int py) =>
        k < (Fishes.All.Length - FishItems.FirstKinds) * FishPaint.PerKind ? FishPaint.Of((FishKind)(FishItems.FirstKinds + k / FishPaint.PerKind)).Pixel(k % FishPaint.PerKind, px, py) : null;

    private static Texel FishTone(int r, int g, int b, double light)
    {
        byte B(double v) => (byte)System.Math.Clamp(v, 0, 255);
        return (B(r + light), B(g + light), B(b + light), 255);
    }
}
