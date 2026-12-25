using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Werkstoffe der Strom-Maschinen und -Geräte (32er-Raster). Wie bei den Dampfmaschinen laufen die Muster in Perioden von 16 Bildpunkten
/// (acht Blockpixeln) und sind gespiegelt gleich: Die Kacheln liegen nach Blockpixeln auf den Modellen, die Maschinen stehen aber in
/// vier Richtungen, und die Läufer haben ihren Ursprung in der Blockmitte. Runde Bilder (Zifferblatt, Kochplatte) sitzen deshalb auf
/// einem Gitter, das die Modelle treffen (Maße bei den Modellen).
/// </summary>
public static partial class TextureAtlas
{
    private static Texel? ElectricMachineTexel(int k, int px, int py)
    {
        double x = px + 0.5, y = py + 0.5;
        int seed = 7300 + k * 211;
        double n = Hashing.Unit(seed, px, py, 1) * 2 - 1;
        switch (k)
        {
            case 3: // Wicklung, Drähte waagerecht (stehende Spulen und Deckflächen der liegenden)
                return ElectricWinding(seed, py, px, n);
            case Models.ElCoilAcross: // dieselbe Wicklung, Drähte senkrecht (Seiten der liegenden Spulen)
                return ElectricWinding(seed, px, py, n);
            case 4: // Gehäuse: dunkles gestrichenes Gusseisen, blaugrün, mit Gussnarben
            {
                double light = Fbm(seed, x, y, 8) * 7 + n * 3;
                if (Hashing.Unit(seed, px, py, 6) < 0.04) light -= 11;
                if (Hashing.Unit(seed, px, py, 7) < 0.025) light += 14;
                return Tone((74, 88, 94), light);
            }
            case 12: // weißes Email: glatt, kühler Schimmer
                return Tone((226, 229, 226), Fbm(seed, x, y, 16) * 4 + n * 1.4 + System.Math.Sin((x + y) * System.Math.PI / 8) * 2.5);
            case 13:
            case 14:
                return ElectricHeater(seed, px, py, n, k == 14);
            case 15: // Reif: Eisblumen auf blauweißem Grund
            {
                var cell = Cells(seed, x, y, 8);
                double edge = cell.D2 - cell.D1;
                double light = (edge < 0.9 ? 22 : -edge * 1.8) + n * 5 + Fbm(seed, x, y, 8) * 8;
                return Tone((196, 218, 234), light);
            }
            case 16:
                return ElectricDial(seed, px, py, n);
            case 17:
                return ElectricSteel(seed, px, py, n);
            case 21:
            case 22:
                return ElectricScreen(seed, px, py, n, k == 22);
            case 23: // Gummi: schwarz, mit feinen Rippen über Kreuz
            {
                double light = n * 3 + Fbm(seed, x, y, 8) * 4 + ((px & 3) == 0 || (py & 3) == 0 ? -7 : 5);
                return Tone((44, 44, 48), light);
            }
            case Models.ElLensOff: // Meldeglas, dunkel
                return Tone((36, 74, 50), n * 3 + ((px + py) % 8 < 2 ? 16 : 0) + Fbm(seed, x, y, 8) * 6);
            case Models.ElLensOn: // Meldeglas, an
                return Tone((132, 255, 150), n * 3 + ((px + py) % 8 < 2 ? 40 : 0) + Fbm(seed, x, y, 8) * 8);
            case Models.ElPlateOff:
            case Models.ElPlateOn:
                return ElectricPlate(seed, x, y, n, k == Models.ElPlateOn);
            case Models.ElGrille: // Lochblech: Löcher alle vier Bildpunkte versetzt, unten am Loch ein heller Grat
            {
                int gx = (px + ((py >> 2) & 1) * 2) & 3, gy = py & 3;
                bool hole = gx is 1 or 2 && gy is 1 or 2;
                if (hole) return Tone((20, 21, 24), n * 2);
                return Tone((128, 132, 138), Fbm(seed, x, y, 8) * 7 + n * 3 + (gy == 3 && gx is 1 or 2 ? 20 : gy == 0 ? -10 : 0));
            }
            case Models.ElPaint: // Werkzeuglack: Orange, fein gesprenkelt; Schrammen wären auf den kleinen Hauben nur Flecken
                return Tone((206, 92, 34), Fbm(seed, x, y, 8) * 8 + n * 5);
            case Models.ElChain: // Kettenglied: geölter dunkler Stahl; die Glieder selbst sind einzelne Quader
                return Tone((74, 74, 82), Fbm(seed, x, y, 8) * 9 + n * 7);
            default:
                return null;
        }
    }

    /// <summary>
    /// Wicklung aus Kupferdraht: je vier Bildpunkte ein Draht (rund: heller Streifen, dunkle Fuge), quer dazu leicht schwankend;
    /// <paramref name="across"/> zählt quer zu den Drähten.
    /// </summary>
    private static Texel ElectricWinding(int seed, int across, int along, double n)
    {
        int m = across & 3, wire = across >> 2;
        double light = m switch { 0 => -46, 1 => 12, 2 => 30, _ => -8 };
        light += (Hashing.Unit(seed, wire, 0, 3) - 0.5) * 16 + Value(seed + wire, along + 0.5, 0.5, 8) * 9 + n * 4;
        return m == 0 ? Rgb(96 + n * 6, 44 + n * 4, 22) : Tone((202, 108, 54), light);
    }

    /// <summary>
    /// Heizdrähte vor Schamotte: alle acht Bildpunkte eine gewendelte Leitung, waagerecht. Heiß glüht der Draht gelbweiß und die
    /// Schamotte dahinter orange.
    /// </summary>
    private static Texel ElectricHeater(int seed, int px, int py, double n, bool hot)
    {
        double x = px + 0.5, y = py + 0.5;
        int my = py & 7;
        // Wendel: eine Sinuslinie im Band der mittleren vier Punkte, dahinter die zweite Hälfte der Wendel dunkler
        double wave = System.Math.Sin(x * System.Math.PI / 2 + System.Math.PI / 4) * 1.6, off = my + 0.5 - 4;
        double front = System.Math.Abs(off - wave), back = System.Math.Abs(off + wave);
        double grain = Fbm(seed, x, y, 8) * 8 + n * 4;
        if (hot)
        {
            double near = System.Math.Exp(-off * off / 5);
            if (front < 0.95) return Rgb(255, 236 + n * 6, 150 + n * 14);
            if (back < 0.95) return Rgb(255, 176 + n * 8, 66);
            return Rgb(168 + near * 74 + grain, 46 + near * 58 + grain * 0.6, 16 + near * 14);
        }
        if (front < 0.95) return Tone((138, 134, 132), n * 8);
        if (back < 0.95) return Tone((84, 80, 80), n * 6);
        return Tone((92, 70, 56), grain + (my is 0 or 7 ? 8 : -10));
    }

    /// <summary>
    /// Zifferblatt: cremeweiße Scheibe mit Teilstrichen, Mittelpunkt senkrecht über der Blockmitte und 12,5 Blockpixel hoch (alle 16 Bildpunkte
    /// wieder; so sitzt es nach jeder Drehung des Blocks richtig, <see cref="Models"/>.ElDial). Links und rechts gleich, weil
    /// gegenüberliegende Seiten die Kachel gespiegelt zeigen.
    /// </summary>
    private static Texel ElectricDial(int seed, int px, int py, double n)
    {
        double dx = ((px + 8) & 15) + 0.5 - 8, dy = ((py + 1) & 15) + 0.5 - 8, d = System.Math.Sqrt(dx * dx + dy * dy);
        double turn = System.Math.Atan2(System.Math.Abs(dx), -dy) * 180 / System.Math.PI; // 0 oben, 180 unten
        if (d is > 2.6 and < 4.6 && turn < 128)
        {
            double step = System.Math.Abs(turn / 45 - System.Math.Round(turn / 45)) * 45 * System.Math.PI / 180 * d;
            if (step < 0.6) return Rgb(52, 46, 44);
        }
        return Tone((236, 230, 208), n * 3 - d * 2.2);
    }

    /// <summary>
    /// Dunkler Stahl: Tafeln von acht Blockpixeln, an den Stößen eine erhabene Lasche mit Nieten; in beiden Richtungen und gespiegelt
    /// gleich.
    /// </summary>
    private static Texel ElectricSteel(int seed, int px, int py, double n)
    {
        double x = px + 0.5, y = py + 0.5;
        int mx = px & 15, my = py & 15;
        // Abstand zur nächsten Stoßlinie: die Lasche reicht zwei Punkte weit nach beiden Seiten
        int ex = System.Math.Min(mx, 15 - mx), ey = System.Math.Min(my, 15 - my);
        double light = Fbm(seed, x, y, 16) * 6 + n * 3;
        if (ex < 2 || ey < 2) light += 7;
        else if (ex == 2 || ey == 2) light -= mx == 2 || my == 2 ? 18 : 6;
        double RivetAt(double cx, double cy)
        {
            double dx = mx + 0.5 - cx, dy = my + 0.5 - cy, d = System.Math.Sqrt(dx * dx + dy * dy);
            return d < 1.1 ? 30 - (dx + dy) * 13 : 0;
        }
        // Niete auf den Laschen: an jeder Kreuzung einer, dazwischen auf jeder Seite drei
        foreach (var (cx, cy) in new[] { (0.0, 0.0), (16.0, 0.0), (0.0, 16.0), (16.0, 16.0) }) light += RivetAt(cx, cy);
        foreach (double at in new[] { 4.0, 8.0, 12.0 })
            light += RivetAt(at, 0) + RivetAt(at, 16) + RivetAt(0, at) + RivetAt(16, at);
        return Tone((78, 84, 98), light);
    }

    /// <summary>
    /// Anzeige des Funkbretts: Zeilen einer Liste (alle vier Bildpunkte eine: links ein Name, rechts eine Zahl) hinter Glas; aus sieht man
    /// die Zeilen nur als Schatten.
    /// </summary>
    private static Texel ElectricScreen(int seed, int px, int py, double n, bool on)
    {
        double x = px + 0.5, y = py + 0.5;
        int row = py >> 2, my = py & 3, mx = px & 15;
        // die Länge der Einträge wechselt je Zeile; die Zahlen stehen rechts in jeder halben Kachel
        int longest = 5 + (int)(Hashing.Unit(seed, row & 7, px >> 4, 4) * 7);
        // Zeichen zwei Punkte breit mit einem Punkt Abstand; in der unteren Reihe fehlt manchmal einer
        bool text = my is 1 or 2 && (mx % 3 != 0 && mx <= longest || mx is 13 or 14) && (my == 1 || Hashing.Unit(seed, px, py, 5) < 0.6);
        double glare = (px + py) % 32 is >= 20 and < 23 ? 10 : 0;
        if (on)
        {
            double light = Fbm(seed, x, y, 8) * 6 + n * 3 + glare;
            return text ? Rgb(176 + n * 10, 255, 206 + n * 10) : Tone((30, 104, 82), light);
        }
        return Tone((26, 34, 36), Fbm(seed, x, y, 8) * 4 + n * 2 + glare * 1.6 + (text ? 9 : 0));
    }

    /// <summary>
    /// Kochplatte von oben: Rillen um die Mitte, kalt dunkles Gusseisen, heiß rot glühend mit hellen Rillen. Die Mitten liegen auf dem
    /// Gitter (8 | 0) und (0 | 8), je 16 Bildpunkte weiter: Dort sitzen die Platten des Elektroherds in allen vier Richtungen.
    /// </summary>
    private static Texel ElectricPlate(int seed, double x, double y, double n, bool hot)
    {
        static double Near(double v) => v - System.Math.Round(v / 16) * 16;
        double ax = Near(x - 8), ay = Near(y), bx = Near(x), by = Near(y - 8);
        double d = System.Math.Sqrt(System.Math.Min(ax * ax + ay * ay, bx * bx + by * by));
        double ring = System.Math.Cos(d * System.Math.PI * 2 / 2.6);
        double grain = Fbm(seed, x, y, 8) * 6 + n * 4;
        if (hot) return Rgb(238 + ring * 16, 92 + ring * 52 + grain, 30 + ring * 26);
        return Tone((58, 58, 64), ring * 13 + grain + (d < 0.9 ? 24 : 0));
    }

    /// <summary>
    /// Freie Symbolplätze: ein Typenschild mit so vielen Kerben, wie der Platz Nummer hat, damit jeder Platz sein eigenes Bild behält,
    /// bis ein Gegenstand ihn braucht.
    /// </summary>
    private static Texel ElectricSpareIcon(int n, int px, int py)
    {
        if (px < 3 || px > 28 || py < 7 || py > 24) return Clear;
        double noise = Hashing.Unit(7990 + n, px, py, 1) * 2 - 1;
        bool rim = px is 3 or 28 || py is 7 or 24;
        if (rim) return Tone((120, 92, 38), noise * 4);
        // zwei Reihen Kerben, je Reihe acht
        int col = (px - 5) / 3, row = (py - 11) / 6;
        bool notch = px >= 5 && col < 8 && (px - 5) % 3 < 2 && py >= 11 && row < 2 && (py - 11) % 6 < 4 && row * 8 + col < n + 1;
        return notch ? Tone((64, 48, 24), noise * 4) : Tone((196, 156, 72), noise * 5 + (px + py) % 9);
    }
}
