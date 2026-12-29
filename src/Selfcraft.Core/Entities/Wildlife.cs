using Selfcraft.Core.Gen;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Entities;

/// <summary>
/// Tierbestand einer Landschaft. <paramref name="Cap"/>: neue Tiere erscheinen nur, solange weniger um den Spieler stehen.
/// <paramref name="Chance"/>: wie oft ein Versuch (einer je Spieler und Sekunde) gilt; davon hängt ab, wie vielen Herden man unterwegs
/// begegnet. <paramref name="Kinds"/>: Gewichte der Arten in warmem Klima (<see cref="Wildlife.Weights"/> passt sie an die Stelle an).
/// </summary>
public sealed record Fauna(int Cap, double Chance, (EntityKind Kind, double Weight)[] Kinds);

/// <summary>
/// Welche wilden Tiere wo erscheinen: Boden, Arten und Dichte je Klimazone. Nur Zahlen und reine Funktionen, damit sich alles ohne Welt
/// prüfen lässt; gesetzt werden die Tiere in <c>GameServer.Creatures.cs</c>. Die Temperaturen von Schwein, Schaf und Ziege stammen aus
/// Vintage Story (<see cref="Livestock"/>), Gewichte und Dichten sind vorläufig, von Claude gesetzt.
/// </summary>
public static class Wildlife
{
    /// <summary>Hühner meiden die Kälte: nur über diesem Jahresmittel (°C).</summary>
    public const double ChickenAbove = 4;

    /// <summary>Unter diesem Jahresmittel (°C) gibt es mehr Wölfe, und zwar so viel mal mehr.</summary>
    public const double WolfCold = 8, WolfColdFactor = 2.25;

    private static readonly Fauna Meadow = new(GameServer.AnimalsPerPlayer, 1,
    [
        (EntityKind.Hare, 30), (EntityKind.Deer, 16), (EntityKind.Chicken, 14), (EntityKind.Pig, 12), (EntityKind.Sheep, 10), (EntityKind.Goat, 10),
        (EntityKind.Wolf, 4), (EntityKind.Bear, 3), (EntityKind.Cattle, 5), (EntityKind.Fox, 4), (EntityKind.Raccoon, 3), (EntityKind.Wapiti, 4),
    ]);

    // Grasland voller Rudel: Gazellen und Hyänen, dazu Rehe und Steppenwölfe
    private static readonly Fauna Savanna = new(GameServer.AnimalsPerPlayer, 1,
    [
        (EntityKind.Hare, 20), (EntityKind.Deer, 22), (EntityKind.Chicken, 5), (EntityKind.Pig, 4), (EntityKind.Sheep, 12), (EntityKind.Goat, 14),
        (EntityKind.Wolf, 4), (EntityKind.Cattle, 8), (EntityKind.Gazelle, 16), (EntityKind.Hyena, 4),
    ]);

    // Schafe und Hasen; Hühner als Birkhühner, Schweine nur am Rand, Auerochsen einzeln (HerdOf)
    private static readonly Fauna Heath = new(11, 0.7,
    [
        (EntityKind.Hare, 26), (EntityKind.Deer, 14), (EntityKind.Chicken, 6), (EntityKind.Pig, 4), (EntityKind.Sheep, 26), (EntityKind.Goat, 14),
        (EntityKind.Wolf, 3), (EntityKind.Cattle, 3), (EntityKind.Fox, 3), (EntityKind.Wapiti, 3),
    ]);

    // Rentiere, am nassen Rand Elche; Ziegen nur, wo eine Bergrasse passt
    private static readonly Fauna Tundra = new(6, 0.3,
    [
        (EntityKind.Hare, 24), (EntityKind.Deer, 26), (EntityKind.Sheep, 14), (EntityKind.Goat, 4), (EntityKind.Wolf, 5), (EntityKind.Bear, 6),
        (EntityKind.Fox, 2), (EntityKind.Wapiti, 3),
    ]);

    private static readonly (EntityKind, double)[] DesertKinds = [(EntityKind.Hare, 20), (EntityKind.Goat, 20)];

    private static readonly Fauna Desert = new(2, 0.06, DesertKinds);

    // Grün mitten in der Wüste: dieselben Tiere, aber dort trifft man sie
    private static readonly Fauna Oasis = new(5, 0.3, DesertKinds);

    private static readonly Fauna Firn = new(1, 0.02, [(EntityKind.Hare, 12), (EntityKind.Wolf, 2), (EntityKind.Bear, 4)]);

    /// <summary>Tierbestand der Zone. <paramref name="oasis"/>: Savannenstreifen mitten in der Wüste (<see cref="IsOasis"/>).</summary>
    public static Fauna Of(ClimateZone zone, bool oasis = false) => zone switch
    {
        ClimateZone.Savanna => oasis ? Oasis : Savanna,
        ClimateZone.Desert => Desert,
        ClimateZone.Heath => Heath,
        ClimateZone.Tundra => Tundra,
        ClimateZone.Firn => Firn,
        _ => Meadow,
    };

    /// <summary>So weit (Blöcke) sieht sich <see cref="IsOasis"/> in acht Richtungen um, und so viele davon müssen Wüste sein.</summary>
    private const int OasisReach = 70, OasisSides = 5;

    /// <summary>
    /// Ist die Stelle ein grüner Streifen in der Wüste? Flussufer zählen im Trockenen als Savanne; liegt ringsum überwiegend Wüste, leben dort
    /// deren Tiere und keine Savannenherden.
    /// </summary>
    public static bool IsOasis(TerrainGenerator land, int x, int z)
    {
        if (land.ZoneAt(x, z) != ClimateZone.Savanna) return false;
        int desert = 0;
        for (int k = 0; k < 8; k++)
        {
            double a = k * System.Math.PI / 4;
            if (land.ZoneAt(x + (int)(System.Math.Cos(a) * OasisReach), z + (int)(System.Math.Sin(a) * OasisReach)) == ClimateZone.Desert) desert++;
        }
        return desert >= OasisSides;
    }

    /// <summary>
    /// Erscheinen auf diesem Boden Tiere? Bewachsener Boden, rissige Erde und Firn immer; Sand nur im trockenen Land (sonst ist es Strand),
    /// Kies nur in der Tundra. Nie auf Eis und nicht auf Stein: der könnte ein Dach oder ein Weg sein.
    /// </summary>
    public static bool LivesOn(ushort ground, ClimateZone zone) =>
        BlockIds.IsTurf(ground)
        || ground is BlockIds.CrackedEarth or BlockIds.Firn
        || (ground == BlockIds.StonySand || MoreSands.IsSand(ground)) && zone is ClimateZone.Savanna or ClimateZone.Desert or ClimateZone.Heath
        || MoreSands.IsGravel(ground) && zone == ClimateZone.Tundra;

    /// <summary>
    /// Gewichte der Arten an einer Stelle: ohne die, denen es dort zu kalt, zu warm oder zu nass ist. <paramref name="mean"/> ist das
    /// Jahresmittel in °C, <paramref name="rain"/> der Regen 0–1, <paramref name="y"/> die Höhe des Tiers.
    /// </summary>
    public static List<(EntityKind Kind, double Weight)> Weights(Fauna fauna, double mean, double rain, int y)
    {
        var list = new List<(EntityKind, double)>();
        foreach (var (kind, weight) in fauna.Kinds)
            if (Fits(kind, fauna, mean, rain, y)) list.Add((kind, kind == EntityKind.Wolf && mean < WolfCold ? weight * WolfColdFactor : weight));
        return list;
    }

    /// <summary>
    /// Hühner nicht in der Kälte, Wildschwein 0 bis 20 °C, in der Savanne und im heißen, nassen Wald auch heißer, Wildschaf −10 bis 20 °C, Ziegen nach den Rassen aus Vintage Story (Temperatur, Regen,
    /// Höhe), Auerochse −10 bis 30 °C. Wölfe haben dort auch eine Grenze (−15 bis 15 °C); hier werden sie in der Wärme nur seltener.
    /// </summary>
    private static bool Fits(EntityKind kind, Fauna fauna, double mean, double rain, int y) => kind switch
    {
        EntityKind.Pig when ReferenceEquals(fauna, Savanna) => mean is >= 0 and <= 40, // in der heißen Steppe lebt das Warzenschwein (dort 20 bis 40 °C)
        EntityKind.Chicken => mean > ChickenAbove,
        EntityKind.Goat => Livestock.GoatFits(mean, rain, y),
        EntityKind.Pig or EntityKind.Sheep or EntityKind.Cattle => Livestock.Of(kind) is { } l && mean >= l.MinTemperature && mean <= l.MaxTemperature
            || kind == EntityKind.Pig && ReferenceEquals(fauna, Meadow) && Breeds.HotWetWood(mean, rain, y), // Pinselohrschwein
        _ => Content.NewAnimals.Fits(kind, mean, rain, y),
    };

    /// <summary>
    /// Welche Tiere miteinander erscheinen: eine Herde nach <see cref="Livestock.Herd"/>, in der kargen Heide aber nur ein einzelner Auerochse,
    /// Stier oder Kuh; Bisons ziehen auch dort in der Herde.
    /// </summary>
    public static List<byte> HerdOf(EntityKind kind, ClimateZone zone, Random rng, byte breed = 0) =>
        kind == EntityKind.Cattle && breed == Breeds.Aurochs && zone == ClimateZone.Heath ? [rng.Next(2) == 0 ? Livestock.Male : Livestock.Female] : Livestock.Herd(kind, rng, breed);

    /// <summary>Wählt nach Gewicht, <paramref name="roll"/> von 0 bis 1; null, wenn hier nichts lebt.</summary>
    public static EntityKind? Pick(List<(EntityKind Kind, double Weight)> weights, double roll)
    {
        double left = roll * weights.Sum(w => w.Weight);
        foreach (var (kind, weight) in weights)
            if ((left -= weight) <= 0) return kind;
        return weights.Count > 0 ? weights[^1].Kind : null; // Rundungsrest
    }
}
