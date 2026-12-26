using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Umbauen: die Waffe groß in der Mitte, ringsum ihre Plätze mit Linien zu den Teilen, daneben die Werte und darunter das Gepäck. Ein Teil zieht man aus
/// dem Gepäck auf seinen Platz (oder klickt es an), vom Platz zurück ins Gepäck nimmt man es ab. Lauf und Schaft gehen nur an der Waffenbank. Welche
/// Plätze, Teile und Werte es gibt, steht allein im Kern (<see cref="GunParts"/>, <see cref="GunStats"/>, <see cref="Models.SlotPoint"/>).
/// </summary>
public partial class GunWindow : CanvasLayer
{
    private const int StageWide = 700, StageHigh = 380, SlotSize = 58, PackSlot = 46;

    /// <summary>So viele Felder des Gepäcks stehen höchstens nebeneinander. Wie viele es gibt, sagt allein <see cref="Inventory.Size"/>.</summary>
    private const int PackColumns = 20;

    /// <summary>Wo das Feld eines Platzes auf der Bühne liegt (Mitte, als Anteil von Breite und Höhe).</summary>
    private static Vector2 Spot(PartSlot slot) => slot switch
    {
        PartSlot.Barrel => new(0.68f, 0.17f),
        PartSlot.Stock => new(0.15f, 0.2f),
        PartSlot.Sight => new(0.42f, 0.17f),
        PartSlot.Muzzle => new(0.88f, 0.79f),
        PartSlot.Magazine => new(0.36f, 0.79f),
        _ => new(0.62f, 0.79f),
    };

    private readonly GameClient _client;
    private Control _root = null!, _stage = null!;
    private Label _title = null!, _against = null!;
    private GunView _view = null!;
    private Lines _lines = null!;
    private GridContainer _rows = null!, _pack = null!;
    private Button _repair = null!;
    private readonly Dictionary<PartSlot, Cell> _slots = [];
    private readonly List<Cell> _packCells = [];
    private int _gun = -1;         // Feld der Waffe im Gepäck
    private BlockPos? _bench;      // an dieser Bank, null unterwegs
    private int _tried = -1;       // das Teil im Gepäck, über dem die Maus steht: seine Werte stehen daneben

    public GunWindow(GameClient client)
    {
        _client = client;
        Layer = 6;
    }

    public bool IsOpen => _root.Visible;

    /// <summary>Das Lexikon liegt darüber: Solange hört dieses Fenster auf keine Taste.</summary>
    public bool Covered { get; set; }

    /// <summary>Für den Probelauf: was in den Zeilen der Werte steht.</summary>
    public IReadOnlyList<string> ValuesShown => _values;

    private readonly List<string> _values = [];

    // ---------------- Aufbau ----------------

    public override void _Ready()
    {
        _root = new Control { Visible = false, Theme = UiTheme.Window };
        _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);
        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(center);
        var frame = new PanelContainer();
        frame.AddThemeStyleboxOverride("panel", UiTheme.Frame(16));
        center.AddChild(frame);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 10);
        frame.AddChild(box);
        var plate = UiTheme.TitlePlate("");
        _title = plate.GetChild<Label>(0);
        box.AddChild(plate);

        var upper = new HBoxContainer();
        upper.AddThemeConstantOverride("separation", 14);
        box.AddChild(upper);
        _stage = new Control { CustomMinimumSize = new Vector2(StageWide, StageHigh) };
        upper.AddChild(_stage);
        _view = new GunView();
        _view.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _stage.AddChild(_view);
        _lines = new Lines { MouseFilter = Control.MouseFilterEnum.Ignore };
        _lines.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _stage.AddChild(_lines);

        var side = new VBoxContainer { CustomMinimumSize = new Vector2(318, 0) };
        side.AddThemeConstantOverride("separation", 6);
        var inset = new MarginContainer(); // die Zahlen stehen rechts nicht auf dem Rahmen
        inset.AddThemeConstantOverride("margin_right", 14);
        inset.AddThemeConstantOverride("margin_top", 4);
        inset.AddChild(side);
        upper.AddChild(inset);
        _against = new Label { HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(318, 0) };
        _against.AddThemeColorOverride("font_color", UiTheme.Gold);
        side.AddChild(_against);
        _rows = new GridContainer { Columns = 4 };
        _rows.AddThemeConstantOverride("h_separation", 8);
        _rows.AddThemeConstantOverride("v_separation", 5);
        side.AddChild(_rows);

        _pack = new GridContainer { SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
        _pack.AddThemeConstantOverride("h_separation", 3);
        _pack.AddThemeConstantOverride("v_separation", 3);
        box.AddChild(_pack);

        var foot = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        foot.AddThemeConstantOverride("separation", 8);
        box.AddChild(foot);
        _repair = new Button { Text = "Ausbessern", CustomMinimumSize = new Vector2(200, 34), Name = "repair" };
        _repair.Pressed += Repair;
        foot.AddChild(_repair);
        var close = new Button { Text = "Schließen", CustomMinimumSize = new Vector2(200, 34) };
        close.Pressed += RequestClose;
        foot.AddChild(close);
    }

    // ---------------- Öffnen und schließen ----------------

    /// <summary>Die Waffe in der Hand umbauen, an der Bank <paramref name="bench"/> oder unterwegs.</summary>
    public void Open(BlockPos? bench)
    {
        _gun = _client.Inventory.Selected;
        _bench = bench;
        _tried = -1;
        if (Gun is null) return;
        foreach (var cell in _slots.Values) { _stage.RemoveChild(cell); cell.QueueFree(); }
        _slots.Clear();
        foreach (var slot in GunParts.SlotsOf(_client.Inventory[_gun].Id))
        {
            var cell = new Cell(this, -1 - (int)slot, SlotSize);
            _stage.AddChild(cell);
            cell.Position = Spot(slot) * new Vector2(StageWide, StageHigh) - cell.Size / 2;
            // der Name steht auf der Seite, von der keine Linie kommt
            var name = new Label { Text = GunParts.SlotName(slot), HorizontalAlignment = HorizontalAlignment.Center, Position = new Vector2(-30, Spot(slot).Y > 0.5f ? SlotSize + 1 : -24), Size = new Vector2(SlotSize + 60, 22), MouseFilter = Control.MouseFilterEnum.Ignore };
            Speech.Sense(name, "Waffe");
            name.AddThemeFontSizeOverride("font_size", 15);
            name.AddThemeConstantOverride("outline_size", 5);
            name.AddThemeColorOverride("font_outline_color", new Color(0.1f, 0.07f, 0.04f));
            cell.AddChild(name);
            _slots[slot] = cell;
        }
        _root.Visible = true;
        Refresh();
    }

    public void Close() => _root.Visible = false;

    public void RequestClose()
    {
        Close();
        MouseCapture.Capture();
    }

    private GunBuild? Gun => _gun < 0 ? null : GunBook.BuildOf(_client.Inventory[_gun], _client.Guns);

    private void Repair()
    {
        if (_bench is not { } at || _client.Inventory.Selected != _gun) return;
        _client.Bench(BenchAction.Choose, at, -_client.Inventory[_gun].Id);
        RequestClose();
    }

    // ---------------- Teile wechseln ----------------

    /// <summary>Welcher Platz dieses Teil aufnimmt, null, wenn es nicht an diese Waffe passt oder hier nicht geht.</summary>
    private PartSlot? SlotFor(ItemStack part) =>
        Gun is { } build && GunParts.Of(part.Id) is { } p && GunParts.Fits(build.Gun, p.Slot, part.Id) ? p.Slot : null;

    private bool Allowed(PartSlot slot) => _bench is not null || !GunParts.NeedsBench(slot);

    /// <summary>Das Teil aus diesem Feld des Gepäcks anbauen (auch für den Probelauf).</summary>
    public void Fit(int from)
    {
        if (SlotFor(_client.Inventory[from]) is { } slot && Allowed(slot)) _client.FitGunPart(_gun, slot, from, _bench ?? default);
    }

    /// <summary>Das Teil von diesem Platz abnehmen; Lauf und Schaft lassen sich nur tauschen.</summary>
    public void TakeOff(PartSlot slot)
    {
        if (Gun is { } build && !build[slot].IsEmpty && !build.Needs(slot) && Allowed(slot)) _client.FitGunPart(_gun, slot, null, _bench ?? default);
    }

    /// <summary>Über diesem Feld des Gepäcks steht die Maus: Werte mit diesem Teil zeigen (auch für den Probelauf); −1 = keines.</summary>
    public void Try(int from)
    {
        _tried = from;
        ShowValues();
    }

    // ---------------- Zeichnen ----------------

    /// <summary>Neu zeichnen, wenn sich das Gepäck oder eine Bauart ändert.</summary>
    public void Refresh()
    {
        if (!_root.Visible) return;
        if (Gun is not { } build || _slots.Count == 0 || !_slots.Keys.SequenceEqual(GunParts.SlotsOf(build.Gun)))
        {
            RequestClose(); // die Waffe ist nicht mehr in der Hand
            return;
        }
        var held = _client.Inventory[_gun];
        _title.Text = ItemRegistry.Get(held.Id).Name;
        _view.Show(GunLook.Of(held, _client.Guns));
        foreach (var (slot, cell) in _slots) cell.Show(build[slot].Stack, Allowed(slot) ? 1 : 0.55f, locked: !Allowed(slot));

        var inv = _client.Inventory;
        int[] room = [.. Enumerable.Range(0, inv.Size).Where(i => !inv.IsBagSlot(i))]; // in den Taschenplätzen steckt nie ein Teil
        if (_packCells.Count != room.Length)
        {
            foreach (var c in _packCells) { _pack.RemoveChild(c); c.QueueFree(); }
            _packCells.Clear();
            _tried = -1;
            _pack.Columns = Math.Clamp(room.Length, 1, PackColumns);
            foreach (int i in room)
            {
                var cell = new Cell(this, i, PackSlot);
                _pack.AddChild(cell);
                _packCells.Add(cell);
            }
        }
        for (int n = 0; n < room.Length; n++)
        {
            int i = room[n];
            var slot = i == _gun ? null : SlotFor(inv[i]);
            _packCells[n].Show(inv[i], slot is { } s ? Allowed(s) ? 1 : 0.55f : 0.4f, locked: slot is { } t && !Allowed(t));
        }
        _repair.Visible = _bench is not null;
        _repair.Disabled = !WeaponBench.Worn(held);
        ShowValues();
        _lines.Redraw(build, _view, _slots);
    }

    private static readonly Color Better = UiTheme.Moss, Worse = UiTheme.WarnLight;

    private void ShowValues()
    {
        if (Gun is not { } build || GunStats.Of(build) is not { } now) return;
        var ammo = AmmoShown(now.Gun);
        var tried = _tried >= 0 && _tried < _client.Inventory.Size && SlotFor(_client.Inventory[_tried]) is { } slot
            ? build.With(slot, FittedPart.Of(_client.Inventory[_tried].WithCount(1))) : null;
        // ohne ein Teil unter der Maus vergleicht der Pfeil mit der Grundausstattung
        var from = tried is null ? GunStats.Of(GunBuild.Equipped(build.Gun))! : now;
        var to = tried is null ? now : GunStats.Of(tried)!;
        _against.Text = tried is null ? $"Munition: {ItemRegistry.Get(ammo.Item).Name}" : $"Neues Teil: {ItemRegistry.Get(_client.Inventory[_tried].Id).Name}";
        foreach (var c in _rows.GetChildren()) { _rows.RemoveChild(c); c.QueueFree(); }
        _values.Clear();
        var (old, fresh) = (from.Rows(ammo), to.Rows(ammo));
        for (int i = 0; i < fresh.Count; i++)
        {
            var (a, b) = (old[i], fresh[i]);
            // was die Waffe gar nicht hat, lenkt nur ab
            if (b.Value == a.Value && b.Name == "Schuss je Ladung" && b.Value <= 1) continue;
            double change = b.Value - a.Value;
            bool same = b.Text == a.Text;
            string arrow = same ? "" : change > 0 ? "▲" : "▼";
            var color = same ? UiTheme.Light : change > 0 == b.MoreIsBetter ? Better : Worse;
            AddText(b.Name, UiTheme.LightSoft, HorizontalAlignment.Left).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            AddText(same ? "" : a.Text, UiTheme.LightSoft, HorizontalAlignment.Right);
            AddText(arrow, color, HorizontalAlignment.Center).CustomMinimumSize = new Vector2(16, 0);
            AddText(b.Text, color, HorizontalAlignment.Right);
            _values.Add($"{b.Name}: {(same ? "" : a.Text + " " + arrow + " ")}{b.Text}");
        }

        Label AddText(string text, Color color, HorizontalAlignment align)
        {
            var label = new Label { Text = text, HorizontalAlignment = align };
            label.AddThemeColorOverride("font_color", color);
            label.AddThemeFontSizeOverride("font_size", 15);
            _rows.AddChild(label);
            return label;
        }
    }

    /// <summary>Womit die Werte gelten: was geladen ist, sonst die erste passende Munition im Gepäck, sonst die übliche.</summary>
    private Ammo AmmoShown(Gun gun)
    {
        ushort loaded = GunState.Loaded(_client.Inventory[_gun]).Item;
        if (gun.Ammo.FirstOrDefault(a => a.Loaded == loaded) is { } inside) return inside;
        int slot = GunLoading.Find(_client.Inventory, gun, _ => true);
        return slot >= 0 ? Calibers.Of(_client.Inventory[slot].Id)! : gun.Ammo[0];
    }

    public override void _Input(InputEvent e)
    {
        if (!MouseCapture.Accepts(e)) return;
        if (!IsOpen || Covered || e is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (key.PhysicalKeycode is not (Key.E or Key.F or Key.Escape)) return;
        RequestClose();
        GetViewport().SetInputAsHandled();
    }

    // ---------------- Felder ----------------

    /// <summary>Ein Feld: im Gepäck (Nummer ab 0) oder ein Platz der Waffe (−1 minus Platz). Teile lassen sich ziehen oder anklicken.</summary>
    private sealed partial class Cell : Panel
    {
        private readonly GunWindow _window;
        private readonly int _index;
        private readonly TextureRect _icon;
        private readonly Label _count;
        private readonly WearBar _wear;
        private ItemStack _stack;
        private bool _locked;

        public Cell(GunWindow window, int index, int size)
        {
            (_window, _index) = (window, index);
            CustomMinimumSize = Size = new Vector2(size, size);
            MouseFilter = MouseFilterEnum.Stop;
            AddThemeStyleboxOverride("panel", UiTheme.Slot);
            _icon = new TextureRect
            {
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, Position = new Vector2(6, 6),
                Size = new Vector2(size - 12, size - 12), MouseFilter = MouseFilterEnum.Ignore,
            };
            AddChild(_icon);
            _count = new Label { HorizontalAlignment = HorizontalAlignment.Right, Position = new Vector2(2, size - 22), Size = new Vector2(size - 6, 20), MouseFilter = MouseFilterEnum.Ignore };
            _count.AddThemeFontSizeOverride("font_size", 14);
            _count.AddThemeConstantOverride("outline_size", 5);
            _count.AddThemeColorOverride("font_outline_color", new Color(0.1f, 0.07f, 0.04f));
            AddChild(_count);
            _wear = new WearBar(size) { Visible = false };
            AddChild(_wear);
            MouseEntered += () =>
            {
                AddThemeStyleboxOverride("panel", UiTheme.SlotHover);
                if (_index >= 0) _window.Try(_window.SlotFor(_stack) is null ? -1 : _index);
            };
            MouseExited += () =>
            {
                AddThemeStyleboxOverride("panel", UiTheme.Slot);
                if (_index >= 0 && _window._tried == _index) _window.Try(-1);
            };
        }

        private PartSlot? Place => _index < 0 ? (PartSlot)(-1 - _index) : null;

        public void Show(ItemStack s, float strength, bool locked)
        {
            (_stack, _locked) = (s, locked);
            _icon.ShowIcon(ArmorUi.Icon(s, _window._client.Builds));
            _icon.Modulate = new Color(1, 1, 1, strength);
            _count.Text = s.Count > 1 ? s.Count.ToString() : "";
            int durability = s.IsEmpty ? 0 : ItemRegistry.Get(s.Id).Durability;
            _wear.Visible = durability > 0 && s.Data > 0;
            if (_wear.Visible) _wear.Set(1 - s.Data / (float)durability);
            string text = s.IsEmpty ? "" : Core.Items.TooltipText.Wrap(ArmorUi.Tooltip(s, _window._client.Builds, _window._client.NowMinutes), 60);
            TooltipText = locked ? (text.Length > 0 ? text + "\n" : "") + Core.Language.Lang.Say("Wechseln nur an der Waffenbank") : text;
            TooltipAutoTranslateMode = AutoTranslateModeEnum.Disabled; // steht schon in der eingestellten Sprache
        }

        public override void _GuiInput(InputEvent e)
        {
            if (e is not InputEventMouseButton { Pressed: false, ButtonIndex: MouseButton.Left or MouseButton.Right } || !GetGlobalRect().HasPoint(GetGlobalMousePosition())) return;
            if (Place is { } slot) _window.TakeOff(slot);
            else _window.Fit(_index);
            AcceptEvent();
        }

        public override Variant _GetDragData(Vector2 at)
        {
            if (_stack.IsEmpty || _locked) return default;
            if (Place is { } slot ? _window.Gun?.Needs(slot) != false : _window.SlotFor(_stack) is null) return default;
            var picture = new TextureRect { CustomMinimumSize = Size, Size = Size, Position = -Size / 2, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered };
            picture.ShowIcon(_icon.Texture);
            var holder = new Control();
            holder.AddChild(picture);
            SetDragPreview(holder);
            return _index;
        }

        public override bool _CanDropData(Vector2 at, Variant data)
        {
            int from = data.AsInt32();
            return Place is { } slot ? from >= 0 && !_locked && _window.SlotFor(_window._client.Inventory[from]) == slot : from < 0;
        }

        public override void _DropData(Vector2 at, Variant data)
        {
            int from = data.AsInt32();
            if (from >= 0) _window.Fit(from);
            else _window.TakeOff((PartSlot)(-1 - from));
        }
    }

    /// <summary>Die Linien von den Feldern zu ihren Stellen an der Waffe.</summary>
    private sealed partial class Lines : Control
    {
        private readonly List<(Vector2 From, Vector2 To)> _drawn = [];

        public void Redraw(GunBuild build, GunView view, Dictionary<PartSlot, Cell> slots)
        {
            _drawn.Clear();
            foreach (var (slot, cell) in slots)
            {
                var (y, z) = Models.SlotPoint(build, slot);
                var to = view.At(0.6f, y, z);
                var from = cell.Position + cell.Size / 2;
                // vom Rand des Felds, nicht aus seiner Mitte
                from.Y += (to.Y > from.Y ? 1 : -1) * cell.Size.Y / 2;
                _drawn.Add((from, to));
            }
            QueueRedraw();
        }

        public override void _Draw()
        {
            foreach (var (from, to) in _drawn)
            {
                DrawLine(from, to, new Color(0.08f, 0.05f, 0.02f, 0.75f), 5);
                DrawLine(from, to, UiTheme.LightSoft, 2);
                DrawRect(new Rect2(to - new Vector2(4, 4), new Vector2(8, 8)), new Color(0.08f, 0.05f, 0.02f, 0.85f));
                DrawRect(new Rect2(to - new Vector2(2, 2), new Vector2(4, 4)), UiTheme.Gold);
            }
        }
    }
}
