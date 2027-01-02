using Selfcraft.Core.Items;

namespace Selfcraft.Core.Content;

/// <summary>
/// Kennungen der Gruppe „Ausführungen“ (docs/BEREICHE.md: Blöcke 61100–61499, Gegenstände 28650–28799, Rezepte 55500–55699). Sie hängt am Paket Epochs und
/// füllt die Lücken aus docs/VARIANTEN.md: In jeder Epoche gibt es von dem, was man täglich benutzt, mehrere Ausführungen, die sich im Gebrauch
/// unterscheiden. Die Zahlen stecken in Spielständen: nie umnummerieren.
/// </summary>
public static class VariantIds
{
    public const ushort First = 61100, End = 61196, FirstItem = 28650, EndItem = 28800;
    public const int FirstRecipe = 55500, Recipes = 200;

    // ---------------- Gegenstände ----------------

    /// <summary>Kupfertopf, Gusseisentopf, Schnellkochtopf: leer. Gefüllt ist es die gewöhnliche Mahlzeit, die den Topf im Farbfeld trägt (<see cref="Cookware"/>).</summary>
    public const ushort CopperPot = FirstItem, IronPot = FirstItem + 1, PressurePot = FirstItem + 2;

    /// <summary>Tragekiepe, Botentasche, Reisetasche, Werkzeugtasche (<see cref="Bags.More"/>).</summary>
    public const ushort PackBasket = FirstItem + 4, CourierBag = FirstItem + 5, TravelBag = FirstItem + 6, ToolBag = FirstItem + 7;

    public const int BagCount = 4;

    /// <summary>Kupferkanne, Blechkanne, Drucksprüher: je leer und gefüllt (<see cref="WaterCans"/>).</summary>
    public const ushort CopperCan = FirstItem + 10, CopperCanFull = FirstItem + 11, TinCan = FirstItem + 12, TinCanFull = FirstItem + 13, Sprayer = FirstItem + 14, SprayerFull = FirstItem + 15;

    /// <summary>Stipprute, Haspelrute, Elektrorute, Karbonrute (<c>Angling.Rods</c>).</summary>
    public const ushort PoleRod = FirstItem + 20, WinchRod = FirstItem + 21, PowerRod = FirstItem + 22, CarbonRod = FirstItem + 23;

    // ---------------- Blöcke (je vier Richtungen) ----------------

    public const ushort Amphora = First, BoundChest = First + 4, DrawerCabinet = First + 8, Locker = First + 12;

    /// <summary>Kohlebecken: vier kalte, vier brennende (<c>Stoves.Hearths</c>).</summary>
    public const ushort Brazier = First + 16;

    /// <summary>Heizlüfter: vier Richtungen, an (+4).</summary>
    public const ushort FanHeater = First + 24;

    public const ushort FoldingStool = First + 32, RockingChair = First + 36, BarStool = First + 40, BeanBag = First + 44, TripodTable = First + 48, GlassTable = First + 52;

    /// <summary>Schwengelpumpe: vier Richtungen, beim Pumpen (+4).</summary>
    public const ushort HandPump = First + 56;

    public const ushort Thermometer = First + 64, WeatherVane = First + 68;

    /// <summary>Die vier Taschen, wie sie am Boden stehen, je vier Richtungen.</summary>
    public const ushort StandingBags = First + 80;

    /// <summary>Hinter der letzten vergebenen Kennung.</summary>
    public const ushort Used = StandingBags + 4 * BagCount;

    // ---------------- Fragen ----------------

    public static bool Is(ushort id) => id is >= First and < End; // dahinter stehen die Blöcke der Pakete Games und Music

    public static bool IsItem(ushort id) => id is >= FirstItem and < EndItem;

    public static bool IsPot(ushort id) => id is >= CopperPot and <= PressurePot;

    public static bool IsBag(ushort id) => id is >= PackBasket and < PackBasket + BagCount;

    public static bool IsStandingBag(ushort id) => id is >= StandingBags and < Used;

    public static bool IsCan(ushort id) => id is >= CopperCan and <= SprayerFull;

    public static bool IsRod(ushort id) => id is >= PoleRod and <= CarbonRod;

    public static bool IsBrazier(ushort id) => id is >= Brazier and < FanHeater;

    public static bool IsFanHeater(ushort id) => id is >= FanHeater and < FoldingStool;

    public static bool IsPump(ushort id) => id is >= HandPump and < Thermometer;

    public static bool IsThermometer(ushort id) => id is >= Thermometer and < WeatherVane;

    public static bool IsVane(ushort id) => id is >= WeatherVane and < WeatherVane + 4;

    public static bool IsTable(ushort id) => id is >= TripodTable and < HandPump;

    /// <summary>Alle Blöcke der Gruppe, die man setzt, in der Reihenfolge ihrer Kennungen.</summary>
    public static readonly ushort[] Blocks =
    [
        Amphora, BoundChest, DrawerCabinet, Locker, Brazier, FanHeater, FoldingStool, RockingChair, BarStool, BeanBag, TripodTable, GlassTable, HandPump, Thermometer, WeatherVane,
    ];

    /// <summary>Was aufrecht auf der Faust steht, statt in ihr zu stecken.</summary>
    public static bool StandsOnHand(ushort id) => Is(id) && !IsStandingBag(id) || IsPot(id);

    /// <summary>Für welche Zeit ein Stück steht (<see cref="Players.PlayerRecord"/>).</summary>
    public static Epoch? EpochOf(ushort id) => IsItem(id)
        ? id switch
        {
            CopperPot or CopperCan or CopperCanFull => Epoch.Copper,
            PackBasket or PoleRod => Epoch.Bronze,
            IronPot or CourierBag or WinchRod => Epoch.Iron,
            TinCan or TinCanFull => Epoch.Industry,
            TravelBag or ToolBag or PowerRod => Epoch.Electric,
            PressurePot or Sprayer or SprayerFull or CarbonRod => Epoch.Modern,
            _ => null,
        }
        : !Is(id) ? null : id switch
        {
            < BoundChest or >= Brazier and < FanHeater or >= FoldingStool and < RockingChair or >= TripodTable and < GlassTable => Epoch.Bronze,
            < DrawerCabinet or >= WeatherVane and < StandingBags => Epoch.Iron,
            < Locker or >= RockingChair and < BarStool or >= Thermometer and < WeatherVane => Epoch.Mechanics,
            < Brazier or >= HandPump and < Thermometer => Epoch.Industry,
            >= FanHeater and < FoldingStool or >= BarStool and < BeanBag => Epoch.Electric,
            >= BeanBag and < TripodTable or >= GlassTable and < HandPump => Epoch.Modern,
            _ => null,
        };
}
