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
/// Paket House: was sich im Haus bewegt. Uhrzeiger nach der Spielzeit, Pendel, Ventilatoren und Waschtrommel (<see cref="HouseMotions"/>), die Tropfen der Dusche und des
/// laufenden Hahns und was davon zu hören ist. Alles Übrige gehört zum festen Modell des Blocks.
/// </summary>
public partial class HouseRenderer : Node3D
{
    private const float SeenFrom = 56, DropsFrom = 28;

    /// <summary>Tropfen je Dusche, so lange (Sekunden) fallen sie; Spritzer unter einem Hahn.</summary>
    private const int ShowerDrops = 110, TapDrops = 10;
    private const float ShowerFall = 0.42f, TapFall = 0.3f;

    /// <summary>So schnell laufen Ventilatoren an und aus (je Sekunde).</summary>
    private const float Spin = 0.55f;

    private const int Stride = 16; // 12 Lage, 4 Farbe

    private sealed class Piece
    {
        public required ushort Id;
        public required Node3D Root;
        public required IReadOnlyList<Models.HouseMove> Moves;
        public readonly List<MeshInstance3D> Parts = [];
        public (int Sky, int Block) Light = (-1, 0);
        public double LookedAt = double.NegativeInfinity, Turned;
        public float Speed;
    }

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly Dictionary<BlockPos, Piece> _pieces = new();
    private readonly MultiMesh _drops;
    private float[] _buffer = [];
    private double _time;
    private int _hour = -1;

    /// <summary>Eine Standuhr schlägt: wo und wie oft.</summary>
    public event Action<BlockPos, int>? Chimes;

    public required Func<Vec3d> Listener { get; init; }

    /// <summary>Tageshelligkeit wie bei den übrigen Teilchen.</summary>
    public float Daylight { get; set; } = 1;

    public HouseRenderer(GameClient client, WorldRenderer renderer)
    {
        (_client, _renderer) = (client, renderer);
        _drops = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = new BoxMesh { Size = Vector3.One, Material = new ShaderMaterial { Shader = new Shader { Code = SprinklerRenderer.DropShader }, RenderPriority = 1 } },
        };
        AddChild(new MultiMeshInstance3D
        {
            Multimesh = _drops,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            CustomAabb = new Aabb(new Vector3(-4096, -4096, -4096), new Vector3(8192, 8192, 8192)),
        });
    }

    /// <summary>Für den Probelauf: wie viele Stücke hier geführt werden, wie viele Tropfen fallen, und wie weit das erste Teil an dieser Stelle gedreht ist (Grad).</summary>
    public int Count => _pieces.Count;
    public int Drops { get; private set; }
    public double? AngleAt(BlockPos pos) => _pieces.TryGetValue(pos, out var p) && p.Moves.Count > 0 ? Angle(p, p.Moves[0].Motion) : null;

    public override void _Ready() => _renderer.OriginShifted += Reposition;

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    /// <summary>Hat dieser Block hier ein eigenes Teil oder einen Klang? Danach sucht <see cref="BlockWatch"/> in jedem neuen Chunk.</summary>
    public static bool Wants(ushort id) => HouseIds.Is(id) && (Models.HouseMoving(id).Count > 0 || HouseIds.Runs(id) && HouseIds.HasWater(id) || IsPlaying(id));

    private static bool IsPlaying(ushort id) => HouseIds.Is(id, HousePart.Radio) && HouseIds.Of(id).Phase == HouseIds.On;

    /// <summary>Radios, die gerade spielen.</summary>
    public IEnumerable<BlockPos> Radios => _pieces.Where(p => IsPlaying(p.Value.Id)).Select(p => p.Key);

    /// <summary>Dauerklänge: Hahn, Dusche, Waschmaschine, Ventilator und das Ticken der Uhren.</summary>
    public IEnumerable<(Sound Sound, Vec3d At, float Gain)> Sounding =>
        _pieces.Select(p => (Sound: SoundOf(p.Value.Id), At: p.Key.Center, Gain: 1f)).Where(x => x.Sound != Sound.None);

    private static Sound SoundOf(ushort id) => HouseIds.PartOf(id) switch
    {
        HousePart.Shower when HouseIds.Runs(id) => Sound.LoopShower,
        HousePart.Washer when HouseIds.Runs(id) => Sound.LoopWasher,
        HousePart.Sink or HousePart.Basin or HousePart.Tub when HouseIds.Runs(id) => Sound.LoopTap,
        HousePart.CeilingFan or HousePart.StandFan when HouseIds.Of(id).Phase == HouseIds.On => Sound.LoopFan,
        HousePart.TallClock => Sound.LoopClock,
        _ => Sound.None,
    };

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
        // an oder aus: dieselben Teile drehen weiter, der Ventilator läuft nach
        if (had is not null && HouseIds.ItemOf(had.Id) == HouseIds.ItemOf(id) && HouseIds.Facing(had.Id) == HouseIds.Facing(id))
        {
            had.Id = id;
            return;
        }
        if (had is not null) Remove(pos);
        var piece = new Piece { Id = id, Root = new Node3D(), Moves = Models.HouseMoving(id) };
        foreach (var _ in piece.Moves)
        {
            var node = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = SeenFrom };
            piece.Root.AddChild(node);
            piece.Parts.Add(node);
        }
        AddChild(piece.Root);
        _pieces[pos] = piece;
        Place(pos, piece);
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
        p.Root.Transform = new Transform3D(new Basis(Vector3.Up, -HouseIds.Facing(p.Id) * Mathf.Pi / 2), _renderer.ToLocal(pos) + new Vector3(0.5f, 0, 0.5f));

    private double Angle(Piece p, Models.HouseMotion motion) => motion is Models.HouseMotion.Fan ? p.Turned % 1 * 360 : HouseMotions.Angle(motion, _client.Calendar.HourOfDay, _time, HouseIds.Runs(p.Id));

    public override void _Process(double delta)
    {
        _time += delta;
        var ear = Listener();
        int n = 0;
        foreach (var (pos, p) in _pieces)
        {
            double far = (pos.Center - ear).Length;
            if (p.Moves.Count > 0)
            {
                bool on = HouseIds.Of(p.Id).Phase == HouseIds.On;
                p.Speed = Mathf.MoveToward(p.Speed, on ? 1 : 0, (float)delta * Spin);
                p.Turned += delta * p.Speed * (HouseIds.PartOf(p.Id) == HousePart.StandFan ? HouseMotions.StandFanTurns : HouseMotions.FanTurns);
                if (far < SeenFrom) Turn(pos, p);
            }
            if (far < DropsFrom && HouseIds.Runs(p.Id) && HouseIds.PartOf(p.Id) != HousePart.Washer) n = Spray(pos, p, n);
        }
        Drops = n;
        if (n > 0 || _drops.VisibleInstanceCount > 0)
        {
            int room = _buffer.Length / Stride;
            if (_drops.InstanceCount != room) _drops.InstanceCount = room;
            if (room > 0) _drops.Buffer = _buffer;
            _drops.VisibleInstanceCount = n;
        }
        Strike(ear);
    }

    private void Turn(BlockPos pos, Piece p)
    {
        if (_time - p.LookedAt >= 1.5)
        {
            p.LookedAt = _time + Hashing.Unit(3, pos.X, pos.Y, pos.Z) * 0.5; // nicht alle im selben Bild
            // die Standuhr hat ihr Zifferblatt oben: Es zählt das hellere der beiden Felder
            var spots = LightSpots.Of(_client.World);
            var light = spots.At(pos.X, pos.Y, pos.Z);
            if (HouseIds.PartOf(p.Id) == HousePart.TallClock && spots.At(pos.X, pos.Y + 1, pos.Z) is var up) light = (Math.Max(light.Sky, up.Sky), Math.Max(light.Block, up.Block));
            if (light != p.Light)
            {
                p.Light = light;
                for (int i = 0; i < p.Parts.Count; i++) p.Parts[i].Mesh = Build(p.Moves[i].Boxes, light);
            }
        }
        for (int i = 0; i < p.Parts.Count; i++)
        {
            var m = p.Moves[i];
            var axis = m.Axis switch { 0 => Vector3.Right, 1 => Vector3.Up, _ => Vector3.Back };
            p.Parts[i].Transform = new Transform3D(new Basis(axis, (float)Mathf.DegToRad(Angle(p, m.Motion))), new Vector3(m.X - 8, m.Y, m.Z - 8) / 16);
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

    /// <summary>Zur vollen Stunde schlagen die Standuhren in der Nähe.</summary>
    private void Strike(Vec3d ear)
    {
        int hour = (int)Math.Floor(_client.Calendar.HourOfDay);
        if (hour == _hour) return;
        bool turned = _hour >= 0 && hour == (_hour + 1) % 24; // vorgestellte Zeit schlägt nicht
        _hour = hour;
        if (!turned) return;
        foreach (var (pos, p) in _pieces)
            if (HouseIds.PartOf(p.Id) == HousePart.TallClock && (pos.Center - ear).Length < 30) Chimes?.Invoke(pos, HouseMotions.Strikes(hour));
    }

    // ---------------- Wasser ----------------

    /// <summary>Alle Tropfen dieses Stücks, die jetzt fallen oder eben aufspritzen. Jeder folgt allein aus der Zeit, gespeichert wird keiner.</summary>
    private int Spray(BlockPos pos, Piece p, int n)
    {
        static float Curve(float l) => 0.025f + 0.975f * MathF.Pow(Math.Clamp(l, 0, 1), 1.35f);
        var spot = LightSpots.Of(_client.World).At(pos.X, pos.Y, pos.Z);
        float light = MathF.Max(Curve(spot.Sky / 15f * Daylight), Curve(spot.Block / 15f) * 0.95f);
        bool shower = HouseIds.PartOf(p.Id) == HousePart.Shower;
        var (x, z, top, floor, wide) = shower ? (8f, 7.2f, 25.8f, 1.4f, 2.4f) : HouseIds.PartOf(p.Id) switch
        {
            HousePart.Sink => (8f, 6.85f, 11.6f, 10.9f, 0.5f),
            HousePart.Basin => (8f, 5.95f, 11.3f, 10.5f, 0.5f),
            _ => (9.2f, 5.65f, HouseIds.TubLevel(p.Id) switch { 0 => 4.6f, 1 => 5.7f, 2 => 7.3f, _ => 8.9f }, HouseIds.TubLevel(p.Id) switch { 0 => 3.8f, 1 => 4.9f, 2 => 6.5f, _ => 8.1f }, 0.5f),
        };
        int count = shower ? ShowerDrops : TapDrops;
        float fall = shower ? ShowerFall : TapFall, splash = 0.2f, life = fall + splash;
        var root = p.Root.Transform;
        for (int i = 0; i < count; i++)
        {
            double phase = _time / life + (double)i / count;
            int turn = (int)Math.Floor(phase);
            float age = (float)(phase - turn) * life;
            float a = (float)Hashing.Unit(21, i, turn, pos.X) * MathF.Tau, r = MathF.Sqrt((float)Hashing.Unit(22, i, turn, pos.Z)) * wide, size = (float)Hashing.Unit(23, i, turn, 0);
            var (sin, cos) = MathF.SinCos(a);
            float spread = shower ? 1 + 0.55f * MathF.Min(1, age / fall) : 1;
            if (shower && age <= fall)
            {
                float t = age / fall, y = Mathf.Lerp(top, floor, 0.55f * t + 0.45f * t * t);
                var at = root * (new Vector3(x + cos * r * spread - 8, y, z + sin * r * spread - 8) / 16);
                n = Drop(n, at, new Vector3(cos * 0.15f, -4, sin * 0.15f), 0.009f + 0.007f * size, 0.1f + 0.07f * t, light, 0.62f);
                continue;
            }
            // aufgeschlagen: kleine Spritzer
            float s = shower ? age - fall : age, go = shower ? 0.55f : 0.42f, lift = (shower ? 0.9f : 0.75f) + 0.5f * size;
            if (s > splash) continue;
            var foot = new Vector3(x + cos * r * spread - 8, floor, z + sin * r * spread - 8) / 16;
            var v = new Vector3(cos * go, lift - 9 * s, sin * go);
            n = Drop(n, root * (foot + new Vector3(cos * go * s, lift * s - 4.5f * s * s, sin * go * s)), root.Basis * v, 0.013f, 0.018f, light, 0.65f * (1 - s / splash));
        }
        return n;
    }

    /// <summary>Ein Tropfen: ein Quader längs seiner Flugrichtung.</summary>
    private int Drop(int n, Vector3 p, Vector3 v, float wide, float length, float light, float alpha)
    {
        int k = n * Stride;
        if (k + Stride > _buffer.Length) Array.Resize(ref _buffer, Math.Max(_buffer.Length * 2, 256 * Stride));
        var z = v.LengthSquared() > 1e-6f ? v.Normalized() : Vector3.Up;
        var x = (MathF.Abs(z.Y) > 0.99f ? Vector3.Right : Vector3.Up).Cross(z).Normalized();
        var y = z.Cross(x);
        (x, y, z) = (x * wide, y * wide, z * length);
        _buffer[k] = x.X; _buffer[k + 1] = y.X; _buffer[k + 2] = z.X; _buffer[k + 3] = p.X;
        _buffer[k + 4] = x.Y; _buffer[k + 5] = y.Y; _buffer[k + 6] = z.Y; _buffer[k + 7] = p.Y;
        _buffer[k + 8] = x.Z; _buffer[k + 9] = y.Z; _buffer[k + 10] = z.Z; _buffer[k + 11] = p.Z;
        _buffer[k + 12] = 0.74f * light; _buffer[k + 13] = 0.88f * light; _buffer[k + 14] = 0.97f * light; _buffer[k + 15] = alpha;
        return n + 1;
    }
}
