using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Erz im Gestein seiner Umgebung: Ein Erzblock hat kein eigenes Gestein in der Kennung. Beim Bau der Flächen sucht er das häufigste Gestein ringsum, seine
/// Fläche entsteht wie die eines solchen Blocks (samt Drehung, Verwitterung und Rostflecken), und das Erz liegt als durchsichtige Kachel darüber
/// (<see cref="Minerals.Cover"/>, <see cref="MeshData.Covers"/>). So steckt Limonit in Sandstein und Malachit in Kreide, ohne Blöcke je Gestein.
/// </summary>
public static partial class ChunkMesher
{
    /// <summary>So viele Blöcke weit sucht Erz nach Gestein, mitten in dicken Flözen; weiter draußen gilt grauer Stein (vorläufig, Claude).</summary>
    private const int HostReach = 4;

    /// <summary>
    /// Das Gestein, in dem ein Block steckt: das häufigste im kleinsten Würfel ringsum, der überhaupt welches enthält. Gestein auf gleicher Höhe zählt
    /// doppelt, denn Schichten liegen flach. Bei Gleichstand gilt die Reihenfolge von <see cref="BlockRegistry.StainedRocks"/>.
    /// </summary>
    private static ushort HostRock(ushort[] blocks, int x, int y, int z)
    {
        Span<int> found = stackalloc int[BlockRegistry.StainedRocks.Length];
        for (int r = 1; r <= HostReach; r++)
        {
            int best = -1;
            for (int dy = -r; dy <= r; dy++)
            for (int dz = -r; dz <= r; dz++)
            {
                int step = System.Math.Abs(dy) == r || System.Math.Abs(dz) == r ? 1 : 2 * r; // nur die Schale, innen war nichts
                for (int dx = -r; dx <= r; dx += step)
                {
                    ushort id = blocks[I(x + dx, y + dy, z + dz)];
                    if (!BlockRegistry.IsRock(id)) continue;
                    int k = Array.IndexOf(BlockRegistry.StainedRocks, id);
                    if (k < 0) continue;
                    found[k] += dy == 0 ? 2 : 1;
                    if (best < 0) best = k;
                }
            }
            if (best < 0) continue;
            best = 0;
            for (int k = 1; k < found.Length; k++)
                if (found[k] > found[best]) best = k;
            return BlockRegistry.StainedRocks[best];
        }
        return BlockIds.Stone;
    }

    /// <summary>Für Tests: das Gestein, das ein Erzblock an dieser Stelle des Chunks zeigt.</summary>
    public static ushort HostRockAt(LightRegion region, int x, int y, int z) => HostRock(region.Blocks, x, y, z);

    /// <summary>Welches Bild der Kohle an dieser Seite liegt: je Seite und Stelle der Welt eine andere Abwandlung, alle passen aneinander.</summary>
    private static int SeamCover(ushort coal, int f, ChunkPos pos, int x, int y, int z) =>
        Minerals.SeamCover(coal, f < 2, (int)(Gen.Hashing.Hash(0x5ea3 + f, pos.X * S + x, pos.Y * S + y, pos.Z * S + z) % Minerals.SeamSides));

    /// <summary>Legt die Kachel <paramref name="cover"/> über die vier Ecken ab <paramref name="first"/>.</summary>
    internal static void AddCover(MeshData m, int first, int cover)
    {
        while (m.Covers.Count < first) m.Covers.Add(0);
        for (int c = 0; c < 4; c++) m.Covers.Add(cover);
    }
}
