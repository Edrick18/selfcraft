using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Das Kesselhaus auf dem Server: Druck, Abnehmer, Schmieden von Truhe zu Truhe, Heizen, Setzen und Speichern.</summary>
public static partial class SteamNetTests
{
    /// <summary>Server mit Anna, hoch über dem Start; das Feuer (und damit Druck, Hammer und Wärme) geht zehnmal so schnell.</summary>
    private sealed class Game : IDisposable
    {
        public readonly GameServer Server;
        public readonly GameClient Anna;
        public readonly BlockPos At;
        public string LastChat = "";
        private readonly string _dir;
        private readonly bool _keep;

        public Game(string? dir = null)
        {
            _keep = dir is not null;
            _dir = dir ?? MechanicsTests.TempDir();
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = _dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback,
                ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false, QuickIgnite = true, FireSpeed = 10,
            });
            Server.AirTemperatureForTest = 5;
            Server.Start();
            Anna = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            At = MechanicsTests.Area(Anna, Pump);
        }

        public void Pump() => Anna.Poll(e => { if (e is ClientEvent.Chat c) LastChat = c.Text; });

        /// <summary>Wartet höchstens so viele Sekunden im Spiel.</summary>
        public void Wait(Func<bool> condition, Func<string> what, double seconds = 15)
        {
            long until = Server.TickForTest + (long)(seconds * GameServer.TicksPerSecond);
            bool ok = false;
            Assert.Eventually(() => (ok = condition()) || Server.TickForTest >= until, Pump, "der Server steht", 600_000);
            Assert.True(ok, $"{what()} (nach {seconds} s im Spiel nicht erfüllt)");
        }

        public void Wait(Func<bool> condition, string what, double seconds = 15) => Wait(condition, () => what, seconds);

        public void Ticks(int n)
        {
            long until = Server.TickForTest + n;
            Assert.Eventually(() => Server.TickForTest >= until, Pump, "der Server steht", 600_000);
        }

        public void Set(params (BlockPos Pos, ushort Id)[] blocks)
        {
            Wait(() => blocks.All(b => Anna.World.HasChunk(b.Pos.Chunk)), "geladen");
            Server.SetBlocks(blocks);
            bool Same(ushort seen, ushort id) => seen == id || Modern.KindAt(id) is not null && Modern.ItemOf(seen) == Modern.ItemOf(id);
            Wait(() => Same(Block(blocks[^1].Pos), blocks[^1].Id), () => $"aufgebaut: {blocks[^1].Id}, Anna sieht {Block(blocks[^1].Pos)}");
        }

        public ushort Block(BlockPos p) => Anna.World.GetBlock(p);
        public string Info(BlockPos p) => Server.FurnaceInfoForTest(p) ?? "";
        public int Count(BlockPos p, ushort id) => Server.ContainerSlotsForTest(p).Where(s => s.Id == id).Sum(s => s.Count);

        public void Fire(BlockPos at, int coal = 60)
        {
            Server.PutInContainerForTest(at, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, coal));
            Server.LightForTest(at);
        }

        public void Hold(ushort item, int count = 1)
        {
            Server.SetSlotForTest("Anna", 0, new ItemStack(item, count));
            Anna.SelectSlot(0);
            Wait(() => Anna.Inventory[0].Id == item && Anna.Inventory[0].Count == count && Anna.Inventory.Selected == 0, "in der Hand");
        }

        /// <summary>Anna steht dort und schaut in diese Richtung (0 Norden, 1 Osten, 2 Süden, 3 Westen).</summary>
        public void Stand(BlockPos feet, int look)
        {
            var to = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
            Anna.SendChat(FormattableString.Invariant($"/tp {to.X} {to.Y} {to.Z}"));
            Wait(() => Server.PositionForTest("Anna") is { } p && (p - to).Length < 0.6, "Anna steht da");
            Anna.SendMove(to, Enumerable.Range(0, 4).Select(i => (float)(i * Math.PI / 2)).First(y => Doors.FacingFromYaw(y) == look), 0);
            Ticks(4);
        }

        public void Dispose()
        {
            Anna.Dispose();
            Server.Dispose();
            if (!_keep) MechanicsTests.Cleanup(_dir);
        }
    }

    /// <summary>Boden aus Stein unter (und bis <paramref name="height"/> Blöcke Luft über) einem Rechteck ab <paramref name="o"/>.</summary>
    private static IEnumerable<(BlockPos, ushort)> Floor(BlockPos o, int x0, int z0, int x1, int z1, int height = 0)
    {
        for (int x = x0; x <= x1; x++)
            for (int z = z0; z <= z1; z++)
            {
                yield return (o.Offset(x, -1, z), BlockIds.Stone);
                for (int y = 0; y < height; y++) yield return (o.Offset(x, y, z), BlockIds.Air);
            }
    }

    // ---------------- Kessel ----------------

    [Test]
    public static void TheBoilerNeedsFireAndWater()
    {
        using var g = new Game();
        var o = g.At;
        BlockPos front = o, rear = o.Offset(1, 0, 0), water = o.Offset(2, 0, 0);
        g.Set([.. Floor(o, -1, -1, 3, 1, 3), .. Boiler(front, 1)]);
        g.Fire(front);
        g.Wait(() => Modern.IsOn(g.Block(front)) && Modern.IsOn(g.Block(rear)), "beide Hälften zeigen das Feuer");
        g.Ticks(40);
        Assert.Equal(0.0, g.Server.BoilerForTest(front).Pressure, "ohne Wasser kein Druck");
        Assert.True(g.Info(front).Contains("Wasser fehlt"), g.Info(front));

        g.Server.SetBlocks((water.Offset(0, 0, 1), BlockIds.Stone), (water.Offset(0, 0, -1), BlockIds.Stone), (water.Offset(1, 0, 0), BlockIds.Stone), (water, BlockIds.Water));
        g.Wait(() => g.Server.BoilerForTest(rear).Pressure > 0.3, () => $"mit Wasser steigt der Druck: {g.Info(front)}");
        Assert.True(g.Info(front).Contains("Druck") && g.Info(front).Contains("Wasser: daneben") && g.Info(front).Contains("Dampf: "), g.Info(front));
        g.Wait(() => g.Server.BoilerForTest(front) is { Blowing: true }, "bei vollem Druck bläst das Ventil ab");
        g.Wait(() => Steam.ReadGauge(g.Anna.WorksRate(front)).Blowing, "und Anna erfährt es");
        g.Wait(() => g.Server.BoilerForTest(front) is { Blowing: false, Pressure: > 0.9 }, "das Ventil schließt wieder");

        // Das Feuer geht aus: Der Druck sinkt langsam, die Blöcke werden kalt
        g.Server.PutInContainerForTest(front, ContainerRules.FuelSlot, ItemStack.Empty);
        g.Wait(() => !Modern.IsOn(g.Block(front)) && !Modern.IsOn(g.Block(rear)), "ausgebrannt", 400);
        double left = g.Server.BoilerForTest(front).Pressure;
        g.Ticks(100);
        Assert.True(g.Server.BoilerForTest(front).Pressure is var later && later < left && later > left - 0.2, $"kalt sinkt der Druck langsam: {left:0.00} auf {later:0.00}");
        Assert.True(System.Math.Abs(g.Anna.WorksRate(front) - later) < 0.05, "die Nadel folgt");
    }

    [Test]
    public static void WaterComesThroughThePipeAndLowPressureSavesFuel()
    {
        using var g = new Game();
        var o = g.At;
        // Pumpe am Wasser, ein Rohr führt ans Ende des Kessels; Kraft vom Windrad
        BlockPos front = o, pump = o.Offset(4, 0, 0);
        g.Set([.. Floor(o, -1, -1, 6, 1, 3), .. Boiler(front, 1), (o.Offset(2, 0, 0), BlockIds.WaterPipe), (o.Offset(3, 0, 0), BlockIds.WaterPipe),
            (pump.Offset(1, 0, 1), BlockIds.Stone), (pump.Offset(1, 0, -1), BlockIds.Stone), (pump.Offset(2, 0, 0), BlockIds.Stone), (pump.Offset(1, 0, 0), BlockIds.Water),
            (pump, Facings.Make(BlockIds.Pump, 3)), (pump.Offset(0, 1, 0), BlockIds.AxleY), (pump.Offset(0, 2, 0), BlockIds.AxleY), (pump.Offset(0, 3, 0), PowerNet.Gear(3, 5))]);
        g.Fire(front);
        g.Ticks(40);
        Assert.Equal(0.0, g.Server.BoilerForTest(front).Pressure, "die Pumpe steht noch");
        g.Server.SetBlocks((pump.Offset(0, 3, -1), Rotors.Make(RotorKind.WindSmall, 1, 2)));
        g.Wait(() => g.Server.BoilerForTest(front).Pressure > 0.1, () => $"das Speisewasser kommt durch das Rohr: {g.Info(front)} / {g.Server.WaterAt(o.Offset(1, 0, 0))}", 30);
        Assert.True(g.Server.WaterAt(o.Offset(1, 0, 0)) is { } share && share.Got >= Steam.BoilerWater - 0.01, "so viel, wie er braucht");
        Assert.True(g.Info(front).Contains("über Rohre"), g.Info(front));
    }

    // ---------------- Dampfmaschine und Dampfherd ----------------

    [Test]
    public static void EnginesRunWithoutTheirOwnFire()
    {
        using var g = new Game();
        var o = g.At;
        BlockPos front = o;
        ushort engine = Enumerable.Range(0, 4).Select(f => Engine(f)).First(e => WaterNet.FeedDir(e) == 5);
        BlockPos[] engines = [o.Offset(2, 1, 1), o.Offset(4, 1, 1), o.Offset(6, 1, 1)];
        g.Set([.. Floor(o, -1, -1, 7, 2, 4), .. Boiler(front, 1), .. Enumerable.Range(0, 7).Select(i => (o.Offset(i, 1, 0), Main)), .. engines.Select(e => (e, engine))]);
        g.Server.SetPressureForTest(front, 0.9);
        g.Wait(() => g.Block(engines[0]) == engine + (BlockIds.SteamEngineLit - BlockIds.SteamEngine) || Facings.Base(g.Block(engines[0])) == BlockIds.SteamEngineLit, "die erste sieht aus wie laufend");
        g.Wait(() => Facings.Base(g.Block(engines[1])) == BlockIds.SteamEngineLit, "die zweite auch");
        Assert.Equal(BlockIds.SteamEngine, Facings.Base(g.Block(engines[2])), "für die dritte reicht es nicht");
        g.Wait(() => g.Server.PowerAt(engines[0]).Supply == Mechanics.SteamEnginePower, () => $"ohne Feuer und Wasser volle Kraft: {g.Server.PowerAt(engines[0])}");
        Assert.True(g.Info(engines[0]).Contains("Dampf aus der Leitung"), g.Info(engines[0]));
        Assert.Equal(0, g.Count(engines[0], ItemIds.Coal), "kein Brennstoff");
        var net = g.Server.SteamNetForTest(front)!.Value;
        Assert.True(net.Supply == Steam.BoilerSteam && net.Loss == 7 * Steam.PipeLoss && net.Served.Count == 2 && net.Wanted == 3 * Steam.EngineSteam, $"Netz: {net}");

        // Eigenes Feuer geht vor: Dann braucht sie keinen Dampf, und die dritte bekommt ihn
        g.Fire(engines[1]);
        g.Wait(() => Facings.Base(g.Block(engines[2])) == BlockIds.SteamEngineLit, "die dritte läuft, weil die zweite selbst feuert");
        // ohne Wasser gibt die zweite mit eigenem Feuer nichts, wie immer
        g.Wait(() => g.Server.PowerAt(engines[1]).Supply == 0, "eigenes Feuer braucht eigenes Wasser");

        // Der Druck ist weg: Die Maschinen ohne Feuer stehen wieder
        g.Server.SetPressureForTest(front, 0.05);
        g.Wait(() => Facings.Base(g.Block(engines[0])) == BlockIds.SteamEngine && Facings.Base(g.Block(engines[2])) == BlockIds.SteamEngine, "ohne Druck stehen sie");
        g.Wait(() => g.Server.PowerAt(engines[0]).Supply == 0, "und geben keine Kraft");
        Assert.Equal(BlockIds.SteamEngineLit, Facings.Base(g.Block(engines[1])), "die mit eigenem Feuer brennt weiter");
    }

    [Test]
    public static void TheRangeCooksOnPipedSteam()
    {
        using var g = new Game();
        var o = g.At;
        var kind = Stoves.Kinds.Single(k => k.Steam);
        // der Herd steht südlich der Leitung, sein Anschluss zeigt nach Norden
        ushort stove = Enumerable.Range(0, 4).Select(f => Facings.Make(kind.First, f)).First(id => PowerNet.FacingDir(Facings.Of(id)) == 5);
        var at = o.Offset(2, 1, 1);
        g.Set([.. Floor(o, -1, -1, 4, 2, 4), .. Boiler(o, 1), .. Enumerable.Range(0, 3).Select(i => (o.Offset(i, 1, 0), Main)), (at, stove)]);
        Assert.True(!Stoves.IsLit(g.Block(at)), "kalt");
        g.Server.SetPressureForTest(o, 0.9);
        g.Wait(() => Stoves.IsLit(g.Block(at)), "der Dampfherd heizt mit Dampf aus der Leitung");
        g.Server.SetPressureForTest(o, 0);
        g.Wait(() => !Stoves.IsLit(g.Block(at)), "ohne Druck nicht mehr");
    }

    // ---------------- Dampfhammer ----------------

    /// <summary>Truhe mit kalten Barren → Greifer → Esse → Greifer → Amboss unter dem Dampfhammer → Greifer → Truhe: ein Werkzeugkopf und Plättchen, ohne einen Handgriff.</summary>
    [Test]
    public static void ToolHeadsAndArmorPlatesFromChestToChest()
    {
        using var g = new Game();
        var o = g.At;
        BlockPos from = o, forge = o.Offset(2, 0, 0), anvil = o.Offset(4, 0, 0), to = o.Offset(6, 0, 0), hammer = anvil.Offset(0, 1, 0);
        BlockPos boiler = o.Offset(0, 0, -3), engine = o.Offset(0, 1, -1), water = o.Offset(2, 0, -3);
        ushort east = (ushort)(BlockIds.Grabber + 1);
        g.Set([.. Floor(o, -2, -5, 7, 2, 5),
            (from, BlockIds.Chest), (o.Offset(1, 0, 0), east), (forge, BlockIds.Forge), (o.Offset(3, 0, 0), east), (anvil, Facings.Make(BlockIds.Anvil, 0)), (o.Offset(5, 0, 0), east), (to, BlockIds.Chest),
            // Wasser am Kessel, ringsum gefasst
            (water.Offset(1, 0, 0), BlockIds.Stone), (water.Offset(0, 0, 1), BlockIds.Stone), (water.Offset(0, 0, -1), BlockIds.Stone), (water, BlockIds.Water), .. Boiler(boiler, 1),
            // Dampf vom Dom: nach Westen zur Maschine, oben nach Osten zum Hammer
            (boiler.Offset(0, 1, 0), Main), (o.Offset(-1, 1, -3), Main), (o.Offset(-1, 1, -2), Main), (o.Offset(-1, 1, -1), Main), (engine, Engine(2)),
            .. Enumerable.Range(0, 5).Select(i => (o.Offset(i, 2, -3), Main)), (o.Offset(4, 2, -2), Main), (o.Offset(4, 2, -1), Main),
            // eine Welle treibt die drei Greifer und geht über den Hammer hinweg
            (o.Offset(0, 1, 0), PowerNet.Gear(0, 5)), (o.Offset(1, 1, 0), BlockIds.Distributor), (o.Offset(2, 1, 0), BlockIds.Axle), (o.Offset(3, 1, 0), BlockIds.Distributor),
            (o.Offset(3, 2, 0), BlockIds.AxleY), (o.Offset(3, 3, 0), PowerNet.Gear(0, 3)), (o.Offset(4, 3, 0), BlockIds.Axle), (o.Offset(5, 3, 0), PowerNet.Gear(1, 3)),
            (o.Offset(5, 2, 0), BlockIds.AxleY), (o.Offset(5, 1, 0), BlockIds.AxleY),
            (hammer.Offset(0, 1, 0), BlockIds.SteamHammerTop), (hammer, BlockIds.SteamHammer)]);
        g.Fire(boiler);
        g.Wait(() => g.Server.PowerAt(o.Offset(5, 0, 0)).Ratio >= 1 && g.Server.PowerAt(o.Offset(1, 0, 0)).Ratio >= 1,
            () => $"die Dampfmaschine am Netz treibt alle Greifer: {g.Info(boiler)} / {g.Info(engine)}", 60);
        g.Fire(forge);

        var pick = Forging.For(Iron).Single(r => r.Output.Id == Metals.Tool(Metal.Iron, MetalTool.Pickaxe));
        var plates = Forging.For(Iron).Single(r => ArmorParts.IsPlatelets(r.Output.Id));
        var blade = Forging.For(Iron).Single(r => r.Output.Id == ToolForms.Of(Metal.Iron, ToolForm.Longsword));
        foreach (var recipe in (SmithRecipe[])[pick, plates, blade])
        {
            g.Server.SetContainerSettingForTest(anvil, recipe.Id + 1, 0);
            Assert.True(g.Info(hammer).Contains(recipe.Name), $"der Hammer nennt die Vorlage: {g.Info(hammer)}");
            g.Server.PutInContainerForTest(from, 0, new ItemStack(Iron, recipe.Ingots));
            g.Wait(() => g.Count(to, Selfcraft.Core.Content.ToolHeads.HeadOf(recipe.Output.Id)) == recipe.Output.Count,
                () => $"{recipe.Name} in der Truhe: {g.Info(hammer)} / {g.Info(forge)} / {g.Info(boiler)}", 240);
        }
        Assert.True(g.Count(from, Iron) == 0 && g.Count(forge, Iron) == 0 && g.Count(to, Iron) == 0 && g.Server.LooseItemCount(Iron) == 0, "kein Barren übrig");
        Assert.Equal(0, g.Server.SmithPieceCount, "kein Schmiedestück bleibt zurück");
    }

    [Test]
    public static void TheHammerWaitsWithoutSteam()
    {
        using var g = new Game();
        var o = g.At;
        BlockPos anvil = o.Offset(3, 0, 0), hammer = anvil.Offset(0, 1, 0);
        g.Set([.. Floor(o, -1, -1, 5, 1, 5), .. Boiler(o, 1), (o.Offset(0, 1, 0), Main), (o.Offset(0, 2, 0), Main), (o.Offset(1, 2, 0), Main), (o.Offset(2, 2, 0), Main),
            (anvil, Facings.Make(BlockIds.Anvil, 0)), (hammer, (ushort)(BlockIds.SteamHammer + 3)), (hammer.Offset(0, 1, 0), (ushort)(BlockIds.SteamHammerTop + 3))]);
        Assert.True(g.Info(hammer).Contains("leer") && g.Info(hammer.Offset(0, 1, 0)) == g.Info(hammer), $"leerer Amboss: {g.Info(hammer)}");
        g.Server.PutInContainerForTest(anvil, ContainerRules.AnvilInputSlot, Heat.With(new ItemStack(ItemIds.Bloom, 1), 1300));
        g.Wait(() => g.Info(hammer).Contains("Kein Dampf"), () => $"ohne Dampf: {g.Info(hammer)}");
        Assert.True(g.Anna.WorksRate(hammer) == 0, "er steht");
        g.Server.SetPressureForTest(o, 0.9);
        g.Wait(() => g.Anna.WorksRate(hammer) > 0, () => $"mit Dampf schlägt er: {g.Info(hammer)}");
        g.Wait(() => g.Count(anvil, Iron) == 1, () => $"aus der Luppe wird ein Barren: {g.Info(hammer)}");
        g.Wait(() => g.Anna.WorksRate(hammer) == 0, "danach steht er wieder");
        g.Wait(() => g.Server.SteamNetForTest(o) is { Wanted: 0 }, "und braucht keinen Dampf");
    }

    // ---------------- Heizkörper ----------------

    /// <summary>Raum aus Brettern, 4 × 3 × 4 Blöcke Luft ab <paramref name="o"/>, ringsum zu.</summary>
    private static IEnumerable<(BlockPos, ushort)> Hall(BlockPos o)
    {
        for (int x = -1; x <= 4; x++)
            for (int y = -1; y <= 3; y++)
                for (int z = -1; z <= 4; z++)
                    yield return (o.Offset(x, y, z), x is -1 or 4 || y is -1 or 3 || z is -1 or 4 ? BlockIds.Planks : BlockIds.Air);
    }

    [Test]
    public static void RadiatorsWarmTheRoomAndNeverCoolIt()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos o, boiler, radiator;
            using (var g = new Game(dir))
            {
                o = g.At.Offset(1, 0, 1);
                boiler = o.Offset(0, 0, -4);
                radiator = o.Offset(0, 0, 0);
                // vom Dom hoch, über den Kessel nach Süden durch die Wand an den Heizkörper
                g.Set([.. Floor(o, -2, -6, 5, -2, 4), .. Hall(o), .. Boiler(boiler, 1), (boiler.Offset(0, 1, 0), Main), (boiler.Offset(0, 1, 1), Main), (boiler.Offset(0, 1, 2), Main),
                    (o.Offset(0, 1, -1), Main), (o.Offset(0, 1, 0), Main), (radiator, Steam.RadiatorBlock(3, true, false))]);
                g.Wait(() => g.Server.ClimateAtForTest(o) is { IsRoom: true }, "die Leitung hält die Wand dicht");
                Assert.True(g.Server.ClimateAtForTest(o).Air < 10, "kalt wie draußen");
                g.Server.SetPressureForTest(boiler, 0.95);
                g.Wait(() => Modern.IsOn(g.Block(radiator)), "der Heizkörper wird warm");
                g.Wait(() => System.Math.Abs(g.Server.ClimateAtForTest(o).Plant - Steam.RadiatorTarget) < 0.1, () => $"der Raum wird {Steam.RadiatorTarget} °C warm: {g.Server.ClimateAtForTest(o)}", 40);
                Assert.True(g.Server.SteamNetForTest(boiler) is { Wanted: Steam.RadiatorSteam }, "ein Heizkörper");
                // Spieler im Raum spüren dieselbe Luft
                g.Stand(o.Offset(2, 0, 2), 0);
                g.Wait(() => g.Anna.Stats is { Felt: > 15 }, () => $"Anna wird warm: gefühlt {g.Anna.Stats?.Felt:0.0}", 30);
            }
            using (var g = new Game(dir))
            {
                g.Wait(() => g.Block(radiator) != 0 && Steam.IsRadiator(g.Block(radiator)), "geladen");
                double kept = g.Server.BoilerForTest(boiler).Pressure;
                Assert.True(kept is > 0.5 and < 0.97, $"der Druck ist gespeichert: {kept}");
                // Erkannt wird der Raum erst, wenn auch die Chunks ringsum da sind. Es zählt der erste Blick danach, bevor der Heizkörper ihn neu wärmen könnte
                double warm = 0;
                g.Wait(() => g.Server.ClimateAtForTest(o) is { IsRoom: true } room && (warm = room.Plant) > 0, () => $"der Raum ist wieder erkannt: {g.Server.ClimateAtForTest(o)}");
                Assert.True(warm > 15, $"der Raum ist noch warm: {warm:0.0} °C");
                // Sommer: Er heizt nicht und kühlt nicht
                g.Server.AirTemperatureForTest = 28;
                g.Wait(() => !Modern.IsOn(g.Block(radiator)), () => $"im Sommer kalt: {g.Server.SteamNetForTest(boiler)}, {g.Server.ClimateAtForTest(o)}, {g.Block(radiator)}, {g.Server.ClimateAtForTest(radiator)}");
                g.Wait(() => g.Server.SteamNetForTest(boiler) is { Wanted: 0 }, "und ohne Verbrauch");
                g.Server.SetRoomTemperatureForTest(o, 27); // bis dahin dauerte es Minuten
                g.Ticks(30);
                double summer = g.Server.ClimateAtForTest(o).Plant;
                Assert.True(summer is >= 27 and <= 28, $"der Raum wird wärmer, nicht gekühlt: {summer:0.0}");
                // Winter ohne Dampf: Der Raum kühlt langsam wieder aus
                g.Server.AirTemperatureForTest = 5;
                g.Server.SetPressureForTest(boiler, 0.9);
                g.Server.SetRoomTemperatureForTest(o, 18);
                g.Wait(() => Modern.IsOn(g.Block(radiator)) && g.Server.ClimateAtForTest(o).Plant > 19.5, "wieder warm", 40);
                g.Server.SetBlocks((boiler.Offset(0, 1, 0), BlockIds.Air));
                g.Wait(() => !Modern.IsOn(g.Block(radiator)), "Leitung weg: kalt");
                g.Server.SetRoomTemperatureForTest(o, 12.3);
                g.Wait(() => g.Server.ClimateAtForTest(o).Plant < 12, () => $"der Raum kühlt aus: {g.Server.ClimateAtForTest(o)}", 60);
                // Loch in der Wand: kein Raum, kein Verbrauch
                g.Server.SetBlocks((boiler.Offset(0, 1, 0), Main), (o.Offset(4, 1, 1), BlockIds.Air));
                g.Wait(() => g.Server.SteamNetForTest(boiler) is { Wanted: 0 }, "ohne geschlossenen Raum heizt er nicht");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    /// <summary>
    /// Heizkörper wärmen über die Luft des Raums, und zwar einmal. Ein brennender Kessel oder eine Dampfmaschine hinter der Wand gelten als Feuer in
    /// der Nähe (man trocknet schneller), geben aber im geschlossenen Raum keine Zugabe: Dort zählt nur die Luft.
    /// </summary>
    [Test]
    public static void RadiatorsCountOnceAndTheBoilerWarmsLikeAnEngine()
    {
        using var g = new Game();
        var o = g.At.Offset(1, 0, 1);
        BlockPos boiler = o.Offset(0, 0, -4), radiator = o;
        g.Set([.. Floor(o, -2, -6, 5, -2, 4), .. Hall(o), .. Boiler(boiler, 1), (boiler.Offset(0, 1, 0), Main), (boiler.Offset(0, 1, 1), Main), (boiler.Offset(0, 1, 2), Main),
            (o.Offset(0, 1, -1), Main), (o.Offset(0, 1, 0), Main), (radiator, Steam.RadiatorBlock(3, true, false))]);
        g.Stand(o.Offset(2, 0, 2), 0);
        (float Body, double Felt, bool NearHeat, bool InRoom) Anna() => g.Server.BodyForTest("Anna")!.Value;

        // Druck, aber kein Feuer: Es fühlt sich so an, wie die Luft ist
        g.Server.SetPressureForTest(boiler, 0.95);
        g.Wait(() => System.Math.Abs(g.Server.ClimateAtForTest(o).Air - Steam.RadiatorTarget) < 0.05, () => $"der Raum wird warm: {g.Server.ClimateAtForTest(o)}", 40);
        g.Wait(() => Anna() is { InRoom: true, NearHeat: false, Felt: var felt } && System.Math.Abs(felt - Steam.RadiatorTarget) < 0.2, () => $"nur die Luft des Raums, nicht zweimal: {Anna()}");

        // Feuer hinter der Wand: bemerkt, aber ohne Zugabe, beim Kessel wie bei der Dampfmaschine
        g.Server.SetBlocks((boiler, Steam.Boiler(1, false, true)), (boiler.Offset(1, 0, 0), Steam.Boiler(1, true, true)));
        g.Wait(() => Anna() is { NearHeat: true }, () => $"der brennende Kessel daneben: {Anna()}");
        g.Ticks(30);
        Assert.True(System.Math.Abs(Anna().Felt - g.Server.ClimateAtForTest(o).Air) < 0.5, $"keine Zugabe durch die Wand: {Anna()}");
        g.Server.SetBlocks((boiler.Offset(1, 0, 0), BlockIds.Air), (boiler, Facings.Make(BlockIds.SteamEngineLit, 1)));
        g.Wait(() => g.Block(boiler) == Facings.Make(BlockIds.SteamEngineLit, 1), "die Dampfmaschine steht an seiner Stelle");
        g.Ticks(30);
        var (_, engine, near, _) = Anna();
        Assert.True(near && System.Math.Abs(engine - g.Server.ClimateAtForTest(o).Air) < 0.5, $"die brennende Dampfmaschine ebenso: {Anna()}");

        // Ohne Feuer in Reichweite bleibt nur die Luft
        g.Server.SetBlocks((boiler, BlockIds.Air));
        g.Wait(() => Anna() is { NearHeat: false }, "kein Feuer mehr");
    }

    // ---------------- Hand anlegen ----------------

    [Test]
    public static void BuiltByHandAndTakenDownAsOne()
    {
        using var g = new Game();
        var o = g.At;
        g.Set([.. Floor(o, -4, -4, 6, 6, 5), (o.Offset(3, 0, 0), Facings.Make(BlockIds.Anvil, 0)), (o.Offset(-2, 0, -4), BlockIds.Stone), (o.Offset(-2, 1, -4), BlockIds.Stone)]);
        // Kessel: die Feuertür zu Anna, der Kessel dahinter
        g.Stand(o.Offset(0, 0, 3), 0);
        g.Hold(BlockIds.SteamBoiler);
        g.Anna.RequestPlace(o.Offset(0, 0, 1), 2);
        g.Wait(() => g.Block(o.Offset(0, 0, 1)) == Steam.Boiler(0, false, false) && g.Block(o) == Steam.Boiler(0, true, false), "zwei Hälften");
        // Rechtsklick auf die hintere Hälfte öffnet die Feuerung
        g.Anna.UseBlock(o);
        g.Wait(() => g.Anna.Container is { Kind: ContainerKind.SteamBoiler } c && c.Pos == o.Offset(0, 0, 1), "die Feuerung ist offen");
        g.Anna.CloseInventory();
        g.Server.PutInContainerForTest(o, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 5));
        g.Anna.RequestBreak(o);
        g.Wait(() => g.Block(o) == 0 && g.Block(o.Offset(0, 0, 1)) == 0, "beide Hälften sind weg");
        g.Wait(() => g.Server.LooseItemCount(ItemIds.Coal) == 5, "die Kohle fällt heraus");

        // Hammer: nur über einem Amboss, auch mit einem Klick auf ihn
        g.Hold(BlockIds.SteamHammer, 2);
        g.LastChat = "";
        g.Anna.RequestPlace(o.Offset(1, 0, 1), 2);
        g.Wait(() => g.LastChat.Contains("Amboss"), () => $"ohne Amboss: „{g.LastChat}“");
        var anvil = o.Offset(3, 0, 0);
        g.Stand(o.Offset(3, 0, 2), 0);
        g.Anna.UseBlock(anvil);
        g.Wait(() => Steam.IsHammer(g.Block(anvil.Offset(0, 1, 0))) && Steam.IsHammerTop(g.Block(anvil.Offset(0, 2, 0))), "mit einem Klick auf den Amboss");
        g.Wait(() => g.Anna.Inventory[0].Count == 1, "einer weniger in der Hand");
        g.Anna.RequestBreak(anvil.Offset(0, 1, 0));
        g.Wait(() => g.Block(anvil.Offset(0, 1, 0)) == 0 && g.Block(anvil.Offset(0, 2, 0)) == 0 && Anvils.Is(g.Block(anvil)), "als Ganzes abgebaut, der Amboss bleibt");

        // Heizkörper: an die Wand oder auf den Boden
        g.Stand(o.Offset(-2, 0, -1), 0);
        g.Hold(BlockIds.Radiator, 3);
        g.Anna.RequestPlace(o.Offset(-2, 1, -3), 4);
        g.Wait(() => g.Block(o.Offset(-2, 1, -3)) == Steam.RadiatorBlock(0, false, false), () => $"hängt an der Wand im Norden: {g.Block(o.Offset(-2, 1, -3))}");
        g.Anna.RequestPlace(o.Offset(-3, 0, -2), 2);
        g.Wait(() => g.Block(o.Offset(-3, 0, -2)) == Steam.RadiatorBlock(0, true, false), "steht frei am Boden");
    }
}
