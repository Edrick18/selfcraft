using System.Numerics;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Aussehen der Pilze (<see cref="ShroomLooks"/>, <c>Models.Mushrooms.cs</c>). Name und Wirkung der Arten können je Welt verschieden sein, am Aussehen erkennt man sie immer wieder:
/// Deshalb müssen sich alle 45 schon aus der Entfernung unterscheiden.
/// </summary>
public static class MushroomLookTests
{
    [Test]
    public static void EveryKindHasItsOwnBody()
    {
        var caps = new HashSet<string>();
        double sum = 0;
        foreach (var kind in Mushrooms.All)
        {
            var look = ShroomLooks.Of(kind);
            Assert.True(look.Least >= 1 && look.Most >= look.Least, $"{kind.Key}: Zahl je Gruppe");
            Assert.True(caps.Add(string.Join(",", TextureAtlas.BuildTileRgba(ShroomParts.Cap(kind)))), $"{kind.Key}: eine eigene Haut");
            var shapes = new HashSet<string>();
            int boxes = 0;
            for (int v = 0; v < Models.MushroomPatches; v++)
            {
                var patch = Models.MushroomPatch(kind.Id, v);
                boxes += patch.Count;
                Assert.True(patch.Count is >= 7 and <= 60, $"{kind.Key} {v}: ein Körper, aber sparsam ({patch.Count} Quader)");
                Assert.True(patch.All(b => ShroomParts.IsTile(b.Tile) && (b.TopTile < 0 || ShroomParts.IsTile(b.TopTile))), $"{kind.Key} {v}: nur Kacheln der Pilze");
                var far = Models.MushroomPatch(kind.Id, v, far: true);
                var (fine, plain) = (Models.Bounds(patch), Models.Bounds(far));
                Assert.True(far.Count is >= 1 and <= 3 && far.All(b => ShroomParts.IsTile(b.Tile)), $"{kind.Key} {v}: aus der Ferne höchstens drei Quader ({far.Count})");
                Assert.True(plain.X0 > fine.X0 - 0.1f && plain.X1 < fine.X1 + 0.1f && plain.Z0 > fine.Z0 - 0.1f && plain.Z1 < fine.Z1 + 0.1f && plain.Y0 > fine.Y0 - 0.06f
                    && plain.Y1 < fine.Y1 + 0.06f && plain.Y1 - plain.Y0 > (fine.Y1 - fine.Y0) * 0.4f, $"{kind.Key} {v}: am selben Platz und etwa gleich groß ({plain} statt {fine})");
                shapes.Add(string.Join(";", patch.Select(b => $"{b.X0:0.0} {b.Y1:0.0} {b.Z1:0.0}")));
                // gedreht und gesetzt: Er bleibt bei seinem Block, wächst nicht in den Boden und nicht durch den Stamm
                for (int side = 0; side < (kind.OnTrunk ? 4 : 1); side++)
                {
                    var mesh = new MeshData();
                    Models.EmitMushroom(mesh, (ushort)(kind.Id + side), v, 0, 0, 0, (_, _, _, _, _, _) => (1, 0));
                    var (x0, x1) = Span(mesh, 0);
                    var (y0, y1) = Span(mesh, 1);
                    var (z0, z1) = Span(mesh, 2);
                    Assert.True(x0 > -0.2f && z0 > -0.2f && x1 < 1.2f && z1 < 1.2f && y0 > (kind.OnTrunk ? -0.3f : -0.1f) && y1 < (kind.OnTrunk ? 1.25f : 0.85f),
                        $"{kind.Key} {v}/{side}: bleibt an seinem Platz ({x0:0.00} {y0:0.00} {z0:0.00} bis {x1:0.00} {y1:0.00} {z1:0.00})");
                }
            }
            Assert.Equal(Models.MushroomPatches, shapes.Count, $"{kind.Key}: jede Gruppe steht anders");
            sum += boxes / (double)Models.MushroomPatches;
        }
        Assert.True(sum / Mushrooms.All.Count <= 40, $"im Mittel {sum / Mushrooms.All.Count:0.0} Quader je Gruppe");
    }

    /// <summary>Von wo bis wo ein Netz entlang einer Achse reicht (Blöcke).</summary>
    private static (float From, float To) Span(MeshData mesh, int axis)
    {
        var along = mesh.Positions.Where((_, i) => i % 3 == axis).ToArray();
        return (along.Min(), along.Max());
    }

    [Test]
    public static void NoTwoKindsLookAlikeFromFiveBlocks()
    {
        var all = Mushrooms.All;
        var sights = new ShroomSight[all.Count];
        Parallel.For(0, all.Count, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i => sights[i] = new ShroomSight(all[i]));
        var alike = new List<string>();
        for (int a = 0; a < all.Count; a++)
        {
            Assert.True(sights[a].Share is > 0.04 and < 0.7, $"{all[a].Key}: aus der Entfernung zu sehen, ohne den Block zu füllen ({sights[a].Share:0.00})");
            for (int b = a + 1; b < all.Count; b++)
                if (ShroomSight.Apart(sights[a], sights[b]) is var (color, shape) && color + shape < LeastApart) alike.Add($"{all[a].Key} und {all[b].Key} (Farbe {color:0.00}, Umriss {shape:0.00})");
        }
        Assert.True(alike.Count == 0, "zu ähnlich: " + string.Join("; ", alike));
    }

    /// <summary>In der Hand, im Fach, auf dem Tisch und am Boden liegt ein Stück, wie man es schneidet: Nichts daran schwebt lose daneben.</summary>
    [Test]
    public static void WhatOneHoldsHangsTogether()
    {
        var loose = new List<string>();
        foreach (var kind in Mushrooms.All)
        {
            var solids = Models.ItemForm(kind.Id)!.Select(b => new Solid(b)).ToArray();
            var part = new int[solids.Length];
            int parts = 0;
            for (int first = 0; first < solids.Length; first++)
            {
                if (part[first] != 0) continue;
                part[first] = ++parts;
                var open = new Stack<int>([first]);
                while (open.TryPop(out int at))
                    for (int i = 0; i < solids.Length; i++)
                        if (part[i] == 0 && solids[at].Meets(solids[i])) { part[i] = parts; open.Push(i); }
            }
            if (parts > 1) loose.Add($"{kind.Key} ({parts} Teile: {string.Join(" + ", part.GroupBy(n => n).Select(g => g.Count()))} Quader)");
        }
        Assert.True(loose.Count == 0, $"{loose.Count} Arten fallen in der Hand auseinander: " + string.Join("; ", loose));
    }

    /// <summary>Ein Quader mit seiner Drehung (Pixel): Mitte und die drei halben Kanten.</summary>
    private readonly struct Solid
    {
        /// <summary>So weit (Pixel) dürfen zwei Quader auseinander sein und gelten noch als Berührung; <c>Models.Separate</c> rückt sie gegen Flimmern etwas auseinander.</summary>
        private const float Touch = 0.05f;

        private readonly Vector3 _mid, _x, _y, _z;

        public Solid(ModelBox b)
        {
            const float rad = MathF.PI / 180;
            var about = new Vector3(b.Ox, b.Oy, b.Oz);
            var turn = Matrix4x4.CreateRotationX(b.RotX * rad) * Matrix4x4.CreateRotationY(b.RotY * rad) * Matrix4x4.CreateRotationZ(b.RotZ * rad);
            _mid = Vector3.Transform(new Vector3(b.X0 + b.X1, b.Y0 + b.Y1, b.Z0 + b.Z1) / 2 - about, turn) + about;
            _x = Vector3.TransformNormal(new((b.X1 - b.X0) / 2, 0, 0), turn);
            _y = Vector3.TransformNormal(new(0, (b.Y1 - b.Y0) / 2, 0), turn);
            _z = Vector3.TransformNormal(new(0, 0, (b.Z1 - b.Z0) / 2), turn);
        }

        /// <summary>Ob sich zwei Quader berühren oder durchdringen: Zwischen ihnen passt in keiner Richtung ihrer Flächen und Kantenpaare eine Ebene hindurch.</summary>
        public bool Meets(Solid other)
        {
            ReadOnlySpan<Vector3> mine = [_x, _y, _z], its = [other._x, other._y, other._z];
            foreach (var a in mine) if (Apart(other, a)) return false;
            foreach (var b in its) if (Apart(other, b)) return false;
            foreach (var a in mine) foreach (var b in its) if (Apart(other, Vector3.Cross(a, b))) return false;
            return true;
        }

        private bool Apart(Solid other, Vector3 along)
        {
            float length = along.Length();
            if (length < 1e-3f) return false; // gleich gerichtete Kanten
            along /= length;
            return MathF.Abs(Vector3.Dot(other._mid - _mid, along)) > Reach(along) + other.Reach(along) + Touch;
        }

        private float Reach(Vector3 along) => MathF.Abs(Vector3.Dot(_x, along)) + MathF.Abs(Vector3.Dot(_y, along)) + MathF.Abs(Vector3.Dot(_z, along));
    }

    /// <summary>So verschieden müssen zwei Arten sein (Farbe und Umriss je 0 bis 1); darunter hält man sie im Vorbeigehen für dieselbe.</summary>
    private const double LeastApart = 0.7;
}
