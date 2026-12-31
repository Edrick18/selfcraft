using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Audio;

/// <summary>
/// Wählt die Dauerklänge in der Nähe aus: alle paar Zehntelsekunden werden die Quellen gefragt, je Klang gelten nur die nächsten,
/// damit ein Saal voller Getriebe nicht zu einem Brei wird. Die Landschaft zählt für sich, Grillen und Bach nehmen keiner Maschine den Platz.
/// </summary>
public partial class Ambient : Node
{
    private const int PerSound = 2, Total = 14, Nature = 6;
    private const double Every = 0.3;

    private readonly SoundPlayer _player;
    private double _timer;

    public Ambient(SoundPlayer player) => _player = player;

    /// <summary>Wo man steht.</summary>
    public required Func<Vec3d> Listener { get; init; }

    /// <summary>Wie schnell sich dort etwas dreht (Bogenmaß je Sekunde), null, wenn sich nichts drehen kann.</summary>
    public required Func<BlockPos, float?> Turning { get; init; }

    /// <summary>Alles, was gerade dauerhaft klingt, ohne Rücksicht auf die Entfernung.</summary>
    public List<Func<IEnumerable<(Sound Sound, Vec3d At, float Gain)>>> Sources { get; } = new();

    public override void _Process(double delta)
    {
        _timer -= delta;
        if (_timer > 0) return;
        _timer = Every;
        var here = Listener();
        var chosen = Sources.SelectMany(source => source())
            .Where(s => s.Sound != Sound.None && (Sounds.TurnsAt(s.Sound) <= 0 || Turning(s.At.ToBlockPos()) is not <= 0)) // was steht, schweigt
            .Select(s => (s.Sound, s.At, s.Gain, Distance: (s.At - here).Length))
            .Where(s => s.Distance <= Sounds.Info(s.Sound).Range)
            .GroupBy(s => s.Sound)
            .SelectMany(g => g.OrderBy(s => s.Distance).Take(PerSound))
            .GroupBy(s => Sounds.GroupOf(s.Sound) is SoundGroup.Nature or SoundGroup.Weather)
            .SelectMany(g => g.OrderBy(s => s.Distance).Take(g.Key ? Nature : Total))
            .Select(s => (s.Sound, s.At, s.Gain, Sounds.TurnsAt(s.Sound) > 0 && Turning(s.At.ToBlockPos()) is { } speed ? Sounds.TurnPitch(s.Sound, speed) : 1))
            .ToList();
        _player.SetLoops(chosen);
    }
}
