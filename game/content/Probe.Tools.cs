using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

// Paket Tools (3): Probelauf (Dateien „Probe…“ bleiben bei den Übersetzungen außen vor)

namespace Selfcraft.Game
{
    public partial class Probe
    {
        partial void ToolsSteps(List<(string Step, Func<GameSession, Task> Run)> steps) => steps.Add(("Werkzeug", ToolsLook));

        /// <summary>Schere am Laub, Schraubenschlüssel an der Treppe, Schleifrad am Wasserrad, Grunzen, die Bilder im Gepäck und das Lexikon.</summary>
        private async Task ToolsLook(GameSession s)
        {
            var server = s.Server!;
            int first = ContentPacks.Of(ContentId.Tools).FirstProbe;
            async Task Hand(ItemStack stack)
            {
                server.SetSlotForTest("Probe", 0, stack);
                await Until(() => s.Client.Inventory[0] == stack, 3, "in der Hand: " + (stack.IsEmpty ? "nichts" : ItemRegistry.Get(stack.Id).Name));
                await Seconds(0.3);
            }

            s.SetInventoryOpen(false);
            server.ClearInventoryForTest("Probe");
            server.SetOffHandForTest("Probe", ItemStack.Empty);
            s.Client.SendChat("/heilen");
            s.Client.SendChat("/wetter klar");
            s.Client.SendChat("/zeit 11");
            var feet = s.Player.WorldPosition.ToBlockPos();
            server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
            var b = new Dictionary<BlockPos, ushort>();
            for (int x = -10; x <= 10; x++)
            for (int z = -10; z <= 6; z++)
            {
                for (int y = -3; y <= -2; y++) b[feet.Offset(x, y, z)] = BlockIds.Granite;
                b[feet.Offset(x, -1, z)] = BlockIds.Planks;
                for (int y = 0; y <= 6; y++) b[feet.Offset(x, y, z)] = BlockIds.Air;
            }
            // Laub, Treppe, Erde
            for (int x = -7; x <= -5; x++)
            for (int y = 0; y <= 2; y++)
            for (int z = -5; z <= -3; z++) b[feet.Offset(x, y, z)] = BlockIds.Leaves;
            var stair = feet.Offset(-2, 0, -4);
            ushort step = Shapes.Stair(0, 0);
            b[stair] = step;
            var dirt = feet.Offset(0, -1, -3);
            b[dirt] = BlockIds.Dirt;
            // Wasserrad in einer Rinne, Welle, Schleifrad
            var water = feet.Offset(3, 1, -5);
            b[water] = BlockIds.WaterWheel;
            for (int dz = -4; dz <= 4; dz++)
            {
                b[water.Offset(0, -2, dz)] = BlockIds.Stone;
                b[water.Offset(-1, -1, dz)] = BlockIds.Stone;
                b[water.Offset(1, -1, dz)] = BlockIds.Stone;
            }
            b[water.Offset(0, -1, -4)] = BlockIds.Stone;
            b[water.Offset(0, -1, 4)] = BlockIds.Stone;
            b[water.Offset(0, -1, -3)] = BlockIds.Water;
            var axle = water.Offset(1, 0, 0);
            var wheel = water.Offset(2, 0, 0);
            b[axle] = BlockIds.Axle;
            b[wheel] = ToolItems.Wheel;
            server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
            await Until(() => s.Client.World.GetBlock(wheel) == ToolItems.Wheel && s.Client.World.GetBlock(stair) == step, 10, "Werkstatt steht");
            await Seconds(1);
            s.Client.SelectSlot(0);

            // Schere: ein Schnitt nimmt die nächsten fünf Laubblöcke mit, die vier daneben zuerst
            var hit = feet.Offset(-6, 1, -3);
            LookFrom(s, Spot(feet, -6, 0, -0.4), Spot(feet, -6, 1.5, -2.6));
            await Hand(new ItemStack(ToolItems.ShearsOf(Metal.Iron), 1));
            Shot($"{first}_01_schere");
            GunMouse(MouseButton.Left, true);
            BlockPos[] cut = [hit, hit.Offset(1, 0, 0), hit.Offset(-1, 0, 0), hit.Offset(0, 1, 0), hit.Offset(0, -1, 0)];
            await Until(() => cut.All(p => s.Client.World.GetBlock(p) == BlockIds.Air), 4, "die Schere nimmt die Nachbarn mit");
            GunMouse(MouseButton.Left, false);
            await Seconds(0.8);
            Shot($"{first}_02_laub_weg");

            // Schraubenschlüssel: die Treppe dreht sich
            LookFrom(s, Spot(feet, -2, 0, -1.6), Spot(feet, -2, 0.6, -3.5));
            await Hand(new ItemStack(ToolItems.WrenchOf(Metal.Iron), 1));
            Shot($"{first}_03_schluessel");
            RightMouse(true);
            await Seconds(0.08);
            RightMouse(false);
            await Until(() => s.Client.World.GetBlock(stair) == ToolRules.Turned(step, 1), 3, "Treppe gedreht");

            // Schleifrad
            await Until(() => server.PowerAt(wheel) is { Ratio: > 0 }, 8, "Kraft vom Wasserrad");
            LookFrom(s, Spot(feet, 5, 0, -2.4), Spot(feet, 5, 1.4, -4.7));
            var knife = new ItemStack(ToolMaterials.Id(Metal.Iron, MaterialPart.Knife), 1);
            await Hand(knife);
            Shot($"{first}_04_messer_vor_dem_rad");
            RightMouse(true);
            await Until(() => Sharpening.Level(s.Client.Inventory[0]) > 0, 8, "geschliffen");
            RightMouse(false);
            await Seconds(0.4);
            if (!ItemRegistry.Describe(s.Client.Inventory[0]).Contains("geschärft")) Fail("Name ohne „geschärft“");
            s.Hud.Visible = false;
            async Task Near(string name, Vec3d from, Vec3d to, float fov = 45) =>
                await Closeup(s, () => (s.Renderer.ToLocal(from), s.Renderer.ToLocal(to)), $"{first}_{name}", fov, 0.4);
            await Near("05_schleifrad", Spot(feet, 6.6, 2.4, -2.6), Spot(feet, 4.6, 1.3, -5));
            await Near("06_werkstatt", Spot(feet, 1, 4, 1.5), Spot(feet, 0, 0, -5), 65);
            s.Hud.Visible = true;

            // Grunzen: Grunzstock in der Hand, Stock in der Nebenhand
            server.SetOffHandForTest("Probe", new ItemStack(ItemIds.Stick, 1));
            LookFrom(s, Spot(feet, 0, 0, -1), Spot(feet, 0, 0, -3));
            await Hand(new ItemStack(ToolItems.WormGrunter, 1));
            Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Key.Shift, Keycode = Key.Shift, Pressed = true, ShiftPressed = true });
            await Seconds(0.2);
            RightMouse(true);
            await Until(() => s.Client.Inventory[0].Data == 1, 8, "gegrunzt");
            Shot($"{first}_07_grunzen");
            RightMouse(false);
            Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Key.Shift, Keycode = Key.Shift, Pressed = false });
            server.SetOffHandForTest("Probe", ItemStack.Empty);

            // im Gepäck
            server.ClearInventoryForTest("Probe");
            ushort[] all =
            [
                ToolItems.ShearsOf(Metal.Copper), ToolItems.ShearsOf(Metal.Bronze), ToolItems.ShearsOf(Metal.Steel), ToolItems.WrenchOf(Metal.Copper),
                ToolItems.WrenchOf(Metal.Steel), ToolItems.Grindstone, ToolItems.Wheel, ToolItems.WormGrunter, ToolItems.PlumbAndSquare,
            ];
            for (int i = 0; i < all.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(all[i], 1));
            await Until(() => s.Client.Inventory[all.Length - 1].Id == ToolItems.PlumbAndSquare, 3, "alles im Gepäck");
            s.SetInventoryOpen(true);
            await Seconds(0.8);
            Shot($"{first}_08_gepaeck");
            s.SetInventoryOpen(false);
            LookFrom(s, Spot(feet, 0, 0, 1), Spot(feet, 0, 1.4, -5));
            for (int i = 0; i < 2; i++)
            {
                server.ClearInventoryForTest("Probe");
                await Hand(new ItemStack(i == 0 ? ToolItems.Grindstone : ToolItems.PlumbAndSquare, 1));
                await Seconds(0.3);
                Shot($"{first}_09_{i}_in_der_hand");
            }
            s.LexiconScreen.Open("guide:schleifen");
            await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:schleifen", 3, "Lexikonseite");
            await Seconds(0.6);
            if (s.LexiconScreen.Overflow() is { } over) Fail("Lexikon: " + over);
            Shot($"{first}_10_lexikon");
            s.LexiconScreen.Close();
            server.ClearInventoryForTest("Probe");
        }
    }
}
