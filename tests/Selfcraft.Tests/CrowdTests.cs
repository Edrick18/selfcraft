using System.Diagnostics;
using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Content.Trade;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Acht Mitspieler spielen gleichzeitig ein gemischtes Programm, ein Teil davon auf schlechten Leitungen. Danach sehen alle dasselbe wie der Server, nichts
/// hat sich verdoppelt, nichts ist verschwunden, der Server hielt seinen Takt, und nach einem Neustart stimmt alles. CROWD_SECONDS verlängert den Lauf,
/// CROWD_SEED würfelt ihn anders.
/// </summary>
public static class CrowdTests
{
    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    private static readonly string[] Names = ["Anna", "Bernd", "Clara", "David", "Emil", "Frieda", "Gustav", "Hanna"];

    /// <summary>Der Platz: Kisten, Amboss, Kochfeuer, Betten, See mit Booten, Schlucht mit Hängebrücke, Seilbahn, Bauplätze. Alles um Annas Startpunkt.</summary>
    private sealed class Town : IDisposable
    {
        public const int Half = 30, Long = 16, Span = 13;
        public readonly GameServer Server;
        public readonly List<Visitor> All = [];
        public readonly BlockPos F;
        public readonly BlockPos[] Chests, Beds;
        public readonly BlockPos Anvil, Fire, Drive, Turn, Camera;
        public readonly List<string> Trouble = [];
        public int Dog, Boat, Raft;
        public readonly TradeCamp Camp;
        public bool Night, Quiet;
        public readonly List<string> Log = [];
        private readonly Stopwatch _watch = Stopwatch.StartNew();
        public double SlowestTick, SlowestFrame;
        public readonly List<double> Means = [];
        public readonly List<string> Spikes = [];
        public double Began;
        public void Begin()
        {
            (Began, SlowestTick, SlowestFrame) = (_watch.Elapsed.TotalSeconds, 0, 0);
            foreach (var v in All) v.Lags.Clear(); // das Aufbauen zählt nicht
        }
        private double _nextLook;
        private TimeSpan _collected;

        public Town(string dir, LineQuality?[] lines, int seed, bool build = true, BlockPos? at = null)
        {
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, WorldName = "Dorf", Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 4, Admins = ["Anna"], SpawnCreatures = true,
                AutosaveInterval = TimeSpan.FromSeconds(20),
            });
            Server.Log += line => { lock (Log) Log.Add(line); };
            Server.Start();
            Server.NoSightForTest = true;
            Server.AirTemperatureForTest = 16;
            for (int i = 0; i < lines.Length; i++) All.Add(new Visitor(Server, Names[i], lines[i], seed * 31 + i));
            F = at ?? All[0].Client.StartPosition.ToBlockPos();
            Chests = [F.Offset(0, 0, 3), F.Offset(2, 0, 3), F.Offset(4, 0, 3)];
            (Anvil, Fire) = (F.Offset(7, 0, 3), F.Offset(10, 0, 3));
            Beds = [.. Enumerable.Range(0, 8).Select(i => F.Offset(-8 + 2 * i, 0, -5))];
            (Drive, Turn, Camera) = (F.Offset(-20, 2, -26), F.Offset(-20, 2, -26 + Long), F.Offset(14, 0, 8));
            Camp = Server.Generator.TradeCampsWithin(F.X, F.Z, 4000).Where(c => c.Type is not (CampType.Water or CampType.Treehouse)).MinBy(c => Math.Abs(c.X - F.X) + Math.Abs(c.Z - F.Z))!;
            if (build) Build();
        }

        public Vec3d At(double x, double z) => new(F.X + 0.5 + x, F.Y, F.Z + 0.5 + z);

        private long _lastFrame;
        private double _gap;

        /// <summary>Ein Bild für alle.</summary>
        public void Frame()
        {
            long from = Stopwatch.GetTimestamp();
            if (_lastFrame != 0) _gap = Math.Max(_gap, Stopwatch.GetElapsedTime(_lastFrame, from).TotalMilliseconds);
            _lastFrame = from;
            foreach (var v in All) v.Frame();
            SlowestFrame = Math.Max(SlowestFrame, Stopwatch.GetElapsedTime(from).TotalMilliseconds);
            if (_watch.Elapsed.TotalSeconds > _nextLook)
            {
                _nextLook = _watch.Elapsed.TotalSeconds + 1;
                var (mean, longest, _) = Server.PaceForTest();
                Means.Add(mean);
                Server.HoldForTest(() => { foreach (var v in All) if (!v.Away && Server.LagForTest(v.Name) is >= 0 and var lag)
                {
                    v.Lags.Add(lag);
                    if (lag > 2000 && v.Quality.Delay == 0) Spikes.Add($"{_watch.Elapsed.TotalSeconds - Began:0}. s {v.Name} ({v.Doing}) antwortet seit {lag} ms nicht, die Spiele standen selbst bis zu {_gap:0} ms");
                } });
                _gap = 0;
                var collected = GC.GetTotalPauseDuration();
                double paused = (collected - _collected).TotalMilliseconds;
                _collected = collected;
                if (longest > 100) Spikes.Add($"{_watch.Elapsed.TotalSeconds - Began:0}. s {longest:0} ms, davon räumt .NET bis zu {paused:0} ms den Speicher auf ({string.Join(", ", All.Select(v => v.Away ? "fort" : v.Doing))})");
                SlowestTick = Math.Max(SlowestTick, longest);
            }
            Thread.Sleep(8);
        }

        public void Until(Func<bool> done, string what, double seconds = 30) => Assert.Eventually(done, Frame, what, (int)(seconds * 1000));

        private void Build()
        {
            var blocks = new Dictionary<BlockPos, ushort>();
            for (int x = -Half; x <= Half; x++)
            for (int z = -Half; z <= Half; z++)
            {
                bool lake = x is >= -28 and <= -10 && z is >= 8 and <= 28, gorge = x is > 9 and < 9 + Span && z is >= -22 and <= -10;
                for (int y = -5; y <= 20; y++)
                    blocks[F.Offset(x, y, z)] = y >= 0 ? BlockIds.Air : lake && y > -5 ? BlockIds.Water : gorge && y > -5 ? BlockIds.Air : BlockIds.Stone;
            }
            foreach (var c in Chests) blocks[c] = BlockIds.Chest;
            (blocks[Anvil], blocks[Fire]) = (BlockIds.AnvilSouth, BlockIds.CampfireLit);
            foreach (var at in (BlockPos[])[Drive, Turn]) for (int y = 1; y <= 2; y++) blocks[at.Offset(0, -y, 0)] = BlockIds.Stone;
            (blocks[Drive], blocks[Turn]) = (SpanIds.Drive + 1, SpanIds.Turn + 1);
            foreach (var p in Posts) blocks[p] = SpanIds.Post;
            foreach (var (at, id) in StudioIds.Group(Camera, StudioIds.Make(StudioIds.Kind(StudioPart.PlateCamera), 0, 0, 0))) blocks[at] = id;
            foreach (var b in Beds)
            {
                blocks[b] = Facings.Make(BlockIds.StrawBed, 0);
                if (Sleeping.Partner(b, blocks[b]) is { } head) blocks[head.Pos] = head.Id;
            }
            var anna = All[0].Client;
            Until(() => blocks.Keys.Select(k => k.Chunk).Distinct().All(anna.World.HasChunk), "der Platz ist geladen", 60);
            Server.SetBlocks([.. blocks.Where(b => anna.World.GetBlock(b.Key) != b.Value).Select(b => (b.Key, b.Value))]);
            Until(() => blocks.All(b => anna.World.GetBlock(b.Key) == b.Value || BlockRegistry.IsLiquid(b.Value)), "der Platz steht");

            // Anna spannt Brücke und Seilbahn, wie es der Spieler tut
            Hold(0, S(SpanIds.RopeItem(0), 12));
            Stand(0, 7, -16);
            anna.SpanDo(SpanAct.Tie, pos: Posts[0]);
            Until(() => anna.SpanStart == Posts[0], "angebunden");
            Stand(0, 9 + Span + 2, -16);
            anna.SpanDo(SpanAct.Tie, pos: Posts[3]);
            Until(() => anna.World.Spans.Bridges.Count == 1, "Brücke gespannt");
            Hold(0, S(BlockIds.BirchPlanks, 64));
            anna.SpanDo(SpanAct.FillPlanks, anna.World.Spans.Bridges.First().Id);
            Until(() => anna.World.Spans.Bridges.First().Planks.All(p => p != 0), "alle Bretter");
            Hold(0, S(SpanIds.SteelRope, 16));
            Stand(0, -18, -26);
            anna.SpanDo(SpanAct.Tie, pos: Drive);
            Until(() => anna.SpanStart == Drive, "Seil angebunden");
            Stand(0, -18, -26 + Long);
            anna.SpanDo(SpanAct.Tie, pos: Turn);
            Until(() => anna.World.Spans.Cables.Count == 1, "Seil gespannt");
            Stand(0, -18, -26);
            Hold(0, S(SpanIds.Gondola));
            anna.SpanDo(SpanAct.HangCar, pos: Drive);
            Until(() => anna.World.Spans.Cars.Count == 1, "die Gondel hängt");

            Dog = Server.SpawnPetForTest(EntityKind.Dog, Breeds.HuntDog, At(-3, 6), "Anna");
            Boat = Server.SpawnBoatForTest(BoatKind.RowBoat, At(-19, 12) with { Y = F.Y - 0.12 }, 0);
            Raft = Server.SpawnBoatForTest(BoatKind.Raft, At(-14, 22) with { Y = F.Y - 0.12 }, 0);
            for (int i = 0; i < 4; i++) Server.SpawnChickenForTest(At(-3 + i, 9), 0);
            Server.PutInContainerForTest(Chests[0], 0, S(ItemIds.Flint, 64));
            Server.PutInContainerForTest(Chests[1], 0, S(ItemIds.Stick, 64));
            Server.PutInContainerForTest(Chests[2], 0, S(ItemIds.Rope, 32));
            // Der Händler hat zwei Waren, damit sich nachrechnen lässt, ob etwas verloren ging; das Auktionshaus nimmt keine Gebühr
            Server.SetTraderForTest(Camp.CellX, Camp.CellZ, d =>
            {
                d.Money = 200;
                d.Selling = [new Offer { Item = ItemIds.Flint, Lot = 2, Price = 3, Stock = TraderFlint }];
                d.Buying = [new Offer { Item = BlockIds.Planks, Lot = 2, Price = 1, Stock = TraderWants }];
            });
            Server.AuctionForTest(a => (a.Fee, a.CutPercent) = (0, 0));
            for (int i = 0; i < All.Count; i++) Equip(i);
            Until(() => All.All(v => v.Count(BlockIds.Planks) == 40), "ausgerüstet");
        }

        public BlockPos[] Posts => [F.Offset(9, 0, -17), F.Offset(9, 0, -15), F.Offset(9 + Span, 0, -17), F.Offset(9 + Span, 0, -15)];

        public const int TraderFlint = 6, TraderWants = 500;

        private void Equip(int i)
        {
            string n = All[i].Name;
            Server.ClearInventoryForTest(n);
            ItemStack[] pack = [S(Metals.Tool(Metal.Iron, MetalTool.Sword)), S(BlockIds.Planks, 40), S(ItemIds.Flint, 20), S(ItemIds.Bowl, 2), S(BlockIds.Torch, 8), default, S(ItemIds.RawMeat, 12), S(ItemIds.Berries, 20), S(ItemIds.Paddle), S(TradeIds.Coin, 20)];
            for (int k = 0; k < pack.Length; k++) if (!pack[k].IsEmpty) Server.SetSlotForTest(n, k, pack[k]);
        }

        public void Hold(int who, ItemStack stack)
        {
            Server.SetSlotForTest(All[who].Name, 0, stack);
            All[who].Client.SelectSlot(0);
            Until(() => All[who].Client.Inventory[0] == stack, "in der Hand");
        }

        private void Stand(int who, double x, double z)
        {
            All[who].Plan = All[who].Leap(At(x, z)).GetEnumerator();
            Until(() => Server.PositionForTest(All[who].Name) is { } p && (p - At(x, z)).Length < 0.3, "dort");
        }

        /// <summary>Alle hören auf zu spielen und stehen still; was jemand am Mauszeiger hatte, ist wieder eingesteckt.</summary>
        public void Settle()
        {
            Quiet = true;
            Until(() => All.All(v => v.Plan is null), "alle sind mit ihrem Programm fertig: " + string.Join(", ", All.Where(v => v.Plan is not null).Select(v => $"{v.Name} {v.Doing}")), 120);
            foreach (var v in All) { v.Input = default; v.Client.CloseInventory(); }
        }

        public void Dispose()
        {
            foreach (var v in All) v.Dispose();
            Server.Dispose();
        }
    }

    // ---------------- Die Programme ----------------

    private delegate IEnumerable<bool> Play(Town t, Visitor v, int me);

    private static readonly (string Name, Play Play)[] Plays =
    [
        ("bauen", Build), ("Kiste", Chest), ("Boot", Row), ("Brücke", Bridge), ("Gondel", Ride), ("kämpfen", Fight), ("fallen lassen", Toss), ("Hund", Dog),
        ("essen", Cook), ("wandern", Roam), ("gehen und kommen", Leave), ("Feuerwerk", Firework), ("Kamera", Picture), ("schmieden", Smith), ("sterben", Die), ("handeln", Trade),
    ];

    private static IEnumerator<bool> Program(Town t, Visitor v, int me)
    {
        int next = me;
        while (!t.Quiet)
        {
            if (v.Client.IsDead) { foreach (var _ in Rise(t, v)) yield return true; continue; }
            if (t.Night)
            {
                v.Doing = "schlafen";
                foreach (var _ in Sleep(t, v, me)) yield return true;
                continue;
            }
            var (name, play) = Plays[next % Plays.Length];
            next += 1 + v.Rng.Next(3);
            v.Doing = name;
            foreach (var _ in play(t, v, me))
            {
                if (v.Client.IsDead && name is not ("sterben" or "gehen und kommen")) break;
                yield return true;
            }
            v.Input = default;
            v.Done[name] = v.Done.GetValueOrDefault(name) + 1;
            foreach (var _ in v.Pause(0.2)) yield return true;
        }
        if (v.Client.IsDead) foreach (var _ in Rise(t, v)) yield return true;
        if (v.Client.Aboard is not null) v.Client.BoatAction(BoatAct.Leave);
        foreach (var _ in GetOut(v)) yield return true;
        foreach (var _ in v.Pause(1)) yield return true;
    }

    private static IEnumerable<bool> Rise(Town t, Visitor v)
    {
        foreach (var _ in v.Pause(0.5)) yield return true;
        v.Client.Respawn();
        foreach (var _ in v.Till(() => !v.Client.IsDead, 6, "steht nicht wieder auf")) yield return true;
        foreach (var _ in v.Pause(0.5)) yield return true;
    }

    private static bool Take(Visitor v, ushort id)
    {
        if (v.Slot(s => s.Id == id) is not { } slot) return false;
        v.Client.SelectSlot(slot);
        return true;
    }

    private static IEnumerable<bool> Build(Town t, Visitor v, int me)
    {
        foreach (var _ in v.Go(t.At(-24 + 6 * me, -1 - (me % 2)))) yield return true;
        var placed = new List<BlockPos>();
        for (int i = 0; i < 12; i++)
        {
            if (!Take(v, BlockIds.Planks)) break;
            var at = v.Body.Position.ToBlockPos().Offset(1 + i % 3, i / 3, 0);
            if (v.Client.World.GetBlock(at) != BlockIds.Air) continue;
            v.Client.RequestPlace(at);
            foreach (var _ in v.Till(() => v.Client.World.GetBlock(at) == BlockIds.Planks, 3)) yield return true;
            if (v.Ok) placed.Add(at);
        }
        if (placed.Count == 0) yield break;
        foreach (var _ in v.Pause(0.5)) yield return true;
        placed.Reverse();
        foreach (var at in placed.Take(v.Rng.Next(placed.Count + 1)))
        {
            v.Client.RequestBreak(at);
            foreach (var _ in v.Till(() => v.Client.World.GetBlock(at) == BlockIds.Air, 3, "ein Brett lässt sich nicht abbauen")) yield return true;
        }
        foreach (var _ in v.Go(v.Body.Position + new Vec3d(2.5, 0, 0), 2, false)) yield return true;
    }

    private static IEnumerable<bool> Chest(Town t, Visitor v, int me)
    {
        int which = v.Rng.Next(3);
        foreach (var _ in v.Go(t.At(which * 2 + (me % 3 - 1) * 0.5, 4.6))) yield return true;
        v.Client.SelectSlot(5);
        v.Client.UseBlock(t.Chests[which]);
        foreach (var _ in v.Till(() => v.Client.Container is { Kind: not ContainerKind.None } c && c.Pos == t.Chests[which], 4, "die Kiste geht nicht auf")) yield return true;
        if (!v.Ok) yield break;
        for (int i = 0; i < 14; i++)
        {
            var slots = v.Client.Container is { Kind: not ContainerKind.None } box ? box.Slots : [];
            var full = Enumerable.Range(0, slots.Length).Where(k => !slots[k].IsEmpty).ToArray();
            switch (v.Rng.Next(5))
            {
                case 0 when full.Length > 0: v.Client.ClickSlot(SlotArea.Container, full[v.Rng.Next(full.Length)], SlotButton.Quick); break;
                case 1 when full.Length > 0: // die Hälfte an den Mauszeiger und in ein anderes Feld
                    v.Client.ClickSlot(SlotArea.Container, full[v.Rng.Next(full.Length)], SlotButton.Half);
                    foreach (var _ in v.Pause(0.05)) yield return true;
                    v.Client.ClickSlot(SlotArea.Container, v.Rng.Next(slots.Length), SlotButton.Take);
                    break;
                case 2: v.Client.ClickSlot(SlotArea.Inventory, v.Rng.Next(Inventory.HotbarSize), SlotButton.Quick); break;
                case 3: v.Client.ClickSlot(SlotArea.Container, v.Rng.Next(Math.Max(1, slots.Length)), SlotButton.WheelOut); break;
                case 4: v.Client.Sort(SlotArea.Container); break;
            }
            foreach (var _ in v.Pause(0.04 + v.Rng.NextDouble() * 0.15)) yield return true;
        }
        v.Client.CloseInventory();
        foreach (var _ in v.Till(() => v.Client.Cursor.IsEmpty, 4, "am Mauszeiger bleibt etwas")) yield return true;
    }

    private static IEnumerable<bool> Row(Town t, Visitor v, int me)
    {
        int id = v.Rng.Next(3) == 0 ? t.Raft : t.Boat;
        foreach (var _ in v.Go(t.At(-9, 14))) yield return true;
        if (!v.Client.Boats.TryGetValue(id, out var boat)) { foreach (var _ in v.Till(() => v.Client.Boats.ContainsKey(id), 5, "das Boot ist nicht zu sehen")) yield return true; yield break; }
        foreach (var _ in v.Leap(boat.Position + new Vec3d(0, 0.4, 0))) yield return true;
        Take(v, ItemIds.Paddle);
        v.Client.UseEntity(id);
        foreach (var _ in v.Till(() => v.Client.Aboard is not null, 3)) yield return true;
        if (!v.Ok) { foreach (var _ in v.Leap(t.At(-8, 14))) yield return true; yield break; }
        for (int i = 0; i < 5 && v.Client.Aboard is { } on; i++)
        {
            v.Helm = new HelmWish(1, v.Rng.NextDouble() * 2 - 1);
            foreach (var _ in v.Pause(1)) yield return true;
            if (on.Seat == 0 && v.Rng.Next(6) == 0) v.Client.BoatAction(BoatAct.NextSeat);
        }
        v.Helm = default;
        v.Client.BoatAction(BoatAct.Leave);
        foreach (var _ in v.Till(() => v.Client.Aboard is null, 4, "kommt nicht aus dem Boot")) yield return true;
        foreach (var _ in v.Leap(t.At(-8, 14))) yield return true;
    }

    private static IEnumerable<bool> Bridge(Town t, Visitor v, int me)
    {
        bool east = v.Body.Position.X < t.F.X + 15;
        foreach (var _ in v.Go(t.At(east ? 6 : 25, -16))) yield return true;
        foreach (var _ in v.Go(t.At(east ? 25 : 6, -16), 15, false)) yield return true;
        double x = v.Body.Position.X - t.F.X;
        if (v.Body.Position.Y < t.F.Y - 2.5) { v.Bad($"durch die Brücke gefallen bei x = {x:0.0}"); foreach (var _ in v.Leap(t.At(6, -12))) yield return true; }
    }

    private static IEnumerable<bool> Ride(Town t, Visitor v, int me)
    {
        foreach (var _ in v.Go(t.At(-17, -26 + Town.Long / 2.0))) yield return true;
        var car = v.Client.World.Spans.Cars.FirstOrDefault();
        if (car is null) { v.Bad("die Gondel ist fort"); yield break; }
        v.Client.SpanDo(SpanAct.SendCar, pos: v.Rng.Next(2) == 0 ? t.Drive : t.Turn);
        foreach (var _ in v.Till(() => v.Client.World.Spans.Cars.FirstOrDefault() is { } c && v.Client.World.Spans.LineFrom(c.Home) is { } line && c.Docked(line) is not null, 30)) yield return true;
        if (!v.Ok || v.Client.World.Spans.Cars.FirstOrDefault() is not { } now || v.Client.World.Spans.LineFrom(now.Home) is not { } way) yield break;
        var stop = now.Floor(way) with { Y = t.F.Y };
        foreach (var _ in v.Go(stop + new Vec3d(1.2, 0, 0), 6)) yield return true;
        v.Client.SelectSlot(5);
        v.Client.SpanDo(SpanAct.Board, now.Id);
        foreach (var _ in v.Till(() => v.Client.CarSeatOf(v.Client.PlayerId) is not null, 3)) yield return true;
        if (!v.Ok) yield break; // voll oder schon unterwegs
        foreach (var _ in v.Pause(1)) yield return true;
        v.Client.SpanDo(SpanAct.SendCar, now.Id);
        foreach (var _ in v.Pause(4 + v.Rng.NextDouble() * 8)) yield return true;
        foreach (var _ in GetOut(v)) yield return true;
    }

    /// <summary>Über dem Abgrund lässt die Gondel niemanden hinaus; er fragt an jeder Station wieder.</summary>
    private static IEnumerable<bool> GetOut(Visitor v)
    {
        for (int i = 0; i < 60 && v.Client.CarSeatOf(v.Client.PlayerId) is not null; i++)
        {
            v.Client.SpanDo(SpanAct.Leave);
            foreach (var _ in v.Pause(0.5)) yield return true;
        }
        if (v.Client.CarSeatOf(v.Client.PlayerId) is not null) v.Bad("kommt nicht aus der Gondel: " + string.Join(" / ", v.Said.TakeLast(2)));
    }

    private static IEnumerable<bool> Fight(Town t, Visitor v, int me)
    {
        foreach (var _ in v.Go(t.At(-4 + v.Rng.NextDouble() * 4, 8 + v.Rng.NextDouble() * 3))) yield return true;
        if (!Take(v, Metals.Tool(Metal.Iron, MetalTool.Sword))) yield break;
        for (int i = 0; i < 8; i++)
        {
            var near = v.Client.Entities.Values.Where(e => Creatures.TryGet(e.Kind) is not null && e.Kind != EntityKind.Dog && (e.Position - v.Body.Position).Length < 2.5).ToList();
            if (near.Count > 0) v.Client.Attack(near[v.Rng.Next(near.Count)].Id);
            foreach (var o in t.All)
                if (o != v && !o.Away && !o.Client.IsDead && (o.Body.Position - v.Body.Position).Length < 2.5) { v.Client.Attack(-o.Client.PlayerId); break; }
            foreach (var _ in v.Pause(0.5)) yield return true;
        }
    }

    private static IEnumerable<bool> Toss(Town t, Visitor v, int me)
    {
        foreach (var _ in v.Go(t.At(2 + v.Rng.NextDouble() * 4, 9 + v.Rng.NextDouble() * 4))) yield return true;
        for (int i = 0; i < 4; i++)
        {
            if (!Take(v, ItemIds.Flint)) break;
            v.Client.Drop(i == 3);
            foreach (var _ in v.Pause(0.25)) yield return true;
        }
        foreach (var _ in v.Go(v.Body.Position + new Vec3d(v.Rng.NextDouble() * 6 - 3, 0, v.Rng.NextDouble() * 6 - 3), 3, false)) yield return true;
        foreach (var _ in v.Pause(2)) yield return true;
    }

    private static IEnumerable<bool> Dog(Town t, Visitor v, int me)
    {
        if (!v.Client.Entities.TryGetValue(t.Dog, out var dog)) yield break;
        foreach (var _ in v.Go(dog.Position + new Vec3d(1, 0, 0), 8, false)) yield return true;
        if (v.Rng.Next(2) == 0) Take(v, ItemIds.RawMeat);
        else v.Client.SelectSlot(5);
        v.Client.UseEntity(t.Dog);
        foreach (var _ in v.Pause(0.5)) yield return true;
        v.Client.SelectSlot(5);
        v.Client.UseEntity(t.Dog, true);
        if (me == 0) v.Client.SendContent(new PetNameMsg(t.Dog, "Bello" + v.Rng.Next(10)));
        foreach (var _ in v.Pause(0.5)) yield return true;
    }

    private static IEnumerable<bool> Cook(Town t, Visitor v, int me)
    {
        foreach (var _ in v.Go(t.At(10 + (me % 3 - 1) * 0.7, 4.8))) yield return true;
        if (!Take(v, ItemIds.Bowl)) yield break;
        v.Client.UseBlock(t.Fire);
        foreach (var _ in v.Pause(0.6)) yield return true;
        v.Client.CloseInventory();
        if (v.Slot(s => Cooking.IsBowlMeal(s.Id)) is not { } meal) yield break;
        v.Client.SelectSlot(meal);
        v.Client.Eat();
        foreach (var _ in v.Pause(0.5)) yield return true;
    }

    private static IEnumerable<bool> Roam(Town t, Visitor v, int me)
    {
        double a = v.Rng.NextDouble() * Math.PI * 2, far = 45 + v.Rng.NextDouble() * 40;
        foreach (var _ in v.Go(t.At(Math.Cos(a) * far, Math.Sin(a) * far), 14, false)) yield return true;
        foreach (var _ in v.Leap(t.At(v.Rng.Next(-6, 6), v.Rng.Next(-3, 2)))) yield return true;
    }

    private static IEnumerable<bool> Leave(Town t, Visitor v, int me) => me == 0 ? v.Pause(1) : v.LeaveAndReturn(0.5 + v.Rng.NextDouble() * 2);

    private static IEnumerable<bool> Firework(Town t, Visitor v, int me)
    {
        foreach (var _ in v.Go(t.At(20 + me, 14))) yield return true;
        var at = v.Body.Position.ToBlockPos().Offset(0, 0, 2);
        if (v.Client.World.GetBlock(at) != BlockIds.Air) yield break;
        t.Server.SetBlocks((at, LeisureIds.RocketOf(BurstShape.Willow, 2)));
        foreach (var _ in v.Till(() => v.Client.World.GetBlock(at) != BlockIds.Air, 4, "die Rakete steht nicht")) yield return true;
        t.Server.LightFireworkForTest(at, 0.3);
        foreach (var _ in v.Till(() => v.Client.World.GetBlock(at) == BlockIds.Air, 15, "die Rakete steigt nicht")) yield return true;
    }

    private static byte[] Scene(int seed)
    {
        var rng = new Random(seed);
        var rgb = new byte[PictureCodec.Wide * PictureCodec.High * 3];
        int r = rng.Next(200), g = rng.Next(200), b = rng.Next(200);
        for (int i = 0; i < rgb.Length; i += 3) (rgb[i], rgb[i + 1], rgb[i + 2]) = ((byte)(r + i / 3 % 50), (byte)(g + i / 900 % 50), (byte)b);
        return rgb;
    }

    private static IEnumerable<bool> Picture(Town t, Visitor v, int me)
    {
        foreach (var _ in v.Go(t.At(14 + (me % 3 - 1), 9.8))) yield return true;
        t.Server.SetStudioForTest(t.Camera, StudioWorks.Work, S(StudioIds.Plate));
        v.Client.SelectSlot(5);
        foreach (var _ in v.Pause(1.2)) yield return true;
        v.Client.Pictures.Expose(PictureUse.Plate, t.Camera, Scene(v.Rng.Next()));
        foreach (var _ in v.Till(() => !v.Client.Pictures.Busy, 10, "die Aufnahme wird nicht fertig")) yield return true;
    }

    private static IEnumerable<bool> Smith(Town t, Visitor v, int me)
    {
        foreach (var _ in v.Go(t.At(7 + (me % 3 - 1) * 0.8, 4.7))) yield return true;
        ushort cu = Metals.Ingot(Metal.Copper);
        if (v.Client.PieceOn(t.Anvil) is null)
        {
            // der Barren kommt heiß aus der Esse; wer zuerst da ist, legt auf
            t.Server.PutInContainerForTest(t.Anvil, ContainerRules.AnvilInputSlot, Heat.With(S(cu), 1050));
            foreach (var _ in v.Till(() => v.Client.Anvils.ContainsKey(t.Anvil), 4)) yield return true;
            v.Client.SmithAction(SmithActionKind.Select, t.Anvil, recipe: Forging.For(cu).First().Id);
        }
        for (int i = 0; i < 12; i++)
        {
            v.Client.SmithAction(SmithActionKind.Hammer, t.Anvil, v.Rng.Next(16), v.Rng.Next(16), SmithMode.Hit, layer: v.Rng.Next(3));
            foreach (var _ in v.Pause(0.15)) yield return true;
        }
        v.Client.SmithAction(SmithActionKind.Close, t.Anvil);
    }

    private static IEnumerable<bool> Die(Town t, Visitor v, int me)
    {
        foreach (var _ in v.Go(t.At(v.Rng.Next(-6, 6), v.Rng.Next(8, 12)))) yield return true;
        t.Server.HurtPlayerForTest(v.Name, 1000);
        foreach (var _ in v.Till(() => v.Client.IsDead, 4, "stirbt nicht")) yield return true;
        foreach (var _ in Rise(t, v)) yield return true;
        // und holt seine Sachen
        foreach (var _ in v.Go(t.At(v.Rng.Next(-6, 6), v.Rng.Next(8, 12)), 8, false)) yield return true;
    }

    private static IEnumerable<bool> Trade(Town t, Visitor v, int me)
    {
        var camp = t.Camp;
        var front = camp.World(me % 3 - 1, camp.Floor, 3 + me / 3);
        int moved = v.Teleports, died = v.Deaths;
        foreach (var _ in v.Leap(new Vec3d(front.X + 0.5, front.Y + 1, front.Z + 0.5))) yield return true;
        foreach (var _ in v.Till(() => v.Client.World.GetBlock(camp.Counter) == TradeIds.Counter, 30, "am Händlerlager lädt das Land nicht")) yield return true;
        if (v.Ok)
        {
            v.Client.SelectSlot(5);
            var seen = v.Client.Auctions;
            v.Client.UseBlock(camp.Counter);
            // mit dem Fenster kommt das Auktionshaus; „Open“ selbst kann ein Handel der anderen im selben Bild schon wieder überschrieben haben
            foreach (var _ in v.Till(() => v.Client.TradeView is not null && !ReferenceEquals(v.Client.Auctions, seen), 5)) yield return true;
            if (!v.Ok) v.Bad($"der Händler macht nicht auf: {(camp.Counter.Center - v.Body.Position).Length:0.0} Blöcke vom Tresen ({v.Body.Position - new Vec3d(front.X + 0.5, front.Y + 1, front.Z + 0.5)} vom Ziel, {v.Teleports - moved}-mal versetzt, {v.Deaths - died}-mal gestorben), in der Hand {v.Client.Inventory[5].Id}, tot {v.Client.IsDead}, Steuer {v.Client.Aboard}, Gondel {v.Client.CarSeatOf(v.Client.PlayerId)}, sieht {v.Client.TradeView is not null} {v.Client.Auctions is not null}; {string.Join(" / ", v.Said.TakeLast(3))}");
        }
        for (int i = 0; i < 8 && v.Ok && v.Client.TradeView is { } view && v.Client.Auctions is { } house; i++)
        {
            void Ask(AuctionAction what, int id = 0, int slot = 0, int price = 0) => v.Client.SendContent(new AuctionActionMsg(camp.CellX, camp.CellZ, what, id, slot, price));
            var others = house.Entries.Where(e => !e.Mine && e.State == AuctionState.Open).ToList();
            var mine = house.Entries.Where(e => e.Mine).ToList();
            switch (v.Rng.Next(6))
            {
                case 0: v.Client.SendContent(new TradeDealMsg(camp.CellX, camp.CellZ, view.Revision, [new(0, 1)], [])); break; // um den letzten Vorrat streiten sich mehrere
                case 1: v.Client.SendContent(new TradeDealMsg(camp.CellX, camp.CellZ, view.Revision, [], [new(0, 1 + v.Rng.Next(2))])); break;
                case 2 when v.Slot(s => s.Id == ItemIds.Flint) is { } slot: Ask(AuctionAction.Place, slot: slot, price: 1 + v.Rng.Next(4)); break;
                case 3 when others.Count > 0: Ask(AuctionAction.Buy, others[0].Id); Ask(AuctionAction.Buy, others[0].Id); break; // alle dasselbe, und doppelt geklickt
                case 4 when mine.Count > 0: Ask(AuctionAction.Cancel, mine[0].Id); Ask(AuctionAction.Collect, mine[0].Id); break;
                case 5 when mine.Any(e => e.State != AuctionState.Open): Ask(AuctionAction.Collect, mine.First(e => e.State != AuctionState.Open).Id); break;
            }
            foreach (var _ in v.Pause(0.1 + v.Rng.NextDouble() * 0.5)) yield return true;
        }
        v.Client.CloseInventory();
        foreach (var _ in v.Leap(t.At(v.Rng.Next(-6, 6), v.Rng.Next(-3, 2)))) yield return true;
    }

    private static IEnumerable<bool> Sleep(Town t, Visitor v, int me)
    {
        foreach (var _ in v.Go(t.At(-8 + 2 * me, -3.5))) yield return true;
        t.Server.SetTirednessForTest(v.Name, 12);
        v.Client.SelectSlot(5);
        v.Client.UseBlock(t.Beds[me]);
        foreach (var _ in v.Till(() => v.Client.Sleeping is not null || !t.Night, 5, "schläft nicht ein: " + string.Join(" / ", v.Said.TakeLast(2)))) yield return true;
        foreach (var _ in v.Till(() => !t.Night, 60)) yield return true;
        if (v.Client.Sleeping is null) yield break;
        v.Client.WakeUp();
        foreach (var _ in v.Till(() => v.Client.Sleeping is null, 5, "wacht nicht auf")) yield return true;
    }

    // ---------------- Der Lauf ----------------

    private static double Seconds => double.TryParse(Environment.GetEnvironmentVariable("CROWD_SECONDS"), out double s) ? s : 45;
    private static int Seed => int.TryParse(Environment.GetEnvironmentVariable("CROWD_SEED"), out int s) ? s : 1;

    private static void Compare(Town t, string when)
    {
        List<string> wrong = [];
        var watch = Stopwatch.StartNew();
        do
        {
            for (int i = 0; i < 40; i++) t.Frame();
            wrong = Same.Differences(t.Server, t.All);
        } while (wrong.Count > 0 && watch.Elapsed.TotalSeconds < 20);
        t.Trouble.AddRange(wrong.Take(40).Select(w => $"{when}: {w}"));
    }

    /// <summary>Was es geben muss, egal wer es gerade hat: im Gepäck, am Boden, in Kisten oder verbaut.</summary>
    private static (long Planks, long Flint, long Stick, long Rope, long Sword, long Coin) Owned(Town t)
    {
        long planks = 0, flint = 0, stick = 0, rope = 0, sword = 0, coin = 0;
        t.Server.HoldForTest(() =>
        {
            var all = t.Server.StacksForTest().Concat(t.Chests.SelectMany(c => t.Server.ContainerSlotsForTest(c) ?? [])).ToList();
            long Of(ushort id) => all.Where(s => s.Id == id).Sum(s => (long)s.Count);
            coin = Of(TradeIds.Coin);
            (planks, flint, stick, rope, sword) = (Of(BlockIds.Planks), Of(ItemIds.Flint), Of(ItemIds.Stick), Of(ItemIds.Rope), Of(Metals.Tool(Metal.Iron, MetalTool.Sword)));
            for (int x = -Town.Half; x <= Town.Half; x++)
            for (int z = -Town.Half; z <= Town.Half; z++)
            for (int y = 0; y < 8; y++) if (t.Server.BlockForTest(t.F.Offset(x, y, z)) == BlockIds.Planks) planks++;
        });
        // auch beim Händler und im Auktionshaus geht nichts verloren
        var trader = t.Server.TraderForTest(t.Camp.CellX, t.Camp.CellZ)!;
        flint += trader.Selling[0].Stock * 2;
        planks += (Town.TraderWants - trader.Buying[0].Stock) * 2;
        coin += trader.Money;
        t.Server.AuctionForTest(h =>
        {
            foreach (var a in h.Auctions) if (a.State == AuctionState.Sold) coin += a.Price - a.Cut; else flint += a.Count;
        });
        return (planks, flint, stick, rope, sword, coin);
    }

    private static void Play8(LineQuality?[] lines, string title)
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            SortedDictionary<int, long> census;
            BlockPos feet;
            (long, long, long, long, long, long) owned;
            var report = new List<string>();
            List<string> trouble;
            using (var t = new Town(dir, lines, Seed))
            {
                feet = t.F;
                owned = Owned(t);
                var (_, _, ticks) = t.Server.PaceForTest();
                t.Begin();
                t.Means.Clear();
                t.Spikes.Clear();
                var before = t.All.Select(v => t.Server.SentForTest(v.Name).Bytes).ToArray();
                var watch = Stopwatch.StartNew();
                double night = Seconds * 0.45, nextMeal = 0, bytes = 0;
                for (int i = 0; i < t.All.Count; i++) t.All[i].Plan = Program(t, t.All[i], i);
                bool slept = false;
                double raced = 0;
                while (watch.Elapsed.TotalSeconds < Seconds || t.Night)
                {
                    t.Frame();
                    double now = watch.Elapsed.TotalSeconds;
                    if (now > nextMeal)
                    {
                        nextMeal = now + 15;
                        if (t.Server.ContainerSlotsForTest(t.Fire) is { } pot && pot[ContainerRules.OutputSlot].IsEmpty && pot[ContainerRules.InputSlot].IsEmpty)
                        {
                            t.Server.PutInContainerForTest(t.Fire, ContainerRules.FuelSlot, S(ItemIds.Coal, 8));
                            t.Server.PutInContainerForTest(t.Fire, ContainerRules.InputSlot, S(ItemIds.CookingPot));
                            for (int k = 0; k < 3; k++) t.Server.PutInContainerForTest(t.Fire, Casting.ContentFirst + k, S(k == 2 ? ItemIds.Berries : ItemIds.Wheat, 4));
                            t.Server.LightForTest(t.Fire);
                        }
                    }
                    t.Server.KeepPredatorsAwayForTest = t.Night; // neben einem Monster schläft niemand ein
                    if (!slept && now > night) { (slept, t.Night) = (true, true); t.Server.SetTimeOfDayForTest(23); }
                    if (t.Night && t.All.All(v => v.Client.Sleeping is not null)) raced = Math.Max(raced, t.All[0].Client.TimeRate);
                    if (t.Night && (now > night + 90 || now > night + 10 && t.All[0].Client.Calendar.HourOfDay is > 6 and < 12)) { t.Night = false; t.Server.SetTimeOfDayForTest(10); }
                }
                if (raced < 2) t.Trouble.Add("nie schliefen alle zugleich, die Nacht lief nicht schneller: " + string.Join(", ", t.All.Select(v => $"{v.Name} {v.Doing}")));
                double lasted = watch.Elapsed.TotalSeconds;
                var (_, _, after) = t.Server.PaceForTest();
                report.Add($"{title}, {lasted:0} s, Startzahl {Seed}: Takt im Mittel {t.Means.Average():0.0} ms, längster {t.SlowestTick:0} ms, {(after - ticks) / lasted:0.0} Takte je Sekunde; alle {t.All.Count} Spiele brauchten höchstens {t.SlowestFrame:0} ms für ein Bild; Zeitraffer {raced:0}");
                report.AddRange(t.Spikes.Take(12).Select(s => "  langer Takt: " + s));
                for (int i = 0; i < t.All.Count; i++)
                {
                    var v = t.All[i];
                    double down = v.Line is { } l ? l.Down / 1024.0 / lasted : (t.Server.SentForTest(v.Name).Bytes - (v.Joins == 0 ? before[i] : 0)) / 1024.0 / lasted;
                    bytes += down;
                    report.Add($"  {v.Name} ({v.Quality.Name}): {down:0.0} KB/s herunter{(v.Line is { } u ? $", {u.Up / 1024.0 / lasted:0.0} KB/s hinauf" : v.Joins > 0 ? " seit dem letzten Beitritt" : "")}, {v.Deaths}-mal tot, {v.Joins}-mal wiedergekommen, {v.Jumps} Sätze, Ping {v.Lag}; {string.Join(", ", v.Done.Select(d => $"{d.Key} {d.Value}"))}");
                }
                t.Settle();
                Compare(t, "nach dem Spielen");
                var now2 = Owned(t);
                if (now2 != owned) t.Trouble.Add($"Bretter, Feuersteine, Stöcke, Seile, Schwerter, Münzen: vorher {owned}, nachher {now2}");
                foreach (var v in t.All) { t.Trouble.AddRange(v.Trouble); if (v.Lost is not null) t.Trouble.Add($"{v.Name} flog hinaus: {v.Lost}"); }
                lock (t.Log) t.Trouble.AddRange(t.Log.Where(l => l.Contains("Fehler")).Distinct().Take(5));
                t.Server.SaveForTest();
                t.Server.BackupNow();
                census = Same.Census(dir);
                trouble = t.Trouble;
            }
            using (var t = new Town(dir, [.. lines.Select(_ => (LineQuality?)null)], Seed, build: false, at: feet))
            {
                t.Until(() => t.All.All(v => v.Client.World.HasChunk(feet.Chunk)), "wieder da");
                Compare(t, "nach dem Neustart");
                if (Owned(t) != owned) t.Trouble.Add($"nach dem Neustart: vorher {owned}, nachher {Owned(t)}");
                t.Server.SaveForTest();
                t.Server.BackupNow();
                var again = Same.Census(dir);
                foreach (int id in census.Keys.Union(again.Keys))
                    if (census.GetValueOrDefault(id) != again.GetValueOrDefault(id)) report.Add($"  Neustart: {(ItemRegistry.Known((ushort)id) ? ItemRegistry.Get((ushort)id).Name : id)}: {census.GetValueOrDefault(id)} → {again.GetValueOrDefault(id)}");
                if (t.Server.SpansForTest(s => (s.Bridges.Count, s.Cables.Count, s.Cars.Count)) != (1, 1, 1)) t.Trouble.Add("nach dem Neustart fehlt Brücke, Seil oder Gondel");
                if (t.Server.BoatsForTest().Length != 2) t.Trouble.Add($"nach dem Neustart {t.Server.BoatsForTest().Length} statt 2 Boote");
                trouble.AddRange(t.Trouble);
            }
            foreach (string line in report) Console.WriteLine(line);
            Assert.True(trouble.Count == 0, $"{trouble.Count} Fehler:{Environment.NewLine}  " + string.Join(Environment.NewLine + "  ", trouble.Take(80)));
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void EightPlayTogether() => Play8(new LineQuality?[8], "Acht im Heimnetz");

    [Test]
    public static void EightPlayOnBadLines() => Play8(
        [null, LineQuality.Far, LineQuality.Radio, LineQuality.Narrow, LineQuality.Far, LineQuality.Radio, null, LineQuality.Narrow], "Acht, sechs davon auf schlechten Leitungen");
}
