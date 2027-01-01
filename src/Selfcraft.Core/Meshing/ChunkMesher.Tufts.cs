using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

// Hohes Gras: gezeichnete Büschel auf wenigen Flächen, ein Bildpunkt genau 1/32 Block (GrassTufts)
public static partial class ChunkMesher
{
    /// <summary>Aufrechte Flächen eines Büschels; über einem Block Höhe steht je eine darüber. Nah liegt dazu eine am Boden.</summary>
    public const int TuftSheets = 3;

    /// <summary>So weit (Blöcke) steht ein Büschel höchstens neben der Mitte seines Blocks.</summary>
    private const float TuftStray = 0.24f;

    /// <summary>So stark (Bogenmaß) neigt sich eine Fläche nach außen, mindestens und höchstens, und was über einem Block liegt noch dazu.</summary>
    private const float TuftLeanLeast = 0.04f, TuftLeanMost = 0.42f, TuftBend = 0.25f;

    /// <summary>
    /// Ein Büschel öffnet sich wie ein Kelch: Seine Flächen stehen um die Mitte und neigen sich verschieden weit nach außen, darum sieht man auch von oben Halme. Stand,
    /// Höhe, Drehung und Zeichnungen hängen am Ort. Keine Fläche ist gestreckt, auch geneigt bleiben ihre Bildpunkte quadratisch.
    /// In der Ferne stehen dieselben Flächen, nur die am Boden fehlt: Weniger davon fiele als Grenze auf.
    /// </summary>
    private static void AddTuft(MeshData m, int x, int y, int z, BlockDef def, ChunkPos pos, bool far, float sky, float block)
    {
        const float dot = 1f / TextureAtlas.TileSize;
        ulong hash = Gen.Hashing.Hash(0x6a55, pos.X * S + x, pos.Y * S + y, pos.Z * S + z), more = Gen.Hashing.Hash(0x6a57, pos.X * S + x, pos.Y * S + y, pos.Z * S + z);
        // Hoch und niedrig wächst in Flecken (Lushness), darin würfelt jedes Büschel nur noch ein wenig
        float lush = Lushness(pos.X * S + x, pos.Z * S + z) + ((hash & 0xffff) / 65535f - 0.5f) * 0.5f;
        int tallest = System.Math.Clamp((int)(lush * GrassTufts.Heights.Length), 0, GrassTufts.Heights.Length - 1);
        float cx = x + 0.5f + ((hash >> 16 & 0xffff) / 32767.5f - 1) * TuftStray, cz = z + 0.5f + ((hash >> 32 & 0xffff) / 32767.5f - 1) * TuftStray, turn = (hash >> 48) / 65535f * MathF.Tau;
        Span<float> c = stackalloc float[12], uv = stackalloc float[8];
        for (int k = 0; k < TuftSheets; k++)
        {
            uint own = (uint)(more >> k * 21) & 0x1fffff; // 21 Bit je Fläche
            float r1 = (own & 31) / 31f, r2 = (own >> 5 & 31) / 31f, r3 = (own >> 10 & 31) / 31f;
            bool mirror = (own >> 15 & 1) == 1;
            int drawing = (int)(own >> 16 & 1), height = System.Math.Max(0, tallest - (k == 0 ? 0 : (int)(own >> 17 & 3))), rows = GrassTufts.Heights[height]; // die erste trägt die volle Höhe
            float angle = turn + k * MathF.Tau / TuftSheets + (r1 - 0.5f) * 1.5f;
            float ox = MathF.Cos(angle), oz = MathF.Sin(angle); // nach außen; quer dazu liegt die Fläche
            float side = (r2 - 0.5f) * 0.24f, place = 0.03f + 0.15f * r3, lean = TuftLeanLeast + (TuftLeanMost - TuftLeanLeast) * r2;
            float ax = cx + ox * place - oz * side, az = cz + oz * place + ox * side, ay = y; // Mitte der Unterkante
            float u0 = mirror ? 1 : 0, u1 = 1 - u0, shade = 1 - 0.03f * k;
            for (int part = 0; part * TextureAtlas.TileSize < rows; part++)
            {
                float high = System.Math.Min(TextureAtlas.TileSize, rows - part * TextureAtlas.TileSize) * dot, tilt = lean + (part == 0 ? 0 : TuftBend);
                float bx = ax + ox * MathF.Sin(tilt) * high, bz = az + oz * MathF.Sin(tilt) * high, by = ay + MathF.Cos(tilt) * high;
                (c[0], c[1], c[2]) = (ax + oz / 2, ay, az - ox / 2);
                (c[3], c[4], c[5]) = (bx + oz / 2, by, bz - ox / 2);
                (c[6], c[7], c[8]) = (bx - oz / 2, by, bz + ox / 2);
                (c[9], c[10], c[11]) = (ax - oz / 2, ay, az + ox / 2);
                (uv[0], uv[1], uv[2], uv[3], uv[4], uv[5], uv[6], uv[7]) = (u0, 1, u0, 1 - high, u1, 1 - high, u1, 1);
                AddQuad(m, c, uv, 0, 1, 0, GrassTufts.Tile(drawing, height, part), def.SeasonTinted, shade, sky, block, twoSided: true);
                (ax, ay, az) = (bx, by, bz);
            }
        }
        if (far) return;
        // Einige Halme liegen um den Fuß am Boden, sonst endete das Büschel in einer geraden Kante. Der Rand der Kachel ist leer und bleibt weg
        const float reach = 12 * dot, lift = 0.03f;
        float fx = MathF.Cos(turn) * reach, fz = MathF.Sin(turn) * reach, fy = y + lift;
        (c[0], c[1], c[2]) = (cx - fx + fz, fy, cz - fz - fx);
        (c[3], c[4], c[5]) = (cx - fx - fz, fy, cz - fz + fx);
        (c[6], c[7], c[8]) = (cx + fx - fz, fy, cz + fz + fx);
        (c[9], c[10], c[11]) = (cx + fx + fz, fy, cz + fz - fx);
        const float near = 0.5f - reach, away = 0.5f + reach;
        (uv[0], uv[1], uv[2], uv[3], uv[4], uv[5], uv[6], uv[7]) = (near, near, near, away, away, away, away, near);
        AddQuad(m, c, uv, 0, 1, 0, GrassTufts.FootTile((int)(more >> 63)), def.SeasonTinted, 1, sky, block, twoSided: true);
    }
}
