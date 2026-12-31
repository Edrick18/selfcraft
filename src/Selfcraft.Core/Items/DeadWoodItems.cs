using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Trockenes Feuerholz aus abgestorbenen Bäumen (<see cref="DeadWood"/>). Gegenstände 29600–29609, Rezepte 53600–53699.</summary>
public static class DeadWoodItems
{
    public const ushort First = 29600, End = 29610;

    /// <summary>Vintage Story „agedfirewood“: brennt wie Feuerholz (700 °C, 24 Sekunden) und stapelt wie dieses.</summary>
    public const ushort DryFirewood = First;

    public const int FirstRecipe = 53600;

    /// <summary>Vintage Story: Ein gealterter Stamm gibt vier Scheite und brennt selbst 40 Sekunden bei 700 °C.</summary>
    public const int FirewoodPerLog = 4;

    public const double LogSeconds = 40, LogTemperature = 700;

    public static bool Is(ushort id) => id is >= First and < End;

    /// <summary>Feuerholz jeder Art: frisch gespalten oder aus trockenem Holz. Gebrannt und gestapelt ist es dasselbe.</summary>
    public static bool IsFirewood(ushort id) => id is ItemIds.Firewood or DryFirewood;

    public static IEnumerable<ItemDef> Defs() => [new(DryFirewood, "dry_firewood", "Trockenes Feuerholz", DeadWood.Tile(DeadWood.TileDryWood))];

    public static string? Help(ushort id) => id switch
    {
        DryFirewood => "Einen trockenen Stamm hinlegen und mit dem Beil spalten, oder einen verwitterten Stumpf abbauen",
        DeadWood.DryLog => "Einen abgestorbenen Baum mit dem Beil fällen: Sie stehen im Sumpf, an der Baumgrenze und vereinzelt im Wald. Auch liegende Stämme ohne Rinde geben ihn",
        _ => null,
    };

    public static string? UsesOf(ushort id) => id switch
    {
        DryFirewood => "Brennt wie Feuerholz: in Feuerstelle, Brenngrube, Ofen und Räucherpfanne, gestapelt im Meiler",
        DeadWood.DryLog => $"Mit dem Beil gibt er {FirewoodPerLog} trockenes Feuerholz, mit der Säge alte Bretter",
        _ => null,
    };
}
