using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Vorrat (Bronzezeit, Wunsch des Nutzers vom 23.12.2026): Was du im Sommer hast, hält über den Winter. Salz kommt aus Steinsalz oder aus
/// eingekochtem Meerwasser (Larder.Salt.cs) und pökelt Fleisch, Fisch und Gemüse im Fass; im Rauch (Larder.Smoke.cs) hält Fleisch und Fisch ohne
/// Salz, mit beidem am längsten. Schon in der Steinzeit trocknet beides an der Luft (Larder.Drying.cs). Zahlen vorläufig (Entwurf von Claude).
/// </summary>
public static partial class Larder
{
    // Kacheln der Gruppe (0–39)
    public const int SaltTiles = 0, SmokeTiles = 20;

    /// <summary>Blöcke der Gruppe, je Teil 64.</summary>
    public const ushort SaltBlocks = BlockIds.LarderFrom, SmokeBlocks = BlockIds.LarderFrom + 64;

    public static readonly ModernKind[] Kinds = [.. SaltKinds, .. SmokeKinds, .. DryKinds];

    /// <summary>Kachel im Atlas zu einer der Gruppe.</summary>
    public static int TileOf(int k) => Modern.Tile(ModernGroup.Larder, k);

    /// <summary>Zustand beim Anschauen, leer, wenn es nichts zu sagen gibt.</summary>
    public static string Info(IBlockAccess world, BlockPos pos, ushort id) => SaltInfo(world, pos, id) ?? SmokeInfo(world, pos, id) ?? "";

    /// <summary>
    /// Haltbarkeit des Haltbargemachten wie <see cref="Items.Farming.Perish"/> (Spielstunden frisch, Stunden am Verderben, Verdorbenes je Stück);
    /// null für alles andere.
    /// </summary>
    public static (double FreshHours, double TransitionHours, double Rot)? Keeps(ushort item) => SaltKeeps(item) ?? SmokeKeeps(item) ?? DryKeeps(item);
}
