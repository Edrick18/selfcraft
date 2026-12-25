using Selfcraft.Core.Effects;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Kleine Schwärme in Teich und Bach (<see cref="Minnows"/>): Sie bleiben im Wasser, stieben vor einem Schwimmer davon und kommen zu einem, der stillhält.</summary>
public static class MinnowTests
{
    private const int Top = WorldConstants.SeaLevel + 12;

    /// <summary>
    /// Ein Teich (rund, <paramref name="wide"/> Blöcke um die Mitte) oder ein Bach dieser Breite längs X, der alle <paramref name="step"/> Blöcke um einen
    /// fällt. Ein Drittel des Teichs ist bewachsen.
    /// </summary>
    private sealed class Water(int wide, int depth, bool brook = false, int top = Top, int step = 0) : IBlockAccess
    {
        public ushort GetBlock(int x, int y, int z)
        {
            int top = LevelAt(x);
            if (y > top) return BlockIds.Air;
            bool inside = brook ? z >= 0 && z < wide : x * x + z * z <= wide * wide;
            if (!inside || y <= top - depth) return BlockIds.Dirt;
            if (brook) return BlockIds.RiverWater;
            return ((x * 7 + z * 13) % 3 + 3) % 3 == 0 ? BlockIds.Waterweed : BlockIds.Water;
        }

        public int LevelAt(int x) => step == 0 ? top : top - (int)System.Math.Floor(x / (double)step);

        public bool IsLoaded(int x, int y, int z) => true;
    }

    private static readonly Vec3d North = new(0, 0, -1);

    private static void Run(Minnows life, IBlockAccess world, double seconds, Vec3d eye, bool swims, Vec3d? look = null, Action? each = null)
    {
        for (int i = 0; i < seconds * 60; i++)
        {
            life.Step(world, 1 / 60.0, eye, look ?? North, swims, []);
            each?.Invoke();
        }
    }

    [Test]
    public static void PondAndBrookAreAliveAndEveryFishStaysInTheWater()
    {
        foreach (var (name, world, kind) in new[] { ("Teich", new Water(4, 2), ShoalKind.Fry), ("Bach, ein Block tief", new Water(3, 1, true), ShoalKind.Minnow), ("Bach", new Water(5, 3, true), ShoalKind.Minnow), ("Bach in Stufen", new Water(4, 2, true, step: 5), ShoalKind.Minnow) })
        {
            var life = new Minnows(5);
            int all = 0, dry = 0, high = 0;
            // vom Ufer aus, dann hinein und dort still
            foreach (bool swims in (bool[])[false, true])
                Run(life, world, 40, swims ? new Vec3d(0.5, Top - 0.2, 1.5) : new Vec3d(0.5, Top + 2.6, -6), swims, null, () =>
                {
                    foreach (var f in life.All.Where(s => s.Shown > 0).SelectMany(s => s.Fish))
                    {
                        all++;
                        if (!BlockRegistry.IsLiquid(world.GetBlock((int)System.Math.Floor(f.At.X), (int)System.Math.Floor(f.At.Y), (int)System.Math.Floor(f.At.Z)))) dry++;
                        if (f.At.Y > world.LevelAt((int)System.Math.Floor(f.At.X)) + 0.85) high++;
                    }
                });
            Assert.True(life.All.All(s => s.Kind == kind), $"{name}: die richtige Art");
            Assert.True(life.FishCount >= Minnows.Fewest && life.FishCount <= Minnows.MostFish && life.All.Any(s => s.Shown >= 1), $"{name}: {life.FishCount} Fische");
            if (kind == ShoalKind.Fry) Assert.True(life.FishCount <= Minnows.Largest, $"{name}: höchstens {Minnows.Largest} in einem Teich, es sind {life.FishCount}");
            Assert.True(all > 10000 && dry == 0 && high == 0, $"{name}: von {all} waren {dry} nicht im Wasser und {high} über der Fläche");
        }
    }

    [Test]
    public static void PuddlesSeaAndDeepWaterStayWithout()
    {
        foreach (var (name, world, y) in new[] { ("Pfütze", new Water(2, 2), Top), ("Meer", new Water(12, 3, top: WorldConstants.SeaLevel), WorldConstants.SeaLevel), ("tiefer See", new Water(40, 9), Top) })
        {
            var life = new Minnows(5);
            Run(life, world, 20, new Vec3d(0.5, y + 2.6, 0.5), false);
            Assert.Equal(0, life.FishCount, name);
        }
    }

    /// <summary>Wer hineinsteigt, verjagt sie; wer dann stillhält, hat sie bald ringsum nahe bei sich.</summary>
    [Test]
    public static void TheyScatterFromWhoStepsInAndReturnToWhoKeepsStill()
    {
        var world = new Water(5, 2);
        for (int seed = 1; seed <= 6; seed++)
        {
            var life = new Minnows(seed);
            var eye = new Vec3d(0.5, Top - 0.1, 0.5);
            Run(life, world, 15, new Vec3d(0.5, Top + 2.6, -9), false);
            Assert.True(life.FishCount > 0 && life.All.All(s => s.Shown >= 1), "sie sind schon da, bevor jemand hineinsteigt");
            double Close() => life.All.SelectMany(s => s.Fish).Count(f => (f.At with { Y = 0 } - eye with { Y = 0 }).Length < 1) / (double)life.FishCount;
            double fastest = 0;
            Run(life, world, 1.5, eye, true, null, () => fastest = System.Math.Max(fastest, life.All.SelectMany(s => s.Fish).Max(f => f.Velocity.Length)));
            Assert.True(fastest > 2, $"sie stieben davon: {fastest:0.0} Blöcke je Sekunde");
            Assert.True(Close() <= 0.1, $"um ihn ist Platz: {Close():P0} der Fische sind näher als ein Block");
            Run(life, world, 14, eye, true);
            var around = life.All.Where(s => (s.Head - eye).Length < 4.5).Select(s => (int)System.Math.Floor((System.Math.Atan2(s.Head.Z - eye.Z, s.Head.X - eye.X) + System.Math.PI) / (System.Math.PI / 2)) % 4).Distinct().Count();
            Assert.True(around >= 3, $"danach sind sie wieder ringsum: {around} von 4 Seiten");
        }
    }

    /// <summary>Keiner taucht dort auf, wohin der Betrachter gerade blickt.</summary>
    [Test]
    public static void NobodySeesThemAppear()
    {
        var world = new Water(5, 2);
        for (int seed = 1; seed <= 8; seed++)
        {
            var life = new Minnows(seed);
            var eye = new Vec3d(0.5, Top - 0.1, 0.5);
            var seen = new HashSet<Shoal>();
            Run(life, world, 6, eye, true, North, () =>
            {
                foreach (var s in life.All.Where(s => s.Shown > 0 && seen.Add(s)))
                {
                    var off = s.Head - eye;
                    Assert.True(off.Z > -0.25 * off.Length, $"Trupp erscheint vor den Augen: {off}");
                }
            });
            Assert.True(seen.Count >= 3, $"{seen.Count} Trupps");
        }
    }

    [Test]
    public static void TheyCostNextToNothing()
    {
        var world = new Water(5, 3, true);
        var life = new Minnows(5);
        var eye = new Vec3d(0.5, Top - 0.2, 2.5);
        Run(life, world, 20, eye, true);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Run(life, world, 20, eye, true);
        double cost = clock.Elapsed.TotalMilliseconds / 1200;
        Console.WriteLine($"      {life.FishCount} kleine Fische: {cost:0.000} ms je Bild");
        Assert.True(life.FishCount >= Minnows.Largest && cost < 0.3, $"{life.FishCount} kleine Fische kosten {cost:0.000} ms je Bild");
    }
}
