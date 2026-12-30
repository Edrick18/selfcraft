using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

public partial class Probe
{
    /// <summary>Aufzug: aufbauen, von Hand und mit Winde fahren, Mitspieler, Tier und Gegenstand darauf, Hebel, Schalter, alle vier Richtungen.</summary>
    private async Task MeadowElevator(GameSession s)
    {
        var server = s.Server!;
        var feet = await SpeciesMeadow(s);
        BlockPos rail = feet.Offset(0, 0, -8), low = rail.Offset(2, 1, 0), high = rail.Offset(2, 6, 0), winch = rail.Offset(-1, 1, 0), wheel = winch.Offset(-3, 0, 0);
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -2; x <= 5; x++)
        for (int y = 0; y <= 9; y++) b[rail.Offset(x, y, -1)] = BlockIds.Stone;
        for (int x = 2; x <= 5; x++)
        for (int z = 0; z <= 3; z++) b[rail.Offset(x, 4, z)] = BlockIds.Planks;
        for (int y = 0; y < 4; y++) b[rail.Offset(5, y, 3)] = BlockIds.Log;
        for (int y = 0; y <= 8; y++) b[rail.Offset(0, y, 0)] = BlockIds.ElevatorRail;
        (b[low], b[high]) = (BlockIds.ElevatorSwitch, BlockIds.ElevatorSwitch);
        server.SetBlocks([.. b.Select(x => (x.Key, x.Value))]);
        await Until(() => s.Client.World.GetBlock(high) == BlockIds.ElevatorSwitch, 5, "der Schacht steht");

        // Plattform mit der Maus anhängen
        server.SetSlotForTest("Probe", 0, new ItemStack(MeadowItems.ElevatorPlatform, 1));
        s.Client.SelectSlot(0);
        await Until(() => s.Client.Inventory[0].Id == MeadowItems.ElevatorPlatform, 3, "Plattform in der Hand");
        await Still(s, Spot(feet, 0.2, 0, -5), Spot(feet, 0, 0.9, -8.4), 0.6);
        Shot("aufzug_01_schiene");
        GunMouse(MouseButton.Right, true);
        await Seconds(0.15);
        GunMouse(MouseButton.Right, false);
        await Until(() => s.Client.Lifts.Count == 1, 5, "die Plattform hängt");
        if (s.Client.Lifts.Count == 0) return;
        var lift = s.Client.Lifts.Values.First();
        s.Client.SelectSlot(8);
        await Still(s, Spot(feet, 1.6, 0, -3.4), Spot(feet, 0.7, 0.9, -8), 0.8);
        Shot("aufzug_02_unten");

        // Mitfahrer: Bernd mit eigenem Körper, ein Schwein, ein Stein
        var bernd = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10));
        var mate = new PlayerBody { Position = new(rail.X + 1.6, rail.Y + 0.4, rail.Z + 0.5) };
        int pig = -1;
        double worst = 0, jump = 0, seen = double.NaN, last = 0.02;
        void Ride()
        {
            double dt = Math.Min(0.1, GetProcessDeltaTime());
            bernd.Poll(_ => { });
            bernd.GlideElevators(dt);
            mate.Decks = bernd.DecksNear(mate.Position);
            if (bernd.World.HasChunk(rail.Chunk))
                for (double left = dt; left > 1e-9; left -= 1.0 / 60) mate.Step(bernd.World, default, Math.Min(left, 1.0 / 60));
            bernd.SendMove(mate.Position, 2.4f, 0);
        }
        async Task RideFor(double seconds, bool watch, Func<bool>? until = null)
        {
            for (double t = 0; t < seconds && until?.Invoke() != true; t += GetProcessDeltaTime())
            {
                await Frame();
                Ride();
                if (!watch) continue;
                // der eigene Körper sitzt in jedem Bild auf der gezeichneten Platte
                if (s.Elevators.TopOf(lift.Id) is { } top) worst = Math.Max(worst, Math.Abs(s.Player.Body.Position.Y - top));
                double eye = s.Player.Body.Position.Y;
                if (!double.IsNaN(seen)) jump = Math.Max(jump, Math.Abs(eye - seen) / Math.Max(last, GetProcessDeltaTime()));
                (seen, last) = (eye, Math.Max(0.005, GetProcessDeltaTime()));
            }
        }
        void Board(double x, double z, double tx, double ty, double tz)
        {
            LookFrom(s, new Vec3d(rail.X + x, lift.Body.Top + 0.02, rail.Z + z), new Vec3d(rail.X + tx, lift.Body.Top + ty, rail.Z + tz));
            s.Player.Body.Velocity = Vec3d.Zero;
        }
        try
        {
            await RideFor(1.5, false);
            // nach anderen Schritten kommt Bernd womöglich weit weg in die Welt: an seinen Platz holen
            s.Client.SendChat(FormattableString.Invariant($"/tp {rail.X + 1.6} {lift.Body.Top + 0.1} {rail.Z + 0.5} Bernd"));
            await RideFor(0.4, false);
            (mate.Position, mate.Velocity) = (new(rail.X + 1.6, lift.Body.Top + 0.1, rail.Z + 0.5), Vec3d.Zero);
            await RideFor(0.4, false);
            Board(0.6, 1.6, 0.35, 1.0, 0.2);
            server.DropItemForTest(new Vec3d(rail.X + 0.9, rail.Y + 0.6, rail.Z + 0.6), new ItemStack(BlockIds.Stone, 1), 300);
            await RideFor(0.6, false);
            Shot("aufzug_03_hebel");

            // mit der Maus am oberen Hebel
            Aim(s, new Vec3d(lift.Deck.Post.X, lift.Body.Top + 1.2, lift.Deck.Post.Z));
            await RideFor(0.3, false);
            if (s.Player.AimedElevator?.Part != ElevatorPart.Up) Fail($"Aufzug: der obere Hebel ist nicht im Blick ({s.Player.AimedElevator?.Part})");
            GunMouse(MouseButton.Right, true);
            await RideFor(0.1, false);
            GunMouse(MouseButton.Right, false);
            await RideFor(2.5, true, () => lift.V > 0.5);
            await RideFor(1.2, true);
            pig = server.SpawnAnimalForTest(EntityKind.Pig, 0, new Vec3d(rail.X + 1.5, lift.Body.Top + 0.1, rail.Z + 1.4)); // oben läuft es nicht mehr davon
            await RideFor(0.3, true);
            Shot("aufzug_04_fahrt_hebel");
            Aim(s, new Vec3d(rail.X + 1.6, lift.Body.Top + 0.9, rail.Z + 0.5));
            await RideFor(0.6, true);
            Shot("aufzug_05_mitfahrer");
            await RideFor(12, true, () => lift.V == 0);
            await RideFor(0.4, true);
            if (Math.Abs(s.Player.Body.Position.Y - (rail.Y + 5)) > 0.02) Fail($"Aufzug: hält nicht bündig mit dem Stockwerk ({s.Player.Body.Position.Y - rail.Y:0.00})");
            Aim(s, new Vec3d(rail.X + 4.5, rail.Y + 5.2, rail.Z + 1.5));
            await RideFor(0.6, true);
            Shot("aufzug_06_oben_buendig");
            Note($"Aufzug von Hand: Abstand {worst:0.0000}, schnellste Bewegung {jump:0.00} Blöcke/s");
            if (worst > 0.01) Fail($"Aufzug: der Körper löst sich von der Platte ({worst:0.000})");

            // Winde und Wasserrad; von unten gesehen, Bernd fährt
            var power = new Dictionary<BlockPos, ushort> { [winch] = (ushort)(BlockIds.ElevatorWinch + 3), [winch.Offset(-1, 0, 0)] = BlockIds.Axle, [winch.Offset(-2, 0, 0)] = BlockIds.Axle, [wheel] = BlockIds.WaterWheel };
            for (int dz = -4; dz <= 4; dz++)
            {
                power[wheel.Offset(0, -2, dz)] = BlockIds.Stone;
                power[wheel.Offset(-1, -1, dz)] = BlockIds.Stone;
                power[wheel.Offset(1, -1, dz)] = BlockIds.Stone;
            }
            (power[wheel.Offset(0, -1, -4)], power[wheel.Offset(0, -1, 4)], power[wheel.Offset(0, -1, -3)]) = (BlockIds.Stone, BlockIds.Stone, BlockIds.Water);
            server.SetBlocks([.. power.Select(x => (x.Key, x.Value))]);
            await RideFor(5, false);
            LookFrom(s, Spot(feet, 2.5, 0, 0.5), Spot(feet, -0.5, 2.8, -8));
            await RideFor(0.5, false);
            Shot("aufzug_07_von_unten");
            bernd.PullElevator(lift.Id, ElevatorPart.Up);
            double fast = 0;
            await RideFor(6, false, () => { fast = Math.Max(fast, lift.V); return lift.Y > rail.Y + 6.6; });
            Shot("aufzug_08_winde_fahrt");
            await RideFor(6, false, () => lift.V == 0);
            Note($"Aufzug mit Winde: {fast:0.00} Blöcke/s");
            if (fast < 1) Fail($"Aufzug: die Winde zieht nicht ({fast:0.00})");
            LookFrom(s, Spot(feet, -1.6, 0, -5.4), Spot(feet, -1.2, 1.2, -8));
            await RideFor(0.6, false);
            Shot("aufzug_09_winde_nah");

            // Unten rufen: Schalter mit der Maus
            LookFrom(s, Spot(feet, 2.6, 0, -5.8), Spot(feet, 2, 1.5, -8.4));
            await RideFor(0.5, false);
            Shot("aufzug_10_schalter");
            GunMouse(MouseButton.Right, true);
            await RideFor(0.1, false);
            GunMouse(MouseButton.Right, false);
            await RideFor(3, false, () => lift.V < -0.5);
            if (lift.V > -0.3) Fail("Aufzug: der Schalter ruft sie nicht");
            await RideFor(0.6, false);
            Shot("aufzug_11_kommt_herab");
            await RideFor(15, false, () => lift.V == 0);
            if (Math.Abs(lift.Y - rail.Y) > 0.01) Fail($"Aufzug: nicht unten ({lift.Y - rail.Y:0.00})");
            await RideFor(0.6, false);
            Shot("aufzug_12_wieder_unten");
        }
        finally
        {
            if (pig >= 0) server.RemoveCreatureForTest(pig);
            bernd.Dispose();
        }

        // alle vier Richtungen um eine Säule
        var post = feet.Offset(-7, 0, -1);
        var four = new List<(BlockPos, ushort)>();
        for (int y = 0; y < 3; y++)
        {
            four.Add((post.Offset(0, y, 0), BlockIds.Stone));
            for (int f = 0; f < 4; f++)
            {
                var (dx, dz) = Facings.Dir(f);
                four.Add((post.Offset(-dx, y, -dz), (ushort)(BlockIds.ElevatorRail + f)));
            }
        }
        server.SetBlocks([.. four]);
        await Seconds(0.8);
        int had = s.Client.Lifts.Count;
        server.SetSlotForTest("Probe", 0, new ItemStack(MeadowItems.ElevatorPlatform, 4));
        s.Client.SelectSlot(0);
        await Still(s, Spot(post, 0, 3.05, 0), Spot(post, 0, 3, -4), 0.6);
        for (int f = 0; f < 4; f++)
        {
            var (dx, dz) = Facings.Dir(f);
            s.Client.UseBlock(post.Offset(-dx, 1, -dz));
            await Seconds(0.3);
        }
        if (s.Client.Lifts.Count != had + 4) Fail($"Aufzug: nur {s.Client.Lifts.Count - had} von 4 Plattformen um die Säule");
        s.Client.SelectSlot(8);
        await Still(s, Spot(post, 3.6, 2.2, 3.6), Spot(post, 0, 0.7, 0), 1);
        Shot("aufzug_13_vier_richtungen_a");
        await Still(s, Spot(post, -3.6, 2.2, -3.6), Spot(post, 0, 0.7, 0), 1);
        Shot("aufzug_13_vier_richtungen_b");
        server.ClearInventoryForTest("Probe");
    }

    private static void Aim(GameSession s, Vec3d to)
    {
        var eye = s.Player.Body.Position;
        double x = to.X - eye.X, y = to.Y - (eye.Y + 1.62), z = to.Z - eye.Z;
        s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
        s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
    }
}
