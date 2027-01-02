using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Eisbrecher: unter Dampf durchs Eis, Schollen in der Rinne, Zufrieren und Tauen; Spiel und Server sind sich dabei immer einig.</summary>
public static class BoatIceTests
{
    private const int Sea = WorldConstants.SeaLevel, S = WorldConstants.ChunkSize;
    private const double Dt = 1 / 60.0;

    /// <summary>Beim Rudern in der Rinne fiel es auf: Endet der Zug genau auf dem letzten Bruchteil vor 1, darf die Haltung der Riemen nicht zerfallen.</summary>
    [Test]
    public static void EveryBeatOfTheOarsIsANumber()
    {
        foreach (float stroke in (float[])[0, 0.49999997f, 0.5f, 0.50000006f, 0.99999994f, (float)0.9999999999])
        {
            var (dip, lift) = BoatMotion.Beat(stroke);
            Assert.True(dip is >= 0 and <= 1 && lift is >= 0 and <= 1, $"bei {stroke:R}: {dip}, {lift}");
        }
    }

    // ---------------- Der Rumpf allein ----------------

    /// <summary>Wasser bis y = 10, ab z = <paramref name="edge"/> nach Norden Eis; darauf und darunter steht, was <paramref name="also"/> sagt.</summary>
    private sealed class Sheet(int edge = -12, Func<int, int, int, ushort?>? also = null) : IBlockAccess
    {
        /// <summary>Was der Server inzwischen gebrochen hat.</summary>
        public readonly HashSet<BlockPos> Broken = [];

        public ushort GetBlock(int x, int y, int z) => Broken.Contains(new BlockPos(x, y, z)) ? IceFloes.Make(snowy: false)
            : also?.Invoke(x, y, z) ?? (y <= 5 ? BlockIds.Stone : y > 10 ? BlockIds.Air : y == 10 && z <= edge ? BlockIds.Ice : BlockIds.Water);

        public bool IsLoaded(int x, int y, int z) => true;
    }

    private static BoatBody Launch(BoatKind kind, double z = 0.5, double yaw = 0)
    {
        var def = Boats.Get(kind);
        return new BoatBody(def) { Position = new Vec3d(0.5, 10.88 - def.Draft, z), Yaw = yaw };
    }

    private static void Run(BoatBody b, IBlockAccess w, double seconds, BoatInput input, Action? each = null)
    {
        for (int i = 0; i < seconds / Dt; i++) { b.Step(w, input, Dt); each?.Invoke(); }
    }

    [Test]
    public static void OnlySteamBreaksIce()
    {
        var w = new Sheet();
        var steamer = Launch(BoatKind.Steamer);
        Run(steamer, w, 14, new BoatInput(1, 0));
        double from = steamer.Position.Z, low = 0;
        Run(steamer, w, 10, new BoatInput(1, 0), () => low = System.Math.Max(low, System.Math.Abs(steamer.Position.Y - (10.88 - steamer.Def.Draft))));
        double speed = (from - steamer.Position.Z) / 10;
        Assert.True(System.Math.Abs(speed - IceFloes.BreakingPace) < 0.4, $"durchs Eis etwa {IceFloes.BreakingPace} Blöcke je Sekunde ({speed:0.00})");
        Assert.True(low < 0.05, $"das Eis unter ihm trägt ihn wie Wasser, auch wenn die Welt nie antwortet ({low:0.00})");

        foreach (var def in Boats.All)
        {
            var b = Launch(def.Kind);
            Run(b, w, 12, new BoatInput(1, 0, def.BreaksIce ? 0.45 : 1));
            Assert.True(b.Position.Z - def.HalfLength > -11.05, $"{def.Name}{(def.BreaksIce ? " mit wenig Dampf" : "")}: am Eis ist Schluss (z = {b.Position.Z:0.0})");
        }
    }

    [Test]
    public static void FromAStandstillItIsAStruggle()
    {
        var w = new Sheet(edge: 0);
        var open = Launch(BoatKind.Steamer);
        var hull = Launch(BoatKind.Steamer);
        Run(hull, w, 3, new BoatInput(1, 0));
        Run(open, new Sheet(edge: -999), 3, new BoatInput(1, 0));
        double inIce = 0.5 - hull.Position.Z, free = 0.5 - open.Position.Z;
        Assert.True(inIce > 0.8 && inIce < free * 0.7, $"in drei Sekunden {inIce:0.0} Blöcke statt {free:0.0}");
        // mit halbem Dampf kriecht er, rückwärts kommt er im ungebrochenen Eis kaum voran
        var weak = Launch(BoatKind.Steamer);
        Run(weak, w, 20, new BoatInput(1, 0, 0.55));
        Assert.True(0.5 - weak.Position.Z is > 2 and < 22, $"mit halbem Dampf {0.5 - weak.Position.Z:0.0} Blöcke in zwanzig Sekunden");
        var back = Launch(BoatKind.Steamer, yaw: System.Math.PI);
        Run(back, w, 10, new BoatInput(-1, 0));
        Assert.True(0.5 - back.Position.Z < 8, $"rückwärts kaum ({0.5 - back.Position.Z:0.0})");
    }

    /// <summary>Wann die Schollen vom Server kommen, darf man beim Fahren nicht merken: sofort, nach einer halben Sekunde, nie.</summary>
    [Test]
    public static void TheAnswerOfTheServerDoesNotMatter()
    {
        var ends = new List<(Vec3d At, double Yaw)>();
        foreach (double delay in new[] { 0, 0.15, 0.5, 1e9 })
        {
            var w = new Sheet();
            var hull = Launch(BoatKind.Steamer);
            var waiting = new Queue<(double At, BlockPos Pos)>();
            double now = 0;
            foreach (var input in new[] { new BoatInput(1, 0), new BoatInput(1, 0.6), new BoatInput(1, -0.4) })
                Run(hull, w, 7, input, () =>
                {
                    now += Dt;
                    foreach (var pos in hull.Cells(hull.Position, hull.Yaw, 10, 1, 0.7, 0.35))
                        if (IceFloes.Breaks(w, pos.X, pos.Y, pos.Z)) waiting.Enqueue((now + delay, pos));
                    while (waiting.Count > 0 && waiting.Peek().At <= now) w.Broken.Add(waiting.Dequeue().Pos);
                });
            ends.Add((hull.Position, hull.Yaw));
        }
        foreach (var (at, yaw) in ends)
            Assert.True((at - ends[0].At).Length < 0.35 && System.Math.Abs(yaw - ends[0].Yaw) < 0.05, $"überall derselbe Weg ({(at - ends[0].At).Length:0.00} Blöcke, {yaw - ends[0].Yaw:0.00})");
        Assert.True(ends[0].At.Z < -25, "und weit im Eis");
    }

    [Test]
    public static void WhatStandsOnTheIceStopsTheBow()
    {
        void Stops(string what, Func<int, int, int, ushort?> also, bool stops = true)
        {
            var b = Launch(BoatKind.Steamer);
            Run(b, new Sheet(also: also), 20, new BoatInput(1, 0));
            Assert.Equal(stops, b.Position.Z > -20, $"{what} (z = {b.Position.Z:0.0})");
        }
        Stops("eine Reihe Fackeln hält ihn auf", (_, y, z) => y == 11 && z == -18 ? BlockIds.Torch : null);
        Stops("eine Mauer hält ihn auf", (_, y, z) => y == 11 && z == -18 ? BlockIds.Planks : null);
        Stops("Eis auf Grund hält ihn auf", (_, y, z) => y < 10 && z <= -18 ? BlockIds.Stone : null);
        Stops("Schnee hält ihn nicht auf", (_, y, z) => y == 11 && z <= -14 ? BlockIds.SnowLayer : null, stops: false);
        Stops("Schilf hält ihn nicht auf", (_, y, z) => y == 11 && z <= -14 ? BlockIds.ReedInWater : null, stops: false);
    }

    [Test]
    public static void SteamLostInTheIceDoesNotTrapTheHull()
    {
        var w = new Sheet(edge: -4);
        var hull = Launch(BoatKind.Steamer);
        Run(hull, w, 8, new BoatInput(1, 0));
        Run(hull, w, 5, new BoatInput(1, 0, 0.2)); // das Feuer ist aus, das Eis steht noch ungebrochen in der Welt
        var at = hull.Position;
        Assert.True(!hull.Collides(w, at, hull.Yaw), "er steckt nicht im Eis fest");
        Run(hull, w, 6, new BoatInput(1, 0, 0.45));
        Assert.True((hull.Position - at).Length < 1.2, "weiter geht es ohne Dampf nicht");
        Run(hull, w, 12, new BoatInput(-1, 0, 0.45));
        Assert.True(hull.Position.Z > at.Z + 2, $"zurück durch die eigene Rinne schon ({hull.Position.Z - at.Z:0.0})");
    }

    [Test]
    public static void FloesAreWaterAndSlowSmallBoatsALittle()
    {
        foreach (ushort id in new[] { IceFloes.Make(false), IceFloes.Make(true), IceFloes.Make(false, true), IceFloes.Make(true, true) })
        {
            Assert.True(BlockRegistry.IsLiquid(id) && BlockRegistry.FlowLevel(id) == 0 && !BlockRegistry.IsFlowingWater(id), "stehendes Wasser");
            Assert.Equal(BlockRegistry.LiquidHeight(BlockIds.Water), BlockRegistry.LiquidHeight(id), "gleich hoch");
            Assert.True(!BlockRegistry.IsSolid(id) && !VoxelRaycast.IsSelectable(id) && BlockRegistry.Get(id).Replaceable, "nichts zum Anstoßen oder Abbauen");
            Assert.Equal(BlockRegistry.Get(BlockIds.Water).LightOpacity, BlockRegistry.Get(id).LightOpacity, "so hell wie Wasser");
            Assert.True(!ItemCatalog.Listed.Any(d => d.Id == id), "kein Gegenstand");
        }
        double Reach(BoatKind kind, bool floes)
        {
            var b = Launch(kind);
            Run(b, new Sheet(-9999, (_, y, _) => floes && y == 10 ? IceFloes.Make(false) : null), 12, new BoatInput(1, 0));
            return 0.5 - b.Position.Z;
        }
        foreach (var def in Boats.All)
        {
            double share = Reach(def.Kind, true) / Reach(def.Kind, false);
            Assert.True(def.BreaksIce ? share > 0.99 : share > 0.65 && share < (def.HalfLength < 2 ? 0.88 : 0.99), $"{def.Name}: {share:0.00} vom Weg in offenem Wasser");
        }
    }

    [Test]
    public static void FloesFreezeTogetherAndThenToIce()
    {
        ushort fresh = IceFloes.Make(true);
        Assert.Equal(fresh, IceFloes.After(fresh, 0, BlockIds.Ice), "am selben Tag bleibt alles");
        ushort knit = IceFloes.After(fresh, 1, BlockIds.Ice);
        Assert.True(IceFloes.IsKnit(knit) && IceFloes.IsSnowy(knit), "nach der ersten Nacht zusammengefroren");
        Assert.Equal(BlockIds.Ice, IceFloes.After(knit, 1, BlockIds.Ice), "nach der zweiten Eis");
        Assert.Equal(BlockIds.SnowyIce, IceFloes.After(fresh, 5, BlockIds.SnowyIce), "nach einem Zeitsprung gleich");
    }

    /// <summary>Vier Nachbarblöcke mit ihren Höhenstufen: Platten, die sich überdecken, flimmern nicht, und keine liegt ganz unter Wasser.</summary>
    [Test]
    public static void FloesDoNotFlicker()
    {
        for (int variant = 0; variant < Models.FloeVariants; variant++)
        foreach (ushort id in new[] { IceFloes.Make(true), IceFloes.Make(false, true) })
        {
            var m = new MeshData();
            var labels = new List<string>();
            for (int k = 0; k < 4; k++)
            {
                var boxes = Models.IceFloe(id, (variant + k * 5) % Models.FloeVariants, k);
                Models.Emit(m, boxes, k & 1, 0, k >> 1, 1, 0);
                labels.AddRange(boxes.SelectMany((b, i) => Enumerable.Repeat($"Feld {k} #{i}", 6 - System.Numerics.BitOperations.PopCount((uint)b.Hide))));
                if (!IceFloes.IsKnit(id)) Assert.True(Models.Bounds(boxes).Y1 > BlockRegistry.LiquidHeight(BlockIds.Water) + 0.03f, "Platten schauen heraus");
            }
            var hits = FlickerTests.Pairs(m, labels).ToList();
            Assert.True(hits.Count == 0, $"Abwandlung {variant}: {hits.FirstOrDefault()}");
        }
    }

    [Test]
    public static void TheIceIsHeardOnce()
    {
        var view = new BoatView(1, BoatKind.Steamer, default, 0);
        var noise = new BoatNoise(view, new Random(3));
        var heard = new List<Sound>();
        view.IceCrack = 0.8f;
        noise.Step(default, 0.02, (sound, _, _) => heard.Add(sound));
        view.IceCrush = 1;
        noise.Step(default, 0.02, (sound, _, _) => heard.Add(sound));
        noise.Step(default, 0.02, (sound, _, _) => heard.Add(sound));
        Assert.True(heard.SequenceEqual([Sound.IceCrack, Sound.IceCrush]), $"erst knackt es, dann bricht es, je einmal ({string.Join(", ", heard)})");
    }

    // ---------------- Auf einem wirklichen See ----------------

    private sealed class Lake : IDisposable
    {
        public readonly GameServer Server;
        public readonly GameClient A;
        public readonly BlockPos Start;
        public HelmWish Wish;
        public int Pushes;
        private long _tick;

        /// <summary>Ein zugefrorener See im Januar; ab <see cref="Start"/> ist er nach Norden über 90 Blöcke breit und tief.</summary>
        public Lake(string dir, BlockPos? start = null)
        {
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = System.Net.IPAddress.Loopback, ViewDistance = 2,
                Admins = ["Anna"], SpawnCreatures = false, Settings = new WorldSettings { StartingClimate = StartingClimate.Cool },
            });
            Server.Start();
            Start = start ?? Find();
            A = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            _tick = Server.TickForTest;
            if (start is null) Days((4.5 - Server.TotalDays % 108 + 108) % 108); // Mitte Januar
            Go(Start);
            Until(() => A.World.HasChunk(Start.Chunk) && A.World.HasChunk((Start.Offset(0, 0, -20)).Chunk), "der See ist da");
        }

        private BlockPos Find()
        {
            var land = new TerrainGenerator(Server.Info.Seed)
            {
                MeanTemperature = Server.Climate.MeanTemperature, Options = WorldGenOptions.From(Server.Info.Settings), Start = (Server.Info.SpawnX, Server.Info.SpawnZ),
            };
            for (int r = 0; r < 60; r++)
            for (int dz = -r; dz <= r; dz++)
            for (int dx = -r; dx <= r; dx += System.Math.Abs(dz) == r ? 1 : 2 * r)
            {
                int x = Server.Info.SpawnX + dx * 48, z = Server.Info.SpawnZ + dz * 48;
                bool Deep(int px, int pz) => land.GroundAt(px, pz) is { Flooded: true, Water: Sea } g && g.Height < Sea - 3;
                bool all = true;
                for (int k = 8; k >= -96 && all; k -= 8)
                for (int side = -12; side <= 12 && all; side += 8) all = Deep(x + side, z + k);
                if (!all) continue;
                // und es friert dort ganz zu
                var chunk = land.Generate(new BlockPos(x, Sea, z).Chunk);
                if (land.SeasonSpotsOf(chunk, fresh: true) is { } spots && spots.Spots.Count(p => p.Kind == SeasonKind.Ice) >= 1000) return new BlockPos(x, Sea, z);
            }
            throw new Exception("keinen See gefunden");
        }

        public void Pump()
        {
            long now = Server.TickForTest;
            double dt = System.Math.Clamp((now - _tick) / (double)GameServer.TicksPerSecond, 0, 1);
            _tick = now;
            var before = A.Aboard is { Seat: 0, Boat: var b } ? b.Position : (Vec3d?)null;
            A.Poll(_ => { });
            // das eigene Boot bewegt nur Drive; springt es beim Lesen der Nachrichten, hat der Server es zurückgesetzt
            if (before is { } was && A.Aboard is { Seat: 0, Boat: var same } && (same.Position - was).Length > 1e-6) Pushes++;
            A.Drive(Wish, dt);
            A.GlideBoats(dt);
        }

        public void Until(Func<bool> condition, string what, int ms = 60000) => Assert.Eventually(condition, Pump, what, ms);

        public void Ticks(int count, Action? look = null)
        {
            long end = Server.TickForTest + count;
            Until(() => { look?.Invoke(); return Server.TickForTest >= end; }, $"{count} Takte");
        }

        public void Days(double days)
        {
            Server.PassDaysForTest(days);
            Until(() => Server.PendingSeasonChunks == 0, "alle Chunks haben den Stand des Tages");
        }

        public void Go(BlockPos to)
        {
            A.SendChat($"/tp {to.X} {to.Y + 2} {to.Z}");
            Until(() => Server.PositionForTest("Anna") is { } p && System.Math.Abs(p.X - to.X) < 2 && System.Math.Abs(p.Z - to.Z) < 2, "am Ziel");
        }

        public ushort At(BlockPos pos)
        {
            var chunk = Server.ChunkForTest(pos.Chunk).Chunk;
            var o = pos.Chunk.Origin;
            return chunk.Get(pos.X - o.X, pos.Y - o.Y, pos.Z - o.Z);
        }

        /// <summary>Alle Schollen auf dem Server in diesem Streifen nördlich vom Anfang.</summary>
        public List<BlockPos> Channel(int far)
        {
            var found = new List<BlockPos>();
            foreach (var group in (from z in Enumerable.Range(-far, far + 8) from x in Enumerable.Range(-12, 25) select Start.Offset(x, 0, z)).GroupBy(p => p.Chunk))
            {
                var chunk = Server.ChunkForTest(group.Key).Chunk;
                var o = group.Key.Origin;
                found.AddRange(group.Where(p => IceFloes.Is(chunk.Get(p.X - o.X, p.Y - o.Y, p.Z - o.Z))));
            }
            return found;
        }

        /// <summary>Ein Loch ins Eis, ein Boot hinein, Anna ans Steuer.</summary>
        public int Launch(BoatKind kind, double z = 0, bool hole = true)
        {
            if (hole) Server.SetBlocks([.. from dz in Enumerable.Range(-4, 9) from dx in Enumerable.Range(-2, 5) select (Start.Offset(dx, 0, dz + (int)z), BlockIds.Water)]);
            int id = Server.SpawnBoatForTest(kind, new Vec3d(Start.X + 0.5, Sea + 0.88, Start.Z + 0.5 + z), 0);
            Go(Start.Offset(3, 0, (int)z));
            Until(() => A.Boats.ContainsKey(id) && A.Boats[id].Finished, "das Boot ist bekannt");
            A.UseEntity(id);
            Until(() => A.Aboard?.Boat.Id == id, "sitzt am Steuer");
            Ticks(10);
            return id;
        }

        public BoatInfo Boat(int id) => Server.BoatsForTest().Single(b => b.Id == id);

        public void Dispose()
        {
            A.Dispose();
            Server.Dispose();
        }
    }

    private static void InWorld(Action<string> test)
    {
        string dir = MechanicsTests.TempDir();
        try { test(dir); }
        finally { try { Directory.Delete(dir, recursive: true); } catch { /* egal */ } }
    }

    [Test]
    public static void AChannelThroughTheLakeForEveryBoat() => InWorld(dir =>
    {
        BlockPos start;
        List<BlockPos> saved;
        using (var g = new Lake(dir))
        {
            start = g.Start;
            Assert.True(BlockIds.IsIce(g.At(start)) && BlockIds.IsIce(g.At(start.Offset(0, 0, -60))), "der See ist zu");
            // Schnee auf einem Stück, weiter vorn hat jemand etwas aufs Eis gebaut; erst wenn es dort steht, sonst baute man über offenem Wasser
            g.Until(() => Enumerable.Range(-6, 13).All(x => BlockIds.IsIce(g.At(start.Offset(x, 0, -64)))), "auch weiter vorn ist er zu");
            g.Server.SetBlocks([.. from x in Enumerable.Range(-4, 9) from z in Enumerable.Range(-22, 8) select (start.Offset(x, 1, z), BlockIds.SnowLayer)]);
            g.Server.SetBlocks([.. from x in Enumerable.Range(-6, 13) select (start.Offset(x, 1, -64), x % 2 == 0 ? BlockIds.Torch : BlockIds.Planks)]);

            int steamer = g.Launch(BoatKind.Steamer);
            g.Wish = new HelmWish(1, 0);
            double far = 0;
            g.Ticks(20 * 12);
            double north = g.Boat(steamer).Position.Z;
            g.Ticks(20 * 6, () => far = System.Math.Max(far, (g.Boat(steamer).Position - g.A.Aboard!.Value.Boat.Position).Length));
            double speed = (north - g.Boat(steamer).Position.Z) / 6;
            Assert.True(speed is > 2.3 and < 3.7, $"unter Dampf durchs Eis ({speed:0.0} Blöcke je Sekunde)");
            Assert.True(g.Pushes == 0 && far < 1.2, $"ohne Rücksetzer, Server und Fahrer einig ({g.Pushes} Rücksetzer, {far:0.00} Blöcke auseinander)");
            g.Until(() => System.Math.Abs(g.Boat(steamer).Speed) < 0.05, "am Gebauten ist Schluss");
            var at = g.Boat(steamer).Position;
            Assert.True(at.Z - 3.5 > start.Z - 63.1 && at.Z - 3.5 < start.Z - 61, $"der Bug liegt vor den Fackeln ({at.Z - start.Z:0.0})");
            Assert.True(Enumerable.Range(-6, 13).All(x => g.At(start.Offset(x, 1, -64)) == (x % 2 == 0 ? BlockIds.Torch : BlockIds.Planks) && BlockIds.IsIce(g.At(start.Offset(x, 0, -64)))),
                "was darauf steht, steht noch: " + string.Join(", ", Enumerable.Range(-6, 13).Select(x => $"{g.At(start.Offset(x, 1, -64))}/{g.At(start.Offset(x, 0, -64))}")));
            // ganz ohne Rücksetzer geht es am Hindernis nicht immer, aber es bleiben Ausnahmen
            Assert.True(g.Pushes <= 1, $"auch am Anstoß nicht ({g.Pushes})");
            g.Wish = default;

            var channel = g.Channel(70);
            Assert.True(channel.Count > 58 * 3, $"dahinter liegt eine Rinne voller Schollen ({channel.Count})");
            Assert.True(channel.Where(p => p.Z > start.Z - 21 && p.Z < start.Z - 15).All(p => IceFloes.IsSnowy(g.At(p)) && g.At(p.Offset(0, 1, 0)) == BlockIds.Air), "der Schnee ist mit eingebrochen");
            g.Ticks(10);
            Assert.True(channel.All(p => !g.A.World.HasChunk(p.Chunk) || g.A.World.GetBlock(p) == g.At(p)), "Anna sieht dasselbe");

            // Rinne für ein Ruderboot: kommt hindurch, daneben ist eine Wand
            g.A.BoatAction(BoatAct.Leave);
            g.Until(() => g.A.Aboard is null, "ausgestiegen");
            g.Server.RemoveBoatForTest(steamer);
            int row = g.Launch(BoatKind.RowBoat, hole: false);
            g.Wish = new HelmWish(1, 0);
            g.Ticks(20 * 9);
            Assert.True(start.Z - g.Boat(row).Position.Z > 24 && g.Pushes <= 1, $"das Ruderboot kommt durch die Rinne ({start.Z - g.Boat(row).Position.Z:0.0} Blöcke)");
            g.Wish = new HelmWish(1, 1);
            g.Ticks(20 * 4);
            Assert.True(System.Math.Abs(g.Boat(row).Position.X - start.X) < 3.5, $"aber nicht durchs Eis daneben ({g.Boat(row).Position.X - start.X:0.0})");
            g.Wish = default;
            g.A.BoatAction(BoatAct.Leave);
            g.Until(() => g.A.Aboard is null, "ausgestiegen");
            g.Go(start.Offset(20, 0, 0));
            g.Ticks(20);
            saved = g.Channel(70);
        }

        using (var g = new Lake(dir, start))
        {
            var again = g.Channel(70);
            Assert.True(again.Count == saved.Count && again.ToHashSet().SetEquals(saved), $"nach dem Laden sind die Schollen noch da ({again.Count} von {saved.Count})");
            var boat = g.Server.BoatsForTest().Single();
            g.Days(1);
            var knit = g.Channel(70);
            Assert.True(knit.Count == saved.Count && knit.Count(p => IceFloes.IsKnit(g.At(p))) > saved.Count - 40, $"nach einer Nacht frieren sie zusammen ({knit.Count(p => IceFloes.IsKnit(g.At(p)))} von {saved.Count})");
            g.Days(1);
            var left = g.Channel(70);
            Assert.True(left.Count is > 6 and < 40 && left.All(p => (p.Center - boat.Position).Length < 5), $"nach der zweiten ist es Eis, nur um das Boot bleibt es offen ({left.Count})");
            Assert.True(BlockIds.IsIce(g.At(start.Offset(0, 0, -50))), "in der Rinne wieder eine feste Decke");
            g.Server.RemoveBoatForTest(boat.Id);
            g.Days(1);
            Assert.True(g.Channel(70).All(p => IceFloes.IsKnit(g.At(p))), "ohne Boot friert auch dieser Rest");

            // Tauwetter: neue Schollen werden zu Wasser
            g.Server.SetBlocks([.. from x in Enumerable.Range(-3, 7) from z in Enumerable.Range(-40, 20) select (start.Offset(x, 0, z), IceFloes.Make(x % 2 == 0))]);
            g.Days(6 * 9);
            Assert.True(g.Channel(70).Count == 0 && g.At(start.Offset(0, 0, -30)) == BlockIds.Water, "im Juli bleibt nur Wasser");
        }
    });
}
