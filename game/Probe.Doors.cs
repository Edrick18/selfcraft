using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

public partial class Probe
{
    /// <summary>
    /// Türen: aus allen vier Richtungen mit Rechtsklick in eine Wand gesetzt, das Blatt steht beim Setzenden. Rahmen und Klick gelten nur am Blatt,
    /// durch die offene Tür trifft man, was dahinter ist.
    /// </summary>
    private async Task DoorsLook(GameSession s)
    {
        var server = s.Server!;
        void Check(bool ok, string what) { if (ok) Note("  " + what); else Fail(what); }
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);

        // Vier Wände ohne Dach, in jeder mittig ein Durchgang; in der Mitte ein Ziegelpfeiler, den man durch die offene Tür ansieht
        var area = new List<(BlockPos, ushort)>();
        for (int x = -9; x <= 9; x++)
        for (int z = -9; z <= 9; z++)
        {
            bool wall = Math.Max(Math.Abs(x), Math.Abs(z)) == 4;
            area.Add((feet.Offset(x, -1, z), Math.Max(Math.Abs(x), Math.Abs(z)) <= 4 ? BlockIds.Planks : Soil.Grass(2)));
            for (int y = 0; y <= 5; y++)
                area.Add((feet.Offset(x, y, z), wall && y <= 2 && (y == 2 || x != 0 && z != 0) ? BlockIds.DryStoneWall : x == 0 && z == 0 && y <= 1 ? BlockIds.BrickWall : BlockIds.Air));
        }
        Stage(s, area);
        await Until(() => s.Client.World.GetBlock(feet.Offset(4, 2, 4)) == BlockIds.DryStoneWall && s.Client.World.GetBlock(feet) == BlockIds.BrickWall, 8, "die vier Wände stehen");
        await HandTo(s, 0, new ItemStack(BlockIds.WoodDoor, 8));

        string[] names = ["norden", "osten", "sueden", "westen"];
        for (int facing = 0; facing < 4; facing++)
        {
            var (dx, dz) = Facings.Dir(facing);
            var door = feet.Offset(-dx * 4, 0, -dz * 4); // man steht draußen und schaut in diese Richtung hinein
            Vec3d Spot(double ahead, double right, double y) => At(feet, -dx * 4 + dx * ahead - dz * right, y, -dz * 4 + dz * ahead + dx * right);
            var outside = Spot(-2.6, 0, 0);
            await Still(s, outside, Spot(0, 0, 0), 0.4);
            await Click();
            await Until(() => Doors.IsDoor(s.Client.World.GetBlock(door)), 4, $"Blick nach {names[facing]}: Tür gesetzt");
            ushort Now() => s.Client.World.GetBlock(door);
            Check(Doors.Facing(Now()) == facing && !Doors.IsOpen(Now()), $"Blick nach {names[facing]}: Tür steht zu und schaut in Blickrichtung ({Now() - BlockIds.WoodDoor})");

            // Zu: am Blatt, gleich vorn am Rand des Blocks
            await Still(s, outside, Spot(-0.4, 0, 1.3), 0.5);
            Check(s.Player.Target is { } shut && Doors.IsDoor(s.Client.World.GetBlock(shut.Block)) && shut.Distance < 2.3, $"Blick nach {names[facing]}: das geschlossene Blatt ist angeschaut, {s.Player.Target?.Distance:0.00} Blöcke weit");
            Shot($"tuer_{facing}_1_zu");
            await Click();
            await Until(() => Doors.IsOpen(Now()), 3, $"Blick nach {names[facing]}: Klick aufs Blatt öffnet");

            // Offen: durch den Durchgang auf den Pfeiler, ein Klick dorthin bewegt die Tür nicht
            await Still(s, outside, Spot(4, 0, 1.3), 0.6);
            Check(s.Player.Target is null || !Doors.IsDoor(s.Client.World.GetBlock(s.Player.Target.Value.Block)), $"Blick nach {names[facing]}: durch die offene Tür schaut man hindurch");
            Shot($"tuer_{facing}_2_offen_durch");
            s.Client.SelectSlot(8);
            await Seconds(0.2);
            await Click();
            await Seconds(0.5);
            Check(Doors.IsOpen(Now()), $"Blick nach {names[facing]}: Klick ins Leere lässt die Tür offen");

            // Das offene Blatt steht links im Durchgang
            await Still(s, Spot(-1.6, 0.9, 0), Spot(0.05, -0.34, 1.3), 0.5);
            Check(s.Player.Target is { } leaf && Doors.IsDoor(s.Client.World.GetBlock(leaf.Block)), $"Blick nach {names[facing]}: das offene Blatt ist angeschaut");
            Shot($"tuer_{facing}_3_offen_blatt");
            await Click();
            await Until(() => !Doors.IsOpen(Now()), 3, $"Blick nach {names[facing]}: Klick aufs offene Blatt schließt");

            // Von innen: das Blatt steht hinten in der Laibung
            await Still(s, Spot(2.3, 0, 0), Spot(-0.4, 0, 1.3), 0.5);
            Check(s.Player.Target is { } inside && Doors.IsDoor(s.Client.World.GetBlock(inside.Block)) && inside.Distance > 2.4, $"Blick nach {names[facing]}: von innen am Blatt, {s.Player.Target?.Distance:0.00} Blöcke weit");
            Shot($"tuer_{facing}_4_innen");
            s.Client.SelectSlot(0);
            await Seconds(0.2);
        }

        // Alle vier von oben: jedes Blatt bündig mit der Außenwand; zwei offen, zwei zu
        s.Client.SelectSlot(8);
        foreach (int f in new[] { 0, 1 }) s.Client.UseBlock(feet.Offset(-Facings.Dir(f).X * 4, 0, -Facings.Dir(f).Z * 4));
        await Still(s, At(feet, 0.01, 8.5, 6.5), At(feet, 0, 0, 0.3), 1.0);
        Shot("tuer_5_oben");
    }
}
