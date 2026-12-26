using System.Collections.Concurrent;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Entities;

/// <summary>
/// Eine Stelle, an der ein Tier erscheinen will. <paramref name="Mean"/>: Jahresmittel in °C auf Meereshöhe, <paramref name="Rain"/>: Regen 0–1,
/// <paramref name="Y"/>: Höhe, <paramref name="Coast"/>: Meer in der Nähe.
/// </summary>
public readonly record struct Place(double Mean, double Rain, int Y, ClimateZone Zone, bool Coast = false)
{
    /// <summary>Jahresmittel dort oben: Im Gebirge ist es kälter.</summary>
    public double Temperature => Mean - Climate.HeightCooling(Y);

    public int AboveSea => Y - WorldConstants.SeaLevel;
}

/// <summary>
/// Eine Rasse innerhalb einer Tierart. Faktoren gelten gegen die Werte der Art (<see cref="Creatures"/>); alle Zahlen sind vorläufig, von Claude
/// gesetzt. Rasse 0 ist überall die Form, die es schon immer gab. Wie sie sich benimmt, steht in <see cref="Temper"/>.
/// </summary>
public sealed record BreedDef(EntityKind Kind, byte Id, string Female, string Male, string Young)
{
    public double Size { get; init; } = 1;
    public double Health { get; init; } = 1;
    public double Damage { get; init; } = 1;
    public double Speed { get; init; } = 1;

    /// <summary>So schnell stößt ein Treffer es zurück; null: wie die Art.</summary>
    public double? Knock { get; init; }

    /// <summary>Eigene Ausbeute; null: die der Art.</summary>
    public CreatureDrop[]? Drops { get; init; }

    /// <summary>Hält Winterruhe: Im tiefen Winter erscheint es nicht.</summary>
    public bool Hibernates { get; init; }

    /// <summary>Wie gern es an einer Stelle lebt; 0: dort nie.</summary>
    public Func<Place, double> Lives { get; init; } = _ => 1;

    /// <summary>Name der Rasse, wie im Lexikon und am Kadaver.</summary>
    public string Name => Male;
}

/// <summary>
/// Rassen der Tierarten: Name, Lebensraum, Größe, Kraft und Beute. Eine Art ohne Eintrag hat nur ihre bisherige Form. Reine Daten und Funktionen
/// ohne Server; die Nummer der Rasse steht am Tier, geht mit übers Netz und in den Spielstand (fehlt sie dort: 0).
/// </summary>
public static class Breeds
{
    /// <summary>Bären.</summary>
    public const byte Brown = 0, Black = 1, Polar = 2;

    private static readonly BreedDef[] Defs =
    [
        // Braunbär: kühler Wald, Taiga, Tundra und Gebirge
        new(EntityKind.Bear, Brown, "Braunbärin", "Braunbär", "Junger Braunbär")
        {
            Hibernates = true,
            Lives = p => p.Zone == ClimateZone.Tundra ? 1
                : p.Zone != ClimateZone.Temperate ? 0
                : p.Temperature <= 6 || p.AboveSea >= 45 ? 1
                : p.Temperature <= 10 ? 0.4 : 0,
        },
        // Schwarzbär: gemäßigter, feuchter Wald, nicht hoch hinauf
        new(EntityKind.Bear, Black, "Schwarzbärin", "Schwarzbär", "Junger Schwarzbär")
        {
            Size = 0.84, Health = 0.69, Damage = 0.83, Knock = 3, Hibernates = true, // Vintage Story: Leben 44 gegen 64, Schaden 10 gegen 12
            Drops = [new(ItemIds.RawMeat, 12, 2), new(ItemIds.Hide, 4), new(ItemIds.Tallow, 2, 1)],
            Lives = p => p.Zone == ClimateZone.Temperate && p.Temperature is >= 4 and <= 19 && p.Rain >= 0.4 && p.AboveSea < 60 ? 1 : 0,
        },
        // Eisbär: Firn und Küste der Tundra, beides nur im kalten Norden, nicht auf verschneiten Gipfeln im gemäßigten Land; er hält keine Winterruhe
        new(EntityKind.Bear, Polar, "Eisbärin", "Eisbär", "Junger Eisbär")
        {
            Size = 1.14, Health = 1.03, Damage = 1.33, Knock = 0, Speed = 1.08, // Vintage Story: Leben 66 gegen 64, Schaden 16 gegen 12
            Drops = [new(ItemIds.RawMeat, 22, 2), new(ItemIds.Hide, 6), new(ItemIds.Tallow, 4, 1)],
            Lives = p => p.Mean <= -5 && (p.Zone == ClimateZone.Firn || p.Zone == ClimateZone.Tundra && p.Coast) ? 1 : 0,
        },
    ];

    public static IReadOnlyList<BreedDef> All => Defs;

    /// <summary>Die Rassen einer Art; leer, wenn es nur die eine Form gibt.</summary>
    public static IEnumerable<BreedDef> Of(EntityKind kind) => Defs.Where(d => d.Kind == kind);

    public static BreedDef? Of(EntityKind kind, byte breed) => Defs.FirstOrDefault(d => d.Kind == kind && d.Id == breed);

    /// <summary>Wie viele Rassen die Art hat, mindestens eine.</summary>
    public static int Count(EntityKind kind) => System.Math.Max(1, Defs.Count(d => d.Kind == kind));

    /// <summary>Eine Nummer, die es bei dieser Art gibt: Unbekanntes aus einem fremden Spielstand wird zur bisherigen Form.</summary>
    public static byte Known(EntityKind kind, byte breed) => Of(kind, breed) is null ? (byte)0 : breed;

    private static readonly ConcurrentDictionary<(EntityKind, byte), CreatureDef> Fitted = new();

    /// <summary>Die Werte der Art, angepasst an die Rasse. So rechnet alles, was die Werte eines Tiers liest, von selbst mit der Rasse.</summary>
    public static CreatureDef Def(EntityKind kind, byte breed) => breed == 0 || Of(kind, breed) is not { } b ? Creatures.Get(kind) : Fitted.GetOrAdd((kind, breed), _ => Fit(b));

    private static CreatureDef Fit(BreedDef b)
    {
        var def = Creatures.Get(b.Kind);
        return def with
        {
            Name = b.Name, HalfWidth = def.HalfWidth * b.Size, Height = def.Height * b.Size, Health = (float)(def.Health * b.Health), Damage = (float)(def.Damage * b.Damage),
            WalkSpeed = def.WalkSpeed * b.Speed, RunSpeed = def.RunSpeed * b.Speed, AttackRange = def.AttackRange * b.Size, Drops = b.Drops ?? def.Drops,
            Knock = b.Knock ?? def.Knock,
        };
    }

    /// <summary>Name eines bestimmten Tiers, etwa „Schwarzbärin“; Arten ohne Rassen heißen wie bisher (<see cref="Livestock.Name"/>).</summary>
    public static string Name(EntityKind kind, byte breed, byte variant) =>
        Of(kind, breed) is not { } b ? Livestock.Name(kind, variant) : Livestock.IsYoung(variant) ? b.Young : variant == Livestock.Male ? b.Male : b.Female;

    /// <summary>
    /// Welche Rasse der Art an dieser Stelle erscheint, <paramref name="roll"/> von 0 bis 1; null, wenn hier keine lebt. <paramref name="deepWinter"/>:
    /// Wer Winterruhe hält, bleibt aus.
    /// </summary>
    public static byte? PickAt(EntityKind kind, Place at, bool deepWinter, double roll)
    {
        var here = Of(kind).Where(b => !(b.Hibernates && deepWinter)).Select(b => (b.Id, Weight: b.Lives(at))).Where(b => b.Weight > 0).ToList();
        if (here.Count == 0) return Of(kind).Any() ? null : (byte)0;
        double left = roll * here.Sum(b => b.Weight);
        foreach (var (id, weight) in here)
            if ((left -= weight) <= 0) return id;
        return here[^1].Id;
    }

    /// <summary>
    /// Tiefer Winter: die neun kältesten Wochen eines Jahrs, von Mitte Dezember bis Ende Februar; <paramref name="yearFraction"/> 0 ist der 1. Januar. Vorher und nachher sind Bären noch
    /// oder schon wieder unterwegs, dann aber hungrig.
    /// </summary>
    public static bool DeepWinter(double yearFraction) => yearFraction is < 0.14 or > 0.96;
}
