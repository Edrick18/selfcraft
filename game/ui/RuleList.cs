using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Server;

namespace Selfcraft.Game.Ui;

/// <summary>Was der Betrachter mit einer Regel tun kann.</summary>
public enum RuleAccess
{
    Change, // umstellen
    Fixed,  // dürfte er umstellen, sie steckt aber in der erzeugten Landschaft
    Read,   // nur nachlesen
}

/// <summary>
/// Die Regeln einer Welt nach Gruppen: links die Überschriften mit der Zahl der Abweichungen von der Vorgabe, rechts auf Pergament die Regeln
/// der gewählten Gruppe. Die Zeilen entstehen aus <see cref="WorldRules.All"/> selbst, eine neue Regel erscheint hier von allein. Benutzt von
/// der Seite „Neue Welt“ und vom Pausenmenü; geändert wird nichts von selbst, das macht, wer <see cref="Chosen"/> hört.
/// </summary>
public partial class RuleList : HBoxContainer
{
    private readonly Func<WorldRule, RuleAccess> _access;
    private readonly Dictionary<RuleGroup, (Tab Tab, Control Page)> _groups = new();
    private readonly List<RuleRow> _rows = [];
    private ScrollContainer _scroll = null!;

    public RuleList(Func<WorldRule, RuleAccess> access)
    {
        _access = access;
        Build();
    }

    /// <summary>Der Spieler will diese Regel auf diese Stufe stellen.</summary>
    public event Action<WorldRule, RuleChoice>? Chosen;

    public RuleGroup Group { get; private set; }

    /// <summary>Alle Zeilen, auch die der verdeckten Gruppen (für den Probelauf).</summary>
    public IReadOnlyList<RuleRow> Rows => _rows;

    /// <summary>Das rollende Feld (für den Probelauf).</summary>
    public ScrollContainer Scroll => _scroll;

    private void Build()
    {
        SizeFlagsVertical = SizeFlags.ExpandFill;
        AddThemeConstantOverride("separation", 12);

        var tabs = new VBoxContainer();
        tabs.AddThemeConstantOverride("separation", 4);
        AddChild(tabs);

        var sheet = new PanelContainer { Theme = UiTheme.Paper, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        sheet.AddThemeStyleboxOverride("panel", UiTheme.Parchment(12));
        AddChild(sheet);
        _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        sheet.AddChild(_scroll);
        var pages = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _scroll.AddChild(pages);

        var together = new ButtonGroup();
        foreach (var rules in WorldRules.All.GroupBy(r => r.Group).OrderBy(g => g.Key))
        {
            var tab = new Tab(RuleGroups.NameOf(rules.Key), together);
            tab.Pressed += () => ShowGroup(rules.Key);
            tabs.AddChild(tab);
            var page = new VBoxContainer { Visible = false };
            page.AddThemeConstantOverride("separation", 0);
            pages.AddChild(page);
            _groups[rules.Key] = (tab, page);
            foreach (var rule in rules)
            {
                var row = new RuleRow(rule, _access(rule));
                row.Chosen += choice => Chosen?.Invoke(rule, choice);
                page.AddChild(row);
                _rows.Add(row);
            }
        }
        ShowGroup(WorldRules.All[0].Group);
    }

    public void ShowGroup(RuleGroup group)
    {
        Group = group;
        foreach (var (key, (tab, page)) in _groups)
        {
            tab.SetPressedNoSignal(key == group);
            page.Visible = key == group;
        }
        _scroll.ScrollVertical = 0;
    }

    /// <summary>Zeigt diese Einstellungen: Stufen, Abweichungen und was gerade nichts bewirkt.</summary>
    public void Show(WorldSettings settings)
    {
        foreach (var row in _rows) row.Show(settings);
        foreach (var (key, (tab, _)) in _groups) tab.Changed = WorldPresets.Changed(settings).Count(r => r.Group == key);
    }

    /// <summary>Überschrift einer Gruppe, rechts die Zahl der geänderten Regeln.</summary>
    private sealed partial class Tab : Button
    {
        private readonly Label _count;
        private readonly PanelContainer _badge;

        public Tab(string text, ButtonGroup group)
        {
            Text = text;
            ToggleMode = true;
            ButtonGroup = group;
            Alignment = HorizontalAlignment.Left;
            CustomMinimumSize = new Vector2(248, 38);
            AddThemeStyleboxOverride("focus", UiTheme.FocusRing);

            _badge = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, Visible = false, CustomMinimumSize = new Vector2(24, 20) };
            _badge.AddThemeStyleboxOverride("panel", UiTheme.Seal);
            _count = new Label { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            _count.AddThemeFontSizeOverride("font_size", 13);
            _count.AddThemeColorOverride("font_color", UiTheme.Light);
            _badge.AddChild(_count);
            AddChild(_badge);
            _badge.AnchorLeft = _badge.AnchorRight = 1;
            _badge.AnchorTop = _badge.AnchorBottom = 0.5f;
            _badge.OffsetLeft = _badge.OffsetRight = -10;
            _badge.GrowHorizontal = GrowDirection.Begin;
            _badge.GrowVertical = GrowDirection.Both;
        }

        public int Changed
        {
            set
            {
                _badge.Visible = value > 0;
                _count.Text = value.ToString();
            }
        }
    }
}
