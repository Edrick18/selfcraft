using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Bauen und Einrichten, Gruppe „Baustoffe“ (<see cref="Masonry"/>): Gegenstände (3000–3039), Rezepte und Kurztexte. Rezeptnummern 2250–2299. Ein Block Gestein gibt einen
/// Block Mauer, dazu kommt wenig Mörtel oder Sand, damit man gern viel baut. Alle Mengen vorläufig, von Claude.
/// </summary>
public static class MasonryItems
{
    /// <summary>So viele Quader geben zwei polierte Halbblöcke, so viele <see cref="ChunksPerAshlar"/> Steinbrocken, so viele eine Mischung Putz, so viele zwei Stämme Fachwerk.</summary>
    public const int PerRocks = 2, PerChunks = 1, ChunksPerAshlar = 8, PerPlaster = 4, PerTimber = 4;

    /// <summary>Alle Gegenstände der Gruppe, die keine Blöcke sind. Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Ids = [];

    public static IEnumerable<ItemDef> Defs() => [];

    public static IEnumerable<Recipe> Recipes()
    {
        ushort sand = BlockIds.Sand, mortar = ItemIds.Mortar, lime = ItemIds.Quicklime, chunk = ItemIds.StoneChunk, white = Masonry.Plaster(Dye.White);
        static Recipe R(int id, ushort output, int count, ToolKind tool, string? shape, params ushort[] inputs) => new(id, new ItemStack(output, count), inputs, tool) { Shape = shape };

        // Wie in Vintage Story: ein Block Gestein gibt mit Hammer und Meißel einen polierten; zwei polierte Halbblöcke und ein Mörtel geben Quader
        for (int i = 0; i < Rocks.Old; i++) // die übrigen: Rocks.Recipes
        {
            yield return Polish(2256 + i, i);
            yield return Cut(2250 + i, i);
        }
        // aus Steinbrocken, die überall liegen: graue Quader, so viel Stein wie in der Trockenmauer
        yield return R(2262, Masonry.Ashlar(0), PerChunks, ToolKind.Chisel, "#T/##/##", mortar, chunk, chunk, chunk, chunk)
            with { Amounts = [1, ChunksPerAshlar / 4, ChunksPerAshlar / 4, ChunksPerAshlar / 4, ChunksPerAshlar / 4] };

        // Kalkputz: Branntkalk und Sand, oder fertiger Mörtel mit mehr Sand gestreckt; gefärbt im Raster (oder gestrichen, wenn er schon sitzt)
        yield return R(2263, white, PerPlaster, ToolKind.None, "##/##", lime, sand, sand, sand);
        yield return R(2264, white, PerPlaster, ToolKind.None, "##/##", mortar, mortar, sand, sand);
        foreach (var d in Dyes.All.Where(d => d != Dye.White))
            yield return R(2264 + (int)d, Masonry.Plaster(d), PerPlaster, ToolKind.None, null, white, white, white, white, ItemIds.DyeOf(d));

        // Fachwerk „L B L / F S F“: das Beil zwischen zwei Stämmen, darunter die Füllung mit einem Stock; mit Lehmputz schon in der Steinzeit
        ushort log = Items.Recipes.AnyLog, stick = ItemIds.Stick;
        yield return R(2274, Masonry.Timber(null), PerTimber, ToolKind.Axe, "#T#/###", log, log, ItemIds.Daub, stick, ItemIds.Daub);
        foreach (var d in Dyes.All)
            yield return R(2275 + (int)d, Masonry.Timber(d), PerTimber, ToolKind.Axe, "#T#/###", log, log, Masonry.Plaster(d), stick, Masonry.Plaster(d));
    }

    /// <summary>Der polierte Block eines Gesteins: aus einem Block Fels, mit Hammer und Meißel.</summary>
    public static Recipe Polish(int id, int rock) =>
        new(id, new ItemStack(Masonry.Polished(rock), 1), [Masonry.Rocks[rock]], ToolKind.Hammer) { Shape = "T/T/#", More = [ToolKind.Chisel] };

    /// <summary>Die Quader: zwei polierte Halbblöcke (zu Steinen zerschlagen) und ein Mörtel geben zwei Blöcke.</summary>
    public static Recipe Cut(int id, int rock)
    {
        ushort slab = Shapes.Slab(System.Array.FindIndex(Shapes.Materials, m => m.Block == Masonry.Polished(rock)));
        return new(id, new ItemStack(Masonry.Ashlar(rock), PerRocks), [slab, slab, ItemIds.Mortar], ToolKind.Hammer) { Shape = "##T/_#T", More = [ToolKind.Chisel] };
    }

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id)
    {
        if (Masonry.RockOf(id) is { } rock)
        {
            string name = BlockRegistry.Get(Masonry.Rocks[rock]).Name;
            return Masonry.IsPolished(id)
                ? $"{(Masonry.Rocks[rock] == Content.OreIds.BauxiteRock ? "Zwei Bauxit" : "Ein Block " + name)}, mit Hammer und Meißel geschliffen: glatte Platten für Böden, Säulen und feine Mauern. Lässt sich meißeln"
                : $"Zwei polierte Halbblöcke {name} und ein Mörtel, mit Hammer und Meißel{(rock == 0 ? $"; oder {ChunksPerAshlar} Steinbrocken und ein Mörtel für einen Block" : "")}. Behauene Quader für Sockel, Mauern und Türme. Lässt sich meißeln";
        }
        if (Masonry.PlasterOf(id) is { } dye)
            return dye == Dye.White
                ? "Branntkalk und Sand, oder Mörtel und Sand: heller, matter Putz. Mit Farbe in der Hand streicht ein Rechtsklick ihn um. Lässt sich meißeln"
                : $"Vier weißer Kalkputz und {Dyes.Adjective(dye).ToLowerInvariant()}e Farbe, oder weißen Kalkputz an der Wand streichen. Lässt sich meißeln";
        if (Masonry.IsTimber(id))
            return (Masonry.TimberPlaster(id) is null
                    ? "Zwei Stämme, ein Stock und zwei Lehmputz, mit dem Beil: Balken mit Lehm dazwischen. "
                    : "Zwei Stämme, ein Stock und zwei Kalkputz dieser Farbe, mit dem Beil, oder Fachwerk an der Wand streichen. ")
                + "Rechtsklick mit leerer Hand oder Hammer wechselt das Muster. Brennt";
        return "";
    }
}
