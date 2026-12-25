using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Kacheln der Mahlzeiten (<see cref="Meals"/>): Suppe, Marmelade, Siegel und Steintopf.</summary>
public static partial class TextureAtlas
{
    private static Texel? MealTexel(int k, int x, int y) => k switch
    {
        Meals.TileSoup => MealSoup(x, y),
        Meals.TileJam => MealJam(x, y),
        Meals.TileSeal => MealSeal(x, y),
        Meals.TileStoneware => MealStoneware(x, y),
        Meals.TileGlaze => MealGlaze(x, y),
        Meals.TileCrockInside => VesselInside(x, y, (92, 74, 58), 9241),
        Meals.TileLabel => MealLabel(x, y),
        _ => null,
    };

    /// <summary>Suppe: klare, helle Brühe, in der man bis zum Boden sieht, darin wenige Stücke Gemüse, Kräuter und viele Fettaugen.</summary>
    private static Texel MealSoup(int x, int y)
    {
        double h = Hashing.Unit(9210, x / 2, y / 2, 3), n = PartNoise(9211, x, y), w = Value(9212, x, y, 7);
        if (h < 0.05) return BandageMul((236, 140, 52), 0.96 + n * 0.14);    // Möhre
        if (h < 0.085) return BandageMul((124, 176, 74), 0.96 + n * 0.14);     // Lauch
        if (h > 0.97) return Rgb(82, 132, 52);                                 // Kraut
        foreach (var (cx, cy, r) in new[] { (7, 8, 2.6), (20, 5, 2.0), (25, 17, 2.9), (13, 21, 2.2), (4, 26, 1.8), (22, 28, 2.4) })
        {
            double d = System.Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
            if (d < r) return d > r - 1 ? Rgb(255, 238, 176) : Rgb(244, 212, 128); // Fettauge mit hellem Rand
        }
        return BandageMul((220, 168, 78), 1 + w * 0.10 + n * 0.08);
    }

    /// <summary>Marmelade: dunkles, glänzendes Rot mit ganzen Früchten darin und hellen Glanzlichtern.</summary>
    private static Texel MealJam(int x, int y)
    {
        double n = PartNoise(9220, x, y), w = Value(9221, x, y, 6);
        foreach (var (cx, cy) in new[] { (6, 6), (17, 4), (27, 9), (11, 15), (22, 18), (4, 23), (15, 27), (28, 27) })
        {
            double dx = x - cx - 0.5, dy = y - cy - 0.5, d = dx * dx + dy * dy; // rund, vier bis sechs Bildpunkte breit
            if (d > 7.5) continue;
            if (dx == -0.5 && dy == -0.5) return Rgb(255, 190, 196); // Glanz auf der Beere
            return BandageMul((118, 16, 42), (d > 4 ? 0.84 : 1.10) + n * 0.12);
        }
        if (Hashing.Unit(9222, x, y, 5) > 0.985) return Rgb(238, 116, 120);
        return BandageMul((172, 26, 44), 1 + w * 0.16 + n * 0.10);
    }

    /// <summary>Das Siegel: blassgelbes Wachs, matt, mit Fingerspuren.</summary>
    private static Texel MealSeal(int x, int y)
    {
        double n = PartNoise(9230, x, y), w = Value(9231, x, y, 9);
        bool stroke = (x + (int)(w * 3) + y * 3) % 11 == 0;
        return BandageMul((236, 206, 128), 1 + w * 0.07 + n * 0.06 - (stroke ? 0.08 : 0));
    }

    /// <summary>Steinzeug: graubraun gebrannter Ton mit waagerechten Drehrillen und dunklen Einschlüssen.</summary>
    private static Texel MealStoneware(int x, int y)
    {
        double n = PartNoise(9235, x, y), w = Value(9236, x, y, 8);
        if (Hashing.Unit(9237, x, y, 5) < 0.02) return Rgb(98, 80, 64);
        return BandageMul((178, 156, 128), 1 + w * 0.07 + n * 0.08 - (y % 5 == 0 ? 0.10 : y % 5 == 1 ? -0.04 : 0));
    }

    /// <summary>Glasur: glänzendes Braun, das in Schlieren verlaufen ist.</summary>
    private static Texel MealGlaze(int x, int y)
    {
        double n = PartNoise(9238, x, y), run = Value(9239, x, y / 4, 4), w = Value(9240, x, y, 9);
        if ((x + y / 3) % 13 == 0 && y % 16 < 6) return Rgb(196, 146, 96); // Lichtstreif
        return BandageMul((118, 72, 42), 1 + run * 0.22 + w * 0.08 + n * 0.08);
    }

    /// <summary>Schildchen: ein Fleck helles Leinen.</summary>
    private static Texel MealLabel(int x, int y)
    {
        double n = PartNoise(9245, x, y);
        return BandageMul((226, 214, 186), 1 + n * 0.08 - ((x ^ y) % 2 == 0 ? 0.05 : 0) - (y % 8 == 7 ? 0.10 : 0));
    }
}
