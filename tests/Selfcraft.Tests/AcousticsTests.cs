using System;
using System.Collections.Generic;
using System.Linq;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Raum für die Klänge: Feld, Wald, Haus und Höhle klingen verschieden; Wände und Entfernung nehmen die Höhen zuerst.</summary>
public static class AcousticsTests
{
    private sealed class Place(Func<int, int, int, ushort> block) : IBlockAccess
    {
        public Dictionary<(int, int, int), ushort> Also { get; } = new();
        public int Asked;
        public ushort GetBlock(int x, int y, int z)
        {
            Asked++;
            return Also.TryGetValue((x, y, z), out ushort id) ? id : block(x, y, z);
        }
        public bool IsLoaded(int x, int y, int z) => true;
    }

    private static readonly Vec3d Ear = new(0.5, 1.62, 0.5);

    private static ushort Ground(int y) => y < 0 ? BlockIds.Grass : BlockIds.Air;

    /// <summary>Ein Raum aus einem Stoff: Boden bei −1, Decke auf <paramref name="top"/>, Wände im Abstand <paramref name="wide"/>, ringsum Wiese.</summary>
    private static Place Room(ushort of, int wide, int top) => new((x, y, z) =>
        Math.Abs(x) > wide || Math.Abs(z) > wide || y > top || y < -1 ? Ground(y) : Math.Abs(x) == wide || Math.Abs(z) == wide || y == top || y == -1 ? of : BlockIds.Air);

    private static readonly Place Field = new((_, y, _) => Ground(y));
    private static readonly Place Cave = new((x, y, z) => Math.Abs(x) < 8 && Math.Abs(z) < 6 && y is >= 0 and < 7 ? BlockIds.Air : BlockIds.Granite);
    private static readonly Place Wood = new((x, y, z) => y < 0 ? BlockIds.Grass : y is > 7 and < 12 ? BlockIds.Leaves : y <= 7 && (x * 7 + z * 13) % 41 == 5 ? BlockIds.Log : BlockIds.Air);

    [Test]
    public static void EachPlaceHasItsRoom()
    {
        Surroundings field = Acoustics.Feel(Field, Ear), wood = Acoustics.Feel(Wood, Ear), house = Acoustics.Feel(Room(BlockIds.Planks, 4, 4), Ear), cave = Acoustics.Feel(Cave, Ear),
            cellar = Acoustics.Feel(Room(BlockIds.Granite, 4, 4), Ear);
        string all = $"Feld {Acoustics.Hall(field)}, Wald {Acoustics.Hall(wood)} {wood}, Haus {Acoustics.Hall(house)} {house}, Höhle {Acoustics.Hall(cave)} {cave}, Keller {Acoustics.Hall(cellar)}";
        Assert.True(Acoustics.Hall(field) == Echo.None, "auf der Wiese kein Nachhall: " + all);
        Assert.True(Acoustics.Hall(house) is { Seconds: > 0.4 and < 1, Db: > -18 }, "das Holzhaus klingt kurz: " + all);
        Assert.True(Acoustics.Hall(cave) is { Seconds: > 2, Db: > -22 } && Acoustics.Hall(cave).Damping < Acoustics.Hall(house).Damping, "die Höhle lange und hell: " + all);
        Assert.True(Acoustics.Hall(cellar).Seconds > Acoustics.Hall(house).Seconds * 1.8, "Stein klingt länger als Holz: " + all);
        Assert.True(Acoustics.Hall(wood) is { Db: < -20 and > -32, Seconds: > 0.6 and < 1.3 }, "der Wald wirft ein wenig zurück: " + all);
    }

    [Test]
    public static void OutdoorsComesThroughDoorsAndWalls()
    {
        double Out(Place p) => Acoustics.Feel(p, Ear).Outside;
        Assert.True(Out(Field) > 0.999, "im Freien alles");
        Assert.True(Out(Wood) > 0.75 && Acoustics.Feel(Wood, Ear).OutsideCutoff > 10000, $"im Wald fast alles, nicht dumpf ({Out(Wood):0.00})");
        var house = Room(BlockIds.Planks, 4, 4);
        var shut = Acoustics.Feel(house, Ear);
        Assert.True(shut.Outside is > 0.1 and < 0.4 && shut.OutsideCutoff < 800, $"im Holzhaus leise und dumpf ({shut.Outside:0.00}, {shut.OutsideCutoff:0} Hz)");
        for (int y = 0; y < 2; y++) house.Also[(4, y, 0)] = BlockIds.Air;
        var open = Acoustics.Feel(house, new Vec3d(2.5, 1.62, 0.5));
        Assert.True(open.Outside > shut.Outside && open.OutsideCutoff > 2500, $"an der offenen Tür heller und lauter ({open.Outside:0.00}, {open.OutsideCutoff:0} Hz)");
        for (int y = 0; y < 2; y++) house.Also[(4, y, 0)] = Doors.Make(BlockIds.WoodDoor, 1, false, y == 1);
        Assert.True(Acoustics.Feel(house, new Vec3d(2.5, 1.62, 0.5)).OutsideCutoff < 900, "hinter der geschlossenen Tür wieder dumpf");
        Assert.True(Out(Room(BlockIds.Granite, 4, 4)) < shut.Outside * 0.5, "Stein lässt weniger durch als Holz");
        Assert.Equal(0.0, Out(Cave), "in der Höhle nichts");
    }

    [Test]
    public static void WallsAndDistanceTakeTheHighsFirst()
    {
        double Through(params ushort[] wall)
        {
            var place = new Place((x, y, _) => x >= 3 && x < 3 + wall.Length ? wall[x - 3] : Ground(y));
            return Acoustics.Between(place, Ear, new Vec3d(8.5, 1.5, 0.5));
        }
        Assert.Equal(0.0, Through(), "freie Bahn");
        Assert.True(Through(Glazing.Block) is > 8 and < 14 && Through(BlockIds.Planks) is > 10 and < 14 && Through(BlockIds.Granite) is > 20 and < 24, $"Glas {Through(Glazing.Block):0.0}, Holz {Through(BlockIds.Planks):0.0}, Stein {Through(BlockIds.Granite):0.0}");
        Assert.True(Through(BlockIds.Granite, BlockIds.Granite) > 40 && Through(BlockIds.Leaves, BlockIds.TallGrass) < 2, "zwei Lagen Stein: fast nichts; Laub stört kaum");
        var post = new Place((x, y, z) => x == 3 && z == 0 ? BlockIds.Granite : Ground(y));
        Assert.True(Acoustics.Between(post, Ear, new Vec3d(8.5, 1.5, 0.5)) < 6, "ein Pfosten verdeckt nichts");
        var machine = new Place((x, y, z) => (x, y, z) == (8, 1, 0) ? BlockIds.SteamEngine : Ground(y));
        Assert.Equal(0.0, Acoustics.Between(machine, Ear, new Vec3d(8.5, 1.5, 0.5)), "die Maschine steht sich nicht selbst im Weg");

        var (near, far, wall) = (Acoustics.Dampen(0, 3, 4), Acoustics.Dampen(0, 34, 4), Acoustics.Dampen(12, 5, 4));
        Assert.True(near.Db == 0 && near.Highs == 0, "nah und frei: unverändert");
        Assert.True(far.Db == 0 && far.Highs is < -7 and > -13 && far.Hz == 4000, "die Entfernung nimmt nur Höhen");
        Assert.True(wall.Db is < -6 and > -9 && wall.Highs < -7 && wall.Hz < 1000, "die Wand nimmt beides, Höhen mehr");
    }

    [Test]
    public static void FeelingIsCheap()
    {
        Field.Asked = 0;
        for (int i = 0; i < Acoustics.Rays; i++) Acoustics.Cast(Field, Ear, i);
        Assert.True(Field.Asked < Acoustics.Rays * 60, $"höchstens 60 Blöcke je Strahl ({Field.Asked / Acoustics.Rays})");
        Acoustics.Cast(Cave, Ear, 0);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < Acoustics.Rays; i++) Acoustics.Cast(Cave, Ear, i);
        Acoustics.Between(Cave, Ear, new Vec3d(5, 2, 3));
        Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 1000, "nichts Neues je Bild");
        Assert.True(Acoustics.RoomSize(0.4) < 0.01 && Acoustics.RoomSize(3.2) is > 0.75 and < 0.95, "Raumgröße");
    }
}
