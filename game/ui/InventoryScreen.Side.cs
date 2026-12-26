using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Language;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Nebenfenster: weitere offene Behälter neben dem Inventar, jeder in einem eigenen kleinen Fenster, das man am Titelbrett verschiebt. Jede Art Behälter
/// merkt sich ihren Platz. Auch das große Fenster lässt sich verschieben. Was niemand verschoben hat, sucht sich eine freie Stelle
/// (<see cref="WindowSpots"/>), damit weder Gepäck noch Charakterfenster verdeckt sind. Die Gegenstandsliste weicht, solange ein Behälter daneben offen
/// ist; neben dem Charakterfenster bleibt sie, wenn alles hinpasst.
/// </summary>
public partial class InventoryScreen
{
    private const string MainWindow = "inventory";
    private const float SideGap = WindowSpots.Gap;

    /// <summary>So hoch stehen Schnellleiste, Leben und Sättigung (<see cref="Hud"/>) am unteren Bildrand.</summary>
    private const float VitalsRoom = 92;

    private sealed class SideView
    {
        public required FloatingWindow Window;
        public required GridContainer Grid;
        public required Label Info;
        public required StoreRow Tools;
        public readonly List<SlotView> Slots = [];
        public ContainerMsg? Shown;
        public (float X, float Y)? Share; // vom Spieler gewählter Platz (Anteil des freien Bilds)
        public bool Wish;                 // er stammt vom letzten Mal: gilt nur, wenn dort nichts steht
        public bool Placed;               // hat seinen Platz, seit es offen ist
        public (int Columns, Vector2 Size)[] Sizes = []; // je Spaltenzahl die Größe, breiteste zuerst; leer: noch nicht gemessen
        public int SizeAt;
    }

    private readonly SideView[] _sides = new SideView[SideWindows.Max];
    private Control _center = null!; // hält den großen Rahmen in der Mitte des freien Platzes; seine Lage ist die Verschiebung
    private Vector2? _mainShare;     // vom Spieler gewählt (Anteil des freien Platzes), sonst in der Mitte
    private bool _rearrange;         // ein Fenster ist dazugekommen, weg oder anders groß
    private (Vector2 View, Vector2 Need, Vector2 Own) _placedFor; // Maße, für die alles hingestellt ist: Bild, großes Fenster, Charakterfenster
    private float _shrink = 1;       // so klein werden alle Fenster zusammen, damit sie nebeneinander passen
    private Vector2 _mainSpot;       // linke obere Ecke des großen Fensters, solange etwas daneben offen ist

    private void BuildSides()
    {
        var host = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        host.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(host);
        _root.GuiInput += ClickBeside; // InventoryScreen.Mouse.cs
        for (int i = 0; i < _sides.Length; i++)
        {
            int n = i;
            var window = new FloatingWindow { Visible = false };
            host.AddChild(window);
            var info = new Label { Visible = false, ClipText = true }; // macht das Fenster nicht breiter, bricht stattdessen um (InfoLines)
            info.AddThemeFontSizeOverride("font_size", 15);
            info.AddThemeColorOverride("font_color", UiTheme.Gold);
            window.Body.AddChild(info);
            var grid = new GridContainer { SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
            grid.AddThemeConstantOverride("h_separation", 4);
            grid.AddThemeConstantOverride("v_separation", 4);
            window.Body.AddChild(grid);
            var tools = BuildStoreRow(SideWindows.Area(n), narrow: true);
            window.Body.AddChild(tools.Box);
            window.Closed = () => _client.CloseSide(n);
            window.Moved = share =>
            {
                if (_sides[n].Shown is not { } c) return;
                StayWhereMoved(_sides[n]);
                GameSettings.PlaceWindow(c.Kind.ToString(), share);
            };
            window.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true }) window.MoveToFront(); };
            _sides[i] = new SideView { Window = window, Grid = grid, Info = info, Tools = tools };
        }
        BuildCharacter(host); // InventoryScreen.Character.cs
    }

    /// <summary>Name und Bild eines einfachen Behälters.</summary>
    private static (string Title, ushort Block) TitleOf(ContainerMsg c)
    {
        if (Bags.Is(c.Kind) && Bags.Of((ushort)c.Setting) is { } bag) return (bag.Name, bag.Id);
        ushort block = c.Kind switch
        {
            ContainerKind.Cart => ItemIds.Cart,
            ContainerKind.MineCart => ItemIds.MineCart,
            ContainerKind.BoatHold => Array.Find(Boats.All, b => b.Name == c.Label)?.Item ?? 0,
            _ => TitleBlock(c.Kind),
        };
        return (c.Label.Length > 0 ? c.Kind == ContainerKind.BoatHold ? c.Label : $"{ContainerRules.Title(c.Kind)}: {c.Label}" : ContainerRules.Title(c.Kind), block);
    }

    private void RefreshSides()
    {
        for (int i = 0; i < _sides.Length; i++)
        {
            var (v, c) = (_sides[i], _client.Sides[i]);
            v.Window.Visible = c is not null;
            if (c is null)
            {
                if (v.Shown is not null) _rearrange = true;
                (v.Shown, v.Placed, v.Share) = (null, false, null);
                continue;
            }
            if (v.Shown is not { } was || was.Kind != c.Kind || was.Pos != c.Pos || was.Slots.Length != c.Slots.Length || was.Label != c.Label) FillSide(i, v, c);
            if (v.Shown?.Info != c.Info)
            {
                if (Array.Exists(v.Sizes, s => InfoLines(v, c.Info, s.Columns).Text.Count('\n') != InfoLines(v, v.Shown?.Info ?? "", s.Columns).Text.Count('\n')) || v.Info.Visible != c.Info.Length > 0)
                    v.Sizes = []; // eine Zeile mehr oder weniger: neu messen
                SetInfo(v, c.Info, v.Grid.Columns);
                v.Info.Visible = c.Info.Length > 0;
            }
            v.Shown = c;
            var use = Bags.All.FirstOrDefault(b => b.Container == c.Kind)?.Use ?? BagUse.Any;
            for (int n = 0; n < v.Slots.Count; n++)
            {
                Show(v.Slots[n], c.Slots[n]);
                Dye(v.Slots[n], use);
            }
        }
    }

    private void FillSide(int side, SideView v, ContainerMsg c)
    {
        _drag.RemoveAll(v.Slots.Contains);
        foreach (var child in v.Grid.GetChildren()) { v.Grid.RemoveChild(child); child.QueueFree(); }
        v.Slots.Clear();
        if (v.Shown is not { } was || was.Kind != c.Kind || was.Pos != c.Pos) // ein anderer Behälter: dorthin, wo diese Art zuletzt stand
            (v.Share, v.Wish) = (GameSettings.WindowPlace(c.Kind.ToString()) is { } share ? (share.X, share.Y) : null, true);
        (v.Placed, v.Sizes) = (false, []);
        for (int i = 0; i < c.Slots.Length; i++) v.Slots.Add(MakeSlot(v.Grid, SideWindows.Area(side), i));
        ShowStoreRow(v.Tools, c.Kind);
        var (title, block) = TitleOf(c);
        v.Window.SetTitle(title, block == 0 ? null : BlockMaterials.Icon(block));
        v.Window.MoveToFront();
    }

    private IEnumerable<SlotView> SideSlots() => _sides.Where(v => v.Shown is not null).SelectMany(v => v.Slots);

    private ItemStack SideStack(int side, int slot) => side >= 0 && _client.Sides[side] is { } c && slot < c.Slots.Length ? c.Slots[slot] : ItemStack.Empty;

    /// <summary>Welches schwebende Fenster (Behälter oder Charakter) an dieser Stelle zuoberst liegt. Sie liegen immer über dem großen Fenster und der Liste.</summary>
    private FloatingWindow? FloatAt(Vector2 at)
    {
        FloatingWindow? best = null;
        foreach (var window in _sides.Select(v => v.Window).Append(_character))
            if (window.Visible && window.GetGlobalRect().HasPoint(at) && (best is null || window.GetIndex() > best.GetIndex())) best = window;
        return best;
    }

    /// <summary>Liegt dieses Feld an der Stelle frei, oder ist ein anderes Fenster davor?</summary>
    private bool OnTop(SlotView v, Vector2 at) =>
        FloatAt(at) == (v.Area is SlotArea.Armor or SlotArea.OffHand ? _character : SideWindows.Of(v.Area) is >= 0 and var side ? _sides[side].Window : null);

    // ---------------- Platz ----------------

    /// <summary>So viel Breite gehört rechts der Gegenstandsliste.</summary>
    private float ListRoom => _listPanel.Visible ? ListWidth + ListGap : 0;

    /// <summary>
    /// Die Zeile über den Feldern, an den Punkten umgebrochen, wenn sie bei so vielen Spalten nicht in eine passt. Ist dann noch eine Zeile zu breit, wird die
    /// übersetzte an den Wortzwischenräumen umgebrochen; <c>Said</c> sagt, dass sie nicht noch einmal übersetzt werden darf.
    /// </summary>
    private static (string Text, bool Said) InfoLines(SideView v, string info, int columns)
    {
        var (font, size) = (v.Info.GetThemeFont("font"), v.Info.GetThemeFontSize("font_size"));
        float room = columns * (SlotSize + 4) - 4;
        bool Fits(string line) => font.GetStringSize(line, HorizontalAlignment.Left, -1, size).X <= room;
        if (Fits(Lang.Say(info))) return (info, false);
        string split = info.Replace(" · ", "\n");
        string[] lines = Lang.Say(split).Split('\n');
        return lines.All(Fits) ? (split, false) : (string.Join('\n', lines.Select(l => Wrap(l, Fits))), true);
    }

    /// <summary>So umgebrochen, dass keine Zeile zu breit ist, solange jedes Wort für sich passt. Eine Einheit bleibt bei ihrer Zahl.</summary>
    private static string Wrap(string text, Func<string, bool> fits)
    {
        const char glue = '\u0001';
        string done = "", line = "";
        foreach (var word in text.Replace(" %", glue + "%").Replace(" °", glue + "°").Replace(" W ", glue + "W ").Split(' '))
        {
            string longer = line.Length == 0 ? word : $"{line} {word}";
            if (line.Length == 0 || fits(longer.Replace(glue, ' '))) line = longer;
            else (done, line) = (done + line + "\n", word);
        }
        return (done + line).Replace(glue, ' ');
    }

    private static void SetInfo(SideView v, string info, int columns)
    {
        var (text, said) = InfoLines(v, info, columns);
        v.Info.AutoTranslateMode = said ? Node.AutoTranslateModeEnum.Disabled : Node.AutoTranslateModeEnum.Inherit;
        v.Info.Text = text;
    }

    private static void SetColumns(SideView v, int columns)
    {
        v.Grid.Columns = columns;
        SetInfo(v, v.Shown?.Info ?? "", columns);
    }

    /// <summary>Wie groß das Fenster mit so breitem und mit schmalerem Raster ist, bis hinunter zu vier Spalten.</summary>
    private static void Measure(SideView v)
    {
        int most = WindowSpots.SideColumns(v.Slots.Count);
        v.Sizes = [.. Enumerable.Range(0, Math.Max(1, most - 3)).Select(less =>
        {
            SetColumns(v, most - less);
            return (most - less, v.Window.GetCombinedMinimumSize());
        })];
        v.SizeAt = Math.Min(v.SizeAt, v.Sizes.Length - 1);
        SetColumns(v, v.Sizes[v.SizeAt].Columns);
    }

    /// <summary>Allen offenen Fenstern ihren Platz geben, sobald sich etwas geändert hat; beim Ziehen mit der Maus weicht nichts aus.</summary>
    private void PlaceSides()
    {
        bool boxes = Array.Exists(_sides, v => v.Window.Visible);
        bool list = _mainOpen && !boxes && (!_characterOpen || FitsBesideList());
        if (_listPanel.Visible != list)
        {
            _listPanel.Visible = list;
            (_center.OffsetLeft, _center.OffsetRight) = (0, -ListRoom - 8);
            _rearrange = true;
        }
        if (!boxes && !_characterOpen)
        {
            (_shrink, _rearrange) = (1, false);
            return;
        }
        foreach (var v in _sides)
        {
            if (!v.Window.Visible || v.Sizes.Length > 0) continue;
            Measure(v);
            _rearrange = true;
        }
        var now = (_root.Size, _mainOpen ? _frame.GetCombinedMinimumSize() : Vector2.Zero, _characterOpen ? _character.GetCombinedMinimumSize() : Vector2.Zero);
        if (!_rearrange && now == _placedFor) return;
        bool resized = _placedFor.View != _root.Size;
        (_rearrange, _placedFor) = (false, now);
        Arrange(resized);
    }

    private void Arrange(bool resized)
    {
        var (view, need, own) = _placedFor;
        SideView[] open = [.. _sides.Where(v => v.Window.Visible)];
        if (open.Length == 0)
        {
            ArrangeCharacter(view, need, own); // InventoryScreen.Character.cs
            return;
        }
        SideWindow Side(SideView v) => new([.. v.Sizes.Select(s => (s.Size.X, s.Size.Y))], v.Share, v.Wish,
            v.Placed && !resized ? (new ScreenRect(v.Window.Position.X, v.Window.Position.Y, v.Window.Shown.X, v.Window.Shown.Y), v.SizeAt) : null);
        ScreenRect Part(Control c)
        {
            var (rect, frame) = (c.GetGlobalRect(), _frame.GetGlobalRect());
            var at = (rect.Position - frame.Position) / _frame.Scale;
            return new(at.X, at.Y, rect.Size.X / _frame.Scale.X, rect.Size.Y / _frame.Scale.Y);
        }
        var main = new MainWindow(need.X, need.Y, FrameFits(need), _mainShare is { } share ? (share.X, share.Y) : null,
            [.. new Control[] { _leftColumn }.Where(c => c.IsVisibleInTree()).Select(Part)]);
        List<SideWindow> boxes = [.. open.Select(Side)];
        if (_characterOpen) // es hat nur eine Größe und steht in der Liste zuletzt
            boxes.Add(new([(own.X, own.Y)], _characterShare, _characterWish,
                _characterPlaced && !resized ? (new ScreenRect(_character.Position.X, _character.Position.Y, _character.Shown.X, _character.Shown.Y), 0) : null));
        var plan = WindowSpots.Arrange(view.X, view.Y, main, boxes, _shrink);
        (_shrink, _mainSpot) = (plan.Scale, new Vector2(plan.MainX, plan.MainY));
        if (_characterOpen)
        {
            var (at, _, chosen) = plan.Sides[^1];
            if (!chosen) _characterShare = null;
            (_characterWish, _characterPlaced) = (false, true);
            _character.Show(own, plan.Scale);
            _character.Position = new Vector2(at.X, at.Y);
            _character.KeepInView();
        }
        for (int i = 0; i < open.Length; i++)
        {
            var (v, (at, size, chosen)) = (open[i], plan.Sides[i]);
            if (!chosen) v.Share = null;
            (v.Wish, v.Placed, v.SizeAt) = (false, true, size);
            SetColumns(v, v.Sizes[size].Columns);
            v.Window.Show(v.Sizes[size].Size, plan.Scale);
            v.Window.Position = new Vector2(at.X, at.Y);
            v.Window.KeepInView();
        }
    }

    /// <summary>Der Spieler hat es verschoben: Dort bleibt es, auch wenn weitere Fenster dazukommen.</summary>
    private static void StayWhereMoved(SideView v) => (v.Share, v.Wish) = ((v.Window.Share.X, v.Window.Share.Y), false);

    /// <summary>Das große Fenster dorthin rücken, wohin es der Spieler geschoben hat; sonst steht es in der Mitte und macht Nebenfenstern Platz.</summary>
    private void PlaceMain()
    {
        var rect = _frame.GetGlobalRect();
        var home = rect.Position - _center.Position;
        var (free, right) = (MainFree, RightmostMain);
        var shift = Vector2.Zero;
        if (_mainShare is { } share)
        {
            var at = SideGap * Vector2.One + free.Max(Vector2.Zero) * share;
            shift = new Vector2(Math.Min(at.X, right), at.Y) - home;
        }
        else if (_characterOpen || Array.Exists(_sides, v => v.Window.Visible))
        {
            // Auch neben Nebenfenstern rückt es hoch, solange dort keins liegt
            shift = _mainSpot - home;
            var lifted = new Rect2(_mainSpot.X, _mainSpot.Y - Lift(_mainSpot.Y), rect.Size);
            if (!_sides.Select(v => v.Window).Append(_character).Any(w => w.Visible && w.GetGlobalRect().Intersects(lifted))) shift.Y = lifted.Position.Y - home.Y;
        }
        // Ein hohes Fenster rückt nach oben, soweit Platz ist, damit Leben und Sättigung darunter frei bleiben
        else shift.Y = -Lift(home.Y);
        if (right < SideGap) shift.X = 0;
        if (free.Y < 0) shift.Y = 0;
        // Nicht über Position: Ist der Rahmen größer als sein Platz (kleines Bild), schriebe die seine Übergröße in die Abstände, und er säße auch im großen Bild zu tief
        (_center.OffsetLeft, _center.OffsetTop, _center.OffsetRight, _center.OffsetBottom) = (shift.X, shift.Y, shift.X - ListRoom - 8, shift.Y);

        float Lift(float top) => Math.Clamp(top + rect.Size.Y + SideGap - (_root.Size.Y - VitalsRoom), 0, Math.Max(0, top - SideGap));
    }

    /// <summary>So viel Platz bleibt im ganzen Bild neben dem großen Fenster. Die Liste zählt nicht mit, damit es beim Aus- und Einblenden nicht springt.</summary>
    private Vector2 MainFree => _root.Size - 2 * SideGap * Vector2.One - _frame.GetGlobalRect().Size;

    /// <summary>Weiter rechts läge das große Fenster auf der Liste.</summary>
    private float RightmostMain => _root.Size.X - ListRoom - SideGap - _frame.GetGlobalRect().Size.X;

    /// <summary>Am Titelbrett des großen Fensters ziehen.</summary>
    private void MoveMain(Vector2 at)
    {
        var free = MainFree;
        var share = new Vector2(Math.Min(at.X, RightmostMain), at.Y) - SideGap * Vector2.One;
        _mainShare = new Vector2(free.X > 0 ? share.X / free.X : 0, free.Y > 0 ? share.Y / free.Y : 0).Clamp(Vector2.Zero, Vector2.One);
    }

    private void LetMainMove(Control plate)
    {
        _mainShare = GameSettings.WindowPlace(MainWindow);
        FloatingWindow.Drag(plate, () => _frame.GetGlobalRect().Position, MoveMain, () => { if (_mainShare is { } share) GameSettings.PlaceWindow(MainWindow, share); });
    }

    // ---------------- Für den Probelauf ----------------

    /// <summary>Wo die offenen Nebenfenster stehen.</summary>
    public List<(ContainerKind Kind, Rect2 Rect)> SidesForProbe => [.. _sides.Where(v => _root.Visible && v.Window.Visible && v.Shown is not null).Select(v => (v.Shown!.Kind, v.Window.GetGlobalRect()))];

    /// <summary>Wo Gepäck und Charakterfenster liegen: Darüber soll von selbst nichts stehen.</summary>
    public (Rect2 Pack, Rect2 Character) DearForProbe => (_leftColumn.GetGlobalRect(), CharacterRectForProbe);

    /// <summary>Die Mitte eines Felds in einem Nebenfenster.</summary>
    public Vector2 SideSlotForProbe(int window, int slot) => _sides[window].Slots[slot].Panel.GetGlobalRect().GetCenter();

    /// <summary>Ein Fenster verschieben wie mit der Maus: das Nebenfenster <paramref name="window"/> oder (−1) das große.</summary>
    public void MoveForProbe(int window, Vector2 to)
    {
        if (window < 0) MoveMain(to);
        else
        {
            _sides[window].Window.Position = to;
            _sides[window].Window.KeepInView();
            StayWhereMoved(_sides[window]);
        }
    }
}
