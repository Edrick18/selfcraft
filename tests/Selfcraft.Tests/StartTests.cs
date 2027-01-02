using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Umbau Schritt 1: Anfang ohne Spitzhacke – Feuerstein klopfen, Ton formen, Waschpfanne, alte Spielstände.</summary>
public static class StartTests
{
    [Test]
    public static void EveryWorkRecipeCanBeFinished()
    {
        Assert.True(Workpieces.For(WorkKind.Knapping).Count() == 6, "fünf Teile und die Pfeilspitzen aus Feuerstein");
        Assert.True(Workpieces.For(WorkKind.Clay).Count() == 39,
            "Okarina und Glockenform, Gefäß, zehn Gussformen (seit dem Glas auch die Scheibe, seit den Waffen die Kugeln), Ambossform, Tiegel, Schüssel, Kochtopf, Öllampe, die Formen für Topf, Zahnrad und Rohr und der Becher aus Ton, Steintopf, Dachziegel, Blumentopf und Blumenschale, der Krug (die Waschpfanne ist aus Holz), die Gießkanne, die rohen Keramikfliesen, vier Gussformen aus dem Paket Erze (Plättchen, Prospektierhacke, Geologenhammer, Stielhammerkopf), dazu fünf Gefäße zu viert und zwei Barrenformen auf einmal");
        foreach (ushort id in (ushort[])[Core.Content.GlazeIds.RawTileBlue, .. Core.Content.OreIds.MoldShapes.Select(Metals.RawMold)])
            Assert.True(Workpieces.For(WorkKind.Clay).Count(r => r.Output.Id == id) == 1, $"Vorlage für {ItemRegistry.Get(id).Name}");
        foreach (var r in Workpieces.For(WorkKind.Clay))
            Assert.Equal((r.CellCount + Workpieces.VoxelsPerClay - 1) / Workpieces.VoxelsPerClay, r.Cost, $"{r.Name}: 25 Würfel je Ton");
        foreach (var r in Workpieces.All)
        {
            Assert.True(r.CellCount > 10 && r.Layers <= Workpieces.MaxLayers, $"{r.Name}: Vorlage hat Würfel");
            var w = new Workpiece { Kind = r.Kind };
            w.Begin(r);
            WorkResult last = WorkResult.Nothing;
            for (int l = 0; l < r.Layers; l++)
            for (int y = 0; y < Workpieces.Size; y++)
            for (int x = 0; x < Workpieces.Size; x++)
            {
                bool want = r.At(x, y, l);
                if (w.At(x, y, l) == want) continue;
                Assert.True(Workpieces.IsClay(r.Kind) || !want, $"{r.Name}: Knollen enthält die Vorlage");
                last = w.Apply(want, x, y, l, 1);
            }
            Assert.Equal(WorkResult.Done, last, $"{r.Name}: fertig, wenn es der Vorlage gleicht");
        }

        // Klopfen: Die Vorlage hält jedem Schlag stand; Hinzufügen geht nicht
        var blade = Workpieces.For(WorkKind.Knapping).First();
        var piece = new Workpiece { Kind = WorkKind.Knapping };
        piece.Begin(blade);
        Assert.Equal(WorkResult.Nothing, piece.Apply(true, 0, 0, 0, 1), "beim Klopfen kommt nichts dazu");
        int px = Enumerable.Range(0, 16).First(x => Enumerable.Range(0, 16).Any(y => blade.At(x, y, 0)));
        int py = Enumerable.Range(0, 16).First(y => blade.At(px, y, 0));
        int whole = piece.FilledCount;
        Assert.True(piece.Apply(false, px, py, 0, 1) == WorkResult.Spared && piece.FilledCount == whole && piece.At(px, py, 0), "Vorlage getroffen: Der Schlag prallt ab");

        // Formen: Pinsel 3 × 3 und Schicht übernehmen
        var pan = Workpieces.Making(ItemIds.RawBowl).First(); // seit Vintage-Treue 7 ist die Waschpfanne aus Holz
        var clay = new Workpiece { Kind = WorkKind.Clay };
        clay.Begin(pan);
        clay.Apply(true, 7, 7, 0, 3);
        Assert.True(Enumerable.Range(6, 3).All(x => Enumerable.Range(6, 3).All(y => clay.At(x, y, 0))), "Pinsel setzt 3 × 3");
        Assert.True(clay.CopyLayerBelow(1) == WorkResult.Nothing && !clay.At(7, 7, 1), "die zweite Schicht kommt erst, wenn die erste stimmt");
        for (int y = 0; y < Workpieces.Size; y++)
        for (int x = 0; x < Workpieces.Size; x++)
            if (pan.At(x, y, 0)) clay.Apply(true, x, y, 0, 1);
        Assert.Equal(WorkResult.Changed, clay.CopyLayerBelow(1), "Schicht darunter übernommen");
        while (clay.CountToCopy(1) > 0) clay.CopyLayerBelow(1); // je Klick höchstens 4 Würfel
        Assert.True(clay.At(7, 7, 1), "übernommene Schicht hat den Ton");

        // Nachricht hin und zurück
        var packed = Workpiece.Unpack(WorkKind.Clay, pan.Id, clay.Pack());
        Assert.True(packed.Cells.SequenceEqual(clay.Cells), "Würfel überstehen die Nachricht");

        // Brenngrube macht aus der rohen Schüssel eine Schüssel; alte Spitzhacken werden zu Feuerstein
        Assert.Equal(ItemIds.Bowl, FireRules.Fired(ItemIds.RawBowl), "Schüssel brennen");
        var old = new PlayerData { Slots = { new PlayerData.SlotData { Slot = 3, Id = ItemIds.FlintPickaxe, Count = 1, Data = 12 } } };
        var inv = new Inventory();
        old.ApplyTo(inv, new Vitals(new WorldSettings()));
        Assert.True(inv[3].Id == ItemIds.Flint && inv[3].Count == 1 && inv[3].Data == 0, "alte Feuerstein-Spitzhacke wird Feuerstein");
    }

    [Test]
    public static void KnapAndFormOnTheGround()
    {
        string dir = TempDir();
        try
        {
            BlockPos ground, spot;
            var pan = Workpieces.Making(ItemIds.RawBowl).First(); // seit Vintage-Treue 7 ist die Waschpfanne aus Holz
            using (var server = new GameServer(Options(dir)))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                var events = new List<ClientEvent>();
                void Pump() => a.Poll(events.Add);
                int SlotOf(ushort id) => Array.FindIndex(a.Inventory.Snapshot(), s => s.Id == id);
                Workpiece? At(BlockPos p) => a.Workpieces.TryGetValue(p, out var w) ? w : null;
                var feet = a.StartPosition.ToBlockPos();
                Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
                ground = feet.Offset(1, -1, 0);
                spot = ground.Offset(0, 1, 0);
                server.SetBlockForTest(ground, BlockIds.Granite);
                server.SetBlockForTest(spot, BlockIds.Air);
                Assert.Eventually(() => a.World.GetBlock(ground) == BlockIds.Granite, Pump, "Granit als Unterlage");

                a.SendChat("/gib feuerstein 2");
                Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Flint) == 2, Pump, "Feuerstein");
                a.SelectSlot(SlotOf(ItemIds.Flint));
                Pump();
                a.UseBlock(ground);
                Assert.Eventually(() => a.World.GetBlock(spot) == BlockIds.WorkSpot && At(spot) is { Kind: WorkKind.Knapping, Recipe: -1 }, Pump,
                    "Werkstück liegt oben auf dem Granit");
                Assert.True(events.OfType<ClientEvent.WorkpieceChanged>().Any(e => e.Pos == spot && e.Choose), "Vorlagen werden zur Wahl gezeigt");

                // Klinge wählen: kostet einen Feuerstein; der Blick von oben trifft den Knollen
                var blade = Workpieces.Making(ItemRegistry.Head(FlintHead.Blade)).Single();
                a.WorkAction(spot, WorkActionKind.Select, blade.Id);
                Assert.Eventually(() => At(spot)?.Recipe == blade.Id && a.Inventory.CountOf(ItemIds.Flint) == 1, Pump, "Klinge gewählt, ein Feuerstein verbraucht");
                var start = At(spot)!;
                var hit = Workpieces.Pick(start, new Vec3d(7.5 / 16, 1.5, 7.5 / 16), new Vec3d(0, -1, 0));
                Assert.True(hit is { X: 7, Y: 7, Layer: 0, Ny: 1 }, $"Blick von oben trifft den Stein ({hit})");
                var side = Workpieces.Pick(start, new Vec3d(-1, 0.5 / 16, 7.5 / 16), new Vec3d(1, 0, 0));
                Assert.True(side is { Layer: 0, Nx: -1, Y: 7 } && side.Value.X == Enumerable.Range(0, 16).First(x => start.At(x, 7, 0)), $"Blick von der Seite trifft den Rand ({side})");
                for (int y = 0; y < Workpieces.Size; y++)
                for (int x = 0; x < Workpieces.Size; x++)
                    if (start.At(x, y, 0) && !blade.At(x, y, 0)) a.WorkAction(spot, WorkActionKind.Remove, x, y, 0, 1);
                Assert.Eventually(() => At(spot) is null && a.World.GetBlock(spot) == BlockIds.Air && a.Inventory.CountOf(ItemRegistry.Head(FlintHead.Blade)) == 1,
                    Pump, "Klinge fertig, das Werkstück ist weg");

                // Zweiter Versuch, Beilkopf: ohne Schlagstein in der Hand geschieht nichts, und ein Schlag auf die Vorlage schadet nicht
                a.SelectSlot(SlotOf(ItemIds.Flint));
                Pump();
                a.UseBlock(ground);
                Assert.Eventually(() => At(spot) is { Kind: WorkKind.Knapping }, Pump, "wieder ein Werkstück");
                var axe = Workpieces.Making(ItemRegistry.Head(FlintHead.Axe)).Single();
                a.WorkAction(spot, WorkActionKind.Select, axe.Id);
                Assert.Eventually(() => At(spot)?.Recipe == axe.Id, Pump, "Beilkopf gewählt");
                Assert.Equal(0, a.Inventory.CountOf(ItemIds.Flint), "der letzte Feuerstein liegt am Boden");
                int before = At(spot)!.FilledCount;
                var loose = Enumerable.Range(0, 256).Select(i => (X: i % 16, Y: i / 16)).Where(c => At(spot)!.At(c.X, c.Y, 0) && !axe.At(c.X, c.Y, 0)).ToList();
                a.WorkAction(spot, WorkActionKind.Remove, loose[0].X, loose[0].Y, 0, 1);
                Assert.Eventually(() => events.OfType<ClientEvent.Chat>().Any(c => c.Text.Contains("zweiten Stein")), Pump, "ohne zweiten Stein kommt der Hinweis");
                Assert.Equal(before, At(spot)!.FilledCount, "mit leerer Hand bricht nichts ab");
                a.SendChat("/gib stone_chunk 1");
                Assert.Eventually(() => a.Inventory.CountOf(ItemIds.StoneChunk) == 1, Pump, "Schlagstein");
                a.SelectSlot(SlotOf(ItemIds.StoneChunk));
                a.WorkAction(spot, WorkActionKind.Remove, 7, 7, 0, 1);
                a.WorkAction(spot, WorkActionKind.Remove, loose[0].X, loose[0].Y, 0, 1);
                Assert.Eventually(() => At(spot)!.FilledCount < before, Pump, "mit dem Schlagstein bricht der Rand");
                Assert.True(At(spot)!.At(7, 7, 0), "die Vorlage ist heil");
                foreach (var c in loose.Skip(1)) a.WorkAction(spot, WorkActionKind.Remove, c.X, c.Y, 0, 1);
                Assert.Eventually(() => At(spot) is null && a.Inventory.CountOf(ItemRegistry.Head(FlintHead.Axe)) == 1, Pump, "Beilkopf fertig");
                Assert.Equal(1, a.Inventory.CountOf(ItemIds.StoneChunk), "der Schlagstein bleibt");

                // Ton formen wie in Vintage Story: Schüssel, erst nur die unterste Schicht. Ton wird beim Setzen aus der Hand genommen
                a.SendChat("/gib clay_ball 14");
                Assert.Eventually(() => a.Inventory.CountOf(ItemIds.ClayBall) == 14, Pump, "Ton");
                a.SelectSlot(SlotOf(ItemIds.ClayBall));
                Pump();
                a.UseBlock(ground);
                Assert.Eventually(() => At(spot) is { Kind: WorkKind.Clay, Recipe: -1 }, Pump, "Ton liegt am Boden");
                a.WorkAction(spot, WorkActionKind.Select, pan.Id);
                Assert.Eventually(() => At(spot)?.Recipe == pan.Id, Pump, "Vorlage gewählt");
                Assert.Equal(14, a.Inventory.CountOf(ItemIds.ClayBall), "die Wahl kostet noch keinen Ton");
                int layer0 = Enumerable.Range(0, 256).Count(i => pan.At(i % 16, i / 16, 0));
                var empty = At(spot)!;
                var floor = Workpieces.Pick(empty, new Vec3d(3.5 / 16, 1.5, 9.5 / 16), new Vec3d(0, -1, 0));
                Assert.True(floor is { Floor: true, X: 3, Y: 9 }, $"leeres Stück: Blick trifft den Boden ({floor})");
                a.WorkAction(spot, WorkActionKind.Add, 7, 7, 0, 3);
                for (int y = 0; y < Workpieces.Size; y++)
                for (int x = 0; x < Workpieces.Size; x++)
                    if (pan.At(x, y, 0)) a.WorkAction(spot, WorkActionKind.Add, x, y, 0, 1);
                Assert.Eventually(() => At(spot) is { } w && w.CurrentLayer() == 1, Pump, "unterste Schicht fertig, weiter mit Schicht 2");
                int taken = (layer0 + Workpieces.VoxelsPerClay - 1) / Workpieces.VoxelsPerClay;
                Assert.Eventually(() => a.Inventory.CountOf(ItemIds.ClayBall) == 14 - taken, Pump, $"{taken} Ton für {layer0} Würfel aus der Hand genommen");
                var onTop = Workpieces.Aim(At(spot)!, new Vec3d(7.5 / 16, 1.5, 7.5 / 16), new Vec3d(0, -1, 0));
                Assert.True(onTop is { X: 7, Y: 7, Layer: 1 }, $"Der Blick auf die fertige Schicht meint die nächste ({onTop})");
            }

            // Neustart: das angefangene Stück liegt noch da und wird fertig geformt
            using (var server = new GameServer(Options(dir)))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                int SlotOf(ushort id) => Array.FindIndex(a.Inventory.Snapshot(), s => s.Id == id);
                Workpiece? At(BlockPos p) => a.Workpieces.TryGetValue(p, out var w) ? w : null;
                Assert.Eventually(() => At(spot) is { Recipe: var r } w && r == pan.Id && w.CurrentLayer() == 1 && a.World.GetBlock(spot) == BlockIds.WorkSpot,
                    Pump, "Werkstück nach dem Neustart");
                a.SelectSlot(SlotOf(ItemIds.ClayBall));
                Pump();
                for (int i = 0; i < 64; i++) a.WorkAction(spot, WorkActionKind.CopyLayer, c: 1); // je Klick höchstens 4 Würfel
                for (int y = 0; y < Workpieces.Size; y++)
                for (int x = 0; x < Workpieces.Size; x++)
                    if (pan.At(x, y, 0) && !pan.At(x, y, 1)) a.WorkAction(spot, WorkActionKind.Remove, x, y, 1, 1);
                for (int l = 1; l < pan.Layers; l++)
                for (int y = 0; y < Workpieces.Size; y++)
                for (int x = 0; x < Workpieces.Size; x++)
                    if (pan.At(x, y, l) && (l > 1 || !pan.At(x, y, 0))) a.WorkAction(spot, WorkActionKind.Add, x, y, l, 1);
                Assert.Eventually(() => At(spot) is null && a.Inventory.CountOf(ItemIds.RawBowl) == 1, Pump, "rohe Schüssel fertig");

                // Aufheben (abbauen) gibt den Ton zurück, der gesetzt oder schon aus der Hand genommen war
                int clayLeft = a.Inventory.CountOf(ItemIds.ClayBall);
                Assert.True(clayLeft >= 1, $"noch Ton übrig ({clayLeft})");
                a.SelectSlot(SlotOf(ItemIds.ClayBall));
                Pump();
                a.UseBlock(ground);
                Assert.Eventually(() => At(spot) is { Kind: WorkKind.Clay }, Pump, "neues Tonstück");
                a.WorkAction(spot, WorkActionKind.Select, pan.Id);
                a.WorkAction(spot, WorkActionKind.Add, 7, 7, 0, 3);
                Assert.Eventually(() => At(spot) is { } w && w.At(7, 7, 0) && a.Inventory.CountOf(ItemIds.ClayBall) == clayLeft - 1, Pump, "ein Ton für neun Würfel");
                a.RequestBreak(spot);
                Assert.Eventually(() => At(spot) is null && a.World.GetBlock(spot) == BlockIds.Air
                                        && (a.Inventory.CountOf(ItemIds.ClayBall) == clayLeft // schon aufgehoben, wenn der Rechner viel zu tun hat
                                            || a.Entities.Values.Any(e => e.Kind == Selfcraft.Core.Entities.EntityKind.Item && e.ItemId == ItemIds.ClayBall && e.Count == 1)),
                    Pump, "abgebaut: der Ton liegt wieder am Boden");
                Assert.Equal(0, server.WorkpieceCount, "keine Werkstücke mehr");
            }
        }
        finally { Cleanup(dir); }
    }

    [Test]
    public static void PanSandInWater()
    {
        // Vintage-Treue 7, Teil 2: Holzpfanne aus Stamm und Messer; Funde ohne Lager in der Nähe (was der Ort ändert: PanTraceTests)
        var recipe = Recipes.All.Single(r => r.Output.Id == ItemIds.WashPan);
        Assert.True(recipe.Tool == ToolKind.Knife && recipe.Inputs.SequenceEqual([Recipes.AnyLog]), "Waschpfanne: ein Stamm und das Messer");
        Assert.True(!Workpieces.All.Any(w => w.Output.Id == ItemIds.RawWashPan), "keine Tonpfanne mehr");
        var rng = new Random(7);
        const int n = 40000;
        var found = Enumerable.Range(0, n).Select(_ => Panning.Roll(rng)).ToList();
        double Share(ushort id) => found.Count(f => f.Id == id) / (double)n;
        Assert.True(System.Math.Abs(Share(ItemIds.StoneChunk) - 0.20) < 0.01, $"Steinbrocken 20 % ({Share(ItemIds.StoneChunk):P1})");
        Assert.True(System.Math.Abs(Share(ItemIds.CopperNugget) - 0.15) < 0.01, $"Kupfer 15 % ({Share(ItemIds.CopperNugget):P1})");
        Assert.True(System.Math.Abs(Share(ItemIds.Flint) - 0.11) < 0.01, $"Feuerstein 11 % ({Share(ItemIds.Flint):P1})");
        Assert.True(System.Math.Abs(Share(ItemIds.ClayBall) - 0.03) < 0.005, $"Ton 3 % ({Share(ItemIds.ClayBall):P1})");
        Assert.True(Share(ItemIds.Cassiterite) < 0.001, $"Zinnstein fast nie ({Share(ItemIds.Cassiterite):P2})");
        Assert.True(found.All(f => f.IsEmpty || f.Count == 1), "höchstens ein Fund je Durchgang");

        string dir = TempDir();
        try
        {
            using var server = new GameServer(Options(dir));
            server.Start();
            server.NoSightForTest = true; // greift auch durch Wände: hier geht es um anderes
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            int SlotOf(ushort id) => Array.FindIndex(a.Inventory.Snapshot(), s => s.Id == id);
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            var sand = feet.Offset(2, -1, 0);
            server.SetBlocks((sand, BlockIds.Sand), (sand.Offset(0, 1, 0), BlockIds.Air));
            Assert.Eventually(() => a.World.GetBlock(sand) == BlockIds.Sand, Pump, "Sand liegt da");

            a.SendChat("/gib wash_pan 1");
            Assert.Eventually(() => SlotOf(ItemIds.WashPan) >= 0, Pump, "Waschpfanne");
            a.SelectSlot(SlotOf(ItemIds.WashPan));
            Pump();
            a.UseBlock(sand);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.WashPanSand) == 1 && a.World.GetBlock(sand) == BlockIds.Air, Pump, "Pfanne mit Sand gefüllt");

            // Ohne Wasser geht nichts
            a.Pan(false);
            Thread.Sleep(200);
            a.Pan(true);
            Thread.Sleep(300);
            Pump();
            Assert.True(a.Inventory.CountOf(ItemIds.WashPanSand) == 1, "ohne Wasser bleibt der Sand drin");

            // Im Wasser stehen, halten: zu früh zählt nicht, nach einem Durchgang ist noch Sand für sieben drin, Sättigung sinkt um 5
            server.SetBlockForTest(feet, BlockIds.Water);
            Assert.Eventually(() => a.World.GetBlock(feet) == BlockIds.Water && a.Stats is not null, Pump, "Wasser an den Füßen");
            a.Pan(false);
            Thread.Sleep(500);
            a.Pan(true);
            Thread.Sleep(300);
            Pump();
            Assert.True(a.Inventory.CountOf(ItemIds.WashPanSand) == 1 && a.Inventory[SlotOf(ItemIds.WashPanSand)].Data == 0, "zu früh losgelassen");
            float satiety = a.Stats!.Satiety;
            a.Pan(false);
            Thread.Sleep((int)(Panning.Seconds * 1000) + 200);
            a.Pan(true);
            Assert.Eventually(() => SlotOf(ItemIds.WashPanSand) is var i && i >= 0 && a.Inventory[i].Data == 1, Pump, "ein Durchgang: noch Sand in der Pfanne");
            Assert.Eventually(() => a.Stats!.Satiety <= satiety - Panning.SatietyPerPass + 0.5f, Pump, $"Sättigung sinkt um {Panning.SatietyPerPass}");

            // Der achte Durchgang leert die Pfanne; sie nutzt sich nicht ab
            int slot = SlotOf(ItemIds.WashPanSand);
            server.SetSlotForTest("Anna", slot, new ItemStack(ItemIds.WashPanSand, 1, Panning.Passes - 1));
            Assert.Eventually(() => a.Inventory[slot].Data == Panning.Passes - 1, Pump, "fast leer gewaschen");
            a.Pan(false);
            Assert.Eventually(() => server.FinishPanTimeForTest("Anna"), Pump, "Durchgang begonnen"); // die echte Haltezeit steht im Durchgang davor
            a.Pan(true);
            Assert.Eventually(() => a.Inventory[slot].Id == ItemIds.WashPan && a.Inventory[slot].Data == 0, Pump, "nach acht Durchgängen leer und heil");
        }
        finally { Cleanup(dir); }
    }

    private static string TempDir() => Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);

    private static void Cleanup(string dir)
    {
        try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
    }

    private static ServerOptions Options(string dir) => new()
    {
        WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback,
        ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false,
    };
}
