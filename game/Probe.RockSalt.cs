using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Steinsalz in der erzeugten Welt: ein verschüttetes Lager, im Schnitt aufgegraben, ein offenes in Savanne oder Wüste, dazu Abbauen und
/// Mahlen in der Handmühle.
/// </summary>
public partial class Probe
{
    private async Task RockSalt(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1400);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        var home = s.Player.WorldPosition;
        var land = server.Generator;
        int Ground(int x, int z) => land.SurfaceHeight(x, z);
        async Task GoTo(Vec3d at, BlockPos there, string what)
        {
            s.Client.SendChat(FormattableString.Invariant($"/tp {at.X:0.0} {at.Y:0.0} {at.Z:0.0}"));
            await Until(() => (s.Player.WorldPosition - at).Length < 4, 10, "versetzt: " + what);
            await Until(() => new[] { -40, 0, 40 }.All(dx => new[] { -40, 0, 40 }.All(dz => s.Client.World.IsLoaded(there.X + dx, there.Y, there.Z + dz))), 60, "Gelände geladen: " + what);
            await Seconds(3);
            Unhurt(what);
        }
        void Unhurt(string what)
        {
            if (s.Client.Stats is { } v && v.Health < 14) Fail($"{what}: verletzt, Leben {v.Health:0.0}");
        }

        // ---------------- Verschüttet: aufgegraben ----------------
        // weit genug weg, damit die Probewelt dort noch keine alten Chunks hat
        var bed = land.SaltBedsNear((int)home.X + 900, (int)home.Z, 700).Where(b => !b.Open && Ground(b.X, b.Z) is var g && g > WorldConstants.SeaLevel + 2 && g - b.Y is > 8 and < 16
                && Enumerable.Range(-3, 7).All(i => Math.Abs(Ground(b.X + i * 4, b.Z + 8) - g) < 5 && !land.GroundAt(b.X + i * 4, b.Z + 8).Flooded))
            .OrderByDescending(b => b.RadiusH).First();
        var middle = new BlockPos(bed.X, bed.Y, bed.Z);
        int top = Ground(bed.X, bed.Z);
        // hinter der Grube auf festem Boden: Beim Aufgraben darf niemand hineinfallen
        await GoTo(new Vec3d(bed.X + 0.5, Ground(bed.X, bed.Z + 16) + 1.2, bed.Z + 16.5), middle, "verschüttetes Lager");
        int salt = 0;
        for (int x = -20; x <= 20; x++)
        for (int z = -20; z <= 20; z++)
        for (int y = -8; y <= 8; y++)
            if (s.Client.World.GetBlock(middle.Offset(x, y, z)) == Larder.RockSalt) salt++;
        Note($"Lager bei {middle}, {top - bed.Y} Blöcke tief, {salt} Blöcke Steinsalz ringsum");
        if (salt < 200) Fail("in der Welt liegt zu wenig Steinsalz");
        var dug = new List<(BlockPos, ushort)>();
        for (int x = -6; x <= 6; x++)
        for (int z = 0; z <= 11; z++)
        for (int y = -5; y <= 40; y++) dug.Add((middle.Offset(x, y, z), BlockIds.Air));
        server.SetBlocks([.. dug]);
        await Until(() => s.Client.World.GetBlock(middle.Offset(0, 0, 3)) == BlockIds.Air, 10, "aufgegraben");
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 80);
        await Seconds(2);
        LookFrom(s, new Vec3d(bed.X + 2.5, bed.Y - 4, bed.Z + 9.5), new Vec3d(bed.X, bed.Y + 1, bed.Z));
        await Seconds(1.5);
        Unhurt("in der Grube");
        Shot("salz_01_lager_im_schnitt");
        LookFrom(s, new Vec3d(bed.X + 0.5, bed.Y - 4, bed.Z + 4.2), new Vec3d(bed.X - 0.5, bed.Y + 0.2, bed.Z));
        await HandTo(s, 0, new ItemStack(Metals.Tool(Metal.Copper, MetalTool.Pickaxe), 1));
        s.Client.SelectSlot(0);
        await Seconds(1);
        Shot("salz_02_nah_mit_spitzhacke");

        // abbauen: Brocken fallen heraus
        var face = Enumerable.Range(-5, 11).SelectMany(x => Enumerable.Range(-5, 5).Select(y => middle.Offset(x, y, -1)))
            .First(p => s.Client.World.GetBlock(p) == Larder.RockSalt && Math.Abs(p.X - bed.X) < 3);
        LookFrom(s, new Vec3d(face.X + 0.5, bed.Y - 5, face.Z + 2.6), face.Center);
        await Seconds(0.4);
        s.Client.RequestBreak(face);
        await Until(() => s.Client.World.GetBlock(face) == BlockIds.Air, 3, "abgebaut");
        await Until(() => s.Client.Inventory.CountOf(ItemIds.SaltLump) >= 1 || server.LooseItemCount(ItemIds.SaltLump) >= 1, 4, "Brocken");
        await Seconds(0.8);
        Shot("salz_03_brocken_fallen");
        await HandTo(s, 0, new ItemStack(ItemIds.SaltLump, 5));
        await Seconds(0.8);
        Shot("salz_04_brocken_in_der_hand");

        // ---------------- Mahlen ----------------
        var mill = middle.Offset(3, -5, 5);
        server.SetBlocks([(mill.Offset(0, -1, 0), BlockIds.Stone), (mill, BlockIds.Millstone)]);
        await Until(() => s.Client.World.GetBlock(mill) == BlockIds.Millstone, 3, "Handmühle steht");
        server.PutInContainerForTest(mill, ContainerRules.MachineInSlot, new ItemStack(ItemIds.SaltLump, 6));
        server.PutInContainerForTest(mill, ContainerRules.MachineOutSlot, new ItemStack(ItemIds.Salt, 14));
        server.ClearInventoryForTest("Probe");
        LookFrom(s, new Vec3d(mill.X - 0.6, mill.Y, mill.Z + 1.9), new Vec3d(mill.X + 0.5, mill.Y + 0.75, mill.Z + 0.5));
        await Seconds(1);
        int puffs = s.QuernPuffs;
        RightMouse(true);
        await Seconds(1.6);
        Shot("salz_05_mahlen");
        await Seconds(3.2);
        RightMouse(false);
        Note($"Salzstaub: {s.QuernPuffs - puffs} Wölkchen, {server.ContainerSlotsForTest(mill)[ContainerRules.MachineOutSlot].Count} Salz");
        if (server.ContainerSlotsForTest(mill)[ContainerRules.MachineOutSlot].Count <= 14) Fail("aus Steinsalz wird kein Salz");
        await Seconds(0.3);

        // ---------------- Offen in trockenem Land ----------------
        SaltBed? open = null;
        for (int ring = 1; ring < 60 && open is null; ring++)
        for (int k = -ring; k < ring && open is null; k++)
        foreach (var (dx, dz) in new[] { (k, -ring), (ring, k), (-k, ring), (-ring, -k) })
        {
            int x = (int)home.X + dx * 600, z = (int)home.Z + dz * 600;
            if (land.ZoneAt(x, z) is not (ClimateZone.Savanna or ClimateZone.Desert)) continue;
            open = land.SaltBedsNear(x, z, 300).Where(b => b.Open).Cast<SaltBed?>().FirstOrDefault();
            if (open is not null) break;
        }
        if (open is not { } plain)
        {
            Fail("kein offenes Lager im weiten Umkreis");
        }
        else
        {
            int g = Ground(plain.X, plain.Z);
            await GoTo(new Vec3d(plain.X + 0.5, Ground(plain.X, plain.Z + 26) + 1.2, plain.Z + 26.5), new BlockPos(plain.X, g, plain.Z), "offenes Lager");
            s.Client.SendChat("/zeit 11");
            await Seconds(2);
            int seen = 0;
            for (int x = -24; x <= 24; x++)
            for (int z = -24; z <= 24; z++)
                if (s.Client.World.GetBlock(plain.X + x, Ground(plain.X + x, plain.Z + z), plain.Z + z) == Larder.RockSalt) seen++;
            Note($"Offenes Lager bei {plain.X}|{g}|{plain.Z} ({land.ZoneAt(plain.X, plain.Z)}): {seen} Blöcke an der Oberfläche");
            var perch = new BlockPos(plain.X + 6, g + 9, plain.Z + 22);
            server.SetBlocks([(perch.Offset(0, -1, 0), BlockIds.Granite)]); // Ausguck
            await Seconds(0.5);
            LookFrom(s, new Vec3d(perch.X + 0.5, perch.Y + 0.05, perch.Z + 0.15), new Vec3d(plain.X, g - 1, plain.Z));
            await Seconds(1.5);
            Shot("salz_06_offenes_lager");
            int edge = Ground(plain.X + 3, plain.Z + 13);
            LookFrom(s, new Vec3d(plain.X + 3.5, edge + 1.2, plain.Z + 13.5), new Vec3d(plain.X, g + 0.4, plain.Z));
            await Seconds(1.5);
            Shot("salz_07_offenes_lager_vom_boden");
            server.SetBlocks([(perch.Offset(0, -1, 0), BlockIds.Air)]);
        }
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat(FormattableString.Invariant($"/tp {home.X} {home.Y} {home.Z}"));
        await Until(() => (s.Player.WorldPosition - home).Length < 3 && s.Client.World.IsLoaded((int)home.X, (int)home.Y, (int)home.Z), 20, "wieder zu Hause");
        await Seconds(2);
        Unhurt("wieder zu Hause");
    }
}
