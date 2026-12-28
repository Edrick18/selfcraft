using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    // Angeln: 2600–2639. Bis 2609 die Ruten, bis 2619 die Köder, danach alles andere
    public const ushort StickRod = AnglingItemsFrom, RingRod = StickRod + 1, GearRod = StickRod + 2, LedgerRod = StickRod + 3;
    public const ushort Worm = AnglingItemsFrom + 10, CopperSpinner = Worm + 1, BronzeSpinner = Worm + 2;
}

/// <summary>Gegenstände, Rezepte (1580–1619) und Kurztexte rund ums Angeln (<see cref="Angling"/>). Mengen und Werte vorläufig.</summary>
public static class AnglingItems
{
    /// <summary>Alle Gegenstände der Gruppe; die Reihenfolge ist die ihrer Symbole, Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Ids =
        [ItemIds.StickRod, ItemIds.Worm, ItemIds.RingRod, ItemIds.GearRod, ItemIds.LedgerRod, ItemIds.CopperSpinner, ItemIds.BronzeSpinner];

    private static int Icon(ushort id) => Modern.IconTile(id);

    private static ItemDef Rod(ushort id, string key) =>
        new(id, key, Angling.RodOf(id)!.Name, Icon(id), Tool: new(ToolKind.None, 1, Angling.RodOf(id)!.Uses, ItemRegistry.FistDamage));

    public static IEnumerable<ItemDef> Defs() =>
    [
        Rod(ItemIds.StickRod, "stick_rod"),
        new(ItemIds.Worm, "worm", "Regenwurm", Icon(ItemIds.Worm)),
        Rod(ItemIds.RingRod, "ring_rod"),
        Rod(ItemIds.GearRod, "gear_rod"),
        Rod(ItemIds.LedgerRod, "ledger_rod"),
        new(ItemIds.CopperSpinner, "copper_spinner", "Kupferblinker", Icon(ItemIds.CopperSpinner)),
        new(ItemIds.BronzeSpinner, "bronze_spinner", "Bronzeblinker", Icon(ItemIds.BronzeSpinner)),
    ];

    public static IEnumerable<Recipe> Recipes()
    {
        static Recipe R(int id, ushort output, string shape, params (ushort Item, int Count)[] parts) =>
            new(id, new ItemStack(output, 1), [.. parts.Select(p => p.Item)]) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] };

        ushort stick = ItemIds.Stick, cord = ItemIds.Cordage, cu = Metals.Ingot(Metal.Copper), bz = Metals.Ingot(Metal.Bronze), gear = Items.Recipes.AnyGear;
        // ein langer Stock, die Schnur hängt von der Spitze herab (wie in Vintage Story: Zwirn oder Seil, kein Haken als Zutat)
        yield return R(1580, ItemIds.StickRod, "__#/_##/#__", (stick, 1), (stick, 1), (cord, 3), (stick, 1));
        yield return R(4114, ItemIds.StickRod, "__#/_##/#__", (stick, 1), (stick, 1), (ItemIds.Rope, 3), (stick, 1));
        // Korb mit Kehle, um vier Stöcke geflochten; das Seil zieht ihn wieder heraus. Reusen sind älter als Metall
        ushort reed = ItemIds.ReedStalk;
        yield return R(1581, BlockIds.FishTrap, "###/###/###", (stick, 1), (reed, 2), (stick, 1), (reed, 2), (ItemIds.Rope, 1), (reed, 2), (stick, 1), (reed, 2), (stick, 1));
        // die Ruten liegen im Raster schräg wie in der Hand: unten links der Griff, rechts oben die Spitze
        yield return R(1582, ItemIds.RingRod, "__#/_##/##_", (stick, 1), (stick, 1), (cu, 1), (stick, 1), (cord, 3)); // geschabt und mit Kupferringen
        yield return R(1583, ItemIds.GearRod, "__#/_##/###", (stick, 2), (stick, 2), (ItemIds.BronzePlate, 1), (stick, 2), (gear, 2), (cord, 5)); // Beschläge aus Bronze, die Zahnräder der Rolle
        yield return R(1584, ItemIds.LedgerRod, "_##/_##/###", // Glöckchen aus Bronze, Senkblei aus Zinn: Blei gibt es hier nicht
            (bz, 1), (ItemIds.SteelPlate, 1), (ItemIds.SteelPlate, 1), (cord, 8), (ItemIds.SteelPlate, 1), (gear, 2), (Metals.Ingot(Metal.Tin), 1));
        // Blinker: ein Barren, mit dem Hammer zu zwei Löffeln getrieben, am Haken ein Büschel Federn
        foreach (var (id, metal, spinner) in ((int, ushort, ushort)[])[(1585, cu, ItemIds.CopperSpinner), (1586, bz, ItemIds.BronzeSpinner)])
            yield return new(id, new ItemStack(spinner, 2), [metal, ItemIds.Feather], ToolKind.Hammer) { Shape = "T/#/#" };
    }

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id) => id switch
    {
        ItemIds.StickRod => "Die erste Angel: ein Stock, eine Schnur, ein Haken. Rechte Maustaste halten holt aus, loslassen wirft. Taucht der Schwimmer ab, Rechtsklick. "
                            + $"Danach halten zum Einholen und loslassen, wenn der Fisch losreißt. Hält etwa {Angling.RodOf(ItemIds.StickRod)!.Uses} Fische, jeder Riss kostet mehr.",
        ItemIds.Worm => "Köder für die Angel und die Reuse, fast alle Fische mögen ihn. Kommt beim Graben in Erde zum Vorschein, am ehesten in dunklem, feuchtem Boden; "
                        + "in armem oder gefrorenem findest du kaum einen.",
        BlockIds.FishTrap => $"Geflochtener Korb, der im Wasser auf dem Grund steht. Rechtsklick mit Köder legt ihn hinein (bis zu {Angling.TrapBait}). Über Stunden schwimmen kleine Fische hinein, "
                             + $"höchstens {Angling.TrapCatch}. Rechtsklick holt sie heraus.",
        ItemIds.RingRod => $"Geschmeidige Rute, an der die Schnur durch Kupferringe läuft: {Angling.RodOf(ItemIds.RingRod)!.Line:0} Blöcke weit, und sie hält mehr. Mit ihr lässt sich ein Blinker führen.",
        ItemIds.GearRod => $"Rute mit einer Rolle aus Zahnrädern, {Angling.RodOf(ItemIds.GearRod)!.Line:0} Blöcke Schnur. Zieht der Fisch zu stark, rutscht die Bremse und die Schnur läuft surrend ab, statt zu reißen. "
                           + "Kurbelst du dabei weiter, reibt sie sich doch durch.",
        ItemIds.LedgerRod => $"Kurze, starke Stahlrute mit {Angling.RodOf(ItemIds.LedgerRod)!.Line:0} Blöcken Schnur, Bremse und Senkblei: Der Köder liegt auf dem Grund, wo die großen Fische suchen. "
                             + "Einen Schwimmer gibt es nicht, den Biss läutet das Glöckchen an der Spitze. Weit und genau wirft sie nicht zugleich.",
        ItemIds.CopperSpinner => "Kunstköder für die Nebenhand: ein blanker Löffel mit Haken, den kein Fisch frisst. Er lockt Raubfische, solange er sich bewegt: Hol ihn in Zügen ein, mit kurzen Pausen. "
                                 + "Braucht eine Rute mit Ringen und ist weg, wenn die Schnur reißt.",
        ItemIds.BronzeSpinner => "Schwerer als der Kupferblinker: Er sinkt schneller und läuft tiefer, wo Hecht und Kabeljau stehen. Sonst führst du ihn genauso: in Zügen einholen, mit kurzen Pausen.",
        _ => "",
    };
}
