using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Oberflächen der Gruppe „Gestein“ (Kacheln 0–63 der Gruppe, keine Symbole), im Stil der alten Gesteine (TextureAtlas.Style.Ore.cs): raue Bruchfläche im Licht
/// von oben links, keine großen Flecken, damit eine Felswand nicht in Kästchen zerfällt.
/// </summary>
public static partial class TextureAtlas
{
    private static Texel? RocksTexel(int k, int x, int y) => k switch
    {
        < Rocks.TileRockMore => NewRock(k, 0, x + 0.5, y + 0.5),
        < Rocks.TileStain0 => NewRock((k - Rocks.TileRockMore) / 2, (k - Rocks.TileRockMore) % 2 + 1, x + 0.5, y + 0.5),
        < Rocks.TileAshlar0 => StainedHi(11900 + k * 13, x, y, Rocks.Old + k - Rocks.TileStain0),
        < Rocks.TileAshlarMore => AshlarTexel(Rocks.Old + k - Rocks.TileAshlar0, 0, x, y),
        < Rocks.TilePolished0 => AshlarTexel(Rocks.Old + (k - Rocks.TileAshlarMore) / 2, (k - Rocks.TileAshlarMore) % 2 + 1, x, y),
        < Rocks.TilePolishedMore => PolishedTexel(Rocks.Old + k - Rocks.TilePolished0, 0, x, y),
        < Rocks.TileEnd => PolishedTexel(Rocks.Old + (k - Rocks.TilePolishedMore) / 2, (k - Rocks.TilePolishedMore) % 2 + 1, x, y),
        _ => null,
    };

    /// <summary>Bemooste Seite, bemooste Oberseite und verwittert, je in drei Abwandlungen, in der Ordnung der alten Gesteine.</summary>
    private static Texel RockMossTexel(int k, int x, int y) =>
        MossyHi(k / 6 % BlockRegistry.MossVariants, x, y, Rocks.Old + k % 6, (MossKind)(k / (6 * BlockRegistry.MossVariants)));

    // ---------------- roh ----------------

    private static Texel NewRock(int rock, int variant, double x, double y)
    {
        int seed = 11000 + rock * 120 + variant * 7919;
        return rock switch
        {
            0 => GneissHi(seed, x, y),
            1 => MarbleHi(seed, x, y),
            2 => AndesiteHi(seed, x, y),
            3 => ChalkHi(seed, x, y),
            4 => ConglomerateHi(seed, x, y),
            _ => ClaystoneHi(seed, x, y),
        };
    }

    /// <summary>
    /// Gneis: feine, sanft gewellte Bänder, helle aus Feldspat und Quarz, dunkle aus Glimmer, in den hellen einzelne Augen. Der Verlauf der Bänder ist in allen
    /// Abwandlungen gleich, darum laufen sie von Block zu Block weiter; Körner, Augen und Unterbrechungen wechseln.
    /// </summary>
    private static Texel GneissHi(int seed, double x, double y)
    {
        const int common = 11000;
        double bed = y + Fbm(common + 1, x, y, 16) * 3.2 + Value(common + 3, x, y, 8) * 1.1, turn = bed * System.Math.PI / 16;
        double wave = System.Math.Sin(turn * 5) * 0.55 + System.Math.Sin(turn * 8 + 1.3) * 0.45 + System.Math.Sin(turn * 3 + 4) * 0.3;
        wave += Value(seed + 9, x, y * 2, 8) * 0.55 + Value(seed + 10, x, y * 4, 8) * 0.35; // Linsen: Bänder reißen ab und setzen wieder an
        double band = SmoothBand(wave), light = Rough(seed + 5, x, y) * 22 + (Hashing.Unit(seed, (int)x, (int)y, 5) - 0.5) * 17 + Fissure(seed + 60, x, y, 0.25) * 24;
        var (pick, deep) = Fleck(seed + 40, x, y, 0.4, 1.4);
        if (deep > 0 && band > 0.6 && pick > 0.7) light += 16; // Auge aus Feldspat
        if (deep > 0 && pick < 0.16) light -= 20;
        return Rgb(100 + 56 * band + light, 98 + 49 * band + light, 98 + 44 * band + light);
    }

    /// <summary>Weicher Übergang zwischen dunklem (0) und hellem Band (1).</summary>
    private static double SmoothBand(double wave)
    {
        double t = System.Math.Clamp((wave + 0.65) / 1.1, 0, 1);
        return t * t * (3 - 2 * t);
    }

    /// <summary>Marmor: zuckerkörnig weiß, mit breiten, weichen, schräg ziehenden blaugrauen Schlieren.</summary>
    private static Texel MarbleHi(int seed, double x, double y)
    {
        var (d1, d2, id, cx, cy) = Cells(seed, x + Value(seed + 1, x, y, 4), y + Value(seed + 2, x, y, 4), 4);
        double light = Rough(seed + 5, x, y) * 22 + (Hashing.Unit(seed, id, 0, 3) - 0.5) * 24 + System.Math.Clamp((cx - x + (cy - y)) * 2, -7, 7) + (Hashing.Unit(seed, (int)x, (int)y, 5) - 0.5) * 16
            + Fissure(seed + 60, x, y, 0.2) * 24;
        if (d2 - d1 < 0.4) light -= 6;
        // x + y und y − x laufen am Rand der Kachel nahtlos durch; der Zug ist in allen Abwandlungen gleich, nur seine Kraft wechselt
        const int common = 11120;
        double vein = System.Math.Abs(Value(common + 11, x + y, y - x, 16) + Fbm(common + 12, x, y, 8) * 0.5);
        double grey = System.Math.Clamp(1 - vein / 0.42, 0, 1) * System.Math.Clamp(0.55 + Value(seed + 14, x, y, 8) * 0.8, 0, 1);
        return Rgb(206 + light - grey * 42, 203 + light - grey * 37, 197 + light - grey * 27);
    }

    /// <summary>Andesit: dichte, warm graue Lava voller kleiner heller Feldspate, dazwischen dunkle Nadeln aus Hornblende.</summary>
    private static Texel AndesiteHi(int seed, double x, double y)
    {
        double light = Rough(seed + 3, x, y) * 25 + Value(seed + 5, x, y, 8) * 5 + (Hashing.Unit(seed, (int)x, (int)y, 6) - 0.5) * 13 + Fissure(seed + 60, x, y, 0.2) * 26;
        var (_, _, id, cx, cy) = Cells(seed + 20, x, y, 4);
        double pick = Hashing.Unit(seed, id, 0, 3), turn = Hashing.Unit(seed, id, 1, 3) * System.Math.PI, size = 0.7 + Hashing.Unit(seed, id, 2, 3) * 0.9;
        double u = (x - cx) * System.Math.Cos(turn) + (y - cy) * System.Math.Sin(turn), v = (y - cy) * System.Math.Cos(turn) - (x - cx) * System.Math.Sin(turn);
        if (pick < 0.52 && System.Math.Abs(u) < size && System.Math.Abs(v) < size * 0.62) return Rgb(156 + light * 0.8 - v * 8, 152 + light * 0.8 - v * 8, 143 + light * 0.8 - v * 8);
        if (pick > 0.8 && System.Math.Abs(v) < 0.5 && System.Math.Abs(u) < size + 0.7) light -= 32;
        return Rgb(107 + light, 103 + light, 97 + light);
    }

    /// <summary>Kreide: fast weiß und weich, in flache Schalen gebrochen, mit Staub in den Mulden und haarfeinen Rissen.</summary>
    private static Texel ChalkHi(int seed, double x, double y)
    {
        double wx = x + Fbm(seed + 1, x, y, 8) * 4, wy = y + Fbm(seed + 2, x, y, 8) * 4;
        var (d1, d2, id, cx, cy) = Cells(seed + 60, wx, wy, 8);
        double turn = Hashing.Unit(seed, id, 0, 61) * System.Math.Tau, light = ((wx - cx) * System.Math.Cos(turn) + (wy - cy) * System.Math.Sin(turn)) * 2.6;
        if (d2 - d1 < 0.5) light -= 9;
        light += Rough(seed, x, y) * 28 + Value(seed + 7, x, y, 16) * 5 + (Hashing.Unit(seed, (int)x, (int)y, 3) - 0.5) * 17 + Fissure(seed + 80, x, y, 0.2) * 40;
        var (pick, deep) = Fleck(seed + 40, x, y, 0.4, 1.3);
        if (deep > 0) light += pick < 0.22 ? -20 : pick > 0.85 ? 10 : 0;
        double warm = Fbm(seed + 9, x, y, 16) * 5;
        return Rgb(214 + light + warm * 0.4, 210 + light, 197 + light - warm);
    }

    /// <summary>Konglomerat: gerundete Kiesel aus vielerlei Gestein, dicht gepackt in sandigem Kitt.</summary>
    private static Texel ConglomerateHi(int seed, double x, double y)
    {
        double wx = x + Value(seed + 1, x, y, 8) * 1.6, wy = y + Value(seed + 2, x, y, 8) * 1.6, grit = Hashing.Unit(seed, (int)x, (int)y, 4) - 0.5;
        var (d1, d2, id, cx, cy) = Cells(seed, wx, wy, 8);
        double size = 1.7 + Hashing.Unit(seed, id, 1, 30) * 1.9;
        if (d1 > size || d2 - d1 < 0.8 || Hashing.Unit(seed, id, 2, 30) < 0.24)
        {
            (wx, wy) = (x, y);
            (d1, d2, id, cx, cy) = Cells(seed + 5, x, y, 4);
            (id, size) = (id + 1000, 0.9 + Hashing.Unit(seed, id, 1, 31) * 0.9);
            if (d1 > size) // der Kitt: verfestigter Sand
                return Tone((138, 120, 98), Rough(seed + 8, x, y) * 24 + grit * 26 + Value(seed + 9, x, y, 8) * 8 + Fissure(seed + 60, x, y, 0.4) * 24 - (d1 - size < 0.7 ? 7 : 0));
        }
        double k = Hashing.Unit(seed, id, 0, 30), light = System.Math.Clamp((cx - wx + (cy - wy)) * 12 / size, -16, 16) + grit * 13 + (k * 17 % 1 - 0.5) * 16;
        return Tone(k < 0.28 ? (146, 138, 130) : k < 0.5 ? (118, 111, 107) : k < 0.72 ? (146, 116, 98) : k < 0.88 ? (170, 158, 136) : (98, 92, 90), light);
    }

    /// <summary>Tonstein: rotbraun und stumpf, in papierdünnen Lagen, die in kleine Scherben zerspringen.</summary>
    private static Texel ClaystoneHi(int seed, double x, double y)
    {
        double wx = x + Fbm(seed + 1, x, y, 8) * 1.6, wy = (y + Fbm(seed + 2, x, y, 16) * 2) * 2;
        var (d1, d2, id, cx, cy) = Cells(seed, wx, wy, 8);
        double own = Hashing.Unit(seed, id, (int)System.Math.Floor(wy / 32) & 1, 70), light = (own - 0.5) * 24 + System.Math.Clamp((cy - wy) * 1.5 + (cx - wx) * 0.5, -9, 9);
        if (d2 - d1 < 0.9) light -= 11;
        double layer = y + Fbm(seed + 4, x, y, 16) * 2.2;
        light += (Hashing.Unit(seed, Wrap((int)System.Math.Floor(layer), 32), 0, 71) - 0.5) * 13;
        light += Rough(seed + 5, x, y) * 15 + (Hashing.Unit(seed, (int)x, (int)y, 6) - 0.5) * 11 + Fissure(seed + 60, x, y, 0.35) * 22;
        double pale = System.Math.Clamp((Fbm(seed + 21, x, y, 8) - 0.2) * 2, 0, 1); // ausgeblichene, graue Stellen
        return Rgb(131 + light - pale * 8, 103 + light + pale * 3, 87 + light + pale * 11);
    }

    // ---------------- behauen und poliert ----------------

    /// <summary>Quader der neuen Gesteine: wie verschieden hell die Steine sind und wie scharf ihre Kanten.</summary>
    private static readonly (double Spread, double Keen)[] NewRockLook = [(38, 0.95), (34, 0.85), (28, 0.8), (36, 0.75), (40, 0.9), (30, 0.75), (30, 0.85), (32, 0.75),
        (34, 0.8), (28, 0.8), (26, 0.7), (34, 0.85), (34, 0.85), (26, 0.7), (28, 0.75), (34, 0.85), (34, 0.85)];

    /// <summary>Farbe von behauenem oder poliertem Gestein der Gruppe, siehe <see cref="DressedRock"/>.</summary>
    private static (double R, double G, double B) DressedNewRock(int rock, int seed, double x, double y, double cloud, double fine, double depth)
    {
        int px = (int)System.Math.Floor(x), py = (int)System.Math.Floor(y);
        double grit = Hashing.Unit(seed, px, py, 5);
        switch (rock)
        {
            case 0:
            {
                // Gneis: weiche Wellen aus Hell und Dunkel, in den hellen Augen, in den dunklen Glimmer
                double bed = y + Fbm(seed, x, y, 16) * 4 + Value(seed + 9, x, y, 8) * 1.5, wave = System.Math.Sin(bed * System.Math.PI / 3.2) * 0.6 + System.Math.Sin(bed * System.Math.PI / 2 + 1.3) * 0.5 + Value(seed + 12, x, y, 8) * 0.5;
                double light = wave * 15 * depth + cloud * 5 + fine * 3 + (grit < 0.07 ? -16 * depth : grit > 0.94 ? 12 * depth : 0);
                return (144 + light, 137 + light, 132 + light * 0.95);
            }
            case 1:
            {
                double light = cloud * 9 + fine * 3 + (grit - 0.5) * 7;
                return (212 + light, 207 + light, 199 + light);
            }
            case 2:
            {
                var grain = Cells(seed + 1, x, y, 4);
                double kind = Hashing.Unit(seed, grain.Id, 2, 3), light = cloud * 6 + fine * 4 + (kind < 0.45 && grain.D1 < 1.1 ? 32 * depth : kind > 0.85 && grain.D1 < 0.9 ? -20 * depth : 0);
                return (111 + light, 107 + light, 101 + light);
            }
            case 3:
            {
                double light = cloud * 8 + fine * 3 + (grit < 0.03 ? -15 : 0);
                return (222 + light, 217 + light, 206 + light * 0.95);
            }
            case 4:
            {
                // Konglomerat: angeschnittene Kiesel im Kitt
                var stone = Cells(seed + 1, x + Value(seed + 2, x, y, 4) * 0.8, y + Value(seed + 3, x, y, 4) * 0.8, 8);
                double kind = Hashing.Unit(seed, stone.Id, 2, 3), light = cloud * 5 + fine * 4, w = 0.75 * depth;
                bool pebble = stone.D1 < 1.8 + Hashing.Unit(seed, stone.Id, 3, 3) * 1.8 && stone.D2 - stone.D1 > 0.7;
                var c = !pebble ? (R: 142.0, G: 124.0, B: 103.0) : kind < 0.3 ? (R: 158.0, G: 149.0, B: 139.0) : kind < 0.55 ? (R: 120.0, G: 113.0, B: 108.0) : kind < 0.78 ? (R: 150.0, G: 117.0, B: 99.0) : (R: 174.0, G: 161.0, B: 137.0);
                return (142 + (c.R - 142) * w + light, 124 + (c.G - 124) * w + light, 103 + (c.B - 103) * w + light);
            }
            default:
            {
                double lamina = (Hashing.Unit(seed, py, px / 11, 6) - 0.5) * 7 + (Hashing.Unit(seed, py, 0, 7) - 0.5) * 10, light = lamina * depth * 0.8 + cloud * 7 + fine * 2;
                return (136 + light, 107 + light, 91 + light);
            }
        }
    }
}
