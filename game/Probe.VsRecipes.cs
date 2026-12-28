using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Angleichungen an Vintage Story im Probelauf: das kleine Wasserrad in seinen Baustufen und der Radleuchter mit keiner, zwei, fünf und acht Kerzen.</summary>
public partial class Probe
{
    private async Task VsRecipeModels(GameSession s)
    {
        var server = s.Server!;

        // Bühne um den Spieler, Blick nach +X: Steinboden, darüber Luft
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);
        var stage = new List<(BlockPos, ushort)>();
        for (int a = -3; a <= 9; a++)
        for (int sd = -9; sd <= 9; sd++)
        {
            stage.Add((At(a, sd, -1), BlockIds.Stone));
            for (int up = 0; up <= 7; up++) stage.Add((At(a, sd, up), BlockIds.Air));
        }
        server.SetBlocks(stage.ToArray());
        await Until(() => s.Client.World.GetBlock(At(9, 0, -1)) == BlockIds.Stone && s.Client.World.GetBlock(At(9, 0, 7)) == BlockIds.Air, 4, "Bühne frei");

        // Hinten die Baustufen nebeneinander (Achse X), ganz rechts das fertige Rad
        var parts = new List<(BlockPos, ushort)>();
        for (int k = 0; k < Rotors.SmallStages.Length; k++)
            parts.Add((At(7, -7 + 3 * k, 1), (ushort)(BlockIds.WheelBuildFirst + 2 * k)));
        parts.Add((At(7, -7 + 3 * Rotors.SmallStages.Length, 1), BlockIds.WaterWheel));
        // Vorn hängen die Leuchter unter einem Balken
        int[] candles = [0, 2, 5, 8];
        for (int sd = -4; sd <= 4; sd++) parts.Add((At(3, sd, 3), BlockIds.Planks));
        for (int i = 0; i < candles.Length; i++) parts.Add((At(3, -3 + 2 * i, 2), Lamps.WithCandles(candles[i])));
        server.SetBlocks(parts.ToArray());
        await Until(() => s.Client.World.GetBlock(At(3, 3, 2)) == Lamps.WithCandles(8), 4, "Leuchter hängen");
        await Seconds(1.0);

        s.Player.Body.Yaw = -MathF.PI / 2;
        s.Player.Body.Pitch = 0.08;
        await Seconds(1.5);
        Shot("vs_rezepte_modelle");
    }
}
