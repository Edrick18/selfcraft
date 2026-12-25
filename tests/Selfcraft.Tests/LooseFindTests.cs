using System.Collections.Generic;
using System.Linq;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Lose Funde am Boden: kleine Haufen, die aufliegen, im Block bleiben und je Stelle anders aussehen.</summary>
public static class LooseFindTests
{
    [Test]
    public static void LooseFindsLieOnTheGroundAndDiffer()
    {
        foreach (ushort id in new[] { BlockIds.LooseStones, BlockIds.LooseFlint, BlockIds.LooseCopper, BlockIds.LooseTin, BlockIds.LooseIron, BlockIds.LooseSticks }.Concat(Rocks.All.Skip(1).Select(Rocks.LooseOf)))
        {
            string name = BlockRegistry.Get(id).Name;
            var shapes = new HashSet<string>();
            for (int variant = 0; variant < Models.LooseVariants; variant++)
            {
                var boxes = Models.Loose(id, variant);
                Assert.True(boxes.Count >= 4, $"{name} {variant}: mehrere Stücke ({boxes.Count})");
                var (x0, y0, z0, x1, y1, z1) = Models.Bounds(boxes);
                Assert.True(x0 > -0.15f && z0 > -0.15f && x1 < 1.15f && z1 < 1.15f, $"{name} {variant}: bleibt auf seinem Feld ({x0:0.00} bis {x1:0.00}, {z0:0.00} bis {z1:0.00})");
                Assert.True(y0 is < 0.02f and > -0.2f && y1 < 0.4f, $"{name} {variant}: liegt flach auf dem Boden ({y0:0.00} bis {y1:0.00})");
                // jedes Stück berührt den Boden, nichts schwebt (Stöcke liegen übereinander)
                if (id != BlockIds.LooseSticks)
                    foreach (var box in boxes)
                        Assert.True(Models.Bounds([box]).Y0 < 0.03f, $"{name} {variant}: ein Stück schwebt");
                shapes.Add(string.Join("|", boxes.Select(b => $"{b.X0:0.0},{b.Z0:0.0},{b.RotY:0}")));
            }
            Assert.Equal(Models.LooseVariants, shapes.Count, name + ": jeder Haufen anders");
        }
    }
}
