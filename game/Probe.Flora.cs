using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Orchard;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Paket Flora: alle neuen Blöcke zur Schau, ihre Bilder im Fach und in der Hand, dazu wie sie in der Welt wachsen.</summary>
public partial class Probe
{
    private async Task FloraLook(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        var home = s.Player.WorldPosition;
        var o = home.ToBlockPos().Offset(0, 34, 0);
        server.RemoveCreaturesNearForTest(home, 80);
        s.Client.SendChat("/gamemode kreativ"); // kein Sturzschaden beim Versetzen

        // Bühne über den Bäumen: Steinboden, darauf Gras oder Sand, darüber Luft
        var stage = new Dictionary<BlockPos, ushort>();
        for (int x = -17; x <= 17; x++)
        for (int z = -29; z <= 5; z++)
        {
            stage[o.Offset(x, -2, z)] = BlockIds.Granite;
            stage[o.Offset(x, -1, z)] = z >= -9 ? Soil.Grass(2) : System.Math.Abs(x) == 17 || z == -29 ? BlockIds.Granite : BlockIds.Sand; // Sand rutscht am Rand ab
            for (int y = 0; y <= 9; y++) stage[o.Offset(x, y, z)] = BlockIds.Air;
        }
        void Put(int x, int y, int z, ushort id) => stage[o.Offset(x, y, z)] = id;

        // Tropen
        for (int y = 0; y < 3; y++) Put(-12, y, -6, FloraIds.TreeFernTrunk);
        Put(-12, 3, -6, FloraIds.TreeFernCrown);
        Put(-9, 0, -6, FloraIds.TreeFernTrunk);
        Put(-9, 1, -6, FloraIds.TreeFernCrownYoung);
        foreach (int x in new[] { -6, -4 }) Put(x, 0, -6, FloraIds.TallFern);
        Put(-5, 0, -7, FloraIds.TallFern);
        for (int c = 0; c < FloraIds.CrotonColours; c++) Put(-1 + 2 * c, 0, -6, FloraIds.Croton(c));
        Put(-5, 0, -3, FloraIds.Rafflesia);
        Put(-3, 0, -3, FloraIds.RafflesiaBrown);

        // Wüste
        Put(-13, 0, -14, FloraIds.SaguaroStem);
        Put(-13, 1, -14, FloraIds.SaguaroArms);
        Put(-13, 2, -14, FloraIds.SaguaroStem);
        Put(-13, 3, -14, FloraIds.SaguaroRipe);
        Put(-10, 0, -14, FloraIds.SaguaroStem);
        Put(-10, 1, -14, FloraIds.SaguaroArms);
        Put(-10, 2, -14, FloraIds.SaguaroBloom);
        Put(-7, 0, -14, FloraIds.SaguaroStem);
        Put(-7, 1, -14, FloraIds.SaguaroTop);
        foreach (int x in new[] { -4, -2, 0 }) Put(x, 0, -14, FloraIds.SilverTorch);
        for (int f = 0; f < 4; f++) Put(3 + 2 * f, 0, -14, (ushort)(FloraIds.CowSkull + f));
        Put(11, 0, -14, (ushort)(FloraIds.Ribcage + 1));
        Put(13, 0, -14, (ushort)(FloraIds.Ribcage + 2));

        // Muscheln: sieben Formen nebeneinander, sechs Farben hintereinander
        for (int form = 0; form < FloraIds.ShellForms; form++)
        for (int colour = 0; colour < FloraIds.ShellColours; colour++) Put(-9 + form, 0, -21 - colour, FloraIds.Shell((ShellForm)form, (ShellColour)colour));

        // Ranken vor einer Wand, verschieden lang
        for (int x = 1; x <= 8; x++)
        for (int y = 0; y <= 3; y++) Put(x, y, -23, BlockIds.Granite);
        int[] lengths = [2, 4, 3, 0, 4, 1, 3, 4];
        for (int i = 0; i < lengths.Length; i++)
        for (int k = 0; k < lengths[i]; k++) Put(1 + i, 3 - k, -22, FloraIds.WildVine);

        // Papyrus an Land, im flachen Wasser und als Stoppeln
        for (int x = 11; x <= 15; x++)
        for (int z = -23; z <= -21; z++) Put(x, -1, z, BlockIds.Water);
        foreach (var (x, z) in new[] { (11, -23), (12, -23), (13, -22), (11, -22), (14, -23) }) Put(x, 0, z, FloraIds.PapyrusInWater);
        Put(15, 0, -22, FloraIds.PapyrusCutInWater);
        foreach (var (x, z) in new[] { (11, -25), (12, -25), (12, -24) }) Put(x, 0, z, FloraIds.Papyrus);
        Put(14, 0, -24, FloraIds.PapyrusCut);

        // Gletschereis
        for (int x = -16; x <= -13; x++)
        for (int z = -24; z <= -22; z++) Put(x, 0, z, x < -14 ? FloraIds.GlacierIce : FloraIds.PackedGlacierIce);
        Put(-16, 1, -24, FloraIds.GlacierIce);
        Put(-15, 1, -24, FloraIds.GlacierIce);
        Put(-13, 1, -24, FloraIds.PackedGlacierIce);

        server.SetBlocks([.. stage.Select(p => (p.Key, p.Value))]);
        List<KeyValuePair<BlockPos, ushort>> Wrong() => [.. stage.Where(p => p.Value != BlockIds.Water && s.Client.World.GetBlock(p.Key) != p.Value)];
        for (int i = 0; i < 100 && Wrong().Count > 0; i++) await Seconds(0.2);
        if (Wrong() is { Count: > 0 } wrong)
            Fail($"{wrong.Count} Blöcke der Bühne fehlen: " + string.Join(", ", wrong.Take(12).Select(p =>
                $"{p.Key.X - o.X}/{p.Key.Y - o.Y}/{p.Key.Z - o.Z} soll {BlockRegistry.Get(p.Value).Name} ist {BlockRegistry.Get(s.Client.World.GetBlock(p.Key)).Name}")));
        s.Player.Teleport(new Vec3d(o.X + 0.5, o.Y + 0.05, o.Z + 2.5));
        (s.Player.Body.Yaw, s.Player.Body.Pitch) = (0, -0.25);
        await Seconds(3.0);

        s.Hud.Visible = false;
        async Task View(string name, double ex, double ey, double ez, double tx, double ty, double tz, float fov = 50) =>
            await Closeup(s, () => (s.Renderer.ToLocal(new Vec3d(o.X + ex, o.Y + ey, o.Z + ez)), s.Renderer.ToLocal(new Vec3d(o.X + tx, o.Y + ty, o.Z + tz))), name, fov, 0.5);

        await View("flora_uebersicht", 0.5, 9, 4, 0.5, 0, -13, 75);
        await View("flora_tropen", 1, 3.5, 1, -3, 0.8, -6, 70);
        await View("flora_baumfarn", -8.5, 3.0, -1.0, -10.5, 2.0, -5.5);
        await View("flora_baumfarnkrone", -11.5, 5.2, -3.2, -11.5, 3.3, -5.5);
        await View("flora_hochfarn", -3.2, 1.9, -3.6, -4.8, 0.5, -5.8);
        await View("flora_rafflesie", -3.0, 1.6, -0.6, -3.5, 0.1, -2.6);
        await View("flora_kroton_1", 2.5, 1.9, -3.0, 2.5, 0.4, -5.6);
        await View("flora_kroton_2", 10.5, 1.9, -3.0, 10.5, 0.4, -5.6);
        await View("flora_saguaro", -7.5, 3.2, -8.0, -10.0, 1.8, -13.5, 60);
        await View("flora_saguaro_nah", -11.5, 4.6, -11.8, -12.5, 3.4, -13.5);
        await View("flora_silberkerze", -1.0, 1.8, -11.5, -1.5, 0.4, -13.6);
        await View("flora_schaedel", 7.0, 2.0, -11.6, 7.0, 0.2, -13.7);
        await View("flora_gerippe", 12.5, 2.0, -11.4, 12.5, 0.2, -13.7);
        await View("flora_muscheln", -5.5, 4.6, -18.0, -5.5, 0, -23.4, 62);
        await View("flora_muscheln_nah_1", -7.5, 1.7, -20.0, -7.5, 0, -22.0, 46);
        await View("flora_muscheln_nah_2", -4.0, 1.7, -20.0, -4.0, 0, -22.0, 46);
        await View("flora_ranken", 4.5, 2.6, -17.5, 4.5, 1.8, -22.5, 60);
        await View("flora_ranken_nah", 2.0, 2.4, -19.6, 2.8, 1.8, -22.0);
        await View("flora_papyrus", 9.5, 2.8, -18.5, 13.0, 0.5, -23.0, 55);
        await View("flora_eis", -11.0, 2.8, -19.0, -14.5, 0.4, -23.0);
        s.Hud.Visible = true;

        // Bilder im Fach (im Überlebensmodus, sonst kommt die Kreativliste)
        s.Client.SendChat("/gamemode überleben");
        await Seconds(0.5);
        ushort[] plants =
        [
            FloraIds.TallFern, FloraIds.Rafflesia, FloraIds.RafflesiaBrown, .. Enumerable.Range(0, FloraIds.CrotonColours).Select(FloraIds.Croton), FloraIds.SilverTorch,
            FloraIds.CowSkull, FloraIds.WildVine, FloraIds.Papyrus, FloraIds.GlacierIce, FloraIds.PackedGlacierIce, OrchardItems.SaguaroFruit, ItemIds.Rope,
        ];
        await InFach(plants, "flora_fach_pflanzen");
        ushort[] shells = [.. Enumerable.Range(FloraIds.Shell0, FloraIds.ShellForms * FloraIds.ShellColours).Select(i => (ushort)i)];
        await InFach(shells, "flora_fach_muscheln");

        async Task InFach(ushort[] ids, string name)
        {
            server.ClearInventoryForTest("Probe");
            // an den vier Taschenplätzen vorbei
            for (int i = 0; i < ids.Length; i++) server.SetSlotForTest("Probe", i < Inventory.FirstBag ? i : i + Inventory.BagSlots, new ItemStack(ids[i], 1));
            await Seconds(0.8);
            s.SetInventoryOpen(true);
            await Seconds(1.0);
            Shot(name);
            s.SetInventoryOpen(false);
            await Seconds(0.2);
        }

        // In der Hand und am Boden
        server.ClearInventoryForTest("Probe");
        s.Player.Teleport(new Vec3d(o.X + 0.5, o.Y + 0.05, o.Z + 1.5));
        (s.Player.Body.Yaw, s.Player.Body.Pitch) = (0, -0.2);
        ushort[] held =
        [
            FloraIds.Shell(ShellForm.Conch, ShellColour.Cinnamon), FloraIds.Shell(ShellForm.Scallop, ShellColour.Turquoise), FloraIds.WildVine, OrchardItems.SaguaroFruit,
            FloraIds.SilverTorch, FloraIds.CowSkull, FloraIds.TallFern, FloraIds.Croton(2), FloraIds.Rafflesia, FloraIds.Papyrus, FloraIds.GlacierIce,
        ];
        for (int i = 0; i < held.Length; i++)
        {
            await HandTo(s, 0, new ItemStack(held[i], 1));
            Shot($"flora_hand_{i:00}");
        }
        server.ClearInventoryForTest("Probe");

        s.Client.SendChat("/gamemode kreativ");
        await Seconds(0.5);
        await FloraWild(s, home);
    }

    /// <summary>Ein Augenpunkt nahe dem Ziel, von dem aus weder Laub noch Stamm die Sicht verstellt.</summary>
    private static Vec3d FreeEye(GameSession s, Vec3d target)
    {
        bool Solid(double x, double y, double z)
        {
            var id = s.Client.World.GetBlock(new BlockPos((int)Math.Floor(x), (int)Math.Floor(y), (int)Math.Floor(z)));
            return id != BlockIds.Air && BlockRegistry.Get(id).Solid;
        }
        foreach (double up in new[] { 3.2, 2.2, 4.5, 1.4, 6.5 })
            foreach (double far in new[] { 5.5, 4.0, 7.5 })
                for (int k = 0; k < 16; k++)
                {
                    double a = 0.5 + k * Math.PI / 8, dx = Math.Sin(a) * far, dz = Math.Cos(a) * far, len = Math.Sqrt(far * far + up * up);
                    bool clear = true;
                    for (double t = 0; t < 1 - 1.2 / len && clear; t += 0.2 / len) clear = !Solid(target.X + dx * (1 - t), target.Y + up * (1 - t), target.Z + dz * (1 - t));
                    for (int c = 0; c < 8 && clear; c++) // rund um das Auge etwas Luft
                        clear = !Solid(target.X + dx + (c % 2 * 2 - 1) * 0.6, target.Y + up + (c / 2 % 2 * 2 - 1) * 0.6, target.Z + dz + (c / 4 * 2 - 1) * 0.6);
                    if (clear) return new Vec3d(target.X + dx, target.Y + up, target.Z + dz);
                }
        return new Vec3d(target.X + 4, target.Y + 3.2, target.Z + 7);
    }

    /// <summary>Wie die Pflanzen in der Welt stehen: die nächsten Fundstellen in heißen und in eisigen Breiten.</summary>
    private async Task FloraWild(GameSession s, Vec3d home)
    {
        var gen = s.Server!.Generator;
        if (gen.MeanTemperature is not { } mean) { Note("Welt ohne Klima: keine Fundstellen"); return; }
        int hx = (int)home.X, hz = (int)home.Z;

        // die Breite, in der es so warm oder so kalt ist
        int? Latitude(Func<double, bool> fits)
        {
            for (int d = 0; d < 400_000; d += 400)
            foreach (int z in new[] { hz + d, hz - d })
                if (z > 0 && fits(mean(hx, z))) return z;
            return null;
        }

        Dictionary<string, (int X, int Z)> Find(int z0, (string Name, Func<int, int, bool> Is)[] wanted)
        {
            var found = new System.Collections.Concurrent.ConcurrentDictionary<string, (int, int)>();
            for (int ring = 0; ring < 14 && found.Count < wanted.Length; ring++)
            {
                int cx = hx + (ring % 2 == 0 ? 1 : -1) * ((ring + 1) / 2) * 1800;
                Parallel.For(0, 200, j =>
                {
                    for (int i = 0; i < 200; i++)
                    {
                        int x = cx - 900 + i * 9 + (j & 3), z = z0 - 900 + j * 9 + (i & 3);
                        foreach (var (name, is_) in wanted)
                            if (!found.ContainsKey(name) && is_(x, z)) found.TryAdd(name, (x, z));
                    }
                });
            }
            return found.ToDictionary(p => p.Key, p => p.Value);
        }

        Func<int, int, bool> Has(Func<ushort, bool> fits) => (x, z) => gen.FloraAt(x, z) is var id && id != BlockIds.Air && fits(id);
        var spots = new List<(string Name, int X, int Z)>();
        if (Latitude(t => t >= 28) is { } hot)
        {
            var found = await Task.Run(() => Find(hot,
            [
                ("baumfarn", Has(id => id == FloraIds.TreeFernTrunk)), ("kroton", Has(FloraIds.IsCroton)), ("rafflesie", Has(id => id == FloraIds.Rafflesia)),
                ("saguaro", Has(FloraIds.IsSaguaro)), ("gerippe", Has(id => FloraIds.FacingBase(id) == FloraIds.Ribcage)),
                ("papyrus", Has(id => id == FloraIds.PapyrusInWater)), ("muscheln", Has(FloraIds.IsShell)),
            ]));
            spots.AddRange(found.Select(p => (p.Key, p.Value.X, p.Value.Z)));
        }
        else Note("keine heiße Breite gefunden");
        if (Latitude(t => t <= -15) is { } cold)
        {
            var found = await Task.Run(() => Find(cold,
                [("gletscher", (x, z) => gen.SurfaceHeight(x, z) > WorldConstants.SeaLevel + 30 && gen.TopAt(x, z) == FloraIds.GlacierIce)]));
            spots.AddRange(found.Select(p => (p.Key, p.Value.X, p.Value.Z)));
        }
        else Note("keine eisige Breite gefunden");
        Note($"Fundstellen: {string.Join(", ", spots.Select(p => $"{p.Name} {p.X}/{p.Z}"))}");

        s.Hud.Visible = false;
        foreach (var (name, x, z) in spots)
        {
            int y = System.Math.Max(gen.SurfaceHeight(x, z), gen.WaterLevel(x, z)) + 1;
            bool far = name == "gletscher";
            s.Client.SendChat($"/tp {x + 0.5} {y + (far ? 30 : 14)} {z + 0.5}".Replace(',', '.'));
            var at = new BlockPos(x, y, z);
            try { await Until(() => s.Client.World.HasChunk(at.Chunk), 60, $"{name} geladen"); }
            catch (Exception e) { Note(e.Message); continue; }
            await Seconds(far ? 12 : 8);
            var target = new Vec3d(x + 0.5, y + (far ? -4 : 0.8), z + 0.5);
            var eye = far ? new Vec3d(x + 22, y + 16, z + 30) : FreeEye(s, target);
            await Closeup(s, () => (s.Renderer.ToLocal(eye), s.Renderer.ToLocal(target)), "welt_" + name, far ? 70 : 60, 1.5);
        }
        s.Hud.Visible = true;
        s.Client.SendChat($"/tp {home.X} {home.Y + 0.2} {home.Z}".Replace(',', '.'));
        await Seconds(1.0);
    }
}
