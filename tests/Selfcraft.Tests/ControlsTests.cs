using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Moderne, Gruppe „Steuerungen“: Steuerkasten mit seiner Regel und Beregner.</summary>
public static class ControlsTests
{
    private static readonly ushort Bulb = ElectricLamps.Kinds[0].First;

    private sealed class Blocks : IBlockAccess
    {
        public readonly Dictionary<BlockPos, ushort> Map = new();
        public ushort GetBlock(int x, int y, int z) => Map.GetValueOrDefault(new BlockPos(x, y, z));
        public bool IsLoaded(int x, int y, int z) => true;
        public ushort this[int x, int y, int z] { set => Map[new BlockPos(x, y, z)] = value; }
    }

    private static ControlRule Rule(ControlCondition c, bool more = false, bool off = false, ushort item = 0, int number = 0, int until = 0) => new(c, more, off, item, number, until);

    /// <summary>So viele Servertakte abwarten.</summary>
    private static void Ticks(Rig rig, int n)
    {
        long until = rig.Server.TickForTest + n;
        Assert.Eventually(() => rig.Server.TickForTest >= until, rig.Pump, $"{n} Takte");
    }

    /// <summary>Akku, Steuerkasten und Lampe in einer Reihe nach Osten, der Kasten an einer Wand.</summary>
    private static (BlockPos Battery, BlockPos Box, BlockPos Lamp) Row(Rig rig, double charge = 1)
    {
        BlockPos battery = rig.At(0, 0, 0), box = rig.At(1), lamp = rig.At(2);
        rig.Server.AirTemperatureForTest = 15;
        rig.Build((battery, BlockIds.Battery), (rig.At(1, 0, -1), BlockIds.Stone), (box, BlockIds.ControlBox), (rig.At(2, -1), BlockIds.Stone), (lamp, Bulb));
        rig.Server.SetBatteryForTest(battery, charge);
        return (battery, box, lamp);
    }

    private static bool On(Rig rig, BlockPos p) => Electrics.IsOn(rig.Block(p));
    private static bool Met(Rig rig, BlockPos p) => Controls.IsMet(rig.Block(p));

    // ---------------- Die Regel ----------------

    [Test]
    public static void TheRuleIsOneSentence()
    {
        Assert.Equal("Wenn es dunkel ist, dann an, sonst aus.", ControlRule.Of(0, 0).Sentence(), "beim Setzen: Dämmerungsschalter");
        Assert.Equal("Wenn es hell ist, dann aus, sonst an.", Rule(ControlCondition.Light, more: true, off: true).Sentence(), "hell, aus");
        Assert.Equal("Wenn der Acker trocken ist, dann an, sonst aus.", Rule(ControlCondition.Moisture).Sentence(), "Feuchte");
        Assert.Equal("Wenn es kälter als -5 °C ist, dann an, sonst aus.", Rule(ControlCondition.Temperature, number: -5).Sentence(), "Temperatur");
        Assert.Equal("Wenn weniger als 64 × Dinkelmehl da sind, dann an, sonst aus.", Rule(ControlCondition.Stock, item: ItemIds.Flour, number: 64).Sentence(), "Vorrat");
        Assert.Equal("Wenn die Uhr zwischen 18:00 und 6:30 zeigt, dann an, sonst aus.", Rule(ControlCondition.Clock, number: 36, until: 13).Sentence(), "Uhrzeit");
        Assert.Equal("Wenn jemand in der Nähe ist, dann an, sonst aus.", Rule(ControlCondition.Motion).Sentence(), "Bewegung");
    }

    [Test]
    public static void TheRuleSurvivesPackingAndMendsNonsense()
    {
        foreach (var r in new[]
                 {
                     default, Rule(ControlCondition.Light, more: true, off: true), Rule(ControlCondition.Moisture, more: true), Rule(ControlCondition.Temperature, number: -40),
                     Rule(ControlCondition.Temperature, more: true, off: true, item: ItemIds.Flour, number: 60), Rule(ControlCondition.Stock, item: BlockIds.Sprinkler, number: 99_999),
                     Rule(ControlCondition.Clock, off: true, number: 47, until: 0), Rule(ControlCondition.Motion, off: true),
                 })
            Assert.Equal(r, ControlRule.Of(r.Setting, r.Setting2), $"hin und zurück: {r}");

        Assert.Equal(default(ControlRule), ControlRule.Of(7, 0), "eine Bedingung, die es nicht gibt");
        Assert.Equal(ControlRule.MaxTemperature, ControlRule.Of((int)ControlCondition.Temperature, 5000).Number, "zu warm");
        Assert.Equal(0, ControlRule.Of((int)ControlCondition.Stock, -3).Number, "weniger als nichts");
        Assert.Equal((ushort)0, ControlRule.Of((int)ControlCondition.Stock | 65535 << 16, 10).Item, "ein Gegenstand, den es nicht gibt");
        Assert.True(ControlRule.Of((int)ControlCondition.Clock, 255 | 250 << 8) is { Number: < 48, Until: < 48 }, "eine Uhrzeit, die es nicht gibt");
    }

    [Test]
    public static void EditsThatMakeNoSenseAreRefused()
    {
        var light = default(ControlRule);
        foreach (var (field, value) in new[]
                 {
                     (ControlField.Condition, -1), (ControlField.Condition, 12), (ControlField.Condition, (int)ControlCondition.Clock * 2 + 1), (ControlField.Condition, (int)ControlCondition.Motion * 2 + 1),
                     (ControlField.Condition, int.MaxValue), (ControlField.ThenOff, 2), (ControlField.ThenOff, -1), (ControlField.Item, ItemIds.Flour), (ControlField.Number, 1), (ControlField.Until, 1),
                     ((ControlField)5, 0), ((ControlField)200, 1),
                 })
            Assert.True(light.With(field, value) is null, $"Licht: {field} = {value}");

        var stock = light.With(ControlField.Condition, (int)ControlCondition.Stock * 2)!.Value;
        foreach (var (field, value) in new[]
                 {
                     (ControlField.Item, 0), (ControlField.Item, -5), (ControlField.Item, 65535), (ControlField.Item, 70_000), (ControlField.Number, 0), (ControlField.Number, 101), (ControlField.Number, int.MinValue),
                     (ControlField.Until, 1),
                 })
            Assert.True(stock.With(field, value) is null, $"Vorrat: {field} = {value}");

        Assert.Equal(ItemRegistry.MaxStack(stock.Item), stock.Number, "Vorgabe: ein Stapel");
        Assert.Equal(0, stock.With(ControlField.Number, -100)!.Value.Number, "nicht unter null");
        Assert.Equal(ControlRule.MaxStock, (stock with { Number = ControlRule.MaxStock }).With(ControlField.Number, 100)!.Value.Number, "nicht über das Ende");
        stock = stock.With(ControlField.Item, ItemIds.Flour)!.Value;
        Assert.True(stock.With(ControlField.Condition, (int)ControlCondition.Stock * 2 + 1) is { More: true, Item: ItemIds.Flour, Number: ItemStack.MaxStack }, "die andere Seite behält Gegenstand und Zahl");
        Assert.True(stock.With(ControlField.Item, ItemIds.Firewood) is { Number: 32 } && (stock with { Number = 10 }).With(ControlField.Item, ItemIds.Firewood) is { Number: 10 }, "ein Stapel bleibt ein Stapel, eine eigene Zahl bleibt stehen");
        var clock = stock.With(ControlField.Condition, (int)ControlCondition.Clock * 2)!.Value;
        Assert.True(clock is { Number: 36, Until: 12, Item: ItemIds.Flour }, "die Uhr bringt eigene Zeiten mit, das Mehl bleibt gemerkt");
        Assert.True(clock.With(ControlField.Until, -13) is { Until: 47 } && clock.With(ControlField.Number, 12) is { Number: 0 }, "die Uhr läuft rundherum");
        Assert.True(clock.With(ControlField.ThenOff, 1) is { ThenOff: true, Number: 36 }, "dann aus");
        Assert.Equal(60, (light.With(ControlField.Condition, (int)ControlCondition.Temperature * 2 + 1)!.Value with { Number = 59 }).With(ControlField.Number, 5)!.Value.Number, "nicht über 60 °C");
    }

    [Test]
    public static void NothingFlickersAtTheEdge()
    {
        // Lichtfühler: dunkel bis 7, hell ab 9; dazwischen bleibt es, wie es war
        var dark = default(ControlRule);
        var bright = Rule(ControlCondition.Light, more: true);
        Assert.True(Controls.Holds(dark, 7, false) && !Controls.Holds(dark, 7.5, false) && Controls.Holds(dark, 8.9, true) && !Controls.Holds(dark, 9, true), "dunkel");
        Assert.True(Controls.Holds(bright, 9, false) && !Controls.Holds(bright, 8.5, false) && Controls.Holds(bright, 7.1, true) && !Controls.Holds(bright, 7, true), "hell");

        var dry = Rule(ControlCondition.Moisture);
        Assert.True(Controls.Holds(dry, 0.4, false) && !Controls.Holds(dry, 0.5, false) && Controls.Holds(dry, 0.65, true) && !Controls.Holds(dry, 0.7, true), "trocken: gießen bis er nass ist");

        var cold = Rule(ControlCondition.Temperature, number: 10);
        var warm = Rule(ControlCondition.Temperature, more: true, number: 25);
        Assert.True(Controls.Holds(cold, 9.9, false) && !Controls.Holds(cold, 10, false) && Controls.Holds(cold, 10.9, true) && !Controls.Holds(cold, 11, true), "kälter als 10 °C");
        Assert.True(Controls.Holds(warm, 25.1, false) && !Controls.Holds(warm, 25, false) && Controls.Holds(warm, 24.1, true) && !Controls.Holds(warm, 24, true), "wärmer als 25 °C");

        var few = Rule(ControlCondition.Stock, number: 64);
        Assert.True(Controls.Holds(few, 63, false) && !Controls.Holds(few, 64, false) && Controls.Holds(few, 69, true) && !Controls.Holds(few, 70, true), "weniger als 64: füllt bis 70 auf");
        var none = Rule(ControlCondition.Stock, number: 1);
        Assert.True(Controls.Holds(none, 0, false) && !Controls.Holds(none, 2, true), "weniger als eins");
        var any = Rule(ControlCondition.Stock, more: true, number: 0);
        Assert.True(Controls.Holds(any, 1, false) && !Controls.Holds(any, 0, true), "mehr als null: leer ist leer");

        var night = Rule(ControlCondition.Clock, number: 36, until: 12);
        Assert.True(Controls.Holds(night, 36, false) && Controls.Holds(night, 47.9, false) && Controls.Holds(night, 0, false) && Controls.Holds(night, 11.9, false)
                    && !Controls.Holds(night, 12, true) && !Controls.Holds(night, 35.9, true), "über Mitternacht");
        var noon = Rule(ControlCondition.Clock, number: 20, until: 28);
        Assert.True(Controls.Holds(noon, 24, false) && !Controls.Holds(noon, 28, true) && !Controls.Holds(noon, 4, true), "am Tag");

        var motion = Rule(ControlCondition.Motion);
        Assert.True(Controls.Holds(motion, 0, false) && Controls.Holds(motion, Controls.MotionSeconds, true) && !Controls.Holds(motion, Controls.MotionSeconds + 0.1, true), "nach kurzer Zeit wieder aus");
    }

    // ---------------- Blöcke und Formen ----------------

    [Test]
    public static void EveryStateSaysWhatItIs()
    {
        var seen = new HashSet<ushort>();
        foreach (var c in Enum.GetValues<ControlCondition>())
            foreach (bool met in new[] { false, true })
                foreach (bool on in new[] { false, true })
                    for (int f = 0; f < 4; f++)
                    {
                        ushort id = Controls.Box(c, met, on, f);
                        Assert.True(seen.Add(id) && Controls.IsBox(id) && Controls.ConditionOf(id) == c && Controls.IsMet(id) == met && Modern.IsOn(id) == on && Modern.FacingOf(id) == f
                                    && Modern.ItemOf(id) == BlockIds.ControlBox, $"{c}, {(met ? "trifft zu" : "trifft nicht zu")}, {(on ? "an" : "aus")}, Richtung {f}");
                        Assert.Equal(Controls.Box(c, met, !on, f), Modern.With(id, !on), "umschalten lässt den Rest stehen");
                        Assert.True(Electrics.PartOf(id) == ElectricPart.Relay && Electrics.IsOn(id) == on && Electrics.IsOpen(id) == !on, "leitet nur, wenn er an ist");
                        Assert.Equal(ContainerKind.ControlBox, ContainerRules.KindOf(id), "hat ein Fenster");
                    }
        Assert.Equal(BlockIds.ControlBoxStates, seen.Count, "alle Zustände");
        foreach (var want in Enum.GetValues<SprinklerWant>())
        {
            ushort off = Controls.SprinklerState(false, want);
            Assert.True(Controls.IsSprinkler(off) && !Controls.IsRaining(off) && Controls.WantOf(off) == want && Modern.ItemOf(off) == BlockIds.Sprinkler, $"Beregner steht: {want}");
        }
        Assert.True(Controls.IsRaining(Controls.SprinklerState(true, SprinklerWant.Power)), "Beregner läuft");
    }

    [Test]
    public static void TheFormsShowSensorLampAndSwitch()
    {
        static string Look(ushort id) => string.Join(";", Models.Block(id)!.Select(b => FormattableString.Invariant($"{b.X0:0.0},{b.Y0:0.0},{b.Z0:0.0},{b.X1:0.0},{b.Y1:0.0},{b.Z1:0.0},{b.Tile},{b.RotX:0},{b.RotY:0},{b.RotZ:0}")));
        var all = Enum.GetValues<ControlCondition>().Select(c => Look(Controls.Box(c, false, false, 0))).ToArray();
        Assert.Equal(all.Length, all.Distinct().Count(), "je Bedingung ein anderer Fühler");
        foreach (var c in Enum.GetValues<ControlCondition>())
        {
            Assert.True(Look(Controls.Box(c, false, false, 0)) != Look(Controls.Box(c, true, false, 0)), $"{c}: Lämpchen");
            Assert.True(Look(Controls.Box(c, true, false, 0)) != Look(Controls.Box(c, true, true, 0)), $"{c}: an und aus");
            for (int f = 0; f < 4; f++)
            {
                var (x0, y0, z0, x1, y1, z1) = Models.Bounds(Models.Block(Controls.Box(c, true, true, f))!);
                Assert.True(x0 >= -0.001f && y0 >= -0.001f && z0 >= -0.001f && x1 <= 1.001f && y1 <= 1.001f && z1 <= 1.001f, $"{c}: im Block ({f}): {x0:0.00} {y0:0.00} {z0:0.00} bis {x1:0.00} {y1:0.00} {z1:0.00}");
            }
        }
        Assert.True(Models.TileGlows(Controls.Tile(Controls.TileLampOn)) && !Models.TileGlows(Controls.Tile(Controls.TileLampOff)), "das Lämpchen leuchtet selbst");
        Assert.True(Look(Controls.SprinklerState(false, SprinklerWant.Warmth)) != Look(Controls.SprinklerState(false, SprinklerWant.Power)), "Reif am Kopf bei Frost");
    }

    [Test]
    public static void ThePlayerHangsItOnAWallAndTakesItOff()
    {
        using var rig = new Rig();
        rig.Build((rig.At(0, -1), BlockIds.Stone), (rig.At(1, -1), BlockIds.Stone), (rig.At(2, -1), BlockIds.Stone), (rig.At(3), BlockIds.Stone), (rig.At(2, 0, -1), BlockIds.Battery));
        rig.Server.SetBatteryForTest(rig.At(2, 0, -1), 1);
        rig.Server.SetTimeOfDayForTest(12);
        rig.Hold(BlockIds.ControlBox, 1);
        rig.Client.RequestPlace(rig.At(2), 1);
        Assert.Eventually(() => Controls.IsBox(rig.Block(rig.At(2))), rig.Pump, "hängt an der Wand");
        Assert.Equal(1, Modern.FacingOf(rig.Block(rig.At(2))), "im Osten");
        rig.Server.SetControlRuleForTest(rig.At(2), Rule(ControlCondition.Clock, number: 20, until: 30));
        Assert.Eventually(() => Controls.ConditionOf(rig.Block(rig.At(2))) == ControlCondition.Clock && On(rig, rig.At(2)), rig.Pump, "die Schaltuhr schaltet ein");
        rig.Client.RequestBreak(rig.At(2));
        Assert.Eventually(() => rig.Block(rig.At(2)) == BlockIds.Air, rig.Pump, "abgebaut");
        Assert.Eventually(() => rig.Total(BlockIds.ControlBox) == 1, rig.Pump, "man bekommt ihn wieder, gleich in welchem Zustand");
        rig.Build((rig.At(2), (ushort)(BlockIds.ControlBox + 1)));
        Assert.Equal(default(ControlRule), rig.Server.ControlRuleForTest(rig.At(2)), "ein neuer an derselben Stelle fängt mit der Dämmerung an");
        Assert.True(Recipes.All.Any(r => r.Output.Id == BlockIds.ControlBox && r.Inputs.Contains(ItemIds.ControlBoard)) && Recipes.All.Any(r => r.Output.Id == BlockIds.Sprinkler), "Rezepte");
    }

    // ---------------- Im Netz ----------------

    [Test]
    public static void TheDuskSwitchLightsTheLampBehindIt()
    {
        using var rig = new Rig();
        rig.Server.SetTimeOfDayForTest(12);
        var (battery, box, lamp) = Row(rig);
        Ticks(rig, 60);
        Assert.True(!On(rig, box) && !Met(rig, box) && !On(rig, lamp), "am Mittag bleibt alles aus");
        Assert.True(rig.Server.GridAt(box) is { Enough: true, Want: Controls.BoxWatts }, $"der offene Kasten bekommt seinen Strom ({rig.Server.GridAt(box)})");
        Assert.True(rig.Server.GridAt(lamp) is null or { Got: 0 }, "die Lampe nicht");

        rig.Server.SetTimeOfDayForTest(23);
        Assert.Eventually(() => On(rig, box) && Met(rig, box) && On(rig, lamp), rig.Pump, "in der Nacht brennt sie");
        Assert.True(rig.Server.GridAt(battery) is { } g && g.Net == rig.Server.GridAt(lamp)!.Value.Net, "ein Netz");
        rig.Server.SetTimeOfDayForTest(11);
        Assert.Eventually(() => !On(rig, box) && !On(rig, lamp), rig.Pump, "am Morgen geht sie aus");

        // „dann aus“ dreht es um
        rig.Server.SetControlRuleForTest(box, Rule(ControlCondition.Light, off: true));
        Assert.Eventually(() => On(rig, box) && !Met(rig, box) && On(rig, lamp), rig.Pump, "dunkel: aus, also jetzt an, und das Lämpchen ist dunkel");
    }

    [Test]
    public static void WithoutPowerItDropsOut()
    {
        using var rig = new Rig();
        rig.Server.SetTimeOfDayForTest(23);
        var (battery, box, lamp) = Row(rig);
        Assert.Eventually(() => On(rig, box) && On(rig, lamp), rig.Pump, "an");
        rig.Server.SetBatteryForTest(battery, 0);
        Assert.Eventually(() => !On(rig, box) && !Met(rig, box) && !On(rig, lamp), rig.Pump, "Akku leer: fällt ab, das Lämpchen ist dunkel");
        Assert.Equal("Kein Strom", rig.Server.FurnaceInfoForTest(box), "Fenster");
        rig.Server.SetBatteryForTest(battery, 1);
        Assert.Eventually(() => On(rig, box) && On(rig, lamp), rig.Pump, "und kommt von selbst wieder");
        // Nichts dahinter: Er prüft trotzdem
        rig.Server.SetBlocks((lamp, BlockIds.Air));
        rig.Server.SetTimeOfDayForTest(12);
        Assert.Eventually(() => !On(rig, box), rig.Pump, "aus, obwohl nichts an ihm hängt");
        rig.Server.SetTimeOfDayForTest(23);
        Assert.Eventually(() => On(rig, box) && rig.Server.GridAt(box) is { Want: Controls.BoxWatts, Enough: true }, rig.Pump, "und wieder an");
    }

    [Test]
    public static void TwoBoxesInARowNeedBoth()
    {
        using var rig = new Rig();
        rig.Server.SetTimeOfDayForTest(12);
        var (_, box, lamp) = Row(rig);
        var second = rig.At(3);
        var last = rig.At(4);
        rig.Build((lamp, BlockIds.Air));
        rig.Build((rig.At(2, 0, -1), BlockIds.Stone), (lamp, BlockIds.ControlBox), (rig.At(3, -1), BlockIds.Stone), (second, Bulb));
        rig.Server.SetControlRuleForTest(lamp, Rule(ControlCondition.Light, more: true));
        Ticks(rig, 60);
        Assert.True(!On(rig, box) && !On(rig, lamp) && !On(rig, second), "der erste trennt: der zweite hat keinen Strom");
        rig.Server.SetControlRuleForTest(box, Rule(ControlCondition.Clock, number: 20, until: 30));
        Assert.Eventually(() => On(rig, box) && On(rig, lamp) && On(rig, second), rig.Pump, "Mittag und hell: beide leiten");
        rig.Server.SetControlRuleForTest(lamp, Rule(ControlCondition.Light));
        Assert.Eventually(() => On(rig, box) && !On(rig, lamp) && !On(rig, second), rig.Pump, "Mittag, aber nicht dunkel");
        Assert.True(!On(rig, last), "sonst nichts");
    }

    // ---------------- Fühler ----------------

    [Test]
    public static void TheThermometerReadsTheAirAndTheRoom()
    {
        using var rig = new Rig();
        var (_, box, lamp) = Row(rig);
        rig.Server.SetControlRuleForTest(box, Rule(ControlCondition.Temperature, number: 10));
        Ticks(rig, 60);
        Assert.True(!On(rig, box) && rig.Server.FurnaceInfoForTest(box) == $"Hier: {15.0:0.0} °C", $"15 °C ({rig.Server.FurnaceInfoForTest(box)})");
        rig.Server.AirTemperatureForTest = 8;
        Assert.Eventually(() => On(rig, box) && On(rig, lamp), rig.Pump, "8 °C: heizen", 15000);
        rig.Server.AirTemperatureForTest = 10.5;
        Ticks(rig, 100);
        Assert.True(On(rig, box), "10,5 °C: bleibt an");
        rig.Server.AirTemperatureForTest = 12;
        Assert.Eventually(() => !On(rig, box) && !On(rig, lamp), rig.Pump, "12 °C: aus", 15000);

        // Ein Zimmer: Der Fühler misst die Luft darin
        rig.Server.AirTemperatureForTest = -20;
        var shell = new List<(BlockPos, ushort)>();
        for (int x = 0; x <= 4; x++)
        for (int y = 0; y <= 3; y++)
        for (int z = 0; z <= 4; z++)
            if (x is 0 or 4 || y is 0 or 3 || z is 0 or 4) shell.Add((rig.At(x, y + 4, z), BlockIds.Stone));
        rig.Build([.. shell]);
        Assert.Equal(-20, rig.Server.PlaceTemperatureForTest(rig.At(6, 5)), "draußen");
        rig.Server.SetRoomTemperatureForTest(rig.At(2, 5, 2), 5);
        Assert.True(rig.Server.PlaceTemperatureForTest(rig.At(2, 5, 2)) > 0, "drinnen");
    }

    [Test]
    public static void TheCounterCountsTheChestAndTheWholeStore()
    {
        using var rig = new Rig();
        var (_, box, lamp) = Row(rig);
        rig.Server.SetControlRuleForTest(box, Rule(ControlCondition.Stock, item: ItemIds.Flour, number: 64));
        Ticks(rig, 60);
        Assert.True(!On(rig, box) && !Met(rig, box) && rig.Server.FurnaceInfoForTest(box) == "Keine Truhe und kein Lager daneben", "ohne Lager trifft nichts zu");

        var chest = rig.At(1, -1);
        rig.Build((chest, BlockIds.Chest));
        Assert.Eventually(() => On(rig, box) && On(rig, lamp), rig.Pump, "leere Truhe: mahlen");
        rig.Server.PutInContainerForTest(chest, 0, new ItemStack(ItemIds.Flour, 64));
        Ticks(rig, 60);
        Assert.True(On(rig, box) && rig.Server.FurnaceInfoForTest(box) == "Da: 64 Stück", "64: noch an, sonst flackerte es");
        rig.Server.PutInContainerForTest(chest, 1, new ItemStack(ItemIds.Flour, 10));
        rig.Server.PutInContainerForTest(chest, 2, new ItemStack(ItemIds.Bone, 10));
        Assert.Eventually(() => !On(rig, box) && !On(rig, lamp), rig.Pump, "74: genug");
        rig.Server.PutInContainerForTest(chest, 1, ItemStack.Empty);
        Ticks(rig, 60);
        Assert.True(!On(rig, box), "genau 64 sind nicht weniger als 64");

        // Die Truhe hängt an einer Leitung: es zählt das ganze Lager, jede Truhe einmal
        var far = rig.At(1, -1, 3);
        rig.Build((rig.At(1, -1, 1), BlockIds.StoragePipe), (rig.At(1, -1, 2), BlockIds.StoragePipe), (far, BlockIds.Chest));
        rig.Server.PutInContainerForTest(chest, 0, new ItemStack(ItemIds.Flour, 30));
        Assert.Eventually(() => On(rig, box), rig.Pump, "30: mahlen");
        rig.Server.PutInContainerForTest(far, 0, new ItemStack(ItemIds.Flour, 50));
        Assert.Eventually(() => !On(rig, box) && rig.Server.FurnaceInfoForTest(box) == "Da: 80 Stück", rig.Pump, "80 im ganzen Lager");

        rig.Server.SetControlRuleForTest(box, Rule(ControlCondition.Stock, more: true, item: ItemIds.Flour, number: 79));
        Assert.Eventually(() => On(rig, box), rig.Pump, "mehr als 79");
    }

    [Test]
    public static void TheMotionSensorSeesPeopleAndAnimals()
    {
        using var rig = new Rig();
        var (_, box, lamp) = Row(rig);
        rig.Server.SetControlRuleForTest(box, Rule(ControlCondition.Motion));
        rig.Client.SendMove(new Vec3d(rig.O.X + 9.5, rig.O.Y, rig.O.Z + 0.5), 0, 0);
        Ticks(rig, 120);
        Assert.True(!On(rig, box) && rig.Server.FurnaceInfoForTest(box) == "Niemand da", "8 Blöcke weg: nichts");
        long came = rig.Server.TickForTest;
        rig.Client.SendMove(new Vec3d(rig.O.X + 6.5, rig.O.Y, rig.O.Z + 0.5), 0, 0);
        Assert.Eventually(() => On(rig, box) && Met(rig, box), rig.Pump, "in Reichweite: an");
        Assert.True(rig.Server.TickForTest - came <= 25, "ohne spürbare Pause");
        rig.Client.SendMove(new Vec3d(rig.O.X + 12.5, rig.O.Y, rig.O.Z + 0.5), 0, 0);
        long left = rig.Server.TickForTest;
        Assert.Eventually(() => !On(rig, box) && !On(rig, lamp), rig.Pump, "wieder weg: nach kurzer Zeit aus");
        Assert.True(rig.Server.TickForTest - left >= (Controls.MotionSeconds - 0.5) * 20, "aber nicht sofort");

        rig.Build((rig.At(1, -1, 3), BlockIds.Stone));
        int pig = rig.Server.SpawnAnimalForTest(EntityKind.Pig, 0, new Vec3d(rig.O.X + 1.5, rig.O.Y, rig.O.Z + 3.5));
        Assert.Eventually(() => On(rig, box), rig.Pump, "ein Schwein auch");
        rig.Server.RemoveCreatureForTest(pig);
        Assert.Eventually(() => !On(rig, box), rig.Pump, "weg");
    }

    [Test]
    public static void TheMoistureSensorAsksMostOfTheFields()
    {
        using var rig = new Rig();
        var (_, box, lamp) = Row(rig);
        rig.Server.SetControlRuleForTest(box, Rule(ControlCondition.Moisture));
        Ticks(rig, 60);
        Assert.True(!On(rig, box) && rig.Server.FurnaceInfoForTest(box) == "Kein Acker in der Nähe", "ohne Acker trifft nichts zu");
        var fields = Enumerable.Range(0, 5).Select(k => rig.At(k, -1, 4)).ToArray();
        rig.Build([.. fields.Select(p => (p, BlockIds.Farmland))]);
        foreach (var p in fields) rig.Server.SetMoistureForTest(p, 0.2);
        Assert.Eventually(() => On(rig, box) && On(rig, lamp), rig.Pump, "trocken: an");
        foreach (var p in fields.Take(2)) rig.Server.SetMoistureForTest(p, 1);
        Ticks(rig, 40);
        Assert.True(On(rig, box), "zwei von fünf sind nass: noch an");
        rig.Server.SetMoistureForTest(fields[2], 0.6);
        Ticks(rig, 40);
        Assert.True(On(rig, box), "der mittlere hat 60 %: gießt weiter bis 70");
        rig.Server.SetMoistureForTest(fields[2], 0.9);
        Assert.Eventually(() => !On(rig, box) && !On(rig, lamp), rig.Pump, "die meisten sind nass: aus");
    }

    // ---------------- Türen, Tore, Kupplungen ----------------

    [Test]
    public static void ItWorksDoorsHatchesAndClutchesLikeALever()
    {
        using var rig = new Rig();
        rig.Server.SetTimeOfDayForTest(12);
        var (battery, box, _) = Row(rig);
        var door = rig.At(1, 0, 1);
        var hatch = rig.At(1, 1);
        rig.Build((rig.At(1, -1, 1), BlockIds.Stone), (door, Doors.Make(BlockIds.WoodDoor, 0, false, false)), (door.Offset(0, 1, 0), Doors.Make(BlockIds.WoodDoor, 0, false, true)),
            (rig.At(1, 1, -1), BlockIds.Stone), (hatch, Gates.Hatch(BlockIds.WoodHatch, 0, true, true)), (rig.At(0, -1), BlockIds.Clutch));
        bool Door() => Doors.IsOpen(rig.Block(door)) && Doors.IsOpen(rig.Block(door.Offset(0, 1, 0)));
        Ticks(rig, 60);
        Assert.True(!Door() && Gates.IsOpen(rig.Block(hatch)) && rig.Block(rig.At(0, -1)) == BlockIds.Clutch, "frisch gesetzt und aus: rührt nichts an");

        rig.Server.SetTimeOfDayForTest(23);
        Assert.Eventually(() => On(rig, box) && Door() && rig.Block(rig.At(0, -1)) == BlockIds.ClutchEngaged, rig.Pump, "an: Tür auf, Kupplung eingerückt");
        Assert.True(Gates.IsOpen(rig.Block(hatch)), "die Falltür war schon offen");
        rig.Client.SendMove(new Vec3d(rig.O.X + 1.5, rig.O.Y, rig.O.Z + 3.5), 0, 0);
        rig.Client.UseBlock(door);
        Assert.Eventually(() => !Doors.IsOpen(rig.Block(door)), rig.Pump, "von Hand zu");
        Ticks(rig, 60);
        Assert.True(!Door(), "er lässt sie, bis er wieder umschaltet");

        rig.Server.SetTimeOfDayForTest(12);
        Assert.Eventually(() => !On(rig, box) && !Door() && !Gates.IsOpen(rig.Block(hatch)) && rig.Block(rig.At(0, -1)) == BlockIds.Clutch, rig.Pump, "aus: alles zu und ausgerückt");

        // Stromausfall bewegt nichts
        rig.Server.SetTimeOfDayForTest(23);
        Assert.Eventually(() => On(rig, box) && Door(), rig.Pump, "wieder auf");
        rig.Server.SetBatteryForTest(battery, 0);
        Assert.Eventually(() => !On(rig, box), rig.Pump, "ohne Strom");
        Ticks(rig, 60);
        Assert.True(Door(), "die Tür bleibt, wie sie ist");
    }

    [Test]
    public static void ItWaitsUntilNobodyStandsInTheDoor()
    {
        using var rig = new Rig();
        rig.Server.SetTimeOfDayForTest(23);
        var door = rig.At(1, 0, 1);
        rig.Build((rig.At(1, -1, 1), BlockIds.Stone), (door, Doors.Make(BlockIds.WoodDoor, 0, false, false)), (door.Offset(0, 1, 0), Doors.Make(BlockIds.WoodDoor, 0, false, true)));
        var (_, box, _) = Row(rig); // zuletzt: ein Kasten, der schon an ist, rührt eine neue Tür erst beim nächsten Umschalten an
        Assert.Eventually(() => Doors.IsOpen(rig.Block(door)), rig.Pump, "auf");
        var (x0, _, z0, x1, _, z1) = BlockRegistry.Get(Doors.Make(BlockIds.WoodDoor, 0, false, false)).Box; // das geschlossene Blatt sitzt am Rand: dort steht man im Weg
        rig.Client.SendMove(new Vec3d(door.X + (x0 + x1) / 32.0, door.Y, door.Z + (z0 + z1) / 32.0), 0, 0);
        Ticks(rig, 10);
        rig.Server.SetTimeOfDayForTest(12);
        Assert.Eventually(() => !On(rig, box), rig.Pump, "aus");
        Ticks(rig, 60);
        Assert.True(Doors.IsOpen(rig.Block(door)), "niemanden einklemmen");
        rig.Client.SendMove(new Vec3d(door.X + 0.5, door.Y, door.Z + 3.5), 0, 0);
        Assert.Eventually(() => !Doors.IsOpen(rig.Block(door)), rig.Pump, "holt es nach");
    }

    // ---------------- Fenster und Spielstand ----------------

    [Test]
    public static void EveryBoxTellsWhatItMeasures()
    {
        // Jeder Kasten misst in seinem eigenen Takt der Sekunde; diese beiden, links und rechts vom Akku, liegen vierzehn Takte auseinander. Das Fenster muss bei jedem mitlaufen
        using var rig = new Rig();
        rig.Server.SetTimeOfDayForTest(12);
        BlockPos first = rig.At(0), battery = rig.At(1), second = rig.At(2);
        rig.Server.AirTemperatureForTest = 15;
        rig.Build((battery, BlockIds.Battery), (rig.At(0, 0, -1), BlockIds.Stone), (first, BlockIds.ControlBox), (rig.At(2, 0, -1), BlockIds.Stone), (second, BlockIds.ControlBox));
        rig.Server.SetBatteryForTest(battery, 1);
        rig.Client.SendMove(new Vec3d(rig.O.X + 1.5, rig.O.Y, rig.O.Z + 2.5), 0, 0);
        foreach (var box in new[] { first, second })
        {
            rig.Client.UseBlock(box);
            Assert.Eventually(() => rig.Client.Container is { Kind: ContainerKind.ControlBox } c && c.Pos == box && c.Info.StartsWith("Tageslicht: "), rig.Pump, $"{box} zeigt, was er misst");
            rig.Client.CloseInventory();
            Assert.Eventually(() => rig.Client.Container is null, rig.Pump, "geschlossen");
        }
    }

    [Test]
    public static void TheWindowEditsTheRuleAndTheServerRefusesNonsense()
    {
        using var rig = new Rig();
        rig.Server.SetTimeOfDayForTest(12);
        var (_, box, _) = Row(rig);
        void Stays(ControlRule expected, string what)
        {
            Ticks(rig, 10);
            Assert.Equal(expected, rig.Server.ControlRuleForTest(box), what);
        }

        rig.Client.ControlEdit(ControlField.ThenOff, 1);
        Stays(default, "ohne offenes Fenster geht nichts");

        rig.Client.SendMove(new Vec3d(rig.O.X + 1.5, rig.O.Y, rig.O.Z + 2.5), 0, 0);
        rig.Client.UseBlock(box);
        Assert.Eventually(() => rig.Client.Container is { Kind: ContainerKind.ControlBox, Setting: 0, Setting2: 0 }, rig.Pump, "Fenster offen");
        Assert.Eventually(() => rig.Client.Container!.Info.StartsWith("Tageslicht: "), rig.Pump, $"zeigt, was er misst ({rig.Client.Container!.Info})");

        rig.Client.ControlEdit(ControlField.Condition, (int)ControlCondition.Stock * 2);
        rig.Client.ControlEdit(ControlField.Item, ItemIds.Flour);
        rig.Client.ControlEdit(ControlField.Number, 10);
        rig.Client.ControlEdit(ControlField.Number, 100);
        var rule = Rule(ControlCondition.Stock, item: ItemIds.Flour, number: ItemStack.MaxStack + 110);
        Assert.Eventually(() => rig.Client.Container is { } c && ControlRule.Of(c.Setting, c.Setting2) == rule, rig.Pump, "die neue Regel kommt zurück");
        Assert.Eventually(() => Controls.ConditionOf(rig.Block(box)) == ControlCondition.Stock, rig.Pump, "der Fühler wechselt sofort");

        foreach (var (field, value) in new[] { (ControlField.Condition, 99), (ControlField.Item, 65535), (ControlField.Item, -1), (ControlField.Number, 100_000), (ControlField.Until, 3), (ControlField.ThenOff, 7), ((ControlField)77, 1) })
        {
            rig.Client.ControlEdit(field, value);
            Stays(rule, $"abgewiesen: {field} = {value}");
        }
        rig.Client.ContainerSetting(SettingKey.ChestRule, 5);
        Stays(rule, "auch nicht auf dem Weg der anderen Fenster");
        Assert.True(rig.Client.Container is { Kind: ContainerKind.ControlBox }, "das Fenster bleibt offen");
    }

    [Test]
    public static void RuleAndStateSurviveARestart()
    {
        string dir = MechanicsTests.TempDir();
        var rule = Rule(ControlCondition.Clock, off: true, item: ItemIds.Flour, number: 16, until: 41);
        BlockPos box = default, second = default, field = default;
        try
        {
            void Run(Action<GameServer, GameClient, BlockPos, Action> play)
            {
                using var server = new GameServer(MechanicsTests.Options(dir));
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                play(server, a, MechanicsTests.Area(a, Pump), Pump);
            }
            Run((server, a, o, pump) =>
            {
                (box, second, field) = (o.Offset(1, 0, 0), o.Offset(1, 0, 3), o.Offset(0, 0, 5));
                server.SetBlocks((o, BlockIds.Battery), (box.Offset(0, 0, -1), BlockIds.Stone), (box, BlockIds.ControlBox), (second.Offset(0, 0, -1), BlockIds.Stone), (second, BlockIds.ControlBox), (field, BlockIds.Farmland));
                Assert.Eventually(() => Controls.IsBox(a.World.GetBlock(second)), pump, "stehen");
                server.SetBatteryForTest(o, 1);
                server.SetControlRuleForTest(box, rule);
                Assert.Eventually(() => Controls.ConditionOf(a.World.GetBlock(box)) == ControlCondition.Clock, pump, "Schaltuhr");
            });
            Run((server, a, o, pump) =>
            {
                Assert.Eventually(() => Controls.IsBox(a.World.GetBlock(box)) && Controls.IsBox(a.World.GetBlock(second)), pump, "Kästen wieder da");
                Assert.Equal(rule, server.ControlRuleForTest(box), "die Regel auch");
                Assert.Equal(default(ControlRule), server.ControlRuleForTest(second), "und der andere ist noch ein Dämmerungsschalter");
                server.SetBatteryForTest(o, 1);
                server.SetTimeOfDayForTest(23);
                Assert.Eventually(() => Electrics.IsOn(a.World.GetBlock(box)), pump, "schaltet weiter: 23 Uhr liegt außerhalb, also an");
            });
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    // ---------------- Beregner ----------------

    [Test]
    public static void TheSprinklerReachesEveryBedAroundIt()
    {
        var w = new Blocks();
        for (int x = -9; x <= 9; x++)
        for (int z = -9; z <= 9; z++)
            w[x, 0, z] = BlockIds.Farmland;
        var head = new BlockPos(0, 1, 0);
        w[0, 1, 0] = Controls.SprinklerState(true, SprinklerWant.Power);
        const int side = 2 * Controls.SprinklerRadius + 1;
        Assert.Equal(5, Controls.SprinklerRadius, "fünf Blöcke Umkreis");
        Assert.Equal(side * side, Controls.Watered(w, head).Count, "11 × 11, auch unter ihm");

        // eine Reihe Zäune auf Bodenhöhe hält nichts ab, eine zwei Blöcke hohe Mauer schon
        for (int z = -9; z <= 9; z++) w[2, 1, z] = BlockIds.Stone;
        Assert.True(Controls.Watered(w, head).Any(p => p.X > 2) && !Controls.Watered(w, head).Any(p => p.X == 2), "über eine niedrige Mauer hinweg; unter ihr ist kein Beet");
        for (int z = -9; z <= 9; z++) w[2, 2, z] = BlockIds.Stone;
        Assert.True(!Controls.Watered(w, head).Any(p => p.X >= 2) && Controls.Watered(w, head).Count == side * (Controls.SprinklerRadius + 2), "eine hohe Mauer hält das Wasser auf");
        Assert.True(Controls.IsWatered(w, new BlockPos(-5, 0, 5)) && !Controls.IsWatered(w, new BlockPos(3, 0, 0)) && !Controls.IsWatered(w, new BlockPos(-6, 0, 0)), "umgekehrt gefragt");

        // ein tieferes und ein höheres Beet
        w[-4, 0, 0] = BlockIds.Air;
        w[-4, -2, 0] = BlockIds.Farmland;
        w[-3, 1, 0] = BlockIds.Farmland;
        var all = Controls.Watered(w, head);
        Assert.True(all.Contains(new BlockPos(-4, -2, 0)) && all.Contains(new BlockPos(-3, 1, 0)) && !all.Contains(new BlockPos(-3, 0, 0)), "Stufen im Gelände");
        w[0, 1, 0] = Controls.SprinklerState(false, SprinklerWant.Water);
        Assert.True(!Controls.IsWatered(w, new BlockPos(-5, 0, 5)), "nur wenn er läuft");
    }

    /// <summary>
    /// Wasser im Becken am Ursprung, Pumpe östlich davon mit Windrotor (60 l/min), dann ein Rohr, darauf der Beregner, daneben der Akku.
    /// Das Feld liegt so weit vom Becken weg, dass es von selbst trocken bleibt.
    /// </summary>
    internal static (BlockPos Water, BlockPos Sprinkler, BlockPos Battery, BlockPos[] Fields) Garden(Rig rig)
    {
        BlockPos sprinkler = rig.At(5, 1), battery = rig.At(6, 1);
        var fields = Enumerable.Range(4, 7).Select(x => rig.At(x, 0, -5)).ToArray();
        rig.Server.AirTemperatureForTest = 15;
        rig.Build([(rig.At(0, -1), BlockIds.Stone), (rig.At(-1), BlockIds.Stone), (rig.At(0, 0, -1), BlockIds.Stone), (rig.At(0, 0, 1), BlockIds.Stone), (rig.At(1), Facings.Make(BlockIds.Pump, 1)),
            (rig.At(1, 1), PowerNet.Gear(3, 4)), (rig.At(1, 1, 1), BlockIds.AxleZ), (rig.At(1, 1, 2), Rotors.Make(RotorKind.WindSmall, 1, 2)), (rig.At(0), BlockIds.Water),
            (rig.At(2), BlockIds.WaterPipe), (rig.At(3), BlockIds.WaterPipe), (rig.At(4), BlockIds.WaterPipe), (rig.At(5), BlockIds.WaterPipe),
            (sprinkler, BlockIds.Sprinkler), (rig.At(6), BlockIds.Stone), (battery, BlockIds.Battery), .. fields.Select(p => (p, BlockIds.Farmland))]);
        foreach (var p in fields) rig.Server.SetMoistureForTest(p, 0.1);
        return (rig.At(0), sprinkler, battery, fields);
    }

    [Test]
    public static void TheSprinklerNeedsWaterPowerAndNoFrost()
    {
        using var rig = new Rig();
        var (water, sprinkler, battery, fields) = Garden(rig);
        double Moisture() => rig.Server.SoilDetailsAt(fields[3])!.Value.Moisture;
        bool Stands(SprinklerWant want) => rig.Block(sprinkler) == Controls.SprinklerState(false, want);

        Assert.Eventually(() => rig.Server.WaterAt(sprinkler) is { Supply: > 0 }, rig.Pump, "am Wassernetz");
        Ticks(rig, 40);
        Assert.True(Stands(SprinklerWant.Power) && rig.Server.WaterAt(sprinkler) is { Got: 0 } && Moisture() < 0.3, $"ohne Strom: steht und nimmt kein Wasser ({rig.Server.WaterAt(sprinkler)}, {Moisture()})");

        rig.Server.SetBatteryForTest(battery, 1);
        Assert.Eventually(() => Controls.IsRaining(rig.Block(sprinkler)), rig.Pump, "läuft");
        Assert.True(rig.Server.GridAt(sprinkler) is { Want: Controls.SprinklerWatts, Enough: true } && rig.Server.WaterAt(sprinkler) is { Got: Controls.SprinklerUse },
            $"40 W und 20 l/min ({rig.Server.GridAt(sprinkler)}, {rig.Server.WaterAt(sprinkler)})");
        Assert.Eventually(() => fields.All(p => rig.Server.SoilDetailsAt(p)!.Value.Moisture > 0.99), rig.Pump, "alle Beete werden nass");

        rig.Server.AirTemperatureForTest = -3;
        Assert.Eventually(() => Stands(SprinklerWant.Warmth), rig.Pump, "Frost: aus", 15000);
        Ticks(rig, 20);
        Assert.True(rig.Server.GridAt(sprinkler) is { Want: 0 } && rig.Server.WaterAt(sprinkler) is { Got: 0 }, "und braucht dann nichts");
        rig.Server.AirTemperatureForTest = 15;
        Assert.Eventually(() => Controls.IsRaining(rig.Block(sprinkler)), rig.Pump, "taut wieder auf", 15000);

        rig.Server.SetBlocks((water, BlockIds.Stone));
        Assert.Eventually(() => Stands(SprinklerWant.Water), rig.Pump, "Becken leer: kein Wasser");
        Ticks(rig, 20);
        Assert.True(rig.Server.GridAt(sprinkler) is { Want: 0 }, "dann will er auch keinen Strom");
        rig.Server.SetBlocks((water, BlockIds.Water));
        Assert.Eventually(() => Controls.IsRaining(rig.Block(sprinkler)), rig.Pump, "Wasser ist wieder da", 15000);
        rig.Server.SetBatteryForTest(battery, 0);
        Assert.Eventually(() => Stands(SprinklerWant.Power), rig.Pump, "Akku leer");
    }

    [Test]
    public static void ADryFieldWatersItself()
    {
        using var rig = new Rig();
        var (_, sprinkler, battery, fields) = Garden(rig);
        // Der Akku wandert hinter den Steuerkasten: Beregner, Kasten, Akku
        var far = rig.At(7, 1);
        rig.Build((battery, BlockIds.Air));
        rig.Build((rig.At(6, 1, 1), BlockIds.Stone), (battery, (ushort)(BlockIds.ControlBox + 2)), (rig.At(7), BlockIds.Stone), (far, BlockIds.Battery));
        rig.Server.SetControlRuleForTest(battery, Rule(ControlCondition.Moisture));
        rig.Server.SetBatteryForTest(far, 1);
        Assert.Eventually(() => On(rig, battery) && Controls.IsRaining(rig.Block(sprinkler)), rig.Pump, "trocken: der Kasten schaltet ihn ein");
        Assert.Eventually(() => !On(rig, battery) && !Controls.IsRaining(rig.Block(sprinkler)), rig.Pump, "nass genug: wieder aus");
        Assert.True(rig.Server.SoilDetailsAt(fields[3])!.Value.Moisture >= Controls.MoistFrom - 0.01, "gegossen");
        foreach (var p in fields) rig.Server.SetMoistureForTest(p, 0.3);
        Assert.Eventually(() => On(rig, battery) && Controls.IsRaining(rig.Block(sprinkler)), rig.Pump, "ausgetrocknet: gießt wieder");
    }

    [Test]
    public static void AWateredFieldStaysMoistWhileNobodyIsThere()
    {
        using var rig = new Rig();
        var (_, sprinkler, battery, fields) = Garden(rig);
        var other = rig.At(-3, 0, -7);
        rig.Build((other, BlockIds.Farmland));
        rig.Server.SetBatteryForTest(battery, 1);
        Assert.Eventually(() => rig.Server.SoilDetailsAt(fields[3])!.Value.Moisture > 0.99, rig.Pump, "gegossen");
        rig.Server.SetMoistureForTest(other, 1);
        rig.Server.SetBatteryForTest(battery, 0);
        Assert.Eventually(() => !Controls.IsRaining(rig.Block(sprinkler)), rig.Pump, "steht");
        // Zwei Wochen auf einmal: für den Acker war so lange niemand da
        rig.Server.PassDaysForTest(14);
        Ticks(rig, 40);
        double kept = rig.Server.SoilDetailsAt(fields[3])!.Value.Moisture, dry = rig.Server.SoilDetailsAt(other)!.Value.Moisture;
        Assert.True(kept > dry + 0.1, $"das beregnete Feld ist noch feuchter als das andere ({kept:0.00} gegen {dry:0.00})");
    }
}
