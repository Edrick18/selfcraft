using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Waffen, Magazine, Patronen und Hülsen in Taschen: Geladen wird auch aus der Tasche, ein Magazin behält darin seinen Inhalt auf jedem Weg der Tasche, und
/// keine Patrone verschwindet oder verdoppelt sich.
/// </summary>
public static class BagGunTests
{
    private const ushort Pistol = ItemIds.PistolCase + 1, PistolHard = ItemIds.PistolCase + 2, Short = ItemIds.ShortCase + 1, ShortHard = ItemIds.ShortCase + 2;

    private const int B0 = Inventory.FirstBag, First = Inventory.FirstContent;

    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    private static ItemStack Mag(ushort mag, ushort round = 0, int count = 0) => Magazines.With(new ItemStack(mag, 1), round, count);

    private static ItemStack Armed(HuntTests.Field f, ushort gun, ushort round, int count, params ushort[] parts) =>
        GunState.WithLoad(f.Server.GunForTest(gun, [.. parts.Select(p => new ItemStack(p, 1))]), round, count);

    private static void Put(HuntTests.Field f, int slot, ItemStack stack)
    {
        f.Server.SetSlotForTest("Anna", slot, stack);
        Assert.Eventually(() => Assert.Placed(f.A.Inventory[slot], stack), f.Pump, "im Feld");
    }

    private static void Wear(HuntTests.Field f, int place, ushort bag, params ItemStack[] inside)
    {
        f.Server.WearBagForTest("Anna", place, bag, inside);
        Assert.Eventually(() => f.A.Inventory[B0 + place].Id == bag, f.Pump, "Tasche steckt");
    }

    /// <summary>Alle Patronen dieser Sorte: lose, in Magazinen und in Waffen.</summary>
    private static int Rounds(IEnumerable<ItemStack> all, ushort round) => all.Sum(s =>
        s.Id == round ? s.Count : Magazines.Is(s.Id) ? Magazines.Loaded(s) is var m && m.Item == round ? m.Count * s.Count : 0
        : GunState.Has(s.Id) && GunState.Loaded(s) is var g && g.Item == round ? g.Count : 0);

    /// <summary>Alle Magazine: einzeln und in Waffen.</summary>
    private static int Mags(HuntTests.Field f, IEnumerable<ItemStack> all) => all.Sum(s =>
        Magazines.Is(s.Id) ? s.Count : GunState.Has(s.Id) && !f.A.Guns.Of(s)![PartSlot.Magazine].IsEmpty ? 1 : 0);

    [Test]
    public static void LoadingReachesIntoTheBags() => HuntTests.Run(f =>
    {
        f.A.SelectSlot(0);
        Put(f, 0, Armed(f, ItemIds.AssaultRifle, Short, 4, ItemIds.AssaultMag));
        Put(f, 1, Mag(ItemIds.PistolMag));
        for (int i = 2; i < Inventory.HotbarSize; i++) Put(f, i, S(ItemIds.Bayonet)); // Schnellleiste voll: Was aus der Waffe kommt, muss in eine Tasche
        Wear(f, 0, ItemIds.HidePouch, S(ItemIds.Flint, 3), Mag(ItemIds.AssaultMag, Short, 11));
        Wear(f, 2, ItemIds.LinenBag, Mag(ItemIds.AssaultMag, ShortHard, 29), S(Pistol, 12));
        f.A.Gun(GunAct.Load);
        Assert.Eventually(() => GunState.Loaded(f.A.Inventory[0]) == (ShortHard, 29), f.Pump, "das vollste kommt aus der dritten Tasche");
        f.A.Gun(GunAct.Stop);
        var all = f.Server.StacksForTest();
        Assert.True(Rounds(all, Short) == 15 && Rounds(all, ShortHard) == 29 && Mags(f, all) == 4 && InBag(Mag(ItemIds.AssaultMag, Short, 4)), "das alte ist mit seinen vier Patronen in einer Tasche");
        // ein Magazin in der Hand füllt sich mit losen Patronen aus der Tasche
        f.A.SelectSlot(1);
        f.A.Gun(GunAct.Load);
        Assert.Eventually(() => Magazines.Loaded(f.A.Inventory[1]) == (Pistol, 8), f.Pump, "gefüllt aus der Tasche");
        Assert.Equal(4, f.Count(Pistol), "der Rest bleibt darin");
        f.A.SelectSlot(0);
        f.A.Gun(GunAct.Unload);
        Assert.Eventually(() => InBag(Mag(ItemIds.AssaultMag, ShortHard, 29)), f.Pump, "herausgenommen in eine Tasche, mit allen Patronen");
        all = f.Server.StacksForTest();
        Assert.True(Rounds(all, Short) == 15 && Rounds(all, ShortHard) == 29 && Rounds(all, Pistol) == 12 && Mags(f, all) == 4, "gezählt: alles da");

        bool InBag(ItemStack stack) => Enumerable.Range(First, f.A.Inventory.Size - First).Any(i => f.A.Inventory[i] == stack);
    });

    [Test]
    public static void PartsFromABagFitAndAnOldSlotNumberDoesNothing() => HuntTests.Run(f =>
    {
        f.A.SelectSlot(0);
        Put(f, 0, Armed(f, ItemIds.AssaultRifle, Short, 17, ItemIds.AssaultMag));
        Wear(f, 0, ItemIds.HidePouch, S(ItemIds.Flint, 3), S(ItemIds.RedDot));
        Wear(f, 1, ItemIds.HidePouch, S(ItemIds.Stick), Mag(ItemIds.AssaultDrum, ShortHard, 44));
        f.A.FitGunPart(0, PartSlot.Sight, First + 1);
        Assert.Eventually(() => f.A.Guns.Of(f.A.Inventory[0])![PartSlot.Sight].Item == ItemIds.RedDot, f.Pump, "der Rotpunkt aus der Tasche sitzt");
        // die erste Tasche kommt heraus, dahinter rutscht alles: Der Klick auf das alte Feld trifft nichts Falsches
        f.A.ClickSlot(SlotArea.Inventory, B0, 0);
        f.A.FitGunPart(0, PartSlot.Magazine, First + 5);
        Assert.Eventually(() => f.A.Cursor.Id == ItemIds.HidePouch && f.A.Inventory.Size == First + 4, f.Pump, "Beutel am Mauszeiger");
        f.Wait(0.3);
        Assert.True(GunState.Loaded(f.A.Inventory[0]) == (Short, 17), "mit altem Stand geschieht nichts");
        f.A.FitGunPart(0, PartSlot.Magazine, First + 1);
        Assert.Eventually(() => GunState.Loaded(f.A.Inventory[0]) == (ShortHard, 44), f.Pump, "mit dem neuen schon, samt Inhalt");
        var all = f.Server.StacksForTest();
        Assert.True(Rounds(all, Short) == 17 && Rounds(all, ShortHard) == 44 && Mags(f, all) == 2, "gezählt: alles da");
    });

    /// <summary>Werfen, aufheben, hinstellen, neu laden, aufnehmen, sterben: In der Tasche bleibt jedes Magazin und jede Waffe, wie sie war.</summary>
    [Test]
    public static void ContentSurvivesEveryWayOfTheBag()
    {
        ItemStack mag = Mag(ItemIds.SmgMag, PistolHard, 23), other = Mag(ItemIds.SmgMag, Pistol, 5), shells = S(ItemIds.PistolCase, 31), gun = default;
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos at;
            using (var g = new BagServerTests.Game(dir))
            {
                g.Fresh();
                gun = GunState.WithLoad(g.Server.GunForTest(ItemIds.Smg, S(ItemIds.SmgMag)), Pistol, 21);
                g.Wear(0, ItemIds.LinenBag, mag, other, shells, gun);
                ItemStack[] Inside() => [.. Enumerable.Range(First, g.A.Inventory.Size - First).Select(i => g.A.Inventory[i]).Where(s => !s.IsEmpty)];
                Assert.True(Inside().SequenceEqual([mag, other, shells, gun]), "getragen");
                // werfen und wieder aufheben
                g.A.SelectSlot(B0);
                g.A.SendMove(g.A.StartPosition, 0, -1.5f, false);
                g.A.Drop(wholeStack: true);
                g.Wait(() => g.Lying(ItemIds.LinenBag).Count == 1, "liegt da");
                Assert.True(g.Server.LooseInsideForTest().Single().Where(s => !s.IsEmpty).SequenceEqual([mag, other, shells, gun]), "liegend");
                g.Wait(() => g.A.Inventory[B0].Id == ItemIds.LinenBag && Inside().SequenceEqual([mag, other, shells, gun]), "aufgehoben, unverändert");
                // hinstellen
                var floor = g.Feet.Offset(2, -1, 0);
                at = floor.Offset(0, 1, 0);
                g.A.SelectSlot(B0);
                g.Idle(150);
                g.A.UseBlock(floor, sneak: true);
                g.Wait(() => Bags.OfBlock(g.Block(at)) is not null, "steht da");
                Assert.True(g.Server.ContainerSlotsForTest(at).Where(s => !s.IsEmpty).SequenceEqual([mag, other, shells, gun]), "stehend");
            }
            using (var g = new BagServerTests.Game(dir))
            {
                g.Wait(() => Bags.OfBlock(g.Block(at)) is not null, "steht nach dem Laden noch da");
                Assert.True(g.Server.ContainerSlotsForTest(at).Where(s => !s.IsEmpty).SequenceEqual([mag, other, shells, gun]), "nach dem Laden");
                g.A.SelectSlot(0);
                g.Idle(150);
                g.A.UseBlock(at, sneak: true);
                g.Wait(() => g.A.Inventory[B0].Id == ItemIds.LinenBag && g.A.Inventory[First] == mag && g.A.Inventory[First + 3] == gun, "aufgenommen");
                Assert.True(g.A.Guns.Of(g.A.Inventory[First + 3])?[PartSlot.Magazine].Item == ItemIds.SmgMag, "die Bauart ist dieselbe");
                g.Server.HurtPlayerForTest("Anna", 1000);
                g.Wait(() => g.A.IsDead, "gestorben");
                var all = g.Server.StacksForTest();
                foreach (var s in (ItemStack[])[mag, other, shells, gun]) Assert.Equal(1, all.Count(x => x == s), "nach dem Tod genau einmal");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    /// <summary>Wild durcheinander: laden, entladen, umbauen, schießen und dabei Taschen tauschen, wegwerfen und wieder aufheben. Am Ende stimmt jede Zahl.</summary>
    [Test]
    public static void WildHandlingWithBagsNeverLosesOrDoublesARound() => HuntTests.Run(f =>
    {
        var rng = new Random(4107);
        f.Server.NoSpreadForTest = true;
        f.A.SendMove(f.A.StartPosition, 0, -1.5f, false); // was fällt, fällt vor die Füße
        f.A.SelectSlot(0);
        Put(f, 0, Armed(f, ItemIds.Smg, Pistol, 12, ItemIds.SmgMag));
        Put(f, 1, Armed(f, ItemIds.ModernPistol, PistolHard, 6, ItemIds.ModernPistolMagLong));
        Put(f, 2, S(PistolHard, 15));
        Wear(f, 0, ItemIds.Basket, Mag(ItemIds.SmgMagShort, PistolHard, 20), S(Pistol, 40));
        Wear(f, 1, ItemIds.LinenBag, Mag(ItemIds.SmgMag), S(ItemIds.Flint, 5), Mag(ItemIds.ModernPistolMag, Pistol, 2));
        const int plain = 12 + 40 + 2, hard = 20 + 15 + 6;
        for (int i = 0; i < 90; i++)
        {
            int slot = rng.Next(0, 4), field = rng.Next(First, First + 9), place = B0 + rng.Next(0, 3);
            switch (rng.Next(12))
            {
                case 0: f.A.SelectSlot(slot); break;
                case 1 or 2: f.A.Gun(GunAct.Load); break;
                case 3: f.A.Gun(GunAct.Stop); break;
                case 4: f.A.Gun(GunAct.Unload); break;
                case 5: f.A.Drop(wholeStack: rng.Next(2) == 0); break;
                case 6: f.A.FitGunPart(rng.Next(0, 3), PartSlot.Magazine, rng.Next(3) == 0 ? null : field); break;
                case 7: f.A.Gun(GunAct.Fire, HuntTests.East, 0.3); f.A.Gun(GunAct.Release); break;
                case 8: f.A.ClickSlot(SlotArea.Inventory, slot, 0); f.A.ClickSlot(SlotArea.Inventory, field, 0); f.A.ClickSlot(SlotArea.Inventory, slot, 0); break;
                case 9: f.A.ClickSlot(SlotArea.Inventory, place, 0); f.A.Gun(GunAct.Load); f.A.ClickSlot(SlotArea.Inventory, B0 + rng.Next(0, 4), 0); break;
                case 10: f.A.SelectSlot(place); f.A.Drop(wholeStack: true); f.A.SelectSlot(slot); break;
                case 11: f.A.ClickSlot(SlotArea.Inventory, field, 2); break;
            }
            f.Wait(rng.NextDouble() * 0.3);
        }
        f.A.Gun(GunAct.Stop);
        f.A.CloseInventory(); // was noch am Mauszeiger hängt, geht zurück
        f.Wait(1.5);
        var all = f.Server.StacksForTest();
        int fired = f.Events.OfType<ClientEvent.GunFired>().Count(), left = Rounds(all, Pistol) + Rounds(all, PistolHard);
        Assert.Equal(plain + hard, left + fired, $"Patronen: {left} übrig, {fired} verschossen");
        Assert.True(Rounds(all, Pistol) <= plain && Rounds(all, PistolHard) <= hard, "keine Sorte ist mehr geworden");
        Assert.Equal(5, Mags(f, all), "Magazine");
        Assert.Equal(fired, all.Where(s => s.Id == ItemIds.PistolCase).Sum(s => s.Count), "je Schuss eine Hülse");
        Assert.Equal(2, all.Count(s => GunState.Has(s.Id)), "Waffen");
        Assert.True(all.Count(s => s.Id == ItemIds.Basket) == 1 && all.Count(s => s.Id == ItemIds.LinenBag) == 1 && all.Where(s => s.Id == ItemIds.Flint).Sum(s => s.Count) == 5, "beide Taschen und was sonst darin war");
        Console.WriteLine($"    {fired} Schüsse, {left} Patronen übrig");
    });
}
