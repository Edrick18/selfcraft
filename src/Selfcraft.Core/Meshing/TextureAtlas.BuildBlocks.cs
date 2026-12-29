using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>Die Kacheln der Baublöcke (<see cref="BuildBlocks"/>): Schindeln, Ziegelverbände, verrostetes Metall, Bleiglas und Viertelstämme.</summary>
public static partial class TextureAtlas
{
    private static Texel? BuildBlockTexel(int tile, int x, int y)
    {
        int k = tile - BlockRegistry.TileBuild0;
        if (k < 0 || k >= BuildBlocks.TileCount) return null;
        if (k < BuildBlocks.TileCourse) return ShingleBlock(k - BuildBlocks.TileShingle, x, y);
        if (k < BuildBlocks.TileCorroded) return BrickCourse((k - BuildBlocks.TileCourse) / BrickCourses.Bonds, (k - BuildBlocks.TileCourse) % BrickCourses.Bonds, x, y);
        if (k < BuildBlocks.TileLead) return CorrodedMetal(k - BuildBlocks.TileCorroded, x, y);
        if (k == BuildBlocks.TileLead) return LeadedPane(x, y);
        if (k < BuildBlocks.TileEnd)
            return TimberworkPack.QuarterTile(TimberworkPack.MoreTimberWoods[(k - BuildBlocks.TileSide) / 2], (k - BuildBlocks.TileSide) % 2 == 1, 0, x, y);
        if (k < BuildBlocks.TileLaid)
            return TimberworkPack.QuarterTile(TimberworkPack.MoreTimberWoods[(k - BuildBlocks.TileEnd) / 2], (k - BuildBlocks.TileEnd) % 2 == 1, 2, x, y);
        return TimberworkPack.QuarterTile((k - BuildBlocks.TileLaid) / 2, (k - BuildBlocks.TileLaid) % 2 == 1, 1, x, y);
    }

    // ---------------- Schindeln ----------------

    /// <summary>Farben in der Reihenfolge der Sorten (<see cref="Shingles"/>): wie die Dachziegel, zuletzt Kupfer.</summary>
    private static readonly (int R, int G, int B)[] ShingleColours =
        [(166, 80, 56), (70, 65, 66), (126, 82, 56), (224, 212, 184), (204, 170, 106), (134, 132, 128), (198, 116, 56), (190, 146, 102), (214, 126, 84)];

    /// <summary>
    /// Vier Reihen Schindeln zu je vier, jede Reihe um eine halbe versetzt. Die obere Reihe wirft Schatten auf die untere, die Unterkante ist
    /// gerundet und fängt Licht. Kupfer ist blankes Blech ohne Körnung: schräger Glanz, Nagelköpfe und Grünspan, wo unter der oberen Reihe das
    /// Wasser stehen bleibt.
    /// </summary>
    private static Texel ShingleBlock(int k, int x, int y)
    {
        bool copper = k == Shingles.Copper;
        int row = y / 8, dy = y % 8, shifted = (x + (row & 1) * 4) % 32, col = shifted / 8, dx = shifted % 8, seed = 9800 + k;
        var c = ShingleColours[k];
        double light = (Hashing.Unit(seed, col, row, 1) - 0.5) * (copper ? 18 : 34) + Fbm(seed + 2, x + 0.5, y + 0.5, 8) * (copper ? 5 : 10)
                       + (Hashing.Unit(seed, x, y, 3) - 0.5) * (copper ? 4 : 15);
        // runde Unterkante: die unteren Ecken gehören schon zur Schattenfuge
        bool gap = dy == 7 && dx is 0 or 1 or 7 || dy == 6 && dx == 0;
        if (gap) light -= 58;
        else
        {
            light += dy switch { 0 => -48, 1 => -24, 2 => -8, 5 => 8, 6 => 20, 7 => -4, _ => 0 };
            if (dx == 0) light -= 38;
            else if (dx == 1) light += 9;
            else if (dx == 7) light -= 12;
        }
        if (copper && !gap && dy > 1) light += (dx + dy) switch { 6 or 7 => 30, 8 => 52, 11 => 16, _ => 0 }; // Glanzstreifen
        double f = 1 + light / 128;
        double r = c.R * f, g = c.G * f, b = c.B * f;
        if (copper)
        {
            double patina = Value(9840, x + 0.5, y + 0.5, 4) * 0.6 + (dy switch { 0 => 0.55, 1 => 0.45, 2 => 0.15, _ => -0.25 }) + (Hashing.Unit(9841, x, y, 1) - 0.5) * 0.35;
            if (patina > 0.42)
            {
                double v = 1 + light / 230, mix = Hashing.Unit(9843, x, y, 4);
                var (pr, pg, pb) = patina < 0.55 ? (128.0, 140.0, 108.0) : mix < 0.2 ? (132.0, 196.0, 170.0) : mix < 0.45 ? (66.0, 134.0, 116.0) : (86.0, 166.0, 142.0);
                return Rgb(pr * v, pg * v, pb * v);
            }
            if (!gap && dy == 4 && dx == 4) return Rgb(110, 60, 40); // Nagelkopf
            if (!gap && dy == 3 && dx == 3) return Rgb(255, 208, 170);
        }
        else if (k == 4 && !gap && Hashing.Unit(9842, x, y, 2) < 0.05) (r, g, b) = (r * 0.66, g * 0.62, b * 0.58); // Feuerton: Eisenflecken
        return Rgb(r, g, b);
    }

    // ---------------- Ziegelverbände ----------------

    private static readonly (int R, int G, int B)[] CourseColours =
        [(160, 84, 62), (216, 198, 156), (142, 139, 132), (74, 68, 68), (114, 66, 68), (190, 148, 108), (198, 118, 66), (132, 86, 60)];

    /// <summary>
    /// Sauber gesetzte Verblendziegel mit schmalen hellen Fugen: Läufer liegen halb versetzt, Grenadiere stehen in zwei Schichten, Köpfe sitzen als
    /// kleine Quadrate. Jeder Ziegel hat seinen Ton, oben und links eine helle, unten und rechts eine dunkle Fase.
    /// </summary>
    private static Texel BrickCourse(int colour, int bond, int x, int y)
    {
        var (wide, high, shift) = bond switch { BrickCourses.Running => (16, 8, 8), BrickCourses.Soldier => (8, 16, 0), _ => (8, 8, 0) };
        int row = y / high, shifted = (x + (row & 1) * shift) % 32, col = shifted / wide, bx = shifted % wide, by = y % high, seed = 9860 + colour * 3 + bond;
        double grit = Hashing.Unit(seed, x, y, 1) - 0.5;
        if (bx == 0 || by == high - 1)
        {
            double m = grit * 16 + Fbm(9855, x + 0.5, y + 0.5, 8) * 10 - (by == high - 1 ? 6 : 0);
            return colour == 3 ? Rgb(146 + m, 138 + m, 128 + m) : Rgb(178 + m, 170 + m, 154 + m);
        }
        var c = CourseColours[colour];
        double light = (Hashing.Unit(seed, col, row, 2) - 0.5) * 38 + grit * 13 + Fbm(seed + 1, x + 0.5, y + 0.5, 8) * 13;
        if (by == 0) light += 20;
        else if (by == high - 2) light -= 22;
        if (bx == 1) light += 11;
        else if (bx == wide - 1) light -= 14;
        if (Hashing.Unit(seed, x, y, 3) < 0.03) light -= 24;
        double f = 1 + light / 130;
        double r = c.R * f, g = c.G * f, b = c.B * f;
        if (colour == BrickCourses.Clinker && Value(9856, x + 0.5, y + 0.5, 4) > 0.55) (r, g, b) = (r * 0.82, g * 0.96, b * 1.24); // Sinterhaut
        return Rgb(r, g, b);
    }

    // ---------------- Verrostetes Metall ----------------

    /// <summary>
    /// Alte Bleche: eine gerostete Platte mit Fase und vier Nieten, vier kleine Tafeln rundum vernietet, und ein Grünspanblech mit stehenden
    /// Falzen. Rost in drei Tönen mit senkrechten Läufern, stellenweise schaut noch dunkles Eisen durch.
    /// </summary>
    private static Texel CorrodedMetal(int kind, int x, int y)
    {
        int seed = 9900 + kind * 7;
        double px = x + 0.5, py = y + 0.5, grit = Hashing.Unit(seed, x, y, 1) - 0.5;
        double blotch = Fbm(seed + 1, px, py, 16) * 0.7 + Fbm(seed + 2, px, py, 8) * 0.45 + grit * 0.16;
        double streak = Value(seed + 4, px * 4, py * 0.5, 8);
        double r, g, b, light = grit * 18 + Fbm(seed + 3, px, py, 4) * 8;
        if (kind == Corroded.Copper)
        {
            (r, g, b) = blotch > 0.22 ? (138.0, 188.0, 166.0) : blotch > -0.3 ? (86.0, 146.0, 126.0) : (138.0, 88.0, 60.0);
            if (streak > 0.4) { r -= 16; g += 6; b += 8; } // Laufspuren nach unten
            int sx = x % 16, sy = y % 16;
            light += sx switch { 0 => 40, 1 => 14, 2 => -34, 15 => -12, _ => 0 }; // stehender Falz
            light += sy switch { 15 => -46, 14 => -12, 0 => 24, _ => 0 };          // Stoß der Tafeln
            if (sy == 2 && sx is 6 or 12) return Rgb(172, 216, 196);
            if (sy == 3 && sx is 6 or 12) return Rgb(40, 78, 68);
            double fc = 1 + light / 140;
            return Rgb(r * fc, g * fc, b * fc);
        }

        (r, g, b) = blotch > 0.24 ? (168.0, 92.0, 46.0) : blotch > -0.06 ? (132.0, 72.0, 46.0) : blotch > -0.3 ? (100.0, 62.0, 48.0) : (90.0, 90.0, 96.0);
        if (streak > 0.45) { r += 16; g += 4; b -= 6; }
        else if (streak < -0.45) { r -= 14; g -= 10; b -= 6; }
        if (Hashing.Unit(seed, x, y, 2) < 0.04) light -= 34; // Narben

        // Tafeln: eine große oder vier kleine, jede mit heller Fase oben links und dunkler unten rechts
        int size = kind == Corroded.Plain ? 32 : 16, tx = x % size, ty = y % size;
        if (tx == 0 || ty == 0) light += 34;
        else if (tx == 1 || ty == 1) light += 12;
        if (tx == size - 1 || ty == size - 1) light -= 52;
        else if (tx == size - 2 || ty == size - 2) light -= 20;

        // Nietköpfe 2x2 mit Schlagschatten: an den Ecken jeder Tafel
        int far = size - 5, nx = tx - (tx < size / 2 ? 3 : far), ny = ty - (ty < size / 2 ? 3 : far);
        if (nx is 0 or 1 && ny is 0 or 1)
        {
            double head = (nx + ny) switch { 0 => 40, 1 => 8, _ => -28 } + grit * 14;
            return Rgb(132 + head, 98 + head, 80 + head);
        }
        if (nx is 1 or 2 && ny is 1 or 2) light -= 40;

        double f = 1 + light / 140;
        return Rgb(r * f, g * f, b * f);
    }

    // ---------------- Bleiglas ----------------

    /// <summary>Rautenscheiben in Bleiruten: das Blei deckt, das Glas ist klar mit einem Hauch Grün oder Blau, jede Raute etwas anders.</summary>
    private static Texel LeadedPane(int x, int y)
    {
        int a = (x + y) % 8, b = (x - y + 32) % 8;
        if (a == 0 || b == 0)
        {
            double v = (Hashing.Unit(9940, x, y, 1) - 0.5) * 14 + (a == 0 && b == 0 ? 22 : 0);
            return Rgb(78 + v, 82 + v, 90 + v);
        }
        int pa = (x + y) / 8 % 4, pb = (x - y + 32) / 8 % 4;
        double tone = Hashing.Unit(9941, pa, pb, 2);
        var (r, g, bl) = tone < 0.35 ? (182.0, 216.0, 204.0) : tone < 0.7 ? (196.0, 214.0, 226.0) : (214.0, 222.0, 214.0);
        double alpha = 52 + Hashing.Unit(9942, pa, pb, 3) * 40;
        if (a == 1 || b == 7) { alpha += 45; r += 20; g += 16; bl += 14; } // Licht an der Kante zur Rute
        return ((byte)System.Math.Min(255, r), (byte)System.Math.Min(255, g), (byte)System.Math.Min(255, bl), (byte)alpha);
    }
}
