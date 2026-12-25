using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    /// <summary>Baumsamen außer der Eichel (3372–3399, im Bereich der Gruppe Gestein hinter dem Torf), in der Reihenfolge von <see cref="TreeSeeds.Kinds"/>.</summary>
    public const ushort TreeSeedsFrom = PeatItemsFrom + 12;

    /// <summary>Walnuss: der einzige Baumsamen, den man essen kann.</summary>
    public const ushort Walnut = TreeSeedsFrom + 4;
}

/// <summary>Samen der Baumarten (<see cref="TreeSeeds"/>): Namen, Gegenstände und Kurztexte. Rezepte haben sie keine.</summary>
public static class TreeSeedItems
{
    /// <summary>Alle Samen außer der Eichel. Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Ids = [.. TreeSeeds.Kinds.Take(TreeSeeds.Seeded).Select(TreeSeeds.SeedOf)];

    /// <summary>Sättigung einer Walnuss (Vintage Story: 40, Eiweiß).</summary>
    public const float WalnutSatiety = 40;

    public static string Key(TreeKind kind) => kind switch
    {
        TreeKind.BaldCypress => "bald_cypress",
        TreeKind.MedCypress => "med_cypress",
        TreeKind.CrimsonKing => "crimson_king",
        TreeKind.GreenBamboo => "green_bamboo",
        TreeKind.BrownBamboo => "brown_bamboo",
        _ => kind.ToString().ToLowerInvariant(),
    };

    public static string SeedName(TreeKind kind) => kind switch
    {
        TreeKind.Oak => "Eichensamen",
        TreeKind.Birch => "Birkensamen",
        TreeKind.Pine => "Kiefernzapfen",
        TreeKind.Maple => "Ahornsamen",
        TreeKind.Larch => "Lärchenzapfen",
        TreeKind.Walnut => "Walnuss",
        TreeKind.Acacia => "Akazienschote",
        TreeKind.BaldCypress => "Sumpfzypressenzapfen",
        TreeKind.MedCypress => "Zypressenzapfen", // kurz, damit er in die Tabelle im Lexikon passt
        TreeKind.Redwood => "Mammutbaumzapfen",
        TreeKind.Kapok => "Kapokschote",
        TreeKind.Ebony => "Ebenholzfrucht",
        TreeKind.Purpleheart => "Purpurherzschote",
        TreeKind.CrimsonKing => "Crimson-King-Ahornsamen",
        _ => SaplingName(kind),
    };

    public static string SaplingName(TreeKind kind) => kind switch
    {
        TreeKind.Oak => "Eichensetzling",
        TreeKind.Birch => "Birkensetzling",
        TreeKind.Pine => "Kiefernsetzling",
        TreeKind.Maple => "Ahornsetzling",
        TreeKind.Larch => "Lärchensetzling",
        TreeKind.Walnut => "Walnusssetzling",
        TreeKind.Acacia => "Akaziensetzling",
        TreeKind.BaldCypress => "Sumpfzypressensetzling",
        TreeKind.MedCypress => "Mittelmeerzypressensetzling",
        TreeKind.Redwood => "Mammutbaumsetzling",
        TreeKind.Kapok => "Kapoksetzling",
        TreeKind.Ebony => "Ebenholzsetzling",
        TreeKind.Purpleheart => "Purpurherzsetzling",
        TreeKind.CrimsonKing => "Crimson-King-Ahornsetzling",
        TreeKind.GreenBamboo => "Grüner Bambussetzling",
        _ => "Brauner Bambussetzling",
    };

    public static IEnumerable<ItemDef> Defs() => TreeSeeds.Kinds.Take(TreeSeeds.Seeded).Select(kind =>
        new ItemDef(TreeSeeds.SeedOf(kind), "seed_" + Key(kind), SeedName(kind), Modern.IconTile(TreeSeeds.SeedOf(kind)), kind == TreeKind.Walnut ? new FoodInfo(WalnutSatiety, FoodGroup.Protein) : null));

    /// <summary>Kurztext im Nachschlagewerk: woher er kommt und wie lange er wächst. Leer, wenn es kein Samen oder Setzling dieser Gruppe ist.</summary>
    public static string Help(ushort id)
    {
        if (id is ItemIds.OakSeed or BlockIds.Sapling or BlockIds.TreeSeedling || TreeSeeds.KindOf(id) is not { } kind) return "";
        var (days, spread) = TreeSeeds.Growth(kind);
        string leaves = BlockRegistry.Get(Trees.Def(kind).Leaves).Name.Replace(" (Laub)", ""), warm = $"wächst nur, solange es mindestens {TreeSeeds.Degrees(TreeSeeds.LeastTemperature(kind))} °C warm ist";
        string ripe = $"wird nach {days - spread:0} bis {days + spread:0} Tagen ein Baum";
        return TreeSeeds.IsSeed(id) || TreeSeeds.IsSeedling(id)
            ? $"Fällt selten aus dem Laub ({leaves}), beim Abbauen und beim Fällen; mit Umschalt + Rechtsklick auf Erde pflanzen: keimt nach 1 bis 2 Tagen, {ripe}; {warm}"
              + (kind == TreeKind.Walnut ? "; Rechtsklick isst die Nuss" : "")
            : kind is TreeKind.GreenBamboo or TreeKind.BrownBamboo
                ? $"Fällt manchmal aus dem Laub ({leaves}); auf Erde setzen: {ripe.Replace("ein Baum", "ein Bambus")}; {warm}"
                : $"Wächst aus einem gepflanzten Samen ({SeedName(kind)}) oder ausgraben und auf Erde neu setzen: {ripe}; {warm}";
    }
}
