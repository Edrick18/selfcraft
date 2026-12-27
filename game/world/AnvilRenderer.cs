using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Amboss-Umbau, Teil A: zeichnet, was auf den Ambossen liegt (<see cref="GameClient.Anvils"/>), aus kleinen Würfeln (1/16 Block) auf
/// der Bahn. Das Raster dreht sich mit dem Amboss (x zum Horn). Metall hat seine Farbe und glüht mit der Temperatur (innen heller, an den
/// Kanten dunkler), Schlacke ist dunkel. Teil C: Ist eine Vorlage gewählt, zeigt ein grüner Umriss, wo noch Metall fehlt; was zu viel ist
/// (auch Schlacke), ist violett umrandet. Mit dem Hammer in der Hand zeigt ein Rahmen, was der nächste Schlag trifft, beim Stauchen ein
/// Pfeil, wohin der Würfel geht.
/// </summary>
public partial class AnvilRenderer : Node3D
{
    private const float V = 1f / AnvilWork.Size;

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly Dictionary<BlockPos, Piece> _pieces = new();
    private (BlockPos Anvil, StrikeMark Mark)? _aim;
    private double _lightTimer;

    public AnvilRenderer(GameClient client, WorldRenderer renderer)
    {
        _client = client;
        _renderer = renderer;
    }

    /// <summary>Tageshelligkeit 0..1 (vom Himmel).</summary>
    public float Daylight { get; set; } = 1;

    /// <summary>Für den Probelauf: wie viele Würfel an dieser Stelle gezeichnet werden (0 = nichts).</summary>
    public int VoxelsAt(BlockPos pos) => _pieces.TryGetValue(pos, out var p) ? p.Voxels : 0;

    /// <summary>Für den Probelauf: ob das Stück an dieser Stelle glüht.</summary>
    public bool GlowsAt(BlockPos pos) => _pieces.TryGetValue(pos, out var p) && p.Hot;

    /// <summary>Für den Probelauf: Würfel, an denen Metall fehlt (grün), und überzählige Würfel (violett) an dieser Stelle.</summary>
    public (int Missing, int Extra) OutlineAt(BlockPos pos) => _pieces.TryGetValue(pos, out var p) ? (p.Missing, p.Extra) : (0, 0);

    /// <summary>Für den Probelauf: der gezeichnete Rahmen für den nächsten Schlag an dieser Stelle, sonst null.</summary>
    public StrikeMark? AimAt(BlockPos pos) =>
        _aim is { } a && a.Anvil == pos && _pieces.TryGetValue(pos, out var p) && p.Aim.Mesh is not null ? a.Mark : null;

    private static readonly Color Purple = new(0.78f, 0.22f, 0.95f);
    private static readonly Color GhostLine = new(0.3f, 1f, 0.45f, 0.85f), GhostFill = new(0.3f, 1f, 0.45f, 0.14f), ExtraLine = new(0.85f, 0.3f, 1f, 0.9f);
    private static readonly Color FrameColor = new(0.02f, 0.02f, 0.02f), BlockedColor = new(1f, 0.1f, 0.06f), TargetColor = new(1f, 0.96f, 0.72f);

    private sealed class Piece
    {
        public required Node3D Pivot { get; init; }
        public required MeshInstance3D Node { get; init; }
        public required MeshInstance3D Ghost { get; init; }
        public required MeshInstance3D Aim { get; init; }
        /// <summary>Ein fertiges Werkzeug: sein Körper, flach auf der Bahn.</summary>
        public required MeshInstance3D Tool { get; init; }
        public required StandardMaterial3D Material { get; init; }
        public int Voxels { get; set; }
        public int Missing { get; set; }
        public int Extra { get; set; }
        public bool Hot { get; set; }
        public double Heat { get; set; }
        public int Sky { get; set; }
        public int Block { get; set; }
    }

    public override void _Ready() => _renderer.OriginShifted += Reposition;

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    public void Refresh(BlockPos pos)
    {
        if (!_client.Anvils.TryGetValue(pos, out var view))
        {
            if (_pieces.Remove(pos, out var gone)) gone.Pivot.QueueFree();
            if (_aim?.Anvil == pos) _aim = null;
            return;
        }
        if (!_pieces.TryGetValue(pos, out var p))
        {
            var pivot = new Node3D();
            var node = Part(null);
            var ghost = Part(new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                VertexColorUseAsAlbedo = true,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            });
            var aim = Part(new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                VertexColorUseAsAlbedo = true,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            });
            pivot.AddChild(node);
            pivot.AddChild(ghost);
            pivot.AddChild(aim);
            var tool = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            pivot.AddChild(tool);
            p = new Piece
            {
                Pivot = pivot,
                Node = node,
                Ghost = ghost,
                Aim = aim,
                Tool = tool,
                Material = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    VertexColorUseAsAlbedo = true,
                    VertexColorIsSrgb = true,
                    CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                },
            };
            AddChild(pivot);
            _pieces[pos] = p;
            UpdateLight(pos, p);
        }
        p.Heat = Heat.Of(view.Item);
        p.Hot = p.Heat >= Heat.GlowFrom;
        (p.Node.Mesh, p.Voxels, p.Extra) = Build(view, p.Heat, p.Material);
        (p.Ghost.Mesh, p.Missing) = BuildGhost(view);
        LayTool(p, view.Item);
        Turn(pos, p);
        Place(pos, p);
        ApplyLight(p);
    }

    /// <summary>Für den Probelauf: ob auf diesem Amboss ein fertiges Werkzeug zu sehen ist.</summary>
    public bool ToolAt(BlockPos pos) => _pieces.TryGetValue(pos, out var p) && p.Tool.Mesh is not null;

    /// <summary>Fertiges Werkzeug liegt flach auf der Bahn, der Kopf zum Horn; glühend oder schon gehärtet, wie es ist.</summary>
    private static void LayTool(Piece p, ItemStack item)
    {
        if (!Hardening.HoldsHeat(item.Id)) { p.Tool.Mesh = null; return; }
        const float size = 0.62f;
        p.Tool.Mesh = ItemMeshes.Get(item.Id, Hardening.Look(item));
        var upright = new Basis(Vector3.Back, Mathf.DegToRad(-Models.ToolTurn)); // wie in der Hand: das Netz steht sonst schräg
        var lying = new Basis(Vector3.Back, Vector3.Right, Vector3.Up); // Kopf (Y) nach +X, Dicke (Z) nach oben
        var box = p.Tool.Mesh.GetAabb();
        p.Tool.Transform = new Transform3D((lying * upright).Scaled(Vector3.One * size), new Vector3(0, -box.Position.Z * size, 0));
    }

    private static MeshInstance3D Part(Material? material) => new()
    {
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Position = new Vector3(-0.5f, 0, -0.5f), MaterialOverride = material,
    };

    /// <summary>Den Rahmen für den nächsten Schlag setzen oder (null) wegnehmen.</summary>
    public void ShowAim((BlockPos Anvil, StrikeMark Mark)? aim)
    {
        if (_aim == aim) return;
        if (_aim is { } old && _pieces.TryGetValue(old.Anvil, out var was)) was.Aim.Mesh = null;
        _aim = null;
        if (aim is { } a && _pieces.TryGetValue(a.Anvil, out var p))
        {
            p.Aim.Mesh = BuildAim(a.Mark);
            _aim = aim;
        }
    }

    public override void _Process(double delta)
    {
        _lightTimer -= delta;
        bool relight = _lightTimer <= 0;
        if (relight) _lightTimer = 0.5;
        foreach (var (pos, p) in _pieces)
        {
            if (relight)
            {
                UpdateLight(pos, p);
                Turn(pos, p); // der Block kann nach der Meldung angekommen sein
            }
            ApplyLight(p);
        }
    }

    /// <summary>Das Raster mit dem Amboss drehen (Richtung 1 = Horn nach +Z, also −90° um Y).</summary>
    private void Turn(BlockPos pos, Piece p)
    {
        ushort b = _client.World.GetBlock(pos);
        int facing = Anvils.Is(b) ? Anvils.Facing(b) : 0;
        p.Pivot.Rotation = new Vector3(0, -Mathf.Pi / 2 * facing, 0);
    }

    private void Place(BlockPos pos, Piece p) =>
        p.Pivot.Position = _renderer.ToLocal(pos) + new Vector3(0.5f, Anvils.Top * V, 0.5f);

    private void Reposition()
    {
        foreach (var (pos, p) in _pieces) Place(pos, p);
    }

    private void UpdateLight(BlockPos pos, Piece p)
    {
        if (_client.World.IsLoaded(pos.X, pos.Y, pos.Z)) (p.Sky, p.Block) = LightSpots.Of(_client.World).At(pos.X, pos.Y, pos.Z);
    }

    private void ApplyLight(Piece p)
    {
        static float Curve(float l) => 0.025f + 0.975f * MathF.Pow(Math.Clamp(l, 0, 1), 1.35f);
        float b = Math.Max(Curve(p.Sky / 15f * Daylight), Curve(p.Block / 15f) * 0.95f);
        if (p.Tool.Mesh is not null) ItemMeshes.SetLight(p.Tool, p.Sky, p.Block);
        // glühendes Metall leuchtet selbst (Grafik-Plan, Teil 1), je heißer, desto mehr; nicht so hell, dass der Farbverlauf ausbleicht
        if (p.Hot) b = 1.05f + (float)Math.Clamp((p.Heat - 600) / 600, 0, 1) * 0.45f;
        p.Material.AlbedoColor = new Color(b, b, b);
    }

    /// <summary>Farbe des Metalls bei dieser Temperatur: kalt die Metallfarbe, glühend von Dunkelrot bis Weißgelb.</summary>
    public static Color MetalColor(ushort item, double t)
    {
        var m = Forging.HeatMetal(item) ?? Selfcraft.Core.Items.Metal.Iron;
        var (r, g, b) = TextureAtlas.MetalColor(m);
        var cold = new Color(r / 255f, g / 255f, b / 255f);
        if (t < Heat.GlowFrom) return cold;
        // Glühfarben wie bei Schmiedeeisen: dunkelrot, rot, orange, gelb, weißgelb
        (double T, Color C)[] steps =
        [
            (Heat.GlowFrom, new Color(0.45f, 0.06f, 0.03f)), (650, new Color(0.85f, 0.16f, 0.04f)), (850, new Color(1f, 0.42f, 0.06f)),
            (1050, new Color(1f, 0.72f, 0.2f)), (1250, new Color(1f, 0.93f, 0.66f)),
        ];
        var glow = steps[^1].C;
        for (int i = 1; i < steps.Length; i++)
            if (t < steps[i].T)
            {
                glow = steps[i - 1].C.Lerp(steps[i].C, (float)((t - steps[i - 1].T) / (steps[i].T - steps[i - 1].T)));
                break;
            }
        float mix = (float)Math.Clamp((t - Heat.GlowFrom) / 200, 0, 1) * 0.9f;
        return cold.Lerp(glow, mix);
    }

    private static (Mesh, int, int) Build(AnvilView view, double t, Material material)
    {
        var v = view.Voxels;
        bool hot = t >= Heat.GlowFrom;
        var metal = MetalColor(view.Item.Id, t);
        var slag = hot ? new Color(0.36f, 0.16f, 0.1f) : new Color(0.23f, 0.22f, 0.24f);
        var template = Forging.Get(view.Recipe);
        int n = AnvilWork.Size, layers = AnvilWork.Layers, extra = 0;
        bool Filled(int x, int y, int l) => x >= 0 && x < n && y >= 0 && y < n && l >= 0 && l < layers && v[AnvilWork.Index(x, y, l)] != AnvilWork.Empty;

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        int count = 0;
        for (int l = 0; l < layers; l++)
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            byte c = v[AnvilWork.Index(x, y, l)];
            if (c == AnvilWork.Empty) continue;
            count++;
            bool isSlag = c == AnvilWork.Slag;
            bool tooMuch = template is not null && (isSlag || l >= SmithPiece.WantedHeight(template, view.Turns, x, y));
            if (tooMuch) extra++;
            AddCube(st, x, y, l, (cx, cy, cl) =>
            {
                var col = isSlag ? slag
                    : hot ? MetalColor(view.Item.Id, Math.Max(Heat.GlowFrom, t + AnvilMarks.HeatOffset(v, cx, cy, cl)))
                    : metal;
                return tooMuch ? col.Lerp(Purple, isSlag ? 0.2f : 0.08f) : col; // die violette Kante zeigt es, der Farbverlauf bleibt
            }, Filled);
        }
        var mesh = new ArrayMesh();
        if (count == 0) return (mesh, 0, 0);
        st.SetMaterial(material);
        st.Commit(mesh);
        return (mesh, count, extra);
    }

    /// <summary>
    /// Umriss der Vorlage: grüne Kanten um alles, wo Metall fehlt, mit einem Hauch Grün auf den Deckflächen; violette Kanten um alles,
    /// was zu viel ist.
    /// </summary>
    private static (Mesh?, int) BuildGhost(AnvilView view)
    {
        if (Forging.Get(view.Recipe) is not { } t) return (null, 0);
        var v = view.Voxels;
        int n = AnvilWork.Size;
        bool Inside(int x, int y, int l) => x >= 0 && x < n && y >= 0 && y < n && l >= 0 && l < AnvilWork.Layers;
        bool Missing(int x, int y, int l) => Inside(x, y, l) && l < SmithPiece.WantedHeight(t, view.Turns, x, y) && v[AnvilWork.Index(x, y, l)] == AnvilWork.Empty;
        bool Extra(int x, int y, int l) => Inside(x, y, l) && v[AnvilWork.Index(x, y, l)] is var c && c != AnvilWork.Empty
                                           && (c == AnvilWork.Slag || l >= SmithPiece.WantedHeight(t, view.Turns, x, y));
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        int count = 0, drawn = 0;
        for (int l = 0; l < AnvilWork.Layers; l++)
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            if (!Missing(x, y, l)) continue;
            count++;
            if (Missing(x, y, l + 1)) continue;
            float h = (l + 1) * V - 0.001f;
            Quad(st, new(x * V, h, y * V), new((x + 1) * V, h, y * V), new((x + 1) * V, h, (y + 1) * V), new(x * V, h, (y + 1) * V), GhostFill);
        }
        foreach (var (edges, color, thick) in new[]
                 {
                     (AnvilMarks.Outline(Missing), GhostLine, 0.0045f),
                     (AnvilMarks.Outline(Extra), ExtraLine, 0.0055f),
                 })
        foreach (var (x, y, l, axis) in edges)
        {
            drawn++;
            var a = new Vector3(x * V, l * V, y * V);
            var b = a + new Vector3(axis == 0 ? V : 0, axis == 1 ? V : 0, axis == 2 ? V : 0);
            var half = Vector3.One * (thick / 2);
            Box(st, a - half, b + half, color);
        }
        if (drawn == 0) return (null, count);
        var mesh = new ArrayMesh();
        st.Commit(mesh);
        return (mesh, count);
    }

    /// <summary>Rahmen um das, was der Schlag trifft (rot, wenn er nichts bewirkt); beim Stauchen Zielrahmen und Pfeil.</summary>
    private static Mesh BuildAim(StrikeMark m)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var lo = new Vector3(m.X * V, m.Layer * V, m.Y * V);
        var hi = new Vector3((m.X + m.SizeX) * V, (m.Layer + 1) * V, (m.Y + m.SizeY) * V);
        Frame(st, lo - Vector3.One * 0.004f, hi + Vector3.One * 0.004f, 0.007f, m.Works ? FrameColor : BlockedColor);
        if (m.Target is { } to)
        {
            var tlo = new Vector3(to.X * V, to.Layer * V, to.Y * V);
            Frame(st, tlo - Vector3.One * 0.001f, tlo + Vector3.One * (V + 0.001f), 0.004f, TargetColor);
            // Pfeil knapp über beiden Würfeln von der Mitte des einen zur Mitte des anderen
            float h = (Math.Max(m.Layer, to.Layer) + 1) * V + V * 0.55f;
            var from = new Vector3((m.X + 0.5f) * V, h, (m.Y + 0.5f) * V);
            var tip = new Vector3((to.X + 0.5f) * V, h, (to.Y + 0.5f) * V);
            var dir = (tip - from).Normalized();
            var side = dir.Cross(Vector3.Up);
            var neck = tip - dir * (V * 0.6f);
            var half = Vector3.One * 0.006f;
            Box(st, from.Min(neck) - half, from.Max(neck) + half, TargetColor);
            foreach (var wing in new[] { side, Vector3.Up })
            foreach (var p in new[] { tip, neck + wing * (V * 0.45f), neck - wing * (V * 0.45f) })
            {
                st.SetColor(TargetColor);
                st.AddVertex(p);
            }
        }
        var mesh = new ArrayMesh();
        st.Commit(mesh);
        return mesh;
    }

    private static void Frame(SurfaceTool st, Vector3 lo, Vector3 hi, float thick, Color c)
    {
        var half = Vector3.One * (thick / 2);
        for (int axis = 0; axis < 3; axis++)
        for (int i = 0; i < 4; i++)
        {
            int u = (axis + 1) % 3, w = (axis + 2) % 3;
            var a = lo;
            a[u] = (i & 1) == 0 ? lo[u] : hi[u];
            a[w] = (i & 2) == 0 ? lo[w] : hi[w];
            var b = a;
            b[axis] = hi[axis];
            Box(st, a - half, b + half, c);
        }
    }

    private static void Box(SurfaceTool st, Vector3 a, Vector3 b, Color c)
    {
        Vector3 P(int x, int y, int z) => new(x == 0 ? a.X : b.X, y == 0 ? a.Y : b.Y, z == 0 ? a.Z : b.Z);
        Quad(st, P(0, 1, 0), P(1, 1, 0), P(1, 1, 1), P(0, 1, 1), c);
        Quad(st, P(0, 0, 0), P(0, 0, 1), P(1, 0, 1), P(1, 0, 0), c);
        Quad(st, P(0, 0, 0), P(0, 1, 0), P(0, 1, 1), P(0, 0, 1), c);
        Quad(st, P(1, 0, 0), P(1, 0, 1), P(1, 1, 1), P(1, 1, 0), c);
        Quad(st, P(0, 0, 0), P(1, 0, 0), P(1, 1, 0), P(0, 1, 0), c);
        Quad(st, P(0, 0, 1), P(0, 1, 1), P(1, 1, 1), P(1, 0, 1), c);
    }

    private static void Quad(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
    {
        foreach (var p in new[] { a, b, c, a, c, d })
        {
            st.SetColor(color);
            st.AddVertex(p);
        }
    }

    /// <summary>
    /// Würfel an (x, y, Schicht) mit Flächen nur dort, wo kein Nachbar liegt; die Seiten sind verschieden hell. <paramref name="color"/>
    /// gibt die Farbe je Würfelecke (x, y, Schicht), damit glühendes Metall einen Verlauf hat.
    /// </summary>
    private static void AddCube(SurfaceTool st, int x, int y, int l, Func<int, int, int, Color> color, Func<int, int, int, bool> filled)
    {
        float x0 = x * V, x1 = (x + 1) * V, y0 = l * V, y1 = (l + 1) * V, z0 = y * V, z1 = (y + 1) * V;
        void Face(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, float shade)
        {
            foreach (var p in new[] { a, b, cc, a, cc, d })
            {
                var c = color((int)MathF.Round(p.X / V), (int)MathF.Round(p.Z / V), (int)MathF.Round(p.Y / V));
                st.SetColor(new Color(c.R * shade, c.G * shade, c.B * shade, c.A));
                st.AddVertex(p);
            }
        }
        if (!filled(x, y, l + 1)) Face(new(x0, y1, z0), new(x1, y1, z0), new(x1, y1, z1), new(x0, y1, z1), 1.0f);
        if (!filled(x, y, l - 1)) Face(new(x0, y0, z0), new(x0, y0, z1), new(x1, y0, z1), new(x1, y0, z0), 0.55f);
        if (!filled(x - 1, y, l)) Face(new(x0, y0, z0), new(x0, y1, z0), new(x0, y1, z1), new(x0, y0, z1), 0.8f);
        if (!filled(x + 1, y, l)) Face(new(x1, y0, z0), new(x1, y0, z1), new(x1, y1, z1), new(x1, y1, z0), 0.8f);
        if (!filled(x, y - 1, l)) Face(new(x0, y0, z0), new(x1, y0, z0), new(x1, y1, z0), new(x0, y1, z0), 0.68f);
        if (!filled(x, y + 1, l)) Face(new(x0, y0, z1), new(x0, y1, z1), new(x1, y1, z1), new(x1, y0, z1), 0.68f);
    }
}
