using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Language;
using Selfcraft.Core.Painting;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Das Lexikon (Taste H, Knopf „Lexikon“ im Pausenmenü, „?“ in Fenstern): links Suche, Kategorien und Titel, rechts die Seite auf
/// Pergament. Ein Klick auf einen Gegenstand oder „Siehe auch“ wechselt die Seite, „Zurück“ geht den Weg zurück. Es liegt über den
/// anderen Fenstern; was darunter offen ist, bleibt offen. Esc nimmt es selbst an, H kommt über die Spielsitzung (im Suchfeld ist H
/// nur ein Buchstabe).
/// </summary>
public partial class LexiconScreen : CanvasLayer
{
    private const int MaxWidth = 1240, MaxHeight = 840, ListWidth = 350; // in die Liste passt der längste Titel, auf die Seite passen drei Rezeptkarten nebeneinander
    private const int Edge = 16, Gap = 14, Leaf = 18, Right = 10; // Fensterrand, zwischen Liste und Seite, Rand des Blatts, Abstand zum Rollbalken

    /// <summary>Breiter läuft kein Text: Längere Zeilen liest niemand gern.</summary>
    private const float LineWidth = 740;

    private readonly RecipeCards _cards;
    private readonly HashSet<string> _folded = [Lexicon.Things]; // eingeklappt: die vielen Gegenstände
    private readonly Stack<(string Id, int Scroll)> _history = new();

    private Control _root = null!;
    private PanelContainer _frame = null!;
    private Button _back = null!;
    private VBoxContainer _listColumn = null!, _body = null!;
    private LexiconList _list = null!;
    private LineEdit _search = null!;
    private ScrollContainer _listScroll = null!, _pageScroll = null!;
    private Control? _firstCard;
    private string? _current, _firstFound;
    private int _scrollTo, _scrollFrames, _revealFrames;
    private float _width; // so breit ist eine Seite
    private IEnumerator<float>? _rest; // was von der Seite noch fehlt
    private LexiconPage? _page; // die gezeigte
    private (WorldSettings Rules, ShroomLore Shrooms, int Tongue, int Keys)? _written, _rendered; // für diese Regeln, dieses Wissen über Pilze, diese Sprache und diese Tasten sind die Seiten geschrieben, und so steht die offene da

    public LexiconScreen()
    {
        Layer = 11; // über Inventar (5), Vorlagenwahl (6) und Pausenmenü (10)
        _cards = new RecipeCards((cell, id) => cell.TooltipText = ItemRegistry.Exists(id) ? ItemRegistry.Get(id).Name : "", (id, _) => GoToItem(id));
    }

    /// <summary>Angeheftete Rezepte (<see cref="Hud.Pins"/>).</summary>
    public Core.Client.RecipePins? Pins { set => _cards.Pins = value; }

    /// <summary>Esc oder „Schließen“: die Spielsitzung schließt und fängt die Maus wieder ein.</summary>
    public event Action? CloseRequested;

    public bool IsOpen => _root.Visible;

    /// <summary>Kennung der gezeigten (beim Schließen: zuletzt gelesenen) Seite.</summary>
    public string? PageId => _current;

    public override void _Ready()
    {
        _root = new Control { Visible = false, Theme = UiTheme.Window };
        _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);
        var dim = new ColorRect { Color = new Color(0.03f, 0.02f, 0.01f, 0.55f), MouseFilter = Control.MouseFilterEnum.Ignore };
        dim.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(dim);
        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(center);
        _frame = new PanelContainer();
        _frame.AddThemeStyleboxOverride("panel", UiTheme.Frame(Edge));
        center.AddChild(_frame);

        var window = new VBoxContainer();
        window.AddThemeConstantOverride("separation", 10);
        _frame.AddChild(window);
        BuildTitleBar(window);
        var columns = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation", Gap);
        window.AddChild(columns);
        BuildList(columns);
        BuildPage(columns);
    }

    private void BuildTitleBar(Control parent)
    {
        var plate = new PanelContainer();
        plate.AddThemeStyleboxOverride("panel", UiTheme.Board(8));
        parent.AddChild(plate);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        plate.AddChild(row);
        row.AddChild(new Control { CustomMinimumSize = new Vector2(12, 0) }); // Platz neben den Eisenbändern
        _back = new Button { Text = "Zurück", Icon = PaintedBox.Texture(Inks.Wedge(2, Stuff.Paper, 10)), Disabled = true, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(110, 30) };
        _back.Pressed += () => Later(Back);
        row.AddChild(_back);
        var title = new Label
        {
            Text = "Lexikon", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        UiTheme.Burn(title, 23);
        row.AddChild(title);
        var close = new Button { Text = "Schließen", FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(110, 30) };
        close.Pressed += () => CloseRequested?.Invoke();
        row.AddChild(close);
        row.AddChild(new Control { CustomMinimumSize = new Vector2(12, 0) });
    }

    private void BuildList(Control parent)
    {
        _listColumn = new VBoxContainer();
        _listColumn.AddThemeConstantOverride("separation", 8);
        parent.AddChild(_listColumn);
        _search = new LineEdit { PlaceholderText = "Suchen …", ClearButtonEnabled = true, CustomMinimumSize = new Vector2(0, 34) };
        _search.TextChanged += _ => { FillList(); _listScroll.ScrollVertical = 0; };
        _search.TextSubmitted += _ =>
        {
            _search.ReleaseFocus();
            if (_firstFound is not null) ShowPage(_firstFound);
        };
        _listColumn.AddChild(_search);
        _listScroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        _listColumn.AddChild(_listScroll);
        _list = new LexiconList { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _list.PageChosen += id => Later(() => ShowPage(id));
        _list.CategoryChosen += category => Later(() =>
        {
            if (!_folded.Remove(category)) _folded.Add(category);
            FillList();
        });
        _listScroll.AddChild(_list);
        _listColumn.AddChild(new Control { CustomMinimumSize = new Vector2(0, 4) }); // die Liste endet auf dem Brett, nicht auf dem Rahmen
    }

    private void BuildPage(Control parent)
    {
        var sheet = new PanelContainer { Theme = UiTheme.Paper, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        sheet.AddThemeStyleboxOverride("panel", UiTheme.Parchment(Leaf));
        parent.AddChild(sheet);
        // der Platz des Rollbalkens bleibt auch auf kurzen Seiten frei, damit jede Seite gleich breit ist
        _pageScroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, VerticalScrollMode = ScrollContainer.ScrollMode.Reserve };
        sheet.AddChild(_pageScroll);
        var margin = new MarginContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        margin.AddThemeConstantOverride("margin_right", Right);
        _pageScroll.AddChild(margin);
        _body = new VBoxContainer();
        _body.AddThemeConstantOverride("separation", 10);
        margin.AddChild(_body);
    }

    // ---------------- Öffnen, Blättern ----------------

    /// <summary>Öffnen auf dieser Seite; ohne Angabe (oder ohne solche Seite) die zuletzt gelesene, beim ersten Mal die Startseite.</summary>
    public void Open(string? pageId = null)
    {
        _root.Visible = true;
        GetViewport().GuiReleaseFocus(); // etwa die Suche im Inventar darunter
        _search.Text = "";
        FillList();
        Fit();
        string? id = pageId is not null && Lexicon.Find(pageId) is not null ? pageId
            : _current ?? Lexicon.Guides.FirstOrDefault()?.Id ?? Lexicon.Pages.FirstOrDefault()?.Id;
        if (id is not null) ShowPage(id);
        _revealFrames = 3;
    }

    public void Close()
    {
        _search.ReleaseFocus();
        _root.Visible = false;
    }

    /// <summary>Zu einer Seite blättern; die bisherige merkt sich „Zurück“. Unbekannte Kennungen tun nichts.</summary>
    public void ShowPage(string id)
    {
        if (id == _current && IsNow(_rendered) || Lexicon.Find(id) is not { } page) return;
        if (_current is not null && id != _current) _history.Push((_current, _pageScroll.ScrollVertical));
        Render(page, 0);
    }

    public void Back()
    {
        while (_history.TryPop(out var last))
            if (Lexicon.Find(last.Id) is { } page) { Render(page, last.Scroll); return; }
    }

    /// <summary>Klick auf einen Gegenstand: auf seine Seite, und hat er keine, dorthin, wohin die Hilfe führt.</summary>
    private void GoToItem(ushort id)
    {
        string own = Lexicon.ItemPageId(id);
        ShowPage(Lexicon.Find(own) is not null ? own : Lexicon.HelpFor(id));
    }

    /// <summary>Erst nach dem Klick umbauen: Das angeklickte Stück wird dabei entfernt.</summary>
    private static void Later(Action action) => Callable.From(action).CallDeferred();

    // ---------------- Liste links ----------------

    private void FillList()
    {
        string text = _search.Text.Trim();
        var pages = text.Length == 0 ? Lexicon.Pages : Lexicon.Search(text);
        _firstFound = text.Length == 0 ? null : pages.FirstOrDefault()?.Id;
        var groups = pages.ToLookup(p => p.Category);
        var rows = new List<LexiconList.Row>();
        foreach (string category in Lexicon.Categories)
        {
            if (!groups.Contains(category)) continue;
            bool open = text.Length > 0 || !_folded.Contains(category);
            rows.Add(new(category, null, open));
            if (!open) continue;
            IEnumerable<LexiconPage> inside = groups[category];
            // Gegenstände nach dem Alphabet; Artikel und Suchtreffer in ihrer Reihenfolge
            if (text.Length == 0 && category == Lexicon.Things) inside = inside.OrderBy(p => Lang.Say(p.Title), StringComparer.CurrentCultureIgnoreCase);
            rows.AddRange(inside.Select(p => new LexiconList.Row(p.Title, p.Id, false)));
        }
        _list.Fill(rows);
    }

    // ---------------- Seite rechts ----------------

    private void Render(LexiconPage page, int scroll)
    {
        _list.Current = _current = page.Id;
        _page = page;
        _rendered = (Lexicon.Rules, ShroomLore.Shown, Lang.Version, KeyTexts.Version);
        _rest?.Dispose();
        foreach (var child in _body.GetChildren()) { _body.RemoveChild(child); child.QueueFree(); }
        _firstCard = null;
        CardsShown = 0;
        _rest = Pieces(page);
        // Was man zuerst sieht, steht sofort da. Der Rest langer Artikel folgt in den nächsten Bildern, sonst stockt das Umblättern; wer weiter unten weiterliest, braucht gleich alles.
        for (float high = 0, seen = scroll > 0 ? float.MaxValue : _frame.CustomMinimumSize.Y; high < seen && Next();) high += _rest!.Current;
        _back.Disabled = _history.Count == 0;
        _pageScroll.ScrollVertical = 0;
        _scrollTo = scroll;
        _scrollFrames = scroll > 0 ? 4 : 0; // die Höhen stehen erst ein paar Bilder nach dem Aufbau fest
        _revealFrames = 2;
    }

    /// <summary>Das nächste Stück der Seite anlegen; falsch, wenn sie vollständig ist.</summary>
    private bool Next()
    {
        if (_rest is null) return false;
        if (_rest.MoveNext()) return true;
        _rest = null;
        return false;
    }

    /// <summary>Baut die Seite Stück für Stück auf und nennt nach jedem, um wie viel sie etwa länger geworden ist.</summary>
    private IEnumerator<float> Pieces(LexiconPage page)
    {
        _body.AddChild(TitleRow(page));
        var line = new Panel { CustomMinimumSize = new Vector2(0, 6), MouseFilter = Control.MouseFilterEnum.Ignore };
        line.AddThemeStyleboxOverride("panel", UiTheme.PenLine);
        _body.AddChild(line);
        yield return 60;
        PartKind? before = null;
        foreach (var part in page.Parts)
        {
            // Eine eigene Überschrift nur, wenn die Seite dort keine hat
            bool headed = before == PartKind.Heading || before == part.Kind;
            before = part.Kind;
            if (part.Kind is PartKind.Recipes or PartKind.Uses)
            {
                foreach (float high in Cards(headed ? null : part.Kind == PartKind.Uses ? "Verwendet für" : "Herstellung", part.Ids, part.Kind == PartKind.Uses)) yield return high;
                continue;
            }
            int from = _body.GetChildCount();
            AddPart(part, headed);
            float added = 0;
            for (int i = from; i < _body.GetChildCount(); i++) added += _body.GetChild<Control>(i).GetCombinedMinimumSize().Y + 10;
            yield return added;
        }
    }

    private Control TitleRow(LexiconPage page)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        float width = _width;
        if (page.Id.StartsWith("item:", StringComparison.Ordinal) && ushort.TryParse(page.Id.AsSpan(5), out ushort item) && BlockMaterials.Icon(item) is { } icon)
        {
            row.AddChild(new TextureRect
            {
                Texture = icon,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                TextureFilter = BlockMaterials.IconFilter(icon),
                CustomMinimumSize = new Vector2(40, 40),
            });
            width -= 50;
        }
        var title = Paragraph(page.Title, width, 26, UiFont.Heading);
        title.VerticalAlignment = VerticalAlignment.Center;
        row.AddChild(title);
        return row;
    }

    private void AddPart(LexiconPart part, bool headed)
    {
        switch (part.Kind)
        {
            case PartKind.Heading:
                foreach (string line in part.Lines) _body.AddChild(Heading(line));
                break;
            case PartKind.Text:
                foreach (string line in part.Lines) _body.AddChild(Paragraph(line, TextWidth));
                break;
            case PartKind.List:
                _body.AddChild(Bullets(part.Lines));
                break;
            case PartKind.Table:
                if (part.Lines.Count > 0) _body.AddChild(Table(part.Lines));
                break;
            case PartKind.Items:
                var items = Flow();
                foreach (ushort id in part.Ids.Where(ItemRegistry.Exists)) items.AddChild(ItemEntry(id));
                _body.AddChild(items);
                break;
            case PartKind.See:
                var pages = part.Lines.Select(Lexicon.Find).OfType<LexiconPage>().ToList();
                if (pages.Count == 0) break;
                if (!headed) _body.AddChild(Heading("Siehe auch"));
                var links = Flow();
                foreach (var page in pages) links.AddChild(Link(page));
                _body.AddChild(links);
                break;
        }
    }

    /// <summary>Die Rezeptkarten zu diesen Gegenständen (wie sie entstehen oder wofür man sie braucht), nebeneinander umbrochen.</summary>
    private IEnumerable<float> Cards(string? heading, IReadOnlyList<ushort> ids, bool uses)
    {
        var grid = ids.SelectMany(id => uses ? ItemCatalog.RecipesUsing(id) : ItemCatalog.RecipesFor(id)).Distinct().ToList();
        var made = ids.SelectMany(id => uses ? ItemCatalog.ProcessesUsing(id) : ItemCatalog.ProcessesFor(id)).Distinct().ToList();
        if (grid.Count + made.Count == 0) yield break;
        if (heading is not null) _body.AddChild(Heading(heading));
        var flow = Flow();
        _body.AddChild(flow);
        _firstCard ??= flow;
        const float row = 190; // eine Karte ist etwa so hoch, zwei bis drei passen nebeneinander
        foreach (var r in grid)
        {
            flow.AddChild(_cards.Crafting(r, null, uses ? $"Im Raster: {ItemRegistry.Get(r.Output.Id).Name}" : "Herstellen im Raster").Frame);
            CardsShown++;
            yield return row / 3;
        }
        foreach (var p in made)
        {
            flow.AddChild(_cards.Process(p, null));
            CardsShown++;
            yield return row / 3;
        }
    }

    private Control ItemEntry(ushort id)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        row.AddChild(_cards.ItemCell(id, 1, false));
        var name = new Label
        {
            Text = ItemRegistry.Get(id).Name, VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Stop, MouseDefaultCursorShape = Control.CursorShape.PointingHand,
        };
        name.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
            name.AcceptEvent();
            Later(() => GoToItem(id));
        };
        row.AddChild(name);
        return row;
    }

    private Button Link(LexiconPage page)
    {
        var b = new Button { Text = page.Title, FocusMode = Control.FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 32) };
        string id = page.Id;
        b.Pressed += () => Later(() => ShowPage(id));
        return b;
    }

    private static HFlowContainer Flow()
    {
        var flow = new HFlowContainer();
        flow.AddThemeConstantOverride("h_separation", 12);
        flow.AddThemeConstantOverride("v_separation", 10);
        return flow;
    }

    /// <summary>Breite von Absätzen und Listen.</summary>
    private float TextWidth => Math.Min(_width, LineWidth);

    /// <summary>
    /// Umbrochener Text mit fester Breite: Ohne sie legt Godot ihn erst Buchstabe für Buchstabe untereinander und rückt dann alles noch einmal zurecht.
    /// </summary>
    private Label Paragraph(string text, float width, int size = 16, Font? font = null) => Laid(Said(text), width, size, font);

    private string Said(string text) => _page is { } page ? Lexicon.Say(page, text) : Lang.Say(text);

    /// <summary>Wie <see cref="Paragraph"/>, für Text, der schon in der gezeigten Sprache dasteht (die Zellen einer Tabelle: übersetzt wird die ganze Zeile).</summary>
    private static Label Laid(string said, float width, int size, Font? font)
    {
        var l = new Label
        {
            AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled, Text = said, // in dieser Reihenfolge, sonst schlägt Godot den fertigen Text noch einmal nach
            AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin,
            CustomMinimumSize = new Vector2(width, 0), Size = new Vector2(width, 0),
        };
        if (font is not null) l.AddThemeFontOverride("font", font);
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeConstantOverride("line_spacing", 4);
        return l;
    }

    private Label Heading(string text)
    {
        var l = Paragraph(text, _width, 19, UiFont.Heading);
        l.AddThemeColorOverride("font_color", UiTheme.InkSoft);
        return l;
    }

    private Control Bullets(IReadOnlyList<string> lines)
    {
        const int indent = 16;
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 5);
        foreach (string line in lines)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 0);
            var dot = new Label { Text = "•", CustomMinimumSize = new Vector2(indent, 0), SizeFlagsVertical = Control.SizeFlags.ShrinkBegin };
            dot.AddThemeFontSizeOverride("font_size", 16);
            row.AddChild(dot);
            row.AddChild(Paragraph(line, TextWidth - indent));
            box.AddChild(row);
        }
        return box;
    }

    /// <summary>Tabelle: Spalten mit '|', die erste Zeile ist der Kopf; die Spalten teilen sich die Breite nach ihrem längsten Eintrag, keine wird schmaler als ihr längstes Wort.</summary>
    private Control Table(IReadOnlyList<string> rows)
    {
        const int apart = 12;
        var cells = rows.Select(r => Said(r).Replace(" %", "\u00a0%").Replace(" °", "\u00a0°").Split('|') // Zahl und Einheit bleiben beisammen
            .Select((c, i) => i > 0 && Lang.Current == GameLanguage.English ? Phrasebook.English.Column(c.Trim()) : c.Trim()).ToArray()).ToList();
        int columns = cells.Max(r => r.Length);
        var weight = Enumerable.Range(0, columns)
            .Select(i => (float)Math.Clamp(cells.Max(r => i < r.Length ? r[i].Length : 0) + 3, 8, 24)).ToArray(); // +3: der Abstand zwischen den Spalten frisst schmale Spalten sonst auf (Kopf „Dauer“ brach um); lange Texte dürfen ruhig umbrechen
        float room = _width - UiTheme.TableHead.GetMinimumSize().X - apart * (columns - 1);
        var widths = Shares(weight, cells, columns, room);
        var table = new VBoxContainer();
        table.AddThemeConstantOverride("separation", 0);
        for (int row = 0; row < cells.Count; row++)
        {
            var band = new PanelContainer();
            band.AddThemeStyleboxOverride("panel", row == 0 ? UiTheme.TableHead : row % 2 == 0 ? UiTheme.TableDark : UiTheme.TableLight);
            var line = new HBoxContainer();
            line.AddThemeConstantOverride("separation", apart);
            for (int i = 0; i < columns; i++)
                line.AddChild(Laid(i < cells[row].Length ? cells[row][i] : "", widths[i], TableSize, row == 0 ? UiFont.Heading : null));
            band.AddChild(line);
            table.AddChild(band);
        }
        return table;
    }

    private const int TableSize = 15;

    /// <summary>Breite je Spalte: nach Gewicht, aber jedes Wort bleibt ganz, solange alle zusammen Platz haben. Was dafür fehlt, geben die anderen ab.</summary>
    private float[] Shares(float[] weight, List<string[]> cells, int columns, float room)
    {
        var plain = _body.GetThemeDefaultFont();
        var least = Enumerable.Range(0, columns).Select(i => cells.SelectMany((r, row) => i < r.Length ? r[i].Split(' ').Select(w => Wide(row == 0 ? UiFont.Heading : plain, w)) : []).DefaultIfEmpty(0).Max()).ToArray();
        var narrow = new bool[columns];
        if (least.Sum() <= room)
            for (bool again = true; again;)
            {
                again = false;
                float left = room - Enumerable.Range(0, columns).Where(i => narrow[i]).Sum(i => least[i]), all = Enumerable.Range(0, columns).Where(i => !narrow[i]).Sum(i => weight[i]);
                for (int i = 0; i < columns; i++)
                    if (!narrow[i] && left * weight[i] / all < least[i]) narrow[i] = again = true;
            }
        float rest = room - Enumerable.Range(0, columns).Where(i => narrow[i]).Sum(i => least[i]), others = Enumerable.Range(0, columns).Where(i => !narrow[i]).Sum(i => weight[i]);
        return [.. Enumerable.Range(0, columns).Select(i => MathF.Floor(narrow[i] ? least[i] : rest * weight[i] / others))];

        static float Wide(Font font, string word) => MathF.Ceiling(font.GetStringSize(word, HorizontalAlignment.Left, -1, TableSize).X) + 2;
    }

    // ---------------- Laufend ----------------

    /// <summary>So groß wie Platz ist (höchstens MaxWidth × MaxHeight); reicht er selbst dafür nicht, wird kleiner gezeichnet.</summary>
    private void Fit()
    {
        var view = _root.GetViewportRect().Size;
        _frame.CustomMinimumSize = new Vector2(Math.Min(MaxWidth, view.X - 32), Math.Min(MaxHeight, view.Y - 32));
        float list = MathF.Floor(Math.Min(ListWidth, view.X * 0.3f));
        _listColumn.CustomMinimumSize = new Vector2(list, 0);
        float width = MathF.Floor(_frame.CustomMinimumSize.X - 2 * Edge - list - Gap - 2 * Leaf - Right - _pageScroll.GetVScrollBar().GetCombinedMinimumSize().X);
        if (width != _width)
        {
            _width = width;
            // die Texte stehen auf fester Breite, also die offene Seite neu setzen
            if (_body.GetChildCount() > 0 && _current is not null && Lexicon.Find(_current) is { } page) Render(page, _pageScroll.ScrollVertical);
        }
        var need = _frame.GetCombinedMinimumSize();
        float scale = Math.Min(1f, Math.Min(view.X / need.X, view.Y / need.Y));
        _frame.PivotOffset = _frame.Size / 2;
        _frame.Scale = new Vector2(scale, scale);
    }

    private static bool IsNow((WorldSettings Rules, ShroomLore Shrooms, int Tongue, int Keys)? state) =>
        state is { } s && ReferenceEquals(s.Rules, Lexicon.Rules) && ReferenceEquals(s.Shrooms, ShroomLore.Shown) && s.Tongue == Lang.Version && s.Keys == KeyTexts.Version;

    public override void _Process(double delta)
    {
        // Alle Seiten zu schreiben dauert gut eine Viertelsekunde: nebenbei beim Betreten der Welt, nach jeder neuen Regel und nach dem ersten Bissen eines Pilzes, nicht erst beim Öffnen
        if (!IsNow(_written))
        {
            _written = (Lexicon.Rules, ShroomLore.Shown, Lang.Version, KeyTexts.Version);
            Task.Run(() => Lexicon.Search("a"));
        }
        if (!_root.Visible) return;
        Fit();
        if (_current is not null && !IsNow(_rendered) && Lexicon.Find(_current) is { } stale)
        {
            FillList();
            Render(stale, _pageScroll.ScrollVertical);
        }
        for (long from = System.Diagnostics.Stopwatch.GetTimestamp(); System.Diagnostics.Stopwatch.GetElapsedTime(from).TotalMilliseconds < 3 && Next();) ;
        if (_scrollFrames > 0)
        {
            _scrollFrames--;
            _pageScroll.ScrollVertical = _scrollTo;
        }
        // In der Liste zur gelesenen Seite rollen
        if (_revealFrames > 0 && --_revealFrames == 0 && _current is not null && _list.RectOf(_current) is { } entry)
            _listScroll.ScrollVertical = (int)Math.Clamp(_listScroll.ScrollVertical, entry.End.Y - _listScroll.Size.Y, entry.Position.Y);
    }

    public override void _Input(InputEvent e)
    {
        if (!_root.Visible || !MouseCapture.Accepts(e)) return;
        if (e is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape })
        {
            GetViewport().SetInputAsHandled(); // vor dem Suchfeld, sonst braucht es zweimal Esc
            CloseRequested?.Invoke();
        }
        // Ein Klick neben das Suchfeld gibt es frei, sonst bliebe H ein Buchstabe
        else if (e is InputEventMouseButton { Pressed: true } mb && _search.HasFocus() && !_search.GetGlobalRect().HasPoint(mb.Position))
            _search.ReleaseFocus();
    }

    // ---------------- Für den Probelauf ----------------

    /// <summary>Wie viele Bausteine (ohne Titel und Strich), Einträge links und Rezeptkarten zu sehen sind.</summary>
    public int PartsShown => _body.GetChildCount() - 2;
    public int EntriesShown => _list.Rows.Count(r => r.Page is not null);
    public int CardsShown { get; private set; }

    public void SearchForProbe(string text)
    {
        _search.Text = text;
        FillList();
    }

    /// <summary>Die Seite um so viel weiterblättern (negativ: zurück); falsch am Ende, wenn sich nichts mehr bewegt.</summary>
    public bool ScrollForProbe(int pixels)
    {
        int before = _pageScroll.ScrollVertical;
        _pageScroll.ScrollVertical = before + pixels;
        return _pageScroll.ScrollVertical != before;
    }

    public void ScrollToCardsForProbe()
    {
        if (_firstCard is not null) _pageScroll.ScrollVertical = (int)(_firstCard.Position.Y - 40);
    }

    /// <summary>Was nicht passt (Fenster über den Bildrand oder größer als vorgesehen), sonst null.</summary>
    public string? Overflow()
    {
        var view = _root.GetViewportRect();
        var rect = _frame.GetGlobalRect();
        if (!view.Grow(1).Encloses(rect)) return $"Fenster {rect.Size.X:0} × {rect.Size.Y:0} ragt aus dem Bild {view.Size.X:0} × {view.Size.Y:0}";
        var planned = _frame.CustomMinimumSize;
        var size = _frame.Size;
        if (size.X > planned.X + 1 || size.Y > planned.Y + 1)
            return $"Inhalt drückt das Fenster auf {size.X:0} × {size.Y:0} statt {planned.X:0} × {planned.Y:0}";
        return null;
    }
}
