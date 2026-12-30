using Selfcraft.Core.Content.Trade;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>Was im Lager je nach Händler aufgestellt ist (<see cref="Clutter.ShownBy"/>): seine Auslagen, dem Weg der Kundschaft zugewandt.</summary>
public static partial class CampBuilds
{
    /// <summary>Drei Plätze je Bauart im Plan, mit der Blickrichtung: neben dem Weg, nicht vor Tresen, Feuer und Eingang.</summary>
    private static readonly (int X, int Y, int Z, int Facing)[][] ShowPlaces =
    [
        [(-2, 1, 4, 3), (2, 1, 4, 1), (-2, 1, 6, 3)],  // Waldlager
        [(-2, 2, 3, 0), (2, 2, 3, 0), (3, 2, 1, 1)],   // Wasserlager: zwei statt des Zauns am Aufgang, sonst verdeckte er sie
        [(-2, 1, 5, 3), (2, 1, 4, 1), (2, 1, 6, 1)],   // Wüstenlager
        [(-2, 1, 4, 3), (2, 1, 4, 1), (-2, 1, 6, 3)],  // Winterlager
        [(3, 1, 3, 1), (-3, 1, 3, 3), (-3, 1, 0, 3)],  // Ruinenlager
        [(-2, 1, 4, 3), (2, 1, 4, 1), (2, 1, 6, 1)],   // Ebenenlager
    ];

    private static StructureDef[]? _byKind;

    private static StructureDef[] ByKind => _byKind ??= // erst beim Fragen: die Bauten selbst stehen in der anderen Datei
    [
        .. Defs.SelectMany((def, type) => Enum.GetValues<TraderKind>().Select(kind => def with { Build = c => { def.Build(c); Show(c, type, kind); } })),
    ];

    /// <summary>Das Lager dieser Bauart für einen Händler dieser Art.</summary>
    public static StructureDef Def(CampType type, TraderKind kind = TraderKind.Agriculture) => ByKind[(int)type * (ByKind.Length / Defs.Length) + (int)kind];

    private static void Show(StructureContext c, int type, TraderKind kind)
    {
        string[] shown = Clutter.ShownBy(kind);
        for (int i = 0; i < shown.Length; i++)
        {
            var (x, y, z, facing) = ShowPlaces[type][i];
            Thing(c, x, y, z, shown[i], facing);
        }
    }
}
