using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Paket Preserves: Einmachgläser, Konservendosen, Einkochkessel, Druckkessel, Falzmaschine, Blechbecher.</summary>
public static class PreservesTests
{
    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    private static ItemStack Jar(ushort vessel, CanState state, params ushort[] pieces) => Canning.OfPieces(vessel, pieces, state);

    private static readonly ushort[] Berries = [ItemIds.Berries, ItemIds.Berries, ItemIds.Berries, ItemIds.Berries];

    private static void Hand(this Rig rig, ItemStack stack, bool sneak = false)
    {
        rig.Server.ClearInventoryForTest("Anna");
        if (!stack.IsEmpty) rig.Server.SetSlotForTest("Anna", 0, stack);
        rig.Client.SelectSlot(0);
        rig.Stand(sneak);
        Assert.Eventually(() => rig.Client.Inventory[0] is var h && h.Id == stack.Id && h.Count == stack.Count && h.Extra == stack.Extra, rig.Pump, "in der Hand");
    }

    private static void Use(this Rig rig, BlockPos at, ItemStack stack, bool sneak = false, int times = 1)
    {
        rig.Hand(stack, sneak);
        for (int i = 0; i < times; i++) rig.Client.UseBlock(at, sneak);
    }

    private static ItemStack On(this Rig rig, BlockPos at, int field = 0) => rig.Client.Displays.TryGetValue(at, out var shown) && field < shown.Length ? shown[field] : ItemStack.Empty;

    private static void Becomes(this Rig rig, BlockPos at, Func<ItemStack, bool> like, string what) => Assert.Eventually(() => like(rig.On(at)), rig.Pump, what);

    private static void Says(this Rig rig, string part) => Assert.Eventually(() => rig.Chats.Any(c => c.Contains(part)), rig.Pump, $"sagt „{part}“");

    /// <summary>Stellt das Stück am Boden ab, wie der Spieler: Umschalt + Rechtsklick auf den Stein.</summary>
    private static BlockPos SetDown(this Rig rig, BlockPos floor, ItemStack stack)
    {
        rig.Build((floor, BlockIds.Stone), (floor.Offset(0, 1, 0), BlockIds.Air));
        rig.Hand(stack, sneak: true);
        rig.Client.UseBlock(floor, true, face: 2);
        var at = floor.Offset(0, 1, 0);
        Assert.Eventually(() => rig.Block(at) == BlockIds.GroundStorage && rig.On(at).Id == stack.Id, rig.Pump, $"{ItemRegistry.Get(stack.Id).Name} steht");
        return at;
    }

    private static BlockPos Kettle(this Rig rig, BlockPos fire, ushort kettle, bool lit = true)
    {
        rig.Build((fire.Offset(0, -1, 0), BlockIds.Stone), (fire, BlockIds.Stone), (fire.Offset(0, 1, 0), kettle));
        if (lit) rig.Light(fire);
        return fire.Offset(0, 1, 0);
    }

    private static void Light(this Rig rig, BlockPos fire)
    {
        rig.Build((fire, BlockIds.CampfireLit));
        rig.Server.PutInContainerForTest(fire, ContainerRules.FuelSlot, S(ItemIds.Firewood, 32));
    }

    // ---------------- Listen und Formen ----------------

    [Test]
    public static void EverythingHasANameAWayToGetItAndALook()
    {
        var listed = ItemCatalog.Listed.Select(d => d.Id).ToHashSet();
        var made = Recipes.All.Select(r => r.Output.Id).ToHashSet();
        var pack = ContentPacks.Of(ContentId.Preserves);
        foreach (var b in BlockRegistry.All.Where(d => PreserveIds.Is(d.Id)))
        {
            ushort item = PreserveIds.ItemOf(b.Id);
            Assert.True(ContentPacks.Owner(b.Id) == pack && Recipes.All.Any(r => r.Output.Id == item), $"{b.Key}: Paket und Rezept");
            Assert.True(Models.Block(b.Id) is { Count: > 0 } && Models.Item(item).Indices.Count > 0 && ItemRegistry.MaxStack(item) == ItemRegistry.MaxStack(b.Id), $"{b.Key}: Form und Stapel");
            Assert.True(listed.Contains(item) && (item == b.Id || !listed.Contains(b.Id)), $"{b.Key}: nur einmal in der Liste");
            if (item == b.Id) Assert.True(pack.Explains(b.Id) && pack.Source(b.Id) is { Length: > 20 }, $"{b.Name}: Kurztext");
            if (PreserveIds.IsSeamer(b.Id)) Assert.True(Facings.Has(b.Id) && Facings.Make(PreserveIds.Seamer, Facings.Of(b.Id)) == b.Id, "Richtung");
        }
        foreach (var d in ItemRegistry.All.Where(d => PreserveIds.IsItem(d.Id)))
            Assert.True((made.Contains(d.Id) || KilnIds.FormOf(d.Id) is not null || PreserveIds.IsFilled(d.Id) || d.Id == PreserveIds.CanUsed) && Models.Item(d.Id).Indices.Count > 0 && pack.Source(d.Id) is { Length: > 20 }, $"{d.Name}: Rezept, Form, Herkunft");
        Assert.Equal("glass_jar", ItemRegistry.Get(PreserveIds.Jar).Key, "Kennwort");
    }

    /// <summary>Gläser und Dosen in jedem Zustand mit jeder Füllung, Kessel, Falzmaschine: keine zwei Flächen in einer Ebene.</summary>
    [Test]
    public static void NothingFlickers()
    {
        var found = new List<string>();
        int most = 0;
        void Look(string name, IReadOnlyList<ModelBox> boxes)
        {
            var m = new MeshData();
            Models.Emit(m, boxes, 0, 0, 0, 1, 0);
            Mesh(name, m);
        }
        void Mesh(string name, MeshData m)
        {
            most = System.Math.Max(most, m.VertexCount);
            found.AddRange(FlickerTests.Pairs(m, [.. Enumerable.Range(0, m.VertexCount / 4).Select(q => $"#{q}")]).Take(1).Select(h => $"{name}: {h}"));
        }
        ushort[][] fills = [[ItemIds.Berries], Berries, [ItemIds.Carrot, ItemIds.Cabbage, ItemIds.Onion, ItemIds.RawMeat], [ItemIds.Carrot, ItemIds.Carrot, ItemIds.Cabbage, ItemIds.Cabbage]];
        for (ushort id = PreserveIds.Jar; id <= PreserveIds.LastItem; id++)
        {
            if (!PreserveIds.IsJar(id) && !PreserveIds.IsCan(id)) { Mesh(ItemRegistry.Get(id).Name, Models.Item(id)); continue; }
            if (!PreserveIds.IsFilled(id)) { Mesh(ItemRegistry.Get(id).Name, Models.PreserveMesh(S(id))!); continue; }
            foreach (var state in Enum.GetValues<CanState>())
            foreach (var fill in fills)
            {
                Mesh($"{ItemRegistry.Get(id).Name} {state}", Models.PreserveMesh(Jar(id, state, fill))!);
                Mesh($"{ItemRegistry.Get(id).Name} {state} mit Etikett", Models.PreserveMesh(Canning.Labeled(Jar(id, state, fill)))!);
            }
            foreach (var meal in Canning.Meals) for (int n = 1; n <= 2; n++) Mesh($"{ItemRegistry.Get(id).Name} {meal}", Models.PreserveMesh(Canning.OfMeal(id, meal, Cooking.Mix([ItemIds.Berries]), n))!);
        }
        var jars = new[] { Jar(PreserveIds.JarClosed, CanState.Raw, Berries), Jar(PreserveIds.JarClosed, CanState.Good, Berries), Jar(PreserveIds.JarClosed, CanState.Raw, fills[2]), Jar(PreserveIds.JarClosed, CanState.Raw, fills[3]) };
        var cans = Enumerable.Repeat(Jar(PreserveIds.CanSealed, CanState.Raw, Berries).WithCount(4), 4).ToArray();
        for (ushort id = PreserveIds.Bath; id < PreserveIds.KettleEnd; id++)
        {
            Look(BlockRegistry.Get(id).Key, Models.Block(id)!);
            Look(BlockRegistry.Get(id).Key + " voll", [.. Models.Block(id)!, .. Models.Shown(id, [.. PreserveIds.IsCooker(id) ? cans : jars, Kettles.Info(8, [0, 0, 0, 0], KettleMood.Boiling)])]);
        }
        Look("Falzmaschine", Models.Block(PreserveIds.Seamer)!);
        Look("Falzmaschine voll", [.. Models.Block(PreserveIds.Seamer)!, .. Models.Shown(PreserveIds.Seamer, [S(PreserveIds.Can, 20), S(PreserveIds.CanLid, 20), S(ItemIds.Carrot, 20), S(ItemIds.Berries, 9), default, default, cans[0], default])]);
        Look("Dosenlaterne", Models.Block(PreserveIds.CanLantern)!);
        foreach (var g in found.GroupBy(f => f[..f.IndexOf(':')]).Take(40)) Console.WriteLine("    " + g.First());
        Console.WriteLine($"  größtes Stück {most} Ecken, ein Glas {Models.PreserveMesh(jars[0])!.VertexCount}, eine Dose {Models.PreserveMesh(cans[0])!.VertexCount}");
        Assert.True(found.Count == 0, $"{found.Count} flimmernde Paare");
    }

    /// <summary>Gleich aussehende Gläser teilen sich ein Netz, egal wie lange sie noch halten und woraus genau die Füllung ist.</summary>
    [Test]
    public static void AlikeJarsShareOneMesh()
    {
        var a = Jar(PreserveIds.JarClosed, CanState.Good, Berries);
        Assert.True(ReferenceEquals(Models.PreserveMesh(a), Models.PreserveMesh(a with { Data = 99999, Count = 3 })) && Models.PreserveKey(a) == Models.PreserveKey(a with { Data = 5 }), "Frist und Anzahl sind egal");
        Assert.True(!ReferenceEquals(Models.PreserveMesh(a), Models.PreserveMesh(Canning.With(a, CanState.Spoiled))) && Models.PreserveKey(a) != Models.PreserveKey(Canning.With(a, CanState.Spoiled)), "Verdorbenes sieht anders aus");
        // ein volles Regal: acht Plätze mit je zwei Gläsern oder vier Dosen
        foreach (var (what, many) in new[] { (a, 2), (Jar(PreserveIds.CanSealed, CanState.Good, Berries), 4) })
        {
            var m = new MeshData();
            Assert.Equal(many, Shelves.PerPlace(ContainerKind.Shelf, what.Id), "so viele stehen auf einem Platz");
            Models.EmitShelved(m, Shelves.Board, [.. Enumerable.Repeat(what.WithCount(many), Shelves.PlacesOf(ContainerKind.Shelf))], 1, 0, null);
            Console.WriteLine($"  volles Regal {ItemRegistry.Get(what.Id).Name}: {m.VertexCount} Ecken");
            Assert.True(m.VertexCount < 60000, $"volles Regal: {m.VertexCount} Ecken");
        }
    }

    // ---------------- Regeln ----------------

    [Test]
    public static void FillingAndClosing()
    {
        var glass = S(PreserveIds.Jar);
        for (int i = 0; i < 4; i++)
        {
            Assert.Equal(CanWork.AddPiece, Canning.WorkOf(S(ItemIds.Berries), glass, false), $"{i + 1}. Stück");
            glass = Canning.Add(glass, S(ItemIds.Berries) with { Data = 500 - i * 10 });
        }
        Assert.True(glass.Id == PreserveIds.JarOpen && Canning.IsFull(glass) && Canning.PiecesIn(glass).Count == 4 && glass.Data == 470, "voll, und die kürzeste Frist gilt");
        Assert.Equal(CanWork.None, Canning.WorkOf(S(ItemIds.Berries), glass, false), "ein fünftes passt nicht");
        Assert.Equal(CanWork.None, Canning.WorkOf(S(BlockIds.Dirt), S(PreserveIds.Jar), false), "Erde nicht");
        Assert.True(Canning.Trouble(CanWork.PutRing, Jar(PreserveIds.JarOpen, CanState.Raw, ItemIds.Berries)) is not null, "halb voll nicht verschließen");
        var ring = Canning.Done(Canning.WorkOf(S(PreserveIds.Ring), glass, false), glass);
        var shut = Canning.Done(Canning.WorkOf(S(PreserveIds.Lid), ring, false), ring);
        Assert.True(ring.Id == PreserveIds.JarRing && shut.Id == PreserveIds.JarClosed && Canning.WantsHeat(shut), "Ring, Deckel, roh");
        var loose = Canning.Done(Canning.WorkOf(S(PreserveIds.Lid), glass, false), glass);
        Assert.True(loose.Id == PreserveIds.JarLoose && Canning.StateOf(Canning.Cooked(loose)) == CanState.Leaky, "ohne Ring wird es nicht dicht");
        var cork = Canning.Done(Canning.WorkOf(S(PreserveIds.Cork), glass, false), glass);
        Assert.True(Canning.Trouble(CanWork.PutWax, cork) is not null, "Wachs erst nach dem Einkochen");
        Assert.True(Canning.StateOf(Canning.Cooked(cork, 0)) == CanState.Leaky && Canning.StateOf(Canning.Cooked(cork, 0.99)) == CanState.Good, "der Zufall beim Korken");
        var waxed = Canning.Done(Canning.WorkOf(S(ItemIds.Beeswax), Canning.Cooked(cork), false), Canning.Cooked(cork));
        Assert.True(waxed.Id == PreserveIds.JarWaxed, "mit Wachs");
        // wie lange: Bügelglas vor Wachs vor Kork, Dose am längsten, die Jahreslänge zählt
        var can = Jar(PreserveIds.CanSealed, CanState.Good, Berries);
        double[] days = [Canning.ShelfLifeDays(can), Canning.ShelfLifeDays(Canning.Cooked(shut)), Canning.ShelfLifeDays(waxed), Canning.ShelfLifeDays(Canning.Cooked(cork)), Canning.ShelfLifeDays(Canning.TooShort(shut)), Canning.ShelfLifeDays(Canning.Cooked(loose)), Canning.ShelfLifeDays(shut)];
        Assert.True(days.Zip(days.Skip(1)).All(p => p.First > p.Second), "Reihenfolge: " + string.Join(" > ", days));
        Assert.Equal(3 * 360.0, Canning.ShelfLifeDays(Canning.Cooked(shut), 360), "drei lange Jahre");
        Assert.True(Canning.BoilSeconds(Jar(PreserveIds.JarClosed, CanState.Raw, ItemIds.Berries, ItemIds.RawMeat)) == 120 && Canning.BoilSeconds(shut) == 60 && Canning.BoilSeconds(shut, true) == 24, "Kochzeiten wie im Lexikon");
        // geöffnet und leer gegessen
        var open = Canning.Opened(Canning.Cooked(shut));
        Assert.True(open.Id == PreserveIds.JarOpen && Canning.StateOf(open) == CanState.Opened && Canning.ShelfLifeDays(open) == Canning.OpenDays && Canning.CanEat(open), "offen");
        for (int i = 0; i < 4; i++) open = Canning.Less(open);
        Assert.Equal(PreserveIds.Jar, open.Id, "das Glas bleibt");
        var tin = Canning.Opened(can);
        for (int i = 0; i < 4; i++) tin = Canning.Less(tin);
        Assert.Equal(PreserveIds.CanUsed, tin.Id, "die Dose ist aufgeschnitten");
        Assert.True(!Canning.CanEat(Jar(PreserveIds.JarOpen, CanState.Raw, ItemIds.RawMeat)) && Canning.CanEat(Jar(PreserveIds.JarOpen, CanState.Opened, ItemIds.RawMeat)), "rohes Fleisch nicht, eingekochtes schon");
    }

    [Test]
    public static void MealsGoInByTheServing()
    {
        var pot = new ItemStack(Cooking.PotMeal(MealKind.Soup), 1, 800 | 3, Cooking.Mix([ItemIds.Carrot, ItemIds.Onion]));
        Assert.True(Canning.CanDraw(pot, S(PreserveIds.Jar)), "Suppe");
        var (rest, jar) = Canning.Draw(pot, S(PreserveIds.Jar));
        Assert.True(Cooking.Servings(rest) == 1 && Canning.PortionsIn(jar) == 2 && Canning.MealIn(jar) == MealKind.Soup && Canning.IsFull(jar), "zwei Portionen");
        var (empty, half) = Canning.Draw(rest, S(PreserveIds.Can));
        Assert.True(empty.Id == ItemIds.CookingPot && Canning.PortionsIn(half) == 1 && !Canning.IsFull(half) && half.Id == PreserveIds.CanOpen, "die letzte in eine Dose");
        Assert.True(!Canning.CanDraw(new ItemStack(ItemIds.HerbTeaPot, 1, 3), S(PreserveIds.Jar)), "Tee nicht");
        Assert.True(Canning.BiteOf(jar).Satiety > 0 && Cooking.IsBowlMeal(Canning.Bowl(jar).Id), "eine Portion ist eine Schüssel");
        foreach (var meal in Canning.Meals)
            Assert.True(Canning.MealIn(Canning.OfMeal(PreserveIds.JarClosed, meal, 0)) == meal && Canning.Describe(Canning.OfMeal(PreserveIds.JarClosed, meal, Cooking.Mix([ItemIds.Berries]), 2, CanState.Good), 0) is { Length: > 10 }, $"{meal}");
    }

    [Test]
    public static void SpoiledIsAlwaysVisible()
    {
        foreach (ushort id in Enumerable.Range(PreserveIds.Jar, 20).Select(i => (ushort)i).Where(PreserveIds.IsFilled))
        {
            var good = Jar(id, CanState.Good, Berries);
            var bad = Farming.Spoiled(good with { Data = 77 });
            Assert.True(Canning.IsSpoiled(bad) && bad.Id == id && Canning.PiecesIn(bad).Count == 4, $"{id}: bleibt im Gefäß");
            Assert.True(Canning.Line(bad, 0).Contains("verdorben") && ItemRegistry.Get(id).Name.Length > 0 && Canning.Describe(bad, 0)!.Contains("verdorben"), $"{id}: der Text sagt es");
            Assert.True(Models.PreserveKey(bad) != Models.PreserveKey(good), $"{id}: das Bild zeigt es");
            Assert.True(HeldLook.Of(bad).Extra != HeldLook.Of(good).Extra, $"{id}: auch in der Hand");
        }
    }

    [Test]
    public static void SeamerFillsCans()
    {
        var slots = new ItemStack[CanLine.Slots];
        Assert.Equal(0, CanLine.Insert(slots, S(PreserveIds.Can, 5)) + CanLine.Insert(slots, S(PreserveIds.CanLid, 5)) + CanLine.Insert(slots, S(ItemIds.Carrot, 6)) + CanLine.Insert(slots, S(ItemIds.Berries, 3)), "alles passt");
        Assert.Equal(3, CanLine.Insert(slots, S(BlockIds.Dirt, 3)), "Erde nicht");
        Assert.True(CanLine.Work(slots) && CanLine.Work(slots) && !CanLine.Work(slots), "neun Stück geben zwei Dosen");
        var done = slots[CanLine.OutSlot..].Where(x => !x.IsEmpty).ToArray();
        Assert.True(done.Sum(x => x.Count) == 2 && done.All(x => x.Id == PreserveIds.CanSealed && Canning.IsFull(x) && Canning.StateOf(x) == CanState.Raw), "voll, zu, roh");
        Assert.True(slots[CanLine.CanSlot].Count == 3 && slots[CanLine.LidSlot].Count == 3 && slots.Skip(CanLine.FoodSlot).Take(CanLine.FoodSlots).Sum(x => x.IsEmpty ? 0 : x.Count) == 1, "der Rest bleibt");
    }

    // ---------------- In der Welt ----------------

    /// <summary>Der ganze Weg mit Gummiring: abstellen, füllen, verschließen, einkochen, öffnen, essen.</summary>
    [Test]
    public static void AJarFromFillingToTheLastBite()
    {
        using var rig = new Rig();
        var at = rig.SetDown(rig.At(2, -1), S(PreserveIds.Jar));
        rig.Use(at, S(ItemIds.Berries, 6), times: 4);
        rig.Becomes(at, x => x.Id == PreserveIds.JarOpen && Canning.IsFull(x), "vier Handvoll Beeren");
        Assert.Eventually(() => rig.Client.Inventory[0].Count == 2, rig.Pump, "zwei bleiben übrig");
        rig.Use(at, S(PreserveIds.Ring, 2));
        rig.Becomes(at, x => x.Id == PreserveIds.JarRing, "Ring");
        rig.Use(at, S(PreserveIds.Lid, 2));
        rig.Becomes(at, x => x.Id == PreserveIds.JarClosed, "Deckel");
        rig.Use(at, S(PreserveIds.Label, 1));
        rig.Becomes(at, Canning.IsLabeled, "Etikett");
        rig.Use(at, ItemStack.Empty);
        Assert.Eventually(() => rig.Client.Inventory.CountOf(PreserveIds.JarClosed) == 1 && rig.Block(at) == BlockIds.Air, rig.Pump, "aufgehoben");
        var jar = Enumerable.Range(0, 20).Select(i => rig.Client.Inventory[i]).First(x => x.Id == PreserveIds.JarClosed);

        var kettle = rig.Kettle(rig.At(2, 0, 3), PreserveIds.Bath);
        rig.Use(kettle, Barrels.Bucket(ItemIds.WaterLiquid, 10));
        Assert.Eventually(() => rig.Server.KettleForTest(kettle)?.Liters == Canning.KettleLiters, rig.Pump, "acht Liter");
        rig.Use(kettle, jar);
        Assert.Eventually(() => rig.Server.KettleForTest(kettle)!.Value.Slots[0].Id == PreserveIds.JarClosed, rig.Pump, "im Wasser");
        rig.Server.AdvanceKettleForTest(kettle, Kettles.HeatSeconds + 1);
        Assert.Eventually(() => rig.Block(kettle) == PreserveIds.Bath + 2 && Kettles.Mood(rig.Client.Displays.GetValueOrDefault(kettle)) == KettleMood.Boiling, rig.Pump, "es kocht");
        rig.Server.AdvanceKettleForTest(kettle, 60);
        Assert.Eventually(() => Canning.StateOf(rig.On(kettle)) == CanState.Good && Kettles.Line(rig.Block(kettle), rig.Client.Displays[kettle]).Contains("fertig"), rig.Pump, "fertig");
        rig.Use(kettle, ItemStack.Empty);
        Assert.Eventually(() => Canning.StateOf(rig.Client.Inventory[0]) == CanState.Good && rig.Client.Inventory[0].Id == PreserveIds.JarClosed, rig.Pump, "herausgenommen");
        Assert.Eventually(() => rig.Client.Inventory[0].Data > 0, rig.Pump, "bekommt seine Frist");
        double left = (rig.Client.Inventory[0].Data - rig.Client.NowMinutes) / Farming.MinutesPerDay;
        Assert.True(left > 200, $"hält Jahre ({left:0} Tage)");

        rig.Server.SetSatietyForTest("Anna", 200);
        rig.Client.Eat();
        Assert.Eventually(() => rig.Client.Inventory[0].Id == PreserveIds.JarOpen && Canning.StateOf(rig.Client.Inventory[0]) == CanState.Opened, rig.Pump, "offen");
        Assert.Eventually(() => rig.Client.Inventory.CountOf(PreserveIds.Ring) == 1 && rig.Client.Inventory.CountOf(PreserveIds.Lid) == 1, rig.Pump, "Ring und Deckel zurück");
        for (int i = 3; i >= 0; i--)
        {
            int want = i;
            Assert.Eventually(() => { rig.Client.Eat(); return want == 0 ? rig.Client.Inventory[0].Id == PreserveIds.Jar : Canning.PiecesIn(rig.Client.Inventory[0]).Count <= want; }, rig.Pump, $"noch {want}");
        }
        Assert.Equal(1, rig.Settled(PreserveIds.Jar), "ein leeres Glas");
    }

    /// <summary>Ohne Gummi: Korken, einkochen, Wachs. Und was zu früh herauskommt, ist zu kurz gekocht.</summary>
    [Test]
    public static void CorkAndWaxAndTooShort()
    {
        using var rig = new Rig();
        var kettle = rig.Kettle(rig.At(2, 0, 3), PreserveIds.Bath, lit: false);
        rig.Server.CorkLuckForTest = 1;
        rig.Server.SetKettleForTest(kettle, 8, Jar(PreserveIds.JarCork, CanState.Raw, Berries), Jar(PreserveIds.JarClosed, CanState.Raw, ItemIds.RawMeat, ItemIds.RawMeat, ItemIds.RawMeat, ItemIds.RawMeat), Jar(PreserveIds.JarLoose, CanState.Raw, Berries));
        rig.Server.SetBlockForTest(kettle.Offset(0, -1, 0), BlockIds.CampfireLit);
        rig.Server.AdvanceKettleForTest(kettle, Kettles.HeatSeconds + 62);
        rig.Server.SetBlockForTest(kettle.Offset(0, -1, 0), BlockIds.Stone); // Feuer brennt in Tests dreißigfach, sonst wäre das Fleisch gleich gar
        Assert.Eventually(() => Canning.StateOf(rig.On(kettle)) == CanState.Good && Canning.StateOf(rig.On(kettle, 2)) == CanState.Leaky, rig.Pump, "Korken dicht, ohne Gummiring nicht");
        rig.Use(kettle, ItemStack.Empty);
        rig.Client.UseBlock(kettle);
        Assert.Eventually(() => rig.Client.Inventory.CountOf(PreserveIds.JarCork) == 1 && rig.Client.Inventory.CountOf(PreserveIds.JarLoose) == 1, rig.Pump, "beide Obstgläser sind fertig");
        rig.Use(kettle, ItemStack.Empty);
        rig.Says("Noch ist nichts fertig");
        rig.Use(kettle, ItemStack.Empty, sneak: true);
        Assert.Eventually(() => Canning.StateOf(rig.Client.Inventory[0]) == CanState.Short && rig.Client.Inventory[0].Id == PreserveIds.JarClosed, rig.Pump, "das Fleisch ist zu kurz gekocht");

        var at = rig.SetDown(rig.At(2, -1), Jar(PreserveIds.JarCork, CanState.Good, Berries));
        rig.Use(at, S(ItemIds.Beeswax, 1));
        rig.Becomes(at, x => x.Id == PreserveIds.JarWaxed, "mit Wachs");
    }

    /// <summary>Die Dose: füllen, Deckel, sechs Hammerschläge oder Lot, Druckkessel, Dosenöffner oder Messer.</summary>
    [Test]
    public static void ACanFromTheHammerToTheOpener()
    {
        using var rig = new Rig();
        var at = rig.SetDown(rig.At(2, -1), S(PreserveIds.Can));
        rig.Use(at, S(ItemIds.Carrot, 4), times: 4);
        rig.Becomes(at, x => x.Id == PreserveIds.CanOpen && Canning.IsFull(x), "gefüllt");
        rig.Use(at, S(PreserveIds.CanLid));
        rig.Becomes(at, x => x.Id == PreserveIds.CanLidded, "Deckel liegt auf");
        ushort hammer = ItemRegistry.All.First(d => d.Tool?.Kind == ToolKind.Hammer).Id, knife = ItemRegistry.All.First(d => d.Tool?.Kind == ToolKind.Knife).Id;
        rig.Use(at, S(hammer), times: Canning.HammerBlows - 1);
        for (int i = 0; i < 20; i++) { rig.Pump(); Thread.Sleep(10); }
        Assert.Equal(PreserveIds.CanLidded, rig.On(at).Id, "fünf Schläge reichen nicht");
        rig.Client.UseBlock(at);
        rig.Becomes(at, x => x.Id == PreserveIds.CanSealed && Canning.StateOf(x) == CanState.Raw, "gefalzt");
        var solder = rig.SetDown(rig.At(3, -1), Jar(PreserveIds.CanLidded, CanState.Raw, Berries));
        rig.Use(solder, S(OreIds.LeadSolder, 2));
        rig.Becomes(solder, x => x.Id == PreserveIds.CanSealed, "verlötet");
        Assert.Eventually(() => rig.Client.Inventory[0].Count == 1, rig.Pump, "ein Lot");

        var kettle = rig.Kettle(rig.At(2, 0, 3), PreserveIds.Cooker, lit: false);
        var raw = Jar(PreserveIds.CanSealed, CanState.Raw, ItemIds.Carrot, ItemIds.Carrot, ItemIds.Carrot, ItemIds.Carrot);
        rig.Use(kettle, Barrels.Bucket(ItemIds.WaterLiquid, 10));
        Assert.Eventually(() => rig.Server.KettleForTest(kettle)?.Liters == Canning.KettleLiters, rig.Pump, "acht Liter");
        rig.Use(kettle, raw.WithCount(3), times: 2);
        Assert.Eventually(() => rig.Server.KettleForTest(kettle)!.Value.Slots[0].Count == 2, rig.Pump, "zwei übereinander");
        rig.Use(kettle, Jar(PreserveIds.JarCork, CanState.Raw, Berries));
        rig.Says("fliegt der Korken heraus");
        rig.Hand(ItemStack.Empty);
        rig.Light(kettle.Offset(0, -1, 0));
        Assert.Eventually(() => rig.Block(kettle) == PreserveIds.Cooker + 2, rig.Pump, "zu, unter Druck");
        rig.Client.UseBlock(kettle);
        rig.Says("steht unter Druck");
        Assert.Eventually(() => rig.Block(kettle) == PreserveIds.Cooker + 1 && Canning.StateOf(rig.On(kettle)) == CanState.Good, rig.Pump, "fertig und wieder offen");
        rig.Use(kettle, ItemStack.Empty);
        Assert.Eventually(() => rig.Client.Inventory[0].Id == PreserveIds.CanSealed && rig.Client.Inventory[0].Count == 2 && Canning.StateOf(rig.Client.Inventory[0]) == CanState.Good, rig.Pump, "zwei Dosen");

        var good = Canning.With(raw, CanState.Good);
        var first = rig.SetDown(rig.At(4, -1), good);
        rig.Use(first, S(PreserveIds.Opener), times: Canning.OpenerTurns);
        rig.Becomes(first, x => x.Id == PreserveIds.CanOpen && Canning.StateOf(x) == CanState.Opened, "mit dem Öffner");
        var second = rig.SetDown(rig.At(5, -1), good);
        rig.Use(second, S(knife), times: Canning.KnifeCuts);
        rig.Becomes(second, x => x.Id == PreserveIds.CanOpen, "mit dem Messer");
    }

    /// <summary>Dosen stehen zu dritt übereinander, und der Turm lässt sich einzeln bearbeiten.</summary>
    [Test]
    public static void CansStackInTowers()
    {
        var can = Jar(PreserveIds.CanSealed, CanState.Good, Berries);
        Assert.Equal((4, 3), GroundPiles.Layout(can.Id), "vier Türme zu dritt");
        Assert.Equal((4, 1), GroundPiles.Layout(PreserveIds.JarClosed), "Gläser einzeln");
        using var rig = new Rig();
        var at = rig.SetDown(rig.At(2, -1), can);
        for (int n = 2; n <= 3; n++)
        {
            int want = n;
            rig.Use(at, can, sneak: true);
            Assert.Eventually(() => rig.Client.Displays.TryGetValue(at, out var all) && all.Sum(x => x.IsEmpty ? 0 : x.Count) == want, rig.Pump, $"{want} Dosen");
        }
        Assert.True(BlockInfo.OnGround(rig.Client.Displays[at], rig.Client.NowMinutes) is { } text && text.State.Contains("Kompott aus") && text.State.Contains("dicht"), "das Infofeld nennt Inhalt und Zustand");
    }

    /// <summary>Verdorbenes bleibt im Glas stehen, macht krank und lässt sich auskippen.</summary>
    [Test]
    public static void SpoilsInTheJarAndMakesSick()
    {
        using var rig = new Rig();
        var at = rig.SetDown(rig.At(2, -1), Canning.TooShort(Jar(PreserveIds.JarClosed, CanState.Raw, Berries)));
        var keeps = rig.SetDown(rig.At(3, -1), Jar(PreserveIds.JarClosed, CanState.Good, Berries));
        Assert.Eventually(() => rig.On(at).Data > 0 && rig.On(keeps).Data > 0, rig.Pump, "beide haben ihre Frist");
        rig.Server.PassDaysForTest(40);
        Assert.Eventually(() => Canning.IsSpoiled(rig.On(at)), rig.Pump, "verdorben, man sieht es");
        Assert.Equal(CanState.Good, Canning.StateOf(rig.On(keeps)), "das dichte hält");
        rig.Use(at, ItemStack.Empty, sneak: true);
        rig.Becomes(at, x => x.Id == PreserveIds.Jar, "ausgekippt");
        Assert.Eventually(() => rig.Total(ItemIds.Rot) == 1 && rig.Total(PreserveIds.Ring) == 1 && rig.Total(PreserveIds.Lid) == 1, rig.Pump, "Verdorbenes, Ring, Deckel");

        rig.Hand(Jar(PreserveIds.JarOpen, CanState.Spoiled, Berries));
        float health = rig.Client.Stats!.Health;
        Assert.Eventually(() => { rig.Client.Eat(); return rig.Client.Stats!.Health < health - 1; }, rig.Pump, "davon wird man krank");
    }

    /// <summary>Falzmaschine an der Welle, der Kessel an einem Trichter.</summary>
    [Test]
    public static void TheLineRunsOnTheShaft()
    {
        using var g = new HiveServerTests.Game(flowers: 0);
        BlockPos at = g.P(2, 3, 0);
        g.Set((at.Offset(0, -2, 0), BlockIds.Chest), (at.Offset(0, -1, 0), BlockIds.Hopper), (at, Facings.Make(PreserveIds.Seamer, 1)));
        int port = PowerNet.Ports(Facings.Make(PreserveIds.Seamer, 1));
        Assert.Equal(1, System.Numerics.BitOperations.PopCount((uint)port), "eine Welle");
        var (dx, dy, dz) = PowerNet.Dirs[System.Numerics.BitOperations.TrailingZeroCount((uint)port)];
        Assert.Equal(0, dy, "waagerecht");
        g.Set((at.Offset(dx, 0, dz), dx != 0 ? BlockIds.Axle : BlockIds.AxleZ), (at.Offset(dx * 2, 0, dz * 2), Rotors.Make(RotorKind.WindLarge, dx != 0 ? 0 : 1, 2)));
        g.Wait(() => g.Server.PowerAt(at).Supply > 0, "die Welle dreht");
        g.Server.PutInContainerForTest(at, CanLine.CanSlot, S(PreserveIds.Can, 3));
        g.Server.PutInContainerForTest(at, CanLine.LidSlot, S(PreserveIds.CanLid, 3));
        g.Server.PutInContainerForTest(at, CanLine.FoodSlot, S(ItemIds.Carrot, 9));
        g.Wait(() => g.Server.ContainerSlotsForTest(at.Offset(0, -2, 0)).Sum(x => x.Id == PreserveIds.CanSealed ? x.Count : 0) == 2, "zwei Dosen in der Truhe", 60);
        Assert.Equal(0, g.Server.ContainerSlotsForTest(at.Offset(0, -2, 0)).Count(x => !x.IsEmpty && x.Id != PreserveIds.CanSealed), "sonst nichts");

        // Trichter über dem Druckkessel füllt, der darunter... steht im Feuer; darum nur das Füllen
        var fire = g.P(-3, 1, 0);
        g.Set((fire.Offset(0, -1, 0), BlockIds.Stone), (fire, BlockIds.Campfire), (fire.Offset(0, 1, 0), PreserveIds.Cooker), (fire.Offset(0, 2, 0), BlockIds.Hopper));
        g.Server.PutInContainerForTest(fire.Offset(0, 2, 0), 0, Jar(PreserveIds.CanSealed, CanState.Raw, Berries).WithCount(5));
        g.Wait(() => g.Server.KettleForTest(fire.Offset(0, 1, 0)) is { } k && k.Slots.Sum(x => x.IsEmpty ? 0 : x.Count) == 5 && k.Slots[0].Count == 4, "fünf Dosen im Kessel, vier auf dem ersten Platz", 30);
    }

    /// <summary>Kessel und Gläser überstehen das Speichern; Stillstand und Keller rechnen wie bei anderem Essen.</summary>
    [Test]
    public static void KettleSurvivesARestart()
    {
        string dir = MechanicsTests.TempDir();
        BlockPos kettle = default;
        using (var server = new GameServer(MechanicsTests.Options(dir)))
        {
            server.Start();
            using var anna = Selfcraft.Core.Client.GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => anna.Poll(_ => { });
            kettle = MechanicsTests.Area(anna, Pump).Offset(2, 1, 2);
            server.SetBlocks((kettle.Offset(0, -2, 0), BlockIds.Stone), (kettle.Offset(0, -1, 0), BlockIds.CampfireLit), (kettle, PreserveIds.Bath));
            Assert.Eventually(() => anna.World.GetBlock(kettle) == PreserveIds.Bath, Pump, "steht");
            server.PutInContainerForTest(kettle.Offset(0, -1, 0), ContainerRules.FuelSlot, S(ItemIds.Firewood, 32));
            server.SetKettleForTest(kettle, 8, Canning.Labeled(Jar(PreserveIds.JarClosed, CanState.Raw, ItemIds.RawMeat, ItemIds.RawMeat, ItemIds.RawMeat, ItemIds.RawMeat)));
            server.AdvanceKettleForTest(kettle, Kettles.HeatSeconds + 50);
            Assert.True(server.KettleForTest(kettle)!.Value.Heat >= 1, "es kocht");
        }
        using (var server = new GameServer(MechanicsTests.Options(dir)))
        {
            server.Start();
            using var anna = Selfcraft.Core.Client.GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => anna.Poll(_ => { });
            Assert.Eventually(() => anna.World.HasChunk(kettle.Chunk) && server.KettleForTest(kettle) is not null, Pump, "wieder da");
            var k = server.KettleForTest(kettle)!.Value;
            Assert.True(k.Liters == 8 && Canning.IsLabeled(k.Slots[0]) && Canning.StateOf(k.Slots[0]) == CanState.Raw, "Wasser und Glas");
            server.AdvanceKettleForTest(kettle, 75);
            Assert.Equal(CanState.Good, Canning.StateOf(server.KettleForTest(kettle)!.Value.Slots[0]), "die Kochzeit zählt weiter");
        }
    }

    // ---------------- Blechbecher ----------------

    [Test]
    public static void TinCupStaysTin()
    {
        var beer = new ItemStack(ItemIds.CupBeer, 1, 9);
        var full = TinCups.Like(S(PreserveIds.TinCup), beer);
        Assert.True(full.Id == ItemIds.CupBeer && full.Hue == TinCups.Mark && full.Data == 9 && !full.SameKind(beer), "dasselbe Bier im Blech");
        Assert.Equal(beer, TinCups.Like(S(ItemIds.Cup), beer), "der Tonbecher bleibt Ton");
        Assert.Equal(PreserveIds.TinCup, TinCups.Like(full, S(ItemIds.Cup)).Id, "leer getrunken");
        Assert.True(HeldLook.Of(full).Hue == TinCups.Mark && Models.Item(full, null).VertexCount != Models.Item(beer, null).VertexCount, "man sieht es");
        Assert.True(Cookware.Of(full) is null && Clays.HueOf(full) == ClayHue.Plain, "weder Topf noch Farbe");

        using var rig = new Rig();
        var barrel = rig.At(2);
        rig.Build((barrel, BlockIds.Barrel));
        rig.Server.PutInContainerForTest(barrel, Barrels.LiquidSlot, S(ItemIds.BeerLiquid, 5));
        rig.Use(barrel, S(PreserveIds.TinCup));
        Assert.Eventually(() => TinCups.IsFull(rig.Client.Inventory[0]), rig.Pump, "am Fass gefüllt");
        rig.Client.Eat();
        Assert.Eventually(() => rig.Client.Inventory.CountOf(PreserveIds.TinCup) == 1, rig.Pump, "ausgetrunken, der Blechbecher ist wieder da");
        Assert.Equal(0, rig.Client.Inventory.CountOf(ItemIds.Cup), "kein Tonbecher");
    }
}
