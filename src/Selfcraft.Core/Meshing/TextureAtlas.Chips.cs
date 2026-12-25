using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Kacheln der Gruppe „Chips und Sonne“: 0–39 Oberflächen, ab 40 Symbole (die zeichnet das Spiel aus den Modellen). Platine und Chips sind
/// nach ihrer Lage im Modell gemalt (zwei Bildpunkte je Pixel), alles andere wiederholt sich und passt in jede Richtung.
/// </summary>
public static partial class TextureAtlas
{
    private static Texel? ChipsTexel(int k, int px, int py)
    {
        double x = px + 0.5, y = py + 0.5;
        int seed = 9100 + k * 173;
        double n = Hashing.Unit(seed, px, py, 1) * 2 - 1;
        switch (k)
        {
            case Models.ChSilicon: // dunkles Metall, bläulich, große Kristallflächen mit hellen Kanten
            {
                var c = Cells(seed, x, y, 8);
                double edge = c.D2 - c.D1, face = Hashing.Unit(seed, c.Id, 0, 2) * 44 - 18;
                return Tone((94, 104, 124), face + (edge < 0.8 ? 46 : 0) + (c.Cx - x + c.Cy - y) * 2.2 + n * 4);
            }
            case Models.ChWafer:
                return WaferTexel(px, py, n);
            case Models.ChGold: // Golddraht, Lage an Lage
            {
                int m = py & 1;
                return Tone((226, 172, 58), (m == 0 ? 26 : -38) + System.Math.Sin(x * System.Math.PI / 8) * 12 + n * 6);
            }
            case Models.ChEpoxy: // schwarzes Harz, matt und feinkörnig
                return Tone((42, 43, 49), Fbm(seed, x, y, 8) * 5 + n * 4);
            case Models.ChMark:
                return BigChipTexel(px, py, seed, n);
            case Models.ChTin: // verzinnt: hell, mit weichem Glanz schräg darüber
                return Tone((204, 210, 220), System.Math.Sin((x + y) * System.Math.PI / 4) * 24 + n * 5);
            case Models.ChBoardItem:
                return BoardTexel(px - 4, py - 7, seed, n);
            case Models.ChBoardTable:
                return BoardTexel(px - 4, py - 11, seed, n);
            case Models.ChBoardEdge: // Leinen in Fett getränkt: braune Lagen
                return Tone((150, 116, 66), ((py & 1) == 0 ? 10 : -12) + ((px + py) % 4 < 2 ? 5 : -3) + n * 6);
            case Models.ChChipsItem:
                return SmallChipTexel(px - 4, py - 7, n);
            case Models.ChChipsTable:
                return SmallChipTexel(px - 4, py - 11, n);
            case Models.ChBlob: // Klecks: stumpf, mit braunen Rändern vom Flussmittel
            {
                double f = Fbm(seed, x, y, 4);
                return f < -0.25 ? Tone((112, 92, 70), n * 8) : Tone((146, 148, 154), f * 26 + n * 9);
            }
            case Models.ChPad: // offene Lötstelle: blankes Kupfer
                return Tone((232, 134, 74), ((px + py) & 1) == 0 ? 20 : -6);
            case Models.ChHot: // flüssiges Zinn
                return Rgb(255, 226 + n * 10, 170 + n * 20);
            case Models.ChMat: // Tischplatte: Holzrand, darin die dunkle Matte mit feinem Raster und ein paar Brandflecken
            {
                int e = System.Math.Min(System.Math.Min(px, 31 - px), System.Math.Min(py, 31 - py));
                if (e < 2) return Tone((122, 84, 50), Fbm(seed, x, y, 8) * 10 + n * 6);
                if (e == 2) return Tone((26, 34, 34), n * 3);
                double burn = Fbm(seed + 5, x, y, 4) > 0.62 ? -14 : 0;
                return Tone((46, 62, 60), Fbm(seed, x, y, 8) * 4 + n * 3 + burn + (System.Math.Min(px & 7, 7 - (px & 7)) == 0 || System.Math.Min(py & 7, 7 - (py & 7)) == 0 ? 9 : 0));
            }
            case Models.ChLampOff:
                return Tone((206, 204, 190), Fbm(seed, x, y, 8) * 5 + n * 3);
            case Models.ChLampOn:
                return Rgb(255, 240 + n * 6, 204 + n * 10);
            case Models.ChCork: // Kork: hellbraun mit dunklen Poren
                return Hashing.Unit(seed, px, py, 5) < 0.14 ? Tone((112, 72, 40), n * 8) : Tone((190, 140, 88), Fbm(seed, x, y, 4) * 14 + n * 8);
            case Models.ChCells:
                return SolarTexel(px, py, seed, n);
            case Models.ChCellsTurned:
                return SolarTexel(py, px, seed, n);
            case Models.ChFrame: // gebürstetes helles Metall
                return Tone((176, 182, 190), Value(seed, x, y * 0.25, 8) * 10 + n * 6);
            case Models.ChRobot: // Lack in Elfenbein, mit Nietenreihe an den Kanten der Tafeln
            {
                int ex = System.Math.Min(px & 15, 15 - (px & 15)), ey = System.Math.Min(py & 15, 15 - (py & 15));
                double light = Fbm(seed, x, y, 16) * 5 + n * 2 + (ex == 0 || ey == 0 ? -20 : ex == 1 || ey == 1 ? 6 : 0);
                if (ex == 2 && ey is 2 or 7 || ey == 2 && ex is 2 or 7) light -= 34;
                return Tone((214, 206, 184), light);
            }
            case Models.ChRobotStripe: // Streifen in Petrol
                return Tone((36, 118, 128), Fbm(seed, x, y, 8) * 6 + n * 4 + ((py & 3) == 0 ? 10 : 0));
            case Models.ChRobotIn:
                return Tone((60, 64, 72), Fbm(seed, x, y, 8) * 5 + n * 3 + ((px & 7) == 0 ? -10 : 0));
            case Models.ChRobotInOn: // im Licht der Arbeitslampe, nach oben heller
                return Rgb(150 + (32 - py) * 2.2 + n * 4, 144 + (32 - py) * 2 + n * 4, 122 + (32 - py) * 1.6);
            case Models.ChTank: // Umspanner: graugrüner Lack, an manchen Stellen Rost
            {
                double f = Fbm(seed, x, y, 8);
                return f > 0.72 ? Tone((142, 92, 58), n * 10) : Tone((104, 122, 112), f * 7 + n * 4 + ((py & 15) == 0 ? -14 : 0));
            }
            case Models.ChOil: // Öl hinter dem Schauglas, oben Luft
                return (py & 15) < 5 ? Tone((214, 220, 214), n * 4) : Tone((196, 128, 34), Fbm(seed, x, y, 8) * 10 + n * 4 + ((px & 3) == 1 ? 34 : 0));
            case Models.ChHighOff:
                return Tone((92, 48, 30), n * 4 + ((px + py) % 8 < 2 ? 16 : 0));
            case Models.ChHighOn:
                return Rgb(255, 176 + n * 8 + ((px + py) % 8 < 2 ? 50 : 0), 58 + ((px + py) % 8 < 2 ? 80 : 0));
            case Models.ChPlate:
                return HighVoltageTexel(px, py, n);
            case Models.ChWound: // Zinndraht auf der Rolle, Windung an Windung
                return Tone((186, 192, 202), ((px & 1) == 0 ? 26 : -34) + n * 6);
            case Models.ChGlare: // Scheibe: nur zwei schräge Glanzstreifen
            {
                int d = (px + py) & 31;
                return d is 13 or 14 or 18 ? Tone((222, 236, 240), n * 4) : Clear;
            }
            default:
                return k >= Modern.GroupSurfaces ? ChipsIconTexel(k, px, py) : null;
        }
    }

    /// <summary>Flache Dinge (Siliziumscheibe, Platinen) zeigt das Symbol weiter von oben, sonst sähe man fast nur die Kante; alle anderen null.</summary>
    private static Texel? ChipsIconTexel(int k, int px, int py)
    {
        var items = Modern.IconItems(ModernGroup.Chips);
        int at = k - Modern.GroupSurfaces;
        if (at >= items.Length || items[at] is not (ItemIds.SiliconWafer or ItemIds.CircuitBoard or ItemIds.ControlBoard)) return null;
        int n = (int)ModernGroup.Chips * Modern.GroupTiles + k;
        lock (ModernIcons)
        {
            if (!ModernIcons.TryGetValue(n, out var drawn)) ModernIcons[n] = drawn = DrawRayIcon(Models.ModernItem(items[at]), (0.22f, 0.86f, 0.46f), 0.97f);
            return drawn[py * TileSize + px];
        }
    }

    /// <summary>Siliziumscheibe: Raster der Chips, jeder in einem etwas anderen Schimmer zwischen Blau, Violett und Grün.</summary>
    private static Texel WaferTexel(int px, int py, double n)
    {
        int gx = px & 3, gy = py & 3, cx = px >> 2, cy = py >> 2;
        if (gx == 0 || gy == 0) return Tone((176, 184, 206), n * 6 - (gx == 0 && gy == 0 ? 0 : 14));
        double hue = System.Math.Sin((cx * 1.7 + cy) * 0.9) * 0.5 + 0.5, lift = Hashing.Unit(9177, cx, cy, 4) * 16 + (gx == 1 && gy == 1 ? 26 : 0) + n * 5;
        return Rgb(66 + hue * 62 + lift, 78 + (1 - hue) * 48 + lift, 142 + hue * 28 + lift);
    }

    /// <summary>Oberseite des einzelnen Chips: Kerbe links, zwei Zeilen Aufdruck, ein Punkt an Beinchen 1.</summary>
    private static Texel BigChipTexel(int px, int py, int seed, double n)
    {
        int cx = px - 4, cy = py - 9; // 24 × 14 Bildpunkte
        double light = Fbm(seed, px, py, 8) * 4 + n * 3 + (cy <= 0 || cx <= 0 ? 16 : cy >= 13 || cx >= 23 ? -10 : 0);
        double dx = cx + 0.5, dy = cy + 0.5 - 7;
        if (dx * dx + dy * dy < 6.5) return Tone((24, 25, 29), n * 2);
        if (cx == 3 && cy == 11) return Rgb(206, 208, 212);
        // Aufdruck: Zeichen drei Punkte breit, eines Abstand
        string[] rows = ["###.#.#.###.###", "#...###..#..###", "###.#.#.###.#.."];
        if (cy is >= 3 and < 6 && cx is >= 6 and < 21 && rows[cy - 3][cx - 6] == '#') return Rgb(192 + n * 8, 194 + n * 8, 200);
        if (cy is 8 or 9 && cx is >= 6 and < 20 && (cx * 7 + cy * 3) % 5 is 0 or 2) return Rgb(140 + n * 8, 142 + n * 8, 150);
        return Tone((46, 47, 54), light);
    }

    /// <summary>
    /// Platine von oben, 24 × 18 Bildpunkte ab ihrer Ecke: grüner Lack, darunter hell die Leiterbahnen, weiß die Umrisse der beiden Chips,
    /// an den Lötstellen (<see cref="Soldering.Pads"/>) blankes Kupfer.
    /// </summary>
    private static Texel BoardTexel(int cx, int cy, int seed, double n)
    {
        if (cx < 0 || cy < 0 || cx > 23 || cy > 17) return Tone((26, 92, 62), n * 4);
        foreach (var (u, v) in Soldering.Pads)
            if (cx >= u / 2 && cx < u / 2 + 2 && cy >= v / 2 && cy < v / 2 + 2) return Tone((222, 128, 70), ((cx + cy) & 1) == 0 ? 18 : -8);
        if ((cx, cy) is (0, 0) or (23, 0) or (0, 17) or (23, 17)) return Tone((206, 158, 72), n * 6); // Bohrungen in den Ecken
        foreach (var b in Soldering.Bodies)
        {
            int x0 = b.U / 2, x1 = x0 + b.W / 2 - 1, y0 = b.V / 2, y1 = y0 + b.D / 2 - 1;
            if (cx < x0 || cx > x1 || cy < y0 || cy > y1) continue;
            if (cx == x0 || cx == x1 || cy == y0 || cy == y1) return Tone((206, 220, 206), n * 6 - (cx == x0 && cy == 8 ? 90 : 0));
            if (cy == 8 && cx > x0 + 2 && cx < x1 - 1) return Tone((62, 150, 98), n * 4);
            return Tone((28, 100, 66), n * 4);
        }
        // Bahnen: oben quer von Chip zu Chip, in der Mitte hinunter, vorn zu den Anschlüssen
        bool lane = cy == 0 && cx is >= 2 and <= 21 || cy == 4 && cx is >= 5 and <= 11 || cy == 4 && cx is >= 13 and <= 21 || cy == 3 && cx is 5 or 21
            || cx == 11 && cy is >= 2 and <= 14 || cx == 12 && cy is >= 1 and <= 16 || cy == 14 && cx is 2 or 3 or 6 or 7 or 10 or 11 or 14 or 15 or 18 or 19
            || cy == 16 && cx is >= 9 and <= 14 || cx == 22 && cy == 14 || cy == 15 && cx is 22 or 21;
        if (lane) return Tone((74, 168, 108), n * 5);
        bool rim = cx == 0 || cy == 0 || cx == 23 || cy == 17;
        return Tone((26, 96, 63), Fbm(seed, cx, cy, 8) * 4 + n * 3 + (rim ? 14 : 0));
    }

    /// <summary>Aufdruck der beiden Chips auf der Platine: Kerbe, Punkt und eine Zeile.</summary>
    private static Texel SmallChipTexel(int cx, int cy, double n)
    {
        foreach (var b in Soldering.Bodies)
        {
            int dx = cx - b.U / 2, dy = cy - b.V / 2;
            if (dx < 0 || dy < 0 || dx >= b.W / 2 || dy >= b.D / 2) continue;
            if (dx == 0 && dy == 2) return Tone((22, 23, 27), 0);
            if (dx == 1 && dy == 3) return Rgb(196, 198, 204);
            if (dy == 1 && dx is 2 or 3 or 5 or 6 or 8 || dy == 3 && dx is 3 or 4 or 6 or 7) return Rgb(170 + n * 8, 172 + n * 8, 180);
            return Tone((50, 51, 58), n * 4 + (dy == 0 ? 12 : 0));
        }
        return Tone((44, 45, 51), n * 4);
    }

    /// <summary>
    /// Solarzellen: vier Spalten zu 3,5 und vier Reihen zu 3 Pixeln. Dunkles Blau, das zur einen Ecke hin heller schimmert, haarfeine Fugen
    /// mit hellem Punkt an den Ecken der Zellen, längs in jeder Zelle zwei matte Bahnen.
    /// </summary>
    private static Texel SolarTexel(int px, int py, int seed, double n)
    {
        int gx = (px + 5) % 7, gy = (py + 2) % 6; // 0 = Fuge
        if (gx == 0 && gy == 0) return Tone((206, 214, 228), n * 5);
        if (gx == 0 || gy == 0) return Tone((92, 110, 160), n * 5);
        double shine = System.Math.Sin((px + py * 0.6) * 0.16) * 9 + Hashing.Unit(seed, (px + 5) / 7, (py + 2) / 6, 3) * 11;
        double bar = gx is 2 or 5 ? 1 : 0;
        return Rgb(22 + shine * 0.6 + n * 3 + bar * 22, 38 + shine * 0.9 + n * 3 + bar * 24, 100 + shine * 1.7 + n * 4 + bar * 22);
    }

    /// <summary>Warnschild: gelbes Feld mit schwarzem Rand und Blitz, Mitte 8 | 5,6 Blockpixel wie am Modell.</summary>
    private static Texel HighVoltageTexel(int px, int py, double n)
    {
        int cx = px - 12, cy = py - 17; // 8 × 8 Bildpunkte
        string[] bolt = ["........", "....#...", "...##...", "..###...", "...###..", "...##...", "...#....", "........"];
        if (cx is >= 0 and < 8 && cy is >= 0 and < 8 && bolt[cy][cx] == '#') return Tone((30, 28, 26), n * 3);
        bool rim = cx is 0 or 7 || cy is 0 or 7;
        return rim ? Tone((52, 46, 36), n * 4) : Tone((238, 192, 44), n * 6);
    }
}
