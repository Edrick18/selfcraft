using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Pause: Allein in der eigenen Welt stehen alle Uhren, sonst keine. Dazu Sicherungen und Rückgriff am laufenden Server.</summary>
public static class PauseTests
{
    private static ServerOptions Options(string dir) => new()
    {
        WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, NetworkAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2,
        Admins = ["Anna"], LocalPlayer = "Anna", SpawnCreatures = false, NaturalWeather = true,
    };

    private static void Run(string dir, Action<GameServer, GameClient, BlockPos, Action> body)
    {
        using var server = new GameServer(Options(dir));
        server.Start();
        using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
        void Pump() => a.Poll(_ => { });
        var feet = a.StartPosition.ToBlockPos();
        Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
        body(server, a, feet, Pump);
    }

    private static void Wait(double seconds, Action pump)
    {
        var until = DateTime.UtcNow.AddSeconds(seconds);
        while (DateTime.UtcNow < until)
        {
            pump();
            Thread.Sleep(10);
        }
    }

    [Test]
    public static void Pause_haelt_alle_Uhren_an() => WorldSafetyTests.InFolder(dir => Run(dir, (server, a, feet, pump) =>
    {
        // ein brennendes Feuer mit Garendem, ein Tier und ein fallender Gegenstand
        var fire = feet.Offset(2, 0, 0);
        server.SetBlocks((fire.Offset(0, -1, 0), BlockIds.Stone), (fire, BlockIds.Campfire));
        for (int slot = 0; slot < 2; slot++) server.PutInContainerForTest(fire, slot, new ItemStack(ItemIds.Firewood, 4));
        server.LightForTest(fire);
        Assert.Eventually(() => server.CampfireLitForTest(fire), pump, "das Feuer brennt");
        server.SpawnAnimalForTest(EntityKind.Pig, 0, a.StartPosition + new Vec3d(3, 1, 3));
        string moving = server.ClocksForTest();
        Wait(0.5, pump);
        Assert.True(server.ClocksForTest() != moving, "ohne Pause läuft die Welt");

        server.WishPause(true);
        Assert.Eventually(() => server.Paused, pump, "angehalten");
        string still = server.ClocksForTest();
        double days = server.TotalDays;
        Wait(2, pump);
        Assert.Equal(still, server.ClocksForTest(), "nach zwei Sekunden Pause ist alles gleich");
        Assert.Equal(days, server.TotalDays, "Tageszeit");

        // Umstellen, Speichern und Reden gehen trotzdem
        a.SendChat("/regel karte aus");
        Assert.Eventually(() => !a.Rules.AllowMap, pump, "die Regel gilt auch in der Pause");
        Assert.Equal<string?>(null, server.SaveOrSayWhy(), "Speichern geht in der Pause");
        Assert.True(server.Paused, "sie steht noch");
        Assert.Equal(still, server.ClocksForTest(), "und hat sich nicht bewegt");

        long tick = Tick(still);
        server.WishPause(false);
        var from = DateTime.UtcNow;
        Assert.Eventually(() => !server.Paused, pump, "weiter");
        Wait(1, pump);
        long later = Tick(server.ClocksForTest());
        double most = (DateTime.UtcNow - from).TotalSeconds * 20 + 5;
        Assert.True(later > tick && later - tick <= most, $"nichts wird nachgeholt: {later - tick} Takte, höchstens {most:0}");
        Assert.True(a.IsConnected, "keine Trennung");
    }));

    private static long Tick(string clocks) => long.Parse(clocks[..clocks.IndexOf(' ')]);

    [Test]
    public static void Geoeffnet_oder_zu_zweit_steht_nichts() => WorldSafetyTests.InFolder(dir => Run(dir, (server, a, feet, pump) =>
    {
        server.WishPause(true);
        Assert.Eventually(() => server.Paused, pump, "allein: angehalten");
        using (var b = GameClient.Connect("127.0.0.1", server.Port, "Bert", TimeSpan.FromSeconds(10)))
        {
            Assert.Eventually(() => !server.Paused, () => { pump(); b.Poll(_ => { }); }, "jemand kommt dazu: weiter");
            string then = server.ClocksForTest();
            Wait(0.3, pump);
            Assert.True(then != server.ClocksForTest(), "die Uhren laufen");
        }
        Assert.Eventually(() => server.Paused, pump, "wieder allein: angehalten");
        server.OpenToNetwork(0);
        Assert.Eventually(() => !server.Paused, pump, "geöffnet: weiter");
        Wait(0.3, pump);
        Assert.True(!server.Paused, "und bleibt es");
    }));

    [Test]
    public static void Eigener_Server_steht_nie() => WorldSafetyTests.InFolder(dir =>
    {
        using var server = new GameServer(new ServerOptions { WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2, SpawnCreatures = false });
        server.Start();
        using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
        server.WishPause(true);
        Wait(0.5, () => a.Poll(_ => { }));
        Assert.True(!server.Paused, "ohne örtlichen Spieler keine Pause");
    });

    [Test]
    public static void Aus_der_Pause_verlassen_speichert_alles() => WorldSafetyTests.InFolder(dir =>
    {
        BlockPos at = default;
        double days = 0;
        Run(dir, (server, a, feet, pump) =>
        {
            at = feet.Offset(1, 0, 1);
            server.SetBlockForTest(at, BlockIds.Stone);
            server.SetSlotForTest("Anna", 3, new ItemStack(ItemIds.Stick, 7));
            server.WishPause(true);
            Assert.Eventually(() => server.Paused, pump, "angehalten");
            days = server.TotalDays;
            Assert.Equal<string?>(null, server.SaveOrSayWhy(), "gespeichert");
        });
        Run(dir, (server, a, feet, pump) =>
        {
            Assert.Eventually(() => a.World.GetBlock(at) == BlockIds.Stone && a.Inventory[3].Id == ItemIds.Stick && a.Inventory[3].Count == 7, pump, "Block und Inventar sind da");
            Assert.True(server.TotalDays >= days && server.TotalDays - days < 0.05, "kein Sprung der Zeit");
        });
    });

    // ---------------- Sicherungen am laufenden Server ----------------

    [Test]
    public static void Server_sichert_beim_Oeffnen_und_haelt_die_Welt_fest() => WorldSafetyTests.InFolder(dir =>
    {
        Run(dir, (server, _, _, _) =>
        {
            Assert.Equal(0, WorldBackups.List(dir).Count, "eine neue Welt braucht noch keine");
            WorldSafetyTests.Throws<WorldBusyException>(() => new GameServer(Options(dir)).Start(), "zweimal öffnen");
            WorldSafetyTests.Throws<WorldBusyException>(() => WorldEntry.MustBeFree(dir), "verwalten geht jetzt nicht");
        });
        WorldEntry.MustBeFree(dir);
        Run(dir, (server, _, _, pump) =>
        {
            Assert.Eventually(() => WorldBackups.List(dir).Count == 1, pump, "Sicherung beim Öffnen");
            Assert.Equal(BackupReason.Opened, WorldBackups.List(dir)[0].Reason, "Grund");
            var made = server.BackupNow();
            Assert.True(made is { Reason: BackupReason.Asked, Files: > 5 }, "auf Wunsch");
        });
        Run(dir, (_, _, _, pump) =>
        {
            Wait(1, pump);
            Assert.Equal(2, WorldBackups.List(dir).Count, "eben gesichert: nicht gleich noch einmal");
        });
    });

    [Test]
    public static void Server_sichert_in_langen_Sitzungen_aber_nicht_in_der_Pause() => WorldSafetyTests.InFolder(dir =>
    {
        using var server = new GameServer(new ServerOptions
        {
            WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2, LocalPlayer = "Anna", SpawnCreatures = false,
            AutosaveInterval = TimeSpan.FromSeconds(0.3), BackupInterval = TimeSpan.FromSeconds(1), Backups = 3,
        });
        server.Start();
        using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
        void Pump() => a.Poll(_ => { });
        Assert.Eventually(() => WorldBackups.List(dir).Count >= 2, Pump, "ab und zu eine");
        Wait(4, Pump);
        Assert.Eventually(() => WorldBackups.List(dir).Count <= 3, Pump, "nie mehr als eingestellt");
        server.WishPause(true);
        Assert.Eventually(() => server.Paused, Pump, "angehalten");
        Wait(1, Pump); // eine angefangene darf fertig werden
        string last = WorldBackups.List(dir)[0].Name;
        Wait(2.5, Pump);
        Assert.Equal(last, WorldBackups.List(dir)[0].Name, "in der Pause keine");
    });

    /// <summary>Wie nach einem Stromausfall: Unter dem Namen steht eine neue Datei voller Nullen. Hineinschreiben träfe über den harten Link auch die Sicherung.</summary>
    private static void Spoil(string path)
    {
        File.Delete(path);
        File.WriteAllBytes(path, new byte[50]);
    }

    [Test]
    public static void Kaputter_Chunk_und_kaputte_Kisten_im_Spiel() => WorldSafetyTests.InFolder(dir =>
    {
        BlockPos chest = default;
        Run(dir, (server, a, feet, pump) =>
        {
            chest = feet.Offset(2, 0, 0);
            server.SetBlockForTest(chest, BlockIds.Chest);
            server.PutInContainerForTest(chest, 0, new ItemStack(ItemIds.Stick, 9));
            Assert.Eventually(() => a.World.GetBlock(chest) == BlockIds.Chest, pump, "die Kiste ist gesetzt");
            Assert.True(server.BackupNow() is not null, "gesichert");
        });
        var pos = chest.Chunk;
        Spoil(Path.Combine(dir, "chunks", $"{pos.X}.{pos.Y}.{pos.Z}.chunk"));
        File.WriteAllText(Path.Combine(dir, "containers.json"), "");
        Run(dir, (server, a, feet, pump) =>
        {
            Assert.Eventually(() => a.World.GetBlock(chest) == BlockIds.Chest, pump, "die Kiste steht");
            Assert.Equal(9, server.ContainerSlotsForTest(chest)[0].Count, "ihr Inhalt auch");
            Assert.Equal(2, server.StorageNotes.Length, "beides ist gemeldet");
        });

        // ohne Sicherung entsteht der Chunk neu: Die Kiste ist weg, ihr Inhalt liegt da
        Directory.Delete(Path.Combine(dir, WorldFiles.Backups), true);
        Spoil(Path.Combine(dir, "chunks", $"{pos.X}.{pos.Y}.{pos.Z}.chunk"));
        Run(dir, (server, a, feet, pump) =>
        {
            Assert.Eventually(() => a.Entities.Values.Any(e => e.ItemId == ItemIds.Stick && e.Count == 9)
                || Enumerable.Range(0, Inventory.HotbarSize).Any(i => a.Inventory[i].Id == ItemIds.Stick), pump, "die Stöcke sind nicht verloren");
        });
    });

    [Test]
    public static void Absturz_des_Spiels_kostet_nur_das_Letzte() => WorldSafetyTests.InFolder(dir =>
    {
        BlockPos at = default;
        using (var server = new GameServer(Options(dir)))
        {
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            at = a.StartPosition.ToBlockPos().Offset(1, 0, 1);
            Assert.Eventually(() => a.World.HasChunk(at.Chunk), () => a.Poll(_ => { }), "Chunk");
            server.SetBlockForTest(at, BlockIds.Stone);
            Assert.Equal<string?>(null, server.SaveOrSayWhy(), "gespeichert");
            server.SetBlockForTest(at, BlockIds.Dirt);
            server.CrashForTest();
        }
        Run(dir, (server, a, _, pump) =>
        {
            Assert.Eventually(() => a.World.GetBlock(at) == BlockIds.Stone, pump, "der gespeicherte Stand");
            Assert.Equal(0, server.StorageNotes.Length, "nichts ist beschädigt");
        });
    });
}
