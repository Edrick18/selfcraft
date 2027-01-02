using System.Collections.Generic;

namespace Selfcraft.Core.Items
{
    /// <summary>Gegenstände des Pakets Clothing (21800–21999), Baulisten items.md 3.1, 3.2, 4.1–4.4.</summary>
    public static partial class ItemIds
    {
        public const ushort
            LeatherGloves = 21800, FurMittens = 21801,                                  // Hände
            Parka = 21802,                                                               // Überzieher
            LinenCape = 21803, Poncho = 21804, FurWrap = 21805,                          // Schulter
            FaceCloth = 21806, SnowMask = 21807,                                         // Gesicht
            BrownBearPelt = 21808, BlackBearPelt = 21809, PolarBearPelt = 21810,         // Pelze vom Zerlegen
            BrownBearPiece = 21811, BlackBearPiece = 21812, PolarBearPiece = 21813,      // zugeschnittene Fellstücke
            ClothingParts = 21820;                                                       // Rüstungsteile: Holz, Behelf, Bärenfell (ArmorParts)
    }

    /// <summary>
    /// Kleidung und ihr Zustand wie in Vintage Story: die vier neuen Felder (Hände, Mantel, Schulter, Gesicht), Wärme, die mit dem Zustand
    /// nachlässt, Verschleiß beim Tragen und Flicken mit Nähzeug.
    /// </summary>
    public static class Garments
    {
        /// <summary>Die neuen Felder hinter der Stirnlampe.</summary>
        public const int HandsSlot = 8, CoatSlot = 9, ShoulderSlot = 10, FaceSlot = 11;

        /// <summary>So viele Spielstunden Tragen nutzen ein Stück ganz ab (Vintage Story).</summary>
        public const double WearHours = 1296;

        /// <summary>So viel vom Zustand gibt das Nähzeug zurück (Vintage Story, clothingRepairStrength); es ist danach verbraucht.</summary>
        public const double MendShare = 0.75;

        /// <summary>Womit man flickt und wie viel ein Stück davon zurückgibt (Vintage Story): Nähzeug 75 %, Leinen 50 %, Flachszwirn 10 %.</summary>
        public static double MendStrength(ushort item) => item switch
        {
            ItemIds.SewingKit => MendShare,
            ItemIds.Linen => 0.5,
            ItemIds.Cordage => 0.1,
            _ => 0,
        };

        /// <summary>
        /// Kälte- und Hitzewert der neuen Stücke in °C: so viel Kälte hält ein Stück ab, so viel Hitze. Beide stehen auch in
        /// <see cref="ArmorInfo.Warmth"/> und <see cref="ArmorInfo.Cooling"/>, daraus rechnet das Spiel.
        /// </summary>
        public static readonly IReadOnlyDictionary<ushort, (float Cold, float Heat)> Insulation = new Dictionary<ushort, (float, float)>
        {
            [ItemIds.LeatherGloves] = (1.5f, 0),
            [ItemIds.FurMittens] = (3, 0),
            [ItemIds.Parka] = (18, 0),
            [ItemIds.LinenCape] = (3, 3),
            [ItemIds.Poncho] = (3, 5),
            [ItemIds.FurWrap] = (7, 0),
            [ItemIds.FaceCloth] = (1, 2),
            [ItemIds.SnowMask] = (2, 0),
        };

        /// <summary>So viel Hitze dieses Stück noch abhält, mit seinem Zustand; 0 für alles ohne Hitzewert.</summary>
        public static float HeatOf(ItemStack s) => ItemRegistry.Armor(s.Id) is { } a ? a.Cooling * WarmthShare(s) : 0;

        /// <summary>Das neue Feld eines Kleidungsstücks, oder null, wenn es in einem der vier alten liegt.</summary>
        public static int? NewSlot(ushort id) => id switch
        {
            ItemIds.LeatherGloves or ItemIds.FurMittens => HandsSlot,
            ItemIds.FurCoat or ItemIds.Parka => CoatSlot,
            ItemIds.GrassCape or ItemIds.LinenCape or ItemIds.Poncho or ItemIds.FurWrap => ShoulderSlot,
            Content.Explore.ExploreIds.Glider or Content.DyeingIds.Parachute => ShoulderSlot, // der Gleitschirm wird auf der Schulter getragen
            ItemIds.FaceCloth or ItemIds.SnowMask => FaceSlot,
            _ when Content.TravelIds.IsGear(id) => Content.TravelIds.FeetSlot, // Schlittschuhe und Ski
            _ when Content.Wardrobe.Info(id) is { } garb => garb.Slot, // die Garderobe, alle Felder
            _ => Content.DecoJewels.Slot(id), // Schmuck (Paket Deco): Hals, Handgelenk, Kopf
        };

        /// <summary>Ist das ein Kleidungsstück (es wärmt, nutzt sich ab und wird geflickt)? Rüstung und ihre Teile gehören nicht dazu.</summary>
        public static bool Is(ushort id) => ItemRegistry.Armor(id) is { Protection: 0, Warmth: > 0 };

        /// <summary>Wie gut ein Stück noch ist: 1 neu, 0 verschlissen.</summary>
        public static double Condition(ItemStack s)
        {
            if (ItemRegistry.Armor(s.Id) is not { Durability: > 0 } a) return 1;
            return System.Math.Clamp(1 - s.Data / (double)a.Durability, 0, 1);
        }

        /// <summary>So viel seiner Wärme gibt ein Stück noch: bis zur Hälfte abgenutzt alles, dann immer weniger (Vintage Story).</summary>
        public static float WarmthShare(ItemStack s) => (float)System.Math.Clamp(Condition(s) * 2, 0, 1);

        /// <summary>Die Wärme dieses Stücks, mit seinem Zustand.</summary>
        public static float WarmthOf(ItemStack s) => ItemRegistry.Armor(s.Id) is { } a ? a.Warmth * WarmthShare(s) : 0;

        /// <summary>Verschleiß: Kleidung zerfällt nicht, sie wird nur fadenscheinig (und lässt sich flicken).</summary>
        public static ItemStack Worn(ItemStack s, int points) =>
            ItemRegistry.Armor(s.Id) is { Durability: > 1 } a ? s with { Data = System.Math.Min(a.Durability - 1, s.Data + points) } : s;

        /// <summary>So viele Punkte Verschleiß kostet eine Stunde Tragen (als Bruch).</summary>
        public static double PointsPerHour(ItemStack s) => ItemRegistry.Armor(s.Id) is { } a ? a.Durability / WearHours : 0;

        /// <summary>Kann man daran etwas flicken?</summary>
        public static bool Mendable(ItemStack s) => !s.IsEmpty && s.Count == 1 && Is(s.Id) && s.Data > 0;

        /// <summary>Das Stück nach einmal Flicken.</summary>
        public static ItemStack Mended(ItemStack s, double share = MendShare) => ItemRegistry.Armor(s.Id) is { } a
            ? s with { Data = System.Math.Max(0, s.Data - (int)System.Math.Ceiling(a.Durability * share)) }
            : s;

        /// <summary>Wie ein Stück aussieht: die Stufen aus Vintage Story in eigenen Worten.</summary>
        public static string ConditionName(ItemStack s) => Condition(s) switch
        {
            > 0.75 => "gut erhalten",
            > 0.5 => "getragen",
            > 0.25 => "abgewetzt",
            > 0.05 => "zerschlissen",
            _ => "in Fetzen",
        };
    }
}
