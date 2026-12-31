using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content.Explore;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Unter Tage und bei den Händlern: <c>DepthsSites</c> zeigt je ein Bergwerk, Katakomben und einen Keller von oben, aus der Ferne, von nahem und jeden Raum;
/// <c>DepthsMusic</c> hört dort, ob das richtige Stück spielt und überblendet; <c>DepthsCamps</c> besucht jede Fassung der Händlerlager in der Welt.
/// </summary>
public partial class Probe
{
    /// <summary>Die nächste Anlage dieser Art; ein Bergwerk nur mit Fördergerüst.</summary>
    private static ExploreSite? NearestWorks(TerrainGenerator gen, BlockPos home, SiteStyle style)
    {
        int cx = home.X / TerrainGenerator.SiteCell, cz = home.Z / TerrainGenerator.SiteCell;
        return Enumerable.Range(-4, 9).SelectMany(i => Enumerable.Range(-4, 9).Select(j => gen.WorksOfCell(cx + i, cz + j)))
            .OfType<ExploreSite>().Where(x => x.Style == style && (style != SiteStyle.Mine || x.Shaft.Any(b => Clutter.PieceOf(b.Block)?.Key == "pulley"))).OrderBy(x => (x.Entrance!.Value.Center - home.Center).Length).FirstOrDefault();
    }

    /// <summary>Steht jemand (oder hängt jemand im Flugmodus) hier und ist alles gezeichnet?</summary>
    private async Task DepthsGo(GameSession s, Vec3d at)
    {
        s.Client.SendChat(FormattableString.Invariant($"/tp {at.X} {at.Y} {at.Z}"));
        if (!await RuinsWait(() => (s.Player.WorldPosition - at).Length < 4, 10)) Note($"Tiefe: nicht bei {at} angekommen, sondern bei {s.Player.WorldPosition}");
        await RuinsWait(() => s.Client.World.HasChunk(at.ToBlockPos().Chunk), 60);
        await Seconds(1);
        await RuinsWait(() => s.Renderer.DirtyCount == 0, 30);
        await Seconds(0.5);
    }

    private async Task DepthsOutside(GameSession s, string name, BlockPos way, int floor, double reach)
    {
        var gen = s.Server!.Generator;
        // aus der Ferne, bevor jemand dort war: das Fernland muss es schon zeigen
        var before = new[] { GameOptions.ViewDistance, GameOptions.FarLand }.Select(o => (o, GameSettings.Options[o])).ToArray();
        GameSettings.Set(GameOptions.ViewDistance, 6);
        GameSettings.Set(GameOptions.FarLand, 1024);
        int fx = way.X + 290, fz = way.Z + 40, fy = Math.Max(gen.SurfaceHeight(fx, fz), WorldConstants.SeaLevel);
        await DepthsGo(s, new Vec3d(fx + 0.5, fy + 1.01, fz + 0.5));
        await ReachFar(s, new Vec3d(fx + 0.5, fy + 1.01, fz + 0.5));
        await Closeup(s, () => (s.Renderer.ToLocal(new Vec3d(fx, Math.Max(fy, floor) + 70, fz)), s.Renderer.ToLocal(new Vec3d(way.X, floor + 2, way.Z))), $"{name}_1_fernland", 8, 0.6);
        foreach (var (o, v) in before) GameSettings.Set(o, v);
        await DepthsGo(s, new Vec3d(way.X + 0.5, floor + 1.01, way.Z + 0.5));
        s.Server!.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
        await Seconds(1);
        await Closeup(s, () => (s.Renderer.ToLocal(new Vec3d(way.X + 42, floor + 22, way.Z + 48)), s.Renderer.ToLocal(new Vec3d(way.X, floor + 2, way.Z))), $"{name}_2_weit", 40, 0.6);
        await Closeup(s, () => (s.Renderer.ToLocal(new Vec3d(way.X + 0.5, floor + reach * 2.1, way.Z + 0.9)), s.Renderer.ToLocal(new Vec3d(way.X + 0.5, floor, way.Z + 0.5))), $"{name}_3_oben", 60, 0.6);
        foreach (var (dx, dz, k) in new[] { (0.75, 1.0, 4), (-0.9, 0.8, 5) })
            await Closeup(s, () => (s.Renderer.ToLocal(new Vec3d(way.X + dx * reach, floor + reach * 0.55, way.Z + dz * reach)), s.Renderer.ToLocal(new Vec3d(way.X + 0.5, floor + 1.8, way.Z + 0.5))), $"{name}_{k}_nah", 62, 0.6);
    }

    private async Task DepthsSites(GameSession s)
    {
        var server = s.Server!;
        var home = s.Player.WorldPosition.ToBlockPos();
        s.SetInventoryOpen(false);
        foreach (string say in new[] { "/heilen", "/wetter klar", "/zeit 11" }) s.Client.SendChat(say);
        s.Hud.Visible = false;
        foreach (var style in new[] { SiteStyle.Mine, SiteStyle.Catacombs, SiteStyle.Cellar })
        {
            if (NearestWorks(server.Generator, home, style) is not { } site) { Fail($"{style}: keine Anlage in der Nähe"); continue; }
            var way = site.Entrance!.Value;
            Note($"{style}: Eingang {way}, {site.Rooms.Count} Räume: {string.Join(", ", site.Rooms.Select(r => r.Kind))}");
            await DepthsOutside(s, $"tiefe_{style}_0", way, way.Y - 1, 11);
            var seen = new HashSet<SiteRoomKind>();
            int n = 0;
            foreach (var room in site.Rooms.OrderByDescending(r => r.Floor))
            {
                if (!seen.Add(room.Kind)) continue;
                double mx = (room.X0 + room.X1 + 1) / 2.0, mz = (room.Z0 + room.Z1 + 1) / 2.0;
                await DepthsGo(s, new Vec3d(Math.Floor(mx) + 0.5, room.Floor + 0.01, Math.Floor(mz) + 0.5));
                // Licht nur fürs Bild: bis zu vier Laternen unter der Decke
                int cx = (int)Math.Floor(mx), cz = (int)Math.Floor(mz);
                ushort lantern = Lamps.Make(Lamps.ByKey("iron_lantern"), Mount.Ceiling);
                var lights = new[] { (2, 2), (-2, -2), (2, -2), (-2, 2), (1, 0), (-1, 0) }.Select(d => new BlockPos(cx + d.Item1, room.Floor + room.Height - 1, cz + d.Item2))
                    .Where(p => s.Client.World.GetBlock(p) == BlockIds.Air && BlockRegistry.IsOpaque(s.Client.World.GetBlock(p.Offset(0, 1, 0)))).Take(4).Select(p => (p, lantern)).ToArray();
                server.SetBlocks(lights);
                await Seconds(1);
                await RuinsWait(() => s.Renderer.DirtyCount == 0, 10);
                double x0 = room.X0 + 1, z0 = room.Z0 + 1, x1 = room.X1, z1 = room.Z1;
                if (x0 >= x1 || z0 >= z1) (x0, z0, x1, z1) = (room.X0, room.Z0, room.X1, room.Z1);
                var center = new Vec3d(mx, room.Floor + 0.9, mz);
                double eye = room.Floor + Math.Min(room.Height - 1.3, 3.2);
                await Closeup(s, () => (s.Renderer.ToLocal(new Vec3d(x0 + 1.2, eye, z0 + 1.2)), s.Renderer.ToLocal(center)), $"tiefe_{style}_{++n:00}_{room.Kind}_a", 78, 0.5);
                await Closeup(s, () => (s.Renderer.ToLocal(new Vec3d(x1 - 1.2, eye, z1 - 1.2)), s.Renderer.ToLocal(center)), $"tiefe_{style}_{n:00}_{room.Kind}_b", 78, 0.5);
                // in die Gänge hinein: jede Seite, die in Augenhöhe weiter als bis zur Wand offen ist
                foreach (var (dx, dz, k) in new[] { (1, 0, "o"), (-1, 0, "w"), (0, 1, "s"), (0, -1, "n") })
                {
                    int far = 0;
                    while (far < 24 && !BlockRegistry.IsOpaque(site.At(cx + dx * far, room.Floor + 1, cz + dz * far)) && site.At(cx + dx * far, room.Floor + 1, cz + dz * far) < ExploreSite.Rock) far++;
                    if (n > 3 || far < 9) continue;
                    int cdx = cx, cdz = cz;
                    await Closeup(s, () => (s.Renderer.ToLocal(new Vec3d(cdx + 0.5 + dx * 1.5, room.Floor + 1.62, cdz + 0.5 + dz * 1.5)), s.Renderer.ToLocal(new Vec3d(cdx + 0.5 + dx * 12, room.Floor + 1.2, cdz + 0.5 + dz * 12))), $"tiefe_{style}_{n:00}_{room.Kind}_gang_{k}", 70, 0.3);
                }
                server.SetBlocks([.. lights.Select(l => (l.p, BlockIds.Air))]);
            }
        }
        // zwei Lager dazu: das Haus in der Ebene und den Kahn, vor allem wegen des Fernblicks
        foreach (var (type, look) in new[] { (CampType.Plains, 2), (CampType.Water, 1) })
            if (server.Generator.TradeCampsWithin(home.X, home.Z, 9000).Where(c => c.Type == type && c.Look == look).OrderBy(c => (c.Counter.Center - home.Center).Length).FirstOrDefault() is { } camp)
                await DepthsOutside(s, $"lager_{type}_{look}", new BlockPos(camp.X, camp.GroundY + 1, camp.Z), camp.GroundY, 12);
        s.Hud.Visible = true;
    }

    private async Task DepthsMusic(GameSession s)
    {
        var server = s.Server!;
        var home = s.Player.WorldPosition;
        var (tunes, conductor) = (s.Tunes, s.Tunes.Conductor);
        foreach (string say in new[] { "/heilen", "/wetter klar", "/zeit 9" }) s.Client.SendChat(say);
        server.KeepPredatorsAwayForTest = true;
        if (NearestWorks(server.Generator, home.ToBlockPos(), SiteStyle.Catacombs) is not { } halls || NearestWorks(server.Generator, home.ToBlockPos(), SiteStyle.Mine) is not { } mine) { Fail("keine Anlagen"); return; }
        await Seconds(2);
        conductor.HurryForTest();
        if (!await RuinsWait(() => tunes.Sounding, 8)) { Fail("oben erklingt nichts"); return; }
        var above = conductor.Playing;
        Note($"Oben spielt {above}");
        foreach (var (site, want) in new[] { (halls, Selfcraft.Core.Audio.Below.Halls), (mine, Selfcraft.Core.Audio.Below.Cave) })
        {
            var room = site.Rooms.First(r => r.Kind == SiteRoomKind.Entrance);
            await DepthsGo(s, new Vec3d((room.X0 + room.X1) / 2 + 0.5, room.Floor + 0.01, (room.Z0 + room.Z1) / 2 + 0.5));
            if (!await RuinsWait(() => tunes.Below != Selfcraft.Core.Audio.Below.None, 6)) Fail($"{site.Style}: unten nicht erkannt");
            bool blended = await RuinsWait(() => tunes.Blending, 40);
            bool plays = await RuinsWait(() => conductor.Playing is { } t && Music.IsBelow(t) && tunes.Sounding, 40);
            if (!plays) { conductor.HurryForTest(); plays = await RuinsWait(() => conductor.Playing is { } t && Music.IsBelow(t) && tunes.Sounding, 10); }
            Note($"{site.Style}: Lage {tunes.Below} (erwartet {want} oder tief), übergeblendet {blended}, es spielt {conductor.Playing}");
            if (!plays) Fail($"{site.Style}: kein Stück für unten, sondern {conductor.Playing}");
        }
        await DepthsGo(s, home);
        await RuinsWait(() => tunes.Below == Selfcraft.Core.Audio.Below.None, 6);
        bool gone = await RuinsWait(() => conductor.Playing is not { } t || !Music.IsBelow(t), 60);
        Note($"Wieder oben: Lage {tunes.Below}, es spielt {conductor.Playing?.ToString() ?? "nichts"}");
        if (!gone) Fail("das Stück von unten läuft oben weiter");
    }

    private async Task DepthsCamps(GameSession s)
    {
        var server = s.Server!;
        var home = s.Player.WorldPosition.ToBlockPos();
        s.SetInventoryOpen(false);
        foreach (string say in new[] { "/heilen", "/wetter klar", "/zeit 11" }) s.Client.SendChat(say);
        s.Hud.Visible = false;
        var camps = server.Generator.TradeCampsWithin(home.X, home.Z, 16000).OrderBy(c => (c.Counter.Center - home.Center).Length).ToList();
        foreach (var type in Enum.GetValues<CampType>())
            for (int look = 1; look < CampBuilds.Looks; look++)
            {
                if (camps.FirstOrDefault(c => c.Type == type && c.Look == look) is not { } camp) { Note($"Lager {type} {look}: keines im Umkreis"); continue; }
                Note($"Lager {type} {look}: {camp.Counter}, {camp.Kind}");
                s.Client.SendChat("/zeit 11");
                string name = $"lager_{type}_{look}";
                int floor = camp.GroundY;
                await DepthsOutside(s, name, new BlockPos(camp.X, floor + 1, camp.Z), floor, 12);
                var front = camp.World(3, 0, 11);
                var counter = camp.Counter;
                await Closeup(s, () => (s.Renderer.ToLocal(new Vec3d(front.X + 0.5, floor + 3.6, front.Z + 0.5)), s.Renderer.ToLocal(new Vec3d(counter.X + 0.5, floor + 2.2, counter.Z + 0.5))), $"{name}_6_vorn", 66, 0.6);
            }
        s.Hud.Visible = true;
    }
}
