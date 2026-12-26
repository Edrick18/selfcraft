using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Walzwerk: Walzen, Zahnräder, Rollgang, Druckspindeln, Handrad, Hebel und Zeiger, dazu das glühende Stück. Der Server meldet Programm, Zustand,
/// Stich und Temperatur (<see cref="RollView"/>); den Weg innerhalb eines Stichs rechnet das Spiel aus der gemeldeten Leistung
/// (<see cref="GameClient.WorksRate"/>) und wartet am Ende des Stichs auf die nächste Meldung. Gerüst und Sockel stehen im Chunk-Netz.
/// </summary>
public partial class RollingRenderer : Node3D
{
    private const double RelightSeconds = 1;

    /// <summary>So weit (Blöcke) sieht man die beweglichen Teile, so weit das kleine Zeug, so nah entstehen Funken und Zunder.</summary>
    private const float SeenFrom = 110, SmallSeenFrom = 48;
    private const double DustRange = 32;

    /// <summary>Leer laufen die Walzen so viel langsamer als die Welle; so schnell (je Sekunde) folgen Spalt (Pixel), Hebel und Zeiger.</summary>
    private const float IdleGear = 0.6f, GapSpeed = 8, LeverSpeed = 7, PointerSpeed = 5;

    /// <summary>Alle so viele Sekunden fällt Zunder, solange das Stück durch den Spalt läuft.</summary>
    private const double ScaleEvery = 0.05;

    /// <summary>So stark scheint ein Stück von <see cref="GlowFull"/> Grad auf das Metall daneben: ein Schimmer, unter dem man den Stahl noch erkennt.</summary>
    private const float GlowPower = 0.23f;
    private const double GlowFull = 1300;

    /// <summary>Das Gerüst steht im Chunk-Netz: Der Schein liegt so weit (Blöcke) davor, sonst flimmerte er.</summary>
    private const float FrameSkin = 0.006f;
    private static readonly Color GlowDull = new(0.8f, 0.14f, 0.04f), GlowBright = new(1, 0.45f, 0.13f);

    /// <summary>
    /// Das Stück: innen heißer als an den Kanten, darauf dunkle Zunderflecken, im Raster der übrigen Kacheln. Die Flecken hängen am hinteren Ende
    /// (+Z des Quaders), damit sie mit dem Stück laufen, während der Quader im Spalt wächst.
    /// </summary>
    private const string PieceShader = """
        shader_type spatial;
        render_mode unshaded;
        uniform vec3 core : source_color;
        uniform vec3 rim : source_color;
        uniform vec3 crust : source_color;
        uniform float light = 1.0;
        uniform float crusted = 0.1;
        varying vec3 at;
        varying vec3 size;
        varying flat float face;
        float speck(vec3 p) { return fract(sin(dot(p, vec3(12.9898, 78.233, 37.719))) * 43758.5453); }
        void vertex() {
            at = VERTEX;
            size = vec3(length(MODEL_MATRIX[0].xyz), length(MODEL_MATRIX[1].xyz), length(MODEL_MATRIX[2].xyz)) * 16.0;
            face = NORMAL.y > 0.5 ? 1.0 : NORMAL.y < -0.5 ? 0.7 : abs(NORMAL.z) > 0.5 ? 0.86 : 0.74;
        }
        void fragment() {
            vec3 cell = floor(vec3(at.x * size.x + 32.0, at.y * size.y + 32.0, (0.5 - at.z) * size.z) * 2.0 + 0.001);
            vec3 mid = (cell + 0.5) / 2.0;
            vec3 off = vec3(size.x * 0.5 - abs(mid.x - 32.0), size.y * 0.5 - abs(mid.y - 32.0), min(mid.z, size.z - mid.z));
            float a = min(off.x, min(off.y, off.z)), b = max(off.x, max(off.y, off.z)), edge = off.x + off.y + off.z - a - b;
            float s = speck(cell), cold = clamp(1.0 - edge / 1.3, 0.0, 1.0) * 0.7 + (s - 0.5) * 0.35;
            vec3 c = mix(core, rim, clamp(cold, 0.0, 1.0));
            if (speck(floor(cell / vec3(2.0, 1.0, 2.0)) + 7.0) < crusted) c = mix(c, crust, 0.55 + s * 0.3);
            ALBEDO = c * light * face;
        }
        """;

    /// <summary>
    /// Der Schein des Stücks auf Walzen, Lagern, Rollgang und Gerüst: eine Haut über dem Metall, nur auf den Flächen, die zum Stück zeigen, und nach
    /// wenigen Pixeln vorbei. Gerechnet im Rahmen des Walzwerks, darum bleibt er unter dem Spalt stehen, während die Walze sich dreht.
    /// </summary>
    private const string GlowShader = """
        shader_type spatial;
        render_mode unshaded, blend_add, depth_draw_never, cull_back, shadows_disabled;
        uniform mat4 mill;
        uniform vec3 low;
        uniform vec3 high;
        uniform vec3 tint : source_color;
        uniform float power = 0.0;
        uniform float skin = 0.0; // kein „instance uniform“: die Plätze teilt sich das Teil mit dem Blockstoff darunter
        varying vec3 at;
        varying vec3 face;
        void vertex() {
            VERTEX += NORMAL * skin;
            at = (mill * MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz * 16.0;
            face = mat3(mill) * mat3(MODEL_MATRIX) * NORMAL;
        }
        void fragment() {
            vec3 way = clamp(at, low, high) - at;
            float far = length(way);
            float toward = clamp((dot(normalize(face), way / max(far, 0.01)) + 0.1) / 1.1, 0.0, 1.0);
            ALBEDO = tint * power * toward / (1.0 + far * far / 10.0);
        }
        """;

    private sealed class Stand
    {
        public required Node3D Root;
        public required MeshInstance3D[] Parts;
        public required MeshInstance3D[] Piece;
        public required ShaderMaterial Hot;
        public required ShaderMaterial Glow, FrameGlow;
        public required MeshInstance3D Frame;
        public int Dir = -1;
        public ((int Sky, int Block) Low, (int Sky, int Block) High) Light = ((-1, -1), (-1, -1));
        public RollView View;
        public ItemStack Shown;
        public double Progress, Scale;
        public float Roll, Table, Lever, Pointer, Gap = Models.MillOpen, Turned;
        public bool Rolling;
    }

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly RotorRenderer _rotors;
    private readonly Dictionary<BlockPos, Stand> _stands = new();
    private readonly Dictionary<(int Part, int Sky, int Block), ArrayMesh> _meshes = new();
    private readonly BoxMesh _box = new() { Size = Vector3.One };
    private readonly Shader _shader = new() { Code = PieceShader }, _glow = new() { Code = GlowShader };
    private ArrayMesh? _frame;
    private double _relight;

    public RollingRenderer(GameClient client, WorldRenderer renderer, RotorRenderer rotors) => (_client, _renderer, _rotors) = (client, renderer, rotors);

    /// <summary>Tageshelligkeit für kalte Stücke.</summary>
    public float Daylight { get; set; } = 1;

    /// <summary>Wo der Spieler gerade ist.</summary>
    public Func<Vec3d>? Viewer { get; set; }

    /// <summary>Das Stück läuft in den Spalt: Fuß des Walzwerks, Stich, wie schnell (1 = volle Kraft).</summary>
    public event Action<BlockPos, int, double>? PassBegan;

    /// <summary>Unter dem Spalt fällt Zunder: Mitte des Spalts, wohin das Stück läuft, seine halbe Breite (Blöcke), Temperatur.</summary>
    public event Action<Vec3d, Vec3d, float, double>? Shed;

    /// <summary>Für den Probelauf: Drehung der unteren Walze, Spalt (Pixel), Fortschritt und wie viele Quader das Stück gerade hat; null, wenn dort kein Walzwerk gezeichnet wird.</summary>
    public (float Roll, float Gap, double Progress, int Boxes)? PoseAt(BlockPos foot) =>
        _stands.TryGetValue(foot, out var s) ? (s.Roll, s.Gap, s.Progress, s.Piece.Count(p => p.Visible)) : null;

    public override void _Ready() => _renderer.OriginShifted += Reposition;

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    private void Reposition()
    {
        foreach (var (pos, s) in _stands) s.Root.Position = Middle(pos);
    }

    private Vector3 Middle(BlockPos pos) => _renderer.ToLocal(pos) + new Vector3(0.5f, 0.5f, 0.5f);

    public override void _Process(double delta)
    {
        foreach (var pos in _stands.Keys.Where(p => !_rotors.Mills.Contains(p)).ToList())
        {
            _stands[pos].Root.QueueFree();
            _stands.Remove(pos);
        }
        _relight -= delta;
        bool relight = _relight <= 0;
        if (relight) _relight = RelightSeconds;
        var here = Viewer?.Invoke();
        foreach (var pos in _rotors.Mills)
        {
            if (!_stands.TryGetValue(pos, out var s)) _stands[pos] = s = Build(pos);
            else if (relight) Relight(pos, s);
            double far = here is { } h ? Math.Max(Math.Abs(h.X - pos.X), Math.Max(Math.Abs(h.Y - pos.Y), Math.Abs(h.Z - pos.Z))) : 0;
            Move(pos, s, delta, far);
        }
    }

    // ---------------- Bauen ----------------

    private Stand Build(BlockPos pos)
    {
        var parts = Models.MillParts;
        var s = new Stand
        {
            Root = new Node3D { Position = Middle(pos) },
            Parts = [.. parts.Select(p => new MeshInstance3D
            {
                CastShadow = p.Move is MillMove.Handwheel or MillMove.UpperRoll or MillMove.LowerPinion or MillMove.UpperPinion ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
                VisibilityRangeEnd = p.Move is MillMove.Screw or MillMove.Pointer or MillMove.Lever ? SmallSeenFrom : SeenFrom,
            })],
            Piece = [.. Enumerable.Range(0, 6).Select(_ => new MeshInstance3D { Mesh = _box, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false, VisibilityRangeEnd = SeenFrom })],
            Hot = new ShaderMaterial { Shader = _shader },
            Glow = new ShaderMaterial { Shader = _glow },
            FrameGlow = new ShaderMaterial { Shader = _glow },
            Frame = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false, VisibilityRangeEnd = SmallSeenFrom },
        };
        AddChild(s.Root);
        foreach (var node in s.Parts) s.Root.AddChild(node);
        s.Frame.Mesh = _frame ??= Build(Models.MillFrame, 0, 0, null);
        s.FrameGlow.SetShaderParameter("skin", FrameSkin);
        s.Frame.MaterialOverride = s.FrameGlow;
        s.Root.AddChild(s.Frame);
        foreach (var node in s.Piece)
        {
            node.MaterialOverride = s.Hot;
            s.Root.AddChild(node);
        }
        s.View = Rolling.View(_client.Displays.GetValueOrDefault(pos));
        s.Progress = s.View.State is RollState.Works or RollState.TooCold ? RollMotion.StartOf(s.View.Pass) : 0;
        s.Pointer = (int)s.View.Program;
        Relight(pos, s);
        return s;
    }

    private void Relight(BlockPos pos, Stand s)
    {
        int dir = PowerNet.FacingDir(Facings.Of(_client.World.GetBlock(pos)));
        if (dir != s.Dir)
        {
            s.Dir = dir;
            Vector3 Axis(float x, float y, float z)
            {
                var (a, b, c) = Models.Turn(dir, (x, y, z));
                return new Vector3(a, b, c);
            }
            s.Root.Basis = new Basis(Axis(1, 0, 0), Axis(0, 1, 0), Axis(0, 0, 1));
        }
        var light = (LightSpots.Of(_client.World).At(pos.X, pos.Y, pos.Z), LightSpots.Of(_client.World).At(pos.X, pos.Y + 1, pos.Z));
        if (light == s.Light) return;
        s.Light = light;
        for (int i = 0; i < s.Parts.Length; i++)
        {
            var (sky, block) = Models.MillParts[i].Top ? s.Light.High : s.Light.Low;
            s.Parts[i].Mesh = PartMesh(i, sky, block);
        }
    }

    /// <summary>Alle Walzwerke bei gleichem Licht teilen sich die Netze ihrer Teile.</summary>
    private ArrayMesh PartMesh(int part, int sky, int block)
    {
        if (_meshes.TryGetValue((part, sky, block), out var mesh)) return mesh;
        return _meshes[(part, sky, block)] = Build(Models.MillParts[part].Boxes, sky, block, BlockMaterials.Opaque);
    }

    private static ArrayMesh Build(IReadOnlyList<ModelBox> boxes, int sky, int block, Material? material)
    {
        var m = new MeshData();
        Models.Emit(m, boxes, 0, 0, 0, sky / 15f, block / 15f);
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, WorldRenderer.ToArrays(m).ToGodot());
        if (material is not null) mesh.SurfaceSetMaterial(0, material);
        return mesh;
    }

    // ---------------- Bewegen ----------------

    private void Move(BlockPos pos, Stand s, double delta, double far)
    {
        _client.Displays.TryGetValue(pos, out var shown);
        var view = Rolling.View(shown);
        double rate = _client.WorksRate(pos);
        bool works = view.State == RollState.Works, stuck = view.State == RollState.TooCold;
        if (works || stuck)
        {
            // ein neuer Stich (oder ein neues Stück) fängt dort an, wo der Server ihn meldet; dazwischen läuft es von selbst weiter
            if (view.Pass != s.View.Pass || s.View.State is not (RollState.Works or RollState.TooCold)) (s.Progress, s.Turned, s.Rolling) = (RollMotion.StartOf(view.Pass), 0, false);
            if (works) s.Progress = Math.Min(s.Progress + delta * rate / RollMotion.Seconds, RollMotion.StartOf(view.Pass + 1) - 1e-6);
        }
        else (s.Progress, s.Turned, s.Rolling) = (0, 0, false);
        s.View = view;
        s.Shown = shown is { Length: > 1 } ? shown[1] : ItemStack.Empty;

        var (pass, set, through) = works || stuck ? RollMotion.At(s.Progress) : (0, 0f, 0f);
        float step = (float)delta, want = Models.MillOpen;
        if ((works || stuck) && !(pass == 0 && set <= 0))
        {
            float before = pass == 0 ? Models.MillOpen : RollMotion.Gap(view.Program, pass - 1);
            want = pass >= RollMotion.Passes ? float.Lerp(before, Models.MillOpen, through) : float.Lerp(before, RollMotion.Gap(view.Program, pass), set);
            float turned = RollMotion.Turn(view.Program, pass, through);
            float moved = turned - s.Turned;
            s.Turned = turned;
            s.Roll = Wrap(s.Roll + moved);
            s.Table = Wrap(s.Table + moved * RollMotion.Radius / Models.MillTableR);
        }
        else if (!stuck) s.Roll = Wrap(s.Roll + (_rotors.SpeedAt(pos) ?? 0) * IdleGear * step);
        s.Gap = Mathf.MoveToward(s.Gap, want, GapSpeed * step);
        s.Lever = Mathf.MoveToward(s.Lever, works && rate > 0 ? RollMotion.Way(pass) : 0, LeverSpeed * step);
        s.Pointer = Mathf.MoveToward(s.Pointer, (int)view.Program, PointerSpeed * step);

        bool near = far < SeenFrom;
        s.Root.Visible = near;
        if (!near) return;
        var pose = new MillPose(s.Roll, s.Gap, s.Table, s.Lever, s.Pointer);
        for (int i = 0; i < s.Parts.Length; i++)
        {
            var (at, rx, ry) = Models.MillPlace(Models.MillParts[i], pose);
            var turn = rx != 0 ? new Basis(Vector3.Right, Mathf.DegToRad(rx)) : ry != 0 ? new Basis(Vector3.Up, Mathf.DegToRad(ry)) : Basis.Identity;
            s.Parts[i].Transform = new Transform3D(turn, new Vector3(at.X, at.Y, at.Z) / 16);
        }
        ShowPiece(s, pass, through);
        if (works && through > 0 && pass < RollMotion.Passes)
        {
            if (!s.Rolling)
            {
                s.Rolling = true;
                if (rate > 0) PassBegan?.Invoke(pos, pass, rate);
            }
            if (rate <= 0 || far > DustRange || (s.Scale += delta * rate) < ScaleEvery) return;
            s.Scale = 0;
            Shed?.Invoke(World(pos, s, new Vector3(0, Models.MillLine, 0)), Along(s, RollMotion.Way(pass)), RollMotion.Shape(view.Program, pass + 1).Wide / 32, view.Temperature);
        }
        else s.Rolling = s.Rolling && pass < RollMotion.Passes && through > 0;
    }

    /// <summary>Den Schein auf das Metall rundum legen; ohne glühendes Stück ist die Haut fort.</summary>
    private static void Shine(Stand s, bool hot, Vector3 low, Vector3 high)
    {
        if (s.Frame.Visible != hot)
        {
            s.Frame.Visible = hot;
            for (int i = 0; i < s.Parts.Length; i++)
                if (Models.MillParts[i].Move is MillMove.LowerRoll or MillMove.UpperRoll or MillMove.Chocks or MillMove.TableRoll) s.Parts[i].MaterialOverlay = hot ? s.Glow : null;
        }
        if (!hot) return;
        float share = (float)Math.Clamp((s.View.Temperature - Heat.GlowFrom) / (GlowFull - Heat.GlowFrom), 0, 1);
        var mill = s.Root.GlobalTransform.AffineInverse();
        foreach (var m in (ReadOnlySpan<ShaderMaterial>)[s.Glow, s.FrameGlow])
        {
            m.SetShaderParameter("mill", mill);
            m.SetShaderParameter("low", low);
            m.SetShaderParameter("high", high);
            m.SetShaderParameter("tint", GlowDull.Lerp(GlowBright, share));
            m.SetShaderParameter("power", GlowPower * share);
        }
    }

    private static float Wrap(float a) => Mathf.PosMod(a, Mathf.Tau);

    private static Vec3d World(BlockPos pos, Stand s, Vector3 px)
    {
        var v = s.Root.Basis * px / 16;
        return pos.Center + new Vec3d(v.X, v.Y, v.Z);
    }

    private static Vec3d Along(Stand s, int way)
    {
        var v = s.Root.Basis * new Vector3(0, 0, way);
        return new Vec3d(v.X, v.Y, v.Z);
    }

    private static float Curve(float l) => 0.025f + 0.975f * MathF.Pow(Math.Clamp(l, 0, 1), 1.35f);

    /// <summary>Wie am Amboss, aber was noch nicht durchglüht, ist unter dem Walzzunder dunkel und nicht blank.</summary>
    private static Color PieceColor(ushort item, double t)
    {
        var c = AnvilRenderer.MetalColor(item, t);
        if (t < Heat.GlowFrom) return c;
        var cold = AnvilRenderer.MetalColor(item, 0) * (0.62f * (1 - 0.9f * (float)Math.Clamp((t - Heat.GlowFrom) / 200, 0, 1)));
        return new Color(Math.Max(0, c.R - cold.R), Math.Max(0, c.G - cold.G), Math.Max(0, c.B - cold.B));
    }

    private void ShowPiece(Stand s, int pass, float through)
    {
        var view = s.View;
        int n = 0;
        Vector3 low = Vector3.Inf, high = -Vector3.Inf;
        if (view.State != RollState.Empty && !s.Shown.IsEmpty)
        {
            // Fertiges, das nicht hinauskann, liegt auf dem hinteren Rollgang
            var boxes = view.State == RollState.Blocked ? Models.MillPiece(view.Program, RollMotion.Passes, RollMotion.Held(view.Program), view.Bars) : Models.MillPiece(view.Program, pass, through, view.Bars);
            foreach (var b in boxes)
            {
                if (n >= s.Piece.Length) break;
                var node = s.Piece[n++];
                bool before = b.Z0 + b.Z1 < 0; // die Flecken hängen an dem Ende, das vom Spalt weg zeigt
                var basis = before ? new Basis(Vector3.Up, Mathf.Pi) : Basis.Identity;
                var size = new Vector3(b.X1 - b.X0, b.Y1 - b.Y0, b.Z1 - b.Z0) / 16;
                (low, high) = (low.Min(new Vector3(b.X0, b.Y0, b.Z0)), high.Max(new Vector3(b.X1, b.Y1, b.Z1)));
                node.Transform = new Transform3D(basis.ScaledLocal(size), new Vector3(b.X0 + b.X1, b.Y0 + b.Y1, b.Z0 + b.Z1) / 32);
            }
        }
        for (int i = 0; i < s.Piece.Length; i++) s.Piece[i].Visible = i < n;
        double t = view.Temperature;
        bool hot = t >= Heat.GlowFrom;
        Shine(s, hot && n > 0, low, high);
        if (n == 0) return;
        float lit = Math.Max(Curve(s.Light.Low.Sky / 15f * Daylight), Curve(s.Light.Low.Block / 15f) * 0.95f);
        var core = PieceColor(s.Shown.Id, t);
        s.Hot.SetShaderParameter("core", core);
        s.Hot.SetShaderParameter("rim", hot ? PieceColor(s.Shown.Id, Math.Max(Heat.GlowFrom, t - 260)) : core.Darkened(0.22f));
        s.Hot.SetShaderParameter("crust", hot ? PieceColor(s.Shown.Id, Math.Max(Heat.GlowFrom, t - 480)) : new Color(0.16f, 0.15f, 0.16f));
        s.Hot.SetShaderParameter("crusted", hot ? 0.13f : 0.3f);
        s.Hot.SetShaderParameter("light", hot ? 0.6f + (float)Math.Clamp((t - Heat.GlowFrom) / 250, 0, 1) * 0.4f + (float)Math.Clamp((t - 700) / 600, 0, 1) * 0.3f : lit);
    }
}
