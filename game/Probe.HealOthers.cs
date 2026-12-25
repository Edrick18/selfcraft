using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Andere Spieler verarzten: Der Mitspieler „Bernd“ tritt über das Netz bei, steht zwei Blöcke vor der Kamera und ist verletzt. Der Probe-Spieler hält einen
/// Leinenverband. Zielt er an Bernd vorbei, ist niemand im Fadenkreuz (<c>TreatAim</c> = -1); zielt er auf ihn (<c>heilmittel_andere_zielen</c>) und hält die rechte
/// Taste (<c>heilmittel_andere_mitte</c>), läuft der Fortschritt auf Bernd (<c>TreatTarget</c>), und nach der Anwendung steigt Bernds Leben, ein Verband des
/// Probe-Spielers ist weg, und der Probe-Spieler bleibt unverletzt (<c>heilmittel_andere_danach</c>). Mit Umschalt gilt immer er selbst (bei vollem Leben
/// geschieht nichts), und eine Wand dazwischen verhindert das Zielen. Zuletzt dasselbe mit der Wundsalbe (die Schüssel bleibt beim Heiler,
/// <c>heilmittel_andere_salbe</c>). Alle Bilder zeigen die Sicht des Heilers.
/// </summary>
public partial class Probe
{
    private async Task HealOthersLook(GameSession s)
    {
        var server = s.Server!;
        var client = s.Client;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);

        void Mouse(bool pressed) =>
            Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, ButtonIndex = MouseButton.Right, Pressed = pressed });
        void ShiftKey(bool pressed) =>
            Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Key.Shift, Keycode = Key.Shift, Pressed = pressed });

        // ebener, freier Boden westlich der Kamera
        var clear = new List<(BlockPos, ushort)>();
        for (int a = -6; a <= 1; a++)
        for (int sd = -5; sd <= 5; sd++)
        {
            clear.Add((At(a, sd, -1), BlockIds.Granite));
            for (int up = 0; up <= 4; up++) clear.Add((At(a, sd, up), BlockIds.Air));
        }
        server.SetBlocks([.. clear]);
        var home = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Position = home;
        s.Player.Body.Yaw = MathF.PI / 2; // nach Westen (−X), zu Bernd
        s.Player.Body.Pitch = -0.1;
        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1500); // nach einem langen Lauf verhungert der Heiler sonst und braucht den Verband selbst
        client.SendChat("/heilen");
        client.SendChat("/wetter klar");
        client.SendChat("/zeit 12");
        await Until(() => client.Stats is { } st && st.Health >= st.MaxHealth - 0.01f && st.Regen < 0.05f, 5, "Leben voll");
        await Seconds(0.5);

        using var bernd = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10));
        void PollBernd() => bernd.Poll(_ => { });
        GetTree().ProcessFrame += PollBernd;
        try
        {
            await Until(() => s.Others.Count == 1, 5, "Bernd ist zu sehen");
            var spot = new Vec3d(At(-2, 0).X + 0.5, feet.Y, At(-2, 0).Z + 0.5);
            var from = bernd.StartPosition;
            for (int k = 1; k <= 10; k++)
            {
                bernd.SendMove(from + (spot - from) * (k / 10.0), -MathF.PI / 2, 0); // Blick zur Kamera (+X)
                await Seconds(0.05);
            }
            server.ClearInventoryForTest("Bernd");
            await Until(() => server.PositionForTest("Bernd") is { } bp && (bp - spot).Length < 0.3, 4, "Bernd steht zwei Blöcke vor der Kamera");
            await Until(() => server.PositionForTest("Probe") is { } pp && (pp - home).Length < 0.5, 4, "der Server kennt den Standort des Heilers");

            // Bernd ist verletzt, der Heiler hält einen Leinenverband
            server.SetHealthForTest("Bernd", 5);
            await Until(() => bernd.Stats is { } bs && bs.Health < 5.6f && bs.Regen < 0.05f, 4, "Bernd ist verletzt");
            server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.LinenBandage, 3));
            // erst das Inventar abwarten: es trägt das gemerkte Fach des Servers aus früheren Schritten und überschriebe sonst die Wahl
            await Until(() => client.Inventory[0].Id == ItemIds.LinenBandage, 3, "Leinenverband im Fach");
            client.SelectSlot(0);
            await Until(() => s.Player.HeldShown == ItemIds.LinenBandage && client.Inventory.CountOf(ItemIds.LinenBandage) == 3, 3, "Leinenverband in der Hand");

            // an Bernd vorbei: niemand im Fadenkreuz
            s.Player.Body.Yaw = MathF.PI / 2 + 1.0;
            await Seconds(0.4);
            if (s.Player.TreatAim != -1) Fail("Verarzten anderer: das Fadenkreuz zeigt an Bernd vorbei und trifft doch jemanden");
            s.Player.Body.Yaw = MathF.PI / 2;
            await Until(() => s.Player.TreatAim == bernd.PlayerId, 3, "Fadenkreuz auf Bernd");
            await Seconds(0.6);
            Shot("heilmittel_andere_zielen");
            float healerBefore = client.Stats!.Health;
            float berndBefore = bernd.Stats!.Health;

            // rechte Taste halten: der Fortschritt läuft auf Bernd
            Mouse(true);
            await Until(() => s.Player.TreatTarget == bernd.PlayerId, 3, "die Anwendung läuft auf Bernd");
            await Seconds(0.8);
            if (s.Player.EatProgress < 0.15) Fail($"Verarzten anderer: nach 0,8 s Fortschritt {s.Player.EatProgress:0.00}");
            Shot("heilmittel_andere_mitte");
            await Until(() => client.Inventory.CountOf(ItemIds.LinenBandage) == 2, 4, "ein Verband verbraucht");
            Mouse(false);
            await Until(() => bernd.Stats is { } after && after.Health >= berndBefore + 2.5f && after.Regen > 0.5f, 4, "Bernd bekommt drei sofort, den Rest über Zeit");
            await Until(() => s.Player.TreatTarget == -1, 2, "nach dem Loslassen verarztet niemand mehr");
            if (client.Stats!.Health < healerBefore - 0.01f || client.Stats.Regen > 0.05f) Fail("Verarzten anderer: der Heiler selbst wurde mitverarztet");
            await Seconds(0.6);
            Shot("heilmittel_andere_danach");
            Note($"Verarzten anderer: Bernd {berndBefore:0.0} → {bernd.Stats!.Health:0.0}, Heiler {client.Stats.Health:0.0}, Verbände {client.Inventory.CountOf(ItemIds.LinenBandage)}");

            // Umschalt: immer er selbst, und er ist unverletzt, also geschieht nichts
            int bandages = client.Inventory.CountOf(ItemIds.LinenBandage);
            ShiftKey(true);
            Mouse(true);
            await Seconds(Healing.Pause + 0.6);
            if (s.Player.TreatAim != -1 || s.Player.TreatTarget != -1) Fail("Verarzten anderer: mit Umschalt wurde auf Bernd gezielt");
            await Seconds(2.5);
            if (client.Inventory.CountOf(ItemIds.LinenBandage) != bandages) Fail("Verarzten anderer: mit Umschalt und vollem Leben wurde ein Verband verbraucht");
            Mouse(false);
            ShiftKey(false);
            await Until(() => s.Player.TreatAim == bernd.PlayerId, 3, "Fadenkreuz wieder auf Bernd");

            // eine Wand dazwischen: kein Zielen
            var wall = new List<(BlockPos, ushort)>();
            for (int sd = -1; sd <= 1; sd++)
            for (int up = 0; up <= 2; up++) wall.Add((At(-1, sd, up), BlockIds.Planks));
            server.SetBlocks([.. wall]);
            await Until(() => client.World.GetBlock(At(-1, 0, 1)) == BlockIds.Planks, 3, "Wand steht");
            await Seconds(0.4);
            if (s.Player.TreatAim != -1) Fail("Verarzten anderer: durch die Wand gezielt");
            Mouse(true);
            await Seconds(2.5);
            Mouse(false);
            if (client.Inventory.CountOf(ItemIds.LinenBandage) != bandages) Fail("Verarzten anderer: durch die Wand wurde ein Verband verbraucht");
            Shot("heilmittel_andere_wand");
            server.SetBlocks([.. wall.Select(w => (w.Item1, BlockIds.Air))]);
            await Until(() => client.World.GetBlock(At(-1, 0, 1)) == BlockIds.Air, 3, "Wand weg");

            // die Wundsalbe: streichen, die Schüssel bleibt beim Heiler
            await Seconds(Healing.Pause);
            server.SetHealthForTest("Bernd", 4);
            await Until(() => bernd.Stats is { } hurt && hurt.Health < 4.6f, 4, "Bernd ist wieder verletzt");
            server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.WoundSalve, 2));
            await Until(() => s.Player.HeldShown == ItemIds.WoundSalve, 3, "Wundsalbe in der Hand");
            await Until(() => s.Player.TreatAim == bernd.PlayerId, 3, "Fadenkreuz auf Bernd mit der Salbe");
            Mouse(true);
            await Until(() => s.Player.TreatTarget == bernd.PlayerId, 3, "die Salbe läuft auf Bernd");
            await Seconds(1.2);
            Shot("heilmittel_andere_salbe");
            await Until(() => client.Inventory.CountOf(ItemIds.WoundSalve) == 1, 5, "eine Salbe verbraucht");
            Mouse(false);
            await Until(() => client.Inventory.CountOf(ItemIds.Bowl) == 1, 3, "die Schüssel bleibt beim Heiler");
            await Until(() => bernd.Stats is { Health: > 5.5f, Regen: > 5f }, 4, "Bernd: zwei sofort, acht über Zeit");
            if (bernd.Inventory.CountOf(ItemIds.Bowl) != 0) Fail("Verarzten anderer: die Schüssel landete bei Bernd");
            await Seconds(0.4);
        }
        finally
        {
            Mouse(false);
            ShiftKey(false);
            GetTree().ProcessFrame -= PollBernd;
        }
        bernd.Dispose();
        await Until(() => s.Others.Count == 0, 5, "Bernd ist gegangen");

        // aufräumen
        server.ClearInventoryForTest("Probe");
        client.SendChat("/heilen");
        s.Player.Body.Position = home;
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.4);
        Note("Verarzten anderer: Zielen, Anwendung auf Bernd, Umschalt, Wand und Wundsalbe geprüft");
    }
}
