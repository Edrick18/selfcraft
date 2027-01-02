using Selfcraft.Core.Gen;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Alle Pilze aus der Tabelle (<see cref="Mushrooms"/>) als Gegenstand und Zutat, in der Welt und auf dem Server.</summary>
public static class MushroomTests
{
    private static Mushroom Kind(string key) => Mushrooms.All.Single(m => m.Key == key);

    private static IEnumerable<ushort> Sides(Mushroom m) => Enumerable.Range(m.Id, m.OnTrunk ? 4 : 1).Select(i => (ushort)i);

    // ---------------- in der Hand und im Topf ----------------

    [Test]
    public static void EveryKindIsPickedByHandAndEaten()
    {
        foreach (var m in Mushrooms.All)
        {
            var item = ItemRegistry.Get(m.Id);
            Assert.True(item.Name == m.Name && item.Food is { Satiety: 80, Group: FoodGroup.Vegetable } && Farming.Perish(m.Id) == (432, 72, 1), $"{m.Name}: Gemüse, das fast drei Wochen hält");
            foreach (ushort id in Sides(m))
            {
                var def = BlockRegistry.Get(id);
                Assert.True(def.Render == RenderKind.Plant && !def.Solid && def.NeedsSupport != m.OnTrunk, $"{m.Name}: steht am Boden oder hält sich am Stamm");
                var drops = BlockDrops.Roll(id, null, new Random(1));
                Assert.True(drops is [{ Count: 1 }] && drops[0].Id == m.Id, $"{m.Name}: gibt immer genau einen, von jeder Seite denselben");
                Assert.Equal(m.OnTrunk ? (ushort)0 : m.Id, Decor.PlantOf(id), $"{m.Key}: vom Boden passt er in den Blumentopf, vom Stamm nicht");
                Assert.Equal(id == m.Id, ItemCatalog.Listed.Any(d => d.Id == id), $"{m.Name}: steht einmal im Nachschlagewerk");
            }
            Assert.True(ItemCatalog.OtherUses(m.Id).Length > 0 && ItemCatalog.Source(m.Id).Length > 0, $"{m.Name}: das Lexikon sagt, wozu und woher");
        }
    }

    [Test]
    public static void TheNameWarnsOnceItIsInTheHand()
    {
        var truth = ShroomLore.Of(7);
        using var here = ShroomLore.Enter(truth); // wer schon alle gegessen hat
        foreach (var m in Mushrooms.All)
        {
            var effect = truth.Effect(m)!.Value;
            string text = ItemRegistry.Describe(new ItemStack(m.Id, 1), 0);
            Assert.Equal(effect.Toxic, text.Contains("giftig"), $"{m.Name}: {text}");
            Assert.Equal(!effect.Toxic && effect.Heady, text.Contains("berauscht"), $"{m.Name}: {text}");
            foreach (ushort id in Sides(m)) Assert.True(!BlockRegistry.Get(id).Name.Contains("giftig"), $"{m.Name}: am Boden verrät der Name nichts");
        }
        Assert.True(Mushrooms.All.Count(m => truth.Effect(m)!.Value.Toxic) == 14 && Mushrooms.All.Count(m => truth.Effect(m) is { Toxic: false, Heady: true }) == 4, "14 giftige, vier berauschen nur");
    }

    [Test]
    public static void EveryKindGoesIntoThePotWithItsPoison()
    {
        var truth = ShroomLore.Of(7);
        using var here = ShroomLore.Enter(truth);
        foreach (var m in Mushrooms.All)
        {
            var stew = Cooking.Evaluate([new(m.Id, 2), new(m.Id, 2), new(ItemIds.Carrot, 2)]);
            Assert.True(stew is { Meal: MealKind.VegetableStew, Servings: 2 }, $"{m.Name}: gibt einen Eintopf");
            var bowl = new ItemStack(Cooking.BowlMeal(MealKind.VegetableStew), 1, 8000, stew.Mix);
            Assert.True(Cooking.DishName(bowl).Contains(m.With) && Cooking.NourishmentOf(bowl).Satiety == 2 * StuffItems.MushroomInPot + 150, Cooking.DishName(bowl));
            var (one, two) = (truth.Effect(m)!.Value, Cooking.Effect(bowl, truth));
            Assert.True(Math.Abs(two.Harm - 2 * one.Harm) < 0.001 && Math.Abs(two.High - 2 * one.High) < 0.001 && Cooking.Effect(new ItemStack(m.Id, 1), truth) == one, $"{m.Name}: Kochen nimmt nichts davon weg");
        }
        using var table = ShroomLore.Enter(ShroomLoreTests.AsInTable);
        Assert.True(Kind("death_cap").With == "Grünem Knollenblätterpilz" && Kind("fools_conecap").With == "Runzeligem Samthäubchen" && Kind("pink_bonnet").With == "Rosa Helmling" && Kind("bolete").With == "Steinpilz", "der Name nach „mit“");
    }

    /// <summary>Die Zahl der Mischung steckt in Spielständen: Bei den ersten 63 Zutaten muss sie bleiben, wie sie immer war.</summary>
    [Test]
    public static void OldMixesKeepTheirNumbers()
    {
        foreach (var (mix, parts) in new (int, ushort[])[]
                 {
                     (20, [ItemIds.Berries]), (16577, [ItemIds.Onion, ItemIds.RawMeat, ItemIds.Carrot]),
                     (158083, [StuffItems.Porcino, ItemIds.Carrot, StuffItems.Porcino]), (162243, [StuffItems.FlyAgaric, StuffItems.FlyAgaric, ItemIds.Carrot]),
                     (10360006, [StuffItems.FlyAgaric, ItemIds.Cabbage, ItemIds.RawMussel, ItemIds.Egg]),
                 })
        {
            Assert.Equal(mix, Cooking.Mix(parts), "dieselbe Zahl wie in alten Spielständen");
            Assert.Equal(string.Join(",", parts.Order()), string.Join(",", Cooking.Ingredients(mix).Order()), "und dieselben Zutaten zurück");
        }
        // von jetzt an stehen auch die neuen in Spielständen
        foreach (var (mix, codes) in new (int, int[])[]
                 { (16777215, [63, 63, 63, 63]), (66, [64]), (45122, [1, 3, 64]), (11141190, [63, 64]), (15454811, [3, 39, 83]), (15867518, [117, 117, 117, 117]) })
            Assert.Equal(mix, Cooking.PackMix(codes), $"Mischung {string.Join(" ", codes)}");
        using var table = ShroomLore.Enter(ShroomLoreTests.AsInTable);
        Assert.True(Cooking.PantryNames[37] == "Steinpilz" && Cooking.PantryNames[81] == Mushrooms.All[^1].With, "die Pilze stehen in der Vorratsliste an ihrem Platz");
    }

    [Test]
    public static void EveryIngredientComesBackOut()
    {
        for (int code = 1; code <= Cooking.PantryNames.Count; code++)
        {
            string name = Cooking.PantryNames[code - 1];
            Assert.True(Cooking.UnpackMix(Cooking.PackMix([code])).SequenceEqual([code]), $"{name}: allein");
            Assert.True(Cooking.UnpackMix(Cooking.PackMix([code, 1, code, 83])).SequenceEqual(new[] { 1, code, code, 83 }.Order()), $"{name}: zweimal, mit Altem und Neuem dabei");
        }
        foreach (ushort id in ItemRegistry.All.Select(d => d.Id).Where(id => Cooking.Value(id) is not null))
            Assert.True(Cooking.Ingredients(Cooking.Mix([id])) is [var back] && back == (Breads.IsFlour(id) ? ItemIds.Flour : MeadowItems.InPot(BerryItems.InFood(id))), $"{ItemRegistry.Get(id).Name}: als Gegenstand hinein und heraus"); // Beeren zählen im Topf alle als „Beeren“, Mehl als Mehl
    }

    /// <summary>Volle Töpfe und Schüsseln mit mehreren neuen Zutaten: beim Spieler (Netz), in seinem Spielstand und in einem Tongefäß der Welt.</summary>
    [Test]
    public static void FullPotsSurviveTheNetworkAndSaving()
    {
        ushort[][] recipes =
        [
            [Kind("chanterelle").Id, Kind("morel").Id, Kind("shiitake").Id, Kind("oyster").Id],
            [Kind("funeral_bell").Id, Kind("death_cap").Id, Kind("funeral_bell").Id, ItemIds.RawMeat],
            [Kind("pink_oyster").Id, ItemIds.Carrot, Kind("puffball").Id, ItemIds.RawMussel],
            [StuffItems.Porcino, StuffItems.FlyAgaric, ItemIds.Onion, ItemIds.Cabbage], // nur alte
        ];
        ItemStack[] full = [.. recipes.SelectMany((r, i) => new[]
        {
            new ItemStack(Cooking.PotMeal(i == 1 ? MealKind.MeatStew : MealKind.VegetableStew), 1, 6, Cooking.Mix(r)),
            new ItemStack(Cooking.BowlMeal(i == 1 ? MealKind.MeatStew : MealKind.VegetableStew), 1, 0, Cooking.Mix(r) | Sandwiches.BreadFlag),
        })];
        void Same(ItemStack got, int i, string where)
        {
            Assert.True(got.Id == full[i].Id && got.Extra == full[i].Extra, $"{where}: Gericht {i} unverändert");
            Assert.Equal(string.Join(",", recipes[i / 2].Order()), string.Join(",", Cooking.Ingredients(got.Extra).Order()), $"{where}: dieselben Zutaten in Gericht {i}");
            Assert.Equal(Cooking.DishName(full[i]), Cooking.DishName(got), $"{where}: derselbe Name");
            Assert.True(Cooking.Shrooms(got).SequenceEqual(Cooking.Shrooms(full[i])), $"{where}: dieselben Pilze");
        }

        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos vessel = default;
            for (int round = 0; round < 2; round++)
            {
                using var server = new GameServer(MechanicsTests.Options(dir));
                server.Start();
                using var anna = GameClientOf(server, out var o);
                if (round == 0)
                {
                    vessel = o;
                    server.SetBlocks((o.Offset(0, -1, 0), BlockIds.Stone), (o, BlockIds.Vessel));
                    server.ClearInventoryForTest("Anna");
                    for (int i = 0; i < full.Length; i++)
                    {
                        server.SetSlotForTest("Anna", i, full[i]);
                        server.PutInContainerForTest(vessel, i, full[i]);
                    }
                }
                Assert.Eventually(() => full.Select((f, i) => anna.Inventory[i].Id == f.Id).All(there => there), () => anna.Poll(_ => { }), "beim Spieler angekommen");
                var stored = server.ContainerSlotsForTest(vessel);
                for (int i = 0; i < full.Length; i++)
                {
                    Same(anna.Inventory[i], i, round == 0 ? "über das Netz" : "nach dem Laden beim Spieler");
                    Same(stored[i], i, round == 0 ? "im Tongefäß" : "nach dem Laden im Tongefäß");
                }
            }
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }

    [Test]
    public static void EveryMixHasItsOwnNumber()
    {
        int room = Cooking.PantryRoom;
        Assert.True(Cooking.PantryNames.Count <= room, $"{Cooking.PantryNames.Count} Zutaten finden Platz");
        var taken = new System.Collections.BitArray(1 << 24);
        // alle Mischungen aus leeren Feldern und den Rändern vollständig, von den übrigen jede siebzehnte
        int[] edges = [0, 1, 2, 3, 31, 32, 61, 62, 63, 64, 65, 66, 90, room - 2, room - 1, room];
        long number = 0;
        for (int a = 0; a <= room; a++)
        for (int b = a; b <= room; b++)
        for (int c = b; c <= room; c++)
        for (int d = c; d <= room; d++)
        {
            if (number++ % 17 != 0 && !(edges.Contains(a) && edges.Contains(b) && edges.Contains(c) && edges.Contains(d))) continue;
            int mix = Cooking.PackMix([d, b, a, c]);
            if (mix < 0 || mix >= 1 << 24 || taken[mix]) Assert.True(false, $"{a} {b} {c} {d}: {mix} passt nicht in 24 Bits oder ist schon vergeben");
            taken[mix] = true;
            // Brot, gegessene Bissen und Rührei stehen darüber und stören nicht
            var back = Cooking.UnpackMix(mix | 1 << 30 | 31 << 25 | Sandwiches.BreadFlag);
            int empty = 4 - back.Count;
            if (Part(0) != a || Part(1) != b || Part(2) != c || Part(3) != d) Assert.True(false, $"{a} {b} {c} {d}: zurück kommt {string.Join(" ", back)}");
            int Part(int i) => i < empty ? 0 : back[i - empty];
        }
    }

    [Test]
    public static void OneLexiconPageHoldsThemAll()
    {
        var page = Lexicon.Pages.Single(p => p.Id == "guide:pilze");
        string text = string.Join("\n", page.Parts.SelectMany(p => p.Lines));
        foreach (var m in Mushrooms.All)
        {
            Assert.True(page.About.Contains(m.Id) && text.Contains(m.Name + "|"), $"{m.Name}: steht in der Tabelle");
            Assert.True(Lexicon.Guides.Count(p => p.About.Contains(m.Id)) == 1, $"{m.Name}: steht nur auf dieser Anleitung");
        }
    }

    // ---------------- in der Welt ----------------

    private static TerrainGenerator Gen(double mean = 9) => new(4711) { MeanTemperature = (_, _) => mean };

    /// <summary>Stellen einer Gegend mit Wäldern, bis genug beisammen sind.</summary>
    private static List<WildMycelium> Sites(TerrainGenerator gen, int want, Func<WildMycelium, bool> fits)
    {
        var found = new List<WildMycelium>();
        int x0 = (gen.Start?.X ?? 0) >> 5, z0 = (gen.Start?.Z ?? 0) >> 5;
        for (int ring = 0; ring < 48 && found.Count < want; ring++)
        for (int cz = -ring; cz <= ring; cz++)
        for (int cx = -ring; cx <= ring; cx++)
            if (Math.Max(Math.Abs(cx), Math.Abs(cz)) == ring) found.AddRange(gen.MyceliaIn(x0 + cx, z0 + cz).Where(fits));
        return found;
    }

    /// <summary>Die Suche nach Baumpilzen baut nur Bäume, an deren Fuß Holz neben dem Stamm sein kann. Sagt der Fuß zu wenig, fehlen dort Pilze, ohne dass es jemand merkt.</summary>
    [Test]
    public static void TheFootOfATreeHidesNothing()
    {
        var hills = new Func<int, int, int>?[] { null, (x, _) => x / 2, (x, z) => -(x + z) / 3, (x, z) => (int)(Hashing.Unit(5, x, 0, z) * 3) - 1, (x, z) => x > 1 ? Trees.NoGround : z };
        int beside = 0, clear = 0;
        foreach (var kind in Enum.GetValues<TreeKind>())
            for (int i = 0; i < 400; i++)
            {
                var plan = new TreePlan(kind, Hashing.Unit(7, i, (int)kind, 0), Hashing.Hash(8, i, (int)kind, 0));
                var foot = Trees.FootOf(plan);
                foreach (var hill in hills)
                    foreach (var (dx, dy, dz, id) in Trees.Shape(plan, (x, y, z) => Hashing.Unit(i, x, y + 40, z), hill))
                    {
                        if (dy is < 0 or > 7) continue;
                        if (Trees.IsLog(id) && dy < 5 && (dx, dz) != (0, 0)) beside++;
                        Assert.True(!Trees.IsLog(id) || foot.MayBeWood(dx, dy, dz), $"{kind} {i}: Holz bei {dx} {dy} {dz}, der Fuß weiß nichts davon ({foot.Width} breit, Äste ab {foot.Limbs})");
                        Assert.True(!foot.IsClear(dx, dy, dz), $"{kind} {i}: bei {dx} {dy} {dz} ist etwas, der Fuß hält die Stelle für frei (Laub ab {foot.Leaves})");
                    }
                if (foot.IsClear(1, 1, 1)) clear++;
            }
        Assert.True(beside > 1000 && clear > 1000, $"der Vergleich sieht beides: Holz neben dem Stamm ({beside}) und Bäume, bei denen unten frei ist ({clear})");
    }

    /// <summary>Ein Chunk fragt seine Nachbarn nur nach den Vierteln an seinem Rand; kein Pilz darf weiter von seinem Myzel stehen, sonst wäre er am Rand abgeschnitten.</summary>
    [Test]
    public static void QuartersReachEveryFruit()
    {
        var gen = Gen();
        int across = 0;
        foreach (var s in Sites(gen, 200, _ => true))
            for (long roll = 0; roll < 20; roll++)
                foreach (var (pos, _) in s.Places(roll))
                {
                    var spot = (s.Pos.X >> 5, s.Pos.Z >> 5, TerrainGenerator.ShroomQuarter(s.Pos));
                    if ((pos.X >> 5, pos.Z >> 5) != (spot.Item1, spot.Item2)) across++;
                    Assert.True(TerrainGenerator.ShroomQuarters(pos.X >> 5, pos.Z >> 5).Contains(spot), $"{s.Kind.Name}: Pilz bei {pos}, Myzel bei {s.Pos}");
                }
        Assert.True(across > 20, $"manche stehen jenseits der Grenze ({across})");
        Assert.Equal(16, TerrainGenerator.ShroomQuarters(3, 4).Distinct().Count(), "vier eigene Viertel und zwölf ringsum");
    }

    [Test]
    public static void WildSpotsFollowTheTable()
    {
        foreach (double mean in new[] { -8.0, 9, 22 })
        {
            var gen = Gen(mean);
            var sites = Sites(gen, 200, _ => true);
            Assert.True(sites.Count >= 20, $"bei {mean} °C gibt es Pilze ({sites.Count})");
            Assert.Equal(sites.Count, sites.Select(s => s.Pos).Distinct().Count(), "je Block nur ein Myzel");
            foreach (var s in sites)
            {
                double warmth = mean - Climate.HeightCooling(s.Pos.Y + 1);
                Assert.True(s.Kind.OnTrunk || warmth >= s.Kind.MinT && warmth <= s.Kind.MaxT, $"{s.Kind.Name}: nicht in seinem Klima ({warmth:0.0} °C)");
                Assert.True(gen.ShroomSpread(s.Kind, s.Pos.X, s.Pos.Z) > 0 || s.Kind.OnTrunk, $"{s.Kind.Name}: nur in den Flecken seiner Karte");
                Assert.True(!Mycelium.StartsBare(4711, s.Kind) || s.Fruits.Count == 0, $"{s.Kind.Name}: fängt ohne Früchte an");
            }
        }
    }

    /// <summary>Was im Nachschlagewerk steht, wächst auch irgendwo: Für jede Art gibt es Plätze, an denen Klima, Boden und Baum passen, auch für die ganz seltenen und die aus den Tropen.</summary>
    [Test]
    public static void EveryKindHasSomewhereToGrow()
    {
        const int home = WorldConstants.WorldCenter;
        var gen = new TerrainGenerator(4711) { MeanTemperature = new Climate(4711, new WorldSettings(), home).MeanTemperature };
        var open = Mushrooms.All.ToList();
        foreach (double mean in new[] { 9.0, 24 })
        {
            // so weit nach Norden oder Süden, bis es so warm ist
            int from = home + Enumerable.Range(0, 400).SelectMany(i => new[] { i * 256, -i * 256 }).First(d => Math.Abs(gen.MeanTemperature!(home, home + d) - mean) < 1);
            for (int ring = 0; ring < 24 && open.Count > 0; ring++)
            for (int i = -ring; i <= ring; i++)
            foreach (var (dx, dz) in new[] { (i, -ring), (i, ring), (-ring, i), (ring, i) })
                open.RemoveAll(kind => gen.ShroomSuitsForTest(kind, home + dx * 640, from + dz * 640));
        }
        Assert.True(open.Count == 0, $"nirgends ein Platz für {string.Join(", ", open.Select(m => m.Key))}");
    }

    /// <summary>
    /// Wo Platz ist (Luft, zu Beginn für die am Boden auch hohes Gras), steht der Pilz; das gilt ohne Ausnahme. Die anderen fallen aus wie im Vorbild: Dort weicht nur, was einen Wert <c>replaceable</c> ab 6000 hat,
    /// und Farn, Blumen, Sträucher (3000), Stämme und Findlinge haben weniger. Einzige Abweichung sind Weinreben, lose Stöcke und Steine (dort 6000 und 6500): Bei uns bleiben sie, damit sich sonst
    /// kein Block der Welt ändert. Das Unterholz deckt gut ein Fünftel der Plätze zu; die Grenze bei der Hälfte fängt nur ab, dass etwas im Weg steht, was da nicht hingehört.
    /// </summary>
    [Test]
    public static void ChunksHoldTheFirstMushroomsInAnyOrder()
    {
        var gen = Gen();
        var ground = Sites(gen, 12, s => !s.Kind.OnTrunk && s.Fruits.Count > 0);
        var trunk = Sites(gen, 4, s => s.Kind.OnTrunk && s.Fruits.Count > 0);
        Assert.True(ground.Count >= 6 && trunk.Count >= 1, $"Stellen gefunden ({ground.Count} am Boden, {trunk.Count} am Stamm)");
        ChunkPos[] all = [.. ground.Take(30).Concat(trunk.Take(8)).SelectMany(s => s.Fruits.Select(f => f.Pos).Append(s.Pos)).Select(p => p.Chunk).Distinct()];
        var other = Gen();
        var backwards = all.Reverse().ToDictionary(p => p, other.Generate);
        int standing = 0, blocked = 0;
        var instead = new List<string>();
        foreach (var pos in all)
        {
            var chunk = gen.Generate(pos);
            var expected = new Dictionary<BlockPos, ushort>();
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
                foreach (var s in gen.MyceliaIn(pos.X + dx, pos.Z + dz))
                foreach (var f in s.Fruits) expected.TryAdd(f.Pos, (ushort)(s.Kind.Id + f.Side));
            var o = pos.Origin;
            for (int y = 0; y < WorldConstants.ChunkSize; y++)
            for (int z = 0; z < WorldConstants.ChunkSize; z++)
            for (int x = 0; x < WorldConstants.ChunkSize; x++)
            {
                ushort id = chunk.Get(x, y, z);
                Assert.Equal(id, backwards[pos].Get(x, y, z), $"{pos} {x} {y} {z}: in jeder Reihenfolge gleich");
                bool here = expected.TryGetValue(o.Offset(x, y, z), out ushort shroom);
                if (Mushrooms.Is(id)) Assert.True(here && shroom == id, $"{pos} {x} {y} {z}: jeder Pilz gehört zu einer Stelle");
                if (!here) continue;
                if (id == shroom) standing++;
                else
                {
                    blocked++;
                    instead.Add(BlockRegistry.Get(id).Name);
                    bool side = Mushrooms.Of(shroom)!.OnTrunk; // Baumpilze verdrängen auch zu Beginn kein Gras
                    Assert.True(id != BlockIds.Air && (id != BlockIds.TallGrass || side), $"{pos} {x} {y} {z}: wo Platz ist, steht er");
                    Assert.True(id == BlockIds.TallGrass || BlockRegistry.Get(id) is { Material: BlockMaterial.Plant, Solid: false } || id is >= BlockIds.Flower0 and < BlockIds.Flower0 + BlockIds.FlowerKinds || id is BlockIds.Fern or BlockIds.Shrub || Trees.IsLog(id) || Trees.IsLeaves(id) || BlockRegistry.IsLoose(id) || BlockIds.IsErratic(id) || BlockIds.IsRubble(id) || BlockIds.IsFallenLog(id) || id is BlockIds.FallenBranch or BlockIds.GrapeVine or BlockIds.GrapeVineRipe, $"{BlockRegistry.Get(id).Name}: darf im Weg stehen");
                }
            }
        }
        Assert.True(standing > 20 && blocked < standing / 2, $"{standing} stehen, {blocked} hatten keinen Platz: {string.Join(", ", instead.CountBy(n => n).Select(n => $"{n.Value} {n.Key}"))}");
        foreach (var s in ground.Take(10).Concat(trunk.Take(4)))
        {
            ushort host = gen.Generate(s.Pos.Chunk).Get(s.Pos.X & 31, s.Pos.Y & 31, s.Pos.Z & 31);
            Assert.True(s.Kind.OnTrunk ? Trees.IsLog(host) && !WildStuffs.IsResinLog(host) : Mushrooms.Feeds(host), $"{s.Kind.Name} bei {s.Pos}: das Myzel sitzt in Erde oder Holz, nicht in {BlockRegistry.Get(host).Name}");
        }
    }

    // ---------------- auf dem Server ----------------

    /// <summary>Eine Wiese von 15 × 15 auf dem Bauplatz, darüber nichts.</summary>
    private static void Meadow(Rig rig)
    {
        var parts = new List<(BlockPos, ushort)>();
        for (int z = -7; z <= 7; z++)
        for (int x = -7; x <= 7; x++)
        {
            parts.Add((rig.At(x, -1, z), Soil.Grass(Soil.DefaultTier)));
            for (int y = 0; y <= 7; y++) parts.Add((rig.At(x, y, z), BlockIds.Air));
        }
        rig.Build([.. parts]);
    }

    private static List<BlockPos> Standing(Rig rig, Mushroom kind)
    {
        var found = new List<BlockPos>();
        for (int y = -2; y <= 8; y++)
        for (int z = -8; z <= 8; z++)
        for (int x = -8; x <= 8; x++)
            if (Mushrooms.Of(rig.Block(rig.At(x, y, z))) == kind) found.Add(rig.At(x, y, z));
        return found;
    }

    /// <summary>Der Spieler sieht so viele, wie der Server an der Stelle bei <paramref name="x"/> führt: Die Blöcke kommen nicht alle auf einmal an.</summary>
    private static bool AllShown(Rig rig, Mushroom kind, int least, int x = 0) =>
        Standing(rig, kind).Count is var seen && seen >= least && seen == rig.Server.MyceliaForTest(rig.At(x), 0).Sum(m => m.Fruits.Length);

    [Test]
    public static void ASpotBearsRestsAndBearsAgain()
    {
        using var rig = new Rig();
        rig.Server.AirTemperatureForTest = 15;
        Meadow(rig);
        var kind = Kind("chanterelle");
        rig.Server.PlantMyceliumForTest(kind.Id, rig.At(0, -1), MyceliumHost.Ground);
        rig.Server.PassDaysForTest(60);
        rig.Server.TendMyceliaForTest();
        Assert.Eventually(() => AllShown(rig, kind, 2), rig.Pump, "nach der Ruhe stehen Pilze");
        var first = Standing(rig, kind);
        Assert.True(first.Count <= 12 && first.All(p => Mushrooms.Feeds(rig.Block(p.Offset(0, -1, 0)))), "auf dem Boden ringsum");

        // Gepflückt: erst nach dem letzten ruht es
        rig.Server.ClearInventoryForTest("Anna");
        rig.Server.SetBlocks([.. first.Skip(1).Select(p => (p, BlockIds.Air))]);
        rig.Stand();
        rig.Server.PassDaysForTest(8);
        rig.Server.TendMyceliaForTest();
        Assert.Eventually(() => Standing(rig, kind).Count == 1, rig.Pump, "der eine steht noch");
        rig.Server.SetBlocks((first[0], BlockIds.Air));
        rig.Server.TendMyceliaForTest();
        rig.Server.PassDaysForTest(9);
        rig.Server.TendMyceliaForTest();
        Assert.True(rig.Settled(kind.Id) == 0 && Standing(rig, kind).Count == 0, "neun Tage sind zu kurz");
        rig.Server.PassDaysForTest(12);
        rig.Server.TendMyceliaForTest();
        Assert.Eventually(() => AllShown(rig, kind, 1), rig.Pump, "nach der Ruhe wachsen neue");
        Assert.True(!Standing(rig, kind).SequenceEqual(first), "nicht genau an denselben Plätzen");

        // Frost
        rig.Server.AirTemperatureForTest = -3;
        rig.Server.TendMyceliaForTest();
        Assert.Eventually(() => Standing(rig, kind).Count == 0, rig.Pump, "unter null vergehen sie");
        rig.Server.PassDaysForTest(40);
        rig.Server.TendMyceliaForTest();
        Assert.True(rig.Settled(kind.Id) == 0 && Standing(rig, kind).Count == 0, "im Winter ruht das Myzel nicht aus");
        rig.Server.AirTemperatureForTest = 15;
        rig.Server.PassDaysForTest(22);
        rig.Server.TendMyceliaForTest();
        Assert.Eventually(() => AllShown(rig, kind, 1), rig.Pump, "im Frühling geht es weiter");

        // Umgegraben: für immer vorbei, auch wenn der Boden wieder zu ist
        var left = Standing(rig, kind);
        rig.Server.SetBlocks((rig.At(0, -1), BlockIds.Air));
        rig.Server.SetBlocks((rig.At(0, -1), Soil.Grass(Soil.DefaultTier)));
        rig.Server.SetBlocks([.. left.Select(p => (p, BlockIds.Air))]);
        rig.Server.PassDaysForTest(45);
        rig.Server.TendMyceliaForTest();
        Assert.True(rig.Settled(kind.Id) == 0 && Standing(rig, kind).Count == 0, "das Myzel ist tot");
    }

    /// <summary>
    /// Hohes Gras weicht den Pilzen nur zu Beginn der Welt, wie im Vorbild. Spätere Schübe kommen allein in Luft, und was vergeht, hinterlässt sie: Sonst wäre das Gras um jede Stelle mit den
    /// Jahren weg.
    /// </summary>
    [Test]
    public static void TallGrassStaysOverTheYears()
    {
        using var rig = new Rig();
        rig.Server.AirTemperatureForTest = 15;
        Meadow(rig);
        BlockPos[] grass = [.. Enumerable.Range(0, 225).Where(i => i % 3 != 0).Select(i => rig.At(i % 15 - 7, 0, i / 15 - 7))];
        rig.Build([.. grass.Select(p => (p, BlockIds.TallGrass))]);
        var kind = Kind("chanterelle");
        rig.Server.PlantMyceliumForTest(kind.Id, rig.At(0, -1), MyceliumHost.Ground);
        int flushes = 0, most = 0;
        for (int i = 0; i < 40; i++)
        {
            rig.Server.PassDaysForTest(10);
            rig.Server.TendMyceliaForTest();
            int now = rig.Server.MyceliaForTest(rig.At(0, -1), 0).Sum(m => m.Fruits.Length);
            if (now > 0) flushes++;
            most = Math.Max(most, now);
        }
        Assert.True(flushes >= 5 && most >= 1, $"es wächst zwischen dem Gras ({flushes} Mal gesehen, höchstens {most})");
        Assert.Eventually(() => AllShown(rig, kind, 0), rig.Pump, "der Spieler sieht dasselbe");
        Assert.True(grass.All(p => rig.Block(p) == BlockIds.TallGrass), "kein Halm ist einem Pilz gewichen");
    }

    /// <summary>
    /// Zwei gleiche Welten: In der einen ist jemand die ganze Zeit dabei und baut daneben, in der anderen kommt erst am Schluss jemand vorbei. Beide zeigen dieselben Pilze, und
    /// gespeichert ist davon nichts, bis jemand einen pflückt.
    /// </summary>
    [Test]
    public static void UntouchedSpotsNeedNoMemory()
    {
        string watched = MechanicsTests.TempDir(), lonely = MechanicsTests.TempDir();
        try
        {
            WildMycelium[] spots;
            ChunkPos[] chunks;
            // steht im Spiel gerade: Stelle → Art, in diesen Chunks
            Dictionary<BlockPos, ushort> Standing(GameServer server)
            {
                var found = new Dictionary<BlockPos, ushort>();
                foreach (var pos in chunks)
                {
                    var chunk = server.ChunkForTest(pos).Chunk;
                    for (int y = 0; y < WorldConstants.ChunkSize; y++)
                    for (int z = 0; z < WorldConstants.ChunkSize; z++)
                    for (int x = 0; x < WorldConstants.ChunkSize; x++)
                        if (Mushrooms.Is(chunk.Get(x, y, z))) found[pos.Origin.Offset(x, y, z)] = chunk.Get(x, y, z);
                }
                return found;
            }
            void Load(GameServer server)
            {
                // Wer in diesen Chunks Pilze hat, sitzt höchstens eine Säule daneben, und eine Stelle ruht, solange nicht auch deren Nachbarn geladen sind
                var near = chunks.SelectMany(c => Enumerable.Range(-2, 5).SelectMany(dx => Enumerable.Range(-2, 5).Select(dz => (X: c.X + dx, Z: c.Z + dz)))).Distinct();
                foreach (var (x, z) in near) server.ChunkForTest(new ChunkPos(x, 0, z));
            }
            // In einem Takt: Hier ist niemand, und was der Server zwischen Laden und Ansehen wieder fortlegte, fehlte den Stellen daneben
            void Tend(GameServer server) => server.HoldForTest(() =>
            {
                Load(server);
                server.TendMyceliaForTest();
            });
            static string List(Dictionary<BlockPos, ushort> found) => string.Join(" ", found.OrderBy(f => (f.Key.X, f.Key.Y, f.Key.Z)).Select(f => $"{f.Key.X}/{f.Key.Y}/{f.Key.Z}:{f.Value}"));

            string seen;
            using (var server = new GameServer(MechanicsTests.Options(watched)))
            {
                server.Start();
                spots = [.. Sites(server.Generator, 6, s => s.Fruits.Count > 2).Take(6)];
                chunks = [.. spots.SelectMany(s => s.Fruits.Select(f => f.Pos).Append(s.Pos)).Select(p => p.Chunk).Distinct()];
                Tend(server);
                var first = Standing(server);
                Assert.True(spots.Length >= 3 && first.Count > 5, $"es stehen Pilze ({spots.Length} von {Sites(server.Generator, 6, _ => true).Count} Stellen, {first.Count} Pilze)");
                // hoch über einer Stelle baut jemand: Ihr Chunk wird gespeichert, die Pilze sind unberührt
                var tower = spots[0].Pos.Chunk.Origin.Offset(3, 31, 3);
                server.BuildForTest([(tower, BlockIds.Stone)]);
                for (int week = 0; week < 7; week++)
                {
                    server.PassDaysForTest(6);
                    Tend(server);
                }
                seen = List(Standing(server));
                Assert.True(seen != List(first), "inzwischen stehen andere");
                Assert.Equal(0, server.KeptMyceliaForTest(), "nichts davon muss gespeichert werden");
            }
            using (var server = new GameServer(MechanicsTests.Options(watched)))
            {
                server.Start();
                Assert.Equal(seen, List(Standing(server)), "nach dem Laden stehen dieselben da");
                server.PassDaysForTest(66); // niemand da; nach 108 Tagen ist ein Jahr um und wieder Mai
            }
            using (var server = new GameServer(MechanicsTests.Options(watched)))
            {
                server.Start();
                Load(server);
                var atOnce = Standing(server); // gleich beim Laden, noch hat der Server keine Stelle angesehen
                using var other = new GameServer(MechanicsTests.Options(lonely));
                other.Start();
                other.PassDaysForTest(108);
                // Am Boden stehen sie schon beim Laden; die am Stamm setzt erst der Server dazu, wenn er sieht, dass der Stamm noch steht
                static Dictionary<BlockPos, ushort> Ground(Dictionary<BlockPos, ushort> found) => found.Where(f => !Mushrooms.Of(f.Value)!.OnTrunk).ToDictionary(f => f.Key, f => f.Value);
                var there = Standing(other);
                Assert.True(there.Count > 5 && Ground(there).Count is > 0 and var some && some < there.Count, $"genug zum Vergleichen ({there.Count})");
                Assert.Equal(List(Ground(there)), List(Ground(atOnce)), "in der Welt, in der nie jemand war, stehen am Boden genau dieselben, auch im gespeicherten Chunk");
                Tend(server);
                Assert.Equal(List(there), List(Standing(server)), "und nach dem Ansehen auch am Stamm");

                // jemand pflückt: Nur diese eine Stelle steht jetzt im Spielstand, und nichts wächst gleich nach
                var picked = Standing(server).Keys.First();
                server.BuildForTest([(picked, BlockIds.Air)]);
                server.SetBlocks((picked, BlockIds.Air));
                Tend(server);
                Assert.Equal(1, server.KeptMyceliaForTest(), "eine Stelle gemerkt");
                Assert.True(!Standing(server).ContainsKey(picked), "gepflückt bleibt gepflückt");
            }
        }
        finally
        {
            foreach (string dir in new[] { watched, lonely })
                try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }

    /// <summary>
    /// Zwei Stellen dicht beieinander meinen manchmal denselben Platz. Wer ihn bekommt, darf nicht daran hängen, welche der Server zuerst ansieht: Sonst stünde dort nach dem Laden ein
    /// anderer Pilz als vorher.
    /// </summary>
    [Test]
    public static void ASharedPlaceGoesToTheSameSpotInAnyOrder()
    {
        Dictionary<BlockPos, ushort> After(int weeks, bool watched, bool backwards, ref ChunkPos[]? chunks)
        {
            string dir = MechanicsTests.TempDir();
            try
            {
                using var server = new GameServer(MechanicsTests.Options(dir));
                server.Start();
                chunks ??= [.. SharedPlaces(server.Generator, 8).Select(p => p.Chunk).Distinct()];
                var near = chunks.SelectMany(c => Enumerable.Range(-2, 5).SelectMany(dx => Enumerable.Range(-2, 5).Select(dz => (X: c.X + dx, Z: c.Z + dz)))).Distinct().ToArray();
                void Load() { foreach (var (x, z) in near) server.ChunkForTest(new ChunkPos(x, 0, z)); }
                if (!watched) server.PassDaysForTest(6 * weeks);
                else
                    server.HoldForTest(() => // in einem Takt: Sonst legt der Server, bei dem niemand ist, zwischendurch Land wieder fort
                    {
                        Load();
                        server.TendMyceliaForTest(backwards);
                        for (int week = 0; week < weeks; week++)
                        {
                            server.PassDaysForTest(6);
                            server.TendMyceliaForTest(backwards);
                        }
                    });
                var found = new Dictionary<BlockPos, ushort>();
                foreach (var pos in chunks)
                {
                    var chunk = server.ChunkForTest(pos).Chunk;
                    for (int y = 0; y < WorldConstants.ChunkSize; y++)
                    for (int z = 0; z < WorldConstants.ChunkSize; z++)
                    for (int x = 0; x < WorldConstants.ChunkSize; x++)
                        if (Mushrooms.Is(chunk.Get(x, y, z))) found[pos.Origin.Offset(x, y, z)] = chunk.Get(x, y, z);
                }
                return found;
            }
            finally
            {
                try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
            }
        }
        ChunkPos[]? chunks = null;
        foreach (int weeks in new[] { 3, 5, 7 })
        {
            var fresh = After(weeks, false, false, ref chunks);
            Assert.True(fresh.Count > 5, $"es stehen Pilze ({fresh.Count})");
            foreach (bool backwards in new[] { false, true })
            {
                var live = After(weeks, true, backwards, ref chunks);
                string other = string.Join(", ", live.Keys.Union(fresh.Keys).Where(p => live.GetValueOrDefault(p) != fresh.GetValueOrDefault(p)).Select(p => $"{p}: {live.GetValueOrDefault(p)} statt {fresh.GetValueOrDefault(p)}"));
                Assert.True(other.Length == 0, $"nach {weeks} mal sechs Tagen, {(backwards ? "rückwärts" : "vorwärts")} angesehen: {other}");
            }
        }
    }

    /// <summary>Plätze, die zwei Stellen in einem ihrer ersten Schübe meinen.</summary>
    private static List<BlockPos> SharedPlaces(TerrainGenerator gen, int want)
    {
        var owner = new Dictionary<BlockPos, BlockPos>();
        var shared = new List<BlockPos>();
        foreach (var site in Sites(gen, 400, _ => true))
            for (int flush = 0; flush < 4; flush++)
                foreach (var (pos, _) in site.Places(new Mycelium { Kind = site.Kind.Id, Pos = site.Pos, Flush = flush }.Roll(gen.Seed)))
                    if (!owner.TryAdd(pos, site.Pos) && owner[pos] != site.Pos && !shared.Contains(pos)) shared.Add(pos);
        Assert.True(shared.Count >= want, $"Stellen, die denselben Platz meinen ({shared.Count})");
        return shared[..want];
    }

    [Test]
    public static void PickingGivesOneAndFellingBringsThemDown()
    {
        using var rig = new Rig();
        rig.Server.AirTemperatureForTest = 15;
        Meadow(rig);
        var kind = Kind("sulphur_shelf");
        rig.Build([.. Enumerable.Range(0, 6).Select(y => (rig.At(2, y), BlockIds.Log))]);
        rig.Server.PlantMyceliumForTest(kind.Id, rig.At(2, 2), MyceliumHost.Trunk);
        rig.Server.PassDaysForTest(60);
        rig.Server.TendMyceliaForTest();
        Assert.Eventually(() => AllShown(rig, kind, 1, x: 2), rig.Pump, "am Stamm sitzen Pilze");
        var all = Standing(rig, kind);
        foreach (var p in all)
        {
            var (dx, dz) = Facings.Dir(Mushrooms.Side(rig.Block(p)));
            Assert.Equal(BlockIds.Log, rig.Block(p.Offset(dx, 0, dz)), "jeder an seinem Stück Stamm");
        }
        rig.Hold(ItemIds.FlintAxe, 1);
        rig.Client.RequestBreak(rig.At(2));
        Assert.Eventually(() => Enumerable.Range(0, 6).All(y => rig.Block(rig.At(2, y)) == BlockIds.Air), rig.Pump, "gefällt");
        Assert.Eventually(() => Standing(rig, kind).Count == 0 && rig.Total(kind.Id) == all.Count, rig.Pump, $"alle {all.Count} fallen als Gegenstand herunter");
        rig.Server.PassDaysForTest(50);
        rig.Server.TendMyceliaForTest();
        Assert.True(rig.Server.MyceliaForTest(rig.At(2), 0).Count == 0, "die Stelle ist weg");
    }

    // ---------------- der Stamm verschwindet ----------------

    /// <summary>Ein Stamm, so viele Blöcke hoch, rings um jedes Stück vier Baumpilze; Anna hat die Werkzeuge in den ersten Fächern. Ohne Myzel: Es geht um die, die schon sitzen.</summary>
    private static int Beset(Rig rig, Mushroom kind, ushort log, int high, params ushort[] tools)
    {
        Meadow(rig);
        rig.Build([.. Enumerable.Range(0, high).Select(y => (rig.At(2, y), log))]);
        var around = new List<(BlockPos, ushort)>();
        for (int i = 0; i < high * 4; i++)
        {
            var (dx, dz) = Facings.Dir(i % 4);
            around.Add((rig.At(2 - dx, i / 4, -dz), (ushort)(kind.Id + i % 4)));
        }
        rig.Build([.. around]);
        rig.Hold(tools[0], 1);
        for (int i = 1; i < tools.Length; i++) rig.Server.SetSlotForTest("Anna", i, new ItemStack(tools[i], 1));
        Assert.Eventually(() => tools.Select((t, i) => rig.Client.Inventory[i].Id == t).All(ok => ok), rig.Pump, "Werkzeug");
        return rig.Settled(kind.Id); // von vorhin liegt noch etwas da und wird vielleicht gerade aufgehoben
    }

    /// <summary>Alle liegen da, keiner fehlt, keiner ist doppelt, und keiner hängt mehr in der Luft.</summary>
    private static void AllFell(Rig rig, Mushroom kind, int before, int count, string how)
    {
        Assert.Eventually(() => Standing(rig, kind).Count == 0, rig.Pump, how + ": keiner hängt mehr da");
        Assert.Equal(count, rig.Settled(kind.Id) - before, how + ": so viele fallen herunter");
    }

    [Test]
    public static void WithTheAxeTheTrunkGoesAndItsShroomsFall()
    {
        using var rig = new Rig();
        rig.Server.AirTemperatureForTest = 15;
        var kind = Kind("sulphur_shelf");
        BlockPos at = rig.At(2);

        int before = Beset(rig, kind, BlockIds.Log, 4, ItemIds.FlintAxe);
        rig.Client.RequestBreak(at);
        AllFell(rig, kind, before, 16, "ein ganzer Baum");

        before = Beset(rig, kind, BlockIds.LogPlaced, 1, ItemIds.StoneAxe);
        rig.Client.RequestBreak(at);
        AllFell(rig, kind, before, 4, "ein einzelnes Stück");

        before = Beset(rig, kind, LaidLogs.Laid(BlockIds.Log, LaidLogs.AlongZ), 1, ItemIds.StoneAxe);
        Assert.Eventually(() => { rig.Client.Work(at); return rig.Block(at) == BlockIds.Air; }, rig.Pump, "Hieb um Hieb zu Feuerholz", timeoutMs: 30000);
        AllFell(rig, kind, before, 4, "zerhackt");

        before = Beset(rig, kind, BlockIds.Log, 2, ItemIds.StoneAxe);
        rig.Server.SetBlocks((at, BlockIds.Air), (rig.At(2, 1), BlockIds.Stone));
        Assert.Eventually(() => Standing(rig, kind) is { Count: 4 } left && left.All(p => p.Y == at.Y + 1), rig.Pump, "sonst irgendwie weg: Die daran fallen, an einem festen Block halten sie sich, gleich an welchem");
        Assert.Equal(4, rig.Settled(kind.Id) - before, "sonst irgendwie weg: so viele fallen herunter");
    }

    [Test]
    public static void ABurningTrunkLetsItsShroomsFall()
    {
        foreach (var m in Mushrooms.All) Assert.True(!Sides(m).Any(Blazes.Burnable), $"{m.Key}: Pilze brennen nicht");
        using var rig = new Rig();
        rig.Server.AirTemperatureForTest = 15;
        rig.Client.SendChat("/wetter klar");
        var kind = Kind("sulphur_shelf");
        BlockPos at = rig.At(2), morel = rig.At(3, 0, 1);
        int before = Beset(rig, kind, BlockIds.Log, 1, ItemIds.StoneAxe);
        rig.Build((morel, Kind("morel").Id), (rig.At(4, 0, 1), BlockIds.TallGrass));
        rig.Server.KindleForTest(rig.At(4, 0, 1));
        for (int i = 0; i < 20 && rig.Server.BlockForTest(at) != BlockIds.Air; i++) // eine einzelne Flamme stirbt manchmal gleich
        {
            rig.Server.KindleForTest(at);
            rig.Server.HoldForTest(() => { for (int t = 0; t < 400 * 20 && rig.Server.BlazeCountForTest > 0; t++) rig.Server.StepForTest(); });
        }
        Assert.Eventually(() => rig.Block(at) == BlockIds.Air, rig.Pump, "der Stamm ist verbrannt");
        AllFell(rig, kind, before, 4, "verbrannt");
        Assert.Equal(Kind("morel").Id, rig.Block(morel), "die Morchel am Boden daneben steht noch");
    }

    /// <summary>Wo die Rinde abgeht, halten sie nicht mehr; Kerben im Rücken stören sie nicht. Am Ende fallen alle.</summary>
    [Test]
    public static void PeelingTakesThemAlongAndNotchingDoesNot()
    {
        using var rig = new Rig();
        rig.Server.AirTemperatureForTest = 15;
        var kind = Kind("sulphur_shelf");
        BlockPos at = rig.At(2);
        ushort lying = LaidLogs.Laid(BlockIds.Log, LaidLogs.AlongZ);

        int before = Beset(rig, kind, lying, 1, ItemIds.FlintKnife, ItemIds.StoneAxe);
        Assert.Eventually(() => { rig.Client.Work(at); return LaidLogs.IsPeeled(rig.Block(at)) && !LaidLogs.IsWorked(rig.Block(at)); }, rig.Pump, "geschält", timeoutMs: 30000);
        Assert.Eventually(() => Standing(rig, kind).Count == 2 && rig.Total(kind.Id) == before + 2, rig.Pump, "an den Seiten fallen sie mit der Rinde, am Hirnholz bleiben sie");
        rig.Client.SelectSlot(1);
        rig.Client.RequestBreak(at);
        AllFell(rig, kind, before, 4, "geschält und dann abgebaut");

        before = Beset(rig, kind, LaidLogs.Laid(BlockIds.BirchLog, LaidLogs.AlongZ), 1, ItemIds.FlintKnife, ItemIds.StoneAxe);
        rig.Stand(sneak: true); // ohne Umschalt würde das Messer schälen
        Assert.Eventually(() => { rig.Client.Work(at, HandworkMsg.Notch); return ShroomLogs.Is(rig.Block(at)) && ShroomLogs.Count(rig.Client.World.ShapeAt(at)) == ShroomLogs.Notches.Length; }, rig.Pump,
            "gekerbt", timeoutMs: 30000);
        Assert.True(rig.Settled(kind.Id) == before && Standing(rig, kind).Count == 4, "am gekerbten Stamm halten alle");
        rig.Client.SelectSlot(1);
        rig.Client.RequestBreak(at);
        AllFell(rig, kind, before, 4, "gekerbt und dann abgebaut");
    }

    [Test]
    public static void ChiselingAwayTheSideTakesTheShroom()
    {
        using var rig = new Rig();
        rig.Server.AirTemperatureForTest = 15;
        var kind = Kind("sulphur_shelf");
        BlockPos at = rig.At(2);
        int before = Beset(rig, kind, LaidLogs.Laid(BlockIds.Log, LaidLogs.AlongZ), 1, Chisels.Of(Metal.Copper));
        rig.Server.SetOffHandForTest("Anna", new ItemStack(Metals.Tool(Metal.Copper, MetalTool.Hammer), 1));
        Assert.Eventually(() => !rig.Client.OffHand.IsEmpty, rig.Pump, "Hammer");
        rig.Client.Chisel(at, 8, 15, 8, 1);
        Assert.Eventually(() => rig.Client.World.ShapeAt(at) is not null, rig.Pump, "ein Würfel ist heraus");
        Assert.True(rig.Settled(kind.Id) == before && Standing(rig, kind).Count == 4, "ein kleines Loch stört keinen");
        void Half(int x)
        {
            for (int i = 0; i < 4; i++) rig.Client.Chisel(at, x, i / 2 * 8, i % 2 * 8, 8);
        }
        Half(0);
        Assert.Eventually(() => Standing(rig, kind) is [var last] && last == rig.At(3), rig.Pump, "die westliche Hälfte ist weg: Nur im Osten hält noch einer");
        Half(8);
        AllFell(rig, kind, before, 4, "ganz weggemeißelt");
    }

    [Test]
    public static void UnderTheSnowTheyFallToo()
    {
        using var rig = new Rig();
        rig.Server.AirTemperatureForTest = 15;
        var kind = Kind("sulphur_shelf");
        int before = Beset(rig, kind, BlockIds.Log, 1, ItemIds.FlintAxe);
        rig.Server.AirTemperatureForTest = -5;
        rig.Client.SendChat("/wetter regen");
        Assert.Eventually(() => rig.Client.Weather is { Snowing: true }, rig.Pump, "es schneit");
        rig.Server.SettleSnowForTest(rig.O, 5);
        Assert.Eventually(() => rig.Block(rig.At(3)) == BlockIds.SnowLayer && Standing(rig, kind).Count == 0, rig.Pump, "sie sind zugeschneit");
        rig.Client.RequestBreak(rig.At(2));
        Assert.Eventually(() => rig.Block(rig.At(2)) != BlockIds.Log, rig.Pump, "gefällt");
        AllFell(rig, kind, before, 4, "unter dem Schnee");
        rig.Client.SendChat("/wetter klar");
        rig.Server.AirTemperatureForTest = 15;
        Assert.Eventually(() => { rig.Server.SettleSnowForTest(rig.O, 5); return rig.Block(rig.At(3)) == BlockIds.Air; }, rig.Pump, "getaut");
        AllFell(rig, kind, before, 4, "nach dem Tauen");
    }

    [Test]
    public static void TheStateSurvivesSavingAndLoading()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            var kind = Kind("morel");
            BlockPos spot = default, dead = default;
            ShroomFruit[] fruits = [];
            int wild = 0;
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                server.AirTemperatureForTest = 15;
                using var anna = GameClientOf(server, out var o);
                spot = o;
                dead = o.Offset(3, 0, 0);
                server.SetBlocks([.. from z in Enumerable.Range(-7, 15) from x in Enumerable.Range(-7, 18) select (o.Offset(x, 0, z), Soil.Grass(Soil.DefaultTier))]);
                server.PlantMyceliumForTest(kind.Id, spot, MyceliumHost.Ground);
                server.PlantMyceliumForTest(kind.Id, dead, MyceliumHost.Ground);
                server.SetBlocks((dead, BlockIds.Stone));
                server.PassDaysForTest(50);
                server.TendMyceliaForTest();
                server.PassDaysForTest(1);
                fruits = server.MyceliaForTest(spot, 0).Single(m => m.Pos == spot).Fruits;
                Assert.True(fruits.Length > 0, "die Stelle trägt");
                Assert.True(!server.MyceliaForTest(dead, 0).Exists(m => m.Pos == dead), "die andere ist zerstört");
                wild = server.KeptMyceliaForTest();
                Assert.True(wild >= 2, "beide stehen im Spielstand");
            }
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                server.AirTemperatureForTest = 15;
                using var anna = GameClientOf(server, out _);
                Assert.True(server.KeptMyceliaForTest() == wild, "nichts verloren, nichts dazu");
                server.TendMyceliaForTest();
                var again = server.MyceliaForTest(spot, 0).Single(m => m.Pos == spot);
                Assert.True(again.Kind == kind.Id && again.Fruits.SequenceEqual(fruits), "dieselben Pilze wie vorher");
                foreach (var f in fruits) Assert.Equal(kind.Id, server.BlockForTest(f.Pos), "und sie stehen in der Welt");
                Assert.True(!server.MyceliaForTest(dead, 0).Exists(m => m.Pos == dead), "zerstört bleibt zerstört");
                server.PassDaysForTest(45);
                server.TendMyceliaForTest();
                foreach (var f in fruits) Assert.Equal(BlockIds.Air, server.BlockForTest(f.Pos), "ihre Zeit läuft nach dem Laden weiter");
            }
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }

    private static Core.Client.GameClient GameClientOf(GameServer server, out BlockPos area)
    {
        var anna = Core.Client.GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
        area = MechanicsTests.Area(anna, () => anna.Poll(_ => { }));
        return anna;
    }
}
