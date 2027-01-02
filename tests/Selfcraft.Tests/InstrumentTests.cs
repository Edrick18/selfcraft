using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Instrumente, Noten und Mischer (Paket Music): Takte gehen auf, keine Stimme verlässt ihren Umfang, nichts knackt, jeder Ton hat seine Höhe.</summary>
public static class InstrumentTests
{
    private const int Rate = 22050;

    private static string Folder
    {
        get
        {
            string root = AppContext.BaseDirectory;
            while (!File.Exists(Path.Combine(root, "Selfcraft.sln"))) root = Path.GetDirectoryName(root) ?? throw new Exception("Selfcraft.sln nicht gefunden");
            return Path.Combine(root, "sounds");
        }
    }

    /// <summary>Statt der Aufnahmen reine Sinustöne in ihrer Höhe, so lang wie die Dateien; die Trommeln klingen ab.</summary>
    private static Mixer.Source Pure()
    {
        var made = new Dictionary<(Sound, int), float[]>();
        return (sound, take) =>
        {
            if (!made.TryGetValue((sound, take), out var x))
            {
                var d = Instruments.All.Single(i => i.Sound == sound);
                double hz = d.IsDrum ? 90 : Mixer.Hertz(Tones.Of(d.Kind)[take].Note), seconds = d.IsDrum ? 1 : 7;
                if (!d.IsDrum && Tones.Of(d.Kind)[take] is { LoopTo: > 0 } loop) hz = Math.Round(hz * (loop.LoopTo - loop.LoopFrom)) / (loop.LoopTo - loop.LoopFrom); // wie die Aufnahmen: Die Schleife passt auf ganze Schwingungen
                x = new float[(int)(seconds * Rate)];
                for (int i = 0; i < x.Length; i++)
                {
                    double t = (double)i / Rate, fade = d.Way == ToneWay.Blown ? 1 : Math.Exp(-t * 1.5);
                    x[i] = (float)(0.4 * fade * Math.Min(1, t * 400) * Math.Min(1, (seconds - t) * 200) * Math.Sin(2 * Math.PI * hz * t));
                }
                made[(sound, take)] = x;
            }
            return (x, Rate);
        };
    }

    private static double Energy(float[] x, int from, int length, double hz)
    {
        double re = 0, im = 0;
        for (int i = 0; i < length; i++)
        {
            double w = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / length), a = 2 * Math.PI * hz * i / Rate;
            re += x[from + i] * w * Math.Cos(a);
            im += x[from + i] * w * Math.Sin(a);
        }
        return Math.Sqrt(re * re + im * im) / length;
    }

    [Test]
    public static void EveryBarAddsUp()
    {
        var wrong = new List<string>();
        Assert.True(Scores.All.Length >= 12 && Scores.All.Select(p => p.Key).Distinct().Count() == Scores.All.Length, "Stücke");
        foreach (var p in Scores.All)
        {
            var bars = Scores.BarsOf(p.Melody);
            for (int i = 0; i < bars.Length; i++)
                if (Scores.LengthOf(bars[i]) is var l && Math.Abs(l - p.Bar) > 1e-6 && !(i == 0 && l < p.Bar) && !(i == bars.Length - 1 && l <= p.Bar)) wrong.Add($"{p.Key}, Takt {i + 1}: {l} statt {p.Bar}");
            if (p.Bass.Length > 0 && Math.Abs(Scores.LengthOf(p.Bass) - p.Length) > 1e-6) wrong.Add($"{p.Key}: Bass {Scores.LengthOf(p.Bass)}, Melodie {p.Length}");
            if (p.Harmony.Count == 0 || p.Harmony.Max(c => c.At + c.Length) is var end && Math.Abs(end - p.Length) > p.Bar) wrong.Add($"{p.Key}: Akkorde enden bei {p.Harmony.Max(c => c.At + c.Length)}, Melodie bei {p.Length}");
            if (p.Origin.Length < 15) wrong.Add($"{p.Key}: ohne Herkunft");
            if (Arranger.Seconds(p) is < 15 or > 175) wrong.Add($"{p.Key}: {Arranger.Seconds(p):0} s"); // muss auf eine Platte passen
        }
        Assert.True(wrong.Count == 0, string.Join("; ", wrong));
    }

    [Test]
    public static void EveryPartStaysOnItsInstrument()
    {
        foreach (var d in Instruments.All)
        {
            Assert.True(Scores.All.Count(p => Arranger.Suits(p, d.Kind)) >= (d.IsDrum ? Scores.All.Length : 6), $"{d.Name}: zu wenige Stücke");
            foreach (var p in Scores.All.Where(p => Arranger.Suits(p, d.Kind)))
                foreach (var role in d.IsDrum ? [Role.Beat] : d.Chords ? [Role.Solo, Role.Lead, Role.Accompany] : new[] { Role.Lead, Role.Second })
                {
                    var notes = Arranger.Part(p, d.Kind, role);
                    string what = $"{p.Key}, {d.Name}, {role}";
                    Assert.True(notes.Count > 8, $"{what}: {notes.Count} Töne");
                    Assert.True(notes.All(n => d.Plays(n.Note) && n.Force is > 0 and <= 127 && n.Start >= 0 && n.Start + n.Length <= Arranger.Seconds(p)), $"{what}: Ton außerhalb");
                    Assert.True(notes.Zip(notes.Skip(1)).All(x => x.First.Start <= x.Second.Start), $"{what}: durcheinander");
                    if (d.Way == ToneWay.Blown) Assert.True(notes.Zip(notes.Skip(1)).All(x => x.Second.Start - x.First.Start > 0.05), $"{what}: zwei Töne zugleich");
                    for (int i = 0, k = 0; i < notes.Count; i++) // nie mehr, als der Server beim freien Spielen nähme
                    {
                        while (notes[i].Start - notes[k].Start > 1) k++;
                        Assert.True(i - k < Instruments.PerSecond * 1.5, $"{what}: {i - k + 1} Töne in einer Sekunde");
                    }
                }
        }
    }

    [Test]
    public static void NoToneIsShiftedFar()
    {
        foreach (var d in Instruments.All.Where(d => !d.IsDrum))
            for (int note = d.Lowest; note <= d.Highest; note++)
                for (int again = 0; again < 2; again++)
                {
                    var (take, rate) = Instruments.Pick(d.Kind, note, again);
                    Assert.True(Math.Abs(Tones.Of(d.Kind)[take].Note - note) <= Instruments.Shift, $"{d.Name} {note}: Aufnahme {Tones.Of(d.Kind)[take].Note}");
                    Assert.True(Math.Abs(Mixer.Hertz(Tones.Of(d.Kind)[take].Note) * rate - Mixer.Hertz(note)) < 0.01, $"{d.Name} {note}: Höhe");
                }
    }

    [Test]
    public static void EveryRecordingIsThere()
    {
        long size = 0;
        foreach (var d in Instruments.All)
        {
            int count = d.IsDrum ? Instruments.Strokes(d.Kind).Sum(s => s.Takes.Length) : Tones.Of(d.Kind).Length;
            Assert.True(!File.Exists(Path.Combine(Folder, SoundFiles.Name(d.Sound, count))), $"{d.Name}: mehr Aufnahmen als Einträge");
            for (int i = 0; i < count; i++)
            {
                string path = Path.Combine(Folder, SoundFiles.Name(d.Sound, i));
                Assert.True(File.Exists(path), path);
                size += new FileInfo(path).Length;
                var info = SoundFiles.Read(File.ReadAllBytes(path))!.Value;
                Assert.Equal(1, info.Channels, path);
                if (!d.IsDrum && Tones.Of(d.Kind)[i] is { LoopTo: > 0 } loop) Assert.True(loop.LoopFrom > 0.3 && loop.LoopTo - loop.LoopFrom > 1 && loop.LoopTo < info.Seconds, $"{path}: Schleife {loop} in {info.Seconds:0.00} s");
                else Assert.True(d.Way != ToneWay.Blown, $"{path}: ein Bläser braucht eine Schleife");
            }
        }
        Assert.True(size < 12L << 20, $"{size / 1048576.0:0.0} MB, höchstens 12");
    }

    [Test]
    public static void TheMixerKeepsPitchAndDoesNotClick()
    {
        var source = Pure();
        foreach (var d in Instruments.All)
        {
            // Töne quer durch den Umfang, der letzte lang genug für die Schleife
            int[] wanted = d.IsDrum ? [.. Enumerable.Range(0, d.Highest + 1)] : [d.Lowest + 2, d.Home, d.Home + 2, d.Highest - 2, d.Home];
            // je tiefer, desto länger wird gemessen: Erst dann sind zwei Töne im Abstand eines halben Halbtons zu unterscheiden
            double[] window = [.. wanted.Select(n => d.IsDrum ? 0.35 : Math.Max(0.35, 2.2 / (Mixer.Hertz(n) * 0.0293)))];
            var notes = wanted.Select((n, i) => new PlayedNote((float)(0.1 + window.Take(i).Sum(w => w + 0.25)), i == wanted.Length - 1 && !d.IsDrum ? 9 : (float)window[i] + 0.2f, (byte)n, 90)).ToArray();
            double seconds = notes[^1].Start + notes[^1].Length + 2;
            var x = Mixer.Render(d.Kind, notes, seconds, source, Rate);
            float top = x.Max(MathF.Abs);
            Assert.True(top is > 0.02f and <= Mixer.Peak + 0.001f, $"{d.Name}: Spitze {top}");
            Assert.True(MathF.Abs(x[^1]) < 1e-4f && MathF.Abs(x[0]) < 1e-4f, $"{d.Name}: fängt oder hört nicht still auf");
            if (d.IsDrum) continue;
            for (int i = 0; i < wanted.Length; i++)
            {
                int from = (int)((notes[i].Start + 0.15) * Rate), length = (int)(window[i] * Rate);
                double right = Energy(x, from, length, Mixer.Hertz(wanted[i]));
                double above = Energy(x, from, length, Mixer.Hertz(wanted[i]) * 1.0293), below = Energy(x, from, length, Mixer.Hertz(wanted[i]) / 1.0293);
                Assert.True(right > 3 * above && right > 3 * below, $"{d.Name}: Ton {wanted[i]} hat nicht seine Höhe ({right:0.0000}, darüber {above:0.0000}, darunter {below:0.0000})");
            }
            // ein Knacken wäre ein Sprung, steiler als der höchste Ton selbst
            double steep = top * 2 * Math.PI * Mixer.Hertz(wanted.Max()) * 1.4 / Rate;
            for (int i = 1; i < x.Length; i++) if (Math.Abs(x[i] - x[i - 1]) > steep) throw new Exception($"{d.Name}: Sprung von {Math.Abs(x[i] - x[i - 1]):0.000} bei {(double)i / Rate:0.000} s");
        }
    }

    [Test]
    public static void DiscsKeepWhatWasPlayed()
    {
        var made = new Recording
        {
            By = "Anna", Seconds = 20,
            Tracks = [new(Instrument.Lute, PlayMsg.Free, Role.Solo, 0, 1, 12, [new(1.5f, 0.4f, 60, 90), new(2, 1, 64, 70)]), new(Instrument.FrameDrum, 0, Role.Beat, -4, 3, 9, [])],
        };
        var read = Recording.Unpack(made.Pack())!;
        Assert.True(read.By == "Anna" && read.Seconds == 20 && read.Tracks.Length == 2 && read.Tracks[0].Notes.SequenceEqual(made.Tracks[0].Notes), "gelesen wie geschrieben");
        var beat = read.Tracks[1].OnDisc();
        Assert.True(beat.Count > 4 && beat.All(n => n.Start is >= 3 and < 9), "das Stück lief schon, auf der Platte ist nur, was zu hören war");
        var x = read.Render(Pure(), Rate);
        Assert.True(x.Length == 20 * Rate && x.Max(MathF.Abs) > 0.02f && x[^1] == 0, "klingt");
        byte[] broken = made.Pack();
        broken[10] ^= 0xff;
        Recording.Unpack(broken); // wirft nicht
        Assert.True(Recording.Unpack([]) is null && Recording.Unpack([1, 2, 3]) is null && Recording.Unpack([.. made.Pack().Take(20)]) is null, "Unsinn ist keine Platte");
    }

    [Test]
    public static void MessagesArriveAsTheyWereSent()
    {
        var at = new BlockPos(3, -4, 5);
        ContentMsg[] all =
        [
            new PlayMsg(4, at), new PlayMsg(PlayMsg.Free, null), new StopPlayMsg(), new PerformMsg(7, true, 3, 2, 1, 9, -1200, at), new PerformMsg(7, false), new DeckMsg(at, DeckState.Records, MusicIds.BlankDisc, 0, 4200, 180),
            new DiscAskMsg(12), new BellMsg(at, 12), new HandBellMsg(),
        ];
        foreach (var m in all) Assert.Equal(m, Again(m), m.GetType().Name);
        var strokes = (StrokesMsg)Again(new StrokesMsg(5, [new(10, 60, 90), new(400, 60, 0)]))!;
        Assert.True(strokes.Player == 5 && strokes.Strokes is [{ At: 10, Note: 60, Force: 90 }, { At: 400, Force: 0 }], "Töne");
        Assert.True(((DiscMsg)Again(new DiscMsg(3, [1, 2, 3]))!).Data.SequenceEqual((byte[])[1, 2, 3]), "Platte");

        static ContentMsg? Again(ContentMsg m)
        {
            using var s = new MemoryStream();
            using var w = new BinaryWriter(s);
            typeof(ContentMsg).GetMethod("WriteBody", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(m, [w]);
            w.Flush();
            s.Position = 0;
            var read = MusicMessages.Read(m.Kind, new BinaryReader(s));
            Assert.True(s.Position == s.Length, $"{m.GetType().Name}: {s.Length - s.Position} Bytes übrig");
            return read;
        }
    }

    [Test]
    public static void BellsAndSpringsFollowTheirRules()
    {
        int[] strokes = [.. Enumerable.Range(0, 25).Select(MusicRules.Strokes)];
        Assert.True(strokes[0] == 12 && strokes[1] == 1 && strokes[12] == 12 && strokes[13] == 1 && strokes[23] == 11 && strokes[24] == 12 && strokes.All(s => s is >= 1 and <= 12), string.Join(",", strokes));
        Assert.True(MusicRules.Pace(100) == 1 && MusicRules.Pace(MusicRules.SlowsFrom / 2) is > 0.5f and < 0.9f && MusicRules.Pace(0) > 0.3f, "die Feder läuft ab");
        Assert.True(MusicRules.Swing(0) == 0 && Enumerable.Range(1, 60).Max(i => Math.Abs(MusicRules.Swing(i / 10.0))) is > 0.3f and < 0.8f && Math.Abs(MusicRules.Swing(8.9)) < 0.02f, "die Glocke schwingt aus");
        foreach (var tune in Enum.GetValues<Tune>().Take(MusicIds.Tunes)) Assert.True(MusicRules.Seconds(tune) is > 60 and < 200 && ItemRegistry.Get(MusicIds.Disc(tune)).Name.Contains(MusicRules.TuneName(tune)), tune.ToString());
    }

    [Test]
    public static void HandsReachTheInstrument()
    {
        // Schulter bis Faust sind gut 0,62 Blöcke; weiter weg griffe die Hand ins Leere
        foreach (var d in Instruments.All)
            for (int note = d.Lowest; note <= d.Highest; note++)
                foreach (bool own in new[] { false, true })
                    for (int k = 0; k < 12; k++)
                    {
                        float since = k * 0.06f;
                        var pose = MusicMotion.Pose(d.Kind, new Fingers(note, since, Math.Max(d.Lowest, note - 12), since, k * 0.4f), own);
                        foreach (var (hand, side) in new[] { (pose.Right, 1), (pose.Left, -1) })
                        {
                            Assert.True(float.IsFinite(hand.X + hand.Y + hand.Z), $"{d.Name}: Hand im Nichts");
                            double far = Math.Sqrt(Math.Pow(hand.X - side * 0.3, 2) + Math.Pow(hand.Y - (d.Seated ? 0.95 : 1.32), 2) + Math.Pow(hand.Z, 2));
                            Assert.True(far < 1.1, $"{d.Name}, Ton {note}: Hand {far:0.00} Blöcke von der Schulter");
                        }
                    }
    }
}
