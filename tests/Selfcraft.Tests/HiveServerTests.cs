using System.Net;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Bienenstöcke auf dem laufenden Server: Volk einsetzen, wachsen lassen, ernten, umbauen, schleudern, speichern.</summary>
public static class HiveServerTests
{
    private static readonly ushort Knife = ItemRegistry.All.First(i => i.Tool?.Kind == ToolKind.Knife).Id;
    private static readonly PlaceSpot Inside = new(3, 1, 0), Side = new(0, 0, 0);

    private static ItemStack S(ushort id, int count = 1, int data = 0, int extra = 0) => new(id, count, data, extra);

    /// <summary>Server, Anna und ein ebener Hof aus Holz; auf Wunsch in einem Ordner, der bleibt.</summary>
    internal sealed class Game : IDisposable
    {
        public readonly GameServer Server;
        public readonly GameClient Anna;
        public readonly BlockPos Feet;
        private readonly string _dir;
        private readonly bool _keep;

        public Game(string? dir = null, int flowers = 40)
        {
            (_dir, _keep) = (dir ?? MechanicsTests.TempDir(), dir is not null);
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = _dir, Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback, ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false,
            });
            Server.Start();
            Anna = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            Feet = Anna.StartPosition.ToBlockPos();
            Wait(() => Anna.World.HasChunk(Feet.Chunk) && Anna.World.HasChunk(P(-7, -7, -9).Chunk) && Anna.World.HasChunk(P(12, 9, 9).Chunk) && Server.PositionForTest("Anna") is not null, "Chunks");
            TestSite.ClearSky(Server, Anna, Feet, Pump);
            Server.AirTemperatureForTest = 20;
            Server.HiveStingForTest = 0;
            if (dir is not null && Block(P(0, -1, 0)) == BlockIds.Planks) return; // eine geladene Welt steht schon
            var blocks = new List<(BlockPos, ushort)>();
            for (int dz = -9; dz <= 9; dz++)
            for (int dx = -7; dx <= 12; dx++)
                for (int dy = -7; dy <= 9; dy++) blocks.Add((P(dx, dy, dz), dy < -1 ? BlockIds.Stone : dy < 0 ? BlockIds.Planks : BlockIds.Air));
            Server.SetBlocks([.. blocks]);
            Wait(() => Block(P(12, -1, 9)) == BlockIds.Planks && Block(P(0, 1, 0)) == BlockIds.Air, "Hof steht");
            Flowers(flowers);
        }

        /// <summary>So viele Blumen am hinteren Rand, alle in Reichweite von <see cref="At"/>.</summary>
        public void Flowers(int n)
        {
            var bed = new List<(BlockPos, ushort)>();
            for (int i = 0; i < 48; i++) bed.AddRange([(P(-4 + i % 12, -1, 3 + i / 12), BlockIds.Dirt), (P(-4 + i % 12, 0, 3 + i / 12), i < n ? BlockIds.Flower0 : BlockIds.Air)]);
            Server.SetBlocks([.. bed]);
            Wait(() => Enumerable.Range(0, 48).Count(i => Bees.IsFlower(Block(P(-4 + i % 12, 0, 3 + i / 12)))) == n, "Blumen");
        }

        public BlockPos P(int x, int y, int z) => Feet.Offset(x, y, z);
        public BlockPos At => P(2, 0, 0);

        /// <summary>Alles, was der Server hat klingen lassen.</summary>
        public readonly List<Sound> Heard = [];

        public void Pump() => Anna.Poll(e => { if (e is ClientEvent.SoundPlayed s) Heard.Add(s.Sound); });
        public void Wait(Func<bool> condition, string what, int seconds = 20) => Assert.Eventually(condition, Pump, what, seconds * 1000);
        public ushort Block(BlockPos pos) => Anna.World.GetBlock(pos);

        public void Set(params (BlockPos Pos, ushort Id)[] blocks)
        {
            Server.SetBlocks(blocks);
            Wait(() => blocks.All(b => Block(b.Pos) == b.Id), "Blöcke stehen");
        }

        public void Hold(ItemStack stack)
        {
            Server.ClearInventoryForTest("Anna");
            Server.SetSlotForTest("Anna", 0, stack);
            Anna.SelectSlot(0);
            Wait(() => Assert.Placed(Anna.Inventory[0], stack) && Enumerable.Range(1, 8).All(i => Anna.Inventory[i].IsEmpty), "in der Hand");
        }

        public (double Bees, ItemStack[] Slots, HiveNote Note, int Woods) Hive(BlockPos pos) => Server.HiveForTest(pos) ?? throw new Exception("kein Stock");
        public IEnumerable<ItemStack> Bag => Enumerable.Range(0, Anna.Inventory.Size).Select(i => Anna.Inventory[i]);
        public int Have(ushort id) => Anna.Inventory.CountOf(id);
        /// <summary>Dorthin gehen und aufheben, was herumliegt.</summary>
        public void WalkTo(BlockPos pos) => Anna.SendMove(new(pos.X + 0.5, pos.Y, pos.Z + 0.5), 0, 0);

        public int Loose(ushort id) => Anna.Entities.Values.Count(e => e.Kind == EntityKind.Item && e.ItemId == id);
        public string Line(BlockPos pos) => Hives.Line(Block(pos), Anna.Displays.GetValueOrDefault(pos));

        public void Dispose()
        {
            Anna.Dispose();
            Server.Dispose();
            if (!_keep) MechanicsTests.Cleanup(_dir);
        }
    }

    // ---------------- Klotzbeute ----------------

    [Test]
    public static void LogHiveIsHarvestedWithoutBreakingIt()
    {
        using var g = new Game();
        var at = g.At;
        int wood = Hives.WoodCount - 1;
        g.Hold(S(BlockIds.LogHive, 1, 0, wood));
        g.Anna.RequestPlace(at);
        g.Wait(() => Hives.IsLog(g.Block(at)) && !Hives.IsInhabited(g.Block(at)), "die Klotzbeute steht");
        g.Wait(() => Hives.WoodAt(Hives.View(g.Anna.Displays.GetValueOrDefault(at)).Woods, 0) == wood, "alle sehen ihre Holzart");
        Assert.True(g.Hive(at) is { Bees: 0, Note: HiveNote.NoBees }, "noch leer, und kein Volk in der Nähe");

        // der bewohnte Korb gibt sein Volk ab
        g.Hold(S(BlockIds.SkepBees));
        g.Anna.UseBlock(at);
        g.Wait(() => Hives.IsInhabited(g.Block(at)) && g.Have(BlockIds.Skep) == 1 && g.Have(BlockIds.SkepBees) == 0, "das Volk ist umgezogen, der leere Korb bleibt");
        double start = g.Hive(at).Bees;
        Assert.True(start >= Colony.SkepBrings && start < Colony.SkepBrings + 50, $"es bringt {start:0} Bienen mit");
        g.Hold(S(BlockIds.SkepBees));
        g.Anna.UseBlock(at);
        g.Wait(() => g.Server.ContainerSlotsForTest(at) is not null, "");
        Assert.True(g.Have(BlockIds.SkepBees) == 1, "ein zweites Volk passt nicht hinein");

        // neun Tage: Es wächst und füllt Waben
        g.Server.PassDaysForTest(9);
        var hive = g.Hive(at);
        Assert.True(hive.Bees > start * 1.3 && hive.Bees <= Colony.LogCap && hive.Slots.Count(Frames.IsFull) >= 2, $"gewachsen auf {hive.Bees:0}, {hive.Slots.Count(Frames.IsFull)} volle Waben");
        g.Wait(() => g.Line(at).StartsWith("Volk: stark"), "Infofeld: " + g.Line(at));

        int full = Array.FindIndex(hive.Slots, Frames.IsFull);
        g.Hold(S(Knife));
        g.Anna.UseBlock(at, false, new PlaceSpot((byte)full, 1, 0));
        g.Wait(() => Hives.IsOpen(g.Block(at)), "zu: Der erste Klick öffnet nur");
        Assert.Equal(0, g.Have(ItemIds.Honeycomb), "noch nichts geschnitten");
        Assert.Equal(HiveNote.Open, g.Hive(at).Note, "offen sammeln sie nicht");
        g.Anna.UseBlock(at, false, new PlaceSpot((byte)full, 1, 0));
        g.Wait(() => g.Have(ItemIds.Honeycomb) == Frames.CombsPerLogComb && g.Anna.Inventory[0].Data == 1, "eine Wabe, das Messer nutzt sich ab");
        Assert.True(Hives.IsInhabited(g.Block(at)) && g.Hive(at).Slots[full].IsEmpty && g.Hive(at).Bees > start, "das Volk bleibt");
        g.Anna.UseBlock(at, false, new PlaceSpot((byte)full, 1, 0));
        g.Wait(() => g.Anna.Inventory[0].Data == 1, "dort ist nichts mehr");
        g.Hold(default);
        g.Anna.UseBlock(at, false, Inside);
        try { g.Wait(() => !Hives.IsOpen(g.Block(at)), "mit leerer Hand geht sie zu"); }
        catch (Exception e) { throw new Exception($"{e.Message}; Leben {g.Anna.Stats?.Health}, Feld {g.Anna.Inventory.Selected}, Gepäck {string.Join(", ", g.Bag.Where(x => !x.IsEmpty))}"); }
        g.Server.PassDaysForTest(6);
        Assert.True(Frames.IsFull(g.Hive(at).Slots[full]), "sie bauen neu und füllen wieder");

        // abgebaut: der Stock kommt mit seinem Holz zurück, die vollen Waben fallen heraus, das Volk ist fort
        g.Anna.RequestBreak(at);
        g.Wait(() => g.Block(at) == BlockIds.Air && g.Have(BlockIds.LogHive) + g.Loose(BlockIds.LogHive) == 1 && g.Have(ItemIds.Honeycomb) + g.Loose(ItemIds.Honeycomb) > 0, "abgebaut");
        g.WalkTo(at);
        g.Wait(() => g.Have(BlockIds.LogHive) == 1, "aufgehoben");
        Assert.Equal(wood, g.Bag.First(s => s.Id == BlockIds.LogHive).Extra, "dieselbe Holzart");
    }

    // ---------------- Magazinbeute ----------------

    [Test]
    public static void FramesGoInAndOutOfTheMagazineHive()
    {
        using var g = new Game();
        var at = g.At;
        g.Set((at, Hives.MagazineHive(0)));
        g.Hold(S(BlockIds.SkepBees));
        g.Anna.UseBlock(at);
        Thread.Sleep(300);
        g.Pump();
        Assert.True(!Hives.IsInhabited(g.Block(at)) && g.Have(BlockIds.SkepBees) == 1, "ohne Rähmchen zieht kein Volk ein");

        g.Hold(S(ItemIds.HiveFrame, 8));
        g.Anna.UseBlock(at, false, Inside);
        g.Wait(() => Hives.IsOpen(g.Block(at)), "der Deckel ist ab");
        for (int i = 0; i < 8; i++) g.Anna.UseBlock(at, false, new PlaceSpot((byte)i, 1, 0));
        g.Wait(() => g.Have(ItemIds.HiveFrame) == 0 && g.Hive(at).Slots.Take(8).All(s => s == Frames.Empty), "acht Rähmchen hängen darin");
        g.Hold(S(ItemIds.HiveFrame));
        g.Anna.UseBlock(at, false, Inside);
        Thread.Sleep(200);
        Assert.Equal(8, g.Hive(at).Slots.Count(s => !s.IsEmpty), "mehr passen nicht");

        g.Hold(S(ItemIds.WaxSheet, 2));
        g.Anna.UseBlock(at, false, new PlaceSpot(0, 1, 0));
        g.Wait(() => g.Hive(at).Slots[0] == Frames.Founded && g.Have(ItemIds.WaxSheet) == 1, "Wachsplatte eingesetzt");
        g.Hold(S(BlockIds.SkepBees, 1));
        g.Anna.UseBlock(at);
        g.Wait(() => Hives.IsInhabited(g.Block(at)), "das Volk zieht in den offenen Stock");
        g.Hold(default);
        g.Anna.UseBlock(at, false, Side);
        g.Wait(() => !Hives.IsOpen(g.Block(at)), "seitlich angefasst geht er zu");

        g.Server.PassDaysForTest(14);
        var hive = g.Hive(at);
        Assert.True(hive.Slots.Take(8).Count(Frames.IsFull) >= 3, $"volle Rähmchen nach zwei Wochen: {hive.Slots.Count(Frames.IsFull)}");
        g.Anna.UseBlock(at, false, Inside);
        g.Wait(() => Hives.IsOpen(g.Block(at)), "offen");
        int full = Array.FindIndex(hive.Slots, Frames.IsFull);
        g.Wait(() => Hives.LookAt(g.Anna.Displays.GetValueOrDefault(at), 0, full) == FrameLook.Full, "man sieht, welches voll ist");
        g.Anna.UseBlock(at, false, new PlaceSpot((byte)full, 1, 0));
        g.Wait(() => g.Anna.Inventory[0] == Frames.Full && g.Hive(at).Slots[full].IsEmpty, "mit der Hand heraus");
        g.Wait(() => Hives.LookAt(g.Anna.Displays.GetValueOrDefault(at), 0, full) == FrameLook.None, "die Lücke sieht man");
        g.Anna.UseBlock(at, false, new PlaceSpot((byte)full, 1, 0));
        g.Wait(() => g.Hive(at).Slots[full] == Frames.Full && g.Have(ItemIds.HiveFrame) == 0, "und wieder hinein");

        // mit dem Messer gleich im Stock
        g.Hold(S(Knife));
        g.Anna.UseBlock(at, false, new PlaceSpot((byte)full, 1, 0));
        g.Wait(() => g.Have(ItemIds.Honeycomb) == Frames.CombsPerFrame && g.Hive(at).Slots[full] == Frames.Empty, "herausgeschnitten, das Rähmchen ist leer und bleibt");
        Assert.True(Hives.IsInhabited(g.Block(at)) && g.Hive(at).Bees > Colony.SkepBrings, "dem Volk fehlt nichts");
    }

    [Test]
    public static void MagazinesGoOnAndOff()
    {
        using var g = new Game();
        var at = g.At;
        var top = at.Offset(0, 1, 0);
        g.Set((at, Hives.MagazineHive(2)));
        g.Server.SetHiveForTest(at, 12_000, [.. Enumerable.Repeat(Frames.Drawn, 8)], Hives.WithWood(0, 0, 1));
        g.Set((top, BlockIds.Stone));
        g.Hold(S(ItemIds.HiveMagazine, 3, 0, 2));
        g.Anna.UseBlock(at);
        Thread.Sleep(200);
        g.Pump();
        Assert.True(Hives.Magazines(g.Block(at)) == 1 && g.Have(ItemIds.HiveMagazine) == 3, "unter einem Stein ist kein Platz");
        g.Set((top, BlockIds.Air));
        g.Anna.UseBlock(at);
        g.Wait(() => Hives.Magazines(g.Block(at)) == 2 && g.Block(top) == Hives.TopFor(g.Block(at)) && g.Have(ItemIds.HiveMagazine) == 2, "ein zweites obenauf");
        g.Anna.UseBlock(top);
        g.Wait(() => Hives.Magazines(g.Block(at)) == 3 && g.Block(top) == Hives.TopFor(g.Block(at)) && g.Have(ItemIds.HiveMagazine) == 1, "ein drittes, auch von oben angeklickt");
        g.Anna.UseBlock(at);
        Thread.Sleep(200);
        g.Pump();
        Assert.True(Hives.Magazines(g.Block(at)) == 3 && g.Have(ItemIds.HiveMagazine) == 1, "mehr trägt sie nicht");
        Assert.True(Hives.IsInhabited(g.Block(at)) && g.Hive(at).Bees >= 12_000 && g.Hive(at).Slots.Take(8).All(s => s == Frames.Drawn), "das Volk merkt vom Umbau nichts");
        Assert.True(Hives.WoodAt(g.Hive(at).Woods, 0) == 1 && Hives.WoodAt(g.Hive(at).Woods, 2) == 2, "jedes Magazin behält sein Holz");
        g.Server.PassDaysForTest(20);
        Assert.True(g.Hive(at).Bees > Colony.MagazineCap(1), "mit mehr Platz wächst es weiter");

        // ein Rähmchen oben: erst muss es heraus
        g.Hold(Frames.Empty);
        g.Anna.UseBlock(top, false, new PlaceSpot(4, 1, 0));
        g.Wait(() => Hives.IsOpen(g.Block(at)) && Hives.IsOpen(g.Block(top)), "beide Hälften offen");
        g.Server.PutInContainerForTest(at, 16 + 4, Frames.Empty);
        g.Hold(default);
        g.Anna.UseBlock(top, true, Inside);
        Thread.Sleep(200);
        g.Pump();
        Assert.Equal(3, Hives.Magazines(g.Block(at)), "nicht leer: Es bleibt");
        g.Anna.UseBlock(top, false, new PlaceSpot(4, 1, 0));
        g.Wait(() => g.Have(ItemIds.HiveFrame) == 1, "Rähmchen heraus");
        for (int left = 2; left >= 1; left--)
        {
            g.Hold(default);
            g.Anna.UseBlock(at, true, Inside);
            g.Wait(() => Hives.Magazines(g.Block(at)) == left && g.Have(ItemIds.HiveMagazine) == 1, $"noch {left}");
            Assert.Equal(2, g.Bag.First(s => s.Id == ItemIds.HiveMagazine).Extra, "mit seinem Holz");
        }
        g.Wait(() => g.Block(top) == BlockIds.Air && Hives.IsInhabited(g.Block(at)), "oben ist wieder Luft, das Volk lebt noch"); // die obere Hälfte kommt mit eigener Nachricht
        g.Hold(default);
        g.Anna.UseBlock(at, true, Inside);
        Thread.Sleep(200);
        g.Pump();
        Assert.Equal(1, Hives.Magazines(g.Block(at)), "das unterste bleibt");
    }

    [Test]
    public static void BreakingEitherHalfGivesEverythingBack()
    {
        using var g = new Game();
        foreach (bool upper in new[] { true, false })
        {
            var at = upper ? g.At : g.P(0, 0, 2);
            ushort block = Hives.MagazineHive(1, 2);
            g.Set((at, block), (at.Offset(0, 1, 0), Hives.TopFor(block)));
            g.Server.SetHiveForTest(at, 20_000, [Frames.Full, Frames.Drawn, .. Enumerable.Repeat(ItemStack.Empty, 6), Frames.Full], Hives.WithWood(Hives.WithWood(0, 0, 1), 1, 3));
            g.Hold(default);
            g.Anna.RequestBreak(upper ? at.Offset(0, 1, 0) : at);
            g.Wait(() => g.Block(at) == BlockIds.Air && g.Block(at.Offset(0, 1, 0)) == BlockIds.Air, "beide Hälften weg");
            g.WalkTo(at);
            g.Wait(() => g.Have(BlockIds.MagazineHive) == 1 && g.Have(ItemIds.HiveMagazine) == 1 && g.Have(ItemIds.HiveFrame) == 3, "alles kommt zurück");
            var bag = g.Bag.Where(s => !s.IsEmpty).ToList();
            Assert.True(bag.First(s => s.Id == BlockIds.MagazineHive).Extra == 1 && bag.First(s => s.Id == ItemIds.HiveMagazine).Extra == 3
                        && bag.Where(Frames.IsFull).Sum(s => s.Count) == 2, "Holz und Honig wie zuvor");
        }
    }

    // ---------------- Zeit ----------------

    [Test]
    public static void ColonyRestsInTheColdAndNamesWhatIsMissing()
    {
        using var g = new Game();
        var at = g.At;
        g.Set((at, Hives.MagazineHive(0)));
        g.Server.SetHiveForTest(at, 10_000, [.. Enumerable.Repeat(Frames.Full, 8)]);
        g.Server.AirTemperatureForTest = -3;
        g.Server.PassDaysForTest(9);
        var cold = g.Hive(at);
        Assert.True(cold.Bees == 10_000 && cold.Slots.Count(Frames.IsFull) == 7 && cold.Note == HiveNote.TooCold, $"ruht bei Kälte ({cold.Bees:0}, {cold.Note})");
        g.Wait(() => g.Line(at).EndsWith("zu kalt"), "steht im Infofeld");
        g.Server.AirTemperatureForTest = -15;
        g.Server.PassDaysForTest(9);
        double frost = g.Hive(at).Bees;
        Assert.True(frost < 10_000 && frost > 6_000, $"strenger Frost: {frost:0}");

        g.Server.AirTemperatureForTest = 20;
        g.Hive(at);
        g.Server.PassDaysForTest(3);
        Assert.True(g.Hive(at) is { Note: HiveNote.None or HiveNote.NoRoom } warm && warm.Bees > frost, $"im Warmen geht es weiter ({g.Hive(at).Note}, {g.Hive(at).Bees:0} statt {frost:0})");
        g.Flowers(3);
        g.Hive(at);
        g.Server.PassDaysForTest(30);
        Assert.True(g.Hive(at) is { Note: HiveNote.FewFlowers } hungry && hungry.Bees < frost, "ohne Blumen schrumpft es");
        g.Flowers(40);
        g.Server.SetHiveForTest(at, 15_000, [.. Enumerable.Repeat(Frames.Full, 8)]);
        Assert.Equal(HiveNote.NoRoom, g.Hive(at).Note, "alles voll");
    }

    [Test]
    public static void LongAbsenceIsCaughtUp()
    {
        using var g = new Game();
        var at = g.At;
        g.Set((at, Hives.MagazineHive(0)));
        ItemStack[] frames = [.. Enumerable.Repeat(Frames.Empty, 8)];
        g.Server.SetHiveForTest(at, 9_000, frames);
        g.Server.PassDaysForTest(10);
        var once = g.Hive(at);
        g.Server.SetHiveForTest(at, 9_000, frames);
        for (int i = 0; i < 20; i++) { g.Server.PassDaysForTest(0.5); g.Hive(at); }
        var often = g.Hive(at);
        double Work(ItemStack[] slots) => slots.Sum(s => Frames.Of(s) is var f ? f.Honey + f.Comb * Colony.CombWork : 0);
        Assert.True(System.Math.Abs(once.Bees - often.Bees) < 50 && System.Math.Abs(Work(once.Slots) - Work(often.Slots)) < 4,
            $"am Stück {once.Bees:0} / {Work(once.Slots):0}, in Teilen {often.Bees:0} / {Work(often.Slots):0}");
        Assert.True(Work(once.Slots) > 200, "und es ist viel geschehen");
    }

    [Test]
    public static void HivesAreSaved()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos at, press;
            ushort block = Hives.MagazineHive(3, 2, inhabited: true);
            double bees;
            int woods = Hives.WithWood(Hives.WithWood(0, 0, 4), 1, 2);
            using (var g = new Game(dir))
            {
                (at, press) = (g.At, g.P(0, 0, -2));
                g.Set((at, Hives.With(block, inhabited: false)), (at.Offset(0, 1, 0), Hives.TopFor(block)), (press, BlockIds.Extractor));
                g.Server.SetHiveForTest(at, 21_000, [Frames.Full, Frames.Make(new(40, 100, false)), .. Enumerable.Repeat(ItemStack.Empty, 6), Frames.Founded], woods);
                g.Server.SetExtractorForTest(press, [Frames.Make(new(70, 100, false)), default, default, default, S(ItemIds.HoneyLiquid, 2), Barrels.Bucket(ItemIds.HoneyLiquid, 3)]);
                g.Wait(() => Hives.IsInhabited(g.Block(at)), "bewohnt");
                g.Server.AirTemperatureForTest = -2;
                bees = g.Hive(at).Bees;
            }
            using (var g = new Game(dir))
            {
                g.Server.AirTemperatureForTest = -2;
                g.Wait(() => Hives.IsMagazine(g.Block(at)), "geladen");
                var hive = g.Hive(at);
                Assert.True(g.Block(at) == block && g.Block(at.Offset(0, 1, 0)) == Hives.TopFor(block), "der Stock steht, beide Hälften");
                Assert.True(System.Math.Abs(hive.Bees - bees) < 200 && hive.Woods == woods, $"Volk {hive.Bees:0} statt {bees:0}, Holz {hive.Woods}");
                Assert.True(hive.Slots[0] == Frames.Full && Frames.Of(hive.Slots[1]).Honey >= 40 && Frames.LookOf(hive.Slots[8]) is FrameLook.Foundation or FrameLook.Building, "Rähmchen");
                var spun = g.Server.ExtractorForTest(press)!.Value;
                Assert.True(Frames.Of(spun.Slots[0]).Honey == 70 && Barrels.LitersIn(spun.Slots[Extracting.BucketSlot]) is >= 3 and <= 5, "Schleuder mit Honig und Eimer");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void ACustomColonyMovesInByItself()
    {
        using var g = new Game(flowers: 30);
        var at = g.At;
        g.Set((at, Hives.LogHive(0)), (g.P(-2, 0, 0), (ushort)(BlockIds.SkepBees + 1)));
        g.Hive(at);
        Assert.Equal(HiveNote.Scouted, g.Hive(at).Note, "Bienen haben ihn entdeckt");
        g.Server.PassDaysForTest(12);
        g.Hive(at);
        g.Wait(() => Hives.IsInhabited(g.Block(at)), "ein Volk ist eingezogen");
        Assert.True(g.Hive(at).Bees is >= Colony.MovedIn * 0.9 and < Colony.LogCap, "ein junges Volk");
        Assert.True(Facings.Base(g.Block(g.P(-2, 0, 0))) is BlockIds.SkepBees or BlockIds.SkepFull, "der Korb behält seines");

        // andersherum: Neben einer bewohnten Beute füllt sich auch ein leerer Korb
        g.Set((g.P(-2, 0, 0), (ushort)(BlockIds.Skep + 1)));
        g.Server.SkepForTest(g.P(-2, 0, 0));
        g.Server.PassDaysForTest(11);
        g.Server.SkepForTest(g.P(-2, 0, 0));
        g.Wait(() => Facings.Base(g.Block(g.P(-2, 0, 0))) is BlockIds.SkepBees or BlockIds.SkepFull, "der Korb bekommt ein Volk aus der Beute");
    }

    [Test]
    public static void BeesStingWhoReachesIn()
    {
        using var g = new Game();
        var at = g.At;
        g.Set((at, Hives.MagazineHive(0, open: true)));
        g.Server.SetHiveForTest(at, 15_000, [Frames.Full, Frames.Full, Frames.Full]);
        g.Server.SetHealthForTest("Anna", 15);
        g.Wait(() => g.Anna.Stats?.Health is < 16 and > 14, "Leben");
        float before = g.Anna.Stats!.Health;
        g.Hold(default);
        g.Anna.UseBlock(at, false, new PlaceSpot(0, 1, 0));
        g.Wait(() => g.Have(ItemIds.HiveFrame) == 1, "ohne Stich");
        Assert.True(g.Anna.Stats!.Health >= before - 0.01f, "Glück gehabt");
        Assert.True(!g.Heard.Contains(Sound.BeeSting), "ohne Stich kein Klang");
        g.Server.HiveStingForTest = 1;
        g.Hold(default);
        g.Anna.UseBlock(at, false, new PlaceSpot(1, 1, 0));
        g.Wait(() => g.Anna.Stats!.Health < before - 1, "gestochen");
        g.Wait(() => g.Heard.Contains(Sound.BeeSting), "der Stich ist zu hören");
        // ein leerer Stock sticht nicht
        g.Server.SetHiveForTest(at, 0);
        g.Hold(default);
        float now = g.Anna.Stats!.Health;
        g.Anna.UseBlock(at, false, new PlaceSpot(2, 1, 0));
        g.Wait(() => g.Have(ItemIds.HiveFrame) == 1, "drittes Rähmchen");
        Thread.Sleep(300);
        g.Pump();
        Assert.True(g.Anna.Stats!.Health >= now - 0.01f, "niemand da, der sticht");
    }

    // ---------------- Rauchgerät und Imkerkleidung ----------------

    [Test]
    public static void SmokeCalmsTheColonyForAWhile()
    {
        using var g = new Game();
        var at = g.At;
        g.Set((at, Hives.MagazineHive(0, open: true)));
        g.Server.SetHiveForTest(at, 15_000, [.. Enumerable.Repeat(Frames.Full, 8)]);
        g.Server.SetHealthForTest("Anna", 15);
        g.Server.HiveStingForTest = 1;
        g.Wait(() => g.Anna.Stats?.Health is < 16 and > 14, "Leben");

        // ohne Trockengras bleibt es kalt
        g.Hold(S(ItemIds.Smoker));
        g.Anna.UseBlock(at);
        Thread.Sleep(300);
        g.Pump();
        Assert.True(g.Hive(at).Note != HiveNote.Calm && g.Anna.Inventory[0].Data == 0, "ohne Trockengras kein Rauch");

        g.Server.SetSlotForTest("Anna", 3, S(ItemIds.DryGrass, 2));
        g.Wait(() => g.Have(ItemIds.DryGrass) == 2, "Trockengras");
        g.Anna.UseBlock(at);
        g.Wait(() => g.Have(ItemIds.DryGrass) == 1 && g.Anna.Inventory[0].Data == 1, "eine Handvoll verschwelt, das Gerät nutzt sich ab");
        g.Wait(() => g.Line(at).EndsWith("ruhig"), "Infofeld: " + g.Line(at));
        float before = g.Anna.Stats!.Health;
        for (int i = 0; i < 3; i++)
        {
            g.Hold(default);
            g.Anna.UseBlock(at, false, new PlaceSpot((byte)i, 1, 0));
            g.Wait(() => g.Have(ItemIds.HiveFrame) == 1, "Rähmchen " + i);
        }
        Thread.Sleep(200);
        g.Pump();
        Assert.True(g.Anna.Stats!.Health >= before - 0.01f, "das ruhige Volk sticht nicht");

        // nach ein paar Stunden ist es vorbei
        g.Server.PassDaysForTest((Apiary.CalmHours + 0.5) / 24);
        g.Hold(default);
        g.Anna.UseBlock(at, false, new PlaceSpot(4, 1, 0));
        g.Wait(() => g.Anna.Stats!.Health < before - 1, "wieder wach");
    }

    [Test]
    public static void SmokeWorksOnSkepsAndWildHives()
    {
        using var g = new Game();
        g.Server.HiveStingForTest = 1;
        g.Server.SetHealthForTest("Anna", 15);
        g.Wait(() => g.Anna.Stats?.Health is < 16 and > 14, "Leben");
        float before = g.Anna.Stats!.Health;
        foreach (ushort home in new[] { BlockIds.SkepFull, BlockIds.WildHive })
        {
            if (home == BlockIds.WildHive) g.Set((g.At.Offset(0, 0, -1), BlockIds.Log));
            g.Set((g.At, home));
            g.Hold(S(ItemIds.Smoker));
            g.Server.SetSlotForTest("Anna", 3, S(ItemIds.DryGrass));
            g.Wait(() => g.Have(ItemIds.DryGrass) == 1, "Trockengras");
            g.Anna.UseBlock(g.At);
            g.Wait(() => g.Have(ItemIds.DryGrass) == 0, "eingeräuchert: " + home);
            g.Anna.RequestBreak(g.At);
            g.Wait(() => g.Block(g.At) == BlockIds.Air, "ausgenommen: " + home);
            Thread.Sleep(200);
            g.Pump();
            Assert.True(g.Anna.Stats!.Health >= before - 0.01f, "kein Stich: " + home);
        }
        // ein leerer Korb lässt sich nicht einräuchern
        g.Set((g.At, BlockIds.Skep));
        g.Hold(S(ItemIds.Smoker));
        g.Server.SetSlotForTest("Anna", 3, S(ItemIds.DryGrass));
        g.Wait(() => g.Have(ItemIds.DryGrass) == 1, "Trockengras");
        g.Anna.UseBlock(g.At);
        Thread.Sleep(300);
        g.Pump();
        Assert.Equal(1, g.Have(ItemIds.DryGrass), "nichts zu beruhigen");
    }

    [Test]
    public static void BeeSuitKeepsEveryStingOff()
    {
        (int Slot, ushort Id)[] suit = [(ArmorRules.ClothingFirst, ItemIds.BeeHat), (ArmorRules.ClothingFirst + 1, ItemIds.BeeJacket), (ArmorRules.ClothingFirst + 2, ItemIds.BeeTrousers)];
        Assert.True(System.Math.Abs(suit.Sum(p => Apiary.Guard(p.Id)) - 1) < 1e-9 && suit.All(p => Apiary.Guard(p.Id) is > 0 and < 1), "zusammen genau alles");
        Assert.Equal(0.0, Apiary.Guard(ItemIds.LinenShirt), "Leinen schützt nicht");

        using var g = new Game();
        var at = g.At;
        g.Set((at, Hives.MagazineHive(0, open: true)));
        g.Server.SetHiveForTest(at, 15_000, [.. Enumerable.Repeat(Frames.Full, 8)]);
        g.Server.SetHealthForTest("Anna", 15);
        g.Server.HiveStingForTest = 1;
        g.Wait(() => g.Anna.Stats?.Health is < 16 and > 14, "Leben");
        float before = g.Anna.Stats!.Health;
        g.Hold(default);
        foreach (var (slot, id) in suit) g.Server.SetArmorForTest("Anna", slot, id);
        g.Wait(() => suit.All(p => g.Anna.Armor[p.Slot].Id == p.Id), "angezogen");
        for (int i = 0; i < 4; i++)
        {
            g.Server.SetSlotForTest("Anna", 0, default);
            g.Wait(() => g.Anna.Inventory[0].IsEmpty, "die Hand ist frei");
            g.Anna.UseBlock(at, false, new PlaceSpot((byte)i, 1, 0));
            g.Wait(() => g.Hive(at).Slots[i].IsEmpty, "Rähmchen " + i);
        }
        g.Wait(() => suit.All(p => g.Anna.Armor[p.Slot].Data == 4), "jeder abgehaltene Stich nutzt alle Teile um 1 ab");
        Assert.True(g.Anna.Stats!.Health >= before - 0.01f, "keiner kommt durch");
    }

    // ---------------- Honigschleuder ----------------

    [Test]
    public static void ExtractorTurnedByHand()
    {
        using var g = new Game(flowers: 0);
        var at = g.At;
        g.Hold(S(BlockIds.Extractor));
        g.Anna.RequestPlace(at);
        g.Wait(() => Hives.IsExtractor(g.Block(at)), "steht");
        g.Hold(Frames.Full.WithCount(4));
        for (int i = 0; i < 4; i++) g.Anna.UseBlock(at);
        g.Wait(() => g.Have(ItemIds.HiveFrame) == 0 && Extracting.View(g.Anna.Displays.GetValueOrDefault(at)) is { Work: true } v && Enumerable.Range(0, 4).All(i => v.LookAt(i) == FrameLook.Full), "vier volle Rähmchen im Korb");
        g.Hold(Frames.Drawn);
        g.Anna.UseBlock(at);
        Thread.Sleep(200);
        g.Pump();
        Assert.Equal(1, g.Have(ItemIds.HiveFrame), "ohne Honig kommt es nicht hinein");
        g.Hold(S(ItemIds.Bucket));
        g.Anna.UseBlock(at);
        g.Wait(() => g.Have(ItemIds.Bucket) == 0 && g.Server.ExtractorForTest(at)!.Value.Slots[Extracting.BucketSlot].Id == ItemIds.Bucket, "Eimer am Hahn");

        g.Hold(default);
        long begun = Environment.TickCount64;
        g.Wait(() => { g.Anna.Grind(at); Thread.Sleep(60); return !Extracting.HasWork(g.Server.ExtractorForTest(at)!.Value.Slots); }, "leer geschleudert", 40);
        double seconds = (Environment.TickCount64 - begun) / 1000.0;
        Assert.True(seconds > Extracting.Seconds * 0.7, $"ein Gang dauert ({seconds:0.0} s)");
        g.Wait(() => Barrels.LitersIn(g.Server.ExtractorForTest(at)!.Value.Slots[Extracting.BucketSlot]) == 3, "drei Liter im Eimer");
        Assert.True(g.Server.ExtractorForTest(at)!.Value.Slots.Take(4).All(s => s == Frames.Drawn), "die ausgebauten Waben bleiben");

        g.Anna.UseBlock(at, false, new PlaceSpot(8, 1, 8));
        g.Wait(() => g.Anna.Inventory[0].Id == ItemIds.BucketHoney && Barrels.LitersIn(g.Anna.Inventory[0]) == 3, "den Eimer nimmt man unten");
        for (int left = 3; left >= 0; left--)
        {
            g.Hold(default);
            g.Anna.UseBlock(at);
            g.Wait(() => g.Anna.Inventory[0] == Frames.Drawn && g.Server.ExtractorForTest(at)!.Value.Slots.Take(4).Count(s => !s.IsEmpty) == left, "Rähmchen heraus");
        }
        Assert.True(g.Server.ExtractorForTest(at)!.Value.Kettle < 1e-6 && g.Have(ItemIds.Beeswax) == 0, "nichts übrig, und kein Wachs");
    }

    [Test]
    public static void ExtractorOnTheShaft()
    {
        using var g = new Game(flowers: 0);
        var at = g.P(2, 4, 0);
        var above = at.Offset(0, 1, 0);
        g.Set((at, BlockIds.Extractor), (above, BlockIds.Distributor), (above.Offset(0, 0, 1), Rotors.Make(RotorKind.WindSmall, 1, 2)));
        g.Wait(() => g.Server.PowerAt(at).Supply > 0, "die Welle dreht");
        double idle = g.Server.PowerAt(at).Demand;
        g.Server.SetExtractorForTest(at, [Frames.Full, Frames.Full, default, default, default, S(ItemIds.Bucket)]);
        g.Wait(() => g.Server.PowerAt(at).Demand > idle, "sie braucht Kraft, solange Honig darin ist");
        g.Wait(() => g.Server.ExtractorForTest(at)!.Value.Slots.Take(2).All(s => s == Frames.Drawn), "geschleudert, ohne dass jemand kurbelt", 90);
        var (slots, kettle) = g.Server.ExtractorForTest(at)!.Value;
        g.Wait(() => Barrels.LitersIn(g.Server.ExtractorForTest(at)!.Value.Slots[Extracting.BucketSlot]) == 1, "ein Liter im Eimer, ein halber bleibt im Kessel");
        Assert.True(System.Math.Abs(kettle + Barrels.LitersIn(slots[Extracting.BucketSlot]) - 1.5) < 1e-6, "nichts verloren");
    }

    /// <summary>Greifer: Magazinbeute → Schleuder → Truhe; ein Trichter hängt leere Rähmchen in den Stock.</summary>
    [Test]
    public static void GrabbersAndHoppersHandleFrames()
    {
        using var g = new Game();
        var hive = g.P(2, 1, 0);
        BlockPos spinner = hive.Offset(2, 0, 0), chest = hive.Offset(4, 0, 0), grab1 = hive.Offset(1, 0, 0), grab2 = hive.Offset(3, 0, 0), hopper = hive.Offset(0, 1, 0);
        ushort east = (ushort)(BlockIds.Grabber + 1);
        g.Set((hive, Hives.MagazineHive(0)), (spinner, BlockIds.Extractor), (chest, BlockIds.Chest), (grab1, east), (grab2, east), (hopper, BlockIds.Hopper), (hopper.Offset(0, 1, 0), BlockIds.Chest),
            (grab1.Offset(0, 1, 0), BlockIds.Distributor), (spinner.Offset(0, 1, 0), BlockIds.Distributor), (grab2.Offset(0, 1, 0), BlockIds.Distributor),
            (grab1.Offset(0, 1, 1), Rotors.Make(RotorKind.WindLarge, 1, 2)));
        g.Server.SetHiveForTest(hive, 0, [Frames.Full, Frames.Drawn, Frames.Full]);
        g.Server.PutInContainerForTest(hopper.Offset(0, 1, 0), 0, Frames.Empty.WithCount(2));
        g.Wait(() => g.Server.PowerAt(spinner).Supply > 0 && g.Server.PowerAt(grab2).Supply > 0, "Kraft");
        g.Wait(() => g.Server.ContainerSlotsForTest(chest).Where(s => !s.IsEmpty).Sum(s => s.Count) == 2, "zwei geschleuderte Rähmchen in der Truhe", 120);
        Assert.True(g.Server.ContainerSlotsForTest(chest).Where(s => !s.IsEmpty).All(s => s.WithCount(1) == Frames.Drawn), "ausgebaut und leer");
        g.Wait(() => g.Hive(hive).Slots.Count(s => s == Frames.Empty) == 2, "der Trichter hat zwei leere eingehängt");
        Assert.True(g.Hive(hive).Slots.Count(s => s == Frames.Drawn) == 1, "was nicht voll ist, bleibt im Stock");
        Assert.True(System.Math.Abs(g.Server.ExtractorForTest(spinner)!.Value.Kettle - 1.5) < 1e-6, "der Honig steht im Kessel");
    }
}
