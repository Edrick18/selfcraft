using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Bauen und Einrichten: gemeinsamer Bauplatz für die Bilder aller Gruppen.</summary>
public partial class Probe
{
    /// <summary>Stellt den Spieler hin, lässt ihn auf einen Punkt schauen und macht ein Bild.</summary>
    private async Task BuildingShot(GameSession s, string name, Vec3d from, Vec3d to, double wait = 0.8)
    {
        s.Player.Teleport(from);
        double x = to.X - from.X, y = to.Y - (from.Y + 1.62), z = to.Z - from.Z;
        s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
        s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
        await Seconds(wait);
        Shot(name);
    }

    /// <summary>Wie <see cref="BuildingShot"/>, von oben: Der Spieler steht so lange auf einem Glasblock, der nicht im Bild ist.</summary>
    private async Task HighShot(GameSession s, string name, Vec3d from, Vec3d to, double wait = 0.8)
    {
        var under = from.ToBlockPos().Offset(0, -1, 0);
        s.Server!.SetBlocks([(under, Glazing.Block)]);
        await Until(() => s.Client.World.GetBlock(under) != BlockIds.Air, 4, "Stand für das Bild");
        await BuildingShot(s, name, from, to, wait);
        s.Server.SetBlocks([(under, BlockIds.Air)]);
    }

    /// <summary>Leere Hände, klares Wetter, Vormittag, keine Tiere und eine ebene Wiese (33 × 29, zwölf Blöcke Luft) um den Spieler; zurück kommt der Block zu seinen Füßen.</summary>
    private async Task<BlockPos> BuildingSite(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 50);
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -16; x <= 16; x++)
        for (int z = -16; z <= 12; z++)
        {
            for (int y = -4; y <= -2; y++) b[feet.Offset(x, y, z)] = Soil.Dirt(2);
            b[feet.Offset(x, -1, z)] = Soil.Grass(2);
            for (int y = 0; y <= 12; y++) b[feet.Offset(x, y, z)] = BlockIds.Air;
        }
        server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
        await Seconds(1.5);
        return feet;
    }
}
