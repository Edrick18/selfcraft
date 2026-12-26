using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Betten je Epoche: jede Epoche (Säcke und Betten) steht nebeneinander und wird fotografiert, dann schläft die Figur im Stockbett und ein
/// Mitspieler in der Hängematte und oben im Etagenbett; zuletzt die Symbole im Inventar und ein Bett in der Hand.
/// </summary>
public partial class Probe
{
    private async Task SleepByEpoch(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        var stand = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        const int north = 0;
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);

        List<(BlockPos, ushort)> Stage()
        {
            var area = new List<(BlockPos, ushort)>();
            for (int x = -9; x <= 8; x++)
            for (int z = -10; z <= 7; z++)
            {
                area.Add((feet.Offset(x, -2, z), BlockIds.Granite));
                area.Add((feet.Offset(x, -1, z), BlockIds.Granite));
                for (int up = 0; up <= 5; up++) area.Add((feet.Offset(x, up, z), BlockIds.Air));
            }
            return area;
        }

        // ein ganzer Schlafplatz als Blöcke: Fuß an foot, Kopf nördlich davon, beim Stockbett die obere Liege, bei der Hängematte die Wände
        void Build(List<(BlockPos, ushort)> list, string key, BlockPos foot)
        {
            var spot = Sleeping.ByKey(key);
            ushort id = Facings.Make(spot.First, north);
            var head = Sleeping.Partner(foot, id)!.Value;
            list.Add((foot, id));
            list.Add((head.Pos, head.Id));
            if (spot.OtherLevel != 0)
            {
                ushort upper = Facings.Make(spot.OtherLevel, north);
                var upperHead = Sleeping.Partner(foot.Offset(0, 1, 0), upper)!.Value;
                list.Add((foot.Offset(0, 1, 0), upper));
                list.Add((upperHead.Pos, upperHead.Id));
            }
            if (spot.Hanging)
            {
                list.Add((foot.Offset(0, 0, 1), BlockIds.Log));
                list.Add((head.Pos.Offset(0, 0, -1), BlockIds.Log));
            }
        }

        void Look(Vec3d from, Vec3d to)
        {
            s.Player.Body.Position = from;
            double x = to.X - from.X, y = to.Y - (from.Y + 1.62), z = to.Z - from.Z;
            s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
            s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
        }
        async Task SetHour(int hour)
        {
            s.Client.SendChat("/zeit " + hour);
            await Until(() => Math.Abs(s.Client.Calendar.HourOfDay - hour) < 1.0 || Math.Abs(s.Client.Calendar.HourOfDay - hour) > 23, 4, $"es ist {hour} Uhr");
        }

        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1400);
        s.Client.SendChat("/heilen");
        await SetHour(12);

        string[][] ages =
        [
            ["linen_bag", "hide_bag", "strap_bed", "box_bed"],
            ["travel_roll", "pelt_bag", "bronze_couch", "alcove_bed"],
            ["soldier_bag", "bivouac_bag", "chest_bed", "canopy_bed"],
            ["rope_hammock", "linen_hammock", "folding_bed", "bunk_bed"],
            ["wax_bag", "padded_bag", "iron_bunk", "spring_bed"],
        ];
        string[] ageNames = ["kupfer", "bronze", "eisen", "mechanik", "industrie"];
        var podium = new Vec3d(feet.X - 0.5, feet.Y + 2, feet.Z + 0.5); // im Westen scheint die Sonne hin
        for (int e = 0; e < ages.Length; e++)
        {
            var list = Stage();
            list.Add((feet.Offset(-1, 0, 0), BlockIds.Granite)); // ein Podest für den Blick von schräg oben
            list.Add((feet.Offset(-1, 1, 0), BlockIds.Granite));
            for (int i = 0; i < 4; i++) Build(list, ages[e][i], feet.Offset(-8 + i * 2, 0, -3));
            server.RemoveCreaturesNearForTest(stand, 40);
            server.SetBlocks([.. list]);
            for (int i = 0; i < 4; i++)
            {
                var foot = feet.Offset(-8 + i * 2, 0, -3);
                var want = Sleeping.ByKey(ages[e][i]);
                await Until(() => Sleeping.Of(At(foot)) == want, 6, $"{want.Name} steht");
            }
            Look(podium, new Vec3d(feet.X - 3.5, feet.Y + 0.3, feet.Z - 3.0));
            await Seconds(1.2);
            for (int i = 0; i < 4; i++)
                if (Sleeping.Of(At(feet.Offset(-8 + i * 2, 0, -3))) is null) Fail($"{ages[e][i]} ist wieder verschwunden");
            Shot($"bett_{e + 1}_{ageNames[e]}");
        }
        await MeasureFps("Betten der Industriezeit im Bild", 2, _ => { });

        // ---------------- schlafen: selbst unten im Stockbett, ein Mitspieler oben und in der Hängematte ----------------
        var stage = Stage();
        var bunk = feet.Offset(-2, 0, -3);
        var hammock = feet.Offset(1, 0, -3);
        Build(stage, "iron_bunk", bunk);
        Build(stage, "linen_hammock", hammock);
        stage.Add((feet.Offset(-4, 0, -1), BlockIds.Torch));
        stage.Add((feet.Offset(3, 0, -1), BlockIds.Torch));
        server.SetBlocks([.. stage]);
        await Until(() => Sleeping.Of(At(hammock)) is { Hanging: true } && Sleeping.Of(At(bunk)) is { OtherLevel: not 0 }, 6, "Etagenbett und Hängematte stehen");
        await SetHour(23);
        server.RemoveCreaturesNearForTest(stand, 40);

        using var bernd = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10));
        void PollBernd() => bernd.Poll(_ => { });
        GetTree().ProcessFrame += PollBernd;
        try
        {
            await Until(() => s.Others.Count == 1, 5, "Bernd ist zu sehen");
            async Task BerndWalksTo(Vec3d to)
            {
                var from = server.PositionForTest("Bernd")!.Value;
                int steps = Math.Max(2, (int)Math.Ceiling((to - from).Length / 0.35));
                for (int k = 1; k <= steps; k++)
                {
                    bernd.SendMove(from + (to - from) * (k / (double)steps), 0, 0);
                    await Seconds(0.05);
                }
            }

            await BerndWalksTo(new Vec3d(bunk.X + 1.5, feet.Y, bunk.Z + 0.5));
            bernd.UseBlock(bunk.Offset(0, 1, 0));
            await Until(() => s.Others.LyingState(bernd.PlayerId).Lying, 5, "Bernd liegt oben im Etagenbett");
            await Seconds(0.8);
            Look(new Vec3d(feet.X + 1.5, feet.Y, feet.Z + 0.5), new Vec3d(bunk.X + 0.5, feet.Y + 1.0, bunk.Z));
            await Seconds(0.8);
            Shot("bett_6_mitspieler_im_etagenbett");
            bernd.WakeUp();
            await Until(() => !s.Others.LyingState(bernd.PlayerId).Lying, 4, "Bernd steht auf");

            await BerndWalksTo(new Vec3d(hammock.X + 1.5, feet.Y, hammock.Z + 0.5));
            bernd.UseBlock(hammock);
            await Until(() => s.Others.LyingState(bernd.PlayerId).Lying, 5, "Bernd liegt in der Hängematte");
            await Seconds(0.8);
            Look(new Vec3d(feet.X + 3.5, feet.Y, feet.Z - 1.5), new Vec3d(hammock.X + 0.5, feet.Y + 0.4, hammock.Z));
            await Seconds(0.8);
            Shot("bett_7_mitspieler_in_der_haengematte");

            // selbst unten ins Etagenbett
            Look(new Vec3d(bunk.X - 0.5, feet.Y, bunk.Z + 0.5), new Vec3d(bunk.X + 0.5, feet.Y + 0.4, bunk.Z + 0.5));
            await Seconds(0.4);
            await RightClickOnce(sneak: false);
            await Until(() => s.Client.Sleeping is not null, 4, "unten im Etagenbett");
            await Seconds(0.5);
            Shot("bett_8_im_etagenbett");
            await Seconds(0.3);
            LeftButton(true);
            await Until(() => s.Client.Sleeping is null, 4, "aufgestanden");
            LeftButton(false);
            bernd.WakeUp();
            await Until(() => !s.Others.LyingState(bernd.PlayerId).Lying, 4, "Bernd steht wieder auf");
        }
        finally
        {
            GetTree().ProcessFrame -= PollBernd;
        }
        bernd.Dispose();
        await Until(() => s.Others.Count == 0, 5, "Bernd ist gegangen");

        // ---------------- Symbole im Inventar, ein Bett in der Hand ----------------
        await SetHour(12);
        server.SetBlocks([.. Stage()]);
        s.Player.Body.Position = stand;
        server.ClearInventoryForTest("Probe");
        WearPacks(s); // ein Tod in einem früheren Schritt hat sie gekostet
        await Until(() => Room(s).Length >= 20, 4, "zwanzig Felder frei");
        var room = Room(s);
        int slot = 0;
        foreach (var age in ages)
            foreach (var key in age)
                server.SetSlotForTest("Probe", room[slot++], new ItemStack(Sleeping.ByKey(key).First, 1));
        await Until(() => s.Client.Inventory.CountOf(Sleeping.ByKey("spring_bed").First) == 1, 4, "alle zwanzig im Gepäck");
        s.SetInventoryOpen(true);
        await Seconds(0.3);
        s.InventoryScreen.ShowRecipeOf(Sleeping.ByKey("chest_bed").First);
        await Seconds(0.5);
        Shot("bett_9_inventar");
        s.SetInventoryOpen(false);
        s.Client.SelectSlot(2);
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = -0.2;
        await Seconds(0.8);
        Shot("bett_10_in_der_hand");

        s.Client.SendChat("/heilen");
        server.ClearInventoryForTest("Probe");
        await Seconds(0.3);
    }
}
