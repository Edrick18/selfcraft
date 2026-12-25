using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Kacheln der größeren Boote (<see cref="BoatTiles"/> ab dem Lastkahn): geteerte und gestrichene Planken, Tuch, Netz, genieteter Stahl, glatte Schalen.</summary>
public static partial class TextureAtlas
{
    /// <summary>Paddel und Schraube zeigt das Symbol fast von vorn, das Floß weiter von oben, sonst sähe man Blatt, Flügel und Stämme zu schmal; alle anderen null.</summary>
    private static Texel? BoatsIconTexel(int k, int px, int py)
    {
        var items = Modern.IconItems(ModernGroup.Boats);
        int at = k - Modern.GroupSurfaces;
        if (at >= items.Length) return null;
        (float, float, float)? from = items[at] switch
        {
            ItemIds.Paddle or ItemIds.Propeller => (0.2f, 0.26f, 0.94f),
            ItemIds.Raft => (0.36f, 0.66f, 0.66f),
            _ => null,
        };
        if (from is not { } eye) return null;
        int n = (int)ModernGroup.Boats * Modern.GroupTiles + k;
        lock (ModernIcons)
        {
            if (!ModernIcons.TryGetValue(n, out var drawn)) ModernIcons[n] = drawn = DrawRayIcon(Models.ModernItem(items[at]), eye, 0.95f);
            return drawn[py * TileSize + px];
        }
    }

    private static Texel? BoatsTexelMore(int k, int seed, double x, double y, int px, int py, double n)
    {
        switch (k)
        {
            // ---------------- Lastkahn ----------------
            case BoatTiles.Tarred: // geteerte Eiche mit Eisennägeln
                return BoatBoard(seed, x, y, px, py, n, (82, 66, 54), 20, rivet: (52, 50, 52), spacing: 16, edge: 0.6);
            case BoatTiles.Deck: // Deck, grau verwittert, mit Laufspuren
            {
                var c = BoatBoard(seed, x, y, px, py, n, (146, 134, 114), 20, rivet: (92, 86, 80), spacing: 16, edge: 0.4);
                double worn = System.Math.Max(0, Fbm(seed + 9, x, y, 16)) * 34;
                return Rgb(c.R + worn, c.G + worn, c.B + worn * 0.9);
            }
            case BoatTiles.Crate: // rohe Bretter mit Sägespuren
            {
                var c = BoatBoard(seed, x, y, px, py, n, (170, 138, 92), 26, rivet: (98, 86, 72), spacing: 32, edge: 0.7);
                double saw = Wrap(px + py / 3, 5) == 0 ? -9 : 0;
                return Rgb(c.R + saw, c.G + saw, c.B + saw);
            }
            case BoatTiles.Barrel: // Dauben, dunkel vom Alter
            {
                int stave = py / 6, row = py % 6;
                var c = BoatGrain(seed + stave * 5, x, y, px, py, n, (128, 92, 58), 20, 0.04);
                double light = (Hashing.Unit(seed + 21, stave, 0, 3) - 0.5) * 26 + (row == 0 ? 12 : row == 5 ? -40 : 0);
                return Rgb(c.R + light, c.G + light * 0.92, c.B + light * 0.8);
            }

            // ---------------- Segelboot und Fischkutter ----------------
            case BoatTiles.Cream: // weiß gestrichene Planken, die Nähte zeichnen sich ab
                return BoatPaint(seed, x, y, px, py, n, (222, 212, 188), (176, 142, 100), 0.997);
            case BoatTiles.Blue: // Seeblau, an den Kanten abgestoßen
                return BoatPaint(seed, x, y, px, py, n, (58, 92, 116), (150, 126, 94), 0.994);
            case BoatTiles.Bottom: // Bodenfarbe unter der Wasserlinie, mit Algen
            {
                double weed = Fbm(seed + 3, x, y * 0.6, 16) * 0.9 + n * 0.12;
                if (weed > 0.34) return Tone((86, 88, 54), n * 8 + Value(seed, x, y, 8) * 12);
                double seam = py % 8 == 7 ? -22 : 0;
                return Tone((134, 64, 52), seam + n * 5 + Value(seed, x, y, 16) * 12);
            }
            case BoatTiles.Canvas:
                return BoatCloth(seed, x, y, px, py, n, (214, 205, 182), (176, 164, 138));
            case BoatTiles.Tanned: // mit Lohe gegerbtes Tuch
                return BoatCloth(seed, x, y, px, py, n, (150, 82, 56), (112, 58, 42));
            case BoatTiles.Cabin: // Nut und Feder, gebrochenes Weiß
            {
                int row = py % 8;
                double light = (Hashing.Unit(seed + 21, py / 8, 0, 3) - 0.5) * 9 + (row == 0 ? 8 : row == 7 ? -44 : row == 6 ? -10 : 0);
                double dirt = System.Math.Max(0, Fbm(seed + 4, x, y, 16) - 0.1) * -50;
                return Rgb(210 + light + dirt + n * 3, 210 + light + dirt + n * 3, 198 + light + dirt * 1.2 + n * 3);
            }
            case BoatTiles.Net: // geknotete Rauten; dazwischen Luft
            {
                int a = Wrap(px + py, 8), b = Wrap(px - py, 8);
                bool knot = (a is 7 or 0 or 1) && (b is 7 or 0 or 1);
                if (!knot && a > 1 && b > 1) return (72, 74, 56, 0); // im Symbol sieht man statt der Löcher ihre Farbe
                return Tone(knot ? (168, 160, 112) : (128, 134, 100), n * 6);
            }
            case BoatTiles.Cork: // Schwimmer: Kork mit rotem Ring
            {
                if (px % 16 is >= 6 and < 10) return Tone((186, 74, 46), n * 7);
                double pit = Hashing.Unit(seed + 5, px >> 1, py >> 1, 4) > 0.86 ? -34 : 0;
                return Tone((196, 156, 106), pit + n * 9);
            }

            // ---------------- Dampfboot ----------------
            case BoatTiles.Riveted: // schwarze Stahlplatten
                return BoatPlates(seed, x, y, px, py, n, (62, 66, 72), 32, 8);
            case BoatTiles.RivetedRed: // rote Bodenfarbe auf Stahl
                return BoatPlates(seed, x, y, px, py, n, (142, 54, 46), 32, 8);
            case BoatTiles.Teak: // schmale Decksplanken, die Nähte schwarz vergossen
            {
                int row = py % 8;
                if (row == 7) return Tone((92, 68, 48), n * 5);
                var c = BoatGrain(seed + py / 8 * 3, x, y, px, py, n, (174, 132, 86), 18, 0.02);
                double light = (Hashing.Unit(seed + 21, py / 8, 0, 3) - 0.5) * 18 + (Wrap(px + py / 8 * 11, 32) == 0 ? -48 : 0);
                return Rgb(c.R + light, c.G + light, c.B + light * 0.8);
            }
            case BoatTiles.Brass: // Messing, blank gerieben, in den Riefen dunkel
            {
                double brush = (Hashing.Unit(seed, py, 0, 3) - 0.5) * 34, shine = System.Math.Pow(System.Math.Max(0, System.Math.Sin((y + 3) / 32 * System.Math.PI * 4)), 6) * 34;
                return Rgb(188 + brush + shine + n * 5, 148 + brush * 0.9 + shine + n * 5, 74 + brush * 0.6 + shine * 0.8 + n * 4);
            }
            case BoatTiles.Funnel: // Schornstein, ockergelb, Rußfahnen von oben
            {
                double soot = System.Math.Max(0, Value(seed + 2, x, 0, 8) + 0.15) * (1 - y / 32) * -70;
                double seam = px is 0 or 1 ? -26 : px == 2 && py % 4 == 1 ? 22 : 0;
                return Rgb(198 + soot + seam + n * 5, 146 + soot + seam + n * 5, 66 + soot * 0.6 + seam + n * 4);
            }
            case BoatTiles.Lagging: // Mahagonilatten um den Kessel
            {
                int row = py % 6;
                var c = BoatGrain(seed + py / 6 * 3, x, y, px, py, n, (122, 62, 42), 18, 0);
                double light = row == 0 ? 20 : row == 5 ? -44 : 0;
                return Rgb(c.R + light, c.G + light * 0.8, c.B + light * 0.7);
            }
            case BoatTiles.Ember: // Glut im Feuerraum
            {
                double heat = 0.5 + Value(seed, x, y, 8) * 0.35 + Value(seed + 1, x, y, 4) * 0.2 + n * 0.08;
                return heat < 0.34 ? Tone((74, 28, 20), n * 8) : Rgb(150 + heat * 120, 34 + heat * heat * 190, 10 + heat * heat * heat * 90);
            }

            // ---------------- Elektroboot und Tragflügelboot ----------------
            case BoatTiles.White: // glatte Schale: matter Glanz, feine Stoßfuge
            {
                double sheen = System.Math.Sin((y + Value(seed, x, y, 32) * 5) / 32 * System.Math.PI * 2) * 5;
                double joint = py == 31 ? -34 : py == 0 ? 8 : px == 31 && py < 31 ? -18 : 0;
                return Tone((222, 226, 226), sheen + joint + n * 2 + Value(seed + 2, x, y, 16) * 4);
            }
            case BoatTiles.Turquoise: // Zierstreifen
                return Tone((42, 142, 150), n * 4 + Value(seed, x, y, 16) * 8 + (py % 16 == 15 ? -24 : py % 16 == 0 ? 20 : 0));
            case BoatTiles.Cushion: // Polster, gesteppt
            {
                int qx = px % 8, qy = py % 8;
                double puff = 10 - ((qx - 3.5) * (qx - 3.5) + (qy - 3.5) * (qy - 3.5)) * 0.9;
                bool stitch = (qx == 7 && qy % 2 == 0) || (qy == 7 && qx % 2 == 0);
                return stitch ? Tone((98, 110, 122), n * 5) : Tone((66, 80, 94), puff + n * 5 - (qx == 7 || qy == 7 ? 16 : 0));
            }
            case BoatTiles.Carbon: // Kohlefaser, Köper
            {
                int a = (px >> 1) + (py >> 1);
                double light = Wrap(a, 4) < 2 ? ((px & 1) == 0 ? 15 : 9) : ((py & 1) == 0 ? -7 : -11);
                return Tone((52, 55, 61), light + n * 3);
            }
            case BoatTiles.Orange: // Signalstreifen, seidenmatt
                return Tone((220, 104, 44), n * 4 + Value(seed, x, y, 16) * 9 + (py % 16 == 15 ? -30 : py % 16 == 0 ? 18 : 0));
            case BoatTiles.Display:
                return BoatDisplay(px, py, n);
            case BoatTiles.LampOff: // geriffeltes Glas
            case BoatTiles.LampOn:
            {
                double flute = px % 4 == 0 ? -22 : px % 4 == 2 ? 14 : 0, rim = py % 8 == 7 ? -14 : 0;
                return k == BoatTiles.LampOn ? Rgb(255, 246 + flute * 0.4 + rim, 214 + flute + rim) : Tone((138, 150, 156), flute + rim + n * 4);
            }
            case BoatTiles.Rubber: // Fender und Griffe
                return Tone((44, 45, 48), (px % 4 < 2 ? 4 : -3) + n * 3);
            default: return null;
        }
    }

    /// <summary>Gestrichene Planken: ruhige Farbe, die Nähte als feine Schatten, kurze Schrammen bis aufs Holz.</summary>
    private static Texel BoatPaint(int seed, double x, double y, int px, int py, double n, (int R, int G, int B) paint, (int R, int G, int B) wood, double worn)
    {
        const int high = BoatTiles.BoardPixels * 2;
        int board = py / high, row = py % high;
        if (row is > 0 and < high - 1 && Hashing.Unit(seed + 5, (px + py * 7) / 3, py, 3) > worn) return BoatGrain(seed, x, y, px, py, n, wood, 14, 0);
        double light = (Hashing.Unit(seed + 21, board, 0, 3) - 0.5) * 9 + (row == 0 ? 9 : row == high - 1 ? -30 : row == high - 2 ? -7 : 0);
        double streak = (Hashing.Unit(seed + 6, py, 0, 4) - 0.5) * 7, butt = Wrap(px + board * 13, 32) == 0 ? -20 : 0;
        return Tone(paint, light + streak + butt + n * 3 + Value(seed, x, y, 16) * 6);
    }

    /// <summary>Segeltuch: Leinwandbindung, Bahnen mit doppelter Naht, etwas fleckig.</summary>
    private static Texel BoatCloth(int seed, double x, double y, int px, int py, double n, (int R, int G, int B) cloth, (int R, int G, int B) seam)
    {
        double weave = ((px + py) & 1) == 0 ? 3 : -3, stain = Fbm(seed + 2, x, y, 16) * 12;
        if (px is 0 or 5) return Tone(seam, n * 5 + ((py & 1) == 0 ? 16 : -10));
        if (px is > 0 and < 5) weave -= 9; // doppelt liegendes Tuch zwischen den Nähten
        return Tone(cloth, weave + stain + n * 4);
    }

    /// <summary>Stahlplatten von <paramref name="wide"/> mal <paramref name="high"/> Bildpunkten, an den Kanten genietet, von Regen und Rost gezeichnet.</summary>
    private static Texel BoatPlates(int seed, double x, double y, int px, int py, double n, (int R, int G, int B) steel, int wide, int high)
    {
        int cx = px % wide, cy = py % high;
        double plate = (Hashing.Unit(seed + 21, px / wide, py / high, 3) - 0.5) * 12;
        double light = plate + n * 4 + Value(seed, x, y, 16) * 8;
        if (cx == wide - 1 || cy == high - 1) return Tone(steel, light - 26);
        if (cx == 0 || cy == 0) light += 10;
        bool alongX = cy == 2 && cx % 4 == 2, alongY = cx == 2 && cy % 4 == 2;
        if (alongX || alongY) return Tone(steel, light + 44);
        if (cy == 3 && cx % 4 == 2 || cx == 2 && cy % 4 == 3 || cx == 3 && cy % 4 == 3) light -= 22;
        double rust = Value(seed + 7, x, y * 0.4, 8) + n * 0.2;
        return rust > 0.66 && cy > 3 && cy < 9 ? Rgb(steel.R + 34 + light, steel.G + 4 + light, steel.B - 12 + light) : Tone(steel, light);
    }

    /// <summary>Anzeige am Steuerstand: Bogen für das Tempo, Balken für den Akku, eine Kurslinie.</summary>
    private static Texel BoatDisplay(int px, int py, double n)
    {
        int cx = px % 16, cy = py % 16;
        double dx = cx - 7.5, dy = cy - 9.5, r = System.Math.Sqrt(dx * dx + dy * dy);
        if (cy <= 9 && r is > 5.2 and < 6.7) return dx < 2.5 ? Rgb(92, 226, 214) : Rgb(34, 82, 90);
        if (cy <= 9 && System.Math.Abs(dx + dy * 0.45 + 0.6) < 0.7 && r < 5) return Rgb(244, 172, 78);
        if (cy is 12 or 13 && cx is > 2 and < 13) return cx < 9 ? Rgb(126, 220, 118) : Rgb(30, 60, 52);
        return Rgb(14 + n * 2, 26 + n * 2, 34 + n * 2);
    }
}
