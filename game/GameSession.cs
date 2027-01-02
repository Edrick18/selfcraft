using System.Linq;
using Selfcraft.Core.Audio;
using Selfcraft.Game.Audio;
using System;
using System.Collections.Concurrent;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Selfcraft.Game.Player;
using Selfcraft.Game.Ui;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>
/// Eine laufende Welt: Verbindung zum Server, Darstellung, eigener Spieler, andere Spieler und Anzeige.
/// Beim Spielen allein gehört der unsichtbare Server dazu und wird hier mit beendet.
/// </summary>
public partial class GameSession : Node3D
{
    private readonly Main _main;
    private readonly GameClient _client;
    private readonly GameServer? _server;
    private readonly ConcurrentQueue<string> _serverLog = new();
    private WorldRenderer _renderer = null!;
    private FarRenderer _far = null!;
    private FarRain _farRain = null!; // Regen und Schnee in der Ferne
    private PlayerController _player = null!;
    private RemotePlayers _others = null!;
    private Hud _hud = null!;
    private InventoryScreen _inventory = null!;
    private WorkScreen _work = null!;
    private AnvilPicker _smith = null!;
    private WorkModeMenu _workModes = null!;
    private PauseMenu _pause = null!;
    private LexiconScreen _lexicon = null!;
    private SoundPlayer _audio = null!;
    private Ambient _ambient = null!;
    private Creatures _creatures = null!;

    /// <summary>Für den Probelauf: die Klänge dieser Welt.</summary>
    public SoundPlayer Audio => _audio;
    private SkyController _sky = null!;
    private EntityRenderer _entities = null!;
    private WorkpieceRenderer _workpieces = null!;
    private RotorRenderer _rotors = null!;
    private SprinklerRenderer _sprinklers = null!;
    private FireRenderer _fires = null!;
    private readonly BlockWatch _watch = new(); // sucht in neuen Chunks, was ein eigenes Teil braucht
    private RoomSmokeRenderer _roomSmoke = null!;
    internal RoomSmokeRenderer RoomSmoke => _roomSmoke;
    private DisplayRenderer _displays = null!;
    private CrafterRenderer _crafters = null!; // Denkendes Lager: Portal und Werkstücke der Fertiger
    private AnvilRenderer _anvils = null!;
    private ParticleRenderer _particles = null!;
    private SmallLifeRenderer _smallLife = null!;
    private ShoalRenderer _shoals = null!;
    private AnglingRenderer _angling = null!;
    public AnglingRenderer AnglingShown => _angling;
    private WeatherRenderer _weather = null!;
    private double _boardTimer;
    private bool _loaded;
    private bool _shutDown;
    private string? _disconnectReason;

    // Für den Probelauf (Probe.cs)
    public GameClient Client => _client;
    public GameServer? Server => _server;
    public PlayerController Player => _player;
    public WorldRenderer Renderer => _renderer;
    public FarRenderer FarLand => _far;
    public FarRain FarRain => _farRain;
    public SkyController Skies => _sky;
    public RemotePlayers Others => _others;
    public EntityRenderer Entities => _entities;
    public WorkpieceRenderer Workpieces => _workpieces;
    public RotorRenderer RotorView => _rotors;
    private WireRenderer _wires = null!;
    private RopeRenderer _ropes = null!;
    public WireRenderer WireView => _wires;
    private EstateRenderer _estate = null!;
    public EstateRenderer EstateView => _estate;
    public FireRenderer FireView => _fires;
    public DisplayRenderer DisplayView => _displays;
    public CrafterRenderer CrafterView => _crafters;
    public AnvilRenderer AnvilView => _anvils;
    private SolderRenderer _solder = null!;
    public SolderRenderer SolderView => _solder;
    public ParticleRenderer Particles => _particles;
    public SmallLifeRenderer SmallLife => _smallLife;
    public ShoalRenderer Shoals => _shoals;
    public SprinklerRenderer Sprinklers => _sprinklers;
    public WeatherRenderer Weather => _weather;
    public Hud Hud => _hud;
    public InventoryScreen InventoryScreen => _inventory;
    public WorkScreen WorkScreen => _work;
    public AnvilPicker AnvilPicker => _smith;
    public WorkModeMenu WorkModeMenu => _workModes;
    public LexiconScreen LexiconScreen => _lexicon;
    public bool Loaded => _loaded;

    public GameSession(Main main, GameClient client, GameServer? server)
    {
        _main = main;
        _client = client;
        _server = server;
        Lexicon.Rules = client.Rules;
        ShroomLore.Shown = client.Shrooms;
        ArmorUi.Guns = client.Guns;
        ArmorUi.Books = client.BookHeads; // Paket Writing: Titel der Bücher
        if (_server is not null) _server.Log += line => _serverLog.Enqueue(line);
    }

    /// <summary>Für den Probelauf: jeder erlittene Schaden mit Ursache.</summary>
    public System.Collections.Generic.List<string> HurtLog { get; } = [];

    public override void _Ready()
    {
        _client.WishViewDistance(GameSettings.ViewDistance);
        _sky = new SkyController(_client.ViewDistance);
        AddChild(_sky);

        _renderer = new WorldRenderer(_client.World);
        AddChild(_renderer);
        AddChild(_far = new FarRenderer(_client, _renderer));
        AddChild(_farRain = new FarRain(_client, _renderer));
        _others = new RemotePlayers(_renderer, _client.World, _client.Builds) { Guns = _client.Guns };
        AddChild(_others);
        AnimalMeshes.Prepare();
        _ = System.Threading.Tasks.Task.Run(() =>
        {
            DrawPickerIcons(); // GameSession.Warm.cs
            Selfcraft.Core.Meshing.ModePictures.Prepare();
            Selfcraft.Core.Meshing.BodyIcons.Prepare();
        });
        _entities = new EntityRenderer(_client, _renderer);
        AddChild(_entities);
        _workpieces = new WorkpieceRenderer(_client, _renderer);
        AddChild(_workpieces);
        _rotors = new RotorRenderer(_client.World, _renderer);
        AddChild(_rotors);
        _sprinklers = new SprinklerRenderer(_client.World, _renderer);
        AddChild(_sprinklers);
        _fires = new FireRenderer(_client.World, _renderer);
        AddChild(_fires);
        _roomSmoke = new RoomSmokeRenderer(_client.World, _renderer);
        AddChild(_roomSmoke);
        // in der Außenansicht enden Draht, Leine und Schnur an der eigenen Figur
        _wires = new WireRenderer(_client, _renderer) { Hand = () => (_player.SeenFromOutside ? _mirror.LeadHand(_client.PlayerId) : null) ?? _player.WireHand };
        _entities.HandOf = id => id != _client.PlayerId ? _others.HandAt(id) : (_player.SeenFromOutside ? _mirror.HandAt(id) : null) ?? _player.LineHand;
        _entities.LeadHandOf = id => id != _client.PlayerId ? _others.LeadHand(id) : (_player.SeenFromOutside ? _mirror.LeadHand(id) : null) ?? _player.WireHand;
        AddChild(_wires);
        AddChild(_ropes = new RopeRenderer(_client, _renderer) { Hand = _wires.Hand }); // Paket Homeware
        AddChild(_beams = new BeamRenderer(_client, _renderer) { Aim = () => _player.BeamAim(_player.Target)?.At ?? _player.WireHand }); // Paket Handcraft
        _estate = new EstateRenderer(_client, _renderer);
        AddChild(_estate);
        _displays = new DisplayRenderer(_client, _renderer);
        AddChild(_displays);
        _crafters = new CrafterRenderer(_client, _renderer);
        AddChild(_crafters);
        _anvils = new AnvilRenderer(_client, _renderer);
        AddChild(_anvils);
        _solder = new SolderRenderer(_client, _renderer);
        AddChild(_solder);
        AddChild(_drill = new DrillRenderer(_client, _renderer)); // GameSession.CoreDrill.cs
        ConnectGin(); // GameSession.Gin.cs
        _player = new PlayerController(_client, _renderer);
        AddChild(_player);
        // nach dem Spieler: So folgt die eigene Figur in der Außenansicht im selben Bild (GameSession.Extras.cs)
        _mirror = new RemotePlayers(_renderer, _client.World, _client.Builds) { Guns = _client.Guns, Lines = _client, Exact = true, ShowLabels = false, SwingOf = _ => _player.HeldSwing };
        AddChild(_mirror);
        _player.Mirror = _mirror;
        ConnectBoats(); // GameSession.Boats.cs
        _audio = new SoundPlayer(_renderer);
        AddChild(_audio);
        _player.Audio = _audio;
        _ambient = new Ambient(_audio) { Listener = () => _player.WorldPosition, Turning = at => _rotors.SpeedAt(at) };
        _ambient.Sources.Add(() => _rotors.Running.Select(m => (Sounds.Machine(m.Id), m.Pos.Center, 1f)));
        _ambient.Sources.Add(() => _fires.Burning.Select(f => (Sounds.Machine(f.Id), f.Pos.Center, 1f))); // die Dampfmaschine
        _ambient.Sources.Add(() => _fires.Burning.Select(f => (Sounds.Spot(f.Id), f.Pos.Center, 1f)));
        _ambient.Sources.Add(() => Sounds.Hums(_client.World, _player.WorldPosition.ToBlockPos()).Select(at => (Sound.LoopHum, at, 1f)));
        _ambient.Sources.Add(() => _sprinklers.Places.Select(p => (Sound.LoopSpray, p.Center, 1f)));
        _ambient.Sources.Add(() => _estate.Sounding);
        _ambient.Sources.Add(() => BoilingPots());
        AddChild(_ambient);
        ConnectWorks(); // GameSession.Works.cs
        ConnectSteam(); // GameSession.SteamWorks.cs
        ConnectStainless(); // GameSession.Stainless.cs
        ConnectIcebox(); // GameSession.Icebox.cs
        ConnectMachineTools(); // GameSession.MachineTools.cs
        _watch.Add(RotorRenderer.Wants, _rotors.Refresh);
        _watch.Add(SprinklerRenderer.Wants, _sprinklers.Refresh);
        _watch.Add(EstateRenderer.Wants, _estate.Refresh);
        _watch.Add(SteamRenderer.Wants, _steam.Refresh);
        _watch.Add(StainlessRenderer.Wants, _stainless.Refresh);
        _watch.Add(IceboxRenderer.Wants, _iceboxes.Refresh);
        _watch.Add(MachineToolRenderer.Wants, _machineTools.Refresh);
        ConnectHouse(); // GameSession.House.cs
        ConnectVariants(); // GameSession.Variants.cs
        _watch.Add(FireRenderer.Wants, _fires.Refresh);
        _creatures = new Creatures(_audio, _client) { Listener = () => _player.WorldPosition, Night = () => _sky.Daylight < 0.35f };
        AddChild(_creatures);
        _entities.Stepped += _creatures.Stepped;
        _others.Stepped += (at, armor, gain, pitch) =>
        {
            var (ground, rustle) = Sounds.Underfoot(_client.World, at);
            _audio.Play(Sounds.Step(ground), at, gain, pitch);
            if (rustle) _audio.Play(Sound.StepLeaves, at, 0.6f * gain, pitch);
            if (armor.Sound != Sound.None) _audio.Play(armor.Sound, at + new Vec3d(0, 1, 0), armor.Gain * gain, pitch);
        };
        _particles = new ParticleRenderer(_client, _renderer);
        _workpieces.Shed = _particles.OnFlaked;
        AddChild(_particles);
        AddChild(_springSteam = new SpringSteamRenderer(_client.World, _renderer) { Viewer = () => _player.WorldPosition }); // Content/Modes
        ParticleRenderer.Boats = _particles; // Tropfen und Gischt der Boote
        AddChild(_smallLife = new SmallLifeRenderer(_client, _renderer) { Eye = () => _player.Body.Eye }); // Jungfische, Wasserläufer, Libellen, Blasen
        AddChild(_shoals = new ShoalRenderer(_client, _renderer) { Eye = () => _player.Body.Eye, Look = () => _player.Body.LookDirection, Swims = () => _player.Body.InWater }); // große Schwärme
        ConnectFalling(); // GameSession.Falling.cs
        AddChild(_angling = new AnglingRenderer(_client, _renderer, _particles, _audio) { TipOf = id => id != _client.PlayerId ? _others.RodTipAt(id) : (_player.SeenFromOutside ? _mirror.RodTipAt(id) : null) ?? _player.RodTip, OwnRod = () => _player.Rod });
        _others.Lines = _client;
        _weather = new WeatherRenderer(_client, _renderer); // Grafik-Plan, Teil 9
        AddChild(_weather);
        ConnectNature(); // GameSession.Nature.cs
        ConnectMusic(); // GameSession.Music.cs
        _entities.MonsterFell += _particles.OnMonsterFell;
        _entities.MonsterSmokes += _particles.OnMonsterSmokes;
        _entities.ThornGone += at => _particles.OnThornHusks(at, 6);
        _entities.FishSplashed += _particles.OnFishSplash;
        _entities.FrogPlopped += at => _audio.Play(Sound.FrogPlop, at);
        _entities.BigSplashed += (at, force) => _audio.Play(force > 0.5f ? Sound.BigSplash : Sound.FishJump, at, Math.Min(1.6f, 0.6f + force)); // Delfin und Robbe schwer, die Möwe leicht
        _entities.SoilThrown += _particles.OnSoilThrown;
        _solder.Touched += _particles.OnSoldered;
        _player.Bounced += _particles.OnBounced;
        _player.AnvilStruck += OnAnvilStruck;
        // Amboss-Umbau, Teil G: der Kopf fällt bis auf das Stück (oder die leere Bahn)
        _rotors.HelveDrop = (pos, id) =>
        {
            var anvil = PowerNet.HammerAnvil(pos, id);
            if (!Selfcraft.Core.World.Anvils.Is(_client.World.GetBlock(anvil))) return 0;
            return Selfcraft.Core.Meshing.Models.HelveDrop(_client.Anvils.TryGetValue(anvil, out var v) ? v.Voxels : []);
        };
        // Amboss-Umbau, Teil G: Funken auch beim Hammerwerk, aber nur, wenn es wirklich arbeitet
        _rotors.HelveStruck += (pos, id) =>
        {
            var anvil = PowerNet.HammerAnvil(pos, id);
            if (_client.HammerState(pos) != Selfcraft.Core.Items.TripState.Works)
            {
                _audio.Play(Sound.PlaceWood, anvil.Center, 1.2f, 0.8f); // fällt leer: nur ein dumpfes Holzklopfen
                return;
            }
            _audio.Play(Sound.HammerStrike, anvil.Center);
            _particles.OnHammerStruck(anvil, _anvils.GlowsAt(anvil));
            HammerSparks++;
        };
        // Handmühle: Mehlstaub, solange sie dreht und Mahlgut im Auge liegt
        _rotors.Trodden = pos => _client.Displays.TryGetValue(pos, out var shown) && Blowing.View(shown).Moving;
        _rotors.BellowsBlew += pos => _audio.Play(Sound.Breath, pos.Center);
        _rotors.QuernTurned += (pos, rubs) =>
        {
            bool grinds = _client.Displays.TryGetValue(pos, out var shown) && shown.Length > 0 && !shown[0].IsEmpty;
            if (rubs) _audio.Play(Sound.Grind, pos.Center, grinds ? 1 : 0.45f, grinds ? 1 : 1.25f); // leer läuft der Stein leiser
            if (!grinds) return;
            var here = _player.WorldPosition;
            double dx = pos.X - here.X, dy = pos.Y - here.Y, dz = pos.Z - here.Z;
            if (dx * dx + dy * dy + dz * dz > 24 * 24) return;
            var made = Selfcraft.Core.Items.Mechanics.RecipeFor(ContainerKind.Mill, shown![0].Id)?.Output ?? 0;
            _particles.OnQuernTurned(pos, made == Selfcraft.Core.Items.ItemIds.FlintPowder ? ((byte)186, (byte)183, (byte)176)
                : made == Selfcraft.Core.Items.ItemIds.Salt ? ((byte)246, (byte)246, (byte)248) : ((byte)238, (byte)230, (byte)206));
            QuernPuffs++;
        };
        // Wasserrad: Spritzer, wo Schaufeln eintauchen, Tropfen, wo sie auftauchen (nur in der Nähe)
        _rotors.PaddleCrossed += (x, y, z, entering) =>
        {
            var here = _player.WorldPosition;
            double dx = x - here.X, dy = y - here.Y, dz = z - here.Z;
            if (dx * dx + dy * dy + dz * dz > 32 * 32) return;
            _particles.OnPaddle(x, y, z, entering);
            if (entering) _audio.Play(Sound.Paddle, new Vec3d(x, y, z));
            PaddleSplashes++;
        };
        // Schritt 6: ein laufendes Förderband trägt den Spieler, so schnell wie der Zeichner den Riemen laufen lässt
        _player.Body.Ground = p => Belt.CellUnder(_client.World, p) is { } lane ? Belt.Carry(_client.World.GetBlock(lane), _rotors.BeltSpeedAt(lane) ?? 0) : (0, 0);
        // Stufe 3: dazu nach der genauen Stelle (Neigung und Rundung der Fläche bestimmen, wie viel vom Tempo waagerecht ankommt)
        _player.Body.Rider = p => Belt.CarryUnder(_client.World, p, lane => _rotors.BeltSpeedAt(lane) ?? 0);

        _hud = new Hud { Builds = _client.Builds };
        AddChild(_hud);
        ConnectOreNote(); // GameSession.OreNote.cs
        _hud.UpdateHotbar(_client.Inventory, _client.OffHand);
        _hud.ChatSubmitted += SubmitChat; // GameSession.Extras.cs
        _hud.RespawnPressed += _client.Respawn;
        _hud.LeavePressed += TryLeave; // GameSession.Pause.cs

        _inventory = new InventoryScreen(_client);
        AddChild(_inventory);
        _work = new WorkScreen(_client);
        AddChild(_work);
        ConnectDrill();
        ConnectSigns();
        _smith = new AnvilPicker(_client);
        AddChild(_smith);
        _workModes = new WorkModeMenu();
        AddChild(_workModes);
        ConnectGuns(); // GameSession.Guns.cs
        ConnectMap(); // GameSession.Map.cs
        _workModes.Chosen += _player.ChooseWorkMode;
        _player.WorkMenuRequested += _workModes.Open;
        _player.Noted += text => _hud.AddChat(ChatKind.Reply, text); // Flugart (Kreativmodus)

        _pause = new PauseMenu(canOpenToOthers: _server is not null)
        {
            Visible = false, WorldName = _client.WorldName, CanChangeRules = _client.IsAdmin, Rules = () => _client.Rules, ViewLimit = _client.ViewLimit, FarLimit = _client.FarLimit,
        };
        _pause.Resume += () => SetPaused(false);
        _pause.Quit += TryLeave;
        _pause.Warning = SafetyWarning;
        ConnectOpening(); // GameSession.Open.cs
        _pause.Command += _client.SendChat;
        _pause.MapAllowed = () => _client.MapAllowed;
        _pause.MapPageShown += on => _mini.KeepInFront = on;
        AddChild(_pause);

        // Lexikon (Taste H): nach den anderen Fenstern, damit es Esc als Erstes bekommt
        _lexicon = new LexiconScreen();
        AddChild(_lexicon);
        _lexicon.CloseRequested += () => CloseLexicon();
        _inventory.OpenLexicon = OpenLexicon;
        _inventory.UseBehind = _player.OpenBeside;
        _inventory.Where = () => _player.WorldPosition;
        _inventory.Dismissed = RecaptureAfterWindows;
        _pause.LexiconRequested += () => OpenLexicon(null);
        ConnectExtras(); // GameSession.Extras.cs
        ConnectComfort(); // GameSession.Comfort.cs
        ConnectPhoto(); // GameSession.Photo.cs
        ConnectStudio(); // content/Writing.Studio.cs
        ConnectHimmel(); // GameSession.Himmel.cs
        ConnectTogether(); // GameSession.Together.cs
        ConnectPad(); // GameSession.Pad.cs

        MouseCapture.Capture();
        DisplayServer.WindowSetTitle($"Selfcraft – {_client.WorldName}");
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!MouseCapture.Accepts(e)) return;
        if (_telescope.Takes(e) || PhotoMouse(e) || FinderMouse(e)) GetViewport().SetInputAsHandled(); // GameSession.Himmel.cs, GameSession.Photo.cs
        else if (KeyMap.IsPress(e)) Press(e);
        else if (KeyMap.Repeated(GameAction.Drop, e) && _inventory.IsOpen && !_lexicon.IsOpen && !_hud.ChatOpen) _inventory.PressKey(e); // gehalten: weiter wegwerfen
    }

    /// <summary>Über einem offenen Fenster nimmt die Oberfläche die Maustasten an sich; die mittlere und die seitlichen kommen deshalb schon hier dran.</summary>
    public override void _Input(InputEvent e)
    {
        if (!MouseCapture.Accepts(e)) return;
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Middle or MouseButton.Xbutton1 or MouseButton.Xbutton2 }
            && (_inventory.IsOpen || _lexicon.IsOpen) && !_pause.Visible) Press(e);
        else if (_hud.ChatOpen && KeyMap.Pressed(GameAction.ChatWindow, e)) // Tab schluckt das Eingabefeld, darum schon hier
        {
            _hud.CloseChat();
            GetViewport().SetInputAsHandled();
        }
        else if (!_hud.ChatOpen && MacroKey(e)) GetViewport().SetInputAsHandled();
    }

    /// <summary>Eine gedrückte Taste oder Maustaste (Belegungen: <see cref="KeyMap"/>). Tasten gehören oft ganz dem, was offen ist; Maustasten nur, wenn sie etwas tun.</summary>
    private void Press(InputEvent e)
    {
        var key = e as InputEventKey;
        var code = key?.PhysicalKeycode ?? Key.None;
        if (PhotoKey(e) || FinderKey(e)) // GameSession.Photo.cs, content/Writing.Studio.cs
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (_hud.ChatOpen)
        {
            if (key is null) return;
            if (code == Key.Escape) _hud.CloseChat();
            GetViewport().SetInputAsHandled();
            return;
        }
        string? typed = ChatStart(e); // GameSession.Extras.cs
        bool chat = typed is not null;
        // Nach dem letzten Leben gehen noch Pausenmenü und Chat: Dort bekommt man wieder welche
        bool last = _hud.LivesOver && (code == Key.Escape || chat);
        if (_hud.DeathVisible && !_pause.Visible && !last)
        {
            if (key is not null) GetViewport().SetInputAsHandled();
            return;
        }
        if (_signWindow.IsOpen && !_lexicon.IsOpen) return; // dort wird geschrieben
        if (WritingOpen && !_lexicon.IsOpen) return; // Buch oder Wegweiser: ebenso
        if (TradeOpen && !_lexicon.IsOpen && !KeyMap.Pressed(GameAction.Lexicon, e)) return; // am Tresen: nur das Lexikon geht noch
        bool help = KeyMap.Pressed(GameAction.Lexicon, e);
        if (_macros.IsOpen && !_lexicon.IsOpen) // dort wird geschrieben; die eigene Taste schließt es wieder
        {
            if (KeyMap.Pressed(GameAction.Macros, e)) _macros.RequestClose();
            if (key is not null) GetViewport().SetInputAsHandled();
            return;
        }
        if (_lexicon.IsOpen)
        {
            if (help) CloseLexicon(); // Esc nimmt das Lexikon selbst an
            if (help || key is not null) GetViewport().SetInputAsHandled();
            return;
        }
        if (help && _loaded)
        {
            OpenLexicon(HelpTarget());
            GetViewport().SetInputAsHandled();
            return;
        }
        if (_inventory.IsOpen)
        {
            if (code == Key.Escape) SetInventoryOpen(false);
            else if (KeyMap.Pressed(GameAction.Inventory, e)) SetMainOpen(!_inventory.MainOpen);
            else if (KeyMap.Pressed(GameAction.Character, e, BindWhere.Window)) SetCharacterOpen(!_inventory.CharacterOpen);
            else if (!_inventory.PressKey(e) && key is null) return; // InventoryScreen.Mouse.cs
            GetViewport().SetInputAsHandled();
            return;
        }
        if (!_pause.Visible && MapKey(e) || _map.IsOpen && key is not null)
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (KeyMap.Pressed(GameAction.Inventory, e) && !_pause.Visible && _loaded && !_client.Spectator)
        {
            SetInventoryOpen(true);
            GetViewport().SetInputAsHandled();
            return;
        }
        // Im Boot wechselt dieselbe Taste den Platz (PlayerController.Boat.cs)
        if (!_player.InBoat && KeyMap.Pressed(GameAction.Character, e) && !_pause.Visible && _loaded && !_client.Spectator)
        {
            SetCharacterOpen(true);
            GetViewport().SetInputAsHandled();
            return;
        }
        if (code == Key.Escape)
        {
            if (!_pause.Back()) SetPaused(!_pause.Visible);
            GetViewport().SetInputAsHandled();
        }
        else if (!_pause.Visible && _loaded && chat)
        {
            _hud.OpenChat(typed!);
            GetViewport().SetInputAsHandled();
        }
        else if (!_pause.Visible && _loaded && ViewKey(e)) GetViewport().SetInputAsHandled(); // GameSession.Extras.cs
        else if (!_pause.Visible && _loaded && KeyMap.Pressed(GameAction.InfoBoard, e))
        {
            GameSettings.Set(GameOptions.InfoBoard, GameSettings.InfoBoardShown ? 0 : 1);
            _boardTimer = 0; // gleich zeigen
        }
        else if (KeyMap.Pressed(GameAction.Debug, e))
        {
            _hud.DebugVisible = !_hud.DebugVisible;
        }
    }

    public override void _Process(double delta)
    {
        while (_serverLog.TryDequeue(out var line)) GD.Print("[Server] " + line);
        if (StandsStill(delta)) return; // GameSession.Pause.cs

        _client.AdvanceTime(delta);
        _cry = 0;
        _client.Poll(HandleEvent);
        if (_cry > 0 && !_client.IsDead) _audio.PlayOwn(Sound.PlayerHurt, _cry); // wer daran stirbt, ist schon zu hören (Sound.PlayerDeath vom Server)
        _hud.SetSleeping(_client.Sleeping is not null, $"Du schläfst … {_client.Calendar.ClockText} Uhr");
        if (_disconnectReason is not null)
        {
            LeaveWorld("Verbindung zum Server verloren: " + _disconnectReason);
            return;
        }

        MoveBoats(delta);
        _renderer.Update(_player.WorldPosition);
        LightSpots.Of(_client.World).Step(delta); // Licht an Rädern, Zeigern und Schildern
        _far.Update(_player.WorldPosition, delta);
        StepFalling(delta);
        StepMap(delta);
        _rotors.HandTurning = _player.GrindingAt;

        if (!_loaded)
        {
            var feet = _player.WorldPosition.ToBlockPos();
            // Fertig, wenn der Chunk an den Füßen und der darunter gebaut sind. Wer in einem Boot sitzt oder schwebt, hat um sich vielleicht nur Luft.
            var here = feet.Chunk;
            _loaded = _windowsWarm && _renderer.IsMeshed(here) && (here.Y <= 0 || _renderer.IsMeshed(here.Offset(0, -1, 0)));
            _hud.SetLoading(!_loaded);
        }
        FollowOptions(); // GameSession.Options.cs
        WarmWindows(); // GameSession.Warm.cs
        _player.ControlsActive = _loaded && !_hud.ChatOpen && !WindowOpen;
        LetWalk(); // GameSession.Windows.cs
        bool under = EyeUnderwater();
        if (under && WaterView.At(_client.World, ViewEye) is var water) _sky.Water = _sky.Underwater ? _sky.Water.Toward(water, (float)System.Math.Min(1, delta * 1.5)) : water;
        _sky.Underwater = under;
        // Im Trüben und tief in Höhlen, von wo kein Gang mehr auf ferne Täler hinausführt, kostet das Fernland nur
        _far.Visible = !under && !_far.HiddenForTest && (_openAir > 0.02f || ViewEye.Y > WorldConstants.SeaLevel - 16);
        _roomSmoke.Step(delta, _client.Stats?.Smoke ?? 0, _player.WorldPosition + new Vec3d(0, Selfcraft.Core.Physics.PlayerBody.EyeHeight, 0));
        _sky.ForestCover = ForestCover(delta);
        _sky.OpenAir = _openAir;
        _sky.Roofed = _roofed;
        _weather.Underwater = _sky.Underwater;
        _weather.Daylight = _sky.Daylight;
        if (GetViewport().GetCamera3D() is { } weatherCam) _weather.Step(delta, weatherCam.GlobalPosition);
        _sky.Overcast = _weather.Overcast;
        _sky.Precipitation = _weather.Precipitation;
        _sky.SnowShare = _weather.SnowShare;
        (_sky.Haze, _sky.Aurora, _sky.FrontPull) = (_weather.Haze, _weather.Aurora, _farRain.Pull); // Paket Weather
        StepHimmel(delta); // GameSession.Himmel.cs
        _shoals.Underwater = _sky.Underwater;
        (_smallLife.Underwater, _smallLife.Daylight, _smallLife.Rain) = (_sky.Underwater, _sky.Daylight, _weather.Precipitation);
        _sky.Flash = _weather.Flash;
        _sky.Wind = _client.Wind;
        StepPhoto(delta); // GameSession.Photo.cs
        StepStudio(delta); // content/Writing.Studio.cs
        _sky.UpdateSky(ShownCalendar);
        BlockMaterials.SetTide(_client.World.Tide); // Ebbe und Flut
        if (GetViewport().GetCamera3D() is { } rainCam)
            _farRain.Step(delta, rainCam.GlobalPosition, _sky, _far.Visible ? _far.Distance : 0, _sky.Underwater, GameSettings.Options.On(GameOptions.Clouds),
                !_sky.Underwater && (_openAir > 0.02f || ViewEye.Y > WorldConstants.SeaLevel - 16));
        _entities.Daylight = _sky.Daylight;
        _entities.HandLights.Clear();
        if (_player.HandLightLevel() is > 0 and var held) _entities.HandLights.Add((_player.WorldPosition, held));
        _others.AddHandLights(_entities.HandLights);
        AddBalloonFires(_entities.HandLights); // content/Travel.cs
        _entities.ShowMountLanterns(_player.WorldPosition); // Content/Riding
        _others.Daylight = _sky.Daylight;
        _workpieces.Daylight = _sky.Daylight;
        _anvils.Daylight = _sky.Daylight;
        _displays.Daylight = _sky.Daylight;
        Games.Daylight = _sky.Daylight; // Paket Games
        _signs.Daylight = _sky.Daylight;
        _anvils.ShowAim(_player.Bare ? null : _player.StrikeAim);
        _solder.Aim = _player.SolderAim;
        StepGuns();
        _particles.Daylight = _sky.Daylight;
        _sprinklers.Daylight = _sky.Daylight;
        StepHouse(delta);
        StepLeisure();
        DyeWorksView.Daylight = _sky.Daylight;
        _works.Daylight = _sky.Daylight;
        _rolling.Daylight = _sky.Daylight;
        StepHives(); // GameSession.Hives.cs
        if (_loaded) _particles.Step(delta, _player);
        StepOreNote(delta);
        UpdateSeasonTint();
        _boardTimer -= delta;
        if (_boardTimer <= 0)
        {
            _boardTimer = 0.5;
            UpdateBoard(); // GameSession.Board.cs
        }
        _hud.SetBreakProgress(Math.Max(Math.Max(Math.Max(_player.BreakProgress, _player.EatProgress), Math.Max(_player.ButcherProgress, _player.TendProgress)), Math.Max(Math.Max(_player.PanProgress, _player.IgniteProgress), Math.Max(Math.Max(_player.DrawProgress, _player.WoolProgress), Math.Max(_player.KilnProgress, _player.BowlProgress)))));

        StepLookAt(delta);
        StepExtras(); // GameSession.Extras.cs
        StepTogether(delta); // GameSession.Together.cs
        StepTouch(delta); // GameSession.Touch.cs

        // Auswahl in der Schnellleiste (Mausrad, 1–9) sofort zeigen; das ändert das Inventar nicht und kommt nicht vom Server.
        if (_client.Inventory.Selected != _hudSelected)
        {
            _hudSelected = _client.Inventory.Selected;
            _hud.UpdateHotbar(_client.Inventory, _client.OffHand);
            ShowSelectedName();
        }

        if (_hud.DebugVisible)
        {
            var p = _player.WorldPosition;
            var b = _player.Body;
            string target = _player.Target is { } t ? $"{BlockRegistry.Get(_client.World.GetBlock(t.Block)).Name}{(_client.Rules.AllowCoordinateHud ? $" {t.Block}" : "")}" : "–";
            _hud.SetDebugText(
                $"{Engine.GetFramesPerSecond()} Bilder/s\n" +
                (_client.Rules.AllowCoordinateHud ? $"Position {p}\nChunk {p.ToBlockPos().Chunk}\n" : "") +
                $"Am Boden {(b.OnGround ? "ja" : "nein")}{(b.InWater ? ", im Wasser" : "")}\n" +
                $"Chunks geladen {_client.World.Count}, sichtbar {_renderer.MeshCount}, wartend {_renderer.DirtyCount}\n" +
                $"Ziel {target}\n" +
                $"Andere Spieler {_others.Count}, Dinge {_entities.Count}\n" +
                $"Tageslicht {_sky.Daylight:0.00}, {Selfcraft.Core.Time.GameCalendar.SeasonName(_client.Calendar.Season)}" +
                (_server is not null ? $"\nServer-Takt {_server.AverageTickMs:0.0} ms" : ""));
        }
    }

    private void HandleEvent(ClientEvent e)
    {
        // Rüstungs-Baukasten: Bild und Werte eines zusammengebauten Stücks hängen an seinen Teilen
        if (e is ClientEvent.ArmorBuildChanged)
        {
            _hud.UpdateHotbar(_client.Inventory, _client.OffHand);
            _inventory.Refresh();
        }
        MapEvent(e); // GameSession.Map.cs
        GunEvent(e); // GameSession.Guns.cs
        ShakePad(e); // GameSession.Pad.cs
        _tunes.Hear(e);
        switch (e)
        {
            case ClientEvent.ContentNews news:
                ContentNews(news.Msg); // game/content/
                break;
            case ClientEvent.RulesChanged:
                Lexicon.Rules = _client.Rules;
                break;
            case ClientEvent.ShroomsChanged:
                ShroomLore.Shown = _client.Shrooms;
                if (_hud.ItemNameShown.Length > 0) _lastSelected = -1; // die Namenszeile, die noch dasteht, gleich mit der Wirkung
                break;
            case ClientEvent.ChunkLoaded c:
                _renderer.OnChunkLoaded(c.Pos);
                _hearing.Scan.Stir(c.Pos);
                _far.OnChunkLoaded(c.Pos);
                _rotors.OnChunkLoaded();
                if (_client.World.GetChunk(c.Pos) is { } arrived) _watch.Look(arrived);
                _fires.OnChunkLoaded(c.Pos);
                break;
            case ClientEvent.ChunkUnloaded u:
                _renderer.OnChunkUnloaded(u.Pos, _far.OnChunkUnloaded(u.Pos));
                _rotors.OnChunkUnloaded(u.Pos);
                _sprinklers.OnChunkUnloaded(u.Pos);
                _estate.OnChunkUnloaded(u.Pos);
                _steam.OnChunkUnloaded(u.Pos);
                _stainless.OnChunkUnloaded(u.Pos);
                Kilns.OnChunkUnloaded(u.Pos);
                MusicThings.OnChunkUnloaded(u.Pos);
                Games.OnChunkUnloaded(u.Pos);
                _iceboxes.OnChunkUnloaded(u.Pos);
                _machineTools.OnChunkUnloaded(u.Pos);
                _house.OnChunkUnloaded(u.Pos);
                _variants.OnChunkUnloaded(u.Pos);
                _steel.OnChunkUnloaded(u.Pos);
                UnloadLeisure(u.Pos);
                Kitchen.OnChunkUnloaded(u.Pos);
                DyeWorksView.OnChunkUnloaded(u.Pos);
                _fires.OnChunkUnloaded(u.Pos);
                break;
            case ClientEvent.BlockChanged b:
                _renderer.OnBlockChanged(b.Pos);
                _hearing.Scan.Stir(b.Pos);
                _rotors.Refresh(b.Pos);
                _sprinklers.Refresh(b.Pos);
                _estate.Refresh(b.Pos);
                _steam.Refresh(b.Pos);
                _stainless.Refresh(b.Pos);
                Kilns.Refresh(b.Pos);
                MusicThings.Refresh(b.Pos);
                Games.Refresh(b.Pos);
                _iceboxes.Refresh(b.Pos);
                _machineTools.Refresh(b.Pos);
                _house.Refresh(b.Pos);
                _variants.Refresh(b.Pos);
                _steel.Refresh(b.Pos);
                RefreshLeisure(b.Pos);
                Kitchen.Refresh(b.Pos);
                DyeWorksView.Refresh(b.Pos);
                _fires.Refresh(b.Pos);
                _displays.Refresh(b.Pos);
                SignBlockChanged(b.Pos);
                _crafters.Refresh(b.Pos);
                if (b.OldBlock == b.NewBlock && (LaidLogs.IsWorked(b.NewBlock) || ShroomLogs.Is(b.NewBlock))) _particles.OnLogSplit(b.Pos, b.NewBlock, _player.WorldPosition);
                if (!_falling.OnBlockChanged(b.Pos, b.NewBlock)) _particles.OnBlockChanged(b.Pos, b.OldBlock, b.NewBlock, _player.WorldPosition);
                _weather.OnBlockChanged(b.Pos);
                break;
            case ClientEvent.PlayerJoined j:
                _others.Add(j.Id, j.Name, j.Position, j.Yaw, j.Look);
                break;
            case ClientEvent.PlayerMoved m:
                _others.Move(m.Id, m.Position, m.Yaw);
                break;
            case ClientEvent.PlayerWorn w:
                _others.SetWorn(w.Id, w.Worn, w.Builds);
                break;
            case ClientEvent.PlayerBags carried:
                _others.SetBags(carried.Id, carried.Bags);
                break;
            case ClientEvent.ArmorBuildChanged ab:
                _others.RefreshBuild(ab.Handle);
                _mirror.RefreshBuild(ab.Handle);
                _inventory.Refresh(); // die Figur im Charakterfenster zeigt die Teile
                break;
            case ClientEvent.PlayerHeld h:
                _others.SetHeld(h.Id, _client.HeldOf(h.Id), _client.HeldOf(h.Id, off: true), h.Blocking);
                break;
            case ClientEvent.FishingChanged fishing:
                _angling.OnPhase(fishing.Before, fishing.Now);
                if (fishing.Now.PlayerId == _client.PlayerId) _player.OnFishing(fishing.Before, fishing.Now.Phase);
                else _others.OnFishing(fishing.Before, fishing.Now);
                _mirror.OnFishing(fishing.Before, fishing.Now); // kennt nur die eigene Figur
                break;
            case ClientEvent.OreScanned:
                _player.ShowScan();
                break;
            case ClientEvent.HammerChanged hammer:
                _oreNote.Show(hammer.State);
                break;
            case ClientEvent.PlayerSleeping ps:
                _others.SetSleeping(ps.Id, ps.Sleeping, ps.Facing);
                break;
            case ClientEvent.PlayerHealth hp:
                _others.SetHealth(hp.Id, hp.Fraction);
                break;
            case ClientEvent.PlayerLeft l:
                _others.Remove(l.Id);
                break;
            case ClientEvent.InventoryChanged:
                _hud.UpdateHotbar(_client.Inventory, _client.OffHand);
                _inventory.Refresh();
                if (_smith.IsOpen) _smith.Refresh();
                ShowSelectedName();
                break;
            case ClientEvent.Teleported t:
                _player.Teleport(t.Position);
                if (_hud.DeathVisible)
                {
                    _hud.HideDeath();
                    if (!_pause.Visible) MouseCapture.Capture();
                }
                break;
            case ClientEvent.StatsChanged:
                if (_client.Stats is { } stats) _hud.SetVitals(stats);
                break;
            case ClientEvent.Hurt h:
                _hud.FlashHurt(h.Amount);
                _cry = System.Math.Max(_cry, System.Math.Clamp(h.Amount / 4, 0.4f, 1));
                HurtLog.Add($"{h.Amount:0.0} ({(Selfcraft.Core.Server.DamageCause)h.Cause})");
                break;
            case ClientEvent.Died d:
                CloseLexicon(recapture: false);
                _inventory.Close();
                _work.Close();
                _core.Close();
                _signWindow.Close();
                _tradeWindow?.Close();
                CloseWriting();
                _smith.Close();
                if (_workModes.IsOpen) _workModes.Close();
                _gestures.Close();
                _map.Close();
                _macros.Close();
                _padActions.Close();
                _hud.ShowDeath(d.Text, d.Lives, _client.Rules.DeathPenalty);
                MouseCapture.Release();
                break;
            case ClientEvent.Knockback k:
                _player.Push(k.Velocity);
                break;
            case ClientEvent.EntityAdded ea:
                if (ea.Entity.Kind == Selfcraft.Core.Entities.EntityKind.FallingBlock) _falling.Add(ea.Entity);
                else _entities.Add(ea.Entity);
                break;
            case ClientEvent.EntityRemoved er:
                if (!_falling.Remove(er.Id)) _entities.Remove(er.Id);
                break;
            case ClientEvent.ContainerChanged or ClientEvent.TerminalChanged:
            {
                bool open = _client.Container is not null || _client.Terminal is not null || HasSideWindows;
                if (open && !_inventory.MainOpen) SetInventoryOpen(true);
                else if (!open && _inventory.MainOpen) SetMainOpen(false); // das Charakterfenster bleibt
                else _inventory.Refresh();
                break;
            }
            case ClientEvent.SideWindowChanged:
                _inventory.Refresh();
                break;
            case ClientEvent.AnvilChanged ac:
                _anvils.Refresh(ac.Pos);
                break;
            case ClientEvent.SolderChanged so:
                _solder.Refresh(so.Pos);
                break;
            case ClientEvent.DrillChanged drill:
                OnDrillChanged(drill.Pos);
                break;
            case ClientEvent.CoreShown shown:
                ShowCore(shown.Core, null);
                break;
            case ClientEvent.SignChanged sign:
                OnSignChanged(sign);
                break;
            case ClientEvent.DisplayChanged dc:
                _displays.Refresh(dc.Pos);
                _stainless.Refresh(dc.Pos);
                _iceboxes.Refresh(dc.Pos);
                _crafters.Refresh(dc.Pos);
                Studio.Refresh(dc.Pos);
                break;
            case ClientEvent.CraftingChanged:
                _inventory.RefreshCrafting();
                break;
            case ClientEvent.WorkpieceChanged wc:
            {
                _workpieces.Refresh(wc.Pos);
                bool waiting = _client.Workpieces.TryGetValue(wc.Pos, out var piece) && piece.Recipe < 0;
                if (wc.Choose && waiting && !_hud.DeathVisible)
                {
                    if (_inventory.IsOpen) _inventory.Close();
                    CloseLexicon(recapture: false);
                    _work.Open(wc.Pos);
                    MouseCapture.Release();
                }
                else if (_work.IsOpen && _work.Pos == wc.Pos && !waiting)
                {
                    _work.Close();
                    if (!_pause.Visible && !_hud.DeathVisible) MouseCapture.Capture();
                }
                break;
            }
            case ClientEvent.SmithChanged:
                if (_client.Smith is not null)
                {
                    if (_inventory.IsOpen) _inventory.Close();
                    CloseLexicon(recapture: false);
                    if (!_smith.IsOpen) _smith.Open();
                    else _smith.Refresh();
                    MouseCapture.Release();
                }
                else if (_smith.IsOpen)
                {
                    _smith.Close();
                    if (!_pause.Visible && !_hud.DeathVisible) MouseCapture.Capture();
                }
                break;
            case ClientEvent.EntityHurt eh:
                _entities.Hurt(eh.Id);
                break;
            case ClientEvent.EntityStrike strike:
                _entities.Strike(strike.Id);
                break;
            case ClientEvent.SoundPlayed sound:
                _audio.Play(sound.Sound, sound.Position, sound.Gain, sound.Pitch);
                if (sound.Sound is Sound.CraftWork or Sound.WearCloth or Sound.WearMetal) Touch.Hush(0.2);
                if (sound.Sound == Sound.Spray) _particles.OnSpray(sound.Position);
                if (sound.Sound == Sound.BeeSmoke) _particles.OnBeeSmoke(sound.Position);
                if (sound.Sound == Sound.RockChip && !_particles.OnPieceStruck(sound.Position)) _particles.OnRockStruck(sound.Position);
                if (sound.Sound is Sound.EarthRam or Sound.EarthSet) _particles.OnEarthRammed(sound.Position);
                if (sound.Sound == Sound.FishRing) _particles.OnFishRing(sound.Position);
                if (sound.Sound == Sound.WhaleBlow) _particles.OnWhaleBlow(sound.Position); // ParticleRenderer.SeaAnimals.cs
                if (sound.Sound == Sound.SeaBreath) _particles.OnSeaBreath(sound.Position);
                if (sound.Sound == Sound.InkPuff) _particles.OnInk(sound.Position);
                if (sound.Sound == Sound.HulkQuake) _particles.OnQuake(sound.Position);
                if (sound.Sound is >= Sound.TongueLash and <= Sound.UrnCrack) _particles.OnMonsterSound(sound.Sound, sound.Position); // ParticleRenderer.NewMonsters.cs
                if (sound.Sound == Sound.ThornSpit) _particles.OnThornHusks(sound.Position, 10);
                if (sound.Sound == Sound.HissLong) _particles.OnQuenched(sound.Position, sound.Gain); // ParticleRenderer.Quench.cs
                break;
            case ClientEvent.Chat c:
                _hud.AddChat(c.Kind, c.Text);
                break;
            case ClientEvent.PrivateChat or ClientEvent.PlayerGesture:
                TogetherEvent(e); // GameSession.Together.cs
                break;
            case ClientEvent.Disconnected d:
                _disconnectReason = d.Reason;
                break;
        }
    }

    /// <summary>Inventarfenster öffnen, oder alle Fenster davon schließen (auch das Charakterfenster); beim Schließen kommt das Herstellraster zurück ins Inventar.</summary>
    public void SetInventoryOpen(bool open)
    {
        if (open) _inventory.Open();
        else
        {
            _inventory.Close();
            RecaptureAfterWindows();
        }
    }

    /// <summary>Die Taste E: nur das große Fenster; ein offenes Charakterfenster bleibt.</summary>
    public void SetMainOpen(bool open)
    {
        if (open) _inventory.Open();
        else
        {
            _inventory.CloseMain();
            RecaptureAfterWindows();
        }
    }

    /// <summary>Die Taste C: das Charakterfenster mit Figur, Rüstung, Kleidung und Körperwerten.</summary>
    public void SetCharacterOpen(bool open)
    {
        if (open) _inventory.OpenCharacter();
        else
        {
            _inventory.CloseCharacter();
            RecaptureAfterWindows();
        }
    }

    /// <summary>Ist kein Fenster mehr offen, gehört die Maus wieder der Welt.</summary>
    private void RecaptureAfterWindows()
    {
        if (!_inventory.IsOpen && !_pause.Visible && !_hud.DeathVisible && !_lexicon.IsOpen && !_macros.IsOpen) MouseCapture.Capture();
    }

    /// <summary>Lexikon auf dieser Seite öffnen (ohne Angabe: die zuletzt gelesene); es liegt über dem, was offen ist.</summary>
    public void OpenLexicon(string? page)
    {
        if (_hud.DeathVisible) return;
        _lexicon.Open(page);
        _inventory.Covered = _work.Covered = _smith.Covered = _workModes.Covered = _map.Covered = _core.Covered = _signWindow.Covered = _macros.Covered = GunWindowsCovered = TradeCovered = WritingCovered = true;
        MouseCapture.Release();
    }

    /// <summary>Lexikon schließen; die Maus wird nur wieder eingefangen, wenn darunter nichts offen ist.</summary>
    public void CloseLexicon(bool recapture = true)
    {
        if (!_lexicon.IsOpen) return;
        _lexicon.Close();
        _inventory.Covered = _work.Covered = _smith.Covered = _workModes.Covered = _map.Covered = _core.Covered = _signWindow.Covered = _macros.Covered = GunWindowsCovered = TradeCovered = WritingCovered = false;
        if (recapture && !WindowOpen) MouseCapture.Capture();
    }

    /// <summary>Welche Seite die Taste H meint: die zum Gegenstand unter der Maus oder zum angeschauten Block, sonst keine.</summary>
    private string? HelpTarget()
    {
        ushort item = 0;
        if (_inventory.IsOpen) item = _inventory.HoveredItem;
        else if (!_pause.Visible)
        {
            if (_player.AimedElevator is not null) item = Selfcraft.Core.Items.MeadowItems.ElevatorPlatform;
            else if (_player.AimedSpan is { } span) item = SpanLine(span).Item;
            else if (_player.AimedBalloon is { } balloon) item = BalloonLine(balloon).Item;
            else if (_player.TargetCreature is { } cid && _client.Entities.TryGetValue(cid, out var e) && e.Kind != Selfcraft.Core.Entities.EntityKind.Item)
            {
                if (e.Kind == Selfcraft.Core.Entities.EntityKind.Cart) item = ItemIds.Cart;
                else if (e.Kind == Selfcraft.Core.Entities.EntityKind.Boat) item = Boats.Get((BoatKind)e.ItemId).Item;
                else if (_client.Wagons.TryGetValue(cid, out var wagon)) item = wagon.Def.Item;
                else if (e.Kind == Selfcraft.Core.Content.Thrown.ThrownKinds.Dummy) item = Selfcraft.Core.Content.Thrown.ThrownItems.StrawDummy;
            }
            else if (_player.Target is { } hit)
            {
                ushort block = _client.World.GetBlock(hit.Block);
                // Ein Werkstück am Boden: die Seite zu seinem Stoff
                item = block == BlockIds.WorkSpot && _client.Workpieces.TryGetValue(hit.Block, out var work)
                    ? Selfcraft.Core.Items.Workpieces.Material(work.Kind)
                    : Lexicon.ItemFor(block);
            }
        }
        return item == 0 ? null : Lexicon.HelpFor(item);
    }

    public void SetPaused(bool paused)
    {
        _pause.Visible = paused;
        if (!paused) _leaveAnyway = false; // GameSession.Pause.cs
        _hud.DeathTextShown = !paused;
        if (paused || _hud.DeathVisible) MouseCapture.Release();
        else MouseCapture.Capture();
    }

    private int _lastSelected = -1;
    private int _hudSelected = -1;
    private ushort _lastSelectedId;
    private int _lastEaten, _lastLook, _lastLoad;

    /// <summary>
    /// Beim Wechsel des Feldes kurz den Namen des Gegenstands zeigen, ebenso nach dem Essen, was in der Schüssel noch übrig ist, wenn heißes Metall anders
    /// glüht oder hart geworden ist, und beim Laden, was in der Waffe steckt. Nach einem Schuss stimmt nur eine Zeile, die noch dasteht.
    /// </summary>
    private void ShowSelectedName()
    {
        var s = _client.Inventory.SelectedStack;
        int eaten = Selfcraft.Core.Items.Cooking.EatenOf(s);
        int look = Selfcraft.Core.Items.HeldLook.Extra(s); // derselbe Bogen aus anderem Holz, dieselbe Klinge anders glühend oder gehärtet
        int load = Selfcraft.Core.Items.Hunting.LoadSteps(s);
        bool same = _client.Inventory.Selected == _lastSelected && s.Id == _lastSelectedId && eaten == _lastEaten && look == _lastLook, shot = same && load < _lastLoad;
        if (same && load == _lastLoad) return;
        (_lastEaten, _lastLook, _lastLoad) = (eaten, look, load);
        if (shot && _hud.ItemNameShown.Length == 0) return;
        _lastSelected = _client.Inventory.Selected;
        _lastSelectedId = s.Id;
        if (!s.IsEmpty && Selfcraft.Core.Items.ItemRegistry.Exists(s.Id))
            _hud.ShowItemName(ArmorUi.Name(s, _client.Builds, _client.NowMinutes));
    }

    /// <summary>Blickziel am Werkstück: Vorlage, Fortschritt und Modus.</summary>
    private void LookAtWork(Selfcraft.Core.Items.Workpiece w)
    {
        bool clay = Selfcraft.Core.Items.Workpieces.IsClay(w.Kind);
        string title = Selfcraft.Core.Items.Workpieces.Title(w.Kind);
        var icon = BlockMaterials.Icon(Selfcraft.Core.Items.Workpieces.WithWood(new(Selfcraft.Core.Items.Workpieces.Material(w.Kind), 1), w.Kind), _client.Guns);
        if (w.Template is not { } r)
        {
            _hud.SetLookAt(title, icon);
            return;
        }
        string state = clay
            ? $"Schicht {w.CurrentLayer() + 1} von {w.Layers} · noch {w.Wrong()} Würfel falsch · {(Selfcraft.Core.Items.WorkModes.Brush(_player.ClayMode) > 0 ? "Pinsel " : "")}{Selfcraft.Core.Items.WorkModes.Name(_player.ClayMode)}"
            : _player.KnapAuto ? Selfcraft.Core.Items.WorkModes.Name(Selfcraft.Core.Items.WorkMode.KnapAuto) : ""; // was weg muss, zeigt der Stein selbst
        _hud.SetLookAt($"{title}: {r.Name}", BlockMaterials.Icon(Selfcraft.Core.Items.Workpieces.WithWood(r.Output, w.Kind), _client.Guns) ?? icon, "", false, state);
    }

    /// <summary>
    /// Ein Hammerschlag auf den Amboss, wie in Vintage Story: Schlacke wirft dunkle Brocken, Metall über 800 °C sprüht Funken.
    /// </summary>
    private void OnAnvilStruck(BlockPos pos)
    {
        if (!_client.Anvils.TryGetValue(pos, out var v)) return;
        bool slag = _player.SmithMode != Selfcraft.Core.Items.SmithMode.Auto && _player.AnvilTarget is { } t
            && v.Voxels[Selfcraft.Core.Items.AnvilWork.Index(t.Hit.X, t.Hit.Y, t.Hit.Layer)] == Selfcraft.Core.Items.AnvilWork.Slag;
        if (slag) _particles.OnSlagStruck(pos);
        else _particles.OnAnvilStruck(pos, Selfcraft.Core.Items.Heat.Of(v.Item) > 800);
    }

    /// <summary>
    /// Amboss-Umbau, Teil C: Blickziel am Amboss mit Stück: Vorlage, Temperatur, Hammer-Modus und wie viele Würfel noch nicht stimmen.
    /// </summary>
    private void LookAtAnvil(Selfcraft.Core.Items.AnvilView v, string anvilName)
    {
        var item = Selfcraft.Core.Items.ItemRegistry.Get(v.Item.Id);
        double t = Selfcraft.Core.Items.Heat.Of(v.Item);
        var metal = Selfcraft.Core.Items.Forging.SmithMetal(v.Item.Id);
        bool workable = metal is { } m && t >= Selfcraft.Core.Items.Forging.WorkableFrom(m);
        string heat = Selfcraft.Core.Items.Heat.Text(t) + (metal is { } mm ? workable ? ", schmiedbar" : $", zu kalt (ab {Selfcraft.Core.Items.Forging.WorkableFrom(mm):0} °C)" : "");
        if (Selfcraft.Core.Items.Forging.Get(v.Recipe) is not { } r)
        {
            _hud.SetLookAt($"{anvilName}: {Selfcraft.Core.Items.Hardening.Named(item.Name, v.Item)}", BlockMaterials.Icon(v.Item.Id, Selfcraft.Core.Items.Hardening.Look(v.Item)), "", false, heat);
            return;
        }
        var piece = new Selfcraft.Core.Items.SmithPiece(v.Recipe, v.Voxels, v.Turns);
        _hud.SetLookAt($"{anvilName}: {r.Name}", BlockMaterials.Icon(r.Output.Id), "", false,
            $"{heat} · {Selfcraft.Core.Items.WorkModes.Name(Selfcraft.Core.Items.WorkModes.Of(_player.SmithMode, _player.UpsetTurn))} · noch {piece.Wrong()} Würfel falsch");
    }

    /// <summary>Für den Probelauf: wie oft ein Hammerwerk Funken geschlagen hat.</summary>
    public int HammerSparks { get; private set; }

    /// <summary>Für den Probelauf: wie oft eine mahlende Handmühle Mehlstaub gemacht hat.</summary>
    public int QuernPuffs { get; private set; }

    /// <summary>Für den Probelauf: wie oft eine Schaufel eines Wasserrads ein- oder aufgetaucht ist.</summary>
    public int PaddleSplashes { get; private set; }

    /// <summary>Amboss-Umbau, Teil G: was das angeschaute Hammerwerk gerade tut.</summary>
    private string HammerLine(BlockPos pos, ushort id)
    {
        var st = _client.HammerState(pos);
        string wish = _client.Displays.TryGetValue(pos, out var memo) && memo.Length > 0 ? $"\nGebrachte Barren werden: {Selfcraft.Core.Items.ItemRegistry.Get(memo[0].Id).Name}" : "";
        if (st != Selfcraft.Core.Items.TripState.Works) return Selfcraft.Core.Items.TripHammers.Short(st) + wish;
        double beats = HelveMotion.StrikesPerSecond(_rotors.SpeedAt(pos) ?? 0);
        if (beats <= 0) return "Bereit, aber die Welle steht" + wish;
        var piece = _client.PieceOn(PowerNet.HammerAnvil(pos, id));
        return $"Schlägt {beats:0.0}-mal je Sekunde" + (piece is null ? "" : $" · noch {piece.Wrong()} Würfel falsch") + wish;
    }

    /// <summary>Oben in der Mitte: angeschauter Block (in Reichweite) mit Name und Zustand, und was fehlt, um ihn abzubauen.</summary>

    private void StepLookAt(double delta)
    {
        _lookAge += delta;
        var block = _player.Target?.Block;
        var now = (block, block is { } at ? _client.World.GetBlock(at) : (ushort)0, _player.TargetCreature, _client.Inventory.SelectedStack, _client.OffHand, _loaded && !_hud.DeathVisible && GameSettings.LookInfoShown);
        if (_lookAge < LookEvery && now == _lookSeen) return;
        _lookSeen = now;
        UpdateLookAt(_lookAge);
        _lookAge = 0;
    }

    /// <summary>So oft wird die Tafel neu zusammengestellt, solange man dasselbe ansieht (Sekunden); bei neuem Ziel oder anderem Ding in der Hand sofort. Je Bild kostete es bis zu 2 ms.</summary>
    private const double LookEvery = 0.1;

    private double _lookAge;
    private (Selfcraft.Core.Math.BlockPos?, ushort, int?, Selfcraft.Core.Items.ItemStack, Selfcraft.Core.Items.ItemStack, bool) _lookSeen;

    private void UpdateLookAt(double since)
    {
        BlockPos? field = null;
        try
        {
            if (!_loaded || _hud.DeathVisible || !GameSettings.LookInfoShown)
            {
                _hud.SetLookAt(null);
                return;
            }
            if (_player.AimedElevator is { } lift)
            {
                _hud.SetLookAt("Aufzugsplattform", BlockMaterials.Icon(Selfcraft.Core.Items.MeadowItems.ElevatorPlatform), state: KeyTexts.OnPad(Core.Language.Lang.Say(_player.ElevatorState(lift)))); // PlayerController.Elevator.cs
                return;
            }
            if (_player.AimedSpan is { } span)
            {
                var (spanItem, spanName, spanState) = SpanLine(span); // content/Spans.cs
                _hud.SetLookAt(spanName, BlockMaterials.Icon(spanItem), state: spanState);
                return;
            }
            if (_player.AimedBalloon is { } balloon)
            {
                var (balloonItem, balloonName, balloonState) = BalloonLine(balloon); // content/Travel.cs
                _hud.SetLookAt(balloonName, BlockMaterials.Icon(balloonItem), state: balloonState);
                return;
            }
            if (_player.AimedFitting() is var (fitting, fitState))
            {
                _hud.SetLookAt(Selfcraft.Core.Items.ItemRegistry.Get(fitting).Name, BlockMaterials.Icon(fitting), state: fitState); // Ausbau am Boot: game/content/Animals.Boats.cs
                return;
            }
            if (_player.TargetCreature is { } cid && _client.Entities.TryGetValue(cid, out var e) && e.Kind != Selfcraft.Core.Entities.EntityKind.Item)
            {
                if (e.Kind == Selfcraft.Core.Entities.EntityKind.Cart)
                    _hud.SetLookAt("Karren", BlockMaterials.Icon(Selfcraft.Core.Items.ItemIds.Cart));
                else if (e.Kind == Selfcraft.Core.Entities.EntityKind.Boat)
                {
                    var boat = Boats.Get((BoatKind)e.ItemId);
                    _hud.SetLookAt(boat.Name, BlockMaterials.Icon(boat.Item),
                        state: _client.Boats.TryGetValue(cid, out var hull) ? Selfcraft.Core.Items.BoatItems.Missing(boat, hull.Step, hull.Added) : "");
                }
                else if (e.Kind == Selfcraft.Core.Entities.EntityKind.Fish) _hud.SetLookAt(GameClient.FishOf(e).Kind.Name);
                else if (e.Kind == Selfcraft.Core.Entities.EntityKind.Butterfly)
                    _hud.SetLookAt(Selfcraft.Core.Entities.Butterflies.All[Math.Min((int)e.Breed, Selfcraft.Core.Entities.Butterflies.All.Length - 1)].Name,
                        BlockMaterials.Icon(Selfcraft.Core.Entities.Butterflies.ItemOf(Math.Min((int)e.Breed, Selfcraft.Core.Entities.Butterflies.All.Length - 1))));
                else if (e.Kind == Selfcraft.Core.Content.Thrown.ThrownKinds.Dummy) _hud.SetLookAt("Strohpuppe", BlockMaterials.Icon(Selfcraft.Core.Content.Thrown.ThrownItems.StrawDummy));
                else if (e.Kind == Selfcraft.Core.Content.Thrown.ThrownKinds.BeeMob) _hud.SetLookAt("Aufgebrachte Bienen");
                else if (_client.Wagons.TryGetValue(cid, out var wagon))
                    _hud.SetLookAt(wagon.Def.Name, BlockMaterials.Icon(wagon.Def.Item), state: _player.WagonState(wagon)); // PlayerController.Wagon.cs
                else if (Selfcraft.Core.Entities.Remains.Is(e.Kind))
                {
                    var species = (Selfcraft.Core.Entities.EntityKind)e.ItemId;
                    bool butchered = Selfcraft.Core.Entities.Remains.UnpackButchered(e.Count);
                    string remains = Selfcraft.Core.Entities.Remains.Name(e.Kind, species, Selfcraft.Core.Entities.Remains.UnpackNutrition(e.Count), e.Breed);
                    if (e.Kind == Selfcraft.Core.Entities.EntityKind.Carcass && !butchered)
                        _hud.SetLookAt(remains, null, Selfcraft.Core.Items.BlockInfo.ButcherNeed(_client.Inventory.SelectedStack.Id));
                    else _hud.SetLookAt(remains, state: butchered ? "Ausgenommen" : "");
                }
                else if (Selfcraft.Core.Entities.NewMonsters.Disguised(e.Kind, e.Mood)) _hud.SetLookAt(null);
                else if (e.Pet.Name is { Length: > 0 } petName) _hud.SetLookAt($"{petName} ({Selfcraft.Core.Entities.Breeds.Name(e.Kind, e.Breed, (byte)e.ItemId)})", state: e.Pet.Pose == Selfcraft.Core.Content.Animals.PetPose.Sleep ? "Schläft" : ""); // Haustier mit Halsband
                else
                {
                    var creature = Selfcraft.Core.Entities.Creatures.Get(e.Kind);
                    _hud.SetLookAt(creature.Category == Selfcraft.Core.Entities.CreatureCategory.Monster || Selfcraft.Core.Entities.WaterCreatures.DropsWhole(e.Kind)
                        ? creature.Name
                        : $"{(Selfcraft.Core.Entities.Livestock.HasVariants(e.Kind) || Selfcraft.Core.Entities.Breeds.Count(e.Kind) > 1 ? Selfcraft.Core.Entities.Breeds.Name(e.Kind, e.Breed, (byte)e.ItemId) : creature.Name)} ({Selfcraft.Core.Entities.Remains.NutritionName(Selfcraft.Core.Entities.Remains.UnpackNutrition(e.Count))})",
                        null, Selfcraft.Core.Entities.Combat.ArmorText(creature.Armor), state: e.Mark is EntityMark.Asleep or EntityMark.Rope ? "Schläft" : GinStateOf(e) is { Length: > 0 } pull ? pull : Draft.HarnessText(e.Harness, _client.PlayerId, e.FieldLoad));
                }
                return;
            }
            if (LooksAtThrownClay()) return; // Ton auf der Töpferscheibe (content/Kiln.cs)
            // Luft: Der Block ist seit dem letzten Bild verschwunden (zersägt, gegessen), das neue Ziel kommt mit dem nächsten
            if (_player.Target is not { } hit || _client.World.GetBlock(hit.Block) is var id && id == BlockIds.Air)
            {
                _hud.SetLookAt(null);
                return;
            }
            var def = BlockRegistry.Get(id);
            if (id == BlockIds.WorkSpot && _client.Workpieces.TryGetValue(hit.Block, out var work))
            {
                LookAtWork(work);
                return;
            }
            if (Anvils.Is(id) && _client.Anvils.TryGetValue(hit.Block, out var anvil))
            {
                LookAtAnvil(anvil, def.Name);
                return;
            }
            if (Prospecting.IsDrill(id))
            {
                LookAtDrill(hit.Block, id);
                return;
            }
            if (_player.AimingAtChisel(out _))
            {
                // Umbau Schritt 7: Meißel in der Hand: wie viel noch steht, wie breit er schlägt (F), ob der Hammer fehlt
                bool hammer = Selfcraft.Core.Items.ItemRegistry.Tool(_client.OffHand.Id)?.Kind == Selfcraft.Core.Items.ToolKind.Hammer;
                var shape = MoreCuts.ShapeOf(_client.World, hit.Block, id);
                string left = shape is null ? "voller Block" : $"noch {Chiseled.Count(shape)} von {Chiseled.Cells} Würfeln";
                _hud.SetLookAt(def.Name, BlockMaterials.Icon(Chiseled.Base(id)),
                    hammer ? "" : "Braucht einen Hammer in der Nebenhand", !hammer, $"{left} · Breite {_player.ChiselWidth}");
                return;
            }
            // Womit man es abbaut und ab welcher Stufe, steht immer da; die Farbe sagt, ob das Werkzeug in der Hand reicht
            var need = Selfcraft.Core.Items.BlockInfo.NeedOf(def, Selfcraft.Core.Items.ItemRegistry.Tool(_client.Inventory.SelectedStack));
            if (GroundPiles.IsPlace(id) && Selfcraft.Core.Items.BlockInfo.OnGround(_client.Displays.TryGetValue(hit.Block, out var laid) ? laid : null, _client.NowMinutes) is { } ground)
            {
                _hud.SetLookAt(ground.Name, BlockMaterials.Icon(ground.Item), need, ground.State); // Abgestelltes zeigt sich selbst
                return;
            }
            string state = Selfcraft.Core.Items.BlockInfo.StateText(_client.World, hit.Block, id);
            if (PowerNet.IsHammer(id)) state = HammerLine(hit.Block, id) + "\n" + state; // Amboss-Umbau, Teil G
            if (FieldMachines.HasShaft(id)) state = FieldLine(hit.Block, id) + "\n" + state; // Dreschmaschine, Feldwinde
            if (WorksLine(hit.Block, id) is { Length: > 0 } works) state = works + (state.Length > 0 ? "\n" + state : ""); // Schöpfrad, Pochwerk
            if (HandFed.ContentText(id, _client.Displays.TryGetValue(Selfcraft.Core.Content.StudioIds.Is(id) ? StudioFoot(hit.Block, id) : WoolFoot(hit.Block, id), out var fed) ? fed : null) is { Length: > 0 } filled) state = filled + (state.Length > 0 ? "\n" + state : ""); // Behälter ohne Fenster
            if (StudioLine(hit.Block, id) is { Length: > 0 } title) state = title + (state.Length > 0 ? "\n" + state : ""); // Bild an der Wand
            if (SteamLine(hit.Block, id) is { Length: > 0 } steam) state = steam + (state.Length > 0 ? "\n" + state : ""); // Dampfnetz
            if (Selfcraft.Core.World.Rotors.State(id).IsWater)
                state = Selfcraft.Core.World.WaterWheels.Line(_client.World, hit.Block, id) + "\n" + state;
            if (WeaponBench.Is(id)) state = Selfcraft.Core.World.BenchView.Line(_client.Benches.TryGetValue(hit.Block, out var onBench) ? onBench : null);
            if (Chips.IsTable(id)) state = Selfcraft.Core.World.SolderView.Line(_client.Solders.TryGetValue(hit.Block, out var bench) ? bench : null, Modern.IsOn(id));
            else if (Chips.IsSolar(id)) state = Chips.SolarLine(_client.World, hit.Block, id, _client.Calendar, _client.Weather) + "\n" + state;
            else if (Larder.IsRack(id) || Larder.IsPan(id)) state = Larder.SmokeText(_client.Smoke.TryGetValue(hit.Block, out var smoke) ? smoke : default); // Räuchern; ohne Nachricht ist es leer
            else if (Larder.IsDryRack(id)) state = Larder.DryText(_client.Drying.TryGetValue(hit.Block, out var dry) ? dry : default); // Trocknen
            else if (Larder.ContentText(id, _client.Displays.TryGetValue(Selfcraft.Core.World.Hives.Is(id) ? Selfcraft.Core.World.Hives.Foot(hit.Block, id) : Stainless.MainOf(hit.Block, id), out var inside) ? inside : null) is { } content) state = content; // Siedepfanne, Fass, Tank
            if (BerryBushes.Is(id)) state = BerryBushes.InfoText(id, _client.Bush is { } bush && bush.Pos == hit.Block ? bush : null);
            if (IsPollinated(hit.Block, id)) state += (state.Length > 0 ? " · " : "") + "bestäubt"; // GameSession.Hives.cs
            if (ShroomLine(hit.Block, id) is { Length: > 0 } shrooms) state = shrooms + (state.Length > 0 ? "\n" + state : ""); // Pilzzucht (GameSession.Shrooms.cs)
            if (PreservedLine(hit.Block, id) is { Length: > 0 } jar) state = jar + (state.Length > 0 ? "\n" + state : ""); // Eingemachtes im Regal (content/Preserves.cs)
            if (OrchardLine(hit.Block, id) is { Length: > 0 } fruit) state = fruit; // Obstbaum (content/Orchard.cs)
            if (ReinforcementLine(hit.Block) is { Length: > 0 } guard) state = guard + (state.Length > 0 ? "\n" + state : ""); // content/Protection.cs
            if (OverlayLine(hit) is { Length: > 0 } laidOn) state = laidOn + (state.Length > 0 ? "\n" + state : ""); // content/Walls.cs
            ushort pictured = Selfcraft.Core.World.BigGates.Seen(_client.World, hit.Block, id); // großes Tor: Name und Bild vom Angelblock
            _hud.SetLookAt(BlockRegistry.Get(pictured).Name, BlockMaterials.Icon(pictured), need, state);

            // Acker (oder Pflanze darauf): Nährstoffe beim Server nachfragen und als Balken zeigen
            var below = hit.Block.Offset(0, -1, 0);
            if (Soil.IsFarmland(id) || BerryBushes.Is(id)) field = hit.Block;
            else if (Selfcraft.Core.Items.Farming.CropOf(id) is not null && Soil.IsFarmland(_client.World.GetBlock(below))) field = below;
        }
        finally
        {
            _client.WatchSoil(field, since);
            WatchShrooms(since);
            // Beim gepflanzten Beerenstrauch kommt der Boden unter ihm mit
            if (field is { } f && _client.Soil is { } soil && (soil.Pos == f || _client.Bush is { Planted: true } bush && bush.Pos == f && soil.Pos == f.Offset(0, -1, 0)))
                _hud.SetLookNutrients(new Selfcraft.Core.Items.SoilNutrients(soil.N, soil.P, soil.K), soil.Natural, soil.Pos == f ? soil.Moisture : null); // ein Strauch braucht kein Wasser
            else _hud.SetLookNutrients(null, 0);
        }
    }

    private double _seasonTimer;

    /// <summary>Gras und Laub färben sich übers Jahr: Herbst gelb-rot, Winter fahl, Frühling und Sommer grün.</summary>
    /// <summary>Grafik-Plan, Teil 3: Liegt das Auge unter der Wasseroberfläche?</summary>
    private float _forestTarget, _forestCover, _forestTimer, _openTarget, _openAir, _roofTarget, _roofed;

    /// <summary>
    /// Grafik-Plan, Teil 29: Anteil von 25 Säulen um die Kamera (alle 5 Blöcke), über denen bis 28 Blöcke höher Laub steht, bevor ein
    /// fester Block kommt (in Höhlen und unter Dächern also nicht). Dazu der Anteil ohne festen Block darüber (<see cref="_openAir"/>)
    /// und ob die Kamera selbst unter einem Dach ist (<see cref="_roofed"/>).
    /// Zweimal je Sekunde gemessen, weich nachgeführt.
    /// </summary>
    private float ForestCover(double delta)
    {
        _forestTimer -= (float)delta;
        if (_forestTimer <= 0 && _loaded)
        {
            _forestTimer = 0.5f;
            var eye = _player.Body.Eye.ToBlockPos();
            int covered = 0, open = 0;
            for (int dz = -2; dz <= 2; dz++)
            for (int dx = -2; dx <= 2; dx++)
            {
                bool roofed = false;
                for (int up = 0; up <= 28; up++)
                {
                    var def = BlockRegistry.Get(_client.World.GetBlock(eye.Offset(dx * 5, up, dz * 5)));
                    if (def.Material == BlockMaterial.Leaves) { covered++; break; }
                    if (roofed = def.Solid) break;
                }
                if (!roofed) open++;
                if (dx == 0 && dz == 0) _roofTarget = roofed ? 1 : 0;
            }
            (_forestTarget, _openTarget) = (covered / 25f, System.Math.Min(1, open / 15f)); // am Hang steckt ein Teil der Säulen im Berg
        }
        _forestCover += (_forestTarget - _forestCover) * (float)System.Math.Min(1, delta * 0.8);
        _roofed += (_roofTarget - _roofed) * (float)System.Math.Min(1, delta * 2.5);
        _openAir += (_openTarget - _openAir) * (float)System.Math.Min(1, delta * 1.5);
        return _forestCover;
    }

    /// <summary>Von wo man sieht: die Augen, in der Außenansicht die Kamera. Danach richtet sich, was das ganze Bild färbt.</summary>
    private Vec3d ViewEye => _player.SeenFromOutside ? _player.ViewPosition : _player.Body.Eye;

    private bool EyeUnderwater() => Selfcraft.Core.World.Waters.Contains(_client.World, ViewEye);

    private void UpdateSeasonTint()
    {
        _seasonTimer -= GetProcessDeltaTime();
        if (_seasonTimer > 0) return;
        _seasonTimer = 2;
        // Je Monat (Januar bis Dezember): Farbe und Stärke der Umfärbung.
        (Color C, float S)[] table =
        [
            (new Color(0.62f, 0.58f, 0.42f), 0.65f), // Januar
            (new Color(0.62f, 0.58f, 0.42f), 0.6f),
            (new Color(0.55f, 0.6f, 0.36f), 0.35f),  // März
            (new Color(0.4f, 0.65f, 0.25f), 0.1f),
            (new Color(0.36f, 0.6f, 0.22f), 0f),     // Mai
            (new Color(0.36f, 0.6f, 0.22f), 0f),
            (new Color(0.36f, 0.6f, 0.22f), 0f),
            (new Color(0.45f, 0.58f, 0.2f), 0.15f),  // August
            (new Color(0.75f, 0.6f, 0.2f), 0.4f),
            (new Color(0.85f, 0.45f, 0.15f), 0.7f),  // Oktober
            (new Color(0.7f, 0.45f, 0.25f), 0.75f),
            (new Color(0.62f, 0.56f, 0.42f), 0.7f),  // Dezember
        ];
        var cal = _client.Calendar;
        int m = cal.ShownMonth; // ohne Jahreszeiten bleibt das Laub, wie es im gehaltenen Monat ist
        float f = cal.Seasons ? (float)((cal.DayOfMonth - 1) / (double)cal.DaysPerMonth) : 0;
        var (c0, s0) = table[m];
        var (c1, s1) = table[(m + 1) % 12];
        BlockMaterials.SetSeasonTint(c0.Lerp(c1, f), s0 + (s1 - s0) * f);
        // Grafik-Plan, Teil 4: buntes Herbstlaub von September bis November, am stärksten im Oktober
        float[] autumn = [0, 0, 0, 0, 0, 0, 0, 0, 0.3f, 1f, 0.75f, 0];
        BlockMaterials.SetAutumn(autumn[m] + (autumn[(m + 1) % 12] - autumn[m]) * f);
    }

    private void LeaveWorld(string? message)
    {
        Shutdown();
        _main.ShowMenu(message ?? NotesAfter());
    }

    /// <summary>Verbindung schließen und den eigenen Server speichern und beenden.</summary>
    public void Shutdown()
    {
        if (_shutDown) return;
        _shutDown = true;
        Freeze(false);
        CloseMapStore();
        Lexicon.Rules = new WorldSettings();
        ShroomLore.Shown = ShroomLore.None;
        _client.Dispose();
        CloseOpening(); // die Portfreigabe geht weg, solange der Server noch steht
        _server?.Stop();
        while (_serverLog.TryDequeue(out var line)) GD.Print("[Server] " + line);
    }

    public override void _ExitTree() => Shutdown();
}
