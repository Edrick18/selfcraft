using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Gegenstände in einem tiefen Becken: Schweres geht unter, Leichtes schwimmt oben. Am Grund sind sie so hell wie der Boden, auf dem sie liegen; gemessen
/// wird an Würfeln aus demselben Stoff wie der Boden.
/// </summary>
public partial class Probe
{
    private async Task SunkItemsLook(GameSession s)
    {
        var server = s.Server!;
        var feet = await CleanGround(s);
        s.Hud.Visible = false;
        ushort[] floors = [BlockIds.Sand, BlockIds.Limestone, BlockIds.BrickWall, BlockIds.Granite];
        ItemStack[] things = [new(Metals.Ingot(Metal.Copper), 1), new(ItemIds.RawMeat, 1), new(ItemIds.FlintAxe, 1), new(ItemIds.StoneChunk, 5), new(ItemIds.Coal, 1), new(Metals.Ingot(Metal.Iron), 1)];
        ItemStack[] light = [new(BlockIds.Log, 1), new(ItemIds.Stick, 3), new(BlockIds.Planks, 1), new(ItemIds.Basket, 1), new(ItemIds.Leather, 1), new(ItemIds.Bread, 1)];
        foreach (int depth in new[] { 3, 9, 15 })
        {
            // ein Becken über dem Boden: Wände aus Granit, der Grund in vier Streifen, darüber Wasser
            const int half = 6;
            var at = feet.Offset(0, 0, -6);
            var blocks = new List<(BlockPos, ushort)>();
            for (int x = -half; x <= half; x++)
            for (int z = -half; z <= half; z++)
                for (int y = 0; y <= 17; y++)
                    blocks.Add((at.Offset(x, y, z), y > depth ? BlockIds.Air : Math.Max(Math.Abs(x), Math.Abs(z)) == half ? BlockIds.Granite
                        : y == 0 ? floors[Math.Clamp((x + 4) / 2, 0, 3)] : BlockIds.Water));
            server.SetBlocks([.. blocks]);
            await Until(() => s.Client.World.GetBlock(at.Offset(0, depth, 0)) == BlockIds.Water, 10, "das Becken ist voll");
            var ground = new Vec3d(at.X + 0.5, at.Y + 1, at.Z + 0.5);
            for (int i = 0; i < floors.Length; i++) server.DropItemForTest(ground + new Vec3d(-3 + 2 * i, depth - 0.7, 0), new ItemStack(floors[i], 1));
            for (int i = 0; i < things.Length; i++) server.DropItemForTest(ground + new Vec3d(-3.6 + 1.4 * i, Math.Min(depth - 0.7, 4), -1.8), things[i]);
            for (int i = 0; i < light.Length; i++) server.DropItemForTest(ground + new Vec3d(-3.6 + 1.4 * i, 0.3, -3.6), light[i]);
            int count = floors.Length + things.Length;
            int Lying(double from, double to) => s.Client.Entities.Values.Count(e => e.Kind == EntityKind.Item && e.Position.Y - ground.Y >= from && e.Position.Y - ground.Y < to);
            await Until(() => Lying(-0.2, 0.2) == count, 8 + depth, $"{count} schwere Stücke sind am Grund");
            await Until(() => Lying(depth - 0.6, depth + 0.4) == light.Length, 5, $"{light.Length} leichte Stücke schwimmen oben");
            await Still(s, ground + new Vec3d(0, depth + 2.2, 3.2), ground + new Vec3d(0, depth - 1, -2.6), 1);
            Shot($"grund_{depth:00}_oben");
            var eye = ground + new Vec3d(0, 0.35, 3.1);
            await Still(s, eye, ground + new Vec3d(0, -0.2, -0.9), 3.5);
            Shot($"grund_{depth:00}");
            var img = GetViewport().GetTexture().GetImage();
            foreach (ushort floor in floors)
            {
                if (s.Client.Entities.Values.FirstOrDefault(e => e.ItemId == floor) is not { } lying) { Fail($"{BlockRegistry.Get(floor).Name} liegt nicht da"); continue; }
                double item = Luma(img, OnScreen(s, lying.Position + new Vec3d(0, ItemMeshHigh, 0)), 5);
                double beside = (Luma(img, OnScreen(s, lying.Position + new Vec3d(-0.45, 0, 0.1)), 5) + Luma(img, OnScreen(s, lying.Position + new Vec3d(0.45, 0, 0.1)), 5)) / 2;
                Note($"  {depth} tief, {BlockRegistry.Get(floor).Name}: Gegenstand {item:0}, Boden daneben {beside:0}, Verhältnis {item / Math.Max(1, beside):0.00}");
                if (item < 0.65 * beside) Fail($"{depth} tief: {BlockRegistry.Get(floor).Name} am Grund ist zu dunkel ({item:0} neben {beside:0})");
                if (item > 1.7 * beside) Fail($"{depth} tief: {BlockRegistry.Get(floor).Name} am Grund ist zu hell ({item:0} neben {beside:0})");
            }
            await Closeup(s, () => (s.Renderer.ToLocal(ground + new Vec3d(-1.6, 1.1, 0.2)), s.Renderer.ToLocal(ground + new Vec3d(-1.2, 0.05, -1.8))), $"grund_{depth:00}_nah", 50, 0.4);
            server.ClearItemsForTest();
            // ein Stamm und ein Stein auf halber Höhe losgelassen: Der eine steigt, der andere sinkt
            if (depth == 3)
            {
                var mid = ground + new Vec3d(0, 1.3, -1);
                var watch = mid + new Vec3d(0, -0.1, 2.2);
                await Still(s, watch, mid, 0.5);
                server.DropItemForTest(mid + new Vec3d(-0.35, 0, 0), new ItemStack(BlockIds.Log, 1));
                server.DropItemForTest(mid + new Vec3d(0.35, 0, 0), new ItemStack(BlockIds.Granite, 1));
                await Until(() => s.Client.Entities.Values.Count(e => e.Kind == EntityKind.Item) == 2, 3, "Stamm und Stein im Wasser");
                await Still(s, watch, mid, 0.45);
                Shot("grund_03_steigt_sinkt_1");
                await Still(s, watch, mid, 2);
                Shot("grund_03_steigt_sinkt_2");
                double High(ushort id) => s.Client.Entities.Values.First(e => e.ItemId == id).Position.Y - ground.Y;
                Note($"  Stamm {High(BlockIds.Log):0.00}, Granit {High(BlockIds.Granite):0.00} über dem Grund");
                if (High(BlockIds.Log) < 2 || High(BlockIds.Granite) > 0.1) Fail("der Stamm schwimmt nicht oder der Stein sinkt nicht");
                server.ClearItemsForTest();
            }
            server.SetBlocks([.. blocks.Select(b => (b.Item1, BlockIds.Air))]);
            await Seconds(0.8);
        }
        s.Hud.Visible = true;
        server.SetBlocks([(feet.Offset(0, -1, 0), BlockIds.Planks)]);
        LookFrom(s, Spot(feet, 0, 0, 0), Spot(feet, 0, 1, -5));
        await Seconds(0.5);
    }

    /// <summary>So hoch über dem Boden ist die Oberseite eines liegenden Würfels.</summary>
    private const double ItemMeshHigh = 0.27;
}
