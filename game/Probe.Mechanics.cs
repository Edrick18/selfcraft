using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Meilenstein 5 im Probelauf: Wasserrad, Mühle, Hochofen, Dampfmaschine mit Pumpe, Förderband und Lagerhaus.</summary>
public partial class Probe
{
    private async Task MechanicsAndIndustry(GameSession s)
    {
        var server = s.Server!;
        await ClearHotbar(s);

        // Bühne östlich des Spielers (Blick nach +X): Steinboden, darüber Luft
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);
        var stage = new List<(BlockPos, ushort)>();
        for (int a = 1; a <= 9; a++)
        for (int sd = -6; sd <= 6; sd++)
        {
            stage.Add((At(a, sd, -2), BlockIds.Stone));
            stage.Add((At(a, sd, -1), BlockIds.Stone));
            for (int up = 0; up <= 4; up++) stage.Add((At(a, sd, up), BlockIds.Air));
        }
        server.SetBlocks(stage.ToArray());
        await Until(() => s.Client.World.GetBlock(At(5, 0, -1)) == BlockIds.Stone && s.Client.World.GetBlock(At(5, 0, 2)) == BlockIds.Air, 3, "Bühne frei");
        s.Player.Body.Yaw = -MathF.PI / 2;

        // Die Dampfmaschine steht über Wasser und schaut nach Westen (Kraft nur an der Rückseite, Teil 3). Eine Achse führt in ein
        // Verteilergetriebe: nach Westen in das Gebläse des Hochofens (Rückseite Osten; Hochofen-Weg B, Teil 2: Herd dahinter im Bauwerk), nach Süden in die Nockenwelle des Hammerwerks (Kopf nach
        // Westen über einem Amboss), nach oben in ein zweites
        // Verteilergetriebe; das treibt oben die Handmühle (Kraft nur von oben oder unten) und nach Osten über die Dampfmaschine hinweg
        // von oben die Pumpe. Wasser fließt (Schritt 6, Teil 4: nur an Anschlüssen) aus dem Auslauf der Pumpe nach Norden in ein Rohr, von
        // dort in den Speisewasserstutzen der Dampfmaschine (Norden) und ins Rieselrohr.
        var pump = At(8, -3);
        var engine = At(7, -3);
        var pipe = At(7, -4);
        var irrigator = At(6, -4);
        var hub = At(5, -3);
        var blast = At(3, -3);   // Gebläse
        var hearth = At(2, -3);
        var tap = At(2, -2);     // Abstich zum Spieler hin
        var hammer = At(5, -2);
        var mill = At(5, -3, 2);
        server.SetBlocks((At(8, -3, -1), BlockIds.Water), (At(7, -3, -1), BlockIds.Water),
            (pump, BlockIds.Pump), (engine, Facings.Make(BlockIds.SteamEngine, 3)), (pipe, BlockIds.WaterPipe), (irrigator, BlockIds.Irrigator),
            (At(8, -4), BlockIds.WaterPipe),
            (At(6, -3), BlockIds.Axle), (hub, BlockIds.Distributor), (At(4, -3), BlockIds.Axle), (blast, Facings.Make(BlockIds.BlastFurnace, 1)),
            (hammer, Facings.Make(BlockIds.TripHammer, 3)), (At(4, -2), BlockIds.Anvil), (At(5, -3, 1), BlockIds.Distributor), (mill, BlockIds.Millstone),
            (At(6, -3, 1), BlockIds.Axle), (At(7, -3, 1), BlockIds.Axle), (At(8, -3, 1), PowerNet.Gear(1, 3)));
        await Until(() => s.Client.World.GetBlock(irrigator) is BlockIds.Irrigator or BlockIds.IrrigatorWet, 3, "Kraftwerk steht");
        var furnace = new List<(BlockPos, ushort)>();
        for (int up = 0; up <= 2; up++)
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
        {
            var q = hearth.Offset(dx, up, dz);
            if (q == blast) continue;
            furnace.Add((q, dx == 0 && dz == 0 ? (up == 0 ? BlockIds.BlastHearth : BlockIds.Air) : q == tap ? BlockIds.TapHole : BlockIds.FireBrickWall));
        }
        server.SetBlocks([.. furnace]);
        await Until(() => s.Client.World.GetBlock(tap) == BlockIds.TapHole, 3, "Hochofen steht");
        server.PutInContainerForTest(mill, ContainerRules.MachineInSlot, new ItemStack(ItemIds.Wheat, 64));
        server.PutInContainerForTest(hearth, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coke, 16));
        server.PutInContainerForTest(hearth, ContainerRules.InputSlot, new ItemStack(ItemIds.IronOreChunk, 40));
        server.PutInContainerForTest(hearth, ContainerRules.BlastFluxSlot, new ItemStack(ItemIds.Quicklime, 10));
        server.LightForTest(hearth);
        server.PutInContainerForTest(engine, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 16));
        server.LightForTest(engine);

        // Förderstrecke: Truhe → Trichter → Rutsche (Schritt 6: fällt vorn hinaus aufs Band) → Band, Bandrolle, Band → Lagerzugang; ein Windrad treibt die Rolle
        var source = At(2, 3, 3);
        var chute = At(2, 3, 1);
        var port = At(6, 3);
        var wind = At(4, 5, 2); // Windrotor mit zwei Segelsätzen auf Achsen neben dem Band, Achse quer zum Band
        var terminal = At(7, 2);
        var storagePipe = At(7, 3);
        var chest = At(8, 2);
        var alarm = At(7, 1);
        // Das Windrad braucht freien Himmel: über der Nabe wegräumen, was dort von Bäumen hängt
        server.SetBlocks([.. Enumerable.Range(1, 48).Select(up => (wind.Offset(0, up, 0), BlockIds.Air))]);
        server.SetBlocks((source, BlockIds.Chest), (At(2, 3, 2), BlockIds.Hopper), (chute, (ushort)(BlockIds.Chute + 1)),
            (At(3, 3), (ushort)(BlockIds.Conveyor + 1)), (At(4, 3), (ushort)(BlockIds.BeltRoller + 1)), (At(5, 3), (ushort)(BlockIds.Conveyor + 1)), // mittlere Bandrolle: nur sie hat die Welle zum Windrad
            // Lagerzugang, Lagerhaus und Lagermelder als Teile an der Leitung, jeweils nach Westen (zum Band und zum Spieler)
            (port, StorageParts.MakeFor(BlockIds.StoragePort, 1)), (wind, Rotors.Make(RotorKind.WindSmall, 1, 2)), (storagePipe, BlockIds.StoragePipe),
            (terminal, StorageParts.Make(4, 1)), (At(4, 4, 1), BlockIds.AxleY), (chest, BlockIds.Chest), (alarm, StorageParts.MakeFor(BlockIds.StorageAlarm, 1)),
            // Winkelgetriebe: vom Rotor nach unten, unten zum Band
            (At(4, 4, 2), PowerNet.Gear(3, 4)), (At(4, 4), PowerNet.Gear(2, 5)));
        await Until(() => StorageParts.Is(s.Client.World.GetBlock(alarm)), 3, "Förderstrecke steht");
        server.PutInContainerForTest(source, 0, new ItemStack(ItemIds.Flint, 24));
        server.PutInContainerForTest(chest, 0, new ItemStack(BlockIds.Log, 20));
        server.SetContainerSettingForTest(alarm, ItemIds.Flint, 64);

        await Until(() => s.Client.World.GetBlock(irrigator) == BlockIds.IrrigatorWet, 5, "Pumpe füllt das Rieselrohr");
        await Until(() => Facings.Base(s.Client.World.GetBlock(engine)) == BlockIds.SteamEngineLit && s.Client.World.GetBlock(hearth) == BlockIds.BlastHearthLit, 3, "Feuer brennen");
        server.SetFurnaceTemperatureForTest(hearth, 1580); // statt eine Minute aufzuheizen
        await Until(() => s.Client.Entities.Values.Any(e => e.Kind == Selfcraft.Core.Entities.EntityKind.Item), 5, "Feuerstein auf dem Band");
        await Until(() => s.Client.World.GetBlock(alarm) == StorageParts.MakeFor(BlockIds.StorageAlarmOn, 1), 4, "Lagermelder leuchtet (zu wenig Feuerstein)");
        var p = server.PowerAt(mill);
        Note($"Kraftnetz Dampfmaschine: {p.Supply} erzeugt, {p.Demand} gebraucht, {p.Ratio:P0}; Dampfmaschine: {server.PowerAt(engine).Supply}; Windrad: {server.PowerAt(wind).Supply}");
        if (server.PowerAt(engine).Supply != Mechanics.SteamEnginePower) Fail("Dampfmaschine gibt keine volle Kraft");
        if (server.PowerAt(wind).Supply == 0) Fail("Windrad bekommt keinen Wind, das Band steht");
        s.Player.Body.Pitch = -0.42;
        await Seconds(1.2);
        Shot("42_fabrik");

        // Blick nach rechts auf die Förderstrecke
        s.Player.Body.Yaw = -MathF.PI / 2 - 0.55f;
        s.Player.Body.Pitch = -0.5;
        await Seconds(0.8);
        Note("Blickziel: " + s.Hud.LookAtText);
        Shot("43_foerderband");

        // Mühle öffnen: Kraft und Fortschritt
        s.Player.Body.Yaw = -MathF.PI / 2;
        await Until(() => server.ContainerSlotsForTest(mill)[ContainerRules.MachineOutSlot].Count > 0, 15, "Mühle mahlt");
        s.Client.UseBlock(mill);
        await Until(() => s.Client.Container?.Kind == ContainerKind.Mill, 3, "Mühle offen");
        await Seconds(0.8);
        Note("Mühle: " + s.Client.Container!.Info.Replace("\n", " / "));
        Shot("44_muehle");
        s.SetInventoryOpen(false);
        await Seconds(0.2);

        // Ein paar Schritte vor, damit Hochofen und Lagerhaus in Reichweite sind
        s.Player.Body.Position = new Vec3d(feet.X + 3.5, feet.Y, feet.Z + 0.5);
        await Seconds(0.5);
        s.Client.UseBlock(tap);
        await Until(() => s.Client.Container?.Kind == ContainerKind.BlastFurnace, 3, "Hochofen über den Abstich offen");
        await Until(() => s.Client.Container is { } c && c.Slots[ContainerRules.OutputSlot] is { Id: ItemIds.PigIron, Count: > 0 }, 10, "Hochofen gibt Roheisen");
        await Seconds(0.5);
        Note("Hochofen: " + s.Client.Container!.Info.Replace("\n", " / "));
        Shot("45_hochofen");
        s.SetInventoryOpen(false);
        await Seconds(0.2);

        // Lagerhaus-Brett: alles, was über das Band kam, ist im Lager
        await Until(() => server.ContainerSlotsForTest(source).All(x => x.IsEmpty), 20, "Truhe leer gefördert");
        await Seconds(1.5);
        Note($"Feuerstein: Lager {server.ContainerSlotsForTest(chest).Where(x => x.Id == ItemIds.Flint).Sum(x => x.Count)}, Inventar {s.Client.Inventory.CountOf(ItemIds.Flint)}, lose {server.LooseItemCount(ItemIds.Flint)}");
        s.Client.UseBlock(terminal);
        await Until(() => s.Client.Terminal is { Tier: 4 } t && t.Entries.Any(e => e.ItemId == ItemIds.Flint && e.Count >= 20) && s.InventoryScreen.IsOpen, 8,
            "Lagerhaus zeigt den Feuerstein vom Band");
        await Seconds(0.5);
        Shot("46_lagerhaus");
        s.SetInventoryOpen(false);
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = 0;
        await Seconds(0.3);
    }
}
