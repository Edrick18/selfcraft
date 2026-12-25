using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Klopfen und Schmieden „von selbst“: jede Vorlage wird fertig, nichts zerspringt, und es geht nicht zu schnell.</summary>
public static class AutoWorkTests
{
    private static readonly WorkKind[] Stones = [.. Enumerable.Range(1, 40).Select(i => (WorkKind)i).Where(Workpieces.IsKnapping)];

    [Test]
    public static void EveryStoneComesOutWholeAndTakesItsTime()
    {
        Assert.True(Stones.Length >= 2, $"{Stones.Length} klopfbare Steine");
        double quickest = 999, longest = 0;
        foreach (var kind in Stones)
        foreach (var r in Workpieces.For(kind))
        {
            var w = new Workpiece { Kind = kind };
            w.Begin(r);
            int waste = w.Wrong();
            var last = WorkResult.Nothing;
            int chips = 0;
            while (AutoWork.NextChip(w) is var (x, y))
            {
                last = w.Apply(add: false, x, y, 0, 1);
                Assert.True(last is WorkResult.Changed or WorkResult.Done, $"{ItemRegistry.Get(r.Output.Id).Name}: {last} bei {x}/{y}");
                chips++;
            }
            Assert.True(last == WorkResult.Done && chips == waste, $"{ItemRegistry.Get(r.Output.Id).Name}: fertig nach {chips} von {waste} Würfeln");
            double seconds = System.Math.Ceiling(chips / (double)AutoWork.KnapChips) * AutoWork.KnapSeconds;
            quickest = System.Math.Min(quickest, seconds);
            longest = System.Math.Max(longest, seconds);
        }
        Console.WriteLine($"    Klopfen von selbst: {quickest:0} bis {longest:0} Sekunden");
        Assert.True(quickest >= 8 && longest <= 30, $"{quickest:0} bis {longest:0} Sekunden");
        var clay = new Workpiece { Kind = WorkKind.Clay };
        clay.Begin(Workpieces.For(WorkKind.Clay).First());
        Assert.True(AutoWork.NextChip(clay) is null, "Ton formt sich nicht von selbst");
    }

    [Test]
    public static void SmithingAloneIsSlowerThanTheMachines()
    {
        double pace = AutoWork.SmithMoves / AutoWork.SmithSeconds;
        double helve = HelveMotion.StrikesPerSecond(PowerNet.SteamSpin) * GameServer.TripHammerMovesPerStrike;
        Assert.True(pace < helve && pace < Steam.HammerStrikes * Steam.HammerMovesPerStrike, $"{pace:0.0} Züge je Sekunde, Hammerwerk {helve:0.0}");
        var seconds = Forging.All.Select(r => SmithSolver.Plan(SmithPiece.Start(r, 7)).Count / pace).Order().ToArray();
        Console.WriteLine($"    Schmieden von selbst: {seconds[0]:0} bis {seconds[^1]:0} Sekunden, Mitte {seconds[seconds.Length / 2]:0}");
        Assert.True(seconds[seconds.Length / 2] is > 15 and < 45, "ein übliches Werkstück braucht eine halbe Minute");
        Assert.True(!SmithPiece.Start(Forging.All[0], 7).Apply(SmithMode.Auto, 7, 7, 0), "der Modus ist kein eigener Schlag");
    }

    [Test]
    public static void TheBeatHoldsHoweverFastTheClicksCome()
    {
        double next = 0;
        int struck = 0;
        for (int i = 0; i < 2000; i++)
            if (AutoWork.Beat(ref next, 100 + i * 0.01, 0.4)) struck++;
        Assert.True(struck is >= 50 and <= 52, $"{struck} Schläge in 20 Sekunden");
        // eine Nachricht verspätet sich, die nächste kommt dafür knapp hinterher: beide zählen
        next = 0;
        Assert.True(AutoWork.Beat(ref next, 10, 0.4) && AutoWork.Beat(ref next, 10.55, 0.4) && AutoWork.Beat(ref next, 10.8, 0.4), "ein Ruckeln im Netz kostet keinen Schlag");
        Assert.True(!AutoWork.Beat(ref next, 10.85, 0.4), "aber gleich danach ist es zu früh");
    }

    [Test]
    public static void TheServerKnapsAndForgesByItself()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = System.Net.IPAddress.Loopback,
                ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false, // Feuer und Abkühlen im Tempo des Spiels: Die Hitze muss reichen
            });
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            var chats = new List<string>();
            void Pump() => a.Poll(e => { if (e is ClientEvent.Chat c) chats.Add(c.Text); });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            server.SetOffHandForTest("Anna", new ItemStack(ItemIds.SteelTongs, 1)); // Heißes trägt man nur mit der Zange
            BlockPos ground = feet.Offset(1, -1, 0), spot = feet.Offset(1, 0, 0), anvil = feet.Offset(-1, 0, 1);
            server.SetBlocks((ground, BlockIds.Granite), (spot, BlockIds.Air), (spot.Offset(0, 1, 0), BlockIds.Air), (anvil.Offset(0, -1, 0), BlockIds.Granite),
                (anvil, BlockIds.AnvilSouth), (anvil.Offset(0, 1, 0), BlockIds.Air));
            Assert.Eventually(() => a.World.GetBlock(ground) == BlockIds.Granite && a.World.GetBlock(anvil) == BlockIds.AnvilSouth, Pump, "Bühne steht");
            void Hold(int slot, ItemStack stack)
            {
                server.SetSlotForTest("Anna", slot, stack);
                a.SelectSlot(slot);
                Assert.Eventually(() => a.Inventory[slot].Id == stack.Id && a.Inventory[slot].Count == stack.Count, Pump, "in der Hand");
            }
            Workpiece? Stone() => a.Workpieces.GetValueOrDefault(spot);

            // ---- Klopfen: vorher zu viele Klicks auf einmal bringen nichts, dann bis zum fertigen Beilkopf durchhalten
            var axe = Workpieces.Making(ItemRegistry.Head(FlintHead.Axe)).Single();
            Hold(0, new ItemStack(ItemIds.Flint, 1));
            a.UseBlock(ground);
            Assert.Eventually(() => Stone() is not null, Pump, "Stein liegt");
            a.WorkAction(spot, WorkActionKind.Auto);
            a.WorkAction(spot, WorkActionKind.Select, axe.Id);
            Assert.Eventually(() => Stone()?.Recipe == axe.Id, Pump, "ohne Vorlage geschieht nichts, mit ihr geht es los");
            int waste = Stone()!.Wrong();
            for (int i = 0; i < 60; i++) a.WorkAction(spot, WorkActionKind.Auto);
            Assert.Eventually(() => Stone()?.Wrong() < waste, Pump, "der erste Schlag sitzt");
            Thread.Sleep(200);
            Pump();
            Assert.True(waste - Stone()!.Wrong() <= 2 * AutoWork.KnapChips, $"sechzig Klicks auf einmal: {waste - Stone()!.Wrong()} Würfel ab");
            void Until(Func<bool> done, Action strike, int ms, string what)
            {
                var beat = System.Diagnostics.Stopwatch.StartNew();
                Assert.Eventually(done, () =>
                {
                    Pump();
                    if (beat.ElapsedMilliseconds < 100) return;
                    beat.Restart();
                    strike();
                }, what, ms);
            }
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Until(() => Stone() is null, () => a.WorkAction(spot, WorkActionKind.Auto), 60000, "Beilkopf fertig");
            Assert.Eventually(() => a.Inventory.CountOf(axe.Output.Id) == 1, Pump, "Beilkopf im Gepäck");
            Assert.True(watch.Elapsed.TotalSeconds > 0.7 * waste / AutoWork.KnapChips * AutoWork.KnapSeconds, $"nicht zu schnell ({watch.Elapsed.TotalSeconds:0.0} s für {waste} Würfel)");
            Assert.True(!chats.Any(c => c.Contains("zersprungen")) && a.World.GetBlock(ground) == BlockIds.Granite, "nichts zersprungen, der Boden ist noch da");

            // ---- Schmieden: Stück mit Vorlage, die einen zweiten Barren braucht
            ushort cu = Metals.Ingot(Metal.Copper);
            var pick = Forging.For(cu).First(r => r.Output.Id == Metals.Tool(Metal.Copper, MetalTool.Pickaxe));
            Assert.True(pick.Ingots == 2, "zwei Barren");
            Hold(1, Heat.With(new ItemStack(cu, 1), 1000));
            a.UseBlock(anvil);
            Assert.Eventually(() => a.Smith is not null, Pump, "Vorlagenwahl");
            a.SmithAction(SmithActionKind.Select, anvil, recipe: pick.Id);
            Assert.Eventually(() => a.PieceOn(anvil)?.Recipe == pick.Id, Pump, "Spitzhacke gewählt");
            Hold(2, new ItemStack(Metals.Tool(Metal.Bronze, MetalTool.Hammer), 1));
            chats.Clear();
            var before = a.PieceOn(anvil)!.Voxels.ToArray();
            void Strike() => a.SmithAction(SmithActionKind.Hammer, anvil, mode: SmithMode.Auto);
            Until(() => chats.Any(c => c.Contains("glühenden")), Strike, 5000, "er sagt, dass ein Barren fehlt");
            Assert.True(chats.Count(c => c.Contains("glühenden")) == 1 && a.PieceOn(anvil)!.Voxels.SequenceEqual(before), "einmal, und das Stück bleibt, wie es ist");
            server.SetSlotForTest("Anna", 3, Heat.With(new ItemStack(cu, 1), 1080));
            Until(() => a.PieceOn(anvil)?.Volume == 2 * Forging.VoxelsPerIngot && a.Inventory[3].IsEmpty, Strike, 5000, "den glühenden Barren aus dem Gepäck legt er selbst nach");
            int wrong = a.PieceOn(anvil)!.Wrong();
            for (int i = 0; i < 60; i++) Strike();
            Assert.Eventually(() => !a.PieceOn(anvil)!.Voxels.SequenceEqual(before), Pump, "er schlägt");
            Until(() => a.PieceOn(anvil)!.Wrong() < wrong - 6, Strike, 15000, "das Stück nähert sich der Vorlage");
            // den Rest nimmt der Planer vorweg bis auf die letzten Züge, damit der Test nicht eine halbe Minute hämmert
           
            Thread.Sleep(300); // der letzte Schlag ist noch unterwegs
            Pump();
            var plan = SmithSolver.Plan(a.PieceOn(anvil)!);
            foreach (var m in plan.Take(plan.Count - 8)) a.SmithMove(anvil, m);
            Until(() => a.Inventory.CountOf(pick.Output.Id) == 1, Strike, 15000, "Spitzhacke fertig");
            Assert.True(!a.Anvils.ContainsKey(anvil), "der Amboss ist frei");
            Assert.True(a.Inventory[2].Data > 0, "der Hammer nutzt sich dabei ab");

            // ---- zu kalt: kein Schlag
            Hold(1, Heat.With(new ItemStack(cu, 1), 1000));
            a.UseBlock(anvil);
            Assert.Eventually(() => a.Smith is not null, Pump, "Vorlagenwahl");
            a.SmithAction(SmithActionKind.Select, anvil, recipe: pick.Id);
            Assert.Eventually(() => a.PieceOn(anvil)?.Recipe == pick.Id, Pump, "wieder eine Spitzhacke");
            server.PutInContainerForTest(anvil, ContainerRules.AnvilInputSlot, Heat.With(a.Anvils[anvil].Item, 200));
            a.SelectSlot(2);
            chats.Clear();
            var cold = a.PieceOn(anvil)!.Voxels.ToArray();
            Until(() => chats.Any(c => c.Contains("Zu kalt")), Strike, 5000, "zu kalt");
            Assert.True(a.PieceOn(anvil)!.Voxels.SequenceEqual(cold), "kaltes Metall gibt nicht nach");
        }
        finally { try { Directory.Delete(dir, true); } catch { /* egal */ } }
    }
}
