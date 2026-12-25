using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

// Wildnis, Gruppe Kleinformen: die Erde der Wurzelballen aus mehreren Blöcken als eine gerundete, kantige Masse statt eines Stapels Würfel
public static partial class ChunkMesher
{
    /// <summary>Wie weit die Ecken eines Wurzelballens zusätzlich verrückt sind (Blöcke nach jeder Seite), damit er rau statt glatt wirkt.</summary>
    public const float RoundedRoughness = 0.13f;

    /// <summary>
    /// Ein Ballen aus einem einzigen Block wäre voll gerundet nur noch eine spitze Pyramide, zu wenig gerundet ein Würfel: seine Ecken
    /// rücken jede verschieden weit ein, zwischen diesen Anteilen.
    /// </summary>
    public const float LoneRoundedLeast = 0.25f, LoneRoundedMost = 1.05f;

    /// <summary>
    /// Zeichnet die Erde eines Blocks vom Wurzelballen (seine Wurzeln kommen als Modell dazu). Jede offene
    /// Würfelfläche bleibt ein Viereck, aber ihre Ecken rücken dorthin, wo die Oberfläche zwischen den vollen und den leeren Feldern
    /// ringsum im Mittel liegt (<see cref="RoundedCorner"/>). Weil eine Ecke nur von den acht Feldern um sie herum und ihrer Stelle in der
    /// Welt abhängt, passen Nachbarblöcke lückenlos zusammen, auch über Chunk-Grenzen, und wer einen Block herausschlägt, sieht den Rest
    /// des Ballens wieder gerundet.
    /// </summary>
    private static void AddRounded(MeshData m, MeshData liquid, LightRegion region, int x, int y, int z, ChunkPos pos)
    {
        var blocks = region.Blocks;
        int wx = pos.X * S + x, wy = pos.Y * S + y, wz = pos.Z * S + z;
        int tile = BlockRegistry.TileDetail0 + BlockRegistry.DetailRoots;
        bool alone = true;
        foreach (var face in Faces) alone &= !BlockIds.IsRounded(blocks[I(x + face.Nx, y + face.Ny, z + face.Nz)]);
        AddWaterline(liquid, region, x, y, z, pos);
        Span<(float X, float Y, float Z)> p = stackalloc (float, float, float)[4];
        Span<(float U, float V)> uv = stackalloc (float, float)[4];
        Span<int> ao = stackalloc int[4];
        for (int f = 0; f < 6; f++)
        {
            var face = Faces[f];
            ushort next = blocks[I(x + face.Nx, y + face.Ny, z + face.Nz)];
            // Unterseiten auf dem Boden sieht nie jemand; gegen Erde an der Seite kann durch das Verrücken eine Fuge offen stehen
            if (BlockIds.IsRounded(next) || BlockRegistry.IsOpaque(next) && (face.Ny != 0 || BlockRegistry.IsRock(next))) continue;
            for (int c = 0; c < 4; c++)
            {
                int cx = face.Corners[c * 3], cy = face.Corners[c * 3 + 1], cz = face.Corners[c * 3 + 2];
                p[c] = RoundedCorner(blocks, x + cx, y + cy, z + cz, wx + cx, wy + cy, wz + cz, alone);
                uv[c] = face.Ny != 0 ? (cx, cz) : face.Nx != 0 ? (cz, 1 - cy) : (cx, 1 - cy);
                ao[c] = RoundedShadow(blocks, x, y, z, face.Nx, face.Ny, face.Nz, cx * 2 - 1, cy * 2 - 1, cz * 2 - 1);
            }
            var light = ModelLight(region, x, y, z);
            // zwei Dreiecke mit eigener Neigung, geteilt an der kürzeren Diagonale: so entstehen Bruchflächen
            bool other = Far(p[0], p[2]) > Far(p[1], p[3]);
            Triangle(m, p, uv, ao, other ? 1 : 0, other ? 2 : 1, other ? 3 : 2);
            Triangle(m, p, uv, ao, other ? 1 : 0, other ? 3 : 2, other ? 0 : 3);

            void Triangle(MeshData mesh, Span<(float X, float Y, float Z)> at, Span<(float U, float V)> tex, Span<int> shadow, int a, int b, int c)
            {
                var (ux, uy, uz) = (at[b].X - at[a].X, at[b].Y - at[a].Y, at[b].Z - at[a].Z);
                var (vx, vy, vz) = (at[c].X - at[a].X, at[c].Y - at[a].Y, at[c].Z - at[a].Z);
                float nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx, len = MathF.Sqrt(nx * nx + ny * ny + nz * nz);
                if (len < 1e-5f) return;
                (nx, ny, nz) = (nx / len, ny / len, nz / len);
                float shade = nx * nx * 0.8f + nz * nz * 0.7f + ny * ny * (ny >= 0 ? 1f : 0.55f);
                int first = mesh.VertexCount;
                foreach (int k in (ReadOnlySpan<int>)[a, b, c])
                {
                    var (sky, block) = light(at[k].X - x, at[k].Y - y, at[k].Z - z, face.Nx, face.Ny, face.Nz);
                    AddVertex(mesh, at[k].X, at[k].Y, at[k].Z, nx, ny, nz, tex[k].U, tex[k].V, tile, false, shade * AoLevels[shadow[k]], sky, block);
                }
                mesh.Indices.Add(first); mesh.Indices.Add(first + 2); mesh.Indices.Add(first + 1);
            }
        }

        static float Far((float X, float Y, float Z) a, (float X, float Y, float Z) b) =>
            (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z);
    }

    /// <summary>
    /// Steht der Block im flachen Wasser, reicht dessen Oberfläche durch sein Feld hindurch: der Ballen füllt es nicht aus und schneidet sie
    /// selbst ab. Sonst liefe die Wasserlinie in Blockstufen um ihn herum.
    /// </summary>
    private static void AddWaterline(MeshData liquid, LightRegion region, int x, int y, int z, ChunkPos pos)
    {
        var blocks = region.Blocks;
        bool Surface(int nx, int nz) => blocks[I(nx, y, nz)] is var n && (BlockRegistry.IsStillWater(n) || IceFloes.Is(n)) && !BlockRegistry.IsLiquid(blocks[I(nx, y + 1, nz)]);
        if (!Surface(x - 1, z) && !Surface(x + 1, z) && !Surface(x, z - 1) && !Surface(x, z + 1)) return;
        float top = BlockRegistry.LiquidHeight(BlockIds.Water);
        int first = liquid.VertexCount;
        AddFace(liquid, region, x, y, z, 0, BlockRegistry.Get(BlockIds.Water), liquidTop: false, pos: pos, tops: (top, top, top, top));
        for (int i = first; i < liquid.VertexCount; i++) liquid.Tints[i] = 0; // steht still
    }

    private static bool IsMass(ushort id) => BlockIds.IsRounded(id) || BlockRegistry.IsOpaque(id);

    /// <summary>
    /// Verrückte Ecke eines Wurzelballens: Mittel der Kantenmitten zwischen vollen und leeren Feldern um den Gitterpunkt (nach außen gewölbte
    /// Ecken rücken hinein, einspringende heraus, ebene Flächen bleiben), dazu etwas Zufall. Wo der Ballen auf dem Boden steht, zählt der Boden
    /// wie seine Fortsetzung nach unten, sonst würde er dort auseinanderlaufen; die Ecke bleibt auf Bodenhöhe.
    /// </summary>
    private static (float X, float Y, float Z) RoundedCorner(ushort[] blocks, int x, int y, int z, int wx, int wy, int wz, bool alone)
    {
        Span<bool> full = stackalloc bool[8]; // Bit 0 = +X, Bit 1 = +Z, Bit 2 = oben
        bool stands = false, ground = false;
        for (int k = 4; k < 8; k++)
        {
            ushort id = blocks[I(x - 1 + (k & 1), y, z - 1 + (k >> 1 & 1))];
            stands |= BlockIds.IsRounded(id);
            full[k] = IsMass(id);
        }
        for (int k = 0; k < 4; k++)
        {
            ushort id = blocks[I(x - 1 + (k & 1), y - 1, z - 1 + (k >> 1 & 1))];
            bool soil = BlockRegistry.IsOpaque(id);
            ground |= soil && stands;
            full[k] = soil && stands ? full[k + 4] : soil || BlockIds.IsRounded(id);
        }
        float dx = 0, dy = 0, dz = 0;
        int cuts = 0;
        for (int k = 0; k < 8; k++)
        for (int axis = 0; axis < 3; axis++)
        {
            int j = k | 1 << axis;
            if (j == k || full[j] == full[k]) continue;
            cuts++;
            if (axis != 0) dx += (k & 1) - 0.5f;
            if (axis != 1) dz += (k >> 1 & 1) - 0.5f;
            if (axis != 2) dy += (k >> 2 & 1) - 0.5f;
        }
        if (cuts == 0) return (x, y, z);
        float Rough(int salt) => ((float)Gen.Hashing.Unit(0x3f11 + salt, wx, wy, wz) * 2 - 1) * RoundedRoughness;
        float move = (alone ? LoneRoundedLeast + (LoneRoundedMost - LoneRoundedLeast) * (float)Gen.Hashing.Unit(0x3f14, wx, wy, wz) : 1) / cuts;
        return (x + dx * move + Rough(0), ground ? y - 0.02f : y + dy * move + Rough(1), z + dz * move + Rough(2));
    }

    /// <summary>Eckenschatten 0 bis 3 wie bei vollen Blöcken, nur dass auch der Ballen selbst Schatten wirft.</summary>
    private static int RoundedShadow(ushort[] blocks, int x, int y, int z, int nx, int ny, int nz, int sx, int sy, int sz)
    {
        int ox = x + nx, oy = y + ny, oz = z + nz;
        bool a, b;
        if (nx != 0) (a, b) = (Mass(0, sy, 0), Mass(0, 0, sz));
        else if (ny != 0) (a, b) = (Mass(sx, 0, 0), Mass(0, 0, sz));
        else (a, b) = (Mass(sx, 0, 0), Mass(0, sy, 0));
        bool corner = Mass(nx != 0 ? 0 : sx, ny != 0 ? 0 : sy, nz != 0 ? 0 : sz);
        return a && b ? 0 : 3 - ((a ? 1 : 0) + (b ? 1 : 0) + (corner ? 1 : 0));

        bool Mass(int dx, int dy, int dz) => IsMass(blocks[I(ox + dx, oy + dy, oz + dz)]);
    }
}
