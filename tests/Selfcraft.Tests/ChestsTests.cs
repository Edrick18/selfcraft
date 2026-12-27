using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Paket Chests (11): große Truhe, Kiste, Formenständer und Krug, an den Rezepten und am laufenden Server.</summary>
public static class ChestsTests
{
    private static ItemStack S(ushort id, int count = 1, int data = 0) => new(id, count, data);

    private static ItemStack[] Grid(params (int Slot, ItemStack Stack)[] cells)
    {
        var grid = new ItemStack[9];
        foreach (var (slot, stack) in cells) grid[slot] = stack;
        return grid;
    }

    private static ItemStack In(BagServerTests.Game g, BlockPos pos, int slot) => g.Server.ContainerSlotsForTest(pos)[slot];

    private static void Use(BagServerTests.Game g, BlockPos pos, bool sneak = false, PlaceSpot? spot = null, bool many = false, byte face = UseBlockMsg.NoFace) =>
        g.A.UseBlock(pos, sneak, spot, many, face);

    // ---------------- Rezepte ----------------

    [Test]
    public static void RecipesMakeTheContainers()
    {
        ushort board = Recipes.AnyBoard;
        var chest = S(BlockIds.Chest);
        Assert.Equal(S(Stowage.LargeChest), Recipes.Match(Grid((3, chest), (4, chest)))?.Output ?? default, "zwei Truhen nebeneinander");
        Assert.True(Recipes.Match(Grid((1, chest), (4, chest)))?.Output.Id != Stowage.LargeChest, "übereinander nicht");

        var boards = S(board, 2);
        var crate = Grid((0, boards), (1, boards), (2, boards), (3, boards), (5, boards), (6, boards), (7, boards), (8, boards));
        crate[4] = S(ItemIds.HandSaw0);
        Assert.Equal(S(Stowage.Crate), Recipes.Match(crate)?.Output ?? default, "acht Felder Bretter um die Säge");

        Assert.Equal(S(Stowage.CrateOpen), Recipes.Match(Grid((4, S(Stowage.Crate))))?.Output ?? default, "Deckel auf");
        Assert.Equal(S(Stowage.Crate), Recipes.Match(Grid((0, S(Stowage.CrateOpen))))?.Output ?? default, "Deckel zu");
        Assert.Equal(S(Stowage.Crate, 1, Stowage.BlankLabel), Recipes.Match(Grid((0, S(Stowage.Crate)), (1, S(WritingIds.Parchment))))?.Output ?? default, "Schild");

        var stick = S(ItemIds.Stick);
        var rack = Grid((0, stick), (2, stick), (3, stick), (5, stick), (6, S(board)), (7, S(board)), (8, S(board)));
        Assert.Equal(S(Stowage.MoldRack), Recipes.Match(rack)?.Output ?? default, "Formenständer");

        Assert.Equal(8, ItemRegistry.MaxStack(Stowage.Jug), "acht leere Krüge");
        Assert.Equal(1, ItemRegistry.MaxStack(Stowage.JugFull), "gefüllt einzeln");
        Assert.Equal(Stowage.Jug, FireRules.Fired(Stowage.RawJug), "gebrannt in der Grube");
        var clay = Workpieces.Making(Stowage.RawJug).Single();
        Assert.Equal(8, clay.Cost, "acht Klumpen Ton");
        bool Listed(ushort id) => ItemCatalog.Listed.Any(d => d.Id == id);
        Assert.True(Listed(Stowage.LargeChest) && Listed(Stowage.Crate) && Listed(Stowage.MoldRack) && Listed(Stowage.Jug), "im Katalog");
        Assert.True(!Listed(Stowage.LargeChest + 1) && !Listed(Stowage.LargeChestRight) && !Listed(Stowage.CrateOpen), "Richtungen, rechte Hälfte und offene Kiste nicht");
    }

    // ---------------- Große Truhe ----------------

    [Test]
    public static void TheLargeChestStandsOnTwoBlocksAndDropsOnce()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.Set(0, S(Stowage.LargeChest));
        g.A.SelectSlot(0);
        var pos = g.Feet.Offset(3, 0, 0);
        g.A.RequestPlace(pos);
        g.Wait(() => Stowage.IsLargeChest(g.Block(pos)), "steht");
        var other = Stowage.OtherHalf(pos, g.Block(pos));
        g.Wait(() => Stowage.IsPair(g.Block(pos), g.Block(other)), "zweite Hälfte");
        var main = Stowage.MainHalf(pos, g.Block(pos));
        var right = main == pos ? other : pos;
        g.Server.PutInContainerForTest(main, Stowage.LargeChestSlots - 1, S(ItemIds.Stick, 7));
        Assert.Equal(Stowage.LargeChestSlots, g.Server.ContainerSlotsForTest(main).Length, "36 Plätze");

        // beide Hälften öffnen dieselbe Truhe, auch für den zweiten Spieler
        Use(g, right);
        g.Wait(() => g.A.Container?.Kind == ContainerKind.LargeChest && g.A.Container.Pos == main, "Fenster der linken Hälfte");
        Assert.Equal(S(ItemIds.Stick, 7), g.A.Container!.Slots[Stowage.LargeChestSlots - 1], "Inhalt im Fenster");
        g.B = g.Join("Bernd");
        g.Wait(() => g.B.World.HasChunk(pos.Chunk) && g.B.World.GetBlock(pos) == g.Block(pos) && g.B.World.GetBlock(other) == g.Block(other), "Bernd sieht beide Hälften");

        // eine Hälfte abbauen: beide weg, eine große Truhe und der Inhalt
        g.A.RequestBreak(right);
        g.Wait(() => g.Block(pos) == BlockIds.Air && g.Block(other) == BlockIds.Air && g.B.World.GetBlock(pos) == BlockIds.Air, "beide Hälften weg");
        g.Wait(() => g.Everywhere(Stowage.LargeChest) == 1 && g.Everywhere(ItemIds.Stick) == 7, "eine Truhe und sieben Stöcke");
    }

    [Test]
    public static void TheRightHalfOpensALiveWindow()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var main = g.Feet.Offset(3, 0, 0);
        var right = Stowage.OtherHalf(main, Stowage.LargeBlock(0, false));
        g.Server.SetBlocks([(main, Stowage.LargeBlock(0, false)), (right, Stowage.LargeBlock(0, true))]);
        g.Wait(() => g.Block(main) == Stowage.LargeBlock(0, false) && g.Block(right) == Stowage.LargeBlock(0, true), "steht");
        g.Set(0, S(ItemIds.Stick, 5));
        Use(g, right);
        g.Wait(() => g.A.Container?.Kind == ContainerKind.LargeChest, "Fenster offen");
        g.Click(0);
        g.Wait(() => g.A.Cursor.Id == ItemIds.Stick, "Stöcke am Mauszeiger");
        g.A.ClickSlot(SlotArea.Container, 0, 0);
        g.Wait(() => g.A.Container!.Slots[0] == S(ItemIds.Stick, 5), "das Fenster zeigt den eigenen Klick");
    }

    [Test]
    public static void TheLargeChestNeedsRoom()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var pos = g.Feet.Offset(3, 0, 0);
        g.Server.SetBlocks([.. Enumerable.Range(0, 4).Select(f => (pos.Offset(Facings.Dir(f).X, 0, Facings.Dir(f).Z), BlockIds.Planks))]);
        g.Wait(() => g.Block(pos.Offset(1, 0, 0)) == BlockIds.Planks && g.Block(pos.Offset(0, 0, 1)) == BlockIds.Planks, "eingemauert");
        g.Set(0, S(Stowage.LargeChest));
        g.A.SelectSlot(0);
        g.A.RequestPlace(pos);
        g.Idle();
        Assert.Equal(BlockIds.Air, g.Block(pos), "steht nicht");
        Assert.Equal(S(Stowage.LargeChest), g.A.Inventory[0], "bleibt in der Hand");
    }

    // ---------------- Kiste ----------------

    [Test]
    public static void ACrateTakesOneKindAndKeepsItsLabel()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.Set(0, S(Stowage.Crate, 1, Stowage.BlankLabel));
        g.A.SelectSlot(0);
        var pos = g.Feet.Offset(2, 0, 0);
        g.A.RequestPlace(pos);
        g.Wait(() => Stowage.IsCrate(g.Block(pos)), "steht");
        var front = Stowage.FrontFace(g.Block(pos));

        g.Set(0, S(ItemIds.Stick, 10));
        Use(g, pos, sneak: true);
        g.Wait(() => In(g, pos, 0) == S(ItemIds.Stick) && g.A.Inventory[0].Count == 9, "ein Stock hinein");
        Use(g, pos, sneak: true, many: true);
        g.Wait(() => In(g, pos, 0) == S(ItemIds.Stick, 10) && g.A.Inventory[0].IsEmpty, "der ganze Stapel");

        g.Set(0, S(ItemIds.StoneChunk, 4));
        Use(g, pos, sneak: true, many: true);
        g.Idle();
        Assert.Equal(S(ItemIds.StoneChunk, 4), g.A.Inventory[0], "andere Sorte bleibt draußen");
        Assert.Equal(1, g.Server.ContainerSlotsForTest(pos).Count(s => !s.IsEmpty), "nur die Stöcke");

        // Kohle von vorn zeichnet die Sorte, von der Seite nicht
        g.Set(0, S(ItemIds.Charcoal, 2));
        Use(g, pos, sneak: true, face: 2);
        g.Wait(() => In(g, pos, 0).Count == 10, "von oben ist es ein Stück Kohle mehr in der Kiste: nein");
        g.Idle();
        Assert.Equal(2, g.A.Inventory[0].Count, "keine Kohle verbraucht");
        Use(g, pos, sneak: true, face: front);
        g.Wait(() => g.A.Inventory[0].Count == 1, "gezeichnet");
        g.Wait(() => g.A.Displays.TryGetValue(pos, out var shown) && shown.Length == 2 && shown[1].Id == ItemIds.Stick && shown[0].Count == Stowage.CrateClosed, "Schild zu sehen");

        g.Set(0, ItemStack.Empty);
        Use(g, pos, sneak: true);
        g.Wait(() => g.A.Inventory[0] == S(ItemIds.Stick) && In(g, pos, 0).Count == 9, "eines heraus");

        g.A.RequestBreak(pos);
        g.Wait(() => g.Block(pos) == BlockIds.Air, "abgebaut");
        ItemStack crate = default;
        g.Wait(() =>
        {
            g.Server.HoldForTest(() => crate = g.Server.StacksForTest().FirstOrDefault(s => s.Id == Stowage.Crate));
            return !crate.IsEmpty;
        }, "Kiste liegt da oder ist eingesammelt");
        Assert.Equal(Stowage.Drawn(ItemIds.Stick), crate.Data, "das Schild bleibt");
        Assert.Equal(10, g.Everywhere(ItemIds.Stick), "alle Stöcke sind noch da");
    }

    [Test]
    public static void TheCrateWindowKeepsOneKind()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var pos = g.Feet.Offset(2, 0, 0);
        g.Server.SetBlocks([(pos, Stowage.Crate)]);
        g.Wait(() => g.Block(pos) == Stowage.Crate, "steht");
        g.Server.PutInContainerForTest(pos, 0, S(ItemIds.Stick, 3));
        g.Set(0, S(ItemIds.StoneChunk, 5));
        g.Set(1, S(ItemIds.Stick, 5));
        Use(g, pos);
        g.Wait(() => g.A.Container?.Kind == ContainerKind.Crate, "Fenster offen");
        Assert.Equal(Stowage.CrateSlots, g.A.Container!.Slots.Length, "20 Plätze");
        g.Click(0);
        g.Wait(() => g.A.Cursor.Id == ItemIds.StoneChunk, "Steine am Mauszeiger");
        g.A.ClickSlot(SlotArea.Container, 1, 0);
        g.Idle();
        Assert.True(In(g, pos, 1).IsEmpty && g.A.Cursor.Count == 5, "Steine kommen nicht zu den Stöcken");
        g.Click(0);
        g.Click(1);
        g.A.ClickSlot(SlotArea.Container, 1, 0);
        g.Wait(() => In(g, pos, 1) == S(ItemIds.Stick, 5), "Stöcke schon");
    }

    // ---------------- Formenständer ----------------

    [Test]
    public static void TheMoldRackHangsOnAWallAndHoldsMolds()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var wall = g.Feet.Offset(3, 0, -1);
        var pos = wall.Offset(0, 0, 1);
        g.Server.SetBlocks([(wall, BlockIds.Planks)]);
        g.Wait(() => g.Block(wall) == BlockIds.Planks, "Wand steht");
        g.Set(0, S(Stowage.MoldRack));
        g.A.SelectSlot(0);
        g.A.RequestPlace(pos, face: 4);
        g.Wait(() => g.Block(pos) == Stowage.MoldRack, "hängt an der Wand");

        ushort mold = ItemIds.Mold0;
        g.Set(0, S(mold));
        Use(g, pos, spot: new PlaceSpot(1, 5, 8));
        g.Wait(() => In(g, pos, 0).Id == mold && g.A.Inventory[0].IsEmpty, "links hinein");
        g.Wait(() => g.A.Displays.TryGetValue(pos, out var shown) && shown[0].Id == mold, "zu sehen");
        Use(g, pos, spot: new PlaceSpot(14, 5, 8));
        g.Wait(() => g.A.Inventory[0].Id == mold && In(g, pos, 0).IsEmpty, "wieder heraus");

        g.Set(0, S(ItemIds.Stick));
        Use(g, pos);
        g.Idle();
        Assert.True(In(g, pos, 0).IsEmpty && g.Server.ContainerSlotsForTest(pos).All(s => s.IsEmpty), "Stöcke passen nicht");

        g.Set(0, S(mold));
        Use(g, pos, spot: new PlaceSpot(8, 5, 8));
        g.Wait(() => In(g, pos, 2).Id == mold, "in die Mitte");
        g.A.RequestBreak(wall);
        g.Wait(() => g.Block(pos) == BlockIds.Air, "ohne Wand fällt er");
        g.Wait(() => g.Everywhere(Stowage.MoldRack) == 1 && g.Everywhere(mold) == 1, "Ständer und Form");
    }

    // ---------------- Krug ----------------

    [Test]
    public static void TheJugCarriesThreeLitres()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var barrel = g.Feet.Offset(2, 0, 0);
        g.Server.SetBlocks([(barrel, BlockIds.Barrel)]);
        g.Wait(() => g.Block(barrel) == BlockIds.Barrel, "Fass steht");
        g.Server.PutInContainerForTest(barrel, Barrels.LiquidSlot, S(ItemIds.WaterLiquid, 10));
        g.Set(0, S(Stowage.Jug));
        g.A.SelectSlot(0);
        Use(g, barrel);
        g.Wait(() => g.A.Inventory[0].Id == Stowage.JugFull, "gefüllt");
        var full = g.A.Inventory[0];
        Assert.Equal(3, Stowage.Liters(full), "drei Liter");
        Assert.Equal(ItemIds.WaterLiquid, Stowage.Liquid(full), "Wasser");
        Assert.Equal(7, In(g, barrel, Barrels.LiquidSlot).Count, "sieben bleiben im Fass");
        Assert.True(ItemRegistry.Describe(full, null).Contains("3 l"), ItemRegistry.Describe(full, null));
        Use(g, barrel);
        g.Wait(() => g.A.Inventory[0] == S(Stowage.Jug), "ausgegossen");
        Assert.Equal(10, In(g, barrel, Barrels.LiquidSlot).Count, "wieder zehn");

        Use(g, barrel, many: true);
        g.Wait(() => g.A.Inventory[0].Id == Stowage.JugFull, "mit Strg");
        Assert.Equal(1, Stowage.Liters(g.A.Inventory[0]), "ein Liter");
    }

    [Test]
    public static void TheJugFillsAtWaterAndStandsOnTheGround()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var pool = g.Feet.Offset(2, -1, 0);
        g.Server.SetBlocks([(pool, BlockIds.Water)]);
        g.Wait(() => g.Block(pool) == BlockIds.Water, "Wasser steht");
        g.Set(0, S(Stowage.Jug));
        g.A.SelectSlot(0);
        Use(g, pool);
        g.Wait(() => g.A.Inventory[0].Id == Stowage.JugFull, "geschöpft");
        Assert.Equal((ushort)BlockIds.Water, g.Block(pool), "drei Liter nehmen die Quelle nicht weg");
        var full = g.A.Inventory[0];
        var spot = g.Feet.Offset(0, -1, 2);
        Use(g, spot, sneak: true, spot: new PlaceSpot(4, 15, 4), face: 2);
        var above = spot.Offset(0, 1, 0);
        g.Wait(() => GroundPiles.IsPlace(g.Block(above)) && g.A.Inventory[0].IsEmpty, "abgestellt");
        Assert.True(g.Server.ContainerSlotsForTest(above).Contains(full), "mit Inhalt");
    }

    // ---------------- Speichern ----------------

    [Test]
    public static void ContainersSurviveARestart()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos chest, crate, rack;
            using (var g = new BagServerTests.Game(dir))
            {
                g.Fresh();
                chest = g.Feet.Offset(3, 0, 0);
                crate = g.Feet.Offset(-3, 0, 0);
                rack = g.Feet.Offset(0, 0, -3);
                g.Server.SetBlocks([(chest, Stowage.LargeBlock(0, false)), (chest.Offset(1, 0, 0), Stowage.LargeBlock(0, true)), (crate, Stowage.CrateOpen),
                    (rack.Offset(0, 0, -1), BlockIds.Planks), (rack, Stowage.MoldRack)]);
                g.Wait(() => g.Block(rack) == Stowage.MoldRack && g.Block(crate) == Stowage.CrateOpen, "steht");
                g.Server.PutInContainerForTest(chest, 30, S(ItemIds.Stick, 9));
                g.Server.PutInContainerForTest(crate, 4, S(ItemIds.Flint, 6));
                g.Server.PutInContainerForTest(rack, 3, S(ItemIds.Mold0));
                g.Wait(() => g.A.Displays.TryGetValue(crate, out var shown) && shown[0].Id == ItemIds.Flint && shown[0].Count == 1, "offene Kiste zeigt die Sorte");
            }
            using (var g = new BagServerTests.Game(dir))
            {
                Assert.Equal(S(ItemIds.Stick, 9), In(g, chest, 30), "große Truhe");
                Assert.Equal(S(ItemIds.Flint, 6), In(g, crate, 4), "Kiste");
                Assert.Equal(S(ItemIds.Mold0), In(g, rack, 3), "Formenständer");
                // wer danach beitritt, sieht Blöcke und Inhalte
                g.B = g.Join("Bernd");
                g.Wait(() => g.B.World.HasChunk(rack.Chunk) && g.B.World.GetBlock(rack) == Stowage.MoldRack && g.B.World.GetBlock(chest.Offset(1, 0, 0)) == Stowage.LargeBlock(0, true), "Bernd sieht die Behälter");
                g.Wait(() => g.B.Displays.TryGetValue(crate, out var there) && there[0].Id == ItemIds.Flint && g.B.Displays.TryGetValue(rack, out var molds) && molds[3].Id == ItemIds.Mold0, "und was darin liegt");
            }
        }
        finally
        {
            MechanicsTests.Cleanup(dir);
        }
    }
}
