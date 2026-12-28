using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Content.Thrown;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Probelauf der Wurfsachen (Schritt „Wurf“): Strohpuppe, Gegenstände, Bienengranate, Segelboot mit Anker und Webleinen.</summary>
public partial class Probe
{
    partial void ThrownSteps(List<(string Step, Func<GameSession, Task> Run)> steps)
    {
        steps.Add(("Wurf", ThrownLook));
        steps.Add(("Schraube", ScrewLook)); // Probe.Screw.cs
    }

    private async Task ThrownLook(GameSession s)
    {
        var server = s.Server!;
        var feet = await Paddock(s, 10, 6, 34);
        int id = Selfcraft.Core.Content.ContentPacks.ProbesFrom + (int)Selfcraft.Core.Content.ContentId.Thrown * Selfcraft.Core.Content.ContentPacks.ProbesPerPack;
        Vec3d Spot(double side, double ahead, double up) => new(feet.X + 0.5 + side, feet.Y + up, feet.Z + 0.5 + ahead);
        void Stand(double side, double ahead) => s.Player.Body.Position = Spot(side, ahead, 0);

        int slot = 0;
        foreach (var (item, count) in new[] { (ThrownItems.StrawDummy, 1), (ThrownItems.Sling, 1), (ThrownItems.BeenadeOpen, 4), (ThrownItems.Beenade, 2), (ThrownItems.Snowball, 8),
                     (ThrownItems.StoneSnowball, 8), (ThrownItems.SnowGrenade, 2), (ThrownItems.StoneAnchor, 1), (ThrownItems.Ratlines, 1) })
            server.SetSlotForTest("Probe", slot++, new ItemStack(item, count));
        Stand(0, 0);
        s.Client.SelectSlot(0);
        await Seconds(0.5);
        s.Client.SendContent(new PlaceDummyMsg(feet.Offset(1, -1, 4)));
        await Until(() => s.Client.Entities.Values.Any(e => e.Kind == ThrownKinds.Dummy), 5, "die Puppe steht");
        s.Client.SelectSlot(1); // die Schleuder in der Hand
        LookAt(s, Spot(0.6, 4, 1.1));
        await Seconds(1.5);
        Shot($"{id}_puppe");

        // die Bienengranate zerspringt an der Wand
        var wall = new List<(BlockPos, ushort)>();
        for (int dx = -5; dx <= -2; dx++)
        for (int up = 0; up <= 3; up++) wall.Add((feet.Offset(dx, up, 8), BlockIds.Stone));
        server.SetBlocks([.. wall]);
        s.Client.SelectSlot(3);
        LookAt(s, Spot(-3, 8, 1.6));
        double yaw = s.Player.Body.Yaw, pitch = s.Player.Body.Pitch + 0.04;
        await Seconds(0.3);
        s.Client.Shoot(false, yaw, pitch);
        await Seconds(1);
        s.Client.Shoot(true, yaw, pitch);
        await Until(() => s.Client.Entities.Values.Any(e => e.Kind == ThrownKinds.BeeMob), 5, "das Volk ist los");
        await Seconds(1.2);
        var bees = s.Client.Entities.Values.First(e => e.Kind == ThrownKinds.BeeMob);
        LookAt(s, bees.Position);
        await Seconds(0.2);
        Shot($"{id + 1}_bienen");
        await Until(() =>
        {
            if (s.Client.Entities.TryGetValue(bees.Id, out var b)) s.Client.Attack(b.Id);
            return !s.Client.Entities.ContainsKey(bees.Id);
        }, 20, "die Bienen sind vertrieben");

        // ein Teich mit dem Segelboot: Anker und Webleinen dran
        var pond = new List<(BlockPos, ushort)>();
        for (int dx = -10; dx <= 10; dx++)
        for (int dz = 12; dz <= 30; dz++)
        {
            pond.Add((feet.Offset(dx, -3, dz), BlockIds.Stone));
            pond.Add((feet.Offset(dx, -2, dz), BlockIds.Water));
            pond.Add((feet.Offset(dx, -1, dz), BlockIds.Water));
        }
        server.SetBlocks([.. pond]);
        await Seconds(1);
        int boat = server.SpawnBoatForTest(BoatKind.SailBoat, new Vec3d(feet.X + 0.5, feet.Y - 1 + BlockRegistry.LiquidHeight(BlockIds.Water) - 0.42, feet.Z + 16.5), Math.PI / 2);
        await Until(() => s.Client.Boats.ContainsKey(boat) && s.Client.Boats[boat].Finished, 10, "das Segelboot liegt im Teich");
        Stand(0, 11);
        s.Client.SelectSlot(7);
        await Seconds(0.8);
        s.Client.UseEntity(boat);
        await Until(() => (s.Client.Boats[boat].Flags & BoatFlags.Anchor) != 0, 5, "der Anker hängt");
        s.Client.SelectSlot(8);
        await Seconds(0.3);
        s.Client.UseEntity(boat);
        await Until(() => (s.Client.Boats[boat].Flags & BoatFlags.Ratlines) != 0, 5, "die Webleinen sind an");
        s.Client.SelectSlot(1);
        Stand(3.5, 8.5);
        LookAt(s, Spot(-0.5, 16, 1.8));
        await Seconds(1.5);
        Shot($"{id + 2}_segelboot");

        Stand(0, 11);
        await Seconds(0.3);
        s.Client.SelectSlot(9); // leere Hand: einsteigen
        await Seconds(0.3);
        s.Client.UseEntity(boat);
        await Until(() => s.Client.Aboard is not null, 5, "eingestiegen");
        for (int i = 0; i < 4; i++)
        {
            s.Client.BoatAction(BoatAct.NextSeat);
            await Seconds(0.5);
        }
        await Until(() => s.Client.Aboard is { Seat: 4 }, 5, "oben im Mast");
        s.Player.Body.Pitch = -0.55;
        await Seconds(2);
        Shot($"{id + 3}_ausguck");
        s.Client.BoatAction(BoatAct.Leave);
    }
}
