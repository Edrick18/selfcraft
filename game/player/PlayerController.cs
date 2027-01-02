using Selfcraft.Core.Audio;
using Selfcraft.Game.Audio;
using System.Collections.Generic;
using System;
using Godot;
using Selfcraft.Game;
using Selfcraft.Core.Client;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Selfcraft.Game.World;
using Selfcraft.Game.Ui;

namespace Selfcraft.Game.Player;

/// <summary>Der eigene Spieler: Ego-Kamera, Laufen, Springen, Abbauen, Bauen, Essen, Pflücken, Wegwerfen und Angreifen.</summary>
public partial class PlayerController : Node3D
{
    public const double Reach = 5.0;
    private const double MoveSendInterval = 0.05;
    private const double PlaceRepeat = 0.22;
    private const double EatSeconds = 1.3;
    private const double AttackReach = 3.2;
    private const double AttackCooldown = 0.5;

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly PlayerBody _body = new();
    private Camera3D _camera = null!;
    private MeshInstance3D _selection = null!;
    private MeshInstance3D _bandMark = null!; // Bandverbinder: Rahmen um die gemerkte Bandrolle
    private double _sendTimer;
    private Vec3d _lastSentPos;
    private double _lastSentYaw, _lastSentPitch;
    private bool _lastSentSneak;
    private BlockPos? _breaking;
    private double _breakProgress;
    private double _placeTimer;
    private double _eatProgress;

    /// <summary>Gehört die gehaltene rechte Taste einer Arbeit in der Welt? Dann wird nichts gegessen.</summary>
    private readonly HeldPress _press = new();
    private double _drunk, _swayTime;
    private double _attackTimer;

    public PlayerController(GameClient client, WorldRenderer renderer)
    {
        _client = client;
        _renderer = renderer;
        _body.Position = client.StartPosition;
        _body.Yaw = client.StartYaw;
        _body.Pitch = client.StartPitch;
    }

    public Vec3d WorldPosition => _body.Position;

    /// <summary>Ungefähr wo die rechte Hand im Bild ist (Weltkoordinaten): Dort beginnt der Draht, den der Spieler gerade spannt.</summary>
    public Vec3d WireHand
    {
        get
        {
            var at = _camera.Position + _camera.Basis * (new Vector3(0.42f, -0.36f, -0.75f) * _hands.Scale);
            return new Vec3d(at.X + _renderer.Origin.X, at.Y + _renderer.Origin.Y, at.Z + _renderer.Origin.Z);
        }
    }

    /// <summary>Ton: Schritte und Klopfen spielt das eigene Spiel.</summary>
    public SoundPlayer? Audio { get; set; }

    private double _stride = Sounds.Stride * 0.6, _fallSpeed, _digTimer;
    private bool _wasOnGround = true, _wasInWater;
    private double _climbed;
    private bool _left;

    /// <summary>Schritte nach dem Weg, den man geht, dazu Aufkommen nach einem Sprung und Eintauchen ins Wasser.</summary>
    private void Footsteps(Vec3d before, bool sneak, bool run)
    {
        if (Audio is not { } audio) return;
        var now = _body.Position;
        bool onGround = _body.OnGround, inWater = _body.InWater;
        double moved = Math.Sqrt((now.X - before.X) * (now.X - before.X) + (now.Z - before.Z) * (now.Z - before.Z));
        if (moved > 2) moved = 0; // versetzt, nicht gegangen

        if (_body.OnLadder && !onGround) // jede Sprosse knarrt einmal (Weg nach oben oder unten)
        {
            _climbed += Math.Min(0.5, Math.Abs(now.Y - before.Y));
            if (_climbed >= 0.5)
            {
                _climbed = 0;
                var rung = Ladders.At(_client.World, now, below: true)?.Kind ?? LadderKind.Wood;
                audio.PlayOwn(Sounds.Rung(rung), 0.6f, 1.15f);
            }
        }
        if (inWater && !_wasInWater && NatureNoise.Plunge(-_fallSpeed) is { Gain: > 0 } plunge) audio.PlayOwn(Sound.Splash, plunge.Gain, plunge.Pitch);
        else if (onGround && !_wasOnGround && !inWater && _fallSpeed < -6) Step(audio, (float)Math.Min(2.2, -_fallSpeed / 6), 0.85f, 0, 0);
        if (_body.Skims) _stride = 0; // Ski und Kufen gleiten, sie treten nicht auf (content/Travel.cs)
        else if (onGround || inWater)
        {
            _stride += moved;
            if (_stride >= (run ? Sounds.RunStride : Sounds.Stride))
            {
                _stride = 0;
                _left = !_left;
                var (gain, pitch, dull) = Sounds.Footfall(sneak, run, _left);
                Step(audio, gain, pitch, dull, _left ? -FootApart : FootApart);
            }
            else if (moved < 0.001) _stride = Sounds.Stride * 0.6; // nach dem Stehen kommt der erste Schritt bald
        }
        _fallSpeed = onGround ? 0 : _body.Velocity.Y;
        _wasOnGround = onGround;
        _wasInWater = inWater;
    }

    /// <summary>So weit neben der Mitte klingt ein Fuß (Blöcke).</summary>
    private const double FootApart = 0.35;

    /// <summary>Beide Füße (<paramref name="side"/> 0) oder einer, links kleiner als 0.</summary>
    private void Step(SoundPlayer audio, float gain, float pitch, float dull, double side)
    {
        var (ground, rustle) = Sounds.Underfoot(_client.World, _body.Position);
        if (ground == SoundGround.Water && !_body.OnGround) // kein Grund unter den Füßen: ein Schwimmzug
        {
            audio.PlayOwn(Sound.SwimStroke, gain, pitch);
            return;
        }
        var foot = _body.Position + new Vec3d(Math.Cos(_body.Yaw) * side, 0, -Math.Sin(_body.Yaw) * side);
        audio.PlayStep(Sounds.Step(ground), foot, gain, pitch, dull);
        if (rustle) audio.PlayStep(Sound.StepLeaves, foot, gain * 0.6f, pitch, dull);
        if (Sounds.ArmorStep(ArmorRules.Parts(_client.Armor, _client.Builds)) is { Sound: not Sound.None } armor) audio.PlayStep(armor.Sound, foot, gain * armor.Gain, pitch, dull);
    }
    public PlayerBody Body => _body;
    public RayHit? Target { get; private set; }

    /// <summary>Fortschritt beim Abbauen (0..1), für die Anzeige.</summary>
    public double BreakProgress => _breaking is null ? 0 : _breakProgress;

    /// <summary>Fortschritt beim Essen (0..1), für die Anzeige.</summary>
    public double EatProgress => Math.Max(_eatProgress, _chartProgress);

    // Ausnehmen eines Kadavers durch Halten der rechten Maustaste
    private int _butcherTarget = -1;
    private double _butcherProgress;
    private bool _butcherDone;

    public double ButcherProgress => _butcherProgress;

    // Waschpfanne auswaschen durch Halten der rechten Maustaste im Wasser
    private bool _panning, _panWater;
    private double _panProgress;
    private bool _panDone;

    // Anzünden durch Halten (Feuerbohrer oder Fackel)
    private BlockPos? _igniteTarget;
    private double _igniteProgress;
    private bool _igniteDone;
    public double IgniteProgress => _igniteProgress;

    public double PanProgress => _panProgress;

    // Werkstück am Boden: welcher Würfel anvisiert ist und Wiederholen beim Halten der Taste; die Modi stehen in PlayerController.WorkModes.cs
    private double _workTimer;
    private const double WorkRepeat = 0.16, KnapRepeat = 0.22;

    /// <summary>Anvisierter Würfel eines Werkstücks am Boden (mit gewählter Vorlage), sonst null.</summary>
    public WorkHit? WorkTarget { get; private set; }

    /// <summary>Amboss-Umbau, Teil C: angezielter Würfel des Stücks auf dem Amboss (mit Stauchrichtung), oder null.</summary>
    public (WorkHit Hit, int Push)? AnvilTarget { get; private set; }

    /// <summary>Was der nächste Hammerschlag träfe (Rahmen am Amboss): nur mit Hammer und Blick auf ein Stück mit Vorlage.</summary>
    public (BlockPos Anvil, StrikeMark Mark)? StrikeAim { get; private set; }

    /// <summary>Gewählter Hammer-Modus am Amboss (F öffnet die Wahl).</summary>
    public SmithMode SmithMode { get; set; } = GameSettings.AutoSmith ? SmithMode.Auto : SmithMode.Hit;

    /// <summary>Metall prallt an dieser Stelle vom Fels ab: zu schwach für diesen Block (für Funken).</summary>
    public event Action<Vec3d>? Bounced;

    /// <summary>Grafik-Plan, Teil 7: Hammerschlag auf den Amboss an dieser Stelle (für Funken).</summary>
    public event Action<BlockPos>? AnvilStruck;

    /// <summary>Umbau Schritt 7: Breite des Meißels in Würfeln (1, 2, 4 oder 8; F mit dem Meißel in der Hand wechselt).</summary>
    public int ChiselWidth { get; set; } = 1;

    /// <summary>Umbau Schritt 7: angezielter Würfel des Blocks, wenn man mit dem Meißel auf meißelbares Material blickt, sonst null.</summary>
    public (int X, int Y, int Z)? ChiselTarget { get; private set; }

    private double _chiselTimer;
    private const double ChiselRepeat = 0.22;

    /// <summary>Das anvisierte Tier oder Monster (näher als der anvisierte Block).</summary>
    public int? TargetCreature { get; private set; }

    /// <summary>Stoß bei einem Treffer.</summary>
    public void Push(Vec3d velocity) => _body.Velocity += velocity;

    /// <summary>So viel weiter als die geladene Welt sieht die Kamera (der Dunst ist vorher schon dicht).</summary>
    private const float SightSpare = 1.1f;

    /// <summary>Steuerung aktiv (kein Menü offen).</summary>
    public bool ControlsActive { get; set; } = true;

    /// <summary>Die Oberfläche ist ausgeblendet (F4): auch der Rahmen am Block fehlt.</summary>
    public bool Bare { get; set; }

    /// <summary>Probelauf: diese Eingabe statt der Tastatur (laufen, ohne die Tasten des Nutzers zu brauchen); null = Tastatur.</summary>
    public MoveInput? ProbeInput { get; set; }

    public override void _Ready()
    {
        // Weiter als bis kurz hinter die geladene Welt darf die Kamera nicht reichen: Der Dunst am Sichtende nimmt die Farbe des Himmels in
        // Blickrichtung an, und Godot liest sie umso verwaschener, je kleiner die Entfernung im Verhältnis zu dieser Weite ist. Mit 1500 stand das
        // Ende eines Meeres als gezackte Kante vor dem Himmel
        _camera = new Camera3D { Fov = BaseFov, Near = 0.05f, Far = _client.ViewDistance * WorldConstants.ChunkSize * SightSpare, Current = true };
        AddChild(_camera);

        _camera.AddChild(_hands = new Node3D());
        _selection = new MeshInstance3D { Visible = false }; // den Rahmen baut FollowOptions (PlayerController.Options.cs)
        AddChild(_selection);
        _bandMark = new MeshInstance3D { Mesh = TargetFrame.Build(new Color(1f, 0.78f, 0.15f, 0.95f)), Visible = false };
        AddChild(_bandMark);

        // Teil 7: der Gegenstand in der Hand, unten rechts im Bild; Grafik-Plan, Teil 8: an einem Arm mit Ärmel und Hand
        _shoulder = new Node3D { Transform = ShoulderRest };
        _hands.AddChild(_shoulder);
        _wrist = new Node3D { Position = WristAt };
        _shoulder.AddChild(_wrist);
        DressedArm(_shoulder, _wrist, 1, 0.12f, 0);
        _held = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
        _wrist.AddChild(_held);

        // Werkzeuge in der Hand: derselbe Arm gespiegelt für die Nebenhand, nur zu sehen, wenn sie etwas hält
        _offShoulder = new Node3D { Transform = OffShoulderRest, Visible = false };
        _hands.AddChild(_offShoulder);
        var offWrist = new Node3D { Position = WristAt };
        _offShoulder.AddChild(offWrist);
        DressedArm(_offShoulder, offWrist, -1, 0.12f, UseView.OffSleeveBack); // der Ärmel reicht weit zurück: beim Verbinden liegt der linke Unterarm quer im Bild, sein Ende bleibt außerhalb
        _offHeld = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        offWrist.AddChild(_offHeld);
        BuildRig(); // Jagd: beide Hände beim Spannen
        DressArms();

        _renderer.OriginShifted += UpdateNodes;
        UpdateNodes();
    }

    public override void _ExitTree()
    {
        _renderer.OriginShifted -= UpdateNodes;
        KeyMap.SneakLatch = null; // gilt nur in der Welt (PlayerController.Comfort.cs)
    }

    public void Teleport(Vec3d pos)
    {
        _body.Position = pos;
        _body.Velocity = Vec3d.Zero;
    }

    // ---------------- Schlafen ----------------

    /// <summary>Wie weit der Spieler gelegt ist: 0 steht, 1 liegt (Kamera tief, Blick zur Decke).</summary>
    public double SleepBlend { get; private set; }

    private bool _sleepArmed, _wasLying;
    private double _pitchBeforeSleep;
    private double _lyingEye = 0.6;

    /// <summary>Augenhöhe im Liegen: etwas über der Oberkante des Schlafplatzes.</summary>
    private double LyingEye()
    {
        if (_client.Sleeping is { } sleep) _lyingEye = BlockRegistry.Get(_client.World.GetBlock(sleep.Pos)).Box.Y1 / 16.0 + 0.3;
        return _lyingEye;
    }

    /// <summary>Beim Liegen aufstehen, sobald nichts mehr gedrückt ist und dann wieder etwas (so weckt der Klick vom Hinlegen nicht gleich).</summary>
    private void SleepControl(double delta)
    {
        bool lying = _client.Sleeping is not null;
        SleepBlend = Mathf.MoveToward((float)SleepBlend, lying ? 1f : 0f, (float)delta * 1.6f);
        if (!lying)
        {
            if (_wasLying) _body.Pitch = _pitchBeforeSleep; // beim Aufstehen schaut man wieder, wohin man vorher sah
            _wasLying = false;
            _sleepArmed = false;
            return;
        }
        if (!_wasLying) _pitchBeforeSleep = _body.Pitch;
        _wasLying = true;
        _body.Pitch = Mathf.MoveToward((float)_body.Pitch, 1.15f, (float)delta * 1.2f); // der Blick geht nach oben
        bool pressed = KeyMap.Held(GameAction.Forward) || KeyMap.Held(GameAction.Left) || KeyMap.Held(GameAction.Back)
            || KeyMap.Held(GameAction.Right) || KeyMap.Held(GameAction.Jump) || KeyMap.Held(GameAction.Sneak)
            || KeyMap.Held(GameAction.Attack) || KeyMap.Held(GameAction.Use);
        if (!pressed) _sleepArmed = true;
        else if (_sleepArmed && ControlsActive && MouseSteers) { _sleepArmed = false; _client.WakeUp(); }
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!MouseCapture.Accepts(e)) return;
        if (!ControlsActive) return;
        if (_client.Sleeping is not null) return; // wer schläft, bewegt nur die Augen nicht; aufstehen regelt SleepControl
        if (e is InputEventMouseMotion motion && MouseCapture.Captured)
        {
            float s = GameSettings.MouseSensitivity * (HoldsGun ? 1 - (float)_zoom / BaseFov : 1); // im Anschlag feiner
            _body.Yaw -= motion.Relative.X * s;
            _body.Pitch = Math.Clamp(_body.Pitch - motion.Relative.Y * (GameSettings.Options.On(ComfortOptions.InvertMouse) ? -s : s), -Math.PI / 2 * 0.99, Math.PI / 2 * 0.99);
        }
        else if (KeyMap.IsPress(e))
        {
            if (Pointing)
            {
                ActAtPointer(e); // PlayerController.View.cs
                return;
            }
            if (e is InputEventMouseButton && !MouseCapture.Captured)
            {
                MouseCapture.Capture();
                GetViewport().SetInputAsHandled();
                return;
            }
            using var aim = TakeAim();
            Act(e);
        }
        else if (KeyMap.Repeated(GameAction.Drop, e) && !_client.Inventory.SelectedStack.IsEmpty)
        {
            using var aim = TakeAim();
            _client.Drop(wholeStack: false); // gehalten: Stück für Stück weiter
        }
        else if (KeyMap.Repeated(GameAction.ZoomIn, e)) ZoomView(1);
        else if (KeyMap.Repeated(GameAction.ZoomOut, e)) ZoomView(-1);
    }

    public override void _Input(InputEvent e)
    {
        if (!MouseCapture.Accepts(e)) return;
        FollowPointer(e); // PlayerController.View.cs
        // wer mit der Renntaste etwas anderes tut (Strg+V, Strg+Klick), meint nicht das Rennen. Hier in der Reihenfolge der Drücke: Kommen beide im
        // selben Bild an, zählt trotzdem der zweite
        if (!KeyMap.IsPress(e)) return;
        if (KeyMap.Pressed(GameAction.Sprint, e, BindWhere.Moving)) _sprintSpoiled = false;
        else if (!MovementPress(e)) _sprintSpoiled = true;
    }

    private static bool MovementPress(InputEvent e)
    {
        foreach (var action in (ReadOnlySpan<GameAction>)[GameAction.Forward, GameAction.Back, GameAction.Left, GameAction.Right, GameAction.Jump])
            if (KeyMap.Pressed(action, e, BindWhere.Moving)) return true;
        return false;
    }

    private bool _sprintOn, _sprintDown, _sprintSpoiled, _sprintRan;

    /// <summary>„Rennen per Antippen“: ein Antippen schaltet ein, bis man stehen bleibt, schleicht oder noch einmal tippt.</summary>
    private bool Sprinting(in MoveInput keys)
    {
        if (!GameSettings.SprintToggle)
        {
            _sprintOn = false;
            return keys.Sprint;
        }
        if (!keys.Sprint && _sprintDown && !_sprintSpoiled) (_sprintOn, _sprintRan) = (!_sprintOn, false);
        _sprintDown = keys.Sprint;
        bool moving = keys.Forward != 0 || keys.Strafe != 0;
        if (_sprintOn && moving) _sprintRan = true;
        if (keys.Sneak || _sprintRan && !moving) (_sprintOn, _sprintRan) = (false, false);
        return _sprintOn;
    }

    /// <summary>Ist „Rennen per Antippen“ gerade eingeschaltet (für den Probelauf)?</summary>
    public bool SprintOn => _sprintOn;

    /// <summary>Ein Druck im Spiel: die Aktion dazu steht in der Tabelle der Tasten (<see cref="KeyMap"/>).</summary>
    private void Act(InputEvent e)
    {
        int sel = _client.Inventory.Selected;
        if (ModeKey(e)) return; // Kreativmodus (PlayerController.Modes.cs)
        if (_client.Spectator) { LookOnly(e); return; } // wer zuschaut, fasst nichts an
        if (PoleKey(e)) return; // Fluchtstab (content/Modes.BuildTool.cs)
        if (KeyMap.Pressed(GameAction.PickBlock, e)) PickTarget(); // PlayerController.Bags.cs
        else if (KeyMap.Pressed(GameAction.NextSlot, e)) _client.SelectSlot(sel >= Inventory.HotbarSize ? 0 : (sel + 1) % Inventory.HotbarSize); // von einem Taschenplatz zurück in die Leiste
        else if (KeyMap.Pressed(GameAction.PrevSlot, e)) _client.SelectSlot(sel >= Inventory.HotbarSize ? Inventory.HotbarSize - 1 : (sel + Inventory.HotbarSize - 1) % Inventory.HotbarSize);
        else if (KeyMap.Pressed(GameAction.Use, e)) { _placeTimer = PlaceRepeat * 1.5; _railRun = 0; _press.Release(); RightClick(); }
        else if (KeyMap.Pressed(GameAction.Attack, e))
        {
            if (HaulLine() || PullTrigger() || AimingAtBench(out _)) { } // Schuss und Arbeit an der Waffenbank: PlayerController.Guns.cs
            else if (_playerAim >= 0) TryAttack(); // ein Mitspieler steht davor (content/Protection.cs)
            else if (ScrapeWall()) { } // Auflage abwischen oder abkratzen (content/Walls.cs)
            else if (PlumbStrike()) { } // Lot und Winkel nehmen die Verstärkung ab
            else if (StrikeFossil()) { } // Paket Relics (content/PlayerController.Relics.cs)
            else if (AimingAtWork(out _) && !KeyMap.Held(GameAction.Sneak))
            {
                _workTimer = WorkPause(first: true);
                _aloneHeld |= AimingAtPiece(out _, out _); // ist das Stück fertig, gräbt die gehaltene Taste nicht den Boden auf
                WorkClick(right: false);
            }
            else if (AimingAtChisel(out _))
            {
                _chiselTimer = ChiselRepeat * 1.5;
                StrikeChisel();
            }
            else if (SolderAim is not null) PressIron(true);
            else TryAttack();
        }
        else if (BagKey(e)) { } // die vier Taschenplätze (PlayerController.Bags.cs)
        else if (KeyMap.Slot(e) is var slot and >= 0) _client.SelectSlot(slot);
        else if ((KeyMap.Pressed(GameAction.Drop, e) || KeyMap.Pressed(GameAction.DropStack, e)) && !_client.Inventory.SelectedStack.IsEmpty)
            _client.Drop(wholeStack: KeyMap.Pressed(GameAction.DropStack, e));
        else if (BoatKey(e) || WagonKey(e) || MountKey(e) || GunKey(e) || TravelKey(e)) { } // TravelKey: content/Travel.cs
        else if (KeyMap.Pressed(GameAction.ToolMode, e) && (AskPipeForm() || AskWorkMode())) { } // Werkstück und Amboss (PlayerController.WorkModes.cs)
        else if (KeyMap.Pressed(GameAction.ToolMode, e) && TurnInShelf()) { } // drehen (PlayerController.ShelfSpace.cs)
        else if (KeyMap.Pressed(GameAction.ToolMode, e) && AskWallLook()) { } // Muster für die Wand (content/Walls.cs)
        else if (KeyMap.Pressed(GameAction.ToolMode, e) && HoldsGun) RefitRequested?.Invoke();
        else if (KeyMap.Pressed(GameAction.ToolMode, e) && HoldingChisel)
            ChiselWidth = Chiseled.Widths[(Array.IndexOf(Chiseled.Widths, ChiselWidth) + 1) % Chiseled.Widths.Length];
        else if (KeyMap.Pressed(GameAction.Headlamp, e) && WearsHeadlamp && !(KeyMap.Pressed(GameAction.ToolMode, e) && AimingAtWork(out _))) _client.ToggleHeadlamp();
        else if (KeyMap.Pressed(GameAction.SwapHands, e)) _client.SwapHands(); // Amboss-Umbau, Teil B: Nebenhand
        else if (KeyMap.Pressed(GameAction.Mark, e)) _client.QuickMark(AimEye, AimLook); // Marker auf die Karte
        // die neueren zuletzt: Wer eine dieser Tasten schon selbst belegt hat, behält, was er darauf gelegt hat
        else if (KeyMap.Pressed(GameAction.Sit, e)) ToggleFloorSit(); // PlayerController.Sitting.cs
        else if (KeyMap.Pressed(GameAction.Camera, e)) CycleView();
        else if (KeyMap.Pressed(GameAction.ZoomIn, e)) ZoomView(1);
        else if (KeyMap.Pressed(GameAction.ZoomOut, e)) ZoomView(-1);
    }

    public override void _Process(double delta)
    {
        double dt = Math.Min(delta, 0.1);
        UpdatePointer(); // PlayerController.View.cs
        PadLook(delta); // PlayerController.Pad.cs
        SleepControl(delta);
        bool active = ControlsActive && MouseSteers && _client.Sleeping is null;

        StepSneak(active); // PlayerController.Comfort.cs
        var input = ReadKeys(active); // PlayerController.Boat.cs
        input = input with { Sprint = Sprinting(input) };
        var cramped = Vitals.TemperatureSlowdown(_client.Stats?.BodyTemperature ?? Vitals.NormalBodyTemperature); // Unterkühlung und Hitzschlag machen langsam
        _body.Pace = WorldRules.WalkPace(_client.Rules) * (1 - cramped.Walk) * SandPace(input); // PlayerController.Himmel.cs
        FollowWorn(); // vor der Bewegung: die Rüstung bremst, und die Ärmel folgen ihr
        input = input with { Load = _burden.Walk };
        // Blocken mit dem Schild: dieselbe Regel wie auf dem Server; dabei geht man langsamer
        var shield = _client.Sleeping is null && !_client.IsDead
            ? Shields.Blocking(input.Sneak, _client.OffHand.Id, _client.Inventory.SelectedStack.Id) : null;
        Blocking = shield is not null;
        if (shield is not null) input = input with { Guard = shield.Walk };
        input = BehindPlow(input); // PlayerController.Plow.cs
        input = OnTheFloor(input); // PlayerController.Sitting.cs

        bool aboard = SitOnChair(input, delta) | RideWagon(delta) | RideGondola() | RideBalloon() | SitInBoat(delta) | RideMount(input, delta); // im Boot, auf einem Möbel und im Sattel bestimmt der Platz, wo man ist
        _carried = aboard;
        if (aboard || _client.Sleeping is not null) dt = 0; // wer schläft, liegt still: Der Körper hebt sich erst beim Aufstehen auf die Liegefläche
        var before = _body.Position;
        PrepareFlight(aboard); // PlayerController.Modes.cs

        // In Schritten von höchstens 1/60 s rechnen, damit Zusammenstöße bei wenigen Bildern genau bleiben.
        while (dt > 0)
        {
            double step = Math.Min(dt, 1.0 / 60);
            _body.Step(_client.World, input, step);
            dt -= step;
        }
        if (_client.Rules.WorldEdgeBlocked) // Welteinstellung „Weltrand“: der Server ließe nicht hinaus
            _body.Position = WorldEdge.Clamp(_client.Rules.WorldWidth, _client.Rules.WorldLength, _body.Position);
        if (!aboard) KeepOffWagons(input); // PlayerController.Wagon.cs

        _renderer.FollowPlayer(_body.Position);
        if (!aboard) Footsteps(before, input.Sneak, input.Sprint && !input.Sneak);
        PlaceCamera(); // PlayerController.View.cs; vor dem Zielen: der Strahl geht von der Kamera aus
        ComputeAim();
        AimPole(delta); // content/Modes.BuildTool.cs
        bool working = active && !OverUi && !_client.Spectator;
        using (TakeAim())
        {
            UpdateTarget();
            AimAtPlayer(); // Mitspieler im Fadenkreuz (content/Protection.cs)
            StepChart(delta, working); // PlayerController.Himmel.cs
            if (_attackTimer > 0) _attackTimer -= delta;
            StepSwing(delta, working); // PlayerController.Melee.cs
            if (working) HandleBlockActions(delta);
            else { _breaking = null; _creativeDig = 0; _eatProgress = 0; StopTreat(); StopButcher(); StopTend(); StopPan(); StopDraw(); StopBench(); }
            SendMove(delta, input.Sneak);
        }
        UpdateNodes();
        _hands.Visible = View == CameraView.First && !_client.Spectator;
        StepFinder(); // content/Writing.Finder.cs
        UpdateHeld(delta);
        ShowOwnFigure();
        UpdateMirror();
    }

    // ---------------- Teil 7: Gegenstand in der Hand ----------------

    private MeshInstance3D _held = null!;
    private Node3D _shoulder = null!, _wrist = null!;

    /// <summary>Handgelenk am Ende des Ärmels, im Rahmen der Schulter.</summary>
    private static readonly Vector3 WristAt = new(0, 0, -0.46f);
    private double _walkPhase;
    private double _equip;

    /// <summary>Grafik-Plan, Teil 8: Ruhelage der Schulter im Kameraraum; der Arm zeigt nach vorn (−Z), etwas hoch und zur Mitte.</summary>
    private static readonly Transform3D ShoulderRest = new(Basis.FromEuler(new Vector3(0.32f, 0.18f, 0)), new Vector3(0.4f, -0.52f, -0.12f));

    /// <summary>Für den Probelauf: wie der Arm gerade steht.</summary>
    public HandPose ArmPose { get; private set; }

    private readonly List<ShaderMaterial> _fingerMats = []; // was außer den Armen vom Licht an den Augen getroffen wird (die Sehne)

    // ---------------- Ärmel und Hände nach Kleidung und Rüstung ----------------

    /// <summary>Ein Arm im Bild: je ein Knoten für Ärmel und Faust, die beim Umziehen neu gefüllt werden.</summary>
    private readonly record struct ViewArm(Node3D Sleeve, Node3D Fist, float Side, float Thick, float Back);

    private readonly List<ViewArm> _arms = [];
    private readonly List<ShaderMaterial> _armMats = [];
    private readonly ushort[] _dressed = new ushort[ArmorRules.Slots];
    // woraus die zusammengebauten Stücke beim letzten Anziehen bestanden; ein neuer Stand vom Server ist ein neues Feld
    private readonly ItemStack[]?[] _builds = new ItemStack[ArmorRules.ArmorSlots][];
    private Burden _burden; // was die Rüstung kostet: Tempo, Zielen, Zeit am Verband (ArmorRules.BurdenOf)

    /// <summary>
    /// Einen Arm zum Anziehen anmelden. <paramref name="back"/>: so weit reicht sein Ärmel hinter die Schulter, damit das Ende nie im
    /// Bild liegt.
    /// </summary>
    private void DressedArm(Node3D arm, Node3D wrist, float side, float thick, float back)
    {
        var sleeve = new Node3D();
        arm.AddChild(sleeve);
        var fist = new Node3D();
        wrist.AddChild(fist);
        _arms.Add(new ViewArm(sleeve, fist, side, thick, back));
    }

    /// <summary>Beim Umziehen während des Spiels (oder neuen Teilen in einem Stück) die Arme neu anziehen.</summary>
    private void FollowWorn()
    {
        for (int i = 0; i < _dressed.Length && i < _client.Armor.Length; i++)
            if (Core.World.Outfit.WornId(_client.Armor[i]) != _dressed[i] || i < _builds.Length && BuildOf(i) != _builds[i])
            {
                DressArms();
                return;
            }
    }

    private ItemStack[]? BuildOf(int slot) => ArmorParts.IsAssembled(_client.Armor[slot].Id) ? _client.Builds.Get(_client.Armor[slot].Extra) : null;

    private void DressArms()
    {
        for (int i = 0; i < _dressed.Length && i < _client.Armor.Length; i++) _dressed[i] = Core.World.Outfit.WornId(_client.Armor[i]);
        for (int i = 0; i < _builds.Length; i++) _builds[i] = BuildOf(i);
        _burden = ArmorRules.BurdenOf(_client.Armor, _client.Builds);
        var dress = PlayerShapes.Forearm(GameSettings.Look, _dressed, ArmorRules.Parts(_client.Armor, _client.Builds));
        _armMats.Clear();
        foreach (var arm in _arms)
        {
            foreach (var part in new[] { arm.Sleeve, arm.Fist })
            foreach (var old in part.GetChildren())
            {
                part.RemoveChild(old);
                old.QueueFree();
            }
            foreach (var ring in dress.Rings)
            {
                if (ring.Only != 0 && ring.Only != System.Math.Sign(arm.Side)) continue;
                float start = ring.Start <= 0 ? -arm.Back : ring.Start; // Abstand von der Schulter nach vorn (−Z)
                float width = arm.Thick * ring.Width;
                var size = new Vector3(width, ring.Height > 0 ? arm.Thick * ring.Height : width, ring.End - start);
                var mat = FigureMaterial.Create(ring.Color, size, ring.Grain, ring.Pattern);
                // Plättchen und Niete liegen neben der Armachse (X nach außen, bei der linken Hand gespiegelt)
                var at = new Vector3(ring.X * arm.Thick * arm.Side, ring.Y * arm.Thick, -(start + ring.End) / 2);
                ArmPart(arm.Sleeve, size, at, mat, ring.Height > 0 ? 0 : 0.009f, ring.Taper);
            }
            BuildFist(arm.Fist, arm.Side, dress);
        }
        foreach (var mat in _armMats) FigureMaterial.SetLight(mat, _heldBright);
        DressOwn();
    }

    private void ArmPart(Node3D parent, Vector3 size, Vector3 at, ShaderMaterial mat, float cut = 0, float taper = 1)
    {
        _armMats.Add(mat);
        mat.SetShaderParameter("detail", ArmDetail);
        parent.AddChild(new MeshInstance3D
        {
            Mesh = cut > 0 ? Worn(size, cut, taper) : new BoxMesh { Size = size },
            MaterialOverride = mat,
            Position = at,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    private Node3D _offShoulder = null!;
    private MeshInstance3D _offHeld = null!;
    private ushort _offId;
    private ItemStack _offLook; // was davon zu sehen ist (Bauart, Holzart)
    private double _offEquip;

    /// <summary>Ruhelage der linken Schulter, spiegelbildlich zur rechten.</summary>
    private static readonly Transform3D OffShoulderRest = new(Basis.FromEuler(new Vector3(0.32f, -0.18f, 0)), new Vector3(-0.4f, -0.52f, -0.12f));

    /// <summary>Was die Nebenhand in der Ich-Sicht zeigt (0 = nichts), für den Probelauf.</summary>
    public ushort OffShown => _offShoulder.Visible ? _offId : (ushort)0;

    /// <summary>Ob gerade mit dem Schild geblockt wird.</summary>
    public bool Blocking { get; private set; }

    private float _guard;

    /// <summary>Wie weit der Schild zum Blocken gehoben ist (0..1), für den Probelauf.</summary>
    public float GuardShown => _guard;

    /// <summary>
    /// Schild in der Nebenhand: in Ruhe unten links schräg zur Seite, beim Blocken davor, mit dem Griff zum Spieler. Er bleibt links
    /// der Bildmitte, damit das Fadenkreuz frei ist. Der Arm greift hinten an den Griff.
    /// </summary>
    private void PoseShield(double delta, ShieldInfo info, Vector3 bob)
    {
        _guard = Mathf.MoveToward(_guard, Blocking ? 1f : 0f, (float)delta * 7);
        float up = Mathf.SmoothStep(0, 1, _guard);
        // mit einer Waffe für beide Hände hängt der Schild tiefer: so kann man ihn nicht heben
        float low = Shields.NeedsBothHands(_client.Inventory.SelectedStack.Id) ? 0.09f : 0;
        var at = new Vector3(-0.47f, -0.4f - low, -0.64f).Lerp(new Vector3(-0.28f, -0.21f, -0.6f), up) + bob * (1 - 0.6f * up);
        const float size = 0.42f;
        var turn = new Basis(Vector3.Up, Mathf.DegToRad(Mathf.Lerp(102, 168, up)));
        var shield = new Transform3D(turn.Scaled(new Vector3(size, size, size)), at);
        var grip = shield * new Vector3(0, info.Size == ShieldSize.Tower ? 1.5f / 16 : 0, -1.95f / 16);
        var arm = Basis.FromEuler(new Vector3(Mathf.Lerp(0.32f, 0.75f, up), -0.18f, 0));
        _offShoulder.Transform = new Transform3D(arm, grip - arm * (WristAt + new Vector3(0, 0, -0.04f)));
        _offHeld.Transform = (_offShoulder.Transform * new Transform3D(Basis.Identity, WristAt)).AffineInverse() * shield;
    }

    /// <summary>
    /// Lage eines Gegenstands in der Faust, im Rahmen des Handgelenks. Werkzeuge mit eigener Form werden am Stiel gegriffen
    /// (<see cref="Motion.Hold"/>), alles andere steht wie bisher vor der Hand. <paramref name="side"/> −1 spiegelt für links.
    /// </summary>
    private static Transform3D HandTransform(ushort id, float side)
    {
        var shoulder = side < 0 ? OffShoulderRest : ShoulderRest;
        var wristRest = shoulder * new Transform3D(Basis.Identity, WristAt);
        if (Selfcraft.Core.Meshing.Models.Tool(id) is not null && ItemRegistry.Tool(id) is { } tool)
        {
            var hold = Motion.Hold(tool);
            float yaw = side < 0 ? MathF.PI - hold.Yaw : hold.Yaw;
            var turn = new Basis(Vector3.Back, hold.Roll * side) * new Basis(Vector3.Right, hold.Pitch) * new Basis(Vector3.Up, yaw);
            float size = hold.Size;
            var fist = wristRest * new Vector3(0, -0.005f, -0.04f);
            // Netz zurück in die aufrechte Lage, Griffpunkt in die Faust
            var upright = new Transform3D(new Basis(Vector3.Back, Mathf.DegToRad(-Selfcraft.Core.Meshing.Models.ToolTurn)), Vector3.Zero);
            // der Bogen wird in der Mitte gehalten, die übrigen Werkzeuge unten am Stiel
            var grip = new Transform3D(Basis.Identity, new Vector3(0, tool.Kind == ToolKind.Bow ? 0 : -Selfcraft.Core.Meshing.Models.ToolGrip / 16f, 0));
            return wristRest.AffineInverse() * new Transform3D(turn.Scaled(new Vector3(size, size, size)), fist) * grip * upright;
        }
        if (Selfcraft.Core.Meshing.Models.RodSlant(id) is { } slant) return RodHold(wristRest, id, side, slant);
        if (id == ItemIds.OreScanner) return ScannerHold(wristRest, side);
        if (id == ItemIds.Plow) return PlowHold(wristRest, side); // PlayerController.Plow.cs
        if (Selfcraft.Core.Content.KilnIds.IsPipe(id)) return PipeHold(wristRest, side); // content/Kiln.cs
        if (id is FieldItems.Drill or FieldItems.Reaper) return FieldGearHold(wristRest, side);
        if (Shelves.Is(id) || Selfcraft.Core.Content.HouseIds.Is(id) || Selfcraft.Core.Content.JoineryIds.IsTallCase(id) || Selfcraft.Core.Content.FurnishIds.IsHeldHigh(id) || Selfcraft.Core.Content.HomeIds.IsHeldHigh(id) || Selfcraft.Core.Content.Cabinets.Is(id) || Selfcraft.Core.Content.HandIds.IsPaneDoor(id) || Selfcraft.Core.Content.Querns.Is(id) || Selfcraft.Core.Content.GardenIds.IsHeldHigh(id) || Selfcraft.Core.Content.SkyIds.IsStarMap(id)) return ShelvesHold(wristRest, id, side); // PlayerController.Shelves.cs
        bool flat = Selfcraft.Core.Meshing.Models.LookOf(id) == Selfcraft.Core.Meshing.ItemLook.Flat;
        bool shield = ItemRegistry.Shield(id) is not null;
        bool lamp = Selfcraft.Core.World.Lamps.Is(id) || Selfcraft.Core.World.TorchHolders.Is(id); // Halter liegen wie Lampen auf der Faust
        if (id is Selfcraft.Core.World.BlockIds.Torch or Selfcraft.Core.World.BlockIds.TorchUnlit)
        {
            // Fackel: aufrecht und leicht nach außen geneigt, die Faust fasst den Stiel unten
            const float size = 0.34f;
            var box = ItemMeshes.Get(id).GetAabb();
            var fist = wristRest * new Vector3(0, -0.005f, -0.04f);
            var lean = Basis.FromEuler(new Vector3(Mathf.DegToRad(-8), Mathf.DegToRad(30 * side), Mathf.DegToRad(-10 * side))).Scaled(new Vector3(size, size, size));
            var at0 = new Vector3(0.3f * side, fist.Y, -0.6f) - lean * new Vector3(0, box.Position.Y + box.Size.Y * 0.2f, 0);
            return wristRest.AffineInverse() * new Transform3D(lean, at0);
        }
        if (Selfcraft.Core.World.Draft.IsFlume(id) || Selfcraft.Core.World.Draft.IsStampMill(id) || Selfcraft.Core.World.Rolling.IsMill(id) || Selfcraft.Core.World.MachineTools.Is(id) || Selfcraft.Core.Content.Wool.WoolIds.Is(id) || Selfcraft.Core.Content.DyeingIds.IsWork(id) || Selfcraft.Core.Content.PreserveIds.IsSeamer(id)) return WorksHold(wristRest, id, side); // PlayerController.Works.cs
        if (Selfcraft.Core.Content.StudioIds.Is(id)) return StudioHold(wristRest, id, side); // content/Writing.Studio.cs
        if (Selfcraft.Core.World.Steam.IsBoiler(id) || Selfcraft.Core.World.Steam.IsHammer(id)) return SteamHold(wristRest, id, side); // PlayerController.SteamWorks.cs
        if (Decor.HasBody(id) || Selfcraft.Core.Content.HomeIds.Is(id) || Selfcraft.Core.Content.GardenIds.IsHeldLow(id) || Selfcraft.Core.Content.PreserveIds.IsKettle(id)) return DecorHold(wristRest, id, side); // PlayerController.Decor.cs
        if (Rails.Is(id)) return RailHold(wristRest, id, side); // PlayerController.Rails.cs
        if (Selfcraft.Core.World.Roofs.Is(id))
        {
            // Dach: hohl von unten, darum ganz über der Faust; die Deckung zeigt zum Auge und kippt ihm etwas entgegen
            const float size = 0.16f;
            var facing = new Basis(Vector3.Right, Mathf.DegToRad(12)) * new Basis(Vector3.Up, Mathf.DegToRad(-32 * side));
            float bottom = (wristRest * new Vector3(0, -0.005f, -0.04f)).Y + 0.085f;
            var over = new Vector3(0.3f * side, bottom - ItemMeshes.Get(id).GetAabb().Position.Y * size, -0.63f);
            return wristRest.AffineInverse() * new Transform3D(facing.Scaled(new Vector3(size, size, size)), over);
        }
        if (Selfcraft.Core.World.Gates.Is(id) || Selfcraft.Core.World.BigGates.Is(id) || Fences.Is(id) || Glazing.IsThin(id) || Selfcraft.Core.World.Shapes.Is(id))
        {
            // Falltür, Tor, Zaun, Scheibe, Fenster, Treppe und Halbblock: ganz über der Faust (Daumen und Zeigefinger stünden sonst durch die Platte), die Vorderseite schräg zum Auge;
            // die Falltür liegt flach und kippt darum mit der Oberseite zum Auge
            bool hatch = Selfcraft.Core.World.Gates.IsHatch(id) || Glazing.IsSkylight(id) || Selfcraft.Core.Content.EpochWindows.IsFlat(id); // auch das flache Glasdach liegt
            bool shape = Selfcraft.Core.World.Shapes.Is(id); // Treppe und Halbblock zeigen ihre Seite: erst daran sieht man die Stufen
            float size = shape ? 0.13f : 0.15f;
            var facing = new Basis(Vector3.Right, Mathf.DegToRad(hatch ? 24 : 6)) * new Basis(Vector3.Up, Mathf.DegToRad((shape ? 38 : -30) * side));
            float bottom = (wristRest * new Vector3(0, -0.005f, -0.04f)).Y + (hatch ? 0.106f : 0.082f);
            var over = new Vector3(0.305f * side, bottom - ItemMeshes.Get(id).GetAabb().Position.Y * size, hatch ? -0.63f : -0.61f);
            return wristRest.AffineInverse() * new Transform3D(facing.Scaled(new Vector3(size, size, size)), over);
        }
        if (Larder.IsPan(id) || Larder.IsRack(id) || Furniture.Is(id))
        {
            // Räucherpfanne, Räuchergestell und Möbel stehen ganz über der Faust; was flach ist (Pfanne, Hocker, Bank), kippt mit der Oberseite zum Auge
            bool pan = Larder.IsPan(id) || Furniture.Is(id) && ItemMeshes.Get(id).GetAabb().Size.Y < 0.6f;
            float size = pan ? 0.21f : 0.2f;
            var facing = new Basis(Vector3.Right, Mathf.DegToRad(pan ? 30 : 10)) * new Basis(Vector3.Up, Mathf.DegToRad(-28 * side));
            float bottom = (wristRest * new Vector3(0, -0.005f, -0.04f)).Y + (Larder.IsPan(id) ? 0.115f : pan ? 0.1f : 0.085f);
            var over = new Vector3(0.3f * side, bottom - ItemMeshes.Get(id).GetAabb().Position.Y * size, -0.63f);
            return wristRest.AffineInverse() * new Transform3D(facing.Scaled(new Vector3(size, size, size)), over);
        }
        if (Clutter.Is(id) || Selfcraft.Core.Content.KilnIds.Is(id) || Selfcraft.Core.Content.GameIds.Is(id) || Selfcraft.Core.Content.PantryIds.IsGear(id) || Selfcraft.Core.Content.LateIds.StandsOnHand(id) || Selfcraft.Core.Content.VariantIds.StandsOnHand(id) || Graves.Is(id) || Selfcraft.Core.Content.GardenIds.IsDoor(id) || Selfcraft.Core.Content.GardenIds.IsPergolaPost(id) || Selfcraft.Core.Content.SpanIds.StandsOnHand(id) || Selfcraft.Core.Content.LeisureIds.Is(id))
        {
            // Zierat steht ganz über der Faust, sonst steckten Fell, Gräte und Gerippe in ihr; was flach liegt, kippt mit der Oberseite zum Auge, Kleines ist etwas größer
            var box = ItemMeshes.Get(id).GetAabb();
            float wide = MathF.Max(box.Size.X, MathF.Max(box.Size.Y, box.Size.Z));
            bool lies = box.Size.Y < 0.4f * MathF.Max(box.Size.X, box.Size.Z);
            float size = MathF.Min(0.27f, 0.2f / wide);
            var facing = (new Basis(Vector3.Right, Mathf.DegToRad(lies ? 38 : 12)) * new Basis(Vector3.Up, Mathf.DegToRad(-28 * side))).Scaled(new Vector3(size, size, size));
            var turned = new Transform3D(facing, Vector3.Zero) * box;
            float bottom = (wristRest * new Vector3(0, -0.005f, -0.04f)).Y + 0.055f;
            var middle = turned.GetCenter();
            if (Selfcraft.Core.Content.PantryIds.Is(id, Selfcraft.Core.Content.PantryGear.RoastPan)) // am Stiel gehalten, die Pfanne davor
                return wristRest.AffineInverse() * new Transform3D(facing, new Vector3(0.3f * side, bottom - 0.02f, -0.63f) - facing * new Vector3(0, box.End.Y - 0.05f, box.End.Z - 0.14f));
            return wristRest.AffineInverse() * new Transform3D(facing, new Vector3(0.3f * side - middle.X, bottom - turned.Position.Y, -0.63f - middle.Z));
        }
        // Gegenstände mit eigener Form aus Quadern (Heilmittel, Nahrung, Gefäße, Stoffe, Rüstung, Pflanzen): ihre Maße liegen um 0,4 bis 0,9 Block, sie sind dicker
        // als ein ausgestanztes Bild und kürzer als dessen 16 Bildpunkte; kleiner halten und mit der Mitte etwas über der Faust, sonst hängen sie unten aus dem Bild
        bool form = flat && !shield && Selfcraft.Core.Meshing.Models.HasForm(id);
        bool drill = Prospecting.IsDrill(id); // der Handbohrer steht ebenso auf der Faust
        // Kleines aus der Blockwelt (Bombe, Hebel, Kürbis, Bienenkorb, Rucksack) steht wie eine Lampe auf der Faust, nur größer, sonst verschwände es in ihr
        var bounds = ItemMeshes.Get(id).GetAabb().Size;
        bool small = !flat && !lamp && !shield && MathF.Max(bounds.X, MathF.Max(bounds.Y, bounds.Z)) < 0.8f;
        lamp |= drill || small;
        float sc = form || drill ? 0.24f : small ? 0.2f : flat ? 0.36f : lamp ? 0.16f : 0.13f;
        var at = flat ? new Vector3(0.33f, -0.3f, -0.62f) : new Vector3(0.3f, -0.29f, -0.62f);
        // Flaches steht mit seinem untersten Bildpunkt in der Faust: kurze Zeichnungen (Fackel) verschwänden sonst darin.
        // Lampen stehen auf der Faust: sie sind schmal, Arm und Faust verdeckten sie sonst
        if (form) at.Y = (wristRest * new Vector3(0, -0.005f, -0.04f)).Y + 0.11f - ItemMeshes.Get(id).GetAabb().GetCenter().Y * sc;
        else if (flat || lamp) at.Y = (wristRest * new Vector3(0, -0.005f, -0.04f)).Y + (lamp ? 0.05f : -0.045f) - ItemMeshes.Get(id).GetAabb().Position.Y * sc;
        // ein Schild in der Haupthand zeigt seine Vorderseite, sonst sähe man nur die Kante
        var rot = shield ? new Vector3(0, Mathf.DegToRad(-30), 0)
            : flat ? new Vector3(0, Mathf.DegToRad(-70), Mathf.DegToRad(20))
            : new Vector3(small && bounds.Y < 0.5f * MathF.Max(bounds.X, bounds.Z) ? Mathf.DegToRad(35) : 0, Mathf.DegToRad(35), 0); // was flach liegt, kippt zum Auge
        at.X *= side;
        rot.Y *= side;
        rot.Z *= side;
        if (form)
        {
            // Formen haben eine Vorderseite (+Z): sie zeigt schräg zum Auge, nicht wie beim ausgestanzten Bild fast die Kante. Was offen ist (Gefäße) oder flach liegt
            // (Gussform, Pfanne, Fladenbrot), kippt mit der Oberseite zum Auge, sonst sähe man nur den Rand; erst drehen, dann kippen, damit es immer zum Auge kippt
            var size = ItemMeshes.Get(id).GetAabb().Size;
            bool lying = size.Y < 0.5f * MathF.Max(size.X, size.Z);
            bool open = id == ItemIds.IceBucket || System.Linq.Enumerable.Contains(Selfcraft.Core.Meshing.Models.VesselFormIds, id) || UseMotion.HandStyleOf(ItemRegistry.Get(id)) == UseStyle.Sip;
            float tip = lying ? 38 : open ? 24 : 8;
            float yaw = -35;
            if (id is ItemIds.RailProfile or ItemIds.SteelTube)
            {
                // Schiene und Rohr erkennt man am Ende: es zeigt zum Auge und liegt flacher, ganz über der Faust
                (yaw, tip) = (46, 20);
                at.Y += 0.03f;
            }
            if (Selfcraft.Core.Entities.Butterflies.SpeciesOf(id) is not null)
            {
                // ein Falter zeigt seine Oberseite zum Auge (leicht zurückgelehnt); der Hinterleib ruht knapp über der Faust, sonst verdeckte sie die
                // Hinterflügel oder ein kleiner Falter schwebte (seine Höhe ist die der Kachel, der Leib endet 0,3 davon unter der Mitte)
                (yaw, tip) = (-22, -18);
                at.Y = (wristRest * new Vector3(0, -0.005f, -0.04f)).Y + 0.088f + 0.3f * size.Y * sc;
            }
            if (Selfcraft.Core.Content.GlazeIds.IsTileItem(id)) (at.X, at.Y) = (at.X + 0.06f * side, at.Y - 0.2f); // die dünne Platte liegt am Boden ihrer Form und schwebte sonst über der Faust
            var facing = new Basis(Vector3.Right, Mathf.DegToRad(tip)) * new Basis(Vector3.Up, Mathf.DegToRad(yaw * side));
            return wristRest.AffineInverse() * new Transform3D(facing.Scaled(new Vector3(sc, sc, sc)), at);
        }
        var stand = Basis.FromEuler(rot).Scaled(new Vector3(sc, sc, sc));
        // erst gedreht, dann auf die Faust gestellt: Flaches am Blockboden (Seestern) sänke beim Kippen in sie
        if (small) at.Y = (wristRest * new Vector3(0, -0.005f, -0.04f)).Y + 0.05f - (new Transform3D(stand, Vector3.Zero) * ItemMeshes.Get(id).GetAabb()).Position.Y;
        return wristRest.AffineInverse() * new Transform3D(stand, at);
    }

    /// <summary>Stock, Knochen, Stab, Pfeil und Bolzen: nahe dem hinteren Ende in der Faust, das andere Ende zeigt nach vorn, etwas nach oben und zur Mitte.</summary>
    private static Transform3D RodHold(Transform3D wristRest, ushort id, float side, float slant)
    {
        const float size = 0.42f;
        var box = ItemMeshes.Get(id).GetAabb();
        float rad = Mathf.DegToRad(slant);
        // Griffpunkt ein Viertel vom hinteren Ende
        var grip = box.GetCenter() - new Vector3(MathF.Cos(rad), MathF.Sin(rad), 0) * (new Vector2(box.Size.X, box.Size.Y).Length() * 0.25f);
        var turn = new Basis(Vector3.Right, Mathf.DegToRad(26)) * new Basis(Vector3.Up, Mathf.DegToRad(25 * side)) * new Basis(Vector3.Up, MathF.PI / 2) * new Basis(Vector3.Back, -rad);
        var basis = turn.Scaled(new Vector3(size, size, size));
        var fist = wristRest * new Vector3(0, -0.005f, -0.04f);
        return wristRest.AffineInverse() * new Transform3D(basis, fist - basis * grip);
    }

    private ushort _heldId;
    private ItemStack _heldLook;
    private double _cycle; // Stand im laufenden Schlag (0 = Ruhe, bis 1); ein angefangener Schlag läuft zu Ende
    private double _heldLight;
    private System.Threading.Tasks.Task<(int Sky, int Block)[]>? _heldAsk; // das Licht an den Augen, gerade nebenher gerechnet
    private int _heldAskY;
    private float _heldBright = 1; // Helligkeit von Arm und Gegenstand

    /// <summary>Welcher Gegenstand gerade in der Hand gezeichnet wird (0 = keiner), für den Probelauf.</summary>
    public ushort HeldShown => _held.Visible ? _heldId : (ushort)0;

    /// <summary>Wie weit die Hand gerade ausgeholt hat (0..1), für den Probelauf.</summary>
    public float HeldSwing { get; private set; }

    /// <summary>Für den Probelauf: den Schlag an dieser Stelle (0..1) festhalten.</summary>
    public float? SwingAtForTest { get; set; }

    /// <summary>Einmal ausholen (Schlag, Klick am Werkstück).</summary>
    public void SwingHand() => (_cycle, _swingPace, _workStyle) = (0.001, 1, null);

    /// <summary>So viel schneller als sonst läuft der Schlag, der gerade begonnen hat (gutes Werkzeug am Stamm, PlayerController.GroundWork.cs).</summary>
    private double _swingPace = 1;

    /// <summary>Grafik-Plan, Teil 26: Lichtstärke dessen, was in Haupt- oder Nebenhand liegt (Fackel 14, Öllampe 11) oder an der Stirn leuchtet, sonst 0.</summary>
    public int HandLightLevel() => Math.Max(Math.Max(HeadLevel, GunLampLevel), Math.Max(LightOf(_client.Inventory.SelectedStack.Id), LightOf(_client.OffHand.Id)));

    /// <summary>Lichtstärke eines Gegenstands in der Hand (Fackel, Lampe), sonst 0.</summary>
    public static int LightOf(ushort id) => id != 0 && BlockRegistry.Exists(id) ? BlockRegistry.Get(id).LightEmission : 0;

    /// <summary>Mündungsfeuer in der Nähe: wo und wie hell (0–15), null ohne (setzt <see cref="GameSession"/>).</summary>
    public (Vector3 At, int Level)? FlashLight { get; set; }

    private void UpdateHeld(double delta)
    {
        // Teil 26: Licht aus der Hand, jedes Bild an den Augen (die Kamera bewegt sich jedes Bild)
        int head = Math.Max(HeadLevel, GunLampLevel);
        var (lampAt, lampWay) = Lamp; // PlayerController.View.cs
        if (FlashLight is { } flash) BlockMaterials.SetHandLight(flash.At, flash.Level, head > 0); // ein Schuss leuchtet für einen Augenblick heller als jede Fackel
        else BlockMaterials.SetHandLight(lampAt, Math.Max(LightOf(_client.Inventory.SelectedStack.Id), LightOf(_client.OffHand.Id)), head > 0);
        BlockMaterials.SetHeadLight(lampWay, head);

        ushort id = _client.Inventory.SelectedStack.Id;
        var look = HeldLook.Of(WorkedGlass(_client.Inventory.SelectedStack));
        if (id == _heldId && look != _heldLook) _held.Mesh = ItemMeshes.Get(look, _client.Guns); // andere Teile, anderes Holz
        _heldLook = look;
        if (id != _heldId)
        {
            _heldId = id;
            _equip = 1; // Teil 8: der Arm taucht kurz ab und kommt mit dem neuen Ding wieder
            _held.Visible = id != 0 && ItemRegistry.Exists(id);
            if (_held.Visible)
            {
                _held.Mesh = ItemMeshes.Get(look, _client.Guns);
                _held.Transform = HandTransform(id, 1);
            }
            _heldLight = 0;
        }

        ushort off = _client.OffHand.Id;
        var offLook = HeldLook.Of(_client.OffHand);
        if (off == _offId && offLook != _offLook) _offHeld.Mesh = ItemMeshes.Get(offLook, _client.Guns);
        _offLook = offLook;
        if (off != _offId)
        {
            _offId = off;
            _offEquip = 1;
            _guard = 0;
            _offShoulder.Visible = off != 0 && ItemRegistry.Exists(off);
            if (_offShoulder.Visible)
            {
                _offHeld.Mesh = ItemMeshes.Get(offLook, _client.Guns);
                _offHeld.Transform = HandTransform(off, -1);
            }
            _heldLight = 0;
        }

        StepProspect(delta); // Erzsuche: Waschpfanne und Geologenhammer (PlayerController.Prospect.cs)
        StepRam(delta); // Holzstampfer (PlayerController.Earthen.cs)

        // Licht an den Augen, nicht jedes Bild; gerechnet wird nebenher (bis zu 3 ms)
        _heldLight -= delta;
        if (_heldLight <= 0 && _heldAsk is null)
        {
            _heldLight = 0.2;
            var eye = (_body.Position + new Vec3d(0, 1.5 - _body.EyeDrop, 0)).ToBlockPos();
            if (_client.World.IsLoaded(eye.X, eye.Y, eye.Z))
                (_heldAsk, _heldAskY) = (LightRegion.AtLater(_client.World, [eye]), eye.Y);
        }
        if (_heldAsk is { IsCompleted: true } asked)
        {
            _heldAsk = null;
            if (asked.IsCompletedSuccessfully)
            {
                var (sky, block) = asked.Result[0];
                block = Math.Max(block, HandLightLevel()); // Teil 26: die Fackel in der Hand leuchtet selbst und den Arm an
                float b = BlockMaterials.FigureLight(sky, block, _heldAskY + 0.5, BlockMaterials.Daylight);
                _heldBright = b;
                foreach (var mat in _armMats) FigureMaterial.SetLight(mat, b);
                foreach (var mat in _fingerMats) FigureMaterial.SetLight(mat, b);
                ItemMeshes.SetHeldLight(_held, b);
                ItemMeshes.SetHeldLight(_offHeld, b);
            }
        }

        // Ausholen: beim Abbauen und Schmieden fortlaufend, beim Schlagen einmal
        bool working = _breaking is not null || BenchWorking || PressingOn || KeyMap.Held(GameAction.Attack) && AimingAtWork(out _) && ControlsActive;
        // Jedes Werkzeug hat seine Art und sein Tempo; beim Arbeiten folgt Schlag auf Schlag
        var style = Motion.StyleFor(ItemRegistry.Exists(id) ? ItemRegistry.Tool(id) : null);
        if (Workpieces.IsHammerstone(id) && AimingAtKnapping(out _, out _)) style = SwingStyle.Knap;
        if (_cycle > 0 && _workStyle is { } work) style = work; // Schaben, Brot schneiden (PlayerController.GroundWork.cs)
        if (_swing.Blow is { } blow) _cycle = Motion.At(style, _swing.Seconds, blow); // im Kampf gibt die Waffe den Takt vor
        else if (working || _cycle > 0) _cycle = Motion.Advance(style, _cycle, delta * _swingPace / Motion.Duration(style), working);
        float at = SwingAtForTest ?? (float)_cycle;
        float swing = (float)Math.Sin(at * Math.PI);
        HeldSwing = swing;

        // Teil 8: Arm um die Schulter: Schlag, Wippen beim Gehen, Abtauchen beim Wechsel (Motion.Hand)
        var v = _body.Velocity;
        double speed = Math.Sqrt(v.X * v.X + v.Z * v.Z);
        float walk = _body.OnGround ? (float)Math.Min(1, speed / 4.3) : 0;
        _walkPhase += delta * speed * 1.6;
        _equip = Math.Max(0, _equip - delta * 4);
        var pose = Motion.Hand(style, at, _walkPhase, walk, (float)Math.Sin(_equip * Math.PI / 2));
        ArmPose = pose;
        // Handmühle: die Hand führt im Kreis, so schnell wie der Läuferstein
        var circle = Vector3.Zero;
        if (GrindingAt is not null || DrillingAt is not null || StudioWorking)
        {
            _grindPhase = (_grindPhase + delta * PowerNet.HandSpin) % (Math.PI * 2);
            circle = new Vector3((float)Math.Cos(_grindPhase) * 0.07f - 0.12f, -0.02f, (float)Math.Sin(_grindPhase) * 0.09f - 0.08f);
        }
        var (drawMove, drawTurn, drawWrist) = DrawPose(delta);
        var (useMove, useTurn, useWrist) = UsePose(delta); // Heilmittel anwenden (PlayerController.Heal.cs)
        _shoulder.Transform = new Transform3D(Basis.FromEuler(new Vector3(0.32f + pose.Pitch, 0.18f + pose.Yaw, pose.Roll) + drawTurn + useTurn),
            ShoulderRest.Origin + new Vector3(pose.X, pose.Y - (float)SleepBlend * 1.2f, pose.Z) + circle + drawMove + useMove);
        _wrist.Rotation = new Vector3(pose.Wrist + drawWrist + useWrist, 0, 0);

        // Nebenhand: nur Wippen und Abtauchen, spiegelbildlich und im Gegentakt
        _offEquip = Math.Max(0, _offEquip - delta * 4);
        var other = Motion.Hand(0, _walkPhase + Math.PI, walk, (float)Math.Sin(_offEquip * Math.PI / 2));
        if (ItemRegistry.Shield(_offId) is { } info) PoseShield(delta, info, new Vector3(-other.X, other.Y - (float)SleepBlend * 1.2f, other.Z));
        else
            _offShoulder.Transform = new Transform3D(Basis.FromEuler(new Vector3(0.32f + other.Pitch, -0.18f - other.Yaw, -other.Roll)),
                OffShoulderRest.Origin + new Vector3(-other.X, other.Y - (float)SleepBlend * 1.2f, other.Z));
        UpdateRig(delta);
        UpdateScanner(delta); // Schirm des Erzscanners (PlayerController.Outfit.cs)
        UpdateRod(delta); // die Angelrute biegt sich (PlayerController.Angling.cs)
        PoseUse(); // Heilmittel anwenden: der linke Unterarm kommt ins Bild, der Gegenstand dreht sich in der Faust (PlayerController.Heal.cs)
        HoldPlow(delta); // PlayerController.Plow.cs
        PoseKiln(delta); // Töpferscheibe und Glasmacherpfeife (content/Kiln.cs)
    }

    /// <summary>Holt man mit dem, was man in der Hand hat, Eis aus dem Wasser? Mit leerer Hand, Eis oder Werkzeug, nicht beim Tauchen, Bauen, Schöpfen und Angeln.</summary>
    private bool PicksIce()
    {
        var held = _client.Inventory.SelectedStack;
        return (held.IsEmpty || Melting.Is(held.Id) || ItemRegistry.Tool(held.Id) is { Kind: not ToolKind.None })
               && !Waters.Contains(_client.World, _body.Eye);
    }

    /// <summary>
    /// Meint man mit dem, was man in der Hand hat, auch Fische? Mit leerer Hand, Werkzeug und Waffe, nicht mit Angel, Eimer oder Block, und nicht,
    /// während man unter Wasser etwas abbaut: Da schwämmen sie nur dazwischen.
    /// </summary>
    private bool HuntsFish()
    {
        ushort held = _client.Inventory.SelectedStack.Id;
        return _breaking is null && Angling.RodOf(held) is null && (_client.Inventory.SelectedStack.IsEmpty || ItemRegistry.Tool(held) is not null || GunItems.Of(held) is not null);
    }

    /// <summary>Die Pflanze, durch die der nächste Schlag hindurchgeht, weil dahinter ein Tier steht. Ein Rechtsklick meint weiter sie.</summary>
    private RayHit? _passed;

    /// <summary>Steht zwischen dem Auge und diesem Tier nur, was einen Schlag nicht aufhält (<see cref="Blows"/>)? Karren und Boote zählen nicht, die schlägt man nicht.</summary>
    private bool StrikesThrough(int id, double distance) =>
        (Blows.Pass(_client.Inventory.SelectedStack.Id) || HeldGun is { Stab: > 0 } || _client.Inventory.SelectedStack.Id == ItemIds.ButterflyNet) && _client.Entities.TryGetValue(id, out var e)
        && (e.Kind is Selfcraft.Core.Entities.EntityKind.Fish or Selfcraft.Core.Entities.EntityKind.Butterfly || Selfcraft.Core.Entities.Creatures.TryGet(e.Kind) is not null)
        && VoxelRaycast.Cast(_client.World, AimEye, AimLook, distance, Blows.Stops) is null;

    /// <summary>
    /// Was unter dem Fadenkreuz liegt. Nach aufgebrachten Bienen schlägt man nur: Die rechte Taste (<paramref name="use"/>, oder sie ist gedrückt) geht
    /// durch sie hindurch. Sonst ließe sich keine Tür öffnen und nichts bedienen, solange das Volk einem um den Kopf schwirrt.
    /// </summary>
    private void UpdateTarget(bool use = false)
    {
        bool swarm = !use && !KeyMap.Held(GameAction.Use);
        bool floes = PicksIce(); // Eisschollen schwimmen im Wasser: anvisieren lassen sie sich nur, um Eis daraus zu holen
        bool hot = HoldsHot(); // PlayerController.Quench.cs
        bool away = OverUi || _client.Spectator; // der Zeiger liegt auf der Oberfläche oder man schaut nur zu: die Welt ist nicht gemeint
        Target = away ? null : VoxelRaycast.Cast(_client.World, AimEye, AimLook, Reach,
            id => VoxelRaycast.IsSelectable(id) || floes && IceFloes.Is(id) || hot && BlockRegistry.IsLiquid(id), fit: true);
        Target = KeepOnLog(Target); // PlayerController.GroundWork.cs
        TargetCreature = null;
        _passed = null;
        // lange Waffen (Speer, Langschwert) reichen weiter, wie der Server es rechnet
        if (!away && _client.PickCreature(AimEye, AimLook, AttackReach + (ItemRegistry.Tool(_client.Inventory.SelectedStack.Id)?.ExtraReach ?? 0), HuntsFish(), swarm: swarm) is { } c)
        {
            // Loren stehen mitten im Block ihres Gleises: Da zählt, was der Blick wirklich zuerst trifft
            double blockDist = Target is not { } t ? double.MaxValue : _client.Wagons.ContainsKey(c.Id) ? t.Distance : (t.Block.Center - AimEye).Length - 0.5;
            if (c.Distance >= blockDist && StrikesThrough(c.Id, c.Distance)) (_passed, blockDist) = (Target, double.MaxValue);
            if (c.Distance < blockDist) { TargetCreature = c.Id; Target = null; }
        }
        WorkTarget = null;
        if (Target is { } t2 && _client.World.GetBlock(t2.Block) == BlockIds.WorkSpot
            && _client.Workpieces.TryGetValue(t2.Block, out var w) && w.Recipe >= 0)
        {
            var b = t2.Block;
            WorkTarget = Workpieces.Aim(w, new Vec3d(AimEye.X - b.X, AimEye.Y - b.Y, AimEye.Z - b.Z), AimLook);
        }
        ChiselTarget = null;
        if (AimingAtChisel(out var cp))
            ChiselTarget = Chiseled.Pick(MoreCuts.ShapeOf(_client.World, cp, _client.World.GetBlock(cp)), new Vec3d(AimEye.X - cp.X, AimEye.Y - cp.Y, AimEye.Z - cp.Z),
                AimLook);
        AimIron();
        AnvilTarget = null;
        if (Target is { } t3 && _client.World.GetBlock(t3.Block) is var ab && Anvils.Is(ab) && _client.Anvils.TryGetValue(t3.Block, out var view))
        {
            var b = t3.Block;
            AnvilTarget = AnvilWork.Pick(view.Voxels, Anvils.Facing(ab), new Vec3d(AimEye.X - b.X, AimEye.Y - b.Y, AimEye.Z - b.Z),
                AimLook);
        }
        StrikeAim = null;
        if (SmithMode == SmithMode.Auto)
        {
            if (AimingAtAnvil(out var aloneAt) && _client.Anvils.TryGetValue(aloneAt, out var alone) && AutoMark(alone) is { } next) StrikeAim = (aloneAt, next);
        }
        else if (AnvilTarget is { } at && AimingAtAnvil(out var struckAt) && _client.Anvils.TryGetValue(struckAt, out var piece) && piece.Recipe >= 0
            && AnvilMarks.Strike(piece.Voxels, SmithMode, at.Hit.X, at.Hit.Y, at.Hit.Layer, UpsetDir(struckAt)) is { } mark)
        {
            // zu kaltes Metall nimmt keinen Schlag an: Rahmen rot
            bool cold = Forging.PieceMetal(piece.Item.Id) is { } metal && Heat.Of(piece.Item) < Forging.WorkableFrom(metal);
            StrikeAim = (struckAt, cold ? mark with { Works = false } : mark);
        }
    }

    /// <summary>Blick auf ein Werkstück am Boden (mit oder ohne Vorlage).</summary>
    public bool AimingAtWork(out BlockPos pos)
    {
        pos = default;
        if (TargetCreature is not null || Target is not { } t || _client.World.GetBlock(t.Block) != BlockIds.WorkSpot) return false;
        pos = t.Block;
        return true;
    }

    /// <summary>
    /// Klick auf das Werkstück: Klopfen schlägt mit links den anvisierten Würfel ab, Formen setzt mit rechts Ton und nimmt mit links welchen weg
    /// (<see cref="ShapeClay"/>). Ohne Vorlage: Vorlagen zeigen.
    /// </summary>
    public void WorkClick(bool right)
    {
        if (!AimingAtWork(out var pos) || !_client.Workpieces.TryGetValue(pos, out var w)) return;
        if (w.Recipe < 0)
        {
            if (right) _client.UseBlock(pos);
            return;
        }
        if (Workpieces.IsClay(w.Kind))
        {
            ShapeClay(pos, w, right);
            return;
        }
        if (KnapsAlone(out _, out _))
        {
            if (right) return;
            _client.WorkAction(pos, WorkActionKind.Auto);
            _aloneHeld = true;
            return;
        }
        if (!right && WorkTarget is { Floor: false } hit) _client.WorkAction(pos, WorkActionKind.Remove, hit.X, hit.Y, hit.Layer, 1);
    }

    private bool HoldingChisel => ItemRegistry.Tool(_client.Inventory.SelectedStack.Id)?.Kind == ToolKind.Chisel;

    /// <summary>Umbau Schritt 7: Meißel in der Hand und Blick auf Gestein, Holz oder Ziegel: Linksklick meißelt, statt abzubauen.</summary>
    public bool AimingAtChisel(out BlockPos pos)
    {
        pos = default;
        if (TargetCreature is not null || Target is not { } t || !HoldingChisel || !Chiseled.CanChisel(_client.World.GetBlock(t.Block))) return false;
        pos = t.Block;
        return true;
    }

    /// <summary>Umbau Schritt 7: auf den angezielten Würfel schlagen (der Server prüft Hammer, Abstand und Material).</summary>
    public bool StrikeChisel()
    {
        if (!AimingAtChisel(out var pos) || ChiselTarget is not { } c) return false;
        SwingHand();
        _client.Chisel(pos, c.X, c.Y, c.Z, ChiselWidth);
        return true;
    }

    /// <summary>Hammer in der Hand und Blick auf den Amboss: Linksklick schmiedet, statt abzubauen.</summary>
    private bool AimingAtAnvil(out BlockPos anvil)
    {
        anvil = default;
        if (TargetCreature is not null || Target is not { } t || !Anvils.Is(_client.World.GetBlock(t.Block))) return false;
        if (!ToolForms.CanForge(ItemRegistry.Tool(_client.Inventory.SelectedStack.Id))) return false;
        anvil = t.Block;
        return true;
    }

    /// <summary>
    /// Amboss-Umbau, Teil C: mit dem Hammer auf den angezielten Würfel schlagen, im gewählten Modus. Falsch, wenn kein Würfel im Blick ist.
    /// </summary>
    public bool StrikeAnvil()
    {
        if (!AimingAtAnvil(out var anvil)) return false;
        if (SmithMode == SmithMode.Auto)
        {
            if (!_client.Anvils.TryGetValue(anvil, out var v) || v.Recipe < 0) return false;
            _client.SmithAction(SmithActionKind.Hammer, anvil, mode: SmithMode.Auto);
            AnvilStruck?.Invoke(anvil);
            return true;
        }
        if (AnvilTarget is not { } t)
        {
            _client.AnvilHit(anvil);
            return false;
        }
        _client.SmithAction(SmithActionKind.Hammer, anvil, t.Hit.X, t.Hit.Y, SmithMode, UpsetDir(anvil), layer: t.Hit.Layer);
        AnvilStruck?.Invoke(anvil);
        return true;
    }

    /// <summary>So lange (Sekunden) rauscht nach einem Schlag kein zweiter.</summary>
    private const double SwishGap = 0.35;

    private ulong _swished;

    /// <summary>Der Schlag durch die Luft: nach einem Tier, einem Fisch oder ins Leere. Wer auf einen Block, einen Karren oder ein Boot zeigt, holt nicht aus.</summary>
    private void Swish()
    {
        ulong now = Time.GetTicksMsec();
        if (now - _swished < SwishGap * 1000) return;
        _swished = now;
        var (sound, gain, pitch) = Sounds.Swung(_client.Inventory.SelectedStack);
        Audio?.PlayOwn(sound, gain, pitch);
    }

    private void TryAttack()
    {
        if (_playerAim >= 0 || !AimingAtAnvil(out _) && Swings)
        {
            _swing.Press(_client.Inventory.SelectedStack.Id);
            return;
        }
        SwingHand(); // Teil 7
        if (AimingAtAnvil(out _))
        {
            if (_attackTimer > 0) return;
            _attackTimer = SmithMode == SmithMode.Auto ? AutoWork.SmithSeconds : Forging.StrikeSeconds;
            StrikeAnvil();
            return;
        }
        if (TargetCreature is not { } id || _attackTimer > 0) return; // Fisch, Karren, Boot, Wagen: Das wirkt sofort
        if (_client.Entities.TryGetValue(id, out var e) && e.Kind is Selfcraft.Core.Entities.EntityKind.Fish or Selfcraft.Core.Entities.EntityKind.Butterfly) Swish();
        // etwas länger als die Pause beim Server, damit kein Schlag verfällt
        _attackTimer = System.Math.Max(AttackCooldown, ToolForms.AttackSeconds(ItemRegistry.Tool(_client.Inventory.SelectedStack)) + 0.1);
        _swing.Rest(_attackTimer);
        _client.Attack(id);
    }

    private bool HoldingFood
    {
        get
        {
            var s = _client.Inventory.SelectedStack;
            return !s.IsEmpty && ItemRegistry.Exists(s.Id) && (ItemRegistry.Get(s.Id).IsFood || Wrapping.CanEat(s) || Selfcraft.Core.Content.Canning.HandUse(s) || HoldingHealing);
        }
    }

    /// <summary>Ein Heilmittel in der Hand und verletzt genug, dass es etwas bringt (sonst bleibt es liegen wie Essen bei vollem Bauch).</summary>
    private bool HoldingHealing => Healing.Of(_client.Inventory.SelectedStack.Id) is not null && _client.Stats is { } st && st.Health < st.MaxHealth - 0.01f;

    /// <summary>
    /// Rechtsklick: Beeren pflücken, Feuerstelle, Brenngrube oder Gefäß öffnen (mit dem Feuerbohrer: anzünden), sonst Block setzen.
    /// Mit Umschalt wird auch an solche Blöcke gebaut. Essen läuft über das Halten der Taste.
    /// </summary>
    private void RightClick()
    {
        var held = _client.Inventory.SelectedStack;
        if (TargetCreature is { } swarm && _client.Entities.TryGetValue(swarm, out var bees) && bees.Kind == Selfcraft.Core.Content.Thrown.ThrownKinds.BeeMob) UpdateTarget(use: true);
        if (_working) return; // mitten in der Arbeit an einem Stamm: erst loslassen, dann öffnet, setzt und bedient die Taste wieder etwas
        if (_passed is { } plant && BlockRegistry.Get(_client.World.GetBlock(plant.Block)).Interactable) (TargetCreature, Target) = (null, plant); // Beeren pflücken, auch wenn dahinter ein Tier steht
        if (RodTakesClick()) return; // Angel: auswerfen, einholen, anschlagen (HandleAngling)
        // Jeder Ausgang hier heißt, dass der Klick in der Welt etwas tut: Bis zum Loslassen wird dann nichts gegessen. Am Ende wird die Taste wieder frei.
        bool free = !_press.Taken;
        _press.Take();
        if (ContentClick(held, TargetCreature, Target)) return; // Inhaltspakete (game/content/), vor allem, was die Taste sonst täte
        // Karren: öffnen, mit Umschalt anspannen oder abspannen; Boot: bauen, einsteigen, mit Umschalt der Laderaum
        if (TargetCreature is { } kid && _client.Entities.TryGetValue(kid, out var cart) && cart.Kind is Selfcraft.Core.Entities.EntityKind.Cart or Selfcraft.Core.Entities.EntityKind.Boat)
        {
            _client.UseEntity(kid, KeyMap.Held(GameAction.Sneak));
            _placeTimer = 1e9;
            return;
        }
        if (ClickWagon() || UseOnOwnBoat(held.Id) || LaunchBoat(held.Id)) // PlayerController.Wagon.cs
        {
            _placeTimer = 1e9;
            return;
        }
        // Knochen aufsammeln, Ausbeute eines ausgenommenen Kadavers öffnen. Ausnehmen selbst geht durch Halten (HandleBlockActions).
        if (TargetCreature is { } rid && _client.Entities.TryGetValue(rid, out var remains) && Selfcraft.Core.Entities.Remains.Is(remains.Kind))
        {
            if (!CanStartButcher(remains)) _client.UseEntity(rid);
            _placeTimer = 1e9; // nicht wiederholen, solange die Taste gehalten wird
            return;
        }
        // betäubtes Tier: ans Seil nehmen oder loslassen
        if (AimingAtSleeper(out int sleeper))
        {
            _client.UseEntity(sleeper);
            _placeTimer = 1e9;
            return;
        }
        // Jagd: mit Bogen oder Speer wird gehalten und losgelassen (HandleShoot), Tiere werden nicht angesehen
        if (Hunting.IsRanged(held.Id) && !AimingAtUsable()) return;
        // Huhn ansehen (Art, Generation, Futter); gefüttert wird über Trog oder Körner am Boden
        if (TargetCreature is { } cid && _client.Entities.TryGetValue(cid, out var creature) && (creature.Kind == Selfcraft.Core.Entities.EntityKind.Chicken || Selfcraft.Core.Entities.Livestock.Is(creature.Kind)))
        {
            // Vintage-Treue 8, Teil 2: mit leerem Eimer wird gemolken (Halten, HandleButcher)
            if (CanStartMilk(creature) || CanStartShear(creature)) { _placeTimer = 1e9; return; }
            if (free) _press.Release(); // nur angesehen: Neben einem Tier darf man essen und sich verbinden
            UseAnimal(creature); // PlayerController.Plow.cs
            return;
        }
        if (UseHitchedPlow()) return; // PlayerController.Plow.cs
        // Feuerbohrer oder Fackel auf etwas, das brennt: Anzünden geht durch Halten (HandleIgnite), hier nichts öffnen oder setzen
        if (AimingAtIgnitable(out _))
        {
            _placeTimer = 1e9;
            return;
        }
        if (AimingAtBush(out _, out _)) // Beerenstrauch: pflücken und schneiden geht durch Halten (HandleTend)
        {
            _placeTimer = 1e9;
            return;
        }
        // Läuferstein der Handmühle und gefüllte Obstpresse: Drehen geht durch Halten (HandleGrind); an der Seite öffnet Rechtsklick die Mühle
        if (AimingAtCrank(out _))
        {
            _placeTimer = 1e9;
            return;
        }
        if (PressDrill(held.Id)) // Handbohrer: drehen, Kern ansehen, Kopf und Stangen einsetzen (PlayerController.CoreDrill.cs)
        {
            _placeTimer = 1e9;
            return;
        }
        // Werkstück am Boden: ohne Vorlage die Vorlagen zeigen, beim Formen Ton setzen (Halten wiederholt)
        if (AimingAtWork(out var workPos))
        {
            if (_client.Workpieces.TryGetValue(workPos, out var piece) && piece.Recipe >= 0)
            {
                if (Workpieces.IsClay(piece.Kind)) WorkClick(right: true);
                _placeTimer = Workpieces.IsClay(piece.Kind) ? WorkPause() : 1e9;
            }
            else
            {
                _client.UseBlock(workPos);
                _placeTimer = 1e9;
            }
            return;
        }
        // Leerer Eimer auf Wasser: füllen. Der Blick geht sonst durch Wasser hindurch auf den Grund
        if (held.Id == ItemIds.Bucket && !KeyMap.Held(GameAction.Sneak) && _client.AimAtWater(AimEye, AimLook, Reach) is { } water)
        {
            _client.UseBlock(water, many: KeyMap.Held(GameAction.Sprint)); // mit Strg nur einen Liter
            _placeTimer = 1e9;
            return;
        }
        if (Target is { } hit)
        {
            ushort id = _client.World.GetBlock(hit.Block);
            if (QuenchClick(id, hit.Block)) return; // PlayerController.Quench.cs
            if (HammerClick(held.Id, hit, id)) return; // Geologenhammer (PlayerController.Prospect.cs)
            if (RamClick(held.Id, hit.Block)) return; // Holzstampfer (PlayerController.Earthen.cs)
            if (_working = AimingAtJob(out _)) return; // Stamm zerlegen, am Boden Liegendes bearbeiten: Schlag auf Schlag, solange die Taste gehalten wird (PlayerController.GroundWork.cs)
            if (Blazes.Douses(held.Id) && Blazes.Near(_client.World, hit.Block)) // Eimer Wasser ins Feuer
            {
                _client.UseBlock(hit.Block);
                _placeTimer = 1e9;
                return;
            }
            // Destille: sie kommt immer oben auf Feuerstelle oder Herd, egal welche Seite man anklickt
            if ((held.Id == BlockIds.Still || Larder.IsSaltPan(held.Id) || Selfcraft.Core.Content.PantryIds.IsCooker(held.Id) || Selfcraft.Core.Content.DyeingIds.IsKettle(held.Id) || Selfcraft.Core.Content.PreserveIds.IsKettle(held.Id)) && StillStand.Carries(held.Id, id)
                && BlockRegistry.Get(_client.World.GetBlock(hit.Block.Offset(0, 1, 0))).Replaceable)
            {
                _client.RequestPlace(hit.Block.Offset(0, 1, 0));
                _placeTimer = 1e9;
                return;
            }
            // Räuchergestell: es stellt sich über die Pfanne, ebenso gleich, welche Seite man anklickt
            if (Larder.IsRack(held.Id) && Larder.IsPan(id) && BlockRegistry.Get(_client.World.GetBlock(hit.Block.Offset(0, 1, 0))).Replaceable)
            {
                _client.RequestPlace(hit.Block.Offset(0, 1, 0));
                _placeTimer = 1e9;
                return;
            }
            // Feuerstein klopfen, Ton formen: Werkstück oben auf festen Boden legen; leere Waschpfanne in Sand oder Kies tauchen
            if (Workpieces.KindFor(held.Id) != WorkKind.None && Workpieces.IsWorkSurface(id) && hit.NormalY == 1 && !(KeyMap.Held(GameAction.Sneak) && KeyMap.Held(GameAction.Sprint)) // damit ein Haufen
                || held.Id == ItemIds.WashPan && Panning.FilledWith(id) != 0)
            {
                _client.UseBlock(hit.Block);
                _placeTimer = 1e9;
                return;
            }
            // Gussform auf den Boden stellen (nur von oben)
            if (Metals.MoldOf(held.Id) is not null && hit.NormalY == 1 && !BlockRegistry.Get(id).Interactable && (BlockRegistry.IsOpaque(id) || Shapes.FaceFull(id, 2)))
            {
                _client.UseBlock(hit.Block);
                _placeTimer = 1e9;
                return;
            }
            // Bandverbinder: Rolle merken und zweite Rolle wählen (der Server prüft alles); auf andere Blöcke nur, solange eine Rolle gemerkt ist
            if (held.Id == ItemIds.BandLink && (Belt.IsRoller(id) || _client.BandStart is not null))
            {
                _client.UseBlock(hit.Block);
                _placeTimer = 1e9;
                return;
            }
            // Freileitung: von Ende zu Ende spannen (der Server prüft alles); auf andere Blöcke nur, solange ein Ende gewählt ist
            if (held.Id == ItemIds.OverheadWire && (Overheads.Is(id) || _client.WireStart is not null))
            {
                _client.UseBlock(hit.Block);
                _placeTimer = 1e9;
                return;
            }
            // Karren abstellen, Lore und Grubenlok aufs Gleis setzen
            if (held.Id == ItemIds.Cart || Wagons.OfItem(held.Id) is not null)
            {
                _client.UseBlock(hit.Block);
                _placeTimer = 1e9;
                return;
            }
            // Hacken, Säen, Acker düngen (auch über die Pflanze darauf)
            if (ItemRegistry.Tool(held.Id)?.Kind == ToolKind.Hoe && Soil.CanTill(id)
                || Farming.PlantedBy(held.Id) is not null && Soil.IsFarmland(id)
                || Nutrients.IsFertilizer(held.Id) && (Soil.IsFarmland(id) || Farming.CropOf(id) is not null || BerryBushes.Is(id) || BerryBushes.Is(_client.World.GetBlock(hit.Block.Offset(0, 1, 0)))))
            {
                _client.UseBlock(hit.Block);
                return;
            }
            if (PlantClick(held.Id, hit, id)) return; // Steckling in den Boden (PlayerController.Berries.cs)
            // Vintage Story: mit Umschalt abstellen (Töpferware), Feuerstelle (Trockengras) und Feuerholzstapel beginnen, nachlegen, Brenngrube aufbauen
            if (KeyMap.Held(GameAction.Sneak) && (SneakUse(id, held.Id, FaceOf(hit)) || WoolSneakUse(hit.Block, id, held.Id)))
            {
                _client.UseBlock(hit.Block, sneak: true, AimSpot(hit, id), many: KeyMap.Held(GameAction.Sprint), FaceOf(hit), ShelfFine(hit));
                _placeTimer = 0.25;
                return;
            }
            // Konstruktionsblock: Kabel oder Verkleidung hinein, mit leerer Hand das Kabel heraus; mit Umschalt wird daran gebaut
            if (id == BlockIds.Construct && !KeyMap.Held(GameAction.Sneak) && (Constructs.Fits(held.Id) || held.IsEmpty && Constructs.CableAt(_client.World, hit.Block) is not null))
            {
                if (held.IsEmpty) _client.UseBlock(hit.Block);
                else _client.RequestPlace(hit.Block);
                _placeTimer = 1e9; // einmal je Klick, sonst käme der nächste Block gleich davor
                return;
            }
            // Leiter auf Leiter: sie wächst am Ende weiter (einzeln je Klick), ebenso ein Hubtor nach oben; das Ernte-Portal kommt auf eine Feldschiene
            if ((Ladders.Is(id) && Ladders.Is(held.Id) || Gates.IsLift(id) && held.Id == Gates.ItemOf(id)
                || Estate.IsRail(id) && held.Id == BlockIds.FieldGantry) && !KeyMap.Held(GameAction.Sneak))
            {
                _client.UseBlock(hit.Block);
                _placeTimer = 0.3;
                return;
            }
            // Putz und Fachwerk streichen, Muster am Fachwerk und an gestampfter Erde wechseln: einmal je Klick; mit Umschalt nicht
            if ((Masonry.Reacts(id, held.IsEmpty ? (ushort)0 : held.Id) || held.IsEmpty && Earthen.IsRammed(id)) && !KeyMap.Held(GameAction.Sneak))
            {
                _client.UseBlock(hit.Block);
                _placeTimer = 1e9;
                return;
            }
            // Kerzenbund: eine weitere Kerze dazustellen
            if (held.Id == Lamps.Candle && Lamps.BunchCount(id) > 0 && !KeyMap.Held(GameAction.Sneak))
            {
                _client.UseBlock(hit.Block);
                _placeTimer = 0.3;
                return;
            }
            // Ruinen-Zierat: mit Pechleim wiederherstellen (einmal je Klick)
            if (held.Id == ItemIds.Pitch && Clutter.IsBrittle(id) && !KeyMap.Held(GameAction.Sneak))
            {
                _client.UseBlock(hit.Block);
                _placeTimer = 1e9;
                return;
            }
            // Laterne mit Silber, Gold oder Elektrum auslegen (einmal je Klick)
            if (!KeyMap.Held(GameAction.Sneak) && Lanterns.Lined(id, Lanterns.LiningOf(held)) is not null)
            {
                _client.UseBlock(hit.Block);
                _placeTimer = 1e9;
                return;
            }
            // Schmuck: einen Blumentopf über eine Pflanze stülpen, einen Wandbehang nach unten verlängern
            if (Decor.TakesClick(held.Id, id) && !KeyMap.Held(GameAction.Sneak))
            {
                _client.UseBlock(hit.Block);
                _placeTimer = 0.3;
                return;
            }
            // Pilzzucht: Trockengras auf Erde auslegen, Brut und Wachs in die Kerben
            if (!KeyMap.Held(GameAction.Sneak) && ShroomFarm.TakesClick(_client.World, hit.Block, held.Id, hit.NormalY == 1))
            {
                _client.UseBlock(hit.Block);
                _placeTimer = 0.25;
                return;
            }
            if (Shelves.Is(id) && !Shelves.IsSign(id) && Modern.ItemOf(id) == held.Id && !KeyMap.Held(GameAction.Sneak)) // Regal an Regal: es wächst weiter
            {
                if (Shelves.Grow(_client.World, hit.Block, id, AimSpot(hit, id)) is { } next && !PlayerBody.Intersects(_body.Position, next.Pos)) _client.RequestPlace(next.Pos, next.Face);
                return;
            }
            if (!KeyMap.Held(GameAction.Sneak) && ExtendRail(held.Id, hit, id)) return; // Gleis an Gleis (PlayerController.Rails.cs)
            // Eimer mit Wasser oder Eis: auf den Boden auskippen (der Server prüft, was darin ist)
            if (held.Id is ItemIds.BucketWater or ItemIds.IceBucket && hit.NormalY == 1 && IceVessels.CanStandOn(id) && !KeyMap.Held(GameAction.Sneak))
            {
                _client.UseBlock(hit.Block, many: KeyMap.Held(GameAction.Sprint));
                _placeTimer = 1e9;
                return;
            }
            if (HandFed.Is(id) && !KeyMap.Held(GameAction.Sneak)) // Nest, Trog, Pochwerk, Lehmbackofen, Rennofen: gehalten legt die Taste weiter nach, herausgenommen wird einmal je Klick
            {
                if (free || !held.IsEmpty) _client.UseBlock(hit.Block, many: KeyMap.Held(GameAction.Sprint));
                _placeTimer = held.IsEmpty || Tongs.Ready(held) ? 1e9 : 0.25;
                return;
            }
            if (id is BlockIds.BerryBushRipe or BlockIds.GrapeVineRipe || ((BlockRegistry.Get(id).Interactable || BlockRegistry.IsLoose(id) || held.IsEmpty && Selfcraft.Core.Content.SnuffedLamps.HandSwitched(id)) && !KeyMap.Held(GameAction.Sneak)))
            {
                if (Selfcraft.Core.Content.HouseIds.Is(id, Selfcraft.Core.Content.HousePart.Mirror) && ContainerRules.KindOf(id) == ContainerKind.None) LookedInMirror?.Invoke(); // sich im Spiegel ansehen
                _client.UseBlock(hit.Block, spot: AimSpot(hit, id), many: KeyMap.Held(GameAction.Sprint), face: FaceOf(hit), fine: ShelfFine(hit));
                // Nicht wiederholen, solange die Taste gehalten wird. Nur Trockengras legt man im Strohbeet weiter nach, und von einem Haufen nimmt man weiter, außer mit einem Block in der Hand, der stünde danach an seiner Stelle
                bool bedding = ShroomBeds.IsBed(id) && held.Id == ItemIds.DryGrass;
                _placeTimer = bedding || GroundPiles.IsPlace(id) && !BlockRegistry.Exists(held.Id) && _client.Displays.TryGetValue(hit.Block, out var heaped) && GroundPiles.IsHeap(heaped) ? 0.25 : 1e9;
                return;
            }
        }
        if (free) _press.Release();
        // Handterminal: das Lager per Funk (der Server prüft Ladung und Reichweite)
        if (held.Id == ItemIds.HandTerminal)
        {
            _client.OpenHandTerminal();
            _placeTimer = 1e9;
            return;
        }
        if (held.Id == ItemIds.DrillCore)
        {
            _client.ShowCore();
            _placeTimer = 1e9;
            return;
        }
        if (held.Id == ItemIds.OreScanner) Ping();
        else if (!HoldingFood) TryPlace();
    }

    /// <summary>Die Stelle des Blocks, auf die der Blick zeigt (Platz im Regal, <see cref="Shelves.Aim"/>).</summary>
    private PlaceSpot AimSpot(in RayHit hit, ushort block) => Hives.Is(block) || Hives.IsExtractor(block)
        ? Hives.Aim(hit.Block, block, AimEye, AimLook, hit.Distance) // welches Rähmchen, welche Wabe
        : Selfcraft.Core.Content.FurnishIds.IsGomoku(block) ? Selfcraft.Core.Content.Gomoku.Aim(hit.Block, block, AimEye, AimLook) // welche Kreuzung
        : Selfcraft.Core.Content.Cabinets.Is(block) ? Selfcraft.Core.Content.Cabinets.Aim(hit.Block, block, AimEye, AimLook, hit.Distance)
        : Shelves.Aim(hit.Block, block, AimEye, AimLook, hit.Distance);

    /// <summary>Nummer der getroffenen Seite, wie in <c>PowerNet.Dirs</c>: 0 +X, 1 −X, 2 +Y, 3 −Y, 4 +Z, 5 −Z.</summary>
    private static byte FaceOf(in RayHit hit) => hit switch { { NormalX: > 0 } => 0, { NormalX: < 0 } => 1, { NormalY: > 0 } => 2, { NormalY: < 0 } => 3, { NormalZ: > 0 } => 4, { NormalZ: < 0 } => 5, _ => Core.Net.UseBlockMsg.NoFace };

    /// <summary>Geht Umschalt + Rechtsklick mit diesem Gegenstand an diese Seite des Blocks an den Server (statt einen Block zu setzen)?</summary>
    private static bool SneakUse(ushort block, ushort held, byte face)
    {
        bool top = face == 2;
        if (SneakBag(block, held, top) is { } bag) return bag; // Tasche hinstellen oder aufnehmen
        if (TreeSeeds.IsSeed(held)) return top && Soil.CanPlant(block); // Baumsamen in den Boden stecken
        if (GroundPiles.BuildsOn(block, held)) return false; // Steine auf einen Haufen bauen
        if (Selfcraft.Core.Content.HearthIds.IsBench(block)) return held == 0; // Paket Hearth: sich auf die Ofenbank legen
        if (Selfcraft.Core.Content.FurnishIds.IsLabelChest(block) || Selfcraft.Core.Content.FurnishIds.IsGomoku(block)) return held == 0; // beschriften, Brett abräumen
        if (Selfcraft.Core.Content.HouseIds.Is(block) && Selfcraft.Core.Content.HouseIds.PartOf(block) is Selfcraft.Core.Content.HousePart.Tub or Selfcraft.Core.Content.HousePart.Toilet) return held == 0; // Stöpsel ziehen, spülen
        if (Selfcraft.Core.Content.PreserveIds.IsKind(ContainerRules.KindOf(block))) return held == 0; // Dampf ablassen, alles herausnehmen
        var kind = ContainerRules.KindOf(block);
        if (kind is ContainerKind.Campfire or ContainerKind.GroundStorage or ContainerKind.PitKiln or ContainerKind.FirewoodPile or ContainerKind.Stove)
            return (held != 0 || GroundPiles.IsPlace(block)) && !Built.Is(held) // Bauteile baut man daneben, den Schornstein gleich auf den Herd
                && !(kind is ContainerKind.Campfire or ContainerKind.Stove && BlockRegistry.IsOpaque(held) && FireRules.FuelSeconds(held) == 0 && FireRules.Cooked(held) == 0); // ebenso, was darin weder brennt noch gart
        if (kind == ContainerKind.Oven) return held == ItemIds.Firewood || Baking.Bakes(held); // Holz nachlegen, Teig oder Pastete einschieben
        if (kind == ContainerKind.Forge) return held == 0 || !BlockRegistry.Exists(held) && (ContainerRules.Accepts(kind, ContainerRules.FuelSlot, held) || ContainerRules.Accepts(kind, ContainerRules.ForgeHeatSlot, held)); // Holzkohle oder ein Stück in die Glut, mit leerer Hand das Stück heraus
        if (kind == ContainerKind.SmokeRack) return held == 0 || Larder.JobFor(held) is not null; // alles Fertige abnehmen, so viele aufhängen, wie passen
        if (kind == ContainerKind.DryRack) return held == 0 || Larder.DryJobFor(held) is not null; // ebenso
        if (Shelves.PlacesOf(kind) > 0) return held != 0 && !BlockRegistry.Exists(held); // so viele Stück, wie auf den Platz passen; Blöcke baut man daneben
        if (kind == ContainerKind.SmokePan) return held == 0 || Larder.SmolderHours(held) > 0;
        if (kind is ContainerKind.FruitPress or ContainerKind.SolderTable) return held == 0; // Eimer und Früchte wieder herausnehmen, den Lötplatz abräumen
        if (kind is ContainerKind.MagazineHive or ContainerKind.Extractor) return held == 0; // das obere Magazin abnehmen, ein Rähmchen aus der Schleuder
        if (IceVessels.Of(kind) is not null) return Melting.Is(held) || held == 0 && kind == ContainerKind.Barrel; // Eis und Schnee hinein, so viele, wie passen; die leere Hand öffnet das Fenster des Fasses
        if (IceVessels.IsBucket(held)) return top && IceVessels.CanStandOn(block); // Eimer hinstellen
        if (Furniture.IsTable(block)) return held != 0 && top && GroundPiles.Layout(held).Spots > 0; // auf dem Tisch abstellen
        if (face is 0 or 1 or 4 or 5 && GroundPiles.IsLong(held)) return (BlockRegistry.IsOpaque(block) || Shapes.FaceFull(block, face)) && !BlockRegistry.Get(block).Interactable; // an die Wand lehnen
        if (held == 0 || !top || !BlockRegistry.IsOpaque(block) && !Shapes.FaceFull(block, 2) || BlockRegistry.Get(block).Interactable) return false;
        return held is ItemIds.DryGrass or ItemIds.Firewood || GroundPiles.Layout(held).Spots > 0;
    }

    /// <summary>Feuerbohrer oder Fackel in der Hand und Blick auf etwas, das sich anzünden lässt.</summary>
    public bool AimingAtIgnitable(out BlockPos pos)
    {
        pos = default;
        if (TargetCreature is not null || Target is not { } t) return false;
        if (GameServer.IgniteSecondsAt(_client.World.GetBlock, t.Block, _client.Inventory.SelectedStack.Id) <= 0) return false;
        pos = t.Block;
        return true;
    }

    private double _breakFactor = 1;

    /// <summary>Sekunden zwischen zwei Schlägen, die abprallen: langsamer als beim Abbauen, damit man merkt, dass nichts vorangeht.</summary>
    private const double BounceBeat = 0.45;

    /// <summary>Der Schlag prallt ab: eigener Klang, bei Metall am Fels dazu Funken an der getroffenen Fläche. Der Block bekommt keinen Riss.</summary>
    private void Bounce(in RayHit hit, BlockDef def)
    {
        var (sound, pitch) = Sounds.Bounce(_client.Inventory.SelectedStack, def.Id);
        Audio?.Play(sound, hit.Block.Center, 0.8f, pitch);
        if (sound == Sound.Chisel) Bounced?.Invoke(hit.Block.Center + new Vec3d(hit.NormalX, hit.NormalY, hit.NormalZ) * 0.52);
    }

    /// <summary>Die Handmühle, die der Spieler gerade von Hand dreht, oder null.</summary>
    public BlockPos? GrindingAt { get; private set; }

    private double _grindPhase;

    private double _grindTimer;

    /// <summary>Blick von oben auf die Handmühle (Vintage Story: oben halten mahlt, unten öffnet), mit leerer Hand oder einem Gegenstand, der sich nicht setzen lässt.</summary>
    private bool AimingAtQuernTop(out BlockPos pos)
    {
        pos = default;
        if (TargetCreature is not null || Target is not { } t || t.NormalY != 1 || !Selfcraft.Core.Content.Querns.Is(_client.World.GetBlock(t.Block))) return false;
        pos = t.Block;
        return true;
    }

    /// <summary>Etwas, das man mit gehaltener rechter Taste dreht: der Läuferstein der Handmühle, die Spindel der gefüllten Obstpresse, die Kurbel der Honigschleuder.</summary>
    private bool AimingAtCrank(out BlockPos pos)
    {
        if (AimingAtQuernTop(out pos)) return true;
        if (AimingAtWheel(out pos)) return true; // Töpferscheibe (content/Kiln.cs)
        if (TargetCreature is null && Target is { } stove && Selfcraft.Core.Content.SteelIds.IsHearth(_client.World.GetBlock(stove.Block)) && _client.Inventory.SelectedStack.Id == Selfcraft.Core.Content.SteelIds.Rabble
            && Selfcraft.Core.Content.Puddling.View(_client.Displays.GetValueOrDefault(stove.Block)) is { } bath && Selfcraft.Core.Content.Puddling.WantsStirring(bath)) // Puddelofen: rühren, solange das Eisen kocht
        {
            pos = stove.Block;
            return true;
        }
        if (TargetCreature is not null || Target is not { } t || KeyMap.Held(GameAction.Sneak) || !_client.Inventory.SelectedStack.IsEmpty) return false;
        if (_client.World.GetBlock(t.Block) is var turned && Hives.IsExtractor(turned))
        {
            // Honigschleuder: kurbeln, solange Honig in den Rähmchen ist; unten am Hahn greift man nach dem Eimer
            var spun = Extracting.View(_client.Displays.GetValueOrDefault(t.Block));
            if (!spun.Work || spun.Bucket > 0 && AimSpot(t, turned).Y == 1) return false;
            pos = t.Block;
            return true;
        }
        if (_client.World.GetBlock(t.Block) is var bellows && Metalwork.IsHandBellows(bellows)) // Blasebalg: treten, solange er in einen Ofen bläst
        {
            var fire = Metalwork.Blown(t.Block, bellows);
            if (!ContainerRules.HasFire(ContainerRules.KindOf(_client.World.GetBlock(fire)))) return false;
            pos = t.Block;
            return true;
        }
        if (Selfcraft.Core.Content.PantryRules.Cranks(_client.World.GetBlock(t.Block), PantryNumber(t.Block))) // Rösttrommel drehen, im Kupferkessel rühren
        {
            pos = t.Block;
            return true;
        }
        if (AimingAtReel(pos = t.Block)) return true; // Seidenhaspel (content/Dyeing.cs)
        if (AimingAtWool(t.Block, out pos)) return true; // Spinnrad und Webstühle (PlayerController.Wool.cs)
        if (FieldMachines.IsThresher(_client.World.GetBlock(t.Block))) // Dreschmaschine: kurbeln, solange es zu dreschen gibt; unten am Kasten nimmt man heraus
        {
            if (!FieldMachines.Thresher(_client.Displays.GetValueOrDefault(t.Block)).Work || FieldMachines.AtGrainBox(AimEye.Y + AimLook.Y * t.Distance - t.Block.Y)) return false;
            pos = t.Block;
            return true;
        }
        if (Meadow.IsChurn(_client.World.GetBlock(t.Block))) // Butterfass: stampfen, solange Milch darin ist
        {
            if (!Churning.HasWork(Churning.View(_client.Displays.GetValueOrDefault(t.Block)))) return false;
            pos = t.Block;
            return true;
        }
        if (ContainerRules.KindOf(_client.World.GetBlock(t.Block)) != ContainerKind.FruitPress
            || !_client.Displays.TryGetValue(t.Block, out var items) || items.Length < Drinks.Slots
            || Drinks.CanPress(items[Drinks.FruitSlot], items[Drinks.BucketSlot]) == 0) return false;
        pos = t.Block;
        return true;
    }

    /// <summary>
    /// Handmühle von Hand drehen wie in Vintage Story: rechte Maustaste auf dem Läuferstein halten. Solange gehalten wird, meldet das
    /// Spiel das alle <see cref="PowerNet.HandPingSeconds"/> Sekunden; der Server mahlt dann so schnell wie mit voller Kraft.
    /// </summary>
    private void HandleGrind(double delta)
    {
        if (!KeyMap.Held(GameAction.Use) || !AimingAtCrank(out var pos))
        {
            GrindingAt = null;
            _grindTimer = 0;
            return;
        }
        GrindingAt = pos;
        _grindTimer -= delta;
        if (_grindTimer > 0) return;
        _grindTimer = PowerNet.HandPingSeconds;
        _client.Grind(pos);
    }

    private double _strikeTimer;

    private void StopIgnite()
    {
        _igniteTarget = null;
        _igniteProgress = 0;
        _igniteDone = false;
    }

    /// <summary>
    /// Anzünden wie in Vintage Story: rechte Maustaste mit Feuerbohrer oder Fackel halten (Feuerstelle 3 s, Brenngrube und Meiler 4 s).
    /// Beim Drücken und nach der Haltezeit geht je eine Nachricht an den Server, der die Zeit nachprüft.
    /// </summary>
    private void HandleIgnite(double delta)
    {
        if (!KeyMap.Held(GameAction.Use) || !AimingAtIgnitable(out var pos))
        {
            StopIgnite();
            return;
        }
        if (_igniteTarget != pos)
        {
            StopIgnite();
            _igniteTarget = pos;
            _client.Ignite(pos, false);
        }
        if (_igniteDone) return;
        // Ton: Funken schlagen, solange man hält
        _strikeTimer -= delta;
        if (_strikeTimer <= 0)
        {
            _strikeTimer = 0.45;
            Audio?.Play(Sound.FlintStrike, pos.Center);
        }
        _igniteProgress += delta / GameServer.IgniteSecondsAt(_client.World.GetBlock, pos, _client.Inventory.SelectedStack.Id);
        if (_igniteProgress < 1) return;
        _igniteDone = true;
        _igniteProgress = 0;
        _client.Ignite(pos, true);
    }

    /// <summary>Kadaver, der noch nicht ausgenommen ist, und ein Messer in der Hand.</summary>
    private bool CanStartButcher(ClientEntity e) =>
        e.Kind == Selfcraft.Core.Entities.EntityKind.Carcass && !Selfcraft.Core.Entities.Remains.UnpackButchered(e.Count)
        && Selfcraft.Core.Entities.Remains.CanButcher(_client.Inventory.SelectedStack.Id)
        || CanStartMilk(e) || CanStartShear(e);

    /// <summary>Ein ausgewachsenes Schaf und die Schere in der Hand (Content/Wool); ob das Vlies lang genug ist, prüft der Server.</summary>
    private bool CanStartShear(ClientEntity e) =>
        Selfcraft.Core.Content.Wool.Fleece.Grows(e.Kind, (byte)e.ItemId) && Selfcraft.Core.Content.ToolItems.IsShears(_client.Inventory.SelectedStack.Id);

    /// <summary>Vintage-Treue 8, Teil 2: ein melkbares Weibchen und ein leerer Eimer in der Hand (ob es Milch gibt, prüft der Server).</summary>
    private bool CanStartMilk(ClientEntity e) =>
        Selfcraft.Core.Entities.Livestock.Of(e.Kind) is { Milkable: true } && e.ItemId == Selfcraft.Core.Entities.Livestock.Female
        && _client.Inventory.SelectedStack.Id == Selfcraft.Core.Items.ItemIds.Bucket;

    private double _workBeat;

    /// <summary>Ton zu einer Arbeit, für die man die Taste hält: gleich beim Anfang, dann in ungefähr gleichen Abständen.</summary>
    private void Work(double delta, Sound sound, Vec3d at, double every)
    {
        _workBeat -= delta;
        if (_workBeat > 0) return;
        _workBeat = every * (0.85 + Random.Shared.NextDouble() * 0.3);
        Audio?.Play(sound, at, 1, 0.95f + (float)Random.Shared.NextDouble() * 0.1f);
    }

    private void StopButcher()
    {
        if (_butcherTarget >= 0) _workBeat = 0;
        _butcherTarget = -1;
        _butcherProgress = 0;
        _butcherDone = false;
    }

    /// <summary>
    /// Ausnehmen: rechte Maustaste auf einem Kadaver mit Messer halten. Beim Drücken und nach der Haltezeit geht je eine
    /// Nachricht an den Server, der die Zeit nachprüft. Loslassen oder Wegschauen bricht ab.
    /// </summary>
    private void HandleButcher(double delta)
    {
        if (!KeyMap.Held(GameAction.Use) || TargetCreature is not { } id
            || !_client.Entities.TryGetValue(id, out var carcass) || !CanStartButcher(carcass))
        {
            StopButcher();
            return;
        }
        if (_butcherTarget != id)
        {
            StopButcher();
            _butcherTarget = id;
            _client.Butcher(id, false);
        }
        if (_butcherDone) return;
        bool milk = carcass.Kind != Selfcraft.Core.Entities.EntityKind.Carcass, shear = milk && CanStartShear(carcass);
        if (shear) Work(delta, Sound.Reap, carcass.Position + new Vec3d(0, 0.6, 0), 0.42);
        else Work(delta, milk ? Sound.MilkPail : Sound.Carve, carcass.Position + new Vec3d(0, 0.4, 0), milk ? 0.75 : 0.95);
        _butcherProgress += delta / (carcass.Kind == Selfcraft.Core.Entities.EntityKind.Carcass
            ? Selfcraft.Core.Entities.Remains.ButcherSeconds((Selfcraft.Core.Entities.EntityKind)carcass.ItemId)
            : shear ? Selfcraft.Core.Content.Wool.Fleece.Seconds : Selfcraft.Core.Entities.Livestock.MilkSeconds);
        if (_butcherProgress < 1) return;
        _butcherDone = true;
        _butcherProgress = 0;
        _client.Butcher(id, true);
    }

    private void StopPan()
    {
        if (_panning) _workBeat = 0;
        _panning = false;
        _panProgress = 0;
        _panDone = false;
    }

    /// <summary>
    /// Auswaschen: mit gefüllter Pfanne im Wasser die rechte Maustaste halten. Beim Drücken und nach der Haltezeit geht je eine
    /// Nachricht an den Server, der Zeit und Wasser nachprüft.
    /// </summary>
    private void HandlePan(double delta)
    {
        if (!KeyMap.Held(GameAction.Use) || !Panning.IsFilled(_client.Inventory.SelectedStack.Id))
        {
            StopPan();
            return;
        }
        var feet = _body.Position.ToBlockPos();
        bool water = Waters.IsWet(_client.World, feet) || Waters.IsWet(_client.World, feet.Offset(0, -1, 0));
        if (!_panning || water != _panWater)
        {
            // Beginn (oder ins Wasser getreten): dem Server melden; ohne Wasser antwortet er mit einem Hinweis
            if (water || !_panning) _client.Pan(false);
            _panning = true;
            _panWater = water;
            _panProgress = 0;
            _panDone = false;
        }
        if (!water || _panDone) return;
        Work(delta, Sound.PanSwirl, _body.Position + new Vec3d(0, 0.9, 0), 0.9);
        _panProgress += delta / Panning.Seconds;
        if (_panProgress < 1) return;
        _panDone = true;
        _panProgress = 0;
        _client.Pan(true);
    }

    private void HandleBlockActions(double delta)
    {
        if (HandleAngling(delta)) { _breaking = null; _eatProgress = 0; return; }
        HandleShoot(delta);
        HandleBench();
        HandleButcher(delta);
        HandlePan(delta);
        HandleWoolWork(delta); // Handkarden und Handspindel (PlayerController.Wool.cs)
        HandleGlass(delta); // Glasmacherpfeife (content/Kiln.cs)
        HandleGames(delta); // Brett im Blick, Kegelwurf (content/Games.cs)
        HandleStudioWork(delta); // Dunkelkammertisch und Spindelpresse (content/Writing.Studio.cs)
        HandleTend(delta); // PlayerController.Berries.cs
        HandleIgnite(delta);
        HandleBoiler(delta); // PlayerController.Boat.cs
        HandleGrind(delta);
        HandleWork(delta); // Stamm zerlegen (PlayerController.GroundWork.cs)
        HandleDrill(delta); // PlayerController.CoreDrill.cs

        // Essen: rechte Taste mit Essen in der Hand halten, außer der Druck gehört einer Arbeit in der Welt (HeldPress). Verband, Umschlag und Salbe gehen auch an einen anderen Spieler (PlayerController.HealOthers.cs).
        UpdateTreatTarget();
        if (!KeyMap.Held(GameAction.Use)) _press.Release();
        else if (_working) _press.Take();
        ushort facing = Target is { } h ? _client.World.GetBlock(h.Block) : BlockIds.Air;
        if (KeyMap.Held(GameAction.Use) && DrillingAt is null && (HoldingFood || TreatTarget >= 0)
            && _press.MayEat(_client.Inventory.SelectedStack.Id, facing, Target is { } f ? _client.Displays.GetValueOrDefault(f.Block) : null, TreatTarget >= 0))
        {
            _eatProgress += delta / (Healing.Of(_client.Inventory.SelectedStack.Id) is { } heal ? Healing.UseSeconds(heal, _burden.Heal) : EatSeconds);
            if (_eatProgress >= 1)
            {
                SendEat();
                _eatProgress = 0;
            }
        }
        else _eatProgress = 0;

        if (KeyMap.Held(GameAction.Attack) && !_aloneHeld) HoldFossil(delta); // Paket Relics

        // Umbau Schritt 7: mit dem Meißel wiederholt Linksklick halten
        if (KeyMap.Held(GameAction.Attack) && !_aloneHeld && AimingAtChisel(out _))
        {
            _chiselTimer -= delta;
            if (_chiselTimer <= 0)
            {
                _chiselTimer = ChiselRepeat;
                StrikeChisel();
            }
        }

        // Am Werkstück: Linksklick halten wiederholt (Umschalt + Linksklick baut es ab)
        bool shift = KeyMap.Held(GameAction.Sneak);
        if (KeyMap.Held(GameAction.Attack) && AimingAtWork(out _) && !shift)
        {
            _workTimer -= delta;
            if (_workTimer <= 0)
            {
                _workTimer = WorkPause();
                WorkClick(right: false);
            }
        }

        // Am Amboss: Linksklick halten schlägt im Takt weiter, solange ein Stück mit Vorlage darauf liegt (von Hand: auf den anvisierten Würfel)
        if ((SmithMode == SmithMode.Auto || AnvilTarget is not null) && _attackTimer <= 0 && ControlsActive && KeyMap.Held(GameAction.Attack)
            && AimingAtAnvil(out var forgeAt) && _client.Anvils.TryGetValue(forgeAt, out var onIt) && onIt.Recipe >= 0) TryAttack();

        // Abbauen: Taste halten, Dauer hängt von der Härte und vom Werkzeug in der Hand ab.
        if (_ironDown && !KeyMap.Held(GameAction.Attack)) PressIron(false);
        // Fertig geklopft und die Taste noch gedrückt: erst loslassen, sonst grübe man gleich den Boden darunter weg
        if (!KeyMap.Held(GameAction.Attack)) _aloneHeld = false;
        if (KeyMap.Held(GameAction.Attack) && !_aloneHeld && Target is { } hit && !AimingAtAnvil(out _) && !(AimingAtWork(out _) && !shift)
            && !AimingAtChisel(out _) && !AimingAtFossil(out _) && !_ironDown && SolderAim is null && !_gunHeld && !GunReady && !AimingAtBench(out _)
            && !HoldsPlumb && !HoldsPole && _playerAim < 0)
        {
            var def = BlockRegistry.Get(_client.World.GetBlock(hit.Block));
            var breakTool = ItemRegistry.Tool(_client.Inventory.SelectedStack); // ein leeres Elektrowerkzeug ist wie die Hand
            if (_client.Creative) DigAtOnce(hit.Block, def, delta); // sofort (PlayerController.Modes.cs)
            else if (_breaking != hit.Block)
            {
                _breaking = hit.Block;
                _breakProgress = 0;
                // Baum fällen dauert je nach Größe länger (Vintage Story: Widerstand aus Stämmen und Laub)
                _breakFactor = Trees.Fells(def.Id, breakTool) ? Trees.Resistance(_client.World, Trees.Find(_client.World, hit.Block)) : 1;
            }
            if (def.Breakable && !_client.Creative)
            {
                // Klopfen beim Abbauen, solange die Taste gehalten wird
                _digTimer -= delta;
                if (_digTimer <= 0)
                {
                    bool bites = BlockDrops.CanHarvest(def, breakTool);
                    _digTimer = bites ? 0.27 : BounceBeat;
                    var ground = Sounds.Ground(def.Id);
                    if (bites && ground == SoundGround.Snow && breakTool?.Kind is ToolKind.Shovel or Selfcraft.Core.Content.WeatherPack.ShovelKind) Audio?.Play(Sound.SnowScoop, hit.Block.Center);
                    else if (def.Material == BlockMaterial.None || BlockDrops.Suits(def, breakTool)) Audio?.Play(Sounds.Dig(ground), hit.Block.Center); // Glas und Wolle: dafür gibt es kein Werkzeug
                    else if (bites) Audio?.Play(Sounds.Step(ground), hit.Block.Center, Sounds.KnockGain, 0.92f);
                    else Bounce(hit, def);
                    if (Sounds.Tool(_client.Inventory.SelectedStack) is var power and not Sound.None) Audio?.Play(power, hit.Block.Center); // Bohrhammer, Kettensäge
                }
                double work = 1 - Vitals.TemperatureSlowdown(_client.Stats?.BodyTemperature ?? Vitals.NormalBodyTemperature).Work;
                _breakProgress += delta * work / (BlockDrops.BreakSeconds(def, breakTool, _client.Rules.ToolMiningSpeed) * _breakFactor * ReinforcedFactor(hit.Block));
                if (_breakProgress >= 1)
                {
                    _client.RequestBreak(hit.Block);
                    _breaking = null;
                    _breakProgress = 0;
                }
            }
        }
        else
        {
            _breaking = null;
            _breakProgress = 0;
            _digTimer = _creativeDig = 0;
        }

        // Bauen: einmal beim Drücken, danach wiederholt, solange die Taste gehalten wird.
        if (KeyMap.Held(GameAction.Use))
        {
            _placeTimer -= delta;
            if (_placeTimer <= 0 && !(_clayHeld && !AimingAtPiece(out _, out _)))
            {
                RightClick();
                _placeTimer = System.Math.Max(PlaceRepeat, _clayHeld ? WorkPause() : 0);
            }
        }
        else _clayHeld = false;
    }

    private void TryPlace()
    {
        if (Target is not { } hit) return;
        var stack = _client.Inventory.SelectedStack;
        if (stack.IsEmpty || !BlockRegistry.Exists(stack.Id)) return;
        // Lagerbrett, Lagerzugang, Lagermelder: an die anvisierte Seite der Lagerleitung (wie Teile an einem Kabel)
        if (StorageParts.Attachable(stack.Id) && _client.World.GetBlock(hit.Block) == BlockIds.StoragePipe)
        {
            _client.AttachToPipe(hit.Block, StorageParts.FaceOf(hit.NormalX, hit.NormalY, hit.NormalZ));
            return;
        }
        var pos = PlaceTarget(hit);
        // Fackeln und Lampen richten sich nach der angeklickten Seite (in hohes Gras hinein gibt es keine)
        int face = pos == hit.Block ? -1 : StorageParts.FaceOf(hit.NormalX, hit.NormalY, hit.NormalZ);
        var at = AimEye + AimLook * hit.Distance; // wohin genau der Blick traf: Halbblock oben oder unten, Treppe kopfüber
        var spot = PlaceSpot.Of(at, pos);
        bool alone = Shapes.Is(stack.Id) && !Shapes.Completes(_client.World.GetBlock(pos), stack.Id); // sonst wird es ein voller Block
        bool sneak = KeyMap.Held(GameAction.Sneak);
        int look = Doors.FacingFromYaw(_body.Yaw);
        if (Fences.WouldTouch(_client.World, pos, Gates.IsFenceGate(stack.Id) ? Gates.Place(_client.World, pos, stack.Id, look, face) : stack.Id, _body.Position)) return;
        if (!Fences.IsPart(stack.Id) && (alone ? PlayerBody.IntersectsShape(_body.Position, pos, Shapes.PlacedAt(_client.World, pos, stack.Id, look, face < 0 ? 255 : face, spot, sneak))
            : !Bulk.FindsPlace(stack.Id) && PlayerBody.InWayOf(_body.Position, pos, MachineFacings.Placed(stack.Id, look)))) return; // Lampen: an der Wand stören sie nicht, das weiß der Server
        // Aufrecht oder nicht (Halbblock, Stamm), entscheidet der Server danach, ob man schleicht. Er muss es vor dem Setzen wissen, auch wenn man Umschalt eben erst drückt
        if ((Shapes.IsSlab(stack.Id) || LaidLogs.CanLay(stack.Id) || MoreWoods.CanLay(stack.Id) || CarvedLogs.Is(stack.Id)) && sneak != _lastSentSneak)
        {
            _sendTimer = 0;
            SendMove(0, sneak);
        }
        _client.RequestPlace(pos, face, spot);
    }

    /// <summary>
    /// Wohin ein Block kommt: in hohes Gras hinein, der zweite Halbblock in den ersten, wenn dessen innere Fläche getroffen ist, sonst vor
    /// die anvisierte Seite.
    /// </summary>
    public BlockPos PlaceTarget(RayHit hit)
    {
        ushort there = _client.World.GetBlock(hit.Block);
        bool inside = Shapes.Completes(there, _client.Inventory.SelectedStack.Id) && Shapes.HitsInside(there, StorageParts.FaceOf(hit.NormalX, hit.NormalY, hit.NormalZ));
        return inside || BlockRegistry.GivesWay(there) ? hit.Block : hit.PlacePos;
    }

    private void SendMove(double delta, bool sneak)
    {
        _sendTimer -= delta;
        if (_sendTimer > 0) return;
        _sendTimer = MoveSendInterval;
        if (_body.Position == _lastSentPos && _body.Yaw == _lastSentYaw && _body.Pitch == _lastSentPitch && sneak == _lastSentSneak) return;
        _lastSentPos = _body.Position;
        _lastSentYaw = _body.Yaw;
        _lastSentPitch = _body.Pitch;
        _lastSentSneak = sneak;
        _client.SendMove(_body.Position, (float)_body.Yaw, (float)_body.Pitch, sneak);
    }

    /// <summary>
    /// Rausch (Getränke, Teil 2): das Bild schwankt. Gekippt wird nur um die Blickachse, dazu atmet der Öffnungswinkel und der Kopf
    /// wiegt ein paar Zentimeter, so bleibt die Bildmitte das Ziel.
    /// </summary>
    private void Sway()
    {
        double now = Time.GetTicksMsec() / 1000.0;
        double dt = System.Math.Clamp(now - _swayTime, 0, 0.1);
        _swayTime = now;
        _drunk = Mathf.MoveToward(_drunk, _client.Stats?.Drunk ?? 0, dt * 0.2);
        float d = (float)_drunk * GameSettings.Options.Float(Core.Client.GameOptions.Dizziness), t = (float)(now % 3600);
        _camera.Rotation += new Vector3(0, 0, d * 0.16f * (Mathf.Sin(t * 1.3f) * 0.7f + Mathf.Sin(t * 0.55f + 1.7f) * 0.3f));
        _camera.Fov = BaseFov - (float)_zoom + d * 6 * Mathf.Sin(t * 0.9f);
        _camera.Position += _camera.Basis.X * (d * 0.08f * Mathf.Sin(t * 0.8f));
    }

    private void UpdateNodes()
    {
        if (_camera is null) return;
        FollowOptions();
        PlaceCamera(); // PlayerController.View.cs
        ShowWallGhost(); // Vorschau des gewählten Musters (content/Walls.cs)
        if (Target is { } hit)
        {
            _selection.Visible = true;
            _selection.Position = _renderer.ToLocal(hit.Block);
            _selection.Scale = Vector3.One;
            if (AimingAtPiece(out _, out var worked)) // PlayerController.WorkModes.cs
            {
                var frame = WorkFrame(worked);
                _selection.Visible = frame is not null;
                if (frame is var (at, size)) (_selection.Position, _selection.Scale) = (_selection.Position + at, size);
            }
            else if (ChiselTarget is { } ct)
            {
                // Umbau Schritt 7: Rahmen um den Würfel, den der nächste Schlag herausschlägt (so breit wie der Meißel, am Raster)
                const float v = 1f / Chiseled.Size;
                var (cx, cy, cz) = Chiseled.Snap(ct.X, ct.Y, ct.Z, ChiselWidth);
                _selection.Position += new Vector3(cx * v, cy * v, cz * v);
                _selection.Scale = Vector3.One * (ChiselWidth * v);
            }
            else if (SolderFrame() is { } pad) // Lötplatz: Rahmen um die Lötstelle oder den Klecks unter dem Kolben
            {
                _selection.Position += pad.At;
                _selection.Scale = pad.Size;
            }
            else if (Belt.IsLane(_client.World.GetBlock(hit.Block)) && !Belt.IsSlope(_client.World.GetBlock(hit.Block)))
                _selection.Scale = new Vector3(1, (float)Belt.SurfaceAt(_client.World.GetBlock(hit.Block), 0), 1); // Förderband und Rolle: Rahmen bis zur Oberfläche des Riemens
            else if (Charring.HeightOf(_client.World.GetBlock(hit.Block)) is var lying and > 0)
                _selection.Scale = new Vector3(1, lying / 16f, 1); // Holzkohle und Feuerholz: Rahmen bis zur obersten Lage
            else if (BerryBushes.Is(_client.World.GetBlock(hit.Block)))
            {
                var (half, high) = BerryBushes.Frame(_client.World.GetBlock(hit.Block)); // Strauch: Rahmen um seinen Busch, auch wo er in die Nachbarfelder ragt
                _selection.Position += new Vector3(0.5f - half, 0, 0.5f - half);
                _selection.Scale = new Vector3(2 * half, high, 2 * half);
            }
            else if (Selfcraft.Core.World.Lamps.Is(_client.World.GetBlock(hit.Block)))
            {
                var (lo, hi) = Selfcraft.Core.Meshing.Models.LampBounds(_client.World.GetBlock(hit.Block)); // Lampe: Rahmen um ihr Modell
                _selection.Position += new Vector3(lo.X, lo.Y, lo.Z) / 16;
                _selection.Scale = new Vector3(hi.X - lo.X, hi.Y - lo.Y, hi.Z - lo.Z) / 16;
            }
            else if (Ladders.Is(_client.World.GetBlock(hit.Block)) || Selfcraft.Core.World.Lamps.IsWallTorch(_client.World.GetBlock(hit.Block))
                     || Selfcraft.Core.World.TorchHolders.Is(_client.World.GetBlock(hit.Block)) || Selfcraft.Core.World.Lamps.IsOilMounted(_client.World.GetBlock(hit.Block)) || Electrics.Is(_client.World.GetBlock(hit.Block)) || Selfcraft.Core.Content.HouseIds.Is(_client.World.GetBlock(hit.Block)) || Bags.OfBlock(_client.World.GetBlock(hit.Block)) is not null)
            {
                var (x0, y0, z0, x1, y1, z1) = BlockRegistry.Get(_client.World.GetBlock(hit.Block)).Box; // Leiter, Wandfackel, Fackelhalter, Tasche und alles am Strom: Rahmen um den schmalen Kasten
                _selection.Position += new Vector3(x0, y0, z0) / 16;
                _selection.Scale = new Vector3(x1 - x0, y1 - y0, z1 - z0) / 16;
            }
            else if (Gates.Is(_client.World.GetBlock(hit.Block)) || Glazing.IsThin(_client.World.GetBlock(hit.Block)) || Bodies.Is(_client.World.GetBlock(hit.Block)))
            {
                ushort slim = _client.World.GetBlock(hit.Block); // Falltür und Tor: Rahmen um Platte, Kasten und Schienen; Glas: um die Scheibe
                var g = Gates.Is(slim) ? Gates.Frame(_client.World, hit.Block, slim) : Bodies.Is(slim) ? Bodies.Frame(_client.World, hit.Block, slim) : Glazing.Frame(_client.World, hit.Block, slim);
                _selection.Position += new Vector3(g.X0, g.Y0, g.Z0) / 16;
                _selection.Scale = new Vector3(g.X1 - g.X0, g.Y1 - g.Y0, g.Z1 - g.Z0) / 16;
            }
            else if (Selfcraft.Core.World.BigGates.Is(_client.World.GetBlock(hit.Block)) && Selfcraft.Core.World.BigGates.Frame(_client.World, hit.Block) is { } leaf)
            {
                _selection.Position += new Vector3(leaf.X0, leaf.Y0, leaf.Z0) / 16; // großes Tor: Rahmen um den ganzen Flügel
                _selection.Scale = new Vector3(leaf.X1 - leaf.X0, leaf.Y1 - leaf.Y0, leaf.Z1 - leaf.Z0) / 16;
            }
            else if (Doors.IsDoor(_client.World.GetBlock(hit.Block)))
            {
                ushort door = _client.World.GetBlock(hit.Block); // Tür: Rahmen um das ganze Blatt, beide Hälften
                var g = Doors.Leaf(door);
                bool whole = Doors.IsDoor(_client.World.GetBlock(hit.Block.Offset(0, Doors.PartnerOffset(door), 0)));
                _selection.Position += new Vector3(g.X0, whole && Doors.IsUpper(door) ? -16 : 0, g.Z0) / 16;
                _selection.Scale = new Vector3(g.X1 - g.X0, whole ? 32 : 16, g.Z1 - g.Z0) / 16;
            }
            else if (Selfcraft.Core.Physics.SelectionBoxes.Of(_client.World, hit.Block, _client.World.GetBlock(hit.Block)) is { } boxes)
            {
                var g = Selfcraft.Core.Physics.SelectionBoxes.Around(boxes); // wie in Vintage Story so groß wie das Ding
                _selection.Position += new Vector3(g.X0, g.Y0, g.Z0) / 16;
                _selection.Scale = new Vector3(g.X1 - g.X0, g.Y1 - g.Y0, g.Z1 - g.Z0) / 16;
            }
            else if (_client.World.ShapeAt(hit.Block) is { } shape)
            {
                // Umbau Schritt 7, Teil 2: Rahmen um die stehenden Würfel des gemeißelten Blocks
                const float v = 1f / Chiseled.Size;
                var b = Chiseled.Bounds(shape);
                _selection.Position += new Vector3(b.X0 * v, b.Y0 * v, b.Z0 * v);
                _selection.Scale = new Vector3((b.X1 - b.X0) * v, (b.Y1 - b.Y0) * v, (b.Z1 - b.Z0) * v);
            }
        }
        else _selection.Visible = false;
        if (StrikeAim is not null || Bare) _selection.Visible = false; // am Amboss zeigt der Rahmen am Stück, was getroffen wird
        ShowShelfAim(); // im Regal ebenso (PlayerController.ShelfSpace.cs)
        if (!Bare && _client.BandStart is { } bandStart && Belt.IsRoller(_client.World.GetBlock(bandStart)))
        {
            _bandMark.Visible = true;
            _bandMark.Position = _renderer.ToLocal(bandStart);
            _bandMark.Scale = new Vector3(1, (float)Belt.SurfaceAt(_client.World.GetBlock(bandStart), 0), 1);
        }
        else _bandMark.Visible = false;
    }
}
