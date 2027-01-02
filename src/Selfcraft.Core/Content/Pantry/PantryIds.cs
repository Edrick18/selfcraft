using Selfcraft.Core.Audio;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Was in der Küche steht. Nur hinten anfügen: Die Reihenfolge steckt in den Kennungen (je vier Richtungen).</summary>
public enum PantryGear : byte
{
    Kettle, RoastPan, Drum, DrumLit, Jug, Moka, Brewer, BrewerOn, FermentBox, Cauldron, BarMold, BarMoldFull, PralineMold, PralineMoldFull, LoafMold, LoafMoldFull, VinegarCrock,
}

/// <summary>Wilde und gesetzte Pflanzen des Pakets, die der Server selbst wachsen lässt. Die Zuckerrübe ist eine Feldfrucht (<see cref="Items.Farming.SugarBeet"/>).</summary>
public enum PantryPlant : byte { Coffee, Cane, Cocoa }

/// <summary>
/// Kennungen des Pakets Pantry (39, docs/BEREICHE.md: Blöcke 56500–56749, Gegenstände 27000–27149, Rezepte 56100–56299, Behälterart 242) und die Fragen an sie.
/// Sie stecken in Spielständen: nie umnummerieren.
/// </summary>
public static class PantryIds
{
    public const ushort First = 56500, End = 56750, FirstItem = 27000, EndItem = 27150;
    public const int FirstRecipe = 56100, RecipeCount = 200, FirstProbe = 12200;

    public const ContainerKind Kind = (ContainerKind)242;

    // ---------------- Pflanzen ----------------

    /// <summary>Kaffeestrauch: Keimling, jung, Strauch, Blüte, grüne, reife Kirschen.</summary>
    public const int CoffeeStages = 6;
    public const ushort Coffee = First, CoffeeRipe = Coffee + 5;

    /// <summary>Zuckerrohr: Schoss, jung, Halm, grüner Schopf, reife Fahne, Stoppel.</summary>
    public const int CaneForms = 6;
    public const ushort Cane = First + 10, CaneYoung = Cane + 1, CaneStem = Cane + 2, CaneTop = Cane + 3, CanePlume = Cane + 4, CaneStubble = Cane + 5;

    /// <summary>Kakaobaum: Keimling, Setzling, Stamm (kahl, Blüte, grüne, reife Schoten), Laub.</summary>
    public const int CocoaForms = 7;
    public const ushort Cocoa = First + 20, CocoaSapling = Cocoa + 1, CocoaTrunk = Cocoa + 2, CocoaRipe = Cocoa + 5, CocoaLeaves = Cocoa + 6;

    /// <summary>Zuckerrübe auf dem Acker.</summary>
    public const int BeetStages = 6;
    public const ushort Beet = First + 30;

    // ---------------- Geräte ----------------

    public const ushort Gear = First + 40;
    public const int Gears = (int)PantryGear.VinegarCrock + 1;
    public const ushort GearEnd = Gear + Gears * 4;

    public static ushort Make(PantryGear gear, int facing = 0) => (ushort)(Gear + (int)gear * 4 + (facing & 3));

    public const ushort Kettle = Gear, RoastPan = Gear + 4, Drum = Gear + 8, Jug = Gear + 16, Moka = Gear + 20, Brewer = Gear + 24, FermentBox = Gear + 32, Cauldron = Gear + 36,
        BarMold = Gear + 40, PralineMold = Gear + 48, LoafMold = Gear + 56, VinegarCrock = Gear + 64;

    // ---------------- Gegenstände ----------------

    public const ushort Cherries = FirstItem, WashedBeans = FirstItem + 1, GreenCoffee = FirstItem + 2, RoastLight = FirstItem + 3, RoastMedium = FirstItem + 4, RoastDark = FirstItem + 5,
        Burnt = FirstItem + 6, GroundLight = FirstItem + 7, GroundMedium = FirstItem + 8, GroundDark = FirstItem + 9, Grounds = FirstItem + 10;

    /// <summary>Becher, in der Reihenfolge von <see cref="PantryRules.Cups"/>.</summary>
    public const ushort CupMild = FirstItem + 11, CupCoffee = FirstItem + 12, CupStrong = FirstItem + 13, CupEspresso = FirstItem + 14, CupMilk = FirstItem + 15, CupChocolate = FirstItem + 16;
    public const int CupKinds = 6;

    public const ushort Pod = FirstItem + 20, Fermented = FirstItem + 22, CocoaBeans = FirstItem + 23, RoastedCocoa = FirstItem + 24, CocoaMass = FirstItem + 26, BarDark = FirstItem + 27,
        BarMilk = FirstItem + 28, PralineNut = FirstItem + 29, PralineFruit = FirstItem + 30, PralineCaramel = FirstItem + 31, PralinePlain = FirstItem + 32, MoltenDark = FirstItem + 33,
        MoltenMilk = FirstItem + 34;

    public const ushort CaneStalk = FirstItem + 40, SugarBeet = FirstItem + 41, BeetSeeds = FirstItem + 42, BucketSap = FirstItem + 43, SapLiquid = FirstItem + 44, BucketSyrup = FirstItem + 45,
        SyrupLiquid = FirstItem + 46, Sugar = FirstItem + 47, SugarLoaf = FirstItem + 48, BucketMolasses = FirstItem + 49, MolassesLiquid = FirstItem + 50, Caramels = FirstItem + 51,
        HerbCandy = FirstItem + 52, FruitCandy = FirstItem + 53, CandiedFruit = FirstItem + 54;

    public const ushort BucketVinegar = FirstItem + 60, VinegarLiquid = FirstItem + 61, VinegarPickles = FirstItem + 62, Salad = FirstItem + 63, LastItem = Salad;

    // ---------------- Fragen ----------------

    public static bool Is(ushort id) => id is >= First and < End;
    public static bool IsItem(ushort id) => id is >= FirstItem and < EndItem;

    public static bool IsCoffee(ushort id) => id is >= Coffee and < Coffee + CoffeeStages;
    public static bool IsCane(ushort id) => id is >= Cane and < Cane + CaneForms;
    public static bool IsCocoa(ushort id) => id is >= Cocoa and < Cocoa + CocoaForms;
    public static bool IsCocoaTrunk(ushort id) => id is >= CocoaTrunk and <= CocoaRipe;
    public static bool IsBeet(ushort id) => id is >= Beet and < Beet + BeetStages;

    /// <summary>Kaffee, Zuckerrohr und Kakao: Sie wachsen nach <see cref="PantryPlants"/>.</summary>
    public static bool IsPlant(ushort id) => IsCoffee(id) || IsCane(id) || IsCocoa(id);

    public static PantryPlant? PlantOf(ushort id) => IsCoffee(id) ? PantryPlant.Coffee : IsCane(id) ? PantryPlant.Cane : IsCocoa(id) ? PantryPlant.Cocoa : null;

    public static bool IsGear(ushort id) => id is >= Gear and < GearEnd;
    public static PantryGear GearOf(ushort id) => (PantryGear)((id - Gear) / 4);
    public static bool Is(ushort id, PantryGear gear) => IsGear(id) && GearOf(id) == gear;
    public static int Facing(ushort id) => IsGear(id) ? id - Gear & 3 : 0;
    public static ushort FacingBase(ushort id) => IsGear(id) ? (ushort)(id - Facing(id)) : (ushort)0;

    public static bool IsDrum(ushort id) => IsGear(id) && GearOf(id) is PantryGear.Drum or PantryGear.DrumLit;
    public static bool IsBrewer(ushort id) => IsGear(id) && GearOf(id) is PantryGear.Brewer or PantryGear.BrewerOn;
    public static bool IsMold(ushort id) => IsGear(id) && GearOf(id) is >= PantryGear.BarMold and <= PantryGear.LoafMoldFull;
    public static bool IsFullMold(ushort id) => IsMold(id) && GearOf(id) is PantryGear.BarMoldFull or PantryGear.PralineMoldFull or PantryGear.LoafMoldFull;

    /// <summary>Dieselbe Form in derselben Richtung, gefüllt oder leer.</summary>
    public static ushort MoldWith(ushort id, bool full) => IsFullMold(id) == full ? id : (ushort)(id + (full ? 4 : -4));

    /// <summary>Steht über einer Feuerstelle auf einem Dreibein, auf Herd, Tisch und Boden flach.</summary>
    public static bool IsCooker(ushort id) => IsGear(id) && GearOf(id) is PantryGear.Kettle or PantryGear.RoastPan or PantryGear.Moka or PantryGear.Cauldron;

    /// <summary>Kommt samt Inhalt in die Hand und wieder auf den Tisch (<see cref="PantryRules.Inside"/>).</summary>
    public static bool IsPortable(ushort id) => IsGear(id) && GearOf(id) is PantryGear.Kettle or PantryGear.Jug or PantryGear.Moka || IsFullMold(id);

    /// <summary>Das Gedeck mit Kaffeekanne und drei Tassen aus dem Paket House: Es war Zierde, jetzt trinkt man daraus.</summary>
    public static bool IsCupSet(ushort id) => HouseIds.Is(id) && HouseIds.PartOf(id) == HousePart.Crockery && HouseIds.Of(id).Style == 2;

    /// <summary>Form nach dem Block darunter (<see cref="PantryShapes.Mask"/>).</summary>
    public static bool Joins(ushort id) => IsCooker(id);

    /// <summary>Der Gegenstand zu einem Block. Kaffee und Kakao haben keinen eigenen: Man steckt Kirsche und Frucht in den Boden, beim Zuckerrohr ein Stück Halm.</summary>
    public static ushort ItemOf(ushort id) =>
        IsDrum(id) ? Drum : IsBrewer(id) ? Brewer : IsGear(id) ? FacingBase(id) : IsCoffee(id) ? Coffee : IsCane(id) ? Cane : IsCocoa(id) ? Cocoa : IsBeet(id) ? Beet : id;

    /// <summary>Welche Seite im Lexikon dazu gehört: bei Pflanzen ihre Frucht, bei einer gefüllten Form die leere.</summary>
    public static ushort PageOf(ushort id) =>
        IsCoffee(id) ? Cherries : IsCane(id) ? CaneStalk : IsCocoa(id) ? Pod : IsBeet(id) ? SugarBeet : IsFullMold(id) ? FacingBase(MoldWith(id, false)) : ItemOf(id);

    public static ContainerKind KindOf(ushort id) => IsGear(id) || IsCupSet(id) ? Kind : ContainerKind.None;

    public static bool IsCup(ushort id) => id is >= CupMild and < CupMild + CupKinds;
    public static bool IsGround(ushort id) => id is >= GroundLight and <= GroundDark;
    public static bool IsPraline(ushort id) => id is >= PralineNut and <= PralinePlain;

    public static SoundGround GroundOf(ushort id) =>
        IsPlant(id) || IsBeet(id) ? id is >= CocoaTrunk and <= CocoaRipe ? SoundGround.Wood : SoundGround.Leaves
        : GearOf(id) switch
        {
            PantryGear.FermentBox => SoundGround.Wood, PantryGear.Jug or PantryGear.VinegarCrock or PantryGear.LoafMold or PantryGear.LoafMoldFull => SoundGround.Stone, _ => SoundGround.Metal,
        };
}
