using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Suppe aus Wasser und Gemüse, Marmelade aus Honig und Obst, der Rest in der Schüssel und der Steintopf, der Mahlzeiten aufhebt.</summary>
public static class MealTests
{
    private static ItemStack S(ushort id, int count = 1, int data = 0) => new(id, count, data);
    private static ItemStack Water(int liters = 10) => Barrels.Bucket(ItemIds.WaterLiquid, liters);
    private static ItemStack Honey(int liters = 10) => Barrels.Bucket(ItemIds.HoneyLiquid, liters);
    private static Cooking.PotResult Cook(params ItemStack[] slots) => Cooking.Evaluate(slots);
    private static bool Near(double a, double b, double by = 0.6) => System.Math.Abs(a - b) <= by;

    // ---------------- Suppe und Marmelade ----------------

    [Test]
    public static void SoupNeedsWaterAndVegetablesAndTakesOneFieldOfProtein()
    {
        var plain = Cook(S(ItemIds.Carrot, 3), Water());
        Assert.True(plain.Meal == MealKind.Soup && plain.Servings == 3, $"Wasser und ein Feld Gemüse ({plain.Problem})");
        var bowl = new ItemStack(Cooking.BowlMeal(MealKind.Soup), 1, 0, plain.Mix);
        Assert.Equal("Suppe mit Möhre", Cooking.DishName(bowl), "Name");
        Assert.True(Near(Cooking.NourishmentOf(bowl).Satiety, 150), "nährt wie seine Zutaten, das Wasser nicht");
        foreach (ushort protein in new[] { ItemIds.RawMeat, ItemIds.RawPoultry, ItemIds.RawFillet, ItemIds.Egg, ItemIds.CuredMeat })
            Assert.True(Cook(S(protein, 2), S(ItemIds.Onion, 2), Water(), S(ItemIds.Cabbage, 2)) is { Meal: MealKind.Soup, Servings: 2 }, $"mit {ItemRegistry.Get(protein).Name}");
        Assert.True(Cook(S(ItemIds.Carrot), S(ItemIds.Onion), S(ItemIds.Turnip), Water(1)) is { Meal: MealKind.Soup, Servings: 1 }, "drei Felder Gemüse, ein Liter");

        string Problem(params ItemStack[] slots) => Cook(slots) is { Meal: null } r ? r.Problem : "gekocht";
        Assert.True(Problem(Water()) is var alone && alone.Contains("Gemüse") && alone.Contains("Heilkräuter"), "Wasser allein: für Suppe oder Tee");
        Assert.True(Problem(S(ItemIds.RawMeat, 2), Water()).Contains("fehlt Gemüse"), "Fleisch und Wasser reichen nicht");
        Assert.True(Problem(S(ItemIds.RawMeat), S(ItemIds.Egg), S(ItemIds.Carrot), Water()).Contains("nur ein Feld"), "Fleisch und Ei sind eines zu viel");
        Assert.True(Problem(S(ItemIds.Wheat), S(ItemIds.Carrot), Water()).Contains("nur Gemüse"), "kein Getreide in der Suppe");
        Assert.True(Problem(S(ItemIds.Carrot), Water(), Water()).Contains("Nur ein Eimer"), "ein Eimer genügt");
        Assert.True(Problem(S(ItemIds.Carrot, 4), Water(3)).Contains("4 l Wasser"), "je Portion ein Liter");
        Assert.True(Problem(S(ItemIds.Carrot, 2), Larder.SeaBucket(10)).Contains("salzig"), "Meerwasser taugt nicht");
        Assert.True(Problem(S(ItemIds.HerbYarrow, 2), Larder.SeaBucket(10)).Contains("salzig"), "auch nicht für Tee");
        Assert.True(Problem(S(ItemIds.Carrot, 2)).Contains("Eimer Wasser"), "ein Feld Gemüse allein: der Topf sagt, was fehlt");
        Assert.True(Cook(S(ItemIds.HerbYarrow, 2), Water()) is { Meal: MealKind.HerbTea }, "mit Heilkräutern bleibt es Tee");
        Assert.True(Cook(S(ItemIds.Carrot), S(ItemIds.Onion)) is { Meal: MealKind.VegetableStew }, "ohne Wasser bleibt es Eintopf");
    }

    [Test]
    public static void JamNeedsHoneyAndTwoFieldsOfFruitAndKeepsForWeeks()
    {
        var jam = Cook(S(ItemIds.Berries, 5), S(ItemIds.Grapes, 5), Honey(3));
        Assert.True(jam.Meal == MealKind.Jam && jam.Servings == 5, $"Beeren, Trauben, Honig ({jam.Problem})");
        Assert.Equal(2, Cooking.LitersFor(ItemIds.BucketHoney, 5), "0,4 Liter Honig je Portion Marmelade, aufgerundet");
        Assert.Equal(1, Cooking.LitersFor(ItemIds.BucketHoney, 5, jam: false), "0,2 Liter obendrauf");
        Assert.Equal(5, Cooking.LitersFor(ItemIds.BucketWater, 5), "Wasser: ein Liter je Portion");
        var bowl = new ItemStack(Cooking.BowlMeal(MealKind.Jam), 1, 0, jam.Mix);
        Assert.Equal("Marmelade aus Beeren und Trauben", Cooking.DishName(bowl), "der Honig steht nicht im Namen");
        var n = Cooking.NourishmentOf(bowl);
        Assert.True(Near(n.Satiety, 400) && Near(n.Groups[(int)FoodGroup.Fruit], 400), $"zweimal Obst und Honig ({n.Satiety})");
        Assert.Equal((1080 + 180) / 24.0, Cooking.ShelfLifeDays(MealKind.Jam), "Marmelade: 1080 und 180 Stunden wie in Vintage Story");
        Assert.True(Cooking.ShelfLifeDays(MealKind.Soup) == Cooking.ShelfLifeDays(MealKind.MeatStew), "Suppe wie Eintopf");

        string Problem(params ItemStack[] slots) => Cook(slots) is { Meal: null } r ? r.Problem : "gekocht";
        Assert.True(Problem(Honey()).Contains("fehlt Obst"), "Honig allein");
        Assert.True(Problem(S(ItemIds.Berries), Honey()).Contains("zwei Felder"), "ein Feld Obst ist zu wenig");
        Assert.True(Problem(S(ItemIds.Berries), S(ItemIds.Berries)).Contains("Honig"), "Obst allein: es fehlt der Honig");
        Assert.True(Problem(S(ItemIds.Berries, 5), S(ItemIds.Berries, 5), Honey(1)).Contains("2 l Honig"), "zu wenig Honig");
        Assert.True(Problem(S(ItemIds.Berries), S(ItemIds.Berries), S(ItemIds.Carrot), Honey()).Contains("nur Obst"), "Möhren gehören nicht hinein");
        Assert.True(Problem(S(ItemIds.Carrot), Honey(), Water()) != "gekocht", "kein Honig in die Suppe");
        Assert.Equal(MealKind.Compote, Cook(S(ItemIds.Berries), Honey(), Water()).Meal, "Obst, Honig und Wasser sind Kompott (Paket Pantry)");
        // Vintage Story: Honig obendrauf auf Brei und Fleischeintopf, im Namen genannt und halb so viel wie in der Marmelade
        var sweet = Cook(S(ItemIds.Wheat, 2), S(ItemIds.Wheat, 2), Honey());
        Assert.True(sweet.Meal == MealKind.Porridge, $"Brei mit Honig ({sweet.Problem})");
        var porridge = new ItemStack(Cooking.BowlMeal(MealKind.Porridge), 1, 0, sweet.Mix);
        Assert.True(Cooking.HasHoney(porridge) && Cooking.DishName(porridge).EndsWith("und Honig") && Near(Cooking.NourishmentOf(porridge).Groups[(int)FoodGroup.Fruit], Cooking.HoneySatiety / 2),
            Cooking.DishName(porridge) + " " + Cooking.NourishmentOf(porridge).Satiety);
        Assert.True(Cook(S(ItemIds.RawMeat), S(ItemIds.RawMeat), S(ItemIds.Grapes), Honey()) is { Meal: MealKind.MeatStew }, "Fleischeintopf mit Obst und Honig");
        Assert.True(Problem(S(ItemIds.RawMeat), S(ItemIds.RawMeat), S(ItemIds.Wheat)) != "gekocht", "kein Getreide in den Fleischeintopf");
        Assert.True(Problem(S(ItemIds.Carrot), S(ItemIds.Carrot), S(ItemIds.Egg)) != "gekocht", "Gemüseeintopf nur aus Gemüse");
        Assert.True(Cook(S(ItemIds.Egg), S(ItemIds.Egg), S(ItemIds.Cheese)) is { Meal: MealKind.ScrambledEggs }, "Rührei mit Käse");
        Assert.True(Problem(S(ItemIds.Egg), S(ItemIds.Egg), S(ItemIds.RawMeat)) != "gekocht", "Rührei ohne Fleisch");
        Assert.True(!Cooking.IsIngredient(ItemIds.BucketMilk), "Milch kommt nicht in den Topf");
        Assert.Equal(1, ContainerRules.SlotLimit(ContainerKind.Campfire, ItemIds.BucketHoney, Casting.ContentFirst), "Honigeimer stapeln sich nicht");
        Assert.True(Cook(S(ItemIds.Wheat, 2), S(ItemIds.Wheat, 2), S(ItemIds.Grapes, 2)) is { Meal: MealKind.Porridge }, "Trauben gehen auch in den Brei");
    }

    /// <summary>
    /// Jede Nummer der Vorratsliste steckt in Spielständen, darum steht sie hier fest: neue Zutaten nur hinten anhängen. Beim Zusammenführen zweier Zweige, die
    /// beide angehängt haben, wird dieser Test einmal rot; dann ist hier die endgültige Reihenfolge einzutragen.
    /// </summary>
    [Test]
    public static void EveryPantryNumberKeepsItsIngredient()
    {
        string[] fixedOrder =
        [
            "Fleisch", "Geflügel", "Möhre", "Zwiebel", "Rübe", "Kohl", "Pastinake", "Maniok", "Kürbis", "Fenchel", // 1 bis 10
            "Sojabohnen", "Erdnüsse", "Dinkel", "Roggen", "Amaranth", "Sonnenblumenkerne", "Reis", "Mehl", "Ei", "Beeren", // 11 bis 20
            "Ananas", "Milch", "Quark", "Käse", "Fisch", "Pökelfleisch", "Pökelfisch", "Sauerkraut", "Eingelegtem", "Trauben", // 21 bis 30
            "Honig", "Krebs", "Muscheln", "Heidehonig", "Lavendelhonig", "Obstblütenhonig", "Kornblumenhonig", "Steinpilz", "Fliegenpilz", // 31 bis 39
            "Pfifferling", "Speisemorchel", "Totentrompete", "Edelreizker", "Indigo-Reizker", "Gefeldertem Grüntäubling", "Eichenrotkappe", // 40 bis 46
            "Violettem Dickfuß", "Schwärzendem Saftling", "Mandelegerling", "Strohpilz", "Hummerpilz", "Hallimasch", "Goldkappe", // 47 bis 53
            "Gallenröhrling", "Goldmilchling", "Blutendem Korkstacheling", "Ölbaumtrichterling", "Grubenlorchel", "Speitäubling", "Kartoffelbovist", // 54 bis 60
            "Satansröhrling", "Beringtem Flämmling", "Grünem Knollenblätterpilz", "Wiesenchampignon", "Riesenbovist", "Riesenträuschling", "Spitzkegeligem Kahlkopf", // 61 bis 67
            "Blauendem Kahlkopf", "Blauem Düngerling", "Runzeligem Samthäubchen", "Igelstachelbart", "Austernseitling", "Rosenseitling", "Schuppigem Porling", // 68 bis 74
            "Zunderschwamm", "Schwefelporling", "Glänzendem Lackporling", "Shiitake", "Leberpilz", "Hirschohr", "Rosa Helmling", // 75 bis 81
            "Gifthäubling", "Moosbeeren", // 82 und 83
            "Rosenäpfeln", "Rotäpfeln", "Gelbäpfeln", "Kirschen", "Mangos", "Oliven", "Orangen", "Pfirsichen", "Birnen", "Brotfrüchten", "Litschis", "Granatäpfeln", // Obstbäume, 84 bis 95
            "Blauschimmelkäse", // 96
            "Pökelgeflügel", "Raubtierfleisch", "Raubtierpökelfleisch", "eingelegtem Soja", // Speisen der zweiten Reihe, 97 bis 100
            "Saguarofrüchten", // Paket Flora, 101
            "Kräutern", "Fingerhut", "Butter", // Gruppe Wiese, 102 bis 104
            "Zucker", "Zuckersirup", "Melasse", "Zuckerrübe", "Essiggemüse", // Paket Pantry, 105 bis 109
            "Maulbeeren", // Paket Dyeing, 110
        ];
        using var table = ShroomLore.Enter(ShroomLoreTests.AsInTable); // jede Welt mischt die Namen der Pilze, hier zählt der Platz ihrer Art
        var names = Cooking.PantryNames;
        for (int i = 0; i < fixedOrder.Length; i++) Assert.Equal(fixedOrder[i], i < names.Count ? names[i] : "", $"Nummer {i + 1}");
        Assert.Equal(fixedOrder.Length, names.Count, "neue Zutaten auch hier eintragen");
    }

    // ---------------- Der Rest in der Schüssel ----------------

    [Test]
    public static void TheBowlKeepsWhatIsLeftWhenYouAreFull()
    {
        var bowl = new ItemStack(Cooking.BowlMeal(MealKind.MeatStew), 1, 8000, Cooking.Mix([ItemIds.RawMeat, ItemIds.RawMeat, ItemIds.Carrot, ItemIds.Onion]));
        var whole = Cooking.NourishmentOf(bowl);
        Assert.True(Near(whole.Satiety, 1140) && Cooking.EatenOf(bowl) == 0, "eine volle Schüssel");

        var (first, rest) = Cooking.EatFrom(bowl, 400);
        Assert.True(first.Satiety >= 400 && first.Satiety < 400 + 1140f / Cooking.Bites + 0.1f, $"nur so viel, bis er satt ist ({first.Satiety})");
        Assert.True(rest.Id == bowl.Id && rest.Data == bowl.Data && Cooking.EatenOf(rest) > 0, "dieselbe Schüssel mit derselben Frist");
        Assert.True(Cooking.DishName(rest) == Cooking.DishName(bowl) && Near(first.Satiety + Cooking.NourishmentOf(rest).Satiety, 1140), "der Rest ist genau das, was fehlt");
        Assert.True(ItemRegistry.Describe(rest).Contains("noch ") && !ItemRegistry.Describe(bowl).Contains("noch 100"), ItemRegistry.Describe(rest));
        var (second, empty) = Cooking.EatFrom(rest, 1500);
        Assert.True(empty == S(ItemIds.Bowl) && Near(first.Satiety + second.Satiety, 1140), "aufgegessen: nichts verloren, nichts dazu");
        for (int g = 0; g < whole.Groups.Length; g++) Assert.True(Near(first.Groups[g] + second.Groups[g], whole.Groups[g]), $"Nährgruppe {g}");

        // In vielen kleinen Bissen kommt dasselbe heraus
        float sum = 0;
        var left = bowl;
        int times = 0;
        while (Cooking.IsBowlMeal(left.Id))
        {
            (var bite, left) = Cooking.EatFrom(left, 1);
            sum += bite.Satiety;
            Assert.True(++times <= Cooking.Bites, "einmal ist Schluss");
        }
        Assert.True(Near(sum, 1140) && left.Id == ItemIds.Bowl, $"Bissen für Bissen: {sum}");
        Assert.True(Cooking.EatFrom(bowl, 1120).Bowl.Id == ItemIds.Bowl, "ein winziger Rest wird mitgegessen");

        // Das Brot dabei bleibt dabei, und Schüsseln aus alten Spielständen (ohne Zutaten) gehen genauso
        var bread = bowl with { Extra = bowl.Extra | Sandwiches.BreadFlag };
        var (_, breadRest) = Cooking.EatFrom(bread, 300);
        Assert.True((breadRest.Extra & Sandwiches.BreadFlag) != 0 && Cooking.DishName(breadRest).Contains("Brot"), "die Scheibe steht noch im Namen");
        var (oldBite, oldRest) = Cooking.EatFrom(S(Cooking.BowlMeal(MealKind.Porridge), 1, 12345), 200);
        Assert.True(Near(oldBite.Satiety + Cooking.NourishmentOf(oldRest).Satiety, 450), "alte Schüssel");
        Assert.True(!rest.SameKind(bowl), "angebrochen und voll stapeln nicht zusammen");
    }

    // ---------------- Steintopf ----------------

    [Test]
    public static void TheCrockTakesFourServingsAndOnlyOneDish()
    {
        int mix = Cooking.Mix([ItemIds.RawMeat, ItemIds.RawMeat, ItemIds.Carrot]);
        var pot = Cooking.PackPot(MealKind.MeatStew, 6, 80_000, mix);
        var crock = S(ItemIds.Crock);
        Assert.True(Cooking.CanDraw(pot, crock) && Cooking.CanDraw(pot, S(ItemIds.Bowl)) && !Cooking.CanDraw(pot, S(ItemIds.Cup)) && !Cooking.CanDraw(pot, ItemStack.Empty), "womit man schöpft");
        var (left, full) = Cooking.Draw(pot, crock, 0);
        Assert.True(Cooking.Servings(left) == 2 && left.Id == pot.Id, "zwei bleiben im Kochtopf");
        Assert.True(full.Id == Cooking.CrockMeal(MealKind.MeatStew) && Cooking.Servings(full) == Cooking.CrockServings && full.Extra == mix && (full.Data & ~7) == (80_000 & ~7),
            "vier im Steintopf, mit Zutaten und Frist");
        Assert.True(!Cooking.CanDraw(left, full), "voll ist voll");
        Assert.True(ItemRegistry.Describe(full).StartsWith("Steintopf mit Fleischeintopf mit Möhre (4 Portionen"), ItemRegistry.Describe(full));

        // Nachfüllen nur mit demselben Gericht; die Frist mittelt sich nach Portionen
        var (_, half) = Cooking.Draw(Cooking.PackPot(MealKind.MeatStew, 2, 40_000, mix), crock, 0);
        Assert.Equal(2, Cooking.Servings(half), "zwei Portionen");
        Assert.True(!Cooking.CanDraw(Cooking.PackPot(MealKind.MeatStew, 2, 40_000), half) && !Cooking.CanDraw(Cooking.PackPot(MealKind.Soup, 2, 40_000, mix), half), "anderes kommt nicht dazu");
        var (emptied, topped) = Cooking.Draw(Cooking.PackPot(MealKind.MeatStew, 2, 80_000, mix), half, 0);
        Assert.True(emptied == S(ItemIds.CookingPot) && Cooking.Servings(topped) == 4 && Near(topped.Data & ~7, 60_000, 8), $"aufgefüllt, Frist gemittelt ({topped.Data})");

        Assert.True(!Cooking.CanDraw(Cooking.PackPot(MealKind.HerbTea, 3, 40_000), crock), "Tee kommt nicht in den Steintopf");
        var (three, bowl) = Cooking.Draw(full, S(ItemIds.Bowl), 0);
        Assert.True(Cooking.Servings(three) == 3 && bowl.Id == Cooking.BowlMeal(MealKind.MeatStew) && bowl.Extra == mix, "eine Portion in die Schüssel");
        var one = full with { Data = full.Data & ~7 | 1 };
        Assert.True(Cooking.Draw(one, S(ItemIds.Bowl), 0).From == S(ItemIds.Crock), "leer geschöpft bleibt der Steintopf");
        foreach (var k in MealItems.Kept)
            Assert.True(Cooking.MealOf(Cooking.CrockMeal(k)) == k && Cooking.MealOf(Cooking.CrockMeal(k, true)) == k && Cooking.MealOf(Cooking.PotMeal(k)) == k && Cooking.MealOf(Cooking.BowlMeal(k)) == k
                        && ItemRegistry.Exists(Cooking.CrockMeal(k)) && ItemRegistry.Exists(Cooking.CrockMeal(k, true)), $"{k}: jede Kennung kennt ihr Gericht");
    }

    [Test]
    public static void SealedItKeepsTenTimesAsLongUntilYouOpenIt()
    {
        const double now = 100_000;
        var crock = new ItemStack(Cooking.CrockMeal(MealKind.VegetableStew), 1, (int)(now + 4 * Farming.MinutesPerDay) & ~7 | 3, Cooking.Mix([ItemIds.Carrot, ItemIds.Onion]));
        var closed = Cooking.Seal(crock, now);
        Assert.True(Cooking.IsSealed(closed.Id) && Cooking.Servings(closed) == 3 && closed.Extra == crock.Extra, "versiegelt, Inhalt gleich");
        Assert.True(Near(closed.Data - now, 40 * Farming.MinutesPerDay, 90), $"vier Tage werden vierzig ({(closed.Data - now) / Farming.MinutesPerDay:0.00})");
        Assert.True(Near(Cooking.Unseal(closed, now).Data, crock.Data, 16), "sofort wieder aufgemacht: wie vorher");
        double later = now + 20 * Farming.MinutesPerDay;
        var (left, bowl) = Cooking.Draw(closed, S(ItemIds.Bowl), later);
        Assert.True(left.Id == crock.Id && Cooking.Servings(left) == 2 && Near((bowl.Data - later) / Farming.MinutesPerDay, 2, 0.1), "nach zwanzig Tagen geöffnet: noch zwei");
        Assert.True(Cooking.Seal(crock with { Data = 3 }, now) is { Data: 3 } fresh && Cooking.IsSealed(fresh.Id), "ohne Frist bleibt sie offen, bis der Verderb-Takt sie setzt");

        foreach (var k in MealItems.Kept)
        {
            ushort open = Cooking.CrockMeal(k), shut = Cooking.CrockMeal(k, seal: true);
            Assert.True(Near(Farming.ShelfLifeDays(shut), Farming.ShelfLifeDays(open) * Cooking.SealedKeeps, 0.01) && Near(Farming.ShelfLifeDays(open), Cooking.ShelfLifeDays(k), 0.01), $"{k}: zehnmal so lange");
            Assert.True(Farming.Spoiled(S(open, 1, 9000 | 2)) == S(ItemIds.Crock) && Farming.Spoiled(S(shut, 1, 9000 | 2)) == S(ItemIds.Crock), $"{k}: verdorben bleibt der Steintopf");
            Assert.True(!Farming.IsStamped(S(open, 1, 4)) && Farming.IsStamped(S(open, 1, 9000 | 4)), "die Portionen sind keine Frist");
        }
        Assert.True(Cooking.IsSealant(ItemIds.Beeswax) && Cooking.IsSealant(ItemIds.Tallow) && !Cooking.IsSealant(ItemIds.Bread), "Bienenwachs oder Fett");
    }

    [Test]
    public static void TheCrockIsShapedFromClayAndFiredAndExplained()
    {
        var shape = Workpieces.Making(ItemIds.RawCrock).First();
        Assert.True(shape.Kind == WorkKind.Clay && shape.Cost == 4, $"aus {shape.Cost} Klumpen Ton geformt");
        Assert.True(FireRules.Fired(ItemIds.RawCrock) == ItemIds.Crock, "in der Brenngrube gebrannt");
        foreach (ushort id in new[] { ItemIds.RawCrock, ItemIds.Crock, Cooking.CrockMeal(MealKind.Jam), Cooking.CrockMeal(MealKind.Jam, seal: true), ItemIds.PotSoup, ItemIds.BowlJam })
            Assert.Equal((4, 1), FireRules.GroundLayout(id), $"{ItemRegistry.Get(id).Name}: vier passen auf einen Block");
        var page = Lexicon.Pages.Single(p => p.Id == "guide:kochtopf");
        string text = string.Join("\n", page.Parts.SelectMany(p => p.Lines));
        foreach (string word in new[] { "Suppe|", "Marmelade|", "versiegel", "satt bist", $"Eintopf {Farming.ShelfLifeDays(Cooking.CrockMeal(MealKind.MeatStew, seal: true)):0} Tage" }) Assert.True(text.Contains(word, StringComparison.OrdinalIgnoreCase), $"Lexikon: „{word}“");
        foreach (ushort id in MealItems.Ids)
        {
            Assert.True(MealItems.Help(id).Length > 20, $"{ItemRegistry.Get(id).Name}: Kurztext");
            Assert.True(ItemCatalog.ProcessesFor(id).Any() || id == ItemIds.RawCrock, $"{ItemRegistry.Get(id).Name}: im Lexikon steht, wie man es macht");
        }
    }

    // ---------------- Im Spiel ----------------

    [Test]
    public static void CookedServedSealedOpenedAndEatenInTheWorld()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            ItemStack rest;
            BlockPos ground;
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                void Wait(Func<bool> done, string what, int ms = 15000) => Assert.Eventually(done, Pump, what, ms);
                void Hold(ItemStack stack)
                {
                    server.SetSlotForTest("Anna", 0, stack);
                    a.SelectSlot(0);
                    Wait(() => a.Inventory[0].Id == stack.Id && a.Inventory[0].Count == stack.Count, "in der Hand");
                }
                var feet = a.StartPosition.ToBlockPos();
                Wait(() => a.World.HasChunk(feet.Chunk), "Chunk");
                server.ClearInventoryForTest("Anna");
                var fire = feet.Offset(2, 0, 0);
                ground = feet.Offset(0, 0, 2);
                server.SetBlocks((fire.Offset(0, -1, 0), BlockIds.Stone), (fire, BlockIds.CampfireLit), (ground.Offset(0, -1, 0), BlockIds.Stone), (ground, BlockIds.Air), (ground.Offset(0, 1, 0), BlockIds.Air));
                Wait(() => a.World.GetBlock(fire) == BlockIds.CampfireLit, "Feuer");
                server.PutInContainerForTest(fire, ContainerRules.FuelSlot, S(ItemIds.Coal, 8));
                server.PutInContainerForTest(fire, ContainerRules.InputSlot, S(ItemIds.CookingPot));
                server.PutInContainerForTest(fire, Casting.ContentFirst, S(ItemIds.Cabbage, 6));
                server.PutInContainerForTest(fire, Casting.ContentFirst + 1, S(ItemIds.RawMeat, 6));
                server.PutInContainerForTest(fire, Casting.ContentFirst + 2, Water(8));
                server.LightForTest(fire);
                ItemStack Pot() => server.ContainerSlotsForTest(fire)![ContainerRules.OutputSlot];
                Wait(() => Pot().Id == ItemIds.PotSoup, "Suppe gekocht", 40000);
                Assert.True(Cooking.Servings(Pot()) == 6 && server.ContainerSlotsForTest(fire)![Casting.ContentFirst + 2] is { Id: ItemIds.BucketWater, Data: 2 }, "sechs Portionen, zwei Liter Wasser bleiben");

                // Mit dem Steintopf in der Hand vier Portionen auf einmal, er bleibt in der Hand
                Hold(S(ItemIds.Crock));
                a.UseBlock(fire);
                ushort open = Cooking.CrockMeal(MealKind.Soup), shut = Cooking.CrockMeal(MealKind.Soup, seal: true);
                Wait(() => a.Inventory[0].Id == open && Cooking.Servings(a.Inventory[0]) == 4, "Steintopf gefüllt");
                Assert.Equal(2, Cooking.Servings(Pot()), "zwei bleiben im Kochtopf");

                // Abstellen, mit Bienenwachs versiegeln
                a.UseBlock(ground.Offset(0, -1, 0), sneak: true);
                Wait(() => a.World.GetBlock(ground) == BlockIds.GroundStorage && a.Inventory[0].IsEmpty, "abgestellt");
                ItemStack Standing() => server.ContainerSlotsForTest(ground)!.First(x => !x.IsEmpty);
                Wait(() => Farming.IsStamped(Standing()), "mit Frist");
                int before = Standing().Data;
                Hold(S(ItemIds.Beeswax, 2));
                a.UseBlock(ground);
                Wait(() => a.Inventory[0].Count == 1 && Standing().Id == shut, "ein Bienenwachs versiegelt ihn");
                Assert.True(Standing().Data > before && Cooking.Servings(Standing()) == 4, "hält jetzt länger");
                a.UseBlock(ground);
                Thread.Sleep(200);
                Pump();
                Assert.Equal(1, a.Inventory[0].Count, "versiegelt ist versiegelt: kein zweites Stück weg");

                // Mit der Schüssel eine Portion: das Siegel ist gebrochen
                Hold(S(ItemIds.Bowl));
                a.UseBlock(ground);
                Wait(() => a.Inventory.CountOf(ItemIds.BowlSoup) == 1 && Standing().Id == open && Cooking.Servings(Standing()) == 3, "geöffnet und geschöpft");
                Assert.True(System.Math.Abs((Standing().Data & ~7) - (before & ~7)) <= Farming.MinutesPerDay, "verdirbt wieder so schnell wie sonst");

                // Fast satt: nur so viel, wie noch hineingeht
                int at = Array.FindIndex(a.Inventory.Snapshot(), x => x.Id == ItemIds.BowlSoup);
                a.SelectSlot(at);
                a.SendChat("/satt 1300");
                Wait(() => a.Stats!.Satiety is > 1250 and < 1301, "fast satt");
                a.Eat();
                Wait(() => a.Stats!.Satiety > 1490, "satt gegessen");
                Wait(() => Cooking.EatenOf(a.Inventory[at]) > 0, "der Rest bleibt in der Schüssel");
                rest = a.Inventory[at];
                Assert.True(rest.Id == ItemIds.BowlSoup && Cooking.NourishmentOf(rest).Satiety is > 600 and < 690, $"von 870 rund 650 übrig ({ItemRegistry.Describe(rest)})");
                Assert.Equal(0, a.Inventory.CountOf(ItemIds.Bowl), "noch keine leere Schüssel");
            }

            // Nach dem Neustart steht der Steintopf noch da und der Rest ist derselbe
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                Assert.Eventually(() => a.Inventory.Snapshot().Any(x => x.Id == ItemIds.BowlSoup && x.Extra == rest.Extra), Pump, "der Rest ist gespeichert");
                Assert.Eventually(() => server.ContainerSlotsForTest(ground).Any(x => x.Id == Cooking.CrockMeal(MealKind.Soup) && Cooking.Servings(x) == 3), Pump, "der Steintopf auch");
                a.SendChat("/satt 300");
                Assert.Eventually(() => a.Stats is { Satiety: < 301 }, Pump, "hungrig");
                a.SelectSlot(Array.FindIndex(a.Inventory.Snapshot(), x => x.Id == ItemIds.BowlSoup));
                a.Eat();
                Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Bowl) == 1 && a.Inventory.CountOf(ItemIds.BowlSoup) == 0, Pump, "aufgegessen: die leere Schüssel ist wieder da");
                Assert.True(a.Stats!.Satiety is > 890 and < 990, $"der Rest hat den Rest gebracht ({a.Stats.Satiety})");
            }
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }
}
