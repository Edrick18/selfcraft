using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Rüstungs-Baukasten: Regeln und Werte der Teile, der Rüstungsständer und die zusammengebauten Stücke.</summary>
public static class ArmorStandTests
{
    // ---------------- Regeln und Werte ----------------

    [Test]
    public static void PartsGoOnFromInsideOutAndNeedFreePlacesWhenSplit()
    {
        for (int i = 0; i < ArmorParts.Count; i++)
        {
            ushort id = ArmorParts.IdAt(i);
            var info = ArmorParts.Info(id)!;
            Assert.Equal(id, ArmorParts.Id(info.Spot, info.Form, info.Stuff), "Kennung und Teil passen zusammen");
        }

        var slots = Enumerable.Repeat(ItemStack.Empty, ArmorParts.StandSlots).ToArray();
        var pad = Part(ArmorSpot.Helm, ArmorForm.Padding, ArmorStuff.Linen);
        var chain = Part(ArmorSpot.Helm, ArmorForm.Chain);
        var plate = Part(ArmorSpot.Helm, ArmorForm.Plate);
        Assert.Equal(ArmorFit.NotAPart, ArmorParts.CanPlace(slots, ItemIds.Flint), "kein Teil");
        Assert.Equal(ArmorFit.NeedsPadding, ArmorParts.CanPlace(slots, chain.Id), "Kette ohne Polster");
        Assert.Equal(ArmorFit.NeedsChain, ArmorParts.CanPlace(slots, plate.Id), "Platte ohne Kette");
        Put(slots, pad);
        Assert.Equal(ArmorFit.Occupied, ArmorParts.CanPlace(slots, pad.Id), "schon belegt");
        Assert.Equal(ArmorFit.NeedsChain, ArmorParts.CanPlace(slots, plate.Id), "Platte am Kopf braucht die Kette");
        Put(slots, chain);
        Assert.Equal(ArmorFit.Ok, ArmorParts.CanPlace(slots, plate.Id), "Platte auf Kette");
        Assert.True(ArmorParts.Covered(slots, SlotOf(pad)) && !ArmorParts.Covered(slots, SlotOf(chain)), "nur das Polster ist verdeckt");

        // Knie und Schultern: die Platte geht direkt aufs Polster, dann passt keine Kette mehr darunter
        Put(slots, Part(ArmorSpot.Knees, ArmorForm.Padding, ArmorStuff.Fur));
        Assert.Equal(ArmorFit.Ok, ArmorParts.CanPlace(slots, Part(ArmorSpot.Knees, ArmorForm.Plate).Id), "Kniekachel aufs Polster");
        Put(slots, Part(ArmorSpot.Knees, ArmorForm.Plate));
        Assert.Equal(ArmorFit.Covered, ArmorParts.CanPlace(slots, Part(ArmorSpot.Knees, ArmorForm.Chain).Id), "Kette unter der Platte");

        var before = (ItemStack[])slots.Clone();
        Assert.True(!ArmorParts.Split(slots, ArmorParts.Legacy(Metal.Iron, ArmorPiece.Helmet, 0)) && slots.SequenceEqual(before),
            "belegte Plätze: nichts zerlegt, nichts geändert");
        Assert.True(ArmorParts.Split(slots, ArmorParts.Legacy(Metal.Iron, ArmorPiece.Chest, 0)), "freie Plätze");
        Assert.Equal(12, ArmorParts.PartsOfZone(slots, ArmorPiece.Chest).Length, "vier Stellen zu je drei Schichten");
    }

    [Test]
    public static void ValuesFollowPartsAndBrokenOnesDoNotProtect()
    {
        foreach (var zone in new[] { ArmorPiece.Helmet, ArmorPiece.Chest, ArmorPiece.Legs })
        {
            var full = ArmorParts.Legacy(Metal.Iron, zone, 0);
            float share = Metals.PieceShare(zone);
            Near(share * Metals.SetProtection(Metal.Iron), ArmorParts.PieceProtection(full, zone), $"voller Satz {zone}");
            Near(ArmorParts.LoadOf(ArmorForm.Plate) / 3, ArmorParts.PieceLoad(full, zone), "Last: jede Zone ein Drittel, die Kette unter der Platte ist schon dabei");

            var broken = full.Select(p => p with { Data = ArmorParts.Info(p.Id)!.Durability }).ToArray();
            Near(0, ArmorParts.PieceProtection(broken, zone), "kaputt schützt nicht");
            Near(0, ArmorParts.PieceWarmth(broken, zone), "und wärmt nicht");
            Near(ArmorParts.PieceLoad(full, zone), ArmorParts.PieceLoad(broken, zone), "wiegt aber weiter");
        }
        ItemStack[] linen = [Part(ArmorSpot.Chest, ArmorForm.Padding, ArmorStuff.Linen)], fur = [Part(ArmorSpot.Chest, ArmorForm.Padding, ArmorStuff.Fur)];
        Assert.True(ArmorParts.PieceWarmth(fur, ArmorPiece.Chest) > ArmorParts.PieceWarmth(linen, ArmorPiece.Chest), "Fell wärmt mehr");
        Assert.True(ArmorParts.PieceProtection(fur, ArmorPiece.Chest) > ArmorParts.PieceProtection(linen, ArmorPiece.Chest), "und polstert besser");
    }

    [Test]
    public static void OldMetalArmorIsAFullSetWithItsWear()
    {
        int durability = Metals.ArmorDurability(Metal.Bronze);
        ushort legs = Metals.Armor(Metal.Bronze, ArmorPiece.Legs);
        var half = ArmorParts.Of(new ItemStack(legs, 1, durability / 2), null);
        Assert.Equal(9, half.Count, "drei Stellen zu je drei Schichten");
        foreach (var p in half)
        {
            var info = ArmorParts.Info(p.Id)!;
            Assert.True(info.Stuff == (info.Layer == ArmorLayer.Padding ? ArmorStuff.Linen : ArmorStuff.Bronze), "Leinen innen, sonst Bronze");
            Assert.True(System.Math.Abs(p.Data - info.Durability / 2) <= 1, $"halb abgenutzt ({p.Data}/{info.Durability})");
        }
        Assert.True(ArmorParts.Of(new ItemStack(legs, 1, durability), null).All(p => !ArmorParts.Broken(p)), "auch fast zerschlissen ist nichts kaputt");
        Assert.Equal(0, ArmorParts.Of(new ItemStack(Metals.Armor(Metal.Bronze, ArmorPiece.Boots), 1), null).Count, "Stiefel haben keine Teile");
        Assert.Equal(0, ArmorParts.Of(new ItemStack(ItemIds.HeadArmor, 1, 0, 7), new ArmorBook()).Count, "unbekannte Nummer");
    }

    [Test]
    public static void HitsWearTheOuterLayerMost()
    {
        var parts = ArmorParts.Legacy(Metal.Steel, ArmorPiece.Helmet, 0);
        var once = ArmorParts.Hit(parts, ArmorSpot.Helm);
        Assert.True(Wear(once, ArmorLayer.Outer) == 4 && Wear(once, ArmorLayer.Chain) == 2 && Wear(once, ArmorLayer.Padding) == 1, "außen 4, darunter 2, innen 1");
        Assert.True(ArmorParts.Hit(parts, ArmorSpot.Chest).SequenceEqual(parts), "eine Stelle ohne Teile");

        var almost = parts.Select(p => ArmorParts.Info(p.Id) is { Layer: ArmorLayer.Outer } i ? p with { Data = i.Durability - 1 } : p).ToArray();
        var broke = new List<ushort>();
        var after = ArmorParts.Hit(almost, ArmorSpot.Helm, broke);
        Assert.True(broke.Count == 1 && ArmorParts.Info(broke[0])!.Layer == ArmorLayer.Outer, "die Platte zerbricht");
        Assert.Equal(3, after.Length, "und bleibt im Stück");
        Assert.True(ArmorParts.PieceProtection(after, ArmorPiece.Helmet) < ArmorParts.PieceProtection(almost, ArmorPiece.Helmet), "schützt aber nicht mehr");
        var next = ArmorParts.Hit(after, ArmorSpot.Helm);
        Assert.True(Wear(next, ArmorLayer.Outer) == Wear(after, ArmorLayer.Outer) && Wear(next, ArmorLayer.Chain) == Wear(after, ArmorLayer.Chain) + 4
            && Wear(next, ArmorLayer.Padding) == Wear(after, ArmorLayer.Padding) + 2, "jetzt ist die Kette außen");
        Assert.True(ArmorParts.HitZone(0.1) == ArmorPiece.Helmet && ArmorParts.HitZone(0.5) == ArmorPiece.Chest && ArmorParts.HitZone(0.9) == ArmorPiece.Legs, "Zonen");
    }

    [Test]
    public static void VisorAndCrestNeedAHelmAndHoldItOnTheStand()
    {
        var slots = Enumerable.Repeat(ItemStack.Empty, ArmorParts.StandSlots).ToArray();
        var visor = Part(ArmorSpot.Visor, ArmorForm.Visor);
        var crest = Part(ArmorSpot.Crest, ArmorForm.Crest, ArmorStuff.Bone);
        int helm = ArmorParts.Slot(ArmorSpot.Helm, ArmorLayer.Outer);
        foreach (var extra in new[] { visor, crest })
            Assert.Equal(ArmorFit.NeedsHelm, ArmorParts.CanPlace(slots, extra.Id), "ohne Helm");
        Put(slots, Part(ArmorSpot.Helm, ArmorForm.Padding, ArmorStuff.Linen));
        Assert.Equal(ArmorFit.NeedsHelm, ArmorParts.CanPlace(slots, visor.Id), "die Haube ist noch kein Helm");

        Put(slots, Part(ArmorSpot.Helm, ArmorForm.Scale));
        foreach (var extra in new[] { visor, crest })
        {
            Assert.Equal(ArmorFit.Ok, ArmorParts.CanPlace(slots, extra.Id), "am Helm");
            var alone = (ItemStack[])slots.Clone();
            Put(alone, extra);
            Assert.True(ArmorParts.Covered(alone, helm), "der Helm sitzt darunter fest");
            Assert.True(!ArmorParts.Covered(alone, SlotOf(extra)), "das Teil selbst geht ab");
            Assert.Equal(ArmorFit.Occupied, ArmorParts.CanPlace(alone, extra.Id), "nur ein Feld");
            Assert.Equal(ArmorParts.SpotOfSlot(SlotOf(extra)), ArmorParts.Info(extra.Id)!.Spot, "Feld und Stelle");
        }
        Put(slots, visor);
        Put(slots, crest);
        var head = ArmorParts.PartsOfZone(slots, ArmorPiece.Helmet);
        Assert.True(head.Length == 4 && head.Contains(visor) && head.Contains(crest), "gehören zur Kopfrüstung");
        var empty = Enumerable.Repeat(ItemStack.Empty, ArmorParts.StandSlots).ToArray();
        Assert.True(ArmorParts.Split(empty, head) && empty.SequenceEqual(slots), "und kommen an ihren Platz zurück");
    }

    [Test]
    public static void PlateAndScaleNeedTheChainLamellarAndBrigandineDoNot()
    {
        for (int s = 0; s < ArmorParts.BodySpots; s++)
        {
            var spot = (ArmorSpot)s;
            foreach (var form in ArmorParts.OuterForms)
            {
                var slots = Enumerable.Repeat(ItemStack.Empty, ArmorParts.StandSlots).ToArray();
                var outer = Part(spot, form);
                var expected = form is ArmorForm.Plate or ArmorForm.Scale && spot is not (ArmorSpot.Shoulders or ArmorSpot.Knees) ? ArmorFit.NeedsChain : ArmorFit.NeedsPadding;
                Assert.Equal(expected, ArmorParts.CanPlace(slots, outer.Id), $"{ArmorParts.PartName(spot, form)} auf nichts");
                Put(slots, Part(spot, ArmorForm.Padding, ArmorStuff.Linen));
                Assert.Equal(expected == ArmorFit.NeedsChain ? ArmorFit.NeedsChain : ArmorFit.Ok, ArmorParts.CanPlace(slots, outer.Id),
                    $"{ArmorParts.PartName(spot, form)} aufs Polster");
                Put(slots, Part(spot, ArmorForm.Chain));
                Assert.Equal(ArmorFit.Ok, ArmorParts.CanPlace(slots, outer.Id), "mit Kette geht jede");
            }
        }
    }

    [Test]
    public static void RepairNeedsOnePieceOfMaterialPerHalfOfTheDurability()
    {
        var plate = Part(ArmorSpot.Chest, ArmorForm.Plate);
        int durability = ArmorParts.Info(plate.Id)!.Durability, half = (durability + 1) / 2;
        foreach (var (data, units) in new[] { (0, 0), (1, 1), (half, 1), (half + 1, 2), (durability, 2) })
        {
            var worn = plate with { Data = data };
            Assert.Equal(units, ArmorParts.RepairUnits(worn), $"Abnutzung {data}");
            Assert.Equal(0, ArmorParts.Repaired(worn, units).Data, "danach ganz");
        }
        Assert.Equal(durability - half, ArmorParts.Repaired(plate with { Data = durability }, 1).Data, "ein Stück: halb");

        ItemStack[] parts =
        [
            Part(ArmorSpot.Chest, ArmorForm.Padding, ArmorStuff.Linen) with { Data = 1 },
            Part(ArmorSpot.Chest, ArmorForm.Padding, ArmorStuff.Fur) with { Data = 1 },
            Part(ArmorSpot.Chest, ArmorForm.Chain) with { Data = 1 },
            Part(ArmorSpot.Chest, ArmorForm.Scale) with { Data = 1 },
            Part(ArmorSpot.Shins, ArmorForm.Lamellar) with { Data = 1 },
            Part(ArmorSpot.Knees, ArmorForm.Brigandine) with { Data = 1 },
            plate with { Data = durability },
            Part(ArmorSpot.Visor, ArmorForm.Visor) with { Data = 1 },
            Part(ArmorSpot.Crest, ArmorForm.Crest, ArmorStuff.Fur) with { Data = 9 }, // Zier flickt man nicht
            Part(ArmorSpot.Thighs, ArmorForm.Plate),                                  // heil
        ];
        var cost = ArmorParts.RepairCost(parts);
        var expected = new Dictionary<ushort, int>
        {
            [ItemIds.Linen] = 1, [ItemIds.Hide] = 1, [ArmorParts.ChainRings(Metal.Iron)] = 1, [ArmorParts.Platelets(Metal.Iron)] = 2,
            [Forging.Plate(Metal.Iron)] = 4, // auch die Brigantine
        };
        Assert.True(cost.Count == expected.Count && expected.All(e => cost.GetValueOrDefault(e.Key) == e.Value),
            "Material: " + string.Join(", ", cost.Select(c => $"{c.Value} × {ItemRegistry.Get(c.Key).Name}")));

        // im Herstellraster: Teil und Material, ohne Werkzeug; nur so viel, wie nötig ist
        var grid = Enumerable.Repeat(ItemStack.Empty, Recipes.GridSize).ToArray();
        grid[0] = plate with { Data = durability };
        grid[4] = new ItemStack(Forging.Plate(Metal.Iron), 5);
        var mend = Recipes.Match(grid, out _, out var take);
        Assert.True(mend is { } m && m.Output.Id == plate.Id && m.Output.Data == 0 && take[0] == 1 && take[4] == 2, "zwei Bleche machen die Platte ganz");
        grid[4] = new ItemStack(ItemIds.Linen, 1);
        Assert.True(Recipes.Match(grid) is null, "falsches Material flickt nicht");
        grid[0] = plate;
        grid[4] = new ItemStack(Forging.Plate(Metal.Iron), 1);
        Assert.True(Recipes.Match(grid) is null, "ein heiles Teil wird nicht geflickt");
    }

    [Test]
    public static void AHitOnTheFaceWearsTheVisorOrWithoutOneTheHelm()
    {
        ItemStack[] bare = ArmorParts.Legacy(Metal.Steel, ArmorPiece.Helmet, 0);
        Assert.True(ArmorParts.Hit(bare, ArmorSpot.Visor).SequenceEqual(ArmorParts.Hit(bare, ArmorSpot.Helm)), "ohne Visier trifft es den Helm");
        ItemStack[] masked = [.. bare, Part(ArmorSpot.Visor, ArmorForm.Visor), Part(ArmorSpot.Crest, ArmorForm.Crest, ArmorStuff.Linen)];
        var hit = ArmorParts.Hit(masked, ArmorSpot.Visor);
        Assert.True(hit.Take(3).SequenceEqual(bare) && hit[3].Data == 4 && hit[4].Data == 0, "mit Visier nur das Visier");
        for (double roll = 0; roll < 1; roll += 0.05)
            Assert.True(ArmorParts.HitSpot(ArmorPiece.Helmet, roll) != ArmorSpot.Crest, "die Zier wird nie getroffen");
    }

    // ---------------- Ständer in der Welt ----------------

    [Test]
    public static void VisorAndCrestOnEveryPathOfTheStand()
    {
        string dir = TempDir();
        try
        {
            using var server = new GameServer(Options(dir));
            server.Start();
            using var a = new Player(server, "Anna");
            var spot = a.FreeSpot();
            a.Hold(new ItemStack(BlockIds.ArmorStand, 1));
            a.PlaceStand(spot);
            ItemStack[] Stand() => server.ContainerSlotsForTest(spot);

            var pad = Part(ArmorSpot.Helm, ArmorForm.Padding, ArmorStuff.Linen);
            var coat = Part(ArmorSpot.Helm, ArmorForm.Brigandine); // hält ohne Kette
            var visor = Part(ArmorSpot.Visor, ArmorForm.Visor);
            var crest = Part(ArmorSpot.Crest, ArmorForm.Crest, ArmorStuff.Fur);
            void Refused(ItemStack part, string reason)
            {
                a.Hold(part);
                a.Client.UseBlock(spot);
                a.Expect(reason);
                Assert.True(a.Client.Inventory[0] == part, "bleibt in der Hand");
            }
            void Attached(ItemStack part)
            {
                a.Hold(part);
                a.Client.UseBlock(spot);
                a.Until(() => a.Client.Inventory[0].IsEmpty && Stand()[SlotOf(part)] == part, $"{ItemRegistry.Get(part.Id).Name} steckt");
            }

            Refused(visor, "Darunter fehlt: ein Helm.");
            Refused(crest, "Darunter fehlt: ein Helm.");
            Attached(pad);
            Attached(coat);
            Attached(visor);
            Attached(crest);
            Refused(visor, "Dort steckt schon: Visier aus Eisen.");
            Refused(Part(ArmorSpot.Helm, ArmorForm.Chain), "Erst abnehmen: Visier aus Eisen.");

            // der Helm unter Visier und Zier: weder mit Klick noch mit Umschalt, und die Antwort nennt, was darüber sitzt
            a.Open(spot);
            foreach (int button in new[] { 0, 1, 2 })
            {
                a.Client.ClickSlot(SlotArea.Container, SlotOf(coat), button);
                a.Expect("Erst abnehmen: Visier aus Eisen.");
            }
            Assert.True(a.Client.Cursor.IsEmpty && Stand()[SlotOf(coat)] == coat && a.Client.Inventory.CountOf(coat.Id) == 0, "Helm bleibt");
            a.Client.ClickSlot(SlotArea.Container, SlotOf(visor), 2);
            a.Until(() => a.Client.Inventory.CountOf(visor.Id) == 1 && Stand()[SlotOf(visor)].IsEmpty, "Visier geht");
            a.Client.ClickSlot(SlotArea.Container, SlotOf(coat), 0);
            a.Expect("Erst abnehmen: Helmzier aus Fell.");
            a.Client.ClickSlot(SlotArea.Container, SlotOf(crest), 0);
            a.Until(() => a.Client.Cursor == crest && Stand()[SlotOf(crest)].IsEmpty, "Zier am Mauszeiger");
            a.Client.ClickSlot(SlotArea.Container, SlotOf(crest), 0);
            a.Until(() => a.Client.Cursor.IsEmpty && Stand()[SlotOf(crest)] == crest, "Zier wieder dran");

            // tauschen: eine Platte braucht die Kette, auch wenn an der Stelle schon eine Brigantine ohne Kette sitzt
            a.Client.ClickSlot(SlotArea.Container, SlotOf(crest), 2);
            var plate = Part(ArmorSpot.Helm, ArmorForm.Plate);
            var lamellar = Part(ArmorSpot.Helm, ArmorForm.Lamellar);
            a.Set(5, plate);
            a.Set(6, lamellar);
            a.Client.ClickSlot(SlotArea.Inventory, 5, 0);
            a.Until(() => a.Client.Cursor == plate, "Helm am Mauszeiger");
            a.Client.ClickSlot(SlotArea.Container, SlotOf(plate), 0);
            a.Settle();
            Assert.True(a.Client.Cursor == plate && Stand()[SlotOf(coat)] == coat, "nicht getauscht");
            a.Client.ClickSlot(SlotArea.Inventory, 5, 0);
            a.Client.ClickSlot(SlotArea.Inventory, 6, 0);
            a.Until(() => a.Client.Cursor == lamellar, "Lamellenhelm am Mauszeiger");
            a.Client.ClickSlot(SlotArea.Container, SlotOf(lamellar), 0);
            a.Until(() => a.Client.Cursor == coat && Stand()[SlotOf(lamellar)] == lamellar, "Lamellen gegen Brigantine getauscht");
            a.Client.ClickSlot(SlotArea.Inventory, 6, 0);
            a.Until(() => a.Client.Cursor.IsEmpty, "alter Helm abgelegt");

            // verbinden nimmt Visier und Zier mit, zerlegen steckt sie zurück
            var crestAt = a.Client.Inventory.Snapshot().ToList().IndexOf(crest);
            var visorAt = a.Client.Inventory.Snapshot().ToList().IndexOf(visor);
            Assert.True(crestAt >= 0 && visorAt >= 0, "beide wieder im Inventar");
            a.Client.ClickSlot(SlotArea.Inventory, visorAt, 2);
            a.Client.ClickSlot(SlotArea.Inventory, crestAt, 2);
            a.Until(() => Stand()[SlotOf(visor)] == visor && Stand()[SlotOf(crest)] == crest, "mit Umschalt+Klick an ihren Platz");
            a.Set(3, new ItemStack(ItemIds.SewingKit, 1));
            a.Client.ContainerSetting(SettingKey.ArmorCombine, (int)ArmorPiece.Helmet);
            a.Until(() => a.Client.Cursor.Id == ItemIds.HeadArmor, "Kopfrüstung");
            var piece = a.Client.Cursor;
            ItemStack[] parts = [pad, lamellar, visor, crest];
            Assert.True(a.Client.Builds.Get(piece.Extra)!.SequenceEqual(parts), "Visier und Zier sind im Stück");
            Assert.True(Stand().All(s => s.IsEmpty), "Ständer leer");
            a.Client.ClickSlot(SlotArea.Container, ArmorParts.WholeSlot, 0);
            a.Until(() => a.Client.Cursor.IsEmpty && parts.All(p => Stand()[SlotOf(p)] == p), "zerlegt");

            // abbauen: alles fällt heraus
            a.Client.CloseInventory();
            a.ClearInventory();
            a.Client.RequestBreak(spot);
            a.Until(() => parts.All(p => a.Owns(server, p.Id) == 1), "Haube, Helm, Visier und Zier liegen da");
        }
        finally { Cleanup(dir); }
    }

    [Test]
    public static void WornPartsAreRepairedWithMaterialFromTheInventory()
    {
        string dir = TempDir();
        try
        {
            using var server = new GameServer(Options(dir));
            server.Start();
            using var a = new Player(server, "Anna");
            var spot = a.FreeSpot();
            a.Hold(new ItemStack(BlockIds.ArmorStand, 1));
            a.PlaceStand(spot);
            ItemStack[] Stand() => server.ContainerSlotsForTest(spot);

            var pad = Part(ArmorSpot.Helm, ArmorForm.Padding, ArmorStuff.Linen);
            var chain = Part(ArmorSpot.Helm, ArmorForm.Chain);
            var scale = Part(ArmorSpot.Helm, ArmorForm.Scale);
            var visor = Part(ArmorSpot.Visor, ArmorForm.Visor);
            var crest = Part(ArmorSpot.Crest, ArmorForm.Crest, ArmorStuff.Bone) with { Data = 50 };
            foreach (var p in new[] { pad, chain, scale, visor, crest }) server.PutInContainerForTest(spot, SlotOf(p), p);
            int Wear(ItemStack part) => Stand()[SlotOf(part)].Data;
            void Repair() => a.Client.ContainerSetting(SettingKey.ArmorRepair, 0);

            ushort rings = ArmorParts.ChainRings(Metal.Iron), platelets = ArmorParts.Platelets(Metal.Iron), sheet = Forging.Plate(Metal.Iron);
            string Name(ushort id) => ItemRegistry.Get(id).Name;
            var kit = new ItemStack(ItemIds.SewingKit, 1);
            a.Open(spot);

            Repair();
            a.Expect("nichts zu flicken"); // die Zier zählt nicht

            int padFull = ArmorParts.Info(pad.Id)!.Durability, scaleFull = ArmorParts.Info(scale.Id)!.Durability;
            foreach (var p in new[] { pad with { Data = padFull }, chain with { Data = 1 }, scale with { Data = scaleFull }, visor with { Data = 1 } })
                server.PutInContainerForTest(spot, SlotOf(p), p);
            Repair();
            a.Expect("brauchst du Nähzeug");

            a.Set(3, kit);
            Repair();
            a.Expect($"Zum Flicken fehlt: 2 × Leinen, 2 × {Name(platelets)}, 1 × {Name(rings)}, 1 × {Name(sheet)}.");
            Assert.True(a.Client.Inventory[3] == kit && Wear(pad) == padFull, "ohne Material nichts geflickt, Nähzeug heil");

            // zu wenig: geflickt, was geht, Zerbrochenes zuerst
            a.Set(1, new ItemStack(ItemIds.Linen, 1));
            a.Set(8, new ItemStack(platelets, 1));
            Repair();
            a.Expect($"Zum Flicken fehlt: 1 × Leinen, 1 × {Name(platelets)}, 1 × {Name(rings)}, 1 × {Name(sheet)}.");
            a.Until(() => a.Client.Inventory[1].IsEmpty && a.Client.Inventory[8].IsEmpty && a.Client.Inventory[3].Data == 1, "Material weg, Nähzeug einmal");
            Assert.True(Wear(pad) == padFull - (padFull + 1) / 2 && Wear(scale) == scaleFull - (scaleFull + 1) / 2, "je zur Hälfte");
            Assert.True(Wear(chain) == 1 && Wear(visor) == 1, "der Rest wartet");
            a.Until(() => a.Client.Container!.Slots[SlotOf(pad)].Data == Wear(pad), "das Fenster zeigt den neuen Stand");
            a.Until(() => a.Client.Displays.TryGetValue(spot, out var shown) && shown[SlotOf(pad)].Data == Wear(pad), "und der Ständer auch");

            a.Set(1, new ItemStack(ItemIds.Linen, 3));
            a.Set(2, new ItemStack(platelets, 1));
            a.Set(4, new ItemStack(rings, 1));
            a.Set(5, new ItemStack(sheet, 1));
            a.Set(3, kit with { Data = ItemRegistry.Get(ItemIds.SewingKit).Durability - 1 });
            Repair();
            a.Expect("Nähzeug ist zerbrochen.");
            a.Until(() => a.Client.Inventory[1].Count == 2 && a.Client.Inventory[2].IsEmpty && a.Client.Inventory[3].IsEmpty
                && a.Client.Inventory[4].IsEmpty && a.Client.Inventory[5].IsEmpty, "nur so viel genommen wie nötig");
            Assert.True(new[] { pad, chain, scale, visor }.All(p => Stand()[SlotOf(p)] == p), "alles wieder ganz");
            Assert.Equal(crest, Stand()[SlotOf(crest)], "die Zier bleibt, wie sie ist");

            // das Fellpolster flickt auch ein Pelz (gefettete Haut)
            var fur = Part(ArmorSpot.Helm, ArmorForm.Padding, ArmorStuff.Fur);
            server.PutInContainerForTest(spot, SlotOf(fur), fur with { Data = 1 });
            a.Set(3, kit);
            a.Set(1, new ItemStack(Selfcraft.Core.Content.Chemistry.ChemistryItems.Pelt, 1));
            Repair();
            a.Until(() => a.Client.Inventory[1].IsEmpty && Wear(fur) == 0, "der Pelz flickt das Fellpolster");
        }
        finally { Cleanup(dir); }
    }

    [Test]
    public static void StandsFromOlderWorldsLoadAndKeepVisorAndCrest()
    {
        // früher 25 Felder: 24 für Teile, dahinter das (immer leere) Feld zum Zerlegen, wo jetzt das Visier steckt
        var pad = Part(ArmorSpot.Helm, ArmorForm.Padding, ArmorStuff.Linen) with { Data = 4 };
        var plate = Part(ArmorSpot.Knees, ArmorForm.Plate) with { Data = 2 };
        var shins = Part(ArmorSpot.Shins, ArmorForm.Padding, ArmorStuff.Fur);
        var helm = Part(ArmorSpot.Helm, ArmorForm.Brigandine);
        var visor = Part(ArmorSpot.Visor, ArmorForm.Visor) with { Data = 3 };
        var crest = Part(ArmorSpot.Crest, ArmorForm.Crest, ArmorStuff.Linen);
        ItemStack[] old = [pad, plate, shins, helm];

        string dir = TempDir();
        try
        {
            BlockPos spot;
            using (var server = new GameServer(Options(dir)))
            {
                server.Start();
                using var a = new Player(server, "Anna");
                spot = a.FreeSpot();
                a.Hold(new ItemStack(BlockIds.ArmorStand, 1));
                a.PlaceStand(spot);
                foreach (var p in old) server.PutInContainerForTest(spot, SlotOf(p), p);
            }
            var storage = new WorldStorage(dir);
            var saved = storage.LoadContainers();
            var stand = saved.Single(c => c.Kind == (byte)ContainerKind.ArmorStand);
            stand.Slots = stand.Slots.Take(25).ToList();
            storage.SaveContainers(saved);

            using (var server = new GameServer(Options(dir)))
            {
                server.Start();
                using var a = new Player(server, "Anna");
                var slots = server.ContainerSlotsForTest(spot);
                Assert.Equal(ArmorParts.StandSlots, slots.Length, "auf die neue Größe gebracht");
                Assert.True(old.All(p => slots[SlotOf(p)] == p) && slots.Count(s => !s.IsEmpty) == old.Length, "alles am alten Platz");
                foreach (var p in new[] { visor, crest })
                {
                    a.Hold(p);
                    a.Client.UseBlock(spot);
                    a.Until(() => a.Client.Inventory[0].IsEmpty, "angesteckt");
                }
            }
            using (var server = new GameServer(Options(dir)))
            {
                server.Start();
                using var a = new Player(server, "Anna");
                var slots = server.ContainerSlotsForTest(spot);
                Assert.True(old.Append(visor).Append(crest).All(p => slots[SlotOf(p)] == p), "Visier und Zier überstehen das Speichern");
            }
        }
        finally { Cleanup(dir); }
    }

    [Test]
    public static void StandIsPlacedTwoHighFacingThePlayerAndBreaksAsOne()
    {
        string dir = TempDir();
        try
        {
            using var server = new GameServer(Options(dir));
            server.Start();
            using var a = new Player(server, "Anna");
            // ebener Boden: Am Hang verdeckt ein Nachbar den Block unter dem Ständer, und verdeckte Blöcke baut niemand ab
            var feet = a.Client.StartPosition.ToBlockPos();
            for (int dx = -4; dx <= 4; dx++)
            for (int dz = -4; dz <= 4; dz++)
            for (int dy = -1; dy <= 3; dy++) server.SetBlockForTest(feet.Offset(dx, dy, dz), dy < 0 ? BlockIds.Dirt : BlockIds.Air);
            a.Until(() => a.Client.World.GetBlock(feet.Offset(4, 3, 4)) == BlockIds.Air && a.Client.World.GetBlock(feet.Offset(4, -1, 4)) == BlockIds.Dirt, "ebener Boden");
            var spot = a.FreeSpot();
            var top = spot.Offset(0, 1, 0);

            // oben etwas im Weg: nichts wird gesetzt
            server.SetBlockForTest(top, BlockIds.Stone);
            a.Hold(new ItemStack(BlockIds.ArmorStand, 1));
            a.Client.RequestPlace(spot);
            a.Expect("zwei freie Blöcke");
            Assert.True(!ArmorStands.Is(a.Client.World.GetBlock(spot)) && a.Client.Inventory[0].Id == BlockIds.ArmorStand, "nicht gesetzt");
            server.SetBlockForTest(top, BlockIds.Air);

            // Blick nach Norden (0): die Vorderseite zeigt nach Süden zum Spieler
            a.PlaceStand(spot, yaw: 0);
            Assert.Equal(ArmorStands.Make(2, false), a.Client.World.GetBlock(spot), "unten");
            Assert.Equal(ArmorStands.Make(2, true), a.Client.World.GetBlock(top), "oben");
            a.Until(() => a.Client.Inventory[0].IsEmpty, "aus der Hand genommen"); // die Meldung zum Fach darf nach der zum Block kommen

            // oben abbauen: beide weg, ein Ständer und das Teil fallen
            var cap = Part(ArmorSpot.Helm, ArmorForm.Padding, ArmorStuff.Linen);
            server.PutInContainerForTest(spot, SlotOf(cap), cap);
            a.Client.RequestBreak(top);
            a.Until(() => a.Client.World.GetBlock(spot) == BlockIds.Air && a.Client.World.GetBlock(top) == BlockIds.Air, "beide Hälften weg");
            a.Until(() => a.Owns(server, BlockIds.ArmorStand) == 1 && a.Owns(server, cap.Id) == 1, "ein Ständer und die Haube");

            // Boden weg: wie eine Tür fällt er mit, unten abgebaut ebenso
            foreach (bool support in new[] { true, false })
            {
                a.ClearInventory();
                var at = a.FreeSpot();
                a.Hold(new ItemStack(BlockIds.ArmorStand, 1));
                a.PlaceStand(at, yaw: (float)(System.Math.PI / 2));
                Assert.Equal((Doors.FacingFromYaw(System.Math.PI / 2) + 2) & 3, ArmorStands.Facing(a.Client.World.GetBlock(at)), "zum Spieler gedreht");
                server.PutInContainerForTest(at, SlotOf(cap), cap);
                int stands = a.Owns(server, BlockIds.ArmorStand), caps = a.Owns(server, cap.Id);
                a.Client.RequestBreak(support ? at.Offset(0, -1, 0) : at);
                a.Until(() => a.Client.World.GetBlock(at) == BlockIds.Air && a.Client.World.GetBlock(at.Offset(0, 1, 0)) == BlockIds.Air,
                    support ? "ohne Boden fällt er" : "unten abgebaut");
                a.Until(() => a.Owns(server, BlockIds.ArmorStand) == stands + 1 && a.Owns(server, cap.Id) == caps + 1, "Ständer und Teil liegen da");
            }
        }
        finally { Cleanup(dir); }
    }

    [Test]
    public static void PartsAreAttachedInOrderByRightClickAndWindow()
    {
        string dir = TempDir();
        try
        {
            using var server = new GameServer(Options(dir));
            server.Start();
            using var a = new Player(server, "Anna");
            var spot = a.FreeSpot();
            var top = spot.Offset(0, 1, 0);
            a.Hold(new ItemStack(BlockIds.ArmorStand, 1));
            a.PlaceStand(spot);

            var pad = Part(ArmorSpot.Helm, ArmorForm.Padding, ArmorStuff.Linen);
            var chain = Part(ArmorSpot.Helm, ArmorForm.Chain);
            var plate = Part(ArmorSpot.Helm, ArmorForm.Plate);
            void Refused(ItemStack part, string reason)
            {
                a.Hold(part);
                a.Client.UseBlock(spot);
                a.Expect(reason);
                Assert.True(a.Client.Inventory[0] == part && a.Client.Container is null, "bleibt in der Hand, kein Fenster");
            }
            void Attached(ItemStack part, BlockPos click)
            {
                a.Hold(part);
                a.Client.UseBlock(click);
                a.Until(() => a.Client.Inventory[0].IsEmpty && server.ContainerSlotsForTest(spot)[SlotOf(part)] == part, $"{ItemRegistry.Get(part.Id).Name} steckt");
            }

            Refused(chain, "Darunter fehlt: Polsterhaube.");
            Refused(plate, "Darunter fehlt: Polsterhaube.");
            Attached(pad, top); // Rechtsklick oben wirkt unten
            Refused(plate, "Darunter fehlt: Kettenhaube.");
            Attached(chain, spot);
            Attached(plate, top);
            Refused(pad, "Dort steckt schon: Polsterhaube aus Leinen.");
            var kneePad = Part(ArmorSpot.Knees, ArmorForm.Padding, ArmorStuff.Fur);
            var kneePlate = Part(ArmorSpot.Knees, ArmorForm.Plate);
            Attached(kneePad, spot);
            Attached(kneePlate, spot);
            Refused(Part(ArmorSpot.Knees, ArmorForm.Chain), "Erst abnehmen: Kniekacheln aus Eisen.");
            a.Until(() => server.ShownForTest.TryGetValue(spot, out var shown) && shown.Count(s => !s.IsEmpty) == 5, "am Ständer zu sehen");

            a.Open(top);
            Assert.True(a.Client.Container!.Pos == spot && a.Client.Container.Slots.Length == ArmorParts.StandSlots, "Fenster des unteren Blocks");

            // verdeckt: weder mit Klick noch mit Umschalt herauszuziehen
            a.Client.ClickSlot(SlotArea.Container, SlotOf(pad), 2);
            a.Client.ClickSlot(SlotArea.Container, SlotOf(pad), 0);
            a.Settle();
            Assert.True(a.Client.Cursor.IsEmpty && server.ContainerSlotsForTest(spot)[SlotOf(pad)] == pad && a.Client.Inventory.CountOf(pad.Id) == 0, "Polster bleibt");
            a.Client.ClickSlot(SlotArea.Container, SlotOf(plate), 2);
            a.Until(() => a.Client.Inventory.CountOf(plate.Id) == 1 && server.ContainerSlotsForTest(spot)[SlotOf(plate)].IsEmpty, "Platte geht");

            // Umschalt+Klick im Inventar: an den eigenen Platz, sonst bleibt es liegen
            var arm = Part(ArmorSpot.UpperArms, ArmorForm.Padding, ArmorStuff.Linen);
            var cuff = Part(ArmorSpot.Forearms, ArmorForm.Chain);
            a.Set(5, arm);
            a.Set(6, cuff);
            a.Client.ClickSlot(SlotArea.Inventory, 5, 2);
            a.Until(() => a.Client.Inventory[5].IsEmpty && server.ContainerSlotsForTest(spot)[SlotOf(arm)] == arm, "Oberarmpolster an seinem Platz");
            a.Client.ClickSlot(SlotArea.Inventory, 6, 2);
            a.Expect("Darunter fehlt: Unterarmpolster.");
            Assert.True(a.Client.Inventory[6] == cuff && a.Client.Armor.All(s => s.IsEmpty), "Kettenstulpen bleiben im Inventar");
        }
        finally { Cleanup(dir); }
    }

    [Test]
    public static void WholePiecesAreSplitOntoTheStand()
    {
        string dir = TempDir();
        try
        {
            using var server = new GameServer(Options(dir));
            server.Start();
            using var a = new Player(server, "Anna");
            var spot = a.FreeSpot();
            a.Hold(new ItemStack(BlockIds.ArmorStand, 1));
            a.PlaceStand(spot);
            bool OnStand(ItemStack piece) => ArmorParts.Of(piece, null).All(p => server.ContainerSlotsForTest(spot)[SlotOf(p)] == p);

            var helmet = new ItemStack(Metals.Armor(Metal.Iron, ArmorPiece.Helmet), 1, 30);
            a.Hold(helmet);
            a.Client.UseBlock(spot.Offset(0, 1, 0));
            a.Until(() => a.Client.Inventory[0].IsEmpty && OnStand(helmet), "alter Helm zerlegt, mit seiner Abnutzung");

            a.Hold(helmet);
            a.Client.UseBlock(spot);
            a.Expect("Plätze am Ständer frei");
            Assert.True(a.Client.Inventory[0] == helmet, "zweiter Helm bleibt in der Hand");

            var legs = new ItemStack(Metals.Armor(Metal.Copper, ArmorPiece.Legs), 1);
            var chest = new ItemStack(Metals.Armor(Metal.Steel, ArmorPiece.Chest), 1);
            a.ClearInventory();
            a.Set(5, legs);
            a.Set(6, chest);
            a.Set(7, helmet);
            a.Open(spot);
            a.Client.ClickSlot(SlotArea.Inventory, 5, 0);
            a.Until(() => a.Client.Cursor == legs, "Beinschutz am Mauszeiger");
            a.Client.ClickSlot(SlotArea.Container, ArmorParts.WholeSlot, 0);
            a.Until(() => a.Client.Cursor.IsEmpty && OnStand(legs), "im Feld „Zerlegen“");
            a.Client.ClickSlot(SlotArea.Inventory, 6, 2);
            a.Until(() => a.Client.Inventory[6].IsEmpty && OnStand(chest), "mit Umschalt+Klick");
            a.Client.ClickSlot(SlotArea.Inventory, 7, 2);
            a.Expect("Plätze am Ständer frei");
            Assert.True(a.Client.Inventory[7] == helmet && a.Client.Armor.All(s => s.IsEmpty), "belegt: bleibt liegen");
            Assert.True(server.ContainerSlotsForTest(spot)[ArmorParts.WholeSlot].IsEmpty, "im Feld „Zerlegen“ bleibt nie etwas");
        }
        finally { Cleanup(dir); }
    }

    [Test]
    public static void CombinedPieceIsWornHitAndSplitAgainAndOthersSeeIt()
    {
        string dir = TempDir();
        try
        {
            using var server = new GameServer(Options(dir));
            server.Start();
            using var a = new Player(server, "Anna");
            using var b = new Player(server, "Bernd");
            var spot = a.FreeSpot();
            a.Hold(new ItemStack(BlockIds.ArmorStand, 1));
            a.PlaceStand(spot);

            ItemStack[] helm = [Part(ArmorSpot.Helm, ArmorForm.Padding, ArmorStuff.Fur), Part(ArmorSpot.Helm, ArmorForm.Chain, ArmorStuff.Steel),
                Part(ArmorSpot.Helm, ArmorForm.Plate, ArmorStuff.Steel)];
            var wams = Part(ArmorSpot.Chest, ArmorForm.Padding, ArmorStuff.Linen);
            foreach (var p in helm.Append(wams)) server.PutInContainerForTest(spot, SlotOf(p), p);
            a.Open(spot);

            a.Client.ContainerSetting(SettingKey.ArmorCombine, (int)ArmorPiece.Helmet);
            a.Expect("Nähzeug");
            a.Set(3, new ItemStack(ItemIds.SewingKit, 1));
            a.Client.ContainerSetting(SettingKey.ArmorCombine, (int)ArmorPiece.Legs);
            a.Expect("steckt nichts");
            Assert.True(a.Client.Cursor.IsEmpty && a.Client.Inventory[3].Data == 0, "nichts verbunden, Nähzeug heil");

            a.Client.ContainerSetting(SettingKey.ArmorCombine, (int)ArmorPiece.Helmet);
            a.Until(() => a.Client.Cursor.Id == ItemIds.HeadArmor && a.Client.Cursor.Extra != 0, "Kopfrüstung am Mauszeiger");
            var piece = a.Client.Cursor;
            var left = server.ContainerSlotsForTest(spot);
            Assert.True(helm.All(p => left[SlotOf(p)].IsEmpty) && left[SlotOf(wams)] == wams, "nur die Kopfteile sind weg");
            Assert.Equal(1, a.Client.Inventory[3].Data, "Nähzeug einmal abgenutzt");
            Assert.True(a.Client.Builds.Get(piece.Extra)!.SequenceEqual(helm), "Teile im Stück");
            b.Until(() => b.Client.Builds.Get(piece.Extra) is { Length: 3 }, "Bernd kennt das Stück");

            a.Client.ClickSlot(SlotArea.Armor, (int)ArmorPiece.Helmet, 0);
            a.Until(() => a.Client.Armor[0] == piece && a.Client.Cursor.IsEmpty, "aufgesetzt");
            b.Until(() => b.Worn is { } w && w.Worn[0] == ItemIds.HeadArmor && w.Builds[0] == piece.Extra, "Bernd sieht es an Anna");
            Assert.True(ArmorRules.Protection(a.Client.Armor, a.Client.Builds) > 0 && ArmorRules.Warmth(a.Client.Armor, a.Client.Builds) > 0, "schützt und wärmt");

            a.HitUntil(server, () => a.Client.Builds.Get(piece.Extra)!.Any(p => p.Data > 0), "der Kopf wird getroffen");
            a.Settle();
            var worn = a.Client.Builds.Get(piece.Extra)!;
            int k = Wear(worn, ArmorLayer.Padding);
            Assert.True(k > 0 && Wear(worn, ArmorLayer.Chain) == 2 * k && Wear(worn, ArmorLayer.Outer) == 4 * k, "außen am meisten");
            b.Until(() => b.Client.Builds.Get(piece.Extra)!.SequenceEqual(worn), "Bernd kennt die Abnutzung");

            a.Client.ClickSlot(SlotArea.Armor, (int)ArmorPiece.Helmet, 0);
            a.Until(() => a.Client.Cursor == piece && a.Client.Armor[0].IsEmpty, "abgesetzt");
            b.Until(() => b.Worn is { } w && w.Worn[0] == 0 && w.Builds[0] == 0, "Bernd sieht nichts mehr");
            a.Client.ClickSlot(SlotArea.Container, ArmorParts.WholeSlot, 0);
            a.Until(() => a.Client.Cursor.IsEmpty && worn.All(p => server.ContainerSlotsForTest(spot)[SlotOf(p)] == p), "zerlegt, mit Abnutzung");

            // Mauszeiger belegt: das Stück kommt ins Inventar; das Nähzeug geht dabei kaputt
            a.Set(3, new ItemStack(ItemIds.SewingKit, 1, ItemRegistry.Get(ItemIds.SewingKit).Durability - 1));
            a.Set(4, new ItemStack(ItemIds.Flint, 2));
            a.Client.ClickSlot(SlotArea.Inventory, 4, 0);
            a.Until(() => a.Client.Cursor.Id == ItemIds.Flint, "Feuerstein am Mauszeiger");
            a.Client.ContainerSetting(SettingKey.ArmorCombine, (int)ArmorPiece.Helmet);
            a.Until(() => a.Client.Inventory.CountOf(ItemIds.HeadArmor) == 1 && a.Client.Inventory.CountOf(ItemIds.SewingKit) == 0, "im Inventar, Nähzeug weg");
            Assert.Equal(ItemIds.Flint, a.Client.Cursor.Id, "Mauszeiger unverändert");
            a.Client.CloseInventory();

            // eine frühere Metallrüstung wird beim ersten Treffer zu einem Stück aus Teilen
            server.SetArmorForTest("Anna", 0, Metals.Armor(Metal.Iron, ArmorPiece.Helmet));
            a.Until(() => a.Client.Armor[0].Id == Metals.Armor(Metal.Iron, ArmorPiece.Helmet), "alter Helm auf");
            a.HitUntil(server, () => a.Client.Armor[0].Id == ItemIds.HeadArmor, "umgewandelt");
            a.Until(() => a.Client.Builds.Get(a.Client.Armor[0].Extra) is { Length: 3 } parts && parts.All(p => p.Data > 0), "mit dem Schaden");
            b.Until(() => b.Worn is { } w && w.Builds[0] == a.Client.Armor[0].Extra && b.Client.Builds.Get(w.Builds[0]) is { Length: 3 }, "auch bei Bernd");
        }
        finally { Cleanup(dir); }
    }

    [Test]
    public static void PiecesKeepTheirPartsInChestStorageDeathDropAndRestart()
    {
        string dir = TempDir();
        try
        {
            ItemStack head, body, fur, legs, spare;
            ItemStack[] headParts, bodyParts, furParts, legParts, spareParts;
            var onStand = Part(ArmorSpot.Thighs, ArmorForm.Padding, ArmorStuff.Fur) with { Data = 7 };
            BlockPos stand, chest, board;
            using (var server = new GameServer(Options(dir)))
            {
                server.Start();
                var a = new Player(server, "Anna");
                stand = a.FreeSpot();
                a.Hold(new ItemStack(BlockIds.ArmorStand, 1));
                a.PlaceStand(stand);
                var feet = a.Client.StartPosition.ToBlockPos();
                board = feet.Offset(0, 3, 2);
                chest = board.Offset(1, 0, 0);
                server.SetBlockForTest(board, BlockIds.Terminal1);
                server.SetBlockForTest(chest, BlockIds.Chest);
                a.Until(() => a.Client.World.GetBlock(chest) == BlockIds.Chest, "Lager gebaut");

                (head, headParts) = a.Build(server, stand, ArmorPiece.Helmet, Part(ArmorSpot.Helm, ArmorForm.Padding, ArmorStuff.Linen) with { Data = 3 });
                (body, bodyParts) = a.Build(server, stand, ArmorPiece.Chest, Part(ArmorSpot.Chest, ArmorForm.Padding, ArmorStuff.Linen) with { Data = 5 });
                (fur, furParts) = a.Build(server, stand, ArmorPiece.Chest, Part(ArmorSpot.Chest, ArmorForm.Padding, ArmorStuff.Fur));
                (legs, legParts) = a.Build(server, stand, ArmorPiece.Legs, Part(ArmorSpot.Shins, ArmorForm.Padding, ArmorStuff.Linen));
                (spare, spareParts) = a.Build(server, stand, ArmorPiece.Legs, Part(ArmorSpot.Shins, ArmorForm.Padding, ArmorStuff.Fur));
                Assert.Equal(5, new[] { head, body, fur, legs, spare }.Select(p => p.Extra).Distinct().Count(), "jedes Stück hat seine Nummer");
                server.PutInContainerForTest(stand, SlotOf(onStand), onStand);

                // Truhe und Lagerbrett: zwei Körperrüstungen sind zwei Sorten
                a.ClearInventory();
                a.Set(5, body);
                a.Set(6, fur);
                a.Open(chest);
                a.Client.ClickSlot(SlotArea.Inventory, 5, 2);
                a.Client.ClickSlot(SlotArea.Inventory, 6, 2);
                a.Until(() => a.Client.Container!.Slots.Contains(body) && a.Client.Container.Slots.Contains(fur), "in der Truhe");
                a.Client.CloseInventory();
                a.Client.UseBlock(board);
                a.Until(() => a.Client.Terminal is { } t && t.Entries.Count(e => e.ItemId == ItemIds.BodyArmor) == 2, "Lagerbrett zeigt beide");
                a.Client.TerminalClick(ItemIds.BodyArmor, 0, 0, fur.Extra);
                a.Until(() => a.Client.Cursor == fur, "die mit Fell herausgenommen");
                a.Client.TerminalClick(0, 0, 0);
                a.Until(() => a.Client.Cursor.IsEmpty && a.Client.Terminal!.Entries.Any(e => e.ItemId == ItemIds.BodyArmor && e.Extra == fur.Extra), "und zurück");
                a.Client.CloseInventory();

                // Tod: angezogen und im Inventar fällt alles, aufgehoben ist es dasselbe
                server.SetSlotForTest("Anna", 0, head);
                a.Set(1, legs);
                a.Client.ClickSlot(SlotArea.Inventory, 0, 2);
                a.Until(() => a.Client.Armor[0] == head, "aufgesetzt");
                a.Client.SendChat("/schaden 1000");
                a.Until(() => a.Client.IsDead && a.Client.Armor[0].IsEmpty && a.Client.Inventory.CountOf(ItemIds.LegArmor) == 0, "gestorben, alles gefallen");
                a.Client.Respawn();
                a.Until(() => !a.Client.IsDead && a.Client.Inventory.Snapshot().Contains(head) && a.Client.Inventory.Snapshot().Contains(legs), "wieder aufgehoben");

                // Vor dem Neustart: Helm auf, ein Stück im Inventar, eines lose in der Welt
                a.Client.ClickSlot(SlotArea.Inventory, Array.IndexOf(a.Client.Inventory.Snapshot(), head), 2);
                a.Until(() => a.Client.Armor[0] == head, "Helm wieder auf");
                server.DropItemForTest(a.Client.StartPosition + new Vec3d(8, 3, 0), spare);

                // Verlassen schreibt auch die Stücke, nicht erst das nächste Speichern
                a.Dispose();
                var storage = new WorldStorage(dir);
                Assert.Eventually(() => storage.LoadArmorBook().Any(x => x.Handle == head.Extra), () => Thread.Sleep(20), "armor.json beim Verlassen");
            }

            using (var server = new GameServer(Options(dir)))
            {
                server.Start();
                using var a = new Player(server, "Anna");
                a.Until(() => a.Client.Armor[0] == head && a.Client.Inventory.Snapshot().Contains(legs), "Helm auf, Beine im Inventar");
                Assert.True(a.Client.Builds.Get(head.Extra)!.SequenceEqual(headParts) && a.Client.Builds.Get(legs.Extra)!.SequenceEqual(legParts), "mit Teilen und Abnutzung");

                using var b = new Player(server, "Bernd");
                b.Until(() => b.Worn is { } w && w.Builds[0] == head.Extra, "Bernd sieht Annas Helm");
                Assert.True(b.Client.Builds.Get(head.Extra)!.SequenceEqual(headParts), "samt Teilen");

                Assert.Equal(onStand, server.ContainerSlotsForTest(stand)[SlotOf(onStand)], "Teil am Ständer");
                a.Open(chest);
                Assert.True(a.Client.Container!.Slots.Contains(body) && a.Client.Container.Slots.Contains(fur), "Truhe");
                Assert.True(a.Client.Builds.Get(body.Extra)!.SequenceEqual(bodyParts) && a.Client.Builds.Get(fur.Extra)!.SequenceEqual(furParts), "Teile in der Truhe");
                a.Client.CloseInventory();

                Assert.Equal(1, server.LooseItemCount(ItemIds.LegArmor), "loses Stück ist noch da");
                a.Until(() =>
                {
                    // er kann noch fallen: ihm nachgehen
                    if (server.LooseItemPositions(ItemIds.LegArmor) is [var at]) a.Client.SendMove(at, 0, 0);
                    return a.Client.Inventory.Snapshot().Contains(spare);
                }, "aufgehoben, dieselbe Nummer");
                Assert.True(a.Client.Builds.Get(spare.Extra)!.SequenceEqual(spareParts), "Teile");

                a.Client.SendMove(a.Client.StartPosition, 0, 0);
                var (next, _) = a.Build(server, stand, ArmorPiece.Helmet, Part(ArmorSpot.Helm, ArmorForm.Padding, ArmorStuff.Fur));
                Assert.True(next.Extra > new[] { head, body, fur, legs, spare }.Max(p => p.Extra), "keine Nummer doppelt");
            }
        }
        finally { Cleanup(dir); }
    }

    // ---------------- Hilfen ----------------

    /// <summary>Ein angemeldeter Spieler samt dem, was er an Antworten und Meldungen bekommen hat.</summary>
    private sealed class Player : IDisposable
    {
        private readonly GameServer _server;
        private readonly string _name;
        private readonly List<string> _replies = new();

        public Player(GameServer server, string name)
        {
            _server = server;
            _name = name;
            Client = GameClient.Connect("127.0.0.1", server.Port, name, TimeSpan.FromSeconds(10));
            var feet = Client.StartPosition.ToBlockPos();
            Until(() => Client.World.HasChunk(feet.Chunk), "Chunk");
        }

        public GameClient Client { get; }

        /// <summary>Was der Server zuletzt über die Kleidung des anderen gemeldet hat.</summary>
        public ClientEvent.PlayerWorn? Worn { get; private set; }

        public void Pump() => Client.Poll(e =>
        {
            if (e is ClientEvent.Chat { Kind: ChatKind.Reply } chat) _replies.Add(chat.Text);
            if (e is ClientEvent.PlayerWorn worn) Worn = worn;
        });

        public void Until(Func<bool> condition, string message) => Assert.Eventually(condition, Pump, $"{_name}: {message}");

        /// <summary>Auf eine Antwort mit diesem Text warten; frühere sind danach vergessen.</summary>
        public void Expect(string text)
        {
            Until(() => _replies.Any(r => r.Contains(text)), $"Antwort „{text}“, erhalten: {string.Join(" | ", _replies)}");
            _replies.Clear();
        }

        /// <summary>Kurz warten, damit auch ausbliebene Wirkungen Zeit gehabt hätten.</summary>
        public void Settle()
        {
            Thread.Sleep(200);
            Pump();
        }

        public void Set(int slot, ItemStack stack)
        {
            _server.SetSlotForTest(_name, slot, stack);
            Until(() => Assert.Placed(Client.Inventory[slot], stack), "Feld gesetzt");
        }

        public void Hold(ItemStack stack)
        {
            Client.SelectSlot(0);
            Set(0, stack);
        }

        public void ClearInventory()
        {
            _server.ClearInventoryForTest(_name);
            Until(() => Client.Inventory.Snapshot().All(s => s.IsEmpty), "Inventar leer");
        }

        /// <summary>Ein Platz auf festem Grund mit Luft darüber.</summary>
        public BlockPos FreeSpot()
        {
            var feet = Client.StartPosition.ToBlockPos();
            return FreeSpots(Client.World, feet).First(p => Client.World.GetBlock(p.Offset(0, 1, 0)) == BlockIds.Air);
        }

        public void PlaceStand(BlockPos at, float yaw = 0)
        {
            Client.SendMove(Client.StartPosition, yaw, 0);
            Client.RequestPlace(at);
            Until(() => Client.World.GetBlock(at.Offset(0, 1, 0)) is var top && ArmorStands.Is(Client.World.GetBlock(at)) && ArmorStands.Is(top) && ArmorStands.IsUpper(top), "Ständer steht");
        }

        /// <summary>Mit leerer Hand öffnen (dafür bleibt das letzte Feld der Schnellleiste frei).</summary>
        public void Open(BlockPos pos)
        {
            Client.SelectSlot(Inventory.HotbarSize - 1);
            Until(() => Client.Inventory.SelectedStack.IsEmpty, "leere Hand");
            Client.UseBlock(pos);
            var content = ArmorStands.Is(Client.World.GetBlock(pos)) && ArmorStands.IsUpper(Client.World.GetBlock(pos)) ? pos.Offset(0, -1, 0) : pos;
            Until(() => Client.Container?.Pos == content, "Fenster offen");
        }

        /// <summary>Teile an den Ständer stecken, mit neuem Nähzeug verbinden; das Stück und seine Teile.</summary>
        public (ItemStack Piece, ItemStack[] Parts) Build(GameServer server, BlockPos stand, ArmorPiece zone, params ItemStack[] parts)
        {
            ClearInventory();
            Set(1, new ItemStack(ItemIds.SewingKit, 1));
            foreach (var p in parts) server.PutInContainerForTest(stand, SlotOf(p), p);
            Open(stand);
            Client.ContainerSetting(SettingKey.ArmorCombine, (int)zone);
            Until(() => Client.Cursor.Id == ArmorParts.AssembledId(zone), "verbunden");
            var piece = Client.Cursor;
            Client.CloseInventory();
            Until(() => Client.Cursor.IsEmpty && Client.Container is null, "Fenster zu");
            return (piece, parts);
        }

        /// <summary>Wie viele davon er trägt oder lose herumliegen.</summary>
        public int Owns(GameServer server, ushort id) => server.LooseItemCount(id) + Client.Inventory.CountOf(id);

        /// <summary>Leichte Bisse, bis es so weit ist (welche Stelle sie treffen, ist Zufall).</summary>
        public void HitUntil(GameServer server, Func<bool> done, string message)
        {
            int hits = 0;
            Until(() =>
            {
                if (done()) return true;
                if (hits++ < 100) server.AttackPlayerForTest(_name, 0.01f, Client.StartPosition + new Vec3d(1, 0, 0));
                return false;
            }, message);
        }

        public void Dispose() => Client.Dispose();
    }

    private static ItemStack Part(ArmorSpot spot, ArmorForm form, ArmorStuff stuff = ArmorStuff.Iron) => new(ArmorParts.Id(spot, form, stuff), 1);

    private static int SlotOf(ItemStack part) => ArmorParts.Info(part.Id) is { } i ? ArmorParts.Slot(i.Spot, i.Layer) : -1;

    private static void Put(ItemStack[] slots, ItemStack part) => slots[SlotOf(part)] = part;

    private static int Wear(IReadOnlyList<ItemStack> parts, ArmorLayer layer) => parts.Single(p => ArmorParts.Info(p.Id)!.Layer == layer).Data;

    private static void Near(float expected, float actual, string what) =>
        Assert.True(System.Math.Abs(expected - actual) < 1e-4f, $"{what}: erwartet {expected}, erhalten {actual}");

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
                ushort here = world.GetBlock(p);
                bool free = here == BlockIds.Air || here is BlockIds.Shrub or BlockIds.LooseSticks || Selfcraft.Core.Meshing.ChunkMesher.IsGrassLike(BlockRegistry.Get(here));
                if (free && BlockRegistry.IsOpaque(world.GetBlock(p.Offset(0, -1, 0))))
                {
                    yield return p;
                    break;
                }
            }
        }
    }
}
