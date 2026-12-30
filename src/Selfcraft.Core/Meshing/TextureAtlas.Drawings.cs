using Selfcraft.Core.Gen;

namespace Selfcraft.Core.Meshing;

/// <summary>Die Zeichnungen auf Blockflächen: Höhlenmalerei, Kritzeleien, alte Zeichen, dazu Reliefs und Schnitzereien. Alles selbst entworfen, in Pixeln.</summary>
public static partial class TextureAtlas
{
    /// <summary>Ein Mensch aus Strichen: Füße bei (x, y), so groß wie h; die Arme als Punkte daneben.</summary>
    private static void Man(Ink i, double x, double y, double h, double lean)
    {
        double hip = y - h * 0.45, neck = y - h * 0.8, top = x + lean * h * 0.35;
        i.Stroke([(x, hip), (top, neck)], h * 0.15, h * 0.12);
        i.Disc(top + lean * 1.2, neck - h * 0.1, h * 0.095, h * 0.11);
        i.Stroke([(x, hip), (x + h * 0.17, y - h * 0.24), (x + h * 0.13, y)], h * 0.09, h * 0.06);
        i.Stroke([(x, hip), (x - h * 0.15, y - h * 0.25), (x - h * 0.27, y - h * 0.03)], h * 0.09, h * 0.06);
    }

    private static Ink Drawing(string key, int wide, int high)
    {
        var i = new Ink(wide, high);
        const double Deg = System.Math.PI / 180;
        switch (key)
        {
            // ---- Höhlenmalerei ----
            case "bison":
                i.Line("33,46 32,54 34,61", 4, 2.4).Line("42,46 43,54 41,61", 3.6, 2.2).Line("73,41 71,51 75,61", 4.4, 2.2).Line("83,38 85,49 81,61", 4.6, 2.2);
                i.Blob("8,41 11,32 16,25 25,17 34,9 45,6 57,12 70,16 82,19 89,27 88,37 80,43 68,43 54,46 42,50 32,52 24,56 19,50 12,46", 0.62, 1.8);
                i.Blob("9,41 13,30 22,21 32,13 40,16 38,30 36,44 30,50 23,54 19,49 12,45", 0.9);
                i.Curve("88,24 94,30 93,41", 1.8, 2.8);
                i.Curve("15,26 8,21 10,13", 2.6, 1).Curve("22,22 18,15 23,9", 2.6, 1);
                i.Line("44,50 45,53", 1.4).Line("38,51 38,55", 1.4).Line("30,52 29,57", 1.4).Line("25,54 23,60", 1.6);
                i.Off().Disc(16.5, 34, 1.2).Line("11,43 15,43", 0.9).Curve("40,18 44,28 42,42", 1).On();
                i.Line("60,10 50,26", 1.2).Line("58,26 50,26 52,18", 1.2); // Speer im Rücken
                break;
            case "mammoth":
                i.Line("18,40 17,60", 8).Line("29,46 30,60", 7).Line("53,46 53,60", 8).Line("65,44 66,60", 7);
                i.Blob("8,46 11,33 20,23 34,14 48,9 57,13 62,14 68,7 77,8 83,18 85,29 82,38 74,44 68,50 56,53 40,52 24,51 13,52", 0.68, 1.8);
                i.Curve("83,24 89,34 88,47 82,54 77,51", 5.5, 2.4);
                i.Curve("78,34 82,46 90,50 94,41", 2.8, 1.2).Curve("73,38 75,50 83,57 91,55", 2.8, 1.2);
                foreach (int x in (int[])[16, 21, 26, 33, 38, 43, 48, 57, 62]) i.Line($"{x},{48 + x % 3} {x - 2},{56 + x % 4}", 1.5, 0.8);
                i.Curve("9,38 5,44 6,51", 2, 1);
                i.Off().Disc(78, 20, 1.2).Curve("66,20 71,17 73,25 69,32 65,28", 1.1).Line("20,55 14,60", 0.8).On();
                break;
            case "stag":
                i.Line("24,40 22,50 24,61", 3, 1.6).Line("30,41 32,51 30,61", 2.8, 1.6).Line("50,38 48,48 52,61", 3.2, 1.6).Line("55,36 58,48 55,61", 3.2, 1.6);
                i.Blob("20,36 24,29 34,27 46,27 55,28 59,34 56,41 46,42 34,43 25,43", 0.66, 1.4);
                i.Blob("17,23 22,20 27,24 33,31 28,41 21,38 19,30", 0.8);
                i.Blob("6,25 12,20 19,17 25,19 23,25 15,26 9,28", 1);
                i.Curve("22,18 29,16 31,12", 2, 1).Curve("58,30 62,31 62,35", 2, 1);
                i.Curve("19,18 14,11 17,3", 1.9, 0.9).Curve("15,13 9,10 7,5", 1.5, 0.8).Curve("15,8 11,5 11,1", 1.3, 0.8);
                i.Curve("23,18 26,9 36,4", 1.9, 0.9).Curve("25,12 24,6 27,2", 1.5, 0.8).Curve("30,7 37,9 42,6", 1.4, 0.8);
                i.Off().Disc(15.5, 21.5, 0.9).On();
                break;
            case "horse":
                i.Line("16,38 13,48 16,59", 3.2, 1.8).Line("22,40 25,50 22,59", 3, 1.8).Line("41,40 40,50 43,59", 3, 1.8).Line("46,37 50,48 49,58", 3, 1.8);
                i.Blob("9,30 14,24 26,24 37,25 46,23 51,30 48,39 39,45 26,45 14,42 9,37", 0.6, 1.5);
                i.Blob("40,28 43,18 48,10 54,13 53,21 52,31 46,34", 0.7, 1.2);
                i.Blob("48,11 53,8 57,12 62,20 60,23 56,21 51,17", 0.95);
                i.Curve("38,26 41,17 45,10 50,7", 3.4, 2.4).Line("51,9 52,4", 2, 1);
                i.Curve("10,29 4,33 3,44", 2.6, 1.2);
                foreach (var (x, y) in ((int, int)[])[(19, 30), (26, 34), (33, 30), (22, 38), (31, 39), (39, 35)]) i.Disc(x, y, 1.5);
                i.Off().Disc(54.5, 12.5, 0.9).On();
                break;
            case "hunters":
                Man(i, 12, 29, 21, 0.35); Man(i, 31, 30, 20, 0.3); Man(i, 50, 29, 21, 0.4);
                i.Line("14,16 21,13", 1.6, 1.2).Line("14,16 8,19", 1.6, 1.2).Line("4,20 29,9", 1.2, 0.8);
                i.Line("33,17 40,14", 1.6, 1.2).Line("33,17 27,20", 1.6, 1.2).Line("23,21 46,11", 1.2, 0.8);
                i.Line("52,16 58,9", 1.6, 1.2).Line("52,16 45,17", 1.6, 1.2).Line("49,13 63,3", 1.2, 0.8);
                break;
            case "archer":
                Man(i, 12, 30, 24, 0.25);
                i.Line("14,14 25,12", 1.7, 1.2).Line("14,14 9,17 15,12", 1.6, 1);
                i.Curve("22,2 27,9 26,16 21,22", 1.5, 1.1).Line("22,2 15,12 21,22", 0.8).Line("14,12 31,11", 1).Line("28,9 31,11 28,13", 1);
                break;
            case "dancer":
                Man(i, 15, 30, 22, 0);
                i.Curve("15,14 22,12 25,4", 1.8, 1.2).Curve("15,14 8,12 6,4", 1.8, 1.2);
                i.Line("12,8 9,3 6,1", 1.2, 0.8).Line("18,8 21,3 24,1", 1.2, 0.8).Line("11,5 13,2", 1).Line("19,5 17,2", 1);
                i.Line("11,21 9,25", 1).Line("15,22 15,26", 1).Line("19,21 21,25", 1);
                break;
            case "goat":
                i.Line("10,19 9,28", 2, 1.2).Line("13,20 14,28", 2, 1.2).Line("23,19 22,28", 2, 1.2).Line("26,18 27,28", 2, 1.2);
                i.Blob("8,16 12,13 20,13 27,14 28,19 22,22 13,22 8,20", 0.8, 1).Blob("3,12 7,9 11,10 13,15 9,18 7,14", 1);
                i.Curve("8,9 12,2 20,3 23,10", 2, 0.9).Line("4,13 4,17", 1).Line("28,14 30,12", 1.4);
                break;
            case "boar":
                i.Line("9,20 9,28", 2.2, 1.3).Line("13,21 14,28", 2.2, 1.3).Line("22,20 21,28", 2.2, 1.3).Line("26,19 27,28", 2.2, 1.3);
                i.Blob("1,18 5,13 11,9 19,9 27,12 29,17 25,22 14,23 7,21 2,21", 0.85, 1);
                for (int k = 0; k < 6; k++) i.Line($"{9 + k * 3},{10 - (k % 5 > 0 ? 1 : 0)} {8 + k * 3},6", 1.1);
                i.Curve("4,19 3,15 5,13", 1).Curve("28,14 31,13 30,17", 1);
                i.Off().Disc(8, 14.5, 0.8).On();
                break;
            case "bird":
                i.Blob("8,16 13,12 20,14 24,18 18,21 11,20", 1).Blob("3,11 6,9 9,11 10,16 7,16", 1).Line("4,11 0.5,13", 1.4, 0.8);
                i.Curve("14,13 17,6 25,2", 2.8, 1).Curve("16,14 21,9 28,7", 2.4, 1).Line("23,18 30,20", 2.6, 1.4).Line("23,18 29,23", 2, 1).Line("13,20 12,27 9,28", 1.1).Line("16,20 17,27 14,28", 1.1);
                break;
            case "fish":
                i.Blob("3,16 9,10 17,9 24,14 25,17 18,22 9,21", 0.55, 1.5).Poly("23,16 30,9 28,16 30,23", 0.9).Line("14,9 18,5 20,10", 1.4);
                i.Curve("10,11 12,16 10,20", 1.1).Line("15,13 17,16 15,19", 1).Line("19,13 21,16 19,18", 1).Disc(7, 14.5, 1);
                break;
            case "hand":
            case "hand_blown":
            {
                var hand = new Ink(1, 1);
                hand.Blob("10,19 11,15 20,14 22,18 21,25 17,29 12,27");
                hand.Line("12,17 9,7", 3.4, 2.8).Line("15,16 14,4", 3.4, 2.8).Line("18,16 19,5", 3.4, 2.8).Line("20.5,17 24,8", 3.2, 2.5).Line("12,24 5,17", 3.6, 2.8);
                for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    double at = hand[x, y];
                    if (key == "hand") { i[x, y] = at * (Hashing.Unit(4711, x, y, 0) < 0.1 ? 0.55 : 1); continue; }
                    double r = System.Math.Sqrt((x - 15.0) * (x - 15) + (y - 16.0) * (y - 16)) / 15.5;
                    double spray = System.Math.Clamp(1.55 - r * 1.45 + Fbm(4712, x, y, 8) * 0.35, 0, 0.95);
                    i[x, y] = (1 - at) * (Hashing.Unit(4713, x, y, 0) < spray ? spray : spray * 0.25);
                }
                break;
            }
            case "sun":
                i.Disc(16, 16, 5.5).Ring(16, 16, 8.4, 1.3);
                for (int k = 0; k < 12; k++)
                {
                    double a = k * 30 * Deg, l = k % 2 == 0 ? 15 : 12.8;
                    i.Stroke([(16 + System.Math.Cos(a) * 10, 16 + System.Math.Sin(a) * 10), (16 + System.Math.Cos(a) * l, 16 + System.Math.Sin(a) * l)], 1.9, 1.1);
                }
                break;
            case "moon":
                i.Disc(13, 17, 10).Off().Disc(18, 14.5, 9).On();
                foreach (var (x, y, r) in ((int, int, double)[])[(20, 13, 1.7), (27, 6, 1.4), (27, 20, 1.3), (22, 26, 1), (18, 4, 1)]) i.Disc(x, y, r).Line($"{x - 3},{y} {x + 3},{y}", 0.8).Line($"{x},{y - 3} {x},{y + 3}", 0.8);
                break;
            case "spiral": i.Spiral(16, 16, 0.5, 13.5, 3.4, 2.1); break;
            case "waves":
                for (int k = 0; k < 4; k++)
                {
                    int y = 6 + k * 7;
                    i.Curve($"2,{y} 5,{y - 3} 9,{y} 13,{y + 3} 17,{y} 21,{y - 3} 25,{y} 29,{y + 2}", 1.9, 1.4);
                }
                break;
            case "dots":
                for (int k = 0; k < 16; k++) i.Disc(5 + k % 4 * 7.3 + Hashing.Unit(31, k, 0, 0) * 1.4, 5 + k / 4 * 7.2 + Hashing.Unit(31, k, 1, 0) * 1.4, 1.7 + Hashing.Unit(31, k, 2, 0) * 0.6);
                break;
            case "canoe":
                i.Curve("1,14 5,21 16,23 27,21 31,14", 3.2, 3).Blob("3,17 16,20 29,17 25,23 16,25 7,23");
                foreach (int x in (int[])[9, 16, 23]) i.Line($"{x},19 {x + 0.6},11", 2.2, 1.8).Disc(x + 0.8, 8.4, 1.9).Line($"{x},13 {x + 4},16", 1.2).Line($"{x + 4.5},11 {x + 2.5},27", 1.1);
                i.Curve("2,28 7,27 12,29 18,28 24,29 30,28", 1);
                break;

            // ---- Kritzeleien ----
            case "tally":
            case "tally_many":
                for (int g = 0; g < (wide == 1 ? 3 : 10); g++)
                {
                    double x = 4 + (wide == 1 ? g % 2 * 14 : g % 5 * 12.2), y = 5 + (wide == 1 ? g / 2 : g / 5) * 14;
                    int n = g == (wide == 1 ? 2 : 9) ? 3 : 5;
                    for (int k = 0; k < System.Math.Min(4, n); k++)
                        i.Stroke([(x + k * 2.4 + Hashing.Unit(7, g, k, 0) * 0.8, y + Hashing.Unit(7, g, k, 1) * 1.6), (x + k * 2.4 + Hashing.Unit(7, g, k, 2) * 0.8 - 0.3, y + 8 + Hashing.Unit(7, g, k, 3) * 1.6)], 1.3, 0.9);
                    if (n == 5) i.Stroke([(x - 1.6, y + 6.6), (x + 9.2, y + 2.4)], 1.3, 0.9);
                }
                break;
            case "scrawl":
                i.Curve("3,20 6,9 9,20 12,9 15,21 18,10 21,20 24,11 28,19", 1.3).Curve("4,25 14,23 27,26", 1.2);
                break;
            case "scrawl_wild":
                i.Curve("5,8 25,6 8,14 27,13 5,20 26,20 9,27 28,25", 1.2).Curve("8,4 12,27 15,6 19,28 22,5 26,27", 1.1).Spiral(16, 16, 2, 9, 2.3, 1);
                break;
            case "text":
                for (int k = 0; k < 9; k++) Letter(i, 4 + k * 6.4, 10 + System.Math.Sin(k * 1.3) * 0.9, 11, k * 7 + 3);
                i.Curve("4,26 20,24.5 40,26 59,24", 1.1, 0.7);
                break;
            case "text_lines":
                for (int row = 0; row < 4; row++)
                for (int k = 0; k < 7 - (row == 3 ? 3 : 0); k++)
                    if ((k + row * 3) % 5 != 4) Letter(i, 3 + k * 3.9, 4 + row * 6.7, 4.6, row * 11 + k * 5);
                break;
            case "maze":
            case "maze_small":
            {
                int n = wide == 1 ? 7 : 13;
                double step = (wide * 32 - 5) / (double)n, w = 1.3;
                var open = MazeWalls(n, key == "maze" ? 77 : 41);
                for (int y = 0; y <= n; y++)
                for (int x = 0; x <= n; x++)
                {
                    double px = 2.5 + x * step, py = 2.5 + y * step;
                    if (x < n && (y == 0 || y == n ? !(y == 0 && x == n / 2) : (open[x, y - 1] & 1) == 0)) i.Stroke([(px, py), (px + step, py)], w, w);
                    if (y < n && (x is 0 || x == n || (open[x - 1, y] & 2) == 0)) i.Stroke([(px, py), (px, py + step)], w, w);
                }
                break;
            }
            case "house":
                i.Line("6,28 6,15 26,14 26,28 6,28", 1.4).Line("4,16 16,5 28,15", 1.5).Line("13,28 13,20 18,20 18,28", 1.2).Line("9,18 9,22 12,22 12,18 9,18", 1).Line("22,10 22,5 25,5 25,12", 1.1).Curve("24,4 26,2 24,1 27,0", 1);
                break;
            case "flower":
                for (int k = 0; k < 6; k++) i.Ring(16 + System.Math.Cos(k * 60 * Deg) * 5.6, 10.5 + System.Math.Sin(k * 60 * Deg) * 5.6, 2.9, 1.2);
                i.Disc(16, 10.5, 2.2).Curve("16,17 15,24 17,31", 1.4).Curve("16,26 10,24 8,19 14,22 16,26", 1.1).Curve("16.5,28 22,26 25,21 19,23 16.5,28", 1.1);
                break;
            case "face":
                i.Ring(16, 16, 12, 1.5).Disc(11.5, 13, 1.5, 2).Disc(20.5, 13, 1.5, 2).Curve("9.5,19 13,23.5 19,23.5 22.5,19", 1.4).Line("16,14 15,18 17,18", 1);
                i.Line("8,5 7,1", 1.1).Line("13,4 13,0", 1.1).Line("19,4 20,0", 1.1).Line("24,6 26,2", 1.1);
                break;
            case "arrow": i.Line("3,18 27,14", 2.2, 2).Line("19,7 28,14 21,23", 2.2).Line("3,18 6,13", 1.2).Line("6,17.5 9,12.5", 1.2).Line("3,18 6,22", 1.2).Line("6,17.5 9,21.5", 1.2); break;
            case "cross": i.Line("6,5 26,27", 2.6, 2).Line("26,6 5,26", 2.6, 2); break;
            case "heart": i.Curve("16,27 7,18 4,11 8,6 13,7 16,12 19,7 24,6 28,11 25,18 16,27", 1.7).Line("3,24 11,17", 1).Line("21,9 29,3", 1).Line("29,3 25,3.5", 1).Line("29,3 28,7", 1); break;
            case "grid":
                i.Line("11,4 12,28", 1.5).Line("20,3 20,28", 1.5).Line("3,12 29,11", 1.5).Line("3,20 28,20", 1.5);
                i.Line("4,5 9,10", 1.2).Line("9,4 4,10", 1.2).Line("13.5,13.5 18.5,18.5", 1.2).Line("18.5,13.5 13.5,18.5", 1.2).Ring(25, 16, 2.7, 1.2).Ring(15.5, 7, 2.7, 1.2).Ring(7, 25, 2.7, 1.2);
                break;

            // ---- alte Zeichen ----
            case "fire": i.Line("16,5 28,26 4,26 16,5", 1.9); break;
            case "water": i.Line("16,27 28,6 4,6 16,27", 1.9); break;
            case "air": i.Line("16,5 28,26 4,26 16,5", 1.9).Line("4,16 28,16", 1.9); break;
            case "earth": i.Line("16,27 28,6 4,6 16,27", 1.9).Line("4,16 28,16", 1.9); break;
            case "sulfur": i.Line("16,3 25,18 7,18 16,3", 1.9).Line("16,18 16,29", 1.9).Line("10,24 22,24", 1.9); break;
            case "mercury": i.Ring(16, 13, 5, 1.9).Curve("9,3 11,7 16,8 21,7 23,3", 1.9).Line("16,18 16,29", 1.9).Line("11,24 21,24", 1.9); break;
            case "salt": i.Ring(16, 16, 10.5, 1.9).Line("6,16 26,16", 1.9); break;
            case "gold": i.Ring(16, 16, 10.5, 1.9).Disc(16, 16, 2.2); break;
            case "silver": i.Curve("20,4 11,7 8,16 11,25 20,28", 1.9).Curve("20,4 16,10 15,16 16,22 20,28", 1.9); break;
            case "copper": i.Ring(16, 11, 6.5, 1.9).Line("16,18 16,29", 1.9).Line("10,24 22,24", 1.9); break;
            case "iron": i.Ring(13, 19, 7.5, 1.9).Line("18.5,13.5 27,5", 1.9).Line("20,5 27,5 27,12", 1.9); break;
            case "tin": i.Curve("7,8 12,4 15,9 13,15 7,21 25,21", 1.9).Line("21,10 21,28", 1.9); break;
            case "lead": i.Line("11,3 11,20", 1.9).Line("6,8 17,8", 1.9).Curve("11,16 16,12 21,15 20,21 17,25 21,28", 1.9); break;
            case "circle":
                i.Ring(32, 32, 29, 1.7).Ring(32, 32, 24.5, 1.2).Ring(32, 32, 8, 1.4);
                for (int k = 0; k < 2; k++)
                {
                    var p = new (double, double)[4];
                    for (int c = 0; c < 4; c++) p[c] = (32 + System.Math.Sin((c * 120 + k * 180) * Deg) * 24.5, 32 - System.Math.Cos((c * 120 + k * 180) * Deg) * 24.5);
                    i.Stroke(p, 1.4, 1.4);
                }
                for (int k = 0; k < 24; k++)
                {
                    double a = k * 15 * Deg, l = k % 2 == 0 ? 24.5 : 26.5;
                    i.Stroke([(32 + System.Math.Cos(a) * l, 32 + System.Math.Sin(a) * l), (32 + System.Math.Cos(a) * 29, 32 + System.Math.Sin(a) * 29)], 1.1, 1.1);
                }
                for (int k = 0; k < 6; k++)
                {
                    double a = (k * 60 + 30) * Deg;
                    i.Ring(32 + System.Math.Cos(a - 90 * Deg) * 18.5, 32 + System.Math.Sin(a - 90 * Deg) * 18.5, 2.4, 1.1);
                }
                i.Disc(32, 32, 2.4);
                break;
            case "circle_small": i.Ring(16, 16, 13, 1.6).Line("16,3 27.3,22.5 4.7,22.5 16,3", 1.4).Ring(16, 16, 5.5, 1.3).Disc(16, 16, 1.6); break;
            case "star":
            {
                var p = new (double, double)[6];
                for (int c = 0; c < 6; c++) p[c] = (16 + System.Math.Sin(c * 144 * Deg) * 13, 16.5 - System.Math.Cos(c * 144 * Deg) * 13);
                i.Stroke(p, 1.5, 1.5);
                break;
            }
            case "compass":
                i.Ring(16, 16, 7, 1.2);
                for (int k = 0; k < 6; k++) i.Ring(16 + System.Math.Cos(k * 60 * Deg) * 7, 16 + System.Math.Sin(k * 60 * Deg) * 7, 7, 1.1);
                break;
            case "squares":
                i.Line("4,4 28,4 28,28 4,28 4,4", 1.6).Line("16,4 28,16 16,28 4,16 16,4", 1.5).Line("10,10 22,10 22,22 10,22 10,10", 1.4).Ring(16, 16, 3.4, 1.4);
                break;
            case "eye":
                i.Curve("2,16 8,10 16,8 24,10 30,16 24,22 16,24 8,22 2,16", 1.7).Ring(16, 16, 5, 1.5).Disc(16, 16, 2.2);
                for (int k = -2; k <= 2; k++) i.Stroke([(16 + k * 5, 5.5 + System.Math.Abs(k) * 1.2), (16 + k * 6.4, 1.5 + System.Math.Abs(k) * 1.7)], 1.3, 0.9);
                break;
            default: throw new System.ArgumentOutOfRangeException(nameof(key), key, "keine Zeichnung");
        }
        return i;
    }

    /// <summary>Ein Buchstabe, den es nirgends gibt: Stamm mit Ästen und Bögen.</summary>
    private static void Letter(Ink i, double x, double y, double h, int seed)
    {
        double w = h * 0.42, pen = System.Math.Max(0.9, h * 0.13);
        int k = (int)(Hashing.Unit(0x7e7, seed, 0, 0) * 8);
        i.Stroke([(x + w * 0.2, y), (x + w * 0.1, y + h)], pen, pen * 0.8);
        if ((k & 1) != 0) i.Stroke([(x + w * 0.2, y + h * 0.1), (x + w, y + h * 0.32), (x + w * 0.15, y + h * 0.55)], pen, pen);
        else i.Stroke([(x + w * 0.15, y + h * 0.45), (x + w, y + h * 0.15)], pen, pen * 0.7);
        if ((k & 2) != 0) i.Stroke([(x + w * 0.15, y + h * 0.55), (x + w, y + h)], pen, pen * 0.7);
        else i.Stroke([(x + w, y + h * 0.4), (x + w * 0.95, y + h), (x + w * 0.1, y + h)], pen, pen * 0.8);
        if ((k & 4) != 0) i.Disc(x + w * 0.7, y - h * 0.08, pen * 0.7);
    }

    /// <summary>Offene Durchgänge eines Irrgartens je Zelle: 1 nach unten, 2 nach rechts. Von jeder Zelle führt genau ein Weg zu jeder anderen.</summary>
    private static int[,] MazeWalls(int n, int seed)
    {
        var open = new int[n, n];
        var seen = new bool[n, n];
        var path = new Stack<(int X, int Y)>();
        path.Push((n / 2, 0));
        seen[n / 2, 0] = true;
        for (int step = 0; path.Count > 0; step++)
        {
            var (x, y) = path.Peek();
            int from = (int)(Hashing.Unit(seed, step, x, y) * 4);
            bool moved = false;
            for (int t = 0; t < 4 && !moved; t++)
            {
                var (dx, dy) = ((from + t) % 4) switch { 0 => (1, 0), 1 => (-1, 0), 2 => (0, 1), _ => (0, -1) };
                int nx = x + dx, ny = y + dy;
                if (nx < 0 || ny < 0 || nx >= n || ny >= n || seen[nx, ny]) continue;
                open[System.Math.Min(x, nx), System.Math.Min(y, ny)] |= dx != 0 ? 2 : 1;
                seen[nx, ny] = moved = true;
                path.Push((nx, ny));
            }
            if (!moved) path.Pop();
        }
        return open;
    }

    // ---------------- Reliefs: Höhen 0–3 ----------------

    private static Ink Raised(string key, int wide, int high)
    {
        var i = new Ink(wide, high).At(1);
        const double Deg = System.Math.PI / 180;
        switch (key)
        {
            case "relief_rosette":
                i.Ring(16, 16, 13.5, 2.4);
                for (int k = 0; k < 8; k++)
                {
                    double a = k * 45 * Deg, c = System.Math.Cos(a), s = System.Math.Sin(a);
                    i.At(k % 2 == 0 ? 2 : 1).Stroke([(16 + c * 4, 16 + s * 4), (16 + c * 7.5, 16 + s * 7.5), (16 + c * 10.5, 16 + s * 10.5)], 5, 3.4);
                }
                i.At(3).Disc(16, 16, 3.6).At(2).Disc(16, 16, 1.3);
                break;
            case "relief_sun":
                for (int k = 0; k < 12; k++)
                {
                    double a = k * 30 * Deg, l = k % 2 == 0 ? 15 : 12.5;
                    i.Stroke([(16 + System.Math.Cos(a) * 8, 16 + System.Math.Sin(a) * 8), (16 + System.Math.Cos(a) * l, 16 + System.Math.Sin(a) * l)], 3.4, 1.6);
                }
                i.At(2).Disc(16, 16, 8).At(3).Ring(16, 16, 6.8, 1.6).At(1).Disc(13, 14.5, 1.2).Disc(19, 14.5, 1.2).Line("13,19 16,20 19,19", 1.3);
                break;
            case "relief_spiral": i.Disc(16, 16, 14.5).At(3).Spiral(16, 16, 0.5, 12.6, 3, 2.4); break;
            case "relief_knot":
                i.At(2).Line("16,3 29,16 16,29 3,16 16,3", 3.6).Ring(16, 16, 8, 3.4);
                foreach (var (x, y) in ((double, double)[])[(10.3, 9.7), (21.7, 9.7), (10.3, 22.3), (21.7, 22.3)]) i.At(3).Disc(x, y, 2.4);
                i.At(3).Disc(16, 16, 2.4);
                break;
            case "relief_braid":
                i.At(1).Box(0, 5, 32, 27).At(2).Box(0, 5, 32, 7).Box(0, 25, 32, 27);
                for (int pass = 0; pass < 2; pass++)
                {
                    var p = new (double, double)[41];
                    for (int k = 0; k <= 40; k++) p[k] = (k - 4, 16 + System.Math.Sin((k - 4) / 16.0 * System.Math.PI + pass * System.Math.PI) * 6);
                    i.At(2 + pass).Stroke(p, 3.8, 3.8);
                }
                { // der untere Strang läuft jedes zweite Mal oben
                    var p = new (double, double)[9];
                    for (int k = 0; k <= 8; k++) p[k] = (12 + k, 16 + System.Math.Sin((12 + k) / 16.0 * System.Math.PI) * 6);
                    i.At(3).Stroke(p, 3.8, 3.8);
                }
                break;
            case "relief_meander":
                i.At(1).Box(0, 5, 32, 27).At(3).Box(0, 5, 32, 7.5).Box(0, 24.5, 32, 27);
                foreach (int x in (int[])[0, 16]) i.At(2).Line($"{x},22 {x + 2},22 {x + 2},10.5 {x + 13},10.5 {x + 13},18.5 {x + 7.5},18.5 {x + 7.5},14.5", 2.1).Line($"{x + 2},22 {x + 16},22", 2.1);
                break;
            case "relief_leaf":
                i.Curve("16,31 16,24 15,17", 2.6).At(2).Blob("16,1 21,5 20,8 27,9 25,14 28,19 21,20 20,25 16,23 12,25 11,20 4,19 7,14 5,9 12,8 11,5");
                i.At(3).Line("16,4 16,24", 1.8).Line("16,13 23,10", 1.4).Line("16,13 9,10", 1.4).Line("16,19 24,18", 1.4).Line("16,19 8,18", 1.4);
                break;
            case "relief_fish":
                i.Curve("1,27 6,25 11,27 16,25 21,27 26,25 31,27", 1.8).At(2).Blob("2,15 8,8 17,7 24,13 24,17 17,22 8,21").Poly("22,15 30,8 28,15 30,22").At(1).Line("13,7 18,3 20,8", 2);
                i.At(3).Curve("9,9 11,15 9,20", 1.6).Line("14,11 16,15 14,19", 1.3).Line("18,12 20,15 18,18", 1.3).Disc(6, 13.5, 1.3);
                break;
            case "relief_bird":
                i.Line("2,28 30,28", 2.4).At(2).Blob("9,12 14,11 21,15 26,21 19,24 12,22 8,17").Blob("5,7 9,5 12,8 12,14 8,14").Poly("23,18 31,25 21,24").At(1).Line("5,8 1,10", 2.2, 1.4).Line("14,23 14,28", 1.6).Line("18,23 18,28", 1.6);
                i.At(3).Blob("13,13 19,15 24,21 17,20").Disc(8.5, 8.5, 1.1);
                break;
            case "relief_face":
                i.At(2).Blob("16,2 24,5 27,13 24,24 16,30 8,24 5,13 8,5").At(3).Line("7,10.5 14,11.5", 2.2).Line("25,10.5 18,11.5", 2.2).Line("16,11 16,18", 2.6, 3.8);
                i.At(1).Disc(11, 14.5, 2.3, 1.5).Disc(21, 14.5, 2.3, 1.5).At(0).Blob("10,22 16,21 22,22 16,26").At(3).Curve("8,26 5,21 5,14", 1.6).Curve("24,26 27,21 27,14", 1.6);
                break;
            case "relief_frame":
                i.At(3).Box(1, 1, 31, 31).At(1).Box(3.5, 3.5, 28.5, 28.5).At(2).Box(6, 6, 26, 26).At(0).Box(8, 8, 24, 24);
                break;
            case "relief_vine":
                i.At(2).Curve("0,20 8,11 16,11 24,21 32,21 40,11 48,11 56,20 64,20", 2.6);
                foreach (var (x, y, s) in ((int, int, int)[])[(11, 20, 1), (25, 11, -1), (41, 20, 1), (54, 11, -1)])
                    i.At(1).Line($"{x},{y - 6 * s} {x},{y}", 1.6).At(2).Blob($"{x},{y - 3 * s} {x + 5},{y - s} {x + 4},{y + 4 * s} {x},{y + 8 * s} {x - 4},{y + 4 * s} {x - 5},{y - s}").At(3).Line($"{x},{y - s} {x},{y + 6 * s}", 1.3);
                foreach (var (x, y) in ((int, int)[])[(18, 25), (33, 8), (48, 25), (4, 8)]) i.At(3).Disc(x, y, 1.8).Disc(x + 3, y + 2, 1.7).Disc(x + 1, y + 4, 1.6);
                break;
            case "relief_tree":
                i.At(2).Curve("31,60 32,48 30,36 33,24", 6.5, 4).Curve("32,40 22,30 14,28", 3.4, 2).Curve("32,36 43,28 50,28", 3.4, 2).Curve("32,28 25,19 22,12", 3, 1.8).Curve("33,27 41,18 42,11", 3, 1.8);
                i.At(1).Curve("31,58 22,60 14,63", 3.4, 2).Curve("33,58 42,60 50,63", 3.4, 2);
                foreach (var (x, y, r) in ((int, int, int)[])[(12, 25, 8), (22, 12, 8), (33, 9, 8), (43, 13, 8), (52, 25, 8), (25, 24, 6), (40, 25, 6)])
                {
                    i.At(1).Disc(x, y, r);
                    for (int k = 0; k < 5; k++) i.At(2).Disc(x + System.Math.Cos(k * 72 * Deg) * r * 0.55, y + System.Math.Sin(k * 72 * Deg) * r * 0.55, 2.1);
                    i.At(3).Disc(x, y, 1.7);
                }
                break;
            case "relief_stag":
                i.At(1).Box(2, 60, 62, 63).Line("24,40 22,50 24,61", 3.4, 2.4).Line("50,38 48,48 52,61", 3.6, 2.4);
                i.At(2).Line("30,41 33,51 31,61", 3.4, 2.4).Line("55,36 58,48 55,61", 3.6, 2.4).Blob("19,36 24,28 34,26 46,27 55,28 60,34 56,42 46,43 34,44 24,44").Blob("16,22 22,19 28,24 33,31 28,41 21,38 18,30");
                i.At(3).Blob("5,25 12,20 19,17 25,19 23,25 15,27 9,29").Blob("44,29 55,29 58,36 52,41 46,38").Blob("23,31 31,30 33,38 27,41");
                i.At(2).Curve("19,18 14,11 17,3", 2.4, 1.6).Curve("15,13 9,10 7,5", 2, 1.4).Curve("23,18 26,9 36,4", 2.4, 1.6).Curve("25,12 24,6 27,2", 2, 1.4).Curve("30,7 37,9 42,6", 2, 1.4).Curve("22,18 29,17 32,13", 2.2, 1.4);
                i.At(1).Disc(15.5, 22, 1.2);
                break;
            case "relief_snake":
                i.At(1).Box(0, 27, 96, 29).At(2).Curve("4,16 12,23 20,18 28,9 38,9 46,18 54,23 62,17 70,9 78,10 84,14", 5.6, 5.2).Curve("4,16 1,11 3,7", 4, 1.6).Blob("80,9 87,8 94,13 93,17 86,19 80,17");
                i.At(3).Curve("8,20 14,21 21,17 28,9 38,9 46,18 54,22.5 62,17 70,9 78,10", 1.8).Disc(88, 11.5, 1.2);
                break;
            default: throw new System.ArgumentOutOfRangeException(nameof(key), key, "kein Relief");
        }
        return i;
    }

    // ---------------- Schnitzereien im Stamm: Höhen 0–3, senkrecht nahtlos, wo der Stamm weitergehen kann ----------------

    private static Ink Carving(int pattern)
    {
        var i = new Ink(1, 1).At(2);
        i.Box(0, 0, 32, 32); // 2 ist das stehen gebliebene Holz
        switch (pattern)
        {
            case 0: // Wellen
                for (int k = -1; k < 5; k++)
                {
                    int y = k * 8 + 3;
                    i.At(0).Curve($"-4,{y + 3} 4,{y} 12,{y + 3} 20,{y + 6} 28,{y + 3} 36,{y}", 2.4).At(3).Curve($"-4,{y + 6} 4,{y + 3} 12,{y + 6} 20,{y + 9} 28,{y + 6} 36,{y + 3}", 1.6);
                }
                break;
            case 1: // Rauten
                for (int y = -16; y <= 32; y += 16)
                {
                    i.At(0).Line($"0,{y + 8} 16,{y - 8} 32,{y + 8} 16,{y + 24} 0,{y + 8}", 1.8);
                    foreach (int x in (int[])[0, 16, 32]) i.At(3).Poly($"{x},{y + (x == 16 ? 11 : 3)} {x + 5},{y + (x == 16 ? 16 : 8)} {x},{y + (x == 16 ? 21 : 13)} {x - 5},{y + (x == 16 ? 16 : 8)}").At(1).Disc(x, y + (x == 16 ? 16 : 8), 1.4);
                }
                break;
            case 2: // Ranke
                i.At(1).Box(4, 0, 28, 32).At(0).Box(3, 0, 4.5, 32).Box(27.5, 0, 29, 32);
                i.At(3).Curve("12,-8 20,0 20,8 12,16 12,24 20,32 20,40", 2.6);
                i.Blob("11,3 16,5 13,9 8,10 7,6").Blob("21,19 25,22 24,26 19,25 17,21").Curve("19,12 24,11 24,7 21,6", 1.5).Curve("13,28 8,27 8,23 11,22", 1.5);
                break;
            case 3: // Schuppen
                for (int row = -1; row < 5; row++)
                for (int k = -1; k < 5; k++)
                {
                    double x = k * 8 + (row % 2 != 0 ? 4 : 0) + 4, y = row * 8;
                    i.At(0).Disc(x, y + 1, 4.6, 8.4).At(2).Disc(x, y + 0.2, 3.8, 7.6).At(3).Disc(x, y - 0.6, 2, 5.6);
                }
                break;
            case 4: // Flechtband
                i.At(0).Box(5, 0, 27, 32).At(3).Box(2, 0, 4, 32).Box(28, 0, 30, 32);
                for (int pass = 0; pass < 3; pass++)
                {
                    int from = pass == 2 ? 12 : -4, n = pass == 2 ? 8 : 40;
                    var p = new (double, double)[n + 1];
                    for (int k = 0; k <= n; k++) p[k] = (16 + System.Math.Sin((from + k) / 16.0 * System.Math.PI + (pass == 1 ? System.Math.PI : 0)) * 7, from + k);
                    i.At(0).Stroke(p, 6.4, 6.4).At(pass == 0 ? 2 : 3).Stroke(p, 4.6, 4.6);
                }
                break;
            case 5: // Windung
                for (int k = -2; k < 4; k++) i.At(0).Line($"-2,{k * 16 + 30} 34,{k * 16 - 6}", 3).At(3).Line($"-2,{k * 16 + 36} 34,{k * 16}", 2);
                break;
            case 6: // Gesicht
                i.At(1).Blob("16,1 25,4 28,13 25,24 16,31 7,24 4,13 7,4").At(3).Line("7,9 14,11", 2.8).Line("25,9 18,11", 2.8).Line("16,10 16,18", 3, 4.6);
                i.At(0).Disc(10.5, 14, 2.6, 1.8).Disc(21.5, 14, 2.6, 1.8).Blob("9,22 16,20.5 23,22 21,27 16,28 11,27").At(3).Disc(10.5, 14, 0.9).Disc(21.5, 14, 0.9).Line("11,22.5 21,22.5", 1.2);
                i.At(0).Line("2,2 2,30", 1.6).Line("30,2 30,30", 1.6);
                break;
            case 7: // Kerbschrift
                i.At(0).Line("0,3 32,3", 1.6).Line("0,29 32,29", 1.6);
                i.Line("5,7 5,25", 2).Line("5,8 10,13 5,17", 1.8).Line("14,7 14,25", 2).Line("14,13 20,8", 1.8).Line("14,19 20,14", 1.8).Line("24,7 24,25", 2).Line("24,7 29,12", 1.8).Line("29,20 24,25", 1.8);
                break;
            case 8: // Säulenfuß
                i.At(3).Box(0, 18, 32, 32).At(0).Box(0, 16.5, 32, 18).Box(0, 26, 32, 27).At(1).Box(0, 14, 32, 16.5);
                for (int x = 2; x < 32; x += 6) i.At(0).Line($"{x + 1},-1 {x + 1},11", 2);
                foreach (int x in (int[])[0, 8, 16, 24, 32]) i.At(1).Poly($"{x},19.5 {x + 3},22.2 {x},25 {x - 3},22.2");
                break;
            default: // Säulenkopf
                i.At(3).Box(0, 0, 32, 5).At(0).Box(0, 5, 32, 6.5).At(1).Box(0, 6.5, 32, 32);
                foreach (int x in (int[])[0, 11, 22, 33]) i.At(3).Blob($"{x - 1},24 {x - 4.5},14 {x},7 {x + 4.5},14 {x + 1},24").At(0).Line($"{x},9 {x},21", 1.2);
                i.At(0).Box(0, 25, 32, 26.5).At(2).Box(0, 26.5, 32, 32);
                for (int x = 2; x < 32; x += 6) i.At(0).Line($"{x + 1},30 {x + 1},33", 2);
                break;
        }
        return i;
    }
}
