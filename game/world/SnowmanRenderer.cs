using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>Schneekugeln und Schneemänner: Die Kugel rollt von Feld zu Feld und wächst dabei, der Schneemann trägt, was man ihm gab, sackt beim Schmelzen zusammen und tropft.</summary>
public partial class SnowmanRenderer : Node3D
{
    private const float SeenFrom = 96, RollSeconds = 0.42f;

    private sealed class Piece
    {
        public required ushort Id;
        public required Node3D Root;
        public required MeshInstance3D Body, Tool;
        public ItemStack[]? Shown;
        public SnowmanLook Look = new(-1, -1, -1, 0, 0, 0, false, 0, 0, 0);
        public (int Sky, int Block) Light = (-1, 0);
        public double LookedAt = double.NegativeInfinity, RollsFrom = double.NegativeInfinity;
        public Vector3 From;
        public int OldSize;
    }

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly Dictionary<BlockPos, Piece> _pieces = new();
    private readonly Dictionary<BlockPos, (BlockPos From, double At)> _rolled = new();
    private readonly SpeckField _drops = new(SpeckField.Look.Drop);
    private double _time;

    public required Func<Vec3d> Viewer { get; init; }
    public float Daylight { get; set; } = 1;

    public SnowmanRenderer(GameClient client, WorldRenderer renderer)
    {
        (_client, _renderer) = (client, renderer);
        AddChild(_drops);
    }

    /// <summary>Für den Probelauf.</summary>
    public int Count => _pieces.Count;
    public int Drops => _drops.Count;
    public bool IsRolling(BlockPos pos) => _pieces.TryGetValue(pos, out var p) && _time - p.RollsFrom < RollSeconds;

    public override void _Ready() => _renderer.OriginShifted += Reposition;

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    public static bool Wants(ushort id) => LeisureIds.IsBall(id) || LeisureIds.IsSnowman(id) && !LeisureIds.IsSnowmanTop(id);

    public void OnChunkUnloaded(ChunkPos cp)
    {
        foreach (var pos in _pieces.Keys.Where(p => p.Chunk == cp).ToList()) Remove(pos);
    }

    public void Refresh(BlockPos pos)
    {
        ushort id = _client.World.GetBlock(pos);
        _pieces.TryGetValue(pos, out var had);
        if (!Wants(id))
        {
            if (had is not null) Remove(pos);
            return;
        }
        if (had is not null && had.Id == id) return;
        int old = had is not null && LeisureIds.IsBall(had.Id) ? had.Id - LeisureIds.Ball : -1;
        if (had is not null) Remove(pos);
        var root = new Node3D();
        var piece = new Piece { Id = id, Root = root, Body = new MeshInstance3D { VisibilityRangeEnd = SeenFrom }, Tool = new MeshInstance3D { VisibilityRangeEnd = 48 }, OldSize = old };
        root.AddChild(piece.Body);
        root.AddChild(piece.Tool);
        AddChild(root);
        _pieces[pos] = piece;
        if (_rolled.Remove(pos, out var roll) && _time - roll.At < 0.5) Roll(pos, piece, roll.From);
        Place(pos, piece);
    }

    /// <summary>Der Server meldet: Die Kugel ist von dort hierher gerollt. Mal kommt der Block zuerst, mal die Meldung.</summary>
    public void Rolled(BlockPos from, BlockPos to)
    {
        if (_pieces.TryGetValue(to, out var p) && LeisureIds.IsBall(p.Id)) Roll(to, p, from);
        else _rolled[to] = (from, _time);
    }

    private void Roll(BlockPos pos, Piece p, BlockPos from) => (p.RollsFrom, p.From) = (_time, new Vector3(from.X - pos.X, from.Y - pos.Y, from.Z - pos.Z));

    private void Remove(BlockPos pos)
    {
        if (_pieces.Remove(pos, out var p)) p.Root.QueueFree();
    }

    private void Reposition()
    {
        foreach (var (pos, p) in _pieces) Place(pos, p);
    }

    private void Place(BlockPos pos, Piece p)
    {
        var at = _renderer.ToLocal(pos) + new Vector3(0.5f, 0, 0.5f);
        if (!LeisureIds.IsBall(p.Id))
        {
            p.Root.Transform = new Transform3D(new Basis(Vector3.Up, -LeisureIds.Facing(p.Id) * Mathf.Pi / 2), at);
            return;
        }
        float share = Math.Clamp((float)(_time - p.RollsFrom) / RollSeconds, 0, 1), r = Snowmen.Radius(p.Id - LeisureIds.Ball) / 16;
        var turn = new Basis(Vector3.Up, (float)Hashing.Unit(4, pos.X, pos.Y, pos.Z) * MathF.Tau); // jede liegt anders
        if (share < 1)
        {
            share = 1 - (1 - share) * (1 - share);
            var left = p.From * (1 - share);
            var flat = new Vector3(p.From.X, 0, p.From.Z);
            if (p.From.Y > 0 && share > 0.5f) left.Y = p.From.Y * (1 - share) * 2 * 0.5f; // fällt am Ende über die Kante
            turn = new Basis(flat.Cross(Vector3.Up).Normalized(), flat.Length() * (1 - share) / r) * turn;
            at += left;
            float grow = Mathf.Lerp(0.88f, 1, share);
            turn = turn.Scaled(Vector3.One * grow);
        }
        // um die eigene Mitte drehen
        p.Root.Transform = new Transform3D(turn, at + Vector3.Up * r - turn * new Vector3(0, r, 0));
    }

    public override void _Process(double delta)
    {
        _time += delta;
        var eye = Viewer();
        _drops.Begin();
        foreach (var (pos, p) in _pieces)
        {
            var shown = _client.Displays.GetValueOrDefault(pos);
            if (_time - p.LookedAt >= 1.5 || !ReferenceEquals(shown, p.Shown)) Look(pos, p, shown);
            if (_time - p.RollsFrom < RollSeconds + 0.1)
            {
                Place(pos, p);
                Powder(pos, p);
            }
            else if (!LeisureIds.IsBall(p.Id) && p.Look.Melt > 0.01 && (pos.Center - eye).Length < 24) Drip(pos, p);
        }
        _drops.End();
    }

    private void Look(BlockPos pos, Piece p, ItemStack[]? shown)
    {
        p.LookedAt = _time + Hashing.Unit(3, pos.X, pos.Y, pos.Z) * 0.5;
        var light = LightSpots.Of(_client.World).At(pos.X, pos.Y + (LeisureIds.IsBall(p.Id) ? 0 : 1), pos.Z);
        bool ball = LeisureIds.IsBall(p.Id), fresh = !ReferenceEquals(shown, p.Shown) || p.Body.Mesh is null;
        p.Shown = shown;
        var look = ball ? p.Look : Snowmen.View(shown) ?? new SnowmanLook(5, 3, -1, 0, 0, 0, false, 0, 0, 0);
        if (light == p.Light && !(fresh && (ball || look != p.Look)) && p.Body.Mesh is not null) return;
        (p.Light, p.Look) = (light, look);
        var m = new MeshData();
        float sky = light.Sky / 15f, block = light.Block / 15f;
        if (ball) Models.Emit(m, Models.LeisureBall(p.Id), -0.5f, 0, -0.5f, sky, block);
        else
        {
            Models.Emit(m, Models.SnowmanShape(look), -0.5f, 0, -0.5f, sky, block);
            if (Models.SnowmanHat(look) is { } hat) Models.Emit(m, hat, -0.5f, 0, -0.5f, sky, block);
            if (look.Tool != 0 && Models.SnowmanHand(look) is { } hand)
            {
                // aufrecht in der Hand wie ein Stab: Die Form im Fach steht schräg, das Werkzeug lehnt an ihm
                p.Tool.Mesh = ItemMeshes.Get(look.Tool);
                var box = p.Tool.Mesh.GetAabb();
                float size = 0.95f / MathF.Max(0.3f, MathF.Max(box.Size.Y, box.Size.X));
                var basis = Basis.FromEuler(new Vector3(0.16f, 0.35f, -0.12f - (float)look.Melt * 0.7f)).Scaled(Vector3.One * size);
                p.Tool.Transform = new Transform3D(basis, new Vector3(hand.X - 8, hand.Y, hand.Z - 8) / 16 - basis * (box.Position + new Vector3(box.Size.X / 2, box.Size.Y * 0.42f, box.Size.Z / 2)));
                p.Tool.SetInstanceShaderParameter("item_light", new Vector2(sky, block));
            }
        }
        p.Tool.Visible = !ball && look.Tool != 0 && look.Arms > 0;
        var mesh = new ArrayMesh();
        BlockMaterials.AddSurfaces(mesh, m);
        p.Body.Mesh = mesh;
    }

    /// <summary>Schmelzwasser tropft von Kugeln, Nase und Armen.</summary>
    private void Drip(BlockPos pos, Piece p)
    {
        var balls = Snowmen.Stack(p.Look);
        if (balls.Length == 0) return;
        float light = SpeckField.Lit(p.Light, Daylight);
        var root = _renderer.ToLocal(pos) + new Vector3(0.5f, 0, 0.5f);
        int count = 2 + (int)(p.Look.Melt * 5);
        for (int i = 0; i < count; i++)
        {
            const float life = 2.1f;
            double phase = _time / life + Hashing.Unit(31, pos.X, pos.Z, i);
            int turn = (int)Math.Floor(phase);
            float age = (float)(phase - turn) * life, a = (float)Hashing.Unit(32, i, turn, pos.X) * MathF.Tau;
            var (y, r) = balls[(i + turn & 0xff) % balls.Length];
            float high = (y - r * 0.25f) / 16, far = r * 0.98f / 16, hang = 0.9f;
            var at = root + new Vector3(MathF.Cos(a) * far, high, MathF.Sin(a) * far);
            var color = new Color(0.72f * light, 0.87f * light, 0.97f * light, 0.75f);
            if (age < hang) _drops.Add(at, Vector3.Down, 0.018f * age / hang, 0.026f * age / hang, color); // sammelt sich
            else if (age - hang is var t && high - 4.5f * t * t > 0.03f) _drops.Add(at + Vector3.Down * (4.5f * t * t), Vector3.Down, 0.016f, 0.03f + 0.05f * t, color);
        }
    }

    /// <summary>Schnee stiebt, wo die Kugel rollt.</summary>
    private void Powder(BlockPos pos, Piece p)
    {
        float light = SpeckField.Lit(p.Light, Daylight), t = (float)(_time - p.RollsFrom);
        var root = _renderer.ToLocal(pos) + new Vector3(0.5f, 0, 0.5f) + p.From * 0.5f;
        for (int i = 0; i < 14; i++)
        {
            float a = (float)Hashing.Unit(33, pos.X, pos.Z, i) * MathF.Tau, go = 0.5f + 0.7f * (float)Hashing.Unit(34, pos.X, pos.Z, i), up = 0.9f - 5 * t;
            _drops.Add(root + new Vector3(MathF.Cos(a) * go * t, 0.05f + 0.9f * t - 2.5f * t * t, MathF.Sin(a) * go * t), new Vector3(MathF.Cos(a), up, MathF.Sin(a)), 0.022f, 0.022f, new Color(0.95f * light, 0.97f * light, light, 0.9f));
        }
    }
}
