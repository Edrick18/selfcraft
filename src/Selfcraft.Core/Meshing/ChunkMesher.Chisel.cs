using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Umbau Schritt 7, Teil 1: gemeißelte Blöcke im Chunk-Netz. Je Richtung und Schicht des 16er-Rasters werden die sichtbaren Würfelflächen
/// gesammelt und zu möglichst großen Rechtecken zusammengefasst (sonst wären es bis zu 24 576 Flächen je Block). Eine Fläche ist sichtbar,
/// wenn davor im Block kein Würfel steht oder am Blockrand der Nachbar nicht deckt (ein voller Block deckt, ein gemeißelter Nachbar im
/// selben Chunk nur dort, wo sein Würfel steht). Die Kacheln sind die des Materials, die Bildkoordinaten folgen der Lage im Block, so
/// passt die Maserung über Stufen und Kerben hinweg. Licht je Ecke wie bei den Modellen.
///
/// Teil 3: Eckschatten wie bei vollen Blöcken, aber auf Würfelgröße: Je Ecke einer Würfelfläche zählen die zwei Würfel daneben und der in
/// der Ecke vor der Fläche (auch in den Nachbarblöcken). So werden Kerben, Rillen und Innenecken dunkler. Flächen werden nur zusammengefasst,
/// wo sich der Schatten dabei nicht verschiebt (gleiche Werte, in Richtung des Zusammenfassens an beiden Enden gleich).
/// </summary>
public static partial class ChunkMesher
{
    private const int C = Chiseled.Size;

    // Je Richtung (Reihenfolge wie Faces: oben, unten, +X, −X, +Z, −Z): Achse der Normalen, Vorzeichen, Achsen u und v der Fläche
    private static readonly (int Axis, int Sign, int U, int V)[] ChiselDirs =
    [
        (1, 1, 0, 2), (1, -1, 0, 2), (0, 1, 2, 1), (0, -1, 2, 1), (2, 1, 0, 1), (2, -1, 0, 1),
    ];

    private static void AddChiseled(MeshData m, LightRegion region, ushort[] blocks, IReadOnlyDictionary<int, byte[]>? shapes,
        int x, int y, int z, ushort id, ChunkPos pos)
    {
        var def = BlockRegistry.Get(Chiseled.MaterialOf(id));
        bool clear = MoreCuts.IsClear(id), timber = Masonry.IsTimber(def.Id); // durchsichtig; Fachwerk mit Balken und Gefach
        var bits = ShownShape(id, shapes, x, y, z);
        var light = ModelLight(region, x, y, z);
        Span<short> mask = stackalloc short[C * C]; // −1: keine Fläche, sonst die vier Eckschatten (je 2 Bit, Ecke = uHoch * 2 + vHoch)
        int[] cell = new int[3];
        int[] front = new int[3];
        for (int f = 0; f < 6; f++)
        {
            var (axis, sign, ua, va) = ChiselDirs[f];
            var face = Faces[f];
            ushort n = blocks[I(x + face.Nx, y + face.Ny, z + face.Nz)];
            byte[]? nBits = null;
            bool nFull = BlockRegistry.IsOpaque(n) || clear && n == def.Id; // zwischen gleichem Glas ist keine Fläche
            if (!nFull && Chiseled.Is(n) && InChunk(x + face.Nx, y + face.Ny, z + face.Nz))
                nBits = ShownShape(n, shapes, x + face.Nx, y + face.Ny, z + face.Nz);
            var (tile, turn) = MoreCuts.Face(def, f);
            ushort log = ShroomLogs.Is(id) ? ShroomLogs.Whole(id) : id;
            if (LaidLogs.Lies(log)) (tile, turn) = LaidLogs.Face(log, f); // liegender Stamm
            // Hat der Baustoff ein großes Bild, zeigt auch das gemeißelte Stück den Teil an seiner Stelle: Die Fugen laufen von den vollen Blöcken daneben hinein
            if (Varied(tile, f, pos, x, y, z, turn) is var part && WallPanels.IsPart(part.Tile)) (tile, turn) = (part.Tile, turn + part.Turn);
            var (split, splitTurn) = LaidLogs.IsWorked(id) ? LaidLogs.Inside(id, f) : log != id ? LaidLogs.Inside(LaidLogs.Worked(log), f) : (tile, turn); // frisches Holz, wo Beil, Säge oder Messer durchging

            for (int layer = 0; layer < C; layer++)
            {
                bool any = false;
                for (int v = 0; v < C; v++)
                for (int u = 0; u < C; u++)
                {
                    cell[axis] = layer; cell[ua] = u; cell[va] = v;
                    front[0] = cell[0]; front[1] = cell[1]; front[2] = cell[2];
                    bool show = false;
                    if (Chiseled.Get(bits, cell[0], cell[1], cell[2]))
                    {
                        int next = layer + sign;
                        if (next >= 0 && next < C)
                        {
                            cell[axis] = next;
                            show = !Chiseled.Get(bits, cell[0], cell[1], cell[2]);
                        }
                        else if (!nFull)
                        {
                            cell[axis] = next < 0 ? C - 1 : 0;
                            show = nBits is null || !Chiseled.Get(nBits, cell[0], cell[1], cell[2]);
                        }
                    }
                    short key = -1;
                    if (show)
                    {
                        front[axis] = layer + sign;
                        key = 0;
                        if (clear) key = 0xFF; // Glas wirft in seinen eigenen Kerben keinen Schatten
                        else for (int k = 0; k < 4; k++)
                        {
                            int du = (k >> 1) == 1 ? 1 : -1, dv = (k & 1) == 1 ? 1 : -1;
                            bool s1 = VoxelSolid(blocks, shapes, bits, x, y, z, front, ua, du, va, 0);
                            bool s2 = VoxelSolid(blocks, shapes, bits, x, y, z, front, ua, 0, va, dv);
                            bool corner = VoxelSolid(blocks, shapes, bits, x, y, z, front, ua, du, va, dv);
                            int ao = s1 && s2 ? 0 : 3 - ((s1 ? 1 : 0) + (s2 ? 1 : 0) + (corner ? 1 : 0));
                            key |= (short)(ao << (k * 2));
                        }
                        if (log != id && layer == (sign > 0 ? C - 1 : 0) && BesideNotch(bits, axis, layer, ua, u, va, v)) key |= Bared;
                        if (timber) key |= (short)((f < 2 ? 1 : MoreCuts.TimberBeam(def.Id, f is 3 or 4 ? u : C - 1 - u, v)) * BeamAcross); // Balken gehen durch den ganzen Block
                    }
                    mask[v * C + u] = key;
                    any |= show;
                }
                if (!any) continue;

                // Rechtecke zusammenfassen: so breit wie möglich, dann so hoch, wie die ganze Breite reicht
                float plane = (layer + (sign > 0 ? 1 : 0)) / (float)C;
                bool rim = layer == (sign > 0 ? C - 1 : 0);
                for (int v = 0; v < C; v++)
                for (int u = 0; u < C; u++)
                {
                    short key = mask[v * C + u];
                    if (key < 0) continue;
                    // Zusammenfassen nur, wo der Schatten an beiden Enden gleich ist, sonst würde er über das ganze Rechteck gestreckt
                    bool alongU = Ao(key, 0, 0) == Ao(key, 1, 0) && Ao(key, 0, 1) == Ao(key, 1, 1);
                    bool alongV = Ao(key, 0, 0) == Ao(key, 0, 1) && Ao(key, 1, 0) == Ao(key, 1, 1);
                    int w = 1;
                    while (alongU && u + w < C && mask[v * C + u + w] == key) w++;
                    int h = 1;
                    while (alongV && v + h < C && RowSet(mask, v + h, u, w, key)) h++;
                    for (int dv = 0; dv < h; dv++)
                    for (int du = 0; du < w; du++)
                        mask[(v + dv) * C + u + du] = -1;
                    if (key >= BeamAcross)
                    {
                        EmitChiselQuad(m, x, y, z, f, axis, ua, va, plane, u / (float)C, (u + w) / (float)C, v / (float)C, (v + h) / (float)C, Content.HandcraftPack.Tile(Content.HandcraftPack.TileHewn),
                            false, face.Shade, light, key, key >= BeamUpright ? 1 : 0);
                        continue;
                    }
                    EmitChiselQuad(m, x, y, z, f, axis, ua, va, plane, u / (float)C, (u + w) / (float)C, v / (float)C, (v + h) / (float)C,
                        rim && (key & Bared) == 0 ? tile : split, def.SeasonTinted, face.Shade, light, key, rim && (key & Bared) == 0 ? turn : splitTurn);
                }
            }
        }
    }

    /// <summary>Kennzeichen neben den Eckschatten: Hier ist die Rinde weggeschnitten, und das helle Holz liegt frei.</summary>
    private const short Bared = 1 << 8;

    /// <summary>Kennzeichen am Fachwerk: Hier liegt ein Balken, waagerecht oder senkrecht gemasert (<see cref="MoreCuts.TimberBeam"/>).</summary>
    private const short BeamAcross = 1 << 9, BeamUpright = 1 << 10;

    /// <summary>Liegt dieser Würfel der Außenseite neben einer Kerbe? Das Messer nimmt ringsum einen schmalen Rand Rinde mit; so sieht man die Kerbe auch zwischen den dunklen Strichen der Birke.</summary>
    private static bool BesideNotch(byte[] bits, int axis, int layer, int ua, int u, int va, int v)
    {
        Span<int> p = [0, 0, 0];
        foreach (var (du, dv) in ((int, int)[])[(1, 0), (-1, 0), (0, 1), (0, -1)])
        {
            if ((uint)(u + du) >= C || (uint)(v + dv) >= C) continue;
            (p[axis], p[ua], p[va]) = (layer, u + du, v + dv);
            if (!Chiseled.Get(bits, p[0], p[1], p[2])) return true;
        }
        return false;
    }

    private static readonly byte[] FullShape = Chiseled.Full();

    /// <summary>
    /// Teil 4: Wasser in den Hohlräumen eines gemeißelten Blocks. Oberfläche auf der Höhe der Wasserstufe (wie bei Wasserblöcken) über den
    /// Würfelsäulen, die dort offen sind; Seitenflächen am Blockrand, wo offene Würfel unter dem Wasserspiegel an einen Nachbarn ohne
    /// Wasser grenzen, der nicht deckt. Zusammengefasst wie die Würfelflächen, ohne Eckschatten.
    /// </summary>
    private static void AddChiseledWater(MeshData m, LightRegion region, ushort[] blocks, IReadOnlyDictionary<int, byte[]>? shapes,
        int x, int y, int z, int level)
    {
        var bits = shapes?.GetValueOrDefault(Chunk.Index(x, y, z));
        if (bits is null) return;
        var water = BlockRegistry.Get(BlockIds.Water);
        bool covered = BlockRegistry.IsLiquid(blocks[I(x, y + 1, z)]) || region.Soaked(I(x, y + 1, z), brim: false);
        float height = covered ? 1 : BlockRegistry.LiquidHeight(BlockRegistry.WaterOfLevel(level));
        int layers = System.Math.Clamp((int)MathF.Ceiling(height * C - 1e-4f), 1, C); // Würfelschichten im Wasser
        var light = ModelLight(region, x, y, z);
        const short Bright = 0xFF; // alle Ecken ohne Schatten
        Span<short> mask = stackalloc short[C * C];

        // Oberfläche: Säulen, deren oberste Wasserschicht offen ist
        if (!covered)
        {
            for (int v = 0; v < C; v++)
            for (int u = 0; u < C; u++)
                mask[v * C + u] = Chiseled.Get(bits, u, layers - 1, v) ? (short)-1 : Bright;
            EmitMerged(m, mask, x, y, z, 0, 1, 0, 2, height, 0, 1, water.TileTop, Faces[0].Shade, light);
        }

        // Seiten zum Nachbarn hin, der weder Wasser hat noch deckt
        for (int f = 2; f < 6; f++)
        {
            var (axis, sign, ua, va) = ChiselDirs[f];
            var face = Faces[f];
            ushort n = blocks[I(x + face.Nx, y + face.Ny, z + face.Nz)];
            if (BlockRegistry.IsLiquid(n) || BlockRegistry.IsOpaque(n) || Chiseled.Is(n)) continue;
            Span<int> cell = [0, 0, 0];
            for (int v = 0; v < C; v++)
            for (int u = 0; u < C; u++)
            {
                cell[axis] = sign > 0 ? C - 1 : 0; cell[ua] = u; cell[va] = v;
                mask[v * C + u] = v < layers && !Chiseled.Get(bits, cell[0], cell[1], cell[2]) ? Bright : (short)-1;
            }
            EmitMerged(m, mask, x, y, z, f, axis, ua, va, sign > 0 ? 1 : 0, 0, height, water.TileSide, face.Shade, light);
        }
    }

    /// <summary>Gesetzte Felder der Maske zu Rechtecken zusammenfassen und ausgeben; die Höhe (v auf der senkrechten Achse) endet bei <paramref name="vMax"/>.</summary>
    private static void EmitMerged(MeshData m, Span<short> mask, int x, int y, int z, int f, int axis, int ua, int va, float plane,
        float vMin, float vMax, int tile, float shade, Models.LightAt light)
    {
        for (int v = 0; v < C; v++)
        for (int u = 0; u < C; u++)
        {
            short key = mask[v * C + u];
            if (key < 0) continue;
            int w = 1;
            while (u + w < C && mask[v * C + u + w] == key) w++;
            int h = 1;
            while (v + h < C && RowSet(mask, v + h, u, w, key)) h++;
            for (int dv = 0; dv < h; dv++)
            for (int du = 0; du < w; du++)
                mask[(v + dv) * C + u + du] = -1;
            float v0 = v / (float)C, v1 = (v + h) / (float)C;
            if (va == 1) { v0 = System.Math.Max(v0, vMin); v1 = System.Math.Min(v1, vMax); }
            EmitChiselQuad(m, x, y, z, f, axis, ua, va, plane, u / (float)C, (u + w) / (float)C, v0, v1, tile, false, shade, light, key);
        }
    }

    private static bool InChunk(int x, int y, int z) => (uint)x < S && (uint)y < S && (uint)z < S;

    private static bool RowSet(ReadOnlySpan<short> mask, int v, int u, int w, short key)
    {
        for (int du = 0; du < w; du++)
            if (mask[v * C + u + du] != key) return false;
        return true;
    }

    /// <summary>Eckschatten 0–3 der Ecke (uHoch, vHoch) aus dem Schlüssel einer Würfelfläche.</summary>
    private static int Ao(short key, int uHi, int vHi) => key >> ((uHi * 2 + vHi) * 2) & 3;

    /// <summary>
    /// Steht der Würfel <paramref name="front"/> + (du auf Achse ua, dv auf Achse va)? Er kann im Block selbst liegen oder in einem Nachbarn:
    /// Ein voller Block ist ganz voll, ein gemeißelter im selben Chunk nach seiner Form, alles andere leer.
    /// </summary>
    private static bool VoxelSolid(ushort[] blocks, IReadOnlyDictionary<int, byte[]>? shapes, byte[] bits, int x, int y, int z,
        int[] front, int ua, int du, int va, int dv)
    {
        Span<int> p = [front[0], front[1], front[2]];
        p[ua] += du;
        p[va] += dv;
        int ox = p[0] < 0 ? -1 : p[0] >= C ? 1 : 0, oy = p[1] < 0 ? -1 : p[1] >= C ? 1 : 0, oz = p[2] < 0 ? -1 : p[2] >= C ? 1 : 0;
        if (ox == 0 && oy == 0 && oz == 0) return Chiseled.Get(bits, p[0], p[1], p[2]);
        ushort n = blocks[I(x + ox, y + oy, z + oz)];
        if (BlockRegistry.IsOpaque(n)) return true;
        if (!Chiseled.Is(n) || !InChunk(x + ox, y + oy, z + oz)) return false;
        var nBits = ShownShape(n, shapes, x + ox, y + oy, z + oz);
        return Chiseled.Get(nBits, p[0] - ox * C, p[1] - oy * C, p[2] - oz * C);
    }

    /// <summary>
    /// Ein Rechteck der Ebene <paramref name="plane"/> (auf der Achse der Normalen) von (u0, v0) bis (u1, v1), Ecken in derselben
    /// Reihenfolge wie bei den Quadern (<see cref="AddCuboid"/>), damit die Seite nach außen zeigt.
    /// </summary>
    private static void EmitChiselQuad(MeshData m, int x, int y, int z, int f, int axis, int ua, int va, float plane,
        float u0, float u1, float v0, float v1, int tile, bool tinted, float shade, Models.LightAt light, short aoKey, int turn = 0)
    {
        // Ecken als (u, v) in der Reihenfolge der Quader-Flächen
        ReadOnlySpan<float> order = f switch
        {
            0 => [u0, v0, u0, v1, u1, v1, u1, v0],          // oben: (x, z)
            1 => [u0, v1, u0, v0, u1, v0, u1, v1],          // unten
            2 => [u0, v0, u0, v1, u1, v1, u1, v0],          // +X: (z, y)
            3 => [u1, v0, u1, v1, u0, v1, u0, v0],          // −X
            4 => [u1, v0, u1, v1, u0, v1, u0, v0],          // +Z: (x, y)
            _ => [u0, v0, u0, v1, u1, v1, u1, v0],          // −Z
        };
        var face = Faces[f];
        int b = m.VertexCount;
        Span<float> p = stackalloc float[3];
        Span<int> ao = stackalloc int[4];
        for (int c = 0; c < 4; c++)
        {
            p[axis] = plane;
            p[ua] = order[c * 2];
            p[va] = order[c * 2 + 1];
            ao[c] = Ao(aoKey, order[c * 2] == u1 && u1 != u0 ? 1 : 0, order[c * 2 + 1] == v1 && v1 != v0 ? 1 : 0);
            // Bild: oben und unten nach (x, z), an den Seiten waagerecht nach der Lage, senkrecht von oben nach unten
            float tu = f <= 1 ? p[0] : axis == 0 ? p[2] : p[0];
            float tv = f <= 1 ? p[2] : 1 - p[1];
            if (turn == 1) (tu, tv) = (tv, 1 - tu);
            var (sky, block) = light(p[0], p[1], p[2], face.Nx, face.Ny, face.Nz);
            AddVertex(m, x + p[0], y + p[1], z + p[2], face.Nx, face.Ny, face.Nz, tu, tv, tile, tinted, shade * AoLevels[ao[c]], sky, block);
        }
        // Diagonale wie bei vollen Blöcken so wählen, dass der Schatten nicht schief verläuft
        if (ao[0] + ao[2] >= ao[1] + ao[3])
        {
            m.Indices.Add(b); m.Indices.Add(b + 2); m.Indices.Add(b + 1);
            m.Indices.Add(b); m.Indices.Add(b + 3); m.Indices.Add(b + 2);
        }
        else
        {
            m.Indices.Add(b + 1); m.Indices.Add(b); m.Indices.Add(b + 3);
            m.Indices.Add(b + 1); m.Indices.Add(b + 3); m.Indices.Add(b + 2);
        }
    }
}
