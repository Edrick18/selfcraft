using Selfcraft.Core.Audio;
using Selfcraft.Core.Math;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Stimmen der Landschaft: wann und wo Vögel, Grillen, Eule, Wind, Bach, Brandung und Regen klingen, dazu Messwerte ihrer Klänge.</summary>
public static class NatureNoiseTests
{
    private sealed class Land : Dictionary<(int, int, int), ushort>, IBlockAccess
    {
        public Func<int, int, int, ushort>? Ground;
        public int Asked;
        public ushort GetBlock(int x, int y, int z)
        {
            Asked++;
            return TryGetValue((x, y, z), out var id) ? id : Ground?.Invoke(x, y, z) ?? BlockIds.Air;
        }
        public bool IsLoaded(int x, int y, int z) => true;
    }

    /// <summary>Ein Tag im <paramref name="month"/>. Monat (1 bis 12) um <paramref name="hour"/> Uhr.</summary>
    private static Outdoors Day(int month, double hour, double temperature = 15, double rain = 0, double wind = 0.7)
    {
        var calendar = new GameCalendar(48, 9);
        calendar.TotalDays = (month - 1) * 9 + 4 + hour / 24;
        return Outdoors.At(calendar, temperature, rain, wind);
    }

    [Test]
    public static void NewSoundsStayBehindTheOldOnes()
    {
        Assert.Equal(172, (int)Sound.LoopRail, "alte Zahlen bleiben: Sie gehen übers Netz");
        Assert.True((int)Sound.BirdFinch > (int)Sound.LoopRail, "neue hinten");
    }

    [Test]
    public static void BirdsSingMostAtDawn()
    {
        double dawn = Enumerable.Range(0, 30).Max(i => NatureNoise.Birds(Day(5, 4 + i * 0.1)));
        double noon = NatureNoise.Birds(Day(5, 12)), evening = Enumerable.Range(0, 40).Max(i => NatureNoise.Birds(Day(5, 16 + i * 0.1)));
        Assert.True(dawn > 0.9, $"im Morgengrauen singt alles ({dawn:0.00})");
        Assert.True(evening > noon * 1.3 && evening < dawn * 0.75, $"abends wieder mehr als mittags ({noon:0.00}), weniger als morgens ({evening:0.00})");
        double PerMinute(double busy) => 60 * busy / NatureNoise.BusySeconds;
        Assert.True(PerMinute(dawn) is > 30 and < 60, $"morgens dicht ({PerMinute(dawn):0} Rufe je Minute)");
        Assert.True(PerMinute(noon) is > 3 and < 10, $"mittags einzelne ({PerMinute(noon):0.0} Rufe je Minute)");
        Assert.Equal(0.0, NatureNoise.Birds(Day(5, 0)), "Mitternacht");
        Assert.True(NatureNoise.Birds(Day(5, 8, rain: 0.6)) < NatureNoise.Birds(Day(5, 8)) * 0.1, "bei Regen kaum");
        double winter = NatureNoise.Birds(Day(1, 12, -2));
        Assert.True(winter > 0 && winter < noon * 0.25, $"im Winter kaum ({winter:0.000})");
        Assert.True(NatureNoise.Birds(Day(1, 12, -20)) < winter * 0.5, "bei strengem Frost noch weniger");
    }

    [Test]
    public static void EveryBirdHasItsPlaceAndTime()
    {
        HashSet<Sound> Flock(Outdoors o, bool woods, bool meadow) =>
            [.. Enumerable.Range(0, 400).Select(i => NatureNoise.Bird(o, woods, meadow, i / 400.0)).Where(s => s != Sound.None)];

        var spring = Flock(Day(5, 6), true, true);
        Assert.True(spring.SetEquals([Sound.BirdFinch, Sound.BirdTit, Sound.BirdThrush, Sound.BirdDove, Sound.BirdCuckoo, Sound.BirdCrow]), "Frühling im Wald: " + string.Join(", ", spring));
        Assert.True(!Flock(Day(7, 6), true, true).Contains(Sound.BirdCuckoo), "der Kuckuck ruft nur im Frühling");
        Assert.True(Flock(Day(1, 12, 0), true, true).SetEquals([Sound.BirdTit, Sound.BirdCrow]), "im Winter Meise und Krähe");
        Assert.True(Flock(Day(6, 10), false, true).Contains(Sound.BirdLark), "über der offenen Wiese die Lerche");
        Assert.True(!Flock(Day(6, 10), true, true).Contains(Sound.BirdLark), "im Wald keine Lerche");
        Assert.Equal(0, Flock(Day(6, 10), false, false).Count, "ohne Baum und Wiese ist es still");
        Assert.True(!Flock(Day(6, 10, 35), true, true).Contains(Sound.BirdTit), "in den Tropen keine Meise");
    }

    [Test]
    public static void NightBelongsToCricketsAndOwl()
    {
        Assert.True(NatureNoise.Crickets(Day(7, 23.5, 18)) > 0.9, "warme Sommernacht");
        Assert.Equal(0.0, NatureNoise.Crickets(Day(7, 13, 25)), "am Tag");
        Assert.Equal(0.0, NatureNoise.Crickets(Day(7, 23.5, 6)), "kalte Nacht");
        Assert.Equal(0.0, NatureNoise.Crickets(Day(7, 23.5, 18, rain: 0.5)), "Regen");
        Assert.Equal(0.0, NatureNoise.Crickets(Day(1, 23.5, 12)), "Winter");
        Assert.True(NatureNoise.Owls(Day(1, 0, -3)) > 0.9 && NatureNoise.Owls(Day(7, 13)) == 0 && NatureNoise.Owls(Day(7, 0, rain: 0.6)) == 0, "Eule: nachts, nicht im Regen");
        Assert.True(NatureNoise.Grasshoppers(Day(7, 13, 25)) > 0.9 && NatureNoise.Grasshoppers(Day(7, 0, 25)) == 0 && NatureNoise.Grasshoppers(Day(7, 13, 10)) == 0, "Heuschrecken: am warmen Tag");
    }

    [Test]
    public static void WindRustlesInTheTrees()
    {
        var (leaves, none) = NatureNoise.Rustle(0.6, 0, Day(6, 12, wind: 1.2));
        var (_, sough) = NatureNoise.Rustle(0.6, 1, Day(6, 12, wind: 1.2));
        Assert.True(leaves > 0.4 && none == 0 && sough > 0.4, "Laub raschelt, Nadeln sausen");
        Assert.Equal(0.0, NatureNoise.Rustle(0.6, 0, Day(6, 12, wind: 0.05)).Foliage, "bei Flaute still");
        Assert.Equal(0.0, NatureNoise.Rustle(0, 0, Day(6, 12, wind: 1.5)).Foliage, "ohne Bäume nichts");
    }

    [Test]
    public static void CrownsAndMeadowsAreFound()
    {
        var w = new Land { Ground = (_, y, _) => y <= 0 ? BlockIds.Grass : BlockIds.Air };
        for (int y = 1; y < 9; y++) w[(10, y, 0)] = BlockIds.PineLog;
        w[(10, 9, 0)] = BlockIds.PineLeaves;
        w[(20, 1, 0)] = BlockIds.Log;
        w[(20, 2, 0)] = BlockIds.Leaves;
        w[(5, 1, 5)] = BlockIds.TallGrass;
        w[(6, 1, 5)] = BlockIds.SnowLayer;
        var here = new BlockPos(0, 1, 0);
        Assert.True(NatureNoise.Crown(w, here, 10, 0) is { Needles: true } pine && pine.At.Y == 9, "Kiefer: oben, Nadeln");
        Assert.True(NatureNoise.Crown(w, here, 20, 0) is { Needles: false }, "Eiche: Laub");
        Assert.True(NatureNoise.Crown(w, here, 3, 0) is null, "Wiese ist keine Krone");
        Assert.True(NatureNoise.Meadow(w, here, 5, 5) is { } grass && System.Math.Abs(grass.Y - 1.2) < 0.01, "hohes Gras auf der Wiese");
        Assert.True(NatureNoise.Meadow(w, here, 6, 5) is null, "unter Schnee zirpt nichts");
        Assert.True(NatureNoise.Meadow(w, here, 10, 0) is null, "unter dem Baum auch nicht");
        w.Asked = 0;
        NatureNoise.Crown(w, here, 3, 0);
        Assert.True(w.Asked <= 35, $"höchstens 35 Blöcke je Säule gefragt ({w.Asked})");
    }

    [Test]
    public static void SurfOnlyAtTheSea()
    {
        const int sea = WorldConstants.SeaLevel;
        var coast = new Land { Ground = (x, y, _) => x > 8 ? y <= sea ? BlockIds.Water : BlockIds.Air : y <= sea + 1 ? BlockIds.Sand : BlockIds.Air };
        var (open, at) = NatureNoise.Shores(coast, new BlockPos(0, sea + 2, 0));
        Assert.True(open is > 0.3 and < 0.5 && at.Count == 2 && at.All(p => p.X is > 8 and < 16) && (at[0] - at[1]).Length >= 20, $"Strand: {open:0.00} offen, {string.Join(" ", at)}");
        Assert.True(NatureNoise.Surf(open, 1.2) > 0.5 && NatureNoise.Surf(open, 1.4) > NatureNoise.Surf(open, 0.1) * 1.5, "der Wind macht die Wellen");
        var walked = NatureNoise.Shores(coast, new BlockPos(2, sea + 2, 1)).At;
        Assert.True(walked.Contains(at[0]), "die Brandung bleibt stehen, wenn man geht");
        coast.Asked = 0;
        NatureNoise.Shores(coast, new BlockPos(0, sea + 2, 0));
        Assert.True(coast.Asked < 700, $"wenig gefragt ({coast.Asked})");

        var meadow = new Land { Ground = (x, y, _) => x > 8 ? y <= sea ? BlockIds.Eelgrass : BlockIds.Air : y <= sea + 1 ? BlockIds.Sand : BlockIds.Air };
        Assert.Equal(open, NatureNoise.Shores(meadow, new BlockPos(0, sea + 2, 0)).Open, "über Seegras brandet es genauso");

        var pond = new Land { Ground = (x, y, z) => y <= sea ? x * x + z * z < 80 ? BlockIds.Water : BlockIds.Sand : BlockIds.Air };
        Assert.Equal(0.0, NatureNoise.Surf(NatureNoise.Shores(pond, new BlockPos(12, sea + 1, 0)).Open, 1.5), "ein Teich hat keine Brandung");
        var land = new Land { Ground = (_, y, _) => y <= sea + 5 ? BlockIds.Grass : BlockIds.Air };
        Assert.Equal(0, NatureNoise.Shores(land, new BlockPos(0, sea + 6, 0)).At.Count, "im Binnenland still");
    }

    [Test]
    public static void WaterSoundsAsItFlows()
    {
        var here = new BlockPos(0, 0, 0);
        Sound Of(Land w) => NatureNoise.Streams(w, here).OrderByDescending(s => s.Cells).Select(s => s.Sound).FirstOrDefault();
        ushort fast = Streams.Make(1, 0, true), calm = Streams.Make(1, 0, false);
        Assert.Equal(Sound.LoopRapids, Of(new Land { Ground = (x, y, z) => y == -1 && z is >= 0 and < 4 ? fast : BlockIds.Air }), "Schnelle");
        Assert.Equal(Sound.LoopStream, Of(new Land { Ground = (x, y, z) => y == -1 && z is >= 0 and < 4 ? calm : BlockIds.Air }), "ruhiger Fluss");
        ushort grown = Waterlife.In(BlockIds.WaterMoss, fast)!.Value;
        Assert.Equal(Sound.LoopRapids, Of(new Land { Ground = (x, y, z) => y == -1 && z is >= 0 and < 4 ? grown : BlockIds.Air }), "auch durch Quellmoos rauscht der Bach");
        var fall = new Land();
        for (int y = -4; y < 4; y++) fall[(2, y, 2)] = BlockIds.WaterFlow1;
        Assert.Equal(Sound.LoopFall, Of(fall), "Wasserfall");
        Assert.True(NatureNoise.Streams(fall, here).Count() <= 3, "ein Wasserfall ist nicht viele");
        var deep = new Land { Ground = (_, y, _) => y < 0 ? fast : BlockIds.Air };
        Assert.True(NatureNoise.Streams(deep, here).All(s => s.At.Y > -7), "Fluss rauscht nur an seiner Fläche");
    }

    [Test]
    public static void WindSoundsAsItBlows()
    {
        double Db(double strength, double height = 0) => Sounds.Level(Sound.LoopWind) + Loudness.ToDb(NatureNoise.WindLoud(strength, height));
        Assert.Equal(0f, NatureNoise.WindLoud(Winds.Calm, 1), "bei Flaute still, auch auf dem Gipfel");
        Assert.True(Db(0.6) is > -55 and < -49 && Db(1) is > -51 and < -46 && Db(Winds.Most) is > -41 and < -37, $"Hauch {Db(0.6):0}, Segelwind {Db(1):0}, Sturm {Db(Winds.Most):0} LUFS");
        Assert.True(Db(1.4, 1) > Db(1.4) + 3 && Db(Winds.Most, 1) <= Sounds.Level(Sound.LoopWind), "oben kräftiger, nie über die Tabelle hinaus");
        // Regen, Wind und Laub zusammen bleiben unter dem Deckel
        double power = new[] { Sound.LoopRain, Sound.LoopWind, Sound.LoopFoliage, Sound.LoopNeedles, Sound.LoopCanopy }.Sum(s => System.Math.Pow(10, Sounds.Level(s) / 10));
        double together = 10 * System.Math.Log10(power * Sounds.Restrain(power) * Sounds.Restrain(power));
        Assert.True(System.Math.Abs(together - Sounds.MostRush) < 0.01 && Sounds.Restrain(System.Math.Pow(10, -3.7)) == 1, $"alles zusammen {together:0.0} LUFS, ein Landregen bleibt, wie er ist");
        Assert.True(Sounds.Restrain(System.Math.Pow(10, -2), Sounds.MostHum) is > 0.49f and < 0.51f, "eine Halle mit −20 LUFS wird auf −26 gestellt");
    }

    /// <summary>
    /// Der Nutzer fand Wind und Regen viel zu laut. Hier steht die Grenze: Wer Tabelle, Kurven oder Deckel ändert, darf sie nicht unbemerkt heben.
    /// Dass die Dateien dazu passen, prüft der Probelauf <c>SoundScenes</c> am Ausgang.
    /// </summary>
    [Test]
    public static void WeatherStaysInTheBackground()
    {
        static double Power(Sound s, double gain) => System.Math.Pow(10, (Sounds.Level(s) + Loudness.ToDb(gain)) / 10);
        static double Outside(float rain, double wind, double height)
        {
            double power = Power(Sound.LoopRain, NatureNoise.RainLoud(rain)) + Power(Sound.LoopWind, NatureNoise.WindLoud(wind, height));
            return 10 * System.Math.Log10(power) + Loudness.ToDb(Sounds.Restrain(power));
        }
        double step = Sounds.Level(Sound.StepStone), meadow = Outside(0.7f, 1.2, 0.1), storm = Outside(1, Winds.Most, 1);
        Assert.True(meadow <= -37, $"Wiese im Regen {meadow:0.0} LUFS, höchstens -37");
        Assert.True(storm <= -35.9 && storm <= step - 4, $"Sturm auf dem Berg {storm:0.0} LUFS ohne Donner, höchstens -36 und deutlich unter dem eigenen Schritt ({step:0})");
        foreach (var s in new[] { Sound.LoopRain, Sound.LoopWind, Sound.LoopRoof, Sound.LoopCanopy, Sound.LoopFoliage, Sound.LoopNeedles, Sound.LoopPane, Sound.LoopRumble })
            Assert.True(Sounds.Level(s) <= step - 5, $"{s}: {Sounds.Level(s)} LUFS, mindestens 5 dB unter dem eigenen Schritt");
        double house = 10 * System.Math.Log10(Power(Sound.LoopRoof, 1) + 2 * Power(Sound.LoopPane, 1));
        Assert.True(house <= -33.4, $"unter Dach und an zwei Scheiben beim stärksten Guss {house:0.00} LUFS, höchstens -33,4");
        Assert.True(Sounds.Level(Sound.Thunder) <= -17 && Sounds.Level(Sound.ThunderFar) <= -22, "auch der Donner hat seine Grenze");
    }

    [Test]
    public static void RainSoundsByWhatIsAbove()
    {
        Assert.Equal((1f, 0f, 0f), NatureNoise.Rain(1, 0, false, 0), "im Freien");
        var wood = NatureNoise.Rain(1, 6, true, 1);
        Assert.True(wood.Canopy > 0.9 && wood.Open < 0.5 && wood.Roof == 0, "im Wald tropft es auf Laub");
        var house = NatureNoise.Rain(1, 3, false, 1);
        Assert.True(house.Roof == 1 && house.Canopy == 0, "im Haus trommelt das Dach");
        Assert.True(NatureNoise.Rain(1, 3, false, 2).Roof is > 0.4f and < 1, "unter Dachboden und Dach leiser");
        Assert.Equal(0f, NatureNoise.Rain(1, 3, false, NatureNoise.ThickRoof).Roof, "durch Fels trommelt nichts, auch nicht in einer niedrigen Höhle");
        Assert.Equal((0f, 0f, 0f), NatureNoise.Rain(0, 0, false, 0), "ohne Regen nichts");
        Assert.True(Enumerable.Range(1, 20).All(k => NatureNoise.RainLoud(k / 20f) > NatureNoise.RainLoud((k - 1) / 20f)), "stärkerer Regen ist lauter");
        Assert.True(Loudness.ToDb(NatureNoise.RainLoud(0.1f)) is > -11 and < -8, "Niesel ist leise, aber da");

        var w = new Land { [(0, 5, 0)] = BlockIds.Planks, [(1, 5, 0)] = BlockIds.Leaves, [(2, 3, 0)] = BlockIds.Torch };
        Assert.Equal((4f, false, 1), NatureNoise.Over(w, new BlockPos(0, 1, 0), true), "Dach");
        Assert.Equal((4f, true, 1), NatureNoise.Over(w, new BlockPos(1, 1, 0), true), "Laub");
        Assert.Equal((0f, false, 0), NatureNoise.Over(w, new BlockPos(0, 1, 0), false), "freier Himmel");
        Assert.True(NatureNoise.Over(w, new BlockPos(2, 1, 0), true).Roof > 20, "eine Fackel ist kein Dach");
    }

    // ---------------- Messwerte gegen das, was man von den echten Klängen weiß ----------------

    /// <summary>Anteil der Energie zwischen zwei Frequenzen (Fouriersumme über jedes zweite Fenster und jede zweite Linie).</summary>
    private static double Share(float[] x, double from, double to)
    {
        double inside = 0, all = 0;
        const int n = 1024;
        for (int start = 0; start + n <= x.Length; start += n * 2)
            for (int k = 1; k < n / 2; k += 2)
            {
                double re = 0, im = 0, w = 2 * System.Math.PI * k / n;
                for (int i = 0; i < n; i++)
                {
                    double v = x[start + i] * (0.5 - 0.5 * System.Math.Cos(2 * System.Math.PI * i / n));
                    re += v * System.Math.Cos(w * i);
                    im += v * System.Math.Sin(w * i);
                }
                double e = re * re + im * im, hz = k * (double)Synth.Rate / n;
                all += e;
                if (hz >= from && hz <= to) inside += e;
            }
        return all == 0 ? 0 : inside / all;
    }

    [Test]
    public static void VoicesLieWhereTheyShould()
    {
        void In(Sound s, double from, double to, double least)
        {
            for (int v = 0; v < Sounds.Info(s).Variants; v++)
            {
                double share = Share(Synth.Render(s, v), from, to);
                Assert.True(share >= least, $"{s} {v}: {share:P0} zwischen {from} und {to} Hz");
            }
        }
        In(Sound.LoopCrickets, 4000, 5000, 0.9);
        In(Sound.Owl, 300, 520, 0.9);
        In(Sound.BirdDove, 380, 600, 0.8);
        In(Sound.BirdCuckoo, 450, 760, 0.9);
        In(Sound.BirdThrush, 1500, 3200, 0.75);
        In(Sound.BirdFinch, 2000, 6000, 0.9);
        In(Sound.BirdTit, 2800, 5600, 0.85);
        In(Sound.LoopNeedles, 200, 2500, 0.75);
        In(Sound.LoopRoof, 60, 2000, 0.85);
    }

    [Test]
    public static void SurfSwellsAndGlassIsBright()
    {
        var x = Synth.Render(Sound.LoopSurf, 0);
        double seconds = x.Length / (double)Synth.Rate;
        var level = Enumerable.Range(0, 15).Select(k => System.Math.Sqrt(x.Skip(k * x.Length / 15).Take(x.Length / 15).Average(v => (double)v * v))).ToArray();
        int crest = Array.IndexOf(level, level.Max());
        Assert.True(seconds is > 6 and < 10 && level.Max() > level.Min() * 5, $"eine Welle in {seconds:0.0} s, laut {level.Max():0.000}, leise {level.Min():0.000}");
        Assert.True(crest is > 2 and < 7 && Enumerable.Range(crest, 4).All(k => level[k] >= level[k + 1] * 0.9), "sie rollt an, bricht und läuft langsam aus");

        double High(Sound s) => Enumerable.Range(0, Sounds.Info(s).Variants).Average(v => Share(Synth.Render(s, v), 2000, 11000));
        double glass = High(Sound.BreakGlass), ice = High(Sound.BreakIce), stone = High(Sound.BreakStone);
        Assert.True(glass > 0.8 && glass > ice + 0.25 && ice > stone, $"Glas klirrt ({glass:P0}), Eis knackt dumpfer ({ice:P0}), Stein am dumpfsten ({stone:P0})");
        Assert.True(High(Sound.StepGlass) > High(Sound.StepStone), "auch der Schritt auf Glas ist heller als auf Stein");
    }

    /// <summary>
    /// Die Landschaft bleibt im Hintergrund: Auch der lauteste Augenblick eines Vogels ist am Ohr leiser als ein Wolf oder Bär im selben Abstand,
    /// der Wind in den Bäumen leiser als Handwerk und Treffer. Gerechnet mit der Dämpfung des Spiels (<see cref="Sounds.Carry"/>).
    /// </summary>
    [Test]
    public static void NatureStaysBehindCraftAndDanger()
    {
        static double Heard(Sound s, double blocks) => Loudness.FromDb(Sounds.Level(s)) * Sounds.Carry(s, blocks);
        double danger = System.Math.Min(Heard(Sound.CallWolf, 8), Heard(Sound.CallBear, 8));
        double work = new[] { Sound.AnvilHit, Sound.HammerStrike, Sound.Hit }.Min(s => Heard(s, 3));
        var heard = new List<(Sound Bird, double Loud)>();
        // Der nächste Platz, an dem das Spiel sie rufen lässt: in der Krone, über der Wiese, in der Ferne, im Gras
        foreach (var (s, blocks) in new[]
        {
            (Sound.BirdFinch, 8.0), (Sound.BirdTit, 8), (Sound.BirdThrush, 8), (Sound.BirdDove, 8), (Sound.BirdCrow, 8), (Sound.BirdLark, 14),
            (Sound.BirdCuckoo, 48), (Sound.Owl, 24), (Sound.Grasshopper, 4), (Sound.LoopCrickets, 5),
            (Sound.CallFrog, 5), (Sound.CallDuck, 8), // so nahe kommt man gehend heran, ehe sie fliehen
            (Sound.CallGull, 8), (Sound.CallHeron, 7), (Sound.CallSeal, 5), (Sound.CallDolphin, 5), (Sound.CallWhale, 10), (Sound.SeaBreath, 4),
        })
            heard.Add((s, Heard(s, blocks)));
        Assert.True(heard.All(h => h.Loud < danger), $"Gefahr in 8 Blöcken {danger:0.0000}: " + string.Join(", ", heard.Select(h => $"{h.Bird} {h.Loud:0.0000}")));
        foreach (var s in new[] { Sound.LoopFoliage, Sound.LoopNeedles }) Assert.True(Loudness.FromDb(Sounds.Level(s)) < work / 2, $"{s} {Sounds.Level(s)} LUFS, Handwerk vor einem {Loudness.ToDb(work):0.0}");
    }

    /// <summary>Bedienklänge stören nicht: kurz, leiser als ein Schritt und ohne hohe, spitze Töne.</summary>
    [Test]
    public static void HandlingStaysQuietAndShort()
    {
        foreach (var s in Enum.GetValues<Sound>().Where(s => Sounds.GroupOf(s) == SoundGroup.Handling))
        {
            var info = Sounds.Info(s);
            Assert.True(info.Variants >= 3 && !info.Loop, s + ": mehrere Spielarten");
            double seconds = Synth.Render(s, 0).Length / (double)Synth.Rate;
            Assert.True(seconds < (s == Sound.PageTurn ? 0.45 : 0.36), $"{s}: {seconds:0.00} s");
            Assert.True(Sounds.Level(s) < Sounds.Level(Sound.StepWood), $"{s}: leiser als ein Schritt ({Sounds.Level(s)} LUFS)");
            if (s != Sound.PageTurn) Assert.True(Share(Synth.Render(s, 0), 5000, 11000) < 0.12, s + ": nichts Spitzes");
        }
        Assert.Equal(SoundGroup.Nature, Sounds.GroupOf(Sound.BirdTit), "Vögel hängen am Regler Natur");
        Assert.Equal(SoundGroup.World, Sounds.GroupOf(Sound.AnvilHit), "Handwerk am Hauptregler");
    }
}
