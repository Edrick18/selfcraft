using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Language;
using Selfcraft.Game.Pad;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Die kleine Klaviatur am unteren Rand beim freien Spielen: zwei Oktaven auf den Buchstabentasten, mit der Maus oder dem Gamepad. Trommeln haben zwei oder drei Felder.
/// Sie zählt als Fenster, die Figur bleibt so lange stehen.
/// </summary>
public sealed partial class NoteBar : CanvasLayer, IPadKeys, IPadCamera
{
    /// <summary>Untere und obere Buchstabenreihe, nach Halbtönen ab dem Grundton; der Platz auf der Tastatur zählt, nicht die Beschriftung.</summary>
    private static readonly Key[] Lower = [Key.Z, Key.S, Key.X, Key.D, Key.C, Key.V, Key.G, Key.B, Key.H, Key.N, Key.J, Key.M, Key.Comma],
        Upper = [Key.Q, Key.Key2, Key.W, Key.Key3, Key.E, Key.R, Key.Key5, Key.T, Key.Key6, Key.Y, Key.Key7, Key.U, Key.I];

    /// <summary>Die acht Töne des Gamepads: das Steuerkreuz, dann die vier Knöpfe rechts.</summary>
    private static readonly PadButton[] Pads = [PadButton.Down, PadButton.Left, PadButton.Right, PadButton.Up, PadButton.A, PadButton.X, PadButton.B, PadButton.Y];

    private static readonly int[] Major = [0, 2, 4, 5, 7, 9, 11, 12];
    private const int Span = 24, Whites = 15;

    private Control _root = null!;
    private PanelContainer _panel = null!;
    private Keys _keys = null!;
    private Button _down = null!, _up = null!;
    private InstrumentDef _def = Instruments.All[0];
    private int _base;
    private readonly Dictionary<object, byte> _held = [];
    private readonly List<KeyStroke> _out = [];
    private double _sendIn;
    private ulong _from;
    private bool _pad;

    public NoteBar() => Layer = 6;

    /// <summary>Ein Ton beginnt (Stärke über 0) oder endet.</summary>
    public event Action<byte, byte>? Struck;

    /// <summary>Was seit dem letzten Mal gespielt wurde, ein paarmal je Sekunde.</summary>
    public event Action<KeyStroke[]>? Sent;

    /// <summary>Der Spieler hört auf.</summary>
    public event Action? Closed;

    public bool IsOpen => _root is { Visible: true };

    /// <summary>Für den Probelauf: die Fläche der Leiste, ihr Grundton und was gerade gedrückt ist.</summary>
    public Rect2 Area => _panel.GetGlobalRect();
    public int Base => _base;
    public IReadOnlyCollection<byte> Down => _held.Values;

    public override void _Ready()
    {
        _root = new Control { Visible = false, Theme = UiTheme.Window, MouseFilter = Control.MouseFilterEnum.Ignore };
        _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);
        _panel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop };
        _panel.AddThemeStyleboxOverride("panel", UiTheme.Frame(10));
        _root.AddChild(_panel);
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 8);
        _panel.AddChild(row);
        row.AddChild(_down = Arrow("<", -1));
        row.AddChild(_keys = new Keys(this));
        row.AddChild(_up = Arrow(">", 1));
    }

    private Button Arrow(string text, int by)
    {
        var b = new Button { Text = text, CustomMinimumSize = new Vector2(34, 60), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, FocusMode = Control.FocusModeEnum.None, AutoTranslateMode = AutoTranslateModeEnum.Disabled };
        b.Pressed += () => Shift(by);
        return b;
    }

    public void Open(Instrument kind)
    {
        _def = Instruments.Of(kind);
        _base = kind switch { Instrument.Recorder => 72, Instrument.Lute => 48, _ => 60 };
        if (_def.IsDrum) _base = 0;
        _down.Visible = _up.Visible = !_def.IsDrum;
        _held.Clear();
        _out.Clear();
        _from = Time.GetTicksMsec();
        _keys.CustomMinimumSize = _def.IsDrum ? new Vector2(Instruments.Strokes(kind).Length * 150, 92) : new Vector2(Whites * 40, 124);
        _root.Visible = true;
        Shift(0);
    }

    public void Close()
    {
        if (!IsOpen) return;
        LetGo();
        Send();
        _root.Visible = false;
    }

    private void Quit()
    {
        if (!IsOpen) return;
        Close();
        Closed?.Invoke();
    }

    /// <summary>Um Oktaven verschieben, so weit das Instrument reicht.</summary>
    public void Shift(int by)
    {
        if (!_def.IsDrum)
        {
            int to = _base + by * 12;
            if (to + Span < _def.Lowest + 7 || to > _def.Highest - 7) return;
            LetGo();
            _base = to;
            _down.Disabled = to - 12 + Span < _def.Lowest + 7;
            _up.Disabled = to + 12 > _def.Highest - 7;
        }
        _keys.QueueRedraw();
    }

    // ---------------- Töne ----------------

    /// <summary>Etwas drückt einen Ton: eine Taste, die Maus oder ein Knopf des Gamepads. Auch für den Probelauf.</summary>
    public void Press(object by, int note, int force = 0)
    {
        Release(by);
        if (!_def.Plays(note)) return;
        byte strong = (byte)Math.Clamp(force > 0 ? force : 86 + Random.Shared.Next(13), 1, 127); // von Hand ist kein Anschlag wie der andere
        _held[by] = (byte)note;
        Stroke((byte)note, strong);
    }

    public void Release(object by)
    {
        if (!_held.Remove(by, out byte note) || _held.ContainsValue(note)) return;
        if (!_def.IsDrum) Stroke(note, 0);
        _keys.QueueRedraw();
    }

    private void Stroke(byte note, byte force)
    {
        Struck?.Invoke(note, force);
        if (_out.Count == 0) _sendIn = 0.05;
        _out.Add(new KeyStroke((uint)(Time.GetTicksMsec() - _from), note, force));
        if (_out.Count >= StrokesMsg.Most) Send();
        _keys.QueueRedraw();
    }

    private void LetGo()
    {
        foreach (var by in _held.Keys.ToList()) Release(by);
    }

    private void Send()
    {
        if (_out.Count == 0) return;
        Sent?.Invoke([.. _out]);
        _out.Clear();
    }

    public override void _Process(double delta)
    {
        if (!IsOpen) return;
        if (_out.Count > 0 && (_sendIn -= delta) <= 0) Send();
        if (_pad != PadDriver.Active) { _pad = PadDriver.Active; _keys.QueueRedraw(); }
        var size = _panel.GetCombinedMinimumSize();
        _panel.Size = size;
        _panel.Position = new Vector2((_root.Size.X - size.X) / 2, _root.Size.Y - size.Y - 14).Round();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut && IsOpen) LetGo();
    }

    // ---------------- Eingaben ----------------

    public override void _Input(InputEvent e)
    {
        if (!IsOpen || !MouseCapture.Accepts(e)) return;
        switch (e)
        {
            case InputEventKey { PhysicalKeycode: Key.Escape, Pressed: true, Echo: false }: Quit(); break;
            case InputEventKey { PhysicalKeycode: Key.Left or Key.Right, Pressed: true, Echo: false } arrow: Shift(arrow.PhysicalKeycode == Key.Left ? -1 : 1); break;
            case InputEventKey key when NoteOn(key.PhysicalKeycode) is { } note:
                if (key.Echo) break;
                if (key.Pressed) Press(key.PhysicalKeycode, note);
                else Release(key.PhysicalKeycode);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }: Quit(); break;
            default: return;
        }
        GetViewport().SetInputAsHandled();
    }

    private int? NoteOn(Key key)
    {
        int low = Array.IndexOf(Lower, key), high = Array.IndexOf(Upper, key);
        if (_def.IsDrum) return Array.IndexOf(DrumKeys, key) is >= 0 and var pad && pad <= _def.Highest ? pad : null;
        return low >= 0 ? _base + low : high >= 0 ? _base + 12 + high : null;
    }

    private static readonly Key[] DrumKeys = [Key.Z, Key.X, Key.C];
    private static readonly PadButton[] DrumPads = [PadButton.A, PadButton.X, PadButton.B];

    /// <summary>Im Spiel gehört das ganze Gamepad den Tönen, nur der Menüknopf hört auf.</summary>
    public bool PadKey(PadButton button, bool down, bool higher)
    {
        if (!IsOpen) return false;
        if (!down) { Release(button); return true; }
        if (button is PadButton.LT or PadButton.RT) Shift(button == PadButton.LT ? -1 : 1);
        else if (_def.IsDrum) { if (Array.IndexOf(DrumPads, button) is >= 0 and var pad && pad <= _def.Highest) Press(button, pad); }
        else if (Array.IndexOf(Pads, button) is >= 0 and var at) Press(button, _base + 12 + Major[at] + (higher ? 1 : 0));
        return true;
    }

    public bool PadCamera(Vector2 move, Vector2 turn, float lift) => IsOpen;
    public bool PadPointerHidden => IsOpen;

    /// <summary>Was auf dieser Taste steht: der Buchstabe auf der Tastatur des Spielers oder der Knopf des Gamepads.</summary>
    private string LabelOf(int step)
    {
        if (_def.IsDrum) return _pad ? KeyTexts.Of(DrumPads[step]) : Short(DrumKeys[step]);
        if (_pad) return Array.IndexOf(Major, step - 12) is >= 0 and var at ? KeyTexts.Of(Pads[at]) : "";
        return Short(step < 12 ? Lower[step] : Upper[step - 12]);
    }

    private static string Short(Key key) => key == Key.Comma ? "," : KeyMap.Label((int)key) is { Length: 1 } text ? text : OS.GetKeycodeString(key);

    // ---------------- Bild ----------------

    /// <summary>Die Tasten selbst.</summary>
    private sealed partial class Keys : Control
    {
        private static readonly Color Ivory = new("efe4c8"), IvoryLow = new("d3c4a0"), IvoryDown = new("f0c866"), Ebony = new("32261d"), EbonyTop = new("4a3a2d"), EbonyDown = new("b07a24"),
            Seam = new("5a4630"), Away = new("9b8d72"), AwayBlack = new("6b5c49"), Skin = new("e2cfa4"), SkinLow = new("c0a473");

        private readonly NoteBar _bar;

        public Keys(NoteBar bar)
        {
            _bar = bar;
            MouseFilter = MouseFilterEnum.Stop;
            SizeFlagsVertical = SizeFlags.ShrinkCenter;
        }

        private float Wide => Size.X / Whites;

        private static int WhiteStep(int white) => white / 7 * 12 + Major[white % 7];

        private IEnumerable<(int Step, Rect2 At, bool Black)> All()
        {
            if (_bar._def.IsDrum)
            {
                int n = Instruments.Strokes(_bar._def.Kind).Length;
                for (int i = 0; i < n; i++) yield return (i, new Rect2(Size.X / n * i, 0, Size.X / n, Size.Y), false);
                yield break;
            }
            for (int w = 0; w < Whites; w++) yield return (WhiteStep(w), new Rect2(w * Wide, 0, Wide, Size.Y), false);
            for (int w = 0; w < Whites - 1; w++)
                if (Instruments.IsBlack(WhiteStep(w) + 1)) yield return (WhiteStep(w) + 1, new Rect2((w + 1) * Wide - Wide * 0.31f, 0, Wide * 0.62f, Size.Y * 0.6f), true);
        }

        private (int Step, Rect2 At)? Under(Vector2 p)
        {
            (int, Rect2)? found = null;
            foreach (var (step, at, _) in All()) if (at.HasPoint(p)) found = (step, at); // die schwarzen liegen oben und kommen zuletzt
            return found;
        }

        public override void _GuiInput(InputEvent e)
        {
            switch (e)
            {
                case InputEventMouseButton { ButtonIndex: MouseButton.Left } button:
                    if (button.Pressed) Strike(button.Position);
                    else _bar.Release(this);
                    AcceptEvent();
                    break;
                case InputEventMouseMotion move when (move.ButtonMask & MouseButtonMask.Left) != 0 && !_bar._def.IsDrum:
                    if (Under(move.Position) is not { } over) _bar.Release(this);
                    else if (!_bar._held.TryGetValue(this, out byte note) || note != _bar._base + over.Step) Strike(move.Position);
                    AcceptEvent();
                    break;
            }
        }

        /// <summary>Weiter vorn auf der Taste angeschlagen klingt es kräftiger.</summary>
        private void Strike(Vector2 p)
        {
            if (Under(p) is { } key) _bar.Press(this, _bar._base + key.Step, (int)Mathf.Lerp(58, 112, (p.Y - key.At.Position.Y) / key.At.Size.Y));
        }

        public override void _Draw()
        {
            var font = GetThemeDefaultFont();
            bool drum = _bar._def.IsDrum;
            DrawRect(new Rect2(Vector2.Zero, Size), Seam);
            foreach (var (step, at, black) in All())
            {
                int note = _bar._base + step;
                bool plays = _bar._def.Plays(note), down = _bar._held.ContainsValue((byte)note);
                var r = at.Grow(-1);
                r = new Rect2(r.Position.Round(), r.Size.Round());
                if (black)
                {
                    DrawRect(r, down ? EbonyDown.Darkened(0.35f) : plays ? Ebony : AwayBlack);
                    DrawRect(new Rect2(r.Position + new Vector2(3, 0), r.Size - new Vector2(6, down ? 3 : 8)), down ? EbonyDown : plays ? EbonyTop : AwayBlack.Lightened(0.06f));
                }
                else
                {
                    var (top, low) = drum ? (Skin, SkinLow) : (Ivory, IvoryLow);
                    DrawRect(r, down ? IvoryDown.Darkened(0.2f) : plays ? low : Away.Darkened(0.1f));
                    DrawRect(new Rect2(r.Position + new Vector2(2, drum ? 2 : 0), r.Size - new Vector2(4, down ? 4 : 8)), down ? IvoryDown : plays ? top : Away);
                }
                if (!plays) continue;
                string label = _bar.LabelOf(step);
                int size = black ? 14 : 18;
                float bottom = r.End.Y - (black ? 16 : 18);
                if (drum)
                {
                    DrawString(font, new Vector2(r.Position.X, r.Position.Y + 38), Lang.Say(Instruments.Strokes(_bar._def.Kind)[step].Name), HorizontalAlignment.Center, r.Size.X, 18, UiTheme.Ink);
                    size = 16;
                }
                if (label.Length > 0) DrawString(font, new Vector2(r.Position.X, bottom), label, HorizontalAlignment.Center, r.Size.X, size, black ? UiTheme.Light : drum ? UiTheme.InkSoft : UiTheme.Ink);
            }
        }
    }
}
