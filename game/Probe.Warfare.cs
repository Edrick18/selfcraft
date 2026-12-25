using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Kriegswaffen: alle im Inventar und jede in der Faust (die einhändigen mit Schild daneben), die Schläge beim Ausholen und Treffen
/// und die Vorlagenwahl am Amboss mit den neuen Einträgen.
/// </summary>
public partial class Probe
{
    private async Task Warfare(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        var area = new List<(BlockPos, ushort)>();
        for (int a = -6; a <= 2; a++)
        for (int sd = -5; sd <= 5; sd++)
        {
            area.Add((feet.Offset(a, -1, sd), BlockIds.Granite));
            for (int up = 0; up <= 4; up++) area.Add((feet.Offset(a, up, sd), BlockIds.Air));
        }
        var ground = Stage(s, area);
        var stand = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        void Look(float pitch)
        {
            s.Player.Body.Position = stand;
            s.Player.Body.Yaw = MathF.PI / 2; // nach Westen
            s.Player.Body.Pitch = pitch;
        }
        s.Client.SendChat("/zeit 12");
        var room = Room(s);
        var before = room.Select(i => s.Client.Inventory[i]).ToArray();

        // Alle Kriegswaffen im Inventar, je Metall eine Sechserreihe
        ushort[] all = [.. ToolMaterials.Classic.SelectMany(m => ToolForms.WarForms.Select(f => ToolForms.Of(m, f)))];
        for (int i = 0; i < room.Length; i++)
            server.SetSlotForTest("Probe", room[i], i < all.Length ? new ItemStack(all[i], 1) : ItemStack.Empty);
        int shown = Math.Min(all.Length, room.Length);
        await Until(() => s.Client.Inventory[0].Id == all[0] && s.Client.Inventory[room[shown - 1]].Id == all[shown - 1], 3, "Kriegswaffen im Inventar");
        s.SetInventoryOpen(true);
        await Seconds(0.8);
        Shot("280_kriegswaffen_inventar");
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");

        async Task Hold(ushort id)
        {
            server.SetSlotForTest("Probe", 0, new ItemStack(id, 1));
            await Until(() => s.Client.Inventory[0].Id == id, 3, $"{ItemRegistry.Get(id).Name} im Fach");
            s.Client.SelectSlot(0);
            await Until(() => s.Player.HeldShown == id, 3, $"{ItemRegistry.Get(id).Name} in der Hand");
            await Seconds(0.5);
        }

        // Jede Waffe in der Faust; die einhändigen mit einem Schild in der Nebenhand
        Look(-0.15f);
        ushort shield = Shields.Of(Metal.Iron, ShieldSize.Round);
        server.SetSlotForTest("Probe", 1, new ItemStack(shield, 1));
        await Until(() => s.Client.Inventory[1].Id == shield, 3, "Schild im Fach");
        s.Client.SelectSlot(1);
        await Until(() => s.Client.Inventory.Selected == 1, 3, "Fach des Schilds gewählt");
        s.Client.SwapHands();
        await Until(() => s.Client.OffHand.Id == shield, 3, "Schild in der Nebenhand");
        foreach (var twoHanded in new[] { false, true })
        {
            if (twoHanded) // die beidhändigen ohne Schild: zurück ins Fach
            {
                s.Client.SelectSlot(1);
                await Until(() => s.Client.Inventory.Selected == 1, 3, "leeres Fach gewählt");
                s.Client.SwapHands();
                await Until(() => s.Client.OffHand.IsEmpty, 3, "linke Hand frei");
            }
            foreach (ushort id in all.Where(i => ToolForms.IsTwoHanded(ItemRegistry.Tool(i)) == twoHanded))
            {
                await Hold(id);
                Shot($"281_hand_{ItemRegistry.Get(id).Key}");
            }
        }

        // Die Schläge: Ausholen und Treffer
        foreach (var form in ToolForms.WarForms)
        {
            ushort id = ToolForms.Of(Metal.Iron, form);
            await Hold(id);
            var (back, hit) = Motion.Beats(Motion.StyleFor(ItemRegistry.Tool(id)));
            foreach (var (at, what) in new[] { (back, "ausholen"), (hit, "treffer") })
            {
                s.Player.SwingAtForTest = at;
                await Seconds(0.15);
                Shot($"282_schlag_{ItemRegistry.Get(id).Key}_{what}");
            }
            s.Player.SwingAtForTest = null;
        }

        // Vorlagenwahl am Amboss mit den Kriegswaffen
        var anvil = feet.Offset(-2, 0, 0);
        ushort cu = Metals.Ingot(Metal.Copper);
        server.SetBlocks([(anvil, BlockIds.CopperAnvil)]);
        await Until(() => s.Client.World.GetBlock(anvil) == BlockIds.CopperAnvil, 3, "Amboss steht");
        await Hold(cu);
        Look(-0.5f);
        await Seconds(0.3);
        s.Client.UseBlock(anvil);
        await Until(() => s.AnvilPicker.IsOpen && s.Client.Smith is { } v && v.Item.Id == cu, 3, "Vorlagenwahl offen");
        await Seconds(0.6);
        Shot("283_amboss_vorlagen_kriegswaffen");
        s.AnvilPicker.RequestClose();
        await Until(() => !s.AnvilPicker.IsOpen, 3, "Wahl geschlossen");
        server.SetBlocks([(anvil, BlockIds.Air)]);
        await Until(() => s.Client.World.GetBlock(anvil) == BlockIds.Air, 3, "Amboss weg");

        for (int i = 0; i < room.Length; i++) server.SetSlotForTest("Probe", room[i], before[i]);
        Look(0);
        s.Player.Body.Yaw = 0;
        server.SetBlocks(ground);
        await Seconds(0.5);
    }
}
