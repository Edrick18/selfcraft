using Selfcraft.Core.Content.Trade;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Händler im Baumhaus: wie oft, wo, und dass sein Lager bis über die Krone geschützt ist.</summary>
public static class TreehouseTests
{
    private const int C = WorldConstants.WorldCenter;

    [Test]
    public static void SomeForestTradersLiveInATree()
    {
        int trees = 0, forest = 0, all = 0;
        foreach (long seed in new long[] { 4711, 2025, 42 })
        {
            var climate = new Climate(seed, new Core.Server.WorldSettings(), C);
            var gen = new TerrainGenerator(seed) { MeanTemperature = climate.MeanTemperature };
            var camps = gen.TradeCampsWithin(C, C, 9000).ToList();
            var high = camps.Where(c => c.Type == CampType.Treehouse).ToList();
            all += camps.Count;
            trees += high.Count;
            forest += camps.Count(c => c.Type is CampType.Forest or CampType.Treehouse);
            LandSpeedTests.Say($"Startzahl {seed}: {high.Count} Baumhäuser unter {camps.Count} Lagern im Umkreis von 9000, das nächste {(high.Count == 0 ? 0 : high.Min(c => Math.Sqrt(Math.Pow(c.X - C, 2) + Math.Pow(c.Z - C, 2)))):0} Blöcke von der Weltmitte");
            foreach (var c in high) Assert.True(climate.MeanTemperature(c.X, c.Z) >= -5 && !gen.GroundAt(c.X, c.Z).Flooded, "im Wald, nicht in der Kälte");
        }
        Assert.True(trees >= all / 40 && trees >= 5 && trees < forest * 0.6, $"{trees} Baumhäuser unter {forest} Waldlagern, {all} Lager");
    }

    [Test]
    public static void TheCrownIsSafeAndStaysUp()
    {
        var gen = new TerrainGenerator(77);
        for (int look = 0; look < CampBuilds.Looks; look++)
        {
            var plan = StructurePlan.Create(gen, CampBuilds.Def(CampType.Treehouse, TraderKind.Luxuries, look), C + 3000, C + 3000, 0);
            var camp = new TradeCamp(0, 0, CampType.Treehouse, TraderKind.Luxuries, plan, look);
            var blocks = plan.Build().Blocks;
            var wood = blocks.Where(b => Trees.IsAnyLog(b.Value) || Trees.IsLog(b.Value)).Select(b => b.Key).ToHashSet();
            int leaves = 0, lonely = 0;
            foreach (var (p, id) in blocks)
            {
                if (id == BlockIds.Air) continue;
                Assert.True(p.Y <= camp.GroundY || camp.Contains(p), $"Fassung {look}: {BlockRegistry.Get(id).Name} bei {p.X - camp.X} {p.Y - camp.GroundY} {p.Z - camp.Z} ist nicht geschützt");
                if (!Trees.IsLeaves(id)) continue;
                leaves++;
                if (!wood.Any(w => Math.Abs(w.X - p.X) + Math.Abs(w.Y - p.Y) + Math.Abs(w.Z - p.Z) <= 9)) lonely++;
            }
            Assert.True(leaves > 350, $"Fassung {look}: eine Krone aus {leaves} Laubblöcken");
            Assert.True(lonely == 0, $"Fassung {look}: {lonely} Laubblöcke weit weg von jedem Ast");
        }
    }
}
