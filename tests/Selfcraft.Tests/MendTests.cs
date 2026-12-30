using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Behobene Mängel: glühende Haufen am Boden, Geweihhalterungen aus Holz, die Knie des Mitfahrers unter dem Rand der Lore.</summary>
public static class MendTests
{
    private static HashSet<int> Tiles(MeshData m) => [.. m.Layers.Select(l => (int)l)];

    private static ItemStack Hot(ushort id, int count, double t) => Heat.With(new ItemStack(id, count), t);

    // ---------------- Glut ----------------

    [Test]
    public static void HotHeapsGlowLikeTheSinglePiece()
    {
        ushort iron = Metals.Ingot(Metal.Iron);
        foreach (var (t, step) in new[] { (20.0, 0), (440, 0), (520, 1), (700, 2), (850, 3), (1000, 4), (1200, 5) })
            foreach (int count in (int[])[1, 5, 12])
            {
                ItemStack[] goods = [Hot(iron, count, t)];
                Assert.True(GroundPiles.IsHeap(goods), "Barren liegen als Haufen");
                var m = new MeshData();
                Models.EmitGoods(m, goods, 1, 0, null, GroundPiles.BlockFor(goods));
                var seen = Tiles(m);
                Assert.True(seen.Count > 0, "der Haufen hat eine Form");
                if (step == 0) Assert.True(!seen.Any(Models.QuenchGlows), $"{count} Barren mit {t} °C glühen nicht");
                else Assert.True(seen.SetEquals([Models.GlowTile(step)]), $"{count} Barren mit {t} °C glühen in Stufe {step}: {string.Join(" ", seen)}");
            }
    }

    [Test]
    public static void OthersSeeALaidDownHeapCool()
    {
        using var server = new GameServer(new ServerOptions
        {
            WorldDirectory = MechanicsTests.TempDir(), WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback, ViewDistance = 2, SpawnCreatures = false,
        });
        server.Start();
        using var anna = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
        var pos = anna.StartPosition.ToBlockPos().Offset(2, 0, 0);
        void Wait(Func<bool> condition, string what) => Assert.Eventually(condition, () => anna.Poll(_ => { }), what, 40000);
        Wait(() => anna.World.HasChunk(pos.Chunk) && anna.Stats is not null, "Chunk");
        ItemStack[] goods = [Hot(Metals.Ingot(Metal.Iron), 8, 830)];
        ushort block = GroundPiles.BlockFor(goods);
        server.SetBlocks((pos.Offset(0, -1, 0), BlockIds.Granite), (pos, block));
        Wait(() => anna.World.GetBlock(pos) == block, "der Platz steht");
        server.PutInContainerForTest(pos, 0, goods[0]);
        int Glow() => anna.Displays.TryGetValue(pos, out var on) && on.Length > 0 ? Hardening.SplitLook(Hardening.Look(on[0])).Glow : -1;
        Wait(() => Glow() == 3, "der Haufen glüht orange");
        Wait(() => Glow() == 2, "und kühlt ab");
    }

    // ---------------- Geweihhalterung ----------------

    [Test]
    public static void MountsAreWoodAllOverWithAMetalPlateBehind()
    {
        for (int shape = 0; shape < TrophyIds.Shapes; shape++)
        {
            // Was in jedem Holz dieselbe Kachel hat, ist kein Holz: Metall, und früher das Leder
            var oak = Models.Block(TrophyIds.MountOf(shape))!;
            for (int wood = 1; wood < WoodVariants.AllWoods; wood++)
            {
                ushort id = WoodVariants.In(TrophyIds.MountOf(shape), wood);
                var boxes = Models.Block(id)!;
                string name = BlockRegistry.Get(id).Name;
                Assert.Equal(oak.Count, boxes.Count, name);
                bool Wooden(int k) => boxes[k].Tile != oak[k].Tile;
                // was man von vorn in der Fläche sieht: das vorderste Stück an jeder Stelle, abseits des Nagels in der Mitte
                foreach (var (x, y) in ((float, float)[])[(6, 9.5f), (10, 9.5f), (6.3f, 7), (9.7f, 7), (8, 10.2f), (8, 5.6f)])
                {
                    int front = Enumerable.Range(0, boxes.Count).Where(k => boxes[k] is var b && b.X0 <= x && b.X1 >= x && b.Y0 <= y && b.Y1 >= y).MaxBy(k => boxes[k].Z1);
                    Assert.True(Wooden(front) && boxes[front].Z1 is > 1 and < 1.9f, $"{name}: Holz bei {x}/{y}, davor Platz für das Geweih");
                }
                var metal = Enumerable.Range(0, boxes.Count).Where(k => !Wooden(k)).Select(k => boxes[k]).ToList();
                Assert.True(metal.Any(b => b.Z0 < 0.1f && b.X1 - b.X0 > 8), $"{name}: hinten eine Platte aus Metall");
                Assert.True(metal.Any(b => b.Z1 > 1.5f && b.X0 > 7 && b.X1 < 9 && b.Y0 > 7 && b.Y1 < 9), $"{name}: der Nagel in der Mitte");
            }
        }
    }

    // ---------------- Lore ----------------

    [Test]
    public static void KneesStayBelowTheRimOfTheCart()
    {
        // Maße der breiteren Figur (PlayerModel.Boat.cs, PlayerModel.Shapes.cs): Oberschenkel, Unterschenkel, Hüfte, halbe Tiefe des Beins, Fuß
        const float thigh = 0.36f, shin = 0.4f, hipX = 0.13f, deep = 0.1225f, toes = 0.1735f, wide = 0.0905f;
        var pose = SitMotion.Tub(new SeatDef(3, 0, 1));
        var seat = Wagons.Cart.Seat;
        float rim = Models.CartFrame.Max(b => b.Y1) / 16, floor = Models.CartFloor / 16;
        foreach (var foot in new[] { pose.FootRight, pose.FootLeft })
        {
            float dy = pose.HipHeight - foot.Y, dz = -foot.Z, far = MathF.Sqrt(dy * dy + dz * dz);
            Assert.True(far < thigh + shin, "das Bein reicht bis auf den Boden");
            float along = (thigh * thigh - shin * shin + far * far) / (2 * far), aside = MathF.Sqrt(thigh * thigh - along * along);
            float knee = pose.HipHeight - dy * along / far + dz / far * aside, ahead = dz * along / far + dy / far * aside;
            Assert.True(seat.Y + knee < rim + 0.02, $"das Knie ragt nicht über den Rand ({seat.Y + knee:0.00} von {rim:0.00})");
            Assert.True(seat.Z - ahead - deep > -5.8 / 16, "und bleibt in der Wanne");
            Assert.True(seat.Y + foot.Y - floor is > 0.03 and < 0.1, "der Fuß steht schräg auf dem Boden der Wanne und sticht nicht hindurch");
            // so weit ist die Wanne in dieser Höhe innen (Models.Wagons.cs: unten 3,3 und oben 5,5 Pixel, das Blech 0,6)
            double height = (seat.Y + foot.Y) * 16, inside = (3.3 + (height - 6.7) / 7.1 * 2.2 - 0.62) / 16, outer = hipX + wide + MathF.Sin(pose.Splay) * dz;
            Assert.True(outer < inside && hipX - wide + MathF.Sin(pose.Splay) * dz > -0.005, $"der Fuß steckt nicht in der Seitenwand ({outer * 16:0.0} von {inside * 16:0.0} Pixeln), und die Füße nicht ineinander");
            Assert.True(seat.Z + foot.Z - toes > -5.8 / 16, "die Zehen bleiben hinter der vorderen Wand");
        }
    }
}
