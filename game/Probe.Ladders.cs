using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Leitern: vier Arten nebeneinander an einer Wand, mit der rechten Maustaste gesetzt und verlängert, dann die Holzleiter hinauf und wieder
/// hinab, eine Seilleiter, die unter einem Balken hängt und sich ausrollt, und ihr Fall, wenn der Balken weg ist.
/// </summary>
public partial class Probe
{
    private async Task LadderWall(GameSession s)
    {
        var server = s.Server!;
        var start = s.Player.Body.Position;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);

        var clear = new List<(BlockPos, ushort)>();
        for (int a = -10; a <= -1; a++)
        for (int sd = -5; sd <= 8; sd++)
        {
            clear.Add((At(a, sd, -1), BlockIds.Granite));
            for (int up = 0; up <= 7; up++) clear.Add((At(a, sd, up), a is -8 or -7 && sd is >= -4 and <= 3 && up <= 4 ? BlockIds.Planks : BlockIds.Air));
        }
        server.SetBlocks([.. clear]);
        await Until(() => s.Client.World.GetBlock(At(-7, 0, 4)) == BlockIds.Planks, 3, "Wand steht");

        LadderKind[] kinds = [LadderKind.Stick, LadderKind.Wood, LadderKind.Rope, LadderKind.Iron];
        int[] sides = [-3, -1, 1, 2 + 1];
        server.ClearInventoryForTest("Probe");
        for (int i = 0; i < kinds.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(Ladders.ItemOf(kinds[i]), 16));
        await Until(() => s.Client.Inventory[3].Id == BlockIds.IronLadder, 3, "Leitern in der Hand");

        async Task RightClick()
        {
            Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, ButtonIndex = MouseButton.Right, Pressed = true });
            await Seconds(0.08);
            Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, ButtonIndex = MouseButton.Right, Pressed = false });
            await Seconds(0.2);
        }
        async Task StandAt(double x, double y, double z)
        {
            s.Player.Body.Position = new Vec3d(x, y, z);
            s.Player.Body.Velocity = Vec3d.Zero;
            await Seconds(0.2);
        }

        // Jede Art an die Wand setzen (erste Sprosse mit Rechtsklick auf die Wand) und viermal an sich selbst verlängern
        for (int i = 0; i < kinds.Length; i++)
        {
            s.Client.SelectSlot(i);
            var foot = At(-6, sides[i]);
            await StandAt(At(-4, sides[i]).X + 0.7, feet.Y, foot.Z + 0.5);
            await AimAt(s, At(-7, sides[i]), 16, 8, 8);
            await RightClick();
            await Until(() => Ladders.Is(s.Client.World.GetBlock(foot)), 3, $"{kinds[i]}: an die Wand gesetzt");
            for (int up = 1; up <= 4; up++)
            {
                await AimAt(s, foot, 8, 8, 8);
                await RightClick();
                int height = up;
                await Until(() => Ladders.Is(s.Client.World.GetBlock(foot.Offset(0, height, 0))), 3, $"{kinds[i]}: verlängert bis Höhe {height}");
            }
            if (s.Client.World.GetBlock(foot.Offset(0, 5, 0)) != BlockIds.Air) Fail("Leiter ist länger als erwartet");
            if (s.Client.Inventory[i].Count != 11) Fail($"{kinds[i]}: falsche Anzahl verbraucht ({s.Client.Inventory[i].Count})");
        }

        // alle vier an der Wand, dann eine nah
        s.Client.SelectSlot(8);
        await StandAt(At(-2, 0).X + 0.2, feet.Y, At(-2, 0).Z + 0.5);
        await AimAt(s, At(-6, 0, 2), 0, 8, 8);
        await Seconds(0.8);
        Shot("293_leitern_wand");
        s.Client.SelectSlot(1); // die Holzleiter in der Hand
        await StandAt(At(-5, -2).X + 0.9, feet.Y, At(-5, -2).Z + 0.5);
        await AimAt(s, At(-6, -2, 1), 2, 8, 8);
        await Seconds(0.6);
        Shot("294_leitern_nah");

        // die Holzleiter hinauf: davor stehen, nach Westen blicken, vorwärts
        float health = s.Client.Stats!.Health;
        var wood = At(-6, sides[1]);
        await StandAt(At(-4, sides[1]).X + 0.5, feet.Y, wood.Z + 0.5);
        s.Player.Body.Yaw = Math.PI / 2;
        s.Player.Body.Pitch = 0.5;
        int knocks = s.Audio.PlayedCount(Selfcraft.Core.Audio.Sound.StepWood);
        s.Player.ProbeInput = new MoveInput(1, 0, false, false, false);
        await Until(() => s.Player.Body.Position.Y > feet.Y + 2, 6, "klettert");
        Shot("295_klettern");
        string Where() => $"({s.Player.Body.Position.X - feet.X:0.00}, {s.Player.Body.Position.Y - feet.Y:0.00}, {s.Player.Body.Position.Z - feet.Z:0.00}) Boden {s.Player.Body.OnGround} Leiter {s.Player.Body.OnLadder} Tempo {s.Player.Body.Velocity.Y:0.00}";
        double highest = 0;
        for (var end = DateTime.UtcNow.AddSeconds(8); !(s.Player.Body.OnGround && s.Player.Body.Position.Y > feet.Y + 4.99 && s.Player.Body.Position.X < At(-6, 0).X - 0.2);)
        {
            highest = Math.Max(highest, s.Player.Body.Position.Y - feet.Y);
            if (DateTime.UtcNow > end) throw new Exception($"oben auf der Wand nicht angekommen: {Where()}, höchste Stelle {highest:0.00}");
            await Frame();
        }
        s.Player.ProbeInput = null;
        Note($"Oben: {s.Player.Body.Position.Y - feet.Y:0.00} Blöcke, Knarren {s.Audio.PlayedCount(Selfcraft.Core.Audio.Sound.StepWood) - knocks}");
        s.Player.Body.Pitch = -0.7;
        await Seconds(0.5);
        Shot("296_oben_auf_der_wand");

        // und geduckt rückwärts wieder hinab
        s.Player.ProbeInput = new MoveInput(-1, 0, false, false, true);
        await Until(() => s.Player.Body.OnLadder && s.Player.Body.Position.Y < feet.Y + 4.5, 6, "über die Kante auf die Leiter");
        s.Player.ProbeInput = new MoveInput(0, 0, false, false, true);
        await Until(() => s.Player.Body.OnGround && s.Player.Body.Position.Y < feet.Y + 0.05, 8, "unten");
        s.Player.ProbeInput = null;
        await Seconds(0.5);
        if (s.Client.Stats!.Health < health) Fail("Klettern kostet Leben");

        // Seilleiter unter einen Balken: mit Rechtsklick von unten setzen und ausrollen
        var beam = At(-4, 6, 4);
        var frame = new List<(BlockPos, ushort)> { (beam, BlockIds.Log) };
        for (int up = 0; up <= 4; up++) frame.Add((At(-4, 7, up), BlockIds.Log));
        server.SetBlocks([.. frame]);
        await Until(() => s.Client.World.GetBlock(beam) == BlockIds.Log, 3, "Balken steht");
        s.Client.SelectSlot(2);
        await StandAt(At(-2, 6).X + 0.2, feet.Y, At(-2, 6).Z + 0.5);
        await AimAt(s, beam, 8, 0, 8);
        await RightClick();
        var top = beam.Offset(0, -1, 0);
        await Until(() => Ladders.Is(s.Client.World.GetBlock(top)), 3, "Seilleiter hängt unter dem Balken");
        for (int down = 1; down <= 3; down++)
        {
            await AimAt(s, top, 8, 8, 8);
            await RightClick();
            int level = down;
            await Until(() => Ladders.Is(s.Client.World.GetBlock(top.Offset(0, -level, 0))), 3, $"ausgerollt bis {level} darunter");
        }
        s.Client.SelectSlot(8);
        await AimAt(s, At(-4, 6, 2), 8, 8, 8);
        await Seconds(0.6);
        Shot("297_seilleiter_haengt");

        // Balken weg: die Sprossen fallen herunter
        server.SetBlocks([(beam, BlockIds.Air)]);
        await Until(() => Enumerable.Range(0, 4).All(i => s.Client.World.GetBlock(top.Offset(0, -i, 0)) == BlockIds.Air), 3, "Seilleiter heruntergefallen");
        await Until(() => s.Client.Entities.Values.Any(e => e.Kind == Selfcraft.Core.Entities.EntityKind.Item && e.ItemId == BlockIds.RopeLadder)
                          || s.Client.Inventory[2].Count > 7, 3, "Sprossen liegen als Gegenstände da");

        server.SetBlocks([.. clear.Select(c => (c.Item1, c.Item1.Y < feet.Y ? c.Item2 : BlockIds.Air))]);
        server.ClearInventoryForTest("Probe");
        s.Player.Body.Position = start;
        s.Player.Body.Velocity = Vec3d.Zero;
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.5);
    }
}
