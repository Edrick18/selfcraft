using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content.Trade;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Landschaft aus Fassung 0.41. <c>LandFarOpen</c>: Felsbogen, Felsdach, Brücke und Aquädukt aus drei Entfernungen, einmal als echte Chunks und einmal als Fernland.
/// <c>LandHoles</c>: Einsturztrichter von oben, von weitem und vom Grund, dazu ihre Pflanzen; <c>LandRocks</c>: Felspfeiler im Meer; <c>LandTreehouse</c>: Händler im Baumhaus, außen,
/// auf der Treppe, auf der Bühne und in der Kammer.
/// </summary>
public partial class Probe
{
    private async Task LandFarOpen(GameSession s)
    {
        var gen = s.Server!.Generator;
        var home = s.Player.WorldPosition;
        int hx = (int)home.X, hz = (int)home.Z;
        ClearDay(s);
        var before = new[] { GameOptions.ViewDistance, GameOptions.FarLand, GameOptions.Clouds, GameOptions.Sway }.Select(o => (o, GameSettings.Options[o])).ToArray();
        GameSettings.Set(GameOptions.Clouds, 0);
        GameSettings.Set(GameOptions.Sway, 0);
        GameSettings.Set(GameOptions.ViewDistance, 12);
        GameSettings.Set(GameOptions.FarLand, 2048);
        s.Hud.Visible = false;

        var spots = new List<(string Name, Vec3d Middle, double Yaw)>();
        foreach (var kind in new[] { OverhangKind.Arch, OverhangKind.Roof })
            foreach (var (b, k) in LandGrid(hx, hz, TerrainGenerator.OverhangCell, 5000)
                .Select(p => gen.OverhangIn((int)Math.Floor(p.X / (double)TerrainGenerator.OverhangCell), (int)Math.Floor(p.Z / (double)TerrainGenerator.OverhangCell)))
                .OfType<Overhang>().Where(b => b.Kind == kind).Take(2).Select((b, k) => (b, k)))
                spots.Add(($"{(kind == OverhangKind.Arch ? "bogen" : "felsdach")}_{k}", new Vec3d(b.X + 0.5, b.Level + 6, b.Z + 0.5), OpenSide(gen, b)));
        var sites = LandGrid(hx, hz, StructureSites.CellSize, 9000).Select(p => gen.Structures.Sites!.SiteOfCell((int)Math.Floor(p.X / (double)StructureSites.CellSize), (int)Math.Floor(p.Z / (double)StructureSites.CellSize)))
            .OfType<BuiltSite>();
        foreach (var (kind, name) in new[] { (SiteKind.Bridge, "bruecke"), (SiteKind.Aqueduct, "aquaedukt") })
        {
            if (sites.FirstOrDefault(c => c.Kind == kind) is not { } site) { Fail($"Ferne: {name} fehlt im Umkreis"); continue; }
            var part = site.Parts.OrderByDescending(p => p.Def.Up).First(p => !p.Def.Key.Contains("tower"));
            bool alongX = site.MaxX - site.MinX > site.MaxZ - site.MinZ;
            spots.Add((name, new Vec3d(part.X, part.GroundY + part.Def.Up / 2.0, part.Z), Clearer(gen, part.X, part.Z, part.GroundY, alongX ? 0 : Math.PI / 2)));
        }
        if (spots.Count < 6) Fail($"Ferne: nur {spots.Count} Stellen");
        foreach (var (name, middle, yaw) in spots)
        {
            double best = yaw;
            foreach (int away in new[] { 140, 300, 560 })
            {
                var stand = new Vec3d(Math.Floor(middle.X + Math.Sin(best) * away) + 0.5, 0, Math.Floor(middle.Z + Math.Cos(best) * away) + 0.5);
                double foot = Math.Max(gen.SurfaceHeight((int)stand.X, (int)stand.Z), WorldConstants.SeaLevel) + 1, eye = LandEye(gen, middle, best, away);
                eye = Math.Max(Math.Min(eye, middle.Y + away * 0.2), foot + 6);
                await ReachFar(s, stand with { Y = eye - 1.6 });
                s.Client.SendChat("/zeit 11");
                await Seconds(1);
                var here = stand.ToBlockPos().Chunk;
                foreach (var (look, only) in new[] { ("echt", (int?)null), ("fern", (int?)2) })
                {
                    if (look == "echt" && away > 330) continue; // so weit gibt es keine Chunks
                    s.FarLand.RealOnlyForTest = only is { } c ? (here.X, here.Z, c) : null;
                    await Frame();
                    await Until(() => s.FarLand.Settled && s.Renderer.UnfinishedForTest == 0, 60, $"{name}: alles gebaut");
                    await LandView(s, stand with { Y = eye }, middle, $"ferne_{name}_{away}_{look}", (float)(2 * Math.Atan(34.0 / away) * 180 / Math.PI), 0.6);
                }
                s.FarLand.RealOnlyForTest = null;
            }
            Note($"Ferne, {name}: Mitte {middle}, Blick aus {yaw:0.00}; {s.FarLand.LevelsForTest}");
        }
        s.Hud.Visible = true;
        foreach (var (o, v) in before) GameSettings.Set(o, v);
        await ReachPlace(s, home);
    }

    /// <summary>Augenhöhe, aus der so weit entfernt nichts vor einer Stelle steht: leicht von oben, aber flach genug, um unter den Fels zu sehen.</summary>
    private static double LandEye(TerrainGenerator gen, Vec3d middle, double yaw, int away)
    {
        double sx = middle.X + Math.Sin(yaw) * away, sz = middle.Z + Math.Cos(yaw) * away, eye = Math.Max(gen.SurfaceHeight((int)sx, (int)sz), WorldConstants.SeaLevel) + 4; // Fuß und drei darüber
        for (int d = 10; d < away - 24; d += 4)
        {
            int x = (int)(sx - Math.Sin(yaw) * d), z = (int)(sz - Math.Cos(yaw) * d);
            double over = gen.SurfaceHeight(x, z) + 14; // über die Bäume hinweg
            eye = Math.Max(eye, middle.Y + (over - middle.Y) * away / (away - d));
        }
        return eye;
    }

    /// <summary>Von welcher Seite sieht man über das niedrigste Land hinweg auf eine Stelle, quer zu ihr: aus der einen oder aus der Gegenrichtung?</summary>
    private static double Clearer(TerrainGenerator gen, int x, int z, int level, double yaw)
    {
        double Over(double a) => Enumerable.Range(2, 28).Max(i => gen.SurfaceHeight(x + (int)(Math.Sin(a) * i * 10), z + (int)(Math.Cos(a) * i * 10)) - level - i * 1.0);
        return Over(yaw) <= Over(yaw + Math.PI) ? yaw : yaw + Math.PI;
    }

    /// <summary>Die offene Seite eines Felskörpers: durch den Bogen hindurch, unter das Dach hinein.</summary>
    private static double OpenSide(TerrainGenerator gen, Overhang b)
    {
        double best = double.MinValue, yaw = 0;
        for (int n = 0; n < 24; n++)
        {
            double a = n * Math.PI / 12, open = 0;
            for (int d = 1; d < 22; d++)
            {
                int x = b.X + (int)(Math.Sin(a) * d), z = b.Z + (int)(Math.Cos(a) * d), h = gen.SurfaceHeight(x, z);
                if (b.Kind == OverhangKind.Arch) open -= b.At(x, z) != 0 ? 20 : 0;
                open -= b.Solid(x, h + 1, z) || b.Solid(x, h + 2, z) ? 6 : h > b.Level ? h - b.Level : 0;
                if (b.Kind != OverhangKind.Arch && b.At(x, z) != 0) open += 2;
            }
            if (open > best) (best, yaw) = (open, a);
        }
        return b.Kind == OverhangKind.Arch ? Clearer(gen, b.X, b.Z, b.Level, yaw) : yaw;
    }

    /// <summary>
    /// Der Spieler steht an einer Stelle, alles ist geladen und gebaut. Auf dem Wasser bekommt er einen Stein unter die Füße (unter der Fläche wäre das ganze Bild trüb und er
    /// ertränke), steht dort ein Baum, rückt er daneben.
    /// </summary>
    private async Task LandStand(GameSession s, double x, double y, double z, string name)
    {
        if (s.Client.Stats is { Health: <= 0 }) s.Client.Respawn();
        await Seconds(0.3);
        s.Server!.SetHealthForTest("Probe", 100);
        var at = new Vec3d(x, y, z);
        await RuinsStand(s, at);
        var body = new EntityBody(0.3, 1.8);
        var free = LandGrid(0, 0, 1, 4).Select(d => at + new Vec3d(d.X, 0, d.Z)).Append(at).OrderBy(p => (p - at).Length)
            .FirstOrDefault(p => !body.Collides(s.Client.World, p) && !BlockRegistry.IsLiquid(s.Client.World.GetBlock(p.ToBlockPos())), at);
        var below = (free with { Y = y - 1 }).ToBlockPos();
        bool gap = !BlockRegistry.IsSolid(s.Client.World.GetBlock(below));
        if (gap) await ClutterSet(s, [(below, BlockIds.Stone)], $"{name}: Tritt");
        if ((free - at).Length > 0.1 || gap) await RuinsStand(s, free);
        s.Server!.SetHealthForTest("Probe", 100);
        await Seconds(5);
        s.Client.SendChat("/zeit 11");
        await RuinsSettle(s);
        await Until(() => s.FarLand.Settled, 60, $"{name}: Fernland vollständig");
        await Seconds(1);
    }

    /// <summary>Wie viel zwischen einem Auge und einem Ziel im Weg steht, vorn am schlimmsten.</summary>
    private static double LandHidden(GameSession s, Vec3d eye, Vec3d goal)
    {
        double sum = 0;
        for (int i = 0; i < 64; i++)
            foreach (var off in new[] { default, new Vec3d(0.8, 0, 0.8), new Vec3d(-0.8, 0, -0.8), new Vec3d(0, 0.8, 0), new Vec3d(0, -0.8, 0) })
                if (BlockRegistry.IsSolid(s.Client.World.GetBlock((eye + (goal - eye) * (i / 80.0) + off * (0.5 + i / 16.0)).ToBlockPos()))) sum += i < 24 ? 3 : 1;
        return sum;
    }

    private static int LandTop(TerrainGenerator gen, double x, double z) => gen.GroundAt((int)Math.Floor(x), (int)Math.Floor(z)) is var g && g.Flooded ? g.Water : g.Height;

    private async Task LandHoles(GameSession s)
    {
        var gen = s.Server!.Generator;
        var home = s.Player.WorldPosition;
        ClearDay(s);
        var before = new[] { GameOptions.ViewDistance, GameOptions.FarLand }.Select(o => (o, GameSettings.Options[o])).ToArray();
        GameSettings.Set(GameOptions.ViewDistance, 10);
        GameSettings.Set(GameOptions.FarLand, 1024);
        s.Hud.Visible = false;
        var all = LandGrid((int)home.X, (int)home.Z, TerrainGenerator.SinkCell, 14000)
            .Select(p => gen.SinkholeIn((int)Math.Floor(p.X / (double)TerrainGenerator.SinkCell), (int)Math.Floor(p.Z / (double)TerrainGenerator.SinkCell))).OfType<Sinkhole>()
            .OrderBy(h => h.Away(home.X, home.Z)).ToList();
        foreach (var (name, hole) in new[] { ("stufen", all.FirstOrDefault(h => !h.Steep && h.Pool <= 0)), ("stufensee", all.FirstOrDefault(h => !h.Steep && h.Pool > 0)), ("schacht", all.FirstOrDefault(h => h.Steep)) })
        {
            if (hole is null) { Fail($"Trichter: {name} fehlt im Umkreis"); continue; }
            Note($"Trichter {name}: ({hole.X}, {hole.Floor}, {hole.Z}), Rand {hole.Rim:0}, Sohle {hole.Inner:0}, Tiefe {hole.Depth:0}, See {hole.Pool:0}, {gen.MeanTemperature?.Invoke(hole.X, hole.Z):0} °C, {hole.Away(home.X, home.Z):0} Blöcke von der Landestelle");
            double rx = hole.X + hole.Rim + 5, rz = hole.Z + 0.5;
            await LandStand(s, rx, LandTop(gen, rx, rz) + 1.05, rz, name);
            var middle = new Vec3d(hole.X, hole.Floor + 2, hole.Z);
            double top = hole.Top;
            // vom Rand hinein, von dort, wo am wenigsten Laub davor hängt
            Vec3d Rim(int k)
            {
                double a = k * Math.PI / 12, x = hole.X + Math.Cos(a) * (hole.Rim + 2), z = hole.Z + Math.Sin(a) * (hole.Rim + 2);
                return new Vec3d(x, LandTop(gen, x, z) + 2.7, z);
            }
            await LandView(s, Enumerable.Range(0, 24).Select(Rim).MinBy(eye => LandHidden(s, eye, middle)), middle, $"trichter_{name}_rand", 75, 0.8);
            await LandView(s, new Vec3d(hole.X + 1, top + hole.Rim * 1.7, hole.Z + 1), middle, $"trichter_{name}_oben", 66, 0.8);
            await LandView(s, new Vec3d(hole.X - hole.Rim * 1.6, top + hole.Rim * 0.9, hole.Z + hole.Rim * 0.9), middle with { Y = hole.Floor + hole.Depth * 0.4 }, $"trichter_{name}_schraeg", 66, 0.8);
            // unten: vom Rand der Sohle quer hinüber
            double bx = hole.X - hole.Inner * 0.9, bz = hole.Z + 0.5;
            await LandStand(s, bx, LandTop(gen, bx, bz) + 1.05, bz, name);
            await LandView(s, new Vec3d(bx, LandTop(gen, bx, bz) + 2.7, bz), new Vec3d(hole.X + hole.Inner, hole.Floor + 6, hole.Z - 4), $"trichter_{name}_grund", 78, 0.8);
            await LandView(s, new Vec3d(bx, LandTop(gen, bx, bz) + 2.7, bz), new Vec3d(bx + 5, LandTop(gen, bx + 5, bz + 3) + 1, bz + 3), $"trichter_{name}_pflanzen", 60, 0.8);
            // aus der Ferne, als Fernland
            double fx = hole.X + 330, fz = hole.Z + 60;
            await LandStand(s, fx, LandTop(gen, fx, fz) + 1.05, fz, name);
            await LandView(s, new Vec3d(fx, top + 150, fz), middle with { Y = top - 4 }, $"trichter_{name}_fern", 28, 0.8);
        }
        s.Hud.Visible = true;
        await SinkShow(s, home);
        foreach (var (o, v) in before) GameSettings.Set(o, v);
        await ReachPlace(s, home);
    }

    /// <summary>Frauenhaarfarn und Mondviole im Beet, im Topf, als Symbol, in der Hand und am Boden.</summary>
    private async Task SinkShow(GameSession s, Vec3d home)
    {
        var server = s.Server!;
        await ReachPlace(s, home);
        var (cx, g, cz) = await ClutterGround(s, 24, 12);
        s.Hud.Visible = false;
        await RuinsStand(s, new Vec3d(cx + 0.5, g + 1.01, cz + 9.5));
        var put = new List<(BlockPos, ushort)>();
        for (int x = -4; x <= 4; x++)
        for (int z = -3; z <= 0; z++) put.Add((new BlockPos(cx + x, g + 1, cz + z), x < 0 ? SinkPlants.Maidenhair : x > 0 ? SinkPlants.Honesty : BlockIds.Air));
        await ClutterSet(s, put, "Trichterpflanzen");
        await LandView(s, new Vec3d(cx + 0.5, g + 2.7, cz + 4.2), new Vec3d(cx + 0.5, g + 1.3, cz - 1), "trichterpflanzen_beet", 65);
        await LandView(s, new Vec3d(cx - 1.4, g + 2.1, cz + 2), new Vec3d(cx - 1.6, g + 1.4, cz), "trichterpflanzen_farn", 50);
        await LandView(s, new Vec3d(cx + 2.4, g + 2.1, cz + 2), new Vec3d(cx + 2.6, g + 1.5, cz), "trichterpflanzen_viole", 50);
        s.Hud.Visible = true;
        ushort[] items = [SinkPlants.Maidenhair, SinkPlants.Honesty];
        for (int i = 0; i < items.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(items[i], 8));
        await Until(() => s.Client.Inventory[1].Id == items[1], 5, "Pflanzen im Rucksack");
        s.SetInventoryOpen(true);
        await Seconds(1.2);
        Shot("trichterpflanzen_symbole");
        s.SetInventoryOpen(false);
        for (int slot = 0; slot < 2; slot++)
        {
            s.Client.SelectSlot(slot);
            await Seconds(0.8);
            Shot($"trichterpflanzen_hand_{slot}");
            s.Client.Drop(wholeStack: false);
        }
        await Seconds(1.5);
        Shot("trichterpflanzen_boden");
        server.ClearInventoryForTest("Probe");
        await ClutterSet(s, [.. put.Select(p => (p.Item1, BlockIds.Air))], "abräumen");
    }

    private async Task LandRocks(GameSession s)
    {
        var server = s.Server!;
        var gen = server.Generator;
        var home = s.Player.WorldPosition;
        ClearDay(s);
        var before = new[] { GameOptions.ViewDistance, GameOptions.FarLand }.Select(o => (o, GameSettings.Options[o])).ToArray();
        GameSettings.Set(GameOptions.ViewDistance, 10);
        GameSettings.Set(GameOptions.FarLand, 1024);
        s.Hud.Visible = false;
        var all = LandGrid((int)home.X, (int)home.Z, TerrainGenerator.PillarCell, 16000)
            .Select(p => gen.PillarsIn((int)Math.Floor(p.X / (double)TerrainGenerator.PillarCell), (int)Math.Floor(p.Z / (double)TerrainGenerator.PillarCell))).OfType<PillarGroup>()
            .OrderBy(p => Math.Pow(p.X - home.X, 2) + Math.Pow(p.Z - home.Z, 2)).ToList();
        foreach (var (name, group) in new[] { ("einzeln", all.FirstOrDefault(g => g.Pillars.Length == 1)), ("gruppe", all.FirstOrDefault(g => g.Pillars.Length >= 4)) })
        {
            if (group is null) { Fail($"Felspfeiler: {name} fehlt im Umkreis"); continue; }
            var big = group.Pillars.MaxBy(p => p.Rise);
            double peak = LandTop(gen, big.X, big.Z), sea = WorldConstants.SeaLevel, away = group.Reach + 26;
            Note($"Felspfeiler {name}: ({group.X}, {group.Z}), {group.Pillars.Length} Pfeiler, der höchste {peak - sea:0} über dem Meer, {gen.MeanTemperature?.Invoke(group.X, group.Z):0} °C, {Math.Sqrt(Math.Pow(group.X - home.X, 2) + Math.Pow(group.Z - home.Z, 2)):0} Blöcke von der Landestelle");
            await LandStand(s, big.X, peak + 1.05, big.Z, name);
            var at = new Vec3d(big.X, sea + (peak - sea) * 0.5, big.Z);
            await LandView(s, new Vec3d(big.X + 20 + big.Radius, sea + 2.4, big.Z + 12), at, $"pfeiler_{name}_nah", 75, 0.8);
            await LandView(s, new Vec3d(group.X + away, sea + 24, group.Z + away * 0.5), new Vec3d(group.X, sea + 8, group.Z), $"pfeiler_{name}_weit", 65, 0.8);
            await LandView(s, new Vec3d(group.X + 1, peak + group.Reach + 20, group.Z + 1), new Vec3d(group.X, sea, group.Z), $"pfeiler_{name}_oben", 75, 0.8);
            await LandView(s, new Vec3d(big.X + 9, peak + 6, big.Z + 9), new Vec3d(big.X, peak + 0.5, big.Z), $"pfeiler_{name}_gipfel", 65, 0.8);
            int came = server.SpawnWaterCreaturesForTest(EntityKind.Gull, new Vec3d(big.X + big.Radius + 7, sea, big.Z), 4);
            if (came < 3) Fail($"Felspfeiler {name}: nur {came} Möwen erschienen");
            await Seconds(25);
            await LandView(s, new Vec3d(big.X + 17, peak + 3, big.Z + 17), new Vec3d(big.X, peak + 4, big.Z), $"pfeiler_{name}_moewen", 65, 0.8);
            int near = server.CreaturesNearForTest(new Vec3d(big.X, peak, big.Z), 34).Count(e => e.Kind == EntityKind.Gull);
            Note($"Felspfeiler {name}: {near} Möwen am Gipfel");
            if (near < 3) Fail($"Felspfeiler {name}: nur {near} Möwen blieben");
            double fx = group.X + 330;
            await LandStand(s, fx, Math.Max(LandTop(gen, fx, group.Z), sea) + 1.05, group.Z, name);
            await LandView(s, new Vec3d(fx, sea + 40, group.Z), new Vec3d(group.X, sea + 8, group.Z), $"pfeiler_{name}_fern", 30, 0.8);
        }
        s.Hud.Visible = true;
        foreach (var (o, v) in before) GameSettings.Set(o, v);
        await ReachPlace(s, home);
    }

    /// <summary>Geht mit gedrückter Vorwärtstaste zu einer Stelle, ohne zu springen; falsch, wenn die Figur nicht hinkommt.</summary>
    private async Task<bool> LandWalk(GameSession s, Vec3d to)
    {
        bool there = false;
        s.Player.ProbeInput = new MoveInput(1, 0, false, false, false);
        for (var end = DateTime.UtcNow.AddSeconds(6); DateTime.UtcNow < end && !there;)
        {
            var way = to - s.Player.Body.Position;
            s.Player.Body.Yaw = Math.Atan2(-way.X, -way.Z);
            there = way.X * way.X + way.Z * way.Z < 0.12;
            await Frame();
        }
        s.Player.ProbeInput = null;
        await Seconds(0.2);
        return there;
    }

    private async Task LandTreehouse(GameSession s)
    {
        var gen = s.Server!.Generator;
        var home = s.Player.WorldPosition;
        ClearDay(s);
        var camps = gen.TradeCampsWithin((int)home.X, (int)home.Z, 14000).Where(c => c.Type == CampType.Treehouse)
            .OrderBy(c => Math.Pow(c.X - home.X, 2) + Math.Pow(c.Z - home.Z, 2)).GroupBy(c => c.Look).Select(g => g.First()).ToList();
        if (camps.Count < 3) Fail($"Baumhaus: nur {camps.Count} Fassungen im Umkreis");
        foreach (var camp in camps)
        {
            string name = $"baumhaus_{camp.Look}";
            Note($"Baumhaus {camp.Look}: {camp.Kind} bei {camp.Counter}, {gen.MeanTemperature?.Invoke(camp.X, camp.Z):0} °C, {Math.Sqrt(Math.Pow(camp.X - home.X, 2) + Math.Pow(camp.Z - home.Z, 2)):0} Blöcke von der Landestelle");
            Vec3d At(double x, double y, double z)
            {
                var (a, b, c) = (camp.World(0, 0, 0).Center, camp.World(1, 0, 0).Center, camp.World(0, 0, 1).Center);
                return new Vec3d(a.X + (b.X - a.X) * x + (c.X - a.X) * z, a.Y - 0.5 + y, a.Z + (b.Z - a.Z) * x + (c.Z - a.Z) * z);
            }
            s.Hud.Visible = false;
            var foot = At(3, 1.05, 7);
            await LandStand(s, foot.X, foot.Y, foot.Z, name);
            var front = Enumerable.Range(0, 60).Select(k => (A: -0.5 + (k % 12) * 0.2, H: 3.0 + k / 12 * 3)).Select(k => At(Math.Sin(k.A) * 22, k.H, Math.Cos(k.A) * 22)).MinBy(eye => LandHidden(s, eye, At(0, 10, 0)));
            await LandView(s, front, At(0, 11, 0), $"{name}_aussen", 75, 0.8);
            var side = Enumerable.Range(0, 96).Select(k => (A: (k % 24) * Math.PI / 12, H: 12.0 + k / 24 * 5)).Select(k => At(Math.Sin(k.A) * 26, k.H, Math.Cos(k.A) * 26))
                .Where(eye => (eye - front).Length > 20).MinBy(eye => LandHidden(s, eye, At(0, 12, 0)));
            await LandView(s, side, At(0, 11, 0), $"{name}_seite", 75, 0.8);
            await LandView(s, At(5.5, 2.7, 8.4), At(6.5, 8, -2), $"{name}_treppe", 75, 0.8);
            // mit den eigenen Beinen hinauf: jede Stufe betreten, dann vor den Tresen
            bool up = true;
            foreach (var (x, z) in new[] { (6.5, 6.4), (6.5, 3.0), (6.5, 0.0), (6.5, -3.0), (3.6, -3.0), (3.4, 3.3), (0.0, 3.3) }) 
            {
                if (await LandWalk(s, At(x, 0, z))) continue;
                Note($"Baumhaus {camp.Look}: nicht bis ({x}, {z}) gekommen, der Weg endet bei {s.Player.WorldPosition - At(0, 0, 0)}");
                up = false;
            }
            var feet = s.Player.WorldPosition;
            if (!up || feet.Y < camp.World(0, camp.Floor, 0).Y - 0.1) Fail($"Baumhaus {camp.Look}: zu Fuß nicht oben angekommen, sondern bei {feet}");
            await Until(() => s.TraderFigures is { Count: > 0 }, 10, "Händlerfigur");
            await LandView(s, At(0.2, camp.Floor + 1.7, 4.2), At(0, camp.Floor + 1.1, 0), $"{name}_tresen", 75, 0.8);
            await LandView(s, At(4.3, camp.Floor + 2.4, 4.3), At(-3, camp.Floor + 0.4, -3), $"{name}_buehne", 80, 0.8);
            await LandView(s, At(-3, camp.Floor + 1.7, -2.6), At(-3.6, camp.Floor + 0.6, -6), $"{name}_kammer", 80, 0.8);
            await LandView(s, At(4.4, camp.Floor + 1.8, -1.6), At(3.2, camp.Floor + 0.5, -6), $"{name}_sitzplatz", 75, 0.8);
            s.Client.SendChat("/zeit 22");
            await Seconds(2);
            await LandView(s, front, At(0, 9, 0), $"{name}_nacht", 75, 0.8);
            s.Client.SendChat("/zeit 11");
            s.Hud.Visible = true;
        }
        await ReachPlace(s, home);
    }
}
