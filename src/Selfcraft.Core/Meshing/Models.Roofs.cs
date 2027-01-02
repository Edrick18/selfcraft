using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Bauteile: Dächer (<see cref="Roofs"/>), Deckstoffe als Gegenstände. Quader können keine Ecken auf Gehrung schneiden, darum besteht ein
/// Dach aus ebenen Flächen: Jede Dachfläche wird gebaut, als ginge sie ohne Ende weiter, und an Grat, Kehle, First und Blockrand gerade
/// abgeschnitten. So treffen sich zwei Flächen und zwei Blöcke genau, ohne Lücke und ohne dass etwas doppelt liegt.
/// </summary>
public static partial class Models
{
    // ---------------- Flächen ----------------

    /// <summary>
    /// Ecke auf einer Dachfläche: <c>U</c> läuft quer (von unten gesehen nach rechts), <c>A</c> die Schräge hinauf, <c>M</c> steht senkrecht
    /// darauf (0 = die Ebene der Form, darüber die Deckung). A und M sind so gemessen, dass waagerecht A − M und hoch A + M herauskommt
    /// (Pixel). S und T: Stelle in der Kachel.
    /// </summary>
    private readonly record struct RoofPoint(float U, float A, float M, float S, float T)
    {
        /// <summary>Wie weit die Ecke waagerecht hinter der Traufkante liegt.</summary>
        public float W => A - M;

        public static RoofPoint Mix(RoofPoint a, RoofPoint b, float t) =>
            new(a.U + (b.U - a.U) * t, a.A + (b.A - a.A) * t, a.M + (b.M - a.M) * t, a.S + (b.S - a.S) * t, a.T + (b.T - a.T) * t);
    }

    /// <summary>Gerade Schnittkante: behalten wird, wo C + U·u + W·w nicht negativ ist.</summary>
    private readonly record struct RoofCut(float C, float U, float W)
    {
        public float At(RoofPoint p) => C + U * p.U + W * p.W;
    }

    /// <summary>Fertige Fläche in Pixeln des Blocks: Ecken gegen den Uhrzeigersinn, von außen gesehen.</summary>
    /// <param name="Below">Liegt unter der Deckung und weist zu ihr hinauf: Dort kommt kein Himmelslicht hin, auch wenn die Richtung der Fläche danach aussieht.</param>
    private sealed record RoofFace((float X, float Y, float Z, float S, float T)[] Corners, (float X, float Y, float Z) Normal, int Tile, bool Below = false);

    /// <summary>Schatten auf Flächen, die unter dem Dach zur Deckung weisen: dunkler als ihre Nachbarn, die nach unten sehen (0,65 bis 0,68).</summary>
    private const float UnderRoof = 0.58f;

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(ushort Id, int Mask), RoofFace[]> RoofCache = new();

    /// <summary>Wie viele Vierecke ein Dachblock braucht.</summary>
    public static int RoofQuads(ushort id, int mask) => RoofFaces(id, mask).Sum(f => (f.Corners.Length - 1) / 2);

    private static RoofFace[] RoofFaces(ushort id, int mask) => RoofCache.GetOrAdd((id, mask), static k => new RoofBuilder(k.Id, k.Mask).Build());

    /// <summary>Zeichnet einen Dachblock, wie ihn <paramref name="mask"/> (<see cref="Roofs.Mask"/>) beschreibt.</summary>
    public static void EmitRoof(MeshData m, ushort id, int mask, float ox, float oy, float oz, LightAt light)
    {
        // Die Deckung selbst (Kacheln 0–5) rückt von Reihe zu Reihe um eine Viertelkachel, sonst stünde überall dasselbe Muster übereinander.
        // Kupfer nur um eine halbe, dort gehören die braunen Ränder neben die Falze. Ziegel sind einzeln: sie wechseln an jeder Stelle ab.
        const int covers = 6; // so viele Deckungen liegen vorn in der Gruppe Deckstoffe
        var kind = Roofs.KindOf(id);
        int deck = Modern.Tile(ModernGroup.Roofing, 0), level = (int)MathF.Floor(oy), clay = Roofs.IsCeramic(kind) ? Roofs.TileOf(kind) : -1;
        // Bambus, altes Stroh (Paket Deko) und Bretter rücken wie die vorderen Deckungen von Reihe zu Reihe
        int own = kind is World.RoofKind.Bamboo or World.RoofKind.AgedThatch || Roofs.IsWooden(kind) ? Roofs.TileOf(kind) : -1;
        int sod = Earthen.Tile(Earthen.TileSod), stalks = Earthen.Tile(Earthen.TileStalks), tufts = Earthen.Tile(Earthen.TileTufts); // Erddach: die Halme stehen an jeder Stelle anders
        var spot = Gen.Hashing.Hash(0x5e1f, (int)MathF.Floor(ox), level, (int)MathF.Floor(oz));
        float row = kind == World.RoofKind.Copper || Roofs.IsWooden(kind) ? (level & 1) * 0.5f : (level & 3) * 0.25f;
        foreach (var f in RoofFaces(id, mask))
        {
            var c = f.Corners;
            var n = f.Normal;
            bool tiles = f.Tile == clay;
            int tile = tiles && spot / 8 % 3 is > 0 and var other ? (kind == World.RoofKind.Tile ? deck + 28 : clay) + (int)other : f.Tile;
            float shift = tiles ? spot % 4 * 0.25f : f.Tile - deck < covers || f.Tile == sod || f.Tile == own ? row : f.Tile == stalks || f.Tile == tufts ? spot % 4 * 0.25f : 0, down = tiles ? spot / 4 % 2 * 0.5f : 0;
            float shade = Shade(n.X, n.Y, n.Z);
            if (f.Below) (n, shade) = ((n.X, -MathF.Abs(n.Y), n.Z), UnderRoof);
            void Put(int i)
            {
                float x = c[i].X * Px, y = c[i].Y * Px, z = c[i].Z * Px;
                var (sky, block) = light(x, y, z, n.X, n.Y, n.Z);
                Vertex(m, ox + x, oy + y, oz + z, n, c[i].S + shift, c[i].T + down, tile, shade, sky, block);
            }
            for (int i = 1; i + 1 < c.Length; i += 2) // Vielecke als Vierecke, bei ungerader Zahl liegt die letzte Ecke doppelt
            {
                int b = m.VertexCount;
                bool quad = i + 2 < c.Length;
                Put(0); Put(i); Put(i + 1); Put(quad ? i + 2 : i + 1);
                m.Indices.Add(b); m.Indices.Add(b + 2); m.Indices.Add(b + 1);
                if (quad) { m.Indices.Add(b); m.Indices.Add(b + 3); m.Indices.Add(b + 2); }
            }
        }
    }

    /// <summary>Baut die Flächen eines Dachblocks.</summary>
    private sealed partial class RoofBuilder
    {
        private readonly List<RoofFace> _faces = [];
        private readonly RoofKind _kind;
        private readonly int _form, _mask;

        public RoofBuilder(ushort id, int mask) => (_kind, _form, _mask) = (Roofs.KindOf(id), Roofs.Form(id, mask), mask);

        public RoofFace[] Build()
        {
            for (int dir = 0; dir < 4; dir++)
                foreach (var plane in PlanesOf(dir)) Cover(plane);
            return [.. _faces];
        }

        // Die acht Achtel rund um die Mitte, in der Fläche gesehen (u nach rechts, w nach hinten): Achtel r liegt zwischen den Strahlen r
        // und r + 1. Ungerade Strahlen laufen in die Ecken (Grat, Kehle), gerade zu den Seiten (First).
        private static readonly (float U, float W)[] Rays = [(0, 8), (0, 0), (8, 0), (16, 0), (16, 8), (16, 16), (8, 16), (0, 16)];

        /// <summary>
        /// Stück einer Dachfläche, das nach außen gewölbt ist: die Achtel <c>From</c> bis <c>From + Count − 1</c> einer Fläche, die in
        /// Richtung <c>Dir</c> ansteigt. <c>Cuts</c> sind die Knicke, an denen sie endet.
        /// </summary>
        private sealed record RoofPlane(int Dir, int From, int Count, List<RoofCut> Creases)
        {
            public bool Has(int r) => (r - From & 7) < Count;
            public bool Left => Has(0) || Has(7);
            public bool Right => Has(3) || Has(4);
            public bool Low => Has(1) || Has(2);
            public bool High => Has(5) || Has(6);
        }

        private static (float X, float Y, float Z) Turned(int dir, float u, float w, float y) =>
            dir switch { 0 => (u, y, 16 - w), 1 => (w, y, u), 2 => (16 - u, y, w), _ => (16 - w, y, 16 - u) };

        /// <summary>In welche Richtung das Dach in diesem Achtel wirklich ansteigt.</summary>
        private int ClimbAt(int dir, int r)
        {
            var (a, b) = (Rays[r & 7], Rays[r + 1 & 7]);
            var p = Turned(dir, (8 + a.U + b.U) / 3, (8 + a.W + b.W) / 3, 0);
            return Roofs.Climb(_form, Roofs.Octant(p.X, p.Z));
        }

        private IEnumerable<RoofPlane> PlanesOf(int dir)
        {
            var mine = new bool[8];
            for (int r = 0; r < 8; r++) mine[r] = ClimbAt(dir, r) == dir;
            if (mine.All(b => b)) { yield return new(dir, 0, 8, []); yield break; }
            for (int r = 0; r < 8; r++)
            {
                if (!mine[r] || mine[r + 7 & 7]) continue;
                int count = 1;
                while (mine[r + count & 7]) count++;
                // Mehr als eine halbe Umdrehung wäre einspringend (Schräge, in die ein First läuft): in zwei Hälften
                if (count > 4) { yield return Wedge(dir, r, count / 2); yield return Wedge(dir, r + count / 2 & 7, count - count / 2); }
                else yield return Wedge(dir, r, count);
            }
        }

        private static RoofPlane Wedge(int dir, int from, int count)
        {
            RoofCut Ray(int r, int sign)
            {
                var (u, w) = Rays[r & 7];
                (u, w) = ((u - 8) / 8, (w - 8) / 8);
                return new(sign * (8 * w - 8 * u), -w * sign, u * sign); // links vom Strahl
            }
            return new(dir, from, count, [Ray(from, 1), Ray(from + count, -1)]);
        }

        private int Side(int dir, int turn) => Roofs.SideOf(_mask, dir + turn);
        private int LowSide(RoofPlane p) => Side(p.Dir, 2);
        private int HighSide(RoofPlane p) => Side(p.Dir, 0);
        private int LeftSide(RoofPlane p) => Side(p.Dir, 3);
        private int RightSide(RoofPlane p) => Side(p.Dir, 1);

        /// <summary>Womit eine Fläche beschnitten wird; <paramref name="over"/> ist der Überstand über einen freien Giebel, <paramref name="top"/> der über eine freie Oberkante.</summary>
        private List<RoofCut> Cuts(RoofPlane p, float over, float top = 0)
        {
            var cuts = new List<RoofCut>(p.Creases);
            if (p.Left) cuts.Add(new(LeftSide(p) == Roofs.Open ? over : 0, 1, 0));
            if (p.Right) cuts.Add(new(RightSide(p) == Roofs.Open ? 16 + over : 16, -1, 0));
            if (p.Low)
            {
                if (LowSide(p) is Roofs.Flush or Roofs.Wall) cuts.Add(new(0, 0, 1));
                if (LowSide(p) is Roofs.Seam or Roofs.Joined) // Grat von unten: Der Zipfel vor der Blockecke gehört schon zum Nachbarn
                {
                    if (!p.Left) cuts.Add(new(0, 1, 0));
                    if (!p.Right) cuts.Add(new(16, -1, 0));
                }
                if (Roofs.Mitred(_mask, p.Dir + 2, after: true)) cuts.Add(new(0, 1, 1)); // Kehle an der Ecke der Traufe: links
                if (Roofs.Mitred(_mask, p.Dir + 2, after: false)) cuts.Add(new(16, -1, 1));
            }
            if (!p.High) return cuts;
            if (HighSide(p) is not (Roofs.Seam or Roofs.Joined)) cuts.Add(new(HighSide(p) == Roofs.Open ? 16 + top : 16, 0, -1));
            else // Kehle nach oben, ebenso
            {
                if (!p.Left) cuts.Add(new(0, 1, 0));
                if (!p.Right) cuts.Add(new(16, -1, 0));
            }
            return cuts;
        }

        /// <summary>
        /// Von wo bis wo die Fläche die Schräge hinauf reicht. Geht sie im Nachbarblock weiter, endet sie genau an der Grenze (quer zur
        /// Schräge); sonst reicht sie ein Stück darüber hinaus, und die Schnittkanten machen den Rest.
        /// </summary>
        private (float From, float To) Span(RoofPlane p, float eave)
        {
            float from = !p.Low ? -4 : LowSide(p) switch { Roofs.Open => -eave, Roofs.Seam or Roofs.Joined => 0, _ => -4 };
            return (from, p.High && HighSide(p) is Roofs.Seam or Roofs.Joined ? 16 : 20);
        }

        /// <summary>Beschneidet ein Vieleck und legt es in den Block. Eckenfolge gegen den Uhrzeigersinn, von außen gesehen.</summary>
        private void Add(RoofPlane p, List<RoofCut>? cuts, int tile, params ReadOnlySpan<RoofPoint> corners) => AddFace(p, cuts, tile, false, corners);

        private void AddFace(RoofPlane p, List<RoofCut>? cuts, int tile, bool below, params ReadOnlySpan<RoofPoint> corners)
        {
            var poly = new List<RoofPoint>(corners.ToArray());
            foreach (var cut in cuts ?? [])
            {
                var next = new List<RoofPoint>(poly.Count + 1);
                for (int i = 0; i < poly.Count; i++)
                {
                    var a = poly[i];
                    var b = poly[(i + 1) % poly.Count];
                    float da = cut.At(a), db = cut.At(b);
                    if (da >= -1e-4f) next.Add(a);
                    if (da > 1e-4f && db < -1e-4f || da < -1e-4f && db > 1e-4f) next.Add(RoofPoint.Mix(a, b, da / (da - db)));
                }
                poly = next;
                if (poly.Count < 3) return;
            }
            var points = new List<(float X, float Y, float Z, float S, float T)>(poly.Count);
            foreach (var q in poly)
            {
                var (x, y, z) = Turned(p.Dir, q.U, q.W, q.A + q.M);
                if (points.Count > 0 && Near(points[^1], x, y, z)) continue;
                points.Add((x, y, z, q.S, q.T));
            }
            while (points.Count > 1 && Near(points[0], points[^1].X, points[^1].Y, points[^1].Z)) points.RemoveAt(points.Count - 1);
            if (points.Count < 3) return;
            // Richtung der Fläche nach Newell, das hält auch bei schmalen Resten
            float nx = 0, ny = 0, nz = 0;
            for (int i = 0; i < points.Count; i++)
            {
                var a = points[i];
                var b = points[(i + 1) % points.Count];
                nx += (a.Y - b.Y) * (a.Z + b.Z);
                ny += (a.Z - b.Z) * (a.X + b.X);
                nz += (a.X - b.X) * (a.Y + b.Y);
            }
            float len = MathF.Sqrt(nx * nx + ny * ny + nz * nz);
            if (len < 0.02f) return; // Splitter unter einem Hundertstel Pixel
            _faces.Add(new([.. points], (nx / len, ny / len, nz / len), tile, below && ny > 0));
        }

        private static bool Near((float X, float Y, float Z, float S, float T) a, float x, float y, float z) =>
            MathF.Abs(a.X - x) + MathF.Abs(a.Y - y) + MathF.Abs(a.Z - z) < 2e-3f;

        // ---------------- Bausteine ----------------

        /// <summary>
        /// Kacheln je Pixel von A die Schräge hinauf: <see cref="Slant"/> in wahrer Länge, für Reihen, die im Bild neu anfangen;
        /// <see cref="Run"/> eine Kachel je Block (etwas gestreckt), für alles, was ohne Stoß von Block zu Block durchläuft.
        /// </summary>
        private const float Slant = 1.4142136f / 16, Run = 1f / 16;

        /// <summary>Streifen quer über die Fläche, von (a0, m0) unten nach (a1, m1) oben; Maserung oder Muster laufen die Schräge hinauf.</summary>
        private void Strip(RoofPlane p, List<RoofCut> cuts, int tile, float a0, float m0, float a1, float m1, float shift = 0, float v = 0, float u0 = -4, float u1 = 20)
        {
            float t0 = v - a0 * Slant, t1 = a1 == a0 ? t0 - MathF.Abs(m1 - m0) * Slant : v - a1 * Slant;
            Add(p, cuts, tile, new(u0, a0, m0, u0 / 16 + shift, t0), new(u1, a0, m0, u1 / 16 + shift, t0), new(u1, a1, m1, u1 / 16 + shift, t1), new(u0, a1, m1, u0 / 16 + shift, t1));
        }

        /// <summary>Unterseite der Deckung.</summary>
        private void Under(RoofPlane p, List<RoofCut> cuts, int tile, float a0, float a1, float m, float u0 = -4, float u1 = 20) =>
            Add(p, cuts, tile, new(u0, a1, m, u0 / 16, -a1 * Run), new(u1, a1, m, u1 / 16, -a1 * Run), new(u1, a0, m, u1 / 16, -a0 * Run), new(u0, a0, m, u0 / 16, -a0 * Run));

        /// <summary>Kante der Deckung an einer Seite, ein senkrechter Schnitt: <paramref name="left"/> nach links zeigend, sonst nach rechts.</summary>
        private void Rim(RoofPlane p, List<RoofCut> cuts, int tile, float u, bool left, float a0, float a1, float m0, float m1)
        {
            RoofPoint P(float a, float m) => new(u, a, m, m / 16, -a * Run);
            if (left) Add(p, cuts, tile, P(a1, m0), P(a0, m0), P(a0, m1), P(a1, m1));
            else Add(p, cuts, tile, P(a0, m0), P(a1, m0), P(a1, m1), P(a0, m1));
        }

        /// <summary>Senkrechter Schnitt quer zur Fläche bei w: nach vorn (zur Traufe) oder nach hinten zeigend.</summary>
        private void Chop(RoofPlane p, List<RoofCut> cuts, int tile, float w, bool front, float m0, float m1, float u0 = -4, float u1 = 20)
        {
            RoofPoint P(float u, float m) => new(u, w + m, m, u / 16, -2 * m / 16);
            if (front) Add(p, cuts, tile, P(u0, m0), P(u1, m0), P(u1, m1), P(u0, m1));
            else Add(p, cuts, tile, P(u1, m0), P(u0, m0), P(u0, m1), P(u1, m1));
        }

        /// <summary>Balken die Schräge hinauf (Sparren, Ortgangbrett, Falz).</summary>
        private void Beam(RoofPlane p, List<RoofCut> cuts, int tile, int endTile, float u0, float u1, float m0, float m1, float a0, float a1, bool top = false, bool bottom = true, bool foot = false)
        {
            float s = (u1 - u0) / 16, h = (m1 - m0) * Slant, t0 = -a0 * Run, t1 = -a1 * Run, o = 0.21f + u0 / 16;
            Add(p, cuts, tile, new(u0, a1, m0, o, t1), new(u0, a0, m0, o, t0), new(u0, a0, m1, o + h, t0), new(u0, a1, m1, o + h, t1));
            Add(p, cuts, tile, new(u1, a0, m0, o, t0), new(u1, a1, m0, o, t1), new(u1, a1, m1, o + h, t1), new(u1, a0, m1, o + h, t0));
            if (bottom) Add(p, cuts, tile, new(u0, a1, m0, o, t1), new(u1, a1, m0, o + s, t1), new(u1, a0, m0, o + s, t0), new(u0, a0, m0, o, t0));
            if (top) Add(p, cuts, tile, new(u0, a0, m1, o, t0), new(u1, a0, m1, o + s, t0), new(u1, a1, m1, o + s, t1), new(u0, a1, m1, o, t1));
            if (foot) Add(p, cuts, endTile, new(u0, a0, m0, 0.3f, 0.3f + h), new(u1, a0, m0, 0.3f + s, 0.3f + h), new(u1, a0, m1, 0.3f + s, 0.3f), new(u0, a0, m1, 0.3f, 0.3f));
        }

        /// <summary>
        /// Latte quer unter der Deckung. Die schmalen Seiten nehmen die Bildzeile, mit der die Unterseite an ihrer Kante aufhört: Mit eigenen Zeilen lagen dort zwei
        /// verschieden helle Fasern als dünne Linien nebeneinander.
        /// </summary>
        private void Batten(RoofPlane p, List<RoofCut> cuts, int tile, float a0, float a1, float m0, float m1)
        {
            float t0 = 0.4f + a0 / 16, h = 0.2f / TextureAtlas.TileSize, d = (a1 - a0) * Slant;
            RoofPoint P(float u, float a, float m, float t) => new(u, a, m, u / 16, t);
            Add(p, cuts, tile, P(-4, a1, m0, t0), P(20, a1, m0, t0), P(20, a0, m0, t0 + d), P(-4, a0, m0, t0 + d));
            Add(p, cuts, tile, P(-4, a0, m0, t0 + d), P(20, a0, m0, t0 + d), P(20, a0, m1, t0 + d + h), P(-4, a0, m1, t0 + d + h));
            AddFace(p, cuts, tile, true, P(20, a1, m0, t0), P(-4, a1, m0, t0), P(-4, a1, m1, t0 - h), P(20, a1, m1, t0 - h));
        }

        /// <summary>
        /// Kappe über jedem Knick, an dem die Fläche oben endet: auf First und Oberkante waagerecht, auf dem Grat schräg.
        /// <paramref name="shape"/> ist der Schnitt von außen unten bis zum Knick: Abstand vom Knick und Höhe über der Fläche;
        /// <paramref name="drop"/> die Höhe, in der sie innen aufliegt. <paramref name="collars"/>: zwei Muffen je Block, wie an Firstziegeln.
        /// </summary>
        private void Caps(RoofPlane p, int tile, int endTile, float over, float eave, float drop, (float E, float M)[] shape, bool collars = false)
        {
            (float E, float M)[] wide = [.. shape.Select((q, i) => (q.E > 0 ? q.E + 0.35f : 0, i == 0 ? q.M : q.M + 0.35f))];
            // First in der Blockmitte (halber Block je Strahl) und zwei Schrägen, die oben zusammenstoßen
            bool top = p.High && HighSide(p) == Roofs.Crest;
            if (top || IsCrest(p, 0) || IsCrest(p, 4))
            {
                bool left = top || IsCrest(p, 0), right = top || IsCrest(p, 4);
                float u0 = left ? LeftSide(p) == Roofs.Open ? -over : 0 : 8, u1 = right ? RightSide(p) == Roofs.Open ? 16 + over : 16 : 8;
                var cuts = Cuts(p, over);
                Crest(p, cuts, tile, endTile, top ? 16 : 8, u0, u1, left && LeftSide(p) != Roofs.Joined, right && RightSide(p) != Roofs.Joined, drop, shape);
                foreach (float u in (float[])[4, 12])
                    if (collars && u > u0 && u < u1) Crest(p, cuts, tile, endTile, top ? 16 : 8, u - 0.8f, u + 0.8f, true, true, drop, wide);
            }
            foreach (int ray in (int[])[1, 3, 5, 7])
            {
                if (!IsCrest(p, ray)) continue;
                // Grat: links vom Strahl 1 oder 5 (u = w), rechts vom Strahl 3 oder 7 (u = 16 − w)
                bool left = ray is 1 or 5, lower = ray is 1 or 3, foot = lower && LowSide(p) == Roofs.Open;
                bool tip = lower && IsCrest(p, ray == 1 ? 3 : 1); // zwei Grate laufen in der Mitte zusammen (Spitze)
                List<RoofCut>? cuts = tip ? [new(left ? 8 : -8, left ? -1 : 1, 0)] : null;
                Hip(p, cuts, tile, endTile, left, lower ? foot ? -eave : 0 : 8, lower ? 8 : 16, foot, false, drop, shape);
                if (collars) Hip(p, cuts, tile, endTile, left, lower ? 3.4f : 11.4f, lower ? 4.6f : 12.6f, true, true, drop, wide);
            }
        }

        /// <summary>Stück einer waagerechten Kappe von u0 bis u1 an der Linie w = <paramref name="line"/>.</summary>
        private void Crest(RoofPlane p, List<RoofCut> cuts, int tile, int endTile, float line, float u0, float u1, bool leftEnd, bool rightEnd, float drop, (float E, float M)[] shape)
        {
            RoofPoint P(float u, (float E, float M) q, float t) => new(u, line + q.M - q.E, q.M, u / 16, t);
            float t = 0;
            for (int i = 0; i + 1 < shape.Length; i++)
            {
                var (a, b) = (shape[i], shape[i + 1]);
                float next = t - MathF.Sqrt(2 * Sq((b.M - b.E - a.M + a.E + b.M - a.M) / 2) + 2 * Sq((a.E - b.E) / 2)) / 16;
                Add(p, cuts, tile, P(u0, a, t), P(u1, a, t), P(u1, b, next), P(u0, b, next));
                t = next;
            }
            foreach (bool left in (bool[])[true, false])
                if (left ? leftEnd : rightEnd)
                    CapEnd(p, endTile, !left, drop, shape, q => P(left ? u0 : u1, q, 0));
        }

        /// <summary>Stück einer Kappe auf dem Grat, waagerecht gemessen von w0 bis w1.</summary>
        private void Hip(RoofPlane p, List<RoofCut>? cuts, int tile, int endTile, bool left, float w0, float w1, bool foot, bool head, float drop, (float E, float M)[] shape)
        {
            RoofPoint P(float w, (float E, float M) q, float s) => new(left ? w + q.E : 16 - w - q.E, w + q.M, q.M, s, -w / 8);
            float s = 0;
            for (int i = 0; i + 1 < shape.Length; i++)
            {
                float next = s + MathF.Sqrt(Sq(shape[i + 1].E - shape[i].E) + 2 * Sq(shape[i + 1].M - shape[i].M)) / 16;
                RoofPoint a = P(w0, shape[i], s), b = P(w1, shape[i], s), c = P(w1, shape[i + 1], next), d = P(w0, shape[i + 1], next);
                if (left) Add(p, cuts, tile, a, b, c, d);
                else Add(p, cuts, tile, d, c, b, a);
                s = next;
            }
            if (foot) CapEnd(p, endTile, !left, drop, shape, q => P(w0, q, 0));
            if (head) CapEnd(p, endTile, left, drop, shape, q => P(w1, q, 0));
        }

        /// <summary>Stirnseite einer Kappe, je Stück des Schnitts ein Viereck (der Schnitt darf einspringen).</summary>
        private void CapEnd(RoofPlane p, int tile, bool turned, float drop, (float E, float M)[] shape, Func<(float E, float M), RoofPoint> at)
        {
            float Foot(float e) => drop + (shape[0].M - drop) * e / shape[0].E;
            for (int i = 0; i + 1 < shape.Length; i++)
            {
                var (a, b) = (shape[i], shape[i + 1]);
                RoofPoint[] end = [at((b.E, Foot(b.E))), at((a.E, Foot(a.E))), at(a), at(b)];
                for (int c = 0; c < 4; c++) end[c] = end[c] with { S = (end[c].W + end[c].U) / 16, T = -(end[c].A + end[c].M) / 16 };
                if (turned) Array.Reverse(end);
                Add(p, null, tile, end);
            }
        }

        private static float Sq(float v) => v * v;

        /// <summary>Endet das Stück an diesem Strahl, und fällt das Dach dahinter anders ab (Grat oder First, keine Kehle)?</summary>
        private bool IsCrest(RoofPlane p, int ray)
        {
            if (p.Count == 8 || (ray - p.From & 7) != 0 && (ray - p.From - p.Count & 7) != 0) return false;
            bool start = (ray - p.From & 7) == 0;
            int beyond = start ? ray + 7 : ray;
            int climb = ClimbAt(p.Dir, beyond);
            if (climb == p.Dir) return false;
            var (a, b) = (Rays[beyond & 7], Rays[beyond + 1 & 7]);
            var q = Turned(p.Dir, (8 + a.U + b.U) / 3, (8 + a.W + b.W) / 3, 0);
            return Roofs.Rise(p.Dir, q.X, q.Z) > Roofs.Rise(climb, q.X, q.Z);
        }

        /// <summary>Giebel an freien Seiten und Rückwand unter einer freien Oberkante: eine Wand aus <paramref name="tile"/>, außen und innen zu sehen.</summary>
        private void Gables(RoofPlane p, int tile, int inner, float inset, float thick)
        {
            foreach (bool left in (bool[])[true, false])
            {
                if (!(left ? p.Left : p.Right) || (left ? LeftSide(p) : RightSide(p)) is not (Roofs.Open or Roofs.Flush)) continue;
                float w0 = p.Has(left ? 0 : 3) ? 0 : 8, w1 = p.Has(left ? 7 : 4) ? 16 : 8;
                foreach (bool outside in (bool[])[true, false])
                {
                    float d = outside ? inset : inset + thick, u = left ? d : 16 - d;
                    RoofPoint P(float w, float h) => new(u, (w + h) / 2, (h - w) / 2, left == outside ? 1 - w / 16 : w / 16, 1 - h / 16);
                    if (left == outside) Add(p, null, outside ? tile : inner, P(w1, 0), P(w0, 0), P(w0, w0), P(w1, w1));
                    else Add(p, null, outside ? tile : inner, P(w0, 0), P(w1, 0), P(w1, w1), P(w0, w0));
                }
            }
            if (!p.High || HighSide(p) is not (Roofs.Open or Roofs.Flush)) return;
            foreach (bool outside in (bool[])[true, false])
            {
                float w = 16 - (outside ? inset : inset + thick);
                RoofPoint P(float u, float h) => new(u, (w + h) / 2, (h - w) / 2, outside ? 1 - u / 16 : u / 16, 1 - h / 16);
                if (outside) Add(p, null, tile, P(16, 0), P(0, 0), P(0, w), P(16, w));
                else Add(p, null, inner, P(0, 0), P(16, 0), P(16, w), P(0, w));
            }
        }

        private static int Tile(int k) => Modern.Tile(ModernGroup.Roofing, k);
    }

    private static List<ModelBox> RoofForm(ushort id, int mask) =>
        [.. Roofs.BoxesOf(id, mask).Select(b => new ModelBox(b.X0, b.Y0, b.Z0, b.X1, b.Y1, b.Z1, BlockRegistry.Get(id).TileSide))];

    /// <summary>Deckstoff in der Hand, am Boden und im Fach: steht aufrecht, die gute Seite nach vorn (+Z).</summary>
    private static IReadOnlyList<ModelBox>? RoofingItem(ushort id)
    {
        static int T(int k) => Modern.Tile(ModernGroup.Roofing, k);
        switch (id)
        {
            case ItemIds.WoodShingle: // nach oben dünner gespalten, unten faserig
            {
                int wood = T(8), end = T(7);
                return Separate([
                    new(4.2f, 1.4f, 7.2f, 11.8f, 6.5f, 9, wood, end, Grain: 1), new(4.2f, 6.5f, 7.2f, 11.8f, 11, 8.6f, wood, end, Grain: 1, Dv: 0.3f),
                    new(4.5f, 11, 7.2f, 11.8f, 15, 8.2f, wood, end, Grain: 1, Dv: 0.55f), new(4.2f, 0.7f, 7.2f, 7.6f, 1.4f, 8.9f, wood, end, Grain: 1),
                    new(9.4f, 0.9f, 7.3f, 11.4f, 1.4f, 8.8f, wood, end, Grain: 1),
                ]);
            }
            case ItemIds.RawRoofTile: return RoofTilePiece(BlockRegistry.TileClay, BlockRegistry.TileClay);
            case ItemIds.RoofTile: return RoofTilePiece(T(27), T(16));
            case ItemIds.SlatePlate: // unten gestutzte Ecken, zwei Nagellöcher, vorn ein abgeplatztes Stück
            {
                int slate = T(28), edge = T(18);
                return Separate([
                    new(3.4f, 3.4f, 7.6f, 12.6f, 14.8f, 8.5f, slate, edge), new(4.4f, 2.3f, 7.6f, 11.6f, 3.4f, 8.5f, slate, edge), new(5.6f, 1.3f, 7.6f, 10.4f, 2.3f, 8.5f, slate, edge),
                    new(4.1f, 5.2f, 8.3f, 9.2f, 12.6f, 8.75f, slate, edge, Du: 0.4f), new(4.9f, 13.4f, 8.3f, 5.5f, 14, 8.56f, edge), new(10.5f, 13.4f, 8.3f, 11.1f, 14, 8.56f, edge),
                ]);
            }
            default: return null;
        }
    }

    /// <summary>Ein Dachziegel: gewölbt, hinten oben die Nase, mit der er an der Latte hängt.</summary>
    private static IReadOnlyList<ModelBox> RoofTilePiece(int clay, int edge) => Separate([ // je Würfel der Vorlage 2,3 Pixel: drei breit, fünf lang und die Nase
        new(6.4f, 1.1f, 7.9f, 9.6f, 12.6f, 9.9f, clay, edge),
        new(4.55f, 1.1f, 7.1f, 6.4f, 12.6f, 9.2f, clay, edge), new(9.6f, 1.1f, 7.1f, 11.45f, 12.6f, 9.2f, clay, edge),
        new(6.85f, 12.6f, 7.3f, 9.15f, 14.9f, 9.2f, clay, edge),
    ]);

    /// <summary>Dachziegel zum Brennen hochkant gestapelt: vier Reihen nebeneinander, je acht hintereinander, in voller Größe (3 × 6 Pixel).</summary>
    private static IEnumerable<ModelBox> RoofTileStack(int count, int tile)
    {
        for (int i = 0; i < count; i++)
        {
            int k = i % 8, column = i / 8 % 4, layer = i / 32;
            float x = -6.6f + column * 3.4f + (k * 5 + column * 3) % 4 * 0.06f, y = layer * 6.1f, z = -7 + k * 1.76f, u = 0.13f * k, v = 0.21f * column;
            // gewölbt: in der Mitte vorn, an den Rändern zurück; so liegt Ziegel in Ziegel
            yield return new(x + 0.8f, y, z + 0.4f, x + 2.2f, y + 5, z + 1.4f, tile, Du: u, Dv: v);
            yield return new(x, y, z, x + 0.8f, y + 5, z + 1, tile, Du: u, Dv: v);
            yield return new(x + 2.2f, y, z, x + 3, y + 5, z + 1, tile, Du: u, Dv: v);
            yield return new(x + 1, y + 5, z + 0.1f, x + 2, y + 6, z + 1.1f, tile, Du: u, Dv: v);
        }
    }
}
