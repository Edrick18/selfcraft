using System.Collections.Concurrent;
using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);
using Tone = (double R, double G, double B);

namespace Selfcraft.Core.Meshing;

/// <summary>Farbige Keramik (<see cref="Clays"/>): umgefärbter Ton, Glasuren der Töpfe und Schalen, Malerei der Vorratsgefäße.</summary>
public static partial class TextureAtlas
{
    private static readonly ConcurrentDictionary<int, double> ClayLight = new();

    /// <summary>
    /// Dieselbe Zeichnung in einer anderen Tonfarbe: Hell und Dunkel (Rillen, Ruß, Schlickerband) bleiben. Das Innere und die Glasur des Steintopfs sind
    /// auch in jeder anderen Farbe dunkler als die Wand.
    /// </summary>
    private static Texel InClay(int plain, int x, int y, ClayHue hue)
    {
        var c = Drawn(plain, x, y);
        if (c.A == 0) return c;
        var to = Clays.Colors[(int)hue].Rgb;
        double shade = plain == VesselForms.Tile(VesselForms.InsideFired) ? 0.6 : plain == Meals.TileOf(Meals.TileGlaze) ? 0.66 : 1;
        double k = Light(c.R, c.G, c.B) / ClayLight.GetOrAdd(plain, p => MeanTone(p).Light);
        if (Light(to.R, to.G, to.B) > 150) k = 1 + (k - 1) * 0.75;
        static double Soft(double v) => v > 225 ? 225 + (v - 225) * 0.3 : v;
        return Rgb(Soft(to.R * k * shade), Soft(to.G * k * shade), Soft(to.B * k * shade));
    }

    private static Texel ClayTexel(int k, int x, int y)
    {
        if (k == WareTiles.RawRed)
        {
            var raw = Drawn(BlockRegistry.TileClay, x, y); // feuchter roter Ton, geknetet wie der blaue
            double f = Light(raw.R, raw.G, raw.B) / ClayLight.GetOrAdd(BlockRegistry.TileClay, p => MeanTone(p).Light);
            return Rgb(158 * f, 88 * f, 62 * f);
        }
        if (k < WareTiles.Bowls0) return GlazeTexel(PotCoats[(k - WareTiles.Pots0) / 2], 9300 + k, x, y, rim: (k - WareTiles.Pots0) % 2 == 1, foot: 29);
        if (k < WareTiles.Paintings0) return GlazeTexel(BowlCoats[(k - WareTiles.Bowls0) / 2], 9300 + k, x, y, rim: (k - WareTiles.Bowls0) % 2 == 1, foot: 30);
        int art = (k - WareTiles.Paintings0) / 2, seed = 9500 + art * 11;
        bool top = (k - WareTiles.Paintings0) % 2 == 1;
        return Glost(seed, x, y, top ? JarTop(art, seed, x, y) : JarArt(art, seed, x, y));
    }

    // ---------------- Glasuren ----------------

    private enum Coat { Smooth, Crackle, Specks, Streaks, Mottled }

    /// <summary>Glasur: oben, wo sie dünn steht, unten, wo sie sich sammelt, und die Farbe dessen, was darin treibt.</summary>
    private readonly record struct GlazeCoat(Tone Thin, Tone Pool, Tone Fleck, Coat Kind);

    private static readonly GlazeCoat[] PotCoats =
    [
        new((214, 146, 52), (150, 84, 22), (246, 196, 96), Coat.Smooth), new((226, 220, 204), (196, 186, 164), (150, 138, 116), Coat.Crackle),
        new((160, 190, 162), (104, 146, 122), (196, 214, 188), Coat.Crackle), new((178, 92, 58), (62, 120, 100), (226, 138, 88), Coat.Streaks),
        new((142, 98, 62), (92, 62, 42), (188, 146, 98), Coat.Mottled), new((112, 130, 62), (62, 84, 38), (156, 168, 86), Coat.Mottled),
        new((204, 160, 74), (162, 112, 44), (118, 74, 32), Coat.Specks), new((196, 160, 122), (92, 112, 150), (224, 204, 176), Coat.Streaks),
        new((222, 226, 224), (174, 190, 196), (84, 116, 148), Coat.Specks), new((104, 52, 26), (30, 20, 20), (178, 100, 42), Coat.Smooth),
    ];

    private static readonly GlazeCoat[] BowlCoats =
    [
        new((216, 142, 46), (146, 80, 20), (248, 200, 104), Coat.Smooth), new((158, 156, 148), (92, 94, 92), (52, 52, 54), Coat.Streaks),
        new((182, 96, 60), (58, 116, 98), (230, 142, 92), Coat.Streaks), new((58, 32, 34), (24, 18, 24), (184, 44, 32), Coat.Crackle),
        new((146, 100, 62), (94, 62, 42), (192, 148, 98), Coat.Mottled), new((102, 76, 56), (64, 46, 36), (140, 110, 80), Coat.Specks),
        new((206, 160, 70), (162, 110, 42), (120, 76, 32), Coat.Specks), new((206, 224, 232), (142, 178, 200), (246, 252, 255), Coat.Crackle),
        new((224, 228, 226), (172, 190, 198), (82, 114, 148), Coat.Specks), new((108, 54, 26), (32, 22, 22), (182, 104, 44), Coat.Smooth),
        new((92, 112, 58), (46, 62, 34), (150, 128, 66), Coat.Streaks),
    ];

    /// <summary>Glasierte Wand (Zeilen ab 18 abwärts) oder glasierter Rand: Die Glasur läuft in Zungen hinab, der Fuß bleibt roher Ton.</summary>
    private static Texel GlazeTexel(GlazeCoat g, int seed, int x, int y, bool rim, int foot)
    {
        if (!rim)
        {
            double edge = foot - 1 + Value(seed + 1, x + 0.5, 0.5, 4) * 2.4;
            if (y > edge) return Earthen(seed + 2, x, y, y > edge + 1 ? (166, 118, 84) : (112, 78, 56), smoke: 0.3);
        }
        double low = rim ? 0.25 + Fbm(seed + 3, x + 0.5, y + 0.5, 8) * 0.5 : System.Math.Clamp((y - 18) / 12.0 + Value(seed + 3, x + 0.5, y * 0.3, 4) * 0.35, 0, 1);
        double drift = g.Kind switch
        {
            Coat.Crackle => Crack(seed + 5, x, y, 6) < 0.55 ? 0.62 : 0,
            Coat.Specks => Hashing.Unit(seed, x, y, 7) < 0.13 ? 0.8 : 0,
            Coat.Streaks => System.Math.Clamp(Value(seed + 6, x * 1.6 + 0.5, y * 0.24, 4) * 1.6, 0, 0.75),
            Coat.Mottled => System.Math.Clamp(Fbm(seed + 6, x + 0.5, y + 0.5, 6) * 2.4, 0, 0.8),
            _ => System.Math.Clamp((0.2 - low) * 1.6, 0, 0.5),
        };
        return Glost(seed + 9, x, y, Mix(Mix(g.Thin, g.Pool, low), g.Fleck, drift));
    }

    private static Tone Mix(Tone a, Tone b, double t) => (a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);

    /// <summary>Glatte Oberfläche mit leisen Drehrillen, feinem Korn und einem Glanzstreifen links der Mitte.</summary>
    private static Texel Glost(int seed, int x, int y, Tone c)
    {
        double k = 1 + (Hashing.Unit(seed, 0, y, 21) - 0.5) * 0.07 + (Hashing.Unit(seed, x, y, 22) - 0.5) * 0.09 + Fbm(seed + 7, x + 0.5, y + 0.5, 12) * 0.1;
        double shine = x is 12 or 13 ? 10 : x is 11 or 14 ? 5 : 0;
        return Rgb(c.R * k + shine, c.G * k + shine, c.B * k + shine);
    }

    /// <summary>Abstand zur nächsten Grenze zwischen unregelmäßigen Zellen (Bildpunkte), Zellen etwa <paramref name="size"/> weit, läuft um.</summary>
    private static double Crack(int seed, double x, double y, int size) => ClayCells(seed, x, y, size).Edge;

    private static (double Edge, int Cell) ClayCells(int seed, double x, double y, int size)
    {
        int n = System.Math.Max(1, TileSize / size);
        double step = TileSize / (double)n, d1 = 99, d2 = 99;
        int cx = (int)(x / step), cy = (int)(y / step), id = 0;
        for (int i = -1; i <= 1; i++)
            for (int j = -1; j <= 1; j++)
            {
                int gx = (cx + i + n) % n, gy = (cy + j + n) % n;
                double px = (cx + i + 0.15 + Hashing.Unit(seed, gx, gy, 1) * 0.7) * step, py = (cy + j + 0.15 + Hashing.Unit(seed, gx, gy, 2) * 0.7) * step;
                double d = System.Math.Sqrt((x + 0.5 - px) * (x + 0.5 - px) + (y + 0.5 - py) * (y + 0.5 - py));
                if (d < d1) (d2, d1, id) = (d1, d, gx + gy * n);
                else if (d < d2) d2 = d;
            }
        return ((d2 - d1) / 2, id);
    }

    // ---------------- Malerei der Vorratsgefäße ----------------

    /// <summary>Grundfarbe und Zierfarbe je Muster (<see cref="Clays.Paintings"/>), in derselben Reihenfolge.</summary>
    private static readonly (Tone Ground, Tone Paint)[] JarTones =
    [
        ((22, 32, 58), (88, 158, 168)), ((158, 156, 150), (58, 54, 52)), ((86, 56, 44), (204, 162, 92)), ((36, 26, 30), (196, 48, 30)), ((184, 98, 60), (74, 142, 118)),
        ((148, 104, 66), (206, 170, 116)), ((126, 82, 56), (62, 38, 28)), ((94, 28, 26), (232, 184, 72)), ((84, 104, 128), (196, 212, 224)), ((220, 206, 176), (134, 90, 66)),
        ((176, 204, 218), (246, 252, 255)), ((126, 22, 24), (214, 150, 128)), ((84, 60, 44), (142, 108, 76)), ((190, 172, 140), (86, 68, 52)), ((44, 62, 36), (136, 160, 78)),
        ((218, 160, 52), (128, 78, 22)), ((190, 132, 56), (242, 212, 124)), ((190, 206, 154), (218, 148, 44)), ((92, 156, 138), (110, 74, 48)), ((224, 216, 194), (52, 92, 60)),
        ((186, 154, 118), (84, 106, 150)), ((226, 228, 224), (72, 108, 148)), ((34, 34, 36), (138, 164, 74)), ((230, 224, 206), (206, 84, 104)), ((40, 34, 36), (244, 122, 34)),
        ((30, 74, 138), (226, 178, 72)), ((236, 234, 226), (54, 84, 176)), ((44, 74, 104), (112, 84, 60)), ((18, 20, 34), (74, 214, 190)), ((174, 90, 58), (232, 218, 188)),
        ((186, 154, 106), (64, 44, 34)), ((14, 12, 20), (142, 84, 198)), ((42, 98, 152), (232, 242, 244)), ((92, 116, 134), (218, 230, 234)),
    ];

    /// <summary>Eine Schlinge des Mäanders, je Zeichen zwei Bildpunkte.</summary>
    private static readonly string[] Meander = ["#######.", "#.....#.", "#.###.#.", "#.#...#.", "#.#####.", "#.......", "########"];

    /// <summary>Schulter und Deckel von oben: der Grundton mit einem Ring in der Zierfarbe.</summary>
    private static Tone JarTop(int art, int seed, int x, int y)
    {
        double r = System.Math.Sqrt((x - 15.5) * (x - 15.5) + (y - 15.5) * (y - 15.5));
        var (ground, paint) = JarTones[art];
        return r is > 7 and < 8.4 || r < 1.6 ? paint : Mix(ground, paint, System.Math.Clamp(Fbm(seed + 1, x + 0.5, y + 0.5, 10) * 0.5, 0, 0.2));
    }

    /// <summary>
    /// Der Bauch: Zeilen 5 bis 31, die Mitte jeder Seite liegt bei Spalte 16. Jedes Muster ist auf diese Rundung gezeichnet und läuft an den Seiten um.
    /// </summary>
    private static Tone JarArt(int art, int seed, int x, int y)
    {
        var (g, p) = JarTones[art];
        double px = x + 0.5, py = y + 0.5, wave = System.Math.Sin(px * System.Math.PI / 8);
        int u = x % 8, dx = System.Math.Abs(2 * u - 7) / 2; // 0 bis 3 aus der Mitte eines Achtelfelds
        switch (art)
        {
            case 0: // Abgrund: helles Wasser läuft in Zungen in die Tiefe
            {
                double tongue = 12 + Value(seed, px, 0.5, 4) * 12;
                return y < tongue ? Mix(p, g, System.Math.Clamp((py - 5) / tongue, 0, 0.8)) : Hashing.Unit(seed, x, y, 1) < 0.02 ? p : Mix(g, (8, 10, 22), (py - tongue) / 18);
            }
            case 1: // Aschewald: kahle Stämme mit Ästen in der Asche
            {
                if (y > 27 + Value(seed, px, 0.5, 8) * 2) return (206, 202, 194);
                int trunk = x / 6, at = 2 + (int)(Hashing.Unit(seed, trunk, 0, 1) * 2), d = x % 6 - at, up = 7 + (int)(Hashing.Unit(seed, trunk, 0, 2) * 5);
                if (y > up && (d == 0 || y > 22 && d == 1)) return p;
                if (y > up + 1 && d != 0 && (y + (d > 0 ? d : -d + 2) + trunk) % 6 == 0) return p;
                return Mix(g, (214, 208, 198), System.Math.Clamp(Fbm(seed, px, py, 8) + 0.1, 0, 0.5));
            }
            case 2: // Ketten: zwei Reihen ineinandergreifender Glieder
            {
                foreach (int row in (int[])[13, 23])
                {
                    double ry = py - row;
                    bool flat = x / 4 % 2 == 0;
                    double cx = x % 4 + 0.5 - 2, ring = flat ? System.Math.Sqrt(cx * cx / 6.2 + ry * ry / 7) : System.Math.Abs(ry) < 0.9 ? 0.95 : 0;
                    if (ring is > 0.62 and < 1.12) return ry < -0.6 ? Mix(p, (255, 240, 200), 0.35) : ry > 1 ? Mix(p, (60, 40, 30), 0.35) : p;
                }
                return y is 7 or 18 or 28 ? Mix(g, p, 0.45) : g;
            }
            case 3: // Unterwelt: schwarze Schollen, dazwischen glimmt es rot
            {
                double e = Crack(seed, x, y, 8);
                return e < 0.6 ? Mix(p, (255, 150, 70), y / 60.0) : e < 1.2 ? Mix(g, p, 0.35) : g;
            }
            case 4: // Kupfer: Grünspan läuft vom Rand herab
            {
                double run = 9 + Value(seed, px, 0.5, 4) * 13;
                return y < run - 1 ? Mix(p, (128, 190, 162), System.Math.Clamp(Fbm(seed, px, py, 5) + 0.2, 0, 0.7)) : y < run ? Mix(p, (40, 70, 60), 0.5) : Mix(g, (228, 142, 92), System.Math.Clamp(Value(seed + 1, px, py, 8) * 0.8, 0, 0.6));
            }
            case 5: // Irden: Bänder verschiedener Erden
            {
                int band = (int)((py + wave * 0.7) / 3);
                return (band % 4) switch { 0 => g, 1 => p, 2 => Mix(g, (86, 54, 38), 0.6), _ => Mix(g, p, 0.35) };
            }
            case 6: // Gräben: ein tief eingeritzter Mäander
            {
                if (y is 9 or 10 or 27 or 28) return p;
                int row = (y - 12) / 2;
                return y >= 12 && row < 7 && Meander[row][x / 2 % 8] == '#' ? p : y >= 12 && row < 7 && x > 1 && Meander[row][(x - 1) / 2 % 8] == '#' ? Mix(g, p, 0.3) : g;
            }
            case 7: // Gold: Punkte zwischen goldenen Reifen
            {
                if (y is 9 or 10 or 19 or 20 or 28) return y is 9 or 19 ? Mix(p, (255, 244, 190), 0.5) : p;
                int row = y < 19 ? 14 : 24;
                double cx = (x + (row == 24 ? 4 : 0)) % 8 - 3.5, r = System.Math.Sqrt(cx * cx + (py - row - 0.5) * (py - row - 0.5));
                return r < 1.9 ? (cx + py - row < -0.4 ? Mix(p, (255, 244, 190), 0.55) : p) : g;
            }
            case 8: // Regen: schräge Striche, unten Ringe im Wasser
            {
                if (y >= 26) return (y - 26 + (int)(wave * 1.4 + 1.4)) % 3 == 0 ? Mix(g, p, 0.7) : Mix(g, (44, 60, 86), 0.5);
                int slant = (x + y / 2) % 32, gap = (int)(Hashing.Unit(seed, slant, 0, 1) * 9);
                return Hashing.Unit(seed, slant, 0, 2) < 0.5 && (y + gap) % 9 < 5 ? Mix(g, p, 0.85) : Mix(g, (58, 74, 98), System.Math.Clamp(Fbm(seed, px, py, 12) + 0.2, 0, 0.6));
            }
            case 9: // Kaurischnecke: Reihen kleiner Gehäuse mit gezähntem Schlitz
            {
                int row = (y - 6) / 8;
                double cx = (x + (row % 2) * 4) % 8 - 3.5, cy = (y - 6) % 8 - 3.5, r = System.Math.Sqrt(cx * cx / 7.5 + cy * cy / 11);
                if (y < 6 || y > 29) return Mix(g, p, 0.5);
                if (r > 1.05) return Mix(g, p, 0.62);
                return r > 0.86 ? (92, 60, 46) : System.Math.Abs(cx) < 0.6 && System.Math.Abs(cy) < 2.6 ? (84, 52, 42) : System.Math.Abs(cx) < 1.6 && y % 2 == 0 ? Mix(g, p, 0.45) : (244, 236, 216);
            }
            case 10: // Raureif: Eisfedern wachsen vom Rand
            {
                int stem = x % 8 - 4;
                double len = 14 + Hashing.Unit(seed, x / 8, 0, 1) * 12;
                if (y < len && (stem == 0 || System.Math.Abs(stem) < (len - y) * 0.32 && (y + System.Math.Abs(stem)) % 3 == 0)) return p;
                return Hashing.Unit(seed, x, y, 2) < 0.05 ? p : Mix(g, (122, 166, 192), System.Math.Clamp((py - 10) / 26, 0, 0.8));
            }
            case 11: // Ochsenblut: tiefes Rot, am Rand hell ausgelaufen
            {
                double run = 8 + Value(seed, px, 0.5, 5) * 5;
                return y < run ? Mix(p, g, System.Math.Clamp((py - 4) / 7, 0, 0.8)) : Mix(g, (58, 8, 14), System.Math.Clamp((py - 14) / 20 + Fbm(seed, px, py, 8) * 0.6, 0, 0.85));
            }
            case 12: // Lehm: Krume, Steinchen und Halme
            {
                var (e, cell) = ClayCells(seed, x, y, 5);
                double h = Hashing.Unit(seed, cell, 0, 3);
                return e < 0.35 ? (54, 38, 28) : h < 0.12 ? (170, 160, 144) : Mix(g, p, h * 0.75);
            }
            case 13: // Mottenfraß: Löcher mit dunklem Saum in heller Glasur
            {
                double v = Fbm(seed, px * 1.1, py * 1.1, 8);
                return v > 0.2 ? (58, 46, 38) : v > 0.12 ? p : v > 0.07 ? Mix(g, p, 0.45) : g;
            }
            case 14: // Unterholz: Farnwedel
            {
                int stem = x / 8, side = u - 4, sway = (int)System.Math.Round(System.Math.Sin(y * 0.25 + stem * 2) * 1);
                int d = side - sway, ad = System.Math.Abs(d), top = 7 + (int)(Hashing.Unit(seed, stem, 0, 1) * 7);
                if (y > top && (d == 0 || ad <= System.Math.Min(3, (y - top) / 3 + 1) && (y - ad + 40) % 3 == 0)) return d == 0 ? Mix(p, (70, 90, 40), 0.4) : p;
                return Mix(g, (24, 36, 24), System.Math.Clamp(Fbm(seed, px, py, 8) + 0.2, 0, 0.6));
            }
            case 15: // Bienenwabe
            {
                double d1 = 99, d2 = 99;
                int cell = 0;
                for (int row = y / 7 - 1; row <= y / 7 + 1; row++)
                    for (int col = x / 8 - 1; col <= x / 8 + 1; col++)
                    {
                        double cx = col * 8 + 4 + (row & 1) * 4 - px, cy = row * 7 + 3.5 - py, d = System.Math.Sqrt(cx * cx + cy * cy);
                        if (d < d1) (d2, d1, cell) = (d1, d, (col + 4) % 4 + row * 4);
                        else if (d < d2) d2 = d;
                    }
                return d2 - d1 < 1.7 ? Mix(g, (246, 208, 110), 0.6) : Hashing.Unit(seed, cell, 0, 1) < 0.4 ? Mix(p, g, 0.55) : d1 < 1.6 ? Mix(p, (70, 40, 14), 0.5) : p;
            }
            case 16: // Ernte: stehende Ähren
            {
                if (y is 28 or 29) return (120, 72, 34);
                int side = u - 4;
                if (side == 0 && y > 8) return p;
                if (y is > 8 and < 20 && System.Math.Abs(side) is 1 or 2 && (y + System.Math.Abs(side)) % 3 != 0) return Mix(p, (150, 96, 34), System.Math.Abs(side) == 2 ? 0.35 : 0);
                return y == 23 && side is > 0 and < 4 || y == 25 && side is < 0 and > -4 ? p : Mix(g, (150, 86, 40), System.Math.Clamp((py - 8) / 34, 0, 0.6));
            }
            case 17: // Honigtau: bernsteinfarbene Tropfen auf blassem Grün
            {
                int column = x / 8, drop = (int)(Hashing.Unit(seed, column, 0, 1) * 8) + 11;
                foreach (int at in (int[])[drop, drop + 12])
                {
                    double cx = u - 3.5, cy = y - at, r = cy < 0 ? System.Math.Abs(cx) - cy * 0.5 : System.Math.Sqrt(cx * cx + cy * cy);
                    if (r < 2.6) return cx is > -2 and < 0 && cy is >= -1 and < 1 ? (254, 230, 160) : cy > 1 ? Mix(p, (150, 84, 20), 0.45) : p;
                }
                return Mix(g, (134, 162, 106), System.Math.Clamp(Fbm(seed, px, py, 10) + 0.15, 0, 0.5));
            }
            case 18: // Patina: Grünspan, an den Graten blank gerieben
            {
                double v = Fbm(seed, px, py, 6), w = Value(seed + 2, px * 1.4, py * 0.4, 4);
                return y is 8 or 18 or 28 ? Mix(p, (196, 130, 82), 0.5) : v > 0.17 ? p : Mix(g, (168, 208, 186), System.Math.Clamp(w, 0, 0.6));
            }
            case 19: // Kiefernzweig: Nadeln an zwei schrägen Zweigen
            {
                int t = (x + 32 - y / 2) % 16, along = t - 8;
                if (along is 0 or 1 && y is > 7 and < 29) return (110, 74, 46);
                if (System.Math.Abs(along) < 6 && y is > 6 and < 30 && (y + System.Math.Abs(along)) % 3 == 0) return p;
                return t is 15 && y % 9 < 3 ? (132, 88, 52) : g;
            }
            case 20: // Rutil: blaue und sandfarbene Schlieren
            {
                double v = Value(seed, px * 2, py * 0.3, 4) + (py - 16) / 40;
                return v > 0.35 ? p : v > 0.1 ? Mix(g, p, 0.5) : v < -0.35 ? (232, 214, 184) : g;
            }
            case 21: // Meersalz: weiß mit blauen Körnern, unten dichter
                return Hashing.Unit(seed, x, y, 1) < 0.04 + (py - 5) / 130 ? p : Hashing.Unit(seed, x / 2, y / 2, 2) < 0.08 ? Mix(g, p, 0.35) : g;
            case 22: // Schlangen: drei geschuppte Leiber winden sich herum
                for (int s = 0; s < 3; s++)
                {
                    double c = 9.5 + s * 8 + System.Math.Sin((px + s * 9) * System.Math.PI / 8) * 2.2, d = py - c;
                    if (System.Math.Abs(d) < 1.7) return d > 0.9 ? (84, 100, 46) : (x + s) % 4 == 0 ? (212, 178, 74) : p;
                }
                return g;
            case 23: // Frühlingsblumen: Blüten in vier Farben mit Laub
            {
                var (cx, cy, n) = Spot(seed, x, y, 8);
                double r = System.Math.Sqrt(cx * cx + cy * cy), petal = 2.4 + System.Math.Cos(System.Math.Atan2(cy, cx) * 5) * 0.8;
                if (r < 1.1) return (244, 200, 74);
                if (r < petal) return (n % 4) switch { 0 => p, 1 => (232, 156, 60), 2 => (142, 104, 186), _ => (92, 140, 198) };
                return Hashing.Unit(seed, x / 2, y / 2, 4) < 0.14 ? (118, 150, 84) : g;
            }
            case 24: // Vulkan: Glut bricht unten durch die Kruste
            {
                double e = Crack(seed, x, y, 6), hot = System.Math.Clamp((py - 10) / 18, 0, 1);
                return e < 0.35 + hot * 0.7 ? Mix((112, 30, 22), p, hot) : e < 0.7 + hot && hot > 0.6 ? (164, 48, 24) : g;
            }
            case 25: // Zellenschmelz: bunte Felder zwischen goldenen Stegen
            {
                var (e, cell) = ClayCells(seed, x, y, 7);
                return e < 0.5 || y is 7 or 29 ? p : ((int)(Hashing.Unit(seed, cell, 0, 5) * 4)) switch { 0 => g, 1 => (42, 138, 120), 2 => (166, 44, 48), _ => (74, 134, 190) };
            }
            case 26: // Kornblume: blaue Blüten auf langen Stielen
            {
                double cx = u - 3.5, cy = y - (x / 8 % 2 == 0 ? 11 : 15), r = System.Math.Sqrt(cx * cx + cy * cy);
                if (r < 0.9) return (60, 40, 110);
                if (r < 3.4 + System.Math.Cos(System.Math.Atan2(cy, cx) * 8) * 0.9) return r > 2.4 ? Mix(p, (150, 172, 230), 0.4) : p;
                return cy > 0 && y < 29 && (u == 4 || cy > 6 && dx < 3 && (y + dx) % 6 == 0) ? (98, 132, 84) : y == 29 ? Mix(g, p, 0.6) : g;
            }
            case 27: // Eisgrund: Eiskeile stoßen in gefrorene Erde
            {
                double wedge = 12 + System.Math.Max(0, 12 - System.Math.Abs(x % 16 - 7.5) * 3.2) + Value(seed, px, 0.5, 4) * 2;
                return y < wedge - 1 ? Mix((190, 220, 232), g, System.Math.Clamp((py - 5) / 16, 0, 1)) : y < wedge ? (226, 238, 242) : Hashing.Unit(seed, x / 2, y, 1) < 0.12 ? (150, 128, 104) : p;
            }
            case 28: // Höhlenlicht: Schleier aus Licht über schwarzem Fels
            {
                double c = 14 + System.Math.Sin(px * System.Math.PI / 16) * 4 + System.Math.Sin(px * System.Math.PI / 5.33) * 1.6, up = c - py;
                if (up is > 0 and < 9) return Mix(Mix(p, (150, 92, 214), up / 9), g, up / 11 + (x % 3 == 0 ? 0.18 : 0));
                return y > 26 - Hashing.Unit(seed, x / 3, 0, 1) * 5 ? (44, 42, 50) : Hashing.Unit(seed, x, y, 2) < 0.02 ? (210, 230, 230) : g;
            }
            case 29: // Säulengang
            {
                if (y is 7 or 8 or 28 or 29) return p;
                if (y is 9 or 27) return (110, 54, 36);
                if (y is 10 or 11 or 25 or 26) return u is > 0 and < 7 ? p : g;
                return u is > 1 and < 6 ? (u == 3 ? Mix(p, g, 0.5) : u == 5 ? Mix(p, g, 0.3) : p) : Mix(g, (92, 42, 30), 0.6);
            }
            case 30: // Klapperschlange: Rauten mit dunklem Saum auf Schuppen
            {
                double d = System.Math.Abs(x % 16 - 7.5) * 0.8 + System.Math.Abs((y + 1) % 14 - 6.5);
                return d < 2.4 ? Mix(g, p, 0.35) : d < 4.4 ? p : d < 5.6 ? (232, 214, 170) : (x + y) % 3 == 0 ? Mix(g, p, 0.28) : g;
            }
            case 31: // Leere: ein violetter Ring um nichts
            {
                double r = System.Math.Sqrt((px - 16) * (px - 16) + (py - 17) * (py - 17)) + Value(seed, px, py, 5) * 1.2;
                return r is > 6 and < 8 ? Mix(p, (216, 170, 244), 8 - r > 1 ? 0 : 0.45) : r is >= 8 and < 10 ? Mix(g, p, 0.35) : r < 6 ? (4, 3, 8) : Hashing.Unit(seed, x, y, 1) < 0.03 ? (190, 180, 214) : g;
            }
            case 32: // Wellen: Kämme mit Schaum
            {
                int row = (y - 5) / 6;
                double ox = (x + row * 3) % 8, crest = 5 - System.Math.Abs(ox - 5) * (ox > 5 ? 1.7 : 0.8), h = (y - 5 + 6) % 6 + crest - 5;
                return h is >= 0 and < 1.2 ? p : h < 0 ? Mix(g, (112, 168, 204), 0.35) : Mix(g, (24, 58, 104), System.Math.Min(0.8, h / 5));
            }
            default: // Wintermeer: graue Dünung, darauf Eisschollen
            {
                if (y < 13) return Mix((196, 206, 210), g, py / 18);
                var (e, cell) = ClayCells(seed, x, y * 1.6 % 32, 7);
                return Hashing.Unit(seed, cell, 0, 2) < 0.45 ? e < 0.8 ? (166, 186, 196) : p : (y + (int)(wave * 1.4 + 2)) % 4 == 0 ? Mix(g, (150, 172, 184), 0.6) : Mix(g, (46, 66, 86), (py - 12) / 26);
            }
        }
    }

    /// <summary>Lage zur Mitte des nächsten Flecks eines verstreuten Musters (umlaufend) und seine Nummer.</summary>
    private static (double X, double Y, int Index) Spot(int seed, int x, int y, int step)
    {
        int gx = x / step, gy = y / step, n = gx + gy * (TileSize / step);
        return (x % step - step / 2 + 0.5 - (Hashing.Unit(seed, n, 0, 8) - 0.5) * 2, y % step - step / 2 + 0.5 - (Hashing.Unit(seed, n, 0, 9) - 0.5) * 2, (int)(Hashing.Unit(seed, n, 0, 10) * 97));
    }
}
