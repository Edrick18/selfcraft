using Godot;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Players;

namespace Selfcraft.Game.Ui;

/// <summary>Die Vorschau kann eine Geste vormachen, immer wieder von vorn.</summary>
public partial class FigureView
{
    private Gesture _shows;
    private double _showsFor;

    /// <summary>In jedem Bild aufrufen; ohne Geste steht die Figur still.</summary>
    public void Demonstrate(Gesture gesture, double delta)
    {
        if (gesture != _shows)
        {
            (_shows, _showsFor) = (gesture, 0);
            _model.EndGesture();
            _model.ShoulderRight.Rotation = _model.ShoulderLeft.Rotation = Vector3.Zero;
        }
        if (Gestures.Of(gesture) is not { } info) return;
        _showsFor = (_showsFor + delta) % (info.Seconds + 0.35);
        _model.SetLegs(0);
        _model.ShoulderRight.Rotation = _model.ShoulderLeft.Rotation = Vector3.Zero;
        _model.PoseGesture(gesture, _showsFor, 0.1f, (float)GestureMotion.Weight(gesture, _showsFor), heads: false, lowers: false);
    }
}
