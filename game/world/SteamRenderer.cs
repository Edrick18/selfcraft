using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Zeichnet, was sich am Dampfnetz bewegt: den Zeiger am Manometer und die Fahne am Sicherheitsventil jedes Kessels, den Bären jedes Dampfhammers
/// mit dem Auspuff. Druck und Dampf meldet der Server (<see cref="GameClient.WorksRate"/>), die Bewegung des Bären steht in
/// <see cref="SteamHammerMotion"/>.
/// </summary>
public partial class SteamRenderer : Node3D
{
    private const double RelightSeconds = 1;
    private const float NeedleSeenFrom = 40, RamSeenFrom = 120;

    /// <summary>So schnell folgt der Zeiger dem Druck (Anteil der Skala je Sekunde).</summary>
    private const float NeedleSpeed = 0.35f;

    /// <summary>Höher fährt der Bär nicht, sonst stieße er ans Joch (Pixel über der Mitte der unteren Hälfte).</summary>
    private const float RamHighest = -2.8f;

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly Dictionary<BlockPos, Boiler> _boilers = new();
    private readonly Dictionary<BlockPos, Hammer> _hammers = new();
    private readonly HashSet<BlockPos> _radiators = new();
    private double _relight;

    private sealed class Boiler
    {
        public ushort Id { get; set; }
        public (int Sky, int Block) Light { get; set; } = (-1, -1);
        public MeshInstance3D Needle { get; } = Part(NeedleSeenFrom, false);
        public CpuParticles3D Plume { get; } = FireRenderer.ValvePlume();
        public double Shown { get; set; } = -1;
    }

    private sealed class Hammer
    {
        public ushort Id { get; set; }
        public (int Sky, int Block) Light { get; set; } = (-1, -1);
        public MeshInstance3D Ram { get; } = Part(RamSeenFrom, true);
        public CpuParticles3D Puff { get; } = FireRenderer.ExhaustPuff();

        /// <summary>Wie viele Schläge der Bär hinter sich hat; der Bruchteil ist seine Stellung. In Ruhe steht er oben.</summary>
        public double Periods { get; set; } = SteamHammerMotion.RisesUntil;
        public float Y { get; set; }
    }

    private static MeshInstance3D Part(float seen, bool shadow) => new()
    {
        CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = seen,
    };

    public SteamRenderer(GameClient client, WorldRenderer renderer)
    {
        _client = client;
        _renderer = renderer;
    }

    /// <summary>Der Bär dieses Hammers (untere Hälfte) schlägt auf.</summary>
    public event Action<BlockPos>? Struck;

    /// <summary>Der Zylinder dieses Hammers lässt seinen Dampf aus dem Auspuff, der Bär beginnt zu fallen.</summary>
    public event Action<Vec3d>? Exhausted;

    /// <summary>Für den Probelauf: welchen Druck der Zeiger dieses Kessels gerade zeigt (0 bis 1), oder null.</summary>
    public double? GaugeAt(BlockPos boiler) => _boilers.TryGetValue(boiler, out var b) ? b.Shown : null;

    /// <summary>Für den Probelauf: bläst das Ventil dieses Kessels sichtbar ab?</summary>
    public bool PlumeAt(BlockPos boiler) => _boilers.TryGetValue(boiler, out var b) && b.Plume.Emitting;

    /// <summary>Für den Probelauf: Höhe der Schlagfläche über der Bahn des Ambosses in Pixeln, oder null.</summary>
    public float? RamAt(BlockPos hammer) => _hammers.TryGetValue(hammer, out var h) ? h.Y - Models.HammerRest : null;

    /// <summary>Was gerade klingt: Kessel unter Druck, offene Ventile, warme Heizkörper.</summary>
    public IEnumerable<(Sound Sound, Vec3d At, float Volume)> Sounding
    {
        get
        {
            foreach (var pos in _boilers.Keys)
            {
                var (pressure, blowing) = Steam.ReadGauge(_client.WorksRate(pos));
                if (pressure > 0.02) yield return (Sound.LoopBoiler, pos.Center, 0.35f + 0.65f * (float)pressure);
                if (blowing) yield return (Sound.LoopValve, ValveAt(pos, _boilers[pos].Id), 1f);
            }
            foreach (var pos in _radiators) yield return (Sound.LoopRadiator, pos.Center, 1f);
        }
    }

    /// <summary>Die Mündung des Ventils in der Welt; es sitzt auf der hinteren Hälfte.</summary>
    private static Vec3d ValveAt(BlockPos front, ushort id)
    {
        var (x, y, z) = Models.Turn(Models.SteamWorksDir(id), Models.BoilerValve);
        return Steam.BoilerOther(front, id).Center + new Vec3d(x / 16, y / 16, z / 16);
    }

    public override void _Ready() => _renderer.OriginShifted += Reposition;

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    public void OnChunkUnloaded(ChunkPos cp)
    {
        foreach (var pos in _boilers.Keys.Concat(_hammers.Keys).Concat(_radiators).Where(p => p.Chunk == cp).ToList()) Remove(pos);
    }

    /// <summary>Hat dieser Block hier ein eigenes Teil? Danach sucht <see cref="BlockWatch"/> in jedem neuen Chunk.</summary>
    public static bool Wants(ushort id) => Steam.IsBoilerFront(id) || Steam.IsHammer(id) && !Steam.IsHammerTop(id) || Steam.IsRadiator(id);

    /// <summary>Ein Block hat sich geändert: Teile anlegen, neu bauen oder entfernen.</summary>
    public void Refresh(BlockPos pos)
    {
        ushort id = _client.World.GetBlock(pos);
        if (Steam.IsRadiator(id) && Modern.IsOn(id)) _radiators.Add(pos);
        else _radiators.Remove(pos);
        if (Steam.IsBoilerFront(id))
        {
            if (!_boilers.TryGetValue(pos, out var b))
            {
                _boilers[pos] = b = new Boiler { Shown = Steam.ReadGauge(_client.WorksRate(pos)).Pressure };
                AddChild(b.Needle);
                AddChild(b.Plume);
            }
            if (Modern.FacingOf(b.Id) != Modern.FacingOf(id)) b.Light = (-1, -1);
            b.Id = id;
            Build(pos, b);
            Place(pos, b);
        }
        else if (_boilers.Remove(pos, out var gone))
        {
            gone.Needle.QueueFree();
            gone.Plume.QueueFree();
        }
        if (Steam.IsHammer(id) && !Steam.IsHammerTop(id))
        {
            if (!_hammers.TryGetValue(pos, out var h))
            {
                _hammers[pos] = h = new Hammer();
                AddChild(h.Ram);
                AddChild(h.Puff);
            }
            if (Modern.FacingOf(h.Id) != Modern.FacingOf(id)) h.Light = (-1, -1);
            h.Id = id;
            Build(pos, h);
            Place(pos, h);
        }
        else if (_hammers.Remove(pos, out var gone))
        {
            gone.Ram.QueueFree();
            gone.Puff.QueueFree();
        }
    }

    private void Remove(BlockPos pos)
    {
        _radiators.Remove(pos);
        if (_boilers.Remove(pos, out var b))
        {
            b.Needle.QueueFree();
            b.Plume.QueueFree();
        }
        if (_hammers.Remove(pos, out var h))
        {
            h.Ram.QueueFree();
            h.Puff.QueueFree();
        }
    }

    // ---------------- Netze und Stellung ----------------

    private static ArrayMesh Mesh(IReadOnlyList<ModelBox> parts, ushort id, (int Sky, int Block) light)
    {
        var m = new MeshData();
        Models.Emit(m, parts, 0, 0, 0, light.Sky / 15f, light.Block / 15f, Models.SteamWorksDir(id));
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, WorldRenderer.ToArrays(m).ToGodot());
        mesh.SurfaceSetMaterial(0, BlockMaterials.Opaque);
        return mesh;
    }

    private void Build(BlockPos pos, Boiler b)
    {
        var before = PowerNet.Step(pos, PowerNet.Opposite(Models.SteamWorksDir(b.Id))); // das Licht vor der Feuertür
        var light = LightSpots.Of(_client.World).At(before.X, before.Y, before.Z);
        if (light == b.Light) return;
        b.Light = light;
        b.Needle.Mesh = Mesh(Models.BoilerNeedle, b.Id, light);
    }

    private void Build(BlockPos pos, Hammer h)
    {
        var light = LightSpots.Of(_client.World).At(pos.X, pos.Y, pos.Z);
        if (light == h.Light) return;
        h.Light = light;
        h.Ram.Mesh = Mesh(Models.HammerRam, h.Id, light);
    }

    /// <summary>Ein Punkt aus dem Rahmen des Modells (Pixel ab der Blockmitte) an seinem Ort im Bild.</summary>
    private Vector3 At(BlockPos pos, ushort id, (float X, float Y, float Z) v)
    {
        var (x, y, z) = Models.Turn(Models.SteamWorksDir(id), v);
        return _renderer.ToLocal(pos) + new Vector3(0.5f + x / 16, 0.5f + y / 16, 0.5f + z / 16);
    }

    private void Place(BlockPos pos, Boiler b)
    {
        // Der Betrachter schaut nach hinten (lokales +Z): Um diese Achse gedreht läuft der Zeiger für ihn im Uhrzeigersinn
        var (x, y, z) = Models.Turn(Models.SteamWorksDir(b.Id), (0, 0, 1));
        b.Needle.Transform = new Transform3D(new Basis(new Vector3(x, y, z), Mathf.DegToRad(Models.GaugeAngle(b.Shown))), At(pos, b.Id, Models.BoilerGauge));
        b.Plume.Position = At(Steam.BoilerOther(pos, b.Id), b.Id, Models.BoilerValve);
    }

    private void Place(BlockPos pos, Hammer h)
    {
        h.Ram.Position = At(pos, h.Id, (0, h.Y, 0));
        h.Puff.Position = At(pos, h.Id, (Models.HammerExhaust.X, Models.HammerExhaust.Y + 16, Models.HammerExhaust.Z));
    }

    /// <summary>Wo die Schlagfläche steht: über dem Werkstück, so hoch es gerade ist.</summary>
    private float RamHeight(BlockPos pos, Hammer h)
    {
        int piece = _client.Anvils.TryGetValue(Steam.HammerAnvil(pos), out var v) ? Models.PieceHeight(v.Voxels) : 0;
        float rest = Models.HammerRest + piece;
        return System.Math.Min(System.Math.Max(rest, RamHighest), rest + SteamHammerMotion.Lift((float)(h.Periods % 1)));
    }

    public override void _Process(double delta)
    {
        _relight -= delta;
        bool relight = _relight <= 0;
        if (relight) _relight = RelightSeconds;
        foreach (var (pos, b) in _boilers)
        {
            if (relight) Build(pos, b);
            var (pressure, blowing) = Steam.ReadGauge(_client.WorksRate(pos));
            b.Plume.Emitting = blowing;
            if (System.Math.Abs(b.Shown - pressure) < 1e-4) continue;
            b.Shown = Mathf.MoveToward(b.Shown, pressure, delta * NeedleSpeed);
            Place(pos, b);
        }
        List<BlockPos>? struck = null;
        List<Vec3d>? puffed = null;
        foreach (var (pos, h) in _hammers)
        {
            if (relight) Build(pos, h);
            bool works = _client.WorksRate(pos) > 0;
            double before = h.Periods, after = before + delta * Steam.HammerStrikes;
            if (!works && before - System.Math.Floor(before) is var phase)
            {
                // Ohne Dampf oder Arbeit fährt er noch nach oben und bleibt dort stehen
                double top = System.Math.Floor(before) + SteamHammerMotion.RisesUntil;
                if (phase < SteamHammerMotion.RisesUntil) after = System.Math.Min(after, top);
                else if (phase < SteamHammerMotion.WaitsUntil) after = before;
            }
            h.Periods = after;
            if (Steam.IsHammer(h.Id) && SteamHammerMotion.Beat(after) > SteamHammerMotion.Beat(before)) (struck ??= []).Add(pos);
            if (System.Math.Floor(after - SteamHammerMotion.WaitsUntil) > System.Math.Floor(before - SteamHammerMotion.WaitsUntil))
            {
                h.Puff.Restart();
                var (x, y, z) = Models.Turn(Models.SteamWorksDir(h.Id), Models.HammerExhaust);
                (puffed ??= []).Add(pos.Offset(0, 1, 0).Center + new Vec3d(x / 16, y / 16, z / 16));
            }
            float height = RamHeight(pos, h);
            if (height == h.Y) continue;
            h.Y = height;
            Place(pos, h);
        }
        if (puffed is not null)
            foreach (var at in puffed) Exhausted?.Invoke(at);
        if (struck is not null)
            foreach (var pos in struck) Struck?.Invoke(pos);
    }

    private void Reposition()
    {
        foreach (var (pos, b) in _boilers) Place(pos, b);
        foreach (var (pos, h) in _hammers) Place(pos, h);
    }
}
