using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Bauen und Einrichten, Gruppe „Baustoffe“ (<see cref="Masonry"/>): Gegenstände (3000–3039), Rezepte und Kurztexte. Rezeptnummern 2250–2299. Ein Block Gestein gibt einen
/// Block Mauer, dazu kommt wenig Mörtel oder Sand, damit man gern viel baut. Alle Mengen vorläufig, von Claude.
/// </summary>
public static class MasonryItems
{
    /// <summary>So viele Stück geben vier Blöcke Gestein, so viele <see cref="ChunksPerAshlar"/> Steinbrocken, so viele eine Mischung Putz, so viele zwei Stämme Fachwerk.</summary>
    public const int PerRocks = 4, PerChunks = 1, ChunksPerAshlar = 8, PerPlaster = 4, PerTimber = 4;

    /// <summary>Alle Gegenstände der Gruppe, die keine Blöcke sind. Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Ids = [];

    public static IEnumerable<ItemDef> Defs() => [];

    public static IEnumerable<Recipe> Recipes()
    {
        ushort sand = BlockIds.Sand, mortar = ItemIds.Mortar, lime = ItemIds.Quicklime, chunk = ItemIds.StoneChunk, white = Masonry.Plaster(Dye.White);
        static Recipe R(int id, ushort output, int count, ToolKind tool, string? shape, params ushort[] inputs) => new(id, new ItemStack(output, count), inputs, tool) { Shape = shape };

        // Quader „M T / # # / # #“: Gestein, wie es abgebaut wird, mit dem Meißel behauen und in Mörtel gesetzt; polierter Stein ebenso mit Sand geschliffen
        for (int i = 0; i < Rocks.Old; i++) // die übrigen: Rocks.Recipes
        {
            ushort rock = Masonry.Rocks[i];
            yield return R(2250 + i, Masonry.Ashlar(i), PerRocks, ToolKind.Chisel, "#T/##/##", mortar, rock, rock, rock, rock);
            yield return R(2256 + i, Masonry.Polished(i), PerRocks, ToolKind.Chisel, "#T/##/##", sand, rock, rock, rock, rock);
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

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id)
    {
        if (Masonry.RockOf(id) is { } rock)
        {
            string name = BlockRegistry.Get(Masonry.Rocks[rock]).Name;
            return Masonry.IsPolished(id)
                ? $"Vier Blöcke {name} und Sand, mit dem Meißel: glatte Platten für Böden, Säulen und feine Mauern. Lässt sich meißeln"
                : $"Vier Blöcke {name} und ein Mörtel, mit dem Meißel{(rock == 0 ? $"; oder {ChunksPerAshlar} Steinbrocken und ein Mörtel für einen Block" : "")}. Behauene Quader für Sockel, Mauern und Türme. Lässt sich meißeln";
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
