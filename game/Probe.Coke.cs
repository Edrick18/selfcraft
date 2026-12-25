using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Hochofen-Weg B, Teil 1: Koksofen aus Feuerziegelmauer mit eiserner Tür. Bei Tag und bei Nacht von außen (Rauch oben aus der Mitte,
/// glühende Tür), dann das Fenster mit Steinkohle und am Ende 12 Koks. Zuletzt ein Brand, in den Kohle nachgelegt wird: Er läuft ohne
/// neues Anzünden in den zweiten über, das Fenster zeigt ihn.
/// </summary>
public partial class Probe
{
    private async Task CokeOven(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);

        var clear = new List<(BlockPos, ushort)>();
        for (int a = -8; a <= -1; a++)
        for (int sd = -4; sd <= 4; sd++)
        {
            clear.Add((At(a, sd, -1), BlockIds.Granite));
            for (int up = 0; up <= 5; up++) clear.Add((At(a, sd, up), BlockIds.Air));
        }
        server.SetBlocks([.. clear]);

        // Würfel 3 × 3 × 3, Mitte leer, die Tür in der Ostseite (zur Kamera)
        var center = At(-5, 0, 1);
        var door = center.Offset(1, 0, 0);
        var oven = new List<(BlockPos, ushort)>();
        for (int dy = -1; dy <= 1; dy++)
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
        {
            var p = center.Offset(dx, dy, dz);
            if (dx == 0 && dy == 0 && dz == 0) continue;
            oven.Add((p, p == door ? BlockIds.CokeOvenDoor : BlockIds.FireBrickWall));
        }
        server.SetBlocks([.. oven]);
        await Until(() => oven.All(o => s.Client.World.GetBlock(o.Item1) == o.Item2), 3, "Koksofen steht");

        server.PutInContainerForTest(door, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 64));
        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Yaw = MathF.PI / 2; // nach Westen (−X), zum Ofen
        s.Player.Body.Pitch = -0.1;
        await HoldIgnite(s, door);
        await Until(() => s.Client.World.GetBlock(door) == BlockIds.CokeOvenDoorLit, 5, "Koksofen brennt");
        // am Ort prüfen: die Anzahl aller Feuer taugt nicht, beim Sprung hierher können alte verschwinden
        await Until(() => s.FireView.Burning.Any(f => f.Pos == door), 3, "Rauch über dem Koksofen wird gezeichnet");
        if (Flames.CokeOvenSmoke(s.Client.World.GetBlock, door) is not { } smoke) Fail("keine Rauchstelle am Koksofen");
        else Note($"Rauch relativ zur Tür: ({smoke.X / 16f:0.0}, {smoke.Y / 16f:0.0}, {smoke.Z / 16f:0.0}) Blöcke");
        server.SetCokeOvenForTest(door, 1150, 0.3); // statt aufzuheizen und Stunden zu warten

        // von schräg oben, damit Decke und Rauch zu sehen sind
        s.Player.Body.Position = new Vec3d(feet.X + 2.5, feet.Y + 3.5, feet.Z + 3.5);
        s.Player.Body.Yaw = MathF.Atan2(7, 3); // zur Mitte des Würfels
        s.Player.Body.Pitch = -0.3;
        await Seconds(2.5); // Rauch steigen lassen
        Shot("155_koksofen_tag");

        s.Client.SendChat("/zeit 0");
        await Until(() => Math.Abs(s.Client.Calendar.HourOfDay) < 0.2 || Math.Abs(s.Client.Calendar.HourOfDay - 24) < 0.2, 3, "Zeit auf Mitternacht");
        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y + 0.4, feet.Z + 0.5);
        s.Player.Body.Yaw = MathF.PI / 2;
        s.Player.Body.Pitch = -0.05;
        await Seconds(1.5);
        Shot("156_koksofen_nacht");
        s.Client.SendChat("/zeit 12");
        await Until(() => Math.Abs(s.Client.Calendar.HourOfDay - 12) < 0.2, 3, "Zeit zurück auf 12 Uhr");

        // Fenster: Kohle, Glut, Fortschritt
        s.Client.UseBlock(door);
        await Until(() => s.Client.Container?.Kind == ContainerKind.CokeOven, 3, "Tür öffnet den Koksofen");
        await Seconds(0.6);
        Note($"Koksofen: {s.Client.Container!.Info}");
        if (!s.Client.Container.Info.Contains("verkoken")) Fail("Koksofen verkokt nicht");
        Shot("157_koksofen_fenster");

        server.SetCokeOvenForTest(door, 1150, 0.999);
        await Until(() => s.Client.Container?.Slots[ContainerRules.CokeSlot] is { Id: ItemIds.Coke, Count: 12 }, 10, "64 Steinkohle wurden 12 Koks");
        await Until(() => s.Client.World.GetBlock(door) == BlockIds.CokeOvenDoor, 3, "Koksofen ist aus");
        await Seconds(0.5);
        Note($"Koksofen fertig: {s.Client.Container!.Info}");
        Shot("158_koks_fertig");
        s.SetInventoryOpen(false);

        // zweiter Brand: mit zwei Lagen anzünden, zwei nachlegen, den ersten zu Ende gehen lassen
        server.PutInContainerForTest(door, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 32));
        await HoldIgnite(s, door);
        await Until(() => s.Client.World.GetBlock(door) == BlockIds.CokeOvenDoorLit, 5, "Koksofen brennt wieder");
        server.SetCokeOvenForTest(door, 1150, 0.7);
        server.PutInContainerForTest(door, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 64));
        s.Client.UseBlock(door);
        await Until(() => s.Client.Container is { Kind: ContainerKind.CokeOven } c && c.Info.Contains("Danach brennen 32 Steinkohle weiter"), 3, "nachgelegte Kohle wartet auf den nächsten Brand");
        await Seconds(0.5);
        Note($"Koksofen, erster Brand mit nachgelegter Kohle: {s.Client.Container!.Info}");
        Shot("koksofen_nachgelegt");
        server.BurnCokeOvenForTest(door, 0.7);
        await Until(() => s.Client.Container?.Slots[ContainerRules.CokeSlot] is { Id: ItemIds.Coke, Count: 18 }, 5, "erster Brand fertig: 6 Koks mehr");
        await Seconds(1.0);
        Note($"Koksofen, zweiter Brand: {s.Client.Container!.Info}");
        if (s.Client.World.GetBlock(door) != BlockIds.CokeOvenDoorLit || !s.Client.Container.Info.Contains("32 Steinkohle verkoken")) Fail("der Koksofen brennt nicht weiter");
        Shot("koksofen_zweiter_brand");
        server.BurnCokeOvenForTest(door, 1);
        await Until(() => s.Client.World.GetBlock(door) == BlockIds.CokeOvenDoor && s.Client.Container?.Slots[ContainerRules.CokeSlot].Count == 24, 5, "ohne Kohle geht er aus");
        s.SetInventoryOpen(false);

        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }
}
