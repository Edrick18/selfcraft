using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Bilder der Erze: jede Güte sichtbar, jedes Erz anders, und in der Welt der Untergrund des Gesteins ringsum.</summary>
public static class OreLookTests
{
    private static readonly ChunkPos Home = new(0, 1, 0);

    private static ChunkMap Air()
    {
        var map = new ChunkMap();
        for (int cx = -1; cx <= 1; cx++) for (int cy = 0; cy <= 2; cy++) for (int cz = -1; cz <= 1; cz++) map.PutChunk(new Chunk(new ChunkPos(cx, cy, cz)));
        return map;
    }

    /// <summary>Ein Chunk aus dem Gestein, das <paramref name="rock"/> je Höhe nennt, mit einem Gang in der Mitte (x 10–20, y 42–45, z 14–17).</summary>
    private static ChunkMap Rock(Func<int, ushort> rock)
    {
        var map = Air();
        for (int y = 26; y < 70; y++)
        for (int z = -8; z < 40; z++)
        for (int x = -8; x < 40; x++)
            if (!(x is >= 10 and <= 20 && y is >= 42 and <= 45 && z is >= 14 and <= 17)) map.SetBlock(new BlockPos(x, y, z), rock(y));
        return map;
    }

    /// <summary>Kachel, Auflage und Texturkoordinaten der Fläche, die an der Rückwand des Gangs (z = 13) den Block (x, y) zeigt.</summary>
    private static (int Tile, int Cover, string Uv) Wall(ChunkMap map, int x, int y)
    {
        var m = ChunkMesher.Build(map, Home).Opaque;
        for (int q = 0; q < m.VertexCount; q += 4)
        {
            float mx = (m.Positions[q * 3] + m.Positions[q * 3 + 6]) / 2, my = (m.Positions[q * 3 + 1] + m.Positions[q * 3 + 7]) / 2;
            if (m.Normals[q * 3 + 2] > 0.5f && m.Positions[q * 3 + 2] == 14 && mx == x + 0.5f && my == y - 32 + 0.5f)
                return ((int)m.Layers[q], q < m.Covers.Count ? (int)m.Covers[q] : 0, string.Join(" ", Enumerable.Range(q * 2, 8).Select(i => m.Uvs[i])));
        }
        return (-1, -1, "");
    }

    [Test]
    public static void OreShowsTheRockItSitsIn()
    {
        foreach (ushort rock in Rocks.All)
        {
            var map = Rock(_ => rock);
            var at = new BlockPos(14, 43, 13);
            var bare = Wall(map, 14, 43);
            Assert.True(bare.Tile >= 0 && bare.Cover == 0, $"{BlockRegistry.Get(rock).Name}: blanker Fels hat keine Auflage");
            foreach (ushort ore in Minerals.AllOres)
            {
                map.SetBlock(at, ore);
                if (Minerals.IsLayered(ore)) { Assert.Equal(bare.Tile, Wall(map, 14, 43).Tile, $"{BlockRegistry.Get(ore).Name} in {BlockRegistry.Get(rock).Name}"); continue; } // liegt anders, siehe SeamsRunThrough
                Assert.Equal((bare.Tile, Minerals.Cover(ore), bare.Uv), Wall(map, 14, 43), $"{BlockRegistry.Get(ore).Name} in {BlockRegistry.Get(rock).Name}: derselbe Fels wie vorher, darauf das Erz");
            }
        }
    }

    [Test]
    public static void LayersAndThickSeamsKeepTheirRock()
    {
        // unten Kreide, oben Basalt: Erz an der Grenze nimmt das Gestein seiner eigenen Höhe
        var map = Rock(y => y <= 43 ? Rocks.Chalk : BlockIds.Basalt);
        foreach (int y in new[] { 43, 44 })
        {
            var bare = Wall(map, 14, y);
            map.SetBlock(new BlockPos(14, y, 13), BlockIds.IronOre);
            Assert.Equal(bare.Tile, Wall(map, 14, y).Tile, $"Höhe {y}: das Gestein der Schicht");
        }
        // mitten in einem Flöz reicht der Blick bis zum Gestein dahinter, ganz ohne Gestein bleibt es der graue Stein
        ushort Host(int thick)
        {
            var m = Air();
            for (int y = 30; y < 62; y++) for (int z = 0; z < 32; z++) for (int x = 0; x < 32; x++)
                m.SetBlock(new BlockPos(x, y, z), System.Math.Abs(y - 45) <= thick ? BlockIds.CoalOre : BlockIds.Sandstone);
            return ChunkMesher.HostRockAt(ChunkMesher.Region(m, Home), 16, 45 - 32, 16);
        }
        Assert.Equal(BlockIds.Sandstone, Host(0), "dünnes Flöz");
        Assert.Equal(BlockIds.Sandstone, Host(3), "dickes Flöz");
        Assert.Equal(BlockIds.Stone, Host(8), "kein Gestein in der Nähe");
        // reines Erz ohne Gestein ringsum, etwa ein gesetzter Block: grauer Stein wie in der Hand
        var air = Air();
        air.SetBlock(new BlockPos(5, 40, 5), Minerals.ZincOre);
        var alone = ChunkMesher.Build(air, Home).Opaque;
        Assert.True(alone.VertexCount == 24 && alone.Covers.Count == 24 && alone.Covers.All(c => c == Minerals.Cover(Minerals.ZincOre)), "sechs Seiten, alle mit Auflage");
    }

    /// <summary>Ab dieser Deckkraft zählt ein Bildpunkt als Erz; der dunkle Hof daneben bleibt darunter, dünn auslaufende Krusten nicht.</summary>
    private const int Solid = 188;

    private static double Shown(byte[] tile) => Enumerable.Range(0, tile.Length / 4).Count(i => tile[i * 4 + 3] >= Solid) / (double)(tile.Length / 4);

    private static (double R, double G, double B) Tone(byte[] tile)
    {
        var solid = Enumerable.Range(0, tile.Length / 4).Where(i => tile[i * 4 + 3] >= Solid).ToArray();
        return (solid.Average(i => tile[i * 4]), solid.Average(i => tile[i * 4 + 1]), solid.Average(i => tile[i * 4 + 2]));
    }

    [Test]
    public static void SeamsRunThrough()
    {
        foreach (ushort coal in Minerals.Coals)
        {
            string name = BlockRegistry.Get(coal).Name;
            byte[][] sides = [.. Enumerable.Range(0, Minerals.SeamSides).Select(i => TextureAtlas.BuildTileRgba(Minerals.SeamCover(coal, false, i)))];
            foreach (var side in sides)
                Assert.True(Shown(side) is > 0.8 and < 0.97, $"{name}: {Shown(side):0.00} der Fläche ist Kohle, dünne Lagen Gestein dazwischen");
            var top = TextureAtlas.BuildTileRgba(Minerals.SeamCover(coal, true, 0));
            Assert.True(Shown(top) == 1, $"{name}: von oben nur Kohle");
            // jede Abwandlung passt an jede andere: Der Sprung über die Blockkante ist nicht größer als zwischen zwei Reihen im Block
            for (int a = 0; a < sides.Length; a++)
                for (int b = 0; b < sides.Length; b++)
                {
                    double within = Enumerable.Range(0, 31).Average(i => Step(sides[a], i, sides[a], i + 1, false)), across = Step(sides[a], 31, sides[b], 0, false);
                    Assert.True(across < within * 1.6, $"{name} {a} neben {b}: Kante {across:0.0}, innen {within:0.0}");
                    within = Enumerable.Range(0, 31).Average(i => Step(sides[a], i, sides[a], i + 1, true));
                    across = Step(sides[a], 31, sides[b], 0, true);
                    Assert.True(across < within * 1.6, $"{name} {a} über {b}: Kante {across:0.0}, innen {within:0.0}");
                    if (a < b) Assert.True(Enumerable.Range(0, 32).Average(i => Step(sides[a], i, sides[b], i, false)) > 8, $"{name}: Abwandlung {a} und {b} sehen verschieden aus");
                }
        }
        // in der Welt: nie gedreht oder gespiegelt, benachbarte Blöcke wechseln die Abwandlung, oben liegt das eigene Bild
        var map = Air();
        for (int x = 4; x < 24; x++) map.SetBlock(new BlockPos(x, 40, 9), Minerals.LigniteOre);
        var m = ChunkMesher.Build(map, Home).Opaque;
        var seen = new HashSet<int>();
        for (int q = 0; q < m.VertexCount; q += 4)
        {
            bool flat = m.Normals[q * 3 + 1] != 0;
            if (flat) Assert.Equal(Minerals.SeamCover(Minerals.LigniteOre, true, 0), (int)m.Covers[q], "oben und unten");
            else seen.Add((int)m.Covers[q]);
            for (int c = 0; c < 4 && !flat; c++)
                Assert.Equal(m.Positions[(q + c) * 3 + 1] == 9 ? 0f : 1f, m.Uvs[(q + c) * 2 + 1], "oben ist oben");
            for (int c = 0; c < 4 && !flat && m.Normals[q * 3 + 2] != 0; c++)
                Assert.Equal(m.Positions[(q + c) * 3] - m.Positions[q * 3], m.Uvs[(q + c) * 2] - m.Uvs[q * 2], "nicht gespiegelt");
        }
        Assert.Equal(Minerals.SeamSides, seen.Count, "alle Abwandlungen kommen vor");

        static double Step(byte[] a, int i, byte[] b, int j, bool rows) => Enumerable.Range(0, 32).Average(n =>
        {
            int p = (rows ? i * 32 + n : n * 32 + i) * 4, q = (rows ? j * 32 + n : n * 32 + j) * 4;
            return Enumerable.Range(0, 4).Sum(c => System.Math.Abs(a[p + c] - b[q + c])) / 4.0;
        });
    }

    [Test]
    public static void GradesAndKindsLookDifferent()
    {
        var covers = Minerals.AllOres.ToDictionary(o => o, o => TextureAtlas.BuildTileRgba(Minerals.Cover(o)));
        Assert.Equal(54, covers.Count, "jedes Erz genau einmal");
        Assert.True(Minerals.AllOres.All(Minerals.IsOre) && BlockRegistry.All.Where(d => Minerals.IsOre(d.Id)).All(d => covers.ContainsKey(d.Id)), "und keines vergessen");
        foreach (var (ore, tile) in covers)
        {
            string name = BlockRegistry.Get(ore).Name;
            if (!Minerals.IsCoal(ore))
            {
                Assert.True(Shown(tile) is var share && share > 0.06 && share < (Minerals.IsLayered(ore) ? 0.7 : 0.55), $"{name}: {Shown(tile):0.00} der Fläche ist Erz"); // dicke Bänder decken mehr
                // Zwischen den Bändern des Chromerzes liegt überall sein heller Saum; wie viel Fels dort bleibt, prüft ChromiteTests
                if (!Minerals.IsLayered(ore)) Assert.True(Enumerable.Range(0, 1024).Count(i => tile[i * 4 + 3] < 40) > 120, $"{name}: dazwischen schaut der Fels durch");
            }
            Assert.True(TextureAtlas.BuildTileRgba(BlockRegistry.Get(ore).TileSide) is var hand && Enumerable.Range(0, 1024).All(i => hand[i * 4 + 3] == 255), $"{name}: in der Hand ohne Löcher");
        }
        int[] graded = [.. Enumerable.Range(0, 6).Select(k => k * 4), .. Enumerable.Range(0, 3).Select(k => 32 + k * 4)]; // je Sorte die arme Güte
        foreach (int k in graded)
            for (int g = 1; g < 4; g++)
                Assert.True(Shown(covers[Minerals.AllOres[k + g]]) > Shown(covers[Minerals.AllOres[k + g - 1]]) + 0.04, $"{BlockRegistry.Get(Minerals.AllOres[k + g]).Name}: mehr Erz als eine Güte darunter");
        foreach (ushort medium in new[] { Minerals.ZincOre, Minerals.BismuthOre, Minerals.ChromiteOre }) // deren übrige Güten stehen hinten
        {
            double[] shown = [.. Enum.GetValues<OreGrade>().Select(g => Shown(covers[Core.Content.GradedOres.Block(medium, g)]))];
            // das mittlere Chromerz hat mehrere Abwandlungen seiner Bänder, verglichen wird darum nur arm mit reich mit ergiebig
            if (medium != Minerals.ChromiteOre) Assert.True(shown[0] + 0.04 < shown[1] && shown[1] + 0.04 < shown[2], $"{BlockRegistry.Get(medium).Name}: {string.Join(", ", shown)}");
            Assert.True(shown[0] + 0.04 < shown[2] && shown[2] + 0.02 < shown[3], $"{BlockRegistry.Get(medium).Name}: {string.Join(", ", shown)}");
        }
        // je Erz eine Farbe, an der man es erkennt (die Kohlen unterscheidet die Gestalt)
        ushort[] main = [.. graded.Select(k => Minerals.AllOres[k + 1]), .. Minerals.AllOres[24..32], Minerals.SulfurCrust];
        for (int i = 0; i < main.Length; i++)
            for (int j = i + 1; j < main.Length; j++)
            {
                if (Dark(main[i]) && Dark(main[j])) continue;
                double same = Overlap(covers[main[i]], covers[main[j]]);
                Assert.True(same < 0.5, $"{BlockRegistry.Get(main[i]).Name} und {BlockRegistry.Get(main[j]).Name}: zu ähnlich ({same:0.00} der Farben gleich)");
            }
        // Chromerz erkennt man an seinen Bändern (ChromiteTests)
        bool Dark(ushort id) => Minerals.IsCoal(id) || Minerals.VariantOf(id) == OreVariant.Magnetite || Core.Content.GradedOres.BaseOf(id) == Minerals.ChromiteOre;
        // Wie viel der Farben zwei Bilder gemeinsam haben (0–1). Der Mittelwert täuscht: Grün und Gelb im Kupferkies geben zusammen das Beige des Phosphorits
        static double Overlap(byte[] a, byte[] b)
        {
            var (x, y) = (Colors(a), Colors(b));
            return x.Sum(p => System.Math.Min(p.Value, y.GetValueOrDefault(p.Key)));
        }
        static Dictionary<int, double> Colors(byte[] tile)
        {
            int[] solid = [.. Enumerable.Range(0, tile.Length / 4).Where(i => tile[i * 4 + 3] >= Solid)];
            return solid.GroupBy(i => tile[i * 4] / 24 * 256 + tile[i * 4 + 1] / 24 * 16 + tile[i * 4 + 2] / 24).ToDictionary(g => g.Key, g => g.Count() / (double)solid.Length);
        }
        var malachite = Tone(covers[Minerals.Block(OreVariant.Malachite, OreGrade.Medium)]);
        Assert.True(malachite.G > malachite.R + 15 && malachite.G > malachite.B + 8, $"Malachit ist grün {malachite}");
        var limonite = Tone(covers[Minerals.Block(OreVariant.Limonite, OreGrade.Medium)]);
        Assert.True(limonite.R > limonite.G + 15 && limonite.G > limonite.B + 15, $"Limonit ist ocker {limonite}");
    }
}
