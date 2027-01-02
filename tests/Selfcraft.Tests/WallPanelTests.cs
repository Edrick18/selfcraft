using Selfcraft.Core.Content;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Große Bilder für Wände und Böden: Sie schließen aneinander an, sehen im Mittel aus wie die einzelne Kachel und wiederholen sich nicht von Block zu Block.</summary>
public static class WallPanelTests
{
    private const int N = TextureAtlas.TileSize;

    private static byte[] Pixels(int tile) => TextureAtlas.BuildTileRgba(tile);

    private static double Grey(byte[] d, int x, int y) => 0.299 * d[(y * N + x) * 4] + 0.587 * d[(y * N + x) * 4 + 1] + 0.114 * d[(y * N + x) * 4 + 2];

    private static double Mean(byte[] d)
    {
        double sum = 0;
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) sum += Grey(d, x, y);
        return sum / (N * N);
    }

    [Test]
    public static void PanelsFillTheirPlaceInTheAtlas()
    {
        int next = BlockRegistry.TilePanels0;
        foreach (var p in WallPanels.All)
        {
            Assert.Equal(next, p.First, $"Bild zu Kachel {p.Tile} schließt an das vorige an");
            next += p.Wide * p.High;
            Assert.True(p.Tile < BlockRegistry.TilePanels0, $"Kachel {p.Tile} ist selbst kein Bildteil");
            Assert.Equal(p, WallPanels.Of(p.Tile), $"Bild zu Kachel {p.Tile}");
            for (int part = p.First; part < next; part++) Assert.Equal(p, WallPanels.Owner(part), $"Teil {part}");
        }
        Assert.Equal(BlockRegistry.TileKilnware0, next, "hinter den Bildern beginnen die Kacheln des Pakets Kiln");
        Assert.Equal(WallPanels.All.Count, WallPanels.All.Select(p => p.Tile).Distinct().Count(), "keine Kachel hat zwei Bilder");
        Assert.Equal(null, WallPanels.Of(BlockRegistry.TileGrassTop), "Gras hat keins");
    }

    [Test]
    public static void NeighbouringPartsMeetWithoutASeam()
    {
        // Unterschied von Spalte zu Spalte (oder Zeile zu Zeile): An der Naht darf er die stärkste gewöhnliche Spalte nur wenig übertreffen; auf dem Rand liegt
        // manchmal eine Fuge. Als Gegenprobe dasselbe mit falschen Nachbarn: Davon muss die Grenze viele finden, sonst prüfte sie nichts.
        const double limit = 1.25;
        int wrong = 0, sides = 0;
        foreach (var p in WallPanels.All)
        {
            var parts = Enumerable.Range(p.First, p.Wide * p.High).Select(Pixels).ToArray();
            void Check(bool down)
            {
                int tiles = down ? p.High : p.Wide, lanes = down ? p.Wide : p.High;
                byte[] Part(int lane, int t) => parts[down ? t % p.High * p.Wide + lane : lane * p.Wide + t % p.Wide];
                double At(byte[] d, int at, int k) => down ? Grey(d, k, at) : Grey(d, at, k);
                // von Spalte i des Teils t zu Spalte j des Teils u, gemittelt über alle Reihen
                double Step(int t, int i, int u, int j)
                {
                    double sum = 0;
                    for (int lane = 0; lane < lanes; lane++)
                        for (int k = 0; k < N; k++) sum += System.Math.Abs(At(Part(lane, u), j, k) - At(Part(lane, t), i, k));
                    return sum / (lanes * N);
                }
                double most = 0;
                if (p.Tile == BuildBlocks.Tile(BuildBlocks.TileCorroded)) // ein Blech je Block: Der Stoß sitzt mit Absicht auf dem Rand und darf so stark sein wie in der einzelnen Kachel
                {
                    var one = Pixels(p.Tile);
                    most = Enumerable.Range(0, N).Average(k => System.Math.Abs(At(one, 0, k) - At(one, N - 1, k)));
                }
                for (int t = 0; t < tiles; t++) for (int i = 0; i < N - 1; i++) most = System.Math.Max(most, Step(t, i, t, i + 1));
                for (int t = 0; t < tiles; t++)
                {
                    double seam = Step(t, N - 1, t + 1, 0);
                    Assert.True(seam <= most * limit, $"Kachel {p.Tile}: Naht nach {(down ? "unten" : "rechts")} hinter Teil {t}: {seam:0.0}, sonst höchstens {most:0.0}");
                }
                if (tiles < 2) return;
                sides++;
                if (Enumerable.Range(0, tiles).Any(t => Step(t, N - 1, t, 0) > most * limit)) wrong++;
            }
            if (p.Lie != WallPanels.Lie.Posts) Check(false);
            if (p.Lie != WallPanels.Lie.Rows) Check(true);
        }
        Assert.True(wrong * 4 > sides, $"Gegenprobe: nur {wrong} von {sides} falsch aneinandergesetzten Bildern fallen auf");
    }

    [Test]
    public static void PanelsKeepTheMeanOfTheirTile()
    {
        // Symbole, Möbel und das Fernland zeigen die einzelne Kachel: Beide müssen im Mittel dieselbe Farbe haben
        foreach (var p in WallPanels.All)
        {
            double one = Mean(Pixels(p.Tile));
            var all = Enumerable.Range(p.First, p.Wide * p.High).Select(t => Mean(Pixels(t))).ToArray();
            Assert.True(System.Math.Abs(all.Average() / one - 1) < 0.06, $"Kachel {p.Tile}: das Bild ist im Mittel {all.Average():0.0} hell, die Kachel {one:0.0}");
            foreach (double part in all) Assert.True(System.Math.Abs(part / all.Average() - 1) < 0.17, $"Kachel {p.Tile}: ein Teil ist {part:0.0} hell, das Bild {all.Average():0.0}");
        }
    }

    [Test]
    public static void WallsDoNotRepeatFromBlockToBlock()
    {
        foreach (var p in WallPanels.All)
        {
            var seen = new HashSet<int>();
            int same = 0;
            for (int x = -6; x < 6; x++)
                for (int y = -6; y < 6; y++)
                {
                    int tile = p.TileAt(x, y, 7);
                    Assert.True(tile >= p.First && tile < p.First + p.Wide * p.High, $"Kachel {p.Tile}: {tile} gehört nicht zum Bild");
                    seen.Add(tile);
                    if (p.Wide > 1 && tile == p.TileAt(x + 1, y, 7)) same++;
                }
            Assert.Equal(p.Wide * p.High, seen.Count, $"Kachel {p.Tile}: an einer Wand kommt jeder Teil vor");
            Assert.Equal(0, p.Lie == WallPanels.Lie.Posts ? 0 : same, $"Kachel {p.Tile}: zweimal dasselbe nebeneinander");
        }
    }

    /// <summary>
    /// Wie viel an einer Wand aus 8 × 8 Blöcken sichtbar von Block zu Block wiederkehrt, in Prozent der Helligkeit: der gemeinsame Anteil aller Blockpaare an der leicht
    /// geglätteten Zeichnung, ohne durchgehende Lager (Zeilen- und Spaltenmittel).
    /// </summary>
    private static double Repeats(int tile, int f = 4)
    {
        const int blocks = 8, size = blocks * N;
        var image = new double[size * size];
        for (int by = 0; by < blocks; by++)
            for (int bx = 0; bx < blocks; bx++)
            {
                var (t, turn, mirror) = ChunkMesher.Varied(tile, f, new ChunkPos(2, 1, 3), bx, f < 2 ? 0 : blocks - 1 - by, f < 2 ? by : 0);
                var d = Pixels(t);
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        int u = mirror ? N - 1 - x : x, v = y;
                        for (int r = 0; r < turn; r++) (u, v) = (v, N - 1 - u);
                        image[(by * N + y) * size + bx * N + x] = Grey(d, u, v);
                    }
            }
        double Soft(int x, int y)
        {
            double sum = 0;
            for (int a = -1; a < 2; a++) for (int c = -1; c < 2; c++) sum += image[(y + a + size) % size * size + (x + c + size) % size];
            return sum / 9;
        }
        double mean = image.Average();
        var soft = new double[N * N, blocks * blocks];
        double[] row = new double[N], col = new double[N];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                double v = soft[y % N * N + x % N, y / N * blocks + x / N] = Soft(x, y) - mean;
                row[y % N] += v / (size * blocks);
                col[x % N] += v / (size * blocks);
            }
        double both = 0;
        for (int i = 0; i < N * N; i++)
        {
            double sum = 0, squares = 0;
            for (int b = 0; b < blocks * blocks; b++)
            {
                double v = soft[i, b] - row[i / N] - col[i % N];
                sum += v;
                squares += v * v;
            }
            both += (sum * sum - squares) / (64 * 63);
        }
        return System.Math.Sqrt(System.Math.Max(0, both / (N * N))) / mean * 100;
    }

    [Test]
    public static void LittleIsSeenTwiceOnAWall()
    {
        // vorher (0.44): Quader bis 11, rissig bis 11,1, verwittert bis 13,3, Schädelbruchstein bis 23,9, Rostbleche bis 7,9, Steinweg 10,3, Eckstämme bis 10, frischer Beton 6
        void Below(double limit, int tile, string what, int f = 4)
        {
            double seen = Repeats(tile, f);
            Assert.True(seen < limit, $"{what} (Kachel {tile}): {seen:0.0} % der Zeichnung kehren sichtbar in jedem Block wieder, höchstens {limit}");
        }
        for (int rock = 0; rock < StoneWalls.Worked; rock++)
        {
            Below(5, Masonry.AshlarTile(rock), "Quader");
            Below(5.5, StoneWalls.CrackedTile(rock), "rissige Quader");
            Below(8, StoneWalls.AgedTile(rock), "verwitterte Quader");
        }
        for (int k = 0; k < 6; k++) Below(10, MoreEarth.SkullTile(k), "Schädelbruchstein");
        for (int k = 0; k < Corroded.Count; k++) Below(5.5, BuildBlocks.Tile(BuildBlocks.TileCorroded + k), "Rostblech");
        Below(4.5, WeatherPack.PathTile, "Steinweg", 0);
        for (int w = 0; w < 12; w++) for (int bare = 0; bare < 2; bare++) Below(6, BuildBlocks.LaidTile(w, bare), "liegender Balken");
        for (int hue = 0; hue < GardenIds.Hues; hue++) Below(4, BlockRegistry.Get((ushort)(GardenIds.Fresh + hue)).TileSide, "frischer Beton");
        Assert.True(Repeats(BlockRegistry.TileIronPlate) > 0.2, "Gegenprobe: Was sich überall gleicht, zeigt das Maß");
    }

    [Test]
    public static void LyingBeamsTakeThePanelOfTheStandingOnes()
    {
        var at = new ChunkPos(0, 2, 0);
        for (int w = 0; w < 12; w++)
            for (int bare = 0; bare < 2; bare++)
            {
                int tile = BuildBlocks.LaidTile(w, bare);
                var p = WallPanels.Of(BuildBlocks.SideTile(w, bare))!;
                Assert.Equal(null, WallPanels.Of(tile), "kein eigenes Bild");
                for (int x = 0; x + 1 < 8; x++)
                {
                    // um ein Viertel gedreht: Von Block zu Block geht es waagerecht weiter, wo der stehende Balken nach oben weitergeht
                    var (here, turn, mirror) = ChunkMesher.Varied(tile, 4, at, x, 5, 3);
                    int next = ChunkMesher.Varied(tile, 4, at, x + 1, 5, 3).Tile;
                    Assert.True(WallPanels.IsPart(here) && WallPanels.Owner(here) == p && turn == 1 && !mirror, $"Kachel {tile} zeigt das Bild der stehenden Seite, gedreht");
                    Assert.Equal((here - p.First) % p.Wide, (next - p.First) % p.Wide, $"Kachel {tile}: derselbe Balken");
                    // rechts der Kachel liegt nach einer Vierteldrehung, was im Bild oben liegt (FaceUv: v = 1 − u)
                    Assert.Equal(((here - p.First) / p.Wide + p.High - 1) % p.High, (next - p.First) / p.Wide, $"Kachel {tile}: der nächste Teil");
                }
            }
    }

    /// <summary>Treppe, Halbblock und gemeißeltes Stück zeigen denselben Teil des Bilds wie der volle Block an ihrer Stelle.</summary>
    [Test]
    public static void ShapesAndChiseledBlocksContinueTheWall()
    {
        foreach (ushort id in (ushort[])[Masonry.Ashlar(1), BlockIds.Planks, BlockIds.BrickWall])
        {
            int m = Array.FindIndex(Shapes.Materials, s => s.Block == id);
            foreach (ushort placed in (ushort[])[Shapes.Stair(m), Shapes.Slab(m), Chiseled.Of(id)])
            {
                var map = LightTests.Floor();
                for (int x = 4; x < 12; x++) map.SetBlock(new BlockPos(x, 101, 8), placed);
                var mesh = ChunkMesher.Build(map, new ChunkPos(0, 3, 0)).Opaque;
                int checkedFaces = 0;
                for (int v = 0; v < mesh.VertexCount; v += 4)
                {
                    var def = BlockRegistry.Get(id);
                    if (mesh.Normals[v * 3 + 2] < 0.9f || WallPanels.Plain((int)mesh.Layers[v]) != def.TileSide) continue;
                    double mid = Enumerable.Range(0, 4).Average(k => mesh.Positions[(v + k) * 3]);
                    int expected = ChunkMesher.Varied(def.TileSide, 4, new ChunkPos(0, 3, 0), (int)mid, 101 - 3 * WorldConstants.ChunkSize, 8).Tile;
                    Assert.Equal(expected, (int)mesh.Layers[v], $"{BlockRegistry.Get(placed).Name} bei x = {mid:0.0}");
                    checkedFaces++;
                }
                Assert.True(checkedFaces >= 8, $"{BlockRegistry.Get(placed).Name}: nur {checkedFaces} Flächen geprüft");
            }
        }
    }

    [Test]
    public static void JointsAreDarkerThanStonesAndBoards()
    {
        foreach (int tile in (int[])[BlockRegistry.TileBrickWall, BlockRegistry.TileMudBrick, BlockRegistry.TileDryStoneWall, BuildBlocks.PlanksTile(0), BuildBlocks.Tile(BuildBlocks.TileCourse), .. StoneWalls.CobbleRocks.Select(StoneWalls.CobbleTile)])
        {
            var p = WallPanels.Of(tile)!;
            var grey = Enumerable.Range(p.First, p.Wide * p.High).SelectMany(t => { var d = Pixels(t); return Enumerable.Range(0, N * N).Select(i => Grey(d, i % N, i / N)); }).Order().ToArray();
            double joint = grey[grey.Length / 20], middle = grey[grey.Length / 2];
            Assert.True(joint < middle * 0.72, $"Kachel {tile}: die Fugen sind {joint:0} hell, die Fläche {middle:0}");
        }
    }

    [Test]
    public static void MesherPicksThePartByPlaceAndTurn()
    {
        int planks = BuildBlocks.PlanksTile(0);
        var p = WallPanels.Of(planks)!;
        var at = new ChunkPos(0, 2, 0);
        // nebeneinander liegende Blöcke einer Reihe zeigen nebeneinander liegende Teile, auch über die Chunkgrenze
        for (int f = 2; f < 6; f++)
            for (int i = 0; i < WorldConstants.ChunkSize; i++)
            {
                int Part(ChunkPos c, int k) => ChunkMesher.Varied(planks, f, c, f < 4 ? 3 : k, 5, f < 4 ? k : 3).Tile;
                int here = Part(at, i), next = i + 1 < WorldConstants.ChunkSize ? Part(at, i + 1) : Part(f < 4 ? new ChunkPos(0, 2, 1) : new ChunkPos(1, 2, 0), 0);
                Assert.Equal((here - p.First) / p.Wide, (next - p.First) / p.Wide, $"Seite {f}: dieselbe Reihe des Bilds");
                Assert.Equal(((here - p.First) % p.Wide + 1) % p.Wide, (next - p.First) % p.Wide, $"Seite {f}: der nächste Teil");
            }
        // um ein Viertel gedreht laufen die Bretter in die andere Richtung, also schließen dort die anderen Nachbarn an
        int A(int z) => ChunkMesher.Varied(planks, 0, at, 3, 5, z, 1).Tile;
        for (int z = 0; z < 8; z++) Assert.Equal((A(z) - p.First) / p.Wide, (A(z + 1) - p.First) / p.Wide, "gedreht: Reihe längs z");
        Assert.Equal((BlockRegistry.TileIronPlate, false), ChunkMesher.Varied(BlockRegistry.TileIronPlate, 2, at, 3, 5, 3) is var v ? (v.Tile, v.Mirror) : default, "ohne Bild bleibt alles beim Alten");
    }
}
