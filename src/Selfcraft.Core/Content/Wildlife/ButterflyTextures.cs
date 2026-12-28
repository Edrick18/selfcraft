using Selfcraft.Core.Entities;

namespace Selfcraft.Core.Content;

/// <summary>
/// Kacheln der Schmetterlinge und des Keschers, selbst gemalt (32 × 32). Ein Falter ist von oben gesehen: Kopf oben, die linke Hälfte der Kachel der linke
/// Flügel, die rechte der rechte. Durchsichtig ist, was nicht zum Tier gehört. Fühler sind nicht gemalt: Sie stehen am Körper (<c>Models.Butterflies.cs</c>).
/// </summary>
public static class ButterflyTextures
{
    /// <summary>
    /// Nach den Faltern: Netz, Stiel und Kupferreif des Keschers, der dunkle Leib eines Falters, die Griffwicklung, der pelzige Leib der zwei Spinner
    /// und das Bild des Keschers im Fach.
    /// </summary>
    public const int Mesh = 0, Handle = 1, Hoop = 2, Body = 3, Grip = 4, MothFur = 5, TigerFur = 6, NetIcon = 7, Extra = 8;

    public static int Count => Butterflies.All.Length + Extra;

    public static (byte R, byte G, byte B, byte A) Texel(int index, int x, int y)
    {
        if (index < Butterflies.All.Length) return Butterfly(Butterflies.All[index], index, x, y);
        return (index - Butterflies.All.Length) switch
        {
            // Netz: feine Maschen aus Leinengarn mit Knoten an den Kreuzungen, dazwischen durchsichtig
            Mesh => x % 4 == 0 && y % 4 == 0 ? Shade(0xF4ECD6, 0.95 + 0.1 * Noise(x, y, 1), 255) : x % 4 == 0 || y % 4 == 0 ? Shade(0xD2C7A8, 0.85 + 0.25 * Noise(x, y, 1), 255) : default,
            // Stiel: gemasertes Holz mit einzelnen dunklen Jahresringen
            Handle => Shade(0x8A6236, (x % 5 == 0 ? 0.74 : x % 5 == 2 ? 1.08 : 1) * (0.86 + 0.26 * Noise(x, y / 5, 2)), 255),
            // Reif: gehämmertes Kupfer mit Glanzstellen
            Hoop => Shade(0xB86A3C, x % 8 is 2 ? 1.34 : Noise(x / 2, y / 2, 3) > 0.8 ? 1.16 : 0.82 + 0.26 * Noise(x, y, 3), 255),
            // Leib: dunkle Ringe und feine helle Härchen
            Body => Noise(x, y, 9) > 0.86 ? Shade(0x6E5B48, 1, 255) : Shade(0x2A201A, (y % 3 == 0 ? 1.5 : 1) * (0.8 + 0.4 * Noise(x, y, 4)), 255),
            // Griff: schräg gewickelte Lederstreifen
            Grip => Shade(0x5E3D24, ((x + y * 2) % 7 == 0 ? 0.55 : (x + y * 2) % 7 == 1 ? 1.25 : 1) * (0.88 + 0.22 * Noise(x, y, 5)), 255),
            // Atlasspinner: rotbrauner Pelz mit hellen Ringen
            MothFur => y % 5 == 0 ? Shade(0xEADCBC, 0.9 + 0.2 * Noise(x, y, 6), 255) : Shade(0x9C4E28, 0.78 + 0.44 * Noise(x, y, 6), 255),
            // Brauner Bär: oranger Hinterleib mit dunklen Flecken
            TigerFur => y % 4 == 1 && x % 4 < 2 ? Shade(0x2A2140, 0.85 + 0.3 * Noise(x, y, 8), 255) : Shade(0xD8481E, 0.82 + 0.36 * Noise(x, y, 8), 255),
            _ => Net(x, y),
        };
    }

    /// <summary>
    /// Der Kescher im Fach, schräg wie die Werkzeugbilder: Stiel von unten links mit Lederwicklung und Kupferhülse, oben rechts der Kupferreif, aus dem
    /// der Netzbeutel nach unten hängt. Selbst gemalt, weil ein Bild aus dem Körper die Lücken zwischen den Maschen schwarz füllte.
    /// </summary>
    private static (byte, byte, byte, byte) Net(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        // Stiel: t läuft vom Knauf (0) zum Reif (1), side ist der Abstand zur Mittellinie (negativ: oben links, im Licht)
        const double Ax = 3, Ay = 29, Bx = 16, By = 16;
        double dx = Bx - Ax, dy = By - Ay, len2 = dx * dx + dy * dy;
        double t = ((px - Ax) * dx + (py - Ay) * dy) / len2, side = ((px - Ax) * -dy + (py - Ay) * dx) / System.Math.Sqrt(len2);
        double wide = t < 0.1 || t is > 0.84 and <= 1.02 ? 2.1 : 1.45;
        if (t is >= -0.04 and <= 1.02 && System.Math.Abs(side) < wide)
        {
            int color = t > 0.84 ? 0xB86A3C : t is > 0.14 and < 0.46 ? 0x5E3D24 : 0x8A6236;
            double light = side < -0.5 ? 1.25 : side > 0.6 ? 0.68 : 1;
            if (t is > 0.14 and < 0.46 && (x + y * 3) % 5 == 0) light *= 0.6;
            return Shade(color, light, 255);
        }
        // Reif: ein leicht liegendes Oval
        const double Cx = 20.5, Cy = 11, Rx = 9.6, Ry = 8.8;
        double d = System.Math.Sqrt((px - Cx) * (px - Cx) / (Rx * Rx) + (py - Cy) * (py - Cy) / (Ry * Ry));
        if (d is > 0.8 and <= 1.02) return Shade(0xB86A3C, px - Cx + (py - Cy) < -4 ? 1.35 : px - Cx + (py - Cy) > 5 ? 0.7 : 1.02, 255);
        // Beutel: vom Reif nach unten rechts zum runden Zipfel
        bool inHoop = d <= 0.8, bag = inHoop || InBag(px, py);
        if (!bag) return default;
        bool rim = !inHoop && !(InBag(px - 1.1, py) && InBag(px + 1.1, py) && InBag(px, py + 1.1));
        if (rim) return Shade(0xD2C7A8, 0.95, 255);
        if ((x + y) % 4 == 0 || (x - y + 32) % 4 == 0) return Shade(0xEDE4CB, inHoop ? 0.82 : 1, 255);
        return default;

        static bool InBag(double x, double y)
        {
            // Trapez unter dem Reif, nach unten schmaler, und der runde Zipfel
            if ((x - 25.5) * (x - 25.5) + (y - 26) * (y - 26) < 12) return true;
            if (y < 11 || y > 26) return false;
            double s = (y - 11) / 15, left = 12.5 + 10 * s * s, right = 30 - 1.2 * s;
            return x >= left && x <= right;
        }
    }

    private static (byte, byte, byte, byte) Butterfly(ButterflySpecies s, int seed, int x, int y)
    {
        // auf die linke Hälfte spiegeln; u wächst vom Leib nach außen
        int u = x < 16 ? 15 - x : x - 16;
        double px = u + 0.5, py = y + 0.5;
        // Leib und Kopf (unter dem Körper, damit am Ansatz der Flügel keine Lücke bleibt)
        if (u == 0 && y is >= 7 and <= 25) return Shade(0x241B16, y % 3 == 0 ? 1.35 : 1, 255);
        if (u == 1 && y is >= 9 and <= 14) return Shade(0x2E231C, 1, 255);

        // in der Reihe, wo sich die Flügel treffen, gilt der hintere, sobald der vordere nicht reicht: sonst klafft am Leib ein Schlitz
        bool fore = y < 16 || y == 16 && Inside(Fore, px, py) > 0;
        double edge = fore ? Inside(Fore, px, py) : Inside(Hind, px, py);
        if (s.Tail && !fore && Inside(TailShape, px, py) > 0) edge = System.Math.Max(edge, Inside(TailShape, px, py) + 0.2);
        if (edge <= 0) return default;

        int wing = fore ? s.Fore : s.Hind;
        int color = wing;
        double light = 0.92 + 0.16 * Noise(x, y, seed + 7);
        // vom Leib gehen feine Adern aus
        double angle = System.Math.Atan2(py - (fore ? 13 : 18), px);
        bool vein = System.Math.Abs(System.Math.Sin(angle * 7)) < 0.2 && px > 2;

        switch (s.Pattern)
        {
            case WingPattern.Plain:
                if (edge < 1) color = s.Rim;
                if (!fore && px < 9 && System.Math.Abs(py - 21) < 1) color = s.Mark;
                break;
            case WingPattern.Dot:
                if (edge < 1) color = s.Rim;
                if (Near(px, py, fore ? 7.5 : 6.5, fore ? 10.5 : 21, 1.6)) color = s.Mark;
                break;
            case WingPattern.Tips:
                if (edge < 1) color = s.Rim;
                if (fore && px + (16 - py) > 15) color = s.Mark;
                if (Near(px, py, 7, 11, 1.3)) color = fore ? s.Rim : color;
                break;
            case WingPattern.Border:
                if (edge < 2.6) color = s.Rim;
                if (edge is > 0.7 and < 2 && (x + y * 2) % 5 == 0) color = s.Mark;
                if (fore && py < 9 && u % 4 is 1 && edge >= 2) color = s.Rim;
                break;
            case WingPattern.Band:
                if (edge < 1.2) color = s.Rim;
                double band = fore ? px * 0.75 + py * 0.66 : px * 0.8 - py * 0.6 + 22;
                if (band is > 13.5 and < 16.5 && edge >= 1) color = s.Mark;
                if (fore && edge >= 1 && px > 9 && py < 9 && (x + y) % 3 == 0) color = 0xF0EEE6;
                break;
            case WingPattern.Eyes:
                if (edge < 1.2) color = s.Rim;
                double cx = fore ? 9.5 : 7, cy = fore ? 9 : 22.5, r = System.Math.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy));
                if (r < 3.1) color = r < 1.2 ? 0x141012 : r < 2.3 ? s.Mark : s.Rim;
                if (r is >= 1.2 and < 1.8 && px < cx && py < cy) color = 0xF2F0EA;
                break;
            case WingPattern.Spots:
                if (edge < 1.3) color = s.Rim;
                if (Noise(u / 2, y / 2, seed + 11) > 0.74 && edge >= 1.3) color = s.Mark;
                break;
            case WingPattern.Marbled:
                if (edge < 1) color = s.Rim;
                else if (Noise(u / 3, y / 2, seed + 13) + 0.5 * Noise(u, y, seed + 14) > 0.95) color = s.Mark;
                if (!fore && s.Fore != s.Hind && edge >= 1 && (Near(px, py, 6, 20, 1.6) || Near(px, py, 9, 23.5, 1.4))) color = s.Rim;
                break;
            case WingPattern.Veined:
                if (vein || edge < 1.6) color = edge < 1.6 ? s.Rim : s.Mark;
                if (edge < 1.6 && edge > 0.4 && (x + y) % 3 == 0 && s.Rim != s.Mark) color = 0xF0EEE6;
                if (!fore && s.Tail && Near(px, py, 3.5, 23, 1.4)) color = 0xC8382A;
                if (!fore && s.Tail && edge is > 1.6 and < 3.4 && py > 21) color = 0x4A6CC0;
                break;
            default: // Fenster
                if (edge < 1.3) color = s.Rim;
                if (vein && edge >= 1.3) color = s.Rim;
                if (Near(px, py, fore ? 7 : 6, fore ? 11 : 21, 2.2)) color = Near(px, py, fore ? 7 : 6, fore ? 11 : 21, 1.5) ? s.Mark : 0x181210;
                if (fore && Near(px, py, 11, 7.5, 1.1)) color = s.Mark;
                break;
        }
        if (vein && s.Pattern != WingPattern.Veined && edge >= 1.2 && color == wing) light *= 0.76;
        // Schuppenstaub: zum Leib hin dunkel, nach außen heller, mit einzelnen glänzenden Schuppen
        double out_ = System.Math.Min(1, System.Math.Sqrt(px * px + (py - 16) * (py - 16)) / 14);
        light *= 0.9 + 0.18 * out_;
        if (color == wing && Noise(x, y, seed + 31) > 0.87) light *= 1.18;
        if (px < 2.5) light *= 0.75; // zum Leib hin dunkler
        // Saum: kurze helle Fransen ganz außen; an dunklen Flügeln fast durchgehend, sonst verschwände ihr Umriss im dunklen Fach
        bool dark = 0.3 * (color >> 16 & 255) + 0.59 * (color >> 8 & 255) + 0.11 * (color & 255) < 56;
        if (edge < 0.75 && (dark ? (x + y) % 4 != 0 : (x * 2 + y) % 3 == 0)) return Shade(Blend(color, 0xF4EEDC, dark ? 0.45 : 0.55), light, 255);
        return Shade(color, light, 255);
    }

    private static int Blend(int a, int b, double t)
    {
        int Part(int shift) => (int)((a >> shift & 255) * (1 - t) + (b >> shift & 255) * t);
        return Part(16) << 16 | Part(8) << 8 | Part(0);
    }

    // Umrisse eines linken Flügels als Vielecke (u vom Leib nach außen, y von oben)
    private static readonly (double U, double Y)[] Fore = [(0, 10), (6, 5.5), (12.5, 3.5), (15.5, 5), (14.5, 9), (11.5, 14), (7, 17), (0, 16)];
    private static readonly (double U, double Y)[] Hind = [(0, 16), (6, 16.5), (11, 19), (11.5, 23), (8.5, 27.5), (4.5, 28), (1.5, 24), (0, 21)];
    private static readonly (double U, double Y)[] TailShape = [(5, 25), (8.5, 26), (9, 31.5), (7.2, 31.8)];

    /// <summary>Wie weit (Bildpunkte) der Punkt im Vieleck liegt: Abstand zur nächsten Kante; 0 und darunter außerhalb.</summary>
    private static double Inside((double U, double Y)[] shape, double x, double y)
    {
        bool inside = false;
        double nearest = double.MaxValue;
        for (int i = 0, j = shape.Length - 1; i < shape.Length; j = i++)
        {
            var (ax, ay) = shape[j];
            var (bx, by) = shape[i];
            if (ay > y != by > y && x < ax + (bx - ax) * (y - ay) / (by - ay)) inside = !inside;
            if (ax == 0 && bx == 0) continue; // die Naht am Leib ist kein Rand
            double dx = bx - ax, dy = by - ay, t = System.Math.Clamp(((x - ax) * dx + (y - ay) * dy) / (dx * dx + dy * dy), 0, 1);
            nearest = System.Math.Min(nearest, System.Math.Sqrt((x - ax - t * dx) * (x - ax - t * dx) + (y - ay - t * dy) * (y - ay - t * dy)));
        }
        return inside ? nearest : 0;
    }

    private static bool Near(double x, double y, double cx, double cy, double r) => (x - cx) * (x - cx) + (y - cy) * (y - cy) < r * r;

    private static (byte, byte, byte, byte) Shade(int rgb, double f, byte alpha) =>
        ((byte)System.Math.Clamp((rgb >> 16 & 255) * f, 0, 255), (byte)System.Math.Clamp((rgb >> 8 & 255) * f, 0, 255), (byte)System.Math.Clamp((rgb & 255) * f, 0, 255), alpha);

    private static double Noise(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177;
            return (h ^ (h >> 16)) % 1000 / 999.0;
        }
    }
}
