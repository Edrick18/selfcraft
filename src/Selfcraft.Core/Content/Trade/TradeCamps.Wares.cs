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
        TreePlaces,                                    // Baumhaus
    ];

    private static StructureDef[]? _byKind;

    private static StructureDef[] ByKind => _byKind ??= // erst beim Fragen: die Bauten selbst stehen in der anderen Datei
    [
        .. Enumerable.Range(0, Defs.Length * Looks).SelectMany(i =>
        {
            int type = i / Looks, look = i % Looks;
            var def = look == 0 ? Defs[type] : MoreDefs[type * (Looks - 1) + look - 1];
            var places = look == 0 ? ShowPlaces[type] : type switch { (int)CampType.Water => DeckPlaces, (int)CampType.Treehouse => TreePlaces, _ => LandPlaces };
            return Enum.GetValues<TraderKind>().Select(kind => def with { Build = c => { def.Build(c); Show(c, places, kind); } });
        }),
    ];

    /// <summary>Das Lager dieser Bauart und Fassung (0 bis <see cref="Looks"/> − 1) für einen Händler dieser Art.</summary>
    public static StructureDef Def(CampType type, TraderKind kind = TraderKind.Agriculture, int look = 0) =>
        ByKind[((int)type * Looks + look) * (ByKind.Length / (Defs.Length * Looks)) + (int)kind];

    private static void Show(StructureContext c, (int X, int Y, int Z, int Facing)[] places, TraderKind kind)
    {
        string[] shown = Clutter.ShownBy(kind);
        for (int i = 0; i < shown.Length; i++)
        {
            var (x, y, z, facing) = places[i];
            Thing(c, x, y, z, shown[i], facing);
        }
    }
}
