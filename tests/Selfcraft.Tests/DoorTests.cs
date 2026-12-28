using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Türen: Das Blatt steht auf der Seite, von der man beim Setzen schaute; anvisieren und anstoßen kann man nur am Blatt.</summary>
public static class DoorTests
{
    /// <summary>Boden bei y = 0, darauf eine Tür in (0, 1, 0) und dahinter (Blick beim Setzen) eine Mauer in zwei Blöcken Abstand.</summary>
    private sealed class Room(int facing, bool open) : IBlockAccess
    {
        private readonly (int X, int Z) _ahead = Facings.Dir(facing);
        public bool IsLoaded(int x, int y, int z) => true;
        public ushort GetBlock(int x, int y, int z) => y <= 0 ? BlockIds.Stone
            : x == 0 && z == 0 && y is 1 or 2 ? Doors.Make(BlockIds.WoodDoor, facing, open, y == 2)
            : x == _ahead.X * 2 && z == _ahead.Z * 2 && y < 4 ? BlockIds.Stone : BlockIds.Air;
    }

    /// <summary>Ein Punkt aus Sicht des Setzenden: so viel nach vorn und nach rechts von der Mitte des Türblocks.</summary>
    private static Vec3d At(int facing, double ahead, double right, double y)
    {
        var (dx, dz) = Facings.Dir(facing);
        return new(0.5 + dx * ahead - dz * right, y, 0.5 + dz * ahead + dx * right);
    }

    [Test]
    public static void TheLeafStandsOnTheSideOneLooksFrom()
    {
        for (int facing = 0; facing < 4; facing++)
        {
            GateBox shut = Doors.Leaf(Doors.Make(BlockIds.WoodDoor, facing, false, false)), open = Doors.Leaf(Doors.Make(BlockIds.WoodDoor, facing, true, false));
            Vec3d Mid(GateBox b) => new((b.X0 + b.X1) / 32.0, 0, (b.Z0 + b.Z1) / 32.0);
            var near = At(facing, -0.5, 0, 0);
            Assert.True((Mid(shut) - near).Length < 0.2, $"Richtung {facing}: zu steht das Blatt vorn beim Setzenden");
            Assert.True((Mid(open) - At(facing, 0, -0.5, 0)).Length < 0.2, $"Richtung {facing}: offen steht es links im Durchgang");
            var (hx, hz) = Doors.Hinge(facing);
            Assert.True((new Vec3d(hx / 16.0, 0, hz / 16.0) - At(facing, -0.5, -0.5, 0)).Length < 1e-9, $"Richtung {facing}: Angel vorn links");
        }
    }

    [Test]
    public static void OnlyTheLeafIsAimedAt()
    {
        for (int facing = 0; facing < 4; facing++)
        {
            var (dx, dz) = Facings.Dir(facing);
            var ahead = new Vec3d(dx, 0, dz);
            var wall = new BlockPos(dx * 2, 1, dz * 2);
            RayHit? Look(bool open, Vec3d from, Vec3d dir) => VoxelRaycast.Cast(new Room(facing, open), from, dir, 6, VoxelRaycast.IsSelectable);

            // Zu: von vorn trifft man das Blatt gleich am Rand des Blocks, von hinten erst nach dem leeren Durchgang
            var front = Look(false, At(facing, -2, 0, 1.6), ahead)!.Value;
            Assert.True(front.Block == new BlockPos(0, 1, 0) && Math.Abs(front.Distance - 1.5) < 1e-6 && (front.NormalX, front.NormalZ) == (-dx, -dz), $"{facing}: von vorn am Blatt ({front})");
            var back = Look(false, At(facing, 1.4, 0, 1.6), ahead * -1)!.Value;
            Assert.True(back.Block == new BlockPos(0, 1, 0) && Math.Abs(back.Distance - 1.775) < 1e-6, $"{facing}: von hinten am Blatt ({back})");
            // Quer durch den Durchgang hinter dem Blatt: da ist keine Tür
            Assert.True(Look(false, At(facing, 0.2, -2, 1.6), new Vec3d(-dz, 0, dx)) is null, $"{facing}: quer hinter dem Blatt vorbei trifft man nichts");

            // Offen: durch den Durchgang sieht man die Mauer dahinter, die Tür meint nur, wer ihr Blatt ansieht
            var through = Look(true, At(facing, -2, 0, 1.6), ahead)!.Value;
            Assert.True(through.Block == wall, $"{facing}: durch die offene Tür trifft man, was dahinter ist ({through})");
            var leaf = Look(true, At(facing, 0, 0.3, 1.6), new Vec3d(dz, 0, -dx))!.Value;
            Assert.True(leaf.Block == new BlockPos(0, 1, 0) && leaf.Distance is > 0.65 and < 0.7, $"{facing}: das offene Blatt links ({leaf})");
            var edge = Look(true, At(facing, -2, -0.45, 1.6), ahead)!.Value;
            Assert.True(edge.Block == new BlockPos(0, 1, 0), $"{facing}: auch seine Kante von vorn ({edge})");
        }
    }

    [Test]
    public static void OneBumpsIntoTheLeafNotIntoTheEmptyDoorway()
    {
        for (int facing = 0; facing < 4; facing++)
        {
            var shut = new Room(facing, false);
            var open = new Room(facing, true);
            Assert.True(PlayerBody.Collides(shut, At(facing, -0.4, 0, 1)) && PlayerBody.Collides(shut, At(facing, -0.6, 0, 1)), $"{facing}: im Blatt steht man nicht");
            Assert.True(!PlayerBody.Collides(shut, At(facing, -0.81, 0, 1)), $"{facing}: davor schon");
            Assert.True(!PlayerBody.Collides(shut, At(facing, 0.1, 0, 1)), $"{facing}: im Durchgang hinter dem Blatt auch");
            for (double a = -1; a <= 1; a += 0.1) Assert.True(!PlayerBody.Collides(open, At(facing, a, 0, 1)), $"{facing}: offen geht man hindurch ({a:0.0})");
        }
    }

    [Test]
    public static void FittingsShowOnBothFaces()
    {
        foreach (ushort door in new[] { BlockIds.WoodDoor, BlockIds.IronDoor, BlockIds.CrudeDoor })
        for (int i = 0; i < Doors.States; i++)
        {
            ushort id = (ushort)(door + i);
            var leaf = Doors.Leaf(id);
            var parts = Models.Block(id)!.Skip(1).ToList();
            bool alongX = leaf.X1 - leaf.X0 == 16;
            float mid = alongX ? (leaf.Z0 + leaf.Z1) / 2f : (leaf.X0 + leaf.X1) / 2f;
            int before = parts.Count(b => (alongX ? (b.Z0 + b.Z1) / 2 : (b.X0 + b.X1) / 2) < mid), behind = parts.Count - before;
            Assert.True(before > 0 && before == behind, $"Tür {id}: Beschläge auf beiden Seiten gleich ({before} und {behind})");
            Assert.True(parts.All(b => b.X0 >= 0 && b.X1 <= 16 && b.Z0 >= 0 && b.Z1 <= 16), $"Tür {id}: nichts ragt aus dem Block");
        }
    }

    /// <summary>Aus vier Richtungen gesetzt, auf und zu gemacht: Das Blatt ist immer beim Setzenden, und wer dahinter im Durchgang steht, kann die Tür schließen.</summary>
    [Test]
    public static void PlacedDoorsFaceTheBuilderAndShutBehindOne()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback, ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false,
            });
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            var floor = new List<(BlockPos, ushort)>();
            for (int dz = -4; dz <= 4; dz++)
            for (int dx = -4; dx <= 4; dx++)
            {
                floor.Add((feet.Offset(dx, -1, dz), BlockIds.Planks));
                for (int dy = 0; dy < 4; dy++) floor.Add((feet.Offset(dx, dy, dz), BlockIds.Air));
            }
            server.SetBlocks([.. floor]);
            server.SetSlotForTest("Anna", 0, new ItemStack(BlockIds.WoodDoor, 8));
            a.SelectSlot(0);
            Assert.Eventually(() => a.Inventory[0].Id == BlockIds.WoodDoor && a.World.GetBlock(feet.Offset(4, -1, 4)) == BlockIds.Planks, Pump, "Platz und Türen");
            // Blickwinkel wie in Doors.FacingFromYaw: 0 = Norden, dagegen den Uhrzeigersinn
            void Stand(BlockPos door, int facing, double ahead)
            {
                var (dx, dz) = Facings.Dir(facing);
                var at = new Vec3d(door.X + 0.5 + dx * ahead, door.Y, door.Z + 0.5 + dz * ahead);
                a.SendMove(at, (float)(-facing * Math.PI / 2), 0);
                Assert.Eventually(() => server.PositionForTest("Anna") is { } p && (p - at).Length < 0.01, Pump, "Anna steht");
            }
            for (int facing = 0; facing < 4; facing++)
            {
                var (dx, dz) = Facings.Dir(facing);
                var door = feet.Offset(dx * 2, 0, dz * 2);
                Stand(door, facing, -1.6);
                a.RequestPlace(door);
                Assert.Eventually(() => a.World.GetBlock(door) == Doors.Make(BlockIds.WoodDoor, facing, false, false) && a.World.GetBlock(door.Offset(0, 1, 0)) == Doors.Make(BlockIds.WoodDoor, facing, false, true), Pump, $"Richtung {facing}: Tür steht");
                a.UseBlock(door);
                Assert.Eventually(() => Doors.IsOpen(a.World.GetBlock(door)), Pump, $"Richtung {facing}: auf");
                // Mitten im Blatt geht sie nicht zu, hinter dem Blatt im Durchgang schon
                Stand(door, facing, -0.4);
                a.UseBlock(door);
                for (int i = 0; i < 6; i++) { Pump(); Thread.Sleep(50); }
                Assert.True(Doors.IsOpen(a.World.GetBlock(door)), $"Richtung {facing}: niemand wird eingeklemmt");
                Stand(door, facing, 0.15);
                a.UseBlock(door);
                Assert.Eventually(() => !Doors.IsOpen(a.World.GetBlock(door)) && !Doors.IsOpen(a.World.GetBlock(door.Offset(0, 1, 0))), Pump, $"Richtung {facing}: hinter einem zu");
            }
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }
}
