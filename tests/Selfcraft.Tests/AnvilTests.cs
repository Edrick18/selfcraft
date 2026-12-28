using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Amboss-Umbau nach Vintage Story: Modell, Richtung, sichtbares Stück, Nebenhand und Zange, Schmieden in der Welt.</summary>
public static class AnvilTests
{
    [Test]
    public static void AnvilIsAModelInFourDirections()
    {
        ushort[] all = [BlockIds.Anvil, BlockIds.AnvilEast, BlockIds.AnvilSouth, BlockIds.AnvilWest];
        for (int f = 0; f < 4; f++)
        {
            ushort id = all[f];
            Assert.True(Anvils.Is(id) && Anvils.Facing(id) == f && Anvils.Make(f) == id, $"Richtung {f}");
            var def = BlockRegistry.Get(id);
            Assert.True(def.Render == RenderKind.Model && def.Solid && def.Drop == BlockIds.Anvil && def.ItemTile == BlockRegistry.TileAnvilItem,
                $"Richtung {f}: Modell, gibt den Amboss, eigenes Bild");
            Assert.True(ContainerRules.KindOf(id) == ContainerKind.Anvil, $"Richtung {f}: ist ein Amboss");
            var boxes = Models.Block(id)!;
            Assert.True(boxes.Max(b => b.Y1) == Anvils.Top && boxes.Min(b => b.Y0) == 0, $"Richtung {f}: vom Boden bis zur Bahn");
        }
        Assert.True(!Anvils.Is(BlockIds.Forge) && !Anvils.Is(BlockIds.Barrel), "nur Ambosse");
        // Das Horn zeigt nach Norden gesetzt nach +X, nach Osten gesetzt nach +Z
        Assert.True(Models.Block(BlockIds.Anvil)!.Max(b => b.X1) == 16 && Models.Block(BlockIds.Anvil)!.Max(b => b.Z1) < 13, "Norden: Horn nach Osten");
        Assert.True(Models.Block(BlockIds.AnvilEast)!.Max(b => b.Z1) == 16 && Models.Block(BlockIds.AnvilEast)!.Max(b => b.X1) < 13, "Osten: Horn nach Süden");
        Assert.True(BlockRegistry.Get(BlockIds.Anvil).Box == (0, 0, 3, 16, 10, 13) && BlockRegistry.Get(BlockIds.AnvilEast).Box == (3, 0, 0, 13, 10, 16),
            "Auswahlkasten mit dem Amboss gedreht");
        Assert.True(ItemCatalog.Listed.Count(d => Anvils.Is(d.Id)) == Anvils.Kinds.Length, "im Nachschlagewerk je Metall nur einmal");

        // Würfel des Stücks: aus den Höhen, gepackt und entpackt
        var ingot = AnvilWork.FromHeights(Forging.IngotHeights());
        Assert.Equal(Forging.VoxelsPerIngot, ingot.Count(v => v == AnvilWork.Metal), "ein Barren sind 42 Würfel");
        var mixed = (byte[])ingot.Clone();
        mixed[AnvilWork.Index(0, 0, 5)] = AnvilWork.Slag;
        Assert.True(AnvilWork.Unpack(AnvilWork.Pack(mixed)).SequenceEqual(mixed) && AnvilWork.Pack(mixed).Length == AnvilWork.Count / 4, "Packen und Entpacken");
    }

    [Test]
    public static void AnvilFacesThePlayerAndShowsItsPiece()
    {
        string dir = TempDir();
        try
        {
            using var server = new GameServer(Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            int SlotOf(ushort id) => Array.FindIndex(a.Inventory.Snapshot(), s => s.Id == id);
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            var spot = FreeSpots(a.World, feet).First();
            ushort cu = Metals.Ingot(Metal.Copper);
            Give(a, BlockIds.Anvil, 1);
            Assert.Eventually(() => a.Inventory.CountOf(BlockIds.Anvil) == 1, Pump, "Amboss bekommen");

            // Mit Blick nach Osten gesetzt liegt er quer, das Horn zeigt nach Süden
            a.SendMove(a.StartPosition, (float)(System.Math.PI * 1.5), 0);
            a.SelectSlot(SlotOf(BlockIds.Anvil));
            Pump();
            a.RequestPlace(spot);
            Assert.Eventually(() => a.World.GetBlock(spot) == BlockIds.AnvilEast, Pump, "Amboss nach Osten gesetzt");

            // Ein glühender Barren darauf: alle sehen ihn als 42 Würfel mit seiner Temperatur
            server.PutInContainerForTest(spot, ContainerRules.AnvilInputSlot, Heat.With(new ItemStack(cu, 1), 900));
            Assert.Eventually(() => a.Anvils.TryGetValue(spot, out var v) && v.Item.Id == cu && v.Recipe < 0
                && v.Voxels.Count(x => x == AnvilWork.Metal) == Forging.VoxelsPerIngot, Pump, "Barren auf dem Amboss zu sehen");
            Assert.True(Heat.Of(a.Anvils[spot].Item) > 800, "glühend gemeldet");
            Assert.Eventually(() => a.Anvils.TryGetValue(spot, out var v) && Heat.Of(v.Item) < 870, Pump, "kühlt ab und wird neu gemeldet", timeoutMs: 20000);

            // Ein zweiter Spieler sieht ihn auch
            using (var b = GameClient.Connect("127.0.0.1", server.Port, "Bert", TimeSpan.FromSeconds(10)))
                Assert.Eventually(() => b.Anvils.ContainsKey(spot), () => { Pump(); b.Poll(_ => { }); }, "zweiter Spieler sieht das Stück");

            // Eine Luppe zeigt einen unregelmäßigen Klumpen, Wegnehmen leert die Anzeige
            server.PutInContainerForTest(spot, ContainerRules.AnvilInputSlot, Heat.With(new ItemStack(ItemIds.Bloom, 1), 900));
            Assert.Eventually(() => a.Anvils.TryGetValue(spot, out var v) && v.Item.Id == ItemIds.Bloom
                && v.Voxels.Count(x => x != AnvilWork.Empty) > Forging.VoxelsPerIngot, Pump, "Luppe als Klumpen");
            server.PutInContainerForTest(spot, ContainerRules.AnvilInputSlot, ItemStack.Empty);
            Assert.Eventually(() => !a.Anvils.ContainsKey(spot), Pump, "nichts mehr auf dem Amboss");
        }
        finally { Cleanup(dir); }
    }

    [Test]
    public static void OffHandTongsAndBurns()
    {
        // Zangen: Holz aus dem Raster, Metall am Amboss, Haltbarkeit wie in Vintage Story
        Assert.True(Recipes.All.Any(r => r.Id == 127 && r.Output.Id == ItemIds.WoodTongs), "Holzzange im Raster");
        foreach (var m in Tongs.Metals_)
            Assert.True(Forging.For(Metals.Ingot(m)).Any(r => r.Output.Id == Tongs.Of(m)) && Tongs.Is(Tongs.Of(m)), $"{Metals.Name(m)}zange am Amboss");
        Assert.True(ItemRegistry.Tool(ItemIds.WoodTongs)!.Durability == Tongs.WoodDurability && ItemRegistry.Tool(Tongs.Of(Metal.Copper))!.Durability == 500
                    && ItemRegistry.Tool(Tongs.Of(Metal.Bronze))!.Durability == 1000 && ItemRegistry.Tool(Tongs.Of(Metal.Iron))!.Durability == 2500,
            "Haltbarkeit 35, 500, 1000, 2500");
        Assert.True(!Tongs.Is(Metals.Ingot(Metal.Copper)) && !Tongs.Burns(Heat.With(new ItemStack(Metals.Ingot(Metal.Copper), 1), 250))
                    && Tongs.Burns(Heat.With(new ItemStack(Metals.Ingot(Metal.Copper), 1), 300)), "verbrennt ab 300 °C");

        string dir = TempDir();
        try
        {
            var options = Options(dir, fireSpeed: 1);
            ushort cu = Metals.Ingot(Metal.Copper);
            BlockPos forge;
            using (var server = new GameServer(options))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                var feet = a.StartPosition.ToBlockPos();
                Assert.Eventually(() => a.World.HasChunk(feet.Chunk) && a.Stats is not null, Pump, "Chunk und Werte");
                forge = FreeSpots(a.World, feet).First();

                // Glühender Barren in der Hand ohne Zange: verbrennt und fällt hin
                server.SetSlotForTest("Anna", 0, Heat.With(new ItemStack(cu, 1), 1000));
                a.SelectSlot(0);
                float before = a.Stats!.Health;
                Assert.Eventually(() => a.Stats!.Health <= before - 1 && a.Inventory[0].IsEmpty && server.LyingForTest().Any(x => x.Item.Id == cu), Pump, "verbrennt ohne Zange", timeoutMs: 6000);
                server.ClearLyingForTest();

                // Holzzange in die Nebenhand (Taste X tauscht): kein Schaden mehr, die Zange nutzt sich ab
                server.SetSlotForTest("Anna", 1, new ItemStack(ItemIds.WoodTongs, 1));
                a.SelectSlot(1);
                Assert.Eventually(() => a.Inventory[1].Id == ItemIds.WoodTongs, Pump, "Zange im Feld 2");
                a.SwapHands();
                Assert.Eventually(() => a.OffHand.Id == ItemIds.WoodTongs && a.Inventory[1].IsEmpty, Pump, "Zange in der Nebenhand");
                a.SelectSlot(0);
                server.SetSlotForTest("Anna", 0, Heat.With(new ItemStack(cu, 1), 1000));
                Assert.Eventually(() => a.OffHand.Data >= 2, Pump, "Zange nutzt sich ab", timeoutMs: 6000);
                float held = a.Stats!.Health;
                int wear = a.OffHand.Data;
                Assert.Eventually(() => a.OffHand.Data >= wear + 2, Pump, "noch zwei Sekunden", timeoutMs: 6000);
                Assert.True(a.Stats!.Health >= held, "mit Zange kein Schaden");

                // Esse: mit Zange legt Rechtsklick das Stück hinein und nimmt es wieder in die leere Hand
                server.SetBlocks((forge, BlockIds.Forge));
                Assert.Eventually(() => a.World.GetBlock(forge) == BlockIds.Forge, Pump, "Esse steht");
                a.UseBlock(forge);
                Assert.Eventually(() => a.Inventory[0].IsEmpty && server.ContainerSlotsForTest(forge)[ContainerRules.ForgeHeatSlot].Id == cu, Pump,
                    "Barren in der Esse");
                a.UseBlock(forge);
                Assert.Eventually(() => a.Inventory[0].Id == cu && server.ContainerSlotsForTest(forge)[ContainerRules.ForgeHeatSlot].IsEmpty, Pump,
                    "mit der Zange herausgenommen");

                // Ohne Zange öffnet die Esse ihr Fenster wie bisher
                a.SwapHands();
                Assert.Eventually(() => a.OffHand.Id == cu && a.Inventory[0].Id == ItemIds.WoodTongs, Pump, "getauscht: Barren in der Nebenhand");
                a.SwapHands();
                Assert.Eventually(() => a.OffHand.Id == ItemIds.WoodTongs, Pump, "zurückgetauscht");
            }

            // Die Nebenhand wird gespeichert
            using (var server = new GameServer(options))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                Assert.Eventually(() => a.OffHand.Id == ItemIds.WoodTongs && a.OffHand.Data > 0, () => a.Poll(_ => { }), "Zange nach dem Neustart in der Nebenhand");
            }
        }
        finally { Cleanup(dir); }
    }

    [Test]
    public static void VoxelRulesSlagAndPicking()
    {
        ushort cu = Metals.Ingot(Metal.Copper);
        var pick = Forging.For(cu).First(r => r.Output.Id == Metals.Tool(Metal.Copper, MetalTool.Pickaxe));

        // Startformen: Barren reines Metall, Luppe ein Klumpen mit mindestens einem Barren Metall und viel Schlacke, Blasenstahl Barren mit Blasen
        var ingot = SmithPiece.Start(pick, 5);
        Assert.True(ingot.MetalCount == Forging.VoxelsPerIngot && ingot.SlagCount == 0, "Barren: 42 Würfel Metall");
        var bloomRecipe = Forging.For(ItemIds.Bloom).Single();
        var bloom = SmithPiece.Start(bloomRecipe, 77);
        Assert.True(bloom.MetalCount >= Forging.VoxelsPerIngot && bloom.SlagCount > 0, $"Luppe: {bloom.MetalCount} Metall, {bloom.SlagCount} Schlacke");
        var blister = SmithPiece.Start(Forging.For(ItemIds.BlisterSteel).Single(), 77);
        Assert.True(blister.MetalCount >= Forging.VoxelsPerIngot && blister.SlagCount > 0 && blister.Wrong() > 0,
            "Blasenstahl: der Barren, darauf Metall und Schlacke");
        Assert.True(Forging.StartVoxels(ItemIds.Bloom, 77).SequenceEqual(bloom.Voxels), "Vorschau und Stück sehen gleich aus");

        // Der schwere Schlag nimmt Schlacke nicht mit, das tut nur Trennen
        int slag = bloom.SlagCount;
        var topSlag = Enumerable.Range(0, Forging.Size * Forging.Size)
            .Select(i => (X: i % Forging.Size, Y: i / Forging.Size))
            .First(c => bloom.Height(c.X, c.Y) > 0 && bloom.At(c.X, c.Y, bloom.Height(c.X, c.Y) - 1) == AnvilWork.Slag);
        int metal = bloom.MetalCount;
        Assert.True(!bloom.Apply(SmithMode.Hit, topSlag.X, topSlag.Y, 0) && bloom.SlagCount == slag, "auf Schlacke bewirkt der schwere Schlag nichts");
        Assert.True(bloom.Apply(SmithMode.Split, topSlag.X, topSlag.Y, 0) && bloom.SlagCount < slag && bloom.MetalCount == metal,
            "Trennen: die Schlacke springt ab, kein Metall geht verloren");

        // Trennen nimmt genau den getroffenen Würfel; was darüber liegt, bleibt, wo es ist
        var p = new SmithPiece(pick.Id, new byte[AnvilWork.Count]);
        p.Voxels[AnvilWork.Index(3, 4, 0)] = AnvilWork.Metal;
        p.Voxels[AnvilWork.Index(3, 4, 1)] = AnvilWork.Slag;
        p.Voxels[AnvilWork.Index(3, 4, 2)] = AnvilWork.Metal;
        Assert.True(p.Apply(SmithMode.Split, 3, 4, 0, layer: 1) && p.Height(3, 4) == 3 && p.At(3, 4, 1) == AnvilWork.Empty && p.SlagCount == 0,
            "die Schlacke in der Mitte heraustrennen");
        Assert.True(p.Apply(SmithMode.Upset, 3, 4, 1) && p.Height(4, 4) == 1 && p.Height(3, 4) == 1, "Stauchen nach +x schiebt den obersten Würfel");

        // Drehen: viermal ist wie vorher, einmal legt den Barren quer
        var turned = ingot.Copy();
        turned.Rotate();
        Assert.True(!turned.Voxels.SequenceEqual(ingot.Voxels) && turned.MetalCount == ingot.MetalCount && turned.Height(8, 5) == 2 && turned.Height(5, 7) == 0,
            "gedreht liegt der Barren quer");
        turned.Rotate(); turned.Rotate(); turned.Rotate();
        Assert.True(turned.Voxels.SequenceEqual(ingot.Voxels), "viermal gedreht ist wie vorher");

        // Der Löser schafft auch Luppe und Blasenstahl mit Schlacke
        foreach (var start in new[] { SmithPiece.Start(bloomRecipe, 3), blister })
        {
            var q = start.Copy();
            foreach (var m in SmithSolver.Plan(start)) Assert.True(m.AddIngot ? q.AddIngot() : q.Apply(m.Mode, m.X, m.Y, m.Dir, m.Layer), "jeder Zug wirkt");
            Assert.True(q.Matches() && q.SlagCount == 0, $"{start.Template!.Name}: fertig ohne Schlacke");
        }

        // Zielen: von oben auf die Mitte des Barrens, auf einem nach Osten gedrehten Amboss
        var v = ingot.Voxels;
        var down = new Vec3d(0, -1, 0);
        var hit = AnvilWork.Pick(v, 0, new Vec3d(8.5 / 16, 1.5, 7.5 / 16), down);
        Assert.True(hit is { Hit: { X: 8, Y: 7, Layer: 1, Ny: 1 } }, $"Norden: Würfel 8/7 oben getroffen ({hit})");
        var (wx, wz) = Anvils.Turn(1, 8.5f, 7.5f);
        hit = AnvilWork.Pick(v, 1, new Vec3d(wx / 16, 1.5, wz / 16), down);
        Assert.True(hit is { Hit: { X: 8, Y: 7, Layer: 1 } }, $"Osten: derselbe Würfel ({hit})");
        // Von der Seite (aus −x) auf das Ende des Barrens: Stauchen schiebt nach +x
        hit = AnvilWork.Pick(v, 0, new Vec3d(-0.5, (Anvils.Top + 0.5) / 16.0, 7.5 / 16), new Vec3d(1, 0, 0));
        Assert.True(hit is { Hit: { X: Forging.IngotX0, Y: 7, Layer: 0, Nx: -1 }, Push: 1 }, $"Seite: erster Würfel, Stauchen nach +x ({hit})");
        Assert.True(AnvilWork.Pick(v, 0, new Vec3d(0.02, 1.5, 0.02), down) is null, "neben dem Stück trifft nichts");

        // Alte Spielstände (nur Höhen) werden zu Metallwürfeln
        var old = SmithPiece.FromHeights(pick.Id, Forging.IngotHeights());
        Assert.True(old.Voxels.SequenceEqual(ingot.Voxels), "Höhen zu Würfeln");
    }

    [Test]
    public static void SmithingDirectlyOnTheAnvil()
    {
        string dir = TempDir();
        try
        {
            ushort cu = Metals.Ingot(Metal.Copper), hammer = Metals.Tool(Metal.Copper, MetalTool.Hammer);
            var pick = Forging.For(cu).First(r => r.Output.Id == ToolForms.Of(Metal.Copper, ToolForm.Mattock)); // eine Vorlage für zwei Barren
            BlockPos anvil;
            using (var server = new GameServer(Options(dir)))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                var feet = a.StartPosition.ToBlockPos();
                Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
                server.SetOffHandForTest("Anna", new ItemStack(ItemIds.SteelTongs, 1)); // Heißes trägt man nur mit der Zange
                anvil = FreeSpots(a.World, feet).First();
                server.SetBlocks((anvil, BlockIds.AnvilSouth));
                Assert.Eventually(() => a.World.GetBlock(anvil) == BlockIds.AnvilSouth, Pump, "Amboss steht");

                // Glühender Barren auflegen: nur die kleine Vorlagenwahl öffnet sich
                server.SetSlotForTest("Anna", 0, Heat.With(new ItemStack(cu, 2), 1100));
                server.SetSlotForTest("Anna", 1, new ItemStack(hammer, 1));
                a.SelectSlot(0);
                Assert.Eventually(() => a.Inventory[0].Count == 2 && a.Inventory[1].Id == hammer, Pump, "Barren und Hammer");
                a.UseBlock(anvil);
                Assert.Eventually(() => a.Smith is { Item.Id: var id } && id == cu && a.Anvils.ContainsKey(anvil), Pump, "Vorlagenwahl offen");
                a.SmithAction(SmithActionKind.Select, anvil, recipe: pick.Id);
                Assert.Eventually(() => a.Smith is null && a.PieceOn(anvil)?.Recipe == pick.Id, Pump, "Vorlage gewählt, Wahl geschlossen, Stück in der Welt");

                // Rechtsklick mit glühendem Barren legt nach, mit dem Hammer dreht er das Stück
                a.UseBlock(anvil);
                Assert.Eventually(() => a.PieceOn(anvil)?.Volume == 2 * Forging.VoxelsPerIngot && a.Inventory[0].IsEmpty, Pump, "zweiter Barren nachgelegt");
                a.SelectSlot(1);
                Pump();
                var before = a.PieceOn(anvil)!;
                a.UseBlock(anvil);
                var left = before.Copy();
                left.Rotate(clockwise: false);
                Assert.Eventually(() => a.PieceOn(anvil) is { } p && p.Voxels.SequenceEqual(left.Voxels) && !p.Voxels.SequenceEqual(before.Voxels), Pump, "gedreht, gegen den Uhrzeigersinn");
                for (int i = 0; i < 3; i++) a.UseBlock(anvil);
                Assert.Eventually(() => a.PieceOn(anvil)!.Voxels.SequenceEqual(before.Voxels), Pump, "viermal gedreht");

                // Ein Schlag auf einen bestimmten Würfel, wie ein Linksklick ihn schickt
                var expected = before.Copy();
                Assert.True(expected.Apply(SmithMode.Hit, 8, 7, 0), "Schlag ändert das Vergleichsstück");
                a.SmithAction(SmithActionKind.Hammer, anvil, 8, 7, SmithMode.Hit, layer: 3);
                Assert.Eventually(() => a.PieceOn(anvil)!.Voxels.SequenceEqual(expected.Voxels), Pump, "der Server schlägt dasselbe");
                a.SmithAction(SmithActionKind.Hammer, anvil, 8, 7, SmithMode.Split, layer: 0);
                Assert.True(expected.Apply(SmithMode.Split, 8, 7, 0, 0), "unterster Würfel getrennt");
                Assert.Eventually(() => a.PieceOn(anvil)!.Voxels.SequenceEqual(expected.Voxels), Pump, "Trennen in Schicht 0");

                // Mit leerer Hand nimmt man das Stück herunter, Auflegen öffnet keine Wahl mehr
                a.SelectSlot(2);
                Pump();
                a.UseBlock(anvil);
                Assert.Eventually(() => !a.Anvils.ContainsKey(anvil) && a.Inventory.Snapshot().Any(x => Forging.IsPiece(x.Id)), Pump, "heruntergenommen");
                a.SelectSlot(Array.FindIndex(a.Inventory.Snapshot(), x => Forging.IsPiece(x.Id)));
                Pump();
                a.UseBlock(anvil);
                Assert.Eventually(() => a.PieceOn(anvil) is { } p && p.Voxels.SequenceEqual(expected.Voxels), Pump, "wieder aufgelegt, derselbe Stand");
                Thread.Sleep(300);
                Pump();
                Assert.True(a.Smith is null, "ein Schmiedestück braucht keine Wahl");
            }

            // Würfel überstehen den Neustart; alte Stücke mit Höhen werden geladen
            var storage = new WorldStorage(dir);
            var saved = storage.LoadSmithing();
            Assert.True(saved.Pieces.Count == 1 && saved.Pieces[0].Voxels is { Length: AnvilWork.Count / 4 }, "Würfel gespeichert");
            saved.Pieces.Add(new SavedSmithing.Piece { Id = 999, Recipe = pick.Id, Heights = Forging.IngotHeights() });
            storage.SaveSmithing(saved);
            using (var server = new GameServer(Options(dir)))
            {
                server.Start();
                Assert.Equal(2, server.SmithPieceCount, "neues und altes Stück geladen");
            }
            var again = new WorldStorage(dir).LoadSmithing();
            var kept = again.Pieces.Single(x => x.Id != 999);
            var converted = again.Pieces.Single(x => x.Id == 999);
            Assert.True(AnvilWork.Unpack(kept.Voxels!).Count(x => x != AnvilWork.Empty) == 2 * Forging.VoxelsPerIngot - 1, "Stand nach dem Neustart");
            Assert.True(converted.Voxels is { } cv && AnvilWork.Unpack(cv).SequenceEqual(AnvilWork.FromHeights(Forging.IngotHeights())),
                "altes Stück als Würfel gespeichert");
        }
        finally { Cleanup(dir); }
    }

    [Test]
    public static void AnvilTiersAndAnvilMold()
    {
        // Sieben Ambosse wie in Vintage Story in vier Richtungen; die alte 74 ist der Eisenamboss
        Assert.Equal(7, Anvils.Kinds.Select(k => k.Metal).Distinct().Count(), "Kupfer, drei Bronzen, Eisen, Meteoreisen, Stahl");
        foreach (var kind in Anvils.Kinds)
        for (int f = 0; f < 4; f++)
        {
            ushort id = Anvils.Rotated(kind.First, f);
            Assert.True(Anvils.Is(id) && Anvils.Of(id) == kind && Anvils.Facing(id) == f, $"{kind.Name}, Richtung {f}");
            var def = BlockRegistry.Get(id);
            Assert.True(def.Drop == kind.First && def.Name == kind.Name && def.ItemTile == Anvils.Tiles(id).Item
                        && ContainerRules.KindOf(id) == ContainerKind.Anvil && Models.Block(id)!.Max(b => b.Y1) == Anvils.Top, $"{def.Name} {f}: Modell bis zur Bahn, gibt sich selbst");
            Assert.True(kind.Tier >= Anvils.Bronze == Anvils.CanWork(kind.Tier, Metal.Iron), $"{def.Name}: was er schmiedet");
        }
        // Gegossen werden nur die Bronzen und Kupfer; Eisen, Meteoreisen und Stahl schmiedet man in zwei Teilen und verschweißt sie
        foreach (var metal in new[] { Metal.BismuthBronze, Metal.BlackBronze })
            Assert.Equal(Anvils.Kinds.Single(k => k.Metal == metal).First, Casting.Result(MoldShape.Anvil, metal), $"{metal} aus der Form");
        foreach (var (anvil, lower, upper, metal) in new[]
                 {
                     (OreIds.MeteorAnvil, OreIds.MeteorAnvilBase, OreIds.MeteorAnvilTop, Metal.MeteoricIron),
                     (OreIds.SteelAnvil, OreIds.SteelAnvilBase, OreIds.SteelAnvilTop, Metal.Steel),
                 })
        {
            Assert.True(Forging.All.Count(r => r.Metal == metal && (r.Output.Id == lower || r.Output.Id == upper)) == 2 && Casting.Result(MoldShape.Anvil, metal) == 0,
                $"{metal}: am Amboss");
            Assert.True(Recipes.All.Count(r => r.Output.Id == anvil && r.Inputs.Contains(lower) && r.Inputs.Contains(upper)) == 2, $"{metal}: verschweißt");
        }
        Assert.True(Anvils.Make(Anvils.Iron, 0) == BlockIds.Anvil && Anvils.Make(Anvils.Copper, 0) == BlockIds.CopperAnvil
                    && Anvils.Make(Anvils.Bronze, 2) == BlockIds.BronzeAnvil + 2, "Kennungen");
        Assert.True(Anvils.CanWork(Anvils.Copper, Metal.Bronze) && !Anvils.CanWork(Anvils.Copper, Metal.Iron)
                    && Anvils.CanWork(Anvils.Bronze, Metal.Iron) && !Anvils.CanWork(Anvils.Bronze, Metal.Steel)
                    && Anvils.CanWork(Anvils.Iron, Metal.Steel), "Stufen: Kupfer → Bronze, Bronze → Eisen, Eisen → Stahl");

        // Ambossform: Ton formen, brennen, 900 Einheiten Kupfer oder Bronze; Eisen und Zinn passen nicht
        var clay = Workpieces.Making(ItemIds.RawAnvilMold).Single();
        Assert.True(clay.Kind == WorkKind.Clay && clay.Cost >= 10, $"Ambossform aus Ton ({clay.Cost} Klumpen)");
        Assert.True(FireRules.Fired(ItemIds.RawAnvilMold) == ItemIds.AnvilMold && Metals.MoldOf(ItemIds.AnvilMold) == MoldShape.Anvil
                    && Metals.IsRawMold(ItemIds.RawAnvilMold) && Metals.Mold(MoldShape.Anvil) == ItemIds.AnvilMold, "brennen gibt die Ambossform");
        Assert.True(Casting.CastUnits(MoldShape.Anvil) == 900, "900 Einheiten (9 Barren)");
        Assert.True(Casting.Result(MoldShape.Anvil, Metal.Copper) == BlockIds.CopperAnvil && Casting.Result(MoldShape.Anvil, Metal.Bronze) == BlockIds.BronzeAnvil
                    && Casting.Result(MoldShape.Anvil, Metal.Tin) == 0, "Kupfer- und Bronzeamboss gegossen");
        Assert.True(!Recipes.All.Any(r => r.Output.Id is BlockIds.CopperAnvil or BlockIds.BronzeAnvil)
                    && !ItemCatalog.RecipesFor(BlockIds.Anvil).Any(r => r.Inputs.Any(i => i == Metals.Ingot(Metal.Copper) || i == Metals.Ingot(Metal.Bronze))),
            "keine Ambosse aus Kupfer oder Bronze im Raster");
        Assert.True(ItemCatalog.ProcessesFor(BlockIds.CopperAnvil).Any(p => p.Station == ContainerKind.Casting), "die Liste erklärt das Gießen");
        Assert.True(ItemCatalog.Listed.Any(d => d.Id == BlockIds.CopperAnvil) && !ItemCatalog.Listed.Any(d => d.Id == BlockIds.CopperAnvil + 1),
            "nur der Amboss nach Norden in der Liste");

        string dir = TempDir();
        try
        {
            using var server = new GameServer(Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            int SlotOf(ushort id) => Array.FindIndex(a.Inventory.Snapshot(), s => s.Id == id);
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            var spots = FreeSpots(a.World, feet).Take(4).ToArray();

            // Form am Boden, 900 Einheiten flüssiges Kupfer hinein, erstarren lassen, Kupferamboss herausnehmen
            Give(a, ItemIds.AnvilMold, 1);
            Assert.Eventually(() => SlotOf(ItemIds.AnvilMold) >= 0, Pump, "Ambossform");
            a.SelectSlot(SlotOf(ItemIds.AnvilMold));
            Pump();
            a.UseBlock(spots[0].Offset(0, -1, 0));
            Assert.Eventually(() => a.World.GetBlock(spots[0]) == BlockIds.CastingMold, Pump, "Form steht");
            server.SetOffHandForTest("Anna", new ItemStack(ItemIds.SteelTongs, 1)); // Heißes trägt man nur mit der Zange
            server.SetSlotForTest("Anna", 8, Casting.Molten(Metal.Copper, 600, 1250));
            a.SelectSlot(8);
            Assert.Eventually(() => a.Inventory[8].Id == ItemIds.CrucibleMolten, Pump, "Tiegel in der Hand");
            a.UseBlock(spots[0]);
            Assert.Eventually(() => server.MoldAt(spots[0]) is { Metal: Metal.Copper, Units: 600 }, Pump, "600 von 900");
            server.SetSlotForTest("Anna", 8, Casting.Molten(Metal.Copper, 400, 1250));
            Assert.Eventually(() => a.Inventory[8] is { Id: ItemIds.CrucibleMolten } c && Casting.Unpack(c.Data).Units == 400, Pump, "zweiter Tiegel");
            a.UseBlock(spots[0]);
            Assert.Eventually(() => server.MoldAt(spots[0]) is { Units: 900 } && Casting.Unpack(a.Inventory[8].Data).Units == 100, Pump,
                "voll, 100 bleiben im Tiegel");
            Assert.Eventually(() => server.MoldAt(spots[0]).Temperature < Casting.TakeOutBelow, Pump, "abgekühlt", timeoutMs: 40000);
            a.SelectSlot(7);
            Pump();
            a.UseBlock(spots[0]);
            Assert.Eventually(() => a.Inventory.CountOf(BlockIds.CopperAnvil) == 1, Pump, "Kupferamboss gegossen");
            Assert.Eventually(() => a.World.GetBlock(spots[0]) == BlockIds.Air, Pump, "die Ambossform ist dabei zerbrochen");
            Assert.Equal(0, a.Inventory.CountOf(ItemIds.AnvilMold), "keine Form zurück");

            // Setzen behält die Stufe
            a.SendMove(a.StartPosition, (float)(System.Math.PI * 1.5), 0);
            a.SelectSlot(SlotOf(BlockIds.CopperAnvil));
            Pump();
            a.RequestPlace(spots[1]);
            Assert.Eventually(() => a.World.GetBlock(spots[1]) == BlockIds.CopperAnvil + 1, Pump, "Kupferamboss nach Osten gesetzt");

            // Glühende Luppe (Eisen) nimmt der Kupferamboss nicht, glühende Bronze schon
            server.SetSlotForTest("Anna", 0, Heat.With(new ItemStack(ItemIds.Bloom, 1), 1100));
            a.SelectSlot(0);
            Assert.Eventually(() => a.Inventory[0].Id == ItemIds.Bloom, Pump, "Luppe in der Hand");
            a.UseBlock(spots[1]);
            Pump();
            System.Threading.Thread.Sleep(300);
            Pump();
            Assert.True(a.Inventory[0].Id == ItemIds.Bloom && !a.Anvils.ContainsKey(spots[1]), "Eisen bleibt in der Hand");
            server.SetSlotForTest("Anna", 0, Heat.With(new ItemStack(Metals.Ingot(Metal.Bronze), 1), 900));
            Assert.Eventually(() => a.Inventory[0].Id == Metals.Ingot(Metal.Bronze), Pump, "Bronzebarren in der Hand");
            a.UseBlock(spots[1]);
            Assert.Eventually(() => a.Inventory[0].IsEmpty && a.Anvils.ContainsKey(spots[1]), Pump, "Bronze liegt auf dem Kupferamboss");

            // Bronzeamboss: Eisen ja, Stahl nein; Eisenamboss: Stahl ja
            server.SetBlocks((spots[2], BlockIds.BronzeAnvil));
            Assert.Eventually(() => a.World.GetBlock(spots[2]) == BlockIds.BronzeAnvil, Pump, "Bronzeamboss");
            a.SmithAction(SmithActionKind.Close, spots[1]);
            server.SetSlotForTest("Anna", 0, Heat.With(new ItemStack(Metals.Ingot(Metal.Steel), 1), 1100));
            Assert.Eventually(() => a.Inventory[0].Id == Metals.Ingot(Metal.Steel), Pump, "Stahl in der Hand");
            a.UseBlock(spots[2]);
            Pump();
            System.Threading.Thread.Sleep(300);
            Pump();
            Assert.True(a.Inventory[0].Id == Metals.Ingot(Metal.Steel) && !a.Anvils.ContainsKey(spots[2]), "Stahl nicht auf dem Bronzeamboss");
            server.SetSlotForTest("Anna", 0, Heat.With(new ItemStack(ItemIds.Bloom, 1), 1100));
            Assert.Eventually(() => a.Inventory[0].Id == ItemIds.Bloom, Pump, "Luppe in der Hand");
            a.UseBlock(spots[2]);
            Assert.Eventually(() => a.Inventory[0].IsEmpty && a.Anvils.ContainsKey(spots[2]), Pump, "Luppe auf dem Bronzeamboss");
            server.SetBlocks((spots[3], BlockIds.AnvilWest));
            Assert.Eventually(() => a.World.GetBlock(spots[3]) == BlockIds.AnvilWest, Pump, "Eisenamboss");
            a.SmithAction(SmithActionKind.Close, spots[2]);
            server.SetSlotForTest("Anna", 0, Heat.With(new ItemStack(Metals.Ingot(Metal.Steel), 1), 1100));
            Assert.Eventually(() => a.Inventory[0].Id == Metals.Ingot(Metal.Steel), Pump, "Stahl in der Hand");
            a.UseBlock(spots[3]);
            Assert.Eventually(() => a.Inventory[0].IsEmpty && a.Anvils.TryGetValue(spots[3], out var v) && v.Item.Id == Metals.Ingot(Metal.Steel), Pump,
                "Stahl auf dem Eisenamboss");
        }
        finally
        {
            Cleanup(dir);
        }
    }

    [Test]
    public static void TripHammerOverTheAnvil()
    {
        string dir = TempDir();
        try
        {
            using var server = new GameServer(Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            server.SetOffHandForTest("Anna", new ItemStack(ItemIds.SteelTongs, 1)); // Heißes trägt man nur mit der Zange

            // Bühne: Steinboden; Dampfmaschine mit Wasser darunter, Achse, Hammerwerk (Nockenwelle entlang X, Kopf nach Norden); der Amboss
            // steht vor dem Kopf (Alles bewegt sich, Teil 4)
            var o = feet.Offset(1, 0, -2);
            var stage = new List<(BlockPos, ushort)>();
            for (int x = -1; x <= 4; x++)
            for (int z = -1; z <= 1; z++)
            {
                stage.Add((o.Offset(x, -1, z), BlockIds.Stone));
                for (int y = 0; y <= 2; y++) stage.Add((o.Offset(x, y, z), BlockIds.Air));
            }
            var engine = o;
            var hammer = o.Offset(2, 0, 0);
            var anvil = o.Offset(2, 0, -1);
            stage.Add((o.Offset(0, -1, 0), BlockIds.Water));
            stage.Add((engine, Facings.Make(BlockIds.SteamEngine, 1))); // Rückseite nach Osten zur Achse
            stage.Add((o.Offset(1, 0, 0), BlockIds.Axle));
            stage.Add((hammer, BlockIds.TripHammer));
            stage.Add((anvil, BlockIds.BronzeAnvil));
            server.SetBlocks(stage.ToArray());
            Assert.Eventually(() => a.World.GetBlock(hammer) == BlockIds.TripHammer && a.World.GetBlock(anvil) == BlockIds.BronzeAnvil, Pump, "Bühne steht");
            var def = BlockRegistry.Get(BlockIds.TripHammer);
            Assert.True(def.Render == RenderKind.Model && Models.Block(BlockIds.TripHammer)!.Min(b => b.Y0) == 0, "Hammerwerk als Gestell-Modell");
            server.PutInContainerForTest(engine, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 10));
            server.LightForTest(engine);
            Assert.Eventually(() => server.PowerAt(hammer).Supply == Mechanics.SteamEnginePower, Pump, "Kraft am Hammerwerk");
            Assert.True(server.PowerAt(hammer).Demand < 1, "leerer Amboss: das Hammerwerk will keine Kraft");
            // Teil G: das Spiel kennt den Stand selbst (Blickziel und Funken), mit derselben Rechnung wie der Server
            Assert.Equal(TripState.Empty, a.HammerState(hammer), "Stand: Amboss leer");

            // Glühende Luppe: das Hammerwerk schlägt sie von selbst zum Eisenbarren, der glühend liegen bleibt
            server.PutInContainerForTest(anvil, ContainerRules.AnvilInputSlot, Heat.With(new ItemStack(ItemIds.Bloom, 1), 1300));
            Assert.Eventually(() => server.PowerAt(hammer).Demand >= Mechanics.Demand(BlockIds.TripHammer), Pump, "es arbeitet und braucht Kraft");
            Assert.Eventually(() => a.Anvils.TryGetValue(anvil, out var v) && Forging.IsPiece(v.Item.Id) && v.Recipe >= 0, Pump, "Vorlage von selbst gewählt");
            Assert.Equal(TripState.Works, a.HammerState(hammer), "Stand: schlägt");
            Assert.Eventually(() => a.Anvils.TryGetValue(anvil, out var v) && v.Item.Id == Metals.Ingot(Metal.Iron) && Heat.Of(v.Item) > 500, Pump,
                "Luppe zum glühenden Eisenbarren geschlagen", 30000);
            Assert.Eventually(() => server.PowerAt(hammer).Demand < 1, Pump, "fertig: es steht still");
            Assert.Equal(TripState.ChooseRecipe, a.HammerState(hammer), "Stand: fertiger Barren liegt auf");

            // Ein Kupferbarren für ein Werkzeug: das Hammerwerk rührt ihn nicht an
            var pick = Forging.For(Metals.Ingot(Metal.Copper)).First(r => r.Output.Id == Metals.Tool(Metal.Copper, MetalTool.Pickaxe));
            server.SetBlocks((anvil, BlockIds.Air), (anvil, BlockIds.BronzeAnvil));
            server.SetSlotForTest("Anna", 0, Heat.With(new ItemStack(Metals.Ingot(Metal.Copper), 2), 1000));
            a.SelectSlot(0);
            Assert.Eventually(() => a.World.GetBlock(anvil) == BlockIds.BronzeAnvil && a.Inventory[0].Count == 2, Pump, "zwei Kupferbarren");
            a.UseBlock(anvil);
            Assert.Eventually(() => a.Smith is not null, Pump, "Vorlagenwahl");
            a.SmithAction(SmithActionKind.Select, anvil, recipe: pick.Id);
            Assert.Eventually(() => a.PieceOn(anvil)?.Recipe == pick.Id, Pump, "Spitzhacke gewählt");
            Assert.True(!a.Displays.ContainsKey(hammer), "eine Spitzhacke merkt sich der Amboss nicht");
            var before = a.PieceOn(anvil)!.Voxels.ToArray();
            System.Threading.Thread.Sleep(1500);
            Pump();
            Assert.True(a.PieceOn(anvil)!.Voxels.SequenceEqual(before) && server.PowerAt(hammer).Demand < 1, "Werkzeuge schmiedet das Hammerwerk nicht");
            Assert.Equal(TripState.NotForHammer, a.HammerState(hammer), "Stand: nur von Hand");

            // Blech: Vorlage „Blech“ mit einem Barren wartet auf den zweiten, dann schlägt das Hammerwerk es fertig
            a.SelectSlot(1);
            Pump();
            a.UseBlock(anvil);
            Assert.Eventually(() => !a.Anvils.ContainsKey(anvil), Pump, "Spitzhacken-Stück heruntergenommen");
            server.SetSlotForTest("Anna", 0, Heat.With(new ItemStack(Metals.Ingot(Metal.Copper), 2), 1000));
            server.SetSlotForTest("Anna", 1, ItemStack.Empty);
            a.SelectSlot(0);
            Assert.Eventually(() => a.Inventory[0].Count == 2 && a.Inventory[1].IsEmpty, Pump, "wieder zwei Kupferbarren");
            var plate = Forging.For(Metals.Ingot(Metal.Copper)).Single(r => r.Output.Id == ItemIds.CopperPlate);
            a.UseBlock(anvil);
            Assert.Eventually(() => a.Smith is not null, Pump, "Vorlagenwahl");
            a.SmithAction(SmithActionKind.Select, anvil, recipe: plate.Id);
            Assert.Eventually(() => a.PieceOn(anvil)?.Recipe == plate.Id, Pump, "Blech gewählt");
            Assert.Eventually(() => a.Displays.TryGetValue(hammer, out var wish) && wish is [var memo] && memo.Id == plate.Output.Id, Pump, "Blech merkt er sich für gebrachte Barren, das Infofeld nennt es");
            System.Threading.Thread.Sleep(800);
            Pump();
            Assert.True(a.PieceOn(anvil)!.Volume == Forging.VoxelsPerIngot, "mit einem Barren wartet es");
            Assert.Equal(TripState.NeedsIngot, a.HammerState(hammer), "Stand: Metall fehlt");
            a.UseBlock(anvil);
            Assert.Eventually(() => a.Anvils.TryGetValue(anvil, out var v) && v.Item.Id == ItemIds.CopperPlate, Pump, "zweiter Barren: Kupferblech geschlagen", 30000);
        }
        finally
        {
            Cleanup(dir);
        }
    }

    private static string TempDir() => Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);

    private static void Cleanup(string dir)
    {
        try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
    }

    private static ServerOptions Options(string dir, double fireSpeed = 10) => new()
    {
        WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback,
        ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false, QuickIgnite = true, FireSpeed = fireSpeed,
    };

    private static void Give(GameClient a, ushort id, int count) => a.SendChat($"/gib {ItemRegistry.Get(id).Key} {count}");

    /// <summary>Plätze nahe den Füßen, an denen man etwas auf festen Boden stellen kann.</summary>
    private static IEnumerable<BlockPos> FreeSpots(ChunkMap world, BlockPos feet)
    {
        for (int r = 2; r <= 3; r++)
        for (int dz = -r; dz <= r; dz++)
        for (int dx = -r; dx <= r; dx++)
        {
            if (System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dz)) != r || (dx + dz) % 2 != 0) continue;
            for (int dy = -2; dy <= 2; dy++)
            {
                var p = feet.Offset(dx, dy, dz);
                if (world.GetBlock(p) == BlockIds.Air && BlockRegistry.IsOpaque(world.GetBlock(p.Offset(0, -1, 0))))
                {
                    yield return p;
                    break;
                }
            }
        }
    }
}
