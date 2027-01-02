using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>Zeichnet die Heißluftballone: Korb, Rahmen, Brenner, Sandsäcke, Anker mit Seil, und die Hülle, wie sie sich füllt, fährt und wieder zusammenfällt.</summary>
public partial class BalloonRenderer : Node3D
{
    private const float SeenFrom = 420, FineFrom = 110;

    /// <summary>So hoch über dem Korbboden sitzt der Rahmen mit dem Brenner (Blöcke), und so weit unter ihm hängt der Griff des Blasebalgs.</summary>
    public const float FrameAt = 36 / 16f, HandleBelow = 7.6f / 16;

    private sealed class Shown
    {
        public required Node3D Root, Hang;
        public required MeshInstance3D Basket, Frame, Burner, Flame, Anchor, Rope, Lines, Cloth;
        public required ShaderMaterial FlameStuff;
        public MeshInstance3D[] Bags = [];
        public ShaderMaterial? Stuff;
        public (int Cloth, byte Base, byte Trim, EnvelopePattern Pattern) Wears;
        public float Built = -1, LinesBuilt = -1, Fire, Pump;
        public Vec3d GroundOf;
        public float[]? Ground;
        public (float, float) Light = (-1, -1);
        public Vec3d? RopeTo;
        public Vec3d RopeFrom;
        public Vector3 Lean;
        public double Smoked;
    }

    private static ArrayMesh? _basket, _frame, _burner, _bag, _anchor, _flame;

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly Dictionary<int, Shown> _shown = new();
    private readonly Shader _clothShader = new() { Code = BalloonCloth.Code }, _flameShader = new() { Code = FlameCode };
    private readonly StandardMaterial3D _cord = new() { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, CullMode = BaseMaterial3D.CullModeEnum.Disabled, Roughness = 1 };
    private double _time;

    public BalloonRenderer(GameClient client, WorldRenderer renderer) => (_client, _renderer) = (client, renderer);

    /// <summary>Tageshelligkeit 0 bis 1.</summary>
    public required Func<float> Daylight { get; init; }

    /// <summary>Warme Luft und Funken über einem brennenden Brenner.</summary>
    public Action<Vec3d>? Smokes { get; init; }

    /// <summary>Für den Probelauf: gezeichnete Ballone und wie weit ihre Hüllen stehen.</summary>
    public IEnumerable<(int Id, float Built)> Drawn => _shown.Select(p => (p.Key, p.Value.Built));

    /// <summary>Zieht jemand am Blasebalg? Wie weit der Griff dieses Ballons gerade unten ist (0 bis 1).</summary>
    public float PumpOf(int id) => _shown.TryGetValue(id, out var s) ? s.Pump : 0;

    /// <summary>Wohin sich der Korb gerade neigt: was im Korb steht, neigt sich mit.</summary>
    public Basis BasisOf(Balloon b) => _shown.TryGetValue(b.Id, out var s) ? s.Root.Basis : new Basis(Vector3.Up, (float)b.Yaw);

    public IEnumerable<(Sound Sound, Vec3d At, float Gain)> Running
    {
        get
        {
            foreach (var b in _client.Balloons)
            {
                var at = b.Position + new Vec3d(0, 3, 0);
                if (b.Burning) yield return (Sound.LoopBurner, at, 1);
                if (b.Vented && b.Fill > 0.2) yield return (Sound.LoopVent, b.Position + new Vec3d(0, 8, 0), 0.9f);
            }
        }
    }

    /// <summary>Licht der Brenner für Figuren und Tiere in der Nähe.</summary>
    public IEnumerable<(Vec3d At, int Level)> Fires => _client.Balloons.Where(b => b.Burning).Select(b => (b.Position + new Vec3d(0, 2.6, 0), 13));

    private static ArrayMesh Solid(IReadOnlyList<ModelBox> boxes)
    {
        var m = new MeshData();
        Models.Emit(m, boxes, 0, 0, 0, 1, 0);
        return BlockMaterials.BoatMesh(m);
    }

    public override void _ExitTree() => (_basket, _frame, _burner, _bag, _anchor, _flame) = (null, null, null, null, null, null);

    private static MeshInstance3D Part(Node3D root, float seen = SeenFrom)
    {
        var node = new MeshInstance3D { VisibilityRangeEnd = seen };
        root.AddChild(node);
        return node;
    }

    private Shown Make()
    {
        var root = new Node3D();
        AddChild(root);
        var hang = new Node3D();
        root.AddChild(hang);
        var stuff = new ShaderMaterial { Shader = _flameShader };
        var s = new Shown
        {
            Root = root, Hang = hang, Basket = Part(root), Frame = Part(root, 260), Burner = Part(root, 260), Flame = Part(root), Anchor = Part(this, 160), Rope = Part(this, 260), Lines = Part(root, 260), Cloth = Part(hang), FlameStuff = stuff,
        };
        s.Basket.Mesh = _basket ??= Solid(Models.BalloonBasket());
        s.Frame.Mesh = _frame ??= Solid(Models.BalloonFrame());
        s.Burner.Mesh = _burner ??= Solid(Models.BalloonBurner());
        s.Anchor.Mesh = _anchor ??= Solid(Models.BalloonAnchor());
        s.Flame.Mesh = _flame ??= FlameMesh();
        s.Flame.MaterialOverride = stuff;
        s.Flame.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        s.Burner.Position = s.Flame.Position = new Vector3(0, FrameAt, 0);
        return s;
    }

    private void Free(Shown s)
    {
        s.Root.QueueFree();
        s.Anchor.QueueFree();
        s.Rope.QueueFree();
    }

    public override void _Process(double delta)
    {
        _time += delta;
        if (_shown.Count > 0)
            foreach (int gone in _shown.Keys.Where(id => _client.BalloonOf(id) is null).ToList())
            {
                Free(_shown[gone]);
                _shown.Remove(gone);
            }
        foreach (var b in _client.Balloons) Show(b, (float)Math.Min(delta, 0.1));
    }

    private void Show(Balloon b, float dt)
    {
        if (!_shown.TryGetValue(b.Id, out var s)) _shown[b.Id] = s = Make();
        float fill = b.Cloth == 0 ? 0 : (float)b.Fill;

        // im Flug schwingt der Korb sacht unter der Hülle und neigt sich, wenn er schneller wird
        var want = b.Grounded || fill < 1 ? Vector3.Zero : new Vector3((float)Math.Sin(_time * 0.62 + b.Id) * 0.014f, 0, (float)Math.Sin(_time * 0.47 + b.Id * 2) * 0.014f);
        s.Lean = s.Lean.Lerp(want, Math.Min(1, 2 * dt));
        s.Root.Transform = new Transform3D(Basis.FromEuler(new Vector3(s.Lean.X, 0, s.Lean.Z)) * new Basis(Vector3.Up, (float)b.Yaw), _renderer.ToLocal(b.Position));

        s.Frame.Visible = s.Burner.Visible = b.Burner;
        s.Fire = Mathf.MoveToward(s.Fire, b.Burning ? 1 : 0, dt * 3.5f);
        s.Pump = b.Burning ? 0.5f - 0.5f * MathF.Cos((float)_time * MathF.Tau * 1.25f) : Mathf.MoveToward(s.Pump, 0, dt * 3);
        ShowFlame(b, s);
        ShowBags(b, s);
        ShowCloth(b, s, fill);
        ShowAnchor(b, s);

        var cell = (b.Position + new Vec3d(0, 1.3, 0)).ToBlockPos();
        var light = (1f, 0f);
        if (_client.World.IsLoaded(cell.X, cell.Y, cell.Z))
        {
            var (sky, block) = LightSpots.Of(_client.World).At(cell.X, cell.Y, cell.Z);
            light = (sky, b.Burning ? Math.Max(block, 12) : block);
        }
        else light = (15, b.Burning ? 12 : 0);
        if (light == s.Light) return;
        s.Light = light;
        foreach (var node in (MeshInstance3D[])[s.Basket, s.Frame, s.Burner, s.Anchor, .. s.Bags]) ItemMeshes.SetLight(node, (int)light.Item1, (int)light.Item2);
    }

    private void ShowFlame(Balloon b, Shown s)
    {
        s.Flame.Visible = s.Fire > 0.02f;
        if (!s.Flame.Visible) return;
        float flicker = 1 + 0.1f * MathF.Sin((float)_time * 23) + 0.06f * MathF.Sin((float)_time * 37), blow = 0.75f + 0.4f * s.Pump;
        s.Flame.Transform = new Transform3D(Basis.Identity.Scaled(new Vector3(0.62f, 1.55f * s.Fire * flicker * blow, 0.62f)), new Vector3(0, FrameAt + 0.27f, 0));
        s.FlameStuff.SetShaderParameter("power", 0.95f * s.Fire);
        if (_time < s.Smoked) return;
        s.Smoked = _time + 1.1;
        if (b.Fill < 0.5) Smokes?.Invoke(b.Position + new Vec3d(0, FrameAt + 1.5, 0));
    }

    /// <summary>Sandsäcke außen am Rand, erst die Ecken, dann die Seiten.</summary>
    private static readonly (float X, float Z)[] BagAt = [(-0.55f, -0.83f), (0.55f, 0.83f), (0.55f, -0.83f), (-0.55f, 0.83f), (0.83f, -0.3f), (-0.83f, 0.3f), (0.83f, 0.3f), (-0.83f, -0.3f)];

    private void ShowBags(Balloon b, Shown s)
    {
        if (s.Bags.Length == b.Bags) return;
        foreach (var bag in s.Bags) bag.QueueFree();
        s.Bags = [.. Enumerable.Range(0, b.Bags).Select(i =>
        {
            var node = Part(s.Root, FineFrom);
            node.Mesh = _bag ??= Solid(Models.BalloonBag());
            node.Transform = new Transform3D(new Basis(Vector3.Up, i * 1.3f), new Vector3(BagAt[i].X, 1.05f, BagAt[i].Z));
            return node;
        })];
        s.Light = (-1, -1);
    }

    private void ShowCloth(Balloon b, Shown s, float fill)
    {
        s.Cloth.Visible = s.Lines.Visible = b.Cloth != 0;
        if (b.Cloth == 0) { (s.Built, s.LinesBuilt) = (-1, -1); return; }
        var wears = (b.Cloth, b.Base, b.Trim, b.Pattern);
        if (fill < 1 && (s.Ground is null || (s.GroundOf - b.Position).Length > 0.2)) Survey(b, s);
        // beim Füllen entsteht sie in kleinen Schritten neu, steht sie erst, bleibt das Netz
        if (s.Built < 0 || s.Wears != wears || fill != s.Built && (Math.Abs(fill - s.Built) >= 0.0025f || fill is 0 or 1))
        {
            s.Wears = wears;
            s.Built = fill;
            var ground = s.Ground;
            s.Cloth.Mesh = BalloonCloth.Build(fill, b.Cloth, b.Base, b.Trim, b.Pattern, fill < 1 && ground is not null ? (x, z) => GroundAt(ground, x, z) : null, _clothShader, out s.Stuff);
            BuildLines(s, fill);
        }
        s.Stuff?.SetShaderParameter("fire", s.Fire * (0.55f + 0.3f * s.Pump) * (1.15f - 0.75f * Daylight()));
        s.Stuff?.SetShaderParameter("day", Daylight());
        s.Stuff?.SetShaderParameter("live", fill >= 1 ? 1f : 0.4f + fill);
    }

    // ---------------- Boden unter der liegenden Hülle ----------------

    private const int Near = 7, Far = 15, Across = Near * 2 + 1, Deep = Far + 3;

    /// <summary>Die Höhen des Bodens neben dem Korb in dessen Rahmen, damit sich das Tuch darüber legt.</summary>
    private void Survey(Balloon b, Shown s)
    {
        s.GroundOf = b.Position;
        s.Ground ??= new float[Across * Deep];
        for (int i = 0; i < Across; i++)
        for (int k = 0; k < Deep; k++)
        {
            var at = b.Position + Balloon.Turned(new Vec3d(i - Near, 0, k - 2), b.Yaw);
            int x = (int)Math.Floor(at.X), z = (int)Math.Floor(at.Z), top = (int)Math.Floor(at.Y + 3);
            float y = -0.02f;
            for (int c = top; c > top - 9; c--)
            {
                ushort id = _client.World.GetBlock(x, c, z);
                if (!BlockRegistry.IsSolid(id)) continue;
                y = (float)(c + 1 - b.Position.Y);
                break;
            }
            s.Ground[i * Deep + k] = y;
        }
    }

    private static float GroundAt(float[] ground, float x, float z)
    {
        float i = Math.Clamp(x + Near, 0, Across - 1.001f), k = Math.Clamp(z + 2, 0, Deep - 1.001f);
        int i0 = (int)i, k0 = (int)k;
        float fi = i - i0, fk = k - k0;
        float a = Mathf.Lerp(ground[i0 * Deep + k0], ground[i0 * Deep + k0 + 1], fk), c = Mathf.Lerp(ground[(i0 + 1) * Deep + k0], ground[(i0 + 1) * Deep + k0 + 1], fk);
        return Mathf.Lerp(a, c, fi);
    }

    // ---------------- Seile ----------------

    private static readonly Color Hemp = new(0.5f, 0.41f, 0.27f);

    /// <summary>Acht Seile vom Rahmen des Brenners zum Mund der Hülle.</summary>
    private void BuildLines(Shown s, float fill)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int k = 0; k < 8; k++)
        {
            float turn = (k + 0.5f) / 8, a = turn * MathF.Tau;
            var rim = BalloonCloth.Rim(fill, turn);
            var from = new Vector3(MathF.Sign(MathF.Sin(a)) * 0.46f, FrameAt + 0.07f, -MathF.Sign(MathF.Cos(a)) * 0.46f);
            float slack = 0.55f * (1 - Mathf.SmoothStep(0.55f, 1, fill));
            var last = from;
            for (int i = 1; i <= 5; i++)
            {
                float t = i / 5f;
                var at = from.Lerp(rim, t) - new Vector3(0, slack * 4 * t * (1 - t), 0);
                Cord(st, last, at, 0.014f, Hemp);
                last = at;
            }
        }
        st.GenerateNormals();
        s.Lines.Mesh = st.Commit();
        s.Lines.MaterialOverride = _cord;
    }

    private static void Cord(SurfaceTool st, Vector3 a, Vector3 b, float r, Color color)
    {
        var along = b - a;
        if (along.LengthSquared() < 1e-8f) return;
        along = along.Normalized();
        var side = along.Cross(MathF.Abs(along.Y) > 0.9f ? Vector3.Right : Vector3.Up).Normalized() * r;
        var up = side.Cross(along).Normalized() * r;
        ReadOnlySpan<Vector3> ring = [side + up, side - up, -side - up, -side + up];
        for (int i = 0; i < 4; i++)
        {
            Vector3 p = ring[i], q = ring[(i + 1) % 4];
            st.SetColor(i % 2 == 0 ? color : color.Darkened(0.14f));
            foreach (var v in (ReadOnlySpan<Vector3>)[a + p, b + p, b + q, a + p, b + q, a + q]) st.AddVertex(v);
        }
    }

    /// <summary>Der Anker hängt außen am Korb oder liegt am Boden; dann läuft das Seil durchhängend zu ihm.</summary>
    private void ShowAnchor(Balloon b, Shown s)
    {
        s.Anchor.Visible = b.Anchor;
        s.Rope.Visible = b.Anchor && b.Moored is not null;
        if (!b.Anchor) return;
        var eye = new Vec3d(0, 1.02, -0.86);
        var ring = s.Root.Transform * new Vector3((float)eye.X, (float)eye.Y, (float)eye.Z);
        if (b.Moored is not { } at)
        {
            s.Anchor.Transform = new Transform3D(s.Root.Basis, ring);
            s.RopeTo = null;
            return;
        }
        s.Anchor.Transform = new Transform3D(new Basis(Vector3.Back, 1.15f) * new Basis(Vector3.Up, 0.5f), _renderer.ToLocal(at + new Vec3d(0.25, 0.28, 0)));
        var from = b.Position + Balloon.Turned(eye, b.Yaw);
        s.Rope.Position = _renderer.ToLocal(from);
        if (s.RopeTo == at && (s.RopeFrom - from).Length < 0.02) return;
        (s.RopeTo, s.RopeFrom) = (at, from);
        var way = at + new Vec3d(0.25, 0.3, 0) - from;
        var end = new Vector3((float)way.X, (float)way.Y, (float)way.Z);
        float spare = Math.Max(0, (float)Balloon.AnchorRope - end.Length()), sag = Math.Min(1.6f, spare * 0.16f);
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var last = Vector3.Zero;
        const int parts = 18;
        for (int i = 1; i <= parts; i++)
        {
            float t = i / (float)parts;
            var p = end * t - new Vector3(0, sag * 4 * t * (1 - t), 0);
            p.Y = Math.Max(p.Y, end.Y - 0.25f);
            Cord(st, last, p, 0.02f, i % 2 == 0 ? Hemp : Hemp.Lightened(0.06f));
            last = p;
        }
        st.GenerateNormals();
        s.Rope.Mesh = st.Commit();
        s.Rope.MaterialOverride = _cord;
    }

    // ---------------- Flamme ----------------

    /// <summary>Flammenzungen auf gekreuzten Flächen, in groben Pixeln wie die Kacheln.</summary>
    private const string FlameCode = """
        shader_type spatial;
        render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;
        uniform float power = 1.0;
        float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
        float noise(vec2 p) {
            vec2 i = floor(p), f = fract(p);
            f = f * f * (3.0 - 2.0 * f);
            return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
        }
        void fragment() {
            vec2 cell = vec2(14.0, 34.0);
            vec2 at = (floor(UV * cell) + 0.5) / cell;
            float up = 1.0 - at.y, side = abs(at.x - 0.5) * 2.0;
            float lick = noise(vec2(at.x * 4.0, up * 4.0 - TIME * 6.0)) * 0.6 + noise(vec2(at.x * 9.0 + 7.0, up * 9.0 - TIME * 10.0)) * 0.4;
            float wide = mix(0.75, 1.0, smoothstep(0.0, 0.2, up)) * (1.0 - up * up);
            float body = wide - side - lick * (0.2 + up * 0.8);
            float a = smoothstep(0.0, 0.2, body);
            ALBEDO = mix(vec3(0.95, 0.26, 0.04), vec3(1.0, 0.82, 0.45), smoothstep(0.1, 0.55, body)) * a * power;
        }
        """;

    private static ArrayMesh FlameMesh()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int k = 0; k < 3; k++)
        {
            var side = new Vector3(MathF.Cos(k * MathF.PI / 3), 0, MathF.Sin(k * MathF.PI / 3)) * 0.5f;
            (Vector3 At, Vector2 Uv)[] q = [(-side, new(0, 1)), (side, new(1, 1)), (side + Vector3.Up, new(1, 0)), (-side + Vector3.Up, new(0, 0))];
            foreach (int i in (ReadOnlySpan<int>)[0, 1, 2, 0, 2, 3])
            {
                st.SetUV(q[i].Uv);
                st.AddVertex(q[i].At);
            }
        }
        return st.Commit();
    }
}
