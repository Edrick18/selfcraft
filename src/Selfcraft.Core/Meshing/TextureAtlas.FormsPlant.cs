using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Die Kacheln, aus denen die Körper der Gruppe „Pflanzen, Samen und lose Dinge“ gebaut sind (<c>Models.FormsPlant.cs</c>): Blätter mit gezacktem Umriss, Blüten,
/// Pilzhüte, Laub, Samenhäufchen je Sorte, Brocken von Kupfer, Zinn und Eisen und so weiter. Sie liegen im Bereich der Gruppe
/// (<see cref="BlockRegistry.TileFormPlant0"/>, höchstens <see cref="BlockRegistry.FormPlantTiles"/>) und sind keine Gegenstandssymbole, sondern Oberflächen für
/// Quader. Die schlichten Stoffe sehen überall gleich aus (ein kleiner Quader zeigt nur einen Ausschnitt, der Rest wiederholt sich); die
/// Blätter (<see cref="PlantParts.Frond"/>, <see cref="PlantParts.BigLeaf"/>, <see cref="PlantParts.BromLeaf"/>, <see cref="PlantParts.PumpkinLeaves"/>) haben
/// einen durchsichtigen Rand und sind für eine bestimmte Lage des Quaders gemalt: sein Maß in Pixeln (16 je Block, Ursprung an der Blockecke) mal zwei
/// ergibt den Bildpunkt in der Kachel (32 × 32); bei Flächen nach oben und unten läuft die Kachel in Z-Richtung nach unten. Ein Blatt ist ein flacher
/// Quader, dessen breite Flächen (oben und unten) das Blatt zeigen und dessen schmale Ränder die ganz durchsichtige Kachel <see cref="PlantParts.Clear"/> tragen,
/// sonst sähe man dort Streifen, die dem Umriss nicht folgen.
/// </summary>
public static class PlantParts
{
    public const int Frond = 0, BigLeaf = 1, BromLeaf = 2, Grass = 3, Foliage = 4, FoliageLight = 5,
        PetalRed = 6, PetalBlue = 7, PetalWhite = 8, PetalYellow = 9, CenterDark = 10, CenterGold = 11,
        CapBrown = 12, CapRed = 13, CapRedDots = 14, Stalk = 15, Gills = 16, Berry = 17,
        DryStem = 18, PumpkinLeaves = 19, PumpkinLeavesDry = 20,
        Sack = 21, Acorn = 22, AcornCap = 23, Cassava = 24,
        NuggetCopper = 25, NuggetTin = 26, NuggetIron = 27, Flint = 28,
        Seed0 = 29;

    /// <summary>Die letzte Kachel ist ganz durchsichtig (der Rand der dünnen Blätter, siehe unten); sie liegt hinter den Samen.</summary>
    public const int Clear = Seed0 + SeedKinds;

    /// <summary>So viele Sorten Samen haben eine eigene Kachel (Dinkel, Lein, Möhre, Zwiebel, Rübe, Roggen, Kohl, Pastinake, Soja, Erdnuss, Amaranth, Sonnenblume, Reis, Kürbis, Fenchel, Süßholz).</summary>
    public const int SeedKinds = 16;

    /// <summary>So viele Kacheln; so viele reserviert <see cref="BlockRegistry.FormPlantTiles"/> höchstens.</summary>
    public const int Count = Clear + 1;

    /// <summary>Die Kachel Nummer <paramref name="k"/> (0 bis <see cref="Count"/> − 1) im Atlas.</summary>
    public static int Tile(int k) => BlockRegistry.TileFormPlant0 + k;
}

public static partial class TextureAtlas
{
    /// <summary>Bildpunkt (x, y) der Kachel; <c>null</c>, wenn die Kachel nicht in diesem Bereich liegt oder noch keiner sie malt.</summary>
    private static Texel? PlantFormTexel(int tile, int x, int y)
    {
        if (tile < BlockRegistry.TileFormPlant0 || tile >= BlockRegistry.TileFormPlant0 + BlockRegistry.FormPlantTiles) return null;
        int k = tile - BlockRegistry.TileFormPlant0;
        if (k >= PlantParts.Seed0 && k < PlantParts.Seed0 + PlantParts.SeedKinds) return PfSeeds(k - PlantParts.Seed0, x, y);
        if (k == PlantParts.Clear) return Clear;
        return k switch
        {
            PlantParts.Frond => PfFrond(x, y),
            PlantParts.BigLeaf => PfBigLeaf(x, y),
            PlantParts.BromLeaf => PfBromLeaf(x, y),
            PlantParts.Grass => PfGrass(x, y),
            PlantParts.Foliage => PfFoliage(x, y, false),
            PlantParts.FoliageLight => PfFoliage(x, y, true),
            PlantParts.PetalRed => PfPetal(x, y, (216, 38, 34), (166, 20, 26), (240, 96, 80), 8610),
            PlantParts.PetalBlue => PfPetal(x, y, (64, 98, 218), (40, 64, 168), (130, 164, 244), 8620),
            PlantParts.PetalWhite => PfPetal(x, y, (246, 246, 238), (210, 214, 204), (255, 255, 252), 8630),
            PlantParts.PetalYellow => PfPetal(x, y, (252, 208, 40), (226, 164, 18), (255, 238, 120), 8640),
            PlantParts.CenterDark => PfCenter(x, y, (40, 30, 34), (20, 14, 18), (110, 96, 100), 8650),
            PlantParts.CenterGold => PfCenter(x, y, (246, 180, 28), (206, 124, 10), (255, 226, 110), 8660),
            PlantParts.CapBrown => PfCapBrown(x, y),
            PlantParts.CapRed => PfCapRed(x, y, false),
            PlantParts.CapRedDots => PfCapRed(x, y, true),
            PlantParts.Stalk => PfStalk(x, y),
            PlantParts.Gills => PfGills(x, y),
            PlantParts.Berry => PfBerry(x, y),
            PlantParts.DryStem => PfDryStem(x, y),
            PlantParts.PumpkinLeaves => PfPumpkinLeaves(x, y, false),
            PlantParts.PumpkinLeavesDry => PfPumpkinLeaves(x, y, true),
            PlantParts.Sack => PfSack(x, y),
            PlantParts.Acorn => PfAcorn(x, y),
            PlantParts.AcornCap => PfAcornCap(x, y),
            PlantParts.Cassava => PfCassava(x, y),
            PlantParts.NuggetCopper => PfLump(x, y, (224, 120, 42), (146, 66, 28), (255, 182, 100), 8800, (52, 168, 132)),
            PlantParts.NuggetTin => PfLump(x, y, (58, 42, 48), (26, 16, 20), (228, 218, 204), 8810, null),
            PlantParts.NuggetIron => PfLump(x, y, (122, 52, 38), (68, 28, 24), (166, 90, 54), 8820, null),
            PlantParts.Flint => PfFlint(x, y),
            _ => null,
        };
    }

    private static double PfNoise(int seed, int x, int y) => Hashing.Unit(seed, x, y, 61) - 0.5;

    private static Texel PfMul((int R, int G, int B) c, double k) => Rgb(c.R * k, c.G * k, c.B * k);

    private static Texel PfAdd((int R, int G, int B) c, double d) => Rgb(c.R + d, c.G + d, c.B + d);

    // ---------------- Blätter mit Umriss ----------------

    /// <summary>
    /// Farnwedel (flacher Quader x 5,5 bis 10,5, z 8 bis 15, die breiten Flächen oben und unten): in der Mitte die Spindel, rechts und links Fiedern, die zur Spitze
    /// kürzer werden; zwischen den Fiedern ist es durchsichtig. Bildpunkte x 11 bis 21, Zeilen 16 (am Stiel) bis 30 (an der Spitze).
    /// </summary>
    private static Texel PfFrond(int x, int y)
    {
        if (y < 16 || y > 30 || x < 11 || x > 21) return Clear;
        int row = y - 16;                 // 0 am Stiel, 14 an der Spitze
        double n = PfNoise(8500, x, y);
        if ((x == 15 || x == 16) && row <= 13 || x == 16 && row == 14) return Rgb(98 + n * 20, 130 + n * 20, 62);   // Spindel, zwei Punkte breit
        int d = x < 15 ? 15 - x : x - 16;  // Abstand von der Spindel
        if (d < 1) return Clear;
        // Fiedern in Gruppen von zwei Zeilen mit einer Lücke (rechts um eine versetzt); ihre Länge nimmt zur Spitze ab, sie steigen nach außen schräg zur Spitze an
        int r = row - (d - 1) / 2 - (x < 15 ? 0 : 1);
        if (r < 2 || r > 13 || r % 3 == 0) return Clear;
        double length = 5.6 - r * 0.33;
        if (d > length) return Clear;
        double edge = d > length - 1.2 ? 0.80 : 1;
        double light = (x < 16 ? 1.0 : 0.94) * (1 + n * 0.14) * edge;
        return Rgb(64 * light, (140 + (r > 9 ? 12 : 0)) * light, 50 * light);
    }

    /// <summary>
    /// Großes Herzblatt (Quader x 4 bis 12, z 4 bis 12, flach, die Fläche nach oben; Bildpunkte 8 bis 24 in beiden Richtungen): die Spitze zeigt nach +Z
    /// (unten im Bild), die Kerbe nach −Z; glänzendes Dunkelgrün mit hellerer Mittelrippe und Seitenadern.
    /// </summary>
    private static Texel PfBigLeaf(int x, int y)
    {
        double u = (x - 15.5) / 6.4, v = (15.5 - y) / 6.4 - 0.12; // Herz mit der Spitze nach unten im Bild
        double heart = System.Math.Pow(u * u + v * v - 1, 3) - u * u * v * v * v;
        if (heart > 0) return Clear;
        double n = PfNoise(8520, x, y);
        int dx = x - 16;
        // Mittelrippe und schräge Seitenadern
        if (dx == 0 && y > 8) return Rgb(150, 196, 110);
        if (y > 11 && (System.Math.Abs(System.Math.Abs(dx) * 1.0 - (y - 12) * 0.62) < 0.55)) return Rgb(98, 160, 76);
        double edge = heart > -0.07 ? 0.78 : 1;
        return Rgb((36 + n * 14) * edge, (112 + n * 22) * edge, (52 + n * 10) * edge);
    }

    /// <summary>
    /// Blatt der Bromelie (flacher Quader x 5,9 bis 10,1, z 8 bis 15,6, die breiten Flächen oben und unten; Bildpunkte x 12 bis 19, Zeilen 16 bis 31): langes, spitzes Band,
    /// am Fuß breit und rötlich, zur Spitze schmal; am Rand kleine Dornen, in der Mitte ein heller Streifen.
    /// </summary>
    private static Texel PfBromLeaf(int x, int y)
    {
        if (y < 16 || y > 31) return Clear;
        double t = (y - 16) / 15.0; // 0 am Fuß, 1 an der Spitze
        double half = 4.0 * (1 - System.Math.Pow(t, 1.35)) + 0.4;
        double fx = x + 0.5 - 16.0;
        if (System.Math.Abs(fx) > half) return Clear;
        bool spine = System.Math.Abs(fx) > half - 0.9 && (y & 1) == 0 && t > 0.18 && t < 0.92;
        double n = PfNoise(8530, x, y);
        if (spine) return Rgb(124, 66, 56);
        if (x == 15 || x == 16 && t < 0.3) return Rgb(168, 206, 142);
        if (t < 0.2) return Rgb(168 + n * 18, 56 + n * 14, 72 + n * 14);          // rötlicher Fuß
        double edge = System.Math.Abs(fx) > half - 0.7 ? 0.82 : 1;
        return Rgb((58 + n * 16) * edge, (136 + n * 20) * edge, (92 + n * 14) * edge);
    }

    /// <summary>
    /// Drei Kürbisblätter nebeneinander auf einer Kachel (abgerundet mit Buchten, Adern), jedes für ein Plättchen an seiner Stelle: A x 2 bis 7,5 und z 3 bis 8,5,
    /// B x 8,5 bis 14 und z 4 bis 9,5, C x 5 bis 11 und z 9 bis 14,5. Welk: braun und eingerissen.
    /// </summary>
    private static Texel PfPumpkinLeaves(int x, int y, bool dry)
    {
        (double Cx, double Cy, double R)[] leaves = [(9.5, 11.5, 5.2), (22.5, 13.5, 5.2), (16, 23.5, 5.6)];
        int which = 0;
        double best = double.MaxValue;
        for (int i = 0; i < leaves.Length; i++)
        {
            double d = System.Math.Sqrt(System.Math.Pow(x + 0.5 - leaves[i].Cx, 2) + System.Math.Pow(y + 0.5 - leaves[i].Cy, 2));
            if (d < best) { best = d; which = i; }
        }
        var (cx, cy, r) = leaves[which];
        double dx = x + 0.5 - cx, dy = y + 0.5 - cy, dist = System.Math.Sqrt(dx * dx + dy * dy), ang = System.Math.Atan2(dy, dx);
        double lobe = 0.80 + 0.20 * System.Math.Abs(System.Math.Cos(ang * 2.5 + which));
        if (dry) lobe *= 0.78 + 0.22 * Hashing.Unit(8540 + which, (int)System.Math.Round(ang * 3), 0, 3);
        if (dist > r * lobe) return Clear;
        double n = PfNoise(8541 + (dry ? 7 : 0), x, y);
        bool vein = (System.Math.Abs(dx) < 0.6 && dy > 0) || System.Math.Abs(System.Math.Abs(dx) - dy * 0.7) < 0.55 && dy > 0.5;
        if (dry)
            return vein ? Rgb(120, 86, 46) : Rgb(170 + n * 30, 134 + n * 28, 70 + n * 14);
        if (vein) return Rgb(120, 176, 84);
        double edge = dist > r * lobe - 0.9 ? 0.8 : 1;
        return Rgb((56 + n * 20) * edge, (132 + n * 26) * edge, (52 + n * 12) * edge);
    }

    // ---------------- schlichte Pflanzenstoffe ----------------

    /// <summary>Halm: längs gestreift, an der Spitze heller.</summary>
    private static Texel PfGrass(int x, int y)
    {
        double n = PfNoise(8550, x, y) * 0.10;
        double tip = 1 - y / 31.0;                   // oben (y klein) heller
        double stripe = x % 4 == 0 ? 1.10 : x % 4 == 2 ? 0.88 : 1.0;
        return Rgb((98 + tip * 56) * (stripe + n), (150 + tip * 44) * (stripe + n), (46 + tip * 30) * (stripe + n));
    }

    /// <summary>Laub eines Strauchs: gefleckt, dunkle Lücken und helle Blattkanten; hell für Beerenstrauch und Ranken.</summary>
    private static Texel PfFoliage(int x, int y, bool light)
    {
        var tone = light ? (80, 152, 58) : (44, 104, 42);
        double a = Value(8560, x, y, 8), b = Value(8561, x, y, 4), h = Hashing.Unit(8562, x, y, 5);
        double k = 1 + a * 0.16 + b * 0.10 + (h - 0.5) * 0.08;
        if (a < -0.42) k *= 0.66;                     // dunkle Lücken zwischen den Blättern
        else if (b > 0.5 && h > 0.5) k *= 1.22;       // heller Blattrand
        return Rgb(tone.Item1 * k, tone.Item2 * k, tone.Item3 * k);
    }

    // ---------------- Blüten ----------------

    /// <summary>Blütenblatt: ein Farbton mit feinen, längs laufenden Adern, am Rand heller.</summary>
    private static Texel PfPetal(int x, int y, (int R, int G, int B) tone, (int R, int G, int B) vein, (int R, int G, int B) glint, int seed)
    {
        double n = PfNoise(seed, x, y);
        if (x % 5 == 2) return Rgb(vein.R + n * 12, vein.G + n * 12, vein.B + n * 12);
        if (Hashing.Unit(seed + 1, x, y, 7) > 0.93) return Rgb(glint.R, glint.G, glint.B);
        return Rgb(tone.R * (1 + n * 0.10), tone.G * (1 + n * 0.10), tone.B * (1 + n * 0.10));
    }

    /// <summary>Blütenmitte: körnig, dunkle Pünktchen.</summary>
    private static Texel PfCenter(int x, int y, (int R, int G, int B) tone, (int R, int G, int B) deep, (int R, int G, int B) glint, int seed)
    {
        double h = Hashing.Unit(seed, x / 2, y / 2, 3);
        if (h < 0.26) return Rgb(deep.R, deep.G, deep.B);
        if (h > 0.86) return Rgb(glint.R, glint.G, glint.B);
        double n = PfNoise(seed + 1, x, y);
        return Rgb(tone.R * (1 + n * 0.14), tone.G * (1 + n * 0.14), tone.B * (1 + n * 0.14));
    }

    // ---------------- Pilze ----------------

    /// <summary>Hut des Steinpilzes: sämiges Braun mit hellen Flecken, am Rand (unten in der Kachel) heller.</summary>
    private static Texel PfCapBrown(int x, int y)
    {
        double a = Value(8570, x, y, 8), b = Value(8571, x, y, 4);
        double k = 1 + a * 0.14 + b * 0.08;
        if (a > 0.35 && b > 0) k *= 1.16;
        if (Hashing.Unit(8572, x, y, 5) > 0.95) k *= 0.8;
        return Rgb(150 * k, 100 * k, 62 * k);
    }

    /// <summary>Hut des Fliegenpilzes; mit <paramref name="dots"/> von oben gesehen: leuchtendes Rot mit weißen Warzen, sonst die Seitenfläche (mit wenigen Warzen).</summary>
    private static Texel PfCapRed(int x, int y, bool dots)
    {
        double n = PfNoise(8580, x, y);
        (int X, int Y, int R)[] spots = dots
            ? [(7, 6, 2), (18, 5, 2), (25, 11, 2), (12, 13, 3), (21, 19, 3), (5, 21, 2), (14, 26, 2), (27, 26, 2), (9, 30, 1), (2, 12, 1), (30, 17, 1)]
            : [(4, 5, 2), (14, 8, 1), (23, 4, 2), (9, 15, 1), (27, 14, 1)];
        foreach (var (sx, sy, sr) in spots)
            if ((x - sx) * (x - sx) + (y - sy) * (y - sy) <= sr * sr + 1) return Rgb(246 + n * 8, 242 + n * 8, 228 + n * 8);
        return Rgb(206 * (1 + n * 0.10), 36 * (1 + n * 0.20), 34 * (1 + n * 0.20));
    }

    /// <summary>Stiel: gelblich-weiß mit feinen senkrechten Fasern.</summary>
    private static Texel PfStalk(int x, int y)
    {
        double n = PfNoise(8590, x, y);
        double fibre = x % 3 == 0 ? 0.90 : x % 3 == 1 ? 1.02 : 1.0;
        return Rgb(234 * (fibre + n * 0.06), 224 * (fibre + n * 0.06), 198 * (fibre + n * 0.07));
    }

    /// <summary>Lamellen unter dem Hut, von oben oder unten gesehen: Strahlen von der Mitte der Kachel, hell und dunkel.</summary>
    private static Texel PfGills(int x, int y)
    {
        double dx = x + 0.5 - 16, dy = y + 0.5 - 16;
        double ang = System.Math.Atan2(dy, dx);
        int ray = (int)System.Math.Floor((ang + System.Math.PI) / (2 * System.Math.PI) * 30);
        double k = ray % 2 == 0 ? 1.0 : 0.76;
        double n = PfNoise(8595, x, y);
        return Rgb(216 * (k + n * 0.06), 188 * (k + n * 0.06), 146 * (k + n * 0.08));
    }

    // ---------------- Früchte, Trockenes ----------------

    /// <summary>Beere: glänzend rot, ein heller Glanzpunkt und dunklere Stellen.</summary>
    private static Texel PfBerry(int x, int y)
    {
        double n = PfNoise(8600, x, y);
        if (x % 8 == 3 && y % 8 is 2 or 3) return Rgb(255, 160, 164);
        if (Hashing.Unit(8601, x, y, 4) > 0.84) return Rgb(140, 14, 36);
        return Rgb(204 * (1 + n * 0.12), 28 * (1 + n * 0.4), 48 * (1 + n * 0.3));
    }

    /// <summary>Dürrer Stängel: grau-braun mit hellen Streifen längs.</summary>
    private static Texel PfDryStem(int x, int y)
    {
        double n = PfNoise(8710, x, y);
        double k = x % 4 == 0 ? 1.18 : x % 4 == 2 ? 0.84 : 1.0;
        if (Hashing.Unit(8711, x, y / 3, 4) < 0.1) k *= 0.7;
        return Rgb(128 * (k + n * 0.08), 100 * (k + n * 0.08), 64 * (k + n * 0.08));
    }

    // ---------------- Säckchen, Eicheln, Stecklinge ----------------

    /// <summary>Sackleinen: grobes Gewebe, jeder zweite Faden heller, braungelb.</summary>
    private static Texel PfSack(int x, int y)
    {
        bool warp = ((x >> 1) + (y >> 1) & 1) == 0;
        bool high = warp ? (x & 1) == 0 : (y & 1) == 0;
        double k = 1 + (high ? 0.07 : -0.08) + PfNoise(8720, x, y) * 0.08;
        if (Value(8721, x, y, 8) > 0.45) k *= 0.88;
        return Rgb(184 * k, 150 * k, 100 * k);
    }

    /// <summary>Eichel: glatt hellbraun mit einem hellen Streifen, unten dunkler.</summary>
    private static Texel PfAcorn(int x, int y)
    {
        double n = PfNoise(8730, x, y);
        double k = 1.05 - y / 31.0 * 0.28 + n * 0.06;
        if (x % 8 is 2 or 3) k += 0.14;
        return Rgb(184 * k, 132 * k, 62 * k);
    }

    /// <summary>Eichelhütchen: dunkelbraune Schuppen als Rautenmuster.</summary>
    private static Texel PfAcornCap(int x, int y)
    {
        double n = PfNoise(8735, x, y);
        int d = (x + y) % 6, e = (x - y + 32) % 6;
        double k = d < 1 || e < 1 ? 0.66 : 1.0;
        return Rgb(112 * (k + n * 0.08), 80 * (k + n * 0.08), 46 * (k + n * 0.08));
    }

    /// <summary>Maniokstängel: holzbraun, in regelmäßigen Abständen ein dunkler Knoten mit kleiner Narbe.</summary>
    private static Texel PfCassava(int x, int y)
    {
        double n = PfNoise(8740, x, y);
        int row = y % 10;
        double k = 1 + (x % 5 == 1 ? 0.12 : x % 5 == 3 ? -0.10 : 0) + n * 0.08;
        if (row < 2) return Rgb(98 * (1 + n * 0.1), 68 * (1 + n * 0.1), 40);
        if (row == 2) return Rgb(176 * k, 138 * k, 88 * k);
        return Rgb(152 * k, 112 * k, 70 * k);
    }

    // ---------------- Brocken ----------------

    /// <summary>Roher Brocken (Kupfer orange mit grünem Anflug, Zinnstein fast schwarz mit hellen Blitzern, Eisenerz dunkelrot): grobe Flächen, helle Kanten, dunkle Risse.</summary>
    private static Texel PfLump(int x, int y, (int R, int G, int B) tone, (int R, int G, int B) deep, (int R, int G, int B) light, int seed, (int R, int G, int B)? patina)
    {
        double a = Value(seed, x, y, 8), b = Value(seed + 1, x, y, 4), h = Hashing.Unit(seed + 2, x, y, 5);
        if (patina is { } p && b > 0.38 && h > 0.35) return Rgb(p.R * (1 + a * 0.1), p.G * (1 + a * 0.1), p.B * (1 + a * 0.1));
        if (a < -0.34) return Rgb(deep.R, deep.G, deep.B);
        if (a > 0.40 && b > -0.1) return Rgb(light.R * (1 + b * 0.08), light.G * (1 + b * 0.08), light.B * (1 + b * 0.08));
        double k = 1 + a * 0.14 + (h - 0.5) * 0.10;
        return Rgb(tone.R * k, tone.G * k, tone.B * k);
    }

    /// <summary>Feuerstein: glasig dunkelgrau mit hellen Bruchflächen und kreidigen Resten der Rinde.</summary>
    private static Texel PfFlint(int x, int y)
    {
        double a = Value(8830, x, y, 8), b = Value(8831, x, y, 4), h = Hashing.Unit(8832, x, y, 5);
        if (a > 0.46) return Rgb(226 * (1 + b * 0.04), 220 * (1 + b * 0.04), 202 * (1 + b * 0.04)); // Rinde
        if (b > 0.44 && h > 0.3) return Rgb(110, 120, 134);                                       // glänzende Kante
        double k = 1 + a * 0.20 + (h - 0.5) * 0.12;
        return Rgb(58 * k, 62 * k, 72 * k);
    }

    // ---------------- Samen ----------------

    /// <summary>Farben und Körnung der Sorten in der Reihenfolge Dinkel, Lein, Möhre, Zwiebel, Rübe, Roggen, Kohl, Pastinake, Soja, Erdnuss, Amaranth, Sonnenblume, Reis, Kürbis, Fenchel, Süßholz.</summary>
    private static readonly ((int R, int G, int B) Tone, (int R, int G, int B) Deep, (int R, int G, int B) Light, int Grain, int Style)[] PfSeedLooks =
    [
        ((224, 176, 58), (172, 120, 30), (246, 212, 106), 2, 1),   // Dinkel: goldgelb, länglich
        ((126, 76, 42), (80, 46, 26), (186, 124, 72), 2, 0),       // Lein: glänzend braun
        ((196, 138, 76), (136, 90, 46), (230, 182, 120), 2, 1),    // Möhre: orangebraun
        ((36, 34, 38), (12, 12, 14), (104, 104, 112), 2, 0),       // Zwiebel: schwarz
        ((132, 48, 44), (76, 26, 26), (190, 84, 74), 2, 0),        // Rübe: dunkles Rotbraun
        ((170, 152, 96), (116, 102, 60), (208, 194, 136), 2, 1),   // Roggen: Khaki, länglich
        ((76, 36, 56), (40, 18, 32), (134, 74, 104), 2, 0),        // Kohl: Purpurschwarz
        ((190, 176, 142), (140, 126, 96), (224, 214, 184), 2, 2),  // Pastinake: graubeige, flach
        ((218, 202, 108), (166, 150, 64), (242, 232, 160), 3, 0),  // Soja: blassgelb, rund
        ((182, 94, 76), (124, 58, 46), (218, 138, 118), 3, 0),     // Erdnuss: rötliche Haut
        ((240, 226, 190), (190, 172, 130), (254, 248, 224), 2, 0), // Amaranth: elfenbein, winzig
        ((50, 50, 54), (22, 22, 26), (156, 156, 162), 3, 3),       // Sonnenblume: schwarz gestreift
        ((226, 206, 132), (176, 150, 82), (250, 238, 176), 2, 1),  // Reis: strohgelb, länglich
        ((190, 204, 138), (138, 156, 90), (228, 240, 186), 3, 2),  // Kürbis: grünlichweiß, flach
        ((120, 140, 72), (80, 98, 40), (166, 186, 108), 2, 1),     // Fenchel: Olivgrün, länglich
        ((92, 84, 54), (54, 50, 30), (146, 134, 86), 2, 1),        // Süßholz: dunkles Olivbraun
    ];

    /// <summary>
    /// Ein Haufen Körner der Sorte <paramref name="kind"/>: Körner von zwei oder drei Bildpunkten Kantenlänge, die Reihen leicht versetzt, jedes mit heller Kante oben
    /// links und dunklem Rand unten rechts, dazwischen dunkle Fugen. Style 1 längliche Körner (Dinkel, Roggen, Reis), 2 flache (Pastinake, Kürbis), 3 gestreifte (Sonnenblume).
    /// </summary>
    private static Texel PfSeeds(int kind, int x, int y)
    {
        var (tone, deep, light, g, style) = PfSeedLooks[kind];
        int row = y / g;
        int shift = (row & 1) * (g == 3 ? 1 : 1);
        int px = x + shift;
        int col = px / g;
        double h = Hashing.Unit(8900 + kind * 13, col, row, 3);
        int ix = px % g, iy = y % g;
        if (style == 1 && (row + col) % 3 == 0 && ix == g - 1) return Rgb(deep.R * 0.7, deep.G * 0.7, deep.B * 0.7);           // längliches Korn: Lücke seitlich
        if (ix == g - 1 && iy == g - 1) return Rgb(deep.R * 0.55, deep.G * 0.55, deep.B * 0.55);                               // Fuge
        double k = 0.86 + h * 0.30;
        if (ix == 0 && iy == 0) return Rgb(light.R, light.G, light.B);                                                          // Glanz
        if (ix == g - 1 || iy == g - 1) return Rgb(deep.R * (0.9 + h * 0.2), deep.G * (0.9 + h * 0.2), deep.B * (0.9 + h * 0.2)); // Schattenkante
        if (style == 3 && ix == 1) return Rgb(light.R * 0.85, light.G * 0.85, light.B * 0.85);                                  // Streifen
        if (style == 2 && h > 0.6) return Rgb(light.R * 0.95, light.G * 0.95, light.B * 0.95);
        return Rgb(tone.R * k, tone.G * k, tone.B * k);
    }
}
