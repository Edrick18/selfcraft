using System;
using Godot;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Das kleine Fenster eines fremden Markers auf der großen Karte: von wem er ist, und was man damit tun darf. Ein angebotener lässt sich behalten oder
/// ablehnen, einer der Gruppe behalten oder ausblenden; wer ihn geteilt hat oder die Gruppe leitet, kann ihn auch ändern und für alle löschen.
/// </summary>
public partial class SharedMarkCard : PanelContainer
{
    private readonly SharedMarks.Source _source;

    public SharedMarkCard(SharedMarks.Source source) => _source = source;

    /// <summary>Die Nummer auf der Karte (<see cref="SharedMarks"/>).</summary>
    public int Id => _source.Mark.Id;

    public event Action? Kept, Refused, Changed, Removed, Dismissed;

    public override void _Ready()
    {
        AddThemeStyleboxOverride("panel", UiTheme.Frame(14));
        var sheet = new PanelContainer { Theme = UiTheme.Paper };
        sheet.AddThemeStyleboxOverride("panel", UiTheme.Parchment(12));
        AddChild(sheet);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 8);
        sheet.AddChild(box);
        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", 8);
        box.AddChild(top);
        var m = _source.Mark;
        top.AddChild(new TextureRect { CustomMinimumSize = new Vector2(38, 38), StretchMode = TextureRect.StretchModeEnum.KeepCentered, Texture = MapMarkPainter.Icon(m.Icon, m.Rgb, 38) });
        var lines = new VBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        lines.AddThemeConstantOverride("separation", 0);
        top.AddChild(lines);
        var name = Speech.Own(new Label { Text = m.Shown });
        name.AddThemeFontOverride("font", UiFont.Heading);
        name.AddThemeFontSizeOverride("font_size", 17);
        lines.AddChild(name);
        var from = new Label { Text = _source.From };
        from.AddThemeColorOverride("font_color", UiTheme.InkSoft);
        lines.AddChild(from);

        bool offered = _source.Offer is not null;
        var row = Row(box);
        Act(row, "Behalten", () => Kept?.Invoke());
        Act(row, offered ? "Ablehnen" : "Ausblenden", () => Refused?.Invoke());
        if (_source.Group is { MayEdit: true })
        {
            Act(row, "Ändern", () => Changed?.Invoke());
            Act(row, "Für alle löschen", () => Removed?.Invoke());
        }
        row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(10, 0) });
        Act(row, "Schließen", () => Dismissed?.Invoke());
    }

    private static HBoxContainer Row(Container into)
    {
        var row = new HBoxContainer { Theme = UiTheme.Window };
        row.AddThemeConstantOverride("separation", 6);
        into.AddChild(row);
        return row;
    }

    private static void Act(Container row, string text, Action act)
    {
        var b = new Button { Text = text, CustomMinimumSize = new Vector2(0, 34) };
        b.Pressed += act;
        row.AddChild(b);
    }
}
