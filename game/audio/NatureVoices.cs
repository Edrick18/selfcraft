using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Audio;

/// <summary>
/// Vögel, Eule, Grillen, Heuschrecken und der Wind in den Bäumen. Wann etwas ruft, sagt <see cref="NatureNoise"/>; hier werden die Plätze dafür
/// gesucht: ein paar Säulen je Schritt, gemerkt werden höchstens ein Dutzend Kronen und acht Stellen in der Wiese. Ein Vogel singt mehrmals von
/// derselben Krone, dann ist ein anderer dran.
/// </summary>
public partial class NatureVoices : Node
{
    private const double Every = 0.4;
    private const int MostCrowns = 12, MostMeadows = 8, MostSingers = 5;

    private readonly SoundPlayer _player;
    private readonly GameClient _client;
    private readonly Random _rng = new();

    private sealed class Singer
    {
        public required Sound Voice { get; init; }
        public required Vec3d At { get; init; }
        public required float Pitch { get; init; }
        public int Left;
    }

    private readonly List<(BlockPos At, bool Needles)> _crowns = new();
    private readonly List<Vec3d> _meadows = new();
    private readonly List<Singer> _singers = new();
    private readonly List<Vec3d> _crickets = new();
    private Singer? _owl;
    private double _timer, _bird = 2, _hopper = 4, _hoot = 20;
    private int _check;
    private float _chirping;

    public NatureVoices(SoundPlayer player, GameClient client)
    {
        _player = player;
        _client = client;
    }

    public required Func<Vec3d> Listener { get; init; }

    /// <summary>Wie viel von draußen zu hören ist, 0 bis 1 (<see cref="Hearing.Outside"/>); was jeder Stimme eine Wand nimmt, zieht der <see cref="SoundPlayer"/> selbst ab.</summary>
    public required Func<float> Outside { get; init; }

    /// <summary>Anteil der Säulen ringsum, über denen Laub steht.</summary>
    public required Func<float> Cover { get; init; }

    /// <summary>Die Grillen als Quellen für <see cref="Ambient"/>: Wer auf eine zugeht, bringt sie zum Schweigen.</summary>
    public IEnumerable<(Sound, Vec3d, float)> Chirping
    {
        get
        {
            if (_chirping <= 0.02f) yield break;
            var here = Listener();
            foreach (var at in _crickets)
                if ((at - here).Length > 3) yield return (Sound.LoopCrickets, at, _chirping);
        }
    }

    /// <summary>Für den Probelauf: gemerkte Kronen und Wiesenstellen.</summary>
    public (int Crowns, int Meadows) Places => (_crowns.Count, _meadows.Count);

    public override void _Process(double delta)
    {
        _timer -= delta;
        if (_timer > 0) return;
        double dt = Every - Math.Max(_timer, -1);
        _timer = Every;

        bool heard = Outside() > 0.02f;
        var now = Outdoors.At(_client.Calendar, _client.Stats?.Temperature ?? 15, _client.Weather.Precipitation, _client.Wind.Strength);
        Rustle(now, heard);
        if (!heard) // unter Wasser, tief in der Höhle: nichts davon dringt her, also auch nichts suchen
        {
            _chirping = 0;
            return;
        }
        var here = Listener();
        Search(here);
        Sing(now, here, dt);
        Hoot(now, here, dt);
        Chirp(now, here, dt);
    }

    private double Dice(double from, double to) => from + _rng.NextDouble() * (to - from);

    // ---------------- Plätze suchen ----------------

    private void Search(Vec3d here)
    {
        var center = here.ToBlockPos();
        for (int k = 0; k < 3; k++)
        {
            double angle = Dice(0, Math.Tau), far = Dice(9, 36);
            if (NatureNoise.Crown(_client.World, center, (int)(Math.Cos(angle) * far), (int)(Math.Sin(angle) * far)) is not { } crown) continue;
            if (_crowns.Exists(c => Math.Abs(c.At.X - crown.At.X) + Math.Abs(c.At.Z - crown.At.Z) < 5)) continue;
            if (_crowns.Count >= MostCrowns) _crowns.RemoveAt(_rng.Next(_crowns.Count));
            _crowns.Add(crown);
        }
        for (int k = 0; k < 2; k++)
        {
            double angle = Dice(0, Math.Tau), far = Dice(5, 18);
            if (NatureNoise.Meadow(_client.World, center, (int)(Math.Cos(angle) * far), (int)(Math.Sin(angle) * far)) is not { } spot) continue;
            if (_meadows.Exists(m => (m - spot).Length < 4)) continue;
            if (_meadows.Count >= MostMeadows) _meadows.RemoveAt(_rng.Next(_meadows.Count));
            _meadows.Add(spot);
        }
        // zu weit weg oder gefällt: vergessen (je Schritt wird eine Krone nachgesehen)
        _crowns.RemoveAll(c => (c.At.Center - here).Length > 50);
        _meadows.RemoveAll(m => (m - here).Length > 26);
        if (_crowns.Count > 0)
        {
            _check = (_check + 1) % _crowns.Count;
            var at = _crowns[_check].At;
            if (!Trees.IsLeaves(_client.World.GetBlock(at))) _crowns.RemoveAt(_check);
        }
    }

    // ---------------- Wind in den Bäumen ----------------

    private void Rustle(Outdoors now, bool heard)
    {
        double needles = 0;
        foreach (var c in _crowns)
            if (c.Needles) needles += 1.0 / _crowns.Count;
        var (foliage, sough) = heard ? NatureNoise.Rustle(Cover(), needles, now) : default;
        _player.SetBed(Sound.LoopFoliage, (float)foliage);
        _player.SetBed(Sound.LoopNeedles, (float)sough);
    }

    // ---------------- Vögel ----------------

    private void Sing(Outdoors now, Vec3d here, double dt)
    {
        double busy = NatureNoise.Birds(now);
        if (busy <= 0.01)
        {
            _singers.Clear();
            return;
        }
        double pause = NatureNoise.BusySeconds / busy;
        _bird = Math.Min(_bird, pause * 2) - dt;
        if (_bird > 0) return;
        _bird = pause * Dice(0.3, 1.7);
        _singers.RemoveAll(s => s.Left <= 0 || (s.At - here).Length > 95);
        var singer = _singers.Count > 0 && (_singers.Count >= MostSingers || _rng.NextDouble() < 0.6) ? _singers[_rng.Next(_singers.Count)] : NewSinger(now, here);
        if (singer is null) return;
        singer.Left--;
        _player.Play(singer.Voice, singer.At, (float)Dice(0.65, 1), singer.Pitch);
    }

    private Singer? NewSinger(Outdoors now, Vec3d here)
    {
        var voice = NatureNoise.Bird(now, _crowns.Count > 0, _meadows.Count > 0, _rng.NextDouble());
        if (voice == Sound.None) return null;
        Vec3d at;
        if (voice == Sound.BirdLark) at = _meadows[_rng.Next(_meadows.Count)] + new Vec3d(Dice(-9, 9), Dice(16, 26), Dice(-9, 9)); // sie steht singend über der Wiese
        else if (_crowns.Count == 0) at = _meadows[_rng.Next(_meadows.Count)] + new Vec3d(Dice(-20, 20), Dice(8, 16), Dice(-20, 20)); // Krähen ziehen vorbei
        else
        {
            // von drei Kronen die, von der am meisten herüberkommt: Was ganz hinten oder hinter Stämmen singt, geht im Wind unter
            (at, double best) = (default, double.MaxValue);
            for (int k = 0; k < 3; k++)
            {
                var perch = _crowns[_rng.Next(_crowns.Count)].At.Center + new Vec3d(0, 1, 0);
                double lost = (perch - here).Length + 2.5 * (_player.Hearing?.Walls(perch) ?? 0);
                if (lost < best) (at, best) = (perch, lost);
            }
            if (voice == Sound.BirdCuckoo) at = Away(here, at, Dice(48, 78));
        }
        var singer = new Singer { Voice = voice, At = at, Pitch = (float)Dice(0.9, 1.1), Left = voice == Sound.BirdCuckoo ? _rng.Next(2, 5) : _rng.Next(3, 9) };
        _singers.Add(singer);
        return singer;
    }

    /// <summary>In derselben Richtung, aber so weit entfernt.</summary>
    private static Vec3d Away(Vec3d here, Vec3d at, double distance)
    {
        double dx = at.X - here.X, dz = at.Z - here.Z, length = Math.Max(1, Math.Sqrt(dx * dx + dz * dz));
        return new Vec3d(here.X + dx / length * distance, at.Y, here.Z + dz / length * distance);
    }

    private void Hoot(Outdoors now, Vec3d here, double dt)
    {
        double mood = NatureNoise.Owls(now);
        if (mood <= 0.01 || _crowns.Count < 3) return; // sie lebt im Wald, nicht am einzelnen Baum
        _hoot -= dt * mood;
        if (_hoot > 0) return;
        if (_owl is not { Left: > 0 })
            _owl = new Singer
            {
                Voice = Sound.Owl, At = Away(here, _crowns[_rng.Next(_crowns.Count)].At.Center, Dice(24, 46)), Pitch = (float)Dice(0.9, 1.1), Left = _rng.Next(2, 5),
            };
        _player.Play(Sound.Owl, _owl.At, (float)Dice(0.65, 1), _owl.Pitch);
        _hoot = --_owl.Left > 0 ? Dice(9, 17) : NatureNoise.OwlSeconds * Dice(0.5, 1.6);
    }

    // ---------------- In der Wiese ----------------

    private void Chirp(Outdoors now, Vec3d here, double dt)
    {
        _chirping = (float)NatureNoise.Crickets(now);
        _crickets.RemoveAll(c => (c - here).Length > 21);
        if (_chirping > 0.02f && _crickets.Count < 2)
            foreach (var m in _meadows)
            {
                if ((m - here).Length < 5 || _crickets.Exists(c => (c - m).Length < 9)) continue;
                _crickets.Add(m);
                break;
            }

        double hop = NatureNoise.Grasshoppers(now);
        if (hop <= 0.01 || _meadows.Count == 0) return;
        _hopper -= dt * hop;
        if (_hopper > 0) return;
        _hopper = Dice(3, 11);
        _player.Play(Sound.Grasshopper, _meadows[_rng.Next(_meadows.Count)], (float)Dice(0.6, 1), (float)Dice(0.92, 1.06));
    }
}
