using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Strom (Epoche 7): Kennungen, Netzrechnung (Verlust, Durchsatz, Reihenfolge) und das Zusammenspiel mit Kraft und Dampf im Server.</summary>
public static class ElectricTests
{
    internal sealed class Blocks : IBlockAccess
    {
        public readonly Dictionary<BlockPos, ushort> Set = new();
        public ushort GetBlock(int x, int y, int z) => Set.GetValueOrDefault(new BlockPos(x, y, z), y < 100 ? BlockIds.Stone : BlockIds.Air);
        public bool IsLoaded(int x, int y, int z) => true;
        public ushort this[int x, int y, int z] { set => Set[new BlockPos(x, y, z)] = value; }

        /// <summary>Kabel am Boden von x0 bis x1.</summary>
        public void Line(int x0, int x1, int kind = 0, int z = 0)
        {
            for (int x = x0; x <= x1; x++) this[x, 100, z] = Cables.Kinds[kind].First;
        }
    }

    private static readonly ushort Bulb = ElectricLamps.Kinds[0].First;

    private static BlockPos At(int x, int z = 0, int y = 100) => new(x, y, z);

    private static GridFlow Solve(Blocks w, BlockPos start, GridSource[] sources, GridLoad[] loads)
    {
        var net = PowerGrid.Component(w, start, []);
        return PowerGrid.Solve(w, net, sources, loads);
    }

    private static bool Near(double a, double b, double by = 0.01) => System.Math.Abs(a - b) <= by;

    [Test]
    public static void IdsStatesAndRecipesFitTogether()
    {
        for (int id = BlockIds.ElectricFrom; id < BlockIds.ElectricEnd; id++)
        {
            ushort b = (ushort)id;
            var def = BlockRegistry.Get(b);
            Assert.True(def.Id == b && BlockRegistry.Exists(b), $"{id} ist angemeldet");
            Assert.True(Electrics.PartOf(b) != ElectricPart.None, $"{def.Name} gehört zum Strom");
            ushort item = Electrics.ItemOf(b);
            Assert.True(Electrics.ItemOf(item) == item && def.Drop == item, $"{def.Name}: fällt als sein Gegenstand");
            Assert.True(ItemCatalog.Listed.Any(d => d.Id == b) == (item == b), $"{def.Key}: genau einmal in der Liste");
            if (!Electrics.HasOnState(b)) continue;
            ushort on = Electrics.With(b, true), off = Electrics.With(b, false);
            Assert.True(Electrics.IsOn(on) && !Electrics.IsOn(off) && Facings.Of(on) == Facings.Of(off) && Facings.Of(on) == Facings.Of(b), $"{def.Key}: an und aus in derselben Richtung");
            Assert.Equal(b, Facings.Make(Facings.Base(b), Facings.Of(b)), $"{def.Key}: Richtung hin und zurück");
        }
        foreach (var kind in Cables.Kinds)
            for (int d = 0; d < 6; d++)
                Assert.True(Cables.MountDir(Cables.Make(kind, d)) == d && Cables.Of(Cables.Make(kind, d)) == kind, $"{kind.Name}: Seite {d}");
        Assert.True(Cables.Kinds.Zip(Cables.Kinds.Skip(1)).All(p => p.Second.Loss < p.First.Loss && p.Second.MaxWatts > p.First.MaxWatts), "bessere Kabel: weniger Verlust, mehr Durchsatz");
        Assert.True(Cables.Kinds.Take(Cables.Early).All(k => k.Loss > 0) && Cables.Kinds.Skip(Cables.Early).All(k => k.Loss == 0), "ohne Verlust erst in der Moderne");
        foreach (var id in Electrics.IconItems.Where(i => i != BlockIds.ElectricMotor))
        {
            var ways = ItemCatalog.RecipesFor(id).ToArray();
            int blown = ways.Count(w => w.Id is >= Selfcraft.Core.Content.KilnIds.FirstRecipe and < Selfcraft.Core.Content.KilnIds.FirstRecipe + Selfcraft.Core.Content.KilnIds.Recipes);
            Assert.Equal(id == ElectricLamps.Kinds[0].First ? 1 : 0, blown, $"{ItemRegistry.Get(id).Name}: Rezept mit geblasener Glaskugel (nur die Glühlampe)");
            Assert.True(ways.Length - blown == 1, $"{ItemRegistry.Get(id).Name}: ein Rezept");
        }
        // der Motor hat drei: das alte, den genaueren Weg über die Werkzeugmaschinen (MachiningItems.cs) und den mit Lagerschalen (Content/Late)
        Assert.True(ItemCatalog.RecipesFor(BlockIds.ElectricMotor).Select(r => r.Id).Order().SequenceEqual([1209, 3204, 54720]), "Elektromotor: genau die Rezepte 1209, 3204 und 54720");
        Recipes.CheckDistinct();
        // Kein Perpetuum mobile: der Motor braucht mehr, als ein Dynamo aus derselben Kraft macht
        Assert.True(Electrics.MotorWattsPerForce > Electrics.DynamoWattsPerForce && Electrics.MotorWattsPerForce >= Electrics.SteamWattsPerForce, "Motor und Dynamo im Kreis geben nichts dazu");
        // Vorgabe des Nutzers: das Rad gibt wenig ohne Brennstoff, der Dampf ein Mehrfaches
        Assert.True(Mechanics.SteamEnginePower * Electrics.SteamWattsPerForce >= 3 * Electrics.DynamoMaxForce * Electrics.DynamoWattsPerForce, "Dampf gibt ein Mehrfaches vom größten Rad");
    }

    [Test]
    public static void CablesLoseAndLimit()
    {
        // Quelle bei 0, zehn Kabel, Lampe bei 11
        var w = new Blocks { [0, 100, 0] = BlockIds.Battery, [11, 100, 0] = Bulb };
        w.Line(1, 10);
        var flow = Solve(w, At(0), [new(At(0), 100)], [new(At(11), 5)]);
        double share = System.Math.Pow(0.99, 10);
        Assert.True(Near(flow.Got[At(11)], 5) && Near(flow.Given[At(0)], 5 / share) && Near(flow.Lost, 5 / share - 5), $"Verlust über zehn Kabel ({flow.Given[At(0)]:0.###})");
        Assert.True(Near(flow.Carried[At(5)], 5 / share), "durch jedes Kabel geht, was die Quelle gibt");

        // Durchsatz: durch ein Kupferkabel gehen 120 W, auch wenn mehr da ist
        w[11, 100, 0] = BlockIds.ElectricFurnace;
        flow = Solve(w, At(0), [new(At(0), 1000)], [new(At(11), 500)]);
        Assert.True(Near(flow.Given[At(0)], 120) && Near(flow.Got[At(11)], 120 * share), $"Kupfer trägt 120 W ({flow.Got[At(11)]:0.#})");
        w.Line(1, 10, 2);
        flow = Solve(w, At(0), [new(At(0), 1000)], [new(At(11), 500)]);
        Assert.True(Near(flow.Got[At(11)], 500) && flow.Lost < 6, "Starkstromkabel trägt alles und verliert wenig");

        // Zweiter Weg: ist der kurze voll, geht der Rest über den langen
        w = new Blocks { [0, 100, 0] = BlockIds.Battery, [4, 100, 0] = BlockIds.ElectricFurnace };
        w.Line(1, 3);
        w.Line(0, 4, 0, 1);
        flow = Solve(w, At(0), [new(At(0), 1000)], [new(At(4), 200)]);
        Assert.True(Near(flow.Got[At(4)], 200, 0.1), $"zwei Kabel nebeneinander tragen mehr als eines ({flow.Got[At(4)]:0.#})");
    }

    [Test]
    public static void NearestFirstBatteriesLast()
    {
        // Erzeuger 0, Lampen bei z = 1 an x = 2, 5 und 8, Akku bei 10
        var w = new Blocks { [0, 100, 0] = BlockIds.Dynamo, [10, 100, 0] = BlockIds.Battery };
        w.Line(1, 9);
        foreach (int x in (int[])[2, 5, 8]) w[x, 100, 1] = Bulb;
        GridLoad[] lamps = [new(At(8, 1), 5), new(At(2, 1), 5), new(At(5, 1), 5)];
        var charge = new GridLoad(At(10), 120, Charging: true);

        var flow = Solve(w, At(0), [new(At(0), 7)], [.. lamps, charge]);
        Assert.True(Near(flow.Got[At(2, 1)], 5) && flow.Got[At(5, 1)] is > 1 and < 2 && !flow.Got.ContainsKey(At(8, 1)), "zu wenig Strom: die nächste Lampe zuerst");
        Assert.True(!flow.Got.ContainsKey(At(10)), "der Akku lädt nur mit dem Rest");

        // Akku hilft aus, aber nur so weit, wie der Erzeuger nicht reicht, und lädt sich nicht selbst
        flow = Solve(w, At(0), [new(At(0), 7), new(At(10), 240, Battery: true)], [.. lamps, charge]);
        Assert.True(lamps.All(l => Near(flow.Got[l.Pos], 5)) && flow.Given[At(10)] is > 8 and < 9 && Near(flow.Given[At(0)], 7), $"der Akku gibt, was fehlt ({flow.Given[At(10)]:0.##})");
        Assert.True(!flow.Got.ContainsKey(At(10)), "ein Akku lädt nicht aus sich selbst");

        // Überschuss lädt
        flow = Solve(w, At(0), [new(At(0), 60), new(At(10), 240, Battery: true)], [.. lamps, charge]);
        Assert.True(!flow.Given.ContainsKey(At(10)) && flow.Got[At(10)] is > 38 and < 45, $"der Rest lädt den Akku ({flow.Got[At(10)]:0.#})");
    }

    [Test]
    public static void SwitchDuctAndCorners()
    {
        // Leitung mit Schalter an einer Wand bei x = 4 (z = −1 fest)
        var w = new Blocks { [0, 100, 0] = BlockIds.Battery, [4, 100, -1] = BlockIds.Stone, [8, 100, 0] = Bulb };
        w.Line(1, 7);
        int north = Enumerable.Range(0, 4).First(f => PowerNet.Step(At(4), PowerNet.FacingDir(f)) == At(4, -1));
        ushort off = Facings.Make(BlockIds.PowerSwitch, north);
        w[4, 100, 0] = off;
        var net = PowerGrid.Component(w, At(0), []);
        Assert.True(!net.Contains(At(8)) && !net.Contains(At(5)), "offener Schalter trennt");
        w[4, 100, 0] = Electrics.With(off, true);
        net = PowerGrid.Component(w, At(0), []);
        Assert.True(net.Contains(At(8)), "geschlossener Schalter verbindet");

        // Durchführung in der Mauer
        w[4, 100, 0] = BlockIds.CableDuct;
        Assert.True(PowerGrid.Component(w, At(0), []).Contains(At(8)), "Kabeldurchführung verbindet");
        w[4, 100, 0] = BlockIds.Stone;
        Assert.True(!PowerGrid.Component(w, At(0), []).Contains(At(8)), "Stein nicht");

        // Um die Außenkante: oben auf dem Block (0,99) und außen an seiner Seite
        w = new Blocks();
        w[0, 100, 0] = Cables.Make(Cables.Kinds[0], 3);
        for (int y = 95; y < 100; y++) w[1, y, 0] = BlockIds.Air;
        int west = Enumerable.Range(0, 6).First(d => PowerNet.Step(At(1), d) == At(0));
        w[1, 99, 0] = Cables.Make(Cables.Kinds[0], west);
        net = PowerGrid.Component(w, At(0), []);
        Assert.True(net.Count == 2 && net.Contains(At(1, 0, 99)), "Kabel laufen um die Außenkante");
        Assert.True(PowerGrid.Component(w, At(1, 0, 99), []).Contains(At(0)), "in beide Richtungen");
        w[1, 100, 0] = BlockIds.Stone;
        Assert.True(PowerGrid.Component(w, At(0), []).Count == 1, "aber nicht durch einen Block über der Kante");
    }

    [Test]
    public static void WheelDynamoLightsLampsAndChargesBattery()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var o = MechanicsTests.Area(a, Pump);
            MechanicsTests.Stream(server, o);
            // Das Rad steht schon; dazu kommt nur der Dynamo an seine Achse
            var dyn = o.Offset(1, 0, 0);
            ushort dynamo = Electrics.PlaceShaft(a.World, dyn, BlockIds.Dynamo, 0);
            Assert.Eventually(() => a.World.GetBlock(o) == BlockIds.WaterWheel, Pump, "Rad steht");
            dynamo = Electrics.PlaceShaft(a.World, dyn, BlockIds.Dynamo, 0);
            Assert.True(PowerNet.Step(dyn, PowerNet.FacingDir(Facings.Of(dynamo))) == o, "der Dynamo dreht seine Welle von selbst zum Rad");
            var lamp = o.Offset(6, 0, 0);
            var battery = o.Offset(4, 0, 1);
            var set = new List<(BlockPos, ushort)> { (dyn, dynamo), (lamp, Bulb), (battery, BlockIds.Battery) };
            for (int x = 2; x <= 5; x++) { set.Add((o.Offset(x, -1, 0), BlockIds.Stone)); set.Add((o.Offset(x, 0, 0), Cables.Kinds[0].First)); }
            set.Add((lamp.Offset(0, -1, 0), BlockIds.Stone));
            server.SetBlocks(set.ToArray());
            Assert.Eventually(() => ElectricLamps.IsOn(a.World.GetBlock(lamp)), Pump, "die Glühlampe brennt am Wasserrad");
            Assert.Eventually(() => server.GridAt(dyn) is { } g && Near(g.Net.Made, Rotors.SmallWaterMax * Electrics.DynamoWattsPerForce, 1), Pump,
                $"kleines Rad: {Rotors.SmallWaterMax * Electrics.DynamoWattsPerForce} W, sobald das Wasser alle Schaufeln erreicht");
            Assert.True(BlockRegistry.Get(a.World.GetBlock(lamp)).LightEmission == 14, "sie leuchtet");
            Assert.Eventually(() => server.BatteryAt(battery) > 0.02, Pump, "der Rest lädt den Akku", 20000);
            Assert.Eventually(() => a.World.GetBlock(battery) == BlockIds.Battery + 1, Pump, "die erste Ladelampe geht an");

            // Rad weg: der Akku übernimmt, bis er leer ist
            server.SetBatteryForTest(battery, 0.5);
            server.SetBlocks((dyn, BlockIds.Air));
            Assert.Eventually(() => server.GridAt(battery) is { } b && b.Given > 4, Pump, "der Akku übernimmt");
            Assert.True(ElectricLamps.IsOn(a.World.GetBlock(lamp)), "Lampe bleibt an");
            server.SetBatteryForTest(battery, 0);
            Assert.Eventually(() => !ElectricLamps.IsOn(a.World.GetBlock(lamp)), Pump, "leer: Lampe aus");
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void SteamGivesAMultipleWhileItBurns()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var o = MechanicsTests.Area(a, Pump);
            ushort engine = Facings.Make(BlockIds.SteamEngine, 0);
            int back = PowerNet.FacingDir(0);
            var gen = PowerNet.Step(o, back);
            var water = o.Offset(0, 1, 0); // Wasser darüber
            Assert.True(PowerNet.HasPort(engine, back), "die Dampfmaschine treibt an ihrer Rückseite");
            server.SetBlocks((o.Offset(0, -1, 0), BlockIds.Stone), (o, engine), (water.Offset(1, 0, 0), BlockIds.Stone), (water.Offset(-1, 0, 0), BlockIds.Stone),
                (water.Offset(0, 0, 1), BlockIds.Stone), (water.Offset(0, 0, -1), BlockIds.Stone), (water, BlockIds.Water), (gen.Offset(0, -1, 0), BlockIds.Stone));
            Assert.Eventually(() => a.World.GetBlock(o) == engine, Pump, "Maschine steht");
            ushort id = Electrics.PlaceShaft(a.World, gen, BlockIds.SteamGenerator, 1);
            Assert.True(PowerNet.Step(gen, PowerNet.FacingDir(Facings.Of(id))) == o, "der Generator dreht sich zur Dampfmaschine");
            server.SetBlocks((gen, id));
            Assert.Eventually(() => server.GridAt(gen) is { } g && g.Net.Made == 0, Pump, "ohne Feuer kein Strom");
            server.PutInContainerForTest(o, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 4));
            server.LightForTest(o);
            Assert.Eventually(() => server.GridAt(gen) is { } g && Near(g.Net.Made, Mechanics.SteamEnginePower * Electrics.SteamWattsPerForce, 1), Pump,
                $"mit Feuer und Wasser {Mechanics.SteamEnginePower * Electrics.SteamWattsPerForce} W");
        }
        finally { MechanicsTests.Cleanup(dir); }
    }
}
