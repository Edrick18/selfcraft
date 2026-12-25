using System.Linq;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Werkzeugmaschinen: oben je Rohling ein Reiter, darunter die Programme daraus als Bilder ihrer Teile, dann das gewählte mit allem, was ein Stück kostet und
/// wie lange es dauert. Aufgeschlagen ist, was eingelegt ist oder am Mauszeiger hängt; wovon nichts da ist, das ist blass. Felder für Zutaten sind nur da, wenn
/// das Programm welche braucht.
/// </summary>
public partial class InventoryScreen
{
    private const int ProgramCell = 46, ProgramPicture = 32, ProgramGap = 4, BlankCell = 38; // zwölf Rohlinge der Presse passen in eine Reihe
    private const int ProgramWidth = 9 * (SlotSize + 4) - 12;

    private VBoxContainer _programBox = null!;
    private HFlowContainer _programs = null!, _blanks = null!;
    private Label _programName = null!, _programTime = null!;
    private HBoxContainer _programCost = null!;
    private string _programKey = "";
    private BlockPos _programAt;
    private ushort _blankAuto, _blankTab; // was das Fenster von selbst aufschlägt und was gerade aufgeschlagen ist

    private void BuildPrograms(Control parent)
    {
        _programBox = new VBoxContainer { Visible = false };
        _programBox.AddThemeConstantOverride("separation", 6);
        parent.AddChild(_programBox);
        _blanks = new HFlowContainer();
        _blanks.AddThemeConstantOverride("h_separation", ProgramGap);
        _blanks.AddThemeConstantOverride("v_separation", ProgramGap);
        _programBox.AddChild(_blanks);
        var pit = new PanelContainer();
        pit.AddThemeStyleboxOverride("panel", UiTheme.Pit(6));
        _programBox.AddChild(pit);
        _programs = new HFlowContainer { CustomMinimumSize = new Vector2(ProgramWidth, 0) };
        _programs.AddThemeConstantOverride("h_separation", ProgramGap);
        _programs.AddThemeConstantOverride("v_separation", ProgramGap);
        pit.AddChild(_programs);

        var line = new HBoxContainer();
        line.AddThemeConstantOverride("separation", 10);
        _programBox.AddChild(line);
        _programName = Heading("");
        _programName.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        line.AddChild(_programName);
        _programCost = new HBoxContainer();
        _programCost.AddThemeConstantOverride("separation", 6);
        line.AddChild(_programCost);
        _programTime = SmallNote("");
        _programTime.AutowrapMode = TextServer.AutowrapMode.Off;
        line.AddChild(_programTime);
    }

    private void RefreshPrograms(ContainerMsg? c)
    {
        var tool = c is null ? null : MachineTools.ToolOf(c.Kind);
        _programBox.Visible = tool is not null;
        if (tool is not { } t || c is null)
        {
            _blankAuto = 0; // beim nächsten Öffnen schlägt es wieder von selbst auf
            return;
        }
        var job = MachineTools.JobOf(t, c.Setting);
        var pack = _client.Inventory;
        ushort auto = MachineTools.BlankShown(t, job, c.Slots, _client.Cursor, pack.SelectedStack);
        if (auto != _blankAuto || c.Pos != _programAt) _blankTab = auto;
        (_blankAuto, _programAt) = (auto, c.Pos);
        var blanks = MachineTools.Blanks(t);
        var here = blanks.Select(b => !c.Slots[MachineTools.BlankSlot].IsEmpty && b == job.Blank || Recipes.Accepts(b, _client.Cursor.Id)
                                      || Enumerable.Range(0, pack.Size).Any(i => !pack[i].IsEmpty && Recipes.Accepts(b, pack[i].Id))).ToList();
        string key = $"{t}:{job.Id}:{_blankTab}:{string.Concat(here.Select(h => h ? 1 : 0))}";
        if (key == _programKey) return;
        _programKey = key;
        void Empty(Node box) { foreach (var child in box.GetChildren()) { box.RemoveChild(child); child.QueueFree(); } }
        Empty(_blanks);
        for (int i = 0; i < blanks.Count; i++) _blanks.AddChild(BlankTab(blanks[i], blanks[i] == _blankTab, here[i]));
        Empty(_programs);
        foreach (var j in MachineTools.From(t, _blankTab)) _programs.AddChild(ProgramButton(j, j.Id == job.Id));
        // so hoch wie der größte Reiter: Beim Blättern springt das Fenster nicht
        int columns = (ProgramWidth + ProgramGap) / (ProgramCell + ProgramGap), rows = (blanks.Max(b => MachineTools.From(t, b).Count()) + columns - 1) / columns;
        _programs.CustomMinimumSize = new Vector2(ProgramWidth, rows * (ProgramCell + ProgramGap) - ProgramGap);
        Empty(_programCost);
        _programName.Text = job.Name;
        ProgramItem(job.Blank, job.BlankCount);
        foreach (var part in job.Parts) ProgramItem(part.Item, part.Count);
        var arrow = SmallNote("→");
        arrow.AddThemeFontSizeOverride("font_size", 20);
        _programCost.AddChild(arrow);
        ProgramItem(job.Output, job.Count);
        _programTime.Text = $"{Machining.Seconds(t, job):0.#} s";
    }

    private Control ProgramButton(MachiningJob job, bool chosen) =>
        PictureButton(job.Output, ProgramCell, job.Name, chosen, 1, () => _client.ContainerSetting(SettingKey.MachineProgram, job.Id));

    /// <summary>Reiter eines Rohlings; blass, wenn man keinen hat.</summary>
    private Control BlankTab(ushort blank, bool open, bool here) =>
        PictureButton(Pictured(blank), BlankCell, Recipes.IngredientName(blank), open, here ? 1 : 0.4f, () => ShowBlank(blank));

    /// <summary>Einen Reiter aufschlagen, wie mit einem Klick (auch für den Probelauf).</summary>
    public void ShowBlank(ushort blank)
    {
        _blankTab = blank;
        RefreshPrograms(_client.Container);
    }

    /// <summary>Für den Probelauf: der aufgeschlagene Rohling und die Programme, die gerade zur Wahl stehen.</summary>
    public (ushort Blank, int Programs) ProgramsShown => (_blankTab, _programs.GetChildCount());

    private static Control PictureButton(ushort item, int size, string name, bool chosen, float alpha, System.Action press)
    {
        var cell = new Panel { CustomMinimumSize = new Vector2(size, size), MouseFilter = Control.MouseFilterEnum.Stop, TooltipText = name };
        var normal = chosen ? CellSelectedStyle : CellStyle;
        cell.AddThemeStyleboxOverride("panel", normal);
        cell.AddChild(ItemPicture(item, size, alpha));
        cell.MouseEntered += () => cell.AddThemeStyleboxOverride("panel", CellHoverStyle);
        cell.MouseExited += () => cell.AddThemeStyleboxOverride("panel", normal);
        cell.GuiInput += ev =>
        {
            if (ev is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
            cell.AcceptEvent();
            press();
        };
        return cell;
    }

    /// <summary>„Jeder Stamm“ hat kein eigenes Bild.</summary>
    private static ushort Pictured(ushort item) => item == Recipes.AnyLog ? BlockIds.Log : item;

    private void ProgramItem(ushort item, int count)
    {
        var box = new HBoxContainer { TooltipText = Recipes.IngredientName(item), MouseFilter = Control.MouseFilterEnum.Stop };
        box.AddThemeConstantOverride("separation", 2);
        if (count > 1) box.AddChild(SmallNote($"{count}×"));
        var picture = ItemPicture(Pictured(item), ProgramPicture);
        picture.CustomMinimumSize = new Vector2(ProgramPicture, ProgramPicture);
        box.AddChild(picture);
        _programCost.AddChild(box);
    }

    /// <summary>Zutatenfelder nur, wenn das Programm eine Zutat braucht oder noch etwas darin liegt.</summary>
    private void ShowProgramSlots(ContainerMsg c)
    {
        if (MachineTools.ToolOf(c.Kind) is not { } tool) return;
        var job = MachineTools.JobOf(tool, c.Setting);
        for (int i = MachineTools.PartSlot; i < MachineTools.OutSlot && i < _containerCells.Count; i++)
            _containerCells[i].Visible = i - MachineTools.PartSlot < job.Parts.Length || i < c.Slots.Length && !c.Slots[i].IsEmpty;
    }

    private static string ToolProgressWord(ContainerMsg c) =>
        MachineTools.ToolOf(c.Kind) is not { } tool ? "" : tool == MachineTool.CasePress ? "Pressen"
            : (MachineTools.JobOf(tool, c.Setting).Ops & Machining.Info(tool).Ops & MachiningOp.Turn) != 0 ? "Drehen" : "Fräsen";
}
