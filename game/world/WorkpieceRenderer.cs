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
/// Zeichnet die Werkstücke am Boden (Stein schlagen, Holz schnitzen, Ton formen), wie der Server sie meldet. Der Körper ist aus seinem Stoff
/// (<see cref="Models.WorkBody"/>) und liegt im Licht wie jeder Block. Darüber liegen die Zeichen: Um die Form läuft ein heller Umriss, was
/// noch weg muss, ist orange. Ton: Würfel, die nicht zur Vorlage gehören, sind rot, was in der aktuellen Schicht fehlt, schimmert gelb.
/// </summary>
public partial class WorkpieceRenderer : Node3D
{
    private const float V = 1f / Workpieces.Size;
    /// <summary>So hoch schweben die Zeichen über der Fläche, damit nichts flimmert, und so breit ist ein Strich (Blöcke).</summary>
    private const float Lift = 0.0022f, Line = 0.011f, Seam = 0.006f;

    private static readonly Color Away = new(1f, 0.5f, 0.14f, 0.13f), AwaySeam = new(1f, 0.52f, 0.16f, 0.62f), Outline = new(1f, 0.93f, 0.72f, 0.95f);
    private static readonly Color ClayWrong = new(0.95f, 0.16f, 0.08f, 0.45f);
    private static readonly Color Ghost = new(1f, 0.86f, 0.45f, 0.38f);

    /// <summary>Beim Schlagen sind diese Würfel abgesprungen (Ort, Stück vorher, Würfel).</summary>
    public Action<BlockPos, Workpiece, IReadOnlyList<(int X, int Y)>>? Shed { get; set; }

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
        public required MeshInstance3D Marks { get; init; }
        public required StandardMaterial3D Glow { get; init; }
        public Workpiece? Last { get; set; }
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
            var node = new MeshInstance3D(); // wirft Schatten wie jeder kleine Körper
            var marks = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            node.AddChild(marks);
            p = new Piece
            {
                Node = node,
                Marks = marks,
                Glow = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    VertexColorUseAsAlbedo = true,
                    VertexColorIsSrgb = true,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                },
            };
            AddChild(p.Node);
            _pieces[pos] = p;
            UpdateLight(pos, p);
        }
        if (p.Last is { } before && before.Recipe == w.Recipe && Workpieces.IsKnapping(w.Kind) && Shed is not null)
        {
            var gone = new List<(int, int)>();
            for (int y = 0; y < Workpieces.Size; y++)
            for (int x = 0; x < Workpieces.Size; x++)
                if (before.At(x, y, 0) && !w.At(x, y, 0)) gone.Add((x, y));
            if (gone.Count > 0) Shed(pos, before, gone);
        }
        p.Last = w;
        p.Node.Mesh = Body(w, p);
        p.Marks.Mesh = Marks(w, p);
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
            if (relight && UpdateLight(pos, p) && p.Last is { } w) p.Node.Mesh = Body(w, p);
            ApplyLight(p);
        }
    }

    private void Reposition()
    {
        foreach (var (pos, p) in _pieces) p.Node.Position = _renderer.ToLocal(pos);
    }

    /// <summary>Licht an der Stelle neu lesen; wahr, wenn es sich geändert hat.</summary>
    private bool UpdateLight(BlockPos pos, Piece p)
    {
        if (!_client.World.IsLoaded(pos.X, pos.Y, pos.Z)) return false;
        var light = LightSpots.Of(_client.World).At(pos.X, pos.Y, pos.Z);
        if (light == (p.Sky, p.Block)) return false;
        (p.Sky, p.Block) = light;
        return true;
    }

    private void ApplyLight(Piece p)
    {
        static float Curve(float l) => 0.025f + 0.975f * MathF.Pow(Math.Clamp(l, 0, 1), 1.35f);
        float b = Math.Max(Curve(p.Sky / 15f * Daylight), Curve(p.Block / 15f) * 0.95f);
        b = Math.Max(b, 0.4f); // auch nachts muss man sehen, was weg soll
        p.Glow.AlbedoColor = new Color(b, b, b);
    }

    private static ArrayMesh Body(Workpiece w, Piece p)
    {
        var data = new MeshData();
        Models.Emit(data, Models.WorkBody(w), 0, 0, 0, p.Sky / 15f, p.Block / 15f);
        var mesh = new ArrayMesh();
        BlockMaterials.AddSurfaces(mesh, data);
        return mesh;
    }

    /// <summary>Die Zeichen über dem Stück: was weg muss, der Umriss der Form und beim Ton, was noch fehlt.</summary>
    private static ArrayMesh? Marks(Workpiece w, Piece p)
    {
        if (w.Template is not { } r) return null;
        const int n = Workpieces.Size;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        int faces = 0;
        // Ein liegendes Rechteck, Maße in Blöcken
        void Flat(float x0, float z0, float x1, float z1, float y, Color c)
        {
            foreach (var v in new[] { new Vector3(x0, y, z0), new(x1, y, z0), new(x1, y, z1), new(x0, y, z0), new(x1, y, z1), new(x0, y, z1) })
            {
                st.SetColor(c);
                st.AddVertex(v);
            }
            faces++;
        }
        // Strich an einer Kante des Würfels, innen: Seite 0 Ost, 1 West, 2 Süd, 3 Nord
        void Edge(int x, int y, int side, float top, float wide, Color c)
        {
            float x0 = x * V, x1 = x0 + V, z0 = y * V, z1 = z0 + V;
            if (side == 0) x0 = x1 - wide;
            else if (side == 1) x1 = x0 + wide;
            else if (side == 2) z0 = z1 - wide;
            else z1 = z0 + wide;
            Flat(x0, z0, x1, z1, top, c);
        }
        bool clay = Workpieces.IsClay(w.Kind);
        int current = w.CurrentLayer();
        var ghost = new List<(int X, int Y, int L)>();
        for (int l = 0; l < w.Layers; l++)
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            bool want = r.At(x, y, l);
            if (!w.At(x, y, l))
            {
                if (clay && want && l == current) ghost.Add((x, y, l));
                continue;
            }
            float top = Models.WorkTop(w, x, y, l) * V + Lift;
            if (clay)
            {
                if (!want && !w.At(x, y, l + 1)) Flat(x * V, y * V, (x + 1) * V, (y + 1) * V, top, ClayWrong);
                continue;
            }
            if (!want) Flat(x * V, y * V, (x + 1) * V, (y + 1) * V, top, Away);
            for (int side = 0; side < 4; side++)
            {
                int ax = x + (side == 0 ? 1 : side == 1 ? -1 : 0), ay = y + (side == 2 ? 1 : side == 3 ? -1 : 0);
                if (!want) Edge(x, y, side, top + Lift, Seam, AwaySeam);
                else if (!r.At(ax, ay, l)) Edge(x, y, side, top + Lift, Line, Outline);
            }
        }
        foreach (var (x, y, l) in ghost)
            faces += AddCube(st, x, y, l, Ghost, (ax, ay, al) => w.At(ax, ay, al) || al == current && r.At(ax, ay, al), 0.004f);
        if (faces == 0) return null;
        var mesh = new ArrayMesh();
        st.SetMaterial(p.Glow);
        st.Commit(mesh);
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
