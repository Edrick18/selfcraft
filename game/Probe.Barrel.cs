using System;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Vintage-Treue 7, Teil 4b im Probelauf: neben der Hütte eine Wasserstelle und ein Fass. Mit dem Holzeimer Wasser schöpfen
/// und ins Fass gießen, Branntkalk hinein (Löschkalk), Sand hinein (Mörtel); Fass, Eimer und Fenster fotografieren.
/// </summary>
public partial class Probe
{
    private async Task BarrelAndLime(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);
        int Slot(ushort id) => Array.FindIndex(s.Client.Inventory.Snapshot(), x => x.Id == id);

        // Wasserstelle in einer Granitmulde, daneben das Fass
        var water = At(-1, 11, -1);
        var barrel = At(-1, 9);
        server.SetBlocks((water.Offset(0, -1, 0), BlockIds.Granite), (water.Offset(1, 0, 0), BlockIds.Granite), (water.Offset(0, 0, 1), BlockIds.Granite),
            (water, BlockIds.Water), (barrel.Offset(0, -1, 0), BlockIds.Granite), (barrel, BlockIds.Barrel));
        await ClearHotbar(s);
        s.Client.SendChat("/gib bucket 1");
        await Until(() => s.Client.World.GetBlock(barrel) == BlockIds.Barrel && s.Client.World.GetBlock(water) == BlockIds.Water && Slot(ItemIds.Bucket) >= 0,
            3, "Wasserstelle, Fass und Eimer");

        // Wasser schöpfen und ins Fass gießen
        s.Player.Body.Position = new Vec3d(barrel.X + 0.5, barrel.Y, barrel.Z - 1.5);
        await Seconds(0.2);
        s.Client.SelectSlot(Slot(ItemIds.Bucket));
        await Seconds(0.1);
        s.Client.UseBlock(water);
        await Until(() => Slot(ItemIds.BucketWater) >= 0, 3, "Eimer mit Wasser");
        await AimAt(s, barrel, 8, 16, 8);
        await Seconds(0.5);
        Shot("108_fass_eimer_wasser");
        s.Client.UseBlock(barrel);
        await Until(() => Slot(ItemIds.Bucket) >= 0 && server.BarrelForTest(barrel)?.Liquid.Count == 10, 3, "10 l Wasser im Fass");

        // Branntkalk: Löschkalk; Sand: Mörtel (gelegt wie über das Fenster)
        server.PutInContainerForTest(barrel, Barrels.InputSlot, new ItemStack(ItemIds.Quicklime, 40));
        await Until(() => server.BarrelForTest(barrel)?.Liquid.Id == ItemIds.SlakedLime, 3, "Löschkalk im Fass");
        server.PutInContainerForTest(barrel, Barrels.InputSlot, new ItemStack(BlockIds.Sand, 12));
        await Until(() => server.BarrelForTest(barrel)?.Output.Id == ItemIds.Mortar, 3, "Mörtel im Fass");
        var b = server.BarrelForTest(barrel)!.Value;
        Note($"Fass: {b.Liquid.Count} l {Barrels.LiquidName(b.Liquid.Id)}, {b.Output.Count} Mörtel, {b.Input.Count} Sand übrig");

        // Fenster mit leerer Hand öffnen
        s.Client.SelectSlot(Enumerable.Range(0, Inventory.HotbarSize).First(i => s.Client.Inventory[i].IsEmpty));
        await Seconds(0.1);
        s.Client.UseBlock(barrel);
        await Until(() => s.Client.Container?.Kind == ContainerKind.Barrel, 3, "Fass offen");
        await Seconds(0.6);
        Shot("109_fass_fenster_moertel");
        s.SetInventoryOpen(false);
        await Seconds(0.2);

        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }
}
