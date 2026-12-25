using System;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Math;

namespace Selfcraft.Game.Audio;

/// <summary>Dauerklänge, die mit etwas mitfahren: Wer die Stimme holt, stellt sie in jedem Bild und gibt sie mit QueueFree zurück.</summary>
public partial class SoundPlayer
{
    public AudioStreamPlayer3D Ride(Sound sound)
    {
        var voice = new AudioStreamPlayer3D
        {
            UnitSize = 4, AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance,
            Stream = Stream(sound, 0), Bus = AudioBuses.Of(sound), MaxDistance = Sounds.Info(sound).Range, VolumeDb = -80,
        };
        AddChild(voice);
        voice.Play((float)(_rng.NextDouble() * voice.Stream.GetLength()));
        Played[sound] = PlayedCount(sound) + 1;
        return voice;
    }

    public void Move(AudioStreamPlayer3D voice, Sound sound, Vec3d at, float gain, float pitch)
    {
        voice.Position = _renderer.ToLocal(at);
        voice.VolumeDb = Mathf.LinearToDb(Math.Max(Sounds.Info(sound).Gain * gain, 0.0001f));
        voice.PitchScale = pitch;
    }
}
