using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Schornsteinblock (<see cref="Shapes.IsChimney"/>) im Chunk-Netz: außen die Seiten des vollen Blocks, oben und unten ein Rahmen um das
/// quadratische Loch, innen rußige Wände. Steht nichts Festes darüber, trägt er oben einen Kranz, eine vorstehende Lage Steine. Licht fällt von der
/// Mündung und von unten in den Zug und wird mit jedem Block schwächer; die Räume darunter hellt es nicht auf.
/// </summary>
public static partial class ChunkMesher
{
    /// <summary>Der Zug reicht in X und Z von … bis … (Blöcke).</summary>
    private const float BoreFrom = Models.ChimneyWall / 16f, BoreTo = 1 - BoreFrom;

    /// <summary>Der Kranz beginnt in dieser Höhe und steht so weit vor (Blöcke).</summary>
    private const float CrownFrom = 1 - Models.CrownHeight / 16f, CrownOut = Models.CrownOut / 16f;

    /// <summary>Was ein Block Zug vom Licht übrig lässt, wie weit das Netz ihm folgt, wie dunkel der Ruß die Wände macht und wie dunkel den Rand der Mündung.</summary>
    private const float BoreLight = 0.55f, SootWall = 0.5f, SootRim = 0.55f;
    private const int BoreReach = 8;

    private static void AddChimney(MeshData m, LightRegion region, int x, int y, int z, ushort id, ChunkPos pos)
    {
        var def = BlockRegistry.Get(Shapes.MaterialOf(id)); // Kachel, Schatten und Licht wie beim vollen Block
        var blocks = region.Blocks;
        ushort above = blocks[I(x, y + 1, z)], below = blocks[I(x, y - 1, z)];
        bool crown = !BlockRegistry.IsSolid(above);
        float x0 = 0, x1 = 1, z0 = 0, z1 = 1; // Umriss des Kranzes
        if (crown)
        {
            // Wo etwas Festes daneben steht, bleibt der Kranz bündig: Seine Oberseite läge sonst in derselben Ebene wie die des Nachbarn
            if (Free(0, -1)) z0 = -CrownOut;
            if (Free(0, 1)) z1 = 1 + CrownOut;
            if (Free(-1, 0) && Free(-1, -1) && Free(-1, 1)) x0 = -CrownOut;
            if (Free(1, 0) && Free(1, -1) && Free(1, 1)) x1 = 1 + CrownOut;
        }
        for (int f = 2; f < 6; f++)
        {
            var face = Faces[f];
            bool alongX = face.Nx == 0;
            float plane = f switch { 2 => x1, 3 => x0, 4 => z1, _ => z0 }, from = alongX ? x0 : z0, to = alongX ? x1 : z1;
            bool hidden = Hidden(region, I(x + face.Nx, y, z + face.Nz), f), flush = plane is 0 or 1;
            if (!hidden && !crown) AddFace(m, region, x, y, z, f, def, liquidTop: false, pos: pos);
            if (!crown) continue;
            if (!hidden) Upright(f, face.Nx + face.Nz > 0 ? 1 : 0, 0, 1, 0, CrownFrom);
            if (!hidden || !flush) Upright(f, plane, from, to, CrownFrom, 1);
            if (flush) continue;
            // Unterseite der vorstehenden Lage, mit dem Licht der Wand, vor der sie steht
            float wall = face.Nx + face.Nz > 0 ? 1 : 0;
            Span<Vec3d> under = alongX
                ? [new(from, CrownFrom, plane), new(to, CrownFrom, plane), new(1, CrownFrom, wall), new(0, CrownFrom, wall)]
                : [new(plane, CrownFrom, from), new(plane, CrownFrom, to), new(wall, CrownFrom, 1), new(wall, CrownFrom, 0)];
            Quad(1, def.TileBottom, under, (p, _) => BorderLight(region, x, y, z, f, (float)(alongX ? p.X : p.Z), CrownFrom));
        }
        if (!Hidden(region, I(x, y + 1, z), 0) && !Shapes.IsChimney(above)) Frame(0, 1, x0, x1, z0, z1);
        if (!Hidden(region, I(x, y - 1, z), 1) && !Shapes.IsChimney(below)) Frame(1, 0, 0, 1, 0, 1);

        // Die Wände des Zugs sehen zu seiner Mitte hin
        var (top, bottom) = (BoreAt(region, x, y, z, 1), BoreAt(region, x, y, z, 0));
        for (int f = 2; f < 6; f++)
        {
            float at = f is 2 or 4 ? BoreFrom : BoreTo;
            Span<Vec3d> wall = f < 4
                ? [new(at, 0, BoreFrom), new(at, 0, BoreTo), new(at, 1, BoreTo), new(at, 1, BoreFrom)]
                : [new(BoreFrom, 0, at), new(BoreTo, 0, at), new(BoreTo, 1, at), new(BoreFrom, 1, at)];
            Quad(f, def.TileSide, wall, (p, _) => (SootWall, p.Y > 0.5 ? top.Sky : bottom.Sky, p.Y > 0.5 ? top.Block : bottom.Block));
        }

        bool Free(int dx, int dz) => !BlockRegistry.IsSolid(blocks[I(x + dx, y, z + dz)]);

        // Stück einer Wandseite: Ebene, von … bis … längs der Wand und in der Höhe
        void Upright(int f, float plane, float from, float to, float low, float high)
        {
            bool alongX = f > 3;
            Vec3d P(float u, float v) => alongX ? new(u, v, plane) : new(plane, v, u);
            Span<Vec3d> at = [P(from, low), P(to, low), P(to, high), P(from, high)];
            Quad(f, def.TileSide, at, (p, _) => BorderLight(region, x, y, z, f, (float)(alongX ? p.X : p.Z), (float)p.Y));
        }

        // Rahmen um das Loch, auf Gehrung: So liegt keine Ecke mitten auf einer Kante. Am Loch ist er verrußt
        void Frame(int f, float plane, float ax, float bx, float az, float bz)
        {
            Span<Vec3d> outer = [new(ax, plane, az), new(bx, plane, az), new(bx, plane, bz), new(ax, plane, bz)];
            Span<Vec3d> inner = [new(BoreFrom, plane, BoreFrom), new(BoreTo, plane, BoreFrom), new(BoreTo, plane, BoreTo), new(BoreFrom, plane, BoreTo)];
            for (int k = 0; k < 4; k++)
            {
                Span<Vec3d> at = [outer[k], outer[(k + 1) % 4], inner[(k + 1) % 4], inner[k]];
                Quad(f, f == 0 ? def.TileTop : def.TileBottom, at, (p, c) =>
                {
                    var (shade, sky, blk) = BorderLight(region, x, y, z, f, (float)p.X, (float)p.Z);
                    return (c > 1 ? shade * SootRim : shade, sky, blk);
                });
            }
        }

        // Viereck auf einer Seite; die Kachel liegt wie beim vollen Block, light gibt Schatten und Licht je Ecke
        void Quad(int f, int plain, ReadOnlySpan<Vec3d> at, Func<Vec3d, int, (float Shade, float Sky, float Block)> light)
        {
            var face = Faces[f];
            var (tile, turn, mirror) = Varied(plain, f, pos, x, y, z);
            int b = m.VertexCount;
            for (int c = 0; c < 4; c++)
            {
                var p = at[c];
                var (tu, tv) = FaceUv(f, (float)p.X, (float)p.Y, (float)p.Z, turn, mirror);
                var (shade, sky, blk) = light(p, c);
                AddVertex(m, x + (float)p.X, y + (float)p.Y, z + (float)p.Z, face.Nx, face.Ny, face.Nz, tu, tv, tile, def.SeasonTinted, face.Shade * shade, sky, blk);
            }
            // Godot zeichnet Dreiecke im Uhrzeigersinn als Vorderseite
            Vec3d s = at[1] - at[0], t = at[2] - at[0];
            double turned = (s.Y * t.Z - s.Z * t.Y) * face.Nx + (s.Z * t.X - s.X * t.Z) * face.Ny + (s.X * t.Y - s.Y * t.X) * face.Nz;
            var (one, two) = turned > 0 ? (2, 1) : (1, 2);
            m.Indices.Add(b); m.Indices.Add(b + one); m.Indices.Add(b + two);
            (one, two) = turned > 0 ? (3, 2) : (2, 3);
            m.Indices.Add(b); m.Indices.Add(b + one); m.Indices.Add(b + two);
        }
    }

    /// <summary>Licht im Zug an der Ober- (1) oder Unterkante (0) des Blocks: von der Mündung herab und aus dem Raum darunter herauf, das hellere zählt.</summary>
    private static (float Sky, float Block) BoreAt(LightRegion region, int x, int y, int z, int edge)
    {
        float sky = 0, blk = 0;
        for (int dir = -1; dir <= 1; dir += 2)
        {
            int n = 1;
            while (n <= BoreReach && Shapes.IsChimney(region.Blocks[I(x, y + dir * n, z)])) n++;
            if (n > BoreReach) continue;
            int end = I(x, y + dir * n, z);
            if (region.OpacityAt(end) >= LightRegion.MaxLight) continue;
            float left = MathF.Pow(BoreLight, dir > 0 ? n - edge : n - 1 + edge) / LightRegion.MaxLight;
            sky = MathF.Max(sky, region.Sky[end] * left);
            blk = MathF.Max(blk, region.Block[end] * left);
        }
        return (sky, blk);
    }

    /// <summary>Schatten und Licht der vollen Blockseite f am Punkt (u, v), zwischen ihren vier Ecken gemittelt; daneben zählt der Rand.</summary>
    private static (float Shade, float Sky, float Block) BorderLight(LightRegion region, int x, int y, int z, int f, float u, float v)
    {
        var (axis, _, ua, va) = ChiselDirs[f];
        (u, v) = (System.Math.Clamp(u, 0, 1), System.Math.Clamp(v, 0, 1));
        float shade = 0, sky = 0, blk = 0;
        Span<int> corner = stackalloc int[3];
        for (int k = 0; k < 4; k++)
        {
            int cu = k & 1, cv = k >> 1;
            float weight = (cu == 1 ? u : 1 - u) * (cv == 1 ? v : 1 - v);
            if (weight <= 0) continue;
            corner[axis] = 0; corner[ua] = cu; corner[va] = cv;
            var (ao, s, l) = CornerLight(region, x, y, z, f, corner[0], corner[1], corner[2]);
            shade += weight * AoLevels[ao]; sky += weight * s; blk += weight * l;
        }
        return (shade, sky, blk);
    }
}
