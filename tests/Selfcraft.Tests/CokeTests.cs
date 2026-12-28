using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Hochofen-Weg B, Teil 1: Feuerziegelmauer, Koksofen und Koks.</summary>
public static class CokeTests
{
    /// <summary>
    /// Der Koksofen ist ein hohler Würfel aus 26 Feuerziegelmauern mit der Tür mitten in einer Seite. Erst geschlossen lässt er sich
    /// anzünden; 64 Steinkohle werden zu 48 Koks (wie in Vintage Story), danach geht er aus. Rauch steigt oben aus der Mitte.
    /// </summary>
    [Test]
    public static void CokeOvenTurnsCoalIntoCoke()
    {
        // Regeln und Rezepte
        Assert.Equal(1340.0, Heat.FuelTemperature(ItemIds.Coke), "Koks brennt mit 1340 °C");
        Assert.Equal(40.0, FireRules.FuelSeconds(ItemIds.Coke), "Koks brennt 40 s");
        Assert.True(FireRules.IsBlastFuel(ItemIds.Coke), "Koks taugt für den Hochofen");
        Assert.True(Recipes.All.Any(r => r.Output.Id == BlockIds.FireBrickWall && r.Output.Count == 4 && r.Inputs.Count(i => i == ItemIds.FireBrick) == 8),
            "Feuerziegelmauer aus 8 Feuerziegeln, vier Stück");
        Assert.True(!Recipes.All.Any(r => r.Output.Id == BlockIds.CokeOvenDoor) && Forging.All.Any(r => r.Output.Id == BlockIds.CokeOvenDoor && r.Metal == Metal.Iron),
            "Koksofentür am Amboss aus Eisen");
        Assert.True(ContainerRules.Accepts(ContainerKind.CokeOven, ContainerRules.FuelSlot, ItemIds.Coal)
                    && ContainerRules.Accepts(ContainerKind.CokeOven, ContainerRules.FuelSlot, ItemIds.Lignite)
                    && !ContainerRules.Accepts(ContainerKind.CokeOven, ContainerRules.FuelSlot, ItemIds.Charcoal)
                    && !ContainerRules.Accepts(ContainerKind.CokeOven, ContainerRules.FuelSlot, ItemIds.Anthracite)
                    && !ContainerRules.Accepts(ContainerKind.CokeOven, ContainerRules.CokeSlot, ItemIds.Coal), "nur Steinkohle und Braunkohle hinein, Koks nur heraus");
        Assert.True(ItemCatalog.Processes().Any(p => p.Station == ContainerKind.CokeOven && p.Output == ItemIds.Coke), "im Nachschlagewerk");

        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback,
                ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false, QuickIgnite = true, FireSpeed = 10,
            });
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");

            // Würfel östlich vom Spieler: Mitte zwei Blöcke weit, die Tür in der Westseite zum Spieler hin
            var center = feet.Offset(3, 1, 0);
            var door = center.Offset(-1, 0, 0);
            var cells = new List<BlockPos>();
            for (int dy = -1; dy <= 1; dy++)
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
                if (dx != 0 || dy != 0 || dz != 0) cells.Add(center.Offset(dx, dy, dz));
            var walls = cells.Where(p => p != door).ToList();
            Assert.Equal(25, walls.Count, "25 Mauern und die Tür");

            server.SetBlocks([(center, BlockIds.Air), (door, BlockIds.CokeOvenDoor), .. walls.Skip(1).Select(p => (p, BlockIds.FireBrickWall))]);
            Assert.Eventually(() => server.FurnaceInfoForTest(door) is { } t && t.Contains("fehlt eine Feuerziegelmauer"), Pump, "eine Mauer fehlt noch");

            // Offen lässt er sich nicht anzünden
            server.PutInContainerForTest(door, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 64));
            a.SendChat("/gib fire_drill 1");
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.FireDrill) == 1, Pump, "Feuerbohrer bekommen");
            a.SelectSlot(Array.FindIndex(a.Inventory.Snapshot(), s => s.Id == ItemIds.FireDrill));
            Pump();
            a.Ignite(door, false);
            a.Ignite(door, true);
            for (int i = 0; i < 20; i++) { Pump(); Thread.Sleep(10); }
            Assert.True(a.World.GetBlock(door) == BlockIds.CokeOvenDoor, "nicht geschlossen: geht nicht an");

            server.SetBlocks((walls[0], BlockIds.FireBrickWall));
            Assert.Eventually(() => server.FurnaceInfoForTest(door) is { } t && t.Contains("64 Steinkohle geben 48 Koks"), Pump, "geschlossen und gefüllt");
            a.Ignite(door, false);
            a.Ignite(door, true);
            Assert.Eventually(() => a.World.GetBlock(door) == BlockIds.CokeOvenDoorLit, Pump, "Koksofen brennt");
            Assert.True(BlockRegistry.Get(BlockIds.CokeOvenDoorLit).LightEmission > 0, "die Tür glüht");

            // Rauch oben aus der Mitte (eine Lage über der Tür, einen Block nach innen)
            var smoke = Flames.CokeOvenSmoke(a.World.GetBlock, door);
            Assert.True(smoke is { Look: FireLook.Smoke, X: 24, Y: 32, Z: 8, Smoke: true }, $"Rauch über der Mitte ({smoke})");
            Assert.True(Flames.CokeOvenSmoke(a.World.GetBlock, walls[3]) is null, "Mauern rauchen nicht");

            // 12 Spielstunden abwarten wäre zu lang: heiß und fast fertig setzen
            Assert.Eventually(() => server.FurnaceInfoForTest(door) is { } t && t.Contains("verkoken"), Pump, "verkokt");
            server.SetCokeOvenForTest(door, 1150, 0.995);
            Assert.Eventually(() => a.World.GetBlock(door) == BlockIds.CokeOvenDoor, Pump, "fertig und aus", timeoutMs: 20000);
            a.UseBlock(door);
            Assert.Eventually(() => a.Container is { Kind: ContainerKind.CokeOven }, Pump, "Tür öffnet den Koksofen");
            Assert.True(a.Container!.Slots[ContainerRules.CokeSlot] is { Id: ItemIds.Coke, Count: 48 } && a.Container.Slots[ContainerRules.FuelSlot].IsEmpty,
                "64 Steinkohle wurden 48 Koks");
            a.CloseInventory();

            // Braunkohle gibt die Hälfte: 22 geben 10 Koks, 2 bleiben übrig
            server.PutInContainerForTest(door, ContainerRules.FuelSlot, new ItemStack(ItemIds.Lignite, 22));
            Assert.Eventually(() => server.FurnaceInfoForTest(door) is { } t && t.Contains("20 Braunkohle geben 10 Koks"), Pump, "mit Braunkohle gefüllt");
            a.Ignite(door, false);
            a.Ignite(door, true);
            Assert.Eventually(() => a.World.GetBlock(door) == BlockIds.CokeOvenDoorLit, Pump, "wieder an");
            server.SetCokeOvenForTest(door, 1090, 0.995);
            Assert.Eventually(() => a.World.GetBlock(door) == BlockIds.CokeOvenDoor, Pump, "wieder fertig", timeoutMs: 20000);
            a.UseBlock(door);
            Assert.Eventually(() => a.Container is { Kind: ContainerKind.CokeOven } c && c.Slots[ContainerRules.CokeSlot].Count == 58, Pump, "10 Koks dazu");
            Assert.True(a.Container!.Slots[ContainerRules.FuelSlot] is { Id: ItemIds.Lignite, Count: 2 }, "2 Braunkohle bleiben (keine volle Lage)");
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }

    /// <summary>
    /// Der Koksofen brennt weiter, solange nach einem Brand eine volle Lage Kohle da ist und Koks Platz hat. Was während des Brands
    /// dazukommt, zählt erst für den nächsten und wirft die Zeit nicht zurück; herausgenommene Kohle fehlt dem laufenden Brand. Ein
    /// langer Zeitschritt (im Schlaf) reicht über das Ende eines Brands hinaus.
    /// </summary>
    [Test]
    public static void CokeOvenKeepsBurningWhileCoalIsLeft()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback,
                ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false, QuickIgnite = true, FireSpeed = 1,
            });
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            var center = feet.Offset(3, 1, 0);
            var door = center.Offset(-1, 0, 0);
            var blocks = new List<(BlockPos, ushort)>();
            for (int dy = -1; dy <= 1; dy++)
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                var p = center.Offset(dx, dy, dz);
                blocks.Add((p, p == center ? BlockIds.Air : p == door ? BlockIds.CokeOvenDoor : BlockIds.FireBrickWall));
            }
            server.SetBlocks([.. blocks]);
            a.SendChat("/gib fire_drill 1");
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.FireDrill) == 1, Pump, "Feuerbohrer bekommen");
            a.SelectSlot(Array.FindIndex(a.Inventory.Snapshot(), s => s.Id == ItemIds.FireDrill));
            Pump();

            int Coal() => server.ContainerSlotsForTest(door)[ContainerRules.FuelSlot].Count;
            int Coke() => server.ContainerSlotsForTest(door)[ContainerRules.CokeSlot].Count;
            string Info() => server.FurnaceInfoForTest(door) ?? "";
            void Load(int coal, int coke = 0)
            {
                server.PutInContainerForTest(door, ContainerRules.FuelSlot, coal > 0 ? new ItemStack(ItemIds.Coal, coal) : ItemStack.Empty);
                server.PutInContainerForTest(door, ContainerRules.CokeSlot, coke > 0 ? new ItemStack(ItemIds.Coke, coke) : ItemStack.Empty);
            }
            void Light()
            {
                a.Ignite(door, false);
                a.Ignite(door, true);
                Assert.Eventually(() => a.World.GetBlock(door) == BlockIds.CokeOvenDoorLit, Pump, "Koksofen brennt");
                server.SetFurnaceTemperatureForTest(door, 1150);
            }
            void Ticks() { for (int i = 0; i < 25; i++) { Pump(); Thread.Sleep(10); } }
            bool Burns() { Ticks(); return a.World.GetBlock(door) == BlockIds.CokeOvenDoorLit; }

            // Eine Lage brennt, drei kommen dazu: Die Zeit läuft weiter, und der Brand gilt nur für die erste Lage
            Load(4);
            Light();
            server.SetCokeOvenForTest(door, 1150, 0.6);
            server.PutInContainerForTest(door, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 16));
            Ticks();
            Assert.True(Info().StartsWith("4 Steinkohle verkoken: 6") && Info().Contains("Danach brennen 12 Steinkohle weiter"), $"Kohle nachgelegt: {Info()}");
            server.BurnCokeOvenForTest(door, 0.5);
            Assert.True(Coal() == 12 && Coke() == 3, $"nur die erste Lage ist Koks ({Coal()} Kohle, {Coke()} Koks)");
            Assert.True(Burns(), "der nächste Brand läuft gleich weiter");
            Assert.True(Info().StartsWith("12 Steinkohle verkoken: 1") && Info().Contains("Danach geht er aus"),
                $"der Rest des Zeitschritts gehört dem nächsten Brand: {Info()}");

            // Zwei von drei Lagen heraus: Der Brand gilt für die eine, die Zeit bleibt; wieder hineingelegt zählen sie erst danach
            server.SetCokeOvenForTest(door, 1150, 0.5);
            server.PutInContainerForTest(door, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 5));
            Ticks();
            Assert.True(Info().StartsWith("4 Steinkohle verkoken: 5"), $"Kohle herausgenommen: {Info()}");
            server.PutInContainerForTest(door, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 10));
            Ticks();
            Assert.True(Info().StartsWith("4 Steinkohle verkoken: 5") && Info().Contains("Danach brennen 4 Steinkohle weiter"), $"wieder hineingelegt: {Info()}");
            server.BurnCokeOvenForTest(door, 0.6);
            Assert.True(Coal() == 6 && Coke() == 6, $"eine Lage weniger ({Coal()} Kohle, {Coke()} Koks)");

            // Nach der letzten vollen Lage geht er aus, der Rest bleibt liegen
            Assert.True(Burns(), "6 Kohle sind noch eine Lage");
            server.BurnCokeOvenForTest(door, 1);
            Assert.True(Coal() == 2 && Coke() == 9 && !Burns(), $"unter einer Lage geht er aus ({Coal()} Kohle, {Coke()} Koks)");
            Assert.Equal("Wartet: zu wenig Kohle", Info(), "und sagt warum");

            // Ein einziger langer Zeitschritt über zwei Brände hinweg: Lage für Lage, ohne etwas zu verlieren
            Load(4);
            Light();
            server.PutInContainerForTest(door, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 15));
            server.BurnCokeOvenForTest(door, 1.5);
            Assert.True(Coal() == 11 && Coke() == 3 && Burns(), $"mitten im zweiten Brand ({Coal()} Kohle, {Coke()} Koks)");
            Assert.True(Info().StartsWith("8 Steinkohle verkoken: 5"), $"der zweite Brand ist halb durch: {Info()}");
            server.BurnCokeOvenForTest(door, 30);
            Assert.True(Coal() == 3 && Coke() == 9 && !Burns(), $"auch zu lang wird es nicht mehr als die Kohle ({Coal()} Kohle, {Coke()} Koks)");

            // Kein Platz für Koks: Er geht aus und lässt die Kohle liegen
            int full = ItemRegistry.MaxStack(ItemIds.Coke);
            Load(16, full - Smithing.CokePerBatch(ItemIds.Coal) - 1);
            Light();
            server.BurnCokeOvenForTest(door, 3);
            Assert.True(Coal() == 12 && Coke() == full - 1 && !Burns(), $"Koksfeld voll ({Coal()} Kohle, {Coke()} Koks)");
            Assert.Equal("Wartet: Koksfeld voll", Info(), "und sagt warum");

            // Alles herausgenommen: gleich aus, kein Koks
            Load(8);
            Light();
            server.SetCokeOvenForTest(door, 1150, 0.9);
            server.PutInContainerForTest(door, ContainerRules.FuelSlot, ItemStack.Empty);
            Assert.True(!Burns() && Coke() == 0, "ohne Kohle geht er aus");
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }
}
