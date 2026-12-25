using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Math;
using Selfcraft.Game.Audio;

namespace Selfcraft.Game.World;

/// <summary>Stimmen für alle Loren und Loks in Hörweite. Was klingt, sagt <see cref="WagonNoise"/>.</summary>
public sealed class WagonSounds(SoundPlayer audio, GameClient client)
{
    /// <summary>Leiser lohnt keine Stimme.</summary>
    private const float Least = 0.01f;

    private sealed record Heard(WagonNoise Noise, Dictionary<Sound, AudioStreamPlayer3D> Voices);

    private readonly Dictionary<int, Heard> _wagons = new();
    private readonly List<int> _gone = new();
    private readonly Random _rng = new();

    /// <summary>In jedem Bild, nachdem die Fahrzeuge gerollt sind; <paramref name="listener"/>: wo man selbst ist.</summary>
    public void Show(Vec3d listener, double delta)
    {
        foreach (var wagon in client.Wagons.Values)
        {
            if (!_wagons.TryGetValue(wagon.Id, out var heard) || heard.Noise.Wagon != wagon)
            {
                if (heard is not null) Silence(heard);
                _wagons[wagon.Id] = heard = new Heard(new WagonNoise(wagon, _rng), new());
            }
            var at = wagon.Position + new Vec3d(0, 0.3, 0);
            double far = (at - listener).Length;
            heard.Noise.Step(delta, (sound, gain, pitch) =>
            {
                if (far <= Sounds.Info(sound).Range) audio.Play(sound, at, gain, pitch);
            });
            foreach (var (sound, gain, pitch) in heard.Noise.Loops)
            {
                bool wanted = gain > Least && far <= Sounds.Info(sound).Range;
                if (heard.Voices.TryGetValue(sound, out var voice) != wanted)
                {
                    if (wanted) heard.Voices[sound] = voice = audio.Ride(sound);
                    else
                    {
                        voice!.QueueFree();
                        heard.Voices.Remove(sound);
                    }
                }
                if (wanted) audio.Move(voice!, sound, at, gain, pitch);
            }
        }
        if (_wagons.Count == client.Wagons.Count) return;
        foreach (int id in _wagons.Keys)
            if (!client.Wagons.ContainsKey(id)) _gone.Add(id);
        foreach (int id in _gone)
        {
            Silence(_wagons[id]);
            _wagons.Remove(id);
        }
        _gone.Clear();
    }

    private static void Silence(Heard heard)
    {
        foreach (var voice in heard.Voices.Values) voice.QueueFree();
        heard.Voices.Clear();
    }
}
