using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Bauen und Deko, Teil Stein: Travertin und Tuff gebaut und in der echten Welt, die Metallblöcke, die Symbole im Gepäck.</summary>
public partial class Probe
{
    /// <summary>Bilder in <c>stein_*.png</c>.</summary>
    private async Task StoneLook(GameSession s)
    {
        var server = s.Server!;
        var home = s.Player.WorldPosition;
        s.SetInventoryOpen(false);
        var feet = await BuildingSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        async Task Put(Dictionary<BlockPos, ushort> blocks, string what)
        {
            server.SetBlocks([.. blocks.Select(p => (p.Key, p.Value))]);
            await Until(() => blocks.All(p => At(p.Key) == p.Value), 12, what);
            await Seconds(1.5);
        }

        // je Gestein von links: roh, poliert, Quader; davor Treppe, Halbblock, Findlinge, Geröll, lose Steine
        var b = new Dictionary<BlockPos, ushort>();
        for (int i = 0; i < StoneRocks.Count; i++)
        {
            int left = -8 + i * 9, rock = Rocks.Grouped + i;
            ushort[] walls = [StoneRocks.Rock(i), Masonry.Polished(rock), Masonry.Ashlar(rock)];
            for (int w = 0; w < 3; w++)
                for (int x = 0; x < 2; x++)
                    for (int y = 0; y < 4; y++) b[P(left + w * 3 + x, y, -9)] = walls[w];
            int stairs = Array.FindIndex(Shapes.Materials, m => m.Block == Masonry.Ashlar(rock)), slabs = Array.FindIndex(Shapes.Materials, m => m.Block == Masonry.Polished(rock));
            b[P(left, 0, -7)] = Shapes.Stair(stairs);
            b[P(left + 1, 0, -7)] = Shapes.Slab(slabs);
            b[P(left + 3, 0, -6)] = BlockIds.ErraticOf(StoneRocks.Rock(i), false);
            b[P(left + 4, 0, -6)] = BlockIds.ErraticOf(StoneRocks.Rock(i), true);
            b[P(left + 6, 0, -6)] = BlockIds.RubbleOf(StoneRocks.Rock(i));
            b[P(left + 1, 0, -5)] = Rocks.LooseOf(StoneRocks.Rock(i));
            b[P(left + 3, 0, -4)] = Chiseled.Of(StoneRocks.Rock(i)); // vorn: die drei gemeißelten und die beiden Schornsteine
            b[P(left + 4, 0, -4)] = Chiseled.Of(Masonry.Polished(rock));
            b[P(left + 5, 0, -4)] = Chiseled.Of(Masonry.Ashlar(rock));
            b[P(left + 6, 0, -4)] = Shapes.Chimney(stairs);
            b[P(left + 7, 0, -4)] = Shapes.Chimney(slabs);
        }
        await Put(b, "Travertin und Tuff stehen");
        await BuildingShot(s, "stein_01_beide", V(0, 1, 0), V(0, 1.6, -9), 2);
        await BuildingShot(s, "stein_02_travertin", V(-4.5, 0.6, -3.5), V(-4.5, 1.2, -9), 1.5);
        await BuildingShot(s, "stein_03_tuff", V(4.5, 0.6, -3.5), V(4.5, 1.2, -9), 1.5);
        await BuildingShot(s, "stein_04a_gemeisselt", V(6, 0.6, 0.5), V(6, 0.4, -4), 1.5);
        await BuildingShot(s, "stein_04_lose", V(-4, 0.4, -2.6), V(-4, 0, -6), 1.5);

        // Metallblöcke: hinten genietet (neun und acht übereinander), vorn glatt
        b.Clear();
        for (int x = -10; x <= 10; x++)
        for (int y = 0; y < 5; y++)
        for (int z = -9; z <= -5; z++) b[P(x, y, z)] = BlockIds.Air;
        for (int i = 0; i < StoneMetals.Riveted.Length; i++)
            b[P(-8 + i % 9 * 2, 1 + (i / 9) * 2, -8)] = StoneMetals.RivetedOf(StoneMetals.Riveted[i].Metal);
        for (int i = 0; i < StoneMetals.Plain.Length; i++)
            b[P(-8 + i * 2, 0, -6)] = StoneMetals.PlainOf(StoneMetals.Plain[i].Metal);
        await Put(b, "Metallblöcke stehen");
        await BuildingShot(s, "stein_05_metalle", V(0, 1, 0), V(0, 1.2, -8), 2);
        await BuildingShot(s, "stein_06_metalle_links", V(-5, 0.8, -3), V(-5, 1.4, -8), 1.5);
        await BuildingShot(s, "stein_07_metalle_rechts", V(5, 0.8, -3), V(5, 1.4, -8), 1.5);

        // Symbole im Gepäck
        s.Player.Teleport(V(0, 0, 0));
        ushort[] items =
        [
            StoneRocks.Travertine, StoneRocks.Polished(0), StoneRocks.Ashlar(0), StoneRocks.Tuff, StoneRocks.Polished(1), StoneRocks.Ashlar(1),
            .. StoneMetals.Riveted.Select(r => StoneMetals.RivetedOf(r.Metal)), .. StoneMetals.Plain.Select(p => StoneMetals.PlainOf(p.Metal)),
        ];
        for (int i = 0; i < items.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(items[i], 3));
        await Seconds(1);
        s.SetInventoryOpen(true);
        await Seconds(2);
        Shot("stein_08_gepaeck");
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");

        // Echte Welt: die nächste Linse je Gestein an trockenem Land, davor eine Grube
        var gen = server.Generator;
        int hx = (int)home.X, hz = (int)home.Z;
        foreach (var (tuff, name) in new[] { (false, "travertin"), (true, "tuff") })
        {
            ushort stone = StoneRocks.Rock(tuff ? 1 : 0);
            var lens = gen.StoneLensesNear(hx, hz, 4000).Where(l => l.Kind == (tuff ? 2 : 0) && l.Offset == 0 && l.Radius > 12 && l.Thickness >= 3)
                .OrderBy(l => Math.Abs(l.X - hx) + Math.Abs(l.Z - hz))
                .FirstOrDefault(l => gen.SurfaceHeight(l.X, l.Z) is var h && h > WorldConstants.SeaLevel + 2
                    && StoneTop(gen, l.X, h, l.Z, stone) > 0 && StoneDry(gen, l.X, h, l.Z));
            if (lens.Radius == 0) { Fail($"Stein: keine Linse {name}"); continue; }
            int top = gen.SurfaceHeight(lens.X, lens.Z), seam = StoneTop(gen, lens.X, top, lens.Z, stone); // Grube bis in die Linse
            var spot = new Viewpoint(new BlockPos(lens.X, gen.SurfaceHeight(lens.X, lens.Z + 8) + 1, lens.Z + 8), 0, -0.3);
            if (!await TravelTo(s, spot, $"Linse {name}", $"stein_09_{name}_ort")) continue;
            b.Clear();
            for (int x = -5; x <= 5; x++)
            for (int z = -5; z <= 5; z++)
            for (int y = seam + 1; y <= top + 12; y++) b[new BlockPos(lens.X + x, y, lens.Z + z)] = BlockIds.Air;
            await Put(b, $"Grube {name}");
            await BuildingShot(s, $"stein_10_{name}_grube", new Vec3d(lens.X + 0.5, seam + 3, lens.Z + 5.5), new Vec3d(lens.X + 0.5, seam + 1, lens.Z - 4), 3);
        }
        s.Client.SendChat($"/tp {home.X} {home.Y + 0.2} {home.Z}".Replace(',', '.'));
        await Seconds(2);
    }

    /// <summary>Steht rund um die Stelle kein Wasser über dem Boden? Sonst liefe die Grube voll.</summary>
    private static bool StoneDry(Selfcraft.Core.Gen.TerrainGenerator gen, int x, int y, int z)
    {
        for (int dx = -10; dx <= 10; dx += 5)
        for (int dz = -10; dz <= 10; dz += 5)
        {
            var at = new BlockPos(x + dx, gen.SurfaceHeight(x + dx, z + dz) + 1, z + dz);
            var chunk = gen.Generate(new ChunkPos(at.X >> 5, at.Y >> 5, at.Z >> 5));
            if (BlockRegistry.IsLiquid(chunk.Get(at.X & 31, at.Y & 31, at.Z & 31))) return false;
        }
        return true;
    }

    /// <summary>Oberster Block des Gesteins in dieser Säule, bis zwanzig Blöcke unter dem Boden, sonst 0.</summary>
    private static int StoneTop(Selfcraft.Core.Gen.TerrainGenerator gen, int x, int surface, int z, ushort stone)
    {
        for (int y = surface; y > surface - 20; y--)
            if (gen.Generate(new ChunkPos(x >> 5, y >> 5, z >> 5)).Get(x & 31, y & 31, z & 31) == stone) return y;
        return 0;
    }
}
