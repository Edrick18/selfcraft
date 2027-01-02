using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Zäune und Zauntore (<see cref="Fences"/>) in Liste, Suche und Lexikon: Alle Hölzer einer Bauart teilen sich einen Eintrag.</summary>
public static partial class ItemCatalog
{
    private static ushort FenceEntry(ushort id) => (Fences.KindOf(id), Gates.IsFenceGate(id)) switch
    {
        (FenceKind.Board, false) => BlockIds.BoardFence,
        (FenceKind.Board, true) => BlockIds.BoardGate,
        (FenceKind.Rough, false) => BlockIds.RoughFence,
        (FenceKind.Rough, true) => BlockIds.RoughGate,
        (FenceKind.Stone, false) => BlockIds.StoneFence, // auch die je Gestein
        (FenceKind.Grave, false) => Graves.Fence(0), // mit den Pfeilern
        (>= FenceKind.Wire, false) => PastureIds.Fence(PastureIds.WireOf(id), false), // mit Holz- und mit Stahlpfosten
        (>= FenceKind.Wire, true) => PastureIds.Gate(PastureIds.WireOf(id), false),
        _ => Gates.ItemOf(id),
    };

    private static IEnumerable<ushort> FenceFamily(ushort id)
    {
        ushort first = FenceEntry(id);
        if (first == BlockIds.StoneFence) return [first, .. Content.StoneWalls.Fences, BlockIds.CoralFence];
        if (first == Graves.Fence(0)) return [first, .. Graves.Fences.Where(f => f != first)];
        if (PastureIds.IsWired(first)) return [first, PastureIds.IsGate(first) ? PastureIds.Gate(PastureIds.WireOf(first), true) : PastureIds.Fence(PastureIds.WireOf(first), true)];
        int woods = Fences.KindOf(id) switch { FenceKind.Board => Fences.BoardWoods, FenceKind.Rough => Fences.RoughWoods, _ => 0 }, step = Gates.IsFenceGate(id) ? Gates.FenceGateStates : 1;
        var family = Enumerable.Range(0, woods).Select(w => (ushort)(first + w * step));
        return Fences.KindOf(id) == FenceKind.Board ? family.Concat(Enumerable.Range(0, MoreWoods.FenceKinds).Select(age => Gates.IsFenceGate(id) ? MoreWoods.Gate(age) : MoreWoods.Fence(age))) : family; // dahinter die aus alten Brettern
    }

    private static string FenceEntryName(ushort id) => (Fences.KindOf(id), Gates.IsFenceGate(id)) switch
    {
        (FenceKind.Board, false) => "Bretterzaun",
        (FenceKind.Board, true) => "Zauntor",
        (FenceKind.Rough, false) => "Grober Zaun",
        (FenceKind.Rough, true) => "Grobes Zauntor",
        (FenceKind.Stone, false) => "Steinzaun",
        (FenceKind.Grave, false) => "Friedhofszaun",
        (>= FenceKind.Wire, _) => ItemRegistry.Get(FenceEntry(id)).Name,
        _ => ItemRegistry.Get(id).Name,
    };

    /// <summary>Andere Wörter, unter denen man ein Zauntor, einen Steinzaun oder ein Hubtor sucht.</summary>
    private static string FenceWords(ushort id) => PastureIds.HasStrand(id) ? "Elektrozaun Stromzaun Litze" : Gates.IsFenceGate(id) ? "Gatter Gartentor" : Gates.IsLift(id) ? "Tor" : Fences.Is(id) && Fences.KindOf(id) == FenceKind.Stone ? "Trockenmauer Steinmauer" : "";

    private static string FenceHelp(ushort id) => PastureIds.IsWired(id) ? PastureBlocks.WireHelp(id) : Gates.IsFenceGate(id)
        ? (Fences.KindOf(id) switch
        {
            FenceKind.Board => "Gatter zum Bretterzaun, aus jedem Holz",
            FenceKind.Rough => "Gatter zum groben Zaun, aus zehn Hölzern",
            FenceKind.Bamboo => "Gatter zum Bambuszaun",
            FenceKind.Iron => "Gatter zum Eisenzaun",
            _ => "Gatter zum Flechtzaun",
        }) + ": Geschlossen hält es Tiere so sicher auf wie der Zaun. Rechtsklick öffnet und schließt es. Zwei gleiche nebeneinander sind ein Doppeltor, beide Flügel gehen zusammen"
        : (Fences.KindOf(id) switch
        {
            FenceKind.Board => "Zaun aus gesägten Brettern, aus jedem Holz",
            FenceKind.Rough => "Zaun aus gespaltenen Stangen, dafür brauchst du keine Säge",
            FenceKind.Bamboo => "Zaun aus Bambusrohren, mit Seil gebunden",
            FenceKind.Stone => "Schmale Trockenmauer, die wie ein Zaun steht, aus gewöhnlichen Steinbrocken, einem bestimmten Gestein oder Korallenstücken; setzt du sie übereinander, liegen die Decksteine nur obenauf",
            FenceKind.Iron => "Zaun aus geschmiedeten Stäben, er brennt nicht",
            FenceKind.Grave when Graves.IsPillar(id) => "Steinpfeiler mit Kugel für die Ecken und neben dem Tor eines Zauns",
            FenceKind.Grave => "Eisenstäbe auf einem niedrigen Steinsockel, dazu passt das Eisentor",
            _ => "Zaun aus geflochtenen Ruten; mit Lehmputz wird daraus eine Wand",
        }) + ". Niemand springt hinüber, weder Mensch noch Tier. Verbindet sich mit allen Zäunen und Toren, mit Türen und Wänden";
}
