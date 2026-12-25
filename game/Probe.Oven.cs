using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Lehmbackofen: mit echten Klicks und Tasten setzen, befüllen, anzünden und öffnen (kalt, mit Feuer, das Fenster, die fertigen
/// Brotlaibe in der Nachhitze, mit dem Mindestmaß Holz).
/// </summary>
public partial class Probe
{
    private async Task Oven(GameSession s)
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
        var oven = feet.Offset(-2, 0, 0);
        // Öffnung nach Osten, zum Spieler (er schaut nach Westen, Richtung 3)
        ushort cold = Facings.Make(BlockIds.ClayOven, 3);
        var stand = new Vec3d(feet.X + 0.3, feet.Y, feet.Z + 0.5);
        s.Player.Body.Position = stand;
        s.Player.Body.Yaw = MathF.PI / 2;
        s.Player.Body.Pitch = -0.73; // auf den Boden, wo der Ofen hin soll

        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.Loaf, 2));
        server.SetSlotForTest("Probe", 1, new ItemStack(ItemIds.BreadSlice, 8));
        server.SetSlotForTest("Probe", 2, new ItemStack(BlockIds.ClayOven, 1));
        server.SetSlotForTest("Probe", 3, new ItemStack(ItemIds.Dough, 4));
        server.SetSlotForTest("Probe", 4, new ItemStack(ItemIds.Firewood, 6));
        server.SetSlotForTest("Probe", 5, new ItemStack(BlockIds.Torch, 1));
        await Seconds(1);

        // setzen wie ein Spieler: Ofen in die Hand, Rechtsklick auf den Boden
        s.Client.SelectSlot(2);
        await Seconds(0.3);
        await RightClickOnce(sneak: false);
        await Until(() => s.Client.World.GetBlock(oven) == cold, 3, "Ofen gesetzt, Öffnung zum Spieler");
        s.Player.Body.Pitch = -0.55;
        s.Client.SelectSlot(0);
        await Seconds(0.5);
        Shot("88_ofen_kalt");

        // Umschalt + Rechtsklick: zwei Scheite (so wenig wie das Fenster verspricht) und vier Teige von außen
        s.Client.SelectSlot(4);
        await Seconds(0.3);
        for (int i = 0; i < 2; i++) await RightClickOnce(sneak: true);
        await Until(() => server.ContainerSlotsForTest(oven)[Baking.FuelSlot] is { Id: ItemIds.Firewood, Count: 2 }, 3, "Umschalt + Rechtsklick legt Holz nach");
        s.Client.SelectSlot(3);
        await Seconds(0.3);
        for (int i = 0; i < Baking.Slots; i++) await RightClickOnce(sneak: true);
        await Until(() => server.ContainerSlotsForTest(oven).Skip(Baking.FirstSlot).All(x => x.Id == ItemIds.Dough), 3, "Umschalt + Rechtsklick schiebt Teig ein");


        // anzünden: mit der Fackel die rechte Maustaste halten
        s.Client.SelectSlot(5);
        await Seconds(0.3);
        RightButton(true);
        await Seconds(Selfcraft.Core.Server.GameServer.IgniteSeconds(cold) + 0.6);
        RightButton(false);
        await Until(() => Facings.Base(s.Client.World.GetBlock(oven)) == BlockIds.ClayOvenLit, 3, "Ofen brennt");
        s.Client.SelectSlot(0);
        await Seconds(3);
        Shot("89_ofen_feuer");

        await RightClickOnce(sneak: false);
        await Until(() => s.Client.Container?.Kind == ContainerKind.Oven, 3, "Rechtsklick öffnet das Fenster");
        await Seconds(1);
        Note($"Ofen im Feuer: {s.Client.Container!.Info}");
        Shot("90_ofen_fenster");

        await Until(() => Facings.Base(s.Client.World.GetBlock(oven)) == BlockIds.ClayOvenHot, 70, "Nachhitze nach zwei Scheiten");
        await Seconds(12);
        Note($"Ofen in der Nachhitze: {s.Client.Container?.Info}");
        Shot("91_ofen_nachhitze");
        s.SetInventoryOpen(false);

        await Until(() => server.ContainerSlotsForTest(oven).Skip(Baking.FirstSlot).All(x => x.Id == ItemIds.Loaf), 60, "vier Laibe gebacken");
        await Seconds(1);
        Shot("92_ofen_brot");

        // eine Stufe tiefer davor, für den Blick in die Öffnung
        var pit = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int a = -1; a <= 1; a++)
        for (int sd = -1; sd <= 1; sd++)
        {
            pit.Add((feet.Offset(a, -2, sd), BlockIds.Granite));
            pit.Add((feet.Offset(a, -1, sd), BlockIds.Air));
        }
        server.SetBlocks([.. pit]);
        await Seconds(0.5);
        s.Player.Body.Position = new Vec3d(feet.X + 0.2, feet.Y - 1, feet.Z + 0.5);
        s.Player.Body.Pitch = -0.2;
        await Seconds(1);
        Shot("93_ofen_brot_nah");
        server.SetBlocks((oven, BlockIds.Air));
    }

    private static void RightButton(bool pressed) =>
        Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, ButtonIndex = MouseButton.Right, Pressed = pressed });

    /// <summary>Ein kurzer Rechtsklick, mit <paramref name="sneak"/> bei gehaltener Umschalt-Taste.</summary>
    private async Task RightClickOnce(bool sneak)
    {
        if (sneak) Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Key.Shift, Pressed = true });
        await Seconds(0.1);
        RightButton(true);
        await Seconds(0.1);
        RightButton(false);
        await Seconds(0.1);
        if (sneak) Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Key.Shift, Pressed = false });
        await Seconds(0.3);
    }
}
