using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Symbole der Heilmittel: Verbände, Salben und der Verbandskasten, in voller Feinheit (32 × 32) gezeichnet; das 16er-Raster nimmt jeden
/// zweiten Bildpunkt. Kachel 0 Leinenverband (weiße gewickelte Rolle mit losem Ende), 1 Wundsalbe (Tonschüssel mit gelbgrüner Salbe),
/// 2 Honigverband (Rolle mit Honig, der über die Oberseite läuft und tropft), 3 Gewachster Verband (cremegelb, glänzend, mit Zwirn und
/// vernähtem Ende), 4 Verbandskasten (Blechkasten mit Griff, Schließen und rotem Kreuz), 5 Steriler Verband (weiß versiegelte Packung mit
/// Rolle im Fenster und blaugrünem Kreuz). Kacheln 6 bis 14 sind frei.
/// </summary>
public static partial class TextureAtlas
{
    /// <summary>Bildpunkt (x, y) von 0 bis <c>TileSize</c> der Kachel <paramref name="k"/> (0 bis 14) dieses Teils; <c>null</c>, wenn nichts gemalt ist.</summary>
    private static Texel? BandageTexel(int k, int x, int y) => k switch
    {
        0 => BandageRoll(x, y, 0),
        1 => HealDoubled(BlockRegistry.TileHeal0 + BlockRegistry.HealHerbTiles + 1, x, y, HealSalveBowl), // die Schüssel der Eintöpfe, mit Salbe (TextureAtlas.HealingVessels.cs)
        2 => BandageRoll(x, y, 1),
        3 => BandageRoll(x, y, 2),
        4 => BandageKit(x, y),
        5 => BandagePacket(x, y),
        _ => null,
    };

    // ---------------- Hilfen ----------------

    /// <summary>Farbe mit Helligkeit <paramref name="k"/> malnehmen; Schatten werden etwas kühler, Licht bleibt warm.</summary>
    private static Texel BandageMul((int R, int G, int B) c, double k) => Rgb(c.R * k, c.G * k, c.B * (k + (1 - k) * 0.12));

    /// <summary>Abstand des Punktes zur Strecke (x0, y0)–(x1, y1).</summary>
    private static double BandageDist(double x, double y, double x0, double y0, double x1, double y1)
    {
        double dx = x1 - x0, dy = y1 - y0, len2 = dx * dx + dy * dy;
        double t = len2 == 0 ? 0 : System.Math.Clamp(((x - x0) * dx + (y - y0) * dy) / len2, 0, 1);
        double ex = x0 + t * dx - x, ey = y0 + t * dy - y;
        return System.Math.Sqrt(ex * ex + ey * ey);
    }

    private static double BandageFrac(double v) => v - System.Math.Floor(v);

    // ---------------- Rolle: Leinenverband, Honigverband, Gewachster Verband ----------------

    // Die stehende Rolle: Mitte, halbe Breite, Höhe der Oberseite, deren halbe Höhe und Höhe des Bodens
    private const double RollX = 13, RollRx = 9.5, RollTop = 10, RollRy = 4.4, RollBottom = 22;

    private static bool BandageRollBody(double x, double y) =>
        System.Math.Abs(x - RollX) <= RollRx && y >= RollTop && y <= RollBottom
        || InEllipse(x, y, RollX, RollTop, RollRx, RollRy) || InEllipse(x, y, RollX, RollBottom, RollRx, RollRy);

    /// <summary>Das lose Ende, das vorn unter der Rolle hervorkommt, nach rechts auf dem Boden liegt und sich am Ende aufrollt.</summary>
    private static double BandageTailDistance(double x, double y) =>
        System.Math.Min(System.Math.Min(BandageDist(x, y, 17.5, 22, 19.5, 26.5), BandageDist(x, y, 19.5, 26.5, 25, 28)),
            BandageDist(x, y, 25, 28, 29, 25.8));

    private const double TailHalf = 2.0;

    /// <summary>Honig auf dem Honigverband: über die rechte Hälfte der Oberseite gegossen, läuft vorn in einer Bahn herunter und tropft; ein Tropfen liegt auf dem Ende.</summary>
    private static bool BandageHoney(double x, double y)
    {
        if (InEllipse(x, y, 17.4, 10.5, 5.1, 2.5)) return true;
        // Bahn mit welligen Rändern, die nach unten schmaler wird
        if (y is >= 10 and <= 16.2)
        {
            double left = 14.9 + 0.45 * System.Math.Sin(y * 1.5) + (y - 10) * 0.08, right = 20.9 + 0.45 * System.Math.Sin(y * 1.2 + 1) - (y - 10) * 0.10;
            if (x >= left && x <= right) return true;
        }
        // zwei Tropfen mit dickem Ende
        return BandageDist(x, y, 19.4, 15.5, 19.4, 20) <= 1.3 || InEllipse(x, y, 19.4, 21.4, 1.9, 1.9)
               || BandageDist(x, y, 16.2, 15.8, 16.2, 17.6) <= 1.15 || InEllipse(x, y, 16.2, 19.0, 1.6, 1.6)
               || InEllipse(x, y, 25.8, 28.2, 1.9, 1.3);
    }

    private static readonly (int R, int G, int B) TwineColor = (176, 130, 78);

    /// <summary>Rolle (Art 0 Leinen, 1 Honig, 2 Wachs).</summary>
    private static Texel BandageRoll(int px, int py, int kind)
    {
        double x = px + 0.5, y = py + 0.5;
        bool honeyKind = kind == 1;
        bool Shape(double a, double b) => BandageRollBody(a, b) || BandageTailDistance(a, b) <= TailHalf || honeyKind && BandageHoney(a, b);
        if (!Shape(x, y)) return Clear;
        int depth = Depth(Shape, x, y);
        bool outline = depth == 1;

        (int R, int G, int B) cloth = kind switch { 0 => (234, 226, 200), 1 => (234, 220, 188), _ => (242, 224, 164) };
        (int R, int G, int B) line = kind switch { 0 => (140, 128, 108), 1 => (148, 124, 92), _ => (150, 124, 70) };
        // Gewebe: Kette und Schuss als feines Schachbrett (beim gewachsten Verband weniger, das Wachs füllt es)
        double noise = (Hashing.Unit(8801 + kind, px, py, 3) - 0.5) * 0.05 + ((px + py) % 2 == 0 ? (kind == 2 ? 0.012 : 0.028) : 0);
        double tail = BandageTailDistance(x, y);
        bool onTail = tail <= TailHalf;

        // Honig liegt über allem
        if (honeyKind && BandageHoney(x, y))
        {
            if (outline) return Rgb(122, 68, 16);
            int hd = Depth(BandageHoney, x, y);
            if (hd == 2 && (!BandageHoney(x - 1.5, y) || !BandageHoney(x, y - 1.5))) return Rgb(255, 228, 136); // Glanz an der oberen linken Kante
            if (hd == 2 && (!BandageHoney(x + 1.5, y) || !BandageHoney(x, y + 1.5))) return Rgb(190, 108, 22); // Schatten an der unteren rechten Kante
            double d = (x - 14) * 0.03 + (y - 9) * 0.045;
            return Rgb(232 - d * 28 + noise * 50, 160 - d * 34 + noise * 50, 34 + noise * 30);
        }

        if (onTail)
        {
            // loses Ende: Kante dunkel, in der Mitte hell, vorn auf dem Boden
            if (tail > TailHalf - 0.9 && (outline || BandageRollBody(x, y))) return Rgb(line.R, line.G, line.B);
            double k = 1.06 - tail / TailHalf * 0.20 + noise;
            // Saum: Zwirn in kurzen Stichen am Rand des Endes (beim Wachsverband kräftiger und braun)
            if (tail is > 0.9 and < 1.5 && (px + py) % 3 == 0) return kind switch { 0 => Rgb(178, 156, 114), 1 => Rgb(170, 136, 86), _ => Rgb(150, 108, 62) };
            if (kind == 2 && tail < 0.7 && (px * 3 + py) % 7 == 0) return BandageMul(cloth, 1.12); // Glanz
            if (BandageFrac((px + py * 0.5) / 3.0) < 0.2) k *= 0.90; // Fäden quer
            return BandageMul(cloth, k);
        }

        if (outline) return Rgb(line.R, line.G, line.B);

        double u = (x - RollX) / RollRx;
        if (InEllipse(x, y, RollX, RollTop, RollRx, RollRy))
        {
            // Oberseite: eine Spirale um ein dunkles Loch in der Mitte
            double dx = (x - RollX) / RollRx, dy = (y - RollTop) / RollRy, r = System.Math.Sqrt(dx * dx + dy * dy);
            double ang = System.Math.Atan2(dy, dx) / (2 * System.Math.PI);
            double hole = (x - RollX) * (x - RollX) / 5.0 + (y - RollTop - 0.2) * (y - RollTop - 0.2) / 0.9;
            if (hole < 1) return Rgb(70, 62, 52);
            if (hole < 2.1) return BandageMul(cloth, 0.62);
            double phase = BandageFrac(r * 3.1 + ang);
            double kt = 1.12 - r * 0.06 + noise - (phase < 0.36 ? 0.24 : 0);
            if (kind == 2 && dx is < -0.3 and > -0.62 && dy is < -0.3 and > -0.62) kt += 0.12; // Glanz
            return BandageMul(cloth, kt);
        }

        // Mantel: links hell, rechts dunkel, Lagen als gekrümmte Streifen
        double kb = 1.07 - 0.32 * System.Math.Pow((u + 1) / 2, 1.2) + noise;
        double sag = RollRy * System.Math.Sqrt(System.Math.Max(0, 1 - u * u));
        double h = y - RollTop - sag; // Höhe unter der Oberseite
        double wrap = BandageFrac(h / 3.0);
        if (wrap < 0.34) kb *= 0.80;
        else if (wrap > 0.88) kb *= 1.06;
        if (h < 1.1) kb *= 0.78; // Schatten unter dem Rand der Oberseite
        if (y > 24) kb *= 0.88; // Boden: dunkler
        if (kind == 2)
        {
            // Wachsglanz: ein heller Streifen links, ein schmaler rechts
            if (u is > -0.62 and < -0.48) kb += 0.14;
            else if (u is > 0.46 and < 0.54) kb += 0.06;
            // ein Zwirn um die Mitte; vorn ein Knoten mit zwei Enden
            if (h is >= 4.4 and < 5.9) return BandageMul(TwineColor, 0.78 + 0.32 * (1 - (u + 1) / 2) - (h > 5.2 ? 0.14 : 0));
            if (px is >= 12 and <= 14 && py is >= 18 and <= 20) return BandageMul(TwineColor, px == 12 || py == 18 ? 1.12 : 0.74);
            if ((px, py) is (12, 21) or (11, 22) or (14, 21) or (15, 22)) return BandageMul(TwineColor, 0.82);
        }
        if (honeyKind)
        {
            // honiggetränkt: der Stoff rings um den Honig ist goldbraun
            bool near = BandageHoney(x - 1.8, y) || BandageHoney(x + 1.8, y) || BandageHoney(x, y - 1.8) || BandageHoney(x, y + 1.8);
            if (near) return BandageMul((228, 176, 88), kb);
        }
        return BandageMul(cloth, kb);
    }

    // ---------------- Verbandskasten: Blechkasten mit Griff, Schließen und rotem Kreuz ----------------

    private static bool BandageKitHandle(double x, double y)
    {
        if (y > 8.2) return false;
        double dx = (x - 16) / 6.8, dy = (y - 8.2) / 5.2, d = dx * dx + dy * dy;
        return d <= 1 && d >= 0.50;
    }

    private static bool BandageKitBox(double x, double y) =>
        x is >= 3 and <= 29 && y is >= 11 and <= 29.2 && !(x < 4.2 && y > 28) && !(x > 27.8 && y > 28)
        || InPolygon(x, y, [5, 8, 27, 8, 29, 11, 3, 11]) || BandageKitHandle(x, y);

    /// <summary>Das rote Kreuz auf dem Schild: senkrechter Balken 4 breit, waagerechter 4 hoch.</summary>
    private static bool BandageKitCross(int px, int py) => px is >= 14 and <= 17 && py is >= 16 and <= 25 || px is >= 11 and <= 20 && py is >= 19 and <= 22;

    private static Texel BandageKit(int px, int py)
    {
        double x = px + 0.5, y = py + 0.5;
        if (!BandageKitBox(x, y)) return Clear;
        int depth = Depth(BandageKitBox, x, y);
        double noise = (Hashing.Unit(8821, px, py, 3) - 0.5) * 0.06;
        (int R, int G, int B) steel = (128, 138, 152);

        if (BandageKitHandle(x, y)) return depth == 1 ? BandageMul(steel, 0.52) : BandageMul(steel, 0.9 + (x < 16 ? 0.18 : -0.1) + noise);
        if (depth == 1) return BandageMul(steel, 0.52);
        if (y < 11) return BandageMul(steel, 1.30 - (x - 3) / 26 * 0.22 + noise); // Oberseite des Deckels

        // Schild mit rotem Kreuz (liegt über der Fuge)
        if (px is >= 9 and <= 22 && py is >= 12 and <= 28)
        {
            if (px is 9 or 22 || py is 12 or 28) return Rgb(104, 104, 110);
            if (BandageKitCross(px, py))
            {
                if (!BandageKitCross(px - 1, py) || !BandageKitCross(px, py - 1)) return Rgb(226, 74, 64); // Licht oben links
                if (!BandageKitCross(px + 1, py) || !BandageKitCross(px, py + 1)) return Rgb(142, 24, 26); // Schatten unten rechts
                return Rgb(194, 36, 36);
            }
            return Rgb(246 - (px - 10) * 3, 244 - (px - 10) * 3, 238 - (px - 10) * 3);
        }
        // Schließen: kleine Beschläge über der Fuge
        if (px is >= 5 and <= 7 && py is >= 14 and <= 19 || px is >= 24 and <= 26 && py is >= 14 and <= 19)
            return px is 5 or 24 || py is 14 ? Rgb(184, 156, 100) : Rgb(142, 112, 62);
        // Fuge zwischen Deckel und Kasten
        if (py == 16) return BandageMul(steel, 0.40);
        // Niete in den Ecken
        foreach (var (rx, ry) in new[] { (5, 12), (26, 12), (5, 27), (26, 27) })
        {
            if (px == rx && py == ry) return Rgb(214, 220, 228);
            if (px == rx + 1 && py == ry + 1) return BandageMul(steel, 0.5);
        }

        // Vorderseite: links hell, rechts dunkel; Deckel etwas heller als der Kasten
        double k = 1.05 - (x - 3) / 26 * 0.30 + noise + (y < 16.5 ? 0.08 : 0);
        if (py == 17) k += 0.14;
        if (px is 4 or 28) k *= 0.9; // Falz an den Seiten
        return BandageMul(steel, k);
    }

    // ---------------- Steriler Verband: weiß versiegelte Packung mit Rolle im Fenster ----------------

    private static bool BandagePacketBody(double x, double y) =>
        x is >= 5 and <= 27 && y is >= 3.5 and <= 28.5 && !(x < 6.2 && (y < 4.7 || y > 27.3)) && !(x > 25.8 && (y < 4.7 || y > 27.3));

    /// <summary>Das blaugrüne Kreuz rechts neben dem Fenster: Balken 2 breit.</summary>
    private static bool BandagePacketCross(int px, int py) => px is >= 21 and <= 22 && py is >= 13 and <= 18 || px is >= 19 and <= 24 && py is >= 15 and <= 16;

    private static Texel BandagePacket(int px, int py)
    {
        double x = px + 0.5, y = py + 0.5;
        if (!BandagePacketBody(x, y)) return Clear;
        int depth = Depth(BandagePacketBody, x, y);
        double noise = (Hashing.Unit(8831, px, py, 3) - 0.5) * 0.04;
        if (depth == 1) return BandageMul((150, 160, 176), 0.80);

        // Siegelnähte oben und unten: Riffeln
        if (y < 8.3 || y > 23.7)
        {
            double k = px % 2 == 0 ? 0.99 : 0.82;
            if (y < 5.6 || y > 26.4) k -= 0.04;
            return BandageMul((232, 236, 244), k + noise);
        }
        // blaugrüne Linie an beiden Nähten
        if (py is 8 or 23) return Rgb(52, 154, 156);

        // Fenster: die Rolle, von der Stirnseite gesehen
        double dx = x - 12.6, dy = y - 15.8, r = System.Math.Sqrt(dx * dx + dy * dy);
        if (r <= 5.6)
        {
            if (r > 4.6) return Rgb(166, 176, 190); // Rand des Fensters
            if (r < 1.3) return Rgb(110, 104, 96);
            double phase = BandageFrac(r * 0.9 + System.Math.Atan2(dy, dx) / (2 * System.Math.PI));
            return BandageMul((236, 230, 212), 1.0 - (dx + dy) * 0.012 - (phase < 0.35 ? 0.16 : 0) + noise);
        }
        if (BandagePacketCross(px, py))
            return !BandagePacketCross(px - 1, py) || !BandagePacketCross(px, py - 1) ? Rgb(76, 184, 184) : Rgb(40, 138, 142);

        // Folie: links hell, rechts bläulich im Schatten; ein Lichtstreifen
        double kf = 1.0 - (x - 5) / 22 * 0.12 + noise;
        if (px is 7 && py is >= 10 and <= 21) kf += 0.04;
        return BandageMul((246, 248, 252), kf);
    }
}
