using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Kleidung aus Gras, Leinen und Fell: Felder, Rezepte, Symbole, Wärme und der Lexikonartikel.</summary>
public static class ClothingTests
{
    private static readonly ushort[] Grass = [ItemIds.StrawHat, ItemIds.GrassCape, ItemIds.GrassSkirt, ItemIds.GrassSandals];
    private static readonly ushort[] Linen = [ItemIds.LinenHood, ItemIds.LinenShirt, ItemIds.LinenTrousers, ItemIds.LinenShoes];
    private static readonly ushort[] Fur = [ItemIds.FurHat, ItemIds.FurCoat, ItemIds.FurLeggings, ItemIds.FurBoots];

    /// <summary>Alle Teile je Körperstelle, in der Reihenfolge der Kleidungsfelder.</summary>
    private static readonly (ArmorPiece Piece, ushort[] Items)[] Slots =
    [
        (ArmorPiece.Helmet, [ItemIds.StrawHat, ItemIds.LinenHood, ItemIds.FurHat, ItemIds.BeeHat]),
        (ArmorPiece.Chest, [ItemIds.GrassCape, ItemIds.LinenShirt, ItemIds.FurVest, ItemIds.FurCoat, ItemIds.BeeJacket]),
        (ArmorPiece.Legs, [ItemIds.GrassSkirt, ItemIds.LinenTrousers, ItemIds.FurLeggings, ItemIds.BeeTrousers]),
        (ArmorPiece.Boots, [ItemIds.GrassSandals, ItemIds.LinenShoes, ItemIds.FurBoots]),
    ];

    private static string Name(ushort id) => ItemRegistry.Get(id).Name;

    [Test]
    public static void EveryClothingFitsItsSlotHasRecipeIconAndWarmth()
    {
        var all = Slots.SelectMany(s => s.Items).ToArray();
        var known = ItemRegistry.All.Where(d => ArmorRules.SlotOf(d.Id) >= ArmorRules.ClothingFirst && d.Id != ItemIds.Headlamp).Select(d => d.Id).ToHashSet();
        Assert.True(known.SetEquals(all), "genau diese Teile gehören in die Kleidungsfelder");

        var icons = new HashSet<string>();
        foreach (var (piece, items) in Slots)
        foreach (ushort id in items)
        {
            var def = ItemRegistry.Get(id);
            int slot = ArmorRules.ClothingFirst + (int)piece;
            Assert.Equal(slot, ArmorRules.SlotOf(id), $"{def.Name}: Feld");
            for (int other = 0; other < ArmorRules.Slots; other++)
                Assert.Equal(other == slot, ArmorRules.Fits(other, id), $"{def.Name}: passt nur in sein Feld ({other})");
            Assert.True(def.Armor!.Warmth > 0 && def.Armor.Durability > 0, $"{def.Name}: wärmt und hält");
            Assert.True(Recipes.All.Any(r => r.Output.Id == id), $"{def.Name}: Rezept");
            Assert.True(ItemCatalog.Listed.Any(d => d.Id == id), $"{def.Name}: in der Liste");
            if (id >= ItemIds.ModernItemsFrom) continue; // Imkerkleidung zeigt überall ihren Körper, ein gemaltes Bild hat sie nicht (BodyIconTests)

            var icon = TextureAtlas.BuildGridRgba(def.Tile);
            var fine = TextureAtlas.BuildTileRgba(def.Tile);
            Assert.True(Enumerable.Range(0, icon.Length / 4).Count(i => icon[i * 4 + 3] >= 128) >= 40, $"{def.Name}: Bild nicht leer");
            Assert.True(Enumerable.Range(0, fine.Length / 4).Count(i => fine[i * 4 + 3] >= 128) >= 160, $"{def.Name}: feines Bild nicht leer");
            Assert.True(icons.Add(Convert.ToBase64String(icon)), $"{def.Name}: eigenes Bild");
        }
        var painted = all.Where(id => id < ItemIds.ModernItemsFrom).ToArray();
        Assert.Equal(painted.Length, painted.Select(id => ItemRegistry.Get(id).Tile).Distinct().Count(), "jedes gemalte Teil hat eine eigene Kachel");

        // Gras unter Leinen unter Fell, an jeder Körperstelle
        for (int i = 0; i < 4; i++)
        {
            var (g, l, f) = (ItemRegistry.Armor(Grass[i])!, ItemRegistry.Armor(Linen[i])!, ItemRegistry.Armor(Fur[i])!);
            Assert.True(g.Warmth < l.Warmth && l.Warmth < f.Warmth, $"{Name(Grass[i])}: Wärme Gras < Leinen < Fell");
            Assert.True(g.Durability < l.Durability && l.Durability < f.Durability, $"{Name(Grass[i])}: Haltbarkeit Gras < Leinen < Fell");
        }
    }

    /// <summary>Das Rezept so ins Raster gelegt, wie das Lexikon es zeigt.</summary>
    private static ItemStack[] Grid(Recipe r)
    {
        var grid = Enumerable.Repeat(ItemStack.Empty, Recipes.GridSize).ToArray();
        for (int i = 0; i < r.Inputs.Length; i++) grid[r.SlotOf(i)] = new ItemStack(r.Inputs[i], r.Amount(i));
        if (r.Tool != ToolKind.None) grid[r.ToolCell] = new ItemStack(Recipes.ExampleTool(r.Tool), 1);
        return grid;
    }

    /// <summary>Kein Kleidungsrezept verdeckt ein anderes, und keines wird verdeckt.</summary>
    [Test]
    public static void ClothingRecipesCollideWithNothing()
    {
        Recipes.CheckDistinct();
        var clothes = Slots.SelectMany(s => s.Items).ToHashSet();
        foreach (var r in Recipes.All)
        {
            var got = Recipes.Match(Grid(r));
            if (clothes.Contains(r.Output.Id)) Assert.Equal(r.Id, got?.Id ?? -1, $"Raster von {Name(r.Output.Id)}");
            else Assert.True(got is null || !clothes.Contains(got.Output.Id), $"Rezept {r.Id} ergäbe {Name(got?.Output.Id ?? 0)}");
        }
    }

    [Test]
    public static void GrassOutfitFromDryGrassAlone()
    {
        // Trockengras gibt es mit dem ersten Messer, ohne Acker
        var knife = ItemRegistry.Tool(ItemIds.FlintKnife);
        Assert.True(BlockDrops.Roll(BlockIds.TallGrass, knife, new Random(1)).Any(s => s.Id == ItemIds.DryGrass), "Messer schneidet Trockengras");

        var recipes = Grass.Select(id => Recipes.All.Single(r => r.Output.Id == id)).ToArray();
        Assert.True(recipes.All(r => r.Tool == ToolKind.None && r.Inputs.All(i => i == ItemIds.DryGrass)), "nur Trockengras");
        int needed = recipes.Sum(r => Enumerable.Range(0, r.Inputs.Length).Sum(r.Amount));
        Assert.Equal(30, needed, "Trockengras für das ganze Set");

        var inv = new Inventory();
        Assert.Equal(0, inv.Add(ItemIds.DryGrass, needed), "Gras ins Inventar");
        var worn = Enumerable.Repeat(ItemStack.Empty, ArmorRules.Slots).ToArray();
        foreach (var r in recipes)
        {
            Assert.True(Recipes.CanMake(r, inv), $"{Name(r.Output.Id)}: Gras reicht");
            var grid = Enumerable.Repeat(ItemStack.Empty, Recipes.GridSize).ToArray();
            for (int i = 0; i < r.Inputs.Length; i++) grid[r.SlotOf(i)] = Recipes.TakeFor(inv, r.Inputs[i], r.Amount(i));
            var made = Recipes.Match(grid, out _, out var take);
            Assert.True(made?.Output.Id == r.Output.Id, $"{Name(r.Output.Id)}: aus dem Raster");
            Assert.True(Enumerable.Range(0, grid.Length).All(i => take[i] == grid[i].Count), $"{Name(r.Output.Id)}: verbraucht, was drinliegt");
            worn[ArmorRules.SlotOf(r.Output.Id)] = made!.Output;
        }
        Assert.Equal(0, inv.CountOf(ItemIds.DryGrass), "alles verbraucht");
        Assert.True(ArmorRules.Warmth(worn) == 2.5f && ArmorRules.Protection(worn) == 0, "Grasset wärmt um 2,5 °C, schützt nicht");
    }

    [Test]
    public static void LexiconListsAllClothing()
    {
        var page = Lexicon.Find("guide:wetter")!;
        var text = string.Join("\n", page.Parts.SelectMany(p => p.Lines));
        Assert.True(text.Contains("Unterwäsche"), "man beginnt in Unterwäsche");
        foreach (ushort id in Slots.SelectMany(s => s.Items))
        {
            var row = page.Parts.Where(p => p.Kind == PartKind.Table).SelectMany(p => p.Lines).SingleOrDefault(l => l.StartsWith(Name(id) + "|", StringComparison.Ordinal));
            Assert.True(row is not null && row.Split('|').Length == 5, $"{Name(id)}: Zeile in der Tabelle");
            Assert.True(page.About.Contains(id) && page.Parts.Any(p => p.Kind == PartKind.Recipes && p.Ids.Contains(id)), $"{Name(id)}: Rezeptkarte");
        }
    }
}
