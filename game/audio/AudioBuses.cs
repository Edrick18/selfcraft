using System;
using Godot;
using Selfcraft.Core.Audio;

namespace Selfcraft.Game.Audio;

/// <summary>
/// Vier Regler im Pausenmenü: alles, die Landschaft ringsum, die Bedienung und die Musik. Die Wege: Was an einem Ort klingt, läuft über „Raum“ und bekommt dort
/// den Nachhall; die Landschaft hat davor ihren eigenen Bus. Regen, Wind und Donner kommen über „Draußen“ (<see cref="Hearing"/> macht sie im Haus
/// dumpf), Bedienung und Musik gehen geradewegs hinaus. Am Ende liegen das Dumpfe unter Wasser und der Begrenzer.
/// </summary>
public static class AudioBuses
{
    private static readonly StringName Master = "Master", Room = "Raum", Nature = "Natur", Outdoors = "Draußen", Handling = "Bedienung";

    /// <summary>Der Weg der Musik (<see cref="MusicPlayer"/>): ohne Raum und ohne Wände.</summary>
    public static readonly StringName Music = "Musik";

    /// <summary>Höher schlägt nichts aus: Darüber gäbe der Ausgang nur Kratzen.</summary>
    private const float Ceiling = -1;

    public static StringName Of(Sound sound) => Sounds.GroupOf(sound) switch
    {
        SoundGroup.Nature => Sounds.FromOutdoors(sound) ? Outdoors : Nature,
        SoundGroup.Handling => Handling,
        _ => Room,
    };

    /// <summary>Legt die Busse an, falls sie noch fehlen, und stellt alle Lautstärken nach <see cref="GameSettings"/>.</summary>
    public static void Apply()
    {
        Build();
        Set(0, GameSettings.Volume);
        Set(AudioServer.GetBusIndex(Nature), GameSettings.NatureVolume);
        Set(AudioServer.GetBusIndex(Outdoors), GameSettings.NatureVolume);
        Set(AudioServer.GetBusIndex(Handling), GameSettings.HandlingVolume);
        Set(AudioServer.GetBusIndex(Music), GameSettings.MusicVolume);
    }

    /// <summary>Unter Wasser klingt alles dumpf; sonst abgeschaltet.</summary>
    public static bool Under
    {
        set
        {
            if (AudioServer.IsBusEffectEnabled(0, 0) != value) AudioServer.SetBusEffectEnabled(0, 0, value);
        }
    }

    /// <summary>Der Nachhall des Raums, in dem man steht; <see cref="Echo.None"/> schaltet ihn ab.</summary>
    public static void Reverb(Echo echo)
    {
        int bus = AudioServer.GetBusIndex(Room);
        bool on = echo.Db > -46;
        if (AudioServer.IsBusEffectEnabled(bus, 0) != on) AudioServer.SetBusEffectEnabled(bus, 0, on);
        if (!on) return;
        var reverb = (AudioEffectReverb)AudioServer.GetBusEffect(bus, 0);
        reverb.RoomSize = (float)Acoustics.RoomSize(echo.Seconds);
        reverb.Damping = (float)echo.Damping;
        reverb.Wet = (float)Acoustics.Wet(echo);
    }

    /// <summary>Bis zu welcher Frequenz man draußen hört.</summary>
    public static void Window(double hz)
    {
        int bus = AudioServer.GetBusIndex(Outdoors);
        bool on = hz < 16000;
        if (AudioServer.IsBusEffectEnabled(bus, 0) != on) AudioServer.SetBusEffectEnabled(bus, 0, on);
        if (on) ((AudioEffectLowPassFilter)AudioServer.GetBusEffect(bus, 0)).CutoffHz = (float)hz;
    }

    private static void Build()
    {
        if (AudioServer.GetBusIndex(Handling) >= 0) return;
        AudioServer.AddBusEffect(0, new AudioEffectLowPassFilter { CutoffHz = 700 });
        AudioServer.SetBusEffectEnabled(0, 0, false);
        AudioServer.AddBusEffect(0, new AudioEffectHardLimiter { CeilingDb = Ceiling });
        // ein Bus darf nur in einen gehen, der vor ihm steht
        Effect(Add(Room, Master), new AudioEffectReverb { Dry = 1, Wet = 0, Spread = 1, Hipass = 0.05f, PredelayMsec = 20, PredelayFeedback = 0 });
        Add(Nature, Room);
        Effect(Add(Outdoors, Master), new AudioEffectLowPassFilter { CutoffHz = 16000, Resonance = 0.5f });
        Add(Music, Master);
        Add(Handling, Master);
    }

    private static int Add(StringName name, StringName into)
    {
        int index = AudioServer.BusCount;
        AudioServer.AddBus(index);
        AudioServer.SetBusName(index, name);
        AudioServer.SetBusSend(index, into);
        return index;
    }

    private static void Effect(int bus, AudioEffect effect)
    {
        AudioServer.AddBusEffect(bus, effect);
        AudioServer.SetBusEffectEnabled(bus, 0, false);
    }

    private static void Set(int bus, float volume)
    {
        AudioServer.SetBusMute(bus, volume <= 0.001f);
        AudioServer.SetBusVolumeDb(bus, Mathf.LinearToDb(Math.Max(volume, 0.001f)));
    }
}
