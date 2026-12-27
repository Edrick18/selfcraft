using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Explore;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;
using Selfcraft.Game.Player;

namespace Selfcraft.Game;

/// <summary>
/// Probelauf des Erkundens: Schritt „Erkunden“ (eine verschüttete Anlage mit Krügen und Versetzer, Schatzkarte und Gleitschirm) und Schritt „Fallgrube“
/// (in eine Grube laufen und wieder herausklettern).
/// </summary>
public partial class Probe
{
    partial void ExploreSteps(List<(string Step, Func<GameSession, Task> Run)> steps)
    {
        steps.Add(("Erkunden", ExploreLook));
        steps.Add(("Fallgrube", PitLook));
    }

    /// <summary>Die nächste Anlage mit Eingang oben und Versetzer.</summary>
    private static ExploreSite? NearestSite(TerrainGenerator generator, BlockPos home)
    {
        int cx = home.X / TerrainGenerator.SiteCell, cz = home.Z / TerrainGenerator.SiteCell;
        return Enumerable.Range(-2, 5).SelectMany(i => Enumerable.Range(-2, 5).Select(j => generator.SiteOfCell(cx + i, cz + j)))
            .OfType<ExploreSite>().Where(x => x.Entrance is not null && x.Device is not null)
            .OrderBy(x => (x.Mark.Center - home.Center).Length).FirstOrDefault();
    }

    /// <summary>Geradeaus in diese Richtung (waagerecht) gehen, mit oder ohne Sprungtaste.</summary>
    private static void Head(GameSession s, double dx, double dz, bool jump = false)
    {
        s.Player.Body.Yaw = System.Math.Atan2(-dx, -dz);
        s.Player.ProbeInput = new MoveInput(1, 0, jump, false, false);
    }

    private static void Halt(GameSession s) => s.Player.ProbeInput = new MoveInput(0, 0, false, false, false);

    private async Task PitLook(GameSession s)
    {
        var server = s.Server!;
        var home = await Paddock(s, 6, 4, 12);
        int id = ContentPacks.ProbesFrom + (int)ContentId.Explore * ContentPacks.ProbesPerPack;
        if (NearestSite(server.Generator, home) is not { } site) { Fail("keine Anlage mit Eingang in der Nähe"); return; }

        // eine Grube im Gang, sonst die der Kammer: die morschen Platten in Fußbodenhöhe
        var vault = site.Rooms.First(r => r.Kind == SiteRoomKind.Vault);
        int floor = site.Floor;
        var slabs = new List<BlockPos>();
        for (int x = site.X0; x < site.X0 + site.SizeX; x++)
        for (int z = site.Z0; z < site.Z0 + site.SizeZ; z++)
            if (site.At(x, floor - 1, z) == ExploreIds.BrittleFloor) slabs.Add(new BlockPos(x, floor - 1, z));
        bool InVault(BlockPos p) => p.X >= vault.X0 && p.X <= vault.X1 && p.Z >= vault.Z0 && p.Z <= vault.Z1;
        var pit = slabs.Any(p => !InVault(p)) ? slabs.Where(p => !InVault(p)).ToList() : slabs;
        var ladder = pit.SelectMany(p => new[] { p.Offset(1, 0, 0), p.Offset(-1, 0, 0), p.Offset(0, 0, 1), p.Offset(0, 0, -1) })
            .First(p => Ladders.Is(site.At(p.X, p.Y, p.Z)));
        var (wx, wz) = Facings.Dir(Ladders.Facing(site.At(ladder.X, ladder.Y, ladder.Z)));
        // die Mitte der Grube liegt neben der Leiter, der Wand gegenüber; gelaufen wird quer zur Wand der Leiter
        int px = ladder.X - wx, pz = ladder.Z - wz, ax = wz != 0 ? 1 : 0, az = wz != 0 ? 0 : 1;

        async Task Go(double x, double y, double z, BlockPos see)
        {
            s.Client.SendChat(FormattableString.Invariant($"/tp {x} {y} {z}"));
            await Until(() => (s.Player.Body.Position - new Vec3d(x, y, z)).Length < 1.5 && s.Client.World.HasChunk(see.Chunk), 90, "hingekommen");
        }
        var start = new Vec3d(px - 3 * ax + 0.5, floor, pz - 3 * az + 0.5);
        await Go(start.X, start.Y, start.Z, new BlockPos(px, floor - 1, pz));
        Halt(s);
        var torches = new[] { -3, -2, 2, 3 }.Select(k => new BlockPos(px + k * ax - wx, floor, pz + k * az - wz))
            .Where(p => s.Client.World.GetBlock(p) == BlockIds.Air && BlockRegistry.IsSolid(s.Client.World.GetBlock(p.Offset(0, -1, 0))))
            .Select(p => (p, BlockIds.Torch)).ToArray();
        server.SetBlocks(torches);
        await Seconds(2);
        LookAt(s, new Vec3d(px + 0.5, floor - 0.2, pz + 0.5));
        await Seconds(1);
        Shot($"{id}_grube_davor");

        server.SetHealthForTest("Probe", 15);
        await Seconds(1);
        Head(s, ax, az);
        await Until(() => s.Player.Body.Position.Y < floor - 4.5, 10, "eingebrochen");
        Halt(s);
        await Seconds(0.3);
        float after = server.HealthForTest("Probe");
        LookAt(s, new Vec3d(ladder.X + 0.5 + 0.4 * wx, floor - 1.5, ladder.Z + 0.5 + 0.4 * wz));
        await Seconds(0.3);
        Shot($"{id + 1}_grube_unten");

        // zur Leiter, daran hinauf, oben ohne Sprung weiter: im Gang über den Steg, in der Kammer hinter der Leiter
        var foot = new Vec3d(ladder.X + 0.5, floor - 5, ladder.Z + 0.5);
        double Off() => System.Math.Sqrt(System.Math.Pow(s.Player.Body.Position.X - foot.X, 2) + System.Math.Pow(s.Player.Body.Position.Z - foot.Z, 2));
        double deadline = 6;
        while (Off() > 0.2 && (deadline -= 0.05) > 0)
        {
            Head(s, foot.X - s.Player.Body.Position.X, foot.Z - s.Player.Body.Position.Z);
            await Seconds(0.05);
        }
        Head(s, wx, wz);
        await Until(() => s.Player.Body.Position.Y >= floor, 10, "die Leiter hinauf");
        var (ex, ez) = InVault(pit[0]) ? (wx, wz) : (ax, az);
        double Along() => s.Player.Body.Position.X * ex + s.Player.Body.Position.Z * ez;
        double goal = Along() + 2.3;
        Head(s, ex, ez);
        await Until(() => Along() > goal, 5, "aus der Grube heraus");
        Halt(s);
        await Seconds(1);
        if (s.Player.Body.Position.Y < floor - 0.1) Fail($"nicht wieder oben: {s.Player.Body.Position.Y - floor:0.00}");
        float health = server.HealthForTest("Probe");
        if (health < 6) Fail($"die Grube nimmt zu viel: 15 auf {after:0.0}, dann {health:0.0}");
        Note($"Fallgrube: Leben 15, unten {after:0.0}, wieder oben {health:0.0}");
        LookAt(s, new Vec3d(px + 0.5, floor - 2, pz + 0.5));
        await Seconds(1);
        Shot($"{id + 2}_grube_danach");
        s.Player.ProbeInput = null;
    }

    private async Task ExploreLook(GameSession s)
    {
        var server = s.Server!;
        var generator = server.Generator;
        var home = await Paddock(s, 6, 4, 12);
        int id = ContentPacks.ProbesFrom + (int)ContentId.Explore * ContentPacks.ProbesPerPack;

        // die nächste Anlage mit Eingang oben, deren Versetzer ein Gegenstück hat
        if (NearestSite(generator, home) is not { } site) { Fail("keine Anlage mit Eingang in der Nähe"); return; }
        var way = site.Entrance!.Value;
        var device = site.Device!.Value;
        var partner = generator.PartnerOf(device)!.Value;

        async Task Go(double x, double y, double z, BlockPos see)
        {
            s.Client.SendChat(FormattableString.Invariant($"/tp {x} {y} {z}"));
            await Until(() => (s.Player.Body.Position - new Vec3d(x, y, z)).Length < 1.5 && s.Client.World.HasChunk(see.Chunk), 90, "hingekommen");
        }
        // Fackeln in die Ecken eines Raums, sonst sieht man nichts
        async Task Lit(SiteRoom room)
        {
            var torches = new[] { (room.X0, room.Z0), (room.X1, room.Z0), (room.X0, room.Z1), (room.X1, room.Z1) }
                .Select(c => new BlockPos(c.Item1, site.Floor, c.Item2))
                .Where(p => s.Client.World.GetBlock(p) == BlockIds.Air && BlockRegistry.IsSolid(s.Client.World.GetBlock(p.Offset(0, -1, 0))))
                .Select(p => (p, BlockIds.Torch)).ToArray();
            server.SetBlocks(torches);
            await Seconds(1.5);
        }

        await Go(way.X + 6.5, way.Y + 3, way.Z + 6.5, way);
        await Seconds(4);
        await Go(way.X + 4.5, way.Y + 1.2, way.Z + 5.5, way);
        LookAt(s, new Vec3d(way.X + 0.5, way.Y + 0.6, way.Z + 0.5));
        await Seconds(4);
        Shot($"{id}_eingang");

        // das Lager mit den Krügen
        var store = site.Rooms.First(r => r.Kind == SiteRoomKind.Storage);
        int mx = (store.X0 + store.X1) / 2, mz = (store.Z0 + store.Z1) / 2;
        var jars = new List<BlockPos>();
        for (int x = store.X0; x <= store.X1; x++)
        for (int z = store.Z0; z <= store.Z1; z++)
            if (ExploreIds.IsJar(site.At(x, site.Floor, z))) jars.Add(new BlockPos(x, site.Floor, z));
        await Go(mx + 0.5, site.Floor, mz + 0.5, new BlockPos(mx, site.Floor, mz));
        await Lit(store);
        if (jars.Count == 0) Fail("kein Krug im Lager");
        else
        {
            var jar = jars[0];
            LookAt(s, new Vec3d(jar.X + 0.5, jar.Y + 0.3, jar.Z + 0.5));
            await Seconds(2);
            Shot($"{id + 1}_lager");
            s.Client.RequestBreak(jar);
            await Until(() => s.Client.World.GetBlock(jar) == BlockIds.Air, 5, "der Krug zerbricht");
            await Seconds(0.6);
            LookAt(s, new Vec3d(jar.X + 0.5, jar.Y + 0.1, jar.Z + 0.5));
            await Seconds(0.4);
            Shot($"{id + 2}_scherben");
        }

        // der Versetzer: erst zerstört, dann instand gesetzt und geladen
        var machines = site.Rooms.First(r => r.Kind == SiteRoomKind.Machines);
        await Go(device.X - 2.5, device.Y + 0.1, device.Z - 2.5, device);
        await Lit(machines);
        LookAt(s, new Vec3d(device.X + 0.5, device.Y + 0.2, device.Z + 0.5));
        await Seconds(2);
        Shot($"{id + 3}_versetzer_kaputt");
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.BronzePlate, 2));
        server.SetSlotForTest("Probe", 1, new ItemStack(ItemIds.Coil, 2));
        server.SetSlotForTest("Probe", 2, new ItemStack(ExploreIds.ResonanceCore, 1));
        await Go(device.X - 1.0, device.Y + 0.1, device.Z + 0.5, device);
        foreach (var (slot, state) in new[] { (0, VersetzerState.Plates), (1, VersetzerState.Coils), (2, VersetzerState.Idle) })
        {
            s.Client.SelectSlot(slot);
            await Until(() => !s.Client.Inventory[slot].IsEmpty, 5, "Teil in der Hand");
            s.Client.UseBlock(device);
            await Until(() => s.Client.World.GetBlock(device) == ExploreIds.Versetzer(state), 5, "Versetzer " + state);
        }
        var battery = device.Offset(1, 0, 0);
        server.SetBlocks((battery, BlockIds.Battery));
        server.SetBatteryForTest(battery, 1.0);
        server.SetVersetzerChargeForTest(device, 0.99);
        await Until(() => s.Client.World.GetBlock(device) == ExploreIds.Versetzer(VersetzerState.Ready), 20, "der Versetzer lädt am Netz");
        await Go(device.X - 2.5, device.Y + 0.1, device.Z - 1.5, device);
        LookAt(s, new Vec3d(device.X + 0.5, device.Y + 0.2, device.Z + 0.5));
        await Seconds(2);
        Shot($"{id + 4}_versetzer_geladen");
        // zu Fuß darauf, wie ein Spieler
        await Go(device.X - 1.0, device.Y + 0.1, device.Z + 0.5, device);
        await Seconds(0.5);
        Head(s, 1, 0);
        await Until(() => s.Player.Body.Position.X > device.X + 0.45, 5, "auf den Versetzer gelaufen");
        Halt(s);
        if (s.Player.Body.Position.ToBlockPos() != device) Fail($"steht nicht auf dem Versetzer: {s.Player.Body.Position}");
        var there = new Vec3d(partner.X + 0.5, partner.Y + 0.25, partner.Z + 0.5);
        await Until(() => (s.Player.Body.Position - there).Length < 1.5, 60, "am Gegenstück");
        s.Player.ProbeInput = null;
        await Until(() => s.Client.World.HasChunk(partner.Chunk) && s.Client.World.GetBlock(partner) == ExploreIds.Versetzer(VersetzerState.Ready), 60, "Gegenstück bereit");
        server.SetBlocks((partner.Offset(-2, 0, -2), BlockIds.Torch), (partner.Offset(2, 0, -2), BlockIds.Torch), (partner.Offset(2, 0, 2), BlockIds.Torch));
        await Go(partner.X - 1.7, partner.Y + 0.1, partner.Z - 1.7, partner);
        LookAt(s, new Vec3d(partner.X + 0.5, partner.Y + 0.2, partner.Z + 0.5));
        await Seconds(3);
        Shot($"{id + 5}_gegenstueck");

        // die Schatzkarte
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(ExploreIds.TreasureMap, 1));
        s.Client.SelectSlot(0);
        await Until(() => s.Client.Inventory[0].Id == ExploreIds.TreasureMap, 5, "die Karte in der Hand");
        s.Client.SendContent(new ReadMapMsg());
        await Until(() => s.Client.Inventory[0].IsEmpty, 5, "die Karte ist gelesen");

        // der Gleitschirm: hoch über der Koppel öffnen
        await Go(home.X + 0.5, home.Y, home.Z + 0.5, home);
        server.SetArmorForTest("Probe", Garments.ShoulderSlot, ExploreIds.Glider);
        await Until(() => s.Client.Armor[Garments.ShoulderSlot].Id == ExploreIds.Glider, 5, "Schirm angelegt");
        await Seconds(1);
        if (s.Player.View == CameraView.First) s.Player.CycleView();
        s.Player.Body.Pitch = -0.25;
        await Seconds(1.5);
        Shot($"{id + 6}_ruecken");
        s.Player.CycleView();
        s.Player.CycleView();
        s.Client.SendChat(FormattableString.Invariant($"/tp {home.X + 0.5} {home.Y + 55} {home.Z + 0.5}"));
        await Until(() => s.Player.Body.Position.Y > home.Y + 40, 10, "hoch oben");
        s.Player.Body.Yaw = 0.4;
        s.Player.Body.Pitch = 0.05;
        await Seconds(0.35);
        s.Player.ProbeInput = new MoveInput(0, 0, true, false, false);
        await Until(() => s.Player.Body.Gliding, 3, "der Schirm öffnet sich");
        s.Player.ProbeInput = new MoveInput(0, 0, false, false, false);
        double start = s.Player.Body.Position.Y;
        float health = server.HealthForTest("Probe");
        s.Player.Body.Pitch = 0.3;
        await Seconds(1.2);
        Shot($"{id + 7}_gleiten");
        s.Player.Body.Pitch = -0.1;
        s.Player.CycleView();
        await Seconds(1);
        Shot($"{id + 8}_gleiten_aussen");
        s.Player.CycleView();
        s.Player.CycleView();
        if (s.Wings?.Count != 1) Fail("kein Schirm zu sehen");
        double fallen = start - s.Player.Body.Position.Y;
        if (fallen > 25) Fail($"der Schirm sinkt zu schnell: {fallen:0} Blöcke");
        await Until(() => !s.Player.Body.Gliding, 60, "gelandet");
        await Seconds(1);
        if (server.HealthForTest("Probe") < health - 0.5f) Fail($"Schaden trotz Schirm: {health} auf {server.HealthForTest("Probe")}");

        // im Sturzflug in den Boden: das tut auch mit offenem Schirm weh
        Halt(s);
        server.SetHealthForTest("Probe", 15);
        s.Client.SendChat(FormattableString.Invariant($"/tp {home.X + 0.5} {home.Y + 14} {home.Z + 0.5}"));
        await Until(() => s.Player.Body.Position.Y > home.Y + 10, 10, "oben für den Sturzflug");
        s.Player.Body.Pitch = -1.3;
        await Seconds(0.35);
        s.Player.ProbeInput = new MoveInput(0, 0, true, false, false);
        await Until(() => s.Player.Body.Gliding, 3, "der Schirm öffnet sich noch einmal");
        Halt(s);
        await Until(() => !s.Player.Body.Gliding, 30, "eingeschlagen");
        await Seconds(1);
        float hurt = server.HealthForTest("Probe");
        Note($"Sturzflug aus 14 Blöcken: Leben 15 auf {hurt:0.0}");
        if (hurt > 13) Fail($"Sturzflug ohne Schaden: {hurt:0.0}");
        s.Player.ProbeInput = null;

        // die neuen Sachen im Inventar
        server.ClearInventoryForTest("Probe");
        ushort[] things = [ExploreIds.GliderPlan, ExploreIds.Glider, ExploreIds.TreasureMap, ExploreIds.ResonanceCore, ExploreIds.Jar(JarKind.Treasure),
            ExploreIds.Versetzer(VersetzerState.Broken)];
        for (int i = 0; i < things.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(things[i], 1));
        s.SetInventoryOpen(true);
        await Seconds(1.5);
        Shot($"{id + 9}_sachen");
        s.SetInventoryOpen(false);
    }
}
