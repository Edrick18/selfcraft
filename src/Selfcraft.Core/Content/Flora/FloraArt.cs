using Selfcraft.Core.Gen;

namespace Selfcraft.Core.Content;

/// <summary>
/// Die Kacheln des Pakets Flora (32 × 32, von oben, Alpha 0 durchsichtig), alle selbst gezeichnet. Blätter und Wedel laufen von Zeile 0 (am Stiel) nach unten zur
/// Spitze, die Schalen von oben gesehen mit dem Schloss bei Zeile 0.
/// </summary>
public static class FloraArt
{
    public const int Clear = 0, TreeFernBark = 1, TreeFernEnd = 2, FrondInner = 3, FrondOuter = 4, TallFrond = 5, TallStem = 6, CrotonStem = 7, CrotonLeaf = 8;
    public const int RafflesiaPetal = 16, RafflesiaCup = 18, RafflesiaDisc = 20;
    public const int SaguaroSkin = 21, SaguaroCap = 22, SaguaroFlower = 23, SaguaroFruit = 24, SilverSkin = 25, SilverCap = 26, SilverFuzz = 27;
    public const int Bone = 28, BoneDark = 29, Horn = 30;
    public const int ShellFan = 31, ShellOval = 37, ShellStar = 43, ShellSpiral = 49, ShellBand = 55;
    public const int VineLeaves = 61, VineTip = 62, PapyrusStalk = 63, PapyrusUmbel = 64, PapyrusSheath = 65, Glacier = 66, PackedGlacier = 67;
    public const int TallFrondInner = 68;
    public const int Sink0 = 69; // Pflanzen der Einsturztrichter (SinkArt.cs)
    public const int Count = Sink0 + SinkArt.Count;

    private static readonly (byte, byte, byte, byte) None = default;

    public static (byte R, byte G, byte B, byte A) Texel(int index, int x, int y) => index switch
    {
        Clear => x == 0 && y == 0 ? ((byte)1, (byte)1, (byte)1, (byte)1) : None, // unsichtbar, aber nicht bildgleich mit anderen leeren Kacheln
        TreeFernBark => Bark(x, y),
        TreeFernEnd => BarkEnd(x, y),
        FrondInner => Frond(x, y, false, 11, (50, 104, 38), (92, 112, 46)),
        FrondOuter => Frond(x, y, true, 13, (62, 120, 42), (96, 122, 50)),
        TallFrond => Frond(x, y, true, 17, (82, 142, 46), (102, 136, 54)),
        TallFrondInner => Frond(x, y, false, 15, (82, 142, 46), (102, 136, 54)),
        TallStem => Fibres(x, y, 31, (112, 128, 58), 0.16),
        CrotonStem => Fibres(x, y, 37, (108, 82, 52), 0.22),
        >= CrotonLeaf and < CrotonLeaf + FloraIds.CrotonColours => Croton(x, y, index - CrotonLeaf),
        RafflesiaPetal => Petal(x, y, (158, 36, 28), (232, 168, 120), 61),
        RafflesiaPetal + 1 => Petal(x, y, (122, 70, 40), (206, 170, 112), 62),
        RafflesiaCup => Cup(x, y, (126, 24, 24), (196, 90, 56)),
        RafflesiaCup + 1 => Cup(x, y, (92, 50, 30), (172, 128, 78)),
        RafflesiaDisc => Disc(x, y),
        SaguaroSkin => Ribs(x, y, (66, 112, 62), (112, 156, 90), (228, 214, 160), 71),
        SaguaroCap => Cap(x, y, (74, 122, 66), (232, 220, 170), 72),
        SaguaroFlower => Blossom(x, y),
        SaguaroFruit => Fruit(x, y),
        SilverSkin => Ribs(x, y, (128, 150, 122), (168, 184, 156), (244, 244, 236), 73),
        SilverCap => Cap(x, y, (150, 168, 140), (250, 250, 244), 74),
        SilverFuzz => Fuzz(x, y),
        Bone => Ivory(x, y, (222, 214, 188), 81),
        BoneDark => Ivory(x, y, (112, 98, 76), 82),
        Horn => Fibres(x, y, 83, (176, 156, 122), 0.2),
        >= ShellFan and < ShellOval => Fan(x, y, index - ShellFan),
        >= ShellOval and < ShellStar => Oval(x, y, index - ShellOval),
        >= ShellStar and < ShellSpiral => Star(x, y, index - ShellStar),
        >= ShellSpiral and < ShellBand => Spiral(x, y, index - ShellSpiral),
        >= ShellBand and < VineLeaves => Band(x, y, index - ShellBand),
        VineLeaves => Vine(x, y, false),
        VineTip => Vine(x, y, true),
        PapyrusStalk => Fibres(x, y, 91, (96, 140, 64), 0.18),
        PapyrusUmbel => Umbel(x, y),
        PapyrusSheath => Fibres(x, y, 92, (142, 120, 72), 0.24),
        Glacier => Ice(x, y, false),
        PackedGlacier => Ice(x, y, true),
        >= Sink0 and < Count => SinkArt.Texel(index - Sink0, x, y),
        _ => None,
    };

    // ---------------- Hilfen ----------------

    private static double Noise(int seed, int x, int y) => Hashing.Unit(seed, x, 3, y);

    /// <summary>Weiches Rauschen mit der Zellengröße <paramref name="cell"/>, gekachelt über 32.</summary>
    private static double Soft(int seed, double x, double y, int cell)
    {
        int n = System.Math.Max(1, Meshing.TextureAtlas.DrawnWide / cell), h = System.Math.Max(1, Meshing.TextureAtlas.DrawnHigh / cell); // im großen Bild (WallPanels) schließt es erst dort
        double fx = x / cell, fy = y / cell;
        int x0 = (int)System.Math.Floor(fx), y0 = (int)System.Math.Floor(fy);
        double tx = fx - x0, ty = fy - y0;
        double V(int a, int b) => Noise(seed, ((a % n) + n) % n, ((b % h) + h) % h);
        tx = tx * tx * (3 - 2 * tx);
        ty = ty * ty * (3 - 2 * ty);
        return (V(x0, y0) * (1 - tx) + V(x0 + 1, y0) * tx) * (1 - ty) + (V(x0, y0 + 1) * (1 - tx) + V(x0 + 1, y0 + 1) * tx) * ty;
    }

    private static (byte, byte, byte, byte) Shade((int R, int G, int B) c, double f) =>
        ((byte)System.Math.Clamp(c.R * f, 0, 255), (byte)System.Math.Clamp(c.G * f, 0, 255), (byte)System.Math.Clamp(c.B * f, 0, 255), 255);

    private static (int R, int G, int B) Mix((int R, int G, int B) a, (int R, int G, int B) b, double t)
    {
        t = System.Math.Clamp(t, 0, 1);
        return ((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
    }

    /// <summary>Senkrechte Fasern: längs gezogenes Rauschen, dazu einzelne helle und dunkle Striche.</summary>
    private static (byte, byte, byte, byte) Fibres(int x, int y, int seed, (int, int, int) c, double depth)
    {
        double stripe = Noise(seed, x, 0) - 0.5, grain = Soft(seed + 1, x * 4, y, 8) - 0.5;
        return Shade(c, 1 + stripe * depth * 1.6 + grain * depth + (Noise(seed + 2, x, y) - 0.5) * depth * 0.6);
    }

    // ---------------- Baumfarn ----------------

    private static (byte, byte, byte, byte) Bark(int x, int y)
    {
        var (r, g, b, a) = Fibres(x, y, 21, (98, 68, 44), 0.28);
        // Blattnarben: versetzte Rauten, oben ein heller Rand, unten Schatten
        int row = y / 11, cx = (row % 2 == 0 ? 4 : 12), lx = ((x - cx + 8) % 16 + 16) % 16 - 8, ly = y % 11 - 5;
        double d = System.Math.Abs(lx) / 5.0 + System.Math.Abs(ly) / 5.0;
        if (d > 1.0) return (r, g, b, a);
        if (d > 0.72) return ly < 0 ? Shade((154, 122, 82), 1) : Shade((54, 36, 24), 1);
        return System.Math.Abs(lx) <= 1 && System.Math.Abs(ly) <= 1 ? Shade((70, 46, 28), 1) : Shade((132, 100, 64), 0.9 + Noise(22, x, y) * 0.2);
    }

    private static (byte, byte, byte, byte) BarkEnd(int x, int y)
    {
        double d = System.Math.Sqrt((x - 15.5) * (x - 15.5) + (y - 15.5) * (y - 15.5));
        if (d > 12.5) return Shade((76, 52, 34), 0.9 + Noise(23, x, y) * 0.25);
        double ring = System.Math.Sin(d * 1.5 + Soft(24, x, y, 8) * 3);
        var c = Mix((164, 132, 90), (192, 164, 118), ring * 0.5 + 0.5);
        if (d is > 5 and < 11 && Noise(25, x / 2, y / 2) < 0.14) c = (92, 64, 40); // Leitbündel
        return Shade(c, 0.93 + Noise(26, x, y) * 0.14);
    }

    // ---------------- Wedel ----------------

    /// <summary>
    /// Ein Wedel: Mittelrippe in der Mitte, beidseits Fiedern, die zur Spitze hin schräg stehen; mit <paramref name="tip"/> werden sie zum Ende hin kürzer.
    /// <paramref name="half"/> ist die halbe Breite in Punkten.
    /// </summary>
    private static (byte, byte, byte, byte) Frond(int x, int y, bool tip, int half, (int, int, int) leaf, (int, int, int) rib)
    {
        double px = x + 0.5, py = y + 0.5, side = System.Math.Abs(px - 16);
        double taper = tip ? System.Math.Clamp((32 - py) / 24.0, 0, 1) : 1;
        double ribWide = tip ? 0.5 + 0.8 * taper : 1.3;
        if (side <= ribWide && (!tip || py < 31)) return Shade(rib, 0.9 + Noise(41, x, y) * 0.2);
        double length = half * (0.18 + 0.82 * System.Math.Pow(taper, 0.7));
        if (side > length) return None;
        // Fiedern alle vier Zeilen; sie fallen nach außen um 0,55 je Punkt zur Spitze hin
        double along = py - side * 0.55 + 8;
        double k = along / 4.6, frac = k - System.Math.Floor(k);
        double thick = 0.92 - 0.62 * (side / length);
        if (System.Math.Abs(frac - 0.5) * 2 > thick) return None;
        double f = 0.82 + 0.3 * Noise(42, x, y) + (frac < 0.5 ? 0.1 : -0.06) - 0.16 * (side / length);
        if (System.Math.Abs(frac - 0.5) < 0.09) f += 0.22; // Ader der Fieder
        return Shade(leaf, f);
    }

    // ---------------- Kroton ----------------

    /// <summary>Grund, Ader und Fleck je Sorte, in der Reihenfolge von Vintage Story (croton.json).</summary>
    private static readonly ((int, int, int) Base, (int, int, int) Vein, (int, int, int) Patch, double Patches)[] Crotons =
    [
        ((140, 34, 40), (90, 150, 58), (112, 74, 40), 0.42), // Karmin, Braun, Grün
        ((52, 116, 52), (184, 38, 50), (150, 30, 46), 0.34), // Karmin, Grün
        ((168, 40, 36), (240, 156, 40), (226, 108, 28), 0.44), // Karmin, Orange
        ((30, 86, 44), (228, 194, 52), (214, 176, 40), 0.3), // Dunkelgrün, Gold
        ((28, 80, 42), (224, 188, 50), (164, 34, 48), 0.36), // Dunkelgrün, Gold, Karmin
        ((66, 134, 48), (246, 168, 44), (230, 126, 30), 0.36), // Grün, Orange
        ((138, 186, 46), (232, 232, 116), (92, 148, 44), 0.34), // Zitronengrün
        ((146, 190, 48), (188, 46, 60), (228, 224, 90), 0.34), // Zitronengrün, Karmin
    ];

    private static (byte, byte, byte, byte) Croton(int x, int y, int colour)
    {
        var p = Crotons[colour];
        double px = x + 0.5, py = y + 0.5, side = px - 16;
        double wide = 12.5 * System.Math.Pow(System.Math.Sin(System.Math.PI * (py + 1.5) / 35), 0.75);
        if (py < 2.5) return System.Math.Abs(side) < 1.2 ? Shade(p.Vein, 0.8) : None; // Stiel
        if (System.Math.Abs(side) > wide) return None;
        var c = p.Base;
        if (Soft(101 + colour, x, y, 6) * 0.7 + Soft(111 + colour, x, y, 3) * 0.3 < p.Patches) c = p.Patch;
        // Mittelrippe und schräge Seitenadern
        double vein = ((py - System.Math.Abs(side) * 0.8) % 6 + 6) % 6;
        if (System.Math.Abs(side) < 1.1 || vein < 1.25 && System.Math.Abs(side) < wide - 1.5) c = p.Vein;
        double f = 0.92 + 0.16 * Noise(121, x, y) + (side < 0 ? 0.06 : -0.05);
        if (System.Math.Abs(side) > wide - 1.2) f *= 0.78; // Rand
        return Shade(c, f);
    }

    // ---------------- Rafflesie ----------------

    private static (byte, byte, byte, byte) Petal(int x, int y, (int, int, int) c, (int, int, int) wart, int seed)
    {
        double px = x + 0.5, py = y + 0.5, side = px - 16;
        // unten breit und rund, am Ansatz schmaler
        double wide = py < 18 ? 8 + py * 0.42 : 15.5 * System.Math.Sqrt(System.Math.Max(0, 1 - (py - 18) * (py - 18) / 182.0));
        if (System.Math.Abs(side) > wide) return None;
        double f = 0.88 + 0.22 * Soft(seed, x, y, 5) + (System.Math.Abs(side) > wide - 1.5 ? -0.16 : 0);
        // helle Warzen in versetzten Zellen
        int cx = x / 6, cy = y / 6;
        double wx = cx * 6 + 1.5 + Noise(seed + 1, cx, cy) * 3, wy = cy * 6 + 1.5 + Noise(seed + 2, cx, cy) * 3, radius = 0.8 + Noise(seed + 3, cx, cy) * 1.5;
        double d = System.Math.Sqrt((px - wx) * (px - wx) + (py - wy) * (py - wy));
        if (d < radius && Noise(seed + 4, cx, cy) < 0.82) return Shade(wart, f + (py < wy ? 0.08 : -0.08));
        return Shade(c, f);
    }

    private static (byte, byte, byte, byte) Cup(int x, int y, (int, int, int) c, (int, int, int) rim)
    {
        if (y % 32 < 7) return Shade(rim, 0.9 + 0.2 * Noise(63, x, y));
        return Shade(c, 1.12 - y / 32.0 * 0.6 + (Noise(64, x / 2, y / 3) - 0.5) * 0.25);
    }

    private static (byte, byte, byte, byte) Disc(int x, int y)
    {
        // dunkle Scheibe mit hellen Dornen in Ringen
        double d = System.Math.Sqrt((x - 15.5) * (x - 15.5) + (y - 15.5) * (y - 15.5));
        bool spike = (x + (y / 4 % 2) * 2) % 4 == 1 && y % 4 == 1 && d < 13;
        if (spike) return Shade((232, 182, 92), 1);
        if (spike is false && (x + (y / 4 % 2) * 2) % 4 == 1 && y % 4 == 2 && d < 13) return Shade((134, 70, 36), 1);
        return Shade((64, 18, 16), 0.8 + 0.4 * Soft(65, x, y, 4) + (d is > 9 and < 11 ? 0.3 : 0));
    }

    // ---------------- Kakteen ----------------

    /// <summary>Rippen mit Kanten und Tälern, auf jeder Kante in Abständen ein Polster mit Dornen.</summary>
    private static (byte, byte, byte, byte) Ribs(int x, int y, (int, int, int) valley, (int, int, int) ridge, (int, int, int) spine, int seed)
    {
        int at = x % 5;
        double t = 1 - System.Math.Abs(at - 2) / 2.0;
        var c = Mix(valley, ridge, t);
        int row = (y + (x / 5) * 3) % 6;
        if (at == 2 && row == 0) return Shade(spine, 1);
        if (row == 0 && (at == 1 || at == 3)) return Shade(spine, 0.82);
        if (at == 2 && row == 1) return Shade(c, 0.7); // Schatten unter dem Polster
        return Shade(c, 0.92 + 0.14 * Noise(seed, x, y) + (at == 0 ? -0.12 : 0));
    }

    private static (byte, byte, byte, byte) Cap(int x, int y, (int, int, int) c, (int, int, int) spine, int seed)
    {
        double dx = x - 15.5, dy = y - 15.5, d = System.Math.Sqrt(dx * dx + dy * dy), a = System.Math.Atan2(dy, dx);
        double rib = System.Math.Abs(System.Math.Sin(a * 6));
        if (Noise(seed, x, y) < (d < 5 ? 0.3 : rib > 0.85 ? 0.22 : 0.02)) return Shade(spine, 0.9 + Noise(seed + 1, x, y) * 0.1);
        return Shade(c, 0.8 + 0.35 * rib);
    }

    private static (byte, byte, byte, byte) Blossom(int x, int y)
    {
        double dx = x - 15.5, dy = y - 15.5, d = System.Math.Sqrt(dx * dx + dy * dy), a = System.Math.Atan2(dy, dx);
        double petal = 10.5 + 5 * System.Math.Abs(System.Math.Cos(a * 4));
        if (d > petal) return None;
        if (d < 5) return Shade((238, 188, 40), 0.85 + 0.3 * Noise(75, x, y));
        double edge = System.Math.Abs(System.Math.Sin(a * 4)) > 0.92 ? 0.84 : 1;
        return Shade((246, 242, 226), edge * (0.9 + 0.1 * Noise(76, x, y) + (d - 5) * 0.004));
    }

    private static (byte, byte, byte, byte) Fruit(int x, int y)
    {
        int cell = (x + (y / 4 % 2) * 2) % 4;
        double f = 0.9 + 0.2 * Soft(77, x, y, 6) - y / 32.0 * 0.18;
        if (cell == 1 && y % 4 == 1) return Shade((240, 190, 110), f);
        return Shade((182, 34, 62), f + (cell == 3 ? -0.14 : 0));
    }

    private static (byte, byte, byte, byte) Fuzz(int x, int y)
    {
        // feine silberne Haare, schräg nach oben
        int k = (x * 3 + y * 5) % 11, m = (x * 5 - y * 3 + 640) % 13;
        double n = Noise(78, x / 2, y / 2);
        return k == 0 && n > 0.35 || m == 0 && n < 0.45 ? Shade((236, 238, 232), 0.9 + 0.14 * Noise(79, x, y)) : None;
    }

    // ---------------- Knochen ----------------

    private static (byte, byte, byte, byte) Ivory(int x, int y, (int, int, int) c, int seed)
    {
        double f = 0.9 + 0.18 * Soft(seed, x, y, 8) + (Noise(seed + 1, x, y) - 0.5) * 0.1;
        if (Noise(seed + 2, x, y) < 0.035) f -= 0.28; // Poren
        if (System.Math.Abs(Soft(seed + 3, x * 2, y, 8) - 0.5) < 0.018) f -= 0.2; // Risse
        return Shade(c, f);
    }

    // ---------------- Muscheln ----------------

    /// <summary>Schale und Zeichnung je Farbe (Vintage Story: latte, plain, seafoam, darkpurple, cinnamon, turquoise).</summary>
    private static readonly ((int, int, int) Shell, (int, int, int) Mark)[] Colours =
    [
        ((214, 188, 152), (158, 118, 82)),
        ((236, 230, 216), (196, 178, 152)),
        ((164, 206, 178), (96, 148, 128)),
        ((118, 76, 134), (70, 40, 92)),
        ((182, 108, 66), (122, 62, 40)),
        ((76, 178, 176), (30, 112, 128)),
    ];

    private static (byte, byte, byte, byte) Fan(int x, int y, int colour)
    {
        var p = Colours[colour];
        double px = x + 0.5, py = y + 0.5, dx = px - 16, dy = py - 4, d = System.Math.Sqrt(dx * dx + dy * dy), a = System.Math.Atan2(dx, dy);
        bool ears = py is >= 2 and < 8 && System.Math.Abs(dx) <= 10.5 - (py - 2) * 0.5; // die „Ohren“ am Schloss
        double edge = 25.5 + 1.2 * System.Math.Abs(System.Math.Sin(a * 11));
        bool body = d <= edge && System.Math.Abs(a) <= 1.02;
        if (!ears && !body) return None;
        double rib = System.Math.Cos(a * 11);
        var c = Mix(p.Shell, p.Mark, rib < -0.2 ? 0.75 : 0);
        if ((int)(d / 4.5) % 2 == 1) c = Mix(c, p.Mark, 0.28); // Zuwachsringe
        double f = 1.02 + 0.14 * rib + (Noise(131, x, y) - 0.5) * 0.1 - (d > edge - 1.6 ? 0.14 : 0) - (ears && !body ? 0.12 : 0);
        return Shade(c, f);
    }

    private static (byte, byte, byte, byte) Oval(int x, int y, int colour)
    {
        var p = Colours[colour];
        double px = x + 0.5, py = y + 0.5, u = (px - 16) / 14.5, v = (py - 17) / 12.5;
        double r = System.Math.Sqrt(u * u + v * v);
        bool beak = py < 8 && System.Math.Abs(px - 13) < (py - 2) * 0.9;
        if (r > 1 && !beak) return None;
        double ring = System.Math.Sqrt((px - 13) * (px - 13) + (py - 4) * (py - 4));
        var c = Mix(p.Shell, p.Mark, System.Math.Sin(ring * 1.25 + Soft(132, x, y, 8) * 2) > 0.45 ? 0.65 : 0.08);
        double f = 1.08 - 0.2 * r * r + (Noise(133, x, y) - 0.5) * 0.1;
        return Shade(c, f);
    }

    private static (byte, byte, byte, byte) Star(int x, int y, int colour)
    {
        var p = Colours[colour];
        double dx = x + 0.5 - 16, dy = y + 0.5 - 16, d = System.Math.Sqrt(dx * dx + dy * dy), a = System.Math.Atan2(dx, -dy);
        double arm = System.Math.Pow(System.Math.Abs(System.Math.Cos(a * 2.5)), 2.2);
        double edge = 5.6 + 10.2 * arm;
        if (d > edge) return None;
        var c = p.Shell;
        double f = 1.06 - 0.2 * d / edge + (Noise(134, x, y) - 0.5) * 0.14;
        if (arm > 0.94 && d > 3 && ((int)d) % 3 == 0) f += 0.24; // Höcker entlang der Arme
        else if (Noise(135, x / 2, y / 2) < 0.2) c = p.Mark;
        if (d < 2.6) c = Mix(p.Shell, p.Mark, 0.5);
        return Shade(c, f);
    }

    private static (byte, byte, byte, byte) Spiral(int x, int y, int colour)
    {
        var p = Colours[colour];
        double dx = x + 0.5 - 16, dy = y + 0.5 - 16, d = System.Math.Sqrt(dx * dx + dy * dy), a = System.Math.Atan2(dy, dx);
        if (d > 15.6) return Shade(p.Shell, 0.86 + 0.1 * Noise(136, x, y)); // Ecken deckend: die Stirnseiten der Schnecken tragen dasselbe Bild
        double turn = d / 4.6 - a / (System.Math.PI * 2), frac = turn - System.Math.Floor(turn);
        var c = frac < 0.14 ? Mix(p.Mark, (40, 30, 24), 0.25) : Mix(p.Shell, p.Mark, ((int)(a * 5 + d * 0.4) & 1) == 0 && frac > 0.6 ? 0.8 : 0.05);
        return Shade(c, 0.92 + 0.22 * System.Math.Sin(frac * System.Math.PI) + (Noise(136, x, y) - 0.5) * 0.08);
    }

    private static (byte, byte, byte, byte) Band(int x, int y, int colour)
    {
        var p = Colours[colour];
        int row = (y + (int)(Soft(137, x, y, 8) * 2)) % 8;
        var c = row < 2 ? p.Mark : p.Shell;
        if (row == 4 && (x + y) % 5 < 2) c = Mix(p.Shell, p.Mark, 0.6);
        return Shade(c, 0.94 + 0.12 * Noise(138, x, y) + (row == 2 ? 0.1 : row == 7 ? -0.1 : 0));
    }

    // ---------------- Ranken und Papyrus ----------------

    /// <summary>Zwei verschlungene Triebe mit Blättern, oben und unten nahtlos; das Ende läuft spitz aus.</summary>
    private static (byte, byte, byte, byte) Vine(int x, int y, bool tip)
    {
        double px = x + 0.5, py = y + 0.5;
        if (tip && py > 27) return None;
        double length = tip ? System.Math.Clamp((28 - py) / 14.0, 0, 1) : 1;
        double a = 16 + 4.5 * System.Math.Sin(py * System.Math.PI / 16), b = 16 - 3.5 * System.Math.Sin(py * System.Math.PI / 16 + 0.9);
        // Blätter: in Zellen, je ein schräges Oval mit Ader
        for (int i = 0; i < 9; i++)
        {
            double ly = 2 + i * 3.7 + Noise(141, i, 0) * 2, lx = 16 + (i % 2 == 0 ? -1 : 1) * (4 + Noise(142, i, 0) * 6);
            if (tip && ly > 24) continue;
            double size = (3.2 + Noise(143, i, 0) * 1.4) * (tip ? 0.45 + 0.55 * length : 1);
            foreach (double wrap in (ReadOnlySpan<double>)[-32, 0, 32])
            {
                if (tip && wrap != 0) continue;
                double dx = px - lx, dy = py - ly - wrap, slant = lx < 16 ? -0.55 : 0.55;
                double u = dx + dy * slant, v = dy - dx * slant;
                double r = (u * u) / (size * size * 1.7) + (v * v) / (size * size * 0.55);
                if (r > 1) continue;
                double f = 0.84 + 0.3 * Noise(144 + i, x, y) + (v < 0 ? 0.12 : -0.08);
                return Shade(System.Math.Abs(v) < 0.55 ? (128, 164, 74) : i % 3 == 0 ? (50, 106, 42) : (70, 128, 46), f);
            }
        }
        if (System.Math.Abs(px - a) < 1.2 * (tip ? 0.4 + 0.6 * length : 1)) return Shade((92, 96, 48), 0.85 + 0.3 * Noise(145, x, y));
        if (System.Math.Abs(px - b) < 0.8 && length > 0.35) return Shade((76, 88, 44), 0.85 + 0.3 * Noise(146, x, y));
        return None;
    }

    private static (byte, byte, byte, byte) Umbel(int x, int y)
    {
        // Schopf von oben: viele feine Strahlen aus der Mitte, außen mit braunen Ährchen
        double dx = x + 0.5 - 16, dy = y + 0.5 - 16, d = System.Math.Sqrt(dx * dx + dy * dy), a = System.Math.Atan2(dy, dx) + System.Math.PI;
        if (d < 2.4) return Shade((124, 132, 60), 0.9 + 0.2 * Noise(151, x, y));
        int ray = (int)(a / (System.Math.PI * 2) * 34);
        double mid = (ray + 0.5) / 34 * System.Math.PI * 2, length = 9.5 + Noise(152, ray % 34, 0) * 6;
        double off = System.Math.Abs(a - mid) * d;
        if (d > length + 1.5 || off > 0.68) return None;
        if (d > length - 1.5) return Shade((184, 158, 96), 0.9 + 0.2 * Noise(153, x, y));
        return Shade((118, 160, 70), 0.85 + 0.3 * Noise(154, x, y) + d * 0.008);
    }

    // ---------------- Gletschereis ----------------

    /// <summary>
    /// Gletschereis, nahtlos: weiche Fließschichten (klar: schräg, gepresst: flach und dichter), zwei feine abgebrochene Risse mit Schatten darunter,
    /// im klaren Eis Luftbläschen, im gepressten dunkle Einschlüsse.
    /// </summary>
    private static (byte, byte, byte, byte) Ice(int x, int y, bool packed)
    {
        const double turn = System.Math.PI * 2 / 32;
        double px = x + 0.5, py = y + 0.5;
        // nur ganze Wellen je Kachel, damit an den Rändern nichts abreißt
        double bend = System.Math.Sin(px * turn) * 2.2 + Soft(163, x, y, 8) * 4;
        double layer = System.Math.Sin((py + bend + (packed ? 0 : px)) * turn * (packed ? 3 : 2));
        double deep = Soft(164, x, y, 16) * 0.6 + Soft(165, x, y, 4) * 0.4;
        var c = packed ? Mix((80, 136, 188), (136, 190, 228), deep * 0.75 + 0.12 + layer * 0.3) : Mix((156, 204, 232), (212, 234, 247), deep * 0.8 + 0.1 + layer * 0.22);

        static int Wrap(double v) => ((int)System.Math.Floor(v) % 32 + 32) % 32;
        int flat = Wrap(py - 8 - 3.5 * System.Math.Sin(px * turn + 1) - Noise(166, x / 3, 0) * 2);
        int steep = Wrap(px + py - 45 - 2.5 * System.Math.Sin(py * turn * 2) - Noise(167, y / 3, 1) * 2);
        bool here = Soft(168, x, y, 8) > 0.36, there = Soft(169, x, y, 8) > 0.5;
        if (here && flat == 0 || there && steep == 0) c = Mix(c, (232, 246, 255), 0.62);
        else if (here && flat == 31 || there && steep == 31) c = Mix(c, (232, 246, 255), 0.3); // weiche Kante, sonst zerfiele der Riss in Punkte
        else if (here && flat == 1 || there && steep == 1) c = Mix(c, (52, 100, 158), 0.3);

        // je Feld von 8 × 8 höchstens ein Einschluss
        int gx = x / 8, gy = y / 8;
        int bx = gx * 8 + 1 + (int)(Noise(170, gx, gy) * 6), by = gy * 8 + 1 + (int)(Noise(171, gx, gy) * 5);
        if (Noise(172, gx, gy) < (packed ? 0.35 : 0.6) && x == bx)
        {
            if (y == by) c = packed ? (58, 98, 140) : (248, 253, 255);
            else if (y == by + 1) c = packed ? (170, 208, 236) : (116, 166, 206);
        }
        return Shade(c, 0.965 + 0.07 * Noise(173, x, y));
    }
}
