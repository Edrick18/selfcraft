using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>
/// Paket Handcraft: weitere Baustoffe zum Meißeln, Ziegelverbände, Handmühlen, Fenstertüren, Schrank aus Teilen, freie Stützbalken, farbige Schilder, Brände
/// aus Mehl und Met, ganzer Fisch, Papyruswurzel, Lederbezug.
/// </summary>
public static class HandcraftTests
{
    private const int West = 1, Top = 2;

    private static readonly ContentPack Pack = ContentPacks.Of(ContentId.Handcraft);

    private static IEnumerable<BlockDef> Blocks => Enumerable.Range(HandIds.First, HandIds.End - HandIds.First).Select(i => (ushort)i).Where(BlockRegistry.Exists).Select(BlockRegistry.Get);

    private static IEnumerable<ItemDef> Items => ItemRegistry.All.Where(d => HandIds.IsItem(d.Id));

    private static Rig OnFloor()
    {
        var rig = new Rig();
        rig.Build([.. from x in Enumerable.Range(-2, 10) from z in Enumerable.Range(-3, 8) select (rig.At(x, -1, z), BlockIds.Stone)]);
        return rig;
    }

    private static void Wait(Rig rig, double seconds = 0.35)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < seconds) { rig.Pump(); Thread.Sleep(10); }
    }

    // ---------------- Listen ----------------

    [Test]
    public static void EverythingHasANameAWayToGetItAndALook()
    {
        var listed = ItemCatalog.Listed.Select(d => d.Id).ToHashSet();
        var made = Recipes.All.Select(r => r.Output.Id).Concat(ItemCatalog.Processes().Select(p => p.Output)).ToHashSet();
        foreach (var b in Blocks.Where(b => !Chiseled.Is(b.Id)))
        {
            ushort item = HandIds.ItemOf(b.Id);
            Assert.True(item != 0 && (b.Drop == item || b.Drop == 0 && Doors.IsDoor(b.Id) && Doors.IsUpper(b.Id)) && b.Name.StartsWith(BlockRegistry.Get(item).Name), $"{b.Key}: Gegenstand {item}, gibt {b.Drop}");
            Assert.Equal(item == b.Id, listed.Contains(b.Id), $"{b.Key}: nur der Gegenstand steht im Katalog");
            Assert.Equal(ItemRegistry.MaxStack(item), ItemRegistry.MaxStack(b.Id), $"{b.Key}: Stapel");
            Assert.True(made.Contains(item), $"{b.Name}: Rezept");
            Assert.True(ContentPacks.Owner(b.Id) == Pack, $"{b.Key}: gehört dem Paket");
            if (b.Render == RenderKind.Model) Assert.True(Models.Block(b.Id) is { Count: > 4 }, $"{b.Key}: Form");
            if (item != b.Id) continue;
            Assert.True(Models.Item(b.Id).Indices.Count > 0, $"{b.Name}: Form in der Hand");
            Assert.True(Pack.Explains(b.Id) && Pack.Source(b.Id) is { Length: > 20 }, $"{b.Name}: Kurztext");
        }
        foreach (var d in Items)
        {
            Assert.True(Models.Item(d.Id).Indices.Count > 0, $"{d.Name}: Form");
            if (!listed.Contains(d.Id)) continue; // Liter und Eimer zeigt das Fass
            Assert.True(made.Contains(d.Id), $"{d.Name}: Rezept oder Verfahren");
        }
        Assert.Equal(Items.Count(), Items.Select(d => d.Name).Distinct().Count(), "kein Name doppelt");
        Assert.True(Blocks.Count(b => !Chiseled.Is(b.Id)) > 1300 && Blocks.Count(b => Chiseled.Is(b.Id)) > 350, "alles angemeldet");
        Assert.True(!Enumerable.Range(0, 65536).Any(i => HiveLooks.Is((ushort)i) && BlockRegistry.Exists((ushort)i)), "keine Bildnummer liegt auf einem Block");
        Assert.True(Items.All(d => d.Id < 30000) && Blocks.All(b => b.Id is >= 62500 and < 65000), "im eigenen Bereich");
    }

    [Test]
    public static void TilesAreDrawnAndDiffer()
    {
        var seen = new Dictionary<string, int>();
        for (int k = 0; k < HandcraftPack.AllTiles; k++)
        {
            byte[] rgba = TextureAtlas.BuildTileRgba(HandcraftPack.Tile(k));
            string print = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(rgba));
            Assert.True(seen.TryAdd(print, k), $"Kachel {k} sieht aus wie {seen.GetValueOrDefault(print)}");
            Assert.True(Enumerable.Range(0, rgba.Length / 4).Select(i => rgba[i * 4] << 16 | rgba[i * 4 + 1] << 8 | rgba[i * 4 + 2]).Distinct().Count() > 12, $"Kachel {k} ist leer");
        }
    }

    // ---------------- Meißeln ----------------

    [Test]
    public static void MoreStuffsCanBeChiseled()
    {
        Assert.Equal(MoreCuts.Materials.Length, MoreCuts.Materials.Distinct().Count(), "keiner doppelt");
        foreach (ushort m in MoreCuts.Materials)
        {
            ushort cut = Chiseled.Of(m);
            Assert.True(MoreCuts.IsCut(cut) && Chiseled.MaterialOf(cut) == m && Chiseled.Is(cut), $"{BlockRegistry.Get(m).Name}: gemeißelte Fassung");
            Assert.True(BlockRegistry.Get(cut).Drop == BlockRegistry.Get(m).Drop, $"{BlockRegistry.Get(m).Name}: gibt, was der ganze Block gibt");
            Assert.True(MoreCuts.PassesLight(cut) || !Glazing.IsGlassTile(BlockRegistry.Get(m).TileSide), $"{BlockRegistry.Get(m).Name}: Durchsichtiges bleibt durchsichtig");
        }
        foreach (ushort m in (ushort[])[Glazing.Block, BlockIds.DryStoneWall, FloraIds.GlacierIce, Masonry.Timber(null, TimberPattern.Cross), Masonry.Plaster(Dye.Red), OreIds.Peridotite])
            Assert.True(Chiseled.Of(m) != 0, $"{BlockRegistry.Get(m).Name} lässt sich meißeln");
        foreach (ushort m in (ushort[])[BlockIds.Dirt, BlockIds.Sand, BlockIds.Chest, BlockIds.IronHatch])
            Assert.True(Chiseled.Of(m) == 0, $"{BlockRegistry.Get(m).Name} nicht");
    }

    [Test]
    public static void AStairIsChiseledFromItsOwnShape()
    {
        int m = Array.FindIndex(Shapes.Materials, k => k.Block == BlockIds.BrickWall);
        ushort slab = Shapes.Slab(m), stair = Shapes.Stair(m), cut = Chiseled.Of(BlockIds.BrickWall);
        byte[] low = MoreCuts.OfOctants(Shapes.Octants(slab)), steps = MoreCuts.OfOctants(Shapes.Octants(stair, 0));
        Assert.Equal(Chiseled.Cells / 2, Chiseled.Count(low), "ein Halbblock hat halb so viele Würfel");
        Assert.Equal(Chiseled.Cells * 3 / 4, Chiseled.Count(steps), "eine Treppe drei Viertel");
        Assert.True(MoreCuts.Left(cut, low) == slab && MoreCuts.Left(cut, steps) == stair, "und so kommen sie zurück");
        var full = new byte[Chiseled.Bytes];
        Array.Fill(full, (byte)255);
        full[0] &= 0xFE;
        Assert.True(MoreCuts.Left(cut, full) == BlockIds.BrickWall && MoreCuts.PartLeft(cut, full) == 0, "ein fast ganzer Block gibt den ganzen");

        using var rig = OnFloor();
        var at = rig.At(2);
        rig.Build((at, slab));
        rig.Hold(Chisels.Of(Metal.Copper), 1);
        rig.Server.SetSlotForTest("Anna", 1, new ItemStack(Metals.Tool(Metal.Copper, MetalTool.Hammer), 1));
        Assert.Eventually(() => !rig.Client.Inventory[1].IsEmpty, rig.Pump, "Hammer");
        rig.Client.SelectSlot(1);
        rig.Client.SwapHands();
        Assert.Eventually(() => !rig.Client.OffHand.IsEmpty, rig.Pump, "in der Nebenhand");
        rig.Client.SelectSlot(0);
        rig.Pump();
        rig.Client.Chisel(at, 0, 7, 0, 1);
        Assert.Eventually(() => rig.Block(at) == cut && rig.Client.World.ShapeAt(at) is { } s && Chiseled.Count(s) == Chiseled.Cells / 2 - 1, rig.Pump, "der Halbblock fängt mit seiner Form an");
        rig.Client.RequestBreak(at);
        Assert.Eventually(() => rig.Block(at) == BlockIds.Air, rig.Pump, "abgebaut");
        Assert.True(rig.Settled(slab) == 1 && rig.Total(BlockIds.BrickWall) == 0, "zurück kommt der Halbblock, kein ganzer Block");
    }

    // ---------------- Schrank ----------------

    [Test]
    public static void CabinetsTakeGoodsAndDoors()
    {
        using var rig = OnFloor();
        ushort whole = Cabinets.Make(2, CabinetPart.Whole), other = (ushort)(HandIds.SolidDoor + 3), solid = (ushort)(HandIds.SolidDoor + 2), glass = (ushort)(HandIds.GlassDoor + 2);
        var at = rig.At(2);
        rig.Hold(whole, 1);
        rig.Client.RequestPlace(at, Top);
        Assert.Eventually(() => Cabinets.Is(rig.Block(at)), rig.Pump, "steht");
        ushort open = rig.Block(at);
        Assert.Equal(1, Cabinets.FacingOf(open), "der Rücken liegt von Anna weg");
        PlaceSpot Spot(int place) => Enumerable.Range(0, 256).Select(i => new PlaceSpot((byte)(i % 16), (byte)(place < 4 ? 12 : 4), (byte)(i / 16))).First(s => Cabinets.PlaceAt(open, s) == place);
        CabinetDoors Doors() => Cabinets.DoorsOf(rig.Block(at));
        ItemStack Slot(int i) => rig.Server.ContainerSlotsForTest(at)[i];

        rig.Hold(ItemIds.Bread, 2);
        rig.Client.UseBlock(at, false, Spot(1));
        Assert.Eventually(() => Slot(1).Id == ItemIds.Bread, rig.Pump, "oben, zweiter Platz");
        rig.Client.UseBlock(at, false, Spot(6));
        Assert.Eventually(() => Slot(6).Id == ItemIds.Bread && rig.Client.Inventory[0].IsEmpty, rig.Pump, "unten, dritter Platz");
        Assert.Eventually(() => rig.Client.Displays.TryGetValue(at, out var shown) && shown.Count(s => !s.IsEmpty) == 2, rig.Pump, "alle sehen es");

        rig.Hold(other, 1);
        rig.Client.UseBlock(at, false, Spot(0));
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains("demselben Holz")), rig.Pump, "fremdes Holz passt nicht");
        rig.Hold(solid, 1);
        rig.Client.UseBlock(at, false, Spot(0));
        Assert.Eventually(() => Doors() == CabinetDoors.SolidOpen && rig.Client.Inventory[0].IsEmpty, rig.Pump, "eingehängt, noch offen");
        rig.Client.UseBlock(at, false, Spot(0));
        Assert.Eventually(() => Doors() == CabinetDoors.Solid, rig.Pump, "leere Hand auf leerem Platz schließt");
        Assert.True(!Cabinets.Shows(rig.Block(at)), "durch Holz sieht man nichts");
        rig.Client.UseBlock(at, false, Spot(1));
        Assert.Eventually(() => Doors() == CabinetDoors.SolidOpen, rig.Pump, "Rechtsklick öffnet");
        Assert.True(Slot(1).Id == ItemIds.Bread, "ohne gleich etwas herauszunehmen");
        rig.Stand(sneak: true);
        rig.Client.UseBlock(at, true, Spot(0));
        Assert.Eventually(() => Doors() == CabinetDoors.None && rig.Client.Inventory.CountOf(solid) == 1, rig.Pump, "Umschalt hängt sie aus");
        rig.Hold(glass, 1);
        rig.Client.UseBlock(at, false, Spot(0));
        Assert.Eventually(() => Doors() == CabinetDoors.GlassOpen, rig.Pump, "Türen mit Glas");
        rig.Client.RequestBreak(at);
        Assert.Eventually(() => rig.Block(at) == BlockIds.Air, rig.Pump, "abgebaut");
        Assert.True(rig.Settled(ItemIds.Bread) == 2 && rig.Total(glass) == 1 && rig.Total(whole) == 1, "Inhalt, Türen und Schrank liegen da");
    }

    [Test]
    public static void CabinetPartsLineUp()
    {
        using var rig = OnFloor();
        ushort bottom = Cabinets.Make(0, CabinetPart.Bottom, 2), top = Cabinets.Make(0, CabinetPart.Top);
        rig.Build((rig.At(2), bottom));
        rig.Hold(top, 1);
        rig.Client.RequestPlace(rig.At(2, 1), Top);
        Assert.Eventually(() => rig.Block(rig.At(2, 1)) == Cabinets.Make(0, CabinetPart.Top, 2), rig.Pump, "das Oberteil dreht sich wie das Unterteil");
    }

    // ---------------- Freie Stützbalken ----------------

    [Test]
    public static void BeamsStandBetweenTwoPointsAndSurviveASave()
    {
        string dir = MechanicsTests.TempDir();
        BlockPos o, a, b;
        ushort item = HandIds.BeamItem + 1;
        try
        {
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var anna = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                var chats = new List<string>();
                void Pump() => anna.Poll(e => { if (e is ClientEvent.Chat c) chats.Add(c.Text); });
                o = MechanicsTests.Area(anna, Pump).Offset(0, 0, 2);
                a = o.Offset(-2, 0, 0);
                b = o.Offset(3, 3, 0);
                Assert.Eventually(() => anna.World.HasChunk(o.Chunk) && anna.World.HasChunk(b.Chunk), Pump, "geladen");
                server.SetBlocks((a, BlockIds.Stone), (b, BlockIds.Stone), (o.Offset(0, -1, 2), BlockIds.Stone));
                Assert.Eventually(() => anna.World.GetBlock(b) == BlockIds.Stone, Pump, "Pfosten");
                server.ClearInventoryForTest("Anna");
                server.SetSlotForTest("Anna", 0, new ItemStack(item, 16));
                anna.SelectSlot(0);
                anna.SendMove(new Vec3d(o.X + 0.5, o.Y, o.Z + 2.5), 0, 0);
                Assert.Eventually(() => anna.Inventory[0].Count == 16, Pump, "in der Hand");
                var from = new Vec3d(a.X + 1, a.Y + 0.5, a.Z + 0.5);
                var to = new Vec3d(b.X, b.Y + 0.5, b.Z + 0.5);

                anna.SetBeam(a, from);
                Assert.Eventually(() => anna.BeamStart is not null, Pump, "das erste Ende sitzt");
                anna.SetBeam(b, to);
                Assert.Eventually(() => anna.World.Beams.Count == 1, Pump, "der Balken steht");
                var beam = anna.World.Beams.All.Single();
                Assert.True(beam.Wood == 1 && System.Math.Abs(beam.Length - 5) < 0.05, $"schräg, {beam.Length:0.00} lang");
                Assert.Eventually(() => anna.Inventory[0].Count == 16 - Beam.Cost(beam.Length), Pump, "je angefangenem Block ein Stück");
                Assert.Equal(5, Beam.Cost(beam.Length), "fünf Blöcke, fünf Balken");

                // Der Balken ist fest: auf halber Höhe stößt man an, daneben nicht
                var mid = from + (to - from) * 0.5;
                bool Hits(Vec3d p) => anna.World.Beams.Touches((int)System.Math.Floor(p.X), (int)System.Math.Floor(p.Y), (int)System.Math.Floor(p.Z), p.X - 0.05, p.Y - 0.05, p.Z - 0.05, p.X + 0.05, p.Y + 0.05, p.Z + 0.05);
                Assert.True(Hits(mid) && !Hits(mid + new Vec3d(0, 0.6, 0)) && !Hits(mid + new Vec3d(0, 0, 0.4)), "Körper genau um das Holz");
                Assert.True(beam.Hit(mid + new Vec3d(0, 0, 2), new Vec3d(0, 0, -1), 5) is > 1.7 and < 2, "der Blick trifft");

                // ohne Brechstange bleibt er
                anna.PryBeam(beam.Id);
                Thread.Sleep(200);
                Pump();
                Assert.Equal(1, anna.World.Beams.Count, "nur die Brechstange nimmt ihn ab");
                server.SetSlotForTest("Anna", 1, new ItemStack(ItemRegistry.All.First(d => Crowbars.Is(d.Id)).Id, 1));
                anna.SelectSlot(1);
                Assert.Eventually(() => !anna.Inventory[1].IsEmpty, Pump, "Brechstange");
                anna.PryBeam(beam.Id);
                Assert.Eventually(() => anna.World.Beams.Count == 0 && anna.Inventory.CountOf(item) == 16, Pump, "ab, und alles zurück");

                // zu weit, dann wieder richtig
                anna.SelectSlot(0);
                anna.SetBeam(a, from);
                Assert.Eventually(() => anna.BeamStart is not null, Pump, "noch einmal angesetzt");
                anna.SetBeam(b, to);
                Assert.Eventually(() => anna.World.Beams.Count == 1, Pump, "steht wieder");
            }
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var anna = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => anna.Poll(_ => { });
                Assert.Eventually(() => anna.World.Beams.Count == 1, Pump, "nach dem Laden noch da");
                Assert.Eventually(() => anna.World.HasChunk(a.Chunk), Pump, "geladen");
                server.SetBlocks((a, BlockIds.Air));
                Assert.Eventually(() => anna.World.Beams.Count == 0, Pump, "ohne Halt fällt er");
                Assert.Eventually(() => server.LooseItemCount(item) + anna.Inventory.CountOf(item) == 16, Pump, "und liegt da");
            }
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }

    [Test]
    public static void TwoBeamsHoldOnlyWhatHangsOnSomethingFirm()
    {
        using var rig = OnFloor();
        ushort item = HandIds.BeamItem;
        rig.Build((rig.At(3), BlockIds.Stone), (rig.At(3, 1), BlockIds.Stone), (rig.At(3, 2), BlockIds.Stone), (rig.At(-1), BlockIds.Stone), (rig.At(-1, 1), BlockIds.Stone), (rig.At(-1, 2), BlockIds.Stone));
        rig.Hold(item, 32);
        rig.Client.SendMove(new Vec3d(rig.O.X + 1.5, rig.O.Y, rig.O.Z + 2.5), 0, 0);
        var p = rig.O;
        Vec3d V(double x, double y, double z) => new(p.X + x, p.Y + y, p.Z + z);
        rig.Client.SetBeam(rig.At(-1, 2), V(0, 2.5, 0.5));
        rig.Client.SetBeam(rig.At(3, 2), V(3, 2.5, 0.5));
        Assert.Eventually(() => rig.Client.World.Beams.Count == 1, rig.Pump, "der waagerechte");
        // eine Strebe vom Boden an die Mitte des ersten
        rig.Client.SetBeam(rig.At(1, -1, 0), V(1.5, 0, 0.5));
        rig.Client.SetBeam(rig.At(1, 2, 0), V(1.5, 2.375, 0.5));
        Assert.Eventually(() => rig.Client.World.Beams.Count == 2, rig.Pump, "ein Balken hält den anderen");
        rig.Server.SetBlocks((rig.At(3, 2), BlockIds.Air));
        Assert.Eventually(() => rig.Client.World.Beams.Count == 0, rig.Pump, "fällt der erste, fällt die Strebe mit");
        Assert.Equal(32, rig.Settled(item), "nichts verloren");
    }

    // ---------------- Schilder ----------------

    [Test]
    public static void SignsAreWrittenInColour()
    {
        using var rig = OnFloor();
        var at = rig.At(2);
        rig.Build((at, (ushort)(Shelves.Sign + 4))); // auf dem Pfosten
        rig.Hold(ItemIds.Stick, 1);
        rig.Client.EditSign(at, "Schmiede");
        Assert.Eventually(() => rig.Client.SignTexts.GetValueOrDefault(at) == "Schmiede", rig.Pump, "beschriftet");
        Assert.True(!rig.Client.SignPaints.ContainsKey(at) && rig.Server.SignPaintForTest(at) == 0, "ohne Pigment eingebrannt");
        ushort red = ItemIds.DyeOf(Dye.Red);
        rig.Hold(red, 64);
        rig.Client.EditSign(at, "Schmiede");
        Assert.Eventually(() => rig.Client.SignPaints.TryGetValue(at, out byte paint) && paint == WritingIds.Pigment(red), rig.Pump, "rot, auch wenn der Text bleibt");
        rig.Client.EditSign(at, "Ofen");
        Assert.Eventually(() => rig.Client.SignTexts.GetValueOrDefault(at) == "Ofen" && rig.Client.SignPaints.ContainsKey(at), rig.Pump, "neuer Text, gleiche Farbe");
        rig.Hold(ItemIds.Charcoal, 1);
        rig.Client.EditSign(at, "Ofen");
        Assert.Eventually(() => rig.Client.SignPaints.GetValueOrDefault(at) != WritingIds.Pigment(red), rig.Pump, "Holzkohle macht sie dunkel");
        rig.Hold(red, 64);
        rig.Client.EditSign(at, "Ofen");
        Assert.Eventually(() => rig.Client.SignPaints.GetValueOrDefault(at) == WritingIds.Pigment(red), rig.Pump, "wieder rot");
        rig.Server.SetBlocks((at, BlockIds.Air));
        Assert.Eventually(() => !rig.Client.SignPaints.ContainsKey(at) && rig.Server.SignPaintForTest(at) == 0, rig.Pump, "ohne Schild keine Farbe");
    }

    // ---------------- Getränke ----------------

    [Test]
    public static void FlourBecomesBeerAndSpirit()
    {
        Assert.Equal(GrainBrews.Count, GrainBrews.All.Length, "fünf Sorten");
        for (int k = 0; k < GrainBrews.Count; k++)
        {
            var sort = GrainBrews.All[k];
            ItemStack[] slots = [.. Enumerable.Repeat(ItemStack.Empty, Barrels.Slots)];
            slots[Barrels.LiquidSlot] = new ItemStack(ItemIds.WaterLiquid, 50);
            slots[Barrels.InputSlot] = new ItemStack(sort.Flour, 50);
            Assert.True(Barrels.Convert(slots) && slots[Barrels.LiquidSlot] is { Count: 50 } mash && mash.Id == GrainBrews.Mash(k) && slots[Barrels.InputSlot].IsEmpty, $"{sort.Mash}: ein Mehl je Liter");
            var drink = Drinks.ByLiquid(GrainBrews.Mash(k))!;
            Assert.True(drink.Ferments == GrainBrews.Brew(k) && drink.Per == 5 && drink.Hours == 336 && Drinks.ShelfHours(drink) == 0, $"{sort.Mash} gärt 14 Tage, fünf Liter geben einen");
            var beer = Drinks.ByLiquid(drink.Ferments)!;
            Assert.True(beer.Name == sort.Brew && beer.Distils == GrainBrews.Spirit(k) && Drinks.ShelfHours(beer) == Drinks.CiderHours, $"{sort.Brew} hält wie anderes Bier und hat seinen Brand");
            Assert.True(ItemRegistry.Get(beer.Cup).Food is { Satiety: 80, Group: FoodGroup.Grain }, $"Becher {sort.Brew}");
            Assert.True(ItemCatalog.Processes().Any(p => p.Input == sort.Flour && p.Output == beer.Cup), $"{sort.Brew}: Weg im Buch");
            Assert.True(Models.Item(beer.Bucket).Indices.Count > 0 && Models.Item(beer.Cup).Indices.Count > 0, $"{sort.Brew}: Eimer und Becher");
        }
        Assert.Equal("Metbrand", Drinks.ByLiquid(Drinks.ByLiquid(ItemIds.MeadLiquid)!.Distils)!.Name, "Met lässt sich brennen");
        Assert.Equal(ItemIds.VodkaLiquid, Drinks.ByLiquid(ItemIds.BeerLiquid)!.Distils, "Bier aus Malz gibt weiter Wodka");
    }

    // ---------------- Kleinkram ----------------

    [Test]
    public static void WholeFishRoastsBySize()
    {
        ushort perch = Fishes.Get(FishKind.Perch).Item, trout = Fishes.Get(FishKind.Trout).Item, salmon = Fishes.Get(FishKind.Salmon).Item, tuna = Fishes.Get(FishKind.Tuna).Item;
        Assert.Equal((RoastFishes.Id(0), 150.0, 30.0), Cooking.Single(perch), "Barsch");
        Assert.Equal((RoastFishes.Id(1), 150.0, 90.0), Cooking.Single(trout), "Forelle");
        Assert.Equal((RoastFishes.Id(2), 150.0, 150.0), Cooking.Single(salmon), "Lachs");
        Assert.Equal((RoastFishes.Id(3), 150.0, 330.0), Cooking.Single(tuna), "Thunfisch");
        Assert.Equal(RoastFishes.Id(2), Cooking.Single(new ItemStack(Fishes.Get(FishKind.Catfish).Item, 1, 0, FishItems.Small)).Output, "ein kleiner Wels gibt weniger");
        Assert.True(Cooking.PieceSeconds(new ItemStack(tuna, 1), 600) == 330 / 4.0, "heißer geht es schneller");
        foreach (var fish in Fishes.All)
        {
            int fillets = FishItems.FilletsOf(new ItemStack(fish.Item, 1));
            Assert.True(ItemRegistry.Get(Cooking.Single(fish.Item).Output).Food!.Satiety < fillets * FishItems.PotSatiety, $"{fish.Name}: zerlegt im Eintopf mehr");
        }
        for (int i = 0; i < RoastFishes.All.Length; i++) Assert.True(Farming.Perish(RoastFishes.Id(i)) == Farming.Perish(ItemIds.FriedFillet), "hält wie gebratenes Filet");
    }

    [Test]
    public static void RootsQuernsAndLeather()
    {
        Assert.Equal((ItemIds.CookedCattailRoot, 150.0, 30.0), Cooking.Single(HandIds.PapyrusRoot), "die Papyruswurzel gart wie die vom Rohrkolben");
        Assert.True(Recipes.All.Any(r => r.Output.Id == HandIds.PapyrusRoot && r.Inputs.SequenceEqual([FloraIds.Papyrus])), "aus der ausgegrabenen Pflanze");
        ushort[] rocks = [BlockIds.Granite, BlockIds.Basalt, Rocks.Andesite, OreIds.Peridotite];
        ushort[] mills = [BlockIds.Millstone, Querns.Block(0), Querns.Block(1), Querns.Block(2)];
        for (int k = 0; k < mills.Length; k++)
            Assert.True(Recipes.All.Any(r => r.Output.Id == mills[k] && r.Inputs.Contains(rocks[k])), $"{BlockRegistry.Get(mills[k]).Name} aus {BlockRegistry.Get(rocks[k]).Name}");
        foreach (ushort mill in mills) Assert.Equal(ContainerRules.KindOf(BlockIds.Millstone), ContainerRules.KindOf(mill), "mahlt wie die alte");
        var look = Overlays.ByKey("leather");
        Assert.True(OverlayItems.ItemFor(look) == HandIds.LeatherCover && OverlayItems.LooksOf(HandIds.LeatherCover).SequenceEqual([look]) && OverlayItems.Cost(look) == 1, "ein Bezug je Seite");

        using var rig = OnFloor();
        var wall = rig.At(2, 1);
        rig.Build((wall, BlockIds.Planks));
        rig.Hold(HandIds.LeatherCover, 2);
        rig.Client.SendContent(new OverlayPutMsg(wall, West, (ushort)look.Number));
        Assert.Eventually(() => Overlays.ImageOf(rig.Client.World.OverlayAt(wall, West)) == look.First && rig.Client.Inventory[0].Count == 1, rig.Pump, "angebracht");
        rig.Client.SendContent(new OverlayScrapeMsg(wall, West));
        Wait(rig);
        Assert.True(rig.Client.World.OverlayAt(wall, West) != 0, "mit der Hand geht er nicht ab");
        rig.Hold(ItemRegistry.All.First(d => d.Tool?.Kind == ToolKind.Knife).Id, 1);
        rig.Client.SendContent(new OverlayScrapeMsg(wall, West));
        Assert.Eventually(() => rig.Client.World.OverlayAt(wall, West) == 0, rig.Pump, "mit dem Messer");
        Assert.Equal(1, rig.Settled(HandIds.LeatherCover), "und man hat ihn wieder");
    }

    [Test]
    public static void BrickCoursesTurnIntoEachOther()
    {
        var alone = Recipes.All.Where(r => HandIds.FirstRecipe <= r.Id && r.Id < HandIds.FirstRecipe + 250).ToList();
        Assert.True(alone.Count > 150, $"{alone.Count} Rezepte");
        var made = alone.Select(r => r.Output.Id).ToHashSet();
        foreach (ushort id in BrickPatterns.All)
        {
            Assert.True(made.Contains(id), $"{BlockRegistry.Get(id).Name}: Rezept");
            Assert.True(Chiseled.Of(id) != 0, $"{BlockRegistry.Get(id).Name}: lässt sich meißeln");
        }
        foreach (var (block, name) in BrickPatterns.ShapeStuffs) Assert.True(Shapes.Materials.Any(m => m.Block == block) && Shapes.HasStairs(block), $"Treppe aus {name}");
    }

    [Test]
    public static void PaneDoorsWorkLikeDoors()
    {
        using var rig = OnFloor();
        ushort door = HandIds.PaneDoor, hatch = HandIds.PaneHatch;
        Assert.True(Doors.IsDoor(door) && Gates.ItemOf(hatch) == hatch, "Tür und Falltür");
        var at = rig.At(2);
        rig.Hold(door, 1);
        rig.Client.RequestPlace(at, Top);
        Assert.Eventually(() => HandIds.IsPaneDoor(rig.Block(at)) && HandIds.IsPaneDoor(rig.Block(at.Offset(0, 1, 0))), rig.Pump, "steht zwei hoch");
        ushort shut = rig.Block(at);
        rig.Client.UseBlock(at);
        Assert.Eventually(() => rig.Block(at) != shut, rig.Pump, "geht auf");
        rig.Client.UseBlock(at);
        Assert.Eventually(() => rig.Block(at) == shut, rig.Pump, "und zu");
        rig.Client.RequestBreak(at);
        Assert.Eventually(() => rig.Block(at.Offset(0, 1, 0)) == BlockIds.Air, rig.Pump, "ganz ab");
        Assert.Equal(1, rig.Settled(door), "eine Tür zurück");
    }
}
