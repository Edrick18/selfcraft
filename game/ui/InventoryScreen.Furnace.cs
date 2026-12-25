using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Teil des Inventarfensters für Öfen und Maschinen: der Vorgang als Bilderreihe (Eingaben, darunter Flamme und Brennstoff, Pfeil mit
/// Fortschritt, Ergebnis), darunter das Temperaturband mit der nötigen Hitze und eine kurze Zustandszeile. Die Werte kommen aus der
/// Nachricht des Servers; Temperatur und Schmelze stehen dort nur als Text in <see cref="ContainerMsg.Info"/> und werden hier gelesen.
/// </summary>
public partial class InventoryScreen
{
    /// <summary>Anordnung der Felder: oben links die Eingaben, der Brennstoff unter der Flamme, rechts vom Pfeil das Ergebnis.</summary>
    private sealed record Flow(int[] In, int[] Out, int Fuel = -1, bool Arrow = true, ushort Ghost = 0);

    private static Flow? FlowOf(ContainerKind kind) => kind switch
    {
        ContainerKind.Campfire => new([ContainerRules.InputSlot, 4, 5, 6, 7], [ContainerRules.OutputSlot], ContainerRules.FuelSlot),
        ContainerKind.Smelter => new([1, 2, 3, 4], [ContainerRules.SmelterMoldSlot, ContainerRules.SmelterOutputSlot], ContainerRules.FuelSlot),
        ContainerKind.Bloomery => new(ContainerRules.InputSlots(kind), [ContainerRules.OutputSlot], ContainerRules.FuelSlot),
        ContainerKind.Forge => new([ContainerRules.ForgeHeatSlot, Casting.CrucibleSlot, 4, 5, 6, 7], [], ContainerRules.FuelSlot, Arrow: false),
        ContainerKind.Cementation => new([ContainerRules.CementPackSlot, 2, 3, 4, 5], [], ContainerRules.FuelSlot, Ghost: ItemIds.BlisterSteel),
        ContainerKind.CokeOven => new([], [ContainerRules.CokeSlot], ContainerRules.FuelSlot),
        ContainerKind.BlastFurnace => new([.. ContainerRules.InputSlots(kind), ContainerRules.BlastFluxSlot], [ContainerRules.OutputSlot, ContainerRules.BlastSlagSlot],
            ContainerRules.FuelSlot),
        ContainerKind.Finery => new([ContainerRules.InputSlot], [ContainerRules.OutputSlot], ContainerRules.FuelSlot),
        ContainerKind.Oven => new([], [1, 2, 3, 4], Baking.FuelSlot),
        ContainerKind.SteamEngine or ContainerKind.SteamBoiler => new([], [], ContainerRules.FuelSlot, Arrow: false),
        ContainerKind.MineLoco => new([], [], 0, Arrow: false),
        ContainerKind.Mill or ContainerKind.Sawmill or ContainerKind.WireDrawer or ContainerKind.StampMill => new([ContainerRules.MachineInSlot], [ContainerRules.MachineOutSlot]),
        ContainerKind.ElectricFurnace => new([.. ContainerRules.InputSlots(kind), ContainerRules.MachineExtraSlot], [ContainerRules.MachineOutSlot]),
        ContainerKind.SolderRobot => new([Soldering.BoardSlot, Soldering.ChipSlot, Soldering.TinSlot], [Soldering.OutSlot]),
        ContainerKind.Lathe or ContainerKind.CasePress or ContainerKind.MillingMachine or ContainerKind.MachiningCenter => new([.. Enumerable.Range(MachineTools.BlankSlot, MachineTools.OutSlot)], [MachineTools.OutSlot, MachineTools.SwarfSlot]),
        _ => null,
    };

    private PanelContainer _process = null!, _stateCard = null!;
    private HBoxContainer _flowRow = null!; // die ganze Bilderreihe; am Herd steht stattdessen dessen Aufbau (InventoryScreen.Stove)
    private HBoxContainer _flowTop = null!, _flowFuel = null!, _flowOut = null!, _heatRow = null!;
    private VBoxContainer _flowLeft = null!, _flowMiddle = null!;
    private readonly List<(Control Box, int[] Slots)> _groups = new(); // Felder unter einer gemeinsamen Überschrift
    private Control _flowHidden = null!;
    private Control? _vesselGap;
    private FlameGauge _flame = null!;
    private PaintedArrow _arrow = null!;
    private Label _arrowText = null!, _heatNow = null!, _stateHead = null!, _stateText = null!;
    private HeatBar _heat = null!;
    private FillBar _melt = null!;
    private readonly List<(int Slot, FillBar Bar)> _bake = new();
    private static readonly Color MeltCopper = new("b4592f"), MeltTin = new("97958c"), MeltBronze = new("ab7a33");

    private void BuildProcess(Control parent)
    {
        _process = new PanelContainer { Visible = false, Theme = UiTheme.Paper, CustomMinimumSize = new Vector2(9 * (SlotSize + 4) + 16, 0) };
        _process.AddThemeStyleboxOverride("panel", UiTheme.Parchment(14));
        parent.AddChild(_process);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 7);
        _process.AddChild(box);

        var flow = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        flow.AddThemeConstantOverride("separation", 22);
        box.AddChild(flow);
        _flowRow = flow;
        BuildStove(box);

        _flowLeft = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        _flowLeft.AddThemeConstantOverride("separation", 4);
        flow.AddChild(_flowLeft);
        _flowTop = FlowRow(_flowLeft);
        _flame = new FlameGauge { SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
        _flowLeft.AddChild(_flame);
        _flowFuel = FlowRow(_flowLeft);

        _flowMiddle = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        _flowMiddle.AddThemeConstantOverride("separation", 2);
        flow.AddChild(_flowMiddle);
        _arrow = new PaintedArrow { SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
        _flowMiddle.AddChild(_arrow);
        _arrowText = new Label { HorizontalAlignment = HorizontalAlignment.Center, CustomMinimumSize = new Vector2(104, 0) };
        _arrowText.AddThemeFontOverride("font", UiFont.Heading);
        _flowMiddle.AddChild(_arrowText);

        _flowOut = FlowRow(flow);
        _flowOut.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        _flowHidden = new Control { Visible = false };
        box.AddChild(_flowHidden);

        _melt = new FillBar(0, 30);
        box.AddChild(_melt);

        _heatRow = new HBoxContainer();
        _heatRow.AddThemeConstantOverride("separation", 10);
        box.AddChild(_heatRow);
        _heatNow = new Label { CustomMinimumSize = new Vector2(96, 0), VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Right };
        _heatNow.AddThemeFontOverride("font", UiFont.Heading);
        _heatNow.AddThemeFontSizeOverride("font_size", 22);
        _heatRow.AddChild(_heatNow);
        _heat = new HeatBar();
        _heatRow.AddChild(_heat);

        _stateCard = new PanelContainer();
        _stateCard.AddThemeStyleboxOverride("panel", UiTheme.Card(10));
        box.AddChild(_stateCard);
        var state = new VBoxContainer();
        state.AddThemeConstantOverride("separation", 2);
        _stateCard.AddChild(state);
        _stateHead = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _stateHead.AddThemeFontOverride("font", UiFont.Heading);
        _stateHead.AddThemeFontSizeOverride("font_size", 18);
        state.AddChild(_stateHead);
        _stateText = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _stateText.AddThemeFontSizeOverride("font_size", 14);
        state.AddChild(_stateText);
    }

    private static HBoxContainer FlowRow(Control parent)
    {
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 6);
        parent.AddChild(row);
        return row;
    }

    /// <summary>Alle Felder und Zutaten aus der Bilderreihe entfernen (beim Wechsel der Blockart).</summary>
    private void ClearFlow()
    {
        foreach (var host in new Control[] { _flowTop, _flowFuel, _flowOut, _flowHidden }.Concat(StoveHosts()).Concat(StandHosts()).Concat(CrafterHosts()).Concat(IceboxHosts()))
            foreach (var child in host.GetChildren()) { host.RemoveChild(child); child.QueueFree(); }
        _vesselGap = null;
        _bake.Clear();
        _groups.Clear();
    }

    /// <summary>Wohin die Zelle eines Felds gehört.</summary>
    private Control FlowHost(Flow flow, int slot) =>
        slot == flow.Fuel ? _flowFuel : flow.In.Contains(slot) ? _flowTop : flow.Out.Contains(slot) ? _flowOut : _flowHidden;

    /// <summary>Nach dem Anlegen der Felder: Reihenfolge, Lücken, Backbalken und das Schattenbild des Ergebnisses.</summary>
    private void ArrangeFlow(ContainerKind kind, Flow flow)
    {
        for (int i = 0; i < flow.In.Length; i++) _flowTop.MoveChild(_containerCells[flow.In[i]], i);
        // Feuerstelle und Esse: eine Lücke trennt „Garen“ oder „Erhitzen“ vom Gefäß und seinem Inhalt
        if (kind is ContainerKind.Campfire or ContainerKind.Forge)
        {
            _vesselGap = new Control { CustomMinimumSize = new Vector2(10, 0) };
            _flowTop.AddChild(_vesselGap);
            _flowTop.MoveChild(_vesselGap, 1);
        }
        if (kind == ContainerKind.Oven)
            foreach (int slot in flow.Out)
            {
                var bar = new FillBar(SlotSize, 18) { SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
                _containerCells[slot].AddChild(bar);
                _bake.Add((slot, bar));
            }
        if (flow.Ghost != 0)
        {
            var cell = new VBoxContainer();
            cell.AddThemeConstantOverride("separation", 2);
            cell.AddChild(SlotCaption(ItemRegistry.Get(flow.Ghost).Name));
            var panel = new Panel { CustomMinimumSize = new Vector2(SlotSize, SlotSize), SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
            panel.AddThemeStyleboxOverride("panel", UiTheme.Slot);
            panel.AddChild(new TextureRect
            {
                Texture = BlockMaterials.Icon(flow.Ghost), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, TextureFilter = BlockMaterials.IconFilter(BlockMaterials.Icon(flow.Ghost)),
                Position = new Vector2(8, 8), Size = new Vector2(SlotSize - 16, SlotSize - 16), Modulate = new Color(1, 1, 1, 0.55f),
                MouseFilter = Control.MouseFilterEnum.Ignore,
            });
            cell.AddChild(panel);
            _flowOut.AddChild(cell);
        }
        _flame.Visible = flow.Fuel >= 0;
        _flowFuel.Visible = flow.Fuel >= 0;
        _flowLeft.Visible = flow.Fuel >= 0 || flow.In.Length > 0;
        _flowMiddle.Visible = flow.Arrow;
        _flowOut.Visible = flow.Out.Length > 0 || flow.Ghost != 0;
        GroupCaptions(kind, _flowTop, flow.In);
        GroupCaptions(kind, _flowOut, flow.Out);
    }

    /// <summary>Nebeneinander liegende Felder mit derselben Beschriftung („Im Tiegel“) bekommen eine gemeinsame Überschrift.</summary>
    private void GroupCaptions(ContainerKind kind, HBoxContainer row, int[] slots)
    {
        for (int from = 0, to; from < slots.Length; from = to)
        {
            string label = ContainerRules.SlotLabel(kind, slots[from]);
            for (to = from + 1; to < slots.Length && ContainerRules.SlotLabel(kind, slots[to]) == label; to++) { }
            if (to - from < 2 || label.Length == 0) continue;
            var box = new VBoxContainer();
            box.AddThemeConstantOverride("separation", 2);
            box.AddChild(SlotCaption(label));
            var cells = new HBoxContainer();
            cells.AddThemeConstantOverride("separation", 6);
            box.AddChild(cells);
            int at = _containerCells[slots[from]].GetIndex();
            foreach (int i in slots[from..to])
            {
                _containerCells[i].GetChild<Label>(0).Visible = false;
                row.RemoveChild(_containerCells[i]);
                cells.AddChild(_containerCells[i]);
            }
            row.AddChild(box);
            row.MoveChild(box, at);
            _groups.Add((box, slots[from..to]));
        }
    }

    private static Label SlotCaption(string text)
    {
        var l = new Label { Text = text, HorizontalAlignment = HorizontalAlignment.Center };
        l.AddThemeFontSizeOverride("font_size", 13);
        return l;
    }

    private static string ProgressWord(ContainerKind kind, ContainerMsg c) => kind switch
    {
        ContainerKind.Campfire => c.Slots[ContainerRules.InputSlot].Id switch
        {
            ItemIds.CookingPot => "Kochen",
            ItemIds.Crucible or ItemIds.CrucibleMolten => "Schmelzen",
            _ => "Garen",
        },
        ContainerKind.PitKiln => "Brennen",
        ContainerKind.Barrel => "Reifen",
        ContainerKind.Smelter => "Schmelzen",
        ContainerKind.Bloomery => "Verhütten",
        ContainerKind.Cementation => "Zementieren",
        ContainerKind.Mill => "Mahlen",
        ContainerKind.Sawmill => "Sägen",
        ContainerKind.StampMill => "Zerstoßen",
        ContainerKind.TripHammer => "Hämmern",
        ContainerKind.WireDrawer => "Ziehen",
        ContainerKind.ElectricFurnace => "Schmelzen",
        ContainerKind.Battery or ContainerKind.Charger => "Ladung",
        ContainerKind.Generator or ContainerKind.Motor or ContainerKind.SolarPanel => "Leistung",
        ContainerKind.SolderRobot => "Löten",
        ContainerKind.Lathe or ContainerKind.CasePress or ContainerKind.MillingMachine or ContainerKind.MachiningCenter => ToolProgressWord(c),
        ContainerKind.BlastFurnace => "Verhütten",
        ContainerKind.Finery => "Frischen",
        ContainerKind.CokeOven => "Verkoken",
        ContainerKind.Oven => "Backen",
        _ => "Schmieden",
    };

    // ---------------- Zustand ----------------

    /// <summary>Bei welchen Temperaturen mit dem, was darin liegt, etwas geschieht.</summary>
    private static List<HeatBar.Mark> NeededHeat(ContainerMsg c)
    {
        var marks = new List<HeatBar.Mark>();
        void Need(double at, string text) => marks.Add(new(at, $"{text} {at:0} °C", true));
        ItemStack Slot(int i) => i < c.Slots.Length ? c.Slots[i] : ItemStack.Empty;
        void Crucible()
        {
            var content = Enumerable.Range(Casting.ContentFirst, Casting.ContentSlots).Select(Slot).ToList();
            var charge = Casting.Mix(content);
            if (charge.Units > 0 && charge.Ok) Need(charge.MeltTemperature, "schmilzt bei");
            else if (charge.Units == 0 && Casting.PyriteIn(content) > 0) Need(Casting.SulfurFrom, "Schwefel ab");
        }
        switch (c.Kind)
        {
            case ContainerKind.Campfire:
                var input = Slot(ContainerRules.InputSlot);
                if (input.Id == ItemIds.Crucible) Crucible();
                else if (input.Id == ItemIds.CookingPot) Need(Cooking.PotMinTemperature, "kocht ab");
                else if (Cooking.Single(input.Id) is { Output: not 0 } single) Need(single.MeltPoint, "gart ab");
                break;
            case ContainerKind.Forge:
                var heated = Slot(ContainerRules.ForgeHeatSlot);
                if (Hardening.HoldsHeat(heated.Id)) // fertiges Werkzeug: zum Abschrecken oder zum Anlassen
                {
                    if (Hardening.WantsTemper(heated)) { Need(Hardening.TemperFrom, "läuft an ab"); Need(Hardening.SoftenFrom, "wieder weich ab"); }
                    else if (Hardening.Hardenable(heated.Id)) { Need(Hardening.QuenchFrom, "abschrecken ab"); Need(Hardening.QuenchTo, "reißt ab"); }
                }
                else if (!heated.IsEmpty && Forging.HeatMetal(heated.Id) is { } metal) Need(Forging.WorkableFrom(metal), $"{Forging.WorkWord(metal)} ab");
                if (Slot(Casting.CrucibleSlot).Id == ItemIds.Crucible) Crucible();
                break;
            case ContainerKind.Cementation: Need(Smithing.CementMinTemperature, "Blasenstahl ab"); break;
            case ContainerKind.CokeOven: Need(Smithing.CokeMinTemperature, "Koks ab"); break;
            case ContainerKind.BlastFurnace: Need(Mechanics.BlastWorkTemperature, "Roheisen ab"); break;
            case ContainerKind.Finery: Need(Mechanics.FineryWorkTemperature, "frischt ab"); break;
            case ContainerKind.Oven:
                Need(Baking.BakeTemperature, "backt ab");
                if (c.Slots.Skip(Baking.FirstSlot).Any(Hardening.WantsTemper)) Need(Hardening.SoftenFrom, "Werkzeug wird weich ab");
                break;
        }
        return marks;
    }

    /// <summary>
    /// Aus der Zustandszeile des Servers nur, was gerade ist: Was Balken oder Knöpfe schon zeigen und Mengenregeln (die stehen im
    /// Lexikon) fallen weg.
    /// </summary>
    private static List<string> SplitInfo(ContainerKind kind, string body, int fluxLeft)
    {
        var lines = new List<string>();
        foreach (var raw in body.Split(new[] { " · ", "\n" }, StringSplitOptions.RemoveEmptyEntries))
        {
            string part = raw.Replace("Gebläse: Kraft:", "Gebläsekraft:");
            if (kind == ContainerKind.Oven && part.StartsWith("Backt:")) continue; // zeigen die Balken unter den Broten
            if (kind == ContainerKind.Smelter && part.StartsWith("Schmelze:"))
            {
                // Was darin ist, steht im Balken; hier bleiben nur Warnungen wie „zu wenig Zinn für Bronze“
                lines.AddRange(part.Split(" – ").Skip(1));
                continue;
            }
            if (kind is ContainerKind.BlastFurnace or ContainerKind.CokeOven && part.StartsWith("Je ")) continue;
            if (kind == ContainerKind.Finery && part.StartsWith("Ziel ")) continue; // zeigt der gedrückte Knopf
            if (kind == ContainerKind.Bloomery && part.StartsWith("Kamin steht.")) part = "Kamin steht.";
            lines.Add(part);
        }
        if (kind == ContainerKind.BlastFurnace && fluxLeft > 0 && !lines.Any(l => l.Contains("Zuschlag")))
            lines.Add($"Zuschlag reicht noch für {fluxLeft} Roheisen.");
        return lines;
    }

    /// <summary>Bilderreihe, Temperatur und Zustand neu zeichnen.</summary>
    private void RefreshProcess(ContainerMsg c, Flow flow)
    {
        var kind = c.Kind;
        ItemStack Slot(int i) => i < c.Slots.Length ? c.Slots[i] : ItemStack.Empty;
        bool fire = ContainerRules.HasFire(kind) || kind == ContainerKind.Campfire;
        bool embers = kind == ContainerKind.Campfire && _client.World.GetBlock(c.Pos) == BlockIds.CampfireEmbers;
        // Der Koksofen verbraucht keine Scheite: brennt er, lodert die Flamme ganz
        float burn = kind == ContainerKind.CokeOven && c.Burn <= 0 ? 1 : c.Burn;
        _flame.Set(c.Lit, burn, embers);
        _flame.TooltipText = c.Lit ? "Feuer" : embers ? "Glut" : "Aus";

        float progress = c.Progress;
        if (kind == ContainerKind.Oven)
        {
            var raw = flow.Out.Select(Slot).Where(s => !s.IsEmpty && Baking.Bakes(s.Id)).ToList();
            progress = raw.Count == 0 ? 0 : (float)raw.Average(s => Baking.Percent(s) / 100.0);
            ShowBakeBars(Slot);
        }
        // Tiegel in der Feuerstelle: wie weit er geschmolzen ist
        if (kind == ContainerKind.Campfire && Slot(ContainerRules.InputSlot).Id is ItemIds.Crucible or ItemIds.CrucibleMolten)
            progress = c.Gauges.Melted;
        // Überschrift nur, wenn von ihren Feldern eines zu sehen ist
        foreach (var (box, slots) in _groups) box.Visible = slots.Any(i => _containerCells[i].Visible);
        _arrow.Set(progress);
        _arrowText.Text = progress > 0 ? $"{ProgressWord(kind, c)}\n{progress * 100:0} %" : ProgressWord(kind, c);
        if (_vesselGap is not null)
            _vesselGap.Visible = Enumerable.Range(Casting.ContentFirst, Casting.ContentSlots).Any(i => i < _containerCells.Count && _containerCells[i].Visible)
                                 || kind == ContainerKind.Forge;

        // Zahlen und Zustand: kommen als Felder vom Server, nicht aus dem Text der Zeile
        string info = c.Info;
        var g = c.Gauges;
        double heat = g.Temperature;
        double fireMax = g.FireMax;
        bool afterheat = g.Heat == HeatState.Afterheat, glowing = g.Heat == HeatState.Embers;
        bool broken = g.Incomplete;

        var needs = g.Heat != HeatState.None ? NeededHeat(c) : new List<HeatBar.Mark>();
        ShowHeat(g, needs);

        // Schmelzofen: wie viel Metall im Ofen steht und wie viel die Form braucht
        _melt.Visible = kind == ContainerKind.Smelter;
        if (_melt.Visible)
        {
            var metals = new List<(int Units, string Name)>();
            if (g.MeltCopper > 0) metals.Add((g.MeltCopper, "Kupfer"));
            if (g.MeltTin > 0) metals.Add((g.MeltTin, "Zinn"));
            if (g.MeltBronze > 0) metals.Add((g.MeltBronze, "Bronze"));
            int units = g.MeltUnits;
            float full = g.MeltCapacity > 0 ? g.MeltCapacity : 24;
            var color = g.MeltBronze > 0 || metals.Count > 1 ? MeltBronze : g.MeltTin > 0 ? MeltTin : MeltCopper;
            string holds = units == 0 ? "Schmelze leer" : "Schmelze: " + string.Join(", ", metals.Select(m => $"{m.Units} {m.Name}"));
            _melt.Set(units / full, $"{holds}  ·  {units} von {full:0} Einheiten" + (g.MeltCost > 0 ? $"  ·  Form braucht {g.MeltCost}" : ""),
                color, g.MeltCost > 0 ? g.MeltCost / full : -1);
        }

        if (kind == ContainerKind.MineLoco)
        {
            ShowLoco(c); // InventoryScreen.Wagon.cs
            return;
        }
        var lines = SplitInfo(kind, info, c.Setting2);
        string head;
        Color tone;
        bool noFuel = !c.Lit && flow.Fuel >= 0 && Slot(flow.Fuel).IsEmpty;
        if (broken) (head, tone) = ("Noch nicht betriebsbereit", UiTheme.Warn);
        else if (!fire) // Maschinen an Achsen und der Elektroofen
        {
            (head, tone) = ("", UiTheme.Ink);
        }
        else if (kind == ContainerKind.Oven && c.Lit) (head, tone) = ("Das Feuer heizt den Ofen", UiTheme.Amber);
        else if (kind == ContainerKind.Oven && afterheat) (head, tone) = ("Die Nachhitze backt", UiTheme.Good);
        else if (c.Lit)
        {
            if (needs.Count == 0) (head, tone) = ("Das Feuer brennt", UiTheme.Amber);
            else if (needs.All(n => heat >= n.At)) (head, tone) = ("Heiß genug", UiTheme.Good);
            else if (fireMax > 0 && needs.Any(n => n.At > fireMax)) (head, tone) = ("Dieses Feuer wird nicht heiß genug", UiTheme.Warn);
            else (head, tone) = ("Heizt noch auf", UiTheme.Amber);
        }
        else if (embers || kind == ContainerKind.Campfire && glowing) (head, tone) = ("Glut", UiTheme.Amber);
        else if (kind == ContainerKind.SteamEngine && c.Setting != 0) (head, tone) = ("Läuft mit Dampf aus der Leitung", UiTheme.Good);
        else (head, tone) = (noFuel ? "Aus – Brennstoff fehlt" : "Aus", UiTheme.InkSoft);

        ShowState(head, tone, lines, broken);
    }

    /// <summary>Balken unter den Broten: wie weit jeder Platz im Lehmbackofen gebacken ist.</summary>
    private void ShowBakeBars(Func<int, ItemStack> slotAt)
    {
        foreach (var (slot, bar) in _bake)
        {
            var s = slotAt(slot);
            bar.Modulate = new Color(1, 1, 1, s.IsEmpty ? 0 : 1);
            if (s.IsEmpty) continue;
            if (Baking.Bakes(s.Id)) bar.Set(Baking.Percent(s) / 100f, $"{Baking.Percent(s)} %", UiTheme.Ochre);
            else bar.Set(1, "fertig", UiTheme.Moss);
        }
    }

    /// <summary>Temperaturband mit den nötigen Temperaturen und der des Feuers; ohne Wärmeangabe bleibt es weg.</summary>
    private void ShowHeat(ContainerGauges g, List<HeatBar.Mark> needs, string source = "Feuer")
    {
        _heatRow.Visible = g.Heat != HeatState.None;
        if (!_heatRow.Visible) return;
        double heat = g.Temperature, fireMax = g.FireMax;
        var marks = new List<HeatBar.Mark>(needs);
        if (fireMax > 0 && !needs.Any(n => Math.Abs(n.At - fireMax) < 1)) marks.Add(new(fireMax, $"{source} bis {fireMax:0} °C", false));
        double top = Math.Max(Math.Max(needs.Count > 0 ? needs.Max(n => n.At) * 1.2 : 0, fireMax * 1.08), Math.Max(heat * 1.05, 200));
        _heat.Set(heat, Math.Ceiling(top / 100) * 100, marks);
        _heatNow.Text = $"{heat:0} °C";
    }

    /// <summary>Die Karte unter dem Temperaturband: Überschrift in der Farbe des Zustands und die Zeilen.</summary>
    private void ShowState(string head, Color tone, List<string> lines, bool broken)
    {
        _stateHead.Text = head;
        _stateHead.Visible = head.Length > 0;
        _stateHead.AddThemeColorOverride("font_color", tone);
        _stateText.Text = string.Join("\n", lines.Select(Capital));
        _stateText.Visible = lines.Count > 0;
        _stateText.AddThemeColorOverride("font_color", broken ? UiTheme.Warn : UiTheme.Ink);
        _stateCard.Visible = head.Length > 0 || lines.Count > 0;
    }

    private static string Capital(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..];
}
