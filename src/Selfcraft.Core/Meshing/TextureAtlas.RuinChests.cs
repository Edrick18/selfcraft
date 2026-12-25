using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Kacheln der alten Truhen (<see cref="RuinChests"/>), in 32 × 32 gezeichnet, ab <see cref="BlockRegistry.TileRuin0"/>: je Epoche vier
/// (Wandbohlen, Deckel, Metallband, Beschlag der reichen Truhe), dahinter ein Symbol je Block aus seinem Modell. Alles ist verwittert:
/// graue, rissige Bohlen mit Fugen und Astlöchern, darunter Streifen von Grünspan, Rost oder Ruß, wo Bänder und Nägel sitzen. Jede
/// Epoche hat ihren Stoff: Steinzeit grob gespaltenes Holz mit Fellband und Bastschnur, Kupferzeit Eichenbohlen mit grünspanigen
/// Kupferbändern, Bronzezeit dunkleres Holz mit gegossenen, noch stärker angelaufenen Bändern, Eisenzeit fast schwarze Bohlen mit rostigen
/// Eisenbändern, Mechanik rußiges Holz mit großen Nieten, Industrie ein Kasten aus rostigem Stahlblech. Der Beschlag der reichen Truhe
/// ist blank (Knochenplatte mit Ochsersiegel, Messing, Gold, rotes Wachssiegel, Zahnrad, gestanzter Stern), damit sie sich abhebt. Die
/// Modelle stehen in Models.Storage.cs; die Lage der Bänder in den Bohlen (Spalten 8–11 und 21–24) ist dort dieselbe.
/// </summary>
public static partial class TextureAtlas
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, Texel[]> RuinIcons = new();

    private static Texel? RuinChestTexel(int tile, int x, int y)
    {
        if (tile < BlockRegistry.TileRuin0 || tile >= BlockRegistry.TileHeal0) return null;
        int k = tile - BlockRegistry.TileRuin0;
        if (k >= RuinChests.EpochCount * RuinChests.TilesPerEpoch) return RuinIcons.GetOrAdd(tile, DrawRuinIcon)[y * TileSize + x];
        var epoch = (Epoch)(k / RuinChests.TilesPerEpoch);
        double n = Hashing.Unit(tile * 7919, x, y, 1) * 2 - 1;
        return (k % RuinChests.TilesPerEpoch) switch
        {
            0 => RuinWall(epoch, x, y, n),
            1 => RuinLid(epoch, x, y, n),
            2 => RuinBand(epoch, x, y, n),
            _ => RuinFitting(epoch, x, y, n),
        };
    }

    /// <summary>Für das 16er-Raster: jeder zweite Bildpunkt der feinen Zeichnung.</summary>
    private static Texel? RuinChestCoarse(int tile, int x, int y) => RuinChestTexel(tile, x * 2, y * 2);

    private static Texel[] DrawRuinIcon(int tile) => DrawBlockIcon((ushort)(BlockIds.RuinChestFrom + tile - BlockRegistry.TileRuinIcon0));

    // ---------------- Hilfen ----------------

    private static readonly (double R, double G, double B)[] RuinWood =
        [(150, 128, 98), (146, 110, 70), (112, 82, 52), (84, 62, 46), (112, 90, 68), (104, 100, 96)];

    /// <summary>Spalten der beiden senkrechten Bänder in den Wandbohlen (Modell: x 4,2–5,4 und 10,6–11,8).</summary>
    private static readonly (double From, double To)[] RuinStraps = [(8.4, 10.8), (21.2, 23.6)];

    private static double StrapDistance(double x)
    {
        double d = double.MaxValue;
        foreach (var (from, to) in RuinStraps) d = System.Math.Min(d, x < from ? from - x : x > to ? x - to : 0);
        return d;
    }

    private static Texel RuinMix(Texel a, (double R, double G, double B) b, double t) =>
        Rgb(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);

    /// <summary>
    /// Was das Band auf dem Holz hinterlässt: Streifen neben den Bändern, nach unten verlaufend. Kupfer und Bronze Grünspan, Eisen Rost,
    /// Mechanik Ruß und Öl.
    /// </summary>
    private static Texel RuinStain(Epoch epoch, Texel c, int x, int y)
    {
        (double R, double G, double B)? stain = epoch switch
        {
            Epoch.Copper => (96, 156, 126),
            Epoch.Bronze => (64, 128, 104),
            Epoch.Iron => (168, 84, 36),
            Epoch.Mechanics => (30, 26, 24),
            _ => null,
        };
        if (stain is not { } s) return c;
        double d = StrapDistance(x + 0.5);
        double reach = epoch == Epoch.Bronze ? 3.4 : 2.6;
        double streak = Fbm(9150 + (int)epoch, x * 0.5, y * 0.2, 16) * 0.5 + 0.5;
        double down = System.Math.Clamp(1.15 - (y - 13) / 24.0, 0.15, 1);
        double t = System.Math.Clamp((1 - d / reach) * (0.35 + streak) * down, 0, 0.8);
        return t > 0 ? RuinMix(c, s, t) : c;
    }

    // ---------------- Wandbohlen ----------------

    private static Texel RuinWall(Epoch epoch, int x, int y, double n) => epoch switch
    {
        Epoch.Stone => RuinSplitLogs(x, y, n, 9101),
        Epoch.Industry => RuinSteelSheet(x, y, n),
        _ => RuinBoards(epoch, x, y, n),
    };

    /// <summary>Waagerechte Bohlen von sechs Bildpunkten, mit dunklen Fugen, Rissen, Astlöchern und grauen Bleichflecken.</summary>
    private static Texel RuinBoards(Epoch epoch, int x, int y, double n)
    {
        int e = (int)epoch, seed = 9200 + e * 16;
        var c = RuinWood[e];
        int board = (y + 4) / 6, row = (y + 4) % 6;
        if (row == 5) return Rgb(c.R * 0.3 + n * 4, c.G * 0.28 + n * 4, c.B * 0.26 + n * 4);
        double tone = (Hashing.Unit(seed + 1, board, 0, 0) - 0.5) * 28;
        double grain = System.Math.Sin((y + Fbm(seed + 2 + board, x * 0.25, y, 16) * 4) * 2.3) * 5;
        double edge = row == 0 ? 14 : row == 4 ? -14 : 0;
        double light = tone + grain + edge + n * 5;
        // Bleiche: die Sonne hat das Holz grau gemacht, vor allem oben
        double bleach = System.Math.Clamp(Fbm(seed + 3, x, y, 16) * 1.4 + 0.45 - y * 0.012, 0, 0.8);
        double grey = (c.R + c.G + c.B) / 3.0 + 16;
        var wood = Rgb(c.R + (grey - c.R) * bleach + light, c.G + (grey - c.G) * bleach + light, c.B + (grey - c.B) * bleach + light);
        // Risse: kurze dunkle Striche entlang der Maserung
        double cx = 2 + Hashing.Unit(seed + 4, board, 1, 0) * 18, cl = 6 + Hashing.Unit(seed + 6, board, 3, 0) * 12;
        int crackRow = 1 + (int)(Hashing.Unit(seed + 5, board, 2, 0) * 3);
        if (Hashing.Unit(seed + 9, board, 6, 0) < 0.65 && row == crackRow && x >= cx && x < cx + cl && Hashing.Unit(seed + 7, x, board, 4) < 0.93)
            wood = RuinMix(wood, (24, 16, 10), 0.65);
        // Astloch
        double kx = 3 + Hashing.Unit(seed + 8, board, 5, 0) * 26, ky = board * 6 - 2;
        if (board % 2 == 1 && (x - kx) * (x - kx) / 4.5 + (y - ky) * (y - ky) < 2.2) wood = RuinMix(wood, (34, 24, 16), 0.6);
        // Nägel an den Enden der Bohlen
        if (row == 2 && x is 1 or 30) wood = Rgb(74, 70, 70);
        return RuinStain(epoch, wood, x, y);
    }

    /// <summary>Steinzeit: gespaltene Stämme, senkrecht nebeneinander, mit Rindenresten an den Rändern, Rissen und Moos unten.</summary>
    private static Texel RuinSplitLogs(int x, int y, double n, int seed)
    {
        var c = RuinWood[0];
        double wob = Fbm(seed + 1, x * 0.15, y, 16) * 1.8;
        double fx = x + wob + 2;
        int strip = (int)System.Math.Floor(fx / 6.0);
        double inside = fx - strip * 6.0;
        double tone = (Hashing.Unit(seed + 2, strip, 0, 0) - 0.5) * 30;
        double grain = System.Math.Sin((x * 1.7 + Fbm(seed + 3 + strip, x, y * 0.2, 16) * 5)) * 6;
        double light = tone + grain + n * 5;
        double bleach = System.Math.Clamp(Fbm(seed + 4, x, y, 16) * 1.3 + 0.4, 0, 0.75);
        double grey = (c.R + c.G + c.B) / 3.0 + 10;
        var wood = Rgb(c.R + (grey - c.R) * bleach + light, c.G + (grey - c.G) * bleach + light, c.B + (grey - c.B) * bleach + light);
        if (inside < 0.9 || inside > 5.2) wood = Rgb(78 + n * 6 + tone * 0.3, 60 + n * 5 + tone * 0.3, 42 + n * 4); // Rinde
        else if (inside < 1.7 || inside > 4.6) wood = RuinMix(wood, (50, 38, 26), 0.35);
        // Risse längs der Streifen
        if (Hashing.Unit(seed + 5, strip, y / 7, 1) < 0.18 && System.Math.Abs(inside - 3 + Hashing.Unit(seed + 6, strip, 0, 0) * 1.4) < 0.6)
            wood = RuinMix(wood, (30, 22, 14), 0.6);
        // Moos in den unteren Bohlen
        double moss = Fbm(seed + 7, x, y, 8);
        if (y > 22 && moss > 0.18 - (y - 22) * 0.02) wood = RuinMix(wood, (70, 98, 44), System.Math.Clamp((moss - 0.1) * 2.2, 0, 0.7));
        return wood;
    }

    /// <summary>Industrie: Stahlblech, olivgrau gestrichen, großflächig durchgerostet, mit Nietreihen an Kanten und Nähten.</summary>
    private static Texel RuinSteelSheet(int x, int y, double n)
    {
        const int seed = 9300;
        double tone = (Hashing.Unit(seed, x / 8, y / 8, 0) - 0.5) * 14;
        var steel = Rgb(98 + tone + n * 4, 100 + tone + n * 4, 94 + tone + n * 4);
        // Naht bei Zeile 21 und senkrechte Naht bei Spalte 16
        bool seam = y is 21 or 22 || x is 15 or 16 && y > 13;
        if (seam) steel = Rgb(56 + n * 4, 56 + n * 4, 54 + n * 4);
        // Nietköpfe an den Nähten und am Rand
        bool rivetRow = y is 19 or 24 or 16 or 29 && x % 4 == 1 || (x is 13 or 18 && y > 14 && y % 4 == 1);
        if (rivetRow) steel = Rgb(140 + n * 6, 138 + n * 6, 130 + n * 6);
        else if ((y is 20 or 25 or 17 or 30 && x % 4 == 1 && x > 0) || (x is 14 or 19 && y > 14 && y % 4 == 2)) steel = Rgb(48, 48, 46);
        // Rost: Flecken von unten nach oben, mit hellem frischem Rost und abgeplatzter Farbe
        double patch = Fbm(seed + 1, x, y, 8) + (y - 16) * 0.018;
        double flake = Fbm(seed + 5, x, y, 4);
        if (patch > 0.1)
        {
            double t = System.Math.Clamp((patch - 0.1) * 2.6, 0, 0.92);
            var rust = flake > 0.35 ? (176.0, 100.0, 46.0) : flake < -0.3 ? (84.0, 50.0, 34.0) : (146.0, 80.0, 40.0);
            steel = RuinMix(steel, rust, t);
        }
        if (Hashing.Unit(seed + 6, x, y, 2) < 0.02) steel = Rgb(40, 32, 28);
        return steel;
    }

    // ---------------- Deckel ----------------

    private static Texel RuinLid(Epoch epoch, int x, int y, double n)
    {
        int e = (int)epoch, seed = 9400 + e * 16;
        if (epoch == Epoch.Stone) return RuinSplitLogs(x, y, n, 9411);
        if (epoch == Epoch.Industry)
        {
            var sheet = RuinSteelSheet(x, y + 3, n);
            bool rivet = y % 8 == 3 && (x is 2 or 29 || x % 8 == 4);
            return rivet ? Rgb(150, 146, 136) : sheet;
        }
        var c = RuinWood[e];
        int board = (y + 4) / 8, row = (y + 4) % 8;
        if (row == 7) return Rgb(c.R * 0.3 + n * 4, c.G * 0.28 + n * 4, c.B * 0.26 + n * 4);
        if (row is 3 or 4 && x is 1 or 2 or 29 or 30) return Rgb(row == 3 ? 128 : 52, row == 3 ? 124 : 50, row == 3 ? 122 : 50);
        double tone = (Hashing.Unit(seed + 1, board, 0, 0) - 0.5) * 24;
        double grain = System.Math.Sin((y + Fbm(seed + 2 + board, x * 0.25, y, 16) * 5) * 1.9) * 5;
        double bleach = System.Math.Clamp(Fbm(seed + 3, x, y, 16) * 1.4 + 0.6, 0.1, 0.85);
        double grey = (c.R + c.G + c.B) / 3.0 + 18;
        double light = tone + grain + (row == 0 ? 14 : row == 6 ? -12 : 0) + n * 5;
        var wood = Rgb(c.R + (grey - c.R) * bleach + light, c.G + (grey - c.G) * bleach + light, c.B + (grey - c.B) * bleach + light);
        // Vogelkot und Moos auf dem Deckel: kleine helle und grüne Flecken
        double blot = Fbm(seed + 4, x, y, 4);
        if (blot > 0.5) wood = RuinMix(wood, (190, 186, 170), 0.5);
        else if (epoch is Epoch.Copper or Epoch.Bronze && blot < -0.52) wood = RuinMix(wood, (74, 104, 52), 0.55);
        return wood;
    }

    // ---------------- Metallbänder ----------------

    /// <summary>Das Band: Fell mit Schnur (Steinzeit), angelaufenes Kupfer, Bronze, rostiges Eisen, genietetes Eisen, Stahlwinkel mit Nieten.</summary>
    private static Texel RuinBand(Epoch epoch, int x, int y, double n)
    {
        int e = (int)epoch, seed = 9500 + e * 16;
        bool nail = x is 3 or 8 or 24 or 28;
        switch (epoch)
        {
            case Epoch.Stone:
            {
                double hair = Hashing.Unit(seed, x, y / 2, 5);
                double strand = Fbm(seed + 1, x * 2, y * 0.5, 4);
                var fur = Rgb(86 + strand * 22 + n * 6, 58 + strand * 16 + n * 5, 36 + strand * 10 + n * 4);
                if (hair < 0.16) fur = Rgb(152 + n * 8, 112 + n * 8, 72 + n * 6);
                else if (hair < 0.3) fur = Rgb(118 + n * 6, 84 + n * 6, 52 + n * 4);
                else if (hair > 0.84) fur = Rgb(44 + n * 5, 30 + n * 4, 20 + n * 3);
                return fur;
            }
            case Epoch.Copper:
            case Epoch.Bronze:
            {
                bool bronze = epoch == Epoch.Bronze;
                double patch = Fbm(seed + 1, x, y, 4) * 0.8 + Value(seed + 3, x, y, 16) * 0.5 + (bronze ? 0.1 : 0);
                var metal = bronze ? Rgb(138 + n * 8, 104 + n * 7, 54 + n * 5) : Rgb(192 + n * 8, 112 + n * 6, 64 + n * 5);
                int k = (x + y) % 16;
                metal = RuinMix(metal, (240, 190, 130), k < 2 ? 0.25 : 0);
                if (bronze && Fbm(seed + 4, x, y, 4) > 0.3) metal = RuinMix(metal, (88, 62, 34), 0.5); // dunkel angelaufen
                if (patch > (bronze ? 0.14 : 0.04))
                {
                    double t = System.Math.Clamp((patch - (bronze ? 0.14 : 0.04)) * 3.2, 0, 0.85);
                    metal = RuinMix(metal, Fbm(seed + 2, x, y, 2) > 0.1 ? (118, 190, 154) : (66, 138, 112), t);
                }
                if (nail) return y % 8 == 3 ? Rgb(236, 190, 130) : y % 8 == 4 ? Rgb(60, 52, 40) : metal;
                return metal;
            }
            case Epoch.Iron:
            {
                double rust = Fbm(seed + 1, x, y, 8);
                var iron = Rgb(70 + n * 6, 70 + n * 6, 76 + n * 6);
                if (rust > -0.15)
                {
                    double t = System.Math.Clamp((rust + 0.15) * 2.4, 0, 0.9);
                    iron = RuinMix(iron, Fbm(seed + 2, x, y, 4) > 0.2 ? (190, 108, 52) : (140, 74, 38), t);
                }
                if (nail) return y % 8 == 3 ? Rgb(150, 110, 84) : y % 8 == 4 ? Rgb(30, 26, 24) : iron;
                return iron;
            }
            case Epoch.Mechanics:
            {
                double oil = Fbm(seed + 1, x, y, 8);
                var iron = Rgb(100 + n * 6, 102 + n * 6, 112 + n * 6);
                if (oil > 0.35) iron = RuinMix(iron, (38, 36, 36), System.Math.Clamp((oil - 0.35) * 2.0, 0, 0.6));
                double rust = Fbm(seed + 2, x, y, 4);
                if (rust > 0.5) iron = RuinMix(iron, (142, 78, 40), 0.5);
                // große Nieten in zwei Reihen: rund, mit Glanzpunkt und Schatten
                int cx = x % 8, cy = y % 8;
                if ((cx - 3) * (cx - 3) + (cy - 3) * (cy - 3) <= 4) return cx == 2 && cy == 2 ? Rgb(190, 188, 180) : cx >= 4 || cy >= 4 ? Rgb(64, 62, 62) : Rgb(132, 130, 126);
                return iron;
            }
            default:
            {
                var steel = Rgb(90 + n * 5, 92 + n * 5, 96 + n * 5);
                // Kante des Winkelstahls: hell oben, dunkel unten
                steel = RuinMix(steel, (190, 190, 186), y % 16 is 0 or 1 ? 0.3 : 0);
                steel = RuinMix(steel, (34, 34, 36), y % 16 is 14 or 15 ? 0.5 : 0);
                double rust = Fbm(seed + 1, x, y, 8);
                if (rust > -0.05) steel = RuinMix(steel, Fbm(seed + 2, x, y, 4) > 0.25 ? (178, 100, 46) : (140, 76, 38), System.Math.Clamp((rust + 0.05) * 2.6, 0, 0.9));
                if (x % 8 is 3 or 4 && y % 8 is 3 or 4) return x % 8 == 3 && y % 8 == 3 ? Rgb(170, 160, 146) : Rgb(52, 46, 42);
                return steel;
            }
        }
    }

    // ---------------- Beschlag der reichen Truhe ----------------

    /// <summary>
    /// Blanker Beschlag, damit die reiche Truhe auffällt. Die Platte sitzt vorn (Spalten 11–21, Zeilen 13–25 der Kachel); darum steht das
    /// Zeichen um (16, 19), der Rest der Kachel ist die schlichte Fläche für Eckkappen und Ränder.
    /// </summary>
    private static Texel RuinFitting(Epoch epoch, int x, int y, double n)
    {
        double dx = x + 0.5 - 16, dy = y + 0.5 - 19, r = System.Math.Sqrt(dx * dx + dy * dy);
        double ang = System.Math.Atan2(dy, dx);
        int k = (x + y) % 16;
        double sheen = k < 3 ? 26 : k < 5 ? 12 : k is >= 9 and < 12 ? -18 : 0;
        switch (epoch)
        {
            case Epoch.Stone:
            {
                // Knochenplatte mit rotem Ochser: Sonne aus Ring, Punkt und vier Strahlen
                var bone = Rgb(224 + n * 6, 210 + n * 6, 178 + n * 6);
                if (Hashing.Unit(9601, x, y, 1) < 0.05) bone = Rgb(176, 160, 128);
                if (x is 10 or 22 || y is 13 or 25) bone = Rgb(150, 132, 100);
                bool ring = r is > 3.1 and < 4.3, dot = r < 1.5;
                bool ray = r is > 4.3 and < 6 && (System.Math.Abs(dx) < 0.9 || System.Math.Abs(dy) < 0.9);
                return ring || dot || ray ? Rgb(176 + n * 8, 56 + n * 5, 34 + n * 4) : bone;
            }
            case Epoch.Copper:
            {
                var brass = Rgb(212 + sheen + n * 6, 168 + sheen + n * 6, 76 + sheen * 0.6 + n * 5);
                if (r is > 3.4 and < 4.6) return Rgb(150 + n * 6, 106 + n * 5, 44 + n * 4);
                if (r < 2) return Rgb(238 + n * 4, 196 + n * 4, 104 + n * 4);
                return brass;
            }
            case Epoch.Bronze:
            {
                var gold = Rgb(228 + sheen + n * 6, 184 + sheen + n * 6, 70 + sheen * 0.5 + n * 5);
                bool rays = r is > 3.2 and < 6.2 && System.Math.Abs(System.Math.Sin(ang * 4)) > 0.82;
                if (rays || r < 2.6 && r > 1.4) return Rgb(144 + n * 6, 102 + n * 5, 34 + n * 4);
                if (r <= 1.4) return Rgb(250, 220, 120);
                return gold;
            }
            case Epoch.Iron:
            {
                var brass = Rgb(206 + sheen + n * 6, 160 + sheen + n * 6, 70 + sheen * 0.6 + n * 5);
                if (r < 4.4)
                {
                    // rotes Wachssiegel, oben links heller, mit dunklem Kreuz
                    var wax = Rgb(168 - dx * 4 - dy * 4 + n * 6, 30 - dx * 1 - dy * 1 + n * 4, 32 + n * 4);
                    if (r > 3.4) wax = Rgb(120 + n * 5, 18, 22);
                    if (System.Math.Abs(dx) < 0.8 && System.Math.Abs(dy) < 3 || System.Math.Abs(dy) < 0.8 && System.Math.Abs(dx) < 3) wax = Rgb(104, 14, 18);
                    return wax;
                }
                return brass;
            }
            case Epoch.Mechanics:
            {
                var brass = Rgb(204 + sheen + n * 6, 158 + sheen + n * 6, 68 + sheen * 0.6 + n * 5);
                // Zahnrad: Ring mit acht Zähnen und Loch
                double tooth = System.Math.Cos(ang * 8) > 0.2 ? 5.6 : 4.4;
                bool gear = r < tooth && r > 1.6;
                if (gear) return r > 3.6 ? Rgb(112 + n * 5, 82 + n * 4, 30 + n * 3) : Rgb(150 + n * 5, 110 + n * 4, 44 + n * 3);
                if (r <= 1.6) return Rgb(54, 40, 18);
                if (x is 11 or 21 && y is 14 or 24) return Rgb(120, 90, 36);
                return brass;
            }
            default:
            {
                var brass = Rgb(214 + sheen + n * 6, 168 + sheen + n * 6, 74 + sheen * 0.6 + n * 5);
                // gestanzter Stern mit fünf Zacken, rote Farbreste unten
                double spike = 0.5 + 0.5 * System.Math.Cos((ang + System.Math.PI / 2) * 5);
                double starR = 2.2 + 3.8 * System.Math.Pow(spike, 1.6);
                if (r < starR) return Rgb(120 + n * 5, 88 + n * 4, 32 + n * 3);
                if (y >= 24 && y <= 25 && x is >= 11 and <= 21) return Rgb(160, 36, 28);
                if (x is 11 or 21 && y is 14 or 24) return Rgb(110, 80, 32);
                return brass;
            }
        }
    }
}
