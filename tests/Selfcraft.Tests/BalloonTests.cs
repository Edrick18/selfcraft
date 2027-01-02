using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Heißluftballon: Füllen, Steigen, Sinken, Höhenwind, Anker, Landungen, Aufbau mit mehreren Leuten, Abmelden und Spielstand.</summary>
public static class BalloonTests
{
    private const double Dt = 1.0 / 20;
    private static readonly Wind Still = new(0, 0);

    private static Balloon Ready(Vec3d at, byte cloth = 1) => new(1, at, 0) { Burner = true, Cloth = cloth, Fuel = Balloon.MostFuel, Fill = 1, Heat = 42, Riders = [7, 0, 0, 0] };

    private static void Run(Balloon b, ChunkMap map, double seconds, Wind wind, Action<Balloon>? steer = null)
    {
        for (double t = 0; t < seconds; t += Dt)
        {
            steer?.Invoke(b);
            b.Step(map, wind, Dt);
        }
    }

    private static ChunkMap Plain()
    {
        var map = SpanSite.Empty();
        SpanSite.Fill(map, -60, 20, -60, 60, 20, 60, BlockIds.Stone);
        return map;
    }

    [Test]
    public static void TheEnvelopeFillsThenLiftsAndCoolsDownAgain()
    {
        var map = Plain();
        var b = new Balloon(1, new(0.5, 21, 0.5), 0) { Burner = true, Cloth = 1, Fuel = 100, Riders = [7, 0, 0, 0] };
        Run(b, map, 10, Still, x => x.Burning = true);
        Assert.True(b.Fill is > 0.35 and < 0.5 && b.Grounded && b.Position.Y < 21.01, $"nach zehn Sekunden halb voll und am Boden: {b.Fill:0.00}");
        Run(b, map, 22, Still, x => x.Burning = true);
        Assert.True(b.Fill >= 1 && b.Position.Y > 23, $"voll und abgehoben: {b.Position.Y:0.0}");
        double top = b.Position.Y;
        Run(b, map, 15, Still, x => x.Burning = false);
        Run(b, map, 220, Still);
        Assert.True(b.Grounded && Math.Abs(b.Position.Y - 21) < 0.05, $"ohne Feuer wieder gelandet, zuletzt aus {top:0}: {b.Position.Y:0.0}");
        Run(b, map, 400, Still);
        Assert.Equal(0.0, b.Fill, "kalt fällt die Hülle zusammen");
        Assert.True(b.Velocity == Vec3d.Zero, "und er liegt ganz still");
    }

    /// <summary>Liegt die Hülle an einem Hang oder Stamm auf, rutscht der Ballon davon weg und sinkt weiter: Er bleibt nicht darüber hängen, sonst käme niemand hinaus.</summary>
    [Test]
    public static void TheEnvelopeSlidesOffWhatItTouches()
    {
        foreach (var (x0, x1, top) in new[] { (3, 6, 30), (2, 2, 27), (-6, -3, 24) })
        {
            var map = Plain();
            SpanSite.Fill(map, x0, 21, -1, x1, top, 2, BlockIds.Stone);
            var b = Ready(new(0.5, 36, 0.5));
            Run(b, map, 60, Still, x => x.Vented = true);
            Assert.True(b.Grounded && Math.Abs(b.Position.Y - 21) < 0.1, $"Hindernis von {x0} bis {x1}, {top - 20} hoch: Korb auf {b.Position.Y:0.0}, steht: {b.Grounded}");
            Assert.True(Math.Abs(b.Position.X - 0.5) < 8, $"weggerutscht, nicht weggeflogen: {b.Position.X:0.0}");
        }
    }

    [Test]
    public static void SilkKeepsItsHeatLongerAndTheValveSinksFaster()
    {
        var map = Plain();
        double HeatAfter(byte cloth)
        {
            var b = Ready(new(0.5, 60, 0.5), cloth);
            Run(b, map, 30, Still);
            return b.Heat;
        }
        Assert.True(HeatAfter(2) > HeatAfter(1) + 1, "Seide kühlt langsamer aus");
        Balloon cold = Ready(new(0.5, 70, 0.5)), open = Ready(new(0.5, 70, 0.5));
        Run(cold, map, 8, Still);
        Run(open, map, 8, Still, x => x.Vented = true);
        Assert.True(open.Position.Y < cold.Position.Y - 6, $"mit Ventil {open.Position.Y:0.0}, ohne {cold.Position.Y:0.0}");
        Assert.True(open.Velocity.Y >= -Balloon.MostSink - 0.01, "nie schneller als erlaubt");
        Balloon light = Ready(new(0.5, 50, 0.5)), heavy = Ready(new(0.5, 50, 0.5));
        heavy.Bags = 4;
        Assert.True(heavy.FloatHeat > light.FloatHeat + 10, "Ballast will mehr Wärme");
    }

    [Test]
    public static void TheWindTurnsRightWithHeightAllTheWayRound()
    {
        var ground = new Wind(0.4, 0.5);
        Assert.Equal(ground.Yaw, HighWind.At(ground, WorldConstants.SeaLevel).Yaw, "am Meer weht der Bodenwind");
        double turned = 0, last = HighWind.At(ground, WorldConstants.SeaLevel).Yaw;
        for (double y = WorldConstants.SeaLevel; y < WorldConstants.SeaLevel + HighWind.Circle; y++)
        {
            double next = HighWind.At(ground, y + 1).Yaw, step = Math.IEEERemainder(next - last, 2 * Math.PI);
            Assert.True(step is < 0 and > -0.1, $"stetig nach rechts bei {y}");
            (turned, last) = (turned + step, next);
        }
        Assert.True(Math.Abs(turned + 2 * Math.PI) < 0.01 && WorldConstants.SeaLevel + HighWind.Circle - 10 < Balloon.Ceiling, "einmal herum, fast alles davon erreichbar");
        Assert.True(HighWind.At(ground, 200).Strength > HighWind.At(ground, 120).Strength && HighWind.At(new(0, 0.05), 190).Strength >= 0.5, "oben stärker und nie still");
        var b = Ready(new(0.5, 60, 0.5));
        Run(b, Plain(), 20, new Wind(SpanSite.East, 0.5), x => x.Burning = x.Heat < 42);
        Assert.True(b.Position.X > 25 && Math.Abs(b.Position.Z - 0.5) < 1, $"mit dem Wind nach Osten: {b.Position.X:0}");
    }

    [Test]
    public static void TheAnchorHoldsAgainstTheWind()
    {
        var map = Plain();
        var b = Ready(new(0.5, 25, 0.5));
        b.Anchor = true;
        b.Moored = new Vec3d(0.5, 21, 0.5);
        Run(b, map, 60, new Wind(SpanSite.East, 1.2), x => x.Burning = x.Heat < 60);
        Assert.True((b.Position - b.Moored.Value).Length < Balloon.AnchorRope + 0.6, $"am Seil: {(b.Position - b.Moored.Value).Length:0.0}");
        b.Moored = null;
        Run(b, map, 10, new Wind(SpanSite.East, 1.2), x => x.Burning = x.Heat < 60);
        Assert.True(b.Position.X > 25, "gelöst treibt er davon");
    }

    [Test]
    public static void ItLandsWellOnTreesWaterAndSlopes()
    {
        // eine Krone: Der Korb setzt auf dem Laub auf
        var trees = Plain();
        SpanSite.Fill(trees, -3, 26, -3, 3, 28, 3, BlockIds.Leaves);
        var b = Ready(new(0.5, 40, 0.5));
        Run(b, trees, 60, Still, x => x.Vented = true);
        Assert.True(b.Grounded && Math.Abs(b.Position.Y - 29) < 0.1, $"auf der Krone: {b.Position.Y:0.0}");
        // ein See: Er schwimmt, statt zu versinken
        var lake = Plain();
        SpanSite.Fill(lake, -20, 21, -20, 20, 24, 20, BlockIds.Water);
        b = Ready(new(0.5, 40, 0.5));
        Run(b, lake, 90, new Wind(0, 0.03), x => x.Vented = true);
        Assert.True(b.Afloat && b.Position.Y is > 24 and < 25, $"schwimmt: {b.Position.Y:0.00}");
        // ein Hang aus ganzen Stufen: nie in den Boden hinein
        var hill = Plain();
        for (int x = 8; x < 40; x++) SpanSite.Fill(hill, x, 21, -12, x, Math.Min(21 + (x - 8) / 2, 34), 12, BlockIds.Stone);
        b = Ready(new(0.5, 24, 0.5));
        for (double t = 0; t < 60; t += Dt)
        {
            b.Burning = b.Heat < 40;
            b.Step(hill, new Wind(SpanSite.East, 0.7), Dt);
            Assert.True(!Balloon.Blocked(hill, b.Position), $"der Korb steckt im Hang bei {b.Position.X:0.0}, {b.Position.Y:0.0}");
        }
        Assert.True(b.Position.X > 8, "er ist am Hang angekommen");
    }

    [Test]
    public static void UnloadedLandStopsIt()
    {
        var b = Ready(new(90, 50, 0.5));
        Run(b, SpanSite.Empty(), 60, new Wind(SpanSite.East, 1.5), x => x.Burning = x.Heat < 45);
        Assert.True(b.Position.X is > 88 and < 97, $"bleibt am Rand des Geladenen: {b.Position.X:0}");
    }

    // ---------------- Im Spiel ----------------

    private static Balloon Build(SmokeTests.Rig rig)
    {
        TestSite.Clear(rig.Server, rig.Anna, rig.Feet.Offset(-7, 0, -8), rig.Feet.Offset(13, 24, 10), rig.Pump);
        rig.Clear();
        rig.Until(() => rig.Anna.World.GetBlock(rig.Feet.Offset(3, -1, 0)) == BlockIds.Stone, "Platz");
        var at = new Vec3d(rig.Feet.X + 3, rig.Feet.Y, rig.Feet.Z + 1);
        rig.Hold("Anna", rig.Anna, new ItemStack(TravelIds.Basket, 1));
        rig.Anna.BalloonDo(BalloonAct.Place, at: at);
        rig.Until(() => rig.Anna.Balloons.Count == 1 && rig.Anna.Inventory[0].IsEmpty, "der Korb steht");
        var b = rig.Anna.Balloons.First();
        foreach (ushort part in (ushort[])[TravelIds.Burner, TravelIds.SilkEnvelope, TravelIds.Sandbag, TravelIds.Anchor, ItemIds.Coal, ItemIds.Coal, ItemIds.DyeOf(Dye.Red)])
        {
            rig.Hold("Anna", rig.Anna, new ItemStack(part, 1));
            rig.Anna.BalloonDo(BalloonAct.Fit, b.Id);
            rig.Until(() => rig.Anna.Inventory[0].IsEmpty, ItemRegistry.Get(part).Name);
        }
        rig.Until(() => b is { Burner: true, Cloth: 2, Bags: 1, Anchor: true } && b.Fuel > 30 && b.Base == 1 + (byte)Dye.Red, "alles dran");
        return b;
    }

    [Test]
    public static void TwoBuildBoardFlyAndOneComesBackAfterLeaving() => SmokeTests.In(dir =>
    {
        int id;
        using (var rig = new SmokeTests.Rig(dir, two: true))
        {
            var b = Build(rig);
            id = b.Id;
            var bernd = rig.Bernd!;
            bernd.SendMove(new Vec3d(rig.Feet.X + 2, rig.Feet.Y, rig.Feet.Z + 2.5), 0, 0);
            rig.Until(() => rig.Server.PositionForTest("Bernd") is { } p && Math.Abs(p.Z - rig.Feet.Z - 2.5) < 0.1, "Bernd steht daneben");
            rig.Anna.BalloonDo(BalloonAct.Board, id);
            bernd.BalloonDo(BalloonAct.Board, id);
            rig.Until(() => rig.Anna.BalloonSeatOf(rig.Anna.PlayerId) is not null && rig.Anna.BalloonSeatOf(bernd.PlayerId) is not null && bernd.BalloonSeatOf(rig.Anna.PlayerId) is not null, "beide im Korb");
            rig.Anna.BalloonDo(BalloonAct.Pattern, id);
            rig.Until(() => b.Pattern == EnvelopePattern.Gores, "Muster");
            bernd.BalloonDo(BalloonAct.Pull, id, value: 1); // jeder darf heizen
            rig.Until(() => b.Burning && b.Fill > 0.02, "die Hülle füllt sich");
            rig.Server.BalloonsForTest(all => all[id].Fill = 1);
            rig.Until(() => rig.Server.BalloonsForTest(all => all[id].Position.Y) > rig.Feet.Y + 5, "abgehoben");
            bernd.BalloonDo(BalloonAct.Pull, id, value: 0);
            rig.Anna.BalloonDo(BalloonAct.Leave);
            rig.Until(() => rig.Said.Any(t => t.Contains("Fallschirm")), "in der Luft bleibt man im Korb");
            Assert.True(rig.Anna.BalloonSeatOf(rig.Anna.PlayerId) is not null, "noch darin");
            rig.Anna.BalloonDo(BalloonAct.DropBag, id);
            rig.Until(() => b.Bags == 0, "Ballast ab");
            rig.Until(() => rig.Server.PositionForTest("Anna") is { } p && p.Y > rig.Feet.Y + 2, "sie fährt mit");
        }
        // der Server ging aus, während beide fuhren: Der Ballon ist noch da, und Anna steht wieder im Korb
        using (var rig = new SmokeTests.Rig(dir))
        {
            rig.Until(() => rig.Anna.Balloons.Any(b => b.Id == id && b is { Cloth: 2, Pattern: EnvelopePattern.Gores, Base: 1 + (byte)Dye.Red }), "der Ballon aus dem Spielstand");
            rig.Until(() => rig.Anna.BalloonSeatOf(rig.Anna.PlayerId) is not null, "wieder im Korb");
            rig.Anna.BalloonDo(BalloonAct.Pull, id, value: 2);
            // er steigt erst noch, bis das Ventil ihn abgekühlt hat, und sinkt dann an den Bäumen vorbei: gut zwanzig Sekunden
            Assert.Eventually(() => rig.Server.BalloonsForTest(all => all[id].Grounded), rig.Pump, "mit dem Ventil gelandet", 60000);
            rig.Anna.BalloonDo(BalloonAct.Leave);
            rig.Until(() => rig.Anna.BalloonSeatOf(rig.Anna.PlayerId) is null, "ausgestiegen");
        }
    });

    [Test]
    public static void PartsComeOffInOrderAndTheEnvelopeKeepsItsColours() => SmokeTests.In(dir =>
    {
        using var rig = new SmokeTests.Rig(dir);
        var b = Build(rig);
        rig.Server.BalloonsForTest(all => all[b.Id].Fill = 0.5);
        rig.Hold("Anna", rig.Anna, ItemStack.Empty);
        foreach (ushort part in (ushort[])[TravelIds.Sandbag, TravelIds.Anchor])
        {
            rig.Anna.BalloonDo(BalloonAct.Take, b.Id);
            rig.Until(() => rig.Anna.Count(part) == 1, ItemRegistry.Get(part).Name);
            rig.Server.SetSlotForTest("Anna", 0, ItemStack.Empty);
            rig.Until(() => rig.Anna.Inventory[0].IsEmpty, "leere Hand");
        }
        rig.Anna.BalloonDo(BalloonAct.Take, b.Id);
        rig.Until(() => rig.Said.Any(t => t.Contains("schlaff")), "die volle Hülle bleibt dran");
        rig.Server.BalloonsForTest(all => all[b.Id].Fill = 0);
        rig.Anna.BalloonDo(BalloonAct.Take, b.Id);
        rig.Until(() => rig.Anna.Inventory[0] is { Id: TravelIds.SilkEnvelope, Hue: 1 + (byte)Dye.Red }, "die Hülle mit ihrer Farbe");
        rig.Anna.BalloonDo(BalloonAct.Fit, b.Id);
        rig.Until(() => b.Cloth == 2 && b.Base == 1 + (byte)Dye.Red, "und wieder dran");
    });

    [Test]
    public static void MessagesSurviveTheWire()
    {
        var b = Ready(new(12.5, 130, -4.25), 2);
        (b.Anchor, b.Bags, b.Base, b.Trim, b.Pattern, b.Moored, b.Burning, b.Velocity) = (true, 5, 3, 9, EnvelopePattern.Spiral, new Vec3d(10, 118, -4), true, new(1, 2, -3));
        var back = SpanSite.Sent(BalloonMsg.Of(b));
        var copy = new Balloon(1, back.At, 0);
        back.Into(copy);
        Assert.True(copy is { Burner: true, Anchor: true, Cloth: 2, Bags: 5, Base: 3, Trim: 9, Pattern: EnvelopePattern.Spiral, Burning: true, Vented: false } && copy.Moored == b.Moored && copy.Velocity == b.Velocity && copy.Riders[0] == 7, "alles kommt an");
        Assert.Equal(new BalloonActMsg(BalloonAct.Fit, 4, new(1, 2, 3), 1), SpanSite.Sent(new BalloonActMsg(BalloonAct.Fit, 4, new(1, 2, 3), 1)), "Handgriff");
        Assert.Equal(new SpillMsg(3, 12.5f), SpanSite.Sent(new SpillMsg(3, 12.5f)), "Sturz");
        Assert.Equal(new SkinsMsg(), SpanSite.Sent(new SkinsMsg()), "Felle");
        Assert.Equal(new BalloonGoneMsg(8), SpanSite.Sent(new BalloonGoneMsg(8)), "weg");
    }
}
