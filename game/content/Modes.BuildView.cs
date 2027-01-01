using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Language;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using Selfcraft.Game.Player;

namespace Selfcraft.Game.World;

/// <summary>
/// Die Bauwerkzeuge in der Welt: der Rahmen um die Auswahl mit seinen Maßen, die beiden Ecken, die Seite, die man gerade verschiebt, der Kreis des
/// Pinsels, und blass, was beim nächsten Klick dort stünde.
/// </summary>
public partial class BuildView : Node3D
{
    /// <summary>Ohne den Stab in der Hand bleibt eine eben geänderte Auswahl so lange zu sehen (Sekunden): Wer Befehle schreibt, hält ihn nicht.</summary>
    private const double Linger = 12;

    private static readonly Color Gold = new(1, 0.8f, 0.3f), Red = new(0.95f, 0.3f, 0.2f), White = new(0.96f, 0.95f, 0.9f), Blue = new(0.55f, 0.85f, 1);

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly PlayerController _player;
    private readonly BuildLines _selection = new(), _preview = new();
    private readonly BuildGhost _ghost = new();
    private readonly MeshInstance3D _face = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
    private readonly Label3D _size = Sign(), _wide = Sign(), _high = Sign(), _deep = Sign();
    private (BlockPos? First, BlockPos? Second) _known;
    private double _fresh;
    private object? _ring;

    public BuildView(GameClient client, WorldRenderer renderer, PlayerController player) => (_client, _renderer, _player) = (client, renderer, player);

    /// <summary>Steht das Fenster offen? Dann ist die Auswahl zu sehen, auch ohne Stab.</summary>
    public Func<bool> WindowOpen { get; init; } = () => false;

    /// <summary>Für den Probelauf: was am Rahmen steht, und wie viele Stücke der Vorschau schon da sind.</summary>
    public string SizeText => _size.Visible ? _size.Text : "";
    public bool FrameShown => _selection.Visible;
    public (bool Shown, int Pieces, bool Ready) Ghost => (_ghost.Visible, _ghost.Pieces, _ghost.Done);

    public override void _Ready()
    {
        _face.Mesh = new BoxMesh();
        _face.MaterialOverride = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, AlbedoColor = Gold with { A = 0.07f },
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        foreach (var node in new Node3D[] { _selection, _preview, _ghost, _face, _size, _wide, _high, _deep }) AddChild(node);
    }

    private static Label3D Sign() => new()
    {
        Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, NoDepthTest = true, FixedSize = true, PixelSize = 0.0011f, Font = Ui.UiFont.Heading, FontSize = 30, OutlineSize = 10,
        Modulate = White, OutlineModulate = new Color(0.1f, 0.07f, 0.04f, 0.9f), Visible = false, Shaded = false, RenderPriority = 5, OutlineRenderPriority = 4,
    };

    public override void _Process(double delta)
    {
        var state = _client.Build;
        if ((state.First, state.Second) != _known) (_known, _fresh) = ((state.First, state.Second), Linger);
        _fresh -= delta;
        bool held = _player.HoldsPole && !_player.Bare;
        ShowSelection(state.Box, (held || _fresh > 0 || WindowOpen()) && !_player.Bare);
        ShowPreview(held);
    }

    private void ShowSelection(BuildBox? box, bool on)
    {
        on &= box is not null;
        _selection.Visible = on;
        _face.Visible = false;
        foreach (var l in new[] { _size, _wide, _high, _deep }) l.Visible = on;
        if (!on || box is not { } b) return;
        _selection.Show((b, _known), lines =>
        {
            lines.Box(Vector3.Zero, new Vector3(b.SizeX, b.SizeY, b.SizeZ), Gold, 0.012f);
            if (_known.First is { } one) lines.Box(In(one), Vector3.One, Red, -0.02f);
            if (_known.Second is { } two) lines.Box(In(two), Vector3.One, White, -0.02f);
            Vector3 In(BlockPos p) => new(p.X - b.Min.X, p.Y - b.Min.Y, p.Z - b.Min.Z);
        });
        var low = _renderer.ToLocal(b.Min);
        var size = new Vector3(b.SizeX, b.SizeY, b.SizeZ);
        _selection.Position = low;

        // Oben die ganze Größe, an drei Kanten die einzelnen Längen; was läuft, steht darunter
        string text = Lang.Say($"{b.SizeX} × {b.SizeY} × {b.SizeZ}");
        if (_client.Build.Progress >= 0) text += "\n" + Lang.Say(_client.Build.Doing) + $" {_client.Build.Progress} %";
        _size.Text = text;
        _size.Position = low + new Vector3(size.X / 2, size.Y + 0.4f, size.Z / 2);
        var camera = GetViewport().GetCamera3D()?.GlobalPosition ?? low;
        float x = camera.X > low.X + size.X / 2 ? size.X : 0, z = camera.Z > low.Z + size.Z / 2 ? size.Z : 0;
        bool small = b.Volume <= 1;
        Put(_wide, b.SizeX, new Vector3(size.X / 2, 0, z));
        Put(_deep, b.SizeZ, new Vector3(x, 0, size.Z / 2));
        Put(_high, b.SizeY, new Vector3(x, size.Y / 2, z));

        void Put(Label3D label, int length, Vector3 at)
        {
            label.Visible = !small && length > 1;
            label.Text = length.ToString();
            label.Position = low + at;
        }

        if (_player.PoleSide is >= 0 and var side)
        {
            var (dx, dy, dz) = BuildRules.Dir(side);
            _face.Visible = true;
            var flat = new Vector3(dx == 0 ? size.X : 0.02f, dy == 0 ? size.Y : 0.02f, dz == 0 ? size.Z : 0.02f);
            _face.Scale = flat;
            _face.Position = low + size / 2 + new Vector3(dx * (size.X / 2 + 0.02f), dy * (size.Y / 2 + 0.02f), dz * (size.Z / 2 + 0.02f));
        }
    }

    private void ShowPreview(bool held)
    {
        var pole = _player.Pole;
        BlockPos? at = null;
        (int X, int Y, int Z) size = default;
        object? key = null;
        Func<Cutout>? make = null;
        if (held)
            switch (pole.Mode)
            {
                case PoleMode.Paste when _client.Clip is { } clip:
                    (key, make, size) = (clip, () => clip, (clip.SizeX, clip.SizeY, clip.SizeZ));
                    at = _player.PastePlace(clip.SizeX, clip.SizeZ);
                    break;
                case PoleMode.Ball or PoleMode.Cylinder:
                {
                    bool ball = pole.Mode == PoleMode.Ball, hollow = pole.Hollow;
                    int r = pole.Radius, high = ball ? 2 * r + 1 : pole.Height;
                    ushort block = pole.Block;
                    (key, make, size) = ((ball, r, high, hollow, block), () => Cutout.Round(ball, r, high, hollow, block), (2 * r + 1, high, 2 * r + 1));
                    at = _player.RoundPlace?.Offset(-r, ball ? -r : 0, -r);
                    break;
                }
            }
        _ghost.Show(key, make);
        _ghost.Visible = at is not null;
        if (at is { } p)
        {
            _ghost.Position = _renderer.ToLocal(p);
            _preview.Show(size, lines => lines.Box(Vector3.Zero, new Vector3(size.X, size.Y, size.Z), Blue, 0.03f));
            (_ring, _preview.Position, _preview.Visible) = (null, _ghost.Position, true);
        }
        else if (held && pole.Mode == PoleMode.Brush && _player.PoleHit is { } hit)
        {
            _preview.Position = _renderer.ToLocal(hit.Block);
            _preview.Visible = true;
            var ring = (hit.Block, pole.BrushRadius, _client.World.GetBlock(hit.Block));
            if (!ring.Equals(_ring))
            {
                _ring = ring;
                _preview.Show(ring, lines => Ring(lines, hit.Block, pole.BrushRadius));
            }
        }
        else _preview.Visible = false;
    }

    /// <summary>Der Rand des Pinsels, auf den Boden gelegt.</summary>
    private void Ring(BuildLines lines, BlockPos at, int radius)
    {
        int steps = Math.Clamp(radius * 26, 26, 420); // dicht genug, dass der Rand an Stufen senkrecht springt
        Vector3? last = null, first = null;
        for (int i = 0; i < steps; i++)
        {
            double angle = i * Math.PI * 2 / steps;
            double x = 0.5 + Math.Cos(angle) * (radius + 0.5), z = 0.5 + Math.Sin(angle) * (radius + 0.5);
            int bx = at.X + (int)Math.Floor(x), bz = at.Z + (int)Math.Floor(z), y = at.Y + 12;
            while (y > at.Y - 12 && !(BlockRegistry.Get(_client.World.GetBlock(bx, y, bz)) is { Solid: true, Render: RenderKind.Opaque })) y--;
            var point = new Vector3((float)x, y - at.Y + 1.06f, (float)z);
            if (last is { } from) lines.Line(from, point, Blue);
            first ??= point;
            last = point;
        }
        lines.Line(last!.Value, first!.Value, Blue);
    }
}

/// <summary>Linien, die überall im Bild gleich dick sind; hinter Gelände scheinen sie schwach durch.</summary>
public partial class BuildLines : Node3D
{
    private const string Code = """
        shader_type spatial;
        render_mode unshaded, cull_disabled, shadows_disabled DEPTH;
        uniform float width = 3.0;     // Bildpunkte bei 1080 Zeilen
        uniform float strength = 1.0;

        void vertex() {
            // NORMAL zeigt zum anderen Ende, UV2.x ist die Länge, UV.x sagt, auf welcher Seite der Punkt liegt
            vec3 a = (MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz, b = (MODELVIEW_MATRIX * vec4(VERTEX + NORMAL * UV2.x, 1.0)).xyz;
            const float near = -0.06;
            if (a.z > near && b.z < near) a = mix(a, b, (a.z - near) / (a.z - b.z));
            if (b.z > near && a.z < near) b = mix(b, a, (b.z - near) / (b.z - a.z));
            vec4 ca = PROJECTION_MATRIX * vec4(a, 1.0), cb = PROJECTION_MATRIX * vec4(b, 1.0);
            vec2 along = (cb.xy / cb.w - ca.xy / ca.w) * VIEWPORT_SIZE;
            along = length(along) > 1e-4 ? normalize(along) : vec2(1.0, 0.0);
            float w = max(1.5, width * VIEWPORT_SIZE.y / 1080.0);
            ca.xy += (vec2(-along.y, along.x) * UV.x - along * 0.5) * w / VIEWPORT_SIZE * ca.w;
            POSITION = ca;
        }

        void fragment() {
            ALBEDO = COLOR.rgb;
            ALPHA = strength;
        }
        """;

    private static Shader? _solid, _through;

    private readonly MeshInstance3D _front = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }, _behind = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    private readonly List<Vector3> _at = [], _normals = [];
    private readonly List<Vector2> _sides = [], _lengths = [];
    private readonly List<Color> _colors = [];
    private object? _key;

    public override void _Ready()
    {
        _solid ??= new Shader { Code = Code.Replace("DEPTH", "") };
        _through ??= new Shader { Code = Code.Replace(" DEPTH", ", depth_test_disabled") };
        var front = new ShaderMaterial { Shader = _solid };
        front.SetShaderParameter("strength", 0.95f);
        var behind = new ShaderMaterial { Shader = _through, RenderPriority = -1 };
        behind.SetShaderParameter("strength", 0.25f);
        behind.SetShaderParameter("width", 2f);
        (_front.MaterialOverride, _behind.MaterialOverride) = (front, behind);
        AddChild(_behind);
        AddChild(_front);
    }

    /// <summary>Zeichnet neu, wenn sich <paramref name="key"/> geändert hat.</summary>
    public void Show(object key, Action<BuildLines> draw)
    {
        if (key.Equals(_key)) return;
        _key = key;
        foreach (var list in new System.Collections.IList[] { _at, _normals, _sides, _lengths, _colors }) list.Clear();
        draw(this);
        var mesh = new ArrayMesh();
        if (_at.Count > 0)
        {
            using var a = new Godot.Collections.Array();
            a.Resize((int)Mesh.ArrayType.Max);
            a[(int)Mesh.ArrayType.Vertex] = _at.ToArray();
            a[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
            a[(int)Mesh.ArrayType.TexUV] = _sides.ToArray();
            a[(int)Mesh.ArrayType.TexUV2] = _lengths.ToArray();
            a[(int)Mesh.ArrayType.Color] = _colors.ToArray();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a);
        }
        (_front.Mesh, _behind.Mesh) = (mesh, mesh);
    }

    public void Line(Vector3 a, Vector3 b, Color color)
    {
        var to = b - a;
        float length = to.Length();
        if (length < 1e-4f) return;
        to /= length;
        // am anderen Ende zeigt die Linie zurück, ihre Seiten sind dort vertauscht
        Point(a, to, -1); Point(a, to, 1); Point(b, -to, -1);
        Point(a, to, -1); Point(b, -to, -1); Point(b, -to, 1);

        void Point(Vector3 at, Vector3 way, float side)
        {
            _at.Add(at);
            _normals.Add(way);
            _sides.Add(new Vector2(side * 0.5f, 0));
            _lengths.Add(new Vector2(length, 0));
            _colors.Add(color);
        }
    }

    /// <summary>Die zwölf Kanten, um <paramref name="off"/> nach außen gerückt.</summary>
    public void Box(Vector3 low, Vector3 size, Color color, float off)
    {
        var a = low - Vector3.One * off;
        var s = size + Vector3.One * (2 * off);
        for (int i = 0; i < 4; i++)
        {
            float u = i & 1, v = i >> 1;
            Line(a + new Vector3(0, u * s.Y, v * s.Z), a + new Vector3(s.X, u * s.Y, v * s.Z), color);
            Line(a + new Vector3(u * s.X, 0, v * s.Z), a + new Vector3(u * s.X, s.Y, v * s.Z), color);
            Line(a + new Vector3(u * s.X, v * s.Y, 0), a + new Vector3(u * s.X, v * s.Y, s.Z), color);
        }
    }
}

/// <summary>
/// Ein Stück Welt als blasse Vorschau. Die Flächen baut ein Hintergrund-Thread Chunk für Chunk; wechselt inzwischen der Inhalt, hört er auf.
/// </summary>
public partial class BuildGhost : Node3D
{
    private const int UploadsPerFrame = 4;
    private const float Faint = 0.38f;
    private const double MatchEvery = 0.5;

    private double _match;
    private object? _key;
    private CancellationTokenSource? _work;
    private ConcurrentQueue<(Vector3 At, WorldRenderer.Arrays Solid, WorldRenderer.Arrays Liquid, WorldRenderer.Arrays Glass)> _meshes = new();
    private Task _building = Task.CompletedTask;
    private static StandardMaterial3D? _tint;

    public int Pieces => GetChildCount();

    public override void _Ready() => VisibilityChanged += () => _match = 0;

    /// <summary>Ist alles gebaut und eingehängt?</summary>
    public bool Done => _key is not null && _building.IsCompleted && _meshes.IsEmpty;

    public void Show(object? key, Func<Cutout>? make)
    {
        if (Equals(key, _key)) return;
        Stop();
        _key = key;
        if (make is null) return;
        var work = _work = new CancellationTokenSource();
        var meshes = _meshes = new();
        _building = Task.Run(() => Build(make(), meshes, work.Token));
    }

    private void Stop()
    {
        _work?.Cancel();
        _work = null;
        _meshes = new();
        foreach (var c in GetChildren()) { RemoveChild(c); c.QueueFree(); }
    }

    public override void _ExitTree() => _work?.Cancel();

    private static void Build(Cutout cut, ConcurrentQueue<(Vector3, WorldRenderer.Arrays, WorldRenderer.Arrays, WorldRenderer.Arrays)> meshes, CancellationToken stop)
    {
        // über dem Boden der leeren Welt, damit auch die Unterseite zu sehen ist
        var min = new BlockPos(64, cut.SizeY <= WorldConstants.WorldHeight - 32 ? 32 : 0, 64);
        var map = cut.Laid(min);
        try
        {
            Parallel.ForEach(map.All, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, System.Environment.ProcessorCount / 2), CancellationToken = stop }, chunk =>
            {
                var r = ChunkMesher.Build(map, chunk.Pos);
                if (r.IsEmpty) return;
                var o = chunk.Pos.Origin;
                meshes.Enqueue((new Vector3(o.X - min.X, o.Y - min.Y, o.Z - min.Z), WorldRenderer.ToArrays(r.Opaque), WorldRenderer.ToArrays(r.Liquid), WorldRenderer.ToArrays(r.Glass)));
            });
        }
        catch (OperationCanceledException) { } // inzwischen zeigt die Vorschau etwas anderes
        catch (AggregateException e) { GD.PushError($"Bauvorschau: {e.InnerException}"); }
    }

    public override void _Process(double delta)
    {
        if (IsVisibleInTree() && GetChildCount() > 0 && (_match -= delta) <= 0)
        {
            _match = MatchEvery;
            BlockMaterials.MatchGhost();
        }
        for (int i = 0; i < UploadsPerFrame && _meshes.TryDequeue(out var m); i++)
        {
            var solid = new ArrayMesh();
            var clear = new ArrayMesh();
            Add(solid, m.Solid, BlockMaterials.Ghost);
            Add(clear, m.Liquid, BlockMaterials.Liquid);
            Add(clear, m.Glass, BlockMaterials.Glass);
            _tint ??= new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, AlbedoColor = new Color(0.55f, 0.85f, 1, 0.22f),
            };
            if (solid.GetSurfaceCount() > 0) AddChild(new MeshInstance3D { Mesh = solid, Position = m.At, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            if (clear.GetSurfaceCount() > 0) AddChild(new MeshInstance3D { Mesh = clear, Position = m.At, Transparency = Faint, MaterialOverlay = _tint, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });

            static void Add(ArrayMesh mesh, WorldRenderer.Arrays a, Material material)
            {
                if (a.Indices.Length == 0) return;
                int surface = mesh.GetSurfaceCount();
                mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a.ToGodot());
                mesh.SurfaceSetMaterial(surface, material);
            }
        }
    }
}
