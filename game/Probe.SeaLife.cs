using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>
/// Leben im und am Meer: die großen Tiere und die Vögel aus der Nähe (<c>tier_*_nah.png</c>, <c>tier_*_weit.png</c>), Delfine neben dem Boot, der Blas
/// des Wals, und was man ohne Zutun sieht, wenn man an See, Küste und Riff taucht (<c>blick_*.png</c>), mit Zahl der Tiere im Bild und Bildzeit.
/// Teich und Bach von unten und vom Ufer (<c>klein_*.png</c>), Fische vor der tiefen Riffwand ohne und mit Restlicht (<c>tief_*.png</c>).
/// Die Umgebungsvariable MEER_TEIL nennt Teile (blick, klein, tief, ufer, moewe, meer, riff, boot), leer heißt alle.
/// </summary>
public partial class Probe
{
    private async Task SeaLifeLook(GameSession s)
    {
        var server = s.Server!;
        var gen = server.Generator;
        var home = s.Player.WorldPosition;
        int hx = (int)home.X, hz = (int)home.Z, warm = ProbeScenery.Latitude(server.Climate, hx, hz, 24);
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        await Seconds(0.5);
        string only = OS.GetEnvironment("MEER_TEIL");
        bool Part(string name) => only.Length == 0 || only.Split(',').Contains(name);

        var reef = WaterSite(gen, hx, warm, (x, z, g) => OpenSea(gen, x, z, g) && Corals(gen, x, z, g) >= 40, 6, 10);
        var cool = WaterSite(gen, hx, hz, (x, z, g) => OpenSea(gen, x, z, g), 6, 10);
        var deep = WaterSite(gen, hx, hz, (x, z, g) => OpenSea(gen, x, z, g), 15, 40);
        if (Part("blick"))
        {
            await Glance(s, "see", WaterSite(gen, hx, hz, (x, z, g) => !gen.IsRiver(x, z) && g.Water > WorldConstants.SeaLevel && Enumerable.Range(0, 8).All(k =>
                gen.GroundAt(x + (int)(Math.Cos(k * Math.Tau / 8) * 8), z + (int)(Math.Sin(k * Math.Tau / 8) * 8)) is var o && o.Water == g.Water && o.Water - o.Height >= 3), 4, 9));
            await Glance(s, "meer", cool);
            await Glance(s, "riff", reef);
        }

        if (Part("klein"))
        {
            await SmallWater(s, "teich", gen.LakesNear(hx, hz, 3000).Where(l => l.Radius < 12).OrderBy(l => Math.Abs(l.X - hx) + Math.Abs(l.Z - hz))
                .SelectMany(l => Enumerable.Range(0, 49).Select(i => new BlockPos(l.X + i % 7 - 3, l.Level, l.Z + i / 7 - 3)))
                .Where(p => gen.GroundAt(p.X, p.Z) is { Flooded: true } g && !gen.IsRiver(p.X, p.Z) && g.Water > WorldConstants.SeaLevel && g.Water - g.Height >= 2)
                .Select(p => (BlockPos?)(p with { Y = gen.GroundAt(p.X, p.Z).Water })).FirstOrDefault());
            await SmallWater(s, "bach", WaterSite(gen, hx, hz, (x, z, g) => gen.RiverAt(x, z) is { Fast: true, Half: > 1.5 } r && r.Edge < -r.Half * 0.6, 2, 4));
        }
        if (Part("tief")) await DeepWall(s);

        server.CalmWaterCreaturesForTest = true;
        if (Part("moewe"))
        {
            if (BankSite(gen, hx, hz, (x, z, g) => !gen.IsRiver(x, z) && g.Water == WorldConstants.SeaLevel && !gen.IsSwamp(x, z, g.Height)) is not { } shore) Fail("Meer: kein Strand");
            else await GullTakesWing(s, shore.Land.Center with { Y = shore.Land.Y + 1 }, shore.Out);
        }
        if (Part("ufer"))
        {
            if (BankSite(gen, hx, hz, (x, z, g) => !gen.IsRiver(x, z) && g.Water > WorldConstants.SeaLevel) is not { } lake) Fail("Meer: kein Seeufer");
            else
            {
                await Arrive(s, lake.Land.Center + new Vec3d(0, 1.2, 0));
                await Portrait(s, EntityKind.Heron, "reiher", lake.Land.Center with { Y = lake.Land.Y + 1 }, 1, lake.Out, 2, 0.5);
            }
            if (BankSite(gen, hx, hz, (x, z, g) => !gen.IsRiver(x, z) && g.Water == WorldConstants.SeaLevel && !gen.IsSwamp(x, z, g.Height)) is not { } beach) Fail("Meer: kein Strand");
            else
            {
                await Arrive(s, beach.Land.Center + new Vec3d(0, 1.2, 0));
                await Portrait(s, EntityKind.Seal, "robbe", beach.Land.Center with { Y = beach.Land.Y + 1 }, 2, beach.Out, 2.4, 0.8);
                await Portrait(s, EntityKind.Gull, "moewe", beach.Land.Center with { Y = beach.Land.Y + 1 }, 2, beach.Out, 1.3, 0.4);
                await Portrait(s, EntityKind.Gull, "moewe_flug", beach.Water.Center with { Y = beach.Water.Y }, 4, beach.Out, 2.6, -0.4);
            }
        }
        if (Part("riff"))
        {
            if (reef is not { } warmSea) Fail("Meer: kein Riff");
            else
            {
                await Arrive(s, warmSea.Center);
                foreach (var (kind, shot, count, far, up) in ((EntityKind, string, int, double, double)[])
                    [(EntityKind.SeaTurtle, "schildkroete", 1, 2, 0.6), (EntityKind.Ray, "rochen", 1, 2.2, 1.1), (EntityKind.Octopus, "krake", 1, 1.5, 0.7), (EntityKind.ReefShark, "hai", 1, 3, 0.3)])
                    await Portrait(s, kind, shot, (kind is EntityKind.Ray or EntityKind.Octopus ? BareSand(s, warmSea) : warmSea).Center with { Y = warmSea.Y }, count, new Vec3d(1, 0, 0), far, up);
            }
        }
        if (Part("meer"))
        {
            if (deep is not { } open) Fail("Meer: kein tiefes Wasser");
            else
            {
                await Arrive(s, open.Center);
                await Portrait(s, EntityKind.Dolphin, "delfin", open.Center with { Y = open.Y }, 3, new Vec3d(1, 0, 0), 3, 0.2);
                await Portrait(s, EntityKind.Whale, "wal", open.Center with { Y = open.Y }, 1, new Vec3d(1, 0, 0), 8, 0.5);
                await WhaleBlows(s, open);
            }
        }
        if (Part("boot"))
        {
            if (deep is not { } open) Fail("Meer: kein tiefes Wasser für das Boot");
            else await BoatWithDolphins(s, open);
        }
        server.CalmWaterCreaturesForTest = false;
        s.Client.SendChat($"/tp {home.X} {home.Y + 0.2} {home.Z}".Replace(',', '.'));
        await Seconds(3);
    }

    /// <summary>Was in dieser Richtung groß genug ist, um es zu erkennen (<see cref="Sighting"/>): einzelne Fische und Tiere, dazu Fische aus Schwärmen.</summary>
    private static (int Single, int Shoal) InView(GameSession s, Vec3d eye, double yaw, double pitch)
    {
        double Seen(Vec3d at, double length, double heading) => Sighting.Pixels(s.Client.World, eye, yaw, pitch, at, length, heading);
        int single = 0;
        foreach (var e in s.Client.Entities.Values)
        {
            double length = e.Kind == EntityKind.Fish ? Fishes.Get((FishKind)Math.Min(e.ItemId, Fishes.All.Length - 1)).Length
                : WaterCreatures.Is(e.Kind) ? Math.Max(Creatures.Get(e.Kind).HalfWidth * 2, Creatures.Get(e.Kind).Height) : 0;
            if (length > 0 && Seen(e.Position, length, e.Yaw) >= Sighting.Clear) single++;
        }
        return (single, s.Shoals.Life.All.Concat(s.Shoals.Small.All).Where(x => x.Shown > 0.5).Sum(x => x.Fish.Count(f => Seen(f.At, f.Size, f.Yaw) >= Sighting.Clear)));
    }

    /// <summary>Hintauchen und achtmal in eine zufällige Richtung sehen, wie ein Spieler es täte: nichts ist gestellt, alles kommt von selbst.</summary>
    private async Task Glance(GameSession s, string shot, BlockPos? site)
    {
        if (site is not { } at)
        {
            Fail($"Blick: {shot} nicht gefunden");
            return;
        }
        const int Looks = 8;
        var rng = new Random(17 + shot.Length);
        var g = s.Server!.Generator.GroundAt(at.X, at.Z);
        int depth = g.Water - g.Height;
        s.Client.SendChat("/zeit 11");
        await Arrive(s, at.Center + new Vec3d(0, 1.2, 0));
        double eye = g.Height + 1 + Math.Max(0.3, depth * 0.5);
        var body = new Vec3d(at.X + 0.5, eye - 1.62, at.Z + 0.5);
        var seen = new List<(int Single, int Shoal)>();
        for (int k = 0; k < Looks; k++)
        {
            double yaw = rng.NextDouble() * Math.Tau, pitch = -0.2 + rng.NextDouble() * 0.3;
            s.Client.SendChat("/heilen"); // gibt auch die Atemluft zurück
            await Still(s, body, body + new Vec3d(-Math.Sin(yaw) * 8, 1.62 + Math.Tan(pitch) * 8, -Math.Cos(yaw) * 8), k == 0 ? 9 : 2);
            seen.Add(InView(s, new Vec3d(body.X, eye, body.Z), yaw, pitch));
            Shot($"blick_{shot}_{k + 1}");
        }
        Note($"Blick {shot}: bei ({at.X}, {at.Z}), {depth} tief, über {Sighting.Clear} Bildpunkte groß je Blick {string.Join(" ", seen.Select(x => $"{x.Single}+{x.Shoal}"))} (einzelne + aus Schwärmen), im Mittel {seen.Average(x => x.Single):0.0} + {seen.Average(x => x.Shoal):0.0}, "
            + $"ohne {seen.Count(x => x.Single + x.Shoal == 0)}; ringsum {s.Client.Entities.Values.Count(e => e.Kind == EntityKind.Fish)} Fische, "
            + $"{s.Client.Entities.Values.Count(e => WaterCreatures.Is(e.Kind))} Tiere: {string.Join(", ", s.Client.Entities.Values.Where(e => WaterCreatures.Is(e.Kind)).GroupBy(e => e.Kind).Select(x => $"{x.Count()} {Creatures.Get(x.Key).Name}"))}");
        // Einmal ringsum, mit und ohne Schwärme
        foreach (bool shoals in (bool[])[true, false, true])
        {
            s.Client.SendChat("/heilen");
            s.Shoals.Visible = shoals;
            s.Shoals.SetProcess(shoals);
            double turn = 0;
            await MeasureFps($"Blick {shot}, {(shoals ? $"mit Schwärmen ({s.Shoals.Life.All.Sum(x => x.Fish.Length)} und {s.Shoals.Small.FishCount} Fische, {s.Shoals.Cost:0.00} ms, im Hintergrund {s.Shoals.WorkCost:0.00} ms)" : "ohne Schwärme")}", 3, dt =>
            {
                turn += dt * Math.Tau / 3;
                LookFrom(s, body, body + new Vec3d(Math.Cos(turn) * 8, 1.4, Math.Sin(turn) * 8));
                s.Player.Body.Velocity = Vec3d.Zero;
            });
        }
    }

    /// <summary>Teich oder Bach: acht Blicke unter Wasser, dann vom Ufer aus, und wie sie auseinanderstieben, wenn jemand hineinsteigt.</summary>
    private async Task SmallWater(GameSession s, string name, BlockPos? site)
    {
        if (site is not { } at)
        {
            Fail($"Kleine Schwärme: {name} nicht gefunden");
            return;
        }
        await Glance(s, name, at);
        var gen = s.Server!.Generator;
        // Der nächste Rand, von dem aus man auf das Wasser sieht
        BlockPos bank = at;
        Vec3d outward = default;
        for (int r = 2; r < 16 && bank == at; r++)
        for (int k = 0; k < 16 && bank == at; k++)
        {
            var way = new Vec3d(Math.Cos(k * Math.Tau / 16), 0, Math.Sin(k * Math.Tau / 16));
            int x = (int)Math.Floor(at.X + 0.5 + way.X * r), z = (int)Math.Floor(at.Z + 0.5 + way.Z * r);
            var g = gen.GroundAt(x, z);
            if (!g.Flooded && g.Height - at.Y is >= 0 and <= 2) (bank, outward) = (new BlockPos(x, g.Height, z), way * -1);
        }
        if (bank == at)
        {
            Fail($"Kleine Schwärme: kein Ufer am {name}");
            return;
        }
        var feet = bank.Center with { Y = bank.Y + 1 };
        var ahead = (feet + outward * 3.5) with { Y = at.Y + 0.8 };
        await Still(s, feet, ahead, 12);
        Shot($"klein_{name}_ufer");
        Note($"Kleine Schwärme, {name} bei ({at.X}, {at.Z}): {s.Shoals.Small.FishCount} Fische in {s.Shoals.Small.All.Count} Trupps, vom Ufer aus {s.Shoals.Small.All.SelectMany(x => x.Fish).Count(f => (f.At - feet).Length < 9)} näher als 9 Blöcke");
        // Hinein zu ihnen: Der Blick bleibt, der Körper steht im Wasser
        if (s.Shoals.Small.All.Where(x => x.Shown > 0.9).OrderBy(x => (x.Head - ahead).Length).FirstOrDefault() is not { } troop)
        {
            Fail($"Kleine Schwärme: keine Fische im {name}");
            return;
        }
        var near = troop.Head;
        var stand = near + outward * -1.6;
        stand = stand with { Y = Math.Max(at.Y - 0.5, gen.GroundAt((int)Math.Floor(stand.X), (int)Math.Floor(stand.Z)).Height + 1) }; // auf dem Grund, nicht darin
        double fastest = 0;
        for (int k = 0; k < 3; k++)
        {
            await Still(s, stand, near, 0.22, () => fastest = Math.Max(fastest, s.Shoals.Small.All.SelectMany(x => x.Fish).Max(f => f.Velocity.Length)));
            Shot($"klein_{name}_flucht_{k + 1}");
        }
        if (fastest < 1.5) Fail($"Kleine Schwärme: sie fliehen nicht ({fastest:0.0} Blöcke je Sekunde)");
    }

    /// <summary>
    /// Fische, ein Schwarm und eine Schildkröte vor der tiefen Riffwand, einmal ohne das Restlicht im Wasser und einmal damit, von derselben Stelle.
    /// </summary>
    private async Task DeepWall(GameSession s)
    {
        var sight = WaterSights.First(v => v.Name == "riff_tief");
        var eye = new Vec3d(sight.X, sight.Y, sight.Z);
        double yaw = sight.Yaw * Math.PI / 180;
        var ahead = new Vec3d(Math.Cos(yaw), 0, Math.Sin(yaw));
        var side = new Vec3d(-ahead.Z, 0, ahead.X);
        Vec3d At(double far, double right, double up) => eye + ahead * far + side * right + new Vec3d(0, up, 0);
        var (body, to) = (eye - new Vec3d(0, 1.62, 0), At(10, 0, -1.2));
        s.Client.SendChat("/zeit 11");
        await Arrive(s, body);
        await Still(s, body, to, 6);
        s.Client.SendChat("/heilen");
        float heading = (float)Math.Atan2(-side.X, -side.Z);
        foreach (var (kind, far, right, up) in ((FishKind, double, double, double)[])
            [(FishKind.Parrotfish, 3.2, -1.1, -0.1), (FishKind.Surgeonfish, 3, 0.6, 0.3), (FishKind.Butterflyfish, 2.6, 0.1, -0.5), (FishKind.Butterflyfish, 2.8, -0.4, 0.35), (FishKind.Tuna, 8, 1.5, 1)])
            s.Server!.SpawnFishForTest(kind, At(far, right, up), 1, 0, heading);
        s.Server!.SpawnWaterCreaturesForTest(EntityKind.SeaTurtle, At(5, 3, -0.5), 1);
        if (s.Shoals.Life.AddForTest(s.Client.World, ShoalKind.Fusilier, At(7, 0.5, 0.5), 90) is null) Note("Riffwand: kein Platz für den Schwarm");
        await Still(s, body, to, 1.6);
        foreach (bool lit in (bool[])[false, true])
        {
            foreach (var m in (ShaderMaterial[])[BlockMaterials.Animals, BlockMaterials.Shoal, BlockMaterials.SmallLife])
                if (lit) m.SetShaderParameter("water_fill", default); // zurück auf den Wert im Shader
                else m.SetShaderParameter("water_fill", 0f);
            await Still(s, body, to, 0.1);
            Shot(lit ? "tief_mit" : "tief_ohne");
        }
        Note($"Riffwand: Auge {WorldConstants.SeaLevel + 0.9 - eye.Y:0.0} Blöcke unter der Fläche, {InView(s, eye, Math.Atan2(-ahead.X, -ahead.Z), -0.12)} im Bild");
    }

    /// <summary>Eine Möwe landet am Strand; jemand tritt heran, und sie fliegt auf.</summary>
    private async Task GullTakesWing(GameSession s, Vec3d at, Vec3d outward)
    {
        var server = s.Server!;
        await Arrive(s, at);
        server.RemoveWaterCreaturesForTest();
        await Until(() => s.Client.Entities.Values.All(e => e.Kind != EntityKind.Gull), 8, "alte Möwen fort");
        server.SpawnWaterCreaturesForTest(EntityKind.Gull, at, 1);
        int id = 0;
        await Until(() => (id = s.Client.Entities.Where(e => e.Value.Kind == EntityKind.Gull).Select(e => e.Key).FirstOrDefault()) != 0, 8, "Möwe am Strand");
        Vec3d Where() => s.Client.Entities.TryGetValue(id, out var e) ? e.Position + new Vec3d(0, 0.2, 0) : at;
        // Von weitem warten, bis sie irgendwo eine Weile sitzt
        var seat = Where();
        double sat = 0, waited = 0;
        for (double hurry = 0; sat < 1.5 && waited < 40; waited += GetProcessDeltaTime())
        {
            if ((hurry -= GetProcessDeltaTime()) <= 0 && sat <= 0)
            {
                hurry = 6;
                server.HurryWaterCreaturesForTest(EntityKind.Gull);
            }
            sat = s.Client.Entities.ContainsKey(id) && (Where() - seat).Length < 0.1 ? sat + GetProcessDeltaTime() : 0;
            if (sat <= 0) seat = Where();
            LookFrom(s, at, Where());
            s.Player.Body.Velocity = Vec3d.Zero;
            await Frame();
        }
        if (sat < 1.5) Fail("die Möwe setzte sich nicht");
        await Follow(s, Where, outward, 2.2, 0.4, 1);
        double from = Where().Y, most = 0;
        Shot("moewe_steht");
        server.CalmWaterCreaturesForTest = false;
        for (int k = 0; k < 4; k++)
        {
            await Follow(s, Where, outward, 2.6, 0.2, k == 0 ? 0.3 : 0.25);
            most = Math.Max(most, Where().Y - from);
            Shot($"moewe_auf_{k + 1}");
        }
        server.CalmWaterCreaturesForTest = true;
        Note($"Möwe: saß nach {waited:0} Sekunden, eine Sekunde nach dem Schreck {most:0.0} Blöcke hoch");
        if (most < 0.4) Fail($"die Möwe flog nicht auf ({most:0.0})");
    }

    /// <summary>Kahler Grund in der Nähe: Im Seegras sieht man weder Rochen noch Krake.</summary>
    private static BlockPos BareSand(GameSession s, BlockPos near)
    {
        var gen = s.Server!.Generator;
        BlockPos best = near;
        int most = -1;
        for (int dx = -24; dx <= 24; dx += 2)
        for (int dz = -24; dz <= 24; dz += 2)
        {
            var g = gen.GroundAt(near.X + dx, near.Z + dz);
            if (g.Water != near.Y || g.Water - g.Height is < 3 or > 12) continue;
            int bare = Enumerable.Range(-4, 9).Sum(i => Enumerable.Range(-4, 9).Count(j => gen.GroundAt(near.X + dx + i, near.Z + dz + j).Height == g.Height
                && s.Client.World.GetBlock(near.X + dx + i, g.Height + 1, near.Z + dz + j) == BlockIds.Water));
            if (bare > most) (most, best) = (bare, new BlockPos(near.X + dx, near.Y, near.Z + dz));
        }
        return best;
    }

    /// <summary>Der Wal kommt hoch und bläst: von oben gesehen.</summary>
    private async Task WhaleBlows(GameSession s, BlockPos at)
    {
        var server = s.Server!;
        int id = s.Client.Entities.Where(e => e.Value.Kind == EntityKind.Whale).Select(e => e.Key).FirstOrDefault();
        if (id == 0) return;
        int blows = s.Audio.PlayedCount(Sound.WhaleBlow);
        Vec3d Where() => s.Client.Entities.TryGetValue(id, out var e) ? e.Position : at.Center;
        server.HurryWaterCreaturesForTest(EntityKind.Whale);
        for (double t = 0; t < 45 && s.Audio.PlayedCount(Sound.WhaleBlow) == blows; t += GetProcessDeltaTime()) await From();
        if (s.Audio.PlayedCount(Sound.WhaleBlow) == blows) Fail("der Wal blies nicht");
        for (double t = 0; t < 0.45; t += GetProcessDeltaTime()) await From();
        Shot("meer_wal_blas");

        async Task From()
        {
            var w = Where();
            LookFrom(s, w with { X = w.X + 9, Y = at.Y + 2.2, Z = w.Z + 6 }, w with { Y = at.Y + 2 });
            s.Player.Body.Velocity = Vec3d.Zero;
            await Frame();
        }
    }

    /// <summary>Mit dem Dampfboot hinaus: Delfine kommen herbei, ziehen neben dem Bug her und springen.</summary>
    private async Task BoatWithDolphins(GameSession s, BlockPos at)
    {
        var server = s.Server!;
        await Arrive(s, at.Center + new Vec3d(0, 1.2, 0));
        server.RemoveWaterCreaturesForTest();
        double way = OpenWay(server.Generator, at, at.Y - 1);
        int id = server.SpawnBoatForTest(BoatKind.Steamer, at.Center with { Y = at.Y + 0.9 }, Math.Atan2(-Math.Cos(way), -Math.Sin(way)));
        await Until(() => s.Client.Boats.ContainsKey(id), 8, "Boot im Meer");
        s.Client.UseEntity(id);
        await Until(() => s.Client.Aboard is { Seat: 0 }, 8, "sitzt am Steuer");
        var boat = s.Client.Boats[id];
        await Drive(s, 2, () => Oars(1));
        if (server.SpawnWaterCreaturesForTest(EntityKind.Dolphin, at.Center with { Y = at.Y }, 4) == 0) Fail("Delfine fanden keinen Platz");
        double nearest = 99, leap = 0;
        await Drive(s, 9, () => Oars(1), () =>
        {
            foreach (var e in s.Client.Entities.Values.Where(e => e.Kind == EntityKind.Dolphin))
            {
                nearest = Math.Min(nearest, (e.Position - boat.Position).Length);
                leap = Math.Max(leap, e.Position.Y - at.Y - 0.9);
            }
        });
        for (int k = 0; k < 3; k++)
        {
            server.HurryWaterCreaturesForTest(EntityKind.Dolphin);
            await Drive(s, 1.1, () => Oars(1), () => leap = Math.Max(leap, s.Client.Entities.Values.Where(e => e.Kind == EntityKind.Dolphin).Select(e => e.Position.Y - at.Y - 0.9).DefaultIfEmpty(0).Max()));
            await Outside(s, boat, new Vec3d(7, 3, -6), new Vec3d(0, 0.4, -1.5), $"meer_boot_{k + 1}");
        }
        Note($"Delfine am Boot: bis auf {nearest:0.0} Blöcke heran, Sprung bis {leap:0.0} über die Fläche, Tempo des Boots {boat.Speed:0.0}");
        if (nearest > 6) Fail($"die Delfine kamen nicht ans Boot ({nearest:0.0})");
        s.Player.ProbeInput = default(MoveInput);
        server.RemoveBoatForTest(id);
        await Until(() => s.Client.Aboard is null, 4, "ausgestiegen");
        s.Player.ProbeInput = null;
    }
}
