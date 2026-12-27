using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Players;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

/// <summary>
/// Die Taschen an der Figur: der Rucksack auf dem Rücken, der Köcher schräg über der Schulter (neben einem Rucksack rechts daran), Korb oder Erztasche
/// links und Umhängetasche rechts hinten an der Hüfte, der Werkzeuggürtel um die Hüfte. Je Stelle zeigt sich nur die erste Tasche. Alles legt sich auf das,
/// was die Figur dort trägt: Der Abstand wird an den fertigen Klötzchen gemessen, darum steckt nichts in Rüstung oder Umhang.
/// </summary>
internal static partial class PlayerShapes
{
    /// <summary>Wo eine Tasche hängt: die Form aus <see cref="Models.BagWorn"/>, ihre Mitte im Rahmen des Rumpfs, Neigung um die Achse nach hinten, Größe.</summary>
    public readonly record struct HungBag(ushort Id, Vector3 At, float Tilt, float Scale);

    private static readonly Color StrapLeather = new(0.33f, 0.22f, 0.14f), StrapDark = new(0.2f, 0.21f, 0.22f), BeltHide = new(0.4f, 0.27f, 0.17f), BeltCopper = new(0.62f, 0.41f, 0.29f);

    /// <summary>
    /// Wie weit das, was die Figur trägt, in eine Richtung reicht (Achse 0 X, 1 Y, 2 Z), gemessen in einem Kasten über die beiden anderen Achsen.
    /// Die Arme zählen nicht mit, sie schwingen daran vorbei. <paramref name="least"/>: mindestens so weit.
    /// </summary>
    private static float Reach(List<Cuboid> body, BodyBuild build, int axis, int sign, Vector3 from, Vector3 to, float least, float ceiling = float.MaxValue)
    {
        float far = least;
        foreach (var c in body)
        {
            if (c.Bone is Bone.ShoulderLeft or Bone.ShoulderRight) continue;
            var rest = c.Bone switch
            {
                Bone.Body => Vector3.Zero,
                Bone.KneeRight => JointAt(Bone.HipRight, build) + JointAt(c.Bone, build),
                Bone.KneeLeft => JointAt(Bone.HipLeft, build) + JointAt(c.Bone, build),
                _ => JointAt(c.Bone, build),
            };
            Vector3 min = c.Min + rest, max = c.Max + rest;
            bool inside = true;
            for (int k = 0; k < 3; k++) inside &= k == axis || max[k] > from[k] && min[k] < to[k];
            float edge = sign > 0 ? max[axis] : -min[axis];
            if (inside && edge <= ceiling) far = MathF.Max(far, edge);
        }
        return far;
    }

    /// <summary>Riemen und Gürtel als Klötzchen, dazu die Taschen, die als ganze Form an der Figur hängen.</summary>
    public static (List<HungBag> Hung, List<Cuboid> Straps) Bags(List<Cuboid> body, BodyBuild build, IReadOnlyList<ushort> worn)
    {
        var f = FrameOf(build);
        var hung = new List<HungBag>();
        var b = new Builder();
        b.On(Bone.Body, Vector3.Zero);
        ushort First(BagSpot spot) => worn.FirstOrDefault(id => Selfcraft.Core.Items.Bags.Of(id)?.Spot == spot);
        ushort back = First(BagSpot.Back), quiver = First(BagSpot.Quiver), side = First(BagSpot.Side), shoulder = First(BagSpot.Shoulder), belt = First(BagSpot.Belt);

        float Rear(float x0, float x1, float y0, float y1) => Reach(body, build, 2, 1, new Vector3(x0, y0, 0), new Vector3(x1, y1, 0), f.WaistDeep);
        float Fore(float x0, float x1, float y0, float y1) => Reach(body, build, 2, -1, new Vector3(x0, y0, 0), new Vector3(x1, y1, 0), f.WaistDeep);
        // Hut und Helm ragen über die Schultern, aber höher: Sie zählen für die Riemen nicht
        float Over(float x0, float x1, float z0, float z1) => Reach(body, build, 1, 1, new Vector3(x0, 0, z0), new Vector3(x1, 0, z1), 1.4f, ceiling: 1.6f);

        // Ein Riemen senkrecht vorn herunter, unter dem Arm durch und über die Schulter bis zum Rucksack; er folgt der Form in kurzen Stücken
        void Sling(float x, float low, Color color, float half)
        {
            const int steps = 6;
            for (int i = 0; i < steps; i++)
            {
                float y0 = Mathf.Lerp(low, 1.41f, i / (float)steps), y1 = Mathf.Lerp(low, 1.41f, (i + 1) / (float)steps), z = Fore(x - half, x + half, y0, y1);
                b.Box(x - half, x + half, y0 - 0.004f, y1 + 0.004f, -(z + 0.014f), -(z - 0.012f), color, 0.5f);
            }
            float up = low + 0.036f, edge = Reach(body, build, 0, 1, new Vector3(0, low, -0.1f), new Vector3(0, up, 0.1f), 0.1f), belly = Fore(0.1f, edge, low, up), spine = Rear(0.1f, edge, low, up);
            void Side(float x0, float x1, float z0, float z1) => b.Box(MathF.Min(x0, x1), MathF.Max(x0, x1), low, up, z0, z1, color, 0.5f);
            int s = MathF.Sign(x);
            Side(x, s * (edge + 0.012f), -(belly + 0.012f), -(belly - 0.012f));
            Side(s * (edge - 0.012f), s * (edge + 0.012f), -(belly - 0.012f), spine);
            Side(x, s * (edge + 0.012f), spine - 0.012f, spine + 0.012f);

            float front = Fore(x - half, x + half, 1.36f, 1.44f), behind = Rear(x - half, x + half, 1.36f, 1.44f);
            for (int i = 0; i < 4; i++)
            {
                float z0 = Mathf.Lerp(-front - 0.014f, behind + 0.014f, i / 4f), z1 = Mathf.Lerp(-front - 0.014f, behind + 0.014f, (i + 1) / 4f), y = Over(x - half, x + half, z0, z1);
                b.Box(x - half, x + half, MathF.Min(y - 0.014f, 1.4f), y + 0.014f, z0 - 0.003f, z1 + 0.003f, color, 0.5f);
            }
        }

        // Ein Riemen quer über Brust und Rücken von der einen Schulter zur anderen Hüfte, in Stufen wie alles an der Figur
        void Sash(int from, float hipX, Color color, bool behind)
        {
            const int steps = 11;
            const float half = 0.021f, top = 1.42f, low = 0.92f;
            float x0 = from * f.Chest * 0.52f;
            for (int i = 0; i < steps; i++)
            {
                float a = Mathf.Lerp(x0, hipX, i / (float)steps), c = Mathf.Lerp(x0, hipX, (i + 1) / (float)steps);
                float left = MathF.Min(a, c) - half, right = MathF.Max(a, c) + half, y1 = Mathf.Lerp(top, low, i / (float)steps) + 0.005f, y0 = Mathf.Lerp(top, low, (i + 1) / (float)steps) - 0.005f;
                float z = Fore(left, right, y0, y1);
                b.Box(left, right, y0, y1, -(z + 0.012f), -(z - 0.012f), color, 0.5f);
                if (!behind) continue;
                z = Rear(left, right, y0, y1);
                b.Box(left, right, y0, y1, z - 0.012f, z + 0.012f, color, 0.5f);
            }
            float front = Fore(x0 - half, x0 + half, 1.38f, 1.44f), rear = Rear(x0 - half, x0 + half, 1.38f, 1.44f);
            for (int i = 0; i < 4; i++)
            {
                float z0 = Mathf.Lerp(-front - 0.012f, rear + 0.012f, i / 4f), z1 = Mathf.Lerp(-front - 0.012f, rear + 0.012f, (i + 1) / 4f), y = Over(x0 - half, x0 + half, z0, z1);
                b.Box(x0 - half, x0 + half, MathF.Min(y - 0.012f, 1.4f), y + 0.012f, z0 - 0.003f, z1 + 0.003f, color, 0.5f);
            }
        }

        // Ein Gürtel um die Hüfte
        void Ring(float y0, float y1, Color color, float thick)
        {
            float wide = Reach(body, build, 0, 1, new Vector3(0, y0, -0.1f), new Vector3(0, y1, 0.1f), f.Hip), front = Fore(-0.2f, 0.2f, y0, y1), rear = Rear(-0.2f, 0.2f, y0, y1);
            b.Mid(wide + thick, y0, y1, -(front + thick), -(front - 0.01f), color, 0.5f);
            b.Mid(wide + thick, y0, y1, rear - 0.01f, rear + thick, color, 0.5f);
            b.Both(wide - 0.01f, wide + thick, y0, y1, -front, rear, color, 0.5f);
        }

        void Hang(ushort id, float x, float bottom, float rear, float scale, float tilt = 0)
        {
            var (low, _) = Models.BagBounds(id);
            hung.Add(new HungBag(id, new Vector3(x, bottom + 0.5f * scale, rear + 0.004f + (8 - low.Z) / 16 * scale), tilt, scale));
        }

        if (back != 0)
        {
            Hang(back, 0, 0.92f, Rear(-0.17f, 0.17f, 0.94f, 1.42f), 0.62f);
            var color = back == ItemIds.SyntheticPack ? StrapDark : StrapLeather;
            foreach (int s in (int[])[-1, 1]) Sling(s * f.Chest * 0.58f, 1.06f, color, 0.028f);
        }
        if (quiver != 0)
        {
            Sash(1, -f.Hip * 0.8f, StrapLeather, behind: back == 0);
            if (back == 0) Hang(quiver, 0.02f, 0.93f, Rear(-0.16f, 0.2f, 0.94f, 1.45f), 0.72f, -0.42f);
            else Hang(quiver, f.Chest * 0.9f, 0.98f, Rear(0.12f, 0.3f, 0.96f, 1.42f), 0.6f, -0.1f);
        }
        if (shoulder != 0)
        {
            Sash(-1, f.Hip * 0.8f, StrapLeather, behind: back == 0);
            Hang(shoulder, 0.14f, 0.62f, Rear(0.02f, 0.26f, 0.62f, 0.9f), 0.42f);
        }
        if (side != 0)
        {
            Hang(side, -0.14f, side is ItemIds.OreBag or ItemIds.SturdyOreBag ? 0.62f : 0.6f, Rear(-0.26f, -0.02f, 0.62f, 0.9f), 0.42f);
            if (belt == 0) Ring(0.9f, 0.925f, StrapLeather, 0.01f);
        }
        if (belt != 0) ToolBelt(b, Ring, Fore);
        return (hung, b.List);
    }

    /// <summary>Werkzeuggürtel: ein breiter Riemen mit Kupferschnalle, links eine Tasche mit Klappe, rechts zwei Schlaufen und eine Scheide.</summary>
    private static void ToolBelt(Builder b, Action<float, float, Color, float> ring, Func<float, float, float, float, float> fore)
    {
        ring(0.886f, 0.938f, BeltHide, 0.014f);
        float z = fore(-0.2f, 0.2f, 0.886f, 0.938f) + 0.014f;
        b.Mid(0.036f, 0.876f, 0.948f, -(z + 0.012f), -z + 0.004f, BeltCopper, 0.4f);
        b.Mid(0.02f, 0.892f, 0.932f, -(z + 0.015f), -z, BeltHide.Darkened(0.35f), 0.4f);
        b.Mid(0.005f, 0.884f, 0.94f, -(z + 0.019f), -z, BeltCopper, 0.4f);
        b.Box(-0.19f, -0.09f, 0.806f, 0.918f, -(z + 0.046f), -z + 0.02f, BeltHide, 0.6f);
        b.Box(-0.196f, -0.084f, 0.872f, 0.926f, -(z + 0.052f), -z + 0.02f, BeltHide.Darkened(0.2f), 0.6f);
        b.Box(-0.146f, -0.134f, 0.876f, 0.888f, -(z + 0.057f), -z, Brass, 0);
        foreach (float x in (float[])[0.074f, 0.112f])
        {
            b.Box(x, x + 0.028f, 0.866f, 0.922f, -(z + 0.03f), -(z + 0.022f), BeltHide.Darkened(0.25f), 0.5f);
            b.Box(x, x + 0.006f, 0.866f, 0.922f, -(z + 0.026f), -z + 0.004f, BeltHide.Darkened(0.25f), 0.5f);
            b.Box(x + 0.022f, x + 0.028f, 0.866f, 0.922f, -(z + 0.026f), -z + 0.004f, BeltHide.Darkened(0.25f), 0.5f);
        }
        b.Box(0.156f, 0.196f, 0.79f, 0.93f, -(z + 0.024f), -z + 0.012f, BeltHide.Darkened(0.12f), 0.6f);
        b.Box(0.152f, 0.2f, 0.9f, 0.916f, -(z + 0.028f), -z + 0.012f, Leather, 0.4f);
    }
}

public sealed partial class PlayerModel
{
    private ushort[] _bags = new ushort[Inventory.BagSlots];
    private readonly List<MeshInstance3D> _hung = new();
    private Node3D? _bagRoot;

    private static readonly Dictionary<ushort, ArrayMesh> BagMeshes = new();

    /// <summary>Welche Taschen die Figur gerade trägt, je Taschenplatz (0 = keine).</summary>
    public IReadOnlyList<ushort> BagsShown => _bags;

    /// <summary>Die Taschen in den vier Taschenplätzen anlegen; baut die Figur nur bei einer Änderung neu.</summary>
    public void SetBags(IReadOnlyList<ushort> bags)
    {
        if (_bags.SequenceEqual(bags)) return;
        _bags = [.. bags];
        Apply(Look);
    }

    /// <summary>Im Sitzen und Liegen hat man die Taschen abgelegt: Sie steckten sonst in Lehne, Bordwand oder Bett.</summary>
    public void CarryBags(bool on)
    {
        if (_bagRoot is not null && _bagRoot.Visible != on) _bagRoot.Visible = on;
    }

    private void HangBags(List<Cuboid> shape)
    {
        _hung.Clear(); // die Knoten selbst hat Apply schon mit allen anderen entfernt
        if (_mannequin || _headless || _bags.All(b => b == 0)) return;
        if (_bagRoot is null) _trunk.AddChild(_bagRoot = new Node3D());
        var (hung, straps) = PlayerShapes.Bags(shape, Look.Build, _bags);
        foreach (var strap in straps) Piece(strap, _bagRoot);
        foreach (var bag in hung)
        {
            var node = new MeshInstance3D
            {
                Mesh = BagMesh(bag.Id),
                Transform = new Transform3D(new Basis(Vector3.Back, bag.Tilt).Scaled(Vector3.One * bag.Scale), bag.At),
            };
            ItemMeshes.SetHeldLight(node, _brightness);
            _bagRoot.AddChild(node);
            _hung.Add(node);
            _meshes.Add(node);
        }
    }

    private static ArrayMesh BagMesh(ushort id)
    {
        if (BagMeshes.TryGetValue(id, out var mesh)) return mesh;
        mesh = new ArrayMesh();
        BlockMaterials.AddSurfaces(mesh, Models.BagWorn(id));
        return BagMeshes[id] = mesh;
    }
}
