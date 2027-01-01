using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using S = Selfcraft.Core.Content.LeisureShapes;

namespace Selfcraft.Game.World;

/// <summary>
/// Das Wasser der Springbrunnen und Vogelbäder: bewegte Flächen in Becken und Schalen, der Schleier über den Schalenrand, der Strahl der Speier, die drei Bilder der
/// Düsen, dazu Tropfen und Spritzer, wo es auftrifft. Stein, Metall und Eis gehören zum festen Modell.
/// </summary>
public partial class FountainRenderer : Node3D
{
    private const float SeenFrom = 72, DropsFrom = 30, Fall = 9;

    /// <summary>Wasserfläche: kleine Wellen laufen übereinander, wo es läuft stärker; flacher Blick spiegelt den Himmel.</summary>
    private const string PoolShader = """
        shader_type spatial;
        render_mode unshaded, blend_mix, depth_draw_never, cull_back, shadows_disabled;
        uniform float daylight = 1.0;
        uniform vec3 sky : source_color = vec3(0.62, 0.76, 0.88);
        varying vec3 at;
        float bright(float l) { return 0.025 + 0.975 * pow(clamp(l, 0.0, 1.0), 1.35); }
        void vertex() { at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
        float wave(vec2 p, float t) {
            return sin(p.x * 11.0 + t * 1.9) * 0.5 + sin(p.y * 13.0 - t * 2.3) * 0.5 + sin((p.x + p.y) * 8.0 + t * 1.3) * 0.6 + sin((p.x - p.y) * 17.0 - t * 3.1) * 0.35;
        }
        void fragment() {
            float stir = mix(0.25, 1.0, COLOR.b);
            vec2 e = vec2(0.03, 0.0);
            float h = wave(at.xz, TIME), hx = wave(at.xz + e.xy, TIME), hz = wave(at.xz + e.yx, TIME);
            vec3 n = normalize(vec3((h - hx) * 0.55 * stir, 1.0, (h - hz) * 0.55 * stir));
            vec3 eye = normalize(CAMERA_POSITION_WORLD - at);
            float rim = pow(1.0 - clamp(dot(n, eye), 0.0, 1.0), 3.0);
            float spark = pow(clamp(dot(reflect(-eye, n), normalize(vec3(0.35, 0.8, 0.3))), 0.0, 1.0), 60.0);
            vec3 light = max(vec3(bright(COLOR.r * daylight)), vec3(1.2, 0.72, 0.32) * (0.025 + 0.975 * pow(COLOR.g, 2.5)));
            vec3 c = mix(vec3(0.10, 0.27, 0.33), sky, clamp(rim * 0.85 + 0.08, 0.0, 1.0)) + vec3(0.05, 0.08, 0.09) * h * stir + vec3(0.8) * spark * COLOR.r * daylight;
            ALBEDO = c * light;
            ALPHA = clamp(0.5 + rim * 0.4 + spark, 0.0, 0.95);
        }
        """;

    /// <summary>Fallendes und steigendes Wasser: Strähnen laufen längs UV.y mit, am Ende zerreißt die Haut.</summary>
    private const string SheetShader = """
        shader_type spatial;
        render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;
        uniform float daylight = 1.0;
        float bright(float l) { return 0.025 + 0.975 * pow(clamp(l, 0.0, 1.0), 1.35); }
        float hash(vec2 p) { return fract(sin(dot(p, vec2(41.3, 289.1))) * 43758.5); }
        float noise(vec2 p) {
            vec2 i = floor(p), f = fract(p);
            f = f * f * (3.0 - 2.0 * f);
            return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
        }
        void fragment() {
            float run = UV.y * 2.2 - TIME * 3.4;
            float a = noise(vec2(UV.x, run)), b = noise(vec2(UV.x * 2.7 + 9.0, run * 1.9));
            float streak = a * 0.65 + b * 0.35;
            float torn = COLOR.b; // 0 geschlossen, 1 zerrissen
            float body = smoothstep(torn * 0.62, torn * 0.62 + 0.3, streak + 0.12);
            vec3 light = max(vec3(bright(COLOR.r * daylight)), vec3(1.2, 0.72, 0.32) * (0.025 + 0.975 * pow(COLOR.g, 2.5)));
            ALBEDO = mix(vec3(0.30, 0.50, 0.58), vec3(0.93, 0.97, 1.0), smoothstep(0.45, 0.85, streak)) * light;
            ALPHA = body * mix(0.34, 0.78, streak) * COLOR.a;
        }
        """;

    private sealed class Piece
    {
        public required ushort Id;
        public required MeshInstance3D Node;
        public (int Sky, int Block) Light = (-1, 0);
        public double LookedAt = double.NegativeInfinity;
        public string Key = "";
        /// <summary>Höhe (Blöcke, von der Unterkante dieses Blocks), auf die Wasser in den 3 × 3 Feldern ringsum fällt, und ob dort Wasser steht.</summary>
        public readonly (float Y, bool Wet)[] Lands = new (float, bool)[9];
    }

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly Dictionary<BlockPos, Piece> _pieces = new();
    private readonly ShaderMaterial _pool = new() { Shader = new Shader { Code = PoolShader } }, _sheet = new() { Shader = new Shader { Code = SheetShader }, RenderPriority = 1 };
    private readonly SpeckField _drops = new(SpeckField.Look.Drop);
    private double _time;

    public required Func<Vec3d> Viewer { get; init; }

    public float Daylight { get; set; } = 1;

    public FountainRenderer(GameClient client, WorldRenderer renderer)
    {
        (_client, _renderer) = (client, renderer);
        AddChild(_drops);
    }

    /// <summary>Für den Probelauf.</summary>
    public int Count => _pieces.Count;
    public int Drops => _drops.Count;

    /// <summary>Wo es plätschert, für den Klang.</summary>
    public IEnumerable<BlockPos> Running => _pieces.Where(p => LeisureIds.IsFountain(p.Value.Id) && !LeisureIds.IsColumn(p.Value.Id) && !LeisureIds.IsBasin(p.Value.Id)).Select(p => p.Key)
        .Where(p => LeisureIds.StateOf(_pieces[p].Id) == FountainState.Running);

    public override void _Ready() => _renderer.OriginShifted += Reposition;

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    /// <summary>Ist hier flüssiges Wasser zu zeichnen?</summary>
    public static bool Wants(ushort id) => LeisureIds.IsBirdbath(id) ? LeisureIds.BathState(id) == 1
        : LeisureIds.IsFountain(id) && LeisureIds.StateOf(id) is var s && (s == FountainState.Running || s == FountainState.Filled && !LeisureIds.IsSpout(id));

    public void OnChunkUnloaded(ChunkPos cp)
    {
        foreach (var pos in _pieces.Keys.Where(p => p.Chunk == cp).ToList()) Remove(pos);
    }

    public void Refresh(BlockPos pos)
    {
        ushort id = _client.World.GetBlock(pos);
        if (!Wants(id))
        {
            if (_pieces.ContainsKey(pos)) Remove(pos);
        }
        else if (_pieces.TryGetValue(pos, out var had))
        {
            had.Id = id;
            had.LookedAt = double.NegativeInfinity;
        }
        else
        {
            var node = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = SeenFrom, Position = _renderer.ToLocal(pos) };
            AddChild(node);
            _pieces[pos] = new Piece { Id = id, Node = node };
        }
        for (int x = -1; x <= 1; x++) // Nachbarn sehen nach ihrem Rand
        for (int z = -1; z <= 1; z++)
            if (_pieces.TryGetValue(pos.Offset(x, 0, z), out var next)) next.LookedAt = double.NegativeInfinity;
    }

    private void Remove(BlockPos pos)
    {
        if (_pieces.Remove(pos, out var p)) p.Node.QueueFree();
    }

    private void Reposition()
    {
        foreach (var (pos, p) in _pieces) p.Node.Position = _renderer.ToLocal(pos);
    }

    public override void _Process(double delta)
    {
        _time += delta;
        _pool.SetShaderParameter("daylight", Daylight);
        _sheet.SetShaderParameter("daylight", Daylight);
        var eye = Viewer();
        _drops.Begin();
        foreach (var (pos, p) in _pieces)
        {
            if (_time - p.LookedAt >= 1.5) Look(pos, p);
            if (LeisureIds.IsFountain(p.Id) && LeisureIds.StateOf(p.Id) == FountainState.Running && (pos.Center - eye).Length < DropsFrom) Spray(pos, p);
        }
        _drops.End();
    }

    // ---------------- Flächen und Strahlen ----------------

    private void Look(BlockPos pos, Piece p)
    {
        p.LookedAt = _time + Hashing.Unit(3, pos.X, pos.Y, pos.Z) * 0.5;
        var world = _client.World;
        var light = LightSpots.Of(world).At(pos.X, pos.Y, pos.Z);
        bool runs = LeisureIds.IsFountain(p.Id) && LeisureIds.StateOf(p.Id) == FountainState.Running;
        bool lands = runs && (LeisureIds.IsBowl(p.Id) || LeisureIds.IsSpout(p.Id) || LeisureIds.IsNozzle(p.Id));
        if (lands)
            for (int i = 0; i < 9; i++) p.Lands[i] = LandAt(pos, i % 3 - 1, i / 3 - 1);
        if (runs && LeisureIds.IsBowl(p.Id)) // steht ihre Säule in einer breiteren Schale, fällt es dort hinein
        {
            int d = 1;
            while (d < 6 && LeisureIds.IsColumn(world.GetBlock(pos.X, pos.Y - d, pos.Z))) d++;
            if (d > 1 && LeisureIds.IsBowl(world.GetBlock(pos.X, pos.Y - d, pos.Z))) Array.Fill(p.Lands, (-d + S.BowlWater / 16, true));
        }
        int mask = LeisureIds.Joins(p.Id) ? S.Mask(p.Id, (x, y, z) => world.GetBlock(pos.X + x, pos.Y + y, pos.Z + z)) : 0;
        string key = $"{p.Id} {mask} {light} {(lands ? string.Join(' ', p.Lands) : "")}";
        if (key == p.Key) return;
        (p.Key, p.Light) = (key, light);

        var mesh = new ArrayMesh();
        var flat = new Sheet(light);
        float stir = runs ? 1 : 0;
        if (LeisureIds.IsBirdbath(p.Id)) flat.Disc(S.BathRadius + 0.9f, S.BathWater, 0.15f);
        else if (LeisureIds.IsBowl(p.Id)) flat.Disc(S.BowlReach(mask) - 0.4f, S.BowlWater + (runs ? 0.75f : 0), stir, (mask & S.Up) != 0 ? 2.4f : runs ? 2 : 0);
        else if ((mask & S.InPool) != 0)
        {
            float x0 = (mask & S.West) != 0 ? 0 : 1, x1 = (mask & S.East) != 0 ? 16 : 15, z0 = (mask & S.North) != 0 ? 0 : 1, z1 = (mask & S.South) != 0 ? 16 : 15;
            flat.Plane(x0, z0, x1, z1, S.BasinWater, stir);
        }
        flat.Into(mesh, _pool);

        if (runs)
        {
            var sheet = new Sheet(light);
            if (LeisureIds.IsBowl(p.Id))
            {
                // über acht Schnauzen: erst nach außen gewölbt, dann senkrecht, und jede Strähne zieht sich im Fallen zusammen
                float r = S.BowlReach(mask);
                float low = MathF.Max(-5.5f, p.Lands.Average(l => l.Y));
                var line = new List<(float R, float Y)> { (r - 1.4f, 9.78f), (r + 0.3f, 9.95f), (r + 1.9f, 9.8f) };
                for (int i = 1; i <= 8; i++)
                {
                    float t = i / 8f * MathF.Sqrt(2 * (9.8f / 16 - low) / Fall);
                    line.Add((r + 1.9f + t * 5.5f, 9.8f - Fall * t * t / 2 * 16));
                }
                sheet.Lips(line, 8, 2.1f, 0.1f, 0.95f);
                if ((mask & S.Up) == 0) sheet.Turned([(0, 12.6f), (0.9f, 12.4f), (1.9f, 11.5f), (2.7f, 11.3f), (2.9f, 9.6f)], 12, 8, 0, 0.3f, 0.9f); // quillt aus dem Zapfen
            }
            else if (LeisureIds.IsSpout(p.Id))
            {
                var (at, v, end) = SpoutJet(p);
                sheet.Tube(Enumerable.Range(0, 11).Select(i => i / 10f * end).Select(t => (at + v * t + Vector3.Down * (Fall * t * t / 2), 0.045f + 0.02f * t / end)).ToList(), 7, 5, 0.1f, 0.75f);
            }
            else if (LeisureIds.IsNozzle(p.Id))
                foreach (var jet in Jets(p))
                    if (jet.Bell) sheet.Turned([.. Enumerable.Range(0, 13).Select(i => i / 12f * jet.Time).Select(t => (3f + jet.Out * t * 16, (jet.At.Y + jet.Up * t - Fall * t * t / 2) * 16))], 32, 22, 0.12f, 0.9f, 0.9f);
                    else
                    {
                        var side = new Vector3(MathF.Cos(jet.Turn), 0, MathF.Sin(jet.Turn)) * jet.Out;
                        // der hohe Strahl ist nur steigend geschlossen, oben zerfällt er
                        float span = jet.Out < 0.05f ? jet.Up / Fall : jet.Time;
                        sheet.Tube([.. Enumerable.Range(0, 13).Select(i => i / 12f * span).Select(t => (jet.At + side * t + Vector3.Up * (jet.Up * t - Fall * t * t / 2), jet.Wide * (jet.Out < 0.05f ? 1.05f - 0.75f * MathF.Pow(t / span, 3) : 1 + 0.7f * t / span)))], 6, 4, 0.1f, 1);
                    }
            sheet.Into(mesh, _sheet);
        }
        p.Node.Mesh = mesh;
    }

    /// <summary>Worauf Wasser fällt, das hier im Nachbarfeld herunterkommt: Becken, Schale oder Boden, bis sechs Blöcke tief.</summary>
    private (float Y, bool Wet) LandAt(BlockPos pos, int dx, int dz)
    {
        for (int d = 0; d <= 6; d++)
        {
            ushort id = _client.World.GetBlock(pos.X + dx, pos.Y - d, pos.Z + dz);
            if (d == 0 && dx == 0 && dz == 0) continue; // das Stück selbst
            if (LeisureIds.IsBasin(id) || (LeisureIds.IsColumn(id) || LeisureIds.IsNozzle(id)) && PoolAround(pos.X + dx, pos.Y - d, pos.Z + dz)) return (-d + S.BasinWater / 16, true);
            if (LeisureIds.IsBowl(id)) return (-d + S.BowlWater / 16, true);
            if (BlockRegistry.IsLiquid(id)) return (-d + 0.88f, true);
            if (BlockRegistry.IsSolid(id)) return (-d + 1, false);
        }
        return (-6, false);
    }

    private bool PoolAround(int x, int y, int z)
    {
        var w = _client.World;
        return LeisureIds.IsBasin(w.GetBlock(x + 1, y, z)) || LeisureIds.IsBasin(w.GetBlock(x - 1, y, z)) || LeisureIds.IsBasin(w.GetBlock(x, y, z + 1)) || LeisureIds.IsBasin(w.GetBlock(x, y, z - 1));
    }

    private static (float Y, bool Wet) Land(Piece p, Vector3 at) =>
        p.Lands[Math.Clamp((int)MathF.Floor(at.X) + 1, 0, 2) + Math.Clamp((int)MathF.Floor(at.Z) + 1, 0, 2) * 3];

    /// <summary>Der Strahl eines Speiers im Block: Mündung, Tempo, Flugzeit.</summary>
    private static (Vector3 At, Vector3 V, float Time) SpoutJet(Piece p)
    {
        var (dx, dz) = Facings.Dir(LeisureIds.Facing(p.Id) + 2);
        var way = new Vector3(dx, 0, dz);
        var at = new Vector3(0.5f, (S.SpoutHeight - 1.2f) / 16, 0.5f) + way * (S.SpoutOut / 16 - 0.5f);
        float foot = Land(p, at + way * 0.5f).Y, push = 0.95f;
        if (p.Lands[4] is { Wet: true } under) // hängt er über dem Trog, plätschert er sanft hinein statt darüber hinweg
            push = MathF.Min(push, 0.2f / ((0.25f + MathF.Sqrt(0.0625f + 2 * Fall * MathF.Max(0.01f, at.Y - under.Y))) / Fall));
        var v = way * push + Vector3.Up * 0.25f;
        float time = 0.3f;
        for (int i = 0; i < 3; i++) // die Höhe hängt vom Feld ab, in dem er landet
        {
            time = (v.Y + MathF.Sqrt(MathF.Max(0.01f, v.Y * v.Y + 2 * Fall * (at.Y - foot)))) / Fall;
            foot = Land(p, at + way * (push * time)).Y;
        }
        return (at, v, time);
    }

    private readonly record struct Jet(Vector3 At, float Turn, float Out, float Up, float Time, float Wide, bool Bell);

    /// <summary>Was aus einer Düse kommt; die Glocke ist ein einziger Umlauf.</summary>
    private static IEnumerable<Jet> Jets(Piece p)
    {
        var mid = new Vector3(0.5f, S.NozzleHeight / 16, 0.5f);
        float Time(float up, float y, float foot) => (up + MathF.Sqrt(MathF.Max(0.01f, up * up + 2 * Fall * (y - foot)))) / Fall;
        switch (LeisureIds.JetOf(p.Id))
        {
            case JetShape.Spear:
                yield return new(mid, 0, 0.001f, 6.1f, Time(6.1f, mid.Y, p.Lands[4].Y), 0.055f, false);
                break;
            case JetShape.Crown:
                for (int i = 0; i < 8; i++)
                {
                    float turn = i * MathF.PI / 4;
                    var at = new Vector3(0.5f + MathF.Cos(turn) * 0.21f, mid.Y, 0.5f + MathF.Sin(turn) * 0.21f);
                    float far = Time(3.9f, at.Y, Land(p, at + new Vector3(MathF.Cos(turn), 0, MathF.Sin(turn)) * 0.8f).Y);
                    yield return new(at, turn, 0.92f, 3.9f, far, 0.026f, false);
                }
                break;
            default:
                yield return new(mid with { Y = 8.1f / 16 }, 0, 1.5f, 1.55f, Time(1.55f, 8.1f / 16, p.Lands.Average(l => l.Y)), 0, true);
                break;
        }
    }

    // ---------------- Tropfen ----------------

    private void Spray(BlockPos pos, Piece p)
    {
        float light = SpeckField.Lit(p.Light, Daylight);
        var root = _renderer.ToLocal(pos);
        int seed = pos.X * 73 + pos.Z * 31 + pos.Y * 7;
        if (LeisureIds.IsBowl(p.Id))
        {
            // der Vorhang löst sich in Tropfen auf und spritzt unten auf
            float far = (S.BowlReach(LeisureIds.IsColumn(_client.World.GetBlock(pos.Offset(0, 1, 0))) ? S.Up : 0) + 1.9f) / 16;
            for (int i = 0; i < 40; i++)
            {
                float lip = i % 8 * MathF.PI / 4;
                Dripping(p, root, i, seed, light, (turn, r) =>
                {
                    float a = lip + MathF.Cos(turn) * 0.1f * r;
                    return (new Vector3(0.5f + MathF.Cos(a) * far, 0.6f, 0.5f + MathF.Sin(a) * far), new Vector3(MathF.Cos(a) * 0.34f, 0, MathF.Sin(a) * 0.34f));
                }, 0.2f);
            }
            return;
        }
        if (LeisureIds.IsSpout(p.Id))
        {
            var (at, v, _) = SpoutJet(p);
            for (int i = 0; i < 16; i++) Dripping(p, root, i, seed, light, (turn, r) => (at, v + new Vector3(MathF.Cos(turn), MathF.Sin(turn) * 0.5f, MathF.Sin(turn)) * 0.12f * r), 0.35f);
            return;
        }
        if (!LeisureIds.IsNozzle(p.Id)) return;
        var jets = Jets(p).ToArray();
        bool spear = LeisureIds.JetOf(p.Id) == JetShape.Spear;
        int count = spear ? 90 : jets[0].Bell ? 40 : 56;
        for (int i = 0; i < count; i++)
        {
            var jet = jets[i % jets.Length];
            Dripping(p, root, i, seed, light, (turn, r) =>
            {
                if (jet.Bell) return (new Vector3(0.5f + MathF.Cos(turn) * 0.19f, jet.At.Y, 0.5f + MathF.Sin(turn) * 0.19f), new Vector3(MathF.Cos(turn) * jet.Out, jet.Up, MathF.Sin(turn) * jet.Out));
                // der Speer fächert oben auf
                float wide = spear ? 0.16f + 0.42f * r : 0.06f * r;
                var side = new Vector3(MathF.Cos(jet.Turn), 0, MathF.Sin(jet.Turn)) * (spear ? 0 : jet.Out);
                return (jet.At, side + new Vector3(MathF.Cos(turn) * wide, jet.Up * (spear ? 0.86f + 0.14f * r : 0.98f + 0.04f * r), MathF.Sin(turn) * wide));
            }, spear ? 0.25f : 0.3f);
        }
    }

    /// <summary>Ein Tropfen: fliegt von seiner Mündung, landet und spritzt auf; dann beginnt er von vorn, jedes Mal etwas anders.</summary>
    private void Dripping(Piece p, Vector3 root, int i, int seed, float light, Func<float, float, (Vector3 At, Vector3 V)> start, float splashes)
    {
        const float life = 1.75f;
        double phase = _time / life + Hashing.Unit(21, seed, i, 0);
        int turn = (int)Math.Floor(phase);
        float age = (float)(phase - turn) * life, a = (float)Hashing.Unit(22, seed + i, turn, 0) * MathF.Tau, r = (float)Hashing.Unit(23, seed + i, turn, 0), size = (float)Hashing.Unit(24, seed + i, turn, 0);
        var (at, v) = start(a, r);
        float foot = Land(p, at + v * 0.5f).Y, flight = (v.Y + MathF.Sqrt(MathF.Max(0.01f, v.Y * v.Y + 2 * Fall * (at.Y - foot)))) / Fall;
        foot = Land(p, at + v * flight).Y;
        flight = (v.Y + MathF.Sqrt(MathF.Max(0.01f, v.Y * v.Y + 2 * Fall * (at.Y - foot)))) / Fall;
        if (age <= flight)
        {
            var here = at + v * age + Vector3.Down * (Fall * age * age / 2);
            _drops.Add(root + here, v + Vector3.Down * (Fall * age), 0.008f + 0.010f * size, 0.014f + 0.032f * MathF.Min(1, age * 2), Water(light, 0.7f));
            return;
        }
        float s = age - flight;
        if (s > splashes) return;
        var spot = at + v * flight;
        spot.Y = foot + 0.01f;
        for (int k = 0; k < 2; k++)
        {
            float b = a * 3 + k * 2.6f, go = 0.35f + 0.4f * r, up = 0.9f + 0.7f * size;
            var w = new Vector3(MathF.Cos(b) * go, up - Fall * s, MathF.Sin(b) * go);
            _drops.Add(root + spot + new Vector3(w.X * s, up * s - Fall * s * s / 2, w.Z * s), w, 0.014f, 0.02f, Water(light, 0.7f * (1 - s / splashes)));
        }
    }

    private static Color Water(float light, float alpha) => new(0.76f * light, 0.89f * light, 0.98f * light, alpha);

    // ---------------- Netze ----------------

    /// <summary>Sammelt Dreiecke: Farbe R und G tragen Himmels- und Blocklicht, B wie bewegt oder zerrissen, A wie dicht. Maße in Pixeln, außer bei <see cref="Tube"/>.</summary>
    private sealed class Sheet((int Sky, int Block) light)
    {
        private readonly List<Vector3> _points = [];
        private readonly List<Color> _colors = [];
        private readonly List<Vector2> _uv = [];
        private readonly List<int> _index = [];

        private int Point(Vector3 at, float b, float alpha, Vector2 uv)
        {
            _points.Add(at);
            _colors.Add(new Color(light.Sky / 15f, light.Block / 15f, b, alpha));
            _uv.Add(uv);
            return _points.Count - 1;
        }

        public void Plane(float x0, float z0, float x1, float z1, float y, float stir)
        {
            int a = Point(new Vector3(x0, y, z0) / 16, stir, 1, Vector2.Zero), b = Point(new Vector3(x1, y, z0) / 16, stir, 1, Vector2.Zero),
                c = Point(new Vector3(x1, y, z1) / 16, stir, 1, Vector2.Zero), d = Point(new Vector3(x0, y, z1) / 16, stir, 1, Vector2.Zero);
            _index.AddRange([a, b, c, a, c, d]);
        }

        /// <summary>Runde Fläche um die Blockmitte; <paramref name="hole"/>: in der Mitte steht etwas.</summary>
        public void Disc(float r, float y, float stir, float hole = 0)
        {
            const int n = 24;
            for (int i = 0; i < n; i++)
            {
                float a0 = i * MathF.Tau / n, a1 = (i + 1) * MathF.Tau / n;
                Vector3 At(float a, float far) => new Vector3(8 + MathF.Cos(a) * far, y, 8 + MathF.Sin(a) * far) / 16;
                int a = Point(At(a0, hole), stir, 1, Vector2.Zero), b = Point(At(a0, r), stir, 1, Vector2.Zero), c = Point(At(a1, r), stir, 1, Vector2.Zero), d = Point(At(a1, hole), stir, 1, Vector2.Zero);
                _index.AddRange([a, b, c, a, c, d]);
            }
        }

        /// <summary>Haut, die um die Blockmitte läuft: <paramref name="line"/> von oben nach unten (Halbmesser, Höhe), zerreißt von <paramref name="torn0"/> bis <paramref name="torn1"/>.</summary>
        public void Turned(List<(float R, float Y)> line, int around, float strands, float torn0, float torn1, float alpha)
        {
            float run = 0;
            int first = _points.Count;
            for (int k = 0; k < line.Count; k++)
            {
                if (k > 0) run += MathF.Sqrt(MathF.Pow(line[k].R - line[k - 1].R, 2) + MathF.Pow(line[k].Y - line[k - 1].Y, 2)) / 16;
                float share = k / (float)(line.Count - 1);
                for (int i = 0; i <= around; i++)
                {
                    float a = i * MathF.Tau / around;
                    Point(new Vector3(8 + MathF.Cos(a) * line[k].R, line[k].Y, 8 + MathF.Sin(a) * line[k].R) / 16, Mathf.Lerp(torn0, torn1, share * share), alpha, new Vector2(i / (float)around * strands, run));
                }
            }
            Weave(first, line.Count, around + 1);
        }

        /// <summary>Einzelne Strähnen ringsum, <paramref name="wide"/> Pixel breit, nach außen gewölbt und an den Seiten dünner.</summary>
        public void Lips(List<(float R, float Y)> line, int count, float wide, float torn0, float torn1)
        {
            const int cells = 6;
            for (int n = 0; n < count; n++)
            {
                float mid = n * MathF.Tau / count, run = n * 0.7f;
                var (ahead, side) = (new Vector3(MathF.Cos(mid), 0, MathF.Sin(mid)), new Vector3(-MathF.Sin(mid), 0, MathF.Cos(mid)));
                int first = _points.Count;
                for (int k = 0; k < line.Count; k++)
                {
                    if (k > 0) run += MathF.Sqrt(MathF.Pow(line[k].R - line[k - 1].R, 2) + MathF.Pow(line[k].Y - line[k - 1].Y, 2)) / 16;
                    float share = k / (float)(line.Count - 1), half = wide * (1 - 0.42f * MathF.Sqrt(share));
                    for (int i = 0; i <= cells; i++)
                    {
                        float x = i / (float)cells * 2 - 1, belly = (1 - x * x) * 0.9f * MathF.Min(1, share * 3);
                        Point((new Vector3(8, line[k].Y, 8) + ahead * (line[k].R + belly) + side * (x * half)) / 16, Mathf.Lerp(torn0, torn1, share * share), 1 - 0.55f * x * x, new Vector2(n * 11 + i * 0.8f, run));
                    }
                }
                Weave(first, line.Count, cells + 1);
            }
        }

        /// <summary>Schlauch entlang einer Linie (Blöcke): Punkt und Halbmesser.</summary>
        public void Tube(List<(Vector3 At, float R)> line, int around, float strands, float torn0, float torn1)
        {
            float run = 0;
            int first = _points.Count;
            for (int k = 0; k < line.Count; k++)
            {
                if (k > 0) run += (line[k].At - line[k - 1].At).Length();
                var way = (line[Math.Min(k + 1, line.Count - 1)].At - line[Math.Max(k - 1, 0)].At).Normalized();
                var x = (MathF.Abs(way.Y) > 0.98f ? Vector3.Right : Vector3.Up).Cross(way).Normalized();
                var y = way.Cross(x);
                float share = k / (float)(line.Count - 1);
                for (int i = 0; i <= around; i++)
                {
                    float a = i * MathF.Tau / around;
                    Point(line[k].At + (x * MathF.Cos(a) + y * MathF.Sin(a)) * line[k].R, Mathf.Lerp(torn0, torn1, share * share), 0.95f, new Vector2(i / (float)around * strands, run));
                }
            }
            Weave(first, line.Count, around + 1);
        }

        private void Weave(int first, int rows, int wide)
        {
            for (int k = 0; k + 1 < rows; k++)
            for (int i = 0; i + 1 < wide; i++)
            {
                int a = first + k * wide + i, b = a + 1, c = a + wide, d = c + 1;
                _index.AddRange([a, c, b, b, c, d]);
            }
        }

        public void Into(ArrayMesh mesh, Material material)
        {
            if (_index.Count == 0) return;
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = _points.ToArray();
            arrays[(int)Mesh.ArrayType.Color] = _colors.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV] = _uv.ToArray();
            arrays[(int)Mesh.ArrayType.Index] = _index.ToArray();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, material);
        }
    }
}
