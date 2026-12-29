using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Pilzzucht (<see cref="ShroomFarm"/>): Brut im Steintopf, Strohbeet, Pilzkasten und Stamm mit Kerben.</summary>
public static class ShroomFarmTests
{
    private static readonly Mushroom Porcino = Mushrooms.Of(StuffItems.Porcino)!, Agaric = Mushrooms.Of(StuffItems.FlyAgaric)!,
        WineCap = Kind("wine_cap"), Field = Kind("field_mushroom"), Shiitake = Kind("shiitake"), Bell = Kind("funeral_bell");

    /// <summary>Die Art zu ihrem Schlüssel; wie sie heißt, ist je Welt verschieden.</summary>
    internal static Mushroom Kind(string key) => Mushrooms.All.Single(m => m.Key == key);

    private static ItemStack S(ushort id, int count = 1, int data = 0) => new(id, count, data);

    private static ItemStack Mixed(params ItemStack[] parts)
    {
        var crock = S(ItemIds.Crock);
        foreach (var part in parts) crock = SpawnItems.Fill(crock, part, out _) ?? throw new InvalidOperationException($"{ItemRegistry.Get(part.Id).Name} passt nicht hinein");
        return crock;
    }

    /// <summary>Was in Kasten, Beet und Stamm zu sehen ist, liegt auch zusammen mit dem Block in keinem Zustand Fläche auf Fläche (<see cref="FlickerTests"/>).</summary>
    [Test]
    public static void NothingFlickersInBedBoxAndLog()
    {
        var bad = new List<string>();
        void Check(string what, ushort block, params ItemStack[] shown)
        {
            var m = new MeshData();
            var labels = new List<string>();
            foreach (var (name, boxes) in new[] { ("Block", Models.Block(block) ?? []), ("darin", Models.Shown(block, shown)) })
            {
                int before = m.VertexCount / 4;
                Models.Emit(m, boxes, 0, 0, 0, 1, 0);
                labels.AddRange(Enumerable.Repeat(name, m.VertexCount / 4 - before));
            }
            var pairs = FlickerTests.Pairs(m, labels).ToList();
            if (pairs.Count > 0) bad.Add($"{what}: {pairs.Count} × {pairs[0]}");
        }
        for (int web = 0; web < ShroomBeds.Webs; web++)
        {
            var look = ShroomBeds.Look(web, true);
            Check($"Kasten {web}", BlockIds.ShroomBox, S(ItemIds.Compost, ShroomFarm.CompostPerBox), S(ItemIds.Manure, ShroomFarm.ManurePerBox), SpawnItems.Of(Field), S(BlockIds.Dirt), look);
            Check($"Kasten ohne Erde {web}", BlockIds.ShroomBox, S(ItemIds.Compost, ShroomFarm.CompostPerBox), S(ItemIds.Manure, ShroomFarm.ManurePerBox), SpawnItems.Of(Field), ItemStack.Empty, look);
            Check($"Beet {web}", ShroomBeds.Bed(ShroomFarm.GrassPerBed, web, true), S(ItemIds.DryGrass, ShroomFarm.GrassPerBed), SpawnItems.Of(WineCap), look);
            for (int axis = 0; axis < 2; axis++)
                Check($"Stamm {axis} {web}", (ushort)(BlockIds.NotchedLog0 + axis), SpawnItems.Of(Shiitake), S(ItemIds.Beeswax), look);
        }
        Assert.True(bad.Count == 0, string.Join("; ", bad));
    }

    /// <summary>
    /// Jede Art steht auf Beet und Kasten aufrecht auf ihrem Platz: Sie ragt nicht über den Block hinaus und nicht in die nächste, gleich wie viele es sind und wohin sie gewürfelt werden.
    /// </summary>
    [Test]
    public static void FruitsKeepToTheirPlaceAndGrowUpright()
    {
        var bad = new List<string>();
        foreach (var (host, high) in new[] { (MyceliumHost.StrawBed, (float)(ShroomBeds.BedStages * ShroomBeds.BedStep)), (MyceliumHost.Box, 7.4f) })
        foreach (var kind in Mushrooms.All.Where(k => ShroomFarm.Fits(k, host)))
        {
            var rhythm = ShroomFarm.RhythmOf(host);
            for (int roll = 0; roll < 30; roll++)
            {
                int[] taken = [.. Enumerable.Range(0, ShroomBeds.Spots.Length).OrderBy(i => Selfcraft.Core.Gen.Hashing.Unit(roll, i, 0, 0)).Take(rhythm.Least + roll % (rhythm.Most - rhythm.Least + 1))];
                var wide = new float[ShroomBeds.Spots.Length];
                foreach (int spot in taken)
                {
                    var m = new MeshData();
                    Models.Emit(m, Models.FarmFruit(kind, spot, taken, high), 0, 0, 0, 1, 0);
                    var at = ShroomBeds.Spots[spot];
                    var corners = Enumerable.Range(0, m.VertexCount).Select(i => (X: m.Positions[i * 3] * 16, Y: m.Positions[i * 3 + 1] * 16, Z: m.Positions[i * 3 + 2] * 16, Cap: (int)m.Layers[i] == ShroomParts.Cap(kind))).ToList();
                    wide[spot] = corners.Max(c => MathF.Sqrt((c.X - at.X) * (c.X - at.X) + (c.Z - at.Z) * (c.Z - at.Z)));
                    string where = $"{kind.Key}, {host}, Platz {spot} von {string.Join(" ", taken)}";
                    if (corners.Any(c => c.X is < 0 or > 16 || c.Z is < 0 or > 16 || c.Y > 16)) bad.Add($"{where}: über den Block hinaus");
                    if (corners.Min(c => c.Y) < high - 1.2f || corners.Max(c => c.Y) < high + 1.5f) bad.Add($"{where}: {corners.Min(c => c.Y):0.0} bis {corners.Max(c => c.Y):0.0} über {high}");
                    if (corners.Where(c => c.Cap).Average(c => c.Y) <= corners.Where(c => !c.Cap).DefaultIfEmpty((X: 0f, Y: float.MinValue, Z: 0f, Cap: false)).Average(c => c.Y)) bad.Add($"{where}: der Hut ist nicht oben");
                }
                foreach (int a in taken)
                    foreach (int b in taken.Where(b => b > a))
                    {
                        var (p, q) = (ShroomBeds.Spots[a], ShroomBeds.Spots[b]);
                        float apart = MathF.Sqrt((p.X - q.X) * (p.X - q.X) + (p.Z - q.Z) * (p.Z - q.Z));
                        if (wide[a] + wide[b] > apart + 0.05f) bad.Add($"{kind.Key}, {host}: Plätze {a} und {b} überschneiden sich um {wide[a] + wide[b] - apart:0.0}");
                    }
            }
        }
        Assert.True(bad.Count == 0, $"{bad.Count}: {string.Join("; ", bad.Take(8))}");
    }

    // ---------------- Lexikon ----------------

    /// <summary>Die Seite nennt jede Art mit ihrem Boden, führt von allen Gegenständen der Zucht zu sich und ist mit dem verlinkt, was man dafür braucht.</summary>
    [Test]
    public static void TheLexiconSaysWhereEveryKindGrows()
    {
        using var here = ShroomLore.Enter(ShroomLoreTests.AsInTable);
        var page = Lexicon.Pages.Single(p => p.Id == "guide:pilzzucht");
        var rows = page.Parts.SelectMany(p => p.Lines).ToList();
        foreach (var kind in Mushrooms.All)
        {
            Assert.True(kind.Diet != ShroomDiet.None, $"{kind.Key}: jede Art lässt sich züchten");
            Assert.True(ShroomFarm.Where(kind).StartsWith("wächst nur ") && rows.Contains($"{kind.Name}|{ShroomFarm.Where(kind)["wächst nur ".Length..]}"), $"{kind.Key}: steht mit ihrem Boden in der Tabelle");
        }
        foreach (string word in new[] { "gift", "tödlich", "Rausch", "berauscht", "essbar" })
            Assert.True(!rows.Any(r => !r.Contains('|') && r.Contains(word, StringComparison.OrdinalIgnoreCase)), $"„{word}“ steht nicht auf der Seite");
        foreach (var part in page.Parts.Where(p => p.Kind == PartKind.See))
            foreach (string id in part.Lines) Assert.True(Lexicon.Pages.Any(p => p.Id == id), $"{id}: die Seite gibt es");
    }

    // ---------------- Brut ----------------

    [Test]
    public static void SpawnAndItsCrockAreItemsWithABodyAndAName()
    {
        foreach (ushort id in SpawnItems.Ids)
        {
            Assert.True(SpawnItems.Is(id) && id < ItemIds.SpawnTo && ItemRegistry.Exists(id) && Modern.GroupOf(id) is null, $"{id}: ein Gegenstand, der zu keiner Gruppe der Moderne zählt");
            Assert.True(BodyIcons.Is(id) && Models.ItemForm(id) is { Count: > 0 }, $"{ItemRegistry.Get(id).Name}: ein Körper im Fach und am Boden");
            Assert.True(ItemCatalog.OtherUses(id).Length > 0 && (ItemCatalog.Source(id).Length > 0 || Recipes.All.Any(r => r.Output.Id == id)), $"{ItemRegistry.Get(id).Name}: im Lexikon steht, wofür und woher");
        }
        Assert.Equal($"Pilzbrut ({SpawnItems.NameOf(Porcino)})", ItemRegistry.Describe(SpawnItems.Of(Porcino)), "die Brut nennt ihre Art");
        foreach (var kind in Mushrooms.All) Assert.Equal(kind, SpawnItems.KindOf(SpawnItems.Of(kind)), $"{kind.Key}: jede Art");
        Assert.True(SpawnItems.KindOf(S(ItemIds.Spawn)) is null && SpawnItems.KindOf(S(ItemIds.Crock)) is null, "ohne Art keine");
    }

    [Test]
    public static void TheCrockTakesItsPartsInAnyOrder()
    {
        ItemStack grass = S(ItemIds.DryGrass, 20), water = S(ItemIds.BucketWater, 1, 5), shroom = S(StuffItems.Porcino, 3), spawn = SpawnItems.Of(Agaric, 2);
        ItemStack[][] orders = [[grass, water, shroom], [water, shroom, grass], [shroom, grass, water], [spawn, water, grass]];
        foreach (var order in orders)
        {
            var crock = Mixed(order);
            Assert.True(SpawnItems.IsComplete(crock), "alles darin");
            Assert.Equal(order.Contains(spawn) ? Agaric : Porcino, SpawnItems.KindOf(crock), "die Art des Pilzes oder der Brut");
            foreach (var more in order) Assert.True(SpawnItems.Fill(crock, more, out _) is null, "nichts doppelt");
        }
        SpawnItems.Fill(S(ItemIds.Crock), grass, out int used);
        Assert.Equal(ShroomFarm.GrassPerCrock, used, "so viel Trockengras, wie hineinpasst");
        var little = Mixed(S(ItemIds.DryGrass, 3));
        Assert.True(SpawnItems.GrassIn(little) == 3 && !SpawnItems.IsComplete(little) && ItemRegistry.Describe(little).Contains("3 von 8 Trockengras"), "drei Halme sind zu wenig, man sieht es");
        Assert.True(SpawnItems.Fill(little, S(ItemIds.DryGrass, 20), out used) is { } full && SpawnItems.GrassIn(full) == 8 && used == 5, "nachlegen bis acht");
        Assert.True(SpawnItems.Fill(S(ItemIds.Crock), S(ItemIds.Berries), out _) is null && SpawnItems.Fill(S(ItemIds.RawCrock), grass, out _) is null
                    && SpawnItems.Fill(S(ItemIds.Crock), S(ItemIds.Bucket), out _) is null, "nur was hineingehört, und nur in den gebrannten Topf");
        Assert.True(SpawnItems.Belongs(S(ItemIds.Crock), StuffItems.Porcino) && !SpawnItems.Belongs(S(ItemIds.Bowl), StuffItems.Porcino), "am Steintopf isst man den Pilz nicht");

        // Was man wieder herausnimmt, ist dasselbe; aus Brut wird so kein Pilz
        Assert.True(SpawnItems.Emptied(Mixed(shroom with { Data = 777 }, grass, water)).SequenceEqual([S(StuffItems.Porcino, 1, 777), S(ItemIds.DryGrass, 8)]), "Pilz und Gras zurück");
        Assert.True(SpawnItems.Emptied(Mixed(spawn)).SequenceEqual([SpawnItems.Of(Agaric)]), "Brut bleibt Brut");
    }

    [Test]
    public static void NineWarmDaysTurnOneMushroomIntoFourPortions()
    {
        var crock = SpawnItems.Seal(Mixed(S(StuffItems.FlyAgaric), S(ItemIds.DryGrass, 8), S(ItemIds.BucketWater, 1, 1)));
        int day = (int)Farming.MinutesPerDay;
        for (int d = 1; d <= 9; d++)
        {
            Assert.Equal(ItemIds.SpawnCrockSealed, crock.Id, $"am Tag {d} noch nicht fertig");
            crock = SpawnItems.Grow(crock, day);
        }
        Assert.Equal(ItemIds.SpawnCrockGrown, crock.Id, "nach neun Tagen durchwachsen");
        Assert.Equal(SpawnItems.Of(Agaric, 4) with { Data = 5000 }, SpawnItems.TakeOut(crock with { Data = 5000 }), "vier Portionen derselben Art, so frisch wie der Topf");
        Assert.True(Farming.ShelfLifeDays(ItemIds.Spawn) == 36 && Farming.ShelfLifeDays(ItemIds.SpawnCrockGrown) == 36 && !Farming.IsPerishable(ItemIds.SpawnCrockSealed), "36 Tage haltbar, unter dem Siegel gar nicht");
        Assert.Equal(ItemIds.Rot, Farming.Spoiled(SpawnItems.Of(Porcino, 2)).Id, "danach Verdorbenes");
        Assert.Equal(S(ItemIds.Crock), Farming.Spoiled(crock), "der Steintopf bleibt");
    }

    [Test]
    public static void SpawnGrowsInTheCrockOnTheGround()
    {
        using var rig = new Rig();
        BlockPos spot = rig.At(2);
        rig.Server.AirTemperatureForTest = -8;
        rig.Build((rig.At(2, -1), BlockIds.Stone), (spot, BlockIds.GroundStorage), (rig.At(2, 1), BlockIds.Air));
        rig.Server.PutInContainerForTest(spot, 0, S(ItemIds.Crock));
        ItemStack Crock() => rig.Server.ContainerSlotsForTest(spot)[0];
        void Click(ushort item, int count, int data, Func<bool> done, string what, bool sneak = false)
        {
            rig.Server.ClearInventoryForTest("Anna");
            if (count > 0) rig.Server.SetSlotForTest("Anna", 0, S(item, count, data));
            rig.Client.SelectSlot(0);
            rig.Stand();
            Assert.Eventually(() => count == 0 ? rig.Client.Inventory[0].IsEmpty : rig.Client.Inventory[0].Id == item, rig.Pump, "in der Hand");
            rig.Client.UseBlock(spot, sneak);
            Assert.Eventually(done, rig.Pump, what);
        }

        Click(ItemIds.DryGrass, 10, 0, () => SpawnItems.GrassIn(Crock()) == 8 && rig.Client.Inventory[0].Count == 2, "acht Trockengras hinein, zwei bleiben in der Hand");
        Click(StuffItems.Porcino, 2, 0, () => SpawnItems.KindOf(Crock()) == Porcino && rig.Client.Inventory[0].Count == 1, "ein Pilz");
        Click(ItemIds.Beeswax, 1, 0, () => rig.Chats.Any(c => c.Contains("Es fehlt noch etwas: ein Liter Wasser")), "ohne Wasser lässt er sich nicht versiegeln");
        Assert.True(Crock().Id == ItemIds.SpawnCrock && rig.Client.Inventory[0].Count == 1, "das Wachs bleibt");
        Click(ItemIds.BucketWater, 1, 4, () => SpawnItems.HasWater(Crock()) && Barrels.LitersIn(rig.Client.Inventory[0]) == 3, "ein Liter Wasser aus dem Eimer");
        Click(ItemIds.Beeswax, 2, 0, () => Crock().Id == ItemIds.SpawnCrockSealed && rig.Client.Inventory[0].Count == 1, "versiegelt");

        void Pass(double days)
        {
            rig.Server.StoreClimateAt(spot);
            rig.Server.PassDaysForTest(days);
            var until = System.Diagnostics.Stopwatch.StartNew();
            while (until.Elapsed.TotalSeconds < 2.6) { rig.Pump(); Thread.Sleep(10); } // der Verderb-Takt läuft alle zwei Sekunden
        }
        Pass(20);
        Assert.True(SpawnItems.Grown(Crock()) == 0, "in der Kälte wächst nichts");
        rig.Server.AirTemperatureForTest = 12;
        Pass(4.5);
        Assert.True(SpawnItems.Grown(Crock()) is > 0.45 and < 0.56, $"nach der halben Zeit halb durchwachsen, nicht {SpawnItems.Grown(Crock()):0.00}");
        Assert.True(BlockInfo.OnGround(rig.Server.ContainerSlotsForTest(spot)) is { State: var state } && state.StartsWith($"{SpawnItems.NameOf(Porcino)}, zu 5"), "man sieht es ihm an");
        Pass(4.6);
        Assert.Equal(ItemIds.SpawnCrockGrown, Crock().Id, "durchwachsen");
        Click(0, 0, 0, () => Crock() == S(ItemIds.Crock) && rig.Client.Inventory.CountOf(ItemIds.Spawn) == 4, "mit leerer Hand vier Portionen, der Steintopf bleibt stehen");
        Assert.True(Enumerable.Range(0, rig.Client.Inventory.Size).Select(i => rig.Client.Inventory[i]).Where(x => x.Id == ItemIds.Spawn).All(x => SpawnItems.KindOf(x) == Porcino), "Steinpilzbrut");
    }

    // ---------------- Böden ----------------

    [Test]
    public static void EveryHostTakesOnlyWhatLivesThere()
    {
        string On(MyceliumHost host) => string.Join(", ", Mushrooms.All.Where(m => ShroomFarm.Fits(m, host)).Select(m => m.Key).Order());
        Assert.Equal("oyster, pink_oyster, straw_mushroom, wine_cap", On(MyceliumHost.StrawBed), "im Strohbeet");
        Assert.True(On(MyceliumHost.Box).Contains("almond_mushroom") && On(MyceliumHost.Box).Contains("field_mushroom") && !On(MyceliumHost.Box).Contains("bolete"), "im Kasten: " + On(MyceliumHost.Box));
        Assert.True(ShroomFarm.Fits(Shiitake, MyceliumHost.LaidLog, TreeKind.Oak) && !ShroomFarm.Fits(Shiitake, MyceliumHost.LaidLog, TreeKind.Pine), "Shiitake auf Eiche, nicht auf Kiefer");
        Assert.True(ShroomFarm.Fits(Bell, MyceliumHost.LaidLog, TreeKind.Pine) && !ShroomFarm.Fits(Bell, MyceliumHost.LaidLog, TreeKind.Oak), "auch der giftige, aber nur auf Nadelholz");
        Assert.True(!ShroomFarm.Fits(null, MyceliumHost.Box) && !ShroomFarm.Fits(Porcino, MyceliumHost.LaidLog, TreeKind.Oak), "der Steinpilz lebt vom lebenden Baum");
    }

    [Test]
    public static void TheBlocksOfTheFarmHaveBodiesAndStayInTheirRange()
    {
        var beds = BlockRegistry.All.Where(b => ShroomBeds.IsBed(b.Id)).ToList();
        Assert.Equal(ShroomBeds.BedStages - 1 + ShroomBeds.Webs * 2, beds.Count, "Strohbeet: drei Stufen beim Auslegen, dann jedes Aussehen");
        Assert.Equal(1, beds.Select(b => b.Name).Distinct().Count(), "im Infofeld heißen alle gleich");
        for (int grass = 1; grass <= ShroomFarm.GrassPerBed; grass++)
        {
            ushort bed = ShroomBeds.Bed(grass);
            Assert.True(ShroomBeds.IsBed(bed) && ShroomBeds.StageOf(bed) == System.Math.Max(1, grass / 4) && ShroomBeds.IsFullBed(bed) == (grass == ShroomFarm.GrassPerBed), $"{grass} Trockengras: Stufe {ShroomBeds.StageOf(bed)}");
        }
        for (int web = 0; web < ShroomBeds.Webs; web++)
            foreach (bool wet in new[] { false, true })
                Assert.Equal((web, wet), ShroomBeds.LookOf(ShroomBeds.Bed(ShroomFarm.GrassPerBed, web, wet)), "das volle Beet zeigt Geflecht und Nässe");
        foreach (var block in beds.Append(BlockRegistry.Get(BlockIds.ShroomBox)))
        {
            Assert.True(Models.Block(block.Id) is { Count: > 3 } body && body.All(b => b.Y1 <= 16.01f && b.Y0 >= -1), $"{block.Key}: ein Körper");
            Assert.True(ContainerRules.KindOf(block.Id) != ContainerKind.None && !block.Opaque, $"{block.Key}: ein Behälter");
        }
        Assert.True(beds.Max(b => b.Box.Y1) <= 8, "flach: Man kann hinaufsteigen");
        Assert.Equal(5, Recipes.All.Single(r => r.Output.Id == BlockIds.ShroomBox).Inputs.Length, "der Kasten aus Brettern");
        foreach (ushort log in LaidLogs.Blocks)
        {
            ushort notched = ShroomLogs.Of(log);
            var def = BlockRegistry.Get(notched);
            Assert.True(ShroomLogs.Is(notched) && ShroomLogs.Whole(notched) == log && Chiseled.Is(notched) && Trees.IsPlacedLog(notched) && Trees.DefOf(notched) == Trees.DefOf(log), $"{def.Name}: dasselbe Holz");
            Assert.True(def.Name.EndsWith(" mit Kerben") && LaidLogs.LogOf(ShroomLogs.Whole(notched)) != 0, def.Name);
        }
    }

    [Test]
    public static void SixNotchesCutTheBarkOneByOne()
    {
        ItemStack knife = S(ItemIds.FlintKnife);
        foreach (ushort log in LaidLogs.Blocks)
        {
            string name = BlockRegistry.Get(log).Name;
            ushort notched = ShroomLogs.Of(log);
            bool bark = LaidLogs.Peeled(LaidLogs.LogOf(log)) != 0; // Eiche und Akazie schält das Messer, wenn man nicht Umschalt hält
            Assert.True(ShroomLogs.Cuts(knife, log, null, sneak: bark) && !ShroomLogs.Cuts(knife, log, null, sneak: !bark), $"{name}: die erste Kerbe");
            Assert.Equal(bark, LogWork.Peels(knife, log, null), $"{name}: schälen und kerben kommen sich nicht in die Quere");
            Assert.True(!ShroomLogs.Cuts(S(ItemIds.StoneAxe), log, null, bark) && !ShroomLogs.Cuts(ItemStack.Empty, log, null, bark), "nur mit dem Messer");
            int axis = LaidLogs.AxisOf(log);
            for (int n = 0; n <= ShroomLogs.Notches.Length; n++)
            {
                var shape = ShroomLogs.Shape(axis, n);
                Assert.Equal(n, ShroomLogs.Count(shape), $"{name}: Kerben zählen");
                foreach (bool sneak in new[] { false, true })
                    Assert.Equal(n < ShroomLogs.Notches.Length, ShroomLogs.Cuts(knife, notched, shape, sneak), $"{name}: weiter mit und ohne Umschalt, bis alle da sind");
                Assert.True(!LogWork.Peels(knife, notched, shape), "angekerbt wird nicht mehr geschält");
            }
        }
        Assert.True(ShroomLogs.Of(BlockIds.LogPlaced) == 0 || BlockIds.IsFallenLog(BlockIds.LogPlaced), "ein stehender Stamm nicht");
        Assert.Equal(0, ShroomLogs.Of(LaidLogs.Laid(LaidLogs.Peeled(BlockIds.Log), LaidLogs.AlongX)), "ohne Rinde nicht");
        ushort oak = ShroomLogs.Of(LaidLogs.Laid(BlockIds.Log, LaidLogs.AlongX));
        Assert.Equal(S(BlockIds.Log), ShroomLogs.Rest(oak, false), "der Stamm kommt ganz zurück");
        Assert.Equal(S(ItemIds.Firewood, LogWork.Firewood(BlockIds.Log)), ShroomLogs.Rest(oak, true), "durchwachsen nur noch Feuerholz");
    }

    /// <summary>Anna benutzt einen Block mit dem, was sie in die Hand bekommt.</summary>
    private static void Use(Rig rig, BlockPos pos, ItemStack held, Func<bool> done, string what)
    {
        rig.Server.ClearInventoryForTest("Anna");
        if (!held.IsEmpty) rig.Server.SetSlotForTest("Anna", 0, held);
        rig.Client.SelectSlot(0);
        rig.Stand();
        Assert.Eventually(() => rig.Client.Inventory[0] is var now && now.Id == held.Id && now.Count == held.Count && now.Extra == held.Extra, rig.Pump, "in der Hand");
        rig.Client.UseBlock(pos, false);
        Assert.Eventually(done, rig.Pump, what);
    }

    /// <summary>Anna benutzt einen Block, und nichts geschieht.</summary>
    private static void Refused(Rig rig, BlockPos pos, ItemStack held, string what)
    {
        var before = (rig.Block(pos), Slots: rig.Server.ContainerSlotsForTest(pos).ToArray());
        var wait = System.Diagnostics.Stopwatch.StartNew();
        Use(rig, pos, held, () => wait.Elapsed.TotalSeconds > 0.5, what);
        Assert.True(Same(rig.Client.Inventory[0], held) && rig.Block(pos) == before.Item1, what);
        var after = rig.Server.ContainerSlotsForTest(pos);
        Assert.True(after.Length == before.Slots.Length && after.Zip(before.Slots).All(x => Same(x.First, x.Second)), what);

        static bool Same(ItemStack a, ItemStack b) => a.Id == b.Id && a.Count == b.Count && a.Extra == b.Extra; // die Brut altert in der Hand weiter
    }

    [Test]
    public static void AStrawBedIsLaidOnEarthAndTakesOneSpawn()
    {
        using var rig = new Rig();
        BlockPos earth = rig.At(2, -1), bed = rig.At(2), rock = rig.At(3, -1);
        rig.Build((earth, BlockIds.Dirt), (bed, BlockIds.Air), (rock, BlockIds.Stone), (rig.At(3), BlockIds.Air));
        ItemStack[] Slots() => rig.Server.ContainerSlotsForTest(bed);

        Use(rig, earth, S(ItemIds.DryGrass, 20), () => rig.Block(bed) == ShroomBeds.Bed(4) && rig.Client.Inventory[0].Count == 16, "vier Trockengras auf die Erde");
        for (int n = 2; n <= 4; n++)
        {
            rig.Client.UseBlock(bed, false);
            Assert.Eventually(() => rig.Block(bed) == ShroomBeds.Bed(n * 4), rig.Pump, $"Stufe {n}");
        }
        Assert.Eventually(() => rig.Client.Inventory[0].Count == 4, rig.Pump, "sechzehn sind ein Beet");
        Refused(rig, bed, S(ItemIds.DryGrass, 4), "mehr geht nicht darauf");
        Refused(rig, bed, SpawnItems.Of(Shiitake), "Shiitake lebt nicht im Stroh");
        Use(rig, bed, SpawnItems.Of(WineCap, 2), () => ShroomBeds.LookOf(rig.Block(bed)).Web == 1 && rig.Client.Inventory[0].Count == 1, "eine Portion Brut");
        Assert.Equal(WineCap, SpawnItems.KindOf(Slots()[ShroomBeds.BedSpawn]), "Riesenträuschling");
        Refused(rig, bed, SpawnItems.Of(WineCap), "keine zweite");
        Use(rig, rock, S(ItemIds.DryGrass, 4), () => true, "auf Fels");
        Assert.Eventually(() => rig.Settled(ItemIds.DryGrass) >= 4, rig.Pump, "bleibt das Gras in der Hand");
        Assert.Equal(BlockIds.Air, rig.Block(rig.At(3)), "kein Beet auf Fels");
    }

    [Test]
    public static void ABedWithoutSpawnGivesItsGrassBack()
    {
        using var rig = new Rig();
        BlockPos earth = rig.At(2, -1), bed = rig.At(2);
        rig.Build((earth, BlockIds.Dirt), (bed, BlockIds.Air));
        Use(rig, earth, S(ItemIds.DryGrass, 7), () => rig.Block(bed) == ShroomBeds.Bed(4) && rig.Client.Inventory[0].Count == 3, "ein Griff");
        rig.Client.UseBlock(bed, false);
        Assert.Eventually(() => rig.Block(bed) == ShroomBeds.Bed(7) && rig.Client.Inventory[0].IsEmpty, rig.Pump, "der Rest");
        rig.Client.RequestBreak(bed);
        Assert.Eventually(() => rig.Block(bed) == BlockIds.Air && rig.Total(ItemIds.DryGrass) == 7, rig.Pump, "alles wieder da");
    }

    [Test]
    public static void TheBoxIsFilledInOrder()
    {
        using var rig = new Rig();
        BlockPos box = rig.At(2);
        rig.Build((rig.At(2, -1), BlockIds.Stone), (box, BlockIds.ShroomBox));
        ItemStack[] Slots() => rig.Server.ContainerSlotsForTest(box);
        Refused(rig, box, SpawnItems.Of(Field), "Brut braucht erst etwas zum Leben");
        Use(rig, box, S(ItemIds.Manure, 3), () => Slots()[ShroomBeds.BoxManure].Count == 3 && rig.Client.Inventory[0].IsEmpty, "Mist zuerst geht auch");
        Use(rig, box, S(ItemIds.Compost, 9), () => Slots()[ShroomBeds.BoxCompost].Count == 4 && rig.Client.Inventory[0].Count == 5, "vier Kompost");
        Refused(rig, box, SpawnItems.Of(Field), "es fehlt noch ein Mist");
        Use(rig, box, S(ItemIds.Manure, 2), () => Slots()[ShroomBeds.BoxManure].Count == 4 && rig.Client.Inventory[0].Count == 1, "der vierte Mist");
        Refused(rig, box, S(BlockIds.Dirt), "Erde erst über die Brut");
        Refused(rig, box, SpawnItems.Of(Porcino), "Steinpilze nicht");
        Use(rig, box, SpawnItems.Of(Field), () => SpawnItems.KindOf(Slots()[ShroomBeds.BoxSpawn]) == Field && rig.Client.Inventory[0].IsEmpty, "Brut");
        Use(rig, box, S(BlockIds.Dirt, 2), () => Slots()[ShroomBeds.BoxEarth].Count == 1 && rig.Client.Inventory[0].Count == 1, "eine Erde darüber");
        Assert.Eventually(() => rig.Client.Displays.TryGetValue(box, out var shown) && shown.Length == ShroomBeds.BoxSlots + 1, rig.Pump, "man sieht, was darin ist");
        var full = Models.Shown(BlockIds.ShroomBox, rig.Client.Displays[box]);
        Assert.True(full.Count >= 2 && full.Max(b => b.Y1) is > 6 and < 9, "gefüllt bis knapp unter den Rand");
        rig.Client.RequestBreak(box);
        Assert.Eventually(() => rig.Block(box) == BlockIds.Air && rig.Total(BlockIds.ShroomBox) == 1 && rig.Total(ItemIds.Compost) == ShroomFarm.CompostPerBox, rig.Pump, "der Kasten und Kompost");
    }

    [Test]
    public static void NotchesTakeSpawnAndWax()
    {
        using var rig = new Rig();
        BlockPos at = rig.At(2);
        ushort birch = LaidLogs.Laid(BlockIds.BirchLog, LaidLogs.AlongZ), notched = ShroomLogs.Of(birch);
        void Notch()
        {
            rig.Build((rig.At(2, -1), BlockIds.Stone), (at, birch));
            rig.Hold(ItemIds.FlintKnife, 1);
            rig.Stand(sneak: true); // ohne Umschalt würde das Messer schälen
            for (int n = 1; n <= ShroomLogs.Notches.Length; n++)
            {
                rig.Client.Work(at, HandworkMsg.Notch);
                Assert.Eventually(() => rig.Block(at) == notched && ShroomLogs.Count(rig.Client.World.ShapeAt(at)) == n, rig.Pump, $"Kerbe {n}");
                var pause = System.Diagnostics.Stopwatch.StartNew();
                while (pause.Elapsed.TotalSeconds < ShroomLogs.Pause) { rig.Pump(); Thread.Sleep(10); }
            }
            Assert.Eventually(() => rig.Client.Inventory[0].Data == 1, rig.Pump, "ein Stamm, ein Punkt Abnutzung");
        }
        ItemStack[] Slots() => rig.Server.ContainerSlotsForTest(at);

        Notch();
        Refused(rig, at, S(ItemIds.Beeswax), "Wachs erst über die Brut");
        Refused(rig, at, SpawnItems.Of(Bell), "Gifthäubling lebt auf Nadelholz");
        Use(rig, at, SpawnItems.Of(Shiitake, 2), () => SpawnItems.KindOf(Slots()[ShroomLogs.SpawnSlot]) == Shiitake && rig.Client.Inventory[0].Count == 1, "eine Portion für alle Kerben");
        rig.Hold(ItemIds.StoneAxe, 1);
        rig.Client.RequestBreak(at);
        Assert.Eventually(() => rig.Block(at) == BlockIds.Air && rig.Total(BlockIds.BirchLog) == 1 && rig.Total(ItemIds.Spawn) == 1, rig.Pump, "unversiegelt kommt alles zurück");

        Notch();
        Use(rig, at, SpawnItems.Of(Shiitake), () => !Slots()[ShroomLogs.SpawnSlot].IsEmpty, "Brut");
        Use(rig, at, S(ItemIds.Tallow, 2), () => !Slots()[ShroomLogs.SealSlot].IsEmpty && rig.Client.Inventory[0].Count == 1, "Fett geht so gut wie Wachs");
        Assert.Eventually(() => rig.Client.Displays.TryGetValue(at, out var shown) && Models.Shown(notched, shown).Count >= ShroomLogs.Notches.Length * 3, rig.Pump, "in jeder Kerbe ein Pfropfen");
        rig.Hold(ItemIds.StoneAxe, 1);
        int logs = rig.Total(BlockIds.BirchLog), wood = rig.Total(ItemIds.Firewood);
        rig.Client.RequestBreak(at);
        Assert.Eventually(() => rig.Block(at) == BlockIds.Air && rig.Total(ItemIds.Firewood) == wood + LogWork.Firewood(BlockIds.BirchLog) && rig.Total(BlockIds.BirchLog) == logs, rig.Pump, "versiegelt nur Feuerholz");
    }
}
