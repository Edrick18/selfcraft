using System.Collections.Concurrent;
using System.Numerics;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Wool;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using House = Selfcraft.Core.Content.HousePack;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Formen des Pakets Pipeline: Anschlüsse an der Lagerleitung, Rohre, Weichen und Geräte der Rohrpost, die Büchse und die gefüllte Flasche. Geräte sind von vorn gebaut:
/// X nach rechts, Y nach oben, +Z zum Betrachter; <see cref="KTurn"/> dreht sie.
/// </summary>
public static partial class Models
{
    private static int PlBrass => BlockRegistry.TileBrass;
    private static int PlBronze => LeisureTiles.Tile(LeisureTiles.Bronze);
    private static int PlCopper => LeisureTiles.Tile(LeisureTiles.Copper);
    private static int PlOak => Ck(Clutter.TileOak);
    private static int PlDark => Ck(Clutter.TileDark);
    private static int PlPlastic => Hs(House.TilePlastic);
    private static int PlBlack => Hs(House.TileBakelite);

    /// <summary>Halbmesser des Rohrs und der Büchse darin (Pixel).</summary>
    public const float TubeRadius = 3.9f, CapsuleRadius = 2.9f;

    private const int TubeSides = 12;

    private static readonly ConcurrentDictionary<ushort, IReadOnlyList<ModelBox>> PipelineFixed = new();

    /// <summary>Der feste Teil eines Blocks mit <see cref="RenderKind.Model"/>; null für alles andere.</summary>
    public static IReadOnlyList<ModelBox>? PipelineBlock(ushort id) =>
        PipeIds.IsTube(id) ? PipelineFixed.GetOrAdd(id, static t => PipeIds.WayOf(t) is var (a, b) ? TubeShape(PipeIds.StuffOf(t), a, b) : [])
        : PipeIds.IsMachine(id) ? PipelineFixed.GetOrAdd(id, static t => KTurn(PipeIds.FacingOf(t), Machine(t)))
        : null;

    /// <summary>Als Gegenstand: das Rohr gerade durch, das Gebläse mit seinem Flügelrad.</summary>
    private static IReadOnlyList<ModelBox>? PipelineBlockItem(ushort id) =>
        PipeIds.IsTube(id) ? TubeShape(PipeIds.StuffOf(id), 0, 1)
        : PipeIds.IsSwitch(id) ? SwitchShape(id, 0b0011_11)
        : PipeIds.IsBlower(id) ? [.. Machine(id), .. Impeller().Select(b => b with { X0 = b.X0 + 8, X1 = b.X1 + 8, Ox = b.Ox + 8, Y0 = b.Y0 + 8, Y1 = b.Y1 + 8, Oy = b.Oy + 8, Z0 = b.Z0 + 8, Z1 = b.Z1 + 8, Oz = b.Oz + 8 })]
        : PipelineBlock(id);

    private static List<ModelBox> Machine(ushort id) => PipeIds.IsSender(id) ? SenderShape() : PipeIds.IsReceiver(id) ? ReceiverShape() : BlowerShape(PipeIds.IsPowered(id), PipeIds.IsOn(id));

    // ---------------- Rohre ----------------

    private static Vector3 SideWay(int dir) => PowerNet.Dirs[dir] is var d ? new(d.X, d.Y, d.Z) : default;

    /// <summary>
    /// Ein rundes Rohr durch die Punkte, an jeder Ecke auf Gehrung: je Strecke und Seite eine Fläche, deren Enden genau in der Ebene zwischen beiden Strecken liegen.
    /// </summary>
    internal static void Hose(List<ModelBox> l, IReadOnlyList<Vector3> points, float r, int n, int tile, bool inside = false)
    {
        float half = r * MathF.Tan(MathF.PI / n);
        int last = points.Count - 2;
        for (int i = 0; i <= last; i++)
        {
            var way = points[i + 1] - points[i];
            float len = way.Length();
            var d = way / len;
            var near = i == 0 ? d : Vector3.Normalize(d + Vector3.Normalize(points[i] - points[i - 1]));
            var far = i == last ? d : Vector3.Normalize(d + Vector3.Normalize(points[i + 2] - points[i + 1]));
            // Die Ebene der Ecken gibt die Drehung vor, damit die Seiten aller Strecken aneinanderstoßen
            var flat = BendNormal(points);
            var side = Vector3.Cross(flat, d);
            for (int k = 0; k < n; k++)
            {
                var (s, c) = MathF.SinCos(k * 2 * MathF.PI / n);
                var outer = side * c + flat * s;
                var x = inside ? -outer : outer;
                var y = Vector3.Cross(d, x);
                // Ebene durch den Achspunkt: z = −(r·(x·m) + y·(y·m)) / (d·m)
                float k0 = Vector3.Dot(d, near), k1 = Vector3.Dot(d, far);
                float l0 = -Vector3.Dot(y, near) / k0, l1 = -Vector3.Dot(y, far) / k1, z0 = -Vector3.Dot(outer, near) * r / k0, z1 = len - Vector3.Dot(outer, far) * r / k1;
                var (rx, ry, rz) = Turns(x, y, d);
                var o = points[i];
                float at = inside ? -r : r;
                l.Add(new(o.X + at - 0.1f, o.Y - half, o.Z + z0, o.X + at, o.Y + half, o.Z + z1, tile, RotX: rx, RotY: ry, RotZ: rz, Ox: o.X, Oy: o.Y, Oz: o.Z, Lean0: l0, Lean1: l1, Hide: OnlyRight,
                    Grain: 2, Du: k * 0.31f, Dv: i * 0.23f));
            }
        }
    }

    private static Vector3 BendNormal(IReadOnlyList<Vector3> points)
    {
        for (int i = 2; i < points.Count; i++)
        {
            var cross = Vector3.Cross(points[i - 1] - points[i - 2], points[i] - points[i - 1]);
            if (cross.LengthSquared() > 1e-4f) return Vector3.Normalize(cross);
        }
        var d = Vector3.Normalize(points[1] - points[0]);
        return Vector3.Normalize(Vector3.Cross(d, MathF.Abs(d.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX));
    }

    /// <summary>Achse des Rohrs von der Seite <paramref name="a"/> zur Seite <paramref name="b"/>: gerade oder im Viertelkreis um die Ecke, wie die Büchse fliegt (<see cref="Tubes.Place"/>).</summary>
    private static List<Vector3> TubeLine(int a, int b, float from = 0)
    {
        var mid = new Vector3(8, 8, 8);
        var (ua, ub) = (SideWay(a), SideWay(b));
        if ((a ^ 1) == b) return [mid + ua * (8 - from), mid + ub * (8 - from)];
        var l = new List<Vector3>();
        const int steps = 5;
        if (from > 0) l.Add(mid + ua * (8 - from));
        for (int i = from > 0 ? 1 : 0; i <= (from > 0 ? steps - 1 : steps); i++)
        {
            var (s, c) = MathF.SinCos(i * MathF.PI / 2 / steps);
            l.Add(mid + (ua + ub) * 8 - ub * (8 * c) - ua * (8 * s));
        }
        if (from > 0) l.Add(mid + ub * (8 - from));
        return l;
    }

    private static List<ModelBox> TubeShape(TubeStuff stuff, int a, int b)
    {
        var l = new List<ModelBox>();
        bool bent = (a ^ 1) != b;
        int wall = stuff switch { TubeStuff.Brass => PlBrass, TubeStuff.Glass => GlassworksTiles.WallOf(0), _ => PlPlastic };
        int ring = stuff switch { TubeStuff.Brass => PlBronze, TubeStuff.Glass => PlBrass, _ => PlBlack };
        Hose(l, TubeLine(a, b), TubeRadius, TubeSides, wall);
        foreach (int d in (int[])[a, b])
        {
            var at = TurnAxis.Along(new Vector3(8, 8, 8) + SideWay(d) * 8, -SideWay(d));
            // Flansch: zwei Blöcke ergeben zusammen eine Muffe
            Hoop(l, at, TubeRadius - 0.3f, TubeRadius + 1.05f, 0, 0.8f, TubeSides, ring);
            Hoop(l, at, TubeRadius - 0.1f, TubeRadius + 0.45f, 0.8f, 1.5f, TubeSides, ring);
            if (stuff != TubeStuff.Glass) Lathe(l, at, [(0, 0.9f), (TubeRadius, 0.9f)], TubeSides, GlassworksTiles.Tile(GlassworksTiles.Soot)); // am offenen Ende sieht man ins Dunkle, nicht durch die Wand
            if (stuff == TubeStuff.Plastic) continue;
            for (int k = 0; k < 4; k++) // vier Schrauben im Flansch
            {
                var (s, c) = MathF.SinCos((k + 0.5f) * MathF.PI / 2);
                var bolt = at.O + at.X * (c * (TubeRadius + 0.75f)) + at.Z * (s * (TubeRadius + 0.75f));
                l.AddRange(Laid([new(-0.35f, 0.8f, -0.35f, 0.35f, 1.15f, 0.35f, StIron)], at with { O = bolt }));
            }
        }
        if (stuff == TubeStuff.Brass && !bent) // ein Zierband in der Mitte
            Hoop(l, TurnAxis.Along(new Vector3(8, 8, 8) - SideWay(a) * 0.6f, SideWay(a)), TubeRadius - 0.1f, TubeRadius + 0.3f, 0, 1.2f, TubeSides, PlBronze);
        if (stuff == TubeStuff.Glass && !bent) // zwei dünne Stege halten die Messingenden zusammen
            foreach (float turn in (float[])[0.25f, 0.75f])
            {
                var at = TurnAxis.Along(new Vector3(8, 8, 8), SideWay(a));
                var (s, c) = MathF.SinCos(turn * 2 * MathF.PI);
                l.AddRange(Laid([new(-0.28f, -6.6f, -0.28f, 0.28f, 6.6f, 0.28f, PlBrass)], at with { O = at.O + at.X * (c * (TubeRadius + 0.55f)) + at.Z * (s * (TubeRadius + 0.55f)) }));
            }
        return l;
    }

    /// <summary>Die Weiche: eine Messingkugel mit Gürtel und Deckel, aus der zu jeder verbundenen Seite ein Stutzen kommt.</summary>
    private static List<ModelBox> SwitchShape(ushort id, int mask)
    {
        var l = new List<ModelBox>();
        bool plastic = PipeIds.StuffOf(id) == TubeStuff.Plastic;
        int wall = plastic ? PlPlastic : PlBrass, ring = plastic ? PlBlack : PlBronze;
        const float r = 5.9f;
        var ball = new List<(float R, float Y)>();
        for (int i = 0; i <= 8; i++)
        {
            var (s, c) = MathF.SinCos(-MathF.PI / 2 + i * MathF.PI / 8);
            ball.Add((MathF.Max(0, r * c), r * s));
        }
        Lathe(l, TurnAxis.At(8, 8, 8), [.. ball], 16, wall);
        Hoop(l, TurnAxis.At(8, 8, 8), r - 0.5f, r + 0.45f, -0.55f, 0.55f, 16, ring);
        for (int k = 0; k < 8; k++)
        {
            var (s, c) = MathF.SinCos((k + 0.5f) * MathF.PI / 4);
            l.Add(Wt(new(8 + c * (r + 0.1f) - 0.4f, 7.1f, 8 + s * (r + 0.1f) - 0.4f, 8 + c * (r + 0.1f) + 0.4f, 8.9f, 8 + s * (r + 0.1f) + 0.4f, StIron), ry: -(k + 0.5f) * 45));
        }
        for (int d = 0; d < 6; d++)
        {
            var at = TurnAxis.Along(new Vector3(8, 8, 8) + SideWay(d) * 8, -SideWay(d));
            if ((mask >> d & 1) != 0)
            {
                Hose(l, [at.O, at.O - SideWay(d) * 4], TubeRadius, TubeSides, wall);
                Hoop(l, at, TubeRadius - 0.3f, TubeRadius + 1.05f, 0, 0.8f, TubeSides, ring);
                Hoop(l, at, TubeRadius - 0.1f, TubeRadius + 0.45f, 0.8f, 1.5f, TubeSides, ring);
            }
            else if (d != 3) // verschraubter Deckel, wo kein Rohr sitzt
            {
                var lid = TurnAxis.Along(new Vector3(8, 8, 8) + SideWay(d) * (r - 1), SideWay(d));
                Lathe(l, lid, [(2.9f, 0), (2.9f, 1.05f), (2.5f, 1.35f), (0.9f, 1.35f), (0.9f, 1.8f), (0, 1.8f)], 10, ring);
            }
        }
        if ((mask & 0b1000) == 0) // Fuß
            Lathe(l, TurnAxis.At(8, 0, 8), [(0, 0), (3.6f, 0), (3.6f, 0.7f), (1.9f, 1.4f), (1.9f, 3.2f)], 10, StIron);
        return l;
    }

    // ---------------- Geräte ----------------

    /// <summary>Messingstutzen in einer Wand: hier schließt das Rohr an.</summary>
    private static void Socket(List<ModelBox> l, int dir, float deep = 1.1f)
    {
        var at = TurnAxis.Along(new Vector3(8, 8, 8) + SideWay(dir) * 8, -SideWay(dir));
        Lathe(l, at, [(TubeRadius - 0.5f, deep), (TubeRadius - 0.5f, 0), (TubeRadius + 1.05f, 0), (TubeRadius + 1.05f, 0.75f), (TubeRadius + 1.6f, deep)], 14, PlBrass);
        Lathe(l, at, [(0, deep - 0.2f), (TubeRadius - 0.45f, deep - 0.2f)], 14, i => GlassworksTiles.Tile(GlassworksTiles.Soot)); // dunkle Öffnung
    }

    /// <summary>Gehäuse aus Eiche: vier Pfosten, Schwellen, Füllungen; die Stutzen sitzen auf allen Seiten außer vorn.</summary>
    private static List<ModelBox> StationCase()
    {
        var l = new List<ModelBox>();
        foreach (float x in (float[])[0.4f, 13.4f])
            foreach (float z in (float[])[0.4f, 13.4f])
                l.Add(Wb(x, 0, z, x + 2.2f, 15.6f, z + 2.2f, PlDark, x * 0.13f + z * 0.07f));
        foreach (float y in (float[])[0.7f, 13.7f]) // Riegel ringsum
        {
            l.Add(Wb(2.6f, y, 0.6f, 13.4f, y + 1.6f, 2.2f, PlDark, y * 0.11f));
            l.Add(Wb(2.6f, y, 13.8f, 13.4f, y + 1.6f, 15.4f, PlDark, y * 0.17f));
            l.Add(Wb(0.6f, y, 2.6f, 2.2f, y + 1.6f, 13.4f, PlDark, y * 0.19f));
            l.Add(Wb(13.8f, y, 2.6f, 15.4f, y + 1.6f, 13.4f, PlDark, y * 0.23f));
        }
        l.Add(Wb(2.2f, 2, 1.2f, 13.8f, 14, 2, PlOak, 0.4f)); // Rückwand und Seiten
        l.Add(Wb(1.2f, 2, 2.2f, 2, 14, 13.8f, PlOak, 0.6f));
        l.Add(Wb(14, 2, 2.2f, 14.8f, 14, 13.8f, PlOak, 0.1f));
        l.Add(Wb(1.4f, 14.2f, 1.4f, 14.6f, 15.1f, 14.6f, PlOak, 0.3f)); // Deckel und Boden
        l.Add(Wb(1.4f, 0.9f, 1.4f, 14.6f, 1.8f, 14.6f, PlOak, 0.8f));
        foreach (int d in (int[])[0, 1, 2, 3, 5]) Socket(l, d);
        return l;
    }

    /// <summary>Messingschild mit dunklen Zeilen für den Namen.</summary>
    private static void NamePlate(List<ModelBox> l, float x0, float y0, float x1, float y1, float z)
    {
        l.Add(new(x0, y0, z, x1, y1, z + 0.3f, PlBrass));
        l.Add(new(x0 + 0.35f, y0 + 0.35f, z + 0.15f, x1 - 0.35f, y1 - 0.35f, z + 0.42f, LeisureTiles.Tile(LeisureTiles.Paper)));
        l.Add(new(x0 + 0.9f, (y0 + y1) / 2 - 0.14f, z + 0.25f, x1 - 0.9f, (y0 + y1) / 2 + 0.14f, z + 0.55f, PlDark));
    }

    private static List<ModelBox> SenderShape()
    {
        var l = StationCase();
        l.Add(Wb(2.4f, 2.1f, 13.2f, 13.6f, 13.9f, 14, PlOak, 0.25f)); // Front
        var at = TurnAxis.Along(new Vector3(8, 9, 14), Vector3.UnitZ);
        // runde Messingklappe mit Glas, Scharnier links, Griff rechts
        Lathe(l, at, [(4.5f, 0), (4.5f, 0.8f), (4.1f, 1.1f), (3.1f, 1.1f), (2.9f, 0.7f)], 18, PlBrass);
        Lathe(l, at, [(2.95f, 0.72f), (0, 0.95f)], 18, GlassworksTiles.WallOf(0));
        Lathe(l, at, [(3.2f, 0.12f), (0, 0.12f)], 18, GlassworksTiles.Tile(GlassworksTiles.Soot));
        Lathe(l, TurnAxis.Along(new Vector3(8, 9, 14.15f), Vector3.UnitZ), [(0, 0.35f), (1.9f, 0.05f)], 12, WoolTiles.Tile(WoolTiles.Paint)); // die Büchse dahinter
        l.Add(new(2.9f, 7.9f, 14, 4.1f, 10.1f, 14.9f, PlBronze));
        foreach (float y in (float[])[8.1f, 9.3f]) l.Add(new(3, y, 14.9f, 3.9f, y + 0.55f, 15.2f, PlBrass));
        l.Add(Wt(new(12, 8.6f, 14.3f, 13.4f, 9.4f, 15, PlBronze)));
        l.Add(Wt(new(12.5f, 8.1f, 15, 13.1f, 11, 15.5f, PlBrass), rz: -12));
        NamePlate(l, 4.6f, 2.5f, 11.4f, 4.2f, 14);
        return l;
    }

    private static List<ModelBox> ReceiverShape()
    {
        var l = StationCase();
        // Front mit offenem Fach: oben der Auswurf, unten eine gepolsterte Mulde, in die die Büchsen rollen
        l.Add(Wb(2.4f, 10.4f, 13.2f, 13.6f, 13.9f, 14, PlOak, 0.25f));
        l.Add(Wb(2.4f, 2.1f, 13.2f, 13.6f, 3.2f, 14, PlOak, 0.55f));
        foreach (float x in (float[])[2.4f, 12.8f]) l.Add(Wb(x, 3.2f, 13.2f, x + 0.8f, 10.4f, 14, PlOak, x * 0.1f));
        l.Add(new(3.2f, 3.2f, 8.4f, 12.8f, 10.4f, 8.8f, GlassworksTiles.Tile(GlassworksTiles.Soot)));
        l.Add(Wt(new(3.2f, 3.6f, 8.6f, 12.8f, 4.2f, 14.2f, BlockRegistry.TileSteamLeather), rx: 9));
        l.Add(Wt(new(3.4f, 9.1f, 9, 12.6f, 9.5f, 13.6f, PlBrass), rx: -14));
        l.Add(Wb(2.9f, 3, 14, 13.1f, 4.9f, 14.7f, PlDark, 0.2f)); // Lippe der Mulde
        l.Add(new(2.9f, 4.9f, 14, 13.1f, 5.15f, 14.75f, PlBrass));
        // zwei Büchsen liegen darin
        l.AddRange(Laid(CapsuleBoxes, TurnAxis.Along(new Vector3(7.9f, 6.6f, 11.6f), Vector3.UnitX), 0.72f));
        // Glocke rechts oben, Schild links
        NamePlate(l, 3.2f, 11.2f, 9.4f, 13, 14);
        Lathe(l, TurnAxis.Along(new Vector3(11.5f, 12.1f, 14), Vector3.UnitZ), [(1.5f, 0.25f), (1.45f, 0.6f), (1, 1.05f), (0.4f, 1.25f), (0, 1.3f)], 12, PlBrass);
        return l;
    }

    /// <summary>Gebläse: ein rundes Gehäuse aus Guss mit Gitter vorn, Stutzen ringsum; dahinter die Welle oder der Motor.</summary>
    private static List<ModelBox> BlowerShape(bool electric, bool on)
    {
        var l = new List<ModelBox>();
        int cast = electric ? Stainless.Tile(Stainless.TileBrushed) : WoolTiles.Tile(WoolTiles.Paint);
        var at = TurnAxis.Along(new Vector3(8, 8, 3), Vector3.UnitZ);
        Lathe(l, at, [(0, 0), (6.3f, 0), (6.9f, 0.6f), (6.9f, 9.2f), (6.3f, 9.8f), (4.9f, 9.8f), (4.9f, 1.2f), (0, 1.2f)], 18, i => i is 5 or 6 ? GlassworksTiles.Tile(GlassworksTiles.Soot) : cast);
        Hoop(l, at, 4.7f, 5.7f, 9.6f, 10.6f, 18, PlBrass); // Ring um das Gitter
        foreach (float r in (float[])[1.5f, 3.1f]) Hoop(l, TurnAxis.Along(new Vector3(8, 8, 12.5f), Vector3.UnitZ), r, r + 0.35f, 0, 0.6f, 16, PlBrass);
        for (int k = 0; k < 4; k++) l.Add(new ModelBox(2.7f, 7.78f, 12.66f + k * 0.08f, 13.3f, 8.22f, 13.24f + k * 0.08f, PlBrass, RotZ: k * 45, Ox: 8, Oy: 8, Oz: 13.2f));
        foreach (int d in (int[])[0, 1, 2, 3]) // Stutzen ringsum
        {
            var o = new Vector3(8, 8, 8) + SideWay(d) * 8;
            Hose(l, [o, o - SideWay(d) * 2.6f], TubeRadius, TubeSides, PlBrass);
            var end = TurnAxis.Along(o, -SideWay(d));
            Hoop(l, end, TubeRadius - 0.3f, TubeRadius + 1.05f, 0, 0.8f, TubeSides, PlBronze);
            Lathe(l, end, [(0, 0.9f), (TubeRadius - 0.1f, 0.9f)], TubeSides, GlassworksTiles.Tile(GlassworksTiles.Soot));
        }
        foreach (float x in (float[])[1.2f, 11.6f]) // Füße
        {
            l.Add(new(x, 0, 4.2f, x + 3.2f, 0.9f, 11.6f, StIron));
            l.Add(new(x + 0.9f, 0.9f, 5.2f, x + 2.3f, 4.4f, 10.6f, cast));
        }
        if (electric)
        {
            Lathe(l, TurnAxis.Along(new Vector3(8, 8, 3), -Vector3.UnitZ), [(4.6f, 0), (4.6f, 2.5f), (4, 2.9f), (0, 2.9f)], 16, PlBlack);
            for (int k = 0; k < 8; k++) // Kühlrippen
            {
                var (s, c) = MathF.SinCos(k * MathF.PI / 4);
                l.Add(Wt(new(8 + c * 4.7f - 0.5f, 8 + s * 4.7f - 0.16f, 0.5f, 8 + c * 4.7f + 0.5f, 8 + s * 4.7f + 0.16f, 2.9f, StIron), rz: k * 45));
            }
            l.Add(new(11.9f, 12.1f, 8, 13.9f, 14.1f, 12.4f, PlBlack)); // Klemmkasten mit Lampe
            Lathe(l, TurnAxis.Along(new Vector3(12.9f, 13.1f, 12.4f), Vector3.UnitZ), [(0.55f, 0), (0.5f, 0.3f), (0, 0.5f)], 8, on ? Controls.Tile(Controls.TileLampOn) : GlassworksTiles.Tile(GlassworksTiles.Soot));
        }
        else Hoop(l, TurnAxis.Along(new Vector3(8, 8, 3), -Vector3.UnitZ), 2.1f, 3.2f, 0, 1.4f, 14, PlBronze); // Lager der Welle
        return l;
    }

    /// <summary>Flügelrad im Gehäuse, um die Mitte des Blocks, Achse längs Z; die Welle steht nach hinten hinaus.</summary>
    private static List<ModelBox> Impeller()
    {
        var l = new List<ModelBox>();
        Lathe(l, TurnAxis.Along(new Vector3(0, 0, -3.6f), Vector3.UnitZ), [(0, 0), (1.5f, 0), (1.5f, 6.4f), (0.9f, 7.4f), (0, 7.7f)], 10, PlBronze);
        for (int k = 0; k < 8; k++)
        {
            float a = k * MathF.PI / 4;
            var (s, c) = MathF.SinCos(a);
            l.Add(new ModelBox(c * 2.9f - 1.55f, s * 2.9f - 0.16f, -3, c * 2.9f + 1.55f, s * 2.9f + 0.16f, 2.6f, PlBrass, RotZ: k * 45 + 24, Ox: c * 2.9f, Oy: s * 2.9f, Oz: 0));
        }
        return l;
    }

    /// <summary>Was sich am Gebläse an der Welle dreht.</summary>
    private static IReadOnlyList<SpinPart>? PipelineSpin(ushort id)
    {
        if (!PipeIds.HasShaft(id)) return null;
        // im eigenen Rahmen zeigt +Z vom Antrieb weg nach vorn
        var boxes = Impeller();
        boxes.AddRange(TransRod().Where(b => b.Z1 <= 0.1f || b.Z0 < -2).Select(b => b with { Z1 = System.Math.Min(b.Z1, -2) }).Where(b => b.Z1 > b.Z0));
        return [new SpinPart([.. boxes], PipeIds.FrontOf(id))];
    }

    // ---------------- Büchse ----------------

    private static readonly ModelBox[] CapsuleBoxes = Capsule();

    /// <summary>Die Büchse, um ihre Mitte, der Länge nach auf der Y-Achse: Messing mit Filzringen und einem roten Band.</summary>
    private static ModelBox[] Capsule()
    {
        var l = new List<ModelBox>();
        var at = TurnAxis.At(0, 0, 0);
        int felt = BlockRegistry.TileSteamLeather, red = Hs(House.TileBakelite);
        const float r = CapsuleRadius;
        Lathe(l, at, [(0, -4.4f), (1.9f, -4.4f), (2.3f, -3.9f)], 12, PlBrass);
        Lathe(l, at, [(2.3f, -3.9f), (r, -3.7f), (r, -2.5f), (2.4f, -2.3f)], 12, felt);
        Lathe(l, at, [(2.4f, -2.3f), (2.4f, 2.3f)], 12, PlCopper);
        Lathe(l, at, [(2.45f, -0.6f), (2.6f, -0.5f), (2.6f, 0.5f), (2.45f, 0.6f)], 12, red);
        Lathe(l, at, [(2.4f, 2.3f), (r, 2.5f), (r, 3.7f), (2.3f, 3.9f)], 12, felt);
        Lathe(l, at, [(2.3f, 3.9f), (1.9f, 4.4f), (0.7f, 4.4f), (0.7f, 4.9f), (0, 4.9f)], 12, PlBrass);
        return [.. l];
    }

    /// <summary>Netz der fliegenden Büchse, um ihre Mitte, in Blöcken; längs +Z.</summary>
    public static MeshData CapsuleMesh(float sky = 1, float block = 0)
    {
        var m = new MeshData();
        Emit(m, Separate([.. Laid(CapsuleBoxes, TurnAxis.Along(new Vector3(8, 8, 8), Vector3.UnitZ))]), -0.5f, -0.5f, -0.5f, sky, block);
        return m;
    }

    // ---------------- Anschlüsse an der Lagerleitung ----------------

    /// <summary>Der Anschluss an der Seite <paramref name="dir"/>, wie die übrigen Teile an der Leitung; <paramref name="shift"/> schiebt ihn für den Gegenstand in die Mitte.</summary>
    private static IReadOnlyList<ModelBox> TapModel(ushort part, int dir, float shift) =>
        [.. TapParts(PipeIds.TapOf(part)).Select(b => Lay(b with { Z0 = b.Z0 + shift, Z1 = b.Z1 + shift, Oz = b.Oz + shift }, dir))];

    /// <summary>Kästen für <see cref="PartModel"/>, im Rahmen der Seite (+Z nach außen, die Mitte der Leitung im Ursprung).</summary>
    private static List<ModelBox> TapParts(TapKind kind)
    {
        var l = new List<ModelBox>();
        l.Add(new(-2.2f, -2.2f, 1.5f, 2.2f, 2.2f, 4.5f, BlockRegistry.TilePipe)); // Stutzen zur Leitung
        int metal = kind switch { TapKind.Link => PlCopper, TapKind.Intake => PlBronze, _ => PlBrass };
        // Flanschplatte mit Schrauben, daran der Stutzen zum Gefäß
        l.Add(new(-4.6f, -4.6f, 4.5f, 4.6f, 4.6f, 5.1f, StIron));
        l.Add(new(-3.9f, -3.9f, 5.1f, 3.9f, 3.9f, 5.5f, metal));
        foreach (float x in (float[])[-4.1f, 3.3f])
            foreach (float y in (float[])[-4.1f, 3.3f]) l.Add(new(x, y, 5.1f, x + 0.8f, y + 0.8f, 5.75f, PlBrass));
        foreach (float turn in (float[])[0, 45]) l.Add(new ModelBox(-2, -2, 5.5f, 2, 2, 7.3f, metal, RotZ: turn));
        foreach (float turn in (float[])[0, 45]) l.Add(new ModelBox(-2.7f, -2.7f, 7.3f, 2.7f, 2.7f, 7.95f, PlBrass, RotZ: turn));
        // obenauf: am Anschluss ein Schauglas, am Einlass ein Handrad, am Auslass ein Hebelhahn
        switch (kind)
        {
            case TapKind.Link:
                l.Add(new(-1.5f, 2, 5.6f, 1.5f, 2.6f, 7.2f, PlBrass));
                l.Add(new(-1, 2.6f, 5.8f, 1, 5.6f, 7, GlassworksTiles.RimOf(0)));
                l.Add(new(-0.6f, 2.7f, 6, 0.6f, 4.4f, 6.8f, PlBlack));
                l.Add(new(-1.5f, 5.6f, 5.6f, 1.5f, 6.1f, 7.2f, PlBrass));
                break;
            case TapKind.Intake:
                l.Add(new(-0.5f, 2, 5.9f, 0.5f, 4.8f, 6.9f, StIron));
                for (int k = 0; k < 4; k++) l.Add(new ModelBox(-2.9f, 4.8f, 6.15f, 2.9f, 5.25f, 6.65f, PlBlack, RotY: k * 45, Ox: 0, Oy: 5, Oz: 6.4f));
                l.Add(new(-0.8f, 4.6f, 5.6f, 0.8f, 5.6f, 7.2f, PlBrass));
                break;
            default:
                l.Add(new(-1, 2, 5.4f, 1, 3.6f, 7.4f, PlBrass));
                l.Add(new(-0.6f, 3.6f, 5.8f, 0.6f, 4.2f, 7, StIron));
                l.Add(new(-3.8f, 4.2f, 5.9f, 0.9f, 4.9f, 6.9f, PlBlack));
                l.Add(new(-4.4f, 3.9f, 5.7f, -3.6f, 5.2f, 7.1f, PlBrass));
                break;
        }
        return l;
    }

    // ---------------- Flasche und Kunststoff ----------------

    /// <summary>Gegenstand des Pakets ohne eigenen Zustand.</summary>
    public static IReadOnlyList<ModelBox>? PipelineItem(ushort id) => id switch
    {
        PipeIds.BottleFull => FilledBottle(Bottles.Of(ItemIds.WaterLiquid, 1, 0)),
        PipeIds.BottleMilk => FilledBottle(Bottles.Of(ItemIds.MilkLiquid, 1, 0)),
        PipeIds.BottleJuice => FilledBottle(Bottles.Of(Drinks.ByBucket(ItemIds.BucketGrapeJuice)!.Liquid, 1, 0)),
        PipeIds.BottleWine => FilledBottle(Bottles.Of(Drinks.ByBucket(ItemIds.BucketGrapeWine)!.Liquid, 1, 0)),
        PipeIds.Granulate => GranulateHeap(),
        _ => null,
    };

    private static readonly ConcurrentDictionary<(ushort Id, int Liquid, byte Hue), List<ModelBox>> FilledBottles = new();
    private static readonly ConcurrentDictionary<(ushort Id, int Liquid, byte Hue), MeshData> BottleMeshes = new();

    /// <summary>Netz einer vollen Flasche mit ihrem Inhalt und der Farbe ihres Glases; null für alles andere.</summary>
    private static MeshData? BottleMesh(ItemStack s) => !Bottles.IsFull(s.Id) ? null : BottleMeshes.GetOrAdd((s.Id, s.Extra, s.Hue), _ =>
    {
        var m = new MeshData();
        Emit(m, Separate(FilledBottle(s)), -0.5f, -0.5f, -0.5f, 1, 0);
        return m;
    });

    /// <summary>Die Flasche mit dem, was darin steht: der Spiegel in der Schulter, oben ein Korken, über Milch ein Tuch, über Gegorenem Wachs.</summary>
    private static List<ModelBox> FilledBottle(ItemStack s) => FilledBottles.GetOrAdd((s.Id, s.Extra, s.Hue), _ =>
    {
        var l = new List<ModelBox>(GlassPiece(BlownForm.Bottle, s.Hue < KilnIds.Colors ? s.Hue : 0));
        var at = TurnAxis.At(8, 0, 8);
        int liquid = LiquidTile(Honey.With(new ItemStack(Bottles.Liquid(s), 1), s.Extra >> 16)) is var t and >= 0 ? t : VT(VesselForms.Water);
        Lathe(l, at, [(0, 0.55f), (2.1f, 0.55f), (2.24f, 1), (2.24f, 6), (2, 7), (1.35f, 7.8f), (0, 7.8f)], 14, liquid);
        int cork = Ck(Clutter.TileOak);
        switch (s.Id)
        {
            case PipeIds.BottleMilk: // ein Stück Leinen, mit Schnur gebunden
                Lathe(l, at, [(1.55f, 10.3f), (1.45f, 11.9f), (1.1f, 12.3f), (0, 12.4f)], 12, Ck(Clutter.TilePaper));
                Hoop(l, at, 1.2f, 1.6f, 10.9f, 11.15f, 12, Ck(Clutter.TileStraw));
                Lathe(l, at, [(2, 9.6f), (1.55f, 10.3f)], 12, Ck(Clutter.TilePaper));
                break;
            case PipeIds.BottleWine: // versiegelter Korken
                Lathe(l, at, [(1.4f, 10.5f), (1.45f, 11.9f), (1.15f, 12.5f), (0, 12.6f)], 12, PlBlack);
                break;
            case PipeIds.BottleJuice: // Korken mit Draht
                Lathe(l, at, [(0.8f, 11.4f), (1.15f, 12.2f), (1, 12.9f), (0, 12.9f)], 10, cork);
                Hoop(l, at, 1.05f, 1.45f, 11.9f, 12.15f, 10, StIron);
                break;
            default:
                Lathe(l, at, [(0.75f, 11.4f), (0.85f, 13.1f), (0, 13.1f)], 10, cork);
                break;
        }
        return l;
    });

    private static List<ModelBox> GranulateHeap()
    {
        var l = new List<ModelBox>();
        var at = TurnAxis.At(8, 0, 8);
        Lathe(l, at, [(5.8f, 0), (5.2f, 1.1f), (3.6f, 2.6f), (1.7f, 3.7f), (0, 4)], 12, PlPlastic);
        for (int k = 0; k < 34; k++) // Körner obenauf und rundherum
        {
            float a = k * 2.4f, r = 0.7f + k * 0.17f, y = r < 1.7f ? 3.7f : r < 3.6f ? 3.7f - (r - 1.7f) * 0.58f : r < 5.2f ? 2.6f - (r - 3.6f) * 0.94f : 0;
            var (s, c) = MathF.SinCos(a);
            l.Add(Wt(new(8 + c * r - 0.42f, y - 0.12f, 8 + s * r - 0.42f, 8 + c * r + 0.42f, y + 0.6f, 8 + s * r + 0.42f, k % 5 == 0 ? PlBlack : PlPlastic), rx: k * 31 % 40 - 20, ry: k * 47, rz: k * 23 % 30 - 15));
        }
        return l;
    }
}
