using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Zeichnet das kleine Leben am Wasser (<see cref="SmallLife"/>): je Art ein MultiMesh. Dazu Schwebteilchen vor den Augen, solange der Kopf unter
/// Wasser ist.
/// </summary>
public partial class SmallLifeRenderer : Node3D
{
    private const int Stride = 20; // 12 Lage, 4 Farbe, 4 eigene Werte
    private const int SpeckCount = 230, MostFry = 5 * 21, MostStriders = 4 * 7, MostDragonflies = 4;

    private static readonly Color[] FryColors = [new(0.62f, 0.64f, 0.56f), new(0.52f, 0.5f, 0.36f), new(0.5f, 0.58f, 0.6f)];
    private static readonly Color[] DragonflyColors = [new(0.25f, 0.33f, 0.4f), new(0.32f, 0.38f, 0.2f), new(0.48f, 0.27f, 0.17f)];

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly SmallLife _life = new(23);
    private readonly Dictionary<SmallKind, (MultiMesh Mesh, float[] Buffer, MultiMeshInstance3D Node)> _layers = [];
    private readonly MultiMeshInstance3D _specks;
    private readonly Dictionary<SmallThing, (BlockPos At, float Sky, float Block)> _light = [];
    private Vec3d _drift, _last;
    private int _lightTurn;

    public SmallLifeRenderer(GameClient client, WorldRenderer renderer)
    {
        _client = client;
        _renderer = renderer;
        Layer(SmallKind.Fry, FryMesh(), MostFry);
        Layer(SmallKind.Strider, StriderMesh(), MostStriders);
        Layer(SmallKind.Dragonfly, DragonflyMesh(), MostDragonflies);
        Layer(SmallKind.Bubble, new QuadMesh { Size = Vector2.One, Material = BlockMaterials.Specks }, SmallLife.MostBubbles);
        _specks = SpeckCloud();
        AddChild(_specks);
        _life.Popped += at => { if (!Underwater) Ripples.Add(at, 0.22f); };
    }

    /// <summary>Augen des Spielers, ob sie unter Wasser sind, Tageshelligkeit, Lufttemperatur und Regen.</summary>
    public required Func<Vec3d> Eye { get; init; }
    public bool Underwater { get; set; }
    public float Daylight { get; set; } = 1;
    public float Rain { get; set; }

    /// <summary>Für den Probelauf: was gerade ringsum lebt.</summary>
    public SmallLife Life => _life;

    private void Layer(SmallKind kind, Mesh mesh, int most)
    {
        var multi = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = mesh };
        multi.InstanceCount = most;
        multi.VisibleInstanceCount = 0;
        var node = Everywhere(multi);
        AddChild(node);
        _layers[kind] = (multi, new float[most * Stride], node);
    }

    internal static MultiMeshInstance3D Everywhere(MultiMesh multi) => new()
    {
        Multimesh = multi,
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        CustomAabb = new Aabb(new Vector3(-4096, -4096, -4096), new Vector3(8192, 8192, 8192)),
    };

    private static MultiMeshInstance3D SpeckCloud()
    {
        var multi = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = new QuadMesh { Size = Vector2.One, Material = BlockMaterials.Specks } };
        multi.InstanceCount = SpeckCount;
        var rng = new Random(5);
        for (int i = 0; i < SpeckCount; i++)
        {
            float size = 0.008f + 0.02f * (float)Math.Pow(rng.NextDouble(), 3);
            multi.SetInstanceTransform(i, new Transform3D(Basis.Identity.Scaled(Vector3.One * size), Vector3.Zero));
            multi.SetInstanceCustomData(i, new Color((float)rng.NextDouble(), (float)rng.NextDouble(), (float)rng.NextDouble(), 0));
        }
        var node = Everywhere(multi);
        node.Visible = false;
        return node;
    }

    public override void _Process(double delta)
    {
        var eye = Eye();
        double pace = delta > 1e-4 ? (eye - _last).Length / delta : 0;
        _last = eye;
        _lightTurn = 0;
        _life.Step(_client.World, delta, eye, Math.Min(pace, 8), Underwater, Daylight, _client.Stats?.Temperature ?? 10, Rain);

        Span<int> count = stackalloc int[4];
        foreach (var t in _life.Things)
        {
            var (_, buffer, _) = _layers[t.Kind];
            int i = count[(int)t.Kind];
            if ((i + 1) * Stride > buffer.Length) continue;
            count[(int)t.Kind]++;
            var (sky, block) = t.Kind == SmallKind.Bubble ? (1f, 0f) : LightOf(t);
            float size = t.Size * (t.Shown * (2 - t.Shown));
            if (t.Kind == SmallKind.Bubble) size *= (float)Math.Clamp(((t.At - eye).Length - 0.45) / 0.6, 0, 1); // die eigene Atemluft nimmt nicht die Sicht
            var basis = Basis.FromEuler(new Vector3(t.Pitch, t.Yaw, 0)).Scaled(Vector3.One * Math.Max(size, 1e-4f));
            Write(buffer, i * Stride, basis, _renderer.ToLocal(t.At), t.Kind switch
            {
                SmallKind.Fry => FryColors[t.Look],
                SmallKind.Dragonfly => DragonflyColors[t.Look],
                _ => Colors.White,
            }, sky, block, t.Phase, t.Kind == SmallKind.Bubble ? 1 : 7 + 9 * (float)Math.Min(1.5, t.Velocity.Length));
        }
        foreach (var (kind, (multi, buffer, node)) in _layers)
        {
            int n = count[(int)kind];
            node.Visible = n > 0;
            if (n > 0) multi.Buffer = buffer;
            multi.VisibleInstanceCount = n;
        }
        if (_light.Count > 400) _light.Clear();

        _specks.Visible = Underwater;
        if (!Underwater) return;
        // treiben mit der Strömung, sonst kaum merklich
        _drift += (Waters.CurrentIn(_client.World, eye.ToBlockPos()) + new Vec3d(0.03, -0.012, 0.02)) * delta;
        BlockMaterials.Specks.Put("speck_drift", new Vector3((float)(_drift.X % 1100), (float)(_drift.Y % 1100), (float)(_drift.Z % 1100)));
    }

    /// <summary>Licht an der Stelle, 0 bis 1; neu gesucht, wenn es den Block wechselt, höchstens zwei Suchen je Bild.</summary>
    private (float Sky, float Block) LightOf(SmallThing t)
    {
        var at = t.At.ToBlockPos();
        bool known = _light.TryGetValue(t, out var have);
        if (known && have.At == at || known && _lightTurn > 1) return (have.Sky, have.Block);
        if (!known && _lightTurn > 1) return (1, 0);
        _lightTurn++;
        var (sky, block) = _client.World.IsLoaded(at.X, at.Y, at.Z) ? LightRegion.At(_client.World, at.X, at.Y, at.Z) : (15, 0);
        _light[t] = (at, sky / 15f, block / 15f);
        return (sky / 15f, block / 15f);
    }

    internal static void Write(float[] b, int o, Basis m, Vector3 at, Color color, float x, float y, float z, float w)
    {
        b[o] = m.X.X; b[o + 1] = m.Y.X; b[o + 2] = m.Z.X; b[o + 3] = at.X;
        b[o + 4] = m.X.Y; b[o + 5] = m.Y.Y; b[o + 6] = m.Z.Y; b[o + 7] = at.Y;
        b[o + 8] = m.X.Z; b[o + 9] = m.Y.Z; b[o + 10] = m.Z.Z; b[o + 11] = at.Z;
        b[o + 12] = color.R; b[o + 13] = color.G; b[o + 14] = color.B; b[o + 15] = 1;
        b[o + 16] = x; b[o + 17] = y; b[o + 18] = z; b[o + 19] = w;
    }

    // ---------------- Netze ----------------

    /// <summary>Sammelt Quader; UV.x sagt dem Shader, was sich bewegt.</summary>
    internal sealed class Boxes
    {
        private readonly List<Vector3> _points = [], _normals = [];
        private readonly List<Color> _colors = [];
        private readonly List<Vector2> _uvs = [];

        public Boxes Add(Vector3 center, Vector3 size, Color top, Color below, float moves = 0, float slices = 1)
        {
            // längs in Scheiben, damit sich der Fisch biegen kann
            for (int s = 0; s < (int)slices; s++)
            {
                float deep = size.Z / slices, z = center.Z - size.Z / 2 + deep * (s + 0.5f);
                Box(new Vector3(center.X, center.Y, z), new Vector3(size.X, size.Y, deep), top, below, moves);
            }
            return this;
        }

        private void Box(Vector3 c, Vector3 size, Color top, Color below, float moves)
        {
            var h = size / 2;
            foreach (var n in (Vector3[])[Vector3.Up, Vector3.Down, Vector3.Left, Vector3.Right, Vector3.Forward, Vector3.Back])
            {
                var u = n.Y != 0 ? Vector3.Right : Vector3.Up;
                var v = n.Cross(u);
                Vector3[] corner = [c + (n - u - v) * h, c + (n + u - v) * h, c + (n + u + v) * h, c + (n - u + v) * h];
                foreach (int i in (int[])[0, 2, 1, 0, 3, 2])
                {
                    _points.Add(corner[i]);
                    _normals.Add(n);
                    _colors.Add(corner[i].Y > c.Y ? top : below);
                    _uvs.Add(new Vector2(moves, 0));
                }
            }
        }

        public ArrayMesh Build(Material? stuff = null)
        {
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = _points.ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
            arrays[(int)Mesh.ArrayType.Color] = _colors.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV] = _uvs.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            mesh.SurfaceSetMaterial(0, stuff ?? BlockMaterials.SmallLife);
            return mesh;
        }
    }

    /// <summary>Jungfisch, einen Block lang (die Größe macht das Teilchen), Maul nach −Z: heller Bauch, dunkler Rücken, Schwanzflosse.</summary>
    private static ArrayMesh FryMesh() => new Boxes()
        .Add(new(0, 0, -0.02f), new(0.15f, 0.25f, 0.56f), new(0.62f, 0.62f, 0.62f), new(1.25f, 1.25f, 1.2f), 1, 4)
        .Add(new(0, 0.005f, -0.37f), new(0.12f, 0.17f, 0.16f), new(0.6f, 0.6f, 0.6f), new(1.2f, 1.2f, 1.15f), 1)
        .Add(new(0, 0, 0.33f), new(0.07f, 0.12f, 0.16f), new(0.7f, 0.7f, 0.7f), new(1, 1, 1), 1)
        .Add(new(0, 0, 0.45f), new(0.025f, 0.27f, 0.13f), new(0.8f, 0.8f, 0.8f), new(0.8f, 0.8f, 0.8f), 1)
        .Add(new(0, 0.035f, -0.36f), new(0.135f, 0.05f, 0.05f), new(0.1f, 0.1f, 0.1f), new(0.1f, 0.1f, 0.1f), 1) // Augen
        .Build();

    /// <summary>Wasserläufer in Blöcken: schmaler dunkler Leib, vier lange Beine auf der Fläche, zwei kurze vorn.</summary>
    private static ArrayMesh StriderMesh()
    {
        Color dark = new(0.16f, 0.14f, 0.11f), leg = new(0.2f, 0.17f, 0.13f);
        var b = new Boxes().Add(new(0, 0.022f, 0), new(0.014f, 0.011f, 0.075f), dark, dark);
        foreach (int s in (int[])[-1, 1])
        {
            b.Add(new(s * 0.032f, 0.013f, -0.012f), new(0.056f, 0.0035f, 0.004f), leg, leg);
            b.Add(new(s * 0.061f, 0.005f, -0.03f), new(0.0036f, 0.0036f, 0.04f), leg, leg);
            b.Add(new(s * 0.03f, 0.0135f, 0.016f), new(0.052f, 0.0034f, 0.004f), leg, leg);
            b.Add(new(s * 0.057f, 0.005f, 0.036f), new(0.0035f, 0.0035f, 0.044f), leg, leg);
            b.Add(new(s * 0.011f, 0.011f, -0.046f), new(0.0036f, 0.004f, 0.022f), leg, leg);
        }
        return b.Build();
    }

    /// <summary>Libelle in Blöcken: Kopf, Brust, langer Hinterleib und vier Flügel.</summary>
    private static ArrayMesh DragonflyMesh()
    {
        Color body = Colors.White, dark = new(0.55f, 0.55f, 0.55f), wing = Colors.White;
        var b = new Boxes()
            .Add(new(0, 0, -0.052f), new(0.026f, 0.02f, 0.018f), dark, dark)
            .Add(new(0, 0, -0.028f), new(0.02f, 0.022f, 0.034f), body, dark)
            .Add(new(0, 0.001f, 0.042f), new(0.0095f, 0.0095f, 0.108f), body, dark)
            .Add(new(0, 0.001f, 0.1f), new(0.0115f, 0.0115f, 0.014f), dark, dark);
        foreach (int s in (int[])[-1, 1])
        {
            b.Add(new(s * 0.05f, 0.013f, -0.036f), new(0.086f, 0.0015f, 0.019f), wing, wing, 2);
            b.Add(new(s * 0.047f, 0.011f, -0.012f), new(0.08f, 0.0015f, 0.023f), wing, wing, 2);
        }
        return b.Build();
    }
}
