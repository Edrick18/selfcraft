using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Language;
using Selfcraft.Game.Pad;
using Selfcraft.Game.World;

// Die Fenster des Fotografierens und Druckens: ein Bild oder Blatt groß, das Album, der Holzstock unter dem Messer.

namespace Selfcraft.Game.Ui;

/// <summary>Was den drei Fenstern gemeinsam ist: Rahmen mit Titelbrett, Escape und das Lexikon darüber.</summary>
public abstract partial class StudioWindow : CanvasLayer
{
    private Control _root = null!;
    protected Label Heading = null!;
    protected VBoxContainer Box = null!;

    protected StudioWindow() => Layer = 6;

    public bool IsOpen => _root.Visible;
    public bool Covered { get; set; }

    /// <summary>Der Rahmen des Fensters (für den Probelauf).</summary>
    public PanelContainer Frame { get; private set; } = null!;

    public event Action? Closed;

    public override void _Ready()
    {
        _root = new Control { Visible = false, Theme = UiTheme.Window };
        _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);
        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(center);
        Frame = new PanelContainer();
        Frame.AddThemeStyleboxOverride("panel", UiTheme.Frame(14));
        center.AddChild(Frame);
        Box = new VBoxContainer();
        Box.AddThemeConstantOverride("separation", 6);
        Frame.AddChild(Box);
        var plate = new PanelContainer();
        plate.AddThemeStyleboxOverride("panel", UiTheme.Board(8));
        Heading = new Label { HorizontalAlignment = HorizontalAlignment.Center, CustomMinimumSize = new Vector2(0, 30) };
        UiTheme.Burn(Heading, 23);
        plate.AddChild(Heading);
        Box.AddChild(plate);
        Build();
    }

    protected abstract void Build();

    /// <summary>Hält der Spieler noch, worum es geht?</summary>
    protected abstract bool StillThere();

    protected abstract void Step();

    /// <summary>Auf niedrigen Bildschirmen (1024 × 600) rückt der Inhalt zusammen.</summary>
    protected virtual void Fit(bool low) { }

    private bool? _low;

    private void Refit()
    {
        bool low = _root.Size.Y < 660;
        if (_low == low) return;
        _low = low;
        Fit(low);
    }

    protected void Appear()
    {
        _root.Visible = true;
        Refit();
        Step();
    }

    public void RequestClose()
    {
        if (!IsOpen) return;
        Close();
        Closed?.Invoke();
    }

    public virtual void Close() => _root.Visible = false;

    public override void _Process(double delta)
    {
        if (!IsOpen) return;
        Refit();
        if (!StillThere()) RequestClose();
        else Step();
    }

    public override void _Input(InputEvent e)
    {
        if (!MouseCapture.Accepts(e) || !IsOpen || Covered || e is not InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape }) return;
        RequestClose();
        GetViewport().SetInputAsHandled();
    }

    protected static HBoxContainer Row(Control on, BoxContainer.AlignmentMode side = BoxContainer.AlignmentMode.End)
    {
        var row = new HBoxContainer { Alignment = side };
        row.AddThemeConstantOverride("separation", 8);
        on.AddChild(row);
        return row;
    }

    protected static Button Small(Control row, string text, Action pressed, string tip = "")
    {
        var b = new Button { Text = text, TooltipText = tip, FocusMode = Control.FocusModeEnum.None };
        b.Pressed += pressed;
        row.AddChild(b);
        return b;
    }

    protected static LineEdit TitleLine(int width) => Inked(new LineEdit
    {
        MaxLength = PictureStore.TitleMax, PlaceholderText = "Titel", Alignment = HorizontalAlignment.Center, CustomMinimumSize = new Vector2(width, 0), CaretBlink = true, ContextMenuEnabled = false,
    });

    private static LineEdit Inked(LineEdit line)
    {
        foreach (string state in (string[])["normal", "focus", "read_only"]) line.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
        line.AddThemeFontOverride("font", UiFont.Heading);
        line.AddThemeFontSizeOverride("font_size", 18);
        line.AddThemeColorOverride("font_color", UiTheme.Ink);
        line.AddThemeColorOverride("font_placeholder_color", new Color(UiTheme.InkSoft, 0.6f));
        line.AddThemeColorOverride("caret_color", new Color("7a2c12"));
        line.AddThemeColorOverride("selection_color", new Color("b0793a", 0.6f));
        return line;
    }

    /// <summary>Ein Blatt Papier, auf dem etwas klebt oder steht.</summary>
    protected static VBoxContainer Paper(Control on, int margin)
    {
        var sheet = new PanelContainer { Theme = UiTheme.Paper };
        sheet.AddThemeStyleboxOverride("panel", UiTheme.Parchment(margin));
        on.AddChild(sheet);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 4);
        sheet.AddChild(box);
        return box;
    }

    protected static Label Words(Control on, int size, int width, Color color, HorizontalAlignment side = HorizontalAlignment.Center)
    {
        var l = Speech.Own(new Label { HorizontalAlignment = side, CustomMinimumSize = new Vector2(width, 0), AutowrapMode = TextServer.AutowrapMode.WordSmart });
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color);
        on.AddChild(l);
        return l;
    }

    protected static TextureRect Print(Control on, int wide, int high)
    {
        var t = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, CustomMinimumSize = new Vector2(wide, high),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter, TextureFilter = CanvasItem.TextureFilterEnum.Linear,
        };
        on.AddChild(t);
        return t;
    }

    /// <summary>Wer und wann, wie im Hovertext.</summary>
    protected static string Made(PictureHead? head)
    {
        if (head is not { Author.Length: > 0 }) return "";
        int day = head.Day + 1;
        return head.Kind switch
        {
            PictureKind.Woodcut => Lang.Say($"Geschnitten von {head.Author}, Tag {day}"),
            PictureKind.Map => Lang.Say($"Gezeichnet von {head.Author}, Tag {day}"),
            _ => Lang.Say($"Aufgenommen von {head.Author}, Tag {day}"),
        };
    }
}

/// <summary>Ein Bild oder ein gedrucktes Blatt groß vor Augen. Mit Tinte und Feder in der Nebenhand lässt sich ein Bild aus der Hand beschriften.</summary>
public partial class PictureWindow(GameClient client, PictureTextures pictures) : StudioWindow
{
    private const int Zoom = 3;

    private TextureRect _picture = null!;
    private Label _title = null!, _text = null!, _made = null!, _wait = null!;
    private ScrollContainer _scroll = null!;
    private LineEdit _write = null!;
    private Button _save = null!;
    private ItemStack _item;
    private bool _held;

    public event Action<PictureTitleMsg>? Entitled;

    /// <summary>Für den Probelauf.</summary>
    public (ItemStack Item, bool Shown, LineEdit Write) ForTest => (_item, _picture.Texture is not null || _text.Text.Length > 0, _write);

    protected override void Build()
    {
        var paper = Paper(Box, 16);
        _picture = Print(paper, PictureCodec.Wide * Zoom, PictureCodec.High * Zoom);
        _wait = new Label { Text = "Das Bild kommt gleich.", HorizontalAlignment = HorizontalAlignment.Center };
        _wait.AddThemeColorOverride("font_color", UiTheme.InkSoft);
        paper.AddChild(_wait);
        paper.AddChild(_write = TitleLine(460));
        _write.TextSubmitted += _ => Save();
        _title = Words(paper, 19, 460, UiTheme.Ink);
        _title.AddThemeFontOverride("font", UiFont.Heading);
        _scroll = new ScrollContainer { CustomMinimumSize = new Vector2(480, 400), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        paper.AddChild(_scroll);
        _text = Words(_scroll, 15, 460, UiTheme.Ink, HorizontalAlignment.Left);
        _made = Words(paper, 14, 460, UiTheme.InkSoft);
        var row = Row(Box);
        _save = Small(row, "Beschriften", Save);
        Small(row, "Fertig", RequestClose);
    }

    /// <param name="held">Aus der Hand, nicht von der Wand?</param>
    public void Open(ItemStack item, bool held)
    {
        (_item, _held) = (item, held);
        bool text = StudioIds.HasText(item.Id);
        Heading.Text = ItemRegistry.Get(item.Id).Name;
        _picture.Visible = !text;
        _scroll.Visible = text;
        _picture.Texture = null;
        _text.Text = "";
        _write.Text = pictures.Book.Heads.GetValueOrDefault(item.Extra)?.Title ?? "";
        var (r, g, b) = StudioIds.InkColor(item.Hue);
        var ink = text ? new Color(r / 255f, g / 255f, b / 255f) : UiTheme.Ink;
        foreach (var l in (Label[])[_title, _text]) l.AddThemeColorOverride("font_color", ink);
        Appear();
        if (_write.Visible) _write.GrabFocus();
    }

    protected override void Fit(bool low) => _scroll.CustomMinimumSize = new Vector2(480, low ? 340 : 400);

    private bool MayWrite => _held && StudioIds.HasPicture(_item.Id) && client.OffHand.Id == WritingIds.InkAndQuill;

    private void Save()
    {
        if (!MayWrite) return;
        Entitled?.Invoke(new PictureTitleMsg(_item.Extra, _write.Text));
        RequestClose();
    }

    public override void Close()
    {
        base.Close();
        _write.ReleaseFocus();
    }

    protected override bool StillThere() => !_held || client.Inventory.SelectedStack is var s && s.Id == _item.Id && s.Extra == _item.Extra;

    protected override void Step()
    {
        bool write = MayWrite;
        _write.Visible = _save.Visible = write;
        if (StudioIds.HasText(_item.Id))
        {
            _wait.Visible = false;
            if (pictures.Book.Text(_item.Extra) is not { } text) return;
            _title.Text = text.Title;
            _title.Visible = text.Title.Length > 0;
            _text.Text = text.Text;
            _made.Text = text.Author.Length > 0 ? Lang.Say($"Geschrieben von {text.Author}") : "";
            _made.Visible = _made.Text.Length > 0;
            return;
        }
        if (_picture.Texture is null) _picture.Texture = pictures.Of(_item);
        bool gone = pictures.Book.IsGone(_item.Extra);
        _wait.Text = gone ? "Das Bild ist verblasst." : "Das Bild kommt gleich.";
        _wait.Visible = _picture.Texture is null;
        var head = pictures.Book.Heads.GetValueOrDefault(_item.Extra);
        _title.Text = head?.Title ?? "";
        _title.Visible = !write && _title.Text.Length > 0;
        _made.Text = Made(head);
        _made.Visible = _made.Text.Length > 0;
    }
}

/// <summary>Das Fotoalbum: zwei Bilder je Doppelseite, unten das Lose aus dem Gepäck zum Einkleben.</summary>
public partial class AlbumWindow(GameClient client, PictureTextures pictures) : StudioWindow, IPadPages
{
    private const int Zoom = 2, ThumbWide = 84, ThumbHigh = 56;

    private sealed record Leaf(VBoxContainer Paper, TextureRect Picture, Label Title, Label Made, Button Peel);

    private readonly Leaf[] _leaves = new Leaf[2];
    private Button _back = null!, _next = null!;
    private Label _number = null!, _none = null!;
    private HBoxContainer _loose = null!;
    private readonly List<(ItemStack Item, TextureRect Picture)> _thumbs = [];
    private int _at, _count;
    private string _pack = "";

    public event Action<AlbumDoMsg>? Done;
    public event Action? Turned;

    /// <summary>Für den Probelauf: aufgeschlagene Doppelseite, Bilder im Album, Bilder auf ihr, Loses darunter.</summary>
    public (int At, int Pages, int Shown, int Loose) ForTest => (_at, _count, _leaves.Count(l => l.Picture.Texture is not null), _thumbs.Count);
    public Control[] LooseForTest => [.. _thumbs.Select(t => (Control)t.Picture.GetParent())];

    protected override void Build()
    {
        Heading.Text = "Fotoalbum";
        var pages = Row(Box, BoxContainer.AlignmentMode.Center);
        pages.AddThemeConstantOverride("separation", 2);
        for (int i = 0; i < 2; i++)
        {
            int side = i;
            var paper = Paper(pages, 16);
            paper.CustomMinimumSize = new Vector2(PictureCodec.Wide * Zoom + 12, 336);
            var picture = Print(paper, PictureCodec.Wide * Zoom, PictureCodec.High * Zoom);
            var title = Words(paper, 17, PictureCodec.Wide * Zoom, UiTheme.Ink);
            title.AddThemeFontOverride("font", UiFont.Heading);
            var made = Words(paper, 13, PictureCodec.Wide * Zoom, UiTheme.InkSoft);
            paper.AddChild(new Control { SizeFlagsVertical = Control.SizeFlags.ExpandFill });
            var peel = Small(Row(paper, BoxContainer.AlignmentMode.Center), "Herausnehmen", () => Done?.Invoke(new AlbumDoMsg(AlbumDeed.Peel, _at * 2 + side)));
            _leaves[i] = new Leaf(paper, picture, title, made, peel);
        }
        var turning = Row(Box, BoxContainer.AlignmentMode.Center);
        _back = Small(turning, "◀", () => PadPage(-1));
        turning.AddChild(_number = new Label { HorizontalAlignment = HorizontalAlignment.Center, CustomMinimumSize = new Vector2(150, 0) });
        _next = Small(turning, "▶", () => PadPage(1));
        var pit = new PanelContainer();
        pit.AddThemeStyleboxOverride("panel", UiTheme.Pit(6));
        Box.AddChild(pit);
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(0, ThumbHigh + 22), VerticalScrollMode = ScrollContainer.ScrollMode.Disabled };
        pit.AddChild(scroll);
        scroll.AddChild(_loose = new HBoxContainer());
        _loose.AddThemeConstantOverride("separation", 6);
        _loose.AddChild(_none = new Label { Text = "Keine losen Bilder im Gepäck.", VerticalAlignment = VerticalAlignment.Center, CustomMinimumSize = new Vector2(0, ThumbHigh) });
        _none.AddThemeColorOverride("font_color", UiTheme.LightSoft);
        Small(Row(Box), "Fertig", RequestClose);
    }

    public void Open()
    {
        (_at, _count, _pack) = (0, 0, "?");
        Appear();
    }

    /// <summary>Der Server hat das Album gezeigt. Nach dem Einkleben schlägt es dort auf, wo das neue Bild klebt.</summary>
    public void Show(IReadOnlyList<AlbumPage> pages)
    {
        if (_count > 0 && pages.Count > _count) _at = (pages.Count - 1) / 2;
        _count = pages.Count;
        _at = Math.Min(_at, Spreads - 1);
    }

    protected override void Fit(bool low)
    {
        foreach (var leaf in _leaves)
        {
            leaf.Paper.CustomMinimumSize = new Vector2(PictureCodec.Wide * Zoom + 12, low ? 282 : 336);
            leaf.Picture.CustomMinimumSize = new Vector2(PictureCodec.Wide, PictureCodec.High) * (low ? 1.5f : Zoom);
        }
    }

    private int Spreads => Math.Max(1, (_count + 1) / 2);

    public bool PadPage(int by)
    {
        int to = Math.Clamp(_at + by, 0, Spreads - 1);
        if (to == _at || !IsOpen) return false;
        _at = to;
        Turned?.Invoke();
        return true;
    }

    protected override bool StillThere() => client.Inventory.SelectedStack.Id == StudioIds.Album;

    protected override void Step()
    {
        var pages = pictures.Book.Album;
        for (int i = 0; i < 2; i++)
        {
            var leaf = _leaves[i];
            int n = _at * 2 + i;
            bool there = n < _count && n < pages.Count;
            var head = there ? pictures.Book.Heads.GetValueOrDefault(pages[n].Picture) : null;
            leaf.Picture.Texture = there ? pictures.Of(new ItemStack(pages[n].Item, 1, 0, pages[n].Picture) { Hue = pages[n].Hue }) : null;
            leaf.Title.Text = head?.Title ?? "";
            leaf.Made.Text = Made(head);
            leaf.Peel.Visible = there;
        }
        _number.Text = _count == 0 ? "Noch leer" : Lang.Say($"Seite {_at + 1} / {Spreads}");
        (_back.Disabled, _next.Disabled) = (_at == 0, _at >= Spreads - 1);
        ShowLoose();
        foreach (var (item, picture) in _thumbs) picture.Texture ??= pictures.Of(item);
    }

    private void ShowLoose()
    {
        var found = new List<(int Slot, ItemStack Item)>();
        for (int i = 0; i < client.Inventory.Size; i++)
            if (client.Inventory[i] is { IsEmpty: false, Extra: not 0 } s && StudioIds.FitsAlbum(s.Id)) found.Add((i, s));
        string pack = string.Join(' ', found.Select(f => $"{f.Slot}:{f.Item.Id}:{f.Item.Extra}:{f.Item.Hue}"));
        if (pack == _pack) return;
        _pack = pack;
        foreach (var child in _loose.GetChildren()) if (child != _none) child.QueueFree();
        _thumbs.Clear();
        _none.Visible = found.Count == 0;
        foreach (var (slot, item) in found)
        {
            var b = new Button { CustomMinimumSize = new Vector2(ThumbWide + 8, ThumbHigh + 8), FocusMode = Control.FocusModeEnum.None, TooltipText = "Ins Album kleben" };
            b.Pressed += () => Done?.Invoke(new AlbumDoMsg(AlbumDeed.Glue, slot));
            var t = new TextureRect
            {
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Position = new Vector2(4, 4), Size = new Vector2(ThumbWide, ThumbHigh), MouseFilter = Control.MouseFilterEnum.Ignore,
                TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps,
            };
            b.AddChild(t);
            _loose.AddChild(b);
            _thumbs.Add((item, t));
        }
    }
}

/// <summary>Der Holzstock unter dem Messer: 96 × 64 Punkte. Was stehen bleibt, druckt; was man wegschneidet, bleibt auf dem Papier hell.</summary>
public partial class WoodcutWindow(GameClient client, PictureBook book) : StudioWindow
{
    private const int Undoes = 24;

    private readonly byte[] _cut = new byte[PictureCodec.CutBytes];
    private readonly List<byte[]> _before = [];
    private Control _canvas = null!;
    private ImageTexture? _face;
    private LineEdit _title = null!;
    private Button _trace = null!, _undo = null!;
    private readonly List<Button> _brushes = [];
    private int _brush = 2, _photo, _cell = 6; // so viele Bildpunkte ist ein Punkt des Schnitts groß
    private bool? _stroke; // läuft ein Strich: stehen lassen oder wegschneiden
    private Vector2 _last;
    private bool _stale = true;

    public event Action<WoodcutMsg>? Finished;
    public event Action? Scratched;

    /// <summary>Für den Probelauf.</summary>
    public (Control Canvas, LineEdit Title, byte[] Cut) ForTest => (_canvas, _title, _cut);

    protected override void Build()
    {
        Heading.Text = "Holzstock schneiden";
        var tools = Row(Box, BoxContainer.AlignmentMode.Center);
        tools.AddChild(new Label { Text = "Messer", VerticalAlignment = VerticalAlignment.Center });
        foreach (int size in (int[])[1, 2, 4, 8])
        {
            var b = Small(tools, $"{size}", () => Pick(size), "Breite des Schnitts");
            b.ToggleMode = true;
            b.CustomMinimumSize = new Vector2(34, 0);
            _brushes.Add(b);
        }
        _undo = Small(tools, "Zurück", Undo, "Den letzten Schritt zurücknehmen");
        Small(tools, "Umkehren", () => Change(c => { for (int i = 0; i < c.Length; i++) c[i] ^= 0xFF; }), "Stehendes und Weggeschnittenes vertauschen");
        Small(tools, "Neu beginnen", () => Change(c => Array.Fill(c, (byte)0xFF)), "Alles stehen lassen");
        _trace = Small(tools, "Foto übertragen", Trace, "Ein Foto aus dem Gepäck auf das Holz zeichnen; noch einmal nimmt das nächste");
        var pit = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
        pit.AddThemeStyleboxOverride("panel", UiTheme.Pit(5));
        Box.AddChild(pit);
        _canvas = new Control { CustomMinimumSize = new Vector2(PictureCodec.CutWide, PictureCodec.CutHigh) * _cell, TextureFilter = CanvasItem.TextureFilterEnum.Nearest };
        _canvas.Draw += Draw;
        _canvas.GuiInput += CanvasInput;
        _canvas.MouseExited += () => _canvas.QueueRedraw();
        pit.AddChild(_canvas);
        var hint = new Label { Text = "Links schneiden, rechts stehen lassen. Dunkles druckt.", HorizontalAlignment = HorizontalAlignment.Center };
        hint.AddThemeFontSizeOverride("font_size", 14);
        hint.AddThemeColorOverride("font_color", UiTheme.LightSoft);
        Box.AddChild(hint);
        var paper = Paper(Box, 8);
        paper.AddChild(_title = TitleLine(420));
        var row = Row(Box);
        Small(row, "Abbrechen", RequestClose);
        Small(row, "Fertig schneiden", Finish);
        Pick(2);
    }

    public void Open()
    {
        Array.Fill(_cut, (byte)0xFF);
        _before.Clear();
        (_stroke, _stale, _photo) = (null, true, 0);
        _title.Text = "";
        Appear();
        _canvas.QueueRedraw();
    }

    public override void Close()
    {
        base.Close();
        _title.ReleaseFocus();
    }

    protected override bool StillThere() => client.Inventory.SelectedStack.Id == StudioIds.WoodBlock;

    protected override void Step()
    {
        _undo.Disabled = _before.Count == 0;
        _trace.Disabled = Photos().Count == 0;
        if (_stroke is not null && !Input.IsMouseButtonPressed(MouseButton.Left) && !Input.IsMouseButtonPressed(MouseButton.Right) && !MouseCapture.Virtual && !PadDriver.Active) _stroke = null;
    }

    protected override void Fit(bool low)
    {
        _cell = low ? 5 : 6;
        _canvas.CustomMinimumSize = new Vector2(PictureCodec.CutWide, PictureCodec.CutHigh) * _cell;
        _canvas.QueueRedraw();
    }

    private void Pick(int size)
    {
        _brush = size;
        foreach (var b in _brushes) b.SetPressedNoSignal(b.Text == $"{size}");
    }

    private void Keep()
    {
        _before.Add([.. _cut]);
        if (_before.Count > Undoes) _before.RemoveAt(0);
    }

    private void Change(Action<byte[]> how)
    {
        Keep();
        how(_cut);
        Renew();
    }

    private void Undo()
    {
        if (_before.Count == 0) return;
        _before[^1].CopyTo(_cut, 0);
        _before.RemoveAt(_before.Count - 1);
        Renew();
    }

    private void Renew()
    {
        _stale = true;
        _canvas.QueueRedraw();
    }

    private List<int> Photos()
    {
        var found = new List<int>();
        for (int i = 0; i < client.Inventory.Size; i++)
            if (client.Inventory[i] is { Extra: not 0 } s && s.Id is StudioIds.Photo or StudioIds.Map or StudioIds.Negative && !found.Contains(client.Inventory[i].Extra)) found.Add(client.Inventory[i].Extra);
        return found;
    }

    private void Trace()
    {
        var photos = Photos();
        if (photos.Count == 0) return;
        if (book.Get(photos[_photo % photos.Count]) is not { } data) return; // noch unterwegs: gleich noch einmal
        _photo++;
        if (data.Length == PictureCodec.Bytes) Change(c => PictureCodec.Trace(PictureCodec.Decode(data)).CopyTo(c, 0));
    }

    private void Finish()
    {
        Finished?.Invoke(new WoodcutMsg(_title.Text, [.. _cut]));
        RequestClose();
    }

    private void CanvasInput(InputEvent e)
    {
        switch (e)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left or MouseButton.Right } b:
                if (!b.Pressed) { _stroke = null; break; }
                Keep();
                _stroke = b.ButtonIndex == MouseButton.Right;
                _last = b.Position;
                Stroke(b.Position);
                Scratched?.Invoke();
                break;
            case InputEventMouseMotion m:
                if (_stroke is not null) Stroke(m.Position);
                else _canvas.QueueRedraw();
                break;
        }
    }

    /// <summary>Vom letzten Punkt bis hierher, lückenlos.</summary>
    private void Stroke(Vector2 to)
    {
        int steps = Math.Max(1, (int)(_last.DistanceTo(to) / _cell * 2));
        for (int i = 0; i <= steps; i++)
        {
            var (x0, y0) = Corner(_last.Lerp(to, (float)i / steps));
            for (int y = y0; y < y0 + _brush; y++)
                for (int x = x0; x < x0 + _brush; x++)
                    if (x is >= 0 and < PictureCodec.CutWide && y is >= 0 and < PictureCodec.CutHigh) PictureCodec.SetCut(_cut, x, y, _stroke == true);
        }
        _last = to;
        Renew();
    }

    private (int X, int Y) Corner(Vector2 at) => (Mathf.FloorToInt(at.X / _cell - (_brush - 1) / 2f), Mathf.FloorToInt(at.Y / _cell - (_brush - 1) / 2f));

    private void Draw()
    {
        if (_stale || _face is null)
        {
            _stale = false;
            var rgb = new byte[PictureCodec.CutWide * PictureCodec.CutHigh * 3];
            for (int y = 0; y < PictureCodec.CutHigh; y++)
                for (int x = 0; x < PictureCodec.CutWide; x++)
                {
                    int at = (y * PictureCodec.CutWide + x) * 3, grain = (x * 3 + y * 29 + y / 3 * 11) % 15 - 7;
                    (rgb[at], rgb[at + 1], rgb[at + 2]) = PictureCodec.CutAt(_cut, x, y) ? ((byte)(74 + grain), (byte)(48 + grain), (byte)(32 + grain / 2)) : ((byte)(214 + grain), (byte)(178 + grain), (byte)(124 + grain));
                }
            var image = Image.CreateFromData(PictureCodec.CutWide, PictureCodec.CutHigh, false, Image.Format.Rgb8, rgb);
            if (_face is null) _face = ImageTexture.CreateFromImage(image);
            else _face.Update(image);
        }
        _canvas.DrawTextureRect(_face, new Rect2(Vector2.Zero, _canvas.Size), false);
        var mouse = _canvas.GetLocalMousePosition();
        if (!new Rect2(Vector2.Zero, _canvas.Size).HasPoint(mouse)) return;
        var (cx, cy) = Corner(mouse);
        _canvas.DrawRect(new Rect2(cx * _cell, cy * _cell, _brush * _cell, _brush * _cell), UiTheme.Gold, false, 1);
    }
}
