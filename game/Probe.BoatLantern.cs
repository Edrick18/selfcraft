using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content.Thrown;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary><c>BoatLantern</c>: Laternen am Mast des Segelboots, bei Tag und bei Nacht, mit gerefftem und gesetztem Segel, vom Ruder und vom Ausguck aus.</summary>
public partial class Probe
{
    private async Task BoatLantern(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 12");
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 80);
        s.Player.Body.Position = Spot(feet, 0, 0, PoolSouth + 2);
        await Pool(s, feet);
        double surface = feet.Y - 1 + BlockRegistry.LiquidHeight(BlockIds.Water);
        int id = server.SpawnBoatForTest(BoatKind.SailBoat, Spot(feet, 0, 0, PoolSouth - 3) with { Y = surface }, 0);
        await Until(() => s.Client.Boats.TryGetValue(id, out var b) && b.Finished, 5, "das Segelboot liegt da");
        async Task Fit(ItemStack stack, Func<bool> done, string what)
        {
            server.ClearInventoryForTest("Probe");
            server.SetSlotForTest("Probe", 0, stack);
            await Until(() => s.Client.Inventory[0] == stack, 3, "in der Hand");
            s.Client.SelectSlot(0);
            await Seconds(0.2);
            s.Client.UseEntity(id);
            await Until(done, 5, what);
        }
        Vector3 L(double x, double y, double z) => s.Renderer.ToLocal(Boats.ToWorld(s.Client.Boats[id].Position, s.Client.Boats[id].Yaw, new Vec3d(x, y, z)));
        async Task Views(string name)
        {
            s.Hud.Visible = false;
            await Closeup(s, () => (L(6.5, 3.6, -5.5), L(0, 2.9, -0.4)), $"mast_{name}_ganz", 60, 0.6);
            await Closeup(s, () => (L(1.7, 5.7, -2.6), L(0, 5.45, -1.1)), $"mast_{name}_nah", 50, 0.4);
            await Closeup(s, () => (L(-1.9, 5.2, -0.9), L(0, 5.4, -1.1)), $"mast_{name}_seite", 50, 0.4);
            s.Hud.Visible = true;
        }
        ushort iron = Lanterns.Of(Metal.Iron).First, gold = Lanterns.Of(Metal.Gold, Lining.Silver, true).First;
        await Fit(new ItemStack(ThrownItems.Ratlines, 1), () => (s.Client.Boats[id].Flags & BoatFlags.Ratlines) != 0, "die Webleinen sind an");
        s.Client.SendChat("/zeit 23");
        await Seconds(2);
        s.Hud.Visible = false;
        await Closeup(s, () => (L(6.5, 3.6, -5.5), L(0, 2.9, -0.4)), "mast_ohne_nacht", 60, 0.6);
        s.Hud.Visible = true;
        s.Client.SendChat("/zeit 12");
        await Seconds(2);
        await Fit(new ItemStack(iron, 1), () => s.Client.BoatLanterns.GetValueOrDefault(id) == iron, "die eiserne hängt");
        await Views("eisen_tag");
        s.Client.SendChat("/zeit 23");
        await Seconds(2);
        await Views("eisen_nacht");
        s.Client.SendChat("/zeit 12");
        await Fit(new ItemStack(gold, 1), () => s.Client.BoatLanterns.GetValueOrDefault(id) == gold, "die kleine goldene hängt");
        await Seconds(2);
        await Views("gold_tag");

        await Fit(new ItemStack(iron, 1), () => s.Client.BoatLanterns.GetValueOrDefault(id) == iron, "wieder die eiserne");
        // an Bord: am Ruder bei Nacht, mit gesetztem Segel, dann im Ausguck
        server.ClearInventoryForTest("Probe");
        await Until(() => s.Client.Inventory[0].IsEmpty, 3, "leere Hand");
        s.Client.UseEntity(id);
        await Until(() => s.Client.Aboard is not null, 5, "eingestiegen");
        s.Client.SendChat("/zeit 23");
        await Seconds(2);
        Shot("mast_vom_ruder_nacht");
        s.Client.SendChat("/zeit 12");
        s.Client.BoatAction(BoatAct.Sail);
        await Until(() => (s.Client.Boats[id].Flags & BoatFlags.Sail) != 0, 5, "Segel gesetzt");
        await Seconds(1.6);
        await Views("segel");
        for (int i = 0; i < 5 && s.Client.Aboard?.Seat != 4; i++)
        {
            s.Client.BoatAction(BoatAct.NextSeat);
            await Seconds(0.5);
        }
        Note($"Platz im Ausguck: {s.Client.Aboard?.Seat}");
        Shot("mast_vom_ausguck");
        await Views("ausguck");
        s.Client.BoatAction(BoatAct.Leave);
        await Until(() => s.Client.Aboard is null, 5, "ausgestiegen");
    }
}
