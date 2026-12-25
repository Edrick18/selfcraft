using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Bauen und Einrichten: Oberflächen der Gruppe „Schmuck“ (Kacheln 0–63 der Gruppe, keine Symbole). Ein Texel ist ein halber Pixel.</summary>
public static partial class TextureAtlas
{
    private static Texel? DecorTexel(int k, int x, int y) => k switch
    {
        < Decor.TileRugEdge => RugField((Dye)k, x, y),
        < Decor.TileFringe => RugEdge(k - Decor.TileRugEdge, x, y),
        Decor.TileFringe => FringeTexel(x, y),
        Decor.TileReed => ReedTexel(x, y),
        Decor.TileStraw => StrawTexel(x, y),
        Decor.TileFur => FurTexel(x, y),
        Decor.TileFurEdge => FurEdgeTexel(x, y),
        Decor.TileFrame => FrameTexel(x, y),
        Decor.TilePot => PotTexel(x, y),
        Decor.TileBowl => BowlTexel(x, y),
        Decor.TilePotPlain => Earthen(822, x, y, PotClay),
        Decor.TileBowlPlain => Earthen(825, x, y, BowlClay),
        Decor.TileTub => TubTexel(x, y),
        Decor.TileSoil => PotSoilTexel(x, y),
        Decor.TileAntler => AntlerTexel(x, y),
        Decor.TileTrim => TrimTexel(x, y),
        >= Decor.TileHanging and < Decor.TileHanging + Dyes.Count => HangingTexel((Dye)(k - Decor.TileHanging), x, y),
        >= Decor.TilePictures when (k - Decor.TilePictures) * TileSize + x < Paintings.Length => PaintTexel(Paintings.At((k - Decor.TilePictures) * TileSize + x, y)),
        _ => null,
    };

    // ---------------- Gewebe ----------------

    /// <summary>Naturfarbenes Garn, das in jedem gefärbten Gewebe die Muster zeichnet.</summary>
    private static readonly (double R, double G, double B) Undyed = (206, 194, 166);

    /// <summary>Die Garne eines Gewebes: Grund in der Farbe, derselbe Ton dunkel, helles Garn und eine zweite Farbe, die dazu passt.</summary>
    private static ((double R, double G, double B) Ground, (double R, double G, double B) Deep, (double R, double G, double B) Light, (double R, double G, double B) Second) Yarns(Dye d)
    {
        var (r, g, b) = Dyes.Rgb(d);
        (double, double, double) ground = (r, g, b), deep = (r * 0.58, g * 0.56, b * 0.58), light = Undyed;
        (double, double, double) second = d switch
        {
            Dye.White => (142, 78, 66),
            Dye.Red => (188, 154, 92),
            Dye.Blue => (174, 138, 86),
            Dye.Yellow => (130, 72, 56),
            Dye.Green => (188, 162, 98),
            Dye.Orange => (78, 84, 102),
            Dye.Purple => (186, 152, 100),
            Dye.Brown => (178, 126, 78),
            Dye.Black => (146, 74, 60),
            _ => (84, 98, 124),
        };
        if (d == Dye.White) (deep, light) = ((134, 119, 96), (84, 90, 106)); // auf hellem Grund zeichnet dunkles Garn
        return (ground, deep, light, second);
    }

    /// <summary>
    /// Ein Knoten im Gewebe: Schussreihen als feine Rippen, jeder Faden etwas anders gefärbt, alle paar Reihen eine neue Färbung des Garns (Abrasch),
    /// stellenweise leicht abgetreten.
    /// </summary>
    private static Texel Knot((double R, double G, double B) yarn, int seed, int x, int y)
    {
        double k = 1 + ((x + y) % 2 == 0 ? 0.045 : -0.045) + (y % 2 == 0 ? 0.04 : -0.04) + (Hashing.Unit(seed, x, y, 5) - 0.5) * 0.17;
        k += (Hashing.Unit(seed, x / 2, y, 6) - 0.5) * 0.08 + (Hashing.Unit(seed, 0, y / 3, 7) - 0.5) * 0.1;
        double trodden = Fbm(seed + 9, x + 0.5, y + 0.5, 16);
        return Faded(yarn, k + trodden * 0.12, trodden * 0.5);
    }

    /// <summary>Feld eines Teppichs: drei Muster, die ohne Naht von Block zu Block laufen; jede Farbe hat ihres.</summary>
    private static Texel RugField(Dye d, int x, int y)
    {
        var (ground, deep, light, second) = Yarns(d);
        var yarn = ground;
        switch ((int)d % 3)
        {
            case 0: // Rautennetz, in jeder Raute eine Blüte
            {
                int dx = System.Math.Abs(2 * (x % 16) - 15), dy = System.Math.Abs(2 * (y % 16) - 15); // doppelte Abstände zur Mitte, ungerade
                int r = (dx + dy) / 2;
                if (r is 7 or 8) yarn = deep;
                else if (r <= 1) yarn = light;
                else if (r <= 4 && (dx <= 1 || dy <= 1)) yarn = second;
                else if (r >= 14) yarn = second;
                else if (r is >= 11 and <= 12 && dx != dy) yarn = deep;
                break;
            }
            case 1: // gestufte Medaillons, dazwischen Kreuze
            {
                int dx = System.Math.Abs(2 * x - 31) / 2, dy = System.Math.Abs(2 * y - 31) / 2; // 0–15 ab der Mitte
                int step = dx / 2 + dy / 2;
                int ex = 15 - dx, ey = 15 - dy; // 0–15 ab der Ecke
                if (step == 0) yarn = second;
                else if (step is 1 or 2) yarn = light;
                else if (step == 3) yarn = deep;
                else if (step == 4) yarn = second;
                else if (step == 5) yarn = deep;
                else if (ex / 2 + ey / 2 == 0) yarn = light;
                else if (ex / 2 + ey / 2 <= 2 && (ex < 2 || ey < 2)) yarn = second;
                else if (ex / 2 + ey / 2 == 3) yarn = deep;
                break;
            }
            default: // Bänder: Zickzack zwischen zwei Linien, dazwischen kleine Rauten
            {
                int row = y % 16, zig = System.Math.Abs(x % 8 - 4); // 0–4
                if (row is 0 or 9) yarn = deep;
                else if (row is >= 2 and <= 7)
                {
                    int t = row - 2 - zig;
                    if (t is 0 or 1) yarn = light;
                    else if (t is -1) yarn = second;
                }
                else if (row is >= 11 and <= 14)
                {
                    int dx = System.Math.Abs(2 * (x % 8) - 7) / 2, dy = System.Math.Abs(2 * (row - 11) - 3) / 2;
                    if (dx + dy <= 1) yarn = second;
                }
                break;
            }
        }
        return Knot(yarn, 7100 + (int)d * 13, x, y);
    }

    /// <summary>
    /// Ränder zweier Farben in einer Kachel, jede mit einem Streifen Bordüre (8 Reihen: 0–7 und 8–15; nach außen und innen gleich, so passt er an
    /// alle vier Seiten), darunter die Ecken (je 8 mal 8 ab Reihe 16) und die Kanten in der dunklen Farbe (je 4 Reihen ab Reihe 24).
    /// </summary>
    private static Texel RugEdge(int pair, int x, int y)
    {
        var d = (Dye)(pair * 2 + (y < 16 ? y / 8 : y < 24 ? x / 8 % 2 : (y - 24) / 4));
        var (ground, deep, light, second) = Yarns(d);
        var yarn = deep;
        if (y < 16)
        {
            int row = y % 8, half = row < 4 ? row : 7 - row; // 0 außen – 3 Mitte
            int dx = System.Math.Abs(2 * (x % 8) - 7) / 2;    // 0–3 ab der Mitte einer Raute
            yarn = half switch
            {
                0 => deep,
                1 => light,
                2 => dx <= 1 ? second : deep,
                _ => dx == 0 ? light : dx <= 2 ? second : deep,
            };
        }
        else if (y < 24)
        {
            int cx = x % 8, cy = y % 8, a = System.Math.Min(cx, 7 - cx), b = System.Math.Min(cy, 7 - cy), ring = System.Math.Min(a, b);
            yarn = ring switch { 0 => deep, 1 => light, 2 => a == b ? ground : second, _ => light };
        }
        return Knot(yarn, 7300 + (int)d * 13, x, y);
    }

    /// <summary>Fransen aus ungefärbtem Garn (Reihen 0–2 und 29–31, die äußerste mit Lücken), dazwischen derselbe Stoff glatt gewebt.</summary>
    private static Texel FringeTexel(int x, int y)
    {
        int outward = System.Math.Min(y, 31 - y); // 0 an der Spitze
        if (outward < 3)
        {
            bool gap = outward < 2 && x % 2 == 1 || outward == 0 && Hashing.Unit(741, x, y, 3) < 0.3;
            if (gap) return (0, 0, 0, 0);
            double shade = (outward == 2 ? 0.76 : 0.94) + (Hashing.Unit(743, x, y, 1) - 0.5) * 0.18;
            return Rgb(Undyed.R * shade, Undyed.G * shade, Undyed.B * shade);
        }
        return Knot(Undyed, 742, x, y);
    }

    // ---------------- Bilder ----------------

    private static Texel PaintTexel((double R, double G, double B) c) => Rgb(c.R, c.G, c.B);

    /// <summary>Geöltes, dunkles Holz für den Rahmen, längs X gemasert.</summary>
    private static Texel FrameTexel(int x, int y)
    {
        double wave = Value(811, x, y, 16) * 3, grain = Hashing.Unit(812, 0, (int)System.Math.Floor(y + wave), 1) - 0.5, long1 = Value(813, x * 0.4, y * 3, 8);
        double light = grain * 26 + long1 * 12 + (Hashing.Unit(814, x / 4, y, 1) - 0.5) * 10;
        if (Hashing.Unit(815, x / 7, y, 1) < 0.07) light -= 20; // Poren
        return Rgb(124 + light, 80 + light * 0.8, 46 + light * 0.6);
    }

    // ---------------- Wandbehänge ----------------

    /// <summary>Behang: in der Mitte das Zeichen der Farbe, darunter zwischen zwei Linien ein Zickzackband; so passt das nächste Stück darunter und daneben.</summary>
    private static Texel HangingTexel(Dye d, int x, int y)
    {
        var (ground, deep, light, second) = Yarns(d);
        char stitch = '.';
        if (y is >= 5 and < 22 && x is >= 3 and < 29) stitch = Emblems.At(d, x - 3, y - 5);
        else if (y is 23 or 31) stitch = 'd';
        else if (y is >= 25 and <= 29)
        {
            int zig = y - 25 - System.Math.Abs((x + 4) % 8 - 4); // 0 auf der oberen Linie, 1 darunter
            stitch = zig is 0 or 1 ? 'l' : zig is -2 or -3 && (x + 4) % 8 is 0 or 1 or 7 && y < 27 ? 's' : '.';
        }
        return Knot(stitch switch { 'l' => light, 's' => second, 'd' => deep, _ => ground }, 7400 + (int)d * 13, x, y);
    }

    /// <summary>Geweih: unten dunkel und rau, mit Rillen der Länge nach, zu den Spitzen hin hell und glatt.</summary>
    private static Texel AntlerTexel(int x, int y)
    {
        double up = System.Math.Clamp((20 - y) / 18.0, 0, 1), rough = 1 - up * 0.7;
        up *= up; // nur die Spitzen sind blank, sonst geht es vor einer hellen Wand unter
        double light = ((Hashing.Unit(851, x, y / 5, 1) - 0.5) * 34 + (Hashing.Unit(852, x, y, 1) - 0.5) * 18) * rough + Fbm(853, x, y, 8) * 14;
        return Rgb(100 + 118 * up + light, 68 + 126 * up + light * 0.9, 42 + 116 * up + light * 0.75);
    }

    /// <summary>Kleinkram in vier Feldern: helles Garn, Beerenrot, Blattgrün, Bast.</summary>
    private static Texel TrimTexel(int x, int y)
    {
        double thread = (x % 2 == 0 ? 6 : -8) + (Hashing.Unit(861, x, y, 1) - 0.5) * 16, spot = (Hashing.Unit(862, x, y, 1) - 0.5) * 30;
        return (x < 16, y < 16) switch
        {
            (true, true) => Rgb(Undyed.R + thread, Undyed.G + thread, Undyed.B + thread),
            (false, true) => Rgb(138 + spot, 56 + spot * 0.5, 50 + spot * 0.5),
            (true, false) => Rgb(96 + spot * 0.8, 112 + spot, 72 + spot * 0.7),
            _ => Rgb(122 + thread, 97 + thread, 68 + thread * 0.8),
        };
    }

    // ---------------- Töpfe ----------------

    private static readonly (int R, int G, int B) PotClay = (178, 120, 82), BowlClay = (154, 90, 63);

    /// <summary>Topf: heller Ton, um den Bauch eine weiße Zickzacklinie, auf dem Rand Tupfen. Zeile 31 ist der Boden, die Mitte der acht Seiten liegt bei Spalte 16.</summary>
    private static Texel PotTexel(int x, int y)
    {
        int aside = x < 16 ? 15 - x : x - 16; // 0 in der Mitte einer Seite
        bool slip = y - 21 + aside is 3 or 4 && aside < 4 || y is 18 && aside < 1 || y is 28 && aside < 4;
        return slip ? Earthen(821, x, y, (196, 180, 150), smoke: 0.3) : Earthen(822, x, y, y is 19 or 20 ? (154, 102, 69) : PotClay);
    }

    /// <summary>Schale: dunkelroter Ton, dazwischen ein schwarzes Band mit hellen Rauten.</summary>
    private static Texel BowlTexel(int x, int y)
    {
        int aside = x < 16 ? 15 - x : x - 16, off = System.Math.Abs(2 * y - 51) / 2; // Abstand zur Mitte des Bandes
        if (y is >= 24 and <= 27)
        {
            bool light = aside + off is 1 or 2 && aside < 3 || aside is 4 && off == 0;
            return light ? Earthen(823, x, y, (190, 170, 136), smoke: 0.3) : Earthen(824, x, y, (64, 52, 48), smoke: 0);
        }
        return Earthen(825, x, y, y < 24 ? BowlClay : (136, 80, 56));
    }

    /// <summary>Verwittertes Holz für den Kübel, längs X gemasert: zwei Bretter, jedes 16 Reihen hoch.</summary>
    private static Texel TubTexel(int x, int y)
    {
        int board = y / 16, row = y % 16;
        double wave = Value(831 + board, x, y, 16) * 3, light = (Hashing.Unit(832, board, (int)System.Math.Floor(row + wave), 1) - 0.5) * 24 + Value(833, x * 0.4, y * 2, 8) * 12;
        light += (Hashing.Unit(834, x / 5, y, 1) - 0.5) * 9;
        if (Hashing.Unit(835, x / 9, y, 1) < 0.08) light -= 22; // Risse
        double kx = x - (board == 0 ? 9 : 23), ky = (row - 7) * 1.6, knot = kx * kx + ky * ky;
        if (knot < 7) light -= knot < 2.5 ? 42 : 20; // Astloch
        (double R, double G, double B) c = board == 0 ? (142, 108, 72) : (130, 98, 66);
        return Rgb(c.R + light, c.G + light * 0.9, c.B + light * 0.75);
    }

    /// <summary>Lockere, dunkle Erde mit Krümeln und hellen Steinchen.</summary>
    private static Texel PotSoilTexel(int x, int y)
    {
        double light = Fbm(841, x, y, 8) * 26 + (Hashing.Unit(842, x, y, 1) - 0.5) * 22;
        if (Hashing.Unit(843, x / 2, y / 2, 1) < 0.05) light += 42;
        return Rgb(70 + light, 48 + light * 0.85, 34 + light * 0.7);
    }

    // ---------------- Matten und Fell ----------------

    /// <summary>Schilfmatte: acht Halme nebeneinander, längs X, mit zwei Schnüren darüber und darunter gebunden.</summary>
    private static Texel ReedTexel(int x, int y)
    {
        int stalk = y / 4, across = y % 4;
        double tone = Hashing.Unit(751, stalk, 0, 1), node = Hashing.Unit(751, stalk, 0, 2) * 32;
        (double R, double G, double B) c = tone < 0.3 ? (142, 136, 102) : tone < 0.7 ? (164, 148, 110) : (178, 161, 120);
        double light = across switch { 0 => 6, 1 => 14, 2 => 0, _ => -34 };
        light += (Hashing.Unit(752, x / 3, stalk, 1) - 0.5) * 12 + (Hashing.Unit(753, x, y, 1) - 0.5) * 8;
        if (System.Math.Abs(x - node) < 1) light -= 26; // Knoten im Halm
        int cord = x % 16;
        if (cord is >= 6 and <= 9)
        {
            bool over = (stalk + x / 16) % 2 == 0;
            if (over && cord is 7 or 8 && over) return Rgb(108 + (across is 1 or 2 ? 16 : -14), 86 + (across is 1 or 2 ? 14 : -12), 62 + (across is 1 or 2 ? 11 : -10));
            light -= over ? 22 : 12; // neben der Schnur ist der Halm gedrückt
        }
        return Rgb(c.R + light, c.G + light, c.B + light * 0.8);
    }

    /// <summary>Strohmatte: Bänder aus je vier Halmen, abwechselnd über- und untereinander geflochten.</summary>
    private static Texel StrawTexel(int x, int y)
    {
        int cx = x / 8, cy = y / 8, ix = x % 8, iy = y % 8;
        bool along = (cx + cy) % 2 == 0; // dieses Feld zeigt das Band längs X
        int run = along ? ix : iy, across = along ? iy : ix, band = along ? cy : cx + 7;
        double tone = Hashing.Unit(761, band, across / 2, along ? 1 : 2);
        (double R, double G, double B) c = (170 + tone * 30, 148 + tone * 28, 101 + tone * 26);
        double light = across % 2 == 0 ? 7 : -13;
        light += run is 0 or 7 ? -36 : run is 1 or 6 ? -10 : 6; // taucht am Ende unter das nächste Band
        if (across is 0 or 7) light -= 16;
        light += (Hashing.Unit(762, x, y, 1) - 0.5) * 14;
        return Rgb(c.R + light, c.G + light, c.B + light * 0.75);
    }

    /// <summary>Fell: Haare längs Y (Reihen), dunkler Aalstrich in der Mitte, zu den Seiten heller.</summary>
    private static Texel FurTexel(int x, int y)
    {
        double side = System.Math.Abs(x - 15.5) / 15.5, wave = Value(771, x, y, 8) * 2.2;
        double strand = Hashing.Unit(772, x, (int)System.Math.Floor((y + Hashing.Unit(773, x, 0, 1) * 6) / 6) % 6, 1) - 0.5;
        double light = strand * 34 + Fbm(774, x + wave, y, 16) * 16 - System.Math.Exp(-side * side * 26) * 30;
        int tip = (y + (int)(Hashing.Unit(773, x, 0, 1) * 6)) % 6;
        if (tip == 5) light += 12;
        return Rgb(126 + side * 22 + light, 98 + side * 20 + light * 0.92, 70 + side * 16 + light * 0.8);
    }

    /// <summary>Rand des Fells: lange helle Haarspitzen mit Lücken (Reihe 0 ganz außen), ab Reihe 8 die Haut auf der Rückseite.</summary>
    private static Texel FurEdgeTexel(int x, int y)
    {
        if (y >= 8)
        {
            double skin = Fbm(782, x, y, 16) * 12 + (Hashing.Unit(783, x, y, 1) - 0.5) * 8;
            return Rgb(196 + skin, 168 + skin, 134 + skin);
        }
        int length = 2 + (int)(Hashing.Unit(781, x, 0, 1) * 6);
        if (y < 7 - length) return (0, 0, 0, 0);
        double light = (Hashing.Unit(784, x, 0, 1) - 0.5) * 36 + (7 - y) * 2;
        return Rgb(140 + light, 112 + light * 0.95, 82 + light * 0.85);
    }
}
