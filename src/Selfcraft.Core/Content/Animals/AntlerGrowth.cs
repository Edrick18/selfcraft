using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Animals;

/// <summary>
/// Geweihe wachsen über das Jahr, werden abgeworfen und liegen dann am Boden (Vintage Story „antlergrowth“: deer-adult, elk-tamed und moose-adult.json). Reine
/// Regeln; der Server hält die Stufe am Tier (<c>ServerEntity.Antlers</c>), das Spiel zeichnet sie.
/// </summary>
public static class AntlerGrowth
{
    /// <summary>Kahl, Bastkolben, halb gewachsen, fast ausgewachsen im Bast, fertig und gefegt.</summary>
    public const byte None = 0, Buds = 1, Half = 2, Velvet = 3, Full = 4;

    /// <summary>Monat, in dem das Wachsen beginnt (1 = Januar), dann Monate bis ausgewachsen, Monate ausgewachsen, Monate, in denen abgeworfen wird.</summary>
    public sealed record Cycle(int Begins, double Grows, double Lasts, double Sheds);

    /// <summary>Hirsche (deer-adult.json): ab Juli sechseinhalb Monate, zwei Monate ausgewachsen, abgeworfen in einem halben. Elch: ab April fünf, drei und zwei.</summary>
    public static readonly Cycle Deer = new(7, 6.5, 2, 0.5), Moose = new(4, 5, 3, 2);

    public static Cycle CycleOf(EntityKind kind, byte breed) => kind == EntityKind.Deer && breed == Breeds.Moose ? Moose : Deer;

    /// <summary>Trägt dieses Tier ein Geweih, das jedes Jahr neu wächst? Hörner und Hauer bleiben.</summary>
    public static bool Grows(EntityKind kind, byte breed, byte variant) =>
        kind is EntityKind.Deer or EntityKind.Wapiti && Livestock.IsAdult(variant) && Breeds.Def(kind, breed) is { Antlerless: false } def && (Livestock.Sex(variant) == Livestock.Male || def.FemaleAntlers);

    /// <summary>Ist es noch von behaarter Haut umgeben?</summary>
    public static bool Velvety(byte stage) => stage is Buds or Half or Velvet;

    /// <summary>Monate seit dem Beginn des Wachsens, 0 bis 12.</summary>
    public static double MonthsIn(Cycle cycle, double yearFraction)
    {
        double months = yearFraction * 12 - (cycle.Begins - 1);
        return (months % 12 + 12) % 12;
    }

    /// <summary>
    /// Die Stufe zu diesem Zeitpunkt (<paramref name="yearFraction"/> 0 = 1. Januar; null: eine Welt ohne Jahreszeiten, dort ist das Geweih immer fertig).
    /// In der Zeit des Abwerfens gilt es noch als fertig, wer wann abwirft, entscheidet <see cref="Shedding"/>.
    /// </summary>
    public static byte StageAt(EntityKind kind, byte breed, double? yearFraction)
    {
        if (yearFraction is not { } year) return Full;
        var c = CycleOf(kind, breed);
        double at = MonthsIn(c, year);
        return at < c.Grows * 0.2 ? Buds : at < c.Grows * 0.5 ? Half : at < c.Grows ? Velvet : at < c.Grows + c.Lasts + c.Sheds ? Full : None;
    }

    /// <summary>Wie weit die Zeit des Abwerfens ist, 0 bis 1; null außerhalb.</summary>
    public static double? Shedding(EntityKind kind, byte breed, double? yearFraction)
    {
        if (yearFraction is not { } year) return null;
        var c = CycleOf(kind, breed);
        double at = MonthsIn(c, year) - c.Grows - c.Lasts;
        return at >= 0 && at < c.Sheds ? at / c.Sheds : null;
    }

    /// <summary>
    /// Die nächste Stufe eines Tiers, das eben <paramref name="now"/> trug. Wer schon abgeworfen hat, bleibt bis zum nächsten Wachsen kahl;
    /// <paramref name="falls"/>: In der Zeit des Abwerfens fällt es jetzt.
    /// </summary>
    public static byte Next(byte now, EntityKind kind, byte breed, double? yearFraction, bool falls)
    {
        byte stage = StageAt(kind, breed, yearFraction);
        return stage == Full && Shedding(kind, breed, yearFraction) is not null && (now == None || falls) ? None : stage;
    }

    // ---------------- Das abgeworfene Geweih ----------------

    /// <summary>
    /// Die Geweihe als Gegenstände: das kleine des Rehbocks ist das alte „Geweih“ (<see cref="ItemIds.Antler"/>), die anderen Rassen haben eigene.
    /// <c>Meal</c>: so viel Knochenmehl gibt es gemahlen (Vintage Story: je nach Größe 1 bis 4). Mehr als drei Hornplatten gibt keines.
    /// </summary>
    public static readonly (EntityKind Kind, byte Breed, ushort Item, string Key, string Name, int Meal)[] All =
    [
        (EntityKind.Deer, Breeds.Roe, ItemIds.Antler, "antler", "Rehgehörn", 1),
        (EntityKind.Deer, Breeds.RedDeer, AnimalIds.Antlers, "antler_red_deer", "Rothirschgeweih", 3),
        (EntityKind.Deer, Breeds.Moose, AnimalIds.Antlers + 1, "antler_moose", "Elchgeweih", 4),
        (EntityKind.Deer, Breeds.Reindeer, AnimalIds.Antlers + 2, "antler_reindeer", "Rentiergeweih", 3),
        (EntityKind.Deer, Breeds.Whitetail, AnimalIds.Antlers + 3, "antler_whitetail", "Weißwedelgeweih", 2),
        (EntityKind.Deer, Breeds.Brocket, AnimalIds.Antlers + 4, "antler_brocket", "Spießhirschgehörn", 1),
        (EntityKind.Deer, Breeds.Marsh, AnimalIds.Antlers + 5, "antler_marsh", "Sumpfhirschgeweih", 3),
        (EntityKind.Deer, Breeds.Pudu, AnimalIds.Antlers + 6, "antler_pudu", "Pudugehörn", 1),
        (EntityKind.Deer, Breeds.Taruca, AnimalIds.Antlers + 7, "antler_taruca", "Tarukageweih", 2),
        (EntityKind.Deer, Breeds.Chital, AnimalIds.Antlers + 8, "antler_chital", "Axishirschgeweih", 3),
        (EntityKind.Deer, Breeds.Guemal, AnimalIds.Antlers + 9, "antler_guemal", "Südandengeweih", 2),
        (EntityKind.Deer, Breeds.Fallow, AnimalIds.Antlers + 10, "antler_fallow", "Damhirschgeweih", 3),
        (EntityKind.Wapiti, 0, AnimalIds.Antlers + 11, "antler_elk", "Wapitigeweih", 4),
    ];

    /// <summary>Alle Geweihe; „Geweih“ als Zutat meint jedes davon (<see cref="Recipes.Accepts"/>).</summary>
    public static readonly ushort[] Items = [.. All.Select(a => a.Item)];

    public static bool Is(ushort id) => id == ItemIds.Antler || id is >= AnimalIds.Antlers and < AnimalIds.AntlersEnd;

    /// <summary>Das Geweih dieser Rasse, 0 wenn sie keines hat.</summary>
    public static ushort ItemOf(EntityKind kind, byte breed) => All.FirstOrDefault(a => a.Kind == kind && (a.Breed == breed || kind == EntityKind.Wapiti)).Item;

    /// <summary>In der Mühle zu Knochenmehl; das Rehgehörn steht bei den alten Rezepten.</summary>
    public static IEnumerable<MachineRecipe> MillRecipes() => All.Where(a => a.Item != ItemIds.Antler).Select(a => new MachineRecipe(ContainerKind.Mill, a.Item, ItemIds.BoneMeal, a.Meal, 4));
}
