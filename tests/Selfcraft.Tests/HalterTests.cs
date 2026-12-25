using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Bronzezeit: Halfter, Führen und das Rind als neue Art.</summary>
public static class HalterTests
{
    [Test]
    public static void OnlyGrownHoofedAnimalsPullAndTheOxIsTheStrongest()
    {
        int cow = Draft.Strength(EntityKind.Cattle, Livestock.Female), bull = Draft.Strength(EntityKind.Cattle, Livestock.Male);
        Assert.True(bull > cow && cow > 0, $"Stier vor Kuh ({bull}, {cow})");
        foreach (var kind in new[] { EntityKind.Goat, EntityKind.Sheep, EntityKind.Pig })
            Assert.True(Draft.Strength(kind, Livestock.Male) is > 0 and var n && n < cow, $"{kind} zieht, aber schwächer");
        Assert.True(Draft.Strength(EntityKind.Cattle, Livestock.BabyFemale) == 0 && Draft.Strength(EntityKind.Wolf, Livestock.Male) == 0
            && Draft.Strength(EntityKind.Deer, Livestock.Male) == 0, "Kalb, Wolf und Hirsch ziehen nicht");
        // Steinmühle und Pumpe schafft das Rind, für das Hammerwerk braucht es den Stier oder ein zweites Tier
        Assert.True(cow >= Mechanics.Demand(BlockIds.Millstone) && cow >= Mechanics.Demand(BlockIds.Pump), "eine Kuh treibt die Mühle");
        Assert.Equal("Stier", Livestock.Name(EntityKind.Cattle, Livestock.Male), "Name");
        var rng = new Random(3);
        for (int i = 0; i < 100; i++)
        {
            var herd = Livestock.Herd(EntityKind.Cattle, rng);
            Assert.True(herd.Count(v => v == Livestock.Male) == 1 && herd.Count(v => v == Livestock.Female) is >= 1 and <= 3 && herd.Count(Livestock.IsYoung) <= 2, "Herde mit Stier, Kühen, Kälbern");
        }
    }

    [Test]
    public static void HalterGoesOnLeadsAndComesOffAgain()
    {
        string dir = MechanicsTests.TempDir();
        ServerOptions Options() => new()
        {
            WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false,
        };
        try
        {
            Vec3d left;
            using (var server = new GameServer(Options()))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                var said = new List<string>();
                void Pump() => a.Poll(e => { if (e is ClientEvent.Chat c) said.Add(c.Text); });
                void Until(Func<bool> done, string what) => Assert.Eventually(done, Pump, what, 20000);
                var feet = a.StartPosition.ToBlockPos();
                Until(() => a.World.HasChunk(feet.Chunk) && server.PositionForTest("Anna") is not null, "Chunk");
                var blocks = new List<(BlockPos, ushort)>();
                for (int dz = -5; dz <= 5; dz++)
                for (int dx = -4; dx <= 14; dx++)
                {
                    bool wall = dz is -5 or 5 || dx is -4 or 14;
                    blocks.Add((feet.Offset(dx, -1, dz), BlockIds.Stone));
                    for (int dy = 0; dy <= 3; dy++) blocks.Add((feet.Offset(dx, dy, dz), wall && dy < 2 ? BlockIds.Stone : BlockIds.Air));
                }
                server.SetBlocks([.. blocks]);
                Until(() => a.World.GetBlock(feet.Offset(13, 0, 4)) == BlockIds.Air, "Boden");
                Vec3d At(double dx) => new(feet.X + 0.5 + dx, feet.Y, feet.Z + 0.5);
                HarnessMsg? Seen(int id) => a.Entities.GetValueOrDefault(id)?.Harness;

                server.SetSlotForTest("Anna", 0, new ItemStack(ItemIds.Halter, 2));
                a.SelectSlot(0);
                Until(() => a.Inventory[0].Count == 2, "Halfter in der Hand");

                // Wild und jung geht nicht
                int wild = server.SpawnAnimalForTest(EntityKind.Cattle, Livestock.Female, At(2));
                int calf = server.SpawnAnimalForTest(EntityKind.Cattle, Livestock.BabyFemale, At(-2), 3);
                Until(() => a.Entities.ContainsKey(wild) && a.Entities.ContainsKey(calf), "Tiere da");
                a.UseEntity(wild);
                Until(() => said.Any(t => t.Contains("noch wild")), "wildes Tier lehnt ab");
                a.UseEntity(calf);
                Until(() => said.Any(t => t.Contains("zu klein")), "Kalb ist zu klein");
                Assert.True(server.DraftForTest(wild) is { Harnessed: false } && a.Inventory[0].Count == 2, "kein Halfter verbraucht");
                server.RemoveCreatureForTest(wild);
                server.RemoveCreatureForTest(calf);

                // Zahm: anlegen, dann folgt es am Seil
                int cow = server.SpawnAnimalForTest(EntityKind.Cattle, Livestock.Female, At(2), 3);
                Until(() => a.Entities.ContainsKey(cow), "Kuh da");
                a.UseEntity(cow);
                Until(() => Seen(cow) is { On: true } h && h.LedBy == a.PlayerId && a.Inventory[0].Count == 1, "Halfter sitzt, Anna führt");
                a.SendMove(At(10), 0, 0);
                Until(() => server.DraftForTest(cow) is { } d && System.Math.Abs(d.At.X - At(10).X) < Draft.LeadFollow + 1, "die Kuh kommt nach");

                // Neu gemeldet (anderes Gewicht): Das Spiel weiß weiter vom Halfter
                Until(() => Seen(cow) is { On: true }, "Halfter bleibt gemeldet");

                // Rechtsklick lässt sie stehen, der nächste nimmt sie wieder mit
                server.SetSlotForTest("Anna", 0, default);
                a.UseEntity(cow);
                Until(() => Seen(cow) is { LedBy: 0 }, "steht frei, das Halfter bleibt dran");
                a.UseEntity(cow);
                Until(() => Seen(cow) is { LedBy: > 0 }, "wieder am Seil");

                // Zu weit weg: Das Seil rutscht aus der Hand
                server.MoveAnimalForTest(cow, At(-3));
                Until(() => Seen(cow) is { LedBy: 0 }, "Seil rutscht aus der Hand");
                left = server.DraftForTest(cow)!.Value.At;
            }

            // Nach dem Laden trägt sie das Halfter noch, führt aber niemand
            using (var server = new GameServer(Options()))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                ClientEntity? cow = null;
                Assert.Eventually(() => (cow = a.Entities.Values.FirstOrDefault(e => e.Kind == EntityKind.Cattle)) is { Harness: { On: true, LedBy: 0 } }, Pump, "Halfter gespeichert", 20000);
                server.MoveAnimalForTest(cow!.Id, server.PositionForTest("Anna")!.Value);
                server.SetSlotForTest("Anna", 0, default);
                a.SelectSlot(0);
                Assert.Eventually(() => a.Inventory[0].IsEmpty, Pump, "Hand leer", 20000);
                a.UseEntity(cow.Id, shift: true);
                Assert.Eventually(() => a.Entities.GetValueOrDefault(cow.Id) is { Harness: null } && Enumerable.Range(0, a.Inventory.Size).Any(i => a.Inventory[i].Id == ItemIds.Halter), Pump, "Umschalt nimmt es ab, es liegt im Rucksack", 20000);
            }
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }
}
