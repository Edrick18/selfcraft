using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Gruppe Natur: weitere Wasserpflanzen und Korallen, Absterben, Korallensteine, Flechten, Teichbinse, Ruinenfunde und verzweigtes Laub.</summary>
public static partial class NatureTests
{
    private static IEnumerable<BlockDef> Mine => BlockRegistry.All.Where(d => Nature.Is(d.Id));

    // ---------------- Blöcke, Bilder, Gegenstände ----------------

    [Test]
    public static void EveryBlockHasNameBodyAndItem()
    {
        var listed = ItemCatalog.Listed.Select(i => i.Id).ToHashSet();
        var names = ItemCatalog.Listed.Where(i => Nature.Is(i.Id) || NatureItems.Is(i.Id)).Select(i => i.Name).ToList();
        Assert.Equal(names.Count, names.Distinct().Count(), "jeder Name in der Liste nur einmal");
        foreach (var d in Mine)
        {
            Assert.True(Nature.IsTile(d.TileSide) && Nature.IsTile(d.TileTop), $"{d.Name}: eigene Kachel");
            Assert.Equal(!Nature.WorldOnly(d.Id) && d.Id != BlockIds.CoralFence, listed.Contains(d.Id), $"{d.Name} ({d.Key}) in der Gegenstandsliste");
            if (!Nature.IsBranchy(d.Id)) Assert.Equal(Nature.ItemOf(d.Id), d.Drop, $"{d.Name}: gibt sich selbst");
            if (d.Render != RenderKind.Model) continue;
            for (int v = 0; v < 8; v++)
                Assert.True((Nature.IsWet(d.Id) ? Models.WaterlifeForm(d.Id, v, WaterlifeEnd.Free) : Models.NatureForm(d.Id, v)) is { Count: > 0 and <= 140 }, $"{d.Name}: Abwandlung {v}");
        }
        foreach (var i in NatureItems.Defs()) Assert.True(Models.ItemForm(i.Id) is { Count: > 3 }, $"{i.Name}: Körper");
    }

    [Test]
    public static void TilesAreDrawnAndDiffer()
    {
        var seen = new Dictionary<string, int>();
        for (int k = 0; k < Nature.TileCount; k++)
        {
            var sb = new System.Text.StringBuilder();
            bool any = false;
            for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
            {
                var (r, g, b, a) = TextureAtlas.Pixel(Nature.Tile(k), x, y);
                any |= a > 0 && r + g + b > 0;
                sb.Append(r).Append(',').Append(g).Append(',').Append(b).Append(',').Append(a).Append(' ');
            }
            Assert.True(any, $"Kachel {k} ist gemalt");
            if (k < Nature.TileBranchy) Assert.True(seen.TryAdd(sb.ToString(), k), $"Kachel {k} gleicht Kachel {seen.GetValueOrDefault(sb.ToString())}");
        }
    }

    // ---------------- Wasser ----------------

    /// <summary>
    /// Der zweite Bereich der Wasserwelt ist nichts als Wasser mit etwas darin: Jede Frage, an der Fließen, Schwimmen, Schöpfen und Zeichnen hängen, geht
    /// aus wie beim alten Bereich.
    /// </summary>
    [Test]
    public static void WetBlocksCountAsStillWaterEverywhere()
    {
        foreach (var d in Mine)
        {
            bool wet = Nature.IsWet(d.Id);
            Assert.Equal(wet, Waterlife.Is(d.Id), $"{d.Name} ({d.Key}): Wasserwelt");
            Assert.Equal(wet, BlockRegistry.IsLiquid(d.Id), $"{d.Name} ({d.Key}): flüssig");
            Assert.Equal(wet, BlockRegistry.IsStillWater(d.Id), $"{d.Name} ({d.Key}): stehendes Wasser");
            Assert.Equal(wet ? 0 : -1, BlockRegistry.FlowLevel(d.Id), $"{d.Name} ({d.Key}): Wasserstufe");
            if (!wet) continue;
            Assert.True(!d.Solid && !BlockRegistry.IsFreeOnLand(d.Id), $"{d.Name}: man schwimmt hindurch, und es läuft kein Wasser hinein");
            Assert.True(!Blazes.Burnable(d.Id), $"{d.Name} brennt nicht");
        }
    }

    [Test]
    public static void PickingUnderWaterLeavesWaterAndNothingFlowsAway()
    {
        using var rig = new Rig();
        // ein Becken von drei mal drei Blöcken, zwei tief, dicht aus Stein
        var parts = new List<(BlockPos, ushort)>();
        for (int x = 1; x <= 5; x++)
        for (int z = -2; z <= 2; z++)
        for (int y = -1; y <= 1; y++)
            parts.Add((rig.At(x, y, z), y >= 0 && x is >= 2 and <= 4 && z is >= -1 and <= 1 ? BlockIds.Water : BlockIds.Stone));
        ushort[] grown = [Nature.Coral(0), BlockIds.SpikedMilfoil, Nature.Sponge(0, 1), BlockIds.MoreAnemone0, BlockIds.ReefFringe0, BlockIds.FanWorms, Nature.Dead(ReefForm.Fan, true), BlockIds.SeaLace, BlockIds.ColouredEelgrass];
        rig.Build([.. parts]);
        var cells = new List<BlockPos>();
        for (int i = 0; i < 9; i++) cells.Add(rig.At(2 + i % 3, 0, i / 3 - 1));
        rig.Build([.. cells.Select((p, i) => (p, grown[i]))]);
        rig.Server.ClearInventoryForTest("Anna");
        rig.Client.SendMove(new Vec3d(rig.O.X + 1.5, rig.O.Y + 2, rig.O.Z + 0.5), 0, 0, false);
        for (int i = 0; i < 9; i++)
        {
            var p = cells[i];
            rig.Client.RequestBreak(p);
            Assert.Eventually(() => rig.Block(p) == BlockIds.Water, rig.Pump, $"{BlockRegistry.Get(grown[i]).Name}: zurück bleibt Wasser, ist {BlockRegistry.Get(rig.Block(p)).Name}");
            Assert.Eventually(() => rig.Total(Nature.ItemOf(grown[i])) == 1, rig.Pump, $"{BlockRegistry.Get(grown[i]).Name}: gibt sich selbst");
        }
        Assert.Eventually(() => rig.Server.PendingWaterUpdates == 0, rig.Pump, "das Wasser kommt zur Ruhe");
        foreach (var (p, id) in parts) Assert.Equal(id, rig.Block(p), "das Becken steht wie vorher");
    }

    [Test]
    public static void WetThingsArePlacedIntoWaterOnly()
    {
        using var rig = new Rig();
        var pool = rig.At(2, 0, 1);
        var land = rig.At(2, 0, -1);
        rig.Build((rig.At(1, 0, 1), BlockIds.Stone), (rig.At(3, 0, 1), BlockIds.Stone), (rig.At(2, 0, 0), BlockIds.Stone), (rig.At(2, 0, 2), BlockIds.Stone), (pool, BlockIds.Water),
            (rig.At(2, -1, 1), BlockIds.Stone), (rig.At(2, -1, -1), BlockIds.Stone));
        rig.Hold(Nature.Coral(3), 2);
        rig.Client.RequestPlace(land, 2);
        Assert.Equal(2, rig.Settled(Nature.Coral(3)), "an Land geht es nicht");
        Assert.Equal(BlockIds.Air, rig.Block(land), "dort bleibt Luft");
        rig.Place(pool, 2, Nature.Coral(3), "im Wasser schon");

        // eine tote Koralle steht an Land wie im Wasser, als dieselbe Sache
        ushort dead = Nature.Dead(ReefForm.Shrub);
        rig.Build((pool, BlockIds.Water));
        rig.Hold(dead, 2);
        rig.Place(land, 2, dead, "an Land");
        rig.Place(pool, 2, Nature.Dead(ReefForm.Shrub, true), "im Wasser steht sie im Wasser");
        rig.Client.RequestBreak(pool);
        Assert.Eventually(() => rig.Block(pool) == BlockIds.Water, rig.Pump, "auch da bleibt Wasser zurück");
        rig.Client.RequestBreak(land);
        Assert.Eventually(() => rig.Total(dead) == 2, rig.Pump, "beide Male kommt dasselbe Stück heraus");
    }

    [Test]
    public static void WaterLiliesAreTakenAlong()
    {
        using var rig = new Rig();
        var pool = rig.At(2, 0, 1);
        rig.Build((rig.At(1, 0, 1), BlockIds.Stone), (rig.At(3, 0, 1), BlockIds.Stone), (rig.At(2, 0, 0), BlockIds.Stone), (rig.At(2, 0, 2), BlockIds.Stone), (pool, BlockIds.Water),
            (rig.At(2, -1, 1), BlockIds.Stone), (rig.At(2, -1, -1), BlockIds.Stone));
        foreach (ushort lily in new[] { BlockIds.WaterLily, BlockIds.WaterLilyBloom, BlockIds.Pondweed })
        {
            Assert.True(ItemCatalog.Listed.Any(i => i.Id == lily), BlockRegistry.Get(lily).Name + " steht in der Liste");
            rig.Hold(lily, 1);
            rig.Client.RequestPlace(pool, 2); // ins Wasser gehalten kommt sie obenauf
            Assert.Eventually(() => rig.Block(pool.Offset(0, 1, 0)) == lily, rig.Pump, BlockRegistry.Get(lily).Name + " schwimmt");
            Assert.Equal(BlockIds.Water, rig.Block(pool), "darunter bleibt Wasser");
            rig.Client.RequestBreak(pool.Offset(0, 1, 0));
            Assert.Eventually(() => rig.Total(lily) == 1, rig.Pump, "und kommt wieder mit");
        }
        rig.Hold(BlockIds.WaterLily, 1);
        rig.Client.RequestPlace(rig.At(2, 0, -1), 2);
        rig.Settled(BlockIds.WaterLily);
        Assert.True(rig.Block(rig.At(2, 0, -1)) == BlockIds.Air && rig.Client.Inventory[0].Id == BlockIds.WaterLily, "auf dem Trockenen hält sie nicht");
    }

    /// <summary>Man schwimmt durch die neuen Blöcke Schritt für Schritt genau wie durch Wasser.</summary>
    [Test]
    public static void SwimmingFeelsLikeWater()
    {
        List<Vec3d> Swim(ushort fill)
        {
            var body = new Core.Physics.PlayerBody { Position = new Vec3d(8.5, 6, 8.5) };
            var world = new Filled(fill);
            var path = new List<Vec3d>();
            for (int i = 0; i < 80; i++)
            {
                body.Step(world, new Core.Physics.MoveInput(1, 0, i > 40, false, false), 0.05);
                Assert.True(body.InWater, $"{BlockRegistry.Get(fill).Name}: unter Wasser");
                path.Add(body.Position);
            }
            return path;
        }
        var plain = Swim(BlockIds.Water);
        foreach (ushort id in new[] { BlockIds.SpikedMilfoil, BlockIds.SeaLace, Nature.Coral(0), Nature.Sponge(1, 1), BlockIds.MoreAnemone0, BlockIds.ReefCrust0, BlockIds.BoneWorms, Nature.Dead(ReefForm.Brain, true) })
            Assert.True(Swim(id).SequenceEqual(plain), $"{BlockRegistry.Get(id).Name}: derselbe Weg wie im Wasser");
    }

    /// <summary>Überall derselbe Block, unter Höhe 0 Stein.</summary>
    private sealed class Filled(ushort id) : IBlockAccess
    {
        public ushort GetBlock(int x, int y, int z) => y < 0 ? BlockIds.Stone : id;
        public bool IsLoaded(int x, int y, int z) => true;
    }

    /// <summary>Speichern und Laden: Was im Wasser, an Land und unter dem Laub steht, ist danach noch da.</summary>
    [Test]
    public static void EverythingIsStillThereAfterLoading()
    {
        string dir = MechanicsTests.TempDir();
        ushort[] ids = [.. Mine.Select(d => d.Id)];
        try
        {
            BlockPos At(BagServerTests.Game g, int i) => g.Feet.Offset(i % 12 - 6, 20 + i / 144, i / 12 % 12 - 6);
            using (var g = new BagServerTests.Game(dir))
            {
                g.Server.SetBlocks([.. ids.Select((id, i) => (At(g, i), id))]);
                g.Wait(() => ids.Select((id, i) => g.A.World.GetBlock(At(g, i)) == id).All(ok => ok), "gesetzt");
                g.Server.Stop();
            }
            using (var g = new BagServerTests.Game(dir))
            {
                g.Wait(() => g.A.World.HasChunk(At(g, 0).Chunk) && g.A.World.HasChunk(At(g, ids.Length - 1).Chunk), "wieder geladen");
                for (int i = 0; i < ids.Length; i++) Assert.Equal(ids[i], g.A.World.GetBlock(At(g, i)), $"{BlockRegistry.Get(ids[i]).Name} nach dem Laden");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    // ---------------- Absterben ----------------

    [Test]
    public static void ReefLifeDiesOutOfTheWater()
    {
        ushort first = Waterlife.Coral(CoralForm.Staghorn, 0);
        var (fresh, transition, _) = Farming.Perish(first);
        Assert.True(fresh == 72 && transition == 96, "Geweihkoralle: drei Tage frisch, vier am Absterben");
        Assert.Equal(Nature.Dead(ReefForm.Staghorn), Farming.Spoiled(new ItemStack(first, 5)).Id, "danach ist sie bleich");
        Assert.Equal(5, Farming.Spoiled(new ItemStack(first, 5)).Count, "keine geht verloren");
        foreach (var d in Mine.Where(d => Nature.IsCoral(d.Id) || Nature.IsSponge(d.Id)))
        {
            Assert.True(Farming.IsPerishable(d.Id), $"{d.Name} stirbt ab");
            Assert.True(Nature.IsDead(Farming.Spoiled(new ItemStack(d.Id, 1)).Id), $"{d.Name} wird zur toten Form");
        }
        foreach (ushort piece in NatureItems.Pieces.Where(NatureItems.IsLivePiece))
            Assert.Equal(NatureItems.DeadPiece, Farming.Spoiled(new ItemStack(piece, 3)).Id, "ein Stück bleicht aus");
        Assert.Equal(ItemIds.Rot, Farming.Spoiled(new ItemStack(BlockIds.MoreAnemone0, 2)).Id, "eine Anemone verfault");
        foreach (var d in Mine.Where(d => Nature.IsDead(d.Id))) Assert.True(!Farming.IsPerishable(d.Id), $"{d.Name} hält für immer");
        Assert.True(!Farming.IsPerishable(NatureItems.DeadPiece) && !Farming.IsPerishable(BlockIds.SpikedMilfoil), "tote Stücke und Wasserpflanzen halten");
    }

    // ---------------- Fund und Rezept ----------------

    [Test]
    public static void ReefRockCrumblesIntoPiecesOfItsColour()
    {
        var rng = new Random(5);
        for (int c = 0; c < NatureItems.Colours; c++)
        {
            ushort rock = NatureItems.RockOf(c), piece = (ushort)(NatureItems.Piece0 + c);
            Assert.True(Waterlife.IsReefRock(rock), "Korallenfels");
            var counts = Enumerable.Range(0, 400).Select(_ => BlockDrops.Roll(rock, ItemRegistry.Tool(ItemIds.FlintPickaxe), rng)).ToList();
            Assert.True(counts.All(l => l is [{ Count: 2 or 3 } one] && one.Id == piece), $"{BlockRegistry.Get(rock).Name}: zwei bis drei Stücke seiner Farbe");
            Assert.True(counts.Average(l => l[0].Count) is > 2.35 and < 2.65, "im Mittel zweieinhalb");
            var back = Recipes.All.Single(r => r.Output.Id == rock);
            Assert.True(back.Exact && back.Inputs.Length == NatureItems.PiecesPerBlock && back.Inputs.All(i => i == piece), "vier davon geben wieder einen Block");
        }
    }

    [Test]
    public static void CoralStonesAreMadeFromAnyPieces()
    {
        var have = new Inventory();
        have.SetSlot(0, new ItemStack(NatureItems.Piece0, 5));
        have.SetSlot(1, new ItemStack(NatureItems.DeadPiece, 9));
        have.SetSlot(2, new ItemStack(ItemIds.RedClayBall, 1));
        var cobble = Recipes.All.Single(r => r.Output.Id == BlockIds.CoralCobble);
        var fence = Recipes.All.Single(r => r.Output.Id == BlockIds.CoralFence);
        Assert.Equal(2, cobble.Output.Count, "Vintage Story: acht Stücke und Ton geben zwei Blöcke");
        Assert.True(Recipes.CanMake(cobble, have), "auch gemischt, mit totem und rotem Ton");
        Assert.True(Recipes.CanMake(fence, have), "sechs Stücke geben einen Zaun");
        var rock = Recipes.All.Single(r => r.Output.Id == NatureItems.RockOf(0));
        Assert.True(Recipes.CanMake(rock, have), "vier lebende einer Farbe geben Korallenfels");
        have.SetSlot(0, new ItemStack(NatureItems.Piece0, 3));
        Assert.True(!Recipes.CanMake(rock, have), "tote zählen dafür nicht");
        Assert.True(Fences.Is(BlockIds.CoralFence) && Fences.KindOf(BlockIds.CoralFence) == FenceKind.Stone, "der Korallenzaun ist ein Steinzaun");
        Assert.True(ItemCatalog.Family(BlockIds.CoralFence).Contains(BlockIds.CoralFence), "und steht bei den Zäunen");
        var bracelet = Recipes.All.Single(r => r.Output.Id == NatureItems.Bracelet);
        Assert.True(bracelet.Inputs.SequenceEqual([ItemIds.Leather, NatureItems.AnyPiece]) && ItemRegistry.MaxStack(NatureItems.Bracelet) == 1, "Leder und ein Korallenstück geben ein Armband");
        Assert.True(ArmorRules.Fits(DecoJewels.WristSlot, NatureItems.Bracelet) && Enumerable.Range(0, ArmorRules.Slots).Count(i => ArmorRules.Fits(i, NatureItems.Bracelet)) == 1, "es sitzt am Handgelenk");
        foreach (int id in new[] { NatureItems.FirstRecipe + 10, NatureItems.FirstRecipe + 11 })
            Assert.True(Roofs.Is(Recipes.All.Single(r => r.Id == id).Output.Id), "Dachstroh deckt Dächer");
    }

    [Test]
    public static void BranchyLeavesOfEveryTree()
    {
        var rng = new Random(9);
        foreach (var tree in Trees.All)
        {
            ushort branchy = Nature.Branchy(tree.Kind);
            if (!Nature.HasBranchy(tree.Kind)) { Assert.Equal(tree.Leaves, branchy, $"{tree.Name}: keine Zweige"); continue; }
            Assert.True(Trees.IsLeaves(branchy) && Trees.DefOf(branchy)?.Kind == tree.Kind, $"{tree.Name}: sein Laub");
            Assert.Equal(tree.Leaves, Nature.PlainLeaves(branchy), $"{tree.Name}: das gewöhnliche dazu");
            var falls = Enumerable.Range(0, 3000).SelectMany(_ => BlockDrops.Roll(branchy, null, rng)).ToList();
            Assert.Equal(3000, falls.Where(f => f.Id == ItemIds.Stick).Sum(f => f.Count), $"{tree.Name}: ein Stock je Block");
            Assert.True(tree.Kind == TreeKind.Oak || falls.Any(f => f.Id == TreeSeeds.SeedOf(tree.Kind)), $"{tree.Name}: auch Samen");
            var grown = Trees.Shape(tree.Kind, Trees.TrunkHeight(tree.Kind, 12345), (x, y, z) => Hashing.Unit(12345, x, y + 40, z)).ToList();
            Assert.True(grown.Any(p => p.Id == branchy) && grown.Any(p => p.Id == tree.Leaves), $"{tree.Name}: am Holz verzweigt, außen gewöhnlich");
        }
    }

    [Test]
    public static void CactiCanBeTakenWithTheKnife()
    {
        var rng = new Random(2);
        var knife = ItemRegistry.Tool(ItemIds.FlintKnife);
        foreach (ushort id in new[] { BlockIds.PricklyPear, BlockIds.OrganCactus })
            Assert.True(BlockDrops.Roll(id, knife, rng) is [{ Count: 1 } one] && one.Id == id, BlockRegistry.Get(id).Name + " kommt ganz mit");
        Assert.True(BlockDrops.Roll(BlockIds.PricklyPear, null, rng).All(s => s.Id == ItemIds.CactusFig), "von Hand gibt es nur Feigen");
        foreach (ushort id in new[] { BlockIds.BigLeaf, BlockIds.Bromeliad })
            Assert.True(BlockDrops.Roll(id, null, rng) is [{ Count: 1 } one] && one.Id == id, BlockRegistry.Get(id).Name + " gibt sich selbst");
    }

    // ---------------- Teichbinse, Flechten, Heu ----------------

    [Test]
    public static void TuleGivesThatchThenItsRoot()
    {
        using var rig = new Rig();
        var plant = rig.At(2);
        rig.Build((rig.At(2, -1), Soil.Dirt(2)), (plant, BlockIds.Tule));
        rig.Server.ClearInventoryForTest("Anna");
        rig.Stand();
        rig.Client.RequestBreak(plant);
        Assert.Eventually(() => rig.Block(plant) == BlockIds.TuleCut, rig.Pump, "die Stoppeln bleiben stehen");
        Assert.Equal(1, rig.Settled(NatureItems.Thatch), "ein Bund Dachstroh");
        Assert.True(rig.Server.BlockTimerHoursLeftForTest(plant) is > 160 and <= 168, "eine Woche bis zum neuen Horst");
        rig.Client.RequestBreak(plant);
        Assert.Eventually(() => rig.Block(plant) == BlockIds.Air, rig.Pump, "ausgegraben");
        Assert.Equal(1, rig.Settled(BlockIds.TuleRoot), "die Wurzel");
        rig.Hold(BlockIds.TuleRoot, 1);
        rig.Place(plant, 2, BlockIds.TuleCut, "gesetzt treibt sie erst aus");
        Assert.True(rig.Server.BlockTimerHoursLeftForTest(plant) is > 160 and < 168.001, "und wächst dann"); // im selben Takt gefragt, rundet es einen Hauch über 168
    }

    [Test]
    public static void LichenHangsAndFallsWithItsHold()
    {
        using var rig = new Rig();
        var hold = rig.At(2, 3);
        rig.Build((rig.At(3, 3), BlockIds.LogPlaced), (hold, Soil.Dirt(1)), (rig.At(2, -1, 1), BlockIds.Stone)); // Erde: die bricht man von Hand
        rig.Hold(BlockIds.BeardLichen, 3);
        rig.Client.RequestPlace(rig.At(2, 0, 1), 2);
        Assert.Equal(3, rig.Settled(BlockIds.BeardLichen), "auf dem Boden hält sie nicht");
        rig.Place(rig.At(2, 2), 3, BlockIds.BeardLichen, "unter dem Balken");
        rig.Place(rig.At(2, 1), 3, BlockIds.BeardLichen, "unter sich selbst");
        rig.Client.RequestBreak(hold);
        Assert.Eventually(() => rig.Block(rig.At(2, 2)) == BlockIds.Air && rig.Block(rig.At(2, 1)) == BlockIds.Air, rig.Pump, "ohne Balken fallen beide");
        Assert.Eventually(() => rig.Total(BlockIds.BeardLichen) == 3, rig.Pump, "keine geht verloren");
    }

    [Test]
    public static void OldHayLiesOnTheSideItIsPlacedAgainst()
    {
        Assert.Equal(BlockIds.OldHay, Nature.HayPlaced(BlockIds.OldHay, 2), "auf den Boden: aufrecht");
        Assert.Equal((ushort)(BlockIds.OldHay + 2), Nature.HayPlaced(BlockIds.OldHay, 0), "an eine Ost- oder Westseite: längs X");
        Assert.Equal((ushort)(BlockIds.OldHay + 1), Nature.HayPlaced(BlockIds.OldHay, 4), "an eine Nord- oder Südseite: längs Z");
        foreach (int f in Enumerable.Range(0, 3)) Assert.Equal(BlockIds.OldHay, BlockRegistry.Get((ushort)(BlockIds.OldHay + f)).Drop, "abgebaut ist es wieder ein Ballen");
        for (int k = 0; k < Nature.Carcasses.Length; k++)
        for (int f = 0; f < 4; f++)
            Assert.True(Facings.Base(Nature.Carcass(k, f)) == Nature.Carcass(k) && Facings.Of(Nature.Carcass(k, f)) == f, "Kadaver haben vier Richtungen");
    }
}
