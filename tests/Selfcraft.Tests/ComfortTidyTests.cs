using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Ordnung in Kisten und Taschen am laufenden Server: „Alles nehmen“, „Gleiches einlagern“, Sortieren, Sammeln per Doppelklick und alles Gleiche auf die
/// andere Seite. Nach jeder Handlung ist alles noch genau einmal da, auch bei vollem Gepäck, Heißem, geschlossenem Behälter und zwei Spielern.
/// </summary>
public static class ComfortTidyTests
{
    private static ItemStack S(ushort id, int count = 1, int data = 0) => new(id, count, data);

    private const int B0 = Inventory.FirstBag, First = Inventory.FirstContent;

    private static BlockPos Chest(BagServerTests.Game g, params ItemStack[] inside) => ComfortServerTests.Put(g, 2, 0, BlockIds.Chest, inside);

    private static void Open(BagServerTests.Game g, BlockPos chest)
    {
        g.A.UseBlock(chest);
        g.Wait(() => g.A.Container?.Kind == ContainerKind.Chest, "Truhe offen");
    }

    private static string All(BagServerTests.Game g, params BlockPos[] at) => ComfortServerTests.Everything(g, at);

    /// <summary>Stückzahl einer Sorte überall: Spieler, Boden, Taschen und diese Behälter.</summary>
    private static int Total(BagServerTests.Game g, ushort id, params BlockPos[] at)
    {
        int n = 0;
        g.Server.HoldForTest(() => n = g.Server.CountForTest(id) + at.Sum(p => g.Server.ContainerSlotsForTest(p).Where(s => !s.IsEmpty && s.Id == id).Sum(s => s.Count)));
        return n;
    }

    private static int InChest(BagServerTests.Game g, BlockPos chest, ushort id) => g.Server.ContainerSlotsForTest(chest).Where(s => !s.IsEmpty && s.Id == id).Sum(s => s.Count);

    // ---------------- Alles nehmen ----------------

    [Test]
    public static void TakeAllFillsStacksThenBagsThenTheHotbarAndLeavesTheRest()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.Wear(0, ItemIds.Basket);
        int room = g.A.Inventory.Size - First, stick = ItemRegistry.MaxStack(ItemIds.Stick);
        for (int i = 0; i < room - 1; i++) g.Set(First + i, S(BlockIds.Stone, 64));
        for (int i = 0; i < Inventory.HotbarSize; i++) g.Set(i, i == 3 ? S(ItemIds.Stick, stick - 4) : S(BlockIds.Planks, 64));
        var chest = Chest(g, S(ItemIds.Stick, 10), S(ItemIds.Flint, 4), S(BlockIds.Planks, 1));
        Open(g, chest);
        string before = All(g, chest);
        g.A.ContainerAction(SlotArea.Container, ContainerAction.TakeAll);
        g.Wait(() => g.A.Inventory[3].Count == stick && g.A.Inventory[First + room - 1] == S(ItemIds.Stick, 6), "Stapel voll, Rest in den freien Taschenplatz");
        g.Idle(200);
        var left = g.Server.ContainerSlotsForTest(chest);
        Assert.True(left[0].IsEmpty && left[1] == S(ItemIds.Flint, 4) && left[2] == S(BlockIds.Planks, 1), "was nicht passt, bleibt liegen");
        Assert.Equal(before, All(g, chest), "alles nehmen bei vollem Gepäck");
        Assert.True(g.A.Inventory[B0].Id == ItemIds.Basket && g.A.Entities.Values.All(e => e.Kind != Core.Entities.EntityKind.Item), "Tasche unberührt, nichts am Boden");
    }

    [Test]
    public static void HotThingsTakenWithoutTongsFallAndWithTongsStay()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var chest = Chest(g, S(ItemIds.CopperIngot, 2, 900), S(ItemIds.Flint, 3));
        g.Server.SetOffHandForTest("Anna", S(ItemIds.WoodTongs));
        g.Wait(() => g.A.OffHand.Id == ItemIds.WoodTongs, "Zange in der Nebenhand");
        Open(g, chest);
        g.A.ContainerAction(SlotArea.Container, ContainerAction.TakeAll);
        g.Wait(() => g.A.Inventory.Snapshot().Any(s => s.Id == ItemIds.CopperIngot), "mit Zange im Gepäck");
        Assert.Equal(2, Total(g, ItemIds.CopperIngot, chest), "zwei Barren, keiner mehr");
        Assert.Equal(3, Total(g, ItemIds.Flint, chest), "Feuerstein");
        g.Fresh();
        g.Server.SetOffHandForTest("Anna", ItemStack.Empty);
        g.Server.PutInContainerForTest(chest, 0, S(ItemIds.CopperIngot, 2, 900));
        g.Wait(() => g.A.Container?.Slots[0].Id == ItemIds.CopperIngot, "neu gefüllt");
        g.A.ContainerAction(SlotArea.Container, ContainerAction.TakeAll);
        g.Wait(() => g.A.Entities.Values.Any(e => e.Kind == Core.Entities.EntityKind.Item && e.ItemId == ItemIds.CopperIngot), "ohne Zange fällt es");
        g.Idle(200);
        Assert.Equal(2, Total(g, ItemIds.CopperIngot, chest), "am Boden, nicht verdoppelt");
    }

    // ---------------- Gleiches einlagern ----------------

    [Test]
    public static void StoreSameTakesOnlyKindsAlreadyThereAndLeavesTheHotbar()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.Wear(0, ItemIds.Basket, S(ItemIds.Stick, 5), S(ItemIds.Flint, 3), S(ItemIds.Charcoal, 2));
        g.Wear(1, ItemIds.HidePouch);
        g.Set(2, S(ItemIds.Stick, 7));
        var chest = Chest(g, S(ItemIds.Stick, 1), S(ItemIds.Charcoal, 1), S(ItemIds.HidePouch));
        Open(g, chest);
        string before = All(g, chest);
        g.A.ContainerAction(SlotArea.Container, ContainerAction.StoreSame);
        g.Wait(() => g.A.Inventory[First].IsEmpty && g.A.Inventory[First + 2].IsEmpty, "eingelagert");
        g.Idle(200);
        Assert.True(InChest(g, chest, ItemIds.Stick) == 6 && InChest(g, chest, ItemIds.Charcoal) == 3 && InChest(g, chest, ItemIds.Flint) == 0, "nur, was schon darin lag");
        Assert.True(g.A.Inventory[First + 1] == S(ItemIds.Flint, 3) && g.A.Inventory[2] == S(ItemIds.Stick, 7), "Feuerstein und Leiste bleiben");
        Assert.True(g.A.Inventory[B0 + 1].Id == ItemIds.HidePouch, "der leere Beutel im Taschenplatz bleibt, obwohl einer in der Truhe liegt");
        Assert.Equal(before, All(g, chest), "einlagern");

        // ohne Taschen gilt es für die Leiste
        g.Fresh();
        g.Set(2, S(ItemIds.Stick, 7));
        before = All(g, chest);
        g.A.ContainerAction(SlotArea.Container, ContainerAction.StoreSame);
        g.Wait(() => g.A.Inventory[2].IsEmpty, "aus der Leiste");
        Assert.Equal(before, All(g, chest), "ohne Taschen");
    }

    [Test]
    public static void ClosedForeignAndMachineContainersTakeAndGiveNothing()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.Wear(0, ItemIds.Basket, S(ItemIds.Charcoal, 5));
        var chest = Chest(g, S(ItemIds.Charcoal, 1), S(ItemIds.Flint, 2), S(ItemIds.Stick, 3), S(ItemIds.Flint, 4));
        var fire = ComfortServerTests.Put(g, 2, 1, BlockIds.Campfire);
        g.Server.PutInContainerForTest(fire, ContainerRules.FuelSlot, S(ItemIds.Charcoal, 4));
        void Everything() { foreach (var action in new[] { ContainerAction.TakeAll, ContainerAction.StoreSame }) g.A.ContainerAction(SlotArea.Container, action); g.A.Sort(SlotArea.Container); }

        string before = All(g, chest, fire);
        var slots = g.Server.ContainerSlotsForTest(chest);
        Everything(); // nie geöffnet
        g.A.Sort(SideWindows.Area(0));
        g.Idle(250);
        Open(g, chest);
        g.A.CloseInventory();
        g.Wait(() => g.A.Container is null, "zu");
        Everything(); // wieder geschlossen
        g.Idle(250);
        Assert.True(slots.SequenceEqual(g.Server.ContainerSlotsForTest(chest)), "die Truhe blieb, wie sie war");
        g.A.UseBlock(fire);
        g.Wait(() => g.A.Container?.Kind == ContainerKind.Campfire, "Feuerstelle offen");
        Everything(); // kein Lager
        g.Idle(250);
        Assert.Equal(before, All(g, chest, fire), "nichts bewegt");
        Assert.True(g.Server.ContainerSlotsForTest(fire)[ContainerRules.FuelSlot] == S(ItemIds.Charcoal, 4) && g.A.Inventory[First] == S(ItemIds.Charcoal, 5), "nichts bewegt");
    }

    // ---------------- Sortieren ----------------

    [Test]
    public static void SortingMergesAndOrdersWithoutLosingAnything()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var food = ItemRegistry.All.First(d => Farming.IsPerishable(d.Id) && ItemRegistry.MaxStack(d.Id) >= 16 && !Melting.Is(d.Id)).Id;
        int stick = ItemRegistry.MaxStack(ItemIds.Stick);
        var chest = Chest(g, ItemStack.Empty, S(ItemIds.Flint, 5), S(ItemIds.Stick, 30), S(ItemIds.Flint, 10), S(ItemIds.Stick, stick - 4),
            S(food, 3, 40_000_000), S(food, 5, 40_000_800));
        Open(g, chest);
        g.A.Sort(SlotArea.Container);
        g.Wait(() => g.A.Container!.Slots.Count(s => !s.IsEmpty) == 4 && !g.A.Container.Slots[0].IsEmpty && g.A.Container.Slots[4].IsEmpty, "zusammengelegt und nach vorn");
        var after = g.Server.ContainerSlotsForTest(chest);
        Assert.Equal(15, InChest(g, chest, ItemIds.Flint), "Feuerstein");
        Assert.Equal(stick + 26, InChest(g, chest, ItemIds.Stick), "Stöcke");
        Assert.True(after.Any(s => s == S(food, 8, 40_000_500)), "Essen gemittelt wie beim Zusammenlegen");
        Assert.True(after.Count(s => s.Id == ItemIds.Stick && s.Count == stick) == 1, "ein voller Stapel");
        g.A.Sort(SlotArea.Container); // noch einmal: ändert nichts
        g.Idle(200);
        Assert.True(after.SequenceEqual(g.Server.ContainerSlotsForTest(chest)), "schon geordnet");

        // Taschen: nur ihr Inhalt; Leiste und Taschenplätze bleiben
        g.Wear(0, ItemIds.Basket, S(ItemIds.Flint, 5), S(ItemIds.Stick, 3), S(ItemIds.Flint, 6));
        g.Wear(1, ItemIds.HidePouch, S(ItemIds.Stick, 2));
        g.Set(0, S(ItemIds.Flint, 1));
        g.Set(5, S(ItemIds.Flint, 2));
        string before = All(g, chest);
        g.A.Sort(SlotArea.Inventory);
        g.Wait(() => g.A.Inventory[First].Count is 11 or 5 && g.A.Inventory[First + 1].Count is 11 or 5 && g.A.Inventory[First + 2].IsEmpty, "Taschen geordnet");
        g.Idle(200);
        Assert.True(g.A.Inventory[0] == S(ItemIds.Flint, 1) && g.A.Inventory[5] == S(ItemIds.Flint, 2), "Leiste unberührt");
        Assert.True(g.A.Inventory[B0].Id == ItemIds.Basket && g.A.Inventory[B0 + 1].Id == ItemIds.HidePouch, "Taschen bleiben");
        Assert.Equal(before, All(g, chest), "Taschen sortiert");
    }

    // ---------------- Doppelklick ----------------

    [Test]
    public static void DoubleClickCollectsPartStacksFirstFromInventoryAndChest()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        int stick = ItemRegistry.MaxStack(ItemIds.Stick);
        g.Wear(0, ItemIds.Basket, S(ItemIds.Stick, stick), S(ItemIds.Stick, 3));
        g.Set(1, S(ItemIds.Stick, 10));
        g.Set(2, S(ItemIds.Stick, 8));
        var chest = Chest(g, S(ItemIds.Stick, 4), S(ItemIds.Flint, 2));
        var fire = ComfortServerTests.Put(g, 2, 1, BlockIds.Campfire);
        g.Server.PutInContainerForTest(fire, ContainerRules.FuelSlot, S(ItemIds.Stick, 6));
        Open(g, chest);
        string before = All(g, chest, fire);
        g.Click(1); // erster Klick des Doppelklicks: aufnehmen
        g.Click(1, SlotButton.Collect);
        g.Wait(() => g.A.Cursor == S(ItemIds.Stick, stick), "Stapel voll am Mauszeiger");
        g.Idle(200);
        Assert.True(g.A.Inventory[2].IsEmpty && g.A.Inventory[First + 1].IsEmpty && g.A.Container!.Slots[0].IsEmpty, "erst die Teilstapel");
        Assert.True(g.A.Inventory[First] == S(ItemIds.Stick, stick + 25 - stick), "dann vom vollen, nur was noch passt");
        Assert.Equal(before, All(g, chest, fire), "gesammelt");
        Assert.True(g.A.Container!.Slots[1] == S(ItemIds.Flint, 2) && g.Server.ContainerSlotsForTest(fire)[ContainerRules.FuelSlot] == S(ItemIds.Stick, 6), "anderes und Feuerstelle bleiben");
        g.Click(1); // ablegen
        g.Wait(() => g.A.Cursor.IsEmpty && g.A.Inventory[1].Count == stick, "abgelegt");

        // hat der erste Klick abgelegt, nimmt der zweite wieder auf und sammelt
        g.Click(1);
        g.Click(7); // in ein leeres Feld: Das war der erste Klick auf Feld 7
        g.Click(7, SlotButton.Collect);
        g.Wait(() => g.A.Cursor.Count == stick && g.A.Inventory[7].IsEmpty, "wieder am Mauszeiger");
        Assert.Equal(before, All(g, chest, fire), "aufgenommen");
        // aus Ergebnis- und Ausrüstungsfeldern wird nicht gesammelt
        g.A.ClickSlot(SlotArea.Output, 0, SlotButton.Collect);
        g.A.ClickSlot(SlotArea.OffHand, 0, SlotButton.Collect);
        g.A.ClickSlot(SlotArea.Armor, 0, SlotButton.Collect);
        g.Idle(200);
        Assert.Equal(before, All(g, chest, fire), "unverändert");
    }

    [Test]
    public static void ShiftDoubleClickSendsAllOfAKindToTheOtherSide()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.Wear(0, ItemIds.Basket, S(ItemIds.Flint, 5), S(ItemIds.Stick, 2));
        g.Set(1, S(ItemIds.Flint, 3));
        g.Set(2, S(ItemIds.Flint, 7));
        var chest = Chest(g, S(ItemIds.Charcoal, 4));
        Open(g, chest);
        string before = All(g, chest);
        g.Click(1, SlotButton.Quick); // erster Klick: Das Feld ist danach leer
        g.Click(1, SlotButton.MoveAll);
        g.Wait(() => g.A.Inventory[2].IsEmpty && g.A.Inventory[First].IsEmpty, "aller Feuerstein in die Truhe");
        g.Idle(200);
        Assert.True(InChest(g, chest, ItemIds.Flint) == 15 && g.A.Inventory[First + 1] == S(ItemIds.Stick, 2), "nur diese Sorte");
        Assert.Equal(before, All(g, chest), "in die Truhe");
        int at = Array.FindIndex(g.Server.ContainerSlotsForTest(chest), s => s.Id == ItemIds.Flint);
        g.A.ClickSlot(SlotArea.Container, at, SlotButton.Quick);
        g.A.ClickSlot(SlotArea.Container, at, SlotButton.MoveAll);
        g.Wait(() => InChest(g, chest, ItemIds.Flint) == 0, "zurück");
        Assert.True(InChest(g, chest, ItemIds.Charcoal) == 4, "Holzkohle bleibt");
        Assert.Equal(before, All(g, chest), "aus der Truhe");

        // ohne Behälter: zwischen Leiste und Taschen
        g.A.CloseInventory();
        g.Wait(() => g.A.Container is null, "zu");
        g.Fresh();
        g.Wear(0, ItemIds.Basket, S(ItemIds.Flint, 5));
        g.Set(1, S(ItemIds.Flint, 3));
        g.Set(2, S(ItemIds.Flint, 7));
        g.Set(3, S(ItemIds.Stick, 1));
        before = All(g);
        g.Click(1, SlotButton.Quick);
        g.Click(1, SlotButton.MoveAll);
        g.Wait(() => g.A.Inventory[1].IsEmpty && g.A.Inventory[2].IsEmpty && g.A.Inventory[First].Count == 15, "Leiste in die Taschen");
        Assert.True(g.A.Inventory[3] == S(ItemIds.Stick, 1), "Stock bleibt");
        Assert.Equal(before, All(g), "Leiste in die Taschen");
        g.Click(First, SlotButton.Quick);
        g.Click(First, SlotButton.MoveAll);
        g.Wait(() => g.A.Inventory[First].IsEmpty && g.A.Inventory.Snapshot().Take(Inventory.HotbarSize).Where(s => s.Id == ItemIds.Flint).Sum(s => s.Count) == 15, "zurück in die Leiste");
        Assert.Equal(before, All(g), "Taschen in die Leiste");
    }

    // ---------------- Zwei Spieler ----------------

    [Test]
    public static void TwoPlayersAtOneChestNeitherDoubleNorLose()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.B = g.Join("Ben");
        g.Wait(() => g.B.World.HasChunk(g.Feet.Chunk) && g.Server.PositionForTest("Ben") is not null, "Ben ist da");
        g.Wear(0, ItemIds.Basket);
        var stacks = new[] { S(ItemIds.Stick, 30), S(ItemIds.Flint, 20), S(ItemIds.Charcoal, 40), S(ItemIds.Stick, 9), S(ItemIds.Flint, 1) };
        var chest = Chest(g, stacks);
        Open(g, chest);
        g.B.UseBlock(chest);
        g.Wait(() => g.B.Container?.Kind == ContainerKind.Chest, "Ben schaut mit hinein");
        ushort[] kinds = [ItemIds.Stick, ItemIds.Flint, ItemIds.Charcoal];
        int[] want = [.. kinds.Select(k => Total(g, k, chest))];
        for (int round = 0; round < 6; round++)
        {
            g.A.ContainerAction(SlotArea.Container, round % 2 == 0 ? ContainerAction.TakeAll : ContainerAction.StoreSame);
            g.B.ContainerAction(SlotArea.Container, round % 3 == 0 ? ContainerAction.StoreSame : ContainerAction.TakeAll);
            g.A.Sort(SlotArea.Container);
            g.B.ClickSlot(SlotArea.Container, 0, SlotButton.Take);
            g.B.ClickSlot(SlotArea.Container, 0, SlotButton.Collect);
            g.A.ClickSlot(SlotArea.Container, 1, SlotButton.Quick);
            g.A.ClickSlot(SlotArea.Container, 1, SlotButton.MoveAll);
            g.Idle(150);
            for (int i = 0; i < kinds.Length; i++) Assert.Equal(want[i], Total(g, kinds[i], chest), $"Runde {round}: {ItemRegistry.Get(kinds[i]).Name}");
        }
    }
}
