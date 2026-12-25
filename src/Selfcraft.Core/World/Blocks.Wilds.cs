namespace Selfcraft.Core.World;

/// <summary>
/// Wildnis: Blöcke, die nur die Welterzeugung setzt, in vier Gruppen hintereinander ab 4084 (Höhlen, Klimazonen, Ufer, Kleinformen).
/// Jede Gruppe hat ihre eigene Datei mit Anzahl, Kennungen und Beschreibungen; die nächste schließt lückenlos an.
/// </summary>
public static partial class BlockIds
{
    public const ushort CaveFrom = 4084, ClimateFrom = CaveFrom + CaveCount, ShoreFrom = ClimateFrom + ClimateCount,
        DetailFrom = ShoreFrom + ShoreCount, WildsEnd = DetailFrom + DetailCount;

    public static bool IsWild(ushort id) => id >= CaveFrom && id < WildsEnd;

    /// <summary>Blöcke der Wildnis, die man nicht als Gegenstand bekommt (sie stehen in keiner Liste).</summary>
    public static bool IsWildOnly(ushort id) => IsWild(id) && (id < ClimateFrom ? CaveOnly(id) : id < ShoreFrom ? ClimateOnly(id)
        : id < DetailFrom ? ShoreOnly(id) : DetailOnly(id));
}
