using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Baublöcke: Bleiglasfenster und Eckstämme richten sich beim Setzen aus, Glashalbblöcke verhalten sich wie Glas, Rostblöcke liegen in Ruinen.</summary>
public static class BuildBlocksTests
{
    private const int Top = 2;

    private static Rig OnFloor()
    {
        var rig = new Rig();
        rig.Build([.. from x in Enumerable.Range(-1, 9) from z in Enumerable.Range(-2, 6) select (rig.At(x, -1, z), BlockIds.Stone)]);
        return rig;
    }

    [Test]
    public static void LeadedWindowsStandInTheLineOfTheWall()
    {
        using var rig = OnFloor();
        rig.Build((rig.At(1, 0, 2), BlockIds.Stone), (rig.At(3, 0, 2), BlockIds.Stone));
        rig.Hold(LeadedGlass.Block(3), 2);
        rig.Place(rig.At(2), Top, LeadedGlass.Block(3, 1), "frei, mit Blick nach Osten: quer zum Blick, längs Z");
        rig.Place(rig.At(2, 0, 2), Top, LeadedGlass.Block(3, 0), "zwischen zwei Mauern: längs X");
    }

    [Test]
    public static void CornerLogsTurnTheirEndsToTheViewerAndComeBack()
    {
        using var rig = OnFloor();
        ushort item = TimberworkPack.CornerId(0, 0, 0), placed = TimberworkPack.CornerId(0, 0, 1);
        rig.Hold(item, 1);
        rig.Place(rig.At(2), Top, placed, "mit Blick nach Osten");
        ushort axe = Metals.Tool(Metal.Copper, MetalTool.Axe);
        rig.Server.SetSlotForTest("Anna", 0, new ItemStack(axe, 1));
        Assert.Eventually(() => rig.Client.Inventory[0].Id == axe, rig.Pump, "das Beil in der Hand");
        rig.Client.RequestBreak(rig.At(2));
        Assert.Eventually(() => rig.Total(item) == 1, rig.Pump, "abgebaut kommt der Eckstamm in Grundstellung zurück");
    }

    [Test]
    public static void GlassSlabsAreGlassAndHideWhatTouches()
    {
        ushort slab = Shapes.Slab(Array.FindIndex(Shapes.Materials, e => e.Block == Glazing.Block));
        var def = BlockRegistry.Get(slab);
        Assert.True(!def.Opaque && def.LightOpacity == 0 && Glazing.IsGlass(slab), "lässt Licht durch und zählt als Glas");
        // Bits: +X, −X, +Y, −Y, +Z, −Z; die Fläche in der Blockmitte (+Y) bleibt beim unteren Halbblock immer sichtbar
        Assert.Equal(1 + 2 + 16 + 32, Shapes.GlassMask(slab, (_, _, _) => slab), "an gleichen Nachbarn, nicht zum unteren hin");
        Assert.Equal(1 + 2 + 8 + 16 + 32, Shapes.GlassMask(slab, (_, _, _) => BlockIds.Stone), "an vollen Blöcken");
        Assert.Equal(0, Shapes.GlassMask(slab, (_, _, _) => BlockIds.Air), "frei sieht man alles");
    }

    [Test]
    public static void CorrodedMetalSitsInTheWallsOfLaterRuins()
    {
        var found = new HashSet<ushort>();
        foreach (var def in StructureRegistry.All)
        {
            var gen = new TerrainGenerator(1234) { StructureDefs = [def] };
            var metal = StructurePlan.Create(gen, def, WorldConstants.WorldCenter + 900, WorldConstants.WorldCenter - 700).Build().Blocks.Values.Where(Corroded.Is).ToList();
            Assert.True(metal.Count <= (def.Epoch == Epoch.Stone ? 0 : 4), $"{def.Name}: {metal.Count} Metallplatten");
            found.UnionWith(metal);
        }
        Assert.Equal(Corroded.Count, found.Count, "alle drei Sorten kommen in Ruinen vor");
    }
}
