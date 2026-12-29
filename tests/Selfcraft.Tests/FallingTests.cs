using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Game = Selfcraft.Tests.SleepWorkTests.Game;

namespace Selfcraft.Tests;

/// <summary>
/// Sand und Kies fallen (Falling.cs, FallingBody.cs, GameServer.Falling.cs): was fällt, wann, wohin, wen es trifft, und dass dabei nie ein Block
/// verloren geht oder doppelt wird.
/// </summary>
public static class FallingTests
{
    private const ushort Sand = BlockIds.Sand, Gravel = BlockIds.Gravel, Stone = BlockIds.Stone, Air = BlockIds.Air;

    private static ushort At(Game g, BlockPos p) => g.Server.BlockForTest(p);

    /// <summary>Das Prüffeld, darüber und ringsum leer geräumt: In der Nähe liegt sonst echter Sand und zählte mit.</summary>
    private static Game Field()
    {
        var g = new Game();
        g.Server.Info.Settings.FallingBlocks = false;
        var cells = Box(g, (-9, -3, -11), (18, 17, 11), Air).Select(c => c.Item1).ToList();
        List<(BlockPos, ushort)> clear = [];
        g.Server.HoldForTest(() => clear = [.. cells.Where(p => p.Y >= g.Feet.Y || Falling.IsLoose(At(g, p))).Select(p => (p, p.Y >= g.Feet.Y ? Air : Stone))]);
        g.Server.SetBlocks([.. clear]);
        g.Server.Info.Settings.FallingBlocks = true;
        return g;
    }

    /// <summary>Weiterrechnen, bis nichts mehr fällt und nichts mehr wartet; gibt die Dauer jedes Takts zurück (ms).</summary>
    private static List<double> Settle(Game g, int mostTicks = 4000)
    {
        var took = new List<double>();
        g.Server.HoldForTest(() =>
        {
            do took.Add(g.Server.StepForTest());
            while (g.Server.FallsForTest() != (0, 0) && took.Count < mostTicks);
        });
        Assert.True(took.Count < mostTicks, $"kommt zur Ruhe (nach {took.Count} Takten noch {g.Server.FallsForTest()})");
        return took;
    }

    private static List<(BlockPos, ushort)> Box(Game g, (int X, int Y, int Z) a, (int X, int Y, int Z) b, ushort id) =>
        (from y in Enumerable.Range(a.Y, b.Y - a.Y + 1) from z in Enumerable.Range(a.Z, b.Z - a.Z + 1) from x in Enumerable.Range(a.X, b.X - a.X + 1) select (g.P(x, y, z), id)).ToList();

    /// <summary>So viele Blöcke dieser Art stehen im Prüffeld; mit <paramref name="around"/> auch weit darum und darunter, samt dem, was von Natur aus dort liegt.</summary>
    private static int Standing(Game g, ushort id, bool around = false)
    {
        int n = 0;
        var cells = around ? Box(g, (-30, -20, -32), (39, 17, 32), 0) : Box(g, (-9, -3, -11), (18, 16, 11), 0);
        g.Server.HoldForTest(() => n = cells.Count(c => g.Server.BlockForTest(c.Item1) == id));
        return n;
    }

    private static int OnGround(Game g, ushort item) => g.Anna.Entities.Values.Where(e => e.Kind == EntityKind.Item && e.ItemId == item).Sum(e => e.Count);

    /// <summary>Ein Schacht aus Stein um diese Säule, damit nichts zur Seite rutscht.</summary>
    private static List<(BlockPos, ushort)> Shaft(Game g, int x, int z, int top) =>
        Box(g, (x - 1, 0, z - 1), (x + 1, top, z + 1), Stone).Where(c => c.Item1.X != g.P(x, 0, z).X || c.Item1.Z != g.P(x, 0, z).Z).ToList();

    // ---------------- Regeln ----------------

    [Test]
    public static void OnlySandAndGravelAreLoose()
    {
        var loose = BlockRegistry.All.Where(d => Falling.IsLoose(d.Id)).Where(d => !MoreBlocks.Is(d.Id)).Select(d => d.Name).Order().ToArray();
        foreach (var d in BlockRegistry.All.Where(d => MoreBlocks.Is(d.Id))) // Sand und Kies je Gestein, schmutziger Kies
            Assert.Equal(MoreSands.IsSand(d.Id) || MoreSands.IsGravel(d.Id), Falling.IsLoose(d.Id), d.Name + " fällt");
        Assert.Equal("Kies, Sand, Steiniger Sand", string.Join(", ", loose), "nur das fällt");
        foreach (ushort id in new[] { Soil.Dirt(Soil.DefaultTier), BlockIds.Clay, BlockIds.Firn, BlockIds.SnowLayer, Stone, BlockIds.Sandstone })
            Assert.True(!Falling.IsLoose(id), BlockRegistry.Get(id).Name + " bleibt stehen");
    }

    [Test]
    public static void SmallThingsToppleAndTheRestCarries()
    {
        foreach (ushort id in new[] { BlockIds.Torch, BlockIds.OilLamp, BlockIds.Sapling, BlockIds.LooseStones, BlockIds.LooseSticks, BlockIds.BerryBush })
            Assert.True(Falling.Topples(id) && Falling.LetsThrough(id), BlockRegistry.Get(id).Name + " fällt um");
        foreach (ushort id in new[] { Air, BlockIds.Water, BlockIds.TallGrass, BlockIds.SnowLayer })
            Assert.True(Falling.Yields(id) && !Falling.Topples(id), BlockRegistry.Get(id).Name + " gibt nach");
        foreach (ushort id in new[] { Stone, Sand, BlockIds.Chest, BlockIds.Vessel, BlockIds.Campfire, BlockIds.PitKiln, BlockIds.StrawBed, BlockIds.WoodDoor, BlockIds.Leaves, BlockIds.CactusStem })
            Assert.True(!Falling.LetsThrough(id), BlockRegistry.Get(id).Name + " trägt");
        Assert.True(BlockRegistry.All.All(d => ContainerRules.KindOf(d.Id) == ContainerKind.None || !Falling.LetsThrough(d.Id)), "nichts mit Inhalt wird zerdrückt");
    }

    // ---------------- Der fallende Körper ----------------

    private static ChunkMap Empty()
    {
        var map = new ChunkMap();
        for (int cy = 0; cy < 3; cy++) map.PutChunk(new Chunk(new ChunkPos(0, cy, 0)));
        return map;
    }

    private static int Drop(ChunkMap map, FallingBody body, double dt = 0.05)
    {
        for (int i = 1; i <= 2000; i++)
            if (body.Step(map, dt)) return i;
        return -1;
    }

    [Test]
    public static void BodyFallsRestsAndSwims()
    {
        var map = Empty();
        map.SetBlock(new BlockPos(5, 20, 5), Stone);
        var body = new FallingBody(new BlockPos(5, 40, 5));
        double seconds = Drop(map, body) * 0.05;
        Assert.Equal(new BlockPos(5, 21, 5), body.Cell, "er liegt auf dem Stein");
        Assert.True(body.Y == 21 && seconds is > 1.2 and < 1.8, $"19 Blöcke in {seconds:0.00} s");

        // gleiche Bahn bei jeder Bildrate: Server und Anzeige laufen im Gleichschritt
        var (slow, fast) = (new FallingBody(new BlockPos(5, 40, 5)), new FallingBody(new BlockPos(5, 40, 5)));
        for (int i = 0; i < 16; i++) slow.Step(map, 0.05);
        for (int i = 0; i < 160; i++) fast.Step(map, 0.005);
        Assert.True(System.Math.Abs(slow.Y - fast.Y) < 0.05, $"nach 0,8 s {slow.Y:0.00} und {fast.Y:0.00}");

        for (int y = 21; y < 31; y++) map.SetBlock(new BlockPos(5, y, 5), BlockIds.Water);
        var wet = new FallingBody(new BlockPos(5, 31, 5));
        double swims = Drop(map, wet) * 0.05;
        Assert.True(swims > 3 && wet.Cell.Y == 21, $"zehn Blöcke Wasser dauern {swims:0.0} s");
    }

    [Test]
    public static void BodyWaitsAtTheEdgeOfTheLoadedWorld()
    {
        var map = new ChunkMap();
        map.PutChunk(new Chunk(new ChunkPos(0, 1, 0)));
        var body = new FallingBody(new BlockPos(3, 40, 3));
        for (int i = 0; i < 200; i++) Assert.True(!body.Step(map, 0.05), "er landet nicht im Nichts");
        Assert.Equal(32, body.Cell.Y, "er wartet an der Kante");
        map.PutChunk(new Chunk(new ChunkPos(0, 0, 0)));
        Assert.True(Drop(map, body) > 0 && body.Cell.Y == 0, "ist der Chunk da, geht es weiter");
    }

    [Test]
    public static void BodySlidesSidewaysOverTheEdge()
    {
        var map = Empty();
        for (int y = 0; y < 20; y++) map.SetBlock(new BlockPos(5, y, 5), Stone);
        map.SetBlock(new BlockPos(6, 10, 5), Stone);
        var body = new FallingBody(new BlockPos(5, 20, 5), 0);
        double most = 0;
        var last = body.Position;
        for (int i = 0; i < 400 && !body.Step(map, 1 / 60.0); i++)
        {
            most = System.Math.Max(most, (body.Position - last).Length);
            last = body.Position;
        }
        Assert.Equal(new BlockPos(6, 11, 5), body.Cell, "eine Säule weiter, auf dem Stein");
        Assert.True(most < 0.35, $"kein Sprung unterwegs ({most:0.00})");
    }

    // ---------------- Fallen ----------------

    [Test]
    public static void UnderminedColumnComesDownBlockByBlock()
    {
        using var g = new Game();
        var plug = g.P(5, 0, 0);
        g.Build([.. Shaft(g, 5, 0, 6), (plug, Stone), .. Box(g, (5, 1, 0), (5, 6, 0), Sand)]);
        Settle(g);
        Assert.Equal(Sand, At(g, g.P(5, 1, 0)), "auf Stein liegt er still");
        int most = 0, ticks = 0;
        g.Server.SetBlocks((plug, Air));
        g.Server.HoldForTest(() =>
        {
            for (; ticks < 400 && (ticks < 2 || g.Server.FallsForTest() != (0, 0)); ticks++)
            {
                g.Server.StepForTest();
                most = System.Math.Max(most, g.Server.FallsForTest().InAir);
            }
        });
        for (int y = 0; y <= 5; y++) Assert.Equal(Sand, At(g, g.P(5, y, 0)), $"Säule, Höhe {y}");
        Assert.Equal(Air, At(g, g.P(5, 6, 0)), "oben ist jetzt Luft");
        Assert.True(most is > 1 and <= 6 && ticks > 10, $"nacheinander, höchstens {most} zugleich, {ticks} Takte");
        g.Wait(() => g.Anna.World.GetBlock(g.P(5, 0, 0)) == Sand && g.Anna.World.GetBlock(g.P(5, 6, 0)) == Air
                     && !g.Anna.Entities.Values.Any(e => e.Kind == EntityKind.FallingBlock), "das Spiel zeigt dasselbe, und kein fallender Block bleibt übrig");
    }

    /// <summary>Was schon ohne Halt dasteht, fällt nicht von allein, sondern erst, wenn sich daneben etwas ändert.</summary>
    [Test]
    public static void NothingFallsWithoutATouch()
    {
        using var g = Field();
        g.Server.Info.Settings.FallingBlocks = false;
        BlockPos hangs = g.P(6, 4, 2), beside = g.P(7, 4, 2);
        g.Build((hangs, Sand), (hangs.Offset(0, 1, 0), Gravel));
        Settle(g);
        Assert.Equal(Sand, At(g, hangs), "die Weltregel ist aus: er bleibt in der Luft");
        g.Server.Info.Settings.FallingBlocks = true;
        g.Server.HoldForTest(() => { for (int i = 0; i < 100; i++) g.Server.StepForTest(); });
        Assert.Equal(Sand, At(g, hangs), "auch danach fällt er nicht von allein");
        g.Build((beside, Stone));
        Settle(g);
        Assert.True(At(g, hangs) == Air && At(g, g.P(6, 0, 2)) == Sand, "ein Block daneben genügt");
        Assert.Equal(1, Standing(g, Gravel), "der Kies darüber kam mit");
        Assert.Equal(Air, At(g, hangs.Offset(0, 1, 0)), "und hängt nicht mehr oben");
    }

    /// <summary>Eine Stufe bleibt stehen; an einer hohen Wand rutscht nach, bis eine Böschung da ist, und kein Block fehlt.</summary>
    [Test]
    public static void SlopesSlipAndSingleStepsStay()
    {
        using var g = Field();
        g.Build([.. Box(g, (4, 0, -3), (8, 0, 3), Sand)]);
        Settle(g);
        Assert.Equal(35, Standing(g, Sand), "eine Lage bleibt vollständig");
        g.Server.HoldForTest(() => Assert.True(Box(g, (4, 0, -3), (8, 0, 3), Sand).All(c => At(g, c.Item1) == Sand), "und genau so liegen, wie sie war"));

        // Grube in einem Sandblock: Schicht für Schicht einen Schacht hinunter, der Trichter bildet sich ringsum
        var pile = Box(g, (3, 0, -4), (11, 6, 4), Sand);
        g.Server.Info.Settings.FallingBlocks = false;
        g.Build([.. pile]);
        g.Server.Info.Settings.FallingBlocks = true;
        int before = Standing(g, Sand), dug = 0, slipped = 0;
        for (int i = 0; i < 40; i++)
        {
            int y = Enumerable.Range(0, 7).Reverse().FirstOrDefault(h => At(g, g.P(7, h, 0)) == Sand, -1);
            if (y < 0) break;
            g.Server.SetBlocks((g.P(7, y, 0), Air));
            dug++;
            Settle(g);
        }
        slipped = dug - 7;
        Assert.True(slipped > 3, $"{slipped} Blöcke rutschten in den Schacht nach");
        g.Pump();
        Assert.Equal(before - dug, Standing(g, Sand), "keiner verloren, keiner doppelt, keiner zerfallen");
        int Top(int x) => Enumerable.Range(0, 7).Reverse().First(h => h == 0 || At(g, g.P(x, h, 0)) == Sand);
        Assert.True(Top(6) + Top(8) < 12, $"der Rand gab nach (Höhe {Top(6)} und {Top(8)} neben dem Schacht)");
    }

    /// <summary>
    /// Dasselbe im Takt des Spiels: Wer zügig weitergräbt, während noch etwas fällt, bekommt trotzdem einen Trichter. Wer auf eine Lücke
    /// wartet, in die gerade ein anderer fällt, darf nicht vergessen werden.
    /// </summary>
    [Test]
    public static void DiggingOnWhileItSlipsStillMakesACrater()
    {
        using var g = Field();
        g.Server.Info.Settings.FallingBlocks = false;
        g.Build([.. Box(g, (-6, 0, -9), (12, 5, 1), Sand)]);
        g.Server.Info.Settings.FallingBlocks = true;
        int before = Standing(g, Sand), dug = 0;
        var log = new List<string>();
        for (int i = 0; i < 60 && dug < 20; i++)
        {
            int y = -1;
            (int, int) falls = default;
            g.Server.HoldForTest(() =>
            {
                y = Enumerable.Range(0, 7).Reverse().FirstOrDefault(h => At(g, g.P(3, h, -4)) == Sand, -1);
                falls = g.Server.FallsForTest();
            });
            log.Add($"{y}/{falls.Item1}/{falls.Item2}");
            if (y >= 0)
            {
                g.Server.SetBlocks((g.P(3, y, -4), Air));
                dug++;
            }
            Thread.Sleep(250);
        }
        Settle(g);
        Assert.Equal(before - dug, Standing(g, Sand), "keiner verloren, keiner doppelt");
        Assert.True(dug >= 14, $"{dug - 6} Blöcke rutschten nach (Höhe/fallend/wartend: {string.Join(' ', log)})");
    }

    // ---------------- Landen ----------------

    [Test]
    public static void LandingCrushesPlantsAndTopplesTorches()
    {
        using var g = new Game();
        ushort soil = Soil.Grass(Soil.DefaultTier);
        g.Server.SetBlocks([.. Shaft(g, 12, 0, 1)]); // sonst rutscht der Sand vielleicht von der Truhe herunter
        g.Server.Info.Settings.FallingBlocks = false; // alles erst fertig aufstellen
        g.Build((g.P(3, -1, 0), soil), (g.P(3, 0, 0), BlockIds.TallGrass), (g.P(6, 0, 0), BlockIds.Torch), (g.P(9, 0, 0), BlockIds.SnowLayer), (g.P(12, 0, 0), BlockIds.Chest),
            (g.P(3, 4, 0), Sand), (g.P(6, 4, 0), Gravel), (g.P(9, 4, 0), BlockIds.StonySand), (g.P(12, 4, 0), Sand));
        g.Put(g.P(12, 0, 0), 0, ItemIds.Flint, 5);
        g.Server.Info.Settings.FallingBlocks = true;
        g.Server.SetBlocks([.. new[] { 3, 6, 9, 12 }.Select(x => (g.P(x, 4, 1), Stone))]); // eine Änderung daneben stößt sie an
        Settle(g);
        Assert.Equal(Sand, At(g, g.P(3, 0, 0)), "Sand statt Gras");
        Assert.Equal(Gravel, At(g, g.P(6, 0, 0)), "Kies statt Fackel");
        Assert.Equal(BlockIds.StonySand, At(g, g.P(9, 0, 0)), "steiniger Sand bleibt steiniger Sand, der Schnee ist weg");
        Assert.True(At(g, g.P(12, 0, 0)) == BlockIds.Chest && At(g, g.P(12, 1, 0)) == Sand, "auf der Truhe bleibt er liegen");
        Assert.Equal(5, g.Count(g.P(12, 0, 0), ItemIds.Flint), "ihr Inhalt ist noch da");
        g.Wait(() => OnGround(g, BlockIds.Torch) == 1, "die Fackel liegt daneben");
    }

    /// <summary>Was auf dem Sand steht, kommt als Gegenstand herunter: Fackel, Säulenkaktus mit allen Gliedern.</summary>
    [Test]
    public static void WhatStoodOnTopComesDownToo()
    {
        using var g = Field();
        BlockPos torch = g.P(4, 1, 0), cactus = g.P(8, 1, 0);
        g.Server.Info.Settings.FallingBlocks = false; // auf dem schmalen Sockel rutschte der Sand sonst schon beim Aufstellen weg
        g.Build((torch, Stone), (cactus, Stone), (torch.Offset(0, 1, 0), Sand), (cactus.Offset(0, 1, 0), Sand), (torch.Offset(0, 2, 0), BlockIds.Torch),
            (cactus.Offset(0, 2, 0), BlockIds.CactusStem), (cactus.Offset(0, 3, 0), BlockIds.CactusTop));
        g.Server.Info.Settings.FallingBlocks = true;
        g.Server.SetBlocks((torch, Air), (cactus, Air));
        Settle(g);
        Assert.Equal(2, Standing(g, Sand), "beide Blöcke liegen unten");
        foreach (var p in new[] { torch.Offset(0, 2, 0), cactus.Offset(0, 2, 0), cactus.Offset(0, 3, 0) }) Assert.Equal(Air, At(g, p), "oben steht nichts mehr in der Luft");
        g.Wait(() => OnGround(g, BlockIds.Torch) == 1, "die Fackel ist mitgekommen");
    }

    /// <summary>Während er fällt, baut jemand unten zu: Er nimmt die nächste freie Stelle darüber. Ist die ganze Säule voll, wird er ein Gegenstand.</summary>
    [Test]
    public static void TakenTargetPushesItUpOrMakesItAnItem()
    {
        using var g = Field();
        void DropAndFill(ushort id, int upTo)
        {
            g.Server.SetBlocks((g.P(5, 6, 0), id));
            g.Server.HoldForTest(() => { for (int i = 0; i < 4; i++) g.Server.StepForTest(); });
            Assert.Equal(1, g.Server.FallsForTest().InAir, "er fällt gerade");
            g.Server.SetBlocks([.. Box(g, (5, 0, 0), (5, upTo, 0), Stone)]);
        }
        g.Server.SetBlocks([.. Shaft(g, 5, 0, 7)]);
        DropAndFill(Sand, 5);
        Settle(g);
        Assert.Equal(Sand, At(g, g.P(5, 6, 0)), "er liegt wieder oben auf");

        g.Server.SetBlocks([.. Box(g, (5, 0, 0), (5, 6, 0), Air)]);
        DropAndFill(Gravel, 7);
        Settle(g);
        Assert.Equal(0, Standing(g, Gravel), "kein Platz mehr");
        g.Wait(() => OnGround(g, Gravel) == 1, "er liegt als Gegenstand da");
    }

    [Test]
    public static void SinksThroughWater()
    {
        using var g = new Game();
        g.Server.SetBlocks([.. Shaft(g, 5, 0, 7), .. Box(g, (5, 0, 0), (5, 4, 0), BlockIds.Water), (g.P(5, 6, 0), Sand)]);
        int ticks = Settle(g).Count;
        Assert.Equal(Sand, At(g, g.P(5, 0, 0)), "er liegt auf dem Grund");
        Assert.True(ticks > 30, $"im Wasser sinkt er langsam ({ticks} Takte)");
        Assert.True(BlockRegistry.IsLiquid(At(g, g.P(5, 1, 0))), "darüber steht noch Wasser");
    }

    // ---------------- Andere Wege, einen Block wegzunehmen ----------------

    [Test]
    public static void WashPanLetsTheColumnDown()
    {
        using var g = new Game();
        BlockPos sand = g.P(2, 0, 0), roof = g.P(2, 1, 0);
        g.Server.Info.Settings.FallingBlocks = false; // der Kies soll auf seinem Stein liegen bleiben, bis der Stein fehlt
        g.Build([.. Box(g, (3, 0, -1), (3, 5, 1), Stone), (sand, Sand), (roof.Offset(0, 1, 0), Stone), (roof.Offset(0, 2, 0), Gravel)]);
        g.Anna.SendChat("/gib " + ItemRegistry.Get(ItemIds.WashPan).Key + " 1");
        g.Wait(() => Enumerable.Range(0, Inventory.HotbarSize).Any(i => g.Anna.Inventory[i].Id == ItemIds.WashPan), "Pfanne in der Hand");
        int slot = Enumerable.Range(0, Inventory.HotbarSize).First(i => g.Anna.Inventory[i].Id == ItemIds.WashPan);
        g.Anna.SelectSlot(slot);
        g.Anna.UseBlock(sand);
        g.Wait(() => At(g, sand) == Air, "der Sand ist in der Pfanne");
        g.Server.Info.Settings.FallingBlocks = true;
        g.Server.SetBlocks((roof.Offset(0, 1, 0), Air));
        g.Wait(() => At(g, sand) == Gravel, "und der Kies darüber fällt in das Loch");
    }

    // ---------------- Treffen und Verschütten ----------------

    [Test]
    public static void FallingBlocksHurtByHeight()
    {
        Assert.True(Falling.Hurt(Sand, 1) < 0.5f && Falling.Hurt(Sand, 10) < Falling.Hurt(Gravel, 10) && Falling.Hurt(Gravel, 60) <= Falling.MostHurt, "Sand wenig, Kies mehr, nie sofort tödlich");
        using var g = new Game();
        Assert.True(Vitals.CauseText(DamageCause.FallingSand).Contains("Sand") && Vitals.CauseText(DamageCause.Buried).Contains("erstickt"), "beide Todesursachen haben einen Text");
        float full = 0;
        g.Wait(() => g.Anna.Stats is { } s && (full = s.Health) > 0, "Lebenspunkte");
        g.Server.SetBlocks((g.Feet.Offset(0, 7, 0), Gravel));
        g.Wait(() => g.Anna.Stats!.Health < full - 1.5f, "Kies aus sieben Blöcken Höhe tut weh");
        Assert.True(g.Anna.Stats!.Health > full - 4, $"aber nur einmal und mäßig ({full:0.0} auf {g.Anna.Stats.Health:0.0})");
    }

    /// <summary>Wer tief genug steckt, dem geht die Luft aus wie unter Wasser; danach nimmt er Schaden.</summary>
    [Test]
    public static void BuriedPlayersRunOutOfAir()
    {
        var vitals = new Vitals(new WorldSettings());
        var damage = new List<(float Amount, DamageCause Cause)>();
        var input = new VitalsInput(0, false, 15, Buried: true);
        for (int i = 0; i < vitals.MaxAir * 20 - 2; i++) vitals.Tick(0.05, input, damage);
        Assert.Equal(0, damage.Count, "solange die Luft reicht, geschieht nichts");
        for (int i = 0; i < 60; i++) vitals.Tick(0.05, input, damage);
        Assert.True(damage.Count is 2 or 3 && damage.All(d => d.Cause == DamageCause.Buried), $"danach jede Sekunde Schaden ({damage.Count})");

        using var g = new Game();
        g.Build([.. Shaft(g, 0, 0, 2), .. Box(g, (0, 0, 0), (0, 2, 0), Sand)]); // im Schacht, sonst rutscht der Sand am Kopf vielleicht zur Seite
        g.Wait(() => g.Anna.Stats is { } s && s.Air < s.MaxAir - 0.5f, "Annas Kopf steckt im Sand, die Luft wird weniger");
        g.Build([.. Box(g, (0, 0, 0), (0, 2, 0), Air)]);
        g.Wait(() => g.Anna.Stats is { } s && s.Air >= s.MaxAir, "ausgegraben atmet sie wieder");
    }

    /// <summary>Ein Block an den Füßen hebt den Körper sanft hinauf, am Rand schiebt er ihn zur Seite; tief verschüttet bleibt er, bis er gräbt.</summary>
    [Test]
    public static void BodyWorksItselfFree()
    {
        var map = Empty();
        for (int z = 0; z < 32; z++)
        for (int x = 0; x < 32; x++) map.SetBlock(new BlockPos(x, 9, z), Stone);
        var body = new PlayerBody { Position = new Vec3d(5.5, 10, 5.5) };
        double Lift(int frames)
        {
            double fastest = 0;
            for (int i = 0; i < frames; i++)
            {
                double y = body.Position.Y;
                body.Step(map, default, 1 / 60.0);
                fastest = System.Math.Max(fastest, body.Position.Y - y);
            }
            return fastest;
        }
        Lift(10);
        map.SetBlock(new BlockPos(5, 10, 5), Sand);
        double jump = Lift(40);
        Assert.True(System.Math.Abs(body.Position.Y - 11) < 0.01 && jump < 0.1, $"sanft hinauf ({jump:0.00} je Bild, Füße {body.Position.Y:0.00})");

        body.Position = new Vec3d(8.1, 10, 5.5);
        map.SetBlock(new BlockPos(7, 10, 5), Sand);
        Lift(40);
        Assert.True(body.Position.X >= 8.29 && body.Position.Y < 10.01, "nur am Rand getroffen: zur Seite, nicht hinauf");

        body.Position = new Vec3d(12.5, 10, 12.5);
        for (int y = 10; y < 13; y++) map.SetBlock(new BlockPos(12, y, 12), Gravel);
        Lift(60);
        Assert.True(body.Position.Y < 10.01, "drei Blöcke tief verschüttet kommt niemand von allein heraus");
        Assert.True(VoxelRaycast.Cast(map, body.Eye, body.LookDirection, 5, VoxelRaycast.IsSelectable) is { } hit && hit.Block == new BlockPos(12, 11, 12), "aber er trifft den Block um seinen Kopf");
        map.SetBlock(new BlockPos(12, 11, 12), Air);
        map.SetBlock(new BlockPos(12, 12, 12), Air);
        Lift(60);
        Assert.True(System.Math.Abs(body.Position.Y - 11) < 0.01, "freigegraben steht er auf dem letzten Block");
    }

    [Test]
    public static void AnimalsComeOutOnTop()
    {
        using var g = Field();
        g.Build([.. Shaft(g, 6, 0, 7)]); // eng: zur Seite kann es nicht weg
        int pig = g.Server.SpawnAnimalForTest(EntityKind.Pig, 0, g.P(6, 0, 0).Center with { Y = g.Feet.Y });
        (EntityKind Kind, Vec3d At)[] Near() => g.Server.CreaturesNearForTest(g.P(6, 2, 0).Center, 6);
        for (int n = 0; n < 4; n++)
        {
            g.Server.SetBlocks((g.P(6, 7, 0), Sand));
            Settle(g);
        }
        g.Server.HoldForTest(() => { for (int i = 0; i < 40; i++) g.Server.StepForTest(); });
        Assert.Equal(4, Standing(g, Sand), "alle vier Blöcke liegen im Schacht");
        foreach (var (_, at) in Near()) Assert.True(!Falling.IsLoose(At(g, at.ToBlockPos())) && at.Y >= g.Feet.Y + 3.9, $"es steht oben auf dem Sand ({at.Y - g.Feet.Y:0.0})");
        Assert.True(Near().Length == 1 || g.Server.AnimalForTest(pig) is null, "das Schwein ist noch da oder erschlagen, nie verschwunden");
    }

    /// <summary>Ein stehender Karren kommt samt Ladung oben auf den Sand; ein Boot trägt keinen Block, er zerfällt darauf zum Gegenstand.</summary>
    [Test]
    public static void CartsAndBoatsDoNotGetStuck()
    {
        using var g = Field();
        g.Server.SetSlotForTest("Anna", 0, new ItemStack(ItemIds.Cart, 1));
        g.Wait(() => g.Anna.Inventory[0].Id == ItemIds.Cart, "Karren in der Hand");
        g.Anna.SelectSlot(0);
        var under = g.P(2, -1, 0);
        g.Build((under, Stone));
        g.Anna.UseBlock(under);
        g.Wait(() => g.Server.Carts().Length == 1, "der Karren steht");
        g.Server.Info.Settings.FallingBlocks = false;
        g.Build([.. Shaft(g, 2, 0, 6).Where(c => c.Item1.Y > g.Feet.Y), (g.P(2, 5, 0), Sand), (g.P(2, 6, 0), Sand)]);
        g.Server.Info.Settings.FallingBlocks = true;
        g.Server.SetBlocks((g.P(2, 5, 1), BlockIds.Sandstone)); // eine Änderung daneben stößt sie an
        Settle(g);
        g.Server.HoldForTest(() => { for (int i = 0; i < 40; i++) g.Server.StepForTest(); });
        var cart = g.Server.Carts().Single().Position;
        Assert.True(At(g, cart.ToBlockPos()) == Air && cart.Y - g.Feet.Y > 1.9, $"der Karren steht oben auf beiden Blöcken ({cart.Y - g.Feet.Y:0.0})");
        Assert.Equal(2, Standing(g, Sand), "beide Blöcke liegen darunter");

        g.Server.SpawnBoatForTest(BoatKind.Raft, g.P(12, 0, 0).Center with { Y = g.Feet.Y }, 0);
        g.Server.Info.Settings.FallingBlocks = false;
        g.Build((g.P(12, 6, 0), Sand));
        g.Server.Info.Settings.FallingBlocks = true;
        g.Server.SetBlocks((g.P(12, 6, 1), Stone));
        Settle(g);
        Assert.Equal(2, Standing(g, Sand), "auf dem Boot bleibt kein Block");
        g.Wait(() => OnGround(g, Sand) == 1, "er liegt als Gegenstand da");
        Assert.Equal(1, g.Server.BoatsForTest().Length, "das Boot ist noch da");
    }

    // ---------------- Nie verlieren, nie verdoppeln ----------------

    /// <summary>Mitten im Fallen beenden und wieder laden: Jeder Block ist genau einmal da.</summary>
    [Test]
    public static void SavingMidFallKeepsEveryBlock()
    {
        string dir = MechanicsTests.TempDir();
        ServerOptions Options() => new() { WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false };
        BlockPos feet;
        int inAir = 0;
        List<BlockPos> field;
        using (var server = new GameServer(Options()))
        {
            server.Start();
            using var anna = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            feet = anna.StartPosition.ToBlockPos();
            Assert.Eventually(() => anna.World.HasChunk(feet.Chunk), () => anna.Poll(_ => { }), "Chunks");
            field = (from y in Enumerable.Range(-1, 16) from z in Enumerable.Range(-6, 13) from x in Enumerable.Range(2, 13) select feet.Offset(x, y, z)).ToList();
            server.SetBlocks([.. field.Select(p => (p, p.Y < feet.Y ? Stone : Air))]);
            server.SetBlocks([.. field.Where(p => p.Y >= feet.Y + 9 && p.Y < feet.Y + 12 && p.X > feet.X + 4 && p.X < feet.X + 10 && System.Math.Abs(p.Z - feet.Z) < 3).Select(p => (p, Gravel))]);
            server.HoldForTest(() =>
            {
                for (int i = 0; i < 12; i++) server.StepForTest();
                inAir = server.FallsForTest().InAir;
                server.SaveForTest(); // wie die Sicherung im Spiel
                Assert.Equal(0, server.FallsForTest().InAir, "vor dem Speichern liegt alles");
                for (int i = 0; i < 4; i++) server.StepForTest(); // es geht weiter: beim Beenden ist wieder etwas in der Luft
            });
            Assert.True(inAir > 20, $"{inAir} Blöcke waren in der Luft");
        }
        using (var server = new GameServer(Options()))
        {
            server.Start();
            using var anna = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            Assert.Eventually(() => anna.World.HasChunk(feet.Chunk) && field.All(p => anna.World.HasChunk(p.Chunk)), () => anna.Poll(_ => { }), "Chunks");
            server.HoldForTest(() =>
            {
                var gravel = field.Where(p => server.BlockForTest(p) == Gravel).ToList();
                Assert.Equal(75, gravel.Count, "alle 75 Blöcke sind noch da");
                foreach (var p in gravel) Assert.True(!Falling.Yields(server.BlockForTest(p.Offset(0, -1, 0))), $"und keiner hängt in der Luft ({p})");
            });
        }
        MechanicsTests.Cleanup(dir);
    }

    /// <summary>2000 Blöcke verlieren auf einmal den Halt: höchstens 200 in der Luft, keiner fehlt, und der Server stockt nicht.</summary>
    [Test]
    public static void TwoThousandBlocksAtOnce()
    {
        using var g = Field();
        // eine schwebende Platte, 20 × 13 × 8 = 2080 Blöcke, über dem Prüffeld
        var slab = Box(g, (-5, 9, -6), (14, 16, 6), Sand);
        g.Server.Info.Settings.FallingBlocks = false;
        var plate = Box(g, (-5, 8, -6), (14, 8, 6), Stone);
        g.Build([.. plate, .. slab]);
        g.Server.HoldForTest(() => { for (int i = 0; i < 40; i++) g.Server.StepForTest(); });
        g.Server.Info.Settings.FallingBlocks = true;
        Assert.Equal(slab.Count, Standing(g, Sand), "die Platte steht");
        int before = Standing(g, Sand, around: true);
        var took = new List<double>();
        int most = 0;
        g.Server.SetBlocks([.. plate.Select(c => (c.Item1, Air))]); // der ganze Boden darunter verschwindet in einem Takt
        g.Server.HoldForTest(() =>
        {
            do
            {
                took.Add(g.Server.StepForTest());
                most = System.Math.Max(most, g.Server.FallsForTest().InAir);
            }
            while (g.Server.FallsForTest() != (0, 0) && took.Count < 6000);
        });
        int items = 0;
        g.Pump();
        g.Wait(() => !g.Anna.Entities.Values.Any(e => e.Kind == EntityKind.FallingBlock), "beim Spieler ist alles gelandet");
        items = OnGround(g, Sand);
        took.Sort();
        Console.WriteLine($"        2080 Blöcke, {items} als Gegenstand: {took.Count} Takte ({took.Count / 20.0:0} s), Takt im Mittel {took.Average():0.00} ms, 99 von 100 unter {took[(int)(took.Count * 0.99)]:0.0} ms, längster {took[^1]:0.0} ms, höchstens {most} in der Luft");
        Assert.True(most <= Falling.MostInAir && most > 100, $"höchstens {Falling.MostInAir} in der Luft ({most})");
        Assert.Equal(before, Standing(g, Sand, around: true) + items, "kein Block verloren, keiner doppelt");
        Assert.True(took.Average() < 15 && took[(int)(took.Count * 0.99)] < 50, $"der Server stockt nicht (im Mittel {took.Average():0.0} ms)");
    }
}
