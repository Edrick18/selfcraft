using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Selfcraft.Core.Content.Blasting;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Probelauf des Pakets Sprengen (Schritt „Sprengen“): die drei Bomben, die brennende Lunte und das Loch danach.</summary>
public partial class Probe
{
    partial void BlastingSteps(List<(string Step, Func<GameSession, Task> Run)> steps) => steps.Add(("Sprengen", BlastingLook));

    private async Task BlastingLook(GameSession s)
    {
        var server = s.Server!;
        var feet = await Paddock(s, 8, 6, 18);
        var id = BlastingPackFirstProbe;
        var wall = new List<(BlockPos, ushort)>();
        for (int dx = -5; dx <= 5; dx++)
        for (int up = 0; up <= 4; up++)
        for (int dz = 8; dz <= 11; dz++)
            wall.Add((feet.Offset(dx, up, dz), dz == 8 && (dx + up * 3) % 7 == 0 ? BlockIds.IronOre : BlockIds.Stone));
        wall.Add((feet.Offset(-2, 0, 3), Bombs.Block(BombKind.Ore)));
        wall.Add((feet.Offset(0, 0, 3), Bombs.Block(BombKind.Stone)));
        wall.Add((feet.Offset(2, 0, 3), Bombs.Block(BombKind.Scrap)));
        server.SetBlocks([.. wall]);
        int slot = 0;
        foreach (ushort item in new[] { Bombs.Powder, Bombs.IronOxide, Bombs.Block(BombKind.Ore), Bombs.Block(BombKind.Stone), Bombs.Block(BombKind.Scrap) })
            server.SetSlotForTest("Probe", slot++, new ItemStack(item, 3));
        await Seconds(1);
        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        LookAt(s, new Vec3d(feet.X + 0.5, feet.Y + 0.4, feet.Z + 3.5));
        await Seconds(1.5);
        Shot($"{id}_bomben");

        var spot = feet.Offset(0, 1, 7);
        server.SetBlocks([(feet.Offset(0, 0, 7), BlockIds.Stone), (spot, Bombs.Block(BombKind.Stone))]);
        await Seconds(0.5);
        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z - 3.5);
        LookAt(s, new Vec3d(feet.X + 0.5, feet.Y + 1.5, feet.Z + 8));
        server.LightBombForTest(spot, 3);
        await Seconds(1.6);
        Shot($"{id + 1}_lunte");
        await Until(() => s.Client.World.GetBlock(spot) == BlockIds.Air, 10, "die Bombe geht hoch");
        await Seconds(2.5);
        Shot($"{id + 2}_loch");
    }

    private static int BlastingPackFirstProbe => Selfcraft.Core.Content.ContentPacks.ProbesFrom + (int)Selfcraft.Core.Content.ContentId.Blasting * Selfcraft.Core.Content.ContentPacks.ProbesPerPack;
}
