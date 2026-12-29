using Selfcraft.Core.Client;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

// Wasserwelt: Riffe, Klippen, Tiefsee und was auf dem Wasser schwimmt
public static partial class WaterlifeTests
{
    // ---------------- Kennungen ----------------

    /// <summary>
    /// Jeder Block der Gruppe wird überall erkannt: Er gibt beim Abbauen etwas her, steht im Nachschlagewerk mit Text und hat einen Lebensraum. Was im
    /// Wasser steht, ist Wasser; Fels und Schwimmendes sind keines.
    /// </summary>
    [Test]
    public static void EveryBlockIsKnownEverywhere()
    {
        var rng = new Random(5);
        int seen = 0;
        foreach (var def in BlockRegistry.All.Where(d => Modern.Is(d.Id) && Modern.GroupOf(d.Id) == ModernGroup.Waterlife))
        {
            seen++;
            ushort kind = Modern.ItemOf(def.Id);
            bool rock = Waterlife.IsReefRock(def.Id) || def.Id == BlockIds.VentStone;
            Assert.Equal(!rock && !Waterlife.IsAfloat(def.Id), Waterlife.Is(def.Id), $"{def.Name} ({def.Id - BlockIds.WaterlifeFrom}): steht im Wasser");
            Assert.Equal(Waterlife.Is(def.Id), BlockRegistry.IsStillWater(def.Id), $"{def.Name}: ist zugleich Wasser");
            Assert.Equal(rock, def.Solid && BlockRegistry.IsOpaque(def.Id), $"{def.Name}: fester Block");
            Assert.True(Enumerable.Range(0, 30).Any(_ => BlockDrops.Roll(def.Id, null, rng).Count > 0), $"{def.Name}: gibt etwas her");
            Assert.Equal(def.Id == kind, ItemCatalog.Listed.Any(i => i.Id == def.Id), $"{def.Name}: eine Seite je Art im Nachschlagewerk");
            Assert.True(WaterlifeItems.Help(kind).Length > 20, $"{def.Name}: Kurztext");
            Assert.True(Waterlife.PlaceOf(def.Id).Water != 0, $"{def.Name}: Lebensraum");
        }
        Assert.True(seen >= 28 + 4 * Waterlife.StreamStates + 25, $"alle Zustände ({seen})");
    }

    [Test]
    public static void PickingTheNewKindsLeavesWaterToo()
    {
        using var w = new Pond();
        var p = w.Box(3);
        ushort[] kinds = [.. Waterlife.Kinds.Select(k => k.First).Where(id => id >= BlockIds.WallCoral && Waterlife.Is(id) && !Waterlife.LivesInStreams(id) || id is > BlockIds.WaterlifeStreamEnd and <= BlockIds.Shoreweed && Waterlife.Is(id))];
        Assert.True(kinds.Length >= 14, $"{kinds.Length} Arten");
        var at = kinds.Select((id, i) => (Pos: p.Offset(i % 5, 0, i / 5), Id: id)).ToArray();
        w.Set(at);
        foreach (var (pos, id) in at)
        {
            w.Anna.RequestBreak(pos);
            w.Until(() => w.Anna.World.GetBlock(pos) == BlockIds.Water, $"{BlockRegistry.Get(id).Name}: Wasser bleibt zurück");
        }
    }

    /// <summary>Haftendes treibt ab, wenn seine Wand fällt, bleibt aber, solange noch eine andere Fläche neben ihm ist.</summary>
    [Test]
    public static void ClingingLifeNeedsItsWall()
    {
        using var w = new Pond();
        var p = w.Box(4);
        BlockPos wall = p.Offset(2, 1, 2), corner = p.Offset(0, 1, 1);
        w.Set((wall, BlockIds.ReefRock), (wall.Offset(1, 0, 0), BlockIds.WallCoral), (wall.Offset(0, -1, 0), BlockIds.SoftCoral), (wall.Offset(0, 0, 1), BlockIds.AlgaeTurf),
            (corner, BlockIds.Barnacles), (corner.Offset(0, 1, 0), BlockIds.ReefRock));
        w.Anna.RequestBreak(wall);
        w.Until(() => w.Anna.World.GetBlock(wall.Offset(1, 0, 0)) == BlockIds.Water && w.Anna.World.GetBlock(wall.Offset(0, 0, 1)) == BlockIds.Water, "beides treibt ab");
        Assert.Equal(BlockIds.SoftCoral, w.Anna.World.GetBlock(wall.Offset(0, -1, 0)), "die Weichkoralle steht am Boden des Beckens");
        w.Anna.RequestBreak(corner.Offset(0, 1, 0));
        w.Until(() => w.Anna.World.GetBlock(corner.Offset(0, 1, 0)) != BlockIds.ReefRock, "Decke ist weg");
        Thread.Sleep(300);
        w.Until(() => true, "Pause");
        Assert.Equal(BlockIds.Barnacles, w.Anna.World.GetBlock(corner), "sitzt noch an der Wand des Beckens");
    }

    /// <summary>Schwimmpflanzen kommen auf die Fläche, auch wenn man sie ins Wasser hält; darunter kann man weiter ernten.</summary>
    [Test]
    public static void FloatingPlantsGoOnTheSurface()
    {
        using var w = new Pond();
        var p = w.Box(2);
        ushort[] bag = [BlockIds.WaterSoldier, BlockIds.Duckweed, BlockIds.WaterPlantain];
        for (int i = 0; i < bag.Length; i++) w.Server.SetSlotForTest("Anna", i, new ItemStack(bag[i], 8));
        w.Until(() => Enumerable.Range(0, bag.Length).All(i => w.Anna.Inventory[i].Id == bag[i]), "Pflanzen im Gepäck");
        void Place(int slot, BlockPos at) { w.Anna.SelectSlot(slot); w.Anna.RequestPlace(at); }
        var over = p.Offset(0, 2, 1);
        Place(0, p.Offset(0, 0, 1));
        w.Until(() => w.Anna.World.GetBlock(over) == BlockIds.WaterSoldier, "treibt an die Fläche");
        Assert.Equal(BlockIds.Water, w.Anna.World.GetBlock(p.Offset(0, 0, 1)), "im Wasser steht nichts");
        w.Set((p.Offset(0, 1, 1), BlockIds.Kelp));
        w.Anna.RequestBreak(p.Offset(0, 1, 1));
        w.Until(() => w.Anna.World.GetBlock(p.Offset(0, 1, 1)) == BlockIds.Water, "darunter geerntet");
        Assert.Equal(BlockIds.WaterSoldier, w.Anna.World.GetBlock(over), "schwimmt weiter");
        Place(2, p.Offset(1, 1, 1));
        w.Until(() => w.Events.OfType<ClientEvent.Chat>().Any(e => e.Text.StartsWith("Froschlöffel:", StringComparison.Ordinal)), "Froschlöffel braucht flaches Wasser");
        w.Set((p.Offset(1, 0, 1), BlockIds.Stone));
        Place(2, p.Offset(1, 1, 1));
        w.Until(() => w.Anna.World.GetBlock(p.Offset(1, 2, 1)) == BlockIds.WaterPlantain, "steht im flachen Wasser");
        w.Anna.RequestBreak(over);
        w.Until(() => w.Anna.World.GetBlock(over) == BlockIds.Air, "gepflückt bleibt Luft");
    }

    // ---------------- Riffe ----------------

    /// <summary>Die ersten Chunk-Säulen im Meer um (Weltmitte, <paramref name="cz"/>), deren Mitte so tief liegt.</summary>
    private static IEnumerable<(int X, int Z)> SeaChunks(TerrainGenerator gen, int cz, int least, int most, int reach)
    {
        for (int far = 0; far <= reach; far += 2)
        for (int k = 0, n = System.Math.Max(1, far * 3); k < n; k++)
        {
            double a = k * System.Math.Tau / n;
            int px = (C >> 5) + (int)(System.Math.Cos(a) * far), pz = (cz >> 5) + (int)(System.Math.Sin(a) * far);
            if (gen.GroundAt(px * S + 16, pz * S + 16) is { Flooded: true, Water: Sea } g && Sea - g.Height >= least && Sea - g.Height <= most) yield return (px, pz);
        }
    }

    private static int WarmLatitude(Climate climate)
    {
        int z = C;
        while (climate.MeanTemperature(C, z) < 25 && z < C + 60000) z += 100;
        return z;
    }

    /// <summary>
    /// Riffe über mehrere Startzahlen: Ihr Dach ist zu mindestens 70 % bewachsen, die Wände zum guten Teil, es gibt Überhänge und Höhlen, nichts schwebt,
    /// zwischen den Riffen liegt freier Sand, und über jedem bleiben zwei Blöcke Wasser.
    /// </summary>
    [Test]
    public static void ReefsAreAliveAndHangTogether()
    {
        int reefs = 0, roofs = 0, roofGrown = 0, walls = 0, wallGrown = 0, over = 0, blocks = 0, tallest = 0;
        var colors = new HashSet<ushort>();
        foreach (long seed in (long[])[Seed, 777, 20261224, 99])
        {
            var (gen, climate) = World(seed);
            var world = new Made(gen);
            int here = 0;
            foreach (var (cx, cz) in SeaChunks(gen, WarmLatitude(climate), 7, 20, 90))
            {
                int rocks = 0;
                for (int x = 0; x < S; x += 2) for (int z = 0; z < S; z += 2) if (gen.GroundAt(cx * S + x, cz * S + z) is var g && Waterlife.IsReefRock(world.GetBlock(cx * S + x, g.Height + 1, cz * S + z))) rocks++;
                if (rocks < 40) continue;
                here++;
                reefs++;
                // ein Feld über vier Chunks, damit auch die Nähte darin liegen
                int x0 = cx * S - 8, z0 = cz * S - 8, side = S + 16;
                var stone = new HashSet<BlockPos>();
                var firm = new Queue<BlockPos>();
                for (int x = x0; x < x0 + side; x++)
                for (int z = z0; z < z0 + side; z++)
                {
                    int h = gen.GroundAt(x, z).Height;
                    for (int y = h + 1; y <= Sea; y++)
                    {
                        ushort id = world.GetBlock(x, y, z);
                        if (!BlockRegistry.IsOpaque(id)) continue;
                        var p = new BlockPos(x, y, z);
                        stone.Add(p);
                        if (y == h + 1 || x == x0 || z == z0 || x == x0 + side - 1 || z == z0 + side - 1) firm.Enqueue(p); // steht auf dem Grund oder geht am Rand des Felds weiter
                        if (!Waterlife.IsReefRock(id)) continue;
                        colors.Add(id);
                        blocks++;
                        tallest = System.Math.Max(tallest, y - h);
                        Assert.True(Sea - y >= 2, $"zwei Blöcke Wasser darüber ({seed}, {p})");
                        ushort up = world.GetBlock(x, y + 1, z), down = world.GetBlock(x, y - 1, z);
                        if (!BlockRegistry.IsOpaque(up)) { roofs++; if (Waterlife.Is(up)) roofGrown++; }
                        if (!BlockRegistry.IsOpaque(down)) over++;
                        foreach (var (dx, dz) in (ReadOnlySpan<(int, int)>)[(1, 0), (-1, 0), (0, 1), (0, -1)])
                            if (world.GetBlock(x + dx, y, z + dz) is var side_ && !BlockRegistry.IsOpaque(side_)) { walls++; if (Waterlife.Is(side_)) wallGrown++; }
                    }
                }
                var held = new HashSet<BlockPos>(firm);
                while (firm.TryDequeue(out var p))
                    foreach (var n in (ReadOnlySpan<BlockPos>)[p.Offset(1, 0, 0), p.Offset(-1, 0, 0), p.Offset(0, 1, 0), p.Offset(0, -1, 0), p.Offset(0, 0, 1), p.Offset(0, 0, -1)])
                        if (stone.Contains(n) && held.Add(n)) firm.Enqueue(n);
                Assert.Equal(stone.Count, held.Count, $"kein Fels schwebt frei im Wasser (Startzahl {seed}, Chunk {cx} {cz})");
                if (here == 2) break;
            }
            Assert.True(here > 0, $"Startzahl {seed}: ein Riff");
        }
        Console.WriteLine($"      {reefs} Riffe, {blocks} Korallenfels, bis {tallest} hoch; Dach {roofGrown / (double)roofs:P0} bewachsen, Wände {wallGrown / (double)walls:P0}, {over} überhängende Blöcke");
        Assert.True(roofGrown > roofs * 0.7, $"Riffdach mindestens 70 % bewachsen ({roofGrown} von {roofs})");
        Assert.True(wallGrown > walls * 0.4, $"Wände bewachsen ({wallGrown} von {walls})");
        Assert.True(over > blocks * 0.02 && tallest >= 5 && colors.Count == Selfcraft.Core.Items.NatureItems.Colours, $"Überhänge ({over}), Höhe ({tallest}), Farben ({colors.Count})");
    }

    // ---------------- Tiefe ----------------

    /// <summary>In der Tiefe leben eigene Arten, und in jeder Welt gibt es Schlote: Sie leuchten, und um sie stehen Röhrenwürmer.</summary>
    [Test]
    public static void TheDeepHasItsOwnLifeAndWarmVents()
    {
        Assert.True(BlockRegistry.Get(BlockIds.Vent).LightEmission is >= 7 and < 14 && BlockRegistry.Get(BlockIds.TubeWorms).LightEmission is > 0 and < 9, "schwaches Leuchten");
        foreach (long seed in (long[])[Seed, 777, 20261224])
        {
            var (gen, _) = World(seed);
            var kinds = new Dictionary<ushort, int>();
            int chunks = 0;
            foreach (var (cx, cz) in SeaChunks(gen, C, 20, 40, 260))
            {
                chunks++;
                foreach (int cy in (int[])[(Sea - 32) >> 5, (Sea - 4) >> 5])
                {
                    var chunk = gen.Generate(new ChunkPos(cx, cy, cz));
                    for (int y = 0; y < S; y++) for (int z = 0; z < S; z++) for (int x = 0; x < S; x++)
                        if (chunk.Get(x, y, z) is var id && Modern.Is(id) && Modern.GroupOf(id) == ModernGroup.Waterlife) kinds[id] = kinds.GetValueOrDefault(id) + 1;
                }
                if (kinds.ContainsKey(BlockIds.Vent) && chunks >= 12 || chunks >= 160) break;
            }
            int N(ushort id) => kinds.GetValueOrDefault(id);
            Console.WriteLine($"      Startzahl {seed}, {chunks} Chunk-Säulen: {N(BlockIds.Vent)} Schlote, {N(BlockIds.TubeWorms)} Röhrenwürmer, {N(BlockIds.SeaPen)} Seefedern, {N(BlockIds.ColdCoral)} Kaltwasserkorallen, {N(BlockIds.GlassSponge)} Glasschwämme, {N(BlockIds.Sargassum)} Treibtang");
            Assert.True(N(BlockIds.Vent) >= 1 && N(BlockIds.TubeWorms) >= 10 && N(BlockIds.VentStone) >= 10, $"Schlote bei Startzahl {seed}");
            Assert.True(N(BlockIds.SeaPen) > 0 && N(BlockIds.ColdCoral) > 0 && N(BlockIds.GlassSponge) > 0, $"Leben in der Tiefe bei Startzahl {seed}");
        }
    }

    /// <summary>Im Meer passt jeder Chunk zu seinen Nachbarn: dieselben Blöcke, gleich in welcher Reihenfolge und mit welchem Erzeuger gerechnet.</summary>
    [Test]
    public static void SeaChunksDoNotDependOnTheirOrder()
    {
        foreach (long seed in (long[])[Seed, 42])
        {
            var (a, climate) = World(seed);
            var (b, _) = World(seed);
            var at = SeaChunks(a, WarmLatitude(climate), 7, 20, 60).Take(6).Concat(SeaChunks(a, C, 6, 30, 120).Take(6)).Concat(SeaChunks(a, C, 20, 40, 200).Take(4))
                .SelectMany(c => new[] { new ChunkPos(c.X, (Sea - 1) >> 5, c.Z), new ChunkPos(c.X, (Sea - 20) >> 5, c.Z) }).Distinct().ToList();
            var first = at.ToDictionary(p => p, a.Generate);
            foreach (var pos in Enumerable.Reverse(at))
            {
                var again = b.Generate(pos);
                for (int y = 0; y < S; y++) for (int z = 0; z < S; z++) for (int x = 0; x < S; x++)
                    Assert.Equal(first[pos].Get(x, y, z), again.Get(x, y, z), $"{pos} {x} {y} {z}");
            }
        }
    }
}
