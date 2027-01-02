using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Game.Ui;

namespace Selfcraft.Game.Pad;

/// <summary>
/// Das Gamepad. Es hört auf Knöpfe und Sticks und macht daraus, was das Spiel schon versteht: In der Welt wird ein Knopf zu einem Tastendruck mit eigener Nummer
/// (<see cref="PadCodes"/>), den <see cref="KeyMap"/> den Aktionen zuordnet; in Fenstern führt der Stick einen Zeiger, und die Knöpfe werden zu Klicks
/// (PadDriver.Windows.cs). So braucht kein Fenster eigenen Code. Hier steht auch, womit gerade gespielt wird: Der erste Knopf schaltet die Hinweise auf
/// Knopfbilder um, die erste Taste oder eine richtige Mausbewegung zurück.
/// </summary>
public sealed partial class PadDriver : CanvasLayer
{
    /// <summary>Daran erkennt man Eingaben, die von hier kommen: Sie sind weder Maus noch Tastatur des Spielers.</summary>
    private static readonly StringName Mark = "pad";

    /// <summary>So weit muss ein Stick ausschlagen, bis er als „benutzt“ gilt, und so weit (Bildpunkte in einer halben Sekunde) die Maus.</summary>
    private const float StickUsed = 0.45f, MouseUsed = 24;

    private static PadDriver? _current;

    private readonly Main _main;
    private readonly PadState _state = new();
    private readonly PadGait _gait = new();
    private readonly Action?[] _release = new Action?[(int)PadButton.Menu + 1]; // was das Loslassen eines Knopfs beendet
    private readonly bool[] _world = new bool[(int)PadButton.Menu + 1]; // in der Welt gedrückt und noch gehalten
    private readonly float[] _axes = new float[(int)JoyAxis.TriggerRight + 1];
    private bool _free, _inWorld;
    private float _mouseWay;
    private double _mouseRest;
    private string _device = "";
    private (GameAction Action, int Frames)? _next; // aus dem Fenster „Aktionen“ gewählt

    public PadDriver(Main main)
    {
        _main = main;
        Layer = 120; // über allem
        ProcessPriority = -100; // vor Spieler und Fenstern: Was gedrückt ist, gilt noch in diesem Bild
        _current = this;
    }

    // ---------------- Was das Spiel fragt ----------------

    /// <summary>Wird gerade mit dem Gamepad gespielt?</summary>
    public static bool Active { get; private set; }

    /// <summary>Kommt diese Eingabe von hier?</summary>
    public static bool Sent(InputEvent e) => e.HasMeta(Mark);

    /// <summary>Der linke Stick in der Welt: x nach rechts, y nach vorn, höchstens 1.</summary>
    public static Vector2 Walk { get; private set; }

    /// <summary>Der rechte Stick in der Welt: x nach rechts, y nach unten, mit Kennlinie, Tempo und Umkehrung.</summary>
    public static Vector2 Turn { get; private set; }

    /// <summary>In Fenstern: Gilt gerade „Umschalt“ (linker Trigger oder der Knopf für schnelles Verschieben)?</summary>
    public static bool Shift { get; private set; }

    /// <summary>Ist die Aktion am Gamepad gehalten? Nur in der Welt; in Fenstern sind dieselben Knöpfe Klicks.</summary>
    public static bool Holds(GameAction action) => Active && _current is { } pad && pad.HoldsNow(action);

    /// <summary>+1 bis −1 vom linken Stick für die Laufrichtungen; andere Aktionen haben dort nichts.</summary>
    public static double Axis(GameAction plus) => !Active ? 0 : plus switch { GameAction.Forward => Walk.Y, GameAction.Right => Walk.X, _ => 0 };

    /// <summary>Wo der Zeiger des Gamepads auf diesem Feld steht (in dessen eigenen Bildpunkten); null, wenn die Maus gilt.</summary>
    public static Vector2? PointerIn(Control control) => Active && _current is { } pad ? control.GetGlobalTransformWithCanvas().AffineInverse() * pad.Pointer : null;

    /// <summary>Wo der Zeiger des Gamepads auf dem Bild steht; null, wenn die Maus gilt.</summary>
    public static Vector2? PointerOnScreen => Active ? _current?.Pointer : null;

    /// <summary>Nimmt den nächsten Knopf an sich, statt ihn zu benutzen (Belegung ändern). Null kommt beim Abbrechen mit dem Menüknopf.</summary>
    public static Action<PadBind?>? Catch { get; set; }

    /// <summary>Führt nach dem Schließen des Fensters „Aktionen“ aus, was dort gewählt wurde.</summary>
    public static void Do(GameAction action)
    {
        if (_current is { } pad) pad._next = (action, 2); // erst muss die Welt die Steuerung zurückhaben
    }

    private bool HoldsNow(GameAction action)
    {
        if (action == GameAction.MouseFree) return _free;
        if (!_inWorld) return false;
        return action switch
        {
            GameAction.Forward => Walk.Y > 0.5f,
            GameAction.Back => Walk.Y < -0.5f,
            GameAction.Right => Walk.X > 0.5f,
            GameAction.Left => Walk.X < -0.5f,
            GameAction.Sneak => _gait.Sneak,
            GameAction.Sprint => _gait.Sprint,
            _ => Down(action),
        };
    }

    private bool Down(GameAction action) => GameSettings.PadBinds[action] is var bind && _state.IsHeld(bind) && _world[(int)bind.Button];

    // ---------------- Womit gespielt wird ----------------

    public override void _Ready()
    {
        BuildPointer(); // PadDriver.Windows.cs
        var window = GetWindow();
        window.WindowInput += Hear;
        window.GuiFocusChanged += FollowFocus;
        Input.JoyConnectionChanged += Plugged;
        // C#-Ereignisse halten den Knoten fest, darum wieder abmelden
        TreeExiting += () =>
        {
            window.WindowInput -= Hear;
            window.GuiFocusChanged -= FollowFocus;
            Input.JoyConnectionChanged -= Plugged;
        };
    }

    private void Plugged(long device, bool connected)
    {
        if (!connected) LetGo();
    }

    /// <summary>Jede Eingabe, bevor sie irgendwo ankommt.</summary>
    private void Hear(InputEvent e)
    {
        if (Sent(e) || !MouseCapture.Accepts(e)) return;
        switch (e)
        {
            case InputEventJoypadButton button:
                if (button.Pressed) Use(button.Device);
                _state.Set(ButtonOf(button.ButtonIndex), button.Pressed);
                break;
            case InputEventJoypadMotion motion:
                Bend(motion);
                break;
            case InputEventKey { Pressed: true } or InputEventMouseButton { Pressed: true }:
                Leave();
                break;
            case InputEventMouseMotion move when Active && Time.GetTicksMsec() > MouseCapture.SwitchedAt + 250:
                _mouseWay += move.Relative.Length();
                _mouseRest = 0.5;
                if (_mouseWay > MouseUsed) Leave();
                break;
        }
    }

    private void Bend(InputEventJoypadMotion motion)
    {
        int axis = (int)motion.Axis;
        if (axis < 0 || axis >= _axes.Length) return;
        _axes[axis] = motion.AxisValue;
        bool trigger = motion.Axis is JoyAxis.TriggerLeft or JoyAxis.TriggerRight;
        if (Math.Abs(motion.AxisValue) > StickUsed) Use(motion.Device);
        if (trigger) _state.SetTrigger(motion.Axis == JoyAxis.TriggerLeft ? PadButton.LT : PadButton.RT, motion.AxisValue);
        _state.SetLeft(_axes[(int)JoyAxis.LeftX], _axes[(int)JoyAxis.LeftY]);
        _state.SetRight(_axes[(int)JoyAxis.RightX], _axes[(int)JoyAxis.RightY]);
    }

    private static PadButton ButtonOf(JoyButton button) => button switch
    {
        JoyButton.A => PadButton.A,
        JoyButton.B => PadButton.B,
        JoyButton.X => PadButton.X,
        JoyButton.Y => PadButton.Y,
        JoyButton.DpadUp => PadButton.Up,
        JoyButton.DpadDown => PadButton.Down,
        JoyButton.DpadLeft => PadButton.Left,
        JoyButton.DpadRight => PadButton.Right,
        JoyButton.LeftShoulder => PadButton.LB,
        JoyButton.RightShoulder => PadButton.RB,
        JoyButton.LeftStick => PadButton.L3,
        JoyButton.RightStick => PadButton.R3,
        JoyButton.Back or JoyButton.Touchpad => PadButton.View, // am PlayStation-Gamepad auch das große Feld in der Mitte
        JoyButton.Start => PadButton.Menu,
        _ => PadButton.None,
    };

    private void Use(int device)
    {
        PadRumble.Device = device;
        if (!Active)
        {
            Active = true;
            _mouseWay = 0;
            _device = Input.GetJoyName(device);
            StartPointer();
            MouseCapture.Refresh();
        }
        KeyTexts.UsePad(PadOptions.StyleOf(GameSettings.Options.Int(GameOptions.PadGlyphs), _device));
    }

    /// <summary>Maus oder Tastatur gelten wieder.</summary>
    private void Leave()
    {
        if (!Active) return;
        LetGo();
        Active = false;
        _pointer.Visible = false;
        _keyboard.Close();
        KeyTexts.UsePad(PadStyle.None);
        MouseCapture.Refresh();
    }

    /// <summary>Alles loslassen: Gerät weg, anderes Fenster vorn oder zurück an die Tastatur.</summary>
    private void LetGo()
    {
        _state.Release();
        Array.Clear(_axes);
        _gait.Clear();
        _free = false;
        foreach (var press in _state.Step(0))
            if (press.Phase == PadPhase.Up) Up(press.Bind.Button);
        (Walk, Turn, Shift) = (Vector2.Zero, Vector2.Zero, false);
    }

    /// <summary>Godots eigene Bedienung mit dem Gamepad (Fokus mit dem Steuerkreuz) bekommt nichts davon: Sie käme der hiesigen in die Quere.</summary>
    public override void _Input(InputEvent e)
    {
        if (e is InputEventJoypadButton or InputEventJoypadMotion) GetViewport().SetInputAsHandled();
    }

    // ---------------- Je Bild ----------------

    private GameSession? Session => _main.Session is { } session && IsInstanceValid(session) && !session.IsQueuedForDeletion() ? session : null;

    /// <summary>Steuert man gerade die Figur, oder bedient man ein Fenster?</summary>
    private bool WorldNow => Session is { } session && !session.Hud.ChatOpen && session.Finder is not { IsOpen: true } && session.TelescopeScreen is not { IsOpen: true } && (MouseCapture.Captured || session.Player.Pointing);

    private RealDelta _clock;

    public override void _Process(double delta)
    {
        delta = _clock.Of(delta); // im Pausenmenü steht die Zeit des Spiels, der Zeiger nicht
        if ((_mouseRest -= delta) <= 0) _mouseWay = 0;
        PadRumble.Step(delta);
        if (!MouseCapture.Virtual && !GetWindow().HasFocus() && Active) LetGo(); // ein anderes Programm ist vorn
        var presses = _state.Step(delta);
        if (!Active) return;

        bool world = WorldNow;
        if (world != _inWorld) SwitchTo(world);
        foreach (var press in presses)
        {
            Take(press);
            world = WorldNow; // der Druck kann ein Fenster geöffnet oder geschlossen haben
            if (world != _inWorld) SwitchTo(world);
        }
        if (_next is { } next && (_next = next.Frames > 0 ? next with { Frames = next.Frames - 1 } : null) is null)
        {
            Tap(PadCodes.Of(next.Action));
            if (WorldNow != _inWorld) SwitchTo(!_inWorld);
        }
        if (_inWorld) StepWorld(delta);
        else StepWindows(delta);
        ShowPointer();
    }

    private void SwitchTo(bool world)
    {
        _inWorld = world;
        Array.Clear(_world); // wer mit gehaltenem Knopf aus einem Fenster kommt, springt oder schlägt nicht gleich
        (Walk, Turn, Shift) = (Vector2.Zero, Vector2.Zero, false);
        if (world) return;
        _free = false;
        EnterWindow();
    }

    private void Take(PadPress press)
    {
        var button = press.Bind.Button;
        if (press.Phase == PadPhase.Up)
        {
            Up(button);
            return;
        }
        if (Catch is { } wait)
        {
            if (press.Phase == PadPhase.Down) wait(button == PadButton.Menu ? null : press.Bind);
            return;
        }
        if (_keyboard.IsOpen)
        {
            _keyboard.Press(press);
            return;
        }
        if (button == PadButton.Menu)
        {
            if (press.Phase == PadPhase.Down) TapKey(KeyCodes.Escape); // Pause, in Fenstern zurück
        }
        else if (!_inWorld && Screens<IPadKeys>().FirstOrDefault(s => s.PadKey(PadButton.None, false, false)) is { } keys)
        {
            if (press.Phase != PadPhase.Down) return;
            keys.PadKey(button, true, _state.IsDown(PadButton.RB));
            _release[(int)button] = () => keys.PadKey(button, false, false);
        }
        else if (press.Phase == PadPhase.Long)
        {
            if (_inWorld) Session?.OpenPadActions();
        }
        else if (_inWorld) InWorld(press);
        else InWindow(press); // PadDriver.Windows.cs
    }

    private void Up(PadButton button)
    {
        _world[(int)button] = false;
        var end = _release[(int)button];
        _release[(int)button] = null;
        end?.Invoke();
    }

    // ---------------- In der Welt ----------------

    private void InWorld(PadPress press)
    {
        var (bind, phase) = press;
        int code = PadCodes.Of(bind);
        if (phase == PadPhase.Repeat)
        {
            if (_world[(int)bind.Button]) SendKey(code, true, echo: true);
            return;
        }
        if (bind == GameSettings.PadBinds[GameAction.MouseFree])
        {
            _free = !_free;
            return;
        }
        // Mit freiem Zeiger über der Leiste oder mit einem Stapel daran sind es Klicks wie mit der Maus
        if (Session is { Player.Pointing: true } session && bind.Layer == PadLayer.None && (session.Player.PointerOnUi?.Invoke(Pointer) == true || !session.Client.Cursor.IsEmpty))
        {
            if (bind.Button is PadButton.RT or PadButton.A) { Click(bind.Button, KeyCodes.MouseLeft); return; }
            if (bind.Button is PadButton.LT or PadButton.X) { Click(bind.Button, KeyCodes.MouseRight); return; }
        }
        _world[(int)bind.Button] = true;
        _release[(int)bind.Button] = () => SendKey(code, false);
        SendKey(code, true);
    }

    private void StepWorld(double delta)
    {
        var options = GameSettings.Options;
        double dead = options[GameOptions.PadDead];
        var (x, y) = PadStick.Shape(_state.LeftStick.X, _state.LeftStick.Y, dead, 1);
        Walk = new Vector2((float)x, (float)-y);
        var (tx, ty) = PadStick.Shape(_state.RightStick.X, _state.RightStick.Y, dead, options[GameOptions.PadCurve]);
        double speed = options[GameOptions.PadLook];
        Turn = new Vector2((float)(tx * speed), (float)(ty * speed * (options.On(GameOptions.PadInvert) ? -1 : 1)));
        if (Session is not { } session) return;
        _gait.Step(delta, Down(GameAction.Sneak), Down(GameAction.Sprint), Walk.Length(), options.On(GameOptions.PadSneakTap) && session.Player.OnFoot, !GameSettings.SprintToggle);
        if (!session.Player.Pointing) return;
        if (!_pointing) Pointer = session.Player.Pointer; // der Zeiger ist eben frei geworden
        _pointing = true;
        if (tx != 0 || ty != 0) MoveBy(new Vector2((float)tx, (float)ty) * (float)(PointerSpeed * options[GameOptions.PadPointer] * delta));
    }

    // ---------------- Eingaben, wie sie von Tastatur und Maus kämen ----------------

    /// <summary>Godots eingebaute Aktionen (Enter, Pfeile) hören nur auf das Gerät, mit dem sie eingetragen sind.</summary>
    private static int KeyboardDevice => Math.Max(0, InputMap.ActionGetEvents("ui_text_submit").OfType<InputEventKey>().FirstOrDefault()?.Device ?? 0);

    private static void Send(InputEvent e)
    {
        e.SetMeta(Mark, true);
        Input.ParseInputEvent(e);
        Input.FlushBufferedEvents(); // sofort, damit der nächste Knopf desselben Bilds schon sieht, was dieser getan hat
    }

    /// <summary>Eine Nummer aus <see cref="PadCodes"/> oder <see cref="KeyCodes"/>. Nur die zweiten bekommen auch den Namen, auf den Textfelder und Menüs hören.</summary>
    private static void SendKey(int code, bool down, bool echo = false, bool shift = false) => Send(new InputEventKey
    {
        Device = KeyboardDevice, PhysicalKeycode = (Key)code, Keycode = PadCodes.Is(code) ? 0 : (Key)code, Pressed = down, Echo = echo, ShiftPressed = shift,
    });

    private static void Tap(int code)
    {
        SendKey(code, true);
        SendKey(code, false);
    }

    /// <summary>Eine richtige Taste (Esc, Enter, Pfeile).</summary>
    private static void TapKey(int code) => Tap(code);

    /// <summary>Ein Zeichen in das Textfeld, das gerade beschrieben wird.</summary>
    private static void Type(char sign)
    {
        foreach (bool down in new[] { true, false }) Send(new InputEventKey { Device = KeyboardDevice, Pressed = down, Unicode = down ? sign : 0 });
    }
}
