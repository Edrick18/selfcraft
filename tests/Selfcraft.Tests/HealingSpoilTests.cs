using System.Diagnostics;
using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Verderben der Heilmittel: Kräuter, Umschlag, Tee (im Becher und im Kochtopf) und Wundsalbe verderben und lassen ihr Gefäß zurück, Verbände,
/// Tinkturen und Tränke nicht; die Anzeige am Gegenstand und im Lexikon; Stempel, Stapel, Beute und der Server (Truhe, Gefäß, Kochstellen, Fass).
/// </summary>
public static class HealingSpoilTests
{
    private static ItemStack S(ushort id, int count = 1, int data = 0) => new(id, count, data);

    private static string TempDir() => Path.Combine(Path.GetTempPath(), "selfcraft-spoil-" + Guid.NewGuid().ToString("N")[..8]);

    private static void Cleanup(string dir)
    {
        try { Directory.Delete(dir, true); } catch (IOException) { }
    }

    private static GameServer Start(string dir, float spoilSpeed)
    {
        var server = new GameServer(new ServerOptions
        {
            WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback, ViewDistance = 2,
            Admins = ["Anna"], SpawnCreatures = false, Settings = new WorldSettings { FoodSpoilSpeed = spoilSpeed },
        });
        server.Start();
        return server;
    }

    private static void Wait(GameClient a, Func<bool> condition, string what, int ms = 15000) => Assert.Eventually(condition, () => a.Poll(_ => { }), what, ms);

    private static string Name(ushort id) => ItemRegistry.Get(id).Name;

    // ---------------- Welche Heilmittel verderben ----------------

    [Test]
    public static void HerbsPoulticeTeaAndSalveSpoilButBandagesAndTincturesKeep()
    {
        foreach (ushort id in new[] { ItemIds.HerbYarrow, ItemIds.HerbLavender, ItemIds.Poultice, ItemIds.HerbTea, ItemIds.HerbTeaPot, ItemIds.WoundSalve })
            Assert.True(Farming.IsPerishable(id), $"{Name(id)} verdirbt");
        // Leinen, Honig, Wachs, Blech und Branntwein halten sich, auch die Flüssigkeiten im Fass und im Eimer
        foreach (ushort id in new[]
                 {
                     ItemIds.LinenBandage, ItemIds.HoneyBandage, ItemIds.WaxedBandage, ItemIds.FirstAidKit, ItemIds.SterileBandage, ItemIds.Tincture, ItemIds.HealingDraught,
                     ItemIds.TinctureLiquid, ItemIds.BucketTincture, ItemIds.HoneyTinctureLiquid, ItemIds.BucketHoneyTincture, ItemIds.DraughtLiquid, ItemIds.BucketDraught,
                 })
            Assert.True(!Farming.IsPerishable(id), $"{Name(id)} verdirbt nicht");

        // die Fristen (vorläufig, von Claude gesetzt): Kräuter 7 Tage frisch und 2 am Verderben, Umschlag und Tee 3 Tage, Salbe 30
        Assert.True(Farming.Perish(ItemIds.HerbYarrow) == (168, 48, 0.5) && Farming.Perish(ItemIds.HerbLavender) == Farming.Perish(ItemIds.HerbYarrow), "Kräuter: 168 + 48 Stunden, ein halbes Verdorbenes");
        Assert.True(Farming.Perish(ItemIds.Poultice) == (48, 24, 1), "Umschlag: 48 + 24 Stunden");
        Assert.True(Farming.Perish(ItemIds.HerbTea) == (48, 24, 0), "Tee im Becher: 3 Tage wie Saft, nichts Verdorbenes (der Becher bleibt)");
        Assert.True(Farming.ShelfLifeDays(ItemIds.HerbTea) == 3 && Farming.ShelfLifeDays(ItemIds.CupGrapeJuice) == 9, "Tee drei Tage, Saft eine Woche und zwei Tage am Verderben");
        Assert.Equal(3.0, Cooking.ShelfLifeDays(MealKind.HerbTea), "der Tee im Topf: drei Tage");
        Assert.Equal(3.0, Farming.ShelfLifeDays(ItemIds.HerbTeaPot), "der Topf mit Tee hält so lange wie der Becher");
        Assert.Equal(30.0, Farming.ShelfLifeDays(ItemIds.WoundSalve), "Wundsalbe: 30 Tage");
        Assert.Equal(9.0, Farming.ShelfLifeDays(ItemIds.HerbYarrow), "Kräuter: neun Tage insgesamt");
        // Mahlzeiten wie in Vintage Story, frisch und am Verderben zusammen
        Assert.True(Cooking.ShelfLifeDays(MealKind.MeatStew) == 7.5 && Cooking.ShelfLifeDays(MealKind.Porridge) == 5 && Cooking.ShelfLifeDays(MealKind.ScrambledEggs) == 5.5, "Eintopf 7,5 Tage, Brei 5, Rührei 5,5");
    }

    [Test]
    public static void SpoiledHealingItemsLeaveTheirVesselOrRot()
    {
        Assert.True(Farming.Spoiled(S(ItemIds.HerbTea, 3, 99)) == S(ItemIds.Cup, 3), "Tee: der Becher bleibt, je einer");
        Assert.True(Farming.Spoiled(S(ItemIds.WoundSalve, 2, 99)) == S(ItemIds.Bowl, 2), "Wundsalbe: die Schüssel bleibt");
        Assert.True(Farming.Spoiled(S(ItemIds.HerbTeaPot, 1, 1000 | 3)) == S(ItemIds.CookingPot), "Topf mit Tee: der Topf bleibt");
        Assert.True(Farming.Spoiled(S(ItemIds.Poultice, 4)) == S(ItemIds.Rot, 4), "Umschlag: Verdorbenes, eins je Stück");
        Assert.True(Farming.Spoiled(S(ItemIds.HerbYarrow, 4)) == S(ItemIds.Rot, 2) && Farming.Spoiled(S(ItemIds.HerbLavender, 1)) == S(ItemIds.Rot), "Kräuter: ein halbes je Stück, mindestens eins");
        // wie bisher
        Assert.True(Farming.Spoiled(S(ItemIds.CupGrapeJuice, 2)) == S(ItemIds.Cup, 2), "Saft: der Becher");
        Assert.True(Farming.Spoiled(Cooking.PackPot(MealKind.MeatStew, 3, 5000)) == S(ItemIds.CookingPot) && Farming.Spoiled(S(Cooking.BowlMeal(MealKind.Porridge), 1, 5000)) == S(ItemIds.Bowl), "Eintopf: Topf, Brei: Schüssel");
        Assert.True(Farming.Spoiled(S(ItemIds.Carrot, 4)) == S(ItemIds.Rot, 2), "Möhren: Verdorbenes");

        // allgemein: jedes verderbliche Heilmittel mit Hinterlassenem lässt es zurück, nicht Verdorbenes
        var withLeftover = ItemRegistry.All.Where(d => d.Heal is { Leftover: not 0 } && Farming.IsPerishable(d.Id)).ToList();
        Assert.True(withLeftover.Count >= 2, "mindestens Tee und Salbe");
        foreach (var d in withLeftover)
        {
            Assert.Equal(d.Heal!.Leftover, Farming.LeftWhenSpoiled(d.Id), $"{d.Name}: das Hinterlassene bleibt");
            Assert.True(Farming.Spoiled(S(d.Id, 3)) == S(d.Heal.Leftover, 3), $"{d.Name}: aus drei werden drei {Name(d.Heal.Leftover)}");
        }
        // und ohne Hinterlassenes wird es Verdorbenes
        foreach (var d in ItemRegistry.All.Where(d => d.Heal is { Leftover: 0 } && Farming.IsPerishable(d.Id)))
            Assert.True(Farming.Spoiled(S(d.Id, 2)).Id == ItemIds.Rot, $"{d.Name}: Verdorbenes");
    }

    // ---------------- Der Tee im Topf ----------------

    [Test]
    public static void TeaPotCarriesItsDeadlineAndPassesItToTheCups()
    {
        var pot = Cooking.PackPot(MealKind.HerbTea, 3, 100_000);
        Assert.True(pot.Id == ItemIds.HerbTeaPot && Cooking.Servings(pot) == 3 && (pot.Data & ~7) == 100_000, "drei Portionen und der Verfallszeitpunkt");
        Assert.True(Farming.IsStamped(pot) && Farming.IsPerishable(pot.Id), "gestempelt");
        // alter Spielstand: nur die Portionen in Data, noch kein Zeitpunkt
        var old = S(ItemIds.HerbTeaPot, 1, 3);
        Assert.True(!Farming.IsStamped(old) && Cooking.Servings(old) == 3, "ohne Stempel, die Portionen bleiben");
        Assert.Equal("frisch", Farming.FreshnessText(old, 123_456), "ein Topf ohne Stempel ist frisch, nicht verdorben");
        Assert.True(Farming.IsStamped(Cooking.PackPot(MealKind.MeatStew, 2, 5000)) && !Farming.IsStamped(S(ItemIds.Wheat)) && Farming.IsStamped(S(ItemIds.Wheat, 1, 500)), "Eintopf und andere Stapel wie bisher");

        // die Frist geht in den Becher
        var (left, cup) = Cooking.Serve(pot);
        Assert.True(cup.Id == ItemIds.HerbTea && cup.Data == 100_000 && Cooking.Servings(left) == 2 && (left.Data & ~7) == 100_000, "der Becher verdirbt, wann der Topf verdorben wäre");
        Assert.True(Cooking.Serve(old).Bowl == S(ItemIds.HerbTea), "ohne Stempel auch der Becher ohne");
        Assert.True(Cooking.Serve(Cooking.Serve(Cooking.Serve(pot).Pot).Pot).Pot.Id == ItemIds.CookingPot, "der letzte Becher leert den Topf");
    }

    // ---------------- Anzeige am Gegenstand ----------------

    [Test]
    public static void ItemTextShowsHowFreshItStillIs()
    {
        double now = 50_000;
        int in22Days = (int)(now + 2.2 * Farming.MinutesPerDay);
        var poultice = ItemRegistry.Describe(S(ItemIds.Poultice, 2, in22Days), now);
        Assert.True(poultice.StartsWith("Kräuterumschlag (heilt ", StringComparison.Ordinal) && poultice.EndsWith(", noch 2 Tage frisch)", StringComparison.Ordinal), $"Umschlag: {poultice}");
        var tea = ItemRegistry.Describe(S(ItemIds.HerbTea, 1, in22Days), now);
        Assert.True(tea.Contains("wärmt") && tea.EndsWith("noch 2 Tage frisch)", StringComparison.Ordinal), $"Tee: {tea}");
        Assert.True(ItemRegistry.Describe(S(ItemIds.WoundSalve, 1, in22Days), now).EndsWith("noch 2 Tage frisch)", StringComparison.Ordinal), "Wundsalbe");
        Assert.Equal("Schafgarbe (noch 2 Tage frisch)", ItemRegistry.Describe(S(ItemIds.HerbYarrow, 5, in22Days), now), "Kraut");
        Assert.True(ItemRegistry.Describe(S(ItemIds.HerbLavender, 1, (int)(now + 0.3 * Farming.MinutesPerDay)), now).Contains("bald verdorben"), "bald verdorben");
        Assert.True(ItemRegistry.Describe(S(ItemIds.Poultice), now).EndsWith(", frisch)", StringComparison.Ordinal), "ohne Stempel frisch");
        var pot = ItemRegistry.Describe(Cooking.PackPot(MealKind.HerbTea, 2, in22Days), now);
        Assert.True(pot.Contains("2 Portionen") && pot.Contains("noch 2 Tage frisch") && pot.Contains("Tonbecher"), $"Topf mit Tee: {pot}");

        // ohne Zeit steht nichts zur Frische; was sich hält, zeigt nie eine
        Assert.True(!ItemRegistry.Describe(S(ItemIds.Poultice, 1, in22Days)).Contains("frisch"), "ohne Spielzeit keine Frische");
        foreach (ushort id in new[] { ItemIds.LinenBandage, ItemIds.HoneyBandage, ItemIds.WaxedBandage, ItemIds.SterileBandage, ItemIds.Tincture, ItemIds.HealingDraught })
            Assert.True(!ItemRegistry.Describe(S(id), now).Contains("frisch") && ItemRegistry.Describe(S(id), now) == ItemRegistry.Describe(S(id)), $"{Name(id)}: keine Frische");
        var kit = ItemRegistry.Describe(S(ItemIds.FirstAidKit, 1, 3), now);
        Assert.True(kit.Contains("noch 5 von 8 Anwendungen") && !kit.Contains("frisch"), $"Verbandskasten: Anwendungen, keine Frische ({kit})");
    }

    // ---------------- Stapel ----------------

    [Test]
    public static void StacksOfDifferentFreshnessMergeToTheAverage()
    {
        var inv = new Inventory();
        inv.Add(S(ItemIds.Poultice, 2, 1000));
        inv.Add(S(ItemIds.Poultice, 2, 3000));
        Assert.True(inv[0] == S(ItemIds.Poultice, 4, 2000) && inv[1].IsEmpty, "Umschläge: gemittelt, ein Stapel");
        inv.Add(S(ItemIds.HerbTea, 3, 1200));
        inv.Add(S(ItemIds.HerbTea, 1, 2000));
        Assert.True(inv[1] == S(ItemIds.HerbTea, 4, 1400), "Tee: nach Stückzahl gemittelt");
        inv.Add(S(ItemIds.HerbYarrow, 3));
        inv.Add(S(ItemIds.HerbYarrow, 1, 8000));
        Assert.True(inv[2] == S(ItemIds.HerbYarrow, 4, 8000), "ein Stapel ohne Stempel nimmt den der anderen");
        Assert.True(S(ItemIds.WoundSalve, 1, 10).SameKind(S(ItemIds.WoundSalve, 1, 99)), "Salbe verschmilzt");

        // was sich hält, verschmilzt nur bei gleichen Daten (wie vorher)
        Assert.True(!S(ItemIds.Tincture, 1, 0).SameKind(S(ItemIds.Tincture, 1, 5)) && S(ItemIds.LinenBandage).SameKind(S(ItemIds.LinenBandage, 3)), "Unverderbliches wie bisher");

        // in der Truhe ebenso
        var chest = new BlockContainer(default, ContainerKind.Chest);
        chest.Insert(S(ItemIds.HerbLavender, 5, 1000));
        chest.Insert(S(ItemIds.HerbLavender, 5, 4000));
        Assert.True(chest.Slots[0] == S(ItemIds.HerbLavender, 10, 2500) && chest.Slots[1].IsEmpty, "Truhe: gemittelt");
    }

    // ---------------- Lexikon ----------------

    private static IEnumerable<string> HealRows(LexiconPage page) =>
        page.Parts.Where(p => p.Kind == PartKind.Table && p.Lines[0] == Lexicon.HealHead).SelectMany(p => p.Lines.Skip(1));

    private static IReadOnlyList<string> ItemTable(ushort id) =>
        Lexicon.Find(Lexicon.ItemPageId(id))!.Parts.First(p => p.Kind == PartKind.Table).Lines;

    [Test]
    public static void TheLexiconSaysWhatSpoilsAndWhatDoesNot()
    {
        var page = Lexicon.Find("guide:heilen")!;
        var rows = HealRows(page).ToList();
        string Extras(ushort id) => rows.First(r => r.StartsWith(Name(id) + "|", StringComparison.Ordinal)).Split('|')[4];

        // die Tabelle: verdirbt nach N Tagen, sonst verdirbt nicht
        foreach (var d in ItemRegistry.All.Where(d => d.Heal is not null && rows.Any(r => r.StartsWith(d.Name + "|", StringComparison.Ordinal))))
        {
            string cell = Extras(d.Id);
            bool perishes = Farming.IsPerishable(d.Id);
            Assert.True(perishes ? cell.Contains($"verdirbt nach {Farming.ShelfLifeDays(d.Id):0.#} Tagen") : cell.Contains("verdirbt nicht") && !cell.Contains("nach"), $"{d.Name}: {cell}");
        }
        Assert.True(Extras(ItemIds.Poultice).Contains("verdirbt nach 3 Tagen") && Extras(ItemIds.HerbTea).Contains("verdirbt nach 3 Tagen") && Extras(ItemIds.WoundSalve).Contains("verdirbt nach 30 Tagen"), "Umschlag, Tee, Salbe");
        Assert.True(Extras(ItemIds.LinenBandage).Contains("verdirbt nicht") && Extras(ItemIds.Tincture).Contains("verdirbt nicht") && Extras(ItemIds.FirstAidKit).Contains("verdirbt nicht"), "Verband, Tinktur, Kasten");
        Assert.True(Extras(ItemIds.HerbTea).Contains("wärmt") && Extras(ItemIds.HerbTea).Contains("lässt Tonbecher zurück"), "die anderen Angaben bleiben");

        // der Abschnitt „Was verdirbt“
        int at = page.Parts.ToList().FindIndex(p => p.Kind == PartKind.Heading && p.Lines[0] == "Was verdirbt");
        Assert.True(at > 0, "Abschnitt „Was verdirbt“");
        var section = page.Parts.Skip(at + 1).TakeWhile(p => p.Kind != PartKind.Heading).ToList();
        string text = string.Join("\n", section.Where(p => p.Kind is PartKind.Text or PartKind.List).SelectMany(p => p.Lines));
        foreach (ushort id in new[] { ItemIds.HerbYarrow, ItemIds.HerbLavender, ItemIds.Poultice, ItemIds.HerbTea, ItemIds.HerbTeaPot, ItemIds.WoundSalve })
            Assert.True(text.Contains(Name(id)), $"{Name(id)} steht im Abschnitt");
        Assert.True(text.Contains($"{Farming.ShelfLifeDays(ItemIds.HerbYarrow):0.#} Tage: ") && text.Contains("3 Tage: ") && text.Contains("30 Tage: "), "die Tage aus Farming");
        Assert.True(text.Contains("lässt Tonbecher zurück") && text.Contains("lässt Schüssel zurück") && text.Contains("lässt Kochtopf zurück") && text.Contains(Name(ItemIds.Rot)), "was bleibt: Becher, Schüssel, Topf, Verdorbenes");
        foreach (ushort id in new[] { ItemIds.LinenBandage, ItemIds.HoneyBandage, ItemIds.WaxedBandage, ItemIds.FirstAidKit, ItemIds.SterileBandage, ItemIds.Tincture, ItemIds.HealingDraught })
            Assert.True(text.Contains(Name(id) + ": " + Lexicon.HealKeeps(id)), $"{Name(id)}: verdirbt nicht, mit Grund");
        Assert.True(section.Any(p => p.Kind == PartKind.See && p.Lines.Contains("guide:vorraete")), "Verweis auf Vorräte und Verderben");
        Assert.True(section.All(p => p.Kind == PartKind.See || p.Lines.Count > 0 && p.Lines.All(l => l.Trim().Length > 0)), "keine leeren Bausteine");

        // und der Vorratsartikel verweist hierher
        var store = Lexicon.Find("guide:vorraete")!;
        Assert.True(store.Parts.Any(p => p.Kind == PartKind.See && p.Lines.Contains("guide:heilen")), "Vorräte verweisen auf Heilmittel");
        Assert.True(store.Parts.Any(p => p.Kind == PartKind.Text && p.Lines.Any(l => l.Contains("Heilmittel"))), "und sagen es im Text");
    }

    [Test]
    public static void TheSpoilSectionOnlyAppearsWhenSomethingSpoils()
    {
        bool Has(LexiconPage p) => p.Parts.Any(x => x.Kind == PartKind.Heading && x.Lines[0] == "Was verdirbt");
        Assert.True(!Has(Lexicon.HealPage([])), "ohne Heilmittel kein Abschnitt");
        Assert.True(!Has(Lexicon.HealPage([ItemRegistry.Get(ItemIds.LinenBandage), ItemRegistry.Get(ItemIds.Tincture)])), "nur Haltbares: kein Abschnitt");
        var onlySalve = Lexicon.HealPage([ItemRegistry.Get(ItemIds.WoundSalve), ItemRegistry.Get(ItemIds.LinenBandage)]);
        Assert.True(Has(onlySalve), "Salbe verdirbt: Abschnitt");
        var part = onlySalve.Parts.SkipWhile(p => !(p.Kind == PartKind.Heading && p.Lines[0] == "Was verdirbt")).Skip(1).TakeWhile(p => p.Kind != PartKind.Heading).ToList();
        string text = string.Join("\n", part.SelectMany(p => p.Lines));
        Assert.True(text.Contains("Wundsalbe") && text.Contains("lässt Schüssel zurück") && text.Contains("Leinenverband") && !text.Contains("Schafgarbe") && !text.Contains("Tonbecher"),
            "nur, was es unter diesen Heilmitteln gibt");
    }

    [Test]
    public static void ItemPagesSayHowLongItLastsOrWhyItDoesNotSpoil()
    {
        string Row(ushort id, string name) => ItemTable(id).FirstOrDefault(r => r.StartsWith(name + "|", StringComparison.Ordinal)) ?? "";
        foreach (ushort id in new[] { ItemIds.HerbYarrow, ItemIds.HerbLavender, ItemIds.Poultice, ItemIds.HerbTea, ItemIds.HerbTeaPot, ItemIds.WoundSalve })
            Assert.True(Row(id, "Hält sich").StartsWith($"Hält sich|{Farming.ShelfLifeDays(id):0.#} Spieltage", StringComparison.Ordinal), $"{Name(id)}: {Row(id, "Hält sich")}");
        foreach (ushort id in new[] { ItemIds.LinenBandage, ItemIds.HoneyBandage, ItemIds.WaxedBandage, ItemIds.FirstAidKit, ItemIds.SterileBandage, ItemIds.Tincture, ItemIds.HealingDraught })
        {
            Assert.Equal("Hält sich|verdirbt nicht", Row(id, "Hält sich"), $"{Name(id)}: Tabelle");
            var page = Lexicon.Find(Lexicon.ItemPageId(id))!;
            Assert.True(page.Parts.Any(p => p.Kind == PartKind.List && p.Lines.Contains(Lexicon.HealKeeps(id))) && Lexicon.HealKeeps(id) != Lexicon.HealKeeps(0), $"{Name(id)}: der Grund steht da");
        }
        // Dinge, die keine Heilmittel sind, bekommen keine Zeile „verdirbt nicht“
        Assert.True(!ItemTable(ItemIds.Linen).Any(r => r.StartsWith("Hält sich|verdirbt", StringComparison.Ordinal)), "Leinen: keine Zeile");
        // ein Heilmittel, das hier keiner kennt, hält sich einfach
        Assert.Equal("Es verdirbt nicht.", Lexicon.HealKeeps(60000), "ohne eigenen Grund");
    }

    // ---------------- Beute aus alten Truhen ----------------

    [Test]
    public static void LootOfOldChestsIsNeitherSpoiledNorStamped()
    {
        int found = 0;
        foreach (var epoch in RuinChests.Epochs)
        foreach (bool rich in new[] { false, true })
        for (int i = 0; i < 40; i++)
            foreach (var stack in Loot.Fill(epoch, rich, 4711, new BlockPos(i * 13, 60, i * 7)))
            {
                if (stack.IsEmpty || !Farming.IsPerishable(stack.Id) || Healing.Of(stack.Id) is null && !HealingHerbs.IsHerb(stack.Id)) continue;
                found++;
                Assert.True(stack.Data == 0 && stack.Id != ItemIds.Rot, $"{Name(stack.Id)} aus der Truhe: frisch, ohne Stempel");
            }
        Assert.True(found > 0, "in alten Truhen liegt etwas Verderbliches (Umschläge, Tee, Salbe)");
    }

    // ---------------- Auf dem Server ----------------

    [Test]
    public static void OldStacksGetStampedWhileAnOldTeaPotKeepsItsServings()
    {
        string dir = TempDir();
        try
        {
            using var server = Start(dir, 1);
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            var feet = a.StartPosition.ToBlockPos();
            Wait(a, () => a.World.HasChunk(feet.Chunk), "Chunk");
            var chest = feet.Offset(2, 0, 0);
            server.SetBlocks((chest.Offset(0, -1, 0), BlockIds.Stone), (chest, BlockIds.Chest));
            Wait(a, () => a.World.GetBlock(chest) == BlockIds.Chest, "Truhe steht");

            // so lag es in einer Truhe aus einem alten Spielstand oder einer alten Truhe der Bauwerke: ohne Stempel (der Topf nur mit Portionen)
            ushort[] perishing = [ItemIds.HerbYarrow, ItemIds.HerbLavender, ItemIds.Poultice, ItemIds.HerbTea, ItemIds.WoundSalve, ItemIds.HerbTeaPot];
            for (int i = 0; i < 5; i++) server.PutInContainerForTest(chest, i, S(perishing[i], 3));
            server.PutInContainerForTest(chest, 5, S(ItemIds.HerbTeaPot, 1, 3));
            server.PutInContainerForTest(chest, 6, S(ItemIds.LinenBandage, 3));
            server.PutInContainerForTest(chest, 7, S(ItemIds.Tincture, 2));
            server.PutInContainerForTest(chest, 8, S(ItemIds.FirstAidKit, 1, 2));
            Assert.Eventually(() => Farming.IsStamped(server.ContainerSlotsForTest(chest)[5]), () => a.Poll(_ => { }), "gestempelt", 15000);

            double now = server.TotalDays * Farming.MinutesPerDay;
            var slots = server.ContainerSlotsForTest(chest);
            for (int i = 0; i < 5; i++)
            {
                double days = Farming.ShelfLifeDays(perishing[i]);
                Assert.True(slots[i].Id == perishing[i] && slots[i].Count == 3, $"{Name(perishing[i])}: noch da");
                Assert.True(Farming.IsStamped(slots[i]) && (slots[i].Data - now) / Farming.MinutesPerDay is var left && left > days - 0.2 && left < days + 0.01,
                    $"{Name(perishing[i])}: gestempelt mit der vollen Frist ({(slots[i].Data - now) / Farming.MinutesPerDay:0.00} von {days} Tagen)");
            }
            Assert.True(slots[5].Id == ItemIds.HerbTeaPot && Cooking.Servings(slots[5]) == 3 && (slots[5].Data & ~7) > now, "der alte Topf: noch ein Topf, drei Portionen, gestempelt (nicht gleich verdorben)");
            Assert.True(slots[6] == S(ItemIds.LinenBandage, 3) && slots[7] == S(ItemIds.Tincture, 2) && slots[8] == S(ItemIds.FirstAidKit, 1, 2), "Verband, Tinktur und Kasten bleiben ohne Stempel (der Kasten mit seiner Abnutzung)");

            // weitere Takte ändern daran nichts
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 4500) { a.Poll(_ => { }); Thread.Sleep(20); }
            slots = server.ContainerSlotsForTest(chest);
            Assert.True(slots[5].Id == ItemIds.HerbTeaPot && Cooking.Servings(slots[5]) == 3 && slots[2].Id == ItemIds.Poultice && slots[8] == S(ItemIds.FirstAidKit, 1, 2), "auch nach weiteren Takten alles heil");
        }
        finally { Cleanup(dir); }
    }

    [Test]
    public static void SpoiledHealingItemsBecomeTheirLeftoversEverywhere()
    {
        string dir = TempDir();
        try
        {
            using var server = Start(dir, 1_000_000f); // eine Frist von Tagen vergeht in Sekunden
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            var feet = a.StartPosition.ToBlockPos();
            Wait(a, () => a.World.HasChunk(feet.Chunk), "Chunk");
            var chest = feet.Offset(2, 0, 0);
            var vessel = feet.Offset(-2, 0, 0);
            var barrel = feet.Offset(0, 0, 2);
            var fire = feet.Offset(0, 0, -2);
            var stove = feet.Offset(3, 0, 3);
            var ground = feet.Offset(-3, 0, -3);
            var kind = Stoves.Kinds.First(k => !k.Steam && k.Pots == 2);
            var stoveBlock = Stoves.Make(kind, false, 0);
            server.SetBlocks((chest.Offset(0, -1, 0), BlockIds.Stone), (chest, BlockIds.Chest),
                (vessel.Offset(0, -1, 0), BlockIds.Stone), (vessel, BlockIds.Vessel),
                (barrel.Offset(0, -1, 0), BlockIds.Stone), (barrel, BlockIds.Barrel),
                (fire.Offset(0, -1, 0), BlockIds.Stone), (fire, BlockIds.Campfire),
                (stove.Offset(0, -1, 0), BlockIds.Stone), (stove, stoveBlock),
                (ground.Offset(0, -1, 0), BlockIds.Stone), (ground, BlockIds.GroundStorage));
            Wait(a, () => a.World.GetBlock(chest) == BlockIds.Chest && a.World.GetBlock(vessel) == BlockIds.Vessel && a.World.GetBlock(barrel) == BlockIds.Barrel
                          && a.World.GetBlock(fire) == BlockIds.Campfire && a.World.GetBlock(stove) == stoveBlock && a.World.GetBlock(ground) == BlockIds.GroundStorage, "alles steht");

            // verderblich: Kraut, Umschlag, Tee, Salbe und der Topf mit Tee (im alten Zustand ohne Stempel, nur mit Portionen)
            server.PutInContainerForTest(chest, 0, S(ItemIds.HerbYarrow, 4));
            server.PutInContainerForTest(chest, 1, S(ItemIds.Poultice, 2));
            server.PutInContainerForTest(chest, 2, S(ItemIds.HerbTea, 3));
            server.PutInContainerForTest(chest, 3, S(ItemIds.WoundSalve, 2));
            server.PutInContainerForTest(chest, 4, S(ItemIds.HerbTeaPot, 1, 2));
            // haltbar
            server.PutInContainerForTest(chest, 5, S(ItemIds.LinenBandage, 3));
            server.PutInContainerForTest(chest, 6, S(ItemIds.Tincture, 2));
            server.PutInContainerForTest(chest, 7, Barrels.Bucket(ItemIds.TinctureLiquid, 10));
            server.PutInContainerForTest(chest, 8, S(ItemIds.HealingDraught, 1));
            server.PutInContainerForTest(chest, 9, S(ItemIds.HoneyBandage, 2));
            // Becher mit Tee im Vorratsgefäß, Tinktur im Fass, Topf mit Tee an den Kochstellen
            server.PutInContainerForTest(vessel, 0, S(ItemIds.HerbTea, 2));
            server.PutInContainerForTest(barrel, Barrels.LiquidSlot, S(ItemIds.TinctureLiquid, 5));
            server.PutInContainerForTest(fire, ContainerRules.OutputSlot, S(ItemIds.HerbTeaPot, 1, 2));
            server.PutInContainerForTest(stove, Stoves.PotOutputA, S(ItemIds.HerbTeaPot, 1, 2));
            server.PutInContainerForTest(ground, 0, S(ItemIds.HerbTeaPot, 1, 2));

            Assert.Eventually(() => server.ContainerSlotsForTest(chest) is { Length: > 4 } s && s[0].Id == ItemIds.Rot && s[1].Id == ItemIds.Rot && s[2].Id == ItemIds.Cup && s[3].Id == ItemIds.Bowl
                                    && s[4].Id == ItemIds.CookingPot, () => a.Poll(_ => { }), "Truhe: alles verdorben", 40000);
            var slots = server.ContainerSlotsForTest(chest);
            Assert.True(slots[0] == S(ItemIds.Rot, 2), "Kräuter: aus vier werden zwei Verdorbene");
            Assert.True(slots[1] == S(ItemIds.Rot, 2), "Umschlag: eins je Stück");
            Assert.True(slots[2] == S(ItemIds.Cup, 3), "Tee: die drei Becher bleiben");
            Assert.True(slots[3] == S(ItemIds.Bowl, 2), "Salbe: die beiden Schüsseln bleiben");
            Assert.True(slots[4] == S(ItemIds.CookingPot), "Topf mit Tee: der Topf bleibt");
            Assert.True(slots[5] == S(ItemIds.LinenBandage, 3) && slots[6] == S(ItemIds.Tincture, 2) && slots[7] == Barrels.Bucket(ItemIds.TinctureLiquid, 10)
                        && slots[8] == S(ItemIds.HealingDraught) && slots[9] == S(ItemIds.HoneyBandage, 2), "Verband, Tinktur, Eimer, Trank und Honigverband bleiben, wie sie waren");

            Assert.Eventually(() => server.ContainerSlotsForTest(vessel) is { Length: > 0 } v && v[0] == S(ItemIds.Cup, 2), () => a.Poll(_ => { }), "Vorratsgefäß: Becher mit Tee verdorben", 40000);
            Assert.Eventually(() => server.ContainerSlotsForTest(fire) is { Length: > 0 } f && f[ContainerRules.OutputSlot] == S(ItemIds.CookingPot), () => a.Poll(_ => { }), "Feuerstelle: der Topf bleibt", 40000);
            Assert.Eventually(() => server.ContainerSlotsForTest(stove) is { Length: > 0 } st && st[Stoves.PotOutputA] == S(ItemIds.CookingPot), () => a.Poll(_ => { }), "Herd: der Topf bleibt", 40000);
            Assert.Eventually(() => server.ContainerSlotsForTest(ground) is { Length: > 0 } g && g[0] == S(ItemIds.CookingPot), () => a.Poll(_ => { }), "abgestellt: der Topf bleibt", 40000);
            // die Tinktur im Fass: viele Takte später noch da
            Assert.True(server.BarrelForTest(barrel)!.Value.Liquid == S(ItemIds.TinctureLiquid, 5), "Tinktur im Fass verdirbt nicht");
        }
        finally { Cleanup(dir); }
    }

    [Test]
    public static void NothingSpoilsWhenSpoilingIsTurnedOff()
    {
        string dir = TempDir();
        try
        {
            using var server = Start(dir, 0);
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            var feet = a.StartPosition.ToBlockPos();
            Wait(a, () => a.World.HasChunk(feet.Chunk), "Chunk");
            var chest = feet.Offset(2, 0, 0);
            server.SetBlocks((chest.Offset(0, -1, 0), BlockIds.Stone), (chest, BlockIds.Chest));
            Wait(a, () => a.World.GetBlock(chest) == BlockIds.Chest, "Truhe steht");
            ItemStack[] put = [S(ItemIds.HerbYarrow, 4), S(ItemIds.Poultice, 2), S(ItemIds.HerbTea, 3), S(ItemIds.WoundSalve, 2), S(ItemIds.HerbTeaPot, 1, 3), S(ItemIds.Carrot, 4)];
            for (int i = 0; i < put.Length; i++) server.PutInContainerForTest(chest, i, put[i]);

            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 6500) { a.Poll(_ => { }); Thread.Sleep(20); } // mehr als drei Takte
            var slots = server.ContainerSlotsForTest(chest);
            for (int i = 0; i < put.Length; i++)
                Assert.True(slots[i] == put[i], $"{Name(put[i].Id)}: unverändert, ohne Stempel (hat {slots[i]})");
        }
        finally { Cleanup(dir); }
    }
}
