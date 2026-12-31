using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Kabel und die Stummel an Schaltern, Lampen und Türantrieben: Das Modell richtet sich nach den Nachbarn. Wer mit wem verbunden ist, sagen
/// allein <see cref="Cables.Touches"/> und <see cref="Cables.TouchesAround"/>, dieselben Regeln wie im Netz; hier steht nur, welchen Weg
/// der Strang nimmt. Beide Seiten einer Verbindung rechnen dieselbe Stelle auf der gemeinsamen Blockgrenze aus (<see cref="ExitOf"/>),
/// deshalb treffen sich die Stränge, ohne voneinander zu wissen.
/// </summary>
public static partial class Models
{
    /// <summary>Strang je Kabelart (Pixel): Abstand der Mitte von der Fläche und halbe Dicke. Kupfer läuft auf Haltern, die anderen liegen auf. Maße vorläufig.</summary>
    private static readonly (float Height, float Half)[] Strands = [(2.1f, 0.6f), (1.3f, 1.3f), (1.75f, 1.75f), (1.76f, 1.75f)];

    /// <summary>So weit ragt ein Strang an einer Außenkante über den Block hinaus, um die Ecke zu füllen (höchstens; Pixel).</summary>
    public const float LineOverhang = 3.1f;

    /// <summary>Kabelart eines Stummels, an dessen anderer Seite kein Kabel liegt (Lampe neben Schalter, Durchführung oder Akku): isoliert.</summary>
    private const int DefaultStub = 1;

    private static int StrandTile(int kind) => kind switch { 0 => Electrics.TileCopperWire, 1 => Electrics.TileCloth, 3 => Sl(Content.SteelTiles.Sheath), _ => Electrics.TileSheath };

    private static int LineIron => BlockRegistry.TileTransIron;

    // ---------------- Schlüssel nach den Nachbarn ----------------

    /// <summary>Wo der Strang seinen Block verlässt: gar nicht, geradeaus in seiner Höhe, an der Kante zu einer Fläche (+ deren Richtung), in der Mitte der Seite.</summary>
    private const int ExitNone = 0, ExitOwn = 1, ExitFace = 2, ExitMiddle = 8;

    private static readonly Dictionary<ulong, IReadOnlyList<ModelBox>> LineCache = new();

    /// <summary>Hat dieser Block Stränge, die von seinen Nachbarn abhängen (Kabel, Schalter, Türantrieb, Lampe)?</summary>
    public static bool HasLineContext(ushort id) => Electrics.Is(id) && Electrics.MountDir(id) >= 0;

    /// <summary>Modell mit den Strängen zu diesen Nachbarn (<paramref name="at"/> liest einen Block bei einem Versatz).</summary>
    public static IReadOnlyList<ModelBox> LineContext(ushort id, Func<int, int, int, ushort> at) => LineModel(LineKey(id, at));

    /// <summary>
    /// Alles, was das Modell von den Nachbarn wissen muss: Kennung (16 Bits), je Seite der Ausgang (4 Bits), bei Schaltern und Lampen dazu
    /// die Kabelart ihres Stummels je Seite (2 Bits) und die Verbindungen um Außenkanten (2 Bits, 0 keine, sonst Kabelart + 1; das Supraleiterkabel zählt um die Kante wie Starkstrom, mehr Bits sind nicht frei).
    /// </summary>
    public static ulong LineKey(ushort id, Func<int, int, int, ushort> at)
    {
        ulong key = id;
        int mount = Electrics.MountDir(id);
        if (mount < 0) return key;
        bool cable = Cables.Is(id);
        var hold = PowerNet.Dirs[mount];
        for (int d = 0; d < 6; d++)
        {
            var (dx, dy, dz) = PowerNet.Dirs[d];
            ushort side = at(dx, dy, dz);
            if (Electrics.Is(side) && Cables.Touches(id, d, side) && (cable || GivesPower(id, side)))
            {
                key |= (ulong)ExitOf(mount, d, side) << (16 + 4 * d);
                if (!cable) key |= (ulong)StubKind(side) << (40 + 2 * d);
            }
            if (PowerNet.AxisOf(mount) == PowerNet.AxisOf(d)) continue;
            ushort around = at(dx + hold.X, dy + hold.Y, dz + hold.Z);
            if (Electrics.Is(around) && Cables.TouchesAround(id, d, side, around)) key |= (ulong)(cable ? 1 : System.Math.Min(StubKind(around), 2) + 1) << (52 + 2 * d);
        }
        return key;
    }

    /// <summary>
    /// Kommt über diesen Nachbarn Strom zu einer Lampe oder einem Schalter? Zwei Lampen nebeneinander sind im Netz zwei Enden; ein Draht
    /// dazwischen sähe nach einer Leitung aus, die es nicht gibt.
    /// </summary>
    private static bool GivesPower(ushort id, ushort side) => Electrics.PartOf(id) == ElectricPart.Switch
        || Electrics.PartOf(id) == ElectricPart.Relay || Electrics.PartOf(side) == ElectricPart.Relay // Steuerkasten
        || Electrics.PartOf(id) == ElectricPart.Insulator
        || Electrics.PartOf(side) is ElectricPart.Cable or ElectricPart.Duct or ElectricPart.Switch or ElectricPart.Battery or ElectricPart.Pole or ElectricPart.Insulator || Electrics.IsGenerator(side);

    private static int StubKind(ushort neighbor) => Cables.Is(neighbor) ? Cables.Of(neighbor).Index : Constructs.IsInWall(neighbor) ? Constructs.InWallKind(neighbor).Index : DefaultStub;

    /// <summary>
    /// Ausgang eines Teils an der Fläche <paramref name="mount"/> zur Seite <paramref name="d"/>. Aus beiden Blöcken gerechnet kommt
    /// dieselbe Stelle heraus: Jeder der beiden, dessen Fläche quer zur Grenze liegt, legt den Abstand zu ihr fest; wer frei ist, richtet
    /// sich nach dem anderen (Innenecke). Liegen sich die Flächen gegenüber, treffen sie sich in der Mitte; dort sitzt auch die Hülse der
    /// Durchführung.
    /// </summary>
    private static int ExitOf(int mount, int d, ushort side)
    {
        bool across = PowerNet.AxisOf(mount) != PowerNet.AxisOf(d);
        int other = Electrics.MountDir(side);
        if (Electrics.PartOf(side) == ElectricPart.Duct) return ExitMiddle;
        if (other < 0 || PowerNet.AxisOf(other) == PowerNet.AxisOf(d)) return across ? ExitOwn : ExitMiddle;
        if (across && other == mount) return ExitOwn;
        return across && other == PowerNet.Opposite(mount) ? ExitMiddle : ExitFace + other;
    }

    /// <summary>Das Modell zu einem Schlüssel aus <see cref="LineKey"/>; für denselben Schlüssel immer dasselbe Objekt.</summary>
    public static IReadOnlyList<ModelBox> LineModel(ulong key)
    {
        ushort id = (ushort)key;
        if (key == id) return Block(id)!; // ohne Verbindung
        lock (Lock)
        {
            if (LineCache.TryGetValue(key, out var cached)) return cached;
        }
        var built = Separate(Cables.Is(id) ? CableShape(key) : [.. Stubs(key), .. Block(id)!]); // Stränge zuerst: der spätere Quader rückt ein
        lock (Lock)
        {
            if (LineCache.TryGetValue(key, out var first)) return first; // ein anderer Netzbauer war schneller
            LineCache[key] = built;
        }
        return built;
    }

    private static int KeyExit(ulong key, int d) => (int)(key >> (16 + 4 * d)) & 15;
    private static int KeyKind(ulong key, int d) => (int)(key >> (40 + 2 * d)) & 3;
    private static int KeyAround(ulong key, int d) => (int)(key >> (52 + 2 * d)) & 3;

    // ---------------- Weg des Strangs ----------------

    /// <summary>
    /// Ein gerades Stück entlang <paramref name="Axis"/> von <paramref name="Lo"/> bis <paramref name="Hi"/>; <paramref name="A"/> und
    /// <paramref name="B"/> sind die Mitte auf den beiden anderen Achsen, <paramref name="Back"/> die Fläche dahinter (−1: frei in der
    /// Luft). Die schmale Lage obenauf (<see cref="Strand"/>) hat eigene Enden. Offene Stücke reichen bis an die Blockgrenze, dort geht
    /// der Nachbar weiter. Um <paramref name="Slim"/> ist das Stück ringsum dünner.
    /// </summary>
    private readonly record struct LineRun(int Axis, float Lo, float Hi, float CapLo, float CapHi, float A, float B, int Back, bool Open, float Slim = 0);

    /// <summary>
    /// Womit ein Stück beginnt: im Knoten hindurch, am Körper des Teils, seitlich an einem Strang auf derselben Fläche oder auf einem Strang,
    /// der quer dazu auf der Fläche davor liegt; in der Kante zweier Flächen neben einem Strang auf der anderen. Stücke stoßen aneinander, statt sich zu durchdringen: So liegt nirgends Fläche in Fläche,
    /// und <see cref="Separate(IReadOnlyList{ModelBox})"/> verschiebt keinen Strang, der drüben genau weitergehen soll.
    /// </summary>
    private enum LineStart { Through, Body, Beside, OnTop, Edge }

    /// <summary>Stelle auf der Achse der Fläche <paramref name="face"/>, <paramref name="t"/> Pixel von ihr entfernt.</summary>
    private static float LineAt(int face, float t) => (face & 1) == 0 ? 16 - t : t;

    /// <summary>Sammelt die Stücke eines Teils: Knoten in der Mitte seiner Fläche, von dort Wege zu den Seiten.</summary>
    /// <param name="mount">Fläche, an der das Teil hängt.</param>
    /// <param name="kind">Kabelart.</param>
    /// <param name="through">Achse, deren Stücke durch den Knoten gehen; die übrigen stoßen seitlich an (nur bei Kabeln).</param>
    /// <param name="body">So weit reicht der Körper des Teils vom Knoten in diese Richtung; null bei Kabeln.</param>
    private sealed class LinePath(int mount, int kind, int through, Func<int, float>? body = null)
    {
        private readonly float _h = Strands[kind].Height, _r = Strands[kind].Half;
        public readonly List<LineRun> Runs = [];

        /// <summary>Stellen für Schellen und Halter: Achse des Stücks, Stelle darauf, seine Mitte und die Fläche dahinter.</summary>
        public readonly List<(int Axis, float At, float A, float B, int Back)> Clamps = [];

        /// <summary>Richtungen, in die Stränge den Knoten verlassen (Bits).</summary>
        public int Leaves { get; private set; }

        public float[] Node()
        {
            float[] n = [8, 8, 8];
            n[mount >> 1] = LineAt(mount, _h);
            return n;
        }

        private static float[] With(float[] p, int axis, float value)
        {
            float[] q = [p[0], p[1], p[2]];
            q[axis] = value;
            return q;
        }

        public void To(int d, int exit, bool around)
        {
            var n = Node();
            int axis = d >> 1;
            bool across = axis != mount >> 1;
            float border = LineAt(d, 0);
            if (around)
            {
                // um die Kante: über die Grenze hinaus, bis die Ecke gefüllt ist. Beide Partner füllen sie; damit nichts flimmert, endet
                // jeder unter der Oberseite des anderen (das bricht zugleich die Kante), und einer der beiden (er hat die kleinere Achse im
                // Rücken) ist etwas dünner. Mit 0,42 liegt das Ende auch bei verschiedenen Arten in keiner Ebene des Partners
                float end = LineAt(d, -(_h + _r - 0.42f)), from = LineAt(d, 0.2f), lo = MathF.Min(from, end), hi = MathF.Max(from, end);
                var (a, b) = Pair(n, axis);
                Runs.Add(new LineRun(axis, lo, hi, lo, hi, a, b, mount, true, mount >> 1 < axis ? 0.12f : 0));
            }
            if (exit == ExitOwn || around) First(n, With(n, axis, border), open: true, clampAt: LineAt(d, 4));
            if (exit is >= ExitFace and < ExitFace + 6)
            {
                int face = exit - ExitFace;
                var m = With(n, face >> 1, LineAt(face, _h));
                First(n, m);
                // Läuft es in der Kante zweier Flächen weiter, liegt der Partner auf der anderen: beide nehmen dieselbe als Rücken
                int back = across ? System.Math.Min(mount, face) : face;
                Run(m, With(m, axis, border), back, !across ? LineStart.OnTop : back == mount ? LineStart.Beside : LineStart.Edge, open: true, clampAt: d == mount ? null : LineAt(d, 4));
            }
            else if (exit == ExitMiddle && across)
            {
                // zur Mitte der Seite: am Boden bis kurz vor die Grenze, dort an der Wand des Nachbarn entlang
                var m = With(n, axis, LineAt(d, _h));
                var middle = With(m, mount >> 1, 8);
                First(n, m, clampAt: LineAt(d, 5.5f));
                Run(m, middle, d, LineStart.OnTop);
                Run(middle, With(middle, axis, border), -1, LineStart.Through, open: true);
            }
            else if (exit == ExitMiddle && body is null) First(n, With(n, axis, border), open: true);
            else if (exit == ExitMiddle && d != mount)
            {
                // Lampe oder Schalter, das Kabel kommt von vorn: der Draht läuft außen um den Körper herum
                int away = mount >> 1 == 1 ? 0 : 1;
                var a = With(n, away, 8 + LineDetour);
                var b = With(a, axis, LineAt(d, _h));
                var c = With(b, away, 8);
                First(n, a);
                Run(a, b, -1, LineStart.OnTop);
                Run(b, c, -1, LineStart.Beside);
                Run(c, With(c, axis, border), -1, LineStart.Through, open: true);
            }
        }

        /// <summary>Stück, das am Knoten beginnt.</summary>
        private void First(float[] n, float[] q, bool open = false, float? clampAt = null)
        {
            int axis = n[0] != q[0] ? 0 : n[1] != q[1] ? 1 : 2;
            Leaves |= 1 << (axis * 2 + (q[axis] > n[axis] ? 0 : 1));
            Run(n, q, axis == mount >> 1 ? -1 : mount, body is not null ? LineStart.Body : axis == through ? LineStart.Through : LineStart.Beside, open, clampAt);
        }

        private void Run(float[] p, float[] q, int back, LineStart start, bool open = false, float? clampAt = null)
        {
            int axis = p[0] != q[0] ? 0 : p[1] != q[1] ? 1 : 2, sign = q[axis] > p[axis] ? 1 : -1;
            float cap = _r * CapWidth;
            var (skip, skipCap) = start switch
            {
                LineStart.Through => (-_r, -cap),
                LineStart.Body => (body!(axis * 2 + (sign > 0 ? 0 : 1)), body(axis * 2 + (sign > 0 ? 0 : 1))),
                LineStart.Beside => (_r, cap),
                LineStart.Edge => (_r, _r),
                _ => (kind == 0 ? _r : _r * CapStep, _r),
            };
            float from = p[axis] + sign * skip, fromCap = p[axis] + sign * skipCap, to = q[axis] + (open ? 0 : sign * _r), toCap = q[axis] + (open ? 0 : sign * cap);
            var (a, b) = Pair(p, axis);
            Add(new LineRun(axis, MathF.Min(from, to), MathF.Max(from, to), MathF.Min(fromCap, toCap), MathF.Max(fromCap, toCap), a, b, back, open));
            if (clampAt is { } at && !Clamps.Contains((axis, at, a, b, back))) Clamps.Add((axis, at, a, b, back));
        }

        /// <summary>Stücke auf derselben Linie, die sich berühren, werden eines: gerade Leitungen sind so ein einziger Quader.</summary>
        private void Add(LineRun run)
        {
            for (int k = 0; k < Runs.Count; k++)
            {
                var o = Runs[k];
                if (o.Axis != run.Axis || o.A != run.A || o.B != run.B || o.Back != run.Back || o.Slim != run.Slim || o.Lo > run.Hi || run.Lo > o.Hi) continue;
                Runs.RemoveAt(k);
                Add(run with
                {
                    Lo = MathF.Min(o.Lo, run.Lo), Hi = MathF.Max(o.Hi, run.Hi), CapLo = MathF.Min(o.CapLo, run.CapLo), CapHi = MathF.Max(o.CapHi, run.CapHi),
                    Open = o.Open || run.Open,
                });
                return;
            }
            Runs.Add(run);
        }
    }

    /// <summary>Die schmale Lage eines dicken Strangs: Breite und Höhe ihrer Unterkante, als Anteil der halben Dicke.</summary>
    private const float CapWidth = 0.6f, CapStep = 0.4f;

    /// <summary>
    /// Achse, deren Stücke durch den Knoten gehen: quer zur Fläche, wenn dort etwas ankommt, sonst die, auf der beide Seiten belegt sind.
    /// </summary>
    private static int ThroughAxis(ulong key, int mount)
    {
        int leaves = 0;
        for (int d = 0; d < 6; d++)
        {
            int exit = KeyExit(key, d);
            if (exit == ExitOwn || exit == ExitMiddle || KeyAround(key, d) != 0) leaves |= 1 << d;
            if (exit is >= ExitFace and < ExitFace + 6) leaves |= 1 << (exit - ExitFace);
        }
        if ((leaves >> (mount & ~1) & 3) != 0) return mount >> 1;
        for (int axis = 0; axis < 3; axis++)
            if ((leaves >> (2 * axis) & 3) == 3) return axis;
        return System.Numerics.BitOperations.TrailingZeroCount(leaves | 64) >> 1;
    }

    /// <summary>So weit außen läuft ein Draht an einer Lampe vorbei (Pixel von der Mitte).</summary>
    private const float LineDetour = 6.2f;

    // ---------------- Quader ----------------

    /// <summary>Quader aus drei Achsen mit je einem Bereich (die Enden dürfen vertauscht sein).</summary>
    private static ModelBox LineBox(int a0, float p0, float q0, int a1, float p1, float q1, int a2, float p2, float q2, int tile, int end = -1)
    {
        Span<float> lo = stackalloc float[3], hi = stackalloc float[3];
        (lo[a0], hi[a0]) = (MathF.Min(p0, q0), MathF.Max(p0, q0));
        (lo[a1], hi[a1]) = (MathF.Min(p1, q1), MathF.Max(p1, q1));
        (lo[a2], hi[a2]) = (MathF.Min(p2, q2), MathF.Max(p2, q2));
        return new ModelBox(lo[0], lo[1], lo[2], hi[0], hi[1], hi[2], tile, end);
    }

    /// <summary>
    /// Quader um ein Stück herum oder auf ihm: <paramref name="side"/> zu beiden Seiten, von <paramref name="t0"/> bis <paramref name="t1"/>
    /// über der Fläche. In Ecken liegt das Stück nah an der Grenze; Schellen enden dort.
    /// </summary>
    private static ModelBox LineRib(int axis, float lo, float hi, float a, float b, int back, float side, float t0, float t1, int tile)
    {
        int depth = back >> 1, wide = 3 - axis - depth;
        float c = wide < 3 - axis - wide ? a : b; // A gehört zur kleineren der beiden anderen Achsen
        return LineBox(axis, lo, hi, wide, MathF.Max(0, c - side), MathF.Min(16, c + side), depth, LineAt(back, t0), LineAt(back, t1), tile);
    }

    /// <summary>Quader auf dem Knoten: nach beiden Seiten <paramref name="half"/>, von <paramref name="t0"/> bis <paramref name="t1"/> über der Fläche.</summary>
    private static ModelBox LineStud(int mount, float half, float t0, float t1, int tile, float half2 = 0)
    {
        int depth = mount >> 1, u = depth == 0 ? 1 : 0, v = 3 - depth - u;
        if (half2 == 0) half2 = half;
        return LineBox(u, 8 - half, 8 + half, v, 8 - half2, 8 + half2, depth, LineAt(mount, t0), LineAt(mount, t1), tile);
    }

    /// <summary>Der Strang eines Stücks: dünner Draht ein Quader, dickes Kabel eine breite Lage und eine schmalere obenauf, damit es rund wirkt.</summary>
    private static void Strand(List<ModelBox> list, in LineRun run, int kind)
    {
        var (h, r) = Strands[kind];
        r -= run.Slim;
        int tile = StrandTile(kind);
        float cap = r * CapWidth;
        if (run.Back < 0)
        {
            int u = run.Axis == 0 ? 1 : 0, v = 3 - run.Axis - u;
            if (kind == 0) { list.Add(LineBox(run.Axis, run.Lo, run.Hi, u, run.A - r, run.A + r, v, run.B - r, run.B + r, tile)); return; }
            list.Add(LineBox(run.Axis, run.Lo, run.Hi, u, run.A - r, run.A + r, v, run.B - cap, run.B + cap, tile));
            list.Add(LineBox(run.Axis, run.Lo, run.Hi, u, run.A - cap, run.A + cap, v, run.B + cap, run.B + r, tile));
            list.Add(LineBox(run.Axis, run.Lo, run.Hi, u, run.A - cap, run.A + cap, v, run.B - r, run.B - cap, tile));
            return;
        }
        if (kind == 0) { list.Add(LineRib(run.Axis, run.Lo, run.Hi, run.A, run.B, run.Back, r, h - r, h + r, tile)); return; }
        float step = h + r * CapStep;
        list.Add(LineRib(run.Axis, run.Lo, run.Hi, run.A, run.B, run.Back, r, h - r, step, tile));
        if (run.CapHi - run.CapLo > 0.01f) list.Add(LineRib(run.Axis, run.CapLo, run.CapHi, run.A, run.B, run.Back, cap, step, h + r, tile));
    }

    /// <summary>Alle Stränge eines Teils. Zuerst die bis zur Grenze: Bei deckungsgleichen Flächen rückt immer der spätere Quader ein.</summary>
    private static void AddStrands(List<ModelBox> list, LinePath path, int kind)
    {
        foreach (var run in path.Runs.OrderByDescending(r => r.Open)) Strand(list, run, kind);
    }

    // ---------------- Kabel ----------------

    /// <summary>
    /// Ein Kabel zu seinem Schlüssel. Kupfer: blanker Draht über Keramikhaltern; isoliert: umwickeltes Kabel mit Messingklammern;
    /// Starkstrom: schwarzer Mantel unter Eisenschellen. Wo mehr als zwei Stränge zusammenkommen oder einer in die Fläche geht, sitzt eine
    /// Dose. Ohne Verbindung liegt ein kurzes Stück mit zwei blanken Enden da.
    /// </summary>
    private static List<ModelBox> CableShape(ulong key)
    {
        ushort id = (ushort)key;
        int mount = Cables.MountDir(id), kind = Cables.Of(id).Index, tile = StrandTile(kind);
        var (h, r) = Strands[kind];
        var path = new LinePath(mount, kind, ThroughAxis(key, mount));
        bool into = false, off = false;
        for (int d = 0; d < 6; d++)
        {
            int exit = KeyExit(key, d);
            bool around = KeyAround(key, d) != 0;
            if (exit == ExitNone && !around) continue;
            path.To(d, exit, around);
            into |= d == mount;
            off |= d == PowerNet.Opposite(mount) && exit == ExitMiddle;
        }
        var list = new List<ModelBox>();
        int flat = path.Leaves & ~(3 << (mount & ~1)); // Stränge in der Fläche
        int count = System.Numerics.BitOperations.PopCount((uint)flat);
        var node = path.Node();
        int u = mount >> 1 == 0 ? 2 : 0; // Richtung des losen Stücks: waagerecht
        if (count + (off ? 1 : 0) == 0 && !into)
        {
            float a = u == 0 ? node[1] : node[0], b = u == 2 ? node[1] : node[2];
            Strand(list, new LineRun(u, 3.6f, 12.4f, 4.1f, 11.9f, a, b, mount, false), kind);
            Tip(list, u, 3.6f, -1, node, kind);
            Tip(list, u, 12.4f, 1, node, kind);
            path.Clamps.Add((u, 5.4f, a, b, mount));
            path.Clamps.Add((u, 10.6f, a, b, mount));
        }
        AddStrands(list, path, kind);
        if (count == 1 && !into && !off) // das Ende der Leitung: der blanke Kern schaut hervor
        {
            int d = System.Numerics.BitOperations.TrailingZeroCount(flat), sign = (d & 1) == 0 ? -1 : 1;
            Tip(list, d >> 1, 8 + sign * r, sign, node, kind);
        }
        bool box = count + (off ? 1 : 0) + (into ? 1 : 0) > 2 || into || off;
        switch (kind)
        {
            case 0:
                Knob(list, mount, node, big: box);
                foreach (var (axis, at, a, b, back) in path.Clamps)
                    if (back != mount || (a, b) != Pair(node, axis)) KnobOn(list, axis, at, a, b, back); // Stücke, die nicht über die Mitte laufen, brauchen einen eigenen Halter
                break;
            case 1:
                if (box)
                {
                    list.Add(LineStud(mount, 2.7f, 0, 2.9f, Electrics.TileCeramic));
                    list.Add(LineStud(mount, 2.1f, 2.9f, 3.5f, Electrics.TileCeramic));
                    list.Add(LineStud(mount, 0.6f, 3.5f, 3.8f, Electrics.TileBrass));
                }
                foreach (var (axis, at, a, b, back) in path.Clamps)
                    list.Add(LineRib(axis, at - 0.45f, at + 0.45f, a, b, back, r + 0.45f, 0, h + r + 0.3f, Electrics.TileBrass));
                break;
            case 3: // Supraleiter: Wellrohr aus Edelstahl, das kalte Stück im Knoten steckt in einer Isolierdose
                if (box)
                {
                    list.Add(LineStud(mount, 3.1f, 0, 3.6f, Sl(Content.SteelTiles.SheathBand)));
                    list.Add(LineStud(mount, 2.3f, 3.6f, 4.2f, Sl(Content.SteelTiles.Sheath)));
                    list.Add(LineStud(mount, 0.7f, 4.2f, 4.7f, LineIron));
                }
                foreach (var (axis, at, a, b, back) in path.Clamps)
                {
                    list.Add(LineRib(axis, at - 0.95f, at + 0.95f, a, b, back, r + 0.35f, 0, h + r * CapStep + 0.3f, Sl(Content.SteelTiles.SheathBand)));
                    list.Add(LineRib(axis, at - 0.95f, at + 0.95f, a, b, back, r * CapWidth + 0.35f, h + r * CapStep + 0.3f, h + r + 0.3f, Sl(Content.SteelTiles.SheathBand)));
                    list.Add(LineRib(axis, at - 0.5f, at + 0.5f, a, b, back, r + 1.5f, 0, 0.55f, LineIron)); // Fuß der Schelle
                }
                break;
            default:
                if (box)
                {
                    list.Add(LineStud(mount, 3.3f, 0, 3.9f, LineIron));
                    list.Add(LineStud(mount, 2.6f, 3.9f, 4.4f, LineIron));
                    foreach (var (su, sv) in ((int, int)[])[(1, 1), (1, -1), (-1, 1), (-1, -1)]) // Schrauben des Deckels
                        list.Add(Bolt(mount, su * 1.8f, sv * 1.8f, 4.4f, 4.7f));
                }
                foreach (var (axis, at, a, b, back) in path.Clamps)
                {
                    list.Add(LineRib(axis, at - 0.7f, at + 0.7f, a, b, back, r + 0.5f, 0, h + r * CapStep + 0.4f, LineIron));
                    list.Add(LineRib(axis, at - 0.7f, at + 0.7f, a, b, back, r * CapWidth + 0.5f, h + r * CapStep + 0.4f, h + r + 0.4f, LineIron));
                    list.Add(LineRib(axis, at - 0.85f, at + 0.85f, a, b, back, r + 1.7f, 0, 0.6f, LineIron)); // die Laschen auf der Fläche
                }
                break;
        }
        return list;
    }

    private static (float A, float B) Pair(float[] p, int axis) => (axis == 0 ? p[1] : p[0], axis == 2 ? p[1] : p[2]);

    /// <summary>Blankes Ende: ein Stück Kupfer, das aus dem Strang ragt (beim Kupferdraht selbst nicht nötig).</summary>
    private static void Tip(List<ModelBox> list, int axis, float at, int sign, float[] node, int kind)
    {
        if (kind == 0) return;
        float r = kind == 1 ? 0.6f : 0.95f;
        var (a, b) = Pair(node, axis);
        int u = axis == 0 ? 1 : 0, v = 3 - axis - u;
        list.Add(LineBox(axis, at, at + sign * 1.3f, u, a - r, a + r, v, b - r, b + r, Electrics.TileCopperWire));
    }

    /// <summary>Keramikhalter am Knoten: Fuß, Hals mit dem Draht darin, Kopf.</summary>
    private static void Knob(List<ModelBox> list, int mount, float[] node, bool big)
    {
        float s = big ? 1.45f : 1;
        int tile = Electrics.TileCeramic;
        list.Add(LineStud(mount, 1.5f * s, 0, 1.3f, tile));
        list.Add(LineStud(mount, 1.05f * s, 1.3f, 2.9f, tile));
        list.Add(LineStud(mount, 1.4f * s, 2.9f, 3.6f, tile));
    }

    private static void KnobOn(List<ModelBox> list, int axis, float at, float a, float b, int back)
    {
        int tile = Electrics.TileCeramic;
        list.Add(LineRib(axis, at - 1.2f, at + 1.2f, a, b, back, 1.2f, 0, 1.3f, tile));
        list.Add(LineRib(axis, at - 0.95f, at + 0.95f, a, b, back, 0.95f, 1.3f, 3, tile));
    }

    private static ModelBox Bolt(int mount, float du, float dv, float t0, float t1)
    {
        int depth = mount >> 1, u = depth == 0 ? 1 : 0, v = 3 - depth - u;
        return LineBox(u, 7.65f + du, 8.35f + du, v, 7.65f + dv, 8.35f + dv, depth, LineAt(mount, t0), LineAt(mount, t1), LineIron);
    }

    // ---------------- Stummel ----------------

    /// <summary>So weit reicht der Körper des Teils von der Mitte seiner Fläche; dort beginnt der Stummel.</summary>
    private static float StubStart(ushort id, int d) => Electrics.PartOf(id) switch
    {
        ElectricPart.Switch => d >> 1 == 1 ? 5.2f : 3.6f, // sein Brett ist höher als breit
        ElectricPart.DoorDrive => 4,
        _ when Estate.IsClimateUnit(id) => d >> 1 == 1 ? 5 : 6.8f, // Klimagerät an der Wand
        _ when Modern.Is(id) => d >> 1 == 1 ? 6 : 5, // Kästen der Moderne an der Wand (Steuerkasten)
        ElectricPart.Insulator => d >> 1 == (PowerNet.AxisOf(Electrics.MountDir(id)) == 0 ? 2 : 0) ? 6 : 3, // sein Brett ist breiter als hoch
        _ when Content.HouseIds.Is(id) => HouseStub(id, d), // Paket House
        _ => ElectricLamps.Of(id) is { Key: "bulb_lamp" } ? 2 : 1.6f,
    };

    /// <summary>Stränge von Schalter, Türantrieb oder Lampe zu ihren Nachbarn, je in der Art des Kabels, das ankommt.</summary>
    private static List<ModelBox> Stubs(ulong key)
    {
        ushort id = (ushort)key;
        int mount = Electrics.MountDir(id);
        var paths = new LinePath?[Strands.Length]; // je Kabelart eine Sammlung: gleiche Stücke fallen zusammen
        for (int d = 0; d < 6; d++)
        {
            if (d == mount) continue; // geht durch die Fläche, an der das Teil hängt: verdeckt
            if (KeyExit(key, d) != ExitNone) Path(KeyKind(key, d)).To(d, KeyExit(key, d), false);
            if (KeyAround(key, d) != 0) Path(KeyAround(key, d) - 1).To(d, ExitNone, true);
        }
        var list = new List<ModelBox>();
        for (int kind = 0; kind < paths.Length; kind++)
            if (paths[kind] is { } path) AddStrands(list, path, kind);
        return list;

        LinePath Path(int kind) => paths[kind] ??= new LinePath(mount, kind, -1, d => StubStart(id, d));
    }
}
