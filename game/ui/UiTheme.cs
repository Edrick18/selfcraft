using Godot;
using Selfcraft.Core.Painting;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Gemeinsames Aussehen der Fenster: gespaltene Bretter, an den Ecken mit Leder verschnürt, gerissenes Pergament, ausgestemmte Felder, Ocker und Rötel statt
/// leuchtender Ränder. Alles malt <c>Selfcraft.Core.Painting</c> im Code für genau die Größe der Fläche, es gibt keine Bilddateien.
/// </summary>
public static partial class UiTheme
{
    public static readonly Color Ink = new("2e1f10");
    public static readonly Color InkSoft = new("5b4428");
    public static readonly Color Light = new("f5e9ca");
    public static readonly Color LightSoft = new("d2bd95");
    public static readonly Color Gold = new("f2c35a");
    public static readonly Color Good = new("35621c");
    public static readonly Color Warn = new("9a2a16");
    public static readonly Color Amber = new("8f5206");

    /// <summary>Eingebrannte Schrift auf hellem Holz.</summary>
    public static readonly Color Burnt = new("24150a");

    // ---------------- Flächen ----------------

    /// <summary>Hülle eines Fensters; sie steht ringsum zwölf Bildschirmpunkte über.</summary>
    public static StyleBox Frame(int margin) => new PaintedBox(Shells.Window, margin, Shells.Over);

    /// <summary>Brett für Überschriften, ragt links und rechts über das Fenster hinaus.</summary>
    public static StyleBox Board(int margin) => new PaintedBox(Shells.Title, margin, Shells.Over, wide: Shells.TitleOver);

    public static StyleBox Parchment(int margin) => new PaintedBox(Leaf, margin, Papers.Over);

    /// <summary>Kleineres Blatt, das auf dem Pergament liegt.</summary>
    public static StyleBox Card(int margin) => new PaintedBox(Slip, margin, Papers.Over, 4);

    private static Sheet Leaf(int w, int h, uint seed) => Papers.Parchment(w, h, false, seed);

    private static Sheet Slip(int w, int h, uint seed) => Papers.Parchment(w, h, true, seed);

    // ---------------- Felder ----------------

    private const int SlotLooks = 12;

    public static readonly StyleBox Slot = Hole(Hold.Plain);
    public static readonly StyleBox SlotHover = Hole(Hold.Hover);
    public static readonly StyleBox SlotDrag = Hole(Hold.Drag);
    public static readonly StyleBox SlotSelected = Hole(Hold.Chosen);
    public static readonly StyleBox SlotPinned = Hole(Hold.Pinned);
    public static readonly StyleBox SlotMissing = Hole(Hold.Missing);
    public static readonly StyleBox SlotEmpty = Hole(Hold.Empty);

    public static readonly StyleBox SlotOre = Hole(Hold.Ore), SlotAmmo = Hole(Hold.Ammo), SlotTools = Hole(Hold.Tools), SlotHerbs = Hole(Hold.Herbs); // eingeschränkte Taschen

    private static PaintedBox Hole(Hold state) => new((w, h, seed) => Carvings.Slot(w, h, state, seed), looks: SlotLooks, fine: true);

    /// <summary>Eingelassene Mulde, etwa hinter dem Lagerraster.</summary>
    public static StyleBox Pit(int margin) => new PaintedBox(Carvings.Pit, margin);

    // ---------------- Überschrift ----------------

    /// <summary>Brett mit der eingebrannten Überschrift eines Fensters.</summary>
    public static PanelContainer TitlePlate(string text, int size = 23)
    {
        var plate = new PanelContainer();
        plate.AddThemeStyleboxOverride("panel", Board(8));
        var title = new Label
        {
            Text = text, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            CustomMinimumSize = new Vector2(0, 30),
        };
        Burn(title, size);
        plate.AddChild(title);
        return plate;
    }

    /// <summary>Schrift ins Holz brennen: dunkle Buchstaben, ringsum ist das Holz angesengt.</summary>
    public static void Burn(Label label, int size)
    {
        label.AddThemeFontOverride("font", UiFont.Heading);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", Burnt);
        label.AddThemeColorOverride("font_shadow_color", Colors.Transparent);
        label.AddThemeColorOverride("font_outline_color", new Color("6b4a2a", 0.4f));
        label.AddThemeConstantOverride("outline_size", 6);
    }

    // ---------------- Theme ----------------

    private static Theme? _window, _paper;

    /// <summary>Theme eines Fensters auf Holz.</summary>
    public static Theme Window => _window ??= BuildWindow();

    /// <summary>Für alles, was auf Pergament steht: dunkle Tinte statt heller Schrift.</summary>
    public static Theme Paper => _paper ??= BuildPaper();

    /// <summary>Kreidestrich um das, was die Tastatur gerade bedient.</summary>
    public static readonly StyleBox FocusRing = new PaintedBox((w, h, seed) => Carvings.Ring(w, h, Stuff.Chalk, seed), over: 2, fine: true);

    /// <summary>Ein Knopf im gegebenen Zustand; gedrückte sitzen einen gemalten Bildpunkt tiefer, die Schrift geht mit.</summary>
    public static StyleBox Button(Press state)
    {
        bool low = state is Press.Down or Press.Chosen;
        return new PaintedBox((w, h, seed) => Carvings.Button(w, h, state, seed), over: Carvings.ButtonOver, looks: 8, fine: true).Inset(12, low ? 6 : 4, low ? 4 : 6);
    }

    private static Theme BuildWindow()
    {
        var t = new Theme { DefaultFont = UiFont.Text, DefaultFontSize = 15 };
        t.SetColor("font_color", "Label", Light);
        t.SetColor("font_shadow_color", "Label", new Color("0d0703", 0.85f));
        t.SetConstant("shadow_offset_x", "Label", 1);
        t.SetConstant("shadow_offset_y", "Label", 2);

        t.SetStylebox("normal", "Button", Button(Press.Normal));
        t.SetStylebox("hover", "Button", Button(Press.Hover));
        t.SetStylebox("pressed", "Button", Button(Press.Chosen));
        t.SetStylebox("hover_pressed", "Button", Button(Press.Chosen));
        t.SetStylebox("disabled", "Button", Button(Press.Off));
        t.SetStylebox("focus", "Button", FocusRing);
        t.SetFont("font", "Button", UiFont.Heading);
        t.SetColor("font_color", "Button", new Color("fbf0d4"));
        t.SetColor("font_hover_color", "Button", new Color("fffaf0"));
        t.SetColor("font_focus_color", "Button", new Color("fbf0d4"));
        t.SetColor("font_pressed_color", "Button", Burnt);
        t.SetColor("font_hover_pressed_color", "Button", Burnt);
        t.SetColor("font_disabled_color", "Button", new Color("a89a83"));
        t.SetConstant("h_separation", "Button", 6);

        t.SetStylebox("normal", "LineEdit", new PaintedBox(Carvings.Groove).Inset(12, 6, 6));
        t.SetStylebox("focus", "LineEdit", new PaintedBox((w, h, seed) => Carvings.Ring(w, h, Stuff.Ochre, seed), over: 2));
        t.SetColor("font_color", "LineEdit", Light);
        t.SetColor("font_placeholder_color", "LineEdit", new Color(LightSoft, 0.7f));
        t.SetColor("caret_color", "LineEdit", new Color("d3ab66"));
        t.SetColor("selection_color", "LineEdit", new Color("805922"));
        t.SetIcon("clear", "LineEdit", PaintedBox.Texture(Inks.Cross()));

        t.SetStylebox("scroll", "VScrollBar", new PaintedBox(Carvings.Track).Inset(6, 0, 0));
        t.SetStylebox("grabber", "VScrollBar", Grip(Press.Normal));
        t.SetStylebox("grabber_highlight", "VScrollBar", Grip(Press.Hover));
        t.SetStylebox("grabber_pressed", "VScrollBar", Grip(Press.Down));

        t.SetStylebox("slider", "HSlider", new PaintedBox(Carvings.Track).Inset(4, 6, 6));
        foreach (string area in new[] { "grabber_area", "grabber_area_highlight" })
            t.SetStylebox(area, "HSlider", new PaintedBox((w, h, seed) => Carvings.Paint(w, h, Stuff.Ochre, seed, 2)).Inset(0, 6, 6));
        t.SetIcon("grabber", "HSlider", PaintedBox.Texture(Carvings.Grip(8, 13, Press.Normal, 3)));
        t.SetIcon("grabber_highlight", "HSlider", PaintedBox.Texture(Carvings.Grip(8, 13, Press.Hover, 3)));
        t.SetIcon("grabber_disabled", "HSlider", PaintedBox.Texture(Carvings.Grip(8, 13, Press.Off, 3)));

        foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" }) t.SetStylebox(state, "CheckButton", new StyleBoxEmpty());
        t.SetStylebox("focus", "CheckButton", FocusRing);
        // Ein Schalter wird beim Einschalten nicht zum hellen Brett: Seine Schrift bleibt hell
        t.SetColor("font_pressed_color", "CheckButton", new Color("fbf0d4"));
        t.SetColor("font_hover_pressed_color", "CheckButton", new Color("fffaf0"));
        foreach (bool on in new[] { true, false })
        foreach (bool off in new[] { true, false })
            t.SetIcon((on ? "checked" : "unchecked") + (off ? "_disabled" : ""), "CheckButton", PaintedBox.Texture(Carvings.Switch(24, 12, on, off, 5)));

        t.SetIcon("arrow", "OptionButton", PaintedBox.Texture(Carvings.Arrow()));
        t.SetConstant("arrow_margin", "OptionButton", 12);
        t.SetStylebox("panel", "PopupMenu", new PaintedBox(Carvings.Tray, 10));
        t.SetStylebox("hover", "PopupMenu", new PaintedBox(Carvings.Mark));
        t.SetFont("font", "PopupMenu", UiFont.Heading);
        t.SetFontSize("font_size", "PopupMenu", 15);
        t.SetColor("font_color", "PopupMenu", new Color("fbf0d4"));
        t.SetColor("font_hover_color", "PopupMenu", Burnt);
        t.SetConstant("v_separation", "PopupMenu", 12);
        foreach (string icon in new[] { "radio_checked", "checked" }) t.SetIcon(icon, "PopupMenu", PaintedBox.Texture(Carvings.Tick(true)));
        foreach (string icon in new[] { "radio_unchecked", "unchecked" }) t.SetIcon(icon, "PopupMenu", PaintedBox.Texture(Carvings.Tick(false)));

        t.SetStylebox("panel", "TooltipPanel", Tooltip);
        t.SetColor("font_color", "TooltipLabel", Light);
        t.SetFontSize("font_size", "TooltipLabel", 14);
        return t;
    }

    private static PaintedBox Grip(Press state) => new((w, h, seed) => Carvings.Grip(w, h, state, seed));

    /// <summary>Lederfleck mit Naht für Kurztexte.</summary>
    public static StyleBox Tooltip => new PaintedBox(Carvings.Patch).Inset(14, 10, 11);

    private static Theme BuildPaper()
    {
        var t = new Theme();
        t.SetColor("font_color", "Label", Ink);
        t.SetColor("font_shadow_color", "Label", Colors.Transparent);
        return t;
    }

    // ---------------- Anzeige im Spiel ----------------

    /// <summary>Brett mit Kerbe hinter einem Balken; die Farbe darin kommt aus <see cref="BarPaint"/>.</summary>
    public static StyleBox Bar => new PaintedBox(Carvings.Bar, over: 1, looks: 4);

    /// <summary>Farbe eines Balkens; je Balken einmal anlegen, jede hat ihre eigenen Bilder.</summary>
    public static StyleBox BarPaint(Stuff paint) => new PaintedBox((w, h, seed) => Carvings.Paint(w, h, paint, seed, 0));

    /// <summary>Brett unter der Schnellleiste.</summary>
    public static StyleBox Shelf(int margin) => new PaintedBox(Carvings.Shelf, margin, 2, 4);
}
