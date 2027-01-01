using Selfcraft.Core.Content;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

// Übergänge der Wiese: der Saum aus Halmen auf dem Boden daneben (TurfEdges) und wie hoch das Gras wo steht
public static partial class ChunkMesher
{
    /// <summary>Saum und Drehung für eine Oberseite neben Gras auf gleicher Höhe oder eine Stufe höher; 0 ohne. Auf Wegen, Bauten und unter Wasser gibt es keinen.</summary>
    private static (int Cover, int Turn) TurfEdgeAt(ushort[] blocks, int x, int y, int z, ushort id)
    {
        if (BlockIds.IsSward(id) || !(Soil.IsDirt(id) || MoreSands.IsSand(id) || MoreSands.IsGravel(id) || BlockRegistry.IsRock(id) || BlockIds.IsClimateGround(id) || BlockIds.IsPeat(id))) return default;
        ushort above = blocks[I(x, y + 1, z)];
        if (BlockRegistry.IsLiquid(above) || SnowLayers.Is(above)) return default;
        int sides = 0;
        for (int k = 0; k < 4; k++)
        {
            var (dx, dz) = TurfSides[k];
            ushort next = blocks[I(x + dx, y, z + dz)], over = blocks[I(x + dx, y + 1, z + dz)];
            if (BlockIds.IsSward(next) && !BlockRegistry.IsOpaque(over) && !SnowLayers.Is(over) || BlockIds.IsSward(over)) sides |= 1 << k;
        }
        if (sides == 0) return default;
        var (shape, turns) = TurfEdges.For(sides);
        return (BlockRegistry.TileTurf0 + shape, turns);
    }

    /// <summary>Wohin in der Welt +u, +v, −u und −v einer ungedrehten Oberseite zeigen (<see cref="FaceUv"/>).</summary>
    private static readonly (int X, int Z)[] TurfSides = [(1, 0), (0, 1), (-1, 0), (0, -1)];

    /// <summary>
    /// Wie üppig das Gras an dieser Stelle der Welt steht, 0 bis 1: weiche Flecken von etwa zwölf Blöcken, darin kleinere. Büschel würfelten ihre Höhe früher jedes für sich, damit
    /// sah eine Wiese überall gleich aus.
    /// </summary>
    internal static float Lushness(int x, int z)
    {
        float v = 0.56f + Patches(x, z, 13, 0x51a7) * 0.62f + Patches(x, z, 5, 0x51a9) * 0.3f;
        return System.Math.Clamp(v, 0, 1);
    }

    /// <summary>Weiches Rauschen −1 bis 1 auf einem Gitter von <paramref name="size"/> Blöcken; hängt nur an der Stelle.</summary>
    private static float Patches(int x, int z, int size, int salt)
    {
        int gx = (int)MathF.Floor((float)x / size), gz = (int)MathF.Floor((float)z / size);
        float tx = (x - gx * size) / (float)size, tz = (z - gz * size) / (float)size;
        tx = tx * tx * (3 - 2 * tx);
        tz = tz * tz * (3 - 2 * tz);
        float At(int ix, int iz) => (Gen.Hashing.Hash(salt, ix, 0, iz) & 0xffff) / 32767.5f - 1;
        float a = At(gx, gz), b = At(gx + 1, gz), c = At(gx, gz + 1), d = At(gx + 1, gz + 1);
        return a + (b - a) * tx + (c - a) * tz + (a - b - c + d) * tx * tz;
    }
}
