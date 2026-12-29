using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Maps;

/// <summary>
/// Farben der Karte aus den Kacheln der Blöcke. Gras und Laub färben sich nach dem Klima wie in der Welt (gleiche Töne wie der Shader in
/// BlockMaterials), Wasser wird nach unten hin dunkler. Jahreszeiten zählen nicht: Die Karte soll das ganze Jahr gleich lesbar sein.
/// </summary>
public static class MapPalette
{
    // Durchschnitt der Oberseite je Block, 0 = noch nicht gerechnet. Zwei Threads rechnen höchstens dasselbe aus.
    private static readonly int[] Base = new int[ushort.MaxValue + 1];

    /// <summary>Durchschnittsfarbe der Oberseite (0xRRGGBB), durchsichtige Punkte zählen nicht.</summary>
    public static int BaseColor(ushort block)
    {
        int known = Base[block];
        if (known != 0) return known & 0xFFFFFF;
        var def = BlockRegistry.Get(block);
        var tile = TextureAtlas.BuildTileRgba(def.TileTop);
        double r = 0, g = 0, b = 0, n = 0;
        for (int i = 0; i < tile.Length; i += 4)
        {
            if (tile[i + 3] < 128) continue;
            r += Linear(tile[i]); g += Linear(tile[i + 1]); b += Linear(tile[i + 2]);
            n++;
        }
        int rgb = n == 0 ? 0x808080 : Pack(r / n, g / n, b / n);
        Base[block] = rgb | 1 << 24;
        return rgb;
    }

    // Schon gerechnete Farben nach Block, Klima und Wiesenton: oben der Schlüssel, unten 24 Bit Farbe; ein Eintrag wird immer ganz geschrieben
    private static readonly ulong[] Known = new ulong[1 << 14];

    /// <summary>
    /// Farbe einer Säule. <paramref name="temperature"/> und <paramref name="rain"/> wie in <see cref="ColumnClimate"/> (1 bis 255, 0 bis 255),
    /// <paramref name="patch"/> die Wiesenfläche 1 bis 31. Fast immer steht die Farbe schon in der Tabelle.
    /// </summary>
    internal static int ColorOf(MapColumn column, int temperature, int rain, int patch)
    {
        if (BlockRegistry.IsLiquid((ushort)column.Block)) return Water[System.Math.Max(0, column.Top - column.Ground)];
        ulong key = (ulong)column.Block << 21 | (uint)temperature << 13 | (uint)rain << 5 | (uint)patch;
        ref ulong slot = ref Known[(int)(key * 0x9E3779B97F4A7C15UL >> 50)];
        ulong known = slot;
        if (known >> 24 == key + 1) return (int)(known & 0xFFFFFF);
        int rgb = ColorOf(column, (temperature - 1) / 254.0 * (ColumnClimate.MaxTemperature - ColumnClimate.MinTemperature) + ColumnClimate.MinTemperature,
            rain / 255.0, (patch - 16) / 15.0);
        slot = key + 1 << 24 | (uint)rgb;
        return rgb;
    }

    /// <summary>
    /// Farbe einer Säule als 0xRRGGBB. <paramref name="temperature"/> in °C und <paramref name="rain"/> 0..1 sind das Klima dort,
    /// <paramref name="meadow"/> −1..1 der Ton der Wiesenfläche (<see cref="ColumnClimate.Patch"/>).
    /// </summary>
    public static int ColorOf(MapColumn column, double temperature, double rain, double meadow)
    {
        ushort block = (ushort)column.Block; // ohne den Schnee-Merker
        if (BlockRegistry.IsLiquid(block)) return WaterColor(column.Top - column.Ground);
        int rgb = BaseColor(block);
        var def = BlockRegistry.Get(block);
        bool leaves = def.Material == BlockMaterial.Leaves;
        if (def.SeasonTinted || leaves) rgb = Tint(rgb, temperature, rain, meadow, leaves);
        return (column.Block & MapGround.Snowy) != 0 ? Mix(rgb, 0xF1F4F7, 0.82) : rgb;
    }

    /// <summary>Wasser: über dem flachen Grund hell und grünlich, ab etwa 20 Blöcken Tiefe dunkelblau.</summary>
    public static int WaterColor(int depth) => Mix(0x24507A, 0x7FB4B0, System.Math.Exp(-System.Math.Max(0, depth - 1) / 6.0));

    private static readonly int[] Water = [.. Enumerable.Range(0, 256).Select(WaterColor)];

    private static int Tint(int rgb, double temperature, double rain, double meadow, bool leaves)
    {
        double r = Linear((byte)(rgb >> 16)), g = Linear((byte)(rgb >> 8)), b = Linear((byte)rgb);
        double green = System.Math.Clamp((g - System.Math.Max(r, b)) * 5, 0, 1) * 0.7;
        double lum = r * 0.3 + g * 0.59 + b * 0.11;
        // gemäßigt, Steppe, Regenwald, Tundra (wie climate_color im Shader)
        double cr = 0.36, cg = 0.53, cb = 0.22;
        void To(double tr, double tg, double tb, double k) => (cr, cg, cb) = (cr + (tr - cr) * k, cg + (tg - cg) * k, cb + (tb - cb) * k);
        To(0.64, 0.58, 0.30, Smooth(0.42, 0.16, rain) * Smooth(2, 14, temperature));
        To(0.16, 0.50, 0.15, Smooth(0.6, 0.85, rain) * Smooth(16, 24, temperature));
        To(0.47, 0.50, 0.37, Smooth(4, -8, temperature));
        if (leaves)
        {
            To(0.54, 0.68, 0.18, 0.45);
            (cr, cg, cb) = (cr * 1.45, cg * 1.45, cb * 1.45);
        }
        else if (meadow > 0) To(0.64, 0.60, 0.28, meadow * 0.6);
        else To(0.17, 0.41, 0.13, -meadow * 0.55);
        double k = lum * 2.2;
        return Pack(r + (cr * k - r) * green, g + (cg * k - g) * green, b + (cb * k - b) * green);
    }

    private static double Smooth(double a, double b, double x)
    {
        double t = System.Math.Clamp((x - a) / (b - a), 0, 1);
        return t * t * (3 - 2 * t);
    }

    public static int Mix(int a, int b, double k)
    {
        int One(int shift) => (int)System.Math.Round((a >> shift & 255) + ((b >> shift & 255) - (a >> shift & 255)) * k);
        return One(16) << 16 | One(8) << 8 | One(0);
    }

    private static readonly double[] ToLinear = [.. Enumerable.Range(0, 256).Select(v => System.Math.Pow(v / 255.0, 2.2))];

    private static double Linear(byte v) => ToLinear[v];

    private static int Pack(double r, double g, double b)
    {
        static int One(double v) => (int)System.Math.Round(255 * System.Math.Pow(System.Math.Clamp(v, 0, 1), 1 / 2.2));
        return One(r) << 16 | One(g) << 8 | One(b);
    }
}
