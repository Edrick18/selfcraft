using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Math;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Audio;

/// <summary>
/// Lässt die Instrumente der Spieler klingen (Paket Music). Der Server sagt nur, wer welches Stück seit wann spielt; hier wird die Stimme aus den Aufnahmen gemischt
/// (<see cref="Mixer"/>) und an der richtigen Stelle eingesetzt, für alle Mitspielenden einer Gruppe nach derselben Uhr. Frei gespielte Töne klingen einzeln.
/// </summary>
public partial class MusicStage : Node3D
{
    /// <summary>So viel später klingen die freien Töne anderer, damit unregelmäßige Nachrichten den Takt nicht stören (Sekunden).</summary>
    private const double Buffer = 0.12;

    /// <summary>So lange nach dem letzten Klang bleiben entpackte Aufnahmen liegen (Sekunden).</summary>
    private const double Keep = 90;

    private sealed class Act
    {
        public required PerformMsg Msg { get; init; }
        public required InstrumentDef Def { get; init; }
        public double Start;
        public int Born; // der wievielte Auftritt überhaupt
        public IReadOnlyList<PlayedNote> Notes = [];
        public int Next;
        public Task<AudioStreamWav?>? Mixing;
        public AudioStreamPlayer3D? Voice;
        public Clip? Song;
        public bool Ending;
        public float Fade = 1, Walls = -1;
        public double WallsAt = double.NegativeInfinity, WallsTarget;
        public bool Announced;

        // Gleichlauf: wie weit der Klang der Uhr voraus ist (geglättet), seit wann er so läuft, wie viel der nächste Start vorhält, und wie laut er schon wieder ist
        public double Ahead = double.NaN, Since, Lead;
        public float Swell = 1;
        public bool Settled;
        public int Tries;

        // freies Spiel
        public double? Clock;
        public readonly List<(double At, KeyStroke Stroke)> Coming = [];
        public readonly List<Ringing> Rings = [];
        public readonly Dictionary<byte, int> Again = [];

        // Hände
        public float Right = 72, Left = 48, ShownRight = 72, ShownLeft = 48;
        public double RightAt = double.NegativeInfinity, LeftAt = double.NegativeInfinity;
        public double Quiet; // seit wann nichts mehr klang
    }

    /// <summary>Ein einzeln gespielter Ton.</summary>
    private sealed class Ringing
    {
        public required AudioStreamPlayer3D Voice { get; init; }
        public required byte Note { get; init; }
        public required float Gain { get; init; }
        public float Rise = 1;
        public double Left = -1, Release;
    }

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly SoundPlayer _audio;
    private readonly Dictionary<int, Act> _acts = [];
    private readonly List<Act> _leaving = [];
    private readonly Dictionary<int, double> _groups = [];
    private double _time, _heardAt, _ticks = -1;
    private int _born;

    /// <summary>So viel Stille steht vor jedem gemischten Stück: Darin findet der Klang in den Takt, ehe der erste Ton kommt.</summary>
    private const double Silent = 1;

    public MusicStage(GameClient client, WorldRenderer renderer, SoundPlayer audio) => (_client, _renderer, _audio) = (client, renderer, audio);

    /// <summary>Wo ein Spieler steht und wohin er schaut (Gierwinkel); null, wenn man ihn nicht sieht.</summary>
    public required Func<int, (Vec3d Feet, float Yaw)?> PlaceOf { get; init; }

    private readonly Dictionary<int, double> _shaken = [];

    /// <summary>Jemand hat die Handglocke geschüttelt: so weit ist sein Arm gerade ausgeholt (0 bis 1).</summary>
    public float ShakeOf(int player) => _shaken.TryGetValue(player, out double at) && _time - at < 0.4 ? (float)Math.Sin((_time - at) / 0.4 * Math.PI) : 0;

    // ---------------- Aufnahmen ----------------

    private static readonly ConcurrentDictionary<(Sound, int), Lazy<float[]>> Takes = new();
    private static readonly ConcurrentDictionary<(Instrument, int), AudioStreamWav> Tones = new();

    private static (float[] Samples, int Rate) Samples(Sound sound, int take)
    {
        int rate = (int)AudioServer.GetMixRate();
        return (Takes.GetOrAdd((sound, take), static k => new Lazy<float[]>(() => SoundBank.Samples(k.Item1, k.Item2))).Value, rate);
    }

    /// <summary>Entpackt im Hintergrund, was ein Instrument braucht: wenn man es in die Hand nimmt oder sein Fenster aufgeht.</summary>
    public void Warm(Instrument kind)
    {
        _heardAt = _time;
        var d = Instruments.Of(kind);
        Task.Run(() => { for (int i = 0; i < SoundBank.Variants(d.Sound); i++) ToneStream(kind, i); });
    }

    private static AudioStreamWav ToneStream(Instrument kind, int take) => Tones.GetOrAdd((kind, take), static k =>
    {
        var d = Instruments.Of(k.Item1);
        var (x, rate) = Samples(d.Sound, k.Item2);
        var wav = new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = rate, Stereo = false, Data = Synth.Pcm16(x) };
        if (!d.IsDrum && Core.Content.Tones.Of(k.Item1)[k.Item2] is { LoopTo: > 0 } loop)
            (wav.LoopMode, wav.LoopBegin, wav.LoopEnd) = (AudioStreamWav.LoopModeEnum.Forward, (int)(loop.LoopFrom * rate), Math.Min((int)(loop.LoopTo * rate), x.Length - 1));
        return wav;
    });

    /// <summary>Ein gemischter Klang, spielfertig.</summary>
    internal static AudioStreamWav Wav(float[] x) => new() { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = (int)AudioServer.GetMixRate(), Stereo = false, Data = Synth.Pcm16(x) };

    internal static (float[] Samples, int Rate) Source(Sound sound, int take) => Samples(sound, take);

    // ---------------- Nachrichten ----------------

    public void Hear(PerformMsg m)
    {
        if (m.On && m.Instrument == Core.Server.GameServer.HandBellShake) { _shaken[m.Player] = _time; return; }
        if (_acts.Remove(m.Player, out var old)) End(old);
        if (!m.On || Instruments.Try(m.Instrument) is not { } def) return;
        var act = new Act { Msg = m, Def = def, Quiet = _time, Born = ++_born };
        _acts[m.Player] = act;
        _heardAt = _time;
        if (Scores.Of(m.Piece) is not { } piece) { Warm(def.Kind); return; }
        // Wer schon zur Gruppe gehört, gibt den Takt vor: Alle Stimmen laufen nach derselben Uhr
        act.Start = _groups.TryGetValue(m.Group, out double begun) && _acts.Values.Any(a => a != act && a.Msg.Group == m.Group) ? begun : _groups[m.Group] = _time - m.Elapsed / 1000.0;
        act.Notes = Arranger.Part(piece, def.Kind, (Role)m.Role);
        double seconds = Arranger.Seconds(piece);
        int rate = (int)AudioServer.GetMixRate();
        act.Mixing = Task.Run<AudioStreamWav?>(() => Wav([.. new float[(int)(Silent * rate)], .. Mixer.Render(def.Kind, act.Notes, seconds, Samples, rate)]));
    }

    public void Hear(StrokesMsg m)
    {
        if (!_acts.TryGetValue(m.Player, out var act) || Scores.Of(act.Msg.Piece) is not null || m.Strokes.Length == 0) return;
        // die Uhr des anderen auf die eigene legen; käme etwas zu spät, rückt sie nach
        double due = _time + Buffer, first = m.Strokes[0].At / 1000.0, last = m.Strokes[^1].At / 1000.0;
        act.Clock ??= due - last;
        if (act.Clock + first < _time || act.Clock + last > _time + 0.6) act.Clock = due - last;
        foreach (var k in m.Strokes) act.Coming.Add((act.Clock.Value + k.At / 1000.0, k));
    }

    /// <summary>Ein eigener Ton: sofort, ohne den Umweg über den Server.</summary>
    public void StrikeOwn(byte note, byte force)
    {
        if (_acts.TryGetValue(_client.PlayerId, out var act) && Scores.Of(act.Msg.Piece) is null) Strike(act, note, force);
    }

    // ---------------- Was andere wissen wollen ----------------

    public Instrument? Playing(int player) => _acts.TryGetValue(player, out var a) ? a.Def.Kind : null;

    /// <summary>Spielt man selbst frei?</summary>
    public bool OwnFree => _acts.TryGetValue(_client.PlayerId, out var a) && Scores.Of(a.Msg.Piece) is null;

    public PerformMsg? Performance(int player) => _acts.TryGetValue(player, out var a) ? a.Msg : null;

    /// <summary>Wer gerade ein Stück spielt, mit Ort; für „Mitspielen“.</summary>
    public IEnumerable<(PerformMsg Msg, Vec3d At)> Bands() => _acts.Values.Where(a => Scores.Of(a.Msg.Piece) is not null && !a.Ending).Select(a => (a.Msg, StageOf(a)));

    /// <summary>Was die Hände dieses Spielers gerade tun.</summary>
    public Fingers FingersOf(int player)
    {
        if (!_acts.TryGetValue(player, out var a)) return Fingers.Still;
        float right = (float)Math.Min(99, _time - a.RightAt), left = (float)Math.Min(99, _time - a.LeftAt);
        return new(a.ShownRight, right, a.ShownLeft, left, (float)(_time % 1000));
    }

    /// <summary>Spielt jemand so nah, dass die Musik des Spiels schweigen soll?</summary>
    public bool Audible(Vec3d ear) => _acts.Values.Any(a => _time - a.Quiet < 6 && (StageOf(a) - ear).Length < MusicRules.Hushes);

    /// <summary>Für den Probelauf: So viele Stimmen klingen gerade, und wo das Stück dieses Spielers steht (Sekunden).</summary>
    public (int Voices, double At, bool Mixed) Report(int player) => _acts.TryGetValue(player, out var a)
        ? (a.Rings.Count + (a.Voice?.Playing == true ? 1 : 0), a.Voice?.Playing == true ? Heard(a.Voice) : -1, a.Song is not null) : (0, -1, false);

    /// <summary>Für den Probelauf: wie oft das Stück neu ansetzen musste und ob es jetzt im Takt läuft.</summary>
    public string Settling(int player) => _acts.TryGetValue(player, out var a) ? $"{a.Tries}-mal neu angesetzt, {(a.Settled ? "im Takt" : "noch am Suchen")}, Vorlauf {a.Lead * 1000:0} ms, geglättet {a.Ahead * 1000:0} ms" : "";

    /// <summary>Für den Probelauf: wie lange die Stücke schon laufen müssten.</summary>
    public double Due(int player) => _acts.TryGetValue(player, out var a) ? _time - a.Start : -1;

    private Vec3d StageOf(Act a)
    {
        if (a.Msg.At is { } at) return a.Def.Kind == Instrument.Piano && MusicIds.Is(_client.World.GetBlock(at)) && MusicIds.Right(MusicRules.Facing(_client.World.GetBlock(at))) is var (rx, rz)
            ? at.Center + new Vec3d(rx * 0.5, 0.4, rz * 0.5) : at.Center + new Vec3d(0, 0.5, 0);
        if (PlaceOf(a.Msg.Player) is not { } p) return new Vec3d(0, -1000, 0);
        return p.Feet + new Vec3d(-Math.Sin(p.Yaw) * 0.45, 1.25, -Math.Cos(p.Yaw) * 0.45);
    }

    // ---------------- Je Bild ----------------

    public override void _Notification(int what)
    {
        if (what == NotificationUnpaused) _ticks = -1;
    }

    public override void _Process(double delta)
    {
        // nach der wirklichen Zeit: Der Klang läuft auch in einem langen Bild weiter, das die Engine für sich kürzt
        double ticks = Time.GetTicksUsec() / 1e6;
        if (_ticks >= 0) delta = ticks - _ticks;
        _ticks = ticks;
        _time += delta;
        foreach (var act in _acts.Values) Step(act, delta);
        for (int i = _leaving.Count - 1; i >= 0; i--)
        {
            var act = _leaving[i];
            Step(act, delta);
            act.Fade -= (float)(delta / Math.Max(0.12, act.Def.Release));
            if (act.Fade > 0) continue;
            Drop(act);
            _leaving.RemoveAt(i);
        }
        if (_acts.Count > 0) { _heardAt = _time; return; }
        if (_groups.Count > 0) _groups.Clear();
        if (_time - _heardAt < Keep || Takes.IsEmpty && Tones.IsEmpty) return;
        Takes.Clear();
        Tones.Clear();
    }

    private void Step(Act act, double delta)
    {
        var at = StageOf(act);
        if (_time - act.WallsAt > 0.2)
        {
            act.WallsAt = _time;
            act.WallsTarget = act.Msg.Player == _client.PlayerId || _audio.Hearing is not { } ear ? 0 : ear.Walls(at);
        }
        act.Walls = act.Walls < 0 ? (float)act.WallsTarget : Mathf.MoveToward(act.Walls, (float)act.WallsTarget, (float)delta * 40);
        double blocks = _audio.Hearing is { } e ? (at - e.Ear).Length : 0;
        if (Scores.Of(act.Msg.Piece) is not null) Song(act, at, blocks, delta);
        else Free(act, at, blocks, delta);
        float glide = 1 - MathF.Exp(-(float)delta * 14);
        act.ShownRight += (act.Right - act.ShownRight) * glide;
        act.ShownLeft += (act.Left - act.ShownLeft) * glide;
    }

    /// <summary>Welche Stelle des Stücks gerade gemischt wird (ohne die Stille davor).</summary>
    private static double Heard(AudioStreamPlayer3D voice) => voice.GetPlaybackPosition() + AudioServer.GetTimeSinceLastMix() - Silent;

    /// <summary>
    /// Alle Stimmen eines Stücks laufen nach derselben Uhr. Ein Klang beginnt erst mit dem nächsten Takt der Engine, also immer etwas daneben: Solange noch nichts zu hören ist, setzt
    /// er neu an, bis er stimmt; danach gleicht ein kaum hörbar anderes Tempo aus, was wegläuft: höchstens 0,4 % (sieben Cent), nach einem Hänger kurz bis 0,9 %.
    /// </summary>
    private void Follow(Act act, AudioStreamPlayer3D voice, double into, double delta)
    {
        if (!voice.Playing || into > Arranger.Seconds(Scores.Of(act.Msg.Piece)!) - 2) { act.Swell = 1; return; }
        act.Swell = Mathf.MoveToward(act.Swell, act.Settled || into < -0.1 ? 1 : 0, (float)delta * 5);
        if (_time - act.Since < 0.15) return; // gleich nach dem Ansetzen meldet die Engine noch keine brauchbare Stelle
        var first = First(act);
        double off = Heard(voice) - (first is null ? into : Heard(first.Voice!));
        act.Ahead = double.IsNaN(act.Ahead) ? off : act.Ahead + (off - act.Ahead) * (1 - Math.Exp(-delta * 12));
        if (_time - act.Since < 0.4) return;
        if (act.Settled)
        {
            double most = Math.Abs(act.Ahead) > 0.03 ? 0.009 : 0.004;
            voice.PitchScale = (float)((first?.Voice!.PitchScale ?? 1) - Math.Clamp(act.Ahead * (first is null ? 0.15 : 0.4), -most, most));
            if (Math.Abs(act.Ahead) > 0.09) (act.Settled, act.Tries) = (false, 0); // ein langer Hänger: leiser werden und neu ansetzen
            return;
        }
        if (Math.Abs(act.Ahead) < (first is null ? 0.02 : 0.012) || act.Tries >= 6) { act.Settled = true; return; }
        if (act.Swell > 0 && into > -0.1) return; // erst verstummen
        act.Tries++;
        act.Lead -= act.Ahead;
        Begin(act, voice, into);
    }

    /// <summary>
    /// Die Stimme, nach der sich diese richtet: die zuerst begonnene ihrer Gruppe, sobald sie im Takt ist. Beider Stelle stammt aus demselben Mischen, ihr Abstand ist also genau bekannt,
    /// viel genauer als der zur Uhr. Null, wenn sie selbst die erste ist.
    /// </summary>
    private Act? First(Act act)
    {
        Act? first = null;
        foreach (var a in _acts.Values)
            if (a != act && a.Msg.Group == act.Msg.Group && a.Settled && a.Born < act.Born && a.Voice?.Playing == true && (first is null || a.Born < first.Born)) first = a;
        return first;
    }

    private void Begin(Act act, AudioStreamPlayer3D voice, double into)
    {
        voice.PitchScale = 1;
        voice.Play((float)Math.Max(0, into + Silent + AudioServer.GetTimeToNextMix() + act.Lead));
        (act.Ahead, act.Since) = (double.NaN, _time);
    }

    private void Song(Act act, Vec3d at, double blocks, double delta)
    {
        double into = _time - act.Start;
        if (act.Mixing is { IsCompleted: true } done)
        {
            act.Mixing = null;
            if (done is { IsCompletedSuccessfully: true, Result: { } wav }) act.Song = new Clip(wav, 0, wav.GetLength(), true);
            else if (done.Exception is { } broken) GD.PushWarning("Musikstück: " + broken.GetBaseException().Message);
        }
        if (act.Song is { } song && act.Voice is null && into > 0.03 - Silent && !act.Ending)
        {
            act.Voice = Voice(act, song.Stream);
            act.Swell = into < -0.1 ? 1 : 0;
            Place(act, act.Voice, song, at, blocks, act.Swell);
            Begin(act, act.Voice, into);
            Announce(act, at);
        }
        if (act.Voice is { } voice)
        {
            Follow(act, voice, into, delta);
            Place(act, voice, act.Song!, at, blocks, act.Fade * act.Swell);
        }
        // die Hände folgen den Noten
        for (; act.Next < act.Notes.Count && act.Notes[act.Next].Start <= into; act.Next++)
            if (act.Notes[act.Next] is var n && n.Start > into - 0.4) Finger(act, n.Note, _time - (into - n.Start));
        if (act.Notes.Count > 0 && into < Arranger.Seconds(Scores.Of(act.Msg.Piece)!)) act.Quiet = _time;
    }

    /// <summary>Welche Hand diesen Ton nimmt: bei Klavier und Harfe die tiefen die linke, bei der Laute greift die linke, was die rechte zupft.</summary>
    private static void Finger(Act act, int note, double at)
    {
        int split = act.Def.Kind is Instrument.Piano or Instrument.Harp ? 59 : 0;
        if (note >= split) (act.Right, act.RightAt) = (note, at);
        else (act.Left, act.LeftAt) = (note, at);
        if (act.Def.Kind == Instrument.Lute) (act.Left, act.LeftAt) = (note, at);
        if (act.Def.IsDrum) act.ShownRight = note;
    }

    private void Free(Act act, Vec3d at, double blocks, double delta)
    {
        for (int i = 0; i < act.Coming.Count;)
        {
            var (due, k) = act.Coming[i];
            if (due > _time) { i++; continue; }
            act.Coming.RemoveAt(i);
            Strike(act, k.Note, k.Force);
        }
        for (int i = act.Rings.Count - 1; i >= 0; i--)
        {
            var r = act.Rings[i];
            r.Rise = Math.Min(1, r.Rise + (float)delta / 0.03f);
            float gain = r.Gain * r.Rise * act.Fade;
            if (r.Left >= 0)
            {
                float left = (float)Math.Clamp((r.Left -= delta) / r.Release, 0, 1);
                gain *= left * left * (3 - 2 * left);
            }
            if (r.Left is > -1 and < 0 || !r.Voice.Playing) { r.Voice.Stop(); r.Voice.QueueFree(); act.Rings.RemoveAt(i); continue; }
            Place(act, r.Voice, Single, at, blocks, gain);
        }
        if (act.Rings.Count > 0) act.Quiet = _time;
    }

    private static readonly Clip Single = new(new AudioStreamWav(), 0, 1, true);

    /// <summary>Ein Ton des freien Spiels beginnt (<paramref name="force"/> über 0) oder endet.</summary>
    private void Strike(Act act, byte note, byte force)
    {
        var d = act.Def;
        bool slur = false;
        foreach (var r in act.Rings)
            if (r.Left < 0 && r.Left > -1.5 && !d.IsDrum && (r.Note == note || d.Way == ToneWay.Blown && force > 0))
            {
                slur |= d.Way == ToneWay.Blown && force > 0;
                (r.Release, r.Left) = (force > 0 ? 0.04 : d.Release, force > 0 ? 0.04 : d.Release);
            }
        if (force == 0 || !d.Plays(note)) return;
        while (act.Rings.Count(r => r.Left < 0) >= d.Voices) { var oldest = act.Rings.First(r => r.Left < 0); (oldest.Release, oldest.Left) = (0.06, 0.06); }
        int again = act.Again[note] = act.Again.GetValueOrDefault(note) + 1;
        var (take, rate) = Instruments.Pick(d.Kind, note, again - 1);
        if (!Tones.TryGetValue((d.Kind, take), out var stream)) { Warm(d.Kind); return; } // noch nicht entpackt: nur im ersten Augenblick
        var at = StageOf(act);
        var voice = Voice(act, stream);
        voice.PitchScale = (float)rate;
        var ring = new Ringing { Voice = voice, Note = note, Gain = Mixer.Gain(force), Rise = slur ? 0.05f : 1 };
        act.Rings.Add(ring);
        Place(act, voice, Single, at, _audio.Hearing is { } e ? (at - e.Ear).Length : 0, ring.Gain * ring.Rise);
        voice.Play(slur ? 0.045f : 0);
        Finger(act, note, _time);
        Announce(act, at);
    }

    private void Announce(Act act, Vec3d at)
    {
        if (act.Announced || act.Msg.Player == _client.PlayerId) return;
        act.Announced = true;
        _audio.Announce(act.Def.Sound, at);
    }

    private AudioStreamPlayer3D Voice(Act act, AudioStream stream)
    {
        var voice = SoundPlayer.Placed();
        SoundPlayer.Tune(voice, act.Def.Sound);
        voice.Stream = stream;
        voice.MaxPolyphony = 1;
        if (act.Msg.Player == _client.PlayerId) voice.PanningStrength = 0.3f; // was man selbst in Händen hält, springt beim Umsehen nicht von Ohr zu Ohr
        AddChild(voice);
        return voice;
    }

    private void Place(Act act, AudioStreamPlayer3D voice, Clip clip, Vec3d at, double blocks, float gain)
    {
        voice.Position = _renderer.ToLocal(at);
        SoundPlayer.Loud(voice, act.Def.Sound, clip, gain, act.Walls, blocks);
    }

    private void End(Act act)
    {
        act.Ending = true;
        act.Mixing = null;
        act.Coming.Clear();
        foreach (var r in act.Rings) if (r.Left < 0) (r.Release, r.Left) = (act.Def.Release, act.Def.Release);
        _leaving.Add(act);
    }

    private static void Drop(Act act)
    {
        act.Voice?.Stop();
        act.Voice?.QueueFree();
        foreach (var r in act.Rings) r.Voice.QueueFree();
    }
}
