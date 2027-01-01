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
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Gartenschmuck, der sich regt: der Schatten der Sonnenuhr folgt der Stunde, das Windspiel schwingt und klingt im Wind, am Vogelbad kommen bei gutem Wetter Singvögel zum
/// Baden und fliegen auf, wenn man ihnen nahe kommt. Die Vögel sind nur ein Bild; gefangen oder gezählt wird hier nichts.
/// </summary>
public partial class TrinketRenderer : Node3D
{
    private const float SeenFrom = 48, Shy = 3.4f;

    private const string ShadeShader = """
        shader_type spatial;
        render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;
        uniform float deep = 0.0;
        void fragment() {
            float soft = smoothstep(0.0, 0.35, UV.x) * smoothstep(1.0, 0.65, UV.x) * smoothstep(1.0, 0.8, UV.y);
            ALBEDO = vec3(0.02, 0.02, 0.05);
            ALPHA = deep * soft;
        }
        """;

    private enum Visit { Away, Comes, Bathes, Leaves }

    private sealed class Piece
    {
        public required ushort Id;
        public required Node3D Root;
        public readonly List<MeshInstance3D> Parts = [];
        public ShaderMaterial? Shade;
        public (int Sky, int Block) Light = (-1, 0);
        public double LookedAt = double.NegativeInfinity;
        // Windspiel
        public double Swing, NextRing;
        // Vogelbad
        public Visit Visit = Visit.Away;
        public double Since, Until;
        public int Visits, Kind;
        public Vector3 Gone;
    }

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly Dictionary<BlockPos, Piece> _pieces = new();
    private readonly SpeckField _drops = new(SpeckField.Look.Drop);
    private double _time;

    public required Func<Vec3d> Viewer { get; init; }
    public float Daylight { get; set; } = 1;

    /// <summary>Ein Windspiel klingt: Klang, wo, wie laut, wie hoch.</summary>
    public event Action<Sound, Vec3d, float, float>? Rings;

    public TrinketRenderer(GameClient client, WorldRenderer renderer)
    {
        (_client, _renderer) = (client, renderer);
        AddChild(_drops);
    }

    /// <summary>Für den Probelauf.</summary>
    public int Count => _pieces.Count;
    public int RungTimes { get; private set; }
    public bool IsBathing(BlockPos pos) => _pieces.TryGetValue(pos, out var p) && p.Visit == Visit.Bathes;

    /// <summary>Für den Probelauf: Der nächste Vogel kommt jetzt.</summary>
    public void CallBird(BlockPos pos)
    {
        if (_pieces.TryGetValue(pos, out var p) && p.Visit == Visit.Away) p.Until = _time;
    }

    public override void _Ready() => _renderer.OriginShifted += Reposition;

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    public static bool Wants(ushort id) => LeisureIds.IsSundial(id) || LeisureIds.IsChime(id) || LeisureIds.IsBirdbath(id) && LeisureIds.BathState(id) == 1;

    public void OnChunkUnloaded(ChunkPos cp)
    {
        foreach (var pos in _pieces.Keys.Where(p => p.Chunk == cp).ToList()) Remove(pos);
    }

    public void Refresh(BlockPos pos)
    {
        ushort id = _client.World.GetBlock(pos);
        if (_pieces.TryGetValue(pos, out var had) && had.Id == id) return;
        if (had is not null) Remove(pos);
        if (!Wants(id)) return;
        var root = new Node3D { Position = _renderer.ToLocal(pos) };
        AddChild(root);
        var p = new Piece { Id = id, Root = root, Since = _time, Until = _time + 15 + 60 * Hashing.Unit(61, pos.X, pos.Y, pos.Z) };
        _pieces[pos] = p;
        if (LeisureIds.IsSundial(id))
        {
            p.Shade = new ShaderMaterial { Shader = new Shader { Code = ShadeShader }, RenderPriority = 1 };
            var node = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = SeenFrom, Mesh = new PlaneMesh { Size = Vector2.One, Material = p.Shade } };
            root.AddChild(node);
            p.Parts.Add(node);
        }
    }

    private void Remove(BlockPos pos)
    {
        if (_pieces.Remove(pos, out var p)) p.Root.QueueFree();
    }

    private void Reposition()
    {
        foreach (var (pos, p) in _pieces) p.Root.Position = _renderer.ToLocal(pos);
    }

    public override void _Process(double delta)
    {
        _time += delta;
        var eye = Viewer();
        _drops.Begin();
        foreach (var (pos, p) in _pieces)
        {
            float far = (float)(pos.Center - eye).Length;
            p.Root.Visible = far < SeenFrom;
            if (!p.Root.Visible) continue;
            if (_time - p.LookedAt >= 1.5)
            {
                p.LookedAt = _time + Hashing.Unit(3, pos.X, pos.Y, pos.Z) * 0.5;
                var light = LightSpots.Of(_client.World).At(pos.X, pos.Y, pos.Z);
                if (light != p.Light)
                {
                    p.Light = light;
                    Build(p);
                }
            }
            if (LeisureIds.IsSundial(p.Id)) Shade(p);
            else if (LeisureIds.IsChime(p.Id)) Swing(pos, p, delta);
            else Bird(pos, p, far);
        }
        _drops.End();
    }

    private void Build(Piece p)
    {
        if (LeisureIds.IsSundial(p.Id)) return;
        if (LeisureIds.IsChime(p.Id))
        {
            var parts = Models.ChimeParts((ChimeKind)(p.Id - LeisureIds.Chime));
            while (p.Parts.Count < parts.Count) AddPart(p, p.Root);
            for (int i = 0; i < parts.Count; i++)
            {
                p.Parts[i].Mesh = MeshOf(parts[i].Boxes, p.Light);
                p.Parts[i].Position = new Vector3(parts[i].X, Models.ChimeTop, parts[i].Z) / 16;
            }
            return;
        }
        if (p.Visit != Visit.Away) Dress(p);
    }

    /// <summary>Der Vogel dieses Besuchs: Rumpf, daran Kopf und Flügel.</summary>
    private static void Dress(Piece p)
    {
        if (p.Parts.Count == 0)
        {
            var body = AddPart(p, p.Root);
            for (int i = 0; i < 3; i++) AddPart(p, body);
        }
        var shapes = Models.BathBird(p.Kind);
        for (int i = 0; i < 4; i++) p.Parts[i].Mesh = MeshOf(shapes[i], p.Light);
        var (nx, ny, nz) = Models.BirdNeck;
        var (wx, wy, wz) = Models.BirdWing;
        p.Parts[1].Position = new Vector3(nx, ny, nz) / 16;
        p.Parts[2].Position = new Vector3(-wx, wy, wz) / 16;
        p.Parts[3].Position = new Vector3(wx, wy, wz) / 16;
    }

    private static MeshInstance3D AddPart(Piece p, Node3D on)
    {
        var node = new MeshInstance3D();
        on.AddChild(node);
        p.Parts.Add(node);
        return node;
    }

    private static ArrayMesh MeshOf(IReadOnlyList<ModelBox> boxes, (int Sky, int Block) light)
    {
        var m = new MeshData();
        Models.Emit(m, boxes, 0, 0, 0, light.Sky / 15f, light.Block / 15f);
        var mesh = new ArrayMesh();
        BlockMaterials.AddSurfaces(mesh, m);
        return mesh;
    }

    // ---------------- Sonnenuhr ----------------

    /// <summary>Der Schatten des Polstabs: mittags kurz nach Norden, morgens lang nach Westen, abends nach Osten.</summary>
    private void Shade(Piece p)
    {
        double hour = _client.Calendar.HourOfDay;
        float high = MathF.Sin((float)((hour - 6) / 12 * Math.PI)), sun = Math.Clamp(high * 4, 0, 1) * (1 - 0.95f * Math.Clamp(_client.Weather.Overcast, 0, 1)) * (p.Light.Sky / 15f);
        p.Parts[0].Visible = sun > 0.02f && p.Light.Sky >= 13;
        if (!p.Parts[0].Visible) return;
        p.Shade!.SetShaderParameter("deep", 0.62f * sun);
        float length = Math.Clamp(3.4f / MathF.Max(0.3f, high), 4.2f, 6.3f) / 16, turn = -(float)((hour - 12) * 15 * Math.PI / 180);
        var basis = new Basis(Vector3.Up, turn);
        p.Parts[0].Transform = new Transform3D(basis.Scaled(Vector3.One) * Basis.FromScale(new Vector3(0.05f, 1, length)), new Vector3(0.5f, (Models.DialTop + 0.16f) / 16, 0.5f) + basis * new Vector3(0, 0, -length / 2));
    }

    // ---------------- Windspiel ----------------

    /// <summary>Im Wind pendeln die Teile, jedes in seinem Takt; stößt der Klöppel an, klingt es. Unter Dach weht es kaum.</summary>
    private void Swing(BlockPos pos, Piece p, double delta)
    {
        if (p.Parts.Count == 0) return;
        var wind = _client.Wind;
        float open = p.Light.Sky >= 11 ? 1 : p.Light.Sky >= 6 ? 0.45f : 0.1f, force = (float)Math.Clamp(wind.Strength, 0, 1.5) * open;
        float gust = 0.55f + 0.45f * MathF.Sin((float)_time * 0.43f + pos.X) * MathF.Sin((float)_time * 0.71f + pos.Z);
        p.Swing += delta * (2.4 + 1.2 * force);
        var (wx, wz) = wind.Toward;
        float push = force * gust;
        for (int i = 0; i < p.Parts.Count; i++)
        {
            bool clapper = i == p.Parts.Count - 1;
            float rate = clapper ? 0.74f : 1 + 0.07f * i, a = (float)p.Swing * rate + i * 1.9f;
            float along = push * (clapper ? 0.2f : 0.09f) + (0.015f + push * (clapper ? 0.16f : 0.11f)) * MathF.Sin(a), across = (0.012f + push * 0.07f) * MathF.Sin(a * 0.83f + i);
            // nach der Windrichtung kippen: um die Achse quer dazu
            var axis = new Vector3((float)wz, 0, -(float)wx);
            p.Parts[i].Basis = new Basis(axis.Normalized(), -along) * new Basis(new Vector3((float)wx, 0, (float)wz).Normalized(), across) * new Basis(Vector3.Up, 0.25f * MathF.Sin(a * 0.31f));
        }
        if (_time < p.NextRing) return;
        bool first = p.NextRing == 0;
        int turn = (int)(_time * 10);
        p.NextRing = _time + (push < 0.06f ? 9 : Mathf.Lerp(5.5f, 0.7f, MathF.Min(1, push))) * (0.5 + Hashing.Unit(62, turn, pos.X, pos.Z));
        if (first || push < 0.06f) return;
        RungTimes++;
        Rings?.Invoke(GameServer.ChimeSound(p.Id), pos.Center, 0.35f + 0.5f * MathF.Min(1, push), 0.9f + 0.25f * (float)Hashing.Unit(63, turn, pos.X, pos.Z));
    }

    // ---------------- Vogelbad ----------------

    private void Bird(BlockPos pos, Piece p, float far)
    {
        double age = _time - p.Since;
        bool fair = Daylight > 0.45f && _client.Weather.Precipitation <= 0 && p.Light.Sky >= 10;
        switch (p.Visit)
        {
            case Visit.Away:
                foreach (var part in p.Parts) part.Visible = false;
                if (_time < p.Until) return;
                if (!fair || far < Shy * 1.6f)
                {
                    p.Until = _time + 8;
                    return;
                }
                p.Visits++;
                p.Kind = (int)(Hashing.Unit(64, pos.X, pos.Z, p.Visits) * 3) % 3;
                float from = (float)Hashing.Unit(65, pos.X, pos.Z, p.Visits) * MathF.Tau;
                p.Gone = new Vector3(MathF.Cos(from) * 13, 6.5f, MathF.Sin(from) * 13);
                (p.Visit, p.Since) = (Visit.Comes, _time);
                Dress(p);
                foreach (var part in p.Parts) part.Visible = true;
                return;
            case Visit.Comes:
            {
                float share = Math.Clamp((float)age / 2.2f, 0, 1);
                Fly(p, p.Gone, Perch(pos, p, 0), 1 - (1 - share) * (1 - share), share > 0.86f ? 0.3f : 1);
                if (far < Shy * 0.8f) Flee(pos, p);
                else if (share >= 1) (p.Visit, p.Since, p.Until) = (Visit.Bathes, _time, _time + 14 + 16 * Hashing.Unit(66, pos.X, pos.Z, p.Visits));
                return;
            }
            case Visit.Bathes:
                Bathe(pos, p, (float)age);
                if (far < Shy || !fair || _time > p.Until) Flee(pos, p);
                return;
            default:
            {
                float share = Math.Clamp((float)age / 2, 0, 1);
                Fly(p, Perch(pos, p, 0), p.Gone, share * share * 0.6f + share * 0.4f, 1);
                if (share >= 1) (p.Visit, p.Until) = (Visit.Away, _time + 25 + 70 * Hashing.Unit(67, pos.X, pos.Z, p.Visits));
                return;
            }
        }
    }

    /// <summary>Er fliegt fort, vom Spieler weg.</summary>
    private void Flee(BlockPos pos, Piece p)
    {
        var away = pos.Center - Viewer();
        float turn = (float)Math.Atan2(away.Z, away.X) + ((float)Hashing.Unit(68, pos.X, pos.Z, p.Visits) - 0.5f) * 1.2f;
        p.Gone = new Vector3(MathF.Cos(turn) * 14, 7.5f, MathF.Sin(turn) * 14);
        (p.Visit, p.Since) = (Visit.Leaves, _time);
    }

    /// <summary>Sitzplatz am Rand der Schale (Blöcke, gegen die Ecke).</summary>
    private static Vector3 Perch(BlockPos pos, Piece p, float inward)
    {
        float a = (float)Hashing.Unit(69, pos.X, pos.Z, p.Visits) * MathF.Tau;
        return new Vector3(0.5f + MathF.Cos(a) * 0.4f * (1 - inward), (Mathf.Lerp(13.1f, 11.4f, inward)) / 16, 0.5f + MathF.Sin(a) * 0.4f * (1 - inward));
    }

    private void Fly(Piece p, Vector3 from, Vector3 to, float share, float flap)
    {
        var way = to - from;
        var at = from + way * share;
        at.Y = Mathf.Lerp(from.Y, to.Y, share) + MathF.Sin((float)_time * 9) * 0.06f * MathF.Min(1, (to - at).Length()) + 0.3f * MathF.Sin(share * MathF.PI);
        float beat = MathF.Sin((float)_time * 46) * 1.1f * flap;
        Pose(p, at, MathF.Atan2(way.X, way.Z), -0.25f, 0, 0, 1.25f + beat);
    }

    private static void Pose(Piece p, Vector3 at, float yaw, float pitch, float nod, float look, float wing)
    {
        p.Parts[0].Transform = new Transform3D(Basis.FromEuler(new Vector3(pitch, yaw, 0)), at);
        p.Parts[1].Rotation = new Vector3(nod, look, 0);
        p.Parts[2].Rotation = new Vector3(0, 0, -wing);
        p.Parts[3].Rotation = new Vector3(0, 0, wing);
    }

    /// <summary>Sitzt am Rand und sieht sich um, trinkt, hüpft hinein, planscht, schüttelt sich und fängt von vorn an.</summary>
    private void Bathe(BlockPos pos, Piece p, float age)
    {
        float t = age % 11;
        float inward = t < 3.2f ? 0 : t < 3.6f ? (t - 3.2f) / 0.4f : t < 8 ? 1 : t < 8.4f ? 1 - (t - 8) / 0.4f : 0;
        var at = Perch(pos, p, inward);
        if (inward is > 0 and < 1) at.Y += MathF.Sin(inward * MathF.PI) * 0.12f;
        var mid = new Vector3(0.5f, at.Y, 0.5f) - Perch(pos, p, 0) with { Y = at.Y };
        float yaw = MathF.Atan2(mid.X, mid.Z), look = MathF.Round(MathF.Sin(age * 1.9f) * 1.6f) * 0.55f, nod = 0, wing = 0.06f, pitch = 0;
        if (t is > 1.6f and < 2.9f) (nod, pitch, look) = (MathF.Sin((t - 1.6f) / 1.3f * MathF.PI) * 0.9f, MathF.Sin((t - 1.6f) / 1.3f * MathF.PI) * 0.5f, 0); // trinkt
        bool splash = t is > 4 and < 7.6f && (age * 0.9f % 1) < 0.62f;
        if (splash)
        {
            wing = 0.5f + 0.5f * MathF.Sin(age * 42);
            pitch = 0.3f + 0.16f * MathF.Sin(age * 21);
            nod = 0.5f;
            look = 0;
            float light = SpeckField.Lit(p.Light, Daylight);
            var root = p.Root.Position + at + Vector3.Up * 0.05f;
            for (int i = 0; i < 26; i++)
            {
                const float life = 0.42f;
                double phase = _time / life + i / 26.0;
                int turn = (int)Math.Floor(phase);
                float s = (float)(phase - turn) * life, a = (float)Hashing.Unit(70, i, turn, pos.X) * MathF.Tau, go = 0.35f + 0.7f * (float)Hashing.Unit(71, i, turn, pos.Z), up = 1.5f;
                var v = new Vector3(MathF.Cos(a) * go, up - 9 * s, MathF.Sin(a) * go);
                _drops.Add(root + new Vector3(v.X * s, up * s - 4.5f * s * s, v.Z * s), v, 0.012f, 0.024f, new Color(0.76f * light, 0.89f * light, 0.98f * light, 0.85f * (1 - s / life)));
            }
        }
        else if (t is > 8.7f and < 9.6f) (wing, look, pitch) = (0.35f + 0.3f * MathF.Sin(age * 60), MathF.Sin(age * 50) * 0.35f, -0.1f); // schüttelt sich
        Pose(p, at, yaw, pitch, nod, look, wing);
    }
}
