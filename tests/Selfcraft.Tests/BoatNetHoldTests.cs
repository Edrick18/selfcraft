using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using static Selfcraft.Tests.BoatNetTests;

namespace Selfcraft.Tests;

/// <summary>Einholen, Laderaum und Verderb: Vom Fang des Schleppnetzes geht kein Fisch verloren, und an Bord hält er so lange wie in einer Truhe.</summary>
public static class BoatNetHoldTests
{
    [Test]
    public static void WhatDoesNotFitStaysInTheNet()
    {
        using var g = new Game();
        int id = g.Spawn();
        var boat = g.Board(id);
        int slots = boat.Def.Storage;
        Assert.True(Out(g.Switch(id).Flags) && Out(boat.Flags), "ausgelegt");
        g.Server.FillNetForTest(id, Fish(FishKind.Pike, 20), Fish(FishKind.Cod, 8)); // Hechte liegen nur zu acht im Stapel
        ItemStack stone = new(ItemIds.Flint, 1);
        g.Server.SetHoldForTest(id, [.. Enumerable.Repeat(stone, slots - 2), Fish(FishKind.Pike, 5), ItemStack.Empty]);
        // während die Winde dreht, gilt kein neuer Befehl
        g.A.BoatAction(BoatAct.Net);
        g.Until(() => g.Server.NetForTest(id).Winch > 0, "die Winde dreht");
        int turning = g.Server.NetForTest(id).Winch;
        Assert.True(turning > 90 && turning <= 6 * GameServer.TicksPerSecond, $"ein volles Netz braucht fast sechs Sekunden ({turning} Takte)");
        g.A.BoatAction(BoatAct.Net);
        g.Ticks(10);
        var now = g.Server.NetForTest(id);
        Assert.True(!Out(now.Flags) && now.Winch > 0 && now.Winch < turning && Sum(now.Catch) == 28, "der zweite Druck ändert nichts, der Fang ist noch im Netz");
        g.Until(() => g.Server.NetForTest(id).Winch == 0, "oben");
        now = g.Server.NetForTest(id);
        Assert.Equal(5 + 8 + 3, Sum(now.Hold), "drei Hechte auf den Stapel, acht ins leere Feld");
        Assert.Equal(28 - 11, Sum(now.Catch), "der Rest bleibt im Netz");
        g.Until(() => !Out(boat.Flags) && System.Math.Abs(boat.Load - BoatNet.Load(now.Catch)) < 1e-4, "und das Spiel sieht es am Galgen");
        // solange nichts Platz hat, geschieht nichts, und hinaus geht es auch nicht
        now = g.Switch(id);
        Assert.True(!Out(now.Flags) && Sum(now.Catch) == 17, "kein Platz");
        g.Server.SetHoldForTest(id);
        now = g.Switch(id);
        Assert.True(!Out(now.Flags) && now.Catch.Length == 0 && Sum(now.Hold) == 17 && now.Load == 0, "mit Platz kommt der Rest hinein");
        Assert.True(now.Hold.All(h => h.Count <= ItemRegistry.MaxStack(h.Id) || h.IsEmpty), "in gewöhnlichen Stapeln");
        Assert.True(Out(g.Switch(id).Flags), "jetzt geht es wieder hinaus");
    }

    [Test]
    public static void TwoOnBoardShareTheNet()
    {
        using var g = new Game(second: true);
        int id = g.Spawn();
        g.Board(id);
        g.Board(id, g.B);
        Assert.True(g.B!.Aboard is { Seat: > 0 }, "Bernd ist Fahrgast");
        g.B.BoatAction(BoatAct.Net);
        g.Until(() => Out(g.A.Boats[id].Flags) && Out(g.B.Boats[id].Flags), "Bernd legt es aus, beide sehen es");
        g.Until(() => g.Server.NetForTest(id).Winch == 0, "draußen");
        g.Server.TowForTest(id, g.Rounds(0.36, 300));
        float load = (float)g.Server.NetForTest(id).Load;
        Assert.True(load > 0, "gefangen");
        g.Until(() => g.A.Boats[id].Load == load && g.B.Boats[id].Load == load, "beide sehen denselben Fang");
        g.A.BoatAction(BoatAct.Net);
        g.B.BoatAction(BoatAct.Net);
        g.Until(() => g.Server.NetForTest(id).Winch > 0, "die Winde dreht");
        g.Until(() => g.Server.NetForTest(id).Winch == 0, "eingeholt");
        var net = g.Server.NetForTest(id);
        Assert.True(!Out(net.Flags) && net.Catch.Length == 0 && Sum(net.Hold) > 0, "zwei Tasten zugleich sind ein Befehl");
        // vom Ufer aus nicht
        g.B.BoatAction(BoatAct.Leave);
        g.Until(() => g.B.Aboard is null, "Bernd ist ausgestiegen");
        g.B.BoatAction(BoatAct.Net);
        g.Ticks(6);
        Assert.True(!Out(g.Server.NetForTest(id).Flags), "wer nicht an Bord ist, kommt nicht daran");
    }

    [Test]
    public static void NothingIsLostWhenTheServerStops()
    {
        string dir;
        BlockPos feet;
        using (var g = new Game(keep: true))
        {
            (dir, feet) = (g.Dir, g.Feet);
            int id = g.Spawn();
            g.Board(id);
            g.Switch(id);
            g.Server.FillNetForTest(id, Fish(FishKind.Herring, 21, FishItems.Big), Fish(FishKind.Salmon, 3));
        }
        // das Netz war draußen
        using (var g = new Game(dir: dir, feet: feet, keep: true))
        {
            int id = g.Server.BoatsForTest().Single().Id;
            var net = g.Server.NetForTest(id);
            Assert.True(Out(net.Flags) && Sum(net.Catch) == 24 && net.Load > 0.5, $"es ist noch draußen und voll ({net.Load:0.00})");
            Assert.True(net.Catch.Any(c => c.Id == Fishes.ItemOf(FishKind.Herring) && c.Count == 21 && c.Extra == FishItems.Big), "mit denselben Fischen");
            g.Until(() => g.A.Aboard is not null, "Anna sitzt wieder darin");
            g.Until(() => g.A.Boats[id].Load == (float)net.Load, "und sieht es");
            g.A.BoatAction(BoatAct.Net);
            g.Until(() => g.Server.NetForTest(id).Winch > 0, "die Winde dreht");
        }
        // und dieses Mal mitten im Einholen
        using (var g = new Game(dir: dir, feet: feet))
        {
            int id = g.Server.BoatsForTest().Single().Id;
            var net = g.Server.NetForTest(id);
            Assert.True(!Out(net.Flags) && Sum(net.Catch) + Sum(net.Hold) == 24, "der Fang hängt am Galgen");
            g.Until(() => g.A.Aboard is not null, "Anna sitzt wieder darin");
            net = g.Switch(id);
            Assert.True(net.Catch.Length == 0 && Sum(net.Hold) == 24, "und kommt in den Laderaum");
        }
    }

    [Test]
    public static void SawingTheBoatApartGivesTheCatch() => SawApart(withBags: true);

    /// <summary>Nur mit der Schnellleiste passt nicht alles hinein: Der Rest liegt am Boden, verloren geht nichts.</summary>
    [Test]
    public static void WithoutBagsTheRestOfTheCatchLiesOnTheGround() => SawApart(withBags: false);

    private static void SawApart(bool withBags)
    {
        using var g = new Game();
        int id = g.Spawn(0, -6);
        g.Board(id);
        g.Switch(id);
        g.Server.FillNetForTest(id, Fish(FishKind.Herring, 11), Fish(FishKind.Pike, 2, FishItems.Small));
        g.A.BoatAction(BoatAct.Leave);
        g.Until(() => g.A.Aboard is null, "ausgestiegen");
        for (int i = 0; withBags && i < Inventory.BagSlots; i++) g.Server.WearBagForTest("Anna", i, ItemIds.SyntheticPack);
        g.Server.SetSlotForTest("Anna", 0, new ItemStack(ItemIds.CrankSaw, 1));
        g.Until(() => g.A.Inventory[0].Id == ItemIds.CrankSaw, "Säge");
        g.A.SelectSlot(0);
        g.A.SendMove(new Vec3d(g.Feet.X + 0.5, g.Feet.Y, g.Feet.Z - 1.1), 0, 0);
        g.Ticks(3);
        g.A.Attack(id);
        g.Until(() => g.Server.BoatsForTest().Length == 0, "zersägt");
        if (!withBags)
        {
            g.Until(() => g.Server.CountForTest(ItemIds.TrawlNet) == 1, "das Netz selbst");
            g.Ticks(60); // Zeit zum Aufheben, was noch hineinpasst
            var left = (g.Server.CountForTest(Fishes.ItemOf(FishKind.Herring)), g.Server.CountForTest(Fishes.ItemOf(FishKind.Pike)), g.Server.CountForTest(ItemIds.TrawlNet));
            Assert.Equal((11, 2, 1), left, "in der Schnellleiste und am Boden zusammen");
            return;
        }
        g.Until(() => g.Count(Fishes.ItemOf(FishKind.Herring)) == 11 && g.Count(Fishes.ItemOf(FishKind.Pike)) == 2, "alle Fische sind in der Tasche");
        Assert.Equal(1, g.Count(ItemIds.TrawlNet), "und das Netz selbst");
    }

    /// <summary>Ein Boot liegt offen auf dem See, eines in einer Grotte aus Stein, die so kühl ist wie ein Keller. Beide haben gleich frischen Fisch im Laderaum.</summary>
    [Test]
    public static void FishInTheHoldSpoilsSlowerWhereItIsCold()
    {
        using var g = new Game();
        var blocks = new List<(BlockPos, ushort)>();
        for (int x = 8; x <= 16; x++)
        for (int z = -22; z <= -14; z++)
        for (int y = -4; y <= 3; y++)
            if (x is 8 or 16 || z is -22 or -14 || y == 3) blocks.Add((g.Feet.Offset(x, y, z), BlockIds.Stone));
        g.Server.SetBlocks([.. blocks]);
        int open = g.Spawn(), cave = g.Server.SpawnBoatForTest(BoatKind.SailBoat, g.On(12, -18), 0);
        var herring = Fish(FishKind.Herring, 8);
        double outside = g.Server.StoreClimateAt(g.Feet.Offset(0, 0, -8))!.Value.Rate, inside = g.Server.StoreClimateAt(g.Feet.Offset(12, 0, -18))!.Value.Rate;
        Assert.True(inside < outside * 0.85, $"in der Grotte ist es kälter ({inside:0.00} gegen {outside:0.00})");

        g.Board(open);
        g.A.BoatAction(BoatAct.Hold);
        g.Until(() => g.A.Container is not null, "der Laderaum ist offen");
        foreach (int id in (int[])[open, cave]) g.Server.SetHoldForTest(id, herring);
        g.Until(() => Farming.IsStamped(g.Server.NetForTest(open).Hold[0]) && Farming.IsStamped(g.Server.NetForTest(cave).Hold[0]), "beide haben ihre Frist");
        g.Until(() => Farming.IsStamped(g.A.Container!.Slots[0]), "und das offene Fenster zeigt sie");

        // so lange, dass es bei der Wärme draußen gerade nicht mehr reicht, in der Kälte schon
        g.Server.PassDaysForTest(Farming.ShelfLifeDays(herring.Id) / System.Math.Sqrt(outside * inside));
        g.Until(() => g.Server.NetForTest(open).Hold[0].Id == ItemIds.Rot, "draußen ist der Fisch verdorben");
        g.Until(() => g.A.Container!.Slots[0].Id == ItemIds.Rot, "das sieht auch, wer den Laderaum offen hat");
        g.Ticks(50);
        Assert.True(g.Server.NetForTest(cave).Hold[0] is { Count: 8 } kept && kept.Id == herring.Id, "in der Grotte ist er noch gut");
    }

    [Test]
    public static void TheCatchStaysFreshInTheWaterAndNotOnTheGallows()
    {
        using var g = new Game();
        int id = g.Spawn();
        g.Board(id);
        g.Switch(id);
        var herring = Fish(FishKind.Herring, 7);
        double life = Farming.ShelfLifeDays(herring.Id);
        g.Server.FillNetForTest(id, herring);
        g.Server.PassDaysForTest(life * 20);
        g.Ticks(90);
        Assert.True(g.Server.NetForTest(id).Catch is [{ Count: 7, Data: 0 } fresh] && fresh.Id == herring.Id, "im Wasser altert nichts");

        // Der Laderaum ist voll bis auf einen Hering mit Frist: Auf seinen Stapel passt der frische Fang gerade noch, wie im Inventar.
        var def = Boats.Get(BoatKind.Trawler);
        ItemStack[] full = [.. Enumerable.Repeat(new ItemStack(ItemIds.Flint, 1), def.Storage)];
        g.Server.SetHoldForTest(id, [herring.WithCount(1), .. full.Skip(1)]);
        g.Until(() => Farming.IsStamped(g.Server.NetForTest(id).Hold[0]), "die im Laderaum haben ihre Frist");
        var net = g.Switch(id);
        Assert.True(net.Catch.Length == 0 && net.Hold[0] is { Count: 8 } both && Farming.IsStamped(both), "frisch und gestempelt liegen auf einem Stapel");

        // Nun ist gar kein Platz: Was am Galgen hängt, bekommt eine Frist und verdirbt.
        g.Switch(id);
        g.Server.SetHoldForTest(id, full);
        g.Server.FillNetForTest(id, herring);
        net = g.Switch(id);
        Assert.True(net.Catch is [{ Count: 7 }], "der Fang hängt am Galgen");
        g.Until(() => Farming.IsStamped(g.Server.NetForTest(id).Catch[0]), "dort hat er eine Frist");
        int stamp = g.Server.NetForTest(id).Catch[0].Data;
        g.Server.FillNetForTest(id, herring.WithCount(4) with { Data = stamp }, herring.WithCount(3));
        // die Frist gilt für alle; um ein paar Minuten rückt sie weiter, weil Fisch dort langsamer verdirbt als im Rucksack
        Assert.True(g.Server.NetForTest(id).Catch is [{ Count: 7 } one] && one.Data - stamp is >= 0 and < 10, "auch im Netz ist es ein Stapel");
        g.Server.PassDaysForTest(life * 11); // langsamer als ein Zehntel verdirbt nichts
        g.Until(() => g.Server.NetForTest(id).Catch[0].Id == ItemIds.Rot, "und verdirbt");
        int rot = g.Server.NetForTest(id).Catch[0].Count;
        Assert.True(g.Server.NetForTest(id).Load > 0, "das Netz ist damit nicht leer");
        g.Server.SetHoldForTest(id);
        net = g.Switch(id);
        Assert.True(net.Catch.Length == 0 && net.Load == 0 && net.Hold.Any(h => h.Id == ItemIds.Rot && h.Count == rot), "mit Platz kommt es in den Laderaum");
    }
}
