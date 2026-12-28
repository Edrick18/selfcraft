using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Jede Haltung einmal: je Werkzeugart und Form ein Gegenstand, in Ruhe, beim Ausholen und beim Treffer.</summary>
public partial class Probe
{
    private async Task HoldPoses(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.SetBlocks([.. from a in Enumerable.Range(-6, 8) from sd in Enumerable.Range(-5, 11) from up in Enumerable.Range(-1, 6)
            select (feet.Offset(a, up, sd), up < 0 ? BlockIds.Granite : BlockIds.Air)]);
        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Yaw = MathF.PI / 2;
        s.Player.Body.Pitch = -0.15;
        await Seconds(0.5);

        var tools = ItemRegistry.All.Where(d => d.Tool is not null && Selfcraft.Core.Meshing.Models.Tool(d.Id) is not null)
            .GroupBy(d => (d.Tool!.Kind, d.Tool.Form)).Select(g => (g.OrderBy(d => d.Id).First().Id, Name: $"{g.Key.Kind}_{g.Key.Form}".ToLowerInvariant())).ToList();
        tools.Add((ItemIds.ButterflyNet, "kescher"));
        foreach (var (id, name) in tools.DistinctBy(t => t.Id))
        {
            server.ClearInventoryForTest("Probe");
            server.SetSlotForTest("Probe", 0, new ItemStack(id, 1));
            await Until(() => s.Client.Inventory[0].Id == id, 3, $"{name} im Fach");
            s.Client.SelectSlot(0);
            await Until(() => s.Player.HeldShown == id, 3, $"{name} in der Hand");
            await Seconds(0.6);
            Shot($"haltung_{name}_0_ruhe");
            var (back, hit) = Motion.Beats(Motion.StyleFor(ItemRegistry.Tool(id)));
            foreach (var (at, what) in new[] { (back, "1_ausholen"), (hit, "2_treffer") })
            {
                s.Player.SwingAtForTest = at;
                await Seconds(0.15);
                Shot($"haltung_{name}_{what}");
            }
            s.Player.SwingAtForTest = null;
        }
        // dieselben in der linken Hand: gespiegelt, Schneide weiter nach vorn
        foreach (var (id, name) in tools.Where(t => t.Name is "axe_standard" or "pickaxe_standard" or "hoe_standard" or "sword_standard" or "bow_standard" or "kescher"))
        {
            server.ClearInventoryForTest("Probe");
            server.SetOffHandForTest("Probe", new ItemStack(id, 1));
            await Until(() => s.Client.OffHand.Id == id, 3, $"{name} in der linken Hand");
            s.Client.SelectSlot(0);
            await Seconds(0.8);
            Shot($"haltung_{name}_links");
        }
        server.ClearInventoryForTest("Probe");
    }
}
