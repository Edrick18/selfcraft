using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Was brennt, was in der Brenngrube zu Keramik wird und wie Feuerstelle, Brenngrube und Meiler gebaut werden – wie in Vintage Story
/// (Vintage-Treue 1). Zeiten in Sekunden Spielzeit am Server; Brenngrube und Meiler rechnen in Spielstunden. Werte vorläufig, soweit
/// Vintage Story keine nennt.
/// </summary>
public static class FireRules
{
    // ---------------- Feuerstelle ----------------

    /// <summary>Feuerstelle bauen: erst ein Trockengras, dann so viele Feuerholz (sie liegen danach im Brennstofffeld).</summary>
    public const int FirepitWood = 4;

    /// <summary>Nach dem Ausgehen glimmt die Glut so viele Spielstunden: neuer Brennstoff fängt dann von selbst Feuer.</summary>
    public const double EmberHours = 2;

    /// <summary>Dasselbe für das, was zuletzt darin brannte: Torf glimmt länger.</summary>
    public static double EmberHoursOf(ushort fuel) => fuel == ItemIds.PeatPiece ? Peat.EmberHours : EmberHours;

    /// <summary>Anzünden: so lange die rechte Maustaste halten (Feuerstelle 3 s, auch die auf dem Meiler; Brenngrube 4 s).</summary>
    public const double IgniteSecondsFire = 3, IgniteSecondsKiln = 4;

    /// <summary>Ein Feuerbohrer zündet nur mit dieser Wahrscheinlichkeit (Vintage Story 1.21: 25 %); eine Fackel immer.</summary>
    public const double FireDrillChance = 0.25;

    /// <summary>Brenndauer als Brennstoff (Vintage Story, Wiki „Fuel“), 0 = brennt nicht.</summary>
    public static double FuelSeconds(ushort id) => id switch
    {
        ItemIds.Charcoal => 40,
        ItemIds.Coal => 84,
        ItemIds.Coke => 40,
        ItemIds.Lignite => 77,
        ItemIds.Anthracite => 196,
        _ when Trees.IsLog(id) => 60, // jede Baumart
        _ when LaidLogs.IsPeeled(id) => 60, // ohne Rinde brennt er genauso
        _ when Trees.IsPlanks(id) => 20, // jede Holzart
        _ when Boards.Is(id) => 6,
        ItemIds.Firewood => 24,
        ItemIds.PeatPiece => Peat.BurnSeconds,
        ItemIds.Stick => 8,
        ItemIds.DryGrass => 4,
        ItemIds.PlantFiber => 4,
        ItemIds.Resin => 6, // Vintage Story 1.22.7
        _ => 0,
    };

    /// <summary>Was aus dem Gegenstand auf der Feuerstelle wird, 0 = lässt sich nicht garen (siehe <see cref="Cooking.Single"/>).</summary>
    public static ushort Cooked(ushort id) => Cooking.Single(id).Output;

    /// <summary>
    /// Chance, dass ein ausgebranntes Stück Brennstoff Holzasche hinterlässt (nicht in Vintage Story; bleibt, bis der Dünger nachgebaut ist).
    /// </summary>
    public static double AshChance(double burnSeconds) => System.Math.Clamp(burnSeconds / 120, 0, 1);

    // ---------------- Brenngrube ----------------

    /// <summary>Was in der Brenngrube aus einem Stück wird, 0 = nichts. Nur ungebrannter Ton (wie in Vintage Story).</summary>
    public static ushort Fired(ushort id)
    {
        if (Metals.IsRawMold(id)) return Metals.FiredMold(id);
        return id switch
        {
            ItemIds.RawVessel => BlockIds.Vessel,
            ItemIds.RawWashPan => ItemIds.WashPan,
            ItemIds.RawCrucible => ItemIds.Crucible,
            ItemIds.RawBrick => ItemIds.Brick,
            ItemIds.RawFireBrick => ItemIds.FireBrick,
            Content.OreIds.RawRefractory0 => Content.OreIds.Refractory0, // Paket Erze: Schamottesteine der drei Stufen
            Content.OreIds.RawRefractory0 + 1 => Content.OreIds.Refractory0 + 1,
            Content.OreIds.RawRefractory0 + 2 => Content.OreIds.Refractory0 + 2,
            ItemIds.RawBowl => ItemIds.Bowl,
            ItemIds.RawCup => ItemIds.Cup,
            ItemIds.RawCookingPot => ItemIds.CookingPot,
            ItemIds.RawCrock => ItemIds.Crock,
            ItemIds.RawOilLamp => ItemIds.OilLampEmpty,
            ItemIds.RawRoofTile => ItemIds.RoofTile,
            ItemIds.RawFlowerPot => Decor.FlowerPot,
            ItemIds.RawFlowerBowl => Decor.FlowerBowl,
            _ when Content.WaterCans.Fired(id) is var can and not 0 => can, // Paket Water
            _ => Stowage.Fired(id), // Paket Chests
        };
    }

    /// <summary>Brenngrube: 10 Trockengras (je 2), 8 Stöcke (je 4), dann 4 Brennstoff (8 mit einem Vorratsgefäß), alle von einer Sorte.</summary>
    public const int KilnGrass = 10, KilnGrassStep = 2, KilnSticks = 8, KilnSticksStep = 4, KilnFuel = 4, KilnFuelLarge = 8;

    /// <summary>Taugt als Brennstoff für die Brenngrube. Anthrazit nicht: Er zündet zu schwer (Vintage Story ebenso).</summary>
    public static bool IsKilnFuel(ushort id) => id is ItemIds.Firewood or ItemIds.PeatPiece || IsCoal(id) && id != ItemIds.Anthracite;

    /// <summary>
    /// So viele Spielstunden brennt die Grube je nach Brennstoff, je heißer, desto kürzer (Vintage Story: Feuerholz 20, Torf 16, Braunkohle 14, Steinkohle 12,
    /// Holzkohle und Koks 10).
    /// </summary>
    public static double KilnHours(ushort fuel) => fuel switch
    {
        ItemIds.Charcoal or ItemIds.Coke => 10,
        ItemIds.Coal => 12,
        ItemIds.Lignite => 14,
        ItemIds.PeatPiece => Peat.KilnHours,
        _ => 20,
    };

    // ---------------- Kohlen ----------------

    /// <summary>Holzkohle, Koks und die drei Kohlen aus dem Berg.</summary>
    public static bool IsCoal(ushort id) => id is ItemIds.Charcoal or ItemIds.Coke or ItemIds.Lignite or ItemIds.Coal or ItemIds.Anthracite;

    /// <summary>Heiß genug für den Hochofen: Koks und Anthrazit.</summary>
    public static bool IsBlastFuel(ushort id) => id is ItemIds.Coke or ItemIds.Anthracite;

    /// <summary>Für den Zementationsofen: alles außer Braunkohle, die sein Eisen kaum durchwärmt.</summary>
    public static bool IsCementFuel(ushort id) => IsCoal(id) && id != ItemIds.Lignite;

    /// <summary>Für den Frischherd: Holzkohle und was der Hochofen nimmt.</summary>
    public static bool IsFineryFuel(ushort id) => id == ItemIds.Charcoal || IsBlastFuel(id);

    // ---------------- Abstellen am Boden ----------------

    /// <summary>
    /// Wie ein Ding am Boden steht: in wie vielen der vier Viertel höchstens (große Stücke belegen alles) und wie viele je Viertel.
    /// (0, 0) = lässt sich nicht abstellen.
    /// </summary>
    public static (int Spots, int PerSpot) GroundLayout(ushort id)
    {
        if (Metals.IsRawMold(id) || Metals.MoldOf(id) is not null)
            return Metals.MoldOf(id) == MoldShape.Ingot || id == Metals.RawMold(MoldShape.Ingot) ? (2, 1) : (1, 1);
        if (Cooking.IsMeal(id)) return (4, 1);
        if (SpawnItems.IsCrock(id)) return (4, 1); // Steintopf mit Pilzbrut
        if (Stowage.GroundLayout(id) is { } jug) return jug; // Paket Chests
        if (Content.WaterCans.GroundLayout(id) is { } can) return can; // Paket Water
        return id switch
        {
            ItemIds.RawVessel or ItemIds.RawFlowerBowl => (1, 1),
            ItemIds.RawBowl or ItemIds.Bowl or ItemIds.RawCup or ItemIds.Cup or ItemIds.RawCookingPot or ItemIds.CookingPot or ItemIds.RawCrucible or ItemIds.Crucible
                or ItemIds.RawWashPan or ItemIds.WashPan or ItemIds.RawOilLamp or ItemIds.OilLampEmpty or ItemIds.RawCrock or ItemIds.Crock
                or ItemIds.RawFlowerPot => (4, 1),
            _ => (0, 0),
        };
    }

    /// <summary>So viele Ziegel oder Dachziegel brennen in einer Grube; 0: Ein Haufen davon wird nicht gebrannt.</summary>
    public static int KilnBatch(ushort id) => id switch
    {
        ItemIds.RawBrick or ItemIds.RawFireBrick => 12,
        >= Content.OreIds.RawRefractory0 and <= Content.OreIds.RawRefractory0 + 2 => 12,
        ItemIds.RawRoofTile => RoofingItems.TilesPerPit,
        _ => 0,
    };

    // ---------------- Holzkohlemeiler ----------------

    /// <summary>
    /// Feuerholz je Stapel; ein voller Stapel gibt 4–8 Holzkohle. Glimmen 18 Spielstunden, 60 s zum Abdecken (Vintage Story: eine halbe
    /// Spielstunde; hier in echter Zeit, gleich wie lang der Tag eingestellt ist).
    /// </summary>
    public const int PileMax = 32, CharcoalMin = 4, CharcoalMax = 8;
    public const double CharcoalHours = 18, CoverSeconds = 60;

    /// <summary>So weit darf ein Meiler in jede Richtung reichen (Vintage Story: 11 × 11 × 11); was weiter weg liegt, bleibt Holz.</summary>
    public const int PitSize = 11;

    // ---------------- Übergreifendes Feuer (Vintage Story: Funken bis 2 Blöcke zur Seite und 3 nach oben; die übrigen Zahlen sind vorläufig) ----------------

    /// <summary>So weit fliegen Funken aus der brennenden Brenngrube, zur Seite und nach oben.</summary>
    public const int EmberSide = 2, EmberUp = 3;

    /// <summary>Chance je Spielstunde, dass ein Funke der Brenngrube etwas Brennbares ansteckt; in 20 Stunden also fast sicher.</summary>
    public const double EmbersPerHour = 0.3;

    /// <summary>So viele Blöcke weit wandert ein Brand von seinem Anfang weg, dann stirbt er. So bleibt es ein Brand und wird kein Weltbrand.</summary>
    public const int BlazeReach = 12;

    /// <summary>Höchstens so viele Flammen brennen auf einmal in der Welt.</summary>
    public const int MaxBlazes = 100;

    /// <summary>Jede Sekunde züngelt eine Flamme nach etwas Brennbarem ringsum und steckt es mit dieser Chance an: Pflanzen und Laub, Holz.</summary>
    public const double SpreadToLeaves = 0.5, SpreadToWood = 0.12;

    /// <summary>So lange brennt ein Block, bis er weg ist, und das Feuer in einem undichten Meiler.</summary>
    public const double PlantBurnSeconds = 4, LeavesBurnSeconds = 5, WoodBurnSeconds = 20, LogBurnSeconds = 30, PileBlazeSeconds = 6;

    /// <summary>Chance je Sekunde, dass Regen eine Flamme unter freiem Himmel löscht.</summary>
    public const double RainDousesBlaze = 0.3;

    /// <summary>Schaden je Sekunde in den Flammen; so nah weckt ein Brand Schlafende.</summary>
    public const float BlazeDamage = 1.5f;
    /// <summary>Schaden je Sekunde in der brennenden Feuerstelle (Vintage Story: halbe Punkte, im Mittel anderthalbmal je Sekunde; aus Wissen).</summary>
    public const float FirepitDamage = 0.75f;
    /// <summary>So hoch reicht die Glut über dem Boden: Wer höher steht (auf der Destille, im Sprung darüber), bleibt heil.</summary>
    public const double FirepitHeight = 5 / 16.0;
    public const double BlazeWakes = 10;
}
