using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Holzbau und Wandschmuck: Fachwerk, alle Balkenhölzer, Kanthölzer, Palisaden, Banner, Tapetenzimmer, Möbel, Fach und Hand.</summary>
public partial class Probe
{
    private async Task TimberworkLook(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.SetTimeOfDayForTest(12);
        for (int z = -36; z <= 6; z += 7)
        {
            server.SetBlocks([.. from x in Enumerable.Range(-26, 58) from dz in Enumerable.Range(0, 7) from up in Enumerable.Range(-1, 9)
                select (feet.Offset(x, up, z + dz), up < 0 ? BlockIds.Planks : BlockIds.Air)]);
            await Seconds(0.3);
        }
        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 5.5);
        s.Player.Body.Yaw = 0;
        await Seconds(1);

        var put = new List<(BlockPos, ushort)>();
        void Put(int x, int y, int z, ushort id) => put.Add((feet.Offset(x, y, z), id));
        Vec3d At(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);

        // Fachwerk: zwei Gefache, Balken bündig und aufgelegt, Streben, Schwelle, ein Balken nach vorn
        const int ax = -20, az = -8;
        ushort Beam(int wood, int part) => TimberworkPack.BeamId(wood, part);
        foreach (int x in (int[])[0, 4, 8])
            for (int y = 0; y < 3; y++) Put(ax + x, y, az, Beam(0, TimberworkPack.Post));
        for (int x = 1; x < 4; x++) Put(ax + x, 2, az, Beam(0, TimberworkPack.BeamX));
        for (int x = 4; x <= 8; x++) Put(ax + x, 3, az, Beam(5, TimberworkPack.BeamX));
        for (int x = 1; x < 4; x++) Put(ax + x, 0, az, Beam(0, TimberworkPack.BeamX));
        Put(ax + 1, 1, az, Beam(0, TimberworkPack.Brace + 1));
        Put(ax + 3, 1, az, Beam(0, TimberworkPack.Brace + 3));
        Put(ax + 5, 2, az, Beam(5, TimberworkPack.Brace + 1));
        Put(ax + 7, 2, az, Beam(5, TimberworkPack.Brace + 3));
        Put(ax + 8, 2, az + 1, Beam(0, TimberworkPack.BeamZ));
        Put(ax + 8, 2, az + 2, Beam(0, TimberworkPack.BeamZ));

        // alle zwölf Hölzer nebeneinander
        for (int w = 0; w < 12; w++)
        {
            for (int y = 0; y < 2; y++) Put(-6 + w, y, -16, Beam(w, TimberworkPack.Post));
            Put(-6 + w, 2, -16, Beam(w, TimberworkPack.BeamX));
        }

        // Viertelstämme und Kanthölzer
        for (int k = 0; k < 6; k++)
        {
            Put(10 + 2 * k, 0, -8, TimberworkPack.TimberId(k, 0, 0));
            Put(10 + 2 * k, 1, -8, TimberworkPack.TimberId(k, 0, 2));
            Put(10 + 2 * k, 2, -8, TimberworkPack.TimberId(k, 1, 0));
            Put(10 + 2 * k, 3, -8, TimberworkPack.TimberId(k, 1, 1));
        }

        // Palisaden: Eiche mit Ecke und zweiter Lage, Kiefer mit Seilband, eine einzelne
        for (int x = -22; x <= -17; x++) Put(x, 0, -24, TimberworkPack.PalisadeId(0, 0));
        for (int z = -28; z <= -25; z++) Put(-17, 0, z, TimberworkPack.PalisadeId(0, 0));
        for (int x = -22; x <= -20; x++) Put(x, 1, -24, TimberworkPack.PalisadeId(0, 0));
        for (int x = -15; x <= -12; x++) Put(x, 0, -24, TimberworkPack.PalisadeId(1, 1));
        for (int z = -27; z <= -25; z++) Put(-12, 0, z, TimberworkPack.PalisadeId(1, 1));
        Put(-14, 0, -21, TimberworkPack.PalisadeId(0, 1));

        // Banner stehend (eines quer) und an der Wand
        for (int d = 0; d < 6; d++) Put(-6 + 2 * d, 0, -22, TimberworkPack.BannerId(d, 0));
        Put(7, 0, -22, TimberworkPack.BannerId(0, 1));
        for (int x = -7; x <= 6; x++)
            for (int y = 0; y < 3; y++) Put(x, y, -29, BlockIds.Granite);
        for (int d = 0; d < 6; d++) Put(-6 + 2 * d, 1, -28, TimberworkPack.BannerId(d, 2));

        // Tapetenzimmer: acht Muster an der Nordwand, Ecken nach Osten und Westen
        for (int x = 11; x <= 24; x++)
            for (int y = 0; y < 3; y++) Put(x, y, -29, BlockIds.Planks);
        for (int z = -28; z <= -23; z++)
            for (int y = 0; y < 3; y++)
            {
                Put(11, y, z, BlockIds.Planks);
                Put(24, y, z, BlockIds.Planks);
            }
        for (int y = 0; y < 3; y++)
        {
            for (int k = 0; k < 8; k++) Put(13 + k, y, -28, TimberworkPack.CoverId(k, 0));
            Put(12, y, -28, TimberworkPack.CoverId(6, 0));
            for (int x = 21; x <= 23; x++) Put(x, y, -28, TimberworkPack.CoverId(1, 0));
            for (int z = -27; z <= -23; z++)
            {
                Put(23, y, z, TimberworkPack.CoverId(4, 1));
                Put(12, y, z, TimberworkPack.CoverId(2, 3));
            }
        }

        // Möbel
        for (int k = 0; k < 3; k++) Put(2 * k, 0, -4, TimberworkPack.TableId(k));
        Put(-2, 0, -4, TimberworkPack.ChairFacing(1));
        Put(6, 0, -4, TimberworkPack.ChairFacing(2));
        Put(1, 0, -4, TimberworkPack.ChairFacing(3));

        server.SetBlocks([.. put]);
        await Until(() => put.All(p => s.Client.World.GetBlock(p.Item1) == p.Item2), 15, "alles steht");
        await Seconds(1.5);

        s.Hud.Visible = false;
        async Task View(string name, Vec3d eye, Vec3d look, float fov = 55) =>
            await Closeup(s, () => (s.Renderer.ToLocal(eye), s.Renderer.ToLocal(look)), name, fov, 0.6);
        await View("01_fachwerk", At(-16, 2.6, -1), At(-16, 1.7, -8), 60);
        await View("02_fachwerk_nah", At(-17, 2.3, -4.6), At(-18.4, 1.7, -8), 50);
        await View("03_fachwerk_seite", At(-9.5, 3.2, -3.5), At(-12.5, 2.4, -8), 50);
        await View("04_hoelzer", At(-0.5, 2.4, -9.5), At(-0.5, 1.3, -16), 60);
        await View("05_hoelzer_nah", At(-3.5, 2.4, -13), At(-3.8, 1.8, -16), 50);
        await View("06_kanthoelzer", At(15.5, 3.4, -0.5), At(15.5, 1.8, -8), 60);
        await View("07_kanthoelzer_nah", At(12.8, 2.6, -4.6), At(12, 1.6, -8), 55);
        await View("08_palisade", At(-17, 4, -16), At(-17, 0.6, -25), 60);
        await View("09_palisade_nah", At(-14.5, 2.1, -20.5), At(-17, 0.8, -24.4), 55);
        await View("10_palisade_seil", At(-10.6, 2.6, -21), At(-13, 0.6, -24.6), 50);
        await View("11_banner", At(0, 2.6, -17.6), At(0, 1.1, -22), 80);
        await View("12_banner_nah", At(-3, 1.7, -19.4), At(-4, 1.2, -22), 55);
        await View("13_wandbanner", At(0, 1.7, -22.6), At(0, 1.2, -29), 65);
        await View("14_wandbanner_nah", At(-4.4, 1.6, -25.4), At(-3.6, 1.0, -29), 55);
        await View("15_tapete", At(17.5, 1.7, -22.4), At(17.5, 1.4, -29), 72);
        await View("16_tapete_ecke", At(19.5, 1.9, -24.2), At(23.4, 1.3, -28), 65);
        await View("17_tapete_ecke_west", At(16.5, 1.9, -24.2), At(12.4, 1.3, -28), 65);
        await View("18_moebel", At(2.4, 2.2, 0.2), At(2.2, 0.5, -4), 55);
        await View("19_moebel_nah", At(0.2, 1.7, -1.6), At(0.6, 0.6, -4), 50);
        s.Hud.Visible = true;

        // Fach und Hand
        ushort[] items =
        [
            .. Enumerable.Range(0, 12).Select(w => Beam(w, 0)),
            .. Enumerable.Range(0, 6).SelectMany(k => new[] { TimberworkPack.TimberId(k, 0, 0), TimberworkPack.TimberId(k, 1, 0) }),
            .. Enumerable.Range(0, 4).Select(k => TimberworkPack.PalisadeId(k / 2, k % 2)),
            .. Enumerable.Range(0, 6).Select(d => TimberworkPack.BannerId(d, 0)),
            .. Enumerable.Range(0, 8).Select(k => TimberworkPack.CoverId(k, 0)),
            .. Enumerable.Range(0, 3).Select(TimberworkPack.TableId), TimberworkPack.ChairId(0),
        ];
        for (int page = 0; page * 30 < items.Length; page++)
        {
            server.ClearInventoryForTest("Probe");
            var part = items.Skip(page * 30).Take(30).ToArray();
            for (int i = 0; i < part.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(part[i], 1));
            await Until(() => s.Client.Inventory[0].Id == part[0], 3, "Fach gefüllt");
            s.SetInventoryOpen(true);
            await Seconds(1.0);
            Shot($"20_fach_{page}");
            s.SetInventoryOpen(false);
            await Seconds(0.3);
        }
        LookFrom(s, At(0, 0, 3), At(0, 1.2, -4));
        ushort[] held =
        [
            Beam(0, 0), TimberworkPack.TimberId(0, 0, 0), TimberworkPack.PalisadeId(0, 1), TimberworkPack.BannerId(0, 0),
            TimberworkPack.CoverId(1, 0), TimberworkPack.TableId(0), TimberworkPack.ChairId(0),
        ];
        for (int i = 0; i < held.Length; i++)
        {
            server.ClearInventoryForTest("Probe");
            server.SetSlotForTest("Probe", 0, new ItemStack(held[i], 1));
            await Until(() => s.Client.Inventory[0].Id == held[i], 3, "in der Hand");
            s.Client.SelectSlot(0);
            await Seconds(0.8);
            Shot($"21_hand_{i}");
        }
        server.ClearInventoryForTest("Probe");
    }
}
