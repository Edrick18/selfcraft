using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Glas = Selfcraft.Core.World.Glazing;

namespace Selfcraft.Game;

/// <summary>
/// Moderne: Glas, Fenster und Golderz. Ein Haus mit Sprossen- und Flügelfenster, ein Gewächshaus aus Scheiben und Schrägen, Glasblöcke und
/// eine Felswand mit Quarzgang, bei Tag von außen und innen und nachts neben einer Fackel; zuletzt alles in der Hand.
/// </summary>
public partial class Probe
{
    private async Task GlazingLook(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        async Task Picture(string name, Vec3d from, Vec3d to, double wait = 0.8)
        {
            s.Player.Teleport(from);
            double x = to.X - from.X, y = to.Y - (from.Y + 1.62), z = to.Z - from.Z;
            s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
            s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
            await Seconds(wait);
            Shot(name);
        }

        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 50);

        // ---------------- Gelände ----------------
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -15; x <= 16; x++)
        for (int z = -14; z <= 12; z++)
        {
            for (int y = -5; y <= -2; y++) b[P(x, y, z)] = BlockIds.Granite;
            b[P(x, -1, z)] = Soil.Grass(2);
            for (int y = 0; y <= 12; y++) b[P(x, y, z)] = BlockIds.Air;
        }

        // Haus links: außen x −9…−1, z −9…−3, Wände aus Ziegeln, Boden und Dach aus Brettern
        for (int x = -9; x <= -1; x++)
        for (int z = -9; z <= -3; z++)
        {
            b[P(x, -1, z)] = BlockIds.Planks;
            b[P(x, 4, z)] = BlockIds.Planks;
            if (x is -9 or -1 || z is -9 or -3)
                for (int y = 0; y < 4; y++) b[P(x, y, z)] = BlockIds.BrickWall;
        }
        for (int x = -8; x <= -6; x++)
        for (int y = 1; y <= 2; y++) b[P(x, y, -3)] = Glas.Lattice;          // Sprossenfenster 3 × 2
        BlockPos left = P(-4, 1, -3), right = P(-3, 1, -3);
        b[left] = b[right] = (ushort)(Glas.Casement + 2);                     // zwei Flügelfenster, gehen nach außen auf
        for (int x = -6; x <= -4; x++) b[P(x, 1, -9)] = b[P(x, 2, -9)] = Glas.Pane; // hinten blanke Scheiben
        for (int x = -6; x <= -4; x++)
        for (int z = -7; z <= -5; z++) b[P(x, 4, z)] = Glas.Skylight + 1;     // Oberlicht
        b[P(-2, 2, -6)] = Lamps.WallTorch(BlockIds.Torch, 1);

        // Gewächshaus rechts: x 3…9, z −9…−3; Sockel aus Ziegeln, Wände aus Scheiben, Dach aus Schrägen
        for (int x = 3; x <= 9; x++)
        for (int z = -9; z <= -3; z++)
        {
            if (x is 3 or 9 || z is -9 or -3)
            {
                b[P(x, 0, z)] = BlockIds.BrickWall;
                for (int y = 1; y <= 2; y++) b[P(x, y, z)] = x is 3 or 9 && z is -9 or -3 && x is 3 or 9 ? BlockIds.Planks : (ushort)(Glas.Pane + (x is 3 or 9 ? 1 : 0));
            }
            else b[P(x, -1, z)] = (x + z & 1) == 0 ? Soil.Grass(2) : BlockIds.Dirt;
            int step = Math.Min(-3 - z, z + 9);                              // 0 am Rand … 3 in der Mitte
            if (step < 3) b[P(x, 3 + step, z)] = (ushort)(Glas.Slope + (z > -6 ? 0 : 2));
            else b[P(x, 6, z)] = Glas.Skylight;
            if (x is 3 or 9)
                for (int y = 3; y < 3 + step; y++) b[P(x, y, z)] = Glas.Pane + 1;
        }
        b[P(6, 0, -3)] = b[P(6, 1, -3)] = BlockIds.Air;                       // Eingang

        // Glasblöcke rechts vorn, Ecke und Kreuz aus Scheiben
        for (int x = 11; x <= 14; x++)
        for (int y = 0; y <= 2; y++)
            if ((x, y) is not (13, 1)) b[P(x, y, -1)] = Glas.Block;
        b[P(11, 0, 0)] = b[P(11, 1, 0)] = b[P(11, 0, 1)] = Glas.Block;
        for (int y = 0; y <= 1; y++)
        {
            for (int x = 13; x <= 15; x++) b[P(x, y, 4)] = Glas.Pane;
            for (int z = 3; z <= 5; z++) b[P(14, y, z)] = Glas.Pane + 1;
        }

        // Felswand mit Quarzgang links vorn
        for (int x = -14; x <= -11; x++)
        for (int y = 0; y <= 4; y++)
        for (int z = 0; z <= 6; z++)
        {
            int d = z - (1 + y / 2);
            b[P(x, y, z)] = d is 1 or 2 ? (x + y * 2 + z) % 5 == 0 ? Glas.GoldVein : Glas.QuartzVein : BlockIds.Granite;
        }
        server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
        await Until(() => At(P(6, 6, -6)) == Glas.Skylight && At(P(-8, 2, -3)) == Glas.Lattice && At(P(14, 1, 5)) == Glas.Pane + 1, 10, "Glas steht");
        await Seconds(0.8);

        // ---------------- Tag ----------------
        await Picture("glas_01_haus", V(-4, 0, 3.5), V(-5, 1.8, -3), 1.2);
        s.Client.UseBlock(left);
        await Until(() => Glas.IsOpen(At(left)), 3, "Flügelfenster offen");
        await Picture("glas_02_fenster_offen", V(-2.6, 0, 0.2), V(-3.8, 1.5, -3));
        await Picture("glas_03_sprossen_nah", V(-7, 0, -0.6), V(-7, 1.9, -3));
        await Picture("glas_04_innen", V(-4, 0, -7.6), V(-5.2, 1.9, -3));
        await Picture("glas_05_innen_scheibe", V(-5, 0, -5.6), V(-5, 1.9, -9));
        await Picture("glas_06_oberlicht", V(-5, 0, -4.4), V(-5, 4, -6.6));
        await Picture("glas_07_gewaechshaus", V(2, 0, 3), V(6, 2.6, -5));
        await Picture("glas_08_gewaechshaus_innen", V(4.4, 0, -7.6), V(7, 3.6, -4));
        await Picture("glas_09_giebel", V(13.5, 0, -6), V(9, 3.2, -6));
        await Picture("glas_10_bloecke", V(12.4, 0, 3), V(12.6, 1.2, -1));
        await Picture("glas_11_kreuz", V(12.2, 0, 7), V(14, 0.8, 4));
        await Picture("glas_12_quarzgang", V(-8.4, 0, 3), V(-11, 1.6, 3));

        // ---------------- Nacht ----------------
        s.Client.SendChat("/zeit 23");
        await Seconds(1.5);
        await Picture("glas_20_nacht_haus", V(-4, 0, 2), V(-5, 1.8, -3), 1.5);
        await Picture("glas_21_nacht_innen", V(-6, 0, -7.4), V(-5.4, 1.9, -3));
        await Picture("glas_22_nacht_gewaechshaus", V(1, 0, 2), V(6, 2.6, -5));

        // ---------------- In der Hand ----------------
        s.Client.SendChat("/zeit 11");
        ushort[] items =
        [
            ItemIds.Glass, ItemIds.GlassBatch, ItemIds.PaneMold, ItemIds.RawPaneMold, ItemIds.GoldOre, ItemIds.GoldIngot, Glas.Pane, Glas.Block,
            Glas.Lattice, Glas.Casement, Glas.Skylight, Glas.Slope, Glas.QuartzVein, Glas.GoldVein,
        ];
        s.Player.Teleport(V(0, 0, 8));
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = 0;
        for (int from = 0; from < items.Length; from += 7)
        {
            var part = items.Skip(from).Take(7).ToArray();
            server.ClearInventoryForTest("Probe");
            for (int i = 0; i < part.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(part[i], 4));
            await Until(() => part.Select((id, i) => s.Client.Inventory[i].Id == id).All(ok => ok), 4, "Glas im Gepäck");
            for (int i = 0; i < part.Length; i++)
            {
                s.Client.SelectSlot(i);
                await Seconds(0.7);
                Shot($"glas_hand_{from + i + 1:00}");
            }
        }
        server.ClearInventoryForTest("Probe");
        await SeamInTheDeep(s);

        // ---------------- Lexikon ----------------
        foreach (string page in new[] { "guide:glas", "guide:gold" })
        {
            s.OpenLexicon(page);
            await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == page, 3, $"Artikel {page}");
            await Seconds(0.8);
            Shot("glas_40_" + page[6..]);
            for (int part = 2; part <= 6 && s.LexiconScreen.ScrollForProbe(560); part++)
            {
                await Seconds(0.3);
                Shot($"glas_40_{page[6..]}_{part}");
            }
            if (s.LexiconScreen.Overflow() is { } overflow) Fail($"Lexikon, {page}: {overflow}");
            foreach (bool down in new[] { true, false })
                Godot.Input.ParseInputEvent(new Godot.InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Godot.Key.Escape, Keycode = Godot.Key.Escape, Pressed = down });
            await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon schließt");
        }
    }

    /// <summary>Ein echter Quarzgang aus der Weltgenerierung: Eine Kammer vor dem Goldnest wird freigeräumt, der Gang selbst bleibt unberührt.</summary>
    private async Task SeamInTheDeep(GameSession s)
    {
        var server = s.Server!;
        var home = s.Player.WorldPosition;
        var gen = server.Generator;
        var seam = gen.SeamsNear((int)home.X, (int)home.Z, 600).OrderBy(q => Math.Abs(q.X - home.X) + Math.Abs(q.Z - home.Z)).First();
        var gold = (from x in Enumerable.Range(-14, 29) from y in Enumerable.Range(-8, 17) from z in Enumerable.Range(-14, 29)
                    where gen.SeamAt(seam, seam.X + x, seam.Y + y, seam.Z + z) == Glas.GoldVein
                    orderby x * x + y * y + z * z select new BlockPos(seam.X + x, seam.Y + y, seam.Z + z)).First();
        async Task Go(Vec3d at)
        {
            s.Client.SendChat(FormattableString.Invariant($"/tp {at.X} {at.Y} {at.Z}"));
            await Until(() => (s.Player.WorldPosition - at).Length < 2 && s.Client.World.HasChunk(at.ToBlockPos().Chunk) && s.Client.World.HasChunk(gold.Chunk), 40, "beim Quarzgang");
        }
        var eye = new Vec3d(gold.X + 0.5 + seam.Nx * 5, gold.Y - 1, gold.Z + 0.5 + seam.Nz * 5);
        await Go(eye);
        await Seconds(2);
        var room = new List<(BlockPos, ushort)>();
        for (int x = -9; x <= 9; x++)
        for (int z = -9; z <= 9; z++)
        for (int y = -2; y <= 3; y++)
        {
            double off = x * seam.Nx + z * seam.Nz, along = z * seam.Nx - x * seam.Nz;
            var p = gold.Offset(x, y, z);
            if (Math.Abs(along) > 5.5 || off > 7 || off < -4 || gen.SeamAt(seam, p.X, p.Y, p.Z) != BlockIds.Air) continue;
            // nur vor dem Gang räumen: liegt zwischen hier und der Kammer noch Quarz, bleibt der Fels stehen
            bool behind = Enumerable.Range(1, 14).Any(k => gen.SeamAt(seam, (int)Math.Round(p.X + seam.Nx * k * 0.6), p.Y, (int)Math.Round(p.Z + seam.Nz * k * 0.6)) != BlockIds.Air);
            if (!behind) room.Add((p, y == -2 ? BlockIds.Slate : BlockIds.Air));
        }
        server.SetBlocks([.. room]);
        await Seconds(1);
        foreach (int side in new[] { -3, 3 })
            server.SetBlocks((new BlockPos((int)Math.Floor(eye.X - seam.Nz * side - seam.Nx * 1.5), gold.Y - 1, (int)Math.Floor(eye.Z + seam.Nx * side - seam.Nz * 1.5)), BlockIds.Torch));
        await Go(eye);
        s.Player.Body.Yaw = MathF.Atan2((float)seam.Nx, (float)seam.Nz);
        s.Player.Body.Pitch = -0.05;
        await Seconds(2);
        Shot("glas_30_gang_in_der_tiefe");
        await Go(home + new Vec3d(0, 0.2, 0));
    }
}
