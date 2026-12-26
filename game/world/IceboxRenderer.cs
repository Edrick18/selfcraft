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
/// Zeichnet, was sich an Eistruhe und Eisschrank bewegt: Deckel und Türen, die aufgehen, solange jemand hineinschaut, und was man dann darin sieht, das Eis im
/// Fach und die Vorräte. Was gilt, meldet der Server als Anzeige der Truhe oder der unteren Hälfte des Schranks (<see cref="Icebox.View"/>); die Formen stehen in
/// Models.Icebox.Furniture.cs.
/// </summary>
public partial class IceboxRenderer : Node3D
{
    private const double RelightSeconds = 1;
    private const float LidSeenFrom = 120, InsideSeenFrom = 32;

    /// <summary>So lange gehen Öffnen und Schließen (Sekunden); die obere Tür des Schranks folgt der unteren ein wenig später.</summary>
    private const float OpenSeconds = 0.7f, CloseSeconds = 0.5f, SecondDoor = 0.25f;

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly Dictionary<BlockPos, Box> _boxes = new();
    private double _relight;

    private sealed class Box
    {
        public ushort Id { get; set; }
        public (int Sky, int Block) Light { get; set; } = (-1, -1);

        /// <summary>Deckel der Truhe oder untere Tür des Schranks, und dessen obere Tür.</summary>
        public MeshInstance3D Lid { get; } = new() { VisibilityRangeEnd = LidSeenFrom };
        public MeshInstance3D Upper { get; } = new() { VisibilityRangeEnd = LidSeenFrom };
        public MeshInstance3D Ice { get; } = Quiet();
        public MeshInstance3D Goods { get; } = Quiet();
        public IceView View { get; set; }
        public ItemStack[] Shown { get; set; } = [];

        /// <summary>Wie weit es offen ist (0 bis 1).</summary>
        public float Open { get; set; }

        /// <summary>Eis und Vorräte müssen neu gebaut werden.</summary>
        public bool Dirty { get; set; } = true;

        public IEnumerable<Node3D> Nodes => [Lid, Upper, Ice, Goods];
    }

    private static MeshInstance3D Quiet() => new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = InsideSeenFrom };

    public IceboxRenderer(GameClient client, WorldRenderer renderer)
    {
        _client = client;
        _renderer = renderer;
    }

    /// <summary>Für den Probelauf: wie weit dieses Möbel offen steht (0 bis 1), oder null.</summary>
    public float? LidAt(BlockPos foot) => _boxes.TryGetValue(foot, out var b) ? b.Open : null;

    public override void _Ready() => _renderer.OriginShifted += Reposition;

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    /// <summary>Gehört an diese Stelle ein eigener Deckel: Truhe oder untere Hälfte des Schranks?</summary>
    /// <summary>Hat dieser Block hier ein eigenes Teil? Danach sucht <see cref="BlockWatch"/> in jedem neuen Chunk.</summary>
    public static bool Wants(ushort id) => Icebox.Is(id) && !Icebox.IsCabinetTop(id);

    public void OnChunkUnloaded(ChunkPos cp)
    {
        foreach (var pos in _boxes.Keys.Where(p => p.Chunk == cp).ToList()) Remove(pos);
    }

    /// <summary>Der Block oder seine Anzeige hat sich geändert: anlegen, neu bauen oder entfernen.</summary>
    public void Refresh(BlockPos pos)
    {
        ushort id = _client.World.GetBlock(pos);
        if (!Wants(id))
        {
            Remove(pos);
            return;
        }
        if (!_boxes.TryGetValue(pos, out var b))
        {
            _boxes[pos] = b = new Box();
            foreach (var node in b.Nodes) AddChild(node);
        }
        if (b.Id != id) b.Light = (-1, -1);
        b.Id = id;
        var shown = _client.Displays.TryGetValue(pos, out var d) ? d : null;
        b.View = Icebox.View(shown);
        if (b.View.Open) b.Shown = shown!; // geht es zu, bleibt der Inhalt noch zu sehen, bis es zu ist
        b.Dirty = true;
        Build(pos, b);
        Place(pos, b);
    }

    private void Remove(BlockPos pos)
    {
        if (!_boxes.Remove(pos, out var b)) return;
        foreach (var node in b.Nodes) node.QueueFree();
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

    private void Build(BlockPos pos, Box b)
    {
        var light = LightSpots.Of(_client.World).At(pos.X, pos.Y, pos.Z);
        bool relit = light != b.Light, chest = Icebox.IsChest(b.Id);
        b.Light = light;
        if (relit)
        {
            b.Lid.Mesh = Mesh(chest ? Models.IceChestLid : Models.IceCabinetDoor, b.Id, light);
            b.Upper.Mesh = chest ? null : Mesh(Models.IceRoomDoor, b.Id, light);
        }
        if (!relit && !b.Dirty) return;
        b.Dirty = false;
        if (b.Open <= 0 && !b.View.Open)
        {
            b.Ice.Mesh = b.Goods.Mesh = null;
            b.Shown = [];
            return;
        }
        b.Ice.Mesh = Mesh(Models.IceboxIce(b.Id, b.View), b.Id, light);
        var goods = new MeshData();
        Models.EmitIceboxGoods(goods, b.Id, b.Shown, light.Sky / 15f, light.Block / 15f);
        b.Goods.Mesh = Mesh(goods);
    }

    /// <summary>Ein Punkt aus dem Rahmen des Möbels (Pixel ab der Blockmitte) an seinem Ort im Bild.</summary>
    private Vector3 At(BlockPos pos, ushort id, (float X, float Y, float Z) v)
    {
        var (x, y, z) = Models.Turn(Models.SteamWorksDir(id), v);
        return _renderer.ToLocal(pos) + new Vector3(0.5f + x / 16, 0.5f + y / 16, 0.5f + z / 16);
    }

    private static Basis Turned(ushort id, (float X, float Y, float Z) axis, float degrees)
    {
        var (x, y, z) = Models.Turn(Models.SteamWorksDir(id), axis);
        return new Basis(new Vector3(x, y, z), Mathf.DegToRad(degrees));
    }

    private void Place(BlockPos pos, Box b)
    {
        if (Icebox.IsChest(b.Id))
            b.Lid.Transform = new Transform3D(Turned(b.Id, (1, 0, 0), Mathf.SmoothStep(0, 1, b.Open) * Models.IceChestOpenAngle), At(pos, b.Id, Models.IceChestHinge));
        else
        {
            var hinge = At(pos, b.Id, Models.IceCabinetHinge);
            float lower = Mathf.Clamp(b.Open / (1 - SecondDoor), 0, 1), upper = Mathf.Clamp((b.Open - SecondDoor) / (1 - SecondDoor), 0, 1);
            b.Lid.Transform = new Transform3D(Turned(b.Id, (0, 1, 0), -Mathf.SmoothStep(0, 1, lower) * Models.IceCabinetOpenAngle), hinge);
            b.Upper.Transform = new Transform3D(Turned(b.Id, (0, 1, 0), -Mathf.SmoothStep(0, 1, upper) * Models.IceRoomOpenAngle), hinge);
        }
        b.Ice.Position = At(pos, b.Id, (0, 0, 0));
        b.Goods.Position = _renderer.ToLocal(pos);
    }

    public override void _Process(double delta)
    {
        _relight -= delta;
        bool relight = _relight <= 0;
        if (relight) _relight = RelightSeconds;
        foreach (var (pos, b) in _boxes)
        {
            float want = b.View.Open ? 1 : 0;
            bool moved = b.Open != want;
            if (moved)
            {
                b.Open = Mathf.MoveToward(b.Open, want, (float)delta / (want > 0 ? OpenSeconds : CloseSeconds));
                if (b.Open == 0) b.Dirty = true; // zu: innen gibt es nichts mehr zu zeichnen
            }
            if (relight || b.Dirty) Build(pos, b);
            if (moved) Place(pos, b);
        }
    }

    private void Reposition()
    {
        foreach (var (pos, b) in _boxes) Place(pos, b);
    }
}
