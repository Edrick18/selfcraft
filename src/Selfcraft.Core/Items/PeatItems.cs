using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    /// <summary>Gegenstände des Torfs (3360–3371, im freien Bereich der Gruppe Gestein).</summary>
    public const ushort PeatItemsFrom = ModernItemsFrom + 26 * ModernGroupItems;

    /// <summary>Torfstück: ein gestochener Ziegel aus Torf, Brennstoff.</summary>
    public const ushort PeatPiece = PeatItemsFrom;
}

/// <summary>Torf (<see cref="Peat"/>): Gegenstände (3360–3371) und Kurztexte. Rezepte hat er keine, man sticht ihn.</summary>
public static class PeatItems
{
    /// <summary>Alle Gegenstände der Gruppe, die keine Blöcke sind. Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Ids = [ItemIds.PeatPiece];

    public static IEnumerable<ItemDef> Defs() =>
    [
        new(ItemIds.PeatPiece, "peat_piece", "Torfstück", Modern.IconTile(ItemIds.PeatPiece)),
    ];

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id) => id == ItemIds.PeatPiece
        ? $"Torf stechen: dunkelbraune, faserige Lager in feuchten, kühlen bis milden Gegenden, gern in Senken und am Sumpf ({Peat.PiecesPerBlock - Peat.PiecesSpread:0} bis {Peat.PiecesPerBlock + Peat.PiecesSpread:0} "
          + $"Stücke je Block, mit der Schaufel am schnellsten). Brennt heißer als Feuerholz ({Peat.BurnTemperature:0} °C) und raucht stärker, seine Glut hält länger"
        : "";
}
