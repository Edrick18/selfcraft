using System.Globalization;
using System.Text.RegularExpressions;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Time;

namespace Selfcraft.Tests;

/// <summary>Musik: welches Stück wann erklingt, die Stille dazwischen, was sie vertreibt, und die Dateien im Ordner <c>music/</c>.</summary>
public static class MusicTests
{
    private static string Root
    {
        get
        {
            string root = AppContext.BaseDirectory;
            while (!File.Exists(Path.Combine(root, "Selfcraft.sln"))) root = Path.GetDirectoryName(root) ?? throw new Exception("Selfcraft.sln nicht gefunden");
            return root;
        }
    }

    private static string Folder => Path.Combine(Root, "music");

    /// <summary>Ein Tag in der Mitte des Monats (0 = Januar), trocken und mild.</summary>
    private static Outdoors At(double hour, int month = 5, double rain = 0, double air = 18)
    {
        var calendar = new GameCalendar(48, 9) { TotalDays = month * 9 + 4 + hour / 24 };
        return Outdoors.At(calendar, air, rain, 0);
    }

    private static Tune? Choose(Outdoors o, double woods = 0, double open = 1, Tune? last = null) => Music.Choose(o, woods, open, last);

    // ---------------- Auswahl ----------------

    [Test]
    public static void ThePieceFitsTheSituation()
    {
        for (int month = 0; month < 12; month++) // mild ist es hier auch im Winter, damit die Tageszeit entscheidet
        {
            Assert.Equal(Tune.Night, Choose(At(0, month))!.Value, $"Monat {month}: Mitternacht");
            Assert.Equal(Tune.Night, Choose(At(3, month))!.Value, $"Monat {month}: drei Uhr");
            Assert.Equal(Tune.Night, Choose(At(22, month))!.Value, $"Monat {month}: 22 Uhr");
            Assert.Equal(Tune.Morning, Choose(At(8, month))!.Value, $"Monat {month}: acht Uhr");
            Assert.Equal(Tune.Journey, Choose(At(13, month))!.Value, $"Monat {month}: mittags auf der Wiese");
            Assert.Equal(Tune.Noon, Choose(At(13, month), woods: 0.7)!.Value, $"Monat {month}: mittags im Wald");
        }
        Assert.Equal(Tune.Evening, Choose(At(18.5))!.Value, "Sommerabend");
        Assert.Equal(Tune.Evening, Choose(At(16.5, 0))!.Value, "Der Winterabend kommt früher");
        Assert.Equal(Tune.Noon, Choose(At(13), open: 0)!.Value, "Im Haus oder Stollen nicht das Stück für den freien Himmel");
        Assert.Equal(Tune.Morning, Choose(At(GameCalendar.StartHour + (Conductor.FirstUntil / 60) * 24 / 48))!.Value, "Das erste Stück einer neuen Welt gehört noch zum Morgen");
    }

    [Test]
    public static void RainAndWinterHaveTheirOwn()
    {
        foreach (double hour in new[] { 1.0, 8, 13, 18.5 })
        {
            Assert.Equal(Tune.Rain, Choose(At(hour, rain: 0.6), woods: 0.7)!.Value, $"{hour} Uhr: Regen");
            Assert.Equal(Tune.Rain, Choose(At(hour, 0, air: -4))!.Value, $"{hour} Uhr: Winter");
            Assert.True(Choose(At(hour, rain: 0.05)) != Tune.Rain, $"{hour} Uhr: ein paar Tropfen sind kein Regen");
            Assert.True(Choose(At(hour, 0, air: 28)) != Tune.Rain, $"{hour} Uhr: In den Tropen merkt man vom Winter nichts");
        }
        Assert.Equal(Tune.Night, Choose(At(1, rain: 0.6), last: Tune.Rain)!.Value, "Regnet es weiter, kommt dazwischen das Stück zur Tageszeit");
    }

    [Test]
    public static void NeverTheSameTwice()
    {
        var all = Enum.GetValues<Tune>();
        foreach (int month in new[] { 0, 5 })
        foreach (double rain in new[] { 0, 0.6 })
        foreach (double woods in new[] { 0, 0.7 })
        foreach (double open in new[] { 0.0, 1 })
        for (double hour = 0; hour < 24; hour += 0.25)
        foreach (var last in all)
            Assert.True(Choose(At(hour, month, rain, month == 0 ? 0 : 18), woods, open, last) != last, $"{hour} Uhr, Monat {month}, Regen {rain}: zweimal {last}");
        // Passt nur das letzte, bleibt es still, bis sich die Lage ändert
        Assert.True(Choose(At(2), last: Tune.Night) is null, "Eine Nacht hat ein Stück");
        Assert.True(Choose(At(13), open: 0, last: Tune.Noon) is null, "Unter Tage kommt kein zweites");
        Assert.Equal(Tune.Journey, Choose(At(13), last: Tune.Noon)!.Value, "Wer hinaustritt, hört das andere");
        Assert.Equal(Tune.Noon, Choose(At(13), last: Tune.Journey)!.Value, "und umgekehrt");
    }

    [Test]
    public static void EveryPieceIsHeardSomewhere()
    {
        var heard = new HashSet<Tune>();
        for (int day = 0; day < 108; day += 3)
        for (double hour = 0; hour < 24; hour += 0.5)
        foreach (double woods in new[] { 0, 0.7 })
        {
            var calendar = new GameCalendar(48, 9) { TotalDays = day + hour / 24 };
            if (Choose(Outdoors.At(calendar, 10, 0, 0), woods) is { } tune) heard.Add(tune);
        }
        Assert.True(!heard.Any(Music.IsBelow), "die Stücke für unten erklingen oben nie");
        foreach (var below in new[] { Below.Cave, Below.Halls, Below.Deep }) heard.Add(Music.Choose(At(13), 0, 0, null, below)!.Value);
        Assert.Equal(Enum.GetValues<Tune>().Length, heard.Count, "Stücke übers Jahr: " + string.Join(", ", heard));
    }

    // ---------------- Pausen und Gefahr ----------------

    private const double Frame = 0.1;

    /// <summary>Läuft so viele Sekunden; <paramref name="length"/> ist die Länge der Stücke. Gibt Beginn und Ende jedes Stücks zurück.</summary>
    private static List<(Tune Tune, double From, double To)> Run(Conductor c, double seconds, Func<double, Outdoors> world, double length = 150, Func<double, bool>? danger = null, Func<double, bool>? on = null)
    {
        var played = new List<(Tune, double, double)>();
        double begun = 0;
        for (double t = 0; t < seconds; t += Frame)
        {
            var before = c.Playing;
            c.Step(Frame, on?.Invoke(t) ?? true, danger?.Invoke(t) ?? false, world(t), 0, 1);
            if (before is null && c.Playing is not null) begun = t;
            if (c.Playing is not null && t - begun >= length)
            {
                before = c.Playing;
                c.Ended();
            }
            if (before is { } tune && c.Playing is null) played.Add((tune, begun, t));
        }
        return played;
    }

    [Test]
    public static void SilenceIsTheRule()
    {
        double music = 0, all = 0;
        var pauses = new List<double>();
        for (int seed = 0; seed < 40; seed++)
        {
            const double Hours = 3 * 3600;
            var played = Run(new Conductor(new Random(seed)), Hours, t => At((8 + t / 120) % 24, 3 + (int)(t / 2880)));
            Assert.True(played[0].From is >= 180 and <= 301, $"Welt {seed}: erstes Stück nach {played[0].From:0} s");
            foreach (var (a, b) in played.Zip(played.Skip(1)))
            {
                Assert.True(a.Tune != b.Tune, $"Welt {seed}: zweimal {a.Tune}");
                Assert.True(b.From - a.To >= 299.8, $"Welt {seed}: nur {b.From - a.To:0} s Pause");
                pauses.Add(b.From - a.To);
            }
            music += played.Sum(p => p.To - p.From);
            all += Hours;
        }
        // länger als zwölf Minuten schweigt es nur, wenn gerade nichts anderes passt
        Assert.True(pauses.Min() < 330 && pauses.Count(p => p is > 660 and < 721) > 5 && pauses.Count(p => p < 721) > pauses.Count * 0.6, "Pausen von 5 bis 12 Minuten, gewürfelt");
        Assert.True(music / all is > 0.1 and < 0.33, $"Musik in {music / all:P0} der Zeit");
    }

    [Test]
    public static void DangerDrivesTheMusicAway()
    {
        var noon = At(13);
        Conductor Playing()
        {
            var c = new Conductor(new Random(1));
            c.HurryForTest();
            c.Step(Frame, true, false, noon, 0, 1);
            Assert.True(c is { Playing: Tune.Journey, Part: 1 }, "es spielt");
            return c;
        }
        // tot, getaucht, Gewitter: weich in fünf Sekunden, auch wenn die Gefahr gleich vorbei ist
        foreach (bool attack in new[] { false, true })
        {
            var c = Playing();
            if (attack) c.Threaten();
            double part = 1, took = 0;
            for (; c.Playing is not null; took += Frame)
            {
                c.Step(Frame, true, !attack && took < 1, noon, 0, 1);
                Assert.True(c.Part < part && part - c.Part < 0.05, "gleitet hinunter, ohne Sprung");
                part = c.Part;
            }
            Assert.True(took is >= 4 and <= 6, $"ausgeblendet in {took:0.0} s");
            Assert.True(c.Pause is >= Conductor.ShortestPause and <= Conductor.LongestPause, $"danach eine ganze Pause, {c.Pause:0} s");
        }
        // solange Gefahr ist, beginnt nichts, und danach nicht sofort
        var quiet = new Conductor(new Random(2));
        quiet.HurryForTest();
        for (double t = 0; t < 600; t += Frame) quiet.Step(Frame, true, true, noon, 0, 1);
        Assert.True(quiet.Playing is null, "unter dem Gewitter beginnt kein Stück");
        double calm = 0;
        for (; quiet.Playing is null; calm += Frame) quiet.Step(Frame, true, false, noon, 0, 1);
        Assert.True(calm is >= 29 and <= 31, $"Ruhe vor dem Stück: {calm:0} s");
    }

    [Test]
    public static void OnlyRealAttacksCount()
    {
        foreach (var kind in new[] { EntityKind.Wolf, EntityKind.Bear, EntityKind.Mudwalker, EntityKind.Crawler, EntityKind.Scurrier, EntityKind.Hulk }) Assert.True(Music.Threatens(kind), $"{kind}");
        foreach (var kind in new[] { EntityKind.Pig, EntityKind.Chicken, EntityKind.Sheep, EntityKind.Dolphin, EntityKind.Item, EntityKind.Cart, EntityKind.Boat }) Assert.True(!Music.Threatens(kind), $"{kind}");
        foreach (var beast in new[] { EntityKind.Wolf, EntityKind.Bear }) Assert.True(Music.Threatens(CreatureNoise.Growl(beast)), $"{beast} droht");
        Assert.True(Music.Threatens(Sound.ThornSpit) && Music.Threatens(Sound.HulkQuake) && !Music.Threatens(Sound.Howl) && !Music.Threatens(Sound.CallBear), "Rufe in der Ferne sind kein Angriff");
    }

    [Test]
    public static void ZeroMeansOff()
    {
        var o = At(13);
        Assert.Equal(0, Run(new Conductor(new Random(3)), 4000, _ => o, on: _ => false).Count, "auf null spielt nichts");
        var c = new Conductor(new Random(3));
        c.HurryForTest();
        c.Step(Frame, true, false, o, 0, 1);
        c.Step(Frame, false, false, o, 0, 1);
        Assert.True(c.Playing is null && c.Pause >= Conductor.ShortestPause, "mitten im Stück abgeschaltet: sofort still, danach eine Pause");
        Assert.True(GameOptions.MusicVolume is { Tab: OptionTab.Sound, Default: 1 } && GameOptions.MusicVolume.Steps[0] is { Value: 0, Text: "0 %" } && GameOptions.MusicVolume.Heading == GameOptions.MasterVolume.Heading,
            "eigener Regler bei den anderen, von Haus aus an");
    }

    // ---------------- Lautheit und Dateien ----------------

    [Test]
    public static void MusicStaysInTheBackground()
    {
        Assert.Equal(-32f, Music.Level, "LUFS bei vollen Reglern");
        Assert.True(System.Math.Abs(Music.Db(1) + 12) < 1e-4, "Dateien mit −20 LUFS werden 12 dB leiser gespielt");
        Assert.True(Music.Db(0.5) is < -23 and > -25 && Music.Db(0) == -80 && Music.Db(0.02) > -80, "beim Ausblenden stetig bis zur Stille");
        // Sounds.Level zählt Stereo wie Mono, also 3 niedriger
        Assert.True(Music.Level - 3 < Sounds.Level(Sound.StepStone), "leiser als die eigenen Schritte");
    }

    /// <summary>Jede Datei ist da, passt, ist klein genug und hat eine Quelle, in der gemessene Länge und Lautheit stehen.</summary>
    [Test]
    public static void EveryPieceIsThere()
    {
        Assert.True(File.Exists(Path.Combine(Folder, ".gdignore")), "Godot soll die Dateien nicht einlesen");
        var files = Directory.GetFiles(Folder).Select(p => Path.GetFileName(p)!).Where(f => f != ".gdignore").Order().ToList();
        Assert.Equal(string.Join(", ", Enum.GetValues<Tune>().Select(Music.File).Order()), string.Join(", ", files), "genau die Stücke, nichts anderes");
        long size = files.Sum(f => new FileInfo(Path.Combine(Folder, f)).Length);
        Assert.True(size <= 24L << 20, $"{size / 1048576.0:0.0} MB, höchstens 24");
        string sources = string.Concat(Directory.GetFiles(Path.Combine(Folder, "quellen"), "*.md").Select(File.ReadAllText));
        foreach (string file in files)
        {
            if (SoundFiles.Read(File.ReadAllBytes(Path.Combine(Folder, file))) is not { } info) throw new Exception($"{file}: kein Ogg Vorbis");
            Assert.True(info is { Rate: SoundFiles.Rate, Channels: 2, Seconds: > 90 and < 200 }, $"{file}: {info}");
            var line = Regex.Match(sources, $@"\| {Regex.Escape(file)} \|[^|]+\| eigene Komposition und Berechnung \|[^|]+\| ([\d,]+) \| −([\d,]+) \|");
            Assert.True(line.Success, $"{file}: ohne Eintrag in music/quellen");
            static double Number(Group g) => double.Parse(g.Value, CultureInfo.GetCultureInfo("de-DE"));
            Assert.True(System.Math.Abs(Number(line.Groups[1]) - info.Seconds) < 0.1, $"{file}: andere Länge als im Eintrag, also neu messen");
            Assert.True(System.Math.Abs(-Number(line.Groups[2]) - Music.Raw) < 0.3, $"{file}: Lautheit");
        }
    }

    [Test]
    public static void ThePackageTakesTheMusicAlong()
    {
        string script = File.ReadAllText(Path.Combine(Root, "start.ps1"));
        foreach (string folder in new[] { "sounds", "music" })
            Assert.True(Regex.IsMatch(script, $@"robocopy ""\$root\\{folder}"" ""\$out\\spiel\\{folder}"" \*\.ogg \.gdignore .*/XD quellen"), $"start.ps1 -Exe nimmt {folder} ohne die Quellen mit");
    }
}
