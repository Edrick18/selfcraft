using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Raumwechsel im Stehen: Wer still steht, hört eine Tür und das, was ein Mitspieler baut, so schnell wie im Gehen.</summary>
public partial class Probe
{
    /// <summary>So schnell (Sekunden) muss der Raumklang zu vier Fünfteln beim Neuen sein.</summary>
    private const double RoomHeard = 2;

    /// <summary>
    /// So schnell (Sekunden) muss jede Richtung neu gehört sein: eine flotte Runde und etwas Luft; und so lange muss es dauern, wenn nichts das Ohr weckt.
    /// Erst daran fällt eine Verspätung auf: Der Raumklang allein ist auch dann oft in unter zwei Sekunden fast da, wenn das Ohr schläft, je nachdem,
    /// welche Strahlen zuerst dran sind.
    /// </summary>
    private const double RoomFresh = 1, RoomAsleep = 1.5;

    private async Task RoomSwitch(GameSession s)
    {
        var server = s.Server!;
        var home = s.Player.WorldPosition;
        var feet = home.ToBlockPos();
        BlockPos door = feet.Offset(4, 0, 0), gap = feet.Offset(-4, 1, 0);
        var house = new List<(BlockPos, ushort)>();
        for (int a = -4; a <= 4; a++)
        for (int b = -4; b <= 4; b++)
        for (int up = -1; up <= 4; up++)
        {
            var at = feet.Offset(a, up, b);
            bool wall = up is -1 or 4 || Math.Abs(a) == 4 || Math.Abs(b) == 4;
            house.Add((at, at == door ? Doors.Make(BlockIds.WoodDoor, 1, false, false) : at == door.Offset(0, 1, 0) ? Doors.Make(BlockIds.WoodDoor, 1, false, true) : wall && at != gap ? BlockIds.Planks : BlockIds.Air));
        }
        server.SetBlocks([.. house]);
        s.Player.Teleport(new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5));
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        await Until(() => Doors.IsDoor(At(door)) && At(feet.Offset(0, 4, 0)) == BlockIds.Planks, 5, "Haus steht");

        using var bernd = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10));
        void PollBernd() => bernd.Poll(_ => { });
        GetTree().ProcessFrame += PollBernd;
        try
        {
            await Until(() => s.Others.Count == 1, 5, "Bernd ist da");
            bernd.SendMove(new Vec3d(feet.X - 1.5, feet.Y, feet.Z + 0.5), 0, 0);
            server.SetSlotForTest("Bernd", 0, new ItemStack(BlockIds.Planks, 4));
            await Until(() => bernd.Inventory[0].Id == BlockIds.Planks && bernd.World.GetBlock(gap.Offset(0, 1, 0)) == BlockIds.Planks, 10, "Bernd hat Bretter und sieht das Haus");
            bernd.SelectSlot(0);

            var opens = await Heard("Tür auf", () => s.Client.UseBlock(door), () => Doors.IsOpen(At(door)));
            // Gegenprobe: taub für die Änderung, so wie es wäre, wenn das Wecken fehlte
            s.Hearing.Scan.Deaf = true;
            var asleep = await Heard("Tür zu, Gegenprobe ohne Wecken", () => s.Client.UseBlock(door), () => !Doors.IsOpen(At(door)));
            s.Hearing.Scan.Deaf = false;
            var shuts = await Heard("Mitspieler mauert das Loch zu", () => bernd.RequestPlace(gap), () => At(gap) == BlockIds.Planks);
            foreach (var (what, time) in new[] { ("die offene Tür", opens), ("den Block des Mitspielers", shuts) })
                if (time.Sound > RoomHeard || time.Fresh > RoomFresh) Fail($"wer steht, hört {what} zu spät: Raumklang nach {time.Sound:0.0} s, jede Richtung nach {time.Fresh:0.0} s");
            if (asleep.Fresh <= RoomAsleep) Fail($"ohne Wecken wäre jede Richtung schon nach {asleep.Fresh:0.0} s neu, die Probe merkt eine Verspätung nicht");
        }
        finally
        {
            s.Hearing.Scan.Deaf = false;
            GetTree().ProcessFrame -= PollBernd;
            server.SetBlocks([.. house.Select(b => (b.Item1, b.Item1.Y < feet.Y ? Soil.Grass(2) : BlockIds.Air))]);
        }
        await Seconds(1);

        // Steht sechs Sekunden still, ändert die Welt und sagt, nach wie vielen Sekunden vier Fünftel des Unterschieds da sind und jede Richtung neu ist
        async Task<(double Sound, double Fresh)> Heard(string what, Action change, Func<bool> done)
        {
            await Seconds(6);
            if (!s.Hearing.Scan.Calm) Fail($"{what}: nach sechs Sekunden Stillstand tastet das Ohr noch flott");
            float before = s.Hearing.Outside;
            int wakes = s.Hearing.Scan.Wakes;
            change();
            await Until(done, 4, what);
            ulong start = Time.GetTicksUsec();
            var values = new List<(double At, float Value)>();
            double fresh = 0;
            for (double t = 0; t < 9; t = (Time.GetTicksUsec() - start) / 1e6)
            {
                values.Add((t, s.Hearing.Outside));
                if (t < 5 && s.Hearing.Scan.Outdated(s.Client.World) > 0) fresh = t;
                await Frame();
            }
            float after = values[^1].Value, most = Math.Abs(after - before);
            if (most < 0.01f) Fail($"{what}: der Raumklang ändert sich nicht ({before:0.000} → {after:0.000}), die Probe prüft nichts");
            int last = values.FindLastIndex(v => Math.Abs(v.Value - after) > 0.2f * most);
            double heard = last + 1 < values.Count ? values[last + 1].At : double.PositiveInfinity;
            Note($"{what}: draußen {before:0.000} → {after:0.000}, zu vier Fünfteln da nach {heard:0.00} s, jede Richtung neu nach {fresh:0.00} s, {s.Hearing.Scan.Wakes - wakes}-mal geweckt");
            return (heard, fresh);
        }
    }
}
