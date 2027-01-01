using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Gruppe „Ausführungen“: was sich an diesen Blöcken bewegt (<see cref="Models.VariantMoving"/>). Der Schaukelstuhl wippt unter dem, der darin sitzt, und schwingt nach;
/// der Hahn der Wetterfahne steht im Wind; im Heizlüfter läuft das Rad; der Schwengel der Pumpe geht auf und ab; im Thermometer steigt die Säule.
/// </summary>
public partial class VariantRenderer : Node3D
{
    private const float SeenFrom = 64;

    /// <summary>Der Schaukelstuhl besteht nur aus diesem Teil und darf darum nicht verschwinden, bevor sein Chunk es tut.</summary>
    private const float ChairFrom = 400;

    private sealed class Piece
    {
        public required ushort Id;
        public required Node3D Root;
        public required IReadOnlyList<Models.VariantMove> Moves;
        public readonly List<MeshInstance3D> Parts = [];
        public (int Sky, int Block) Light = (-1, 0);
        public double LookedAt = double.NegativeInfinity;
        /// <summary>Tempo des Rads und Auslenkung des Stuhls (0 bis 1), Drehung (Umdrehungen), Stellung des Hahns (Bogenmaß), Höhe der Säule (Pixel).</summary>
        public float Speed;
        public double Turned;
        public float? Heading, Column;
        public double Since = double.NegativeInfinity, LeftAt = double.NegativeInfinity;
        public bool Seated;
    }

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly Dictionary<BlockPos, Piece> _pieces = new();
    private double _time;

    public required Func<Vec3d> Listener { get; init; }

    /// <summary>Wasser am Auslauf der Pumpe: Ort und Licht.</summary>
    public required Action<Vector3, (byte Sky, byte Block)> Pours { get; init; }

    public VariantRenderer(GameClient client, WorldRenderer renderer) => (_client, _renderer) = (client, renderer);

    /// <summary>Für den Probelauf: wie viele Stücke hier geführt werden, und wie das Teil an dieser Stelle steht (Grad, bei der Säule Pixel).</summary>
    public int Count => _pieces.Count;
    public double? PoseAt(BlockPos pos) => _pieces.TryGetValue(pos, out var p) && p.Moves.Count > 0 ? Pose(pos, p, p.Moves[0].Motion) : null;

    public override void _Ready() => _renderer.OriginShifted += Reposition;

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    public static bool Wants(ushort id) => VariantIds.Is(id) && Models.VariantMoving(id).Count > 0;

    public IEnumerable<(Sound Sound, Vec3d At, float Gain)> Sounding =>
        _pieces.Where(p => VariantIds.IsFanHeater(p.Value.Id) && VariantBlocks.IsOn(p.Value.Id)).Select(p => (Sound.LoopFan, p.Key.Center, 1f));

    public void OnChunkUnloaded(ChunkPos cp)
    {
        foreach (var pos in _pieces.Keys.Where(p => p.Chunk == cp).ToList()) Remove(pos);
    }

    /// <summary>Ein Block hat sich geändert.</summary>
    public void Refresh(BlockPos pos)
    {
        ushort id = _client.World.GetBlock(pos);
        _pieces.TryGetValue(pos, out var had);
        if (!Wants(id))
        {
            if (had is not null) Remove(pos);
            return;
        }
        if (had is not null && Modern.ItemOf(had.Id) == Modern.ItemOf(id) && VariantBlocks.FacingOf(had.Id) == VariantBlocks.FacingOf(id)) // an oder aus: dieselben Teile laufen weiter
        {
            if (VariantBlocks.IsOn(id) && !VariantBlocks.IsOn(had.Id)) had.Since = _time;
            had.Id = id;
            return;
        }
        if (had is not null) Remove(pos);
        var piece = new Piece { Id = id, Root = new Node3D(), Moves = Models.VariantMoving(id) };
        foreach (var m in piece.Moves)
        {
            var node = new MeshInstance3D
            {
                CastShadow = m.Motion == Models.VariantMotion.Rock ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
                VisibilityRangeEnd = m.Motion == Models.VariantMotion.Rock ? ChairFrom : SeenFrom,
            };
            piece.Root.AddChild(node);
            piece.Parts.Add(node);
        }
        AddChild(piece.Root);
        _pieces[pos] = piece;
        Place(pos, piece);
        Turn(pos, piece);
    }

    private void Remove(BlockPos pos)
    {
        if (_pieces.Remove(pos, out var p)) p.Root.QueueFree();
    }

    private void Reposition()
    {
        foreach (var (pos, p) in _pieces) Place(pos, p);
    }

    /// <summary>Die Wurzel steht in der Mitte des Blocks und dreht sich mit ihm.</summary>
    private void Place(BlockPos pos, Piece p) =>
        p.Root.Transform = new Transform3D(new Basis(Vector3.Up, -VariantBlocks.FacingOf(p.Id) * Mathf.Pi / 2), _renderer.ToLocal(pos) + new Vector3(0.5f, 0, 0.5f));

    public override void _Process(double delta)
    {
        _time += delta;
        var ear = Listener();
        foreach (var (pos, p) in _pieces)
        {
            if (p.Moves.Count == 0 || (pos.Center - ear).Length > (p.Moves[0].Motion == Models.VariantMotion.Rock ? ChairFrom : SeenFrom)) continue;
            Step(pos, p, (float)delta);
            Turn(pos, p);
        }
    }

    private void Step(BlockPos pos, Piece p, float dt)
    {
        switch (p.Moves[0].Motion)
        {
            case Models.VariantMotion.Fan:
                p.Speed = Mathf.MoveToward(p.Speed, VariantBlocks.IsOn(p.Id) ? 1 : 0, dt * 0.7f);
                p.Turned += dt * p.Speed * 3.2;
                break;
            case Models.VariantMotion.Lever:
                // nach dem ersten Drittel des Zugs kommt das Wasser, am Ende tropft es nach
                double pull = (_time - p.Since) / VariantBlocks.PumpSeconds;
                if (pull is < 0.3 or > 1.25 || (p.Turned += dt) < (pull < 0.95 ? 0.02 : 0.12)) break;
                p.Turned = 0;
                Pours(p.Root.Transform * (new Vector3(0, 8.1f, 4.5f) / 16), ((byte)Math.Max(0, p.Light.Sky), (byte)p.Light.Block));
                break;
            case Models.VariantMotion.Rock:
                bool seated = _client.Seated.Values.Any(v => v.At == pos);
                if (seated != p.Seated)
                {
                    if (seated) p.Since = _time;
                    else p.LeftAt = _time;
                    p.Seated = seated;
                }
                p.Speed = Mathf.MoveToward(p.Speed, seated ? 1 : 0, dt * 0.8f);
                break;
            case Models.VariantMotion.Wind:
            {
                // der Hahn zittert in der Böe und dreht träge nach
                var wind = _client.Wind;
                float shiver = (float)(Math.Sin(_time * 2.1 + pos.X) * 0.6 + Math.Sin(_time * 0.83 + pos.Z) * 1.0) * 0.09f * (float)Math.Min(1, wind.Strength * 1.4);
                float want = (float)wind.Yaw + shiver;
                p.Heading = p.Heading is { } now ? now + Mathf.AngleDifference(now, want) * Mathf.Min(1, dt * 1.6f) : want;
                break;
            }
            case Models.VariantMotion.Column:
            {
                float want = VariantBlocks.ColumnAt(AirHere(pos, p));
                p.Column = p.Column is { } now ? Mathf.MoveToward(now, want, dt * 1.5f) : want;
                break;
            }
        }
    }

    private double _air = 15;

    /// <summary>
    /// Die Luft an einem Thermometer, soweit sie der Spieler kennt: unter freiem Himmel die draußen, sonst die des Raums, in dem er steht. Steht er selbst draußen,
    /// bleibt die Säule im Haus stehen, wo sie war.
    /// </summary>
    private double AirHere(BlockPos pos, Piece p)
    {
        if (_client.Stats is not { } st) return _air;
        bool outside = LightSpots.Of(_client.World).At(pos.X, pos.Y, pos.Z).Sky >= 13;
        if (outside) return st.Outside;
        if (st.Place != RoomKind.Outdoors) return p.Turned = st.Inside;
        return p.Turned != 0 ? p.Turned : st.Outside;
    }

    /// <summary>Winkel (Grad) oder Höhe (Pixel) des Teils jetzt.</summary>
    private double Pose(BlockPos pos, Piece p, Models.VariantMotion motion)
    {
        switch (motion)
        {
            case Models.VariantMotion.Fan: return p.Turned % 1 * 360;
            case Models.VariantMotion.Rock:
            {
                double swing = Math.Sin((_time + Hashing.Unit(5, pos.X, pos.Y, pos.Z) * 7) * 2.3);
                double left = _time - p.LeftAt; // beim Aufstehen stößt man ihn ab, er schwingt aus
                double after = left is >= 0 and < 8 ? Math.Sin(left * 3.1) * 7 * Math.Exp(-left * 0.55) * (1 - p.Speed) : 0;
                return swing * 1.6 * p.Speed + after;
            }
            case Models.VariantMotion.Wind: return Mathf.RadToDeg(p.Heading ?? 0);
            case Models.VariantMotion.Lever:
            {
                double t = (_time - p.Since) / VariantBlocks.PumpSeconds;
                return t is >= 0 and < 1 ? Math.Sin(t * Math.PI) * 34 * (0.75 + 0.25 * Math.Cos(t * Math.PI * 4)) : 0;
            }
            default: return p.Column ?? 4;
        }
    }

    private void Turn(BlockPos pos, Piece p)
    {
        if (_time - p.LookedAt >= 1.5)
        {
            p.LookedAt = _time + Hashing.Unit(3, pos.X, pos.Y, pos.Z) * 0.5; // nicht alle im selben Bild
            var light = LightSpots.Of(_client.World).At(pos.X, pos.Y, pos.Z);
            if (light != p.Light)
            {
                p.Light = light;
                for (int i = 0; i < p.Parts.Count; i++) p.Parts[i].Mesh = Build(p.Moves[i].Boxes, light);
            }
        }
        for (int i = 0; i < p.Parts.Count; i++)
        {
            var m = p.Moves[i];
            double pose = Pose(pos, p, m.Motion);
            var at = new Vector3(m.X - 8, m.Y, m.Z - 8) / 16;
            if (m.Motion == Models.VariantMotion.Column)
            {
                p.Parts[i].Transform = new Transform3D(Basis.FromScale(new Vector3(1, Math.Max(0.05f, (float)pose), 1)), at);
                continue;
            }
            var axis = m.Axis switch { 0 => Vector3.Right, 1 => Vector3.Up, _ => Vector3.Back };
            p.Parts[i].Transform = new Transform3D(new Basis(axis, (float)Mathf.DegToRad(pose)), at);
        }
    }

    private static ArrayMesh Build(IReadOnlyList<ModelBox> boxes, (int Sky, int Block) light)
    {
        var m = new MeshData();
        Models.Emit(m, boxes, 0, 0, 0, light.Sky / 15f, light.Block / 15f);
        var mesh = new ArrayMesh();
        BlockMaterials.AddSurfaces(mesh, m);
        return mesh;
    }
}
