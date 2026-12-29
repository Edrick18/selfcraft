using System.Collections.Generic;
using System.Linq;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

// Farbiger Lehmputz als Blöcke (Vintage Story: daub-raw.json und daub-dyed.json). Statt Gesteinssand, den es hier nicht gibt, nimmt man einen ganzen
// Gesteinsblock; Schiefer steht für Schiefer und Tonschiefer zugleich.
public sealed partial class DecoPack
{
    private const int DaubTileCount = DecoDaubIds.Colors;

    private const int DaubRecipe = 66;

    /// <summary>So viele Blöcke gibt eine Mischung: ein Rezept braucht zwei Blöcke (Erde, Gestein), dazu Gras und Ton.</summary>
    private const int DaubPerBatch = 4;

    internal static int DaubTile(int k) => BlockRegistry.TileContent0 + ContentPacks.TileOffset(ContentId.Deco)
        + StoneTileCount + GlazeTileCount + TrophyTileCount + ShelfTileCount + RoofTileCount + k;

    private static readonly string[] DaubKeys =
        ["ash", "blue", "brown", "brown_golden", "brown_light", "brown_weathered", "green", "orange", "pink", "tan", "yellow"];

    private static readonly string[] DaubNames =
    [
        "Aschgrauer Lehmputzblock", "Blauer Lehmputzblock", "Brauner Lehmputzblock", "Goldbrauner Lehmputzblock", "Hellbrauner Lehmputzblock",
        "Verwitterter Lehmputzblock", "Grüner Lehmputzblock", "Orangefarbener Lehmputzblock", "Rosa Lehmputzblock", "Sandfarbener Lehmputzblock",
        "Gelber Lehmputzblock",
    ];

    private IEnumerable<BlockDef> DaubBlocks()
    {
        for (int k = 0; k < DecoDaubIds.Colors; k++)
        {
            ushort id = DecoDaubIds.All[k];
            int tile = DaubTile(k);
            yield return new BlockDef(id, "daub_block_" + DaubKeys[k], DaubNames[k], RenderKind.Opaque, true, 1.2f, id, tile, tile, tile)
                { Material = BlockMaterial.Stone };
        }
    }

    /// <summary>Welches Gestein mit welchem Ton welche Farbe gibt (Vintage Story).</summary>
    private static (DaubColor Color, ushort Rock, ushort Clay)[] DaubMixes()
    {
        const ushort blue = ItemIds.ClayBall, red = ItemIds.RedClayBall, fire = ItemIds.FireClay;
        return
        [
            (DaubColor.Ash, Rocks.Andesite, blue), (DaubColor.Ash, Rocks.Andesite, fire),
            (DaubColor.BrownGolden, Rocks.Andesite, red), (DaubColor.BrownGolden, Rocks.Claystone, blue), (DaubColor.BrownGolden, Rocks.Conglomerate, blue),
            (DaubColor.BrownGolden, Rocks.Chalk, red), (DaubColor.BrownGolden, BlockIds.Limestone, red), (DaubColor.BrownGolden, BlockIds.Granite, red),
            (DaubColor.Brown, BlockIds.Basalt, blue), (DaubColor.Brown, BlockIds.Slate, blue),
            (DaubColor.BrownLight, Rocks.Chalk, blue), (DaubColor.BrownLight, Rocks.Chalk, fire),
            (DaubColor.BrownLight, BlockIds.Limestone, blue), (DaubColor.BrownLight, BlockIds.Limestone, fire),
            (DaubColor.BrownWeathered, OreIds.Phyllite, blue), (DaubColor.BrownWeathered, OreIds.Chert, blue),
            (DaubColor.Green, OreIds.Peridotite, blue),
            (DaubColor.Orange, OreIds.Bauxite, blue), // Bauxit zerfällt beim Abbauen in Brocken, ganze Blöcke gibt es davon nicht
            (DaubColor.Tan, BlockIds.Granite, blue), (DaubColor.Tan, BlockIds.Granite, fire),
            (DaubColor.Yellow, BlockIds.Sandstone, blue),
        ];
    }

    private IEnumerable<Recipe> DaubRecipes()
    {
        int r = FirstRecipe + DaubRecipe;
        const ushort grass = ItemIds.DryGrass;
        foreach (var (color, rock, clay) in DaubMixes())
            yield return new Recipe(r++, new ItemStack(DecoDaubIds.Of(color), DaubPerBatch), [Selfcraft.Core.Items.Recipes.AnySoil, grass, rock, clay])
            {
                Shape = "##/##", Amounts = [1, 2, 1, 1],
                BlueClayOnly = color is DaubColor.Ash or DaubColor.BrownLight or DaubColor.Tan, // roter Ton gäbe Goldbraun
            };
    }

    private string? DaubSource(ushort id) => id == DecoDaubIds.Of(DaubColor.Blue) || id == DecoDaubIds.Of(DaubColor.Pink)
        ? $"Im Fass gefärbt: {DecoDaubIds.PerLiter} helle Lehmputzblöcke und 1 l Färbebad, {DecoDaubIds.DyeHours} Spielstunden"
        : null;

    private IEnumerable<LexiconPage> DaubPages()
    {
        yield return new LexiconPage("guide:farbiger_lehm", Lexicon.Craft, "Farbiger Lehmputz",
        [
            LexiconPart.Text("Lehmputz gibt es auch als ganze Blöcke in elf Farben: für bunte Häuser, Wände und Böden."),
            LexiconPart.List(
                $"Im Herstellraster: Erde, 2 Trockengras, ein Gesteinsblock und ein Tonklumpen geben {DaubPerBatch} Blöcke. Welche Farbe daraus wird, bestimmen Gestein und Ton.",
                "Einen ganzen Gesteinsblock bekommst du, wenn du beim Abbauen schleichst.",
                "Blauer Ton und Feuerton geben oft dieselbe Farbe. Roter Ton mit Andesit, Kreide, Kalkstein oder Granit gibt Goldbraun.",
                $"Im Fass färben: {DecoDaubIds.PerLiter} Blöcke und 1 l Färbebad, {DecoDaubIds.DyeHours} Spielstunden. Blau, Grün, Orange, Rosa und Gelb entstehen so aus Aschgrau, "
                + "Goldbraun, Hellbraun oder Sandfarben, Blau auch aus Verwittert."),
            LexiconPart.Table("Farbe|Gestein und Ton",
                "Aschgrau|Andesit mit blauem Ton oder Feuerton",
                "Goldbraun|Tonstein oder Konglomerat mit Ton; Andesit, Kreide, Kalkstein oder Granit mit rotem Ton",
                "Braun|Basalt oder Schiefer mit Ton",
                "Hellbraun|Kreide oder Kalkstein mit blauem Ton oder Feuerton",
                "Verwittert|Phyllit oder Hornstein mit Ton",
                "Grün|Peridotit mit Ton",
                "Orange|Bauxit mit Ton",
                "Sandfarben|Granit mit blauem Ton oder Feuerton",
                "Gelb|Sandstein mit Ton",
                "Blau, Rosa|nur aus dem Fass"),
            LexiconPart.Show(DecoDaubIds.All),
            LexiconPart.Recipes(DecoDaubIds.All),
            LexiconPart.See("guide:farben", "guide:fliesen"),
        ],
        [.. DecoDaubIds.All]);
    }
}
