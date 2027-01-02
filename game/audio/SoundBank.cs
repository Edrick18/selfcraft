using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Godot;
using Selfcraft.Core.Audio;

namespace Selfcraft.Game.Audio;

/// <summary>Ein spielfertiger Klang; <paramref name="Trim"/> (dB) gleicht aus, was ihm auf <see cref="Loudness.Raw"/> fehlt.</summary>
public sealed record Clip(AudioStream Stream, float Trim, double Seconds, bool Recorded)
{
    /// <summary>Kurz genug, um entpackt bereitzuliegen, aber noch gepackt: Er war noch nicht zu hören (<see cref="SoundBank"/>).</summary>
    internal bool Packed { get; init; }
}

/// <summary>
/// Alle Klänge, für Spiel und Bedienung gemeinsam und über Welten hinweg: aus <c>res://sounds/&lt;Klang&gt;_&lt;n&gt;.ogg</c>, sonst berechnet
/// (<see cref="Synth"/>). Ein Faden im Hintergrund macht sie der Reihe nach fertig, die Bedienung und die Schritte zuerst. Der Ordner hat eine
/// <c>.gdignore</c>, Godot liest die Dateien nicht ein; hier werden sie unmittelbar geöffnet.
/// </summary>
public static class SoundBank
{
    private const string Folder = "res://sounds";

    private static readonly Dictionary<Sound, string[]> Files = Find();
    private static readonly ConcurrentDictionary<(Sound, int), Lazy<Clip>> Clips = new();
    private static readonly ConcurrentQueue<(Sound, int)> Urgent = new();
    private static readonly int[] Last = Enumerable.Repeat(-1, Enum.GetValues<Sound>().Max(s => (int)s) + 1).ToArray();
    private static Thread? _warming;

    /// <summary>Für den Probelauf: Klänge aus Dateien, berechnete, Dauer des Vorbereitens in Sekunden (0: noch nicht fertig), und wie oft einer noch fehlte.</summary>
    public static (int Recorded, int Computed, double Seconds, int Late) Report => (_recorded, _computed, _seconds, _late);
    private static int _recorded, _computed, _late;
    private static double _seconds;

    /// <summary>Für den Probelauf: so viele Bytes liegen entpackt oder berechnet bereit, ohne die gepackten Dateien.</summary>
    public static long HeldBytes => Clips.Values.Where(c => c.IsValueCreated).Sum(c => c.Value.Stream is AudioStreamWav w ? (long)(w.GetLength() * w.MixRate * 2) : 0);

    private static Dictionary<Sound, string[]> Find()
    {
        if (!DirAccess.DirExistsAbsolute(Folder)) return new();
        var strange = new List<string>();
        var files = SoundFiles.Sort(DirAccess.GetFilesAt(Folder).Where(f => f.EndsWith(".ogg")), strange);
        if (strange.Count > 0) GD.PushWarning("sounds: kein Klang heißt so: " + string.Join(", ", strange));
        return files;
    }

    /// <summary>So viele Spielarten gibt es: so viele, wie Dateien da sind, sonst die berechneten.</summary>
    public static int Variants(Sound sound) => Files.TryGetValue(sound, out var files) ? files.Length : Sounds.Info(sound).Variants;

    public static bool IsRecorded(Sound sound) => Files.ContainsKey(sound);

    /// <summary>Für den Probelauf: Dauer der längsten fertigen Spielart in Sekunden.</summary>
    public static double Longest(Sound sound) => Clips.Where(c => c.Key.Item1 == sound && c.Value.IsValueCreated).Select(c => c.Value.Value.Seconds).DefaultIfEmpty(1).Max();

    public static bool Known(Sound sound) => sound != Sound.None && Enum.IsDefined(sound);

    /// <summary>Bereitet im Hintergrund alles vor; ein zweiter Aufruf tut nichts.</summary>
    public static void Warm()
    {
        if (_warming is not null) return;
        _warming = new Thread(WarmAll) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal, Name = "Klänge" };
        _warming.Start();
    }

    private static void WarmAll()
    {
        var watch = Stopwatch.StartNew();
        // Dateien sind schnell gelesen, Berechnen dauert; davor kommt, was gleich nach dem Start zu hören ist
        var order = Enum.GetValues<Sound>().Where(Known).OrderBy(s => Often(s) ? Sounds.GroupOf(s) == SoundGroup.Handling ? 0 : 1 : Files.ContainsKey(s) ? 2 : 3);
        foreach (var sound in order)
            for (int v = 0; v < Variants(sound); v++)
            {
                while (Urgent.TryDequeue(out var first)) Get(first.Item1, first.Item2);
                Get(sound, v);
                if (Often(sound)) Open((sound, v));
            }
        _seconds = watch.Elapsed.TotalSeconds;
    }

    /// <summary>Handgriffe und Schritte: gleich nach dem Start und dann fortwährend zu hören.</summary>
    private static bool Often(Sound sound) => Sounds.GroupOf(sound) == SoundGroup.Handling || sound <= Sound.Wade;

    /// <summary>
    /// Entpackt einen kurzen Klang, der noch gepackt liegt. Alle zusammen sind entpackt über 110 MB groß, gepackt 19, und in einer Sitzung hört man nur einen
    /// Teil: Das erste Mal spielt Godot die Datei selbst (gut eine halbe Millisekunde), danach liegt der Klang entpackt bereit.
    /// </summary>
    private static void Open((Sound, int) key)
    {
        if (!Clips.TryGetValue(key, out var made) || made.Value is not { Packed: true, Stream: AudioStreamOggVorbis ogg } clip) return;
        var open = clip with { Stream = Unpack(ogg, clip.Seconds), Packed = false };
        Clips[key] = new Lazy<Clip>(open);
    }

    private static readonly ConcurrentDictionary<(Sound, int), bool> Opening = new();

    private static Clip Get(Sound sound, int variant) =>
        Clips.GetOrAdd((sound, variant), static key => new Lazy<Clip>(() => Make(key.Item1, key.Item2))).Value;

    /// <summary>
    /// Irgendeine Spielart, nie zweimal nacheinander dieselbe; null, wenn sie noch nicht fertig ist (nur in den ersten Sekunden). Gewartet wird nicht,
    /// lieber fehlt ein Schritt, als dass das Bild stockt.
    /// </summary>
    public static Clip? Take(Sound sound)
    {
        int count = Variants(sound), last = Last[(int)sound];
        int variant = count < 2 ? 0 : last < 0 ? Random.Shared.Next(count) : (last + 1 + Random.Shared.Next(count - 1)) % count;
        if (Take(sound, variant) is not { } clip) return null;
        Last[(int)sound] = variant;
        return clip;
    }

    /// <summary>Genau diese Spielart, null, wenn sie noch nicht fertig ist.</summary>
    public static Clip? Take(Sound sound, int variant)
    {
        if (Clips.TryGetValue((sound, variant), out var made) && made.IsValueCreated)
        {
            if (made.Value.Packed && Opening.TryAdd((sound, variant), true)) System.Threading.Tasks.Task.Run(() => Open((sound, variant)));
            return made.Value;
        }
        _late++;
        Urgent.Enqueue((sound, variant));
        return null;
    }

    private static Clip Make(Sound sound, int variant)
    {
        if (Files.TryGetValue(sound, out var files) && Open(sound, files[variant]) is { } clip)
        {
            Interlocked.Increment(ref _recorded);
            return clip;
        }
        Interlocked.Increment(ref _computed);
        return Compute(sound, variant % Sounds.Info(sound).Variants);
    }

    private static Clip? Open(Sound sound, string file)
    {
        var data = FileAccess.GetFileAsBytes($"{Folder}/{file}");
        if (SoundFiles.Read(data) is { } info && AudioStreamOggVorbis.LoadFromBuffer(data) is { } stream)
        {
            if (Sounds.Info(sound).Loop)
            {
                double lufs = Lasting(stream, info.Seconds);
                stream.Loop = true;
                return new Clip(stream, (float)(Loudness.Raw - lufs), info.Seconds, true);
            }
            return new Clip(stream, 0, info.Seconds, true) { Packed = info.Seconds <= Unpacked && info.Channels == 1 };
        }
        GD.PushWarning($"sounds/{file} lässt sich nicht lesen, der Klang wird berechnet");
        return null;
    }

    /// <summary>Bis zu dieser Länge (Sekunden) liegen Dateien nach dem ersten Mal entpackt bereit: Jedes Abspielen einer Ogg-Datei kostet sonst über eine halbe Millisekunde.</summary>
    private const double Unpacked = 5;

    /// <summary>Die Werte einer Aufnahme, einspurig mit der Rate der Ausgabe; die Instrumente mischen daraus ganze Stücke. Läuft nebenher, darum keine Warnung hier.</summary>
    public static float[] Samples(Sound sound, int variant)
    {
        if (!Files.TryGetValue(sound, out var files)) return Synth.Render(sound, variant % Sounds.Info(sound).Variants);
        var data = FileAccess.GetFileAsBytes($"{Folder}/{files[variant % files.Length]}");
        if (SoundFiles.Read(data) is not { } info || AudioStreamOggVorbis.LoadFromBuffer(data) is not { } ogg) return [];
        var into = new float[(int)(info.Seconds * (int)AudioServer.GetMixRate())];
        var playback = ogg.InstantiatePlayback();
        playback.Start();
        for (int done = 0; done < into.Length;)
        {
            var part = playback.MixAudio(1, Math.Min(4096, into.Length - done));
            if (part.Length == 0) break;
            foreach (var v in part) into[done++] = v.X;
        }
        playback.Stop();
        return into;
    }

    private static AudioStreamWav Unpack(AudioStreamOggVorbis ogg, double seconds)
    {
        int rate = (int)AudioServer.GetMixRate(), frames = (int)(seconds * rate);
        var playback = ogg.InstantiatePlayback();
        playback.Start();
        var data = new byte[frames * 2];
        for (int done = 0; done < frames;)
        {
            var part = playback.MixAudio(1, Math.Min(4096, frames - done));
            if (part.Length == 0) break;
            foreach (var v in part)
            {
                short value = (short)Math.Clamp(v.X * 32767, -32768, 32767);
                (data[done * 2], data[done * 2 + 1]) = ((byte)value, (byte)(value >> 8));
                done++;
            }
        }
        playback.Stop();
        return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = rate, Stereo = false, Data = data };
    }

    /// <summary>Wie laut dieser Dauerklang ist; die Datei selbst ist nach ihrer lautesten Stelle ausgesteuert.</summary>
    private static double Lasting(AudioStreamOggVorbis ogg, double seconds)
    {
        int rate = (int)AudioServer.GetMixRate();
        var meter = new Loudness.Meter(rate, 2);
        var playback = ogg.InstantiatePlayback();
        playback.Start();
        var values = new float[8192];
        for (int left = (int)(seconds * rate); left > 0;)
        {
            var part = playback.MixAudio(1, Math.Min(4096, left));
            if (part.Length == 0) break;
            for (int i = 0; i < part.Length; i++) (values[i * 2], values[i * 2 + 1]) = (part[i].X, part[i].Y);
            meter.Add(values.AsSpan(0, part.Length * 2));
            left -= part.Length;
        }
        playback.Stop();
        return meter.Lasting;
    }

    private static Clip Compute(Sound sound, int variant)
    {
        var x = Synth.Render(sound, variant);
        double pitch = Sounds.StandIn(sound).Pitch;
        var data = Synth.Pcm16(x);
        var stream = new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = (int)(Synth.Rate * pitch), Stereo = false, Data = data };
        bool loop = Sounds.Info(sound).Loop;
        if (loop)
        {
            stream.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
            stream.LoopBegin = 0;
            stream.LoopEnd = data.Length / 2;
        }
        return new Clip(stream, (float)(Loudness.Raw - (loop ? Loudness.Lasting(x, Synth.Rate) : Loudness.Of(x, Synth.Rate))), x.Length / (Synth.Rate * pitch), false);
    }

    /// <summary>
    /// Lautstärke eines Abspielers in dB, damit der Klang mit <see cref="Sounds.Level"/> ankommt; <paramref name="gain"/> 1 ist seine volle Stärke.
    /// Ein Klang mit Ort verteilt sich auf zwei Seiten (je −3 dB), das wird hier ausgeglichen.
    /// </summary>
    public static float Db(Sound sound, Clip clip, float gain, bool placed) =>
        Sounds.Level(sound) - Loudness.Raw + clip.Trim + (placed ? 3 : 0) + Mathf.LinearToDb(Math.Max(gain, 0.0001f));
}
