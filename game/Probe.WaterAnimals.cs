using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Die Tiere der Wasserwelt in ihrer Umgebung, Bilder <c>tier_*_nah.png</c> und <c>tier_*_weit.png</c>: Frosch, Ente, Flusskrebs, Jungfische,
/// Wasserläufer und Libelle am See, Strandkrabbe und Qualle am Meer.
/// </summary>
public partial class Probe
{
    private async Task WaterAnimals(GameSession s)
    {
        var server = s.Server!;
        var gen = server.Generator;
        var home = s.Player.WorldPosition;
        int hx = (int)home.X, hz = (int)home.Z;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        server.CalmWaterCreaturesForTest = true;
        server.PassDaysForTest(9); // Anfang Mai ist es für Libellen noch zu kalt
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        await Seconds(0.5);

        // ---------------- See ----------------
        if (BankSite(gen, hx, hz, (x, z, g) => !gen.IsRiver(x, z) && g.Water > WorldConstants.SeaLevel) is not { } lake) Fail("Wassertiere: kein Seeufer gefunden");
        else
        {
            await Arrive(s, lake.Land.Center + new Vec3d(0, 1.2, 0));
            Note($"Wassertiere: Seeufer bei ({lake.Land.X}, {lake.Land.Z})");
            await Portrait(s, EntityKind.Frog, "frosch", lake.Land.Center with { Y = lake.Land.Y + 1 }, 3, lake.Out, 0.75, 0.34);
            await Portrait(s, EntityKind.Duck, "ente", lake.Water.Center with { Y = lake.Water.Y }, 3, lake.Out, 1.5, 0.75);
            var bare = BareFloor(s, lake.Water, lake.Out);
            await Portrait(s, EntityKind.Crayfish, "flusskrebs", bare.Center with { Y = bare.Y }, 2, lake.Out, 0.75, 0.42);
            await Small(s, SmallKind.Fry, "jungfische", lake.Water, lake.Out, 0.8, 0.12, under: true);
            await Small(s, SmallKind.Strider, "wasserlaeufer", lake.Water, lake.Out, 0.45, 0.32, under: false);
            await Small(s, SmallKind.Dragonfly, "libelle", lake.Water, lake.Out, 0.8, 0.25, under: false);
        }

        // ---------------- Meer ----------------
        if (BankSite(gen, hx, hz, (x, z, g) => !gen.IsRiver(x, z) && g.Water == WorldConstants.SeaLevel && !gen.IsSwamp(x, z, g.Height)) is not { } beach) Fail("Wassertiere: kein Strand gefunden");
        else
        {
            await Arrive(s, beach.Land.Center + new Vec3d(0, 1.2, 0));
            Note($"Wassertiere: Strand bei ({beach.Land.X}, {beach.Land.Z})");
            await Portrait(s, EntityKind.ShoreCrab, "strandkrabbe", beach.Land.Center with { Y = beach.Land.Y + 1 }, 3, beach.Out, 0.75, 0.45);
        }
        if (WaterSite(gen, hx, hz, (x, z, g) => OpenSea(gen, x, z, g), 6, 12) is not { } sea) Fail("Wassertiere: kein tiefes Meer gefunden");
        else
        {
            await Arrive(s, sea.Center);
            await Portrait(s, EntityKind.Jellyfish, "qualle", sea.Center with { Y = sea.Y }, 4, new Vec3d(1, 0, 0), 1.3, 0.05);
        }
        server.CalmWaterCreaturesForTest = false;
        s.Client.SendChat($"/tp {home.X} {home.Y + 0.2} {home.Z}".Replace(',', '.'));
        await Seconds(3);
    }

    private async Task Arrive(GameSession s, Vec3d at)
    {
        s.Client.SendChat($"/tp {at.X} {at.Y} {at.Z}".Replace(',', '.'));
        int cx = (int)at.X >> 5, cz = (int)at.Z >> 5;
        bool Near() => Enumerable.Range(-2, 5).All(i => Enumerable.Range(-2, 5).All(j => s.Client.World.HasChunk(new ChunkPos(cx + i, 3, cz + j))));
        for (double waited = 0; waited < 40 && !Near(); waited += 0.5) await Seconds(0.5);
        await Still(s, at with { Y = at.Y + 1 }, at + new Vec3d(3, 1, 0), 3);
    }

    /// <summary>Ein Ufer: Land auf Höhe des obersten Wasserblocks, davor offenes Wasser von zwei bis fünf Blöcken Tiefe. Out zeigt aufs Wasser hinaus.</summary>
    private static (BlockPos Land, BlockPos Water, Vec3d Out)? BankSite(TerrainGenerator gen, int cx, int cz, Func<int, int, Ground, bool> fits)
    {
        for (int far = 0; far <= 6000; far += 10)
        for (int k = 0, n = Math.Max(1, far / 4); k < n; k++)
        {
            double a = k * Math.Tau / n;
            int x = cx + (int)(Math.Cos(a) * far), z = cz + (int)(Math.Sin(a) * far);
            var land = gen.GroundAt(x, z);
            if (land.Flooded) continue;
            foreach (var (dx, dz) in (ReadOnlySpan<(int, int)>)[(1, 0), (-1, 0), (0, 1), (0, -1)])
            {
                if (gen.GroundAt(x + dx, z + dz) is not { Flooded: true } edge || land.Height != edge.Water || !fits(x + dx, z + dz, edge)) continue;
                int px = x + dx * 5, pz = z + dz * 5;
                if (gen.GroundAt(px, pz) is not { Flooded: true } deep || deep.Water != edge.Water || deep.Water - deep.Height is < 2 or > 5) continue;
                if (!Enumerable.Range(1, 12).All(i => gen.GroundAt(x + dx * i, z + dz * i) is { Flooded: true } g && g.Water == edge.Water)) continue;
                return (new BlockPos(x, land.Height, z), new BlockPos(px, deep.Water, pz), new Vec3d(dx, 0, dz));
            }
        }
        return null;
    }

    /// <summary>
    /// Setzt eine Gruppe und fotografiert das nächste Tier: von <paramref name="far"/> Blöcken, <paramref name="up"/> darüber, und noch einmal aus der
    /// vierfachen Entfernung in seiner Umgebung. Die Kamera geht mit.
    /// </summary>
    private async Task Portrait(GameSession s, EntityKind kind, string shot, Vec3d at, int count, Vec3d outward, double far, double up)
    {
        int came = s.Server!.SpawnWaterCreaturesForTest(kind, at, count);
        if (came == 0)
        {
            Fail($"Wassertiere: {Creatures.Get(kind).Name} fand keinen Platz");
            return;
        }
        int id = 0;
        for (double t = 0; t < 8 && id == 0; t += GetProcessDeltaTime())
        {
            id = s.Client.Entities.Where(e => e.Value.Kind == kind && (e.Value.Position - at).Length < 16).OrderBy(e => (e.Value.Position - at).Length).Select(e => e.Key).FirstOrDefault();
            await Frame();
        }
        if (id == 0)
        {
            Fail($"Wassertiere: {Creatures.Get(kind).Name} kam nicht beim Spieler an");
            return;
        }
        double tall = Creatures.Get(kind).Height * 0.55;
        Vec3d Where() => s.Client.Entities.TryGetValue(id, out var e) ? e.Position + new Vec3d(0, tall, 0) : at;
        await Follow(s, Where, outward, far, up, 3);
        Shot($"tier_{shot}_nah");
        // die anderen sind inzwischen weitergezogen: das Tier in die Mitte, das noch am nächsten ist
        var last = Where();
        id = s.Client.Entities.Where(e => e.Value.Kind == kind).OrderBy(e => (e.Value.Position - last).Length).Select(e => e.Key).FirstOrDefault(id);
        await Follow(s, Where, outward, far * 4, up * 3, 2.5);
        Shot($"tier_{shot}_weit");
        Note($"Wassertiere: {came} {Creatures.Get(kind).Name}, fotografiert bei {Where()}");
    }

    /// <summary>Eine Stelle am Grund nahe <paramref name="near"/>, um die herum nichts wächst: Dort sieht man, was läuft.</summary>
    private static BlockPos BareFloor(GameSession s, BlockPos near, Vec3d outward)
    {
        var gen = s.Server!.Generator;
        for (int far = 0; far < 10; far++)
        for (int k = 0; k < 8; k++)
        {
            int x = near.X + (int)Math.Round(outward.X * far + Math.Cos(k * Math.Tau / 8) * far * 0.6), z = near.Z + (int)Math.Round(outward.Z * far + Math.Sin(k * Math.Tau / 8) * far * 0.6);
            var g = gen.GroundAt(x, z);
            if (!g.Flooded || g.Water != near.Y || g.Water - g.Height is < 2 or > 5) continue;
            if (Enumerable.Range(-2, 5).All(i => Enumerable.Range(-2, 5).All(j => gen.GroundAt(x + i, z + j).Height == g.Height && s.Client.World.GetBlock(x + i, g.Height + 1, z + j) == BlockIds.Water)))
                return new BlockPos(x, near.Y, z);
        }
        return near;
    }

    /// <summary>Kleines Leben, das nur gezeichnet wird: warten, bis es sich zeigt, dann hingehen.</summary>
    private async Task Small(GameSession s, SmallKind kind, string shot, BlockPos water, Vec3d outward, double far, double up, bool under)
    {
        var life = s.SmallLife.Life;
        var start = water.Center + new Vec3d(0, under ? -0.6 : 1.2, 0);
        SmallThing? thing = null;
        for (double t = 0; t < 45 && thing is null; t += GetProcessDeltaTime())
        {
            LookFrom(s, start with { Y = start.Y - 1.62 }, start + outward * 6);
            s.Player.Body.Velocity = Vec3d.Zero;
            thing = life.Things.Where(x => x.Kind == kind && x.Shown > 0.95f).OrderBy(x => (x.At - start).Length).FirstOrDefault(x => (x.At - start).Length < 14);
            await Frame();
        }
        if (thing is null)
        {
            Fail($"Wassertiere: {shot} zeigten sich nicht");
            return;
        }
        await Follow(s, () => thing.At, outward, far, up, 2.5);
        Shot($"tier_{shot}_nah");
        await Follow(s, () => thing.At, outward, far * 4, up * 3, 1.5);
        Shot($"tier_{shot}_weit");
        Note($"Wassertiere: {life.Count(kind)} {shot} ringsum");
    }

    /// <summary>Die Richtung, aus der man das Ziel frei sieht, möglichst nahe an <paramref name="wanted"/>: weder Boden noch Pflanzen dazwischen.</summary>
    private static Vec3d ClearView(GameSession s, Vec3d at, Vec3d wanted, double far, double up)
    {
        double start = Math.Atan2(wanted.Z, wanted.X);
        var best = wanted;
        int fewest = int.MaxValue;
        for (int k = 0; k < 24; k++)
        {
            double a = start + (k + 1) / 2 * (k % 2 == 0 ? 1 : -1) * Math.Tau / 24;
            var side = new Vec3d(Math.Cos(a), 0, Math.Sin(a));
            var way = side * far + new Vec3d(0, up, 0);
            int hidden = 0;
            for (double f = 0.15; f <= 1.1; f += 0.04)
            {
                var p = (at + way * f).ToBlockPos();
                ushort id = s.Client.World.GetBlock(p.X, p.Y, p.Z);
                if (id != BlockIds.Air && (!BlockRegistry.IsLiquid(id) || Waterlife.Is(id))) hidden++;
            }
            if (hidden >= fewest) continue;
            (fewest, best) = (hidden, side);
        }
        return best;
    }

    /// <summary>Kamera seitlich vor einem Ziel, das sich bewegt; sie zieht weich nach.</summary>
    private async Task Follow(GameSession s, Func<Vec3d> target, Vec3d outward, double far, double up, double seconds)
    {
        var at = target();
        var side = ClearView(s, at, (new Vec3d(-outward.Z, 0, outward.X) * 0.7 - outward).Normalized(), far, up);
        for (double t = 0; t < seconds; t += GetProcessDeltaTime())
        {
            at += (target() - at) * Math.Min(1, GetProcessDeltaTime() * 8);
            LookFrom(s, at + side * far + new Vec3d(0, up - 1.62, 0), at);
            s.Player.Body.Velocity = Vec3d.Zero;
            await Frame();
        }
    }
}
