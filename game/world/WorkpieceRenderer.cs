using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Zeichnet die Werkstücke am Boden (Feuerstein klopfen, Ton formen) aus kleinen Würfeln (1/16 Block), wie der Server sie meldet.
/// Klopfen: die Vorlage dunkel, was weg muss, hell. Formen: Ton grau, Würfel, die nicht zur Vorlage gehören, rot; was in der
/// aktuellen Schicht noch fehlt, schimmert durchsichtig gelb. Ohne gewählte Vorlage liegt nur ein Knollen oder Klumpen da.
/// </summary>
public partial class WorkpieceRenderer : Node3D
{
    private const float V = 1f / Workpieces.Size;
    private static readonly Color FlintKeep = new(0.22f, 0.20f, 0.22f), FlintWarm = new(0.30f, 0.23f, 0.18f);
    private static readonly Color FlintAway = new(0.55f, 0.52f, 0.50f), FlintRind = new(0.84f, 0.80f, 0.69f);
    private static readonly Color StoneKeep = new(0.36f, 0.35f, 0.34f);
    private static readonly Color StoneAway = new(0.66f, 0.64f, 0.6f);
    private static readonly Color Clay = new(0.6f, 0.6f, 0.66f), FireClay = new(0.8f, 0.74f, 0.62f), RedClay = new(0.66f, 0.35f, 0.25f);
    private static readonly Color ClayWrong = new(0.8f, 0.36f, 0.3f);
    private static readonly Color Ghost = new(1f, 0.86f, 0.45f, 0.38f);

    /// <summary>Klopfen: Farbe der Vorlage (dunkel) und dessen, was weg muss (hell); neue Werkstoffe aus ihrer Farbe.</summary>
    private static (Color Keep, Color Away) KnapColors(WorkKind kind)
    {
        if (kind == WorkKind.Knapping) return (FlintKeep, FlintAway);
        if (kind == WorkKind.StoneKnapping) return (StoneKeep, StoneAway);
        if (Workpieces.IsCarving(kind)) return WoodColors(Workpieces.WoodOf(kind));
        var (r, g, b) = Workpieces.StoneOf(kind)!.Color;
        var own = new Color(r / 255f, g / 255f, b / 255f);
        return (own.Darkened(0.25f), own.Lightened(0.35f));
    }

    private static readonly Dictionary<int, (Color, Color)> WoodShades = new();

    /// <summary>Schnitzen: der Stab in der Farbe der Bretter dieser Holzart, was weg muss, dunkler mit einem Stich der Rinde.</summary>
    private static (Color Keep, Color Away) WoodColors(int wood)
    {
        if (WoodShades.TryGetValue(wood, out var known)) return known;
        var kind = GunWood.Kind(wood) ?? TreeKind.Oak;
        ushort log = Trees.LogOf(kind), cut = Trees.Def(kind).Planks is > 0 and var planks ? planks : log;
        Color inner = Average(BlockRegistry.Get(cut).TileSide), bark = Average(BlockRegistry.Get(log).TileSide);
        return WoodShades[wood] = (inner.Lightened(0.12f), inner.Lerp(bark, 0.7f).Darkened(0.2f));
    }

    private static Color Average(int tile)
    {
        var rgba = Selfcraft.Core.Meshing.TextureAtlas.BuildTileRgba(tile);
        double r = 0, g = 0, b = 0, n = 0;
        for (int i = 0; i < rgba.Length; i += 4)
        {
            if (rgba[i + 3] < 128) continue;
            (r, g, b, n) = (r + rgba[i], g + rgba[i + 1], b + rgba[i + 2], n + 255);
        }
        return n == 0 ? new Color(0.5f, 0.4f, 0.3f) : new Color((float)(r / n), (float)(g / n), (float)(b / n));
    }

    /// <summary>
    /// Farbe eines Würfels, damit man den Werkstoff sieht: Feuerstein dunkel mit braunen Flecken und außen heller Rinde, Stein
    /// gesprenkelt. Hell bleibt, was weg muss, dunkel die Vorlage.
    /// </summary>
    private static Color KnapColor(WorkKind kind, int x, int y, bool keep)
    {
        var (dark, light) = KnapColors(kind);
        double grain = Selfcraft.Core.Gen.Hashing.Unit(4231, x, y, 1);
        float shade = (float)(Selfcraft.Core.Gen.Hashing.Unit(4232, x, y, 2) - 0.5) * 0.09f;
        var color = keep ? dark : light;
        if (kind == WorkKind.Knapping)
        {
            double dx = (x - 7.5) / 6.5, dy = (y - 7.5) / 5.5;
            if (keep) color = Selfcraft.Core.Gen.Hashing.Unit(4233, x / 2, y / 2, 3) < 0.18 ? FlintWarm : dark;
            else if (dx * dx + dy * dy + grain * 0.25 > 0.72) color = FlintRind;
        }
        else if (Workpieces.IsCarving(kind)) color = Selfcraft.Core.Gen.Hashing.Unit(4234, x, y / 5, 4) is var fibre && fibre < 0.3 ? color.Darkened(0.12f) : fibre > 0.8 ? color.Lightened(0.08f) : color; // Fasern längs
        else if (kind == WorkKind.StoneKnapping) color = grain < 0.14 ? color.Lightened(0.3f) : grain > 0.86 ? color.Darkened(0.35f) : color;
        return new Color(color.R + shade, color.G + shade, color.B + shade);
    }

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly Dictionary<BlockPos, Piece> _pieces = new();
    private double _lightTimer;

    public WorkpieceRenderer(GameClient client, WorldRenderer renderer)
    {
        _client = client;
        _renderer = renderer;
    }

    /// <summary>Tageshelligkeit 0..1 (vom Himmel).</summary>
    public float Daylight { get; set; } = 1;

    public int Count => _pieces.Count;

    private sealed class Piece
    {
        public required MeshInstance3D Node { get; init; }
        public required StandardMaterial3D Solid { get; init; }
        public required StandardMaterial3D Glow { get; init; }
        public int Sky { get; set; } = 15;
        public int Block { get; set; }
    }

    public override void _Ready() => _renderer.OriginShifted += Reposition;

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    /// <summary>Neuer Stand vom Server: Würfel neu aufbauen oder das Stück entfernen.</summary>
    public void Refresh(BlockPos pos)
    {
        if (!_client.Workpieces.TryGetValue(pos, out var w))
        {
            if (_pieces.Remove(pos, out var gone)) gone.Node.QueueFree();
            return;
        }
        if (!_pieces.TryGetValue(pos, out var p))
        {
            p = new Piece
            {
                Node = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off },
                Solid = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    VertexColorUseAsAlbedo = true,
                    VertexColorIsSrgb = true,
                    CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                },
                Glow = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    VertexColorUseAsAlbedo = true,
                    VertexColorIsSrgb = true,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                    NoDepthTest = false,
                },
            };
            AddChild(p.Node);
            _pieces[pos] = p;
            UpdateLight(pos, p);
        }
        p.Node.Mesh = Build(w, p);
        p.Node.Position = _renderer.ToLocal(pos);
        ApplyLight(p);
    }

    public override void _Process(double delta)
    {
        _lightTimer -= delta;
        bool relight = _lightTimer <= 0;
        if (relight) _lightTimer = 0.5;
        foreach (var (pos, p) in _pieces)
        {
            if (relight) UpdateLight(pos, p);
            ApplyLight(p);
        }
    }

    private void Reposition()
    {
        foreach (var (pos, p) in _pieces) p.Node.Position = _renderer.ToLocal(pos);
    }

    private void UpdateLight(BlockPos pos, Piece p)
    {
        if (_client.World.IsLoaded(pos.X, pos.Y, pos.Z)) (p.Sky, p.Block) = LightRegion.At(_client.World, pos.X, pos.Y, pos.Z);
    }

    private void ApplyLight(Piece p)
    {
        static float Curve(float l) => 0.025f + 0.975f * MathF.Pow(Math.Clamp(l, 0, 1), 1.35f);
        float b = Math.Max(Curve(p.Sky / 15f * Daylight), Curve(p.Block / 15f) * 0.95f);
        p.Solid.AlbedoColor = new Color(b, b, b);
        p.Glow.AlbedoColor = new Color(Math.Max(b, 0.5f), Math.Max(b, 0.5f), Math.Max(b, 0.5f));
    }

    /// <summary>Würfel des Stücks als Netz: feste Würfel und (beim Formen) die durchsichtigen Würfel, die noch fehlen.</summary>
    private static Mesh Build(Workpiece w, Piece p)
    {
        int n = Workpieces.Size, layers = Workpieces.MaxLayers;
        var solid = new Color?[n * n * layers];
        var ghost = new bool[n * n * layers];
        int I(int x, int y, int l) => (l * n + y) * n + x;

        if (w.Template is not { } r)
        {
            // Noch keine Vorlage: ein flacher Feuersteinknollen, ein gespaltenes Scheit oder ein Tonklumpen
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                bool knap = Workpieces.IsKnapping(w.Kind);
                double dx = (x - 7.5) / (knap ? 6.5 : 3.2), dy = (y - 7.5) / (knap ? 5.5 : 3.2);
                if (Workpieces.IsCarving(w.Kind) ? x is < 4 or > 11 : dx * dx + dy * dy > 1) continue;
                var lump = w.Kind == WorkKind.FireClay ? FireClay : w.Kind == WorkKind.RedClay ? RedClay : Clay;
                solid[I(x, y, 0)] = knap ? KnapColor(w.Kind, x, y, keep: false) : lump;
                if (Workpieces.IsClay(w.Kind) && dx * dx + dy * dy < 0.5) solid[I(x, y, 1)] = lump;
            }
        }
        else
        {
            bool clay = Workpieces.IsClay(w.Kind);
            var lumpColor = w.Kind == WorkKind.FireClay ? FireClay : w.Kind == WorkKind.RedClay ? RedClay : Clay;
            int current = w.CurrentLayer();
            for (int l = 0; l < w.Layers; l++)
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                bool want = r.At(x, y, l);
                if (w.At(x, y, l)) solid[I(x, y, l)] = clay ? (want ? lumpColor : ClayWrong) : KnapColor(w.Kind, x, y, want);
                else if (clay && want && l == current) ghost[I(x, y, l)] = true;
            }
        }

        var mesh = new ArrayMesh();
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        int faces = 0;
        for (int l = 0; l < layers; l++)
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
            if (solid[I(x, y, l)] is { } c)
                faces += AddCube(st, x, y, l, c, (ax, ay, al) =>
                    ax >= 0 && ax < n && ay >= 0 && ay < n && al >= 0 && al < layers && solid[I(ax, ay, al)] is not null, 0);
        if (faces > 0)
        {
            st.SetMaterial(p.Solid);
            st.Commit(mesh);
        }

        st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        faces = 0;
        for (int l = 0; l < layers; l++)
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
            if (ghost[I(x, y, l)])
                faces += AddCube(st, x, y, l, Ghost, (ax, ay, al) =>
                    ax >= 0 && ax < n && ay >= 0 && ay < n && al >= 0 && al < layers && (ghost[I(ax, ay, al)] || solid[I(ax, ay, al)] is not null), 0.004f);
        if (faces > 0)
        {
            st.SetMaterial(p.Glow);
            st.Commit(mesh);
        }
        return mesh;
    }

    /// <summary>Würfel an (x, y, Schicht) mit Flächen nur dort, wo kein Nachbar liegt. Die Seiten sind verschieden hell.</summary>
    private static int AddCube(SurfaceTool st, int x, int y, int l, Color c, Func<int, int, int, bool> filled, float inset)
    {
        float x0 = x * V + inset, x1 = (x + 1) * V - inset;
        float y0 = l * V + inset, y1 = (l + 1) * V - inset;
        float z0 = y * V + inset, z1 = (y + 1) * V - inset;
        int count = 0;
        void Quad(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, float shade)
        {
            var col = new Color(c.R * shade, c.G * shade, c.B * shade, c.A);
            foreach (var v in new[] { a, b, cc, a, cc, d })
            {
                st.SetColor(col);
                st.AddVertex(v);
            }
            count++;
        }
        if (!filled(x, y, l + 1)) Quad(new(x0, y1, z0), new(x1, y1, z0), new(x1, y1, z1), new(x0, y1, z1), 1.0f);
        if (!filled(x, y, l - 1)) Quad(new(x0, y0, z0), new(x0, y0, z1), new(x1, y0, z1), new(x1, y0, z0), 0.55f);
        if (!filled(x - 1, y, l)) Quad(new(x0, y0, z0), new(x0, y1, z0), new(x0, y1, z1), new(x0, y0, z1), 0.8f);
        if (!filled(x + 1, y, l)) Quad(new(x1, y0, z0), new(x1, y0, z1), new(x1, y1, z1), new(x1, y1, z0), 0.8f);
        if (!filled(x, y - 1, l)) Quad(new(x0, y0, z0), new(x1, y0, z0), new(x1, y1, z0), new(x0, y1, z0), 0.68f);
        if (!filled(x, y + 1, l)) Quad(new(x0, y0, z1), new(x0, y1, z1), new(x1, y1, z1), new(x1, y0, z1), 0.68f);
        return count;
    }
}
