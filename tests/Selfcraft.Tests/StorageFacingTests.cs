using System.Linq;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

public static class StorageFacingTests
{
    private static readonly ushort[] Boxes = [BlockIds.Chest, BlockIds.InputChest, BlockIds.OutputChest, BlockIds.Trough];

    [Test]
    public static void ChestsAndTroughTurnAndStayWhatTheyAre()
    {
        foreach (ushort box in Boxes)
        {
            var kind = ContainerRules.KindOf(box);
            var seen = Enumerable.Range(0, 4).Select(f => MachineFacings.Make(box, f)).ToList();
            Assert.Equal(box, seen[0], "die alte Kennung bleibt die erste Richtung");
            Assert.Equal(4, seen.Distinct().Count(), "vier Richtungen, vier Kennungen");
            for (int f = 0; f < 4; f++)
            {
                ushort id = seen[f];
                var def = BlockRegistry.Get(id);
                Assert.True(Facings.Base(id) == box && Facings.Of(id) == f && def.Drop == box, $"{def.Key}: gehört zu seiner ersten Kennung");
                Assert.True(ContainerRules.KindOf(id) == kind && BlockRegistry.IsStorageNode(id) == BlockRegistry.IsStorageNode(box), $"{def.Key}: derselbe Behälter");
                Assert.True(ItemCatalog.Listed.Any(d => d.Id == id) == (f == 0), $"{def.Key}: in der Liste nur einmal");
                Assert.Equal(id, MachineFacings.Placed(box, f), "gesetzt nach dem Blick");
                Assert.True(Models.Block(id)!.Count == Models.Block(box)!.Count, $"{def.Key}: dasselbe Modell, nur gedreht");
            }
        }
    }

    [Test]
    public static void TheLockLooksAtThePlayerAndTheTroughLiesAcross()
    {
        // Das Schloss steht vorn am weitesten vor; wer nach f blickt, hat es auf der Seite gegen f
        for (int f = 0; f < 4; f++)
        {
            var model = Models.Block(MachineFacings.Make(BlockIds.Chest, f))!;
            var lockPlate = model.Single(b => System.Math.Abs(b.Y0 - 5.8f) < 0.1f && System.Math.Abs(b.Y1 - 9.4f) < 0.1f);
            var (dx, dz) = Facings.Dir(f);
            float toPlayer = -dx * ((lockPlate.X0 + lockPlate.X1) / 2 - 8) - dz * ((lockPlate.Z0 + lockPlate.Z1) / 2 - 8);
            Assert.True(toPlayer > 5, $"Blick {Facings.Name(f)}: das Schloss zeigt zum Spieler");
            var trough = BlockRegistry.Get(MachineFacings.Make(BlockIds.Trough, f)).Box;
            Assert.True(f % 2 == 0 ? trough.X1 - trough.X0 == 14 && trough.Z1 - trough.Z0 == 8 : trough.X1 - trough.X0 == 8 && trough.Z1 - trough.Z0 == 14, $"Trog {f}: quer zum Blick");
        }
    }
}
