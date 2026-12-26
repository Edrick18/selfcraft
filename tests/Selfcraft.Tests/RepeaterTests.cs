using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Waffen mit Patronen auf dem Server: Trommel und Kipplauf, Röhre, Dauerfeuer, leere Hülsen am Boden und wieder geladen, Schalldämpfer, Lampe.
/// </summary>
public static class RepeaterTests
{
    private const double East = HuntTests.East, West = East + System.Math.PI;

    private const ushort Pistol = ItemIds.PistolCase + 1, Rifle = ItemIds.RifleCase + 1, Revolver = ItemIds.RevolverCase + 1, Lever = ItemIds.LeverCase + 1;

    private static ItemStack Armed(this HuntTests.Field f, ushort gun, ushort round, int count, params ushort[] parts) =>
        GunState.WithLoad(f.Server.GunForTest(gun, [.. parts.Select(p => new ItemStack(p, 1))]), round, count);

    private static void Hold(this HuntTests.Field f, ItemStack stack)
    {
        f.A.SelectSlot(0);
        f.Server.SetSlotForTest("Anna", 0, stack);
        Assert.Eventually(() => Assert.Placed(f.A.Inventory[0], stack) && f.A.Inventory.Selected == 0, f.Pump, "in der Hand");
    }

    private static int Fired(this HuntTests.Field f) => f.Events.Count(e => e is ClientEvent.GunFired);

    /// <summary>So viele Hülsen liegen herum oder fliegen gerade, und auf wie vielen Haufen.</summary>
    private static (int Count, int Piles) Cases(this HuntTests.Field f, ushort brass)
    {
        var all = f.Server.LooseStacksForTest().Where(s => s.Id == brass).ToList();
        return (all.Sum(s => s.Count), all.Count);
    }

    private static void Shoot(this HuntTests.Field f, double yaw = East, double pitch = 0.4)
    {
        int before = f.Fired();
        f.A.Gun(GunAct.Fire, yaw, pitch);
        Assert.Eventually(() => f.Fired() == before + 1, f.Pump, "Schuss");
        f.Wait(GunItems.Of(f.A.Inventory[0].Id)!.Cooldown + 0.1);
    }

    // ---------------- Trommel und Kipplauf ----------------

    [Test]
    public static void TheCylinderFillsRoundByRoundAndKeepsItsCases() => HuntTests.Run(f =>
    {
        f.Give(1, Revolver, 9);
        f.Hold(new ItemStack(ItemIds.Revolver, 1));
        f.A.Gun(GunAct.Load);
        Assert.Eventually(() => GunState.Loaded(f.A.Inventory[0]) == (Revolver, 3), f.Pump, "drei Kammern");
        f.A.Gun(GunAct.Stop);
        f.Wait(1);
        Assert.True(GunState.Loaded(f.A.Inventory[0]) == (Revolver, 3) && f.Count(Revolver) == 6, "abgebrochen: drei bleiben drin");
        f.Shoot();
        f.Shoot();
        Assert.True(GunState.Loaded(f.A.Inventory[0]) == (Revolver, 1) && GunState.Spent(f.A.Inventory[0]) == 2 && f.Cases(ItemIds.RevolverCase).Count == 0, "die Hülsen bleiben in der Trommel");
        f.A.Gun(GunAct.Load);
        Assert.Eventually(() => f.Events.Any(e => e is ClientEvent.GunCases { Case: ItemIds.RevolverCase, Count: 2 }), f.Pump, "beim Öffnen fallen beide heraus");
        Assert.Eventually(() => GunState.Loaded(f.A.Inventory[0]) == (Revolver, 6) && f.Count(Revolver) == 1, f.Pump, "voll");
        Assert.True(GunState.Spent(f.A.Inventory[0]) == 0, "keine Hülse mehr darin");
        Assert.Eventually(() => f.Count(ItemIds.RevolverCase) + f.Cases(ItemIds.RevolverCase).Count == 2, f.Pump, "sie liegen am Boden oder sind schon aufgehoben");
        // entladen gibt alles zurück, auch halb leer geschossen
        f.Shoot();
        f.A.Gun(GunAct.Unload);
        Assert.Eventually(() => f.A.Inventory[0] is { Id: ItemIds.Revolver, Extra: 0 }, f.Pump, "leer");
        Assert.True(f.Count(Revolver) == 6, "fünf Patronen kommen zurück");
        Assert.Eventually(() => f.Count(ItemIds.RevolverCase) + f.Cases(ItemIds.RevolverCase).Count == 3, f.Pump, "und die dritte Hülse");
    });

    [Test]
    public static void BothBarrelsShootAndTheBreechDropsTwoCases() => HuntTests.Run(f =>
    {
        f.Give(1, ItemIds.ShotShell, 3);
        f.Give(2, ItemIds.SlugShell, 2);
        f.Give(3, Rifle, 5);
        f.Hold(new ItemStack(ItemIds.DoubleShotgun, 1));
        f.A.Gun(GunAct.Load);
        Assert.Eventually(() => GunState.Loaded(f.A.Inventory[0]) == (ItemIds.ShotShell, 2), f.Pump, "zwei Läufe, zwei Patronen");
        f.Shoot();
        f.Shoot();
        var paths = f.Events.OfType<ClientEvent.GunFired>().Select(e => e.Shot.Paths.Length).ToList();
        Assert.True(paths.All(n => n > 5), "Schrot: viele Körner je Schuss");
        f.A.Gun(GunAct.Fire, East, 0);
        f.Wait(0.4);
        Assert.Equal(2, f.Fired(), "leer klickt sie nur");
        f.A.Gun(GunAct.Load);
        Assert.Eventually(() => GunState.Loaded(f.A.Inventory[0]) == (ItemIds.ShotShell, 1) && GunState.Spent(f.A.Inventory[0]) == 0, f.Pump, "die letzte mit Schrot");
        f.A.Gun(GunAct.Stop);
        Assert.Eventually(() => f.Count(ItemIds.ShellCase) + f.Cases(ItemIds.ShellCase).Count == 2, f.Pump, "beide Hülsen sind heraus");
        f.A.Gun(GunAct.Load);
        f.Wait(2);
        Assert.True(GunState.Loaded(f.A.Inventory[0]) == (ItemIds.ShotShell, 1) && f.Count(ItemIds.SlugShell) == 2 && f.Count(Rifle) == 5, "Schrot und Kugel mischen sich nicht, Gewehrpatronen passen nicht");
    });

    // ---------------- Röhre, Kammerstängel ----------------

    [Test]
    public static void LeverBoltAndPumpThrowTheCaseWhenTheyOpen() => HuntTests.Run(f =>
    {
        foreach (var (gun, round) in new[] { (ItemIds.LeverRifle, Lever), (ItemIds.BoltRifle, Rifle), (ItemIds.PumpShotgun, ItemIds.ShotShell) })
        {
            var g = GunItems.Of(gun)!;
            f.Events.Clear();
            f.Give(1, round, 4);
            f.Hold(f.Armed(gun, round, 2));
            f.A.Gun(GunAct.Fire, East, 0.4);
            Assert.Eventually(() => f.Fired() == 1, f.Pump, $"{g.Name}: Schuss");
            Assert.True(!f.Events.Any(e => e is ClientEvent.GunCases), $"{g.Name}: erst muss die Hand den Verschluss öffnen");
            f.A.Gun(GunAct.Fire, East, 0.4);
            Assert.Eventually(() => f.Events.Any(e => e is ClientEvent.GunCases c && c.Case == g.Case), f.Pump, $"{g.Name}: dann fliegt die Hülse");
            Assert.Equal(1, f.Fired(), $"{g.Name}: bis dahin schießt sie nicht wieder");
            f.Wait(g.Cooldown);
            f.A.Gun(GunAct.Load);
            Assert.Eventually(() => GunState.Loaded(f.A.Inventory[0]) == (round, System.Math.Min(5, g.Rounds)), f.Pump, $"{g.Name}: einzeln nachgeladen, ohne die letzte zu verlieren");
            f.A.Gun(GunAct.Stop);
        }
    });

    [Test]
    public static void CasesGatherInAPileAndCanBeLoadedAgain() => HuntTests.Run(f =>
    {
        // ein Zaun aus Stein, damit niemand sie im Vorbeigehen aufhebt: Der Spieler steht still, sie liegen neben ihm
        f.Hold(f.Armed(ItemIds.LeverRifle, Lever, 8));
        for (int i = 0; i < 8; i++) f.Shoot();
        f.Wait(1);
        var (count, piles) = f.Cases(ItemIds.LeverCase);
        Assert.True(count + f.Count(ItemIds.LeverCase) == 8 && piles <= 3, $"{count} Hülsen auf {piles} Haufen");
        // aus ihnen werden mit Zündhütchen, Pulver und Geschossen wieder Patronen
        var job = Machining.All.Single(j => j.Output == Lever);
        var slots = new ItemStack[MachineTools.Slots];
        slots[MachineTools.BlankSlot] = new ItemStack(ItemIds.LeverCase, 8);
        for (int i = 0; i < job.Parts.Length; i++) slots[MachineTools.PartSlot + i] = new ItemStack(job.Parts[i].Item, job.Parts[i].Count);
        MachineTools.Finish(MachineTool.CasePress, job, slots, 0);
        Assert.True(slots[MachineTools.OutSlot] == new ItemStack(Lever, 8) && slots[MachineTools.BlankSlot].IsEmpty, "acht Hülsen, acht Patronen");
    });

    // ---------------- Selbstlader ----------------

    [Test]
    public static void AutomaticFireRunsUntilTheTriggerIsReleased() => HuntTests.Run(f =>
    {
        f.Hold(f.Armed(ItemIds.Smg, Pistol, 30, ItemIds.SmgMag));
        // Einzelschuss: ein Druck, ein Schuss
        f.A.Gun(GunAct.Fire, East, 0.4);
        f.Wait(0.6);
        Assert.Equal(1, f.Fired(), "ab Werk steht sie auf Einzelschuss");
        f.A.Gun(GunAct.Mode);
        Assert.Eventually(() => GunState.Auto(f.A.Inventory[0]), f.Pump, "umgeschaltet");
        Assert.True(GunState.Loaded(f.A.Inventory[0]) == (Pistol, 29), "geladen bleibt sie");
        f.A.Gun(GunAct.Fire, East, 0.4);
        f.Wait(1);
        f.A.Gun(GunAct.Release);
        f.Wait(0.3);
        int burst = f.Fired() - 1;
        double most = 1 / GunItems.Of(ItemIds.Smg)!.Cooldown + 3;
        Assert.True(burst >= 5 && burst <= most, $"{burst} Schuss in einer Sekunde, höchstens {most:0}");
        f.Wait(0.5);
        Assert.Equal(burst + 1, f.Fired(), "losgelassen: Ruhe");
        Assert.Equal((Pistol, 29 - burst), GunState.Loaded(f.A.Inventory[0]), "jede Patrone zählt einmal");
        // weggesteckt mit gedrücktem Abzug hört sie auf
        f.A.Gun(GunAct.Fire, East, 0.4);
        Assert.Eventually(() => f.Fired() > burst + 2, f.Pump, "schießt wieder");
        f.A.SelectSlot(4);
        f.Wait(0.3);
        int now = f.Fired();
        f.Wait(0.6);
        Assert.Equal(now, f.Fired(), "in der Tasche schießt nichts");
        // bis das Magazin leer ist; dann klickt sie und hört auf
        f.A.SelectSlot(0);
        f.Wait(0.2);
        f.A.Gun(GunAct.Fire, East, 0.4);
        Assert.Eventually(() => GunState.Loaded(f.A.Inventory[0]).Count == 0, f.Pump, "leer");
        f.Wait(1.5);
        Assert.Equal(30, f.Fired(), "dreißig Patronen, dreißig Schuss");
        var (count, piles) = f.Cases(ItemIds.PistolCase);
        Assert.True(count + f.Count(ItemIds.PistolCase) == 30 && piles <= 4, $"dreißig Hülsen auf {piles} Haufen, nicht einzeln");
        Assert.True(GunState.Auto(f.A.Inventory[0]), "die Stellung bleibt");
    });

    [Test]
    public static void OnlyAutomaticGunsHaveASwitch() => HuntTests.Run(f =>
    {
        Assert.True(GunItems.All.Where(g => g.Automatic).Select(g => g.Item).SequenceEqual([ItemIds.Smg, ItemIds.AssaultRifle]), "Maschinenpistole und Sturmgewehr");
        f.Hold(f.Armed(ItemIds.AutoPistol, Pistol, 8, ItemIds.PistolMag));
        var before = f.A.Inventory[0];
        f.A.Gun(GunAct.Mode);
        f.A.Gun(GunAct.Lamp); // auch keine Lampe daran
        f.Wait(0.4);
        Assert.Equal(before, f.A.Inventory[0], "nichts umzuschalten");
        f.A.Gun(GunAct.Fire, East, 0.4);
        f.Wait(1);
        Assert.Equal(1, f.Fired(), "ein Druck, ein Schuss");
        f.Hold(f.Armed(ItemIds.ModernPistol, Pistol, 8, ItemIds.ModernPistolMag, ItemIds.GunLamp));
        Assert.Equal(0, GunStats.LampLevel(f.A.Inventory[0], f.A.Guns), "die Lampe ist aus");
        f.A.Gun(GunAct.Lamp);
        Assert.Eventually(() => GunStats.LampLevel(f.A.Inventory[0], f.A.Guns) == GunStats.LampLight, f.Pump, "sie brennt");
        Assert.Equal((Pistol, 8), GunState.Loaded(f.A.Inventory[0]), "geladen wie vorher");
    });

    [Test]
    public static void RainDoesNotStopCartridgesButWaterDoes() => HuntTests.Run(f =>
    {
        f.Hold(f.Armed(ItemIds.HeavyRevolver, ItemIds.HeavyCase + 1, 5));
        f.A.SendChat("/wetter regen");
        Assert.Eventually(() => f.A.Weather.Raining, f.Pump, "es regnet");
        f.Shoot();
        var gun = f.A.Inventory[0];
        f.Server.SetBlocks((f.Feet.Offset(0, 1, 0), BlockIds.Water), (f.Feet, BlockIds.Water));
        f.A.Gun(GunAct.Fire, East, 0);
        Assert.Eventually(() => f.Events.Any(e => e is ClientEvent.Chat c && c.Text.Contains("Unter Wasser")), f.Pump, "unter Wasser zündet nichts");
        Assert.True(f.Fired() == 1 && f.A.Inventory[0] == gun, "geladen wie zuvor");
    });

    // ---------------- Schalldämpfer ----------------

    [Test]
    public static void ASilencerIsHeardLessFarAndWearsOut() => HuntTests.Run(f =>
    {
        // Schafe in elf Blöcken Abstand hören den nackten Schuss, den mit gutem Dämpfer nur, wer nah ist; die Weiten stehen in den Werten
        GunStats bare = GunStats.Of(GunBuild.Equipped(ItemIds.AutoPistol))!, quiet = GunStats.Of(GunBuild.Equipped(ItemIds.AutoPistol).With(PartSlot.Muzzle, new(ItemIds.Silencer))!)!;
        Assert.True(bare.Loud > 40 && quiet.Loud < 30, $"nackt {bare.Loud:0}, gedämpft {quiet.Loud:0} Blöcke");
        var blocks = new List<(BlockPos, ushort)>();
        for (int dx = 13; dx <= 31; dx++)
        for (int dz = -4; dz <= 4; dz++)
        for (int dy = -1; dy <= 3; dy++) blocks.Add((f.Feet.Offset(dx, dy, dz), dy < 0 ? BlockIds.Stone : BlockIds.Air));
        f.Server.SetBlocks([.. blocks]);
        f.Wait(0.3);
        int near = f.Server.SpawnWildForTest(EntityKind.Sheep, f.A.StartPosition + new Vec3d(9, 0.1, 0)), far = f.Server.SpawnWildForTest(EntityKind.Sheep, f.A.StartPosition + new Vec3d(29, 0.1, 0));
        f.Wait(0.3);
        f.Hold(f.Armed(ItemIds.AutoPistol, Pistol, 8, ItemIds.PistolMag, ItemIds.Silencer));
        f.A.Gun(GunAct.Fire, West, 0.6);
        Assert.Eventually(() => f.Fired() == 1, f.Pump, "Schuss");
        Assert.True(f.Events.OfType<ClientEvent.GunFired>().Single().Shot.Muffled, "gemeldet als gedämpft: kein Blitz");
        Assert.True(f.Server.FleeingForTest(near) && !f.Server.FleeingForTest(far), "das nahe Schaf erschrickt, das ferne nicht");
        f.Wait(0.5);
        f.Hold(f.Armed(ItemIds.AutoPistol, Pistol, 8, ItemIds.PistolMag));
        f.A.Gun(GunAct.Fire, West, 0.6);
        Assert.Eventually(() => f.Fired() == 2 && f.Server.FleeingForTest(far), f.Pump, "ohne Dämpfer hört es auch das ferne");
        f.Server.RemoveCreaturesNearForTest(f.A.StartPosition, 60);

        // er nutzt sich in groben Stufen ab und ist dann hin; die Waffe bleibt, wie sie ist
        var part = GunParts.Of(ItemIds.Silencer)!;
        f.Hold(f.Armed(ItemIds.Smg, Pistol, 30, ItemIds.SmgMag, ItemIds.Silencer));
        var states = new HashSet<int>();
        int shots = 0;
        f.A.Gun(GunAct.Mode);
        Assert.Eventually(() => GunState.Auto(f.A.Inventory[0]), f.Pump, "Dauerfeuer");
        for (int round = 0; round < 25 && !f.A.Guns.Of(f.A.Inventory[0])![PartSlot.Muzzle].IsEmpty; round++)
        {
            int before = f.Fired();
            f.Server.SetSlotForTest("Anna", 0, GunState.WithLoad(f.A.Inventory[0], Pistol, 30) with { Data = 0 });
            Assert.Eventually(() => GunState.Loaded(f.A.Inventory[0]).Count == 30, f.Pump, "nachgefüllt");
            f.A.Gun(GunAct.Fire, West, 0.6);
            Assert.Eventually(() =>
            {
                states.Add(f.A.Guns.Of(f.A.Inventory[0])![PartSlot.Muzzle].Extra);
                return GunState.Loaded(f.A.Inventory[0]).Count == 0;
            }, f.Pump, "leer geschossen");
            f.A.Gun(GunAct.Release);
            f.Wait(0.2);
            shots += f.Fired() - before;
        }
        Assert.True(f.A.Guns.Of(f.A.Inventory[0])![PartSlot.Muzzle].IsEmpty, $"nach {shots} Schuss noch daran");
        Assert.True(f.Events.Any(e => e is ClientEvent.Chat c && c.Text.Contains("ist hin")), "der Spieler erfährt es");
        // Jede Stufe ist ausgewürfelt, im Mittel nach WearShots Schuss: Ein einzelner Dämpfer kann viel früher hin sein, aber nie eine Stufe überspringen
        Assert.True(shots >= part.States && states.Count is > 1 && states.Count <= part.States, $"{shots} Schuss, {states.Count} Stufen");
        Assert.True(f.Server.GunBuilds.All.Count() < 12, "nur wenige neue Nummern");
        Assert.True(f.A.Inventory[0].Id == ItemIds.Smg && f.A.Guns.Of(f.A.Inventory[0])![PartSlot.Magazine].Item == ItemIds.SmgMag, "Waffe und Magazin bleiben");
    });

    // ---------------- Wenn etwas zerbricht ----------------

    [Test]
    public static void ABrokenGunGivesBackWhatIsNotBroken() => HuntTests.Run(f =>
    {
        f.Hold(f.Armed(ItemIds.AssaultRifle, ItemIds.ShortCase + 1, 12, ItemIds.AssaultMag, ItemIds.RedDot, ItemIds.Foregrip) with { Data = (ushort)(GunItems.Of(ItemIds.AssaultRifle)!.Durability - 1) });
        f.A.Gun(GunAct.Fire, East, 0.4);
        Assert.Eventually(() => f.Fired() == 1 && f.A.Inventory[0].Id != ItemIds.AssaultRifle, f.Pump, "beim letzten Schuss zerbricht sie");
        ItemStack[] All() => [.. f.A.Inventory.Snapshot(), .. f.Server.LooseStacksForTest()];
        var mag = Magazines.With(new ItemStack(ItemIds.AssaultMag, 1), ItemIds.ShortCase + 1, 11);
        Assert.Eventually(() => All().Contains(mag) && All().Any(s => s.Id == ItemIds.RedDot) && All().Any(s => s.Id == ItemIds.Foregrip), f.Pump, "Magazin mit elf Patronen, Visier und Griff bleiben");
        Assert.True(!All().Any(s => GunState.Has(s.Id)), "die Waffe selbst ist hin");
    });

    // ---------------- Wer es sieht ----------------

    [Test]
    public static void OthersSeeCasesPartsAndTheLamp() => HuntTests.Run(f =>
    {
        using var b = GameClient.Connect("127.0.0.1", f.Server.Port, "Bernd", TimeSpan.FromSeconds(10));
        var seen = new List<ClientEvent>();
        void Both() { f.Pump(); b.Poll(seen.Add); }
        f.Hold(f.Armed(ItemIds.AssaultRifle, ItemIds.ShortCase + 1, 5, ItemIds.AssaultMag, ItemIds.GunLamp, ItemIds.Scope4));
        Assert.Eventually(() => b.HeldOf(f.A.PlayerId) is { Id: ItemIds.AssaultRifle } held && b.Guns.Of(held) is { } build && build[PartSlot.Sight].Item == ItemIds.Scope4 && build[PartSlot.Magazine].Item == ItemIds.AssaultMag, Both, "Bernd sieht Zielfernrohr und Magazin");
        Assert.True(!GunState.LampOn(b.HeldOf(f.A.PlayerId)), "das Licht ist aus");
        f.A.Gun(GunAct.Lamp);
        Assert.Eventually(() => GunState.LampOn(b.HeldOf(f.A.PlayerId)), Both, "und dann an");
        f.A.Gun(GunAct.Fire, East, 0.4);
        Assert.Eventually(() => seen.OfType<ClientEvent.GunFired>().Any() && seen.Any(e => e is ClientEvent.GunCases { Case: ItemIds.ShortCase, Count: 1 }), Both, "er sieht den Schuss und die Hülse fliegen");
        Assert.True(GunState.Loaded(b.HeldOf(f.A.PlayerId)).Count == 0, "wie viele Patronen darin sind, geht ihn nichts an");
    });
}
