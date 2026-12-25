using System;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Vintage-Treue 6, Teil 2 im Probelauf: rechts hinter dem Spieler zwei Stränge auf einer ebenen Fläche. Vorn eine Dampfmaschine über
/// Achse, Bremse und Übertragung mit Kupplung zu einer frei stehenden Handmühle; dahinter eine zweite Dampfmaschine, die von unten ein
/// großes Zahnrad antreibt, an dessen Rand zwei Achsen 5,5-mal so schnell drehen.
/// </summary>
public partial class Probe
{
    private async Task PowerParts(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);

        // Fläche: Granit, darüber Luft
        var stage = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int a = -10; a <= -1; a++)
        for (int sd = 8; sd <= 17; sd++)
        {
            stage.Add((At(a, sd, -1), BlockIds.Granite));
            for (int up = 0; up <= 4; up++) stage.Add((At(a, sd, up), BlockIds.Air));
        }

        // Strang A: Dampfmaschine → Achse → Bremse → Übertragung (Kupplung daneben) → Achse → Winkelgetriebe nach oben → Handmühle
        const int rowA = 10;
        var engineA = At(-2, rowA);
        var axleA = At(-3, rowA);
        var brake = At(-4, rowA);
        var trans = At(-5, rowA);
        var clutch = At(-5, rowA + 1);
        var axleA2 = At(-6, rowA);
        var gearA = At(-7, rowA);
        var mill = At(-7, rowA, 1);
        stage.Add((At(-2, rowA, -1), BlockIds.Water));
        stage.Add((engineA, Facings.Make(BlockIds.SteamEngine, 3))); // Rückseite Westen zur Achse
        stage.Add((axleA, BlockIds.Axle));
        stage.Add((brake, PowerNet.Brake(0, false)));
        stage.Add((trans, PowerNet.Transmission(0, false)));
        stage.Add((clutch, BlockIds.Clutch));
        stage.Add((axleA2, BlockIds.Axle));
        stage.Add((gearA, PowerNet.Gear(0, 2)));
        stage.Add((mill, BlockIds.Millstone));

        // Strang B: Dampfmaschine (Rückseite Westen) → Winkelgetriebe nach oben → senkrechte Welle → großes Zahnrad, am Rand zwei Achsen nach Westen
        const int rowB = 15;
        var engineB = At(-3, rowB);
        var large = At(-4, rowB, 2);
        var rim = At(-5, rowB, 2);
        stage.Add((At(-3, rowB, -1), BlockIds.Water));
        stage.Add((engineB, Facings.Make(BlockIds.SteamEngine, 3)));
        stage.Add((At(-4, rowB), PowerNet.Gear(0, 2)));
        stage.Add((At(-4, rowB, 1), BlockIds.AxleY));
        stage.Add((large, BlockIds.LargeGear));
        stage.Add((rim, BlockIds.Axle));
        stage.Add((At(-6, rowB, 2), BlockIds.Axle));
        server.SetBlocks([.. stage]);
        await Until(() => s.Client.World.GetBlock(mill) == BlockIds.Millstone && s.Client.World.GetBlock(large) == BlockIds.LargeGear
                          && s.Client.World.GetBlock(clutch) == BlockIds.Clutch, 3, "Stränge stehen");

        foreach (var e in new[] { engineA, engineB })
        {
            server.PutInContainerForTest(e, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 20));
            server.LightForTest(e);
        }
        await Until(() => server.PowerAt(brake).Supply == Mechanics.SteamEnginePower && server.PowerAt(large).Supply == Mechanics.SteamEnginePower,
            5, "beide Dampfmaschinen geben Kraft");
        if (server.PowerAt(mill).Supply != 0) Fail("Übertragung ohne eingerückte Kupplung leitet Kraft");

        // Großes Zahnrad: der Rand dreht 5,5-mal so schnell wie die Welle
        await Until(() => s.RotorView.SpeedAt(large) > 0 && s.RotorView.SpeedAt(rim) > 0, 3, "großes Zahnrad und Randachse drehen");
        float shaft = s.RotorView.SpeedAt(large) ?? 0, edge = s.RotorView.SpeedAt(rim) ?? 0;
        Note($"Großes Zahnrad: Welle {shaft:0.00}, Rand {edge:0.00} je Sekunde (× {edge / shaft:0.00}); Bedarf {server.PowerAt(large).Demand:0.##}");
        if (MathF.Abs(edge / shaft - PowerNet.LargeGearRatio) > 0.05f) Fail("Rand dreht nicht 5,5-mal so schnell wie die Welle");

        async Task Look(double ahead, double side, double up, float yaw, double pitch, string shot)
        {
            s.Player.Body.Position = new Vec3d(feet.X + ahead, feet.Y + up, feet.Z + side);
            s.Player.Body.Yaw = yaw;
            s.Player.Body.Pitch = pitch;
            await Seconds(0.8);
            Shot(shot);
        }
        float west = MathF.PI / 2;

        // Von schräg oben auf das große Zahnrad
        await Look(-0.2, 15.5, 1.6, west, -0.12, "86_grosses_zahnrad");

        // Strang A getrennt: Kupplung ausgerückt, die Mühle bekommt nichts
        await Look(-0.6, 12.8, 0.8, west - 0.55f, -0.4, "87_bremse_kupplung_getrennt");
        s.Client.UseBlock(clutch);
        await Until(() => s.Client.World.GetBlock(clutch) == BlockIds.ClutchEngaged && s.Client.World.GetBlock(trans) == PowerNet.Transmission(0, true),
            3, "Kupplung eingerückt, Übertragung verbunden");
        await Until(() => server.PowerAt(mill).Supply == Mechanics.SteamEnginePower, 3, "Mühle bekommt Kraft über die Übertragung");
        server.PutInContainerForTest(mill, ContainerRules.MachineInSlot, new ItemStack(ItemIds.Wheat, 16));
        await Until(() => s.RotorView.SpeedAt(mill) > 0 && s.RotorView.SpeedAt(trans) > 0, 3, "Übertragung und Läuferstein drehen");
        await Until(() => server.ContainerSlotsForTest(mill)[ContainerRules.MachineOutSlot].Count > 0, 12, "Mühle mahlt");
        Note($"Strang A: Bedarf {server.PowerAt(mill).Demand:0.##}, Anteil {server.PowerAt(mill).Ratio:0.00}, " +
             $"{server.ContainerSlotsForTest(mill)[ContainerRules.MachineOutSlot].Count} Mehl");
        await Look(-0.6, 12.8, 0.8, west - 0.55f, -0.4, "88_kupplung_eingerueckt");

        // Bremse anziehen: der ganze Strang steht
        s.Client.UseBlock(brake);
        await Until(() => s.Client.World.GetBlock(brake) == PowerNet.Brake(0, true) && server.PowerAt(mill).Ratio == 0, 3, "Bremse angezogen");
        await Until(() => s.RotorView.SpeedAt(axleA) == 0 && s.RotorView.SpeedAt(mill) == 0, 3, "Strang steht still");
        s.Player.Body.Position = new Vec3d(feet.X - 2.5, feet.Y, feet.Z + rowA + 2.5);
        s.Player.Body.Yaw = 0.55f;
        s.Player.Body.Pitch = -0.6;
        await Seconds(0.8);
        Note("Blickziel: " + s.Hud.LookAtText);
        Shot("89_bremse_angezogen");
        s.Client.UseBlock(brake);
        await Until(() => s.Client.World.GetBlock(brake) == PowerNet.Brake(0, false) && server.PowerAt(mill).Ratio > 0, 3, "Bremse gelöst");

        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }
}
