using Selfcraft.Core.Content.Chemistry;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;

namespace Selfcraft.Core.Content.Herdbook;

/// <summary>
/// Trophäen: der Kopf eines Waschbären, einer Hyäne, einer Gazelle, eines Wapitis oder Schafs, vom Huhn der ganze Balg. Beim Ausnehmen im Schleichen kommt sie roh aus dem
/// Kadaver, im Fass mit Boraxlösung wird sie haltbar. Art, Rasse und Geschlecht stehen in <see cref="ItemStack.Extra"/>. Zahlen von Claude, vorläufig.
/// </summary>
public static class Trophies
{
    public const ushort Raw = HerdbookPack.First, Stuffed = Raw + 1;

    /// <summary>So lange zieht sie im Fass, wie ein Fisch.</summary>
    public const double Hours = TrophyIds.TaxidermyHours;

    /// <summary>Von diesen Tieren gibt es eine.</summary>
    public static readonly EntityKind[] Kinds = [EntityKind.Raccoon, EntityKind.Hyena, EntityKind.Gazelle, EntityKind.Wapiti, EntityKind.Sheep, EntityKind.Chicken];

    public static bool Is(ushort id) => id is Raw or Stuffed;

    /// <summary>Ganze Vögel stehen, von den anderen ist es Kopf und Hals.</summary>
    public static bool IsWhole(EntityKind kind) => kind == EntityKind.Chicken;

    /// <summary>Weibchen zählen ab 0 (Kennzahl gerade), Männchen eins mehr.</summary>
    public static int Mark(EntityKind kind, byte breed, bool male) => (int)kind << 6 | (breed & 31) << 1 | (male ? 1 : 0);

    public static ItemStack Stack(ushort id, EntityKind kind, byte breed, bool male) => new(id, 1, 0, Mark(kind, breed, male));

    /// <summary>Von welchem Tier sie ist; ohne gültige Angabe null.</summary>
    public static (EntityKind Kind, byte Breed, byte Variant)? Of(ItemStack s)
    {
        if (!Is(s.Id) || s.Extra <= 0 || s.Extra >> 6 > byte.MaxValue) return null;
        var kind = (EntityKind)(s.Extra >> 6);
        byte breed = (byte)(s.Extra >> 1 & 31);
        if (System.Array.IndexOf(Kinds, kind) < 0 || breed >= Breeds.Count(kind)) return null;
        bool male = (s.Extra & 1) != 0;
        return (kind, breed, kind == EntityKind.Chicken ? male ? Chickens.Rooster : Chickens.Hen : male ? Livestock.Male : Livestock.Female);
    }

    /// <summary>
    /// Nimmt man dem Kadaver eine Trophäe ab, kostet sie ein Fell (das Huhn seine Federn), und Hörner und Geweih bleiben daran. Null: Dieses Tier gibt keine her, zu jung,
    /// angefressen oder ein Hirsch ohne fertiges Geweih.
    /// </summary>
    public static List<ItemStack>? Taken(List<ItemStack> loot, EntityKind kind, byte breed, byte variant, double eaten, byte antlers)
    {
        if (System.Array.IndexOf(Kinds, kind) < 0 || eaten > 0.35 || (kind == EntityKind.Chicken ? !Chickens.IsAdult(variant) : Livestock.IsYoung(variant))) return null;
        bool male = kind == EntityKind.Chicken ? Chickens.IsMale(variant) : Livestock.IsMale(variant);
        if (kind == EntityKind.Wapiti && male && antlers != AntlerGrowth.Full) return null;
        var rest = new List<ItemStack> { Stack(Raw, kind, breed, male) };
        bool paid = false;
        foreach (var s in loot)
        {
            if (AntlerGrowth.Is(s.Id) || s.Id == ItemIds.HornPlates) continue;
            if (paid || s.Id != (IsWhole(kind) ? ItemIds.Feather : ItemIds.Hide)) rest.Add(s);
            else
            {
                paid = true;
                if (!IsWhole(kind) && s.Count > 1) rest.Add(s.WithCount(s.Count - 1));
            }
        }
        return rest;
    }

    public static IEnumerable<Barrels.Recipe> BarrelRecipes() => [new(ChemistryItems.BoraxLiquid, Raw, 1, 0, Stuffed, 1, Hours: Hours)];
}
