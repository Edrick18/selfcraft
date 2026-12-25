using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Böden der Klimazonen als Acker: Fruchtbarkeit, Hacke und Karst, Ernte, Eichensamen, Erde beim Abbauen und Blickziel.</summary>
public static class ClimateSoilTests
{
    /// <summary>Boden, seine Stufe und eine Pflanze, die in der Welt darauf wächst.</summary>
    private static readonly (ushort Ground, int Tier, ushort Plant)[] Fertile =
    [
        (BlockIds.HeathSoil, 0, BlockIds.Heather), (BlockIds.LichenGround, 0, BlockIds.Lichen), (BlockIds.CrackedEarth, 0, BlockIds.DryGrassTuft),
        (BlockIds.MossGround, 1, BlockIds.CottonGrass), (BlockIds.DryTurf, 1, BlockIds.SavannaGrass),
    ];

    private static readonly ushort[] Barren =
        [BlockIds.Firn, BlockIds.Sand, BlockIds.StonySand, BlockIds.Sandstone, BlockIds.Gravel, BlockIds.Ice, BlockIds.SnowyIce, BlockIds.Clay, BlockIds.Stone];

    private static string Name(ushort id) => BlockRegistry.Get(id).Name;

    [Test]
    public static void ClimateSoilsHaveFertility()
    {
        foreach (var (ground, tier, _) in Fertile)
        {
            Assert.Equal(tier, Soil.GroundTier(ground), $"{Name(ground)}: Stufe");
            Assert.Equal(tier == 0 ? 5 : 25, Soil.Percent(Soil.GroundTier(ground)), $"{Name(ground)}: Prozent");
            Assert.True(Soil.CanTill(ground) && Soil.CanPlant(ground), $"{Name(ground)} lässt sich hacken und bepflanzen");
            // Erzeugung und Zeichnung fragen weiter nach gewöhnlicher Erde und Gras: daran darf sich nichts ändern
            Assert.True(Soil.Tier(ground) == -1 && !Soil.IsGrass(ground) && !Soil.IsDirt(ground), $"{Name(ground)} ist kein gewöhnliches Gras");
        }
        foreach (ushort ground in Barren)
            Assert.True(!Soil.CanTill(ground) && !Soil.CanPlant(ground), $"{Name(ground)} trägt keinen Acker");
        for (int t = 0; t < Soil.Tiers; t++)
        {
            Assert.True(Soil.GroundTier(Soil.Dirt(t)) == t && Soil.GroundTier(Soil.Grass(t)) == t && Soil.GroundTier(Soil.Farmland(t)) == t, $"Stufe {t} gewöhnlicher Böden bleibt");
            Assert.True(Soil.CanTill(Soil.Dirt(t)) && Soil.CanTill(Soil.Grass(t)) && !Soil.CanTill(Soil.Farmland(t)) && Soil.CanPlant(Soil.Farmland(t)), $"Stufe {t}: Acker ist schon gehackt");
        }
    }

    [Test]
    public static void DiggingGivesEarthOfTheSameFertility()
    {
        var rng = new Random(5);
        foreach (var (ground, tier, _) in Fertile)
            Assert.True(BlockDrops.Roll(ground, null, rng) is [var drop] && drop == new ItemStack(Soil.Dirt(tier), 1), $"{Name(ground)} gibt Erde ({Soil.Percent(tier)} %)");
        Assert.True(BlockDrops.Roll(BlockIds.Firn, null, rng).Count == 0 && BlockDrops.Roll(BlockIds.StonySand, null, rng)[0].Id == BlockIds.Sand, "Firn gibt nichts, steiniger Sand Sand");
    }

    [Test]
    public static void LookingAtTheGroundNamesItsFertility()
    {
        var map = new ChunkMap();
        var at = new BlockPos(3, 3, 3);
        string Seen(ushort id) => BlockInfo.StateText(map, at, id);
        foreach (var (ground, tier, _) in Fertile)
        {
            Assert.Equal($"Fruchtbarkeit {Soil.Percent(tier)} %", Seen(ground), Name(ground));
            Assert.Equal(Seen(Soil.Grass(tier)), Seen(ground), $"{Name(ground)}: wie Gras derselben Stufe");
        }
        foreach (ushort ground in Barren) Assert.Equal("", Seen(ground), Name(ground));
    }

    [Test]
    public static void HeatherAndBroomFeedBees()
    {
        Assert.True(Bees.IsFlower(BlockIds.Heather) && Bees.IsFlower(BlockIds.Broom) && Bees.IsFlower(BlockIds.Flower0), "Heidekraut, Ginster und Wiesenblumen");
        Assert.True(!Bees.IsFlower(BlockIds.SilverGrass) && !Bees.IsFlower(BlockIds.DwarfShrub) && !Bees.IsFlower(BlockIds.TallGrass), "Gras und Zwergstrauch nicht");
        var (flowers, _) = Bees.Around((x, y, z) => y == 0 && x is > 0 and <= 3 && z is > 0 and <= 2 ? BlockIds.Heather : BlockIds.Air, default);
        Assert.True(flowers == 6 && flowers >= Bees.FlowersNeeded(0), "ein Fleck Heide genügt einem Volk");
    }

    // ---------------- Auf dem Server ----------------

    /// <summary>Ein Server mit Anna auf einer ebenen Steinfläche (Blick nach Norden), auf der die Tests ihre Böden auslegen.</summary>
    private sealed class Yard : IDisposable
    {
        private readonly string _dir = MechanicsTests.TempDir();
        public GameServer Server { get; }
        public GameClient Player { get; }
        public BlockPos Feet { get; }

        public Yard()
        {
            Server = new GameServer(MechanicsTests.Options(_dir));
            Server.Start();
            Player = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            Feet = Player.StartPosition.ToBlockPos();
            Assert.Eventually(() => Player.World.HasChunk(Feet.Chunk), Pump, "Chunk");
            var set = new List<(BlockPos, ushort)>();
            for (int dz = -6; dz <= 6; dz++)
            for (int dx = -6; dx <= 6; dx++)
            {
                set.Add((Feet.Offset(dx, -1, dz), BlockIds.Granite));
                for (int dy = 0; dy <= 10; dy++) set.Add((Feet.Offset(dx, dy, dz), BlockIds.Air));
            }
            Put([.. set]);
            Player.SendMove(new Vec3d(Feet.X + 0.5, Feet.Y, Feet.Z + 0.5), 0, 0);
        }

        public void Pump() => Player.Poll(_ => { });

        public ushort At(BlockPos pos) => Player.World.GetBlock(pos);

        public void Put(params (BlockPos Pos, ushort Id)[] blocks)
        {
            Server.SetBlocks(blocks);
            Assert.Eventually(() => blocks.All(b => At(b.Pos) == b.Id), Pump, "Blöcke gesetzt");
        }

        public void Hold(ushort id, int count = 1)
        {
            Server.SetSlotForTest("Anna", 0, new ItemStack(id, count));
            Assert.Eventually(() => Player.Inventory[0].Id == id && Player.Inventory[0].Count == count && Player.Inventory[0].Data == 0, Pump, ItemRegistry.Get(id).Name);
            Player.SelectSlot(0);
            Pump();
        }

        public void Dispose()
        {
            Player.Dispose();
            Server.Dispose();
            try { Directory.Delete(_dir, recursive: true); } catch { /* egal */ }
        }
    }

    [Test]
    public static void HoeTurnsClimateGroundIntoFarmland()
    {
        using var yard = new Yard();
        var row = Fertile.Select((f, i) => (f.Ground, f.Tier, f.Plant, Pos: yard.Feet.Offset(i - 2, -1, -2))).ToList();
        yard.Put([.. row.SelectMany(f => new[] { (f.Pos, f.Ground), (f.Pos.Offset(0, 1, 0), f.Plant) })]);
        yard.Hold(ItemIds.FlintHoe);
        foreach (var (ground, tier, plant, pos) in row)
        {
            yard.Player.UseBlock(pos);
            Assert.Eventually(() => yard.At(pos) == Soil.Farmland(tier), yard.Pump, $"{Name(ground)} wird Acker ({Soil.Percent(tier)} %)");
            Assert.Eventually(() => yard.At(pos.Offset(0, 1, 0)) == BlockIds.Air, yard.Pump, $"{Name(plant)} ist weg");
            double natural = Soil.Percent(tier);
            Assert.True(yard.Server.SoilNutrientsAt(pos) == new SoilNutrients(natural, natural, natural), $"{Name(ground)}: frischer Acker mit {natural} % je Nährstoff");
        }
        Assert.Eventually(() => yard.Player.Inventory[0].Data == row.Count, yard.Pump, "jeder Schlag kostet die Hacke einen Punkt");

        // Schnee auf dem Boden stört nicht
        var snowy = yard.Feet.Offset(0, -1, 2);
        yard.Put((snowy, BlockIds.MossGround), (snowy.Offset(0, 1, 0), BlockIds.SnowLayer));
        yard.Player.UseBlock(snowy);
        Assert.Eventually(() => yard.At(snowy) == Soil.Farmland(1), yard.Pump, "verschneites Moos wird Acker");
    }

    [Test]
    public static void SandFirnAndStoneStayUntilled()
    {
        using var yard = new Yard();
        // im Halbkreis vor Anna; zum Schluss Heideboden als Zeichen, dass alle Schläge davor schon angekommen sind
        var spots = Barren.Select((id, i) => (Id: id, Pos: yard.Feet.Offset(i % 5 - 2, -1, -2 - i / 5))).ToList();
        yard.Put([.. spots.Select(s => (s.Pos, s.Id))]);
        var heath = yard.Feet.Offset(0, -1, 2);
        yard.Put((heath, BlockIds.HeathSoil));
        yard.Hold(ToolForms.Of(Metal.Copper, ToolForm.Karst));
        foreach (var (_, pos) in spots) yard.Player.UseBlock(pos);
        yard.Player.UseBlock(heath);
        Assert.Eventually(() => yard.At(heath) == Soil.Farmland(0), yard.Pump, "der Heideboden daneben schon");
        foreach (var (id, pos) in spots) Assert.Equal(id, yard.At(pos), $"{Name(id)} bleibt");
        Assert.True(yard.Player.Inventory[0].Data <= 1, "umsonst nutzt sich nichts ab");
    }

    [Test]
    public static void KarstLoosensItsNeighboursToo()
    {
        using var yard = new Yard();
        var mid = yard.Feet.Offset(0, -1, -2);
        yard.Put((mid.Offset(-1, 0, 0), BlockIds.DryTurf), (mid, BlockIds.HeathSoil), (mid.Offset(1, 0, 0), BlockIds.LichenGround), (mid.Offset(2, 0, 0), BlockIds.HeathSoil),
            (mid.Offset(0, 1, 0), BlockIds.Heather), (mid.Offset(1, 1, 0), BlockIds.Lichen));
        yard.Hold(ToolForms.Of(Metal.Copper, ToolForm.Karst));
        yard.Player.UseBlock(mid);
        Assert.Eventually(() => yard.At(mid.Offset(-1, 0, 0)) == Soil.Farmland(1) && yard.At(mid) == Soil.Farmland(0) && yard.At(mid.Offset(1, 0, 0)) == Soil.Farmland(0),
            yard.Pump, "drei auf einmal, jeder mit seiner Fruchtbarkeit");
        Assert.Eventually(() => yard.Player.Inventory[0].Data == 3, yard.Pump, "drei Punkte Haltbarkeit");
        Assert.Equal(BlockIds.HeathSoil, yard.At(mid.Offset(2, 0, 0)), "der vierte bleibt");

        // Sand daneben lockert auch der Karst nicht
        var edge = yard.Feet.Offset(0, -1, 2);
        yard.Put((edge.Offset(-1, 0, 0), BlockIds.Sand), (edge, BlockIds.CrackedEarth), (edge.Offset(1, 0, 0), BlockIds.StonySand));
        yard.Player.UseBlock(edge);
        Assert.Eventually(() => yard.At(edge) == Soil.Farmland(0), yard.Pump, "rissige Erde");
        Assert.True(yard.At(edge.Offset(-1, 0, 0)) == BlockIds.Sand && yard.At(edge.Offset(1, 0, 0)) == BlockIds.StonySand, "Sand bleibt Sand");
    }

    [Test]
    public static void HeathGrowsARyeHarvest()
    {
        using var yard = new Yard();
        var field = yard.Feet.Offset(0, -1, -2);
        var plant = field.Offset(0, 1, 0);
        yard.Put((field, BlockIds.HeathSoil), (plant, BlockIds.Heather), (field.Offset(1, 0, 0), BlockIds.Water));
        yard.Hold(ItemIds.FlintHoe);
        yard.Player.UseBlock(field);
        Assert.Eventually(() => yard.At(field) == Soil.Farmland(0), yard.Pump, "Heide gehackt");
        yard.Hold(Farming.Rye.Seed);
        yard.Player.UseBlock(field);
        Assert.Eventually(() => Farming.Rye.IsStage(yard.At(plant)), yard.Pump, "Roggen gesät");

        // so karg (5 %), dass ohne Dünger lange nichts reift; gedüngt wächst er wie überall
        yard.Server.AdvanceFarmlandForTest(field, 24 * 24, temperature: 15);
        yard.Pump();
        Assert.True(Farming.Rye.IsStage(yard.At(plant)) && yard.At(plant) != Farming.Rye.RipeStage, "ohne Dünger nach 24 Tagen nicht reif");
        yard.Server.SetSoilNutrients(field, new SoilNutrients(100, 100, 100));
        yard.Server.AdvanceFarmlandForTest(field, 40 * 24, temperature: 15);
        Assert.Eventually(() => yard.At(plant) == Farming.Rye.RipeStage, yard.Pump, "gedüngt reif");
        yard.Player.RequestBreak(plant);
        Assert.Eventually(() => yard.At(plant) == BlockIds.Air, yard.Pump, "geerntet");
        yard.Player.SendMove(new Vec3d(plant.X + 0.5, plant.Y, plant.Z + 0.5), 0, 0);
        Assert.Eventually(() => yard.Player.Inventory.CountOf(ItemIds.Rye) >= 2, yard.Pump, "Roggen aufgesammelt");
        Assert.Equal(Soil.Farmland(0), yard.At(field), "Acker bleibt");
    }

    [Test]
    public static void AcornsRootInClimateGround()
    {
        using var yard = new Yard();
        var row = Fertile.Select((f, i) => (f.Ground, Pos: yard.Feet.Offset(i - 2, -1, -2))).ToList();
        var sand = yard.Feet.Offset(1, -1, 2);
        yard.Put([.. row.Select(f => (f.Pos, f.Ground)), (sand, BlockIds.StonySand)]);
        yard.Hold(ItemIds.OakSeed, 9);
        yard.Player.UseBlock(sand, sneak: true);
        foreach (var (ground, pos) in row)
        {
            yard.Player.UseBlock(pos, sneak: true);
            Assert.Eventually(() => yard.At(pos.Offset(0, 1, 0)) == BlockIds.TreeSeedling, yard.Pump, $"Eichensamen in {Name(ground)}");
        }
        Assert.True(yard.At(sand.Offset(0, 1, 0)) != BlockIds.TreeSeedling, "in steinigem Sand wurzelt nichts");
    }
}
