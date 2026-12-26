using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Painting;
using Selfcraft.Core.World;
using Selfcraft.Game.Ui;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>
/// Musterbilder für das handgemachte Aussehen (Schritt „UiStyle“): ein Fenster mit Pergament, Inventar, Pausenmenü, Anzeige im Spiel und alle Teile in allen
/// Zuständen, je in zwei Bildgrößen. Dazu die Zeiten: wie lange eine Fläche braucht und ob beim Überfahren und Ziehen etwas ruckelt.
/// </summary>
public partial class Probe
{
    private async Task UiStyle(GameSession s)
    {
        s.Client.SendChat("/zeit 11");
        s.Client.SendChat("/wetter klar");
        s.Player.Body.Pitch = -0.02;
        PaintTimes();
        foreach (var (item, _) in StylePack)
            if (item.Length > 0 && ItemNamed(item) == 0) Note($"  Kein Gegenstand „{item}“");
        var window = GetWindow();
        var whole = window.Size;
        s.Hud.Visible = false;
        foreach (var size in RuleScreens)
        {
            window.Size = size;
            await Seconds(1);
            string end = $"_{size.X}";
            await Page("ui_1_neue_welt" + end, 0.55f, root =>
            {
                var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
                row.AddThemeConstantOverride("separation", 56);
                Fill(root, row);
                row.AddChild(StyleWindow());
            });
            await Page("ui_2_inventar" + end, 0.45f, StyleInventory);
            await Page("ui_3_pause" + end, 0.35f, StylePause);
            await Page("ui_4_anzeige" + end, 0, StyleHud);
            await Page("ui_5_teile" + end, 0.55f, StyleParts, StyleMoves);
        }
        window.Size = whole;
        s.Hud.Visible = true;
        await Seconds(0.3);
    }

    /// <summary>Legt eine Seite über die Welt, fotografiert sie und räumt sie wieder weg.</summary>
    private async Task Page(string name, float dim, Action<Control> build, Func<Control, string, Task>? then = null)
    {
        var layer = new CanvasLayer { Layer = 50 };
        var root = new Control { Theme = UiTheme.Window };
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(layer);
        layer.AddChild(root);
        var veil = new ColorRect { Color = new Color(0.03f, 0.02f, 0.01f, dim) };
        veil.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(veil);
        var before = PaintedBox.Work;
        build(root);
        await Seconds(0.4);
        var after = PaintedBox.Work;
        Note($"  {name}: {after.Painted - before.Painted} Flächen in {after.Milliseconds - before.Milliseconds:0.0} ms gemalt, im Speicher {after.Count} Bilder, {after.Bytes / 1048576.0:0.0} MB");
        Shot(name);
        if (then is not null) await then(root, name);
        layer.QueueFree();
        await Frame();
    }

    private static void Fill(Control root, Control inner)
    {
        inner.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(inner);
    }

    private static T Styled<T>(T control, string name, StyleBox box) where T : Control
    {
        control.AddThemeStyleboxOverride(name, box);
        return control;
    }

    private static BoxContainer Box(bool upright, int gap, params Control[] inner)
    {
        BoxContainer box = upright ? new VBoxContainer() : new HBoxContainer();
        box.AddThemeConstantOverride("separation", gap);
        foreach (var c in inner) box.AddChild(c);
        return box;
    }

    private static Label Word(string text, int size = 15, Font? font = null, Color? color = null)
    {
        var l = new Label { Text = text, VerticalAlignment = VerticalAlignment.Center };
        l.AddThemeFontSizeOverride("font_size", size);
        if (font is not null) l.AddThemeFontOverride("font", font);
        if (color is { } c) l.AddThemeColorOverride("font_color", c);
        return l;
    }

    // ---------------- 1: heute und neu ----------------

    private static Control StyleWindow()
    {
        var frame = Styled(new PanelContainer { Theme = UiTheme.Window, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter }, "panel", UiTheme.Frame(16));
        var column = Box(true, 12);
        frame.AddChild(column);
        column.AddChild(UiTheme.TitlePlate("Neue Welt"));

        var sheet = Styled(new PanelContainer { Theme = UiTheme.Paper, CustomMinimumSize = new Vector2(540, 0) }, "panel", UiTheme.Parchment(18));
        column.AddChild(sheet);
        var edit = new LineEdit { Text = "Tal am Fluss", CustomMinimumSize = new Vector2(0, 34), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var about = Word("So ist das Spiel gedacht: Hunger, harte Winter und wilde Tiere. Wer nichts einlagert, kommt nicht durch das erste Jahr.");
        about.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var rules = Box(true, 6);
        foreach (var (rule, value) in new[] { ("Beim Tod", "alles fällt"), ("Lebenspunkte", "15"), ("Essen verdirbt", "× 1"), ("Tiere und Monster", "angriffslustig") })
        {
            var right = Word(value, color: UiTheme.InkSoft);
            right.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            right.HorizontalAlignment = HorizontalAlignment.Right;
            rules.AddChild(Box(false, 0, Word(rule), right));
        }
        foreach (var (rule, on) in new[] { ("Harte Winter", true), ("Feuer greift über", false) })
        {
            var gap = new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            rules.AddChild(Box(false, 0, Word(rule), gap, new CheckButton { ButtonPressed = on, FocusMode = Control.FocusModeEnum.None }));
        }
        sheet.AddChild(Box(true, 12, Box(false, 12, Word("Name der Welt"), edit), Word("Vintage", 19, UiFont.Heading), about, rules));

        var buttons = Box(false, 10);
        foreach (string text in new[] { "Vintage", "Gemütlich", "Wildnis", "Eigene Regeln" })
            buttons.AddChild(new Button { Text = text, ToggleMode = true, ButtonPressed = text == "Vintage", CustomMinimumSize = new Vector2(0, 42), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        column.AddChild(buttons);
        return frame;
    }

    // ---------------- 2: Inventar ----------------

    private static Panel StyleSlot(int size, StyleBox style, ushort item = 0, int count = 1, bool faint = false)
    {
        var slot = Styled(new Panel { CustomMinimumSize = new Vector2(size, size), SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter }, "panel", style);
        if (item == 0) return slot;
        int pad = size > 44 ? 8 : 5; // wie heute im Rucksack und auf den Rezeptkarten
        var icon = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Position = new Vector2(pad, pad), Size = new Vector2(size - 2 * pad, size - 2 * pad), MouseFilter = Control.MouseFilterEnum.Ignore,
            Modulate = new Color(1, 1, 1, faint ? 0.6f : 1),
        };
        icon.ShowIcon(BlockMaterials.Icon(item));
        slot.AddChild(icon);
        if (count > 1)
        {
            var number = Word(count.ToString(), color: UiTheme.Light);
            number.HorizontalAlignment = HorizontalAlignment.Right;
            number.Position = new Vector2(2, size - 27);
            number.Size = new Vector2(size - 8, 22);
            number.AddThemeColorOverride("font_outline_color", Colors.Black);
            number.AddThemeConstantOverride("outline_size", 4);
            slot.AddChild(number);
        }
        return slot;
    }

    private static readonly (string Name, int Count)[] StylePack =
    [
        ("Eichenstamm", 12), ("Feuerstein", 7), ("Stock", 23), ("Flachsfasern", 9), ("", 0), ("Kupferkies", 14), ("Stein", 48), ("", 0), ("Vorratsgefäß", 1),
        ("Eichenbretter", 36), ("Ziegelmauer", 20), ("Fladenbrot", 4), ("Basalt", 22), ("Leder", 6), ("Steinkohle", 19), ("Holzkohle", 31), ("Truhe", 1), ("Fass", 1),
        ("", 0), ("Eisenamboss", 1), ("Kerze", 5), ("Eisenbarren", 8), ("Bronzebarren", 2), ("", 0), ("", 0), ("Salz", 16), ("Handmühle", 1),
        ("Kupferspitzhacke", 1), ("Feuersteinbeil", 1), ("Fackel", 24), ("Langbogen", 1), ("Pfeil mit Steinspitze", 18), ("", 0), ("Eisenbarren", 5), ("Holzleiter", 6), ("Leinenverband", 3),
    ];

    private static ushort ItemNamed(string name) => name.Length == 0 ? (ushort)0 : ItemCatalog.Listed.FirstOrDefault(d => d.Name == name)?.Id ?? 0;

    private static void StyleInventory(Control root)
    {
        const int size = 52;
        var center = new CenterContainer();
        Fill(root, center);
        center.OffsetRight = -400;
        var frame = Styled(new PanelContainer(), "panel", UiTheme.Frame(16));
        center.AddChild(frame);
        var window = Box(true, 10);
        frame.AddChild(window);

        // Titel links, Knopf „?“ rechts
        var plate = Styled(new PanelContainer(), "panel", UiTheme.Board(8));
        var title = Word("Inventar");
        UiTheme.Burn(title, 23);
        title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var space = new Control { CustomMinimumSize = new Vector2(12, 30) };
        plate.AddChild(Box(false, 10, space, title, new Button { Text = "?", CustomMinimumSize = new Vector2(36, 30) }, new Control { CustomMinimumSize = new Vector2(12, 0) }));
        window.AddChild(plate);

        Label Head(string text) => Word(text, 17, UiFont.Heading, UiTheme.Light);
        GridContainer Grid(int columns, IEnumerable<Panel> slots)
        {
            var grid = new GridContainer { Columns = columns, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
            grid.AddThemeConstantOverride("h_separation", 4);
            grid.AddThemeConstantOverride("v_separation", 4);
            foreach (var slot in slots) grid.AddChild(slot);
            return grid;
        }

        string[] craft = ["Stock", "", "", "Flachsfasern", "", "", "Stock", "", ""];
        var arrow = new PaintedArrow { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        arrow.Set(1);
        var row = Box(false, 16, Grid(3, craft.Select(n => StyleSlot(size, UiTheme.Slot, ItemNamed(n)))), arrow, StyleSlot(size + 12, UiTheme.Slot, ItemNamed("Fackel"), 4));
        row.Alignment = BoxContainer.AlignmentMode.Center;
        StyleBox Look(int i) => i switch { 3 => UiTheme.SlotHover, 12 => UiTheme.SlotSelected, _ => UiTheme.Slot };
        var pack = StylePack.Select((p, i) => StyleSlot(size, Look(i), ItemNamed(p.Name), p.Count)).ToArray();
        var left = Box(true, 8, Head("Herstellen"), row, Head("Rucksack"), Grid(9, pack.Take(27)), Head("Schnellleiste"), Grid(9, pack.Skip(27)));

        var sheet = Styled(new PanelContainer { Theme = UiTheme.Paper, CustomMinimumSize = new Vector2(286, 0) }, "panel", UiTheme.Parchment(16));
        var cards = Box(true, 14, Word("Fackel", 17, UiFont.Heading));
        foreach (var (inputs, missing) in new[] { (new[] { "Stock", "Flachsfasern" }, false), (["Stock", "Kerze"], true) })
        {
            var card = Styled(new PanelContainer { Theme = UiTheme.Paper }, "panel", UiTheme.Card(14));
            var line = Box(false, 6);
            foreach (string n in inputs) line.AddChild(StyleSlot(44, missing && n == "Kerze" ? UiTheme.SlotMissing : UiTheme.Slot, ItemNamed(n), faint: missing && n == "Kerze"));
            line.AddChild(Word("ergibt", color: UiTheme.InkSoft));
            line.AddChild(StyleSlot(44, UiTheme.Slot, ItemNamed("Fackel"), 4));
            card.AddChild(line);
            cards.AddChild(card);
        }
        sheet.AddChild(cards);
        window.AddChild(Box(false, 18, left, sheet));

        // Rechts am Bildrand die Liste aller Gegenstände
        var list = Styled(new PanelContainer(), "panel", UiTheme.Frame(16));
        list.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.RightWide);
        (list.OffsetLeft, list.OffsetRight, list.OffsetTop, list.OffsetBottom) = (-390, -16, 16, -16);
        root.AddChild(list);
        var page = Word("Seite 1 von 5", font: UiFont.Heading);
        page.HorizontalAlignment = HorizontalAlignment.Center;
        page.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        int rows = Math.Max(1, (int)(root.GetViewportRect().Size.Y - 150) / 43);
        var cells = Grid(8, ItemCatalog.Listed.Take(rows * 8).Select(d => StyleSlot(40, UiTheme.Slot, d.Id)));
        cells.AddThemeConstantOverride("h_separation", 3);
        cells.AddThemeConstantOverride("v_separation", 3);
        cells.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        list.AddChild(Box(true, 8,
            Box(false, 6, new Button { Text = "◀", Disabled = true, CustomMinimumSize = new Vector2(40, 30) }, page, new Button { Text = "▶", CustomMinimumSize = new Vector2(40, 30) }),
            cells, new LineEdit { PlaceholderText = "Suchen …", CustomMinimumSize = new Vector2(0, 34) }));
    }

    // ---------------- 3: Pausenmenü ----------------

    private static void StylePause(Control root)
    {
        var center = new CenterContainer();
        Fill(root, center);
        var frame = Styled(new PanelContainer(), "panel", UiTheme.Frame(22));
        center.AddChild(frame);
        var column = Box(true, 10, UiTheme.TitlePlate("Pause"));
        column.CustomMinimumSize = new Vector2(420, 0);
        frame.AddChild(column);
        foreach (string text in new[] { "Weiterspielen", "Lexikon", "Karte", "Welt", "Fürs Heimnetz öffnen", "Fürs Internet öffnen" })
        {
            var b = new Button { Text = text, CustomMinimumSize = new Vector2(0, 44) };
            if (text == "Weiterspielen") b.AddThemeStyleboxOverride("normal", UiTheme.Button(Press.Hover)); // als läge die Maus darauf
            column.AddChild(b);
        }
        var shadows = new OptionButton { CustomMinimumSize = new Vector2(0, 44) };
        shadows.AddItem("Schatten: hoch");
        column.AddChild(shadows);
        column.AddChild(Box(false, 12, Word("Lautstärke: 80 %"), new HSlider { Value = 80, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter }));
        column.AddChild(new Button { Text = "Speichern und zum Hauptmenü", CustomMinimumSize = new Vector2(0, 44) });
    }

    // ---------------- 4: Anzeige im Spiel ----------------

    private static void StyleHud(Control root)
    {
        var column = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        column.AddThemeConstantOverride("separation", 6);
        Fill(root, column);
        column.OffsetBottom = -14;

        var bars = Box(false, 16);
        bars.Alignment = BoxContainer.AlignmentMode.Center;
        column.AddChild(bars);
        foreach (var (text, paint, full) in new[] { ("Leben 12,5 / 15,0", Stuff.RedChalk, 12.5f / 15), ("Sättigung 1010 / 1500", Stuff.Ochre, 1010f / 1500) })
        {
            var bar = Styled(new Panel { CustomMinimumSize = new Vector2(266, 22) }, "panel", UiTheme.Bar);
            var fill = Styled(new Panel { Position = new Vector2(8, 6), Size = new Vector2(Mathf.Round(250 * full), 10) }, "panel", UiTheme.BarPaint(paint));
            bar.AddChild(fill);
            var number = Word(text, 13, UiFont.Text, new Color("fff6e0"));
            number.HorizontalAlignment = HorizontalAlignment.Center;
            number.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            number.AddThemeColorOverride("font_outline_color", new Color("140a04"));
            number.AddThemeConstantOverride("outline_size", 5);
            bar.AddChild(number);
            bars.AddChild(bar);
        }

        var row = Box(false, 16);
        row.Alignment = BoxContainer.AlignmentMode.Center;
        column.AddChild(row);
        string[] items = ["Kupferspitzhacke", "Feuersteinbeil", "Fackel", "Eichenbretter", "Fladenbrot", "", "Langbogen", "", "Leinenverband"];
        int[] counts = [1, 1, 24, 36, 4, 0, 1, 0, 3];
        foreach (bool off in new[] { true, false })
        {
            var shelf = Styled(new PanelContainer(), "panel", UiTheme.Shelf(6));
            var slots = Box(false, 4);
            shelf.AddChild(slots);
            row.AddChild(shelf);
            for (int i = 0; i < (off ? 1 : 9); i++)
            {
                var slot = StyleSlot(54, !off && i == 2 ? UiTheme.SlotSelected : UiTheme.Slot, off ? (ushort)0 : ItemNamed(items[i]), off ? 1 : counts[i]);
                var key = Word(off ? "X" : (i + 1).ToString(), 11, UiFont.Text, new Color("d2bd95"));
                key.Position = new Vector2(6, 2);
                slot.AddChild(key);
                slots.AddChild(slot);
            }
        }
    }

    // ---------------- 5: alle Teile ----------------

    private static void StyleParts(Control root)
    {
        var center = new CenterContainer();
        Fill(root, center);
        var frame = Styled(new PanelContainer(), "panel", UiTheme.Frame(22));
        center.AddChild(frame);
        var column = Box(true, 14, UiTheme.TitlePlate("Teile und Zustände"));
        frame.AddChild(column);

        var buttons = Box(false, 12);
        foreach (var (text, state) in new[] { ("Gewöhnlich", Press.Normal), ("Überfahren", Press.Hover), ("Gedrückt", Press.Down), ("Gewählt", Press.Chosen), ("Gesperrt", Press.Off), ("Tastatur", Press.Normal) })
        {
            var b = Styled(new Button { Text = text, CustomMinimumSize = new Vector2(136, 42), Disabled = state == Press.Off, Name = text }, "normal", UiTheme.Button(state));
            if (state == Press.Chosen) b.AddThemeColorOverride("font_color", UiTheme.Burnt);
            if (text == "Tastatur")
            {
                var ring = Styled(new Panel { MouseFilter = Control.MouseFilterEnum.Ignore }, "panel", UiTheme.FocusRing);
                ring.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
                b.AddChild(ring);
            }
            buttons.AddChild(b);
        }
        column.AddChild(buttons);

        var slots = Box(false, 16);
        ushort item = ItemNamed("Truhe");
        foreach (var (text, style) in new[] { ("Feld", UiTheme.Slot), ("Maus", UiTheme.SlotHover), ("Ziehen", UiTheme.SlotDrag), ("Gewählt", UiTheme.SlotSelected), ("Fest", UiTheme.SlotPinned), ("Fehlt", UiTheme.SlotMissing), ("Leer", UiTheme.SlotEmpty) })
        {
            var name = Word(text, 13);
            name.HorizontalAlignment = HorizontalAlignment.Center;
            slots.AddChild(Box(true, 4, StyleSlot(52, style, text == "Leer" ? (ushort)0 : item), name));
        }
        var pit = Styled(new PanelContainer(), "panel", UiTheme.Pit(10));
        var grid = new GridContainer { Columns = 6 };
        grid.AddThemeConstantOverride("h_separation", 3);
        grid.AddThemeConstantOverride("v_separation", 3);
        foreach (var d in ItemCatalog.Listed.Skip(16).Take(12)) grid.AddChild(StyleSlot(40, UiTheme.Slot, d.Id));
        pit.AddChild(grid);
        slots.AddChild(pit);
        column.AddChild(slots);

        // Pergament mit einer Liste, die rollt
        var sheet = Styled(new PanelContainer { Theme = UiTheme.Paper, CustomMinimumSize = new Vector2(420, 210) }, "panel", UiTheme.Parchment(18));
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        var lines = Box(true, 4);
        lines.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        foreach (string text in new[] { "Lehm und Feuerstein", "Das erste Feuer", "Kupfer finden", "Der Schmelztiegel", "Einen Rennofen bauen", "Eisen schmieden", "Vorräte für den Winter", "Bienen halten", "Leder gerben", "Ein Haus decken" })
            lines.AddChild(Word(text, 16));
        scroll.AddChild(lines);
        sheet.AddChild(scroll);

        var side = Box(true, 12);
        side.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        side.AddChild(new LineEdit { PlaceholderText = "Suchen …", CustomMinimumSize = new Vector2(0, 34) });
        side.AddChild(new LineEdit { Name = "Edit", Text = "Tal am Fluss", CustomMinimumSize = new Vector2(0, 34) });
        side.AddChild(Box(false, 12, Word("Lautstärke: 60 %"), new HSlider { Name = "Slider", Value = 60, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter }));
        side.AddChild(Box(false, 18, Word("Ein"), new CheckButton { ButtonPressed = true }, Word("Aus"), new CheckButton(), Word("Fest"), new CheckButton { ButtonPressed = true, Disabled = true }));
        var choice = new OptionButton { Name = "Choice", CustomMinimumSize = new Vector2(0, 40) };
        foreach (string text in new[] { "Schatten: aus", "Schatten: niedrig", "Schatten: hoch" }) choice.AddItem(text);
        choice.Selected = 1;
        side.AddChild(choice);
        var tip = Styled(Word("Kupferspitzhacke\nHaltbarkeit 412 von 500", 14), "normal", UiTheme.Tooltip);
        tip.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
        side.AddChild(tip);
        column.AddChild(Box(false, 18, sheet, side));
    }

    /// <summary>Überfahren, Ziehen und Aufklappen wie ein Spieler, dabei die Bildzeiten messen.</summary>
    private async Task StyleMoves(Control root, string name)
    {
        Control Find(string what) => root.FindChild(what, true, false) as Control ?? throw new Exception($"{what} fehlt");
        var choice = (OptionButton)Find("Choice");
        choice.ShowPopup();
        await Seconds(0.3);
        Shot(name + "_liste");
        choice.GetPopup().Hide();
        ((LineEdit)Find("Edit")).GrabFocus();
        await Seconds(0.2);
        Shot(name + "_eingabe");

        var slider = (HSlider)Find("Slider");
        var watch = new Stopwatch();
        double worst = 0, total = 0;
        int frames = 0;
        var before = PaintedBox.Work;
        async Task Tick()
        {
            watch.Restart();
            await Frame();
            double ms = watch.Elapsed.TotalMilliseconds;
            (worst, total, frames) = (Math.Max(worst, ms), total + ms, frames + 1);
        }
        for (int round = 0; round < 3; round++)
            foreach (string b in new[] { "Gewöhnlich", "Überfahren", "Gedrückt", "Gewählt", "Tastatur" })
            {
                MapMouse(Find(b).GetGlobalRect().GetCenter());
                for (int k = 0; k < 4; k++) await Tick();
            }
        for (int v = 0; v <= 100; v += 2)
        {
            slider.Value = v;
            await Tick();
        }
        var after = PaintedBox.Work;
        if (name.EndsWith("1280")) await StyleStore(root, name);
        Note($"  {name}: Überfahren und Ziehen über {frames} Bilder, im Mittel {total / frames:0.0} ms, längstes {worst:0.0} ms, dabei {after.Painted - before.Painted} Flächen in {after.Milliseconds - before.Milliseconds:0.0} ms gemalt");
    }

    /// <summary>
    /// Ein Fenster in über hundert Größen: Der Speicher darf nicht über seine Grenze wachsen. Was die ganze Zeit zu sehen war, muss danach noch dastehen,
    /// und was solange versteckt war, muss beim Zeigen wieder so aussehen wie vorher.
    /// </summary>
    private async Task StyleStore(Control root, string name)
    {
        root.GetViewport().GuiReleaseFocus();
        MapMouse(new Vector2(2, 2));
        await Seconds(0.3);
        var hidden = (Control)root.FindChild("Edit", true, false);
        var frame = ((Control)root.FindChild("Gewählt", true, false)).GetGlobalRect().Merge(hidden.GetGlobalRect());
        var seen = new Rect2I((Vector2I)frame.Position, (Vector2I)frame.Size);
        byte[] Look() => GetViewport().GetTexture().GetImage().GetRegion(seen).GetData();
        var before = Look();
        int painted = PaintedBox.Work.Painted, most = 0;
        hidden.Visible = false;
        // hinter allem anderen, damit das Bild gleich bleibt
        var panel = Styled(new Panel { ZIndex = -1, Position = new Vector2(20, 20), MouseFilter = Control.MouseFilterEnum.Ignore }, "panel", UiTheme.Frame(0));
        root.AddChild(panel);
        root.MoveChild(panel, 0);
        for (int k = 0; k < 110; k++)
        {
            panel.Size = new Vector2(1000 + 2 * k, 640);
            await Frame();
            most = Math.Max(most, PaintedBox.Work.Bytes);
        }
        panel.QueueFree();
        hidden.Visible = true;
        await Seconds(0.2);
        bool same = before.AsSpan().SequenceEqual(Look());
        Note($"  {name}: {PaintedBox.Work.Painted - painted} Größen eines Fensters gemalt, höchstens {most / 1048576.0:0.0} MB im Speicher (Grenze {PaintedBox.Most >> 20} MB), danach {PaintedBox.Work.Count} Bilder; Bild unverändert: {same}");
        if (most > PaintedBox.Most + (2 << 20)) Fail("Der Bildspeicher wächst über seine Grenze");
        if (!same) Fail("Nach dem Aufräumen des Speichers sieht die Seite anders aus");
    }

    // ---------------- Zeiten ----------------

    /// <summary>Wie lange eine Fläche braucht: malen und als Textur anlegen, Mittel und längster Lauf aus zehn, der erste zählt nicht mit.</summary>
    private void PaintTimes()
    {
        void Measure(string what, int w, int h, double most, bool fine, PaintedBox.Painter paint)
        {
            var times = new List<double>();
            for (uint k = 0; k <= 10; k++)
            {
                long start = Stopwatch.GetTimestamp();
                PaintedBox.Texture(paint(w / 2, h / 2, k), fine).Dispose();
                if (k > 0) times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            }
            Note($"  Malen {what} {w} × {h}: im Mittel {times.Average():0.00} ms, längstens {times.Max():0.00} ms (Ziel unter {most:0} ms)");
            if (times.Average() > most) Fail($"{what} braucht zu lange");
        }
        Measure("Fenster", 1200, 800, 15, false, Shells.Window);
        Measure("Pergament", 1100, 600, 15, false, (w, h, seed) => Papers.Parchment(w, h, false, seed));
        Measure("Überschrift", 1100, 46, 3, false, Shells.Title);
        Measure("Knopf", 200, 42, 1, true, (w, h, seed) => Carvings.Button(w, h, Press.Normal, seed));
        Measure("Feld", 52, 52, 1, true, (w, h, seed) => Carvings.Slot(w, h, Hold.Plain, seed));
    }
}
