using System;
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
/// Plattenspieler (Paket Music): Der Server sagt, welche Platte seit wann läuft; hier erklingt sie am Ort, mit Knistern, eng wie aus einem Trichter oder voller aus dem
/// Lautsprecher. Läuft die Feder ab, werden Platte und Ton langsamer. Solange man eine hört, schweigt die Musik des Spiels.
/// </summary>
public partial class DeckPlayer : Node3D
{
    public sealed class Deck
    {
        public required BlockPos At { get; init; }
        public DeckMsg Msg { get; set; } = null!;
        internal double Elapsed, Spring;
        internal Task<AudioStream?>? Loading;
        internal AudioStreamPlayer3D? Voice, Crackle;
        internal float Walls = -1;
        internal double WallsAt = double.NegativeInfinity, WallsTarget;
        internal bool Asked;

        /// <summary>Sekunden auf der Platte, und wie schnell sie sich dreht (1: richtig, 0: steht).</summary>
        public double Seconds => Elapsed;
        public float Pace { get; internal set; }
        public bool Sounding => Voice?.Playing == true;
        public float Position => Voice?.GetPlaybackPosition() ?? 0;
        public double SpringLeft => Spring;
    }

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly SoundPlayer _audio;
    private readonly Dictionary<BlockPos, Deck> _decks = [];
    private readonly Dictionary<int, byte[]> _records = [];
    private double _time;

    public DeckPlayer(GameClient client, WorldRenderer renderer, SoundPlayer audio) => (_client, _renderer, _audio) = (client, renderer, audio);

    /// <summary>So viel lauter als die leise Musik des Spiels (dB), und so nah ist es am lautesten (Blöcke).</summary>
    private const float Louder = 6, Near = 5;

    public Deck? At(BlockPos pos) => _decks.GetValueOrDefault(pos);

    public bool Audible(Vec3d ear) => _decks.Values.Any(d => d.Msg.State == DeckState.Plays && (d.At.Center - ear).Length < MusicRules.Hushes);

    /// <summary>Wie lange diese Platte läuft, soweit bekannt.</summary>
    public double Length(DeckMsg m) => MusicIds.IsTuneDisc(m.Disc) ? MusicRules.Seconds((Tune)(m.Disc - MusicIds.DiscFirst))
        : m.Disc == MusicIds.OwnDisc && _records.TryGetValue(m.Record, out var data) && Recording.Unpack(data) is { } r ? r.Seconds : Recording.MostSeconds;

    public void Hear(DeckMsg m)
    {
        if (m.State == DeckState.Still)
        {
            if (_decks.Remove(m.At, out var gone)) Silence(gone);
            return;
        }
        if (!_decks.TryGetValue(m.At, out var deck)) _decks[m.At] = deck = new Deck { At = m.At };
        bool other = deck.Msg is not { } was || was.State != m.State || was.Disc != m.Disc || was.Record != m.Record;
        double at = m.Elapsed / 1000.0;
        bool jumped = !other && Math.Abs(at - deck.Elapsed) > 1;
        deck.Msg = m;
        deck.Spring = m.Spring == ushort.MaxValue ? double.PositiveInfinity : m.Spring;
        if (other || jumped) deck.Elapsed = at;
        if (jumped && deck.Voice is { Playing: true } voice) voice.Seek((float)at);
        if (!other) return;
        Silence(deck);
        deck.Asked = false;
        if (m.State == DeckState.Plays) Load(deck);
    }

    /// <summary>Die Noten einer selbst bespielten Platte sind da.</summary>
    public void Hear(DiscMsg m)
    {
        _records[m.Record] = m.Data;
        foreach (var d in _decks.Values) if (d.Msg is { State: DeckState.Plays, Disc: MusicIds.OwnDisc } now && now.Record == m.Record && d.Loading is null && d.Voice is null) Load(d);
    }

    private void Load(Deck deck)
    {
        var m = deck.Msg;
        if (MusicIds.IsTuneDisc(m.Disc))
        {
            var tune = (Tune)(m.Disc - MusicIds.DiscFirst);
            deck.Loading = Task.Run<AudioStream?>(() => MusicPlayer.ReadTune(tune));
        }
        else if (_records.TryGetValue(m.Record, out var data))
            deck.Loading = Task.Run<AudioStream?>(() => Recording.Unpack(data) is { } made ? MusicStage.Wav(made.Render(MusicStage.Source, (int)AudioServer.GetMixRate())) : null);
        else if (!deck.Asked)
        {
            deck.Asked = true;
            _client.SendContent(new DiscAskMsg(m.Record));
        }
    }

    public override void _Process(double delta)
    {
        _time += delta;
        foreach (var deck in _decks.Values) Step(deck, delta);
    }

    private void Step(Deck deck, double delta)
    {
        float pace = (float)MusicRules.Pace(deck.Spring);
        deck.Pace = Mathf.MoveToward(deck.Pace, pace, (float)delta * 1.6f); // der Teller läuft an
        deck.Elapsed += delta * deck.Pace; // wie der Klang, der im selben Tempo anläuft
        deck.Spring = Math.Max(0, deck.Spring - delta);
        bool old = !MusicIds.IsPowered(_client.World.GetBlock(deck.At));
        var at = deck.At.Center + new Vec3d(0, old ? 0.5 : 0.1, 0);
        if (_time - deck.WallsAt > 0.2)
        {
            deck.WallsAt = _time;
            deck.WallsTarget = _audio.Hearing?.Walls(at) ?? 0;
        }
        deck.Walls = deck.Walls < 0 ? (float)deck.WallsTarget : Mathf.MoveToward(deck.Walls, (float)deck.WallsTarget, (float)delta * 40);
        double blocks = _audio.Hearing is { } ear ? (at - ear.Ear).Length : 0;
        if (deck.Loading is { IsCompleted: true } done)
        {
            deck.Loading = null;
            if (done is { IsCompletedSuccessfully: true, Result: { } stream })
            {
                deck.Voice = Voice(old, stream);
                Place(deck, at, blocks);
                if (deck.Elapsed < stream.GetLength()) deck.Voice.Play((float)deck.Elapsed);
            }
            else if (done.Exception is { } broken) GD.PushWarning("Schallplatte: " + broken.GetBaseException().Message);
        }
        if (deck.Crackle is null && SoundBank.Take(Sound.LoopRecord, 0) is { } noise)
        {
            deck.Crackle = Voice(old, noise.Stream);
            Place(deck, at, blocks);
            deck.Crackle.Play((float)(Random.Shared.NextDouble() * noise.Seconds));
            _audio.Announce(Sound.LoopRecord, at);
        }
        Place(deck, at, blocks);
    }

    private AudioStreamPlayer3D Voice(bool old, AudioStream stream)
    {
        var voice = SoundPlayer.Placed();
        voice.Bus = old ? AudioBuses.Horn : AudioBuses.Speaker;
        voice.UnitSize = Near;
        voice.MaxDistance = (float)MusicRules.DeckHearing;
        voice.Stream = stream;
        AddChild(voice);
        return voice;
    }

    private void Place(Deck deck, Vec3d at, double blocks)
    {
        var (db, highs, hz) = Acoustics.Dampen(deck.Walls, blocks, Near);
        foreach (var (voice, level) in new[] { (deck.Voice, Music.Db(1) + Louder), (deck.Crackle, Sounds.Level(Sound.LoopRecord) - Loudness.Raw + 3f) })
        {
            if (voice is null) continue;
            voice.Position = _renderer.ToLocal(at);
            voice.PitchScale = Math.Max(0.1f, deck.Pace);
            voice.MaxDb = voice.VolumeDb = (float)(level + db);
            double open = 1 - Math.Min(1, Loudness.FromDb(voice.VolumeDb));
            voice.AttenuationFilterDb = (float)Math.Max(-80, highs / Math.Max(open, 0.05));
            voice.AttenuationFilterCutoffHz = (float)hz;
        }
    }

    private static void Silence(Deck deck)
    {
        deck.Loading = null;
        foreach (var voice in new[] { deck.Voice, deck.Crackle })
        {
            if (voice is null) continue;
            var stream = voice == deck.Voice ? voice.Stream : null;
            voice.Stop();
            voice.Stream = null;
            voice.QueueFree();
            stream?.Dispose();
        }
        (deck.Voice, deck.Crackle) = (null, null);
    }

    public override void _ExitTree()
    {
        foreach (var d in _decks.Values) Silence(d);
        _decks.Clear();
    }
}
