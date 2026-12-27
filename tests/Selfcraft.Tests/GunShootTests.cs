using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Schusswaffen auf dem Server: Laden in Schritten, Schuss, Regen und Wasser, was der Schuss trifft und wen er aufschreckt, und die Werte im Vergleich.</summary>
public static class GunShootTests
{
    private const double East = HuntTests.East;

    private static ItemStack Loaded(ushort gun, ushort ammo) => Hunting.WithLoad(new ItemStack(gun, 1), ammo, 1);

    private static void Hold(this HuntTests.Field f, ItemStack gun)
    {
        f.A.SelectSlot(0);
        f.Server.SetSlotForTest("Anna", 0, gun);
        Assert.Eventually(() => Assert.Placed(f.A.Inventory[0], gun) && f.A.Inventory.Selected == 0, f.Pump, "in der Hand");
    }

    private static bool Heard(this HuntTests.Field f, string text) => f.Events.Any(e => e is ClientEvent.Chat c && c.Text.Contains(text));

    private static GunShotMsg[] Fired(this HuntTests.Field f) => [.. f.Events.OfType<ClientEvent.GunFired>().Select(e => e.Shot)];

    private static (Vec3d At, ushort Block)[] Hits(this HuntTests.Field f) => [.. f.Events.OfType<ClientEvent.BulletsHit>().SelectMany(e => e.Hits)];

    // ---------------- Laden ----------------

    [Test]
    public static void LoadingGoesStepByStepAndKeepsWhatIsDone() => HuntTests.Run(f =>
    {
        f.Give(1, ItemIds.LeadBall, 3);
        f.Hold(new ItemStack(ItemIds.Musket, 1));
        f.A.Gun(GunAct.Load);
        Assert.Eventually(() => f.Heard("Es fehlt Schwarzpulver"), f.Pump, "ohne Pulver geht es nicht");
        f.Give(2, ItemIds.Gunpowder, 4);

        var stats = GunStats.Of(GunBuild.Standard(ItemIds.Musket))!;
        f.A.Gun(GunAct.Load);
        f.Wait(stats.StepSeconds(LoadStep.Powder) * 0.5);
        Assert.True(Muzzle.Stage(f.A.Inventory[0]) == Muzzle.Empty && f.Count(ItemIds.Gunpowder) == 4, "das Pulver ist noch nicht drin");
        Assert.Eventually(() => Muzzle.Stage(f.A.Inventory[0]) == Muzzle.Powdered && f.Count(ItemIds.Gunpowder) == 3, f.Pump, "Pulver im Lauf");
        f.A.Gun(GunAct.Stop);
        f.Wait(stats.StepSeconds(LoadStep.Ball) + 0.4);
        Assert.True(Muzzle.Stage(f.A.Inventory[0]) == Muzzle.Powdered && f.Count(ItemIds.LeadBall) == 3, "losgelassen: es bleibt beim Pulver");
        f.A.Gun(GunAct.Fire, East, 0);
        f.Wait(0.4);
        Assert.True(f.Fired().Length == 0, "halb geladen schießt nicht");

        // weglegen und weiter, wo man war
        var half = f.A.Inventory[0];
        f.A.SelectSlot(5);
        f.Wait(0.2);
        f.A.SelectSlot(0);
        f.A.Gun(GunAct.Load);
        Assert.Eventually(() => Muzzle.Stage(f.A.Inventory[0]) == Muzzle.Balled && f.Count(ItemIds.LeadBall) == 2, f.Pump, "die Kugel sitzt");
        Assert.Eventually(() => Hunting.Loaded(f.A.Inventory[0]) == (ItemIds.LeadBall, 1) && Muzzle.Stage(f.A.Inventory[0]) == Muzzle.Empty, f.Pump, "festgestoßen, schussbereit");
        Assert.True(half.Id == ItemIds.Musket && f.Count(ItemIds.Gunpowder) == 3, "das Pulver zählt nur einmal");
        f.Wait(1);
        Assert.True(f.Count(ItemIds.LeadBall) == 2 && f.Fired().Length == 0, "eine volle Waffe lädt nicht weiter");
    });

    [Test]
    public static void PaperCartridgesAreFasterAndForeignAmmoIsRefused() => HuntTests.Run(f =>
    {
        f.Give(1, ItemIds.LeadBall, 3);
        f.Give(2, ItemIds.Gunpowder, 3);
        f.Hold(new ItemStack(ItemIds.FlintPistol, 1));
        f.A.Gun(GunAct.Load);
        Assert.Eventually(() => f.Heard("kleine Bleikugeln"), f.Pump, "die große Kugel passt nicht in die Pistole");
        Assert.True(f.A.Inventory[0] == new ItemStack(ItemIds.FlintPistol, 1) && f.Count(ItemIds.LeadBall) == 3 && f.Count(ItemIds.Gunpowder) == 3, "nichts verbraucht");
        f.Give(3, ItemIds.SmallCartridge, 2);
        f.A.Gun(GunAct.Load);
        Assert.Eventually(() => Hunting.Loaded(f.A.Inventory[0]) == (ItemIds.SmallBall, 1), f.Pump, "aus der Patrone kommt die kleine Kugel");
        Assert.True(f.Count(ItemIds.SmallCartridge) == 1 && f.Count(ItemIds.Gunpowder) == 3, "eine Patrone, kein loses Pulver");
    });

    [Test]
    public static void LoadedGunSurvivesSaving()
    {
        var gun = Loaded(ItemIds.FlintRifle, ItemIds.LeadBall) with { Data = 9 };
        var half = Muzzle.WithStage(new ItemStack(ItemIds.Matchlock, 1), Muzzle.Balled, ItemIds.LeadBall);
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            for (int run = 0; run < 2; run++)
            {
                using var server = new GameServer(new ServerOptions { WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 1, SpawnCreatures = false });
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                if (run == 0)
                {
                    server.SetSlotForTest("Anna", 0, gun);
                    server.SetSlotForTest("Anna", 1, half);
                }
                Assert.Eventually(() => a.Inventory[0] == gun && a.Inventory[1] == half, () => a.Poll(_ => { }), run == 0 ? "im Gepäck" : "beide wie vorher aus dem Spielstand");
                Assert.True(Hunting.Loaded(a.Inventory[0]) == (ItemIds.LeadBall, 1) && Muzzle.Stage(a.Inventory[1]) == Muzzle.Balled, "geladen und halb geladen");
                server.SaveForTest();
            }
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { /* der Server hält vielleicht noch eine Datei */ }
        }
    }

    // ---------------- Schuss ----------------

    [Test]
    public static void ShotFliesFastAndBreaksNothing() => HuntTests.Run(f =>
    {
        f.Server.NoSpreadForTest = true;
        f.Wall(9, Glazing.Block);
        f.Hold(Loaded(ItemIds.Musket, ItemIds.LeadBall));
        f.A.Gun(GunAct.Aim);
        f.Wait(0.7);
        f.A.Gun(GunAct.Fire, East, 0.02);
        Assert.Eventually(() => f.Events.Any(e => e is ClientEvent.GunLit), f.Pump, "erst zündet die Pfanne");
        Assert.Eventually(() => f.Fired().Length == 1, f.Pump, "Schuss");
        // Die Reihenfolge zählt, nicht die Uhr: Auf einem vollen Rechner kommt manchmal beides mit einem Mal an
        Assert.True(f.Events.FindIndex(e => e is ClientEvent.GunLit) < f.Events.FindIndex(e => e is ClientEvent.GunFired), "der Schuss fällt einen Augenblick später");
        var shot = f.Fired()[0];
        Assert.True(shot.Player == f.A.PlayerId && shot.Gun == ItemIds.Musket && shot.Paths.Length == 1 && shot.Speed > 60 && shot.Smoke > 0, "Blitz, Rauch und Bahn gemeldet");
        Assert.Eventually(() => f.Hits().Length == 1, f.Pump, "Einschlag");
        var (at, block) = f.Hits()[0];
        Assert.True(block == Glazing.Block && System.Math.Abs(at.X - (f.Feet.X + 9)) < 0.05, "an der Scheibe");
        f.Wait(0.3);
        Assert.Equal(Glazing.Block, f.A.World.GetBlock(f.Feet.Offset(9, 1, 0)), "die Scheibe bleibt ganz");
        Assert.Eventually(() => f.A.Inventory[0] == new ItemStack(ItemIds.Musket, 1, 1), f.Pump, "leer und einmal abgenutzt");
        Assert.True(f.Server.BulletsForTest == 0 && f.Shots().Length == 0, "nichts bleibt liegen");
        f.A.Gun(GunAct.Fire, East, 0.02);
        f.Wait(0.5);
        Assert.True(f.Fired().Length == 1, "leer schießt sie nicht");
    });

    [Test]
    public static void BallHurtsTheAnimalOnce() => HuntTests.Run(f =>
    {
        f.Server.NoSpreadForTest = true;
        foreach (var (gun, ammo) in new[] { (ItemIds.Musket, ItemIds.LeadBall), (ItemIds.Blunderbuss, ItemIds.LeadShot) })
        {
            f.Hold(Loaded(gun, ammo));
            var at = f.Feet.Offset(4, 0, 0);
            int bear = f.Server.SpawnWildForTest(EntityKind.Bear, new Vec3d(at.X + 0.5, at.Y, at.Z + 0.5));
            Assert.Eventually(() => f.A.Entities.ContainsKey(bear), f.Pump, "Bär zu sehen");
            float before = f.Server.CreatureStateForTest(bear)!.Value.Health;
            (double Yaw, double Pitch) Look()
            {
                var d = f.A.Entities[bear].Position + new Vec3d(0, 0.8, 0) - (f.A.StartPosition + new Vec3d(0, 1.52, 0));
                return (System.Math.Atan2(-d.X, -d.Z), System.Math.Atan2(d.Y, System.Math.Sqrt(d.X * d.X + d.Z * d.Z)));
            }
            f.A.Gun(GunAct.Fire, Look().Yaw, Look().Pitch);
            // Es gilt der Blick in dem Augenblick, in dem der Schuss fällt: Man folgt dem Tier, während die Pfanne zündet
            Assert.Eventually(() => f.Fired().Length == 1, () =>
            {
                f.Pump();
                if (f.A.Entities.ContainsKey(bear)) f.A.SendMove(f.A.StartPosition, (float)Look().Yaw, (float)Look().Pitch);
            }, "Schuss");
            Assert.Eventually(() => f.Server.CreatureStateForTest(bear) is not { } now || now.Health < before, f.Pump, "getroffen");
            var shot = GunStats.Of(GunBuild.Standard(gun))!.Shot(Calibers.Of(ammo)!);
            float want = shot.Pellets * Combat.Through(shot.Damage, shot.Level, Creatures.Get(EntityKind.Bear), DamageType.Pierce);
            if (f.Server.CreatureStateForTest(bear) is { } after)
                Assert.True(System.Math.Abs(before - after.Health - want) < 0.05, $"{GunItems.Of(gun)!.Name}: {want} Schaden erwartet, {before - after.Health} gemessen");
            else Assert.True(want >= before, "tot nur, wenn der Schaden reicht");
            f.Server.RemoveCreaturesNearForTest(f.A.StartPosition, 60);
            Assert.Eventually(() => f.Hits().Any(h => h.Block == 0), f.Pump, "Treffer gemeldet");
            f.Events.Clear();
            f.Wait(0.7); // Pause zwischen zwei Schüssen
        }
    });

    [Test]
    public static void BayonetStabsHarderThanTheButt() => HuntTests.Run(f =>
    {
        float Blow(ItemStack held)
        {
            f.Hold(held);
            int pig = f.Server.SpawnWildForTest(EntityKind.Bear, f.A.StartPosition + new Vec3d(2, 0, 0));
            Assert.Eventually(() => f.A.Entities.ContainsKey(pig), f.Pump, "steht da");
            float before = f.Server.CreatureStateForTest(pig)!.Value.Health;
            f.A.Attack(pig);
            Assert.Eventually(() => f.Server.CreatureStateForTest(pig)!.Value.Health < before, f.Pump, "getroffen");
            float hit = before - f.Server.CreatureStateForTest(pig)!.Value.Health;
            f.Server.RemoveCreaturesNearForTest(f.A.StartPosition, 60);
            f.Wait(1.2);
            return hit;
        }
        float butt = Blow(new ItemStack(ItemIds.Musket, 1)), blade = Blow(f.Server.GunForTest(ItemIds.Musket, new ItemStack(ItemIds.Bayonet, 1)));
        Assert.True(blade > butt * 3, $"Kolben {butt}, Bajonett {blade}");
    });

    [Test]
    public static void RainAndWaterRefuseTheShot() => HuntTests.Run(f =>
    {
        TestSite.ClearSky(f.Server, f.A, f.Feet, f.Pump); // ein Baum am Startpunkt hielte den Regen ab
        var gun = Loaded(ItemIds.HandCannon, ItemIds.LeadBall);
        f.Hold(gun);
        f.A.SendChat("/wetter regen");
        Assert.Eventually(() => f.A.Weather.Raining, f.Pump, "es regnet");
        f.A.Gun(GunAct.Fire, East, 0);
        Assert.Eventually(() => f.Heard("Zündpulver ist nass"), f.Pump, "kein Schuss im Regen");
        f.Wait(0.8);
        Assert.True(f.Fired().Length == 0 && f.A.Inventory[0] == gun, "sie bleibt geladen");
        // unter einem Dach geht es
        var roof = new List<(BlockPos, ushort)>();
        for (int dx = -1; dx <= 1; dx++) for (int dz = -1; dz <= 1; dz++) roof.Add((f.Feet.Offset(dx, 3, dz), BlockIds.Planks));
        f.Server.SetBlocks([.. roof]);
        f.A.Gun(GunAct.Fire, East, 0);
        Assert.Eventually(() => f.Fired().Length == 1, f.Pump, "unter dem Dach fällt der Schuss");
        // unter Wasser nicht, auch bei klarem Himmel
        f.Wait(2.1);
        f.Hold(gun);
        f.Server.SetBlocks((f.Feet.Offset(0, 1, 0), BlockIds.Water), (f.Feet, BlockIds.Water));
        f.A.Gun(GunAct.Fire, East, 0);
        Assert.Eventually(() => f.Heard("Unter Wasser"), f.Pump, "unter Wasser zündet nichts");
        Assert.True(f.Fired().Length == 1 && f.A.Inventory[0] == gun, "geladen wie zuvor");
    });

    [Test]
    public static void SwitchingAwayStopsTheShotAndOnlyPvpHurtsPlayers() => HuntTests.Run(f =>
    {
        f.Server.NoSpreadForTest = true;
        var gun = Loaded(ItemIds.HandCannon, ItemIds.LeadBall);
        f.Hold(gun);
        f.A.Gun(GunAct.Fire, East, 0);
        Assert.Eventually(() => f.Events.Any(e => e is ClientEvent.GunLit), f.Pump, "die Lunte zündet");
        f.A.SelectSlot(4);
        f.Wait(1);
        Assert.True(f.Fired().Length == 0 && f.A.Inventory[0] == gun, "weggesteckt: kein Schuss, noch geladen");

        using var b = GameClient.Connect("127.0.0.1", f.Server.Port, "Bernd", TimeSpan.FromSeconds(10));
        Assert.Eventually(() => f.A.OthersHeld.ContainsKey(b.PlayerId) || f.Events.Any(e => e is ClientEvent.PlayerJoined), () => { f.Pump(); b.Poll(_ => { }); }, "Bernd ist da");
        b.SendMove(f.Feet.Offset(3, 0, 0).Center - new Vec3d(0, 0.5, 0), 0, 0);
        f.Wait(0.4);
        var seen = new List<ClientEvent>();
        float before = b.Stats?.Health ?? 0;
        f.Wall(9, BlockIds.Planks);
        f.Server.RunCommand("pvp aus");
        f.A.SelectSlot(0);
        f.Wait(0.2);
        f.A.Gun(GunAct.Fire, East, 0);
        Assert.Eventually(() => f.Hits().Length == 1 && seen.OfType<ClientEvent.GunFired>().Any(), () => { f.Pump(); b.Poll(seen.Add); }, "Bernd sieht den Schuss, die Kugel fliegt an ihm vorbei");
        Assert.True(f.Hits()[0].Block == BlockIds.Planks && b.Stats!.Health >= before && !b.IsDead, "bei /pvp aus bleiben Mitspieler heil");

        f.Server.RunCommand("pvp an");
        f.Hold(Loaded(ItemIds.HandCannon, ItemIds.LeadBall));
        f.Wait(2);
        f.A.Gun(GunAct.Fire, East, 0);
        Assert.Eventually(() => b.Stats!.Health < before, () => { f.Pump(); b.Poll(seen.Add); }, "bei /pvp an trifft die Kugel");
    });

    // ---------------- Wer es hört ----------------

    [Test]
    public static void AnimalsFleeAndFewMonstersCome() => HuntTests.Run(f =>
    {
        f.Hold(Loaded(ItemIds.Musket, ItemIds.LeadBall));
        var sheep = Enumerable.Range(0, 2).Select(i => f.Server.SpawnWildForTest(EntityKind.Sheep, f.A.StartPosition + new Vec3d(9, 0.1, i * 3 - 1.5))).ToArray();
        Assert.Eventually(() => sheep.All(f.A.Entities.ContainsKey), f.Pump, "Schafe zu sehen");
        double Far(int id) => f.A.Entities.TryGetValue(id, out var e) ? (e.Position - f.A.StartPosition).Length : 99;
        var before = sheep.Select(Far).ToArray();
        f.A.Gun(GunAct.Fire, East + System.Math.PI, 0.6); // in die andere Richtung, in den Himmel
        Assert.Eventually(() => f.Fired().Length == 1, f.Pump, "Schuss");
        Assert.True(sheep.All(id => f.Server.FleeingForTest(id)), "alle hören ihn");
        f.Wait(2);
        Assert.True(sheep.Select(Far).Zip(before).Any(x => x.First > x.Second + 2), "und laufen davon");
    });

    [Test]
    public static void OnlyTwoMonstersComeToLook() => HuntTests.Run(f =>
    {
        f.A.SendChat("/zeit nacht");
        // weit genug weg, dass sie den Spieler nicht von selbst bemerken (16 Blöcke), nah genug, um den Schuss zu hören
        var blocks = new List<(BlockPos, ushort)>();
        for (int dx = 19; dx <= 27; dx++)
        for (int dz = -5; dz <= 5; dz++)
        for (int dy = -1; dy <= 3; dy++) blocks.Add((f.Feet.Offset(dx, dy, dz), dy < 0 ? BlockIds.Stone : BlockIds.Air));
        f.Server.SetBlocks([.. blocks]);
        int there = 0;
        foreach (int dz in new[] { -4, -2, 0, 2, 4 })
            if (f.Server.SpawnMonsterForTest(EntityKind.Mudwalker, f.Feet.Offset(24, 0, dz).Center - new Vec3d(0, 0.49, 0))) there++;
        Assert.True(there >= 4, $"nur {there} Monster stehen da");
        var start = f.Server.CreaturesNearForTest(f.A.StartPosition, 40);
        double Near((EntityKind Kind, Vec3d At)[] all) => all.Min(c => (c.At - f.A.StartPosition).Length);
        double before = Near(start);
        for (int shot = 0; shot < 2; shot++)
        {
            f.Hold(Loaded(ItemIds.Musket, ItemIds.LeadBall));
            f.A.Gun(GunAct.Fire, East + System.Math.PI, 0.6);
            Assert.Eventually(() => f.Fired().Length == shot + 1, f.Pump, "Schuss");
            f.Wait(0.8);
            Assert.Equal(2, f.Server.CuriousForTest, "zwei kommen, auch beim zweiten Schuss nicht mehr");
        }
        Assert.Eventually(() => Near(f.Server.CreaturesNearForTest(f.A.StartPosition, 40)) < before - 2, f.Pump, "und nähern sich");
    });

    // ---------------- Werte ----------------

    /// <summary>Schaden je Sekunde bei Dauerfeuer: Bogen und Armbrust mit der besten Munition ihrer Zeit, Schusswaffen mit allem Laden und Anlegen.</summary>
    [Test]
    public static void GunsHitHardButBowsKeepUp()
    {
        var rows = Hunting.PowerTable().ToList();
        foreach (var r in rows) Console.WriteLine($"| {r.Name} | {r.Epoch} | {r.Damage:0.0} | {r.Shots} | {r.Seconds:0.0} | {r.PerSecond:0.00} |"); // Tabelle im Bauplan
        foreach (var epoch in new[] { Epoch.Iron, Epoch.Mechanics })
        {
            var guns = rows.Where(r => r.Epoch == epoch && r.Gun).ToList();
            var bows = rows.Where(r => r.Epoch == epoch && !r.Gun).ToList();
            Assert.True(guns.Count > 0 && bows.Count > 0, "beides gibt es in dieser Zeit");
            Assert.True(guns.Max(g => g.Damage) > bows.Max(b => b.Damage), $"{epoch}: ein Schuss trifft härter als jeder Pfeil");
            Assert.True(guns.Max(g => g.PerSecond) < bows.Max(b => b.PerSecond), $"{epoch}: auf Dauer schafft der Bogen mehr");
            Assert.True(guns.Min(g => g.PerSecond) > bows.Max(b => b.PerSecond) * 0.25, $"{epoch}: keine Schusswaffe ist nutzlos");
        }
    }
}
