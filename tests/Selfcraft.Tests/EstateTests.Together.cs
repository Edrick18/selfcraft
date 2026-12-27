using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Der Hof zusammen mit den anderen Gruppen der Moderne: echtes Glas, Steuerkasten, Beregner.</summary>
public static partial class EstateTests
{
    [Test]
    public static void RealGlassMakesAGreenhouse()
    {
        using var g = new Game(fireSpeed: 10);
        g.Server.GlassForTest = null;
        const double winter = -9;
        g.Server.AirTemperatureForTest = winter;
        var (o, _, _) = Chamber(g, BlockIds.Granite, 0);
        Assert.True(g.Within(100, () => g.Server.ClimateAtForTest(o) is { IsRoom: true, Greenhouse: false }), "unter Granit nicht");
        var gap = o.Offset(5, 1, 2);
        g.Build([.. Enumerable.Range(1, 18).Select(y => (o.Offset(6, y, 2), BlockIds.Air))]); // vor dem Loch geht es ins Freie, auch wenn dort ein Hang ist
        // ein gefundener Raum gilt eine Weile: Loch auf und wieder zu, sonst käme die Antwort noch vom vorigen Dach oder Fenster
        void Close(ushort wall)
        {
            g.Build((gap, BlockIds.Air));
            Assert.True(g.Within(20 * 5, () => !g.Server.ClimateAtForTest(o).IsRoom), $"mit Loch in der Wand kein Raum: {g.Block(gap)}, davor {g.Block(gap.Offset(1, 0, 0))}");
            g.Build((gap, wall));
        }
        foreach (ushort glass in (ushort[])[Glazing.Block, Glazing.Skylight, Glazing.Skylight + 1])
        {
            Roof(g, o, BlockIds.Granite);
            Close(BlockIds.Granite);
            Assert.True(g.Within(20 * 5, () => g.Server.ClimateAtForTest(o) is { IsRoom: true, Greenhouse: false }), "wieder unter Granit");
            Roof(g, o, glass);
            Close(BlockIds.Granite);
            Assert.True(g.Within(20 * 5, () => g.Server.ClimateAtForTest(o) is { IsRoom: true, Greenhouse: true }), $"unter {BlockRegistry.Get(glass).Name} ({glass})");
        }
        // Fenster in der Wand halten dicht, ein offener Flügel nicht
        foreach (ushort window in (ushort[])[Glazing.Pane + 1, Glazing.Lattice + 1, Glazing.Casement + 1])
        {
            Close(window);
            Assert.True(g.Within(20 * 5, () => g.Server.ClimateAtForTest(o) is { IsRoom: true, Greenhouse: true }), $"{BlockRegistry.Get(window).Name} hält dicht");
        }
        // ohne Strom erwärmt sich der Raum langsam auf das, was die Sonne unter Glas schafft
        Assert.True(g.Within(20 * 30, () => g.Server.ClimateAtForTest(o).Plant > winter + 2), $"warm unter Glas: {g.Server.ClimateAtForTest(o)}");
        g.Server.SetRoomTemperatureForTest(o, winter + Estate.GreenhouseWarmth); // der Rest dauert sonst Minuten
        g.Ticks(40);
        Assert.True(System.Math.Abs(g.Server.ClimateAtForTest(o).Plant - winter - Estate.GreenhouseWarmth) < 0.1, $"dabei bleibt es: {g.Server.ClimateAtForTest(o)}");
        g.Build((gap, (ushort)(Glazing.Casement + 5)));
        Assert.True(g.Within(20 * 5, () => g.Server.RoomFacesForTest(o) is { Air: >= Thermal.OpenWindow }), "offener Flügel: ein Raum, durch den es zieht");
    }

    private static void Roof(Game g, BlockPos o, ushort id) =>
        g.Build([.. Enumerable.Range(0, 49).Select(i => (o.Offset(i % 7 - 1, 3, i / 7 - 1), id))]);

    [Test]
    public static void TheControlBoxFeelsTheClimateUnit()
    {
        using var g = new Game(fireSpeed: 10);
        g.Server.AirTemperatureForTest = 22;
        var (o, unit, _) = Chamber(g, BlockIds.Granite, 1);
        Assert.True(g.Within(100, () => Modern.IsOn(g.Block(unit))), "läuft mit seiner Grundeinstellung"); // die trägt es beim ersten Strom ein
        g.Server.SetContainerSettingForTest(unit, -10, 0);
        Assert.True(g.Within(20 * 30, () => System.Math.Abs(g.Server.ClimateAtForTest(o).Air + 10) < 0.1), $"Kühlraum: {g.Info(unit)}");
        double cold = g.Server.PlaceTemperatureForTest(o.Offset(2, 1, 2));
        Assert.True(System.Math.Abs(cold + 10) < 0.5, $"der Fühler im Kühlraum misst {cold:0.0} °C, auch unter dem Mindestwert eines Raums");
        double outside = g.Server.PlaceTemperatureForTest(o.Offset(-4, 0, 0));
        Assert.True(System.Math.Abs(outside - 22) < 0.5, $"draußen {outside:0.0} °C");

        // Winter: Im geheizten Raum friert auch der Beregner nicht ein
        g.Server.AirTemperatureForTest = -15;
        g.Server.SetContainerSettingForTest(unit, 21, 0);
        Assert.True(g.Within(20 * 40, () => System.Math.Abs(g.Server.ClimateAtForTest(o).Air - 21) < 0.1), $"geheizt: {g.Info(unit)}");
        double warm = g.Server.PlaceTemperatureForTest(o.Offset(2, 1, 2));
        Assert.True(System.Math.Abs(warm - 21) < 0.5 && warm > Controls.SprinklerFrost, $"und misst dann {warm:0.0} °C");
    }

    [Test]
    public static void TheGantryDrivesOverASprinkler()
    {
        using var g = new Game();
        var farm = new Farm(g, 3, 3);
        farm.Build(Farming.Wheat.RipeStage, Soil.Farmland(2));
        var middle = farm.Plant(1, 1);
        g.Build((middle.Offset(0, -1, 0), BlockIds.WaterPipe), (middle, BlockIds.Sprinkler));
        g.Put(farm.Core, 0, ItemIds.WheatSeeds, 10);
        Assert.True(g.Within(20 * 60, () => farm.Count(Farming.Wheat.FirstStage) == 8), $"die acht Beete darum sind geerntet und gesät ({farm.Count(Farming.Wheat.FirstStage)}): {g.Info(farm.Core)}");
        Assert.True(g.Info(farm.Core).Contains("3 × 3 Felder") && !g.Info(farm.Core).Contains("im Weg"), g.Info(farm.Core));
        Assert.True(Controls.IsSprinkler(g.Block(middle)), "der Beregner steht noch");
        Assert.True(g.Within(20 * 20, () => g.In(farm.Chest, ItemIds.Wheat) > 0 && g.In(farm.Core, ItemIds.Wheat) == 0), "und die Ernte kommt an");
    }
}
