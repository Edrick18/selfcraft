using System;
using Godot;
using Selfcraft.Core.Audio;

namespace Selfcraft.Game.Audio;

/// <summary>
/// Drei Regler im Pausenmenü: alles, die Landschaft ringsum und die Bedienung. Landschaft und Bedienung haben je einen eigenen Bus, der in den
/// Hauptbus läuft; dort liegt auch das Dumpfe unter Wasser.
/// </summary>
public static class AudioBuses
{
    private static readonly StringName Master = "Master", Nature = "Natur", Handling = "Bedienung";

    public static StringName Of(Sound sound) => Sounds.GroupOf(sound) switch
    {
        SoundGroup.Nature => Nature,
        SoundGroup.Handling => Handling,
        _ => Master,
    };

    /// <summary>Legt die Busse an, falls sie noch fehlen, und stellt alle Lautstärken nach <see cref="GameSettings"/>.</summary>
    public static void Apply()
    {
        Set(0, GameSettings.Volume);
        Set(Index(Nature), GameSettings.NatureVolume);
        Set(Index(Handling), GameSettings.HandlingVolume);
    }

    private static int Index(StringName name)
    {
        int index = AudioServer.GetBusIndex(name);
        if (index >= 0) return index;
        index = AudioServer.BusCount;
        AudioServer.AddBus(index);
        AudioServer.SetBusName(index, name);
        AudioServer.SetBusSend(index, Master);
        return index;
    }

    private static void Set(int bus, float volume)
    {
        AudioServer.SetBusMute(bus, volume <= 0.001f);
        AudioServer.SetBusVolumeDb(bus, Mathf.LinearToDb(Math.Max(volume, 0.001f)));
    }
}
