using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Zeichnet, was sich an einer Gefriertruhe bewegt: den Deckel, der aufgeht, solange jemand hineinschaut, den Reif und die Ware in der offenen Wanne, den
/// kalten Dunst, der über den Rand sinkt, und den Zeiger des Thermometers. Was gilt, meldet der Server als Anzeige der linken Hälfte
/// (<see cref="Stainless.View"/>); die Formen stehen in Models.Stainless.cs.
/// </summary>
public partial class StainlessRenderer : Node3D
{
    private const double RelightSeconds = 1;
    private const float LidSeenFrom = 120, InsideSeenFrom = 32, NeedleSeenFrom = 24;

    /// <summary>So lange gehen Öffnen und Schließen (Sekunden); zu fällt der Deckel schneller.</summary>
    private const float OpenSeconds = 0.75f, CloseSeconds = 0.5f;

    /// <summary>So viele Grad Ausschlag schafft der Zeiger je Sekunde.</summary>
    private const float NeedleSpeed = 60;

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly Dictionary<BlockPos, Freezer> _freezers = new();
    private double _relight;

    private sealed class Freezer
    {
        public ushort Id { get; set; }
        public (int Sky, int Block) Light { get; set; } = (-1, -1);
        public MeshInstance3D Lid { get; } = new() { VisibilityRangeEnd = LidSeenFrom };
        public MeshInstance3D Needle { get; } = Quiet(NeedleSeenFrom);
        public MeshInstance3D Rime { get; } = Quiet(InsideSeenFrom);
        public MeshInstance3D Goods { get; } = Quiet(InsideSeenFrom);
        public CpuParticles3D Mist { get; } = FireRenderer.ColdMist();
        public FreezerView View { get; set; }
        public ItemStack[] Shown { get; set; } = [];

        /// <summary>Wie weit der Deckel offen ist (0 bis 1), und wohin der Zeiger gerade zeigt (Grad).</summary>
        public float Open { get; set; }
        public float Needles { get; set; } = float.NaN;

        /// <summary>Wofür Reif und Ware zuletzt gebaut wurden.</summary>
        public bool Dirty { get; set; } = true;

        public IEnumerable<Node3D> Nodes => [Lid, Needle, Rime, Goods, Mist];
    }

    private static MeshInstance3D Quiet(float seen) => new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = seen };

    public StainlessRenderer(GameClient client, WorldRenderer renderer)
    {
        _client = client;
        _renderer = renderer;
    }

    /// <summary>Für den Probelauf: wie weit der Deckel dieser Truhe offen steht (0 bis 1), oder null.</summary>
    public float? LidAt(BlockPos main) => _freezers.TryGetValue(main, out var f) ? f.Open : null;

    /// <summary>Für den Probelauf: sinkt gerade kalter Dunst über den Rand?</summary>
    public bool MistAt(BlockPos main) => _freezers.TryGetValue(main, out var f) && f.Mist.Emitting;

    /// <summary>Das leise Brummen der Truhen, die kühlen.</summary>
    public IEnumerable<(Sound Sound, Vec3d At, float Volume)> Sounding =>
        _freezers.Where(f => f.Value.View.Power).Select(f => (Sound.LoopHum, Middle(f.Key, f.Value.Id), 0.7f));

    private static Vec3d Middle(BlockPos main, ushort id) => (main.Center + Stainless.FreezerOther(main, id).Center) * 0.5;

    public override void _Ready() => _renderer.OriginShifted += Reposition;

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    /// <summary>Hat dieser Block hier ein eigenes Teil? Danach sucht <see cref="BlockWatch"/> in jedem neuen Chunk.</summary>
    public static bool Wants(ushort id) => Stainless.IsFreezerLeft(id);

    public void OnChunkUnloaded(ChunkPos cp)
    {
        foreach (var pos in _freezers.Keys.Where(p => p.Chunk == cp).ToList()) Remove(pos);
    }

    /// <summary>Der Block oder seine Anzeige hat sich geändert: Truhe anlegen, neu bauen oder entfernen.</summary>
    public void Refresh(BlockPos pos)
    {
        ushort id = _client.World.GetBlock(pos);
        if (!Stainless.IsFreezerLeft(id))
        {
            Remove(pos);
            return;
        }
        if (!_freezers.TryGetValue(pos, out var f))
        {
            _freezers[pos] = f = new Freezer();
            foreach (var node in f.Nodes) AddChild(node);
        }
        if (Modern.FacingOf(f.Id) != Modern.FacingOf(id)) f.Light = (-1, -1);
        f.Id = id;
        var shown = _client.Displays.TryGetValue(pos, out var d) ? d : null;
        f.View = Stainless.View(shown);
        // Schließt sich der Deckel, bleibt die Ware noch zu sehen, bis er zu ist
        if (f.View.Open) f.Shown = shown!;
        f.Dirty = true;
        Build(pos, f);
        Place(pos, f);
    }

    private void Remove(BlockPos pos)
    {
        if (!_freezers.Remove(pos, out var f)) return;
        foreach (var node in f.Nodes) node.QueueFree();
    }

    // ---------------- Netze und Stellung ----------------

    private static ArrayMesh? Mesh(MeshData m)
    {
        if (m.IsEmpty) return null;
        var mesh = new ArrayMesh();
        BlockMaterials.AddSurfaces(mesh, m);
        return mesh;
    }

    private static ArrayMesh? Mesh(IReadOnlyList<ModelBox> parts, ushort id, (int Sky, int Block) light)
    {
        var m = new MeshData();
        Models.Emit(m, parts, 0, 0, 0, light.Sky / 15f, light.Block / 15f, Models.SteamWorksDir(id));
        return Mesh(m);
    }

    private void Build(BlockPos pos, Freezer f)
    {
        var light = LightSpots.Of(_client.World).At(pos.X, pos.Y, pos.Z);
        bool relit = light != f.Light;
        f.Light = light;
        if (relit)
        {
            f.Lid.Mesh = Mesh(Models.FreezerLid, f.Id, light);
            f.Needle.Mesh = Mesh(Models.FreezerNeedle, f.Id, light);
        }
        if (!relit && !f.Dirty) return;
        f.Dirty = false;
        if (f.Open <= 0 && !f.View.Open)
        {
            f.Rime.Mesh = f.Goods.Mesh = null;
            f.Shown = [];
            return;
        }
        f.Rime.Mesh = Mesh(Models.FreezerRime(Models.FreezerRimeAt(f.View.Degrees)), f.Id, light);
        var goods = new MeshData();
        Models.EmitFreezerGoods(goods, f.Id, f.Shown, light.Sky / 15f, light.Block / 15f);
        f.Goods.Mesh = Mesh(goods);
    }

    /// <summary>Ein Punkt aus dem Rahmen der ganzen Truhe (Pixel ab der Fuge) an seinem Ort im Bild.</summary>
    private Vector3 At(BlockPos pos, ushort id, (float X, float Y, float Z) v)
    {
        var (x, y, z) = Models.Turn(Models.SteamWorksDir(id), (v.X - 8, v.Y, v.Z));
        return _renderer.ToLocal(pos) + new Vector3(0.5f + x / 16, 0.5f + y / 16, 0.5f + z / 16);
    }

    private static Basis Turned(ushort id, (float X, float Y, float Z) axis, float degrees)
    {
        var (x, y, z) = Models.Turn(Models.SteamWorksDir(id), axis);
        return new Basis(new Vector3(x, y, z), Mathf.DegToRad(degrees));
    }

    private void Place(BlockPos pos, Freezer f)
    {
        float lift = Mathf.SmoothStep(0, 1, f.Open) * Models.FreezerOpenAngle;
        f.Lid.Transform = new Transform3D(Turned(f.Id, (1, 0, 0), lift), At(pos, f.Id, Models.FreezerHinge));
        f.Needle.Transform = new Transform3D(Turned(f.Id, (0, 0, 1), float.IsNaN(f.Needles) ? 0 : f.Needles), At(pos, f.Id, Models.FreezerGauge));
        f.Rime.Position = At(pos, f.Id, (0, 0, 0));
        f.Goods.Position = _renderer.ToLocal(pos);
        // über dem vorderen Rand, die lange Seite an der Truhe entlang
        f.Mist.Transform = new Transform3D(Turned(f.Id, (0, 1, 0), Modern.FacingOf(f.Id) * -90f), At(pos, f.Id, Models.FreezerMist));
    }

    public override void _Process(double delta)
    {
        _relight -= delta;
        bool relight = _relight <= 0;
        if (relight) _relight = RelightSeconds;
        foreach (var (pos, f) in _freezers)
        {
            bool moved = false;
            float want = f.View.Open ? 1 : 0;
            if (f.Open != want)
            {
                f.Open = Mathf.MoveToward(f.Open, want, (float)delta / (want > 0 ? OpenSeconds : CloseSeconds));
                moved = true;
                if (f.Open == 0) f.Dirty = true; // zu: innen gibt es nichts mehr zu zeichnen
            }
            float needle = Models.FreezerNeedleAngle(f.View.Degrees);
            if (float.IsNaN(f.Needles)) f.Needles = needle;
            if (f.Needles != needle)
            {
                f.Needles = Mathf.MoveToward(f.Needles, needle, (float)delta * NeedleSpeed);
                moved = true;
            }
            bool mist = f.View.Open && f.View.Degrees < 0;
            if (f.Mist.Emitting != mist) f.Mist.Emitting = mist;
            if (relight || f.Dirty) Build(pos, f);
            if (moved) Place(pos, f);
        }
    }

    private void Reposition()
    {
        foreach (var (pos, f) in _freezers) Place(pos, f);
    }
}
