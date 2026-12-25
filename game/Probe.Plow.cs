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

/// <summary>
/// Hakenpflug und Karren hinter dem Tier: Pflug in der Hand und am Boden, an eine Kuh gehängt, zwei Bahnen gezogen (vorher, mittendrin, nachher), am
/// Ende gewendet, abgenommen; eine Ziege zieht eine schmale Bahn, ein Mitspieler geht hinter dem Pflug, und eine Kuh zieht den Karren.
/// </summary>
public partial class Probe
{
    private async Task Plow(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 10");
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 80);

        // Vorn ist Norden (−Z): eine Weide mit hohem Gras und Blumen, ein Zaun am Rand, dahinter der Rest der Welt
        const int Wide = 13, Near = 9, Far = -26;
        var rng = new Random(7);
        var meadow = new Dictionary<BlockPos, ushort>();
        for (int x = -Wide; x <= Wide; x++)
        for (int z = Far; z <= Near; z++)
        {
            meadow[feet.Offset(x, -2, z)] = Soil.Dirt(Soil.DefaultTier);
            meadow[feet.Offset(x, -1, z)] = Soil.Grass(2);
            for (int y = 0; y <= 9; y++) meadow[feet.Offset(x, y, z)] = BlockIds.Air;
            double r = rng.NextDouble();
            if (z < 0 && r < 0.24) meadow[feet.Offset(x, 0, z)] = r < 0.19 ? BlockIds.TallGrass : (ushort)(BlockIds.Flower0 + rng.Next(BlockIds.FlowerKinds));
            if (Math.Abs(x) == Wide || z is Far or Near) meadow[feet.Offset(x, 0, z)] = BlockIds.WattleFence;
        }
        server.SetBlocks([.. meadow.Select(b => (b.Key, b.Value))]);
        await Until(() => s.Client.World.GetBlock(feet.Offset(Wide, 0, Far)) == BlockIds.WattleFence, 10, "die Weide liegt");

        void Turn(Vec3d to)
        {
            var from = s.Player.WorldPosition;
            double x = to.X - from.X, y = to.Y - (from.Y + 1.62), z = to.Z - from.Z;
            s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
            s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
        }
        async Task Click(double seconds = 0.08)
        {
            RightMouse(true);
            await Seconds(seconds);
            RightMouse(false);
            await Seconds(0.25);
        }
        Vec3d Beast(int id) => s.Client.Entities[id].Position;
        // Von allen Seiten, wo das Geschirr anliegen muss
        async Task Fitting(int id, string name)
        {
            await Film(name + "a", () => (Beast(id) + new Vec3d(2.1, 1.1, -1.9), Beast(id) + new Vec3d(0, 0.65, -0.3)), 0.2);
            await Film(name + "b", () => (Beast(id) + new Vec3d(-1.2, 2.6, -1), Beast(id) + new Vec3d(0, 0.7, -0.2)), 0.2);
        }
        bool Acre(int x, int z) => Soil.IsFarmland(s.Client.World.GetBlock(feet.Offset(x, -1, z)));
        int Acres() => Enumerable.Range(-Wide, 2 * Wide).Sum(x => Enumerable.Range(Far, Near - Far).Count(z => Acre(x, z)));
        // Ein Bild aus der Welt, die Kamera geht mit
        async Task Film(string name, Func<(Vec3d From, Vec3d To)> view, double seconds = 0.35)
        {
            var camera = new Camera3D { Fov = 48, Near = 0.05f, Far = 600 };
            var own = s.Player.GetChildren().OfType<Camera3D>().First();
            own.Visible = false; // samt den eigenen Armen
            s.AddChild(camera);
            camera.Current = true;
            for (double t = 0; t < seconds; t += GetProcessDeltaTime())
            {
                var (from, to) = view();
                camera.LookAtFromPosition(s.Renderer.ToLocal(from), s.Renderer.ToLocal(to), Vector3.Up);
                await Frame();
            }
            Shot(name);
            own.Visible = own.Current = true;
            camera.QueueFree();
            await Frame();
        }

        // ---------------- In der Hand, am Boden ----------------
        s.Player.Teleport(Spot(feet, 0, 0, 2));
        await HandTo(s, 0, new ItemStack(ItemIds.Plow, 1));
        s.Client.SelectSlot(0);
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = -0.15;
        await Seconds(0.8);
        Shot("pflug_01_in_der_hand");
        server.DropItemForTest(Spot(feet, 0.4, 0.2, 0.2), new ItemStack(ItemIds.Plow, 1));
        Turn(Spot(feet, 0.4, 0.2, 0.2));
        await Seconds(0.5);
        Shot("pflug_02_am_boden");
        foreach (int id in s.Client.Entities.Values.Where(e => e.Kind == EntityKind.Item).Select(e => e.Id).ToList()) server.RemoveCreatureForTest(id);

        // ---------------- Anhängen ----------------
        int cow = server.SpawnAnimalForTest(EntityKind.Cattle, Livestock.Female, Spot(feet, 0.5, 0, -1), 3);
        server.HarnessForTest(cow);
        await Until(() => s.Client.Entities.GetValueOrDefault(cow)?.Harness is { On: true }, 4, "die Kuh trägt ihr Halfter");
        async Task Aim(int id)
        {
            for (int i = 0; i < 40 && s.Player.TargetCreature != id; i++)
            {
                var at = Beast(id);
                s.Player.Teleport(at + new Vec3d(0, 0, 2.6));
                Turn(at + new Vec3d(0, 0.7, 0));
                await Seconds(0.1);
            }
            if (s.Player.TargetCreature != id) Fail("Das Tier ist nicht im Blick");
        }
        await HandTo(s, 0, new ItemStack(ItemIds.Plow, 1));
        await Aim(cow);
        await Click(1.4); // die Taste bleibt liegen: Der Pflug darf nicht gleich wieder abgehen
        await Until(() => s.Client.Entities[cow].Harness is { Work: DraftWork.Plow } h && h.LedBy == s.Client.PlayerId && s.Client.Inventory[0].IsEmpty, 3, "der Pflug hängt an der Kuh");
        await Film("pflug_03_angehaengt", () => (Beast(cow) + new Vec3d(3.6, 1.8, 2.2), Beast(cow) + new Vec3d(0, 0.6, 1)), 0.8);

        // ---------------- Eine Bahn ----------------
        server.MoveAnimalForTest(cow, Spot(feet, 0.5, 0, -3));
        s.Player.Teleport(Spot(feet, 0.4, 0, 0.6));
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = -0.35;
        await Seconds(0.6);
        await Film("pflug_04_vorher", () => (Spot(feet, 9, 6, 1), Spot(feet, 0, 0, -9)), 0.5);
        int before = Acres();
        try
        {
            s.Player.ProbeInput = new MoveInput(1, 0, false, false, false);
            double began = Time.GetTicksMsec();
            await Until(() => s.Entities.PlowSeen(cow) is { InSoil: true }, 4, "die Schar im Boden"); // die Kuh stand irgendwie und dreht sich erst nach vorn
            Note($"Schar im Boden nach {(Time.GetTicksMsec() - began) / 1000:0.0} s");
            await Seconds(0.8);
            var share = s.Entities.PlowSeen(cow)?.At ?? default;
            Note($"Pflüger {s.Player.WorldPosition.X - feet.X:0.00}, Kuh {Beast(cow).X - feet.X:0.00}, Schar {share.X - feet.X:0.00}; Kuh {s.Player.WorldPosition.Z - Beast(cow).Z:0.00} und Schar {s.Player.WorldPosition.Z - share.Z:0.00} voraus, Hände {s.Player.Gripping:0.0}");
            if (s.Player.Gripping < 1) Fail("Die Hände liegen nicht am Pflug");
            Shot("pflug_05_blick_des_pfluegers");
            s.Player.Body.Pitch = -0.75;
            await Seconds(0.1);
            Shot("pflug_05b_blick_auf_die_schar");
            s.Player.Body.Pitch = -0.35;
            if (s.Entities.PlowSeen(cow) is not { InSoil: true }) Fail("Die Schar geht nicht im Boden");
            await Film("pflug_06_mittendrin_seite", () => (Beast(cow) + new Vec3d(5.2, 1.9, 2.4), Beast(cow) + new Vec3d(0, 0.5, 1.1)));
            await Film("pflug_07_mittendrin_vorn", () => (Beast(cow) + new Vec3d(-2.8, 1.7, -4), Beast(cow) + new Vec3d(0, 0.6, 1)));
            int raised = 0;
            await Until(() =>
            {
                if (s.Entities.PlowSeen(cow) is not { InSoil: true }) raised++;
                return s.Player.WorldPosition.Z < feet.Z - 14.5;
            }, 10, "am Ende der Weide");
            if (raised > 0) Fail($"Die Schar hob sich unterwegs in {raised} Bildern");
            s.Player.ProbeInput = default(MoveInput);
            await Seconds(0.4);
            Note($"Erste Bahn: {Acres() - before} Felder, Abnutzung {server.PlowForTest(cow)?.Plow.Data}");
            await Film("pflug_08_nach_der_ersten_bahn", () => (Spot(feet, 9, 6, 1), Spot(feet, 0, 0, -9)), 0.5);

            // Wenden: Die Kuh geht im Bogen herum, daneben kommt die nächste Bahn
            s.Player.Body.Yaw = Math.PI;
            s.Player.ProbeInput = new MoveInput(1, 0, false, false, false);
            await Film("pflug_09_wenden", () => (Beast(cow) + new Vec3d(4, 5, 5), Beast(cow) + new Vec3d(0, 0, 0)), 0.6);
            await Until(() => Beast(cow).Z > s.Player.WorldPosition.Z + 1.5, 6, "die Kuh ist wieder vorn");
            await Seconds(1);
            await Fitting(cow, "pflug_09b_geschirr_kuh_");
            await Film("pflug_10_zweite_bahn_nah", () =>
            {
                var at = s.Entities.PlowSeen(cow)!.Value.At;
                return (at + new Vec3d(1.9, 1.1, -1.6), at + new Vec3d(0, 0.3, 0.1));
            });
            await Until(() => s.Player.WorldPosition.Z > feet.Z + 1, 12, "zurück am Anfang");
            s.Player.ProbeInput = default(MoveInput);
        }
        finally { s.Player.ProbeInput = null; }
        await Seconds(0.4);
        var columns = Enumerable.Range(-Wide, 2 * Wide).Where(x => Enumerable.Range(-12, 8).All(z => Acre(x, z))).ToList();
        Note($"Zweite Bahn: {Acres() - before} Felder zusammen, volle Reihen {string.Join(", ", columns)}, Abnutzung {server.PlowForTest(cow)?.Plow.Data}");
        if (columns.Count != 4 || columns[^1] - columns[0] != 3) Fail("Es sind nicht vier volle Reihen nebeneinander");
        await Film("pflug_11_nachher", () => (Spot(feet, 9, 6, 1), Spot(feet, 0, 0, -9)), 0.5);

        // ---------------- Abnehmen, vom Griff aus ----------------
        Turn(s.Entities.PlowSeen(cow)!.Value.At + new Vec3d(0, 0.5, 0));
        await Seconds(0.3);
        Shot("pflug_11b_vor_dem_abnehmen");
        await Click();
        await Until(() => s.Client.Entities[cow].Harness is { Work: DraftWork.None } && s.Client.Inventory[0].Id == ItemIds.Plow, 3, "der Pflug ist wieder in der Hand");
        Note($"Pflug zurück, Abnutzung {s.Client.Inventory[0].Data} von {Draft.PlowUses}");
        server.ClearInventoryForTest("Probe");

        // ---------------- Karren hinter der Kuh ----------------
        server.MoveAnimalForTest(cow, Spot(feet, -5, 0, 3));
        s.Player.Teleport(Spot(feet, -5, 0, 0.8));
        await Seconds(0.8);
        await HandTo(s, 0, new ItemStack(ItemIds.Cart, 1));
        s.Client.SelectSlot(0);
        await Seconds(0.6);
        Shot("pflug_11c_karren_in_der_hand");
        s.Client.UseBlock(feet.Offset(-5, -1, 5));
        await Until(() => s.Client.Entities.Values.Any(e => e.Kind == EntityKind.Cart), 4, "der Karren steht");
        int cart = s.Client.Entities.Values.First(e => e.Kind == EntityKind.Cart).Id;
        server.ClearInventoryForTest("Probe");
        s.Client.UseEntity(cart, shift: true);
        await Until(() => s.Client.Entities[cart].BehindAnimal == cow, 3, "die Kuh steht vor dem Karren");
        s.Player.Body.Yaw = 0;
        // Mitgeschrieben wird der wirkliche Weg samt Bögen und wie weit sich der Karren dabei dreht (links herum größer als 0)
        double way = 0, turned = 0;
        (Vec3d At, double Yaw)? stood = null;
        (double Left, double Right) wheels = default;
        void Follow()
        {
            if (!s.Client.Entities.TryGetValue(cart, out var e)) return;
            if (stood is { } was) (way, turned) = (way + (e.Position - was.At).Length, turned + Draft.WrapAngle(e.Yaw - was.Yaw));
            stood = (e.Position, e.Yaw);
        }
        void Count() => (way, turned, stood, wheels) = (0, 0, null, s.Entities.WheelsOf(cart) ?? default);
        // Im Mittel rollen beide Räder den Weg ab, ihr Unterschied ist die Spur mal der Drehung
        void Rolled(string what)
        {
            var now = s.Entities.WheelsOf(cart) ?? default;
            double left = (now.Left - wheels.Left) * Core.Meshing.Models.CartWheelRadius, right = (now.Right - wheels.Right) * Core.Meshing.Models.CartWheelRadius;
            double mean = (left + right) / 2, apart = right - left, bend = 2 * Draft.CartTrack * turned;
            Note($"{what}: Weg {way:0.00}, Räder links {left:0.00} und rechts {right:0.00}, im Mittel {mean:0.00}; gedreht um {turned * 180 / Math.PI:0}°, Unterschied {apart:0.00} statt {bend:0.00}");
            if (way < 2 || Math.Abs(mean - way) > 0.12 + way * 0.02) Fail("Die Räder rollen nicht, was der Karren fährt");
            if (Math.Abs(apart - bend) > 0.08) Fail("In der Kurve rollen die Räder nicht im Verhältnis zur Drehung");
        }
        await Seconds(0.4);
        Count();
        GetTree().ProcessFrame += Follow;
        try
        {
            s.Player.ProbeInput = new MoveInput(1, 0, false, false, false);
            await Seconds(1.6);
            if (!s.Entities.CartHitched(cow)) Fail("Zwischen Kuh und Karren sind keine Seile zu sehen");
            await Film("pflug_12_karren_seite", () => (Beast(cow) + new Vec3d(-5.4, 2, 1), Beast(cow) + new Vec3d(0, 0.5, 1.2)));
            await Film("pflug_13_karren_hinten", () => (Beast(cow) + new Vec3d(2.6, 2.4, 5), Beast(cow) + new Vec3d(0, 0.4, 0.6)));
            s.Player.ProbeInput = default(MoveInput);
        }
        finally { s.Player.ProbeInput = null; }
        await Seconds(1.2);
        double gap = Math.Sqrt(Math.Pow(Beast(cow).X - Beast(cart).X, 2) + Math.Pow(Beast(cow).Z - Beast(cart).Z, 2));
        Note($"Karren {gap:0.00} Blöcke hinter der Kuh");
        if (gap > 3) Fail("Der Karren bleibt zurück");
        Rolled("Karren hinter der Kuh");

        // Von Hand gezogen, im hohen Gras: Es steht rundum, nicht durch den Boden des Kastens
        s.Player.Teleport(Beast(cart) + new Vec3d(-1.4, 0, 0));
        await Seconds(0.3);
        s.Client.UseEntity(cart, shift: true);
        await Until(() => s.Client.Entities[cart].BehindAnimal == 0, 3, "der Karren ist abgespannt");
        server.RemoveCreatureForTest(cow);
        await Seconds(0.5);
        var stand = Beast(cart).ToBlockPos();
        server.SetBlocks([.. Enumerable.Range(-1, 3).SelectMany(x => Enumerable.Range(-1, 3).Select(z => (stand.Offset(x, 0, z), BlockIds.TallGrass)))]);
        await Seconds(0.8);
        await Film("pflug_13c_karren_im_gras", () => (Beast(cart) + new Vec3d(1.5, 2.1, 1.7), Beast(cart) + new Vec3d(0, 0.45, 0)));
        s.Client.UseEntity(cart, shift: true);
        await Seconds(0.3);
        s.Player.Body.Yaw = 0;
        Count();
        try
        {
            s.Player.ProbeInput = new MoveInput(1, 0, false, false, false);
            await Seconds(1.4);
            await Film("pflug_13d_karren_von_hand", () => (Beast(cart) + new Vec3d(2.1, 0.8, -1.7), Beast(cart) + new Vec3d(0, 0.35, -0.1)));
            for (double yaw = 0; yaw < Math.PI / 2; yaw += GetProcessDeltaTime() * 1.2)
            {
                s.Player.Body.Yaw = yaw; // nach links herum
                await Frame();
            }
            await Seconds(0.6);
        }
        finally { s.Player.ProbeInput = null; }
        await Seconds(0.6);
        Rolled("Karren von Hand, mit einer Linkskurve");
        GetTree().ProcessFrame -= Follow;
        await Film("pflug_13e_karren_rad", () => (Beast(cart) + new Vec3d(-0.2, 0.6, 1.9), Beast(cart) + new Vec3d(0, 0.35, 0)));
        server.RemoveCreatureForTest(cart);

        // ---------------- Mitspieler pflügt mit der Ziege ----------------
        var bernd = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10));
        var at0 = Spot(feet, 7, 0, 0);
        double z0 = at0.Z;
        bool walking = false;
        int goat = 0;
        ulong seen = Time.GetTicksUsec();
        void Mate()
        {
            bernd.Poll(_ => { });
            ulong now = Time.GetTicksUsec();
            double dt = Math.Min(0.1, (now - seen) / 1e6);
            seen = now;
            if (!walking || !bernd.Entities.TryGetValue(goat, out var e)) return;
            z0 -= Draft.PlowmanSpeed(e.Kind, (byte)e.ItemId, e.Position - (at0 with { Z = z0 }), 0) * dt;
            bernd.SendMove(at0 with { Z = z0 }, 0, -0.35f);
        }
        GetTree().ProcessFrame += Mate;
        try
        {
            await Until(() => s.Others.Count == 1, 6, "Bernd ist da");
            for (int k = 1; k <= 10; k++)
            {
                bernd.SendMove(bernd.StartPosition + (at0 - bernd.StartPosition) * (k / 10.0), 0, -0.35f);
                await Seconds(0.05);
            }
            goat = server.SpawnAnimalForTest(EntityKind.Goat, Livestock.Male, at0 + new Vec3d(0, 0, -2.6), 3);
            server.HarnessForTest(goat);
            server.SetSlotForTest("Bernd", 0, new ItemStack(ItemIds.Plow, 1));
            await Until(() => bernd.Entities.ContainsKey(goat) && bernd.Inventory[0].Id == ItemIds.Plow, 4, "Bernd hat Ziege und Pflug");
            bernd.SelectSlot(0);
            await Seconds(0.4);
            await Film("pflug_13b_mitspieler_traegt_den_pflug", () => (at0 + new Vec3d(1.6, 1.7, -2.4), at0 + new Vec3d(0, 1, 0)));
            bernd.UseEntity(goat);
            await Until(() => s.Client.Entities[goat].Harness is { Work: DraftWork.Plow }, 3, "der Pflug hängt an der Ziege");
            walking = true;
            s.Player.Teleport(Spot(feet, 0, 0, 5));
            await Seconds(1.8);
            // je nachdem, wie die Ziege anzieht, holt er den Griff erst nach gut zwei Sekunden ein
            await Until(() => s.Others.Plowing(bernd.PlayerId), 3, "Bernd hat die Hände am Pflug");
            await Film("pflug_14_mitspieler_mit_ziege", () => (Beast(goat) + new Vec3d(-4.2, 1.8, 0.2), Beast(goat) + new Vec3d(0, 0.6, 1.4)));
            await Film("pflug_15_mitspieler_von_hinten", () => (Beast(goat) + new Vec3d(1.6, 2.3, 6.4), Beast(goat) + new Vec3d(0, 0.5, 0.5)));
            await Fitting(goat, "pflug_15b_geschirr_ziege_");
            walking = false;
            await Seconds(0.4);
            const int row = 7;
            int done = Enumerable.Range(Far, -Far).Count(z => Acre(row, z));
            if (done < 4 || Enumerable.Range(Far, -Far).Any(z => Acre(row - 1, z) || Acre(row + 1, z))) Fail($"Die Ziege zieht nicht genau eine Reihe ({done} Felder)");
            Note($"Ziege: {done} Felder in einer Reihe");
            // Die übrigen Zugtiere nur für den Sitz des Geschirrs
            foreach (var (kind, name) in new[] { (EntityKind.Cattle, "stier"), (EntityKind.Sheep, "widder"), (EntityKind.Pig, "keiler") })
            {
                server.RemoveCreaturesNearForTest(at0 with { Z = z0 }, 14);
                int id = server.SpawnAnimalForTest(kind, Livestock.Male, at0 with { Z = z0 + 1.5 }, 3);
                server.HarnessForTest(id);
                server.SetSlotForTest("Bernd", 0, new ItemStack(ItemIds.Plow, 1));
                await Until(() => bernd.Entities.ContainsKey(id) && s.Client.Entities.ContainsKey(id) && bernd.Inventory[0].Id == ItemIds.Plow, 4, name + " steht da");
                bernd.UseEntity(id);
                await Until(() => s.Client.Entities[id].Harness is { Work: DraftWork.Plow }, 3, "der Pflug hängt am " + name);
                await Seconds(0.5);
                await Film($"pflug_16_{name}", () => (Beast(id) + new Vec3d(3.1, 1.6, -2.2), Beast(id) + new Vec3d(0, 0.6, 0.3)), 0.2);
            }
        }
        finally
        {
            GetTree().ProcessFrame -= Mate;
            bernd.Dispose();
        }
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 80);
    }
}
