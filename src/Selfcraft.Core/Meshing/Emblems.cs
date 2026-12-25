using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Schmuck: die Zeichen auf den Wandbehängen, je Farbe eines, 26 Knoten breit und 17 hoch. Gezeichnet ist die linke Hälfte, die rechte ist ihr
/// Spiegelbild. „l“ helles Garn, „s“ die zweite Farbe, „d“ der dunkle Ton des Grundes, „.“ Grund.
/// </summary>
public static class Emblems
{
    public const int Width = 26, Height = 17;

    public static char At(Dye d, int x, int y)
    {
        if (d == Dye.White) return Star(x, y);
        if (d == Dye.Yellow) return Sun(x, y);
        return Halves[(int)d]![y][x < Width / 2 ? x : Width - 1 - x];
    }

    /// <summary>Stern aus acht Blättern, wie er in Strickmustern steht.</summary>
    private static char Star(int x, int y)
    {
        int dx = System.Math.Abs(2 * x - 25), dy = System.Math.Abs(2 * y - 16), a = System.Math.Max(dx, dy), b = System.Math.Min(dx, dy);
        if (b > 8 || a - b > 9 || a > 16) return dx + dy is >= 30 and <= 33 && System.Math.Abs(dx - dy) > 15 ? 'd' : '.';
        return b <= 0 || a - b <= 1 ? '.' : a < 7 ? 's' : 'l';
    }

    /// <summary>Sonne mit acht langen und acht kurzen Strahlen.</summary>
    private static char Sun(int x, int y)
    {
        double dx = x - 12.5, dy = y - 8, r = System.Math.Sqrt(dx * dx + dy * dy), turn = System.Math.Atan2(dy, dx) / (System.Math.PI / 4);
        double off = System.Math.Abs(turn - System.Math.Round(turn)) * System.Math.PI / 4 * r, between = System.Math.Abs(turn - System.Math.Floor(turn) - 0.5) * System.Math.PI / 4 * r;
        if (r < 2.4) return 'l';
        if (r < 4.6) return 's';
        if (r is > 5.4 and < 8.8 && off < 0.95) return 's';
        return r is > 5.6 and < 7.4 && between < 0.7 ? 'd' : '.';
    }

    private static readonly string[]?[] Halves =
    [
        null,
        // Rot: Hirsch von vorn
        [
            "..l...l......", "..l...l...l..", "..ll..l...l..", "...l..ll..l..", "...ll..l.ll..", "....llll.l...", "......lllll..", "........llll.", "..sss....llss",
            "...sssss.ssss", ".....ssssssss", ".......ssssss", ".......sdssss", "........sssss", ".........ssss", ".........sssd", "..........sdd",
        ],
        // Blau: Anker
        [
            "..........lll", ".........ll..", ".........ll..", "..........lll", "...........ll", ".....ssssssll", ".....ssssssll", "...........ll", "...........ll",
            "..l........ll", ".lll.......ll", "lllll......ll", "..lll......ll", "...lll.....ll", "....llll..lll", ".....llllllll", ".......llllll",
        ],
        null,
        // Grün: Baum mit Früchten
        [
            "...........ss", "..........sss", "......ss...ss", ".....ssss...l", "......sl....l", "..ss....l...l", ".ssss....l..l", "..sl.....ll.l", "....l.....lll",
            ".ss..l.....ll", "ssss..ll...ll", ".sl.....l..ll", "...ll....l.ll", ".....lll..lll", "........lllll", "..........lll", "....ddddddddd",
        ],
        // Orange: Feuer
        [
            "............l", "...........ll", "...........ll", ".......l..lll", ".......l.llll", "......ll.lll.", "......lllll..", ".....lllll...", ".....llll...l",
            "....llll...ll", "....lll...lll", "....lll...lll", ".....lll..lll", "......llllll.", "..ddd...lllll", "..dddddddddd.", ".....dddddddd",
        ],
        // Lila: Blüte mit zwei Knospen
        [
            "......l.....l", "......ll...ll", "......lll..ll", "......lll.lll", "......lll.lll", ".......ll.lll", "........l.lll", ".........llll", "...l......sss",
            "..lll......ss", "..lll..s...ss", "...s..ss...ss", "...s..sss..ss", "...ss.ssss.ss", "....ss..sssss", ".....ssssssss", ".......dddddd",
        ],
        // Braun: Auerochse von vorn
        [
            ".l...........", "ll...........", "ll...........", "lll..........", ".llll.....sss", "..llllllsssss", "....llllsssss", "..sss..ssssss", ".ssssssssssss",
            "...ssssssssss", "......sdsssss", ".......ssssss", ".......ssssss", ".......llllll", ".......lldlll", ".......llllll", ".........llll",
        ],
        // Schwarz: Adler
        [
            "...........ll", "l.........lll", "ll........lll", "lll.l.....lss", "lll.ll.....ss", "lll.ll.l..lls", "lll.ll.ll.lll", ".ll.ll.llllll", ".ll.ll.llllll",
            "..l.ll..lllll", "....ll..lllll", ".....l...llll", ".........llll", "..........lll", ".......ss.lll", "......s.s.lll", ".........l.ll",
        ],
        // Grau: Turm
        [
            "............s", "............s", "....ll.ll..ll", "....ll.ll..ll", "....lllllllll", ".....llllllll", "......ddddddd", "......lllllll", "......llllldd",
            "......llllldd", "......lllllll", "......lllllll", "......lllllll", "......lllllss", "......llllsss", ".....lllllsss", "..sssssssssss",
        ],
    ];
}
