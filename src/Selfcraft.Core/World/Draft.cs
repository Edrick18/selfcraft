using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Zugtier (Bronzezeit, Wunsch des Nutzers vom 23.12.2026: die Epoche mit eigenem Inhalt füllen): Das Tier arbeitet für dich. Ein zahmes Tier
/// bekommt ein Halfter, lässt sich führen, dreht den Göpel (Draft.Gin.cs) und zieht den Pflug (Draft.Plow.cs). Der Göpel gibt Kraft ohne Bach und
/// ohne Wind; Schöpfrad und Pochwerk (Draft.Works.cs) sind die Maschinen, die schon ohne Eisen daran hängen. Zahlen vorläufig (Entwurf von Claude).
/// </summary>
public static partial class Draft
{
    // Kacheln der Gruppe (0–39)
    public const int GinTiles = 0, PlowTiles = 10, WorksTiles = 20, HalterTiles = 30;

    /// <summary>Blöcke der Gruppe: der Göpel ab <see cref="BlockIds.DraftFrom"/> (48), die Maschinen dahinter (80).</summary>
    public const ushort GinBlocks = BlockIds.DraftFrom, WorksBlocks = BlockIds.DraftFrom + 48;

    public static readonly ModernKind[] Kinds = [.. GinKinds, .. WorksKinds];

    /// <summary>Kachel im Atlas zu einer der Gruppe.</summary>
    public static int TileOf(int k) => Modern.Tile(ModernGroup.Draft, k);

    /// <summary>Zustand beim Anschauen, leer, wenn es nichts zu sagen gibt.</summary>
    public static string Info(IBlockAccess world, BlockPos pos, ushort id) => GinInfo(world, pos, id) ?? WorksInfo(world, pos, id) ?? "";

    // ---------------- Halfter ----------------

    /// <summary>Abstand, ab dem ein geführtes Tier nachkommt, und ab dem das Seil aus der Hand rutscht (Blöcke).</summary>
    public const double LeadFollow = 2.6, LeadBreakAway = 12;

    /// <summary>
    /// So viel Kraft gibt ein ausgewachsenes Tier am Göpel, gemessen wie Wasserrad und Windrotor (<see cref="Rotors"/>); 0 heißt, die Art zieht
    /// nicht und trägt kein Halfter.
    /// </summary>
    public static int Strength(EntityKind kind, byte variant) => !Livestock.IsAdult(variant) ? 0 : kind switch
    {
        EntityKind.Cattle => variant == Livestock.Male ? 6 : 5,
        EntityKind.Goat or EntityKind.Sheep or EntityKind.Pig => 2,
        _ => 0,
    };
}

/// <summary>Was ein Tier im Halfter gerade tut (geht übers Netz, neue nur hinten anfügen).</summary>
public enum DraftWork : byte
{
    None,
    Gin,  // läuft am Göpel im Kreis
    Plow, // zieht den Pflug
    Drill, Reaper, // zieht die Sämaschine, die Mähmaschine (FieldMachines)
}
