namespace Selfcraft.Core.Content;

/// <summary>
/// Kennungen der Gruppe „Zweite Ausführungen“ (docs/BEREICHE.md: Blöcke 51500–51699, Gegenstände 29880–29939, Rezepte 54600–54799). Sie hängt am Paket
/// Epochs: Für Strom und Moderne gibt es damit von Bett, Schlafsack, Heilmittel, Rüstung, Boot und Nahkampfwaffe eine zweite Ausführung, dazu Dinge aus
/// Nickel, Kupfernickel, Elektrum, Molybdochalkos, Smaragd, Peridot und Ilmenit. Die Zahlen stecken in Spielständen: nie umnummerieren.
/// </summary>
public static class LateIds
{
    public const ushort First = 51500, End = 51700, FirstItem = 29880, EndItem = 29940;
    public const int FirstRecipe = 54600, Recipes = 200;

    // ---------------- Blöcke ----------------

    /// <summary>Massagebett (Strom): Richtung, an (+4), Kopfteil (+8).</summary>
    public const ushort MassageBed = First;

    /// <summary>Schlafkapsel (Moderne): Richtung, an (+4), Kopfteil (+8), Haube zu (+16).</summary>
    public const ushort Capsule = First + 16;

    /// <summary>Luftmatratze (Strom) und Biwakzelt (Moderne): Richtung, Kopfteil (+4).</summary>
    public const ushort AirMattress = First + 48, BivouacTent = First + 56;

    /// <summary>Leuchtpilz unter Glas.</summary>
    public const ushort ShroomLantern = First + 64;

    /// <summary>Leuchtfarbe, je Fläche eine Kennung; die Reihenfolge ist die der angeklickten Seite (+X, −X, oben, unten, +Z, −Z).</summary>
    public const ushort GlowPaint = First + 65;

    /// <summary>Gedeck aus Kupfernickel, vier Richtungen.</summary>
    public const ushort Cutlery = First + 72;

    public const ushort Goblet = First + 76, Candlestick = First + 77, CandlestickLit = Candlestick + 1, Vase = First + 79;

    // ---------------- Gegenstände ----------------

    /// <summary>Taucheranzug (Strom) und Titanrüstung (Moderne): je acht Stellen in der Reihenfolge des Baukastens (<c>ArmorParts</c>).</summary>
    public const ushort DivingSuit = FirstItem, TitanArmor = FirstItem + 8;

    public const int ArmorCount = 16;

    /// <summary>Elektroschlagstock und Machete (Strom), Klappspaten und Titanbeil (Moderne).</summary>
    public const ushort StunBaton = FirstItem + 16, FoldingSpade = FirstItem + 17, Machete = FirstItem + 18, TitanAxe = FirstItem + 19;

    /// <summary>Infusion (Strom) und Autoinjektor (Moderne).</summary>
    public const ushort Infusion = FirstItem + 20, Injector = FirstItem + 21;

    /// <summary>Schlauchboot (Strom) und Luftkissenboot (Moderne).</summary>
    public const ushort RubberBoat = FirstItem + 22, Hovercraft = FirstItem + 23;

    public const ushort TitanWhite = FirstItem + 24, TitanSponge = FirstItem + 25, TitanSheet = FirstItem + 26, NickelSteel = FirstItem + 27;

    /// <summary>Armbanduhr, Smaragdarmreif, Peridotkette, Elektrumdiadem (<see cref="LateJewels"/>).</summary>
    public const ushort Jewels = FirstItem + 28;

    public const int JewelCount = 4;

    public const ushort DriedJelly = FirstItem + 34, Bearing = FirstItem + 35, Fitting = FirstItem + 36;

    // ---------------- Fragen ----------------

    /// <summary>Kleines, das aufrecht auf der Faust steht statt in ihr zu stecken: Matratze, Zelt, Leuchte, Farbtopf, Gedeck, Pokal, Leuchter, Vase, auch der Leuchtpilz.</summary>
    public static bool StandsOnHand(ushort id) => id is >= AirMattress and <= Vase || id == World.BlockIds.GlowShroom;

    public static bool Is(ushort id) => id is >= First and < End;

    public static bool IsCutlery(ushort id) => id is >= Cutlery and < Goblet;

    public static bool IsItem(ushort id) => id is >= FirstItem and < EndItem;

    /// <summary>Nahkampfwaffen dieser Gruppe.</summary>
    public static bool IsWeapon(ushort id) => id is >= StunBaton and <= TitanAxe;

    /// <summary>Geräte mit Akku.</summary>
    public static bool IsPowered(ushort id) => id == StunBaton;

    public static bool IsArmor(ushort id) => id is >= DivingSuit and < DivingSuit + ArmorCount;

    public static bool IsJewel(ushort id) => id is >= Jewels and < Jewels + JewelCount;

    /// <summary>Für welche Zeit ein Stück steht (<see cref="Players.PlayerRecord"/>); null, wenn es sie nicht belegt, etwa Geschirr und Schmuck.</summary>
    public static Items.Epoch? EpochOf(ushort id) => id switch
    {
        >= MassageBed and < Capsule or >= AirMattress and < BivouacTent or StunBaton or Machete or Infusion or RubberBoat => Items.Epoch.Electric,
        >= Capsule and < AirMattress or >= BivouacTent and < ShroomLantern or FoldingSpade or TitanAxe or Injector or Hovercraft or TitanSheet => Items.Epoch.Modern,
        >= DivingSuit and < TitanArmor => Items.Epoch.Electric,
        >= TitanArmor and < TitanArmor + 8 => Items.Epoch.Modern,
        _ => null,
    };

    public static bool IsPaint(ushort id) => id is >= GlowPaint and < GlowPaint + 6;
}
