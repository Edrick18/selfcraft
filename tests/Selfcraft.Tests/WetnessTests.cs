using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Nass in Regen und Wasser, kälter dadurch und wieder trocken, angezeigt im Charakterfenster.</summary>
public static class WetnessTests
{
    [Test]
    public static void RulesFollowVintageStory()
    {
        Assert.Equal(0.0, WetRules.Chill(0.1), "kaum feucht spürt man nicht");
        Assert.True(System.Math.Abs(WetRules.Chill(1) - 13.5) < 1e-9, "durchnässt 13,5 °C kälter");
        Assert.Equal("trocken, etwas nass, nass, durchnässt", string.Join(", ", new[] { 0.05, 0.3, 0.6, 0.9 }.Select(WetRules.Word)), "Wörter");
        Assert.True(WetRules.RainProtection(ItemIds.StrawHat) == 0.85 && WetRules.RainProtection(ItemIds.BeeHat) == 0.85 && WetRules.RainProtection(ItemIds.FurHat) == 0.5
                    && WetRules.RainProtection(ItemIds.LinenHood) == 0.5 && WetRules.RainProtection(ItemIds.FurCoat) == 0, "Hüte und Kapuze");
    }

    [Test]
    public static void TheNumberTravelsInTheSpareBitsAndShowsInTheCharacterWindow()
    {
        foreach (var place in Enum.GetValues<RoomKind>())
        foreach (float wet in new[] { 0f, 0.5f, 1f })
        {
            var sent = new PlayerStatsMsg(10, 15, 900, [0, 0, 0, 0, 0], 30, 30, 12, Place: place, Healing: 1.3f, HungerRate: 0.7f, Wetness: wet);
            var bytes = new MemoryStream();
            sent.Write(new BinaryWriter(bytes));
            bytes.Position = 0;
            var got = PlayerStatsMsg.Read(new BinaryReader(bytes));
            Assert.True(got.Place == place && System.Math.Abs(got.Wetness - wet) < 0.01 && got.Healing == 1.3f && got.HungerRate == 0.7f && bytes.Position == bytes.Length, $"{place}, {wet}");
        }
        var rows = CharacterSheet.Body(new PlayerStatsMsg(10, 15, 900, [0, 0, 0, 0, 0], 30, 30, 12, Wetness: 1), default);
        Assert.Equal("durchnässt", rows.Single(r => r.Name == "Nässe").Value, "Zeile");
    }

    [Test]
    public static void RainAndWaterMakeWetAndTimeDries()
    {
        using var g = new BagServerTests.Game();
        TestSite.ClearSky(g.Server, g.A, g.Feet, g.Pump);
        float Wet() => g.Server.WetnessForTest("Anna");
        double Felt() => g.Server.BodyForTest("Anna")!.Value.Felt;
        g.Wait(() => Felt() > 0, "Werte");
        Assert.Equal(0f, Wet(), "trocken am Anfang");
        double dry = Felt();

        g.Server.WeatherForce = WeatherForce.Rain;
        g.Wait(() => Wet() > 0.15, "Regen macht nass", 30000);
        g.Wait(() => Felt() < dry - 0.5, "und kälter");
        g.Wait(() => g.A.Stats!.Wetness > 0.1f && CharacterSheet.Body(g.A.Stats, default).Single(r => r.Name == "Nässe").Value != "trocken", "im Fenster");

        // ein Dach hält den Regen ab, dann trocknet man nach dem Kalender
        g.Server.SetBlocks((g.Feet.Offset(0, 3, 0), BlockIds.Stone));
        g.Wait(() => g.Block(g.Feet.Offset(0, 3, 0)) == BlockIds.Stone, "Dach");
        g.Idle(1500);
        float before = Wet();
        g.Idle(3000);
        Assert.True(Wet() < before, $"trocknet unter dem Dach ({before} -> {Wet()})");
        g.Server.WeatherForce = WeatherForce.Clear;

        // ein Block tief ist Waten: davon wird man nicht nass
        g.Server.SetBlocks((g.Feet, BlockIds.Water));
        g.Wait(() => g.Block(g.Feet) == BlockIds.Water, "flaches Wasser");
        float wading = Wet();
        g.Idle(2500);
        Assert.True(Wet() <= wading, $"beim Waten nicht nasser ({wading} -> {Wet()})");

        // zwei Blöcke tief: man schwimmt und ist sofort ganz nass
        g.Server.SetBlocks((g.Feet.Offset(0, 1, 0), BlockIds.Water));
        g.Wait(() => Wet() > 0.98f, "schwimmen");
        g.Server.SetBlocks((g.Feet, BlockIds.Air), (g.Feet.Offset(0, 1, 0), BlockIds.Air));
    }

    [Test]
    public static void SnowNeverSoaksAndOneDriesWhileItSnows()
    {
        using var g = new BagServerTests.Game();
        TestSite.ClearSky(g.Server, g.A, g.Feet, g.Pump);
        float Wet() => g.Server.WetnessForTest("Anna");
        g.Server.AirTemperatureForTest = -10;
        g.Server.WeatherForce = WeatherForce.Rain; // unter 1 °C fällt er als Schnee
        g.Wait(() => g.Server.BodyForTest("Anna") is { Felt: < 0 }, "kalt");
        g.Idle(3000);
        Assert.Equal(0f, Wet(), "Schnee macht nicht nass");
        g.Server.SetWetnessForTest("Anna", 0.5f);
        g.Idle(3000);
        Assert.True(Wet() < 0.49f, $"trocknet auch im Schneetreiben ({Wet()})");
    }
}
