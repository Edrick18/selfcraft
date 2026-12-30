using System;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content.Thrown;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;
using Selfcraft.Game.Player;

namespace Selfcraft.Game;

/// <summary><c>BoatLookout</c>: die Haltung im Ausguck des Segelboots, wie Mitspieler sie sehen (bloß und in Rüstung, mit dem Blick nach vorn und zur Seite) und aus der eigenen Sicht.</summary>
public partial class Probe
{
    private async Task BoatLookout(GameSession s)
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
        ushort iron = Lanterns.Of(Metal.Iron).First;
        foreach (ushort item in new[] { ThrownItems.Ratlines, iron })
        {
            server.ClearInventoryForTest("Probe");
            server.SetSlotForTest("Probe", 0, new ItemStack(item, 1));
            await Until(() => s.Client.Inventory[0].Id == item, 3, "in der Hand");
            s.Client.SelectSlot(0);
            await Seconds(0.2);
            s.Client.UseEntity(id);
            await Until(() => s.Client.Inventory[0].IsEmpty, 5, "angebracht");
        }
        s.Client.UseEntity(id);
        await Until(() => s.Client.Aboard is not null, 5, "eingestiegen");
        for (int i = 0; i < 5 && s.Client.Aboard?.Seat != 4; i++)
        {
            s.Client.BoatAction(BoatAct.NextSeat);
            await Seconds(0.5);
        }
        if (s.Client.Aboard?.Seat != 4) { Fail("nicht im Ausguck"); return; }
        await Seconds(0.6);
        s.Player.Body.Pitch = 0;
        Shot("ausguck_blick_vorn");
        s.Player.Body.Pitch = -1.2;
        await Seconds(0.3);
        s.Hud.Visible = false;
        Shot("ausguck_blick_hinunter");
        s.Player.Body.Pitch = 0;

        Vector3 L(double x, double y, double z) => s.Renderer.ToLocal(Boats.ToWorld(s.Client.Boats[id].Position, s.Client.Boats[id].Yaw, new Vec3d(x, y, z)));
        while (s.Player.View != CameraView.Outside) s.Player.CycleView();
        async Task Round(string name)
        {
            foreach (var (turn, side) in new[] { (0.0, "vorn"), (1.2, "links"), (-1.2, "rechts") })
            {
                s.Player.Body.Yaw = s.Client.Boats[id].Yaw + turn;
                await Closeup(s, () => (L(1.5, 6.6, -2.7), L(0, 6.05, -0.7)), $"ausguck_{name}_{side}_schraeg", 50, 0.4);
                await Closeup(s, () => (L(-2.4, 6.1, -0.9), L(0, 6.1, -0.75)), $"ausguck_{name}_{side}_seite", 50, 0.3);
                await Closeup(s, () => (L(0.01, 5.0, -2.6), L(0, 6.0, -0.75)), $"ausguck_{name}_{side}_unten", 50, 0.3);
            }
        }
        await Round("bloss");
        server.SetSlotForTest("Probe", 0, new ItemStack(iron, 1));
        foreach (var piece in new[] { ArmorPiece.Helmet, ArmorPiece.Chest, ArmorPiece.Legs, ArmorPiece.Boots }) server.SetArmorForTest("Probe", (int)piece, Metals.Armor(Metal.Iron, piece));
        await Seconds(0.8);
        await Round("ruestung");
        while (s.Player.View != CameraView.First) s.Player.CycleView();
        s.Hud.Visible = true;
        s.Client.BoatAction(BoatAct.Leave);
        await Until(() => s.Client.Aboard is null, 5, "ausgestiegen");
    }
}
