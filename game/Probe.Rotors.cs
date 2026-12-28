using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Vintage-Treue 4 im Probelauf: kleines und großes Wasserrad in fließendem Wasser, Windrotoren mit Segeln, Feuerstelle als Modell.</summary>
public partial class Probe
{
    private async Task RotorsAndFirepit(GameSession s)
    {
        var server = s.Server!;

        // Bühne um den Spieler, Blick nach +X: Steinboden, darüber Luft
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);
        var stage = new List<(BlockPos, ushort)>();
        for (int a = -5; a <= 12; a++)
        for (int sd = -9; sd <= 9; sd++)
        {
            stage.Add((At(a, sd, -2), BlockIds.Stone));
            stage.Add((At(a, sd, -1), BlockIds.Stone));
            for (int up = 0; up <= 12; up++) stage.Add((At(a, sd, up), BlockIds.Air));
        }
        server.SetBlocks(stage.ToArray());
        await Until(() => s.Client.World.GetBlock(At(10, 0, -1)) == BlockIds.Stone && s.Client.World.GetBlock(At(10, 0, 12)) == BlockIds.Air, 4, "Bühne frei");

        // Zwei Rinnen quer zum Blick, je mit einer Quelle am Ende: das Wasser fließt unter den Rädern entlang
        var parts = new List<(BlockPos, ushort)>();
        for (int sd = -8; sd <= 8; sd++)
        {
            parts.Add((At(4, sd), BlockIds.Stone));
            parts.Add((At(6, sd), BlockIds.Stone));
        }
        parts.Add((At(5, -8), BlockIds.Stone));
        parts.Add((At(5, 0), BlockIds.Stone));
        parts.Add((At(5, 8), BlockIds.Stone));
        var small = At(5, -4, 1);
        var large = At(5, 4, 2);
        parts.Add((small, BlockIds.WaterWheel)); // Achse X
        parts.Add((large, Rotors.Make(RotorKind.WaterLarge, 0, Rotors.LargeWheelStages)));
        // Windrotoren auf Pfosten mit Achse dahinter, frei bis zum Himmel; die vollen Segel reichen 5 und 10 Blöcke weit und brauchen Platz
        var windSmall = At(10, -10, 7);
        var windLarge = At(10, 6, 12);
        for (int sd = -17; sd <= 18; sd++)
        for (int up = 0; up <= 30; up++)
        {
            parts.Add((At(10, sd, up), BlockIds.Air));
            if (up < 12) parts.Add((At(11, sd, up), BlockIds.Air));
        }
        parts.Add((At(11, -10, -1), BlockIds.Stone));
        parts.Add((windSmall, Rotors.Make(RotorKind.WindSmall, 0, Rotors.SmallSailSets)));
        parts.Add((windLarge, Rotors.Make(RotorKind.WindLarge, 0, Rotors.LargeSailSets)));
        parts.Add((At(11, -10, 7), BlockIds.Axle));
        parts.Add((At(11, 6, 12), BlockIds.Axle));
        for (int up = 0; up < 7; up++) parts.Add((At(11, -10, up), BlockIds.Planks));
        for (int up = 0; up < 12; up++) parts.Add((At(11, 6, up), BlockIds.Planks));
        for (int up = 31; up <= 60; up++)
        {
            parts.Add((At(10, -10, up), BlockIds.Air));
            parts.Add((At(10, 6, up), BlockIds.Air));
        }
        // Feuerstellen in einer Reihe vor dem Spieler: im Bau mit zwei Scheiten, fertig, brennend, Glut
        parts.Add((At(2, -2), Firepits.BuildBlock(2)));
        parts.Add((At(2, -1), BlockIds.Campfire));
        parts.Add((At(2, 0), BlockIds.CampfireLit));
        parts.Add((At(2, 1), BlockIds.CampfireEmbers));
        server.SetBlocks(parts.ToArray());
        await Until(() => s.Client.World.GetBlock(windLarge) == Rotors.Make(RotorKind.WindLarge, 0, Rotors.LargeSailSets), 4, "Räder stehen");
        server.SetBlocks((At(5, -7), BlockIds.Water), (At(5, 1), BlockIds.Water));

        await Until(() => server.PowerAt(small).Supply > 0 && server.PowerAt(large).Supply > 0, 15, "Wasser treibt beide Räder");
        await Until(() => s.RotorView.Count >= 4, 3, "Räder werden gezeichnet");
        float[] before = [s.RotorView.AngleAt(small) ?? 0, s.RotorView.AngleAt(large) ?? 0, s.RotorView.AngleAt(windSmall) ?? 0, s.RotorView.AngleAt(windLarge) ?? 0];
        await Seconds(1.5);
        float[] after = [s.RotorView.AngleAt(small) ?? 0, s.RotorView.AngleAt(large) ?? 0, s.RotorView.AngleAt(windSmall) ?? 0, s.RotorView.AngleAt(windLarge) ?? 0];
        Note($"Kraft: kleines Wasserrad {server.PowerAt(small).Supply}, großes {server.PowerAt(large).Supply}, " +
             $"Windrotor {server.PowerAt(windSmall).Supply}, großer Windrotor {server.PowerAt(windLarge).Supply}; gezeichnete Räder {s.RotorView.Count}");
        string[] names = ["kleines Wasserrad", "großes Wasserrad", "Windrotor", "großer Windrotor"];
        for (int i = 0; i < 4; i++)
        {
            float turned = MathF.Abs(after[i] - before[i]);
            Note($"{names[i]} hat sich um {turned:0.00} gedreht");
            if (turned < 0.05f) Fail($"{names[i]} dreht sich nicht");
        }
        if (server.PowerAt(windSmall).Supply <= 0 || server.PowerAt(windLarge).Supply <= 0) Fail("Windrotoren geben keine Kraft");

        s.Player.Body.Yaw = -MathF.PI / 2;
        s.Player.Body.Pitch = -0.12;
        await Seconds(1.0);
        Shot("75_wasserraeder");

        // Wasserrad: dreht mit dem Strom, spritzt, steht auf Lagerböcken und sagt beim Anschauen, was es tut
        foreach (var (wheel, name) in new[] { (small, "kleine"), (large, "große") })
        {
            int sense = WaterWheels.Sense(s.Client.World, wheel, Rotors.State(s.Client.World.GetBlock(wheel)));
            int? turn = s.RotorView.TurnAt(wheel, 0);
            Note($"Strömung verlangt am {name}n Rad Drehsinn {sense}, es dreht mit {turn}");
            if (sense == 0 || turn != sense) Fail($"das {name} Wasserrad dreht gegen den Strom");
        }
        int splashes = s.PaddleSplashes;
        await Until(() => s.PaddleSplashes >= splashes + 8, 8, "Schaufeln spritzen");

        s.Player.Body.Position = new Vec3d(feet.X + 2.5, feet.Y, small.Z + 0.5);
        await Seconds(0.3);
        await AimAt(s, small, 8, 8, 8);
        await Seconds(0.8);
        Note("Blickziel Wasserrad: " + s.Hud.LookAtText.Replace("\n", " / "));
        if (!s.Hud.LookAtText.Contains("Gibt 6 von 6 Kraft")) Fail("Blickziel sagt nicht, wie viel Kraft das Rad gibt");
        Shot("75b_wasserrad_vorn");

        // schräg von oben: Lagerböcke bis in die Rinne, Schaufeln im Wasser
        foreach (var (side, hub, shot) in new[] { (-7, small, "75c_wasserrad_klein_schraeg"), (8, large, "75d_wasserrad_gross_schraeg") })
        {
            server.SetBlocks((At(2, side), BlockIds.Granite), (At(2, side, 1), BlockIds.Granite));
            s.Player.Body.Position = new Vec3d(feet.X + 2.5, feet.Y + 2, feet.Z + side + 0.5);
            await Seconds(0.4);
            await AimAt(s, hub, 8, 2, 8);
            await Seconds(0.7);
            Shot(shot);
            server.SetBlocks((At(2, side), BlockIds.Air), (At(2, side, 1), BlockIds.Air));
        }
        // von der Rinnenwand aus: hier tauchen die Schaufeln ein
        s.Player.Body.Position = new Vec3d(feet.X + 4.35, feet.Y + 1, small.Z - 1.9);
        await Seconds(0.4);
        await AimAt(s, At(5, -5), 8, 14, 8);
        await Seconds(0.5);
        splashes = s.PaddleSplashes;
        await Until(() => s.PaddleSplashes > splashes + 2, 5, "Spritzer am kleinen Rad");
        await Seconds(0.1);
        Shot("75e_wasserrad_spritzer");
        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Yaw = -MathF.PI / 2;
        await Seconds(0.3);

        s.Player.Body.Position = new Vec3d(feet.X - 4.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Pitch = 0.45;
        await Seconds(1.2);
        Shot("76_windrotoren");

        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Pitch = -0.75;
        await Seconds(1.0);
        Shot("77_feuerstelle_3d");
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }
}
