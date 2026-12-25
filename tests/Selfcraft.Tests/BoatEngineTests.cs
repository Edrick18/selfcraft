using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Game = Selfcraft.Tests.BoatServerTests.Game;

namespace Selfcraft.Tests;

/// <summary>Kessel und Akku der Boote: heizen, Druck, Glut, Verbrauch, laden, leer mit der Stange, Scheinwerfer. Der See ist der aus <see cref="BoatServerTests"/>.</summary>
public static class BoatEngineTests
{
    private static readonly BoatDef Steamer = Boats.Get(BoatKind.Steamer), Electric = Boats.Get(BoatKind.Electric), Foil = Boats.Get(BoatKind.Foil);

    private static BoatEngineInfo Engine(Game g, int id) => g.Server.BoatEngineForTest(id)!;

    // ---------------- Regeln ----------------

    private sealed class OpenSea : IBlockAccess
    {
        public ushort GetBlock(int x, int y, int z) => y <= 4 ? BlockIds.Stone : y <= 10 ? BlockIds.Water : BlockIds.Air;
        public bool IsLoaded(int x, int y, int z) => true;
    }

    /// <summary>Fährt mit vollem Schub geradeaus; gibt den Verbrauch je Sekunde (Mittel der Takte in der Zeit) und das Tempo am Ende.</summary>
    private static (double Use, double Speed) Sail(BoatDef def, double from, double to, double power = 1)
    {
        var hull = new BoatBody(def) { Position = new Vec3d(0.5, 10.88 - def.Draft, 0.5) };
        double used = 0, before = 0;
        for (double t = 0; t < to; t += 0.05)
        {
            hull.Step(new OpenSea(), new BoatInput(1, 0, power), 0.05);
            double push = BoatEngine.Push(def, before, hull.Speed, 0.05);
            before = hull.Speed;
            if (t >= from) used += (def.Drive == BoatDrive.Steam ? BoatEngine.Burn(push) : BoatEngine.Watts(def, push, hull.Speed)) * 0.05;
        }
        return (used / (to - from), hull.Speed);
    }

    [Test]
    public static void StocksLastAsLongAsTheLexiconSays()
    {
        Assert.Equal(1, BoatEngine.Batteries(Electric), "ein Akku");
        Assert.Equal(2, BoatEngine.Batteries(Foil), "zwei Akkus");
        // Volllast: der Schub, den der Server aus dem Tempo abliest, ist der wirkliche
        var steam = Sail(Steamer, 30, 60);
        Assert.True(steam.Use is > 0.97 and < 1.03 && BoatEngine.Room(Steamer) / steam.Use / 60 is > 14 and < 16, $"Dampfboot: {steam.Use:0.00} je Sekunde");
        Assert.True(BoatEngine.Burn(0) < 0.3, "im Stand brennt wenig");
        var e = Sail(Electric, 30, 60);
        Assert.True(BoatEngine.Room(Electric) / e.Use / 60 is > 9 and < 11, $"Elektroboot: {BoatEngine.Room(Electric) / e.Use / 60:0.0} Minuten");
        var cruise = Sail(Foil, 30, 60);
        var start = Sail(Foil, 0, 1.5);
        Assert.True(BoatEngine.Room(Foil) / cruise.Use / 60 is > 9 and < 11, $"Tragflügelboot: {BoatEngine.Room(Foil) / cruise.Use / 60:0.0} Minuten");
        Assert.True(start.Use > cruise.Use * 1.5, $"beim Abheben braucht es am meisten ({start.Use:0} statt {cruise.Use:0} W)");
        Assert.Equal(0.0, BoatEngine.Watts(Electric, 0, 5), "ohne Schub kein Verbrauch");
        // Schub und Tempo gehören zusammen, die Stange schiebt alle etwa gleich schnell
        foreach (var def in new[] { Steamer, Electric, Foil })
        {
            foreach (double p in new[] { 0.2, 0.5, 1 })
            {
                double pace = Sail(def, 30, 60, p).Speed;
                Assert.True(System.Math.Abs(pace - def.Speed * BoatEngine.PaceShare(p)) < 0.15, $"{def.Name} mit {p}: {pace:0.0}");
                Assert.True(pace < BoatEngine.TopSpeed(def, p), $"{def.Name}: der Server glaubt es");
            }
            double poled = Sail(def, 30, 60, BoatEngine.PolePower(def)).Speed;
            Assert.True(poled is > 2.1 and < 2.7, $"{def.Name} mit der Stange: {poled:0.0}");
        }
    }

    // ---------------- Kessel ----------------

    [Test]
    public static void TheBoilerIsStokedLitAndRaisesSteam()
    {
        using var g = new Game();
        g.Stand();
        int id = g.Spawn(BoatKind.Steamer);
        g.Server.SetBoatFuelForTest(id, 0);
        // kalt und leer: die Fackel zündet nichts an, ein Stock gehört nicht hinein
        Assert.True(!BoatEngine.Takes(Steamer, default, ItemIds.Stick) && !BoatEngine.Takes(Electric, default, ItemIds.Coal), "Stöcke und fremde Boote nicht");
        g.Hold(new ItemStack(ItemIds.Coal, 20));
        for (int i = 0; i < 12; i++) g.A.UseEntity(id);
        g.Ticks(6);
        int fits = (int)(BoatEngine.FireboxSeconds / FireRules.FuelSeconds(ItemIds.Coal));
        Assert.Equal(20 - fits, g.A.Inventory[0].Count, $"{fits} Stück Kohle passen hinein");
        Assert.True(g.A.Aboard is null, "wer Kohle in der Hand hat, heizt und steigt nicht ein");
        g.Hold(new ItemStack(ItemIds.Firewood, 5));
        g.A.UseEntity(id);
        g.Until(() => g.A.Inventory[0].Count == 4, "ein Scheit passt noch");
        double full = Engine(g, id).Fuel;
        Assert.True(full <= BoatEngine.FireboxSeconds && full > BoatEngine.FireboxSeconds * 0.9, $"voll ({full:0} s)");
        Assert.True(Engine(g, id) is { Lit: false, Pressure: 0, Power: 0 } && g.A.Boats[id].Power == 0, "aber kalt");

        // anzünden durch Halten: ein kurzer Klick genügt nicht
        g.Hold(new ItemStack(BlockIds.Torch, 1));
        g.A.UseEntity(id);
        g.Ticks(10);
        g.A.UseEntity(id);
        g.Ticks(4);
        Assert.True(!Engine(g, id).Lit, "nach einer halben Sekunde brennt nichts");
        g.Ticks(60);
        g.A.UseEntity(id);
        g.Until(() => (g.A.Boats[id].Flags & BoatFlags.Lit) != 0, "nach drei Sekunden brennt es");
        Assert.True(g.A.Inventory[0] is { Id: BlockIds.Torch, Count: 1 }, "die Fackel bleibt");
        long lit = g.Server.TickForTest;
        g.Ticks(100);
        double expected = (g.Server.TickForTest - lit) * 0.05 / BoatEngine.RaiseSeconds, steam = Engine(g, id).Pressure;
        Assert.True(System.Math.Abs(steam - expected) < 0.03, $"der Druck steigt gleichmäßig ({steam:0.00}, erwartet {expected:0.00})");
        Assert.True(System.Math.Abs(g.A.Boats[id].Power - steam) < 0.06, "und Annas Spiel weiß es");
        Assert.True(full - Engine(g, id).Fuel is > 0.3 and < 2, "im Stand brennt wenig");
    }

    [Test]
    public static void OneStokesWhileTheOtherSteers()
    {
        using var g = new Game(second: true);
        g.Stand();
        g.Stand(1, who: g.B);
        int id = g.Spawn(BoatKind.Steamer);
        var boat = g.Board(id);
        g.B!.UseEntity(id);
        g.Until(() => g.B.Aboard is { Seat: 1 }, "Bernd sitzt vorn");
        g.Server.SetBoatFuelForTest(id, 0.002, steam: 0.9); // zwei Sekunden Fahrt
        g.Server.SetSlotForTest("Bernd", 0, new ItemStack(BlockIds.Log, 3));
        g.Until(() => g.B.Inventory[0].Count == 3, "Bernd hat Holz");
        g.B.SelectSlot(0);
        var from = g.Boat().Position;
        g.WishA = new HelmWish(1, 0);
        g.Until(() => g.A.Boats[id].Fuel == 0, "der Brennstoff ist aus");
        g.Ticks(20);
        double sinking = Engine(g, id).Pressure;
        Assert.True(sinking < 1 && Engine(g, id).Lit, "der Druck fällt, die Glut glimmt noch");
        g.B.BoatAction(BoatAct.Use);
        g.Until(() => g.B.Inventory[0].Count == 2, "Bernd legt einen Stamm nach");
        g.Ticks(30);
        var now = Engine(g, id);
        Assert.True(now is { Lit: true } && now.Pressure > sinking && now.Fuel > 50, "ohne neu anzuzünden steigt der Druck wieder");
        Assert.True((g.Boat().Position - from).Length > 12 && g.Boat().Speed > 5, $"Anna fährt derweil ({(g.Boat().Position - from).Length:0.0} Blöcke)");
        Assert.True((boat.Position - g.Boat().Position).Length < 1.5, "Server und Fahrer sind sich einig");
    }

    [Test]
    public static void EmbersGoOutAndTheDrillDoesNotAlwaysCatch()
    {
        using var g = new Game();
        g.Stand();
        int id = g.Spawn(BoatKind.Steamer);
        g.Server.SetBoatFuelForTest(id, 0, steam: 0.5, embers: 1);
        g.Until(() => (g.A.Boats[id].Flags & BoatFlags.Lit) == 0, "die Glut ist aus");
        double left = Engine(g, id).Pressure;
        g.Ticks(40);
        Assert.True(Engine(g, id).Pressure is var p && System.Math.Abs(left - p - 2 / BoatEngine.SinkSeconds) < 0.02, $"der Druck fällt langsam ({left:0.00}, {p:0.00})");
        g.Hold(new ItemStack(ItemIds.Charcoal, 1));
        g.A.UseEntity(id);
        g.Ticks(20);
        Assert.True(Engine(g, id) is { Lit: false, Fuel: > 30 }, "Kohle allein brennt nicht");
        // der Feuerbohrer nutzt sich ab und schafft es irgendwann
        g.Hold(new ItemStack(ItemIds.FireDrill, 1));
        int tries = 0;
        while (!Engine(g, id).Lit && tries < 3)
        {
            tries++;
            g.A.UseEntity(id);
            g.Ticks(61);
            g.A.UseEntity(id);
            g.Ticks(3);
        }
        Assert.True(Engine(g, id).Lit || g.Heard("Es hat nur geraucht."), "es brennt oder raucht nur");
        Assert.True(g.A.Inventory[0].Data > 0 || g.A.Inventory[0].IsEmpty, "der Bohrer ist abgenutzt");
    }

    // ---------------- Leer ----------------

    [Test]
    public static void WithoutStockYouPoleSlowlyAndNobodyIsBelievedToBeFaster()
    {
        using var g = new Game();
        foreach (var def in new[] { Steamer, Electric, Foil })
        {
            g.Stand();
            int id = g.Spawn(def.Kind, 0, -7);
            g.Server.SetBoatFuelForTest(id, 0);
            g.Until(() => g.A.Boats[id].Power == 0, "leer");
            var boat = g.Board(id);
            var from = g.Boat().Position;
            g.WishA = new HelmWish(1, 0);
            double most = 0;
            g.Ticks(120, () => most = System.Math.Max(most, g.Boat().Speed));
            Assert.True(most is > 1 and < 3.2 && (g.Boat().Position - from).Length > 2.5, $"{def.Name}: langsam, aber es geht ({most:0.0} Blöcke je Sekunde)");
            g.WishA = default;
            // schneller als mit der Stange glaubt der Server nicht
            var at = g.Boat().Position;
            for (int i = 1; i <= 5; i++) g.A.Report(new BoatMoveMsg(id, at + new Vec3d(0, 0, -0.4 * i), 0, 8, 0, 0, 0, 0));
            g.Ticks(4);
            Assert.True((g.Boat().Position - at).Length < 0.6 && g.Boat().Speed < 3.5, $"{def.Name}: ohne Antrieb kein Tempo 8");
            g.Until(() => (boat.Position - g.Boat().Position).Length < 0.1, "das Spiel ist zurückgesetzt");
            g.A.BoatAction(BoatAct.Leave);
            g.Until(() => g.A.Aboard is null, "ausgestiegen");
            g.Server.RemoveBoatForTest(id);
            g.Until(() => g.A.Boats.Count == 0, "weg");
        }
    }

    [Test]
    public static void RunningDryLetsTheBoatCoastWithoutAJerk()
    {
        using var g = new Game();
        g.Stand();
        int id = g.Spawn(BoatKind.Electric, 0, -6);
        var boat = g.Board(id);
        g.WishA = new HelmWish(1, 0);
        g.Ticks(50);
        double fast = g.Boat().Speed;
        Assert.True(fast > 5, $"in Fahrt ({fast:0.0})");
        g.Server.SetBoatFuelForTest(id, 0);
        double before = boat.Speed, drop = 0;
        g.Ticks(40, () => { drop = System.Math.Max(drop, before - boat.Speed); before = boat.Speed; });
        Assert.True(drop < 1.2, $"es rollt aus und wird nicht zurückgerissen (höchstens {drop:0.0} auf einmal)");
        Assert.True(boat.Speed < fast * 0.75, "und wird langsamer");
        Assert.True((boat.Position - g.Boat().Position).Length < 1.5, "Server und Fahrer sind sich einig");
    }

    // ---------------- Akku und Ladesäule ----------------

    /// <summary>Ladesäule am Südufer, daneben zwei Akkus: Sie geben zusammen mehr, als die Säule nimmt.</summary>
    private static (BlockPos Post, BlockPos A, BlockPos B) Harbor(Game g, double share)
    {
        BlockPos post = g.Feet.Offset(2, 0, -2), a = post.Offset(1, 0, 0), b = post.Offset(0, 0, 1);
        g.Server.SetBlocks((post, BlockIds.ShorePost), (a, BlockIds.Battery), (b, BlockIds.Battery));
        g.Until(() => ShorePower.Is(g.A.World.GetBlock(post)) && g.A.World.GetBlock(b) != BlockIds.Air, "die Säule steht");
        g.Server.SetBatteryForTest(a, share);
        g.Server.SetBatteryForTest(b, share);
        return (post, a, b);
    }

    private static ShoreState State(Game g, BlockPos post) => ShorePower.StateOf(g.A.World.GetBlock(post));

    [Test]
    public static void TheShorePostChargesABoatThatLiesStill()
    {
        using var g = new Game();
        g.Stand();
        var (post, a, b) = Harbor(g, 1);
        g.Ticks(20);
        Assert.Equal(ShoreState.Free, State(g, post), "ohne Boot frei");
        int id = g.Spawn(BoatKind.Electric, 0, -6);
        g.Server.SetBoatFuelForTest(id, 0);
        g.Until(() => g.A.Boats[id].Cable == post, "das Kabel hängt am Boot");
        g.Until(() => State(g, post) == ShoreState.Loading, "sie lädt");
        double before = Engine(g, id).Fuel;
        long from = g.Server.TickForTest;
        g.Ticks(60);
        double watts = (Engine(g, id).Fuel - before) / ((g.Server.TickForTest - from) * 0.05);
        Assert.True(watts > ShorePower.Watts * 0.75 && watts < ShorePower.Watts * 1.25, $"rund {ShorePower.Watts} W ({watts:0})");
        Assert.True((g.A.Boats[id].Flags & BoatFlags.Lit) != 0 && g.A.Boats[id].Power == 1, "das Boot hat wieder Strom");
        // der Strom fällt aus: Das Kabel bleibt, geladen wird nichts
        g.Server.SetBatteryForTest(a, 0);
        g.Server.SetBatteryForTest(b, 0);
        g.Until(() => State(g, post) == ShoreState.Dead, "kein Strom");
        double stands = Engine(g, id).Fuel;
        g.Ticks(20);
        Assert.True(System.Math.Abs(Engine(g, id).Fuel - stands) < 1 && Engine(g, id).Cable == post, "die Ladung bleibt, wo sie war");
        // voll
        g.Server.SetBatteryForTest(a, 1);
        g.Server.SetBatteryForTest(b, 1);
        g.Server.SetBoatFuelForTest(id, 0.9995);
        g.Until(() => State(g, post) == ShoreState.Full, "voll");
        // wegfahren löst das Kabel
        g.Board(id);
        g.WishA = new HelmWish(1, 0);
        g.Until(() => g.A.Boats[id].Cable is null, "wer losfährt, zieht den Stecker");
        g.Until(() => State(g, post) == ShoreState.Free, "die Säule ist frei");
        Assert.True(Engine(g, id).Fuel < BoatEngine.Room(Electric), "und Fahren kostet Strom");
    }

    [Test]
    public static void EachPostTakesOneBoatAndLittlePowerChargesSlowly()
    {
        using var g = new Game();
        g.Stand();
        var (post, _, b) = Harbor(g, 1);
        var second = g.Feet.Offset(-2, 0, -2);
        g.Server.SetBlocks((b, BlockIds.Air), (second, BlockIds.ShorePost)); // ein Akku allein gibt 240 W; die zweite Säule hat gar keinen Strom
        int near = g.Spawn(BoatKind.Electric, 1, -5, System.Math.PI / 2), steamer = g.Spawn(BoatKind.Steamer, 0, -20);
        int far = g.Spawn(BoatKind.Foil, 0, -13);
        g.Server.SetBoatFuelForTest(near, 0.2);
        g.Until(() => Engine(g, near).Cable is not null, "das nahe Boot hängt an einer Säule");
        g.Ticks(20);
        Assert.True(Engine(g, far).Cable is null && Engine(g, steamer).Cable is null, "zu weit weg oder ohne Akku: kein Kabel");
        var posts = new[] { post, second };
        Assert.Equal(1, posts.Count(p => State(g, p) != ShoreState.Free), "ein Boot hängt nur an einer Säule");
        if (Engine(g, near).Cable != post) { g.Server.SetBlocks((second, BlockIds.Air)); g.Until(() => Engine(g, near).Cable == post, "die andere übernimmt"); }
        double before = Engine(g, near).Fuel;
        long from = g.Server.TickForTest;
        g.Ticks(60);
        double watts = (Engine(g, near).Fuel - before) / ((g.Server.TickForTest - from) * 0.05);
        Assert.True(watts > 120 && watts < 300, $"mit 240 W lädt es langsamer ({watts:0} W)");
        // Säule abgebaut: Das Kabel ist fort
        g.Server.SetBlocks((post, BlockIds.Air), (second, BlockIds.Air));
        g.Until(() => g.A.Boats[near].Cable is null, "ohne Säule kein Kabel");
    }

    // ---------------- Scheinwerfer und Fische ----------------

    [Test]
    public static void LampsNeedACharge()
    {
        using var g = new Game();
        g.Stand();
        int id = g.Spawn(BoatKind.Electric);
        g.Board(id);
        bool Lamp() => (g.A.Boats[id].Flags & BoatFlags.Lamp) != 0;
        g.A.BoatAction(BoatAct.Lamp);
        g.Until(Lamp, "an");
        g.Server.SetBoatFuelForTest(id, 0);
        g.Until(() => !Lamp(), "leer: aus");
        g.A.BoatAction(BoatAct.Lamp);
        g.Ticks(5);
        Assert.True(!Lamp(), "und nicht wieder an");
        g.A.BoatAction(BoatAct.Leave);
        g.Until(() => g.A.Aboard is null, "ausgestiegen");
        g.Server.RemoveBoatForTest(id);
        id = g.Spawn(BoatKind.Steamer);
        g.Server.SetBoatFuelForTest(id, 0);
        g.Board(id);
        g.A.BoatAction(BoatAct.Lamp);
        g.Until(Lamp, "die Lampe des Dampfboots brennt auch kalt");
        g.A.BoatAction(BoatAct.Lamp);
        g.Until(() => !Lamp(), "und geht wieder aus");
    }

    [Test]
    public static void FishDoNotFleeFromTheElectricBoat()
    {
        using var g = new Game();
        int Scared(BoatKind kind)
        {
            g.Stand();
            g.Server.RemoveFishesForTest();
            int id = g.Spawn(kind, 0, -7);
            g.Board(id);
            for (int i = 0; i < 6; i++) g.Server.SpawnFishForTest(FishKind.Perch, g.On(i % 2 == 0 ? -1.5 : 1.5, -14 - i * 2) with { Y = g.Surface - 2.2 });
            var fled = new HashSet<int>();
            g.WishA = new HelmWish(1, 0);
            g.Ticks(70, () => { foreach (var f in g.Server.FishesForTest()) if (f.Mood == "Flee") fled.Add(f.Id); });
            g.WishA = default;
            g.A.BoatAction(BoatAct.Leave);
            g.Until(() => g.A.Aboard is null, "ausgestiegen");
            g.Server.RemoveBoatForTest(id);
            return fled.Count;
        }
        int steam = Scared(BoatKind.Steamer), quiet = Scared(BoatKind.Electric);
        Assert.True(steam >= 2, $"vor dem Dampfboot fliehen sie ({steam})");
        Assert.Equal(0, quiet, "vor dem Elektroboot nicht");
    }

    // ---------------- Speichern ----------------

    [Test]
    public static void StockAndSteamAreSavedAndOldBoatsAreJustEmpty()
    {
        string dir;
        BlockPos feet;
        using (var g = new Game(keep: true))
        {
            (dir, feet) = (g.Dir, g.Feet);
            g.Stand();
            g.Server.SetBoatFuelForTest(g.Spawn(BoatKind.Steamer, 0, -8), 0.5, steam: 0.6);
            g.Server.SetBoatFuelForTest(g.Spawn(BoatKind.Electric, 0, -20), 0.25);
            g.Server.SetBoatFuelForTest(g.Spawn(BoatKind.Foil, 0, -30), 1);
            g.Ticks(10);
        }
        // ein Tragflügelboot aus der Zeit, als es noch keinen Vorrat gab
        string file = Path.Combine(dir, "animals.json");
        var root = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(file))!;
        var animals = root as System.Text.Json.Nodes.JsonArray ?? root.AsObject().First(p => p.Value is System.Text.Json.Nodes.JsonArray).Value!.AsArray();
        var old = animals.Select(a => a!["Boat"]).Single(b => b is not null && (int)b["Kind"]! == (int)BoatKind.Foil)!.AsObject();
        foreach (string gone in new[] { "Fuel", "Pressure" }) old.Remove(gone);
        old["Flags"] = 0;
        File.WriteAllText(file, root.ToJsonString());
        using (var g = new Game(dir: dir, feet: feet))
        {
            g.Until(() => g.A.Boats.Count == 3, "alle drei sind wieder da");
            int Of(BoatKind kind) => g.Server.BoatsForTest().Single(b => b.Kind == kind).Id;
            var steam = Engine(g, Of(BoatKind.Steamer));
            Assert.True(steam.Lit && steam.Pressure is > 0.55 and < 0.8 && System.Math.Abs(steam.Fuel - 450) < 5, $"der Kessel steht unter Dampf wie vorher ({steam})");
            Assert.True(System.Math.Abs(Engine(g, Of(BoatKind.Electric)).Fuel / BoatEngine.Room(Electric) - 0.25) < 0.01, "die Ladung auch");
            int foil = Of(BoatKind.Foil);
            Assert.True(Engine(g, foil) is { Fuel: 0, Power: 0 }, "das alte Boot ist leer, aber heil");
            g.A.SendMove(g.On(1.6, -30) with { Y = g.Surface - 1 }, 0, 0);
            g.Board(foil);
            var from = g.Server.BoatsForTest().Single(b => b.Id == foil).Position;
            g.WishA = new HelmWish(1, 0);
            g.Ticks(60);
            Assert.True((g.Server.BoatsForTest().Single(b => b.Id == foil).Position - from).Length > 1.5, "und lässt sich staken");
        }
    }
}
