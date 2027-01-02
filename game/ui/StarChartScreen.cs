using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Language;
using Selfcraft.Core.Time;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Die Sternkarte vor Augen: eine drehbare Scheibe, eingestellt auf jetzt. Der Rand ist der Horizont mit den Himmelsrichtungen, die Mitte der Punkt genau über einem.
/// Wie am Himmel, wenn man zu ihm hinaufschaut, liegt Osten links von Süden. Der Zeiger auf einem Bild nennt, was es zeigt.
/// </summary>
public sealed partial class StarChartScreen : CanvasLayer
{
    private Control _root = null!, _disc = null!;
    private Label _name = null!, _text = null!;
    private int _marked = -1;

    public double Latitude { get; set; } = Stars.HomeLatitude;
    public GameCalendar? Calendar { get; set; }

    public bool IsOpen => _root.Visible;
    public event Action? Closed;

    /// <summary>Für den Probelauf: dieses Sternbild hervorheben, und wie viele gerade auf der Scheibe stehen.</summary>
    public void MarkForTest(int figure) => Mark(figure);
    public int ShownForTest { get; private set; }
    public Control DiscForTest => _disc;
    public int FigureForTest => _marked;

    public StarChartScreen() => Layer = 6;

    public override void _Ready()
    {
        _root = new Control { Visible = false, Theme = UiTheme.Window };
        _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);
        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(center);
        var frame = new PanelContainer();
        frame.AddThemeStyleboxOverride("panel", UiTheme.Frame(14));
        center.AddChild(frame);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 8);
        frame.AddChild(box);
        box.AddChild(UiTheme.TitlePlate("Sternkarte", 24));
        var sheet = new PanelContainer { Theme = UiTheme.Paper };
        sheet.AddThemeStyleboxOverride("panel", UiTheme.Parchment(12));
        box.AddChild(sheet);
        var rows = new VBoxContainer();
        rows.AddThemeConstantOverride("separation", 4);
        sheet.AddChild(rows);
        rows.AddChild(_disc = new Control { CustomMinimumSize = new Vector2(500, 500), MouseFilter = Control.MouseFilterEnum.Stop });
        _disc.Draw += DrawDisc;
        _disc.GuiInput += e => { if (e is InputEventMouseMotion m) Mark(At(m.Position)); };
        _disc.MouseExited += () => Mark(-1);
        _name = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        _name.AddThemeFontSizeOverride("font_size", 19);
        rows.AddChild(_name);
        _text = new Label { HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(500, 44) };
        _text.AddThemeFontSizeOverride("font_size", 15);
        rows.AddChild(_text);
    }

    public void Open()
    {
        _root.Visible = true;
        Fit();
        Mark(-1);
    }

    /// <summary>Passt die Scheibe nicht ins Fenster, wird sie kleiner.</summary>
    private void Fit()
    {
        float side = Math.Clamp(_root.Size.Y - 250, 240, 560);
        if (_disc.CustomMinimumSize.Y == side) return;
        _disc.CustomMinimumSize = new Vector2(side, side);
        _text.CustomMinimumSize = new Vector2(Math.Max(side, 420), 44);
    }

    public void RequestClose()
    {
        if (!IsOpen) return;
        _root.Visible = false;
        Closed?.Invoke();
    }

    public override void _Input(InputEvent e)
    {
        if (!MouseCapture.Accepts(e) || !IsOpen) return;
        bool away = KeyMap.Closes(e) || e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right };
        if (!away) return;
        RequestClose();
        GetViewport().SetInputAsHandled();
    }

    public override void _Process(double delta)
    {
        if (!IsOpen) return;
        Fit();
        _disc.QueueRedraw();
    }

    private void Mark(int figure)
    {
        _marked = figure;
        _name.Text = figure < 0 ? "Der Himmel, wie er jetzt steht" : Stars.Figures[figure].Name;
        _text.Text = figure < 0 ? "Halte die Karte so, dass die Richtung, in die du schaust, unten liegt." : Stars.Figures[figure].Shows;
        _disc.QueueRedraw();
    }

    // ---------------- Die Scheibe ----------------

    private float Radius => Math.Min(_disc.Size.X, _disc.Size.Y) / 2 - 26;

    /// <summary>Stelle auf der Scheibe: Norden oben, Osten links.</summary>
    private (Vector2 At, bool Seen) Spot((double X, double Y, double Z) d, double turn)
    {
        var w = Stars.ToWorld(d, Latitude, turn);
        double away = Math.Acos(Math.Clamp(w.Y, -1, 1)) / (Math.PI / 2), flat = Math.Sqrt(w.X * w.X + w.Z * w.Z);
        var middle = _disc.Size / 2;
        return flat < 1e-9 ? (middle, true) : (middle + new Vector2((float)(-w.X / flat * away), (float)(w.Z / flat * away)) * Radius, away <= 1);
    }

    private int At(Vector2 point)
    {
        if (Calendar is not { } calendar) return -1;
        double turn = Stars.Sidereal(calendar);
        int best = -1;
        float near = 34;
        for (int i = 0; i < Stars.Figures.Count; i++)
        {
            var f = Stars.Figures[i];
            foreach (var (a, b) in f.Lines)
            {
                var (p, q) = (Spot(Of(a), turn), Spot(Of(b), turn));
                if (!p.Seen || !q.Seen) continue;
                float away = Geometry2D.GetClosestPointToSegment(point, p.At, q.At).DistanceTo(point);
                if (away < near) (best, near) = (i, away);
            }
        }
        return best;
    }

    private static (double X, double Y, double Z) Of(int star) => (Stars.All[star].X, Stars.All[star].Y, Stars.All[star].Z);

    private static readonly Color Night = new("1c2744"), Deep = new("141c33"), Brass = new("b08a45"), Chalk = new("e9e2c8");

    private void DrawDisc()
    {
        if (Calendar is not { } calendar) return;
        double turn = Stars.Sidereal(calendar);
        var middle = _disc.Size / 2;
        float r = Radius;
        _disc.DrawCircle(middle, r + 24, Brass.Darkened(0.35f), true, -1, true);
        _disc.DrawCircle(middle, r + 22, Brass, true, -1, true);
        _disc.DrawCircle(middle, r + 2, Brass.Darkened(0.5f), true, -1, true);
        _disc.DrawCircle(middle, r, Deep, true, -1, true);
        _disc.DrawCircle(middle, r * 0.92f, Night, true, -1, true);
        for (int i = 0; i < 72; i++) // Teilung am Rand, alle fünf Grad
        {
            var way = Vector2.Up.Rotated(i * Mathf.Tau / 72);
            _disc.DrawLine(middle + way * (r + 3), middle + way * (r + (i % 9 == 0 ? 10 : i % 3 == 0 ? 7 : 5)), UiTheme.Ink, 1, true);
        }
        foreach (float ring in (float[])[1 / 3f, 2 / 3f]) _disc.DrawArc(middle, r * ring, 0, Mathf.Tau, 90, new Color(Chalk, 0.1f), 1, true);

        // Milchstraße als heller Hauch: Punkte entlang des Bandes
        var (g, b0) = (Stars.Galaxy, Stars.Bulge);
        var c0 = (X: g.Y * b0.Z - g.Z * b0.Y, Y: g.Z * b0.X - g.X * b0.Z, Z: g.X * b0.Y - g.Y * b0.X);
        for (int k = 0; k < 480; k++)
        {
            double i = k / 4.0 + 0.3 * Math.Sin(k * 2.4);
            var (sin, cos) = Math.SinCos(i / 120.0 * Math.Tau);
            var p = Spot((b0.X * cos + c0.X * sin, b0.Y * cos + c0.Y * sin, b0.Z * cos + c0.Z * sin), turn);
            float wide = r * (0.07f + 0.06f * (float)Math.Pow(cos * 0.5 + 0.5, 2)) * (0.3f + 0.7f * (k * 37 % 100) / 100f);
            if (p.Seen && p.At.DistanceTo(middle) + wide < r) _disc.DrawCircle(p.At, wide, new Color(0.7f, 0.76f, 0.95f, 0.011f), true, -1, true);
        }

        foreach (var s in Stars.All)
        {
            if (s.Light < 0.16f) continue;
            var p = Spot((s.X, s.Y, s.Z), turn);
            if (p.Seen) _disc.DrawCircle(p.At, 0.5f + 2.6f * s.Light * s.Light, new Color(Chalk, 0.35f + 0.65f * s.Light), true, -1, true);
        }

        ShownForTest = 0;
        var names = new List<Rect2>();
        var font = UiFont.Text;
        for (int i = 0; i < Stars.Figures.Count; i++)
        {
            var f = Stars.Figures[i];
            bool marked = i == _marked;
            var line = marked ? UiTheme.Gold : new Color(0.66f, 0.78f, 1, 0.5f);
            int seen = 0;
            foreach (var (a, b) in f.Lines)
            {
                var (p, q) = (Spot(Of(a), turn), Spot(Of(b), turn));
                if (!p.Seen || !q.Seen) continue;
                seen++;
                _disc.DrawLine(p.At, q.At, line, marked ? 2 : 1.2f, true);
            }
            if (seen * 2 < f.Lines.Length) continue;
            ShownForTest++;
            var dots = f.Members.Select(m => Spot(Of(m), turn)).Where(p => p.Seen).ToArray();
            string text = Lang.Say(f.Name);
            const int letters = 14;
            var size = font.GetStringSize(text, HorizontalAlignment.Left, -1, letters);
            float x = dots.Average(p => p.At.X), low = dots.Max(p => p.At.Y), high = dots.Min(p => p.At.Y);
            // unter dem Bild, sonst darüber; was sich dort überschneidet oder über den Rand ragt, lässt den Namen weg
            foreach (float y in (float[])[low + size.Y + 2, high - 7])
            {
                var area = new Rect2(x - size.X / 2, y - size.Y * 0.8f, size);
                if (names.Any(n => n.Intersects(area)) || Corners(area).Any(k => k.DistanceTo(middle) > r - 3)) continue;
                names.Add(area);
                _disc.DrawString(font, new Vector2(area.Position.X, y), text, HorizontalAlignment.Left, -1, letters, marked ? UiTheme.Gold : new Color(Chalk, 0.85f));
                break;
            }
        }

        foreach (var (text, way) in new[] { ("N", Vector2.Up), ("O", Vector2.Left), ("S", Vector2.Down), ("W", Vector2.Right) })
        {
            string shown = Lang.Say(text, "Himmelsrichtung");
            var size = UiFont.Heading.GetStringSize(shown, HorizontalAlignment.Left, -1, 17);
            var at = middle + way * (r + 12);
            _disc.DrawCircle(at, 11, Brass, true, -1, true);
            _disc.DrawString(UiFont.Heading, at + new Vector2(-size.X / 2, 6), shown, HorizontalAlignment.Left, -1, 17, UiTheme.Ink);
        }
    }

    private static Vector2[] Corners(Rect2 a) => [a.Position, a.End, new(a.Position.X, a.End.Y), new(a.End.X, a.Position.Y)];
}
