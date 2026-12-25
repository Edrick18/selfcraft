using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Die Kacheln, aus denen die Körper der Heilmittel gebaut sind (<c>Models.Healing.cs</c>): Stoffe, Wachs, Honig, Blech, Stängel und
/// Blüten, dazu ein paar Bilder für große Flächen (Rolle von vorn, Päckchen, Umschlag, Verbandskasten). Sie liegen hinter den Symbolen der
/// Heilmittel (<see cref="BlockRegistry.TileHealPart0"/>) und sind keine Gegenstandssymbole, sondern Oberflächen: die schlichten sehen
/// überall gleich aus, weil ein kleiner Quader nur einen Ausschnitt der Kachel zeigt (wiederholt sich beim Überlauf). Die Bilder für große
/// Flächen sind für einen bestimmten Quader gemalt: sein Maß in Pixeln (16 je Block, Ursprung an der Blockecke) mal zwei ergibt den Bildpunkt
/// in der Kachel (32 × 32), und die Höhe läuft von unten nach oben, im Bild also umgekehrt.
/// </summary>
public static class HealingParts
{
    public const int Linen = 0, Wax = 1, Honey = 2, HoneyLinen = 3, Twine = 4, Foil = 5, FoilSeal = 6, Teal = 7, Iron = 8, IronDark = 9, Brass = 10,
        Stem = 11, Leaf = 12, YarrowHead = 13, LavenderBud = 14, HerbMash = 15, Salve = 16, RollLinen = 17, RollHoney = 18, RollWax = 19,
        Packet = 20, Poultice = 21, KitFront = 22, KitTop = 23, KitEnd = 24, LinenHem = 25, TeaSurface = 26, TinctureSurface = 27, DraughtSurface = 28;

    /// <summary>So viele Kacheln; so viele reserviert <see cref="BlockRegistry.HealPartTiles"/>.</summary>
    public const int Count = 29;

    /// <summary>Die Kachel Nummer <paramref name="k"/> (0 bis <see cref="Count"/> − 1) im Atlas.</summary>
    public static int Tile(int k) => BlockRegistry.TileHealPart0 + k;
}

public static partial class TextureAtlas
{
    /// <summary>Bildpunkt (x, y) von 0 bis <c>TileSize</c> einer Kachel der Teile; <c>null</c>, wenn die Kachel keine davon ist.</summary>
    private static Texel? HealingPartTexel(int tile, int x, int y)
    {
        if (tile < BlockRegistry.TileHealPart0 || tile >= BlockRegistry.TileHealPart0 + BlockRegistry.HealPartTiles) return null;
        return (tile - BlockRegistry.TileHealPart0) switch
        {
            HealingParts.Linen => PartCloth(x, y, (234, 226, 200), 1, 1.0),
            HealingParts.Wax => PartWax(x, y),
            HealingParts.Honey => PartHoney(x, y),
            HealingParts.HoneyLinen => PartHoneyLinen(x, y),
            HealingParts.Twine => PartTwine(x, y),
            HealingParts.Foil => PartFoil(x, y),
            HealingParts.FoilSeal => PartFoilSeal(x, y),
            HealingParts.Teal => PartTeal(x, y),
            HealingParts.Iron => PartSteel(x, y, (128, 138, 152), 1.0, 7750),
            HealingParts.IronDark => PartSteel(x, y, (76, 82, 94), 1.0, 7755),
            HealingParts.Brass => PartBrass(x, y),
            HealingParts.Stem => PartStem(x, y),
            HealingParts.Leaf => PartLeaf(x, y),
            HealingParts.YarrowHead => PartYarrowHead(x, y),
            HealingParts.LavenderBud => PartLavenderBud(x, y),
            HealingParts.HerbMash => PartHerbMash(x, y),
            HealingParts.Salve => PartSalve(x, y),
            HealingParts.RollLinen => PartRollFace(x, y, 0),
            HealingParts.RollHoney => PartRollFace(x, y, 1),
            HealingParts.RollWax => PartRollFace(x, y, 2),
            HealingParts.Packet => PartPacket(x, y),
            HealingParts.Poultice => PartPoultice(x, y),
            HealingParts.KitFront => PartKitFront(x, y),
            HealingParts.KitTop => PartKitTop(x, y),
            HealingParts.KitEnd => PartKitEnd(x, y),
            HealingParts.LinenHem => PartLinenHem(x, y),
            HealingParts.TeaSurface => PartLiquid(x, y, (176, 150, 52), (132, 138, 46), (244, 232, 150), 7830),
            HealingParts.TinctureSurface => PartLiquid(x, y, (226, 152, 36), (186, 108, 22), (255, 224, 140), 7840),
            HealingParts.DraughtSurface => PartLiquid(x, y, (248, 200, 70), (226, 158, 40), (255, 246, 176), 7850),
            _ => null,
        };
    }

    private static double PartNoise(int seed, int x, int y) => Hashing.Unit(seed, x, y, 41) - 0.5;

    // ---------------- Stoffe ----------------

    /// <summary>Gewebe: Kette und Schuss als Schachbrett aus 2 × 2 Bildpunkten, jeder zweite Faden heller.</summary>
    private static Texel PartCloth(int x, int y, (int R, int G, int B) cloth, int seed, double contrast)
    {
        bool warp = ((x >> 1) + (y >> 1) & 1) == 0;
        bool high = warp ? (x & 1) == 0 : (y & 1) == 0;
        double k = 1 + (high ? 0.045 : -0.05) * contrast + PartNoise(7700 + seed, x, y) * 0.05;
        return BandageMul(cloth, k);
    }

    /// <summary>Wachsleinen: cremegelb, das Gewebe vom Wachs gefüllt, schräge Glanzstreifen.</summary>
    private static Texel PartWax(int x, int y)
    {
        var cloth = PartCloth(x, y, (242, 224, 164), 2, 0.35);
        int d = (x + y) % 14;
        return Shaded(cloth, d < 2 ? 1.07 : d == 2 ? 1.03 : 1);
    }

    /// <summary>Honig: Gold mit dunkleren Bernsteinadern und hellen Glanzpunkten.</summary>
    private static Texel PartHoney(int x, int y)
    {
        double a = Value(7710, x, y, 8), b = Value(7711, x, y, 4);
        double k = 1 + a * 0.10 + b * 0.05;
        if (a > 0.35) return Rgb(206 * k, 118 * k, 22 * k);
        if (Hashing.Unit(7712, x, y, 5) > 0.972 || x % 8 == 2 && y % 8 == 3) return Rgb(255, 232, 140);
        return Rgb(232 * k, 160 * k, 36 * k);
    }

    /// <summary>Mit Honig getränktes Leinen: goldbraun, das Gewebe bleibt zu sehen, dunklere Flecken.</summary>
    private static Texel PartHoneyLinen(int x, int y)
    {
        var cloth = PartCloth(x, y, (216, 162, 84), 3, 0.9);
        return Shaded(cloth, Value(7720, x, y, 8) > 0.3 ? 0.86 : 1);
    }

    /// <summary>Zwirn: zwei gedrehte Litzen, schräg gestreift.</summary>
    private static Texel PartTwine(int x, int y)
    {
        double k = (x * 2 + y) % 8 < 4 ? 1.10 : 0.82;
        return BandageMul((178, 132, 80), k + PartNoise(7730, x, y) * 0.10);
    }

    /// <summary>Weiße Folie des Sterilen Verbands: glatt, ein heller Streifen und ein Schatten.</summary>
    private static Texel PartFoil(int x, int y)
    {
        double k = 1 - x % 16 / 16.0 * 0.08 + Value(7740, x, y, 8) * 0.025 + PartNoise(7741, x, y) * 0.015;
        if (x % 16 is 5 or 6) k += 0.03;
        return BandageMul((244, 247, 252), k);
    }

    /// <summary>Siegelnaht: senkrechte Riffeln.</summary>
    private static Texel PartFoilSeal(int x, int y) => BandageMul((234, 238, 246), (x % 2 == 0 ? 0.99 : 0.80) + PartNoise(7745, x, y) * 0.03);

    private static Texel PartTeal(int x, int y) => BandageMul((52, 154, 156), 1 + PartNoise(7746, x, y) * 0.08 + (y % 16 < 2 ? 0.10 : 0));

    /// <summary>Das lose Ende der Binde (x 9,9 bis 12,5): Leinen mit gesäumten Rändern, die Säume als Reihe brauner Stiche.</summary>
    private static Texel PartLinenHem(int x, int y)
    {
        if (x is 20 or 24 && y % 4 != 3) return BandageMul((176, 130, 78), 0.92 + PartNoise(7735, x, y) * 0.1);
        if (x is 21 or 23) return Shaded(PartCloth(x, y, (234, 226, 200), 1, 1.0), 0.90);
        return PartCloth(x, y, (234, 226, 200), 1, 1.0);
    }

    // ---------------- Metall ----------------

    /// <summary>Blech: waagerecht gebürstet, mit feinem Rauschen.</summary>
    private static Texel PartSteel(int x, int y, (int R, int G, int B) steel, double light, int seed)
    {
        double row = Hashing.Unit(seed, 0, y, 6) - 0.5;
        return BandageMul(steel, light * (1 + row * 0.05 + PartNoise(seed + 1, x, y) * 0.05));
    }

    private static Texel PartBrass(int x, int y) => BandageMul((192, 158, 86), 1.10 - y / 32.0 * 0.30 + PartNoise(7760, x, y) * 0.06);

    // ---------------- Pflanzen ----------------

    /// <summary>Grüner Stängel: senkrechte Rillen.</summary>
    private static Texel PartStem(int x, int y)
    {
        double k = 1 + (x % 4 == 0 ? 0.12 : x % 4 == 2 ? -0.10 : 0) + PartNoise(7770, x, y) * 0.08;
        return BandageMul((72, 132, 50), k);
    }

    /// <summary>Graugrünes Blatt (Lavendel, Schafgarbe): Streifen längs, dunkle Flecken.</summary>
    private static Texel PartLeaf(int x, int y)
    {
        double k = 1 + (x % 3 == 0 ? 0.10 : -0.04) + PartNoise(7775, x, y) * 0.10;
        if (Hashing.Unit(7776, x, y, 9) < 0.05) k *= 0.78;
        return BandageMul((112, 148, 100), k);
    }

    /// <summary>Schafgarbendolde von oben: cremeweiße Blütchen mit gelben Mitten und grünen Knospen dazwischen.</summary>
    private static Texel PartYarrowHead(int x, int y)
    {
        double h = Hashing.Unit(7780, x / 2, y / 2, 3);
        if (h < 0.08) return Rgb(222, 196, 92);
        if (h < 0.13) return Rgb(150, 172, 92);
        if (h > 0.55) return Rgb(252, 250, 238);
        return BandageMul((238, 232, 204), 0.92 + PartNoise(7781, x, y) * 0.16);
    }

    /// <summary>Lavendelähre: Knospen in Quirlen, violett mit dunklen Fugen und hellen Spitzen, ein paar grüne Kelche.</summary>
    private static Texel PartLavenderBud(int x, int y)
    {
        double h = Hashing.Unit(7785, x / 3, y / 2, 3);
        if (h < 0.06) return Rgb(120, 146, 96);
        double k = 0.86 + h * 0.34 + PartNoise(7786, x, y) * 0.06;
        if (x % 3 == 2 || y % 2 == 1) k *= 0.72;
        else if (x % 3 == 0) k *= 1.12;
        return BandageMul((146, 100, 192), k);
    }

    /// <summary>Zerdrückte Kräuter im Umschlag: dunkles und helleres Grün, Blütenreste.</summary>
    private static Texel PartHerbMash(int x, int y)
    {
        double a = Value(7790, x, y, 4), b = Value(7791, x, y, 2);
        double h = Hashing.Unit(7792, x, y, 3);
        if (h > 0.97) return Rgb(238, 236, 210);
        if (h > 0.94) return Rgb(220, 196, 96);
        if (a < -0.3) return Rgb(42 + b * 6, 78 + b * 8, 36);
        return Rgb(70 + a * 22, 124 + a * 24 + b * 8, 48 + a * 14);
    }

    /// <summary>Salbe aus Fett und Kräutern wie im Symbol der Wundsalbe: gelbgrün, dunkelgrüne Reste, ein paar Glanzpunkte.</summary>
    private static Texel PartSalve(int x, int y)
    {
        double n = PartNoise(7795, x, y), n2 = Value(7796, x, y, 4);
        if (Hashing.Unit(7797, x, y, 5) < 0.08) return Shade(96, 136, 56, n * 10);
        if (x % 16 is 5 && y % 16 is 6 or 7 || x % 16 is 6 && y % 16 is 6) return Shade(246, 242, 176, 0);
        return Shade(212, 204, 104, n * 9 + n2 * 8);
    }

    /// <summary>
    /// Spiegel einer Flüssigkeit von oben (Becher, Topf): ein helles, satt gefärbtes Grundtongemisch, ein paar dunklere Schlieren und ein Glanzfleck links der
    /// Mitte, der auch bei schrägem Blick als heller Streifen bleibt. Der Spiegel eines Bechers zeigt nur die mittleren 8 × 8 Bildpunkte der Kachel, darum
    /// sitzt der Glanz dort.
    /// </summary>
    private static Texel PartLiquid(int x, int y, (int R, int G, int B) tone, (int R, int G, int B) deep, (int R, int G, int B) glint, int seed)
    {
        double n = PartNoise(seed, x, y);
        if (y is 13 or 14 && x is >= 13 and <= 16 || y == 15 && x is 14 or 15) return Rgb(glint.R, glint.G, glint.B);
        if (Value(seed + 1, x, y, 4) > 0.25 && Hashing.Unit(seed + 2, x, y, 3) < 0.7) return Rgb(deep.R * (1 + n * 0.10), deep.G * (1 + n * 0.10), deep.B * (1 + n * 0.10));
        return Rgb(tone.R * (1 + n * 0.08), tone.G * (1 + n * 0.08), tone.B * (1 + n * 0.08));
    }

    // ---------------- Rolle von vorn (Leinen, Honig, Wachs) ----------------

    /// <summary>Umriss der Rolle von vorn: drei gestufte Quader (Mitte 8 | 8, Pixel mal zwei), so wie das Modell sie baut.</summary>
    private static bool PartRollShape(double tx, double ty)
    {
        double ax = System.Math.Abs(tx / 2 - 8), ay = System.Math.Abs(8 - ty / 2);
        return ax <= 5.2 && ay <= 2.2 || ax <= 4.2 && ay <= 4.2 || ax <= 2.2 && ay <= 5.2;
    }

    /// <summary>Honig auf der Rolle von vorn: oben ein Guss, der links und rechts in zwei Bahnen herunterläuft.</summary>
    private static bool PartRollHoney(double x, double y) =>
        y < 5.6 && PartRollShape(x, y)
        || x is >= 17 and <= 19.2 && y is >= 5 and <= 18.4 || x is >= 12.4 and <= 14 && y is >= 5 and <= 10.8
        || InEllipse(x, y, 18.1, 19.4, 1.6, 1.5) || InEllipse(x, y, 13.2, 11.4, 1.3, 1.1);

    private static Texel PartRollFace(int px, int py, int kind)
    {
        double x = px + 0.5, y = py + 0.5;
        if (!PartRollShape(x, y)) return Clear;
        int depth = Depth(PartRollShape, x, y);
        (int R, int G, int B) cloth = kind switch { 0 => (234, 226, 200), 1 => (232, 214, 170), _ => (242, 224, 164) };
        (int R, int G, int B) line = kind switch { 0 => (140, 128, 108), 1 => (148, 118, 80), _ => (150, 124, 70) };
        double noise = PartNoise(7800 + kind, px, py) * 0.05;

        if (kind == 1 && PartRollHoney(x, y))
        {
            if (depth == 1) return Rgb(122, 68, 16);
            double d = (x - 14) * 0.03 + (y - 9) * 0.045;
            if ((px, py) is (18, 7) or (18, 8) or (13, 6)) return Rgb(255, 228, 136);
            return Rgb(232 - d * 28 + noise * 50, 160 - d * 34 + noise * 50, 34 + noise * 30);
        }
        if (depth == 1) return Rgb(line.R, line.G, line.B); // Rand der äußersten Lage

        double dx = x - 16, dy = y - 16, r = System.Math.Sqrt(dx * dx + dy * dy);
        if (r < 1.9) return Rgb(70, 62, 52);
        if (r < 2.9) return BandageMul(cloth, 0.62);
        double phase = BandageFrac(r * 0.46 + System.Math.Atan2(dy, dx) / (2 * System.Math.PI));
        double k = 1.10 - r * 0.012 + noise - (phase < 0.38 ? 0.26 : 0);
        if (kind == 1 && dy < 1) k *= 0.93; // vom Honig durchzogen
        if (kind == 2)
        {
            if ((px + py) % 13 < 2) k += 0.07; // Wachsglanz
            if (depth == 2 && (px + py) % 5 == 0) return BandageMul(TwineColor, 0.86); // Stiche am Rand
        }
        return BandageMul(kind == 1 ? (230, 196, 120) : cloth, k);
    }

    // ---------------- Päckchen des Sterilen Verbands ----------------

    /// <summary>Vorderseite des Päckchens (Körper 3,2 bis 12,8 | 2,6 bis 13,4): Folie, Nähte, Fenster mit der Rolle, blaugrünes Kreuz.</summary>
    private static Texel PartPacket(int px, int py)
    {
        double x = px + 0.5, y = py + 0.5;
        bool body = px is >= 6 and < 26 && py is >= 5 and < 27;
        double noise = PartNoise(7810, px, py) * 0.03;
        if (!body) return PartFoil(px, py);
        if (px is 6 or 25 || py is 5 or 26) return BandageMul((150, 160, 176), 0.80);
        if (py is 8 or 24) return Rgb(52, 154, 156); // Nähte oben und unten

        // Fenster: die Rolle von der Stirnseite
        double dx = x - 13, dy = y - 16, r = System.Math.Sqrt(dx * dx + dy * dy);
        if (r <= 5.6)
        {
            if (r > 4.6) return Rgb(166, 176, 190);
            if (r < 1.3) return Rgb(110, 104, 96);
            double phase = BandageFrac(r * 0.9 + System.Math.Atan2(dy, dx) / (2 * System.Math.PI));
            return BandageMul((236, 230, 212), 1.0 - (dx + dy) * 0.012 - (phase < 0.35 ? 0.16 : 0) + noise);
        }
        // blaugrünes Kreuz rechts daneben
        bool Cross(int a, int b) => a is >= 21 and <= 22 && b is >= 13 and <= 18 || a is >= 19 and <= 24 && b is >= 15 and <= 16;
        if (Cross(px, py)) return !Cross(px - 1, py) || !Cross(px, py - 1) ? Rgb(76, 184, 184) : Rgb(40, 138, 142);
        return PartFoil(px, py);
    }

    // ---------------- Kräuterumschlag ----------------

    /// <summary>Vorderseite der Wölbung (3,6 bis 12,4 | 4,6 bis 11,4): Leinen mit Saum aus Stichen, in der Mitte guckt das Grün durch ein ausgefranstes Loch.</summary>
    private static Texel PartPoultice(int px, int py)
    {
        double x = px + 0.5, y = py + 0.5;
        bool body = px is >= 7 and < 25 && py is >= 9 and < 23;
        if (!body) return PartCloth(px, py, (234, 226, 200), 1, 1.0);
        var linen = PartCloth(px, py, (234, 226, 200), 1, 1.0);
        if (px is 7 or 24 || py is 9 or 22) return Shaded(linen, 0.78);
        // Loch mit unruhigem Rand: darunter die Kräuter
        double ex = (x - 16) / 5.2, ey = (y - 16) / 3.6, wob = Hashing.Unit(7820, px, py, 4) * 0.28 + Value(7821, px, py, 4) * 0.14;
        if (ex * ex + ey * ey + wob <= 1) return PartHerbMash(px, py);
        if (ex * ex + ey * ey + wob <= 1.6) return Shaded(linen, 0.80 + PartNoise(7822, px, py) * 0.2); // ausgefranst, Fäden hängen hinein
        // Saum: Stiche in Zwirn, zwei Bildpunkte vom Rand
        bool frame = px is >= 9 and <= 22 && (py is 11 or 20) || py is >= 11 and <= 20 && (px is 9 or 22);
        if (frame && (px + py) % 3 != 0) return BandageMul((176, 130, 78), 0.86);
        return linen;
    }

    // ---------------- Verbandskasten ----------------

    private static bool PartKitCross(int a, int b) => a is >= 14 and <= 17 && b is >= 16 and <= 24 || a is >= 11 and <= 20 && b is >= 19 and <= 22;

    /// <summary>
    /// Vorderseite von Deckel und Kasten (Körper x 1 bis 15, y 2 bis 9,5; Deckel y 9,5 bis 12): Blech mit der Fuge, weißem Schild mit rotem Kreuz
    /// und Nieten. Das Kreuz liegt ganz im Körper, unter dem Deckel.
    /// </summary>
    private static Texel PartKitFront(int px, int py)
    {
        double noise = PartNoise(7830, px, py) * 0.05;
        double k = 1.05 - (px - 2) / 28.0 * 0.28 + noise + (py < 13 ? 0.06 : 0);
        if (px is < 2 or >= 30 || py is < 8 or >= 28) return PartSteel(px, py, (128, 138, 152), 0.55, 7830);
        if (px is 2 or 29 || py == 27) return PartSteel(px, py, (128, 138, 152), 0.70, 7830);
        if (py == 13) return PartSteel(px, py, (128, 138, 152), 0.40, 7830); // Fuge zwischen Deckel und Kasten
        if (py == 14 && px is < 9 or >= 23) return PartSteel(px, py, (128, 138, 152), 1.22, 7830);

        // Schild
        if (px is >= 9 and <= 22 && py is >= 14 and <= 26)
        {
            if (px is 9 or 22 || py is 14 or 26) return Rgb(104, 104, 110);
            if (PartKitCross(px, py))
            {
                if (!PartKitCross(px - 1, py) || !PartKitCross(px, py - 1)) return Rgb(226, 74, 64);
                if (!PartKitCross(px + 1, py) || !PartKitCross(px, py + 1)) return Rgb(142, 24, 26);
                return Rgb(194, 36, 36);
            }
            foreach (var (rx, ry) in new[] { (10, 15), (21, 15), (10, 25), (21, 25) })
            {
                if (px == rx && py == ry) return Rgb(214, 220, 228);
                if (px == rx + (rx < 16 ? 1 : -1) && py == ry + (ry < 20 ? 1 : -1)) return Rgb(150, 150, 156);
            }
            return Rgb(246 - (px - 10) * 3, 244 - (px - 10) * 3, 238 - (px - 10) * 3);
        }
        // Nieten am Rand von Deckel und Kasten
        foreach (var (rx, ry) in new[] { (4, 10), (27, 10), (4, 25), (27, 25) })
        {
            if (px == rx && py == ry) return Rgb(214, 220, 228);
            if (px == rx + 1 && py == ry + 1) return BandageMul((128, 138, 152), 0.5);
        }
        return PartSteel(px, py, (128, 138, 152), k, 7830);
    }

    /// <summary>Deckel von oben (x 0,8 bis 15,2 | z 5 bis 11, im Bild oben hinten): Blech mit einer eingeprägten Fläche, links im Licht.</summary>
    private static Texel PartKitTop(int px, int py)
    {
        double k = 1.20 - (px - 1) / 30.0 * 0.22;
        bool inside = px is >= 1 and < 31 && py is >= 10 and < 22;
        if (!inside) return PartSteel(px, py, (128, 138, 152), 0.55, 7840);
        if (px is 1 or 30 || py is 10 or 21) return PartSteel(px, py, (128, 138, 152), 0.62, 7840);
        // eingeprägter Rahmen: oben links hell, unten rechts dunkel
        bool frame = px is >= 4 and <= 27 && py is >= 13 and <= 18 && !(px is >= 6 and <= 25 && py is >= 14 and <= 17);
        if (frame) return PartSteel(px, py, (128, 138, 152), px < 16 && py < 16 || py == 13 ? k + 0.14 : k - 0.20, 7840);
        return PartSteel(px, py, (128, 138, 152), k, 7840);
    }

    /// <summary>Stirnseite von Deckel und Kasten (z 5 bis 11, links im Bild hinten): Blech, Fuge, je zwei Nieten.</summary>
    private static Texel PartKitEnd(int px, int py)
    {
        double k = 0.88 + PartNoise(7850, px, py) * 0.05;
        bool inside = px is >= 10 and < 22 && py is >= 8 and < 28;
        if (!inside) return PartSteel(px, py, (128, 138, 152), 0.5, 7850);
        if (px is 10 or 21 || py == 27) return PartSteel(px, py, (128, 138, 152), 0.55, 7850);
        if (py == 13) return PartSteel(px, py, (128, 138, 152), 0.40, 7850);
        foreach (var (rx, ry) in new[] { (12, 10), (18, 10), (12, 24), (18, 24) })
        {
            if (px == rx && py == ry) return Rgb(214, 220, 228);
            if (px == rx + 1 && py == ry + 1) return BandageMul((128, 138, 152), 0.5);
        }
        return PartSteel(px, py, (128, 138, 152), k, 7850);
    }
}
