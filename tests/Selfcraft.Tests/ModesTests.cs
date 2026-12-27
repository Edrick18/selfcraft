using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Spielmodi (Paket Modes): wer umschalten darf, dasselbe Gepäck in beiden Modi, die unversehrten Werte, der Kreativmodus am Server, der Spielstand und das Fliegen.</summary>
public static class ModesTests
{
    private static ItemStack S(ushort id, int count = 1, int data = 0) => new(id, count, data);

    private static readonly ushort Cap = ItemRegistry.All.First(d => ArmorRules.SlotOf(d.Id) >= 0 && !ArmorRules.IsOldMetalArmor(d.Id)).Id;

    private static string Carried(BagServerTests.Game g) => string.Join(", ", g.A.Inventory.Snapshot().Select((s, i) => (s, i)).Where(x => !x.s.IsEmpty)
        .Select(x => $"{x.i}: {x.s.Count} × {x.s.Id}/{x.s.Data}")) + " | " + string.Join(", ", g.A.Armor.Where(a => !a.IsEmpty).Select(a => a.Id)) + " | " + g.A.OffHand.Id;

    private static void ToCreative(BagServerTests.Game g)
    {
        g.A.SendChat("/gamemode kreativ");
        g.Wait(() => g.A.Creative, "Kreativmodus");
    }

    private static void ToSurvival(BagServerTests.Game g)
    {
        g.A.SendChat("/gamemode überleben");
        g.Wait(() => !g.A.Creative, "Überlebensmodus");
    }

    [Test]
    public static void OnlyAdminsSwitchTheGameMode()
    {
        using var g = new BagServerTests.Game();
        using var bob = g.Join("Bob");
        List<ClientEvent.Chat> said = [];
        bool Heard(string text) => said.Any(c => c.Text == text);
        bool Listen(Func<bool> then)
        {
            bob.Poll(e => { if (e is ClientEvent.Chat c) said.Add(c); });
            return then();
        }
        g.Wait(() => Listen(() => bob.World.HasChunk(g.Feet.Chunk)), "Bob ist da");
        bob.SendChat("/gamemode kreativ");
        g.Wait(() => Listen(() => Heard("Dazu fehlen dir die Rechte.")), "ein Gast darf es sich nicht geben");
        bob.SendContent(new CreativeMsg(CreativeAct.Stow, BlockIds.Stone));
        bob.SendContent(new FlyMsg(FlyMode.Fly, 3));
        g.Idle(300);
        Listen(() => true);
        Assert.True(!bob.Creative && bob.Fly == FlyMode.Off && bob.Inventory.Snapshot().All(x => x.IsEmpty), "ohne Kreativmodus kein Griff in die Liste und kein Fliegen");
        g.A.SendChat("/gm 2 Bob");
        g.Wait(() => Listen(() => bob.Creative && Heard("Spielmodus: Kreativ.")), "der Weltbesitzer stellt Bob um");
        bob.SendChat("/gamemode überleben");
        g.Wait(() => Listen(() => said.Count(c => c.Text == "Dazu fehlen dir die Rechte.") == 2), "auch zurück nicht von selbst");
        g.A.SendChat("/gamemode Bob überleben");
        g.Wait(() => Listen(() => !bob.Creative), "und zurück");
        g.A.SendChat("/gamemode");
        g.Wait(() => g.Events.OfType<ClientEvent.Chat>().Any(c => c.Text == "Spielmodus: Überleben."), "ohne Modus sagt er, welcher gilt");
    }

    [Test]
    public static void BothModesShareThePackAndTheValuesComeBack()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.Wear(0, ItemIds.Basket, S(ItemIds.Flint, 7), S(ItemIds.Stick, 3));
        g.Set(0, S(ItemIds.FlintKnife, 1, 5));
        g.Server.SetOffHandForTest("Anna", S(BlockIds.Torch, 4));
        g.Server.SetArmorForTest("Anna", ArmorRules.SlotOf(Cap), Cap);
        g.Server.SetSatietyForTest("Anna", 900);
        g.Server.SetHealthForTest("Anna", 9);
        g.Wait(() => g.A.OffHand.Id == BlockIds.Torch && g.A.Armor.Any(a => a.Id == Cap) && g.A.Stats is { Health: < 10, Satiety: < 901 }, "Überlebensstand steht");
        string before = Carried(g);

        ToCreative(g);
        g.Wait(() => g.A.Stats!.Health == g.A.Stats.MaxHealth, "volle Werte");
        Assert.Equal(before, Carried(g), "das Gepäck bleibt");
        var stone = S(BlockIds.Stone, ItemRegistry.MaxStack(BlockIds.Stone));
        g.A.CreativeClick(CreativeAct.Stow, BlockIds.Stone);
        g.Wait(() => g.A.Inventory.CountOf(BlockIds.Stone) == stone.Count, "ein voller Stapel");
        g.A.CreativeClick(CreativeAct.One, BlockIds.Planks);
        g.Wait(() => g.A.Cursor == S(BlockIds.Planks), "ein Stück an den Zeiger");
        g.A.CreativeClick(CreativeAct.Take, BlockIds.Planks);
        g.Wait(() => g.A.Cursor == S(BlockIds.Planks, ItemRegistry.MaxStack(BlockIds.Planks)), "aufgefüllt");
        g.A.CreativeClick(CreativeAct.Take, BlockIds.Stone);
        g.Wait(() => g.A.Cursor.IsEmpty, "etwas anderes in der Hand verschwindet");
        g.A.CreativeClick(CreativeAct.Take, ItemIds.BucketWater);
        g.Wait(() => g.A.Cursor.Id == ItemIds.BucketWater && g.A.Cursor.Data == Barrels.BucketLiters, "der Eimer ist voll");
        g.A.CreativeClick(CreativeAct.Trash);
        g.Wait(() => g.A.Cursor.IsEmpty, "weg");
        g.Click(Inventory.FirstBag);
        g.Wait(() => Bags.IsFilled(g.A.Cursor), "die volle Tasche am Zeiger");
        var bag = g.A.Cursor;
        g.A.CreativeClick(CreativeAct.Trash);
        g.A.CreativeClick(CreativeAct.Take, BlockIds.Stone);
        g.Idle(200);
        Assert.Equal(bag, g.A.Cursor, "eine volle Tasche wirft ein Klick nicht weg");
        g.Click(Inventory.FirstBag);
        g.Wait(() => g.A.Cursor.IsEmpty && g.A.Inventory.CountOf(ItemIds.Flint) == 7, "zurück an ihren Platz");
        string taken = Carried(g);

        ToSurvival(g);
        g.Wait(() => g.A.Stats is { Health: >= 8.9f and < 10, Satiety: > 890 and < 901 }, $"Leben und Sättigung wie vorher ({g.A.Stats!.Health}, {g.A.Stats.Satiety})");
        Assert.Equal(taken, Carried(g), "Genommenes bleibt");
        Assert.Equal(0, g.A.Entities.Values.Count(e => e.Kind == Selfcraft.Core.Entities.EntityKind.Item), "nichts liegt herum");
    }

    [Test]
    public static void WhatGoesIntoTheWorldDoesNotStayInThePack()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        ToCreative(g);
        var spot = g.Feet.Offset(2, 0, 0);
        g.Server.SetBlocks([(spot, BlockIds.ArmorStand)]);
        g.Wait(() => g.Block(spot) == BlockIds.ArmorStand, "Ständer");
        var helm = S(ArmorParts.Id(ArmorSpot.Helm, ArmorForm.Padding, ArmorStuff.Linen));
        g.Set(0, helm);
        g.A.SelectSlot(0);
        g.A.UseBlock(spot);
        g.Wait(() => g.A.Inventory[0].IsEmpty && g.Server.ContainerSlotsForTest(spot).Any(x => !x.IsEmpty), "am Ständer, nicht mehr im Gepäck");
        g.Set(0, S(ItemIds.Firewood, 9));
        var floor = g.Feet.Offset(3, -1, 0);
        g.A.UseBlock(floor, sneak: true, face: 2);
        g.Wait(() => g.A.Inventory[0].Count < 9, "was im Stapel liegt, ist aus der Hand");
    }

    [Test]
    public static void CreativeBreaksAtOnceAndUsesNothingUp()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        ToCreative(g);
        g.A.CreativeClick(CreativeAct.Stow, BlockIds.Planks);
        int full = ItemRegistry.MaxStack(BlockIds.Planks);
        g.Wait(() => g.A.Inventory[0] == S(BlockIds.Planks, full), "Bretter");
        g.A.SelectSlot(0);
        var spot = g.Feet.Offset(2, 0, 0);
        g.A.RequestPlace(spot);
        g.Wait(() => g.Block(spot) == BlockIds.Planks, "gesetzt");
        g.Idle(200);
        Assert.Equal(S(BlockIds.Planks, full), g.A.Inventory[0], "nichts verbraucht");
        var farm = g.Feet.Offset(-2, -1, 0);
        g.Server.SetBlocks([(farm, Soil.Farmland(Soil.DefaultTier)), (farm.Offset(0, 1, 0), BlockIds.Air)]);
        g.Wait(() => Soil.IsFarmland(g.Block(farm)), "Acker");
        g.Set(2, S(ItemIds.FlaxSeeds, 5));
        g.A.SelectSlot(2);
        g.A.UseBlock(farm, face: 2);
        g.Wait(() => Farming.CropOf(g.Block(farm.Offset(0, 1, 0))) is not null, "gesät");
        g.Idle(200);
        Assert.Equal(S(ItemIds.FlaxSeeds, 5), g.A.Inventory[2], "Saat bleibt");
        g.A.SelectSlot(0);

        g.Server.SetBlocks([(spot, BlockIds.Stone)]);
        g.Wait(() => g.Block(spot) == BlockIds.Stone, "Stein");
        g.Set(1, S(ItemIds.FlintKnife));
        g.A.SelectSlot(1);
        g.A.RequestBreak(spot);
        g.Wait(() => g.Block(spot) == BlockIds.Air, "sofort weg, auch mit dem falschen Werkzeug");
        g.Idle(300);
        Assert.Equal(S(ItemIds.FlintKnife), g.A.Inventory[1], "nichts nutzt sich ab");
        Assert.Equal(0, g.A.Entities.Values.Count(e => e.Kind == Selfcraft.Core.Entities.EntityKind.Item), "nichts fällt");

        g.Server.SetBlocks([(spot, BlockIds.Bedrock)]);
        g.Wait(() => g.Block(spot) == BlockIds.Bedrock, "Grundgestein");
        g.A.RequestBreak(spot);
        g.Idle(200);
        Assert.Equal(BlockIds.Bedrock, g.Block(spot), "das bleibt");

        g.Server.SetBlocks([(spot, BlockIds.Stone)]);
        g.Wait(() => g.Block(spot) == BlockIds.Stone, "Stein");
        g.Set(5, S(ItemIds.Flint));
        g.A.SelectSlot(5);
        g.A.PickBlock(spot, 5);
        g.Idle(300);
        Assert.Equal(S(ItemIds.Flint), g.A.Inventory[5], "ohne Raum wird nichts überschrieben");
        g.Wait(() => g.Events.OfType<ClientEvent.Chat>().Any(c => c.Text == "Kein Platz im Gepäck."), "und er sagt, warum");
        g.Wear(0, ItemIds.Basket);
        g.A.PickBlock(spot, 5);
        g.Wait(() => g.A.Inventory[5].Id == BlockIds.Stone && g.A.Inventory.CountOf(ItemIds.Flint) == 1, "Block holen, auch ohne einen zu haben; das Alte zieht in die Tasche");
    }

    [Test]
    public static void NothingHurtsAndSwitchingBackInTheAirIsSoft()
    {
        using var g = new BagServerTests.Game();
        var floor = new Vec3d(g.Feet.X + 0.5, g.Feet.Y, g.Feet.Z + 0.5);
        var high = floor with { Y = floor.Y + 20 };
        void Move(Vec3d to)
        {
            g.A.SendMove(to, 0, 0);
            g.Wait(() => g.Server.PositionForTest("Anna") == to, $"bei {to}");
        }
        void Unharmed(string what)
        {
            g.Idle(300);
            Assert.Equal(g.A.Stats!.MaxHealth, g.A.Stats.Health, what);
        }
        Move(floor);
        ToCreative(g);
        g.Server.AttackPlayerForTest("Anna", 10, floor + new Vec3d(1, 1, 0));
        g.Server.SetSatietyForTest("Anna", Vitals.MaxSatiety);
        Unharmed("kein Treffer");
        Move(high);
        Move(floor);
        Unharmed("kein Sturzschaden");

        Move(high);
        ToSurvival(g);
        Move(floor);
        Unharmed("in der Luft zurückgeschaltet: die erste Landung ist weich");
        Move(high);
        Move(floor);
        g.Wait(() => g.A.Stats!.Health < g.A.Stats.MaxHealth, "danach tut ein Sturz wieder weh");
    }

    [Test]
    public static void DrinkDoesNotStayInTheHeadInCreative()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        ToCreative(g);
        g.Set(0, S(Drinks.All.First(d => d.Alcohol > 0 && d.Cup != 0).Cup));
        g.A.SelectSlot(0);
        g.Idle(200);
        g.A.Eat();
        g.Wait(() => g.A.Inventory.CountOf(ItemIds.Cup) == 1, "getrunken");
        g.Idle(2500);
        Assert.Equal(0f, g.A.Stats!.Drunk, "der Rausch ist wieder weg");
    }

    [Test]
    public static void LeavingInTheAirStillLandsSoftly()
    {
        using var g = new BagServerTests.Game();
        var floor = new Vec3d(g.Feet.X + 0.5, g.Feet.Y, g.Feet.Z + 0.5);
        var high = floor with { Y = floor.Y + 20 };
        bool BobAt(Vec3d at) => g.Server.PositionForTest("Bob") is { } now && (now - at).Length < 0.5;
        var bob = g.B = g.Join("Bob");
        void Move(Vec3d to)
        {
            bob.SendMove(to, 0, 0);
            g.Wait(() => BobAt(to), $"bei {to}");
        }
        g.Wait(() => bob.World.HasChunk(g.Feet.Chunk), "Bob ist da");
        g.A.SendChat("/gamemode kreativ Bob");
        g.Wait(() => bob.Creative, "Kreativmodus");
        Move(high);
        g.A.SendChat("/gamemode überleben Bob");
        g.Wait(() => !bob.Creative, "zurück");
        g.B = null;
        bob.Dispose();
        g.Wait(() => g.Server.PositionForTest("Bob") is null, "Bob ist weg");
        bob = g.B = g.Join("Bob");
        g.Wait(() => BobAt(high) && bob.Stats is not null && bob.World.HasChunk(g.Feet.Chunk), "wieder oben");
        Move(floor);
        g.Idle(300);
        Assert.Equal(bob.Stats!.MaxHealth, bob.Stats.Health, "die erste Landung ist auch nach dem Wiederkommen weich");
        Move(high);
        Move(floor);
        g.Wait(() => bob.Stats!.Health < bob.Stats.MaxHealth, "danach tut ein Sturz wieder weh");
    }

    [Test]
    public static void ModeFlightPackAndValuesSurviveARestart()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            var stone = S(BlockIds.Stone, ItemRegistry.MaxStack(BlockIds.Stone));
            using (var g = new BagServerTests.Game(dir))
            {
                g.Fresh();
                g.Set(3, S(ItemIds.FlintKnife, 1, 4));
                g.Server.SetSatietyForTest("Anna", 900);
                g.Wait(() => g.A.Stats is { Satiety: < 901 }, "hungrig");
                ToCreative(g);
                g.A.CreativeClick(CreativeAct.Stow, BlockIds.Stone);
                g.Wait(() => g.A.Inventory[0] == stone, "Stein");
                g.A.SetFly(FlyMode.NoClip, 3);
                g.Idle(300);
            }
            var saved = new WorldStorage(dir).LoadPlayer("Anna")!;
            Assert.True(saved.Slots.Count == 2 && saved.Satiety is > 890 and < 901, $"Gepäck wie es ist, Werte aus dem Überleben ({saved.Slots.Count}, {saved.Satiety})");
            using (var g = new BagServerTests.Game(dir))
            {
                g.Wait(() => g.A.Creative && g.A.Inventory[0] == stone && g.A.Fly == FlyMode.NoClip && g.A.FlySpeed == 3, "wieder kreativ, mit Flugart und Tempo");
                ToSurvival(g);
                g.Wait(() => g.A.Stats is { Satiety: > 890 and < 901 } && g.A.Inventory[0] == stone && g.A.Inventory[3] == S(ItemIds.FlintKnife, 1, 4), "Werte wie vorher, Gepäck unverändert");
                Assert.True(g.A.Fly == FlyMode.Off, "im Überleben fliegt niemand");
            }
            using (var g = new BagServerTests.Game(dir))
            {
                g.Wait(() => g.A.Inventory[0] == stone && g.A.Inventory[3] == S(ItemIds.FlintKnife, 1, 4), "wieder im Überleben");
                Assert.True(!g.A.Creative, "Überlebensmodus");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    private sealed class Blocks(Func<int, int, int, ushort> at) : IBlockAccess
    {
        public ushort GetBlock(int x, int y, int z) => at(x, y, z);
        public bool IsLoaded(int x, int y, int z) => true;
    }

    [Test]
    public static void FlyingRisesSinksAndPassesThroughBlocksOnlyWithoutCollision()
    {
        // Boden bis y = 9, eine Wand bei z = -3
        var world = new Blocks((x, y, z) => y < 10 || z == -3 && y < 16 ? BlockIds.Stone : BlockIds.Air);
        var body = new PlayerBody { Position = new Vec3d(0.5, 10, 0.5), Fly = FlyMode.Fly };
        void Run(MoveInput input, double seconds)
        {
            for (double t = 0; t < seconds; t += 1.0 / 60) body.Step(world, input, 1.0 / 60);
        }
        Run(default, 1);
        Assert.Equal(10.0, System.Math.Round(body.Position.Y, 2), "er bleibt stehen, ohne zu fallen");
        Run(new MoveInput(0, 0, true, false, false), 0.5);
        double up = body.Position.Y;
        Assert.True(up > 13, $"Springen steigt ({up})");
        Run(default, 1);
        double held = body.Position.Y;
        Run(default, 1);
        Assert.True(System.Math.Abs(body.Position.Y - held) < 0.01, "er schwebt");
        Run(new MoveInput(0, 0, false, false, true), 2);
        Assert.Equal(10.0, System.Math.Round(body.Position.Y, 2), "Schleichen sinkt bis auf den Boden");
        Run(new MoveInput(1, 0, false, false, false), 1);
        Assert.True(body.Position.Z > -2.0, $"die Wand hält ({body.Position.Z})");
        body.Fly = FlyMode.NoClip;
        Run(new MoveInput(1, 0, false, false, false), 1);
        Assert.True(body.Position.Z < -4, $"durch Blöcke geht es durch die Wand ({body.Position.Z})");
        Run(new MoveInput(0, 0, false, false, true), 0.3);
        Assert.True(body.Position.Y < 9, $"und in den Boden ({body.Position.Y})");
        body.Unstick(world);
        Assert.True(body.Position.Y >= 10 && !PlayerBody.Collides(world, body.Position), $"aus dem Stein ins Freie ({body.Position.Y})");

        body.Boost = 2;
        body.Velocity = Vec3d.Zero;
        var from = body.Position;
        body.Fly = FlyMode.Fly;
        Run(new MoveInput(0, 1, false, false, false), 1);
        Assert.True(body.Position.X - from.X > Flying.BaseSpeed * 1.6, $"das Tempo zählt ({body.Position.X - from.X})");
        Assert.True(Flying.Next(Flying.Next(Flying.Next(FlyMode.Off))) == FlyMode.Off, "drei Flugarten im Kreis");
        Assert.True(Flying.Clamp(99) == Flying.Most && Flying.Clamp(0) == Flying.Slowest && Flying.Clamp(float.NaN) == 1, "Grenzen");
    }

    [Test]
    public static void TheCreativeListHasEveryMaterialAndFullBuckets()
    {
        var ids = CreativeItems.All.Select(d => d.Id).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count(), "nichts doppelt");
        foreach (ushort stair in ItemCatalog.Family(Shapes.Stair(0))) Assert.True(ids.Contains(stair), $"Treppe {stair}");
        Assert.True(ids.Contains(ItemIds.BucketWater) && ids.Contains(ItemIds.BucketMilk), "volle Eimer");
        Assert.True(!ids.Contains(BlockIds.Air) && !CreativeItems.Offers(BlockIds.Air), "keine Luft");
        Assert.True(CreativeItems.Find("granit").Any(), "die Suche findet Baustoffe");
    }

    // ---------------- Zuschauen, Lava, Blitz ----------------

    [Test]
    public static void ASpectatorTouchesNothingAndIsUnseen()
    {
        using var g = new BagServerTests.Game();
        using var bob = g.Join("Bob");
        var news = new List<ContentMsg>();
        bool Listen(Func<bool> then)
        {
            bob.Poll(e => { if (e is ClientEvent.ContentNews n) news.Add(n.Msg); });
            return then();
        }
        g.Fresh();
        var stone = g.Feet.Offset(2, 0, 0);
        g.Server.SetBlocks((stone, BlockIds.Stone));
        g.Server.SetHealthForTest("Anna", 9);
        g.Wait(() => Listen(() => g.Block(stone) == BlockIds.Stone && g.A.Stats is { Health: < 10 }), "Stein und halbes Leben");

        g.A.SendChat("/gamemode zuschauen");
        g.Wait(() => Listen(() => g.A.Spectator && g.A.Fly == FlyMode.NoClip), "Zuschauen, durch Blöcke");
        g.Wait(() => Listen(() => news.OfType<HiddenMsg>().Any(h => h.PlayerId == g.A.PlayerId && h.Hidden)), "Bob sieht Anna nicht mehr");
        g.A.RequestBreak(stone);
        g.Server.DropItemForTest(g.Feet.Center, S(ItemIds.Flint, 3));
        g.Server.HurtPlayerForTest("Anna", 5);
        g.A.SetFly(FlyMode.Off, 1);
        g.Idle(1500);
        Assert.Equal(BlockIds.Stone, g.Block(stone), "er baut nichts ab");
        Assert.True(g.A.Inventory.Snapshot().All(x => x.IsEmpty), "er hebt nichts auf");
        Assert.True(g.A.Stats!.Health == g.A.Stats.MaxHealth, "ihm tut nichts weh");
        Assert.True(g.A.Fly != FlyMode.Off, "er fällt nie");

        g.A.SendChat("/gamemode überleben");
        g.Wait(() => Listen(() => !g.A.Spectator && g.A.Fly == FlyMode.Off && g.A.Stats is { Health: < 10 }), "zurück mit dem alten Leben");
        g.Wait(() => Listen(() => news.OfType<HiddenMsg>().Any(h => h.PlayerId == g.A.PlayerId && !h.Hidden)), "Bob sieht sie wieder");
    }

    [Test]
    public static void ASpectatorStaysOneAfterRejoining()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using (var g = new BagServerTests.Game(dir))
            {
                g.A.SendChat("/gm 3");
                g.Wait(() => g.A.Spectator, "Zuschauen");
            }
            using (var g = new BagServerTests.Game(dir)) g.Wait(() => g.A.Spectator && g.A.Fly == FlyMode.NoClip, "noch immer");
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void LavaFlowsBurnsAndTurnsToStone()
    {
        using var g = new BagServerTests.Game();
        var source = g.Feet.Offset(4, 0, 4);
        g.Server.SetBlocks((source, ModeBlocks.Lava));
        g.Wait(() => ModeBlocks.LavaLevel(g.Block(source.Offset(-2, 0, 0))) == 2, "sie fließt, mit jedem Block flacher", 20000);
        g.Server.DropItemForTest(source.Offset(-1, 0, 0).Center, S(ItemIds.Flint, 3));
        g.Wait(() => g.Lying(ItemIds.Flint).Count == 0, "Liegengebliebenes vergeht");

        g.Server.SetBlocks((source.Offset(0, 1, 0), BlockIds.Water));
        g.Wait(() => g.Block(source) == OreIds.ObsidianRock, "Wasser macht aus der Quelle Obsidian", 20000);

        float before = g.A.Stats!.Health;
        g.Server.SetBlocks((source.Offset(0, 1, 0), BlockIds.Air), (g.Feet, ModeBlocks.Lava));
        g.Wait(() => g.A.Stats!.Health < before - 2, "wer in Lava steht, verbrennt");
        g.Server.SetBlocks((g.Feet, BlockIds.Air));
    }

    [Test]
    public static void LavaOverWaterTurnsTheWaterToStone()
    {
        using var g = new BagServerTests.Game();
        var at = g.Feet.Offset(5, 3, 5);
        g.Server.SetBlocks((at.Offset(0, -1, 0), BlockIds.Water), (at, ModeBlocks.Lava));
        g.Wait(() => g.Block(at.Offset(0, -1, 0)) == OreIds.ObsidianRock, "unter der Lavaquelle steht Obsidian", 20000);
        Assert.Equal(ModeBlocks.Lava, g.Block(at), "die Quelle selbst bleibt");
    }

    [Test]
    public static void ARodTakesTheLightning()
    {
        using var g = new BagServerTests.Game();
        g.Server.SetHealthForTest("Anna", 15);
        var rod = g.Feet.Offset(-6, 2, -6);
        // kein Laub über Anna und dem Ableiter, sonst schlägt es in den Baum
        g.Server.SetBlocks([.. Enumerable.Range(5, 40).SelectMany(up => new[] { (g.Feet.Offset(0, up, 0), BlockIds.Air), (rod.Offset(0, up, 0), BlockIds.Air) })]);
        g.Server.SetBlocks((rod.Offset(0, -2, 0), BlockIds.Stone), (rod.Offset(0, -1, 0), BlockIds.Stone), (rod, ModeBlocks.Rod));
        g.Wait(() => g.Block(rod) == ModeBlocks.Rod && g.A.Stats is { Health: 15 }, "Ableiter steht");
        g.Server.StrikeForTest(g.Feet.X, g.Feet.Z);
        g.Idle(600);
        Assert.Equal(15f, g.A.Stats!.Health, "der Ableiter fängt den Blitz ab");
        g.Server.SetBlocks((rod, BlockIds.Air));
        g.Wait(() => g.Block(rod) == BlockIds.Air, "ohne Ableiter");
        g.Server.StrikeForTest(g.Feet.X, g.Feet.Z);
        g.Wait(() => g.A.Stats!.Health < 10, "der Einschlag trifft");
        Assert.True(g.Events.OfType<ClientEvent.ContentNews>().Count(n => n.Msg is LightningMsg) == 2, "beide Blitze kommen im Spiel an");
    }

    [Test]
    public static void TheRodIsCraftedFromThreeCopperIngots()
    {
        var recipe = Recipes.All.Single(r => r.Output.Id == ModeBlocks.Rod);
        Assert.True(recipe.Shape == "#/#/#" && recipe.Output.Count == 1, "drei übereinander");
    }
}
