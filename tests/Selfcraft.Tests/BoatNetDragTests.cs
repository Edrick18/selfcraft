using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using static Selfcraft.Tests.BoatNetTests;

namespace Selfcraft.Tests;

/// <summary>Das Schleppnetz bremst, und zwar beim Fahrer genauso wie auf dem Server.</summary>
public static class BoatNetDragTests
{
    [Test]
    public static void DriverAndServerBrakeAlike()
    {
        using var g = new Game();
        // Der See ist leer: Finge das Netz beim Auslaufen noch etwas, bremste es unterwegs immer stärker, und der Vergleich mit einer festen Last ginge fehl
        for (int x = -Wide; x <= Wide; x += Wide / 2)
        for (int z = Far; z <= Near; z += (Near - Far) / 3) g.Server.FishOutForTest(g.On(x, z), 100000);
        Assert.True(g.Server.FishStockForTest(g.On(0, -12).X, g.On(0, -12).Z) < 0.01, "der See ist leer gefischt");
        (double Way, double Pace) Glide(bool net, bool full)
        {
            int id = g.Spawn(0, -13.5); // so weit vom Ufer, dass das Netz nirgends schleift
            var boat = g.Board(id);
            if (net) g.Switch(id);
            if (full) g.Server.FillNetForTest(id, Fish(FishKind.Perch, 60));
            g.Ticks(3);
            Assert.True(boat.Load == (float)g.Server.NetForTest(id).Load && Out(boat.Flags) == net, "das Spiel kennt Netz und Fang");
            // ohne Segel von Hand voran: Auch das bremst der Fahrer in seinem Spiel, und der Server glaubt es ihm
            g.Wish = new HelmWish(1, 0);
            double end = g.Driven + 7;
            g.Until(() => g.Driven >= end, "sieben Sekunden gefahren");
            double pace = boat.Speed;
            Assert.True((g.Server.NetForTest(id).Flags & BoatFlags.NetGround) == 0, "das Netz ist frei vom Grund");
            Assert.True((g.Server.BoatsForTest().Single().Position - boat.Position).Length < 0.5, "Server und Fahrer sind sich einig, wo es ist");
            g.Wish = default;
            // mit vier Blöcken je Sekunde losgelassen und ausgestiegen: Jetzt rechnet der Server weiter
            var from = g.Server.BoatsForTest().Single().Position;
            float load = boat.Load;
            g.A.Report(new BoatMoveMsg(id, from, 0, 4, 0, 0, 0, 0));
            g.A.BoatAction(BoatAct.Leave);
            g.Until(() => g.A.Aboard is null, "ausgestiegen");
            BoatInfo? slow = null;
            g.Until(() => (slow = g.Server.BoatsForTest().Single()).Speed < 1, "fast ausgelaufen");
            double server = (slow!.Position - from).Length;
            Assert.True(boat.Load == load, "unterwegs kam nichts dazu");
            // dasselbe, wie es der Fahrer rechnet, bis es ebenso langsam ist
            var hull = new BoatBody(boat.Def) { Position = from, Speed = 4 };
            var flags = net ? BoatFlags.Net : BoatFlags.None;
            for (int i = 0; i < 60 * 30 && hull.Speed > slow.Speed; i++) hull.Step(g.A.World, BoatHelm.Input(boat.Def, flags, 0, default, default, 1, load), 1 / 60.0);
            double client = (hull.Position - from).Length;
            Assert.True(System.Math.Abs(server - client) < 0.4, $"Server {server:0.0}, Spiel {client:0.0} Blöcke");
            g.Server.RemoveBoatForTest(id);
            g.Until(() => g.A.Boats.Count == 0, "weg");
            return (server, pace);
        }
        var (free, empty, heavy) = (Glide(false, false), Glide(true, false), Glide(true, true));
        Assert.True(empty.Way < free.Way * 0.85 && heavy.Way < empty.Way * 0.8, $"gleitet {free.Way:0.0}, mit leerem Netz {empty.Way:0.0}, mit vollem {heavy.Way:0.0} Blöcke weit");
        Assert.True(empty.Pace < free.Pace * 0.9 && heavy.Pace < empty.Pace * 0.8, $"von Hand {free.Pace:0.00}, mit leerem Netz {empty.Pace:0.00}, mit vollem {heavy.Pace:0.00} Blöcke je Sekunde");
    }
}
