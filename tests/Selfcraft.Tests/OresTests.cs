using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Paket Ores (6): Erze, Metalle, Gestein, Legierungen, Schamotte, Prospektierhacke und Weltentstehung.</summary>
public static class OresTests
{
    private const int C = WorldConstants.WorldCenter;

    private static ItemStack S(ushort id, int count = 1, int data = 0) => new(id, count, data);

    private static Casting.Charge Mix(params (ushort Id, int Count)[] content) => Casting.Mix(content.Select(c => S(c.Id, c.Count)));

    // ---------------- Metalle und Legierungen ----------------

    [Test]
    public static void TheNewMetalsHaveToolsAndFixedIds()
    {
        Assert.Equal((ushort)1451, Metals.Ingot(Metal.Silver), "Silberbarren");
        Assert.Equal((ushort)1527, Metals.Ingot(Metal.BlackBronze), "Schwarzbronzebarren");
        Assert.Equal((ushort)1565, Metals.Ingot(Metal.MeteoricIron), "Meteoreisenbarren");
        Assert.Equal(ItemIds.GoldIngot, Metals.Ingot(Metal.Gold), "der Goldbarren bleibt der alte");
        foreach (var m in new[] { Metal.Silver, Metal.Gold, Metal.BlackBronze, Metal.MeteoricIron })
        {
            var pick = ToolMaterials.Id(m, MaterialPart.Pickaxe);
            Assert.True(ItemRegistry.Tool(pick) is { Kind: ToolKind.Pickaxe }, $"{Metals.Name(m)}: Spitzhacke");
            Assert.True(Forging.All.Any(r => r.Metal == m && r.Output.Id == pick), $"{Metals.Name(m)}: vom Amboss");
            Assert.Equal(m, Metals.IngotMetal(Metals.Ingot(m)), "Barren zurück");
        }
        Assert.True(Forging.IsSmithable(ItemIds.GoldIngot), "Gold lässt sich jetzt schmieden");
        Assert.True(!Forging.IsSmithable(OreIds.ElectrumIngot), "Elektrum nicht");
        Assert.Equal(150, ItemRegistry.Durability(S(OreIds.Pick(Metal.Copper))), "Kupferhacke");
        Assert.Equal(900, ItemRegistry.Durability(S(OreIds.Pick(Metal.MeteoricIron))), "Meteoreisenhacke");
        Assert.True(Forging.All.Any(r => r.Output.Id == OreIds.Pick(Metal.Silver) && r.Metal == Metal.Silver), "Hacke vom Amboss");
        Assert.Equal(StoneAgeMaterials.Id(StoneAgeStuff.Obsidian, StoneAgePart.Chunk), OreIds.ObsidianChunk, "Obsidianbrocken");
        Assert.True(Workpieces.All.Any(w => w.Output.Id == StoneAgeMaterials.Id(StoneAgeStuff.Obsidian, StoneAgePart.Blade)), "Obsidian klopft man");
        Assert.True(Recipes.All.All(r => !r.Output.IsEmpty), "kein Rezept ins Leere (Bolzen gibt es aus diesen Metallen nicht)");
    }

    [Test]
    public static void AlloysNeedTheRightShares()
    {
        var black = Mix((ItemIds.CopperNugget, 16), (OreIds.SilverNugget, 2), (ItemIds.GoldNugget, 2));
        Assert.True(black.Ok && black.Metal == Metal.BlackBronze && black.Units == 100, $"Schwarzbronze: {black}");
        Assert.True(Mix((OreIds.SilverNugget, 10), (ItemIds.GoldNugget, 10)).Metal == Metal.Electrum, "Elektrum");
        Assert.True(Mix((ItemIds.CopperNugget, 14), (OreIds.NickelNugget, 6)).Metal == Metal.Cupronickel, "Kupfernickel");
        Assert.True(Mix((ItemIds.CopperNugget, 2), (ItemIds.Galena, 18)).Metal == Metal.Molybdochalkos, "Molybdochalkos");
        Assert.True(Mix((OreIds.SilverNugget, 9), (ItemIds.Cassiterite, 11)).Metal == Metal.SilverSolder, "Silberlot");
        Assert.True(Mix((ItemIds.Galena, 10), (ItemIds.Cassiterite, 10)).Metal == Metal.LeadSolder, "Weichlot");
        var poor = Mix((ItemIds.CopperNugget, 16), (OreIds.SilverNugget, 1), (ItemIds.GoldNugget, 3));
        Assert.True(!poor.Ok && poor.Problem.Contains("Silber"), $"zu wenig Silber: {poor.Problem}");
        var missing = Mix((ItemIds.CopperNugget, 18), (ItemIds.GoldNugget, 2));
        Assert.True(!missing.Ok && missing.Problem.Contains("fehlt"), $"Silber fehlt: {missing.Problem}");
        Assert.True(Mix((ItemIds.CopperNugget, 18), (ItemIds.Cassiterite, 2)).Metal == Metal.Bronze, "die Bronze bleibt");
        Assert.True(Mix((OreIds.SilverNugget, 20)).Metal == Metal.Silver, "reines Silber");

        Assert.True(!Casting.CanMelt(OreIds.MeteorChunk), "Meteoreisenbrocken gehen in den Rennofen, nicht in den Tiegel");
        Assert.Equal(Metals.Ingot(Metal.MeteoricIron), Metals.CastResult(MoldShape.Ingot, Metal.MeteoricIron), "nur Barren aus der Form");
        Assert.Equal((ushort)0, Metals.CastResult(MoldShape.Pickaxe, Metal.MeteoricIron), "keine Spitzhacke aus der Form");
        Assert.Equal(Selfcraft.Core.Content.ToolHeads.HeadOf(ToolMaterials.Id(Metal.BlackBronze, MaterialPart.Pickaxe)), Metals.CastResult(MoldShape.Pickaxe, Metal.BlackBronze), "Schwarzbronze gießt man");
        Assert.Equal(OreIds.ElectrumIngot, Metals.CastResult(MoldShape.Ingot, Metal.Electrum), "Elektrumbarren");
        var (metal, units, temperature) = Casting.Unpack(Casting.Pack(Metal.MeteoricIron, 300, 1500));
        Assert.True(metal == Metal.MeteoricIron && units == 300 && temperature == 1500, "im Tiegel behalten");
    }

    // ---------------- Schamotte, Farben, Pottasche, Beute ----------------

    [Test]
    public static void RefractoryBricksAreMixedFiredAndBuilt()
    {
        ItemStack clay = S(ItemIds.FireClay), quartz = S(ItemIds.Quartz), bauxite = S(OreIds.Bauxite), olivine = S(OreIds.Olivine), ilmenite = S(OreIds.Ilmenite);
        ushort Out(params ItemStack[] cells)
        {
            var grid = new ItemStack[9];
            for (int i = 0; i < cells.Length; i++) grid[i] = cells[i];
            return Recipes.Match(grid)?.Output.Id ?? 0;
        }
        Assert.Equal(OreIds.RawRefractory(1), Out(clay, clay, quartz, bauxite), "Stufe 1");
        Assert.Equal(OreIds.RawRefractory(2), Out(clay, clay, quartz, bauxite, olivine), "Stufe 2");
        Assert.Equal(OreIds.RawRefractory(3), Out(clay, clay, quartz, bauxite, olivine, ilmenite), "Stufe 3");
        for (int tier = 1; tier <= 3; tier++)
        {
            ItemStack brick = S(OreIds.Refractory(tier)), mortar = S(ItemIds.Mortar);
            Assert.Equal(OreIds.Refractory(tier), FireRules.Fired(OreIds.RawRefractory(tier)), "in der Grube gebrannt");
            Assert.Equal(OreIds.Wall(tier), Out(brick, brick, brick, brick, brick, brick, brick, brick, mortar), "Mauer");
            Assert.Equal(tier, OreIds.WallTier(OreIds.Wall(tier)), "Stufe der Mauer");
            Assert.True(OreIds.IsFurnaceWall(OreIds.Wall(tier)), "gilt als Feuerziegelmauer");
        }

        // auch ein Ofen aus Schamotte sieht wie einer aus: ein Koksofen um (1, 1, 1), gesehen von seiner Ecke aus
        static ushort Coke(ushort wall, int x, int y, int z) =>
            x is < 0 or > 2 || y is < 0 or > 2 || z is < 0 or > 2 || (x, y, z) == (1, 1, 1) ? BlockIds.Air : (x, y, z) == (2, 1, 1) ? BlockIds.CokeOvenDoor : wall;
        int Dressed(ushort wall) => Models.OvenDressing(wall, (x, y, z) => Coke(wall, x, y, z))?.Count ?? 0;
        Assert.True(Dressed(BlockIds.FireBrickWall) > 0, "Koksofen mit Sockel und Krone");
        Assert.Equal(Dressed(BlockIds.FireBrickWall), Dressed(OreIds.Wall(1)), "aus Schamotte genauso");
    }

    [Test]
    public static void CinnabarLapisAndSylviteHaveTheirUses()
    {
        Assert.True(DyeItems.PigmentsOf(Dye.Red).Contains(OreIds.Cinnabar), "Zinnober ist rot");
        Assert.True(DyeItems.PigmentsOf(Dye.Blue).Contains(OreIds.Lapis), "Lapislazuli ist blau");
        var pot = new[] { S(OreIds.Sylvite, 1), Barrels.Bucket(ItemIds.WaterLiquid, 2) };
        var result = Cooking.Evaluate(pot);
        Assert.True(result.Product is { Id: ItemIds.Potash, Count: 2 }, $"ein Sylvin gibt zwei Pottaschen: {result.Problem}");
    }

    [Test]
    public static void OreBlocksDropTheirChunks()
    {
        var rng = new Random(3);
        var pick = ItemRegistry.Tool(ToolMaterials.Id(Metal.Steel, MaterialPart.Pickaxe));
        List<ItemStack> Drop(ushort block) => BlockDrops.Roll(block, pick, rng);
        for (int i = 0; i < 30; i++)
        {
            Assert.True(Drop(OreIds.SilverQuartz)[0] is { Count: 1 or 2 } s && s.Id == OreLumps.Of(OreIds.SilverQuartz)
                && OreLumps.Chunks(s.Id) == new ItemStack(OreIds.SilverNugget, 3), "Silber im Quarz: Klumpen zu 3 Brocken");
            Assert.True(Drop(OreIds.NickelOre) is [{ Count: 1 or 2 } n] && OreLumps.Chunks(n.Id) == new ItemStack(OreIds.NickelNugget, 4), "Nickelklumpen zu 4 Brocken");
            var galena = Drop(OreIds.SilverGalena);
            Assert.True(galena.Any(d => d.Id == OreLumps.Of(OreIds.SilverGalena)) && galena.Any(d => d.Id == ItemIds.Galena), "Silber und Blei");
            Assert.True(Drop(OreIds.Meteorite) is [var m] && m.Id == OreIds.MeteorChunk && m.Count is >= 2 and <= 6, "Meteorit");
            Assert.True(Drop(OreIds.Chert).Any(s => s.Id == ItemIds.StoneChunk), "Hornstein zerfällt in Brocken");
        }
        Assert.True(Drop(OreIds.Phyllite) is [var p] && p.Id == ItemIds.StoneChunk, "Gestein zerfällt in Brocken");
        Assert.True(Drop(OreIds.ObsidianRock).All(s => s.Id == OreIds.ObsidianChunk), "Obsidianbrocken");
    }

    [Test]
    public static void TheNewRocksCountAsRockAndTheOresNotAsRock()
    {
        foreach (ushort rock in new[] { OreIds.Chert, OreIds.Phyllite, OreIds.Peridotite, OreIds.BauxiteRock, OreIds.Kimberlite, OreIds.Suevite, OreIds.RedMarble, OreIds.GreenMarble })
            Assert.True(BlockRegistry.IsRock(rock), BlockRegistry.Get(rock).Name);
        Assert.True(!BlockRegistry.IsRock(OreIds.SilverQuartz) && !BlockRegistry.IsRock(OreIds.Meteorite), "Erz ist kein Gestein");
        Assert.Equal(OreScan.Silver, OreScan.KindOf(OreIds.SilverGalena), "Silber im Scanner");
        Assert.Equal(OreScan.Nickel, OreScan.KindOf(OreIds.NickelOre), "Nickel im Scanner");
        Assert.Equal(OreSearch.Amount(9), "Spuren", "unter zehn");
        Assert.Equal(OreSearch.Amount(10), "wenig", "ab zehn");
    }

    // ---------------- Nahsuche ----------------

    [Test]
    public static void TheProspectingPickNamesTheOresAround()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var pos = g.Feet.Offset(3, 0, 0);
        var blocks = new List<(BlockPos, ushort)> { (pos, BlockIds.Stone) };
        for (int i = 0; i < 12; i++) blocks.Add((pos.Offset(1 + i % 3, i / 6, 2 + i % 2), OreIds.NickelOre));
        for (int i = 0; i < 3; i++) blocks.Add((pos.Offset(-2, i, -3), OreIds.SilverQuartz));
        g.Server.SetBlocks([.. blocks]);
        g.Wait(() => blocks.All(b => g.Block(b.Item1) == b.Item2), "Erz steht");
        ushort pick = OreIds.Pick(Metal.Iron);
        var rock = BlockRegistry.Get(BlockIds.Granite);
        Assert.True(BlockDrops.CanHarvest(rock, ItemRegistry.Tool(pick))
                    && BlockDrops.BreakSeconds(rock, ItemRegistry.Tool(pick)) > BlockDrops.BreakSeconds(rock, ItemRegistry.Tool(Metals.Tool(Metal.Iron, MetalTool.Pickaxe))),
            "bricht Fels, aber langsamer als die Spitzhacke");
        g.Set(0, S(pick));
        g.A.SelectSlot(0);
        g.A.UseBlock(pos, false);
        g.Wait(() => g.Events.OfType<ClientEvent.Chat>().Any(c => c.Text == "In der Nähe: Nickel, wenig.")
            && g.Events.OfType<ClientEvent.Chat>().Any(c => c.Text == "In der Nähe: Silber, Spuren."), "Nickel und Silber genannt");
        g.Wait(() => g.A.Inventory[0].Data == 1, "die Hacke nutzt sich ab");
    }

    // ---------------- Meteoreisen im Rennofen ----------------

    [Test]
    public static void MeteoricIronComesOutOfTheBloomery() => MineralsTests.Run((server, a, pump, feet) =>
    {
        var bloomery = feet.Offset(2, 0, 0);
        server.SetBlocks((bloomery.Offset(0, -1, 0), BlockIds.Granite), (bloomery, BlockIds.Bloomery), (bloomery.Offset(0, 1, 0), BlockIds.BloomeryChimney));
        Assert.Eventually(() => a.World.GetBlock(bloomery) == BlockIds.Bloomery && server.ContainerSlotsForTest(bloomery).Length == 5, pump, "Rennofen steht");
        server.PutInContainerForTest(bloomery, ContainerRules.InputSlot, S(OreIds.MeteorChunk, 5));
        server.PutInContainerForTest(bloomery, ContainerRules.FuelSlot, S(ItemIds.Charcoal, 6));
        server.LightForTest(bloomery);
        Assert.Eventually(() => a.World.GetBlock(bloomery) == BlockIds.BloomeryLit, pump, "brennt");
        var slots = server.ContainerSlotsForTest(bloomery);
        Assert.True(slots[ContainerRules.InputSlot].Count == 1 && slots[ContainerRules.FuelSlot].Count == 4, "vier Brocken und zwei Holzkohle für zwei Barren");
        ushort ingot = Metals.Ingot(Metal.MeteoricIron);
        Assert.Eventually(() => server.ContainerSlotsForTest(bloomery)[ContainerRules.OutputSlot] is { Count: 2 } done && done.Id == ingot, pump, "zwei Barren, ohne Luppe", timeoutMs: 30000);
    });

    // ---------------- Weltentstehung ----------------

    private static readonly ushort[] NewBlocks =
    [
        OreIds.Chert, OreIds.Phyllite, OreIds.Peridotite, OreIds.BauxiteRock, OreIds.Kimberlite, OreIds.Suevite, OreIds.RedMarble, OreIds.GreenMarble, OreIds.ObsidianRock,
        OreIds.SilverQuartz, OreIds.SilverGalena, OreIds.NickelOre, OreIds.IlmeniteOre, OreIds.RhodochrositeOre, OreIds.CinnabarOre, OreIds.LapisOre, OreIds.OlivineOre,
        OreIds.SylviteOre, OreIds.GraphiteOre, OreIds.CorundumOre, OreIds.FluoriteOre, OreIds.DiamondOre, OreIds.EmeraldOre, OreIds.PeridotOre, OreIds.Meteorite,
        OreIds.LooseObsidian, .. Selfcraft.Core.Content.GradedOres.All.Where(OreIds.IsOreBlock),
    ];

    private static int Count(TerrainGenerator gen, ushort block, int x, int y, int z)
    {
        int n = 0;
        var chunk = gen.Generate(new ChunkPos(x >> 5, y >> 5, z >> 5));
        for (int ly = 0; ly < 32; ly++)
        for (int lz = 0; lz < 32; lz++)
        for (int lx = 0; lx < 32; lx++)
            if (chunk.Get(lx, ly, lz) == block) n++;
        return n;
    }

    [Test]
    public static void TheWorldOnlyChangesWhereThePackAddsSomething()
    {
        var with = new TerrainGenerator(4711) { RockSands = false }; // Höhlensand richtet sich nach dem Fels darunter
        var without = new TerrainGenerator(4711) { OreContent = false, RockSands = false };
        var found = new Dictionary<ushort, int>();
        for (int cx = (C >> 5) - 3; cx <= (C >> 5) + 3; cx++)
        for (int cz = (C >> 5) - 3; cz <= (C >> 5) + 3; cz++)
        for (int cy = 0; cy < 6; cy++)
        {
            var a = with.Generate(new ChunkPos(cx, cy, cz));
            var b = without.Generate(new ChunkPos(cx, cy, cz));
            for (int ly = 0; ly < 32; ly++)
            for (int lz = 0; lz < 32; lz++)
            for (int lx = 0; lx < 32; lx++)
            {
                ushort now = a.Get(lx, ly, lz), before = b.Get(lx, ly, lz);
                if (now == before) continue;
                if (Rocks.IsLoose(now) && (before == BlockIds.Air || BlockRegistry.IsLoose(before) || BlockRegistry.Get(before).Replaceable)) continue; // auf neuem Fels liegen dessen Steine
                Assert.True(NewBlocks.Contains(now), $"unerwartete Änderung: {before} wurde {now}");
                Assert.True(BlockRegistry.IsRock(before) || now == OreIds.LooseObsidian && before == BlockIds.Air, $"nur Gestein ersetzt: {before} wurde {now}");
                found[now] = found.GetValueOrDefault(now) + 1;
            }
        }
        Console.WriteLine("    in 49 Säulen: " + string.Join(", ", found.OrderByDescending(f => f.Value).Select(f => $"{BlockRegistry.Get(f.Key).Name} {f.Value}")));
    }

    /// <summary>Eine Stelle im Vulkanland, möglichst nah an der Weltmitte.</summary>
    private static (int X, int Z) Volcanic(TerrainGenerator gen)
    {
        for (int ring = 0; ring < 120; ring++)
        for (int k = 0; k < System.Math.Max(1, ring * 8); k++)
        {
            double turn = 2 * System.Math.PI * k / System.Math.Max(1, ring * 8);
            int x = C + (int)(System.Math.Cos(turn) * ring * 256), z = C + (int)(System.Math.Sin(turn) * ring * 256);
            if (gen.ProvinceAt(x, z, gen.GroundWithoutLakes(x, z).Height) == Province.Basalt) return (x, z);
        }
        throw new InvalidOperationException("kein Vulkanland im Umkreis von 30000");
    }

    [Test]
    public static void EveryOreAndRockIsSomewhereInTheWorld()
    {
        var gen = new TerrainGenerator(4711);
        foreach (ushort block in new[]
                 {
                     OreIds.SilverQuartz, OreIds.SilverGalena, OreIds.NickelOre, OreIds.IlmeniteOre, OreIds.RhodochrositeOre, OreIds.CinnabarOre, OreIds.LapisOre,
                     OreIds.OlivineOre, OreIds.SylviteOre, OreIds.GraphiteOre, OreIds.CorundumOre, OreIds.FluoriteOre, OreIds.DiamondOre, OreIds.EmeraldOre, OreIds.PeridotOre,
                 })
        {
            var pockets = gen.OrePocketsNear(block, C, C, 1200).Take(25).ToList();
            Assert.True(pockets.Count > 0, $"{BlockRegistry.Get(block).Name}: kein Nest im Umkreis von 1200");
            int blocks = 0;
            foreach (var p in pockets)
            {
                blocks += Count(gen, block, p.X, p.Y, p.Z);
                if (blocks > 0) break;
            }
            Assert.True(blocks > 0, $"{BlockRegistry.Get(block).Name}: steht in keinem der {pockets.Count} Nester");
        }
        foreach (ushort rock in new[] { OreIds.Chert, OreIds.Phyllite, OreIds.Peridotite, OreIds.BauxiteRock, OreIds.Kimberlite, OreIds.RedMarble, OreIds.GreenMarble, OreIds.ObsidianRock })
        {
            var (x, z) = rock == OreIds.ObsidianRock ? Volcanic(gen) : (C, C); // Obsidian gibt es nur im Vulkanland
            var patches = gen.RockPocketsNear(rock, x, z, 1500).Take(25).ToList();
            Assert.True(patches.Count > 0, $"{BlockRegistry.Get(rock).Name}: kein Fleck im Umkreis");
            Assert.True(patches.Any(p => Count(gen, rock, p.X, p.Y, p.Z) > 0), $"{BlockRegistry.Get(rock).Name}: steht in keinem Fleck");
        }
    }

    [Test]
    public static void ACraterHoldsMeteorites()
    {
        var gen = new TerrainGenerator(4711);
        var craters = gen.CratersNear(C, C, 4000).Take(10).ToList();
        Assert.True(craters.Count > 0, "kein Krater im Umkreis von 4000");
        var c = craters[0];
        int y = gen.GroundAt(c.X, c.Z).Height - c.Depth;
        Console.WriteLine($"    Krater bei {c.X} | {y} | {c.Z}, Halbmesser {c.Radius}, {craters.Count} in der Nähe");
        Assert.True(Count(gen, OreIds.Meteorite, c.X, y, c.Z) > 0, "Meteorit in der Mitte");
        Assert.True(Count(gen, OreIds.Suevite, c.X, y, c.Z) > 10, "Trümmerstein im Krater");
    }

    [Test]
    public static void SilverShowsUpForTheProspector()
    {
        var gen = new TerrainGenerator(4711);
        var p = gen.OrePocketsNear(OreIds.SilverQuartz, C, C, 1000).First();
        Assert.True(OreTraces.At(gen, p.X, p.Z)[OreScan.Silver] >= OreTraces.MaxLevel - 1, "genau darüber deutlich");
    }
}
