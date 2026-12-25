using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Modelle der Freileitung (Regeln in <see cref="Overheads"/>): Strommast, Isolator, die Trommel in der Hand und der durchhängende Draht,
/// den das Spiel zwischen zwei Enden zeichnet (WireRenderer). Die Glocken sitzen dort, wo <see cref="Overheads.Knobs"/> den Draht festmacht.
/// </summary>
public static partial class Models
{
    private static IReadOnlyList<ModelBox> Overhead(ushort id) =>
        Overheads.IsInsulator(id) ? InsulatorShape(Overheads.InsulatorMount(id))
        : AlongAxis(Overheads.PoleAxis(id), Overheads.PolePart(id) switch { 0 => PoleFoot(), 1 => PoleShaft(), _ => PoleHead() });

    /// <summary>Gebaut entlang X; für Z tauschen beide Achsen die Rollen, auch bei schrägen Teilen.</summary>
    private static IReadOnlyList<ModelBox> AlongAxis(int axis, List<ModelBox> parts) => axis == 0 ? parts : [.. parts.Select(b => b with
    {
        X0 = b.Z0, X1 = b.Z1, Z0 = b.X0, Z1 = b.X1, Ox = b.Oz, Oz = b.Ox, RotX = -b.RotZ, RotY = -b.RotY, RotZ = -b.RotX,
    })];

    /// <summary>Halbmesser der Stange (Pixel): unten etwas dicker als oben.</summary>
    private const float PoleThick = 3.2f, PoleThin = 2.9f;

    /// <summary>Steigrohr mit dem Kabel, hinten an der Stange hinauf.</summary>
    private static void PolePipe(List<ModelBox> l, float y0, float y1) => SteamRound(l, 1, y0, y1, 8, 12, 0.75f, StIron);

    /// <summary>Fuß: Steinsockel über die ganze Breite (dort kommen die Kabel an), Stange mit zwei Eisenbändern, Anschlusskasten mit Steigrohr.</summary>
    private static List<ModelBox> PoleFoot()
    {
        var l = new List<ModelBox>();
        l.Add(new(0, 0, 0, 16, 3.4f, 16, StRubble));
        l.Add(new(2, 3.4f, 2, 14, 5, 14, StRubble));
        SteamRound(l, 1, 5, 16, 8, 8, PoleThick, BlockRegistry.TileLogSide);
        SteamRound(l, 1, 5.6f, 6.6f, 8, 8, PoleThick + 0.35f, StIron);
        SteamRound(l, 1, 14.2f, 15.2f, 8, 8, PoleThick + 0.35f, StIron);
        l.Add(new(5.4f, 7, 10.8f, 10.6f, 13, 13.6f, Electrics.TileHousing));
        l.Add(new(5, 13, 10.6f, 11, 13.7f, 14, StIron));
        l.Add(new(6.2f, 9, 13.6f, 9.8f, 11.8f, 13.85f, Electrics.TileBrass));
        SteamRound(l, 1, 5, 7, 8, 12.2f, 0.9f, StIron);
        PolePipe(l, 13.7f, 16);
        return l;
    }

    /// <summary>Stange mit Steigeisen links und rechts und einer Schelle um das Rohr.</summary>
    private static List<ModelBox> PoleShaft()
    {
        var l = new List<ModelBox>();
        SteamRound(l, 1, 0, 16, 8, 8, PoleThick - 0.1f, BlockRegistry.TileLogSide);
        PolePipe(l, 0, 16);
        SteamRound(l, 1, 7.4f, 8.6f, 8, 8, PoleThick + 0.2f, StIron);
        l.Add(new(6.7f, 7.4f, 10.6f, 9.3f, 8.6f, 13, StIron));
        foreach (var (y, left) in ((float, bool)[])[(3.4f, true), (11.4f, false)])
        {
            float x0 = left ? 1.6f : 10.8f, x1 = left ? 5.2f : 14.4f, tip = left ? 1.6f : 13.6f;
            l.Add(new(x0, y, 7.6f, x1, y + 0.8f, 8.4f, StIron));
            l.Add(new(tip, y + 0.8f, 7.6f, tip + 0.8f, y + 2, 8.4f, StIron));
        }
        return l;
    }

    /// <summary>Kopf: Querträger entlang X mit zwei Streben, darauf außen die beiden Glocken, oben eine Blechhaube.</summary>
    private static List<ModelBox> PoleHead()
    {
        var l = new List<ModelBox>();
        SteamRound(l, 1, 0, 13.6f, 8, 8, PoleThin, BlockRegistry.TileLogSide);
        SteamRound(l, 1, 13.6f, 14.4f, 8, 8, PoleThin + 0.6f, StIron);
        SteamRound(l, 1, 14.4f, 15, 8, 8, PoleThin - 0.8f, StIron);
        l.Add(new(-7.4f, 6.4f, 4.2f, 23.4f, 9, 6.6f, BlockRegistry.TilePlanks)); // vor der Stange
        l.Add(new(-7.6f, 6.2f, 4, -6.6f, 9.2f, 6.8f, StIron));
        l.Add(new(22.6f, 6.2f, 4, 23.6f, 9.2f, 6.8f, StIron));
        l.Add(new(6.9f, 6.9f, 3.7f, 9.1f, 8.5f, 4.2f, StIron)); // Bolzenplatte
        foreach (int side in (int[])[-1, 1]) // Streben schräg von der Stange unter den Träger
            l.Add(new(8 - 0.5f, 0.6f, 4.9f, 8 + 0.5f, 8.8f, 5.9f, StIron, RotZ: -side * 47, Ox: 8, Oy: 0.6f, Oz: 5.4f));
        PolePipe(l, 0, 7.6f);
        l.Add(new(7.3f, 7.6f, 11.3f, 8.7f, 8.8f, 12.7f, StIron)); // Rohrende, von dort zwei Drähte zu den Glocken
        foreach (int side in (int[])[-1, 1])
        {
            float x = 8 + side * 13, near = 8 + side * 3.4f;
            l.Add(new(x - 0.9f, 9, 7.1f - 2.6f, x + 0.9f, 9.7f, 8.9f, StIron)); // Winkel, der die Glocke bis über die Mitte trägt
            Bell(l, 1, x, 8, 9.7f, 1);
            l.Add(new(MathF.Min(x, near), 9.4f, 11.6f, MathF.Max(x, near) , 9.9f, 12.1f, Electrics.TileCloth));
            l.Add(new(MathF.Min(8 + side * 0.4f, near), 8, 11.6f, MathF.Max(8 + side * 0.4f, near), 8.5f, 12.1f, Electrics.TileCloth));
            l.Add(new(near - 0.25f, 8, 11.6f, near + 0.25f, 9.9f, 12.1f, Electrics.TileCloth));
            l.Add(new(x - 0.25f, 9.4f, 8.6f, x + 0.25f, 9.9f, 11.6f, Electrics.TileCloth));
        }
        return l;
    }

    /// <summary>
    /// Isolatorglocke aus Keramik, <paramref name="up"/> +1 mit der Achse, −1 gegen sie: breiter Schirm, zweiter Schirm, Hals mit der Drahtschlinge (3,5 Pixel
    /// über dem Fuß), Kopf.
    /// </summary>
    private static void Bell(List<ModelBox> l, int axis, float a, float b, float from, int up)
    {
        void Ring(float t0, float t1, float r, int tile) => SteamRound(l, axis, MathF.Min(from + up * t0, from + up * t1), MathF.Max(from + up * t0, from + up * t1), a, b, r, tile);
        Ring(0, 1.1f, 1.9f, Electrics.TileCeramic);
        Ring(1.1f, 1.7f, 1.2f, Electrics.TileCeramic);
        Ring(1.7f, 2.7f, 1.6f, Electrics.TileCeramic);
        Ring(2.7f, 3.2f, 1, Electrics.TileCeramic);
        Ring(3.2f, 3.8f, 1.15f, Electrics.TileCopperWire);
        Ring(3.8f, 4.8f, 1.35f, Electrics.TileCeramic);
    }

    /// <summary>Isolator an der Fläche <paramref name="mount"/>: ein Brett mit Eisenwinkel, zwei Glocken nebeneinander, in der Mitte die Kabelbuchse.</summary>
    private static List<ModelBox> InsulatorShape(int mount)
    {
        var l = new List<ModelBox>();
        int depth = PowerNet.AxisOf(mount), wide = depth == 0 ? 2 : 0, other = 3 - depth - wide;
        ModelBox Part(float u0, float u1, float v0, float v1, float t0, float t1, int tile) => LineBox(wide, u0, u1, other, v0, v1, depth, LineAt(mount, t0), LineAt(mount, t1), tile);
        l.Add(Part(2, 14, 5, 11, 0, 1, BlockRegistry.TilePlanks));
        l.Add(Part(2.6f, 5.4f, 5.8f, 10.2f, 1, 1.4f, StIron));
        l.Add(Part(10.6f, 13.4f, 5.8f, 10.2f, 1, 1.4f, StIron));
        l.Add(Part(6.6f, 9.4f, 6.6f, 9.4f, 1, 2.6f, Electrics.TileHousing));
        l.Add(Part(7.2f, 8.8f, 7.2f, 8.8f, 2.6f, 3.2f, Electrics.TileBrass));
        int up = (mount & 1) == 0 ? -1 : 1; // weg von der Fläche
        foreach (int side in (int[])[-1, 1])
        {
            float u = 8 + side * 4;
            // SteamRound zählt die beiden anderen Achsen der Reihe nach
            float a = wide < other ? u : 8, b = wide < other ? 8 : u;
            float pin0 = LineAt(mount, 1.4f), pin1 = LineAt(mount, 4.1f);
            SteamRound(l, depth, MathF.Min(pin0, pin1), MathF.Max(pin0, pin1), a, b, 0.7f, StIron);
            Bell(l, depth, a, b, pin1, up);
            l.Add(Part(side < 0 ? 5.2f : 9.4f, side < 0 ? 6.6f : 10.8f, 7.7f, 8.3f, 1.8f, 2.4f, Electrics.TileCloth)); // Draht aus der Buchse
            l.Add(Part(u - side * 0.2f, u + side * 1.4f - side * 0.2f, 7.7f, 8.3f, 1.8f, 2.4f, Electrics.TileCloth));
        }
        return l;
    }

    /// <summary>Ganzer Mast als Symbol und in der Hand: kurze Stange ohne Rohr und Kasten, Träger und Glocken größer, damit man ihn auch klein erkennt.</summary>
    private static List<ModelBox> PoleWhole()
    {
        var l = new List<ModelBox>();
        l.Add(new(4, 0, 4, 12, 1.8f, 12, StRubble));
        SteamRound(l, 1, 1.8f, 15.2f, 8, 8, 1.7f, BlockRegistry.TileLogSide);
        SteamRound(l, 1, 15.2f, 16, 8, 8, 2, StIron);
        l.Add(new(0, 9.6f, 9.4f, 16, 11.6f, 10.9f, BlockRegistry.TilePlanks));
        foreach (int side in (int[])[-1, 1])
        {
            float x = 8 + side * 6;
            l.Add(new(7.6f, 5.4f, 9.8f, 8.4f, 11, 10.5f, StIron, RotZ: -side * 45, Ox: 8, Oy: 5.4f, Oz: 10.1f));
            SteamRound(l, 1, 11.6f, 12.7f, x, 10.1f, 1.7f, Electrics.TileCeramic);
            SteamRound(l, 1, 12.7f, 13.3f, x, 10.1f, 1.1f, Electrics.TileCopperWire);
            SteamRound(l, 1, 13.3f, 14.6f, x, 10.1f, 1.4f, Electrics.TileCeramic);
        }
        return l;
    }

    /// <summary>Freileitung als Ware: eine liegende Holztrommel, dick bewickelt, das Drahtende hängt heraus.</summary>
    private static List<ModelBox>? BuildWireDrum(ushort id)
    {
        if (id != ItemIds.OverheadWire) return null;
        var l = new List<ModelBox>();
        SteamRound(l, 2, 3, 4.6f, 8, 8, 6.4f, StOak);
        SteamRound(l, 2, 4.6f, 11.4f, 8, 8, 4.8f, ElTile(ElCoilAcross), top: Electrics.TileCoil);
        SteamRound(l, 2, 11.4f, 13, 8, 8, 6.4f, StOak);
        SteamRound(l, 2, 2.4f, 13.6f, 8, 8, 1.4f, StIron);
        l.Add(new(12.4f, 5, 9.4f, 13, 8.6f, 10, Electrics.TileCopperWire));
        l.Add(new(13, 5, 9.4f, 15, 5.6f, 10, Electrics.TileCopperWire));
        return l;
    }

    // ---------------- Der gespannte Draht ----------------

    /// <summary>Halbe Dicke des Drahts (Blöcke). Dicker als in Wirklichkeit, sonst wäre er aus einiger Entfernung nicht zu sehen.</summary>
    public const float WireHalf = 0.55f / 16;

    /// <summary>So viele gerade Stücke hat ein durchhängender Draht dieser Länge.</summary>
    public static int WireSteps(double length) => System.Math.Clamp((int)System.Math.Ceiling(length / 1.6), 3, 20);

    /// <summary>
    /// Ein durchhängender Draht als vierkantiger Schlauch, gemessen ab <paramref name="origin"/>. <paramref name="light"/> gibt je Knoten Himmels- und
    /// Lampenlicht (0..1). Mit <paramref name="endHalf"/> läuft er zum zweiten Ende hin schmaler zu (dicht vor dem Auge wirkt er sonst wie ein Balken).
    /// Andere Leinen als die Freileitung geben Dicke, Zahl der Stücke und ihren eigenen Verlauf an (<paramref name="path"/>, 0 bis 1).
    /// </summary>
    public static void EmitWire(MeshData m, Vec3d from, Vec3d to, BlockPos origin, Func<Vec3d, (float Sky, float Block)> light, int tile,
        float endHalf = WireHalf, float startHalf = WireHalf, int steps = 0, Func<double, Vec3d>? path = null)
    {
        if (steps == 0) steps = WireSteps((to - from).Length);
        path ??= t => Overheads.Point(from, to, t);
        var flat = new Vec3d(to.X - from.X, 0, to.Z - from.Z);
        double run = flat.Length;
        // quer zur Leitung: waagerecht zur Seite; bei einem senkrechten Draht irgendeine waagerechte Richtung
        var side = run < 1e-3 ? new Vec3d(1, 0, 0) : new Vec3d(-flat.Z / run, 0, flat.X / run);
        for (int i = 0; i < steps; i++)
        {
            var p = path(i / (double)steps);
            var q = path((i + 1) / (double)steps);
            var along = q - p;
            along *= 1 / System.Math.Max(1e-9, along.Length);
            var up = new Vec3d(side.Y * along.Z - side.Z * along.Y, side.Z * along.X - side.X * along.Z, side.X * along.Y - side.Y * along.X);
            if (up.Y < 0) up *= -1;
            float half0 = startHalf + (endHalf - startHalf) * i / steps, half1 = startHalf + (endHalf - startHalf) * (i + 1) / steps;
            var (sky0, block0) = light(p);
            var (sky1, block1) = light(q);
            foreach (var (n, u) in ((Vec3d, Vec3d)[])[(up, side), (side, up), (up * -1, side), (side * -1, up)])
            {
                int b = m.VertexCount;
                float shade = Shade((float)n.X, (float)n.Y, (float)n.Z);
                foreach (var (end, s, v) in ((Vec3d, int, float)[])[(p, -1, 0), (p, 1, 0), (q, 1, 1), (q, -1, 1)])
                {
                    float half = v == 0 ? half0 : half1;
                    var c = end + n * half + u * (s * half);
                    m.Positions.Add((float)(c.X - origin.X)); m.Positions.Add((float)(c.Y - origin.Y)); m.Positions.Add((float)(c.Z - origin.Z));
                    m.Normals.Add((float)n.X); m.Normals.Add((float)n.Y); m.Normals.Add((float)n.Z);
                    m.Uvs.Add(s < 0 ? 0.42f : 0.58f); m.Uvs.Add(v);
                    m.Layers.Add(tile);
                    m.Tints.Add(0);
                    m.Shades.Add(shade);
                    m.SkyLight.Add(v == 0 ? sky0 : sky1);
                    m.BlockLight.Add(v == 0 ? block0 : block1);
                }
                // beide Umläufe: Der Draht ist dünn, und so muss keine Seite wissen, wo außen ist
                foreach (int k in (int[])[0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2]) m.Indices.Add(b + k);
            }
        }
    }
}
