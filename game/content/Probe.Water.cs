using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

// Paket Water (4): Probelauf (Dateien „Probe…“ bleiben bei den Übersetzungen außen vor)

namespace Selfcraft.Game
{
    public partial class Probe
    {
        partial void WaterSteps(List<(string Step, Func<GameSession, Task> Run)> steps) => steps.Add(("Kanne", CanLook));

        /// <summary>Gießkanne: am Wasser füllen, aufs Feld gießen, ein Lagerfeuer… die Bilder in der Hand, im Gepäck und am Boden.</summary>
        private async Task CanLook(GameSession s)
        {
            var server = s.Server!;
            int first = ContentPacks.Of(ContentId.Water).FirstProbe;
            async Task Hand(ItemStack stack)
            {
                server.SetSlotForTest("Probe", 0, stack);
                await Until(() => s.Client.Inventory[0] == stack, 3, "in der Hand: " + (stack.IsEmpty ? "nichts" : ItemRegistry.Get(stack.Id).Name));
                await Seconds(0.3);
            }

            s.SetInventoryOpen(false);
            server.ClearInventoryForTest("Probe");
            s.Client.SendChat("/heilen");
            s.Client.SendChat("/wetter klar");
            s.Client.SendChat("/zeit 11");
            var feet = s.Player.WorldPosition.ToBlockPos().Offset(40, 0, 0); // weit genug von der Werkstatt des Pakets Tools, sonst läuft deren Wasser herein
            s.Player.Body.Position = Spot(feet, 0, 2, 0);
            server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
            var b = new Dictionary<BlockPos, ushort>();
            for (int x = -8; x <= 8; x++)
            for (int z = -8; z <= 4; z++)
            {
                b[feet.Offset(x, -2, z)] = BlockIds.Granite;
                b[feet.Offset(x, -1, z)] = BlockIds.Planks;
                for (int y = 0; y <= 5; y++) b[feet.Offset(x, y, z)] = BlockIds.Air;
            }
            var water = feet.Offset(-3, -1, -3);
            b[water] = BlockIds.Water;
            var field = feet.Offset(1, -1, -3);
            for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++) b[field.Offset(x, 0, z)] = BlockIds.Farmland;
            server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
            await Until(() => s.Client.World.GetBlock(field) == BlockIds.Farmland, 10, "Acker und Wasser");
            s.Player.Body.Position = Spot(feet, 0, 0, 0);
            foreach (var (p, id) in b) if (id == BlockIds.Farmland) server.SetMoistureForTest(p, 0);
            await Seconds(1);
            s.Client.SelectSlot(0);

            LookFrom(s, Spot(feet, -3, 0, -1), Spot(feet, -3, -0.5, -3));
            await Hand(new ItemStack(WaterCans.Empty, 1));
            Shot($"{first}_01_leere_kanne");
            RightMouse(true);
            await Seconds(0.08);
            RightMouse(false);
            await Until(() => s.Client.Inventory[0].Id == WaterCans.Full, 3, "gefüllt");

            LookFrom(s, Spot(feet, 1, 0, -1), Spot(feet, 1, -0.1, -3));
            await Seconds(0.3);
            RightMouse(true);
            await Seconds(3);
            RightMouse(false);
            await Seconds(0.6);
            if (server.SoilDetailsAt(field) is not { Moisture: > 0.9 }) Fail("Das Feld ist nicht nass geworden");
            if (s.Client.Inventory[0] is not { Id: WaterCans.Full } rest || rest.Data >= WaterCans.FullTenths) Fail("Es wurde nichts verbraucht");
            Shot($"{first}_02_gegossen");

            server.ClearInventoryForTest("Probe");
            server.SetSlotForTest("Probe", 0, new ItemStack(WaterCans.Raw, 1));
            server.SetSlotForTest("Probe", 1, new ItemStack(WaterCans.Empty, 1));
            server.SetSlotForTest("Probe", 2, WaterCans.Poured(WaterCans.Filled(), 120));
            await Until(() => s.Client.Inventory[2].Id == WaterCans.Full, 3, "Kannen im Gepäck");
            s.SetInventoryOpen(true);
            await Seconds(0.8);
            s.InventoryScreen.ProbeMouse = s.InventoryScreen.InventorySlotCenterForProbe(2);
            await Seconds(0.4);
            if (!s.InventoryScreen.TooltipForProbe.Contains("20 s")) Fail($"Kurztext der Kanne: {s.InventoryScreen.TooltipForProbe}");
            Shot($"{first}_03_gepaeck");
            s.InventoryScreen.ProbeMouse = null;
            s.SetInventoryOpen(false);

            // am Boden
            LookFrom(s, Spot(feet, 0, 0, 1), Spot(feet, 0, 0, -1));
            var at = feet.Offset(0, -1, -1);
            for (int i = 0; i < 2; i++)
            {
                LookFrom(s, Spot(feet, i, 0, 0.8), Spot(feet, i, -0.4, -1));
                await Hand(new ItemStack(i == 0 ? WaterCans.Raw : WaterCans.Empty, 1));
                Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Key.Shift, Keycode = Key.Shift, Pressed = true, ShiftPressed = true });
                await Seconds(0.2);
                RightMouse(true);
                await Seconds(0.08);
                RightMouse(false);
                await Seconds(0.2);
                Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Key.Shift, Keycode = Key.Shift, Pressed = false });
                await Until(() => GroundPiles.IsPlace(s.Client.World.GetBlock(at.Offset(i, 1, 0))), 3, "Kanne steht am Boden");
            }
            await Hand(ItemStack.Empty);
            s.Hud.Visible = false;
            await Closeup(s, () => (s.Renderer.ToLocal(Spot(feet, 0.5, 1.1, 0.6)), s.Renderer.ToLocal(Spot(feet, 0.5, 0.1, -1))), $"{first}_04_kannen_am_boden", 45, 0.4);
            s.Hud.Visible = true;
            server.ClearInventoryForTest("Probe");
        }
    }
}
