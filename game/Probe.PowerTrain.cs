using System;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Vintage-Treue 5 im Probelauf: Kraftweg vom kleinen Wasserrad über zwei Achsen und ein Winkelgetriebe nach unten in eine Handmühle,
/// alles dreht sichtbar; dazu eine zweite Handmühle, die mit gehaltener rechter Maustaste von Hand mahlt. Baut auf der Bühne von
/// <see cref="RotorsAndFirepit"/> auf (Spieler steht wieder am Ausgangspunkt).
/// </summary>
public partial class Probe
{
    private async Task PowerTrain(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);

        // Vom kleinen Wasserrad (Achse X) zwei Achsen nach Osten über die Rinnenwand, dann ein Getriebe nach unten in die Mühle
        var wheel = At(5, -4, 1);
        var axle = At(6, -4, 1);
        var gear = At(8, -4, 1);
        var mill = At(8, -4);
        var hand = At(2, -4);
        server.SetBlocks((axle, BlockIds.Axle), (At(7, -4, 1), BlockIds.Axle), (mill, BlockIds.Millstone), (hand, BlockIds.Millstone),
            (gear, PowerNet.Gear(1, 3)));
        await Until(() => s.Client.World.GetBlock(gear) == PowerNet.Gear(1, 3) && s.Client.World.GetBlock(hand) == BlockIds.Millstone, 3, "Kraftweg steht");
        server.PutInContainerForTest(mill, ContainerRules.MachineInSlot, new ItemStack(ItemIds.Wheat, 16));
        server.PutInContainerForTest(hand, ContainerRules.MachineInSlot, new ItemStack(ItemIds.Wheat, 8));

        await Until(() => server.PowerAt(mill).Supply > 0, 5, "Mühle bekommt Kraft vom Wasserrad über Achsen und Getriebe");
        Note($"Kraftweg: Wasserrad {server.PowerAt(wheel).Supply}, an der Mühle {server.PowerAt(mill).Supply} erzeugt, {server.PowerAt(mill).Demand} gebraucht; " +
             $"Handmühle allein {server.PowerAt(hand).Supply}");
        if (server.PowerAt(hand).Supply != 0) Fail("Handmühle ohne Achse hat Kraft");
        await Until(() => s.RotorView.SpeedAt(axle) > 0 && s.RotorView.SpeedAt(gear) > 0 && s.RotorView.SpeedAt(mill) > 0, 3, "Achse, Getriebe und Läuferstein drehen");
        float[] before = [s.RotorView.AngleAt(axle) ?? 0, s.RotorView.AngleAt(gear) ?? 0, s.RotorView.AngleAt(mill) ?? 0];
        await Seconds(1.2);
        float[] after = [s.RotorView.AngleAt(axle) ?? 0, s.RotorView.AngleAt(gear) ?? 0, s.RotorView.AngleAt(mill) ?? 0];
        string[] names = ["Achse", "Winkelgetriebe", "Läuferstein"];
        for (int i = 0; i < 3; i++)
        {
            float turned = MathF.Abs(after[i] - before[i]);
            Note($"{names[i]} hat sich um {turned:0.00} gedreht (Netz {s.RotorView.SpeedAt(axle):0.00} je Sekunde)");
            if (turned < 0.05f) Fail($"{names[i]} dreht sich nicht");
        }
        await Until(() => server.ContainerSlotsForTest(mill)[ContainerRules.MachineOutSlot].Count > 0, 12, "Mühle am Wasserrad mahlt");

        // Überblick über den Strang vom Rad zur Mühle: von oben auf der östlichen Rinnenwand
        s.Player.Body.Position = new Vec3d(feet.X + 6.5, feet.Y + 1, feet.Z + 0.5);
        s.Player.Body.Yaw = -0.25f;
        s.Player.Body.Pitch = -0.45;
        await Seconds(1.0);
        Shot("78_kraftweg");

        // Nah an Getriebe und Mühle
        s.Player.Body.Position = new Vec3d(feet.X + 7.5, feet.Y, feet.Z - 1.5);
        s.Player.Body.Yaw = -0.46f;
        s.Player.Body.Pitch = -0.3;
        await Seconds(1.0);
        Note("Blickziel: " + s.Hud.LookAtText);
        Shot("79_getriebe_muehle");

        // Handmühle von Hand: von oben auf den Läuferstein schauen und die rechte Maustaste halten
        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z - 3.5);
        s.Player.Body.Yaw = -MathF.PI / 2;
        s.Player.Body.Pitch = -0.3;
        await Until(() => s.Player.Target is { } t && t.Block == hand && t.NormalY == 1, 3, "Blick oben auf die Handmühle");
        await Seconds(0.3);
        Note("Blickziel: " + s.Hud.LookAtText);
        Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, ButtonIndex = MouseButton.Right, Pressed = true });
        await Seconds(2.0);
        if (s.Player.GrindingAt != hand) Fail("Halten der rechten Maustaste dreht die Handmühle nicht");
        Note($"Von Hand: Läuferstein dreht mit {s.RotorView.SpeedAt(hand) ?? 0:0.00} je Sekunde");
        Shot("80_handmuehle");
        await Until(() => server.ContainerSlotsForTest(hand)[ContainerRules.MachineOutSlot].Count > 0, 6, "von Hand gemahlen");
        Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, ButtonIndex = MouseButton.Right, Pressed = false });
        await Seconds(0.3);
        if (s.Client.Container is not null) Fail("Rechtsklick oben hat die Mühle geöffnet statt zu mahlen");
        Note($"Handmühle: {server.ContainerSlotsForTest(hand)[ContainerRules.MachineOutSlot].Count} Mehl von Hand");

        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }
}
