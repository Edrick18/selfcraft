using System.Threading.Tasks;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

public partial class Probe
{
    /// <summary>
    /// Kästen und Formen wie in Vintage Story: Öllampe am Boden, an der Wand und an der Decke, Regal mit acht Plätzen, Legenest, quer
    /// gestellter Futtertrog, Fass, Bambusrohr und Leiter in einer offenen Kammer.
    /// </summary>
    private async Task VsBoxesLook(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
        var area = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int x = -6; x <= 6; x++)
        for (int z = -6; z <= 6; z++)
        {
            area.Add((feet.Offset(x, -1, z), BlockIds.Planks));
            for (int y = 0; y <= 5; y++)
                area.Add((feet.Offset(x, y, z), z == 4 && y <= 3 && x is >= -4 and <= 4 ? BlockIds.BrickWall : BlockIds.Air));
        }
        for (int x = -4; x <= 4; x++) area.Add((feet.Offset(x, 3, 3), BlockIds.Planks)); // Decke für die hängende Lampe
        var ground = Stage(s, area);
        await Until(() => s.Client.World.GetBlock(feet.Offset(0, 1, 4)) == BlockIds.BrickWall, 8, "die Wand steht");

        var nest = feet.Offset(1, 0, 2);
        var trough = feet.Offset(0, 0, 2);
        var shelf = feet.Offset(-1, 0, 3);
        server.SetBlocks(
            (feet.Offset(3, 0, 3), BlockIds.OilLamp),
            (feet.Offset(2, 1, 3), (ushort)(Lamps.OilWall + 2)),
            (feet.Offset(1, 2, 3), Lamps.OilHung),
            (shelf, (ushort)(Shelves.Board + 6)), // steht, Rücken nach Süden
            (nest, BlockIds.Henbox),
            (trough, BlockIds.Trough),
            (feet.Offset(-2, 0, 2), MachineFacings.Make(BlockIds.Trough, 1)),
            (feet.Offset(-3, 0, 3), BlockIds.Barrel),
            (feet.Offset(2, 0, 2), BlockIds.GreenBamboo),
            (feet.Offset(4, 0, 3), Ladders.Make(default, 2)),
            (feet.Offset(4, 1, 3), Ladders.Make(default, 2)));
        await Until(() => Shelves.IsShelf(s.Client.World.GetBlock(shelf)) && s.Client.World.GetBlock(trough) == BlockIds.Trough, 4, "alles steht");
        ushort[] goods = [ItemIds.Loaf, ItemIds.Cheese, ItemIds.Egg, ItemIds.Wheat, BlockIds.Vessel, ItemIds.Stick, ItemIds.Cordage, ItemIds.Leather];
        for (int i = 0; i < goods.Length; i++) server.PutInContainerForTest(shelf, i, new ItemStack(goods[i], 1));
        for (int i = 0; i < 3; i++) server.PutInContainerForTest(nest, i, new ItemStack(i == 1 ? ItemIds.FertileEgg : ItemIds.Egg, 1));
        server.PutInContainerForTest(trough, 0, new ItemStack(ItemIds.Wheat, Chickens.TroughPortions));
        await Seconds(0.8);
        await Still(s, At(feet, 0, 0.6, -0.8), At(feet, 0, 0.6, 3), 0.8);
        Shot("kaesten_1_reihe");
        await Still(s, At(feet, -0.6, 0.4, 1.4), At(feet, -1, 0.5, 3), 0.8);
        Shot("kaesten_2_regal");
        await Still(s, At(feet, 0.6, 0, 0.7), At(feet, 0.7, 0.15, 2), 0.8);
        Note($"Angeschaut: {(s.Player.Target is { } t ? BlockRegistry.Get(s.Client.World.GetBlock(t.Block)).Name : "nichts")}");
        Shot("kaesten_3_nest_trog");
        await Still(s, At(feet, 2.4, 0.4, 0.9), At(feet, 2, 1.5, 3.4), 0.8);
        Shot("kaesten_4_lampen");
        server.SetBlocks([.. ground]);
        await Seconds(0.3);
    }
}
