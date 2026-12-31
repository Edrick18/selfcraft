using Selfcraft.Core.Audio;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Wetter am Haus: Regen an der Scheibe, Gebälk im Wind, Grollen und ferner Donner, dazu der stille See und der Sprung ins Wasser.</summary>
public static class StormNoiseTests
{
    private sealed class Land : Dictionary<(int, int, int), ushort>, IBlockAccess
    {
        public Func<int, int, int, ushort>? Ground;
        public ushort GetBlock(int x, int y, int z) => TryGetValue((x, y, z), out var id) ? id : Ground?.Invoke(x, y, z) ?? BlockIds.Air;
        public bool IsLoaded(int x, int y, int z) => true;
    }

    /// <summary>Ein Haus, innen 5 mal 5 und 3 hoch, Boden auf 100, in der Ostwand (x = 3) ein Fenster aus zwei Scheiben; das Dach steht <paramref name="eaves"/> über.</summary>
    private static Land House(ushort wall, int eaves = 0)
    {
        var land = new Land { Ground = (_, y, _) => y <= 100 ? BlockIds.Granite : BlockIds.Air };
        for (int x = -3; x <= 3; x++)
        for (int z = -3; z <= 3; z++)
        for (int y = 101; y <= 103; y++)
            if (System.Math.Abs(x) == 3 || System.Math.Abs(z) == 3) land[(x, y, z)] = wall;
        for (int x = -3 - eaves; x <= 3 + eaves; x++)
        for (int z = -3 - eaves; z <= 3 + eaves; z++) land[(x, 104, z)] = wall;
        land[(3, 102, 0)] = land[(3, 102, 1)] = Glazing.Pane;
        return land;
    }

    private static readonly BlockPos Head = new(0, 102, 0);

    [Test]
    public static void RainBeatsOnTheWindowOutside()
    {
        var panes = StormNoise.Panes(House(BlockIds.Planks), Head);
        Assert.Equal(1, panes.Count, "ein Fenster klingt einmal, auch aus zwei Scheiben");
        Assert.True((panes[0] - new BlockPos(3, 102, 0).Center).Length < 0.01, "an der nahen Scheibe");
        Assert.Equal(1, StormNoise.Panes(House(BlockIds.Planks, 1), Head).Count, "unter einen Block Dachüberstand treibt der Wind den Regen");
        Assert.Equal(0, StormNoise.Panes(House(BlockIds.Planks, 3), Head).Count, "unter der Veranda bleibt die Scheibe trocken");
        Assert.Equal(0, StormNoise.Panes(House(BlockIds.Planks), new BlockPos(-6, 102, 0)).Count, "weiter als sechs Blöcke hört man nichts");
        var roof = House(BlockIds.Planks);
        roof.Remove((3, 102, 0));
        roof.Remove((3, 102, 1));
        roof[(0, 104, 0)] = Glazing.Pane;
        Assert.Equal(1, StormNoise.Panes(roof, Head).Count, "auf das Glasdach regnet es auch");
        Assert.Equal(0f, StormNoise.PaneLoud(0, 1), "ohne Regen still");
        Assert.True(StormNoise.PaneLoud(1, 1.4) > 0.99 && StormNoise.PaneLoud(0.3, 0.3) < 0.3 && StormNoise.PaneLoud(1, 1.4) > StormNoise.PaneLoud(1, 0.3), "Guss und Wind machen es lauter");
    }

    [Test]
    public static void TimberCreaksOnlyInAWoodenHouseAndInTheWind()
    {
        Assert.True(StormNoise.CreakSeconds(StormNoise.CreakFrom) is null && StormNoise.CreakSeconds(0.4) is null, "bei mäßigem Wind schweigt es");
        Assert.True(StormNoise.CreakSeconds(1.1) > 55 && StormNoise.CreakSeconds(Winds.Most) is > 18 and < 30, "selten, im Sturm öfter");
        var wood = House(BlockIds.Planks);
        for (int i = 0; i <= 10; i++)
        {
            var beam = StormNoise.Beam(wood, Head, i / 10.0);
            Assert.True(beam is { } b && b.Y >= 102 && Sounds.Ground(wood.GetBlock(b.ToBlockPos().X, b.ToBlockPos().Y, b.ToBlockPos().Z)) == SoundGround.Wood, $"es knarrt im Holz über Kopfhöhe ({beam})");
        }
        Assert.True(StormNoise.Beam(House(BlockIds.Granite), Head, 0.5) is null, "ein Steinhaus knarrt nicht");
        Assert.True(StormNoise.Beam(wood, new BlockPos(8, 102, 0), 0.5) is null, "draußen vor dem Haus auch nicht");
        var forest = House(BlockIds.Planks);
        for (int x = -3; x <= 3; x++)
        for (int z = -3; z <= 3; z++) forest[(x, 104, z)] = BlockIds.Leaves;
        Assert.True(StormNoise.Beam(forest, Head, 0.5) is null, "unter Laub ist kein Haus");
    }

    [Test]
    public static void FarThunderRollsInsteadOfCracking()
    {
        var (nearClap, nearRoll) = StormNoise.Thunder(60);
        var (farClap, farRoll) = StormNoise.Thunder(160);
        Assert.True(nearClap > 0.95 && nearRoll == 0, "nah kracht es nur");
        Assert.True(farClap == 0 && farRoll > 0.5, "fern rollt es nur");
        for (double d = 60; d < 160; d += 5)
        {
            var (a, b) = StormNoise.Thunder(d);
            var (c, e) = StormNoise.Thunder(d + 5);
            Assert.True(c <= a, $"der Knall wird mit der Entfernung leiser ({d})");
            Assert.True(a + b > 0.6 && c + e > 0.6, $"dazwischen kein Loch ({d})");
        }
        Assert.True(Sounds.Level(Sound.ThunderFar) < Sounds.Level(Sound.Thunder) && Sounds.GroupOf(Sound.ThunderFar) == SoundGroup.Weather, "leiser als der nahe, am Regler Wetter");
    }

    /// <summary>
    /// Nie zwei lange Donner zugleich: zehn Stunden Gewitter mit Blitzen wie im Spiel (<c>WeatherRenderer</c>: alle 4 bis 16 Sekunden, 60 bis 160 Blöcke
    /// weit) und Donnern, so lang wie die Dateien.
    /// </summary>
    [Test]
    public static void OneThunderAtATimeWithAPauseAfterIt()
    {
        var rng = new Random(7);
        var pace = new ThunderPace();
        double now = 0, ends = double.NegativeInfinity, least = double.PositiveInfinity, sum = 0;
        int pauses = 0, silent = 0;
        while (now < 36000)
        {
            now += 4 + rng.NextDouble() * 12;
            var (sounds, cuts) = pace.Arrives(now, 60 + rng.NextDouble() * 100);
            Assert.True(!cuts, "ein ferner Blitz bricht keinen Donner ab");
            if (!sounds)
            {
                silent++;
                continue;
            }
            if (ends > 0) (least, sum, pauses) = (System.Math.Min(least, now - ends), sum + now - ends, pauses + 1);
            double lasts = 11 + rng.NextDouble() * 8.5;
            pace.Rolls(now, lasts, rng.NextDouble());
            ends = now + lasts;
        }
        Assert.True(least >= ThunderPace.LeastPause, $"mindestens {ThunderPace.LeastPause} s Ruhe ({least:0.0})");
        Assert.True(sum / pauses is > 18 and < 22, $"im Mittel rund 20 s Ruhe ({sum / pauses:0.0})");
        Assert.True(silent > pauses, $"die meisten Blitze sind nur Wetterleuchten ({silent} stumm, {pauses} mit Donner)");
    }

    [Test]
    public static void ANearStrikeAlwaysThunders()
    {
        var pace = new ThunderPace();
        Assert.Equal((true, false), pace.Arrives(0, 120), "der erste Blitz donnert");
        pace.Rolls(0, 15, 0);
        Assert.Equal((false, false), pace.Arrives(5, 120), "solange es rollt, bleibt ein ferner stumm");
        Assert.Equal((true, true), pace.Arrives(5, 20), "der nahe Einschlag kracht und löst ihn ab");
        pace.Rolls(5, 12, 0);
        Assert.Equal((false, false), pace.Arrives(26.9, 60), "zehn Sekunden nach dem nahen noch nicht");
        Assert.Equal((true, false), pace.Arrives(27, 60), "danach wieder");
        Assert.Equal((true, false), pace.Arrives(20, 54), "in der Pause kracht der nahe, abzulösen ist nichts");
        Assert.True(StormNoise.Tear(StormNoise.StrikeNear - 5).Hiss > 0 && StormNoise.Tear(StormNoise.StrikeNear).Hiss == 0, "nah ist, wo es die Luft hell zerreißt");
    }

    [Test]
    public static void ALightningNextToYouTearsTheAirButIsNoLouder()
    {
        Assert.Equal((0f, 0f), StormNoise.Tear(60), "ein paar Schritte weiter nur noch der Knall");
        double limit = System.Math.Pow(10, Sounds.Level(Sound.Thunder) / 10.0) * 1.01;
        for (double d = 0; d < 60; d += 5)
        {
            var (hiss, crack) = StormNoise.Tear(d);
            double Power(Sound s, double gain) => System.Math.Pow(10, Sounds.Level(s) / 10.0) * gain * gain;
            double all = Power(Sound.PanHiss, hiss) + Power(Sound.QuenchCrack, crack) + Power(Sound.Thunder, StormNoise.Thunder(d).Clap);
            Assert.True(all <= limit, $"Riss und Knall zusammen sind lauter als der Donner ({d}: {10 * System.Math.Log10(all):0.0} LUFS)");
            if (d <= 20) Assert.True(hiss > 0.5f && crack > 0.5f, $"der Riss ist zu hören ({d})");
        }
    }

    [Test]
    public static void RumbleComesWithTheStormAndDiesInTheMountain()
    {
        Assert.Equal(0f, StormNoise.Rumble(false, 1, 0), "ohne Gewitter nichts");
        float open = StormNoise.Rumble(true, 1, 0), roof = StormNoise.Rumble(true, 1, 1), cave = StormNoise.Rumble(true, 1, 20);
        Assert.True(open > 0.99 && roof is > 0.5f and < 0.8f && cave == 0, $"draußen {open:0.00}, unterm Dach {roof:0.00}, im Berg {cave:0.00}");
        Assert.True(StormNoise.Above(House(BlockIds.Granite), Head) == 1 && StormNoise.Above(House(BlockIds.Granite), new BlockPos(9, 102, 0)) == 0, "ein Dach ist ein Block");
        Assert.True(Sounds.Level(Sound.LoopRumble) < Sounds.Level(Sound.LoopRain), "leiser als der Regen");
    }

    [Test]
    public static void AQuietLakeLaps()
    {
        const int sea = WorldConstants.SeaLevel;
        var pond = new Land { Ground = (x, y, z) => y > sea ? BlockIds.Air : y == sea && x * x + z * z < 100 ? BlockIds.Water : BlockIds.Granite };
        var (open, at) = NatureNoise.Shores(pond, new BlockPos(12, sea + 1, 0));
        Assert.True(open is > 0 and < 0.22 && at.Count > 0, $"ein Teich ist zu sehen ({open:0.00}, {at.Count} Stellen)");
        Assert.True(NatureNoise.Surf(open, 1) == 0 && NatureNoise.Lake(open, 1) > 0.8, "er schwappt, aber brandet nicht");
        Assert.True(NatureNoise.Lake(open, 0) is > 0.3 and < 0.6, "bei Flaute leiser");
        Assert.Equal(0.0, NatureNoise.Lake(0, 1), "ohne Wasser still");

        // Seen im Land liegen immer höher als das Meer
        int high = sea + 24;
        var tarn = new Land { Ground = (x, y, z) => y <= high ? x * x + z * z < 400 ? BlockIds.Water : BlockIds.Grass : BlockIds.Air };
        Assert.Equal(0, NatureNoise.Shores(tarn, new BlockPos(22, high + 1, 0)).At.Count, "auf Meereshöhe ist hier nichts");
        Assert.Equal(high, NatureNoise.LakeLevel(tarn, new BlockPos(22, high + 1, 0))!.Value, "der Spiegel des Bergsees");
        Assert.True(NatureNoise.Shores(tarn, new BlockPos(22, high + 1, 0), high).At.Count > 0, "und sein Ufer");
        Assert.True(NatureNoise.LakeLevel(new Land { Ground = (_, y, _) => y <= high ? BlockIds.Grass : BlockIds.Air }, new BlockPos(0, high + 1, 0)) is null, "eine Wiese hat keinen See");
        Assert.Equal(0.0, NatureNoise.Lake(0.6, 1), "am offenen Meer hört man nur die Brandung");
    }

    [Test]
    public static void ADeeperFallSplashesHarder()
    {
        Assert.Equal(0f, NatureNoise.Plunge(1).Gain, "wer hineingeht, platscht nicht");
        var (soft, high) = NatureNoise.Plunge(5);
        var (hard, low) = NatureNoise.Plunge(16);
        Assert.True(soft is > 0.2f and < 0.5f && hard > 1.1f && high > 1.1f && low < 0.9f, $"vom Rand {soft:0.00} und hell ({high:0.00}), von der Klippe {hard:0.00} und tief ({low:0.00})");
    }
}
