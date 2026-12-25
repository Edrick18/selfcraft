using System;
using System.Collections.Generic;
using System.Linq;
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

    /// <summary>Für den Probelauf: Anteil offenen Meers im Umkreis.</summary>
    public double OpenSea { get; private set; }

    /// <summary>Quellen für <see cref="Ambient"/>.</summary>
    public IEnumerable<(Sound, Vec3d, float)> Sounding => _streams.Concat(_shores);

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
            float surf = (float)NatureNoise.Surf(open, _client.Wind.Strength), lake = (float)NatureNoise.Lake(open, _client.Wind.Strength);
            if (places.Count == 0 && NatureNoise.LakeLevel(_client.World, center) is { } level) // ein See im Land: brandet nie, schwappt immer
            {
                foreach (var at in NatureNoise.Shores(_client.World, center, level).At) _shores.Add((Sound.LoopLake, at, (float)NatureNoise.Lake(0.01, _client.Wind.Strength)));
                return;
            }
            foreach (var at in places)
            {
                if (surf > 0.01f) _shores.Add((Sound.LoopSurf, at, surf));
                if (lake > 0.01f) _shores.Add((Sound.LoopLake, at, lake));
            }
            return;
        }
        _streams.Clear();
        foreach (var (at, cells, sound) in NatureNoise.Streams(_client.World, center)) _streams.Add((sound, at, NatureNoise.StreamGain(cells)));
    }
}
