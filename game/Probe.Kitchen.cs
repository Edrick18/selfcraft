using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Küche: die neuen Milchsachen im Inventar, ein Topf mit Milcheimer in der Feuerstelle und die fertige Mahlzeit.</summary>
public partial class Probe
{
    private async Task Kitchen(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        var clear = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int a = -4; a <= 1; a++)
        for (int sd = -3; sd <= 3; sd++)
        {
            clear.Add((feet.Offset(a, -1, sd), BlockIds.Granite));
            for (int up = 0; up <= 3; up++) clear.Add((feet.Offset(a, up, sd), BlockIds.Air));
        }
        server.SetBlocks([.. clear]);
        var fire = feet.Offset(-2, 0, 0);
        server.SetBlocks((fire, BlockIds.CampfireLit));
        await Until(() => s.Client.World.GetBlock(fire) == BlockIds.CampfireLit, 3, "Feuerstelle brennt");
        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Yaw = MathF.PI / 2;
        s.Player.Body.Pitch = -0.5;

        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.Quark, 5));
        server.SetSlotForTest("Probe", 1, new ItemStack(ItemIds.CheeseYoung, 4));
        server.SetSlotForTest("Probe", 2, new ItemStack(ItemIds.Cheese, 4));
        server.PutInContainerForTest(fire, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 8));
        server.PutInContainerForTest(fire, ContainerRules.InputSlot, new ItemStack(ItemIds.CookingPot, 1));
        server.PutInContainerForTest(fire, Casting.ContentFirst, new ItemStack(ItemIds.RawMeat, 2));
        server.PutInContainerForTest(fire, Casting.ContentFirst + 1, new ItemStack(ItemIds.RawPoultry, 2));
        server.PutInContainerForTest(fire, Casting.ContentFirst + 2, new ItemStack(ItemIds.Carrot, 2));
        server.PutInContainerForTest(fire, Casting.ContentFirst + 3, Barrels.Bucket(ItemIds.MilkLiquid, 10));
        server.LightForTest(fire);
        await Seconds(0.5);

        s.Client.UseBlock(fire);
        await Until(() => s.Client.Container?.Kind == ContainerKind.Campfire, 3, "Fenster der Feuerstelle");
        await Seconds(1);
        Note($"Topf vor dem Kochen: {s.Client.Container!.Info}");
        Shot("86_kueche_topf");

        await Until(() => s.Client.Container?.Slots[ContainerRules.OutputSlot] is { } pot && Cooking.IsPotMeal(pot.Id), 90, "Mahlzeit gekocht");
        await Seconds(0.5);
        var meal = s.Client.Container!.Slots[ContainerRules.OutputSlot];
        Note($"Gekocht: {ItemRegistry.Describe(meal)}");
        Note($"Eimer danach: {Barrels.LitersIn(s.Client.Container.Slots[Casting.ContentFirst + 3])} l");
        if (s.Client.Container.Slots[Casting.ContentFirst + 3] is var bucket && (bucket.Id != ItemIds.BucketMilk || Barrels.LitersIn(bucket) != 8)) Fail("Milcheimer: nicht 8 l übrig");
        Shot("87_kueche_fertig");
        s.SetInventoryOpen(false);
        server.SetBlocks((fire, BlockIds.Air));
    }
}
