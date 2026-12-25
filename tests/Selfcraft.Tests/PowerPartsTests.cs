using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Vintage-Treue 6, Teil 2: großes Zahnrad, Widerstand, Bremse, Übertragung mit Kupplung, Handmühle mit Mahlgut wie in Vintage Story.</summary>
public static class PowerPartsTests
{
    /// <summary>Kleine Welt aus einem Wörterbuch für reine Regeltests.</summary>
    private sealed class Blocks : IBlockAccess
    {
        public readonly Dictionary<BlockPos, ushort> Map = new();
        public ushort GetBlock(int x, int y, int z) => Map.GetValueOrDefault(new BlockPos(x, y, z));
        public bool IsLoaded(int x, int y, int z) => true;
    }

    [Test]
    public static void PartsRulesAndModels()
    {
        // Anschlüsse: großes Zahnrad ringsum, Bremse wie eine Achse, Übertragung nur verbunden, Kupplung gar nicht
        Assert.Equal(0b111111, PowerNet.Ports(BlockIds.LargeGear), "großes Zahnrad: Welle und Rand");
        Assert.Equal(0b000011, PowerNet.Ports(PowerNet.Brake(0, false)), "Bremse Ost–West");
        Assert.Equal(0b110000, PowerNet.Ports(PowerNet.Brake(2, true)), "Bremse Nord–Süd, angezogen");
        Assert.Equal(0, PowerNet.Ports(PowerNet.Transmission(0, false)), "getrennte Übertragung leitet nicht");
        Assert.Equal(0b110000, PowerNet.Ports(PowerNet.Transmission(2, true)), "verbundene Übertragung wie eine Achse");
        Assert.True(!Mechanics.IsMechanical(BlockIds.Clutch) && PowerNet.Ports(BlockIds.ClutchEngaged) == 0, "Kupplung gehört nicht zum Strang");
        foreach (var id in new[] { BlockIds.LargeGear, PowerNet.Brake(0, false), PowerNet.Transmission(2, true) })
            Assert.True(Mechanics.IsMechanical(id) && !Mechanics.IsTicked(id) && PowerNet.Spins(id), $"{BlockRegistry.Get(id).Name}: Strang, dreht");
        for (int i = 0; i < 4; i++)
        {
            Assert.Equal(BlockIds.Brake, BlockRegistry.Get((ushort)(BlockIds.Brake + i)).Drop, "Bremse gibt die Bremse");
            Assert.Equal(BlockIds.Transmission, BlockRegistry.Get((ushort)(BlockIds.Transmission + i)).Drop, "Übertragung gibt die Übertragung");
        }

        // Widerstand wie in Vintage Story (×40): Achse 0,0005, großes Zahnrad 0,004; Handmühle 0,1, Hammerwerk 0,125
        Assert.True(Near(PowerNet.Resistance(BlockIds.Axle), 0.02) && Near(PowerNet.Resistance(PowerNet.Gear(0, 2)), 0.02), "Achse und Getriebe 0,02");
        Assert.True(Near(PowerNet.Resistance(BlockIds.LargeGear), 0.16), "großes Zahnrad 0,16");
        Assert.True(Mechanics.Demand(BlockIds.Millstone) == 4 && Mechanics.Demand(BlockIds.TripHammer) == 5, "Handmühle 4, Hammerwerk 5");

        // Übersetzung: Welle hinein, Rand hinaus 5,5-mal so schnell
        var w = new Blocks();
        var gear = new BlockPos(0, 10, 0);
        w.Map[gear] = BlockIds.LargeGear;
        w.Map[gear.Offset(0, 1, 0)] = BlockIds.AxleY;
        w.Map[gear.Offset(0, 2, 0)] = PowerNet.Gear(1, 3); // Winkelgetriebe: von Westen nach unten
        w.Map[gear.Offset(-1, 2, 0)] = Facings.Make(BlockIds.SteamEngineLit, 1); // Rückseite nach Osten
        w.Map[gear.Offset(1, 0, 0)] = BlockIds.Axle;
        w.Map[gear.Offset(2, 0, 0)] = BlockIds.Axle;
        var net = PowerNet.Network(w, gear.Offset(-1, 2, 0), new HashSet<BlockPos>());
        Assert.Equal(6, net.Count, "Dampfmaschine, Getriebe, Welle, Zahnrad, zwei Achsen am Rand");
        var speeds = PowerNet.Speeds(w, net);
        Assert.True(Near(speeds[gear], PowerNet.SteamSpin) && Near(speeds[gear.Offset(2, 0, 0)], PowerNet.SteamSpin * PowerNet.LargeGearRatio),
            $"Welle {speeds[gear]:0.00}, Rand {speeds[gear.Offset(2, 0, 0)]:0.00}");
        // Eine Maschine am Rand braucht 5,5-mal so viel Kraft: Ein Hammerwerk (5) dort will 27,5, die Dampfmaschine gibt 24
        w.Map[gear.Offset(3, 0, 0)] = Enumerable.Range(0, 4).Select(f => MachineFacings.Make(BlockIds.TripHammer, f))
            .First(id => PowerNet.Ports(id) == PowerNet.Ports(BlockIds.Axle)); // die Welle liegt wie die Achse, also zum Zahnrad
        net = PowerNet.Network(w, gear.Offset(-1, 2, 0), new HashSet<BlockPos>());
        Assert.Equal(7, net.Count, "das Hammerwerk hängt am Rand");
        double want = Mechanics.Demand(BlockIds.TripHammer) * PowerNet.LargeGearRatio + net.Sum(p => PowerNet.Resistance(w.Map[p]));
        double share = Mechanics.SteamEnginePower / want;
        Assert.True(share < 0.9, $"die Dampfmaschine schafft das nicht ganz ({share:0.00})");
        speeds = PowerNet.Speeds(w, net);
        Assert.True(Near(speeds[gear.Offset(3, 0, 0)], PowerNet.SteamSpin * PowerNet.LargeGearRatio * share) && Near(speeds[gear], PowerNet.SteamSpin * share),
            $"zu wenig Kraft bremst den ganzen Strang: Hammerwerk {speeds[gear.Offset(3, 0, 0)]:0.00}, Welle {speeds[gear]:0.00}");
        w.Map[gear.Offset(3, 0, 0)] = BlockIds.Air;
        // Andersherum: Kraft am Rand, die Welle dreht langsamer
        w.Map[gear.Offset(-1, 2, 0)] = BlockIds.Air;
        w.Map[gear.Offset(3, 0, 0)] = Facings.Make(BlockIds.SteamEngineLit, 3); // Rückseite nach Westen
        speeds = PowerNet.Speeds(w, PowerNet.Network(w, gear.Offset(3, 0, 0), new HashSet<BlockPos>()));
        Assert.True(Near(speeds[gear.Offset(0, 1, 0)], PowerNet.SteamSpin / PowerNet.LargeGearRatio), "Rand hinein, Welle langsam");
        // Angezogene Bremse hält alles an
        w.Map[gear.Offset(2, 0, 0)] = PowerNet.Brake(0, true);
        speeds = PowerNet.Speeds(w, PowerNet.Network(w, gear.Offset(3, 0, 0), new HashSet<BlockPos>()));
        Assert.True(speeds.Count == 6 && speeds.Values.All(v => v == 0), "Bremse angezogen: alles steht");
        // Übertragung nach der Kupplung daneben
        var t = new BlockPos(5, 10, 5);
        w.Map[t] = PowerNet.Transmission(0, false);
        Assert.Equal(PowerNet.Transmission(0, false), PowerNet.TransmissionFor(w, t, w.Map[t]), "ohne Kupplung getrennt");
        w.Map[t.Offset(0, 0, 1)] = BlockIds.Clutch;
        Assert.Equal(PowerNet.Transmission(0, false), PowerNet.TransmissionFor(w, t, w.Map[t]), "ausgerückt getrennt");
        w.Map[t.Offset(0, 0, 1)] = BlockIds.ClutchEngaged;
        Assert.Equal(PowerNet.Transmission(0, true), PowerNet.TransmissionFor(w, t, w.Map[t]), "eingerückt verbunden");

        // Handmühle: Mahlgut wie in Vintage Story, kein Stein; Blöcke an den Seiten kosten je ein Viertel
        Assert.True(Mechanics.RecipeFor(ContainerKind.Mill, ItemIds.Wheat) is { Output: ItemIds.Flour, OutputCount: 1 }, "Getreide 1 : 1 Mehl");
        Assert.True(Mechanics.RecipeFor(ContainerKind.Mill, ItemIds.Bone) is { Output: ItemIds.BoneMeal, OutputCount: 1 }, "Knochen 1 : 1 Knochenmehl");
        Assert.True(Mechanics.RecipeFor(ContainerKind.Mill, BlockIds.Limestone) is { Output: ItemIds.Lime, OutputCount: 3 }, "ein Kalkstein gibt drei Kalk");
        Assert.True(Mechanics.RecipeFor(ContainerKind.Mill, BlockIds.Stone) is null && Mechanics.RecipeFor(ContainerKind.Mill, BlockIds.Gravel) is null, "kein Stein");
        var mill = new BlockPos(20, 10, 20);
        w.Map[mill] = BlockIds.Millstone;
        Assert.True(Near(Mechanics.MillEfficiency(w, mill), 1), "frei: voll");
        w.Map[mill.Offset(1, 0, 0)] = BlockIds.Stone;
        w.Map[mill.Offset(0, 0, -1)] = BlockIds.Planks;
        Assert.True(Near(Mechanics.MillEfficiency(w, mill), 0.5), "zwei Seiten zu: halb");
        w.Map[mill.Offset(0, 1, 0)] = BlockIds.Stone;
        Assert.True(Near(Mechanics.MillEfficiency(w, mill), 0.5), "oben zählt nicht");
        w.Map[mill.Offset(-1, 0, 0)] = BlockIds.Stone;
        w.Map[mill.Offset(0, 0, 1)] = BlockIds.Stone;
        Assert.True(Near(Mechanics.MillEfficiency(w, mill), 0), "ringsum zu: steht");

        // Rezepte, Liste, Modelle
        foreach (var (id, item) in new[] { (112, BlockIds.LargeGear), (113, BlockIds.Brake), (114, BlockIds.Transmission), (115, BlockIds.Clutch) }) // 116 (Mörtel aus Kalk) seit Vintage-Treue 7, Teil 4b im Fass
            Assert.Equal(item, Recipes.All.First(r => r.Id == id).Output.Id, $"Rezept {id}");
        foreach (var id in new[] { BlockIds.LargeGear, BlockIds.Brake, BlockIds.Transmission, BlockIds.Clutch, ItemIds.Lime })
            Assert.True(ItemCatalog.Listed.Any(d => d.Id == id), $"{ItemRegistry.Get(id).Name} in der Liste");
        foreach (var id in new[] { (ushort)(BlockIds.Brake + 3), (ushort)(BlockIds.Transmission + 2), BlockIds.ClutchEngaged })
            Assert.True(ItemCatalog.Listed.All(d => d.Id != id), $"{BlockRegistry.Get(id).Name} nicht in der Liste");
        var disc = Models.Spinning(BlockIds.LargeGear);
        Assert.True(disc.Count == 1 && disc[0].Dir == 2 && Near(Models.Reach(disc[0].Boxes), 1.5, 0.08), $"großes Zahnrad reicht 1,5 Blöcke ({Models.Reach(disc[0].Boxes):0.00})");
        for (int i = 0; i < 4; i++)
        {
            foreach (var id in new[] { (ushort)(BlockIds.Brake + i), (ushort)(BlockIds.Transmission + i) })
            {
                Assert.True(BlockRegistry.Get(id).Render == RenderKind.Model && Inside(Models.Bounds(Models.Block(id)!)), $"{BlockRegistry.Get(id).Name}: Gestell im Block");
                Assert.True(Models.Spinning(id).Count == 1, $"{BlockRegistry.Get(id).Name}: Achse dreht");
            }
        }
        Assert.True(Models.Block(PowerNet.Brake(0, true))!.Sum(b => b.Y0) != Models.Block(PowerNet.Brake(0, false))!.Sum(b => b.Y0), "Backen liegen angezogen anders");
        Assert.True(Inside(Models.Bounds(Models.Block(BlockIds.Clutch)!)) && Inside(Models.Bounds(Models.Block(BlockIds.ClutchEngaged)!)), "Kupplung im Block");
        var brakeZ = Models.Bounds(Models.Block(PowerNet.Brake(2, false))!);
        var brakeX = Models.Bounds(Models.Block(PowerNet.Brake(0, false))!);
        Assert.True(Near(brakeZ.X1 - brakeZ.X0, brakeX.Z1 - brakeX.Z0), "Bremse Nord–Süd ist die gedrehte Ost–West");
    }

    [Test]
    public static void BrakeClutchAndMillInPlay()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback,
                ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false,
            });
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            int SlotOf(ushort id) => Array.FindIndex(a.Inventory.Snapshot(), s => s.Id == id);
            void Hold(ushort id) { a.SelectSlot(SlotOf(id)); Pump(); Thread.Sleep(30); Pump(); }
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunks");

            // Bühne: Dampfmaschine mit Wasser darunter, Achse, Bremse, Übertragung (Kupplung daneben), Achse, Getriebe nach oben, Handmühle
            var o = feet.Offset(1, 0, -2);
            var stage = new List<(BlockPos, ushort)>();
            for (int x = -1; x <= 8; x++)
            for (int z = -2; z <= 4; z++)
            {
                stage.Add((o.Offset(x, -1, z), BlockIds.Stone));
                for (int y = 0; y <= 3; y++) stage.Add((o.Offset(x, y, z), BlockIds.Air));
            }
            var engine = o;
            var brake = o.Offset(2, 0, 0);
            var trans = o.Offset(3, 0, 0);
            var clutch = o.Offset(3, 0, 1);
            var mill = o.Offset(5, 1, 0);
            stage.Add((o.Offset(0, -1, 0), BlockIds.Water));
            stage.Add((engine, Facings.Make(BlockIds.SteamEngine, 1))); // Rückseite nach Osten zur Achse
            stage.Add((o.Offset(1, 0, 0), BlockIds.Axle));
            stage.Add((brake, PowerNet.Brake(0, false)));
            stage.Add((trans, PowerNet.Transmission(0, false)));
            stage.Add((clutch, BlockIds.Clutch));
            stage.Add((o.Offset(4, 0, 0), BlockIds.Axle));
            stage.Add((o.Offset(5, 0, 0), PowerNet.Gear(1, 2)));
            stage.Add((mill, BlockIds.Millstone));
            server.SetBlocks(stage.ToArray());
            Assert.Eventually(() => a.World.GetBlock(mill) == BlockIds.Millstone && a.World.GetBlock(clutch) == BlockIds.Clutch, Pump, "Bühne steht");
            server.PutInContainerForTest(engine, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 20));
            server.LightForTest(engine);
            Assert.Eventually(() => server.PowerAt(brake).Supply == Mechanics.SteamEnginePower, Pump, "Kraft bis zur Bremse");
            Assert.Equal(0, server.PowerAt(mill).Supply, "Übertragung getrennt: die Mühle bekommt nichts");

            // Kupplung einrücken: die Übertragung verbindet
            a.UseBlock(clutch);
            Assert.Eventually(() => a.World.GetBlock(clutch) == BlockIds.ClutchEngaged && a.World.GetBlock(trans) == PowerNet.Transmission(0, true), Pump, "eingerückt, verbunden");
            Assert.Eventually(() => server.PowerAt(mill).Supply == Mechanics.SteamEnginePower, Pump, "Mühle bekommt Kraft");
            server.PutInContainerForTest(mill, ContainerRules.MachineInSlot, new ItemStack(ItemIds.Wheat, 30));
            Assert.Eventually(() => server.PowerAt(mill).Demand > 4, Pump, "Mühle arbeitet");
            Assert.True(Near(server.PowerAt(mill).Demand, 4 + 5 * 0.02), $"Mühle 4 und fünf Teile Widerstand ({server.PowerAt(mill).Demand})");
            Assert.Eventually(() => server.ContainerSlotsForTest(mill)[ContainerRules.MachineOutSlot] is { Id: ItemIds.Flour, Count: > 0 }, Pump, "mahlt");

            // Bremse anziehen: alles steht, das Mehl bleibt, wie es ist
            a.UseBlock(brake);
            Assert.Eventually(() => a.World.GetBlock(brake) == PowerNet.Brake(0, true) && server.PowerAt(mill).Ratio == 0, Pump, "Bremse angezogen");
            int flour = server.ContainerSlotsForTest(mill)[ContainerRules.MachineOutSlot].Count;
            Thread.Sleep(1500);
            Assert.Equal(flour, server.ContainerSlotsForTest(mill)[ContainerRules.MachineOutSlot].Count, "gebremst: mahlt nicht");
            a.UseBlock(brake);
            Assert.Eventually(() => server.ContainerSlotsForTest(mill)[ContainerRules.MachineOutSlot].Count > flour, Pump, "gelöst: mahlt weiter");

            // Ringsum zugestellt mahlt sie nicht mehr
            server.SetBlocks((mill.Offset(1, 0, 0), BlockIds.Planks), (mill.Offset(-1, 0, 0), BlockIds.Planks), (mill.Offset(0, 0, 1), BlockIds.Planks),
                (mill.Offset(0, 0, -1), BlockIds.Planks));
            Thread.Sleep(600);
            flour = server.ContainerSlotsForTest(mill)[ContainerRules.MachineOutSlot].Count;
            Thread.Sleep(1500);
            Assert.Equal(flour, server.ContainerSlotsForTest(mill)[ContainerRules.MachineOutSlot].Count, "zugestellt: mahlt nicht");

            // Kupplung abbauen: die Übertragung trennt wieder
            server.SetBlockForTest(clutch, BlockIds.Air);
            Assert.Eventually(() => a.World.GetBlock(trans) == PowerNet.Transmission(0, false) && server.PowerAt(mill).Supply == 0, Pump, "ohne Kupplung getrennt");

            // Setzen in Blickrichtung: nach Norden geschaut liegen Bremse und Übertragung Nord–Süd
            foreach (var cmd in new[] { "brake 1", "transmission 1" }) a.SendChat("/gib " + cmd);
            Assert.Eventually(() => a.Inventory.CountOf(BlockIds.Brake) == 1 && a.Inventory.CountOf(BlockIds.Transmission) == 1, Pump, "Bremse und Übertragung");
            float north = new[] { 0f, MathF.PI / 2, MathF.PI, -MathF.PI / 2 }.First(y => Doors.FacingFromYaw(y) == 0);
            a.SendMove(a.StartPosition, north, 0);
            Thread.Sleep(50);
            Hold(BlockIds.Brake);
            a.RequestPlace(o.Offset(1, 0, 3));
            Assert.Eventually(() => a.World.GetBlock(o.Offset(1, 0, 3)) == PowerNet.Brake(2, false), Pump, "Bremse Nord–Süd");
            Hold(BlockIds.Transmission);
            a.RequestPlace(o.Offset(2, 0, 3));
            Assert.Eventually(() => a.World.GetBlock(o.Offset(2, 0, 3)) == PowerNet.Transmission(2, false), Pump, "Übertragung Nord–Süd, getrennt");
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }

    private static bool Inside((float X0, float Y0, float Z0, float X1, float Y1, float Z1) b) =>
        b.X0 >= -0.001f && b.Y0 >= -0.001f && b.Z0 >= -0.001f && b.X1 <= 1.001f && b.Y1 <= 1.001f && b.Z1 <= 1.001f;

    private static bool Near(double a, double b, double eps = 0.002) => System.Math.Abs(a - b) < eps;
}
