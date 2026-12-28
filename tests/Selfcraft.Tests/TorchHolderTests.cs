using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Fackelhalter: Tabelle und Rezepte, Setzen nur an Wände, Fackel hineinstecken und herausnehmen, Licht, Regen, Anzünden (auch der
/// abgebrannten Fackel), Abbauen und Herunterfallen, Speichern, alte Herd-Kennungen.
/// </summary>
public static class TorchHolderTests
{
    /// <summary>Angeklickte Seiten wie in <see cref="StorageParts.FaceOf"/>: die Westseite einer Wand im Osten, die Oberseite eines Bodens.</summary>
    private const int West = 1, Top = 2;

    /// <summary>Die Wand steht im Osten: dorthin zeigt der Halter.</summary>
    private const int East = 1;

    private static ushort Holder(HolderState state, int kind = 0, int facing = East) => TorchHolders.Make(TorchHolders.Kinds[kind], state, facing);

    private static ushort Empty => Holder(HolderState.Empty);
    private static ushort Lit => Holder(HolderState.Lit);
    private static ushort Unlit => Holder(HolderState.Unlit);

    [Test]
    public static void OnlyWaterAboveOrBesidePutsTheTorchOut()
    {
        using var rig = new LampTests.Rig();
        var at = rig.At(2, 1);
        rig.Build((rig.At(3, 1), BlockIds.Stone), (at, Lit));
        void Wait()
        {
            for (int i = 0; i < 30; i++) { rig.Pump(); Thread.Sleep(40); }
        }

        // Wasser darunter löscht nicht
        rig.Build((rig.At(2, 0), BlockIds.Water));
        Wait();
        Assert.Equal(Lit, rig.Block(at), "Wasser unter dem Halter");

        rig.Build((rig.At(2, 1, 1), BlockIds.Water));
        Assert.Eventually(() => rig.Block(at) == Unlit, rig.Pump, "Wasser daneben löscht");

        // eine brennende Fackel in den nassen Halter geht gleich wieder aus
        rig.Server.SetBlocks((at, Empty));
        Assert.Eventually(() => rig.Block(at) == Empty, rig.Pump, "Halter leer");
        rig.Hold(BlockIds.Torch, 1);
        rig.Client.UseBlock(at);
        Assert.Eventually(() => rig.Block(at) == Unlit, rig.Pump, "im Nassen erlischt sie");

        rig.Server.SetBlocks((rig.At(2, 1, 1), BlockIds.Air), (rig.At(2, 2), BlockIds.Water), (at, Lit));
        Assert.Eventually(() => rig.Block(at) == Unlit, rig.Pump, "Wasser darüber löscht");
    }

    [Test]
    public static void TheTableAndTheRecipes()
    {
        Assert.Equal(6, TorchHolders.Kinds.Length, "fünf Metalle und der alte");
        foreach (var kind in TorchHolders.Kinds)
            for (int n = 0; n < TorchHolders.Variants; n++)
            {
                ushort id = (ushort)(kind.First + n);
                var def = BlockRegistry.Get(id);
                var state = TorchHolders.StateOf(id);
                string what = $"{def.Name} {n}";
                Assert.True(TorchHolders.Of(id) == kind && TorchHolders.Make(kind, state, TorchHolders.FacingOf(id)) == id, $"{what}: Tabelle");
                Assert.True(def is { Solid: false, Interactable: true, NeedsSupport: false } && def.Drop == kind.First && def.Box == TorchHolders.Box(n & 3), $"{what}: Block");
                Assert.Equal(state == HolderState.Lit ? 14 : 0, BlockRegistry.Emission(id), $"{what}: Licht");
                Assert.Equal(n == 0, ItemCatalog.Listed.Any(d => d.Id == id), $"{what}: im Verzeichnis");
                Assert.True(!Weather.StopsRain(id), $"{what}: kein Dach");
                Assert.Equal(Sound.None, Sounds.Spot(id), $"{what}: still");
                Assert.True(!Facings.Has(id) && ContainerRules.KindOf(id) == ContainerKind.None && !Chiseled.CanChisel(id), $"{what}: sonst nichts");
                Assert.Equal(TorchHolders.TorchIn(id), Lamps.TorchState(id), $"{what}: Fackel darin");

                bool lit = state == HolderState.Lit, unlit = state == HolderState.Unlit;
                Assert.Equal(lit, GameServer.LightsTorch(id), $"{what}: zündet Fackeln in der Hand");
                Assert.Equal(lit ? GameServer.LightTorchSeconds : 0, GameServer.IgniteSecondsWith(id, BlockIds.TorchUnlit), $"{what}: unangezündete Fackel davor");
                Assert.Equal(unlit ? 1 : 0, GameServer.IgniteSecondsWith(id, BlockIds.Torch), $"{what}: brennende Fackel davor");
                Assert.Equal(unlit ? 1 : 0, GameServer.IgniteSecondsWith(id, ItemIds.FireDrill), $"{what}: Feuerbohrer");

                // Was fällt: der Halter, dazu die Fackel darin
                var drops = BlockDrops.Roll(id, null, new Random(1));
                Assert.Equal(1, drops.Where(d => d.Id == kind.First).Sum(d => d.Count), $"{what}: ein Halter");
                Assert.Equal(lit ? 1 : 0, drops.Where(d => d.Id == BlockIds.Torch).Sum(d => d.Count), $"{what}: brennende Fackel");
                Assert.Equal(unlit ? 1 : 0, drops.Where(d => d.Id == BlockIds.TorchUnlit).Sum(d => d.Count), $"{what}: erloschene Fackel");
            }

        foreach (var kind in TorchHolders.Kinds)
        {
            var recipes = Recipes.All.Where(r => r.Output.Id == kind.First).ToArray();
            if (kind.Metal is not { } metal)
            {
                Assert.Equal(0, recipes.Length, "den alten Halter baut man nicht");
                continue;
            }
            Assert.Equal(1, recipes.Length, $"{kind.Name}: ein Rezept");
            var grid = new ItemStack[Recipes.GridSize];
            var made = recipes[0];
            for (int i = 0; i < made.Inputs.Length; i++) grid[made.SlotOf(i)] = new ItemStack(made.Inputs[i], made.Amount(i));
            Assert.True(Recipes.Match(grid)?.Output is { Count: 2 } output && output.Id == kind.First, $"{kind.Name}: zwei Bleche geben zwei Halter");
            Assert.True(made.Inputs.Length == 2 && made.Inputs.All(x => x != ItemIds.Stick), $"{kind.Name}: Metall ohne Stock, wie in Vintage Story");
        }
        Assert.Equal(Recipes.All.Count(), Recipes.All.Select(r => r.Id).Distinct().Count(), "Rezeptnummern sind eindeutig");
    }

    [Test]
    public static void HoldersOnlyHangOnWalls()
    {
        using var rig = new LampTests.Rig();
        rig.Build((rig.At(0, -1), BlockIds.Stone), (rig.At(2, -1), BlockIds.Stone), (rig.At(3), BlockIds.Stone), (rig.At(3, 1), BlockIds.Stone));
        ushort item = TorchHolders.Kinds[0].First;
        rig.Hold(item, 3);
        rig.Client.RequestPlace(rig.At(0), Top);
        Assert.Eventually(() => rig.Chats.Contains("Der Fackelhalter braucht eine feste Wand."), rig.Pump, "der Server sagt, warum nicht");
        Assert.True(rig.Block(rig.At(0)) == BlockIds.Air && rig.Client.Inventory[0].Count == 3, "nichts gesetzt, nichts verbraucht");

        rig.Place(rig.At(2), West, Empty, "an die angeklickte Wand, leer");
        rig.Place(rig.At(2, 1), -1, Empty, "ohne angeklickte Seite in Blickrichtung an die Wand");
        Assert.Eventually(() => rig.Client.Inventory[0].Count == 1, rig.Pump, "zwei verbraucht");
    }

    [Test]
    public static void TorchesGoInAndComeOut()
    {
        using var rig = new LampTests.Rig();
        rig.Build((rig.At(2, -1), BlockIds.Stone), (rig.At(3), BlockIds.Stone), (rig.At(2), Empty));
        var spot = rig.At(2);

        void Becomes(ushort id, string what) => Assert.Eventually(() => rig.Block(spot) == id, rig.Pump, what);
        void Nothing(ushort id, ushort item, int count, string what)
        {
            rig.Client.UseBlock(spot);
            rig.Settled(item);
            Assert.True(rig.Block(spot) == id && rig.Client.Inventory[0].Id == item && rig.Client.Inventory[0].Count == count, what);
        }
        void EmptyHand()
        {
            rig.Server.ClearInventoryForTest("Anna");
            rig.Stand();
            Assert.Eventually(() => rig.Client.Inventory[0].IsEmpty, rig.Pump, "leere Hand");
        }
        int Light() => LightRegion.At(rig.Client.World, spot.X, spot.Y, spot.Z).Block;

        Assert.Equal(0, Light(), "leer: dunkel");
        rig.Hold(ItemIds.Stick, 1);
        Nothing(Empty, ItemIds.Stick, 1, "ein Stock kommt nicht hinein");

        rig.Hold(BlockIds.Torch, 2);
        rig.Client.UseBlock(spot);
        Becomes(Lit, "brennende Fackel hineingesteckt");
        Assert.Eventually(() => rig.Client.Inventory[0].Count == 1, rig.Pump, "eine verbraucht");
        Assert.Equal(14, Light(), "Licht wie eine Fackel");
        Assert.True(rig.Server.BlockTimerHoursLeftForTest(spot) is > 1e8, "sie brennt ewig");
        // selbst ein fälliger Zeitgeber löscht sie nicht
        rig.Server.SetBlockTimerForTest(spot, 0);
        Thread.Sleep(1500);
        rig.Pump();
        Assert.Equal(Lit, rig.Block(spot), "sie brennt nie ab");

        rig.Client.UseBlock(spot);
        Becomes(Empty, "mit derselben Fackel in der Hand wieder herausgenommen");
        Assert.Eventually(() => rig.Client.Inventory.CountOf(BlockIds.Torch) == 2, rig.Pump, "Fackel zurück");

        rig.Hold(BlockIds.Torch, 1);
        rig.Client.UseBlock(spot);
        Becomes(Lit, "letzte Fackel hineingesteckt");
        rig.Hold(BlockIds.TorchUnlit, 1);
        Nothing(Lit, BlockIds.TorchUnlit, 1, "die andere Fackel nimmt nichts heraus");
        rig.Hold(ItemIds.Stick, 1);
        Nothing(Lit, ItemIds.Stick, 1, "ein Stock auch nicht");
        EmptyHand();
        rig.Client.UseBlock(spot);
        Becomes(Empty, "mit leerer Hand herausgenommen");
        Assert.Eventually(() => rig.Client.Inventory[0] is { Id: BlockIds.Torch, Count: 1 }, rig.Pump, "sie ist in der Hand");

        rig.Hold(BlockIds.TorchUnlit, 1);
        rig.Client.UseBlock(spot);
        Becomes(Unlit, "erloschene Fackel hineingesteckt");
        Assert.Eventually(() => rig.Client.Inventory[0].IsEmpty, rig.Pump, "verbraucht");
        Assert.Equal(0, Light(), "erloschen: dunkel");
        rig.Hold(BlockIds.Torch, 1);
        Nothing(Unlit, BlockIds.Torch, 1, "die brennende Fackel nimmt sie nicht heraus (mit ihr zündet man sie an)");
        rig.Hold(BlockIds.TorchUnlit, 1);
        rig.Client.UseBlock(spot);
        Becomes(Empty, "unangezündete wieder heraus");
        Assert.Eventually(() => rig.Client.Inventory.CountOf(BlockIds.TorchUnlit) == 2, rig.Pump, "zurück");
        Assert.Equal(0, rig.Server.LooseItemCount(BlockIds.Torch) + rig.Server.LooseItemCount(BlockIds.TorchUnlit), "nichts liegt herum");
    }

    [Test]
    public static void RainPutsOutOnlyHoldersUnderTheOpenSky()
    {
        using var rig = new LampTests.Rig();
        rig.Server.AirTemperatureForTest = 10;
        // zwei Halter nebeneinander an einer Wand, über dem zweiten ein Dach
        rig.Build((rig.At(2, -1), BlockIds.Stone), (rig.At(3), BlockIds.Stone), (rig.At(3, 0, 1), BlockIds.Stone), (rig.At(2, 2, 1), BlockIds.Planks),
            (rig.At(2), Empty), (rig.At(2, 0, 1), Empty));
        foreach (var p in new[] { rig.At(2), rig.At(2, 0, 1) })
        {
            rig.Hold(BlockIds.Torch, 1);
            rig.Client.UseBlock(p);
            Assert.Eventually(() => rig.Block(p) == Lit, rig.Pump, "Fackel drin");
        }
        rig.Server.WeatherForce = WeatherForce.Rain;
        Assert.Eventually(() => rig.Block(rig.At(2)) == Unlit, rig.Pump, "der Regen löscht sie", timeoutMs: 60000);
        Thread.Sleep(3000);
        rig.Pump();
        Assert.Equal(Lit, rig.Block(rig.At(2, 0, 1)), "unter dem Dach brennt sie weiter");
        Assert.True(rig.Server.BlockTimerHoursLeftForTest(rig.At(2)) is null, "erloschen ohne Zeitgeber");
    }

    [Test]
    public static void UnlitHoldersAndBurnedOutTorchesAreLitAgain()
    {
        using var rig = new LampTests.Rig();
        ushort wallTorch = Lamps.WallTorch(BlockIds.TorchBurnedOut, East);
        rig.Build((rig.At(1, -1), BlockIds.Stone), (rig.At(2, -1), BlockIds.Stone), (rig.At(3), BlockIds.Stone), (rig.At(3, 0, 1), BlockIds.Stone),
            (rig.At(1), BlockIds.TorchBurnedOut), (rig.At(2), wallTorch), (rig.At(2, 0, 1), Unlit));

        void Ignite(BlockPos p, double seconds)
        {
            rig.Client.Ignite(p, false);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (sw.Elapsed.TotalSeconds < seconds) { rig.Pump(); Thread.Sleep(10); }
            rig.Client.Ignite(p, true);
        }

        // Abgebrannte mit der brennenden Fackel: wieder 48 Stunden
        rig.Hold(BlockIds.Torch, 1);
        foreach (var (p, lit) in new[] { (rig.At(1), BlockIds.Torch), (rig.At(2), Lamps.WallTorch(BlockIds.Torch, East)) })
        {
            Ignite(p, 1);
            Assert.Eventually(() => rig.Block(p) == lit, rig.Pump, "wieder angezündet");
            Assert.True(rig.Server.BlockTimerHoursLeftForTest(p) is > 47 and <= 48, "brennt wieder 48 Stunden");
        }
        // Halter mit erloschener Fackel: brennt danach ewig
        Ignite(rig.At(2, 0, 1), 1);
        Assert.Eventually(() => rig.Block(rig.At(2, 0, 1)) == Lit, rig.Pump, "im Halter angezündet");
        Assert.True(rig.Server.BlockTimerHoursLeftForTest(rig.At(2, 0, 1)) is > 1e8, "ewig");

        // Am Halter zündet man die ganze unangezündete Hand an
        rig.Hold(BlockIds.TorchUnlit, 3);
        Ignite(rig.At(2, 0, 1), GameServer.LightTorchSeconds);
        Assert.Eventually(() => rig.Client.Inventory.CountOf(BlockIds.Torch) == 3, rig.Pump, "alle drei brennen");
        Assert.Equal(Lit, rig.Block(rig.At(2, 0, 1)), "der Halter behält seine Fackel");

        // Feuerbohrer: es raucht auch mal nur, darum mehrmals
        rig.Server.SetBlocks((rig.At(2, 0, 1), Unlit), (rig.At(1), BlockIds.TorchBurnedOut));
        Assert.Eventually(() => rig.Block(rig.At(2, 0, 1)) == Unlit && rig.Block(rig.At(1)) == BlockIds.TorchBurnedOut, rig.Pump, "wieder aus");
        rig.Hold(ItemIds.FireDrill, 1);
        foreach (var (p, lit) in new[] { (rig.At(2, 0, 1), Lit), (rig.At(1), BlockIds.Torch) })
        {
            for (int i = 0; i < 40 && rig.Block(p) != lit; i++)
            {
                Ignite(p, 0.85);
                var sw = System.Diagnostics.Stopwatch.StartNew();
                while (sw.Elapsed.TotalSeconds < 0.1) { rig.Pump(); Thread.Sleep(10); }
            }
            Assert.Eventually(() => rig.Block(p) == lit, rig.Pump, "mit dem Feuerbohrer angezündet");
        }

        // Abgebrannt abbauen gibt eine unangezündete Fackel, stehend wie an der Wand
        rig.Server.SetBlocks((rig.At(1), BlockIds.TorchBurnedOut), (rig.At(2), wallTorch));
        rig.Server.ClearInventoryForTest("Anna");
        rig.Stand();
        Assert.Eventually(() => rig.Block(rig.At(1)) == BlockIds.TorchBurnedOut && rig.Block(rig.At(2)) == wallTorch && rig.Client.Inventory[0].IsEmpty, rig.Pump, "abgebrannt");
        rig.Client.RequestBreak(rig.At(1));
        rig.Client.RequestBreak(rig.At(2));
        Assert.Eventually(() => rig.Total(BlockIds.TorchUnlit) == 2, rig.Pump, "zwei unangezündete");
    }

    [Test]
    public static void BrokenAndFallenHoldersGiveHolderAndTorch()
    {
        using var rig = new LampTests.Rig();
        ushort item = TorchHolders.Kinds[0].First;
        rig.Build((rig.At(2, -1), BlockIds.Stone), (rig.At(3), BlockIds.Stone), (rig.At(3, 0, 1), BlockIds.Stone), (rig.At(3, 0, 2), BlockIds.Stone),
            (rig.At(2), Empty), (rig.At(2, 0, 1), Empty), (rig.At(2, 0, 2), Empty));
        rig.Hold(BlockIds.Torch, 1);
        rig.Client.UseBlock(rig.At(2));
        Assert.Eventually(() => rig.Block(rig.At(2)) == Lit, rig.Pump, "brennt");
        rig.Server.ClearInventoryForTest("Anna");
        // weit genug weg, damit nichts aufgesammelt wird, und nah genug zum Abbauen
        rig.Client.SendMove(new Vec3d(rig.O.X - 1.5, rig.O.Y, rig.O.Z + 0.5), -MathF.PI / 2, 0);

        rig.Client.RequestBreak(rig.At(2));
        Assert.Eventually(() => rig.Block(rig.At(2)) == BlockIds.Air, rig.Pump, "abgebaut");
        Assert.Eventually(() => rig.Total(item) == 1 && rig.Total(BlockIds.Torch) == 1, rig.Pump, "Halter und Fackel");
        // der nie fällige Zeitgeber geht mit dem Block
        rig.Server.SetBlocks((rig.At(2), Lit));
        Assert.Eventually(() => rig.Block(rig.At(2)) == Lit, rig.Pump, "wieder gesetzt");
        Assert.True(rig.Server.BlockTimerHoursLeftForTest(rig.At(2)) is null, "kein alter Zeitgeber übrig");

        // Wand weg: brennend, erloschen und leer fallen herunter, mit ihren Fackeln
        rig.Server.SetBlocks((rig.At(2, 0, 1), Unlit));
        Assert.Eventually(() => rig.Block(rig.At(2, 0, 1)) == Unlit, rig.Pump, "erloschene Fackel");
        rig.Server.SetBlocks((rig.At(3), BlockIds.Air), (rig.At(3, 0, 1), BlockIds.Air), (rig.At(3, 0, 2), BlockIds.Air));
        Assert.Eventually(() => rig.Block(rig.At(2)) == BlockIds.Air && rig.Block(rig.At(2, 0, 1)) == BlockIds.Air && rig.Block(rig.At(2, 0, 2)) == BlockIds.Air,
            rig.Pump, "ohne Wand heruntergefallen");
        Assert.Eventually(() => rig.Total(item) == 4 && rig.Total(BlockIds.Torch) == 2 && rig.Total(BlockIds.TorchUnlit) == 1, rig.Pump, "nichts geht verloren");
    }

    [Test]
    public static void HoldersSurviveSavingAndLoading()
    {
        string dir = MechanicsTests.TempDir();
        ushort item = TorchHolders.Old.First;
        BlockPos spot = default;
        try
        {
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                spot = MechanicsTests.Area(a, Pump).Offset(0, 0, 2);
                server.SetBlocks((spot.Offset(1, 0, 0), BlockIds.Stone), (spot.Offset(1, 0, 1), BlockIds.Stone), (spot.Offset(1, 0, 2), BlockIds.Stone),
                    (spot, Holder(HolderState.Empty)), (spot.Offset(0, 0, 1), Holder(HolderState.Unlit, 4)), (spot.Offset(0, 0, 2), Holder(HolderState.Empty, 5)));
                server.ClearInventoryForTest("Anna");
                server.SetSlotForTest("Anna", 0, new ItemStack(BlockIds.Torch, 1));
                server.SetSlotForTest("Anna", 1, new ItemStack(item, 7));
                a.SelectSlot(0);
                a.SendMove(new Vec3d(spot.X - 1.5, spot.Y, spot.Z + 0.5), -MathF.PI / 2, 0);
                Assert.Eventually(() => a.World.GetBlock(spot) == Empty && a.Inventory[0].Id == BlockIds.Torch && a.Inventory[1].Id == item, Pump, "Aufbau");
                a.UseBlock(spot);
                Assert.Eventually(() => a.World.GetBlock(spot) == Lit, Pump, "brennt");
            }
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                Assert.Eventually(() => a.World.GetBlock(spot) == Lit && a.World.GetBlock(spot.Offset(0, 0, 1)) == Holder(HolderState.Unlit, 4)
                                        && a.World.GetBlock(spot.Offset(0, 0, 2)) == Holder(HolderState.Empty, 5), Pump, "die Halter nach dem Neustart");
                Assert.True(server.BlockTimerHoursLeftForTest(spot) is > 1e8, "die Fackel steht weiter bei den Zeitgebern (für den Regen)");
                Assert.Eventually(() => a.Inventory[1] is { Count: 7 } stack && stack.Id == item, Pump, "Halter im Gepäck");
            }
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }

    [Test]
    public static void RetiredStoveNumbersStillBecomeStoves()
    {
        var chunk = new Chunk(new ChunkPos(0, 0, 0));
        for (int i = 0; i < 16; i++) chunk.Set(i, 0, 0, (ushort)(954 + i));
        chunk.Set(0, 1, 0, Lit);
        var loaded = Chunk.Deserialize(chunk.Pos, chunk.Serialize());
        for (int i = 0; i < 16; i++)
        {
            ushort old = (ushort)(954 + i);
            Assert.True(!BlockRegistry.Exists(old), $"{old} ist kein Block");
            Assert.True(Stoves.Retired(old) is { } now && Stoves.Is(now) && loaded.Get(i, 0, 0) == now, $"{old} wird ein Herd");
        }
        Assert.Equal(Lit, loaded.Get(0, 1, 0), "der Halter bleibt");
    }
}
