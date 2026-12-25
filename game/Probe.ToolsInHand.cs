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

/// <summary>Werkzeuge in der Hand: jede Form in der Faust, die Schläge an festen Stellen und die Nebenhand links.</summary>
public partial class Probe
{
    private async Task ToolsInHand(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        var clear = new List<(BlockPos, ushort)>();
        for (int a = -6; a <= 1; a++)
        for (int sd = -5; sd <= 5; sd++)
        {
            clear.Add((feet.Offset(a, -1, sd), BlockIds.Granite));
            for (int up = 0; up <= 4; up++) clear.Add((feet.Offset(a, up, sd), BlockIds.Air));
        }
        server.SetBlocks([.. clear]);
        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Yaw = MathF.PI / 2;
        s.Player.Body.Pitch = -0.15;
        await Seconds(0.5);

        async Task Hold(ushort id, string name)
        {
            server.SetSlotForTest("Probe", 0, new ItemStack(id, 1));
            await Until(() => s.Client.Inventory[0].Id == id, 3, $"{name} im Fach");
            s.Client.SelectSlot(0);
            await Until(() => s.Player.HeldShown == id, 3, $"{name} in der Hand");
            await Seconds(0.6);
        }

        server.ClearInventoryForTest("Probe");
        (ushort Id, string Name)[] tools =
        [
            (Metals.Tool(Metal.Copper, MetalTool.Axe), "beil"),
            (Metals.Tool(Metal.Copper, MetalTool.Pickaxe), "spitzhacke"),
            (Metals.Tool(Metal.Copper, MetalTool.Shovel), "schaufel"),
            (Metals.Tool(Metal.Copper, MetalTool.Hoe), "hacke"),
            (Metals.Tool(Metal.Copper, MetalTool.Knife), "messer"),
            (Metals.Tool(Metal.Iron, MetalTool.Sword), "schwert"),
            (Metals.Tool(Metal.Copper, MetalTool.Hammer), "hammer"),
            (ItemIds.StoneSpear, "speer"),
            (Metals.Scythe(Metal.Bronze), "sense"),
            (Tongs.Of(Metal.Copper), "zange"),
            (Chisels.Of(Metal.Copper), "meissel"),
            (ItemIds.FlintAxeBone, "feuersteinbeil_knochen"),
            (ItemIds.FireDrill, "feuerbohrer"),
        ];
        foreach (var (id, name) in tools)
        {
            await Hold(id, name);
            Shot($"76_hand_{name}");
        }

        // Die Schläge an festen Stellen: Ausholen und Treffer
        foreach (var (id, name) in new[] { tools[0], tools[1], tools[2], tools[4], tools[6], tools[7] })
        {
            await Hold(id, name);
            var (back, hit) = Motion.Beats(Motion.StyleOf(ItemRegistry.Tool(id)!.Kind));
            foreach (var (at, what) in new[] { (back, "ausholen"), (hit, "treffer") })
            {
                s.Player.SwingAtForTest = at;
                await Seconds(0.15);
                Shot($"77_schlag_{name}_{what}");
            }
            s.Player.SwingAtForTest = null;
        }

        // Bildfolgen ganzer Schläge: so lässt sich die Bewegung beurteilen
        foreach (var (id, name) in new[] { tools[0], tools[1], tools[2], tools[4] })
        {
            await Hold(id, name);
            for (int k = 0; k <= 10; k++)
            {
                s.Player.SwingAtForTest = k / 10f;
                await Seconds(0.12);
                Shot($"79_folge_{name}_{k:00}");
            }
            s.Player.SwingAtForTest = null;
        }

        // Nebenhand: Fackel links, Spitzhacke rechts; dann Zange links, Hammer rechts
        foreach (var (left, right, name) in new[]
        {
            (BlockIds.Torch, Metals.Tool(Metal.Copper, MetalTool.Pickaxe), "fackel_spitzhacke"),
            (Tongs.Of(Metal.Copper), Metals.Tool(Metal.Copper, MetalTool.Hammer), "zange_hammer"),
        })
        {
            server.ClearInventoryForTest("Probe");
            server.SetSlotForTest("Probe", 1, new ItemStack(left, 1));
            server.SetSlotForTest("Probe", 0, new ItemStack(right, 1));
            await Until(() => s.Client.Inventory[1].Id == left && s.Client.Inventory[0].Id == right, 3, "beides im Fach");
            s.Client.SelectSlot(1);
            await Until(() => s.Client.Inventory.Selected == 1, 3, "Fach der Nebenhand gewählt");
            s.Client.SwapHands();
            await Until(() => s.Client.OffHand.Id == left, 3, "in der Nebenhand");
            s.Client.SelectSlot(0);
            await Until(() => s.Player.HeldShown == right && s.Player.OffShown == left, 3, "beide Hände sichtbar");
            await Seconds(0.8);
            Shot($"78_nebenhand_{name}");
        }

        server.ClearInventoryForTest("Probe");
        await Until(() => s.Player.OffShown == 0, 3, "linke Hand wieder weg");
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }
}
