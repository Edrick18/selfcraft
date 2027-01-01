using Selfcraft.Core.Entities;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Ton: die berechneten Klänge, das Material der Blöcke und was der Server hören lässt.</summary>
public static class SoundTests
{
    private static IEnumerable<Sound> All => Enum.GetValues<Sound>().Where(s => s != Sound.None);

    private static double Loudness(float[] x) => System.Math.Sqrt(x.Sum(v => (double)v * v) / x.Length);

    /// <summary>Wie oft die Schwingung je Sekunde durch null geht: ein grobes Maß dafür, wie hell etwas klingt.</summary>
    private static double Brightness(float[] x)
    {
        int crossings = 0;
        for (int i = 1; i < x.Length; i++)
            if (x[i] >= 0 != x[i - 1] >= 0) crossings++;
        return crossings * (double)Synth.Rate / x.Length;
    }

    [Test]
    public static void EverySoundIsAudibleAndClean()
    {
        foreach (var sound in All)
        {
            var info = Sounds.Info(sound);
            Assert.True(info.Variants >= 1 && info.Range > 0, sound + ": Angaben");
            for (int v = 0; v < info.Variants; v++)
            {
                var x = Synth.Render(sound, v);
                double seconds = x.Length / (double)Synth.Rate;
                Assert.True(seconds is > 0.03 and < 8, $"{sound}: Länge {seconds:0.00} s");
                Assert.True(x.All(float.IsFinite), sound + ": nur echte Zahlen");
                Assert.True(x.Max(System.Math.Abs) is > 0.85f and <= Synth.Peak + 0.001f, sound + ": ausgesteuert");
                Assert.True(Loudness(x) > 0.02, $"{sound}: zu leise ({Loudness(x):0.000})");
                if (!info.Loop) Assert.True(System.Math.Abs(x[^1]) < 0.01f, sound + ": endet ohne Knacken");
            }
            var first = Synth.Render(sound, 0);
            Assert.True(first.SequenceEqual(Synth.Render(sound, 0)), sound + ": gleiche Spielart, gleicher Klang");
            if (info.Variants > 1) Assert.True(!first.SequenceEqual(Synth.Render(sound, 1)), sound + ": Spielarten verschieden");
        }
        var pcm = Synth.Pcm16([0f, 1f, -1f]);
        Assert.True(pcm is [0, 0, 0xFF, 0x7F, 0x01, 0x80], "16 Bit, niedrigstes Byte zuerst");
    }

    [Test]
    public static void GroundsSoundDifferent()
    {
        double Avg(Sound s) => Enumerable.Range(0, Sounds.Info(s).Variants).Average(v => Brightness(Synth.Render(s, v)));
        Assert.True(Avg(Sound.StepStone) > Avg(Sound.StepDirt) * 1.5, $"Stein klingt heller als Erde ({Avg(Sound.StepStone):0} gegen {Avg(Sound.StepDirt):0})");
        Assert.True(Avg(Sound.StepLeaves) > Avg(Sound.StepWood) * 2, "Laub raschelt, Holz klopft");
        Assert.True(Synth.Render(Sound.BreakStone, 0).Length > 2 * Synth.Render(Sound.StepStone, 0).Length, "Zerbrechen dauert länger als ein Schritt");
    }

    [Test]
    public static void LoopsHaveNoSeam()
    {
        foreach (var sound in All.Where(s => Sounds.Info(s).Loop))
        {
            var x = Synth.Render(sound, 0);
            float step = 0;
            for (int i = 1; i < x.Length; i++) step = System.Math.Max(step, System.Math.Abs(x[i] - x[i - 1]));
            Assert.True(System.Math.Abs(x[0] - x[^1]) <= step, sound + ": der Übergang vom Ende zum Anfang springt nicht");
            Assert.True(x.Length >= Synth.Rate * 1.5, sound + ": lang genug, um nicht zu leiern");
        }
    }

    [Test]
    public static void MachinesHaveTheirSound()
    {
        Assert.Equal(Sound.LoopWheel, Sounds.Machine(BlockIds.WaterWheel), "Wasserrad");
        Assert.Equal(Sound.LoopCreak, Sounds.Machine(BlockIds.Windmill), "Windrad");
        Assert.Equal(Sound.LoopSaw, Sounds.Machine(BlockIds.Sawmill), "Sägewerk");
        Assert.Equal(Sound.LoopPump, Sounds.Machine(BlockIds.Pump), "Pumpe");
        Assert.Equal(Sound.LoopSteam, Sounds.Machine(BlockIds.SteamEngineLit), "Dampfmaschine in Betrieb");
        Assert.Equal(Sound.None, Sounds.Machine(BlockIds.SteamEngine), "kalte Dampfmaschine");
        Assert.Equal(Sound.LoopGears, Sounds.Machine(BlockIds.AngledGear), "Winkelgetriebe");
        Assert.Equal(Sound.None, Sounds.Machine(BlockIds.Axle), "Achsen sind still");
        Assert.Equal(Sound.None, Sounds.Machine(BlockIds.Stone), "Stein");
        foreach (var def in BlockRegistry.All)
        {
            var s = Sounds.Machine(def.Id);
            Assert.True(s == Sound.None || Sounds.Info(s).Loop, def.Name + ": ein Dauerklang");
        }
    }

    [Test]
    public static void FiresAndStreamsAreHeard()
    {
        Assert.Equal(Sound.LoopFire, Sounds.Spot(BlockIds.CampfireLit), "Feuerstelle prasselt");
        Assert.Equal(Sound.LoopEmbers, Sounds.Spot(BlockIds.CampfireEmbers), "Glut knistert");
        Assert.Equal(Sound.LoopFire, Sounds.Spot(BlockIds.BloomeryLit), "Rennofen");
        Assert.Equal(Sound.None, Sounds.Spot(BlockIds.Torch), "Fackel bleibt still");
        Assert.Equal(Sound.None, Sounds.Spot(BlockIds.Campfire), "kalte Feuerstelle");
        Assert.Equal(Sound.LoopBees, Sounds.Spot(BlockIds.SkepBees), "Bienen summen");

        var w = new Floor { [(0, 0, 0)] = BlockIds.Water, [(20, 0, 0)] = BlockIds.WaterFlow1 };
        Assert.Equal(0, NatureNoise.Streams(w, new BlockPos(0, 0, 0)).Count(), "stehendes Wasser ist still, fernes Fließen zu weit");
        w[(1, 0, 1)] = BlockIds.WaterFlow1;
        w[(2, 0, 1)] = BlockIds.WaterFlow1;
        w[(8, 0, 1)] = BlockIds.WaterFlow1;
        var streams = NatureNoise.Streams(w, new BlockPos(0, 0, 0)).OrderBy(s => s.At.X).ToList();
        Assert.True(streams.Count == 2 && streams[0].Cells == 2 && streams[1].Cells == 1, "nach Würfeln zusammengefasst");
        Assert.True(streams[0].At == NatureNoise.Streams(w, new BlockPos(3, 0, 2)).OrderBy(s => s.At.X).First().At, "die Quelle bleibt stehen, wenn man geht");
        Assert.True(streams.All(s => s.Sound == Sound.LoopStream), "flach fließendes Wasser gluckst");
    }

    [Test]
    public static void AnimalsHaveVoices()
    {
        foreach (var kind in Enum.GetValues<EntityKind>())
        {
            var call = Sounds.Call(kind);
            bool living = kind is not (EntityKind.Item or EntityKind.Carcass or EntityKind.Bones or EntityKind.Cart or EntityKind.Projectile
                or EntityKind.Boat or EntityKind.Fish or EntityKind.Bobber or EntityKind.FallingBlock
                or EntityKind.MineCart or EntityKind.MineLoco); // Fische sind stumm; Lore und Lok klingen über ihre Räder
            Assert.True(call != Sound.None == (living && kind is not (EntityKind.Hare or EntityKind.Crayfish or EntityKind.ShoreCrab or EntityKind.Jellyfish
                or EntityKind.SeaTurtle or EntityKind.Ray or EntityKind.Octopus or EntityKind.ReefShark or EntityKind.Butterfly
                or EntityKind.Dog or EntityKind.Cat or EntityKind.Mouse)), // Schmetterlinge auch in Vintage Story; Haustiere und Mäuse rufen nur aus einem Grund (PetTests prüft ihre Stimmen)
                kind + ": Stimme, wenn lebendig (Hase, Krebse, Qualle, Schildkröte, Rochen, Krake, Hai und Schmetterling sind still)");
            if (call == Sound.None) continue;
            Assert.True(!Sounds.Info(call).Loop && Sounds.CallEvery(kind) >= 5, kind + ": ruft ab und zu, nicht dauernd");
            var (a, b) = (Synth.Render(call, 0), Synth.Render(call, 1));
            Assert.True(!a.SequenceEqual(b), kind + ": nicht jedes Mal genau gleich");
        }
    }

    /// <summary>Das Rind muht: lang und tiefer als Schaf und Ziege; das Kalb höher, der Stier noch tiefer als die Kuh.</summary>
    [Test]
    public static void CattleMooLongAndDeep()
    {
        Assert.Equal(Sound.CallCattle, Sounds.Call(EntityKind.Cattle), "eigene Stimme");
        for (int variant = 0; variant < Sounds.Info(Sound.CallCattle).Variants; variant++)
        {
            var moo = Synth.Render(Sound.CallCattle, variant);
            double seconds = moo.Length / (double)Synth.Rate, hz = BasePitch(moo);
            Assert.True(seconds is > 1.3 and < 2.6 && hz is > 80 and < 180, $"Spielart {variant}: {seconds:0.00} s, Grundton {hz:0} Hz");
            foreach (var other in new[] { Sound.CallSheep, Sound.CallGoat })
                Assert.True(hz < BasePitch(Synth.Render(other, 0)) * 0.85, $"tiefer als {other}");
        }
        float cow = Sounds.CallPitch(EntityKind.Cattle, Livestock.Female);
        Assert.True(Sounds.CallPitch(EntityKind.Cattle, Livestock.Male) < cow && cow < Sounds.CallPitch(EntityKind.Cattle, Livestock.Baby), "Stier, Kuh, Kalb");

        // Grundton: der Abstand, um den verschoben sich die Mitte des Klangs selbst am ähnlichsten sieht
        static double BasePitch(float[] x)
        {
            int from = x.Length * 2 / 5, n = Synth.Rate / 10;
            double best = 0, at = 1;
            for (int lag = Synth.Rate / 600; lag < Synth.Rate / 70; lag++)
            {
                double same = 0;
                for (int i = from; i < from + n && i + lag < x.Length; i++) same += x[i] * x[i + lag];
                if (same > best * 1.05) (best, at) = (same, lag);
            }
            return Synth.Rate / at;
        }
    }

    [Test]
    public static void BlocksHaveAGround()
    {
        void Is(ushort id, SoundGround g) => Assert.Equal(g, Sounds.Ground(id), BlockRegistry.Get(id).Name);
        Is(BlockIds.Stone, SoundGround.Stone);
        Is(BlockIds.Dirt, SoundGround.Dirt);
        Is(BlockIds.Grass, SoundGround.Grass);
        Is(BlockIds.Sand, SoundGround.Sand);
        Is(BlockIds.Gravel, SoundGround.Gravel);
        Is(BlockIds.Planks, SoundGround.Wood);
        Is(BlockIds.Log, SoundGround.Wood);
        Is(BlockIds.Leaves, SoundGround.Leaves);
        Is(BlockIds.TallGrass, SoundGround.Leaves);
        Is(BlockIds.SnowLayer, SoundGround.Snow);
        Is(BlockIds.CopperAnvil, SoundGround.Metal);
        Is(BlockIds.IronDoor, SoundGround.Metal);
        Is(BlockIds.Water, SoundGround.Water);
        Is(BlockIds.Ice, SoundGround.Ice);
        Is(BlockIds.SnowyIce, SoundGround.Snow);
        foreach (ushort glass in new[] { Glazing.Block, Glazing.Pane, Glazing.Lattice, Glazing.Casement, Glazing.Skylight, Glazing.Slope }) Is(glass, SoundGround.Glass);
        foreach (var def in BlockRegistry.All.Where(d => d.Breakable && d.Id != BlockIds.Air))
        {
            var g = Sounds.Ground(def.Id);
            Assert.True(g != SoundGround.None && Sounds.Step(g) != Sound.None && Sounds.Break(g) != Sound.None, def.Name + ": hat einen Klang");
        }
    }

    private sealed class Floor : Dictionary<(int, int, int), ushort>, IBlockAccess
    {
        public ushort GetBlock(int x, int y, int z) => TryGetValue((x, y, z), out var id) ? id : BlockIds.Air;
        public bool IsLoaded(int x, int y, int z) => true;
    }

    [Test]
    public static void UnderfootFindsTheGround()
    {
        var w = new Floor { [(0, 0, 0)] = BlockIds.Stone, [(2, 0, 0)] = BlockIds.Sand, [(2, 1, 0)] = BlockIds.TallGrass, [(4, 0, 0)] = BlockIds.Water };
        Assert.Equal((SoundGround.Stone, false), Sounds.Underfoot(w, new Vec3d(0.5, 1, 0.5)), "auf Stein");
        Assert.Equal((SoundGround.Stone, false), Sounds.Underfoot(w, new Vec3d(1.2, 1, 0.5)), "am Rand zählt die Ecke");
        Assert.Equal((SoundGround.Sand, true), Sounds.Underfoot(w, new Vec3d(2.5, 1, 0.5)), "Sand unter hohem Gras");
        Assert.Equal((SoundGround.Water, false), Sounds.Underfoot(w, new Vec3d(4.5, 0.3, 0.5)), "im Wasser");
        Assert.Equal((SoundGround.None, false), Sounds.Underfoot(w, new Vec3d(8.5, 5, 0.5)), "in der Luft");
    }

    [Test]
    public static void SoundMessageSurvivesTheWire()
    {
        // auch eine Zahl über 255: Ein Byte reichte für alle Klänge nicht mehr
        foreach (var sound in new[] { Sound.DoorClose, All.Max(), (Sound)300, (Sound)ushort.MaxValue })
        {
            var sent = new SoundMsg(sound, new Vec3d(1.5, 70, -3.25), 0.5f, 1.2f);
            var bytes = new MemoryStream();
            using (var w = new BinaryWriter(bytes, System.Text.Encoding.UTF8, leaveOpen: true)) sent.Write(w);
            bytes.Position = 0;
            using var r = new BinaryReader(bytes);
            Assert.Equal(sent, SoundMsg.Read(r), $"Meldung mit {(int)sound}");
            Assert.Equal(bytes.Length, bytes.Position, "alles gelesen");
        }
        Assert.Equal(typeof(ushort), Enum.GetUnderlyingType(typeof(Sound)), "Typ der Klangzahl");
        Assert.True(Protocol.Version >= 75, "Protokollversion erhöht");
    }

    [Test]
    public static void ServerLetsOthersHear()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            using var b = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10));
            var mine = new List<ClientEvent.SoundPlayed>();
            var theirs = new List<ClientEvent.SoundPlayed>();
            void Pump()
            {
                a.Poll(e => { if (e is ClientEvent.SoundPlayed s) mine.Add(s); });
                b.Poll(e => { if (e is ClientEvent.SoundPlayed s) theirs.Add(s); });
            }
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            var stone = feet.Offset(2, 0, 0);
            var door = feet.Offset(-2, 0, 0);
            server.SetBlocks((stone.Offset(0, -1, 0), BlockIds.Stone), (stone, BlockIds.Stone), (door.Offset(0, -1, 0), BlockIds.Stone),
                (door, BlockIds.Air), (door.Offset(0, 1, 0), BlockIds.Air));
            Assert.Eventually(() => a.World.GetBlock(stone) == BlockIds.Stone, Pump, "Stein steht");

            void Hears(Sound sound, Vec3d at, string what)
            {
                Assert.Eventually(() => mine.Any(s => s.Sound == sound && (s.Position - at).Length < 0.1), Pump, what + " (Anna)");
                Assert.Eventually(() => theirs.Any(s => s.Sound == sound && (s.Position - at).Length < 0.1), Pump, what + " (Bernd)");
                mine.Clear();
                theirs.Clear();
            }
            void Hold(ushort id)
            {
                server.ClearInventoryForTest("Anna");
                server.SetSlotForTest("Anna", 0, new ItemStack(id, 1));
                a.SelectSlot(0);
                Assert.Eventually(() => a.Inventory[0].Id == id, Pump, "in der Hand");
            }

            Hold(Metals.Tool(Metal.Copper, MetalTool.Pickaxe));
            a.RequestBreak(stone);
            Hears(Sound.BreakStone, stone.Center, "Stein abgebaut");
            Hold(BlockIds.Planks);
            a.RequestPlace(stone);
            Hears(Sound.PlaceWood, stone.Center, "Bretter gesetzt");

            Hold(BlockIds.WoodDoor);
            a.RequestPlace(door);
            Assert.Eventually(() => Doors.IsDoor(a.World.GetBlock(door)), Pump, "Tür steht");
            Hears(Sound.PlaceWood, door.Center, "Tür gesetzt");
            a.UseBlock(door);
            Hears(Sound.DoorOpen, door.Center, "Tür geht auf");
            a.UseBlock(door);
            Hears(Sound.DoorClose, door.Center, "Tür fällt zu");

            // Truhe auf, Wasser ins Fass
            var chest = feet.Offset(0, 0, 2);
            var barrel = feet.Offset(0, 0, -2);
            server.SetBlocks((chest.Offset(0, -1, 0), BlockIds.Stone), (chest, BlockIds.Chest), (barrel.Offset(0, -1, 0), BlockIds.Stone), (barrel, BlockIds.Barrel));
            Assert.Eventually(() => a.World.GetBlock(chest) == BlockIds.Chest && a.World.GetBlock(barrel) == BlockIds.Barrel, Pump, "Truhe und Fass");
            a.UseBlock(chest);
            Hears(Sound.Lid, chest.Center, "Truhe geöffnet");
            server.ClearInventoryForTest("Anna");
            server.SetSlotForTest("Anna", 0, Barrels.Bucket(ItemIds.WaterLiquid, Barrels.BucketLiters));
            a.SelectSlot(0);
            Assert.Eventually(() => Barrels.IsBucket(a.Inventory[0].Id) && a.Inventory[0].Id != ItemIds.Bucket, Pump, "Wassereimer");
            a.UseBlock(barrel);
            Hears(Sound.Pour, barrel.Center, "ins Fass gegossen");

            // Eine Fackel an einer brennenden anzünden
            var torch = feet.Offset(1, 0, 1);
            server.SetBlocks((torch.Offset(0, -1, 0), BlockIds.Stone), (torch, BlockIds.Torch));
            Assert.Eventually(() => a.World.GetBlock(torch) == BlockIds.Torch, Pump, "Fackel brennt");
            Hold(BlockIds.TorchUnlit);
            a.Ignite(torch, false);
            Thread.Sleep((int)(GameServer.IgniteSecondsWith(BlockIds.Torch, BlockIds.TorchUnlit) * 1000) + 100);
            a.Ignite(torch, true);
            Assert.Eventually(() => mine.Any(s => s.Sound == Sound.Ignite), Pump, "entflammt");

            // Essen hören auch die anderen
            server.ClearInventoryForTest("Anna");
            server.SetSlotForTest("Anna", 0, new ItemStack(ItemIds.Berries, 3));
            a.SendChat("/satt 200"); // Hunger, sonst isst man nichts
            a.SelectSlot(0);
            Assert.Eventually(() => a.Inventory[0].Id == ItemIds.Berries && a.Stats is { Satiety: < 300 }, Pump, "hungrig, Beeren in der Hand");
            a.Eat();
            Assert.Eventually(() => mine.Any(s => s.Sound == Sound.Eat), Pump, "Kauen");

            // Aufsammeln hört nur, wer aufsammelt: die Erde direkt nebenan fällt in Reichweite
            var dirt = feet.Offset(1, 0, 0);
            server.SetBlocks((dirt.Offset(0, -1, 0), BlockIds.Stone), (dirt, BlockIds.Dirt));
            Assert.Eventually(() => a.World.GetBlock(dirt) == BlockIds.Dirt, Pump, "Erde liegt");
            server.ClearInventoryForTest("Anna");
            a.RequestBreak(dirt);
            Assert.Eventually(() => mine.Any(s => s.Sound == Sound.Pickup), Pump, "aufgesammelt");
            Assert.True(!theirs.Any(s => s.Sound == Sound.Pickup), "Bernd hört das nicht");
        }
        finally { Directory.Delete(dir, recursive: true); }
    }
}
