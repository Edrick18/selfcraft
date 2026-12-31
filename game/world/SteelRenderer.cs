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

/// <summary>
/// Paket Steel: was sich an Puddelofen und Konverter bewegt und was darin liegt. Die Birne kippt um ihre Zapfen, die Handräder drehen mit, über der Mündung steht die
/// Flamme, Stahl fließt in die Kokillen und erkaltet dort; am Puddelofen hebt der Hebel die Tür, der Haken rührt, aus dem Bad werden Luppen. Alles folgt aus der
/// Meldung des Servers (<see cref="Converting.View"/>, <see cref="Puddling.View"/>, <see cref="Converting.ViewMold"/>).
/// </summary>
public partial class SteelRenderer : Node3D
{
    private const float SeenFrom = 96, SparksFrom = 48;

    /// <summary>Stellung der Birne in Grad: aufrecht, liegend, gießend; so schnell kippt sie; Umdrehungen des Handrads je Umdrehung der Birne.</summary>
    private const float Lying = 74, Pouring = 92, TiltSpeed = 48, WheelGear = 9;

    /// <summary>So weit hebt sich die Tür (Pixel), so schnell (je Sekunde, Anteil).</summary>
    private const float DoorLift = 4.6f, DoorSpeed = 1.6f;

    /// <summary>Ein Kreis mit dem Rührhaken in Sekunden; alle so viele Sekunden braust die Birne.</summary>
    private const double StirSeconds = 1.5, RoarSeconds = 1.2;

    private const float NeckZ = 21.3f, NeckY = 11.5f; // hier löst sich der Strahl von der Lippe (Pixel, von der Birne aus)

    /// <summary>Flamme aus gekreuzten Flächen: unten schmal, züngelnd, in groben Pixeln wie die Kacheln.</summary>
    private const string FlameShader = """
        shader_type spatial;
        render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;
        uniform float power = 1.0;
        uniform vec3 inner : source_color = vec3(1.0, 0.95, 0.8);
        uniform vec3 outer : source_color = vec3(1.0, 0.45, 0.1);
        float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
        float noise(vec2 p) {
            vec2 i = floor(p), f = fract(p);
            f = f * f * (3.0 - 2.0 * f);
            return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
        }
        void fragment() {
            vec2 cell = vec2(20.0, 56.0);
            vec2 at = (floor(UV * cell) + 0.5) / cell;
            float up = 1.0 - at.y, side = abs(at.x - 0.5) * 2.0;
            float lick = noise(vec2(at.x * 5.0, up * 6.0 - TIME * 5.5)) * 0.6 + noise(vec2(at.x * 11.0 + 7.0, up * 13.0 - TIME * 9.0)) * 0.4;
            float wide = mix(0.62, 0.95, smoothstep(0.0, 0.25, up)) * (1.0 - up * up * 0.85);
            float body = wide - side - lick * (0.25 + up * 0.75);
            float a = smoothstep(0.0, 0.18, body);
            ALBEDO = mix(outer, inner, smoothstep(0.08, 0.5, body)) * a * power;
        }
        """;

    private sealed class Piece
    {
        public required ushort Id;
        public required Node3D Root;
        public readonly List<MeshInstance3D> Parts = [];
        public readonly List<(string Key, (int Sky, int Block) Light)> Shown = [];
        public (int Sky, int Block) Light = (-1, 0);
        public double LookedAt = double.NegativeInfinity, Turned, Due, Sparks;
        public float Tilt, Door;
        public bool Fresh = true, Stirs;
        public ShaderMaterial? Flame;
        public StandardMaterial3D? Hot;
    }

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly Dictionary<BlockPos, Piece> _pieces = new();
    private readonly Dictionary<(string Key, int Sky, int Block), ArrayMesh> _meshes = new();
    private readonly Shader _flame = new() { Code = FlameShader };
    private ArrayMesh? _flameMesh;
    private double _time;

    public required Func<Vec3d> Viewer { get; init; }

    /// <summary>Die Birne braust: wo, wie weit sie geblasen ist.</summary>
    public event Action<Vec3d, double>? Roars;

    /// <summary>Der Haken fährt einmal durch das Bad.</summary>
    public event Action<Vec3d>? Stirred;

    /// <summary>Funken aus der Mündung: Ort, wohin sie zeigt, wie viele; braun heißt überblasen.</summary>
    public event Action<Vec3d, Vec3d, int, bool>? Sprays;

    /// <summary>Spritzer: Ort und wie viele (Guss in die Kokille, kochendes Eisen).</summary>
    public event Action<Vec3d, int>? Spatters;

    public SteelRenderer(GameClient client, WorldRenderer renderer) => (_client, _renderer) = (client, renderer);

    /// <summary>Für den Probelauf: Zahl der geführten Stücke, Neigung der Birne (Grad), wie weit die Ofentür offen ist (0 bis 1).</summary>
    public int Count => _pieces.Count;
    public float? TiltAt(BlockPos pos) => _pieces.TryGetValue(pos, out var p) && SteelIds.IsVessel(p.Id) ? p.Tilt : null;
    public float? DoorAt(BlockPos pos) => _pieces.TryGetValue(pos, out var p) && SteelIds.IsHearth(p.Id) ? p.Door : null;

    public override void _Ready() => _renderer.OriginShifted += Reposition;

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    /// <summary>Hat dieser Block hier eigene Teile? Danach sucht <see cref="BlockWatch"/> in jedem neuen Chunk.</summary>
    public static bool Wants(ushort id) => SteelIds.IsHearth(id) || SteelIds.IsMold(id) || SteelIds.IsStand(id) && SteelIds.IsTop(id) || SteelIds.IsVessel(id) && !SteelIds.IsTop(id);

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
        if (had is not null && SteelIds.ItemOf(had.Id) == SteelIds.ItemOf(id) && Facings.Of(had.Id) == Facings.Of(id))
        {
            had.Id = id; // nur heiß oder kalt geworden
            had.LookedAt = double.NegativeInfinity;
            return;
        }
        if (had is not null) Remove(pos);
        var piece = new Piece { Id = id, Root = new Node3D() };
        int parts = SteelIds.IsStand(id) ? 1 : SteelIds.IsMold(id) ? 1 : SteelIds.IsVessel(id) ? 4 : 5 + Puddling.Charge * 2;
        for (int i = 0; i < parts; i++)
        {
            var node = new MeshInstance3D { CastShadow = SteelIds.IsVessel(id) && i == 0 ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = SeenFrom, Visible = false };
            piece.Root.AddChild(node);
            piece.Parts.Add(node);
            piece.Shown.Add(("", (-1, 0)));
        }
        if (SteelIds.IsVessel(id))
        {
            piece.Flame = new ShaderMaterial { Shader = _flame };
            piece.Parts[FlamePart].Mesh = _flameMesh ??= FlameMesh();
            piece.Parts[FlamePart].MaterialOverride = piece.Flame;
        }
        if (!SteelIds.IsStand(id)) piece.Hot = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        if (SteelIds.IsVessel(id))
        {
            piece.Parts[StreamPart].Mesh = new BoxMesh { Size = Vector3.One };
            piece.Parts[StreamPart].MaterialOverride = piece.Hot;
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
        p.Root.Transform = new Transform3D(new Basis(Vector3.Up, -Facings.Of(p.Id) * Mathf.Pi / 2), _renderer.ToLocal(pos) + new Vector3(0.5f, 0, 0.5f));

    public override void _Process(double delta)
    {
        _time += delta;
        var ear = Viewer();
        foreach (var (pos, p) in _pieces)
        {
            double far = (pos.Center - ear).Length;
            p.Root.Visible = far < SeenFrom;
            if (!p.Root.Visible) continue;
            if (_time - p.LookedAt >= 1.2)
            {
                p.LookedAt = _time + Hashing.Unit(3, pos.X, pos.Y, pos.Z) * 0.4; // nicht alle im selben Bild
                p.Light = Brightest(pos, SteelIds.IsVessel(p.Id) ? 2 : 1);
            }
            var shown = _client.Displays.GetValueOrDefault(pos);
            if (SteelIds.IsVessel(p.Id)) Vessel(pos, p, Converting.View(shown), (float)delta, far);
            else if (SteelIds.IsMold(p.Id)) Mold(p, Converting.ViewMold(shown));
            else if (SteelIds.IsHearth(p.Id)) Hearth(pos, p, Puddling.View(shown), (float)delta, far);
            else Wheel(pos, p);
            p.Fresh = false;
        }
    }

    /// <summary>Helligkeit neben und über dem Block; im festen Block selbst ist es dunkel.</summary>
    private (int Sky, int Block) Brightest(BlockPos pos, int high)
    {
        var spots = LightSpots.Of(_client.World);
        var (dx, dz) = SteelIds.Front(Facings.Of(_client.World.GetBlock(pos)));
        int sky = 0, block = 0;
        foreach (var at in (ReadOnlySpan<BlockPos>)[pos, pos.Offset(0, high, 0), pos.Offset(dx, 0, dz), pos.Offset(dx, high - 1, dz)])
        {
            var l = spots.At(at.X, at.Y, at.Z);
            (sky, block) = (Math.Max(sky, l.Sky), Math.Max(block, l.Block));
        }
        return (sky, block);
    }

    // ---------------- Netze ----------------

    /// <summary>Teil <paramref name="i"/> zeigt diese Quader; gleiche Teile bei gleichem Licht teilen sich ein Netz.</summary>
    private void Show(Piece p, int i, string key, Func<IReadOnlyList<ModelBox>> boxes, Transform3D at)
    {
        var node = p.Parts[i];
        if (p.Shown[i] != (key, p.Light))
        {
            p.Shown[i] = (key, p.Light);
            if (!_meshes.TryGetValue((key, p.Light.Sky, p.Light.Block), out var mesh))
            {
                var m = new MeshData();
                Models.Emit(m, boxes(), 0, 0, 0, p.Light.Sky / 15f, p.Light.Block / 15f);
                mesh = new ArrayMesh();
                BlockMaterials.AddSurfaces(mesh, m);
                if (_meshes.Count > 600) _meshes.Clear();
                _meshes[(key, p.Light.Sky, p.Light.Block)] = mesh;
            }
            node.Mesh = mesh;
        }
        node.Transform = at;
        node.Visible = true;
    }

    /// <summary>Ort in Blockpixeln, von der Wurzel aus.</summary>
    private static Vector3 Px(float x, float y, float z) => new Vector3(x - 8, y, z - 8) / 16;

    private static Transform3D At(float x, float y, float z) => new(Basis.Identity, Px(x, y, z));

    private static Vec3d World(BlockPos pos, Piece p, Vector3 local)
    {
        var v = p.Root.Basis * local;
        return new Vec3d(pos.X + 0.5 + v.X, pos.Y + v.Y, pos.Z + 0.5 + v.Z);
    }

    /// <summary>Drei gekreuzte Flächen, ein Block breit, eine Einheit hoch, unten im Ursprung.</summary>
    private static ArrayMesh FlameMesh()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int k = 0; k < 3; k++)
        {
            var side = new Vector3(MathF.Cos(k * MathF.PI / 3), 0, MathF.Sin(k * MathF.PI / 3)) * 0.5f;
            (Vector3 At, Vector2 Uv)[] q = [(-side, new(0, 1)), (side, new(1, 1)), (side + Vector3.Up, new(1, 0)), (-side + Vector3.Up, new(0, 0))];
            foreach (int i in (ReadOnlySpan<int>)[0, 1, 2, 0, 2, 3])
            {
                st.SetUV(q[i].Uv);
                st.AddVertex(q[i].At);
            }
        }
        return st.Commit();
    }

    // ---------------- Konverter ----------------

    private const int BodyPart = 0, BathPart = 1, FlamePart = 2, StreamPart = 3;

    private void Vessel(BlockPos pos, Piece p, BlowView? shown, float delta, double far)
    {
        var v = shown ?? default;
        float want = v.Upright ? 0 : v.Pouring ? Pouring : Lying;
        float before = p.Tilt;
        p.Tilt = p.Fresh ? want : Mathf.MoveToward(p.Tilt, want, TiltSpeed * delta * (want == Pouring || before > Lying ? 0.6f : 1));
        p.Turned += (p.Tilt - before) * WheelGear;
        var turn = new Basis(Vector3.Right, Mathf.DegToRad(p.Tilt));
        var pivot = new Transform3D(turn, Px(8, Models.VesselPivot, 8));
        Show(p, BodyPart, "vesselbody", () => Models.VesselBody, pivot);
        int bath = v.Pig + v.Steel == 0 ? SteelTiles.Lining : v.Temperature < Converting.PigFreezes ? SteelTiles.Crust : v.Steel > 0 || v.Blown > 0.5 ? SteelTiles.Steel : SteelTiles.Pig;
        Show(p, BathPart, "bath" + bath, () => Models.VesselBath(bath), pivot);

        // Flamme steht senkrecht über der Mündung, auch wenn die Birne noch schwenkt
        var mouth = pivot * (new Vector3(0, Models.MouthY, Models.MouthZ) / 16);
        var way = p.Root.Basis * turn * Vector3.Up;
        float high = v.Blowing ? (float)Converting.Flame(v.Blown) : v.Melting ? 0.3f : 0;
        var flame = p.Parts[FlamePart];
        flame.Visible = high > 0;
        if (high > 0)
        {
            float flicker = 1 + 0.08f * MathF.Sin((float)_time * 23) + 0.05f * MathF.Sin((float)_time * 37);
            flame.Transform = new Transform3D(Basis.Identity.Scaled(new Vector3(0.55f + 0.25f * high, (0.35f + 1.9f * high) * flicker, 0.55f + 0.25f * high)), mouth - new Vector3(0, 0.05f, 0));
            float white = (float)Math.Clamp((v.Blown - 0.15) / 0.3, 0, 1);
            bool brown = v.Blown >= Converting.Late;
            p.Flame!.SetShaderParameter("inner", brown ? new Color(0.75f, 0.42f, 0.2f) : new Color(1, 0.62f, 0.25f).Lerp(new Color(1, 0.97f, 0.88f), white));
            p.Flame.SetShaderParameter("outer", brown ? new Color(0.35f, 0.14f, 0.05f) : new Color(0.95f, 0.25f, 0.05f).Lerp(new Color(1, 0.62f, 0.25f), white));
            p.Flame.SetShaderParameter("power", 0.85f + 0.35f * high);
        }
        if ((v.Blowing || v.Melting) && _time >= p.Due)
        {
            p.Due = _time + RoarSeconds;
            Roars?.Invoke(World(pos, p, mouth), v.Blowing ? v.Blown : 0);
        }
        if ((v.Blowing || v.Melting) && far < SparksFrom)
        {
            p.Sparks += delta * (v.Blowing ? 170 * Converting.Sparks(v.Blown) + (v.Blown >= Converting.Late ? 16 : 0) : 10);
            int n = (int)p.Sparks;
            p.Sparks -= n;
            if (n > 0) Sprays?.Invoke(World(pos, p, mouth), new Vec3d(way.X, way.Y, way.Z), Math.Min(n, 12), v.Blowing && v.Blown >= Converting.Late);
        }

        // Strahl von der Lippe in die Kokille davor, die auch eine Stufe tiefer stehen kann
        var stream = p.Parts[StreamPart];
        stream.Visible = v.Pouring && p.Tilt > Pouring - 3;
        if (!stream.Visible) return;
        var (dx, dz) = SteelIds.Front(Facings.Of(p.Id));
        float floor = Models.MoldBottom + (SteelIds.IsMold(_client.World.GetBlock(pos.Offset(dx, 0, dz))) ? 0 : -16);
        float wide = 1.1f + 0.15f * MathF.Sin((float)_time * 17);
        p.Hot!.AlbedoColor = AnvilRenderer.MetalColor(Metals.Ingot(Metal.Steel), v.Temperature) * 1.15f;
        stream.Transform = new Transform3D(Basis.Identity.Scaled(new Vector3(wide, NeckY - floor, wide) / 16), Px(8, (NeckY + floor) / 2, NeckZ));
        p.Sparks += delta * 26;
        if (p.Sparks < 1 || far > SparksFrom) return;
        p.Sparks = 0;
        Spatters?.Invoke(World(pos, p, Px(8, floor + 7, NeckZ)), 1);
    }

    /// <summary>Das Handrad oben am Lagerbock dreht, solange die Birne schwenkt.</summary>
    private void Wheel(BlockPos pos, Piece p)
    {
        double turned = Converting.VesselOf(_client.World.GetBlock, pos) is { } vessel && _pieces.TryGetValue(vessel, out var v) ? v.Turned : 0;
        Show(p, 0, "wheel", () => Models.TiltWheel, new Transform3D(new Basis(Vector3.Back, (float)Mathf.DegToRad(turned % 360)), Px(8, Models.StandWheelY, Models.StandWheelZ)));
    }

    // ---------------- Kokille ----------------

    private void Mold(Piece p, MoldView? shown)
    {
        var node = p.Parts[0];
        int count = shown is { } v ? v.Liquid + v.Ingots.Count : 0;
        node.Visible = count > 0;
        if (count == 0) return;
        double t = shown!.Value.Temperature;
        bool hot = t >= Heat.GlowFrom;
        float level = Models.MoldBottom + (Models.MoldRim - 0.5f - Models.MoldBottom) * Math.Clamp(count / (float)Converting.MoldCapacity, 0.12f, 1);
        // flüssig glatt, erstarrt als einzelne Barren
        bool solid = shown.Value.Liquid == 0;
        Show(p, 0, $"cast{count}{(hot ? "h" : "c")}{(solid ? "s" : "l")}", () => MoldFill(level, solid), At(8, 0, 8));
        node.MaterialOverride = hot ? p.Hot : null;
        if (hot) p.Hot!.AlbedoColor = AnvilRenderer.MetalColor(Metals.Ingot(Metal.Steel), t) * (t > 1000 ? 1.1f : 1);
    }

    private static List<ModelBox> MoldFill(float level, bool solid)
    {
        int tile = SteelTiles.Tile(SteelTiles.Machined);
        var l = new List<ModelBox>();
        foreach (float x in Models.MoldTroughs)
        {
            float a = x - 8 - Models.MoldTrough + 0.05f, b = x - 8 + Models.MoldTrough - 0.05f;
            if (!solid) l.Add(new(a, Models.MoldBottom, -5.65f, b, level, 5.65f, tile));
            else
            {
                l.Add(new(a, Models.MoldBottom, -5.5f, b, level - 0.5f, -0.2f, tile));
                l.Add(new(a, Models.MoldBottom, 0.2f, b, level - 0.5f, 5.5f, tile));
                l.Add(new(a + 0.5f, level - 0.5f, -5, b - 0.5f, level, -0.7f, tile));
                l.Add(new(a + 0.5f, level - 0.5f, 0.7f, b - 0.5f, level, 5, tile));
            }
        }
        return l;
    }

    // ---------------- Puddelofen ----------------

    private const int DoorPart = 0, LeverPart = 1, ChainPart = 2, RabblePart = 3, PoolPart = 4, GoodsPart = 5;

    private void Hearth(BlockPos pos, Piece p, PuddleView? shown, float delta, double far)
    {
        var v = shown ?? default;
        bool boils = v.Step == PuddleStep.Boiling && v.Temperature >= Heat.GlowFrom, goods = !v.Blooms.IsEmpty || !v.Slag.IsEmpty || !v.Pig.IsEmpty;
        float want = v.Stirred ? 1 : v.Step switch { PuddleStep.Melting => 0, PuddleStep.Boiling => 0.45f, PuddleStep.Done => 1, _ => v.Lit && v.Blooms.IsEmpty ? 0 : goods ? 1 : 0 };
        p.Door = p.Fresh ? want : Mathf.MoveToward(p.Door, want, DoorSpeed * delta);
        float lift = p.Door * DoorLift;
        Show(p, DoorPart, "door", () => Models.FurnaceDoor, new Transform3D(Basis.Identity, Px(0, lift, 0)));
        // der Hebel kippt mit, die Kette reicht von seiner Spitze zur Tür
        const float arm = 4.5f;
        float lean = MathF.Asin(Math.Clamp((lift - DoorLift / 2) / arm, -1, 1));
        Show(p, LeverPart, "lever", () => Models.DoorLever, new Transform3D(new Basis(Vector3.Right, -lean), Px(8, Models.LeverY, Models.LeverZ)));
        float tipY = Models.LeverY + arm * MathF.Sin(lean), tipZ = Models.LeverZ + arm * MathF.Cos(lean), hook = 11.1f + lift;
        Show(p, ChainPart, "chain", () => Models.DoorChain, new Transform3D(Basis.Identity.Scaled(new Vector3(1, MathF.Max(0.1f, tipY - hook), 1)), Px(8, hook, tipZ)));

        // Bad: steigt beim Schmelzen, kocht, sinkt, wenn es zu Luppen zusammenbackt
        float share = v.Charge / (float)Puddling.Charge, done = v.Step == PuddleStep.Boiling ? (float)v.Progress : v.Step == PuddleStep.Done ? 1 : 0;
        float full = v.Step switch { PuddleStep.Melting => (float)v.Progress, PuddleStep.Boiling => 1 - done * 0.55f, PuddleStep.Done => 0.4f, _ => 0 };
        bool molten = v.Temperature >= Heat.GlowFrom;
        var pool = p.Parts[PoolPart];
        pool.Visible = full > 0 && v.Charge > 0;
        if (pool.Visible)
        {
            float swell = boils ? 0.12f * MathF.Sin((float)_time * 5) : 0;
            float top = 0.35f + (0.5f + share) * 1.1f * full + swell;
            Show(p, PoolPart, molten ? "pool" : "poolcold", () => [new ModelBox(-3.95f, 0, -5.3f, 3.95f, 1, 7.1f, SteelTiles.Tile(molten ? SteelTiles.Pig : SteelTiles.Crust))],
                new Transform3D(Basis.Identity.Scaled(new Vector3(1, top, 1)), Px(8, Models.HearthFloor, 8)));
        }

        // Roheisen liegt als Masseln auf dem Herd, Luppen als Klumpen
        int bars = v.Step == PuddleStep.Empty ? Math.Min(Puddling.Charge, v.Pig.Count) : v.Step == PuddleStep.Melting ? (int)MathF.Ceiling(v.Charge * (1 - (float)v.Progress)) : 0;
        int lumps = !v.Blooms.IsEmpty && v.Step == PuddleStep.Empty ? Math.Min(Puddling.Charge, v.Blooms.Count) : done > 0.25f ? (int)MathF.Ceiling(v.Charge * (done - 0.25f) / 0.75f) : 0;
        if (lumps > 0 && v.Step == PuddleStep.Empty) bars = 0; // Luppen liegen obenauf
        for (int i = 0; i < Puddling.Charge; i++)
        {
            var bar = p.Parts[GoodsPart + i];
            bar.Visible = false;
            if (i < bars)
            {
                bool hot = v.Temperature > 700;
                bool upper = i >= 4;
                Show(p, GoodsPart + i, hot ? "pighot" : "pig", () => [new ModelBox(-0.8f, 0, -2.6f, 0.8f, 1.1f, 2.6f, SteelTiles.Tile(hot ? SteelTiles.Pig : SteelTiles.Cast)), new ModelBox(-0.55f, 1.1f, -2.2f, 0.55f, 1.3f, 2.2f, SteelTiles.Tile(hot ? SteelTiles.Pig : SteelTiles.Cast))],
                    new Transform3D(new Basis(Vector3.Up, upper ? 1.57f : 0.06f * (i - 1.5f)), upper ? Px(8 + (i % 2 == 0 ? -0.1f : 0.1f), Models.HearthFloor + 1.35f, 5.4f + (i - 4) * 1.95f) : Px(5.2f + i * 1.9f, Models.HearthFloor + 0.05f, 9.6f)));
            }
            var lump = p.Parts[GoodsPart + Puddling.Charge + i];
            lump.Visible = false;
            if (i < lumps)
            {
                bool hot = v.Step != PuddleStep.Empty || Heat.Of(v.Blooms) >= Heat.GlowFrom;
                float size = v.Step == PuddleStep.Boiling ? 0.55f + 0.45f * done : 1;
                Show(p, GoodsPart + Puddling.Charge + i, hot ? "lump" : "lumpcold", () => hot ? Models.BathLump : [.. Models.BathLump.Select(b => b with { Tile = SteelTiles.Tile(SteelTiles.Crust) })],
                    new Transform3D(new Basis(Vector3.Up, i * 1.9f).Scaled(Vector3.One * size), Px(5.6f + i % 3 * 2.4f, Models.HearthFloor + 0.3f + (i >= 6 ? 1.3f : 0), 6.4f + i / 3 % 2 * 4 + i % 2 * 0.6f)));
            }
        }

        // Haken: die Spitze zieht Kreise durch das Bad, der Stiel lehnt in der Öffnung
        bool stirs = v.Stirred && p.Door > 0.8f;
        p.Parts[RabblePart].Visible = false;
        if (stirs)
        {
            float a = (float)(_time / StirSeconds % 1 * Math.Tau);
            Vector3 tip = Px(8 + 2.6f * MathF.Sin(a), Models.HearthFloor + 1.9f + 0.4f * MathF.Sin(a * 2), 8.4f + 3.2f * MathF.Cos(a)), rest = Px(8 + 0.8f * MathF.Sin(a), 7.9f, 16.4f);
            var z = (rest - tip).Normalized();
            var x = Vector3.Up.Cross(z).Normalized();
            Show(p, RabblePart, "rabble", () => Models.RabbleAtWork, new Transform3D(new Basis(x, z.Cross(x), z), tip));
            if (!p.Stirs || _time >= p.Due)
            {
                p.Due = _time + StirSeconds;
                Stirred?.Invoke(World(pos, p, tip));
            }
        }
        p.Stirs = stirs;
        if (!boils || far > SparksFrom) return;
        p.Sparks += delta * (stirs ? 9 : 4);
        if (p.Sparks < 1) return;
        p.Sparks = 0;
        Spatters?.Invoke(World(pos, p, Px(8 + (float)(Random.Shared.NextDouble() - 0.5) * 6, Models.HearthFloor + 2, 12 + (float)Random.Shared.NextDouble() * 2.5f)), 1);
    }
}
