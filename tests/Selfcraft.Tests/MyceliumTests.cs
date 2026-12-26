using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Die Tabelle der Pilzarten (<see cref="Mushrooms"/>) und das Myzel als reine Regeln (<see cref="Mycelium"/>).</summary>
public static class MyceliumTests
{
    private static Mushroom Kind(string key) => Mushrooms.All.Single(m => m.Key == key);

    private static readonly BlockPos Spot = new(10, 70, -4);

    // ---------------- die Tabelle ----------------

    [Test]
    public static void EveryKindHasItsOwnFixedNumber()
    {
        Assert.Equal(45, Mushrooms.All.Count, "so viele Arten");
        Assert.True(Kind("bolete").Id == BlockIds.Mushroom0 && Kind("fly_agaric").Id == BlockIds.Mushroom0 + 1, "die beiden alten behalten ihre Nummern");
        // stehen in Spielständen: nie ändern
        Assert.True(Kind("chanterelle").Id == 12500 && Kind("death_cap").Id == 12523 && Kind("field_mushroom").Id == 12524 && Kind("fools_conecap").Id == 12530, "Bodenpilze");
        Assert.True(Kind("bearded_tooth").Id == 12532 && Kind("oyster").Id == 12536 && Kind("funeral_bell").Id == 12576, "Baumpilze, vier Seiten je Art");
        var used = new HashSet<ushort>();
        foreach (var m in Mushrooms.All)
        {
            Assert.True(Mushrooms.All[m.Index] == m, $"{m.Name}: Platz in der Tabelle");
            for (int side = 0; side < (m.OnTrunk ? 4 : 1); side++)
            {
                ushort id = (ushort)(m.Id + side);
                Assert.True(used.Add(id), $"{m.Name}: {id} gibt es nur einmal");
                Assert.True(Mushrooms.Of(id) == m && Mushrooms.Side(id) == side, $"{m.Name}: {id} führt zurück zu Art und Seite");
                Assert.True(id < BlockIds.ShroomTo, $"{m.Name}: im eigenen Bereich");
            }
        }
        using var here = ShroomLore.Enter(ShroomLore.Of(1));
        Assert.True(Mushrooms.All.Select(m => m.Key).Distinct().Count() == 45 && Mushrooms.All.Select(m => m.Name).Distinct().Count() == 45, "jeder Name nur einmal");
        foreach (ushort id in new ushort[] { 0, BlockIds.Mushroom0 - 1, BlockIds.Mushroom0 + 2, 12531, 12580, BlockIds.ShroomTo }) Assert.True(!Mushrooms.Is(id), $"{id} ist kein Pilz");
    }

    [Test]
    public static void EveryKindGrowsSomewhereAndLivesOnSomething()
    {
        Assert.True(Mushrooms.All.Count(m => m.Place == ShroomPlace.Woods) == 26 && Mushrooms.All.Count(m => m.Place == ShroomPlace.Meadow) == 7 && Mushrooms.All.Count(m => m.OnTrunk) == 12, "26, 7 und 12");
        foreach (var m in Mushrooms.All)
        {
            Assert.True(m.MinT < m.MaxT && m.Amount > 0, $"{m.Key}: Klima und Menge");
            Assert.True(Enum.GetValues<TreeKind>().Any(m.Likes), $"{m.Name}: findet einen Baum");
            Assert.True(!m.Likes(TreeKind.GreenBamboo) && !m.Likes(TreeKind.BrownBamboo), $"{m.Name}: nicht an Bambus");
            Assert.True(m.Diet != ShroomDiet.None, $"{m.Name}: lebt von etwas");
            // worauf man eine Art findet, darauf wächst sie auch angebaut
            if (m.OnTrunk) Assert.True(m.Diet.HasFlag(ShroomDiet.DeadWood), $"{m.Name}: auf Holz");
            if (m.Place == ShroomPlace.Meadow) Assert.True(m.Diet.HasFlag(ShroomDiet.Meadow), $"{m.Name}: im Boden der Wiese");
        }
        Assert.True(Kind("sulphur_shelf").Likes(TreeKind.Oak) && !Kind("sulphur_shelf").Likes(TreeKind.Pine) && !Kind("sulphur_shelf").Likes(TreeKind.Kapok), "Laub heißt weder Nadel noch Tropen");
        Assert.True(Kind("oyster").Likes(TreeKind.Larch) && !Kind("oyster").Likes(TreeKind.Birch) && Kind("deer_ear").Likes(TreeKind.Ebony) && !Kind("deer_ear").Likes(TreeKind.Oak), "Nadel und Tropen");
        Assert.True(Kind("oyster").Diet == (ShroomDiet.DeadWood | ShroomDiet.Straw) && Kind("bolete").Diet == ShroomDiet.LivingTree, "eine Art kann mehrere Böden haben");
        Assert.True(Mushrooms.All.Where(m => m.Lasts).Select(m => m.Key).SequenceEqual(["tinder_fungus"]), "nur der Zunderschwamm bleibt");
    }

    // ---------------- der Rhythmus ----------------

    [Test]
    public static void AKindKeepsOneRhythmPerWorld()
    {
        foreach (var m in Mushrooms.All)
            for (long seed = 1; seed <= 20; seed++)
            {
                var life = MyceliumLife.Of(seed, m);
                Assert.True(life.FruitDays is >= 20 and < 40 && life.RestDays is >= 10 and < 20 && life.Lasts == m.Lasts, $"{m.Name}: 20 bis 40 Tage Früchte, 10 bis 20 Tage Ruhe");
                Assert.True(life == MyceliumLife.Of(seed, m), "gleiche Welt, gleiche Zeiten");
            }
        Assert.True(Enumerable.Range(1, 20).Select(s => MyceliumLife.Of(s, Kind("bolete")).FruitDays).Distinct().Count() == 20, "je Welt andere");
    }

    [Test]
    public static void ANewWorldIsPartlyBareAndPartlyFarAlong()
    {
        int bare = 0, all = 0;
        for (long seed = 1; seed <= 60; seed++)
            foreach (var kind in Mushrooms.All)
            {
                all++;
                var m = Mycelium.Wild(seed, kind, Spot, 36.3);
                Assert.True(m.Kind == kind.Id && m.Pos == Spot && !m.ByHand && m.FlushesLeft == -1 && m.Host == (kind.OnTrunk ? MyceliumHost.Trunk : MyceliumHost.Ground), "eine wilde Stelle");
                if (Mycelium.StartsBare(seed, kind))
                {
                    bare++;
                    Assert.True(m.Rested is >= 0 and < 10, "ruht seit bis zu zehn Tagen");
                }
                else Assert.True(m.FruitSince <= 36.3 && m.FruitSince > 36.3 - MyceliumLife.Of(seed, kind).FruitDays, "trägt noch, verschieden lange");
            }
        Assert.True(bare / (double)all is > 0.29 and < 0.37, "rund ein Drittel ohne Früchte");
    }

    /// <summary>Eine Stelle, die niemand anrührt, hängt nur an der Zeit: in einem Zug, Tag für Tag oder in krummen Stücken gerechnet kommt dasselbe heraus.</summary>
    [Test]
    public static void AnUntouchedSpotDependsOnTimeAlone()
    {
        const double start = 36.3;
        static double Air(double time) => 11 - 13 * Math.Cos((time / 108 - 0.04) * 2 * Math.PI) - 4 * Math.Cos((time - Math.Floor(time) - 5 / 24.0) * 2 * Math.PI); // Jahr und Tag
        foreach (long seed in new long[] { 3, 4711 })
            foreach (var kind in Mushrooms.All)
            {
                var life = MyceliumLife.Of(seed, kind);
                Mycelium at = Mycelium.Wild(seed, kind, Spot, start), daily = at.Copy(), odd = at.Copy();
                at.Unfold(seed, life, 2000, Air);
                for (double t = start; t < 2000; t += 0.13) daily.Unfold(seed, life, t, Air);
                daily.Unfold(seed, life, 2000, Air);
                foreach (double t in new[] { 36.31, 70, 71.9, 400, 401, 1300, 2000 }) odd.Unfold(seed, life, t, Air);
                foreach (var other in new[] { daily, odd })
                    Assert.True((at.Flush, at.Bearing, at.FruitSince, at.Rested, at.CountedTo) == (other.Flush, other.Bearing, other.FruitSince, other.Rested, other.CountedTo), $"{kind.Name}, Welt {seed}");
                if (kind.Lasts) Assert.True(at.Flush <= 1 && at.Bearing, $"{kind.Name}: steht, bis ihn jemand nimmt");
                else Assert.True(at.Flush > 20, $"{kind.Name}: trägt immer wieder ({at.Flush} Schübe)");
            }
        // im kalten Winter steht nichts, im Sommer trägt ein guter Teil
        int summer = 0, winter = 0;
        for (int i = 0; i < 200; i++)
        {
            var m = Mycelium.Wild(3, Kind("bolete"), Spot.Offset(i, 0, 0), start);
            m.Unfold(3, MyceliumLife.Of(3, Kind("bolete")), 4 + 108 * 5, t => Air(t) - 6);
            if (m.Bearing) winter++;
            m.Unfold(3, MyceliumLife.Of(3, Kind("bolete")), 65 + 108 * 5, t => Air(t) - 6);
            if (m.Bearing) summer++;
        }
        Assert.True(winter == 0 && summer is > 60 and < 190, $"im Winter {winter}, im Sommer {summer} von 200");
    }

    [Test]
    public static void MushroomsStandTheirTimeAndComeBackAfterTheRest()
    {
        var life = new MyceliumLife(30, 12.5);
        var m = new Mycelium { Kind = Kind("bolete").Id, Pos = Spot };
        m.Bear(life, [new(Spot.Offset(1, 1, 0)), new(Spot.Offset(2, 1, 0))], 100, 0.2);
        Assert.Equal(94.0, m.FruitSince, "ein Fünftel ihrer Zeit ist schon um");
        Assert.True(m.Next(life, 123.9, 15, _ => true) == MyceliumTurn.None && m.Next(life, 124.1, 15, _ => true) == MyceliumTurn.Wither, "sie stehen 30 Tage");
        m.Wither(life, 124.1);
        Assert.True(m.Fruits.Count == 0 && m.CountedTo == 124, "die Ruhe zählt ab dem Tag, an dem die Zeit um war");
        double day = 124.1;
        while (m.Next(life, day, 15, _ => true) == MyceliumTurn.None) day += 0.25;
        Assert.True(day - 124 is >= 13 and < 13.3, "nach 12,5 Tagen Ruhe, gezählt in ganzen Tagen");
        Assert.Equal(13.0, m.Rested, "so viele Tage hat es geruht");
        // kein Platz gefunden: noch einmal ruhen
        m.Bear(life, [], day, 0);
        Assert.True(m.Rested == 0 && m.Next(life, day, 15, _ => true) == MyceliumTurn.None && m.Next(life, day + 13, 15, _ => true) == MyceliumTurn.Bear, "ohne Platz beginnt die Ruhe von vorn");
    }

    [Test]
    public static void OnlyGoodDaysCountAndEachOnlyOnce()
    {
        var life = new MyceliumLife(30, 15);
        var m = new Mycelium { CountedTo = 200.4 };
        var asked = new List<double>();
        bool Good(double day) { asked.Add(day); return day % 2 < 1; } // jeder zweite Tag
        Assert.True(m.Next(life, 201.3, 15, Good) == MyceliumTurn.None && asked.Count == 0, "erst nach einem ganzen Tag");
        for (double now = 201.5; now < 220; now += 0.3) m.Next(life, now, 15, Good);
        Assert.True(asked.SequenceEqual(Enumerable.Range(200, 19).Select(d => d + 0.5)), "jeder Tag einmal, zu Mittag");
        Assert.True(m.Rested == asked.Count(d => d % 2 < 1), "gezählt sind nur die guten");
        Assert.True(m.Next(life, 230, 15, _ => false) == MyceliumTurn.None && m.Next(life, 280, 15, _ => false) == MyceliumTurn.None, "ein kalter oder trockener Boden trägt nichts");

        // lange niemand da: höchstens 50 Tage zählen nach
        var away = new Mycelium { CountedTo = 10 };
        int days = 0;
        Assert.True(away.Next(new(30, 60), 1000, 15, _ => { days++; return true; }) == MyceliumTurn.None && days == 50 && away.Rested == 50, "höchstens 50 Tage");
        Assert.True(new Mycelium { CountedTo = 10 }.Next(new(30, 19), 1000, 15, _ => true) == MyceliumTurn.Bear, "das reicht jeder Art");
    }

    [Test]
    public static void FrostKillsTheFruitButNotTheMycelium()
    {
        var life = new MyceliumLife(30, 12);
        var m = new Mycelium();
        m.Bear(life, [new(Spot)], 50, 0);
        Assert.True(m.Next(life, 51, 0, _ => true) == MyceliumTurn.None && m.Next(life, 51, -0.1, _ => true) == MyceliumTurn.Wither, "unter null vergehen sie");
        m.Wither(life, 51);
        Assert.True(m.CountedTo == 51 && m.Next(life, 63, 15, _ => true) == MyceliumTurn.Bear, "danach ruht es und trägt wieder");
        var tinder = MyceliumLife.Of(7, Kind("tinder_fungus"));
        m.Bear(tinder, [new(Spot)], 63, 0.9);
        Assert.True(m.Next(tinder, 1000, -30, _ => true) == MyceliumTurn.None, "der Zunderschwamm bleibt immer stehen");
    }

    [Test]
    public static void PickingTheLastOneStartsTheRestAtOnce()
    {
        var life = new MyceliumLife(30, 10);
        var m = new Mycelium();
        BlockPos a = Spot.Offset(1, 0, 0), b = Spot.Offset(0, 0, 3);
        m.Bear(life, [new(a), new(b)], 50, 0);
        Assert.True(!m.Picked(Spot, 52) && m.Picked(a, 52) && !m.Picked(a, 52), "nur, was hier steht");
        Assert.True(m.Next(life, 62.5, 15, _ => true) == MyceliumTurn.None && m.Fruits.Count == 1, "solange einer steht, ruht es nicht");
        Assert.True(m.Picked(b, 63) && m.CountedTo == 63 && m.Next(life, 72.9, 15, _ => true) == MyceliumTurn.None && m.Next(life, 73, 15, _ => true) == MyceliumTurn.Bear, "nach dem letzten beginnt die Ruhe");
    }

    [Test]
    public static void APlantedSpotTakesItsRunUpAndItsFlushes()
    {
        var kind = Kind("shiitake");
        foreach (double rest in new[] { 6, 10.3, 14.37, 19.9 }) // liegender Stamm: 27 Tage Anlauf, 5 Schübe
        {
            var life = new MyceliumLife(25, rest);
            var m = Mycelium.Planted(kind, Spot, MyceliumHost.LaidLog, life, 300, 27, 5);
            Assert.True(m.ByHand && m.Host == MyceliumHost.LaidLog && m.Kind == kind.Id && m.Fruits.Count == 0, "von Hand angelegt");
            Assert.True(m.Next(life, 326.9, 15, _ => true) == MyceliumTurn.None && m.Next(life, 327, 15, _ => true) == MyceliumTurn.Bear, $"nach 27 guten Tagen trägt es (Ruhe {rest})");
            double now = 327;
            for (int flush = 5; flush > 0; flush--)
            {
                m.Bear(life, [], now, 0);
                Assert.Equal(flush, m.FlushesLeft, "ohne Platz zählt der Schub nicht");
                m.Bear(life, [new(Spot)], now, 0);
                Assert.Equal(flush - 1, m.FlushesLeft, "ein Schub weniger");
                Assert.True(m.Picked(Spot, now += 3), "geerntet");
                if (flush > 1) while (m.Next(life, now, 15, _ => true) != MyceliumTurn.Bear) now++;
            }
            Assert.True(m.Next(life, now, 15, _ => true) == MyceliumTurn.Spent, "dann ist das Holz verbraucht");
        }
    }

    // ---------------- wohin sie kommen ----------------

    [Test]
    public static void GroundMushroomsStandAroundTheSpot()
    {
        // auf der Säule des Myzels ein Baum, der Boden wellig, hinter Z − 3 eine Schlucht
        static BlockPos? Top(int x, int z) => x == Spot.X ? null : new BlockPos(x, Spot.Y + (z < Spot.Z - 3 ? -9 : 7 + (x & 1)), z);
        var counts = new HashSet<int>();
        int far = 0;
        for (int i = 0; i < 400; i++)
        {
            var m = new Mycelium { Kind = Kind("bolete").Id, Pos = Spot, Flush = i };
            var fruits = Mycelium.FromGround(m.Roll(5), Spot, Top);
            Assert.True(fruits.SequenceEqual(Mycelium.FromGround(m.Roll(5), Spot, Top)), "gleicher Wurf, gleiche Pilze");
            Assert.True(fruits.All(f => System.Math.Abs(f.Pos.X - Spot.X) <= 7 && System.Math.Abs(f.Pos.Z - Spot.Z) <= 7 && f.Pos == Top(f.Pos.X, f.Pos.Z) && f.Pos.Z >= Spot.Z - 3 && f.Side == 0), "im Umkreis, auf der Oberfläche, nur wo Platz ist");
            Assert.True(fruits.Distinct().Count() == fruits.Count && fruits.Count <= 12, "keiner doppelt");
            counts.Add(fruits.Count);
            far = System.Math.Max(far, fruits.Select(f => System.Math.Abs(f.Pos.X - Spot.X)).DefaultIfEmpty().Max());
        }
        Assert.True(far == 7 && counts.Count >= 9, "ganz verschieden viele und bis an den Rand");
    }

    [Test]
    public static void TrunkMushroomsSitOnTheBark()
    {
        var seen = new HashSet<int>();
        for (int i = 0; i < 400; i++)
        {
            var m = new Mycelium { Kind = Kind("sulphur_shelf").Id, Pos = Spot, Flush = i };
            // Stamm von 69 bis 72, im Osten steht etwas daneben
            var fruits = Mycelium.FromTrunk(m.Roll(5), Spot, p => p.X == Spot.X && p.Z == Spot.Z && p.Y is >= 69 and <= 72, p => p.X != Spot.X + 1);
            Assert.True(fruits.Count <= 5 && fruits.Select(f => f.Pos).Distinct().Count() == fruits.Count, "höchstens fünf, keiner doppelt");
            foreach (var f in fruits)
            {
                var (dx, dz) = Facings.Dir(f.Side);
                Assert.True(f.Pos.Offset(dx, 0, dz) is var wood && wood.X == Spot.X && wood.Z == Spot.Z && wood.Y is >= 69 and <= 72, "die Seite zeigt zum Stamm");
                Assert.True(f.Pos.X != Spot.X + 1, "nur an freien Seiten");
                seen.Add(f.Side);
            }
        }
        Assert.Equal(3, seen.Count, "an allen drei freien Seiten");
    }
}
