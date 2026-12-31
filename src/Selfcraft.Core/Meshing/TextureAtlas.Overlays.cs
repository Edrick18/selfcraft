using System.Collections.Concurrent;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Die Kacheln der Auflagen (<see cref="Overlays"/>), in der Reihenfolge ihrer Bildnummern, dahinter die Schnitzereien und die Symbole der Gegenstände. Gezeichnetes
/// ist weiß, die Farbe gibt der Shader; Bewuchs, Schmutz und Rost haben ihre eigene. Durchsichtige Stellen behalten die Farbe daneben, sonst zögen verkleinerte Bilder dunkle Ränder.
/// </summary>
public static partial class TextureAtlas
{
    private static readonly ConcurrentDictionary<int, Texel[]> OverlayTiles = new();
    private static readonly ConcurrentDictionary<int, Ink> OverlayInks = new();

    private static Texel? OverlayTexel(int tile, int x, int y)
    {
        int k = tile - BlockRegistry.TileOverlay0;
        return k < 0 || k >= Overlays.TileCount ? null : OverlayTiles.GetOrAdd(k, PaintOverlay)[y * TileSize + x];
    }

    /// <summary>Höhe 0–3 eines Reliefs an einem Pixel; bis ein Pixel über den Rand hinaus gilt das Nachbarfeld desselben Bilds, außerhalb 0.</summary>
    internal static int ReliefHeight(int image, int u, int v)
    {
        var look = Overlays.LookOf(image);
        int cell = (image - look.First) % look.Cells;
        return (int)ReliefInk(look)[cell % look.Wide * TileSize + u, cell / look.Wide * TileSize + v];
    }

    private static Ink ReliefInk(OverlayLook look) => OverlayInks.GetOrAdd(look.First, _ => Raised(look.Key, look.Wide, look.High));

    private static Texel[] PaintOverlay(int k)
    {
        var tile = new Texel[TileSize * TileSize];
        System.Func<int, int, Texel> at;
        if (k >= Overlays.IconTiles) at = OverlayIcon(k - Overlays.IconTiles);
        else if (k >= Overlays.CarvingTiles)
        {
            var cut = Carving(k - Overlays.CarvingTiles);
            // Senkrecht geht der Stamm weiter; waagerecht endet das Muster an der Kante
            at = (x, y) => Hewn((a, b) => cut[System.Math.Clamp(a, 0, 31), Wrap(b, 32)], x, y, 2, (36, 20, 8), 0.2);
        }
        else
        {
            var look = Overlays.LookOf(k + 1);
            int cell = k + 1 - look.First, variant = cell / look.Cells, col = cell % look.Cells % look.Wide, row = cell % look.Cells / look.Wide;
            if (look.Group == OverlayGroup.Relief)
            {
                var ink = ReliefInk(look);
                at = (x, y) => Hewn((a, b) => ink[col * 32 + a, row * 32 + b], x, y, 0, (12, 12, 14), 0.13);
            }
            else if (look.Group == OverlayGroup.Road) // Paket Garden: satte Farbe, vom Fahren etwas abgerieben
            {
                var ink = OverlayInks.GetOrAdd(look.First, _ => RoadMark(look.Key, look.Wide, look.High));
                at = (x, y) => RoadPaint(ink, col * 32 + x, row * 32 + y);
            }
            else if (Overlays.IsDrawn(look.Group))
            {
                var ink = OverlayInks.GetOrAdd(look.First, _ => Drawing(look.Key, look.Wide, look.High));
                at = (x, y) => Rubbed(ink, col * 32 + x, row * 32 + y, look.First);
            }
            else if (look.Group == OverlayGroup.Leather) at = StitchedLeather;
            else at = Spread(look, variant, row);
        }
        for (int y = 0; y < TileSize; y++)
        for (int x = 0; x < TileSize; x++)
            tile[y * TileSize + x] = at(x, y);
        return tile;
    }

    private static Texel Over(double r, double g, double b, double a) => (Clamp(r), Clamp(g), Clamp(b), Clamp(a * 255));

    /// <summary>Farbe, mit der Hand auf rauen Grund gerieben: körnig, an den Rändern ausgefranst.</summary>
    private static Texel Rubbed(Ink ink, int x, int y, int seed)
    {
        double a = ink[x, y];
        if (a <= 0) return (255, 255, 255, 0);
        double grain = Hashing.Unit(seed, x, y, 1), rough = Hashing.Unit(977, x / 2, y / 2, 2);
        a *= 0.94 - grain * 0.2 - (rough < 0.16 ? 0.28 : 0);
        if (a < 0.45) a *= 0.55 + grain * 0.7;
        double v = 255 - Hashing.Unit(seed, x, y, 3) * 26;
        return Over(v, v, v, a);
    }

    /// <summary>Licht und Schatten einer flachen Schnitzerei: hell, wo eine Stufe nach links oben schaut, dunkel nach rechts unten, unter <paramref name="ground"/> dunkler.</summary>
    private static Texel Hewn(System.Func<int, int, double> h, int x, int y, double ground, (int R, int G, int B) dark, double depth)
    {
        double here = h(x, y);
        double light = here - (h(x - 1, y) + h(x, y - 1)) / 2 - (here - (h(x + 1, y) + h(x, y + 1)) / 2);
        double shade = light * (ground > 0 ? 0.17 : 0.25) + (here - ground) * (here < ground ? depth : ground > 0 ? 0.05 : 0) - (ground == 0 && here == 0 ? depth : 0);
        shade += (Hashing.Unit(1733, x, y, 0) - 0.5) * 0.05;
        return shade >= 0 ? Over(255, 246, 228, System.Math.Min(0.36, shade * 0.75)) : Over(dark.R, dark.G, dark.B, System.Math.Min(0.72, -shade));
    }

    // ---------------- Bewuchs, Schmutz, Rost, Putz, Papier, Spuren ----------------

    /// <summary>0 am Rand der Kachel, 1 ab <paramref name="wide"/> Pixeln davon entfernt: Damit bleiben Flecken im Bild und enden nicht an der Kante.</summary>
    private static double Inner(double x, double y, double wide) =>
        System.Math.Clamp(System.Math.Min(System.Math.Min(x, y), System.Math.Min(32 - x, 32 - y)) / wide, 0, 1);

    private static double Near(double a, double from, double to) => System.Math.Clamp((a - from) / (to - from), 0, 1);

    private static System.Func<int, int, Texel> Spread(OverlayLook look, int variant, int row)
    {
        int seed = 52000 + look.First * 37 + variant * 1009;
        string key = look.Key;
        return key switch
        {
            "moss" => (x, y) => MossOn(seed, x, y, 1.1 - (1 - Inner(x + 0.5, y + 0.5, 4)) * 0.62), // reicht bis an den Rand: Nachbarfelder wachsen zusammen
            "moss_spotty" => (x, y) => MossOn(seed, x, y, MossClumps(seed, x + 0.5, y + 0.5)),
            "lichen_grey" => (x, y) => Rosettes(seed, x, y, 11, (152, 164, 138), (104, 118, 96)),
            "lichen_yellow" => (x, y) => Rosettes(seed, x, y, 8, (178, 162, 84), (130, 113, 52)),
            "lichen_rust" => (x, y) => Rosettes(seed, x, y, 9, (166, 104, 60), (118, 68, 40)),
            "mold" => (x, y) => MoldOn(seed, x, y, 0.75),
            "mold_spotty" => (x, y) => MoldOn(seed, x, y, 0.3),
            "mold_sparse" => (x, y) => MoldOn(seed, x, y, 0),
            "dead_fungi" => Fungi(variant),
            "barnacles" => (x, y) => Barnacle(seed, x, y),
            "grime" => (x, y) => Smear(seed, x, y, 0.42),
            "grime_low" => (x, y) => Smear(seed, x, y, System.Math.Pow(System.Math.Max(0, (y - 8) / 24.0), 1.3) * 1.25 - 0.1),
            "grime_high" => (x, y) => Smear(seed, x, y, System.Math.Pow(System.Math.Max(0, (22 - y) / 22.0), 1.4) * 1.25 - 0.1 + Value(seed, x + 0.5, 0.5, 4) * 0.2 * Near(y, 26, 4)),
            "soil" => (x, y) => Crumbs(seed, x, y),
            "pebbles" or "pebbles_wet" => (x, y) => Stones(52600 + variant * 1009, x, y),
            "dust" => (x, y) => DustOn(seed, x, y, 0.62),
            "dust_light" => (x, y) => DustOn(seed, x, y, 0.3),
            "dust_sparse" => Fluff(seed),
            "rust" => (x, y) => RustOn(seed, x, y, 0.55 + Fbm(seed, x + 0.5, y + 0.5) * 1.1 - (1 - Inner(x, y, 6)) * 0.35),
            "rust_drip" => (x, y) => RustOn(seed, x, y, Drips(seed, x, y)),
            "rust_run" => (x, y) => RustOn(seed + row, x, y, Run(x, y + row * 32)),
            "track_shoe" or "track_foot" or "track_wolf" or "track_deer" or "track_bear" or "track_hare" or "track_bird" => Track(key),
            "paper" or "paper_lifted" or "paper_torn" or "paper_scraps" => Sheet(seed, key),
            _ => PlasterOn(seed, key),
        };
    }

    /// <summary>Für fleckiges Moos: unregelmäßige Inseln, verstreut bis nahe an den Rand, damit Nachbarfelder nicht wie ein Raster gleicher Kleckse aussehen.</summary>
    private static double MossClumps(int seed, double x, double y) =>
        0.56 + Fbm(seed + 40, x, y, 8) * 3.2 + (Hashing.Unit(seed, (int)x, (int)y, 13) - 0.5) * 0.3 - (1 - Inner(x, y, 4)) * 0.7;

    /// <summary>Moospolster: kleine Kissen, von links oben hell. <paramref name="much"/>: wie viel der Fläche bedeckt ist.</summary>
    private static Texel MossOn(int seed, int px, int py, double much)
    {
        double x = px + 0.5, y = py + 0.5;
        double spread = Fbm(seed, x, y) * 1.25 + much - 0.5 + (Hashing.Unit(seed, px, py, 5) - 0.5) * 0.35;
        double Height(double a, double b) => -Cells(seed + 7, a, b, 4).D1 * 0.6 + Value(seed + 8, a, b, 2) * 0.5;
        double light = Relief(Height, x, y) * 9 + Value(seed + 9, x, y, 8) * 12 + (Hashing.Unit(seed, px, py, 6) - 0.5) * 16 - (spread < 0.16 ? 14 : 0);
        double old = Near(Value(seed + 11, x, y, 16), 0, 0.7); // ältere Polster gelblicher
        return Over(58 + old * 17 + light, 86 + old * 9 + light * 1.1, 38 + old * 3 + light * 0.7, spread > 0 ? 1 : 0);
    }

    /// <summary>Krustenflechten: runde Scheiben mit hellem, gelapptem Rand.</summary>
    private static Texel Rosettes(int seed, int px, int py, int count, (int R, int G, int B) pale, (int R, int G, int B) deep)
    {
        double x = px + 0.5, y = py + 0.5, best = -9, size = 1;
        for (int k = 0; k < count; k++)
        {
            double r = 1.6 + System.Math.Pow(Hashing.Unit(seed, k, 3, 0), 2) * 5.6;
            double cx = r + 1 + Hashing.Unit(seed, k, 1, 0) * (30 - 2 * r), cy = r + 1 + Hashing.Unit(seed, k, 2, 0) * (30 - 2 * r);
            double a = System.Math.Atan2(y - cy, x - cx), lobes = 1 + 0.16 * System.Math.Sin(a * 5 + k) + 0.1 * System.Math.Sin(a * 9 + k * 2);
            double inside = r * lobes - System.Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
            if (inside > best) (best, size) = (inside, r);
        }
        double rim = 1 - Near(best, 0.6, size * 0.55), n = (Hashing.Unit(seed, px, py, 5) - 0.5) * 22;
        bool hole = best > size * 0.55 && Hashing.Unit(seed, px, py, 6) < 0.3; // innen bröckelt sie
        return Over(deep.R + (pale.R - deep.R) * rim + n, deep.G + (pale.G - deep.G) * rim + n, deep.B + (pale.B - deep.B) * rim + n, best < -0.2 ? 0 : hole ? 0.35 : best < 0.4 ? 0.7 : 1);
    }

    /// <summary>Schimmel: Flecken aus lauter Pünktchen, außen weißlich, innen grünschwarz.</summary>
    private static Texel MoldOn(int seed, int px, int py, double much)
    {
        double x = px + 0.5, y = py + 0.5, d = -1;
        for (int k = 0; k < (much > 0.5 ? 9 : much > 0.1 ? 6 : 7); k++)
        {
            double r = much <= 0.1 ? 2.2 + Hashing.Unit(seed, k, 3, 0) * 1.6 : 3.5 + Hashing.Unit(seed, k, 3, 0) * (much > 0.5 ? 6 : 3.6);
            double cx = r + Hashing.Unit(seed, k, 1, 0) * (32 - 2 * r), cy = r + Hashing.Unit(seed, k, 2, 0) * (32 - 2 * r);
            d = System.Math.Max(d, 1 - System.Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / r);
        }
        double dot = Hashing.Unit(seed, px, py, 4), core = Near(d, 0.1, 0.65), n = (Hashing.Unit(seed, px, py, 5) - 0.5) * 24;
        double a = d <= 0 ? 0 : dot < 0.25 + d * 1.1 ? 0.55 + 0.4 * core : 0.22 * Near(d, 0, 0.3);
        return Over(158 - 104 * core + n, 164 - 96 * core + n, 142 - 90 * core + n, a);
    }

    /// <summary>Vertrocknete Baumpilze: halbe Teller in Stufen, mit Zuwachsringen.</summary>
    private static System.Func<int, int, Texel> Fungi(int variant)
    {
        (double X, double Y, double R)[] at = variant == 0 ? [(9, 9, 6.5), (20, 14, 7.5), (10, 20, 6), (22, 25, 5), (12, 28, 4)] : [(22, 8, 7), (11, 13, 6), (23, 19, 5.5), (12, 24, 7.5), (25, 28, 3.5)];
        return (px, py) =>
        {
            double x = px + 0.5, y = py + 0.5, shadow = 0;
            Texel? top = null;
            foreach (var (cx, cy, r) in at)
            {
                double dx = (x - cx) / r, dy = (y - cy) / (r * 0.55), d = System.Math.Sqrt(dx * dx + dy * dy);
                if (y >= cy - r * 0.32 && d <= 1)
                {
                    double ring = System.Math.Sin(d * 11) * 9, edge = d > 0.82 ? 38 : 0, n = (Hashing.Unit(6021, px, py, 0) - 0.5) * 16;
                    top = Over(138 + ring + edge + n - dy * 14, 126 + ring + edge + n - dy * 14, 106 + ring + edge * 0.8 + n - dy * 14, 1);
                }
                else if (dx * dx + (dy - 0.55) * (dy - 0.55) < 1.05 && y > cy) shadow = System.Math.Max(shadow, 0.62);
            }
            return top ?? Over(38, 30, 22, shadow);
        };
    }

    /// <summary>Seepocken: kleine Kegel mit dunkler Öffnung und Rippen.</summary>
    private static Texel Barnacle(int seed, int px, int py)
    {
        double x = px + 0.5, y = py + 0.5;
        Texel? top = null;
        double shadow = 0;
        for (int k = 0; k < 17; k++)
        {
            double r = 1.9 + Hashing.Unit(seed, k, 3, 0) * 2;
            double cx = r + 0.5 + Hashing.Unit(seed, k, 1, 0) * (31 - 2 * r), cy = r + 0.5 + Hashing.Unit(seed, k, 2, 0) * (31 - 2 * r);
            double dx = x - cx, dy = y - cy, d = System.Math.Sqrt(dx * dx + dy * dy) / r;
            if (d <= 1)
            {
                double rib = System.Math.Sin(System.Math.Atan2(dy, dx) * 7 + k) * 12, light = -(dx + dy) / r * 16, n = (Hashing.Unit(seed, px, py, k) - 0.5) * 10;
                double v = d < 0.34 ? 64 : 186 + rib + light + n - (d > 0.85 ? 34 : 0);
                top = Over(v, v * 0.98, v * 0.92, 1);
            }
            else if ((dx - 0.8) * (dx - 0.8) + (dy - 0.8) * (dy - 0.8) < r * r) shadow = 0.4;
        }
        return top ?? Over(70, 68, 62, shadow);
    }

    /// <summary>Schmutz, der an der Wand heruntergelaufen ist.</summary>
    private static Texel Smear(int seed, int px, int py, double much)
    {
        double x = px + 0.5, y = py + 0.5;
        double runs = Value(seed + 1, x, y / 6, 4) * 0.5 + Value(seed + 2, x, y / 4, 2) * 0.25, cloud = Fbm(seed + 3, x, y) * 0.9;
        double a = System.Math.Clamp(much * (0.95 + runs + cloud) + (Hashing.Unit(seed, px, py, 4) - 0.5) * 0.1, 0, 0.78);
        double n = (Hashing.Unit(seed, px, py, 5) - 0.5) * 14;
        return Over(50 + n, 42 + n, 30 + n, a < 0.05 ? 0 : a);
    }

    private static Texel Crumbs(int seed, int px, int py)
    {
        double x = px + 0.5, y = py + 0.5;
        double Height(double a, double b) => Fbm(seed + 1, a, b, 8) * 2.2 - Cells(seed + 2, a, b, 4).D1 * 0.5;
        double much = Fbm(seed, x, y) * 1.6 + 0.18 - (1 - Inner(x, y, 6)) * 0.8 + (Hashing.Unit(seed, px, py, 5) - 0.5) * 0.8;
        double light = Relief(Height, x, y) * 11 + (Hashing.Unit(seed, px, py, 6) - 0.5) * 18;
        return Over(84 + light, 67 + light, 51 + light, much > 0.05 ? 1 : much > -0.18 ? 0.4 : 0);
    }

    /// <summary>Lose Steinchen in mehreren Größen und Farben, mit Schatten nach rechts unten.</summary>
    private static Texel Stones(int seed, int px, int py)
    {
        double x = px + 0.5, y = py + 0.5, shadow = 0;
        Texel? top = null;
        for (int k = 0; k < 34; k++)
        {
            double r = 1.1 + System.Math.Pow(Hashing.Unit(seed, k, 3, 0), 2) * 2.3, flat = 0.7 + Hashing.Unit(seed, k, 4, 0) * 0.3, turn = Hashing.Unit(seed, k, 5, 0) * 3.1;
            double cx = r + 0.5 + Hashing.Unit(seed, k, 1, 0) * (31 - 2 * r), cy = r + 0.5 + Hashing.Unit(seed, k, 2, 0) * (31 - 2 * r);
            bool In(double a, double b, out double light)
            {
                double dx = a - cx, dy = b - cy, u = dx * System.Math.Cos(turn) + dy * System.Math.Sin(turn), v = (dy * System.Math.Cos(turn) - dx * System.Math.Sin(turn)) / flat;
                light = -(dx + dy) / r;
                return u * u + v * v < r * r;
            }
            if (In(x, y, out double lit))
            {
                double tone = 104 + Hashing.Unit(seed, k, 6, 0) * 74 + lit * 24 + (Hashing.Unit(seed, px, py, 7) - 0.5) * 10, warm = Hashing.Unit(seed, k, 7, 0) * 16 - 3;
                top = Over(tone + warm, tone + warm * 0.3, tone - warm, 1);
            }
            else if (In(x - 0.9, y - 0.9, out _)) shadow = 0.5;
        }
        return top ?? Over(40, 36, 32, shadow);
    }

    private static Texel DustOn(int seed, int px, int py, double much)
    {
        double x = px + 0.5, y = py + 0.5, n = (Hashing.Unit(seed, px, py, 5) - 0.5) * 16;
        double a = much * (0.85 + Fbm(seed, x, y) * 0.9) + (Hashing.Unit(seed, px, py, 4) - 0.5) * 0.14;
        return Over(150 + n, 144 + n, 132 + n, System.Math.Clamp(a, 0, 0.85));
    }

    /// <summary>Wollmäuse und einzelne Fasern.</summary>
    private static System.Func<int, int, Texel> Fluff(int seed)
    {
        var i = new Ink(1, 1) { Strength = 0.6 };
        for (int k = 0; k < 9; k++)
        {
            double cx = 5 + Hashing.Unit(seed, k, 1, 0) * 22, cy = 5 + Hashing.Unit(seed, k, 2, 0) * 22, turn = Hashing.Unit(seed, k, 3, 0) * 6;
            if (k < 3) i.Spiral(cx, cy, 0.4, 2 + k * 0.5, 1.6, 1.1, turn);
            else i.Spiral(cx, cy, 1.5, 3.5, 0.3 + Hashing.Unit(seed, k, 4, 0) * 0.3, 0.8, turn);
        }
        return (x, y) => Over(158, 152, 140, System.Math.Max(i[x, y], Hashing.Unit(seed, x, y, 9) < 0.05 ? 0.4 : 0));
    }

    private static Texel RustOn(int seed, int px, int py, double a)
    {
        double x = px + 0.5, y = py + 0.5, deep = Near(Fbm(seed + 5, x, y, 8), -0.4, 0.6), n = (Hashing.Unit(seed, px, py, 5) - 0.5) * 26;
        a = System.Math.Clamp(a + (Hashing.Unit(seed, px, py, 4) - 0.5) * 0.18, 0, 0.92);
        return Over(150 - deep * 60 + n, 86 - deep * 40 + n * 0.6, 48 - deep * 20 + n * 0.4, a < 0.08 ? 0 : a);
    }

    /// <summary>Oben ein Saum, daraus verschieden lange Tropfnasen.</summary>
    private static double Drips(int seed, int px, int py)
    {
        double a = Near(py, 8, 1) * 0.85 + Value(seed, px + 0.5, py + 0.5, 4) * 0.12 - 0.05;
        for (int k = 0; k < 7; k++)
        {
            double cx = 2.5 + k * 4.5 + (Hashing.Unit(seed, k, 1, 0) - 0.5) * 2.4, len = 9 + Hashing.Unit(seed, k, 2, 0) * 21, wide = 0.9 + Hashing.Unit(seed, k, 3, 0) * 0.9;
            double off = System.Math.Abs(px + 0.5 - cx) / wide, t = py / len;
            if (t < 1) a = System.Math.Max(a, (1 - off * 0.6) * (0.9 - t * 0.55));
        }
        return a;
    }

    /// <summary>Eine Rostfahne über drei Blöcke: oben schmal und dunkel, unten breit und blass.</summary>
    private static double Run(int px, int py)
    {
        double t = py / 96.0, sway = System.Math.Sin(py * 0.07) * 1.4, off = System.Math.Abs(px + 0.5 - 16 - sway), wide = 2.2 + System.Math.Sin(System.Math.Min(1, t * 1.6) * 1.5) * 7;
        double streak = System.Math.Sin(px * 1.9 + 0.6) * 0.16 + System.Math.Sin(px * 0.83) * 0.12;
        return py < 3 ? 0 : (1 - off / wide) * (1.35 - t * 1.15) + streak * Near(off, wide, wide * 0.4) - 0.06;
    }

    // ---- Putz ----

    /// <summary>Alter Putz: wo er noch hängt, eine helle, fein gekörnte Fläche, an den Bruchkanten Licht und Schatten.</summary>
    private static System.Func<int, int, Texel> PlasterOn(int seed, string key)
    {
        var cracks = new Ink(1, 1);
        if (key == "plaster_cracked") cracks.Line("0,9 5,11 9,8 13,13 18,14 21,19 26,18 32,22", 1.1).Line("13,13 12,18 15,23 13,32", 1).Line("18,14 21,8 19,3 22,0", 1).Line("9,8 8,3 10,0", 0.8).Line("26,18 28,12 32,10", 0.8).Line("15,23 21,26 23,32", 0.8);
        if (key == "plaster") cracks.Line("4,22 9,24 12,22", 0.7).Line("22,6 25,9", 0.7);
        double[] jag = [19, 14, 17, 9, 13, 11, 20, 16, 23, 18, 21, 12, 15, 10, 17, 14, 19];
        bool On(int px, int py)
        {
            double x = px + 0.5, y = py + 0.5, rough = Fbm(seed, x, y, 8) * 3.2 + Fbm(seed + 9, x, y, 16) * 3.4;
            switch (key)
            {
                case "plaster": return Fbm(seed, x, y, 8) < 0.62 || Inner(x, y, 4) < 1;
                case "plaster_cracked": return Fbm(seed, x, y, 8) < 0.6;
                case "plaster_rim": return System.Math.Min(System.Math.Min(x, y), System.Math.Min(32 - x, 32 - y)) < 6.5 + rough;
                case "plaster_zigzag":
                {
                    int k = (int)(x / 2);
                    double t = x / 2 - k, edge = jag[k] + (jag[System.Math.Min(16, k + 1)] - jag[k]) * t;
                    return y < edge + 2 + Value(seed, x, y, 2) * 0.8;
                }
                case "plaster_crumbled": return Fbm(seed, x, y, 8) * 1.1 + Value(seed + 4, x, y, 4) * 0.5 < 0.14 + (1 - Inner(x, y, 4)) * 0.4;
                case "plaster_damaged": return Fbm(seed, x, y, 16) * 1.6 + Value(seed + 4, x, y, 4) * 0.22 < 0.1 + (1 - Inner(x, y, 3)) * 0.35;
                default: return y > 21 + rough; // unten
            }
        }
        return (px, py) =>
        {
            // Rand der Kachel: Putz geht im nächsten Block weiter
            bool Here(int a, int b) => On(System.Math.Clamp(a, 0, 31), System.Math.Clamp(b, 0, 31));
            double x = px + 0.5, y = py + 0.5;
            if (!On(px, py)) return Over(30, 27, 24, Here(px - 1, py) || Here(px, py - 1) ? 0.55 : Here(px - 2, py - 1) || Here(px - 1, py - 2) ? 0.28 : 0);
            double v = 226 + Value(seed + 20, x, y, 8) * 9 + Value(seed + 21, x, y, 2) * 5 + (Hashing.Unit(seed, px, py, 5) - 0.5) * 12;
            if (!Here(px - 1, py) || !Here(px, py - 1)) v += 22;
            else if (!Here(px + 1, py) || !Here(px, py + 1)) v -= 40;
            v -= cracks[px, py] * 120;
            return Over(v, v * 0.99, v * 0.965, 1);
        };
    }

    // ---- Papier ----

    private static System.Func<int, int, Texel> Sheet(int seed, string key)
    {
        var shape = new Ink(1, 1);
        switch (key)
        {
            case "paper": shape.Poly("0,0 32,0 32,32 0,32"); break;
            case "paper_lifted": shape.Poly("0,0 32,0 32,9 29,15 30,22 25,24 21,31 14,28 9,32 0,32"); break;
            case "paper_torn": shape.Poly("0,0 32,0 32,13 27,11 24,16 20,14 17,21 13,17 10,24 6,20 3,23 0,18"); break;
            default: shape.Poly("3,4 13,2 15,9 9,13 4,11").Poly("19,8 28,5 30,15 23,18 18,14").Poly("6,20 14,17 17,26 10,30 5,27").Poly("22,23 29,22 28,29 23,30"); break;
        }
        bool On(int a, int b) => a < 0 || b < 0 || a > 31 || b > 31 ? key != "paper_scraps" && On(System.Math.Clamp(a, 0, 31), System.Math.Clamp(b, 0, 31)) : shape[a, b] > 0.5 - Value(seed, a + 0.5, b + 0.5, 2) * 0.35;
        return (px, py) =>
        {
            double x = px + 0.5, y = py + 0.5;
            if (!On(px, py)) return Over(34, 28, 20, On(px - 1, py) || On(px, py - 1) ? 0.45 : On(px - 1, py - 2) || On(px - 2, py - 1) ? 0.22 : 0);
            double stain = Near(Fbm(seed + 3, x, y), 0.05, 0.6), line = py % 8 == 3 && Value(seed + 4, x, y, 4) > -0.3 ? 9 : 0, n = (Hashing.Unit(seed, px, py, 5) - 0.5) * 9;
            double torn = !On(px + 1, py) || !On(px, py + 1) ? 26 : 0; // die Bruchkante ist heller
            double curl = key == "paper_lifted" && !On(px + 3, py + 2) ? -30 : 0;
            double v = n - line + torn + curl;
            return Over(204 - stain * 40 + v, 184 - stain * 50 + v, 142 - stain * 52 + v, 1);
        };
    }

    // ---- Spuren ----

    /// <summary>Zwei Tritte, die im Bild nach oben laufen: eingedrückt, also dunkel mit hellem Rand rechts unten.</summary>
    private static System.Func<int, int, Texel> Track(string key)
    {
        var i = new Ink(1, 1);
        void Twice(System.Action<double, double, int> step) { step(9.5, 23, -1); step(22.5, 9, 1); }
        switch (key)
        {
            case "track_shoe":
                Twice((x, y, s) => i.Fill([(x - 2.4, y - 5.5), (x, y - 7), (x + 2.6, y - 5.4), (x + 2.9, y - 1.5), (x + 1.9, y + 1.8), (x - 1.9, y + 1.8), (x - 2.8, y - 1.5)], 1, 0).Box(x - 1.9, y + 3, x + 2, y + 6.4));
                break;
            case "track_foot":
                Twice((x, y, s) =>
                {
                    i.Disc(x, y - 1.4, 2.9, 2.6).Disc(x + s * 0.5, y + 1.6, 1.6, 2.6).Disc(x, y + 4.8, 2, 2.1);
                    for (int t = 0; t < 5; t++) i.Disc(x - s * (2.6 - t * 1.35), y - 5.2 + t * t * 0.12, t == 0 ? 1.15 : 0.8);
                });
                break;
            case "track_wolf":
            case "track_bear":
                Twice((x, y, s) =>
                {
                    bool bear = key == "track_bear";
                    double k = bear ? 1.35 : 1;
                    i.Disc(x, y + 1.6, 2.7 * k, (bear ? 1.7 : 2) * k);
                    if (bear) i.Disc(x, y + 5.2, 2.3, 2);
                    for (int t = 0; t < (bear ? 5 : 4); t++)
                    {
                        double a = bear ? (t - 2) * 0.42 : (t - 1.5) * 0.52, r = bear ? 5.4 : 4.6;
                        i.Disc(x + System.Math.Sin(a) * r, y + 1 - System.Math.Cos(a) * r, bear ? 1.15 : 1.1, 1.4);
                        i.Disc(x + System.Math.Sin(a) * (r + 2.5), y + 1 - System.Math.Cos(a) * (r + 2.5), 0.55);
                    }
                });
                break;
            case "track_deer":
                Twice((x, y, s) => i.Curve($"{F(x - 0.7)},{F(y - 4.6)} {F(x - 2.1)},{F(y - 1)} {F(x - 1.7)},{F(y + 3)}", 1.5, 2.4).Curve($"{F(x + 0.7)},{F(y - 4.6)} {F(x + 2.1)},{F(y - 1)} {F(x + 1.7)},{F(y + 3)}", 1.5, 2.4));
                break;
            case "track_hare":
                i.Disc(9, 11, 1.9, 4).Disc(22, 9, 1.9, 4).Disc(15, 21, 1.5, 2.1).Disc(16.5, 27.5, 1.5, 2.1);
                break;
            default: // Vogel
                foreach (var (x, y) in ((double, double)[])[(9, 26), (22, 18), (10, 9)]) i.Stroke([(x, y + 3), (x, y - 5)], 1.2, 0.9).Stroke([(x, y), (x - 3.6, y - 3.8)], 1.1, 0.8).Stroke([(x, y), (x + 3.6, y - 3.8)], 1.1, 0.8);
                break;
        }
        return (x, y) =>
        {
            double a = i[x, y], rim = System.Math.Max(0, System.Math.Max(i[x - 1, y - 1], i[x - 1, y]) - a), n = Hashing.Unit(8123, x, y, 0) * 0.12;
            return a > 0.12 || rim < 0.2 ? Over(34, 26, 18, a * (0.56 - n)) : Over(238, 228, 206, rim * 0.24);
        };
    }

    private static string F(double v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

    // ---------------- Symbole der Gegenstände ----------------

    /// <summary>
    /// Haut der Gegenstände (<see cref="Items.OverlayItems"/>): deckende Stoffe für ihre Körper (<c>Models.Walls.cs</c>), aus denselben Mustern wie die Auflagen.
    /// </summary>
    private static System.Func<int, int, Texel> OverlayIcon(int k)
    {
        // Muster auf deckendem Grund
        static System.Func<int, int, Texel> On(System.Func<int, int, Texel> over, int r, int g, int b, int seed, int noise) => (x, y) =>
        {
            var c = over(x, y);
            double a = c.A / 255.0, n = (Hashing.Unit(seed, x, y, 0) - 0.5) * noise + Value(seed + 1, x + 0.5, y + 0.5, 4) * noise * 0.5;
            return Over(c.R * a + (r + n) * (1 - a), c.G * a + (g + n) * (1 - a), c.B * a + (b + n) * (1 - a), 1);
        };
        if (k >= OverlayItems.Singles)
        {
            var (r, g, b) = Overlays.HueRgb(Overlays.Plaster0 + k - OverlayItems.Singles);
            return (x, y) =>
            {
                double v = 0.96 + Value(8200, x + 0.5, y + 0.5, 4) * 0.07 + (Hashing.Unit(8201, x, y, 0) - 0.5) * 0.09 - (Hashing.Unit(8202, x, y, 0) < 0.05 ? 0.14 : 0);
                return Over(r * v, g * v, b * v, 1);
            };
        }
        switch (OverlayItems.First + k)
        {
            case OverlayItems.Moss: return On((x, y) => (Texel)(Clamp(MossOn(8350, x, y, 3).R * 0.8), Clamp(MossOn(8350, x, y, 3).G * 0.8), Clamp(MossOn(8350, x, y, 3).B * 0.8), 255), 48, 70, 30, 8350, 20);
            case OverlayItems.Lichen: return On((x, y) => Rosettes(8351, x, y, 14, (168, 180, 150), (118, 132, 106)), 128, 128, 122, 8351, 22);
            case OverlayItems.Mold: return On((x, y) => MoldOn(8352, x, y, 1), 146, 152, 126, 8352, 36);
            case OverlayItems.DeadFungi: // Jahresringe eines vertrockneten Baumpilzes
                return (x, y) =>
                {
                    double d = System.Math.Sqrt((x - 16) * (x - 16) + (y - 16) * (y - 16)) + Value(8353, x + 0.5, y + 0.5, 4) * 1.4, n = (Hashing.Unit(8354, x, y, 0) - 0.5) * 16;
                    double v = System.Math.Sin(d * 1.3) * 16 + n - (d > 13 ? -26 : 0);
                    return Over(128 + v, 104 + v, 78 + v * 0.9, 1);
                };
            case OverlayItems.Barnacles: // gefurchte Kalkplatten
                return (x, y) =>
                {
                    double n = (Hashing.Unit(8331, x, y, 0) - 0.5) * 18 + (Hashing.Unit(8332, x / 2, 0, 0) - 0.5) * 44;
                    return Over(200 + n, 196 + n, 182 + n, 1);
                };
            case OverlayItems.Pebbles: return On((x, y) => (0, 0, 0, 0), 146, 138, 126, 8343, 30);
            case OverlayItems.PaperScraps: // unlesbare Zeilen auf vergilbtem Papier
                return (x, y) =>
                {
                    double n = Value(8320, x + 0.5, y + 0.5, 8) * 12 + (Hashing.Unit(8321, x, y, 0) - 0.5) * 8;
                    bool ink = y % 4 == 2 && Hashing.Unit(8322, x / 3, y, 0) < 0.72 && Hashing.Unit(8323, x, y, 0) < 0.85;
                    return ink ? Over(96 + n, 78 + n, 58 + n, 1) : Over(218 + n, 202 + n, 164 + n, 1);
                };
            case OverlayItems.ChalkPiece: return On((x, y) => (0, 0, 0, 0), 214, 212, 203, 8300, 16);
            case OverlayItems.TrackStamp: // Holz, unten die geschnitzte Tatze
            {
                var foot = new Ink(1, 1);
                foot.Disc(16, 19, 4.4, 3.4).Disc(9.4, 14.6, 1.7, 2.2).Disc(13.4, 11.6, 1.7, 2.2).Disc(18.6, 11.6, 1.7, 2.2).Disc(22.6, 14.6, 1.7, 2.2);
                return (x, y) =>
                {
                    double n = (Hashing.Unit(8310, x / 5, y, 0) - 0.5) * 24 + (Hashing.Unit(8311, x, y, 0) - 0.5) * 8 - foot[x, y] * 72;
                    return Over(166 + n, 122 + n, 78 + n, 1);
                };
            }
            case OverlayItems.Grime: return On((x, y) => Crumbs(8357, x, y), 74, 64, 50, 8357, 26);
            case OverlayItems.Soil: return On((x, y) => Crumbs(8358, x, y), 112, 84, 58, 8358, 28);
            case OverlayItems.Dust: return On((x, y) => (0, 0, 0, 0), 128, 122, 111, 8355, 16);
            default: return On((x, y) => RustOn(8356, x, y, 1), 140, 74, 36, 8356, 30);
        }
    }
}
