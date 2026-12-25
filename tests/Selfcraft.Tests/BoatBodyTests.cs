using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Wie Boote fahren: schwimmen, Tempo, Ausgleiten, Drehen, Anstoßen.</summary>
public static class BoatBodyTests
{
    private const double Dt = 1 / 60.0, Surface = 10.88;

    /// <summary>Ein See bis y = 10 mit Grund bei y = <paramref name="ground"/>; wo <paramref name="land"/> gilt, steht Stein bis y = 12.</summary>
    private sealed class Lake(int ground = 4, Func<int, int, bool>? land = null) : IBlockAccess
    {
        public ushort GetBlock(int x, int y, int z) =>
            y <= ground ? BlockIds.Stone : land?.Invoke(x, z) == true ? y <= 12 ? BlockIds.Stone : BlockIds.Air : y <= 10 ? BlockIds.Water : BlockIds.Air;

        public bool IsLoaded(int x, int y, int z) => true;
    }

    private static BoatBody Launch(BoatKind kind, double x = 0.5, double z = 0.5, double yaw = 0)
    {
        var def = Boats.Get(kind);
        return new BoatBody(def) { Position = new Vec3d(x, Surface - def.Draft, z), Yaw = yaw };
    }

    private static void Run(BoatBody b, IBlockAccess w, double seconds, BoatInput input)
    {
        for (int i = 0; i < seconds / Dt; i++) b.Step(w, input, Dt);
    }

    [Test]
    public static void BoatsFloatAtTheirDraft()
    {
        var w = new Lake();
        foreach (var def in Boats.All)
        {
            var b = new BoatBody(def) { Position = new Vec3d(0.5, 12.5, 0.5) }; // fällt ins Wasser
            Run(b, w, 6, default);
            Assert.True(b.Afloat, $"{def.Name}: schwimmt");
            Assert.True(System.Math.Abs(b.Position.Y - (Surface - def.Draft)) < 0.03, $"{def.Name}: liegt {Surface - b.Position.Y:0.00} tief statt {def.Draft:0.00}");
        }
    }

    /// <summary>Ein gezacktes Ufer (Kerben von einem Block): Wer schräg dagegen hält, legt sich längs und fährt weiter.</summary>
    [Test]
    public static void RaggedShoresDoNotHoldABoat()
    {
        var w = new Lake(land: (x, z) => x >= 3 + ((z % 6 + 6) % 6 < 3 ? 1 : 0));
        foreach (var kind in new[] { BoatKind.Raft, BoatKind.RowBoat })
        foreach (double degrees in new[] { 15.0, 30, 45, 60 })
        {
            var b = Launch(kind, x: 0, z: 0, yaw: -degrees * System.Math.PI / 180);
            Run(b, w, 6, new BoatInput(1, 0));
            var at = b.Position;
            Run(b, w, 6, new BoatInput(1, 0));
            Assert.True((b.Position - at).Length > b.Def.Speed * 2, $"{b.Def.Name} unter {degrees}°: {(b.Position - at).Length:0.0} Blöcke in sechs Sekunden");
        }
    }

    /// <summary>Der Bug steckt still in einer Ecke: Rückwärts kommt jedes Boot heraus, und mit W auch, wenn man nach einer der beiden Seiten lenkt.</summary>
    [Test]
    public static void EveryBoatGetsOutOfACorner()
    {
        var w = new Lake(land: (x, z) => x >= 6 || z < -6);
        foreach (var def in Boats.All)
        foreach (double degrees in new[] { 20.0, 40, 70 })
        {
            // vom freien Wasser geradeaus vor, bis der Bug anliegt
            double yaw = -degrees * System.Math.PI / 180;
            var b = Launch(def.Kind, x: 6 + 12 * System.Math.Sin(yaw), z: -6 + 12 * System.Math.Cos(yaw), yaw: yaw);
            while (!b.Collides(w, b.Position + b.Forward * 0.05, yaw)) b.Position += b.Forward * 0.05;
            var at = b.Position;
            double Out(double seconds, int forward, int turn)
            {
                var c = new BoatBody(def) { Position = at, Yaw = yaw };
                Run(c, w, seconds, new BoatInput(forward, turn));
                return (c.Position - at).Length;
            }
            double back = Out(6, -1, 0), left = Out(12, 1, -1), right = Out(12, 1, 1);
            Assert.True(back > 1.5, $"{def.Name} unter {degrees}° rückwärts: {back:0.0} Blöcke");
            Assert.True(System.Math.Max(left, right) > 1.5, $"{def.Name} unter {degrees}° mit W und A {left:0.0}, mit W und D {right:0.0} Blöcke");
        }
    }

    [Test]
    public static void TravelSpeedIsAboutWhatTheTableSays()
    {
        var w = new Lake();
        foreach (var def in Boats.All)
        {
            var b = Launch(def.Kind);
            Run(b, w, 25, new BoatInput(1, 0));
            double z = b.Position.Z;
            Run(b, w, 10, new BoatInput(1, 0));
            double speed = (z - b.Position.Z) / 10;
            Assert.True(speed > def.Speed * 0.85 && speed < def.Speed * 1.12, $"{def.Name}: fährt {speed:0.0} statt {def.Speed:0.0}");
            Assert.True(System.Math.Abs(b.Position.X - 0.5) < 0.05, $"{def.Name}: hält die Richtung");
        }
    }

    [Test]
    public static void BoatsGlideOnAndThenStop()
    {
        var w = new Lake();
        foreach (var def in Boats.All)
        {
            var b = Launch(def.Kind);
            Run(b, w, 20, new BoatInput(1, 0));
            double z = b.Position.Z;
            Run(b, w, 0.5, default);
            Assert.True(b.Speed > def.Speed * 0.4, $"{def.Name}: gleitet nach");
            Run(b, w, 40, default);
            Assert.True(b.Speed < 0.1, $"{def.Name}: steht irgendwann");
            Assert.True(z - b.Position.Z > def.Speed * def.Coast * 0.6, $"{def.Name}: gleitet {z - b.Position.Z:0.0} Blöcke aus");
        }
    }

    [Test]
    public static void TurningRightTurnsRight()
    {
        var w = new Lake();
        foreach (var def in Boats.All)
        {
            var b = Launch(def.Kind);
            Run(b, w, 8, new BoatInput(1, 0)); // erst Fahrt, dann eine kurze Kurve (kein ganzer Kreis)
            Run(b, w, 1.5, new BoatInput(1, 1));
            Assert.True(b.Yaw < -0.4 && b.Yaw > -3, $"{def.Name}: dreht nach rechts ({b.Yaw:0.00})");
            Assert.True(b.Position.X > 0.5, $"{def.Name}: fährt dabei nach rechts");
        }
        var raft = Launch(BoatKind.Raft);
        Run(raft, w, 4, new BoatInput(0, 1));
        Assert.True(raft.Yaw < -0.5, "mit dem Paddel dreht man auch auf der Stelle");
        var sail = Launch(BoatKind.SailBoat);
        Run(sail, w, 4, new BoatInput(0, 1));
        Assert.True(sail.Yaw > -0.8, "ein Ruder am Heck braucht Fahrt");
    }

    [Test]
    public static void NoBoatDrivesIntoTheShore()
    {
        foreach (double yaw in (double[])[0, 0.4, 0.785, 1.2])
            foreach (var def in Boats.All)
            {
                var w = new Lake(land: (x, z) => z < -20 || x < -20);
                var b = Launch(def.Kind, yaw: yaw);
                for (int i = 0; i < 30 / Dt; i++)
                {
                    b.Step(w, new BoatInput(1, 0), Dt);
                    if (i % 30 == 0) Assert.True(!b.Collides(w, b.Position, b.Yaw), $"{def.Name}: steckt nach {i * Dt:0.0} s im Ufer");
                }
                Assert.True(b.Position.Z > -20 && b.Position.X > -20, $"{def.Name}: bleibt im Wasser");
                Run(b, w, 6, new BoatInput(-1, 0));
                Assert.True(b.Position.Z > -18 && b.Position.X > -18 || b.Speed < -0.2, $"{def.Name}: kommt rückwärts wieder weg");
            }
    }

    [Test]
    public static void StepSizeHardlyMatters()
    {
        var w = new Lake();
        foreach (var kind in (BoatKind[])[BoatKind.RowBoat, BoatKind.SailBoat])
        {
            BoatBody a = Launch(kind), b = Launch(kind);
            for (int i = 0; i < 1200; i++) a.Step(w, new BoatInput(1, 0.3), 1 / 120.0);
            for (int i = 0; i < 200; i++) b.Step(w, new BoatInput(1, 0.3), 1 / 20.0);
            Assert.True((a.Position - b.Position).Length < 2.5, $"{kind}: bei 20 und 120 Bildern je Sekunde fast gleich ({(a.Position - b.Position).Length:0.0})");
        }
    }

    [Test]
    public static void SeatsAreInsideTheBoat()
    {
        foreach (var def in Boats.All)
        {
            foreach (var s in def.Seats)
                Assert.True(System.Math.Abs(s.X) <= def.HalfWidth && System.Math.Abs(s.Z) <= def.HalfLength, $"{def.Name}: Platz im Boot");
            var at = new Vec3d(3, 5, -7);
            var back = Boats.ToBoat(at, 0.7, Boats.ToWorld(at, 0.7, def.Seats[0]));
            Assert.True((back - def.Seats[0]).Length < 1e-9, $"{def.Name}: hin und zurück");
        }
        var ahead = Boats.ToWorld(default, System.Math.PI / 2, new Vec3d(0, 0, -1));
        Assert.True(System.Math.Abs(ahead.X + 1) < 1e-9, "Blick 90° nach links zeigt nach −X wie beim Spieler");
    }

    [Test]
    public static void WaterDepthAndSurface()
    {
        var w = new Lake();
        Assert.True(System.Math.Abs(Waters.SurfaceAt(w, 0.5, 10.5, 0.5)!.Value - Surface) < 1e-6, "Fläche");
        Assert.True(System.Math.Abs(Waters.DepthAt(w, 0.5, 10.5, 0.5) - (Surface - 5)) < 1e-6, $"Tiefe {Waters.DepthAt(w, 0.5, 10.5, 0.5)}");
        Assert.True(Waters.SurfaceAt(w, 0.5, 20, 0.5) is null, "hoch darüber ist keines");
        Assert.True(Waters.Contains(w, new Vec3d(0.5, 10.5, 0.5)) && !Waters.Contains(w, new Vec3d(0.5, 10.95, 0.5)), "über der Fläche ist Luft");
    }
}
