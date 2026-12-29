using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Bauen und Deko, Teil „Glaze“: Fliesen, Quarzglas, Rosen- und Rauchquarz, Rosa und gefärbtes Leder.</summary>
public static class GlazeTests
{
    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    private static ItemStack[] Grid(params ushort[] ids) => [.. ids.Select(id => id == 0 ? ItemStack.Empty : S(id)), .. Enumerable.Repeat(ItemStack.Empty, 9 - ids.Length)];

    private static readonly ushort[] NewItems =
    [
        .. GlazeIds.RawTiles, .. GlazeIds.Tiles, GlazeIds.RoseQuartz, GlazeIds.SmokyQuartz, GlazeIds.Amethyst, GlazeIds.PinkBath, GlazeIds.PinkBucket, GlazeIds.PinkLinen, .. GlazeIds.Leathers,
    ];

    [Test]
    public static void EveryNewThingHasNameFormAndStack()
    {
        foreach (ushort id in NewItems)
        {
            Assert.True(ItemRegistry.Exists(id), $"{id} gibt es");
            Assert.True(Models.ItemForm(id) is { Count: > 0 }, $"{ItemRegistry.Get(id).Name}: ohne Form");
        }
        foreach (ushort id in (ushort[])[.. GlazeIds.TileBlocks, .. GlazeIds.Glasses, .. GlazeIds.Crystals])
        {
            Assert.True(BlockRegistry.Exists(id), $"Block {id} gibt es");
            var mesh = Models.Item(id);
            Assert.True(mesh.VertexCount > 0 || Models.LookOf(id) == ItemLook.Cube, $"{BlockRegistry.Get(id).Name}: ohne Körper");
        }
        Assert.Equal(1, ItemRegistry.MaxStack(GlazeIds.PinkBucket), "Eimer stapeln sich nicht");
        Assert.Equal(32, ItemRegistry.MaxStack(GlazeIds.PinkLinen), "Leinen");
        Assert.Equal(64, ItemRegistry.MaxStack(GlazeIds.TileBlue), "Fliesen");
    }

    [Test]
    public static void TilesAreShapedAndFired()
    {
        foreach (var (kind, raw, fired) in new[]
                 {
                     (WorkKind.Clay, GlazeIds.RawTileBlue, GlazeIds.TileBlue), (WorkKind.FireClay, GlazeIds.RawTileFire, GlazeIds.TileFire),
                 })
        {
            var recipe = Workpieces.All.Single(r => r.Kind == kind && r.Output.Id == raw);
            Assert.Equal(GlazeIds.TilesFormed, recipe.Output.Count, "Stück je Vorlage");
            Assert.Equal(fired, FireRules.Fired(raw), "gebrannt");
        }
        Assert.Equal(GlazeIds.TileOrange, FireRules.Fired(GlazeIds.RawTileRed), "rote rohe Fliese");
        Assert.Equal(GlazeIds.TilesPerPit, FireRules.KilnBatch(GlazeIds.RawTileRed), "Grube");
        var made = Workpieces.All.Single(r => r.Kind == WorkKind.Clay && r.Output.Id == GlazeIds.RawTileBlue).Output;
        Assert.Equal(GlazeIds.RawTileRed, GlazeIds.ByClay(made, WorkKind.RedClay).Id, "aus rotem Ton");
        Assert.Equal(GlazeIds.RawTileBlue, GlazeIds.ByClay(made, WorkKind.Clay).Id, "aus blauem Ton");
    }

    [Test]
    public static void GridGivesTileBlocksGlassAndBooks()
    {
        for (int k = 0; k < GlazeIds.TileKinds; k++)
        {
            ushort t = GlazeIds.Tiles[k];
            var made = Recipes.Match(Grid(t, t, t, t, ItemIds.Mortar, t, t, t, t));
            Assert.True(made is not null && made.Output.Id == GlazeIds.TileBlocks[k] && made.Output.Count == GlazeIds.BlocksPerTiles, $"Fliesenblock {k}");
        }
        var grid = Grid(0, ItemIds.Stick, 0, ItemIds.Stick, ItemIds.Quartz, ItemIds.Stick, 0, ItemIds.Stick);
        grid[4] = S(ItemIds.Quartz, GlazeIds.QuartzPerGlass);
        Assert.Equal(GlazeIds.QuartzGlass, Recipes.Match(grid)!.Output.Id, "Quarzglas");
        grid[4] = S(GlazeIds.RoseQuartz, GlazeIds.QuartzPerGlass);
        Assert.True(Recipes.Match(grid) is null, "Rosenquarzglas kommt nur aus dem Rennofen");
        var book = Grid(GlazeIds.LeatherOf(Dye.Red)!.Value, 0, 0, WritingIds.Parchment, 0, 0, GlazeIds.LeatherOf(Dye.Red)!.Value);
        book[3] = S(WritingIds.Parchment, 8);
        Assert.Equal(WritingIds.BookOf(Dye.Red), Recipes.Match(book)!.Output.Id, "Buch mit rotem Einband");
    }

    [Test]
    public static void TheBloomeryGivesGlassFromQuartzAsInVintageStory()
    {
        foreach (var (quartz, glass, per) in new[]
                 {
                     (ItemIds.Quartz, Glazing.Block, 4), (GlazeIds.RoseQuartz, GlazeIds.RoseGlass, 4), (GlazeIds.SmokyQuartz, GlazeIds.SmokyGlass, 4),
                     (GlazeIds.Amethyst, GlazeIds.VioletGlass, 4), (OreIds.Olivine, GlazeIds.GreenGlass, 8),
                 })
        {
            Assert.True(ContainerRules.Accepts(ContainerKind.Bloomery, ContainerRules.InputSlot, quartz), "der Rennofen nimmt den Quarz");
            Assert.True(!Casting.FitsCrucible(quartz) && !ContainerRules.Accepts(ContainerKind.Forge, Casting.ContentFirst, quartz), "in den Tiegel kommt er nicht");
            Assert.True(ItemCatalog.ProcessesFor(glass).Any(p => p.Station == ContainerKind.Bloomery && p.Input == quartz
                && p.InputCount == per && p.OutputCount == GlazeIds.GlassPerMelt), "steht im Nachschlagewerk");
        }
        // Scheiben aus Quarz auf dem Weg von Vintage Story: Glasblock aus dem Rennofen, mit Blei und Brettern gefasst
        Assert.True(Recipes.All.Any(r => r.Output.Id == Glazing.Pane && r.Inputs.Contains(Glazing.Block) && r.Inputs.Contains(ItemIds.LeadIngot)), "Glasscheiben");
        Assert.True(Recipes.All.All(r => r.Output.Id != ItemIds.GlassBatch || !r.Inputs.Contains(ItemIds.Quartz)), "kein Glasgemenge mehr aus Quarz");
    }

    [Test]
    public static void HandFedQuartzComesOutOfTheBloomeryAsGlass()
    {
        using var rig = new LampTests.Rig();
        var p = rig.At(3, 0, -2);
        rig.Build((p.Offset(0, -1, 0), BlockIds.Stone), (p, BlockIds.Bloomery), (p.Offset(0, 1, 0), BlockIds.BloomeryChimney));
        ItemStack Slot(int i) => rig.Server.ContainerSlotsForTest(p)[i];
        rig.Hold(GlazeIds.RoseQuartz, 9);
        rig.Client.UseBlock(p, many: true);
        Assert.Eventually(() => Slot(ContainerRules.InputSlot).Count == 5, rig.Pump, "fünf Stück von Hand hinein");
        rig.Client.UseBlock(p, many: true);
        Assert.Eventually(() => Slot(ContainerRules.InputSlot).Count == 9, rig.Pump, "und der Rest");
        rig.Server.PutInContainerForTest(p, ContainerRules.FuelSlot, new ItemStack(ItemIds.Charcoal, 6));
        rig.Server.LightForTest(p);
        Assert.Eventually(() => rig.Block(p) == BlockIds.BloomeryLit, rig.Pump, "der Rennofen brennt");
        Assert.True(Slot(ContainerRules.InputSlot).Count == 1 && Slot(ContainerRules.FuelSlot).Count == 4, "acht Quarz und zwei Holzkohle genommen");
        Assert.Eventually(() => HearthView.BloomeryText(rig.Client.Displays.GetValueOrDefault(p)).Contains("4 × Rosenquarzglas"), rig.Pump, "man sieht, was brennt");
        Assert.Eventually(() => Slot(ContainerRules.OutputSlot) is { Count: 4 } done && done.Id == GlazeIds.RoseGlass, rig.Pump, "vier Blöcke", timeoutMs: 60000);
        Assert.Equal(0, Slot(ContainerRules.OutputSlot).Data, "Glas glüht nicht nach");
    }

    [Test]
    public static void TheBarrelMakesPinkAndColouredLeather()
    {
        var barrel = GlazeIds.BarrelRecipes().ToList();
        Assert.True(barrel.All(r => Barrels.All.Contains(r)), "im Fass");
        Assert.True(barrel.Any(r => r.Item == ItemIds.Cranberries && r.OutLiquid == GlazeIds.PinkBath), "rosa Bad");
        Assert.True(barrel.Any(r => r.Liquid == GlazeIds.PinkBath && r.OutItem == GlazeIds.PinkLinen), "rosa Leinen");
        Assert.Equal(GlazeIds.LeatherKinds, barrel.Count(r => r.Item == ItemIds.Leather), "jede Lederfarbe");
        Assert.True(barrel.Where(r => r.Item == ItemIds.Leather).All(r => r.PerLiters == GlazeIds.LitersPerLeather), "Liter je Stück");
        var full = Barrels.Bucket(GlazeIds.PinkBath, 7);
        Assert.True(full.Id == GlazeIds.PinkBucket && Barrels.LiquidIn(GlazeIds.PinkBucket) == GlazeIds.PinkBath && Barrels.LitersIn(full) == 7, "Eimer");
    }

    [Test]
    public static void TintedGlassJoinsItsOwnKindAndShowsThrough()
    {
        foreach (ushort id in GlazeIds.Glasses)
        {
            var def = BlockRegistry.Get(id);
            Assert.True(!BlockRegistry.IsOpaque(id) && Glazing.IsGlazed(id) && Glazing.IsCube(id) && !Glazing.IsThin(id), $"{def.Name}: Glasblock");
            Assert.True(Glazing.IsGlassTile(def.TileTop), $"{def.Name}: durchsichtig gezeichnet");
            int alone = Glazing.Mask(id, (_, _, _) => BlockIds.Air), same = Glazing.Mask(id, (_, _, _) => id), other = Glazing.Mask(id, (_, _, _) => Glazing.Block);
            Assert.True(alone != same && same != other, $"{def.Name}: läuft nur mit seinesgleichen zusammen ({alone}, {same}, {other})");
            Assert.True(Models.Block(id) is { Count: > 0 }, $"{def.Name}: Körper");
        }
    }

    [Test]
    public static void QuartzVugsOnlyFillCaveAir()
    {
        var with = new TerrainGenerator(4711);
        var without = new TerrainGenerator(4711) { QuartzVugs = false };
        int rose = 0, smoky = 0;
        for (int i = 0; i < 1500 && (rose == 0 || smoky == 0); i++)
        {
            int cx = i % 30, cz = i / 30, top = with.SurfaceHeight(cx * 32 + 16, cz * 32 + 16);
            for (int cy = 1; (cy + 1) * 32 < top - TerrainGenerator.CrystalDepth; cy++)
            {
                var a = with.Generate(new ChunkPos(cx, cy, cz));
                var b = without.Generate(new ChunkPos(cx, cy, cz));
                for (int ly = 0; ly < 32; ly++)
                for (int lz = 0; lz < 32; lz++)
                for (int lx = 0; lx < 32; lx++)
                {
                    ushort id = a.Get(lx, ly, lz);
                    if (id == b.Get(lx, ly, lz)) continue;
                    if (!GlazeIds.IsCrystal(id) && !MoreCrystals.Is(id))
                    {
                        // Das Gestein, an dem eine Gruppe sitzt, bleibt wie bei den Quarzkristallen Gestein (dort also kein Erz, Salz oder Gang)
                        bool carries = ly < 31 && BlockIds.IsCrystal(a.Get(lx, ly + 1, lz)) || ly > 0 && BlockIds.IsCrystal(a.Get(lx, ly - 1, lz));
                        Assert.True(carries && BlockRegistry.IsRock(id), $"sonst ändert sich nichts ({BlockRegistry.Get(id).Name} statt {BlockRegistry.Get(b.Get(lx, ly, lz)).Name})");
                        continue;
                    }
                    Assert.True(b.Get(lx, ly, lz) == BlockIds.Air, $"nur Höhlenluft wird Kristall (statt {BlockRegistry.Get(b.Get(lx, ly, lz)).Name})");
                    if (GlazeIds.IsRoseCrystal(id)) rose++;
                    else smoky++;
                }
            }
        }
        Assert.True(rose > 0 && smoky > 0, $"Rosen- und Rauchquarz kommen vor ({rose}, {smoky})");
    }
}
