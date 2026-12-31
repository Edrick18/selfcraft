using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

// Die Gruppe Metall (Items/MetalItems.cs) gehört zu diesem Paket: Texte, Stapel, Lexikon. Ihre Nummern liegen außerhalb der Paketbereiche.
public sealed partial class OresPack
{
    private static IEnumerable<(int Size, ushort[] Items)> MetalRows() => [];

    /// <summary>Metallbruch stapelt wie die Erzbrocken.</summary>
    private static IEnumerable<ushort> MetalStacks() => MetalItems.BitMetals.Select(MetalItems.Bits);

    private static string N(ushort id) => ItemRegistry.Get(id).Name;

    private static string? MetalSource(ushort id)
    {
        if (id == BlockIds.SmallBellows)
            return $"Im Raster aus Nägeln und Bändern, Leder und Brettern. Mit der Düse an eine Esse setzen und mit leerer Hand die rechte Taste halten: Jeder Stoß gibt {Blowing.AirPerStroke(id):0} Sekunden Wind, "
                + $"auf Vorrat höchstens {Blowing.MostAir(id):0}. Er nutzt sich nicht ab.";
        if (id == BlockIds.LargeBellows)
            return "Im Raster aus Nägeln und Bändern, viel Leder und Brettern. Mit der Düse an eine Esse setzen und seine Welle, die quer durch ihn geht, an eine Achse hängen. Solange sie sich dreht, bekommt die "
                + "Esse Wind, ohne dass jemand tritt.";
        if (MetalItems.BitsMetal(id) is not { } m) return null;
        string from = $"Mit dem Meißel im Raster aus Barren, Blech, Nägeln, Kettenringen, Plättchen und angefangenen Schmiedestücken aus {Metals.Name(m)}. ";
        return from + (MetalItems.MeltsInCrucible(m) ? $"Im Tiegel geben {MetalItems.BitsPerIngot} Stück wieder einen Barren."
            : m is Metal.Iron ? $"Im Rennofen geben {MetalItems.BitsPerIngot} Stück eine Luppe, im Elektroofen gleich einen Barren."
            : m is Metal.MeteoricIron ? $"Im Rennofen oder Elektroofen geben {MetalItems.BitsPerIngot} Stück wieder einen Barren."
            : m is Metal.Steel ? $"Im Elektroofen geben {MetalItems.BitsPerIngot} Stück einen Barren; im Raster gebündelt werden sie zu Blasenstahl für den Amboss."
            : $"Nur der Elektroofen ist heiß genug: {MetalItems.BitsPerIngot} Stück geben wieder einen Barren.");
    }

    private static string? MetalUses(ushort id) => null;

    private static IEnumerable<ProcessRecipe> MetalProcesses()
    {
        ushort mold = Metals.Mold(MoldShape.Ingot);
        foreach (var m in MetalItems.BitMetals)
            if (MetalItems.MeltsInCrucible(m))
                yield return new ProcessRecipe(ContainerKind.Casting, MetalItems.Bits(m), Metals.Ingot(m), MetalItems.BitsPerIngot, 1, mold,
                    $"Tiegel in Feuerstelle oder Esse, ab {Heat.MeltPoint(m):0} °C; {Casting.UnitsPerIngot} Einheiten in die Barrenform gießen.");
        yield return new ProcessRecipe(ContainerKind.Bloomery, MetalItems.Bits(Metal.Iron), ItemIds.Bloom, MetalItems.BitsPerIngot, 1, BlockIds.BloomeryChimney,
            $"Im Rennofen mit Kamin, je Luppe {MetalItems.BitsPerIngot} Stück und ein Stück Holzkohle, höchstens {Smithing.MaxBlooms} je Brand.");
        yield return new ProcessRecipe(ContainerKind.Bloomery, MetalItems.Bits(Metal.MeteoricIron), Metals.Ingot(Metal.MeteoricIron), MetalItems.BitsPerIngot, 1, BlockIds.BloomeryChimney,
            $"Im Rennofen mit Kamin, je Barren {MetalItems.BitsPerIngot} Stück und ein Stück Holzkohle, höchstens {Smithing.MaxBlooms} je Brand.");
    }

    private static IEnumerable<LexiconPage> MetalPages()
    {
        yield return new LexiconPage("guide:metallbruch", Lexicon.Metals, "Wieder einschmelzen",
            LexiconPart.Text("Übriges Metall ist nicht verloren. Barren, Blech, Kettenringe, Plättchen, Nägel und angefangene Schmiedestücke aus allem, was im Tiegel schmilzt, "
                + "kommen so, wie sie sind, wieder in den Tiegel. Fertige Werkzeuge, Werkzeugköpfe und Rüstungsteile nicht."),
            LexiconPart.Heading("Metallbruch"),
            LexiconPart.Text($"Mit dem Meißel im Raster wird aus denselben Teilen Metallbruch, jedes Stück so viel wert wie ein Erzbrocken: {Casting.UnitsPerNugget} Einheiten. So lassen sich auch "
                + "kleine Mengen für eine Legierung abmessen."),
            LexiconPart.Recipes(MetalItems.Bits(Metal.Copper)),
            LexiconPart.Table("Teil|Stück Bruch",
                $"Barren|{MetalItems.BitsPerIngot}",
                $"Blech|{MetalItems.UnitsPerPlate / Casting.UnitsPerNugget}",
                $"Ein Bund Kettenringe|{Forging.IngotsPerChainRings * MetalItems.BitsPerIngot}",
                $"Ein Bund Plättchen|{MetalItems.BitsPerIngot / Forging.PlateletsPerIngot}",
                $"Ein Satz Nägel und Bänder|{MetalItems.BitsPerIngot / Nails.PerIngot}",
                $"Stahlstange|{MetalItems.UnitsPerRod / Casting.UnitsPerNugget}",
                $"Angefangenes Schmiedestück|{MetalItems.BitsPerIngot}"),
            LexiconPart.Text($"Ein Blech zählt nur einen Barren, auch wenn der Amboss zwei dafür brauchte: Das Walzwerk kommt mit einem aus. Einen ganzen Amboss zerlegt der Meißel in {MetalItems.IngotsPerAnvil} Barren."),
            LexiconPart.Heading("Eisen und Stahl"),
            LexiconPart.Text($"Eisen schmilzt in keinem Tiegel. {MetalItems.BitsPerIngot} Stück Eisenbruch geben im Rennofen wieder eine Luppe, Meteoreisenbruch gleich einen Barren. "
                + $"{MetalItems.BitsPerIngot} Stück Stahlbruch bündelt man im Raster zu Blasenstahl, den der Amboss verschweißt. Der Elektroofen schmilzt alle, auch Edelstahl."),
            LexiconPart.Show(MetalItems.Bits(Metal.Iron), MetalItems.Bits(Metal.MeteoricIron), MetalItems.Bits(Metal.Steel), MetalItems.Bits(Metal.Stainless)));
        ushort crude = BlockIds.Bellows, small = BlockIds.SmallBellows, large = BlockIds.LargeBellows;
        yield return new LexiconPage("guide:blasebalg", Lexicon.Metals, "Blasebälge",
            LexiconPart.Text($"Ein Blasebalg gibt der Esse Wind: Sie wird {Heat.BellowsBonus:0} °C heißer und kommt doppelt so schnell auf Hitze. An Feuerstelle, Rennofen und Brennofen nützt er nichts."),
            LexiconPart.List(
                "Neben eine Esse setzen. Er dreht die Düse selbst zu ihr; nur die Esse vor der Düse bekommt Wind.",
                "Den einfachen und den kleinen tritt man mit leerer Hand: rechte Taste gedrückt halten, der Deckel geht auf und ab.",
                "Den großen treibt eine Achse an. Seine Welle geht quer durch, links und rechts von der Düse, so lassen sich mehrere hintereinander hängen."),
            LexiconPart.Table("Blasebalg|Wind je Stoß|auf Vorrat|hält",
                $"Einfacher|{Blowing.AirPerStroke(crude):0} Sekunden|{Blowing.MostAir(crude):0} Sekunden|{Blowing.CrudeStrokes} Stöße",
                $"Kleiner|{Blowing.AirPerStroke(small):0} Sekunden|{Blowing.MostAir(small):0} Sekunden|unbegrenzt",
                "Großer|solange die Welle läuft|–|unbegrenzt"),
            LexiconPart.Text("Der einfache aus Fell und Stöcken geht schon ohne Metall. Ist er durchgetreten, reißt er und ist weg; wie viel er noch hält, steht da, wenn man ihn anschaut."),
            LexiconPart.Recipes(crude, small, large),
            LexiconPart.See("guide:amboss", "guide:maschinen")) { About = [crude, small, large] };
    }
}
