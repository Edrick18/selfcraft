using Selfcraft.Core.Effects;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Die großen Schwärme, die nur das Spiel zeichnet (<see cref="Shoals"/>): Sie erscheinen im offenen Wasser, bleiben darin und weichen aus.</summary>
public static class ShoalTests
{
    private const int Sea = WorldConstants.SeaLevel;

    /// <summary>Ein rundes Gewässer aus dem Nichts: innerhalb von <paramref name="radius"/> Wasser bis <paramref name="top"/>, darunter Sand mit Buckeln.</summary>
    private sealed class Basin(int radius, int depth, int top) : IBlockAccess
    {
        public ushort GetBlock(int x, int y, int z)
        {
            if (y > top) return BlockIds.Air;
            bool inside = x * x + z * z <= radius * radius;
            int floor = top - depth + (((x >> 2) * 7 + (z >> 2) * 13 & 3) == 0 ? 2 : 0);
            return inside && y > floor ? BlockIds.Water : BlockIds.Sand;
        }

        public bool IsLoaded(int x, int y, int z) => true;
    }

    private static Vec3d Middle(Shoal s) => s.Fish.Aggregate(Vec3d.Zero, (sum, f) => sum + f.At) * (1.0 / s.Fish.Length);

    [Test]
    public static void TheyAppearInOpenWaterAndStayInIt()
    {
        foreach (var (name, world, top, mean, kinds) in new (string, Basin, int, double, ShoalKind[])[]
        {
            ("See", new Basin(60, 9, Sea + 20), Sea + 20, 9, [ShoalKind.Bleak]),
            ("kühles Meer", new Basin(80, 14, Sea), Sea, 9, [ShoalKind.Sprat]),
            ("warmes Meer", new Basin(80, 14, Sea), Sea, 25, [ShoalKind.Fusilier, ShoalKind.Silverside]),
        })
        {
            var life = new Shoals(7);
            var eye = new Vec3d(0.5, top - 4, 0.5);
            int most = 0, wet = 0, all = 0;
            double seenAfter = double.MaxValue;
            for (int i = 0; i < 60 * 60; i++)
            {
                life.Step(world, 1 / 60.0, eye, under: true, (_, _) => mean, [new ShoalThreat(eye, 2.6)]);
                most = System.Math.Max(most, life.FishCount);
                if (seenAfter == double.MaxValue && life.All.Any(s => s.Shown > 0.5 && (Middle(s) - eye).Length < 14)) seenAfter = i / 60.0;
                if (i % 30 != 0) continue;
                foreach (var s in life.All)
                {
                    Assert.True(kinds.Contains(s.Kind), $"{name}: {s.Kind}");
                    Assert.True(s.Fish.Length is >= 1 and <= Shoals.Largest, "Größe des Schwarms");
                    foreach (var f in s.Fish)
                    {
                        all++;
                        if (Waters.Contains(world, f.At)) wet++;
                        Assert.True(f.At.Y < s.Top, $"{name}: keiner ragt aus dem Wasser");
                        Assert.True(double.IsFinite(f.At.X + f.At.Y + f.At.Z + f.Yaw + f.Pitch + f.Roll), "Zahlen");
                    }
                }
            }
            Console.WriteLine($"      {name}: {life.All.Count} Schwärme, höchstens {most} Fische, der erste nach {seenAfter:0.0} s in Sicht");
            Assert.True(life.All.Count >= 2 && most is >= 120 and <= Shoals.MostFish, $"{name}: belebt, {life.All.Count} Schwärme, {most} Fische");
            Assert.True(wet > all * 0.995, $"{name}: im Wasser {100.0 * wet / all:0.00} %");
            Assert.True(seenAfter < 15, $"{name}: bald zu sehen, nach {seenAfter:0.0} s");
        }
        // Im Tümpel und auf dem Trockenen gibt es keine
        foreach (var small in new[] { new Basin(8, 9, Sea + 5), new Basin(60, 2, Sea + 5) })
        {
            var life = new Shoals(7);
            for (int i = 0; i < 1200; i++) life.Step(small, 0.05, new Vec3d(0, Sea + 6.6, 0), false, (_, _) => 10, []);
            Assert.Equal(0, life.All.Count, "zu klein oder zu flach");
        }
    }

    [Test]
    public static void TheyPartAroundASwimmerAndCloseAgain()
    {
        var world = new Basin(80, 14, Sea);
        var life = new Shoals(3);
        var s = life.AddForTest(world, ShoalKind.Sprat, new Vec3d(0, Sea - 5, 0), 160)!;
        Assert.True(s is not null, "Schwarm gesetzt");
        void Run(double seconds, params ShoalThreat[] threats)
        {
            for (int i = 0; i < seconds * 60; i++) life.Step(world, 1 / 60.0, new Vec3d(0, Sea - 5, 0), true, (_, _) => 9, threats);
        }
        double Wide() => Middle(s!) is var m ? s!.Fish.Average(f => (f.At - m).Length) : 0;
        Run(8);
        double calm = Wide();
        Assert.True(calm < 4, $"er hält zusammen: {calm:0.0} Blöcke um die Mitte");
        // In einer Wendung schaut der Anfang anders als das Ende, aber Nachbarn halten dieselbe Richtung
        double turned = s!.Fish.Average(f =>
        {
            var next = s.Fish.Where(o => o.Phase != f.Phase).MinBy(o => (o.At - f.At).Length);
            return System.Math.Abs(System.Math.IEEERemainder(next.Yaw - f.Yaw, System.Math.Tau));
        });
        Assert.True(turned < 0.6, $"Nachbarn schwimmen in dieselbe Richtung: {turned:0.00}");

        var diver = Middle(s!);
        Run(1.2, new ShoalThreat(diver, 2.6));
        double nearest = s!.Fish.Min(f => (f.At - diver).Length);
        Assert.True(nearest > 1.7, $"um den Taucher ist eine Lücke: {nearest:0.0}");
        Assert.True(s.Fish.Any(f => f.Flash > 0.5) || s.Fish.Max(f => f.Velocity.Length) > 1.5, "sie erschrecken");
        Run(12);
        Assert.True(Wide() < calm * 1.6 + 0.5, $"danach ist er wieder beisammen: {Wide():0.0}");
    }

    [Test]
    public static void HundredsOfFishCostNextToNothing() => Cost([new(new Vec3d(0, Sea - 5, 0), 2.6), new(new Vec3d(8, Sea - 3, 0), 2), new(new Vec3d(-8, Sea - 3, 5), 2)]);

    /// <summary>Im Meer ziehen Dutzende Räuber umher; die meisten sind weit weg von diesem Schwarm.</summary>
    [Test]
    public static void ManyHuntersFarAwayCostNoMore() => Cost([.. Enumerable.Range(0, 60).Select(i => new ShoalThreat(new Vec3d(25 * System.Math.Cos(i), Sea - 5, 25 * System.Math.Sin(i)), 2))]);

    private static void Cost(ShoalThreat[] threats)
    {
        var world = new Basin(90, 14, Sea);
        var life = new Shoals(5);
        for (int i = 0; i < 4; i++) life.AddForTest(world, ShoalKind.Sprat, new Vec3d(i * 6 - 9, Sea - 5, 4), 150);
        for (int i = 0; i < 300; i++) life.Step(world, 1 / 60.0, new Vec3d(0, Sea - 5, 0), true, (_, _) => 9, threats);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 1200; i++) life.Step(world, 1 / 60.0, new Vec3d(0, Sea - 5, 0), true, (_, _) => 9, threats);
        double cost = clock.Elapsed.TotalMilliseconds / 1200;
        Console.WriteLine($"      {life.FishCount} Schwarmfische: {cost:0.000} ms je Bild");
        Assert.True(life.FishCount == 600 && cost < 1.5, $"{life.FishCount} Schwarmfische kosten {cost:0.000} ms je Bild");
    }
}
