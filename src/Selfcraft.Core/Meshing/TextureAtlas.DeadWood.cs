using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Kacheln der abgestorbenen Bäume (<see cref="DeadWood"/>): kahles, vergrautes Holz mit Trockenrissen je Holzart, die splittrige Bruchfläche und der trockene Stamm.
/// </summary>
public static partial class TextureAtlas
{
    private static Texel? DeadWoodTexel(int tile, int x, int y)
    {
        int k = tile - BlockRegistry.TileLand0;
        if (k < 0 || k >= DeadWood.TileCount) return null;
        if (k < DeadWood.TileBroken) return WeatheredWood(13400 + k * 40, Greyed(k, 0.2), x, y, 1);
        return k switch
        {
            DeadWood.TileBroken => BrokenWood(x, y),
            DeadWood.TileDrySide => WeatheredWood(13980, (150, 141, 125), x, y, 0.6),
            DeadWood.TileDryEnd => DryEnd(x, y),
            DeadWood.TileDrySplit => DrySplit(x, y),
            _ => DryStick(x, y),
        };
    }

    /// <summary>Silbergrau mit einem Rest der Farbe dieses Holzes.</summary>
    private static (double R, double G, double B) Greyed(int wood, double own)
    {
        ushort planks = Trees.PlanksOf(WildWood.Look(wood).Log);
        var c = Average16(planks == 0 ? BlockRegistry.TileMedCypressTop : BlockRegistry.Get(planks).TileSide);
        return (152 + (c.R - 152) * own, 149 + (c.G - 149) * own, 142 + (c.B - 142) * own);
    }

    /// <summary>Verwittertes Holz ohne Rinde: lange Fasern, die sich ein wenig um den Stamm winden, dunkle Trockenrisse und alte Astlöcher.</summary>
    private static Texel WeatheredWood(int seed, (double R, double G, double B) c, int px, int py, double cracked)
    {
        double x = px + 0.5, y = py + 0.5;
        double kx = 5 + Hashing.Unit(seed, 1, 0, 0) * 22, ky = 5 + Hashing.Unit(seed, 2, 0, 0) * 22, dx = x - kx, dy = y - ky;
        double knot = System.Math.Sqrt(dx * dx * 1.7 + dy * dy * 0.55);
        double line = x + Value(seed + 3, x, y, 16) * 2.4 + dx / (1 + knot * knot * 0.22) * 1.9;
        int fibre = Wrap((int)System.Math.Floor(line), 32), run = (py + (int)(Hashing.Unit(seed, fibre, 0, 4) * 32)) % 32 / 8;
        double tone = (Hashing.Unit(seed, fibre, 0, 5) - 0.5) * 34 + (Hashing.Unit(seed, fibre, run, 6) - 0.5) * 16 + Fbm(seed + 7, x, y * 0.5, 16) * 22 + (Hashing.Unit(seed, px, py, 8) - 0.5) * 9;
        // Risse: jede vierte Bahn klafft ein Stück weit auf
        double along = (py + Hashing.Unit(seed, fibre, 0, 9) * 32) % 32;
        bool crack = Hashing.Unit(seed, fibre, 0, 10) < 0.2 * cracked && along < 9 + 17 * Hashing.Unit(seed, fibre, 0, 11);
        if (crack) tone -= 40 + 22 * Hashing.Unit(seed, fibre, 1, 9); else if (Hashing.Unit(seed, Wrap(fibre + 1, 32), 0, 10) < 0.2 * cracked) tone += 14; // die Kante daneben fängt Licht
        if (knot < 1.7) tone -= 58; else if (knot < 3) tone -= 24; else if (knot < 4) tone += 9;
        double k = System.Math.Clamp(1 + tone / 130, 0.3, 1.3), warm = Fbm(seed + 19, x, y, 32) * 7;
        return Rgb(c.R * k + warm, c.G * k + warm * 0.3, c.B * k - warm * 0.6);
    }

    /// <summary>Bruchfläche: kurze Splitter in hellem und morschem Braun durcheinander, zur Mitte dunkler.</summary>
    private static Texel BrokenWood(int px, int py)
    {
        const int seed = 13940;
        double x = px + 0.5, y = py + 0.5, d = System.Math.Sqrt((x - 16) * (x - 16) + (y - 16) * (y - 16));
        int cell = Wrap((int)System.Math.Floor(x / 1.6 + Value(seed, x, y, 8) * 1.4), 20), run = Wrap((int)System.Math.Floor(y / 2.6 + Hashing.Unit(seed, cell, 0, 1) * 5), 13);
        double tone = (Hashing.Unit(seed, cell, run, 2) - 0.5) * 78 + (Hashing.Unit(seed, px, py, 3) - 0.5) * 18 - 30 * System.Math.Clamp(1 - d / 11, 0, 1);
        if (Hashing.Unit(seed, cell, run, 4) < 0.16) tone -= 44;
        double k = System.Math.Clamp(1 + tone / 130, 0.3, 1.45);
        return Rgb(142 * k, 116 * k, 84 * k);
    }

    /// <summary>Hirnholz des trockenen Stamms: matte Jahresringe, von Rissen aus der Mitte gesprengt.</summary>
    private static Texel DryEnd(int px, int py)
    {
        const int seed = 13950;
        double x = px - 15.5, y = py - 15.5, d = System.Math.Sqrt(x * x + y * y) + Value(seed, px, py, 16) * 1.6, a = System.Math.Atan2(y, x);
        double tone = System.Math.Sin(d * 1.9) * 13 + (Hashing.Unit(seed, px, py, 1) - 0.5) * 14 - (System.Math.Max(System.Math.Abs(x), System.Math.Abs(y)) > 14.5 ? 34 : 0);
        for (int k = 0; k < 4; k++)
        {
            double at = k * 1.65 + Hashing.Unit(seed, k, 0, 2) * 1.1 - System.Math.PI + 0.3, off = System.Math.Abs(System.Math.IEEERemainder(a - at + Value(seed + k, px, py, 8) * 0.12, System.Math.Tau)) * d;
            if (off < 0.85 && d < 8 + 7 * Hashing.Unit(seed, k, 0, 3)) tone -= 70;
        }
        double t = System.Math.Clamp(1 + tone / 130, 0.3, 1.3);
        return Rgb(158 * t, 142 * t, 116 * t);
    }

    /// <summary>Frisch gespalten ist auch trockenes Holz innen heller und wärmer als außen.</summary>
    private static Texel DrySplit(int px, int py)
    {
        var c = WeatheredWood(13960, (178, 152, 112), px, py, 0.35);
        return Rgb(c.R + 6, c.G + 2, c.B - 4);
    }

    /// <summary>Symbol des trockenen Feuerholzes: wie Feuerholz, vergraut.</summary>
    private static Texel DryStick(int px, int py)
    {
        var c = PixelHi(BlockRegistry.TileFirewood, px, py);
        if (c.A == 0) return c;
        double grey = c.R * 0.35 + c.G * 0.45 + c.B * 0.2;
        var t = Rgb(c.R + (grey * 1.12 + 10 - c.R) * 0.7, c.G + (grey * 1.06 + 8 - c.G) * 0.7, c.B + (grey * 0.94 + 6 - c.B) * 0.7);
        return (t.R, t.G, t.B, c.A);
    }
}
