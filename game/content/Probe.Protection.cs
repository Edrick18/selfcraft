using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

// Paket Protection: Probelauf (Dateien „Probe…“ bleiben bei den Übersetzungen außen vor)

namespace Selfcraft.Game
{
    public partial class Probe
    {
        partial void ProtectionSteps(List<(string Step, Func<GameSession, Task> Run)> steps) => steps.Add(("Schutz", ProtectionLook));

        /// <summary>Truhe mit Lot und Winkel verstärken, Schloss daran, die Zeile beim Ansehen, ein Schlag, abnehmen, die neuen Dinge im Gepäck und das Lexikon.</summary>
        private async Task ProtectionLook(GameSession s)
        {
            var server = s.Server!;
            int first = ContentPacks.Of(ContentId.Protection).FirstProbe;
            var feet = await Paddock(s, 8, 6, 10);
            s.Client.SendChat("/heilen");
            var chest = feet.Offset(0, 0, 2);
            var wall = new List<(BlockPos, ushort)> { (chest, BlockIds.Chest) };
            for (int dx = -3; dx <= 3; dx++)
            for (int up = 0; up <= 2; up++)
                wall.Add((feet.Offset(dx, up, 3), BlockIds.Planks));
            server.SetBlocks([.. wall]);
            await Until(() => s.Client.World.GetBlock(chest) == BlockIds.Chest, 5, "die Truhe steht");
            ushort iron = Nails.Of(Metal.Iron), padlock = ProtectionItems.PadlockOf(Metal.Iron);
            server.SetSlotForTest("Probe", 0, new ItemStack(ToolItems.PlumbAndSquare, 1));
            server.SetSlotForTest("Probe", 1, new ItemStack(iron, 4));
            server.SetSlotForTest("Probe", 2, new ItemStack(padlock, 1));
            await Until(() => s.Client.Inventory[2].Id == padlock, 3, "im Gepäck");
            s.Client.SelectSlot(0);
            s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.2);
            LookAt(s, new Vec3d(chest.X + 0.5, chest.Y + 0.6, chest.Z + 0.1));
            await Seconds(0.8);
            RightMouse(true);
            await Seconds(0.2);
            RightMouse(false);
            await Until(() => server.StrengthForTest(chest) == 800, 3, "verstärkt mit Eisennägeln");

            // Schloss: geduckt mit dem Vorhängeschloss
            s.Client.SelectSlot(2);
            await Seconds(0.3);
            Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Key.Shift, Keycode = Key.Shift, Pressed = true, ShiftPressed = true });
            await Seconds(0.2);
            RightMouse(true);
            await Seconds(0.2);
            RightMouse(false);
            Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Key.Shift, Keycode = Key.Shift, Pressed = false });
            await Until(() => s.Client.Inventory[2].IsEmpty, 3, "das Schloss hängt");
            s.Client.SelectSlot(0);
            await Until(() => s.Hud.LookAtText.Contains("Verschlossen und verstärkt von Probe") && s.Hud.LookAtText.Contains("800"), 4, "die Zeile beim Ansehen");
            await Seconds(0.5);
            Shot($"{first}_01_truhe_verschlossen");

            // ein Schlag nimmt einen Punkt, Lot und Winkel nehmen die Verstärkung ab und geben das Schloss zurück
            s.Client.RequestBreak(chest);
            await Until(() => server.StrengthForTest(chest) == 799 && s.Client.World.GetBlock(chest) == BlockIds.Chest, 3, "die Truhe steht noch");
            Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, ButtonIndex = MouseButton.Left, Pressed = true });
            await Seconds(0.2);
            Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, ButtonIndex = MouseButton.Left, Pressed = false });
            await Until(() => server.StrengthForTest(chest) == 0 && s.Client.Inventory.CountOf(padlock) == 1, 3, "abgenommen, Schloss zurück");

            // die neuen Dinge im Gepäck und in der Hand
            server.ClearInventoryForTest("Probe");
            ushort[] all = [.. ProtectionItems.Padlocks, .. ProtectionItems.ExtraNails];
            server.WearBagForTest("Probe", 0, ItemIds.SyntheticPack);
            int Place(int i) => i < Inventory.HotbarSize ? i : Inventory.FirstContent + i - Inventory.HotbarSize; // dazwischen liegen die Taschen selbst
            for (int i = 0; i < all.Length; i++) server.SetSlotForTest("Probe", Place(i), new ItemStack(all[i], 1));
            await Until(() => s.Client.Inventory[Place(all.Length - 1)].Id == all[^1], 3, "alles im Gepäck");
            s.SetInventoryOpen(true);
            await Seconds(0.8);
            Shot($"{first}_02_gepaeck");
            s.SetInventoryOpen(false);
            s.Client.SelectSlot(2);
            await Seconds(0.8);
            Shot($"{first}_03_schloss_in_der_hand");

            int page = 4;
            foreach (string id in new[] { "guide:schutz", "guide:verwaltung" })
            {
                s.LexiconScreen.Open(id);
                await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == id, 3, "Lexikonseite " + id);
                await Seconds(0.6);
                if (s.LexiconScreen.Overflow() is { } over) Fail("Lexikon: " + over);
                Shot($"{first}_{page++:00}_lexikon");
                s.LexiconScreen.Close();
            }
            server.ClearInventoryForTest("Probe");
        }
    }
}
