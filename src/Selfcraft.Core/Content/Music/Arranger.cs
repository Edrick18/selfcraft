namespace Selfcraft.Core.Content;

/// <summary>Was jemand in einem Stück übernimmt; der Server teilt es zu.</summary>
public enum Role : byte { Solo, Lead, Second, Accompany, Beat }

/// <summary>Ein Ton, wie er gespielt wird: Beginn und Länge in Sekunden, Tonhöhe (bei Trommeln der Schlag) und Anschlag (1 bis 127).</summary>
public readonly record struct PlayedNote(float Start, float Length, byte Note, byte Force);

/// <summary>
/// Macht aus einem <see cref="Piece"/> die Stimme eines Instruments: legt die Melodie in seinen Umfang, baut die Begleitung, und lässt es atmen: betonte Schläge, Bögen
/// über vier Takte, kleine Ungenauigkeiten und ein langsamerer Schluss. Für alle Mitspielenden gilt dieselbe Zeit (<see cref="Clock"/>).
/// </summary>
public static class Arranger
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(Piece, Instrument, Role), PlayedNote[]> Ready = new();

    /// <summary>So lange hallt der letzte Ton nach, bevor ein Stück zu Ende ist.</summary>
    public const double Tail = 2.5;

    /// <summary>Kann dieses Instrument das Stück, ohne dass die Melodie aus seinem Umfang fällt? Trommeln können alle.</summary>
    public static bool Suits(Piece p, Instrument kind) => Instruments.Of(kind).IsDrum || Octave(p, Instruments.Of(kind)) is not null;

    /// <summary>Um so viele Halbtöne (ganze Oktaven) verschiebt das Instrument die Melodie; null: Sie passt in keiner Lage.</summary>
    public static int? Octave(Piece p, InstrumentDef d)
    {
        int? best = null;
        for (int k = -36; k <= 36; k += 12)
            if (p.Lowest + k >= d.Lowest && p.Highest + k <= d.Highest && (best is not { } b || Far(k) < Far(b))) best = k;
        return best;
        double Far(int k) => System.Math.Abs((p.Lowest + p.Highest) / 2.0 + k - d.Home);
    }

    /// <summary>Wann eine Stelle des Stücks erklingt (Sekunden). Die letzten beiden Takte werden langsamer.</summary>
    public static double Clock(Piece p, double at)
    {
        double unit = 60 / p.PerMinute, slow = System.Math.Max(0, at - (End(p) - 2 * p.Bar));
        return at * unit + slow * slow * unit * 0.32 / (2 * p.Bar);
    }

    private static double End(Piece p) => p.Length + p.Canon;

    /// <summary>Dauer samt Nachklang, für alle Stimmen gleich.</summary>
    public static double Seconds(Piece p) => Clock(p, End(p)) + Tail;

    public static IReadOnlyList<PlayedNote> Part(Piece p, Instrument kind, Role role) => Ready.GetOrAdd((p, kind, role), k => Write(k.Item1, k.Item2, k.Item3));

    private static PlayedNote[] Write(Piece p, Instrument kind, Role role)
    {
        var d = Instruments.Of(kind);
        var dice = new Random(p.Key.Sum(c => c) * 131 + (int)kind * 17 + (int)role);
        var notes = new List<PlayedNote>();
        int octave = Octave(p, d) ?? 0;
        if (d.IsDrum) Beat();
        else if (role == Role.Accompany && d.Chords) Accompany(d.Highest);
        else if (role == Role.Second && !d.Chords) Second();
        else
        {
            Melody(p.Tune, octave, 0, 1);
            if (d.Chords) Accompany(128);
        }
        return [.. notes.OrderBy(n => n.Start)];

        // Betonung: Taktanfang, halber Takt; dazu ein Bogen über vier Takte
        double Stress(double at)
        {
            double t = at - p.Pickup, bar = ((t % p.Bar) + p.Bar) % p.Bar, arch = System.Math.Sin(System.Math.PI * (((t / (4 * p.Bar)) % 1 + 1) % 1));
            return (bar < 0.01 ? 1 : System.Math.Abs(bar - p.Bar / 2.0) < 0.01 ? 0.94 : bar % p.Beat < 0.01 ? 0.89 : 0.82) * (0.9 + 0.13 * arch);
        }

        void Play(double at, double length, int note, double force, double late = 0)
        {
            if (!d.Plays(note)) return;
            double wobble = (dice.NextDouble() + dice.NextDouble() - 1) * 0.008, start = System.Math.Max(0, Clock(p, at) + wobble + late + 0.03), end = Clock(p, at + length);
            notes.Add(new((float)start, (float)System.Math.Max(0.05, end - Clock(p, at)), (byte)note, (byte)System.Math.Clamp(force * Stress(at) * (0.96 + dice.NextDouble() * 0.08) * 100, 8, 127)));
        }

        void Melody(IReadOnlyList<ScoreNote> tune, int shift, double later, double force)
        {
            for (int i = 0; i < tune.Count; i++)
            {
                var n = tune[i];
                // Bläser binden, aber denselben Ton stoßen sie neu an; am Ende eines Viertakters wird geatmet
                double held = n.Length;
                if (d.Way == ToneWay.Blown)
                {
                    bool same = i + 1 < tune.Count && tune[i + 1].Note == n.Note, breath = ((n.At + n.Length - p.Pickup) % (4 * p.Bar) + 4 * p.Bar) % (4 * p.Bar) < 0.01;
                    held -= System.Math.Min(n.Length * 0.35, (breath ? 0.16 : same ? 0.07 : 0) * p.PerMinute / 60);
                }
                Play(n.At + later, held, n.Note + shift, 0.86 * force);
            }
        }

        // Zweite Bläserstimme: im Kanon dieselbe Melodie später, sonst eine Terz, Quarte oder Sexte darunter, wie es zum Akkord passt
        void Second()
        {
            if (p.Canon > 0) { Melody(p.Tune, octave, p.Canon, 0.9); return; }
            var below = p.Tune.Select(n =>
            {
                var chord = p.Harmony.LastOrDefault(c => c.At <= n.At + 0.001 && c.At + c.Length > n.At + 0.001);
                int note = n.Note - 3;
                foreach (int step in (ReadOnlySpan<int>)[3, 4, 5, 8, 9, 7])
                    if (chord.Length > 0 && chord.Has(n.Note - step)) { note = n.Note - step; break; }
                return n with { Note = d.Plays(note + octave) ? note : n.Note };
            }).ToArray();
            Melody(below, octave, 0, 0.72);
        }

        // Tiefster Ton eines Akkords in der Lage ab „from“
        static int Above(int from, int tone) => from + ((tone - from) % 12 + 12) % 12;

        void Accompany(int under)
        {
            if (p.Low.Count > 0)
            {
                foreach (var n in p.Low) Play(n.At, n.Length * 1.05, Fold(n.Note), 0.58);
                if (role == Role.Accompany && kind != Instrument.Piano) Chords(0.42, false);
                return;
            }
            Chords(role == Role.Accompany ? 0.62 : 0.5, true);

            int Fold(int note)
            {
                while (note < d.Lowest) note += 12;
                return note;
            }
        }

        void Chords(double force, bool bass)
        {
            int deep = kind == Instrument.Lute ? 48 : kind == Instrument.Harp ? 40 : 38, middle = kind == Instrument.Lute ? 55 : 53;
            for (int i = 0; i < p.Harmony.Count; i++)
            {
                var c = p.Harmony[i];
                // die Mittelstimmen bleiben unter der Melodie
                int top = 128;
                if (role != Role.Accompany)
                    foreach (var n in p.Tune) if (n.At + n.Length > c.At && n.At < c.At + c.Length) top = System.Math.Min(top, n.Note + octave);
                int low = Above(deep, c.Root);
                int[] upper = [.. c.Tones.Select(t => Above(middle, t)).Order()];
                if (role == Role.Accompany && kind == Instrument.Lute) upper = [.. upper, .. upper.Select(n => n + 12)];
                upper = [.. upper.Where(n => n < top && n != low)];
                double unit = p.Beat;
                int steps = System.Math.Max(1, (int)System.Math.Round(c.Length / unit));
                bool strong = c.Length + 0.01 >= p.Bar / 2.0;
                switch (p.Style)
                {
                    case Accompaniment.Flowing: // gebrochen: Grundton, Quinte, Oktave, Terz und zurück
                    {
                        if (bass) Play(c.At, c.Length, low, force);
                        int[] broken = [.. new[] { low + 7, low + 12 }.Concat(upper.Where(n => n > low + 7)).Where(n => n < top).Distinct().Order()];
                        double half = unit >= 3 ? 1 : unit / 2;
                        int count = (int)System.Math.Round(c.Length / half);
                        for (int k = 1; k < count && broken.Length > 0; k++)
                        {
                            int j = (k - 1) % System.Math.Max(1, 2 * broken.Length - 2);
                            Play(c.At + k * half, half * 2.2, broken[System.Math.Min(j < broken.Length ? j : 2 * broken.Length - 2 - j, broken.Length - 1)], force * 0.72);
                        }
                        break;
                    }
                    case Accompaniment.Waltz: // Bass, dann zweimal der Akkord darüber
                        if (bass) Play(c.At, unit * 1.1, low, force);
                        for (int k = 1; k < steps; k++) Strum(c.At + k * unit, unit * 0.7, upper, force * 0.7);
                        if (steps == 1 && !bass) Strum(c.At, unit, upper, force * 0.7);
                        break;
                    case Accompaniment.Dance: // Grundton und Quinte im Wechsel, nach jedem der Akkord
                        for (int k = 0; k < steps; k++)
                            if (k % 2 == 0 && bass) Play(c.At + k * unit, unit * 0.9, k % 4 == 0 ? low : low + 7 - (low + 7 > 50 ? 12 : 0) is var f && d.Plays(f) ? f : low, force);
                            else Strum(c.At + k * unit, unit * 0.55, upper, force * 0.72);
                        break;
                    case Accompaniment.Drone: // leere Quinte, selten angeschlagen
                        if (bass) { Play(c.At, c.Length, low, force); Play(c.At, c.Length, low + 7, force * 0.8, 0.03); }
                        if (strong && upper.Length > 0) Strum(c.At + c.Length / 2, c.Length / 2, [.. upper.Take(2)], force * 0.6);
                        break;
                    default: // Choral: voller Akkord auf jeden halben Takt
                        if (bass) Play(c.At, c.Length, low, force);
                        Strum(c.At, c.Length, upper, force * 0.75);
                        if (steps >= 4) Strum(c.At + c.Length / 2, c.Length / 2, upper, force * 0.62);
                        break;
                }
            }
        }

        // Gezupftes wird gestrichen oder gebrochen angeschlagen, am Klavier fast zugleich
        void Strum(double at, double length, int[] chord, double force)
        {
            double apart = kind switch { Instrument.Lute => 0.014, Instrument.Harp => 0.045, _ => 0.003 };
            for (int i = 0; i < chord.Length; i++) Play(at, length, chord[i], force * (1 - 0.05 * i), i * apart);
        }

        void Beat()
        {
            bool big = kind == Instrument.BassDrum;
            double from = p.Pickup, end = p.Length + p.Canon;
            for (int bar = 0; from + bar * p.Bar < end - 0.01; bar++)
            {
                double t = from + bar * p.Bar;
                bool last = t + p.Bar >= end - 0.01, turn = bar % 4 == 3;
                int beats = p.Bar / p.Beat;
                Play(t, p.Beat, big ? 1 : 0, big ? 0.74 : 0.95);
                if (last) break;
                for (int k = 1; k < beats; k++)
                {
                    bool half = beats % 2 == 0 && k == beats / 2;
                    if (big) { if (half) Play(t + k * p.Beat, p.Beat, 0, 0.6); }
                    else Play(t + k * p.Beat, p.Beat, half ? 0 : 1, half ? 0.72 : 0.62);
                }
                if (big) continue;
                // kleine Schläge am Rand füllen auf, am Ende des Viertakters etwas dichter
                if (p.Beat >= 2) for (int k = turn ? 1 : beats - 1; k < beats; k++) Play(t + k * p.Beat + p.Beat / 2.0, 1, 2, 0.42);
                else if (turn) Play(t + p.Bar - 0.5, 0.5, 2, 0.4);
            }
        }
    }
}
