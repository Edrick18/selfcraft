using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using VatStep = Selfcraft.Core.Content.WoadVat.VatStep;
using TrayStage = Selfcraft.Core.Content.Silkworms.Stage;

namespace Selfcraft.Game.World;

/// <summary>
/// Paket Dyeing zum Anschauen: Sud, Ware und Rührstock im Färbekessel mit Dampf und Blasen, das Tuch, das aus der Waidküpe steigt und an der Luft blau wird, Wäsche im Wind,
/// kriechende Seidenraupen, die Haspel mit ihren Fäden und die Seifenform.
/// </summary>
public partial class DyeingRenderer : Node3D
{
    private const float SeenFrom = 72, LivesWithin = 28;

    private sealed class Piece
    {
        public required ushort Id;
        public required Node3D Root;
        public readonly List<MeshInstance3D> Parts = [];
        public ItemStack[]? Shown;
        public bool Built;
        public (int Sky, int Block) Light = (-1, 0);
        public double LookedAt = double.NegativeInfinity, TurnsUntil;
        public float Lift = 1, Speed, Angle, Since;
    }

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly RotorRenderer _rotors;
    private readonly Dictionary<BlockPos, Piece> _pieces = new();
    private readonly SpeckField _drops = new(SpeckField.Look.Drop), _steam = new(SpeckField.Look.Smoke);
    private double _time;

    public required Func<Vec3d> Viewer { get; init; }
    public float Daylight { get; set; } = 1;

    /// <summary>Ein Takt an der Haspel: Klang, wo, wie laut, wie hoch.</summary>
    public event Action<Sound, Vec3d, float, float>? Heard;

    public DyeingRenderer(GameClient client, WorldRenderer renderer, RotorRenderer rotors)
    {
        (_client, _renderer, _rotors) = (client, renderer, rotors);
        AddChild(_drops);
        AddChild(_steam);
    }

    /// <summary>Für den Probelauf.</summary>
    public int Count => _pieces.Count;
    public int Drops => _drops.Count;
    public int Steam => _steam.Count;
    public float AngleOf(BlockPos pos) => _pieces.TryGetValue(pos, out var p) ? p.Angle : 0;
    public float LiftOf(BlockPos pos) => _pieces.TryGetValue(pos, out var p) ? p.Lift : 0;

    /// <summary>Kessel, in denen es brodelt.</summary>
    public IEnumerable<BlockPos> Simmering => _pieces.Where(e => DyeingIds.IsKettle(e.Value.Id) && DyeWorks.Kettle(e.Value.Shown) is { State.Liters: > 0, Fire: true, Temperature: >= 80 }).Select(e => e.Key);

    public override void _Ready() => _renderer.OriginShifted += Reposition;

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    public static bool Wants(ushort id) => DyeingIds.IsWork(id);

    public void OnChunkUnloaded(ChunkPos cp)
    {
        foreach (var pos in _pieces.Keys.Where(p => p.Chunk == cp).ToList()) Remove(pos);
    }

    public void Refresh(BlockPos pos)
    {
        ushort id = _client.World.GetBlock(pos);
        if (_pieces.TryGetValue(pos, out var had))
        {
            if (had.Id == id) return;
            Remove(pos);
        }
        if (!Wants(id)) return;
        int turns = DyeingIds.IsLine(id) ? DyeingIds.LineAxis(id) : DyeingIds.Facing(id);
        var root = new Node3D { Basis = new Basis(Vector3.Up, -turns * Mathf.Pi / 2), Position = Foot(pos) };
        AddChild(root);
        _pieces[pos] = new Piece { Id = id, Root = root };
    }

    private void Remove(BlockPos pos)
    {
        if (_pieces.Remove(pos, out var p)) p.Root.QueueFree();
    }

    private void Reposition()
    {
        foreach (var (pos, p) in _pieces) p.Root.Position = Foot(pos);
    }

    private Vector3 Foot(BlockPos pos) => _renderer.ToLocal(pos) + new Vector3(0.5f, 0, 0.5f);

    /// <summary>Eine Stelle im Block (Pixel) als Lage unter der Wurzel.</summary>
    private static Vector3 At(float x, float y, float z) => new Vector3(x - 8, y, z - 8) / 16;

    public override void _Process(double delta)
    {
        _time += delta;
        var eye = Viewer();
        _drops.Begin();
        _steam.Begin();
        foreach (var (pos, p) in _pieces)
        {
            var shown = _client.Displays.GetValueOrDefault(pos);
            if (_time - p.LookedAt >= 1.5 || !ReferenceEquals(shown, p.Shown)) Look(pos, p, shown);
            bool near = (pos.Center - eye).Length < LivesWithin;
            if (DyeingIds.IsKettle(p.Id)) Kettle(pos, p, near);
            else if (p.Id == DyeingIds.Vat) Vat(pos, p, (float)delta, near);
            else if (DyeingIds.IsLine(p.Id)) Line(pos, p, (float)delta, near);
            else if (DyeingIds.IsTray(p.Id) && near) Tray(p);
            else if (DyeingIds.IsReel(p.Id)) Reel(pos, p, (float)delta);
        }
        _drops.End();
        _steam.End();
    }

    // ---------------- Bauen ----------------

    private void Look(BlockPos pos, Piece p, ItemStack[]? shown)
    {
        p.LookedAt = _time + Hashing.Unit(3, pos.X, pos.Y, pos.Z) * 0.5;
        var spots = LightSpots.Of(_client.World);
        var light = spots.At(pos.X, pos.Y, pos.Z);
        if (spots.At(pos.X, pos.Y + 1, pos.Z) is var up) light = (Math.Max(light.Sky, up.Sky), Math.Max(light.Block, up.Block));
        bool fresh = !ReferenceEquals(shown, p.Shown) || !p.Built;
        if (DyeingIds.IsReel(p.Id) && p.Built && fresh && DyeWorks.Reel(p.Shown) is var was && DyeWorks.Reel(shown) is var now && (was.Percent != now.Percent || now.Silk.Count > was.Silk.Count))
            p.TurnsUntil = _time + 1.2; // jemand dreht, vielleicht ein anderer
        p.Shown = shown;
        if (!fresh && light == p.Light) return;
        (p.Light, p.Built) = (light, true);
        foreach (var part in p.Parts) part.QueueFree();
        p.Parts.Clear();
        if (DyeingIds.IsKettle(p.Id)) BuildKettle(p, DyeWorks.Kettle(shown));
        else if (p.Id == DyeingIds.Vat) BuildVat(p, DyeWorks.Vat(shown), pos);
        else if (DyeingIds.IsLine(p.Id)) BuildLine(p, shown, pos);
        else if (DyeingIds.IsTray(p.Id)) BuildTray(p, DyeWorks.Tray(shown));
        else if (DyeingIds.IsReel(p.Id)) BuildReel(p, DyeWorks.Reel(shown));
        else if (DyeWorks.Mould(shown) is { Stage: not SoapWorks.Stage.Empty } m) Still(p, Models.MouldContents(m.Stage, m.Scent, m.Bars, m.Stage == SoapWorks.Stage.Ripe ? 1 : m.Percent / 100f));
    }

    /// <summary>Ein Teil, das seine Lage von woanders bekommt; <paramref name="px"/> ist die Mitte, um die es gebaut ist.</summary>
    private static MeshInstance3D Add(Piece p, IReadOnlyList<ModelBox> boxes, float px = 0, float pz = 0)
    {
        var node = new MeshInstance3D { VisibilityRangeEnd = SeenFrom };
        if (boxes.Count > 0)
        {
            var m = new MeshData();
            Models.Emit(m, boxes, -px / 16, 0, -pz / 16, p.Light.Sky / 15f, p.Light.Block / 15f);
            var mesh = new ArrayMesh();
            BlockMaterials.AddSurfaces(mesh, m);
            node.Mesh = mesh;
        }
        p.Root.AddChild(node);
        p.Parts.Add(node);
        return node;
    }

    private static MeshInstance3D Still(Piece p, IReadOnlyList<ModelBox> boxes) => Add(p, boxes, 8, 8);

    // ---------------- Kessel ----------------

    private static void BuildKettle(Piece p, KettleView v)
    {
        var brew = Models.KettleContents(v.State, ItemStack.Empty, ItemStack.Empty);
        Still(p, brew);
        Still(p, [.. Models.KettleContents(v.State, v.Goods, v.Matter).Skip(brew.Count)]); // schwimmt und kreist für sich
        Add(p, Models.KettlePaddle);
    }

    private void Kettle(BlockPos pos, Piece p, bool near)
    {
        if (p.Parts.Count < 3) return;
        var v = DyeWorks.Kettle(p.Shown);
        float heat = v.State.Liters == 0 ? 0 : Math.Clamp((v.Temperature - 45) / 50f, 0, 1), level = Models.KettleLevel(v.State.Liters), t = (float)_time;
        bool stirs = heat > 0.15f && !(v.Goods.IsEmpty && v.Matter.IsEmpty);
        p.Angle += (stirs ? 0.25f + 0.55f * heat : 0) * (float)GetProcessDeltaTime();
        var drift = new Basis(Vector3.Up, p.Angle * 0.6f) * new Basis(Vector3.Right, 0.02f * heat * MathF.Sin(t * 2.1f));
        p.Parts[1].Transform = new Transform3D(drift, new Vector3(0, 0.012f * heat * MathF.Sin(t * 1.7f), 0));
        // Der Stock lehnt am Rand und folgt dem Kreisen
        float round = p.Angle;
        var foot = new Vector3(MathF.Cos(round) * 2.4f, Models.KettleFloor + 0.3f, MathF.Sin(round) * 2.4f) / 16;
        var head = new Vector3(4.6f + 0.9f * MathF.Cos(round), 15.6f, 2.4f + 0.9f * MathF.Sin(round)) / 16;
        p.Parts[2].Transform = new Transform3D(Upright(head - foot), foot);
        if (!near || heat <= 0) return;
        float lit = SpeckField.Lit(p.Light, Daylight);
        var root = p.Root.Position;
        int puffs = 3 + (int)(7 * heat);
        for (int i = 0; i < puffs; i++)
        {
            const float life = 2.6f;
            var (turn, age) = Phase(pos, i, life);
            float a = Chance(pos, i, turn, 1) * MathF.Tau, r = 0.28f * MathF.Sqrt(Chance(pos, i, turn, 2)), up = age * (0.32f + 0.2f * heat), share = age / life;
            var wind = Drift(p) * age * age * 0.22f;
            float alpha = 0.26f * heat * MathF.Min(1, share * 6) * (1 - share);
            _steam.Add(root + new Vector3(MathF.Cos(a) * r, level / 16 + up, MathF.Sin(a) * r) + wind, Vector3.Up, 0.18f + 0.34f * share, 0.18f + 0.34f * share, new Color(0.92f * lit, 0.94f * lit, 0.95f * lit, alpha));
        }
        if (v.Temperature < 85) return;
        for (int i = 0; i < 12; i++) // Blasen
        {
            var (turn, age) = Phase(pos, 40 + i, 0.5f);
            float a = Chance(pos, i, turn, 3) * MathF.Tau, r = 0.32f * MathF.Sqrt(Chance(pos, i, turn, 4)), size = 0.012f + 0.03f * age;
            _drops.Add(root + new Vector3(MathF.Cos(a) * r, level / 16 + size * 0.2f, MathF.Sin(a) * r), Vector3.Up, size, size * 0.8f, new Color(0.9f * lit, 0.93f * lit, 0.92f * lit, 0.35f));
        }
    }

    private (int Turn, float Age) Phase(BlockPos pos, int i, float life)
    {
        double phase = _time / life + Hashing.Unit(71, pos.X, pos.Z, i);
        int turn = (int)Math.Floor(phase);
        return (turn, (float)(phase - turn) * life);
    }

    private static float Chance(BlockPos pos, int i, int turn, int salt) => (float)Hashing.Unit(72 + salt, i * 131 + pos.X, turn, pos.Z);

    /// <summary>Ein Stab, der seinen Fuß im Ursprung hat und in diese Richtung zeigt.</summary>
    private static Basis Upright(Vector3 along)
    {
        var y = along.Normalized();
        var x = y.Cross(Vector3.Back).Normalized();
        return new Basis(x, y, x.Cross(y));
    }

    private Vector3 Drift(Piece p)
    {
        var wind = _client.Wind;
        float open = p.Light.Sky >= 11 ? 1 : p.Light.Sky >= 6 ? 0.4f : 0.08f;
        var (x, z) = wind.Toward;
        return new Vector3((float)x, 0, (float)z) * (float)Math.Clamp(wind.Strength, 0, 1.5) * open;
    }

    // ---------------- Küpe ----------------

    private static void BuildVat(Piece p, VatView v, BlockPos pos)
    {
        Still(p, Models.VatContents(v.State, v.Ready, v.Spent));
        if (v.Goods.IsEmpty)
        {
            p.Lift = 1;
            return;
        }
        // Frisch aus der Küpe gelbgrün, dann grün, dann blau
        int fabric = Wardrobe.Tile(Fab.Linen);
        int tile = v.State.Step != VatStep.Airing || v.Percent >= 75 ? -1 : Wardrobe.Dyed(fabric, v.Percent < 25 ? Shades.PaleYellow : v.Percent < 50 ? Dye.Green : Shades.LightBlue);
        Add(p, Models.HungGoods(v.Goods, pos.X + pos.Z, tile, 7.5f, 8.6f));
    }

    private void Vat(BlockPos pos, Piece p, float delta, bool near)
    {
        var v = DyeWorks.Vat(p.Shown);
        if (p.Parts.Count < 2) return;
        bool dips = v.State.Step == VatStep.Dipping;
        p.Lift = Mathf.MoveToward(p.Lift, dips ? 0 : 1, delta * 0.7f);
        float y = Models.VatPole - (1 - Mathf.SmoothStep(0, 1, p.Lift)) * 10.2f + (dips && p.Lift <= 0 ? 0.5f * MathF.Sin((float)_time * 2.2f) : 0);
        float sway = dips ? 0 : 0.05f * MathF.Sin((float)_time * 1.3f + pos.X);
        p.Parts[1].Transform = new Transform3D(new Basis(Vector3.Right, sway), At(8, y, 8));
        if (near && !dips && v.State.Step != VatStep.None) Drip(pos, p, At(8, y - 8.4f, 8), 0.42f, v.State.Step == VatStep.Airing ? 7 : 2, new Color(0.35f, 0.5f, 0.45f, 0.75f));
    }

    // ---------------- Leine ----------------

    private static void BuildLine(Piece p, ItemStack[]? shown, BlockPos pos)
    {
        for (int i = 0; i < WashLine.Places; i++)
        {
            var s = shown is not null && i < shown.Length ? shown[i] : ItemStack.Empty;
            var node = Add(p, s.IsEmpty ? [] : Models.HungGoods(s, pos.X * 5 + pos.Z * 3 + i));
            node.Position = Hook(i);
        }
    }

    /// <summary>Wo der Platz auf dem Seil sitzt: Es hängt in der Mitte etwas durch.</summary>
    private static Vector3 Hook(int i)
    {
        float x = 2.1f + i * 3.93f, off = (x - 8) / 8;
        return At(x, Models.LineSag + (Models.LineTop - Models.LineSag) * off * off, 8);
    }

    private void Line(BlockPos pos, Piece p, float delta, bool near)
    {
        if (!near || p.Shown is not { Length: > 0 } shown) return;
        var push = p.Root.Basis.Inverse() * Drift(p);
        float across = push.Z, force = push.Length(), t = (float)_time;
        p.Speed = Mathf.MoveToward(p.Speed, across, delta * 0.8f);
        for (int i = 0; i < p.Parts.Count && i < shown.Length; i++)
        {
            if (shown[i].IsEmpty) continue;
            int wet = DyeGoods.WetOf(shown[i]);
            float light = 1 - 0.06f * wet, wave = t * (1.6f + force) + i * 0.8f + pos.X * 1.7f + pos.Z * 1.1f; // Nasses ist schwer
            float lean = p.Speed * 0.55f * light + (0.03f + 0.2f * force) * light * MathF.Sin(wave), twist = (0.03f + 0.12f * force) * light * MathF.Sin(wave * 0.73f + i);
            p.Parts[i].Transform = new Transform3D(new Basis(Vector3.Right, -lean) * new Basis(Vector3.Up, twist), Hook(i));
            if (wet >= 4) Drip(pos, p, Hook(i) + new Basis(Vector3.Right, -lean) * new Vector3(0, -0.66f, 0), 0.1f, wet - 3, new Color(0.72f, 0.84f, 0.95f, 0.7f), i * 20);
        }
    }

    /// <summary>Tropfen vom Saum: sammeln sich, fallen bis auf den Boden des Blocks.</summary>
    private void Drip(BlockPos pos, Piece p, Vector3 hem, float half, int count, Color color, int salt = 0)
    {
        float lit = SpeckField.Lit(p.Light, Daylight);
        color = new Color(color.R * lit, color.G * lit, color.B * lit, color.A);
        for (int i = 0; i < count; i++)
        {
            const float life = 1.9f, hang = 0.9f;
            var (turn, age) = Phase(pos, salt + i, life);
            var at = p.Root.Transform * (hem + new Vector3((Chance(pos, salt + i, turn, 5) * 2 - 1) * half, 0, 0));
            if (age < hang) _drops.Add(at, Vector3.Down, 0.016f * age / hang, 0.024f * age / hang, color);
            else if (age - hang is var t && at.Y - p.Root.Position.Y - 4.5f * t * t > 0.03f) _drops.Add(at + Vector3.Down * (4.5f * t * t), Vector3.Down, 0.014f, 0.028f + 0.05f * t, color);
        }
    }

    // ---------------- Raupen ----------------

    private static void BuildTray(Piece p, TrayView v)
    {
        bool worms = Silkworms.IsWorm(v.Stage) || v.Stage == TrayStage.Spinning && v.Percent < 60;
        for (int k = 0; worms && k < 9; k++) Still(p, Models.TrayWorms(v.Stage, v.Clutches, k / 3, k % 3)); // zuerst: Sie regen sich
        Still(p, Models.TrayLeaves(v.Leaves));
        if (v.Stage == TrayStage.Eggs) Still(p, Models.TrayEggs(v.Clutches));
        if (v.Stage == TrayStage.Spinning) Still(p, Models.TrayCocoons(v.Clutches * Silkworms.PerClutch, v.Percent / 100f));
        if (v.Stage == TrayStage.Cocoons) Still(p, Models.TrayCocoons(v.Cocoons, 1));
    }

    private void Tray(Piece p)
    {
        var v = DyeWorks.Tray(p.Shown);
        if (!Silkworms.IsWorm(v.Stage) && v.Stage != TrayStage.Spinning || p.Parts.Count < 9) return;
        float go = v.Cold ? 0 : v.Hungry ? 0.4f : 1, t = (float)_time * go;
        for (int k = 0; k < 9; k++)
        {
            float a = t * (0.5f + 0.07f * k) + k * 2.1f;
            p.Parts[k].Position = new Vector3(MathF.Sin(a) * 0.5f, MathF.Max(0, MathF.Sin(a * 5)) * 0.1f, MathF.Cos(a * 0.8f) * 0.45f) / 16;
        }
    }

    // ---------------- Haspel ----------------

    private static void BuildReel(Piece p, ReelView v)
    {
        Add(p, Models.ReelWheel(v.Silk.Count, v.Silk.Hue));
        if (v.Stop is ReelStop.None or ReelStop.Full or ReelStop.Cold) Still(p, Models.ReelThreads());
    }

    private void Reel(BlockPos pos, Piece p, float delta)
    {
        if (p.Parts.Count == 0) return;
        bool turns = DyeWorks.Reel(p.Shown).Stop == ReelStop.None && (_rotors.HandTurning == pos || _time < p.TurnsUntil);
        p.Speed = Mathf.MoveToward(p.Speed, turns ? 4.2f : 0, delta * 9);
        p.Angle += p.Speed * delta;
        p.Parts[0].Transform = new Transform3D(new Basis(Vector3.Right, p.Angle), At(8, Models.ReelY, Models.ReelZ));
        if (!turns || (p.Since += delta) < 0.9f) return;
        p.Since = 0;
        Heard?.Invoke(Sound.Stringing, pos.Center, 0.7f, 1.45f);
    }
}
