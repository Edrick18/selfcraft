using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Frisch gespaltenes und gesägtes Holz je Holzart (<see cref="LaidLogs.Inside"/>): helle, lange Fasern von oben nach unten in der Farbe der Bretter dieses Holzes, aber
/// ohne Fugen; einzelne Fasern sind ausgerissen, hier und da läuft eine um einen Ast herum.
/// </summary>
public static partial class TextureAtlas
{
    private static bool IsSplitWood(int tile) => tile >= BlockRegistry.TileSplit0 && tile < BlockRegistry.TileSplit0 + BlockRegistry.SplitTiles;

    private static Texel SplitWood(int wood, int px, int py)
    {
        if (wood >= LaidLogs.WoodCount) return PeeledWood((wood - LaidLogs.WoodCount) / 2, (wood - LaidLogs.WoodCount) % 2 == 1, px, py);
        int seed = 12800 + wood * 40;
        var c = Average16(BlockRegistry.Get(Trees.PlanksOf(LaidLogs.LogOf((ushort)(LaidLogs.From + wood * 4)))).TileSide);
        double x = px + 0.5, y = py + 0.5;
        // ein Ast, an dem die Fasern vorbeilaufen
        double kx = 6 + Hashing.Unit(seed, 1, 0, 0) * 20, ky = 6 + Hashing.Unit(seed, 2, 0, 0) * 20, dx = x - kx, dy = y - ky;
        double knot = System.Math.Sqrt(dx * dx * 1.9 + dy * dy * 0.6);
        double line = x + Value(seed + 3, x, y, 16) * 1.6 + dx / (1 + knot * knot * 0.3) * 1.5;
        int fibre = Wrap((int)System.Math.Floor(line * 1.25), 40);
        int run = (py + (int)(Hashing.Unit(seed, fibre, 0, 4) * 32)) % 32 / 9; // Fasern reißen ab
        double tone = (Hashing.Unit(seed, fibre, 0, 5) - 0.5) * 30 + (Hashing.Unit(seed, fibre, run, 6) - 0.5) * 26 + Fbm(seed + 7, x, y, 16) * 12 + (Hashing.Unit(seed, px, py, 8) - 0.5) * 12;
        if (Hashing.Unit(seed, fibre, run, 9) < 0.07) tone -= 26; // ausgerissene Faser
        else if (Hashing.Unit(seed, fibre, run, 9) > 0.94) tone += 20;
        if (knot < 1.6) tone -= 46; else if (knot < 2.7) tone -= 22;
        // frisch ist es heller und wärmer als ein Brett, das schon gelegen hat
        double k = System.Math.Max(0.25, 1.1 + tone / 140);
        return Rgb(c.R * k + 8, c.G * k + 5, c.B * k);
    }

    /// <summary>
    /// Ein geschälter Stamm: heller, glatter Splint mit den flachen Bahnen des Messers, dazwischen dünne Reste der inneren Rinde. Das Hirnholz ist das des
    /// Stamms ohne den dunklen Rand.
    /// </summary>
    private static Texel PeeledWood(int barked, bool end, int px, int py)
    {
        ushort item = LaidLogs.PeeledItems[barked], log = LaidLogs.LogOf(item);
        if (end)
        {
            // die Ringe etwas vergrößert, so fällt der Rand aus Rinde weg
            static int In(int v) => (int)System.Math.Clamp(15.5 + (v - 15.5) * 0.8, 0, 31);
            var ring = PixelHi(BlockRegistry.Get(log).TileTop, In(px), In(py));
            double rim = System.Math.Max(System.Math.Abs(px - 15.5), System.Math.Abs(py - 15.5)) > 14.6 ? 0.93 : 1.03;
            return Rgb(ring.R * rim, ring.G * rim, ring.B * rim);
        }
        int seed = 12900 + barked * 50;
        var c = Average16(BlockRegistry.Get(Trees.PlanksOf(log)).TileSide);
        double x = px + 0.5, y = py + 0.5;
        // Bahnen des Messers: je fünf bis sieben Bildpunkte breit, zu einer Kante hin dunkler, unterschiedlich lang gezogen
        double lane = (x + Value(seed, x, y, 16) * 1.2) / 6.4;
        int strip = Wrap((int)System.Math.Floor(lane), 5 * (1 + _moreX));
        double within = lane - System.Math.Floor(lane);
        int cut = (py + (int)(Hashing.Unit(seed, strip, 0, 1) * 32)) % SpanY / 16;
        double tone = (Hashing.Unit(seed, strip, cut, 2) - 0.5) * 16 - within * 11 + Streak(seed + 5, x, y, 4, 16) * 8 + Streak(seed + 6, x, y, 1, 16) * 7 + (Hashing.Unit(seed, px, py / 3, 3) - 0.5) * 9;
        // zwei kleine Astansätze
        for (int k = 0; k < 2 * (1 + _moreY); k++)
        {
            double dx = x - (px / TileSize * TileSize + 5 + Hashing.Unit(seed, k, 1 + px / TileSize * 3, 4) * 22), dy = y - (6 + k * 16 - (k & 1) * 2 + Hashing.Unit(seed, k, 2, 4) * 6), far = System.Math.Sqrt(dx * dx * 1.6 + dy * dy * 0.8);
            if (far < 1.5) tone -= 34; else if (far < 2.6) tone -= 13;
        }
        // stehen gebliebene Fasern der inneren Rinde
        bool bast = within > 0.82 && Hashing.Unit(seed, strip, (py + strip * 11) % SpanY / 5, 6) < 0.34;
        double light = System.Math.Max(0.3, 1.2 + tone / 140);
        return bast ? Rgb(c.R * 0.86 + 6, c.G * 0.7, c.B * 0.56) : Rgb(c.R * light + 14, c.G * light + 12, c.B * light + 8);
    }
}
