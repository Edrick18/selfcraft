using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Handmühle aus der Nähe: in Ruhe, von Hand gedreht, mit Kraft von oben, dazu ihr Fenster.</summary>
public partial class Probe
{
    private async Task Mills(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        var clear = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int a = -6; a <= 1; a++)
        for (int sd = -5; sd <= 5; sd++)
        {
            clear.Add((feet.Offset(a, -1, sd), BlockIds.Granite));
            for (int up = 0; up <= 4; up++) clear.Add((feet.Offset(a, up, sd), BlockIds.Air));
        }
        server.SetBlocks([.. clear]);
        var mill = feet.Offset(-2, 0, 0);
        server.SetBlocks((mill, BlockIds.Millstone));
        await Until(() => s.Client.World.GetBlock(mill) == BlockIds.Millstone, 3, "Handmühle steht");
        server.PutInContainerForTest(mill, ContainerRules.MachineInSlot, new ItemStack(ItemIds.Wheat, 32));
        server.ClearInventoryForTest("Probe");

        void Look(double back, double side, float yaw, double pitch)
        {
            s.Player.Body.Position = new Vec3d(mill.X + 0.5 + back, feet.Y, mill.Z + 0.5 + side);
            s.Player.Body.Yaw = yaw;
            s.Player.Body.Pitch = pitch;
        }

        await Until(() => s.Client.Displays.TryGetValue(mill, out var v) && v.Length == 2 && !v[0].IsEmpty, 3, "Korn im Auge zu sehen");
        if (s.RotorView.SpindleAt(mill)) Fail("Spindel ohne Achse zu sehen");

        // nah und von schräg vorn
        Look(1.6, 0, MathF.PI / 2, -0.62);
        await Seconds(1.2);
        Shot("81_muehle_vorn");
        Look(1.1, 1.1, MathF.PI / 4, -0.6);
        await Seconds(0.8);
        Shot("81_muehle_schraeg");
        Look(0.0, 1.6, 0, -0.62);
        await Seconds(0.8);
        Shot("81_muehle_seite");

        // von Hand mahlen: vier Bilder einer Umdrehung
        Look(1.3, 0, MathF.PI / 2, -0.58);
        await Until(() => s.Player.Target is { } t && t.Block == mill && t.NormalY == 1, 3, "Blick oben auf die Handmühle");
        Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, ButtonIndex = MouseButton.Right, Pressed = true });
        await Seconds(1.0);
        for (int i = 0; i < 4; i++)
        {
            Shot($"82_mahlen_{i}");
            await Seconds(0.23);
        }
        await Until(() => server.ContainerSlotsForTest(mill)[ContainerRules.MachineOutSlot].Count > 0, 6, "von Hand gemahlen");
        await Seconds(2.5);
        Note($"Mehlstaub: {s.QuernPuffs} Wölkchen");
        if (s.QuernPuffs == 0) Fail("beim Mahlen staubt nichts");
        Shot("82_mahlen_mehl");
        Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, ButtonIndex = MouseButton.Right, Pressed = false });
        await Seconds(0.8);
        Shot("83_muehle_nach_dem_mahlen");

        // viel Mehl (drei Häufchen), anderes Mahlgut und die Spindel unter einer Achse
        server.PutInContainerForTest(mill, ContainerRules.MachineOutSlot, new ItemStack(ItemIds.Flour, 30));
        await Until(() => s.Client.Displays.TryGetValue(mill, out var v) && v[1].Count == 30, 3, "30 Mehl zu sehen");
        Look(1.3, 1.0, MathF.PI / 3.4f, -0.62);
        await Seconds(0.6);
        Shot("83_muehle_viel_mehl");
        server.PutInContainerForTest(mill, ContainerRules.MachineInSlot, new ItemStack(ItemIds.CalcinedFlint, 8));
        server.PutInContainerForTest(mill, ContainerRules.MachineOutSlot, new ItemStack(ItemIds.FlintPowder, 30));
        await Seconds(0.8);
        Shot("83_muehle_feuerstein");
        server.SetBlocks((mill.Offset(0, 1, 0), BlockIds.AxleY));
        await Until(() => s.RotorView.SpindleAt(mill), 3, "Spindel unter der Achse");
        await Seconds(0.5);
        Shot("83_muehle_mit_achse");
        server.SetBlocks((mill.Offset(0, 1, 0), BlockIds.Air));
        await Until(() => !s.RotorView.SpindleAt(mill), 3, "Spindel wieder weg");

        // in der Hand
        server.SetSlotForTest("Probe", 0, new ItemStack(BlockIds.Millstone, 1));
        await Until(() => s.Client.Inventory[0].Id == BlockIds.Millstone, 3, "Mühle im Fach");
        s.Client.SelectSlot(0);
        await Seconds(0.8);
        Shot("83_muehle_in_der_hand");
        server.ClearInventoryForTest("Probe");
        server.PutInContainerForTest(mill, ContainerRules.MachineInSlot, new ItemStack(ItemIds.Wheat, 20));
        server.PutInContainerForTest(mill, ContainerRules.MachineOutSlot, new ItemStack(ItemIds.Flour, 5));
        await Seconds(0.5);
        Look(1.3, 0, MathF.PI / 2, -0.58);

        // das Fenster
        s.Client.UseBlock(mill);
        await Until(() => s.Client.Container?.Kind == ContainerKind.Mill, 3, "Mühlenfenster offen");
        await Seconds(0.8);
        Note($"Mühlenfenster: {s.InventoryScreen.RecipeRowsShown} Rezeptzeilen, hervorgehoben: {string.Join(", ", s.InventoryScreen.RecipeRowLit.Select(i => ItemRegistry.Get(i).Name))}");
        if (s.InventoryScreen.RecipeRowsShown != 4 || !s.InventoryScreen.RecipeRowLit.Contains(ItemIds.Wheat) || s.InventoryScreen.RecipeRowLit.Contains(ItemIds.Bone))
            Fail("Mühlenfenster zeigt die Rezepte nicht wie erwartet");
        Shot("84_muehlenfenster");
        s.SetInventoryOpen(false);
        await Seconds(0.5);

        // die anderen Maschinenfenster: Sägewerk, Drahtzieherei, Hammerwerk (mit Luppe auf dem Amboss davor)
        server.SetBlocks((mill, BlockIds.Air));
        var saw = feet.Offset(-2, 0, -2);
        var wire = feet.Offset(-2, 0, 0);
        var hammer = feet.Offset(-2, 0, 2);
        var anvil = hammer.Offset(0, 0, -1);
        server.SetBlocks((saw, BlockIds.Sawmill), (wire, BlockIds.WireDrawer), (anvil, BlockIds.BronzeAnvil),
            (hammer, MachineFacings.Make(BlockIds.TripHammer, 0)));
        await Until(() => s.Client.World.GetBlock(saw) == BlockIds.Sawmill && s.Client.World.GetBlock(anvil) == BlockIds.BronzeAnvil, 3, "Maschinen stehen");
        server.PutInContainerForTest(saw, ContainerRules.MachineInSlot, new ItemStack(BlockIds.Log, 8));
        server.PutInContainerForTest(anvil, ContainerRules.AnvilInputSlot, Heat.With(new ItemStack(ItemIds.Bloom, 1), 1200));
        Look(0, 0, MathF.PI / 2, -0.3);
        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        await Seconds(0.5);

        foreach (var (pos, kind, rows, name) in new[]
                 {
                     (saw, ContainerKind.Sawmill, 2, "saegewerk"), (wire, ContainerKind.WireDrawer, 1, "drahtzieherei"),
                     (hammer, ContainerKind.TripHammer, 3, "hammerwerk"),
                 })
        {
            s.Client.UseBlock(pos);
            await Until(() => s.Client.Container?.Kind == kind, 3, $"Fenster: {name}");
            await Seconds(1.5); // einmal Weiterblättern
            string lit = string.Join(", ", s.InventoryScreen.RecipeRowLit.Select(i => ItemRegistry.Get(i).Name));
            Note($"Fenster {name}: {s.InventoryScreen.RecipeRowsShown} Zeilen, hervorgehoben: {lit} · {s.Client.Container!.Info.Replace("\n", " / ")}");
            if (s.InventoryScreen.RecipeRowsShown != rows) Fail($"{name}: {s.InventoryScreen.RecipeRowsShown} Rezeptzeilen statt {rows}");
            Shot($"85_fenster_{name}");
            s.SetInventoryOpen(false);
            await Seconds(0.4);
        }
        server.SetBlocks((saw, BlockIds.Air), (wire, BlockIds.Air), (anvil, BlockIds.Air), (hammer, BlockIds.Air));

        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Pitch = 0;
        await Seconds(0.3);
    }
}
