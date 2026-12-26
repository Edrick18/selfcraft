using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Magazine behalten ihren Inhalt, Sorte und Zahl, bei allem, was man mit ihnen tut: abnehmen, wechseln, umbauen, fallen lassen, sterben, in Truhe und
/// Trichter legen. Nie wird eine Patrone doppelt, nie geht eine verloren.
/// </summary>
public static class MagazineTests
{
    private const ushort Pistol = ItemIds.PistolCase + 1, PistolHard = ItemIds.PistolCase + 2, Short = ItemIds.ShortCase + 1, ShortHard = ItemIds.ShortCase + 2, Rifle = ItemIds.RifleCase + 1;

    private static ItemStack Mag(ushort mag, ushort round = 0, int count = 0) => Magazines.With(new ItemStack(mag, 1), round, count);

    /// <summary>Eine Waffe mit diesen Teilen und so vielen Patronen darin.</summary>
    private static ItemStack Armed(this HuntTests.Field f, ushort gun, ushort round, int count, params ushort[] parts) =>
        GunState.WithLoad(f.Server.GunForTest(gun, [.. parts.Select(p => new ItemStack(p, 1))]), round, count);

    private static void Put(this HuntTests.Field f, int slot, ItemStack stack)
    {
        f.Server.SetSlotForTest("Anna", slot, stack);
        Assert.Eventually(() => Assert.Placed(f.A.Inventory[slot], stack), f.Pump, "im Feld");
    }

    private static void Hold(this HuntTests.Field f, ItemStack stack)
    {
        f.A.SelectSlot(0);
        f.Put(0, stack);
        Assert.Eventually(() => f.A.Inventory.Selected == 0, f.Pump, "in der Hand");
    }

    /// <summary>Alle Patronen dieser Sorte: lose, in Magazinen und in Waffen.</summary>
    private static int Rounds(IEnumerable<ItemStack> all, ushort round) => all.Where(s => !s.IsEmpty).Sum(s =>
        s.Id == round ? s.Count : Magazines.Is(s.Id) ? Magazines.Loaded(s) is var m && m.Item == round ? m.Count * s.Count : 0
        : GunState.Has(s.Id) && GunState.Loaded(s) is var g && g.Item == round ? g.Count : 0);

    /// <summary>Alle Magazine: einzeln und in Waffen.</summary>
    private static int Mags(HuntTests.Field f, IEnumerable<ItemStack> all) => all.Where(s => !s.IsEmpty).Sum(s =>
        Magazines.Is(s.Id) ? s.Count : GunState.Has(s.Id) && !f.A.Guns.Of(s)![PartSlot.Magazine].IsEmpty ? 1 : 0);

    // ---------------- Regeln ----------------

    [Test]
    public static void AMagazineKeepsKindAndNumber()
    {
        foreach (var part in GunParts.All.Where(p => p.Capacity > 0))
        {
            Assert.True(ItemRegistry.MaxStack(part.Item) == 1, $"{part.Name}: liegt einzeln, sonst mischte sich der Inhalt");
            Assert.True(Magazines.Loaded(new ItemStack(part.Item, 1)) == (0, 0) && Magazines.Rounds(new ItemStack(part.Item, 1)).IsEmpty, $"{part.Name}: neu ist es leer");
            foreach (var ammo in Calibers.All)
            foreach (int n in new[] { 1, part.Capacity / 2, part.Capacity, part.Capacity + 5 })
            {
                var m = Mag(part.Item, ammo.Item, n);
                bool fits = ammo.Caliber == part.Caliber;
                Assert.Equal(fits ? (ammo.Item, Math.Min(n, part.Capacity)) : ((ushort)0, 0), Magazines.Loaded(m), $"{part.Name}, {n} × {ammo.Name}");
                Assert.True(m.Extra >= 0 && (!fits || ItemRegistry.Describe(m).Contains(ammo.Name)), $"{part.Name}: der Text nennt den Inhalt");
                if (fits) Assert.Equal(new ItemStack(part.Item, 1), Magazines.With(m, 0, 0), $"{part.Name}: geleert wie neu");
            }
            // die Bauart kennt nur die Art des Magazins, nicht den Inhalt: sonst gäbe es für jede Patrone eine Nummer
            var gun = GunBuild.Standard(part.Fits[0]);
            Assert.Equal(gun.With(PartSlot.Magazine, new(part.Item)), gun.With(PartSlot.Magazine, FittedPart.Of(Mag(part.Item, Magazines.Takes(part.Item)[0].Item, 5))), $"{part.Name}: gleiche Bauart, voll oder leer");
        }
    }

    // ---------------- In der Hand ----------------

    [Test]
    public static void RoundsGoInOneByOneAndComeBack() => HuntTests.Run(f =>
    {
        f.Hold(Mag(ItemIds.PistolMag));
        f.Give(1, Rifle, 5);
        f.A.Gun(GunAct.Load);
        Assert.Eventually(() => f.Events.Any(e => e is ClientEvent.Chat c && c.Text.Contains("Pistolenpatronen")), f.Pump, "fremdes Kaliber wird abgewiesen");
        Assert.True(f.Count(Rifle) == 5 && f.A.Inventory[0] == Mag(ItemIds.PistolMag), "nichts verbraucht");
        f.Give(2, PistolHard, 3);
        f.Give(3, Pistol, 20);
        f.A.Gun(GunAct.Load);
        Assert.Eventually(() => Magazines.Loaded(f.A.Inventory[0]) == (PistolHard, 2), f.Pump, "zwei sind drin");
        f.A.Gun(GunAct.Stop);
        f.Wait(GunItems.RoundSeconds + 0.3);
        Assert.True(Magazines.Loaded(f.A.Inventory[0]) == (PistolHard, 2) && f.Count(PistolHard) == 1, "losgelassen: es bleibt bei zweien");
        f.A.Gun(GunAct.Load);
        f.Wait(GunItems.RoundSeconds * 3);
        Assert.True(Magazines.Loaded(f.A.Inventory[0]) == (PistolHard, 3) && f.Count(Pistol) == 20, "die andere Sorte mischt sich nicht darunter");
        f.A.Gun(GunAct.Unload);
        Assert.Eventually(() => f.A.Inventory[0] == Mag(ItemIds.PistolMag) && f.Count(PistolHard) == 3, f.Pump, "geleert, alle wieder da");
        f.Give(2, 0, 0);
        f.A.Gun(GunAct.Load);
        Assert.Eventually(() => Magazines.Loaded(f.A.Inventory[0]) == (Pistol, 8), f.Pump, "voll");
        f.Wait(GunItems.RoundSeconds * 2);
        Assert.Equal(12, f.Count(Pistol), "und nicht mehr");
    });

    [Test]
    public static void ChangingTakesTheFullestAndKeepsTheOldOne() => HuntTests.Run(f =>
    {
        f.Hold(f.Armed(ItemIds.AssaultRifle, Short, 4, ItemIds.AssaultMag));
        f.Put(3, Mag(ItemIds.AssaultMag, Short, 11));
        f.Put(4, Mag(ItemIds.AssaultMag, ShortHard, 29));
        f.Put(5, Mag(ItemIds.PistolMag, Pistol, 8)); // passt nicht
        var stats = GunStats.Of(f.A.Inventory[0], f.A.Guns)!;
        f.A.Gun(GunAct.Load);
        Assert.Eventually(() => GunState.Loaded(f.A.Inventory[0]).Count == 0 && f.A.Guns.Of(f.A.Inventory[0])![PartSlot.Magazine].IsEmpty, f.Pump, "das alte ist heraus");
        f.A.Gun(GunAct.Stop);
        Assert.True(f.A.Inventory.Snapshot().Count(s => s == Mag(ItemIds.AssaultMag, Short, 4)) == 1, "mit seinen vier Patronen im Gepäck");
        f.Wait(stats.LoadSeconds + 0.3);
        Assert.True(f.A.Guns.Of(f.A.Inventory[0])![PartSlot.Magazine].IsEmpty && Mags(f, f.A.Inventory.Snapshot()) == 4, "abgebrochen: die Waffe ist ohne Magazin, nichts fehlt");
        f.A.Gun(GunAct.Fire, HuntTests.East, 0);
        f.Wait(0.3);
        Assert.True(!f.Events.Any(e => e is ClientEvent.GunFired), "ohne Magazin schießt sie nicht");
        f.A.Gun(GunAct.Load);
        Assert.Eventually(() => GunState.Loaded(f.A.Inventory[0]) == (ShortHard, 29), f.Pump, "das vollste ist drin, mit seiner Sorte");
        var pack = f.A.Inventory.Snapshot();
        Assert.True(Rounds(pack, Short) == 15 && Rounds(pack, ShortHard) == 29 && Rounds(pack, Pistol) == 8 && Mags(f, pack) == 4, "gezählt: alles da");
        f.Wait(stats.LoadSeconds + 0.3);
        Assert.True(GunState.Loaded(f.A.Inventory[0]) == (ShortHard, 29), "ein weniger volles kommt nicht hinein");
        f.A.Gun(GunAct.Unload);
        Assert.Eventually(() => f.A.Inventory.Snapshot().Contains(Mag(ItemIds.AssaultMag, ShortHard, 29)), f.Pump, "herausgenommen mit allem darin");
        Assert.True(GunState.Loaded(f.A.Inventory[0]).Count == 0 && Mags(f, f.A.Inventory.Snapshot()) == 4, "und die Waffe ist leer");
    });

    [Test]
    public static void LooseRoundsGoIntoTheMagazineInTheGun() => HuntTests.Run(f =>
    {
        f.Hold(f.Armed(ItemIds.SelfLoadingRifle, Rifle, 7, ItemIds.RifleMag));
        f.Give(1, Rifle, 6);
        f.A.Gun(GunAct.Load);
        Assert.Eventually(() => GunState.Loaded(f.A.Inventory[0]) == (Rifle, 10) && f.Count(Rifle) == 3, f.Pump, "voll, der Rest bleibt lose");
        f.Hold(new ItemStack(ItemIds.SelfLoadingRifle, 1));
        f.Events.Clear();
        f.A.Gun(GunAct.Load);
        Assert.Eventually(() => f.Events.Any(e => e is ClientEvent.Chat c && c.Text.Contains("Magazin")), f.Pump, "ohne Magazin nimmt sie keine losen Patronen");
        Assert.Equal(3, f.Count(Rifle), "nichts verbraucht");
    });

    // ---------------- Umbauen ----------------

    [Test]
    public static void RefittingALoadedGunLosesNothing() => HuntTests.Run(f =>
    {
        f.Hold(f.Armed(ItemIds.AssaultRifle, Short, 17, ItemIds.AssaultMag, ItemIds.Silencer));
        f.Put(1, Mag(ItemIds.AssaultDrum, ShortHard, 44));
        f.Put(2, new ItemStack(ItemIds.AssaultBarrel0, 1));
        f.Put(3, new ItemStack(ItemIds.RedDot, 1));
        f.Put(4, Mag(ItemIds.RifleMag, Rifle, 3));
        GunBuild Build() => f.A.Guns.Of(f.A.Inventory[0])!;
        f.A.FitGunPart(0, PartSlot.Sight, 3);
        Assert.Eventually(() => Build()[PartSlot.Sight].Item == ItemIds.RedDot, f.Pump, "der Rotpunkt sitzt");
        Assert.True(GunState.Loaded(f.A.Inventory[0]) == (Short, 17), "geladen wie vorher");
        f.A.FitGunPart(0, PartSlot.Magazine, 4);
        Assert.Eventually(() => f.Events.Any(e => e is ClientEvent.Chat c && c.Text.Contains("passt nicht")), f.Pump, "fremdes Magazin");
        f.A.FitGunPart(0, PartSlot.Magazine, 1);
        Assert.Eventually(() => GunState.Loaded(f.A.Inventory[0]) == (ShortHard, 44) && Build()[PartSlot.Magazine].Item == ItemIds.AssaultDrum, f.Pump, "das Trommelmagazin bringt seinen Inhalt mit");
        Assert.True(f.A.Inventory.Snapshot().Contains(Mag(ItemIds.AssaultMag, Short, 17)), "das alte behält seinen");
        // an der Bank: ein anderer Lauf, das Magazin bleibt stecken
        var bench = f.Feet.Offset(1, 0, 1);
        f.Server.SetBlocks((bench, BlockIds.WeaponBench));
        Assert.Eventually(() => WeaponBench.Is(f.A.World.GetBlock(bench)), f.Pump, "Bank steht");
        f.A.FitGunPart(0, PartSlot.Barrel, 2, bench);
        Assert.Eventually(() => Build()[PartSlot.Barrel].Item == ItemIds.AssaultBarrel0, f.Pump, "kurzer Lauf");
        Assert.True(GunState.Loaded(f.A.Inventory[0]) == (ShortHard, 44) && Build()[PartSlot.Magazine].Item == ItemIds.AssaultDrum && Build()[PartSlot.Muzzle].Item == ItemIds.Silencer, "alles andere bleibt daran, auch die Patronen");
        f.A.FitGunPart(0, PartSlot.Magazine, null);
        Assert.Eventually(() => f.A.Inventory.Snapshot().Contains(Mag(ItemIds.AssaultDrum, ShortHard, 44)), f.Pump, "abgenommen mit Inhalt");
        var pack = f.A.Inventory.Snapshot();
        Assert.True(GunState.Loaded(pack[0]).Count == 0 && Rounds(pack, Short) == 17 && Rounds(pack, ShortHard) == 44 && Rounds(pack, Rifle) == 3 && Mags(f, pack) == 3, "gezählt: alles da");
    });

    [Test]
    public static void AFullPackDropsTheMagazineAtYourFeet() => HuntTests.Run(f =>
    {
        f.Hold(f.Armed(ItemIds.ModernPistol, Pistol, 9, ItemIds.ModernPistolMag));
        for (int i = 1; i < Inventory.HotbarSize; i++) f.Server.SetSlotForTest("Anna", i, new ItemStack(ItemIds.Bayonet, 1));
        Assert.Eventually(() => Enumerable.Range(1, Inventory.HotbarSize - 1).All(i => !f.A.Inventory[i].IsEmpty) && f.A.Inventory.Size == Inventory.FirstContent, f.Pump, "kein Feld mehr frei, keine Tasche");
        f.A.Gun(GunAct.Unload);
        Assert.Eventually(() => f.Server.LooseStacksForTest().Contains(Mag(ItemIds.ModernPistolMag, Pistol, 9)), f.Pump, "es liegt am Boden, mit neun Patronen");
        Assert.Eventually(() => GunState.Loaded(f.A.Inventory[0]).Count == 0, f.Pump, "und ist nicht mehr in der Waffe");
    });

    // ---------------- Unterwegs ----------------

    [Test]
    public static void ContentSurvivesGroundChestHopperAndDeath()
    {
        ItemStack mag = Mag(ItemIds.SmgMag, PistolHard, 23), other = Mag(ItemIds.SmgMag, Pistol, 5);
        HuntTests.Run(f =>
        {
            f.Hold(mag);
            f.A.SendMove(f.A.StartPosition, 0, -1.5f, false);
            f.A.Drop(wholeStack: true);
            Assert.Eventually(() => f.Server.LooseStacksForTest().Contains(mag) && f.A.Inventory[0].IsEmpty, f.Pump, "liegt am Boden, voll wie zuvor");
            Assert.Eventually(() => f.A.Inventory.Snapshot().Contains(mag), f.Pump, "aufgehoben, unverändert");
            f.Put(7, other);
            var gun = f.Armed(ItemIds.Smg, Pistol, 21, ItemIds.SmgMag);
            f.Put(6, gun);
            f.Server.HurtPlayerForTest("Anna", 1000);
            Assert.Eventually(() => f.A.IsDead, f.Pump, "gestorben");
            var loose = f.Server.LooseStacksForTest();
            Assert.True(loose.Count(s => s == mag) == 1 && loose.Count(s => s == other) == 1 && loose.Count(s => s == gun) == 1, "alles fällt mit seinem Inhalt, je einmal");
        });
        using var g = new SleepWorkTests.Game();
        BlockPos top = g.P(4, 2, 3), hopper = g.P(4, 1, 3), below = g.P(4, 0, 3);
        g.Build((below, BlockIds.Chest), (hopper, BlockIds.Hopper), (top, BlockIds.Chest));
        g.Server.PutInContainerForTest(top, 0, mag);
        g.Server.PutInContainerForTest(top, 1, other);
        g.Wait(() => g.Slots(below).Count(s => !s.IsEmpty) == 2, "beide sind durch den Trichter gefallen");
        Assert.True(g.Slots(below).Contains(mag) && g.Slots(below).Contains(other), "jedes mit seinem Inhalt");
        Assert.True(g.Slots(top).Concat(g.Slots(hopper)).All(s => s.IsEmpty), "keines ist doppelt");
    }

    /// <summary>Wild durcheinander: laden, abbrechen, entladen, umstecken, wegwerfen, umbauen, schießen. Am Ende stimmt jede Zahl.</summary>
    [Test]
    public static void WildHandlingNeverLosesOrDoublesARound() => HuntTests.Run(f =>
    {
        var rng = new Random(1912);
        f.Server.NoSpreadForTest = true;
        f.A.SendMove(f.A.StartPosition, 0, -1.5f, false); // was fällt, fällt vor die Füße
        f.Hold(f.Armed(ItemIds.Smg, Pistol, 12, ItemIds.SmgMag));
        f.Put(1, Mag(ItemIds.SmgMagShort, PistolHard, 20));
        f.Put(2, Mag(ItemIds.SmgMag));
        f.Put(3, new ItemStack(Pistol, 40));
        f.Put(4, new ItemStack(PistolHard, 15));
        f.Put(5, f.Armed(ItemIds.ModernPistol, PistolHard, 6, ItemIds.ModernPistolMagLong));
        f.Put(6, Mag(ItemIds.ModernPistolMag, Pistol, 2));
        const int plain = 12 + 40 + 2, hard = 20 + 15 + 6;
        ItemStack[] All() => [.. f.A.Inventory.Snapshot(), .. f.Server.LooseStacksForTest()];
        int Shots(ushort round) => f.Events.OfType<ClientEvent.GunFired>().Count(); // welche Sorte, sagt die Meldung nicht: unten zusammen gezählt
        for (int i = 0; i < 70; i++)
        {
            int slot = rng.Next(0, 8);
            switch (rng.Next(9))
            {
                case 0: f.A.SelectSlot(slot); break;
                case 1 or 2: f.A.Gun(GunAct.Load); break;
                case 3: f.A.Gun(GunAct.Stop); break;
                case 4: f.A.Gun(GunAct.Unload); break;
                case 5: f.A.Drop(wholeStack: rng.Next(2) == 0); break;
                case 6: f.A.FitGunPart(rng.Next(0, 8), PartSlot.Magazine, rng.Next(3) == 0 ? null : slot); break;
                case 7: f.A.Gun(GunAct.Fire, HuntTests.East, 0.3); f.A.Gun(GunAct.Release); break;
                case 8: f.A.ClickSlot(SlotArea.Inventory, slot, 0); f.A.ClickSlot(SlotArea.Inventory, rng.Next(0, 8), 0); f.A.ClickSlot(SlotArea.Inventory, slot, 0); break;
            }
            f.Wait(rng.NextDouble() * 0.35);
        }
        f.A.Gun(GunAct.Stop);
        f.A.CloseInventory(); // was noch am Mauszeiger hängt, geht zurück
        f.Wait(1.5);
        var all = All();
        int fired = Shots(0), left = Rounds(all, Pistol) + Rounds(all, PistolHard);
        Assert.Equal(plain + hard, left + fired, $"Patronen: {left} übrig, {fired} verschossen");
        Assert.True(Rounds(all, Pistol) <= plain && Rounds(all, PistolHard) <= hard, "keine Sorte ist mehr geworden");
        Assert.Equal(5, Mags(f, all), "Magazine");
        Assert.Equal(fired, all.Where(s => s.Id == ItemIds.PistolCase).Sum(s => s.Count), "je Schuss eine Hülse");
        Assert.Equal(2, all.Count(s => GunState.Has(s.Id)), "Waffen");
        Console.WriteLine($"    {fired} Schüsse, {left} Patronen übrig, {f.Server.GunBuilds.All.Count()} Bauarten");
    });
}
