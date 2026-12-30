using Selfcraft.Core.Audio;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Torf (<see cref="Peat"/>): wo er liegt, dass sich sonst nichts am Land ändert, Stechen, Brennen und Räuchern, Kacheln und Lexikon.</summary>
public static class PeatTests
{
    private const int C = WorldConstants.WorldCenter;

    private static TerrainGenerator Gen(double mean, bool peat = true, long seed = 4711) => new(seed) { MeanTemperature = (_, _) => mean, PeatBeds = peat };

    [Test]
    public static void BedsLieInWetAndMildLand()
    {
        var gen = Gen(9);
        const int wide = 3000;
        var beds = gen.PeatBedsNear(C, C, wide).ToList();
        // Vorbild: 0,05 je Chunk, wo Regen, Wärme und Gefälle passen; hier in einem Teil des Landes
        double perChunk = beds.Count / (4.0 * wide * wide / 1024);
        Assert.True(perChunk is > 0.008 and < 0.06, $"{beds.Count} Lager, {perChunk:0.000} je Chunk");
        int swamp = 0;
        foreach (var bed in beds)
        {
            var g = gen.GroundAt(bed.X, bed.Z);
            Assert.True(!g.Flooded && g.Height == bed.Y && gen.Rain(bed.X, bed.Z, bed.Y) / 255 >= TerrainGenerator.PeatMinRain, $"Lager bei {bed.X}, {bed.Z} auf nassem Land über Wasser");
            Assert.True(bed.Radius is >= 7 and <= 19 && gen.PeatThickness(bed.X, bed.Z) >= 1, $"Lager bei {bed.X}, {bed.Z}: Halbmesser {bed.Radius:0.0}, in der Mitte liegt Torf");
            if (gen.IsSwamp(bed.X, bed.Z, bed.Y)) swamp++;
        }
        Assert.True(swamp > beds.Count / 10, $"{swamp} von {beds.Count} Lagern im Sumpf");

        foreach (double mean in new[] { -2.0, 0.5, 18.5, 27 })
            Assert.Equal(0, Gen(mean).PeatBedsNear(C, C, wide).Count(), $"bei {mean} °C kein Torf");
        Assert.Equal(0, new TerrainGenerator(4711).PeatBedsNear(C, C, wide).Count(), "ohne Klima keiner");
    }

    /// <summary>Block für Block: Torf nimmt nur Gras und Erde, alles andere bleibt, wie es ohne ihn wäre; darunter liegt immer noch Erde.</summary>
    [Test]
    public static void RestOfTheLandIsUnchanged()
    {
        TerrainGenerator gen = Gen(9), plain = Gen(9, peat: false);
        var beds = gen.PeatBedsNear(C, C, 1500).Take(12).ToList();
        int bare = 0, grown = 0, below = 0, deepest = 0;
        foreach (var column in beds.SelectMany(b => new[] { new BlockPos(b.X, 0, b.Z).Chunk, new BlockPos(b.X + 14, 0, b.Z).Chunk }).Distinct())
        {
            var with = Column(gen, column);
            var without = Column(plain, column);
            for (int k = 0; k < with.Length; k++)
            {
                ushort now = with[k], before = without[k];
                if (now == before) continue;
                bool top = Soil.IsGrass(before) || Meadow.IsFloor(before); // Waldboden legt sich erst nach dem Torf auf das Gras
                Assert.True(BlockIds.IsPeat(now) && (top || Soil.IsDirt(before)), $"{BlockRegistry.Get(before).Name} wurde {BlockRegistry.Get(now).Name}");
                Assert.True(now == BlockIds.Peat || top, "bewachsen ist nur der oberste Block");
                if (now == BlockIds.SparsePeat) grown++; else if (top) bare++; else below++;
                if (!top) continue;
                int thick = 1;
                while (with[k - thick * 1024] == BlockIds.Peat) thick++;
                deepest = System.Math.Max(deepest, thick);
                ushort under = with[k - thick * 1024];
                Assert.True(thick <= 3 && !BlockRegistry.IsRock(under), $"{thick} Blöcke Torf, darunter {BlockRegistry.Get(under).Name}");
            }
        }
        Console.WriteLine($"    {grown} bewachsen, {bare} kahl, {below} darunter");
        Assert.True(deepest == 3 && grown > 1000 && bare > grown / 20 && bare < grown / 2 && below > grown / 2, $"{grown} bewachsen, {bare} kahl, {below} darunter, bis {deepest} dick");
    }

    private static ushort[] Column(TerrainGenerator gen, ChunkPos at)
    {
        var all = new ushort[WorldConstants.ChunkColumnHeight * 32 * 1024];
        int k = 0;
        for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++)
        {
            var chunk = gen.Generate(new ChunkPos(at.X, cy, at.Z));
            for (int y = 0; y < 32; y++)
            for (int z = 0; z < 32; z++)
            for (int x = 0; x < 32; x++) all[k++] = chunk.Get(x, y, z);
        }
        return all;
    }

    /// <summary>Das Fernland zeigt den Torf an denselben Stellen wie die fertige Welt, und nur in den feinen Stufen.</summary>
    [Test]
    public static void FarLandShowsPeatWhereItLies()
    {
        TerrainGenerator gen = Gen(9), far = new(4711) { MeanTemperature = (_, _) => 9, Distant = true };
        var bed = gen.PeatBedsNear(C, C, 1500).OrderByDescending(b => b.Radius).First();
        const byte level = 0;
        int cell = FarLand.CellSize(level), span = FarLand.SpanOf(level), seen = 0, right = 0, covered = 0;
        var key = new FarKey(level, (int)System.Math.Floor(bed.X / (double)span), (int)System.Math.Floor(bed.Z / (double)span));
        var tile = far.FarTileAt(key);
        var land = new ChunkMap();
        for (int cz = 0; cz < FarLand.Cells; cz++)
        for (int cx = 0; cx < FarLand.Cells; cx++)
        {
            int x0 = key.MinX + cx * cell, z0 = key.MinZ + cz * cell;
            ushort top = tile.Top[FarTile.At(cx, cz)];
            var real = from k in Enumerable.Range(0, cell * cell) select Top(x0 + k % cell, z0 + k / cell);
            if (real.All(BlockIds.IsPeat)) { covered++; if (!BlockIds.IsPeat(top)) covered -= 1000; }
            if (!BlockIds.IsPeat(top)) continue;
            seen++;
            if (real.Contains(top)) right++;
        }
        Assert.True(seen > 60 && covered > 30 && right >= seen * 0.95, $"{seen} Zellen Torf, {right} davon wie in der Welt, {covered} ganz im Lager");
        Assert.True(gen.PeatThickness(bed.X, bed.Z) > 0, "und die Welt sieht ihn auch");

        ushort Top(int x, int z)
        {
            var p = new BlockPos(x, gen.FinishedGroundAt(x, z).Height, z);
            if (!land.HasChunk(p.Chunk)) land.PutChunk(gen.Generate(p.Chunk));
            return land.GetBlock(p);
        }
    }

    [Test]
    public static void DiggingGivesPieces()
    {
        var rng = new Random(3);
        foreach (ushort block in new[] { BlockIds.Peat, BlockIds.SparsePeat })
            foreach (var tool in new ushort?[] { null, ItemIds.StoneShovel })
            {
                var counts = Enumerable.Range(0, 2000).Select(_ => BlockDrops.Roll(block, tool is { } t ? ItemRegistry.Tool(t) : null, rng)).ToList();
                Assert.True(counts.All(d => d.Count == 1 && d[0].Id == ItemIds.PeatPiece && d[0].Count is >= 1 and <= 3), $"{BlockRegistry.Get(block).Name}: ein bis drei Stücke");
                double mean = counts.Average(d => d[0].Count);
                Assert.True(mean is > 1.9 and < 2.1, $"im Mittel zwei, hier {mean:0.00}");
            }
        var def = BlockRegistry.Get(BlockIds.Peat);
        double hand = BlockDrops.BreakSeconds(def, null), shovel = BlockDrops.BreakSeconds(def, ItemRegistry.Tool(ItemIds.StoneShovel)), dirt = BlockDrops.BreakSeconds(BlockRegistry.Get(BlockIds.Dirt), null);
        Assert.True(shovel < hand * 0.6 && hand > dirt && hand < dirt * 1.3, $"von Hand {hand:0.00} s (Erde {dirt:0.00} s), mit der Schaufel {shovel:0.00} s");
        Assert.Equal(12000, (int)BlockIds.Peat, "Nummern stehen fest");
        Assert.Equal(3360, (int)ItemIds.PeatPiece, "Nummern stehen fest");
    }

    [Test]
    public static void PlantsGrowOnPeatButNoField()
    {
        foreach (ushort id in new[] { BlockIds.Peat, BlockIds.SparsePeat })
        {
            Assert.True(Soil.CanPlant(id) && !Soil.CanTill(id) && !Soil.IsGrass(id) && !Soil.IsDirt(id), $"{id}: Setzlinge ja, Acker nein");
            Assert.Equal(Soil.DefaultTier, Soil.GroundTier(id), "50 % fruchtbar");
            Assert.True(BlockIds.IsLandCover(id), "Stufen daneben sehen wie auf der Wiese aus");
        }
        Assert.True(BlockIds.IsTurf(BlockIds.SparsePeat) && !BlockIds.IsTurf(BlockIds.Peat), "Tiere weiden nur, wo Gras steht");
        Assert.Equal(SoundGround.Dirt, Sounds.Ground(BlockIds.Peat), "kahler Torf klingt nach Erde");
        Assert.Equal(SoundGround.Grass, Sounds.Ground(BlockIds.SparsePeat), "bewachsener nach Gras");
    }

    /// <summary>Zahlen aus Vintage Story: 25 s bei 900 °C, 16 Stunden in der Brenngrube; in Esse, Rennofen und Backofen brennt er nicht.</summary>
    [Test]
    public static void BurnsHotterThanFirewood()
    {
        ushort peat = ItemIds.PeatPiece;
        Assert.True(FireRules.FuelSeconds(peat) == 25 && Heat.FuelTemperature(peat) == 900 && Heat.FuelTemperature(peat) > Heat.FuelTemperature(ItemIds.Firewood), "25 s, 900 °C");
        Assert.True(Heat.FuelTemperature(peat) < Heat.MeltPoint(Metal.Copper) && Cooking.Single(ItemIds.Lime) is var (_, lime, _) && lime <= 900, "für Kupfer zu kalt, für Branntkalk heiß genug");
        Assert.True(FireRules.IsKilnFuel(peat) && FireRules.KilnHours(peat) == 16 && FireRules.EmberHoursOf(peat) > FireRules.EmberHours, "Brenngrube und lange Glut");
        Assert.True(ContainerRules.Accepts(ContainerKind.Campfire, ContainerRules.FuelSlot, peat) && ContainerRules.Accepts(ContainerKind.Stove, Stoves.FuelSlot, peat)
            && ContainerRules.Accepts(ContainerKind.SteamEngine, ContainerRules.FuelSlot, peat), "Feuerstelle, Herd und Dampfmaschine");
        foreach (var kind in new[] { ContainerKind.Forge, ContainerKind.Bloomery, ContainerKind.Oven, ContainerKind.Finery, ContainerKind.Cementation })
            for (int slot = 0; slot < 4; slot++) Assert.True(!ContainerRules.Accepts(kind, slot, peat), $"{kind}, Feld {slot}: kein Torf");
        Assert.Equal(25d, BoatEngine.FuelOf(peat), "Dampfboot und Lokomotive");
        Assert.True(Larder.PanLimit(peat) * Larder.SmolderHours(peat) == Larder.PanHours && Larder.SmolderHours(peat) > Larder.SmolderHours(ItemIds.Firewood)
            && Larder.SmokeQuality(peat) == Larder.SmokeQuality(ItemIds.Firewood), "Räucherpfanne: schwelt länger, räuchert gleich gut");
        Assert.True(RoomSmoke.FuelTimes(peat) > 1 && RoomSmoke.FuelTimes(ItemIds.Firewood) == 1 && RoomSmoke.FuelTimes(0) == 1, "raucht stärker");
    }

    [Test]
    public static void TilesAndPagesAreThere()
    {
        for (int k = 0; k < Peat.TileCount; k++)
        {
            var light = (from y in Enumerable.Range(0, 32) from x in Enumerable.Range(0, 32) let c = TextureAtlas.PixelHi(Peat.Tile(k), x, y) select (A: c.A, L: c.R * 0.299 + c.G * 0.587 + c.B * 0.114, Brown: c.R - c.B)).ToList();
            double mean = light.Average(p => p.L), spread = System.Math.Sqrt(light.Average(p => (p.L - mean) * (p.L - mean))) / mean;
            Assert.True(light.All(p => p.A == 255) && spread is > 0.12 and < 0.34 && mean is > 45 and < 100 && light.Average(p => p.Brown) > 15, $"Kachel {k}: Helligkeit {mean:0}, Streuung {spread:0.00}");
        }
        Assert.True(!Peat.IsTile(Peat.Tile(0) - 1) && Peat.IsTile(Peat.Tile(0)) && Peat.IsTile(Peat.Tile(Peat.TileCount - 1)) && !Peat.IsTile(Peat.Tile(Peat.TileCount)), "Unter- und Obergrenze der Kacheln");
        Assert.True(!ItemCatalog.Listed.Any(d => BlockIds.IsPeat(d.Id)) && ItemCatalog.Listed.Any(d => d.Id == ItemIds.PeatPiece), "im Verzeichnis steht nur das Stück, den Block gibt es nur in der Welt");
        Assert.Equal(ItemIds.PeatPiece, Lexicon.ItemFor(BlockIds.SparsePeat), "H auf dem Boden zeigt das Stück");
        Assert.True(ItemCatalog.Source(ItemIds.PeatPiece).Contains("Sumpf"), ItemCatalog.Source(ItemIds.PeatPiece));
        Assert.Equal("Torf", MarkRules.OfBlock(BlockIds.SparsePeat)?.Name ?? "", "Marker auf der Karte");
        Assert.True(Models.ItemForm(ItemIds.PeatPiece) is { Count: > 4 }, "eigener Körper");
    }
}
