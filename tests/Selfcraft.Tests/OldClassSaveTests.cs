using System.Text.Json;
using Selfcraft.Core.Content.Trade;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Spielstände aus der Zeit der Figurenklassen (ausgebaut mit Protokoll 111): Die gespeicherte Klasse wird nicht gelesen, Wächterklinge und
/// Wächterschild (Kennungen 23400 und 23401, gesperrt) fallen beim Laden weg, alles andere bleibt.
/// </summary>
public static class OldClassSaveTests
{
    private const ushort Blade = 23400, Shield = 23401;

    [Test]
    public static void WorldWithClassAndGuardWeaponsStillLoads()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos chest, feet;
            float health;
            using (var g = new BagServerTests.Game(dir))
            {
                g.Fresh();
                feet = g.Feet;
                chest = g.Feet.Offset(2, 0, 0);
                g.Server.SetBlocks([(chest, BlockIds.Chest)]);
                g.Wait(() => g.Block(chest) == BlockIds.Chest && g.A.Stats is not null, "Truhe steht");
                health = g.A.Stats!.MaxHealth;
            }
            Assert.True(!ItemRegistry.Exists(Blade) && !ItemRegistry.Exists(Shield), "die Wächterwaffen gibt es nicht mehr");

            // So hat die Welt mit Klassen gespeichert: ein Wächter mit Klinge und Schild, eine Klinge in der Truhe, ein Schild am Boden, beide im Auktionshaus
            var storage = new WorldStorage(dir);
            var anna = storage.LoadPlayer("Anna")!;
            anna.Slots =
            [
                new() { Slot = 0, Id = Blade, Count = 1 },
                new() { Slot = 1, Id = ItemIds.Stick, Count = 3 },
            ];
            anna.OffHand = new() { Id = Shield, Count = 1 };
            anna.Loose = [new() { Id = Blade, Count = 1 }];
            anna.Health = health + 5; // der Wächter hatte fünf Lebenspunkte mehr
            (anna.Content ??= [])["classes"] = JsonSerializer.SerializeToElement(new { @class = 4, pending = false });
            storage.SavePlayer("Anna", anna);
            storage.SaveContainers([new SavedContainer
            {
                X = chest.X, Y = chest.Y, Z = chest.Z, Kind = (byte)ContainerKind.Chest,
                Slots = [new() { Id = Blade, Count = 1 }, new() { Id = ItemIds.Stick, Count = 2 }],
            }]);
            storage.SaveItems([new SavedItem { X = feet.X + 0.5, Y = feet.Y, Z = feet.Z + 3.5, Id = Shield, Count = 1 }]);
            var house = new AuctionHouse { NextId = 3 };
            house.Auctions.Add(new Auction { Id = 1, Seller = "Anna", Item = Blade, Count = 1, Price = 10, Cut = 1, EndsDay = 99, State = AuctionState.Open });
            house.Auctions.Add(new Auction { Id = 2, Seller = "Anna", Item = Shield, Count = 1, Price = 20, Cut = 2, EndsDay = 99, State = AuctionState.Sold });
            var content = storage.LoadContent();
            content["trade"] = JsonSerializer.SerializeToElement(new { Traders = Array.Empty<object>(), Auctions = house });
            storage.SaveContent(content);

            using (var g = new BagServerTests.Game(dir))
            {
                g.Wait(() => g.A.Inventory[1].Id == ItemIds.Stick && g.A.Stats is not null, "Gepäck da");
                g.Idle();
                Assert.True(g.A.Inventory.Snapshot().All(s => s.Id != Blade && s.Id != Shield) && g.A.OffHand.IsEmpty && g.A.Cursor.IsEmpty, "keine Wächterwaffen am Spieler");
                Assert.Equal(health, g.A.Stats!.MaxHealth, "keine Lebenspunkte mehr aus der Klasse");
                Assert.True(g.A.Stats.Health <= health, "Leben aufs Höchstmaß gekürzt");
                var slots = g.Server.ContainerSlotsForTest(chest);
                Assert.True(slots.Any(s => s.Id == ItemIds.Stick) && slots.All(s => s.Id != Blade), "Truhe: die Stöcke bleiben, die Klinge ist fort");
                Assert.True(g.Lying(Shield).Count == 0, "kein Schild am Boden");
                List<Auction> listed = [];
                g.Server.AuctionForTest(h => listed = [.. h.Auctions]); // geprüft wird hier: ein Fehler im Takt ginge verloren
                Assert.True(listed is [{ Id: 2, Item: TradeIds.Coin, State: AuctionState.Sold, Price: 20, Cut: 2 }], "Offenes fällt weg, das Geld für Verkauftes bleibt abzuholen");
            }
            Assert.True(new WorldStorage(dir).LoadPlayer("Anna")!.Content?.ContainsKey("classes") != true, "die Klasse steht nicht mehr im Spielstand");
        }
        finally
        {
            MechanicsTests.Cleanup(dir);
        }
    }
}
