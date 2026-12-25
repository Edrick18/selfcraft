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
/// Mitspieler zeigen, was sie halten: Ein zweiter Spieler „Bernd“ tritt über das Netz bei, steht vor der Kamera und hält eine
/// Kupferspitzhacke und in der Nebenhand eine Fackel, danach Bretter; zuletzt bei Nacht.
/// </summary>
public partial class Probe
{
    private async Task OthersHold(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);

        var clear = new List<(BlockPos, ushort)>();
        for (int a = -6; a <= -1; a++)
        for (int sd = -4; sd <= 4; sd++)
        {
            clear.Add((At(a, sd, -1), BlockIds.Granite));
            for (int up = 0; up <= 3; up++) clear.Add((At(a, sd, up), BlockIds.Air));
        }
        server.SetBlocks([.. clear]);

        using var bernd = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10));
        // Bernds Nachrichten jedes Bild abholen, solange er da ist
        void PollBernd() => bernd.Poll(_ => { });
        GetTree().ProcessFrame += PollBernd;
        try
        {
            await Until(() => s.Others.Count == 1, 5, "Bernd ist zu sehen");
            var spot = new Vec3d(At(-3, 0).X + 0.5, feet.Y, At(-3, 0).Z + 0.5);
            // in kleinen Schritten hin (der Server lehnt große Sprünge ab), Blick zur Kamera (+X)
            var from = bernd.StartPosition;
            for (int k = 1; k <= 10; k++)
            {
                bernd.SendMove(from + (spot - from) * (k / 10.0), -MathF.PI / 2, 0);
                await Seconds(0.05);
            }

            ushort pick = Metals.Tool(Metal.Copper, MetalTool.Pickaxe);
            server.SetSlotForTest("Bernd", 0, new ItemStack(pick, 1));
            server.SetSlotForTest("Bernd", 1, new ItemStack(BlockIds.Torch, 4));
            await Until(() => bernd.Inventory[1].Id == BlockIds.Torch, 3, "Bernd hat die Fackeln");
            bernd.SelectSlot(1);
            bernd.SwapHands();
            await Until(() => bernd.OffHand.Id == BlockIds.Torch, 3, "Fackel in Bernds Nebenhand");
            bernd.SelectSlot(0);
            await Until(() => s.Others.HeldShown(bernd.PlayerId) == (pick, BlockIds.Torch), 3, "Figur zeigt Spitzhacke und Fackel");
            await Seconds(0.6);

            // Die Spitzhacke hängt an der rechten Hand: vor dem Körper, auf Hüfthöhe bis Brust, rechts von der Mitte
            if (s.Others.MainItemPosition(bernd.PlayerId) is not { } item) Fail("Spitzhacke nicht gezeichnet");
            else
            {
                var body = s.Renderer.ToLocal(spot);
                var rel = item - body;
                Note($"Spitzhacke relativ zu Bernd: ({rel.X:0.00}, {rel.Y:0.00}, {rel.Z:0.00})");
                // Bernd blickt nach +X, seine rechte Seite ist +Z
                if (rel.X < 0.1f || rel.Y < 0.5f || rel.Y > 1.6f || rel.Z < 0.1f) Fail("Spitzhacke nicht vorn rechts in Bernds Hand");
            }

            s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y + 0.2, feet.Z + 0.5);
            s.Player.Body.Yaw = MathF.PI / 2; // nach Westen (−X), zu Bernd
            s.Player.Body.Pitch = -0.1;
            await Seconds(0.8);
            Shot("151_mitspieler_vorn");

            // von der Seite (seine rechte Seite)
            s.Player.Body.Position = new Vec3d(spot.X + 0.3, feet.Y + 0.3, spot.Z + 2.6);
            s.Player.Body.Yaw = 0; // nach Norden (−Z), zu Bernd hin
            await Seconds(0.8);
            Shot("152_mitspieler_seite");

            // Block in der Hand
            server.SetSlotForTest("Bernd", 0, new ItemStack(BlockIds.Planks, 16));
            await Until(() => s.Others.HeldShown(bernd.PlayerId).Main == BlockIds.Planks, 3, "Figur zeigt Bretter");
            s.Player.Body.Position = new Vec3d(feet.X - 0.2, feet.Y + 0.2, feet.Z - 0.6);
            s.Player.Body.Yaw = MathF.PI / 2;
            await Seconds(0.8);
            Shot("153_mitspieler_block");

            // Nacht: Körper und Gegenstände dunkeln mit ab, die Fackel in der Hand bleibt ein Gegenstand (kein Licht)
            s.Client.SendChat("/zeit 0");
            await Until(() => Math.Abs(s.Client.Calendar.HourOfDay) < 0.2 || Math.Abs(s.Client.Calendar.HourOfDay - 24) < 0.2, 3, "Zeit auf Mitternacht");
            await Seconds(1.2);
            Shot("154_mitspieler_nacht");
            s.Client.SendChat("/zeit 12");
            await Until(() => Math.Abs(s.Client.Calendar.HourOfDay - 12) < 0.2, 3, "Zeit zurück auf 12 Uhr");

            // Hand leeren
            bernd.SelectSlot(5);
            await Until(() => s.Others.HeldShown(bernd.PlayerId).Main == 0, 3, "Figur mit leerer Haupthand");
        }
        finally
        {
            GetTree().ProcessFrame -= PollBernd;
        }
        bernd.Dispose();
        await Until(() => s.Others.Count == 0, 5, "Bernd ist gegangen");

        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }
}
