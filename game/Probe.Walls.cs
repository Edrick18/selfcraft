using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Wandschmuck und Spuren: <c>WallShow</c> stellt alle Muster an Wänden und am Boden aus, dazu Treppen, gemeißelte Blöcke, Möbel davor, Reliefs, geschnitzte Stämme
/// und Fackellicht; <c>WallItems</c> die Symbole und die Dinge in der Hand; <c>WallWork</c> Auswahl, Vorschau, Anbringen und Abkratzen; <c>WallPlaces</c> Ruinen und
/// eine bemalte Höhle.
/// </summary>
public partial class Probe
{
    private const int WallSouth = 4;

    private static string Safe(string name) => name.Replace(' ', '_').ToLowerInvariant();

    private async Task WallDress(GameSession s, IEnumerable<(BlockPos At, int Face, string Look, int Hue, int Turn)> what)
    {
        var all = what.ToList();
        foreach (var (at, face, look, hue, turn) in all) s.Server!.SetOverlayForTest(at, face, look, hue, turn);
        if (!await RuinsWait(() => all.All(o => s.Client.World.OverlayAt(o.At, o.Face) != 0), 15))
            Fail($"Auflagen fehlen im Spiel: {string.Join(", ", all.Where(o => s.Client.World.OverlayAt(o.At, o.Face) == 0).Select(o => $"{o.Look} {o.At}").Take(5))}");
        await RuinsSettle(s);
    }

    private Task WallShot(GameSession s, double fx, double fy, double fz, double tx, double ty, double tz, string name, float fov = 55, double settle = 0.4) =>
        Closeup(s, () => (s.Renderer.ToLocal(new Vec3d(fx, fy, fz)), s.Renderer.ToLocal(new Vec3d(tx, ty, tz))), name, fov, settle);

    private async Task WallShow(GameSession s)
    {
        var (cx, g, cz) = await ClutterGround(s, 48, 14);
        s.Hud.Visible = false;
        await RuinsStand(s, new Vec3d(cx + 0.5, g + 1.01, cz + 11.5));
        List<(BlockPos, ushort)> Wall(ushort left, ushort right, int high = 4) => [.. from x in Enumerable.Range(-5, 10) from y in Enumerable.Range(1, high) select (new BlockPos(cx + x, g + y, cz), x < 0 ? left : right)];
        async Task Clear() => await ClutterSet(s, [.. from x in Enumerable.Range(-7, 15) from y in Enumerable.Range(1, 6) from z in Enumerable.Range(-3, 10) select (new BlockPos(cx + x, g + y, cz + z), BlockIds.Air)], "abräumen");

        // 1. Alles aus einem Feld, je Gruppe eine Wand: links Stein, rechts Bretter oder Ziegel
        foreach (var group in (OverlayGroup[])[OverlayGroup.Growth, OverlayGroup.Dirt, OverlayGroup.Rust, OverlayGroup.Plaster, OverlayGroup.Paper, OverlayGroup.Scribble, OverlayGroup.Symbol])
        {
            await ClutterSet(s, Wall(BlockIds.Stone, group is OverlayGroup.Growth or OverlayGroup.Scribble ? BlockIds.Planks : BlockIds.BrickWall), $"Wand {group}");
            var looks = Overlays.Looks.Where(l => l.Group == group && l.Cells == 1).ToList();
            var put = new List<(BlockPos, int, string, int, int)>();
            for (int k = 0; k < 40; k++)
            {
                var look = looks[k % looks.Count];
                int hue = Overlays.IsDrawn(group) ? 1 + k % 4 : 0;
                put.Add((new BlockPos(cx - 5 + k % 10, g + 4 - k / 10, cz), WallSouth, look.Key, hue, 0));
            }
            await WallDress(s, put);
            await WallShot(s, cx, g + 3, cz + 7.2, cx, g + 3, cz, $"wand_{group}", 60);
            await WallShot(s, cx - 2.6, g + 3.6, cz + 2.8, cx - 2.6, g + 3.4, cz, $"wand_{group}_nah", 60);
        }
        await Clear();

        // 2. Höhlenmalerei und alle großen Bilder
        var big = Overlays.Looks.Where(l => l.Group == OverlayGroup.Cave || l.Cells > 1 && l.Group != OverlayGroup.Relief).ToList();
        for (int page = 0, from = 0; from < big.Count; page++)
        {
            await ClutterSet(s, Wall(BlockIds.Limestone, BlockIds.Sandstone), "Fels");
            var put = new List<(BlockPos, int, string, int, int)>();
            var used = new bool[10, 4];
            int next = from;
            for (; next < big.Count; next++)
            {
                var l = big[next];
                bool found = false;
                for (int y = 0; y + l.High <= 4 && !found; y++)
                for (int x = 0; x + l.Wide <= 10 && !found; x++)
                {
                    var cells = (from a in Enumerable.Range(x, l.Wide) from b in Enumerable.Range(y, l.High) select (a, b)).ToList();
                    if (cells.Any(c => used[c.a, c.b])) continue;
                    foreach (var (a, b) in cells) used[a, b] = true;
                    // Layout geht vom angeklickten Feld aus: das finden, bei dem das Bild links oben hier beginnt
                    var corner = new BlockPos(cx - 5 + x, g + 4 - y, cz);
                    var spot = (from c in cells select new BlockPos(cx - 5 + c.a, g + 4 - c.b, cz)).First(p => Overlays.Layout(l, p, WallSouth, 0, 1).First().Pos == corner);
                    put.Add((spot, WallSouth, l.Key, 1 + next % 4, 0));
                    found = true;
                }
                if (!found) break;
            }
            from = next;
            await WallDress(s, put);
            await WallShot(s, cx, g + 3, cz + 7.2, cx, g + 3, cz, $"malerei_{page}", 60);
            await WallShot(s, cx - 2.5, g + 3, cz + 4, cx - 2.5, g + 3, cz, $"malerei_{page}_links", 62);
            await WallShot(s, cx + 2.5, g + 3, cz + 4, cx + 2.5, g + 3, cz, $"malerei_{page}_rechts", 62);
            await Clear();
        }

        // 3. Boden: Fährten, Laub und Schmutz auf Brettern, Erde und Stein; der Pflanzen- und Schneewuchs bleibt weg
        await ClutterSet(s, [.. from x in Enumerable.Range(-5, 10) from z in Enumerable.Range(1, 6) select (new BlockPos(cx + x, g, cz + z), x < -2 ? BlockIds.Dirt : x < 2 ? BlockIds.PinePlanks : BlockIds.Stone)], "Boden");
        var ground = Overlays.Looks.Where(l => l.Cells == 1 && l.Group is OverlayGroup.Tracks or OverlayGroup.Dirt or OverlayGroup.Growth).ToList();
        await WallDress(s, Enumerable.Range(0, 60).Select(k => (new BlockPos(cx - 5 + k % 10, g, cz + 1 + k / 10), 2, k < 40 ? ground.Where(l => l.Group == OverlayGroup.Tracks).ElementAt(k % 10 % ground.Count(l => l.Group == OverlayGroup.Tracks)).Key : ground.Where(l => l.Group != OverlayGroup.Tracks).ElementAt(k % 20 % ground.Count(l => l.Group != OverlayGroup.Tracks)).Key, 0, k / 10 % 4)));
        await WallShot(s, cx, g + 5.5, cz + 8.5, cx, g + 1, cz + 3.6, "boden", 60);
        await WallShot(s, cx - 2, g + 2.6, cz + 5.5, cx - 2, g + 1, cz + 2.5, "boden_nah", 60);
        await ClutterSet(s, [.. from x in Enumerable.Range(-5, 10) from z in Enumerable.Range(1, 6) select (new BlockPos(cx + x, g, cz + z), BlockIds.Grass)], "Wiese");

        // 4. Formen: Treppe, Halbblöcke, gemeißelter Block, dahinter volle Wand mit Möbeln davor
        ushort stair = Shapes.Ids.First(i => Shapes.IsStair(i) && Shapes.MaterialOf(i) == BlockIds.BrickWall), slab = Shapes.Ids.First(i => Shapes.IsSlab(i) && Shapes.MaterialOf(i) == BlockIds.BrickWall);
        await ClutterSet(s, [.. Wall(BlockIds.BrickWall, BlockIds.BrickWall, 3),
            .. from r in Enumerable.Range(0, 4) select (new BlockPos(cx - 5 + r, g + 1, cz + 2), (ushort)(stair + r)),
            (new BlockPos(cx, g + 1, cz + 2), slab), (new BlockPos(cx + 1, g + 1, cz + 2), Chiseled.Of(BlockIds.BrickWall)),
            (new BlockPos(cx + 3, g + 1, cz + 1), BlockIds.Chest), (new BlockPos(cx + 4, g + 1, cz + 1), BlockIds.Torch)], "Formen");
        await WallDress(s, [.. from r in Enumerable.Range(0, 7) where r != 4 from f in (int[])[WallSouth, 2, 0] select (new BlockPos(cx - 5 + r, g + 1, cz + 2), f, "moss_spotty", 0, 0),
            .. from x in Enumerable.Range(-5, 10) from y in Enumerable.Range(1, 3) select (new BlockPos(cx + x, g + y, cz), WallSouth, x + y == 0 ? "plaster_cracked" : (x * 7 + y * 3 & 3) == 0 ? "moss" : (x + y & 1) == 0 ? "plaster" : "grime", 0, 0)]);
        await WallShot(s, cx - 1.5, g + 3.8, cz + 6.5, cx - 1.5, g + 1.4, cz + 1, "formen", 58);
        await WallShot(s, cx + 3.6, g + 2.4, cz + 3.8, cx + 3.4, g + 1.8, cz, "moebel_davor", 60);
        s.Client.SendChat("/zeit 23");
        await Seconds(1.2);
        await WallShot(s, cx + 0.5, g + 3, cz + 6.5, cx + 0.5, g + 1.8, cz, "nacht_fackel", 62, 1);
        s.Client.SendChat("/zeit 11");
        await Seconds(0.8);
        await Clear();

        // 5. Reliefs in fünf Gesteinen
        var reliefs = Overlays.Looks.Where(l => l.Group == OverlayGroup.Relief).ToList();
        ushort[] rocks = [BlockIds.Stone, BlockIds.Granite, BlockIds.Limestone, BlockIds.Sandstone, BlockIds.Basalt];
        await ClutterSet(s, [.. from x in Enumerable.Range(-5, 10) from y in Enumerable.Range(1, 4) select (new BlockPos(cx + x, g + y, cz), rocks[(x + 5) / 2])], "Gestein");
        int cell = 0;
        var carve = new List<(BlockPos, int, string, int, int)>();
        foreach (var l in reliefs.Where(l => l.Cells == 1)) for (int i = 0; i < 2 && cell < 20; i++) { carve.Add((new BlockPos(cx - 5 + cell % 10, g + 4 - cell / 10, cz), WallSouth, l.Key, 0, 0)); cell++; }
        int wide = 0;
        foreach (var l in reliefs.Where(l => l.Cells > 1))
        {
            if (wide + l.Wide > 10) break;
            var corner = new BlockPos(cx - 5 + wide, g + 2, cz);
            var spot = (from a in Enumerable.Range(0, l.Wide) from b in Enumerable.Range(0, l.High) select corner.Offset(a, -b, 0)).First(p => Overlays.Layout(l, p, WallSouth, 0, 0).First().Pos == corner);
            carve.Add((spot, WallSouth, l.Key, 0, 0));
            wide += l.Wide;
        }
        await WallDress(s, carve);
        await WallShot(s, cx, g + 3, cz + 7.2, cx, g + 3, cz, "reliefs", 60);
        await WallShot(s, cx - 4, g + 3.4, cz + 2.2, cx - 3.2, g + 3.4, cz, "reliefs_nah_links", 60);
        await WallShot(s, cx + 1.2, g + 2.4, cz + 1.7, cx + 0.4, g + 2.4, cz, "reliefs_nah_mitte", 60);
        await Clear();

        // 6. Geschnitzte Stämme: alle Hölzer, alle Muster, vorn drei liegende
        await ClutterSet(s, [.. from w in Enumerable.Range(0, 12) from y in Enumerable.Range(0, 3) select (new BlockPos(cx - 6 + w, g + 1 + y, cz), CarvedLogs.Id(w, (w + y * 3) % CarvedLogs.Patterns)),
            .. from k in Enumerable.Range(0, 4) select (new BlockPos(cx - 4 + k * 2, g + 1, cz + 3), CarvedLogs.Id(k * 3, k * 2 + 1, k % 2 == 0 ? LaidLogs.AlongX : LaidLogs.AlongZ))], "Stämme");
        await WallShot(s, cx, g + 3.4, cz + 7.5, cx, g + 2.2, cz, "staemme", 60);
        await WallShot(s, cx - 3.8, g + 2.6, cz + 3.0, cx - 4.2, g + 2.5, cz, "staemme_nah", 60);
        await Clear();
        s.Hud.Visible = true;
    }

    private async Task WallItems(GameSession s)
    {
        var server = s.Server!;
        var (cx, g, cz) = await ClutterGround(s, 80, 9);
        await ClutterSet(s, [.. from x in Enumerable.Range(-5, 11) from z in Enumerable.Range(-5, 11) select (new BlockPos(cx + x, g, cz + z), BlockIds.PinePlanks)], "Boden");
        await RuinsStand(s, new Vec3d(cx + 0.5, g + 1.01, cz + 3.5));
        List<ushort> items = [.. OverlayItems.Ids, .. CarvedLogs.Items];
        for (int page = 0; page < 3; page++)
        {
            server.ClearInventoryForTest("Probe");
            var part = items.Skip(page * 30).Take(30).ToList();
            for (int i = 0; i < part.Count; i++) server.SetSlotForTest("Probe", i, new ItemStack(part[i], 1));
            await Until(() => s.Client.Inventory[part.Count - 1].Id == part[^1], 5, "Wandschmuck im Rucksack");
            await Seconds(0.3);
            s.SetInventoryOpen(true);
            await Seconds(1.2);
            Shot($"wand_symbole_{page}");
            s.SetInventoryOpen(false);
            await Seconds(0.3);
        }
        server.ClearInventoryForTest("Probe");
        foreach (ushort id in (ushort[])[.. OverlayItems.Ids.Where(i => i <= OverlayItems.Plaster0), CarvedLogs.Id(0, 2)])
        {
            await HandTo(s, 0, new ItemStack(id, 1));
            Shot($"wand_hand_{Safe(ItemRegistry.Get(id).Key)}");
        }
        // Am Boden liegend
        server.ClearInventoryForTest("Probe");
        var feet = s.Player.WorldPosition;
        int lie = 0;
        foreach (ushort id in (ushort[])[.. OverlayItems.Ids.Where(i => i <= OverlayItems.Plaster0), CarvedLogs.Id(0, 2)]) server.DropItemForTest(feet + new Vec3d(-2 + lie % 5, 0.4, -3 - lie++ / 5), new ItemStack(id, 1));
        await Seconds(1.2);
        s.Hud.Visible = false;
        await WallShot(s, feet.X, feet.Y + 2, feet.Z - 1, feet.X, feet.Y, feet.Z - 4, "wand_am_boden", 60);
        s.Hud.Visible = true;
    }

    private async Task WallWork(GameSession s)
    {
        var server = s.Server!;
        var client = s.Client;
        var (cx, g, cz) = await ClutterGround(s, 112, 8);
        await ClutterSet(s, [.. from x in Enumerable.Range(-4, 9) from y in Enumerable.Range(1, 4) select (new BlockPos(cx + x, g + y, cz), BlockIds.Limestone),
            (new BlockPos(cx + 2, g + 1, cz + 1), LaidLogs.PeeledItems[0])], "Wand");
        var near = new Vec3d(cx + 0.5, g + 1.01, cz + 3.9);
        await RuinsStand(s, near);
        RuinsAim(s, near, new Vec3d(cx + 0.5, g + 2.5, cz + 1));

        // Auswahl mit F, Vorschau, malen
        bool hints = GameSettings.HintsShown;
        GameSettings.HintsShown = true; // im Probelauf nur im Speicher
        await HandTo(s, 0, new ItemStack(ItemIds.Charcoal, 4));
        await Seconds(0.4);
        Shot("werk_01_hinweis");
        await KeyHit(Key.F);
        await Seconds(0.5);
        if (!s.WallPicker.IsOpen) Fail("F öffnet das Fenster mit den Mustern nicht");
        Shot("werk_02_auswahl");
        foreach (var tab in Overlays.Looks.Where(l => Overlays.IsDrawn(l.Group)).Select(l => WallArt.GroupName(l.Group)).Distinct().Skip(1))
        {
            s.WallPicker.ShowTab(tab);
            await Seconds(0.3);
            Shot($"werk_02_auswahl_{Safe(tab)}");
        }
        s.WallPicker.Choose(Overlays.ByKey("mammoth").Number);
        await Seconds(0.5);
        if (s.WallPicker.IsOpen) Fail("das Fenster bleibt nach der Wahl offen");
        Shot("werk_03_vorschau");
        await RightClickOnce();
        var at = new BlockPos(cx, g + 2, cz);
        await Until(() => client.World.OverlayAt(at, WallSouth) != 0, 5, "gemalt");
        await Seconds(0.6);
        Shot("werk_04_gemalt");
        // Kein Platz: die Vorschau wird rot
        RuinsAim(s, near, new Vec3d(cx + 2.5, g + 3.5, cz + 1));
        await Seconds(0.5);
        Shot("werk_05_kein_platz");

        // Wegwischen: ein Druck, ein Feld; der Fels bleibt
        await HandTo(s, 0, new ItemStack(Metals.Tool(Metal.Copper, MetalTool.Knife), 1));
        RuinsAim(s, near, new Vec3d(cx + 0.5, g + 2.5, cz + 1));
        await Seconds(0.4);
        Shot("werk_06_hinweis_abkratzen");
        LeftButton(true);
        await Seconds(0.08);
        LeftButton(false);
        await Until(() => client.World.OverlayAt(at, WallSouth) == 0, 5, "weggekratzt");
        if (client.World.GetBlock(at) != BlockIds.Limestone) Fail("der Fels ist mit abgebaut");
        await Seconds(0.5);
        Shot("werk_07_abgekratzt");

        // Schnitzen
        RuinsAim(s, near, new Vec3d(cx + 2.5, g + 1.5, cz + 2));
        await Seconds(0.4);
        await KeyHit(Key.F);
        await Seconds(0.5);
        Shot("werk_08_schnitzen_auswahl");
        if (s.WallPicker.IsOpen) s.WallPicker.Choose(5); else Fail("F mit dem Messer am geschälten Stamm öffnet kein Fenster");
        await Seconds(0.3);
        await RightClickOnce();
        await Until(() => CarvedLogs.Is(client.World.GetBlock(new BlockPos(cx + 2, g + 1, cz + 1))), 5, "geschnitzt");
        await Seconds(0.6);
        Shot("werk_09_geschnitzt");

        // Relief
        await HandTo(s, 0, new ItemStack(Chisels.Of(Metal.Copper), 1));
        server.SetOffHandForTest("Probe", new ItemStack(Metals.Tool(Metal.Copper, MetalTool.Hammer), 1));
        RuinsAim(s, near, new Vec3d(cx - 1.5, g + 2.5, cz + 1));
        await Until(() => !client.OffHand.IsEmpty, 4, "Hammer in der Nebenhand");
        ShiftKey(true);
        await Seconds(0.15);
        await KeyHit(Key.F, shift: true);
        ShiftKey(false);
        await Seconds(0.5);
        Shot("werk_10_relief_auswahl");
        if (s.WallPicker.IsOpen) s.WallPicker.Choose(Overlays.ByKey("relief_sun").Number); else Fail("Umschalt+F mit dem Meißel öffnet kein Fenster");
        await Seconds(0.5);
        Shot("werk_11_relief_vorschau");
        await RightClickOnce();
        await Until(() => client.World.OverlayAt(new BlockPos(cx - 2, g + 2, cz), WallSouth) != 0, 5, "Relief gemeißelt");
        await Seconds(0.6);
        Shot("werk_12_relief");
        GameSettings.HintsShown = hints;
        server.SetOffHandForTest("Probe", ItemStack.Empty);
        server.ClearInventoryForTest("Probe");
    }

    private async Task WallPlaces(GameSession s)
    {
        var server = s.Server!;
        var client = s.Client;
        int n = 0;
        foreach (var epoch in (Epoch[])[Epoch.Stone, Epoch.Bronze, Epoch.Iron, Epoch.Mechanics])
        {
            var def = StructureRegistry.All.Where(d => d.Epoch == epoch).OrderByDescending(d => d.Radius).First();
            var (x, y, z) = await ClutterGround(s, 240 + n++ * 70, def.Radius + 8);
            if (server.PlaceStructureForTest(def.Key, x, z, 0) is not { } placed) { Fail($"{def.Key}: der Server kennt die Art nicht"); continue; }
            var walls = placed.Plan.Walls;
            await RuinsWait(() => walls.All(w => client.World.OverlaysAt(w.Key) is not null), 30);
            await RuinsSettle(s);
            Note($"{def.Name}: {walls.Count} Blöcke mit Auflagen");
            s.Hud.Visible = false;
            await WallShot(s, x + def.Radius + 3, y + 7, z + def.Radius + 4, x, y + 1.5, z, $"ruine_{def.Key}", 60, 1);
            int shots = 0;
            foreach (var (p, six) in walls.OrderByDescending(w => walls.Count(o => Math.Abs(o.Key.X - w.Key.X) + Math.Abs(o.Key.Y - w.Key.Y) + Math.Abs(o.Key.Z - w.Key.Z) < 3)).ThenBy(w => w.Key.X * 31 + w.Key.Z))
            {
                if (shots >= 3) break;
                int face = Array.FindIndex(six, e => e != 0);
                if (face is 2 or 3 or < 0) continue;
                var (ox, _, oz) = Overlays.Out(face);
                if (Enumerable.Range(1, 3).Any(k => client.World.GetBlock(p.Offset(ox * k, 0, oz * k)) != BlockIds.Air)) continue;
                await WallShot(s, p.X + 0.5 + ox * 3.2 + oz * 0.8, p.Y + 1.0, p.Z + 0.5 + oz * 3.2 + ox * 0.8, p.X + 0.5, p.Y + 0.5, p.Z + 0.5, $"ruine_{def.Key}_{shots++}", 66, 0.5);
            }
            s.Hud.Visible = true;
        }

        // Höhlenmalerei: im Umkreis suchen, was die Weltentstehung gemalt hat
        var gen = server.Generator;
        var home = s.Player.WorldPosition.ToBlockPos().Chunk;
        BlockPos spot = default;
        int side = -1, cells = 0;
        await Task.Run(() =>
        {
            for (int r = 0; r < 26 && side < 0; r++)
            for (int a = -r; a <= r && side < 0; a++)
            foreach (var (dx, dz) in ((int, int)[])[(a, -r), (a, r), (-r, a), (r, a)])
            for (int cy = 0; cy < 3 && side < 0; cy++)
            {
                var c = gen.Generate(new ChunkPos(home.X + dx, cy, home.Z + dz));
                if (c.AllOverlays is not { } painted) continue;
                var drawn = painted.SelectMany(o => o.Value.Select((e, f) => (o.Key, Entry: e, Face: f))).Where(o => o.Entry != 0 && Overlays.LookOf(o.Entry) is { Group: OverlayGroup.Cave, Cells: > 1 }
                    && BlockRegistry.IsRock(c.Get(o.Key & 31, o.Key >> 10, o.Key >> 5 & 31))).ToList();
                if (drawn.Count == 0) continue;
                var mid = drawn[drawn.Count / 2];
                side = mid.Face;
                cells = drawn.Count;
                spot = c.Pos.Origin.Offset(mid.Key & 31, mid.Key >> 10, mid.Key >> 5 & 31);
            }
        });
        if (side < 0) { Note("keine bemalte Höhle im Umkreis von 26 Chunks"); return; }
        Note($"Höhlenmalerei bei {spot}, Seite {side}, {cells} Felder mit großen Tieren");
        var (nx, _, nz) = Overlays.Out(side);
        // am Boden vor der Wand stehen
        await RuinsStand(s, new Vec3d(spot.X + 0.5 + nx * 2, spot.Y + 0.01, spot.Z + 0.5 + nz * 2));
        var foot = spot.Offset(nx * 2, 0, nz * 2);
        while (client.World.GetBlock(foot.Offset(0, -1, 0)) == BlockIds.Air && foot.Y > spot.Y - 6) foot = foot.Offset(0, -1, 0);
        server.SetBlocks([(foot, BlockIds.Torch)]);
        await RuinsSettle(s);
        s.Hud.Visible = false;
        await WallShot(s, spot.X + 0.5 + nx * 3, spot.Y + 0.6, spot.Z + 0.5 + nz * 3, spot.X + 0.5, spot.Y + 0.5, spot.Z + 0.5, "hoehle_fackel", 72, 1.5);
        await WallShot(s, spot.X + 0.5 + nx * 2 + nz, spot.Y + 0.8, spot.Z + 0.5 + nz * 2 + nx, spot.X + 0.5, spot.Y + 0.5, spot.Z + 0.5, "hoehle_nah", 72, 0.8);
        s.Hud.Visible = true;
    }
}
