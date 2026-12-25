using Selfcraft.Core.Gen;

namespace Selfcraft.Core.World;

/// <summary>
/// Erzsuche von der Steinzeit bis zur Eisenzeit (Wunsch des Nutzers vom 23.12.2026: Erz finden, lange bevor es den Erzscanner gibt). Jede
/// Epoche bekommt ihr eigenes Mittel: Die Waschpfanne verrät das Erz der Gegend, der Geologenhammer sagt, wie viel davon da ist, und
/// der Handbohrer zeigt am Bohrkern, wie tief es liegt. Alle fragen dieselbe Regel, die <see cref="OreTraces"/>; jedes Mittel steht in seiner
/// eigenen Datei (Prospecting.Hammer.cs, .Drill.cs, .Pan.cs). Jede Probe trägt sich von selbst in die Karte ein (Prospecting.Map.cs).
/// Zahlen vorläufig (Entwurf von Claude).
/// </summary>
public static partial class Prospecting
{
    // Kacheln der Gruppe (0–39), je Mittel zehn; 10–16 Auflagen und Bruchfläche des Chromerzes (in der Gruppe „Erze“ ist kein Platz mehr), 17–19 frei
    public const int HammerTiles = 0, ChromiteTiles = 10, DrillTiles = 20, PanTiles = 30;

    /// <summary>Blöcke der Gruppe: der Handbohrer ab <see cref="BlockIds.ProspectFrom"/>.</summary>
    public const ushort DrillBlocks = BlockIds.ProspectFrom;

    public static readonly ModernKind[] Kinds = [.. DrillKinds];

    /// <summary>Kachel im Atlas zu einer der Gruppe.</summary>
    public static int TileOf(int k) => Modern.Tile(ModernGroup.Prospect, k);
}

/// <summary>Womit eine Probe genommen wurde (steht in Spielständen: neue nur hinten anfügen).</summary>
public enum SampleSource : byte
{
    Pan,    // Waschpfanne
    Hammer, // Geologenhammer
    Core,   // Handbohrer
}

/// <summary>
/// Eine Probe: wo sie genommen wurde und welche Stufe jedes Erz dort hat (<see cref="Levels"/> in der Reihenfolge von
/// <see cref="OreScan.Kinds"/>, 0 bis <see cref="OreTraces.MaxLevel"/>; <see cref="OreTraces.Unknown"/> heißt: Das Mittel kann es nicht sagen).
/// Der Handbohrer schreibt zusätzlich, wie viele Blöcke unter der Oberfläche er das Erz zuerst traf (<see cref="Depths"/>, 0 = nicht getroffen).
/// </summary>
public sealed record OreSample(SampleSource Source, int X, int Z, byte[] Levels, byte[]? Depths = null);
