using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Flüsse in der echten Welt, Bilder in <c>fluss_*.png</c>: ein breiter Unterlauf von oben und am Ufer, ein Zusammenfluss, die Mündung ins Meer, eine
/// Stufe im Bach, die Quelle und ein Gebirgszug. Dazu treiben ein Floß und ein Stück Holz im Unterlauf und ein Stück Holz im Bach, und der Server
/// darf an den Stufen nichts zu tun haben.
/// </summary>
public partial class Probe
{
    private async Task RiversLook(GameSession s)
    {
        var server = s.Server!;
        var gen = server.Generator;
        var home = s.Player.WorldPosition;
        int hx = (int)home.X, hz = (int)home.Z, sea = WorldConstants.SeaLevel;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        await Seconds(0.5);

        // ---------------- Unterlauf ----------------
        var wide = RiverNear(gen, hx, hz, 5000, r => r.Level == sea && r.Half > 9 && r.Ford < 0.1, trees: false);
        if (wide is not { } low) Fail("Flüsse: kein breiter Unterlauf gefunden");
        else
        {
            var r = gen.RiverAt(low.X, low.Z);
            Note($"Flüsse: Unterlauf bei ({low.X}, {low.Z}), {2 * r.Half:0} Blöcke breit, zieht nach ({r.DirX:0.0}, {r.DirZ:0.0}), oberhalb {gen.Upstream(low.X, low.Z, 2000).Count} Stellen");
            await RiverView(s, "Unterlauf von oben", "lauf_oben", new Vec3d(low.X - r.DirX * 60, sea + 75, low.Z - r.DirZ * 60), new Vec3d(low.X + r.DirX * 40, sea, low.Z + r.DirZ * 40));
            // am Ufer, Blick schräg über das Wasser flussabwärts
            var (bx, bz) = RiverBankOf(gen, low.X, low.Z);
            var bank = new Vec3d(bx + 0.5, Math.Max(gen.SurfaceHeight(bx, bz), sea) + 2.05, bz + 0.5);
            var ahead = new Vec3d(low.X + r.DirX * 14, sea + 0.9, low.Z + r.DirZ * 14);
            await RiverView(s, "Unterlauf am Ufer", "ufer", bank, ahead);
            await Seconds(1.3);
            Shot("fluss_ufer_spaeter");
            await RiverDrift(s, low, r, raft: true);
            await RiverSwim(s, low, r, "ruhig");
        }

        // ---------------- Zusammenfluss und Mündung ----------------
        var join = RiverNear(gen, hx, hz, 5000, r => r.Level == sea && r.Half > 6, trees: true, (x, z) => gen.Upstream(x, z, 60).Where(p => p.Way is > 40 and < 60).ToList() is var up
            && up.Any(a => up.Any(b => Math.Abs(a.X - b.X) + Math.Abs(a.Z - b.Z) > 45 && b.Half > 3 && a.Half > 3)));
        if (join is { } knot)
        {
            var r = gen.RiverAt(knot.X, knot.Z);
            await RiverView(s, "Zusammenfluss", "zusammenfluss", new Vec3d(knot.X + r.DirX * 45, sea + 62, knot.Z + r.DirZ * 45), new Vec3d(knot.X - r.DirX * 25, sea, knot.Z - r.DirZ * 25));
        }
        else Note("Flüsse: kein Zusammenfluss in der Nähe");
        if (RiverMouth(gen, hx, hz) is { } mouth)
        {
            var r = gen.RiverAt(mouth.X, mouth.Z);
            await RiverView(s, "Mündung", "muendung", new Vec3d(mouth.X - r.DirX * 70 - r.DirZ * 20, sea + 48, mouth.Z - r.DirZ * 70 + r.DirX * 20), new Vec3d(mouth.X + r.DirX * 25, sea, mouth.Z + r.DirZ * 25));
        }
        else Fail("Flüsse: keine Mündung ins Meer gefunden");

        // ---------------- Bach ----------------
        var steep = RiverNear(gen, hx, hz, 6000, r => r.Fast && r.Level > sea + 5 && r.Half > 2, trees: false);
        if (steep is not { } brook) Fail("Flüsse: kein Bach mit Stufen gefunden");
        else
        {
            var r = gen.RiverAt(brook.X, brook.Z);
            Note($"Flüsse: Bach bei ({brook.X}, {brook.Z}), {r.Level - sea} Blöcke über dem Meer, {2 * r.Half:0.0} breit");
            await RiverView(s, "Bach von oben", "bach_oben", new Vec3d(brook.X + r.DirX * 34, r.Level + 30, brook.Z + r.DirZ * 34), new Vec3d(brook.X - r.DirX * 12, r.Level, brook.Z - r.DirZ * 12));
            Note($"Flüsse: am Bach warten {server.PendingWaterUpdates} Wasserstellen");
            if (server.PendingWaterUpdates > 0) Fail("Flüsse: der Server rechnet am unberührten Bach");
            await RiverView(s, "Stufe im Bach", "bach_stufe", new Vec3d(brook.X + r.DirX * 11 - r.DirZ * 2, r.Level + 2.2, brook.Z + r.DirZ * 11 + r.DirX * 2), new Vec3d(brook.X, r.Level, brook.Z));
            await Seconds(0.7);
            Shot("fluss_bach_stufe_spaeter");
            await RiverDrift(s, brook, r, raft: false);
            await RiverSwim(s, brook, r, "bach");

            var spring = gen.Upstream(brook.X, brook.Z, 3000).Where(p => gen.IsRiver(p.X, p.Z)).MaxBy(p => p.Way);
            var q = gen.RiverAt(spring.X, spring.Z);
            Note($"Flüsse: Quelle {spring.Way} Blöcke oberhalb, {q.Level - sea} über dem Meer");
            await RiverView(s, "Quelle", "quelle", new Vec3d(spring.X + q.DirX * 22, q.Level + 17, spring.Z + q.DirZ * 22), new Vec3d(spring.X - q.DirX * 4, q.Level, spring.Z - q.DirZ * 4));
        }

        // ---------------- Gebirge ----------------
        // vom Vorland aus auf einen Zug: dorthin, wo er längs am weitesten reicht, der Standpunkt quer daneben
        (double Score, int X, int Z, double Along) chain = default;
        for (int i = -40; i <= 40; i++)
        for (int j = -40; j <= 40; j++)
        {
            int x = hx + i * 80, z = hz + j * 80;
            if (gen.MountainAt(x, z) < 0.8 || gen.LandformAt(x, z).Weight > 0.2) continue;
            for (int k = 0; k < 8; k++)
            {
                double a = k * Math.PI / 8, c = Math.Cos(a), d = Math.Sin(a), score = 0;
                foreach (int far in new[] { 70, 130, 190, 250 })
                    score += gen.MountainAt((int)(x + c * far), (int)(z + d * far)) + gen.MountainAt((int)(x - c * far), (int)(z - d * far));
                foreach (int far in new[] { 130, 190, 250 }) score -= gen.MountainAt((int)(x - d * far), (int)(z + c * far)) * 1.4;
                if (score > chain.Score) chain = (score, x, z, a);
            }
        }
        if (chain.Score <= 0) Fail("Flüsse: kein Gebirgszug gefunden");
        else
        {
            var foot = new Vec3d(chain.X - Math.Sin(chain.Along) * 170 - Math.Cos(chain.Along) * 60, 0, chain.Z + Math.Cos(chain.Along) * 170 - Math.Sin(chain.Along) * 60);
            foot = foot with { Y = gen.SurfaceHeight((int)foot.X, (int)foot.Z) + 34 };
            await RiverView(s, "Gebirgszug", "gebirge", foot, new Vec3d(chain.X + Math.Cos(chain.Along) * 40, gen.SurfaceHeight(chain.X, chain.Z) * 0.6 + foot.Y * 0.4, chain.Z + Math.Sin(chain.Along) * 40));
        }

        s.Client.SendChat($"/tp {home.X} {home.Y + 0.2} {home.Z}".Replace(',', '.'));
        await Seconds(3);
    }

    /// <summary>Küste und offenes Meer von oben, am Strand und vom Wasser aus, mittags und bei tiefer Sonne: Der Rand der geladenen Welt darf nicht zu sehen sein.</summary>
    private async Task CoastLook(GameSession s)
    {
        var gen = s.Server!.Generator;
        var home = s.Player.WorldPosition;
        int sea = WorldConstants.SeaLevel;
        s.SetInventoryOpen(false);
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        await Seconds(0.5);
        if (OpenCoast(gen, (int)home.X, (int)home.Z) is not { } coast)
        {
            Fail("Küste: kein offenes Meer in Reichweite");
            return;
        }
        var (beach, dx, dz) = coast;
        Note($"Küste bei ({beach.X}, {beach.Z}), {Math.Sqrt(Math.Pow(beach.X - home.X, 2) + Math.Pow(beach.Z - home.Z, 2)):0} Blöcke vom Start, der Grund liegt dort 300 Blöcke weiter draußen {sea - gen.SurfaceHeight(beach.X + (int)(dx * 300), beach.Z + (int)(dz * 300))} tief");
        await RiverView(s, "Küste von oben", "kueste_oben", new Vec3d(beach.X - dx * 90, sea + 70, beach.Z - dz * 90), new Vec3d(beach.X + dx * 60, sea, beach.Z + dz * 60));
        await RiverView(s, "Küste am Strand", "kueste", new Vec3d(beach.X - dx * 6 + 0.5, Math.Max(sea, gen.SurfaceHeight(beach.X - (int)(dx * 6), beach.Z - (int)(dz * 6))) + 3.05, beach.Z - dz * 6 + 0.5), new Vec3d(beach.X + dx * 40, sea + 2, beach.Z + dz * 40));
        await RiverView(s, "Küste vom Meer aus", "kueste_vom_meer", new Vec3d(beach.X + dx * 110, sea + 24, beach.Z + dz * 110), new Vec3d(beach.X - dx * 60, sea + 8, beach.Z - dz * 60));
        foreach (int hour in new[] { 7, 19, 22 })
        {
            s.Client.SendChat($"/zeit {hour}");
            await RiverView(s, $"Küste um {hour} Uhr", $"kueste_{hour}", new Vec3d(beach.X - dx * 90, sea + 70, beach.Z - dz * 90), new Vec3d(beach.X + dx * 60, sea, beach.Z + dz * 60));
        }
        s.Client.SendChat("/zeit 11");
        s.Client.SendChat($"/tp {home.X} {home.Y + 0.2} {home.Z}".Replace(',', '.'));
        await Seconds(3);
    }

    /// <summary>Die nächste Flussstelle, die passt; gesucht in Ringen. <paramref name="trees"/>: Bäume am Ufer stören nicht.</summary>
    private static BlockPos? RiverNear(TerrainGenerator gen, int cx, int cz, int range, Func<RiverSpot, bool> fits, bool trees, Func<int, int, bool>? also = null)
    {
        for (int far = 0; far <= range; far += 12)
        for (int k = 0, n = Math.Max(1, far / 2); k < n; k++)
        {
            double a = k * Math.Tau / n;
            int x = cx + (int)(Math.Cos(a) * far), z = cz + (int)(Math.Sin(a) * far);
            var r = gen.RiverAt(x, z);
            if (r.Edge >= 0 || r.Lake || r.Edge > -r.Half * 0.7 || !fits(r) || !gen.IsRiver(x, z) || also?.Invoke(x, z) == false) continue;
            if (!trees && Enumerable.Range(-9, 19).Any(i => Enumerable.Range(-9, 19).Any(j => gen.HasTree(x + i, z + j, gen.SurfaceHeight(x + i, z + j))))) continue;
            return new BlockPos(x, r.Level, z);
        }
        return null;
    }

    /// <summary>Wo der nächste größere Fluss ins Meer übergeht.</summary>
    private static BlockPos? RiverMouth(TerrainGenerator gen, int cx, int cz)
    {
        for (int far = 0; far <= 6000; far += 30)
        for (int k = 0, n = Math.Max(1, far / 6); k < n; k++)
        {
            double a = k * Math.Tau / n, x = cx + Math.Cos(a) * far, z = cz + Math.Sin(a) * far;
            var r = gen.RiverAt((int)x, (int)z);
            if (r.Edge >= 0 || r.Lake || r.Half < 7 || !gen.IsRiver((int)x, (int)z)) continue;
            for (int i = 0; i < 90; i++)
            {
                (x, z) = (x + r.DirX * 2, z + r.DirZ * 2);
                r = gen.RiverAt((int)x, (int)z);
                if (r.Edge > 0 || r.Lake) break;
                if (!gen.IsRiver((int)x, (int)z)) return new BlockPos((int)x, WorldConstants.SeaLevel, (int)z);
            }
        }
        return null;
    }

    /// <summary>Die nächste Stelle, an der das Land an ein offenes Meer stößt, und die Richtung hinaus: von dort sind 400 Blöcke weit nur Wasser.</summary>
    private static (BlockPos Beach, double DirX, double DirZ)? OpenCoast(TerrainGenerator gen, int cx, int cz)
    {
        for (int far = 0; far <= 8000; far += 60)
        for (int k = 0, n = Math.Max(1, far / 20); k < n; k++)
        {
            double a = k * Math.Tau / n, dx = Math.Cos(a), dz = Math.Sin(a);
            bool Sea(int more) => gen.GroundAt(cx + (int)(dx * (far + more)), cz + (int)(dz * (far + more))) is { Flooded: true, Water: WorldConstants.SeaLevel };
            if (!gen.IsSeaCountry(cx + (int)(dx * (far + 200)), cz + (int)(dz * (far + 200))) || Sea(0) || Enumerable.Range(2, 19).Any(i => !Sea(i * 20))) continue;
            int shore = 0;
            while (!Sea(shore)) shore++;
            return (new BlockPos(cx + (int)(dx * (far + shore - 1)), WorldConstants.SeaLevel, cz + (int)(dz * (far + shore - 1))), dx, dz);
        }
        return null;
    }

    /// <summary>Das nächste Land neben dieser Flussstelle.</summary>
    private static (int X, int Z) RiverBankOf(TerrainGenerator gen, int x, int z)
    {
        for (int far = 1; ; far++)
            for (int k = 0; k < 16; k++)
                if ((X: x + (int)(Math.Cos(k * Math.Tau / 16) * far), Z: z + (int)(Math.Sin(k * Math.Tau / 16) * far)) is var p && !gen.GroundAt(p.X, p.Z).Flooded && gen.RiverAt(p.X, p.Z).Edge > 1) return p;
    }

    private async Task RiverView(GameSession s, string what, string shot, Vec3d at, Vec3d to)
    {
        double x = to.X - at.X, y = to.Y - at.Y - 1.62, z = to.Z - at.Z;
        // Von oben sieht man weit: erst hinreisen, bis alles in Sichtweite geladen ist
        var feet = at.ToBlockPos();
        s.Server!.SetBlocks([(feet.Offset(0, -1, 0), BlockIds.Granite)]);
        s.Client.SendChat($"/tp {feet.X + 0.5} {feet.Y + 0.2} {feet.Z + 0.5}".Replace(',', '.'));
        int far = s.Client.ViewDistance, cx = feet.X >> 5, cz = feet.Z >> 5;
        bool Near() => Enumerable.Range(-far, 2 * far + 1).All(i => Enumerable.Range(-far, 2 * far + 1).All(j => i * i + j * j > far * far || s.Client.World.HasChunk(new ChunkPos(cx + i, 3, cz + j))));
        for (double waited = 0; waited < 40 && !Near(); waited += 0.5) await Seconds(0.5);
        await TravelTo(s, new Viewpoint(feet, Math.Atan2(-x, -z), Math.Atan2(y, Math.Sqrt(x * x + z * z)), true), what, "fluss_" + shot);
    }

    /// <summary>Der Spieler lässt sich ein paar Sekunden treiben: Wie weit trägt ihn das Wasser, und ist es so schnell, wie es zieht?</summary>
    private async Task RiverSwim(GameSession s, BlockPos at, RiverSpot river, string name)
    {
        const double seconds = 4;
        LookFrom(s, new Vec3d(at.X + 0.5, river.Level - 0.6, at.Z + 0.5), new Vec3d(at.X + 0.5 + river.DirX * 9, river.Level + 0.6, at.Z + 0.5 + river.DirZ * 9));
        s.Player.Body.Velocity = Vec3d.Zero;
        await Seconds(0.3);
        Shot($"fluss_treiben_{name}_vorher");
        var from = s.Player.WorldPosition;
        double pace = 0;
        int n = 0;
        for (double t = 0; t < seconds; t += GetProcessDeltaTime(), n++)
        {
            pace += Waters.CurrentAt(s.Client.World, s.Player.WorldPosition + new Vec3d(0, 0.4, 0)).Length;
            await Frame();
        }
        var way = s.Player.WorldPosition - from;
        double along = way.X * river.DirX + way.Z * river.DirZ, water = pace / Math.Max(1, n);
        Note($"Flüsse: der Spieler treibt im {name} in {seconds:0} s {along:0.0} Blöcke mit, das Wasser zieht dort mit {water:0.00} je Sekunde{(s.Player.Body.OnGround ? ", er steht am Grund" : "")}");
        Shot($"fluss_treiben_{name}_nachher");
        if (!s.Player.Body.OnGround && along < seconds * water * 0.6) Fail($"Flüsse: der Spieler treibt im {name} nicht mit");
    }

    /// <summary>Holz und auf Wunsch ein Floß ins Wasser setzen und nachmessen, wie weit die Strömung sie trägt.</summary>
    private async Task RiverDrift(GameSession s, BlockPos at, RiverSpot river, bool raft)
    {
        const double seconds = 4;
        var server = s.Server!;
        var start = new Vec3d(at.X + 0.5, river.Level + 0.6, at.Z + 0.5);
        Vec3d? Wood() => s.Client.Entities.Values.Where(e => e.Kind == EntityKind.Item && e.ItemId == BlockIds.Log).Select(e => (Vec3d?)e.Position).FirstOrDefault();
        server.DropItemForTest(start, new ItemStack(BlockIds.Log, 1));
        int boat = raft ? server.SpawnBoatForTest(BoatKind.Raft, start + new Vec3d(river.DirX * 3, 0.2, river.DirZ * 3), Math.Atan2(-river.DirX, -river.DirZ)) : -1;
        await Seconds(1);
        var wood = Wood();
        var from = raft ? server.BoatsForTest().First(b => b.Id == boat).Position : default;
        await Seconds(seconds);
        double along = wood is { } a && Wood() is { } b ? (b.X - a.X) * river.DirX + (b.Z - a.Z) * river.DirZ : 0;
        Note($"Flüsse: Holz treibt in {seconds:0} s {along:0.0} Blöcke flussabwärts");
        if (along < 1) Fail("Flüsse: das Holz treibt nicht mit der Strömung");
        if (!raft) return;
        var to = server.BoatsForTest().First(b => b.Id == boat).Position;
        double way = (to.X - from.X) * river.DirX + (to.Z - from.Z) * river.DirZ;
        Note($"Flüsse: ein leeres Floß treibt in {seconds:0} s {way:0.0} Blöcke flussabwärts");
        if (way < 0.8) Fail("Flüsse: das Floß treibt nicht mit der Strömung");
        Shot("fluss_floss");
        server.RemoveBoatForTest(boat);
    }
}
