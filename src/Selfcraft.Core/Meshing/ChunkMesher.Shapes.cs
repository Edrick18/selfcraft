using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Treppen und Halbblöcke (<see cref="Shapes"/>) im Chunk-Netz. Je Seite und Ebene (Blockrand und Blockmitte) werden die sichtbaren
/// Viertel zu Rechtecken zusammengefasst. Die Kachel liegt wie beim vollen Block an derselben Stelle, samt Abwandlung und Drehung; so läuft sie
/// über Stufe und Block glatt weiter. Flächen am Blockrand bekommen Eckschatten und Licht der vollen Blockseite, nach der Lage gemittelt,
/// damit sie neben vollen Blöcken nicht auffallen. Flächen in der Blockmitte haben eigene Eckschatten und eigenes Licht aus den vier
/// Achteln vor jeder Ecke; so kommt kein Licht durch den Boden oder die Wand, auf der das Bauteil sitzt.
/// </summary>
public static partial class ChunkMesher
{
    private static void AddShape(MeshData m, LightRegion region, int x, int y, int z, ushort id, ChunkPos pos)
    {
        var def = BlockRegistry.Get(id);
        int self = I(x, y, z);
        Span<bool> show = stackalloc bool[4];
        for (int f = 0; f < 6; f++)
        {
            var (axis, sign, ua, va) = ChiselDirs[f];
            var face = Faces[f];
            int front = I(x + face.Nx, y + face.Ny, z + face.Nz);
            var (tile, turn, mirror) = Varied(f == 0 ? def.TileTop : f == 1 ? def.TileBottom : def.TileSide, f, pos, x, y, z);
            for (int layer = 0; layer < 2; layer++)
            {
                bool border = layer == (sign > 0 ? 1 : 0);
                if (border && BlockRegistry.Hides(region.Blocks[front])) continue;
                bool bored = f < 2 && Shapes.IsChimney(region.Blocks[front]); // durch das Loch des Schornsteins sieht man die Fläche
                int seen = 0;
                for (int q = 0; q < 4; q++)
                {
                    show[q] = Filled(self, layer, q) && !(border ? !bored && Filled(front, 1 - layer, q) : Filled(self, layer + sign, q));
                    if (show[q]) seen++;
                }
                if (seen == 0) continue;
                float plane = (layer + (sign > 0 ? 1 : 0)) / 2f;
                if (seen == 4) { Quad(0, 0, 2, 2); continue; }
                if (seen == 3) { Elbow(!show[0] ? 0 : !show[1] ? 1 : !show[2] ? 2 : 3); continue; }
                // Zwei Viertel nebeneinander (längs u oder längs v) als eines, sonst einzeln
                if (seen == 2 && show[0] == show[1]) { Quad(0, show[0] ? 0 : 1, 2, 1); continue; }
                if (seen == 2 && show[0] == show[2]) { Quad(show[0] ? 0 : 1, 0, 1, 2); continue; }
                for (int q = 0; q < 4; q++)
                    if (show[q]) Quad(q & 1, q >> 1, 1, 1);

                // Drei Viertel (ohne das Viertel gone) als eine Fläche, ein Fächer um ihre innere Ecke. Als zwei Rechtecke säße diese Ecke mitten auf
                // einer langen Kante, und dort blitzte beim Bewegen ein Bildpunkt vom Hintergrund durch
                void Elbow(int gone)
                {
                    int gu = gone & 1, gv = gone >> 1, b = m.VertexCount;
                    ReadOnlySpan<(int U, int V)> rim = [(1, 1), (1, gv * 2), (2 - gu * 2, gv * 2), (2 - gu * 2, 2 - gv * 2), (gu * 2, 2 - gv * 2), (gu * 2, 1)];
                    foreach (var (u, v) in rim) Corner(u, v, u == 1 ? gu : u / 2, v == 1 ? gv : v / 2); // in der Mitte zählt das Viertel, das da ist
                    // Umlaufsinn der vollen Seite: der Fächer läuft bei zwei der vier Lagen andersherum
                    int U(int c) => face.Corners[c * 3 + ua];
                    int V(int c) => face.Corners[c * 3 + va];
                    bool left = (U(2) - U(0)) * (V(1) - V(0)) - (V(2) - V(0)) * (U(1) - U(0)) > 0, turned = (gu == gv) != left;
                    for (int i = 1; i < 5; i++)
                    {
                        m.Indices.Add(b); m.Indices.Add(b + (turned ? i + 1 : i)); m.Indices.Add(b + (turned ? i : i + 1));
                    }
                }

                // Eckschatten (0–3) und Licht der Ecke (u, v) in halben Blöcken; cu und cv: ob die Fläche unter (1) oder über (0) der Ecke liegt.
                // Es zählen die vier Achtel vor der Fläche, die sich die Ecke teilen
                (int Ao, float Sky, float Block) AtMiddle(int u, int v, int cu, int cv)
                {
                    int inU = u - cu, inV = v - cv, outU = u + cu - 1, outV = v + cv - 1;
                    int sky = 0, blk = 0, count = 0;
                    Free(inU, inV, true);
                    bool s1 = !Free(outU, inV, true), s2 = !Free(inU, outV, true), s3 = !Free(outU, outV, !(s1 && s2));
                    int ao = s1 && s2 ? 0 : 3 - ((s1 ? 1 : 0) + (s2 ? 1 : 0) + (s3 ? 1 : 0));
                    return (ao, sky / (15f * count), blk / (15f * count));

                    bool Free(int hu, int hv, bool light)
                    {
                        Span<int> h = stackalloc int[3];
                        h[axis] = layer + sign; h[ua] = hu; h[va] = hv;
                        int i = I(x + (h[0] >> 1), y + (h[1] >> 1), z + (h[2] >> 1));
                        if (region.ShapeFills(i, h[0] & 1, h[1] & 1, h[2] & 1)) return false;
                        if (light) Accumulate(region, i, ref sky, ref blk, ref count, force: false);
                        return !BlockRegistry.IsOpaque(region.Blocks[i]);
                    }
                }

                // Rechteck ab dem Viertel (u, v), w mal h Viertel groß
                void Quad(int u, int v, int w, int h)
                {
                    int b = m.VertexCount;
                    Span<float> shade = stackalloc float[4];
                    for (int c = 0; c < 4; c++)
                    {
                        int cu = face.Corners[c * 3 + ua], cv = face.Corners[c * 3 + va];
                        shade[c] = Corner(u + cu * w, v + cv * h, cu, cv);
                    }
                    int k = shade[0] + shade[2] >= shade[1] + shade[3] ? 0 : 1; // Diagonale wie bei vollen Blöcken
                    m.Indices.Add(b + k); m.Indices.Add(b + 2 + k); m.Indices.Add(b + 1 + k);
                    m.Indices.Add(b + k); m.Indices.Add(b + (3 + k) % 4); m.Indices.Add(b + 2 + k);
                }

                // Ecke (u, v) in halben Blöcken mit Kachel, Schatten und Licht; cu und cv wie bei AtMiddle. Zurück kommt der Schatten
                float Corner(int u, int v, int cu, int cv)
                {
                    float shade, sky, blk;
                    if (border) (shade, sky, blk) = BorderLight(region, x, y, z, f, u / 2f, v / 2f);
                    else
                    {
                        (int ao, sky, blk) = AtMiddle(u, v, cu, cv);
                        shade = AoLevels[ao];
                    }
                    Span<float> p = stackalloc float[3];
                    p[axis] = plane; p[ua] = u / 2f; p[va] = v / 2f;
                    var (tu, tv) = FaceUv(f, p[0], p[1], p[2], turn, mirror);
                    AddVertex(m, x + p[0], y + p[1], z + p[2], face.Nx, face.Ny, face.Nz, tu, tv, tile, def.SeasonTinted, face.Shade * shade, sky, blk);
                    return shade;
                }
            }

            // Achtel (Schicht auf der Achse der Seite, Viertel u + 2 · v) an der Stelle i
            bool Filled(int i, int at, int q)
            {
                Span<int> h = stackalloc int[3];
                h[axis] = at; h[ua] = q & 1; h[va] = q >> 1;
                return region.ShapeFills(i, h[0], h[1], h[2]);
            }
        }
    }

    /// <summary>
    /// Liegt zwischen einem Punkt und der Mitte der Stelle i ein Bauteil, das deren Licht abhält? <paramref name="dx"/>, <paramref name="dy"/>,
    /// <paramref name="dz"/>: Schritt vom Punkt zur Mitte; geprüft werden die Achtel auf der Seite des Punkts.
    /// </summary>
    private static bool Behind(LightRegion region, int i, float dx, float dy, float dz)
    {
        if (!Shapes.Is(region.Blocks[i])) return false;
        for (int o = 0; o < 8; o++)
            if (Near(dx, o & 1) && Near(dy, o >> 1 & 1) && Near(dz, o >> 2) && !region.ShapeFills(i, o & 1, o >> 1 & 1, o >> 2)) return false;
        return true;

        static bool Near(float d, int half) => d > 1e-4f ? half == 0 : d >= -1e-4f || half == 1;
    }
}
