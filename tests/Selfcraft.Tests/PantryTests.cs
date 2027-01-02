using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Paket Pantry: Geräte für Kaffee, Kakao, Zucker und Essig, Kochen mit Zucker, Kaffeegedeck, Schmelzen, Rost mit Essig. Die Pflanzen prüft <see cref="PantryPlantsTests"/>.</summary>
public static class PantryTests
{
    /// <summary>Eine Küche auf Stein mit Feuerstelle, wo das Feuer in echter Geschwindigkeit brennt.</summary>
    internal sealed class Kitchen : IDisposable
    {
        public readonly string Dir;
        public readonly GameServer Server;
        public readonly GameClient Client;
        public readonly BlockPos O;
        public readonly List<string> Chats = [];

        public Kitchen(string? dir = null)
        {
            Dir = dir ?? MechanicsTests.TempDir();
            Server = new GameServer(Options(Dir)) { AirTemperatureForTest = 18 };
            Server.Start();
            Client = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            O = MechanicsTests.Area(Client, Pump).Offset(0, 0, 2);
            if (dir is null) Build([.. from x in Enumerable.Range(-2, 8) from z in Enumerable.Range(-3, 7) select (At(x, -1, z), BlockIds.Stone)]);
        }

        private static ServerOptions Options(string dir) => new()
        {
            WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = System.Net.IPAddress.Loopback, ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false, FireSpeed = 1,
        };

        public void Pump() => Client.Poll(e => { if (e is ClientEvent.Chat c) Chats.Add(c.Text); });
        public BlockPos At(int x, int y = 0, int z = 0) => O.Offset(x, y, z);
        public ushort Block(BlockPos p) => Client.World.GetBlock(p);

        public void Build(params (BlockPos Pos, ushort Id)[] parts)
        {
            Assert.Eventually(() => parts.All(p => Client.World.HasChunk(p.Pos.Chunk)), Pump, "Chunks geladen");
            Server.SetBlocks(parts);
            Assert.Eventually(() => parts.All(p => Block(p.Pos) == p.Id), Pump, "Bauteile stehen beim Spieler");
        }

        /// <summary>Ein Gerät auf einer brennenden Feuerstelle bei x = 2, sonst auf dem Boden; die Stelle des Geräts.</summary>
        public BlockPos Stand(PantryGear gear, bool fire = false, int z = 0)
        {
            var at = At(2, fire ? 1 : 0, z);
            if (fire)
            {
                Server.LightCampfireForTest(At(2, 0, z));
                Assert.Eventually(() => Block(At(2, 0, z)) == BlockIds.CampfireLit, Pump, "Feuer");
            }
            Build((at, PantryIds.Make(gear)));
            return at;
        }

        public void Hold(ItemStack stack)
        {
            Server.ClearInventoryForTest("Anna");
            if (!stack.IsEmpty) Server.SetSlotForTest("Anna", 0, stack);
            Client.SelectSlot(0);
            Client.SendMove(new Vec3d(O.X + 0.5, O.Y, O.Z + 0.5), LookEast, 0, false);
            Assert.Eventually(() => Client.Inventory[0] == stack || stack.IsEmpty && Client.Inventory[0].IsEmpty, Pump, $"in der Hand: {stack.Id}");
        }

        public void Use(BlockPos at, ItemStack hand, bool sneak = false)
        {
            Hold(hand);
            Client.SendMove(new Vec3d(O.X + 0.5, O.Y, O.Z + 0.5), LookEast, 0, sneak);
            Client.UseBlock(at, sneak);
        }

        public void Use(BlockPos at, ushort hand = 0, int count = 1, bool sneak = false) => Use(at, hand == 0 ? ItemStack.Empty : new ItemStack(hand, count), sneak);

        /// <summary>So warm ist es jetzt an dieser Stelle; der Server misst sonst nur alle paar Sekunden nach.</summary>
        public void Air(BlockPos at, double temperature)
        {
            Server.AirTemperatureForTest = temperature;
            Server.StoreClimateAt(at);
        }

        public int Look(BlockPos at) => Server.PantryForTest(at)?.Look ?? -1;
        public void Until(Func<bool> what, string say) => Assert.Eventually(what, Pump, say);
        public void Says(string part) => Until(() => Chats.Any(c => c.Contains(part)), $"sagt „{part}“ ({string.Join(" | ", Chats.TakeLast(3))})");
        /// <summary>Das eine Stück dieser Art im Gepäck, mit Inhalt.</summary>
        public ItemStack Only(ushort id) => Enumerable.Range(0, Client.Inventory.Size).Select(i => Client.Inventory[i]).First(s => s.Id == id);
        public int Has(ushort id) => Client.Inventory.CountOf(id);

        public void Dispose()
        {
            Client.Dispose();
            Server.Dispose();
        }

        public void Forget()
        {
            Dispose();
            try { Directory.Delete(Dir, recursive: true); } catch { /* egal */ }
        }
    }

    private const float LookEast = -MathF.PI / 2;

    private static ItemStack Liters(ushort liquid, int liters) => Barrels.Bucket(liquid, liters);

    private static void With(Action<Kitchen> what)
    {
        var k = new Kitchen();
        try { what(k); }
        finally { k.Forget(); }
    }

    // ---------------- Listen und Formen ----------------

    [Test]
    public static void EverythingHasANameAWayToGetItAndALook()
    {
        var listed = ItemCatalog.Listed.Select(d => d.Id).ToHashSet();
        var made = Recipes.All.Select(r => r.Output.Id).ToHashSet();
        var pack = ContentPacks.Of(ContentId.Pantry);
        foreach (var b in BlockRegistry.All.Where(d => PantryIds.Is(d.Id)))
        {
            Assert.True(ContentPacks.Owner(b.Id)!.Id == ContentId.Pantry && b.Name.Length > 2, $"{b.Key}: gehört dem Paket");
            if (b.Id != PantryIds.CocoaLeaves) Assert.True(Models.Block(b.Id) is { Count: > 0 } || PantryIds.Joins(b.Id) && Models.Connected(b.Id, 0).Count > 0, $"{b.Key}: Form");
            if (!PantryIds.IsGear(b.Id)) continue;
            Assert.True(Facings.Make(Facings.Base(b.Id), Facings.Of(b.Id)) == b.Id && Facings.Of(b.Id) == PantryIds.Facing(b.Id), $"{b.Key}: Richtung");
            ushort item = PantryIds.ItemOf(b.Id);
            if (!PantryIds.IsFullMold(b.Id)) Assert.True(made.Contains(item) && pack.Source(item) is { Length: > 20 }, $"{b.Name}: Rezept und Herkunft");
            Assert.True(Models.Item(item).Indices.Count > 0, $"{b.Name}: Form in der Hand");
            Assert.Equal(PantryIds.Kind, ContainerRules.KindOf(b.Id), $"{b.Key}: Gefäß");
        }
        foreach (var d in ItemRegistry.All.Where(d => PantryIds.IsItem(d.Id)))
        {
            Assert.True(Models.Item(d.Id).Indices.Count > 0, $"{d.Name}: Form");
            if (!listed.Contains(d.Id)) { Assert.True(PantryRules.IsLiquid(d.Id), $"{d.Name}: fehlt im Katalog"); continue; }
            Assert.True(pack.Source(d.Id) is { Length: > 20 }, $"{d.Name}: Herkunft");
        }
        var names = listed.Where(id => PantryIds.Is(id) || PantryIds.IsItem(id)).Select(id => ItemRegistry.Get(id).Name).ToList();
        Assert.Equal(names.Count, names.Distinct().Count(), "kein Name doppelt: " + string.Join(", ", names.GroupBy(n => n).Where(g => g.Count() > 1).Select(g => g.Key)));
        Console.WriteLine($"  {BlockRegistry.All.Count(d => PantryIds.Is(d.Id))} Blöcke, {names.Count} Dinge zum Anfassen, {pack.Recipes().Count()} Rezepte");
    }

    /// <summary>Jeder Inhalt in jedem Gerät, ohne zwei Flächen in einer Ebene.</summary>
    [Test]
    public static void NothingFlickers()
    {
        var found = new List<string>();
        void Look(string name, IReadOnlyList<ModelBox> boxes)
        {
            var m = new MeshData();
            Models.Emit(m, boxes, 0, 0, 0, 1, 0);
            found.AddRange(FlickerTests.Pairs(m, [.. Enumerable.Range(0, boxes.Count * 6).Select(q => $"#{q / 6}")]).Take(1).Select(h => $"{name}: {h}"));
        }
        foreach (var (gear, look) in Looks())
        {
            ushort block = PantryIds.Make(gear);
            var shown = Models.Shown(block, [new ItemStack(PantryIds.ItemOf(block), 1, 0, look)]);
            foreach (int mask in PantryIds.Joins(block) ? [0, 1, 2, 3] : (int[])[0])
                Look($"{gear} {PantryLook.Describe(block, look)} {mask}", [.. PantryIds.Joins(block) ? Models.Connected(block, mask) : Models.Block(block)!, .. shown]);
        }
        Look("Trommel", Models.PantryDrum());
        Look("Spatel", Models.PantrySpatula());
        foreach (var g in found.GroupBy(f => f[..f.IndexOf(':')])) Console.WriteLine("    " + g.First());
        Assert.True(found.Count == 0, $"{found.Count} flimmernde Paare: " + string.Join("; ", found.Take(6)));
    }

    /// <summary>Alle Füllungen, die vorkommen können, in groben Schritten.</summary>
    private static IEnumerable<(PantryGear Gear, int Look)> Looks()
    {
        for (int l = 0; l <= PantryRules.KettleLiters; l++) for (int h = 0; h < 3; h++) yield return (PantryGear.Kettle, new KettleLook(l, h).Pack());
        foreach (bool cocoa in (bool[])[false, true])
            for (int s = 0; s < 5; s++)
            {
                foreach (int n in (int[])[1, 5, 8]) yield return (PantryGear.RoastPan, new RoastLook(n, cocoa, s, false).Pack());
                foreach (int n in (int[])[0, 8, 32]) yield return (PantryGear.DrumLit, new RoastLook(n, cocoa, s, true).Pack());
            }
        foreach (var gear in (PantryGear[])[PantryGear.Jug, PantryGear.Moka, PantryGear.Brewer, PantryGear.BrewerOn])
            for (int c = 0; c <= PantryRules.CupsOf(gear); c++)
                for (int s = 0; s <= PantryRules.WithMilk; s++)
                {
                    yield return (gear, new BrewLook(c, s, 0, 0, 0, c, false).Pack());
                    yield return (gear, new BrewLook(c, s, PantryRules.CupsOf(gear) - c, PantryRules.CupsOf(gear) - c, s % 3, c, true).Pack());
                }
        foreach (int p in (int[])[0, 1, 5, 9, 16]) for (int s = 0; s <= FermentLook.Done; s++) yield return (PantryGear.FermentBox, new FermentLook(p, s, s is 1 or 2).Pack());
        foreach (var stuff in Enum.GetValues<CauldronStuff>())
            foreach (int n in stuff == CauldronStuff.None ? [0] : (int[])[1, 2, 4, 8, 20]) yield return (PantryGear.Cauldron, new CauldronLook(stuff, n, 0, 0, 0, 0, n % 2 == 0, 3).Pack());
        foreach (int mass in (int[])[0, 2, 8]) foreach (int sugar in (int[])[0, 1, 8]) foreach (int milk in (int[])[0, 1, 8]) for (int f = 0; f < 4; f++)
            yield return (PantryGear.Cauldron, new CauldronLook(CauldronStuff.None, 0, mass, sugar, milk, f, true, 2).Pack());
        foreach (var gear in (PantryGear[])[PantryGear.BarMoldFull, PantryGear.PralineMoldFull, PantryGear.LoafMoldFull, PantryGear.LoafMold])
            for (int s = 0; s < (gear == PantryGear.PralineMoldFull ? 5 : gear == PantryGear.BarMoldFull ? 2 : 1); s++)
                for (int f = 0; f < (gear == PantryGear.PralineMoldFull && s < 2 ? 4 : 1); f++)
                    foreach (int firm in (int[])[0, 3, 7]) foreach (int melt in gear is PantryGear.LoafMold or PantryGear.LoafMoldFull ? [0, 1, 4] : (int[])[0]) yield return (gear, new MoldLook(s, f, firm, melt).Pack());
        foreach (int l in (int[])[0, 1, 5, 10]) for (int s = 0; s < 5; s++) foreach (bool red in (bool[])[false, true]) yield return (PantryGear.VinegarCrock, new VinegarLook(l, s, s == 4, red, s > 2).Pack());
    }

    [Test]
    public static void LooksSurvivePackingAndSaySomething()
    {
        foreach (var (gear, look) in Looks())
        {
            int again = gear switch
            {
                PantryGear.Kettle => KettleLook.Of(look).Pack(), PantryGear.RoastPan or PantryGear.Drum or PantryGear.DrumLit => RoastLook.Of(look).Pack(), PantryGear.FermentBox => FermentLook.Of(look).Pack(),
                PantryGear.Cauldron => CauldronLook.Of(look).Pack(), PantryGear.VinegarCrock => VinegarLook.Of(look).Pack(), _ when PantryIds.IsMold(PantryIds.Make(gear)) => MoldLook.Of(look).Pack(), _ => BrewLook.Of(look).Pack(),
            };
            Assert.Equal(look, again, $"{gear}");
            Assert.True(PantryLook.Describe(PantryIds.Make(gear), look) is { Length: > 2 }, $"{gear} {look}: Zeile");
        }
        var moves = new CauldronLook(CauldronStuff.Dark, 4, 8, 8, 8, 3, true, 7, true);
        Assert.Equal(moves, CauldronLook.Of(moves.Pack()), "alles auf einmal im Kupferkessel");
        Assert.Equal(new RoastLook(32, true, 4, true, true), RoastLook.Of(new RoastLook(32, true, 4, true, true).Pack()), "und in der Trommel");
    }

    // ---------------- Kaffee ----------------

    [Test]
    public static void BeansRoastByTimeInThePan() => With(k =>
    {
        var pan = k.Stand(PantryGear.RoastPan, fire: true);
        ushort[] want = [PantryIds.RoastLight, PantryIds.RoastMedium, PantryIds.RoastDark, PantryIds.Burnt];
        for (int i = 0; i < 4; i++)
        {
            k.Use(pan, PantryIds.GreenCoffee, 10);
            k.Until(() => k.Has(PantryIds.GreenCoffee) == 2 && k.Look(pan) > 0, "acht in der Pfanne, zwei bleiben in der Hand");
            k.Server.SetPantryForTest(pan, progress: PantryRules.PanRoast[i] - 3);
            Assert.Equal(i, RoastLook.Of(k.Look(pan)).Stage, "noch die Stufe davor");
            k.Server.RunPantryForTest(pan, 4);
            k.Use(pan);
            ushort got = want[i];
            k.Until(() => k.Has(got) == 8, $"{ItemRegistry.Get(got).Name}");
        }
    });

    [Test]
    public static void TheDrumRoastsOnlyWhileSomeoneTurnsIt() => With(k =>
    {
        var drum = k.Stand(PantryGear.Drum);
        k.Use(drum, PantryIds.CocoaBeans, 20);
        k.Until(() => RoastLook.Of(k.Look(drum)) is { Count: 20, Cocoa: true }, "zwanzig Bohnen");
        k.Use(drum, ItemIds.Firewood, 2);
        k.Until(() => RoastLook.Of(k.Look(drum)).Fuel, "Holz in der Wanne");
        k.Hold(new ItemStack(BlockIds.Torch, 1));
        k.Client.Ignite(drum, false);
        Thread.Sleep((int)(GameServer.IgniteSeconds(PantryIds.Drum) * 1000));
        k.Until(() => { k.Client.Ignite(drum, true); return PantryIds.Is(k.Block(drum), PantryGear.DrumLit); }, "mit der Fackel angezündet");
        k.Server.RunPantryForTest(drum, 20);
        Assert.Equal(0.0, k.Server.PantryForTest(drum)!.Value.Progress, "steht sie still, röstet nichts");
        // wirklich gekurbelt: Der Client meldet das Halten der Taste
        k.Hold(ItemStack.Empty);
        k.Until(() => { k.Client.Grind(drum); return k.Server.PantryForTest(drum)!.Value.Progress > 1 && RoastLook.Of(k.Look(drum)).Turns; }, "gekurbelt, und andere sehen es");
        k.Server.SetPantryForTest(drum, progress: 100, burn: 5);
        k.Use(drum, sneak: true);
        k.Until(() => k.Has(PantryIds.RoastedCocoa) == 20, "geröstete Kakaobohnen");
        k.Server.RunPantryForTest(drum, 8);
        k.Until(() => PantryIds.Is(k.Block(drum), PantryGear.Drum), "ausgebrannt");
    });

    [Test]
    public static void KettleAndFilterMakeCoffee() => With(k =>
    {
        var kettle = k.Stand(PantryGear.Kettle, fire: true);
        var jug = k.Stand(PantryGear.Jug, z: 2);
        k.Use(kettle, Liters(ItemIds.WaterLiquid, 10));
        k.Until(() => KettleLook.Of(k.Look(kettle)).Liters == PantryRules.KettleLiters && Barrels.LitersIn(k.Client.Inventory[0]) == 6, "vier Liter im Kessel, sechs im Eimer");
        k.Use(kettle, sneak: true);
        k.Until(() => k.Has(PantryIds.Kettle) == 1, "samt Wasser genommen");
        var cold = k.Only(PantryIds.Kettle);
        k.Use(jug, PantryIds.GroundMedium, 3);
        k.Until(() => BrewLook.Of(k.Look(jug)).Powder == 3, "Pulver im Filter");
        k.Use(jug, cold);
        k.Says("nicht mehr heiß genug");
        k.Hold(cold);
        k.Client.RequestPlace(kettle);
        k.Until(() => PantryIds.Is(k.Block(kettle), PantryGear.Kettle) && KettleLook.Of(k.Look(kettle)).Liters == 4, "steht wieder mit vier Litern auf dem Feuer");
        k.Server.RunPantryForTest(kettle, PantryRules.KettleSecondsPerLiter * 4 + 1);
        Assert.Equal(2, KettleLook.Of(k.Look(kettle)).Heat, "kocht");
        k.Use(kettle, sneak: true);
        k.Until(() => k.Has(PantryIds.Kettle) == 1, "heiß genommen");
        var hot = k.Only(PantryIds.Kettle);
        k.Use(jug, hot);
        k.Until(() => BrewLook.Of(k.Look(jug)) is { Water: > 0, Runs: true } or { Cups: > 0 }, "es tropft");
        Assert.Equal(1, PantryRules.KettleOf(k.Client.Inventory[0].Extra).Liters, "drei Liter für drei Becher, einer bleibt");
        k.Server.RunPantryForTest(jug, PantryRules.DripSeconds * 3 + 1);
        Assert.True(BrewLook.Of(k.Look(jug)) is { Cups: 3, Sort: 1, Grounds: 3, Water: 0, Powder: 0 }, $"drei Becher: {BrewLook.Of(k.Look(jug))}");
        k.Use(jug, ItemIds.Cup, 2);
        k.Until(() => k.Has(PantryIds.CupCoffee) == 1 && k.Has(ItemIds.Cup) == 1, "ein Becher Kaffee");
        k.Use(jug, Liters(ItemIds.MilkLiquid, 2));
        k.Until(() => BrewLook.Of(k.Look(jug)).Sort == PantryRules.WithMilk, "mit Milch");
        k.Use(jug);
        k.Until(() => k.Has(PantryIds.Grounds) == 3, "Kaffeesatz ausgeklopft");
        // samt Inhalt nehmen und am Gedeck einschenken
        k.Use(jug, sneak: true);
        k.Until(() => k.Has(PantryIds.Jug) == 1 && k.Block(jug) == BlockIds.Air, "Kanne in der Hand");
        var full = k.Only(PantryIds.Jug);
        Assert.Equal(2, BrewLook.Of(full.Extra).Cups, "zwei Becher darin");
        ushort set = BlockRegistry.All.First(d => PantryIds.IsCupSet(d.Id)).Id;
        k.Build((jug, set));
        k.Use(jug);
        k.Says("Die Tassen sind leer");
        k.Use(jug, full);
        k.Until(() => PantryLook.CupsIn(k.Look(jug)).Count(c => c > 0) == 2 && BrewLook.Of(k.Client.Inventory[0].Extra).Cups == 0, "zwei Tassen voll, die Kanne leer");
        k.Use(jug);
        k.Until(() => PantryLook.CupsIn(k.Look(jug)).Count(c => c > 0) == 1, "eine getrunken");
    });

    [Test]
    public static void MokaPotAndMachineBrew() => With(k =>
    {
        var moka = k.Stand(PantryGear.Moka, fire: true);
        k.Use(moka, PantryIds.GroundDark, 5);
        k.Until(() => BrewLook.Of(k.Look(moka)).Powder == PantryRules.MokaCups && k.Has(PantryIds.GroundDark) == 2, "drei Löffel im Sieb");
        k.Use(moka, Liters(ItemIds.WaterLiquid, 10));
        k.Until(() => BrewLook.Of(k.Look(moka)).Water == 3, "drei Liter");
        k.Server.RunPantryForTest(moka, PantryRules.MokaSeconds + 1);
        Assert.Equal(3, BrewLook.Of(k.Look(moka)).Cups, "drei Espresso");
        k.Use(moka, ItemIds.Cup);
        k.Until(() => k.Has(PantryIds.CupEspresso) == 1, "Espresso");

        var brewer = k.Stand(PantryGear.Brewer, z: 2);
        k.Use(brewer, PantryIds.GroundLight, 4);
        k.Until(() => BrewLook.Of(k.Look(brewer)).Powder == 4, "Pulver in der Maschine");
        k.Use(brewer, Liters(ItemIds.WaterLiquid, 4));
        k.Until(() => BrewLook.Of(k.Look(brewer)).Water == 4, "Wasser in der Maschine");
        k.Use(brewer);
        k.Until(() => PantryIds.Is(k.Block(brewer), PantryGear.BrewerOn), "eingeschaltet");
        k.Server.RunPantryForTest(brewer, 20);
        Assert.Equal(0, BrewLook.Of(k.Look(brewer)).Cups, "ohne Strom brüht sie nicht");
    });

    [Test]
    public static void CoffeeKeepsYouAwakeAndWarms() => With(k =>
    {
        foreach (var cup in PantryRules.Cups)
        {
            k.Server.SetTirednessForTest("Anna", 10);
            k.Hold(new ItemStack(cup.Id, 1));
            Thread.Sleep(900); // zwischen zwei Bechern setzt man ab
            k.Client.Eat();
            k.Until(() => k.Has(ItemIds.Cup) == 1 && k.Has(cup.Id) == 0, $"{cup.Name} getrunken, der Becher bleibt");
            double tired = k.Server.TirednessForTest("Anna");
            Assert.True(System.Math.Abs(10 - cup.Awake * GameServer.AwakeShare - tired) < 0.1, $"{cup.Name}: müde {tired:0.00}");
        }
    });

    [Test]
    public static void CoffeeCooksInThePotToo()
    {
        var pot = Cooking.Evaluate([new(PantryIds.GroundMedium, 4), Liters(ItemIds.WaterLiquid, 4)]);
        Assert.Equal(MealKind.HerbTea, pot.Meal, "wie Tee in Becher zu schöpfen: " + pot.Problem);
        Assert.Equal(4, pot.Servings, "vier Becher");
        Assert.True(Cooking.Evaluate([new(PantryIds.GroundMedium, 4)]).Meal is null, "ohne Wasser nicht");
        ushort[] cups = [.. ((TeaKind[])[TeaKind.CoffeeMild, TeaKind.Coffee, TeaKind.CoffeeStrong]).Select(MeadowItems.TeaCup)];
        Assert.True(cups.SequenceEqual([PantryIds.CupMild, PantryIds.CupCoffee, PantryIds.CupStrong]), "je Röstung ein eigener Becher");
    }

    // ---------------- Kakao ----------------

    [Test]
    public static void PodsFermentInTheWarmthAndTurningHelps() => With(k =>
    {
        var box = k.Stand(PantryGear.FermentBox);
        k.Use(box, PantryIds.Pod, 8);
        k.Until(() => FermentLook.Of(k.Look(box)).Pods == 8, "acht Früchte");
        k.Server.RunPantryForTest(box, 0, hours: 24);
        Assert.True(FermentLook.Of(k.Look(box)) is { Turn: true, Stage: 1 }, $"nach einem Tag wenden: {FermentLook.Of(k.Look(box))} ({k.Server.PantryForTest(box)})");
        double before = k.Server.PantryForTest(box)!.Value.Progress;
        k.Use(box);
        k.Until(() => k.Server.PantryForTest(box)!.Value.Progress >= before + PantryRules.TurnGains, "gewendet");
        k.Air(box, 5);
        k.Server.RunPantryForTest(box, 0, hours: 200);
        Assert.True(FermentLook.Of(k.Look(box)).Stage < FermentLook.Done, "in der Kälte steht es still");
        k.Air(box, 22);
        k.Server.RunPantryForTest(box, 0, hours: 100);
        k.Use(box);
        k.Until(() => k.Has(PantryIds.Fermented) == 16, "sechzehn vergorene Bohnen");
        Assert.True(PantryRules.DryJobs.Any(j => j.Raw == PantryIds.Fermented && j.Dried == PantryIds.CocoaBeans), "danach aufs Trockengestell");
    });

    [Test]
    public static void ChocolateIsStirredPouredAndCooled() => With(k =>
    {
        var pot = k.Stand(PantryGear.Cauldron, fire: true);
        k.Use(pot, PantryIds.CocoaMass, 4);
        k.Until(() => CauldronLook.Of(k.Look(pot)).Mass == 4, "Kakaomasse");
        k.Use(pot, PantryIds.Sugar, 2);
        k.Until(() => CauldronLook.Of(k.Look(pot)).Sugar == 2, "Zucker");
        k.Server.RunPantryForTest(pot, 30);
        Assert.Equal(CauldronStuff.None, CauldronLook.Of(k.Look(pot)).Stuff, "ohne Rühren wird nichts daraus");
        k.Server.RunPantryForTest(pot, PantryRules.StirSeconds + 1, turned: true);
        Assert.True(CauldronLook.Of(k.Look(pot)) is { Stuff: CauldronStuff.Dark, Amount: 2, Sugar: 0 }, $"Zartbitter für zwei Formen: {CauldronLook.Of(k.Look(pot))}");

        foreach (var (mold, filling, result, count) in ((PantryGear, ushort, ushort, int)[])[(PantryGear.BarMold, 0, PantryIds.BarDark, 3), (PantryGear.PralineMold, ItemIds.Walnut, PantryIds.PralineNut, 6)])
        {
            k.Use(pot, PantryIds.Make(mold));
            k.Until(() => PantryIds.IsFullMold(k.Client.Inventory[0].Id), "Form ausgegossen");
            var full = k.Client.Inventory[0];
            var at = k.At(2, 0, 2);
            k.Build((at, BlockIds.Air));
            k.Hold(full);
            k.Client.RequestPlace(at);
            k.Until(() => PantryIds.Is(k.Block(at), mold + 1), "Form steht");
            if (filling != 0)
            {
                k.Use(at, filling, 2);
                k.Until(() => MoldLook.Of(k.Look(at)).Filling == 1, "Nuss eingedrückt");
            }
            k.Air(at, 25);
            k.Server.RunPantryForTest(at, 0, hours: 10);
            Assert.Equal(0, MoldLook.Of(k.Look(at)).Firm, "in der Wärme wird sie nicht fest");
            k.Use(at);
            k.Says("noch flüssig");
            k.Air(at, 10);
            k.Server.RunPantryForTest(at, 0, hours: PantryRules.SetHours + 0.1);
            k.Use(at);
            k.Until(() => k.Has(result) == count && PantryIds.Is(k.Block(at), mold), $"{count} {ItemRegistry.Get(result).Name}, die Form bleibt");
        }
        Assert.Equal(CauldronStuff.None, CauldronLook.Of(k.Look(pot)).Stuff, "der Kessel ist leer");

        // Trinkschokolade: je Becher eine Masse und ein Liter Milch
        k.Use(pot, PantryIds.CocoaMass, 2);
        k.Until(() => CauldronLook.Of(k.Look(pot)).Mass == 2, "Masse");
        k.Use(pot, PantryIds.Sugar, 1);
        k.Until(() => CauldronLook.Of(k.Look(pot)).Sugar == 1, "Zucker");
        k.Use(pot, Liters(ItemIds.MilkLiquid, 5));
        k.Until(() => CauldronLook.Of(k.Look(pot)).Milk == 2, "zwei Liter Milch");
        k.Server.RunPantryForTest(pot, PantryRules.StirSeconds + 1, turned: true);
        k.Use(pot, ItemIds.Cup);
        k.Until(() => k.Has(PantryIds.CupChocolate) == 1, "Trinkschokolade");
    });

    [Test]
    public static void ChocolateMeltsInTheHeat() => With(k =>
    {
        k.Hold(new ItemStack(PantryIds.BarMilk, 3));
        k.Server.SetSlotForTest("Anna", 1, new ItemStack(PantryIds.PralineNut, 5));
        k.Server.AirTemperatureForTest = 25;
        k.Server.PassDaysForTest(0.5);
        Thread.Sleep(500);
        k.Pump();
        Assert.Equal(3, k.Has(PantryIds.BarMilk), "bei 25 °C bleibt sie fest");
        k.Server.AirTemperatureForTest = 38;
        Assert.Eventually(() => { k.Server.PassDaysForTest(0.05); return k.Has(PantryIds.MoltenMilk) == 6 && k.Has(PantryIds.BarMilk) + k.Has(PantryIds.PralineNut) == 0; }, k.Pump,
            "geschmolzen: drei Tafeln und aus fünf Pralinen drei", 30000);
        // wieder in Form
        var pot = k.Stand(PantryGear.Cauldron, fire: true);
        k.Server.AirTemperatureForTest = 15;
        k.Use(pot, PantryIds.MoltenMilk, 4);
        k.Until(() => CauldronLook.Of(k.Look(pot)) is { Stuff: CauldronStuff.Milk, Amount: 1 } && k.Has(PantryIds.MoltenMilk) == 1, "drei Stück sind eine Form");
    });

    // ---------------- Zucker ----------------

    [Test]
    public static void SapBoilsDownToLoavesAndMolasses() => With(k =>
    {
        Assert.Equal(Drinks.ByFruit(PantryIds.CaneStalk), Drinks.ByFruit(PantryIds.SugarBeet), "Rübe und Rohr geben denselben Saft in der Presse");
        var pot = k.Stand(PantryGear.Cauldron, fire: true);
        k.Use(pot, Liters(PantryIds.SapLiquid, 10));
        k.Until(() => CauldronLook.Of(k.Look(pot)) is { Stuff: CauldronStuff.Sap, Amount: 10 }, "zehn Liter Saft");
        k.Server.RunPantryForTest(pot, PantryRules.SyrupSeconds * 2);
        Assert.True(CauldronLook.Of(k.Look(pot)) is { Stuff: CauldronStuff.Syrup, Amount: 4 }, $"vier Liter Sirup: {CauldronLook.Of(k.Look(pot))}");
        k.Use(pot, ItemIds.Bucket);
        k.Until(() => Barrels.LitersIn(k.Client.Inventory[0]) is > 0 && k.Client.Inventory[0].Id == PantryIds.BucketSyrup, "Sirup lässt sich schöpfen");
        int left = CauldronLook.Of(k.Look(pot)).Amount, drawn = Barrels.LitersIn(k.Client.Inventory[0]);
        Assert.Equal(4, left + drawn, "nichts verschwindet");
        k.Server.SetPantryForTest(pot, setting: new CauldronLook(CauldronStuff.Syrup, 4, 0, 0, 0, 0, true, 0).Pack(), progress: 0);
        k.Server.RunPantryForTest(pot, PantryRules.MasseSeconds * 2);
        Assert.True(CauldronLook.Of(k.Look(pot)) is { Stuff: CauldronStuff.Massecuite, Amount: 2 }, "Zuckermasse für zwei Hüte");
        k.Use(pot, PantryIds.BarMold);
        k.Says("Zuckerhutform");
        k.Use(pot, PantryIds.LoafMold);
        k.Until(() => PantryIds.IsFullMold(k.Client.Inventory[0].Id), "gegossen");
        var full = k.Client.Inventory[0];
        k.Server.RunPantryForTest(pot, PantryRules.CharSeconds + 1);
        Assert.Equal(CauldronStuff.Charred, CauldronLook.Of(k.Look(pot)).Stuff, "vergessen brennt der Rest an");
        k.Use(pot);
        k.Says("verbrannten Zucker");
        var at = k.At(2, 0, 2);
        k.Hold(full);
        k.Client.RequestPlace(at);
        k.Until(() => PantryIds.Is(k.Block(at), PantryGear.LoafMoldFull), "die Form steht zum Abtropfen");
        k.Server.RunPantryForTest(at, 0, hours: PantryRules.LoafHours + 0.1);
        k.Use(at);
        k.Until(() => k.Has(PantryIds.SugarLoaf) == 1 && PantryIds.Is(k.Block(at), PantryGear.LoafMold), "ein Zuckerhut");
        k.Use(at, ItemIds.Bucket);
        k.Until(() => k.Client.Inventory[0].Id == PantryIds.BucketMolasses && Barrels.LitersIn(k.Client.Inventory[0]) == 1, "ein Liter Melasse aus dem Untersatz");
        Assert.True(PantryRules.MillRecipes().Any(r => r.Input == PantryIds.SugarLoaf && r.OutputCount == 8), "die Mühle macht acht Zucker daraus");
    });

    [Test]
    public static void CandyComesFromSugarAndAPart() => With(k =>
    {
        foreach (var (part, want) in ((ushort, ushort)[])[(MeadowItems.Butter, PantryIds.Caramels), (ItemIds.Berries, PantryIds.FruitCandy)])
        {
            var pot = k.Stand(PantryGear.Cauldron, fire: true);
            k.Use(pot, PantryIds.Sugar, 2);
            k.Until(() => CauldronLook.Of(k.Look(pot)).Sugar == 2, "Zucker");
            k.Use(pot, part, 3);
            k.Until(() => CauldronLook.Of(k.Look(pot)).Flavor > 0 && k.Has(part) == 2, $"eine {ItemRegistry.Get(part).Name}");
            k.Server.RunPantryForTest(pot, PantryRules.CandySeconds + 1);
            k.Use(pot, PantryIds.PralineMold);
            k.Until(() => PantryIds.IsFullMold(k.Client.Inventory[0].Id), "gegossen");
            Assert.Equal(want, PantryLook.Unmolded(PantryGear.PralineMoldFull, MoldLook.Of(k.Client.Inventory[0].Extra)).Id, "die richtigen Bonbons");
            k.Build((pot, BlockIds.Air));
        }
    });

    [Test]
    public static void SugarSweetensJamPorridgeCompoteAndCake()
    {
        ItemStack berries = new(ItemIds.Berries, 4), sugar = new(PantryIds.Sugar, 4);
        Assert.Equal(MealKind.Jam, Cooking.Evaluate([berries, berries, sugar]).Meal, "Marmelade mit Zucker");
        Assert.Equal(MealKind.Jam, Cooking.Evaluate([berries, berries, Liters(PantryIds.SyrupLiquid, 2)]).Meal, "mit Sirup");
        Assert.Equal(MealKind.Jam, Cooking.Evaluate([berries, berries, Liters(ItemIds.HoneyLiquid, 2)]).Meal, "mit Honig wie bisher");
        Assert.Equal(MealKind.Porridge, Cooking.Evaluate([new(ItemIds.Wheat, 4), new(ItemIds.Wheat, 4), sugar]).Meal, "Brei mit Zucker");
        Assert.Equal(MealKind.Compote, Cooking.Evaluate([berries, sugar, Liters(ItemIds.WaterLiquid, 4)]).Meal, "Kompott");
        Assert.True(Cooking.Evaluate([berries, Liters(ItemIds.WaterLiquid, 4)]).Problem.Contains("Kompott"), "ohne Süßes fehlt etwas");
        Assert.True(Cooking.Evaluate([berries, berries, sugar, Liters(ItemIds.HoneyLiquid, 2)]).Meal is null, "nicht beides auf einmal");
        Assert.True(Cooking.Evaluate([berries, berries, new ItemStack(PantryIds.Sugar, 3)]).Meal is null, "je Portion ein Zucker");
        var bowl = Cooking.Serve(Cooking.PackPot(MealKind.Compote, 2, 8000, Cooking.Evaluate([berries, sugar, Liters(ItemIds.WaterLiquid, 4)]).Mix)).Bowl;
        Assert.Equal(ItemIds.BowlCompote, bowl.Id, "in der Schüssel");
        Assert.True(Cooking.NourishmentOf(bowl).Satiety > 0 && Cooking.DishName(bowl).Contains("Kompott"), $"{Cooking.DishName(bowl)} macht satt");
        Assert.True(!Cooking.HasHoney(bowl), "Zucker ist kein Honig");
    }

    // ---------------- Essig ----------------

    [Test]
    public static void WineTurnsToVinegarInTheOpenCrock() => With(k =>
    {
        var crock = k.Stand(PantryGear.VinegarCrock);
        k.Server.AirTemperatureForTest = 20;
        k.Use(crock, Liters(ItemIds.GrapeWineLiquid, 8));
        k.Until(() => VinegarLook.Of(k.Look(crock)) is { Liters: 8, Vinegar: false, Red: true }, "Rotwein");
        k.Server.RunPantryForTest(crock, 0, hours: PantryRules.VinegarHours * 0.6);
        Assert.True(VinegarLook.Of(k.Look(crock)) is { Vinegar: false, Stage: > 0 }, "halb so weit");
        k.Server.RunPantryForTest(crock, 0, hours: PantryRules.VinegarHours * 0.5);
        Assert.True(VinegarLook.Of(k.Look(crock)) is { Vinegar: true, Mother: true }, "Essig mit Essigmutter");
        k.Use(crock, ItemIds.Bucket);
        k.Until(() => k.Client.Inventory[0].Id == PantryIds.BucketVinegar, "Essig im Eimer");
        // mit dem Rest darin geht es doppelt so schnell
        k.Use(crock, Liters(ItemIds.BeerLiquid, 2));
        k.Until(() => VinegarLook.Of(k.Look(crock)).Liters > 0, "Bier dazu");
        k.Server.RunPantryForTest(crock, 0, hours: PantryRules.VinegarHours * 0.55);
        Assert.True(VinegarLook.Of(k.Look(crock)).Vinegar, "in der halben Zeit");
        k.Use(crock, Liters(ItemIds.WaterLiquid, 5));
        Thread.Sleep(200);
        k.Pump();
        Assert.Equal(5, Barrels.LitersIn(k.Client.Inventory[0]), "Wasser gehört nicht hinein");
        foreach (var d in Drinks.All) Assert.Equal(d is { Alcohol: > 0, Distilled: false }, PantryRules.Sours(d.Liquid), $"{d.Name}");
    });

    [Test]
    public static void VinegarPicklesKeepLongerThanBrine()
    {
        foreach (ushort v in PantryRules.Pickles)
            Assert.True(Barrels.All.Any(r => r.Item == v && r.Liquid == PantryIds.VinegarLiquid && r.Output == PantryIds.VinegarPickles), $"{ItemRegistry.Get(v).Name} in Essig");
        double pickled = PantryRules.Perish(PantryIds.VinegarPickles)!.Value.FreshHours;
        Assert.True(pickled > Farming.Perish(ItemIds.PickledVegetables).FreshHours, "länger als in Salz");
    }

    [Test]
    public static void VinegarWipesRust()
    {
        var bucket = Liters(PantryIds.VinegarLiquid, 3);
        Assert.True(PantryRules.Dissolves(bucket, OverlayGroup.Rust), "Essig löst Rost");
        Assert.True(!PantryRules.Dissolves(Liters(ItemIds.WaterLiquid, 3), OverlayGroup.Rust), "Wasser nicht");
        foreach (var g in Enum.GetValues<OverlayGroup>()) Assert.Equal(g == OverlayGroup.Rust, PantryRules.Dissolves(bucket, g), $"{g}");
    }

    // ---------------- Speichern ----------------

    [Test]
    public static void GearKeepsItsContentsAndOldWorldsLoad()
    {
        var k = new Kitchen();
        var setups = new (PantryGear Gear, int Look)[]
        {
            (PantryGear.Jug, new BrewLook(2, 1, 0, 0, 0, 2, false).Pack()), (PantryGear.FermentBox, new FermentLook(9, 1, false).Pack()), (PantryGear.BarMoldFull, new MoldLook(1, 0, 0, 0).Pack()), (PantryGear.BarMoldFull, new MoldLook(0, 0, 0, 0).Pack()), // frisch gegossene Zartbitter: die Zahl ist 0, zu sehen ist sie doch
            (PantryGear.LoafMold, new MoldLook(0, 0, 0, 3).Pack()), (PantryGear.Cauldron, new CauldronLook(CauldronStuff.Syrup, 3, 0, 0, 0, 0, false, 0).Pack()),
        };
        try
        {
            k.Server.AirTemperatureForTest = 25; // die Form soll flüssig bleiben
            for (int i = 0; i < setups.Length; i++)
            {
                k.Build((k.At(2, 0, i - 2), PantryIds.Make(setups[i].Gear, i & 3)));
                k.Server.SetPantryForTest(k.At(2, 0, i - 2), setting: setups[i].Look, progress: setups[i].Gear == PantryGear.FermentBox ? 30 : 0);
            }
            k.Dispose();
            k = new Kitchen(k.Dir);
            for (int i = 0; i < setups.Length; i++)
            {
                var at = k.At(2, 0, i - 2);
                k.Until(() => k.Block(at) == PantryIds.Make(setups[i].Gear, i & 3), $"{setups[i].Gear} steht noch");
                int look = k.Look(at);
                Assert.Equal(PantryLook.Describe(k.Block(at), setups[i].Look), PantryLook.Describe(k.Block(at), look), $"{setups[i].Gear}");
                k.Until(() => k.Client.Displays.TryGetValue(at, out var shown) && shown.Length == 1, $"{setups[i].Gear}: der Spieler sieht den Inhalt");
            }
        }
        finally { k.Forget(); }
    }

    [Test]
    public static void BreakingGearGivesBackWhatIsSolid() => With(k =>
    {
        foreach (var (gear, look, want, count) in ((PantryGear, int, ushort, int)[])
                 [
                     (PantryGear.FermentBox, new FermentLook(5, 1, false).Pack(), PantryIds.Pod, 5), (PantryGear.Jug, new BrewLook(0, 0, 0, 3, 2, 0, false).Pack(), PantryIds.GroundDark, 3),
                     (PantryGear.Cauldron, new CauldronLook(CauldronStuff.None, 0, 4, 2, 0, 0, false, 0).Pack(), PantryIds.CocoaMass, 4),
                     (PantryGear.PralineMoldFull, new MoldLook(0, 1, 7, 0).Pack(), PantryIds.Make(PantryGear.PralineMoldFull), 1),
                 ])
        {
            var at = k.Stand(gear);
            k.Server.SetPantryForTest(at, setting: look);
            k.Hold(ItemStack.Empty);
            k.Client.RequestBreak(at);
            k.Until(() => k.Block(at) == BlockIds.Air && k.Server.LooseItemCount(want) + k.Has(want) == count, $"{gear}: {count} {ItemRegistry.Get(want).Name}");
            if (!PantryIds.IsFullMold(PantryIds.Make(gear))) k.Until(() => k.Server.LooseItemCount(PantryIds.Make(gear)) + k.Has(PantryIds.Make(gear)) == 1, $"{gear}: das Gerät selbst");
        }
    });
}
