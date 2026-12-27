using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Net;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Teil des Inventarfensters für den Rüstungsständer (Rüstungs-Baukasten): je Stelle eine Reihe mit den Schichten Polster, Kette und
/// außen, in der Kopfreihe dahinter Visier und Zier; nach Kopf, Körper und Beinen zusammengefasst, jede Gruppe mit ihrem Knopf zum
/// Verbinden; daneben die Vorschau dessen, was auf dem Ständer steckt, darunter der Knopf zum Flicken und das Feld zum Zerlegen.
/// Was zum Mauszeiger passt oder verdeckt ist, ist an den Feldern zu sehen.
/// </summary>
public partial class InventoryScreen
{
    private const int StandSlot = 46;

    private static readonly ArmorPiece[] StandZones = [ArmorPiece.Helmet, ArmorPiece.Chest, ArmorPiece.Legs];

    /// <summary>Wie ein Feld des Ständers gerade markiert ist.</summary>
    private enum StandMark
    {
        None,
        Fits,    // dahin gehört, was am Mauszeiger hängt
        Blocked, // dahin gehörte es, geht aber gerade nicht
        Covered, // etwas liegt darüber
        Other,   // nicht das Feld für das Teil am Mauszeiger
    }

    private HBoxContainer _standBox = null!;
    private readonly HBoxContainer[] _standRows = new HBoxContainer[ArmorParts.Spots];
    private HBoxContainer _standWhole = null!;
    private readonly Button[] _combine = new Button[3];
    private Button _repair = null!;
    private string _repairTip = ""; // Text unter der Maus am Knopf „Flicken“
    private FigureView _standFigure = null!;
    private Label _standSum = null!; // Schutz je Schadensart von allem, was am Ständer steckt

    private void BuildStand(Control parent)
    {
        const int pad = 5, nameWidth = 104, gap = 4;
        _standBox = new HBoxContainer { Visible = false, Alignment = BoxContainer.AlignmentMode.Center };
        _standBox.AddThemeConstantOverride("separation", 14);
        parent.AddChild(_standBox);
        var table = new VBoxContainer();
        table.AddThemeConstantOverride("separation", 5);
        _standBox.AddChild(table);

        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", gap);
        table.AddChild(head);
        head.AddChild(new Control { CustomMinimumSize = new Vector2(pad + nameWidth, 0) });
        // je Schicht eine Spalte, dahinter Visier und Zier; deren Felder gibt es nur in der Kopfreihe
        string[] columns = [.. Enum.GetValues<ArmorLayer>().Select(ArmorParts.LayerName),
            ArmorParts.SpotName(ArmorSpot.Visor), ArmorParts.SpotName(ArmorSpot.Crest)];
        foreach (var column in columns)
        {
            var caption = SlotCaption(column);
            caption.AddThemeFontSizeOverride("font_size", 12);
            caption.CustomMinimumSize = new Vector2(StandSlot, 0);
            head.AddChild(caption);
        }
        int rowWidth = columns.Length * StandSlot + (columns.Length - 1) * gap; // so breit ist auch eine Reihe ohne Visier und Zier

        foreach (var zone in StandZones)
        {
            var pit = new PanelContainer();
            pit.AddThemeStyleboxOverride("panel", UiTheme.Pit(pad));
            table.AddChild(pit);
            var group = new HBoxContainer();
            group.AddThemeConstantOverride("separation", 10);
            pit.AddChild(group);
            var rows = new VBoxContainer();
            rows.AddThemeConstantOverride("separation", 3);
            group.AddChild(rows);
            foreach (var spot in ArmorParts.SpotsOf(zone).Where(x => !ArmorParts.OnHelm(x)))
            {
                var row = new HBoxContainer();
                row.AddThemeConstantOverride("separation", gap);
                rows.AddChild(row);
                var name = new Label
                {
                    Text = ArmorParts.SpotName(spot), CustomMinimumSize = new Vector2(nameWidth, 0), VerticalAlignment = VerticalAlignment.Center,
                };
                name.AddThemeFontSizeOverride("font_size", 14);
                row.AddChild(name);
                var slots = new HBoxContainer { CustomMinimumSize = new Vector2(rowWidth, 0) };
                slots.AddThemeConstantOverride("separation", gap);
                row.AddChild(slots);
                _standRows[(int)spot] = slots;
            }

            int value = (int)zone;
            var combine = SmallButton($"{ArmorRules.SlotName(value)} verbinden", () => _client.ContainerSetting(SettingKey.ArmorCombine, value));
            combine.CustomMinimumSize = new Vector2(150, 34);
            combine.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            ShowSewingKit(combine);
            _combine[value] = combine;
            group.AddChild(combine);
        }

        var side = new VBoxContainer();
        side.AddThemeConstantOverride("separation", 6);
        _standBox.AddChild(side);
        // was auf dem Ständer steckt, an einer Figur; mit gehaltener Maustaste drehbar
        _standFigure = new FigureView(GameSettings.Look)
        {
            CustomMinimumSize = new Vector2(190, 240), SizeFlagsVertical = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Stop,
        };
        _standFigure.GuiInput += e =>
        {
            if (e is InputEventMouseMotion m && (m.ButtonMask & MouseButtonMask.Left) != 0) _standFigure.Turn(m.Relative.X * 0.012f);
        };
        side.AddChild(_standFigure);
        // wie die Zeilen neben der Figur im Inventar: eine Zeile je Schadensart; die Figur gibt dafür den Platz her (sie füllt, was frei ist)
        _standSum = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        _standSum.AddThemeFontSizeOverride("font_size", 13);
        side.AddChild(_standSum);
        _repair = SmallButton("Flicken", () => _client.ContainerSetting(SettingKey.ArmorRepair, 0));
        _repair.CustomMinimumSize = new Vector2(150, 34);
        _repair.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        ShowSewingKit(_repair);
        side.AddChild(_repair);
        _standWhole = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        side.AddChild(_standWhole);
    }

    /// <summary>Das Bild des Nähzeugs auf einem Knopf: dafür braucht es welches.</summary>
    private static void ShowSewingKit(Button button)
    {
        button.Icon = BlockMaterials.Icon(ItemIds.SewingKit);
        button.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
        button.AddThemeConstantOverride("icon_max_width", 20);
    }

    /// <summary>Alles, worin Zellen des Ständers liegen (zum Leeren beim Wechsel).</summary>
    private IEnumerable<Control> StandHosts() => _standRows.Where(r => r is not null).Append(_standWhole);

    /// <summary>Wohin die Zelle eines Felds am Ständer gehört.</summary>
    private Control StandHost(int slot)
    {
        if (slot == ArmorParts.WholeSlot) return _standWhole;
        var spot = ArmorParts.SpotOfSlot(slot); // Visier und Zier stehen in der Kopfreihe
        return _standRows[(int)(ArmorParts.OnHelm(spot) ? ArmorSpot.Helm : spot)];
    }

    /// <summary>Nach dem Anlegen der Felder: die Spaltenköpfe ersetzen die Beschriftung der einzelnen Felder.</summary>
    private void ArrangeStand()
    {
        for (int i = 0; i < ArmorParts.PartSlots && i < _containerCells.Count; i++)
            if (_containerCells[i].GetChild(0) is Label label) label.Visible = false;
    }

    /// <summary>Markierungen, Knöpfe und Vorschau neu zeichnen.</summary>
    private void RefreshStand(ContainerMsg c)
    {
        var slots = c.Slots;
        if (slots.Length < ArmorParts.StandSlots || _containerSlots.Count < ArmorParts.StandSlots) return;
        var held = _client.Cursor;
        var part = held.IsEmpty ? null : ArmorParts.Info(held.Id);
        for (int i = 0; i < ArmorParts.PartSlots; i++)
        {
            bool covered = ArmorParts.Covered(slots, i);
            var mark = StandMark.None;
            if (part is not null)
            {
                if (i != ArmorParts.Slot(part.Spot, part.Layer)) mark = StandMark.Other;
                else
                {
                    var fit = ArmorParts.CanPlace(slots, held.Id);
                    // liegt dort schon eines und nichts darüber, tauscht der Klick, wenn das neue Teil auch ohne das alte passt
                    bool ok = fit == ArmorFit.Ok || fit == ArmorFit.Occupied && !covered && held.Count == 1 && FitsInPlaceOfOld(slots, i, held.Id);
                    mark = ok ? StandMark.Fits : StandMark.Blocked;
                }
            }
            else if (covered) mark = StandMark.Covered;
            MarkStandSlot(_containerSlots[i], mark);
        }

        // Zerlegen: ein ganzes Stück passt, wenn alle Felder seiner Teile frei sind
        var whole = held.IsEmpty ? [] : ArmorParts.Of(held, _client.Builds);
        var split = whole.Count == 0 ? part is null ? StandMark.None : StandMark.Other
            : ArmorParts.Split([.. slots], whole) ? StandMark.Fits : StandMark.Blocked;
        MarkStandSlot(_containerSlots[ArmorParts.WholeSlot], split);

        bool kit = _client.Inventory.CountOf(ItemIds.SewingKit) > 0;
        foreach (var zone in StandZones) _combine[(int)zone].Disabled = !kit || ArmorParts.PartsOfZone(slots, zone).Length == 0;

        var cost = ArmorParts.RepairCost(slots.Take(ArmorParts.PartSlots));
        _repair.Disabled = !kit || cost.Count == 0;
        _repairTip = RepairTip(cost, kit);

        _standFigure.Wear([], [.. slots.Take(ArmorParts.PartSlots).Where(s => !s.IsEmpty)]);
        _standSum.Text = ArmorText.StandText(slots);
    }

    /// <summary>Was das Flicken aller Teile am Ständer kostet und wie viel davon im Inventar liegt.</summary>
    private string RepairTip(Dictionary<ushort, int> cost, bool kit)
    {
        var lines = new List<string> { "Flicken" };
        foreach (var (item, units) in cost)
            lines.Add($"{units} × {ItemRegistry.Get(item).Name} · du hast {ArmorParts.RepairChoices(item).Sum(id => _client.Inventory.CountOf(id))}");
        if (cost.Count == 0) lines.Add("Nichts abgenutzt");
        else if (!kit) lines.Add("Nähzeug fehlt");
        return string.Join("\n", lines);
    }

    /// <summary>Text unter der Maus, wenn sie auf dem Knopf „Flicken“ liegt (auch gesperrt), sonst leer.</summary>
    private string StandTip(Vector2 mouse) => _repair.IsVisibleInTree() && _repair.GetGlobalRect().HasPoint(mouse) ? _repairTip : "";

    /// <summary>Passt das Teil, wenn das Feld <paramref name="slot"/> geleert wird? (Wie der Server beim Tauschen prüft.)</summary>
    private static bool FitsInPlaceOfOld(IReadOnlyList<ItemStack> slots, int slot, ushort partId)
    {
        var copy = slots.ToArray();
        copy[slot] = ItemStack.Empty;
        return ArmorParts.CanPlace(copy, partId) == ArmorFit.Ok;
    }

    private static void MarkStandSlot(SlotView v, StandMark mark)
    {
        v.Mark = mark;
        v.Base = mark switch
        {
            StandMark.Fits => UiTheme.SlotSelected,
            StandMark.Blocked => UiTheme.SlotMissing,
            StandMark.Covered => UiTheme.SlotEmpty,
            _ => SlotStyle,
        };
        v.Panel.AddThemeStyleboxOverride("panel", v.Base);
        v.Panel.Modulate = mark switch
        {
            StandMark.Covered => new Color(0.6f, 0.6f, 0.6f),
            StandMark.Other => new Color(1, 1, 1, 0.4f),
            _ => Colors.White,
        };
    }

    // ---------------- Probelauf ----------------

    /// <summary>Für den Probelauf: die Markierung eines Felds am Ständer (None, Fits, Blocked, Covered, Other).</summary>
    public string StandMarkForProbe(int slot) => _containerSlots[slot].Mark.ToString();

    public bool CombineEnabledForProbe(ArmorPiece zone) => !_combine[(int)zone].Disabled;

    /// <summary>Für den Probelauf: den Knopf zum Verbinden drücken; falsch, wenn er gesperrt ist.</summary>
    public bool PressCombineForProbe(ArmorPiece zone)
    {
        if (_combine[(int)zone].Disabled) return false;
        _combine[(int)zone].EmitSignal(BaseButton.SignalName.Pressed);
        return true;
    }

    public bool RepairEnabledForProbe => !_repair.Disabled;

    /// <summary>Für den Probelauf: den Knopf zum Flicken drücken; falsch, wenn er gesperrt ist.</summary>
    public bool PressRepairForProbe()
    {
        if (_repair.Disabled) return false;
        _repair.EmitSignal(BaseButton.SignalName.Pressed);
        return true;
    }

    /// <summary>Für den Probelauf: die Mitte des Knopfs zum Flicken.</summary>
    public Vector2 RepairCenterForProbe => _repair.GetGlobalRect().GetCenter();

    /// <summary>Für den Probelauf: ob ein Feld des geöffneten Blocks den Balken der Abnutzung zeigt.</summary>
    public bool ContainerWearForProbe(int slot) => _containerSlots[slot].Wear.Visible;

    /// <summary>Für den Probelauf: wo der Text unter der Maus liegt.</summary>
    public Rect2 TooltipRectForProbe => _tooltip.GetGlobalRect();

    /// <summary>Für den Probelauf: die Mitte eines Felds des geöffneten Blocks.</summary>
    public Vector2 ContainerSlotCenterForProbe(int slot) => _containerSlots[slot].Panel.GetGlobalRect().GetCenter();

    /// <summary>Für den Probelauf: die Vorschau am Ständer, null wenn gerade keine zu sehen ist.</summary>
    public FigureView? StandFigure => _standFigure.IsVisibleInTree() ? _standFigure : null;

    /// <summary>Für den Probelauf: der Text unter der Maus und die Werte neben der Figur.</summary>
    public string TooltipForProbe => _tooltip.Visible ? _tooltip.Text : "";

    public string ArmorTextForProbe => _armorLabel.Text;

    /// <summary>Für den Probelauf: die Zeilen zum Schutz von allem, was am Ständer steckt.</summary>
    public string StandTextForProbe => _standSum.Text;

    /// <summary>Für den Probelauf: wo die Zeilen neben der Figur auf dem Bild liegen (samt Verkleinerung des Fensters).</summary>
    public Rect2 ArmorTextRectForProbe => OnScreen(_armorLabel);

    /// <summary>Für den Probelauf: wo die Zeilen zum Schutz am Ständer auf dem Bild liegen, leer wenn der Ständer nicht offen ist.</summary>
    public Rect2 StandTextRectForProbe => _standSum.IsVisibleInTree() ? OnScreen(_standSum) : default;

    /// <summary>Das Rechteck eines Elements auf dem Bild, auch wenn das Fenster verkleinert ist.</summary>
    private static Rect2 OnScreen(Control c)
    {
        var xform = c.GetGlobalTransform();
        var corner = xform * Vector2.Zero;
        return new Rect2(corner, Vector2.Zero).Expand(xform * c.Size);
    }
}
