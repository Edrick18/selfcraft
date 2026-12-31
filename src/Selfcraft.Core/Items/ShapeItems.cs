using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Bauteile: Rezepte (2000–2199, Schornsteine 2900–3027, der zweite Formenbereich 36000–36299) und Kurztexte (<see cref="Shapes"/>). Je Baustoff: drei Blöcke geben vier Treppen, ein
/// Block zwei Halbblöcke, zwei Halbblöcke wieder einen Block; sechs Blöcke in zwei Säulen geben sechs Schornsteinblöcke, einer davon wieder
/// einen Block. Es geht nie etwas verloren. Mengen vorläufig, von Claude.
/// </summary>
public static class ShapeItems
{
    public const int FirstRecipe = 2000, BlocksPerStairs = 3, StairsMade = 4, SlabsPerBlock = 2;

    /// <summary>Rezepte der Baustoffe im zweiten Formenbereich, drei je Stoff.</summary>
    public const int FirstRecipe2 = 36000;

    /// <summary>Ebenso im dritten Formenbereich (Beton und Asphalt, im Bereich des Pakets Garden).</summary>
    public const int FirstRecipe3 = GardenIds.FirstRecipe + 800;

    /// <summary>Je Baustoff zwei Rezepte ab hier, bis <see cref="Shapes.MaterialLimit"/> Baustoffe.</summary>
    public const int FirstChimneyRecipe = 2900, BlocksPerChimneys = 6, ChimneysMade = 6;

    /// <summary>Treppen und Halbblöcke direkt aus Brettern, Steinen oder Ziegeln: Rezeptnummern ab hier (höchstens 40).</summary>
    public const int FirstDirectRecipe = 4120;

    /// <summary>
    /// Womit man den Baustoff teilt: Holz, Trockenmauer und Lehmziegel mit der Hand, gebrannte Ziegel, Schlackenstein und Edelstahl mit dem Hammer, Quader und
    /// polierten Stein mit dem Meißel. Das Werkzeug gibt es jeweils in derselben Epoche wie den Baustoff.
    /// </summary>
    public static ToolKind ToolOf(ushort block) =>
        Shapes.IsGlassMaterial(block) ? ToolKind.Saw
        : block is BlockIds.BrickWall or BlockIds.FireBrickWall or BlockIds.SlagBrick or BlockIds.StainlessWall || OreIds.IsColoredWall(block) || Shingles.Is(block) || MoreTiles.IsBlock(block) || Content.BrickPatterns.Is(block) || BrickCourses.Is(block) || GardenIds.IsConcrete(block) || block == GardenIds.Asphalt ? ToolKind.Hammer
        : Modern.GroupOf(block) is ModernGroup.Masonry or ModernGroup.Rocks || StoneRocks.RockOf(block) is not null || MoreRocks.RockOf(block) is not null ? ToolKind.Chisel : ToolKind.None;

    public static IEnumerable<Recipe> Recipes()
    {
        for (int m = 0; m < Shapes.Materials.Length; m++)
        {
            ushort block = Shapes.Materials[m].Block, slab = Shapes.Slab(m);
            var tool = ToolOf(block);
            int id = m < Shapes.FirstCount ? FirstRecipe + m * 3 : m < Shapes.ThirdFrom ? FirstRecipe2 + (m - Shapes.FirstCount) * 3 : FirstRecipe3 + (m - Shapes.ThirdFrom) * 3;
            // Die Blöcke liegen selbst wie eine Treppe, das Werkzeug in ihrer freien Ecke
            if (Shapes.HasStairs(block)) yield return new(id, new ItemStack(Shapes.Stair(m), StairsMade), [block, block, block], tool) { Shape = tool == ToolKind.None ? "#_/##" : "#T/##", Exact = true };
            yield return new(id + 1, new ItemStack(slab, SlabsPerBlock), [block], tool) { Shape = tool == ToolKind.None ? "#" : "T/#", Exact = true };
            yield return new(id + 2, new ItemStack(block, 1), [slab, slab]) { Shape = "#/#", Exact = true };
        }
        // Wie in Vintage Story auch gleich aus dem Baustoff: Holz aus Brettern (3 je Treppe, 2 je Halbblock), Trockenmauerwerk aus Steinen und Ton,
        // Ziegel aus Ziegeln und Mörtel
        int direct = FirstDirectRecipe;
        for (int m = 0; m < Shapes.Materials.Length; m++)
        {
            ushort block = Shapes.Materials[m].Block, stair = Shapes.Stair(m), slab = Shapes.Slab(m);
            if (Boards.OfPlanks(block) is var board and not 0)
            {
                yield return new(direct++, new ItemStack(stair, 1), [board, board, board]) { Shape = "#_/##", Exact = true };
                yield return new(direct++, new ItemStack(slab, 1), [board, board]) { Shape = "#/#", Exact = true }; // nebeneinander ist das Brotbrett
                continue;
            }
            if (block == BlockIds.DryStoneWall)
            {
                ushort stone = ItemIds.StoneChunk, clay = Items.Recipes.AnyClay;
                yield return new(direct++, new ItemStack(stair, 2), [stone, stone, stone, clay, stone, stone, stone, stone]) { Shape = "_##/###/###" };
                yield return new(direct++, new ItemStack(slab, 2), [clay, stone, stone, stone]) { Shape = "_#_/###" };
                continue;
            }
            if (block is BlockIds.BrickWall or BlockIds.FireBrickWall)
            {
                ushort brick = block == BlockIds.BrickWall ? ItemIds.Brick : ItemIds.FireBrick, mortar = ItemIds.Mortar;
                yield return new(direct++, new ItemStack(stair, 4), [brick, brick, brick, mortar, brick, brick, brick, brick]) { Shape = "##_/###/###" };
                yield return new(direct++, new ItemStack(slab, 4), [brick, mortar, brick, brick, brick, brick]) { Shape = "###/###" };
            }
        }
        foreach (int m in Shapes.ChimneyMaterials)
        {
            ushort block = Shapes.Materials[m].Block, chimney = Shapes.Chimney(m);
            var tool = ToolOf(block);
            int id = FirstChimneyRecipe + m * 2;
            // Zwei Säulen mit dem Zug dazwischen, das Werkzeug liegt darin
            yield return new(id, new ItemStack(chimney, ChimneysMade), [.. Enumerable.Repeat(block, BlocksPerChimneys)], tool) { Shape = tool == ToolKind.None ? "#_#/#_#/#_#" : "#T#/#_#/#_#", Exact = true };
            yield return new(id + 1, new ItemStack(block, 1), [chimney]) { Shape = "#", Exact = true };
        }
    }

    /// <summary>Je Werkzeug ein Baustoff: Diese Rezepte stehen im Lexikon für alle.</summary>
    public static ushort[] Examples(ushort id) => [.. ItemCatalog.Family(id).GroupBy(i => ToolOf(Shapes.MaterialOf(i))).Select(g => g.First())];

    /// <summary>Steht das Rezept auf der Seite seines Werkzeugs? Von Treppen, Halbblöcken und Schornsteinen nur das mit dem ersten Baustoff.</summary>
    public static bool StandsForTool(Recipe r) => !Shapes.Is(r.Output.Id) || Examples(r.Output.Id).Contains(r.Output.Id);

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id)
    {
        if (Shapes.IsChimney(id))
            return $"Außen ein Block, innen ein Zug von unten nach oben. Übereinander gesetzt bis ins Freie zieht der Rauch aus dem Raum darunter ab, die Wärme bleibt. Gibt es aus {Shapes.ChimneyMaterials.Length} Baustoffen: feste Erde, Stampflehm, Trockenmauerwerk, Lehmziegel, Ziegel, Schlackenstein, Quader und polierter Stein. Oben bekommt er von selbst einen Kranz";
        string material = Shapes.Materials.Length + " Baustoffen: Holz, feste Erde, Stampflehm, Trockenmauerwerk, Lehmziegel, Ziegel, Quader, polierter Stein, Edelstahl, Steinweg, Bruchstein, Schindeln, Beton, Asphalt und (nur als Halbblock) Glas";
        return Shapes.IsStair(id)
            ? $"Steigt vom Betrachter weg an, man geht sie hinauf, ohne zu springen. Gibt es aus {material}. Quer daneben gesetzt werden daraus Ecken, an Decke oder oberer Wandhälfte hängt sie kopfüber"
            : $"Halb so hoch wie ein Block, unten, oben oder mit Umschalt aufrecht, an der Wand oder frei. Gibt es aus {material}. Zwei gleiche im selben Block werden wieder der volle Block";
    }
}
