using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using S = Selfcraft.Core.Content.LeisureShapes;

namespace Selfcraft.Game.World;

/// <summary>
/// Was in den Glasbecken ist: Bodengrund und Zierat, Wasser klar bis trüb, Gitterdeckel, und die Tiere. Fische ziehen in ihrer echten Gestalt ihre Bahn durch das ganze
/// Becken, Krebse und Frösche laufen über den Grund, Falter flattern und rasten. Wo sie gerade sind, folgt aus der Zeit; der Server weiß nur, dass sie darin leben.
/// </summary>
public partial class TankRenderer : Node3D
{
    private const float SeenFrom = 64, LivelyFrom = 40;

    /// <summary>Wasser im Becken: Die Flächen außen tragen die Trübung, oben laufen kleine Wellen, Lichtflecken wandern.</summary>
    private const string WaterShader = """
        shader_type spatial;
        render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;
        uniform float daylight = 1.0;
        uniform float cloud = 0.0;
        varying vec3 at;
        varying vec3 face;
        float bright(float l) { return 0.025 + 0.975 * pow(clamp(l, 0.0, 1.0), 1.35); }
        void vertex() { at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; face = NORMAL; }
        void fragment() {
            vec3 light = max(vec3(bright(COLOR.r * daylight)), vec3(1.2, 0.72, 0.32) * (0.025 + 0.975 * pow(COLOR.g, 2.5)));
            bool top = face.y > 0.5;
            vec2 p = top ? at.xz : vec2(at.x + at.z, at.y * 1.4);
            float w = sin(p.x * 9.0 + TIME * 1.1 + sin(p.y * 7.0 + TIME * 0.8) * 1.4) * sin(p.y * 10.0 - TIME * 0.9 + sin(p.x * 6.0 - TIME * 0.7) * 1.3);
            float veins = pow(1.0 - abs(w), 9.0);
            vec3 eye = normalize(CAMERA_POSITION_WORLD - at);
            float rim = pow(1.0 - abs(dot(eye, face)), 3.0);
            vec3 clear = top ? vec3(0.34, 0.60, 0.66) : vec3(0.20, 0.50, 0.58), murky = vec3(0.30, 0.33, 0.15);
            vec3 c = mix(clear, murky, cloud) + vec3(0.30, 0.36, 0.34) * veins * (1.0 - cloud) * (top ? 0.6 : 0.16);
            ALBEDO = mix(c, vec3(0.75, 0.86, 0.93), rim * 0.45) * light;
            bool behind = !top && dot(eye, face) < 0.0; // die hinteren Scheiben tönen nur leicht, sonst läge alles im Dunst
            ALPHA = clamp(mix(top ? 0.30 : behind ? 0.07 : 0.13, 0.80, cloud) + (behind ? 0.0 : rim * 0.22) + veins * (top ? 0.10 : 0.05) * (1.0 - cloud), 0.0, 0.93);
        }
        """;

    private sealed class Animal
    {
        public required ushort Item;
        public required Node3D Node;
        public FishRig? Fish;
        public AnimalRig? Rig;
        public (Node3D Left, Node3D Right)? Wings;
        public int Seed;
        public Vector3 At;
        public float Yaw;
        public bool Placed;
    }

    private sealed class Piece
    {
        public required ushort Id;
        public required MeshInstance3D Inside, Lid;
        public required ShaderMaterial Water;
        public required MeshInstance3D Body;
        public readonly List<Animal> Animals = [];
        public TankView View = TankView.Empty;
        public ItemStack[]? Shown;
        public int Mask = -1;
        public (int Sky, int Block) Light = (-1, 0);
        public double LookedAt = double.NegativeInfinity;
        /// <summary>Gerade Bahn durch dieses Becken: von wo bis wo (Blöcke, gegen die Ecke dieses Blocks) und längs welcher Achse.</summary>
        public (float From, float To, bool AlongX) Lane = (0, 1, true);
        /// <summary>So viele Blöcke Wasser hat die ganze Bahn unter und über sich.</summary>
        public (int Down, int Up) Deep;
    }

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly Dictionary<BlockPos, Piece> _pieces = new();
    private readonly Shader _water = new() { Code = WaterShader };
    private double _time;

    public required Func<Vec3d> Viewer { get; init; }
    public float Daylight { get; set; } = 1;

    public TankRenderer(GameClient client, WorldRenderer renderer) => (_client, _renderer) = (client, renderer);

    /// <summary>Für den Probelauf: Zahl der Becken, und wo die Tiere dieses Blocks gerade sind.</summary>
    public int Count => _pieces.Count;
    public IReadOnlyList<(ushort Item, Vector3 At)> AnimalsAt(BlockPos pos) => _pieces.TryGetValue(pos, out var p) ? [.. p.Animals.Select(a => (a.Item, a.At))] : [];

    public override void _Ready() => _renderer.OriginShifted += Reposition;

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    public static bool Wants(ushort id) => LeisureIds.IsTank(id);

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
        else if (!_pieces.TryGetValue(pos, out var had) || had.Id != id)
        {
            if (had is not null) Remove(pos);
            MeshInstance3D Node() => new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = SeenFrom, Position = _renderer.ToLocal(pos) };
            var water = new ShaderMaterial { Shader = _water };
            var piece = new Piece { Id = id, Inside = Node(), Lid = Node(), Body = Node(), Water = water };
            AddChild(piece.Inside);
            AddChild(piece.Lid);
            AddChild(piece.Body);
            _pieces[pos] = piece;
        }
        foreach (var p in Around(pos)) p.LookedAt = double.NegativeInfinity;
    }

    private IEnumerable<Piece> Around(BlockPos pos)
    {
        for (int x = -3; x <= 3; x++)
        for (int y = -1; y <= 1; y++)
        for (int z = -3; z <= 3; z++)
            if (_pieces.TryGetValue(pos.Offset(x, y, z), out var p)) yield return p;
    }

    private void Remove(BlockPos pos)
    {
        if (!_pieces.Remove(pos, out var p)) return;
        p.Inside.QueueFree();
        p.Lid.QueueFree();
        p.Body.QueueFree();
        foreach (var a in p.Animals) a.Node.QueueFree();
    }

    private void Reposition()
    {
        foreach (var (pos, p) in _pieces) p.Inside.Position = p.Lid.Position = p.Body.Position = _renderer.ToLocal(pos);
    }

    public override void _Process(double delta)
    {
        _time += delta;
        var eye = Viewer();
        foreach (var (pos, p) in _pieces)
        {
            var shown = _client.Displays.GetValueOrDefault(pos);
            if (_time - p.LookedAt >= 1.5 || !ReferenceEquals(shown, p.Shown)) Look(pos, p, shown);
            p.Water.SetShaderParameter("daylight", Daylight);
            float far = (float)(pos.Center - eye).Length;
            foreach (var a in p.Animals)
            {
                a.Node.Visible = far < LivelyFrom;
                if (a.Node.Visible) Live(pos, p, a, delta, far);
            }
        }
    }

    // ---------------- Becken ----------------

    private void Look(BlockPos pos, Piece p, ItemStack[]? shown)
    {
        p.LookedAt = _time + Hashing.Unit(3, pos.X, pos.Y, pos.Z) * 0.5;
        var world = _client.World;
        var light = LightSpots.Of(world).At(pos.X, pos.Y, pos.Z);
        int mask = S.Mask(p.Id, (x, y, z) => world.GetBlock(pos.X + x, pos.Y + y, pos.Z + z));
        p.Lane = LaneOf(pos, p.Id);
        p.Deep = (DeepOf(pos, p, -1), DeepOf(pos, p, 1));
        bool fresh = !ReferenceEquals(shown, p.Shown) || p.Mask < 0;
        bool above = WaterAt(pos.Offset(0, 1, 0), p.Id) > 0;
        p.Shown = shown;
        if (fresh) p.View = LeisureRules.View(shown);
        int seed = pos.X * 31 + pos.Z * 17 + pos.Y;
        if (fresh || light != p.Light || (mask & 63) != (p.Mask & 63))
        {
            p.Inside.Mesh = Build(Models.TankInside(p.View, mask, seed), light);
            bool lid = (mask & S.Up) == 0 && LidOver(pos, p.Id);
            p.Lid.Mesh = lid ? Build(Models.TankLid(p.Id - LeisureIds.Tank), light) : null;
        }
        (p.Mask, p.Light) = (mask, light);
        p.Water.SetShaderParameter("cloud", (float)p.View.Cloud);
        p.Body.Mesh = p.View.Water > 0 ? WaterBody(p.View.Water, mask, light, above, p.Water) : null;
        if (fresh) Settle(pos, p, seed);
    }

    private double WaterAt(BlockPos pos, ushort id) => _client.World.GetBlock(pos) == id ? LeisureRules.View(_client.Displays.GetValueOrDefault(pos)).Water : 0;

    /// <summary>Lebt in der Säule darunter etwas, das hinausspränge oder hinausflöge?</summary>
    private bool LidOver(BlockPos pos, ushort id)
    {
        for (var at = pos; _client.World.GetBlock(at) == id && pos.Y - at.Y < 6; at = at.Offset(0, -1, 0))
            if (LeisureRules.View(_client.Displays.GetValueOrDefault(at)).Animals.Any(a => a != 0 && (a == LeisureIds.LiveFrog || LeisureRules.NeedsDry(a)))) return true;
        return false;
    }

    /// <summary>Die längste gerade Strecke Becken durch diesen Block, auf der Wasser steht wie hier.</summary>
    private (float, float, bool) LaneOf(BlockPos pos, ushort id)
    {
        bool wet = WaterAt(pos, id) > 0;
        int Reach(int x, int z)
        {
            int n = 0;
            while (n < 12 && _client.World.GetBlock(pos.Offset(x * (n + 1), 0, z * (n + 1))) == id && WaterAt(pos.Offset(x * (n + 1), 0, z * (n + 1)), id) > 0 == wet) n++;
            return n;
        }
        var (w, e, n1, s) = (Reach(-1, 0), Reach(1, 0), Reach(0, -1), Reach(0, 1));
        return w + e >= n1 + s ? (-w, e + 1, true) : (-n1, s + 1, false);
    }

    private int DeepOf(BlockPos pos, Piece p, int way)
    {
        int n = 0;
        for (; n < 4; n++)
            for (int k = (int)p.Lane.From; k < (int)p.Lane.To; k++)
            {
                var at = pos.Offset(p.Lane.AlongX ? k : 0, way * (n + 1), p.Lane.AlongX ? 0 : k);
                if (WaterAt(at, p.Id) < 0.5) return n;
            }
        return n;
    }

    private static ArrayMesh? Build(IReadOnlyList<ModelBox> boxes, (int Sky, int Block) light)
    {
        if (boxes.Count == 0) return null;
        var m = new MeshData();
        Models.Emit(m, boxes, 0, 0, 0, light.Sky / 15f, light.Block / 15f);
        var mesh = new ArrayMesh();
        BlockMaterials.AddSurfaces(mesh, m);
        return mesh;
    }

    /// <summary>Der Wasserkörper: oben eine Fläche, an den Außenseiten eine dicht hinter der Scheibe.</summary>
    private static ArrayMesh WaterBody(double water, int mask, (int Sky, int Block) light, bool above, Material material)
    {
        bool full = water > 0.99, up = (mask & S.Up) != 0;
        float low = (mask & S.Down) != 0 ? 0 : Models.TankBase / 16, high = full && above ? 1 : low + (float)water * ((up ? 1 : 0.9f) - low);
        float x0 = (mask & S.West) != 0 ? 0 : 0.05f, x1 = (mask & S.East) != 0 ? 1 : 0.95f, z0 = (mask & S.North) != 0 ? 0 : 0.05f, z1 = (mask & S.South) != 0 ? 1 : 0.95f;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var color = new Color(light.Sky / 15f, light.Block / 15f, 0);
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            foreach (var p in (Vector3[])[a, b, c, a, c, d])
            {
                st.SetColor(color);
                st.SetNormal(normal);
                st.AddVertex(p);
            }
        }
        if (!(full && above)) Quad(new(x0, high, z0), new(x1, high, z0), new(x1, high, z1), new(x0, high, z1), Vector3.Up);
        if ((mask & S.North) == 0) Quad(new(x0, low, z0), new(x1, low, z0), new(x1, high, z0), new(x0, high, z0), Vector3.Forward);
        if ((mask & S.South) == 0) Quad(new(x0, low, z1), new(x1, low, z1), new(x1, high, z1), new(x0, high, z1), Vector3.Back);
        if ((mask & S.West) == 0) Quad(new(x0, low, z0), new(x0, low, z1), new(x0, high, z1), new(x0, high, z0), Vector3.Left);
        if ((mask & S.East) == 0) Quad(new(x1, low, z0), new(x1, low, z1), new(x1, high, z1), new(x1, high, z0), Vector3.Right);
        var mesh = st.Commit();
        if (mesh.GetSurfaceCount() > 0) mesh.SurfaceSetMaterial(0, material);
        return mesh;
    }

    // ---------------- Tiere ----------------

    /// <summary>Bringt die Tiere in Übereinstimmung mit dem, was der Server meldet; wer bleibt, schwimmt weiter.</summary>
    private void Settle(BlockPos pos, Piece p, int seed)
    {
        for (int i = 0; i < LeisureRules.AnimalPlaces; i++)
        {
            ushort want = p.View.Animals[i];
            int key = seed * 3 + i, at = p.Animals.FindIndex(a => a.Seed == key);
            if (at >= 0 && p.Animals[at].Item == want) continue;
            if (at >= 0)
            {
                p.Animals[at].Node.QueueFree();
                p.Animals.RemoveAt(at);
            }
            if (want == 0 || Make(want, key) is not { } animal) continue;
            AddChild(animal.Node);
            p.Animals.Add(animal);
        }
    }

    private static Animal? Make(ushort item, int seed)
    {
        float size = 0.85f + 0.2f * (float)Hashing.Unit(5, seed, 1, 0);
        if (Fishes.OfItem(item) is { } fish)
        {
            var rig = new FishRig(fish.Kind, size);
            return new Animal { Item = item, Node = rig.Node, Fish = rig, Seed = seed };
        }
        if (Butterflies.SpeciesOf(item) is { } species)
        {
            var (node, left, right) = EntityRenderer.LooseButterfly(species);
            return new Animal { Item = item, Node = node, Wings = (left, right), Seed = seed };
        }
        var kind = item switch { LeisureIds.LiveFrog => EntityKind.Frog, LeisureIds.LiveCrayfish => EntityKind.Crayfish, _ => EntityKind.ShoreCrab };
        return AnimalRig.Create(kind, (byte)(seed & 1)) is { } small ? new Animal { Item = item, Node = small.Node, Rig = small, Seed = seed } : null;
    }

    private void Live(BlockPos pos, Piece p, Animal a, double delta, float far)
    {
        var before = a.At;
        float yaw = a.Yaw;
        bool dull = !p.View.Fed || p.View.Cloud >= 0.85;
        if (a.Fish is not null) Swim(p, a, dull);
        else if (a.Wings is { } wings) Flutter(p, a, wings, dull);
        else Crawl(p, a, dull);
        if (!a.Placed) (before, yaw, a.Placed) = (a.At, a.Yaw, true);
        a.Node.Position = _renderer.ToLocal(pos) + a.At;
        a.Node.Rotation = new Vector3(0, a.Yaw, 0);
        double dt = Math.Max(delta, 1e-4), speed = new Vector2(a.At.X - before.X, a.At.Z - before.Z).Length() / dt, rise = (a.At.Y - before.Y) / dt;
        double turn = Math.IEEERemainder(a.Yaw - yaw, Math.Tau) / dt;
        float sky = p.Light.Sky / 15f, block = p.Light.Block / 15f;
        if (a.Fish is { } fish)
        {
            fish.Animate(speed, rise, turn, 0.12 + 0.5 * p.View.Cloud, delta, _time, a.Seed, far);
            fish.SetLight(sky, block, false, delta);
        }
        else if (a.Rig is { } rig)
        {
            rig.Animate(speed, rise, delta, _time, a.Seed, far);
            rig.SetLight(sky, block, false, delta);
        }
    }

    /// <summary>
    /// Hin und her durch die ganze Bahn, am Ende eine Wende. Jeder Fisch hält seine Höhe und Spur, langsam wechselnd; manche halten unterwegs an.
    /// </summary>
    private void Swim(Piece p, Animal a, bool dull)
    {
        var fish = Fishes.OfItem(a.Item)!;
        float length = (float)fish.Length, room = length * 0.5f + 0.09f;
        float from = p.Lane.From + room, to = MathF.Max(from + 0.02f, p.Lane.To - room), span = to - from;
        double speed = (0.16 + 0.3 * length) * (dull ? 0.4 : 1) * (0.8 + 0.4 * Hashing.Unit(6, a.Seed, 0, 0)), swim = Math.Max(1.4, span / speed), wend = dull ? 2.2 : 1.1, lap = 2 * (swim + wend);
        double t = (_time + Hashing.Unit(7, a.Seed, 0, 0) * lap) % lap;
        float along, heading; // heading 0: zum Ende hin, 1: zurück
        bool back = t >= swim + wend;
        double leg = back ? t - swim - wend : t;
        float share = (float)Math.Min(1, leg / swim);
        share = share * share * (3 - 2 * share) * 0.35f + share * 0.65f; // sanft anfahren und auslaufen
        along = back ? to - span * share : from + span * share;
        float round = Mathf.SmoothStep(0, 1, (float)Math.Clamp((leg - swim) / wend, 0, 1));
        heading = (back ? 1 : 0) + round;
        float way = heading * MathF.PI * (a.Seed % 2 == 0 ? 1 : -1);
        float slow = (float)(_time * 0.11 + Hashing.Unit(8, a.Seed, 0, 0) * 20), band = 0.1f + 0.8f * (float)Hashing.Unit(16, a.Seed, 0, 0);
        float top = p.Deep.Up + (p.Deep.Up > 0 ? 0.84f : Models.TankBase / 16 + (float)p.View.Water * 0.84f), low = (Models.TankBed + 1.6f) / 16 - p.Deep.Down;
        float y = Mathf.Lerp(low + length * 0.1f, MathF.Max(low + 0.05f, top - 0.13f - length * 0.16f), Math.Clamp(band * (dull ? 0.4f : 1) + 0.16f * MathF.Sin(slow) + 0.06f * MathF.Sin(slow * 3.7f), 0, 1));
        float side = 0.5f + ((float)Hashing.Unit(17, a.Seed, 0, 0) - 0.5f) * 0.42f + 0.07f * MathF.Sin(slow * 1.7f) + MathF.Sin(way) * 0.04f;
        a.At = p.Lane.AlongX ? new Vector3(along, y, side) : new Vector3(side, y, along);
        // schaut nach −Z, wenn er nicht gedreht ist
        a.Yaw = (p.Lane.AlongX ? -MathF.PI / 2 : MathF.PI) + way;
    }

    /// <summary>Frosch, Krebs, Krabbe: sitzen, dann ein paar Schritte zu einer anderen Stelle des eigenen Felds.</summary>
    private void Crawl(Piece p, Animal a, bool dull)
    {
        double every = dull ? 22 : a.Item == LeisureIds.LiveFrog ? 9 : 7, phase = _time / every + Hashing.Unit(9, a.Seed, 0, 0);
        int step = (int)Math.Floor(phase);
        float share = (float)(phase - step), floor = (p.View.Ground != 0 ? Models.TankBed : Models.TankBase) / 16;
        Vector3 Spot(int k) => new(0.27f + 0.46f * (float)Hashing.Unit(10, a.Seed, k, 0), floor, 0.27f + 0.46f * (float)Hashing.Unit(11, a.Seed, k, 0));
        Vector3 one = Spot(step), two = Spot(step + 1);
        float go = Math.Clamp((share - 0.72f) / 0.22f, 0, 1);
        a.At = one.Lerp(two, go);
        var way = two - one;
        if (a.Item == LeisureIds.LiveFrog)
        {
            a.At.Y += MathF.Abs(MathF.Sin(go * MathF.PI * 2)) * 0.11f; // zwei Sprünge
            if (p.View.Water > 0.4 && p.View.Ground == 0) a.At.Y = MathF.Max(a.At.Y, floor);
        }
        float ahead = MathF.Atan2(-way.X, -way.Z);
        if (a.Item == LeisureIds.LiveCrab) ahead += MathF.PI / 2; // Krabben gehen seitwärts
        float old = MathF.Atan2(-(one - Spot(step - 1)).X, -(one - Spot(step - 1)).Z) + (a.Item == LeisureIds.LiveCrab ? MathF.PI / 2 : 0);
        a.Yaw = Mathf.LerpAngle(old, ahead, Mathf.SmoothStep(0, 1, Math.Clamp((share - 0.6f) / 0.12f, 0, 1)));
    }

    /// <summary>Falter: rasten mit langsam atmenden Flügeln, dann ein kurzer, schaukelnder Flug.</summary>
    private void Flutter(Piece p, Animal a, (Node3D Left, Node3D Right) wings, bool dull)
    {
        double every = dull ? 18 : 6.5, phase = _time / every + Hashing.Unit(12, a.Seed, 0, 0);
        int step = (int)Math.Floor(phase);
        float share = (float)(phase - step), rest = dull ? 0.85f : 0.55f;
        Vector3 Spot(int k) => new(0.2f + 0.6f * (float)Hashing.Unit(13, a.Seed, k, 0), 0.28f + 0.5f * (float)Hashing.Unit(14, a.Seed, k, 0), 0.2f + 0.6f * (float)Hashing.Unit(15, a.Seed, k, 0));
        Vector3 one = Spot(step), two = Spot(step + 1);
        bool flies = share > rest;
        float go = flies ? (share - rest) / (1 - rest) : 0;
        a.At = one.Lerp(two, Mathf.SmoothStep(0, 1, go));
        if (flies) a.At += new Vector3(MathF.Sin((float)_time * 7) * 0.05f, MathF.Sin((float)_time * 11) * 0.045f, MathF.Cos((float)_time * 8.3f) * 0.05f) * MathF.Sin(go * MathF.PI);
        a.Yaw = Mathf.LerpAngle(a.Yaw, MathF.Atan2(-(two - one).X, -(two - one).Z), flies ? 0.1f : 0);
        float lift = flies ? 0.1f + 1.15f * MathF.Abs(MathF.Sin((float)_time * 13 + a.Seed)) : 0.75f + 0.5f * MathF.Sin((float)_time * 1.1f + a.Seed);
        wings.Left.Rotation = new Vector3(0, 0, -lift);
        wings.Right.Rotation = new Vector3(0, 0, lift);
    }
}
