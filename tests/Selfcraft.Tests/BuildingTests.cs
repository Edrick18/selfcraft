using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Bauen und Einrichten: was für alle Gruppen gilt (Kennungen, Gegenstände, Körper, Setzpunkt).</summary>
public static class BuildingTests
{
    private static IEnumerable<ushort> Parts => Enumerable.Range(BlockIds.ShapesFrom, BlockIds.BuiltEnd - BlockIds.ShapesFrom)
        .Concat(Enumerable.Range(BlockIds.Shapes2From, BlockIds.Shapes2End - BlockIds.Shapes2From)).Concat(Enumerable.Range(BlockIds.Roofs2From, BlockIds.Roofs2End - BlockIds.Roofs2From))
        .Concat(Enumerable.Range(Selfcraft.Core.Content.GardenIds.ShapesFrom, Selfcraft.Core.Content.GardenIds.ShapesEnd - Selfcraft.Core.Content.GardenIds.ShapesFrom)).Select(i => (ushort)i);

    [Test]
    public static void EveryPartIsABlockAndLeadsToItsItem()
    {
        int stairs = 0, slabs = 0, chimneys = 0, roofs = 0;
        foreach (ushort id in Parts)
        {
            Assert.Equal(Built.Is(id), BlockRegistry.Exists(id), $"Block {id}: belegt genau dann, wenn es das Bauteil gibt");
            if (!Built.Is(id)) continue;
            ushort item = Built.ItemOf(id);
            Assert.Equal(item, BlockRegistry.Get(id).Drop, $"{BlockRegistry.Get(id).Key}: gibt seinen Gegenstand");
            Assert.Equal(item, Built.ItemOf(item), $"{BlockRegistry.Get(id).Key}: der Gegenstand ist seine eigene Grundform");
            if (Shapes.IsStair(id)) stairs++;
            else if (Shapes.IsSlab(id)) slabs++;
            else if (Shapes.IsChimney(id)) chimneys++;
            else roofs++;
        }
        Assert.Equal(Shapes.Materials.Count(m => Shapes.HasStairs(m.Block)) * 8, stairs, "Treppen: vier Richtungen, aufrecht und kopfüber; aus Glas keine");
        Assert.Equal(Shapes.Materials.Length * Shapes.SlabStates, slabs, "Halbblöcke: sechs Lagen");
        Assert.Equal(Shapes.ChimneyMaterials.Length, chimneys, "Schornsteine: einer je Stein und Mauerwerk");
        Assert.Equal(Roofs.Kinds.Length * Roofs.States, roofs, "Dächer: vier Schrägen, zwei Firste");
        Assert.True(BlockIds.ModernEnd <= BlockIds.ShapesFrom, "die Gruppen reichen nicht in die Bauteile");
    }

    [Test]
    public static void BuildingStuffCanBeChiseled()
    {
        foreach (ushort block in Masonry.Pairs)
        {
            ushort cut = Chiseled.Of(block);
            Assert.Equal((ushort)(block + 1), cut, $"{BlockRegistry.Get(block).Name}: gemeißelt gleich dahinter");
            Assert.True(Chiseled.Is(cut) && Masonry.IsCut(cut) && !Masonry.IsCut(block), $"{BlockRegistry.Get(block).Name}: nur die zweite Kennung ist gemeißelt");
            Assert.Equal(block, Chiseled.MaterialOf(cut), $"{BlockRegistry.Get(block).Name}: Material");
        }
    }

    [Test]
    public static void ThePlaceSpotSurvivesTheTrip()
    {
        foreach (var spot in new PlaceSpot[] { PlaceSpot.None, new(0, 15, 3), new(15, 0, 15) })
            Assert.Equal(spot, PlaceSpot.Unpack(spot.Pack()), "Setzpunkt gepackt und wieder gelesen");
        Assert.Equal(new PlaceSpot(8, 12, 15), PlaceSpot.Of(new Vec3d(3.5, 7.75, -1.0), new BlockPos(3, 7, -2)), "an der Kante bleibt der Punkt im Block");
    }

    [Test]
    public static void EveryBodyLiesInItsFrame()
    {
        var world = new ChunkMap();
        foreach (var def in BlockRegistry.All.Where(d => Bodies.Is(d.Id)))
        {
            var boxes = Bodies.Boxes(world, new BlockPos(0, 0, 0), def.Id);
            Assert.True(boxes.Count > 0 && boxes.All(b => b.X0 < b.X1 && b.Y0 < b.Y1 && b.Z0 < b.Z1 && b.X1 <= 16 && b.Y1 <= 16 && b.Z1 <= 16), $"{def.Key}: Kästen mit Inhalt, innerhalb des Blocks");
            Assert.True(Models.Item(Built.Is(def.Id) ? Built.ItemOf(def.Id) : Modern.ItemOf(def.Id)).VertexCount > 0, $"{def.Key}: hat eine Form");
        }
    }
}
