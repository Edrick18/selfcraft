using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Was ein Sandsturm mit dem macht, der darin steht, für Server und Spiel gleich: Ein Tuch vor dem Mund hält den Staub aus der Lunge, eine Brille aus den Augen, und im Windschatten
/// einer Wand oder unter Dach ist Ruhe. Alle Zahlen vorläufig (Claude).
/// </summary>
public static class Sandstorms
{
    /// <summary>So viel langsamer geht man im vollen Sturm gegen den Wind, ohne Schutz und mit Tuch oder Brille.</summary>
    public const double Headwind = 0.35, HeadwindCovered = 0.18;

    /// <summary>So lange (Sekunden) hält man ohne Tuch durch, bevor der Staub schadet; danach alle so viele Sekunden so viel, nie unter dieses Leben.</summary>
    public const double Grace = 25, HurtEvery = 5;
    public const float Damage = 0.25f, Spares = 4;

    /// <summary>So nah (Blöcke) muss eine Wand auf der Windseite stehen.</summary>
    public const int Lee = 2;

    private static bool Any(IEnumerable<ItemStack> worn, System.Func<Garb, bool> fits) => worn.Any(a => !a.IsEmpty && Wardrobe.Info(a.Id) is { } g && fits(g));

    /// <summary>Ein Tuch vor Mund und Nase: Gesichtstuch, Schneemaske, Wollmaske, auch ein hochgezogener Schal oder ein Halstuch.</summary>
    public static bool CoversMouth(IReadOnlyCollection<ItemStack> worn) =>
        worn.Any(a => !a.IsEmpty && a.Id is ItemIds.FaceCloth or ItemIds.SnowMask) || Any(worn, g => g.Cut is GarbCut.ScarfMask or GarbCut.Scarf or GarbCut.Neckerchief);

    public static bool CoversEyes(IEnumerable<ItemStack> worn) => Any(worn, g => g.Cut == GarbCut.Goggles);

    /// <summary>Weht der Sand an dieser Stelle (Kopfhöhe) ungehindert? Nicht unter Dach, nicht im Wasser und nicht dicht hinter einer Wand.</summary>
    public static bool Exposed(IBlockAccess world, BlockPos head, Wind wind)
    {
        if (Waters.IsWet(world, head) || !Weather.UnderSky(world, head.X, head.Y, head.Z)) return false;
        var (wx, wz) = wind.Toward;
        for (int k = 1; k <= Lee; k++)
        {
            int x = (int)System.Math.Floor(head.X + 0.5 - wx * k), z = (int)System.Math.Floor(head.Z + 0.5 - wz * k);
            if (BlockRegistry.IsOpaque(world.GetBlock(x, head.Y, z))) return false;
        }
        return true;
    }

    /// <summary>Faktor auf das Gehtempo in Richtung <paramref name="x"/>, <paramref name="z"/>: gegen den Wind am langsamsten, mit ihm gar nicht gebremst.</summary>
    public static double Pace(float dust, Wind wind, double x, double z, bool covered)
    {
        double length = System.Math.Sqrt(x * x + z * z);
        if (dust < Weather.DustFrom || length < 1e-6) return 1;
        var (wx, wz) = wind.Toward;
        double against = System.Math.Clamp(0.5 - 0.5 * (x * wx + z * wz) / length, 0, 1);
        return 1 - (covered ? HeadwindCovered : Headwind) * dust * against;
    }
}
