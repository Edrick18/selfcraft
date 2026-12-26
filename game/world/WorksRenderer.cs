using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Was an Schöpfrad und Pochwerk außer dem Holz zu sehen ist. Schöpfrad: Wasser in den Töpfen, der Strahl, wenn sie oben kippen, das Wasser auf dem
/// Schüttbrett und Tropfen von den steigenden Töpfen. Pochwerk: unter jedem Stempel ein Brocken von dem, was im Trog liegt; der fallende Schuh
/// drückt ihn platt. Alles folgt aus dem Winkel des Rads (<see cref="RotorRenderer.AngleAt"/>), darum steht mit der Welle auch das Wasser.
/// </summary>
public partial class WorksRenderer : Node3D
{
    /// <summary>Grad um die Nabe, 0 ist oben: hier fängt ein Topf an auszugießen und hier ist er leer; unten (−180) ist er eingetaucht.</summary>
    private const float PoursFrom = -30, PoursTo = 6;

    /// <summary>Steht das Rad, ist jeder Topf, der weiter als bis hierher (Grad) gestiegen ist, ausgelaufen.</summary>
    private const float KeepsTo = -55;

    /// <summary>Alle so viele Grad löst sich ein Stück Strahl, ein Tropfen vom steigenden Topf.</summary>
    private const float StreamEvery = 1.25f, DripEvery = 7.5f;

    /// <summary>Fallbeschleunigung (Blöcke je s²), so weit (Blöcke) sieht man Strahl und Brocken, so oft (Sekunden) wird nach Wasser und Rinne gesehen.</summary>
    private const float Fall = 9, SeenFrom = 56;
    private const double LookEvery = 0.5;

    private const int Stride = 16; // 12 Lage, 4 Farbe

    private sealed class Scoop
    {
        public required MeshInstance3D Water;
        public double LookedAt = double.NegativeInfinity;
        public ScoopTrouble Trouble;
        public (int Sky, int Block) Light = (-1, -1);
        public int Facing = -1;
        public float Last = float.NaN, Filled = 360; // Drehung im letzten Bild; seit wie viel Grad er Wasser schöpft
        public int Pouring = -1; // welcher Topf zuletzt oben war
    }

    private sealed class Mill
    {
        public required MeshInstance3D[] Lumps;
        public ushort Shows;
        public (int Sky, int Block) Light = (-1, -1);
        public double LookedAt = double.NegativeInfinity;
    }

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly RotorRenderer _rotors;
    private readonly Dictionary<BlockPos, Scoop> _scoops = new();
    private readonly Dictionary<BlockPos, Mill> _mills = new();
    private readonly MultiMesh _drops;
    private float[] _buffer = [];
    private double _time;

    public WorksRenderer(GameClient client, WorldRenderer renderer, RotorRenderer rotors)
    {
        (_client, _renderer, _rotors) = (client, renderer, rotors);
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

    /// <summary>Tageshelligkeit wie bei den übrigen Teilchen.</summary>
    public float Daylight { get; set; } = 1;

    /// <summary>Wo der Spieler gerade ist.</summary>
    public Func<Vec3d>? Viewer { get; set; }

    /// <summary>Ein voller Topf fängt oben an auszugießen (für den Klang).</summary>
    public event Action<Vec3d>? Poured;

    /// <summary>Für den Probelauf: wie viele Tropfen und Stücke Strahl gerade zu sehen sind, und wie viele Brocken in Trögen liegen.</summary>
    public int Drops { get; private set; }
    public int Lumps => _mills.Values.Sum(m => m.Lumps.Count(l => l.Visible));

    public override void _Process(double delta)
    {
        _time += delta;
        foreach (var pos in _scoops.Keys.Where(p => !_rotors.Works.Contains(p) || !Draft.IsScoop(_client.World.GetBlock(p))).ToList())
        {
            _scoops[pos].Water.QueueFree();
            _scoops.Remove(pos);
        }
        foreach (var pos in _mills.Keys.Where(p => !_rotors.Works.Contains(p) || !Draft.IsStampMill(_client.World.GetBlock(p))).ToList())
        {
            foreach (var lump in _mills[pos].Lumps) lump.QueueFree();
            _mills.Remove(pos);
        }
        int n = 0;
        var here = Viewer?.Invoke();
        foreach (var pos in _rotors.Works)
        {
            ushort id = _client.World.GetBlock(pos);
            bool near = here is not { } h || Math.Abs(h.X - pos.X) < SeenFrom && Math.Abs(h.Y - pos.Y) < SeenFrom && Math.Abs(h.Z - pos.Z) < SeenFrom;
            if (Draft.IsScoop(id)) n = Show(pos, id, near, n);
            else if (Draft.IsStampMill(id)) ShowLumps(pos, id, near);
        }
        Drops = n;
        if (n == 0 && _drops.VisibleInstanceCount <= 0) return;
        int room = _buffer.Length / Stride;
        if (_drops.InstanceCount != room) _drops.InstanceCount = room;
        if (room > 0) _drops.Buffer = _buffer;
        _drops.VisibleInstanceCount = n;
    }

    // ---------------- Schöpfrad ----------------

    private int Show(BlockPos pos, ushort id, bool near, int n)
    {
        if (!_scoops.TryGetValue(pos, out var s))
        {
            s = new Scoop { Water = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false } };
            AddChild(s.Water);
            _scoops[pos] = s;
        }
        int facing = Facings.Of(id), dir = PowerNet.FacingDir(facing);
        if (_time - s.LookedAt >= LookEvery)
        {
            s.LookedAt = _time;
            s.Trouble = Draft.ScoopCheck(_client.World, pos, id, out _);
            var light = LightSpots.Of(_client.World).At(pos.X, pos.Y + 1, pos.Z);
            if (light != s.Light || facing != s.Facing)
            {
                (s.Light, s.Facing) = (light, facing);
                var mesh = new ArrayMesh();
                mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, WorldRenderer.ToArrays(ChunkMesher.ScoopTray(facing, light.Sky / 15f, light.Block / 15f)).ToGodot());
                mesh.SurfaceSetMaterial(0, BlockMaterials.Liquid);
                s.Water.Mesh = mesh;
            }
        }
        float angle = _rotors.AngleAt(pos) ?? 0, speed = _rotors.SpeedAt(pos) ?? 0;
        // wie weit seit dem letzten Bild gedreht: so lange ist jeder Topf, der unten vorbeikam, voll
        float turned = float.IsNaN(s.Last) ? 0 : Mathf.RadToDeg(angle - s.Last);
        if (turned < 0) turned += 720;
        s.Last = angle;
        s.Filled = s.Trouble is ScoopTrouble.Dry or ScoopTrouble.Blocked ? 0 : MathF.Min(360, s.Filled + turned);
        bool runs = speed > 0 && s.Trouble == ScoopTrouble.None;
        s.Water.Visible = runs && s.Filled > 180;
        var origin = _renderer.ToLocal(pos) + new Vector3(0.5f, 0.5f, 0.5f);
        s.Water.Position = origin;
        if (!near) return n;

        float sense = _rotors.TurnAt(pos, dir) ?? 1, spin = Mathf.RadToDeg(angle), pace = Mathf.RadToDeg(speed);
        static float Curve(float l) => 0.025f + 0.975f * MathF.Pow(Math.Clamp(l, 0, 1), 1.35f);
        float bright = MathF.Max(Curve(s.Light.Sky / 15f * Daylight), Curve(s.Light.Block / 15f) * 0.95f);

        // aus dem Rahmen des Rads (Pixel um die Nabe, +Z zum Ausguss, läuft gegen den Uhrzeigersinn) in die Welt
        Vector3 Out(float x, float y, float z)
        {
            var (wx, wy, wz) = Models.Turn(dir, (x * sense, y, z));
            return new Vector3(wx, wy, wz) / 16f;
        }

        const float reach = Models.ScoopPotAt, half = Models.ScoopPotHalf, front = Models.ScoopPotOut, tray = Models.ScoopTrayAt;
        var (sinTilt, cosTilt) = MathF.SinCos(Mathf.DegToRad(Models.ScoopPotTilt));
        for (int k = 0; k < Draft.ScoopPots; k++)
        {
            float at = Mathf.PosMod(spin + k * 360f / Draft.ScoopPots + 180, 360) - 180; // −180 bis 180, 0 oben
            if (at + 180 > s.Filled) continue; // war noch nicht im Wasser
            var (sin, cos) = MathF.SinCos(Mathf.DegToRad(at));
            // Wasser in der Mündung, von unten bis er leer ist
            if (at < (runs ? PoursTo : KeepsTo))
            {
                float mx = -cosTilt * (half + 0.2f), my = reach - sinTilt * (half + 0.2f);
                var mouth = origin + Out(mx * cos - my * sin, mx * sin + my * cos, front);
                var normal = Out(-cosTilt * cos + sinTilt * sin, -cosTilt * sin - sinTilt * cos, 0).Normalized();
                float left = at < PoursFrom ? 1 : (PoursTo - at) / (PoursTo - PoursFrom);
                n = Put(n, mouth, normal, 2.1f / 16, 2.1f / 16, 0.12f / 16, bright, 0.35f + 0.5f * left, still: true);
            }
            if (!runs) continue;
            // Strahl: jedes Stück verlässt die Mündung bei einem festen Winkel und fällt seitdem
            int salt = k * 977;
            for (int i = (int)MathF.Floor(MathF.Min(at, PoursTo) / StreamEvery); i * StreamEvery >= PoursFrom; i--)
            {
                float from = i * StreamEvery, age = (at - from) / pace;
                var (es, ec) = MathF.SinCos(Mathf.DegToRad(from));
                float jitter = (float)Hashing.Unit(31, i, salt, 0) - 0.5f, size = (float)Hashing.Unit(37, i, salt, 0);
                // die untere Kante der Mündung, dort läuft es über
                float lx = -cosTilt * half - sinTilt * 1.3f, ly = reach - sinTilt * half - cosTilt * 1.3f;
                float x0 = lx * ec - ly * es, y0 = lx * es + ly * ec;
                float drift = -2.2f + 2 * jitter, land = MathF.Sqrt(MathF.Max(0.0001f, 2 * (y0 - tray) / 16 / Fall));
                float x = x0 + drift * MathF.Min(age, land), z = front + 2.6f * jitter;
                float strong = MathF.Min(1, MathF.Min((from - PoursFrom) / 6, (PoursTo - from) / 9) + 0.25f);
                if (age <= land)
                {
                    float y = y0 - Fall * age * age / 2 * 16, v = Fall * age, length = MathF.Max(0.045f, v * StreamEvery / pace * 1.3f);
                    n = Put(n, origin + Out(x, y, z), Vector3.Down, (0.05f + 0.045f * size) * strong, (0.05f + 0.045f * size) * strong, length, bright, 0.72f);
                    continue;
                }
                float t = age - land; // aufgeschlagen: ein kleiner Spritzer
                if (t > 0.2f || (i & 1) == 0) break;
                float a = size * MathF.Tau;
                n = Put(n, origin + Out(x + MathF.Cos(a) * 9 * t, tray + 16 * (1.1f * t - Fall * t * t / 2), z + MathF.Sin(a) * 9 * t), Vector3.Up, 0.03f, 0.03f, 0.03f, bright, 0.7f * (1 - t / 0.2f));
            }
            // Tropfen vom nassen Topf, solange er steigt
            for (int i = (int)MathF.Floor(MathF.Min(at, -45) / DripEvery); i * DripEvery >= -150; i--)
            {
                float from = i * DripEvery, age = (at - from) / pace;
                var (es, ec) = MathF.SinCos(Mathf.DegToRad(from));
                float jitter = (float)Hashing.Unit(41, i, salt, 0) - 0.5f, side = (float)Hashing.Unit(43, i, salt, 0) - 0.5f;
                float x = -reach * es + 4 * jitter, y = reach * ec - 3 - Fall * age * age / 2 * 16;
                if (y < -10) break; // im Wasser
                n = Put(n, origin + Out(x, y, front + 4 * side), Vector3.Down, 0.028f, 0.028f, MathF.Max(0.035f, Fall * age * 0.02f), bright, 0.75f);
            }
        }
        if (!runs) return n;
        int over = (int)MathF.Floor((spin - PoursFrom) / (360f / Draft.ScoopPots));
        if (over != s.Pouring && s.Pouring >= 0 && s.Filled > 180) Poured?.Invoke(pos.Center + new Vec3d(0, 0.9, 0));
        s.Pouring = over;
        return n;
    }

    /// <summary>Ein Quader Wasser, <paramref name="length"/> lang in Richtung <paramref name="along"/>; <paramref name="still"/> steht es im Topf, sonst schäumt es heller.</summary>
    private int Put(int n, Vector3 p, Vector3 along, float wide, float deep, float length, float light, float alpha, bool still = false)
    {
        int k = n * Stride;
        if (k + Stride > _buffer.Length) Array.Resize(ref _buffer, Math.Max(_buffer.Length * 2, 256 * Stride));
        var z = along;
        var x = (MathF.Abs(z.Y) > 0.99f ? Vector3.Right : Vector3.Up).Cross(z).Normalized();
        var y = z.Cross(x);
        (x, y, z) = (x * wide, y * deep, z * length);
        _buffer[k] = x.X; _buffer[k + 1] = y.X; _buffer[k + 2] = z.X; _buffer[k + 3] = p.X;
        _buffer[k + 4] = x.Y; _buffer[k + 5] = y.Y; _buffer[k + 6] = z.Y; _buffer[k + 7] = p.Y;
        _buffer[k + 8] = x.Z; _buffer[k + 9] = y.Z; _buffer[k + 10] = z.Z; _buffer[k + 11] = p.Z;
        var (r, g, b) = still ? (0.24f, 0.46f, 0.6f) : (0.55f, 0.76f, 0.9f);
        _buffer[k + 12] = r * light; _buffer[k + 13] = g * light; _buffer[k + 14] = b * light; _buffer[k + 15] = alpha;
        return n + 1;
    }

    // ---------------- Pochwerk ----------------

    /// <summary>Größe eines Brockens im Trog (Blöcke).</summary>
    private const float LumpSize = 0.24f;

    private void ShowLumps(BlockPos pos, ushort id, bool near)
    {
        if (!_mills.TryGetValue(pos, out var m))
        {
            m = new Mill { Lumps = [.. Enumerable.Range(0, StampMotion.Stamps).Select(_ => new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false })] };
            foreach (var lump in m.Lumps) AddChild(lump);
            _mills[pos] = m;
        }
        var trough = near && _client.Displays.TryGetValue(pos, out var shown) && shown.Length > 0 ? shown[0] : ItemStack.Empty;
        if (_time - m.LookedAt >= LookEvery || !trough.IsEmpty && trough.Id != m.Shows)
        {
            m.LookedAt = _time;
            var light = LightSpots.Of(_client.World).At(pos.X, pos.Y, pos.Z);
            if (!trough.IsEmpty && (trough.Id != m.Shows || light != m.Light))
            {
                (m.Shows, m.Light) = (trough.Id, light);
                var mesh = LumpMesh(trough.Id, light);
                foreach (var lump in m.Lumps) lump.Mesh = mesh;
            }
        }
        float angle = _rotors.AngleAt(pos) ?? 0;
        int dir = PowerNet.FacingDir(Facings.Of(id));
        var origin = _renderer.ToLocal(pos) + new Vector3(0.5f, 0.5f, 0.5f);
        for (int s = 0; s < m.Lumps.Length; s++)
        {
            var node = m.Lumps[s];
            node.Visible = !trough.IsEmpty && trough.Count > s;
            if (!node.Visible) continue;
            // Der Schuh lässt ihm so viel Höhe, wie der Stempel gehoben ist; nach jedem Schlag liegt ein anderer da
            float room = (StampMotion.Lift(angle, s) + 0.55f) / 16, high = MathF.Min(LumpSize, room);
            int beat = StampMotion.Beat(angle, s);
            float yaw = (float)Hashing.Unit(51, beat, s, pos.X + pos.Z) * MathF.Tau, spread = 1 + 0.45f * (1 - high / LumpSize);
            var (x, y, z) = Models.Turn(dir, (Models.StampX(s), Models.StampShoeAt - 0.5f, -5.6f));
            node.Transform = new Transform3D(new Basis(Vector3.Up, yaw).Scaled(new Vector3(LumpSize * spread, high, LumpSize * spread)), origin + new Vector3(x, y, z) / 16f + Vector3.Up * high / 2);
        }
    }

    private static ArrayMesh LumpMesh(ushort item, (int Sky, int Block) light)
    {
        var shape = Models.Item(item);
        var m = new MeshData();
        m.Positions.AddRange(shape.Positions); m.Normals.AddRange(shape.Normals); m.Uvs.AddRange(shape.Uvs); m.Layers.AddRange(shape.Layers); m.Tints.AddRange(shape.Tints);
        m.Shades.AddRange(shape.Shades); m.Indices.AddRange(shape.Indices);
        for (int i = 0; i < m.VertexCount; i++)
        {
            m.SkyLight.Add(light.Sky / 15f);
            m.BlockLight.Add(light.Block / 15f);
        }
        var mesh = new ArrayMesh();
        BlockMaterials.AddSurfaces(mesh, m);
        return mesh;
    }
}
