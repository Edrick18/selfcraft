using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Koch-Plan, Schritt 3: Brotbrett, belegte Brote, Sandwiches und Eintopf mit Brot.</summary>
public static class BoardTests
{
    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    private static ushort Egg => Cooking.BowlMeal(MealKind.ScrambledEggs);

    /// <summary>Ein Brett, wie es der Server hält: Scheibe, Beläge und (mit Deckel) die zweite Scheibe.</summary>
    private static ItemStack[] BoardOf(bool lid, params ItemStack[] toppings)
    {
        var slots = new ItemStack[Sandwiches.Slots];
        slots[Sandwiches.BaseSlot] = S(ItemIds.BreadSlice);
        for (int i = 0; i < toppings.Length; i++) slots[Sandwiches.FirstTopping + i] = toppings[i];
        if (lid) slots[Sandwiches.TopSlot] = S(ItemIds.BreadSlice);
        return slots;
    }

    private static ItemStack Made(bool lid, params ushort[] toppings) => Sandwiches.Compose(BoardOf(lid, toppings.Select(t => S(t)).ToArray())).Food;

    [Test]
    public static void RecipeShapesAndNumbers()
    {
        for (int f = 0; f < 4; f++)
        {
            ushort id = Facings.Make(BlockIds.BreadBoard, f);
            Assert.True(Facings.Base(id) == BlockIds.BreadBoard && Facings.Of(id) == f && ContainerRules.KindOf(id) == ContainerKind.BreadBoard, $"Richtung {f}");
            Assert.True(Models.Block(id) is { Count: > 1 }, "Modell");
            Assert.Equal(BlockIds.BreadBoard, BlockRegistry.Get(id).Drop, "abgebaut wieder das Brett");
        }
        var build = Recipes.All.Single(r => r.Output.Id == BlockIds.BreadBoard);
        Assert.True(build.Inputs is [Recipes.AnyBoard, Recipes.AnyBoard], "zwei Bretter");
        Assert.True(ItemCatalog.Listed.Any(d => d.Id == BlockIds.BreadBoard), "im Nachschlagewerk");

        var toppings = ItemRegistry.All.Where(d => Sandwiches.IsTopping(d.Id)).ToList();
        // alle Beeren sehen auf dem Brot gleich aus, die Speisen der zweiten Reihe wie ihre Verwandten, Kräuterbraten wie Braten
        var others = toppings.Where(d => (!BerryItems.IsBerry(d.Id) || d.Id == ItemIds.Berries) && !FareItems.Ids.Contains(d.Id) && MeadowItems.PlainOf(d.Id) == 0).ToList();
        Assert.True(others.Count >= Sandwiches.ToppingCount && others.Select(d => Sandwiches.ToppingTile(d.Id)).Where(t => t >= 0).Distinct().Count() == others.Count, "für jeden Belag eine eigene Kachel");
        Assert.True(BerryItems.Berries.All(id => Sandwiches.ToppingTile(id) == Sandwiches.ToppingTile(ItemIds.Berries)), "jede Beere liegt wie Beeren darauf");
        foreach (var d in toppings)
            Assert.True(d.Food is not null && Sandwiches.Value(d.Id)!.Satiety >= d.Food.Satiety, $"{d.Name}: auf dem Brot nicht weniger als allein");
        Assert.True(!Sandwiches.IsTopping(ItemIds.RawMeat) && !Sandwiches.IsTopping(ItemIds.Egg) && !Sandwiches.IsTopping(ItemIds.Flour), "nichts Rohes");

        // Zahlen aus dem Entwurf
        var club = Made(true, ItemIds.CookedMeat, ItemIds.Cheese, ItemIds.Carrot);
        var n = Cooking.NourishmentOf(club);
        Assert.Equal(820f, n.Satiety, "Fleisch-Käse-Sandwich");
        Assert.Equal(4, n.Groups.Count(g => g > 0), "vier Gruppen");
        Assert.True(n.Groups[(int)FoodGroup.Protein] == 280, "kein Zuschlag für viele Gruppen (Vintage Story)");
        Assert.Equal("Fleisch-Käse-Sandwich mit Möhre", Sandwiches.Name(club), "Name");

        var cheese = Made(false, ItemIds.Cheese);
        Assert.True(cheese.Id == ItemIds.OpenBread && Cooking.NourishmentOf(cheese).Satiety == 315 && Sandwiches.Name(cheese) == "Käsebrot", "Käsebrot 315");
        Assert.Equal(990f, Cooking.NourishmentOf(Made(true, ItemIds.CookedMeat, ItemIds.CookedMeat, ItemIds.CookedMeat)).Satiety, "höchstens 990");
        Assert.Equal("Sandwich mit Braten und Zwiebel", Sandwiches.Name(Made(true, ItemIds.CookedMeat, ItemIds.Onion, ItemIds.Onion)), "Doppeltes nur einmal genannt");

        // Rührei aus der Schüssel: seine Zutaten zählen
        var scrambled = new ItemStack(Egg, 1, 0, Cooking.Mix([ItemIds.Egg, ItemIds.Egg, ItemIds.Cheese]));
        var eggs = Sandwiches.Compose(BoardOf(true, scrambled)).Food;
        Assert.Equal(150f + 200 + 200 + 360, Cooking.NourishmentOf(eggs).Satiety, "Rührei-Sandwich");
        Assert.Equal("Rührei-Sandwich mit Käse", Sandwiches.Name(eggs), "Name");
        Assert.True(ItemRegistry.Describe(eggs).StartsWith("Rührei-Sandwich mit Käse (+910"), "Beschreibung im Inventar");

        // Schüssel mit Eintopf und Brot
        var stew = new ItemStack(Cooking.BowlMeal(MealKind.MeatStew), 1, 0, Cooking.Mix([ItemIds.RawMeat, ItemIds.RawMeat, ItemIds.Carrot]));
        var withBread = stew with { Extra = stew.Extra | Sandwiches.BreadFlag };
        Assert.Equal(Cooking.NourishmentOf(stew).Satiety + Baking.SliceSatiety, Cooking.NourishmentOf(withBread).Satiety, "Eintopf plus 75");
        Assert.True(Cooking.DishName(withBread).EndsWith("und Brot"), Cooking.DishName(withBread));
        var old = new ItemStack(Cooking.BowlMeal(MealKind.MeatStew), 1, 0, Sandwiches.BreadFlag);
        Assert.Equal(725f, Cooking.NourishmentOf(old).Satiety, "auch ein Eintopf ohne Zutatenliste");

        // was nicht dazugehört, kommt einzeln zurück; die Schüssel ist schon beim Spieler
        var (plain, rest) = Sandwiches.Compose(BoardOf(false, S(ItemIds.Rot), S(ItemIds.Bowl)));
        Assert.True(plain.Id == ItemIds.BreadSlice && rest is [{ Id: ItemIds.Rot }], "nichts drauf außer Verdorbenem: die Scheibe zurück");
        var (none, spoiled) = Sandwiches.Compose([S(ItemIds.Rot), S(ItemIds.Cheese), default, default, default]);
        Assert.True(none.IsEmpty && spoiled.Count == 2, "ohne Brot unten kommt alles einzeln");

        // das Ältere bestimmt die Frische
        var dated = BoardOf(true, new ItemStack(ItemIds.Cheese, 1, 5000));
        dated[Sandwiches.BaseSlot] = new ItemStack(ItemIds.BreadSlice, 1, 3000);
        Assert.Equal(3000, Sandwiches.Compose(dated).Food.Data, "verdirbt wie die älteste Zutat");
        Assert.True(Farming.IsPerishable(ItemIds.Sandwich) && Farming.IsPerishable(ItemIds.OpenBread), "belegte Brote verderben");
    }

    [Test]
    public static void LayersOnTheBoardOverServerAndClient()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            var feetSaved = default(BlockPos);
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                var feet = feetSaved = a.StartPosition.ToBlockPos();
                Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
                var board = feet.Offset(2, 0, 0);
                server.SetBlocks((board.Offset(0, -1, 0), BlockIds.Stone), (board, BlockIds.BreadBoard));
                Assert.Eventually(() => a.World.GetBlock(board) == BlockIds.BreadBoard, Pump, "Brett steht");

                int clicks = 0;
                void Hold(ItemStack stack)
                {
                    server.ClearInventoryForTest("Anna");
                    if (!stack.IsEmpty) server.SetSlotForTest("Anna", 0, stack);
                    a.SelectSlot(0);
                    Assert.Eventually(() => a.Inventory[0].Id == stack.Id && a.Inventory[0].Count == stack.Count, Pump, "in der Hand");
                }
                // ein Klick und warten, bis der Server ihn verarbeitet hat (die Antwort auf den Klick kommt vor der auf die Prüfung)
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
                ItemStack Took(ushort id)
                {
                    Assert.Eventually(() => a.Inventory.CountOf(id) == 1, Pump, "genommen: " + ItemRegistry.Get(id).Name);
                    return a.Inventory.Snapshot().First(x => x.Id == id);
                }

                // Belag ohne Brot geht nicht
                Hold(S(ItemIds.Cheese, 2));
                Click();
                Assert.Equal(2, a.Inventory[0].Count, "erst die Scheibe");

                // Scheibe, Belag, Belag, Belag; der vierte bleibt in der Hand, die zweite Scheibe macht das Sandwich zu
                Hold(S(ItemIds.BreadSlice, 3));
                Click();
                Assert.Eventually(() => On()[Sandwiches.BaseSlot].Id == ItemIds.BreadSlice && a.Inventory[0].Count == 2, Pump, "eine Scheibe liegt");
                Click();
                Assert.Equal(2, a.Inventory[0].Count, "zwei Scheiben ohne Belag gibt es nicht");
                foreach (ushort id in new[] { ItemIds.CookedMeat, ItemIds.Cheese, ItemIds.Carrot })
                {
                    Hold(S(id, 2));
                    Click();
                    Assert.Eventually(() => a.Inventory[0].Count == 1, Pump, ItemRegistry.Get(id).Name + " aufgelegt");
                }
                Hold(S(ItemIds.Onion, 1));
                Click();
                Assert.Equal(1, a.Inventory[0].Count, "höchstens drei Beläge");
                Hold(S(ItemIds.FlintKnife, 1));
                Click();
                Assert.True(On()[Sandwiches.TopSlot].IsEmpty, "mit Werkzeug passiert nichts");
                Hold(S(ItemIds.BreadSlice, 1));
                Click();
                Assert.Eventually(() => On()[Sandwiches.TopSlot].Id == ItemIds.BreadSlice, Pump, "Deckel drauf");
                Assert.True(a.Container is null, "das Brett hat kein Fenster");
                Hold(default);
                Click();
                var club = Took(ItemIds.Sandwich);
                Assert.Equal("Fleisch-Käse-Sandwich mit Möhre", Sandwiches.Name(club), "das Sandwich");
                Assert.True(On().All(x => x.IsEmpty), "Brett leer");

                // Rührei aus der Schüssel: die Schüssel kommt zurück
                Hold(S(ItemIds.BreadSlice));
                Click();
                Hold(new ItemStack(Egg, 1, 0, Cooking.Mix([ItemIds.Egg, ItemIds.Egg])));
                Click();
                Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Bowl) == 1, Pump, "leere Schüssel zurück");
                Hold(S(ItemIds.Cheese));
                Click();
                Assert.Equal(1, a.Inventory[0].Count, "das Rührei füllt das Brot allein");
                Hold(default);
                Click();
                Assert.Equal("Rührei-Brot", Sandwiches.Name(Took(ItemIds.OpenBread)), "offen mit Rührei");
                Assert.Equal(0, a.Inventory.CountOf(ItemIds.Bowl), "keine zweite Schüssel");

                // Eintopf mit Brot: die Scheibe wandert zur Schüssel
                Hold(S(ItemIds.BreadSlice));
                Click();
                var stew = Cooking.BowlMeal(MealKind.VegetableStew);
                Hold(new ItemStack(stew, 1, 0, Cooking.Mix([ItemIds.Carrot, ItemIds.Onion])));
                Click();
                Assert.Eventually(() => (a.Inventory[0].Extra & Sandwiches.BreadFlag) != 0 && On().All(x => x.IsEmpty), Pump, "Eintopf mit Brot");
                Assert.Equal(375f, Cooking.NourishmentOf(a.Inventory[0]).Satiety, "150 + 150 + 75");

                // Abbauen: was darauf liegt, fällt als fertiges Brot herunter; Brett bleibt nach dem Neustart belegt
                Hold(S(ItemIds.BreadSlice));
                Click();
                Hold(S(ItemIds.Cheese));
                Click();
                Assert.Eventually(() => On()[Sandwiches.FirstTopping].Id == ItemIds.Cheese, Pump, "Käsebrot liegt");
            }

            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                var board = feetSaved.Offset(2, 0, 0);
                Assert.Eventually(() => a.World.HasChunk(board.Chunk) && a.World.GetBlock(board) == BlockIds.BreadBoard, Pump, "Brett steht noch");
                Assert.Eventually(() => a.Displays.TryGetValue(board, out var shown) && shown[Sandwiches.FirstTopping].Id == ItemIds.Cheese, Pump,
                    "der Käse liegt sichtbar darauf");
                server.ClearInventoryForTest("Anna");
                a.RequestBreak(board);
                Assert.Eventually(() => a.World.GetBlock(board) == BlockIds.Air, Pump, "abgebaut");
                Assert.Eventually(() => a.Inventory.CountOf(ItemIds.OpenBread) == 1
                                        || a.Entities.Values.Any(e => e.Kind == EntityKind.Item && e.ItemId == ItemIds.OpenBread), Pump, "das Käsebrot fällt heraus");
            }
        }
        finally { Directory.Delete(dir, true); }
    }
}
