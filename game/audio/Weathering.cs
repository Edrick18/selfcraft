using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Audio;

/// <summary>Was rundum klingt: Regen, Wind, Unterwasser, Donner mit Verspätung und Tropfen in Höhlen. Was davon ins Haus dringt, macht <see cref="Hearing"/>.</summary>
public partial class Weathering : Node
{
    private readonly SoundPlayer _player;
    private readonly GameClient _client;
    private readonly WeatherRenderer _weather;
    private readonly Random _rng = new();
    private readonly List<(double In, float Distance)> _thunder = new();
    private readonly ThunderPace _pace = new();
    private double _now, _timer, _drip = 4;

    public Weathering(SoundPlayer player, GameClient client, WeatherRenderer weather)
    {
        _player = player;
        _client = client;
        _weather = weather;
        _weather.Struck += Strike;
    }

    /// <summary>In dieser Entfernung hat es geblitzt; der Donner braucht länger als der Blitz.</summary>
    public void Strike(float distance) => _thunder.Add((distance / 340.0, distance));

    public required Func<Vec3d> Listener { get; init; }
    public required Func<bool> Underwater { get; init; }

    public override void _Process(double delta)
    {
        _now += delta;
        for (int i = _thunder.Count - 1; i >= 0; i--)
        {
            var (left, distance) = _thunder[i];
            if (left > delta) { _thunder[i] = (left - delta, distance); continue; }
            _thunder.RemoveAt(i);
            var (sounds, cuts) = _pace.Arrives(_now, distance);
            if (!sounds) continue; // nur Wetterleuchten
            if (cuts)
            {
                _player.FadeOwn(Sound.Thunder, ThunderPace.Cut);
                _player.FadeOwn(Sound.ThunderFar, ThunderPace.Cut);
            }
            var (clap, roll) = StormNoise.Thunder(distance);
            if (StormNoise.Tear(distance) is { Hiss: > 0 } tear)
            {
                _player.PlayOwn(Sound.PanHiss, tear.Hiss, StormNoise.TearHissPitch, outdoors: true);
                _player.PlayOwn(Sound.QuenchCrack, tear.Crack, StormNoise.TearCrackPitch, outdoors: true);
            }
            double lasts = 0;
            if (clap > 0) lasts = _player.PlayOwn(Sound.Thunder, clap);
            if (roll > 0) lasts = Math.Max(lasts, _player.PlayOwn(Sound.ThunderFar, roll));
            if (lasts > 0) _pace.Rolls(_now, lasts, _rng.NextDouble());
        }

        _timer -= delta;
        if (_timer > 0) return;
        _timer = 0.25;

        var head = (Listener() + new Vec3d(0, 1.6, 0)).ToBlockPos();
        int sky = _client.World.IsLoaded(head.X, head.Y, head.Z) ? LightRegion.At(_client.World, head.X, head.Y, head.Z).Sky : 15;
        bool under = Underwater(), roofed = _weather.Sheltered;
        _player.SetBed(Sound.LoopUnder, under ? 1 : 0);

        // Regen: draußen rauscht er, im Wald tropft er aufs Laub, im Haus trommelt er aufs Dach
        var (roof, leaves, thick) = NatureNoise.Over(_client.World, head, roofed);
        float rain = under ? 0 : _weather.Precipitation * (1 - _weather.SnowShare);
        var (open, drumming, canopy) = NatureNoise.Rain(rain, roof, leaves, thick);
        _player.SetBed(Sound.LoopRain, open, rain);
        _player.SetBed(Sound.LoopRoof, drumming);
        _player.SetBed(Sound.LoopCanopy, canopy);
        // Hagel: das Prasseln der Körner, unter einem Dach nur noch gedämpft
        _player.SetBed(Sound.LoopHail, under ? 0 : _weather.Hail * (roofed ? 0.45f : 1));
        _player.SetBed(Sound.LoopSand, under ? 0 : _weather.Dust * (roofed ? 0.4f : 1)); // Sandsturm

        // Wind: so stark, wie er weht, mit seinen Böen; bei Flaute still, auf Höhen kräftiger
        double wind = _client.Wind.Strength;
        _player.SetBed(Sound.LoopWind, under ? 0 : NatureNoise.WindLoud(wind, (head.Y - WorldConstants.SeaLevel) / 60.0), (float)(wind / Winds.Most));

        // Höhle: ab und zu tropft es irgendwo
        if (sky > 0 || head.Y >= WorldConstants.SeaLevel - 4 || under) return;
        _drip -= 0.25;
        if (_drip > 0) return;
        _drip = 2.5 + _rng.NextDouble() * 7;
        var at = head.Center + new Vec3d((_rng.NextDouble() - 0.5) * 14, _rng.NextDouble() * 4 - 1, (_rng.NextDouble() - 0.5) * 14);
        _player.Play(Sound.Drip, at, 1, 0.85f + (float)_rng.NextDouble() * 0.3f);
    }
}
