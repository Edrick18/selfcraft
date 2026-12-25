using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Die Symbole des Leders (Rüstungs-Baukasten, Schritt 3), in voller Feinheit (32 × 32): das gegerbte Leder als gefaltetes hellbraunes
/// Stück, die Gerbbrühe (Tropfen und Holzeimer, 16er-Zeichnung) und die acht Lederteile. Leder sieht aus wie Leder: kastanienbraun mit
/// Narbung (kleine Zellen, dunkle Fugen), schwarzbraunem Umriss, heller Naht am Rand, Riemen mit Kupfernieten und Schnallen und
/// gekreuzter Schnürung aus hellem Zwirn. So heben sich die Teile von den glatten, kühlen Metallbauarten und vom Fellpolster ab. Jede
/// Stelle hat ihr eigenes Merkmal: die Haube Ohrenklappen mit Kinnbändern, der Harnisch Schulterriemen und Seitenschnürung, die
/// Schultern Riemen mit Schnalle, die Ärmel Schnürung außen, die Stulpen zwei Schnallenriemen, der Schurz Streifen an einem Gürtel,
/// das Kniestück eine Nahtscheibe mit Niet und die Waden Schnürung vorn.
/// </summary>
public static partial class TextureAtlas
{
    private static readonly (int R, int G, int B) HardLeather = (138, 80, 42), StrapLeather = (92, 52, 28), LeatherLine = (40, 24, 14),
        LeatherThread = (214, 186, 132), LeatherLight = (208, 154, 96);

    // ---------------- Dispatch ----------------

    /// <summary>16er-Zeichnung von Gerbbrühe (Tropfen) und Eimer damit, sonst null.</summary>
    private static Texel? TanCoarse(int tile, int x, int y)
    {
        if (tile != BlockRegistry.TileTanLiquid && tile != BlockRegistry.TileBucketTan) return null;
        double n = Hashing.Unit(tile * 7919, x, y, 1) * 2 - 1;
        if (tile == BlockRegistry.TileBucketTan) return WoodenBucket(x, y, n, Shade(118, 56, 20, n * 6));
        double dx = (x + 0.5 - 8) / 4.5, dy = (y + 0.5 - 10) / 4.5;
        bool drop = dx * dx + dy * dy <= 1 || y >= 3 && y < 10 && System.Math.Abs(x + 0.5 - 8) <= (y - 3) * 0.6;
        return drop ? Shade(138, 68, 24, n * 8 - dy * 14) : Clear;
    }

    // ---------------- Hilfen ----------------

    /// <summary>
    /// Narbung: kleine Zellen von etwa vier Punkten, jede mit eigener Helligkeit und einer Kuppe, dazwischen dunkle Fugen. Die Farbe
    /// ist die Grundfarbe, <paramref name="light"/> der Lichtfall des Teils.
    /// </summary>
    private static Texel LeatherGrain((int R, int G, int B) basis, int px, int py, double light, int cell = 4)
    {
        var (d1, d2, id, _, _) = Cells(8801, px + 0.5, py + 0.5, cell);
        double tone = light + (Hashing.Unit(8802, id, 0, 3) - 0.5) * 18;
        if (d2 - d1 < 0.5) tone -= 30;   // die Fuge zwischen zwei Narben
        else if (d1 < 0.8) tone += 9;    // die Kuppe einer Narbe
        return Rgb(basis.R + tone, basis.G + tone * 0.85, basis.B + tone * 0.7);
    }

    /// <summary>Ein Riemen aus dunklerem Leder; <paramref name="tone"/> hellt oder dunkelt ihn ab (Kanten).</summary>
    private static Texel Strap(int px, int py, double tone = 0)
    {
        double n = Hashing.Unit(8811, px, py, 4) * 2 - 1;
        return Rgb(StrapLeather.R + tone + n * 5, StrapLeather.G + tone * 0.85 + n * 4, StrapLeather.B + tone * 0.7 + n * 3);
    }

    /// <summary>Heller Zwirn (Naht, Schnürung), etwas wechselnd.</summary>
    private static Texel Thread(int px, int py)
    {
        double n = Hashing.Unit(8812, px, py, 5) * 2 - 1;
        return Rgb(LeatherThread.R + n * 7, LeatherThread.G + n * 7, LeatherThread.B + n * 8);
    }

    /// <summary>Beschlag (Niet, Schnalle) aus Bronze, mit etwas Glanz oben links: golden, damit er sich vom braunen Leder abhebt.</summary>
    private static Texel Copper(double tone)
    {
        var c = MetalColor(Metal.Bronze);
        return Rgb(c.R + tone, c.G + tone, c.B + tone);
    }

    /// <summary>
    /// Schnürung in einem Streifen: dunkler Grund, darauf zwei gekreuzte Zwirnstücke je <paramref name="step"/> Punkte Länge.
    /// <paramref name="across"/> ist der Abstand vom Streifenrand (0 bis <paramref name="width"/>), <paramref name="along"/> die Strecke längs.
    /// </summary>
    private static Texel Lacing(int px, int py, double across, double along, double width, double step = 3.2)
    {
        double f = along - System.Math.Floor(along / step) * step;
        double d1 = f - across * (step / width), d2 = f - (width - across) * (step / width);
        if (System.Math.Abs(d1) < 0.55 || System.Math.Abs(d2) < 0.55) return Thread(px, py);
        return across < 0.5 || across > width - 0.5 ? Rgb(34, 20, 13) : Rgb(70, 42, 26);
    }

    /// <summary>Schnalle: ein Kupferrahmen um ein Loch, in dem der Riemen zu sehen ist.</summary>
    private static Texel? Buckle(int px, int py, double cx, double cy, double halfW, double halfH, Texel inside)
    {
        double x = px + 0.5 - cx, y = py + 0.5 - cy;
        if (System.Math.Abs(x) > halfW || System.Math.Abs(y) > halfH) return null;
        bool frame = System.Math.Abs(x) > halfW - 1 || System.Math.Abs(y) > halfH - 1;
        if (!frame) return inside;
        return Copper((x + y) * -9 + (System.Math.Abs(y) > halfH - 1 && y < 0 ? 22 : 0));
    }

    // ---------------- Umrisse ----------------

    /// <summary>Gehört der Punkt zum Teil? Haube und Schurz haben eigene Umrisse, die anderen Stellen die der Platte.</summary>
    private static bool LeatherIn(ArmorSpot spot, double x, double y)
    {
        double m = x > 16 ? 32 - x : x;
        switch (spot)
        {
            case ArmorSpot.Helm:
                // Kappe, Stirnband, Ohrenklappen und der dunkle Raum zwischen ihnen
                return y < 14.5 && InEllipse(x, y, 16, 14.5, 11, 11.5)
                       || y is >= 13.5 and < 16.8 && m >= 4.6
                       || y >= 15 && InEllipse(m, y, 7.8, 21.5, 3.5, 6.8)
                       || y >= 16.8 && InEllipse(x, y, 16, 16.8, 6.4, 7.8)
                       || LeatherTie(m, y);
            case ArmorSpot.Thighs:
                // ein Gürtel und daran hängend Streifen
                if (y is >= 2.5 and < 6.5) return m >= 3;
                return LeatherStrip(m, y) >= 0;
            default:
                return SpotShape(spot, ArmorLayer.Outer, x, y) is not null;
        }
    }

    /// <summary>Kinnbänder: ein Zwirn von jeder Klappe nach unten.</summary>
    private static bool LeatherTie(double m, double y) => y >= 27 && System.Math.Abs(m - (7.8 + (y - 27) * 0.4)) < 0.7 && y < 31.5;

    /// <summary>
    /// Die Streifen des Schurzes: unter dem Gürtel bis y = 10 ein durchgehendes Stück, darunter schmale Streifen mit Fugen, unten
    /// rund und verschieden lang. Gibt den Abstand zur Unterkante (≥ 0 innen), sonst −1.
    /// </summary>
    private static double LeatherStrip(double m, double y)
    {
        if (y < 6.5 || m < 2.4 || m > 14.8) return -1;
        if (y < 10.5) return 1;
        double s = m - 2.4, k = System.Math.Floor(s / StripPeriod), u = s - k * StripPeriod;
        if (u > StripWidth || k > 2) return -1;
        double bottom = StripLength[(int)k] - (u - StripWidth / 2) * (u - StripWidth / 2) * 0.6;
        return y < bottom ? bottom - y : -1;
    }

    private const double StripPeriod = 4.15, StripWidth = 3.15;
    private static readonly double[] StripLength = [29, 25.5, 28];

    /// <summary>Ein Streifen des Schurzes: Kanten dunkler, in der Mitte ein Lichtstreif, unten ein dunkler Saum, oben der Schatten des Bandes.</summary>
    private static Texel LeatherSkirtTexel(int px, int py, double x, double y)
    {
        double m = x > 16 ? 32 - x : x, s = m - 2.4, k = System.Math.Floor(s / StripPeriod), u = s - k * StripPeriod;
        double bottom = LeatherStrip(m, y);
        double light = (16 - y) * 0.6 - (x - 16) * 0.4;
        if (bottom < 1.0) return Rgb(LeatherLine.R + 4, LeatherLine.G + 3, LeatherLine.B + 2);
        if (y < 11.5) return LeatherGrain(HardLeather, px, py, light - 36);
        double tone = light + (u < 0.7 ? -20 : u > StripWidth - 0.8 ? -26 : u is > 1.0 and < 2.0 ? 10 : 0);
        return LeatherGrain(HardLeather, px, py, tone);
    }

    // ---------------- Die acht Teile ----------------

    private static Texel LeatherPartTexel(ArmorSpot spot, int px, int py)
    {
        double x = px + 0.5, y = py + 0.5;
        if (!LeatherIn(spot, x, y)) return Clear;
        if (spot == ArmorSpot.Thighs && y >= 10.5) return LeatherSkirtTexel(px, py, x, y);
        bool In(double a, double b) => LeatherIn(spot, a, b);
        int depth = Depth(In, x, y);
        double light = (16 - y) * 0.75 - (x - 16) * 0.5;
        if (depth == 1)
        {
            double n = Hashing.Unit(8813, px, py, 6) * 8 - 4;
            return Rgb(LeatherLine.R + n + light * 0.2, LeatherLine.G + n + light * 0.2, LeatherLine.B + n);
        }
        if (LeatherDetail(spot, px, py, x, y, depth, light) is { } detail) return detail;
        if (depth == 2) return LeatherGrain(HardLeather, px, py, light + 12);                 // der leicht aufgeworfene Rand
        // die Naht am Rand: Stiche und Lücken, nur wo das Stück breit genug ist (sonst läge sie mitten im schmalen Teil)
        bool wide = (In(x - 4, y) || In(x + 4, y)) && (In(x, y - 4) || In(x, y + 4));
        if (depth == 3 && wide && (px + py) % 4 < 2) return Thread(px, py);
        return LeatherGrain(HardLeather, px, py, light);
    }

    /// <summary>Was die Stelle von den anderen unterscheidet; null: einfach Leder.</summary>
    private static Texel? LeatherDetail(ArmorSpot spot, int px, int py, double x, double y, int depth, double light)
    {
        double m = x > 16 ? 32 - x : x;
        int mx = x > 16 ? 31 - px : px; // gespiegelt für Niete
        var copper = MetalColor(Metal.Bronze);
        switch (spot)
        {
            case ArmorSpot.Helm:
            {
                bool dome = y < 14.5 && InEllipse(x, y, 16, 14.5, 11, 11.5), band = y is >= 13.5 and < 16.8 && m >= 4.6;
                bool flap = y >= 15 && InEllipse(m, y, 7.8, 21.5, 3.5, 6.8);
                if (LeatherTie(m, y) && !flap && !band) return (px + py) % 3 == 0 ? Rgb(150, 112, 70) : Thread(px, py);
                if (band)
                {
                    foreach (int rx in new[] { 6, 10, 14 })
                        if (Rivet(copper, mx, py, rx, 14) is { } nail) return nail;
                    return Strap(px, py, y < 14.5 ? 20 : y > 16 ? -30 : 0);
                }
                if (!dome && !flap) // Raum zwischen den Klappen: dunkel, oben vom Band beschattet
                    return Rgb(46 + (y - 17) * 1.4, 28 + (y - 17), 18 + (y - 17) * 0.7);
                if (flap && Seg(mx, py, 7.8, 26, 7.8, 26) < 0.9 && y > 24.5) return Rgb(30, 18, 12); // Öse für das Kinnband
                if (dome && (px is 15 or 16) && y is > 3 and < 13) return px == 15 ? Rgb(66, 40, 24) : (py % 3 != 0 ? Thread(px, py) : null); // Mittelnaht
                return null;
            }
            case ArmorSpot.Chest:
            {
                // Schulterriemen mit Niet
                if (y < 11 && m is >= 10.8 and < 13.9)
                {
                    if (Rivet(copper, mx, py, 11, 8) is { } nail) return nail;
                    return Strap(px, py, m < 11.5 ? -22 : m > 13.2 ? 18 : 0);
                }
                // Seitenschnürung: die Schalen vorn und hinten sind seitlich zusammengeschnürt
                double edge = y < 22 ? 8 : 8 - (y - 22) * 0.357;
                if (y is >= 13.5 and < 28 && m >= edge + 0.6 && m < edge + 3.2)
                    return Lacing(px, py, m - edge - 0.6, y - 13.5, 2.6);
                if (y is > 8 and < 22 && depth > 2 && System.Math.Abs(x - 16) < 1) return x < 16 ? Rgb(172, 118, 70) : Rgb(88, 52, 30); // Brustgrat
                if (depth > 2 && y is >= 21.2 and < 22.3 && m > 10.5) return Rgb(80, 48, 28); // Rippe in Taillenhöhe
                if (py == 26 && px % 3 != 0 && depth > 2) return Thread(px, py); // Saumnaht
                return null;
            }
            case ArmorSpot.Shoulders:
            {
                // Riemen über die Kuppel, mit Schnalle; Fugen zwischen den Folgen
                if (m is >= 7.2 and < 9.8 && y is >= 7 and < 25)
                {
                    if (Buckle(px, py, m > 0 && x < 16 ? 8.5 : 23.5, 15, 2.1, 2.6, Strap(px, py, -14)) is { } buckle) return buckle;
                    return Strap(px, py, m < 7.9 ? -22 : m > 9.1 ? 18 : 0);
                }
                if (y is >= 20 and < 21) return Rgb(52, 31, 18);
                if (y is >= 21 and < 22) return LeatherGrain(HardLeather, px, py, light + 26);
                if (y is >= 23.5 and < 24.5) return Rgb(52, 31, 18);
                if (Rivet(copper, mx, py, 3, 21) is { } stud) return stud;
                return null;
            }
            case ArmorSpot.UpperArms:
            {
                // Schnürung an der Außenseite, ein Riemen oben mit Niet
                if (y is >= 6.5 and < 10)
                {
                    if (Rivet(copper, mx, py, 8, 7) is { } nail) return nail;
                    return Strap(px, py, y < 7.4 ? 20 : y > 9 ? -30 : 0);
                }
                if (y is >= 11.5 and < 24.5 && m >= 5.4 && m < 7.9) return Lacing(px, py, m - 5.4, y - 11.5, 2.5);
                return null;
            }
            case ArmorSpot.Forearms:
            {
                // zwei Schnallenriemen quer über die Stulpe
                double centre = 7 + (y - 4) * 0.19;
                foreach (double top in new[] { 9.5, 17.5 })
                    if (y >= top && y < top + 2.8)
                    {
                        if (Buckle(px, py, x < 16 ? centre + 1.2 : 32 - centre - 1.2, top + 1.4, 1.8, 1.9, Strap(px, py, -14)) is { } buckle) return buckle;
                        return Strap(px, py, y < top + 0.9 ? 20 : y > top + 1.9 ? -30 : 0);
                    }
                return null;
            }
            case ArmorSpot.Thighs:
            {
                if (y < 6.5) return LeatherBelt(px, py, y);
                // am Band unter dem Gürtel hält je ein Niet die Streifen
                foreach (int k in new[] { 0, 1, 2 })
                    if (Rivet(copper, mx, py, (int)(2.4 + k * StripPeriod + 0.6), 8) is { } nail) return nail;
                return null;
            }
            case ArmorSpot.Knees:
            {
                if (m > 15.2) return y is >= 15 and < 17.5 ? Strap(px, py, y < 15.9 ? 20 : y > 16.6 ? -30 : 0) : null;
                double dx = m - 9, dy = y - 16, d = System.Math.Sqrt(dx * dx + dy * dy);
                if (d < 2.1) return Copper(34 - (dx + dy) * 14);                    // Nietknopf in der Mitte
                if (d is >= 2.1 and < 3.0) return Rgb(44, 26, 16);
                if (d is >= 4.4 and < 5.5 && (int)(System.Math.Atan2(dy, dx) * 5) % 2 == 0) return Thread(px, py); // Ringnaht
                if (y is >= 15 and < 17.5 && m >= 12 || m < 4 && y is >= 15 and < 17.5) return Strap(px, py, y < 15.9 ? 20 : y > 16.6 ? -30 : 0);
                return null;
            }
            default:
            {
                // Waden: oben und unten eine Manschette, dazwischen vorn geschnürt
                if (y is >= 2.5 and < 6)
                {
                    if (Rivet(copper, mx, py, 6, 3) is { } nail) return nail;
                    return Strap(px, py, y < 3.4 ? 20 : y > 5 ? -30 : 0);
                }
                if (y is >= 6.5 and < 24.5 && System.Math.Abs(m - 8.75) < 1.4) return Lacing(px, py, m - 8.75 + 1.4, y - 6.5, 2.8);
                if (y is >= 25.5 and < 28.5 && depth > 1) return Strap(px, py, y < 26.4 ? 20 : y > 27.5 ? -30 : 0);
                return null;
            }
        }
    }

    /// <summary>Gürtel des Schurzes: ein Riemen mit Kupferschnalle.</summary>
    private static Texel LeatherBelt(int px, int py, double y)
    {
        if (Buckle(px, py, 16, 4.5, 2.3, 1.9, Strap(px, py, -14)) is { } buckle) return buckle;
        return Strap(px, py, y < 3.5 ? 22 : y > 5.5 ? -32 : 0);
    }

    // ---------------- Das Leder als Gegenstand ----------------

    /// <summary>
    /// Leder: ein hellbraunes Stück, an der oberen rechten Ecke umgeschlagen, sodass dort die hellere Fleischseite zu sehen ist. Weicher
    /// als das gehärtete Leder der Rüstung, ohne Naht, mit großer Narbung.
    /// </summary>
    private static Texel LeatherItemTexel(int px, int py)
    {
        double x = px + 0.5, y = py + 0.5;
        const double p1x = 14, p1y = 4.5, p2x = 28, p2y = 19, rx = 15, ry = 18.6;
        double[] sheet = [4, 8, 9, 5.5, 14, 4.5, 22, 4.8, 28.5, 5.5, 28, 14, 28.5, 22, 26, 27, 16, 28.5, 8, 27.5, 5, 24, 5.5, 16];
        double Side(double a, double b) => (a - p1x) * (p2y - p1y) - (b - p1y) * (p2x - p1x);
        bool Body(double a, double b) => InPolygon(a, b, sheet) && Side(a, b) <= 0;
        double[] flap = [p1x, p1y, p2x, p2y, rx, ry];
        bool Flap(double a, double b) => InPolygon(a, b, flap);
        bool onFlap = Flap(x, y);
        if (!Body(x, y) && !onFlap) return Clear;
        if (onFlap)
        {
            int d = Depth(Flap, x, y);
            if (d == 1) return Rgb(120, 78, 44);
            // Fleischseite: heller, feiner genarbt; am Bruch ein Lichtsaum
            double edge = System.Math.Abs(Side(x, y)) / System.Math.Sqrt((p2x - p1x) * (p2x - p1x) + (p2y - p1y) * (p2y - p1y));
            return LeatherGrain((228, 182, 126), px, py, 6 - (x - 16) * 0.5 + (edge < 2.2 ? 22 : 0), 8);
        }
        int depth = Depth(Body, x, y);
        double light = (16 - y) * 0.8 - (x - 16) * 0.55;
        if (depth == 1) return Rgb(96, 58, 30);
        double nearFlap = DistanceToFlap(x, y, flap);
        double shade = nearFlap < 1.6 ? -30 : 0; // Schatten unter der umgeschlagenen Ecke
        return LeatherGrain(LeatherLight, px, py, light + shade, 4);
    }

    private static double DistanceToFlap(double x, double y, double[] tri)
    {
        double best = double.MaxValue;
        for (int i = 0; i < tri.Length; i += 2)
        {
            int j = (i + 2) % tri.Length;
            double dx = tri[j] - tri[i], dy = tri[j + 1] - tri[i + 1], len2 = dx * dx + dy * dy;
            double t = System.Math.Clamp(((x - tri[i]) * dx + (y - tri[i + 1]) * dy) / len2, 0, 1);
            double ex = tri[i] + t * dx - x, ey = tri[i + 1] + t * dy - y;
            best = System.Math.Min(best, System.Math.Sqrt(ex * ex + ey * ey));
        }
        return best;
    }
}
