using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Fabrikbau: Was aus der Schlacke des Hochofens wird, Thomasmehl als Dünger und Schlackenstein als Mauer.</summary>
public static class WorksTests
{
    [Test]
    public static void NumbersStayWhereTheyAre()
    {
        // stehen im Spielstand: nie ändern
        Assert.True(BlockIds.SlagBrick == 5715 && BlockIds.SlagBrickCut == 5716 && ItemIds.ThomasMeal == 2720, $"{BlockIds.SlagBrick}, {BlockIds.SlagBrickCut}, {ItemIds.ThomasMeal}");
        Assert.True(Recipes.All.First(r => r.Output.Id == BlockIds.SlagBrick).Id == 1700, "Rezept 1700");
    }

    /// <summary>Thomasmehl: in der Mühle eins zu eins aus Schlacke, Phosphor zwischen Knochenmehl und Phosphorit, sonst nichts.</summary>
    [Test]
    public static void ThomasMealIsAPhosphorusFertilizer()
    {
        Assert.True(Mechanics.RecipeFor(ContainerKind.Mill, ItemIds.Slag) is { Output: ItemIds.ThomasMeal, InputCount: 1, OutputCount: 1 }, "die Mühle macht aus 1 Schlacke 1 Thomasmehl");
        Assert.True(ItemCatalog.Processes().Any(p => p.Station == ContainerKind.Mill && p.Input == ItemIds.Slag && p.Output == ItemIds.ThomasMeal), "im Nachschlagewerk");
        static double Phosphorus(ushort id) => Nutrients.Effect(id)!.Single(e => e.Nutrient == Nutrient.Phosphorus).Amount;
        Assert.True(Nutrients.Effect(ItemIds.ThomasMeal) is { Length: 1 } && Phosphorus(ItemIds.ThomasMeal) > Phosphorus(ItemIds.BoneMeal)
                    && Phosphorus(ItemIds.ThomasMeal) < Phosphorus(ItemIds.Phosphorite), "nur Phosphor, zwischen Knochenmehl und Phosphorit");
        Assert.Equal(ItemCategory.Farming, ItemCategories.Of(ItemIds.ThomasMeal), "liegt bei Acker und Pflanzen");
        Assert.True(Modern.Help(ItemIds.ThomasMeal).Length > 0 && ItemRegistry.Describe(new ItemStack(ItemIds.ThomasMeal, 1)).Contains("Phosphor +"), "am Gegenstand steht, was es auffüllt");

        // eigener Haufen aus eigenem Mehl, in der Mühle dunkle Schlacke im Auge und dunkle Häufchen
        int meal = Works.TileOf(Works.TileThomasMeal);
        var form = Models.ModernItem(ItemIds.ThomasMeal);
        Assert.True(form.Count > 10 && form.Any(b => b.Tile == meal) && form.Any(b => b.Tile == MaterialFormParts.Tile(MaterialFormParts.Slag)), "ein Haufen Mehl mit Splittern");
        Assert.True(!Models.IsExtruded(ItemIds.ThomasMeal), "kein ausgestanztes Bild");
        Assert.True(Models.QuernMealTile(ItemIds.ThomasMeal) == meal && Models.QuernGrainTile(ItemIds.Slag) == MaterialFormParts.Tile(MaterialFormParts.Slag), "in der Mühle zu sehen");
        var (r, g, b) = TextureAtlas.AverageColor(meal);
        Assert.True(r is > 60 and < 120 && r > g && g > b, $"dunkles Graubraun ({r}, {g}, {b})");
    }

    /// <summary>Schlackenstein: eine Mauer wie Ziegel und Feuerziegel, nur aus viel Schlacke, dazu gemeißelt und als Verkleidung.</summary>
    [Test]
    public static void SlagBrickIsMasonryLikeTheOthers()
    {
        var def = BlockRegistry.Get(BlockIds.SlagBrick);
        foreach (ushort other in new[] { BlockIds.BrickWall, BlockIds.FireBrickWall })
        {
            var wall = BlockRegistry.Get(other);
            Assert.True(def.Render == wall.Render && def.Solid && def.Material == wall.Material && def.MinTier == wall.MinTier && def.Hardness >= wall.Hardness
                        && !def.Interactable && def.Drop == def.Id && BlockRegistry.IsOpaque(def.Id), $"wie {wall.Name}");
            Assert.Equal(ItemCategories.Of(other), ItemCategories.Of(def.Id), $"dieselbe Sorte wie {wall.Name}");
            Assert.Equal(ItemRegistry.MaxStack(other), ItemRegistry.MaxStack(def.Id), $"stapelt wie {wall.Name}");
        }

        var grid = new ItemStack[9];
        foreach (int i in new[] { 1, 3, 5, 7 }) grid[i] = new ItemStack(ItemIds.Slag, 1);
        grid[4] = new ItemStack(ItemIds.Mortar, 1);
        Assert.True(Recipes.Match(grid)?.Output == new ItemStack(BlockIds.SlagBrick, 4), "vier Schlacke im Kreuz um den Mörtel geben vier Steine");
        var recipe = Recipes.All.Single(r => r.Output.Id == BlockIds.SlagBrick && r.Id < 2000); // ab 2000: zwei Halbblöcke geben den Stein zurück
        Assert.Equal(WorksItems.SlagPerCast, recipe.Inputs.Count(i => i == ItemIds.Slag), "so viel Schlacke steht auch im Lexikon");
        // Der Hochofen gibt eine Schlacke je Roheisen: Mehr als eine je Stein machte eine Halle unbezahlbar
        Assert.True(WorksItems.BricksPerCast == recipe.Output.Count && WorksItems.SlagPerCast <= WorksItems.BricksPerCast, "höchstens eine Schlacke je Stein");

        ushort cut = Chiseled.Of(BlockIds.SlagBrick);
        Assert.True(cut == BlockIds.SlagBrickCut && Chiseled.Is(cut) && !Chiseled.Is(BlockIds.SlagBrick) && Chiseled.MaterialOf(cut) == BlockIds.SlagBrick
                    && BlockRegistry.Get(cut).Render == RenderKind.Chiseled, "lässt sich meißeln");
        // jeder Baustein der Gruppe ist ein Paar aus vollem und gemeißeltem Block, die freien Plätze dahinter gehören zu nichts
        var pairs = Works.Kinds.Where(k => k.First < BlockIds.WorksFrom + Works.MasonryIds).Select(k => k.First).ToHashSet();
        for (ushort id = BlockIds.WorksFrom; id < BlockIds.WorksFrom + Works.MasonryIds; id += 2)
            Assert.True(!Chiseled.Is(id) && Chiseled.Is((ushort)(id + 1)) == pairs.Contains(id) && (!pairs.Contains(id) || Chiseled.Of(id) == id + 1), $"Paar ab {id}");
        Assert.True(Constructs.CanCover(BlockIds.SlagBrick) && Constructs.CoverFor(BlockIds.SlagBrick, true) == cut && Rooms.IsWall(BlockIds.SlagBrick), "auch als Verkleidung und für Räume");
        Assert.True(ItemCatalog.Listed.Any(d => d.Id == BlockIds.SlagBrick) && !ItemCatalog.Listed.Any(d => d.Id == cut), "im Nachschlagewerk steht nur der ganze Block");
    }

    /// <summary>Die Kachel ist Mauerwerk: dunkle, kühle Steine mit helleren, erdigen Fugen, keine Farbfläche und kein Rauschen, und sie läuft durch.</summary>
    [Test]
    public static void SlagBrickLooksLikeStone()
    {
        int n = TextureAtlas.TileSize;
        double[,] Light(int tile)
        {
            var d = TextureAtlas.BuildTileRgba(tile);
            var v = new double[n, n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++) v[x, y] = (d[(y * n + x) * 4] + d[(y * n + x) * 4 + 1] + d[(y * n + x) * 4 + 2]) / 3.0;
            return v;
        }
        var slag = Light(BlockRegistry.Get(BlockIds.SlagBrick).TileSide);
        var all = slag.Cast<double>().Order().ToArray();
        double dark = all[all.Length / 4], bright = all[^(all.Length / 20)];
        Assert.True(all.Average() < 95, $"dunkel ({all.Average():0})");
        Assert.True(bright - dark > 22, $"Fugen und Glanz heben sich ab ({dark:0} gegen {bright:0})");
        // drei waagerechte Fugen: erdig warm zwischen kühlen Steinen und heller als die Zeile Stein darüber
        var rgba = TextureAtlas.BuildTileRgba(BlockRegistry.Get(BlockIds.SlagBrick).TileSide);
        var joints = Enumerable.Range(0, n).Where(y => Enumerable.Range(0, n).Average(x => rgba[(y * n + x) * 4] - rgba[(y * n + x) * 4 + 2]) > 10).ToArray();
        Assert.Equal(3, joints.Length, "drei Lagen");
        double Row(int y) => Enumerable.Range(0, n).Average(x => slag[x, y]);
        Assert.True(joints.All(y => Row(y) > Row((y + n - 1) % n) + 15), "Fugen heller als die Steine darüber");
        // kein Rauschen: Nachbarn in einem Stein gleichen sich weit mehr als beliebige Bildpunkte
        double near = 0, far = 0;
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            near += Math.Abs(slag[x, y] - slag[(x + 1) % n, y]);
            far += Math.Abs(slag[x, y] - slag[(x * 7 + 13) % n, (y * 5 + 11) % n]);
        }
        Assert.True(near < far * 0.75, $"zusammenhängende Flächen ({near / n / n:0.0} gegen {far / n / n:0.0})");
        var (r, g, b) = TextureAtlas.AverageColor(BlockRegistry.Get(BlockIds.SlagBrick).TileSide);
        var (fr, _, fb) = TextureAtlas.AverageColor(BlockRegistry.TileOvFire);
        Assert.True(b >= r - 6 && fr - fb > 28, $"kühl neben dem warmen Feuerziegel ({r}, {g}, {b})");
    }

    /// <summary>Das Symbol ist ein Stapel aus drei Quadern: freigestellt, kühl und dunkler als Eisen, oben heller als an der Seite.</summary>
    [Test]
    public static void SlagBrickHasItsOwnIcon()
    {
        int n = TextureAtlas.TileSize, tile = ItemRegistry.Get(BlockIds.SlagBrick).Tile;
        Assert.True(tile != BlockRegistry.Get(BlockIds.SlagBrick).TileSide, "eigene Kachel");
        var d = TextureAtlas.BuildTileRgba(tile);
        double Light(int x, int y) => (d[(y * n + x) * 4] + d[(y * n + x) * 4 + 1] + d[(y * n + x) * 4 + 2]) / 3.0;
        bool Solid(int x, int y) => d[(y * n + x) * 4 + 3] >= 128;
        var seen = (from y in Enumerable.Range(0, n) from x in Enumerable.Range(0, n) where Solid(x, y) select (x, y)).ToList();
        Assert.True(seen.Count > n * n * 0.45 && seen.Count < n * n * 0.75, $"füllt das Fach und lässt den Rand frei ({seen.Count})");
        Assert.True(!Solid(0, 0) && !Solid(n - 1, 0) && !Solid(n - 1, n - 1), "die Ecken sind frei");
        double mean = seen.Average(p => Light(p.x, p.y)), top = Enumerable.Range(14, 8).Average(x => Light(x, 8)), side = Enumerable.Range(20, 7).Average(y => Light(28, y));
        Assert.True(mean is > 60 and < 110, $"dunkel, aber im Fach zu sehen ({mean:0})");
        Assert.True(top > side + 30, $"das Licht kommt von oben ({top:0} gegen {side:0})");
    }

    /// <summary>Im Spiel: setzen, meißeln, abbauen gibt den ganzen Stein zurück; das Mehl kommt aus der Mühle auf den Acker.</summary>
    [Test]
    public static void SlagGoesIntoWallsAndFields()
    {
        using var rig = new Rig();
        var wall = rig.At(2);
        rig.Build((rig.At(2, -1), BlockIds.Stone), (wall, BlockIds.Air));
        rig.Hold(BlockIds.SlagBrick, 1);
        rig.Place(wall, 2, BlockIds.SlagBrick, "Schlackenstein gesetzt");

        ushort chisel = Chisels.Of(Metal.Copper), hammer = Metals.Tool(Metal.Copper, MetalTool.Hammer);
        rig.Hold(hammer, 1);
        rig.Client.SwapHands();
        Assert.Eventually(() => rig.Client.OffHand.Id == hammer, rig.Pump, "Hammer in der Nebenhand");
        rig.Server.SetSlotForTest("Anna", 0, new ItemStack(chisel, 1));
        Assert.Eventually(() => rig.Client.Inventory[0].Id == chisel, rig.Pump, "Meißel in der Hand");
        rig.Client.Chisel(wall, 0, 15, 0, 4); // fehlt ein ganzes Achtel, käme eine Treppe zurück (MoreCuts.Left)
        Assert.Eventually(() => rig.Block(wall) == BlockIds.SlagBrickCut && rig.Client.World.ShapeAt(wall) is { } s && Chiseled.Count(s) == Chiseled.Cells - 64, rig.Pump, "eine Ecke ist heraus");

        rig.Hold(Metals.Tool(Metal.Bronze, MetalTool.Pickaxe), 1);
        rig.Client.RequestBreak(wall);
        Assert.Eventually(() => rig.Block(wall) == BlockIds.Air, rig.Pump, "abgebaut");
        Assert.Eventually(() => rig.Total(BlockIds.SlagBrick) == 1, rig.Pump, "ein ganzer Schlackenstein zurück");

        var mill = rig.At(2, 0, 1);
        rig.Build((mill, BlockIds.Millstone));
        rig.Server.PutInContainerForTest(mill, ContainerRules.MachineInSlot, new ItemStack(ItemIds.Slag, 2));
        Assert.Eventually(() => rig.Server.ContainerSlotsForTest(mill)[ContainerRules.MachineOutSlot] is { Id: ItemIds.ThomasMeal },
            () => { rig.Client.Grind(mill); Thread.Sleep(80); rig.Pump(); }, "von Hand gemahlen", 40000);

        var field = rig.At(1, -1, -1);
        rig.Build((field, Soil.Farmland(2)), (field.Offset(0, 1, 0), BlockIds.Air));
        rig.Server.SetSoilNutrients(field, new SoilNutrients(10, 10, 10));
        rig.Hold(ItemIds.ThomasMeal, 1);
        rig.Client.UseBlock(field);
        Assert.Eventually(() => rig.Client.Inventory.CountOf(ItemIds.ThomasMeal) == 0, rig.Pump, "gestreut");
        double amount = Nutrients.Effect(ItemIds.ThomasMeal)![0].Amount;
        Assert.True(rig.Server.SoilDetailsAt(field)!.Value.Pending == new SoilNutrients(0, amount, 0), "nur Phosphor im Vorrat");
    }
}
