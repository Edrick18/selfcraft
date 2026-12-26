using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

// Paket Chests (11): Probelauf (Dateien „Probe…“ bleiben bei den Übersetzungen außen vor)

namespace Selfcraft.Game
{
    public partial class Probe
    {
        partial void ChestsSteps(List<(string Step, Func<GameSession, Task> Run)> steps) => steps.Add(("Lagern", ChestsLook));

        /// <summary>
        /// Lager: große Truhe und Kiste mit echter Maus stellen, füllen, Schild zeichnen; Formenständer und Krüge daneben; die Fenster, die Bilder im
        /// Gepäck, in der Hand und das Lexikon.
        /// </summary>
        private async Task ChestsLook(GameSession s)
        {
            var server = s.Server!;
            int first = ContentPacks.Of(ContentId.Chests).FirstProbe;
            void Hold(Key key, bool down, bool shift = false, bool ctrl = false) => Input.ParseInputEvent(new InputEventKey
            {
                Device = MouseCapture.ProbeDevice, PhysicalKeycode = key, Keycode = key, Pressed = down, ShiftPressed = shift, CtrlPressed = ctrl,
            });
            async Task Click(bool sneak = false)
            {
                if (sneak) Hold(Key.Shift, true, shift: true);
                await Seconds(0.2);
                RightMouse(true);
                await Seconds(0.06);
                RightMouse(false);
                await Seconds(0.15);
                if (sneak) Hold(Key.Shift, false);
                await Seconds(0.25);
            }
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
            for (int x = 3; x <= 7; x++)
            for (int y = 0; y <= 2; y++) b[feet.Offset(x, y, -6)] = BlockIds.BrickWall; // Wand für den Formenständer
            server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
            await Until(() => s.Client.World.GetBlock(feet.Offset(5, 0, -6)) == BlockIds.BrickWall, 10, "Boden und Wand");
            await Seconds(1);
            s.Client.SelectSlot(0);

            // große Truhe mit der Maus stellen
            var chest = feet.Offset(-4, 0, -5);
            LookFrom(s, Spot(feet, -4, 0, -2.5), Spot(feet, -4, 0, -4.6));
            await Hand(new ItemStack(Stowage.LargeChest, 1));
            Shot($"{first}_01_truhe_in_der_hand");
            await Click();
            await Until(() => Stowage.IsLargeChest(s.Client.World.GetBlock(chest)), 3, "die große Truhe steht");
            var other = Stowage.OtherHalf(chest, s.Client.World.GetBlock(chest));
            await Until(() => Stowage.IsPair(s.Client.World.GetBlock(chest), s.Client.World.GetBlock(other)), 3, "beide Hälften");

            // Kiste stellen (mit leerem Schild), Stöcke hinein, Kohle von vorn
            var crate = feet.Offset(0, 0, -5);
            LookFrom(s, Spot(feet, 0, 0, -2.5), Spot(feet, 0, 0, -4.6));
            await Hand(new ItemStack(Stowage.Crate, 1, Stowage.BlankLabel));
            await Click();
            await Until(() => Stowage.IsCrate(s.Client.World.GetBlock(crate)), 3, "die Kiste steht");
            LookFrom(s, Spot(feet, 0, 0, -2.8), Spot(feet, 0, 0.6, -4.1));
            await Seconds(0.3);
            await Hand(new ItemStack(ItemIds.Flint, 30));
            await Click(sneak: true);
            await Until(() => s.Client.Inventory[0].Count == 29, 3, "ein Feuerstein hinein");
            Hold(Key.Ctrl, true, ctrl: true);
            await Click(sneak: true);
            Hold(Key.Ctrl, false);
            await Until(() => s.Client.Inventory[0].IsEmpty, 3, "der ganze Stapel");
            await Hand(new ItemStack(ItemIds.Charcoal, 1));
            await Click(sneak: true);
            await Until(() => s.Client.Displays.TryGetValue(crate, out var shown) && shown.Length == 2 && shown[1].Id == ItemIds.Flint, 3, "das Schild zeigt Feuerstein");
            await Until(() => s.Client.Inventory[0].IsEmpty, 3, "die Kohle ist verbraucht");

            // offene Kisten, Formenständer, Krüge
            var open = feet.Offset(1, 0, -5);
            var apples = feet.Offset(2, 0, -5);
            var rack = feet.Offset(5, 1, -5);
            server.SetBlocks([(open, Stowage.CrateOpen), (apples, Stowage.CrateOpen), (rack, Stowage.MoldRack)]);
            await Until(() => s.Client.World.GetBlock(rack) == Stowage.MoldRack, 3, "Ständer hängt");
            for (int i = 0; i < 12; i++) server.PutInContainerForTest(open, i, new ItemStack(ItemIds.StoneChunk, 64));
            for (int i = 0; i < 4; i++) server.PutInContainerForTest(apples, i, new ItemStack(BlockIds.Log, 64));
            server.PutInContainerForTest(rack, 0, new ItemStack(ItemIds.Mold0, 1));
            server.PutInContainerForTest(rack, 1, new ItemStack(ItemIds.Mold0 + 1, 1));
            server.PutInContainerForTest(rack, 2, new ItemStack(ItemIds.Mold0 + 2, 1));
            server.PutInContainerForTest(rack, 4, new ItemStack(ItemIds.Shield0, 1));
            var jugs = new[] { new ItemStack(Stowage.RawJug, 1), new ItemStack(Stowage.Jug, 1), Stowage.FromBucket(Barrels.Bucket(ItemIds.WaterLiquid, 3)) };
            var ground = feet.Offset(-1, -1, -3);
            for (int i = 0; i < jugs.Length; i++)
            {
                var at = ground.Offset(i, 0, 0);
                LookFrom(s, Spot(feet, -1 + i, 0, -1.2), Spot(feet, -1 + i, -0.3, -3));
                await Hand(jugs[i]);
                await Click(sneak: true);
                await Until(() => GroundPiles.IsPlace(s.Client.World.GetBlock(at.Offset(0, 1, 0))), 3, "Krug steht am Boden");
            }
            await Hand(ItemStack.Empty);
            await Seconds(1);
            s.Hud.Visible = false;
            LookFrom(s, Spot(feet, 0.5, 1.2, -0.3), Spot(feet, 0.5, 0, -5));
            await Seconds(1);
            Shot($"{first}_02_uebersicht");
            async Task Near(string name, Vec3d from, Vec3d to, float fov = 45) =>
                await Closeup(s, () => (s.Renderer.ToLocal(from), s.Renderer.ToLocal(to)), $"{first}_{name}", fov, 0.4);
            await Near("03_grosse_truhe", Spot(feet, -2.2, 1.9, -2.6), Spot(feet, -3.6, 0.3, -5));
            await Near("04_kisten", Spot(feet, 1.1, 2.3, -2.6), Spot(feet, 1, 0.4, -5));
            await Near("05_schild", Spot(feet, 0, 0.9, -3), Spot(feet, 0, 0.5, -5));
            await Near("06_formenstaender", Spot(feet, 6.2, 2, -3), Spot(feet, 5, 1.3, -5.5));
            await Near("07_kruege", Spot(feet, 0.6, 1.3, -0.9), Spot(feet, 0, 0.1, -3));
            s.Hud.Visible = true;

            // Fenster
            LookFrom(s, Spot(feet, -4, 0, -2.5), Spot(feet, -4, 0.3, -4.5));
            server.SetSlotForTest("Probe", 1, new ItemStack(ItemIds.Stick, 20));
            server.PutInContainerForTest(chest, 0, new ItemStack(ItemIds.Flint, 12));
            server.PutInContainerForTest(chest, 35, new ItemStack(BlockIds.Log, 40));
            await Seconds(0.5);
            await Click();
            await Until(() => s.Client.Container?.Kind == ContainerKind.LargeChest && s.InventoryScreen.IsOpen, 3, "das Fenster der großen Truhe");
            await Seconds(0.6);
            CheckWindow("große Truhe", s.InventoryScreen);
            Shot($"{first}_08_fenster_truhe");
            s.SetInventoryOpen(false);
            await Seconds(0.4);
            LookFrom(s, Spot(feet, 0, 0, -2.8), Spot(feet, 0, 0.5, -4.5));
            await Seconds(0.3);
            await Click();
            await Until(() => s.Client.Container?.Kind == ContainerKind.Crate && s.InventoryScreen.IsOpen, 3, "das Fenster der Kiste");
            await Seconds(0.6);
            CheckWindow("Kiste", s.InventoryScreen);
            Shot($"{first}_09_fenster_kiste");
            s.SetInventoryOpen(false);
            await Seconds(0.4);

            // im Gepäck und in der Hand
            server.ClearInventoryForTest("Probe");
            ushort[] all = [Stowage.LargeChest, Stowage.Crate, Stowage.CrateOpen, Stowage.MoldRack, Stowage.RawJug, Stowage.Jug];
            for (int i = 0; i < all.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(all[i], 1));
            server.SetSlotForTest("Probe", 6, jugs[2]);
            server.SetSlotForTest("Probe", 7, new ItemStack(Stowage.JugMilk, 1, 3));
            await Until(() => s.Client.Inventory[7].Id == Stowage.JugMilk, 3, "alles im Gepäck");
            s.SetInventoryOpen(true);
            await Seconds(0.8);
            Shot($"{first}_10_gepaeck");
            s.InventoryScreen.ProbeMouse = s.InventoryScreen.InventorySlotCenterForProbe(6);
            await Seconds(0.4);
            if (!s.InventoryScreen.TooltipForProbe.Contains("3 l")) Fail($"Kurztext des Krugs: {s.InventoryScreen.TooltipForProbe}");
            Shot($"{first}_11_kurztext_krug");
            s.InventoryScreen.ProbeMouse = null;
            s.SetInventoryOpen(false);
            LookFrom(s, Spot(feet, 0, 0, 1), Spot(feet, 0, 1.4, -5));
            for (int i = 0; i < 3; i++)
            {
                server.ClearInventoryForTest("Probe");
                await Hand(new ItemStack(i == 0 ? Stowage.Crate : i == 1 ? Stowage.Jug : Stowage.MoldRack, 1));
                await Seconds(0.4);
                Shot($"{first}_12_{i}_in_der_hand");
            }
            s.LexiconScreen.Open("guide:lagern");
            await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:lagern", 3, "Lexikonseite");
            await Seconds(0.6);
            if (s.LexiconScreen.Overflow() is { } over) Fail("Lexikon: " + over);
            Shot($"{first}_13_lexikon");
            s.LexiconScreen.Close();
            server.ClearInventoryForTest("Probe");
        }
    }
}
