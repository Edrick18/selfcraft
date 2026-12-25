using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Werkzeuge und Stoßwaffen aus Metall. Jedes Material formt sie in seinem <see cref="ToolStyle"/>, so erkennt man es schon am Umriss:
/// Kupfer flach, rund und verschnürt; Bronze gegossen und geschwungen mit Rippen, Tülle und Ringen; Eisen kantig mit Bart, Keil und
/// Hammernacken; Stahl schlank und lang mit Dornen, gebogenen Klingen und Stahlfedern am Stiel. Die Köpfe sind als Raster gezeichnet.
/// </summary>
public static partial class Models
{
    /// <summary>
    /// Körper eines geschmiedeten Werkzeugs, oder null, wenn es diese Art nicht gibt. <paramref name="edge"/> ist jede helle Kante, auch Ringe und Nieten;
    /// <paramref name="keen"/> ist das Geschliffene (Schneide, Spitze, Bahn), sonst dieselbe Kachel, angelassen eine eigene mit dem Saum
    /// <paramref name="seam"/> dahinter (Models.Quench.cs), sonst ist der −1.
    /// </summary>
    private static List<ModelBox>? SmithedBody(ToolInfo tool, ToolStyle style, int head, int edge, int grip, int keen, int seam)
    {
        var smith = new Smith(style, head, edge, grip, keen, seam);
        bool drawn = tool.Form switch
        {
            ToolForm.Hatchet => smith.Hatchet(),
            ToolForm.Mattock => smith.Mattock(),
            ToolForm.BroadShovel => smith.BroadShovel(),
            ToolForm.Karst => smith.Karst(),
            ToolForm.Cleaver => smith.Cleaver(),
            ToolForm.Longsword => smith.Longsword(),
            ToolForm.Sledge => smith.Sledge(),
            ToolForm.Sickle => smith.Sickle(),
            ToolForm.Mace => smith.Mace(),
            ToolForm.BattleAxe => smith.BattleAxe(),
            ToolForm.WarPick => smith.WarPick(),
            ToolForm.Halberd => smith.Halberd(),
            ToolForm.GreatAxe => smith.GreatAxe(),
            ToolForm.Pike => smith.Pike(),
            ToolForm.Heavy when tool.Kind == ToolKind.Tongs => smith.Tongs(heavy: true),
            ToolForm.Heavy => smith.Chisel(heavy: true),
            ToolForm.Standard => tool.Kind switch
            {
                ToolKind.Pickaxe => smith.Pickaxe(),
                ToolKind.Axe => smith.Axe(),
                ToolKind.Shovel => smith.Shovel(),
                ToolKind.Hoe => smith.Hoe(),
                ToolKind.Knife => smith.Knife(),
                ToolKind.Sword => smith.Sword(),
                ToolKind.Hammer => smith.Hammer(),
                ToolKind.Scythe => smith.Scythe(),
                ToolKind.Tongs => smith.Tongs(heavy: false),
                ToolKind.Chisel => smith.Chisel(heavy: false),
                ToolKind.Spear => smith.Spear(),
                _ => false,
            },
            _ => false,
        };
        return drawn ? smith.Parts : null;
    }

    private sealed partial class Smith(ToolStyle style, int head, int edge, int grip, int keen, int seam)
    {
        public readonly List<ModelBox> Parts = new();

        private const int Cord = BlockRegistry.TileToolCord;
        private const int Leather = BlockRegistry.TileToolLeather;

        /// <summary>Wie dick ein Kopf ist: Kupfer und Eisen wuchtig, Bronze und Stahl schlanker.</summary>
        private float Thick => style switch { ToolStyle.Hammered => 0.75f, ToolStyle.Cast => 0.55f, ToolStyle.Forged => 0.8f, _ => 0.45f };

        private void B(float x0, float y0, float z0, float x1, float y1, float z1, int tile) => Parts.Add(new ModelBox(x0, y0, z0, x1, y1, z1, tile));

        private void Flat(float x0, float y0, float x1, float y1, float half, int tile) => B(x0, y0, -half, x1, y1, half, tile);

        /// <summary>Dasselbe links und rechts der Mitte (Zangen).</summary>
        private void Pair(float x0, float y0, float x1, float y1, float half, int tile)
        {
            Flat(x0, y0, x1, y1, half, tile);
            Flat(-x1, y0, -x0, y1, half, tile);
        }

        private T Pick<T>(T copper, T bronze, T iron, T steel) =>
            style switch { ToolStyle.Hammered => copper, ToolStyle.Cast => bronze, ToolStyle.Forged => iron, _ => steel };

        /// <summary>
        /// Ein Kopf als Raster: jede Zeile ein Pixel hoch (die erste an <paramref name="top"/>), jede Spalte ein Pixel breit, die
        /// Stielmitte in Spalte <paramref name="axis"/>. Zeichen: # Körper, = Rippe, - dünnes Blatt, + Schneide, T Tülle oder Haus,
        /// o heller Ring, h helle Kante ohne Schliff (Parierhaken, Stielende), c Schnur, w Holz; Punkt ist leer. Gleiche Läufe übereinander werden ein Quader.
        /// </summary>
        private void Draw(float top, float axis, string[] rows, float depth = 0)
        {
            if (seam >= 0) rows = Ground(rows);
            var open = new List<(int From, int To, char C, int Row)>();
            for (int r = 0; r <= rows.Length; r++)
            {
                var runs = new List<(int From, int To, char C)>();
                if (r < rows.Length)
                    for (int i = 0, j; i < rows[r].Length; i = j)
                    {
                        for (j = i + 1; j < rows[r].Length && rows[r][j] == rows[r][i]; j++) { }
                        if (rows[r][i] != '.') runs.Add((i, j, rows[r][i]));
                    }
                for (int k = open.Count - 1; k >= 0; k--)
                {
                    var o = open[k];
                    if (runs.Contains((o.From, o.To, o.C))) continue;
                    var (tile, half) = Paint(o.C, depth);
                    float x0 = o.From - axis - 0.5f, x1 = o.To - axis - 0.5f;
                    if ("<>^v".IndexOf(o.C) is >= 0 and var side) Keen(x0, top - r, x1, top - o.Row, half, side);
                    else Flat(x0, top - r, x1, top - o.Row, half, tile);
                    open.RemoveAt(k);
                }
                foreach (var run in runs)
                    if (!open.Any(o => o.From == run.From && o.To == run.To && o.C == run.C))
                        open.Add((run.From, run.To, run.C, r));
            }
        }

        /// <summary>
        /// Angelassen: Wo im Raster die Schneide an den Körper grenzt, sagt das Zeichen, auf welcher Seite er liegt (&lt; links, &gt; rechts, ^ oben,
        /// v unten): Dorthin kommt der Saum. Von einer breiten Bahn läuft nur die äußere Spalte an, die innere bleibt blank (h).
        /// </summary>
        private static string[] Ground(string[] rows)
        {
            char At(int r, int i) => r >= 0 && r < rows.Length && i >= 0 && i < rows[r].Length ? rows[r][i] : '.';
            bool Body(int r, int i) => "#=-T".Contains(At(r, i));
            char Seen(int r, int i)
            {
                if (At(r, i) != '+') return At(r, i);
                foreach (var (side, back) in new[] { ('<', -1), ('>', 1) })
                {
                    if (Body(r, i + back)) return At(r, i - back) == '+' ? 'h' : side;
                    if (At(r, i + back) == '+' && Body(r, i + 2 * back)) return side;
                }
                return Body(r - 1, i) ? '^' : Body(r + 1, i) ? 'v' : '+';
            }
            return [.. rows.Select((row, r) => string.Concat(row.Select((_, i) => Seen(r, i))))];
        }

        /// <summary>
        /// Ein Stück Schneide, Spitze oder Bahn; der Körper liegt links, rechts, oben oder unten (<paramref name="side"/> 0 bis 3). Angelassen läuft sie
        /// vorn strohgelb und dahinter blassblau an, zum Körper hin bleibt sie blank.
        /// </summary>
        private void Keen(float x0, float y0, float x1, float y1, float half, int side)
        {
            foreach (var b in Models.Keen(new(x0, y0, -half, x1, y1, half, keen), edge, seam, side)) Parts.Add(b);
        }

        private (int Tile, float Half) Paint(char c, float depth)
        {
            float t = depth > 0 ? depth : Thick;
            return c switch
            {
                '#' => (head, t),
                '=' => (head, t + 0.35f),
                '-' => (head, t * 0.55f),
                '+' or '<' or '>' or '^' or 'v' => (keen, depth > 0 ? depth + 0.2f : MathF.Min(0.3f, t * 0.45f)),
                'h' => (edge, depth > 0 ? depth + 0.2f : MathF.Min(0.3f, t * 0.45f)),
                'T' => (head, MathF.Max(1.05f, t + 0.1f)),
                'o' => (edge, MathF.Max(1.15f, t + 0.2f)),
                'c' => (Cord, MathF.Max(1.15f, t + 0.25f)),
                'w' => (grip, 0.85f),
                _ => throw new ArgumentException($"unbekanntes Zeichen im Raster: {c}"),
            };
        }

        /// <summary>Stiel mit Lederwicklung über der Faust. Bronze hat einen Ring, Stahl eine Kappe und Federn mit Nieten.</summary>
        private void Shaft(float top)
        {
            B(-0.8f, -10.25f, -0.8f, 0.8f, top, 0.8f, grip);
            B(-1, -11.25f, -1, 1, -10.25f, 1, style == ToolStyle.Refined ? head : grip);
            B(-0.95f, -3, -0.95f, 0.95f, -1, 0.95f, Leather);
            if (style == ToolStyle.Cast) B(-1.05f, -10.25f, -1.05f, 1.05f, -9.5f, 1.05f, edge);
            if (style != ToolStyle.Refined) return;
            foreach (float s in new[] { -1f, 1f })
            {
                B(-0.35f, -0.5f, MathF.Min(0.8f * s, 1.02f * s), 0.35f, MathF.Max(0, top - 2), MathF.Max(0.8f * s, 1.02f * s), head);
                B(-0.25f, 0.25f, MathF.Min(1.02f * s, 1.2f * s), 0.25f, 0.75f, MathF.Max(1.02f * s, 1.2f * s), edge);
            }
        }

        /// <summary>Kurzer Griff der Messer und Meißel.</summary>
        private void Hilt()
        {
            B(-0.8f, -9.25f, -0.7f, 0.8f, -0.5f, 0.7f, Pick(grip, head, grip, grip));
            B(-1, -10.25f, -0.85f, 1, -9.25f, 0.85f, head);
            B(-0.95f, -5.25f, -0.85f, 0.95f, -1, 0.85f, Leather);
            if (style == ToolStyle.Hammered) B(-0.95f, -8.25f, -0.85f, 0.95f, -7.25f, 0.85f, Cord);
            if (style == ToolStyle.Cast) B(-1.5f, -11.25f, -0.7f, 1.5f, -10.25f, 0.7f, edge);
        }

        // ---------------- Schneiden ----------------

        public bool Axe()
        {
            Shaft(Pick(9f, 8.5f, 9f, 10f));
            Draw(Pick(10f, 9f, 10f, 11f), Pick(3f, 2f, 2.5f, 3f), Pick<string[]>(
            [
                "...w.....",
                "..c##..+.",
                "..c####++",
                ".#######+",
                ".#######+",
                "..c####++",
                "..c##..+.",
            ],
            [
                ".ooo+++.",
                ".TTT.##+",
                "oTTT##=+",
                "oTTT##=+",
                ".TTT.##+",
                "....+++.",
                ".ooo....",
            ],
            [
                "..ww...",
                ".#TT##+",
                "##TT##+",
                "##TT##+",
                ".#TT##+",
                "....##+",
                ".....#+",
                ".....#+",
                ".....+.",
            ],
            [
                "...h....",
                "...#..+.",
                "..TTT#+.",
                "++TTT##+",
                "..TTT##+",
                "..TTT.#+",
                "......#+",
                "......+.",
            ]));
            return true;
        }

        public bool Hatchet()
        {
            Shaft(Pick(7f, 8.5f, 8f, 8f));
            Draw(Pick(8f, 9f, 9f, 9f), Pick(2f, 2f, 3f, 3f), Pick<string[]>(
            [
                "..w....",
                ".#c##+.",
                "##c##++",
                "##c##++",
                ".#c##+.",
            ],
            [
                ".ooo...",
                ".TTT.++",
                "#TTT##+",
                "#TTT##+",
                ".TTT.++",
                ".ooo...",
            ],
            [
                "...w...",
                "##TTT+.",
                "##TTT#+",
                "##TTT#+",
                ".....#+",
                ".....+.",
            ],
            [
                "...h..+",
                "..TTT#+",
                "++TTT#+",
                "..TTT#+",
                "......+",
            ]));
            return true;
        }

        public bool Cleaver()
        {
            Hilt();
            Draw(Pick(9.5f, 9.5f, 9.5f, 10.5f), 2, Pick<string[]>(
            [
                ".###+.",
                "#####+",
                "#####+",
                "#####+",
                "#####+",
                "#####+",
                "#####+",
                ".####+",
                "..##+.",
                "..##..",
            ],
            [
                ".+###+",
                "##.##+",
                "##.##+",
                "#####+",
                ".####+",
                ".###+.",
                ".###+.",
                ".##+..",
                ".##+..",
                ".oo...",
            ],
            [
                "#####+",
                "#.###+",
                "#####+",
                "#####+",
                "#####+",
                "#####+",
                "#####+",
                "..##..",
                "..##..",
                "..##..",
            ],
            [
                "...#+.",
                "..##+.",
                ".###+.",
                ".###+.",
                ".=##+.",
                ".=##+.",
                ".=##+.",
                ".=##+.",
                ".=##+.",
                ".=##+.",
                ".o##o.",
            ]));
            return true;
        }

        public bool Knife()
        {
            Hilt();
            Draw(Pick(9.5f, 9.5f, 10.5f, 10.5f), 2, Pick<string[]>(
            [
                "..+..",
                ".+#+.",
                ".+#+.",
                "+###+",
                "+###+",
                ".+#+.",
                ".+#+.",
                ".###.",
                ".#o#.",
                ".###.",
            ],
            [
                "....+",
                "...=+",
                "..=#+",
                "..=#+",
                ".=##+",
                ".=##+",
                ".=#+.",
                ".=#+.",
                ".=#+.",
                "ooooo",
            ],
            [
                "...+.",
                "..#+.",
                ".##+.",
                "###+.",
                "###+.",
                "###+.",
                "###+.",
                "###+.",
                "###+.",
                "###+.",
                "#####",
            ],
            [
                "..+..",
                "..++.",
                ".#=+.",
                ".#=+.",
                ".#=+.",
                ".#=+.",
                ".#=+.",
                ".#=+.",
                ".#=+.",
                "o#=+o",
                "o###o",
            ]));
            return true;
        }

        /// <summary>Griff der Schwerter; Bronze mit Scheibenknauf, Stahl mit Handbügel.</summary>
        private void SwordGrip(float bottom)
        {
            B(-0.75f, bottom, -0.7f, 0.75f, -4.5f, 0.7f, Leather);
            switch (style)
            {
                case ToolStyle.Hammered:
                    B(-1, bottom - 1, -0.9f, 1, bottom, 0.9f, head);
                    break;
                case ToolStyle.Cast:
                    B(-2.25f, bottom - 1, -0.9f, 2.25f, bottom, 0.9f, head);
                    B(-1.25f, bottom - 1.5f, -0.6f, 1.25f, bottom - 1, 0.6f, edge);
                    B(-0.95f, -7.25f, -0.85f, 0.95f, -6.5f, 0.85f, edge);
                    break;
                case ToolStyle.Forged:
                    B(-1.25f, bottom - 1.5f, -1, 1.25f, bottom, 1, head);
                    break;
                default:
                    B(-1.1f, bottom - 1.25f, -0.9f, 1.1f, bottom, 0.9f, head);
                    B(2.25f, bottom - 0.25f, -0.35f, 3, -4.5f, 0.35f, head);
                    B(1.1f, bottom - 1, -0.35f, 2.25f, bottom - 0.25f, 0.35f, head);
                    break;
            }
        }

        public bool Sword()
        {
            SwordGrip(-9.25f);
            Draw(Pick(8.5f, 10.5f, 10.5f, 10.5f), 3, Pick<string[]>(
            [
                "...+...",
                "..+#+..",
                "..+=+..",
                "..+=+..",
                ".+#=#+.",
                ".+#=#+.",
                ".+#=#+.",
                ".+#=#+.",
                ".+#=#+.",
                "..+=+..",
                "..+=+..",
                ".#o=o#.",
                ".#####.",
            ],
            [
                "...+...",
                "..+=+..",
                ".+#=#+.",
                ".+#=#+.",
                ".+#=#+.",
                "..+=+..",
                "..+=+..",
                "..+=+..",
                "..+=+..",
                "..+=+..",
                "..+=+..",
                "..+=+..",
                "..+=+..",
                ".##=##.",
                "oo###oo",
            ],
            [
                "...+...",
                "..+#+..",
                "..+=+..",
                "..+=+..",
                "..+=+..",
                "..+=+..",
                "..+=+..",
                "..+=+..",
                "..+=+..",
                "..+=+..",
                "..+=+..",
                "..+=+..",
                "..+=+..",
                "..+=+..",
                "#######",
            ],
            [
                ".+.....",
                ".++....",
                "..#+...",
                "..#+...",
                "..#=+..",
                "..#=+..",
                "..#=+..",
                "..#=+..",
                "..#=+..",
                "..#=+..",
                "..#=+..",
                "..#=+..",
                "..#=+..",
                "..#=+..",
                ".o###o.",
            ]));
            return true;
        }

        public bool Longsword()
        {
            SwordGrip(-9.75f);
            Draw(12.5f, 4, Pick<string[]>(
            [
                "....+....",
                "...+#+...",
                "...+=+...",
                "...+=+...",
                "..+#=#+..",
                "..+#=#+..",
                "..+#=#+..",
                "..+#=#+..",
                "..+#=#+..",
                "..+#=#+..",
                "...+=+...",
                "...+=+...",
                "...+=+...",
                "...+=+...",
                "...+=+...",
                ".##o#o##.",
                "..#####..",
            ],
            [
                "....+....",
                "...+=+...",
                "...+=+...",
                "..+#=#+..",
                "..+#=#+..",
                "..+#=#+..",
                "..+#=#+..",
                "...+=+...",
                "...+=+...",
                "...+=+...",
                "...+=+...",
                "...+=+...",
                "...+=+...",
                "...+=+...",
                "..+#=#+..",
                ".o##=##o.",
                "oo.....oo",
            ],
            [
                "....+....",
                "...+#+...",
                "...+=+...",
                "...+=+...",
                "...+=+...",
                "...+=+...",
                "...+=+...",
                "...+=+...",
                "...+=+...",
                "...+=+...",
                "...+=+...",
                "...+=+...",
                "...+=+...",
                "...+=+...",
                "...+=+...",
                "...+=+...",
                "#########",
            ],
            [
                "....+....",
                "...+=+...",
                "...+=+...",
                "...+=+...",
                "...+=+...",
                "...+=+...",
                "...+=+...",
                "...+=+...",
                "...+=+...",
                "...+=+...",
                "...+=+...",
                ".hh#=#hh.",
                "..h###h..",
                "...###...",
                "...###...",
                "o..###..o",
                ".ooooooo.",
            ]));
            return true;
        }

        // ---------------- Spitzen und Grabwerkzeuge ----------------

        public bool Pickaxe()
        {
            Shaft(Pick(8f, 9.5f, 9f, 9f));
            Draw(Pick(9f, 10f, 10f, 10f), 5, Pick<string[]>(
            [
                ".....w.....",
                "++###c###++",
                "+####c####+",
                "....ccc....",
            ],
            [
                "....ooo....",
                "...#TTT#...",
                ".###TTT###.",
                "##..TTT..##",
                "+...ooo...+",
            ],
            [
                ".....w......",
                ".##.TTT.....",
                "####TTT####.",
                ".##.TTT.###.",
                ".........#++",
                "..........++",
                "...........+",
            ],
            [
                ".....h.....",
                "...##T##...",
                ".####T####.",
                "+##.TTT.##+",
                "+.........+",
            ]));
            return true;
        }

        public bool Mattock()
        {
            Shaft(Pick(8f, 9.5f, 9f, 9f));
            Draw(Pick(9f, 10f, 10f, 11f), 5, Pick<string[]>(
            [
                ".....w.....",
                "..###c####.",
                ".####c...##",
                ".##..c....+",
                ".++........",
            ],
            [
                ".....ooo...",
                "..###TTT#..",
                ".##..TTT##.",
                "##...ooo.##",
                "##........+",
                "++.........",
            ],
            [
                ".....w......",
                "..##TTT###..",
                ".###TTT..##.",
                ".##.......++",
                "###.........",
                "###.........",
                "+++.........",
            ],
            [
                ".....h......",
                ".....#......",
                "...##T####..",
                ".####TT.###.",
                ".##.......#+",
                ".##........+",
                "++..........",
            ]));
            return true;
        }

        public bool Shovel()
        {
            Shaft(3);
            Draw(Pick(10f, 11f, 11f, 11.5f), 4, Pick<string[]>(
            [
                "...+++...",
                "..+###+..",
                "..+###+..",
                "..+###+..",
                "..+###+..",
                "..#####..",
                "...ccc...",
                "...ccc...",
            ],
            [
                "....+....",
                "...+=+...",
                "..+#=#+..",
                ".+##=##+.",
                ".+##=##+.",
                "..+#=#+..",
                "...TTT...",
                "...ooo...",
            ],
            [
                "....+....",
                "...+#+...",
                "..+###+..",
                ".+#####+.",
                ".+#####+.",
                ".#######.",
                "...TTT...",
                "...###...",
            ],
            [
                "...+++...",
                "..+#=#+..",
                "..+#=#+..",
                "..+#=#+..",
                "..+#=#+..",
                "..+#=#+..",
                "..+#=#+..",
                "..##=##..",
                "...TTT...",
            ]));
            return true;
        }

        public bool BroadShovel()
        {
            Shaft(3);
            Draw(Pick(9f, 9f, 10f, 10.5f), 4, Pick<string[]>(
            [
                ".+++++++.",
                "+#######+",
                "+#######+",
                "+#######+",
                ".#######.",
                "...ccc...",
                "...ccc...",
            ],
            [
                "++.....++",
                "+##+++##+",
                "+###=###+",
                ".+##=##+.",
                "..+#=#+..",
                "...TTT...",
                "...ooo...",
            ],
            [
                ".+++++++.",
                ".#-----#.",
                "##-----##",
                "##-----##",
                "#########",
                "..#TTT#..",
                "...TTT...",
            ],
            [
                "...+++...",
                ".++###++.",
                "+#######+",
                "+#=###=#+",
                "+#=###=#+",
                "+#######+",
                "..=TTT=..",
                "...TTT...",
            ]));
            return true;
        }

        public bool Hoe()
        {
            Shaft(Pick(8f, 8.5f, 9f, 8.5f));
            Draw(Pick(9f, 9f, 10f, 9.5f), 1, Pick<string[]>(
            [
                ".w.....",
                "ccc###.",
                "ccc####",
                "....###",
                "....###",
                "....+++",
            ],
            [
                "TTT##..",
                "TTT.##.",
                "ooo..##",
                ".....##",
                "....##+",
                "...++..",
            ],
            [
                ".w.....",
                "TTT###.",
                "TTT..##",
                ".....##",
                "....###",
                "...####",
                "...++++",
            ],
            [
                ".h.....",
                "TTT###.",
                "TTT..##",
                "....###",
                "....+#+",
                ".....+.",
            ]));
            return true;
        }

        public bool Karst()
        {
            Shaft(9);
            Draw(10, 4, Pick<string[]>(
            [
                "....w....",
                "#########",
                "##.ccc.##",
                "##.....##",
                "##.....##",
                "++.....++",
            ],
            [
                "...ooo...",
                ".##TTT##.",
                "##.TTT.##",
                "#...#...#",
                "#...#...#",
                "+...+...+",
            ],
            [
                "....w....",
                "#########",
                "#.#TTT#.#",
                "#.#...#.#",
                "#.#...#.#",
                "+.+...+.+",
            ],
            [
                "....h....",
                "#########",
                "#.#.#.#.#",
                "#.#.#.#.#",
                "#.#.#.#.#",
                "#.#.h.#.#",
                "+.+...+.+",
            ]));
            return true;
        }

        // ---------------- Schlagen ----------------

        public bool Hammer()
        {
            Shaft(Pick(9f, 9f, 8.5f, 8.5f));
            Draw(Pick(10f, 10f, 9.5f, 9f), 4, Pick<string[]>(
            [
                "....w....",
                "..##c##..",
                "+###c###+",
                "+###c###+",
                "..##c##..",
                "....c....",
            ],
            [
                "...ooo...",
                ".#o###o#.",
                "+#o###o#+",
                "+#o###o#+",
                ".#o###o#.",
                "...TTT...",
                "...ooo...",
            ],
            [
                "....w....",
                "++#####++",
                "++#####++",
                "++#####++",
                "++#####++",
            ],
            [
                "++........",
                "++##TTT...",
                "++##TTT###",
                "++##TTT...",
                "++........",
            ]), depth: 1.5f);
            return true;
        }

        public bool Sledge()
        {
            Shaft(8.5f);
            Draw(Pick(10f, 9f, 9f, 9f), 4, Pick<string[]>(
            [
                "..+###+..",
                ".###c###.",
                "+###c###+",
                "+###c###+",
                ".###c###.",
                "..+###+..",
            ],
            [
                ".o#####o.",
                "+o#####o+",
                "+o#####o+",
                "+o#####o+",
                ".o#####o.",
            ],
            [
                "+#c###c#+",
                "+#c###c#+",
                "+#c###c#+",
                "+#c###c#+",
                "+#c###c#+",
            ],
            [
                ".h.....h.",
                "++#####++",
                "++#####++",
                "++#####++",
                ".h.....h.",
            ]), depth: 2.3f);
            return true;
        }

        // ---------------- Sense, Sichel ----------------

        public bool Scythe()
        {
            B(-0.7f, -11.25f, -0.7f, 0.7f, 6.5f, 0.7f, grip);
            B(-2.2f, -3.5f, -0.5f, -0.7f, -2.5f, 0.5f, grip); // Seitengriff
            B(-0.95f, -3, -0.95f, 0.95f, -1, 0.95f, Leather);
            if (style == ToolStyle.Refined) B(-2.2f, 1.5f, -0.5f, -0.7f, 2.5f, 0.5f, grip); // zweiter Griff
            Draw(Pick(8f, 9f, 7.5f, 7f), 1, Pick<string[]>(
            [
                "ccc###...",
                "ccc#####.",
                "...+++##.",
                "......++.",
            ],
            [
                "...###...",
                "oTT#=##..",
                "oTT+..##.",
                "......=#.",
                "......+#.",
                ".......+.",
            ],
            [
                "TTT###....",
                "TTT++###..",
                "....++###.",
                "......++#.",
                "........+.",
            ],
            [
                "TTT====...",
                "TTT++++==.",
                ".......++=",
                ".........+",
            ]));
            return true;
        }

        public bool Sickle()
        {
            B(-0.8f, -10.25f, -0.7f, 0.8f, -0.5f, 0.7f, grip);
            B(-1, -11.25f, -0.85f, 1, -10.25f, 0.85f, grip);
            B(-0.95f, -5.25f, -0.85f, 0.95f, -3, 0.85f, Leather);
            B(-1, -2, -0.9f, 1, -0.75f, 0.9f, Pick(Cord, edge, head, head));
            Draw(Pick(9f, 10f, 10f, 9.5f), 4, Pick<string[]>(
            [
                "..####...",
                ".##++##..",
                ".+....##.",
                ".......##",
                ".......##",
                "......##.",
                ".....##..",
                "....##...",
                "....#....",
                "....#....",
            ],
            [
                "...===...",
                ".o#..==..",
                ".o+...==.",
                ".......=#",
                ".......=#",
                ".......=#",
                "......=#.",
                ".....=#..",
                "....=#...",
                "....=....",
                "....=....",
            ],
            [
                "....###..",
                "..###.##.",
                ".##....##",
                "+#......#",
                "+......##",
                "......##.",
                ".....##..",
                "....##...",
                "....#....",
                "....#....",
                "....#....",
            ],
            [
                "..====...",
                ".==..==..",
                "==....==.",
                "+......=.",
                "+......==",
                "........=",
                ".......==",
                ".....===.",
                "....==...",
                "....=....",
            ]));
            return true;
        }

        // ---------------- Schmiedewerkzeug ----------------

        public bool Tongs(bool heavy)
        {
            float z = heavy ? 0.85f : 0.5f, w = heavy ? 1.2f : 1;
            void P(float x0, float y0, float x1, float y1, int tile) => Pair(x0 * w, y0, x1 * w, y1, z, tile);
            switch (style)
            {
                case ToolStyle.Hammered: // gerade Schenkel, runde Backen
                    P(0.5f, -10.5f, 1.7f, 3.5f, head);
                    P(1.1f, 3.5f, 2.4f, 6.5f, head);
                    P(0.6f, 6.5f, 2, 8, edge);
                    Flat(-1.7f * w, -1, 1.7f * w, 0.5f, z + 0.4f, edge);
                    break;
                case ToolStyle.Cast: // Ringe als Griffe, runde Zange
                    P(0.5f, -8.25f, 1.5f, 3, head);
                    P(1.5f, -10, 2.6f, -8.25f, head);
                    P(0.5f, -10, 1.5f, -9, head);
                    P(1, 3, 2.2f, 4.25f, head);
                    P(2.2f, 4.25f, 3.2f, 7.25f, head);
                    P(0.6f, 7.25f, 2.2f, 8.5f, edge);
                    Flat(-1.4f * w, -0.75f, 1.4f * w, 0.75f, z + 0.6f, edge);
                    break;
                case ToolStyle.Forged: // kantige Flachbacken mit Haken, Vierkantniet
                    P(0.5f, -10.5f, 1.7f, 4, head);
                    P(1.2f, 4, 2.6f, 6, head);
                    P(1.2f, 6, 2.6f, 7, edge);
                    P(0.25f, 6, 1.2f, 9, edge);
                    Flat(-2.1f * w, -1.25f, 2.1f * w, 0.75f, z + 0.45f, head);
                    break;
                default: // lange Nadelbacken, umgebogene Griffenden
                    P(0.6f, -10, 1.4f, 3, head);
                    P(1.4f, -10, 2.6f, -9, head);
                    P(1.9f, -9, 2.6f, -7.5f, head);
                    P(0.9f, 3, 1.9f, 5, head);
                    P(0.25f, 5, 1.1f, 10, edge);
                    Flat(-1.5f * w, -0.75f, 1.5f * w, 0.5f, z + 0.35f, edge);
                    break;
            }
            if (heavy) Flat(-2.9f, -6.5f, 2.9f, -5, z + 0.35f, Cord); // Klemmring
            return true;
        }

        public bool Chisel(bool heavy)
        {
            Hilt();
            float w = heavy ? 1.4f : 1, z = heavy ? 1.7f : 1;
            void P(float half, float y0, float y1, float deep, int tile) => Flat(-half * w, y0, half * w, y1, deep * z, tile);
            if (heavy) B(-1.5f, -11.25f, -1.3f, 1.5f, -10.25f, 1.3f, head); // Schlagkappe
            switch (style)
            {
                case ToolStyle.Hammered: // Flachmeißel, unten verschnürt, läuft breit aus
                    P(1.1f, -0.5f, 0.75f, 0.9f, Cord);
                    P(0.75f, 0.75f, 5.5f, 0.55f, head);
                    P(1.1f, 5.5f, 6.75f, 0.45f, head);
                    P(1.5f, 6.75f, 8, 0.3f, edge);
                    break;
                case ToolStyle.Cast: // Tüllenmeißel mit Ringen und runder Schneide
                    P(1.2f, -0.5f, 0.5f, 1.1f, edge);
                    P(0.95f, 0.5f, 2.75f, 0.85f, head);
                    P(1.2f, 2.75f, 3.5f, 1.1f, edge);
                    P(0.5f, 3.5f, 6.25f, 0.45f, head);
                    P(1.75f, 6.25f, 7.25f, 0.35f, head);
                    Flat(-1.75f * w, 7.25f, -0.75f * w, 8.25f, 0.3f * z, edge);
                    Flat(0.75f * w, 7.25f, 1.75f * w, 8.25f, 0.3f * z, edge);
                    break;
                case ToolStyle.Forged: // vierkantiger Meißel mit Bund
                    P(1.2f, -0.5f, 0.5f, 1.1f, head);
                    P(0.7f, 0.5f, 6, 0.7f, head);
                    P(0.95f, 6, 7, 0.5f, head);
                    Keen(-0.95f * w, 7, 0.95f * w, 8.25f, 0.3f * z, 3);
                    break;
                default: // schlank mit schräger Schneide
                    P(1.3f, -0.5f, 0.25f, 1.1f, head);
                    P(0.45f, 0.25f, 5.75f, 0.45f, head);
                    P(0.8f, 5.75f, 6.75f, 0.4f, head);
                    Keen(-1.4f * w, 6.75f, 1.4f * w, 8, 0.3f * z, 3);
                    Flat(-1.4f * w, 8, 0.4f * w, 9, 0.3f * z, keen);
                    break;
            }
            return true;
        }

        // ---------------- Stoßwaffen ----------------

        public bool Spear()
        {
            B(-0.6f, -11.25f, -0.6f, 0.6f, 6, 0.6f, grip);
            if (style == ToolStyle.Refined) B(-0.85f, -11.25f, -0.85f, 0.85f, -10, 0.85f, head); // Lanzenschuh
            Draw(Pick(12f, 12.5f, 12.5f, 12.5f), 2, Pick<string[]>(
            [
                "..+..",
                ".+#+.",
                ".+#+.",
                "+###+",
                "+###+",
                "+###+",
                ".ccc.",
            ],
            [
                "..+..",
                ".+=+.",
                ".+=+.",
                "+#=#+",
                "+#=#+",
                ".+=+.",
                "o.T.o",
                ".ooo.",
            ],
            [
                "..+..",
                ".+#+.",
                ".+=+.",
                ".+=+.",
                ".+=+.",
                "..=..",
                "##T##",
                "..T..",
                "..T..",
            ],
            [
                "..+..",
                "..=..",
                ".+=+.",
                "+.=.+",
                "+.=.+",
                "+.=.+",
                "##=##",
                ".TTT.",
                ".ooo.",
            ]));
            return true;
        }
    }
}
