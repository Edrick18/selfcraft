using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Math;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Audio;

/// <summary>
/// Das Wetter am Haus: Regen schlägt an die Scheiben, das Gebälk knarrt im Wind, bei Gewitter grollt es in der Ferne. Wann und wo, sagt
/// <see cref="StormNoise"/>; gesucht wird nur, wenn es regnet oder weht.
/// </summary>
public partial class StormVoices : Node
{
    private const double Every = 0.5;

    private readonly SoundPlayer _player;
    private readonly GameClient _client;
    private readonly WeatherRenderer _weather;
    private readonly Random _rng = new();
    private readonly List<(Sound, Vec3d, float)> _panes = new();
    private double _timer, _creak = 15;
    private float _rumble;

    public StormVoices(SoundPlayer player, GameClient client, WeatherRenderer weather)
    {
        _player = player;
        _client = client;
        _weather = weather;
    }

    public required Func<Vec3d> Listener { get; init; }
    public required Func<bool> Underwater { get; init; }

    /// <summary>Die nassen Scheiben als Quellen für <see cref="Ambient"/>.</summary>
    public IEnumerable<(Sound, Vec3d, float)> Pattering => _panes;

    public override void _Process(double delta)
    {
        _timer -= delta;
        if (_timer > 0) return;
        double dt = Every - Math.Max(_timer, -1);
        _timer = Every;
        var head = (Listener() + new Vec3d(0, 1.6, 0)).ToBlockPos();
        bool under = Underwater();
        double wind = _client.Wind.Strength;

        _panes.Clear();
        float patter = under ? 0 : StormNoise.PaneLoud(_weather.Precipitation * (1 - _weather.SnowShare), wind);
        if (patter > 0)
            foreach (var at in StormNoise.Panes(_client.World, head)) _panes.Add((Sound.LoopPane, at, patter));

        // das Grollen zieht langsam herauf und verliert sich langsam
        float rumble = under || !_client.Weather.Thunder ? 0 : StormNoise.Rumble(true, _weather.Precipitation, StormNoise.Above(_client.World, head));
        _rumble = Mathf.MoveToward(_rumble, rumble, (float)dt * 0.12f);
        _player.SetBed(Sound.LoopRumble, _rumble);

        if (under || StormNoise.CreakSeconds(wind) is not { } pause) return;
        _creak = Math.Min(_creak, pause * 1.6) - dt;
        if (_creak > 0) return;
        _creak = pause * (0.4 + 1.2 * _rng.NextDouble());
        if (StormNoise.Beam(_client.World, head, _rng.NextDouble()) is { } beam) _player.Play(Sound.HouseCreak, beam, 0.6f + 0.4f * (float)_rng.NextDouble(), 0.86f + 0.24f * (float)_rng.NextDouble());
    }
}
