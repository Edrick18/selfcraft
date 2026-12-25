using System.Text.Json;
using Selfcraft.Core.Client;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Heilmittel, Teil Tinkturen und Tränke: Kräutertinktur (Bronzezeit) und Heiltrank (Eisenzeit) im Fass angesetzt, im Eimer getragen, mit
/// dem Becher geschöpft und angewendet. Schafgarbe und Lavendel baut ein anderer Teil: die Stellen, die sie als Gegenstand brauchen,
/// sind mit <see cref="ItemRegistry.Exists"/> geschützt und laufen vollständig erst nach der Zusammenführung.
/// </summary>
public static class HealingTincturesTests
{
    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    private static bool HerbsExist => ItemRegistry.Exists(ItemIds.HerbYarrow) && ItemRegistry.Exists(ItemIds.HerbLavender);

    // ---------------- Die Gegenstände ----------------

    [Test]
    public static void TinctureAndDraughtHaveTheirEffectsEpochsAndNames()
    {
        var tincture = ItemRegistry.Get(ItemIds.Tincture);
        var draught = ItemRegistry.Get(ItemIds.HealingDraught);
        Assert.True(tincture is { Name: "Kräutertinktur", Food: null, Heal: not null } && draught is { Name: "Heiltrank", Food: null, Heal: not null }, "beide heilen und sind keine Nahrung");
        var t = tincture.Heal!;
        var d = draught.Heal!;
        Assert.True(t is { Instant: 3.5f, Over: 4, Seconds: 14, Alcohol: 0.08f, Epoch: Epoch.Bronze } && t.UseSeconds == 1.8f, "Tinktur: 3,5 sofort, 4 über 14 s, wenig Rausch, Bronzezeit");
        Assert.True(d is { Instant: 3.5f, Over: 5.5f, Seconds: 22, Alcohol: 0.04f, Epoch: Epoch.Iron } && d.UseSeconds == 1.8f, "Trank: 3,5 sofort, 5,5 über 22 s, noch weniger Rausch, Eisenzeit");
        Assert.True(t.Leftover == ItemIds.Cup && d.Leftover == ItemIds.Cup, "der Becher bleibt übrig");
        Assert.True(tincture.Heal!.Total <= Healing.PoolCap && draught.Heal!.Total <= Healing.PoolCap, "mehr als der Vorrat fasst bringt keiner");
        Assert.True(d.Total > t.Total && d.Seconds > t.Seconds && d.Alcohol < t.Alcohol, "der Trank heilt mehr, länger und steigt weniger zu Kopf");
        Assert.True(Healing.OfEpoch(Epoch.Bronze).Any(x => x.Id == ItemIds.Tincture) && Healing.OfEpoch(Epoch.Iron).Any(x => x.Id == ItemIds.HealingDraught), "je Epoche gelistet");
        Assert.True(tincture.MaxStack == 8 && draught.MaxStack == 8, "wie die anderen Becher");
        Assert.True(Drinks.ByCup(ItemIds.Tincture) is null && Drinks.ByCup(ItemIds.HealingDraught) is null, "kein Getränk der Tabelle");
        Assert.True(!Farming.IsPerishable(ItemIds.Tincture) && !Farming.IsPerishable(ItemIds.HealingDraught), "verdirbt nicht");
        string text = ItemRegistry.Describe(S(ItemIds.Tincture), 0);
        Assert.True(text.Contains($"heilt {3.5f:0.#} sofort") && text.Contains("dazu 4 über 14 s") && text.Contains("Kräutertinktur"), $"Beschreibung: {text}");
        Assert.True(Healing.Source(ItemIds.Tincture) is null && Healing.Source(ItemIds.HealingDraught) is null, "alles wird im Fass hergestellt");
    }

    [Test]
    public static void TheDraughtCostsMoreThanTheTincture()
    {
        var herbs = Barrels.For(ItemIds.VodkaLiquid, ItemIds.HerbYarrow)!;
        var lavender = Barrels.For(ItemIds.HoneyTinctureLiquid, ItemIds.HerbLavender)!;
        var honey = Barrels.For(ItemIds.TinctureLiquid, ItemIds.Honeycomb)!;
        int tinctureHerbs = herbs.ItemsPerLiter, draughtHerbs = tinctureHerbs + lavender.ItemsPerLiter;
        Assert.True(draughtHerbs > tinctureHerbs, $"mehr Kräuter: {draughtHerbs} gegen {tinctureHerbs} je Liter");
        Assert.True(honey.ItemsPerLiter == 2 && honey.ItemsPerLiter < Drinks.CombsPerLiter, "zwei Waben je Liter Tinktur, eine weniger als für einen Liter gepressten Honig");
        Assert.Equal(tinctureHerbs, Barrels.For(ItemIds.VodkaLiquid, ItemIds.HerbLavender)!.ItemsPerLiter, "Schafgarbe und Lavendel sind gleich gut");
        Assert.True(HealingTinctures.DraughtHeal.Total > HealingTinctures.TinctureHeal.Total, "dafür heilt er mehr");
    }

    // ---------------- Das Fass ----------------

    [Test]
    public static void TheBarrelRecipesMakeTinctureThenHoneyTinctureThenDraught()
    {
        int herbs = HealingTinctures.HerbsPerLiter, combs = HealingTinctures.CombsPerLiter, lavender = HealingTinctures.LavenderPerLiter;
        // Wodka und Kraut: je Liter Wodka eine Handvoll, ganz oder gar nicht; aus jedem Liter werden zwei
        int yield = HealingTinctures.YieldPerLiter;
        foreach (ushort herb in new[] { ItemIds.HerbYarrow, ItemIds.HerbLavender })
        {
            Assert.True(Barrels.For(ItemIds.VodkaLiquid, herb) is { ItemsPerLiter: var per, OutLiquid: ItemIds.TinctureLiquid, OutPerLiter: var made } && per == herbs && made == yield, "Wodka und Kraut ergeben Tinktur, doppelt so viel");
            ItemStack[] barrel = [S(herb, herbs * 6 - 1), ItemStack.Empty, S(ItemIds.VodkaLiquid, 6)];
            Assert.True(!Barrels.Convert(barrel), "für sechs Liter Wodka fehlt eins");
            barrel[Barrels.InputSlot] = S(herb, herbs * 6 + 3);
            Assert.True(!Barrels.Mix(barrel), "Kräuter müssen erst ziehen");
            Assert.True(Barrels.Convert(barrel) && barrel[Barrels.LiquidSlot] == S(ItemIds.TinctureLiquid, 6 * yield) && barrel[Barrels.InputSlot] == S(herb, 3)
                        && barrel[Barrels.OutputSlot].IsEmpty, "aus 6 l Wodka 12 l Tinktur, 3 Kräuter übrig");
        }

        // Tinktur und Honigwaben: Honigtinktur; Honigtinktur und Lavendel: Heiltrank
        ItemStack[] second = [S(ItemIds.Honeycomb, combs * 4), ItemStack.Empty, S(ItemIds.TinctureLiquid, 4)];
        Assert.True(Barrels.Mix(second) && second[Barrels.LiquidSlot] == S(ItemIds.HoneyTinctureLiquid, 4) && second[Barrels.InputSlot].IsEmpty, "4 l Honigtinktur");
        second[Barrels.InputSlot] = S(ItemIds.HerbLavender, lavender * 4 + 1);
        Assert.True(!Barrels.Mix(second) && Barrels.Convert(second) && second[Barrels.LiquidSlot] == S(ItemIds.DraughtLiquid, 4) && second[Barrels.InputSlot] == S(ItemIds.HerbLavender, 1), "4 l Heiltrank, 1 Lavendel übrig");

        // nur diese Wege: nichts anderes wird daraus
        Assert.True(Barrels.For(ItemIds.VodkaLiquid, ItemIds.Honeycomb) is null, "Wodka und Honigwaben allein: nichts");
        Assert.True(Barrels.For(ItemIds.BeerLiquid, ItemIds.HerbYarrow) is null && Barrels.For(ItemIds.WaterLiquid, ItemIds.HerbLavender) is null, "Bier und Wasser nehmen keine Kräuter");
        Assert.True(Barrels.For(ItemIds.TinctureLiquid, ItemIds.HerbYarrow) is null && Barrels.For(ItemIds.TinctureLiquid, ItemIds.HerbLavender) is null, "die Tinktur braucht erst den Honig");
        Assert.True(Barrels.For(ItemIds.HoneyTinctureLiquid, ItemIds.HerbYarrow) is null && Barrels.For(ItemIds.HoneyTinctureLiquid, ItemIds.Honeycomb) is null, "die Honigtinktur braucht Lavendel");
        Assert.True(Barrels.For(ItemIds.DraughtLiquid, ItemIds.Honeycomb) is null && Barrels.For(ItemIds.DraughtLiquid, ItemIds.HerbLavender) is null, "der Trank ist fertig");
        Assert.True(Barrels.IsIngredient(ItemIds.HerbYarrow) && Barrels.IsIngredient(ItemIds.HerbLavender) && Barrels.IsIngredient(ItemIds.Honeycomb), "die Zutaten kommen ins Zutatenfeld");
        if (HerbsExist)
            Assert.True(ContainerRules.Accepts(ContainerKind.Barrel, Barrels.InputSlot, ItemIds.HerbYarrow)
                        && ContainerRules.Accepts(ContainerKind.Barrel, Barrels.InputSlot, ItemIds.HerbLavender), "das Fenster nimmt die Kräuter an");
    }

    [Test]
    public static void HoneyFromTheBucketBlendsIntoTheTinctureForTheWholeBarrel()
    {
        Assert.True(Barrels.Blends.Any(b => b is { Tank: ItemIds.TinctureLiquid, Pour: ItemIds.HoneyLiquid, Out: ItemIds.HoneyTinctureLiquid, PerLiter: 1 }), "Honig in Tinktur: ein Liter je Liter");
        var honey = Barrels.Bucket(ItemIds.HoneyLiquid, 10);
        // genug: die ganze Tinktur wird zu Honigtinktur, der Rest bleibt im Eimer
        ItemStack[] barrel = [ItemStack.Empty, ItemStack.Empty, S(ItemIds.TinctureLiquid, 6)];
        Assert.Equal(6, Barrels.BlendNeed(barrel[Barrels.LiquidSlot], ItemIds.HoneyLiquid), "sechs Liter Tinktur brauchen sechs Liter Honig");
        Assert.True(Barrels.UseBucket(barrel, honey) is { Id: ItemIds.BucketHoney, Data: 4 } && barrel[Barrels.LiquidSlot] == S(ItemIds.HoneyTinctureLiquid, 6), "6 l Honigtinktur, 4 l Honig übrig");
        // genau so viel: der Eimer ist danach leer
        barrel[Barrels.LiquidSlot] = S(ItemIds.TinctureLiquid, 10);
        Assert.True(Barrels.UseBucket(barrel, honey) is { Id: ItemIds.Bucket } && barrel[Barrels.LiquidSlot] == S(ItemIds.HoneyTinctureLiquid, 10), "genau ein Eimer");
        // zu wenig oder mehr als ein Eimer fasst: es bleibt, wie es ist
        barrel[Barrels.LiquidSlot] = S(ItemIds.TinctureLiquid, 12);
        Assert.True(Barrels.UseBucket(barrel, honey) is null && barrel[Barrels.LiquidSlot] == S(ItemIds.TinctureLiquid, 12) && Barrels.BlendNeed(barrel[Barrels.LiquidSlot], ItemIds.HoneyLiquid) == 12,
            "12 l Tinktur brauchen mehr als einen Eimer");
        barrel[Barrels.LiquidSlot] = S(ItemIds.TinctureLiquid, 6);
        Assert.True(Barrels.UseBucket(barrel, Barrels.Bucket(ItemIds.HoneyLiquid, 5)) is null && barrel[Barrels.LiquidSlot] == S(ItemIds.TinctureLiquid, 6), "5 l Honig reichen für 6 l nicht");
        // was sich nicht mischt, mischt sich nicht
        foreach (var other in new[] { ItemIds.WaterLiquid, ItemIds.VodkaLiquid, ItemIds.HoneyTinctureLiquid, ItemIds.DraughtLiquid })
        {
            ItemStack[] tank = [ItemStack.Empty, ItemStack.Empty, S(other, 3)];
            Assert.True(Barrels.BlendNeed(tank[Barrels.LiquidSlot], ItemIds.HoneyLiquid) == 0 && Barrels.UseBucket(tank, honey) is null, $"Honig in {Barrels.LiquidName(other)}: nichts");
        }
        ItemStack[] sweet = [ItemStack.Empty, ItemStack.Empty, S(ItemIds.HoneyLiquid, 3)];
        Assert.True(Barrels.UseBucket(sweet, Barrels.Bucket(ItemIds.TinctureLiquid, 5)) is null && sweet[Barrels.LiquidSlot] == S(ItemIds.HoneyLiquid, 3), "Tinktur in Honig: nichts");
        Assert.Equal(0, Barrels.BlendNeed(ItemStack.Empty, ItemIds.HoneyLiquid), "ins leere Fass wird nur gegossen");
        ItemStack[] none = [ItemStack.Empty, ItemStack.Empty, ItemStack.Empty];
        Assert.True(Barrels.UseBucket(none, honey) is { Id: ItemIds.Bucket } && none[Barrels.LiquidSlot] == S(ItemIds.HoneyLiquid, 10), "ins leere Fass geht Honig wie sonst");
    }

    [Test]
    public static void OneLiterOfVodkaMakesTwoCupsAndTheBarrelTakesOnlyHalfAsMuchVodka()
    {
        int herbs = HealingTinctures.HerbsPerLiter, combs = HealingTinctures.CombsPerLiter, lavender = HealingTinctures.LavenderPerLiter, yield = HealingTinctures.YieldPerLiter;
        Assert.Equal(2, yield, "aus einem Liter Wodka werden zwei Becher (vorläufig, von Claude gesetzt)");

        // ein Liter Wodka: zwei Liter Tinktur, also zwei Becher; über die Honigtinktur bis zum Heiltrank bleibt es bei zwei Litern
        ItemStack[] one = [S(ItemIds.HerbYarrow, herbs), ItemStack.Empty, S(ItemIds.VodkaLiquid, 1)];
        Assert.True(Barrels.Convert(one) && one[Barrels.LiquidSlot] == S(ItemIds.TinctureLiquid, 2) && one[Barrels.InputSlot].IsEmpty, "1 l Wodka mit zwei Kräutern: 2 l Tinktur");
        one[Barrels.InputSlot] = S(ItemIds.Honeycomb, combs * 2 - 1);
        Assert.True(!Barrels.Mix(one), "für zwei Liter Tinktur fehlt eine Wabe");
        one[Barrels.InputSlot] = S(ItemIds.Honeycomb, combs * 2);
        Assert.True(Barrels.Mix(one) && one[Barrels.LiquidSlot] == S(ItemIds.HoneyTinctureLiquid, 2), "2 l Honigtinktur: der Honig je Liter, nicht je Liter Wodka");
        one[Barrels.InputSlot] = S(ItemIds.HerbLavender, lavender * 2);
        Assert.True(Barrels.Convert(one) && one[Barrels.LiquidSlot] == S(ItemIds.DraughtLiquid, 2), "2 l Heiltrank aus dem einen Liter Wodka");

        // Fassungsvermögen: der Wodka wird zu doppelt so viel, also passen 25 l hinein; alles andere weiter 50 l
        Assert.Equal(Barrels.Liters / yield, Barrels.CapacityOf(ItemIds.VodkaLiquid), "vom Wodka fasst das Fass die Hälfte");
        foreach (ushort other in new[] { ItemIds.WaterLiquid, ItemIds.TinctureLiquid, ItemIds.HoneyTinctureLiquid, ItemIds.DraughtLiquid, ItemIds.HoneyLiquid, ItemIds.BeerLiquid, ItemIds.MilkLiquid })
            Assert.Equal(Barrels.Liters, Barrels.CapacityOf(other), $"{Barrels.LiquidName(other)}: ein ganzes Fass");
        ItemStack[] full = [S(ItemIds.HerbLavender, herbs * 25), ItemStack.Empty, S(ItemIds.VodkaLiquid, 25)];
        Assert.True(Barrels.Convert(full) && full[Barrels.LiquidSlot] == S(ItemIds.TinctureLiquid, Barrels.Liters) && full[Barrels.InputSlot].IsEmpty, "25 l Wodka geben genau ein volles Fass");
        // mehr Wodka, als das Ergebnis fasst (etwa aus einem alten Stand): es wird nichts gemischt, das Fass läuft nicht über
        ItemStack[] over = [S(ItemIds.HerbLavender, herbs * 26), ItemStack.Empty, S(ItemIds.VodkaLiquid, 26)];
        Assert.True(!Barrels.Convert(over) && over[Barrels.LiquidSlot] == S(ItemIds.VodkaLiquid, 26) && over[Barrels.InputSlot] == S(ItemIds.HerbLavender, herbs * 26), "26 l Wodka bleiben, wie sie sind");

        // der Eimer füllt den Wodka nur bis 25 l; Wasser bis 50
        ItemStack[] tank = [ItemStack.Empty, ItemStack.Empty, S(ItemIds.VodkaLiquid, 20)];
        Assert.True(Barrels.UseBucket(tank, Barrels.Bucket(ItemIds.VodkaLiquid, 10)) is { Id: ItemIds.BucketVodka, Data: 5 } && tank[Barrels.LiquidSlot] == S(ItemIds.VodkaLiquid, 25), "20 l Wodka und 5 l dazu: voll, 5 l bleiben im Eimer");
        Assert.True(Barrels.UseBucket(tank, Barrels.Bucket(ItemIds.VodkaLiquid, 5)) is null && tank[Barrels.LiquidSlot] == S(ItemIds.VodkaLiquid, 25), "bei 25 l Wodka geht nichts mehr hinein");
        ItemStack[] water = [ItemStack.Empty, ItemStack.Empty, S(ItemIds.WaterLiquid, 45)];
        Assert.True(Barrels.UseBucket(water, Barrels.Bucket(ItemIds.WaterLiquid, 10)) is { Id: ItemIds.BucketWater, Data: 5 } && water[Barrels.LiquidSlot] == S(ItemIds.WaterLiquid, 50), "Wasser: weiter bis 50 l");
        ItemStack[] leer = [ItemStack.Empty, ItemStack.Empty, ItemStack.Empty];
        Assert.True(Barrels.UseBucket(leer, Barrels.Bucket(ItemIds.VodkaLiquid, 10)) is { Id: ItemIds.Bucket } && leer[Barrels.LiquidSlot] == S(ItemIds.VodkaLiquid, 10), "ins leere Fass geht ein ganzer Eimer");
    }

    [Test]
    public static void LiquidsTravelInTheBucketAndAreNotDrinks()
    {
        foreach (var brew in HealingTinctures.All)
        {
            Assert.True(Barrels.IsLiquid(brew.Liquid) && Barrels.IsBucket(brew.Bucket) && Barrels.LiquidName(brew.Liquid) == brew.Name, $"{brew.Name}: Flüssigkeit, Eimer und Name");
            var full = Barrels.Bucket(brew.Liquid, 7);
            Assert.True(full is { Data: 7 } && full.Id == brew.Bucket && Barrels.LiquidIn(full.Id) == brew.Liquid && Barrels.LitersIn(full) == 7, $"{brew.Name}: Eimer mit 7 l");
            Assert.True(Drinks.ByLiquid(brew.Liquid) is null && Drinks.ByBucket(brew.Bucket) is null, $"{brew.Name}: kein Getränk der Tabelle");
            Assert.True(!ItemCatalog.Listed.Any(d => d.Id == brew.Liquid || d.Id == brew.Bucket), $"{brew.Name}: Flüssigkeit und Eimer stehen nicht in der Liste");
            Assert.True(ItemRegistry.Get(brew.Bucket).MaxStack == 1 && ItemRegistry.Get(brew.Bucket).Food is null && ItemRegistry.Get(brew.Liquid).Food is null, $"{brew.Name}: Eimer einzeln, nichts zu essen");
            ushort page = brew.Cup != 0 ? brew.Cup : ItemIds.HealingDraught;
            Assert.Equal(page, Lexicon.ItemFor(brew.Bucket), $"{brew.Name}: die Hilfe zum Eimer führt zum Becher");
            Assert.Equal(page, Lexicon.ItemFor(brew.Liquid), $"{brew.Name}: die Hilfe zur Flüssigkeit auch");

            // ins leere Fass gießen, mit dem leeren Eimer wieder herausschöpfen
            ItemStack[] empty = [ItemStack.Empty, ItemStack.Empty, ItemStack.Empty];
            Assert.True(Barrels.UseBucket(empty, full) is { Id: ItemIds.Bucket } && empty[Barrels.LiquidSlot] == S(brew.Liquid, 7), $"{brew.Name}: ins leere Fass");
            Assert.True(Barrels.UseBucket(empty, S(ItemIds.Bucket)) is { } back && back.Id == brew.Bucket && back.Data == 7 && empty[Barrels.LiquidSlot].IsEmpty, $"{brew.Name}: wieder herausgeschöpft");
            // keine Mischung mit anderem
            foreach (ushort other in new[] { ItemIds.WaterLiquid, ItemIds.VodkaLiquid, ItemIds.BeerLiquid })
            {
                ItemStack[] mixed = [ItemStack.Empty, ItemStack.Empty, S(other, 5)];
                Assert.True(Barrels.UseBucket(mixed, full) is null, $"{brew.Name} mischt sich nicht mit {Barrels.LiquidName(other)}");
            }
        }
        Assert.True(Barrels.UseBucket([ItemStack.Empty, ItemStack.Empty, S(ItemIds.TinctureLiquid, 5)], Barrels.Bucket(ItemIds.DraughtLiquid, 5)) is null, "Tinktur und Trank mischen sich nicht");
    }

    [Test]
    public static void LiquidsAndBucketsSurviveSavingAndLoading()
    {
        var pos = new BlockPos(3, 70, 4);
        var barrel = new BlockContainer(pos, ContainerKind.Barrel);
        barrel.Slots[Barrels.LiquidSlot] = S(ItemIds.HoneyTinctureLiquid, 12);
        barrel.Slots[Barrels.InputSlot] = S(ItemIds.Honeycomb, 5);
        string json = JsonSerializer.Serialize(new List<SavedContainer> { SavedContainer.From(barrel) });
        var loaded = JsonSerializer.Deserialize<List<SavedContainer>>(json)![0].ToContainer()!;
        Assert.True(loaded.Kind == ContainerKind.Barrel && loaded.Slots[Barrels.LiquidSlot] == S(ItemIds.HoneyTinctureLiquid, 12)
                    && loaded.Slots[Barrels.InputSlot] == S(ItemIds.Honeycomb, 5), "das Fass behält Flüssigkeit und Zutat");

        // Eimer und Becher im Inventar behalten ihre Liter
        var inv = new Inventory();
        inv.SetSlot(0, Barrels.Bucket(ItemIds.TinctureLiquid, 7));
        inv.SetSlot(1, Barrels.Bucket(ItemIds.DraughtLiquid, 10));
        inv.SetSlot(2, Barrels.Bucket(ItemIds.HoneyTinctureLiquid, 3));
        inv.SetSlot(3, S(ItemIds.Tincture, 3));
        inv.SetSlot(4, S(ItemIds.HealingDraught, 2));
        var data = JsonSerializer.Deserialize<PlayerData>(JsonSerializer.Serialize(PlayerData.From(new Vec3d(0, 0, 0), 0, 0, inv,
            new Vitals(new WorldSettings()))))!;
        var back = new Inventory();
        data.ApplyTo(back, new Vitals(new WorldSettings()));
        Assert.True(back[0] is { Id: ItemIds.BucketTincture, Data: 7 } && back[1] is { Id: ItemIds.BucketDraught, Data: 10 } && back[2] is { Id: ItemIds.BucketHoneyTincture, Data: 3 }, "Eimer mit ihren Litern");
        Assert.True(back[3] == S(ItemIds.Tincture, 3) && back[4] == S(ItemIds.HealingDraught, 2), "Becher mit Tinktur und Trank");
        Assert.True(Barrels.LitersIn(back[0]) == 7 && Barrels.LiquidIn(back[1].Id) == ItemIds.DraughtLiquid, "die Flüssigkeit im Eimer stimmt");
    }

    // ---------------- Nachschlagewerk ----------------

    [Test]
    public static void TheCatalogKnowsTheWaysInTheBarrel()
    {
        Assert.True(ItemCatalog.Listed.Any(d => d.Id == ItemIds.Tincture) && ItemCatalog.Listed.Any(d => d.Id == ItemIds.HealingDraught), "beide Becher stehen im Nachschlagewerk");
        foreach (ushort herb in new[] { ItemIds.HerbYarrow, ItemIds.HerbLavender })
            Assert.True(ItemCatalog.ProcessesFor(ItemIds.Tincture).Any(p => p.Station == ContainerKind.Barrel && p.Input == herb && p.Verb == "ansetzen"
                                                                          && p.InputCount == HealingTinctures.HerbsPerLiter && p.OutputCount == HealingTinctures.YieldPerLiter
                                                                          && p.Needs == ItemIds.Cup && p.Note.Contains("Wodka") && p.Note.Contains($"{HealingTinctures.YieldPerLiter} Becher")),
                "Tinktur: Wodka und Kraut im Fass, die Karte zeigt die zwei Becher");
        Assert.True(ItemCatalog.ProcessesFor(ItemIds.HealingDraught).Any(p => p.Input == ItemIds.Honeycomb && p.InputCount == HealingTinctures.CombsPerLiter && p.Note.Contains("Honigtinktur")), "Trank: erst die Honigwaben");
        Assert.True(ItemCatalog.ProcessesFor(ItemIds.HealingDraught).Any(p => p.Input == ItemIds.BucketHoney && p.Note.Contains("Eimer") && p.Note.Contains("Honigtinktur")), "Trank: oder Honig im Eimer");
        Assert.True(ItemCatalog.ProcessesFor(ItemIds.HealingDraught).Any(p => p.Input == ItemIds.HerbLavender && p.InputCount == HealingTinctures.LavenderPerLiter && p.Verb == "ansetzen"), "Trank: dann der Lavendel");
        // die Schritte zu den Flüssigkeiten kommen aus der Fass-Tabelle
        Assert.True(ItemCatalog.ProcessesFor(ItemIds.TinctureLiquid).Count(p => p.Station == ContainerKind.Barrel && p.Verb == "ansetzen") == 2, "zwei Wege zur Tinktur (Schafgarbe oder Lavendel)");
        Assert.True(ItemCatalog.ProcessesFor(ItemIds.TinctureLiquid).All(p => p.OutputCount == HealingTinctures.YieldPerLiter && p.Note.Contains($"aus 1 l werden {HealingTinctures.YieldPerLiter} l")),
            "die Karte der Flüssigkeit sagt, dass aus einem Liter Wodka zwei werden");
        Assert.True(ItemCatalog.ProcessesFor(ItemIds.HoneyTinctureLiquid).Any(p => p.Input == ItemIds.Honeycomb && p.Note.Contains("Kräutertinktur")), "Weg zur Honigtinktur");
        Assert.True(ItemCatalog.ProcessesFor(ItemIds.DraughtLiquid).Any(p => p.Input == ItemIds.HerbLavender && p.Note.Contains("Honigtinktur")), "Weg zum Trank");
        Assert.True(ItemCatalog.ProcessesUsing(ItemIds.HerbLavender).Count(p => p.Station == ContainerKind.Barrel) >= 2, "Lavendel wird im Fass gebraucht");
        Assert.True(ItemCatalog.ProcessesUsing(ItemIds.Honeycomb).Any(p => p.Output == ItemIds.HoneyTinctureLiquid), "Honigwaben auch");
        foreach (ushort cup in new[] { ItemIds.Tincture, ItemIds.HealingDraught })
        {
            Assert.True(Lexicon.Find(Lexicon.ItemPageId(cup)) is { } page && page.Parts.Any(p => p.Kind == PartKind.Recipes), "Seite mit Herstellung");
            Assert.True(ItemCatalog.ProcessesFor(cup).All(p => p.Needs == ItemIds.Cup), "der Tonbecher schöpft");
        }
    }

    // ---------------- Symbole ----------------

    [Test]
    public static void AllIconsArePaintedAndDifferent()
    {
        ushort[] items = [ItemIds.Tincture, ItemIds.HealingDraught, .. HealingTinctures.All.SelectMany(b => new[] { b.Liquid, b.Bucket })];
        for (int k = 0; k <= 10; k++)
        {
            int tile = HealingTinctures.Tile(k);
            var fine = TextureAtlas.BuildTileRgba(tile);
            int colors = Enumerable.Range(0, fine.Length / 4).Select(i => (fine[i * 4], fine[i * 4 + 1], fine[i * 4 + 2], fine[i * 4 + 3])).Distinct().Count();
            Assert.True(colors >= 12, $"Kachel {k}: gemalt, nicht der Platzhalter ({colors} Farben)");
        }
        var seen = new HashSet<string>();
        for (int k = 0; k <= 10; k++) Assert.True(seen.Add(Convert.ToBase64String(TextureAtlas.BuildTileRgba(HealingTinctures.Tile(k)))), $"Kachel {k}: eigenes Bild");
        foreach (ushort id in items)
        {
            int tile = ItemRegistry.Get(id).Tile;
            Assert.True(tile >= HealingTinctures.Tile(0) && tile <= HealingTinctures.Tile(7), $"{ItemRegistry.Get(id).Name}: Kachel im Bereich der Tinkturen");
            int Solid(byte[] rgba) => Enumerable.Range(0, rgba.Length / 4).Count(i => rgba[i * 4 + 3] >= 128);
            Assert.True(Solid(TextureAtlas.BuildTileRgba(tile)) is >= 150 and < 800 && Solid(TextureAtlas.BuildGridRgba(tile)) >= 25, $"{ItemRegistry.Get(id).Name}: Bild mit Umriss");
        }
        Assert.True(items.Select(i => ItemRegistry.Get(i).Tile).Distinct().Count() == items.Length, "jeder Gegenstand hat seine eigene Kachel");
        foreach (var brew in HealingTinctures.All)
            Assert.True(brew.TopTile == HealingTinctures.Tile(HealingTinctures.TopTile0 + brew.Index), $"{brew.Name}: Oberfläche");
        Assert.True(HealingTinctures.TopTileOfCup(ItemIds.Tincture) >= 0 && HealingTinctures.TopTileOfCup(ItemIds.HealingDraught) >= 0 && HealingTinctures.TopTileOfCup(ItemIds.Cup) < 0, "Oberfläche nur für die Heilbecher");
    }

    // ---------------- Auf dem Server ----------------

    /// <summary>Vom Eimer ins Fass, vom Fass in den Becher und vom Becher in den Körper.</summary>
    [Test]
    public static void FromBucketToCupToHealingOnTheServer()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk) && a.Stats is not null, Pump, "Chunk und Werte");
            var one = feet.Offset(2, 0, 0);
            var two = feet.Offset(-2, 0, 0);
            var three = feet.Offset(0, 0, 2);
            server.SetBlocks((one.Offset(0, -1, 0), BlockIds.Stone), (one, BlockIds.Barrel), (two.Offset(0, -1, 0), BlockIds.Stone), (two, BlockIds.Barrel),
                (three.Offset(0, -1, 0), BlockIds.Stone), (three, BlockIds.Barrel));
            Assert.Eventually(() => a.World.GetBlock(one) == BlockIds.Barrel && a.World.GetBlock(two) == BlockIds.Barrel && a.World.GetBlock(three) == BlockIds.Barrel, Pump, "Fässer");

            void Hold(ItemStack stack)
            {
                server.ClearInventoryForTest("Anna");
                server.SetSlotForTest("Anna", 0, stack);
                a.SelectSlot(0);
                Assert.Eventually(() => a.Inventory[0].Id == stack.Id && a.Inventory[0].Count == stack.Count && a.Inventory[0].Data == stack.Data, Pump, "in der Hand");
            }
            (ItemStack Input, ItemStack Output, ItemStack Liquid) Barrel(BlockPos p) => server.BarrelForTest(p)!.Value;

            // Tinktur in den Eimer, den Eimer ins Fass; mit dem Becher schöpfen
            Hold(Barrels.Bucket(ItemIds.TinctureLiquid, 10));
            a.UseBlock(one, false);
            Assert.Eventually(() => Barrel(one).Liquid == S(ItemIds.TinctureLiquid, 10) && a.Inventory[0].Id == ItemIds.Bucket, Pump, "Tinktur im Fass");
            Hold(S(ItemIds.Cup, 2));
            a.UseBlock(one, false);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Tincture) == 1 && a.Inventory.CountOf(ItemIds.Cup) == 1 && Barrel(one).Liquid.Count == 9, Pump, "ein Becher Tinktur, ein Liter weniger");
            Assert.Equal(0, a.Inventory.CountOf(ItemIds.CupVodka), "nichts von den Getränken");

            // Honigwaben dazu: Honigtinktur, die man nicht schöpft
            server.PutInContainerForTest(one, Barrels.InputSlot, S(ItemIds.Honeycomb, HealingTinctures.CombsPerLiter * 9 + 2));
            Assert.Eventually(() => Barrel(one) is { Liquid: { Id: ItemIds.HoneyTinctureLiquid, Count: 9 }, Input: { Id: ItemIds.Honeycomb, Count: 2 } }, Pump, "Honigtinktur");
            Hold(S(ItemIds.Cup));
            a.UseBlock(one, false);
            HealingHerbsTests.CaughtUp(a);
            Assert.True(Barrel(one).Liquid.Count == 9 && a.Inventory[0] == S(ItemIds.Cup) && a.Inventory.CountOf(ItemIds.Tincture) == 0, "Honigtinktur lässt sich nicht schöpfen");
            Hold(Barrels.Bucket(ItemIds.WaterLiquid, 3));
            a.UseBlock(one, false);
            HealingHerbsTests.CaughtUp(a);
            Assert.True(Barrel(one).Liquid is { Id: ItemIds.HoneyTinctureLiquid, Count: 9 } && a.Inventory[0].Id == ItemIds.BucketWater, "kein Wasser dazu");

            // der Lavendel zum Schluss (mit den Kräutern des anderen Teils): Heiltrank
            if (HerbsExist)
            {
                server.PutInContainerForTest(one, Barrels.InputSlot, S(ItemIds.HerbLavender, HealingTinctures.LavenderPerLiter * 9));
                BrewingTests.Ripen(server, one, HealingTinctures.SteepHours, Pump);
                Assert.Eventually(() => Barrel(one).Liquid is { Id: ItemIds.DraughtLiquid, Count: 9 }, Pump, "Heiltrank");
            }

            // das dritte Fass: Honig aus dem Eimer statt der Waben; erst reicht er nicht, dann ja
            Hold(Barrels.Bucket(ItemIds.TinctureLiquid, 8));
            a.UseBlock(three, false);
            Assert.Eventually(() => Barrel(three).Liquid == S(ItemIds.TinctureLiquid, 8), Pump, "Tinktur im dritten Fass");
            Hold(Barrels.Bucket(ItemIds.HoneyLiquid, 5));
            a.UseBlock(three, false);
            HealingHerbsTests.CaughtUp(a);
            Assert.True(Barrel(three).Liquid == S(ItemIds.TinctureLiquid, 8) && a.Inventory[0] is { Id: ItemIds.BucketHoney, Data: 5 }, "5 l Honig reichen für 8 l nicht");
            Hold(Barrels.Bucket(ItemIds.HoneyLiquid, 10));
            a.UseBlock(three, false);
            Assert.Eventually(() => Barrel(three).Liquid == S(ItemIds.HoneyTinctureLiquid, 8) && a.Inventory[0] is { Id: ItemIds.BucketHoney, Data: 2 }, Pump, "Honigtinktur, 2 l Honig im Eimer");
            if (HerbsExist)
            {
                server.PutInContainerForTest(three, Barrels.InputSlot, S(ItemIds.HerbLavender, HealingTinctures.LavenderPerLiter * 8));
                BrewingTests.Ripen(server, three, HealingTinctures.SteepHours, Pump);
                Assert.Eventually(() => Barrel(three).Liquid is { Id: ItemIds.DraughtLiquid, Count: 8 }, Pump, "Heiltrank aus Honig im Eimer");
            }

            // das zweite Fass: Heiltrank aus dem Eimer, dann geschöpft
            Hold(Barrels.Bucket(ItemIds.DraughtLiquid, 4));
            a.UseBlock(two, false);
            Assert.Eventually(() => Barrel(two).Liquid == S(ItemIds.DraughtLiquid, 4), Pump, "Heiltrank im zweiten Fass");
            Hold(S(ItemIds.Cup));
            a.UseBlock(two, false);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.HealingDraught) == 1 && Barrel(two).Liquid.Count == 3, Pump, "ein Becher Heiltrank");

            // anwenden: Tinktur zuerst; bei vollem Leben bleibt sie liegen
            server.ClearInventoryForTest("Anna");
            server.SetSlotForTest("Anna", 0, S(ItemIds.Tincture, 2));
            server.SetSlotForTest("Anna", 1, S(ItemIds.HealingDraught, 1));
            a.SelectSlot(0);
            Assert.Eventually(() => a.Inventory[0] == S(ItemIds.Tincture, 2) && a.Stats is { Drunk: 0 }, Pump, "Tinktur in der Hand");
            float satiety = a.Stats!.Satiety;
            a.Eat();
            HealingHerbsTests.CaughtUp(a); // erst wenn der Server die Anwendung gelesen hat, gilt „bleibt liegen“ (sonst träfe sie das gesetzte Leben)
            Assert.True(a.Inventory[0] == S(ItemIds.Tincture, 2), "bei vollem Leben bleibt sie liegen");
            server.SetHealthForTest("Anna", 3);
            Assert.Eventually(() => a.Stats is { Health: < 3.6f }, Pump, "verletzt");
            a.Eat();
            Assert.Eventually(() => a.Inventory[0] == S(ItemIds.Tincture, 1) && a.Inventory.CountOf(ItemIds.Cup) == 1
                                    && a.Stats is { Health: > 6.4f and < 8, Regen: > 3f, Drunk: > 0.07f and < 0.09f }, Pump, "dreieinhalb sofort, vier warten, der Becher kommt zurück, wenig Rausch");
            Assert.True(System.Math.Abs(a.Stats!.Satiety - satiety) < 20, "Tinktur sättigt nicht");

            // dann der Trank: mehr sofort und mehr im Vorrat; die Pause nach der Tinktur (0,8 s Servertakt, unter Last länger) wird nicht erschlafen: bis es klappt, noch einmal
            HealingHerbsTests.CaughtUp(a); // alle Meldungen zur Tinktur sind da, keine setzt die Auswahl später zurück
            a.SelectSlot(1);
            Assert.Eventually(() => a.Inventory.SelectedStack == S(ItemIds.HealingDraught), Pump, "Trank in der Hand");
            Assert.Eventually(() => { a.Eat(); return a.Inventory.CountOf(ItemIds.HealingDraught) == 0; }, Pump, "Trank angewendet");
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.HealingDraught) == 0 && a.Inventory.CountOf(ItemIds.Cup) == 2
                                    && a.Stats is { Health: > 9.9f, Regen: > 7f, Drunk: > 0.1f and < 0.14f }, Pump, "dreieinhalb sofort, fünfeinhalb warten, noch ein Becher zurück");
        }
        finally { Directory.Delete(dir, true); }
    }

    /// <summary>Wodka im Eimer ins Fass, Kräuter dazu: aus einem Liter werden zwei Becher; das Fass fasst vom Wodka nur 25 l.</summary>
    [Test]
    public static void OneLiterOfVodkaFillsTwoCupsOnTheServer()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            var chats = new List<string>();
            void Pump() => a.Poll(e => { if (e is ClientEvent.Chat c) chats.Add(c.Text); });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk) && a.Stats is not null, Pump, "Chunk und Werte");
            var one = feet.Offset(2, 0, 0);
            var two = feet.Offset(-2, 0, 0);
            var three = feet.Offset(0, 0, 2);
            server.SetBlocks((one.Offset(0, -1, 0), BlockIds.Stone), (one, BlockIds.Barrel), (two.Offset(0, -1, 0), BlockIds.Stone), (two, BlockIds.Barrel),
                (three.Offset(0, -1, 0), BlockIds.Stone), (three, BlockIds.Barrel));
            Assert.Eventually(() => a.World.GetBlock(one) == BlockIds.Barrel && a.World.GetBlock(two) == BlockIds.Barrel && a.World.GetBlock(three) == BlockIds.Barrel, Pump, "Fässer");
            (ItemStack Input, ItemStack Output, ItemStack Liquid) Barrel(BlockPos p) => server.BarrelForTest(p)!.Value;
            void Hold(ItemStack stack)
            {
                server.ClearInventoryForTest("Anna");
                server.SetSlotForTest("Anna", 0, stack);
                a.SelectSlot(0);
                Assert.Eventually(() => a.Inventory[0].Id == stack.Id && a.Inventory[0].Count == stack.Count && a.Inventory[0].Data == stack.Data, Pump, "in der Hand");
            }
            int herbs = HealingTinctures.HerbsPerLiter, yield = HealingTinctures.YieldPerLiter;

            // der Eimer mit zehn Litern Wodka ins erste Fass; die Kräuter dazu: zwanzig Liter Tinktur
            Hold(Barrels.Bucket(ItemIds.VodkaLiquid, 10));
            a.UseBlock(one, false);
            Assert.Eventually(() => Barrel(one).Liquid == S(ItemIds.VodkaLiquid, 10) && a.Inventory[0].Id == ItemIds.Bucket, Pump, "Wodka im Fass");
            server.PutInContainerForTest(one, Barrels.InputSlot, S(ItemIds.HerbYarrow, herbs * 10));
            BrewingTests.Ripen(server, one, HealingTinctures.SteepHours, Pump);
            Assert.Eventually(() => Barrel(one) is { Liquid: { Id: ItemIds.TinctureLiquid, Count: 10 * 2 }, Input.IsEmpty: true }, Pump, $"aus 10 l Wodka {10 * yield} l Tinktur");

            // ein einziger Liter Wodka im zweiten Fass: zwei Becher, danach ist das Fass leer
            server.PutInContainerForTest(two, Barrels.LiquidSlot, S(ItemIds.VodkaLiquid, 1));
            server.PutInContainerForTest(two, Barrels.InputSlot, S(ItemIds.HerbLavender, herbs));
            BrewingTests.Ripen(server, two, HealingTinctures.SteepHours, Pump);
            Assert.Eventually(() => Barrel(two).Liquid == S(ItemIds.TinctureLiquid, yield), Pump, "ein Liter Wodka: zwei Liter Tinktur");
            Hold(S(ItemIds.Cup, 2));
            a.UseBlock(two, false);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Tincture) == 1 && Barrel(two).Liquid.Count == 1, Pump, "erster Becher");
            a.UseBlock(two, false);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Tincture) == 2 && a.Inventory.CountOf(ItemIds.Cup) == 0 && Barrel(two).Liquid.IsEmpty, Pump, "zweiter Becher: der eine Liter Wodka ist aufgebraucht");

            // das dritte Fass fasst vom Wodka nur 25 l: der Eimer füllt es bis dahin, der Rest bleibt, und das Fass sagt, warum
            int cap = Barrels.CapacityOf(ItemIds.VodkaLiquid);
            Assert.Equal(Barrels.Liters / yield, cap, "25 l");
            server.PutInContainerForTest(three, Barrels.LiquidSlot, S(ItemIds.VodkaLiquid, cap - 5));
            Hold(Barrels.Bucket(ItemIds.VodkaLiquid, 10));
            a.UseBlock(three, false);
            Assert.Eventually(() => Barrel(three).Liquid == S(ItemIds.VodkaLiquid, cap) && a.Inventory[0] is { Id: ItemIds.BucketVodka, Data: 5 }, Pump, "bis 25 l gefüllt, 5 l im Eimer");
            chats.Clear();
            a.UseBlock(three, false);
            Assert.Eventually(() => chats.Any(t => t.Contains($"nur {cap} l")), Pump, "das Fass sagt, dass es vom Wodka nur 25 l fasst");
            Assert.True(Barrel(three).Liquid == S(ItemIds.VodkaLiquid, cap) && a.Inventory[0] is { Id: ItemIds.BucketVodka, Data: 5 }, "nichts ging hinein");
        }
        finally { Directory.Delete(dir, true); }
    }
}
