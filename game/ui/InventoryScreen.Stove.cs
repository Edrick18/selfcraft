using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Net;
using Selfcraft.Core.Painting;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Teil des Inventarfensters für die Kochherde (<see cref="Stoves"/>): je Kochstelle eine Reihe mit „Garen“, den Feldern im Gefäß,
/// Pfeil mit Fortschritt und „Fertig“, darunter Flamme und Brennstoff, beim Dampfherd und Elektroherd statt dessen, ob Dampf oder Strom kommt. Temperaturband
/// und Zustandszeile teilt es sich mit den Öfen (InventoryScreen.Furnace); dort steht auch, was der Server über den Herd sagt (was er
/// sich gemerkt hat, worauf er wartet, ob Kraft fehlt). Welcher Herd offen ist, sagt der Block: Er bestimmt, wie viele Kochstellen zu
/// sehen sind und ob er ein eigenes Feuer hat.
/// </summary>
public partial class InventoryScreen
{
    /// <summary>Breite der vier Felder „Im Gefäß“ samt Abständen; so bleiben die Reihen auch ohne Topf gleich breit.</summary>
    private const int ContentsWidth = Stoves.ContentSlots * SlotSize + (Stoves.ContentSlots - 1) * 4;

    private sealed record PotRow(HBoxContainer Row, HBoxContainer In, Label Caption, HBoxContainer Contents,
        PaintedArrow Arrow, Label Word, HBoxContainer Out);

    private VBoxContainer _stoveBox = null!;
    private readonly PotRow[] _potRows = new PotRow[2];
    private HBoxContainer _stoveFire = null!, _stoveFuel = null!, _stoveSteam = null!;
    private FlameGauge _stoveFlame = null!;
    private SteamGauge _steamCloud = null!;
    private Label _steamHead = null!;
    private StoveKind? _shownStation;

    /// <summary>Der Herd, dessen Fenster offen ist, sonst null (solange der Block fehlt, bleibt der zuletzt gezeigte).</summary>
    private StoveKind? StationOf(ContainerMsg? c) =>
        c is { Kind: ContainerKind.Stove } ? _warmStove ?? Stoves.Of(_client.World.GetBlock(c.Pos)) ?? _shownStation : null;

    /// <summary>Kommt beim Dampfherd Dampf an? Dann steht in der Welt seine „brennende“ Kennung.</summary>
    private bool UnderSteam(ContainerMsg c) => c.Lit || Stoves.IsLit(_client.World.GetBlock(c.Pos));

    private void BuildStove(Control parent)
    {
        _stoveBox = new VBoxContainer { Visible = false };
        _stoveBox.AddThemeConstantOverride("separation", 4);
        parent.AddChild(_stoveBox);
        for (int pot = 0; pot < _potRows.Length; pot++) _potRows[pot] = BuildPotRow(_stoveBox);

        var bottom = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        _stoveBox.AddChild(bottom);

        _stoveFire = new HBoxContainer();
        _stoveFire.AddThemeConstantOverride("separation", 8);
        bottom.AddChild(_stoveFire);
        _stoveFlame = new FlameGauge { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        _stoveFire.AddChild(_stoveFlame);
        _stoveFuel = FlowRow(_stoveFire);

        // Dampfherd: statt Feuer und Brennstoff eine Wolke und „Dampf“ oder „Kein Dampf“; der Elektroherd zeigt hier nur Worte
        _stoveSteam = new HBoxContainer { Visible = false };
        _stoveSteam.AddThemeConstantOverride("separation", 14);
        bottom.AddChild(_stoveSteam);
        _steamCloud = new SteamGauge { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        _stoveSteam.AddChild(_steamCloud);
        _steamHead = new Label { VerticalAlignment = VerticalAlignment.Center };
        _steamHead.AddThemeFontOverride("font", UiFont.Heading);
        _steamHead.AddThemeFontSizeOverride("font_size", 18);
        _stoveSteam.AddChild(_steamHead);
    }

    private static PotRow BuildPotRow(Control parent)
    {
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 12);
        parent.AddChild(row);
        var input = FlowRow(row);

        var group = new VBoxContainer { CustomMinimumSize = new Vector2(ContentsWidth, 0) };
        group.AddThemeConstantOverride("separation", 2);
        row.AddChild(group);
        var caption = SlotCaption("Im Gefäß");
        group.AddChild(caption);
        var contents = FlowRow(group);
        contents.AddThemeConstantOverride("separation", 4);
        var middle = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        middle.AddThemeConstantOverride("separation", 2);
        row.AddChild(middle);
        var arrow = new PaintedArrow { SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
        middle.AddChild(arrow);
        var word = new Label { HorizontalAlignment = HorizontalAlignment.Center, CustomMinimumSize = new Vector2(112, 0) };
        word.AddThemeFontOverride("font", UiFont.Heading);
        middle.AddChild(word);

        var output = FlowRow(row);
        return new PotRow(row, input, caption, contents, arrow, word, output);
    }

    /// <summary>Alles, worin Zellen des Herds liegen (zum Leeren beim Wechsel).</summary>
    private IEnumerable<Control> StoveHosts() =>
        _potRows.SelectMany(r => new Control[] { r.In, r.Contents, r.Out }).Append(_stoveFuel);

    /// <summary>Wohin die Zelle eines Felds am Herd gehört.</summary>
    private Control StoveHost(int slot) =>
        slot == Stoves.FuelSlot ? _stoveFuel
        : Stoves.IsPotInput(slot) ? _potRows[Stoves.PotOf(slot)].In
        : Stoves.IsPotOutput(slot) ? _potRows[Stoves.PotOf(slot)].Out
        : Stoves.IsContent(slot) ? _potRows[Stoves.PotOf(slot)].Contents
        : _flowHidden;

    /// <summary>Nach dem Anlegen der Felder: die Überschrift über den Feldern im Gefäß ersetzt die einzelnen.</summary>
    private void ArrangeStove()
    {
        for (int i = 0; i < _containerCells.Count; i++)
            if (Stoves.IsContent(i) && _containerCells[i].GetChild(0) is Label label) label.Visible = false;
    }

    /// <summary>Bei welchen Temperaturen mit dem, was am Herd liegt, etwas geschieht.</summary>
    private static List<HeatBar.Mark> StoveHeat(ContainerMsg c, int pots)
    {
        var marks = new List<HeatBar.Mark>();
        ItemStack Slot(int i) => i < c.Slots.Length ? c.Slots[i] : ItemStack.Empty;
        void Need(double at, string text)
        {
            if (!marks.Any(m => m.At == at)) marks.Add(new(at, $"{text} {at:0} °C", true));
        }
        for (int pot = 0; pot < pots; pot++)
        {
            ushort input = Slot(Stoves.PotInput(pot)).Id;
            if (Core.Content.Cookware.IsPot(input)) Need(Cooking.PotMinTemperature, "kocht ab");
            else if (Cooking.Single(input) is { Output: not 0 } single) Need(single.MeltPoint, "gart ab");
        }
        return marks;
    }

    /// <summary>Kochstellen, Feuer, Dampf oder Strom, Temperatur und Zustand des Herds neu zeichnen.</summary>
    private void RefreshStove(ContainerMsg c, StoveKind? station)
    {
        ItemStack Slot(int i) => i < c.Slots.Length ? c.Slots[i] : ItemStack.Empty;
        var g = c.Gauges;
        int pots = station?.Pots ?? _potRows.Length;
        bool steam = station is { Steam: true }, electric = station is { Electric: true }, fire = !steam && !electric;
        bool hot = steam ? UnderSteam(c) : c.Lit; // brennt, steht unter Dampf oder heizt mit Strom
        bool embers = fire && !c.Lit && g.Heat == HeatState.Embers;

        _stoveFire.Visible = fire;
        _stoveSteam.Visible = !fire;
        _steamCloud.Visible = steam;
        if (electric)
        {
            // „Bereit“: Strom ist da, aber es steht nichts zu kochen darauf, also braucht er keinen
            _steamHead.Text = hot ? "Heizt mit Strom" : g.Incomplete ? "Kein Strom" : "Bereit";
            _steamHead.AddThemeColorOverride("font_color", hot ? UiTheme.Good : g.Incomplete ? UiTheme.Warn : UiTheme.InkSoft);
        }
        else if (steam)
        {
            _steamCloud.Set(hot);
            _steamHead.Text = hot ? "Dampf" : "Kein Dampf";
            _steamHead.AddThemeColorOverride("font_color", hot ? UiTheme.Good : UiTheme.Warn);
        }
        else
        {
            _stoveFlame.Set(c.Lit, c.Burn, embers);
            _stoveFlame.TooltipText = c.Lit ? "Feuer" : embers ? "Glut" : "Aus";
        }

        for (int pot = 0; pot < _potRows.Length; pot++)
        {
            var row = _potRows[pot];
            row.Row.Visible = pot < pots;
            var input = Slot(Stoves.PotInput(pot));
            float progress = pot == 0 ? c.Progress : g.Progress2;
            string word = Core.Content.Cookware.IsPot(input.Id) ? "Kochen" : "Garen";
            row.Arrow.Set(progress);
            row.Word.Text = progress > 0 ? $"{word} {progress * 100:0} %" : word;
            // die Felder „Im Gefäß“ gibt es wie an der Feuerstelle nur mit Kochtopf (oder solange noch etwas darin liegt)
            bool inside = false;
            for (int i = Stoves.ContentFirst(pot); i < Stoves.ContentFirst(pot) + Stoves.ContentSlots && i < _containerCells.Count; i++)
            {
                _containerCells[i].Visible = pot < pots && (Core.Content.Cookware.IsPot(input.Id) || !Slot(i).IsEmpty);
                inside |= _containerCells[i].Visible;
            }
            row.Caption.Visible = inside;
            row.Contents.Visible = inside;
        }

        var needs = StoveHeat(c, pots);
        _melt.Visible = false;
        ShowHeat(g, needs, electric ? "Strom" : steam ? "Dampf" : "Feuer");

        var lines = SplitInfo(c.Kind, c.Info, 0);
        string head;
        Color tone;
        if (hot)
        {
            if (needs.Count == 0) (head, tone) = (electric ? "Heizt" : steam ? "Unter Dampf" : "Das Feuer brennt", UiTheme.Amber);
            else if (needs.All(n => g.Temperature >= n.At)) (head, tone) = ("Heiß genug", UiTheme.Good);
            else if (g.FireMax > 0 && needs.Any(n => n.At > g.FireMax))
                (head, tone) = (electric ? "Dafür wird er nicht heiß genug" : steam ? "Der Dampf wird dafür nicht heiß genug" : "Dieses Feuer wird nicht heiß genug", UiTheme.Warn);
            else (head, tone) = ("Heizt noch auf", UiTheme.Amber);
        }
        else if (!fire) (head, tone) = (g.Temperature > Heat.Ambient + 20 ? "Kühlt ab" : "Kalt", UiTheme.InkSoft);
        else if (embers) (head, tone) = (station is { Closed: true } ? "Die Glut hält warm" : "Glut", UiTheme.Amber);
        else (head, tone) = (Slot(Stoves.FuelSlot).IsEmpty ? "Aus – Brennstoff fehlt" : "Aus", UiTheme.InkSoft);

        lines.RemoveAll(line => string.Equals(line, head, System.StringComparison.OrdinalIgnoreCase) // nicht zweimal „Unter Dampf“
            || electric && line == "kein Strom"); // steht schon unter den Töpfen
        ShowState(head, tone, lines, broken: false);
    }
}

/// <summary>Dampfwolke für den Dampfherd: mit Kreide gemalt und mit Schwaden, solange Dampf kommt, sonst nur umrissen.</summary>
public partial class SteamGauge : Control
{
    private const int Wide = 28, High = 24;
    private static ImageTexture? _cloud, _outline;
    private bool _on;

    public SteamGauge()
    {
        CustomMinimumSize = new Vector2(Wide, High) * PaintedBox.Pixel;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public void Set(bool on)
    {
        if (on == _on) return;
        _on = on;
        QueueRedraw();
    }

    public override void _Draw()
    {
        _cloud ??= PaintedBox.Texture(Meters.Steam(Wide, High, true, 3), fine: false);
        _outline ??= PaintedBox.Texture(Meters.Steam(Wide, High, false, 3), fine: false);
        DrawTextureRect(_on ? _cloud : _outline, new Rect2(((Size - CustomMinimumSize) / 2).Round(), CustomMinimumSize), false);
    }
}
