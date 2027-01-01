using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Lage eines frei stehenden Teils: Ursprung und drei Achsen, rechts, hoch und voraus (Länge 1, rechtshändig).</summary>
public readonly record struct SpanFrame(Vec3d At, Vec3d Right, Vec3d Up, Vec3d Ahead)
{
    /// <summary>Voraus in Richtung <paramref name="way"/>, oben so weit oben wie möglich.</summary>
    public static SpanFrame Along(Vec3d at, Vec3d way, Vec3d? up = null)
    {
        var z = way.Normalized();
        var u = up ?? (System.Math.Abs(z.Y) > 0.98 ? new Vec3d(1, 0, 0) : new Vec3d(0, 1, 0));
        var x = Cross(u, z).Normalized();
        return new(at, x, Cross(z, x), z);
    }

    public static Vec3d Cross(Vec3d a, Vec3d b) => new(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);

    /// <summary>Um die Achse voraus gedreht (Bogenmaß).</summary>
    public SpanFrame Rolled(double by) => this with { Right = Right * System.Math.Cos(by) + Up * System.Math.Sin(by), Up = Up * System.Math.Cos(by) - Right * System.Math.Sin(by) };

    public Vec3d Point(double x, double y, double z) => At + Right * x + Up * y + Ahead * z;
}

// Paket Spans: was zwischen den Blöcken gespannt ist. Alles wird ab einem freien Ursprung gemessen, damit die Zahlen auch fern vom Weltursprung genau bleiben
public static partial class Models
{
    /// <summary>Teile (Pixel) in eine freie Lage setzen; Licht und Seitenschatten stimmen danach.</summary>
    public static void EmitSpan(MeshData m, IReadOnlyList<ModelBox> boxes, SpanFrame f, Vec3d origin, (float Sky, float Block) light)
    {
        int from = m.VertexCount;
        Emit(m, boxes, 0, 0, 0, light.Sky, light.Block);
        var at = f.At - origin;
        for (int i = from; i < m.VertexCount; i++)
        {
            double x = m.Positions[i * 3], y = m.Positions[i * 3 + 1], z = m.Positions[i * 3 + 2], a = m.Normals[i * 3], b = m.Normals[i * 3 + 1], c = m.Normals[i * 3 + 2];
            var p = at + f.Right * x + f.Up * y + f.Ahead * z;
            var n = f.Right * a + f.Up * b + f.Ahead * c;
            (m.Positions[i * 3], m.Positions[i * 3 + 1], m.Positions[i * 3 + 2]) = ((float)p.X, (float)p.Y, (float)p.Z);
            (m.Normals[i * 3], m.Normals[i * 3 + 1], m.Normals[i * 3 + 2]) = ((float)n.X, (float)n.Y, (float)n.Z);
            m.Shades[i] = Shade((float)n.X, (float)n.Y, (float)n.Z);
        }
    }

    /// <summary>Seil zwischen zwei Stellen, gemessen ab <paramref name="origin"/>.</summary>
    private static void SpRope(MeshData m, Vec3d from, Vec3d to, Vec3d origin, Func<Vec3d, (float, float)> light, int tile, float half, int steps = 1, Func<double, Vec3d>? path = null) =>
        EmitWire(m, from - origin, to - origin, default, p => light(p + origin), tile, half, half, steps, path is null ? t => from - origin + (to - from) * t : t => path(t) - origin);

    private static IReadOnlyList<ModelBox> SpLinkBoxes(float length, float wide, float t, int tile)
    {
        var l = new List<ModelBox>();
        SpLink(l, 0, 0, 0, 0, false, length, wide, t, tile);
        return l;
    }

    private static IReadOnlyList<ModelBox> HeavyLink => field ??= SpLinkBoxes(5.3f, 2.6f, 0.75f, SpIron);
    private static IReadOnlyList<ModelBox> FineLink => field ??= SpLinkBoxes(3.5f, 1.9f, 0.55f, SpIron);

    /// <summary>Ein schweres oder feines Kettenglied, längs Z um den Ursprung.</summary>
    public static IReadOnlyList<ModelBox> ChainLink(bool heavy) => heavy ? HeavyLink : FineLink;

    /// <summary>
    /// Lage der Kettenglieder längs <paramref name="path"/> (0 bis 1), jedes zweite hochkant. <paramref name="slide"/> (Blöcke) schiebt die Glieder weiter: So läuft sie
    /// über die Rolle.
    /// </summary>
    public static IEnumerable<SpanFrame> ChainLinks(Func<double, Vec3d> path, double length, bool heavy, double slide = 0)
    {
        double pitch = heavy ? 0.24 : 0.16, two = pitch * 2, first = (slide % two + two) % two;
        int k = first >= pitch ? 1 : 0;
        for (double d = first - k * pitch; d <= length; d += pitch, k++)
        {
            double t = length < 1e-6 ? 0 : d / length, e = System.Math.Min(0.4, 0.06 / System.Math.Max(length, 0.1));
            var way = path(System.Math.Min(1, t + e)) - path(System.Math.Max(0, t - e));
            if (way.Length > 1e-9) yield return SpanFrame.Along(path(t), way).Rolled(k % 2 * System.Math.PI / 2);
        }
    }

    public static void EmitChain(MeshData m, Func<double, Vec3d> path, double length, Vec3d origin, Func<Vec3d, (float, float)> light, bool heavy)
    {
        foreach (var f in ChainLinks(path, length, heavy)) EmitSpan(m, ChainLink(heavy), f, origin, light(f.At));
    }

    // ---------------- Hängebrücke ----------------

    /// <summary>So lang (Blöcke, zugleich zwei Bretter) ist ein Stück im Bild; das Spiel verschiebt die Stücke, wenn die Brücke schwankt.</summary>
    public const int BridgePiece = 1;

    /// <summary>Das Stück <paramref name="piece"/> einer Hängebrücke, gemessen ab <paramref name="from0"/>, sonst ab <see cref="BridgePieceAt"/>.</summary>
    public static void EmitBridge(MeshData m, Footbridge b, int piece, Func<Vec3d, (float Sky, float Block)> light, Vec3d? from0 = null)
    {
        var origin = from0 ?? BridgePieceAt(b, piece);
        double u0 = b.From + piece, u1 = u0 + BridgePiece;
        for (int k = piece * 2; k < piece * 2 + 2; k++)
        {
            if (b.Planks[k] == 0) continue;
            var (from, to) = b.BoardAt(k);
            double mid = (from + to) / 2, side = b.Side(mid) + b.Width / 2.0;
            var at = b.World(mid, b.Height(mid), side);
            var way = b.World(to, b.Height(to), b.Side(to)) - b.World(from, b.Height(from), b.Side(from));
            var flat = b.AlongX ? new Vec3d(way.X, way.Y, 0) : new Vec3d(0, way.Y, way.Z); // die Bretter liegen immer quer zur Achse
            EmitSpan(m, SpBoard(b.Width, b.Planks[k] - 1, b.Make, k), SpanFrame.Along(at, flat), origin, light(at + new Vec3d(0, 0.4, 0)));
        }
        for (int s = 0; s < 2; s++)
        {
            Vec3d Foot(double u) => b.World(u, b.Height(u) - Footbridge.Thick - 0.02, b.Side(u) + s * b.Width + (s == 0 ? 0.12 : -0.12) * System.Math.Clamp(System.Math.Min(u - b.From, b.To - u) / 0.7, 0, 1));
            Vec3d Hand(double u) => b.World(u, b.Height(u) + Footbridge.RailHeight - 0.06, b.Side(u) + s * b.Width);
            Vec3d Mid(double u) => Foot(u) * 0.5 + Hand(u) * 0.5;
            Vec3d At(Func<double, Vec3d> line, double t) => line(u0 + (u1 - u0) * t);
            switch (b.Make)
            {
                case 0: // Hanf: dicke Seile, dazwischen geknüpftes Netz
                    SpRope(m, Foot(u0), Foot(u1), origin, light, SpHemp, 0.05f, 2, t => At(Foot, t));
                    SpRope(m, Hand(u0), Hand(u1), origin, light, SpHemp, 0.045f, 2, t => At(Hand, t));
                    SpRope(m, Mid(u0), Mid(u1), origin, light, SpHemp, 0.022f, 1);
                    SpRope(m, Foot(u0), Hand(u0), origin, light, SpHemp, 0.028f);
                    SpRope(m, Foot(u0), Mid((u0 + u1) / 2), origin, light, SpHemp, 0.018f);
                    SpRope(m, Mid((u0 + u1) / 2), Foot(u1), origin, light, SpHemp, 0.018f);
                    SpRope(m, Mid(u0), Hand((u0 + u1) / 2), origin, light, SpHemp, 0.018f);
                    SpRope(m, Hand((u0 + u1) / 2), Mid(u1), origin, light, SpHemp, 0.018f);
                    foreach (var knot in (Vec3d[])[Hand(u0), Mid(u0), Hand((u0 + u1) / 2), Mid((u0 + u1) / 2)])
                        EmitSpan(m, SpKnot, SpanFrame.Along(knot, Hand(u1) - Hand(u0)), origin, light(knot));
                    break;
                case 1: // Kette: schwere Glieder, eiserne Stangen
                    EmitChain(m, t => At(Foot, t), BridgePiece, origin, light, true);
                    EmitChain(m, t => At(Hand, t), BridgePiece, origin, light, true);
                    foreach (double u in (double[])[u0, (u0 + u1) / 2])
                    {
                        SpRope(m, Foot(u), Hand(u), origin, light, StIron, 0.017f);
                        EmitSpan(m, SpClamp, SpanFrame.Along(Hand(u), Hand(u1) - Hand(u0)), origin, light(Hand(u)));
                    }
                    SpRope(m, Mid(u0), Mid(u1), origin, light, StIron, 0.014f);
                    break;
                default: // Stahl: dünne, straffe Seile mit Klemmen, zwei Zwischenseile
                    SpRope(m, Foot(u0), Foot(u1), origin, light, SpSteel, 0.04f, 2, t => At(Foot, t));
                    SpRope(m, Hand(u0), Hand(u1), origin, light, SpSteel, 0.03f, 2, t => At(Hand, t));
                    foreach (double high in (double[])[0.35, 0.68])
                        SpRope(m, Foot(u0) * (1 - high) + Hand(u0) * high, Foot(u1) * (1 - high) + Hand(u1) * high, origin, light, SpSteel, 0.013f);
                    SpRope(m, Foot(u0), Hand(u0), origin, light, StIron, 0.02f);
                    foreach (var end in (Vec3d[])[Foot(u0), Hand(u0)]) EmitSpan(m, SpClamp, SpanFrame.Along(end, Hand(u1) - Hand(u0)), origin, light(end));
                    break;
            }
        }
    }

    /// <summary>Ursprung eines Stücks: auf dem Steg am linken Tragseil.</summary>
    public static Vec3d BridgePieceAt(Footbridge b, int piece) => b.World(b.From + piece, b.Height(b.From + piece), b.Side(b.From + piece));

    private static IReadOnlyList<ModelBox> SpKnot => field ??= [new(-0.85f, -0.85f, -0.8f, 0.85f, 0.85f, 0.8f, SpHemp, RotZ: 20), new(-0.7f, -0.7f, -1.05f, 0.7f, 0.7f, 1.05f, SpHemp, RotZ: 62)];

    private static IReadOnlyList<ModelBox> SpClamp => field ??= [new(-0.75f, -0.9f, -0.9f, 0.75f, 0.9f, 0.9f, SpIron), new(-1.05f, -0.35f, -0.35f, 1.05f, 0.35f, 0.35f, StIron)];

    private static readonly Dictionary<(int Width, int Wood, int Make, int Look), IReadOnlyList<ModelBox>> SpBoards = new();

    /// <summary>Ein Brett von einem halben Block: zwei Bohlen quer, jede ein wenig anders geschnitten, an beiden Enden angebunden oder verschraubt. Ursprung auf der Mitte der Oberseite.</summary>
    private static IReadOnlyList<ModelBox> SpBoard(int width, int wood, int make, int k)
    {
        int look = (int)(MfRand(7, k, width) * 6);
        lock (SpBoards)
        {
            if (SpBoards.TryGetValue((width, wood, make, look), out var known)) return known;
            float half = width * 8 - 0.9f, thick = (float)Footbridge.Thick * 16;
            int tile = HomeIds.WoodTile(wood);
            List<ModelBox> l = [];
            for (int i = 0; i < 2; i++)
            {
                float z0 = -3.85f + i * 4, off = MfRand(look, i, 1) * 1.1f - 0.55f, turn = MfRand(look, i, 2) * 3 - 1.5f, low = MfRand(look, i, 3) * 0.3f;
                l.Add(new(-half + off, -thick - low * 0.5f, z0, half + off, -low, z0 + 3.7f, tile, RotY: turn, Ox: 0, Oy: 0, Oz: z0 + 1.85f, Grain: 0, Du: MfRand(look, i, 4), Dv: i * 0.25f + look * 0.125f));
                foreach (int s in (int[])[-1, 1])
                {
                    float x = s * (width * 8 - 1.9f);
                    if (make == 0) // um Brett und Tragseil gebunden
                        foreach (float d in (float[])[-0.75f, 0.55f]) l.Add(new(x + d - 0.5f, -thick - 1.9f, z0 - 0.15f, x + d + 0.5f, 0.28f, z0 + 3.85f, SpHemp, RotY: turn, Ox: 0, Oy: 0, Oz: z0 + 1.85f, Grain: 2));
                    else
                    {
                        l.Add(new(x - 1.1f, -0.1f, z0 + 0.5f, x + 1.1f, 0.22f, z0 + 3.2f, make == 1 ? SpIron : StIron));
                        l.Add(new(x - 0.5f, 0.1f, z0 + 1.35f, x + 0.5f, 0.6f, z0 + 2.35f, make == 1 ? StIron : SpIron));
                    }
                }
            }
            return SpBoards[(width, wood, make, look)] = Separate(l);
        }
    }

    // ---------------- Zugbrücke ----------------

    private static readonly Dictionary<(int Wood, bool First, bool Last, bool Left, bool Right), IReadOnlyList<ModelBox>> SpCells = new();

    /// <summary>Ein Feld der Klappe: drei Bohlen quer, darunter zwei Längsbalken, Eisenbänder; am Rand und am Ende beschlagen. Ursprung an der Unterseite in der Ecke, X quer, Z längs.</summary>
    private static IReadOnlyList<ModelBox> SpFlapCell(int wood, bool first, bool last, bool left, bool right)
    {
        lock (SpCells)
        {
            if (SpCells.TryGetValue((wood, first, last, left, right), out var known)) return known;
            const float top = (float)Drawbridge.Thick * 16;
            int tile = HomeIds.WoodTile(wood), iron = SpIron;
            List<ModelBox> l = [];
            for (int i = 0; i < 3; i++) l.Add(new(0.05f, 1.2f, i * 5.333f + 0.15f, 15.95f, top - 0.05f, i * 5.333f + 5.18f, tile, Grain: 0, Du: i * 0.37f, Dv: i * 0.25f));
            foreach (float x in (float[])[2.2f, 11.2f]) l.Add(new(x, 0, 0, x + 2.6f, 1.25f, 16, SpWood, SpEnd, Grain: 2));
            foreach (float x in (float[])[3.5f, 12.5f]) for (int i = 0; i < 3; i++) l.Add(new(x - 0.4f, top - 0.1f, i * 5.333f + 2.3f, x + 0.4f, top + 0.18f, i * 5.333f + 3.1f, StIron)); // Nägel
            if (left) l.Add(new(-0.15f, 0.1f, 0, 1, top + 0.12f, 16, iron));
            if (right) l.Add(new(15, 0.1f, 0, 16.15f, top + 0.12f, 16, iron));
            if (last)
            {
                l.Add(new(0, 0, 14.9f, 16, top + 0.15f, 16.1f, iron));
                if (left || right)
                {
                    float x = left ? 1.92f : 14.08f;
                    l.Add(new(x - 1.2f, top, 9.8f, x + 1.2f, top + 0.45f, 12.6f, iron)); // Platte mit Öse
                    l.Add(new(x - 0.75f, top + 0.4f, 10.9f, x + 0.75f, top + 1.7f, 11.5f, StIron));
                }
            }
            if (first) foreach (float x in (float[])[1.5f, 10.7f]) l.Add(new(x, 0.9f, -0.2f, x + 3.8f, top + 0.15f, 2.4f, iron)); // Lappen am Gelenk
            return SpCells[(wood, first, last, left, right)] = Separate(l);
        }
    }

    /// <summary>Die Klappe in ihrer jetzigen Lage, gemessen ab der Mitte des ersten Scharnierbalkens.</summary>
    public static void EmitFlap(MeshData m, Drawbridge flap, Vec3d origin, Func<Vec3d, (float Sky, float Block)> light)
    {
        var at = flap.Point(0, 0, 0);
        var ahead = flap.Point(1, 0, 0) - at;
        var up = flap.Point(0, 1, 0) - at;
        var right = SpanFrame.Cross(up, ahead);
        bool mirrored = Cable.Dot(right, flap.Point(0, 0, 1) - at) < 0;
        for (int row = 0; row < flap.Length; row++)
            for (int c = 0; c < flap.Width; c++)
            {
                bool low = c == 0, high = c == flap.Width - 1;
                var corner = flap.Point(row, 0, mirrored ? c + 1 : c);
                var mid = flap.Point(row + 0.5, 0.5, c + 0.5);
                EmitSpan(m, SpFlapCell(flap.Planks[row * flap.Width + c] - 1, row == 0, row == flap.Length - 1, mirrored ? high : low, mirrored ? low : high),
                    new SpanFrame(corner, right, up, ahead), origin, light(mid));
            }
    }

    /// <summary>Die vier Stücke Kette einer Zugbrücke: von den Ecken zu den Rollen, von Rolle zu Rolle und zur Winde; dazu, wie weit jedes schon gelaufen ist.</summary>
    public static IEnumerable<(Func<double, Vec3d> Path, double Length, double Slide)> FlapChains(Drawbridge flap)
    {
        if (flap.Chains is not var (winch, left, right)) yield break;
        Vec3d drum = Drawbridge.AtWinch(winch), lp = Drawbridge.OverPulley(left), rp = Drawbridge.OverPulley(right);
        bool near = (lp - drum).Length <= (rp - drum).Length;
        double wound = flap.Angle * flap.Length * 0.9;
        yield return Run(lp, flap.Corner(false), -wound);
        yield return Run(rp, flap.Corner(true), -wound);
        yield return Run(near ? rp : lp, near ? lp : rp, wound);
        yield return Run(near ? lp : rp, drum, wound);

        static (Func<double, Vec3d>, double, double) Run(Vec3d a, Vec3d b, double slide)
        {
            double length = (b - a).Length, sag = System.Math.Min(0.12, length * 0.01);
            return (t => a + (b - a) * t - new Vec3d(0, sag * 4 * t * (1 - t), 0), length, slide);
        }
    }

    // ---------------- Seilbahn ----------------

    public static void EmitCable(MeshData m, Cable cable, Vec3d origin, Func<Vec3d, (float Sky, float Block)> light) =>
        SpRope(m, cable.A.At, cable.B.At, origin, light, cable.IsSteel ? SpSteel : SpHemp, cable.IsSteel ? 0.034f : 0.042f, System.Math.Clamp((int)(cable.Length / 1.5), 4, 40), cable.Point);

    /// <summary>Die Ladung im Korb: je Stapel ein Stück, zwei nebeneinander und vier hintereinander, was mehr als halb voll ist, liegt doppelt.</summary>
    public static IReadOnlyList<ModelBox> BasketLoad(IReadOnlyList<ItemStack> cargo)
    {
        var l = new List<ModelBox>();
        const float cell = BasketLong * 2 / (CableCar.Slots / 2);
        for (int i = 0; i < cargo.Count; i++)
        {
            if (cargo[i].IsEmpty) continue;
            float x = i % 2 == 0 ? -BasketWide / 2 : BasketWide / 2, z = -BasketLong + cell * (i / 2 + 0.5f);
            int layers = cargo[i].Count * 2 > ItemRegistry.MaxStack(cargo[i].Id) && ItemRegistry.MaxStack(cargo[i].Id) > 1 ? 2 : 1;
            for (int k = 0; k < layers; k++) SpLoadPiece(l, cargo[i], x + (k == 1 ? 0.4f : 0), BasketFloor + k * 5f, z + (k == 1 ? -0.3f : 0), i * 23 % 40 - 20 + k * 31);
        }
        return l;
    }

    private static void SpLoadPiece(List<ModelBox> l, ItemStack stack, float x, float y, float z, float turn)
    {
        const float size = 5.6f;
        ushort id = stack.Id;
        if ((ItemForm(id) ?? (BlockRegistry.Exists(id) && BlockRegistry.Get(id).Render == RenderKind.Model ? Block(id) : null)) is { Count: > 0 and < 160 } form && form.All(b => !b.Cross))
        {
            var fit = MfFit([.. form], size);
            var (_, y0, _, _, _, _) = Bounds(fit);
            l.AddRange(fit.Select(b => SpMove(b, x - 8, y - y0 * 16, z - 8)));
            return;
        }
        float h = size / 2;
        int tile, top;
        if (BlockRegistry.Exists(id) && BlockRegistry.Get(id) is var def && def.Render is RenderKind.Opaque) (tile, top) = (def.TileSide, def.TileTop);
        else (tile, top) = (BlockRegistry.TilePlanks, BlockRegistry.TilePlanks); // was keine eigene Form hat, fährt in einem Kistchen
        l.Add(new(x - h, y, z - h, x + h, y + size * 0.88f, z + h, tile, RotY: turn, Ox: x, Oy: y, Oz: z, TopTile: top, Zoom: 16 / size));
    }

    /// <summary>Das angebundene erste Ende beim Spannen: um den Pfosten geschlungen (<paramref name="wrapped"/>) oder am Schuh der Stütze, ein Stück hängt lose herab.</summary>
    public static void EmitStart(MeshData m, Vec3d at, bool wrapped, int make, (float Sky, float Block) light)
    {
        int tile = make switch { 0 => SpHemp, 1 => SpIron, _ => SpSteel };
        var l = new List<ModelBox>();
        float r = wrapped ? 3.5f : 1.1f;
        for (int k = 0; k < 2; k++) SteamRound(l, 1, k * 1.3f - 1.3f, k * 1.3f - 0.1f, 0, 0, r, tile);
        EmitSpan(m, l, SpanFrame.Along(at, new Vec3d(0, 0, 1)), default, light);
        var from = at + new Vec3d(r / 16, 0, 0);
        if (make == 1) EmitChain(m, t => from + new Vec3d(0.1 * t, -0.9 * t, 0), 0.9, default, _ => light, false);
        else SpRope(m, from, from + new Vec3d(0.12, -0.9, 0), default, _ => light, tile, 0.04f, 4, t => from + new Vec3d(0.12 * System.Math.Sin(t * 1.5), -0.9 * t, 0));
    }

    // ---------------- Wurfhaken ----------------

    /// <summary>Der eingehängte Haken: Seil und Schaft unter der Kante (Höhe 0), die Zinken greifen nach +Z über sie.</summary>
    private static IReadOnlyList<ModelBox> HookOnEdge => field ??= Separate(SpHookOnEdge());

    private static List<ModelBox> SpHookOnEdge()
    {
        int iron = SpIron;
        List<ModelBox> l = [];
        SteamRound(l, 1, -6.5f, 1.4f, 0, 0, 0.6f, iron);
        SteamRound(l, 1, 0.5f, 1.9f, 0, 0, 0.95f, StIron);
        foreach (float turn in (float[])[-32, 32]) // zwei Zinken beißen in den Block
        {
            float s = MathF.Sin(turn * MathF.PI / 180), c = MathF.Cos(turn * MathF.PI / 180);
            l.Add(SpRod(s * 0.3f, 1.3f, c * 0.3f, s * 2.8f, 1.9f, c * 2.8f, 0.95f, iron));
            l.Add(SpRod(s * 2.7f, 1.9f, c * 2.7f, s * 4.6f, 1.3f, c * 4.6f, 0.85f, iron));
            l.Add(SpRod(s * 4.5f, 1.4f, c * 4.5f, s * 5.1f, -0.5f, c * 5.1f, 0.7f, StIron));
        }
        foreach (float turn in (float[])[140, 220]) // die beiden anderen stehen frei
        {
            float s = MathF.Sin(turn * MathF.PI / 180), c = MathF.Cos(turn * MathF.PI / 180);
            l.Add(SpRod(s * 0.3f, 1.3f, c * 0.3f, s * 2.4f, 2.1f, c * 2.4f, 0.95f, iron));
            l.Add(SpRod(s * 2.3f, 2.1f, c * 2.3f, s * 3.9f, 1.1f, c * 3.9f, 0.85f, iron));
            l.Add(SpRod(s * 3.8f, 1.2f, c * 3.8f, s * 3.9f, -1.2f, c * 3.9f, 0.7f, StIron));
        }
        for (int k = 0; k < 2; k++) l.Add(new(-0.9f, -7.6f, -0.3f, 0.9f, -6, 0.3f, StIron, RotY: 90 * k));
        for (int k = 0; k < 3; k++) l.Add(new(-0.8f, -9 + k * 0.75f, -0.8f, 0.8f, -8.35f + k * 0.75f, 0.8f, SpHemp, RotY: 15 * k)); // Knoten
        return l;
    }

    /// <summary>Haken an der Kante und das Seil daran; <paramref name="sway"/>: so weit schwingt das untere Ende aus (Blöcke). Liegt das Seil auf, ist der Rest aufgeschossen.</summary>
    public static void EmitHookRope(MeshData m, HookRope hook, Vec3d origin, Func<Vec3d, (float Sky, float Block)> light, double sway = 0)
    {
        var (top, low) = hook.Line();
        var (dx, dz) = Facings.Dir(hook.Facing);
        EmitSpan(m, HookOnEdge, SpanFrame.Along(top, new Vec3d(dx, 0, dz)), origin, light(top + new Vec3d(0, 0.2, 0)));
        var from = top with { Y = top.Y - 0.5 };
        var aside = new Vec3d(-dz, 0, dx);
        SpRope(m, from, low, origin, light, SpHemp, 0.042f, System.Math.Max(3, hook.Length * 2),
            t => from + (low - from) * t + aside * (0.03 * System.Math.Sin(t * hook.Length * 1.7) + sway * t * t));
        for (int y = 1; y < hook.Length; y += 2) // Knoten zum Festhalten
        {
            double t = (y + 0.3) / hook.Length;
            var at = from + (low - from) * t + aside * (0.03 * System.Math.Sin(t * hook.Length * 1.7) + sway * t * t);
            EmitSpan(m, SpKnot, SpanFrame.Along(at, new Vec3d(0, 1, 0)), origin, light(at));
        }
        if (hook.Length >= HookRope.Rope) return;
        EmitSpan(m, SpRopeEnd, SpanFrame.Along(low with { Y = low.Y - 0.1 } - new Vec3d(dx, 0, dz) * 0.3, new Vec3d(dx, 0, dz)), origin, light(low));
    }

    private static IReadOnlyList<ModelBox> SpRopeEnd => field ??= Separate(BuildRopeEnd());

    private static List<ModelBox> BuildRopeEnd()
    {
        var l = new List<ModelBox>();
        for (int k = 0; k < 2; k++)
        {
            float r = 3.4f - k * 0.9f, half = r * 0.29f;
            for (int i = 0; i < 12; i++) l.Add(new(-half, k * 1.1f, r - 1.3f, half, k * 1.1f + 1.3f, r, SpHemp, RotY: i * 30 + k * 13, Grain: 0));
        }
        return l;
    }

    /// <summary>Der Haken im Flug (Spitze voraus) und sein Seil zurück zur Hand.</summary>
    public static void EmitHookFlight(MeshData m, Vec3d at, Vec3d way, Vec3d hand, Vec3d origin, Func<Vec3d, (float Sky, float Block)> light)
    {
        EmitSpan(m, HookInAir, SpanFrame.Along(at, way), origin, light(at));
        var end = at - way.Normalized() * 0.5;
        double sag = System.Math.Min(1.2, (end - hand).Length * 0.09);
        SpRope(m, hand, end, origin, light, SpHemp, 0.03f, 12, t => hand + (end - hand) * t - new Vec3d(0, sag * 4 * t * (1 - t), 0));
    }

    /// <summary>Der Haken allein, der Schaft längs Z, die Zinken vorn.</summary>
    private static IReadOnlyList<ModelBox> HookInAir => field ??= Separate(BuildHookInAir());

    private static List<ModelBox> BuildHookInAir()
    {
        var l = new List<ModelBox>();
        SteamRound(l, 1, -8, 0.5f, 0, 0, 0.65f, SpIron);
        for (int k = 0; k < 4; k++) SpProng(l, 0, 0, 0, k * 90 + 20, 1);
        for (int k = 0; k < 2; k++) l.Add(new(-0.9f, -9, -0.3f, 0.9f, -7.4f, 0.3f, StIron, RotY: 90 * k));
        // stehend gebaut, liegend gebraucht: Hoch wird voraus
        return [.. l.Select(b => SpTip(b))];
    }

    /// <summary>Kippt einen Teil nach vorn: Was oben war, zeigt nach +Z.</summary>
    private static ModelBox SpTip(ModelBox b)
    {
        // um X um 90 Grad: (x, y, z) wird (x, −z, y). Gedrehte Teile drehen danach, das gibt nur bei einer Drehung um Y einfache Winkel (sie wird zu Z, gespiegelt)
        if (b.RotX == 0 && b.RotZ == 0) return b with { Y0 = -b.Z1, Y1 = -b.Z0, Z0 = b.Y0, Z1 = b.Y1, Oy = -b.Oz, Oz = b.Oy, RotY = 0, RotZ = b.RotY, Grain = -1 };
        // Stäbe (SpRod): Ende ausrechnen und neu legen
        float len = b.Z1 - b.Z0, up = -b.RotX * MathF.PI / 180, turn = b.RotY * MathF.PI / 180;
        float ex = b.Ox + len * MathF.Cos(up) * MathF.Sin(turn), ey = b.Oy + len * MathF.Sin(up), ez = b.Oz + len * MathF.Cos(up) * MathF.Cos(turn);
        return SpRod(b.Ox, -b.Oz, b.Oy, ex, -ez, ey, b.X1 - b.X0, b.Tile, b.EndTile);
    }
}
