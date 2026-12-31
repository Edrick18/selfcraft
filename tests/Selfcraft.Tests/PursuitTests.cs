using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Wie weit und wie lange Wolf und Bär Menschen folgen (<c>GameServer.Pursuit.cs</c>): Wer beim Knurren losrennt, überlebt, nach einer Minute geben sie auf,
/// und auf zwei Blöcken Höhe kommt keiner an einen heran. Gerechnet mit angehaltenem Server (<see cref="BeastTests.Field"/>).
/// </summary>
public static class PursuitTests
{
    private const double Tick = 1.0 / GameServer.TicksPerSecond, Walks = 4.3, Runs = 6.2, Life = 15;

    /// <summary>Hinter wem es her ist; ein Bär, der nur droht oder so tut, zählt nicht.</summary>
    private static int? Hunts(BeastTests.Field f, int id) => f.Beast(id).Act == Act.Bluff ? null : f.Server.AnimalMoodForTest(id)?.Target;

    /// <summary>Ein hungriges Tier jagt Anna; sie bleibt dabei immer acht Blöcke voraus und läuft im Kreis. Gibt zurück, wie lange es dranbleibt.</summary>
    private static double Chased(BeastTests.Field f, int id)
    {
        Assert.True(f.Run(10, _ => Hunts(f, id) is not null) < 10, "es jagt Anna");
        return f.Run(80, t =>
        {
            Ahead(f, id, 8, t * 0.3);
            return Hunts(f, id) is null;
        });
    }

    private static void Ahead(BeastTests.Field f, int id, double far, double turn) =>
        f.Walk(f.Beast(id).At with { Y = f.Feet.Y } + new Vec3d(System.Math.Sin(turn) * far, 0, System.Math.Cos(turn) * far));

    /// <summary>
    /// Ohne Rüstung und ohne Ausweg über offenes Land, eine halbe Sekunde nach dem Knurren rennt Anna los: Ein Wolf tötet in höchstens einem von zwanzig
    /// Läufen, ein Rudel von dreien in höchstens drei. Auch wenn sie ein Zehntel langsamer ist, entkommt sie dem einzelnen Wolf meist.
    /// </summary>
    [Test]
    public static void WhoRunsAtTheGrowlSurvives() => BeastTests.Run(f =>
    {
        const int Tries = 20;
        f.Server.SeedForTest(31);
        var dice = new Random(31);
        foreach (var (wolves, pace, most) in new[] { (1, 1.0, 0.05), (3, 1.0, 0.15), (1, 0.9, 0.15) })
        {
            int met = 0, died = 0;
            for (int i = 0; i < Tries * 2 && met < Tries; i++)
                if (Flees(f, wolves, pace, dice) is { } lost)
                {
                    met++;
                    if (lost >= Life) died++;
                }
            Assert.True(met == Tries, $"{wolves} Wölfe haben Anna nur in {met} Läufen bemerkt");
            Assert.True(died <= most * Tries, $"{wolves} Wölfe, Tempo {pace}: {died} von {Tries} Läufen enden tödlich");
        }
    });

    /// <summary>Anna geht auf Wölfe zu und rennt weg, sobald sie einer jagt; wie viel Leben sie das in 25 Sekunden kostet, oder null, wenn keiner sie bemerkt.</summary>
    private static double? Flees(BeastTests.Field f, int wolves, double pace, Random dice)
    {
        f.Clear();
        double x = -12, speed = Walks, seen = -1, lost = 0;
        var ids = Enumerable.Range(0, wolves).Select(i => f.Put(EntityKind.Wolf, i == 0 ? Livestock.Male : Livestock.Female, 6 + 8 * dice.NextDouble(), i * 2 - 2, fed: 0.1, herd: 9)).ToArray();
        f.Run(30, t =>
        {
            if (seen < 0 && ids.Any(id => Hunts(f, id) is not null)) seen = t;
            bool runs = seen >= 0 && t >= seen + 0.5;
            speed += ((runs ? -Runs * pace : Walks) - speed) * 14 * Tick; // so träge wie ein Spieler
            x += speed * Tick;
            if (x < -28)
            {
                // Die Fläche ist zu Ende: alle zusammen zurück, sie rennen weiter
                x += 40;
                foreach (int id in ids) f.Server.MoveAnimalForTest(id, f.Beast(id).At + new Vec3d(40, 0, 0), keepsSpeed: true);
            }
            f.Walk(f.At(x, 0));
            if (!f.Unhurt)
            {
                lost += f.Whole - f.Server.HealthForTest("Anna");
                f.Heal();
            }
            return lost >= Life || seen < 0 && t > 5 || seen >= 0 && t > seen + 25;
        });
        return seen < 0 ? null : lost;
    }

    [Test]
    public static void TheyGiveUpAfterAMinuteAndLeaveYouAlone() => BeastTests.Run(f =>
    {
        foreach (var kind in new[] { EntityKind.Wolf, EntityKind.Bear })
        {
            string who = Creatures.Get(kind).Name;
            f.Clear();
            int id = f.Put(kind, Livestock.Male, 9, 0, fed: 0.1);
            double chased = Chased(f, id);
            Assert.True(System.Math.Abs(chased - Hunger.ChaseSeconds) < 1.5, $"{who} gibt nach {chased:0.0} s auf");
            var from = f.Beast(id).At;
            f.Run(3);
            Assert.True((f.Beast(id).At - f.Person).Length > (from - f.Person).Length + 6, $"{who} läuft davon");
            f.Run(Hunger.LeavesFor);

            // Anna steht daneben, und es lässt sie trotzdem in Ruhe, bis die Zeit um ist
            void Beside()
            {
                f.Server.MoveAnimalForTest(id, f.At(9, 0));
                f.Walk(f.At(0, 0));
            }
            double quiet = 0;
            for (; quiet < Hunger.HuntRest - Hunger.LeavesFor - 6; quiet += 3)
            {
                Beside();
                Assert.True(f.Run(3, _ => Hunts(f, id) is not null) >= 3, $"{who} kommt schon nach {quiet:0} s Ruhe wieder");
            }
            double back = f.Run(40, t =>
            {
                if (t % 3 < Tick / 2) Beside();
                return Hunts(f, id) is not null;
            });
            Assert.True(back is > 1 and < 40, $"{who} jagt sie später wieder ({back:0} s danach)");
        }
    });

    /// <summary>Die Ruhe gilt nur für den, hinter dem es her war, und nur, solange er es nicht trifft.</summary>
    [Test]
    public static void OnlyTheOneItChasedIsLeftAlone() => BeastTests.Run(f =>
    {
        var joins = Task.Run(() => GameClient.Connect("127.0.0.1", f.Server.Port, "Berta", TimeSpan.FromSeconds(60)));
        while (!joins.IsCompleted) { f.Server.StepForTest(); Thread.Sleep(5); }
        using var berta = joins.Result;
        f.Server.WalkForTest("Berta", f.At(-36, -36));
        f.Clear();

        int wolf = f.Put(EntityKind.Wolf, Livestock.Male, 9, 0, fed: 0.1);
        Chased(f, wolf);
        f.Run(Hunger.LeavesFor + 1);

        // Anna steht näher, Berta weiter weg: Er nimmt Berta
        f.Server.MoveAnimalForTest(wolf, f.At(9, 0));
        f.Walk(f.At(3, 0));
        f.Server.WalkForTest("Berta", f.At(19, 0));
        f.Run(3, _ => Hunts(f, wolf) is not null);
        Assert.True(Hunts(f, wolf) == berta.PlayerId, $"er jagt Berta ({Hunts(f, wolf)})");

        // Wer ihn trifft, den lässt er nicht mehr in Ruhe
        f.Server.WalkForTest("Berta", f.At(-36, -36));
        f.Run(1);
        float before = f.Beast(wolf).Health;
        f.Heal();
        for (int i = 0; i < 400 && f.Beast(wolf).Health >= before; i++)
        {
            f.Server.MoveAnimalForTest(wolf, f.At(1.4, 0));
            f.Walk(f.At(0, 0));
            if (i % 40 == 0) f.A.Attack(wolf);
            f.Server.StepForTest();
            Thread.Sleep(5);
        }
        Assert.True(f.Beast(wolf).Health < before, "Anna trifft ihn");
        f.Run(1, _ => Hunts(f, wolf) == f.A.PlayerId);
        Assert.True(Hunts(f, wolf) == f.A.PlayerId, "jetzt jagt er sie wieder");
    });

    [Test]
    public static void TwoBlocksUpTheyCannotReachYou() => BeastTests.Run(f =>
    {
        f.Server.SeedForTest(5);
        foreach (var kind in new[] { EntityKind.Wolf, EntityKind.Bear })
        {
            string who = Creatures.Get(kind).Name;
            f.Clear();
            f.Server.FillForTest(f.Feet, f.Feet.Offset(0, 1, 0), BlockIds.Planks);
            f.Walk(f.At(0, 0, 2));
            int id = f.Put(kind, Livestock.Male, 9, 0, fed: 0.1);
            Assert.True(f.Run(10, _ => Hunts(f, id) is not null) < 10, $"{who} jagt Anna");
            double lasted = f.Run(60, _ => Hunts(f, id) is null || !f.Unhurt);
            Assert.True(f.Unhurt, $"{who} erreicht sie nicht, auch nicht im Sprung");
            Assert.True(lasted is > 4 and < 45, $"{who} läuft erst ein paar Mal herum und zieht dann ab ({lasted:0} s)");
            f.Run(Hunger.LeavesFor);
            Assert.True(f.Far(id) > 12, $"{who} ist weg ({f.Far(id):0} Blöcke)");
            f.Server.FillForTest(f.Feet, f.Feet.Offset(0, 1, 0), BlockIds.Air);
        }

        // Einen Block oder anderthalb höher ist niemand sicher, auch vor Monstern nicht
        f.Server.SetTimeOfDayForTest(0);
        f.Server.FillForTest(f.Feet, f.Feet, BlockIds.Planks);
        foreach (var kind in new[] { EntityKind.Mudwalker, EntityKind.Wolf })
            foreach (double up in new[] { 1, 1.5 })
            {
                f.Clear();
                f.Walk(f.At(0, 0, up));
                f.Put(kind, kind == EntityKind.Wolf ? Livestock.Male : (byte)0, 4, 0, fed: 0.1);
                Assert.True(f.Run(20, _ => !f.Unhurt) < 20, $"{Creatures.Get(kind).Name} trifft {up} Blöcke höher");
            }
    });

    /// <summary>
    /// Ein Biss des Eisbären tötet ohne Rüstung: Vom ersten Drohen bis zum Biss vergehen mindestens zwei Sekunden, auch wenn Anna mitten in ihn hineinläuft,
    /// und satt beißt er niemanden, der stehen bleibt oder langsam zurückgeht. Drohen hört man.
    /// </summary>
    [Test]
    public static void ThePolarBearWarnsBeforeItBites() => BeastTests.Run(settings: new WorldSettings { PlayerHealth = 30 }, body: f => // so überlebt sie den Biss für den nächsten Versuch
    {
        f.Server.SeedForTest(8);
        var heard = new List<Sound>();
        void Hear() => f.A.Poll(e => { if (e is ClientEvent.SoundPlayed { Sound: Sound.PolarBearRoar or Sound.BearGrowl or Sound.BearSwipe } s) heard.Add(s.Sound); });

        // satt; Anna steht vier Blöcke vor ihm, geht langsam zurück oder auf ihn zu. Mit 1,6 Blöcken je Sekunde stünde sie genau dann vor ihm still, wenn er
        // beißen darf, und ein Takt entschied; mit 1,2 geht sie da noch
        foreach (var (what, pace, bites) in new[] { ("bleibt stehen", 0.0, false), ("schleicht zurück", -1.6, false), ("geht zurück", -4.3, false), ("schleicht auf ihn zu", 1.2, true) })
        {
            f.Clear();
            int bear = f.Put(EntityKind.Bear, Livestock.Male, 4, 0, Breeds.Polar, fed: 0.95);
            double threat = -1, bite = f.Run(20, t =>
            {
                if (threat < 0 && f.Beast(bear).Act == Act.Threaten) threat = t;
                var way = f.Beast(bear).At - f.Person;
                double far = System.Math.Sqrt(way.X * way.X + way.Z * way.Z);
                if (threat >= 0 && f.Far(bear) is > 0.8 and < 30) f.Walk(f.Person + new Vec3d(way.X, 0, way.Z) * (pace * Tick / far));
                return !f.Unhurt;
            });
            Assert.True(threat >= 0, $"{what}: er droht");
            Assert.True(bites ? bite < 20 && bite - threat >= 2 : bite >= 20, $"{what}: droht nach {threat:0.0} s, beißt nach {bite:0.0} s");
        }

        // hungrig, aus der Nähe und aus der Ferne
        foreach (double far in new[] { 2.5, 6, 14 })
        {
            f.Clear();
            Hear();
            Thread.Sleep(100);
            Hear();
            heard.Clear();
            int bear = f.Put(EntityKind.Bear, Livestock.Male, far, 0, Breeds.Polar, fed: 0.1);
            double threat = -1, bite = f.Run(20, t =>
            {
                if (threat < 0 && f.Beast(bear).Act == Act.Threaten) threat = t;
                return !f.Unhurt;
            });
            Assert.True(threat >= 0 && bite < 20 && bite - threat >= 2, $"hungrig auf {far} Blöcke: droht nach {threat:0.0} s, beißt nach {bite:0.0} s");
            Assert.True(f.Whole - f.Server.HealthForTest("Anna") > new WorldSettings().PlayerHealth, "mehr als das Leben, mit dem man anfängt");
            Assert.Eventually(() => heard.Contains(Sound.BearSwipe), Hear, "der Schlag ist zu hören");
            Assert.True(heard[0] == Sound.PolarBearRoar && !heard.Contains(Sound.BearGrowl), "und davor das Drohen, mit seiner eigenen Stimme");
        }

        // Es ist die einzige Warnung: So weit sie einen bemerken, hört man es, aus der Ferne aber nie lauter als die eigenen Schritte
        float step = Sounds.Level(Sound.StepGrass);
        foreach (var growl in new[] { Sound.WolfGrowl, Sound.BearGrowl, Sound.BlackBearHuff, Sound.PolarBearRoar, Sound.PandaBark, Sound.SunBearRoar })
        {
            double Ear(double blocks) => Sounds.Level(growl) + Loudness.ToDb(Sounds.Carry(growl, blocks));
            Assert.True(Ear(5) > step + 5 && Ear(15) < step && Ear(15) > step - 3 && Ear(25) > step - 10, $"{growl}: {Ear(5):0.0}, {Ear(15):0.0} und {Ear(25):0.0} LUFS auf 5, 15 und 25 Blöcke, Schritte {step:0.0}");
            Assert.True(!Sounds.Reaches(growl, 1, 0, 60), $"{growl}: auf 60 Blöcke nichts mehr");
        }
    });

    /// <summary>So weit bemerkt ein Wolf einen Menschen: 15 Blöcke, bei Kälte 25; wer schleicht oder verdeckt ist, kommt näher heran, und satt lässt er ihn.</summary>
    [Test]
    public static void HowFarAWolfNotices() => BeastTests.Run(f =>
    {
        bool Notices(double far, double air = 10, bool sneaks = false, double fed = 0.1, bool wall = false)
        {
            f.Clear();
            f.Server.AirTemperatureForTest = air;
            if (wall) f.Server.FillForTest(f.Feet.Offset(3, 0, -30), f.Feet.Offset(3, 4, 30), BlockIds.Stone);
            f.Walk(f.At(0, 0), sneaks);
            f.Run(0.5);
            int wolf = f.Put(EntityKind.Wolf, Livestock.Male, far, 0, fed: fed);
            bool seen = f.Run(1, _ => Hunts(f, wolf) is not null) < 1;
            if (wall) f.Server.FillForTest(f.Feet.Offset(3, 0, -30), f.Feet.Offset(3, 4, 30), BlockIds.Air);
            return seen;
        }
        Assert.True(Notices(13.5) && !Notices(17), "15 Blöcke weit");
        Assert.True(Notices(23, air: -8) && !Notices(27, air: -8), "bei Kälte 25");
        Assert.True(Notices(7.5, sneaks: true) && !Notices(11, sneaks: true), "wer schleicht, kommt auf neun heran");
        Assert.True(!Notices(11, wall: true) && Notices(5.5, wall: true), "hinter einer Mauer wittert er nur aus der Nähe");
        Assert.True(!Notices(6, fed: 0.9), "satt lässt er Menschen in Ruhe");

        Assert.True(Hunger.PersonRange(EntityKind.Bear, 0) == 16 && Hunger.PersonRange(EntityKind.Bear, -12) == 20, "ein hungriger Bär folgt 16 Blöcke weit, bei Kälte 20");
        var hungry = new Situation { Fed = 0.1, Health = 1, Seen = true, Range = 16, Rule = CreatureHostility.Aggressive };
        var brown = Temper.Of(EntityKind.Bear, Breeds.Brown)!;
        Assert.True(Temper.Next(brown, hungry with { Distance = 15 }, Act.Attack, 0) == Act.Attack && Temper.Next(brown, hungry with { Distance = 17 }, Act.Attack, 0) != Act.Attack, "weiter weg lässt er ab");
    });
}
