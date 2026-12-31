using Godot;
using Selfcraft.Core.Client;

namespace Selfcraft.Game.Ui;

/// <summary>Der Knopf auf einer Rezeptkarte: heftet das Rezept an den Rand des Bildes oder löst es wieder.</summary>
public sealed partial class PinButton : Button
{
    private readonly RecipePins _pins;
    private readonly RecipePin _pin;
    private int _version = -1;

    public PinButton(RecipePins pins, RecipePin pin)
    {
        (_pins, _pin) = (pins, pin);
        FocusMode = FocusModeEnum.None;
        CustomMinimumSize = new Vector2(92, 28);
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        AddThemeFontSizeOverride("font_size", 14);
        Pressed += () => _pins.Toggle(_pin);
        Refresh();
    }

    /// <summary>Für den Probelauf: welches Rezept.</summary>
    public string Key => _pin.Key;

    public override void _Process(double delta)
    {
        if (_version != _pins.Version) Refresh();
    }

    private void Refresh()
    {
        _version = _pins.Version;
        bool on = _pins.Has(_pin.Key);
        Text = on ? "Lösen" : "Anheften";
        Disabled = !on && _pins.Full;
        TooltipText = on ? "Nimmt das Rezept wieder vom Rand des Bildes." : Disabled ? "Höchstens drei Rezepte: Löse erst eines." : "Zeigt das Rezept am Rand des Bildes, mit den Zutaten, die dir noch fehlen.";
    }
}
