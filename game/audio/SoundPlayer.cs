using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Math;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Audio;

/// <summary>
/// Spielt die Klänge aus der <see cref="SoundBank"/>: räumlich für alles in der Welt, ohne Ort für das, was man selbst tut.
/// </summary>
public partial class SoundPlayer : Node3D
{
    private const int Voices = 32, OwnVoices = 8;

    private readonly WorldRenderer _renderer;
    private readonly AudioStreamPlayer3D[] _voices = new AudioStreamPlayer3D[Voices];
    private readonly AudioStreamPlayer[] _own = new AudioStreamPlayer[OwnVoices];
    private readonly Sound[] _ownSound = new Sound[OwnVoices];
    private readonly (float Db, double Left, double Total)[] _ownFade = new (float, double, double)[OwnVoices]; // Total 0: klingt aus, wie er ist
    private int _fading;
    private readonly Random _rng = new();
    private int _next, _nextOwn;
    private readonly Dictionary<(Sound Sound, Vec3d At), Loop> _loops = new();
    private readonly List<(Sound, Vec3d)> _faded = new();
    private readonly Dictionary<Sound, Bed> _beds = new();
    private readonly List<Sound> _still = new();

    /// <summary>Ein räumlicher Dauerklang; er schwillt an und ab, statt mitten im Rauschen anzufangen oder abzureißen.</summary>
    private sealed class Loop
    {
        public required AudioStreamPlayer3D Voice { get; init; }
        public required Clip Clip { get; init; }
        public required float Own { get; init; }
        public float Gain, Level, Shown = -1, Pitch = 1, PitchTarget = 1;
        public double Walls, WallsTarget, Blocks, Heard = -1; // was dazwischen steht (dB), wie weit weg, beides zusammen beim letzten Stellen
        public bool Wanted;
    }

    /// <summary>Ein Klang rundum. Gibt es ihn leicht und stark (<see cref="SoundFiles.ByStrength"/>), laufen beide, und die Stärke blendet dazwischen.</summary>
    private sealed class Bed
    {
        public required (AudioStreamPlayer Voice, Clip Clip)[] Layers { get; init; }
        public float Level, Target, Strength, StrengthTarget;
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

    /// <summary>Für den Probelauf: wie laut dieser Dauerklang an seiner lautesten Stelle gerade ist, 0 bis 1; Wände zählen mit, die Entfernung nicht.</summary>
    public float LoopLevel(Sound sound)
    {
        float most = 0;
        foreach (var (key, loop) in _loops)
            if (key.Sound == sound) most = Math.Max(most, loop.Gain * loop.Level * (float)Loudness.FromDb(Acoustics.Dampen(loop.Walls, 0, 0).Db));
        return most;
    }

    /// <summary>Für den Probelauf: wie schnell der erste laufende Dauerklang dieser Art gerade läuft, 0 ohne einen.</summary>
    public float LoopPitch(Sound sound)
    {
        foreach (var (key, loop) in _loops)
            if (key.Sound == sound && loop.Wanted) return loop.Voice.PitchScale;
        return 0;
    }

    public SoundPlayer(WorldRenderer renderer) => _renderer = renderer;

    /// <summary>Das Ohr im Raum; ohne (im Hauptmenü) ist überall freie Bahn.</summary>
    public Hearing? Hearing { get; set; }

    /// <summary>Wie laut draußen hier ist, 0 bis 1: Damit kommt, was über <see cref="Sounds.FromOutdoors"/> klingt.</summary>
    public float Outside { get; set; } = 1;

    /// <summary>Für den Probelauf: wie oft jeder Klang abgespielt wurde.</summary>
    public Dictionary<Sound, int> Played { get; } = new();

    /// <summary>Ein Klang aus der Welt kommt gerade an, und woher (null: von überall); nicht, was man selbst tut (<see cref="Core.Client.SoundCaptions"/>).</summary>
    public event Action<Sound, Vec3d?>? Heard;

    /// <summary>Ein Klang mit eigener Stimme (Instrument, Schallplatte) beginnt hier.</summary>
    public void Announce(Sound sound, Vec3d at)
    {
        Heard?.Invoke(sound, at);
        Played[sound] = PlayedCount(sound) + 1;
        PlayedAt[sound] = at;
    }

    /// <summary>Für den Probelauf: was zuletzt einmal abgespielt wurde.</summary>
    public Clip? Latest { get; private set; }

    public int PlayedCount(Sound s) => Played.GetValueOrDefault(s);

    /// <summary>Für den Probelauf: wo jeder Klang zuletzt gespielt wurde; null, wenn er keinen Ort hat.</summary>
    public Dictionary<Sound, Vec3d?> PlayedAt { get; } = new();

    public override void _Ready()
    {
        for (int i = 0; i < Voices; i++) AddChild(_voices[i] = Placed());
        for (int i = 0; i < OwnVoices; i++)
        {
            _own[i] = new AudioStreamPlayer();
            AddChild(_own[i]);
        }
        AudioBuses.Apply();
        SoundBank.Warm();
    }

    /// <summary>
    /// Eine Stimme mit Ort. Lauter als nahe am Klang wird es nicht, dahinter halbiert es sich mit jeder Verdopplung (<see cref="Sounds.Carry"/>).
    /// Den Höhenverlust stellt <see cref="Loud"/>.
    /// </summary>
    internal static AudioStreamPlayer3D Placed() => new() { AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance, AttenuationFilterDb = 0, VolumeDb = -80, AreaMask = 0 }; // ohne Maske fragt Godot je Stimme und Takt die Physik nach Hallräumen

    internal static void Tune(AudioStreamPlayer3D voice, Sound sound)
    {
        voice.Bus = AudioBuses.Of(sound, placed: true);
        voice.UnitSize = Sounds.Near(sound);
        voice.MaxDistance = Sounds.Info(sound).Range;
    }

    /// <summary>
    /// Stellt eine Stimme mit Ort: <paramref name="walls"/> dB nimmt, was dazwischen steht, <paramref name="blocks"/> ist sie weg. Wie viele Höhen fehlen,
    /// rechnet Godot aus seiner eigenen Lautstärke; der Wert wird so gewählt, dass <see cref="Acoustics.Dampen"/> herauskommt.
    /// <paramref name="dull"/>: so viele dB fehlen den Höhen über 3 kHz schon an der Quelle.
    /// </summary>
    internal static void Loud(AudioStreamPlayer3D voice, Sound sound, Clip clip, float gain, double walls, double blocks, float dull = 0)
    {
        var (db, highs, hz) = Acoustics.Dampen(walls, blocks, Sounds.Near(sound));
        if (dull > 0) (highs, hz) = (highs - dull, Math.Min(hz, 3000));
        voice.MaxDb = voice.VolumeDb = SoundBank.Db(sound, clip, gain, true) + (float)db;
        double open = 1 - Math.Min(1, Loudness.FromDb(voice.VolumeDb) * Sounds.Carry(sound, blocks));
        voice.AttenuationFilterDb = (float)Math.Max(-80, highs / Math.Max(open, 0.05));
        voice.AttenuationFilterCutoffHz = (float)hz;
    }

    private (double Walls, double Blocks) Way(Vec3d at) => Hearing is { } ear ? (ear.Walls(at), (at - ear.Ear).Length) : (0, 0);

    private Clip? Prepare(Sound sound)
    {
        if (!SoundBank.Known(sound) || Muted.Contains(sound)) return null;
        Played[sound] = PlayedCount(sound) + 1;
        return Latest = OnlyVariant is { } variant ? SoundBank.Take(sound, variant) : SoundBank.Take(sound);
    }

    /// <summary>Für den Probelauf: jeder Klang genau so laut und so hoch, wie die Tabelle sagt.</summary>
    public bool Steady { get; set; }

    /// <summary>Für den Probelauf: Diese einzelnen Klänge bleiben aus, damit man misst, was ohne sie übrig ist.</summary>
    public HashSet<Sound> Muted { get; } = [];

    /// <summary>Für den Probelauf: immer diese Spielart; null: reihum.</summary>
    public int? OnlyVariant { get; set; }

    /// <summary>Kein Klang ist zweimal gleich (<see cref="Sounds.Spread"/>).</summary>
    private (float Gain, float Pitch) Vary(Sound sound)
    {
        if (Steady) return (1, 1);
        var (pitch, quieter) = Sounds.Spread(sound);
        return (quieter > 0 ? (float)Loudness.FromDb(-quieter * _rng.NextDouble()) : 1, 1 + pitch * (2 * (float)_rng.NextDouble() - 1));
    }

    /// <summary>Ein Klang an einer Stelle in der Welt.</summary>
    public void Play(Sound sound, Vec3d at, float gain = 1, float pitch = 1)
    {
        var (walls, blocks) = Way(at);
        if (!Sounds.Reaches(sound, gain, walls, blocks)) return;
        Heard?.Invoke(sound, at);
        Begin(sound, at, gain, pitch, walls, blocks, 0);
        PlayedAt[sound] = at;
    }

    /// <summary>Ein eigener Schritt: unten bei dem Fuß, der ihn tut, damit links und rechts zu unterscheiden sind. <paramref name="dull"/>: siehe <see cref="Loud"/>.</summary>
    public void PlayStep(Sound sound, Vec3d foot, float gain, float pitch, float dull)
    {
        Begin(sound, foot, gain, pitch, 0, 0, dull);
        PlayedAt[sound] = null;
    }

    private void Begin(Sound sound, Vec3d at, float gain, float pitch, double walls, double blocks, float dull)
    {
        if (Prepare(sound) is not { } clip) return;
        var voice = Free(_voices, ref _next, v => v.Playing);
        var vary = Vary(sound);
        voice.Stream = clip.Stream;
        Tune(voice, sound);
        Loud(voice, sound, clip, gain * vary.Gain, walls, blocks, dull);
        voice.PitchScale = Sounds.Natural(sound, pitch * vary.Pitch);
        voice.Position = _renderer.ToLocal(at);
        voice.Play();
    }

    /// <summary>
    /// Ein Klang vom Spieler selbst: immer in der Mitte. <paramref name="outdoors"/>: Er kommt von draußen, im Haus also gedämpft. Gibt zurück, wie viele
    /// Sekunden er klingt, 0: gar nicht.
    /// </summary>
    public double PlayOwn(Sound sound, float gain = 1, float pitch = 1, bool outdoors = false)
    {
        if (Prepare(sound) is not { } clip) return 0;
        var voice = Free(_own, ref _nextOwn, v => v.Playing);
        int slot = Array.IndexOf(_own, voice);
        _ownSound[slot] = sound;
        _ownFade[slot] = default;
        voice.Stream = clip.Stream;
        var vary = Vary(sound);
        if (Sounds.FromOutdoors(sound)) Heard?.Invoke(sound, null);
        outdoors |= Sounds.FromOutdoors(sound);
        voice.Bus = AudioBuses.Of(sound, outdoors: outdoors);
        voice.VolumeDb = SoundBank.Db(sound, clip, gain * vary.Gain * (outdoors ? Outside : 1), false);
        voice.PitchScale = Sounds.Natural(sound, pitch * vary.Pitch);
        voice.Play();
        PlayedAt[sound] = null;
        return clip.Seconds / voice.PitchScale;
    }

    /// <summary>Blendet jeden dieser Klänge, der mit <see cref="PlayOwn"/> begann und noch läuft, in <paramref name="seconds"/> aus.</summary>
    public void FadeOwn(Sound sound, double seconds)
    {
        for (int i = 0; i < OwnVoices; i++)
        {
            if (_ownSound[i] != sound || !_own[i].Playing || _ownFade[i].Total > 0) continue;
            _ownFade[i] = (_own[i].VolumeDb, seconds, seconds);
            _fading++;
        }
    }

    private void FadeOwns(double dt)
    {
        _fading = 0;
        for (int i = 0; i < OwnVoices; i++)
        {
            var (db, left, total) = _ownFade[i];
            if (total <= 0) continue;
            left -= dt;
            if (left > 0 && _own[i].Playing)
            {
                _own[i].VolumeDb = db + (float)Loudness.ToDb(left / total);
                _ownFade[i] = (db, left, total);
                _fading++;
                continue;
            }
            _own[i].Stop();
            _ownFade[i] = default;
        }
    }

    /// <summary>
    /// Die Dauerklänge, die jetzt laufen sollen (Maschinen, Feuer, Wasser): neue beginnen, alle anderen verstummen, die bleibenden
    /// ändern nur Ort (der Nullpunkt der Zeichnung wandert), Lautstärke und Geschwindigkeit.
    /// </summary>
    public void SetLoops(IReadOnlyList<(Sound Sound, Vec3d At, float Gain, float Pitch)> wanted)
    {
        foreach (var loop in _loops.Values) loop.Wanted = false;
        foreach (var (sound, at, gain, pitch) in wanted)
        {
            var (walls, blocks) = Way(at);
            if (!_loops.TryGetValue((sound, at), out var loop))
            {
                if (Lasting(sound) is not { } clip) continue; // kommt beim nächsten Mal
                var voice = Placed();
                voice.Stream = clip.Stream;
                // was sich dreht, bleibt im Takt des Bildes; alles andere klingt an jedem Ort eine Spur anders
                loop = new Loop { Voice = voice, Clip = clip, Walls = walls, Own = Sounds.TurnsAt(sound) > 0 ? 1 : 0.96f + (float)_rng.NextDouble() * 0.08f, Pitch = pitch };
                voice.PitchScale = loop.Own * pitch;
                Tune(voice, sound);
                AddChild(voice);
                _loops[(sound, at)] = loop;
                Heard?.Invoke(sound, at);
                Played[sound] = PlayedCount(sound) + 1;
                // an beliebiger Stelle anfangen, damit gleiche Maschinen nebeneinander nicht im Gleichtakt klingen
                voice.Position = _renderer.ToLocal(at);
                voice.Play((float)(_rng.NextDouble() * clip.Seconds));
            }
            loop.Voice.Position = _renderer.ToLocal(at);
            (loop.Gain, loop.PitchTarget, loop.WallsTarget, loop.Blocks) = (gain, pitch, walls, blocks);
            loop.Wanted = true;
        }
    }

    /// <summary>Für Dauerklänge, die gleich noch einmal gefragt werden.</summary>
    private static Clip? Lasting(Sound sound) => SoundBank.Known(sound) ? SoundBank.Take(sound) : null;

    /// <summary>So rasch laufen Maschinen hörbar an und aus (Verhältnis je Sekunde).</summary>
    private const float PitchFade = 0.6f;

    /// <summary>So rasch (dB je Sekunde) kommt eine Wand dazwischen oder fällt weg.</summary>
    private const double WallFade = 40;

    private float _hall = 1; // um so viel sind alle zusammen gerade leiser gestellt

    private void FadeLoops(float dt)
    {
        double power = 0;
        foreach (var (key, loop) in _loops)
            if (!Sounds.Warns(key.Sound)) power += Math.Pow(10, (Sounds.Level(key.Sound) - loop.Walls * 0.6) / 10) * Math.Pow(loop.Gain * loop.Level * Sounds.Carry(key.Sound, loop.Blocks), 2);
        _hall = Mathf.MoveToward(_hall, Sounds.Restrain(power, Sounds.MostHum), dt);
        foreach (var (key, loop) in _loops)
        {
            if (loop.Pitch != loop.PitchTarget) loop.Voice.PitchScale = loop.Own * (loop.Pitch = Mathf.MoveToward(loop.Pitch, loop.PitchTarget, dt * PitchFade));
            loop.Level = Mathf.MoveToward(loop.Level, loop.Wanted ? 1 : 0, dt * LoopFade);
            if (loop.Level <= 0 && !loop.Wanted) _faded.Add(key);
            float loud = loop.Gain * loop.Level * (Sounds.Warns(key.Sound) ? 1 : _hall);
            loop.Walls = Mathf.MoveToward(loop.Walls, loop.WallsTarget, dt * WallFade);
            double way = loop.Walls * 4 + loop.Blocks;
            if (Math.Abs(loud - loop.Shown) < 0.002f && Math.Abs(way - loop.Heard) < 0.3) continue;
            (loop.Shown, loop.Heard) = (loud, way);
            Loud(loop.Voice, key.Sound, loop.Clip, loud, loop.Walls, loop.Blocks);
        }
        if (_faded.Count == 0) return;
        foreach (var key in _faded)
        {
            _loops[key].Voice.QueueFree();
            _loops.Remove(key);
        }
        _faded.Clear();
    }

    /// <summary>
    /// Ein Klang rundum ohne Ort (Regen, Wind): <paramref name="gain"/> 0 bis 1, weich nachgeführt; <paramref name="strength"/> 0 bis 1 wählt zwischen
    /// der leichten und der starken Aufnahme.
    /// </summary>
    public void SetBed(Sound sound, float gain, float strength = 1)
    {
        if (!_beds.TryGetValue(sound, out var bed))
        {
            if (gain <= 0.001f || Layers(sound) is not { } layers) return;
            _beds[sound] = bed = new Bed { Layers = layers, Strength = strength };
            Played[sound] = PlayedCount(sound) + 1;
            if (gain > 0.1f) Heard?.Invoke(sound, null);
        }
        bed.Target = Math.Clamp(gain, 0, 1);
        bed.StrengthTarget = strength;
    }

    private (AudioStreamPlayer, Clip)[]? Layers(Sound sound)
    {
        var clips = new Clip[SoundFiles.ByStrength(sound) ? Math.Min(2, SoundBank.Variants(sound)) : 1];
        for (int i = 0; i < clips.Length; i++)
        {
            if (SoundBank.Take(sound, i) is not { } clip) return null; // beim nächsten Mal
            clips[i] = clip;
        }
        return Array.ConvertAll(clips, clip =>
        {
            var voice = new AudioStreamPlayer { Stream = clip.Stream, Bus = AudioBuses.Of(sound), VolumeDb = -80 };
            AddChild(voice);
            voice.Play((float)(_rng.NextDouble() * clip.Seconds));
            return (voice, clip);
        });
    }

    /// <summary>Für den Probelauf: wie viele Stimmen gerade diesen Klang vom Spieler selbst oder vom Himmel spielen und nicht schon ausblenden.</summary>
    public int OwnRunning(Sound sound)
    {
        int n = 0;
        for (int i = 0; i < OwnVoices; i++)
            if (_ownSound[i] == sound && _own[i].Playing && _ownFade[i].Total <= 0) n++;
        return n;
    }

    /// <summary>Für den Probelauf: wie laut dieser Klang rundum gerade ankommt, 0 bis 1.</summary>
    public float BedLevel(Sound sound) => _beds.TryGetValue(sound, out var bed) ? Arrives(sound, bed) : 0;

    private float Arrives(Sound sound, Bed bed) => Sounds.FromOutdoors(sound) ? bed.Level * Outside : bed.Level;

    /// <summary>So oft je Sekunde werden Dauerklänge und Ausblenden nachgestellt; dazwischen glättet Godot selbst.</summary>
    private const double Steps = 30;

    private double _since;

    public override void _Process(double delta)
    {
        if ((_since += delta) < 1 / Steps) return;
        double dt = _since;
        _since = 0;
        if (_loops.Count > 0) FadeLoops((float)dt);
        if (_beds.Count > 0) FadeBeds((float)dt);
        if (_fading > 0) FadeOwns(dt);
    }

    /// <summary>Für den Probelauf: so viele Stimmen mit Ort laufen gerade, Dauerklänge mitgezählt.</summary>
    public int Running
    {
        get
        {
            int n = _loops.Count;
            foreach (var voice in _voices)
                if (voice.Playing) n++;
            return n;
        }
    }

    private void FadeBeds(float dt)
    {
        double power = 0;
        foreach (var (sound, bed) in _beds) power += Math.Pow(10, Sounds.Level(sound) / 10) * Arrives(sound, bed) * Arrives(sound, bed);
        float less = Sounds.Restrain(power);
        foreach (var (sound, bed) in _beds)
        {
            bed.Level = Mathf.MoveToward(bed.Level, bed.Target, dt * 0.7f);
            bed.Strength = Mathf.MoveToward(bed.Strength, bed.StrengthTarget, dt * 0.2f);
            if (bed.Level <= 0 && bed.Target <= 0)
            {
                _still.Add(sound);
                continue;
            }
            var (light, strong) = bed.Layers.Length == 2 ? SoundFiles.Blend(bed.Strength) : (1, 0);
            for (int i = 0; i < bed.Layers.Length; i++)
                bed.Layers[i].Voice.VolumeDb = SoundBank.Db(sound, bed.Layers[i].Clip, Arrives(sound, bed) * less * (i == 0 ? light : strong), false);
        }
        if (_still.Count == 0) return;
        foreach (var sound in _still)
        {
            foreach (var (voice, _) in _beds[sound].Layers) voice.QueueFree();
            _beds.Remove(sound);
        }
        _still.Clear();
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
