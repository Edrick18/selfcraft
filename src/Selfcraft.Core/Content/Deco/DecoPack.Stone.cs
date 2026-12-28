using System.Collections.Generic;
using System.Linq;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Bauen und Deko, Teil Stein: Travertin und Tuff (<see cref="StoneRocks"/>) und die Metallblöcke (<see cref="StoneMetals"/>).</summary>
public sealed partial class DecoPack
{
    private const int StoneTileCount = StoneMetals.TileEnd;

    /// <summary>Rezeptnummern dieses Teils ab <see cref="ContentPack.FirstRecipe"/>: 0–3 Stein, 10–26 genietet, 30–38 glatt.</summary>
    private const int StoneRivetedRecipe = 10, StonePlainRecipe = 30;

    private (byte R, byte G, byte B, byte A) StoneTexel(int index, int x, int y) => TextureAtlas.StoneTexel(index, x, y);

    private IEnumerable<ItemDef> StoneItems() => [];

    private IEnumerable<BlockDef> StoneBlocks()
    {
        for (int i = 0; i < StoneRocks.Count; i++)
        {
            string key = StoneRocks.Keys[i], name = StoneRocks.Names[i];
            float hardness = i == 0 ? 1.8f : 1.6f;
            BlockDef Full(ushort id, string k, string n, float hard, int tile) => new(id, k, n, RenderKind.Opaque, true, hard, id, tile, tile, tile)
                { Material = BlockMaterial.Stone };
            BlockDef Cut(BlockDef of) => of with
            {
                Id = (ushort)(of.Id + 1), Key = "chiseled_" + of.Key, Name = of.Name + " (gemeißelt)", Render = RenderKind.Chiseled,
            };

            var rock = Full(StoneRocks.Rock(i), key, name, hardness, StoneRocks.RawTile(i)) with { NeedsTool = true, MinTier = BlockRegistry.RockTier };
            var ashlar = Full(StoneRocks.Ashlar(i), "ashlar_" + key, "Quadermauer aus " + name, 2.6f, StoneRocks.AshlarTile(i));
            var polished = Full(StoneRocks.Polished(i), "polished_" + key, "Polierter " + name, 2.6f, StoneRocks.PolishedTile(i));
            foreach (var full in (BlockDef[])[rock, ashlar, polished])
            {
                yield return full;
                yield return Cut(full);
            }
            foreach (bool mossy in (bool[])[false, true])
                yield return Full(StoneRocks.Erratic(i, mossy), $"erratic_{key}{(mossy ? "_mossy" : "")}", $"{(mossy ? "Bemooster Findling" : "Findling")} aus {name}",
                    hardness, StoneRocks.RawTile(i)) with { Drop = StoneRocks.Rock(i), NeedsTool = true, MinTier = BlockRegistry.RockTier };
            int raw = StoneRocks.RawTile(i);
            yield return new BlockDef(StoneRocks.Rubble(i), "rubble_" + key, name + "geröll", RenderKind.Model, false, 0.3f, ItemIds.StoneChunk, raw, raw, raw)
                { Material = BlockMaterial.Stone, NeedsSupport = true, Box = (1, 0, 1, 15, 5, 15) };
            yield return new BlockDef(StoneRocks.Loose(i), "loose_stones_" + key, "Lose Steine aus " + name, RenderKind.Pebble, false, 0.05f, ItemIds.StoneChunk, raw, raw, raw)
                { NeedsSupport = true };
        }
        foreach (var (metal, name) in StoneMetals.Riveted)
            yield return StoneMetalBlock(StoneMetals.RivetedOf(metal), "metalblock_riveted_" + Metals.Key(metal), name);
        foreach (var (metal, name) in StoneMetals.Plain)
            yield return StoneMetalBlock(StoneMetals.PlainOf(metal), "metalblock_" + Metals.Key(metal), name);
    }

    /// <summary>Widerstand wie in der Vorlage (2); von Hand abzubauen wie die Geräte aus Metall.</summary>
    private static BlockDef StoneMetalBlock(ushort id, string key, string name)
    {
        int tile = StoneMetals.TileOf(id);
        return new BlockDef(id, key, name, RenderKind.Opaque, true, 2f, id, tile, tile, tile) { Material = BlockMaterial.Stone };
    }

    private IEnumerable<Recipe> StoneRecipes()
    {
        for (int i = 0; i < StoneRocks.Count; i++)
        {
            yield return MasonryItems.Polish(FirstRecipe + i, Rocks.Grouped + i);
            yield return MasonryItems.Cut(FirstRecipe + StoneRocks.Count + i, Rocks.Grouped + i);
        }
        for (int i = 0; i < StoneMetals.Riveted.Length; i++)
        {
            var metal = StoneMetals.Riveted[i].Metal;
            yield return StoneMetalRecipe(FirstRecipe + StoneRivetedRecipe + i, StoneMetals.RivetedOf(metal), metal);
        }
        for (int i = 0; i < StoneMetals.Plain.Length; i++) // in der Vorlage ohne Rezept: aus dem genieteten, mit dem Hammer
        {
            var metal = StoneMetals.Plain[i].Metal;
            yield return new Recipe(FirstRecipe + StonePlainRecipe + i, new ItemStack(StoneMetals.PlainOf(metal), 1), [StoneMetals.RivetedOf(metal)], ToolKind.Hammer) { Shape = "T/#" };
        }
    }

    private static Recipe StoneMetalRecipe(int id, ushort output, Metal metal)
    {
        ushort? plate = StoneMetals.PlateOf(metal);
        ushort part = plate ?? Metals.Ingot(metal);
        var recipe = new Recipe(id, new ItemStack(output, 1), [part, part, part, part, part, part]) { Shape = "###/###" };
        return plate is null ? recipe with { Amounts = [2, 2, 2, 2, 2, 2] } : recipe;
    }

    private IEnumerable<(int Size, ushort[] Items)> StoneStackRows() => [];

    private IEnumerable<LexiconPage> StonePages()
    {
        ushort[] rocks = [StoneRocks.Travertine, StoneRocks.Tuff];
        ushort[] worked = [StoneRocks.Ashlar(0), StoneRocks.Ashlar(1), StoneRocks.Polished(0), StoneRocks.Polished(1)];
        yield return new LexiconPage("guide:travertin", Lexicon.World, "Travertin und Tuff",
        [
            LexiconPart.Text("Zwei Gesteine, die nur in Linsen vorkommen, mitten in anderem Fels und oft gleich unter der Erde. Lose Steine und Findlinge darüber verraten sie."),
            LexiconPart.Table(
                "Gestein|Wo|Wie es aussieht",
                "Travertin|im Kalkstein, kleinere Lagen auch im Schiefer|cremefarben, liegende Bänder mit Poren",
                "Tuff|im Basalt und Andesit der Vulkanländer|graugrün, voller eckiger Brocken"),
            LexiconPart.Show(rocks),
            LexiconPart.List(
                "Beide brauchen eine Spitzhacke ab Kupfer und zerfallen zu 2 bis 3 Steinbrocken. Wer schleicht, bricht den Block ganz heraus.",
                "Wie aus jedem Gestein: polierte Blöcke, Quadermauern, Treppen, Halbblöcke, Schornsteine, gemeißelte Formen und Trockenmauern.",
                "Travertin brennt man nicht zu Kalk."),
            LexiconPart.Show(worked),
            LexiconPart.Recipes(worked[2], worked[0]),
            LexiconPart.See("guide:gestein", "guide:quader", "guide:meisseln"),
        ], [.. rocks, .. worked]);

        ushort[] riveted = [.. StoneMetals.Riveted.Select(r => StoneMetals.RivetedOf(r.Metal))];
        ushort[] plain = [.. StoneMetals.Plain.Select(p => StoneMetals.PlainOf(p.Metal))];
        yield return new LexiconPage("guide:metallbloecke", Lexicon.Craft, "Metallblöcke",
        [
            LexiconPart.Text("Volle Blöcke aus Metall für Wände, Böden und Schmuck. Barrenstapel am Boden bleiben, was sie sind."),
            LexiconPart.Heading("Genietet"),
            LexiconPart.List(
                "Sechs Bleche, drei breit und zwei hoch.",
                "Von Zinn, Blei, Zink, Wismut, Nickel, Elektrum, Kupfernickel und Molybdochalkos gibt es kein Blech: dafür je Platz zwei Barren."),
            LexiconPart.Show(riveted),
            LexiconPart.Heading("Glatt"),
            LexiconPart.Text("Ein genieteter Block und darüber ein Hammer geben den glatten Block desselben Metalls. Glatt gibt es nicht jedes."),
            LexiconPart.Show(plain),
            LexiconPart.Recipes(riveted[0], plain[0]),
            LexiconPart.See("guide:bauen"),
        ], [.. riveted, .. plain]);
    }

    private string? StoneSource(ushort id)
    {
        if (id == StoneRocks.Travertine)
            return "Travertin abbauen: cremefarben mit Bändern und Poren, in Linsen im Kalkstein, kleinere auch im Schiefer, meist nahe der Oberfläche. Braucht eine Kupferspitzhacke";
        if (id == StoneRocks.Tuff)
            return "Tuff abbauen: graugrüne Asche mit eckigen Brocken, in Linsen im Basalt und Andesit der Vulkanländer. Braucht eine Kupferspitzhacke";
        if (StoneRocks.RockOf(id) is not null && !StoneRocks.IsCut(id)) return MasonryItems.Help(id);
        if (!StoneMetals.Is(id)) return null;
        if (!StoneMetals.IsRiveted(id)) return "Ein genieteter Block desselben Metalls, mit dem Hammer glatt geschlagen";
        var metal = StoneMetals.MetalOf(id);
        string stuff = StoneMetals.PlateOf(metal) is { } plate ? "Sechs " + ItemRegistry.Get(plate).Name : "Zwölf " + ItemRegistry.Get(Metals.Ingot(metal)).Name + " (je Platz zwei)";
        return stuff + ", drei breit und zwei hoch gelegt";
    }

    private string? StoneUses(ushort id) => null;

    private IReadOnlyList<ModelBox>? StoneItemForm(ushort id) => null;

    /// <summary>Nur für Symbol und Hand, darum verkleinert; in der Welt legt der Flächenbau das Geröll selbst, je Stelle anders.</summary>
    private IReadOnlyList<ModelBox>? StoneBlockModel(ushort id) => StoneRocks.IsRubble(id) ? Models.Shrunk(Models.Rubble(id, 0)) : null;

    private bool StoneUseBlock(GameServer server, int player, BlockPos pos, ushort block, bool sneak) => false;
}
