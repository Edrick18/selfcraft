using System.Collections.Concurrent;
using System.Numerics;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Geweihe als Gegenstand, am Boden, in der Hand und an der Wand: dieselben Stangen, Sprossen und Schaufeln wie am Tier, in seiner wahren Größe zueinander. Sie
/// entstehen aus der Figur (<c>AnimalFigures.AntlerSolids</c>), unten verbindet sie ein Stück Schädeldecke.
/// </summary>
public static partial class Models
{
    private static readonly ConcurrentDictionary<(ushort Id, bool Wall), ModelBox[]> AntlerForms = new();

    /// <summary>So groß wird das Geweih im Feld von 16 Pixeln: kleine bleiben sichtbar kleiner als große.</summary>
    private static float AntlerSize(float blocks) => System.Math.Clamp(8.5f + 6.4f * blocks, 9f, 15.4f);

    /// <summary>So dick ist das Schild der Halterung (Pixel ab der Wand).</summary>
    private const float TrophyBoard = 1.75f;

    /// <summary>Das Geweih, stehend, die Enden nach vorn (−Z).</summary>
    public static IReadOnlyList<ModelBox> AntlerForm(ushort id) => AntlerForms.GetOrAdd((id, false), _ => BuildAntlers(id));

    /// <summary>An der Wandhalterung, die in Richtung <paramref name="facing"/> hängt: die Schädeldecke am Schild, die Enden in den Raum.</summary>
    private static IReadOnlyList<ModelBox> HungAntlers(ushort id, int facing) => BuildAntlers(id, facing);

    /// <summary><paramref name="wall"/>: Richtung der Halterung, −1 für das freie Geweih.</summary>
    private static ModelBox[] BuildAntlers(ushort id, int wall = -1)
    {
        var kind = AntlerGrowth.All.First(a => a.Item == id);
        var solids = Figures.AnimalFigures.AntlerSolids(kind.Kind, kind.Breed);
        if (solids.Count == 0) return [];
        if (wall >= 0) // An der Wand neigt es sich in den Raum, sonst steckten die nach hinten geschwungenen Stangen im Schild
        {
            var lean = Matrix4x4.CreateRotationX(-28 * System.MathF.PI / 180);
            solids = [.. solids.Select(q => (Vector3.Transform(q.At, lean), Vector3.Transform(q.X, lean), Vector3.Transform(q.Y, lean), Vector3.Transform(q.Z, lean)))];
        }
        Vector3 low = new(float.MaxValue), high = new(float.MinValue);
        foreach (var (at, x, y, z) in solids)
        {
            var half = Vector3.Abs(x) + Vector3.Abs(y) + Vector3.Abs(z);
            (low, high) = (Vector3.Min(low, at - half), Vector3.Max(high, at + half));
        }
        var size = high - low;
        float widest = System.Math.Max(size.X, System.Math.Max(size.Y, size.Z)), s = AntlerSize(widest) / widest;
        var middle = (low + high) / 2;
        var root = solids.Where(q => q.At.X > middle.X).OrderBy(q => q.At.Y).First().At;
        float w = System.Math.Max(0.9f, (root.X - middle.X) * s), d = System.Math.Clamp(w * 0.9f, 0.9f, 1.8f);
        // An der Wand schaut das Tier in den Raum (+Z), das hinterste Ende berührt das Schild; große Geweihe rücken tiefer, damit sie nicht weit über den Block ragen
        float foot = wall < 0 ? 0 : System.Math.Clamp(8 - size.Y * s * 0.55f, 1.5f, 6);
        Vector3 To(Vector3 p) => wall < 0
            ? new(8 + (p.X - middle.X) * s, (p.Y - low.Y) * s + 0.9f, 8 + (p.Z - middle.Z) * s)
            : new(8 - (p.X - middle.X) * s, (p.Y - low.Y) * s + 0.9f + foot, TrophyBoard + 0.1f + (high.Z - p.Z) * s);
        Vector3 Way(Vector3 v) => wall < 0 ? v : new(-v.X, v.Y, -v.Z);
        Vector3 Round(Vector3 p) // um die Blockmitte in die Richtung der Wand
        {
            if (wall <= 0) return p;
            var (x, z, _, _) = Anvils.TurnRect(wall, p.X, p.Z, p.X, p.Z);
            return new(x, p.Y, z);
        }
        ModelBox Laid(Vector3 at, Vector3 x, Vector3 y, Vector3 z, int tile)
        {
            var c = Round(at);
            return Turned(c, Round(at + x) - c, Round(at + y) - c, Round(at + z) - c, tile);
        }
        int horn = DT(Decor.TileAntler);
        var list = new List<ModelBox>();
        foreach (var (at, x, y, z) in solids) list.Add(Laid(To(at), Way(x * s), Way(y * s), Way(z * s), horn));
        // die Schädeldecke zwischen den Rosenstöcken
        var plate = To(root);
        void Bone(float x, float y0, float y1, float z)
        {
            var (x0, z0, x1, z1) = Anvils.TurnRect(System.Math.Max(0, wall), 8 - x, wall < 0 ? plate.Z - z : TrophyBoard - 0.2f, 8 + x, plate.Z + z); // an der Wand reicht sie bis ans Schild
            list.Add(new(x0, foot + y0, z0, x1, foot + y1, z1, BlockRegistry.TileToolBone));
        }
        Bone(w + 0.35f, 0, 0.95f, d);
        Bone(w * 0.6f, 0.9f, 1.35f, d * 0.6f);
        return [.. list];
    }

    /// <summary>Ein gedrehter Quader aus Mitte und drei halben Kanten als <see cref="ModelBox"/> (dreht erst um X, dann Y, dann Z).</summary>
    public static ModelBox Turned(Vector3 at, Vector3 x, Vector3 y, Vector3 z, int tile)
    {
        float hx = x.Length(), hy = y.Length(), hz = z.Length();
        Vector3 a = x / hx, b = y / hy, c = z / hz;
        // Spalten der Drehung R = Rz·Ry·Rx (so rechnet Models.Rotate): a = R·ex, b = R·ey, c = R·ez
        if (Vector3.Dot(Vector3.Cross(a, b), c) < 0) c = -c;
        float sy = System.Math.Clamp(-a.Z, -1f, 1f), ry = System.MathF.Asin(sy), rx, rz;
        if (System.MathF.Abs(sy) < 0.9995f) (rx, rz) = (System.MathF.Atan2(b.Z, c.Z), System.MathF.Atan2(a.Y, a.X));
        else (rx, rz) = (System.MathF.Atan2(-c.Y, b.Y), 0);
        const float deg = 180 / System.MathF.PI;
        return new ModelBox(at.X - hx, at.Y - hy, at.Z - hz, at.X + hx, at.Y + hy, at.Z + hz, tile, RotX: rx * deg, RotY: ry * deg, RotZ: rz * deg, Ox: at.X, Oy: at.Y, Oz: at.Z);
    }
}
