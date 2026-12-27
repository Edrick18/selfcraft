using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Language;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Ein Buch oder Pergament lesen und beschreiben, wie in Vintage Story: oben der Titel, darunter eine Seite, unten blättern. Beim Schreiben
/// Abbrechen, Signieren (mit Nachfrage: danach ändert sich nichts mehr) und Speichern, beim Lesen Abschreiben. Escape schließt ohne zu speichern.
/// </summary>
public partial class BookWindow : CanvasLayer
{
    private const int PageWidth = 460;

    private readonly GameClient _client;
    private Control _root = null!;
    private Label _heading = null!, _number = null!, _shownTitle = null!, _signedBy = null!, _copiedBy = null!;
    private LineEdit _title = null!;
    private TextEdit _page = null!;
    private Button _back = null!, _next = null!;
    private HBoxContainer _writing = null!, _reading = null!, _asking = null!;
    private BookViewMsg? _view;
    private readonly List<string> _pages = [];
    private int _at;
    private string _kept = ""; // die letzte Seite, die noch in die Grenzen passte
    private bool _setting;

    public BookWindow(GameClient client)
    {
        _client = client;
        Layer = 6;
    }

    public bool IsOpen => _root.Visible;

    /// <summary>Das Lexikon liegt darüber: Solange hört dieses Fenster auf keine Taste.</summary>
    public bool Covered { get; set; }

    public event Action<BookSaveMsg>? Saved;
    public event Action<BookCopyMsg>? Copied;
    public event Action? Turned;
    public event Action? Closed;

    /// <summary>Für den Probelauf.</summary>
    public BookViewMsg? View => _view;
    public (LineEdit Title, TextEdit Page, Button Next) PartsForTest => (_title, _page, _next);
    public int Page => _at;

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
        box.AddThemeConstantOverride("separation", 6);
        frame.AddChild(box);

        var plate = new PanelContainer();
        plate.AddThemeStyleboxOverride("panel", UiTheme.Board(8));
        _heading = new Label { HorizontalAlignment = HorizontalAlignment.Center, CustomMinimumSize = new Vector2(0, 30) };
        UiTheme.Burn(_heading, 23);
        plate.AddChild(_heading);
        box.AddChild(plate);

        var sheet = new PanelContainer { Theme = UiTheme.Paper };
        sheet.AddThemeStyleboxOverride("panel", UiTheme.Parchment(18));
        box.AddChild(sheet);
        var paper = new VBoxContainer();
        paper.AddThemeConstantOverride("separation", 6);
        sheet.AddChild(paper);

        _title = new LineEdit
        {
            MaxLength = WritingText.TitleMax, PlaceholderText = "Titel", Alignment = HorizontalAlignment.Center,
            CustomMinimumSize = new Vector2(PageWidth, 0), CaretBlink = true, ContextMenuEnabled = false,
        };
        Ink(_title, 19);
        paper.AddChild(_title);
        paper.AddChild(_shownTitle = Speech.Own(new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center, CustomMinimumSize = new Vector2(PageWidth, 0),
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        }));
        _shownTitle.AddThemeFontOverride("font", UiFont.Heading);
        _shownTitle.AddThemeFontSizeOverride("font_size", 19);

        var line = new PanelContainer { CustomMinimumSize = new Vector2(0, 4) };
        line.AddThemeStyleboxOverride("panel", UiTheme.PenLine);
        paper.AddChild(line);

        _page = new TextEdit
        {
            CustomMinimumSize = new Vector2(PageWidth, 0), WrapMode = TextEdit.LineWrappingMode.Boundary,
            CaretBlink = true, ContextMenuEnabled = false, TabInputMode = false,
        };
        foreach (string state in (string[])["normal", "focus", "read_only"]) _page.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
        _page.AddThemeFontOverride("font", UiFont.Text);
        _page.AddThemeFontSizeOverride("font_size", 14);
        _page.AddThemeConstantOverride("line_spacing", 0);
        _page.AddThemeColorOverride("font_color", UiTheme.Ink);
        _page.AddThemeColorOverride("font_readonly_color", UiTheme.Ink);
        _page.AddThemeColorOverride("caret_color", new Color("7a2c12"));
        _page.AddThemeColorOverride("selection_color", new Color("b0793a", 0.6f));
        _page.TextChanged += PageTyped;
        paper.AddChild(_page);
        // So hoch wie die Zeilen einer Seite: Was man schreibt, ist immer ganz zu sehen
        _page.CustomMinimumSize = new Vector2(PageWidth, WritingText.PageLines * _page.GetLineHeight());

        _signedBy = Speech.Own(new Label { HorizontalAlignment = HorizontalAlignment.Right });
        _copiedBy = Speech.Own(new Label { HorizontalAlignment = HorizontalAlignment.Right });
        foreach (var l in (Label[])[_signedBy, _copiedBy])
        {
            l.AddThemeFontSizeOverride("font_size", 14);
            l.AddThemeColorOverride("font_color", UiTheme.InkSoft);
            paper.AddChild(l);
        }

        var turning = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        turning.AddThemeConstantOverride("separation", 10);
        box.AddChild(turning);
        _back = Small(turning, "◀", () => Turn(-1));
        turning.AddChild(_number = new Label { HorizontalAlignment = HorizontalAlignment.Center, CustomMinimumSize = new Vector2(120, 0) });
        _next = Small(turning, "▶", () => Turn(1));

        _writing = Row(box);
        Small(_writing, "Abbrechen", RequestClose);
        Small(_writing, "Signieren", () => Ask(true));
        Small(_writing, "Speichern", () => Finish(sign: false));

        _asking = Row(box);
        _asking.AddChild(new Label { Text = "Nach dem Signieren lässt sich nichts mehr ändern." });
        Small(_asking, "Doch nicht", () => Ask(false));
        Small(_asking, "Signieren", () => Finish(sign: true));

        _reading = Row(box);
        Small(_reading, "Abschreiben", Copy);
        Small(_reading, "Fertig", RequestClose);
    }

    private static HBoxContainer Row(VBoxContainer box)
    {
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
        row.AddThemeConstantOverride("separation", 8);
        box.AddChild(row);
        return row;
    }

    private static Button Small(HBoxContainer row, string text, Action pressed)
    {
        var b = new Button { Text = text, FocusMode = Control.FocusModeEnum.None };
        b.Pressed += pressed;
        row.AddChild(b);
        return b;
    }

    private static void Ink(LineEdit line, int size)
    {
        foreach (string state in (string[])["normal", "focus", "read_only"]) line.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
        line.AddThemeFontOverride("font", UiFont.Heading);
        line.AddThemeFontSizeOverride("font_size", size);
        line.AddThemeColorOverride("font_color", UiTheme.Ink);
        line.AddThemeColorOverride("font_placeholder_color", new Color(UiTheme.InkSoft, 0.6f));
        line.AddThemeColorOverride("caret_color", new Color("7a2c12"));
        line.AddThemeColorOverride("selection_color", new Color("b0793a", 0.6f));
    }

    public void Open(BookViewMsg view)
    {
        _view = view;
        _pages.Clear();
        _pages.AddRange(view.Pages);
        if (_pages.Count == 0) _pages.Add("");
        _at = 0;
        _heading.Text = ItemRegistry.Get(view.Item).Name;
        _title.Text = view.Title;
        _shownTitle.Text = view.Title;
        _title.Visible = view.Editable;
        _shownTitle.Visible = !view.Editable && view.Title.Length > 0;
        _signedBy.Visible = view.Author.Length > 0;
        _signedBy.Text = view.Author.Length > 0 ? Lang.Say($"Geschrieben von {view.Author}") : "";
        _copiedBy.Visible = view.Transcriber.Length > 0;
        _copiedBy.Text = view.Transcriber.Length > 0 ? Lang.Say($"Abgeschrieben von {view.Transcriber}") : "";
        _page.Editable = view.Editable;
        _writing.Visible = view.Editable;
        _asking.Visible = false;
        _reading.Visible = !view.Editable;
        _root.Visible = true;
        Show(0);
        if (view.Editable) _page.GrabFocus();
    }

    private void Show(int at)
    {
        _at = at;
        SetPage(_pages[at]);
        _number.Text = $"Seite {at + 1} / {_pages.Count}";
        _back.Disabled = at == 0;
        _next.Disabled = !CanTurnOn();
    }

    /// <summary>Weiter geht es auf eine vorhandene Seite oder, beim Schreiben, auf eine neue, solange die letzte nicht leer ist.</summary>
    private bool CanTurnOn() => _at + 1 < _pages.Count || _view is { Editable: true } v && _pages.Count < v.MaxPages && _page.Text.Length > 0;

    private void Turn(int step)
    {
        if (_view is null) return;
        Keep();
        int to = _at + step;
        if (to < 0 || step > 0 && !CanTurnOn()) return;
        if (to >= _pages.Count) _pages.Add("");
        Show(to);
        Turned?.Invoke();
        if (_view.Editable) _page.GrabFocus();
    }

    private void Keep()
    {
        if (_view is { Editable: true }) _pages[_at] = _page.Text;
    }

    private void SetPage(string text)
    {
        _setting = true;
        _page.Text = text;
        _kept = text;
        _setting = false;
    }

    /// <summary>Was über eine Seite oder das ganze Buch hinausginge, wird gar nicht erst geschrieben.</summary>
    private void PageTyped()
    {
        if (_setting) return;
        string now = _page.Text;
        // Auch am Rand umbrochene Zeilen zählen. Kürzen geht immer, auch bei einer Seite, die schon zu lang ankam
        bool below = now.Length > _kept.Length && _page.GetTotalVisibleLineCount() > WritingText.PageLines;
        if (below || now.Count(c => c == '\n') >= WritingText.PageLines || WritingText.Runes(now) > WritingText.PageRunes || TooMuchForBook(now))
        {
            int line = _page.GetCaretLine(), column = _page.GetCaretColumn();
            SetPage(_kept);
            _page.SetCaretLine(System.Math.Min(line, _page.GetLineCount() - 1));
            _page.SetCaretColumn(column);
        }
        else _kept = now;
        _next.Disabled = !CanTurnOn();
    }

    private bool TooMuchForBook(string now)
    {
        var others = _pages.Where((_, i) => i != _at).ToList();
        return others.Sum(WritingText.Runes) + WritingText.Runes(now) > WritingText.BookRunes
            || others.Sum(Encoding.UTF8.GetByteCount) + Encoding.UTF8.GetByteCount(now) > WritingText.BookBytes;
    }

    private void Ask(bool sign)
    {
        _asking.Visible = sign;
        _writing.Visible = !sign;
    }

    private void Finish(bool sign)
    {
        if (_view is not { Editable: true } view) return;
        Keep();
        var pages = WritingText.Pages(_pages, view.MaxPages);
        Saved?.Invoke(new BookSaveMsg(view.Id, view.Item, WritingText.Line(_title.Text, WritingText.TitleMax), pages, sign));
        RequestClose();
    }

    private void Copy()
    {
        if (_view is { } view && view.Id != 0) Copied?.Invoke(new BookCopyMsg(view.Id, (byte)_at));
    }

    public void RequestClose()
    {
        if (!IsOpen) return;
        Close();
        Closed?.Invoke();
    }

    public void Close()
    {
        _root.Visible = false;
        _title.ReleaseFocus();
        _page.ReleaseFocus();
    }

    public override void _Process(double delta)
    {
        // Liegt inzwischen etwas anderes in der Hand (weggeworfen, verbraucht), geht das Fenster zu
        if (IsOpen && _view is { } v && _client.Inventory.SelectedStack.Id != v.Item) RequestClose();
    }

    public override void _Input(InputEvent e)
    {
        if (!MouseCapture.Accepts(e) || !IsOpen || Covered || e is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (key.PhysicalKeycode != Key.Escape) return;
        if (_asking.Visible) Ask(false);
        else RequestClose();
        GetViewport().SetInputAsHandled();
    }
}
