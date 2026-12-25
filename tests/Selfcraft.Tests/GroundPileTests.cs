using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Dinge auf den Boden legen: vier kleine je Block, Haufen aus Barren und Kohle. Nichts verschwindet, nichts verdoppelt sich.</summary>
public static class GroundPileTests
{
    private static ItemStack S(ushort id, int count = 1, int data = 0) => new(id, count, data);

    private static readonly ushort Copper = Metals.Ingot(Metal.Copper), Bronze = Metals.Ingot(Metal.Bronze);

    /// <summary>Das Feld wählen und warten, bis der Server es weiß.</summary>
    private static void Hold(BagServerTests.Game g, int slot, ItemStack stack)
    {
        g.Set(slot, stack);
        g.A.SelectSlot(slot);
        g.Idle(120);
    }

    private static ItemStack[] On(BagServerTests.Game g, BlockPos pos) => g.Server.ContainerSlotsForTest(pos);

    // ---------------- Regeln ----------------

    [Test]
    public static void OnlyThingsWithoutAnotherUseLieDown()
    {
        Assert.Equal((4, 1), GroundPiles.Layout(ItemIds.Bread), "Brot");
        Assert.Equal((4, 1), GroundPiles.Layout(ItemIds.FlintAxe), "Axt");
        Assert.Equal((1, 64), GroundPiles.Layout(Copper), "Barren");
        Assert.Equal((1, 32), GroundPiles.Layout(ItemIds.Coke), "Koks");
        Assert.Equal((4, 1), GroundPiles.Layout(ItemIds.Bowl), "Schüssel wie bisher");
        Assert.Equal((1, 12), GroundPiles.Layout(ItemIds.Brick), "Ziegel wie bisher");
        ushort[] not = [0, BlockIds.Stone, BlockIds.Planks, ItemIds.Basket, ItemIds.SyntheticPack, ItemIds.Bucket, ItemIds.BucketWater, ItemIds.DryGrass, ItemIds.Firewood, ItemIds.Cart, ItemIds.MineCart];
        foreach (ushort id in not) Assert.Equal((0, 0), GroundPiles.Layout(id), $"{id} nicht");
        foreach (var def in ItemRegistry.All.Where(d => GroundPiles.PileSize(d.Id) > 0)) Assert.True(ItemRegistry.MaxStack(def.Id) >= GroundPiles.PileSize(def.Id), $"{def.Name}: ein voller Haufen fällt als ein Stapel");
        for (int n = 1; n <= 64; n++)
        {
            Assert.Equal((ushort)(GroundPiles.From + (n - 1) / 8), GroundPiles.BlockFor([S(Copper, n)]), $"{n} Barren");
            if (n <= 32) Assert.Equal((ushort)(GroundPiles.From + (n - 1) / 4), GroundPiles.BlockFor([S(ItemIds.Charcoal, n)]), $"{n} Kohle");
        }
        Assert.Equal(BlockIds.GroundStorage, GroundPiles.BlockFor([S(ItemIds.Bread)]), "flache Ablage");
    }

    [Test]
    public static void EverythingThatLiesDownIsVisibleInsideItsBlock()
    {
        for (int i = 0; i < GroundPiles.Stages; i++) Assert.Equal(0, Models.Block((ushort)(GroundPiles.From + i))!.Count, "der Haufen selbst hat keinen Kasten, zu sehen ist nur, was darauf liegt");
        foreach (var def in ItemRegistry.All.Where(d => GroundPiles.IsGoods(d.Id)))
        {
            if (!GroundPiles.LiesDown(def.Id)) // volle Becher: stehend, mit ihrem Spiegel
            {
                Assert.True(Models.Shown(BlockIds.GroundStorage, [S(def.Id)]).Count >= 5, $"{def.Name} steht als Gefäß da");
                continue;
            }
            int most = GroundPiles.Layout(def.Id).PerSpot;
            ItemStack[] items = most > 1 ? [S(def.Id, most)] : [S(def.Id), S(def.Id), S(def.Id), S(def.Id)];
            var m = new MeshData();
            Models.EmitGoods(m, items, 1, 0);
            Assert.True(!m.IsEmpty, $"{def.Name} ist zu sehen");
            for (int i = 0; i < m.Positions.Count; i++)
            {
                float low = i % 3 == 1 ? -0.01f : -0.08f, high = i % 3 == 1 ? 1.06f : 1.08f; // gedreht darf eine Ecke etwas über den Rand
                Assert.True(m.Positions[i] >= low && m.Positions[i] <= high, $"{def.Name} ragt aus dem Block: {m.Positions[i]:0.00}");
            }
        }
    }

    // ---------------- Am Server ----------------

    [Test]
    public static void FourSmallThingsShareABlock()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var floor = g.Feet.Offset(2, -1, 0);
        var at = floor.Offset(0, 1, 0);
        ItemStack[] things = [S(ItemIds.Bread, 1, 900_777), S(ItemIds.FlintAxe, 1, 5), S(ItemIds.Bowl), S(ItemIds.Stick)];
        for (int i = 0; i < things.Length; i++)
        {
            Hold(g, i, things[i]);
            g.A.UseBlock(i == 0 ? floor : at, sneak: true);
            g.Wait(() => g.A.Inventory[i].IsEmpty, "hingelegt");
        }
        Assert.Equal(BlockIds.GroundStorage, g.Block(at), "Ablage");
        Assert.True(On(g, at).SequenceEqual(things), "jedes in seinem Viertel, mit Abnutzung und Verfall");
        Hold(g, 4, S(ItemIds.Bread, 3));
        g.A.UseBlock(at, sneak: true);
        g.Idle();
        Assert.Equal(3, g.A.Inventory[4].Count, "kein fünftes");
        // aufnehmen: das letzte zuerst
        g.Set(4, ItemStack.Empty);
        for (int i = 3; i >= 0; i--)
        {
            int before = g.A.Inventory.Snapshot().Count(s => !s.IsEmpty);
            g.A.SelectSlot(9);
            g.Idle(100);
            g.A.UseBlock(at);
            g.Wait(() => g.A.Inventory.Snapshot().Count(s => !s.IsEmpty) == before + 1, "aufgenommen");
            Assert.True(g.A.Inventory.Snapshot().Contains(things[i]), $"{ItemRegistry.Get(things[i].Id).Name} unverändert");
        }
        g.Wait(() => g.Block(at) == BlockIds.Air, "leer ist wieder Luft");
    }

    /// <summary>Volle Becher werden anders gezeichnet als liegende Dinge, aber genauso hingestellt und aufgenommen.</summary>
    [Test]
    public static void FullCupsStandOnTheGroundAndComeBack()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var floor = g.Feet.Offset(2, -1, 0);
        var at = floor.Offset(0, 1, 0);
        ItemStack[] cups = [S(ItemIds.HerbTea, 1, 900_111), S(ItemIds.Tincture), S(ItemIds.HealingDraught), S(Drinks.All[0].Cup, 1, 900_222)];
        for (int i = 0; i < cups.Length; i++)
        {
            Hold(g, i, cups[i]);
            g.A.UseBlock(i == 0 ? floor : at, sneak: true);
            g.Wait(() => g.A.Inventory[i].IsEmpty, $"{ItemRegistry.Get(cups[i].Id).Name} abgestellt");
        }
        Assert.True(On(g, at).SequenceEqual(cups), "vier Becher, jeder in seinem Viertel, unverändert");
        g.A.SelectSlot(9);
        g.Idle(100);
        for (int left = cups.Length; left > 0; left--)
        {
            g.A.UseBlock(at);
            g.Wait(() => left == 1 ? g.Block(at) == BlockIds.Air : On(g, at).Count(s => !s.IsEmpty) == left - 1, "einer aufgenommen");
        }
        g.Idle();
        foreach (var cup in cups) Assert.Equal(1, g.Everywhere(cup.Id), $"{ItemRegistry.Get(cup.Id).Name}: genau einer ist da");
        Assert.True(cups.All(cup => g.A.Inventory.Snapshot().Contains(cup)), "alle wieder im Gepäck, mit demselben Inhalt");
    }

    [Test]
    public static void BarsGrowIntoAPileAndOntoTheNextBlock()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var floor = g.Feet.Offset(2, -1, 0);
        var at = floor.Offset(0, 1, 0);
        Hold(g, 0, S(Copper, 64));
        g.A.UseBlock(floor, sneak: true);
        g.Wait(() => g.Block(at) == GroundPiles.From, "eine Lage");
        for (int i = 0; i < 63; i++) g.A.UseBlock(at, sneak: true);
        g.Wait(() => g.A.Inventory[0].IsEmpty && g.Block(at) == GroundPiles.From + 7, "voller Haufen");
        Assert.True(BlockRegistry.IsSolid(g.Block(at)), "man steht darauf");
        Hold(g, 0, S(Copper, 10));
        for (int i = 0; i < 10; i++) g.A.UseBlock(at, sneak: true);
        g.Wait(() => g.A.Inventory[0].IsEmpty && g.Block(at.Offset(0, 1, 0)) == GroundPiles.From + 1, "oben drauf weiter");
        // anderes Metall kommt nicht dazu
        Hold(g, 1, S(Bronze, 2));
        g.A.UseBlock(at.Offset(0, 1, 0), sneak: true);
        g.Idle();
        Assert.Equal(2, g.A.Inventory[1].Count, "Bronze bleibt in der Hand");
        // eins, und mit Umschalt der Rest auf einmal
        g.Set(1, ItemStack.Empty);
        g.A.UseBlock(at.Offset(0, 1, 0));
        g.Wait(() => g.A.Inventory.CountOf(Copper) == 1 && On(g, at.Offset(0, 1, 0))[0].Count == 9, "eins genommen");
        g.A.SelectSlot(9);
        g.Idle(120);
        g.A.UseBlock(at.Offset(0, 1, 0), sneak: true);
        g.Wait(() => g.A.Inventory.CountOf(Copper) == 10 && g.Block(at.Offset(0, 1, 0)) == BlockIds.Air, "der Rest auf einmal");
        Assert.Equal(74, g.Everywhere(Copper, at), "kein Barren weg");
        // aus dem unteren genommen, solange einer darauf liegt: der obere fällt herunter, statt zu schweben
        int slot = Enumerable.Range(0, 10).First(i => g.A.Inventory[i].Id == Copper);
        g.A.SelectSlot(slot);
        g.Idle(120);
        g.A.UseBlock(at, sneak: true);
        g.Wait(() => g.Block(at.Offset(0, 1, 0)) == GroundPiles.From, "wieder einer oben");
        g.A.UseBlock(at);
        g.Wait(() => g.Block(at.Offset(0, 1, 0)) == BlockIds.Air && g.Block(at) == GroundPiles.From + 7 && On(g, at)[0].Count == 63, "unten eins weniger, oben nichts mehr");
        g.Idle();
        Assert.Equal(74, g.Everywhere(Copper, at), "alle noch da");
        // abgebaut fällt alles heraus
        g.Server.SetBlocks([(floor, BlockIds.Air)]);
        g.Wait(() => g.Block(at) == BlockIds.Air || g.Everywhere(Copper, at) == 74, "ohne Boden");
        g.Idle();
        Assert.Equal(74, g.Everywhere(Copper, at), "auch ohne Boden alles da");
    }

    [Test]
    public static void GrassDoesNotTurnTheLyingThingsIntoAKiln()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var floor = g.Feet.Offset(2, -1, 0);
        var at = floor.Offset(0, 1, 0);
        Hold(g, 0, S(ItemIds.RawBowl));
        g.A.UseBlock(floor, sneak: true);
        g.Wait(() => g.Block(at) == BlockIds.GroundStorage, "Schüssel steht");
        Hold(g, 1, S(ItemIds.Bread));
        g.A.UseBlock(at, sneak: true);
        g.Wait(() => g.A.Inventory[1].IsEmpty, "Brot daneben");
        Hold(g, 2, S(ItemIds.DryGrass, 10));
        g.A.UseBlock(at, sneak: true);
        g.Idle();
        Assert.True(g.Block(at) == BlockIds.GroundStorage && g.A.Inventory[2].Count == 10, "keine Brenngrube mit Brot darin");
        g.A.SelectSlot(9);
        g.Idle(120);
        g.A.UseBlock(at);
        g.Wait(() => g.A.Inventory.CountOf(ItemIds.Bread) == 1, "Brot aufgenommen");
        g.A.SelectSlot(2);
        g.Idle(120);
        g.A.UseBlock(at, sneak: true);
        g.Wait(() => g.Block(at) == BlockIds.KilnGrass, "jetzt schon");
    }

    [Test]
    public static void PilesSurviveSavingAndTwoGreedyHands()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos at;
            using (var g = new BagServerTests.Game(dir))
            {
                g.Fresh();
                at = g.Feet.Offset(2, 0, 0);
                Hold(g, 0, S(ItemIds.Charcoal, 9));
                g.A.UseBlock(at.Offset(0, -1, 0), sneak: true);
                g.Wait(() => GroundPiles.Is(g.Block(at)), "Haufen");
                for (int i = 0; i < 8; i++) g.A.UseBlock(at, sneak: true);
                g.Wait(() => g.A.Inventory[0].IsEmpty, "neun Kohle");
            }
            using (var g = new BagServerTests.Game(dir))
            {
                g.Wait(() => g.Block(at) == GroundPiles.From + 2, "Haufen nach dem Laden so hoch wie vorher");
                Assert.Equal(S(ItemIds.Charcoal, 9), On(g, at)[0], "Inhalt");
                g.Wait(() => g.A.Displays.ContainsKey(at), "zu sehen");
                g.B = g.Join("Ben");
                g.Wait(() => g.Server.PositionForTest("Ben") is not null, "Ben ist da");
                g.Fresh();
                g.A.SelectSlot(0);
                g.B.SelectSlot(9);
                g.Idle(150);
                for (int i = 0; i < 12; i++)
                {
                    g.A.UseBlock(at);
                    g.B.UseBlock(at);
                }
                g.Wait(() => g.Block(at) == BlockIds.Air, "alles genommen");
                g.Idle();
                Assert.Equal(9, g.Server.CountForTest(ItemIds.Charcoal), "neun, nicht mehr");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }
}
