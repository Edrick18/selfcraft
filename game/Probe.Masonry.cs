using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Paket Masonry: alle Mauern je Gestein gebaut, aus der Nähe, im Gepäck und in der Hand. Bilder in <c>mauer_*.png</c>.</summary>
public sealed partial class Probe
{
    private async Task MasonryLook(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        var feet = await BuildingSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        var built = new List<BlockPos>();
        async Task Put(Dictionary<BlockPos, ushort> blocks, string what)
        {
            // erst das vorige Bild abräumen
            server.SetBlocks([.. built.Where(p => !blocks.ContainsKey(p)).Select(p => (p, BlockIds.Air)), .. blocks.Select(p => (p.Key, p.Value))]);
            built = [.. blocks.Keys];
            await Until(() => blocks.All(p => s.Client.World.GetBlock(p.Key) == p.Value), 12, what);
            await Seconds(1.5);
        }
        // Tafeln von 3 × 3 Blöcken, je Reihe sieben nebeneinander
        Dictionary<BlockPos, ushort> Panels(IReadOnlyList<ushort> ids, int columns = 7)
        {
            var b = new Dictionary<BlockPos, ushort>();
            for (int i = 0; i < ids.Count; i++)
                for (int x = 0; x < 3; x++)
                for (int y = 0; y < 3; y++) b[P(-columns * 2 + i % columns * 4 + x, (2 - i / columns) * 4 + y, -10)] = ids[i];
            return b;
        }
        s.Hud.Visible = false;

        // ---------------- Trockenmauern, Bruchstein, Pflaster ----------------
        ushort[] dry = [BlockIds.DryStoneWall, .. StoneWalls.DryRocks.Select(StoneWalls.Dry)];
        await Put(Panels(dry), "Trockenmauern stehen");
        await HighShot(s, "mauer_01_trocken", V(-1, 5, 6), V(-1, 6.5, -10), 1.5);
        await Put(Panels([.. StoneWalls.CobbleRocks.Select(StoneWalls.Cobble)]), "Bruchstein steht");
        await HighShot(s, "mauer_02_bruchstein", V(-0.5, 5, 7), V(-0.5, 6, -10), 1.5);
        await Put(Panels([.. StoneWalls.FanRocks.Select(StoneWalls.Fan)]), "Fächerpflaster steht");
        await HighShot(s, "mauer_03_faecher", V(-0.5, 5, 7), V(-0.5, 6, -10), 1.5);

        // ---------------- Alte Mauern: rissig, verwittert, stumpf; je sieben Gesteine ----------------
        for (int half = 0; half < 2; half++)
        {
            var rocks = Enumerable.Range(half * 7, 7).ToArray();
            ushort[] old = [.. rocks.Select(StoneWalls.Cracked), .. rocks.Select(StoneWalls.Aged), .. rocks.Select(StoneWalls.AgedPolished)];
            await Put(Panels(old), "alte Mauern stehen");
            await HighShot(s, $"mauer_04_alt_{half}", V(-0.5, 5, 7), V(-0.5, 6, -10), 1.5);
        }

        // ---------------- Böden: Rautenfliesen, buntes Pflaster, dazu Bruchstein ----------------
        var floor = new Dictionary<BlockPos, ushort>();
        for (int i = 0; i < StoneWalls.Diamonds; i++)
            for (int x = 0; x < 4; x++)
            for (int z = 0; z < 4; z++) floor[P(-9 + i * 5 + x, -1, -8 + z)] = StoneWalls.Diamond(i);
        ushort[] paving = [StoneWalls.Fan(1), StoneWalls.Fan(StoneWalls.Mixed), StoneWalls.Cobble(4), StoneWalls.Fan(3)];
        for (int i = 0; i < paving.Length; i++)
            for (int x = 0; x < 4; x++)
            for (int z = 0; z < 4; z++) floor[P(-9 + i * 5 + x, -1, -3 + z)] = paving[i];
        for (int i = 0; i < StoneWalls.Diamonds; i++)
            for (int x = 0; x < 3; x++)
            for (int y = 0; y < 3; y++) floor[P(-8 + i * 4 + x, y, -11)] = StoneWalls.Diamond(i);
        server.SetBlocks([.. built.Select(p => (p, BlockIds.Air))]);
        built = [];
        server.SetBlocks([.. floor.Select(p => (p.Key, p.Value))]);
        await Until(() => floor.All(p => s.Client.World.GetBlock(p.Key) == p.Value), 12, "Böden liegen");
        await Seconds(1.5);
        await HighShot(s, "mauer_05_boeden", V(0, 6, 4), V(0, -0.5, -5), 1.5);
        await BuildingShot(s, "mauer_06_fliesen_nah", V(-4.5, 0, -2.6), V(-4.5, 0.2, -9), 1.5);
        server.SetBlocks([.. floor.Keys.Select(p => (p, p.Y == feet.Y - 1 ? Soil.Grass(2) : BlockIds.Air))]);

        // ---------------- Steinzäune ----------------
        var fences = new Dictionary<BlockPos, ushort>();
        ushort[] posts = [BlockIds.StoneFence, .. StoneWalls.Fences];
        for (int i = 0; i < posts.Length; i++)
        {
            int x = -13 + i % 7 * 4, z = -10 + i / 7 * 4;
            foreach (var (dx, dy, dz) in new[] { (0, 0, 0), (1, 0, 0), (2, 0, 0), (2, 0, 1), (0, 1, 0) }) fences[P(x + dx, dy, z + dz)] = posts[i];
        }
        await Put(fences, "Steinzäune stehen");
        await HighShot(s, "mauer_07_zaeune", V(-0.5, 7, 6), V(-0.5, 0, -6), 1.5);
        await HighShot(s, "mauer_08_zaeune_links", V(-7, 2.5, 3), V(-7, 0, -5), 1.5);
        await HighShot(s, "mauer_09_zaeune_rechts", V(6, 2.5, 3), V(6, 0, -5), 1.5);

        // Gemischte Reihe: Zäune aller Gesteine verbinden sich, unten durchgehend, oben Lücken
        var line = new Dictionary<BlockPos, ushort>();
        for (int i = 0; i < 9; i++)
        {
            line[P(-4 + i, 0, -4)] = posts[i * 2 % posts.Length];
            if (i is 1 or 2 or 3 or 6) line[P(-4 + i, 1, -4)] = posts[(i * 2 + 5) % posts.Length];
        }
        for (int k = 1; k <= 3; k++) line[P(-4, 0, -4 - k)] = StoneWalls.Fence(4);
        line[P(5, 0, -4)] = StoneWalls.Dry(1);
        line[P(5, 1, -4)] = StoneWalls.Dry(1);
        await Put(line, "gemischter Zaun steht");
        await BuildingShot(s, "mauer_10_gemischt", V(0.5, 0.4, 0.5), V(0.5, 0.6, -4), 1.5);

        // ---------------- Aus der Nähe ----------------
        ushort[] near =
        [
            StoneWalls.Dry(1), StoneWalls.Dry(4), StoneWalls.Dry(10), StoneWalls.Cobble(5), StoneWalls.Cobble(20), StoneWalls.Cracked(3),
            StoneWalls.Aged(2), StoneWalls.AgedPolished(7), StoneWalls.Fan(StoneWalls.Mixed), StoneWalls.Diamond(StoneWalls.DiamondDark),
        ];
        for (int i = 0; i < near.Length; i += 2)
        {
            var b = new Dictionary<BlockPos, ushort>();
            for (int k = 0; k < 2; k++)
                for (int x = 0; x < 2; x++)
                for (int y = 0; y < 3; y++) b[P(-2 + k * 2 + x, y, -5)] = near[i + k];
            await Put(b, "Nahbild");
            await BuildingShot(s, $"mauer_11_nah_{i / 2}", V(-0.5, 0, -1.6), V(-0.5, 1.4, -4.5), 1.0);
        }
        var one = new Dictionary<BlockPos, ushort> { [P(-1, 0, -4)] = StoneWalls.Fence(1), [P(0, 0, -4)] = StoneWalls.Fence(4), [P(1, 0, -4)] = StoneWalls.Fence(3), [P(1, 0, -5)] = StoneWalls.Fence(3) };
        await Put(one, "Zaun aus der Nähe");
        await BuildingShot(s, "mauer_12_zaun_nah", V(-1.6, 0, -2.0), V(0.3, 0.4, -4), 1.0);
        server.SetBlocks([.. built.Select(p => (p, BlockIds.Air))]);
        built = [];

        // ---------------- Gepäck ----------------
        for (int i = 0; i < Inventory.BagSlots; i++) server.WearBagForTest("Probe", i, ItemIds.SyntheticPack);
        await Until(() => s.Client.Inventory.Size > Inventory.FirstContent + 20, 5, "vier Rucksäcke");
        ushort[] all = [.. StoneWalls.All];
        int room = Inventory.HotbarSize + s.Client.Inventory.Size - Inventory.FirstContent;
        s.Hud.Visible = true;
        for (int page = 0; page * room < all.Length; page++)
        {
            var part = all.Skip(page * room).Take(room).ToArray();
            for (int i = 0; i < room; i++)
                server.SetSlotForTest("Probe", i < Inventory.HotbarSize ? i : Inventory.FirstContent + i - Inventory.HotbarSize, i < part.Length ? new ItemStack(part[i], 3) : ItemStack.Empty);
            await Seconds(1);
            s.SetInventoryOpen(true);
            await Seconds(1.5);
            Shot($"mauer_13_gepaeck_{page}");
            s.SetInventoryOpen(false);
        }
        server.ClearInventoryForTest("Probe");

        // ---------------- In der Hand ----------------
        s.Player.Teleport(V(0, 0, 0));
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = -0.15;
        ushort[] held = [StoneWalls.Dry(1), StoneWalls.Fence(4), StoneWalls.Cobble(3), StoneWalls.Fan(StoneWalls.Mixed), StoneWalls.Diamond(StoneWalls.DiamondLight), StoneWalls.Aged(2)];
        for (int i = 0; i < held.Length; i++)
        {
            server.SetSlotForTest("Probe", 0, new ItemStack(held[i], 1));
            await Until(() => s.Client.Inventory[0].Id == held[i], 3, "im Fach");
            s.Client.SelectSlot(0);
            await Seconds(0.8);
            Shot($"mauer_14_hand_{i}");
        }
        server.ClearInventoryForTest("Probe");
    }
}
