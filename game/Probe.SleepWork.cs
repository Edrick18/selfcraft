using System;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Öfen und Maschinen im Zeitraffer: Abends brennen zwei Brenngruben, und eine Mühle an der Dampfmaschine mahlt; nach einer ganz
/// verschlafenen Nacht sind sie so weit, wie die Spielstunden es verlangen. Bilder vom Abend, aus dem Bett und vom Morgen, dazu die
/// fertigen Schüsseln und das Mehl aus der Nähe.
/// </summary>
public partial class Probe
{
    private async Task SleepWork(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        var area = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int a = -3; a <= 9; a++)
        for (int sd = -6; sd <= 5; sd++)
        {
            for (int down = 1; down <= 3; down++) area.Add((feet.Offset(a, -down, sd), BlockIds.Granite));
            for (int up = 0; up <= 6; up++) area.Add((feet.Offset(a, up, sd), BlockIds.Air));
        }
        server.SetBlocks([.. area]);
        var stand = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        BlockPos night = feet.Offset(4, -1, 1), half = feet.Offset(4, -1, 3), bed = feet.Offset(1, 0, -4);
        BlockPos engine = feet.Offset(5, 0, -2), mill = feet.Offset(6, 1, -2);
        server.SetBlocks((night, BlockIds.PitKiln), (half, BlockIds.PitKiln), (engine.Offset(0, -1, 0), BlockIds.Water), (engine, Facings.Make(BlockIds.SteamEngine, 1)),
            (engine.Offset(1, 0, 0), BlockIds.Distributor), (mill, BlockIds.Millstone), (mill.Offset(0, 1, 0), BlockIds.Hopper), (mill.Offset(0, 2, 0), BlockIds.Chest));
        await Until(() => s.Client.World.GetBlock(mill.Offset(0, 2, 0)) == BlockIds.Chest, 4, "Brenngruben und Mühle stehen");
        s.Player.Body.Position = stand;

        void Look(Vec3d at, Vec3d? where = null)
        {
            var from = where ?? stand;
            double x = at.X - from.X, z = at.Z - from.Z, y = at.Y - (from.Y + 1.62);
            s.Player.Body.Position = from;
            s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
            s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
        }
        double Hour() => s.Client.Calendar.HourOfDay;
        int Flour() => server.ContainerSlotsForTest(mill)[ContainerRules.MachineOutSlot].Count;
        void Report(string when) => Note($"{when}: {Hour():0.0} Uhr, Brenngrube {server.ProgressForTest(night) * 100:0.0} %, zweite {server.ProgressForTest(half) * 100:0.0} %, {Flour()} Mehl");
        var works = mill.Center - new Vec3d(1.2, 1.1, -1.8); // zwischen Mühle und Gruben

        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1400);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        server.SetSlotForTest("Probe", 0, new ItemStack(BlockIds.FeatherBed, 1));
        s.Client.SelectSlot(0);
        Look(bed.Offset(0, -1, 0).Center + new Vec3d(0, 0.5, 0));
        await Seconds(0.5);
        await RightClickOnce(sneak: false);
        await Until(() => Sleeping.Is(s.Client.World.GetBlock(bed)), 4, "das Bett steht");
        s.Client.SendChat("/zeit 21");
        await Until(() => Math.Abs(Hour() - 21) < 0.5, 4, "es ist 21 Uhr");

        // Brennholz für 20 Stunden (nach der Nacht nicht fertig) und eine Grube, der noch vier Stunden fehlen; 60 Weizen für die Mühle
        foreach (var kiln in new[] { night, half })
        {
            for (int i = 0; i < 4; i++) server.PutInContainerForTest(kiln, i, new ItemStack(ItemIds.RawBowl, 1));
            server.PutInContainerForTest(kiln, ContainerRules.KilnFuelSlot, new ItemStack(ItemIds.Firewood, FireRules.KilnFuel));
            server.IgniteForTest(kiln);
        }
        server.SetProgressForTest(half, 1 - 4 / FireRules.KilnHours(ItemIds.Firewood));
        server.PutInContainerForTest(engine, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 60));
        server.IgniteForTest(engine);
        await Until(() => server.PowerAt(mill).Supply > 0, 6, "die Dampfmaschine dreht die Mühle");
        Look(works);
        await Seconds(1.5);
        Report("Abend");
        Shot("890_abend");

        server.RemoveCreaturesNearForTest(stand, 60);
        Look(bed.Center - new Vec3d(0, 0.3, 0));
        await Seconds(0.3);
        await RightClickOnce(sneak: false);
        await Until(() => s.Client.Sleeping is not null && s.Client.TimeRate > 1, 5, "hingelegt, Zeitraffer");
        server.PutInContainerForTest(mill.Offset(0, 2, 0), 0, new ItemStack(ItemIds.Wheat, 60));
        double begun = server.TotalDays, start = server.ProgressForTest(night);
        var real = DateTime.UtcNow;
        await Until(() => (server.TotalDays - begun) * 24 >= 1, 20, "eine Stunde verschlafen");
        double hours = (server.TotalDays - begun) * 24;
        int ground = Flour();
        Note($"Nach {hours:0.00} Spielstunden Schlaf: {ground} Mehl (von Hand gerechnet {hours * 120 / 4:0}), Tempo {s.Client.TimeRate:0}-fach");
        if (Math.Abs(ground - hours * 120 / 4) > 5) Fail("Die Mühle läuft im Schlaf nicht so schnell wie der Kalender");
        Shot("891_im_bett");

        // bis zum Morgen; nachts darf kein Monster stören
        var end = DateTime.UtcNow.AddSeconds(150);
        double last = begun, burnt = start;
        while (s.Client.Sleeping is not null && DateTime.UtcNow < end)
        {
            server.RemoveCreaturesNearForTest(stand, 60);
            (last, burnt) = (server.TotalDays, server.ProgressForTest(night));
            await Seconds(0.25);
        }
        if (s.Client.Sleeping is not null) Fail("Der Morgen weckt nicht");
        hours = (last - begun) * 24;
        Note($"Die Nacht: {hours:0.0} Spielstunden in {(DateTime.UtcNow - real).TotalSeconds:0} Sekunden; Brenngrube {(burnt - start) * 100:0.0} % weiter (nach dem Kalender {hours / FireRules.KilnHours(ItemIds.Firewood) * 100:0.0} %)");
        if (hours < 5) Fail("Die Nacht war zu kurz");
        if (Math.Abs(burnt - start - hours / FireRules.KilnHours(ItemIds.Firewood)) > 0.02) Fail("Die Brenngrube ist nicht so weit wie der Kalender");
        await Until(() => s.Player.SleepBlend < 0.01 && s.Hud.SleepDarkness < 0.1, 5, "aufgestanden");
        Look(works);
        await Seconds(1.5);
        Report("Morgen");
        if (Flour() != 60) Fail("Die Mühle ist nicht fertig");
        if (server.ContainerSlotsForTest(half).Count(x => x.Id == ItemIds.Bowl) != 4) Fail("Die zweite Brenngrube ist nicht fertig gebrannt");
        Shot("892_morgen");
        Look(half.Center + new Vec3d(0, -0.4, 0), half.Center + new Vec3d(-1.3, 0.5, 0.2)); // dicht am Rand der ausgebrannten Grube
        await Seconds(1);
        Shot("893_gebrannt");
        Look(mill.Center + new Vec3d(0, 0.1, 0), mill.Center + new Vec3d(0.3, -1.5, 1.7));
        await Seconds(1);
        Shot("894_mehl");
    }
}
