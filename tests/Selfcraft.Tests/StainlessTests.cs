using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Moderne, Gruppe „Edelstahl“: die Kette vom Chromerz zum Blech, Gefriertruhe, Speiseeis, Tank und Wand.</summary>
public static class StainlessTests
{
    private static readonly ushort Steel = Metals.Ingot(Metal.Steel);

    private static ItemStack S(ushort id, int count = 1, int data = 0) => new(id, count, data);

    // ---------------- Regeln ----------------

    [Test]
    public static void TheChainGoesFromLumpToSheet()
    {
        var oven = Mechanics.Recipes.Where(r => r.Machine == ContainerKind.ElectricFurnace).ToList();
        var chrome = oven.Single(r => r.Output == ItemIds.Ferrochrome);
        var ingot = oven.Single(r => r.Output == ItemIds.StainlessIngot && r.Input == Steel); // aus Edelstahlspänen gibt es ihn auch (MachiningItems)
        Assert.True(chrome.Input == ItemIds.Chromite && chrome.Extra == ItemIds.Coke && ingot.Input == Steel && ingot.Extra == ItemIds.Ferrochrome, "beide Gänge mit Zugabe");
        Assert.True(ingot.InputCount == 4 && ingot.OutputCount == 4 && ingot.ExtraCount == 1, "vier Stahl auf ein Ferrochrom");
        Assert.Equal(1, oven.Count(r => r.Input == Steel), "sonst macht der Elektroofen aus Stahl nichts");
        Assert.True(ContainerRules.Accepts(ContainerKind.ElectricFurnace, ContainerRules.MachineInSlot, ItemIds.Chromite), "Chromit darf hinein");

        var rolled = Rolling.Recipes.Single(r => r.Output == ItemIds.StainlessSheet);
        Assert.True(rolled.Program == RollProgram.Sheet && Metals.Ingot(rolled.Metal) == ItemIds.StainlessIngot, "Blech aus dem Walzwerk");
        Assert.True(!Forging.For(ItemIds.StainlessIngot).Any(), "am Amboss wird daraus nichts");
        Assert.True(!ToolMaterials.All.Any(m => m.Metal == Metal.Stainless) && !ItemRegistry.All.Any(i => i.Tool is not null && i.Name.Contains("Edelstahl")), "kein Werkzeug");

        // Ein mittleres Lager (60 bis 150 Blöcke) reicht für Truhe, Tank und ein paar Wände
        int Sheets(ushort block) => Recipes.All.Single(r => r.Output.Id == block).Total(ItemIds.StainlessSheet);
        int set = Sheets(BlockIds.Freezer) + Sheets(BlockIds.Tank);
        int least = 60 * Minerals.ChromiteLumps / StainlessItems.ChromitePerFerrochrome * StainlessItems.SteelPerFerrochrome;
        Assert.True(set is > 12 and < 40 && least >= set + 8 * StainlessItems.SheetsPerWalls, $"60 Erzblöcke geben {least} Bleche, Truhe und Tank brauchen {set}");
    }

    private static int Total(this Recipe r, ushort item) => r.Inputs.Select((id, i) => id == item ? r.Amounts is { } a ? a[i] : 1 : 0).Sum();

    [Test]
    public static void TheFreezerCoolsFastAndWarmsSlowly()
    {
        double t = Heat.Ambient;
        int hours = 0;
        while (t > Stainless.FreezerTemperature && hours < 50) (t, hours) = (Stainless.Chill(t, Heat.Ambient, true, 60), hours + 1);
        Assert.True(hours is >= 3 and <= 6, $"kalt nach {hours} Stunden");
        double day = Stainless.Chill(Stainless.FreezerTemperature, Heat.Ambient, false, 24 * 60), week = Stainless.Chill(Stainless.FreezerTemperature, Heat.Ambient, false, 7 * 24 * 60);
        Assert.True(day is < 0 and > -10 && week > 18, $"nach einem Tag ohne Strom {day:0.0}, nach einer Woche {week:0.0}");
        double inSteps = Stainless.FreezerTemperature;
        for (int i = 0; i < 24 * 60; i++) inSteps = Stainless.Chill(inSteps, Heat.Ambient, false, 1);
        Assert.True(System.Math.Abs(inSteps - day) < 0.01, $"in Minuten gerechnet dasselbe ({inSteps:0.00} und {day:0.00})");
        Assert.Equal(-30.0, System.Math.Round(Stainless.Chill(-30, -30, true, 600)), "im tiefen Winter heizt sie nicht");

        double last = 0;
        for (double x = -20; x <= 35; x += 0.5)
        {
            double rate = Stainless.FreezerRate(x);
            Assert.True(rate >= last - 1e-9, $"bei {x} Grad verdirbt es langsamer als darunter");
            last = rate;
        }
        Assert.Equal(0.0, Stainless.FreezerRate(Stainless.FreezerTemperature), "gefroren");
        Assert.True(System.Math.Abs(Stainless.FreezerRate(Farming.FridgeTemperature) - Farming.FridgeRate) < 1e-9 && Stainless.FreezerRate(-18) < Farming.FridgeRate / 5, "bei 4 Grad wie der Kühlschrank");
        Assert.Equal(Farming.PerishRate(25), Stainless.FreezerRate(25), "warm nur eine Kiste");
        foreach (var v in new[] { new FreezerView(true, false, -18), new FreezerView(false, true, 23), new FreezerView(true, true, -40) })
            Assert.Equal(v, FreezerView.Unpack(v.Pack()), "Stand der Truhe hin und zurück");
        Assert.Equal("−18 °C · kein Strom", Stainless.FreezerLine(new FreezerView(false, false, -18)), "Zeile beim Anschauen");
    }

    [Test]
    public static void IceFreezesOnlyInTheFreezerAndMeltsOutside()
    {
        for (int i = 0; i < IceCream.SortCount; i++)
        {
            ushort mix = (ushort)(ItemIds.IceMix0 + i), ice = (ushort)(ItemIds.IceCream0 + i);
            Assert.Equal(S(mix), IceCream.After(S(mix), -18, freezer: false, 6000), "Frost draußen macht kein Eis");
            Assert.Equal(S(mix), IceCream.After(S(mix), 4, freezer: true, 60), "vier Grad auch nicht");
            var half = IceCream.After(S(mix), -18, true, IceCream.FreezeHours * 30);
            Assert.True(half.Id == mix && IceCream.Percent(half) == 50, $"halb gefroren: {half}");
            Assert.Equal(S(ice), IceCream.After(half, -18, true, IceCream.FreezeHours * 31), "durchgefroren");
            Assert.Equal(S(ice), IceCream.After(S(ice), -5, false, 6000), "im Winter hält es draußen");
            var soft = IceCream.After(S(ice), Heat.Ambient, false, IceCream.MeltHours * 30);
            Assert.True(soft.Id == ice && IceCream.Percent(soft) == 50, $"halb geschmolzen: {soft}");
            Assert.True(IceCream.After(S(ice), 35, false, IceCream.MeltHours * 36).Id == mix, "in der Hitze geht es schneller");
            Assert.Equal(S(ice), IceCream.After(soft, -18, true, IceCream.FreezeHours * 31), "in der Truhe wird es wieder fest");
            Assert.True(ItemRegistry.Describe(half).Contains("50 % gefroren") && ItemRegistry.Describe(S(ice)).Contains("Sättigung"), ItemRegistry.Describe(half));
        }
        Assert.True(IceCream.Remainder(Barrels.Bucket(ItemIds.MilkLiquid, 10)) == Barrels.Bucket(ItemIds.MilkLiquid, 10 - IceCream.MilkLiters), "der Eimer behält den Rest");
        Assert.Equal(ItemIds.Bucket, IceCream.Remainder(Barrels.Bucket(ItemIds.MilkLiquid, IceCream.MilkLiters)).Id, "der letzte Liter: leerer Eimer");
        Assert.True(IceCream.Remainder(S(ItemIds.Honeycomb)).IsEmpty, "sonst bleibt nichts");
    }

    [Test]
    public static void TheTankTakesOneLiquidAndNothingElseHappensInIt()
    {
        var slots = new ItemStack[ContainerRules.SlotCount(ContainerKind.Tank)];
        Assert.Equal(1, slots.Length, "ein Feld");
        Assert.True(Stainless.UseBucket(slots, S(ItemIds.Bucket)) is null, "leer: nichts zu zapfen");
        int buckets = 0;
        while (Stainless.UseBucket(slots, Barrels.Bucket(ItemIds.MilkLiquid, Barrels.BucketLiters)) is { Id: ItemIds.Bucket }) buckets++;
        Assert.Equal(Stainless.TankLiters / Barrels.BucketLiters, buckets, "so viele Eimer passen hinein");
        Assert.Equal(S(ItemIds.MilkLiquid, Stainless.TankLiters), slots[0], "voll");
        Assert.True(Stainless.TankLiters >= 5 * Barrels.Liters, "ein Vielfaches des Fasses");
        Assert.True(Stainless.UseBucket(slots, Barrels.Bucket(ItemIds.WaterLiquid, 5)) is null, "Wasser kommt nicht in die Milch");
        var drawn = Stainless.UseBucket(slots, S(ItemIds.Bucket));
        Assert.True(drawn is { } b && Barrels.LiquidIn(b.Id) == ItemIds.MilkLiquid && Barrels.LitersIn(b) == Barrels.BucketLiters, "ein Eimer Milch heraus");
        Assert.Equal($"{Stainless.TankLiters - Barrels.BucketLiters} l Milch", Stainless.TankLine(slots), "Zeile");
        // fast voll: der Rest bleibt im Eimer
        slots[0] = S(ItemIds.MilkLiquid, Stainless.TankLiters - 3);
        Assert.True(Stainless.UseBucket(slots, Barrels.Bucket(ItemIds.MilkLiquid, 10)) is { } rest && Barrels.LitersIn(rest) == 7, "sieben Liter bleiben im Eimer");
    }

    [Test]
    public static void TheHalvesFindEachOther()
    {
        var at = new BlockPos(3, 60, -7);
        for (int facing = 0; facing < 4; facing++)
        {
            ushort left = Stainless.FreezerBlock(facing, false), right = Stainless.FreezerBlock(facing, true);
            var other = Stainless.FreezerOther(at, left);
            Assert.Equal(at, Stainless.FreezerOther(other, right), $"hin und zurück ({facing})");
            Assert.Equal(at, Stainless.FreezerMain(other, right), "der Inhalt liegt links");
            Assert.True(Stainless.IsFreezerPair(at, left, right) && !Stainless.IsFreezerPair(at, left, Stainless.FreezerBlock(facing + 1, true)), "ein Paar");
            // rechts vom Betrachter, der in Blickrichtung schaut: um eine Vierteldrehung weiter
            Assert.Equal(PowerNet.Step(at, PowerNet.FacingDir(facing + 1)), other, "die andere Hälfte steht rechts");
            Assert.Equal(left, Stainless.FreezerFor(at, facing, _ => true) ?? 0, "zuerst als linke Hälfte");
            Assert.Equal(right, Stainless.FreezerFor(at, facing, p => p != other) ?? 0, "rechts ist kein Platz: rechte Hälfte");
            Assert.True(Stainless.FreezerFor(at, facing, _ => false) is null, "gar kein Platz");

            // Kasten und Bild stimmen überein: an der Fuge reichen beide bis zur Blockgrenze
            foreach (ushort id in new[] { left, right })
            {
                var def = BlockRegistry.Get(id);
                var (x0, y0, z0, x1, y1, z1) = Bounds(Models.Block(id)!);
                var box = def.Box;
                Assert.True(System.Math.Abs(x0 - box.X0) <= 1.1 && System.Math.Abs(z0 - box.Z0) <= 1.1 && System.Math.Abs(x1 - box.X1) <= 1.1 && System.Math.Abs(z1 - box.Z1) <= 1.1,
                    $"{def.Name} {id - BlockIds.Freezer}: Bild {x0:0.0} {z0:0.0} – {x1:0.0} {z1:0.0}, Kasten {box}");
                Assert.True(y0 >= -0.01f && y1 <= Stainless.FreezerHeight, $"Höhe {y0:0.0} bis {y1:0.0}");
            }
        }
    }

    private static (float X0, float Y0, float Z0, float X1, float Y1, float Z1) Bounds(IReadOnlyList<ModelBox> parts)
    {
        var m = new MeshData();
        Models.Emit(m, parts, 0, 0, 0, 1, 0);
        float Of(int axis, bool most) => Enumerable.Range(0, m.VertexCount).Select(i => m.Positions[i * 3 + axis] * 16).Aggregate(most ? float.MinValue : float.MaxValue, (a, b) => most ? MathF.Max(a, b) : MathF.Min(a, b));
        return (Of(0, false), Of(1, false), Of(2, false), Of(0, true), Of(1, true), Of(2, true));
    }

    [Test]
    public static void EverythingHasAShapeAndItsOwnTile()
    {
        var tiles = new HashSet<string>();
        foreach (int k in Enumerable.Range(0, 16).Concat(Enumerable.Range(16, IceCream.SortCount)).Concat(Enumerable.Range(24, IceCream.SortCount)).Concat(Enumerable.Range(32, IceCream.SortCount))
                     .Concat([Stainless.TileLampOn, Stainless.TileLampOff, Stainless.TileFace, Stainless.TileScale]))
        {
            var sb = new System.Text.StringBuilder();
            for (int y = 0; y < TextureAtlas.TileSize; y++)
            for (int x = 0; x < TextureAtlas.TileSize; x++)
            {
                var t = TextureAtlas.PixelHi(Modern.Tile(ModernGroup.Stainless, k), x, y);
                Assert.Equal((byte)255, t.A, $"Kachel {k} ist deckend");
                sb.Append(t.R).Append(t.G).Append(t.B);
            }
            Assert.True(tiles.Add(sb.ToString()), $"Kachel {k} sieht aus wie eine andere");
        }
        foreach (ushort id in StainlessItems.Ids.Concat([BlockIds.Freezer, BlockIds.Tank]))
        {
            var m = Models.Item(id);
            Assert.True(!m.IsEmpty && StainlessItems.Help(id).Length > 10, $"{ItemRegistry.Get(id).Name}: Form und Kurztext");
        }
        // Reif: ohne Kälte keiner, bei voller Kälte überall
        Assert.True(Models.FreezerRime(Models.FreezerRimeAt(3)).Count == 0 && Models.FreezerRime(Models.FreezerRimeAt(-18)).Count > 15, "Reif folgt der Temperatur");
        // Standrohr: leer nichts, voll reicht es in die obere Hälfte
        Assert.True(Models.Shown(BlockIds.Tank, []).Count == 0 && Models.Shown(BlockIds.Tank, [S(ItemIds.MilkLiquid, Stainless.TankLiters)]).Max(b => b.Y1) > 24, "die Säule im Standrohr");
        Assert.True(Models.Shown(BlockIds.Tank, [S(ItemIds.MilkLiquid, Stainless.TankLiters / 4)]).Max(b => b.Y1) is > 8 and < 13, "ein Viertel");
    }

    [Test]
    public static void TheWallIsABuildingMaterial()
    {
        Assert.Equal(BlockIds.StainlessWallCut, Chiseled.Of(BlockIds.StainlessWall), "lässt sich meißeln");
        Assert.Equal(BlockIds.StainlessWall, Chiseled.MaterialOf(BlockIds.StainlessWallCut), "und bleibt Edelstahl");
        int m = System.Array.FindIndex(Shapes.Materials, x => x.Block == BlockIds.StainlessWall);
        Assert.True(m >= 0 && Recipes.All.Any(r => r.Output.Id == Shapes.Stair(m)) && Recipes.All.Any(r => r.Output.Id == Shapes.Slab(m)), "Treppe und Halbblock");
        foreach (ushort id in new[] { BlockIds.StainlessWall, BlockIds.Freezer, BlockIds.Tank })
        {
            var def = BlockRegistry.Get(id);
            Assert.True(!def.NeedsTool && BlockDrops.BreakSeconds(def, null) is > 0 and < 12, $"{def.Name} geht von Hand ab");
        }
    }

    [Test]
    public static void TheLexiconExplainsIt()
    {
        var page = Lexicon.Pages.Single(p => p.Id == "guide:edelstahl");
        foreach (ushort id in StainlessItems.Ids.Concat([BlockIds.Freezer, BlockIds.Tank, BlockIds.StainlessWall])) Assert.True(page.About.Contains(id), $"{ItemRegistry.Get(id).Name} fehlt im Artikel");
        string text = string.Join("\n", page.Parts.SelectMany(p => p.Lines));
        Assert.True(text.Contains($"{Stainless.TankLiters} Liter") && text.Contains("−18 °C"), "Zahlen aus den Regeln");
    }

    [Test]
    public static void MessagesCarryIt()
    {
        var stats = new PlayerStatsMsg(12, 15, 900, [1, 2, 3, 4, 5], 30, 40, 20, Refreshed: 123.5f);
        using var ms = new MemoryStream();
        var w = new BinaryWriter(ms);
        stats.Write(w);
        ms.Position = 0;
        Assert.Equal(stats, PlayerStatsMsg.Read(new BinaryReader(ms)), "Erfrischung geht mit");
        Assert.True(Protocol.Version >= 69, "neue Protokollnummer");
    }

    // ---------------- Am laufenden Server ----------------

    private sealed class Game : IDisposable
    {
        public readonly GameServer Server;
        public readonly GameClient Anna;
        public readonly BlockPos Feet;
        private readonly string _dir;
        private readonly bool _keep;

        public Game(string? dir = null)
        {
            (_dir, _keep) = (dir ?? MechanicsTests.TempDir(), dir is not null);
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = _dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback, ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false,
                FireSpeed = 30,
            });
            Server.Start();
            Anna = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            Feet = Anna.StartPosition.ToBlockPos();
            Wait(() => Anna.World.HasChunk(Feet.Chunk) && Server.PositionForTest("Anna") is not null, "Chunk");
            Server.AirTemperatureForTest = 20;
            if (dir is not null && Anna.World.GetBlock(Feet.Offset(0, -1, 0)) == BlockIds.Planks) return; // eine geladene Welt steht schon
            var blocks = new List<(BlockPos, ushort)>();
            for (int dz = -6; dz <= 6; dz++)
            for (int dx = -6; dx <= 8; dx++)
            {
                blocks.Add((Feet.Offset(dx, -1, dz), BlockIds.Planks));
                for (int dy = 0; dy <= 4; dy++) blocks.Add((Feet.Offset(dx, dy, dz), BlockIds.Air));
            }
            Server.SetBlocks([.. blocks]);
            Wait(() => Block(Feet.Offset(8, -1, 6)) == BlockIds.Planks && Block(Feet.Offset(0, 1, 0)) == BlockIds.Air, "Boden steht");
        }

        public void Pump() => Anna.Poll(_ => { });
        public void Wait(Func<bool> condition, string what, int ms = 30000) => Assert.Eventually(condition, Pump, what, ms);

        public void Idle(int ms)
        {
            long end = Environment.TickCount64 + ms;
            while (Environment.TickCount64 < end) { Pump(); Thread.Sleep(20); }
        }

        public ushort Block(BlockPos pos) => Anna.World.GetBlock(pos);
        public ItemStack[] Slots(BlockPos pos) => Server.ContainerSlotsForTest(pos);
        public int In(BlockPos pos, ushort id) => Slots(pos).Where(x => !x.IsEmpty && x.Id == id).Sum(x => x.Count);
        public void Put(BlockPos pos, int slot, ItemStack stack) => Server.PutInContainerForTest(pos, slot, stack);

        public void Set(params (BlockPos Pos, ushort Id)[] blocks)
        {
            Server.SetBlocks(blocks);
            Wait(() => blocks.All(b => Block(b.Pos) != BlockIds.Air), "Blöcke stehen");
        }

        /// <summary>Eine Gefriertruhe, die linke Hälfte hier, die rechte östlich davon.</summary>
        public BlockPos Freezer(int dx, int dz)
        {
            var at = Feet.Offset(dx, 0, dz);
            Set((at, Stainless.FreezerBlock(0, false)), (at.Offset(1, 0, 0), Stainless.FreezerBlock(0, true)));
            return at;
        }

        public BlockPos Battery(BlockPos at, double share = 1)
        {
            Set((at, BlockIds.Battery));
            Server.SetBatteryForTest(at, share);
            return at;
        }

        public void Hold(ItemStack stack, int slot = 0)
        {
            Server.SetSlotForTest("Anna", slot, stack);
            Wait(() => Assert.Placed(Anna.Inventory[slot], stack), "im Feld");
            if (slot == 0) Anna.SelectSlot(0);
        }

        public void Dispose()
        {
            Anna.Dispose();
            Server.Dispose();
            if (!_keep) MechanicsTests.Cleanup(_dir);
        }
    }

    [Test]
    public static void TheFurnaceMakesFerrochromeAndStainlessSteel()
    {
        using var g = new Game();
        var oven = g.Feet.Offset(3, 0, 0);
        g.Set((oven, BlockIds.ElectricFurnace));
        g.Battery(oven.Offset(1, 0, 0));
        int extra = ContainerRules.MachineExtraSlot;
        g.Put(oven, ContainerRules.MachineInSlot, S(ItemIds.Chromite, StainlessItems.ChromitePerFerrochrome * 2 + 4));
        g.Idle(1500);
        Assert.Equal(0, g.In(oven, ItemIds.Ferrochrome), "ohne Koks geschieht nichts");
        g.Put(oven, extra, S(ItemIds.Coke, StainlessItems.CokePerFerrochrome * 2));
        g.Wait(() => g.In(oven, ItemIds.Ferrochrome) == 2, "zwei Barren Ferrochrom");
        Assert.True(g.In(oven, ItemIds.Chromite) == 4 && g.In(oven, ItemIds.Coke) == 0, "genau die Mengen verbraucht");
        g.Put(oven, ContainerRules.MachineOutSlot, ItemStack.Empty);
        g.Put(oven, ContainerRules.MachineInSlot, S(Steel, 9));
        g.Put(oven, extra, S(ItemIds.Ferrochrome, 3));
        g.Wait(() => g.In(oven, ItemIds.StainlessIngot) == 8, "acht Barren Edelstahl");
        g.Idle(1500);
        Assert.True(g.In(oven, Steel) == 1 && g.In(oven, ItemIds.Ferrochrome) == 1, "ein Stahlbarren ist zu wenig für mehr");
    }

    [Test]
    public static void FoodKeepsForAWinterButNotWithoutPower()
    {
        using var g = new Game();
        var freezer = g.Freezer(0, -3);
        var battery = g.Battery(g.Feet.Offset(2, 0, -3)); // an der rechten Hälfte
        var fridge = g.Feet.Offset(3, 0, -3);
        g.Set((fridge, BlockIds.Fridge));
        g.Wait(() => Modern.IsOn(g.Block(freezer)) && Modern.IsOn(g.Block(freezer.Offset(1, 0, 0))), "beide Hälften zeigen Strom");
        Assert.True(g.Server.FreezerForTest(freezer) is { Power: true, Temperature: > 0 }, $"am Anfang ist sie noch warm ({g.Server.FreezerForTest(freezer)})");
        g.Idle(2500); // die Uhr des Verderbens hat gestellt
        g.Server.PassDaysForTest(0.5);
        g.Wait(() => g.Server.FreezerForTest(freezer) is { Temperature: < -17.5 }, "nach einem halben Tag kalt");
        g.Wait(() => g.Anna.Displays.TryGetValue(freezer, out var d) && Stainless.View(d) is { Power: true, Degrees: -18, Open: false }, "alle sehen es");
        foreach (var p in new[] { freezer, fridge }) g.Put(p, 5, S(ItemIds.RawMeat, 6));
        g.Wait(() => g.Slots(freezer)[5].Data > 0 && g.Slots(fridge)[5].Data > 0, "alles hat ein Datum");
        g.Server.PassDaysForTest(60);
        g.Wait(() => g.In(fridge, ItemIds.RawMeat) == 0, "im Kühlschrank ist es nach zwei Monaten verdorben");
        g.Idle(2500);
        Assert.Equal(6, g.In(freezer, ItemIds.RawMeat), "in der Truhe nicht");

        // Strom weg: ein Tag geht noch
        g.Server.SetBatteryForTest(battery, 0);
        g.Wait(() => !Modern.IsOn(g.Block(freezer)) && g.Server.FurnaceInfoForTest(freezer)!.Contains("kein Strom"), "ohne Strom");
        g.Server.PassDaysForTest(1);
        g.Wait(() => g.Server.FreezerForTest(freezer) is { Temperature: > -10 and < 0 }, "nach einem Tag noch unter null");
        Assert.Equal(6, g.In(freezer, ItemIds.RawMeat), "das Fleisch ist noch gut");
        g.Server.PassDaysForTest(8);
        g.Wait(() => g.Server.FreezerForTest(freezer) is { } f && System.Math.Abs(f.Temperature - g.Server.StoreClimateAt(freezer)!.Value.Temperature) < 3, "dann wird sie so warm wie die Luft");
        g.Server.PassDaysForTest(60); // so lange, dass es auch bei Kälte draußen reicht: im Behälter zählt das Wetter dieser Welt
        g.Wait(() => g.In(freezer, ItemIds.RawMeat) == 0, "und alles verdirbt");
    }

    [Test]
    public static void AnnaSetsOpensAndBreaksTheFreezer()
    {
        using var g = new Game();
        g.Hold(S(BlockIds.Freezer));
        g.Anna.SendMove(new Vec3d(g.Feet.X + 0.5, g.Feet.Y, g.Feet.Z + 0.5), 0, 0); // Blick nach Norden
        g.Idle(200);
        var at = g.Feet.Offset(0, 0, -2);
        g.Set((at.Offset(1, 0, 0), BlockIds.Stone), (at.Offset(-1, 0, 0), BlockIds.Stone));
        g.Anna.RequestPlace(at);
        g.Idle(600);
        Assert.True(g.Block(at) == BlockIds.Air && g.Anna.Inventory[0].Count == 1, "kein Platz für die zweite Hälfte");
        g.Server.SetBlocks((at.Offset(1, 0, 0), BlockIds.Air));
        g.Wait(() => g.Block(at.Offset(1, 0, 0)) == BlockIds.Air, "Platz");
        g.Anna.RequestPlace(at);
        g.Wait(() => Stainless.IsFreezerLeft(g.Block(at)) && Stainless.IsFreezerRight(g.Block(at.Offset(1, 0, 0))), "beide Hälften stehen");
        g.Put(at, 0, S(ItemIds.RawMeat, 3));
        g.Put(at, 1, S(ItemIds.Bread, 2));
        g.Anna.UseBlock(at.Offset(1, 0, 0)); // die rechte Hälfte öffnet dieselbe Truhe
        g.Wait(() => g.Anna.Container is { Kind: ContainerKind.Freezer } c && c.Pos == at, "Fenster offen");
        g.Wait(() => g.Anna.Displays.TryGetValue(at, out var d) && Stainless.View(d).Open && d.Length == 3 && d[1].Id == ItemIds.RawMeat, "der Deckel steht offen, man sieht hinein");
        g.Anna.CloseInventory();
        g.Wait(() => g.Anna.Displays.TryGetValue(at, out var d) && !Stainless.View(d).Open && d.Length == 1, "wieder zu");
        g.Server.SetSlotForTest("Anna", 0, ItemStack.Empty);
        g.Anna.RequestBreak(at.Offset(1, 0, 0));
        g.Wait(() => g.Block(at) == BlockIds.Air && g.Block(at.Offset(1, 0, 0)) == BlockIds.Air, "beide Hälften weg, von Hand");
        int Had(ushort id) => Enumerable.Range(0, g.Anna.Inventory.Size).Sum(i => g.Anna.Inventory[i].Id == id ? g.Anna.Inventory[i].Count : 0);
        g.Wait(() => { Walk(g, at); return Had(BlockIds.Freezer) == 1 && Had(ItemIds.RawMeat) == 3; }, "eine Truhe und ihr Inhalt liegen da");
        g.Idle(500);
        Assert.Equal(1, Had(BlockIds.Freezer), "nicht zwei");
        Assert.True(g.Server.FreezerForTest(at) is null, "der Behälter ist weg");
    }

    private static void Walk(Game g, BlockPos to) => g.Anna.SendMove(new Vec3d(to.X + 1, to.Y, to.Z + 0.5), 0, 0);

    [Test]
    public static void IceFreezesMeltsAndRefreshes()
    {
        using var g = new Game();
        var freezer = g.Freezer(2, -3);
        g.Battery(g.Feet.Offset(4, 0, -3));
        g.Wait(() => g.Server.FreezerForTest(freezer) is { Power: true }, "Strom");
        g.Idle(2500); // die Uhr des Verderbens hat gestellt
        g.Server.PassDaysForTest(0.5);
        g.Wait(() => g.Server.FreezerForTest(freezer) is { Temperature: < -17 }, "kalt");
        ushort mix = ItemIds.IceMix0, ice = ItemIds.IceCream0;
        g.Put(freezer, 0, S(mix));
        g.Hold(S(mix), 3);
        g.Server.PassDaysForTest((IceCream.FreezeHours + 0.5) / 24);
        g.Wait(() => g.Slots(freezer)[0].Id == ice, "durchgefroren");
        Assert.Equal(mix, g.Anna.Inventory[3].Id, "im Rucksack bleibt es Masse");

        // draußen im Sommer: es erfrischt, auch mit vollem Bauch, und die Schüssel bleibt
        g.Server.AirTemperatureForTest = 33;
        g.Wait(() => g.Anna.Stats is { Felt: > 26 }, "es ist heiß", 60000);
        g.Server.SetSlotForTest("Anna", 3, ItemStack.Empty);
        g.Server.SetSatietyForTest("Anna", Vitals.MaxSatiety);
        g.Hold(S(ice));
        g.Anna.Eat();
        g.Wait(() => g.Anna.Inventory[0].Id != ice && Enumerable.Range(0, g.Anna.Inventory.Size).Any(i => g.Anna.Inventory[i].Id == ItemIds.Bowl), "gegessen, die Schüssel bleibt");
        g.Wait(() => g.Anna.Stats is { Refreshed: > 200 } && g.Server.RefreshedForTest("Anna") > 200, "erfrischt");
        // und es schmilzt
        g.Hold(S(ice), 4);
        g.Server.PassDaysForTest(IceCream.MeltHours / 24);
        g.Wait(() => g.Anna.Inventory[4].Id == mix, "geschmolzen");
    }

    [Test]
    public static void ChurningIceLeavesTheMilk()
    {
        using var g = new Game();
        var recipe = Recipes.All.Single(r => r.Output.Id == ItemIds.IceMix0 && r.Inputs.Contains(ItemIds.Honeycomb)); // mit Zucker geht es auch (Paket Pantry)
        g.Server.ClearInventoryForTest("Anna");
        g.Hold(S(ItemIds.Berries, 10), 1);
        g.Hold(S(ItemIds.Honeycomb, 4), 2);
        g.Hold(Barrels.Bucket(ItemIds.MilkLiquid, 5), 3);
        g.Hold(S(ItemIds.Bowl, 4), 4);
        int Count(ushort id) => Enumerable.Range(0, g.Anna.Inventory.Size).Sum(i => g.Anna.Inventory[i].Id == id ? g.Anna.Inventory[i].Count : 0);
        g.Anna.FillRecipe(recipe.Id);
        g.Wait(() => Count(ItemIds.Berries) < 10, "Zutaten liegen im Raster");
        g.Anna.ClickSlot(SlotArea.Output, 0, 0);
        g.Wait(() => g.Anna.Cursor.Id == ItemIds.IceMix0, "Eismasse am Zeiger");
        g.Anna.ClickSlot(SlotArea.Inventory, 6, 0);
        g.Anna.CloseInventory();
        g.Wait(() => Enumerable.Range(0, g.Anna.Inventory.Size).Any(i => Barrels.LiquidIn(g.Anna.Inventory[i].Id) == ItemIds.MilkLiquid && Barrels.LitersIn(g.Anna.Inventory[i]) == 4), "vier Liter sind noch im Eimer");
        Assert.True(Count(ItemIds.IceMix0) == 1 && Count(ItemIds.Bowl) == 3, "eine Schüssel verbraucht");
    }

    [Test]
    public static void TheTankFillsPoursAndIsSavedWithTheFreezer()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos tank, freezer, battery;
            using (var g = new Game(dir))
            {
                g.Anna.SendMove(new Vec3d(g.Feet.X + 0.5, g.Feet.Y, g.Feet.Z + 0.5), 0, 0);
                tank = g.Feet.Offset(0, 0, -2);
                g.Hold(S(BlockIds.Tank));
                g.Anna.RequestPlace(tank);
                g.Wait(() => Stainless.IsTank(g.Block(tank)) && Stainless.IsTankTop(g.Block(tank.Offset(0, 1, 0))), "beide Hälften stehen");
                g.Hold(Barrels.Bucket(ItemIds.MilkLiquid, 10));
                g.Anna.UseBlock(tank.Offset(0, 1, 0)); // auch oben
                g.Wait(() => g.Anna.Displays.TryGetValue(tank, out var d) && d[0] with { Data = 0 } == S(ItemIds.MilkLiquid, 10), "das Standrohr zeigt zehn Liter");
                g.Wait(() => g.Anna.Inventory[0].Id == ItemIds.Bucket, "der Eimer ist leer");
                g.Hold(Barrels.Bucket(ItemIds.WaterLiquid, 10));
                g.Anna.UseBlock(tank);
                g.Idle(400);
                Assert.Equal(S(ItemIds.MilkLiquid, 10), g.Slots(tank)[0] with { Data = 0 }, "Wasser kommt nicht dazu");
                g.Put(tank, 0, S(ItemIds.MilkLiquid, 210));
                g.Server.PassDaysForTest(5);
                g.Idle(2500);
                Assert.Equal(S(ItemIds.MilkLiquid, 210), g.Slots(tank)[0] with { Data = 0 }, "fünf Tage später ist es noch Milch, kein Quark");
                g.Hold(S(ItemIds.Bucket));
                g.Anna.UseBlock(tank);
                g.Wait(() => g.Slots(tank)[0].Count == 200 && Barrels.LitersIn(g.Anna.Inventory[0]) == 10, "ein Eimer gezapft");

                freezer = g.Freezer(3, -3);
                battery = g.Battery(g.Feet.Offset(5, 0, -3));
                g.Wait(() => g.Server.FreezerForTest(freezer) is { Power: true }, "Strom");
                g.Server.PassDaysForTest(0.5);
                g.Wait(() => g.Server.FreezerForTest(freezer) is { Temperature: < -17 }, "kalt");
                g.Put(freezer, 35, S(ItemIds.RawMeat, 2));
                g.Put(freezer, 1, S(ItemIds.IceMix0) with { Extra = 4000 });
                g.Server.SetBatteryForTest(battery, 0);
                g.Wait(() => g.Server.FreezerForTest(freezer) is { Power: false }, "ohne Strom gespeichert");
            }
            using (var g = new Game(dir))
            {
                g.Wait(() => Stainless.IsTank(g.Block(tank)) && Stainless.IsFreezerLeft(g.Block(freezer)), "beides steht nach dem Laden");
                g.Wait(() => g.Slots(tank).Length == 1 && g.Slots(tank)[0].Count == 200, "Milch im Tank");
                Assert.True(g.Server.FreezerForTest(freezer) is { Temperature: < -15 }, $"die Kälte ist gespeichert ({g.Server.FreezerForTest(freezer)})");
                Assert.True(g.In(freezer, ItemIds.RawMeat) == 2 && g.Slots(freezer)[1] is { Id: ItemIds.IceMix0, Extra: >= 4000 }, "der Inhalt auch, samt halb gefrorener Masse");
                // abbauen: leer läuft er aus, ein Tank bleibt
                g.Server.SetSlotForTest("Anna", 0, ItemStack.Empty);
                g.Anna.SelectSlot(0);
                g.Anna.RequestBreak(tank.Offset(0, 1, 0));
                g.Wait(() => g.Block(tank) == BlockIds.Air && g.Block(tank.Offset(0, 1, 0)) == BlockIds.Air, "beide Hälften weg");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void StorageStoveAndGelPadKnowTheFreezer()
    {
        using var g = new Game();
        BlockPos chest = g.Feet.Offset(-2, 0, -2), terminal = g.Feet.Offset(-1, 0, -2), fridge = g.Feet.Offset(-1, 1, -2);
        var freezer = g.Freezer(0, -2);
        g.Set((chest, BlockIds.Chest), (terminal, BlockIds.Terminal1), (fridge, BlockIds.Fridge));
        Luggage.Wear(g.Server, g.Anna, g.Pump);
        void Store()
        {
            g.Server.SetSlotForTest("Anna", 0, ItemStack.Empty);
            g.Server.SetSlotForTest("Anna", Inventory.FirstContent, S(ItemIds.RawMeat, 5));
            g.Server.SetSlotForTest("Anna", Inventory.FirstContent + 1, S(ItemIds.Flint, 5));
            g.Wait(() => g.Anna.Inventory[Inventory.FirstContent + 1].Id == ItemIds.Flint, "im Rucksack");
            g.Anna.UseBlock(terminal);
            g.Wait(() => g.Anna.Terminal is not null, "Lagerzugriff offen");
            g.Anna.TerminalStoreAll();
            g.Wait(() => g.Anna.Inventory[Inventory.FirstContent].IsEmpty && g.Anna.Inventory[Inventory.FirstContent + 1].IsEmpty, "eingelagert");
            g.Anna.CloseInventory();
        }
        Store();
        Assert.True(g.In(fridge, ItemIds.RawMeat) == 5 && g.In(freezer, ItemIds.RawMeat) == 0, "die warme Truhe kommt nach dem Kühlschrank");
        Assert.Equal(5, g.In(chest, ItemIds.Flint), "Feuerstein in die gewöhnliche Truhe");
        g.Battery(g.Feet.Offset(2, 0, -2));
        g.Wait(() => g.Server.FreezerForTest(freezer) is { Power: true }, "Strom");
        g.Server.SetFreezerForTest(freezer, Stainless.FreezerTemperature);
        Store();
        Assert.True(g.In(freezer, ItemIds.RawMeat) == 5 && g.In(freezer, ItemIds.Flint) == 0, "die kalte zuerst, und nur Verderbliches");
        g.Anna.UseBlock(terminal);
        g.Wait(() => g.Anna.Terminal is { } t && t.Entries.Any(e => e.ItemId == ItemIds.RawMeat && e.Count >= 10), "das Lager zählt beide, die Truhe nur einmal");
        Assert.Equal(10, g.Anna.Terminal!.Entries.Where(e => e.ItemId == ItemIds.RawMeat).Sum(e => e.Count), "nicht doppelt");
        g.Anna.CloseInventory();

        // Gelkompresse: in der Truhe in einem Drittel der Zeit
        g.Put(freezer, 20, S(ItemIds.GelPad, 2));
        g.Idle(2500);
        g.Server.PassDaysForTest((Outfit.GelHours / (double)Stainless.GelFaster + 0.4) / 24);
        g.Wait(() => g.In(freezer, ItemIds.CoolPad) == 2, "kalte Kompressen");

        // Trichter und Greifer dürfen an beide Hälften
        Assert.True(ContainerRules.IsStorage(ContainerKind.Freezer) && ContainerRules.IsPantry(ContainerKind.Freezer)
                    && ContainerRules.OutputSlots(ContainerKind.Freezer).Count() == Stainless.FreezerSlots, "Lager, Herd und Greifer kennen sie");
        var hopper = freezer.Offset(1, 1, 0);
        g.Set((hopper, BlockIds.Hopper));
        g.Put(hopper, 0, S(ItemIds.Carrot, 3));
        g.Wait(() => g.In(freezer, ItemIds.Carrot) == 3, "der Trichter über der rechten Hälfte füllt sie");
    }
}
