using System;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Pasteten und Rührkuchen: mit echten Klicks auf dem Brett schichten, mit Umschalt + Rechtsklick in den Ofen schieben, backen,
/// anschneiden; dazu die Symbole im Inventar.
/// </summary>
public partial class Probe
{
    private async Task Pie(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        var clear = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int a = -4; a <= 1; a++)
        for (int sd = -4; sd <= 2; sd++)
        {
            clear.Add((feet.Offset(a, -1, sd), BlockIds.Granite));
            for (int up = 0; up <= 3; up++) clear.Add((feet.Offset(a, up, sd), BlockIds.Air));
        }
        server.SetBlocks([.. clear]);
        var board = feet.Offset(-1, 0, 0);
        var oven = feet.Offset(-2, 0, -3);
        ushort placed = Facings.Make(BlockIds.BreadBoard, 3);
        var stand = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);

        void AtBoard()
        {
            s.Player.Body.Position = stand;
            s.Player.Body.Yaw = MathF.PI / 2;
            s.Player.Body.Pitch = -1.0;
        }
        AtBoard();

        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(BlockIds.BreadBoard, 1));
        server.SetSlotForTest("Probe", 1, new ItemStack(ItemIds.Dough, 8));
        server.SetSlotForTest("Probe", 2, new ItemStack(ItemIds.RawMeat, 4));
        server.SetSlotForTest("Probe", 3, new ItemStack(ItemIds.Carrot, 4));
        server.SetSlotForTest("Probe", 4, new ItemStack(ItemIds.Flour, 4));
        server.SetSlotForTest("Probe", 5, new ItemStack(ItemIds.Egg, 1));
        server.SetSlotForTest("Probe", 6, new ItemStack(ItemIds.Berries, 4));
        server.SetSlotForTest("Probe", 7, Barrels.Bucket(ItemIds.MilkLiquid, 3));
        await Seconds(1);

        ItemStack[] On() => server.ContainerSlotsForTest(board)!;
        async Task Put(int slot, Func<bool> done, string what)
        {
            s.Client.SelectSlot(slot);
            await Seconds(0.3);
            await RightClickOnce(sneak: false);
            await Until(done, 3, what);
        }
        int Carried(ushort id) => s.Client.Inventory.CountOf(id);
        ItemStack First(ushort id) => s.Client.Inventory.Snapshot().First(x => x.Id == id);

        // eine Stufe tiefer davor: Schichten und Schnittflächen von der Seite
        async Task SideShot(BlockPos at, string name)
        {
            var z = at.Z - feet.Z;
            server.SetBlocks((feet.Offset(0, -2, z), BlockIds.Granite), (feet.Offset(0, -1, z), BlockIds.Air));
            await Seconds(0.5);
            s.Player.Body.Position = new Vec3d(feet.X + 0.45, feet.Y - 1, at.Z + 0.5);
            s.Player.Body.Pitch = -0.45;
            await Seconds(1);
            Shot(name);
            server.SetBlocks((feet.Offset(0, -1, z), BlockIds.Granite));
            await Seconds(0.5);
            AtBoard();
            await Seconds(0.5);
        }

        await Put(0, () => s.Client.World.GetBlock(board) == placed, "Brett gesetzt");

        // ---------------- Pastete ----------------
        await Put(1, () => On()[Pies.BaseSlot] is { Id: ItemIds.Dough, Count: 2 }, "Teigboden");
        await Seconds(0.6);
        Shot("102_pastete_boden");
        await Put(2, () => On()[1].Id == ItemIds.RawMeat, "erste Schicht");
        await Put(2, () => On()[2].Id == ItemIds.RawMeat, "zweite Schicht");
        await Put(3, () => On()[3].Id == ItemIds.Carrot, "dritte Schicht");
        await Put(3, () => On()[4].Id == ItemIds.Carrot, "vierte Schicht");
        await Seconds(0.6);
        Shot("103_pastete_voll");
        Note("Blickziel: " + s.Hud.LookAtText);
        await Put(1, () => On()[Pies.BaseSlot].Count == 3, "Deckel liegt");
        await Seconds(0.6);
        Shot("104_pastete_deckel");
        await Put(8, () => Carried(ItemIds.RawPie) == 1, "rohe Pastete genommen");
        var rawPie = First(ItemIds.RawPie);
        Note("Genommen: " + ItemRegistry.Describe(rawPie));

        // ---------------- Rührkuchen ----------------
        await Put(4, () => On()[Pies.BaseSlot] is { Id: ItemIds.Flour, Count: 2 }, "Mehl liegt");
        await Put(5, () => On()[Pies.CakeEggSlot].Id == ItemIds.Egg, "Ei liegt");
        await Put(6, () => On()[Pies.CakeFruitSlot].Id == ItemIds.Berries, "Obst liegt");
        await Put(6, () => On()[Pies.CakeFruitSlot + 1].Id == ItemIds.Berries, "zweites Obst liegt");
        await Seconds(0.6);
        Shot("105_kuchen_zutaten");
        await Put(7, () => On()[Pies.BaseSlot].Id == ItemIds.RawCake, "Milch dazu: Kuchenteig");
        await Seconds(0.6);
        Shot("106_kuchen_teig");
        await Put(8, () => Carried(ItemIds.RawCake) == 1, "rohen Kuchen genommen");
        var rawCake = First(ItemIds.RawCake);

        // ---------------- Ofen: mit Umschalt + Rechtsklick hineinschieben ----------------
        server.SetBlocks((oven, Facings.Make(BlockIds.ClayOven, 3)));
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, rawPie);
        server.SetSlotForTest("Probe", 1, rawCake);
        server.SetSlotForTest("Probe", 2, new ItemStack(ItemIds.FlintKnife, 1));
        await Seconds(0.5);
        s.Player.Body.Position = new Vec3d(feet.X + 0.3, feet.Y, oven.Z + 0.5);
        s.Player.Body.Pitch = -0.55;
        for (int i = 0; i < 2; i++)
        {
            s.Client.SelectSlot(i);
            await Seconds(0.4);
            await RightClickOnce(sneak: true);
        }
        ItemStack[] Inside() => server.ContainerSlotsForTest(oven)!;
        await Until(() => Inside()[Baking.FirstSlot].Id == ItemIds.RawPie && Inside()[Baking.FirstSlot + 1].Id == ItemIds.RawCake, 3,
            "Umschalt + Rechtsklick schiebt Pastete und Kuchen ein");
        server.HeatOvenForTest(oven);
        s.Client.SelectSlot(8);

        var pit = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int a = -1; a <= 1; a++)
        for (int sd = -4; sd <= -2; sd++)
        {
            pit.Add((feet.Offset(a, -2, sd), BlockIds.Granite));
            pit.Add((feet.Offset(a, -1, sd), BlockIds.Air));
        }
        server.SetBlocks([.. pit]);
        await Seconds(0.5);
        s.Player.Body.Position = new Vec3d(feet.X + 0.2, feet.Y - 1, oven.Z + 0.5);
        s.Player.Body.Pitch = -0.2;
        await Seconds(2);
        Shot("107_ofen_roh");
        await RightClickOnce(sneak: false);
        await Until(() => s.Client.Container?.Kind == ContainerKind.Oven, 3, "Ofenfenster");
        await Seconds(8);
        Note($"Ofen beim Backen: {s.Client.Container?.Info}");
        Shot("108_ofen_fenster");
        s.SetInventoryOpen(false);
        await Until(() => Inside()[Baking.FirstSlot].Id == ItemIds.Pie && Inside()[Baking.FirstSlot + 1].Id == ItemIds.Cake, 60, "beides gebacken");
        await Seconds(1);
        Shot("109_ofen_gebacken");

        var pie = Inside()[Baking.FirstSlot];
        var cake = Inside()[Baking.FirstSlot + 1];
        server.SetBlocks((oven, BlockIds.Air));
        for (int a = -1; a <= 1; a++)
        for (int sd = -4; sd <= -2; sd++)
            server.SetBlocks((feet.Offset(a, -1, sd), BlockIds.Granite));
        await Seconds(0.5);
        AtBoard();

        // ---------------- Anschneiden ----------------
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, pie);
        server.SetSlotForTest("Probe", 1, cake);
        server.SetSlotForTest("Probe", 2, new ItemStack(ItemIds.FlintKnife, 1));
        await Seconds(0.5);
        await Put(0, () => On()[Pies.BaseSlot] is { Id: ItemIds.PieSlice, Count: 4 }, "Pastete liegt zum Anschneiden");
        await Seconds(0.6);
        Shot("110_pastete_ganz");
        await Put(2, () => On()[Pies.BaseSlot].Count == 3, "erstes Stück");
        await Put(2, () => On()[Pies.BaseSlot].Count == 2, "zweites Stück");
        await Seconds(0.6);
        Shot("111_pastete_halb");
        await SideShot(board, "112_pastete_schnitt");
        await Put(8, () => On().All(x => x.IsEmpty) && Carried(ItemIds.PieSlice) == 4, "Rest genommen: vier Stücke");

        await Put(1, () => On()[Pies.BaseSlot] is { Id: ItemIds.CakeSlice, Count: 4 }, "Kuchen liegt zum Anschneiden");
        await Seconds(0.6);
        Shot("113_kuchen_ganz");
        await Put(2, () => On()[Pies.BaseSlot].Count == 3, "ein Stück Kuchen");
        await Put(2, () => On()[Pies.BaseSlot].Count == 2, "noch ein Stück");
        await Seconds(0.6);
        Shot("114_kuchen_halb");

        // alle Symbole nebeneinander
        server.SetSlotForTest("Probe", 3, rawPie);
        server.SetSlotForTest("Probe", 4, pie);
        server.SetSlotForTest("Probe", 5, rawCake);
        server.SetSlotForTest("Probe", 6, cake);
        await Seconds(0.5);
        Note("Stück: " + ItemRegistry.Describe(First(ItemIds.PieSlice)));
        Note("Stück: " + ItemRegistry.Describe(First(ItemIds.CakeSlice)));
        s.SetInventoryOpen(true);
        await Seconds(1);
        Shot("115_pasteten_inventar");
        s.SetInventoryOpen(false);
        server.SetBlocks((board, BlockIds.Air));
    }
}
