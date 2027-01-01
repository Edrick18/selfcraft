using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;
using Selfcraft.Game.Audio;
using Selfcraft.Game.Player;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Die Kulisse hinter dem Hauptmenü: der Lagerplatz aus <see cref="MenuCamp"/> in der Abenddämmerung, gezeichnet mit Blöcken, Himmel, Wasser und Feuer
/// des Spiels, aber ohne Welt und ohne Server. Gelände und Flächen entstehen im Hintergrund, <see cref="Shown"/> meldet, sobald das Bild steht. Wer
/// den Knoten freigibt, nimmt alles mit.
/// </summary>
public sealed partial class MenuScene : Node3D
{
    /// <summary>Sichtweite in Chunks: Der Dunst schluckt den Rand des kleinen Geländes.</summary>
    private const int ViewDistance = 5;

    /// <summary>So lange braucht die Kamera einmal hin und zurück (Sekunden).</summary>
    private const double Sway = 96;

    private const int UploadsPerFrame = 6;

    private readonly GameCalendar _calendar = new(48, 9) { TotalDays = 4 * 9 + 2 + 19.0 / 24 }; // ein Maiabend nach Sonnenuntergang, er vergeht nicht
    private readonly System.Collections.Concurrent.ConcurrentQueue<(ChunkPos At, WorldRenderer.Arrays Opaque, WorldRenderer.Arrays Liquid, WorldRenderer.Arrays Glass)> _meshes = new();
    private readonly System.Threading.CancellationTokenSource _gone = new();

    private SkyController _sky = null!;
    private Camera3D _camera = null!;
    private Task<MenuCamp> _building = null!;
    private Task<MeshData>? _timber;
    private MenuCamp? _camp;
    private int _waiting = -1; // so viele Chunks fehlen noch
    private WorldRenderer _renderer = null!;
    private PlayerModel? _figure;
    private BoatRig? _boat;
    private double _time;

    /// <summary>Das Bild steht: alle Flächen sind da.</summary>
    public event Action? Shown;

    public bool IsShown { get; private set; }

    /// <summary>Wie lange es bis dahin gedauert hat (Sekunden, für den Probelauf).</summary>
    public double LoadSeconds { get; private set; }

    /// <summary>Zeit der Kamerafahrt in Sekunden; der Probelauf stellt sie, um an verschiedene Stellen der Fahrt zu springen.</summary>
    public double Clock { get => _time; set => _time = value; }

    /// <summary>Das Gerüst mit dem Schriftzug, dicht vor der Kamera.</summary>
    public MenuSign Sign { get; } = new();

    public Camera3D Camera => _camera;

    public override void _Ready()
    {
        _camera = new Camera3D { Fov = 46, Near = 0.08f, Far = 400 };
        AddChild(_camera);
        _camera.AddChild(Sign);
        _camera.MakeCurrent();
        AddChild(_sky = new SkyController(ViewDistance) { OpenAir = 1 });
        MoveCamera();
        ResetMaterials();
        _timber = Task.Run(MenuSign.Build);
        _building = Task.Run(() =>
        {
            var camp = MenuCamp.Build();
            _ = Task.Run(() => Mesh(camp));
            return camp;
        });
    }

    public override void _ExitTree()
    {
        _gone.Cancel();
        BlockMaterials.SetBoatLamp(0, Vector3.Zero, Vector3.Forward, 0);
        BlockMaterials.SetBoatLamp(1, Vector3.Zero, Vector3.Forward, 0);
    }

    /// <summary>Was eine frühere Welt an den gemeinsamen Stoffen eingestellt hat und hier niemand in jedem Bild setzt.</summary>
    private static void ResetMaterials()
    {
        BlockMaterials.SetWetness(0);
        BlockMaterials.SetTide(Tide.None);
        BlockMaterials.SetAutumn(0);
        BlockMaterials.SetSeasonTint(new Color(0.36f, 0.6f, 0.22f), 0);
        BlockMaterials.SetHandLight(Vector3.Zero, 0);
        BlockMaterials.SetHulls([]);
    }

    /// <summary>
    /// Gibt her, was der Start oder die letzte Welt hinterließ: die Vorräte des Netzbaus und einige hundert Megabyte Abfall, die .NET sonst behielte, bis
    /// wieder viel Neues anfällt. Das hält alles kurz an, und jetzt sieht es niemand: Das Bild des Menüs ist noch dunkel und bewegt sich nicht.
    /// </summary>
    private void Sweep()
    {
        ulong from = Time.GetTicksUsec();
        MeshData.DropSpare();
        LightRegion.DropSpare();
        MeshBuffers.DropSpare();
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        SweepMilliseconds = (Time.GetTicksUsec() - from) / 1000.0;
    }

    /// <summary>Für den Probelauf: so lange dauerte das Aufräumen (<see cref="Sweep"/>).</summary>
    public double SweepMilliseconds { get; private set; }

    /// <summary>Alle Flächen auf einmal, auf allen Kernen bis auf zwei; im Hintergrund.</summary>
    private void Mesh(MenuCamp camp)
    {
        try
        {
            Parallel.ForEach(System.Collections.Concurrent.Partitioner.Create(camp.Shown, System.Collections.Concurrent.EnumerablePartitionerOptions.NoBuffering),
                new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, System.Environment.ProcessorCount - 2), CancellationToken = _gone.Token }, at =>
                {
                    try
                    {
                        var r = ChunkMesher.Build(camp.World, at);
                        _meshes.Enqueue((at, WorldRenderer.ToArrays(r.Opaque), WorldRenderer.ToArrays(r.Liquid), WorldRenderer.ToArrays(r.Glass)));
                    }
                    catch (Exception e)
                    {
                        // lieber eine Lücke im Wald als ein Menü, das dunkel bleibt
                        GD.PushError($"Kulisse: Chunk {at} konnte nicht gebaut werden: {e.Message}");
                        var none = WorldRenderer.ToArrays(new MeshData());
                        _meshes.Enqueue((at, none, none, none));
                    }
                });
        }
        catch (OperationCanceledException) { } // das Menü ist schon zu
    }

    public override void _Process(double delta)
    {
        _time += delta;
        if (_camp is null && _waiting < 0 && _building.IsCompleted)
        {
            if (_building.IsCompletedSuccessfully)
            {
                _camp = _building.Result;
                _waiting = _camp.Shown.Count;
                Furnish(_camp);
            }
            else
            {
                // spielen muss man immer können: dann hängen die Bretter vor dem leeren Abendhimmel
                _waiting = 0;
                GD.PushError($"Kulisse: Der Lagerplatz konnte nicht gebaut werden: {_building.Exception?.InnerException}");
            }
        }
        if (_timber is { IsCompleted: true })
        {
            if (_timber.IsCompletedSuccessfully) Sign.Raise(_timber.Result);
            else GD.PushError($"Kulisse: Das Gerüst konnte nicht gebaut werden: {_timber.Exception?.InnerException}");
            _timber = null;
        }
        // Erst wenn das Lager übernommen ist: Die ersten Flächen können schon vorher fertig sein, und wer sie dann abholte, zählte sie nicht mit
        for (int i = 0; i < UploadsPerFrame && _camp is not null && _meshes.TryDequeue(out var mesh); i++) Upload(mesh.At, mesh.Opaque, mesh.Liquid, mesh.Glass);
        _sky.Wind = Winds.At(_calendar.TotalDays + _time / 2880, 2880, 0);
        _sky.UpdateSky(_calendar);
        MoveCamera();
        Live(delta);
        if (_waiting != 0 || _timber is not null || IsShown) return;
        Sweep();
        IsShown = true;
        LoadSeconds = _time;
        Shown?.Invoke();
        if (_camp is null) return;
        // Feuer und Wind, leise und mit der eingestellten Lautstärke; die Klänge blenden sich selbst ein
        var audio = new SoundPlayer(_renderer);
        AddChild(audio);
        GetTree().CreateTimer(1.5).Timeout += () =>
        {
            if (!IsInstanceValid(audio)) return;
            audio.SetBed(Sound.LoopWind, 0.35f);
            audio.SetLoops([.. _camp.Fires.Take(1).Select(f => (Sound.LoopFire, f.Center, 0.8f, 1f))]);
        };
    }

    private void Upload(ChunkPos at, WorldRenderer.Arrays opaque, WorldRenderer.Arrays liquid, WorldRenderer.Arrays glass)
    {
        _waiting--;
        var mesh = new ArrayMesh();
        foreach (var (part, stuff) in new[] { (opaque, BlockMaterials.Opaque), (liquid, BlockMaterials.Liquid), (glass, BlockMaterials.Glass) })
        {
            if (part.Empty) continue;
            mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, part.ToGodot());
            mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, stuff);
        }
        if (mesh.GetSurfaceCount() > 0) AddChild(new MeshInstance3D { Mesh = mesh, Position = Local(at.Origin) });
    }

    // Der Ursprung von Godot liegt im Ursprung des Lagers: Weltkoordinaten sind zugleich Godots
    private static Vector3 Local(BlockPos p) => new(p.X, p.Y, p.Z);

    // ---------------- Kamera ----------------

    /// <summary>Die Kamera gleitet sehr langsam zur Seite und zurück und hebt sich dabei ein wenig; der Blick bleibt beim Lager.</summary>
    private void MoveCamera()
    {
        double a = _time / Sway * Math.PI * 2, side = 1.5 * Math.Sin(a), ahead = 0.7 * Math.Sin(a * 0.5 + 0.6);
        var forward = new Vector3((float)-Math.Cos(MenuCamp.Heading), 0, (float)Math.Sin(MenuCamp.Heading));
        var right = forward.Cross(Vector3.Up);
        var eye = right * (float)side + forward * (float)ahead + Vector3.Up * (MenuCamp.Ground + 4.2f + 0.25f * (float)Math.Sin(a * 0.7 + 1));
        var target = forward * 16 + right * 0.4f + Vector3.Up * (MenuCamp.Ground + 3.1f);
        _camera.LookAtFromPosition(eye, target, Vector3.Up);
    }

    // ---------------- Was sich bewegt ----------------

    /// <summary>Feuer, Boot, Figur und was herumsteht.</summary>
    private void Furnish(MenuCamp camp)
    {
        var renderer = _renderer = new WorldRenderer(camp.World); // zeichnet hier nichts, die Feuer und der Klang fragen ihn nur, wo eine Stelle ist
        AddChild(renderer);
        var fires = new FireRenderer(camp.World, renderer);
        AddChild(fires);
        foreach (var at in camp.Fires) fires.Refresh(at);
        Kindle(camp, fires);

        foreach (var (at, items) in camp.Goods)
        {
            var light = LightRegion.At(camp.World, at.X, at.Y, at.Z);
            var data = new MeshData();
            ushort block = camp.World.GetBlock(at);
            if (Larder.IsDryRack(block)) Models.EmitDrying(data, block, items, light.Sky / 15f, light.Block / 15f, 1);
            else Models.Emit(data, Models.Shown(block, items), 0, 0, 0, light.Sky / 15f, light.Block / 15f);
            var mesh = new ArrayMesh();
            BlockMaterials.AddSurfaces(mesh, data);
            AddChild(new MeshInstance3D { Mesh = mesh, Position = Local(at) });
        }

        _boat = new BoatRig(BoatKind.RowBoat);
        var (x, z, yaw) = camp.Boat;
        double water = Waters.SurfaceAt(camp.World, x, WorldConstants.SeaLevel + 0.5, z) ?? WorldConstants.SeaLevel + 1;
        _boat.Node.Position = new Vector3((float)x, (float)(water - _boat.Def.Draft), (float)z);
        _boat.Node.Rotation = new Vector3(0, (float)yaw, 0);
        var shine = LightRegion.At(camp.World, (int)Math.Floor(x), WorldConstants.SeaLevel + 1, (int)Math.Floor(z));
        _boat.SetLight(shine.Sky, shine.Block);
        AddChild(_boat.Node);
        Lantern(_boat.Node.Position + new Vector3(0, 1.1f, 0));

        foreach (var a in camp.Animals)
        {
            if (AnimalRig.Create(a.Kind, 0) is not { } rig) continue;
            var at = new Vector3((float)a.X, (float)camp.FloorAt(a.X, a.Z), (float)a.Z);
            rig.Node.Position = at;
            rig.Node.Rotation = new Vector3(0, (float)a.Yaw, 0);
            AddChild(rig.Node);
            _animals.Add((rig, LightRegion.At(camp.World, (int)Math.Floor(a.X), (int)at.Y, (int)Math.Floor(a.Z))));
        }

        if (Furniture.SeatOf(camp.World.GetBlock(camp.Seat)) is { } seat)
        {
            var feet = Furniture.SitFeet(camp.Seat, seat, camp.Facing);
            _figure = new PlayerModel(GameSettings.Look) { Position = new Vector3((float)feet.X, (float)feet.Y, (float)feet.Z), Rotation = new Vector3(0, -camp.Facing * Mathf.Pi / 2, 0) };
            _seat = seat;
            Clothe();
            AddChild(_figure);
        }
    }

    private readonly List<(AnimalRig Rig, (int Sky, int Block) Light)> _animals = [];
    private SeatDef _seat = null!;

    /// <summary>Die Figur am Feuer trägt das Aussehen des Spielers.</summary>
    public void Dress()
    {
        _figure?.Apply(GameSettings.Look);
        Clothe();
    }

    /// <summary>Hemd, Beinlinge und Stiefel aus der ersten Zeit: Es ist ein kühler Abend.</summary>
    private void Clothe()
    {
        if (_figure is null) return;
        var worn = new ushort[ArmorRules.Slots];
        foreach (ushort id in (ushort[])[ItemIds.LinenShirt, ItemIds.FurLeggings, ItemIds.FurBoots]) worn[ArmorRules.SlotOf(id)] = id;
        _figure.SetWorn(worn);
        _figure.PoseChair(_seat, true); // baut die Arme um, danach erst der Feuerschein
        Warm(_figure);
    }

    private void Live(double delta)
    {
        _boat?.Apply(new BoatLook(_boat.Def.Steps.Length, 0, BoatFlags.None, 0, 0.12f, 0, 0, 0, (float)_sky.Wind.Strength), delta);
        Flicker();
        for (int i = 0; i < _animals.Count; i++)
        {
            var (rig, light) = _animals[i];
            rig.Animate(0, 0, delta, _time + i * 7.7, 11 + i * 5, 0);
            rig.SetLight(light.Sky / 15f, light.Block / 15f * _flame, false, delta);
        }
        _figure?.PoseChair(_seat, true);
    }
}
