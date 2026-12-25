using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Math;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Audio;

/// <summary>
/// Spielt die berechneten Klänge (<see cref="Synth"/>): räumlich für alles in der Welt, ohne Ort für das, was man selbst tut.
/// </summary>
public partial class SoundPlayer : Node3D
{
    private const int Voices = 32, OwnVoices = 8;

    /// <summary>Die berechneten Werte bleiben über Welten hinweg erhalten.</summary>
    private static readonly ConcurrentDictionary<(Sound, int), byte[]> Rendered = new();
    private static Task? _warming;

    private readonly WorldRenderer _renderer;
    private readonly AudioStreamPlayer3D[] _voices = new AudioStreamPlayer3D[Voices];
    private readonly AudioStreamPlayer[] _own = new AudioStreamPlayer[OwnVoices];
    private readonly Dictionary<(Sound, int), AudioStreamWav> _streams = new();
    private readonly Random _rng = new();
    private int _next, _nextOwn;
    private readonly Dictionary<(Sound Sound, Vec3d At), Loop> _loops = new();
    private readonly List<(Sound, Vec3d)> _faded = new();
    private readonly Dictionary<Sound, (AudioStreamPlayer Voice, float Level, float Target)> _beds = new();
    private AudioEffectLowPassFilter? _muffle;

    /// <summary>Ein räumlicher Dauerklang; er schwillt an und ab, statt mitten im Rauschen anzufangen oder abzureißen.</summary>
    private sealed class Loop
    {
        public required AudioStreamPlayer3D Voice { get; init; }
        public float Gain, Level, Shown = -1;
        public bool Wanted;
    }

    /// <summary>So rasch schwellen räumliche Dauerklänge an und ab (Anteil je Sekunde).</summary>
    private const float LoopFade = 2.2f;

    /// <summary>Für den Probelauf: welche Dauerklänge gerade laufen (was nur noch ausklingt, zählt nicht).</summary>
    public IEnumerable<Sound> Looping
    {
        get
        {
            foreach (var (key, loop) in _loops)
                if (loop.Wanted) yield return key.Sound;
        }
    }

    /// <summary>Für den Probelauf: wie laut dieser Dauerklang an seiner lautesten Stelle gerade ist, 0 bis 1.</summary>
    public float LoopLevel(Sound sound)
    {
        float most = 0;
        foreach (var (key, loop) in _loops)
            if (key.Sound == sound) most = Math.Max(most, loop.Gain * loop.Level);
        return most;
    }

    public SoundPlayer(WorldRenderer renderer) => _renderer = renderer;

    /// <summary>Für den Probelauf: wie oft jeder Klang abgespielt wurde.</summary>
    public Dictionary<Sound, int> Played { get; } = new();

    public int PlayedCount(Sound s) => Played.GetValueOrDefault(s);

    public override void _Ready()
    {
        for (int i = 0; i < Voices; i++)
        {
            _voices[i] = new AudioStreamPlayer3D { UnitSize = 4, AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance };
            AddChild(_voices[i]);
        }
        for (int i = 0; i < OwnVoices; i++)
        {
            _own[i] = new AudioStreamPlayer();
            AddChild(_own[i]);
        }
        AudioBuses.Apply();
        // unter Wasser klingt alles dumpf: ein Filter auf der Ausgabe, sonst abgeschaltet
        if (AudioServer.GetBusEffectCount(0) == 0) AudioServer.AddBusEffect(0, new AudioEffectLowPassFilter { CutoffHz = 700 });
        _muffle = AudioServer.GetBusEffect(0, 0) as AudioEffectLowPassFilter;
        AudioServer.SetBusEffectEnabled(0, 0, false);
        Warm();
    }

    /// <summary>Alle Klänge im Hintergrund vorrechnen, damit beim ersten Abspielen nichts stockt.</summary>
    private static void Warm() => _warming ??= Task.Run(() =>
    {
        foreach (var sound in Enum.GetValues<Sound>())
        {
            if (sound == Sound.None) continue;
            for (int v = 0; v < Sounds.Info(sound).Variants; v++) Bytes(sound, v);
        }
    });

    private static byte[] Bytes(Sound sound, int variant) =>
        Rendered.GetOrAdd((sound, variant), static key => Synth.Pcm16(Synth.Render(key.Item1, key.Item2)));

    private AudioStreamWav Stream(Sound sound, int variant)
    {
        if (!_streams.TryGetValue((sound, variant), out var stream)) _streams[(sound, variant)] = stream = Wave(sound, variant);
        return stream;
    }

    /// <summary>Der Klang, wie Godot ihn spielt.</summary>
    internal static AudioStreamWav Wave(Sound sound, int variant)
    {
        var data = Bytes(sound, variant);
        var stream = new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = Synth.Rate,
            Stereo = false,
            Data = data,
        };
        if (Sounds.Info(sound).Loop)
        {
            stream.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
            stream.LoopBegin = 0;
            stream.LoopEnd = data.Length / 2;
        }
        return stream;
    }

    private bool Known(Sound sound) => sound != Sound.None && Enum.IsDefined(sound);

    private (AudioStreamWav Stream, float Db, float Pitch) Prepare(Sound sound, float gain, float pitch)
    {
        var info = Sounds.Info(sound);
        Played[sound] = PlayedCount(sound) + 1;
        float jitter = 0.95f + (float)_rng.NextDouble() * 0.1f;
        return (Stream(sound, _rng.Next(info.Variants)), Mathf.LinearToDb(Math.Max(info.Gain * gain, 0.001f)), pitch * jitter);
    }

    /// <summary>Ein Klang an einer Stelle in der Welt.</summary>
    public void Play(Sound sound, Vec3d at, float gain = 1, float pitch = 1)
    {
        if (!Known(sound)) return;
        var voice = Free(_voices, ref _next, v => v.Playing);
        var (stream, db, scale) = Prepare(sound, gain, pitch);
        voice.Stream = stream;
        voice.Bus = AudioBuses.Of(sound);
        voice.VolumeDb = db;
        voice.PitchScale = scale;
        voice.MaxDistance = Sounds.Info(sound).Range;
        voice.Position = _renderer.ToLocal(at);
        voice.Play();
    }

    /// <summary>Ein Klang vom Spieler selbst (Schritte): immer in der Mitte.</summary>
    public void PlayOwn(Sound sound, float gain = 1, float pitch = 1)
    {
        if (!Known(sound)) return;
        var voice = Free(_own, ref _nextOwn, v => v.Playing);
        var (stream, db, scale) = Prepare(sound, gain, pitch);
        voice.Stream = stream;
        voice.Bus = AudioBuses.Of(sound);
        voice.VolumeDb = db;
        voice.PitchScale = scale;
        voice.Play();
    }

    /// <summary>
    /// Die Dauerklänge, die jetzt laufen sollen (Maschinen, Feuer, Wasser): neue beginnen, alle anderen verstummen, die bleibenden
    /// ändern nur Ort (der Nullpunkt der Zeichnung wandert) und Lautstärke.
    /// </summary>
    public void SetLoops(IReadOnlyList<(Sound Sound, Vec3d At, float Gain)> wanted)
    {
        foreach (var loop in _loops.Values) loop.Wanted = false;
        foreach (var (sound, at, gain) in wanted)
        {
            if (!Known(sound)) continue;
            if (!_loops.TryGetValue((sound, at), out var loop))
            {
                var info = Sounds.Info(sound);
                var voice = new AudioStreamPlayer3D
                {
                    UnitSize = 4, AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance, Bus = AudioBuses.Of(sound),
                    Stream = Stream(sound, 0), MaxDistance = info.Range, PitchScale = 0.97f + (float)_rng.NextDouble() * 0.06f, VolumeDb = -80,
                };
                AddChild(voice);
                _loops[(sound, at)] = loop = new Loop { Voice = voice };
                Played[sound] = PlayedCount(sound) + 1;
                // an beliebiger Stelle anfangen, damit gleiche Maschinen nebeneinander nicht im Gleichtakt klingen
                voice.Position = _renderer.ToLocal(at);
                voice.Play((float)(_rng.NextDouble() * voice.Stream.GetLength()));
            }
            loop.Voice.Position = _renderer.ToLocal(at);
            loop.Gain = gain;
            loop.Wanted = true;
        }
    }

    private void FadeLoops(float dt)
    {
        foreach (var (key, loop) in _loops)
        {
            loop.Level = Mathf.MoveToward(loop.Level, loop.Wanted ? 1 : 0, dt * LoopFade);
            if (loop.Level <= 0 && !loop.Wanted) _faded.Add(key);
            float loud = loop.Gain * loop.Level;
            if (Math.Abs(loud - loop.Shown) < 0.002f) continue;
            loop.Shown = loud;
            loop.Voice.VolumeDb = Mathf.LinearToDb(Math.Max(Sounds.Info(key.Sound).Gain * loud, 0.0001f));
        }
        if (_faded.Count == 0) return;
        foreach (var key in _faded)
        {
            _loops[key].Voice.QueueFree();
            _loops.Remove(key);
        }
        _faded.Clear();
    }

    public bool Muffled
    {
        set
        {
            if (_muffle is not null && AudioServer.IsBusEffectEnabled(0, 0) != value) AudioServer.SetBusEffectEnabled(0, 0, value);
        }
    }

    public override void _ExitTree() => Muffled = false;

    /// <summary>Ein Klang rundum ohne Ort (Regen, Wind): <paramref name="gain"/> 0 bis 1, weich nachgeführt.</summary>
    public void SetBed(Sound sound, float gain)
    {
        if (!_beds.TryGetValue(sound, out var bed))
        {
            if (gain <= 0.001f) return;
            var voice = new AudioStreamPlayer { Stream = Stream(sound, 0), Bus = AudioBuses.Of(sound), VolumeDb = -80 };
            AddChild(voice);
            voice.Play((float)(_rng.NextDouble() * voice.Stream.GetLength()));
            Played[sound] = PlayedCount(sound) + 1;
            bed = (voice, 0, 0);
        }
        _beds[sound] = bed with { Target = Math.Clamp(gain, 0, 1) };
    }

    public float BedLevel(Sound sound) => _beds.TryGetValue(sound, out var bed) ? bed.Level : 0;

    public override void _Process(double delta)
    {
        if (_loops.Count > 0) FadeLoops((float)delta);
        if (_beds.Count == 0) return;
        foreach (var sound in new List<Sound>(_beds.Keys))
        {
            var bed = _beds[sound];
            float level = Mathf.MoveToward(bed.Level, bed.Target, (float)delta * 0.7f);
            if (level <= 0 && bed.Target <= 0)
            {
                bed.Voice.QueueFree();
                _beds.Remove(sound);
                continue;
            }
            bed.Voice.VolumeDb = Mathf.LinearToDb(Math.Max(Sounds.Info(sound).Gain * level, 0.0001f));
            _beds[sound] = bed with { Level = level };
        }
    }

    /// <summary>Eine freie Stimme, sonst die am längsten laufende.</summary>
    private static T Free<T>(T[] voices, ref int next, Func<T, bool> busy)
    {
        for (int i = 0; i < voices.Length; i++)
        {
            int k = (next + i) % voices.Length;
            if (busy(voices[k])) continue;
            next = (k + 1) % voices.Length;
            return voices[k];
        }
        var oldest = voices[next];
        next = (next + 1) % voices.Length;
        return oldest;
    }
}
