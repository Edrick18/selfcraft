using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Komfort im Inventar am laufenden Server: Nachrücken, Rezept mit so vielen Portionen wie möglich, Umschalt-Klick aus Behältern, Block holen und die
/// Nebenhand über einem Feld. Nach jeder Handlung ist alles noch genau einmal da.
/// </summary>
public static class ComfortServerTests
{
    private static ItemStack S(ushort id, int count = 1, int data = 0) => new(id, count, data);

    private const int B0 = Inventory.FirstBag, First = Inventory.FirstContent;

    internal static BlockPos Put(BagServerTests.Game g, int dx, int dz, ushort block, params ItemStack[] inside)
    {
        var pos = g.Feet.Offset(dx, 0, dz);
        g.Server.SetBlocks([(pos, block)]);
        g.Wait(() => g.Block(pos) == block, "Behälter steht");
        for (int i = 0; i < inside.Length; i++) g.Server.PutInContainerForTest(pos, i, inside[i]);
        return pos;
    }

    /// <summary>
    /// Alles, was es gibt, als Zeilen „Sorte/Abnutzung/Zutaten: Stück“: bei Spielern (auch am Körper), am Boden, in Taschen und in diesen Behältern. Bei
    /// Taschen zählt Data nicht, es nennt nur die belegten Plätze.
    /// </summary>
    internal static string Everything(BagServerTests.Game g, params BlockPos[] at)
    {
        ItemStack[] all = [];
        g.Server.HoldForTest(() => all = [.. g.Server.StacksForTest(), .. at.SelectMany(p => g.Server.ContainerSlotsForTest(p))]);
        return string.Join(", ", all.Concat(g.A.Armor).Where(s => !s.IsEmpty)
            .GroupBy(s => (s.Id, Data: Bags.Is(s.Id) ? 0 : s.Data, s.Extra))
            .OrderBy(x => x.Key)
            .Select(x => $"{ItemRegistry.Get(x.Key.Id).Name}/{x.Key.Data}/{x.Key.Extra}: {x.Sum(s => s.Count)}"));
    }

    private static void Select(BagServerTests.Game g, int slot)
    {
        g.A.SelectSlot(slot);
        g.Idle(60);
    }

    private static BlockPos Spot(BagServerTests.Game g, int dx, int dz = 0) => g.Feet.Offset(dx, 0, dz);

    // ---------------- Nachrücken ----------------

    [Test]
    public static void TheLastBlockBuiltComesBackFromTheBags()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.Wear(0, ItemIds.Basket, S(BlockIds.Stone, 7), S(BlockIds.Planks, 5));
        g.Set(0, S(BlockIds.Planks));
        g.Set(1, S(BlockIds.Planks, 9));
        Select(g, 0);
        g.A.RequestPlace(Spot(g, 2));
        g.Wait(() => g.Block(Spot(g, 2)) == BlockIds.Planks && g.A.Inventory[0] == S(BlockIds.Planks, 5), "nachgerückt, nicht der Stein");
        Assert.True(g.A.Inventory[First + 1].IsEmpty && g.A.Inventory[First] == S(BlockIds.Stone, 7) && g.A.Inventory[1] == S(BlockIds.Planks, 9), "aus der Tasche, nicht aus der Leiste");
        Assert.Equal(14, g.Server.CountForTest(BlockIds.Planks), "nichts doppelt, nichts weg");
        // ohne Vorrat in den Taschen bleibt die Hand leer
        g.Set(0, S(BlockIds.Stone));
        g.Set(First, ItemStack.Empty);
        g.A.RequestPlace(Spot(g, 3));
        g.Wait(() => g.Block(Spot(g, 3)) == BlockIds.Stone && g.A.Inventory[0].IsEmpty, "gebaut");
        g.Idle(200);
        Assert.True(g.A.Inventory[0].IsEmpty, "die Bretter rücken nicht an die Stelle von Stein");
    }

    [Test]
    public static void ThrowingLayingDownAndSortingAwayBringNothingBack()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.Wear(0, ItemIds.Basket, S(ItemIds.FlaxSeeds, 8));
        g.Set(0, S(ItemIds.FlaxSeeds));
        Select(g, 0);
        string before = Everything(g);
        g.A.Drop(wholeStack: false);
        g.Wait(() => g.A.Inventory[0].IsEmpty && g.Lying(ItemIds.FlaxSeeds).Count == 1, "weggeworfen");
        g.Idle(200);
        Assert.True(g.A.Inventory[0].IsEmpty && g.A.Inventory[First].Count == 8, "Wegwerfen holt nichts nach");
        Assert.Equal(before, Everything(g), "Wegwerfen");
        // mit dem Mauszeiger wegnehmen
        g.Set(0, S(ItemIds.FlaxSeeds));
        g.Click(0);
        g.Wait(() => g.A.Cursor.Id == ItemIds.FlaxSeeds, "am Mauszeiger");
        g.Idle(200);
        Assert.True(g.A.Inventory[0].IsEmpty, "Umräumen holt nichts nach");
        g.Click(0);
        g.Wait(() => g.A.Cursor.IsEmpty, "zurück");
        // auf den Boden legen (Umschalt und Rechtsklick)
        var floor = g.Feet.Offset(2, -1, 0);
        g.A.UseBlock(floor, sneak: true, face: 2);
        g.Wait(() => g.A.Inventory[0].IsEmpty && g.Block(Spot(g, 2)) != BlockIds.Air, "abgelegt");
        g.Idle(200);
        Assert.True(g.A.Inventory[0].IsEmpty && g.A.Inventory[First].Count == 8, "Ablegen holt nichts nach");
    }

    [Test]
    public static void PuttingOnTheStandBringsNothingBackButBuildingAPileDoes()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.Wear(0, ItemIds.Basket, S(ItemIds.Firewood, 20));
        g.Set(0, S(ItemIds.Firewood, 1));
        Select(g, 0);
        var floor = g.Feet.Offset(2, -1, 0);
        g.A.UseBlock(floor, sneak: true, face: 2); // ein Feuerholzstapel: verbaut
        g.Wait(() => Piles.Is(g.Block(Spot(g, 2))), "Stapel begonnen");
        g.Wait(() => g.A.Inventory[0] == S(ItemIds.Firewood, 20) && g.A.Inventory[First].IsEmpty, "nachgerückt");
        var stand = Put(g, 3, 1, BlockIds.ArmorStand);
        var helm = S(ArmorParts.Id(ArmorSpot.Helm, ArmorForm.Padding, ArmorStuff.Linen));
        g.Wear(0, ItemIds.Basket, helm);
        g.Set(0, helm);
        g.A.UseBlock(stand);
        g.Wait(() => g.A.Inventory[0].IsEmpty && g.Server.ContainerSlotsForTest(stand).Any(s => !s.IsEmpty), "am Ständer");
        g.Idle(200);
        Assert.True(g.A.Inventory[0].IsEmpty && g.A.Inventory[First] == helm, "der zweite bleibt in der Tasche");
    }

    [Test]
    public static void ABrokenToolIsReplacedByTheSameOrTheSameKind()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var shovels = ItemRegistry.All.Where(d => d.Tool is { Kind: ToolKind.Shovel, Form: ToolForm.Standard } && d.Durability > 3).Take(2).ToList();
        ushort first = shovels[0].Id, other = shovels[1].Id;
        ItemStack Worn(ushort id) => S(id, 1, ItemRegistry.Durability(S(id)) - 1);
        g.Wear(0, ItemIds.Basket, S(other), S(first, 1, 2), S(ItemIds.Flint, 3));
        g.Set(0, Worn(first));
        Select(g, 0);
        var one = g.Feet.Offset(2, -1, 0);
        var two = g.Feet.Offset(2, -1, 1);
        g.Server.SetBlocks([(one, Soil.Dirt(2)), (two, Soil.Dirt(2))]);
        g.Wait(() => g.Block(two) == Soil.Dirt(2), "Erde liegt");
        g.A.RequestBreak(one);
        g.Wait(() => g.A.Inventory[0] == S(first, 1, 2) && g.A.Inventory[First + 1].IsEmpty, "erst dieselbe Art, auch benutzt");
        g.Set(0, Worn(first));
        g.A.RequestBreak(two);
        g.Wait(() => g.A.Inventory[0] == S(other) && g.A.Inventory[First].IsEmpty, "sonst dieselbe Werkzeugart");
        Assert.True(g.A.Inventory[First + 2] == S(ItemIds.Flint, 3), "der Feuerstein liegt noch da");
    }

    [Test]
    public static void RefillingCanBeTurnedOff()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.Wear(0, ItemIds.Basket, S(BlockIds.Planks, 5));
        g.Set(0, S(BlockIds.Planks));
        Select(g, 0);
        g.A.WishRefill(false);
        g.A.RequestPlace(Spot(g, 2));
        g.Wait(() => g.Block(Spot(g, 2)) == BlockIds.Planks && g.A.Inventory[0].IsEmpty, "gebaut");
        g.Idle(200);
        Assert.True(g.A.Inventory[0].IsEmpty && g.A.Inventory[First].Count == 5, "ausgeschaltet");
        g.A.WishRefill(true);
        g.Set(0, S(BlockIds.Planks));
        g.A.RequestPlace(Spot(g, 3));
        g.Wait(() => g.A.Inventory[0] == S(BlockIds.Planks, 5), "wieder an");
    }

    // ---------------- Rezept ----------------

    /// <summary>Ein Rezept aus zwei Feldern derselben gewöhnlichen Zutat.</summary>
    private static Recipe Pair() => Recipes.All.First(r => r.Tool == ToolKind.None && r.Inputs.Length == 2 && r.Inputs[0] == r.Inputs[1] && !Recipes.IsGroup(r.Inputs[0])
        && r.Amount(0) == 1 && r.Amount(1) == 1 && ItemRegistry.MaxStack(r.Inputs[0]) >= 32 && !Farming.IsPerishable(r.Inputs[0]));

    [Test]
    public static void ShiftOnARecipeFillsAsManyPortionsAsPossible()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var recipe = Pair();
        ushort id = recipe.Inputs[0];
        g.Wear(0, ItemIds.Basket, S(id, 25));
        g.Set(3, S(id, 20));
        string before = Everything(g);
        g.A.FillRecipe(recipe.Id, many: true);
        g.Wait(() => g.A.Grid[recipe.SlotOf(0)].Count == 22 && g.A.Grid[recipe.SlotOf(1)].Count == 22, "22 Portionen aus 45 Stück");
        Assert.Equal(1, g.Server.CountForTest(id) - 44, "eins bleibt im Inventar");
        Assert.Equal(before, Everything(g), "viele Portionen");
        // ohne Umschalt wieder eine; das Raster geht zurück
        g.A.FillRecipe(recipe.Id);
        g.Wait(() => g.A.Grid[recipe.SlotOf(0)].Count == 1 && g.A.Grid[recipe.SlotOf(1)].Count == 1, "eine");
        Assert.Equal(before, Everything(g), "eine Portion");
        // R legt es wieder ein, mit Umschalt so viele wie möglich
        g.A.ClickSlot(SlotArea.Grid, recipe.SlotOf(0), SlotButton.Quick);
        g.A.ClickSlot(SlotArea.Grid, recipe.SlotOf(1), SlotButton.Quick);
        g.Wait(() => g.A.Grid.All(x => x.IsEmpty), "Raster leer");
        g.A.RepeatRecipe(many: true);
        g.Wait(() => g.A.Grid[recipe.SlotOf(0)].Count == 22, "wiederholt");
        Assert.Equal(before, Everything(g), "wiederholt");
    }

    // ---------------- Umschalt-Klick aus Behältern ----------------

    [Test]
    public static void ShiftClickFromAChestFillsStacksThenBagsThenTheHotbar()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.Wear(0, ItemIds.Basket);
        g.Set(3, S(ItemIds.Stick, 60));
        var chest = Put(g, 2, 0, BlockIds.Chest, S(ItemIds.Stick, 10), S(ItemIds.Flint, 4));
        g.A.UseBlock(chest);
        g.Wait(() => g.A.Container?.Kind == ContainerKind.Chest, "Truhe offen");
        string before = Everything(g, chest);
        g.A.ClickSlot(SlotArea.Container, 0, SlotButton.Quick);
        g.Wait(() => g.A.Inventory[3].Count == ItemRegistry.MaxStack(ItemIds.Stick) && g.A.Container!.Slots[0].IsEmpty, "aufgefüllt");
        Assert.True(g.A.Inventory[First] == S(ItemIds.Stick, 6) && g.A.Inventory[0].IsEmpty, "der Rest in die Tasche, nicht in die Leiste");
        g.A.ClickSlot(SlotArea.Container, 1, SlotButton.Quick);
        g.Wait(() => g.A.Inventory[First + 1] == S(ItemIds.Flint, 4), "in die Tasche");
        Assert.Equal(before, Everything(g, chest), "aus der Truhe");
    }

    // ---------------- Schild und Aufheben ----------------

    [Test]
    public static void ShiftClickPutsAShieldIntoTheFreeOffHand()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.Wear(0, ItemIds.Basket);
        ushort shield = ItemRegistry.All.First(d => d.Shield is not null).Id;
        g.Set(0, S(shield));
        g.Set(1, S(shield));
        string before = Everything(g);
        g.Click(0, SlotButton.Quick);
        g.Wait(() => g.A.OffHand == S(shield) && g.A.Inventory[0].IsEmpty, "in der Nebenhand");
        g.Click(1, SlotButton.Quick);
        g.Wait(() => g.A.Inventory[First] == S(shield) && g.A.Inventory[1].IsEmpty, "der zweite in die Tasche");
        Assert.Equal(before, Everything(g), "Schild");
    }

    [Test]
    public static void PickingUpFillsTheStackInTheOffHandFirst()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        int max = ItemRegistry.MaxStack(BlockIds.Torch);
        g.Server.SetOffHandForTest("Anna", S(BlockIds.Torch, max - 3));
        g.Wait(() => g.A.OffHand.Count == max - 3, "Nebenhand");
        g.Server.DropItemForTest(g.A.StartPosition, S(BlockIds.Torch, 5));
        g.Wait(() => g.A.OffHand.Count == max && g.A.Inventory[0] == S(BlockIds.Torch, 2), "Nebenhand voll, Rest ins Gepäck");
        g.Idle(200);
        Assert.Equal(max + 2, g.Server.CountForTest(BlockIds.Torch), "nichts doppelt, nichts weg");
    }

    // ---------------- Block holen ----------------

    [Test]
    public static void MiddleClickBringsTheBlockOnlyIfOwned()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.Wear(0, ItemIds.Basket, S(BlockIds.Stone, 12));
        g.Set(0, S(ItemIds.Stick, 3));
        Select(g, 0);
        var stone = Put(g, 2, 0, BlockIds.Stone);
        var dirt = Put(g, 2, 1, Soil.Dirt(2));
        Assert.Equal(First, PickBlock.Find(g.A.Inventory, BlockIds.Stone), "in der Tasche gefunden");
        Assert.Equal(1, PickBlock.Target(g.A.Inventory), "der gewählte ist belegt, also der nächste freie");
        Assert.Equal(-1, PickBlock.Find(g.A.Inventory, Soil.Dirt(2)), "Erde hat er nicht");
        string before = Everything(g);
        g.A.PickBlock(stone, 1);
        g.Wait(() => g.A.Inventory[1] == S(BlockIds.Stone, 12) && g.A.Inventory[First].IsEmpty, "geholt");
        g.A.PickBlock(dirt, 2); // nichts, was er hat
        g.A.PickBlock(g.Feet.Offset(60, 0, 0), 2); // viel zu weit
        g.Idle(200);
        Assert.True(g.A.Inventory[2].IsEmpty, "nichts aus dem Nichts");
        Assert.Equal(before, Everything(g), "Block holen");
        // der Platz ist belegt: tauschen
        g.Set(First, S(BlockIds.Stone, 2));
        g.Set(1, S(ItemIds.Flint, 5));
        before = Everything(g);
        g.A.PickBlock(stone, 1);
        g.Wait(() => g.A.Inventory[1] == S(BlockIds.Stone, 2) && g.A.Inventory[First] == S(ItemIds.Flint, 5), "getauscht");
        Assert.Equal(before, Everything(g), "getauscht");
    }

    // ---------------- Nebenhand ----------------

    [Test]
    public static void OffHandKeyNeverTouchesABagSlot()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.Wear(0, ItemIds.Basket, S(ItemIds.Flint, 7), S(ItemIds.Stick, 2));
        g.Wear(1, ItemIds.HidePouch);
        foreach (var off in new[] { ItemStack.Empty, S(ItemIds.Stick, 4), S(ItemIds.HidePouch) })
        {
            g.Server.SetOffHandForTest("Anna", off);
            g.Wait(() => g.A.OffHand == off, "Nebenhand");
            string before = Everything(g);
            g.Click(B0, SlotButton.SwapOffhand); // gefüllter Korb
            g.Click(B0 + 1, SlotButton.SwapOffhand); // leerer Beutel
            g.Click(B0 + 2, SlotButton.SwapOffhand); // freier Taschenplatz
            g.Idle(250);
            Assert.True(g.A.OffHand == off && g.A.Inventory[B0].Id == ItemIds.Basket && g.A.Inventory[B0 + 1].Id == ItemIds.HidePouch && g.A.Inventory[B0 + 2].IsEmpty,
                "nichts bewegt");
            Assert.Equal(before, Everything(g), "X über einem Taschenplatz");
            Assert.True(!g.A.Entities.Values.Any(e => e.Kind == EntityKind.Item), "nichts am Boden");
            Assert.Equal(0, g.Server.LooseBagsForTest(), "keine lose Tasche");
        }
    }

    [Test]
    public static void OffHandKeySwapsTheSlotUnderTheMouse()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.Wear(0, ItemIds.Basket, S(ItemIds.Flint, 7));
        g.Set(0, S(BlockIds.Torch, 5));
        g.Server.SetOffHandForTest("Anna", S(ItemIds.Stick, 4));
        g.Wait(() => g.A.OffHand == S(ItemIds.Stick, 4), "Nebenhand");
        string before = Everything(g);
        g.Click(First, SlotButton.SwapOffhand);
        g.Wait(() => g.A.OffHand == S(ItemIds.Flint, 7) && g.A.Inventory[First] == S(ItemIds.Stick, 4), "aus der Tasche getauscht");
        g.Click(0, SlotButton.SwapOffhand);
        g.Wait(() => g.A.OffHand == S(BlockIds.Torch, 5) && g.A.Inventory[0] == S(ItemIds.Flint, 7), "aus der Leiste getauscht");
        g.Click(3, SlotButton.SwapOffhand);
        g.Wait(() => g.A.OffHand.IsEmpty && g.A.Inventory[3] == S(BlockIds.Torch, 5), "in ein leeres Feld");
        Assert.Equal(before, Everything(g), "im Inventar");
        // Truhe und Ofen: Ins Ergebnisfeld legt auch die Taste nichts
        var chest = Put(g, 2, 0, BlockIds.Chest, S(ItemIds.Charcoal, 9));
        g.A.UseBlock(chest);
        g.Wait(() => g.A.Container?.Kind == ContainerKind.Chest, "Truhe offen");
        before = Everything(g, chest);
        g.A.ClickSlot(SlotArea.Container, 0, SlotButton.SwapOffhand);
        g.Wait(() => g.A.OffHand == S(ItemIds.Charcoal, 9) && g.A.Container!.Slots[0].IsEmpty, "aus der Truhe");
        g.A.ClickSlot(SlotArea.Container, 1, SlotButton.SwapOffhand);
        g.Wait(() => g.A.OffHand.IsEmpty && g.A.Container!.Slots[1] == S(ItemIds.Charcoal, 9), "in die Truhe");
        Assert.Equal(before, Everything(g, chest), "an der Truhe");
    }
}
