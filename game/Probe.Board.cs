using System;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Brotbrett: mit echten Klicks setzen, Lage für Lage belegen, nehmen; dazu die Symbole im Inventar.</summary>
public partial class Probe
{
    private async Task Board(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        var clear = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int a = -3; a <= 1; a++)
        for (int sd = -2; sd <= 2; sd++)
        {
            clear.Add((feet.Offset(a, -1, sd), BlockIds.Granite));
            for (int up = 0; up <= 3; up++) clear.Add((feet.Offset(a, up, sd), BlockIds.Air));
        }
        server.SetBlocks([.. clear]);
        var board = feet.Offset(-1, 0, 0);
        ushort placed = Facings.Make(BlockIds.BreadBoard, 3);
        var stand = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Position = stand;
        s.Player.Body.Yaw = MathF.PI / 2;
        s.Player.Body.Pitch = -1.0;

        var scrambled = new ItemStack(Cooking.BowlMeal(MealKind.ScrambledEggs), 1, 0, Cooking.Mix([ItemIds.Egg, ItemIds.Egg, ItemIds.Cheese]));
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(BlockIds.BreadBoard, 1));
        server.SetSlotForTest("Probe", 1, new ItemStack(ItemIds.BreadSlice, 8));
        server.SetSlotForTest("Probe", 2, new ItemStack(ItemIds.CookedMeat, 2));
        server.SetSlotForTest("Probe", 3, new ItemStack(ItemIds.Cheese, 3));
        server.SetSlotForTest("Probe", 4, new ItemStack(ItemIds.Carrot, 2));
        server.SetSlotForTest("Probe", 5, scrambled);
        await Seconds(1);

        ItemStack[] On() => server.ContainerSlotsForTest(board)!;
        async Task Put(int slot, Func<bool> done, string what)
        {
            s.Client.SelectSlot(slot);
            await Seconds(0.3);
            await RightClickOnce(sneak: false);
            await Until(done, 3, what);
        }

        s.Client.SelectSlot(0);
        await Seconds(0.3);
        await RightClickOnce(sneak: false);
        await Until(() => s.Client.World.GetBlock(board) == placed, 3, "Brett gesetzt");
        await Put(1, () => On()[Sandwiches.BaseSlot].Id == ItemIds.BreadSlice, "Scheibe liegt");
        await Seconds(0.6);
        Shot("94_brett_scheibe");
        await Put(2, () => On()[1].Id == ItemIds.CookedMeat, "Braten liegt");

        // mit Essen in der Hand lange drücken: es wird belegt, nicht gegessen
        s.Client.SelectSlot(3);
        await Seconds(0.3);
        RightButton(true);
        await Seconds(2.5);
        RightButton(false);
        await Until(() => On()[2].Id == ItemIds.Cheese, 3, "Käse liegt");
        if (s.Client.Inventory[3].Count != 2) Fail($"Langes Drücken am Brett: {s.Client.Inventory[3].Count} Käse statt 2 (mitgegessen?)");

        await Put(4, () => On()[3].Id == ItemIds.Carrot, "Möhre liegt");
        await Seconds(0.6);
        Shot("95_brett_belegt");
        await Put(1, () => On()[Sandwiches.TopSlot].Id == ItemIds.BreadSlice, "Deckel liegt");
        await Seconds(0.6);
        Shot("96_brett_sandwich");
        Note("Blickziel: " + s.Hud.LookAtText);

        // eine Stufe tiefer davor: der Stapel von der Seite
        var pit = new System.Collections.Generic.List<(BlockPos, ushort)>
        {
            (feet.Offset(0, -2, 0), BlockIds.Granite), (feet.Offset(0, -1, 0), BlockIds.Air),
        };
        server.SetBlocks([.. pit]);
        await Seconds(0.5);
        s.Player.Body.Position = new Vec3d(feet.X + 0.45, feet.Y - 1, feet.Z + 0.5);
        s.Player.Body.Pitch = -0.45;
        await Seconds(1);
        Shot("97_brett_seite");
        server.SetBlocks((feet.Offset(0, -1, 0), BlockIds.Granite));
        await Seconds(0.5);
        s.Player.Body.Position = stand;
        s.Player.Body.Pitch = -1.0;
        await Seconds(0.5);

        // nehmen mit leerer Hand
        await Put(8, () => s.Client.Inventory.CountOf(ItemIds.Sandwich) == 1, "Sandwich genommen");

        // Rührei aus der Schüssel, offen genommen
        await Put(1, () => On()[Sandwiches.BaseSlot].Id == ItemIds.BreadSlice, "neue Scheibe");
        await Put(5, () => On()[1].Id == scrambled.Id && s.Client.Inventory.CountOf(ItemIds.Bowl) == 1, "Rührei auf dem Brot, Schüssel zurück");
        await Seconds(0.6);
        Shot("98_brett_ruehrei");
        await Put(8, () => s.Client.Inventory.CountOf(ItemIds.OpenBread) == 1, "Rührei-Brot genommen");

        // andere Formen: Kohlblatt, Spiegelei, Beeren und Zwiebel
        server.SetSlotForTest("Probe", 2, new ItemStack(ItemIds.Cabbage, 1));
        server.SetSlotForTest("Probe", 3, new ItemStack(ItemIds.CookedEgg, 1));
        server.SetSlotForTest("Probe", 4, new ItemStack(ItemIds.Berries, 1));
        await Seconds(0.3);
        await Put(1, () => On()[Sandwiches.BaseSlot].Id == ItemIds.BreadSlice, "dritte Scheibe");
        await Put(2, () => On()[1].Id == ItemIds.Cabbage, "Kohl");
        await Put(3, () => On()[2].Id == ItemIds.CookedEgg, "Spiegelei");
        await Seconds(0.6);
        Shot("100_brett_kohl_ei");
        await Put(4, () => On()[3].Id == ItemIds.Berries, "Beeren");
        await Seconds(0.6);
        Shot("101_brett_beeren");
        await Put(8, () => On().All(x => x.IsEmpty), "Brett wieder leer");

        var club = s.Client.Inventory.Snapshot().First(x => x.Id == ItemIds.Sandwich);
        Note("Genommen: " + ItemRegistry.Describe(club));
        s.SetInventoryOpen(true);
        await Seconds(1);
        Shot("99_brett_inventar");
        s.SetInventoryOpen(false);
        server.SetBlocks((board, BlockIds.Air));
    }
}
