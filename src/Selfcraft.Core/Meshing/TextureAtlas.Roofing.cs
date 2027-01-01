using Selfcraft.Core.Gen;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Bauen und Einrichten: Oberflächen der Gruppe „Deckstoffe“ (Kacheln 0–63 der Gruppe, keine Symbole). In allen Kacheln der Deckungen
/// läuft die Schräge von oben nach unten: Halme, Fasern und Wasserspuren gehen senkrecht.
/// </summary>
public static partial class TextureAtlas
{
    private static Texel? RoofingTexel(int k, int x, int y) => k switch
    {
        0 => Thatch(x, y, (180, 152, 98), 0.6),
        1 => ShingleBand(x, y),
        2 => RoofTile(x, y, 0),
        3 => SlateBand(x, y),
        4 => Patina(x, y),
        5 => Zinc(x, y),
        6 => Sawn(9011, y, x, (122, 90, 58), 32),
        7 => GateEnd(x, y) is var e ? Rgb(e.R * 0.9, e.G * 0.9, e.B * 0.9) : null, // Hirnholz wie am Tor, verwittert
        8 => GateTimber(9012, x, y, (146, 112, 74), 32),
        9 => Jointed(GateTimber(9013, y, x, (138, 104, 68), 8), x, 8, 0.5),
        10 => ThatchEnds(x, y),
        11 => ThatchFringe(x, y),
        12 => Thatch(x, y, (142, 114, 66), 0.3),
        13 => Pole(x, y),
        14 => ReedMat(x, y),
        15 => GateTimber(9015, y, x, (92, 70, 50), 8),
        16 => MfMul((118, 76, 57), 1 + Fbm(9016, x + 0.5, y + 0.5, 8) * 0.18 + (Hashing.Unit(9017, x, y, 1) - 0.5) * 0.14),
        17 => TilesFromBelow(x, y),
        18 => MfMul((76, 79, 86), 1 + Fbm(9018, x + 0.5, y + 0.5, 8) * 0.2 + (Hashing.Unit(9019, x, y, 1) - 0.5) * 0.16),
        19 => Lead(x, y),
        20 => CopperTrim(x, y),
        21 => SlateWall(x, y),
        22 => Corrugated(x, y, 1),
        23 => Metallic(9023, x, y, (92, 98, 106), 7),
        24 => Corrugated(x, y, 0.72),
        25 => Jointed(Sawn(9025, x, y, (150, 118, 80), 8), y, 8, 0.55),
        26 => Jointed(GateTimber(9026, y, x, (104, 72, 48), 8), x, 8, 0.5),
        27 => MfMul((158, 101, 77), 1 + Fbm(9027, x + 0.5, y + 0.5, 8) * 0.14 + (Hashing.Unit(9028, x, y, 1) - 0.5) * 0.12),
        28 => SlatePlate(x, y, 91, false, 0, false),
        29 or 30 => RoofTile(x, y, k - 28), // Abwandlungen von 2
        _ => null,
    };

    /// <summary>Gesägtes Holz ohne Äste: An Sparren und Schalung stünde sonst derselbe Ast in jedem Block.</summary>
    private static Texel Sawn(int seed, int along, int across, (int R, int G, int B) c, int board)
    {
        double x = along + 0.5, y = across + 0.5;
        int plank = across / board, fibre = Wrap((int)System.Math.Floor((y + Value(seed + 1, x, y, 16) * 1.2) * 1.5), 48);
        double tone = (Hashing.Unit(seed, plank, 0, 3) - 0.5) * 22 + (Hashing.Unit(seed, fibre, plank, 4) - 0.5) * 22 + Value(seed + 2, x, y, 8) * 7 + (Hashing.Unit(seed, along, across, 5) - 0.5) * 7;
        if (Hashing.Unit(seed, along / 6, fibre, 6) < 0.05) tone -= 14;
        return Rgb(c.R + tone, c.G + tone * 0.86, c.B + tone * 0.68);
    }

    /// <summary>Dunkle Fuge am Anfang jedes Bretts, daneben eine helle Kante.</summary>
    private static Texel Jointed(Texel c, int across, int board, double depth) =>
        across % board == 0 ? Rgb(c.R * depth, c.G * depth, c.B * depth) : across % board == 1 ? Rgb(c.R * 1.08, c.G * 1.08, c.B * 1.08) : c;

    /// <summary>Stroh: dicht an dicht liegende Halme, jeder mit eigenem Ton, dazwischen dunkle Lücken; altes Stroh ist oben grau (<paramref name="grey"/>).</summary>
    private static Texel Thatch(int x, int y, (int R, int G, int B) c, double grey)
    {
        double px = x + 0.5, py = y + 0.5;
        int halm = Wrap((int)System.Math.Floor(px + Value(9001, px, py, 16) * 2.2 + Value(9002, px, py, 8) * 0.8), 32);
        int piece = Wrap(y + (int)(Hashing.Unit(9003, halm, 0, 1) * 32), 32) / 11; // die Halme sind verschieden lang
        double tone = (Hashing.Unit(9004, halm, piece, 1) - 0.5) * 58 + Value(9005, px, py, 8) * 12 + (Hashing.Unit(9006, x, y, 1) - 0.5) * 12;
        if (Hashing.Unit(9007, halm, piece, 2) < 0.16) tone -= 46;
        double old = System.Math.Clamp(0.35 + Fbm(9008, px, py, 16) * 1.1, 0, 1) * grey;
        double r = c.R + tone, g = c.G + tone * 0.94, b = c.B + tone * 0.72, mean = (r + g + b) / 3;
        return Rgb(r + (mean * 0.94 - r) * old, g + (mean * 0.93 - g) * old, b + (mean * 0.88 - b) * old);
    }

    /// <summary>Abgeschnittene Halme von vorn: helle Röhrchen, dunkle Löcher.</summary>
    private static Texel ThatchEnds(int x, int y)
    {
        double u = Hashing.Unit(9031, x, y, 1), v = (Hashing.Unit(9032, x, y, 1) - 0.5) * 30 + Value(9033, x + 0.5, y + 0.5, 8) * 12;
        if (u < 0.22) return Rgb(112 + v * 0.5, 88 + v * 0.45, 50 + v * 0.3);
        return u < 0.72 ? Rgb(172 + v, 142 + v * 0.9, 86 + v * 0.7) : Rgb(212 + v, 182 + v * 0.95, 116 + v * 0.8);
    }

    /// <summary>Fransen: Halme verschiedener Länge, dazwischen ist die Kachel durchsichtig. Oben (Zeile 0) dicht, nach unten immer lichter.</summary>
    private static Texel ThatchFringe(int x, int y)
    {
        int length = 2 + (int)(Hashing.Unit(9041, x, 0, 1) * Hashing.Unit(9041, x / 3, 0, 2) * 7 + Hashing.Unit(9041, x / 5, 1, 3) * 2.4);
        if (y > length) return (150, 122, 70, 0);
        double tone = (Hashing.Unit(9042, x, 0, 1) - 0.5) * 64 - y * 3 + (Hashing.Unit(9043, x, y, 1) - 0.5) * 14;
        return Rgb(186 + tone, 154 + tone * 0.94, 92 + tone * 0.72);
    }

    /// <summary>Dünne, krumme Rundhölzer mit Rindenresten (Sparren unter dem Stroh).</summary>
    private static Texel Pole(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5, bark = Fbm(9051, px, py * 0.5, 8);
        double tone = Value(9052, px, py, 4) * 10 + (Hashing.Unit(9053, x, y / 5, 1) - 0.5) * 18 + (Hashing.Unit(9054, x, y, 1) - 0.5) * 8;
        return bark > 0.12 ? Rgb(96 + tone, 74 + tone * 0.9, 52 + tone * 0.8) : Rgb(150 + tone, 118 + tone * 0.9, 78 + tone * 0.8);
    }

    /// <summary>Matte aus Schilfrohr: senkrechte Rohre, mit zwei Schnüren je Kachel gebunden.</summary>
    private static Texel ReedMat(int x, int y)
    {
        int reed = x / 2;
        double tone = (Hashing.Unit(9061, reed, 0, 1) - 0.5) * 46 + (x % 2 == 0 ? 9 : -13) + (Hashing.Unit(9062, x, y / 6, 1) - 0.5) * 14 + Value(9063, x + 0.5, y + 0.5, 16) * 10;
        if (Hashing.Unit(9064, reed, y / 16, 1) < 0.4 && y % 16 == (int)(Hashing.Unit(9065, reed, y / 16, 1) * 16)) tone -= 34; // Knoten im Rohr
        int cord = y % 16;
        if (cord is 5 or 6) return (reed + cord) % 2 == 0 ? Rgb(120 + tone * 0.3, 90 + tone * 0.3, 54 + tone * 0.2) : Rgb(84 + tone * 0.3, 62 + tone * 0.3, 38 + tone * 0.2);
        if (cord == 7) tone -= 26;
        return Rgb(186 + tone, 160 + tone * 0.95, 100 + tone * 0.75);
    }

    // Schindeln und Schiefer liegen in zwei Bändern zu 16 Zeilen. In jedem Band endet jede Platte ein wenig anders, darunter ist die
    // Kachel durchsichtig: So wird die Unterkante einer Reihe unregelmäßig, ohne dass jede Platte eigene Flächen braucht.
    private static readonly int[][] ShingleJoints = [[0, 7, 12, 21, 27], [3, 10, 18, 23, 30]];

    /// <summary>Zeile im Band, in der eine Platte frühestens endet, und wie viele Zeilen es bis zu ihr hinunter höchstens sind.</summary>
    internal const int CourseRows = 16, CourseEdge = 13;

    /// <summary>Gespaltene Holzschindeln, verwittert: jede mit eigenem Ton und eigener Länge, Fasern der Länge nach.</summary>
    private static Texel ShingleBand(int x, int y)
    {
        int band = y / CourseRows, row = y % CourseRows;
        var joints = ShingleJoints[band];
        int n = joints.Length - 1;
        while (n > 0 && x < joints[n]) n--;
        if (x < joints[0]) n = joints.Length - 1;
        bool joint = joints.Contains(x);
        double end = CourseEdge + Hashing.Unit(9071, band, n, 1) * 2.6 - 0.4 + (Hashing.Unit(9072, x, band, 1) < 0.2 ? -0.8 : 0);
        if (row >= CourseEdge && (row > end || joint)) return (96, 78, 60, 0); // weiter oben sähe man unter die Reihe
        if (joint) return Rgb(52, 41, 31);
        double fibre = (Hashing.Unit(9073, x, band * 2 + row / 9, 1) - 0.5) * 26 + (Hashing.Unit(9074, x, y, 1) - 0.5) * 9;
        double tone = (Hashing.Unit(9075, band, n, 2) - 0.5) * 40 + fibre + Value(9076, x + 0.5, y + 0.5, 8) * 8;
        if (row < 5) tone -= (5 - row) * 7; // im Schatten der Reihe darüber
        if (row > end - 1.2) tone += 14; // helle, ausgefranste Kante
        double grey = 0.25 + Hashing.Unit(9077, band, n, 3) * 0.5;
        double r = 148 + tone, g = 114 + tone * 0.92, b = 78 + tone * 0.8, mean = (r + g + b) / 3;
        return Rgb(r + (mean - r) * grey, g + (mean - g) * grey, b + (mean * 1.02 - b) * grey);
    }

    /// <summary>Schieferplatten: dünn gespalten, blaugrau, unten mit gestutzten Ecken, Reihe für Reihe um eine halbe Platte versetzt.</summary>
    private static Texel SlateBand(int x, int y)
    {
        int band = y / CourseRows, row = y % CourseRows, at = Wrap(x + band * 4, 32), n = at / 8, col = at % 8;
        double end = CourseEdge + 1.2 + Hashing.Unit(9081, band, n, 1) * 0.9;
        int corner = System.Math.Min(col, 8 - col); // die Fuge (0) und die Ecken daneben
        if (row >= CourseEdge && row > end - (corner == 0 ? 3 : corner == 1 ? 1.6 : 0)) return (60, 66, 78, 0);
        return SlatePlate(x, y, band * 8 + n, corner == 0, row < 4 ? 4 - row : 0, row > end - 1.6);
    }

    private static Texel SlatePlate(int x, int y, int plate, bool joint, int shadow, bool edge)
    {
        if (joint) return Rgb(58, 60, 66);
        double px = x + 0.5, py = y + 0.5;
        double tone = (Hashing.Unit(9082, plate, 0, 1) - 0.5) * 32 + Fbm(9083, px, py, 8) * 12 + Grain(9084, x, y) * 0.75 - shadow * 7;
        if (Value(9085, px * 1.0, py, 4) > 0.55) tone += 9; // Spaltflächen, die das Licht fangen
        if (edge) tone += 11;
        double warm = (Hashing.Unit(9086, plate, 0, 2) - 0.5) * 7;
        return Rgb(94 + tone + warm, 99 + tone, 109 + tone - warm * 0.6);
    }

    /// <summary>Wand aus Schieferplatten (Giebel), dieselben Platten in vier Reihen.</summary>
    private static Texel SlateWall(int x, int y)
    {
        int row = y % 8, course = y / 8, at = Wrap(x + course % 2 * 4, 32), col = at % 8;
        bool joint = col == 0 && row > 0 || row == 7 && col is 1 or 7 && row == 7;
        return SlatePlate(x, y, 40 + course * 4 + at / 8, joint, row < 2 ? 3 - row : 0, row == 7 && !joint);
    }

    /// <summary>
    /// Gebrannte Dachziegel: vier nebeneinander in zwei Reihen (Zeile 15 der Reihe ist die Unterkante), jeder mit eigenem Ton, einzelne zu
    /// scharf gebrannt. Moos sitzt nur an wenigen, wo das Wasser abtropft. <paramref name="variant"/>: Das Dach wechselt von Block zu Block ab.
    /// <paramref name="color"/> ist der Ton der Ziegel (ohne Angabe Rot, wie das Ziegeldach).
    /// </summary>
    private static Texel RoofTile(int x, int y, int variant, (int R, int G, int B)? color = null)
    {
        var c = color ?? (166, 105, 79);
        double k = System.Math.Clamp((c.R + c.G + c.B) / 350.0, 0.55, 1.1); // dunkle Ziegel streuen weniger, sonst wirkten sie fleckig
        double px = x + 0.5, py = y + 0.5;
        int col = x % 8, row = y % CourseRows, n = variant * 8 + y / CourseRows * 4 + x / 8;
        double tone = (Hashing.Unit(9091, n, 0, 1) - 0.5) * 44 + Fbm(9092 + variant, px, py, 16) * 12 + Grain(9093 + variant, x, y) * 1.1;
        if (Hashing.Unit(9095, n, 0, 2) < 0.18) tone -= 16;
        if (row < 3) tone -= (3 - row) * 9; // im Schatten der Reihe darüber
        if (row == 15) tone += 10;
        if (col is 0 or 7) tone -= 24; // Rinne zwischen den Wölbungen
        double moss = Hashing.Unit(9096, n, 0, 3) < 0.17 ? 2.2 + Hashing.Unit(9097, n, 0, 4) * 2 + (Hashing.Unit(9098, x, n, 5) - 0.5) * 3 - (15 - row) : 0;
        if (moss > 0 && Hashing.Unit(9099, x, y, 6) < 0.45 + moss * 0.25)
        {
            double part = color is null ? 1 : 0.45; // auf farbigen Ziegeln scheint ihr Ton durch, sonst stünden helle Kleckse auf den dunklen
            return Rgb(c.R + (112 + tone * 0.4 - c.R) * part, c.G + (110 + tone * 0.4 - c.G) * part, c.B + (82 + tone * 0.35 - c.B) * part);
        }
        double brown = Hashing.Unit(9100, n, 0, 5); // manche rostig, manche fast braun
        if (color is null) return Rgb(c.R + (tone - brown * 40) * k, c.G + (tone * 0.72 - brown * 18) * k, c.B + (tone * 0.6 - brown * 9) * k);
        // Die Farben streuen nur heller und dunkler: Mit dem Rostton der roten wurden graue Ziegel blau und helle grün
        double shift = (tone * 0.8 - brown * 20) * k;
        return Rgb(c.R + shift, c.G + shift * 0.9, c.B + shift * 0.8);
    }

    /// <summary>Unterseite des Ziegeldachs: Ziegelrücken im Schatten.</summary>
    private static Texel TilesFromBelow(int x, int y, (int R, int G, int B)? color = null)
    {
        double wave = System.Math.Cos((x + 0.5) / 8 * 2 * System.Math.PI) * 0.16, tone = 1 + Fbm(9088, x + 0.5, y + 0.5, 8) * 0.14 + wave + (Hashing.Unit(9089, x, y, 1) - 0.5) * 0.1;
        if (y % 11 == 0) tone *= 0.62;
        var c = color is { } t ? ((int)(t.R * 0.82), (int)(t.G * 0.87), (int)(t.B * 0.89)) : (136, 91, 70);
        return MfMul(c, tone);
    }

    /// <summary>Grün angelaufenes Kupfer mit Wasserspuren; neben den Falzen (Spalte 8 und 24) und in Flecken ist es noch braun. Oben der umgelegte Querfalz.</summary>
    private static Texel Patina(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        double run = (Hashing.Unit(9101, x, 0, 1) - 0.5) * 14 + (Hashing.Unit(9102, x, y / 8, 1) - 0.5) * 8, cloud = Fbm(9103, px, py, 16);
        double tone = run + cloud * 16 + (Hashing.Unit(9104, x, y, 1) - 0.5) * 6;
        if (y == 0) tone += 22;
        if (y == 1) tone -= 42;
        double seam = System.Math.Max(0, 3.2 - System.Math.Abs(px % 16 - 8)) * (0.16 + Value(9107, x < 16 ? 3.5 : 19.5, py, 8) * 0.24 + Hashing.Unit(9108, x, y / 3, 1) * 0.12);
        double brown = System.Math.Clamp(System.Math.Max((Fbm(9105, px, py * 0.5, 16) - 0.14) * 2.4, seam), 0, 0.8);
        double r = 104 + tone, g = 140 + tone, b = 124 + tone;
        return Rgb(r + (118 + tone * 0.7 - r) * brown, g + (86 + tone * 0.6 - g) * brown, b + (62 + tone * 0.5 - b) * brown);
    }

    /// <summary>Kanten, Falze und First: überwiegend noch braunes Kupfer, nur fleckenweise grün.</summary>
    private static Texel CopperTrim(int x, int y)
    {
        var c = Patina(x, Wrap(y, 30) + 2);
        double v = System.Math.Clamp(0.74 + Fbm(9106, x + 0.5, y + 0.5, 8) * 0.9, 0.2, 1);
        return Rgb(c.R + (120 - c.R) * v, c.G + (82 - c.G) * v, c.B + (58 - c.B) * v);
    }

    /// <summary>Verzinktes Stahlblech: Eisblumen aus Zink, senkrechte Laufspuren, an der Stoßkante etwas Rost.</summary>
    private static Texel Zinc(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        var (d1, d2, id, _, _) = Cells(9111, px, py, 4);
        double tone = (Hashing.Unit(9112, id, 0, 1) - 0.5) * 13 + (d2 - d1 < 0.5 ? -4 : 0) + (Hashing.Unit(9113, x, 0, 1) - 0.5) * 9 + Fbm(9114, px, py, 16) * 9;
        if (y == 0) tone += 14;
        if (y == 1) tone -= 46;
        double rust = y is > 0 and < 5 && Hashing.Unit(9115, x, 0, 2) < 0.14 - y * 0.02 ? 0.45 : 0;
        double r = 160 + tone, g = 168 + tone, b = 174 + tone;
        return Rgb(r + (134 + tone - r) * rust, g + (86 + tone - g) * rust, b + (54 + tone - b) * rust);
    }

    /// <summary>Wellblech an der Wand und von unten: Wellen als Licht und Schatten.</summary>
    private static Texel Corrugated(int x, int y, double light)
    {
        var c = Zinc(x, Wrap(y, 24) + 8);
        double k = light * (1 + System.Math.Sin((x + 0.5) / 8 * 2 * System.Math.PI) * 0.2);
        return Rgb(c.R * k, c.G * k, c.B * k);
    }

    /// <summary>Bleiblech auf First und Grat des Schieferdachs.</summary>
    private static Texel Lead(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5, v = Fbm(9121, px, py, 16) * 14 + Value(9122, px, py, 4) * 5 + (Hashing.Unit(9123, x, y, 1) - 0.5) * 6;
        if (x % 16 == 0) v -= 30;
        if (x % 16 == 1) v += 12;
        return Rgb(122 + v, 125 + v, 130 + v);
    }
}
