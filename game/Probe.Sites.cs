using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Friedhof und alte Orte: <c>GraveShow</c> stellt Grabsteine, Zäune, Bänke und Schmuck aus, <c>GraveItems</c> zeigt sie im Rucksack und in der Hand,
/// <c>SiteLook</c> besucht Dorfruine, Friedhof, Brücke und Aquädukt der echten Welt (je nah, fern und von oben), <c>SiteClimates</c> Dörfer in anderen
/// Klimazonen, <c>SiteSmall</c> die kleinen Orte (Badehaus, Theater, Klostergarten, Vorratslager im Eis).
/// </summary>
public partial class Probe
{
    private Task SiteShot(GameSession s, Vec3d eye, Vec3d look, string name, double fov = 62) =>
        Closeup(s, () => (s.Renderer.ToLocal(eye), s.Renderer.ToLocal(look)), name, (float)fov, 0.8);

    private async Task GraveShow(GameSession s)
    {
        var (cx, g, cz) = await ClutterGround(s, 48, 14);
        s.Hud.Visible = false;
        await RuinsStand(s, new Vec3d(cx + 0.5, g + 1.01, cz + 12.5));
        const int y = 1;
        // jede Form in zehn Gesteinen
        for (int form = 0; form < Graves.Forms; form++)
        {
            var row = Enumerable.Range(0, Graves.RockCount).Select(r => (new BlockPos(cx - 9 + r * 2, g + y, cz), Graves.Stone(r, (GraveForm)form, 0))).ToList();
            await ClutterSet(s, row, "Grabsteine");
            await SiteShot(s, new Vec3d(cx - 4.5, g + 3.1, cz + 5.2), new Vec3d(cx - 4.5, g + 1.4, cz + 0.4), $"grab_{(GraveForm)form}_a");
            await SiteShot(s, new Vec3d(cx + 5.5, g + 3.1, cz + 5.2), new Vec3d(cx + 5.5, g + 1.4, cz + 0.4), $"grab_{(GraveForm)form}_b");
            await ClutterSet(s, [.. row.Select(p => (p.Item1, BlockIds.Air))], "abräumen");
        }
        // aus der Nähe: die fünf Formen und die einzelnen Stücke, einmal schräg von hinten
        var near = new List<(BlockPos, ushort)>();
        for (int f = 0; f < Graves.Forms; f++) near.Add((new BlockPos(cx - 4 + f * 2, g + y, cz), Graves.Stone(1, (GraveForm)f)));
        ushort[] single = [Graves.WoodCross, Graves.IronCross, Graves.Wreath, Graves.Candle, Graves.CandleLit, Graves.Urn, Graves.Bench(4), Graves.Bench(4)];
        for (int k = 0; k < single.Length; k++) near.Add((new BlockPos(cx - 5 + k + (k < 6 ? k / 2 : 2), g + y, cz + 4), single[k]));
        await ClutterSet(s, near, "Einzelstücke");
        await SiteShot(s, new Vec3d(cx + 0.5, g + 2.6, cz + 3.4), new Vec3d(cx + 0.5, g + 1.4, cz + 0.4), "grab_nah", 74);
        await SiteShot(s, new Vec3d(cx + 3.5, g + 2.8, cz - 3.4), new Vec3d(cx + 0.5, g + 1.4, cz + 0.5), "grab_hinten", 70);
        await SiteShot(s, new Vec3d(cx - 0.5, g + 2.9, cz + 8), new Vec3d(cx - 0.5, g + 1.2, cz + 4.4), "grab_stuecke", 74);
        await ClutterSet(s, [.. near.Select(p => (p.Item1, BlockIds.Air))], "abräumen");
        // Zäune: je Gestein ein Stück mit Pfeilern, dazu Ecke, Tor und der rostige
        var fence = new List<(BlockPos, ushort)>();
        for (int r = 0; r < Graves.RockCount; r++)
            for (int k = 0; k < 4; k++)
                fence.Add((new BlockPos(cx - 9 + r % 5 * 4 + k, g + y, cz + (r < 5 ? 0 : 5)), k == 0 ? Graves.Pillar(r) : Graves.Fence(r)));
        for (int k = 0; k < 9; k++)
            fence.Add((new BlockPos(cx - 5 + k, g + y, cz - 6), k is 0 or 8 or 3 or 5 ? Graves.Pillar(0) : k == 4 ? BlockIds.IronGate : Graves.RustyFence));
        for (int k = 1; k < 4; k++) fence.Add((new BlockPos(cx - 5, g + y, cz - 6 + k), Graves.RustyFence));
        await ClutterSet(s, fence, "Zäune");
        await SiteShot(s, new Vec3d(cx - 3, g + 3.4, cz + 10.5), new Vec3d(cx - 1, g + 1.2, cz + 2), "zaun_gesteine", 72);
        await SiteShot(s, new Vec3d(cx + 6, g + 3.4, cz + 9.5), new Vec3d(cx + 5, g + 1.2, cz + 2), "zaun_gesteine_2", 72);
        await SiteShot(s, new Vec3d(cx + 1.5, g + 3, cz - 1.4), new Vec3d(cx - 1, g + 1.4, cz - 5.5), "zaun_rostig", 70);
        // Licht bei Nacht
        s.Client.SendChat("/zeit 23");
        await ClutterSet(s, [(new BlockPos(cx, g + y, cz - 9), Graves.CandleLit), (new BlockPos(cx + 1, g + y, cz - 9), Graves.Stone(3, GraveForm.Round)), (new BlockPos(cx + 2, g + y, cz - 9), Graves.Candle)], "Licht");
        await Seconds(1);
        await SiteShot(s, new Vec3d(cx + 1.5, g + 2.6, cz - 6.2), new Vec3d(cx + 1.2, g + 1.4, cz - 8.6), "grab_nacht", 66);
        s.Client.SendChat("/zeit 11");
        s.Hud.Visible = true;
    }

    private async Task GraveItems(GameSession s)
    {
        var server = s.Server!;
        await ClutterGround(s, 80, 6);
        var items = Graves.Items.ToList();
        for (int page = 0; page * 30 < items.Count; page++)
        {
            server.ClearInventoryForTest("Probe");
            var part = items.Skip(page * 30).Take(30).ToList();
            for (int i = 0; i < part.Count; i++) server.SetSlotForTest("Probe", i, new ItemStack(part[i], 1));
            await Until(() => s.Client.Inventory[part.Count - 1].Id == part[^1], 5, "Grabsteine im Rucksack");
            await Seconds(0.3);
            s.SetInventoryOpen(true);
            await Seconds(1.2);
            Shot($"symbole_{page}");
            s.SetInventoryOpen(false);
            await Seconds(0.3);
        }
        foreach (ushort id in new ushort[] { Graves.Stone(0, GraveForm.Round), Graves.Stone(2, GraveForm.Cross), Graves.Stone(5, GraveForm.Slab), Graves.Bench(0), Graves.Fence(0), Graves.Pillar(0), Graves.WoodCross, Graves.IronCross, Graves.Wreath, Graves.CandleLit, Graves.Urn })
        {
            server.ClearInventoryForTest("Probe");
            server.SetSlotForTest("Probe", 0, new ItemStack(id, 1));
            await Until(() => s.Client.Inventory[0].Id == id, 3, $"{id} im Fach");
            s.Client.SelectSlot(0);
            await Seconds(0.7);
            Shot($"hand_{BlockRegistry.Get(id).Key}");
        }
        server.ClearInventoryForTest("Probe");
        // hinsetzen auf der Steinbank
        var at = s.Player.WorldPosition.ToBlockPos().Offset(0, 0, -2);
        await ClutterSet(s, [.. from x in Enumerable.Range(-3, 9) from z in Enumerable.Range(-3, 9) from y in Enumerable.Range(0, 3)
            let p = at.Offset(x, y, z) select (p, p == at || p == at.Offset(1, 0, 0) ? Graves.Bench(0) : BlockIds.Air)], "Bank");
        s.Client.UseBlock(at);
        await Until(() => s.Client.OwnSeat is not null, 3, "sitzt auf der Steinbank");
        await Seconds(1.2);
        Note($"Steinbank: der Spieler steht bei {s.Player.WorldPosition}, die Bank bei {at}");
        Shot("bank_sitzen");
        await SiteShot(s, at.Center + new Vec3d(3.2, 1.6, 3.4), at.Center, "bank_seite", 60);
    }

    /// <summary>Alle Orte einer Art in der Nähe von (x, z), die nächsten zuerst.</summary>
    private static List<BuiltSite> SitesAround(TerrainGenerator gen, SiteKind kind, int x, int z, int cells)
    {
        const int cell = StructureSites.CellSize;
        var found = new List<BuiltSite>();
        for (int cz = z / cell - cells; cz <= z / cell + cells; cz++)
        for (int cx = x / cell - cells; cx <= x / cell + cells; cx++)
            if (gen.InWorld(cx * cell, cz * cell) && gen.Structures.Sites!.SiteOfCell(cx, cz) is { } site && site.Kind == kind) found.Add(site);
        return [.. found.OrderBy(f => Math.Pow(f.X - x, 2) + Math.Pow(f.Z - z, 2))];
    }

    /// <summary>Hinstellen und warten, bis alles da ist; dann nah, fern und von oben. Die Kamera bleibt über dem Gelände.</summary>
    private async Task SiteViews(GameSession s, string name, int x, int z, int ground, int radius, int high, bool alongX = true, Vec3d? foot = null)
    {
        var gen = s.Server!.Generator;
        double Over(double px, double pz, double up) => Math.Max(Math.Max(gen.SurfaceHeight((int)px, (int)pz), WorldConstants.SeaLevel), ground) + up;
        Vec3d Out(double along, double side) => alongX ? new(x + along, 0, z + side) : new(x + side, 0, z + along);
        var stand = Out(0, radius + 6);
        s.Hud.Visible = false;
        if (foot is { } dry) await RuinsStand(s, dry);
        else await RuinsStand(s, new Vec3d(stand.X + 0.5, Math.Max(gen.SurfaceHeight((int)stand.X, (int)stand.Z), WorldConstants.SeaLevel) + 1.5, stand.Z + 0.5));
        await RuinsSettle(s);
        await Seconds(3);
        await RuinsSettle(s);
        var look = new Vec3d(x + 0.5, ground + Math.Min(high / 2.0, 12), z + 0.5);
        async Task View(double along, double side, double up, string suffix, double fov, Vec3d to)
        {
            var p = Out(along, side);
            await SiteShot(s, new Vec3d(p.X, Over(p.X, p.Z, up), p.Z), to, $"{name}_{suffix}", fov);
        }
        await View(radius * 0.35, radius * 0.6 + 7, 3, "nah", 74, look);
        await View(-radius * 0.4, -radius * 0.6 - 7, 4, "nah_2", 74, look);
        await View(radius * 0.3, radius + 3, radius * 0.55 + high * 0.4, "schraeg", 72, look);
        await View(radius * 0.8 + 14, radius + 34, 16 + high * 0.4, "fern", 60, look);
        await View(0.1, radius * 0.5 + 6, 26 + radius * 0.85 + high * 0.6, "oben", 70, new Vec3d(look.X, ground, look.Z));
        s.Hud.Visible = true;
        s.Client.SendChat("/heilen");
    }

    private async Task SiteDay(GameSession s)
    {
        s.SetInventoryOpen(false);
        s.Server!.ClearInventoryForTest("Probe");
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        await Seconds(0.5);
    }

    private async Task SiteLook(GameSession s)
    {
        var gen = s.Server!.Generator;
        await SiteDay(s);
        const int c = WorldConstants.WorldCenter;
        foreach (var kind in Enum.GetValues<SiteKind>())
        {
            int number = 0;
            foreach (var site in SitesAround(gen, kind, c, c, 5).Take(kind is SiteKind.Bridge ? 3 : 2))
            {
                string name = $"{kind}_{++number}".ToLowerInvariant();
                Note($"{kind} bei {site.X - c:+0;-0}, {site.Z - c:+0;-0}: {site.Parts.Count} Teile, {site.Epoch}, {gen.ZoneAt(site.X, site.Z)}, Truhen {site.Parts.Sum(p => p.Build().Chests.Count)}");
                bool alongX = site.MaxX - site.MinX >= site.MaxZ - site.MinZ;
                var middle = kind switch { SiteKind.Village => site.Parts[0], SiteKind.Aqueduct => site.Parts[number == 1 ? 2 : site.Parts.Count / 2], _ => site.Parts[site.Parts.Count / 2] };
                int radius = kind switch { SiteKind.Village => 44, SiteKind.Graveyard => middle.Def.Radius, _ => 24 };
                await SiteViews(s, name, middle.X, middle.Z, middle.GroundY, radius, kind is SiteKind.Village or SiteKind.Graveyard ? 8 : middle.Def.Up, alongX, kind is SiteKind.Bridge or SiteKind.Aqueduct ? Top(site.Parts[0]) : null);
                if (kind == SiteKind.Graveyard) await SiteYard(s, name, middle);
                if (kind == SiteKind.Bridge) // in Augenhöhe über die Brücke
                {
                    var (from, to) = (Top(site.Parts[0]), Top(site.Parts[^1]));
                    s.Hud.Visible = false;
                    await SiteShot(s, from + new Vec3d(0, 1.62, 0), to + new Vec3d(0, 1, 0), name + "_darauf", 78);
                    s.Hud.Visible = true;
                }
                if (kind == SiteKind.Village) await SiteStreet(s, name, site);
                if (kind == SiteKind.Aqueduct) // der Länge nach, damit man die ganze Reihe sieht
                {
                    var (a, b) = (site.Parts[0], site.Parts[^1]);
                    int dx = Math.Sign(b.X - a.X), dz = Math.Sign(b.Z - a.Z);
                    double top = a.GroundY + a.Def.Up + 8;
                    s.Hud.Visible = false;
                    await SiteShot(s, new Vec3d(a.X - dx * 24 + dz * 18, top, a.Z - dz * 24 + dx * 18), new Vec3d(a.X + dx * 120, a.GroundY + 6, a.Z + dz * 120), name + "_laengs", 66);
                    s.Hud.Visible = true;
                }
            }
        }
    }

    /// <summary>Auf dem Bau, in der Mitte dieses Teils.</summary>
    private static Vec3d Top(StructurePlan p)
    {
        int y = p.Build().Blocks.Where(b => b.Key.X == p.X && b.Key.Z == p.Z && BlockRegistry.IsSolid(b.Value)).Select(b => b.Key.Y).DefaultIfEmpty(p.GroundY).Max();
        return new Vec3d(p.X + 0.5, y + 1.05, p.Z + 0.5);
    }

    /// <summary>Der Friedhof von innen: von der Pforte, über die Gräber und im Mausoleum.</summary>
    private async Task SiteYard(GameSession s, string name, StructurePlan plan)
    {
        Vec3d At(double x, double y, double z)
        {
            var (dx, dz) = plan.Rotation switch { 0 => (x, z), 1 => (-z, x), 2 => (-x, -z), _ => (z, -x) };
            return new Vec3d(plan.X + 0.5 + dx, plan.GroundY + y, plan.Z + 0.5 + dz);
        }
        double half = plan.Def.Radius - 5;
        s.Hud.Visible = false;
        await SiteShot(s, At(0, 3.2, half + 4), At(0, 1.5, 0), name + "_pforte", 74);
        await SiteShot(s, At(half - 1, 4.4, half - 1), At(-3, 0.5, 0), name + "_graeber", 74);
        await SiteShot(s, At(1.2, 2.8, 2), At(half - 3, 1, half - 5), name + "_reihe", 74);
        if (plan.Build().Chests.Count > 0) await SiteShot(s, plan.Build().Chests[0].Pos.Center + (At(0, 0, 4.4) - At(0, 0, 0)) + new Vec3d(0, 1.3, 0), plan.Build().Chests[0].Pos.Center, name + "_mausoleum", 80);
        s.Hud.Visible = true;
    }

    /// <summary>In Augenhöhe auf dem Platz und in das größte Haus hinein.</summary>
    private async Task SiteStreet(GameSession s, string name, BuiltSite site)
    {
        var gen = s.Server!.Generator;
        var ground = site.Parts[0];
        s.Hud.Visible = false;
        int k = 0;
        foreach (var (dx, dz) in new[] { (12, 5), (-12, -5), (4, 14) })
        {
            int x = ground.X + dx, z = ground.Z + dz;
            await SiteShot(s, new Vec3d(x + 0.5, gen.SurfaceHeight(x, z) + 3, z + 0.5), new Vec3d(ground.X - dx * 1.2, gen.SurfaceHeight(ground.X, ground.Z) + 3, ground.Z - dz * 1.2), $"{name}_platz_{++k}", 78);
        }
        foreach (var house in site.Parts.Where(p => p.Build().Chests.Count > 0).Take(2))
        {
            var chest = house.Build().Chests[0].Pos;
            if (RuinsFindStand(s.Client, chest, 3, p => Math.Abs(p.X - chest.X) + Math.Abs(p.Z - chest.Z) is >= 2 and <= 4) is not { } beside) continue;
            await SiteShot(s, new Vec3d(beside.X + 0.5, beside.Y + 1.62, beside.Z + 0.5), chest.Center, $"{name}_innen_{++k}", 78);
        }
        s.Hud.Visible = true;
    }

    private async Task SiteClimates(GameSession s)
    {
        var gen = s.Server!.Generator;
        await SiteDay(s);
        const int c = WorldConstants.WorldCenter;
        var done = new HashSet<ClimateZone>();
        foreach (int south in new[] { 6000, 14000, -21000, -25000, 0 })
            foreach (var site in SitesAround(gen, SiteKind.Village, c, c + south, 9))
            {
                var ground = site.Parts[0];
                var zone = gen.ZoneAt(ground.X, ground.Z);
                if (zone == ClimateZone.Temperate || !done.Add(zone)) continue;
                Note($"Dorf in {zone} bei {ground.X - c:+0;-0}, {ground.Z - c:+0;-0}");
                await SiteViews(s, $"dorf_{zone}".ToLowerInvariant(), ground.X, ground.Z, ground.GroundY, 40, 8);
                await SiteStreet(s, $"dorf_{zone}".ToLowerInvariant(), site);
            }
    }

    private async Task SiteSmall(GameSession s)
    {
        var gen = s.Server!.Generator;
        await SiteDay(s);
        const int c = WorldConstants.WorldCenter, cell = StructureGrid.CellSize;
        foreach (var (key, south) in new[] { ("bathhouse", 0), ("theatre", 0), ("cloister_garden", 0), ("ice_store", -24000) })
        {
            StructurePlan? best = null;
            for (int cz = -26; cz < 26; cz++)
            for (int cx = -26; cx < 26; cx++)
                if (gen.Structures.PlanOfCell(c / cell + cx, (c + south) / cell + cz) is { } p && p.Def.Key == key
                    && (best is null || Math.Abs(p.X - c) + Math.Abs(p.Z - c - south) < Math.Abs(best.X - c) + Math.Abs(best.Z - c - south))) best = p;
            if (best is null) { Fail($"{key}: keines gefunden"); continue; }
            Note($"{best.Def.Name} bei {best.X - c:+0;-0}, {best.Z - c:+0;-0}, Drehung {best.Rotation}, {gen.ZoneAt(best.X, best.Z)}");
            await SiteViews(s, key, best.X, best.Z, best.GroundY, best.Def.Radius, 6);
            // zwei Blicke von innen: vom Herzen des Baus zu den Truhen
            var build = best.Build();
            s.Hud.Visible = false;
            int k = 0;
            Vec3d At(double x, double y, double z)
            {
                var (dx, dz) = best.Rotation switch { 0 => (x, z), 1 => (-z, x), 2 => (-x, -z), _ => (z, -x) };
                return new Vec3d(best.X + 0.5 + dx, best.GroundY + y, best.Z + 0.5 + dz);
            }
            await SiteShot(s, At(3, 5, 6), At(-1, 1, -8), key + "_mitte_1", 80); // von Süden nach Norden über den Hof
            await SiteShot(s, At(-4, 6.5, -8), At(0, 1, 6), key + "_mitte_2", 80);
            foreach (var chest in build.Chests)
                if (RuinsFindStand(s.Client, chest.Pos, 4, p => Math.Abs(p.X - chest.Pos.X) + Math.Abs(p.Z - chest.Pos.Z) is >= 2 and <= 5) is { } beside)
                    await SiteShot(s, new Vec3d(beside.X + 0.5, beside.Y + 1.62, beside.Z + 0.5), chest.Pos.Center, $"{key}_innen_{++k}", 80);
            s.Hud.Visible = true;
        }
    }
}
