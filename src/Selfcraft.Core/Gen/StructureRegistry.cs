namespace Selfcraft.Core.Gen;

/// <summary>
/// Alle Bauwerke der Welt. Jede Epoche hat ihre Datei (<c>StoneAgeStructures.cs</c> und so weiter) mit einer Liste von
/// <see cref="StructureDef"/>; die Reihenfolge ist Teil der Welt (neue Bauwerke hinten anhängen).
/// </summary>
public static class StructureRegistry
{
    public static IReadOnlyList<StructureDef> All { get; } =
    [
        .. StoneAgeStructures.Defs(),
        .. CopperAgeStructures.Defs(),
        .. BronzeAgeStructures.Defs(),
        .. IronAgeStructures.Defs(),
        .. CastleStructures.Defs(),
        .. MechanicsStructures.Defs(),
        .. IndustryStructures.Defs(),
        .. PlaceStructures.Defs(),
    ];

    /// <summary>
    /// Die Teile der großen Orte (<see cref="StructureSites"/>) als Muster: Schlüssel, Name und Beschreibung. Maße und Bauplan bekommt jeder Teil erst an seiner Stelle.
    /// </summary>
    public static IReadOnlyList<StructureDef> Parts { get; } =
        [VillageStructures.Def, VillageStructures.GroundDef, VillageStructures.WellDef, GraveyardStructures.Def, BridgeStructures.Def, AqueductStructures.Def, .. ShipWrecks.Defs, .. TempleStructures.Defs];

    private static readonly HashSet<string> Keys = [.. All.Select(d => d.Key), .. Parts.Select(d => d.Key)];

    /// <summary>Gehört das Bauwerk zur Welt? Händlerlager und Testbauten nicht.</summary>
    public static bool Knows(string key) => Keys.Contains(key);

    public static StructureDef? Find(string key) => All.FirstOrDefault(d => d.Key == key);
}
