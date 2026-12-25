using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Math;
using Selfcraft.Game.Audio;

namespace Selfcraft.Game.World;

/// <summary>Stimmen für alle Boote in Hörweite, das eigene und die der Mitspieler. Was klingt, sagt <see cref="BoatNoise"/>.</summary>
public sealed class BoatSounds(SoundPlayer audio, GameClient client)
{
    /// <summary>Leiser lohnt keine Stimme.</summary>
    private const float Least = 0.01f;

    private sealed record Heard(BoatNoise Noise, Dictionary<Sound, AudioStreamPlayer3D> Voices);

    private readonly Dictionary<int, Heard> _boats = new();
    private readonly List<int> _gone = new();
    private readonly Random _rng = new();

    /// <summary>In jedem Bild, nachdem die Boote gefahren sind; <paramref name="listener"/>: wo man selbst ist.</summary>
    public void Show(Vec3d listener, double delta)
    {
        foreach (var boat in client.Boats.Values)
        {
            if (!_boats.TryGetValue(boat.Id, out var heard) || heard.Noise.Boat != boat)
            {
                if (heard is not null) Silence(heard);
                _boats[boat.Id] = heard = new Heard(new BoatNoise(boat, _rng), new());
            }
            var at = boat.Position + new Vec3d(0, boat.Def.Draft, 0);
            double far = (at - listener).Length;
            heard.Noise.Step(client.Wind, delta, (sound, gain, pitch) =>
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
        if (_boats.Count == client.Boats.Count) return;
        foreach (int id in _boats.Keys)
            if (!client.Boats.ContainsKey(id)) _gone.Add(id);
        foreach (int id in _gone)
        {
            Silence(_boats[id]);
            _boats.Remove(id);
        }
        _gone.Clear();
    }

    private static void Silence(Heard heard)
    {
        foreach (var voice in heard.Voices.Values) voice.QueueFree();
        heard.Voices.Clear();
    }
}
