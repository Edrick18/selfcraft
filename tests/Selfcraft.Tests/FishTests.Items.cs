using Selfcraft.Core.Client;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Fische als Gegenstand und Essen: Zerlegen, Garen, Gerichte, Verderb, Formen, Lexikon.</summary>
public static partial class FishTests
{
    private static ItemStack Fish(FishKind kind, int size = FishItems.Medium, int data = 0, int count = 1) => new(Fishes.ItemOf(kind), count, data, size);

    [Test]
    public static void BigFishGiveMoreFillets()
    {
        foreach (var def in Fishes.All)
        {
            int[] fillets = [.. new[] { FishItems.Small, FishItems.Medium, FishItems.Big, FishItems.Huge }.Select(size => FishItems.FilletsOf(Fish(def.Kind, size)))];
            Assert.True(fillets[0] >= 1 && fillets.Zip(fillets.Skip(1)).All(p => p.First <= p.Second), $"{def.Name}: größer gibt nie weniger ({string.Join(", ", fillets)})");
            Assert.True(fillets[1] == def.Fillets && fillets[3] > fillets[1], $"{def.Name}: ein kapitaler gibt mehr als ein gewöhnlicher");

            // Im Raster: Messer über dem Fisch, die Filets sind so alt wie er
            var grid = new ItemStack[9];
            grid[1] = new ItemStack(ItemIds.FlintKnife, 1);
            grid[4] = Fish(def.Kind, FishItems.Huge, 777, 2);
            var made = Recipes.Match(grid, out int tool, out int[] take);
            Assert.True(made is not null && tool == 1 && take[4] == 1, $"{def.Name}: Messer darüber");
            Assert.Equal(new ItemStack(ItemIds.RawFillet, fillets[3], 777), made!.Output, $"{def.Name}: Filets nach Größe, mit seiner Frist");
        }
        Assert.Equal("Kapitaler Hecht", FishItems.NameOf(Fish(FishKind.Pike, FishItems.Huge)), "Name nach der Größe");
        Assert.Equal("Kleine Forelle", FishItems.NameOf(Fish(FishKind.Trout, FishItems.Small)), "die Forelle ist weiblich");
        Assert.Equal("Kleines Rotauge", FishItems.NameOf(Fish(FishKind.Roach, FishItems.Small)), "das Rotauge ist sächlich");
        Assert.Equal("Barsch (1 Filet)", ItemRegistry.Describe(Fish(FishKind.Perch)), "ein mittlerer heißt nur Barsch");
        Assert.True(!Fish(FishKind.Perch).SameKind(Fish(FishKind.Perch, FishItems.Big)), "verschieden große stapeln sich nicht");
        var ids = FishItems.Recipes().Select(r => (int)r.Id).ToList();
        Assert.True(ids.Count == ids.Distinct().Count() && ids.All(i => i is >= 1620 and < 1660 or >= 3450 and < 3470), "Rezeptnummern der Gruppe");
    }

    [Test]
    public static void RawFishSpoilsFasterThanMeat()
    {
        double fish = Farming.ShelfLifeDays(ItemIds.RawFillet), meat = Farming.ShelfLifeDays(ItemIds.RawMeat);
        Assert.True(fish > 0 && fish < meat, $"roher Fisch {fish:0.0} Tage, Fleisch {meat:0.0}");
        Assert.True(Fishes.All.All(f => Farming.ShelfLifeDays(f.Item) == fish), "ganz oder zerlegt gleich lang: Zerlegen macht ihn nicht frischer");
        Assert.True(Farming.ShelfLifeDays(ItemIds.FriedFillet) > meat, "gebraten hält er länger");
        Assert.True(!Farming.IsPerishable(ItemIds.FishBones), "Gräten halten");
        Assert.True(Farming.PerishRate(4) < Farming.PerishRate(20) * 0.6, "gekühlt verdirbt alles viel langsamer, auch Fisch");
    }

    [Test]
    public static void FishGoesIntoStewPieAndBread()
    {
        ItemStack S(ushort id, int n = 1) => new(id, n);
        Assert.Equal(ItemIds.FriedFillet, Cooking.Single(ItemIds.RawFillet).Output, "braten");
        Assert.True(ItemRegistry.Get(ItemIds.FriedFillet).Food!.Satiety > ItemRegistry.Get(ItemIds.RawFillet).Food!.Satiety * 2, "gebraten macht er satt");

        string Dish(params ushort[] ids) => Cooking.DishName(new ItemStack(Cooking.BowlMeal(MealKind.MeatStew), 1, 0, Cooking.Mix(ids)));
        var pot = Cooking.Evaluate([S(ItemIds.RawFillet, 2), S(ItemIds.RawFillet, 2), S(ItemIds.Carrot, 2), default]);
        Assert.True(pot.Meal == MealKind.MeatStew && pot.Servings == 2, "zwei Filets kochen wie Fleisch: " + pot.Problem);
        Assert.Equal("Fischeintopf mit Möhre", Dish(ItemIds.RawFillet, ItemIds.RawFillet, ItemIds.Carrot), "nur Fisch");
        Assert.Equal("Fleischeintopf mit Fisch", Dish(ItemIds.RawMeat, ItemIds.RawFillet), "Fleisch und Fisch");
        Assert.Equal("Fleischeintopf mit Möhre", Dish(ItemIds.RawMeat, ItemIds.RawPoultry, ItemIds.Carrot), "ohne Fisch wie bisher");

        string Pie(params ushort[] layers) => Pies.Name(new ItemStack(ItemIds.Pie, 1, 0, Pies.PieExtra(layers, lid: true)));
        Assert.Equal("Fischpastete", Pie(ItemIds.RawFillet, ItemIds.FriedFillet, ItemIds.RawFillet, ItemIds.RawFillet), "Fischpastete");
        Assert.Equal("Fischpastete mit Möhre", Pie(ItemIds.RawFillet, ItemIds.RawFillet, ItemIds.Carrot, ItemIds.Carrot), "mit Gemüse");
        Assert.Equal("Fleischpastete mit Fisch", Pie(ItemIds.RawMeat, ItemIds.RawMeat, ItemIds.RawFillet, ItemIds.RawFillet), "gemischt");

        var bread = Sandwiches.Compose([S(ItemIds.BreadSlice), S(ItemIds.FriedFillet), default, default, default]).Food;
        Assert.Equal("Fischbrot", Sandwiches.Name(bread), "Fischbrot");
        Assert.True(!Sandwiches.IsTopping(ItemIds.RawFillet), "roh kommt er nicht aufs Brot");
        Assert.True(Baking.Fits(ItemIds.RawFillet) && !Baking.IsRaw(ItemIds.RawFillet), "in den Ofen, aber auch weiter in die Pfanne");
    }

    [Test]
    public static void OnTheBoardAKnifeCutsTheFish()
    {
        using var g = new Waterside();
        var (server, a) = (g.Server, g.Anna);
        var board = g.Feet.Offset(2, 0, 0);
        var oven = g.Feet.Offset(-2, 0, 0);
        g.Set((board.Offset(0, -1, 0), BlockIds.Stone), (board, BlockIds.BreadBoard), (oven.Offset(0, -1, 0), BlockIds.Stone), (oven, BlockIds.ClayOven));

        void Hold(ItemStack stack)
        {
            server.ClearInventoryForTest("Anna");
            if (!stack.IsEmpty) server.SetSlotForTest("Anna", 0, stack);
            a.SelectSlot(0);
            g.Until(() => a.Inventory[0].Id == stack.Id && a.Inventory[0].Count == stack.Count, "in der Hand");
        }
        ItemStack OnBoard() => server.ContainerSlotsForTest(board)![Pies.BaseSlot];

        var pike = Fish(FishKind.Pike, FishItems.Big, 50_000_000);
        Hold(pike);
        a.UseBlock(board);
        g.Until(() => OnBoard().Id == pike.Id && a.Inventory[0].IsEmpty, "der Hecht liegt auf dem Brett");
        g.Until(() => a.Displays.TryGetValue(board, out var shown) && shown[0].Id == pike.Id, "und ist zu sehen");
        a.UseBlock(board);
        g.Until(() => a.Inventory.CountOf(pike.Id) == 1 && OnBoard().IsEmpty, "mit leerer Hand nimmt man ihn wieder");
        Assert.Equal(pike, a.Inventory.Snapshot().First(s => s.Id == pike.Id), "derselbe Fisch, gleich groß und gleich alt");

        Hold(pike);
        a.UseBlock(board);
        g.Until(() => OnBoard().Id == pike.Id, "wieder auf dem Brett");
        Hold(new ItemStack(ItemIds.Cheese, 1));
        a.UseBlock(board);
        Thread.Sleep(200);
        g.Pump();
        Assert.True(OnBoard().Id == pike.Id && a.Inventory[0].Count == 1, "Käse kommt nicht auf den Fisch");
        Hold(new ItemStack(ItemIds.FlintKnife, 1));
        a.UseBlock(board);
        g.Until(() => a.Inventory.CountOf(ItemIds.RawFillet) == FishItems.FilletsOf(pike) && a.Inventory.CountOf(ItemIds.FishBones) == 1 && OnBoard().IsEmpty, "Filets und Gräten");
        Assert.Equal(1, a.Inventory[0].Data, "das Messer nutzt sich ab");
        Assert.Equal(pike.Data, a.Inventory.Snapshot().First(s => s.Id == ItemIds.RawFillet).Data, "die Filets sind so alt wie der Fisch");

        // im Raster ebenso, die Gräten kommen dazu
        Hold(Fish(FishKind.Carp, FishItems.Huge, 50_000_000));
        server.SetSlotForTest("Anna", 1, new ItemStack(ItemIds.FlintKnife, 1));
        g.Until(() => a.Inventory[1].Id == ItemIds.FlintKnife, "Messer");
        a.FillRecipe(FishItems.Recipes().First(r => r.Inputs[0] == Fishes.ItemOf(FishKind.Carp)).Id);
        g.Until(() => a.GridRecipe?.Output.Count == 5, "der kapitale Karpfen zeigt fünf Filets");
        a.ClickSlot(Selfcraft.Core.Net.SlotArea.Output, 0, 2);
        g.Until(() => a.Inventory.CountOf(ItemIds.RawFillet) == 5 && a.Inventory.CountOf(ItemIds.FishBones) == 1, "fünf Filets und die Gräten");

        // vier Filets auf einmal in den Backofen
        Hold(new ItemStack(ItemIds.RawFillet, 6, 50_000_000));
        a.UseBlock(oven, sneak: true);
        g.Until(() => server.ContainerSlotsForTest(oven)![Baking.FirstSlot] is { Id: ItemIds.RawFillet, Count: Baking.FilletsPerSpot } && a.Inventory[0].Count == 2, "vier auf einem Backplatz");
        server.HeatOvenForTest(oven);
        g.Until(() => server.ContainerSlotsForTest(oven)![Baking.FirstSlot] is { Id: ItemIds.FriedFillet, Count: Baking.FilletsPerSpot }, "gebraten", 90000);
    }

    [Test]
    public static void EveryFishItemHasItsOwnShape()
    {
        var lengths = new Dictionary<FishKind, float>();
        foreach (ushort id in FishItems.Ids)
        {
            string name = ItemRegistry.Get(id).Name;
            var boxes = Models.ModernItem(id);
            Assert.True(boxes is { Count: >= 5 }, $"{name}: eigene Form aus mehreren Teilen");
            var mesh = new MeshData();
            Models.Emit(mesh, boxes, 0, 0, 0, 1, 0);
            var labels = Enumerable.Range(0, boxes.Count * 6).Select(q => $"#{q / 6}").ToList();
            var same = FlickerTests.Pairs(mesh, labels).ToList();
            Assert.True(same.Count == 0, $"{name}: {same.Count} flimmernde Flächen, etwa {same.FirstOrDefault()}");
            float thin = System.Math.Min(boxes.Max(b => b.Z1) - boxes.Min(b => b.Z0), boxes.Max(b => b.Y1) - boxes.Min(b => b.Y0));
            Assert.True(thin > 1, $"{name}: nicht flach ({thin:0.0})");
            var slim = boxes.Select((b, i) => (Index: i, Thin: System.Math.Min(b.X1 - b.X0, System.Math.Min(b.Y1 - b.Y0, b.Z1 - b.Z0)))).MinBy(b => b.Thin);
            Assert.True(slim.Thin > 0.4f, $"{name}: kein Teil dünner als ein Strich (Teil {slim.Index} von {boxes.Count}: {slim.Thin:0.00})");
            if (Fishes.OfItem(id) is { } fish) lengths[fish.Kind] = boxes.Max(b => b.X1) - boxes.Min(b => b.X0);
        }
        Assert.True(lengths[FishKind.Catfish] > lengths[FishKind.Carp] && lengths[FishKind.Carp] > lengths[FishKind.CaveFish], "große Arten sind auch in der Hand größer");

        // auf dem Brett in jeder Richtung, ohne Flimmern
        foreach (var fish in Fishes.All)
            for (int f = 0; f < 4; f++)
            {
                var slots = new ItemStack[Sandwiches.Slots];
                slots[0] = new ItemStack(fish.Item, 1);
                var boxes = Models.Shown(Facings.Make(BlockIds.BreadBoard, f), slots);
                Assert.True(boxes.Count >= 5 && boxes.Min(b => b.Y0) > 0.5f, $"{fish.Name} liegt auf dem Brett");
                var mesh = new MeshData();
                Models.Emit(mesh, boxes, 0, 0, 0, 1, 0);
                var same = FlickerTests.Pairs(mesh, Enumerable.Range(0, boxes.Count * 6).Select(q => $"#{q / 6}").ToList()).ToList();
                Assert.True(same.Count == 0, $"{fish.Name} auf dem Brett, Richtung {f}: {same.FirstOrDefault()}");
            }
    }

    /// <summary>
    /// Wer eine Art anhängt, muss sie überall eintragen: Zahlen, Gegenstand, Symbol, Zerlegen, Räuchern, Trocknen, Kampf an der Angel, Netz, Figur,
    /// Bild und Lexikon. Hier fällt auf, was fehlt.
    /// </summary>
    [Test]
    public static void EveryKindIsKnownEverywhere()
    {
        var kinds = Enum.GetValues<FishKind>();
        Assert.Equal(kinds.Length, Fishes.All.Length, "zu jeder Art eine Zeile");
        Assert.Equal(kinds.Length + 3, FishItems.Ids.Distinct().Count(), "jede Art, Filets und Gräten haben ein Symbol");
        var (icons, tiles, recipes) = (new HashSet<int>(), new HashSet<int>(), FishItems.Recipes().ToDictionary(r => r.Id));
        foreach (var kind in kinds)
        {
            var def = Fishes.Get(kind);
            Assert.True(def.Kind == kind && Fishes.OfItem(def.Item) == def, $"{kind}: Zeile und Gegenstand gehören zusammen");
            Assert.True(ItemIds.FishItemsFrom + (int)kind is < ItemIds.RawFillet, $"{kind}: vor den Filets");
            Assert.True(ItemRegistry.Get(def.Item).Name == def.Name && FishItems.Ids.Contains(def.Item) && icons.Add(Modern.IconTile(def.Item)), $"{kind}: eigenes Symbol");
            Assert.True(recipes.TryGetValue(FishItems.CutRecipe(kind), out var cut) && cut.Inputs.Contains(def.Item) && cut.Output.Id == ItemIds.RawFillet, $"{kind}: Rezept zum Zerlegen");
            Assert.True(Larder.JobFor(def.Item)?.Smoked == ItemIds.SmokedFish && Larder.DryJobFor(def.Item)?.Dried == ItemIds.DriedFish, $"{kind}: räuchern und trocknen");
            Assert.True(FightStyle.Of(kind) is not null, $"{kind}: kämpft an der Angel");
            foreach (var bait in Enum.GetValues<BaitKind>())
            {
                int look = Angling.LookOf(bait, kind, 1.2);
                Assert.True(Angling.BaitIn(look) == bait && Angling.CatchIn(look) is { } hooked && hooked.Kind == kind && System.Math.Abs(hooked.Size - 1.2) < 0.06, $"{kind} mit {bait} geht übers Netz");
            }
            Assert.True(Selfcraft.Core.Figures.FishFigures.Of(kind).Indices.Length > 0 && Models.ModernItem(def.Item) is { Count: > 0 } form && tiles.Add(form.Min(b => b.Tile)), $"{kind}: Figur und eigenes Bild");
            Assert.True(FishItems.Help(def.Item).Contains("Lebt in") && def.Likes.Length > 0 && def.Fillets > 0, $"{kind}: Hilfe, Köder, Filets");
        }
        Assert.True(Angling.CatchIn(Angling.LookOf(BaitKind.Worm, null, 1)) is null, "ohne Fisch hängt keiner daran");
    }

    [Test]
    public static void TheLexiconKnowsEveryFish()
    {
        var page = Lexicon.Find("guide:fische")!;
        var table = page.Parts.Single(p => p.Kind == PartKind.Table).Lines;
        Assert.Equal(Fishes.All.Length + 1, table.Count, "eine Zeile je Art");
        int columns = table[0].Split('|').Length;
        foreach (var (fish, row) in Fishes.All.Zip(table.Skip(1)))
            Assert.True(row.StartsWith(fish.Name + "|") && row.Split('|').Length == columns && row.Split('|').All(c => c.Length > 0), row);
        Assert.True(FishItems.Ids.All(id => FishItems.Help(id).Length > 20), "jeder Gegenstand hat einen Hilfetext");
    }
}
