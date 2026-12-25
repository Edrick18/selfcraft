using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Math;

namespace Selfcraft.Game.Audio;

/// <summary>Bäche, Schnellen, Wasserfälle und die Brandung am Meer: sucht die Stellen abwechselnd alle knappe Sekunde und merkt sie sich so lange.</summary>
public partial class WaterVoices : Node
{
    private readonly GameClient _client;
    private readonly List<(Sound, Vec3d, float)> _streams = new(), _shores = new();
    private double _timer;
    private bool _sea;

    public WaterVoices(GameClient client) => _client = client;

    public required Func<Vec3d> Listener { get; init; }
    public required Func<float> Outside { get; init; }

    /// <summary>Für den Probelauf: Anteil offenen Meers im Umkreis.</summary>
    public double OpenSea { get; private set; }

    /// <summary>Quellen für <see cref="Ambient"/>. Durch Wände dringt Wasser gedämpft.</summary>
    public IEnumerable<(Sound, Vec3d, float)> Sounding
    {
        get
        {
            float through = 0.3f + 0.7f * Outside();
            foreach (var (sound, at, gain) in _streams) yield return (sound, at, gain * through);
            foreach (var (sound, at, gain) in _shores) yield return (sound, at, gain * through);
        }
    }

    public override void _Process(double delta)
    {
        _timer -= delta;
        if (_timer > 0) return;
        _timer = 0.45;
        var center = Listener().ToBlockPos();
        if (_sea = !_sea)
        {
            _shores.Clear();
            var (open, places) = NatureNoise.Shores(_client.World, center);
            OpenSea = open;
            float loud = (float)NatureNoise.Surf(open, _client.Wind.Strength);
            if (loud <= 0.01f) return;
            foreach (var at in places) _shores.Add((Sound.LoopSurf, at, loud));
            return;
        }
        _streams.Clear();
        foreach (var (at, cells, sound) in NatureNoise.Streams(_client.World, center)) _streams.Add((sound, at, NatureNoise.StreamGain(cells)));
    }
}
