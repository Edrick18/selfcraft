using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Vintage-Treue 7, Teil 2: Erzgüten wie in Vintage Story.</summary>
public static class OreTests
{
    [Test]
    public static void OreGradesGiveFixedNuggets()
    {
        // Jede Güte hat ihren Block; der Name zeigt sie
        for (int k = 0; k < Ores.Kinds; k++)
            foreach (OreGrade g in Enum.GetValues<OreGrade>())
            {
                ushort id = Ores.Block(k, g);
                Assert.True(Ores.Of(id) == (k, g), $"Erz {k} {g} hin und zurück");
                Assert.True(BlockRegistry.Get(id).Id == id, $"Block für Erz {k} {g} steht an seiner Stelle");
            }
        Assert.Equal("Armer Kupferkies", BlockRegistry.Get(BlockIds.PoorCopperOre).Name, "Name zeigt die Güte");
        Assert.Equal("Ergiebiger Hämatit", BlockRegistry.Get(BlockIds.BountifulIronOre).Name, "Name zeigt die Güte");
        Assert.True(Ores.Of(BlockIds.Stone) is null && Ores.Of(BlockIds.CoalOre) is null, "Stein und Kohle haben keine Güte");

        // Vintage Story: Kupfer 3/4/5/7 Brocken, Eisen (Hämatit) 4/5/6/8 (20/25/30/40 Einheiten), fest; Zinn (vorläufig) 1/2/3/4
        var rng = new Random(3);
        var bronze = ItemRegistry.Get(Metals.Tool(Metal.Bronze, MetalTool.Pickaxe)).Tool;
        var copper = ItemRegistry.Get(Metals.Tool(Metal.Copper, MetalTool.Pickaxe)).Tool;
        // Der Block gibt sie als Klumpen (im Mittel 1,25), der Hammer macht Brocken daraus: gezählt wird ein Klumpen
        int Count(ushort block, ushort item, ToolInfo? tool) =>
            BlockDrops.Roll(block, tool, rng).Where(s => OreLumps.Is(s.Id) && OreLumps.Chunks(s.Id).Id == item).Sum(s => OreLumps.Chunks(s.Id).Count);
        int[] want = [3, 4, 5, 7], iron = [4, 5, 6, 8];
        foreach (OreGrade g in Enum.GetValues<OreGrade>())
        {
            Assert.Equal(want[(int)g], Count(Ores.Block(0, g), ItemIds.CopperNugget, copper), $"Kupfer {g}");
            Assert.Equal(iron[(int)g], Count(Ores.Block(2, g), ItemIds.IronOreChunk, bronze), $"Eisen {g}");
            Assert.Equal((int)g + 1, Count(Ores.Block(1, g), ItemIds.Cassiterite, copper), $"Zinn {g}");
            Assert.Equal(0, Count(Ores.Block(2, g), ItemIds.IronOreChunk, copper), $"Eisen {g} nicht mit Kupfer");
        }
    }

    [Test]
    public static void DepositsHaveGradesAndIronGetsBetterDeep()
    {
        // Eisen in der Tiefe: auf Meereshöhe nie besser, auf Höhe 0 immer, dazwischen nach Tiefe
        int sea = WorldConstants.SeaLevel;
        Assert.Equal(OreGrade.Medium, Ores.DeepIron(OreGrade.Medium, sea, sea, 0.0), "auf Meereshöhe keine Verbesserung");
        Assert.Equal(OreGrade.Rich, Ores.DeepIron(OreGrade.Medium, 0, sea, 0.999), "ganz unten immer eine Güte besser");
        Assert.Equal(OreGrade.Bountiful, Ores.DeepIron(OreGrade.Bountiful, 0, sea, 0.0), "ergiebig bleibt ergiebig");
        var rng = new Random(9);
        double half = Enumerable.Range(0, 4000).Count(_ => Ores.DeepIron(OreGrade.Poor, sea / 2, sea, rng.NextDouble()) == OreGrade.Medium) / 4000.0;
        Assert.True(half is > 0.45 and < 0.55, $"auf halber Tiefe etwa jedes zweite Erz besser ({half:P0})");

        // Lagerstätten haben alle vier Güten; die kleinen Nester unter dem Gras sind arm oder mittel
        var gen = new TerrainGenerator(4711);
        int c = WorldConstants.WorldCenter;
        var deposits = gen.DepositsNear(c, c, 3000).Where(d => d.Kind is DepositKind.Copper or DepositKind.Tin or DepositKind.Iron && !d.Nest).ToList();
        var byGrade = deposits.GroupBy(d => d.Grade).ToDictionary(g => g.Key, g => g.Count());
        Console.WriteLine($"    {deposits.Count} Lagerstätten: " + string.Join(", ", byGrade.OrderBy(p => p.Key).Select(p => $"{Ores.GradeName(p.Key)} {p.Value}")));
        Assert.True(Enum.GetValues<OreGrade>().All(g => byGrade.GetValueOrDefault(g) > deposits.Count / 10), "alle vier Güten kommen vor");

        // Im Gestein liegt das Erz in der Güte seiner Lagerstätte, tief unten manches eine besser (auch Kupfer und Zinn)
        foreach (var d in deposits.Where(d => d.Kind == DepositKind.Copper).Take(6))
        {
            int surface = gen.SurfaceHeight(d.X, d.Z), found = 0;
            for (int dy = -d.RadiusV; dy <= d.RadiusV; dy++)
            for (int dx = -3; dx <= 3; dx++)
            {
                int x = d.X + dx, y = d.Y + dy;
                if (y >= surface - 4 || !gen.InDeposit(d, x, y, d.Z)) continue;
                ushort id = gen.RockAt(x, y, d.Z, surface);
                if (Ores.Of(id) is { Kind: 0 } ore)
                {
                    Assert.True(ore.Grade == d.Grade || y < sea && ore.Grade == (OreGrade)System.Math.Min((int)OreGrade.Bountiful, (int)d.Grade + 1), $"Kupfer bei {x},{y},{d.Z} in der Güte der Lagerstätte");
                    found++;
                }
            }
            Assert.True(found > 0, $"Kupferlagerstätte bei {d.X},{d.Y},{d.Z} hat Erz");
        }
    }
}
