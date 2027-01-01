using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Hochofen-Weg B, Teil 3: Gusseisen und Frischherd. Eine Dampfmaschine treibt über eine Achse das Gebläse, dessen Düse in den Frischherd
/// bläst; davor stehen Gussformen für Topf, Zahnrad und Rohr, in die flüssiges Gusseisen gegossen wird. Dann das Fenster des Frischherds
/// mit dem Ziel Stahl und die fertigen Gussstücke im Inventar.
/// </summary>
public partial class Probe
{
    private async Task FineryAndCastIron(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);
        int Slot(ushort id) => Array.FindIndex(s.Client.Inventory.Snapshot(), x => x.Id == id);

        var clear = new List<(BlockPos, ushort)>();
        for (int a = -9; a <= -1; a++)
        for (int sd = -5; sd <= 5; sd++)
        {
            clear.Add((At(a, sd, -1), BlockIds.Granite));
            for (int up = 0; up <= 5; up++) clear.Add((At(a, sd, up), BlockIds.Air));
        }
        server.SetBlocks([.. clear]);

        // von West nach Ost: Frischherd, Gebläse (Düse zum Herd), Achse, Dampfmaschine über Wasser
        var finery = At(-7, 0);
        var blower = At(-6, 0);
        var engine = At(-4, 0);
        var build = new List<(BlockPos, ushort)>
        {
            (finery, BlockIds.FineryForge), (blower, Facings.Make(BlockIds.BlastFurnace, 1)), (At(-5, 0), BlockIds.Axle),
            (engine, Facings.Make(BlockIds.SteamEngine, 3)), (engine.Offset(0, -1, 0), BlockIds.Water),
        };
        server.SetBlocks([.. build]);
        await Until(() => build.All(b => s.Client.World.GetBlock(b.Item1) == b.Item2), 3, "Frischherd, Gebläse und Dampfmaschine stehen");

        server.PutInContainerForTest(finery, ContainerRules.FuelSlot, new ItemStack(ItemIds.Charcoal, 32));
        server.PutInContainerForTest(finery, ContainerRules.InputSlot, new ItemStack(ItemIds.PigIron, 3));
        server.PutInContainerForTest(engine, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 16));
        server.LightForTest(engine);
        server.LightForTest(finery);
        await Until(() => s.Client.World.GetBlock(finery) == BlockIds.FineryForgeLit, 5, "Frischherd brennt");
        await Until(() => server.PowerAt(blower) is { Supply: > 0 }, 5, "Gebläse hat Kraft");
        server.SetFurnaceTemperatureForTest(finery, 1450); // statt aufzuheizen

        // drei Gussformen vor dem Spieler, mit Gusseisen aus einem Tiegel gefüllt
        await ClearHotbar(s);
        var molds = new[] { (At(-2, 2), ItemIds.PotMold), (At(-2, 3), ItemIds.GearMold), (At(-2, 4), ItemIds.PipeMold) };
        foreach (var (spot, mold) in molds)
        {
            s.Client.SendChat($"/gib {ItemRegistry.Get(mold).Key} 1");
            await Until(() => Slot(mold) is >= 0 and < Inventory.HotbarSize, 3, ItemRegistry.Get(mold).Name);
            s.Player.Body.Position = new Vec3d(spot.X + 2.5, feet.Y, spot.Z + 0.5);
            await Seconds(0.2);
            s.Client.SelectSlot(Slot(mold));
            await Seconds(0.1);
            s.Client.UseBlock(spot.Offset(0, -1, 0));
            await Until(() => s.Client.World.GetBlock(spot) == BlockIds.CastingMold, 3, ItemRegistry.Get(mold).Name + " am Boden");
        }
        int hand = Enumerable.Range(0, Inventory.HotbarSize).First(i => s.Client.Inventory[i].IsEmpty);
        server.SetOffHandForTest("Probe", new ItemStack(ItemIds.SteelTongs, 1));
        server.SetSlotForTest("Probe", hand, Casting.Molten(Metal.CastIron, 3 * Casting.UnitsPerMold, 1320));
        await Until(() => s.Client.Inventory[hand].Id == ItemIds.CrucibleMolten, 3, "Tiegel mit 300 Einheiten Gusseisen");
        s.Client.SelectSlot(hand);
        foreach (var (spot, _) in molds)
        {
            s.Player.Body.Position = new Vec3d(spot.X + 2.5, feet.Y, spot.Z + 0.5);
            await Seconds(0.2);
            s.Client.UseBlock(spot);
            await Until(() => server.MoldAt(spot) is { Metal: Metal.CastIron, Units: 100 }, 3, "Form mit Gusseisen gefüllt");
        }

        // von schräg oben: Dampfmaschine, Achse, Gebläse, Frischherd mit Flamme, davor die glühenden Formen
        var stand = At(-1, 6);
        var pillar = Enumerable.Range(0, 3).Select(i => (stand.Offset(0, i, 0), BlockIds.Stone)).ToArray();
        server.SetBlocks(pillar);
        await Until(() => s.Client.World.GetBlock(stand.Offset(0, 2, 0)) == BlockIds.Stone, 3, "Kamerasäule");
        s.Player.Body.Position = new Vec3d(stand.X + 0.5, stand.Y + 3, stand.Z + 0.5);
        await AimAt(s, At(-4, 1), 8, 8, 8);
        await Seconds(1.5);
        Shot("162_frischherd_tag");
        s.Client.SendChat("/zeit 0");
        await Until(() => Math.Abs(s.Client.Calendar.HourOfDay) < 0.2 || Math.Abs(s.Client.Calendar.HourOfDay - 24) < 0.2, 3, "Zeit auf Mitternacht");
        await Seconds(1.5);
        Shot("163_frischherd_nacht");
        s.Client.SendChat("/zeit 12");
        await Until(() => Math.Abs(s.Client.Calendar.HourOfDay - 12) < 0.2, 3, "Zeit zurück auf 12 Uhr");
        server.SetBlocks([.. pillar.Select(p => (p.Item1, BlockIds.Air))]);

        // Fenster des Frischherds: Ziel Stahl, ein Roheisen wird Blasenstahl
        s.Player.Body.Position = new Vec3d(finery.X + 0.5, feet.Y, finery.Z + 2.5);
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = -0.3;
        await Seconds(0.3);
        s.Client.UseBlock(finery);
        await Until(() => s.Client.Container?.Kind == ContainerKind.Finery, 3, "Frischherd offen");
        s.Client.ContainerSetting(SettingKey.FineryTarget, 1);
        await Until(() => s.Client.Container is { Setting: 1 }, 3, "Ziel Stahl");
        await Until(() => s.Client.Container?.Slots[ContainerRules.OutputSlot] is { Id: ItemIds.BlisterSteel, Count: > 0 }, 30, "Roheisen zu Stahl gefrischt");
        await Seconds(0.5);
        Note("Frischherd: " + s.Client.Container!.Info.Replace("\n", " / "));
        Shot("164_frischherd_fenster");
        s.SetInventoryOpen(false);

        // Gussstücke aus den Formen nehmen und im Inventar zeigen
        foreach (var (spot, _) in molds)
        {
            await Until(() => server.MoldAt(spot).Temperature < Heat.MeltPoint(Metal.CastIron), 60, "Gusseisen erstarrt");
            server.SetFireTemperatureForTest(spot, 190); // herausnehmen geht erst unter 200 °C
        }
        s.Client.SelectSlot(Enumerable.Range(0, Inventory.HotbarSize).First(i => s.Client.Inventory[i].IsEmpty));
        foreach (var (spot, _) in molds)
        {
            s.Player.Body.Position = new Vec3d(spot.X + 2.5, feet.Y, spot.Z + 0.5);
            await Seconds(0.2);
            s.Client.UseBlock(spot);
            await Until(() => server.MoldAt(spot).Units == 0, 3, "Gussstück herausgenommen");
        }
        await Until(() => Slot(ItemIds.CastIronGear) >= 0 && Slot(ItemIds.CastIronPipe) >= 0 && Slot(Selfcraft.Core.Content.VariantIds.IronPot) >= 0, 3, "Zahnrad, Rohr und Topf im Inventar");
        s.SetInventoryOpen(true);
        await Seconds(0.6);
        Shot("165_gussstuecke");
        s.SetInventoryOpen(false);
        server.SetBlocks([.. molds.Select(m => (m.Item1, BlockIds.Air))]);

        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }
}
