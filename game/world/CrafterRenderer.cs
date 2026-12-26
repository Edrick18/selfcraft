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
/// Denkendes Lager: das Portal über der Werkplatte des Fertigers und die Zutaten darauf. Was dort liegt und ob er arbeitet, meldet der
/// Server wie bei jedem Behälter (<see cref="GameClient.Displays"/>: neun Felder, dahinter das Ergebnis, solange er daran arbeitet).
/// Arbeitet er, fährt das Portal von Zutat zu Zutat und senkt das Werkzeug; sonst steht es hinten.
/// </summary>
public partial class CrafterRenderer : Node3D
{
    private const double RecheckSeconds = 0.5;
    private const float Px = 1f / 16;

    /// <summary>Fahrt über der Platte (Blockpixel je Sekunde), Dauer eines Hubs (Sekunden) und Breite eines Stücks im Raster (Blockpixel).</summary>
    private const float Travel = 17, DipSeconds = 0.26f, PieceWidth = 2.7f;

    /// <summary>Reihenfolge der neun Felder: in Schlangenlinie, damit die Wege kurz bleiben.</summary>
    private static readonly int[] Snake = [0, 1, 2, 5, 4, 3, 6, 7, 8];

    private static readonly (ArrayMesh Gantry, ArrayMesh Carriage, ArrayMesh Head)?[] Meshes = new (ArrayMesh, ArrayMesh, ArrayMesh)?[4];

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly Dictionary<BlockPos, Rig> _rigs = new();
    private double _recheck;

    public CrafterRenderer(GameClient client, WorldRenderer renderer)
    {
        _client = client;
        _renderer = renderer;
    }

    private sealed class Rig
    {
        public required Node3D Root { get; init; }
        public required MeshInstance3D Gantry { get; init; }
        public required MeshInstance3D Carriage { get; init; }
        public required MeshInstance3D Head { get; init; }
        public List<MeshInstance3D> Pieces { get; } = new();
        public ItemStack[]? Shown { get; set; }
        public int Facing { get; set; } = -1;
        public (int Sky, int Block) Light { get; set; } = (-1, -1);
        public bool Working { get; set; }
        public int[] Stops { get; set; } = [];
        public int Stop { get; set; }
        public Vector2 At { get; set; } = new(0, Models.CrafterRestZ);
        public float Dip { get; set; } // 0 bis 1: wie weit der Hub ist, 0 fährt
    }

    /// <summary>Für den Probelauf: wo das Werkzeug des Fertigers an dieser Stelle steht (X, Hub, Z in Blockpixeln), oder null.</summary>
    public Vector3? HeadAt(BlockPos pos) => _rigs.TryGetValue(pos, out var r) ? new Vector3(r.At.X, Depth(r.Dip), r.At.Y) : null;

    /// <summary>Für den Probelauf: wie viele Zutaten auf seiner Werkplatte liegen.</summary>
    public int PiecesAt(BlockPos pos) => _rigs.TryGetValue(pos, out var r) ? r.Pieces.Count : 0;

    public override void _Ready() => _renderer.OriginShifted += Reposition;

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    /// <summary>Block oder Inhalt an dieser Stelle hat sich geändert.</summary>
    public void Refresh(BlockPos pos)
    {
        ushort block = _client.World.GetBlock(pos);
        if (!Cells.IsCrafter(block) || !_client.Displays.TryGetValue(pos, out var items) || items.Length < Cells.CrafterSlots)
        {
            if (_rigs.Remove(pos, out var gone)) gone.Root.QueueFree();
            return;
        }
        if (!_rigs.TryGetValue(pos, out var r))
        {
            r = new Rig { Root = new Node3D(), Gantry = Part(), Carriage = Part(), Head = Part() };
            foreach (var part in new[] { r.Gantry, r.Carriage, r.Head }) r.Root.AddChild(part);
            AddChild(r.Root);
            _rigs[pos] = r;
            r.Root.Position = Middle(pos);
        }
        r.Working = Modern.IsOn(block) && !items[Cells.CrafterToolSlot].IsEmpty;
        int facing = Facings.Of(block) & 3;
        if (facing != r.Facing)
        {
            r.Facing = facing;
            r.Shown = null;
            (r.Gantry.Mesh, r.Carriage.Mesh, r.Head.Mesh) = Meshes[facing] ??= Build(facing);
        }
        if (r.Shown != items)
        {
            r.Shown = items;
            LayOut(r, items);
        }
        r.Light = (-1, -1);
        Relight(pos, r);
        Place(r);
    }

    private static MeshInstance3D Part() => new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };

    private static (ArrayMesh, ArrayMesh, ArrayMesh) Build(int facing)
    {
        static ArrayMesh Mesh(MeshData data)
        {
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, WorldRenderer.ToArrays(data).ToGodot());
            mesh.SurfaceSetMaterial(0, BlockMaterials.Opaque);
            return mesh;
        }
        var (gantry, carriage, head) = Models.CrafterParts(facing);
        return (Mesh(gantry), Mesh(carriage), Mesh(head));
    }

    /// <summary>Mitte eines Felds der Werkplatte, von der Blockmitte aus (Blockpixel, Front nach +Z; das erste Feld liegt hinten links).</summary>
    private static Vector2 CellAt(int slot) => new((slot % 3 - 1) * Models.CrafterCell, (slot / 3 - 1) * Models.CrafterCell);

    /// <summary>Die Zutaten flach auf die Werkplatte legen, wie sie im Raster liegen.</summary>
    private static void LayOut(Rig r, ItemStack[] items)
    {
        foreach (var old in r.Pieces) old.QueueFree();
        r.Pieces.Clear();
        r.Stops = [.. Snake.Where(i => !items[i].IsEmpty)];
        foreach (int i in r.Stops)
        {
            ushort id = items[i].Id;
            var mesh = ItemMeshes.Get(id);
            if (mesh.GetSurfaceCount() == 0) continue;
            var box = mesh.GetAabb();
            bool flat = Models.IsExtruded(id) || box.Size.Z < Math.Min(box.Size.X, box.Size.Y) * 0.35f; // liegt mit dem Bild nach oben
            float wide = Math.Max(box.Size.X, flat ? box.Size.Y : box.Size.Z);
            float scale = PieceWidth * Px / Math.Max(0.05f, wide);
            float bottom = flat ? box.Position.Z : box.Position.Y;
            var at = Turned(r.Facing, CellAt(i));
            var basis = new Basis(Vector3.Up, -r.Facing * MathF.PI / 2);
            if (flat) basis *= new Basis(Vector3.Right, -MathF.PI / 2);
            var piece = new MeshInstance3D
            {
                Mesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Transform = new Transform3D(basis.Scaled(Vector3.One * scale), new Vector3(at.X * Px, (Models.CrafterPlate + 0.05f) * Px - 0.5f - bottom * scale, at.Y * Px)),
            };
            r.Root.AddChild(piece);
            r.Pieces.Add(piece);
        }
    }

    /// <summary>Eine Strecke auf der Platte in die Richtung des Blocks drehen (<see cref="Anvils.Turn"/>).</summary>
    private static Vector2 Turned(int facing, Vector2 v)
    {
        var (x, z) = Anvils.Turn(facing, 8 + v.X, 8 + v.Y);
        return new Vector2(x - 8, z - 8);
    }

    private static float Depth(float dip) => Models.CrafterDip * MathF.Sin(dip * MathF.PI);

    private static void Place(Rig r)
    {
        var along = Turned(r.Facing, new Vector2(0, r.At.Y)) * Px;
        var both = Turned(r.Facing, r.At) * Px;
        r.Gantry.Position = new Vector3(along.X, 0, along.Y);
        r.Carriage.Position = new Vector3(both.X, 0, both.Y);
        r.Head.Position = new Vector3(both.X, -Depth(r.Dip) * Px, both.Y);
    }

    public override void _Process(double delta)
    {
        _recheck -= delta;
        if (_recheck <= 0)
        {
            _recheck = RecheckSeconds;
            // Die Meldung kann vor dem Chunk da sein; das Licht ändert sich ohne Nachricht
            foreach (var (pos, items) in _client.Displays)
                if (items.Length == Cells.CrafterSlots && !_rigs.ContainsKey(pos)) Refresh(pos);
            foreach (var (pos, r) in _rigs) Relight(pos, r);
        }
        foreach (var r in _rigs.Values)
        {
            if (!Move(r, (float)delta)) continue;
            Place(r);
        }
    }

    /// <summary>Ein Bild weiter; falsch, wenn sich nichts bewegt.</summary>
    private static bool Move(Rig r, float delta)
    {
        if (r.Dip > 0) // einen angefangenen Hub zu Ende führen
        {
            r.Dip += delta / DipSeconds;
            if (r.Dip >= 1) (r.Dip, r.Stop) = (0, r.Stop + 1);
            return true;
        }
        bool busy = r.Working && r.Stops.Length > 0;
        var to = busy ? CellAt(r.Stops[r.Stop % r.Stops.Length]) : new Vector2(0, Models.CrafterRestZ);
        if (r.At != to)
        {
            r.At = r.At.MoveToward(to, Travel * delta);
            return true;
        }
        if (!busy) return false;
        r.Dip = 0.001f;
        return true;
    }

    private void Relight(BlockPos pos, Rig r)
    {
        r.Root.Visible = _client.World.IsLoaded(pos.X, pos.Y, pos.Z);
        if (!r.Root.Visible) return;
        var light = LightSpots.Of(_client.World).At(pos.X, pos.Y, pos.Z);
        if (light == r.Light) return;
        r.Light = light;
        foreach (var part in r.Pieces.Append(r.Gantry).Append(r.Carriage).Append(r.Head)) ItemMeshes.SetLight(part, light.Sky, light.Block);
    }

    private Vector3 Middle(BlockPos pos) => _renderer.ToLocal(pos) + Vector3.One * 0.5f;

    private void Reposition()
    {
        foreach (var (pos, r) in _rigs) r.Root.Position = Middle(pos);
    }
}
