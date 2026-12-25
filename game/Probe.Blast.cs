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
/// Hochofen-Weg B, Teil 2: Hochofen als Bauwerk aus Feuerziegelmauer. Eine Dampfmaschine treibt über eine Achse das Gebläse, dessen
/// Düse in den Herd bläst; darüber der Schacht. Bei Tag und bei Nacht von außen, dann über den Abstich das Fenster mit Roheisen und Schlacke.
/// </summary>
public partial class Probe
{
    private async Task BlastFurnaceTower(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);

        var clear = new List<(BlockPos, ushort)>();
        for (int a = -9; a <= -1; a++)
        for (int sd = -5; sd <= 5; sd++)
        {
            clear.Add((At(a, sd, -1), BlockIds.Granite));
            for (int up = 0; up <= 5; up++) clear.Add((At(a, sd, up), BlockIds.Air));
        }
        server.SetBlocks([.. clear]);

        // von West nach Ost: Herd (Mitte des Turms), Gebläse (Rückseite Osten), Achse, Dampfmaschine (Rückseite Westen) über Wasser
        var hearth = At(-7, 0);
        var blower = At(-6, 0);
        var engine = At(-4, 0);
        var tap = At(-7, 1); // Abstich zur Kamera hin (Süden)
        var build = new List<(BlockPos, ushort)>
        {
            (blower, Facings.Make(BlockIds.BlastFurnace, 1)), (At(-5, 0), BlockIds.Axle), (engine, Facings.Make(BlockIds.SteamEngine, 3)),
            (engine.Offset(0, -1, 0), BlockIds.Water),
        };
        for (int up = 0; up <= 2; up++)
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
        {
            var q = hearth.Offset(dx, up, dz);
            if (q == blower) continue;
            build.Add((q, dx == 0 && dz == 0 ? (up == 0 ? BlockIds.BlastHearth : BlockIds.Air) : q == tap ? BlockIds.TapHole : BlockIds.FireBrickWall));
        }
        server.SetBlocks([.. build]);
        await Until(() => build.All(b => s.Client.World.GetBlock(b.Item1) == b.Item2), 3, "Hochofen steht");

        server.PutInContainerForTest(hearth, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coke, 16));
        server.PutInContainerForTest(hearth, ContainerRules.InputSlot, new ItemStack(ItemIds.IronOreChunk, 40));
        server.PutInContainerForTest(hearth, ContainerRules.BlastFluxSlot, new ItemStack(BlockIds.Limestone, 4));
        server.PutInContainerForTest(engine, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 16));
        server.LightForTest(engine);
        s.Player.Body.Position = new Vec3d(tap.X + 0.5, feet.Y, tap.Z + 2.5);
        s.Player.Body.Yaw = 0; // nach Norden zum Abstich
        await Until(() => server.FurnaceInfoForTest(hearth) is { } t && !t.Contains("fehl") && !t.Contains("kein"), 3, "Hochofen vollständig");
        Note("Herd vor dem Anzünden: " + server.FurnaceInfoForTest(hearth)?.Replace("\n", " / "));
        await HoldIgnite(s, tap);
        await Until(() => s.Client.World.GetBlock(hearth) == BlockIds.BlastHearthLit, 5, "Hochofen über den Abstich angezündet");
        await Until(() => server.PowerAt(blower) is { Supply: > 0, Ratio: > 0.99 }, 5, "Gebläse hat volle Kraft");
        var p = server.PowerAt(blower);
        Note($"Gebläse: {p.Supply} erzeugt, {p.Demand} gebraucht, {p.Ratio:P0}");
        server.SetFurnaceTemperatureForTest(hearth, 1580); // statt eine Minute aufzuheizen

        if (Flames.BlastFurnaceTop(s.Client.World.GetBlock, hearth) is not { } top) Fail("keine Gichtflamme über dem Schacht");
        else Note($"Gichtflamme relativ zum Herd: ({top.X / 16f:0.0}, {top.Y / 16f:0.0}, {top.Z / 16f:0.0}) Blöcke");

        // von schräg vorn oben: Turm mit Gicht, Gebläse, Achse, Dampfmaschine
        var stand = At(-3, 5);
        var pillar = Enumerable.Range(0, 4).Select(i => (stand.Offset(0, i, 0), BlockIds.Stone)).ToArray();
        server.SetBlocks(pillar);
        await Until(() => s.Client.World.GetBlock(stand.Offset(0, 3, 0)) == BlockIds.Stone, 3, "Kamerasäule");
        s.Player.Body.Position = new Vec3d(stand.X + 0.5, stand.Y + 4, stand.Z + 0.5);
        await AimAt(s, hearth.Offset(1, 1, 0), 8, 8, 8);
        await Seconds(2.5);
        Shot("159_hochofen_tag");

        s.Client.SendChat("/zeit 0");
        await Until(() => Math.Abs(s.Client.Calendar.HourOfDay) < 0.2 || Math.Abs(s.Client.Calendar.HourOfDay - 24) < 0.2, 3, "Zeit auf Mitternacht");
        await Seconds(1.5);
        Shot("160_hochofen_nacht");
        server.SetBlocks([.. pillar.Select(p => (p.Item1, BlockIds.Air))]);
        s.Client.SendChat("/zeit 12");
        await Until(() => Math.Abs(s.Client.Calendar.HourOfDay - 12) < 0.2, 3, "Zeit zurück auf 12 Uhr");

        // über den Abstich öffnen: Roheisen und Schlacke
        s.Player.Body.Position = new Vec3d(tap.X + 0.5, feet.Y, tap.Z + 2.5);
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = -0.2;
        await Seconds(0.3);
        s.Client.UseBlock(tap);
        await Until(() => s.Client.Container?.Kind == ContainerKind.BlastFurnace, 3, "Abstich öffnet den Herd");
        await Until(() => s.Client.Container is { } c && c.Slots[ContainerRules.OutputSlot] is { Id: ItemIds.PigIron, Count: > 0 }
                          && c.Slots[ContainerRules.BlastSlagSlot] is { Id: ItemIds.Slag, Count: > 0 }, 15, "Roheisen und Schlacke");
        await Seconds(0.5);
        string info = s.Client.Container!.Info;
        Note("Hochofen: " + info.Replace("\n", " / "));
        var gauges = s.Client.Container.Gauges;
        Note($"Hochofen: {gauges.Heat} bei {gauges.Temperature:0} °C, unvollständig: {gauges.Incomplete}");
        if (gauges.Heat != HeatState.Burning || gauges.Temperature < 1000 || gauges.Incomplete || info.Contains("nicht fertig")) Fail("Hochofen nicht heiß oder nicht fertig");
        Shot("161_hochofen_fenster");
        s.SetInventoryOpen(false);

        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }
}
