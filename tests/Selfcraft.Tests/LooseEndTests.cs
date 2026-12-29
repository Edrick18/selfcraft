using Selfcraft.Core.Maps;
using System.IO.Compression;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Spinnennetz beim Bauen, Vitrinen ohne Boden und Wandschmuck an behauenen Wänden.</summary>
public static class LooseEndTests
{
    [Test]
    public static void MapsExploredBeforeStillLoad()
    {
        // Kartenkachel im alten Format „CSK1“: Schnee in Bit 15 der Kennung
        int n = MapTile.Size * MapTile.Size;
        var low = new byte[n];
        var high = new byte[n];
        var tops = new byte[n];
        var under = new byte[n];
        ushort snowy = (ushort)(BlockIds.Stone | 0x8000);
        (low[0], high[0], tops[0]) = ((byte)snowy, (byte)(snowy >> 8), 70);
        (low[1], high[1]) = ((byte)BlockIds.Sand, (byte)(BlockIds.Sand >> 8));

        static byte[] Zip(params byte[][] parts)
        {
            using var ms = new MemoryStream();
            using (var z = new ZLibStream(ms, CompressionLevel.Fastest, leaveOpen: true))
                foreach (var part in parts) z.Write(part);
            return ms.ToArray();
        }

        var explored = BitConverter.GetBytes(1UL);
        var head = Zip(explored, new byte[MapOverview.Bytes]);
        using var file = new MemoryStream();
        file.Write(BitConverter.GetBytes(0x314B5343u));
        file.Write(BitConverter.GetBytes(head.Length));
        file.Write(head);
        file.Write(Zip(explored, new byte[MapTile.Chunks * MapTile.Chunks * 8], low, high, tops, under));
        file.Position = 0;

        var tile = MapTile.Deserialize(0, 0, file);
        Assert.True(tile.At(0, 0) is { } first && first.Block == (BlockIds.Stone | MapGround.Snowy) && first.Top == 70, "verschneiter Stein bleibt verschneiter Stein");
        Assert.True(tile.At(1, 0) is { } second && second.Block == BlockIds.Sand && second.Top == 70, "daneben Sand ohne Schnee");
    }

    [Test]
    public static void ACobwebIsNotBuiltOver()
    {
        Assert.True(!BlockRegistry.GivesWay(JoineryIds.Cobweb), "wie in Vintage Story nicht überbaubar");
        using var g = new BagServerTests.Game();
        g.Fresh();
        var web = g.Feet.Offset(2, 0, 0);
        g.Server.SetBlocks([(web, JoineryIds.Cobweb)]);
        g.Wait(() => g.Block(web) == JoineryIds.Cobweb, "das Netz hängt");
        g.Set(0, new ItemStack(BlockIds.Planks, 2));
        g.A.SelectSlot(0);
        g.A.RequestPlace(web);
        g.Idle();
        Assert.True(g.Block(web) == JoineryIds.Cobweb && g.A.Inventory[0].Count == 2, "das Netz bleibt, die Bretter auch");
        g.A.RequestPlace(web.Offset(1, 0, 0));
        g.Wait(() => g.Block(web.Offset(1, 0, 0)) == BlockIds.Planks, "daneben geht es");

        // Auch die obere Hälfte einer Tür verschluckt kein Netz
        var high = g.Feet.Offset(-2, 1, 0);
        var low = high.Offset(0, -1, 0);
        g.Server.SetBlocks([(high, JoineryIds.Cobweb)]);
        g.Wait(() => g.Block(high) == JoineryIds.Cobweb, "ein Netz in Kopfhöhe");
        g.Set(0, new ItemStack(BlockIds.WoodDoor, 1));
        g.A.RequestPlace(low);
        g.Idle();
        Assert.True(g.Block(low) == BlockIds.Air && g.Block(high) == JoineryIds.Cobweb, "keine Tür, das Netz bleibt");
    }

    [Test]
    public static void DisplayCasesNeedGroundAndGiveBackWhatTheyShowed()
    {
        foreach (ushort box in new[] { Shelves.Showcase, JoineryIds.TallCase })
        {
            using var g = new BagServerTests.Game();
            g.Fresh();
            var post = g.Feet.Offset(2, 0, 0);
            var on = post.Offset(0, 1, 0);
            var wall = g.Feet.Offset(2, 1, 3);
            var air = g.Feet.Offset(2, 1, 2);
            g.Server.SetBlocks([(post, BlockIds.Planks), (wall, BlockIds.Planks)]);
            g.Wait(() => g.Block(post) == BlockIds.Planks && g.Block(wall) == BlockIds.Planks, "Pfosten und Wand");

            g.Set(0, new ItemStack(box, 1));
            g.A.SelectSlot(0);
            g.A.RequestPlace(air);
            g.Idle();
            Assert.Equal(BlockIds.Air, g.Block(air), "ohne Boden nicht");

            g.A.RequestPlace(on);
            g.Wait(() => Shelves.IsGlassCase(g.Block(on)), "steht auf dem Pfosten");
            g.Set(0, new ItemStack(ItemIds.Antler, 1));
            g.A.UseBlock(on, false);
            g.Wait(() => g.Server.ContainerSlotsForTest(on).Any(s => s.Id == ItemIds.Antler), "ein Geweih steht darin");

            g.A.RequestBreak(post);
            g.Wait(() => g.Block(on) == BlockIds.Air, "ohne Boden springt sie ab");
            g.Wait(() => g.Everywhere(box) == 1 && g.Everywhere(ItemIds.Antler) == 1, "Vitrine und Geweih");
        }
    }

    [Test]
    public static void WallDecorStaysOnAWholeFaceAndFallsWhenThatFaceIsCut()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        ushort rack = Enumerable.Range(0, 4).Select(i => (ushort)(Stowage.MoldRack + i)).First(id => Stowage.Facing(id) == 0);
        (ushort Block, ushort Item)[] decor =
        [
            (TimberworkPack.CoverId(0, 0), TimberworkPack.ItemOf(TimberworkPack.CoverId(0, 0))),
            (TimberworkPack.BannerId(0, 2), TimberworkPack.ItemOf(TimberworkPack.BannerId(0, 2))),
            (TrophyIds.MountOf(2), TrophyIds.MountOf(2)),
            (rack, Stowage.MoldRack),
        ];
        ushort chisel = Chisels.Of(Metal.Copper), hammer = Metals.Tool(Metal.Copper, MetalTool.Hammer);
        g.Set(0, new ItemStack(chisel, 1));
        g.Set(1, new ItemStack(hammer, 1));
        g.A.SelectSlot(1);
        g.Idle(100);
        g.A.SwapHands();
        g.Wait(() => g.A.OffHand.Id == hammer, "Hammer in der Nebenhand");
        g.A.SelectSlot(0);

        for (int i = 0; i < decor.Length; i++)
        {
            var wall = g.Feet.Offset(i - 1, 0, -2);
            var at = wall.Offset(0, 0, 1);
            var (block, item) = decor[i];
            string name = BlockRegistry.Get(block).Name;
            g.Server.SetBlocks([(wall, BlockIds.Planks), (at, block)]);
            g.Wait(() => g.Block(at) == block, $"{name} hängt");

            g.A.Chisel(wall, 8, 8, 0, 1); // Rückseite
            g.Wait(() => g.Block(wall) == Chiseled.Of(BlockIds.Planks), $"{name}: Wand behauen");
            g.Idle();
            Assert.Equal(block, g.Block(at), $"{name} bleibt an der ganzen Seite");

            g.A.Chisel(wall, 8, 8, 15, 1); // die Seite, an der es hängt
            g.Wait(() => g.Block(at) == BlockIds.Air, $"{name} fällt");
            g.Wait(() => g.Everywhere(item) == 1, $"{name} kommt zurück");
        }
    }
}
