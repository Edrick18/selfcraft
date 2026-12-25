using System;
using Godot;

namespace Selfcraft.Game.Ui;

/// <summary>Bildratenanzeige: Bilder je Sekunde und wie lange das langsamste Bild gebraucht hat, jeweils über eine halbe Sekunde.</summary>
public partial class FrameMeter : Label
{
    private const double Every = 0.5;

    private double _time, _slowest;
    private int _frames;

    public FrameMeter()
    {
        CustomMinimumSize = new Vector2(330, 0);
        HorizontalAlignment = HorizontalAlignment.Right;
        VerticalAlignment = VerticalAlignment.Center;
        Text = "…";
    }

    /// <summary>Bilder je Sekunde, zuletzt gemessen.</summary>
    public double Rate { get; private set; }

    public override void _Process(double delta)
    {
        _frames++;
        _time += delta;
        _slowest = Math.Max(_slowest, delta);
        if (_time < Every) return;
        Rate = _frames / _time;
        Text = $"{Rate:0} Bilder/s · langsamstes Bild {_slowest * 1000:0.0} ms";
        (_time, _slowest, _frames) = (0, 0, 0);
    }
}
