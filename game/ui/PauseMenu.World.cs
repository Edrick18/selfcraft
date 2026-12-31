using System;
using Godot;
using Selfcraft.Core.Server;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Pausenmenü, Seite „Welt“: die Regeln dieser Welt. Ein Admin stellt hier um, was sich noch umstellen lässt; alle anderen lesen nur nach.
/// Gezeigt wird immer, was der Server sagt, nicht was gerade angeklickt wurde.
/// </summary>
public partial class PauseMenu
{
    private const int RulesWidth = 1180, RulesHeight = 640, RulesEdge = 12;

    private Control _worldPage = null!;
    private RuleList _rules = null!;
    private WorldSettings? _shown;

    /// <summary>Darf dieser Spieler Regeln umstellen?</summary>
    public bool CanChangeRules { get; init; }

    public string WorldName { get; init; } = "";

    /// <summary>Die Regeln dieser Welt, wie der Server sie nennt.</summary>
    public Func<WorldSettings> Rules { get; set; } = () => new();

    /// <summary>Ein Befehl an den Server, wie im Chat geschrieben.</summary>
    public event Action<string>? Command;

    /// <summary>Die Liste auf der Seite „Welt“ (für den Probelauf).</summary>
    public RuleList RuleList => _rules;

    /// <summary>Der Rahmen der Seite „Welt“ (für den Probelauf: Er muss ganz im Bild liegen).</summary>
    public Control WorldPage => _worldPage;

    private void BuildWorldPage(Control parent)
    {
        var frame = new PanelContainer { Visible = false };
        frame.AddThemeStyleboxOverride("panel", UiTheme.Frame(16));
        parent.AddChild(_worldPage = frame);
        var window = new VBoxContainer();
        window.AddThemeConstantOverride("separation", 10);
        frame.AddChild(window);
        window.AddChild(UiTheme.TitlePlate(WorldName.Length == 0 ? "Welt" : $"Welt „{WorldName}“"));

        _rules = new RuleList(rule => !CanChangeRules ? RuleAccess.Read : rule.Live ? RuleAccess.Change : RuleAccess.Fixed);
        _rules.Chosen += (rule, choice) => Command?.Invoke($"/regel {rule.Key} {choice.Text}");
        window.AddChild(_rules);

        var back = MakeButton("Zurück", () => Back());
        back.CustomMinimumSize = new Vector2(210, 44);
        back.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        window.AddChild(back);

        void Fit() => frame.CustomMinimumSize = new Vector2(Mathf.Min(RulesWidth, parent.Size.X - 2 * RulesEdge), Mathf.Min(RulesHeight, parent.Size.Y - 2 * RulesEdge));
        parent.Resized += Fit;
        Fit();
    }

    public void ShowWorldPage()
    {
        _shown = null;
        RefreshRules();
        _mainPage.Visible = false;
        _worldPage.Visible = true;
    }

    public override void _Process(double delta)
    {
        if (Visible && _worldPage.Visible) RefreshRules();
        if (Visible) RefreshOpen(); // PauseMenu.Open.cs
        if (Visible) RefreshWarning(); // PauseMenu.Safety.cs
        if (Visible) RefreshRecord(delta); // PauseMenu.Record.cs
    }

    private void RefreshRules()
    {
        var now = Rules(); // nach jeder Änderung meldet der Server sie neu (ClientEvent.RulesChanged)
        if (now == _shown) return;
        _shown = now;
        _rules.Show(now);
    }
}
