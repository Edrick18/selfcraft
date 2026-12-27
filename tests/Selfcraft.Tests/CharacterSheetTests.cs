using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Die Körperwerte im Charakterfenster: nur, was wirklich wirkt, und mit den Zahlen, mit denen der Server rechnet.</summary>
public static class CharacterSheetTests
{
    private static string Value(SheetRow[] rows, string name) => rows.Single(r => r.Name == name).Value;

    private static PlayerStatsMsg Stats(float healing = 1, float hunger = 1) =>
        new(12.5f, 17.5f, 900, [1500, 750, 0, 300, 3000], 30, 40, 20, 36.94f, Outside: -3.4f, Healing: healing, HungerRate: hunger);

    [Test]
    public static void WithoutArmorEverythingIsAHundredPercent()
    {
        var body = CharacterSheet.Body(Stats(), default);
        Assert.Equal("Leben, Sättigung, Körpertemperatur, Nässe, Wohlfühlbereich, Lauftempo, Wundheilung, Verbandsdauer, Hungerrate", string.Join(", ", body.Select(r => r.Name)), "die Zeilen");
        Assert.Equal($"{12.5:0.0} / {17.5:0.0}", Value(body, "Leben"), "Leben");
        Assert.Equal("900 / 1500", Value(body, "Sättigung"), "Sättigung");
        Assert.Equal($"{36.9:0.0} °C", Value(body, "Körpertemperatur"), "Körpertemperatur");
        Assert.Equal("100 %", Value(body, "Lauftempo"), "Lauftempo");
        Assert.Equal("100 %", Value(body, "Wundheilung"), "Wundheilung");
        Assert.Equal("100 %", Value(body, "Verbandsdauer"), "Verbandsdauer");
        Assert.Equal("100 %", Value(body, "Hungerrate"), "Hungerrate");
        var ranged = CharacterSheet.Ranged(default);
        Assert.Equal("100 %", Value(ranged, "Treffsicherheit"), "Treffsicherheit");
        Assert.Equal("100 %", Value(ranged, "Zieltempo"), "Zieltempo");
    }

    [Test]
    public static void ArmorSlowsAndSpoilsTheAim()
    {
        var plate = ArmorParts.BurdenOf(ArmorForm.Plate);
        Assert.Equal("58 %", Value(CharacterSheet.Body(Stats(), plate), "Lauftempo"), "Lauftempo");
        Assert.True(CharacterSheet.BandageFactor(plate) > 1, "in Rüstung dauert der Verband länger");
        Assert.Equal(CharacterSheet.Percent(CharacterSheet.BandageFactor(plate)), Value(CharacterSheet.Body(Stats(), plate), "Verbandsdauer"), "Verbandsdauer");
        Assert.Equal("70 %", Value(CharacterSheet.Ranged(plate), "Treffsicherheit"), "Treffsicherheit");
        Assert.Equal("40 %", Value(CharacterSheet.Ranged(plate), "Zieltempo"), "Zieltempo");
        Assert.Equal("50 %", Value(CharacterSheet.Body(Stats(), new Burden(0.9, 0, 0, 0, 0)), "Lauftempo"), "langsamer als halb so schnell wird niemand");
    }

    [Test]
    public static void ServerNumbersShowAsPercent()
    {
        var body = CharacterSheet.Body(Stats(healing: 1.3f, hunger: 1.47f), default);
        Assert.Equal("130 %", Value(body, "Wundheilung"), "Wundheilung");
        Assert.Equal("147 %", Value(body, "Hungerrate"), "Hungerrate");
        var empty = CharacterSheet.Body(null, default);
        Assert.Equal(CharacterSheet.Unknown, Value(empty, "Leben"), "Leben");
        Assert.Equal("100 %", Value(empty, "Lauftempo"), "was die Rüstung macht, weiß das Spiel selbst");
    }

    [Test]
    public static void NutrientsAreShownFromEmptyToFull()
    {
        var st = Stats();
        Assert.Equal("Fruit, Vegetable, Grain, Protein, Dairy", string.Join(", ", CharacterSheet.Groups), "Reihenfolge");
        Assert.Equal(1f, CharacterSheet.Nutrient(st, FoodGroup.Fruit), "Obst voll");
        Assert.Equal(0.5f, CharacterSheet.Nutrient(st, FoodGroup.Vegetable), "Gemüse halb");
        Assert.Equal(0f, CharacterSheet.Nutrient(st, FoodGroup.Protein), "Eiweiß leer");
        Assert.Equal(0.2f, CharacterSheet.Nutrient(st, FoodGroup.Grain), "Getreide");
        Assert.Equal(1f, CharacterSheet.Nutrient(st, FoodGroup.Dairy), "mehr als voll zeigt der Balken nicht");
        Assert.Equal(0f, CharacterSheet.Nutrient(null, FoodGroup.Fruit), "ohne Werte");
    }

    [Test]
    public static void TheFooterNamesDayAirAndRain()
    {
        var cal = new GameCalendar(48, 9) { TotalDays = 40.3 };
        var parts = CharacterSheet.Footer(cal, Stats(), 0.5);
        Assert.Equal($"{cal.DayOfMonth}. {cal.MonthName}, Jahr {cal.Year}", parts[0], "Datum");
        Assert.Equal("Außen −3 °C", parts[1], "Luft draußen");
        Assert.Equal("Regen: gelegentlich", parts[2], "Regen");
        Assert.Equal(1, CharacterSheet.Footer(cal, null, null).Length, "was noch nicht bekannt ist, fehlt");
        Assert.Equal("sehr selten, selten, gelegentlich, häufig, sehr häufig",
            string.Join(", ", new[] { 0.0, 0.2, 0.5, 0.7, 1.0 }.Select(CharacterSheet.RainWord)), "von trocken bis nass");
    }

    /// <summary>Was das Fenster zeigt, ist das, womit der Server rechnet: Rüstung, Stuhl und leerer Magen.</summary>
    [Test]
    public static void TheServerReportsWhatItReckonsWith()
    {
        using var g = new BagServerTests.Game();
        g.Wait(() => g.A.Stats is { HungerRate: 1, Healing: 1 }, "Werte im Stehen");

        ushort cuirass = Metals.Armor(Metal.Iron, ArmorPiece.Chest);
        g.Server.SetArmorForTest("Anna", (int)ArmorPiece.Chest, cuirass);
        g.Wait(() => g.A.Armor[(int)ArmorPiece.Chest].Id == cuirass, "Harnisch an");
        double hunger = 1 + ArmorRules.BurdenOf(g.A.Armor, g.A.Builds).Hunger;
        Assert.True(hunger > 1.1, $"der Harnisch zehrt: {hunger}");
        g.Wait(() => g.A.Stats is { } s && System.Math.Abs(s.HungerRate - hunger) < 0.001, "Hungerrate mit Rüstung");

        var chair = g.Feet.Offset(0, 0, -2);
        g.Server.SetBlocks([(chair, Furniture.Chair)]);
        g.Wait(() => g.Block(chair) == Furniture.Chair, "Stuhl steht");
        g.A.UseBlock(chair);
        var seat = Furniture.SeatOf(Furniture.Chair)!;
        g.Wait(() => g.A.Stats is { } s && System.Math.Abs(s.HungerRate - hunger * Furniture.SitHunger) < 0.001 && System.Math.Abs(s.Healing - seat.Recovery) < 0.001, "im Sitzen");

        g.Server.SetSatietyForTest("Anna", 0);
        g.Wait(() => g.A.Stats is { Healing: 0 }, "mit leerem Magen heilt nichts");
    }
}
