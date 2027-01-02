using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Blasting;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Paket Protection: Name und Schlüssel, Verstärken, Schloss, Land, Rollen, Sperre, Sicht, Chat und Spieler gegen Spieler.</summary>
public static class ProtectionTests
{
    // ---------------- Helfer ----------------

    private static GameServer Start(string dir, string? localPlayer = null)
    {
        var server = new GameServer(new ServerOptions
        {
            WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2,
            SpawnCreatures = false, LocalPlayer = localPlayer,
        });
        server.Start();
        return server;
    }

    private static GameClient Join(GameServer server, string name, ClientIdentity identity) =>
        GameClient.Connect("127.0.0.1", server.Port, name, TimeSpan.FromSeconds(10), identity: identity);

    private static string Refused(GameServer server, string name, ClientIdentity identity)
    {
        try
        {
            Join(server, name, identity).Dispose();
        }
        catch (IOException e)
        {
            return e.Message;
        }
        throw new Exception($"{name} kam herein");
    }

    private static void Leave(GameServer server, GameClient client, string name)
    {
        client.Dispose();
        Assert.Eventually(() => !server.OnlinePlayers.Contains(name), () => { }, $"{name} ist weg");
    }

    /// <summary>Zweiter Spieler neben Anna im Testfeld; er bleibt, bis der Test ihn wegräumt.</summary>
    private sealed class Other : IDisposable
    {
        public readonly GameClient Client;
        public readonly List<ClientEvent> Events = [];
        private readonly HuntTests.Field _field;

        public Other(HuntTests.Field field, string name = "Bert")
        {
            _field = field;
            Client = GameClient.Connect("127.0.0.1", field.Server.Port, name, TimeSpan.FromSeconds(10));
            Assert.Eventually(() => field.Server.PositionForTest(name) is not null && Client.World.HasChunk(field.Feet.Chunk), Pump, $"{name} ist da");
        }

        public void Pump()
        {
            _field.Pump();
            Client.Poll(Events.Add);
        }

        public void Wait(double seconds)
        {
            var until = DateTime.UtcNow.AddSeconds(seconds);
            while (DateTime.UtcNow < until) { Pump(); Thread.Sleep(10); }
        }

        public void Dispose() => Client.Dispose();
    }

    private static ushort Gold => ProtectionItems.NailsOf(Metal.Gold);

    /// <summary>Anna verstärkt den Block mit Lot und Winkel und Goldnägeln (Stärke 25).</summary>
    private static void Reinforce(HuntTests.Field f, BlockPos block)
    {
        f.Give(0, ToolItems.PlumbAndSquare);
        f.Give(1, Gold, 3);
        f.A.SelectSlot(0);
        f.A.UseBlock(block);
        Assert.Eventually(() => f.Server.StrengthForTest(block) == 25 && f.Count(Gold) == 2, f.Pump, "verstärkt, ein Satz Nägel verbraucht");
    }


    /// <summary>Annas Anspruch: ein Würfel von 5 Blöcken ab ihren Füßen nach Osten, Süden und oben.</summary>
    internal static void ClaimBox(HuntTests.Field f)
    {
        foreach (string line in new[] { "/land claim new", "/land claim start", "/land claim end", "/land claim grow east 4", "/land claim grow south 4",
                     "/land claim grow up 4", "/land claim add", "/land claim save Hof" })
            f.A.SendChat(line);
        Assert.Eventually(() => f.Server.ClaimOwnerForTest(f.Feet.Offset(4, 4, 4)) == "Anna", f.Pump, "das Land ist beansprucht");
    }

    // ---------------- Name und Schlüssel ----------------

    [Test]
    public static void ANameBelongsToTheFirstKey()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        ClientIdentity mine = ClientIdentity.Create(), other = ClientIdentity.Create();
        try
        {
            using (var server = Start(dir))
            {
                var anna = Join(server, "Anna", mine);
                Assert.Eventually(() => server.NameBoundForTest("Anna"), () => anna.Poll(_ => { }), "der Name ist gebunden");
                Leave(server, anna, "Anna");
                Assert.True(Refused(server, "Anna", other).Contains("gehört auf diesem Server einem anderen Spieler"), "ein fremder Schlüssel kommt nicht herein");
                Assert.True(Refused(server, "anna", other).Contains("gehört auf diesem Server"), "auch nicht in anderer Schreibweise");
                Leave(server, Join(server, "Anna", mine), "Anna");
                Leave(server, Join(server, "Bernd", other), "Bernd"); // ein neuer Name ist frei
            }
            using (var server = Start(dir)) // der Stand bleibt in der Welt
            {
                Assert.True(Refused(server, "Anna", other).Contains("gehört auf diesem Server"), "nach dem Neustart genauso");
                Leave(server, Join(server, "Anna", mine), "Anna");
                server.RunCommand("name frei Anna");
                var anna = Join(server, "Anna", other);
                Assert.Eventually(() => server.NameBoundForTest("Anna"), () => anna.Poll(_ => { }), "neu gebunden");
                Leave(server, anna, "Anna");
                Assert.True(Refused(server, "Anna", mine).Contains("gehört auf diesem Server"), "jetzt gilt der neue");
            }
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }

    [Test]
    public static void ProtectionSurvivesARestart()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        var key = ClientIdentity.Create();
        try
        {
            BlockPos feet;
            using (var server = Start(dir))
            {
                var anna = Join(server, "Anna", key);
                Assert.Eventually(() => server.NameBoundForTest("Anna"), () => anna.Poll(_ => { }), "da");
                feet = anna.StartPosition.ToBlockPos();
                server.ReinforceForTest(feet.Offset(2, 0, 0), "Anna", 25);
                foreach (string line in new[] { "/land claim new", "/land claim start", "/land claim end", "/land claim grow east 4", "/land claim grow south 4",
                             "/land claim grow up 4", "/land claim add", "/land claim save Hof", "/gruppe create Sippe" })
                    anna.SendChat(line);
                Assert.Eventually(() => server.ClaimOwnerForTest(feet) == "Anna", () => anna.Poll(_ => { }), "beansprucht");
                server.RunCommand("spieler Bert rolle besucher");
                server.RunCommand("ban Carla");
                server.RunCommand("pvp aus");
                Leave(server, anna, "Anna");
            }
            using (var server = Start(dir))
            {
                Assert.Equal(25, server.StrengthForTest(feet.Offset(2, 0, 0)), "die Verstärkung");
                Assert.Equal("Anna", server.ClaimOwnerForTest(feet.Offset(4, 4, 4)), "der Anspruch");
                Assert.True(server.RunCommand("spieler Bert rolle").Contains("Besucher"), "die Rolle");
                Assert.True(server.RunCommand("banlist").Contains("carla"), "die Sperre");
                Assert.True(server.RunCommand("pvp").Contains("nicht"), "der Kampf bleibt aus");
                var anna = Join(server, "Anna", key);
                string? groups = null;
                anna.SendChat("/gruppe list");
                Assert.Eventually(() => groups?.Contains("Sippe") == true,
                    () => anna.Poll(e => { if (e is ClientEvent.Chat c && c.Text.Contains("Gruppen")) groups = c.Text; }), "die Gruppe");
                Leave(server, anna, "Anna");
            }
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }

    [Test]
    public static void ASpectatorsNameIsBoundToo()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        ClientIdentity mine = ClientIdentity.Create();
        try
        {
            using var server = Start(dir);
            var anna = Join(server, "Anna", mine);
            Assert.Eventually(() => server.NameBoundForTest("Anna"), () => anna.Poll(_ => { }), "gebunden");
            server.RunCommand("gamemode zuschauen Anna");
            Leave(server, anna, "Anna");
            server.RunCommand("name frei Anna"); // wie eine alte Welt, in der der Name noch niemandem gehört
            anna = Join(server, "Anna", mine);
            Assert.Eventually(() => server.NameBoundForTest("Anna"), () => anna.Poll(_ => { }), "auch als Zuschauer wieder gebunden");
            Leave(server, anna, "Anna");
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }

    [Test]
    public static void TheHostKeepsHisNameOnHisOwnMachine()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = Start(dir, localPlayer: "Anna");
            var anna = Join(server, "Anna", ClientIdentity.Create());
            Assert.Eventually(() => server.NameBoundForTest("Anna"), () => anna.Poll(_ => { }), "gebunden");
            Leave(server, anna, "Anna");
            Leave(server, Join(server, "Anna", ClientIdentity.Create()), "Anna"); // gelöschter Schlüssel sperrt den Gastgeber nicht aus
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }

    [Test]
    public static void TheKeySurvivesInItsFileAndABrokenFileIsKept()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            string path = Path.Combine(dir, "identity.key");
            var first = ClientIdentity.LoadOrCreate(path);
            Assert.True(first.PublicKey.SequenceEqual(ClientIdentity.LoadOrCreate(path).PublicKey), "derselbe Schlüssel");
            byte[] nonce = [1, 2, 3, 4];
            var signature = first.Sign(nonce, "Anna");
            Assert.True(ClientIdentity.Verify(first.PublicKey, nonce, "Anna", signature) is not null, "die Unterschrift gilt");
            Assert.True(ClientIdentity.Verify(first.PublicKey, nonce, "Bernd", signature) is null, "aber nur für diesen Namen");
            File.WriteAllText(path, "kaputt");
            var second = ClientIdentity.LoadOrCreate(path);
            Assert.True(!second.PublicKey.SequenceEqual(first.PublicKey) && File.Exists(path + ".defekt"), "die kaputte Datei bleibt zum Ansehen liegen");
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }

    // ---------------- Verstärken und Schloss ----------------

    [Test]
    public static void ReinforcingTakesBlowsAndThePlumbRemovesIt() => HuntTests.Run(f =>
    {
        var block = f.Feet.Offset(2, 0, 0);
        f.Server.SetBlocks((block, BlockIds.Dirt));
        Assert.Eventually(() => f.A.World.GetBlock(block) == BlockIds.Dirt, f.Pump, "Erde");
        Reinforce(f, block);
        f.A.SendContent(new ProtectAskMsg(block));
        Assert.Eventually(() => f.A.Reinforcement is { Strength: 25, Owner: "Anna", Locked: false }, f.Pump, "beim Ansehen steht, wer und wie stark");

        f.A.SelectSlot(5); // leere Hand
        for (int i = 0; i < 3; i++) f.A.RequestBreak(block);
        Assert.Eventually(() => f.Server.StrengthForTest(block) == 22, f.Pump, "jeder Schlag nimmt einen Punkt");
        Assert.Equal(BlockIds.Dirt, f.Server.BlockForTest(block), "der Block steht noch");

        f.A.SelectSlot(0);
        f.A.SendContent(new UnreinforceMsg(block));
        Assert.Eventually(() => f.Server.StrengthForTest(block) == 0, f.Pump, "Lot und Winkel nehmen sie ab");
        f.A.SelectSlot(5);
        f.A.RequestBreak(block);
        Assert.Eventually(() => f.Server.BlockForTest(block) == BlockIds.Air, f.Pump, "jetzt geht er weg");
    });

    [Test]
    public static void APadlockKeepsOthersOut() => HuntTests.Run(f =>
    {
        var chest = f.Feet.Offset(2, 0, 0);
        f.Server.SetBlocks((chest, BlockIds.Chest));
        Assert.Eventually(() => f.A.World.GetBlock(chest) == BlockIds.Chest, f.Pump, "Truhe");
        Reinforce(f, chest);
        ushort padlock = ProtectionItems.PadlockOf(Metal.Iron);
        f.Give(2, padlock);
        f.A.SelectSlot(2);
        f.A.UseBlock(chest, sneak: true);
        Assert.Eventually(() => f.Count(padlock) == 0, f.Pump, "das Schloss hängt");

        using var bert = new Other(f);
        bert.Client.UseBlock(chest);
        bert.Wait(0.5);
        Assert.True(bert.Client.Container is null, "Bert bekommt sie nicht auf");

        f.A.SelectSlot(5);
        f.A.UseBlock(chest);
        Assert.Eventually(() => f.A.Container?.Pos == chest, bert.Pump, "Anna schon");

        f.A.SendChat("/bre grant Bert use");
        bert.Wait(0.3);
        bert.Client.UseBlock(chest);
        Assert.Eventually(() => bert.Client.Container?.Pos == chest, bert.Pump, "freigegeben öffnet Bert sie auch");
    });

    // ---------------- Land ----------------

    [Test]
    public static void ClaimedLandOnlyForThoseAllowed() => HuntTests.Run(f =>
    {
        var dirt = f.Feet.Offset(2, 0, 2);
        var chest = f.Feet.Offset(1, 0, 2);
        f.Server.SetBlocks((dirt, BlockIds.Dirt), (chest, BlockIds.Chest));
        Assert.Eventually(() => f.A.World.GetBlock(dirt) == BlockIds.Dirt, f.Pump, "steht");
        ClaimBox(f);
        using var bert = new Other(f);
        bert.Client.RequestBreak(dirt);
        bert.Client.UseBlock(chest);
        bert.Wait(0.5);
        Assert.Equal(BlockIds.Dirt, f.Server.BlockForTest(dirt), "Bert gräbt hier nicht");
        Assert.True(bert.Client.Container is null, "und öffnet nichts");

        f.A.SendChat("/land claim load 1");
        f.A.SendChat("/land claim grant Bert use");
        bert.Wait(0.3);
        bert.Client.UseBlock(chest);
        Assert.Eventually(() => bert.Client.Container?.Pos == chest, bert.Pump, "benutzen darf er jetzt");
        bert.Client.RequestBreak(dirt);
        bert.Wait(0.5);
        Assert.Equal(BlockIds.Dirt, f.Server.BlockForTest(dirt), "aber nicht graben");

        f.A.SendChat("/land claim grant Bert all");
        bert.Wait(0.3);
        bert.Client.RequestBreak(dirt);
        Assert.Eventually(() => f.Server.BlockForTest(dirt) == BlockIds.Air, bert.Pump, "mit allen Rechten gräbt er");
    });

    /// <summary>Balken und Seile sind keine Blöcke; auf fremdem Land gehören sie trotzdem dazu, auch wenn nur ein Ende darauf steht.</summary>
    [Test]
    public static void BeamsAndRopesStayOffClaimedLand() => HuntTests.Run(f =>
    {
        BlockPos on = f.Feet.Offset(2, 0, 2), off = f.Feet.Offset(-2, 0, 2); // drinnen, draußen
        f.Server.SetBlocks((on, BlockIds.Stone), (off, BlockIds.Stone));
        Assert.Eventually(() => f.A.World.GetBlock(off) == BlockIds.Stone, f.Pump, "steht");
        ClaimBox(f);
        using var bert = new Other(f);
        ushort crowbar = ItemRegistry.All.First(d => Crowbars.Is(d.Id)).Id, knife = ItemRegistry.All.First(d => d.Tool?.Kind == ToolKind.Knife).Id;
        static Vec3d Top(BlockPos p) => new(p.X + 0.5, p.Y + 1, p.Z + 0.5);
        void Hold(Selfcraft.Core.Client.GameClient who, string name, ushort item)
        {
            f.Server.SetSlotForTest(name, 0, new ItemStack(item, ItemRegistry.Get(item).Tool is null ? 8 : 1));
            who.SelectSlot(0);
            Assert.Eventually(() => who.Inventory[0].Id == item, bert.Pump, "in der Hand");
        }

        foreach (bool rope in new[] { false, true })
        {
            string what = rope ? "Seil" : "Balken";
            int Count() => rope ? f.A.Ropes.Count : f.A.World.Beams.Count;
            void Set(Selfcraft.Core.Client.GameClient who, BlockPos at)
            {
                if (rope) who.TieRope(at, Top(at));
                else who.SetBeam(at, Top(at));
            }
            ushort item = rope ? HomeIds.Rope : HandIds.BeamItem, tool = rope ? knife : crowbar;

            Hold(bert.Client, "Bert", item);
            Set(bert.Client, off);
            Assert.Eventually(() => rope ? bert.Client.RopeStart is not null : bert.Client.BeamStart is not null, bert.Pump, $"{what}: draußen darf er ansetzen");
            Set(bert.Client, on);
            bert.Wait(0.5);
            Assert.Equal(0, Count(), $"{what}: aber nicht auf fremdes Land");

            Hold(f.A, "Anna", item);
            Set(f.A, off);
            Set(f.A, on);
            Assert.Eventually(() => Count() == 1, bert.Pump, $"{what}: der Besitzer schon");
            Hold(bert.Client, "Bert", tool);
            int id = rope ? f.A.Ropes.Keys.Single() : f.A.World.Beams.All.Single().Id;
            if (rope) bert.Client.CutRope(id);
            else bert.Client.PryBeam(id);
            bert.Wait(0.5);
            Assert.Equal(1, Count(), $"{what}: und ein Fremder nimmt es nicht ab, auch wenn das erste Ende draußen sitzt");
            Hold(f.A, "Anna", tool);
            if (rope) f.A.CutRope(id);
            else f.A.PryBeam(id);
            Assert.Eventually(() => Count() == 0, bert.Pump, $"{what}: der Besitzer nimmt es ab");
        }
    });

    [Test]
    public static void ExplosionsRespectReinforcementAndClaims() => HuntTests.Run(f =>
    {
        var wall = f.Feet.Offset(9, 0, 0);
        f.Server.SetBlocks((f.Feet.Offset(2, 0, 0), BlockIds.Dirt), (wall, BlockIds.Dirt));
        ClaimBox(f);
        var spot = f.Feet.Offset(5, 0, 0); // gleich neben dem Anspruch
        f.Server.SetBlocks((spot, Bombs.Block(BombKind.Stone)));
        f.Server.LightBombForTest(spot, 0.3, "Bert");
        f.Wait(1.5);
        Assert.Equal(Bombs.Block(BombKind.Stone), f.Server.BlockForTest(spot), "Berts Lunte geht an Annas Land aus");

        f.Server.ReinforceForTest(wall, "Anna", 25);
        f.Server.LightBombForTest(spot, 0.3, "Anna");
        Assert.Eventually(() => f.Server.BlockForTest(spot) == BlockIds.Air, f.Pump, "die eigene geht hoch");
        Assert.Eventually(() => f.Server.StrengthForTest(wall) == 23, f.Pump, "Verstärktes verliert zwei Punkte");
        Assert.Equal(BlockIds.Dirt, f.Server.BlockForTest(wall), "und steht noch");
    });

    [Test]
    public static void ReinforcedWoodDoesNotCatchFire() => HuntTests.Run(f =>
    {
        BlockPos safe = f.Feet.Offset(3, 0, 0), open = f.Feet.Offset(3, 0, 3);
        f.Server.SetBlocks((safe, BlockIds.Planks), (open, BlockIds.Planks));
        f.A.SendChat("/wetter klar");
        f.Server.ReinforceForTest(safe, "Anna", 25);
        f.Wait(0.3);

        f.Server.KindleForTest(safe);
        f.Wait(0.3);
        Assert.Equal(0, f.Server.BlazeCountForTest, "Verstärktes brennt nicht");
        f.Server.KindleForTest(open);
        Assert.Eventually(() => f.Server.BlazeCountForTest > 0, f.Pump, "das Brett daneben schon");
    });

    // ---------------- Rollen, Rauswurf, Sperre, Gästeliste ----------------

    [Test]
    public static void KickBanWhitelistAndVisitors() => HuntTests.Run(f =>
    {
        var dirt = f.Feet.Offset(2, 0, 0);
        f.Server.SetBlocks((dirt, BlockIds.Dirt));
        var mine = ClientIdentity.Throwaway;
        using (var bert = new Other(f))
        {
            f.A.SendChat("/spieler Bert rolle besucher");
            bert.Wait(0.3);
            bert.Client.RequestBreak(dirt);
            bert.Wait(0.5);
            Assert.Equal(BlockIds.Dirt, f.Server.BlockForTest(dirt), "ein Besucher gräbt nichts");
            f.A.SendChat("/kick Bert Zeit fürs Bett");
            Assert.Eventually(() => bert.Events.OfType<ClientEvent.Disconnected>().Any(d => d.Reason.Contains("Zeit fürs Bett")), bert.Pump, "hinausgeworfen, mit Grund");
        }
        Assert.Eventually(() => !f.Server.OnlinePlayers.Contains("Bert"), f.Pump, "weg");

        f.Server.RunCommand("ban Bert 1d Unfug");
        Assert.True(Refused(f.Server, "Bert", mine).Contains("gesperrt"), "gesperrt kommt er nicht herein");
        Assert.True(Refused(f.Server, "Berta", mine).Contains("gesperrt"), "auch nicht mit neuem Namen und altem Schlüssel");
        f.Server.RunCommand("unban Bert");
        Leave(f.Server, Join(f.Server, "Bert", mine), "Bert");

        f.Server.RunCommand("whitelist on");
        Assert.True(Refused(f.Server, "Carla", ClientIdentity.Create()).Contains("Gästeliste"), "nicht auf der Liste");
        f.Server.RunCommand("whitelist add Carla");
        Leave(f.Server, Join(f.Server, "Carla", ClientIdentity.Create()), "Carla");
    });

    // ---------------- Sicht und Chat ----------------

    [Test]
    public static void NothingIsReachedThroughAWall() => HuntTests.Run(f =>
    {
        var dirt = f.Feet.Offset(3, 1, 0);
        f.Server.SetBlocks((f.Feet.Offset(3, 0, 0), BlockIds.Stone), (dirt, BlockIds.Dirt));
        f.Wall(2, BlockIds.Stone);
        f.A.RequestBreak(dirt);
        f.Wait(0.5);
        Assert.Equal(BlockIds.Dirt, f.Server.BlockForTest(dirt), "hinter der Wand unerreichbar");
        f.Server.SetBlocks((f.Feet.Offset(2, 1, 0), BlockIds.Air), (f.Feet.Offset(2, 2, 0), BlockIds.Air));
        f.A.RequestBreak(dirt);
        Assert.Eventually(() => f.Server.BlockForTest(dirt) == BlockIds.Air, f.Pump, "durch die Lücke schon");
    });

    [Test]
    public static void ChatStaysOnOneLine() => HuntTests.Run(f =>
    {
        f.A.SendChat("eins\n<Server> zwei\r\u202Edrei");
        Assert.Eventually(() => f.Events.OfType<ClientEvent.Chat>().Any(c => c.Text.Contains("eins")), f.Pump, "kommt an");
        var line = f.Events.OfType<ClientEvent.Chat>().Last(c => c.Text.Contains("eins")).Text;
        Assert.True(!line.Contains('\n') && !line.Contains('\r') && !line.Contains('\u202E'), "ohne Zeilenumbruch und Steuerzeichen");
    });

    // ---------------- Mehrteiliges, Maschinen, Fahrzeuge ----------------

    [Test]
    public static void ThingsOfSeveralPartsStayOffClaimedLand() => HuntTests.Run(f =>
    {
        ClaimBox(f); // bis Füße + 4 nach Osten
        var at = new Vec3d(f.Feet.X + 7.5, f.Feet.Y, f.Feet.Z + 0.5);
        using var bert = new Other(f);
        bert.Client.SendMove(at, (float)(System.Math.PI / 2), 0); // er schaut nach Westen: das Kopfteil käme hinüber
        Assert.Eventually(() => (f.Server.PositionForTest("Bert")!.Value - at).Length < 0.2, bert.Pump, "Bert steht neben dem Land");
        f.Server.SetSlotForTest("Bert", 0, new ItemStack(BlockIds.StrawBag, 1));
        Assert.Eventually(() => bert.Client.Inventory[0].Id == BlockIds.StrawBag, bert.Pump, "mit Strohsack");
        bert.Client.SelectSlot(0);
        var foot = f.Feet.Offset(5, 0, 0);
        bert.Client.RequestPlace(foot);
        bert.Wait(0.6);
        Assert.Equal(BlockIds.Air, f.Server.BlockForTest(foot), "er steht nicht");
        Assert.Equal(BlockIds.Air, f.Server.BlockForTest(foot.Offset(-1, 0, 0)), "und nichts ragt hinein");
        Assert.Eventually(() => bert.Client.Inventory[0].Id == BlockIds.StrawBag, bert.Pump, "der Strohsack bleibt in der Hand");

        // Ein Bett, dessen Kopf im Land liegt, baut er auch von draußen nicht ab
        f.Server.SetBlocks((foot, Facings.Make(BlockIds.StrawBag, 3)), (foot.Offset(-1, 0, 0), Facings.Make(BlockIds.StrawBagHead, 3)));
        bert.Wait(0.3);
        bert.Client.SelectSlot(5);
        bert.Client.RequestBreak(foot);
        bert.Wait(0.6);
        Assert.Equal(Facings.Make(BlockIds.StrawBag, 3), f.Server.BlockForTest(foot), "das Fußteil bleibt");

        // Mit allen Rechten geht dasselbe Setzen: Es lag am Land, nicht am Platz
        f.Server.SetBlocks((foot, BlockIds.Air), (foot.Offset(-1, 0, 0), BlockIds.Air));
        f.A.SendChat("/land claim load 1");
        f.A.SendChat("/land claim grant Bert all");
        bert.Wait(0.4);
        bert.Client.SelectSlot(0);
        bert.Client.RequestPlace(foot);
        Assert.Eventually(() => f.Server.BlockForTest(foot.Offset(-1, 0, 0)) == Facings.Make(BlockIds.StrawBagHead, 3), bert.Pump, "jetzt steht er");
    });

    [Test]
    public static void MachinesDoNotEmptyLockedChests() => HuntTests.Run(f =>
    {
        var hopper = f.Feet.Offset(2, 0, 0);
        var chest = hopper.Offset(0, 1, 0);
        f.Server.SetBlocks((chest, BlockIds.Chest));
        Assert.Eventually(() => f.A.World.GetBlock(chest) == BlockIds.Chest, f.Pump, "Truhe");
        f.Server.PutInContainerForTest(chest, 0, new ItemStack(ItemIds.Stick, 20));
        Reinforce(f, chest);
        ushort padlock = ProtectionItems.PadlockOf(Metal.Iron);
        f.Give(2, padlock);
        f.A.SelectSlot(2);
        f.A.UseBlock(chest, sneak: true);
        Assert.Eventually(() => f.Count(padlock) == 0, f.Pump, "das Schloss hängt");

        f.Server.SetBlocks((hopper, BlockIds.Hopper));
        f.Wait(3);
        Assert.Equal(20, f.Server.ContainerSlotsForTest(chest)[0].Count, "der fremde Trichter zieht nichts heraus");
        f.Server.ReinforceForTest(hopper, "Anna", 25);
        Assert.Eventually(() => f.Server.ContainerSlotsForTest(chest)[0].Count < 20, f.Pump, "Annas eigener schon");
    });

    [Test]
    public static void BombsAndBulletsHurtOthersOnlyWithPvp() => HuntTests.Run(f =>
    {
        var at = new Vec3d(f.Feet.X + 0.5, f.Feet.Y, f.Feet.Z + 0.5);
        f.A.SendMove(at, 0, 0);
        using var bert = new Other(f);
        bert.Client.SendMove(at + new Vec3d(3, 0, 0), 0, 0);
        Assert.Eventually(() => (f.Server.PositionForTest("Bert")!.Value - at).Length is > 2.9 and < 3.1, bert.Pump, "Bert steht gegenüber");
        f.Server.NoSpreadForTest = true;
        f.A.SendChat("/wetter klar");
        f.Server.RunCommand("pvp aus");

        var spot = f.Feet.Offset(1, 0, 2);
        f.Server.SetBlocks((spot, Bombs.Block(BombKind.Stone)));
        float anna = f.Server.HealthForTest("Anna"), other = f.Server.HealthForTest("Bert");
        f.Server.LightBombForTest(spot, 0.3, "Bert");
        Assert.Eventually(() => f.Server.BlockForTest(spot) == BlockIds.Air, bert.Pump, "die Bombe geht hoch");
        bert.Wait(0.3);
        Assert.True(f.Server.HealthForTest("Anna") >= anna, "Berts Bombe verletzt Anna nicht");
        Assert.True(f.Server.HealthForTest("Bert") < other, "ihn selbst schon");

        f.Server.SetBlocks((f.Feet.Offset(0, -1, 0), BlockIds.Stone), (f.Feet.Offset(3, -1, 0), BlockIds.Stone));
        f.A.SendMove(at, 0, 0);
        bert.Client.SendMove(at + new Vec3d(3, 0, 0), 0, 0);
        f.Server.SetHealthForTest("Bert", 15);
        Fire();
        Assert.Equal(15f, f.Server.HealthForTest("Bert"), "bei /pvp aus trifft keine Kugel");
        f.Server.RunCommand("pvp an");
        Fire();
        Assert.True(f.Server.HealthForTest("Bert") < 15, "bei /pvp an verletzt sie");

        void Fire()
        {
            f.Server.SetSlotForTest("Anna", 0, Hunting.WithLoad(new ItemStack(ItemIds.FlintRifle, 1), ItemIds.LeadBall, 1));
            Assert.Eventually(() => Hunting.Loaded(f.A.Inventory[0]).Count == 1, bert.Pump, "geladen");
            f.A.SelectSlot(0);
            bert.Wait(0.2);
            f.A.Gun(GunAct.Fire, HuntTests.East, -0.05);
            Assert.Eventually(() => Hunting.Loaded(f.A.Inventory[0]).Count == 0, bert.Pump, "abgefeuert");
            bert.Wait(0.8);
        }
    });

    [Test]
    public static void SnowIsNotShovelledOntoClaimedLand() => HuntTests.Run(f =>
    {
        ClaimBox(f); // bis Füße + 4 nach Osten
        var at = new Vec3d(f.Feet.X + 7.5, f.Feet.Y, f.Feet.Z + 0.5);
        using var bert = new Other(f);
        var snow = f.Feet.Offset(5, 0, 0);
        f.Server.SetBlocks((f.Feet.Offset(5, -1, 0), BlockIds.Stone), (f.Feet.Offset(4, -1, 0), BlockIds.Stone), (snow, SnowLayers.Block(2)));
        bert.Client.SendMove(at, (float)(System.Math.PI / 2), 0); // er schiebt nach Westen, also aufs Land
        Assert.Eventually(() => (f.Server.PositionForTest("Bert")!.Value - at).Length < 0.2 && SnowLayers.Is(bert.Client.World.GetBlock(snow)), bert.Pump, "Bert steht am Schnee");
        f.Server.SetSlotForTest("Bert", 0, new ItemStack(WeatherPack.Shovel, 1));
        Assert.Eventually(() => bert.Client.Inventory[0].Id == WeatherPack.Shovel, bert.Pump, "mit Schaufel");
        bert.Client.SelectSlot(0);
        bert.Client.UseBlock(snow);
        bert.Wait(0.6);
        Assert.Equal(BlockIds.Air, f.Server.BlockForTest(snow.Offset(-1, 0, 0)), "nichts landet auf Annas Land");

        // Mit allen Rechten geht derselbe Stoß: Es lag am Land, nicht am Schnee (neben das Land darf der erste ausweichen)
        f.Server.SetBlocks((snow, SnowLayers.Block(2)), (snow.Offset(0, 0, 1), BlockIds.Air), (snow.Offset(0, 0, -1), BlockIds.Air));
        Assert.Eventually(() => SnowLayers.Is(bert.Client.World.GetBlock(snow)), bert.Pump, "wieder Schnee");
        f.A.SendChat("/land claim load 1");
        f.A.SendChat("/land claim grant Bert all");
        bert.Wait(0.4);
        bert.Client.UseBlock(snow);
        Assert.Eventually(() => SnowLayers.Is(f.Server.BlockForTest(snow.Offset(-1, 0, 0))), bert.Pump, "jetzt schiebt er");
    });

    // ---------------- Spieler gegen Spieler ----------------

    [Test]
    public static void PlayersCanHitEachOtherUnlessTurnedOff() => HuntTests.Run(f =>
    {
        var at = new Vec3d(f.Feet.X + 0.5, f.Feet.Y, f.Feet.Z + 0.5);
        f.A.SendMove(at, 0, 0);
        using var bert = new Other(f);
        bert.Client.SendMove(at + new Vec3d(1.5, 0, 0), (float)(System.Math.PI / 2), 0);
        Assert.Eventually(() => (f.Server.PositionForTest("Bert")!.Value - at).Length is > 1.4 and < 1.6, bert.Pump, "Bert steht daneben");
        float anna = f.Server.HealthForTest("Anna");
        bert.Client.Attack(-f.A.PlayerId);
        Assert.Eventually(() => f.Server.HealthForTest("Anna") < anna, bert.Pump, "der Hieb trifft");

        f.Give(0, ItemIds.SimpleBow);
        f.Give(1, ItemIds.FlintArrow, 3);
        f.A.SelectSlot(0);
        float before = f.Server.HealthForTest("Bert");
        f.Shoot(HuntTests.East, 0.02, 1.2);
        Assert.Eventually(() => f.Server.HealthForTest("Bert") < before, bert.Pump, "auch der Pfeil trifft");

        f.Server.RunCommand("pvp aus");
        bert.Wait(1.2);
        float now = f.Server.HealthForTest("Anna"), bertNow = f.Server.HealthForTest("Bert");
        bert.Client.Attack(-f.A.PlayerId);
        f.Shoot(HuntTests.East, 0.02, 1.2);
        bert.Wait(0.8);
        Assert.True(f.Server.HealthForTest("Anna") >= now && f.Server.HealthForTest("Bert") >= bertNow, "abgeschaltet trifft nichts mehr");
    });

    // ---------------- Dinge ----------------

    [Test]
    public static void PadlocksAndNailsAreForgedAndReinforce()
    {
        foreach (ushort id in ProtectionItems.Padlocks.Concat(ProtectionItems.ExtraNails))
        {
            Assert.True(ItemRegistry.Exists(id), $"es gibt {id}");
            Assert.True(Forging.All.Any(r => r.Output.Id == id), $"am Amboss: {ItemRegistry.Get(id).Name}");
        }
        (ushort Item, int Strength)[] table =
        [
            (ItemIds.StoneChunk, 50), (Gold, 25), (ProtectionItems.NailsOf(Metal.Silver), 100), (ProtectionItems.NailsOf(Metal.BlackBronze), 400),
            (ProtectionItems.NailsOf(Metal.MeteoricIron), 1000), (ItemIds.Stick, 0),
        ];
        foreach (var (item, strength) in table) Assert.Equal(strength, ProtectionItems.StrengthOf(item), $"Stärke {item}");
    }
}
