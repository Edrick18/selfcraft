using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Nebenfenster: weitere offene Behälter neben dem Inventar, jeder in einem eigenen kleinen Fenster, das man am Titelbrett verschiebt. Jede Art Behälter
/// merkt sich ihren Platz. Auch das große Fenster lässt sich verschieben; solange das niemand getan hat, macht es links Platz. Die Gegenstandsliste
/// weicht, solange etwas daneben offen ist: Sonst lägen zwei Truhen schon auf dem Gepäck.
/// </summary>
public partial class InventoryScreen
{
    private const string MainWindow = "inventory";
    private const float SideGap = 8, SideFrame = 36; // Abstand der Fenster; Rahmen eines Nebenfensters links und rechts zusammen

    private sealed class SideView
    {
        public required FloatingWindow Window;
        public required GridContainer Grid;
        public required Label Info;
        public readonly List<SlotView> Slots = [];
        public ContainerMsg? Shown;
        public bool Placed; // hat seinen Platz, seit es offen ist
    }

    private readonly SideView[] _sides = new SideView[SideWindows.Max];
    private Control _center = null!; // hält den großen Rahmen in der Mitte des freien Platzes; seine Lage ist die Verschiebung
    private Vector2? _mainShare;     // vom Spieler gewählt (Anteil des freien Platzes), sonst in der Mitte
    private Vector2 _placedIn;       // Bildgröße, für die die Nebenfenster hingestellt sind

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
            var info = new Label { Visible = false };
            info.AddThemeFontSizeOverride("font_size", 15);
            info.AddThemeColorOverride("font_color", UiTheme.Gold);
            window.Body.AddChild(info);
            var grid = new GridContainer { SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
            grid.AddThemeConstantOverride("h_separation", 4);
            grid.AddThemeConstantOverride("v_separation", 4);
            window.Body.AddChild(grid);
            window.Closed = () => _client.CloseSide(n);
            window.Moved = share => { if (_sides[n].Shown is { } c) GameSettings.PlaceWindow(c.Kind.ToString(), share); };
            window.GuiInput += e => { if (e is InputEventMouseButton { Pressed: true }) window.MoveToFront(); };
            _sides[i] = new SideView { Window = window, Grid = grid, Info = info };
        }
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
                (v.Shown, v.Placed) = (null, false);
                continue;
            }
            if (v.Shown is not { } was || was.Kind != c.Kind || was.Pos != c.Pos || was.Slots.Length != c.Slots.Length || was.Label != c.Label) FillSide(i, v, c);
            v.Shown = c;
            v.Info.Text = c.Info;
            v.Info.Visible = c.Info.Length > 0;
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
        v.Placed = false;
        for (int i = 0; i < c.Slots.Length; i++) v.Slots.Add(MakeSlot(v.Grid, SideWindows.Area(side), i));
        var (title, block) = TitleOf(c);
        v.Window.SetTitle(title, block == 0 ? null : BlockMaterials.Icon(block));
        v.Window.MoveToFront();
    }

    private IEnumerable<SlotView> SideSlots() => _sides.Where(v => v.Shown is not null).SelectMany(v => v.Slots);

    private ItemStack SideStack(int side, int slot) => side >= 0 && _client.Sides[side] is { } c && slot < c.Slots.Length ? c.Slots[slot] : ItemStack.Empty;

    /// <summary>Welches Nebenfenster an dieser Stelle zuoberst liegt, sonst −1. Sie liegen immer über dem großen Fenster und der Liste.</summary>
    private int SideAt(Vector2 at)
    {
        int best = -1;
        for (int i = 0; i < _sides.Length; i++)
            if (_sides[i].Window.Visible && _sides[i].Window.GetGlobalRect().HasPoint(at) && (best < 0 || _sides[i].Window.GetIndex() > _sides[best].Window.GetIndex())) best = i;
        return best;
    }

    /// <summary>Liegt dieses Feld an der Stelle frei, oder ist ein anderes Fenster davor?</summary>
    private bool OnTop(SlotView v, Vector2 at) => SideWindows.Of(v.Area) == SideAt(at);

    // ---------------- Platz ----------------

    /// <summary>So viel Breite gehört rechts der Gegenstandsliste.</summary>
    private float ListRoom => _listPanel.Visible ? ListWidth + ListGap : 0;

    /// <summary>Spalten eines Nebenfensters: so breit, wie neben dem großen Fenster Platz ist, aber nie schmaler als vier.</summary>
    private int ColumnsFor(int slots)
    {
        int columns = slots <= 4 ? Math.Max(1, slots) : slots <= 16 ? 4 : slots <= 24 ? 6 : 8;
        float free = _root.Size.X - _frame.GetGlobalRect().Size.X - 3 * SideGap - SideFrame;
        return Math.Min(columns, Math.Max(4, (int)((free + 4) / (SlotSize + 4))));
    }

    /// <summary>Neue Fenster hinstellen und alle im Bild halten.</summary>
    private void PlaceSides()
    {
        bool alone = !Array.Exists(_sides, v => v.Window.Visible);
        if (_listPanel.Visible != alone)
        {
            _listPanel.Visible = alone;
            (_center.OffsetLeft, _center.OffsetRight) = (0, -ListRoom - 8);
        }
        bool anew = _placedIn != _root.Size;
        _placedIn = _root.Size;
        foreach (var v in _sides)
        {
            int columns = ColumnsFor(v.Slots.Count);
            if (!v.Window.Visible || v.Grid.Columns == columns) continue;
            v.Grid.Columns = columns;
            anew = true;
        }
        if (anew) foreach (var v in _sides) v.Placed = false; // andere Maße: alle neu hinstellen
        foreach (var v in _sides)
        {
            if (!v.Window.Visible) continue;
            v.Window.Size = v.Window.GetCombinedMinimumSize();
            if (!v.Placed) Place(v);
            v.Window.KeepInView();
        }
    }

    /// <summary>
    /// Dorthin, wo diese Art zuletzt stand, sonst links. Ist dort besetzt, wird die Stelle neben, über oder unter den anderen gesucht, die am wenigsten vom
    /// großen Fenster zudeckt; Raster und Gepäck zählen dabei mehr als die Figur.
    /// </summary>
    private void Place(SideView v)
    {
        var window = v.Window;
        var (size, view, main) = (window.Size, _root.Size, _frame.GetGlobalRect());
        var saved = GameSettings.WindowPlace(v.Shown!.Kind.ToString());
        if (saved is { } share) window.Share = share;
        else window.Position = new Vector2(SideGap, main.Position.Y);
        window.KeepInView();
        v.Placed = true;
        var others = _sides.Where(o => o != v && o.Window.Visible && o.Placed).Select(o => new Rect2(o.Window.Position, o.Window.Size)).ToList();
        var (home, last) = (window.Position, view - size - SideGap * Vector2.One);
        bool Free(Vector2 at) => at.X >= SideGap && at.Y >= SideGap && at.X <= last.X + 0.5f && at.Y <= last.Y + 0.5f
            && !others.Exists(o => o.Grow(SideGap / 2).Intersects(new Rect2(at, size)));
        if (saved is not null && Free(home)) return;

        var left = _leftColumn.GetGlobalRect();
        float middle = Math.Max(SideGap, (view.X - ListRoom - SideGap - main.Size.X) / 2); // so steht das große Fenster ohne Nebenfenster
        float Covered(Vector2 at)
        {
            var me = new Rect2(at, size);
            var there = main;
            if (_mainShare is null) // es weicht noch aus
                there.Position = new Vector2(Math.Clamp(LeftTaken(others.Append(me), middle), middle, Math.Max(middle, RightmostMain)), main.Position.Y);
            var pack = new Rect2(there.Position + left.Position - main.Position, left.Size);
            return me.Intersection(there).Area + 4 * me.Intersection(pack).Area;
        }
        var xs = others.SelectMany(o => new[] { o.Position.X, o.End.X + SideGap, o.Position.X - size.X - SideGap }).Append(home.X).Append(SideGap).Append(last.X).Distinct().ToList();
        var ys = others.SelectMany(o => new[] { o.Position.Y, o.End.Y + SideGap, o.Position.Y - size.Y - SideGap }).Append(home.Y).Append(SideGap).Append(last.Y).Distinct();
        var spots = ys.SelectMany(y => xs.Select(x => new Vector2(x, y))).Where(Free).ToList();
        window.Position = spots.Count > 0
            ? spots.OrderBy(at => MathF.Round(Covered(at))).ThenBy(at => at.DistanceSquaredTo(home)).First()
            : home + others.Count * 24 * Vector2.One;
    }

    /// <summary>Bis wohin die Nebenfenster den Platz links brauchen; was rechts von <paramref name="middle"/> beginnt, zählt nicht.</summary>
    private static float LeftTaken(IEnumerable<Rect2> windows, float middle) =>
        windows.Where(r => r.Position.X < middle).Select(r => r.End.X + SideGap).DefaultIfEmpty(0).Max();

    /// <summary>Das große Fenster dorthin rücken, wohin es der Spieler geschoben hat; sonst steht es in der Mitte und macht Nebenfenstern links Platz.</summary>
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
        else
        {
            float taken = LeftTaken(_sides.Where(v => v.Window.Visible).Select(v => new Rect2(v.Window.Position, v.Window.Size)), home.X);
            shift.X = Math.Clamp(taken - home.X, 0, Math.Max(0, right - home.X));
        }
        if (right < SideGap) shift.X = 0;
        if (free.Y < 0) shift.Y = 0;
        _center.Position = shift;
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
        }
    }
}
