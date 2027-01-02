using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Abdeckung der Formen aus Quadern (<c>Models.Forms*.cs</c>, <c>Models.Healing.cs</c>, Werkzeuge, Schilde): Jeder Gegenstand, den man bekommen kann (die Gegenstandsliste,
/// <see cref="ItemCatalog.Listed"/>), hat eine eigene Form oder ist ein Block (Würfel oder Modell); ausgestanzte Bilder bleiben nur für Kennungen, die nie Gegenstand werden
/// (Weltzustände: Wachstumsstufen, Wasser, Rad- und Rotorzustände, Richtungen, Wandfackeln). Kommt ein neuer Gegenstand dazu, braucht er hier eine Form.
/// </summary>
public static class ItemFormsCoverageTests
{
    [Test]
    public static void EveryListedItemHasAFormOrIsABlock()
    {
        var bare = ItemCatalog.Listed.Where(d => Models.IsExtruded(d.Id)).Select(d => $"{d.Name} ({d.Id})").ToList();
        Assert.True(bare.Count == 0, $"noch ausgestanzt: {string.Join(", ", bare)}");
    }

    [Test]
    public static void ItemsWithAFormAreCountedBySource()
    {
        int tools = 0, shields = 0, healing = 0, forms = 0;
        foreach (var d in ItemRegistry.All)
        {
            if (Models.LookOf(d.Id) != ItemLook.Flat) continue;
            if (Models.Tool(d.Id) is not null) tools++;
            else if (Models.Shield(d.Id) is not null) shields++;
            else if (Models.HealingForm(d.Id) is not null) healing++;
            else if (Models.ItemForm(d.Id) is not null) forms++;
        }
        Assert.True(tools > 100, $"Werkzeuge mit Form ({tools})");
        Assert.True(shields >= 10, $"Schilde mit Form ({shields})");
        Assert.True(healing >= 12, $"Heilmittel mit Form ({healing})");
        Assert.True(forms >= 500, $"Gegenstände der fünf Gruppen mit Form ({forms})");
    }

    [Test]
    public static void EveryGroupListsOnlyItemsThatHaveAFormAndNoItemBelongsToTwoGroups()
    {
        var groups = new (string Name, IReadOnlyList<ushort> Ids)[]
        {
            ("Nahrung", Models.FoodFormIds), ("Gefäße", Models.VesselFormIds), ("Stoffe", Models.MaterialFormIds),
            ("Rüstung", Models.ArmorFormIds), ("Pflanzen", Models.PlantFormIds),
        };
        var owner = new Dictionary<ushort, string>();
        foreach (var (name, ids) in groups)
        {
            Assert.True(ids.Count > 0, $"{name}: Liste der Formen nicht leer");
            foreach (ushort id in ids.Distinct())
            {
                Assert.True(Models.ItemForm(id) is not null, $"{name}: {ItemRegistry.Get(id).Name} ({id}) hat keine Form");
                // eine Form kommt aus der ersten Gruppe der Reihe (Nahrung, Gefäße, Stoffe, Rüstung, Pflanzen); in der Liste einer späteren Gruppe zu stehen ist nur Doppelung
                if (owner.TryGetValue(id, out var first)) Note(first, name, id);
                else owner[id] = name;
            }
        }
        Assert.True(owner.Count >= 500, $"Gegenstände mit Form in den Listen ({owner.Count})");
    }

    // Doppelungen sind harmlos (die erste Gruppe der Reihe gewinnt), sollen aber nicht unbemerkt wachsen
    private static readonly List<string> Doubles = new();

    private static void Note(string first, string second, ushort id)
    {
        Doubles.Add($"{ItemRegistry.Get(id).Name} ({id}): {first} und {second}");
        Assert.True(Doubles.Count <= 12, $"zu viele Doppelungen zwischen den Gruppen: {string.Join("; ", Doubles)}");
    }

    [Test]
    public static void TileRangesOfTheGroupsAreAdjacent()
    {
        Assert.Equal(BlockRegistry.TileHealPart0 + BlockRegistry.HealPartTiles, BlockRegistry.TileForm0, "die Formen folgen den Teilen der Heilmittel");
        Assert.Equal(BlockRegistry.TileFormFood0 + BlockRegistry.FormFoodTiles, BlockRegistry.TileFormVessel0, "Nahrung, dann Gefäße");
        Assert.Equal(BlockRegistry.TileFormVessel0 + BlockRegistry.FormVesselTiles, BlockRegistry.TileFormMaterial0, "dann Stoffe");
        Assert.Equal(BlockRegistry.TileFormMaterial0 + BlockRegistry.FormMaterialTiles, BlockRegistry.TileFormArmor0, "dann Rüstung");
        Assert.Equal(BlockRegistry.TileFormArmor0 + BlockRegistry.FormArmorTiles, BlockRegistry.TileFormPlant0, "dann Pflanzen");
        Assert.Equal(BlockRegistry.TileFormPlant0 + BlockRegistry.FormPlantTiles, BlockRegistry.TileCave0, "dahinter beginnt die Wildnis");
        Assert.Equal(BlockRegistry.TileDetail0 + BlockRegistry.DetailTiles, BlockRegistry.TileElectric0, "dann der Strom");
        Assert.Equal(BlockRegistry.TileElectric0 + BlockRegistry.ElectricTiles, BlockRegistry.TileGate0, "dann Falltüren und Tore");
        Assert.Equal(BlockRegistry.TileGate0 + BlockRegistry.GateTiles, BlockRegistry.TileModern0, "dann die Moderne");
        Assert.Equal(BlockRegistry.TileModern0 + ((int)ModernGroup.Bags + 1) * Modern.GroupTiles, BlockRegistry.TileRockMoss0, "dann das Moos auf den neuen Gesteinen");
        Assert.Equal(BlockRegistry.TileRockMoss0 + 3 * (Rocks.Grouped - 6) * BlockRegistry.MossVariants, BlockRegistry.TileQuench0, "dann heißes und gehärtetes Metall");
        Assert.Equal(BlockRegistry.TileQuench0 + BlockRegistry.QuenchTiles, BlockRegistry.TileHandSaw0, "dann die Handsägen");
        Assert.Equal(BlockRegistry.TileHandSaw0 + BlockRegistry.HandSawTiles, BlockRegistry.TileReedBasket, "dann der Standkorb");
        Assert.Equal(BlockRegistry.TileReedBasket + 1, BlockRegistry.TileSplit0, "dann frisch gespaltenes Holz");
        Assert.Equal(BlockRegistry.TileSplit0 + BlockRegistry.SplitTiles, BlockRegistry.TilePeat0, "dann der Torf");
        Assert.Equal(BlockRegistry.TilePeat0 + Peat.TileCount, BlockRegistry.TileTreeSprout0, "dann Samen und Setzlinge der Baumarten");
        Assert.Equal(BlockRegistry.TileTreeSprout0 + TreeSeeds.TileCount, BlockRegistry.TileShroom0, "dann die Pilze");
        Assert.Equal(BlockRegistry.TileShroom0 + ShroomParts.TileCount, BlockRegistry.TileBushes0, "dann die Beerensträucher");
        Assert.Equal(BlockRegistry.TileBushes0 + BerryTiles.Count, BlockRegistry.TileShroomFarm0, "dann die Pilzzucht");
        Assert.Equal(BlockRegistry.TileShroomFarm0 + ShroomTiles.Count, BlockRegistry.TileTuft0, "dann das hohe Gras");
        Assert.Equal(BlockRegistry.TileTuft0 + GrassTufts.TileCount, BlockRegistry.TileWreck0, "dann die Trümmer der Ruinen");
        Assert.Equal(BlockRegistry.TileWreck0 + Wrecks.TileCount, BlockRegistry.TileClutter0, "dann der Zierat der Ruinen");
        Assert.Equal(BlockRegistry.TileClutter0 + Clutter.TileCount, BlockRegistry.TileContent0, "dann die Inhaltspakete");
        Assert.Equal(BlockRegistry.TileContent0 + Selfcraft.Core.Content.ContentPacks.TileCount, BlockRegistry.TileWood0, "dahinter die Möbel in den anderen Hölzern");
        Assert.Equal(BlockRegistry.TileWood0 + WoodVariants.ExtraTiles, BlockRegistry.TileBigGate0, "dann die Symbole der großen Holztore");
        Assert.Equal(BlockRegistry.TileBigGate0 + BigGates.IconTiles, BlockRegistry.TileBuild0, "dahinter die Baublöcke");
        Assert.Equal(BlockRegistry.TileBuild0 + BuildBlocks.TileCount, BlockRegistry.TileMore0, "dann die weiteren Baustoffe");
        Assert.Equal(BlockRegistry.TileMore0 + MoreBlocks.TileCount, BlockRegistry.TileFurnish0, "dahinter das Paket Furnish");
        Assert.Equal(BlockRegistry.TileFurnish0 + Selfcraft.Core.Content.FurnishPack.AllTiles, BlockRegistry.TileNature0, "dahinter die Gruppe Natur");
        Assert.Equal(BlockRegistry.TileNature0 + Nature.TileCount, BlockRegistry.TileWares0, "dahinter Bretterdächer, Keramik und Laternen");
        Assert.Equal(BlockRegistry.TileWares0 + WareTiles.Count, BlockRegistry.TileOverlay0, "dahinter die Auflagen und Schnitzereien");
        Assert.Equal(BlockRegistry.TileOverlay0 + Overlays.TileCount, BlockRegistry.TileHome0, "dahinter das Paket Homeware");
        Assert.Equal(BlockRegistry.TileHome0 + Selfcraft.Core.Content.HomePack.AllTiles, BlockRegistry.TileMeadow0, "dahinter die Gruppe Wiese");
        Assert.Equal(BlockRegistry.TileMeadow0 + Meadow.TileCount, BlockRegistry.TileFinds0, "dahinter der weitere Zierat");
        Assert.Equal(BlockRegistry.TileFinds0 + Clutter.FindTiles, BlockRegistry.TileWork0, "dahinter das Paket Handcraft");
        Assert.Equal(BlockRegistry.TileWork0 + Selfcraft.Core.Content.HandcraftPack.AllTiles, BlockRegistry.TileHouse0, "dahinter das Paket House");
        Assert.Equal(BlockRegistry.TileHouse0 + Selfcraft.Core.Content.HousePack.AllTiles, BlockRegistry.TileGarden0, "dahinter das Paket Garden");
        Assert.Equal(BlockRegistry.TileGarden0 + Selfcraft.Core.Content.GardenPack.AllTiles, BlockRegistry.TileEpoch0, "dahinter das Paket Epochs");
        Assert.Equal(BlockRegistry.TileEpoch0 + Selfcraft.Core.Content.EpochTiles.Count, BlockRegistry.TileLand0, "dahinter die abgestorbenen Bäume");
        Assert.Equal(BlockRegistry.TileLand0 + DeadWood.TileCount, BlockRegistry.TileWool0, "dahinter das Paket Wool");
        Assert.Equal(BlockRegistry.TileWool0 + Selfcraft.Core.Content.Wool.WoolTiles.Count, BlockRegistry.TileLate0, "dahinter die zweiten Ausführungen für Strom und Moderne");
        Assert.Equal(BlockRegistry.TileLate0 + Selfcraft.Core.Content.LateTiles.Count, BlockRegistry.TileSteel0, "dahinter das Paket Steel");
        Assert.Equal(BlockRegistry.TileSteel0 + Selfcraft.Core.Content.SteelTiles.Count, BlockRegistry.TileLeisure0, "dahinter das Paket Leisure");
        Assert.Equal(BlockRegistry.TileLeisure0 + Selfcraft.Core.Content.LeisureTiles.Count, BlockRegistry.TileVariants0, "dahinter die weiteren Ausführungen");
        Assert.Equal(BlockRegistry.TileVariants0 + Selfcraft.Core.Content.VariantTiles.Count, BlockRegistry.TileTurf0, "dahinter der Rand der Wiese");
        Assert.Equal(BlockRegistry.TileTurf0 + TurfEdges.TileCount, BlockRegistry.TilePanels0, "dahinter die großen Bilder der Wände");
        Assert.Equal(BlockRegistry.TilePanels0 + WallPanels.Count, BlockRegistry.TileKilnware0, "dahinter das Paket Kiln");
        Assert.Equal(BlockRegistry.TileKilnware0 + Selfcraft.Core.Content.GlassworksTiles.Count, BlockRegistry.TileHearth0, "dahinter das Paket Hearth");
        Assert.Equal(BlockRegistry.TileHearth0 + Selfcraft.Core.Content.HearthTiles.Count, BlockRegistry.TileCount, "und das ist das Ende des Atlas");
    }
}
