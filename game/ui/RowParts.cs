using Godot;
using Selfcraft.Core.Painting;

namespace Selfcraft.Game.Ui;

/// <summary>Wo die Stufe einer Zeile in der Reihe steht: je Stufe ein Punkt, die gewählte groß, die Vorgabe mit einem Ring (−1: keine).</summary>
public sealed partial class StepPips : Control
{
    private static readonly ImageTexture Small = PaintedBox.Texture(Glyphs.Step(false, false, false)), Normal = PaintedBox.Texture(Glyphs.Step(false, true, false)),
        Chosen = PaintedBox.Texture(Glyphs.Step(true, true, false)), Own = PaintedBox.Texture(Glyphs.Step(true, false, true));

    private readonly int _count, _default;
    private int _at;

    public StepPips(int count, int normal)
    {
        _count = count;
        _default = normal;
        CustomMinimumSize = new Vector2(0, 10);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public void Show(int at)
    {
        _at = at;
        QueueRedraw();
    }

    public override void _Draw()
    {
        const int gap = 14;
        var at = new Vector2(Size.X / 2 - (_count - 1) * gap / 2 - 5, Size.Y / 2 - 5).Round();
        for (int i = 0; i < _count; i++, at.X += gap)
            DrawTexture(i == _at ? i == _default ? Chosen : Own : i == _default ? Normal : Small, at);
    }
}

/// <summary>Kleiner Pfeil im Kreis: zurück auf die Vorgabe. Er hält seinen Platz frei, auch wenn es nichts zurückzusetzen gibt.</summary>
public sealed partial class ResetMark : Button
{
    private static readonly ImageTexture Still = PaintedBox.Texture(Glyphs.Undo(false)), Lit = PaintedBox.Texture(Glyphs.Undo(true));

    public ResetMark()
    {
        CustomMinimumSize = new Vector2(28, 28);
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        FocusMode = FocusModeEnum.None;
        foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" }) AddThemeStyleboxOverride(state, new StyleBoxEmpty());
        Offered = false;
    }

    public bool Offered
    {
        set
        {
            Modulate = value ? Colors.White : Colors.Transparent;
            MouseFilter = value ? MouseFilterEnum.Pass : MouseFilterEnum.Ignore;
        }
    }

    public override void _Draw()
    {
        var picture = IsHovered() ? Lit : Still;
        DrawTexture(picture, ((Size - picture.GetSize()) / 2).Round());
    }
}
