using System.Threading.Tasks;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Zu schwaches Werkzeug prallt ab: Taste halten, der Block steht noch, man hört und sieht es; mit dem richtigen fällt er.</summary>
public partial class Probe
{
    private async Task ToolBounce(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        var feet = await BuildingSite(s);
        var target = feet.Offset(0, 1, -3);
        s.Player.Teleport(new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5));
        server.ClearInventoryForTest("Probe");
        ushort copper = Metals.Tool(Metal.Copper, MetalTool.Pickaxe), bronze = Metals.Tool(Metal.Bronze, MetalTool.Pickaxe);
        server.SetSlotForTest("Probe", 1, new ItemStack(copper, 1));
        server.SetSlotForTest("Probe", 2, new ItemStack(bronze, 1));
        await Until(() => s.Client.Inventory[1].Id == copper && s.Client.Inventory[2].Id == bronze, 3, "zwei Spitzhacken");

        async Task Strike(ushort block, int slot, Sound sound, bool falls, string shot)
        {
            string what = $"{BlockRegistry.Get(block).Name} mit {(slot == 0 ? "leerer Hand" : ItemRegistry.Get(s.Client.Inventory[slot].Id).Name)}";
            server.SetBlocks((target, block));
            s.Client.SelectSlot(slot);
            await Until(() => s.Client.World.GetBlock(target) == block, 3, what + ": Block steht");
            await AimAt(s, target, 8, 8, 16);
            await Seconds(0.4);
            int heard = s.Audio.PlayedCount(sound), sparks = s.Particles.BounceSparks;
            LeftButton(true);
            if (falls)
            {
                await Until(() => s.Client.World.GetBlock(target) == BlockIds.Air, 6, what + ": abgebaut");
                LeftButton(false);
                Note($"{what}: abgebaut");
                return;
            }
            bool shown = false;
            double most = 0;
            for (int i = 0; i < 60; i++) // drei Sekunden lang schlagen
            {
                await Seconds(0.05);
                most = System.Math.Max(most, s.Player.BreakProgress);
                if (shown || i < 20) continue;
                Shot(shot);
                shown = true;
            }
            LeftButton(false);
            heard = s.Audio.PlayedCount(sound) - heard;
            sparks = s.Particles.BounceSparks - sparks;
            Note($"{what}: steht noch, Fortschritt {most:0.00}, {heard} Schläge zu hören, {sparks}-mal Funken");
            if (s.Client.World.GetBlock(target) != block || most > 0) Fail($"{what}: kommt voran");
            if (heard < 5) Fail($"{what}: nur {heard} Schläge zu hören");
            if (slot == 0 ? sparks != 0 : sparks < 5) Fail($"{what}: {sparks}-mal Funken");
            if (s.Client.Inventory[slot].Data != 0) Fail($"{what}: Werkzeug nutzt sich beim Abprallen ab");
        }
        await Strike(BlockIds.Granite, 0, Sound.StepStone, false, "prall_1_hand");
        await Strike(BlockIds.IronOre, 1, Sound.Chisel, false, "prall_2_kupfer");
        await Strike(BlockIds.IronOre, 2, Sound.StepStone, true, "");
        await Strike(BlockIds.Granite, 1, Sound.StepStone, true, "");
        server.ClearInventoryForTest("Probe");
    }
}
