using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Bilder der weiteren Baustoffe (<see cref="MoreBlocks"/>), hier die Gesteine: Schieferton, Schlackegestein und alles Behauene (<see cref="MoreRocks"/>).</summary>
public static partial class TextureAtlas
{
    private static Texel? MoreTexel(int tile, int x, int y) => MoreBlocks.Local(tile) switch
    {
        < 0 => null,
        < MoreBlocks.TileFloor and var k => MoreRockTexel(k - MoreBlocks.TileRocks, x, y),
        < MoreBlocks.TileSands and var k => k - MoreBlocks.TileFloor is var t && t < MoreTiles.Count ? TileWall(GlazeIds.TileKinds + t, x, y) : TileFace(GlazeIds.TileKinds + t - MoreTiles.Count, x, y),
        < MoreBlocks.TileEarth and var k => LocalSand(k - MoreBlocks.TileSands, x + 0.5, y + 0.5),
        < MoreBlocks.TileCrystal and var k => MoreEarthTexel((k - MoreBlocks.TileEarth) / MoreEarth.Looks, (k - MoreBlocks.TileEarth) % MoreEarth.Looks, x, y),
        < MoreBlocks.TileWoods => Facets(28900, x + 0.5, y + 0.5, (126, 160, 64)), // Olivin
        var k => MoreWoodTexel(k - MoreBlocks.TileWoods, x, y),
    };

    private static Texel MoreRockTexel(int k, int x, int y)
    {
        var (kind, i, v) = MoreRocks.LookOf(k);
        int rock = Rocks.Count + i;
        return kind switch
        {
            MoreRocks.Look.Raw => i == MoreRocks.ShaleAt ? ShaleHi(28000 + v * 7919, x + 0.5, y + 0.5) : ScoriaHi(28100 + v * 7919, x + 0.5, y + 0.5),
            MoreRocks.Look.Ashlar => AshlarTexel(rock, v, x, y),
            MoreRocks.Look.Polished => PolishedTexel(rock, v, x, y),
            MoreRocks.Look.Dry => DrystoneTexel(StoneWalls.Shale, v, x, y),
            MoreRocks.Look.Cobble => CobbleTexel(StoneWalls.Shale, v, x, y),
            MoreRocks.Look.Fan => FanTexel(StoneWalls.Shale, v, x, y),
            MoreRocks.Look.Cracked => CrackedTexel(rock, v, x, y),
            MoreRocks.Look.Aged => AgedTexel(rock, v, x, y),
            MoreRocks.Look.AgedPolished => AgedPolishedTexel(rock, v, x, y),
            MoreRocks.Look.MossSide => MossyHi(v, x, y, rock, MossKind.Side),
            MoreRocks.Look.MossTop => MossyHi(v, x, y, rock, MossKind.Top),
            MoreRocks.Look.Bare => MossyHi(v, x, y, rock, MossKind.Bare),
            _ => StainedHi(28200 + i * 13, x, y, rock),
        };
    }

    // ---------------- roh ----------------

    /// <summary>
    /// Schieferton: dunkel olivgrau, in papierdünne Blätter gespalten, die an den Kanten ausfransen. Dunkler und wärmer als Schiefer, viel feiner
    /// geblättert als Tonstein. Der Zug der Blätter ist in allen Abwandlungen gleich, darum laufen sie von Block zu Block weiter.
    /// </summary>
    private static Texel ShaleHi(int seed, double x, double y)
    {
        const int common = 28000;
        double bed = y + Fbm(common + 1, x, y, 16) * 1.8, leaf = bed / 2;
        int li = Wrap((int)System.Math.Floor(leaf), 16);
        double part = leaf - System.Math.Floor(leaf), light = (Hashing.Unit(common, li, 0, 3) - 0.5) * 22;
        // Blatt bricht hier und da ab: dahinter liegt das nächste tiefer
        double ends = Value(seed + 10 + li, x, 3.5 + li, 8) + Value(seed + 40, x, y, 4) * 0.4;
        if (ends > 0.18) light -= 12;
        else if (part < 0.5) light += 8; // die Oberkante des Blatts fängt Licht
        if (part >= 0.5 && Value(seed + 60, x, y, 4) > -0.25) light -= 13; // Spalt darunter
        light += Rough(seed + 5, x, y) * 14 + (Hashing.Unit(seed, (int)x, (int)y, 6) - 0.5) * 13 + Fissure(seed + 70, x, y, 0.3) * 22 + Value(seed + 7, x, y, 16) * 4;
        double rust = System.Math.Clamp((Fbm(seed + 21, x, y, 8) - 0.25) * 2.2, 0, 1); // rostige Häutchen
        return Rgb(91 + light + rust * 20, 87 + light + rust * 7, 75 + light - rust * 4);
    }

    /// <summary>Schlackegestein: rostrot bis dunkelviolett, durch und durch voller Blasen; jede Blase hat einen dunklen Grund und einen hellen Rand unten.</summary>
    private static Texel ScoriaHi(int seed, double x, double y)
    {
        double tint = Fbm(seed + 9, x, y, 16), light = Rough(seed + 3, x, y) * 20 + (Hashing.Unit(seed, (int)x, (int)y, 6) - 0.5) * 16 + Value(seed + 5, x, y, 8) * 6;
        double wx = x + Value(seed + 1, x, y, 4) * 0.9, wy = y + Value(seed + 2, x, y, 4) * 0.9;
        void Holes(int s, int cell, double share, double small, double large)
        {
            var (d1, _, id, cx, cy) = Cells(s, wx, wy, cell);
            if (Hashing.Unit(s, id, 0, 3) > share) return;
            double size = small + Hashing.Unit(s, id, 1, 3) * (large - small);
            if (d1 < size) light -= 42 - 14 * (d1 / size) - (wy - cy + (wx - cx)) * 5;
            else if (d1 < size + 0.9) light += wx - cx + (wy - cy) > 0 ? 17 : -6;
        }
        Holes(seed + 20, 8, 0.75, 1.1, 2.6);
        Holes(seed + 30, 4, 0.55, 0.5, 1.2);
        double k = 1 + light / 105;
        return Rgb((124 + tint * 16) * k, (72 + tint * 3) * k, (59 - tint * 6) * k);
    }

    // ---------------- behauen und poliert (DressedRock) ----------------

    /// <summary>
    /// Farbe von behauenem Gestein aus <see cref="MoreRocks"/>, siehe <see cref="DressedRock"/>: nah am Fels, seine Zeichnung ruhig (Mauer) oder kräftig (Platte).
    /// </summary>
    private static (double R, double G, double B) DressedMore(int i, int seed, double x, double y, double cloud, double fine, double depth)
    {
        int px = (int)System.Math.Floor(x), py = (int)System.Math.Floor(y);
        double grit = Hashing.Unit(seed, px, py, 5), light;
        switch (i)
        {
            case 0: // Hornstein: wachsig, helle und dunkle Schlieren, muschlig
            {
                double band = System.Math.Sin((x + y * 1.6 + Fbm(seed, x, y, 16) * 11) * System.Math.PI / 8);
                light = band * 9 * depth + cloud * 9 + fine * 3 + (grit > 0.97 ? 12 : 0);
                return (131 + light, 117 + light, 101 + light * 0.95);
            }
            case 1: // Phyllit: seidige, leicht gewellte Lagen
            {
                double wave = y + System.Math.Sin((x + Value(seed, x, y, 8) * 5) * System.Math.PI / 8) * 1.1;
                light = (Hashing.Unit(seed, Wrap((int)System.Math.Floor(wave), 32), 0, 6) - 0.5) * 20 * depth + cloud * 6 + fine * 3 + (grit > 0.95 ? 20 * depth : 0);
                return (114 + light, 124 + light, 114 + light);
            }
            case 2: // Peridotit: dunkelgrün, dicht voller Olivin
            {
                var grain = Cells(seed + 1, x, y, 4);
                double kind = Hashing.Unit(seed, grain.Id, 2, 3);
                light = cloud * 6 + fine * 4 + (grit - 0.5) * 7;
                return kind < 0.42 && grain.D1 < 0.9 + kind * 2 ? (98 + 14 * depth + light, 112 + 14 * depth + light, 60 + light) : (68 + light, 80 + light, 62 + light);
            }
            case 3: // Bauxit: rund angeschnittene Knollen
            {
                var pea = Cells(seed + 1, x + Value(seed + 2, x, y, 4) * 0.6, y + Value(seed + 3, x, y, 4) * 0.6, 8);
                double size = 1.6 + Hashing.Unit(seed, pea.Id, 3, 3) * 1.8;
                light = cloud * 7 + fine * 4 + (grit - 0.5) * 8;
                if (pea.D1 < size) return (152 + 32 * depth + light, 92 + 38 * depth + light, 66 + 32 * depth + light);
                if (pea.D1 < size + 0.8) light -= 14 * depth;
                return (152 + light, 90 + light, 65 + light);
            }
            case 4: // Suevit: Glasfetzen und helle Trümmer
            {
                var clast = Cells(seed + 1, x + Value(seed + 2, x, y, 2), y + Value(seed + 3, x, y, 2), 8);
                double kind = Hashing.Unit(seed, clast.Id, 2, 3);
                light = cloud * 6 + fine * 4 + (grit - 0.5) * 9;
                if (clast.D2 - clast.D1 > 2.4 && kind < 0.36) return (130 - 62 * depth + light, 125 - 60 * depth + light, 120 - 54 * depth + light);
                if (clast.D2 - clast.D1 > 2.4 && kind > 0.72) light += 26 * depth;
                return (130 + light, 124 + light, 117 + light);
            }
            case 5: // Schieferton: feine Blätter
            {
                double leaf = (Hashing.Unit(seed, py, px / 13, 6) - 0.5) * 8 + (Hashing.Unit(seed, py, 0, 7) - 0.5) * 13;
                light = leaf * depth * 0.8 + cloud * 7 + fine * 2;
                return (96 + light, 91 + light, 78 + light);
            }
            case 6: // Kimberlit: blaugrün mit eckigen Trümmern und roten Granaten
            {
                var clast = Cells(seed + 1, x, y, 8);
                double kind = Hashing.Unit(seed, clast.Id, 2, 3);
                light = cloud * 6 + fine * 4 + (grit - 0.5) * 8;
                if (Fleck(seed + 9, x, y, 0.3, 1.1) is (< 0.12, > 0)) return (128 + light, 70 + light, 66 + light);
                return clast.D2 - clast.D1 > 2.2 && kind < 0.5 ? (76 + 30 * depth + light, 86 + 24 * depth + light, 92 + 10 * depth + light) : (76 + light, 86 + light, 92 + light);
            }
            case 7:
                light = cloud * 13 + fine * 3 + (grit - 0.5) * 6;
                return (152 + light, 84 + light, 77 + light * 0.9);
            default:
                light = cloud * 13 + fine * 3 + (grit - 0.5) * 6;
                return (68 + light, 111 + light, 90 + light);
        }
    }
}
