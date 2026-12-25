using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Gruppe „Erze“ (<see cref="Minerals"/>): Gegenstände (3400–3479), Rezepte und Kurztexte. Rezeptnummern 2700–2749 und 3250–3269.</summary>
public static class MineralItems
{
    /// <summary>Alle Gegenstände der Gruppe, die keine Blöcke sind. Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Ids =
        [ItemIds.Sphalerite, ItemIds.Bismuthinite, ItemIds.Lignite, ItemIds.Anthracite, ItemIds.MalachiteChunk, ItemIds.LimoniteChunk, ItemIds.MagnetiteChunk, .. OreLumps.All,
            ItemIds.Chromite, ItemIds.Pyrite, ItemIds.Galena, ItemIds.Cerussite];

    public static IEnumerable<ItemDef> Defs() =>
    [
        new(ItemIds.Sphalerite, "sphalerite", "Zinkblende", Modern.IconTile(ItemIds.Sphalerite)),
        new(ItemIds.Bismuthinite, "bismuthinite", "Wismutglanz", Modern.IconTile(ItemIds.Bismuthinite)),
        new(ItemIds.Lignite, "lignite", "Braunkohle", Modern.IconTile(ItemIds.Lignite)),
        new(ItemIds.Anthracite, "anthracite", "Anthrazit", Modern.IconTile(ItemIds.Anthracite)),
        new(ItemIds.MalachiteChunk, "malachite_chunk", "Malachitbrocken", Modern.IconTile(ItemIds.MalachiteChunk)),
        new(ItemIds.LimoniteChunk, "limonite_chunk", "Limonitbrocken", Modern.IconTile(ItemIds.LimoniteChunk)),
        new(ItemIds.MagnetiteChunk, "magnetite_chunk", "Magnetitbrocken", Modern.IconTile(ItemIds.MagnetiteChunk)),
        .. OreLumps.Defs(),
        new(ItemIds.Chromite, "chromite", "Chromitbrocken", Modern.IconTile(ItemIds.Chromite)),
        new(ItemIds.Pyrite, "pyrite", "Pyritbrocken", Modern.IconTile(ItemIds.Pyrite)),
        new(ItemIds.Galena, "galena", "Bleiglanzbrocken", Modern.IconTile(ItemIds.Galena)),
        new(ItemIds.Cerussite, "cerussite", "Weißbleierzbrocken", Modern.IconTile(ItemIds.Cerussite)),
    ];

    /// <summary>2700–2726 und 3250–3261: jeder Klumpen unter dem Hammer (<see cref="OreLumps"/>).</summary>
    public static IEnumerable<Recipe> Recipes() => OreLumps.Recipes();

    /// <summary>So viele Bleierzbrocken braucht ein Barren.</summary>
    private const int LeadPerIngot = Casting.UnitsPerIngot / Casting.UnitsPerNugget;

    /// <summary>Blei im Elektroofen, wie Kupfer und Zinn; die andere Sorte zählt mit (<see cref="Ores.MainChunk"/>).</summary>
    internal static IEnumerable<MachineRecipe> FurnaceRecipes() => [new(ContainerKind.ElectricFurnace, ItemIds.Galena, ItemIds.LeadIngot, 1, 12, LeadPerIngot)];

    /// <summary>Barren aus Bleierz im Nachschlagewerk. Kugeln gießt man ebenso gleich aus dem Tiegel, dort steht der Barren (<see cref="GunItems.CastProcesses"/>).</summary>
    internal static IEnumerable<ProcessRecipe> CastProcesses(MoldShape shape)
    {
        if (shape != MoldShape.Ingot) yield break;
        yield return new ProcessRecipe(ContainerKind.Casting, ItemIds.Galena, ItemIds.LeadIngot, LeadPerIngot, 1, Metals.Mold(shape),
            $"{Casting.UnitsPerIngot} Einheiten Blei (ein Brocken {Casting.UnitsPerNugget}), beide Erze gemischt, wie es kommt. Blei schmilzt schon ab {GunItems.LeadMelts:0} °C, Feuerholz genügt; "
            + "nicht mit anderen Metallen mischen. Der Tiegel steht in der Feuerstelle, gegossen wird mit Rechtsklick auf die Barrenform am Boden.");
    }

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id) => id switch
    {
        _ when OreLumps.Is(id) => LumpHelp(id),
        ItemIds.Sphalerite => "Lose Zinkblende am Boden aufheben oder Zinkblende abbauen (honigbraune, glänzende Kristalle im Gestein; Kupferspitzhacke) " + Smash,
        ItemIds.Bismuthinite => "Losen Wismutglanz am Boden aufheben oder Wismutglanz abbauen (silbrige Nadeln mit buntem Anlauf; Kupferspitzhacke) " + Smash,
        ItemIds.MalachiteChunk => $"Lose Malachitbrocken am Boden aufheben oder Malachit abbauen (Kupferspitzhacke) {Smash}. "
            + $"Gibt so viel Kupfer wie {Name(ItemIds.CopperNugget)} und lässt sich damit mischen",
        ItemIds.LimoniteChunk => $"Lose Limonitbrocken am Boden aufheben, Raseneisenerz im Sumpf mit der Schaufel graben oder Limonit abbauen (Bronzespitzhacke) {Smash}. " + SameIron,
        ItemIds.MagnetiteChunk => $"Lose Magnetitbrocken am Boden aufheben oder Magnetit abbauen (Bronzespitzhacke) {Smash}. " + SameIron,
        ItemIds.Lignite => "Lose Braunkohle am Boden aufheben oder Braunkohle abbauen: flache Flöze dicht unter dem Gras; braucht eine Kupferspitzhacke",
        ItemIds.Anthracite => "Anthrazit abbauen: tiefschwarze, glänzende Flöze tief im Berg; braucht eine Bronzespitzhacke",
        ItemIds.Chromite => $"Chromerz abbauen (schwarze Körner in dünnen Bändern, tief im Berg; {PickFor(Minerals.ChromiteOre)}) {Smash}. Lose Brocken gibt es davon nicht",
        ItemIds.Pyrite => $"Lose Pyritbrocken am Boden aufheben oder Pyrit abbauen (blassgoldene Würfel im Schiefer, nahe der Kohle; {PickFor(Minerals.Pyrite0)}) {Smash}. "
            + $"In der Feuerstelle geröstet geben {Cooking.InputPer(ItemIds.Pyrite)} Brocken einen {Name(ItemIds.Sulfur)}",
        ItemIds.Galena => $"Bleiglanz abbauen (bleigraue, spiegelnde Würfel, tief in Kalkstein und Schiefer; {PickFor(Minerals.Galena0)}) {Smash}. " + SameLead,
        ItemIds.Cerussite => $"Loses Weißbleierz am Boden aufheben oder Weißbleierz abbauen (weiße, seidige Stängel, dicht unter dem Gras; {PickFor(Minerals.Cerussite0)}) {Smash}. " + SameLead,
        Minerals.ChromiteOre => "Nur mit dem Befehl /gib, beim Abbauen gibt es einen Chromitklumpen",
        Minerals.SulfurCrust => "Nur mit dem Befehl /gib, beim Abbauen gibt sie Schwefel",
        Minerals.ZincOre => "Nur mit dem Befehl /gib, beim Abbauen gibt sie einen Zinkblendeklumpen",
        Minerals.BismuthOre => "Nur mit dem Befehl /gib, beim Abbauen gibt er einen Wismutglanzklumpen",
        Minerals.LigniteOre => "Nur mit dem Befehl /gib, beim Abbauen gibt sie Braunkohle",
        Minerals.AnthraciteOre => "Nur mit dem Befehl /gib, beim Abbauen gibt er Anthrazit",
        _ when Ores.Of(id) is { Kind: Ores.Pyrite } =>
            $"Blassgoldene Würfel, kein Gold. Nur mit dem Befehl /gib, beim Abbauen gibt es einen Pyritklumpen für {Yields(id)} Brocken, je nach Güte",
        _ when Ores.Of(id) is { Kind: Ores.Lead } && Minerals.VariantOf(id) == OreVariant.Common =>
            $"Bleierz in bleigrauen, spiegelnden Würfeln. Nur mit dem Befehl /gib, beim Abbauen gibt es einen Bleiglanzklumpen für {Yields(id)} Brocken, je nach Güte",
        _ => Minerals.VariantOf(id) switch
        {
            OreVariant.Cerussite => $"Verwittertes Bleierz, weiß und seidig. Nur mit dem Befehl /gib, beim Abbauen gibt es einen Weißbleierzklumpen für {Yields(id)} Brocken, je nach Güte",
            OreVariant.Malachite => $"Kupfererz in grünen, gebänderten Krusten. Nur mit dem Befehl /gib, beim Abbauen gibt es einen Malachitklumpen für {Yields(id)} Brocken, je nach Güte",
            OreVariant.Limonite => $"Eisenerz, ocker und erdig, flach zu finden. Nur mit dem Befehl /gib, beim Abbauen gibt es einen Limonitklumpen für {Yields(id)} Brocken, je nach Güte, etwas weniger als bei Hämatit",
            OreVariant.Magnetite => $"Eisenerz in schwarzen, metallisch glänzenden Körnern. Nur mit dem Befehl /gib, beim Abbauen gibt es einen Magnetitklumpen für {Yields(id)} Brocken, je nach Güte, mehr als bei jedem anderen",
            _ => "",
        },
    };

    private static string Name(ushort id) => ItemRegistry.Get(id).Name;

    private const string SameIron = "Gibt so viel Eisen wie jeder andere Eisenerzbrocken und lässt sich mit ihnen mischen";

    private const string SameLead = "Bleiglanz und Weißbleierz geben je Brocken gleich viel Blei und lassen sich mischen";

    private const string Smash = "und den Klumpen mit dem Hammer zerschlagen";

    /// <summary>Die einfachste Spitzhacke, die dieses Erz bricht.</summary>
    private static string PickFor(ushort block) => BlockInfo.SimplestTool(ToolKind.Pickaxe, BlockRegistry.Get(block).MinTier)!.Name;

    /// <summary>Klumpen: woher, und was der Hammer daraus macht.</summary>
    private static string LumpHelp(ushort id)
    {
        var chunk = OreLumps.Chunks(id);
        bool graded = OreLumps.HasGrades(OreLumps.SortOf(id));
        return $"{BlockRegistry.Get(OreLumps.BlockOf(OreLumps.InGrade(id, OreGrade.Medium))).Name} abbauen ({PickFor(OreLumps.BlockOf(id))}): ein Klumpen je Block"
            + $"{(graded ? ", umso größer, je besser die Güte" : "")}. Schmelzen kann man ihn so nicht. Hammer, Klöpfel oder Schlägel im Herstellraster zerschlagen ihn in {Name(chunk.Id)}: "
            + (graded ? $"{Yields(OreLumps.BlockOf(id))} Stück je nach Güte" : $"{chunk.Count} Stück");
    }

    /// <summary>Brocken je Güte dieses Erzes, arm bis ergiebig: „3, 4, 5 oder 7“.</summary>
    public static string Yields(ushort block)
    {
        ushort lump = OreLumps.Of(block);
        var n = Enum.GetValues<OreGrade>().Select(g => OreLumps.Chunks(OreLumps.InGrade(lump, g)).Count).ToArray();
        return $"{string.Join(", ", n[..^1])} oder {n[^1]}";
    }

    /// <summary>„20 bis 30 %“.</summary>
    private static string Share(double min, double max) => $"{min * 100:0} bis {max * 100:0} %";

    /// <summary>Wismutbronze in Zahlen, für Lexikon und Rezeptanzeige.</summary>
    public static string BronzeNote =>
        $"Bronze ohne Zinn: {Casting.BismuthBronzeCopper} Kupferbrocken, {Casting.BismuthBronzeZinc} Zinkblende und {Casting.BismuthBronzeBismuth} Wismutglanz zusammen in den Tiegel "
        + $"({Share(Metals.BronzeZincMin, Metals.BronzeZincMax)} Zink, {Share(Metals.BronzeBismuthMin, Metals.BronzeBismuthMax)} Wismut). ";

    /// <summary>Wozu Zinkblende und Wismutglanz da sind.</summary>
    public static string BronzeUse(ushort id) =>
        $"Mit Kupfer und {(id == ItemIds.Sphalerite ? "Wismutglanz" : "Zinkblende")} im Tiegel wird daraus Bronze, ganz ohne Zinn "
        + $"({Share(Metals.BronzeZincMin, Metals.BronzeZincMax)} Zink, {Share(Metals.BronzeBismuthMin, Metals.BronzeBismuthMax)} Wismut; ein Brocken {Casting.AlloyUnits(id)} Einheiten). "
        + (id == ItemIds.Sphalerite ? $"Mit Kupfer allein wird daraus Messing ({Share(Metals.BrassZincMin, Metals.BrassZincMax)} Zink). " : "")
        + $"Allein lässt {(id == ItemIds.Sphalerite ? "sie" : "er")} sich nicht gießen";
}
