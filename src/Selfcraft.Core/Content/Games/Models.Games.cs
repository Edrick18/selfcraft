using System.Collections.Concurrent;
using System.Numerics;
using Selfcraft.Core.Content;
using Selfcraft.Core.World;
using T = Selfcraft.Core.Content.GameTiles;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Formen des Pakets Games. Blöcke stehen nach Norden: vorn (+Z) steht, wer spielt. Figuren, Kugel und Kegel sind gedreht wie an der Drechselbank
/// (<see cref="Lathe(List{ModelBox}, TurnAxis, ReadOnlySpan{ValueTuple{float, float}}, int, int)"/>) und stehen um den Nullpunkt, die Füße auf Höhe 0.
/// </summary>
public static partial class Models
{
    private static int Gk(int k) => T.Tile(k);

    private static readonly ConcurrentDictionary<GameBlock, ModelBox[]> GameShapes = new();

    internal static IReadOnlyList<ModelBox>? GameShape(ushort id) =>
        GameIds.Is(id) ? KTurn(GameIds.Facing(id), GameShapes.GetOrAdd(GameIds.Of(id), static b => [.. BuildGame(b)])) : null;

    /// <summary>Ein Brett ohne Steine, für das Fenster.</summary>
    public static IReadOnlyList<ModelBox> EmptyBoard(TableKind kind) => GameShape(GameIds.Make((GameBlock)kind))!;

    private static List<ModelBox> BuildGame(GameBlock block) => block switch
    {
        GameBlock.Morris => MorrisBoard(), GameBlock.Draughts or GameBlock.Chess => SquareBoard(block == GameBlock.Chess), GameBlock.Backgammon => BackgammonCase(),
        GameBlock.Lane => LaneShape(), GameBlock.PinDeck => PinDeckShape(), GameBlock.Catcher => CatcherShape(), GameBlock.BallRack => BallRackShape(),
        GameBlock.SetterShaft or GameBlock.SetterMotor => SetterShape(block == GameBlock.SetterMotor), GameBlock.ScoreBoard => ScoreShape(), _ => TargetShape(block == GameBlock.StrawTarget),
    };

    /// <summary>Im Fach, in der Hand und am Boden: das Brett mit seinen Figuren, die Maschine mit Schnüren, sonst der Block.</summary>
    internal static List<ModelBox>? GameItem(ushort id)
    {
        if (id == GameIds.Ball) return [.. Laid(BowlingBall(18), TurnAxis.At(8, 8, 8), 2.6f)];
        if (id == GameIds.Pin) return [.. Laid(BowlingPin(false, 10), TurnAxis.At(8, 1, 8), 2.1f)];
        if (!GameIds.Is(id)) return null;
        var l = new List<ModelBox>(GameShape(GameIds.ItemOf(id))!);
        if (!GameIds.IsBoard(id)) return l;
        var kind = GameIds.BoardOf(id);
        foreach (var p in TableGame.New(kind).Pieces())
        {
            var (x, y, z) = TableLayout.SpotOf(kind, p);
            l.AddRange(Laid(TablePiece(kind, p.Type, p.Side, 6, true), new TurnAxis(new Vector3(x, y, z), p.Side == 0 ? Vector3.UnitX : -Vector3.UnitX, Vector3.UnitY, p.Side == 0 ? Vector3.UnitZ : -Vector3.UnitZ)));
        }
        return l;
    }

    // ---------------- Figuren ----------------

    private static int PieceWood(int side) => Gk(side == 0 ? T.Maple : T.Ebony);

    /// <summary>Ein Stein oder eine Figur, nach vorn (−Z) gerichtet; <paramref name="n"/> Seiten, <paramref name="plain"/> lässt feine Teile weg.</summary>
    public static List<ModelBox> TablePiece(TableKind kind, int type, int side, int n = 14, bool plain = false)
    {
        var l = new List<ModelBox>();
        int wood = PieceWood(side);
        switch (kind)
        {
            case TableKind.Chess: ChessPiece(l, type, wood, n, plain); break;
            case TableKind.Draughts:
                Disc(l, 0, 0.58f, 0.36f, wood, n, plain);
                if (type == DraughtsGame.Queen) Disc(l, 0.36f, 0.58f, 0.36f, wood, n, plain);
                break;
            case TableKind.Morris: // flach gewölbt, der Rand gerundet
                Lathe(l, TurnAxis.At(0, 0, 0), [(0, 0), (0.5f, 0), (0.6f, 0.1f), (0.6f, 0.2f), (0.46f, 0.31f), (0, 0.35f)], n, wood);
                break;
            default: Disc(l, 0, TableLayout.Disc, TableLayout.DiscHigh, Gk(side == 0 ? T.Bone : T.PinRed), n, plain); break;
        }
        return l;
    }

    /// <summary>Gedrechselte Scheibe mit Rille, damit man sie auf dem Stapel zählen kann.</summary>
    private static void Disc(List<ModelBox> l, float y, float r, float high, int tile, int n, bool plain) => Lathe(l, TurnAxis.At(0, y, 0), plain
        ? [(0, 0), (r, 0), (r, high), (0, high)]
        : [(0, 0), (r * 0.9f, 0), (r, high * 0.2f), (r, high * 0.78f), (r * 0.9f, high), (r * 0.72f, high), (r * 0.64f, high * 0.8f), (r * 0.5f, high * 0.8f), (r * 0.42f, high), (0, high)], n, tile);

    /// <summary>Sockel aller Schachfiguren: Filzfuß, Wulst, Kehle; endet bei <paramref name="to"/>.</summary>
    private static List<(float R, float Y)> Plinth(float r) => [(0, 0), (r, 0), (r, 0.1f), (r * 0.96f, 0.19f), (r * 0.82f, 0.24f), (r * 0.86f, 0.33f), (r * 0.7f, 0.42f)];

    private static void ChessPiece(List<ModelBox> l, int type, int wood, int n, bool plain)
    {
        var at = TurnAxis.At(0, 0, 0);
        void Turned(float r, params ReadOnlySpan<(float R, float Y)> line) => Lathe(l, at, [.. Plinth(r), .. line], n, wood);
        switch (type)
        {
            case ChessGame.Pawn:
                Turned(0.44f, (0.2f, 0.62f), (0.15f, 0.82f), (0.27f, 0.88f), (0.27f, 0.93f), (0.14f, 0.97f), (0.22f, 1.05f), (0.25f, 1.17f), (0.2f, 1.3f), (0.1f, 1.37f), (0, 1.39f));
                break;
            case ChessGame.Rook: // Turm: gerader Schaft, ausladende Krone mit Zinnen
                Turned(0.5f, (0.32f, 0.56f), (0.27f, 0.85f), (0.27f, 1.1f), (0.37f, 1.18f), (0.4f, 1.22f), (0.4f, 1.46f), (0.28f, 1.46f), (0.28f, 1.32f), (0, 1.32f));
                for (int i = 0; i < 6; i++) l.Add(new(0.26f, 1.44f, -0.11f, 0.41f, 1.66f, 0.11f, wood, RotY: i * 60));
                break;
            case ChessGame.Bishop: // Läufer: Mitra mit schrägem Schnitt
                Turned(0.48f, (0.24f, 0.62f), (0.17f, 1.0f), (0.16f, 1.15f), (0.32f, 1.22f), (0.32f, 1.28f), (0.17f, 1.33f), (0.24f, 1.46f), (0.28f, 1.62f), (0.24f, 1.8f), (0.14f, 1.95f), (0.06f, 2.03f), (0.1f, 2.08f), (0.1f, 2.14f), (0, 2.18f));
                if (plain) break;
                var (s, c) = MathF.SinCos(28 * MathF.PI / 180);
                var cut = new TurnAxis(new Vector3(0, 1.68f, 0), Vector3.UnitX, new Vector3(0, c, s), new Vector3(0, -s, c));
                Lathe(l, cut, [(0.2f, -0.022f), (0.292f, -0.022f), (0.292f, 0.022f), (0.2f, 0.022f)], 14, _ => Gk(T.Walnut), 1, 6);
                break;
            case ChessGame.Queen: // Dame: Krone aus acht Zacken, Kugel darin
                Turned(0.53f, (0.28f, 0.66f), (0.19f, 1.1f), (0.17f, 1.4f), (0.35f, 1.48f), (0.35f, 1.54f), (0.19f, 1.6f), (0.22f, 1.78f), (0.3f, 1.95f), (0.4f, 2.08f), (0.34f, 2.11f), (0.2f, 2.0f), (0.13f, 2.1f), (0.09f, 2.14f), (0.14f, 2.21f), (0.15f, 2.28f), (0.11f, 2.36f), (0, 2.39f));
                for (int i = 0; i < 8; i++) l.Add(new(0.31f, 2.0f, -0.09f, 0.4f, 2.18f, 0.09f, wood, RotX: 45, RotY: i * 45 + 22.5f, Ox: 0, Oy: 2.09f, Oz: 0)); // Spitzen: auf die Ecke gestellt
                break;
            case ChessGame.King: // König: gewölbte Krone mit Kreuz
                Turned(0.55f, (0.3f, 0.7f), (0.21f, 1.2f), (0.19f, 1.55f), (0.38f, 1.63f), (0.38f, 1.7f), (0.21f, 1.76f), (0.24f, 1.9f), (0.36f, 2.16f), (0.36f, 2.22f), (0.26f, 2.32f), (0.1f, 2.38f), (0.09f, 2.44f), (0, 2.45f));
                l.Add(new(-0.065f, 2.42f, -0.06f, 0.065f, 2.86f, 0.06f, wood));
                l.Add(new(-0.18f, 2.58f, -0.055f, 0.18f, 2.7f, 0.055f, wood));
                break;
            default:
                Lathe(l, at, [.. Plinth(0.5f), (0.36f, 0.5f), (0, 0.5f)], n, wood);
                if (plain) HorseHead(l, wood);
                else HorseFace(l);
                break;
        }
    }

    /// <summary>Der Springer fürs Fach: aus Scheiben geschnitten. Auf dem Brett steht <see cref="HorseMesh"/>.</summary>
    private static readonly (float Y, float Front, float Back)[] Horse =
    [
        (0.48f, 0.34f, 0.36f), (0.8f, 0.25f, 0.36f), (1.05f, 0.14f, 0.34f), (1.16f, 0.4f, 0.31f), (1.24f, 0.56f, 0.29f), (1.38f, 0.5f, 0.25f), (1.58f, 0.22f, 0.16f), (1.72f, 0.07f, 0.03f),
    ];

    private static void HorseHead(List<ModelBox> l, int wood)
    {
        const float half = 0.17f;
        for (int i = 1; i < Horse.Length; i++)
        {
            var (a, b) = (Horse[i - 1], Horse[i]);
            float high = b.Y - a.Y;
            l.Add(new(-half, a.Y, -(a.Front + b.Front) / 2, half, b.Y, (a.Back + b.Back) / 2, wood, Lean0: -(b.Front - a.Front) / high, Lean1: (b.Back - a.Back) / high));
        }
        foreach (float side in (float[])[-1, 1]) l.Add(new(side * 0.1f - 0.04f, 1.6f, -0.08f, side * 0.1f + 0.04f, 1.88f, 0.04f, wood, RotX: 12, Ox: 0, Oy: 1.6f, Oz: 0)); // Ohren
    }

    private static readonly Vector3 HorseSkull = new(0, 1.46f, 0.1f), HorseNose = Vector3.Normalize(new Vector3(0, -0.3f, -0.68f)), HorseBrow = new(0, -HorseNose.Z, HorseNose.Y);

    /// <summary>Augen, Nüstern und Maul des Springers, in die Backen gesetzt.</summary>
    private static void HorseFace(List<ModelBox> l)
    {
        float tilt = MathF.Asin(HorseNose.Y) * 180 / MathF.PI;
        int dark = Gk(T.Walnut);
        void Spot(float along, float up, float half, float long2, float high2) => l.Add(new(-half, HorseSkull.Y + up - high2, HorseSkull.Z - along - long2, half, HorseSkull.Y + up + high2, HorseSkull.Z - along + long2, dark,
            RotX: tilt, Ox: 0, Oy: HorseSkull.Y, Oz: HorseSkull.Z));
        Spot(0.27f, 0.075f, 0.148f, 0.035f, 0.022f);
        Spot(0.68f, 0.035f, 0.094f, 0.022f, 0.016f);
        Spot(0.69f, -0.035f, 0.1f, 0.09f, 0.009f);
    }

    /// <summary>Kopf, Hals und Mähne des Springers, rund geschnitzt: Hüllen um zwei Achsen, der Hals steigt auf, der Kopf neigt sich nach vorn.</summary>
    private static void HorseMesh(MeshData m, int wood)
    {
        (float Y, float Front, float Back, float Wide)[] neck =
        [
            (0.42f, 0.32f, 0.34f, 0.25f), (0.6f, 0.345f, 0.36f, 0.24f), (0.78f, 0.29f, 0.375f, 0.215f), (0.95f, 0.19f, 0.38f, 0.185f), (1.12f, 0.13f, 0.365f, 0.165f), (1.3f, 0.12f, 0.33f, 0.15f),
            (1.46f, 0.13f, 0.26f, 0.135f), (1.58f, 0.1f, 0.17f, 0.11f), (1.65f, 0.03f, 0.09f, 0.06f), (1.66f, -0.02f, 0.04f, 0.01f),
        ];
        Hull(m, wood, 14, [.. neck.Select(s => (new Vector3(0, s.Y, (s.Back - s.Front) / 2), Vector3.UnitZ, s.Wide, (s.Front + s.Back) / 2))]);
        (float Along, float Wide, float High)[] head =
            [(0, 0.03f, 0.05f), (0.06f, 0.11f, 0.14f), (0.18f, 0.15f, 0.19f), (0.3f, 0.155f, 0.195f), (0.44f, 0.12f, 0.15f), (0.57f, 0.092f, 0.11f), (0.66f, 0.098f, 0.112f), (0.74f, 0.088f, 0.095f), (0.79f, 0.05f, 0.055f), (0.8f, 0.01f, 0.01f)];
        Hull(m, wood, 12, [.. head.Select(s => (HorseSkull + HorseNose * s.Along, HorseBrow, s.Wide, s.High))]);
        foreach (float side in (float[])[-1, 1]) // Ohren, leicht nach außen gedreht
        {
            var root = new Vector3(side * 0.075f, 1.58f, 0.03f);
            var up = Vector3.Normalize(new Vector3(side * 0.12f, 1, -0.12f));
            Hull(m, wood, 6, [(root, Vector3.UnitZ, 0.05f, 0.06f), (root + up * 0.1f, Vector3.UnitZ, 0.045f, 0.05f), (root + up * 0.24f, Vector3.UnitZ, 0.005f, 0.005f)]);
        }
        // Mähne: eine Leiste den Nacken hinab, in Locken gekerbt
        var mane = new List<(Vector3, Vector3, float, float)>();
        for (int k = 0; k <= 14; k++)
        {
            float y = 1.66f - k * 0.066f;
            int i = 1;
            while (i < neck.Length - 1 && neck[i].Y < y) i++;
            var (a, b) = (neck[i - 1], neck[i]);
            float back = a.Back + (b.Back - a.Back) * System.Math.Clamp((y - a.Y) / (b.Y - a.Y), 0, 1), lock1 = k is 0 or 14 ? 0 : k % 2 == 0 ? 0.03f : 0.075f;
            mane.Add((new Vector3(0, y, back - 0.03f + lock1 / 2), Vector3.UnitZ, 0.05f, 0.03f + lock1 / 2));
        }
        Hull(m, wood, 6, mane);
    }

    /// <summary>Hülle um Ringe: je Mitte, Richtung der zweiten Halbachse, halbe Breite längs X und halbe Tiefe. Flach schattiert wie die gedrechselten Teile.</summary>
    private static void Hull(MeshData m, int tile, int n, IReadOnlyList<(Vector3 At, Vector3 Way, float Wide, float Deep)> rings)
    {
        Vector3 Point(int ring, int k)
        {
            var (at, way, wide, deep) = rings[ring];
            var (s, c) = MathF.SinCos((k + 0.5f) * 2 * MathF.PI / n);
            static float Full(float v) => MathF.CopySign(MathF.Pow(MathF.Abs(v), 0.82f), v); // etwas voller als eine Ellipse
            return at + Vector3.UnitX * (wide * Full(c)) + way * (deep * Full(s));
        }
        for (int i = 1; i < rings.Count; i++)
        for (int k = 0; k < n; k++)
        {
            Vector3[] q = [Point(i - 1, k), Point(i - 1, k + 1), Point(i, k + 1), Point(i, k)];
            var normal = Vector3.Cross(q[2] - q[0], q[3] - q[1]);
            if (normal.LengthSquared() < 1e-12f) continue;
            normal = Vector3.Normalize(normal);
            var middle = (q[0] + q[1] + q[2] + q[3]) / 4;
            if (Vector3.Dot(normal, middle - (rings[i - 1].At + rings[i].At) / 2) < 0) { normal = -normal; (q[1], q[3]) = (q[3], q[1]); }
            int b = m.VertexCount;
            foreach (var p in q)
                Vertex(m, p.X * Px, p.Y * Px, p.Z * Px, (normal.X, normal.Y, normal.Z), (p.X + p.Z) / 16 + k * 0.01f, 1 - p.Y / 16, tile, Shade(normal.X, normal.Y, normal.Z), 1, 0);
            m.Indices.Add(b); m.Indices.Add(b + 2); m.Indices.Add(b + 1);
            m.Indices.Add(b); m.Indices.Add(b + 3); m.Indices.Add(b + 2);
        }
    }

    /// <summary>Das Netz eines Steins oder einer Figur, wie sie auf dem Brett steht, voll beleuchtet.</summary>
    /// <param name="deep">Seiten dunkler: im Fenster, wo weder Sonne noch Schatten die Form zeigen.</param>
    public static MeshData TableMesh(TableKind kind, int type, int side, bool deep = false)
    {
        var m = new MeshData();
        Emit(m, TablePiece(kind, type, side), 0, 0, 0, 1, 0);
        if (kind == TableKind.Chess && type == ChessGame.Knight) HorseMesh(m, PieceWood(side));
        if (deep)
            for (int i = 0; i < m.Shades.Count; i++) m.Shades[i] *= m.Shades[i] * (0.9f + 0.1f * m.Normals[i * 3]);
        return m;
    }

    /// <summary>Ein Würfel, 0,62 Pixel breit, mit eingelassenen Augen. Oben liegt die Eins, −Z die Zwei, −X die Drei.</summary>
    public static List<ModelBox> Die()
    {
        const float h = 0.31f, d = 0.06f, e = 0.145f;
        var l = new List<ModelBox> { new(-h, 0, -h, h, 2 * h, h, Gk(T.Bone)) };
        void Face(int eyes, Func<float, float, (float X, float Y, float Z)> at, Vector3 thick)
        {
            (float, float)[] spots = eyes switch
            {
                1 => [(0, 0)], 2 => [(-e, -e), (e, e)], 3 => [(-e, -e), (0, 0), (e, e)], 4 => [(-e, -e), (e, e), (-e, e), (e, -e)],
                5 => [(-e, -e), (e, e), (-e, e), (e, -e), (0, 0)], _ => [(-e, -e), (e, e), (-e, e), (e, -e), (-e, 0), (e, 0)],
            };
            foreach (var (u, v) in spots)
            {
                var (x, y, z) = at(u, v);
                float sx = thick.X > 0 ? 0.012f : d, sy = thick.Y > 0 ? 0.012f : d, sz = thick.Z > 0 ? 0.012f : d;
                l.Add(new(x - sx, y + h - sy, z - sz, x + sx, y + h + sy, z + sz, Gk(T.Ebony)));
            }
        }
        Face(1, (u, v) => (u, h, v), Vector3.UnitY);
        Face(6, (u, v) => (u, -h, v), Vector3.UnitY);
        Face(2, (u, v) => (u, v, -h), Vector3.UnitZ);
        Face(5, (u, v) => (u, v, h), Vector3.UnitZ);
        Face(3, (u, v) => (-h, u, v), Vector3.UnitX);
        Face(4, (u, v) => (h, u, v), Vector3.UnitX);
        return l;
    }

    // ---------------- Bretter ----------------

    /// <summary>Rahmen aus Nussbaum mit vier auf Gehrung geschnittenen Leisten, darin die Platte; unten vier Füße.</summary>
    private static List<ModelBox> BoardBody(float rim, float rise, int field, float sunk = 0)
    {
        const float top = TableLayout.Top;
        int walnut = Gk(T.Walnut);
        var l = new List<ModelBox> { new(rim - 0.05f, 0.35f, rim - 0.05f, 16.05f - rim, top - sunk, 16.05f - rim, field) };
        for (int k = 0; k < 4; k++)
            l.Add(new(16 - rim, 0.3f, rim / 2, 16, top + rise, 16 - rim / 2, walnut, Cut0: -1, Cut1: 1, RotY: k * 90, Ox: 8, Oy: 0, Oz: 8, Grain: 2));
        foreach (float x in (float[])[1, 13.6f])
        foreach (float z in (float[])[1, 13.6f]) l.Add(new(x, 0, z, x + 1.4f, 0.32f, z + 1.4f, Gk(T.Rubber)));
        return l;
    }

    /// <summary>So tief liegt die Platte unter dem, was eingelegt ist; näher beieinander rückte <see cref="Separate"/> die Flächen ineinander.</summary>
    private const float Sunk = 0.09f;

    /// <summary>Ein Streifen auf der Platte; nur seine Oberseite wird gezeichnet.</summary>
    private static ModelBox Inlay(float x0, float z0, float x1, float z1, int tile, float up = 0, float du = 0, float dv = 0) =>
        new(x0, TableLayout.Top - 0.3f, z0, x1, TableLayout.Top + up, z1, tile, Hide: 62, Du: du, Dv: dv);

    private static List<ModelBox> SquareBoard(bool chess)
    {
        var l = BoardBody(1.88f, 0, Gk(T.Walnut), Sunk);
        const float a = TableLayout.Edge, s = TableLayout.Square;
        for (int r = 0; r < 8; r++)
        for (int f = 0; f < 8; f++)
        {
            bool dark = (r + f) % 2 == 0;
            l.Add(Inlay(a + f * s, 16 - a - (r + 1) * s, a + (f + 1) * s, 16 - a - r * s, Gk(dark ? T.Dark : chess ? T.Light : T.Cream), 0, f * 0.17f, r * 0.23f));
        }
        foreach (var (x0, z0, x1, z1) in ((float, float, float, float)[])[(a - 0.12f, a - 0.12f, 16 - a + 0.12f, a), (a - 0.12f, 16 - a, 16 - a + 0.12f, 16 - a + 0.12f), (a - 0.12f, a, a, 16 - a), (16 - a, a, 16 - a + 0.12f, 16 - a)])
            l.Add(Inlay(x0, z0, x1, z1, Gk(T.Light))); // heller Faden um das Feld
        return l;
    }

    private static List<ModelBox> MorrisBoard()
    {
        var l = BoardBody(0.7f, 0, Gk(T.Light), 2 * Sunk);
        const float a = TableLayout.Line, g = TableLayout.Gap, w = 0.1f;
        int ink = Gk(T.Ebony);
        for (int ring = 0; ring < 3; ring++)
        {
            float lo = a + ring * g, hi = 16 - lo;
            foreach (float at in (float[])[lo, hi])
            {
                l.Add(Inlay(lo - w, at - w, hi + w, at + w, ink, -Sunk));
                l.Add(Inlay(at - w, lo + w, at + w, hi - w, ink, -Sunk));
            }
        }
        const float hole = 0.27f;
        foreach (float start in (float[])[a, a + g, 16 - a - 2 * g, 16 - a - g])
        {
            l.Add(Inlay(8 - w, start + hole, 8 + w, start + g - hole, ink));
            l.Add(Inlay(start + hole, 8 - w, start + g - hole, 8 + w, ink));
        }
        for (int p = 0; p < MorrisGame.Points; p++) // gebohrte Mulden, als dunkle Scheiben
        {
            var (x, y) = MorrisGame.Place(p);
            float cx = a + x * g, cz = 16 - a - y * g;
            Lathe(l, TurnAxis.At(cx, TableLayout.Top, cz), [(hole, 0), (0, 0)], 10, ink);
        }
        return l;
    }

    private static List<ModelBox> BackgammonCase()
    {
        const float top = TableLayout.Top, rise = 0.75f;
        var l = BoardBody(TableLayout.Frame, rise, Gk(T.Felt), Sunk);
        int walnut = Gk(T.Walnut);
        l.Add(new(TableLayout.LeftEnd + 0.12f, top - 0.1f, TableLayout.Frame, TableLayout.RightFrom - 0.12f, top + 0.5f, 16 - TableLayout.Frame, walnut, Grain: 2)); // Steg
        foreach (float z in (float[])[3.2f, 12.8f]) l.Add(new(TableLayout.LeftEnd + 0.35f, top + 0.5f, z - 0.45f, TableLayout.RightFrom - 0.35f, top + 0.58f, z + 0.45f, Clutter.Tile(Clutter.TileBrass))); // Scharniere
        l.Add(new(TableLayout.RightEnd + 0.04f, top - 0.1f, TableLayout.Frame, TableLayout.TrayFrom - 0.04f, top + 0.45f, 16 - TableLayout.Frame, walnut, Grain: 2)); // Ablage
        l.Add(new(TableLayout.TrayFrom - 0.05f, top - 0.1f, 7.7f, 16 - TableLayout.Frame, top + 0.45f, 8.3f, walnut));
        const float half = TableLayout.Spike / 2 - 0.03f, length = 5.6f;
        for (int p = 0; p < BackgammonGame.Points; p++)
        {
            float x = TableLayout.SpikeX(p), cut = length / half;
            int tile = Gk(p % 2 == 0 ? T.Red : T.Cream);
            bool near = p < 12;
            float z = near ? 16 - TableLayout.Frame : TableLayout.Frame;
            for (int k = 0; k < 2; k++) // zwei rechtwinklige Dreiecke
            {
                float x0 = k == 0 ? x - half : x, x1 = x0 + half, lean = k == 0 ? cut : -cut;
                var piece = near ? Inlay(x0, z - length / 2, x1, z, tile) with { Cut0 = -lean } : Inlay(x0, z, x1, z + length / 2, tile) with { Cut1 = lean };
                l.Add(piece);
            }
        }
        return l;
    }

    // ---------------- Kegelbahn ----------------

    private const float LaneTop = (float)(Lanes.Surface * 16), LaneLeft = 8 - (float)PinFall.HalfLane * 16;

    /// <summary>Rinne aus fünf Brettern, von <paramref name="z0"/> bis <paramref name="z1"/>.</summary>
    private static void Gutters(List<ModelBox> l, float z0, float z1)
    {
        foreach (int side in (int[])[-1, 1])
            for (int k = -2; k <= 2; k++)
            {
                float cx = 8 + side * (float)PinFall.GutterAt * 16, cy = 1.95f, r = 1.45f, half = r * MathF.Tan(MathF.PI / 10) + 0.02f;
                l.Add(new(cx - half, cy - r - 0.25f, z0, cx + half, cy - r, z1, Clutter.Tile(Clutter.TileDark), RotZ: k * 36, Ox: cx, Oy: cy, Oz: 0, Grain: 2));
            }
    }

    private static List<ModelBox> LaneShape()
    {
        var l = new List<ModelBox>();
        int oak = Clutter.Tile(Clutter.TileOak);
        l.Add(new(0, 0, 0, 0.7f, 5.4f, 16, oak, Grain: 2, Dv: -0.13f)); // ohne Astloch, es kehrte in jedem Stück wieder
        l.Add(new(15.3f, 0, 0, 16, 5.4f, 16, oak, Grain: 2, Dv: -0.13f));
        l.Add(new(0.7f, 0, 0, 15.3f, 0.2f, 16, Clutter.Tile(Clutter.TileDark), Grain: 2));
        l.Add(new(LaneLeft, 0.2f, 0, 16 - LaneLeft, LaneTop - 0.5f, 16, Clutter.Tile(Clutter.TileDark), Grain: 2));
        l.Add(new(LaneLeft - 0.12f, LaneTop - 0.5f, 0, 16.12f - LaneLeft, LaneTop, 16, Gk(T.Boards)));
        Gutters(l, 0, 16);
        return l;
    }

    private static List<ModelBox> PinDeckShape()
    {
        var l = new List<ModelBox>();
        int oak = Clutter.Tile(Clutter.TileOak), dark = Clutter.Tile(Clutter.TileDark), iron = Clutter.Tile(Clutter.TileIron);
        foreach (float x in (float[])[0, 15.4f]) // Banden, damit kein Kegel die Nachbarbahn trifft
        {
            l.Add(new(x, 0, 0, x + 0.6f, 11.4f, 16, oak, Grain: 2));
            l.Add(new(x - (x > 8 ? 0.1f : 0), 11.4f, 0, x + 0.7f - (x > 8 ? 0.1f : 0), 12, 16, iron, Grain: 2));
        }
        l.Add(new(0.6f, 0, 0, 15.4f, 0.2f, 16, dark, Grain: 2));
        l.Add(new(LaneLeft, 0.2f, 0, 16 - LaneLeft, LaneTop - 0.8f, 16, dark, Grain: 2));
        l.Add(new(0.6f, LaneTop - 0.8f, 0, 15.4f, LaneTop, 16, Gk(T.Boards)));
        l.Add(new(0.6f, LaneTop - 0.85f, 15.7f, 15.4f, LaneTop + Sunk, 16, iron)); // Stoßkante
        foreach (var (x, z) in PinFall.Spots)
        {
            float cx = 8 + (float)x * 16, cz = 8 - (float)z * 16;
            Lathe(l, TurnAxis.At(cx, LaneTop + Sunk, cz), [(0.55f, 0), (0, 0)], 10, iron);
        }
        return l;
    }

    private static List<ModelBox> CatcherShape()
    {
        var l = new List<ModelBox>();
        int oak = Clutter.Tile(Clutter.TileOak), dark = Clutter.Tile(Clutter.TileDark), rubber = Gk(T.Rubber);
        l.Add(new(0, 0, 0, 0.6f, 15, 16, oak, Grain: 2));
        l.Add(new(15.4f, 0, 0, 16, 15, 16, oak, Grain: 2));
        l.Add(new(0.6f, 0, 0, 15.4f, 0.5f, 16, rubber));
        l.Add(new(0.6f, 0.5f, 0, 15.4f, 15, 0.9f, dark, Grain: 0));
        for (int k = 0; k < 7; k++) // Lederlappen vor der Rückwand, sie hängen versetzt
        {
            float x = 0.75f + k * 2.08f;
            l.Add(new(x, 1.1f + (k % 2) * 0.35f, 1.5f + (k % 2) * 0.35f, x + 2, 14.8f, 1.85f + (k % 2) * 0.35f, rubber, RotX: -2.5f, Ox: 0, Oy: 14.8f, Oz: 1.6f, Du: k * 0.3f));
        }
        l.Add(new(0.7f, 14.1f, 1.2f, 15.3f, 14.7f, 1.5f, Clutter.Tile(Clutter.TileIron)));
        l.Add(new(0, 15, 0, 16, 16, 16, oak, Grain: 0)); // obenauf stehen weggeräumte Kegel
        l.Add(new(0.6f, 13.2f, 15.2f, 15.4f, 15, 15.8f, dark, Grain: 0));
        return l;
    }

    /// <summary>Mitte der Kugel auf einem Platz im Kasten, von vorn nach hinten.</summary>
    public static Vector3 RackSpot(int i) => new(8, 8.15f, 13.2f - i * 3.45f);

    private static List<ModelBox> BallRackShape()
    {
        var l = new List<ModelBox>();
        int oak = Clutter.Tile(Clutter.TileOak), dark = Clutter.Tile(Clutter.TileDark), iron = Clutter.Tile(Clutter.TileIron);
        foreach (float x in (float[])[4, 10.8f])
        foreach (float z in (float[])[0.8f, 14])
            l.Add(new(x, 0, z, x + 1.2f, 6, z + 1.2f, dark));
        l.Add(new(4.5f, 2, 1.4f, 5, 2.8f, 14.6f, dark, Grain: 2));
        l.Add(new(11, 2, 1.4f, 11.5f, 2.8f, 14.6f, dark, Grain: 2));
        foreach (float x in (float[])[6.4f, 9]) l.Add(new(x, 6.55f, 0.8f, x + 0.6f, 7.15f, 15.2f, iron, Grain: 2)); // zwei Schienen tragen die Kugeln
        l.Add(new(4, 5.8f, 0.4f, 12, 6.55f, 1, oak));
        l.Add(new(4, 5.8f, 15, 12, 6.55f, 15.6f, oak));
        foreach (float x in (float[])[3.7f, 11.5f]) l.Add(new(x, 5.8f, 0.4f, x + 0.8f, 9.6f, 15.6f, oak, Grain: 2));
        l.Add(new(4.5f, 5.8f, 14.9f, 11.5f, 8.6f, 15.6f, oak, Grain: 0));
        l.Add(new(3.7f, 9.6f, 0.4f, 12.3f, 10.2f, 4.2f, oak, Grain: 0)); // Haube, darunter kommt die Kugel herauf
        l.Add(new(4.5f, 5.8f, 0.4f, 11.5f, 9.6f, 1, dark, Grain: 0));
        return l;
    }

    private static List<ModelBox> SetterShape(bool motor)
    {
        var l = new List<ModelBox>();
        int oak = Clutter.Tile(Clutter.TileOak), dark = Clutter.Tile(Clutter.TileDark), iron = Clutter.Tile(Clutter.TileIron), brass = Clutter.Tile(Clutter.TileBrass);
        int shell = motor ? iron : oak;
        foreach (float x in (float[])[0, 15.2f]) l.Add(new(x, 0, 0, x + 0.8f, 16, 16, shell, Grain: motor ? -1 : 2));
        l.Add(new(0.8f, 4, 0, 15.2f, 16, 0.7f, shell, Grain: motor ? -1 : 0));
        l.Add(new(0.8f, 5, 15.3f, 15.2f, 16, 16, shell, Grain: motor ? -1 : 0));
        l.Add(new(0.8f, 15.2f, 0.7f, 15.2f, 16, 15.3f, shell, Grain: motor ? -1 : 0));
        // Blende: neun Felder in der Raute, wie die Kegel stehen
        l.Add(new(4.6f, 6.4f, 15.9f, 11.4f, 14.8f, 16.1f, dark));
        foreach (var (x, z) in PinFall.Spots)
        {
            float cx = 8 + (float)x * 7, cy = 10.6f + (float)z * 9;
            Lathe(l, TurnAxis.Along(new Vector3(cx, cy, 16.2f), Vector3.UnitZ), [(0.48f, 0), (0, 0)], 10, brass);
        }
        // Gatter mit neun Löchern, durch die die Schnüre gehen
        for (int k = 0; k < 5; k++)
        {
            float z = 8 - (k - 2) * (float)PinFall.RowGap * 16;
            l.Add(new(0.8f, 12.6f, z - 0.35f, 15.2f, 13.1f, z + 0.35f, dark, Grain: 0));
        }
        Lathe(l, TurnAxis.Along(new Vector3(0.8f, 14.2f, 8), Vector3.UnitX), [(0, 0), (0.55f, 0), (0.55f, 14.4f), (0, 14.4f)], 10, iron); // Wickelwelle
        foreach (float x in (float[])[3, 5.4f, 7.8f, 10.2f, 12.6f])
            Lathe(l, TurnAxis.Along(new Vector3(x, 14.2f, 8), Vector3.UnitX), [(0, 0), (0.95f, 0), (0.95f, 0.15f), (0.7f, 0.15f), (0.7f, 0.85f), (0.95f, 0.85f), (0.95f, 1), (0, 1)], 10, i => i is 3 ? Gk(T.Cord) : brass);
        if (motor)
        {
            Lathe(l, TurnAxis.Along(new Vector3(16, 9, 5), Vector3.UnitX), [(1.9f, 0), (1.9f, 0.5f), (1.5f, 0.7f), (0, 0.7f)], 12, dark);
            for (int k = 0; k < 4; k++) l.Add(new(1.6f + k * 0.8f, 5.6f, 16, 2.0f + k * 0.8f, 8.4f, 16.1f, dark)); // Lüftungsschlitze
        }
        else
        {
            Lathe(l, TurnAxis.Along(new Vector3(14, 8, 8), Vector3.UnitX), [(0, 0), (0.9f, 0), (0.9f, 2), (0, 2)], 8, iron); // Anschluss der Welle
            Lathe(l, TurnAxis.Along(new Vector3(13.4f, 8, 8), Vector3.UnitX), [(0, 0), (2.1f, 0), (2.1f, 0.7f), (0, 0.7f)], 12, oak);
            foreach (float z in (float[])[6.0f, 9.7f]) l.Add(new(13.55f, 8, z, 14, 14.2f, z + 0.25f, Gk(T.Rubber))); // Riemen zur Wickelwelle
        }
        return l;
    }

    public static List<ModelBox> BowlingBall(int n = 18)
    {
        var l = new List<ModelBox>();
        const float r = (float)PinFall.BallRadius * 16;
        int half = System.Math.Max(5, n / 2);
        var line = new (float R, float Y)[half + 1];
        for (int i = 0; i <= half; i++) line[i] = MathF.SinCos(MathF.PI * i / half) is var (s, c) ? (i == 0 || i == half ? 0 : r * s, -r * c) : default;
        Lathe(l, TurnAxis.At(0, 0, 0), line, n, Gk(T.Resin));
        foreach (float x in (float[])[-0.28f, 0.28f]) // zwei Griffmulden
            l.Add(new(x - 0.15f, r - 0.1f, -0.15f, x + 0.15f, r + 0.0f, 0.15f, Gk(T.Ebony), RotY: 45, Ox: x));
        return l;
    }

    /// <summary>Ein Kegel, 0,42 Blöcke hoch, aus lackierter Buche mit roten Ringen am Hals; der König trägt eine Krone.</summary>
    public static List<ModelBox> BowlingPin(bool king, int n = 14)
    {
        var l = new List<ModelBox>();
        (float R, float Y)[] line =
        [
            (0, 0), (0.4f, 0), (0.44f, 0.12f), (0.56f, 0.8f), (0.7f, 1.45f), (0.79f, 2.0f), (0.79f, 2.5f), (0.69f, 3.1f), (0.52f, 3.7f), (0.4f, 4.25f), (0.36f, 4.45f), (0.34f, 4.75f), (0.35f, 4.95f), (0.42f, 5.3f), (0.5f, 5.75f),
            (0.5f, 6.1f), (0.42f, 6.45f), (0.25f, 6.66f), (0, 6.72f),
        ];
        Lathe(l, TurnAxis.At(0, 0, 0), line, n, i => Gk(i is 10 or 12 ? T.PinRed : T.PinWood));
        if (!king) return l;
        Lathe(l, TurnAxis.At(0, 6.5f, 0), [(0.3f, 0), (0.34f, 0.08f), (0.34f, 0.3f), (0.24f, 0.3f), (0.24f, 0.2f), (0, 0.2f)], n, Gk(T.PinRed));
        for (int i = 0; i < 6; i++) l.Add(new(0.22f, 6.74f, -0.08f, 0.35f, 6.96f, 0.08f, Gk(T.PinRed), RotY: i * 60));
        return l;
    }

    // ---------------- Tafel ----------------

    /// <summary>Schreibfläche der Tafel (Pixel): Mitte, halbe Breite und Höhe, Vorderseite.</summary>
    public const float ScoreLow = 2.2f, ScoreHigh = 14.9f, ScoreLeft = 1.1f, ScoreFront = 0.75f;

    private static List<ModelBox> ScoreShape()
    {
        int oak = Clutter.Tile(Clutter.TileOak);
        var l = new List<ModelBox> { new(0.9f, 2, 0, 15.1f, 15.1f, ScoreFront, Gk(T.Slate)) };
        l.Add(new(0.2f, 1.2f, 0, 15.8f, 2.1f, 1.1f, oak, Grain: 0));
        l.Add(new(0.2f, 15, 0, 15.8f, 15.9f, 1.1f, oak, Grain: 0));
        foreach (float x in (float[])[0.2f, 14.95f]) l.Add(new(x, 2.1f, 0, x + 0.85f, 15, 1.1f, oak, Grain: 1));
        l.Add(new(1, 0.9f, 0, 15, 1.2f, 2.3f, oak, Grain: 0)); // Ablage mit Kreide und Schwamm
        l.Add(new(3, 1.2f, 1.45f, 4.9f, 1.55f, 1.8f, Gk(T.Bone)));
        l.Add(new(5.6f, 1.2f, 1.3f, 6.8f, 1.52f, 1.62f, Gk(T.Bone), RotY: 24, Ox: 6, Oy: 0, Oz: 1.5f));
        l.Add(new(10.6f, 1.2f, 1.2f, 13, 2.0f, 2.1f, Gk(T.Cream)));
        return l;
    }

    // ---------------- Zielscheibe ----------------

    private static List<ModelBox> TargetShape(bool straw)
    {
        const float cy = (float)TargetState.Middle, face = (float)TargetState.Face, r = (float)TargetState.Radius, thick = 3;
        var l = new List<ModelBox>();
        int oak = Clutter.Tile(Clutter.TileOak), dark = Clutter.Tile(Clutter.TileDark);
        var at = TurnAxis.Along(new Vector3(8, cy, 0), Vector3.UnitZ);
        int[] rings = [T.RingWhite, T.RingBlack, T.RingBlue, T.RingRed, T.RingGold];
        float Step(int k) => r - k * (float)TargetState.RingWide;
        if (straw)
        {
            // der Ballen: Wulst um Wulst gewickelt
            Lathe(l, at, [(0, face - thick), (r - 0.2f, face - thick), (r + 0.3f, face - thick + 0.5f), (r + 0.3f, face - 0.4f), (r, face - 0.1f)], 24, i => Gk(i == 0 ? T.Coil : T.Straw));
            for (int k = 0; k < 10; k++) // zehn Ringe, zwei je Farbe, dazwischen eine feine Kehle
            {
                float a = Step(k), b = k == 9 ? 0 : Step(k + 1);
                Lathe(l, at, k == 9 ? [(a, face - 0.02f), (0, face)] : [(a, face - 0.05f), (a - 0.06f, face), (b + 0.06f, face), (b, face - 0.05f)], 24, Gk(rings[k / 2]));
            }
        }
        else
        {
            // eine Scheibe vom Stamm: Rinde außen, Jahresringe vorn, die Ringe aufgemalt
            Lathe(l, at, [(0, face - thick), (r + 0.1f, face - thick), (r + 0.35f, face - thick + 0.3f), (r + 0.35f, face - 0.25f), (r + 0.1f, face - 0.03f)], 20, i => i == 0 ? Gk(T.EndGrain) : dark);
            for (int k = 0; k < 10; k++)
            {
                float a = Step(k), b = k == 9 ? 0 : Step(k + 1);
                Lathe(l, at, k == 9 ? [(a, face - 0.02f), (0, face - 0.02f)] : [(a + (k == 0 ? 0.1f : 0), face - 0.02f), (b + 0.09f, face - 0.02f), (b, face - 0.02f)], 20, i => Gk(k >= 8 ? T.RingRed : i == 1 && k < 9 ? T.RingBlack : k >= 6 ? T.RingWhite : T.Light));
            }
        }
        // Gestell: zwei Beine vorn, eine Stütze hinten
        foreach (int side in (int[])[-1, 1])
            l.Add(new(8 + side * 4.4f - 0.6f, 0, face - thick - 1.2f, 8 + side * 4.4f + 0.6f, 15.4f, face - thick - 0.1f, oak, RotZ: side * 9, Ox: 8 + side * 4.4f, Oy: 0, Oz: 0, Grain: 1));
        l.Add(new(7.4f, 0, 0.6f, 8.6f, 14.6f, 1.6f, oak, RotX: 15, Ox: 8, Oy: 0, Oz: 1, Grain: 1));
        l.Add(new(3.2f, 0.9f, face - thick - 1.4f, 12.8f, 2, face - thick + 0.2f, dark, Grain: 0));
        l.Add(new(4.4f, 12.9f, face - thick - 1.3f, 11.6f, 13.9f, face - thick - 0.3f, dark, Grain: 0));
        return l;
    }
}
