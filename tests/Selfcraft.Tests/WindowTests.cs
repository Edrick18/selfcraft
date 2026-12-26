using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Fenster von Blöcken mit Inhalt: was der Server noch unterwegs hat, darf ein geschlossenes Fenster nicht wieder öffnen.</summary>
public static class WindowTests
{
    [Test]
    public static void ClosedWindowStaysClosedWhileUpdatesAreInFlight()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new GameServer(MechanicsTests.Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            var forge = feet.Offset(2, 0, 0);
            server.SetBlocks((forge.Offset(0, -1, 0), BlockIds.Stone), (forge, BlockIds.Forge));
            Assert.Eventually(() => a.World.GetBlock(forge) == BlockIds.Forge, Pump, "aufgestellt");
            server.PutInContainerForTest(forge, ContainerRules.FuelSlot, new ItemStack(ItemIds.Charcoal, 6));
            server.LightForTest(forge);
            a.UseBlock(forge);
            Assert.Eventually(() => a.Container?.Kind == ContainerKind.Forge, Pump, "Fenster offen");

            // nichts abholen: die brennende Esse schickt weiter Meldungen, die beim Schließen noch unterwegs sind
            Thread.Sleep(700);
            a.CloseInventory();
            for (int i = 0; i < 100; i++)
            {
                Pump();
                Assert.True(a.Container is null, "das geschlossene Fenster bleibt zu");
                Thread.Sleep(10);
            }

            // und lässt sich sofort wieder öffnen, auch direkt hinter dem Schließen
            a.CloseInventory();
            a.UseBlock(forge);
            Assert.Eventually(() => a.Container?.Kind == ContainerKind.Forge, Pump, "wieder geöffnet");
        }
        finally { Directory.Delete(dir, true); }
    }
}
