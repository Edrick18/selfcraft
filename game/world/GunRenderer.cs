using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Was man von einem Schuss sieht: das Zischen auf der Pfanne, Blitz und Rauch an der Mündung, die Leuchtspur der Geschosse und die leeren Hülsen, die aus
/// der Waffe fliegen (gleich danach liegen sie als Gegenstand da). Der Server meldet, wohin
/// sie fliegen (<see cref="GunShotMsg"/>), hier fliegen sie nur fürs Auge; was sie treffen, meldet er selbst (<see cref="BulletHitsMsg"/>).
/// </summary>
public partial class GunRenderer : Node3D
{
    /// <summary>So kurz brennt das Mündungsfeuer; auf der Pfanne etwas länger.</summary>
    private const double FlashSeconds = 0.09, PanSeconds = 0.12;

    /// <summary>So weit neben der wahren Bahn beginnt die Spur (an der Mündung im Bild) und so viele Blöcke braucht sie, bis sie auf ihr liegt.</summary>
    private const double JoinAfter = 10;

    /// <summary>Länger zieht keine Spur (Sekunden).</summary>
    private const double TraceSeconds = 1.6;

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly ParticleRenderer _particles;
    private readonly List<Effect> _effects = [];
    private readonly List<Trace> _traces = [];

    private static BoxMesh? _streak;

    public GunRenderer(GameClient client, WorldRenderer renderer, ParticleRenderer particles)
    {
        _client = client;
        _renderer = renderer;
        _particles = particles;
    }

    /// <summary>Mündung und Pfanne der Waffe dieses Spielers, wie sie gerade zu sehen ist (Godot-Raum); null, wenn man sie nicht sieht.</summary>
    public Func<int, (Vector3 Muzzle, Vector3 Pan, ushort Gun)?>? PointsOf { get; set; }

    /// <summary>Mündungsfeuer leuchtet: wo (Godot-Raum) und wie hell; null, wenn gerade keines zu sehen ist.</summary>
    public (Vector3 At, int Level)? Light { get; private set; }

    /// <summary>Für den Probelauf: Rauchwolken und Spuren, die gerade zu sehen sind, und Einschläge seit dem Start.</summary>
    public (int Clouds, int Traces, int Hits) Shown => (_effects.FindAll(e => e.Cloud).Count, _traces.Count, _hits);

    private int _hits;

    /// <summary>Etwas, das kurz an einer Stelle der Welt steht.</summary>
    private sealed class Effect
    {
        public required Node3D Node { get; init; }
        public Vec3d At;
        public double Left, Whole;
        public bool Cloud, Fire;
        public int Level, Player = -1; // Player: sitzt an der Mündung dieses Spielers und geht mit ihr mit
    }

    private sealed class Trace
    {
        public required MeshInstance3D Node { get; init; }
        public Vec3d At, Velocity, Aside;
        public double Gravity, Age, Gone;
    }

    public override void _Ready() => _renderer.OriginShifted += Reposition;

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    private void Reposition()
    {
        foreach (var e in _effects) e.Node.Position = _renderer.ToLocal(e.At);
        foreach (var c in _casings) c.Node.Position = _renderer.ToLocal(c.At);
    }

    private Vec3d World(Vector3 local) => new(local.X + _renderer.Origin.X, local.Y + _renderer.Origin.Y, local.Z + _renderer.Origin.Z);

    private void Show(Node3D node, Vec3d at, double seconds, bool cloud = false, bool fire = false, int level = 0, int player = -1)
    {
        AddChild(node);
        node.Position = _renderer.ToLocal(at);
        _effects.Add(new Effect { Node = node, At = at, Left = seconds, Whole = seconds, Cloud = cloud, Fire = fire, Level = level, Player = player });
    }

    /// <summary>Das Pulver auf der Pfanne brennt ab.</summary>
    public void OnLit(int player)
    {
        if (PointsOf?.Invoke(player) is not { } p) return;
        var at = World(p.Pan);
        Show(FireRenderer.PanSmoke(Vector3.Zero), at, 1.6);
        Show(FireRenderer.MuzzleFlash(Vector3.Up, player == _client.PlayerId ? 0.075f : 0.13f), at, PanSeconds, fire: true, level: 6);
        _particles.OnPanLit(at);
    }

    /// <summary>
    /// So weit ist das eigene Auge am Zielfernrohr (0..1). Es holt auch das eigene Mündungsfeuer heran: Darin werden Feuer und Rauch kleiner gezeichnet,
    /// sonst wäre das Ziel bei jedem Schuss weg.
    /// </summary>
    public float ThroughScope { get; set; }

    private const float ScopeShrinks = 0.8f;

    public void OnShot(GunShotMsg shot)
    {
        var seen = PointsOf?.Invoke(shot.Player);
        var muzzle = seen is { } p ? World(p.Muzzle) : shot.From;
        var ahead = shot.Paths.Length > 0 ? Core.Items.Hunting.Direction(shot.Paths[0].Yaw, shot.Paths[0].Pitch) : new Vec3d(0, 0, -1);
        var way = new Vector3((float)ahead.X, (float)ahead.Y, (float)ahead.Z);
        float much = Mathf.Max(0.15f, shot.Smoke);
        bool own = shot.Player == _client.PlayerId;
        float small = own ? 1 - ScopeShrinks * ThroughScope : 1;
        float flash = (own ? 0.28f + 0.26f * much : 0.5f + 0.35f * much) * (shot.Muffled ? 0.32f : 1) * small;
        Show(FireRenderer.MuzzleFlash(way, flash), muzzle, FlashSeconds, fire: true, level: shot.Muffled ? 4 : 14, player: seen is null ? -1 : shot.Player);
        if (shot.Smoke > 0) Show(FireRenderer.GunSmoke(Vector3.Zero, way, shot.Smoke * small), muzzle + ahead * 0.1, FireRenderer.GunSmokeLife(shot.Smoke) + 0.4, cloud: true);
        if (!shot.Muffled) _particles.OnMuzzle(muzzle, ahead);
        foreach (var (yaw, pitch) in shot.Paths)
        {
            var dir = Core.Items.Hunting.Direction(yaw, pitch);
            _streak ??= new BoxMesh { Size = new Vector3(0.035f, 0.035f, 1), Material = Glow(new Color(1f, 0.86f, 0.55f)) };
            var node = new MeshInstance3D { Mesh = _streak, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
            AddChild(node);
            _traces.Add(new Trace { Node = node, At = shot.From, Velocity = dir * shot.Speed, Gravity = shot.Gravity, Aside = muzzle - shot.From });
        }
    }

    // ---------------- Leere Hülsen ----------------

    private sealed class Casing
    {
        public required MeshInstance3D Node { get; init; }
        public Vec3d At, Velocity;
        public Vector3 Spin;
        public double Age;
    }

    /// <summary>So lange fliegt eine Hülse; dann liegt sie als Gegenstand da (der Server lässt sie ebenso lange fliegen).</summary>
    private const double CasingSeconds = 0.52, CasingFall = 13;

    private readonly List<Casing> _casings = [];

    /// <summary>Für den Probelauf: Hülsen in der Luft.</summary>
    public int CasingsShown => _casings.Count;

    /// <summary>Aus der Waffe dieses Spielers kommen leere Hülsen: aus Trommel und Läufen fallen sie, sonst fliegen sie nach rechts weg.</summary>
    public void OnCases(int player, ushort item, int count)
    {
        if (PointsOf?.Invoke(player) is not { } p) return;
        var barrel = (p.Muzzle - p.Pan).Normalized();
        var right = barrel.Cross(Vector3.Up).Normalized();
        bool drops = Core.Items.GunItems.Of(p.Gun) is { KeepsCases: true };
        float size = player == _client.PlayerId ? 0.2f : 0.32f; // die eigene fliegt dicht am Auge vorbei
        for (int i = 0; i < count; i++)
        {
            var node = new MeshInstance3D { Mesh = ItemMeshes.Round(item), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Scale = Vector3.One * size };
            AddChild(node);
            node.Position = p.Pan;
            node.Rotation = new Vector3(GD.Randf() * 6, GD.Randf() * 6, 0);
            var v = drops ? -barrel * (0.5f + 0.5f * GD.Randf()) + new Vector3(GD.Randf() - 0.5f, -0.3f, GD.Randf() - 0.5f) * 0.5f
                : right * (2.1f + 0.7f * GD.Randf()) + Vector3.Up * (1.5f + 0.6f * GD.Randf()) - barrel * (0.2f + 0.4f * GD.Randf());
            var at = World(p.Pan);
            if (_renderer.LightAt(at.ToBlockPos()) is { } light) ItemMeshes.SetLight(node, light.Sky, light.Block);
            _casings.Add(new Casing { Node = node, At = at, Velocity = new Vec3d(v.X, v.Y, v.Z), Spin = new Vector3(GD.Randf() * 24 - 12, GD.Randf() * 10 - 5, GD.Randf() * 24 - 12) });
        }
    }

    private void FlyCasings(double delta)
    {
        for (int i = _casings.Count - 1; i >= 0; i--)
        {
            var c = _casings[i];
            c.Age += delta;
            if (c.Age >= CasingSeconds)
            {
                c.Node.QueueFree();
                _casings.RemoveAt(i);
                continue;
            }
            c.Velocity = c.Velocity with { Y = c.Velocity.Y - CasingFall * delta };
            var next = c.At + c.Velocity * delta;
            if (BlockRegistry.IsSolid(_client.World.GetBlock(next.ToBlockPos()))) (c.Velocity, c.Spin) = (c.Velocity * -0.25, c.Spin * 0.5f); // springt an Wand und Boden ab
            else c.At = next;
            c.Node.Position = _renderer.ToLocal(c.At);
            c.Node.Rotation += c.Spin * (float)delta;
        }
    }

    public void OnHits((Vec3d At, ushort Block)[] hits)
    {
        foreach (var (at, block) in hits)
        {
            _hits++;
            _particles.OnBulletHit(at, block);
            // die Spur, die dorthin gehört, ist hier zu Ende
            Trace? nearest = null;
            double best = 6;
            foreach (var t in _traces)
                if ((t.At - at).Length is var far && far < best) (nearest, best) = (t, far);
            if (nearest is not null) nearest.Age = TraceSeconds;
        }
    }

    public override void _Process(double delta)
    {
        Light = null;
        FlyCasings(delta);
        for (int i = _effects.Count - 1; i >= 0; i--)
        {
            var e = _effects[i];
            if (e.Fire)
            {
                if (e.Player >= 0 && PointsOf?.Invoke(e.Player) is { } now) e.Node.Position = now.Muzzle;
                FireRenderer.AgeFlash(e.Node, (float)Math.Clamp(1 - e.Left / e.Whole, 0, 1));
                Light = (e.Node.Position, e.Level);
            }
            // ein Feuerstoß ist auch nach einem langen Bild noch zu sehen: mindestens drei Bilder lang
            if ((e.Left -= e.Fire ? Math.Min(delta, e.Whole / 3) : delta) > 0) continue;
            e.Node.QueueFree();
            _effects.RemoveAt(i);
        }
        for (int i = _traces.Count - 1; i >= 0; i--)
        {
            var t = _traces[i];
            if (!Fly(t, delta))
            {
                t.Node.QueueFree();
                _traces.RemoveAt(i);
            }
        }
    }

    private bool Fly(Trace t, double delta)
    {
        t.Age += delta;
        if (t.Age >= TraceSeconds) return false;
        t.Velocity = t.Velocity with { Y = t.Velocity.Y - t.Gravity * delta };
        var step = t.Velocity * delta;
        double length = step.Length;
        if (length < 1e-4) return false;
        var from = t.At;
        if (VoxelRaycast.Cast(_client.World, t.At, step * (1 / length), length, Core.Content.Animals.PastureRules.StopsShots) is not null) return false;
        t.At += step;
        t.Gone += length;
        // kurz hinter der Mündung unsichtbar, sonst füllte sie das Bild
        t.Node.Visible = t.Gone > 1.2;
        Vector3 Point(Vec3d at, double gone) => _renderer.ToLocal(at + t.Aside * Math.Max(0, 1 - gone / JoinAfter));
        float tail = (float)Math.Min(1.4, length);
        var head = Point(t.At, t.Gone);
        var way = head - Point(from, t.Gone - length);
        if (way.LengthSquared() < 1e-8f) return true;
        way = way.Normalized();
        var up = MathF.Abs(way.Y) > 0.98f ? Vector3.Right : Vector3.Up;
        t.Node.Transform = new Transform3D(Basis.LookingAt(way, up) * Basis.FromScale(new Vector3(1, 1, tail)), head - way * tail / 2);
        return true;
    }

    private static StandardMaterial3D Glow(Color color) => new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = color, DisableReceiveShadows = true,
    };
}
