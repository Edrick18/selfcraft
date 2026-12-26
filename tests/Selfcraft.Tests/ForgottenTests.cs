using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Weidetiere, die niemand mehr sieht, machen nach fünf Minuten neuen Platz. Wer eines getroffen hat, findet es so lange wieder, auch weiter weg.</summary>
public static class ForgottenTests
{
    /// <summary>
    /// Anna bleibt 80 Blöcke von einem wilden Schaf weg: Nach fünf Minuten ist es fort. Ein gefüttertes, ein eingesperrtes, ein Wolf und eines, das die ganze
    /// Zeit flieht, sind noch da. War sie zwischendurch in Sichtweite, beginnen die fünf Minuten von vorn.
    /// </summary>
    [Test]
    public static void GrazersOutOfSightMakeRoomAfterFiveMinutes() => Run(f =>
    {
        f.Fence(-30, 0, 5);
        int penned = f.Put(EntityKind.Sheep, -30, 0), tame = f.Put(EntityKind.Sheep, -30, -20, generation: 4), wolf = f.Put(EntityKind.Wolf, -30, 25);
        int seen = f.Put(EntityKind.Goat, -30, 12), runs = f.Put(EntityKind.Deer, -30, -12), wild = f.Put(EntityKind.Sheep, -30, 18);
        double gone = 0;
        for (int t = 0; t < 470 && gone == 0; t++)
        {
            f.Hold(seen, wolf, wild, runs, tame);
            f.Stand(t == 150 ? 30 : 50); // für eine Sekunde kommt sie näher, das zählt für alle
            f.Second(() => f.Server.PanicForTest([(runs, f.At(-60, -12))]));
            if (!f.Lives(wild)) gone = t;
        }
        Assert.True(gone is >= 449 and <= 454, $"150 + 300 s, dann ist es fort: {gone} s");
        Assert.True(!f.Lives(seen), "die Ziege ebenso");
        Assert.True(f.Lives(penned) && f.Lives(tame) && f.Lives(wolf) && f.Lives(runs), "eingesperrt, zahm, Raubtier und auf der Flucht: alle noch da");
    });

    /// <summary>Jeder Treffer gibt ihr fünf Minuten, auch jenseits von 96 Blöcken, wo ein anderes Tier sofort verschwindet.</summary>
    [Test]
    public static void AWoundedAnimalWaitsForItsHunter() => Run(f =>
    {
        int hit = f.Put(EntityKind.Deer, -30, 0), other = f.Put(EntityKind.Deer, -30, 10), bear = f.Put(EntityKind.Bear, -30, 20);
        f.Stand(0);
        f.Server.HitFromAfarForTest("Anna", hit, 1);
        f.Server.HitFromAfarForTest("Anna", bear, 1);
        double lost = 0, hitGone = 0, bearGone = 0;
        for (int t = 1; t < 560 && (hitGone == 0 || bearGone == 0); t++)
        {
            f.Hold(hit, other, bear);
            f.Stand(75); // 105 Blöcke von allen
            if (t == 200) f.Server.HitFromAfarForTest("Anna", hit, 1);
            f.Second();
            if (lost == 0 && !f.Lives(other)) lost = t;
            if (hitGone == 0 && !f.Lives(hit)) hitGone = t;
            if (bearGone == 0 && !f.Lives(bear)) bearGone = t;
        }
        Assert.True(lost is > 0 and <= 3, $"das unverletzte ist gleich fort: {lost} s");
        Assert.True(bearGone is >= 299 and <= 304, $"der Bär nach fünf Minuten: {bearGone} s");
        Assert.True(hitGone is >= 499 and <= 504, $"das Reh fünf Minuten nach dem zweiten Treffer: {hitGone} s");
    });

    // ---------------- Helfer ----------------

    private sealed class Field(GameServer server, BlockPos feet)
    {
        private readonly Dictionary<int, Vec3d> places = [];
        public GameServer Server => server;
        public Vec3d At(double dx, double dz) => new(feet.X + 0.5 + dx, feet.Y, feet.Z + 0.5 + dz);

        public int Put(EntityKind kind, double dx, double dz, int generation = 0)
        {
            int id = server.SpawnAnimalForTest(kind, Livestock.Female, At(dx, dz), generation);
            server.SetFedForTest(id, 0.9);
            places[id] = At(dx, dz);
            return id;
        }

        /// <summary>Setzt sie an ihren Platz zurück, damit der Abstand stimmt.</summary>
        public void Hold(params int[] ids)
        {
            foreach (int id in ids) if (Lives(id)) server.MoveForTest(id, places[id]);
        }

        public void Stand(double dx) => server.WalkForTest("Anna", At(dx, 0));
        public bool Lives(int id) => server.BeastForTest(id) is not null;
        public void Second(Action? half = null)
        {
            for (int i = 0; i < GameServer.TicksPerSecond; i++)
            {
                if (i % 10 == 0) half?.Invoke();
                server.StepForTest();
            }
        }

        public void Fence(int x, int z, int r)
        {
            for (int d = -r; d <= r; d++)
                foreach (var (dx, dz) in new[] { (d, -r), (d, r), (-r, d), (r, d) }) server.FillForTest(feet.Offset(x + dx, 0, z + dz), feet.Offset(x + dx, 0, z + dz), BlockIds.WattleFence);
        }
    }

    private static void Run(Action<Field> body)
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 5, Admins = ["Anna"], SpawnCreatures = true,
                Settings = new WorldSettings { CreatureHostility = CreatureHostility.Passive, GraceDays = 100, HungerSpeed = 0 },
            });
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => new[] { -80, 0, 80 }.All(dx => new[] { -80, 0, 80 }.All(dz => a.World.HasChunk(feet.Offset(dx, 0, dz).Chunk))), () => a.Poll(_ => { }), "Land ringsum", 60000);
            server.HoldForTest(() =>
            {
                server.FillForTest(feet.Offset(-60, -2, -40), feet.Offset(0, -1, 40), BlockIds.Dirt);
                server.FillForTest(feet.Offset(-60, 0, -40), feet.Offset(0, 14, 40), BlockIds.Air);
                body(new Field(server, feet));
            });
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { /* der Server hält vielleicht noch eine Datei */ }
        }
    }
}
