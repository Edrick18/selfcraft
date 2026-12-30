using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Game;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Net;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Amboss-Umbau, Teil C: kleine Vorlagenwahl am Amboss (ersetzt das frühere Schmiedefenster). Liegt glühendes Metall ohne Vorlage auf
/// dem Amboss, wählt man hier, was daraus werden soll; geschmiedet wird danach direkt in der Welt.
/// </summary>
public partial class AnvilPicker : CanvasLayer
{
    private readonly GameClient _client;
    private Control _root = null!;
    private Label _title = null!, _heat = null!;
    private readonly PictureGrid _list = new();
    private string _shownKey = "";

    public AnvilPicker(GameClient client)
    {
        _client = client;
        Layer = 6;
    }

    public bool IsOpen => _root.Visible && !_warming;

    private bool _warming;
    private Queue<SmithRecipe[]>? _warm;

    /// <summary>
    /// Beim Laden, in jedem Bild ein Schritt: die Wahl für jede Zahl von Vorlagen, die ein Metall hat, einmal durchsichtig zeigen. Danach sind Felder, Rahmen und
    /// Schrift da, und das erste Öffnen hält das Bild nicht an. Falsch, wenn alles getan ist.
    /// </summary>
    public bool Warm()
    {
        if (IsOpen) return false;
        _warm ??= new(Forging.All.Where(r => !r.FromBloom && !r.FromBlister).GroupBy(r => r.Metal).Select(g => g.ToArray()).DistinctBy(g => g.Length).OrderByDescending(g => g.Length));
        if (!_warm.TryDequeue(out var recipes))
        {
            EndWarm();
            return false;
        }
        (_warming, _root.Modulate, _root.Visible) = (true, Colors.Transparent, true);
        Fill(recipes, pictures: false); // die entstehen nebenher (GameSession.Warm.cs)
        return true;
    }

    private void EndWarm()
    {
        if (_warming) (_warming, _root.Visible, _root.Modulate) = (false, false, Colors.White);
    }

    /// <summary>Das Lexikon liegt darüber: Solange hört dieses Fenster auf keine Taste (getippt wird in der Suche).</summary>
    public bool Covered { get; set; }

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
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(400, 0) };
        box.AddThemeConstantOverride("separation", 8);
        frame.AddChild(box);
        var plate = UiTheme.TitlePlate("Amboss");
        _title = plate.GetChild<Label>(0);
        box.AddChild(plate);
        _heat = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(400, 0), HorizontalAlignment = HorizontalAlignment.Center };
        box.AddChild(_heat);
        box.AddChild(_list);
        var takeOff = new Button { Text = "Vom Amboss nehmen", CustomMinimumSize = new Vector2(0, 30), Name = "take_off" };
        takeOff.Pressed += () =>
        {
            if (_client.Smith is { } v) _client.SmithAction(SmithActionKind.TakeOff, v.Anvil);
        };
        box.AddChild(takeOff);
        var close = new Button { Text = "Schließen", CustomMinimumSize = new Vector2(0, 30) };
        close.Pressed += RequestClose;
        box.AddChild(close);
    }

    public void RequestClose()
    {
        if (_client.Smith is { } v) _client.SmithAction(SmithActionKind.Close, v.Anvil);
        Close();
        MouseCapture.Capture();
    }

    public void Open()
    {
        EndWarm();
        _root.Visible = true;
        _shownKey = "";
        Refresh();
    }

    public void Close() => _root.Visible = false;

    /// <summary>Für den Probelauf: eine Vorlage wählen, wie mit dem Knopf.</summary>
    public void Choose(int recipe)
    {
        if (_client.Smith is { } v) _client.SmithAction(SmithActionKind.Select, v.Anvil, recipe: recipe);
    }

    /// <summary>Neuer Stand vom Server (Temperatur sinkt, anderes Metall).</summary>
    public void Refresh()
    {
        if (_client.Smith is not { } v) return;
        string key = $"{v.Anvil}:{v.Item.Id}";
        if (key != _shownKey)
        {
            _shownKey = key;
            _title.Text = $"Amboss: {ItemRegistry.Get(v.Item.Id).Name}";
            Fill([.. Forging.For(v.Item.Id)]);
        }
        if (v.Metal is { } m)
        {
            _heat.Text = $"{Metals.Name(m)}: {Heat.Text(v.Temperature)} · " + (v.Workable
                ? $"schmiedbar (ab {Forging.WorkableFrom(m):0} °C)"
                : $"zu kalt, schmiedbar ab {Forging.WorkableFrom(m):0} °C");
            _heat.AddThemeColorOverride("font_color", v.Workable ? UiTheme.Gold : UiTheme.WarnLight);
        }
        else _heat.Text = "";
    }

    private void Fill(SmithRecipe[] recipes, bool pictures = true)
    {
        _list.Begin(recipes.Length, _root);
        foreach (var r in recipes)
        {
            int id = r.Id;
            string cost = r.FromBloom || r.FromBlister ? "Schlacke abschlagen" : $"{r.Volume} Würfel, {r.Ingots} Barren{(Forging.NeedsHandle(r.Output.Id) ? ", 1 Stock" : "")}";
            _list.Add(r.Name, cost, pictures ? r.Output.Id : (ushort)0, id, () => Choose(id), count: r.Output.Count);
        }
    }

    public override void _Input(InputEvent e)
    {
        if (!MouseCapture.Accepts(e)) return;
        if (!IsOpen || Covered || !KeyMap.Closes(e)) return;
        RequestClose();
        GetViewport().SetInputAsHandled();
    }
}
