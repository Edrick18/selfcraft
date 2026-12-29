using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Paket Timberwork: Setzen von Balken, Kanthölzern, Bannern, Tapeten und Stuhl; was mit der Wand fällt; Tapeten hängen still.</summary>
public static class TimberworkTests
{
    private const float LookEast = -MathF.PI / 2;
    private const int West = 1, Top = 2, North = 5;

    private static Rig OnFloor()
    {
        var rig = new Rig();
        rig.Build([.. from x in Enumerable.Range(-1, 9) from z in Enumerable.Range(-2, 6) select (rig.At(x, -1, z), BlockIds.Stone)]);
        return rig;
    }

    [Test]
    public static void BeamsFollowTheClickedSideAndBracesTheSneak()
    {
        using var rig = OnFloor();
        ushort post = TimberworkPack.BeamId(0, TimberworkPack.Post);
        rig.Build((rig.At(3), BlockIds.Stone), (rig.At(3, 1), BlockIds.Stone), (rig.At(2, 0, 3), BlockIds.Stone));
        rig.Hold(post, 6);
        rig.Place(rig.At(1), Top, post, "auf den Boden ein Pfosten");
        rig.Place(rig.At(2, 1), West, TimberworkPack.BeamId(0, TimberworkPack.BeamX), "an eine Seite im Osten ein Balken längs X");
        rig.Place(rig.At(2, 0, 2), North, TimberworkPack.BeamId(0, TimberworkPack.BeamZ), "an eine Seite im Süden ein Balken längs Z");

        rig.Client.SendMove(new Vec3d(rig.O.X + 0.5, rig.O.Y, rig.O.Z + 0.5), LookEast, 0, sneak: true);
        rig.Place(rig.At(1, 0, 1), Top, TimberworkPack.BeamId(0, TimberworkPack.Brace + 1), "geduckt eine Strebe, die in Blickrichtung steigt");
        rig.Place(rig.At(2), West, TimberworkPack.BeamId(0, TimberworkPack.Brace + 3), "an der Wand angeklickt steigt sie von ihr weg");

        rig.Client.RequestBreak(rig.At(2, 1));
        Assert.Eventually(() => rig.Total(post) == 2, rig.Pump, "jedes Teil gibt wieder den Balken: einer war übrig, einer kommt zurück");
    }

    [Test]
    public static void SquaredTimbersLieAlongTheClickedAxis()
    {
        using var rig = OnFloor();
        ushort timber = TimberworkPack.TimberId(0, 0, 0);
        rig.Build((rig.At(3), BlockIds.Stone), (rig.At(2, 0, 3), BlockIds.Stone));
        rig.Hold(timber, 3);
        rig.Place(rig.At(1), Top, timber, "stehend");
        rig.Place(rig.At(2), West, TimberworkPack.TimberId(0, 0, 1), "liegend längs X");
        rig.Place(rig.At(2, 0, 2), North, TimberworkPack.TimberId(0, 0, 2), "liegend längs Z");
        rig.Server.SetSlotForTest("Anna", 0, new ItemStack(Metals.Tool(Metal.Copper, MetalTool.Axe), 1)); // ohne Beil gibt Holz nichts her
        Assert.Eventually(() => rig.Client.Inventory[0].Id == Metals.Tool(Metal.Copper, MetalTool.Axe), rig.Pump, "das Beil in der Hand");
        rig.Client.RequestBreak(rig.At(2));
        Assert.Eventually(() => rig.Total(timber) == 1, rig.Pump, "liegend abgebaut kommt das stehende Stück zurück");
    }

    [Test]
    public static void WallBannersAndCoversFallWithTheirWall()
    {
        using var rig = OnFloor();
        ushort banner = TimberworkPack.BannerId(2, 0), cover = TimberworkPack.CoverId(1, 0);
        rig.Build((rig.At(3), BlockIds.Planks), (rig.At(3, 1), BlockIds.Planks), (rig.At(3, 0, 1), BlockIds.Planks));

        rig.Hold(banner, 2);
        rig.Place(rig.At(1), Top, TimberworkPack.BannerId(2, 1), "auf den Boden stellt es sich quer zum Blick");
        rig.Place(rig.At(2, 1), West, TimberworkPack.BannerId(2, 2 + 1), "an der Wand im Osten");
        rig.Client.RequestBreak(rig.At(3, 1));
        Assert.Eventually(() => rig.Block(rig.At(3, 1)) == BlockIds.Air, rig.Pump, "die Wand ist abgebaut");
        Assert.Eventually(() => rig.Block(rig.At(2, 1)) == BlockIds.Air, rig.Pump, "ohne Wand fällt das Banner");
        Assert.Eventually(() => rig.Total(banner) == 1, rig.Pump, "und kommt als Gegenstand zurück");

        rig.Hold(cover, 2);
        rig.Place(rig.At(2, 0, 1), West, TimberworkPack.CoverId(1, 1), "die Tapete an die Wand im Osten");
        rig.Client.RequestBreak(rig.At(3, 0, 1));
        Assert.Eventually(() => rig.Block(rig.At(3, 0, 1)) == BlockIds.Air, rig.Pump, "die zweite Wand ist abgebaut");
        Assert.Eventually(() => rig.Block(rig.At(2, 0, 1)) == BlockIds.Air, rig.Pump, "ohne Wand fällt die Tapete");
        Assert.Eventually(() => rig.Total(cover) == 2, rig.Pump, "beide wieder da");
    }

    [Test]
    public static void WhatStandsOnAFallingTableFallsToo()
    {
        using var rig = OnFloor();
        ushort table = TimberworkPack.TableId(0);
        rig.Build((rig.At(2, -1), BlockIds.Planks), (rig.At(2), table));
        rig.Hold(Lamps.Candle, 1);
        rig.Place(rig.At(2, 1), Top, Lamps.Candle, "die Kerze auf dem Marmortisch");
        rig.Client.RequestBreak(rig.At(2, -1));
        Assert.Eventually(() => rig.Block(rig.At(2)) == BlockIds.Air, rig.Pump, "ohne Boden fällt der Tisch");
        Assert.Eventually(() => rig.Block(rig.At(2, 1)) == BlockIds.Air, rig.Pump, "und die Kerze mit ihm");
        Assert.Eventually(() => rig.Total(Lamps.Candle) == 1, rig.Pump, "sie kommt zurück");
    }

    [Test]
    public static void ThePinkChairSeats()
    {
        using var rig = OnFloor();
        ushort chair = TimberworkPack.ChairId(0);
        rig.Hold(chair, 1);
        var p = rig.At(2);
        ushort placed = TimberworkPack.ChairFacing(3);
        rig.Place(p, Top, placed, "der Stuhl schaut zum Spieler");
        rig.Client.UseBlock(p);
        Assert.Eventually(() => rig.Client.OwnSeat?.At == p, rig.Pump, "man sitzt darauf");
    }

    [Test]
    public static void WallCoveringsHangStill()
    {
        float Wind(ushort id)
        {
            var map = new ChunkMap();
            map.PutChunk(new Chunk(new ChunkPos(0, 0, 0)));
            map.SetBlock(new BlockPos(5, 5, 4), BlockIds.Stone);
            map.SetBlock(new BlockPos(5, 5, 5), id);
            return ChunkMesher.Build(map, new ChunkPos(0, 0, 0)).Opaque.Wind.DefaultIfEmpty(0).Max();
        }
        for (int k = 0; k < 8; k++)
            Assert.Equal(0f, Wind(TimberworkPack.CoverId(k, 0)), BlockRegistry.Get(TimberworkPack.CoverId(k, 0)).Name + ": hält still");
    }
}
