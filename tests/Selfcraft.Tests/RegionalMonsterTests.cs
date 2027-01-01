using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Moorschlund, Dünenpflug, Firnstelzer, Borkenwicht, Blindkiemer, Urnenkriecher: wo und wann sie kommen, wie sie jagen und welche Schwäche sie haben.</summary>
public static class RegionalMonsterTests
{
    // ---------------- Wer erscheint wo und wann ----------------

    private static double ShareOf(EntityKind own, EntityKind usual, MonsterLand land, double days, int near = 0)
    {
        const int Rolls = 1000;
        return Enumerable.Range(0, Rolls).Count(i => RegionalMonsters.Choose(usual, land, days, near, (i + 0.5) / Rolls) == own) / (double)Rolls;
    }

    [Test]
    public static void EveryLandHasItsOwnMonsterButNotInTheFirstNights()
    {
        var lands = Enum.GetValues<MonsterLand>().Where(l => l != MonsterLand.None).ToArray();
        Assert.Equal(6, lands.Select(l => RegionalMonsters.KindOf(l)).Distinct().Count(), "je Gegend eine eigene Art");
        foreach (var land in lands)
        {
            var kind = RegionalMonsters.KindOf(land)!.Value;
            int first = RegionalMonsters.FirstDay(kind);
            Assert.True(first >= 5, $"{kind} kommt frühestens am 5. Tag ({first})");
            Assert.Equal(0.0, ShareOf(kind, EntityKind.Mudwalker, land, first - 0.1), $"{kind} vorher nicht");
            double share = ShareOf(kind, EntityKind.Mudwalker, land, first);
            Assert.True(share is > 0.3 and < 0.45, $"{kind}: {share:0.00} der Erscheinungen, die meisten bleiben die bekannten");
            Assert.Equal(0.0, ShareOf(kind, EntityKind.Mudwalker, land, 100, near: RegionalMonsters.MostTogether), $"nie mehr als {RegionalMonsters.MostTogether} {kind} beieinander");
            Assert.Equal(0.0, ShareOf(kind, EntityKind.Hulk, land, 100), "der Erzrücken bleibt der Erzrücken");
        }
        Assert.Equal(0.0, Enumerable.Range(0, 100).Count(i => RegionalMonsters.Choose(EntityKind.Mudwalker, MonsterLand.None, 100, 0, i / 100.0) != EntityKind.Mudwalker), "anderswo bleibt alles, wie es war");
    }

    [Test]
    public static void TheLandDecidesByClimateSwampAndForest()
    {
        Assert.Equal(MonsterLand.Marsh, RegionalMonsters.LandOf(ClimateZone.Temperate, 0.8, false, 1), "Sumpf geht vor Wald");
        Assert.Equal(MonsterLand.Marsh, RegionalMonsters.LandOf(ClimateZone.Desert, 0, true, 0), "auch ein Moortümpel");
        Assert.Equal(MonsterLand.Desert, RegionalMonsters.LandOf(ClimateZone.Desert, 0, false, 0), "Wüste");
        Assert.True(new[] { ClimateZone.Tundra, ClimateZone.Firn }.All(z => RegionalMonsters.LandOf(z, 0, false, 1) == MonsterLand.Snow), "Schnee");
        Assert.Equal(MonsterLand.Forest, RegionalMonsters.LandOf(ClimateZone.Temperate, 0, false, RegionalMonsters.DeepForest), "dichter Wald");
        Assert.Equal(MonsterLand.None, RegionalMonsters.LandOf(ClimateZone.Temperate, 0, false, RegionalMonsters.DeepForest - 0.1), "lichter Wald und Wiese");
    }

    /// <summary>Wer rennt, entkommt jedem Monster; und keines lässt sich anmerken, dass es schneller wäre als ein laufender Spieler.</summary>
    [Test]
    public static void RunningAwaySaves()
    {
        foreach (var def in NewMonsters.Defs)
        {
            Assert.True(def.RunSpeed < Creatures.Get(EntityKind.Scurrier).RunSpeed && def.RunSpeed < 4.6, $"{def.Name} läuft {def.RunSpeed}");
            Assert.True(def.StrikeLead >= 0.45 && def.StrikePause >= 2, $"{def.Name}: Ausholen {def.StrikeLead}, Pause {def.StrikePause}");
            Assert.True(def.Damage * 3 < 15, $"{def.Name}: Drei Treffer töten einen Gesunden ohne Rüstung nicht");
        }
    }

    // ---------------- Hilfen ----------------

    private static (bool Hidden, bool Stuck, bool Cracked, bool Hearing, bool WindingUp) Quirk(MonsterLightTests.Hall h, int id) =>
        h.Server.QuirkForTest(id) ?? throw new Exception("das Monster ist fort");

    private static float Health(MonsterLightTests.Hall h, int id) => h.Server.AnimalForTest(id)!.Value.Health;

    /// <summary>Der Spieler geht hin und her: Der Blindkiemer hört ihn.</summary>
    private static void Pace(MonsterLightTests.Hall h, double seconds, Func<bool>? until = null)
    {
        long start = h.Server.TickForTest;
        var home = h.Server.PositionForTest("Anna")!.Value;
        // Holt es aus, bleibt er stehen: Im Gleichtakt mit dem Pendeln wiche er sonst jedem Schlag seitlich aus
        int struck = h.Strikes;
        long still = 0;
        h.Until(() =>
        {
            double t = (h.Server.TickForTest - start) / (double)GameServer.TicksPerSecond;
            if (h.Strikes != struck) (struck, still) = (h.Strikes, h.Server.TickForTest + 14);
            if (h.Server.TickForTest >= still) h.A.SendMove(home with { Z = home.Z + System.Math.Sin(t * 4) * 0.8 }, 0, 0);
            return until?.Invoke() == true || t > seconds;
        }, "geht umher", (int)(seconds * 1000) + 3000);
        h.A.SendMove(home, 0, 0);
    }

    // ---------------- Moorschlund ----------------

    /// <summary>Er liegt still da, bis jemand nahe kommt; mit offenem Maul trifft ihn alles doppelt, und der Schlag mit der Zunge bleibt aus.</summary>
    [Test]
    public static void TheBogmawLiesInWaitAndIsWeakWithItsMouthOpen() => MonsterLightTests.Run(h =>
    {
        int id = h.Spawn(EntityKind.Bogmaw, 9, 0);
        var start = h.Monster(id).At;
        h.Watch(4, () => { });
        Assert.True(Quirk(h, id).Hidden && (h.Monster(id).At - start).Length < 0.3 && h.Hurts == 0, "aus der Ferne ist er nur eine Bülte");
        h.Go(4.5, 0);
        h.Until(() => h.Hurts > 0, "wer nahe kommt, den holt die Zunge");
        Assert.True(!Quirk(h, id).Hidden, "er ist wach");

        h.Until(() => Quirk(h, id).WindingUp, "er reißt das Maul auf");
        int hurts = h.Hurts;
        float before = Health(h, id);
        h.Server.HitFromAfarForTest("Anna", id, 1);
        Assert.True(System.Math.Abs(before - Health(h, id) - NewMonsters.WeakSpot) < 0.01, $"mit offenem Maul doppelt getroffen ({before - Health(h, id):0.0})");
        h.Watch(1.2, () => { });
        Assert.Equal(hurts, h.Hurts, "und die Zunge bleibt drin");
    });

    /// <summary>Wer beim Ausholen zur Seite geht, dem fährt die Zunge vorbei.</summary>
    [Test]
    public static void AStepAsideDodgesTheTongueAndTheLance() => MonsterLightTests.Run(h =>
    {
        foreach (var kind in new[] { EntityKind.Bogmaw, EntityKind.Rimestilt })
        {
            h.Go(0, 0);
            h.Clear();
            int id = h.Spawn(kind, 3, 0);
            for (int k = 0, late = 0; k < 2; k++)
            {
                h.Until(() => Quirk(h, id).WindingUp, $"{kind} holt aus");
                long began = h.Server.TickForTest;
                h.Watch(Creatures.Get(kind).StrikeLead - 0.25, () => { });
                var (at, me) = (h.Monster(id).At, h.Server.PositionForTest("Anna")!.Value);
                double x = me.X - at.X, z = me.Z - at.Z, n = System.Math.Sqrt(x * x + z * z);
                h.A.SendMove(new(me.X - z / n * 1.6, me.Y, me.Z + x / n * 1.6), 0, 0);
                h.Until(() => (h.Server.PositionForTest("Anna")!.Value - me).Length > 1, "der Schritt zur Seite kommt an");
                bool inTime = h.Server.TickForTest - began < (Creatures.Get(kind).StrikeLead - 0.05) * GameServer.TicksPerSecond;
                h.Watch(0.7, () => { });
                if (h.Hurts > 0 && !inTime && ++late < 8) // der Rechner hatte zu viel zu tun, der Schritt kam nach dem Schlag: noch einmal
                {
                    h.Clear();
                    h.Go(0, 0);
                    id = h.Spawn(kind, 3, 0);
                    k--;
                    continue;
                }
                Assert.Equal(0, h.Hurts, $"{kind} schlägt vorbei");
                if (kind == EntityKind.Rimestilt)
                {
                    Assert.True(Quirk(h, id).Stuck, "das Bein steckt im Boden");
                    float before = Health(h, id);
                    h.Server.HitFromAfarForTest("Anna", id, 1);
                    Assert.True(System.Math.Abs(before - Health(h, id) - NewMonsters.WeakSpot) < 0.01, "festgefahren trifft ihn alles doppelt");
                    var stuck = h.Monster(id).At;
                    h.Watch(1, () => { });
                    Assert.True((h.Monster(id).At - stuck).Length < 0.6, "er kommt nicht vom Fleck");
                    h.Until(() => !Quirk(h, id).Stuck, "dann ist er wieder frei", 5000);
                }
                h.Server.SetHealthForTest("Anna", 100);
            }
        }
    });

    /// <summary>Wer stehen bleibt, den trifft das Bein; dann steckt es nicht fest.</summary>
    [Test]
    public static void TheLanceHitsWhoeverStandsStill() => MonsterLightTests.Run(h =>
    {
        int id = h.Spawn(EntityKind.Rimestilt, 5, 0);
        h.Until(() => h.Hurts > 0, "der Stich trifft");
        Assert.True(!Quirk(h, id).Stuck, "getroffen: Er zieht das Bein gleich wieder heraus");
    });

    /// <summary>Wer ihm auf den Kopf tritt, sieht ihn erst auftauchen und dann ausholen: Der erste Schlag kommt nie ohne Warnung.</summary>
    [Test]
    public static void TheBogmawRisesBeforeItStrikes() => MonsterLightTests.Run(h =>
    {
        long came = h.Server.TickForTest;
        int id = h.Spawn(EntityKind.Bogmaw, 2.5, 0);
        h.Until(() => h.Strikes > 0, "er holt aus");
        long struck = h.Server.TickForTest;
        Assert.True(struck - came >= 0.6 * GameServer.TicksPerSecond, $"zwischen Auftauchen und Ausholen liegen {struck - came} Takte");
        h.Until(() => h.Hurts > 0, "die Zunge trifft");
        Assert.True(!Quirk(h, id).Hidden, "er liegt nicht mehr versteckt");
    });

    // ---------------- Dünenpflug ----------------

    /// <summary>Im Sand ist er schnell und nur am Grat zu treffen; auf Stein muss er laufen und ist verwundbarer.</summary>
    [Test]
    public static void TheDuneplowNeedsSand() => MonsterLightTests.Run(h =>
    {
        double Way(ushort floor)
        {
            const int r = MonsterLightTests.Hall.Half;
            h.Server.FillForTest(h.Feet.Offset(-r, -1, -r), h.Feet.Offset(r, -1, r), floor);
            int id = h.Spawn(EntityKind.Duneplow, 12, 0);
            h.Watch(0.7, () => { });
            Assert.Equal(floor == BlockIds.Sand, Quirk(h, id).Hidden, $"eingegraben auf {floor}");
            var from = h.Monster(id).At;
            h.Watch(1.5, () => { });
            double way = (h.Monster(id).At - from).Length;
            float before = Health(h, id);
            h.Server.HitFromAfarForTest("Anna", id, 1);
            double lost = before - Health(h, id);
            Assert.True(System.Math.Abs(lost - (floor == BlockIds.Sand ? 1 : NewMonsters.OnHardGround)) < 0.01, $"auf {floor} kostet ein Treffer {lost:0.0}");
            h.Server.SetHealthForTest("Anna", 100);
            h.Until(() => h.Hurts > 0, "er wirft einen um");
            Assert.True(!Quirk(h, id).Hidden, "zum Schlag kommt er heraus");
            h.Clear();
            return way;
        }
        double stone = Way(BlockIds.Stone), sand = Way(BlockIds.Sand);
        Assert.True(sand > stone * 1.5, $"im Sand viel schneller ({sand:0.0} statt {stone:0.0} Blöcke)");
        Assert.True(NewMonsters.Buried.Armor > Creatures.Get(EntityKind.Duneplow).Armor && NewMonsters.Buried.GuardLevel > Creatures.Get(EntityKind.Duneplow).GuardLevel, "im Sand schützt ihn der Boden");
    });

    // ---------------- Borkenwicht ----------------

    /// <summary>Solange man ihn ansieht, ist er ein Stumpf; dreht man sich um, kommt er.</summary>
    [Test]
    public static void TheStumplingOnlyMovesWhenNobodyLooks() => MonsterLightTests.Run(h =>
    {
        // Blick nach Osten: dorthin, wo er steht
        void Look(bool towards) => h.A.SendMove(h.At(0, 0), towards ? -MathF.PI / 2 : MathF.PI / 2, 0);
        Look(true);
        h.Watch(0.3, () => { });
        int id = h.Spawn(EntityKind.Stumpling, 10, 0);
        h.Watch(0.5, () => { });
        var at = h.Monster(id).At;
        h.Watch(3, () => { });
        Assert.True((h.Monster(id).At - at).Length < 0.3 && Quirk(h, id).Hidden, $"angesehen rührt er sich nicht ({(h.Monster(id).At - at).Length:0.0})");
        Look(false);
        h.Until(() => h.Distance(id) < 6, "weggesehen kommt er näher");
        Look(true);
        h.Watch(0.3, () => { });
        at = h.Monster(id).At;
        h.Watch(2, () => { });
        Assert.True((h.Monster(id).At - at).Length < 0.5, "wieder angesehen, wieder still");
        Look(false);
        h.Until(() => h.Hurts > 0, "im Rücken schlägt er zu");
    });

    /// <summary>Wer im Licht steht, um den schleicht er im Rücken herum; sieht man hin, steht da ein Stumpf.</summary>
    [Test]
    public static void TheStumplingFreezesInViewOfSomeoneInTheLightToo() => MonsterLightTests.Run(h =>
    {
        h.Set(1, 0, 0, BlockIds.Torch);
        h.A.SendMove(h.At(0, 0), -MathF.PI / 2, 0);
        h.Watch(0.3, () => { });
        int id = h.Spawn(EntityKind.Stumpling, 13, 0);
        var at = h.Monster(id).At;
        h.Watch(4, () => { });
        Assert.True((h.Monster(id).At - at).Length < 0.3 && Quirk(h, id).Hidden, "angesehen bleibt er stehen");
        h.A.SendMove(h.At(0, 0), MathF.PI / 2, 0);
        h.Until(() => h.Distance(id) < 11.5, "weggesehen kommt er näher");
        Assert.True(h.Hurts == 0 && h.Monster(id).Light <= Darkness.MaxLight, "aber nicht ins Licht");
    });

    /// <summary>Gegen ihn ist die Axt besser als das Schwert, das sonst mehr anrichtet.</summary>
    [Test]
    public static void AnAxeCutsDeepIntoTheStumpling() => MonsterLightTests.Run(h =>
    {
        double Cut(ushort weapon)
        {
            h.Hold(weapon);
            int id = h.Spawn(EntityKind.Stumpling, 1.6, 0);
            h.Until(() => h.A.Entities.ContainsKey(id), "zu sehen");
            float before = Health(h, id);
            h.Hit(id, 1.6, 0);
            double lost = before - Health(h, id);
            h.Clear();
            h.Watch(1.2, () => { });
            return lost;
        }
        var (axe, sword) = (Metals.Tool(Metal.Copper, MetalTool.Axe), Metals.Tool(Metal.Copper, MetalTool.Sword));
        double wood = Cut(axe), steel = Cut(sword);
        Assert.True(wood > steel * 1.2, $"Axt {wood:0.0}, Schwert {steel:0.0}");
    });

    // ---------------- Blindkiemer ----------------

    /// <summary>Er sieht nichts: Wer stillsteht oder schleicht, dem tut er nichts; wer geht, den findet er.</summary>
    [Test]
    public static void ThePalegillOnlyHears() => MonsterLightTests.Run(h =>
    {
        int id = h.Spawn(EntityKind.Palegill, 5, 0);
        h.Watch(8, () => { });
        Assert.True(h.Hurts == 0 && !Quirk(h, id).Hearing, "wer stillsteht, ist für ihn nicht da");
        long start = h.Server.TickForTest;
        h.Watch(3, () => h.A.SendMove(h.At(0, System.Math.Sin((h.Server.TickForTest - start) / 20.0) * 0.6), 0, 0, sneak: true));
        Assert.True(h.Hurts == 0 && !Quirk(h, id).Hearing, "wer schleicht, auch nicht");
        h.A.SendMove(h.At(0, 0), 0, 0);
        h.Clear(); // er ist inzwischen umhergestreift: Ein neuer steht wieder in Hörweite
        id = h.Spawn(EntityKind.Palegill, 5, 0);
        Pace(h, 14, () => h.Hurts > 0);
        Assert.True(h.Hurts > 0, "wer geht, den findet und beißt er");
        h.Watch(4, () => { });
        int hurts = h.Hurts;
        h.Watch(4, () => { });
        Assert.Equal(hurts, h.Hurts, "bleibt man still, verliert er einen wieder");
    });

    // ---------------- Urnenkriecher ----------------

    /// <summary>Eine Urne zwischen anderen, bis man ihr zu nahe kommt. Zwei stumpfe Schläge, und sie zerspringt.</summary>
    [Test]
    public static void TheUrnBreaksUnderBluntBlows() => MonsterLightTests.Run(h =>
    {
        int id = h.Spawn(EntityKind.Urnback, 7, 0);
        var at = h.Monster(id).At;
        h.Watch(3, () => { });
        Assert.True(Quirk(h, id).Hidden && (h.Monster(id).At - at).Length < 0.2, "aus der Ferne nur eine Urne");
        h.Go(4, 0);
        h.Until(() => h.Hurts > 0, "wer ihr nahe kommt, den zwickt sie");
        h.Hold(ItemIds.StoneClub);
        h.Hit(id, 5, 0);
        Assert.True(!Quirk(h, id).Cracked, "ein Schlag genügt nicht");
        h.Watch(1.2, () => { });
        if (h.Server.AnimalForTest(id) is not null) h.Hit(id, 5, 0);
        Assert.True(Quirk(h, id).Cracked, "der zweite lässt sie springen");
        var def = Creatures.Get(EntityKind.Urnback);
        float whole = Combat.Through(5, 1, def, DamageType.Slash), open = Combat.Through(5, 1, NewMonsters.Cracked, DamageType.Slash);
        Assert.True(open > whole * 3, $"danach schneidet auch eine Klinge ({whole:0.0} und {open:0.0})");
    });

    // ---------------- Licht ----------------

    /// <summary>
    /// Die drei, die auf ihr Opfer warten, statt es zu suchen, prüft diese Halle statt der MonsterLightTests: Im Licht der Fackel tun sie nichts, auch wenn man
    /// sich neben ihnen bewegt; ist sie fort, greifen sie an.
    /// </summary>
    [Test]
    public static void LightAlsoProtectsFromTheOnesThatLieInWait() => MonsterLightTests.Run(h =>
    {
        foreach (var kind in new[] { EntityKind.Bogmaw, EntityKind.Palegill, EntityKind.Urnback })
        {
            string who = Creatures.Get(kind).Name;
            h.Go(0, 0);
            h.Set(1, 0, 0, BlockIds.Torch);
            h.Clear();
            int id = h.Spawn(kind, 3, 0);
            h.Until(() => h.Monster(id).Light <= Darkness.MaxLight, $"{who} geht aus dem Licht", 6000);
            Pace(h, 5);
            Assert.True(h.Hurts == 0 && h.Strikes == 0 && h.Monster(id).Light <= Darkness.MaxLight, $"{who} bleibt draußen und schadet nicht ({h.Hurts} Treffer)");
            h.Set(1, 0, 0, BlockIds.Air);
            var at = h.Monster(id).At - h.At(0, 0);
            double far = System.Math.Sqrt(at.X * at.X + at.Z * at.Z), near = System.Math.Max(0, 1 - 2.2 / far);
            h.Go(at.X * near, at.Z * near);
            Pace(h, 12, () => h.Hurts > 0);
            Assert.True(h.Hurts > 0, $"{who} greift ohne Fackel an");
        }
    });

    /// <summary>Am Tag vergehen, die draußen leben; die unter der Erde nicht.</summary>
    [Test]
    public static void TheOnesFromOutsideFadeByDay()
    {
        Assert.True(NewMonsters.Defs.Where(d => d.Fades).Select(d => d.Kind).SequenceEqual([EntityKind.Bogmaw, EntityKind.Duneplow, EntityKind.Rimestilt, EntityKind.Stumpling]), "draußen");
        Assert.True(NewMonsters.Defs.All(d => d.Category == CreatureCategory.Monster && d.Drops.Any(x => x.Item == MonsterLoot.StuffOf(d.Kind) && x.Avg - x.Var > 0)), "jedes lässt seinen Stoff fallen");
    }
}
