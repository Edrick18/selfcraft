using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

// Salz und Gepökeltes: Kacheln 0–19 ihres Bereichs
public static partial class TextureAtlas
{
    private static Texel? SaltTexel(int k, int px, int py) => k switch
    {
        Larder.TileRockSalt => RockSalt(px, py, 0),
        Larder.TileRockSaltTop => RockSaltTop(px, py),
        >= Larder.TileRockSaltVariants and < Larder.TileRockSaltVariants + 2 => RockSalt(px, py, k - Larder.TileRockSaltVariants + 1),
        Larder.TileSalt => SaltGrains(px, py),
        Larder.TileSaltLump => SaltCrystal(px, py),
        Larder.TileBrine => SaltWater(px, py, 8351, (142, 160, 140), 0.35),
        Larder.TileSeaWater => SaltWater(px, py, 8361, (58, 116, 126), 1),
        Larder.TilePanCopper => PanMetal(px, py, 8371, (188, 112, 76), (96, 142, 116)),
        Larder.TilePanBronze => PanMetal(px, py, 8381, (178, 136, 70), (112, 128, 84)),
        Larder.TilePanSoot => PanSoot(px, py),
        Larder.TileCrust => SaltCrust(px, py),
        Larder.TileCuredMeat => CuredFlesh(px, py, 8421, (88, 42, 34), (142, 98, 82)),
        Larder.TileMeatTopping => CuredFlesh(px, py, 8426, (126, 58, 47), (186, 142, 122)),
        Larder.TileCuredFat => CuredRind(px, py),
        Larder.TileCuredFish => DriedFish(px, py, 8441, (212, 194, 150)),
        Larder.TileRawInTub => RawInTub(px, py),
        Larder.TilePickles => PickledPieces(px, py),
        Larder.TileKraut => KrautStrands(px, py),
        Larder.TileBarrelInside => WetStaves(px, py),
        _ => null,
    };

    /// <summary>
    /// Steinsalz von der Seite: fast weiß, darin blasse Bänder in Rosa und Rost, verschieden breit und stellenweise dünn, und dünne graue Tonlagen.
    /// Eine Höhe in der Welt zeigt überall dieselbe Abwandlung (<see cref="Orientation"/> 3), und links und rechts liegt jedes Band gleich hoch: So
    /// laufen die Schichten durch. Oben und unten bleibt jede Abwandlung weiß, damit sie alle aneinander passen.
    /// </summary>
    private static Texel RockSalt(int x, int y, int variant)
    {
        int s = 8301 + variant * 20;
        double px = x + 0.5, py = y + 0.5, cloud = System.Math.Clamp(Value(s + 1, px, py, 16) * 0.5 + 0.2, 0, 0.6);
        (double R, double G, double B) c = (241 - cloud * 6, 235 - cloud * 20, 229 - cloud * 22), pink = (234, 212, 203), rust = (224, 194, 181), clay = (211, 202, 193);
        ReadOnlySpan<(double From, double Width, int Kind)> bands = variant switch
        {
            0 => [(4.5, 2.6, 0), (12, 1.1, 2), (16.5, 5.6, 1), (26, 1.8, 0)],
            1 => [(6, 7.5, 0), (19, 1, 2), (23.5, 2.2, 1)],
            _ => [(5, 1.4, 1), (10.5, 3, 0), (18, 1.2, 1), (21.5, 6, 0)],
        };
        for (int i = 0; i < bands.Length; i++)
        {
            var (from, width, kind) = bands[i];
            double half = width / 2 + Value(s + 40 + i, px, 0, 8) * System.Math.Min(0.5, width * 0.2), mid = from + width / 2 + Value(s + 50 + i, px, 0, 16) * 0.9 + Value(s + 60 + i, px, 0, 4) * 0.35;
            double k = System.Math.Clamp((half - System.Math.Abs(py - mid)) / 1.2 + 0.5, 0, 1); // weicher Rand
            k *= System.Math.Clamp(0.88 + Value(s + 70 + i, px, py * 2, 4) * 0.2, 0, 1);
            var to = kind == 0 ? pink : kind == 1 ? rust : clay;
            c = (c.R + (to.R - c.R) * k, c.G + (to.G - c.G) * k, c.B + (to.B - c.B) * k);
        }
        double v = SaltGlint(s + 3, px, py) * 0.45 + Value(s + 12, px, py * 4, 4) * 4 + (Hashing.Unit(s + 9, x, y, 1) - 0.5) * 9;
        return Rgb(c.R + v, c.G + v, c.B + v);
    }

    /// <summary>Steinsalz von oben: eine helle Lage mit rosa Schleiern, darin flache Kristallflächen.</summary>
    private static Texel RockSaltTop(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5, pink = System.Math.Clamp(0.3 + Value(8371, px, py, 16) * 0.5 + Value(8372, px, py, 8) * 0.25, 0, 1);
        double v = SaltGlint(8373, px, py) + (Hashing.Unit(8379, x, y, 1) - 0.5) * 9;
        return Rgb(241 - pink * 16 + v, 235 - pink * 48 + v, 229 - pink * 54 + v);
    }

    /// <summary>Spaltflächen im Salz: Jede kippt ein wenig anders ins Licht, einzelne blitzen; keine dunklen Fugen.</summary>
    private static double SaltGlint(int s, double px, double py)
    {
        var (d1, d2, id, cx, cy) = Cells(s, px, py, 8);
        double face = Hashing.Unit(s + 1, id, 0, 1), v = (face - 0.5) * 16 + System.Math.Clamp((cx - px + (cy - py)) * 1.6, -7, 9);
        if (face > 0.72 && System.Math.Abs(px - cx - (py - cy)) < 0.6 && d1 < 3) v += 12;
        return d2 - d1 < 0.5 ? v - 9 : v;
    }

    /// <summary>Feines Salz: fast weiß, Korn an Korn, einzelne blitzen.</summary>
    private static Texel SaltGrains(int x, int y)
    {
        double grain = Hashing.Unit(8331, x, y, 1), v = (Hashing.Unit(8332, x, y, 2) - 0.5) * 20 + Value(8333, x + 0.5, y + 0.5, 8) * 7;
        if (grain > 0.93) return Rgb(255, 255, 255);
        return grain < 0.12 ? Rgb(206 + v, 210 + v, 216 + v) : Rgb(236 + v, 237 + v, 238 + v);
    }

    /// <summary>Salzwasser: träge Schlieren, einzelne helle Flocken; Meerwasser (<paramref name="life"/> 1) mit Lichtern auf den Wellen.</summary>
    private static Texel SaltWater(int x, int y, int s, (int R, int G, int B) c, double life)
    {
        double px = x + 0.5, py = y + 0.5, wave = Value(s, px + Value(s + 1, px, py, 16) * 5, py, 8), v = wave * 14 * life + Value(s + 2, px, py, 16) * 9;
        if (wave > 0.52) v += 20 * life;
        if (Hashing.Unit(s + 3, x, y, 1) > 0.985) v += 46;
        return Rgb(c.R + v, c.G + v, c.B + v * 0.9);
    }

    /// <summary>Gehämmertes Blech: runde Hammerspuren, die am Rand glänzen, in den Mulden ein Hauch Patina.</summary>
    private static Texel PanMetal(int x, int y, int s, (int R, int G, int B) c, (int R, int G, int B) patina)
    {
        double px = x + 0.5, py = y + 0.5;
        var (d1, d2, id, cx, cy) = Cells(s, px, py, 8);
        double v = (Hashing.Unit(s + 1, id, 0, 1) - 0.5) * 16 + Value(s + 2, px, py, 8) * 9 + (Hashing.Unit(s + 3, x, y, 1) - 0.5) * 8;
        v += System.Math.Clamp((cx - px + (cy - py)) * 2.6, -13, 17);
        double green = System.Math.Clamp(Value(s + 4, px, py, 16) * 1.5 - 0.62, 0, 0.55);
        if (d2 - d1 < 0.7) v -= 9;
        return Rgb(c.R + (patina.R - c.R) * green + v, c.G + (patina.G - c.G) * green + v, c.B + (patina.B - c.B) * green + v * 0.8);
    }

    /// <summary>Ruß vom Feuer, stellenweise abgerieben bis aufs Metall.</summary>
    private static Texel PanSoot(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5, worn = System.Math.Clamp(Value(8391, px, py, 8) * 1.3 - 0.75, 0, 0.5), v = Value(8392, px, py, 4) * 7 + (Hashing.Unit(8393, x, y, 1) - 0.5) * 9;
        return Rgb(44 + worn * 90 + v, 39 + worn * 52 + v, 36 + worn * 32 + v);
    }

    /// <summary>Eingetrocknete Kruste: weiße Schollen, die Ränder wölben sich hoch, die Risse sind gelblich grau.</summary>
    private static Texel SaltCrust(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        var (d1, d2, id, cx, cy) = Cells(8401, px + Value(8402, px, py, 8) * 2, py + Value(8403, px, py, 8) * 2, 16);
        double v = (Hashing.Unit(8404, id, 0, 1) - 0.5) * 12 + (Hashing.Unit(8405, x, y, 1) - 0.5) * 16 + Value(8406, px, py, 8) * 8, edge = d2 - d1;
        if (edge < 0.7) return Rgb(186 + v, 178 + v, 164 + v);
        if (edge < 2) v += 12;
        return Rgb(232 + v, 230 + v, 224 + v);
    }

    /// <summary>Gepökeltes Fleisch: dunkle Fasern, helle Sehnen, Salz in den Poren.</summary>
    private static Texel CuredFlesh(int x, int y, int s, (int R, int G, int B) c, (int R, int G, int B) vein)
    {
        double px = x + 0.5, py = y + 0.5, bend = Value(s, px, py, 16) * 3;
        int row = (int)System.Math.Floor((py + bend) / 1.5);
        double fibre = Hashing.Unit(s + 1, row, x / 9, 1);
        double v = (fibre - 0.5) * 24 + Value(s + 2, px, py, 8) * 12 + (Hashing.Unit(s + 3, x, y, 1) - 0.5) * 8;
        if (Hashing.Unit(s + 4, x, y, 2) > 0.965) return Rgb(228 + v, 214 + v, 206 + v);
        double sinew = Hashing.Unit(s + 5, row, 0, 1) > 0.8 && Value(s + 6, px, row * 8 + 4, 8) > -0.1 ? 0.7 : 0; // kurze helle Streifen längs der Fasern
        return Rgb(c.R + (vein.R - c.R) * sinew + v, c.G + (vein.G - c.G) * sinew + v, c.B + (vein.B - c.B) * sinew + v);
    }

    /// <summary>
    /// Rohes Fleisch im Fass: wie das in der Hand (<see cref="FoodParts.RawMeat"/>), nur matter. Dort sieht man ein Stück, hier eine ganze Fläche in der
    /// Sonne, die sonst grell leuchtet.
    /// </summary>
    private static Texel RawInTub(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5, v = Value(8427, px, py * 2, 8) * 9 + (Hashing.Unit(8428, x, y, 1) - 0.5) * 8, marble = Value(8429, px, py, 8) * 0.6 + Value(8430, px, py, 4) * 0.4;
        return marble > 0.32 ? Rgb(204 + v, 170 + v, 152 + v) : Rgb(156 + v, 78 + v * 0.8, 70 + v * 0.7);
    }

    /// <summary>Schwarte: gelblich weißes Fett mit feinen Falten.</summary>
    private static Texel CuredRind(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5, fold = Value(8431, px, py * 3, 8), v = fold * 12 + (Hashing.Unit(8432, x, y, 1) - 0.5) * 9;
        if (fold < -0.45) v -= 20;
        return Rgb(224 + v, 204 + v, 166 + v);
    }

    /// <summary>Getrockneter Fisch: die Blätter des Fleischs in flachen Bögen, darauf eine Haut aus Salz.</summary>
    private static Texel DriedFish(int x, int y, int s, (int R, int G, int B) c)
    {
        double px = x + 0.5, py = y + 0.5, arc = px + System.Math.Abs(py - 16) * 0.45 + Value(s, px, py, 8) * 1.2, leaf = arc - System.Math.Floor(arc / 5) * 5;
        double v = (Hashing.Unit(s + 1, (int)System.Math.Floor(arc / 5), 0, 1) - 0.5) * 14 + (Hashing.Unit(s + 2, x, y, 1) - 0.5) * 9 + Value(s + 3, px, py, 16) * 8;
        if (leaf < 1) v -= 30;
        else if (leaf < 2) v += 9;
        double frost = System.Math.Clamp(Value(s + 4, px, py, 8) * 1.4 - 0.35, 0, 0.8);
        return Rgb(c.R + (244 - c.R) * frost + v, c.G + (242 - c.G) * frost + v, c.B + (238 - c.B) * frost + v);
    }

    /// <summary>Eingelegtes: Scheiben und Stücke von Möhre, Zwiebel und Rübe dicht an dicht in trüber Lake.</summary>
    private static Texel PickledPieces(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        var (d1, d2, id, cx, cy) = Cells(8451, px, py, 8);
        double v = (Hashing.Unit(8452, id, 0, 1) - 0.5) * 16 + (Hashing.Unit(8453, x, y, 1) - 0.5) * 8 + System.Math.Clamp((cx - px + (cy - py)) * 2, -9, 12), kind = Hashing.Unit(8454, id, 1, 1);
        if (d2 - d1 < 0.9) return Rgb(136 + v, 146 + v, 112 + v);
        if (d1 < 1.1) v += kind < 0.45 ? 22 : 8; // Mark in der Mitte
        return kind < 0.45 ? Rgb(214 + v, 122 + v, 44 + v * 0.7) : kind < 0.75 ? Rgb(222 + v, 216 + v, 188 + v) : Rgb(176 + v, 120 + v, 140 + v);
    }

    /// <summary>Sauerkraut: feine, blassgelbe Fäden kreuz und quer, dazwischen Schatten.</summary>
    private static Texel KrautStrands(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5, best = 0, shade = 0;
        for (int k = 0; k < 3; k++)
        {
            double a = 0.35 + k * 1.15, u = px * System.Math.Cos(a) + py * System.Math.Sin(a) + Value(8461 + k, px, py, 16) * 3.2;
            double row = System.Math.Floor(u / 2.6), off = System.Math.Abs(u / 2.6 - row - 0.5) * 2, level = Hashing.Unit(8465, (int)row, k, 1);
            double height = (1 - off) * (0.55 + 0.45 * level);
            if (height > best) (best, shade) = (height, level);
        }
        double v = (shade - 0.5) * 26 + (Hashing.Unit(8466, x, y, 1) - 0.5) * 8 + (best < 0.3 ? -46 : best < 0.45 ? -16 : 6);
        return Rgb(220 + v, 212 + v, 158 + v * 0.9);
    }

    /// <summary>Boden im Fass: nasse Dauben, dunkel vom Gerben, Gären und Pökeln.</summary>
    private static Texel WetStaves(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        int stave = x / 8;
        double grain = Value(8471 + stave, px * 2.2, py * 0.35, 4), v = (Hashing.Unit(8475, stave, 0, 1) - 0.5) * 12 + grain * 9 + (Hashing.Unit(8476, x, y, 1) - 0.5) * 6;
        if (x % 8 == 0) v -= 20;
        return Rgb(78 + v, 56 + v, 36 + v);
    }

    /// <summary>Bruchfläche eines Brockens: große, glasige Flächen in Rosa mit hellen Kanten.</summary>
    private static Texel SaltCrystal(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        var (d1, d2, id, cx, cy) = Cells(8341, px, py, 16);
        double face = Hashing.Unit(8342, id, 0, 1), v = (face - 0.5) * 26 + Value(8343, px, py, 8) * 8 + System.Math.Clamp((cx - px + (cy - py)) * 1.2, -10, 14);
        if (d2 - d1 < 0.7) v += 22;
        return Rgb(236 + v, 184 + v, 176 + v);
    }
}
