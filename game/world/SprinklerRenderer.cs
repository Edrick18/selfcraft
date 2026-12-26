using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Laufende Beregner: der Kopf dreht sich, aus seinen beiden Düsen fliegen Tropfen, die eine wirft weit, die andere nah. Jeder Tropfen fliegt
/// geradeaus weiter, während der Kopf sich dreht; darum biegen sich die Strahlen. Sie enden dort, wohin das Wasser wirklich kommt
/// (<see cref="Controls.LandsOn"/>, <see cref="Controls.Shadowed"/>). Jeder Tropfen folgt allein aus der Zeit, gespeichert wird keiner.
/// Steht der Beregner, gehört der Kopf zum festen Modell des Blocks.
/// </summary>
public partial class SprinklerRenderer : Node3D
{
    /// <summary>Drehung des Kopfs (Bogenmaß je Sekunde) und Abstand zweier Tropfen einer Düse (Sekunden).</summary>
    private const float Turning = 1.5f, Every = 0.022f;

    /// <summary>Fallbeschleunigung der Tropfen (Blöcke je s²); feine Tropfen fallen langsamer als ein Stein.</summary>
    private const float Fall = 8;

    /// <summary>Mündung der Düsen: Abstand von der Achse und Höhe im Block. So lange (Sekunden) spritzt ein Tropfen noch, wo er auftrifft.</summary>
    private const float MouthAt = 0.42f, MouthHeight = 0.98f, SplashSeconds = 0.24f;

    /// <summary>In so vielen Richtungen wird gemerkt, wie weit das Wasser kommt; so oft (Sekunden) wird nachgesehen.</summary>
    private const int Directions = 96;
    private const double LookEvery = 2;

    private const int Stride = 16; // 12 Lage, 4 Farbe

    internal const string DropShader = """
        shader_type spatial;
        render_mode unshaded, blend_mix, depth_draw_never, cull_back, shadows_disabled;
        void fragment() {
            ALBEDO = pow(COLOR.rgb, vec3(2.2));
            ALPHA = COLOR.a;
        }
        """;

    private sealed class Running
    {
        public required MeshInstance3D Head;
        public double Since, LookedAt = double.NegativeInfinity;
        public (int Sky, int Block) Light = (-1, 0);
        public readonly (float Reach, float Ground)[] Lands = new (float, float)[Directions];
    }

    private readonly ChunkMap _world;
    private readonly WorldRenderer _renderer;
    private readonly Dictionary<BlockPos, Running> _running = new();
    private readonly MultiMesh _drops;
    private float[] _buffer = [];
    private double _time;

    public SprinklerRenderer(ChunkMap world, WorldRenderer renderer)
    {
        _world = world;
        _renderer = renderer;
        _drops = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = new BoxMesh { Size = Vector3.One, Material = new ShaderMaterial { Shader = new Shader { Code = DropShader }, RenderPriority = 1 } },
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

    /// <summary>Alle laufenden Beregner (für das Zischen).</summary>
    public IEnumerable<BlockPos> Places => _running.Keys;

    /// <summary>Für den Probelauf: Drehwinkel des Kopfs an dieser Stelle, und wie viele Tropfen gerade fliegen.</summary>
    public float? AngleAt(BlockPos pos) => _running.TryGetValue(pos, out var r) ? (float)(_time - r.Since) * Turning : null;
    public int Drops { get; private set; }

    public override void _Ready() => _renderer.OriginShifted += Reposition;

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    /// <summary>Hat dieser Block hier ein eigenes Teil? Danach sucht <see cref="BlockWatch"/> in jedem neuen Chunk.</summary>
    public static bool Wants(ushort id) => Controls.IsRaining(id);

    public void OnChunkUnloaded(ChunkPos cp)
    {
        var gone = new List<BlockPos>();
        foreach (var pos in _running.Keys)
            if (pos.Chunk == cp) gone.Add(pos);
        foreach (var pos in gone) Remove(pos);
    }

    /// <summary>Ein Block hat sich geändert.</summary>
    public void Refresh(BlockPos pos)
    {
        bool runs = Controls.IsRaining(_world.GetBlock(pos));
        if (runs == _running.ContainsKey(pos)) return;
        if (!runs)
        {
            Remove(pos);
            return;
        }
        var head = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(head);
        _running[pos] = new Running { Head = head, Since = _time };
    }

    private void Remove(BlockPos pos)
    {
        if (_running.Remove(pos, out var r)) r.Head.QueueFree();
    }

    private void Reposition()
    {
        foreach (var (pos, r) in _running) Place(pos, r);
    }

    private void Place(BlockPos pos, Running r) =>
        r.Head.Transform = new Transform3D(new Basis(Vector3.Up, (float)(_time - r.Since) * Turning), _renderer.ToLocal(pos) + new Vector3(0.5f, 0, 0.5f));

    public override void _Process(double delta)
    {
        _time += delta;
        int n = 0;
        foreach (var (pos, r) in _running)
        {
            if (_time - r.LookedAt >= LookEvery) Look(pos, r);
            Place(pos, r);
            var at = _renderer.ToLocal(pos) + new Vector3(0.5f, 0, 0.5f);
            for (int jet = 0; jet < 4; jet++) n = Spray(at, r, jet, n);
        }
        Drops = n;
        if (n == 0 && _drops.VisibleInstanceCount <= 0) return;
        int room = _buffer.Length / Stride;
        if (_drops.InstanceCount != room) _drops.InstanceCount = room;
        if (room > 0) _drops.Buffer = _buffer;
        _drops.VisibleInstanceCount = n;
    }

    /// <summary>Nachsehen, wohin das Wasser kommt, und den Kopf neu bauen, wenn sich das Licht geändert hat.</summary>
    private void Look(BlockPos pos, Running r)
    {
        r.LookedAt = _time + Hashing.Unit(3, pos.X, pos.Y, pos.Z) * 0.5; // nicht alle im selben Bild
        for (int i = 0; i < Directions; i++)
        {
            var (sin, cos) = MathF.SinCos(i * MathF.Tau / Directions);
            float square = MathF.Max(MathF.Abs(cos), MathF.Abs(sin)), edge = (Controls.SprinklerRadius + 0.4f) / square;
            // von außen nach innen: die erste Säule, in die das Wasser fällt
            float reach = MouthAt + 0.2f, ground = 0;
            for (float d = edge; d > MouthAt + 0.2f; d -= 0.5f)
            {
                int dx = (int)MathF.Floor(0.5f + cos * d), dz = (int)MathF.Floor(0.5f - sin * d);
                if (Controls.Shadowed(_world, pos, dx, dz)) continue;
                (reach, ground) = (d, Controls.LandsOn(_world, pos, dx, dz) is { } p ? p.Y + 1 - pos.Y : -Controls.SprinklerBelow);
                break;
            }
            r.Lands[i] = (reach, ground);
        }
        var light = LightSpots.Of(_world).At(pos.X, pos.Y, pos.Z);
        if (light == r.Light) return;
        r.Light = light;
        var m = new MeshData();
        Models.Emit(m, Models.SprinklerHead(_world.GetBlock(pos)), -0.5f, 0, -0.5f, light.Sky / 15f, light.Block / 15f);
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, WorldRenderer.ToArrays(m).ToGodot());
        mesh.SurfaceSetMaterial(0, BlockMaterials.Opaque);
        r.Head.Mesh = mesh;
    }

    /// <summary>
    /// Alle Tropfen einer Düse, die jetzt in der Luft sind oder eben aufspritzen: 0 und 1 die Strahlen der beiden Düsen, 2 und 3 der feine
    /// Schleier, der sich unterwegs von ihnen löst.
    /// </summary>
    private int Spray(Vector3 at, Running r, int jet, int n)
    {
        static float Curve(float l) => 0.025f + 0.975f * MathF.Pow(Math.Clamp(l, 0, 1), 1.35f);
        float light = MathF.Max(Curve(r.Light.Sky / 15f * Daylight), Curve(r.Light.Block / 15f) * 0.95f);
        double now = _time - r.Since;
        bool mist = jet >= 2, wideThrow = jet % 2 == 0;
        for (int i = (int)(now / Every); i >= 0; i--)
        {
            float age = (float)(now - i * (double)Every);
            if (age > 1.9f) break;
            float wobble = (float)Hashing.Unit(11 + jet, i, 0, 0), size = (float)Hashing.Unit(13 + jet, i, 0, 0), side = (float)Hashing.Unit(17 + jet, i, 0, 0) - 0.5f;
            double turn = i * (double)Every * Turning + jet * Math.PI + side * (mist ? 0.34 : 0.09);
            float angle = (float)(turn % Math.Tau);
            var (reach, ground) = r.Lands[(int)MathF.Round(angle / MathF.Tau * Directions) % Directions];
            reach = MathF.Max(MouthAt + 0.2f, reach * ((wideThrow ? 0.9f + 0.1f * wobble : 0.35f + 0.3f * wobble) * (mist ? 0.55f + 0.4f * size : 1)));
            float flight = 0.5f + 0.1f * reach, out1 = (reach - MouthAt) / flight, up = (ground - MouthHeight) / flight + Fall * flight / 2;
            if (age > flight + SplashSeconds) continue;
            var (sin, cos) = MathF.SinCos(angle);
            var dir = new Vector3(cos, 0, -sin);
            if (age <= flight)
            {
                // Strahl: am Anfang dicht und dünn, dann zerfällt er in dickere Tropfen
                var p = at + dir * (MouthAt + out1 * age) + Vector3.Up * (MouthHeight + up * age - Fall * age * age / 2);
                var v = dir * out1 + Vector3.Up * (up - Fall * age);
                float share = age / flight, wide = mist ? 0.012f + 0.01f * size : 0.022f + (0.01f + 0.02f * size) * share;
                float length = mist ? wide * 2.2f : Mathf.Lerp(v.Length() * Every * 1.15f, wide * 1.8f, MathF.Min(1, share * 1.5f));
                n = Drop(n, p, v, wide, length, light, mist ? 0.55f * MathF.Min(1, share * 4) : 0.72f - 0.12f * share);
                continue;
            }
            // aufgeschlagen: drei kleine Spritzer
            float t = age - flight;
            for (int k = 0; !mist && k < 3; k++)
            {
                var (s2, c2) = MathF.SinCos(MathF.Tau * (k / 3f + size));
                var v = new Vector3(c2 * 0.8f, 1.3f + 0.6f * wobble - 9 * t, s2 * 0.8f);
                var p = at + dir * reach + new Vector3(c2 * 0.8f * t, ground + 0.02f + (1.3f + 0.6f * wobble) * t - 4.5f * t * t, s2 * 0.8f * t);
                n = Drop(n, p, v, 0.02f, 0.028f, light, 0.7f * (1 - t / SplashSeconds));
            }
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
        _buffer[k + 12] = 0.7f * light; _buffer[k + 13] = 0.86f * light; _buffer[k + 14] = 0.97f * light; _buffer[k + 15] = alpha;
        return n + 1;
    }
}
