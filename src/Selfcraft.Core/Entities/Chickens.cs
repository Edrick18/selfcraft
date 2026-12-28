namespace Selfcraft.Core.Entities;

/// <summary>
/// Hühner wie in Vintage Story (entities/animal/bird/chicken-*.json, AiTaskSeekBlockAndLay, BlockEntityHenBox):
/// Hennen fressen Körner vom Boden oder aus dem Futtertrog und legen mit genug Futter Eier ins Legenest, ohne Nest manchmal auf
/// den Boden. Ist ein Hahn in der Nähe, ist das Ei befruchtet. Ein volles Nest brütet eine Henne aus: Nach fünf Tagen, in denen
/// sie darauf sitzt, schlüpfen Küken, eine Generation weiter als die Mutter. Küken werden zu Junghennen (9 von 10) oder
/// Junghähnen und dann erwachsen. Wilde Hühner sind Generation 0 und scheu; aus dem Nest geschlüpfte nicht mehr.
/// Füttern aus der Hand gibt es nicht.
/// </summary>
public static class Chickens
{
    public const byte Hen = 0, Rooster = 1, Chick = 2, HenPoult = 3, RoosterPoult = 4;

    public static bool IsAdult(byte variant) => variant is Hen or Rooster;
    public static bool IsMale(byte variant) => variant is Rooster or RoosterPoult;

    public static string Name(byte variant) => variant switch
    {
        Rooster => "Hahn",
        Chick => "Küken",
        HenPoult => "Junghenne",
        RoosterPoult => "Junghahn",
        _ => "Henne",
    };

    /// <summary>Spielstunden bis zur nächsten Altersstufe: Küken 128, Junghenne 72, Junghahn 80.</summary>
    public static double GrowHours(byte variant) => variant switch
    {
        Chick => 128,
        HenPoult => 72,
        RoosterPoult => 80,
        _ => 0,
    };

    /// <summary>Aus Küken werden zu diesem Anteil Junghähne.</summary>
    public const double RoosterShare = 0.1;

    /// <summary>Was ein Huhn höchstens an Futter (Portionen) in sich hat, und was es zum Legen braucht.</summary>
    public const double MaxPortions = 4, PortionsToLay = 3;

    /// <summary>Nach dem Fressen so viele Spielstunden Pause (zufällig dazwischen).</summary>
    public const double EatCooldownMin = 1, EatCooldownMax = 4;

    /// <summary>Nach dem Legen (oder einer vergeblichen Suche) so viele Spielstunden Pause.</summary>
    public const double LayCooldownMin = 1, LayCooldownMax = 2;

    /// <summary>So lange sitzt die Henne zum Legen auf dem Nest (Sekunden).</summary>
    public const double LaySeconds = 5;

    /// <summary>Findet die Henne kein Nest, legt sie mit dieser Chance aufs Geratewohl auf den Boden (nie befruchtet).</summary>
    public const double GroundEggChance = 0.3;

    /// <summary>Legen kostet meist eine Portion, in einem Viertel der Fälle drei.</summary>
    public const double LayCostHighChance = 0.25;

    /// <summary>Reichweiten in Blöcken: Hahn zum Befruchten, Nest suchen, Trog suchen, Körner am Boden sehen.</summary>
    public const double RoosterRange = 12, NestRange = 42, TroughRange = 48, GroundFoodRange = 10;

    /// <summary>So viele Spieltage muss eine Henne auf vollem Nest sitzen, bis die Küken schlüpfen; eine Sitzung dauert höchstens 0,9 Tage.</summary>
    public const double IncubationDays = 5, MaxSitDays = 0.9;

    /// <summary>Plätze im Legenest und Füllstände im Trog (Vintage Story: maxFillLevels 8).</summary>
    public const int HenboxSlots = 3, TroughPortions = 8;

    /// <summary>So viele Stück sind ein Füllstand, eine Portion für ein großes Tier (Vintage Story: quantityPerFillLevel 2, Trockengras 8).</summary>
    public static int TroughPerPortion(ushort food) => food == Items.ItemIds.DryGrass ? 8 : 2;

    /// <summary>So viele Stück dieses Futters fasst der Trog.</summary>
    public static int TroughRoom(ushort food) => TroughPortions * TroughPerPortion(food);

    /// <summary>So viele Stück nimmt sich ein Tier je Portion: Huhn und Hase eines (kleiner Trog), die großen einen ganzen Füllstand.</summary>
    public static int TroughTake(EntityKind kind, ushort food) => kind is EntityKind.Chicken or EntityKind.Hare ? 1 : TroughPerPortion(food);

    /// <summary>Ab dieser Generation fliehen Tiere nicht mehr vor Spielern (Vintage Story: ab 1 lassen sie sich streicheln).</summary>
    public const int TameGeneration = 1;

    /// <summary>Größe der Figur: Küken klein, Jungtiere dazwischen.</summary>
    public static float Scale(byte variant) => variant switch
    {
        Chick => 0.45f,
        HenPoult or RoosterPoult => 0.75f,
        _ => 1f,
    };
}
