using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;
using Game = Selfcraft.Tests.HiveServerTests.Game;

namespace Selfcraft.Tests;

/// <summary>Wachstuch (<see cref="Wrapping"/>): einwickeln, länger frisch, daraus essen, auspacken, abnutzen.</summary>
public static class WaxClothTests
{
    private static ItemStack S(ushort id, int count = 1, int data = 0, int extra = 0) => new(id, count, data, extra);

    private static readonly ItemStack Cloth = S(ItemIds.WaxCloth);

    [Test]
    public static void EverythingComesOutAsItWentIn()
    {
        var foods = ItemRegistry.All.Select(d => S(d.Id, System.Math.Min(d.MaxStack, 3), 5000)).Where(Wrapping.Fits).ToList();
        Console.WriteLine($"  {foods.Count} Dinge lassen sich einwickeln");
        // Beim Einwickeln fällt nichts nebenbei ab: kein Eimer, kein Rähmchen
        var wrap = new Recipe(Wrapping.WrapRecipe, S(ItemIds.WrappedFood), []);
        foreach (var food in foods)
            Assert.True(HiveItems.Leftover(wrap, food).IsEmpty && IceCream.Remainder(food).IsEmpty && Wrapping.Leftover(wrap, food).IsEmpty,
                $"{ItemRegistry.Get(food.Id).Name}: nichts nebenbei");
        foreach (var food in foods)
            for (int wear = 0; wear < Wrapping.Uses; wear++)
            {
                var wrapped = Wrapping.Wrap(food, Cloth with { Data = wear });
                Assert.True(Wrapping.Is(wrapped.Id) && wrapped.Count == 1 && Wrapping.Inside(wrapped) == food.WithCount(Wrapping.Takes(food)) && Wrapping.WearOf(wrapped) == wear + 1,
                    $"{ItemRegistry.Get(food.Id).Name}: {Wrapping.Inside(wrapped)}");
            }
        foreach (ushort id in new[] { ItemIds.Bread, ItemIds.Cheese, ItemIds.RawMeat, ItemIds.CookedMeat, ItemIds.Carrot, ItemIds.Berries, ItemIds.Sandwich, ItemIds.Pie, ItemIds.CakeSlice, ItemIds.CuredMeat })
            Assert.True(foods.Any(f => f.Id == id), $"{ItemRegistry.Get(id).Name} gehört dazu");
        foreach (var no in new[] { S(Cooking.BowlMeal(MealKind.MeatStew)), S(ItemIds.CupGrapeJuice), S(ItemIds.Honeycomb), S(ItemIds.Flint), S(ItemIds.Poultice), S(ItemIds.RawPie), S(ItemIds.WrappedFood), Cloth })
            Assert.True(!Wrapping.Fits(no), $"{ItemRegistry.Get(no.Id).Name} nicht");
        // der Belag bleibt, auch mit Rührei (Bit 30) und Deckel
        foreach (int extra in new[] { 0x3FFFF, 1 << 30 | 0xABCDEF, 1 << 24 | 0x123456 })
            foreach (ushort id in new[] { ItemIds.Sandwich, ItemIds.Pie })
                Assert.Equal(S(id, 1, 77, extra), Wrapping.Inside(Wrapping.Wrap(S(id, 1, 77, extra), Cloth with { Data = 11 })), $"Belag {extra:X}");
        Assert.True(Wrapping.Seen.Length < 64 && Wrapping.Seen.Distinct().Count() == Wrapping.Seen.Length && Wrapping.Seen.All(ItemRegistry.Exists), "höchstens 63 Bilder");
    }

    [Test]
    public static void TheGridWrapsAndUnwraps()
    {
        ItemStack[] Grid(params ItemStack[] items) => [.. items, .. Enumerable.Repeat(ItemStack.Empty, Recipes.GridSize - items.Length)];
        var wrap = Recipes.Match(Grid(S(ItemIds.Bread, 6, 900), Cloth with { Data = 3 }), out _, out int[] take);
        Assert.True(wrap is { Id: Wrapping.WrapRecipe } && take[0] == Wrapping.Pieces && take[1] == 1, "vier von sechs Broten");
        Assert.True(Wrapping.Inside(wrap!.Output) == S(ItemIds.Bread, 4, 900) && Wrapping.WearOf(wrap.Output) == 4, "samt Frische, das Tuch ist einmal mehr benutzt");
        var open = Recipes.Match(Grid(wrap.Output), out _, out take);
        Assert.True(open is { Id: Wrapping.UnwrapRecipe } && open.Output == S(ItemIds.Bread, 4, 900) && Wrapping.Leftover(open, wrap.Output) == Cloth with { Data = 4 }, "ausgepackt, das Tuch kommt dazu");
        Assert.Equal(S(ItemIds.Linen), Wrapping.ClothOf(Wrapping.Wrap(S(ItemIds.Bread), Cloth with { Data = Wrapping.Uses - 1 })), "nach zwölf Mal bleibt das Leinen");
        Assert.True(Recipes.Match(Grid(Cloth, S(ItemIds.Bread), S(ItemIds.Cheese))) is null && Recipes.Match(Grid(Cloth, S(ItemIds.CupGrapeJuice))) is null && Recipes.Match(Grid(Cloth)) is null, "sonst nichts");
        Assert.True(Recipes.All.Single(r => r.Output.Id == ItemIds.WaxCloth).Id == 3325 && Recipes.All.All(r => r.Id is not (Wrapping.WrapRecipe or Wrapping.UnwrapRecipe)), "die Nummern sind frei");

        var four = wrap.Output;
        for (int left = 3; left > 0; left--) Assert.Equal(left, Wrapping.Inside(four = Wrapping.Less(four)).Count, "ein Brot weniger");
        Assert.Equal(Cloth with { Data = 4 }, Wrapping.Less(four), "nach dem letzten das Tuch");
        string text = ItemRegistry.Describe(wrap.Output, 900 - 8.5 * 1440);
        Assert.True(text.StartsWith("Im Wachstuch: 4 × ") && text.Contains("noch 10 Tage frisch"), text);
        Assert.True(Wrapping.CanEat(four) && !Wrapping.CanEat(Wrapping.Spoiled(four)), "Verdorbenes isst man auch hier nicht");
    }

    [Test]
    public static void ItShowsWhatIsInside()
    {
        var closed = Models.Item(ItemIds.WrappedFood);
        var looks = Wrapping.Seen.Select(id => HiveLooks.IdOf(Wrapping.Wrap(S(id), Cloth))).ToList();
        Assert.True(looks.Distinct().Count() == looks.Count && looks.All(HiveLooks.Is), "jedes Essen hat sein Bild");
        foreach (ushort look in looks) Assert.True(Models.Item(look).VertexCount > closed.VertexCount / 2 && HiveLooks.ItemOf(look) == ItemIds.WrappedFood, "und eine Form");
        Assert.Equal(ItemIds.WrappedFood, HiveLooks.IdOf(Wrapping.Wrap(S(ItemIds.Soybean), Cloth)), "anderes ist rundum eingeschlagen");
        float High(ushort id) => Enumerable.Range(0, Models.Item(id).VertexCount).Max(i => Models.Item(id).Positions[i * 3 + 1]);
        Assert.True(High(ItemIds.WrappedSandwich) > High(ItemIds.WaxCloth), "das belegte Brot schaut heraus");
    }

    // ---------------- Auf dem Server ----------------

    [Test]
    public static void WrappedFoodKeepsLongerInTheBagAndInAChest()
    {
        using var g = new Game(flowers: 0);
        var chest = g.At;
        g.Set((chest, BlockIds.Chest), (g.P(2, 2, 0), BlockIds.Planks));
        g.Server.AirTemperatureForTest = 10;
        g.Server.ClearInventoryForTest("Anna");
        g.Server.SetSlotForTest("Anna", 0, S(ItemIds.RawMeat, 4));
        g.Server.SetSlotForTest("Anna", 1, Wrapping.Wrap(S(ItemIds.RawMeat, 4), Cloth));
        g.Wait(() => Farming.IsStamped(g.Anna.Inventory[0]) && Farming.IsStamped(g.Anna.Inventory[1]), "die Frist läuft");
        Assert.True(System.Math.Abs(g.Anna.Inventory[0].Data - g.Anna.Inventory[1].Data) < 60, "frisch eingewickelt gilt dieselbe Frist");

        double days = Farming.ShelfLifeDays(ItemIds.RawMeat);
        for (int i = 0; i < 10; i++) { g.Server.PassDaysForTest(days * 0.108); Tick(g); } // 8 % über die Frist
        g.Wait(() => g.Anna.Inventory[0].Id == ItemIds.Rot, "das offene Fleisch ist verdorben");
        Assert.True(Wrapping.Inside(g.Anna.Inventory[1]) is { Id: ItemIds.RawMeat, Count: 4 }, "das eingewickelte nicht");
        for (int i = 0; i < 2; i++) { g.Server.PassDaysForTest(days * 0.07); Tick(g); } // 122 %, im Tuch hält es 118 %
        g.Wait(() => Wrapping.IsSpoiled(g.Anna.Inventory[1]), "jetzt auch dieses");
        Assert.True(Wrapping.ClothOf(g.Anna.Inventory[1]) == Cloth with { Data = 1 }, "das Tuch bleibt heil");
        // in der Truhe wirken Temperatur und Tuch zusammen: bei 5 °C verdirbt es halb so schnell (ab 10 °C voll), im Tuch noch langsamer
        g.Server.AirTemperatureForTest = 5;
        g.Server.PutInContainerForTest(chest, 0, S(ItemIds.RawMeat, 4));
        g.Server.PutInContainerForTest(chest, 1, Wrapping.Wrap(S(ItemIds.RawMeat, 4), Cloth));
        g.Wait(() => g.Server.ContainerSlotsForTest(chest).Take(2).All(Farming.IsStamped), "die Frist läuft auch in der Truhe");
        double start = g.Anna.Calendar.TotalDays, first = g.Server.ContainerSlotsForTest(chest)[0].Data;
        for (int i = 0; i < 4; i++) { g.Server.PassDaysForTest(days * 0.2); Tick(g); }
        var (open, wrapped) = (g.Server.ContainerSlotsForTest(chest)[0], g.Server.ContainerSlotsForTest(chest)[1]);
        Assert.True(open.Id == ItemIds.RawMeat && Wrapping.Inside(wrapped).Id == ItemIds.RawMeat, "in der Truhe hält auch das offene länger");
        double aged = (g.Anna.Calendar.TotalDays - start) * Farming.MinutesPerDay - (open.Data - first), spared = wrapped.Data - open.Data;
        Assert.True(aged > 0 && spared > aged * (1 - Wrapping.Rate) * 0.8 && spared < aged * (1 - Wrapping.Rate) * 1.2, $"das Tuch spart {spared:0} Minuten, erwartet {aged * (1 - Wrapping.Rate):0}");
    }

    private static void Tick(Game g)
    {
        long end = Environment.TickCount64 + 2300; // alle zwei Sekunden schaut der Server nach
        while (Environment.TickCount64 < end) { g.Pump(); Thread.Sleep(20); }
    }

    [Test]
    public static void WrapEatAndUnwrapInTheWorld()
    {
        using var g = new Game(flowers: 0);
        g.Server.ClearInventoryForTest("Anna");
        g.Server.SetSlotForTest("Anna", 0, S(ItemIds.Bread, 3));
        g.Server.SetSlotForTest("Anna", 1, Cloth with { Data = Wrapping.Uses - 2 });
        g.Anna.SelectSlot(0);
        g.Wait(() => g.Anna.Inventory[0].Id == ItemIds.Bread && g.Anna.Inventory[1].Id == ItemIds.WaxCloth, "Brot und Tuch");
        void Move(SlotArea from, int a, SlotArea to, int b) { g.Anna.ClickSlot(from, a, 0); g.Anna.ClickSlot(to, b, 0); }
        Move(SlotArea.Inventory, 0, SlotArea.Grid, 0);
        Move(SlotArea.Inventory, 1, SlotArea.Grid, 1);
        g.Wait(() => g.Anna.Inventory[0].IsEmpty && g.Anna.Inventory[1].IsEmpty, "beides liegt im Raster");
        Move(SlotArea.Output, 0, SlotArea.Inventory, 0);
        g.Wait(() => Wrapping.Inside(g.Anna.Inventory[0]) is { Id: ItemIds.Bread, Count: 3 }, "drei Brote im Tuch");
        g.Anna.CloseInventory();

        g.Server.SetSatietyForTest("Anna", 200);
        g.Wait(() => { g.Anna.Eat(); return Wrapping.Inside(g.Anna.Inventory[0]).Count == 2; }, "eines gegessen");
        g.Wait(() => g.Anna.Stats?.Satiety > 300, "das macht satt");

        Move(SlotArea.Inventory, 0, SlotArea.Grid, 0);
        Move(SlotArea.Output, 0, SlotArea.Inventory, 5);
        g.Wait(() => g.Anna.Inventory[5] is { Id: ItemIds.Bread, Count: 2 } && g.Have(ItemIds.WaxCloth) == 1, "ausgepackt: zwei Brote und das Tuch");
        g.Anna.CloseInventory();
        Assert.Equal(Wrapping.Uses - 1, g.Bag.First(s => s.Id == ItemIds.WaxCloth).Data, "elfmal benutzt");

        // ein ganzer Fisch kommt heil wieder heraus, ohne Gräten nebenbei
        var trout = S(Fishes.All[0].Item, 1, 0, FishItems.Big);
        g.Server.ClearInventoryForTest("Anna");
        g.Server.SetSlotForTest("Anna", 0, trout);
        g.Server.SetSlotForTest("Anna", 1, Cloth);
        g.Wait(() => g.Anna.Inventory[0].Id == trout.Id && g.Anna.Inventory[1].Id == ItemIds.WaxCloth, "Fisch und Tuch");
        Move(SlotArea.Inventory, 0, SlotArea.Grid, 0);
        Move(SlotArea.Inventory, 1, SlotArea.Grid, 1);
        Move(SlotArea.Output, 0, SlotArea.Inventory, 0);
        g.Wait(() => Wrapping.Inside(g.Anna.Inventory[0]).Id == trout.Id, "der Fisch im Tuch");
        Assert.Equal(0, g.Have(ItemIds.FishBones), "keine Gräten beim Einwickeln");
        Move(SlotArea.Inventory, 0, SlotArea.Grid, 0);
        Move(SlotArea.Output, 0, SlotArea.Inventory, 5);
        g.Wait(() => g.Anna.Inventory[5].Id == trout.Id && g.Have(ItemIds.WaxCloth) == 1, "wieder ausgepackt");
        Assert.True(g.Anna.Inventory[5] is { Count: 1, Extra: FishItems.Big } && g.Have(ItemIds.FishBones) == 0 && g.Loose(ItemIds.FishBones) == 0, "derselbe Fisch, keine Gräten");
        g.Anna.CloseInventory();

        // das letzte Stück aus einem Tuch, das zum zwölften Mal benutzt ist
        g.Server.ClearInventoryForTest("Anna");
        g.Server.SetSlotForTest("Anna", 0, Wrapping.Wrap(S(ItemIds.Bread), Cloth with { Data = Wrapping.Uses - 1 }));
        g.Server.SetSatietyForTest("Anna", 200);
        g.Wait(() => { g.Anna.Eat(); return g.Anna.Inventory[0].Id == ItemIds.Linen; }, "das Leinen bleibt in der Hand");
    }
}
