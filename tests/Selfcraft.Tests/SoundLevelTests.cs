using System;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Lautstärken in LUFS und die Klangdateien im Ordner <c>sounds/</c>.</summary>
public static class SoundLevelTests
{
    [Test]
    public static void WhatNobodyHearsDoesNotStart()
    {
        foreach (var s in System.Enum.GetValues<Sound>().Where(s => s != Sound.None))
        {
            double range = Sounds.Info(s).Range;
            Assert.True(Sounds.Reaches(s, 1, 0, 1) && Sounds.Reaches(s, 0.5, 0, range / 2), $"{s}: nah und auf halbem Weg zu hören");
            Assert.True(!Sounds.Reaches(s, 1, 0, range), $"{s}: an der Hörweite ist Schluss");
        }
        Assert.True(Sounds.Reaches(Sound.AnvilHit, 1, 22, 8) && Sounds.Reaches(Sound.DoorClose, 1, 12, 8), "durch eine Wand hört man Amboss und Tür");
        Assert.True(!Sounds.Reaches(Sound.StepGrass, 1, 48, 12), "ein Schritt hinter zwei Lagen Fels bleibt stumm");
    }

    private static IEnumerable<Sound> All => Enum.GetValues<Sound>().Where(s => s != Sound.None);

    private static string Folder
    {
        get
        {
            string root = AppContext.BaseDirectory;
            while (!File.Exists(Path.Combine(root, "Selfcraft.sln"))) root = Path.GetDirectoryName(root) ?? throw new Exception("Selfcraft.sln nicht gefunden");
            return Path.Combine(root, "sounds");
        }
    }

    [Test]
    public static void LoudnessIsMeasuredLikeTheStandard()
    {
        static float[] Sine(double hz, double amplitude, int rate, double seconds) =>
            [.. Enumerable.Range(0, (int)(rate * seconds)).Select(i => (float)(amplitude * System.Math.Sin(2 * System.Math.PI * hz * i / rate)))];
        // BS.1770: ein Sinus von 997 Hz mit vollem Ausschlag auf einem Kanal hat −3,01 LUFS
        foreach (int rate in new[] { 22050, 44100, 48000 })
        {
            double full = Loudness.Of(Sine(997, 1, rate, 1), rate), low = Loudness.Of(Sine(50, 1, rate, 1), rate), high = Loudness.Of(Sine(6000, 1, rate, 1), rate);
            Assert.True(System.Math.Abs(full + 3.01) < 0.1, $"{rate}: 997 Hz {full:0.00} LUFS");
            Assert.True(low < full - 1.5 && high > full + 3, $"{rate}: tiefe Töne zählen weniger ({low:0.0}), hohe mehr ({high:0.0})");
        }
        var mono = Sine(997, 0.1, 44100, 1);
        var stereo = mono.SelectMany(v => new[] { v, v }).ToArray();
        Assert.True(System.Math.Abs(Loudness.Of(mono, 44100) - Loudness.Of(stereo, 44100, 2)) < 0.01, "Stereo zählt wie Mono gleicher Lautheit");
        // nur die lautesten 400 ms zählen, Stille davor und danach nicht
        float[] padded = [.. new float[44100], .. mono, .. new float[44100]];
        Assert.True(System.Math.Abs(Loudness.Of(mono, 44100) - Loudness.Of(padded, 44100)) < 0.05, "Stille ringsum ändert nichts");
        Assert.Equal(Loudness.Silence, Loudness.Of(new float[1000], 44100), "Stille");
        var (whole, windows) = Loudness.Course(padded, 44100);
        Assert.True(whole < Loudness.Of(mono, 44100) - 4 && windows.Length == 27 && windows[0] == Loudness.Silence, "Verlauf");
    }

    [Test]
    public static void EverySoundHasOneLevel()
    {
        foreach (var s in All) Assert.Equal(1, Sounds.LevelEntries(s), $"{s}: Einträge in der Lautstärke-Tabelle");
        foreach (var s in All) Assert.True(Sounds.Level(s) is >= -40 and <= -13 && Sounds.Near(s) is >= 4 and <= 30 && Sounds.Near(s) < Sounds.Info(s).Range, $"{s}: {Sounds.Level(s)} LUFS, nah bis {Sounds.Near(s)}");
        Assert.True(Sounds.Carry(Sound.AnvilHit, 2) > 0.95 && Sounds.Carry(Sound.AnvilHit, 14) is > 0.3 and < 0.4 && Sounds.Carry(Sound.AnvilHit, 60) == 0, "mit der Entfernung leiser");
    }

    [Test]
    public static void SoundsVaryALittleAndNeverGetLouder()
    {
        foreach (var s in All) Assert.True(Sounds.Spread(s) is { Pitch: >= 0 and <= 0.1f, Quieter: >= 0 and <= 4 }, $"{s} schwankt zu sehr");
        foreach (var g in Enum.GetValues<SoundGround>())
        {
            if (g is SoundGround.None or SoundGround.Water) continue;
            Assert.Equal((0.08f, 3f), Sounds.Spread(Sounds.Step(g)), $"Schritt auf {g}");
            Assert.Equal((0.08f, 2f), Sounds.Spread(Sounds.Dig(g)), $"Graben in {g}");
            Assert.Equal((0.08f, 2f), Sounds.Spread(Sounds.Place(g)), $"Setzen von {g}");
        }
        foreach (var s in All.Where(s => Sounds.GroupOf(s) == SoundGroup.Handling)) Assert.Equal(0.01f, Sounds.Spread(s).Pitch, $"Bedienung {s}");
        // wer schon eine eigene Stimmlage hat, bekommt keine zweite
        foreach (var kind in Enum.GetValues<EntityKind>().Where(k => Sounds.Call(k) != Sound.None)) Assert.Equal((0.02f, 0f), Sounds.Spread(Sounds.Call(kind)), $"Ruf {kind}");

        var (walk, right, clear) = Sounds.Footfall(false, false, false);
        var (run, left, _) = Sounds.Footfall(false, true, true);
        var (sneak, _, dull) = Sounds.Footfall(true, false, false);
        Assert.True(walk == 1 && clear == 0 && System.Math.Abs(Loudness.ToDb(run) - 2) < 0.1, "im Lauf 2 dB kräftiger");
        Assert.True(sneak < 0.5f && dull == 6, "geschlichen leise und dumpf");
        Assert.True(left < right && right - left < 0.05f, "links etwas tiefer als rechts");
        Assert.True(PlayerBody.SprintSpeed / Sounds.RunStride > PlayerBody.WalkSpeed / Sounds.Stride, "im Lauf kommen die Schritte trotzdem schneller");
    }

    /// <summary>Echte Tiere werden nicht verbogen: Schon was die Tabellen verlangen, liegt für jede Art und jedes Alter in den Grenzen.</summary>
    [Test]
    public static void RealAnimalsKeepTheirNaturalVoice()
    {
        static bool Fits(float pitch) => pitch is >= 0.85f and <= 1.18f;
        foreach (var kind in Enum.GetValues<EntityKind>())
            for (byte variant = 0; variant < 8; variant++)
            {
                foreach (var (sound, pitch) in new[] { (Sounds.Call(kind), Sounds.CallPitch(kind, variant)), CreatureNoise.Cry(kind, variant), CreatureNoise.Dying(kind, variant), CreatureNoise.Strike(kind) })
                    if (Sounds.IsAnimal(sound)) Assert.True(Fits(pitch), $"{kind} {variant}: {sound} mit {pitch:0.00}");
                if (CreatureNoise.Step(kind, variant) is { Sound: not Sound.None } step && kind != EntityKind.Hulk) Assert.True(Fits(step.Pitch), $"{kind} {variant}: {step.Sound} mit {step.Pitch:0.00}");
            }
        Assert.True(Sounds.Natural(Sound.CallSheep, 1.5f) == 1.18f && Sounds.Natural(Sound.CallSheep, 0.5f) == 0.85f && Sounds.Natural(Sound.CallSheep, 1.1f) == 1.1f, "begrenzt");
        foreach (var s in new[] { Sound.CallMud, Sound.CallHulk, Sound.MonsterStrike, Sound.MonsterDie, Sound.HeavyStep }) Assert.Equal((0.6f, 1.5f), (Sounds.Natural(s, 0.3f), Sounds.Natural(s, 2)), $"{s} ist erfunden");
        foreach (var s in new[] { Sound.PlaceWood, Sound.DoorClose, Sound.LoopSaw, Sound.FishJump, Sound.Thunder }) Assert.Equal((0.8f, 1.25f), (Sounds.Natural(s, 0.3f), Sounds.Natural(s, 2)), $"{s} ist ein Ding");
        foreach (var s in All.Where(s => Sounds.GroupOf(s) == SoundGroup.Handling)) Assert.Equal(0.7f, Sounds.Natural(s, 0.7f), $"{s} gehört zur Bedienung");
        foreach (var kind in Enum.GetValues<EntityKind>())
            if (CreatureNoise.Dying(kind, 0) is { Sound: Sound.MonsterDie } end) Assert.Equal(end.Pitch, Sounds.Natural(end.Sound, end.Pitch), $"{kind}: eigene Stimme bleibt");
    }

    /// <summary>Bedienung unter Schritten unter Handwerk unter Gefahr unter Schüssen, und was dauernd läuft, übertönt die eigenen Schritte nicht.</summary>
    [Test]
    public static void TheLoudnessHasAnOrder()
    {
        float step = Sounds.Level(Sound.StepStone);
        foreach (var s in All.Where(s => Sounds.GroupOf(s) == SoundGroup.Handling)) Assert.True(Sounds.Level(s) < step, $"{s} leiser als ein Schritt");
        foreach (var g in Enum.GetValues<SoundGround>().Where(g => g is not (SoundGround.None or SoundGround.Water)))
        {
            Assert.True(Sounds.Level(Sounds.Dig(g)) > Sounds.Level(Sounds.Step(g)) - 2 && Sounds.Level(Sounds.Dig(g)) == Sounds.Level(Sounds.Place(g)), $"{g}: Graben und Setzen");
            if (g != SoundGround.Cloth) Assert.True(Sounds.Level(Sounds.Break(g)) > Sounds.Level(Sounds.Dig(g)), $"{g}: der Bruch ist lauter als das Graben");
        }
        float craft = Sounds.Level(Sound.Chisel), anvil = Sounds.Level(Sound.AnvilHit), shot = Sounds.Level(Sound.GunShot);
        Assert.True(step < craft && craft < anvil && anvil < shot, "Schritt, Handwerk, Amboss, Schuss");
        foreach (var s in new[] { Sound.CallBear, Sound.CallMud, Sound.CallCrawler, Sound.CallSpitter, Sound.CallScurrier, Sound.CallHulk, Sound.Hit, Sound.PlayerHurt })
            Assert.True(Sounds.Level(s) > craft && Sounds.Level(s) <= anvil, $"{s}: Gefahr ist lauter als Handwerk");
        foreach (var s in new[] { Sound.CallChicken, Sound.CallPig, Sound.CallSheep, Sound.CallCattle, Sound.CallDeer })
            Assert.True(Sounds.Level(s) > step && Sounds.Level(s) < Sounds.Level(Sound.CallBear), $"{s}: ein Tier");
        // Landschaft im Dauerlauf: selbst bei voller Stärke höchstens so laut wie ein Schritt auf Metall
        foreach (var s in All.Where(s => Sounds.Info(s).Loop && Sounds.GroupOf(s) is SoundGroup.Nature or SoundGroup.Weather))
            Assert.True(Sounds.Level(s) <= Sounds.Level(Sound.StepMetal), $"{s}: {Sounds.Level(s)} LUFS im Dauerlauf");
        foreach (var s in All.Where(s => Sounds.Info(s).Loop && s != Sound.LoopValve)) Assert.True(Sounds.Level(s) <= -28, $"{s}: {Sounds.Level(s)} LUFS im Dauerlauf");
        Assert.True(Sounds.Level(Sound.Thunder) > Sounds.Level(Sound.LoopRain) + 12, "der Donner steht weit über dem Regen");
    }

    /// <summary>Graben und Setzen haben eigene Klänge; solange keine Datei da ist, steht der Schritt auf demselben Stoff dafür ein.</summary>
    [Test]
    public static void DiggingAndPlacingStandOnTheirGround()
    {
        foreach (var g in Enum.GetValues<SoundGround>().Where(g => g is not (SoundGround.None or SoundGround.Water)))
        {
            var (dig, place, step) = (Sounds.Dig(g), Sounds.Place(g), Sounds.Step(g == SoundGround.Grass ? SoundGround.Dirt : g));
            Assert.Equal(dig.ToString()["Dig".Length..], place.ToString()["Place".Length..], $"{g}: gleiche Reihenfolge");
            Assert.Equal(step, Sounds.StandIn(dig).Sound, $"{g}: Ersatz beim Graben");
            Assert.Equal(step, Sounds.StandIn(place).Sound, $"{g}: Ersatz beim Setzen");
            Assert.True(Sounds.StandIn(place).Pitch < Sounds.StandIn(dig).Pitch, $"{g}: gesetzt klingt tiefer");
            Assert.True(Synth.Render(dig, 1).SequenceEqual(Synth.Render(step, 1)), $"{g}: gerechnet wie der Schritt");
        }
        Assert.Equal((Sound.None, Sound.None), (Sounds.Dig(SoundGround.None), Sounds.Place(SoundGround.None)), "Luft");
        Assert.Equal((Sound.Howl, 1f), Sounds.StandIn(Sound.Howl), "alles andere steht für sich selbst");
    }

    [Test]
    public static void FileNamesTellTheSound()
    {
        Assert.Equal((Sound.StepStone, 3), SoundFiles.Parse("StepStone_3.ogg")!.Value, "Name und Nummer");
        foreach (string wrong in new[] { "StepStone.ogg", "StepStone_.ogg", "StepStone_-1.ogg", "stepstone_0.ogg", "5_0.ogg", "None_0.ogg", "Nonsens_0.ogg", "StepStone_0.wav", "_0.ogg" })
            Assert.True(SoundFiles.Parse(wrong) is null, wrong);
        foreach (var s in All) Assert.Equal((s, 0), SoundFiles.Parse(SoundFiles.Name(s, 0))!.Value, "hin und zurück");
        var strange = new List<string>();
        var sorted = SoundFiles.Sort(["Howl_10.ogg", "Howl_2.ogg", "Howl_0.ogg", "Huhu_0.ogg"], strange);
        Assert.True(sorted[Sound.Howl].SequenceEqual(["Howl_0.ogg", "Howl_2.ogg", "Howl_10.ogg"]) && strange is ["Huhu_0.ogg"], "nach Nummern, Fremdes extra");
        // zwischen leicht und stark bleibt die Lautheit gleich
        for (float k = 0; k <= 1; k += 0.05f)
            Assert.True(SoundFiles.Blend(k) is var (a, b) && System.Math.Abs(a * a + b * b - 1) < 1e-4, "gleich laut");
        Assert.True(SoundFiles.Blend(0).Strong == 0 && SoundFiles.Blend(1).Light < 1e-4, "an den Enden nur eine Aufnahme");
    }

    /// <summary>Jede Datei passt: Name, Nummern ohne Lücke, 44.100 Hz, Spuren, Länge, Größe zusammen, Quelle genannt.</summary>
    [Test]
    public static void OneBangDoesNotQuietTheRain()
    {
        const int rate = 44100;
        var rng = new System.Random(3);
        var rain = new float[rate * 10];
        for (int i = 0; i < rain.Length; i++) rain[i] = (float)(rng.NextDouble() - 0.5) * 0.1f;
        double plain = Loudness.Lasting(rain, rate);
        Assert.True(System.Math.Abs(plain - Loudness.Of(rain, rate)) < 0.5, "gleichmäßiges Rauschen: beides gleich");
        for (int i = rate * 5; i < rate * 5 + rate / 5; i++) rain[i] *= 8; // ein Zweig fällt
        Assert.True(System.Math.Abs(Loudness.Lasting(rain, rate) - plain) < 0.3 && Loudness.Of(rain, rate) > plain + 10, "ein Schlag ändert am Dauerklang nichts");
        var meter = new Loudness.Meter(rate, 1);
        for (int i = 0; i < rain.Length; i += 4096) meter.Add(rain.AsSpan(i, System.Math.Min(4096, rain.Length - i)));
        Assert.True(System.Math.Abs(meter.Lasting - Loudness.Lasting(rain, rate)) < 1e-9, "stückweise dasselbe");
    }

    [Test]
    public static void MachinesRunWithTheirShaft()
    {
        Assert.Equal(1f, Sounds.TurnPitch(Sound.LoopSaw, PowerNet.SteamSpin), "an der Dampfmaschine genau im Takt");
        Assert.True(Sounds.TurnPitch(Sound.LoopWheel, 1.32f) is > 1.19f and < 1.21f, "20 % schneller, 20 % rascher");
        Assert.True(Sounds.TurnPitch(Sound.LoopGears, 0.5f) == 0.8f && Sounds.TurnPitch(Sound.LoopCreak, 9) == 1.25f, "nie so weit, dass es nach etwas anderem klingt");
        Assert.True(Sounds.TurnPitch(Sound.LoopFire, 3) == 1 && Sounds.TurnsAt(Sound.LoopFire) == 0, "ein Feuer dreht sich nicht");
        foreach (var id in new[] { BlockIds.Sawmill, BlockIds.Pump, BlockIds.SteamEngineLit, BlockIds.Distributor })
            Assert.True(Sounds.TurnsAt(Sounds.Machine(id)) > 0, $"{Sounds.Machine(id)} hängt an der Welle");
    }

    [Test]
    public static void EveryFileFits()
    {
        Assert.True(File.Exists(Path.Combine(Folder, ".gdignore")), "Godot soll die Dateien nicht einlesen");
        var paths = Directory.GetFiles(Folder).Where(p => Path.GetFileName(p) != ".gdignore").ToList();
        var strange = new List<string>();
        var files = SoundFiles.Sort(paths.Select(p => Path.GetFileName(p)!), strange);
        var wrong = strange.Select(f => $"{f}: kein Klang heißt so").ToList();
        foreach (var (sound, list) in files)
        {
            if (list[^1] != SoundFiles.Name(sound, list.Length - 1)) wrong.Add($"{sound}: Lücke in den Nummern");
            bool loop = Sounds.Info(sound).Loop;
            if (SoundFiles.ByStrength(sound) && list.Length > 2) wrong.Add($"{sound}: nur leicht und stark");
            foreach (string file in list)
            {
                if (SoundFiles.Read(File.ReadAllBytes(Path.Combine(Folder, file))) is not { } info) { wrong.Add($"{file}: kein Ogg Vorbis"); continue; }
                if (info.Rate != SoundFiles.Rate) wrong.Add($"{file}: {info.Rate} Hz");
                if (info.Channels != 1 && !(info.Channels == 2 && SoundFiles.MayBeStereo(sound))) wrong.Add($"{file}: {info.Channels} Spuren");
                if (loop ? info.Seconds is < 1.5 or > 61 : info.Seconds is < 0.02 or > 20) wrong.Add($"{file}: {info.Seconds:0.00} s lang");
            }
        }
        Assert.True(wrong.Count == 0, $"{wrong.Count} Fehler: " + string.Join("; ", wrong.Take(20)));
        long size = paths.Sum(p => new FileInfo(p).Length);
        Assert.True(size <= 40L << 20, $"{size / 1048576.0:0.0} MB, höchstens 40");
        string sources = Path.Combine(Folder, "quellen");
        string named = Directory.Exists(sources) ? string.Concat(Directory.GetFiles(sources, "*.md").Select(File.ReadAllText)) : "";
        var silent = files.Keys.Where(s => !System.Text.RegularExpressions.Regex.IsMatch(named, $@"\b{s}(_\d+)?\b")).ToList();
        Assert.True(silent.Count == 0, "ohne Eintrag in sounds/quellen: " + string.Join(", ", silent));
    }

    // ---------------- Jeder Klang wird gespielt ----------------

    /// <summary>Klänge, die niemand aufruft, und warum das so sein darf. Wer einen verdrahtet, streicht ihn hier; der Test meldet es.</summary>
    private static readonly (string Why, Sound[] Sounds)[] Unplayed = [];

    /// <summary>
    /// Ein Klang ohne Aufrufer ist eine Datei, die nie jemand hört. Gezählt wird, wo <c>Sound.X</c> im Spiel und im Kern steht; was einen Klang nur
    /// beschreibt, zählt nicht: Berechnung, Tabelle, Probelauf und alles, was mit <c>(Sound s</c> anfängt (Reichweite, Gruppe, Ersatz).
    /// Auch jede Auswahl in <see cref="Sounds"/> (Schritt, Bruch, Schlag …) muss selbst gerufen werden.
    /// </summary>
    [Test]
    public static void EverySoundIsPlayedSomewhere()
    {
        string root = Path.GetDirectoryName(Folder)!;
        var code = new List<string>();
        int files = 0;
        foreach (string part in new[] { "src", "game" })
            foreach (string file in Directory.EnumerateFiles(Path.Combine(root, part), "*.cs", SearchOption.AllDirectories))
            {
                string name = Path.GetFileName(file), folder = file[root.Length..];
                if (name.StartsWith("Synth") || name.StartsWith("Probe") || name == "Sounds.Level.cs" || folder.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")) continue;
                files++;
                string text = File.ReadAllText(file);
                if (text.Contains("Sound") || text.Contains("CreatureNoise")) code.Add(Playing(text.ReplaceLineEndings("\n")));
            }
        Assert.True(files > 300, $"nur {files} Dateien gefunden");
        var named = code.SelectMany(c => System.Text.RegularExpressions.Regex.Matches(c, @"\bSound\.(\w+)").Select(m => m.Groups[1].Value)).ToHashSet();
        // Setzen rechnet seinen Klang aus dem Graben aus (Sounds.Place)
        foreach (var g in Enum.GetValues<SoundGround>()) named.Add(Sounds.Place(g).ToString());
        var silent = All.Where(s => !named.Contains(s.ToString())).ToHashSet();
        var excused = Unplayed.SelectMany(u => u.Sounds).ToHashSet();
        Assert.True(silent.IsSubsetOf(excused), "Kein Aufrufer in src/ oder game/: " + string.Join(", ", silent.Except(excused)));
        Assert.True(excused.IsSubsetOf(silent), "Wird jetzt gespielt, aus der Ausnahmeliste streichen: " + string.Join(", ", excused.Except(silent)));

        // und die Auswahl selbst: Sounds.Swung nützt nichts, wenn niemand Sounds.Swung ruft
        string all = string.Concat(code);
        var idle = typeof(Sounds).GetMethods().Where(m => m.IsStatic && m.ReturnType.ToString().Contains(typeof(Sound).FullName!) && m.GetParameters() is [var first, ..] && first.ParameterType != typeof(Sound))
            .Select(m => m.Name).Distinct().Where(n => System.Text.RegularExpressions.Regex.Count(all, $@"\b{n}\(") < 2).ToList();
        idle.AddRange(typeof(CreatureNoise).GetMethods().Where(m => m.IsStatic && m.ReturnType.ToString().Contains(typeof(Sound).FullName!))
            .Select(m => $"{nameof(CreatureNoise)}.{m.Name}").Distinct().Where(n => !all.Contains(n + "(")));
        Assert.True(idle.Count == 0, "Diese Auswahl ruft niemand: " + string.Join(", ", idle));
    }

    /// <summary>Der Quelltext ohne die Liste der Klänge und ohne alles, was einen Klang nur beschreibt.</summary>
    private static string Playing(string code)
    {
        var kept = new System.Text.StringBuilder();
        bool skip = false;
        foreach (string line in code.Split('\n'))
        {
            if (!skip && (line.StartsWith("public enum Sound ") || line.Contains("Sound ") && System.Text.RegularExpressions.Regex.IsMatch(line, @"^    (public|private|internal) static .*\w\((this )?Sound \w+[,)]"))) skip = true;
            if (!skip) kept.Append(line.TrimStart().StartsWith("//") ? "" : line).Append('\n');
            // zu Ende: einzeiliger Ausdruck oder die schließende Klammer in der Spalte der Deklaration
            else if (line is "}" or "    }" or "    };" || line.StartsWith("    ") && !line.StartsWith("     ") && line.EndsWith(';')) skip = false;
        }
        return kept.ToString();
    }
}
