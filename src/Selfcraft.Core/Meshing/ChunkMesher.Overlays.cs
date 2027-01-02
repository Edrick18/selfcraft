using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Auflagen auf Blockflächen (<see cref="Overlays"/>) im Chunk-Netz. Sie bekommen keine eigenen Flächen: Die Ecken der Blockseite tragen im Fach
/// <see cref="MeshData.Covers"/> die Kennung des Bilds, seinen Farbton und seine Lage, und der Shader mischt es über die Kachel, wie beim Erz auf dem Gestein. Darum flimmert
/// nichts, Licht, Eckschatten und Nässe stimmen von selbst, und das Netz wird nicht größer. Weil das für jede Fläche gilt, die der Block zeichnet, folgt die Auflage auch
/// Stufen, Halbblöcken und gemeißelten Formen.
///
/// Nur Reliefs haben einen Körper: Aus ihrem Höhenbild entstehen in der Nähe flache Stufen mit der Kachel des Blocks.
/// </summary>
public static partial class ChunkMesher
{
    /// <summary>Kennungen im Fach <see cref="MeshData.Covers"/>: über allen Kacheln, unter <see cref="GrowthFrom"/>.</summary>
    public const int OverlayFrom = 32000;

    /// <summary>So hoch steht eine Stufe eines Reliefs vor der Wand (Blöcke).</summary>
    public const float ReliefStep = 0.026f;

    /// <summary>Kennung aus Bild, Farbton und Lage (Vierteldrehungen, +4 gespiegelt) gegenüber der Kachel darunter.</summary>
    public static int OverlayCode(int image, int hue, int pose) => OverlayFrom + ((image - 1) * Overlays.HueCount + hue) * 8 + pose;

    /// <summary>Bild, Farbton und Lage aus einer Kennung; null, wenn es keine Auflage ist.</summary>
    public static (int Image, int Hue, int Pose)? OverlayOf(int code)
    {
        int k = code - OverlayFrom;
        return k < 0 || k >= Overlays.ImageCount * Overlays.HueCount * 8 ? null : (k / (Overlays.HueCount * 8) + 1, k / 8 % Overlays.HueCount, k & 7);
    }

    /// <summary>Kennungen der Mosaike und des Parketts, zwischen den Kacheln und den übrigen Auflagen.</summary>
    public const int MosaicFrom = 21000, MosaicSlots = 8192, ParquetFrom = 30000;

    /// <summary>Kennung eines Felds Parkett: seine Kachel, sein Holz, seine Lage.</summary>
    public static int ParquetCode(int tile, int wood, int pose) => ParquetFrom + (tile * Content.HearthIds.Woods + wood) * 8 + pose;

    /// <summary>Kachel (ab 0), Holz und Lage aus einer Kennung; null, wenn es kein Parkett ist.</summary>
    public static (int Tile, int Wood, int Pose)? ParquetOf(int code)
    {
        int k = code - ParquetFrom;
        return k < 0 || k >= Content.Parquet.TileCount * Content.HearthIds.Woods * 8 ? null : (k / (Content.HearthIds.Woods * 8), k / 8 % Content.HearthIds.Woods, k & 7);
    }

    /// <summary>
    /// Was unter dieser Kennung auf der Kachel liegt, als Bild in deren Lage: für alles, was die Fläche ohne den Shader zeichnet (Symbole). Bei einer Kachel ist es die Kachel.
    /// </summary>
    public static byte[] CoverImage(int code)
    {
        if (ParquetOf(code) is not var (tile, wood, pose)) return TextureAtlas.BuildTileRgba(code);
        const int N = TextureAtlas.TileSize;
        var grey = TextureAtlas.BuildTileRgba(Content.HearthTiles.Tile(tile));
        var (r, g, b) = Content.Parquet.WoodRgb[wood];
        var image = new byte[grey.Length];
        for (int y = 0; y < N; y++)
        for (int x = 0; x < N; x++)
        {
            var (u, v) = Posed(pose, (x + 0.5f) / N, (y + 0.5f) / N);
            int from = ((int)(v * N) * N + (int)(u * N)) * 4, to = (y * N + x) * 4;
            double share = (double)grey[from] / Content.HearthTiles.Neutral;
            (image[to], image[to + 1], image[to + 2], image[to + 3]) = (Lit(r), Lit(g), Lit(b), 255);
            byte Lit(byte c) => (byte)System.Math.Min(255, c * share);
        }
        return image;
    }

    private static int CodeOf(ushort[] six, int side, int pose, int x, int y, int z)
    {
        ushort entry = six[side];
        if (Content.Mosaics.Is(entry)) return Content.Mosaics.PictureAt(six, side) is { } picture ? MosaicFrom + MosaicShelf.Place(Laid(picture, pose)) : 0;
        return Content.Parquet.Is(entry) ? ParquetCode(Content.Parquet.TileAt(entry, side, x, y, z), Overlays.HueOf(entry), pose) : OverlayCode(Overlays.ImageOf(entry), Overlays.HueOf(entry), pose);
    }

    /// <summary>Das Mosaik, wie es in der Lage der Kachel darunter liegt: Der Shader liest es dann ohne Drehen.</summary>
    private static byte[] Laid(byte[] picture, int pose)
    {
        const int N = Content.Mosaics.Side;
        if (pose == 0) return picture;
        var laid = new byte[picture.Length];
        for (int y = 0; y < N; y++)
        for (int x = 0; x < N; x++)
        {
            var (u, v) = Posed(pose, (x + 0.5f) / N, (y + 0.5f) / N);
            laid[y * N + x] = picture[(int)(v * N) * N + (int)(u * N)];
        }
        return laid;
    }

    private static (float U, float V) Posed(int pose, float u, float v)
    {
        if (pose >= 4) u = 1 - u;
        for (int r = 0; r < (pose & 3); r++) (u, v) = (v, 1 - u);
        return (u, v);
    }

    private static (float U, float V) Unposed(int pose, float u, float v)
    {
        for (int r = 0; r < (pose & 3); r++) (u, v) = (1 - v, u);
        return (pose >= 4 ? 1 - u : u, v);
    }

    /// <summary>Seite (wie in <see cref="Overlays"/>) zu einer Normalen; die geneigte einer bewachsenen Stufe zählt als Seite.</summary>
    private static int SideOf(float nx, float ny, float nz) => nx > 0.1f ? 0 : nx < -0.1f ? 1 : nz > 0.1f ? 4 : nz < -0.1f ? 5 : ny > 0 ? 2 : 3;

    /// <summary>Reihenfolge der Seiten im Zeichner (oben, unten, +X, −X, +Z, −Z) zu der in <see cref="Overlays"/>.</summary>
    private static readonly int[] FaceOfSide = [2, 3, 0, 1, 4, 5];

    /// <summary>Legt die Auflagen des Blocks auf die eben gebauten Ecken <paramref name="first"/> bis <paramref name="end"/>.</summary>
    /// <param name="reliefs">In der Nähe bekommen Reliefs ihren Körper, weiter weg genügt das Bild mit Licht und Schatten.</param>
    private static void AddOverlays(MeshData m, int first, int end, LightRegion region, ushort[] six, int x, int y, int z, bool reliefs)
    {
        // Wie liegt das Bild gegenüber der Kachel? Jede Kachel darf gedreht und gespiegelt sein; die Lage, die an allen Ecken der Seite stimmt, ist die richtige
        Span<int> fits = stackalloc int[Overlays.Faces], seen = stackalloc int[Overlays.Faces];
        fits.Fill(0xFF);
        seen.Fill(-1);
        for (int i = first; i < end; i++)
        {
            int side = SideOf(m.Normals[i * 3], m.Normals[i * 3 + 1], m.Normals[i * 3 + 2]);
            if (six[side] == 0) continue;
            if (seen[side] < 0) seen[side] = i;
            var (u, v) = Overlays.At(side, Overlays.TurnOf(six[side]), m.Positions[i * 3] - x, m.Positions[i * 3 + 1] - y, m.Positions[i * 3 + 2] - z);
            for (int pose = 0; pose < 8; pose++)
            {
                if ((fits[side] >> pose & 1) == 0) continue;
                var (pu, pv) = Posed(pose, m.Uvs[i * 2], m.Uvs[i * 2 + 1]);
                if (MathF.Abs(pu - u) > 0.01f || MathF.Abs(pv - v) > 0.01f) fits[side] &= ~(1 << pose);
            }
        }
        Span<int> codes = stackalloc int[Overlays.Faces];
        codes.Clear();
        for (int side = 0; side < codes.Length; side++)
            if (seen[side] >= 0 && fits[side] != 0)
                codes[side] = CodeOf(six, side, System.Numerics.BitOperations.TrailingZeroCount(fits[side]), x, y, z);

        while (m.Covers.Count < end) m.Covers.Add(0);
        for (int i = first; i < end; i++)
            if (codes[SideOf(m.Normals[i * 3], m.Normals[i * 3 + 1], m.Normals[i * 3 + 2])] is > 0 and var code) m.Covers[i] = code;
        if (!reliefs) return;
        for (int side = 0; side < codes.Length; side++)
            if (codes[side] > 0 && Overlays.IsRelief(six[side])) AddRelief(m, region, x, y, z, side, six[side], codes[side], seen[side]);
    }

    /// <summary>Ein Stück Relief im Bild (0–32): eine ebene Fläche in der Höhe Hi (Dir 4) oder eine Kante zwischen Lo und Hi, die nach rechts, links, unten oder oben schaut.</summary>
    private readonly record struct ReliefPart(byte U0, byte V0, byte U1, byte V1, byte Lo, byte Hi, byte Dir);

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, ReliefPart[]> ReliefShapes = new();

    /// <summary>Für Tests: so viele Flächen hat das Relief mit diesem Bild.</summary>
    public static int ReliefFaces(int image) => ReliefShapes.GetOrAdd(image, ShapeRelief).Length;

    private static ReliefPart[] ShapeRelief(int image)
    {
        const int N = TextureAtlas.TileSize;
        var parts = new List<ReliefPart>();
        int At(int u, int v) => TextureAtlas.ReliefHeight(image, u, v); // über den Rand hinaus das Nachbarfeld desselben Bilds, sonst 0
        // Oberseiten: gleiche Höhen zu Rechtecken
        var done = new bool[N * N];
        for (int v = 0; v < N; v++)
        for (int u = 0; u < N; u++)
        {
            int h = At(u, v);
            if (h == 0 || done[v * N + u]) continue;
            int w = 1, t = 1;
            while (u + w < N && !done[v * N + u + w] && At(u + w, v) == h) w++;
            for (bool whole = true; whole && v + t < N;)
            {
                for (int k = 0; k < w && whole; k++) whole = !done[(v + t) * N + u + k] && At(u + k, v + t) == h;
                if (whole) t++;
            }
            for (int b = 0; b < t; b++)
            for (int a = 0; a < w; a++)
                done[(v + b) * N + u + a] = true;
            parts.Add(new((byte)u, (byte)v, (byte)(u + w), (byte)(v + t), 0, (byte)h, 4));
        }
        // Kanten: je Richtung gleiche Stufen in einer Reihe zusammen
        foreach (var (dir, du, dv) in ((byte, int, int)[])[(0, 1, 0), (1, -1, 0), (2, 0, 1), (3, 0, -1)])
            for (int line = 0; line < N; line++)
            for (int k = 0; k < N;)
            {
                (int Lo, int Hi) Step(int i) => du != 0 ? (At(line + du, i), At(line, i)) : (At(i, line + dv), At(i, line));
                var step = Step(k);
                int from = k++;
                if (step.Hi <= step.Lo) continue;
                while (k < N && Step(k) == step) k++;
                int edge = line + (du + dv > 0 ? 1 : 0);
                parts.Add(du != 0 ? new((byte)edge, (byte)from, (byte)edge, (byte)k, (byte)step.Lo, (byte)step.Hi, dir) : new((byte)from, (byte)edge, (byte)k, (byte)edge, (byte)step.Lo, (byte)step.Hi, dir));
            }
        return [.. parts];
    }

    private static void AddRelief(MeshData m, LightRegion region, int x, int y, int z, int side, ushort entry, int code, int like)
    {
        const float N = TextureAtlas.TileSize;
        int f = FaceOfSide[side], turn = Overlays.TurnOf(entry), pose = code - OverlayFrom & 7, tile = (int)m.Layers[like];
        bool tinted = m.Tints[like] > 0.5f;
        var face = Faces[f];
        var (axis, sign, ua, va) = ChiselDirs[f];
        var (right, down) = Overlays.Steps(side, turn);
        // Ecke des Blocks, an der das Bild links oben beginnt
        Span<float> corner = [Start(right.X + down.X), Start(right.Y + down.Y), Start(right.Z + down.Z)];
        corner[axis] = sign > 0 ? 1 : 0;
        Span<float> ao = stackalloc float[4], sky = stackalloc float[4], blk = stackalloc float[4];
        Span<int> at = stackalloc int[3];
        for (int k = 0; k < 4; k++)
        {
            at[axis] = 0; at[ua] = k & 1; at[va] = k >> 1;
            (int level, sky[k], blk[k]) = CornerLight(region, x, y, z, f, at[0], at[1], at[2]);
            ao[k] = AoLevels[level];
        }
        Span<float> p = stackalloc float[3];
        Span<(float U, float V, float H)> quad = stackalloc (float, float, float)[4];
        foreach (var part in ReliefShapes.GetOrAdd(Overlays.ImageOf(entry), ShapeRelief))
        {
            float u0 = part.U0 / N, v0 = part.V0 / N, u1 = part.U1 / N, v1 = part.V1 / N, lo = part.Lo * ReliefStep, hi = part.Hi * ReliefStep;
            // Ecken im Bild gegen den Uhrzeigersinn von außen (das Bild hat rechts +U, unten +V)
            float nx = face.Nx, ny = face.Ny, nz = face.Nz, shade = face.Shade, inU = 0, inV = 0;
            switch (part.Dir)
            {
                case 4: quad[0] = (u0, v1, hi); quad[1] = (u1, v1, hi); quad[2] = (u1, v0, hi); quad[3] = (u0, v0, hi); break;
                case 0: quad[0] = (u0, v1, hi); quad[1] = (u0, v1, lo); quad[2] = (u0, v0, lo); quad[3] = (u0, v0, hi); inU = -0.5f / N; break;
                case 1: quad[0] = (u0, v0, hi); quad[1] = (u0, v0, lo); quad[2] = (u0, v1, lo); quad[3] = (u0, v1, hi); inU = 0.5f / N; break;
                case 2: quad[0] = (u0, v0, hi); quad[1] = (u0, v0, lo); quad[2] = (u1, v0, lo); quad[3] = (u1, v0, hi); inV = -0.5f / N; break;
                default: quad[0] = (u1, v0, hi); quad[1] = (u1, v0, lo); quad[2] = (u0, v0, lo); quad[3] = (u0, v0, hi); inV = 0.5f / N; break;
            }
            if (part.Dir < 4)
            {
                var way = part.Dir < 2 ? right : down;
                int s = part.Dir is 0 or 2 ? 1 : -1;
                (nx, ny, nz) = (way.X * s, way.Y * s, way.Z * s);
                shade = ny > 0 ? 1 : ny < 0 ? 0.55f : nx != 0 ? 0.8f : 0.7f;
            }
            int b = m.VertexCount;
            foreach (var (u, v, h) in quad)
            {
                p[0] = corner[0] + right.X * u + down.X * v; p[1] = corner[1] + right.Y * u + down.Y * v; p[2] = corner[2] + right.Z * u + down.Z * v;
                float a = p[ua], c = p[va], s0 = 0, l0 = 0, o0 = 0;
                for (int k = 0; k < 4; k++)
                {
                    float w = ((k & 1) == 1 ? a : 1 - a) * ((k >> 1) == 1 ? c : 1 - c);
                    o0 += w * ao[k]; s0 += w * sky[k]; l0 += w * blk[k];
                }
                var (tu, tv) = Unposed(pose, u + inU, v + inV);
                AddVertex(m, x + p[0] + face.Nx * h, y + p[1] + face.Ny * h, z + p[2] + face.Nz * h, nx, ny, nz, tu, tv, tile, tinted, shade * o0, s0, l0);
            }
            if (part.Dir == 4) AddCover(m, b, code);
            m.Indices.Add(b); m.Indices.Add(b + 2); m.Indices.Add(b + 1);
            m.Indices.Add(b); m.Indices.Add(b + 3); m.Indices.Add(b + 2);
        }

        static float Start(int way) => way < 0 ? 1 : 0;
    }
}
