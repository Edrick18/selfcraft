using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Math;

namespace Selfcraft.Game.Audio;

/// <summary>Dauerklänge, die mit etwas mitfahren: Wer die Stimme holt, stellt sie in jedem Bild und gibt sie mit QueueFree zurück.</summary>
public partial class SoundPlayer
{
    /// <summary>Was die mitfahrenden Stimmen spielen; ohne Eintrag wartet die Stimme noch auf ihren Klang.</summary>
    private readonly Dictionary<AudioStreamPlayer3D, Clip> _riding = new();

    public AudioStreamPlayer3D Ride(Sound sound)
    {
        var voice = Placed();
        Tune(voice, sound);
        AddChild(voice);
        Played[sound] = PlayedCount(sound) + 1;
        return voice;
    }

    public void Move(AudioStreamPlayer3D voice, Sound sound, Vec3d at, float gain, float pitch)
    {
        voice.Position = _renderer.ToLocal(at);
        voice.PitchScale = pitch;
        if (!_riding.TryGetValue(voice, out var clip))
        {
            if (Lasting(sound) is not { } ready) return;
            _riding[voice] = clip = ready;
            voice.Stream = clip.Stream;
            voice.TreeExiting += () => _riding.Remove(voice);
            voice.Play((float)(_rng.NextDouble() * clip.Seconds));
            Heard?.Invoke(sound, at);
        }
        Loud(voice, sound, clip, gain, 0, Hearing is { } ear ? (at - ear.Ear).Length : 0);
    }
}
