using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Was sich in der Küche bewegt (Paket Pantry): die Rösttrommel dreht sich, solange jemand kurbelt, im Kupferkessel rührt der Spatel und lehnt sonst am Rand, über allem Heißen steht Dampf. Dazu die
/// Dauerklänge der Geräte: kochendes Wasser, köchelnder Zucker, Glut unter der Trommel, die laufende Kaffeemaschine.
/// </summary>
public partial class PantryRenderer : Node3D
{
    private const float SeenFrom = 48;

    private sealed class Piece
    {
        public required ushort Id;
        public Node3D? Root;
        public MeshInstance3D? Part;
        public (int Sky, int Block) Light = (-1, 0);
        public double LookedAt = double.NegativeInfinity;
        public float Turn, Speed;
        public CpuParticles3D? Steam;
        public double SteamLookedAt = double.NegativeInfinity;
    }

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly RotorRenderer _rotors;
    private readonly Dictionary<BlockPos, Piece> _pieces = new();
    private readonly Dictionary<(bool Drum, int Sky, int Block), ArrayMesh> _meshes = new();
    private double _time;

    public required Func<Vec3d> Viewer { get; init; }

    public PantryRenderer(GameClient client, WorldRenderer renderer, RotorRenderer rotors) => (_client, _renderer, _rotors) = (client, renderer, rotors);

    /// <summary>Die Bohnen sind einmal herumgefallen.</summary>
    public event Action<Vec3d>? Tumbled;

    /// <summary>Für den Probelauf: Zahl der geführten Geräte und wie weit sich Trommel oder Spatel gedreht haben (Bogenmaß).</summary>
    public int Count => _pieces.Count;
    public float TurnAt(BlockPos pos) => _pieces.TryGetValue(pos, out var p) ? p.Turn : 0;

    /// <summary>Hat dieses Gerät bewegte Teile oder einen Dauerklang? Danach sucht <see cref="BlockWatch"/> in jedem neuen Chunk.</summary>
    public static bool Wants(ushort id) => PantryIds.IsDrum(id) || PantryIds.IsCooker(id) || PantryIds.IsBrewer(id) || PantryIds.Is(id, PantryGear.Jug) || PantryIds.Is(id, PantryGear.FermentBox);

    /// <summary>Was gerade dauerhaft klingt.</summary>
    public IEnumerable<(Sound Sound, Vec3d At, float Gain)> Sounding
    {
        get
        {
            foreach (var (pos, p) in _pieces)
                if (Noise(p.Id, Look(pos)) is { Sound: not Sound.None } n) yield return (n.Sound, pos.Center, n.Gain);
        }
    }

    private static (Sound Sound, float Gain) Noise(ushort id, int look) => PantryIds.GearOf(id) switch
    {
        PantryGear.Kettle when KettleLook.Of(look).Heat == 2 => (Sound.LoopPot, 0.9f),
        PantryGear.Moka or PantryGear.BrewerOn when BrewLook.Of(look).Runs => (Sound.LoopPot, 0.7f),
        PantryGear.RoastPan when RoastLook.Of(look) is { Count: > 0, Stage: > 0 } => (Sound.LoopEmbers, 0.8f),
        PantryGear.DrumLit => (Sound.LoopEmbers, 1),
        PantryGear.Cauldron when CauldronLook.Of(look) is { Hot: true, Stuff: CauldronStuff.Sap or CauldronStuff.Syrup or CauldronStuff.Massecuite } => (Sound.LoopSimmer, 0.8f),
        _ => (Sound.None, 0),
    };

    public override void _Ready() => _renderer.OriginShifted += Reposition;

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    public void OnChunkUnloaded(ChunkPos cp)
    {
        foreach (var pos in _pieces.Keys.Where(p => p.Chunk == cp).ToList()) Remove(pos);
    }

    public void Refresh(BlockPos pos)
    {
        ushort id = _client.World.GetBlock(pos);
        if (_pieces.TryGetValue(pos, out var had))
        {
            if (Wants(id) && PantryIds.ItemOf(had.Id) == PantryIds.ItemOf(id) && PantryIds.Facing(had.Id) == PantryIds.Facing(id))
            {
                had.Id = id; // nur angezündet, eingeschaltet oder ausgegangen
                return;
            }
            Remove(pos);
        }
        if (!Wants(id)) return;
        var p = new Piece { Id = id };
        _pieces[pos] = p;
        p.Root = new Node3D();
        AddChild(p.Root);
        Place(pos, p);
        if (!PantryIds.IsDrum(id) && !PantryIds.Is(id, PantryGear.Cauldron)) return;
        p.Part = new MeshInstance3D { CastShadow = PantryIds.IsDrum(id) ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = SeenFrom };
        p.Root.AddChild(p.Part);
    }

    private void Remove(BlockPos pos)
    {
        if (_pieces.Remove(pos, out var p)) p.Root?.QueueFree();
    }

    private void Reposition()
    {
        foreach (var (pos, p) in _pieces) Place(pos, p);
    }

    private void Place(BlockPos pos, Piece p)
    {
        if (p.Root is not null) p.Root.Transform = new Transform3D(new Basis(Vector3.Up, -PantryIds.Facing(p.Id) * Mathf.Pi / 2), _renderer.ToLocal(pos) + new Vector3(0.5f, 0, 0.5f));
    }

    private int Look(BlockPos pos) => _client.Displays.TryGetValue(pos, out var items) && items.Length > 0 ? items[0].Extra : 0;

    /// <summary>Für den Probelauf: Steht gerade Dampf über diesem Gerät?</summary>
    public bool Steams(BlockPos pos) => _pieces.TryGetValue(pos, out var p) && p.Steam is { Emitting: true };

    /// <summary>Wo es dampft (Pixel im Block, Blick nach Norden), wie breit und wie dicht; Dichte 0: gar nicht.</summary>
    private static (Vector3 At, float Wide, float Thick) SteamOf(ushort id, int look)
    {
        switch (PantryIds.GearOf(id))
        {
            case PantryGear.Kettle: return (new(15.7f, 7.2f, 8), 1, KettleLook.Of(look) is { Liters: > 0, Heat: 2 } ? 0.5f : 0);
            case PantryGear.RoastPan: return (new(8, 3.2f, 8), 7, RoastLook.Of(look) is { Count: > 0, Stage: > 0 and var stage } ? 0.08f + stage * 0.05f : 0);
            case PantryGear.DrumLit: return (new(8, 13.2f, 8), 8, RoastLook.Of(look) is { Count: > 0, Stage: > 0 and var done } ? 0.08f + done * 0.05f : 0);
            case PantryGear.Jug: return BrewLook.Of(look) is { Runs: true } ? (new(8, 11.4f, 8), 4, 0.3f) : (new(8, 11.4f, 8), 2, 0);
            case PantryGear.Moka: return (new(8, 10.4f, 8), 3, BrewLook.Of(look) is var moka && moka.Runs ? 0.4f : moka.Cups > 0 ? 0.16f : 0);
            case PantryGear.BrewerOn: return (new(8, 8.2f, 12.2f), 2, BrewLook.Of(look).Runs ? 0.3f : 0);
            case PantryGear.FermentBox: return (new(8, 11, 8), 9, FermentLook.Of(look) is { Pods: > 0, Stage: 2 or 3 } ? 0.14f : 0); // gärende Bohnen werden heiß
            case PantryGear.Cauldron:
                var c = CauldronLook.Of(look);
                return (new(8, Models.CauldronTop(c) + 0.6f, 8), 8, c.Stuff is CauldronStuff.None ? 0 : c.Hot ? c.Stuff == CauldronStuff.Charred ? 0.5f : 0.38f : c.Stuff == CauldronStuff.Drink ? 0.14f : 0);
            default: return default;
        }
    }

    private void UpdateSteam(BlockPos pos, Piece p)
    {
        if (_time < p.SteamLookedAt) return;
        p.SteamLookedAt = _time + 0.5;
        var (at, wide, thick) = SteamOf(p.Id, Look(pos));
        if (thick <= 0)
        {
            if (p.Steam is not null) p.Steam.Emitting = false; // der letzte Hauch verfliegt noch
            return;
        }
        if (p.Steam is null) p.Root!.AddChild(p.Steam = FireRenderer.KitchenSteam());
        p.Steam.Position = new Vector3(at.X / 16 - 0.5f, at.Y / 16, at.Z / 16 - 0.5f);
        p.Steam.EmissionBoxExtents = new Vector3(wide / 32, 0.01f, wide / 32);
        p.Steam.Color = new Color(1, 1, 1, thick);
        p.Steam.Emitting = true;
    }

    public override void _Process(double delta)
    {
        _time += delta;
        var eye = Viewer();
        foreach (var (pos, p) in _pieces)
        {
            bool near = (pos.Center - eye).Length < SeenFrom;
            p.Root!.Visible = near;
            if (!near) continue;
            UpdateSteam(pos, p);
            if (p.Part is not { } part) continue;
            bool drum = PantryIds.IsDrum(p.Id);
            if (_time >= p.LookedAt)
            {
                p.LookedAt = _time + 0.7;
                var light = LightSpots.Of(_client.World).At(pos.X, pos.Y, pos.Z);
                if (PantryIds.Is(p.Id, PantryGear.DrumLit)) light.Block = Math.Max(light.Block, 9); // die Glut darunter
                if (light != p.Light) part.Mesh = MeshOf(drum, p.Light = light);
            }
            int look = Look(pos);
            bool mine = _rotors.HandTurning == pos;
            bool moves = drum ? PantryIds.Is(p.Id, PantryGear.DrumLit) && (mine || RoastLook.Of(look).Turns) : mine || CauldronLook.Of(look).Stirs;
            p.Speed = Mathf.MoveToward(p.Speed, moves ? drum ? 2.6f : 3.6f : 0, (float)delta * 7);
            float before = p.Turn;
            p.Turn += p.Speed * (float)delta;
            if (drum)
            {
                part.Transform = new Transform3D(new Basis(Vector3.Right, p.Turn), new Vector3(0, 9.3f / 16, 0));
                if (RoastLook.Of(look).Count > 0 && Mathf.Floor(before / Mathf.Pi) != Mathf.Floor(p.Turn / Mathf.Pi)) Tumbled?.Invoke(pos.Center);
                continue;
            }
            var pot = CauldronLook.Of(look);
            part.Visible = pot.Stuff is CauldronStuff.Dark or CauldronStuff.Milk or CauldronStuff.Drink || pot.Stuff == CauldronStuff.None && pot.Mass > 0;
            // Das Blatt fährt im Kreis über den Boden, der Stiel lehnt dabei nach außen an den Rand
            var at = new Vector3(Mathf.Cos(p.Turn), 0, Mathf.Sin(p.Turn));
            part.Transform = new Transform3D(new Basis(Vector3.Up, -p.Turn) * new Basis(Vector3.Forward, 0.42f), at * (1.2f / 16) + new Vector3(0, 1.1f / 16, 0));
        }
    }

    private ArrayMesh MeshOf(bool drum, (int Sky, int Block) light)
    {
        if (_meshes.TryGetValue((drum, light.Sky, light.Block), out var known)) return known;
        var data = new MeshData();
        Models.Emit(data, drum ? Models.PantryDrum() : Models.PantrySpatula(), 0, 0, 0, light.Sky / 15f, light.Block / 15f);
        var mesh = new ArrayMesh();
        BlockMaterials.AddSurfaces(mesh, data);
        return _meshes[(drum, light.Sky, light.Block)] = mesh;
    }
}
