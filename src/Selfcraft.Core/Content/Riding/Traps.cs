using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Riding;

/// <summary>Die beiden Fallen für Landtiere: der Korb aus Schilf für kleine Tiere, die Kiste aus Brettern für größere.</summary>
public enum TrapKind : byte { Basket, Crate }

/// <summary>Zustand einer Falle. <see cref="Full"/> steht für alle Blöcke ab <see cref="Traps.FullFrom"/>: einer je Tier.</summary>
public enum TrapState : byte { Empty, Baited, Broken, Full }

/// <summary>
/// Tiere, die man fangen kann, und die Wahrscheinlichkeiten je Falle (Vintage Story, attributes.trappable: fangen, zerstören), wenn das Tier am Köder frisst.
/// Trifft beides nicht zu, ist nur der Köder weg.
/// </summary>
public sealed record TrapPrey(string Name, (double Catch, double Break) Basket, (double Catch, double Break) Crate)
{
    public (double Catch, double Break) In(TrapKind trap) => trap == TrapKind.Basket ? Basket : Crate;
}

/// <summary>
/// Fallen wie in Vintage Story (baskettrap, trapcrate): Man stellt sie auf, legt Futter hinein und geht. Ein Tier, das davon frisst, ist gefangen, zerlegt die
/// Falle oder nimmt nur den Köder. Die volle Falle ist ein Block, den man aufnimmt, trägt und mit Rechtsklick wieder öffnet.
/// </summary>
public static class Traps
{
    /// <summary>Je Fallenart so viele Blockkennungen: leer, beködert, kaputt und voll je Tier.</summary>
    public const int PerTrap = 50, Empty = 0, Baited = 1, Broken = 2, FullFrom = 3;

    /// <summary>Wie lange ein Tier in der Falle lebt (Spielstunden).</summary>
    public const double LiveHours = 24;

    public const int BasketStalksDrop = 6, BasketStalksSpread = 2;

    /// <summary>Wer sich fangen lässt, in der Reihenfolge der Blockkennungen: nur hinten anfügen.</summary>
    public static readonly IReadOnlyList<TrapPrey> Prey =
    [
        new("Henne", (0.5, 0.01), (0, 0)),
        new("Hahn", (0.5, 0.01), (0, 0)),
        new("Küken", (0.8, 0), (0, 0)),
        new("Hase", (0.5, 0.01), (0, 0)),
        new("Zicklein", (0.3, 0.05), (0.7, 0)),
        new("Lamm", (0.3, 0.05), (0.7, 0)),
        new("Frischling", (0.5, 0.05), (0, 0)),
        new("Welpe", (0.4, 0.05), (0, 0)),
        new("Kitz", (0, 0.2), (0.4, 0)),
        new("Hirschkalb", (0, 0.2), (0.4, 0)),
        new("Rentierkalb", (0, 0.2), (0.4, 0)),
        new("Kalb", (0, 0.2), (0.4, 0)), // Rinder gibt es dort nicht: wie das Kitz
        new("Fuchs", (0, 0.5), (0.7, 0)), // auch ausgewachsen (trappable)
        new("Fuchswelpe", (0.5, 0.1), (0, 0)),
        new("Waschbärjunges", (0.5, 0.05), (0, 0)),
        new("Hyänenwelpe", (0.5, 0.1), (0, 0)),
        new("Gazellenkitz", (0, 0.3), (0.5, 0)),
        new("Wapitikalb", (0, 0.2), (0.4, 0)),
        new("Pudu", (0, 0.2), (0.4, 0)), // die zwei kleinsten Hirsche fängt man auch ausgewachsen (trappable)
        new("Wasserreh", (0, 0.3), (0.3, 0)),
    ];

    public const int FawnOfRed = 9; // „Hirschkalb“ (vor dem Wapiti das Kalb des Reittiers)

    public static ushort Block(TrapKind trap, int state) => (ushort)(BlockIds.ContentFrom + (int)ContentId.Riding * ContentPacks.BlocksPerPack + (int)trap * PerTrap + state);

    public static ushort EmptyOf(TrapKind trap) => Block(trap, Empty);

    public static ushort FullOf(TrapKind trap, int prey) => Block(trap, FullFrom + prey);

    /// <summary>Gibt es diesen Zustand: leer, beködert und kaputt immer, voll nur für Tiere, die diese Falle fängt.</summary>
    public static bool Exists(TrapKind trap, int state) => state < FullFrom || state - FullFrom < Prey.Count && Prey[state - FullFrom].In(trap).Catch > 0;

    /// <summary>Art und Zustand, wenn der Block eine Falle ist.</summary>
    public static (TrapKind Trap, TrapState State, int Prey)? Of(ushort id)
    {
        int at = id - Block(TrapKind.Basket, Empty);
        if (at < 0 || at >= 2 * PerTrap) return null;
        var trap = (TrapKind)(at / PerTrap);
        int state = at % PerTrap;
        if (!Exists(trap, state)) return null;
        return state < FullFrom ? (trap, (TrapState)state, -1) : (trap, TrapState.Full, state - FullFrom);
    }

    public static bool Is(ushort id) => Of(id) is not null;

    public static bool IsFull(ushort id) => Of(id) is { State: TrapState.Full };

    /// <summary>Alle Zustände, die es gibt.</summary>
    public static IEnumerable<(TrapKind Trap, int State)> All =>
        from trap in new[] { TrapKind.Basket, TrapKind.Crate }
        from state in Enumerable.Range(0, FullFrom + Prey.Count)
        where Exists(trap, state)
        select (trap, state);

    /// <summary>Nummer in <see cref="Prey"/>, oder −1: Dieses Tier geht in keine Falle hinein (es kann sie nur zerlegen).</summary>
    public static int PreyOf(EntityKind kind, byte breed, byte variant) => kind switch
    {
        EntityKind.Chicken => variant switch { Chickens.Hen => 0, Chickens.Rooster => 1, _ => 2 },
        EntityKind.Hare => 3,
        EntityKind.Fox when !Livestock.IsYoung(variant) => 12,
        EntityKind.Deer when breed == Breeds.Pudu && !Livestock.IsYoung(variant) => 18,
        EntityKind.Deer when breed == Breeds.WaterDeer && !Livestock.IsYoung(variant) => 19,
        _ when !Livestock.IsYoung(variant) => -1,
        EntityKind.Goat => 4,
        EntityKind.Sheep => 5,
        EntityKind.Pig => 6,
        EntityKind.Wolf => 7,
        EntityKind.Deer => breed switch { Breeds.Moose => -1, Breeds.RedDeer => FawnOfRed, Breeds.Reindeer => 10, _ => 8 }, // Elchkälber fängt man nicht
        EntityKind.Cattle => 11,
        EntityKind.Fox => 13,
        EntityKind.Raccoon => 14,
        EntityKind.Hyena => 15,
        EntityKind.Gazelle => 16,
        EntityKind.Wapiti => 17,
        _ => -1,
    };

    /// <summary>
    /// Was passiert, wenn dieses Tier am Köder frisst: (fangen, zerstören). Null: Es geht nicht an die Falle. Ausgewachsene Tiere (außer Huhn und Hase)
    /// fängt man nicht, sie zerlegen nur die Falle.
    /// </summary>
    public static (double Catch, double Break)? Chances(EntityKind kind, byte breed, byte variant, TrapKind trap)
    {
        if (PreyOf(kind, breed, variant) is var prey and >= 0) return Prey[prey].In(trap);
        bool basket = trap == TrapKind.Basket;
        return kind switch
        {
            EntityKind.Goat when breed is Breeds.Muskox or Breeds.Takin => (0, basket ? 0.6 : 0.1), // vorläufig (Claude): so schwer wie ein Rind
            EntityKind.Goat => (0, basket ? 0.2 : 0.05),
            EntityKind.Sheep => (0, basket ? 0.5 : 0.1),
            EntityKind.Pig => (0, basket ? variant == Livestock.Male ? 0.7 : 0.6 : 0.1),
            EntityKind.Deer when Livestock.IsYoung(variant) => (0, 0), // Elchkalb
            EntityKind.Deer => breed switch
            {
                Breeds.RedDeer or Breeds.Marsh => (0, basket ? 0.6 : 0.15), // der Sumpfhirsch ist so schwer wie der Rothirsch
                Breeds.Moose => (0, basket ? 0.3 : 0.5),
                _ => (0, basket ? 0.4 : 0.05),
            },
            EntityKind.Wolf => (0, basket ? 0.7 : 0.05),
            EntityKind.Cattle => (0, basket ? 0.6 : 0.1),
            EntityKind.Bear => (0, basket ? 0.95 : 0.5),
            EntityKind.Raccoon => (0, basket ? 0.5 : 0),
            EntityKind.Hyena => (0, basket ? 0.7 : 0.1),
            EntityKind.Gazelle => (0, basket ? 0.5 : 0),
            EntityKind.Wapiti => (0, basket ? 0.6 : 0.15),
            _ => null,
        };
    }

    /// <summary>Frisst dieses Tier das als Köder?</summary>
    public static bool Eats(EntityKind kind, ushort item) => kind switch
    {
        EntityKind.Chicken => Farming.IsFeedFor(kind, item),
        EntityKind.Hare => item != ItemIds.Parsnip && ItemRegistry.Exists(item) && ItemRegistry.Get(item).Food is { Group: FoodGroup.Vegetable },
        EntityKind.Wolf or EntityKind.Fox or EntityKind.Hyena => Hunger.Eats(item),
        _ => Livestock.Eats(kind, item),
    };

    private static readonly EntityKind[] Lured =
        [EntityKind.Chicken, EntityKind.Hare, EntityKind.Goat, EntityKind.Sheep, EntityKind.Pig, EntityKind.Deer, EntityKind.Wolf, EntityKind.Cattle, EntityKind.Bear,
         EntityKind.Fox, EntityKind.Raccoon, EntityKind.Hyena, EntityKind.Gazelle, EntityKind.Wapiti];

    /// <summary>
    /// Taugt das als Köder für diese Falle? Alles, was wenigstens eines der Tiere frisst. In der Kiste rutschen Körner durch die Latten
    /// (Vintage Story: trapcrate ohne Getreide).
    /// </summary>
    public static bool IsBait(TrapKind trap, ushort item) =>
        ItemRegistry.Exists(item) && !(trap == TrapKind.Crate && ItemRegistry.Get(item).Food is { Group: FoodGroup.Grain }) && Lured.Any(k => Eats(k, item));

    /// <summary>Name eines Zustands, wie er im Inventar und beim Hinsehen steht.</summary>
    public static string Name(TrapKind trap, int state)
    {
        bool basket = trap == TrapKind.Basket;
        return state switch
        {
            Empty => basket ? "Korbfalle" : "Kastenfalle",
            Baited => basket ? "Beköderte Korbfalle" : "Beköderte Kastenfalle",
            Broken => basket ? "Zerbrochene Korbfalle" : "Zerbrochene Kastenfalle",
            _ => basket ? $"Korbfalle ({Prey[state - FullFrom].Name})" : $"Kastenfalle ({Prey[state - FullFrom].Name})",
        };
    }

    public static string Key(TrapKind trap, int state)
    {
        string name = trap == TrapKind.Basket ? "basket_trap" : "crate_trap";
        return state switch { Empty => name, Baited => name + "_baited", Broken => name + "_broken", _ => $"{name}_full_{state - FullFrom}" };
    }

    // ---------------- Rezepte ----------------

    public static IEnumerable<Recipe> Recipes(int first)
    {
        yield return new Recipe(first, new ItemStack(EmptyOf(TrapKind.Basket), 1), [BlockIds.ReedBasket, ItemIds.Stick]);
        int number = first + 1;
        foreach (var metal in new[] { Metal.Bronze, Metal.Iron, Metal.Steel }) // Kupfer ist zu weich (Vintage Story ebenso)
        {
            ushort nails = Nails.Of(metal), board = Items.Recipes.AnyBoard;
            yield return new Recipe(number++, new ItemStack(EmptyOf(TrapKind.Crate), 1), [nails, board, nails, board, board, board, nails, board, nails])
                { Shape = "###/###/###", Amounts = [1, 4, 1, 4, 4, 4, 1, 4, 1] };
        }
    }
}
