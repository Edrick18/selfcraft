using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Dornspucker, Huscher und Erzrücken: wann sie kommen und wie sie angreifen. Dass sie das Licht meiden, prüfen die MonsterLightTests.</summary>
public static class MonsterKindsTests
{
    // ---------------- Wer erscheint wo und wann ----------------

    private static Dictionary<EntityKind, double> Shares(int sky, bool day, int y, double days, bool hulkNear = false)
    {
        const int Rolls = 1000;
        var count = new Dictionary<EntityKind, double>();
        for (int i = 0; i < Rolls; i++)
            if (MonsterNights.Pick(sky, day, y, days, hulkNear, (i + 0.5) / Rolls) is { } kind)
                count[kind] = count.GetValueOrDefault(kind) + 1.0 / Rolls;
        return count;
    }

    private static bool Are(Dictionary<EntityKind, double> shares, params (EntityKind Kind, double Share)[] expected) =>
        shares.Count == expected.Length && expected.All(e => System.Math.Abs(shares.GetValueOrDefault(e.Kind) - e.Share) < 0.002);

    [Test]
    public static void NewKindsJoinTheNightsOneAfterTheOther()
    {
        const int Ground = 115, Cave = 90, Deep = MonsterNights.HulkDepth;
        Assert.True(Are(Shares(15, false, Ground, 0), (EntityKind.Mudwalker, 1)), "die ersten Nächte gehören dem Schlickgänger");
        Assert.True(Are(Shares(15, false, Ground, MonsterNights.SpitterDays), (EntityKind.Spitter, 0.25), (EntityKind.Mudwalker, 0.75)), "dann kommt der Dornspucker dazu");
        Assert.True(Are(Shares(15, false, Ground, MonsterNights.ScurrierDays), (EntityKind.Spitter, 0.25), (EntityKind.Scurrier, 0.15), (EntityKind.Mudwalker, 0.6)), "dann die Huscher");
        Assert.True(Shares(15, true, Ground, 100).Count == 0, "am Tag erscheint draußen nichts");

        Assert.True(Are(Shares(0, true, Cave, 100), (EntityKind.Crawler, 1)), "in Höhlen am Tag nur Klüftlinge");
        Assert.True(Are(Shares(0, false, Cave, 100), (EntityKind.Crawler, 0.7), (EntityKind.Mudwalker, 0.3)), "nachts auch Schlickgänger");
        Assert.True(Are(Shares(0, true, Deep, 0), (EntityKind.Hulk, 0.2), (EntityKind.Crawler, 0.8)), "in der Tiefe wohnt der Erzrücken, vom ersten Tag an");
        Assert.True(!Shares(0, true, Deep + 1, 100).ContainsKey(EntityKind.Hulk), "weiter oben nicht");
        Assert.True(!Shares(0, true, Deep, 100, hulkNear: true).ContainsKey(EntityKind.Hulk), "nie zwei beieinander");
    }

    private static double Health(MonsterLightTests.Hall h) => h.A.Stats is { } stats ? stats.Health / stats.MaxHealth : 1;

    // ---------------- Dornspucker ----------------

    /// <summary>Er bleibt weg vom Spieler und schießt aus dem Abstand: Der Dorn fliegt sichtbar und verletzt.</summary>
    [Test]
    public static void TheSpitterKeepsItsDistanceAndShoots() => MonsterLightTests.Run(h =>
    {
        int id = h.Spawn(EntityKind.Spitter, 13, 0), thorns = 0;
        double near = 99, far = 0;
        h.Until(() => h.Hurts > 0, "der Dorn trifft");
        h.Watch(8, () =>
        {
            double d = h.Distance(id);
            (near, far) = (System.Math.Min(near, d), System.Math.Max(far, d));
            thorns = System.Math.Max(thorns, h.A.Entities.Values.Count(e => e.Kind == EntityKind.Projectile));
        });
        Assert.True(near > 5 && far < 13.5, $"er hält Abstand ({near:0.0} bis {far:0.0})");
        Assert.True(thorns > 0, "der Dorn ist im Flug zu sehen");
        Assert.True(h.Hurts is >= 3 and <= 5, $"etwa alle {2.6:0.0} s ein Schuss ({h.Hurts} Treffer)");

        // wer auf ihn zugeht, vor dem weicht er zurück
        var at = h.Monster(id).At;
        double x = at.X - h.At(0, 0).X, z = at.Z - h.At(0, 0).Z, n = System.Math.Sqrt(x * x + z * z);
        h.A.SendMove(h.At(x - x / n * 3, z - z / n * 3), 0, 0);
        h.Watch(2.2, () => { });
        Assert.True((h.Monster(id).At - at).Length > 1.5, "er weicht zurück");
    });

    /// <summary>Er zielt dorthin, wo man beim Schuss steht: Zwei Schritte zur Seite genügen. Was danebengeht, steckt in der Wand und gehört dem Finder.</summary>
    [Test]
    public static void AStepAsideDodgesTheThornAndItCanBeCollected() => MonsterLightTests.Run(h =>
    {
        h.Server.NoShotBreakForTest = true;
        int id = h.Spawn(EntityKind.Spitter, 9, 0), dodged = 0;
        while (dodged < 3)
        {
            h.Until(() => h.A.Entities.Values.Any(e => e.Kind == EntityKind.Projectile && e.Position.X - h.At(0, 0).X > 2), "ein Dorn fliegt"); // von Osten; die vorigen stecken im Westen
            double side = dodged % 2 == 0 ? 2.5 : 0;
            h.A.SendMove(h.At(0, side), 0, 0);
            h.Watch(1, () => { });
            h.Server.RemoveCreaturesNearForTest(h.At(0, 0), 0.01);
            Assert.Equal(0, h.Hurts, $"ausgewichen ({dodged + 1}. Dorn)");
            dodged++;
        }
        h.Server.RemoveCreatureForTest(id);
        var stuck = h.A.Entities.Values.First(e => e.Kind == EntityKind.Projectile);
        h.A.SendMove(new Vec3d(stuck.Position.X + 0.4, h.At(0, 0).Y, stuck.Position.Z), 0, 0);
        h.Until(() => Enumerable.Range(0, h.A.Inventory.Size).Any(i => h.A.Inventory[i].Id == ItemIds.Thorn), "aufgesammelt");
        Assert.True(Hunting.Projectiles.Single(p => p.Item == ItemIds.Thorn).Shot.Damage > Hunting.Of(ItemIds.StoneArrow)!.Damage, "vom Bogen taugt er mehr als ein Steinpfeil");
    });

    /// <summary>Beide stehen im Dunkeln, dazwischen liegt ein Streifen Licht: Darin welkt der Dorn. Ohne das Licht trifft er.</summary>
    [Test]
    public static void ThornsWitherInTheLight() => MonsterLightTests.Run(h =>
    {
        h.A.SendMove(h.At(-5, 0), 0, 0);
        h.Until(() => h.Server.PositionForTest("Anna") is { } p && (p - h.At(-5, 0)).Length < 0.01, "am Platz");
        foreach (int z in (int[])[5, -5]) h.Set(0, 0, z, BlockIds.Torch); // in der Mitte zwischen beiden Licht 9, bei beiden 4; auf beiden Seiten, sonst fliegt mancher Dorn im Bogen am Licht vorbei
        h.Spawn(EntityKind.Spitter, 5, 0);
        int shots = 0;
        h.Watch(9, () => shots = h.Strikes);
        Assert.True(shots >= 2, $"er schießt ({shots}-mal)");
        Assert.Equal(0, h.Hurts, "aber kein Dorn kommt durch das Licht");
        foreach (int z in (int[])[5, -5]) h.Set(0, 0, z, BlockIds.Air);
        h.Until(() => h.Hurts > 0, "ohne das Licht trifft er");
    });

    // ---------------- Huscher ----------------

    /// <summary>Er beißt, springt zurück, umkreist sein Opfer und kommt wieder.</summary>
    [Test]
    public static void TheScurrierBitesAndJumpsBack() => MonsterLightTests.Run(h =>
    {
        int id = h.Spawn(EntityKind.Scurrier, 8, 0);
        for (int bite = 1; bite <= 3; bite++)
        {
            int before = h.Hurts;
            h.Until(() => h.Hurts > before, $"{bite}. Biss");
            double far = 0;
            h.Watch(1.1, () => far = System.Math.Max(far, h.Distance(id)));
            Assert.True(far > 3, $"nach dem {bite}. Biss springt er zurück ({far:0.0})");
        }
        // drei Bisse zu 1,5 kosten ohne Rüstung drei Zehntel der 15 Leben, mehr nicht
        double cost = 3 * Creatures.Get(EntityKind.Scurrier).Damage / 15;
        Assert.True(System.Math.Abs(cost - 0.3) < 1e-6 && Health(h) > 1 - cost - 0.01, $"ein einzelner tötet niemanden (noch {Health(h) * 100:0} %)");
    });

    /// <summary>Sie kommen zu dritt. Fällt einer, stieben die anderen auseinander und kommen später wieder.</summary>
    [Test]
    public static void ThePackScattersWhenOneFalls() => MonsterLightTests.Run(h =>
    {
        Assert.True(h.Server.SpawnMonsterForTest(EntityKind.Scurrier, h.At(9, 0)), "die Meute erscheint");
        int[] Pack() => [.. h.A.Entities.Values.Where(e => e.Kind == EntityKind.Scurrier).Select(e => e.Id)];
        h.Until(() => Pack().Length == MonsterNights.PackSize, "zu dritt");
        h.Hold(ToolForms.Of(Metal.Steel, ToolForm.GreatAxe));
        var pack = Pack();
        h.Until(() => h.Hurts > 0, "sie greifen an");
        h.Server.MoveAnimalForTest(pack[0], h.At(1.2, 0));
        h.A.Attack(pack[0]);
        h.Until(() => !h.A.Entities.ContainsKey(pack[0]), "einer fällt");
        Assert.True(pack[1..].All(id => h.Monster(id) is { Fleeing: true, Target: null }), "die anderen erschrecken");
        int before = h.Hurts;
        h.Watch(3, () => { });
        Assert.Equal(before, h.Hurts, "so lange beißt keiner");
        Assert.True(pack[1..].All(id => h.Distance(id) > 7), "sie sind weit weg");
        h.Until(() => h.Hurts > before, "dann kommen sie wieder");
    });

    /// <summary>Auf der Flucht verlieren die Huscher den Spieler aus den Augen, finden aber zurück; steht er dann im Licht, vergessen sie ihn.</summary>
    [Test]
    public static void ThePackRemembersItsPreyButNotInTheLight() => MonsterLightTests.Run(h =>
    {
        void Scare()
        {
            Assert.True(h.Server.SpawnMonsterForTest(EntityKind.Scurrier, h.At(9, 0)), "die Meute erscheint");
            int[] Pack() => [.. h.A.Entities.Values.Where(e => e.Kind == EntityKind.Scurrier).Select(e => e.Id)];
            h.Until(() => Pack().Length == MonsterNights.PackSize, "zu dritt");
            int first = Pack()[0];
            h.Server.MoveAnimalForTest(first, h.At(1.2, 0));
            h.A.Attack(first);
            h.Until(() => !h.A.Entities.ContainsKey(first), "einer fällt");
        }

        h.Hold(ToolForms.Of(Metal.Steel, ToolForm.GreatAxe));
        Scare();
        var rest = h.A.Entities.Values.Where(e => e.Kind == EntityKind.Scurrier).Select(e => e.Id).ToArray();
        h.Until(() => rest.All(id => !h.Monster(id).Fleeing), "der Schreck ist vorbei");
        Assert.True(rest.Any(id => h.Distance(id) > 12), "sie sind weit gelaufen");
        h.Until(() => rest.All(id => h.Monster(id).Target is not null && h.Distance(id) < 8), "alle kehren zurück", 8000);
        h.Clear();
        h.Until(() => rest.All(id => !h.A.Entities.ContainsKey(id)), "Platz für die nächste Meute");

        Scare();
        h.Set(1, 0, 1, BlockIds.Torch);
        int hurts = h.Hurts;
        h.Watch(7, () => { });
        Assert.Equal(hurts, h.Hurts, "im Licht beißt keiner");
        Assert.True(h.A.Entities.Values.Where(e => e.Kind == EntityKind.Scurrier).All(e => h.Monster(e.Id).Target is null), "sie haben ihn vergessen");
    });

    // ---------------- Erzrücken ----------------

    /// <summary>Er holt lange aus, dann bebt der Boden: Wer im Umkreis steht, wird getroffen, wer springt oder im Licht steht, nicht.</summary>
    [Test]
    public static void TheHulkStompsAndAJumpInTimeSavesYou() => MonsterLightTests.Run(h =>
    {
        int id = h.Spawn(EntityKind.Hulk, 4, 0);
        void Winds(string what)
        {
            int before = h.Strikes;
            h.Until(() => h.Strikes > before, what);
        }

        // stehen geblieben: Das Beben trifft, aber erst nach dem Ausholen
        Winds("er holt aus");
        var start = DateTime.UtcNow;
        h.Until(() => h.Hurts > 0, "das Beben trifft");
        double lead = (DateTime.UtcNow - start).TotalSeconds;
        Assert.True(lead > AnimalMotion.QuakeLead - 0.25, $"Zeit zum Ausweichen: {lead:0.00} s");
        Assert.True(Health(h) < 0.85, $"es tut weh (noch {Health(h) * 100:0} %)");

        // im rechten Augenblick in der Luft
        int hurts = h.Hurts;
        Winds("er holt wieder aus");
        h.Watch(AnimalMotion.QuakeLead - 0.3, () => { });
        h.A.SendMove(h.At(0, 0) + new Vec3d(0, 1, 0), 0, 0);
        h.Watch(0.6, () => { });
        h.A.SendMove(h.At(0, 0), 0, 0);
        Assert.Equal(hurts, h.Hurts, "wer springt, dem tut es nichts");

        // Licht bricht das Ausholen ab
        Winds("er holt noch einmal aus");
        h.Set(1, 0, 0, BlockIds.Torch);
        h.Watch(1.5, () => { });
        Assert.Equal(hurts, h.Hurts, "im Licht tut es nichts");
        Assert.True(h.Monster(id).Target is null, "und er lässt ab");
    });

    /// <summary>Er passt nicht in einen engen Gang, und ein Treffer hält ihn nicht auf.</summary>
    [Test]
    public static void TheHulkIsTooWideForANarrowTunnelAndHitsDoNotStopIt() => MonsterLightTests.Run(h =>
    {
        // ein Gang, einen Block breit und fünf lang; der Spieler steht am Ende
        h.Server.FillForTest(h.Feet.Offset(1, 0, -3), h.Feet.Offset(5, MonsterLightTests.Hall.High - 1, 3), BlockIds.Stone);
        h.Server.FillForTest(h.Feet.Offset(1, 0, 0), h.Feet.Offset(5, 1, 0), BlockIds.Air);
        h.Server.FillForTest(h.Feet.Offset(-1, 0, -3), h.Feet.Offset(0, MonsterLightTests.Hall.High - 1, 3), BlockIds.Stone);
        h.Server.FillForTest(h.Feet, h.Feet.Offset(0, 1, 0), BlockIds.Air);
        int id = h.Spawn(EntityKind.Hulk, 10, 0);
        double near = 99;
        h.Watch(6, () => near = System.Math.Min(near, h.Distance(id)));
        Assert.True(near is > 5.9 and < 7.5 && h.Hurts == 0, $"er kommt nur bis vor den Gang ({near:0.0}, {h.Hurts} Treffer)");

        // Gegenprobe: Der Klüftling kommt hinein
        h.Server.RemoveCreatureForTest(id);
        h.Spawn(EntityKind.Crawler, 8, 0);
        h.Until(() => h.Hurts > 0, "der Klüftling kommt in den Gang");
        h.Clear();

        var def = Creatures.Get(EntityKind.Hulk);
        Assert.True(def.Stagger == 0 && def.Knock < 1 && Creatures.Get(EntityKind.Mudwalker) is { Stagger: > 0, Knock: > 1 }, "Treffer halten ihn nicht auf");
    });

    // ---------------- Vergehen im Tageslicht ----------------

    [Test]
    public static void WhatBelongsToTheNightFadesByDay()
    {
        var fades = Creatures.All.Where(c => c.Fades).Select(c => c.Kind).ToArray();
        Assert.True(fades.SequenceEqual([EntityKind.Mudwalker, EntityKind.Spitter, EntityKind.Scurrier, EntityKind.Bogmaw, EntityKind.Duneplow, EntityKind.Rimestilt, EntityKind.Stumpling]), string.Join(", ", fades));
    }

    // ---------------- Klänge ----------------

    /// <summary>Das Beben ist tief und lang, der Schuss kurz, der Huscher ruft hoch und der Erzrücken tief.</summary>
    [Test]
    public static void SoundsTellThemApart()
    {
        static double Crossings(float[] x) => Enumerable.Range(1, x.Length - 1).Count(i => x[i] >= 0 != x[i - 1] >= 0) / (double)x.Length;
        var (hulk, scurrier, spit, quake) = (Synth.Render(Sound.CallHulk, 0), Synth.Render(Sound.CallScurrier, 0), Synth.Render(Sound.ThornSpit, 0), Synth.Render(Sound.HulkQuake, 0));
        Assert.True(Crossings(scurrier) > 3 * Crossings(hulk), $"der Huscher ruft viel höher als der Erzrücken ({Crossings(scurrier):0.000}, {Crossings(hulk):0.000})");
        Assert.True(quake.Length > 2.5 * spit.Length, "das Beben rollt lange nach, der Schuss ist kurz");
        Assert.True(Sounds.Info(Sound.HulkQuake).Range > Sounds.Info(Sound.ThornSpit).Range, "das Beben hört man weiter");
    }
}
