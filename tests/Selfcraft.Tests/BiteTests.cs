using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Der Angriff der Tiere: Sie holen sichtbar aus und treffen nur, wer dann noch in Reichweite vor ihnen ist. Zahlen aus Vintage Story, gerechnet mit angehaltenem
/// Server (<see cref="BeastTests.Field"/>).
/// </summary>
public static class BiteTests
{
    /// <summary>Ein Wolf oder Keiler neben Anna; läuft, bis er ausholt, und gibt seine Nummer zurück.</summary>
    private static int UntilItSwings(BeastTests.Field f, EntityKind kind = EntityKind.Wolf)
    {
        f.Clear();
        int id = f.Put(kind, Livestock.Male, 3.5, 0, fed: 0.1);
        double waited = f.Run(12, _ => f.Server.SwingForTest(id) > 0);
        Assert.True(waited < 12, $"{Creatures.Get(kind).Name} holt aus");
        Assert.True(f.Unhurt, "beim Ausholen tut es noch nicht weh");
        return id;
    }

    private static double Lost(BeastTests.Field f) => f.Whole - f.Server.HealthForTest("Anna");

    [Test]
    public static void ABiteCanBeDodged() => BeastTests.Run(f =>
    {
        var def = Creatures.Get(EntityKind.Wolf);

        // Stehen bleiben: nach einer halben Sekunde sitzt der Biss, der nächste kommt eine ganze Runde nach dem ersten
        int wolf = UntilItSwings(f);
        double bitten = f.Run(2, _ => !f.Unhurt);
        Assert.True(System.Math.Abs(bitten - def.StrikeLead) < 0.11, $"er trifft nach {def.StrikeLead} s, waren {bitten:0.00}");
        Assert.True(System.Math.Abs(Lost(f) - def.Damage) < 0.1, $"der Biss kostet {def.Damage}, waren {Lost(f):0.0}");
        double again = bitten + f.Run(6, _ => f.Server.SwingForTest(wolf) > 0);
        Assert.True(again > def.StrikePause - 0.11, $"die Pause danach: {again:0.0} s");

        // Der Keiler steht beim Ausholen: Ein paar Schritte zurück oder zur Seite, und er stößt ins Leere
        foreach (var (what, away) in new[] { ("zurück", true), ("zur Seite", false) })
        {
            int boar = UntilItSwings(f, EntityKind.Pig);
            var stood = f.Beast(boar).At;
            var way = f.Person - stood;
            f.Walk(stood + (away ? way * (1 + 2 / way.Length) : new Vec3d(-way.Z, way.Y, way.X)));
            f.Run(Creatures.Get(EntityKind.Pig).StrikeLead + 0.1);
            Assert.True(f.Unhurt, $"{what}: ausgewichen, verloren {Lost(f):0.0}");
            Assert.True((f.Beast(boar).At - stood).Length < 1, "beim Ausholen läuft er nicht weiter");
        }

        // Der Wolf beißt im Lauf: Wer nur weggeht, den trifft es trotzdem, wer schon weiter weg ist, nicht
        foreach (var (what, pace, caught) in new[] { ("im Gehen", 4.3, true), ("fünf Blöcke weiter", 0.0, false) })
        {
            wolf = UntilItSwings(f);
            var way = f.Person - f.Beast(wolf).At;
            way = new Vec3d(way.X, 0, way.Z) * (1 / System.Math.Sqrt(way.X * way.X + way.Z * way.Z));
            var from = f.Person + (caught ? Vec3d.Zero : way * 5);
            f.Run(def.StrikeLead + 0.1, t => { f.Walk(from + way * (t * pace)); return false; });
            Assert.True(f.Unhurt != caught, $"{what}: verloren {Lost(f):0.0}");
        }
    });

    /// <summary>Wer in das Tier hineinläuft, ist vor seinem Maul nicht sicher, auch wenn er darin hin und her geht.</summary>
    [Test]
    public static void InsideTheAnimalYouAreBitten() => BeastTests.Run(f =>
    {
        foreach (var kind in new[] { EntityKind.Wolf, EntityKind.Bear })
        {
            f.Clear();
            int id = f.Put(kind, Livestock.Male, 3, 0, fed: 0.1);
            f.Run(6, _ => f.Server.SwingForTest(id) > 0);
            bool side = false;
            double waited = f.Run(4, _ =>
            {
                f.Walk(f.Beast(id).At + new Vec3d((side = !side) ? 0.1 : -0.1, 0, 0));
                return !f.Unhurt;
            });
            Assert.True(waited < 4, $"{Creatures.Get(kind).Name} beißt auch den, der in ihm steht");
        }
    });

    [Test]
    public static void WallsStopABiteAndGrassDoesNot() => BeastTests.Run(f =>
    {
        foreach (var (block, stops) in new[] { (BlockIds.Stone, true), (BlockIds.TallGrass, false) })
        {
            int wolf = UntilItSwings(f);
            // genau zwischen beide, zwei Blöcke hoch
            var from = f.Beast(wolf).At;
            var way = f.Person - from;
            f.Walk(from + way * (1.55 / way.Length));
            var middle = (from + way * (0.8 / way.Length)).ToBlockPos();
            f.Server.FillForTest(middle, middle.Offset(0, 1, 0), block);
            f.Run(0.7);
            Assert.True(f.Unhurt == stops, $"{BlockRegistry.Get(block).Name}: verloren {Lost(f):0.0}");
            f.Server.FillForTest(middle, middle.Offset(0, 1, 0), BlockIds.Air);
        }
    });

    /// <summary>Leben, Schaden und Zeiten von dort (wolf-male.json, bear-adult.json, pig-, sheep-, goat-, deer-adult.json); das Leben mal dem, was das Fell durchlässt.</summary>
    [Test]
    public static void AnimalsHitAsHardAsInVintageStory()
    {
        void Is(EntityKind kind, double damage, double lead, double pause, double thereLife)
        {
            var c = Creatures.Get(kind);
            Assert.True(c.Damage == (float)damage && c.StrikeLead == lead && c.StrikePause == pause, $"{c.Name}: {c.Damage} Schaden, {c.StrikeLead} s, {c.StrikePause} s");
            Assert.True(System.Math.Abs(c.Health - thereLife * (1 - c.Armor)) < 0.6, $"{c.Name}: {c.Health} Leben, dort {thereLife} ohne Rüstung");
        }
        Is(EntityKind.Wolf, 8, 0.5, 2.3, 14);
        Is(EntityKind.Bear, 12, 0.5, 2.3, 64);
        Is(EntityKind.Pig, 5, 0.3, 2.9, 15);
        Is(EntityKind.Sheep, 7.5, 0.8, 3.2, 19);
        Is(EntityKind.Goat, 7.5, 0.5, 3.2, 19);
        Is(EntityKind.Deer, 4, 0.5, 3.2, 10);

        CreatureDef brown = Breeds.Def(EntityKind.Bear, Breeds.Brown), black = Breeds.Def(EntityKind.Bear, Breeds.Black), polar = Breeds.Def(EntityKind.Bear, Breeds.Polar);
        Assert.True(System.Math.Abs(black.Damage - 10) < 0.1 && System.Math.Abs(polar.Damage - 16) < 0.1, $"Schwarzbär {black.Damage}, Eisbär {polar.Damage}");
        Assert.True(System.Math.Abs(black.Health / brown.Health - 44 / 64.0) < 0.01 && System.Math.Abs(polar.Health / brown.Health - 66 / 64.0) < 0.01, "ihr Leben im selben Verhältnis wie dort");
        Assert.True(black.Knock > brown.Knock && brown.Knock > polar.Knock, "den Schwarzbären wirft ein Treffer am weitesten zurück, den Eisbären gar nicht");
    }

    [Test]
    public static void HarderHitsPushFurther()
    {
        Assert.True(Combat.Shove(4) == 6 && System.Math.Abs(Combat.Shove(8) - 8.49) < 0.01 && Combat.Shove(12) == 10 && Combat.Shove(16) == 10, "Schlickgänger 6, Wolf 8,5, Bären höchstens 10");
        Assert.True(System.Math.Abs(Combat.Afloat(DamageType.Pierce, false) - 0.56) < 1e-9 && System.Math.Abs(Combat.Afloat(DamageType.Slash, false) - 0.112) < 1e-9
                    && System.Math.Abs(Combat.Afloat(DamageType.Slash, true) - 0.14) < 1e-9, "beim Schwimmen taugt nur ein Stich");
    }

    /// <summary>Die gezeichnete Bewegung läuft beim Ausholen so langsam, dass sie genau beim Treffer am Ziel ist, und danach ohne Sprung weiter.</summary>
    [Test]
    public static void TheMovementLandsWhenTheBiteDoes()
    {
        foreach (var strike in Enum.GetValues<StrikeKind>())
            foreach (double lead in new[] { 0.25, 0.4, 0.5, 0.8, 0.9 })
            {
                double hit = AnimalMotion.TimesOf(strike).Lead, before = -1;
                Assert.True(System.Math.Abs(AnimalMotion.Paced(strike, lead, lead) - hit) < 1e-6 && AnimalMotion.Paced(strike, 0, lead) == 0, $"{strike}: Treffer nach {lead} s");
                for (double t = 0; t < 2; t += 0.01)
                {
                    double at = AnimalMotion.Paced(strike, t, lead);
                    Assert.True(at > before && at - before < 0.05 + (before < 0 ? 1 : 0), $"{strike}: läuft ohne Sprung");
                    before = at;
                }
            }
        foreach (var c in Creatures.All.Where(c => c.Damage > 0 && !WaterCreatures.Is(c.Kind)))
            Assert.True(c.StrikePause >= c.StrikeLead + 0.6, $"{c.Name}: Der Schlag ist vorbei, bevor der nächste kommt");
    }
}
