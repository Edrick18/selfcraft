using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Language;
using Selfcraft.Core.Time;
using Selfcraft.Game.Pad;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Der Blick durchs Fernrohr: rundum das dunkle Rohr, darin der Himmel mit feinen Linien zwischen den Sternen und den Namen dazu, unten, wohin man gerade schaut.
/// Die Kamera selbst führt der Spieler (PlayerController.Himmel.cs).
/// </summary>
public sealed partial class TelescopeScreen : CanvasLayer, IPadCamera
{
    /// <summary>Halbmesser des Rohrs als Anteil der Bildhöhe.</summary>
    private const float Tube = 0.455f;

    /// <summary>Weitester und engster Blickwinkel (Grad); vorläufig (Claude).</summary>
    public const float Widest = 32, Narrowest = 2.5f;

    private const string TubeShader = """
        shader_type canvas_item;
        uniform float aspect = 1.78;
        uniform float tube = 0.455;

        void fragment() {
            vec2 p = (UV - 0.5) * vec2(aspect, 1.0);
            float d = length(p), soft = SCREEN_PIXEL_SIZE.y * 1.5;
            float wall = smoothstep(tube - soft, tube + soft, d);
            float shade = 0.85 * smoothstep(tube * 0.72, tube, d);
            // Ringe im Rohr, vom Okular schwach beleuchtet
            float ring = 0.055 * smoothstep(tube, tube + 0.004, d) * exp(-(d - tube) * 16.0) * (0.6 + 0.4 * sin(d * 420.0)) * (0.6 - 0.4 * p.y / max(d, 1e-3));
            COLOR = vec4(vec3(1.0, 0.85, 0.6) * ring, max(wall, shade));
        }
        """;

    private ColorRect _tube = null!;
    private Control _lines = null!;
    private Label _where = null!, _keys = null!;
    private ulong _openedAt;

    /// <summary>Wohin die Sterne gerade gedreht sind und wie gut man sie sieht (setzt die Sitzung).</summary>
    public double Latitude { get; set; }
    public GameCalendar? Calendar { get; set; }
    public float Seeing { get; set; }

    public bool IsOpen => Visible;
    public float Fov { get; private set; } = 20;

    /// <summary>Sind die Linien und Namen zu sehen? Die linke Taste schaltet um.</summary>
    public bool Drawn { get; set; } = true;

    public event Action? CloseRequested;
    public event Action<Vector2>? Turned;
    public event Action<Vector2>? TurnedByPad;

    /// <summary>Für den Probelauf: wie viele Namen zuletzt im Rohr standen.</summary>
    public int NamesForTest { get; private set; }
    public void ZoomForTest(float fov) => Fov = fov;

    public TelescopeScreen()
    {
        Layer = 8;
        Visible = false;
    }

    public override void _Ready()
    {
        var root = new Control { Theme = UiTheme.Window, MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);
        root.AddChild(_lines = new Control { MouseFilter = Control.MouseFilterEnum.Ignore });
        _lines.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _lines.Draw += DrawFigures;
        root.AddChild(_tube = new ColorRect { MouseFilter = Control.MouseFilterEnum.Ignore, Material = new ShaderMaterial { Shader = new Shader { Code = TubeShader } } });
        _tube.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        ((ShaderMaterial)_tube.Material).SetShaderParameter("tube", Tube);
        Label Line(float up, int size, Color color)
        {
            var l = Speech.Own(new Label { HorizontalAlignment = HorizontalAlignment.Left, AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = Control.MouseFilterEnum.Ignore });
            l.SetAnchorsPreset(Control.LayoutPreset.BottomLeft);
            (l.GrowVertical, l.OffsetLeft, l.OffsetRight, l.OffsetBottom, l.OffsetTop) = (Control.GrowDirection.Begin, 18, 250, -up, -up - 20);
            l.AddThemeFontSizeOverride("font_size", size);
            l.AddThemeColorOverride("font_color", color);
            root.AddChild(l);
            return l;
        }
        _keys = Line(14, 13, UiTheme.LightSoft);
        _where = Line(0, 18, UiTheme.Light);
        _where.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
        (_where.GrowVertical, _where.OffsetLeft, _where.OffsetRight, _where.OffsetTop, _where.OffsetBottom) = (Control.GrowDirection.End, 18, 250, 16, 40);
    }

    public void Open()
    {
        Visible = true;
        Fov = 20;
        _openedAt = Engine.GetProcessFrames();
        _released = false;
        _keys.Text = PadDriver.Active ? KeyTexts.Fill(Lang.Say("~padrightstick~ schwenkt, ~padrt~ holt heran, ~padlt~ weiter weg, ~pada~ zeigt Linien und Namen, ~padb~ beendet."))
            : Lang.Say("Maus: schwenken. Mausrad: heranholen. Linke Taste: Linien und Namen. Rechte Taste oder Esc: beenden.");
    }

    public void Close() => Visible = false;

    public bool PadPointerHidden => IsOpen;

    public bool PadCamera(Vector2 move, Vector2 turn, float lift)
    {
        if (!IsOpen) return false;
        if (turn != Vector2.Zero) TurnedByPad?.Invoke(turn);
        if (lift == 0) _released = true; // der Trigger, der es geöffnet hat, zählt noch nicht
        else if (_released) Zoom(lift * PadSteps * (float)GetProcessDeltaTime());
        return true;
    }

    /// <summary>So viele Rasten des Mausrads holt ein gehaltener Trigger in der Sekunde heran.</summary>
    private const float PadSteps = 8;

    private bool _released;

    private void Zoom(float steps) => Fov = Math.Clamp(Fov * MathF.Pow(0.86f, steps), Narrowest, Widest);

    /// <summary>Solange man hindurchschaut, gehören Maus und Tasten dem Rohr.</summary>
    public bool Takes(InputEvent e)
    {
        if (!IsOpen) return false;
        bool first = Engine.GetProcessFrames() == _openedAt; // der Klick, der es geöffnet hat
        switch (e)
        {
            case InputEventMouseMotion motion:
                Turned?.Invoke(motion.Relative);
                return true;
            case InputEventMouseButton { Pressed: true } button when !first:
                if (button.ButtonIndex == MouseButton.WheelUp) Zoom(1);
                else if (button.ButtonIndex == MouseButton.WheelDown) Zoom(-1);
                else if (button.ButtonIndex == MouseButton.Left) Drawn = !Drawn;
                else if (button.ButtonIndex == MouseButton.Right) CloseRequested?.Invoke();
                return true;
            case InputEventMouseButton: return true;
            case InputEventKey { Pressed: true, Echo: false } key:
                if (KeyMap.Pressed(GameAction.Screenshot, e)) return false;
                if (key.PhysicalKeycode == Key.Escape || KeyMap.Pressed(GameAction.Inventory, e) || KeyMap.Pressed(GameAction.Jump, e) || KeyMap.Pressed(GameAction.Sneak, e)
                    || KeyMap.Pressed(GameAction.Forward, e) || KeyMap.Pressed(GameAction.Back, e)) CloseRequested?.Invoke();
                return true;
            default: return false;
        }
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        ((ShaderMaterial)_tube.Material).SetShaderParameter("aspect", _tube.Size.Y > 0 ? _tube.Size.X / _tube.Size.Y : 1.78f);
        _lines.QueueRedraw();
        if (GetViewport().GetCamera3D() is not { } camera) return;
        var look = -camera.GlobalBasis.Z;
        double yaw = Math.Atan2(look.X, -look.Z) * 180 / Math.PI; // 0 Norden, 90 Osten
        int up = (int)Math.Round(Math.Asin(Math.Clamp(look.Y, -1, 1)) * 180 / Math.PI);
        string side = Lang.Say(Sides[((int)Math.Round(yaw / 45) % 8 + 8) % 8]);
        _where.Text = Lang.Say($"Blick nach {side}") + "\n" + (up >= 0 ? Lang.Say($"{up}° über dem Horizont") : Lang.Say($"{-up}° unter dem Horizont"));
    }

    private static readonly string[] Sides = ["Norden", "Nordosten", "Osten", "Südosten", "Süden", "Südwesten", "Westen", "Nordwesten"];

    private void DrawFigures()
    {
        NamesForTest = 0;
        if (!Drawn || Calendar is not { } calendar || Seeing < 0.05f || GetViewport().GetCamera3D() is not { } camera) return;
        double turn = Stars.Sidereal(calendar);
        var size = _lines.Size;
        float reach = size.Y * Tube, scale = size.Y / Math.Max(1, GetViewport().GetVisibleRect().Size.Y);
        var eye = camera.GlobalPosition;
        var look = -camera.GlobalBasis.Z;
        float strong = Math.Min(1, Seeing * 1.6f);
        var font = UiFont.Text;
        const int letters = 17;

        (Vector2 At, bool Seen) Spot((double X, double Y, double Z) d)
        {
            var w = Stars.ToWorld(d, Latitude, turn);
            var dir = new Vector3((float)w.X, (float)w.Y, (float)w.Z);
            return dir.Dot(look) < 0.2f ? (default, false) : (camera.UnprojectPosition(eye + dir * 50) * scale, dir.Y > 0.01f);
        }
        bool Inside(Vector2 p, float share) => p.DistanceTo(size / 2) < reach * share;

        void Name(string name, Vector2 at, Color color)
        {
            string text = Lang.Say(name);
            var wide = font.GetStringSize(text, HorizontalAlignment.Left, -1, letters);
            if (!Inside(at, 0.92f)) return;
            _lines.DrawString(font, at + new Vector2(-wide.X / 2, 0), text, HorizontalAlignment.Left, -1, letters, color);
            NamesForTest++;
        }

        var spots = new Dictionary<int, (Vector2 At, bool Seen)>();
        foreach (var figure in Stars.Figures)
        {
            foreach (int m in figure.Members)
                if (!spots.ContainsKey(m)) spots[m] = Spot((Stars.All[m].X, Stars.All[m].Y, Stars.All[m].Z));
            bool any = false;
            foreach (var (a, b) in figure.Lines)
            {
                var (p, q) = (spots[a], spots[b]);
                if (!p.Seen || !q.Seen) continue;
                // zwischen den Sternen, nicht durch sie hindurch
                var way = q.At - p.At;
                float length = way.Length();
                if (length < 16) continue;
                way /= length;
                any |= Inside(p.At, 0.95f) || Inside(q.At, 0.95f);
                _lines.DrawLine(p.At + way * 7, q.At - way * 7, new Color(0.62f, 0.76f, 1, 0.34f * strong), 1.2f, true);
            }
            var middle = Spot(figure.Middle);
            if (!any && !(middle.Seen && Inside(middle.At, 0.8f))) continue;
            // Der Name steht unter dem Bild; ist das Bild größer als das Rohr, in dessen unterem Teil
            float low = float.MinValue, sum = 0;
            int seen = 0;
            foreach (int m in figure.Members)
                if (spots[m].Seen && Inside(spots[m].At, 0.95f)) (low, sum, seen) = (Math.Max(low, spots[m].At.Y), sum + spots[m].At.X, seen + 1);
            if (seen > 0) Name(figure.Name, new Vector2(sum / seen, Math.Min(low + 30, size.Y / 2 + reach * 0.84f)), new Color(0.78f, 0.87f, 1, 0.75f * strong));
        }
        foreach (var p in Stars.Planets)
            if (Spot(Stars.At(p, calendar)) is { Seen: true } at)
                Name(p.Name, at.At + new Vector2(0, 26 + p.Radius * 2.3f / Mathf.DegToRad(Fov) * size.Y), new Color(1, 0.86f, 0.6f, 0.85f * strong));
    }
}
