using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    // Beute der Monster: 2960–2999, frei ab 2961
    public const ushort Thorn = MonsterItemsFrom;
}

/// <summary>Beute, die es nur von Monstern gibt (2960–2999), und ihre Kurztexte.</summary>
public static class MonsterItems
{
    /// <summary>Alle Gegenstände der Gruppe; die Reihenfolge ist die ihrer Symbole.</summary>
    public static readonly ushort[] Ids = [ItemIds.Thorn];

    /// <summary>Der Dorn vom Bogen: Zuschlag zum Schaden des Bogens und Schadensstufe. Etwas stärker als ein Feuersteinpfeil, bricht aber leicht (von Claude).</summary>
    public const float ThornDamage = -0.25f;
    public const int ThornLevel = 1;

    public static IEnumerable<ItemDef> Defs()
    {
        yield return new(ItemIds.Thorn, "thorn", "Langer Dorn", Modern.IconTile(ItemIds.Thorn));
    }

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id) => id switch
    {
        ItemIds.Thorn => "Der Dornspucker verschießt ihn. Was danebengeht, steckt im Boden und lässt sich aufsammeln. Jeder Bogen schießt ihn wie einen Pfeil, ganz ohne Schaft und Feder; er zerbricht aber leicht.",
        _ => "",
    };
}
