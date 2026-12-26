using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Koch-Plan, Schritt 4: Pasteten und Rührkuchen vom Brett über den Ofen bis zum Stück.</summary>
public static class PieTests
{
    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    private static ItemStack PieOf(ushort id, bool lid, params ushort[] layers) => new(id, 1, 0, Pies.PieExtra(layers, lid));

    private static ItemStack CakeOf(ushort id, ushort a, ushort b) => new(id, 1, 0, Pies.CakeExtra(a, b));

    private static float Satiety(ItemStack s) => Cooking.NourishmentOf(s).Satiety;

    [Test]
    public static void RecipeShapesAndNumbers()
    {
        // Zahlen aus dem Entwurf, je Stück
        const ushort meat = ItemIds.RawMeat, berry = ItemIds.Berries, carrot = ItemIds.Carrot;
        var meatPie = PieOf(ItemIds.PieSlice, false, meat, meat, meat, meat);
        Assert.Equal(940f, Satiety(meatPie), "Fleischpastete");
        Assert.Equal(340f, Satiety(PieOf(ItemIds.PieSlice, false, berry, berry, berry, berry)), "Obstkuchen");
        var mixed = PieOf(ItemIds.PieSlice, false, meat, meat, carrot, carrot);
        Assert.Equal(670f, Satiety(mixed), "gemischt");
        Assert.Equal(720f, Satiety(PieOf(ItemIds.PieSlice, true, meat, meat, carrot, carrot)), "der Deckel bringt 50 je Stück");
        Assert.Equal(2, Cooking.NourishmentOf(meatPie).Groups.Count(g => g > 0), "Getreide und Eiweiß");
        Assert.True(Cooking.NourishmentOf(mixed).Groups[(int)FoodGroup.Vegetable] == 150 * Cooking.BalancedBonus, "ab drei Gruppen 10 % mehr");

        var cake = CakeOf(ItemIds.CakeSlice, berry, ItemIds.PineappleSlice);
        var c = Cooking.NourishmentOf(cake);
        Assert.Equal(267.5f, c.Satiety, "Rührkuchen");
        Assert.Equal(4, c.Groups.Count(g => g > 0), "vier Gruppen");

        // Namen
        Assert.Equal("Stück Fleischpastete", Pies.Name(meatPie), "nur Fleisch");
        Assert.Equal("Stück Fleischpastete mit Möhre", Pies.Name(mixed), "gemischt");
        Assert.Equal("Rohe Gemüsepastete mit Möhre und Zwiebel", Pies.Name(PieOf(ItemIds.RawPie, false, carrot, ItemIds.Onion, carrot, carrot)), "Gemüse");
        Assert.Equal("Obstkuchen mit Beeren", Pies.Name(PieOf(ItemIds.Pie, true, berry, berry, berry, berry)), "Obst");
        Assert.Equal("Käsekuchen", Pies.Name(PieOf(ItemIds.Pie, false, ItemIds.Quark, ItemIds.Quark, ItemIds.Cheese, ItemIds.Quark)), "Quark und Käse");
        Assert.Equal("Roher Rührkuchen mit Beeren und Ananas", Pies.Name(CakeOf(ItemIds.RawCake, berry, ItemIds.PineappleSlice)), "Kuchen");
        Assert.Equal("Pastete mit Möhre und Beeren", Pies.Name(PieOf(ItemIds.Pie, false, carrot, carrot, berry, berry)), "Gemüse und Obst");
        Assert.True(ItemRegistry.Describe(meatPie).StartsWith("Stück Fleischpastete (+940"), ItemRegistry.Describe(meatPie));
        Assert.True(ItemRegistry.Describe(PieOf(ItemIds.RawPie, false, meat, meat, meat, meat)) is var rawTip && rawTip.Contains("Stücke, je +") && !rawTip.Contains("backen"),
            "am Gegenstand stehen Werte, keine Anleitung");

        // jede Füllung ist mindestens so viel wert wie allein gegessen
        foreach (var d in ItemRegistry.All.Where(d => Pies.IsFilling(d.Id)))
            Assert.True(d.Food is null || Pies.Value(d.Id)!.Satiety >= d.Food.Satiety, $"{d.Name}: in der Pastete nicht weniger als allein");
        Assert.True(!Pies.IsFilling(ItemIds.Flour) && !Pies.IsFilling(ItemIds.Dough) && !Pies.IsFilling(ItemIds.Wheat), "kein Getreide als Füllung");

        // essbar sind nur die Stücke
        Assert.True(ItemRegistry.Get(ItemIds.PieSlice).Food is not null && ItemRegistry.Get(ItemIds.CakeSlice).Food is not null, "Stücke");
        foreach (ushort id in new[] { ItemIds.RawPie, ItemIds.Pie, ItemIds.RawCake, ItemIds.Cake })
            Assert.True(ItemRegistry.Get(id).Food is null && ItemRegistry.MaxStack(id) == 1 && Farming.IsPerishable(id), ItemRegistry.Get(id).Name);
        foreach (ushort id in new[] { ItemIds.RawPie, ItemIds.Pie, ItemIds.PieSlice, ItemIds.RawCake, ItemIds.Cake, ItemIds.CakeSlice })
            Assert.True(ItemCatalog.Listed.Any(d => d.Id == id), "im Nachschlagewerk: " + ItemRegistry.Get(id).Name);

        // Ofen: roh und gebacken dürfen auf den Backplatz
        Assert.True(Baking.Fits(ItemIds.RawPie) && Baking.Fits(ItemIds.RawCake) && Baking.Fits(ItemIds.Pie) && !Baking.Fits(ItemIds.PieSlice), "Backplatz");
        Assert.True(ContainerRules.Accepts(ContainerKind.Oven, 1, ItemIds.RawPie), "auf den Backplatz");
        foreach (var (raw, done) in new[] { (ItemIds.RawPie, ItemIds.Pie), (ItemIds.RawCake, ItemIds.Cake) })
            Assert.True(ItemCatalog.Processes().Any(p => p.Station == ContainerKind.Oven && p.Input == raw && p.Output == done), "Backweg im Buch");
        var half = Pies.WithStep(PieOf(ItemIds.RawPie, true, meat, meat, carrot, carrot), 31);
        Assert.True(Baking.Percent(half) == 49 && Pies.Name(half) == "Rohe Fleischpastete mit Möhre" && Pies.HasLid(half), "Fortschritt stört die Füllung nicht");

        // Brett: was darauf liegt
        var building = new ItemStack[Sandwiches.Slots];
        building[Pies.BaseSlot] = S(ItemIds.Dough, 2);
        building[1] = S(meat, 2);
        var (none, back) = Pies.Compose(building);
        Assert.True(none.IsEmpty && back.Count == 2 && back[0].Count == 2 && back[1].Count == 2, "halbfertig kommt alles einzeln zurück");
        for (int i = 1; i <= Pies.Layers; i++) building[i] = new ItemStack(meat, 2, 5000 + i);
        var (raw4, rest) = Pies.Compose(building);
        Assert.True(raw4.Id == ItemIds.RawPie && rest.Count == 0 && raw4.Data == 5001, "vier Schichten: rohe Pastete, so alt wie die älteste Zutat");

        var cut = new ItemStack[Sandwiches.Slots];
        cut[Pies.BaseSlot] = new ItemStack(ItemIds.PieSlice, Pies.Pieces, 7000, meatPie.Extra);
        Assert.True(Pies.Compose(cut).Food is { Id: ItemIds.Pie, Count: 1, Data: 7000 }, "unangeschnitten die ganze Pastete");
        cut[Pies.BaseSlot] = cut[Pies.BaseSlot] with { Count = 3 };
        Assert.True(Pies.Compose(cut).Food is { Id: ItemIds.PieSlice, Count: 3 }, "angeschnitten die Stücke");
        Assert.True(!meatPie.SameKind(mixed), "verschiedene Füllungen stapeln nicht zusammen");
    }

    /// <summary>Kacheln und Maße (Breite, Höhe, Tiefe in Pixeln) eines Körpers.</summary>
    private static (HashSet<int> Tiles, float W, float H, float D) Look(IReadOnlyList<ModelBox> body) =>
        ([.. body.Select(b => b.Tile), .. body.Where(b => b.TopTile >= 0).Select(b => b.TopTile)],
            body.Max(b => b.X1) - body.Min(b => b.X0), body.Max(b => b.Y1) - body.Min(b => b.Y0), body.Max(b => b.Z1) - body.Min(b => b.Z0));

    [Test]
    public static void InTheSlotAsOnTheBoard()
    {
        // im Fach stand einmal ein heller Kuchen mit Zuckerguss, auf dem Brett derselbe braun und ohne
        IReadOnlyList<ModelBox> OnBoard(params ItemStack[] parts)
        {
            var items = new ItemStack[Sandwiches.Slots];
            parts.CopyTo(items, 0);
            return Models.Shown(BlockIds.BreadBoard, items);
        }
        int berries = Pies.CakeExtra(ItemIds.Berries, ItemIds.Berries), filled = Pies.PieExtra([ItemIds.Berries, ItemIds.Berries, ItemIds.Berries, ItemIds.Berries], true);
        var layer = S(ItemIds.Berries, Pies.PerLayer);
        foreach (var (held, laid) in new (ushort, IReadOnlyList<ModelBox>)[]
                 {
                     (ItemIds.Cake, OnBoard(new ItemStack(ItemIds.CakeSlice, Pies.Pieces, 0, berries))), (ItemIds.CakeSlice, OnBoard(new ItemStack(ItemIds.CakeSlice, 1, 0, berries))),
                     (ItemIds.RawCake, OnBoard(new ItemStack(ItemIds.RawCake, 1, 0, berries))),
                     (ItemIds.Pie, OnBoard(new ItemStack(ItemIds.PieSlice, Pies.Pieces, 0, filled))), (ItemIds.PieSlice, OnBoard(new ItemStack(ItemIds.PieSlice, 1, 0, filled))),
                     (ItemIds.RawPie, OnBoard(S(ItemIds.Dough, Pies.BaseDough + 1), layer, layer, layer, layer)),
                 })
        {
            string name = ItemRegistry.Get(held).Name;
            var hand = Look(Models.ItemForm(held)!);
            var board = Look(laid);
            Assert.True(hand.Tiles.SetEquals(board.Tiles), $"{name}: dieselben Oberflächen wie auf dem Brett");
            Assert.True(MathF.Abs(hand.W / hand.H - board.W / board.H) < 0.01f && MathF.Abs(hand.D / hand.H - board.D / board.H) < 0.01f, $"{name}: dieselbe Gestalt wie auf dem Brett");
        }

        // roh ist auf dem Brett auch der Deckel der Pastete noch blass
        var open = Look(OnBoard(S(ItemIds.Dough, Pies.BaseDough))).Tiles;
        var closed = Look(OnBoard(S(ItemIds.Dough, Pies.BaseDough + 1))).Tiles;
        Assert.True(closed.Except(open).SequenceEqual([FoodParts.Tile(FoodParts.PieRaw)]), "der rohe Deckel ist aus rohem Teig");
        Assert.True(Look(OnBoard(new ItemStack(ItemIds.PieSlice, Pies.Pieces, 0, Pies.PieExtra([ItemIds.Berries], true)))).Tiles.Contains(BlockRegistry.TilePieTop), "gebacken ist er goldbraun");
    }

    [Test]
    public static void FromTheBoardThroughTheOvenToSlices()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            var boardSaved = default(BlockPos);
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                var feet = a.StartPosition.ToBlockPos();
                Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
                var board = boardSaved = feet.Offset(2, 0, 0);
                var oven = feet.Offset(-2, 0, 0);
                server.SetBlocks((board.Offset(0, -1, 0), BlockIds.Stone), (board, BlockIds.BreadBoard),
                    (oven.Offset(0, -1, 0), BlockIds.Stone), (oven, BlockIds.ClayOven));
                Assert.Eventually(() => a.World.GetBlock(board) == BlockIds.BreadBoard && a.World.GetBlock(oven) == BlockIds.ClayOven, Pump, "aufgestellt");

                int clicks = 0;
                void Hold(ItemStack stack)
                {
                    server.ClearInventoryForTest("Anna");
                    if (!stack.IsEmpty) server.SetSlotForTest("Anna", 0, stack);
                    a.SelectSlot(0);
                    Assert.Eventually(() => a.Inventory[0].Id == stack.Id && a.Inventory[0].Count == stack.Count, Pump, "in der Hand");
                }
                void Click()
                {
                    a.UseBlock(board);
                    string mark = $"Klick {++clicks}";
                    bool heard = false;
                    a.SendChat(mark); // kommt erst zurück, wenn der Server den Klick davor bearbeitet hat
                    Assert.Eventually(() => heard, () => a.Poll(e => heard |= e is ClientEvent.Chat c && c.Text.Contains(mark)), "der Server hat den Klick bearbeitet");
                    Thread.Sleep(100); // was er auslöst, geht mit dem nächsten Takt hinaus
                    Pump();
                }
                ItemStack[] On() => server.ContainerSlotsForTest(board)!;
                ItemStack[] Baked() => server.ContainerSlotsForTest(oven)!;
                ItemStack Took(ushort id)
                {
                    Assert.Eventually(() => a.Inventory.CountOf(id) >= 1, Pump, "genommen: " + ItemRegistry.Get(id).Name);
                    return a.Inventory.Snapshot().First(x => x.Id == id);
                }
                void Left(int count, string what) => Assert.Eventually(() => a.Inventory[0].Count == count, Pump, what);

                // ein Teig reicht nicht, zwei werden der Boden
                Hold(S(ItemIds.Dough));
                Click();
                Assert.True(On()[Pies.BaseSlot].IsEmpty && a.Inventory[0].Count == 1, "zwei Teig braucht der Boden");
                Hold(S(ItemIds.Dough, 3));
                Click();
                Left(1, "zwei Teig genommen");
                Assert.True(On()[Pies.BaseSlot] is { Id: ItemIds.Dough, Count: 2 }, "Teigboden");
                Click();
                Assert.Equal(1, a.Inventory[0].Count, "der Deckel kommt erst nach vier Schichten");

                // Schichten zu je zwei Stück
                Hold(S(ItemIds.RawMeat));
                Click();
                Assert.Equal(1, a.Inventory[0].Count, "eine Schicht braucht zwei");
                Hold(S(ItemIds.RawMeat, 5));
                Click();
                Click();
                Left(1, "zwei Schichten Fleisch");
                Hold(S(ItemIds.Flour, 4));
                Click();
                Assert.Equal(4, a.Inventory[0].Count, "Mehl ist keine Füllung");
                Hold(S(ItemIds.Carrot, 6));
                Click();
                Click();
                Left(2, "zwei Schichten Möhre");
                Click();
                Assert.Equal(2, a.Inventory[0].Count, "eine fünfte Schicht passt nicht");
                Hold(S(ItemIds.Dough, 2));
                Click();
                Left(1, "Deckel drauf");
                Click();
                Assert.Equal(1, a.Inventory[0].Count, "nur ein Deckel");
                Hold(default);
                Click();
                var raw = Took(ItemIds.RawPie);
                Assert.True(On().All(x => x.IsEmpty) && Pies.HasLid(raw) && Pies.Name(raw) == "Rohe Fleischpastete mit Möhre", Pies.Name(raw));

                // Rührkuchen: Mehl, Ei, zweimal Obst, zuletzt Milch
                Hold(S(ItemIds.Flour, 3));
                Click();
                Left(1, "zwei Mehl");
                Hold(Barrels.Bucket(ItemIds.MilkLiquid, 3));
                Click();
                Assert.Equal(3, Barrels.LitersIn(a.Inventory[0]), "die Milch kommt zuletzt"); // Data trägt neben den Litern auch die Haltbarkeit
                Hold(S(ItemIds.Egg, 2));
                Click();
                Left(1, "ein Ei");
                Click();
                Assert.Equal(1, a.Inventory[0].Count, "ein Ei reicht");
                Hold(S(ItemIds.Berries, 3));
                Click();
                Click();
                Left(1, "zweimal Obst");
                Click();
                Assert.Equal(1, a.Inventory[0].Count, "mehr Obst passt nicht");
                Hold(Barrels.Bucket(ItemIds.MilkLiquid, 3));
                Click();
                Assert.Eventually(() => a.Inventory[0].Id == ItemIds.BucketMilk && Barrels.LitersIn(a.Inventory[0]) == 2, Pump, "ein Liter Milch weniger");
                Assert.Eventually(() => On()[Pies.BaseSlot].Id == ItemIds.RawCake && On().Skip(1).All(x => x.IsEmpty), Pump, "Kuchenteig");
                Hold(default);
                Click();
                var batter = Took(ItemIds.RawCake);

                // beides von außen in den heißen Ofen
                Hold(raw);
                a.UseBlock(oven, sneak: true);
                Assert.Eventually(() => Baked()[Baking.FirstSlot].Id == ItemIds.RawPie, Pump, "Pastete im Ofen");
                Hold(batter);
                a.UseBlock(oven, sneak: true);
                Assert.Eventually(() => Baked()[Baking.FirstSlot + 1].Id == ItemIds.RawCake, Pump, "Kuchen im Ofen");
                server.HeatOvenForTest(oven);
                Assert.Eventually(() => Pies.Step(Baked()[Baking.FirstSlot]) > 5, Pump, "es backt", 30000);
                Assert.True(a.Displays.TryGetValue(oven, out var inside) && inside[0].Id == ItemIds.RawPie, "roh im Ofen zu sehen");
                Assert.Eventually(() => Baked()[Baking.FirstSlot].Id == ItemIds.Pie && Baked()[Baking.FirstSlot + 1].Id == ItemIds.Cake, Pump, "gebacken", 90000);
                var pie = Baked()[Baking.FirstSlot];
                var cake = Baked()[Baking.FirstSlot + 1];
                Assert.True(pie.Extra == Pies.Content(raw) && cake.Extra == batter.Extra, "die Füllung bleibt, der Fortschritt ist weg");

                // aufs Brett: unangeschnitten kommt die ganze Pastete wieder, mit dem Messer Stück für Stück
                Hold(pie);
                Click();
                Assert.Eventually(() => On()[Pies.BaseSlot] is { Id: ItemIds.PieSlice, Count: Pies.Pieces }, Pump, "vier Viertel auf dem Brett");
                Hold(default);
                Click();
                Assert.Equal(pie.Extra, Took(ItemIds.Pie).Extra, "dieselbe Pastete");
                Hold(pie);
                Click();
                Hold(S(ItemIds.Cheese));
                Click();
                Assert.Equal(1, a.Inventory[0].Count, "auf die Pastete kommt kein Belag");
                Hold(S(ItemIds.FlintKnife));
                Click();
                var slice = Took(ItemIds.PieSlice);
                Assert.True(slice.Count == 1 && a.Inventory[0].Data == 1, "ein Stück, das Messer nutzt sich ab");
                Assert.True(On()[Pies.BaseSlot].Count == 3, "drei bleiben");
                Assert.Equal("Stück Fleischpastete mit Möhre", Pies.Name(slice), "Name des Stücks");
                Click();
                Click();
                Click();
                Assert.Eventually(() => a.Inventory.CountOf(ItemIds.PieSlice) == 4 && On().All(x => x.IsEmpty), Pump, "alle vier geschnitten");

                // essen: 720 Sättigung aus drei Gruppen
                a.SendChat("/satt 300");
                Assert.Eventually(() => a.Stats!.Satiety < 301, Pump, "hungrig");
                float grain = a.Stats!.Nutrients[(int)FoodGroup.Grain], vegetable = a.Stats.Nutrients[(int)FoodGroup.Vegetable];
                a.SelectSlot(Array.FindIndex(a.Inventory.Snapshot(), x => x.Id == ItemIds.PieSlice));
                a.Eat();
                Assert.Eventually(() => a.Stats!.Satiety > 960, Pump, "gegessen: 720 Sättigung");
                Assert.True(a.Stats!.Nutrients[(int)FoodGroup.Grain] > grain && a.Stats.Nutrients[(int)FoodGroup.Vegetable] > vegetable, "Getreide und Gemüse");
                a.SelectSlot(0);

                // eine halb belegte Pastete bleibt nach dem Neustart auf dem Brett
                Hold(S(ItemIds.Dough, 2));
                Click();
                Hold(S(ItemIds.Berries, 2));
                Click();
                Assert.Eventually(() => On()[Pies.FirstLayer].Id == ItemIds.Berries, Pump, "eine Schicht Beeren");
            }

            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                Assert.Eventually(() => a.World.HasChunk(boardSaved.Chunk) && a.World.GetBlock(boardSaved) == BlockIds.BreadBoard, Pump, "Brett steht noch");
                Assert.Eventually(() => a.Displays.TryGetValue(boardSaved, out var shown) && shown[Pies.BaseSlot] is { Id: ItemIds.Dough, Count: 2 }
                                        && shown[Pies.FirstLayer].Id == ItemIds.Berries, Pump, "Teig und Beeren liegen sichtbar darauf");
                server.ClearInventoryForTest("Anna");
                a.RequestBreak(boardSaved);
                Assert.Eventually(() => a.World.GetBlock(boardSaved) == BlockIds.Air, Pump, "abgebaut");
                Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Dough) == 2
                                        || a.Entities.Values.Any(e => e.Kind == EntityKind.Item && e.ItemId == ItemIds.Dough), Pump, "der Teig fällt heraus");
            }
        }
        finally { Directory.Delete(dir, true); }
    }
}
