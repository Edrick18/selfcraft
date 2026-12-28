using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Der Amboss vor einem Hammerwerk nimmt von Greifer, Band, Rutsche und Trichter an und gibt Fertiges wieder her; die Esse gibt Durchgeglühtes ab.</summary>
public static class AnvilFeedTests
{
    private static readonly ushort Copper = Metals.Ingot(Metal.Copper), Iron = Metals.Ingot(Metal.Iron);

    private static SmithRecipe Plate(Metal m) => Forging.For(Metals.Ingot(m)).Single(r => r.Output.Id == Forging.Plate(m));

    [Test]
    public static void OnlyWhatTheHammerCanStrikeRightAway()
    {
        AnvilFeed Feed(int tier, ItemStack stack, SmithRecipe? remembered = null, ItemStack on = default, SmithPiece? piece = null, SmithPiece? brought = null) =>
            TripHammers.Feed(tier, on, piece, stack, brought, remembered);
        ItemStack Hot(ushort id, double t = 1200, int count = 1) => Heat.With(new ItemStack(id, count), t);
        double ironFrom = Forging.WorkableFrom(Metal.Iron);

        // leerer Amboss: Luppe und Blasenstahl, wenn sie heiß sind und der Amboss es trägt
        Assert.Equal(AnvilFeed.Lay, Feed(Anvils.Bronze, Hot(ItemIds.Bloom)), "glühende Luppe");
        Assert.Equal(AnvilFeed.Lay, Feed(Anvils.Bronze, Hot(ItemIds.Bloom, ironFrom + 1)), "gerade heiß genug");
        Assert.Equal(AnvilFeed.Refuse, Feed(Anvils.Bronze, Hot(ItemIds.Bloom, ironFrom - 1)), "zu kalte Luppe");
        Assert.Equal(AnvilFeed.Refuse, Feed(Anvils.Iron, new ItemStack(ItemIds.Bloom, 1)), "kalte Luppe");
        Assert.Equal(AnvilFeed.Refuse, Feed(Anvils.Copper, Hot(ItemIds.Bloom)), "Eisen nicht auf dem Kupferamboss");
        Assert.True(TripHammers.State(true, Hot(ItemIds.Bloom), null, soft: true) == TripState.SoftAnvil && TripHammers.State(true, Hot(ItemIds.Bloom), null) == TripState.Works,
            "das Hammerwerk schlägt nur auf Bronze und Eisen");
        Assert.Equal(AnvilFeed.Refuse, Feed(Anvils.Bronze, Hot(ItemIds.BlisterSteel)), "Blasenstahl nicht auf dem Bronzeamboss");
        Assert.Equal(AnvilFeed.Lay, Feed(Anvils.Iron, Hot(ItemIds.BlisterSteel)), "Blasenstahl auf dem Eisenamboss");
        Assert.Equal(AnvilFeed.Refuse, Feed(Anvils.Iron, new ItemStack(ItemIds.Flint, 1)), "Feuerstein");

        // Barren nur für die gemerkte Vorlage desselben Metalls
        var plate = Plate(Metal.Copper);
        Assert.Equal(AnvilFeed.Refuse, Feed(Anvils.Iron, Hot(Copper, 1000)), "Barren ohne gemerkte Vorlage");
        Assert.Equal(AnvilFeed.Lay, Feed(Anvils.Iron, Hot(Copper, 1000), plate), "Barren für das gemerkte Blech");
        Assert.Equal(AnvilFeed.Refuse, Feed(Anvils.Iron, Hot(Iron), plate), "anderes Metall");
        var pick = Forging.For(Copper).First(r => r.Output.Id == Metals.Tool(Metal.Copper, MetalTool.Pickaxe));
        Assert.True(TripHammers.Remembers(plate) && !TripHammers.Remembers(pick) && !TripHammers.Remembers(Forging.For(ItemIds.Bloom).First()), "gemerkt wird nur, was Barren braucht und das Hammerwerk schlägt");
        Assert.Equal(AnvilFeed.Refuse, Feed(Anvils.Iron, Hot(Copper, 1000), pick), "Werkzeuge schmiedet man von Hand");

        // belegter Amboss: nur der Barren, der dem Stück noch fehlt
        var one = SmithPiece.Start(plate, 1);
        var onAnvil = Heat.With(new ItemStack(Forging.PieceItem(Metal.Copper), 1), 900);
        Assert.Equal(AnvilFeed.Add, Feed(Anvils.Iron, Hot(Copper, 1000), null, onAnvil, one), "zweiter Barren für das Blech");
        Assert.Equal(AnvilFeed.Refuse, Feed(Anvils.Iron, Hot(Copper, 300), null, onAnvil, one), "kalter zweiter Barren");
        Assert.Equal(AnvilFeed.Refuse, Feed(Anvils.Iron, Hot(Iron), null, onAnvil, one), "fremdes Metall aufs Blech");
        Assert.True(one.AddIngot(), "zweiter Barren liegt auf");
        Assert.Equal(AnvilFeed.Refuse, Feed(Anvils.Iron, Hot(Copper, 1000), plate, onAnvil, one), "das Blech hat genug Metall");
        Assert.Equal(AnvilFeed.Refuse, Feed(Anvils.Iron, Hot(ItemIds.Bloom), null, Hot(Iron)), "Fertiges liegt noch auf");
        // ein angefangenes Stück, frisch erhitzt: nur, wenn das Hammerwerk es weiterschlagen kann
        Assert.Equal(AnvilFeed.Lay, Feed(Anvils.Iron, onAnvil, brought: one), "angefangenes Blech");
        Assert.Equal(AnvilFeed.Refuse, Feed(Anvils.Iron, onAnvil, brought: SmithPiece.Start(pick, 1)), "angefangene Spitzhacke");
        Assert.Equal(AnvilFeed.Refuse, Feed(Anvils.Iron, onAnvil), "unbekanntes Stück");

        Assert.True(TripHammers.Done(Hot(Iron)) && TripHammers.Done(new ItemStack(ItemIds.CopperPlate, 1)), "Barren und Blech sind fertig");
        Assert.True(!TripHammers.Done(ItemStack.Empty) && !TripHammers.Done(onAnvil) && !TripHammers.Done(Hot(ItemIds.Bloom)) && !TripHammers.Done(Hot(ItemIds.BlisterSteel)), "sonst nichts");

        // Esse: erst fast so heiß wie die Glut, und nie zu kalt zum Schmieden
        Assert.True(Forging.GlowedThrough(Hot(ItemIds.Bloom, 1310), 1400) && !Forging.GlowedThrough(Hot(ItemIds.Bloom, 1200), 1400), "durchgeglüht");
        Assert.True(!Forging.GlowedThrough(Hot(ItemIds.Bloom, 700), 700) && !Forging.GlowedThrough(new ItemStack(ItemIds.Bloom, 1), 20), "schwaches oder kaltes Feuer reicht nicht");
        Assert.True(!Forging.GlowedThrough(ItemStack.Empty, 1400), "leeres Feld");
    }

    /// <summary>Truhe mit kalten Luppen → Greifer → Esse → Greifer → Amboss mit Hammerwerk → Greifer → Truhe mit Eisenbarren, ohne einen Handgriff.</summary>
    [Test]
    public static void ColdBloomsBecomeIngotsWithoutAHand()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var o = MechanicsTests.Area(a, Pump);

            BlockPos from = o, forge = o.Offset(2, 0, 0), anvil = o.Offset(4, 0, 0), to = o.Offset(6, 0, 0);
            var hammer = anvil.Offset(0, 0, 1);
            var engine = o.Offset(-1, 1, 0);
            ushort east = (ushort)(BlockIds.Grabber + 1);
            server.SetBlocks(
                (from, BlockIds.Chest), (o.Offset(1, 0, 0), east), (forge, BlockIds.Forge), (o.Offset(3, 0, 0), east), (anvil, BlockIds.BronzeAnvil),
                (o.Offset(5, 0, 0), east), (to, BlockIds.Chest),
                // Wasser für die Dampfmaschine, ringsum gefasst
                (o.Offset(-2, 0, 0), BlockIds.Stone), (o.Offset(-1, 0, -1), BlockIds.Stone), (o.Offset(-1, 0, 1), BlockIds.Stone), (o.Offset(-1, -1, 0), BlockIds.Stone),
                (o.Offset(-1, 0, 0), BlockIds.Water),
                // eine Welle über der Straße: je ein Verteilergetriebe über den Greifern, vom letzten hinunter zum Hammerwerk
                (engine, Facings.Make(BlockIds.SteamEngine, 1)), (o.Offset(0, 1, 0), BlockIds.Axle), (o.Offset(1, 1, 0), BlockIds.Distributor), (o.Offset(2, 1, 0), BlockIds.Axle),
                (o.Offset(3, 1, 0), BlockIds.Distributor), (o.Offset(4, 1, 0), BlockIds.Axle), (o.Offset(5, 1, 0), BlockIds.Distributor),
                (o.Offset(5, 1, 1), PowerNet.Gear(3, 5)), (o.Offset(5, 0, 1), PowerNet.Gear(1, 2)), (hammer, BlockIds.TripHammer));
            Assert.Eventually(() => a.World.GetBlock(hammer) == BlockIds.TripHammer && a.World.GetBlock(to) == BlockIds.Chest, Pump, "Straße steht");
            Assert.Equal(anvil, PowerNet.HammerAnvil(hammer, BlockIds.TripHammer), "Kopf zeigt auf den Amboss");
            server.PutInContainerForTest(engine, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 60));
            server.LightForTest(engine);
            Assert.Eventually(() => server.PowerAt(hammer).Supply == Mechanics.SteamEnginePower && server.PowerAt(o.Offset(1, 0, 0)).Ratio >= 1, Pump, "Kraft an Greifern und Hammerwerk");

            server.PutInContainerForTest(forge, ContainerRules.FuelSlot, new ItemStack(ItemIds.Charcoal, 60));
            server.LightForTest(forge);
            server.PutInContainerForTest(from, 0, new ItemStack(ItemIds.Bloom, 3));
            Assert.Eventually(() => a.Anvils.TryGetValue(anvil, out var v) && Forging.IsPiece(v.Item.Id), Pump, "erste Luppe liegt glühend auf dem Amboss", 40000);
            Assert.Eventually(() => Count(server, to, Iron) == 3, Pump, "drei Eisenbarren in der Truhe", 90000);
            Assert.Eventually(() => !a.Anvils.ContainsKey(anvil), Pump, "der Amboss ist für alle sichtbar leer");
            Assert.True(Count(server, from, ItemIds.Bloom) == 0 && Count(server, forge, ItemIds.Bloom) == 0 && Count(server, to, ItemIds.Bloom) == 0
                        && server.LooseItemCount(ItemIds.Bloom) == 0 && server.LooseItemCount(Iron) == 0, "keine Luppe übrig, nichts verloren, nichts verdoppelt");
            Assert.Equal(0, server.SmithPieceCount, "kein Schmiedestück bleibt zurück");
        }
        finally { Cleanup(dir); }
    }

    /// <summary>Band, Trichter und Rutsche; der Amboss ohne Hammerwerk nimmt nichts; die gemerkte Vorlage für Barren hält über einen Neustart.</summary>
    [Test]
    public static void BeltHopperChuteAndTheRememberedPlate()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos hammer, anvil;
            using (var server = new GameServer(Options(dir)))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                var o = MechanicsTests.Area(a, Pump);

                // Band nach Osten auf den Amboss, das Hammerwerk südlich davon steht erst einmal ohne Kraft
                anvil = o.Offset(3, 0, 0);
                hammer = anvil.Offset(0, 0, 1);
                BlockPos band = o, roller = o.Offset(1, 0, 0), last = o.Offset(2, 0, 0), wind = roller.Offset(0, 0, -1);
                ushort windId = Rotors.Make(RotorKind.WindSmall, 1, 2);
                TestSite.Clear(server, a, o.Offset(-3, -2, -5), o.Offset(6, 22, 3), Pump); // Kronen neben und über dem Windrad nahmen ihm den Wind
                server.SetBlocks((band, (ushort)(BlockIds.Conveyor + 1)), (roller, (ushort)(BlockIds.BeltRoller + 1)), (last, (ushort)(BlockIds.Conveyor + 1)),
                    (wind, windId), (anvil, BlockIds.BronzeAnvil));
                Assert.Eventually(() => server.PowerAt(roller) is { Supply: > 0, Ratio: 1 }, Pump, "Band läuft");
                void OnBelt(ItemStack s) => server.DropItemForTest(new Vec3d(band.X + 0.5, band.Y + Belt.Surface + 0.02, band.Z + 0.5), s);
                bool Lies(ushort id) => a.Anvils.TryGetValue(anvil, out var v) && v.Item.Id == id;

                OnBelt(Heat.With(new ItemStack(ItemIds.Bloom, 1), 1300));
                System.Threading.Thread.Sleep(2500);
                Pump();
                Assert.True(!a.Anvils.ContainsKey(anvil) && server.LooseItemCount(ItemIds.Bloom) == 1, "ohne Hammerwerk nimmt der Amboss nichts vom Band");
                server.SetBlocks((hammer, BlockIds.TripHammer));
                Assert.Eventually(() => Lies(ItemIds.Bloom) && server.LooseItemCount(ItemIds.Bloom) == 0, Pump, "vor dem Hammerwerk nimmt er dieselbe, noch glühende Luppe");

                Reset(server, a, Pump, anvil);
                OnBelt(new ItemStack(ItemIds.Bloom, 1));
                System.Threading.Thread.Sleep(2500);
                Pump();
                Assert.True(!a.Anvils.ContainsKey(anvil) && server.LooseItemCount(ItemIds.Bloom) == 1, "eine kalte Luppe wartet am Bandende");
                OnBelt(Heat.With(new ItemStack(ItemIds.Bloom, 2), 1300));
                Assert.Eventually(() => Lies(ItemIds.Bloom), Pump, "die glühende dahinter kommt trotzdem an");
                System.Threading.Thread.Sleep(500);
                Assert.Equal(2, server.LooseItemCount(ItemIds.Bloom), "von zweien nimmt er nur eine");

                // erst das Band weg, sonst legt es die nächste glühende Luppe gleich nach
                server.SetBlocks((wind, BlockIds.Air), (band, BlockIds.Air), (roller, BlockIds.Air), (last, BlockIds.Air));
                Reset(server, a, Pump, anvil);
                Assert.True(!a.Displays.ContainsKey(hammer), "noch nichts gemerkt");
                // Gemerkt ist die Vorlage Blech (das Merken beim Wählen von Hand prüft AnvilTests.TripHammerOverTheAnvil)
                server.SetContainerSettingForTest(anvil, Plate(Metal.Copper).Id + 1, 0);
                Assert.Eventually(() => a.Displays.TryGetValue(hammer, out var wish) && wish is [{ Id: ItemIds.CopperPlate }], Pump, "das Infofeld nennt die gemerkte Vorlage");

                // Trichter über dem Amboss: legt den ersten Barren auf und den fehlenden zweiten nach, den dritten behält er
                var hopper = anvil.Offset(0, 1, 0);
                server.SetBlocks((hopper, BlockIds.Hopper));
                Assert.Eventually(() => a.World.GetBlock(hopper) == BlockIds.Hopper, Pump, "Trichter steht");
                server.PutInContainerForTest(hopper, 0, Heat.With(new ItemStack(Copper, 3), 1000));
                Assert.Eventually(() => server.SmithPieceAt(anvil) is { } p && p.Volume == 2 * Forging.VoxelsPerIngot && p.Recipe == Plate(Metal.Copper).Id, Pump, "zwei Barren aus dem Trichter");
                System.Threading.Thread.Sleep(800);
                Assert.Equal(1, Count(server, hopper, Copper), "der dritte bleibt im Trichter");
                server.SetBlocks((hopper, BlockIds.Air));
            }

            using (var server = new GameServer(Options(dir)))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                Assert.Eventually(() => a.World.HasChunk(anvil.Chunk) && a.World.GetBlock(hammer) == BlockIds.TripHammer, Pump, "nach dem Neustart steht das Hammerwerk");
                Assert.Eventually(() => a.Displays.TryGetValue(hammer, out var wish) && wish is [{ Id: ItemIds.CopperPlate }], Pump, "die Vorlage ist noch gemerkt");
                server.PutInContainerForTest(anvil, ContainerRules.AnvilInputSlot, ItemStack.Empty);

                // Rutsche: zwei glühende Kupferbarren nacheinander werden ein angefangenes Blech mit zwei Barren
                var chute = anvil.Offset(-1, 0, 0);
                server.SetBlocks((chute, Facings.Make(BlockIds.Chute, 1)));
                Assert.Eventually(() => a.World.GetBlock(chute) == Facings.Make(BlockIds.Chute, 1), Pump, "Rutsche steht");
                for (int n = 1; n <= 2; n++)
                {
                    server.DropItemForTest(new Vec3d(chute.X + 0.3, chute.Y + 1.2, chute.Z + 0.5), Heat.With(new ItemStack(Copper, 1), 1000));
                    int volume = n * Forging.VoxelsPerIngot;
                    Assert.Eventually(() => server.SmithPieceAt(anvil) is { } p && p.Volume == volume && p.Recipe == Plate(Metal.Copper).Id, Pump, $"Barren {n} aus der Rutsche");
                }
                Assert.Equal(0, server.LooseItemCount(Copper), "nichts bleibt liegen");
            }
        }
        finally { Cleanup(dir); }
    }

    private static void Reset(GameServer server, GameClient a, Action pump, BlockPos anvil)
    {
        server.PutInContainerForTest(anvil, ContainerRules.AnvilInputSlot, ItemStack.Empty);
        Assert.Eventually(() => !a.Anvils.ContainsKey(anvil), pump, "Amboss leer");
    }

    private static int Count(GameServer server, BlockPos pos, ushort id) =>
        server.ContainerSlotsForTest(pos).Where(s => !s.IsEmpty && s.Id == id).Sum(s => s.Count);

    private static ServerOptions Options(string dir) => new()
    {
        WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback,
        ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false, QuickIgnite = true, FireSpeed = 10,
    };

    private static void Cleanup(string dir)
    {
        try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
    }
}
