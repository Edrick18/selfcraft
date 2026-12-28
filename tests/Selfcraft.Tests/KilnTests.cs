using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Der Bienenkorbofen wie in Vintage Story: Grundriss, Farbtöne je Ton und offene Klappen, ein Brand auf dem Server.</summary>
public static class KilnTests
{
    [Test]
    public static void TheKilnIsBuiltAndColorsLikeInVintageStory()
    {
        // door-kiln.json: 55 Mauern, neun Roste, drei Klappen, die Tür aus zwei Hälften
        Assert.Equal(55, BeehiveKiln.WallCount, "Mauern");
        int[] perLayer = Enumerable.Range(-1, 6).Select(y => BeehiveKiln.Layout.Count(c => c.Y == y && c.What == BeehiveKiln.Cell.Wall)).ToArray();
        Assert.True(perLayer is [12, 8, 11, 12, 8, 4], string.Join(",", perLayer));
        Assert.Equal(9, BeehiveKiln.Layout.Count(c => c.What == BeehiveKiln.Cell.Floor), "Roste");
        Assert.Equal(3, BeehiveKiln.Layout.Count(c => c.What == BeehiveKiln.Cell.Hatch), "Klappen");

        ushort[] blue = [OreIds.CreamBrick, OreIds.GrayBrick, OreIds.BlackBrick, OreIds.ClinkerBrick];
        ushort[] red = [OreIds.TanBrick, OreIds.OrangeBrick, ItemIds.Brick, OreIds.BrownBrick];
        for (int open = 0; open < 4; open++)
        {
            Assert.Equal(blue[open], BeehiveKiln.Fired(ItemIds.RawBrick, open), $"blauer Ton, {open} offen");
            Assert.Equal(red[open], BeehiveKiln.Fired(OreIds.RawRedBrick, open), $"roter Ton, {open} offen");
        }
        Assert.Equal(ItemIds.Brick, FireRules.Fired(OreIds.RawRedBrick), "in der Grube wird roter Ton rot");
        Assert.Equal(ItemIds.FireBrick, BeehiveKiln.Fired(ItemIds.RawFireBrick, 3), "anderes brennt wie in der Grube");

        // Roter Ton gibt nur den roten Rohling, blauer nur den gewöhnlichen
        ushort[] Makes(ushort clay) => Recipes.All.Where(r => r.Output.Id is ItemIds.RawBrick or OreIds.RawRedBrick && r.Inputs.All(i => i == clay)).Select(r => r.Output.Id).ToArray();
        Assert.True(Makes(ItemIds.RedClayBall) is [OreIds.RawRedBrick], "roter Ton");
        Assert.True(Makes(ItemIds.ClayBall) is [ItemIds.RawBrick], "blauer Ton");
        Assert.True(Recipes.All.Single(r => r.Output.Id == ItemIds.RawBrick).Exact, "blauer Ton nimmt keinen roten");
    }

    [Test]
    public static void ABeehiveKilnFiresColoredBricksBehindItsDoor()
    {
        string dir = MechanicsTests.TempDir();
        var settings = new WorldSettings { DayLengthMinutes = 1 };
        try
        {
            BlockPos door, blueAt, redAt, side;
            BeehiveKiln.Frame frame;
            BlockPos[] piles;
            using (var g = new BagServerTests.Game(dir, settings))
            {
                // Die Tür gleich vor Anna, der Ofen dahinter nach +X; die Brennstoffhaufen liegen eine Lage unter den Rosten
                frame = new BeehiveKiln.Frame(g.Feet.Offset(1, 1, 0), 1, 0);
                var blocks = new List<(BlockPos, ushort)>();
                for (int x = -2; x <= 2; x++)
                for (int z = 0; z <= 4; z++)
                    blocks.Add((frame.At(x, -3, z), BlockIds.FireBrickWall)); // Grund unter den Haufen
                foreach (var (x, y, z, what) in BeehiveKiln.Layout)
                {
                    blocks.Add((frame.At(x, y, z), what switch
                    {
                        BeehiveKiln.Cell.Wall => BlockIds.FireBrickWall,
                        BeehiveKiln.Cell.Door => Doors.Make(OreIds.KilnDoor, 1, false, false),
                        BeehiveKiln.Cell.DoorTop => Doors.Make(OreIds.KilnDoor, 1, false, true),
                        BeehiveKiln.Cell.Hatch => BlockIds.CokeOvenDoor,
                        BeehiveKiln.Cell.Floor => OreIds.FireGrating,
                        _ => BlockIds.Air,
                    }));
                }
                g.Server.SetBlocks([.. blocks]);
                door = frame.Door;
                side = frame.At(2, 0, 2);
                g.Wait(() => BeehiveKiln.IsDoor(g.Block(door)) && BeehiveKiln.Missing(g.Block, frame).Total == 0, "Ofen gebaut"); // alle Blöcke angekommen, auch die Luft im Inneren
                Assert.True(BeehiveKiln.At(g.Block, door) == frame && BeehiveKiln.At(g.Block, door.Offset(0, 1, 0)) == frame, "beide Türhälften meinen denselben Ofen");
                Assert.Equal(0, BeehiveKiln.Missing(g.Block, frame).Total, BeehiveKiln.Problem(g.Block, frame) ?? "");

                // Zwei Stapel Rohziegel auf den Boden, Brennstoff darunter
                (blueAt, redAt) = (frame.At(1, 0, 1), frame.At(-1, 0, 1));
                piles = [.. BeehiveKiln.FuelSpots(frame)];
                g.Server.SetBlocks([.. piles.Select(p => (p, (ushort)(GroundPiles.From + 1))), (blueAt, (ushort)(GroundPiles.From + 1)), (redAt, (ushort)(GroundPiles.From + 1))]);
                g.Wait(() => piles.All(p => GroundPiles.IsPlace(g.Block(p))) && GroundPiles.IsPlace(g.Block(redAt)), "Haufen liegen");
                g.Server.PutInContainerForTest(blueAt, 0, new ItemStack(ItemIds.RawBrick, 4));
                g.Server.PutInContainerForTest(redAt, 0, new ItemStack(OreIds.RawRedBrick, 4));

                // Ohne Brennstoff unter jedem Rost zündet nichts
                for (int i = 1; i < piles.Length; i++) g.Server.PutInContainerForTest(piles[i], 0, new ItemStack(ItemIds.Charcoal, 4));
                g.Server.PutInContainerForTest(piles[0], 0, new ItemStack(ItemIds.Charcoal, 3));
                Assert.True(GameServer.IgniteSecondsAt(g.Block, piles[0], ItemIds.FireDrill) > 0, "den Haufen kann man anzünden");
                g.Server.IgniteForTest(piles[0]);
                g.Idle();
                Assert.Equal(BlockIds.CokeOvenDoor, g.Block(frame.At(0, 0, 4)), "drei Stück reichen nicht");
                g.Server.PutInContainerForTest(piles[0], 0, new ItemStack(ItemIds.Charcoal, 6));
                g.Server.IgniteForTest(piles[0]);
                g.Wait(() => g.Block(side) == BlockIds.CokeOvenDoorLit, "die Klappen glühen");
                Assert.True(g.Server.ContainerSlotsForTest(piles[0]) is [{ Count: 2 }, ..], "vier Stück je Rost verbrennen");
                Assert.Equal(BlockIds.Air, g.Block(piles[1]), "der Haufen ist verbrannt");

                // Tür auf: Der Brand ruht. Durch die Tür die hintere Klappe öffnen, die seitliche steht außer Sicht
                g.A.UseBlock(door);
                g.Wait(() => Doors.IsOpen(g.Block(door)), "die Tür steht offen");
                g.A.UseBlock(frame.At(0, 0, 4));
                g.Wait(() => g.Block(frame.At(0, 0, 4)) == OreIds.OpenHatchLit, "die Klappe steht offen");
                g.Server.SetBlocks([(side, OreIds.OpenHatchLit)]);
                g.Wait(() => BeehiveKiln.OpenHatches(g.Block, frame) == 2, "zwei offen");
                g.Server.SetProgressForTest(door, 0.5);
                g.Idle();
                Assert.Equal(0.5, g.Server.ProgressForTest(door), "bei offener Tür geht es nicht weiter");
            }

            // Der brennende Ofen steht nach dem Laden noch so da
            using (var g = new BagServerTests.Game(dir, settings))
            {
                g.Wait(() => BeehiveKiln.IsDoor(g.Block(door)) && g.Block(side) == OreIds.OpenHatchLit, "nach dem Laden");
                Assert.Equal(0.5, g.Server.ProgressForTest(door), "der Stand ist gespeichert");
                g.Server.SetProgressForTest(door, 0.999);
                g.A.UseBlock(door);
                g.Wait(() => g.Server.ContainerSlotsForTest(blueAt) is [{ Id: OreIds.BlackBrick, Count: 4 }, ..], "schwarz aus blauem Ton", 20000);
                Assert.True(g.Server.ContainerSlotsForTest(redAt) is [{ Id: ItemIds.Brick, Count: 4 }, ..], "rot aus rotem Ton");
                g.Wait(() => g.Block(side) == OreIds.OpenHatch && g.Block(frame.At(-2, 0, 2)) == BlockIds.CokeOvenDoor, "der Ofen ist aus");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }
}
