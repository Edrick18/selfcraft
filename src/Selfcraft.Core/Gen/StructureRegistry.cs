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
    ];

    public static StructureDef? Find(string key) => All.FirstOrDefault(d => d.Key == key);
}
