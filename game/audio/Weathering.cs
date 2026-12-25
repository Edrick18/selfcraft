using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Audio;

/// <summary>Was rundum klingt: Regen, Wind, Unterwasser, Donner mit Verspätung und Tropfen in Höhlen.</summary>
public partial class Weathering : Node
{
    private readonly SoundPlayer _player;
    private readonly GameClient _client;
    private readonly WeatherRenderer _weather;
    private readonly Random _rng = new();
    private readonly List<(double In, float Distance)> _thunder = new();
    private double _timer, _drip = 4;

    public Weathering(SoundPlayer player, GameClient client, WeatherRenderer weather)
    {
        _player = player;
        _client = client;
        _weather = weather;
        _weather.Struck += distance => _thunder.Add((distance / 340.0, distance)); // der Donner braucht länger als der Blitz
    }

    public required Func<Vec3d> Listener { get; init; }
    public required Func<bool> Underwater { get; init; }

    /// <summary>Wie viel von draußen gerade zu hören ist, 0 bis 1 (<see cref="NatureNoise.Outside"/>); unter Wasser nichts.</summary>
    public float Outside { get; private set; } = 1;

    public override void _Process(double delta)
    {
        for (int i = _thunder.Count - 1; i >= 0; i--)
        {
            var (left, distance) = _thunder[i];
            if (left > delta) { _thunder[i] = (left - delta, distance); continue; }
            _thunder.RemoveAt(i);
            float loud = Math.Clamp(1.25f - distance / 220f, 0.3f, 1f);
            _player.PlayOwn(Sound.Thunder, _weather.Sheltered ? loud * 0.6f : loud, distance > 110 ? 0.85f : 1);
        }

        _timer -= delta;
        if (_timer > 0) return;
        _timer = 0.25;

        var head = (Listener() + new Vec3d(0, 1.6, 0)).ToBlockPos();
        int sky = _client.World.IsLoaded(head.X, head.Y, head.Z) ? LightRegion.At(_client.World, head.X, head.Y, head.Z).Sky : 15;
        bool under = Underwater(), roofed = _weather.Sheltered;
        _player.Muffled = under;
        _player.SetBed(Sound.LoopUnder, under ? 1 : 0);

        // Regen: draußen rauscht er, im Wald tropft er aufs Laub, im Haus trommelt er aufs Dach, tief in der Höhle hört man ihn nicht
        var (roof, leaves) = NatureNoise.Over(_client.World, head, roofed);
        Outside = under ? 0 : NatureNoise.Outside(roof, leaves, sky);
        var (open, drumming, canopy) = NatureNoise.Rain(under ? 0 : _weather.Precipitation * (1 - _weather.SnowShare), roof, leaves, sky);
        _player.SetBed(Sound.LoopRain, open);
        _player.SetBed(Sound.LoopRoof, drumming);
        _player.SetBed(Sound.LoopCanopy, canopy);

        // Wind: leise im Freien, kräftiger auf Höhen und bei Sturm; je weniger Himmel, desto stiller
        float height = (float)Math.Clamp((head.Y - WorldConstants.SeaLevel) / 60.0, 0, 1);
        float wind = 0.18f + 0.55f * height + 0.45f * Math.Max(0, _weather.Overcast - 0.3f);
        wind *= Math.Clamp((sky - 7) / 7f, 0, 1) * (roofed ? 0.6f : 1);
        _player.SetBed(Sound.LoopWind, under ? 0 : wind);

        // Höhle: ab und zu tropft es irgendwo
        if (sky > 0 || head.Y >= WorldConstants.SeaLevel - 4 || under) return;
        _drip -= 0.25;
        if (_drip > 0) return;
        _drip = 2.5 + _rng.NextDouble() * 7;
        var at = head.Center + new Vec3d((_rng.NextDouble() - 0.5) * 14, _rng.NextDouble() * 4 - 1, (_rng.NextDouble() - 0.5) * 14);
        _player.Play(Sound.Drip, at, 1, 0.85f + (float)_rng.NextDouble() * 0.3f);
    }
}
