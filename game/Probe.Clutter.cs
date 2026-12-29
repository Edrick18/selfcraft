using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content.Trade;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Ruinen-Zierat: <c>ClutterShow</c> stellt alle Stücke sortenweise aus und zeigt sie aus der Nähe, dazu die Lampen bei Nacht; <c>ClutterItems</c> die Symbole
/// im Rucksack und einige Stücke in der Hand; <c>ClutterPlaces</c> Ruinen, ein Händlerlager und das Wiederherstellen mit Pechleim.
/// </summary>
public partial class Probe
{
    /// <summary>Ein ebener Platz abseits der Landestelle, den Spieler an seinen Südrand.</summary>
    private async Task<(int X, int Y, int Z)> ClutterGround(GameSession s, int away, int half)
    {
        var server = s.Server!;
        var home = s.Player.WorldPosition;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        server.RemoveCreaturesNearForTest(home, 60);
        int cx = home.ToBlockPos().X + away, cz = home.ToBlockPos().Z;
        await RuinsStand(s, new Vec3d(cx + 0.5, Math.Max(server.Generator.SurfaceHeight(cx, cz + half + 3), WorldConstants.SeaLevel) + 1.01, cz + half + 3.5));
        int g = Math.Max(server.Generator.SurfaceHeight(cx, cz), WorldConstants.SeaLevel);
        var changes = RuinsPlatform(s.Client, cx, cz, half, g, 3, 12);
        if (changes.Count > 0) server.SetBlocks([.. changes]);
        return (cx, g, cz);
    }

    private async Task ClutterSet(GameSession s, List<(BlockPos At, ushort Id)> put, string what)
    {
        s.Server!.SetBlocks([.. put]);
        if (!await RuinsWait(() => put.All(p => s.Client.World.GetBlock(p.At) == p.Id), 15)) Fail($"{what}: kam nicht im Spiel an");
        await RuinsSettle(s);
    }

    private async Task ClutterShow(GameSession s)
    {
        var (cx, g, cz) = await ClutterGround(s, 48, 14);
        // Pflaster als Boden, damit sich die Stücke abheben
        await ClutterSet(s, [.. from x in Enumerable.Range(-9, 19) from z in Enumerable.Range(-9, 16) select (new BlockPos(cx + x, g, cz + z), BlockIds.PinePlanks)], "Boden");
        s.Hud.Visible = false;
        await RuinsStand(s, new Vec3d(cx + 0.5, g + 1.01, cz + 10.5));

        const int perRow = 5;
        foreach (var group in Enum.GetValues<ClutterGroup>())
        {
            var pieces = Enumerable.Range(0, Clutter.Count).Where(i => Clutter.All[i].Group == group).ToList();
            var put = new List<(BlockPos, ushort)>();
            var rows = new List<(int Z, List<int> Items)>();
            for (int r = 0; r * perRow < pieces.Count; r++)
            {
                var row = pieces.Skip(r * perRow).Take(perRow).ToList();
                int z = cz - (r % 4) * 3 + 3;
                rows.Add((z, row));
                for (int k = 0; k < row.Count; k++)
                {
                    var piece = Clutter.All[row[k]];
                    var at = new BlockPos(cx - 4 + k * 2, g + 1, z);
                    // an die Wand: ein Block dahinter; an die Decke: ein Block darüber
                    if (piece.Spot is ClutterSpot.Wall or ClutterSpot.Lean)
                        for (int up = 0; up < 2; up++) put.Add((at.Offset(0, up, -1), BlockIds.DryStoneWall));
                    if (piece.Spot == ClutterSpot.Hang) put.Add((at.Offset(0, 1, 0), BlockIds.Planks));
                    put.Add((at, Clutter.Make(row[k], true, 0)));
                }
            }
            // je vier Reihen ein Aufbau (sonst verdecken sie sich)
            for (int block = 0; block * 4 < rows.Count; block++)
            {
                var part = rows.Skip(block * 4).Take(4).ToList();
                var mine = put.Where(p => part.Any(row => row.Items.Any(i => Clutter.Is(p.Item2) && Clutter.IndexOf(p.Item2) == i) || !Clutter.Is(p.Item2) && (p.Item1.Z == row.Z || p.Item1.Z == row.Z - 1))).ToList();
                await ClutterSet(s, mine, $"{group}");
                for (int r = 0; r < part.Count; r++)
                {
                    int z = part[r].Z;
                    // die Reihe davor kurz wegräumen, sie stünde im Bild
                    var front = mine.Where(p => p.Item1.Z > z + 1).ToList();
                    if (front.Count > 0) await ClutterSet(s, [.. front.Select(p => (p.Item1, BlockIds.Air))], "wegräumen");
                    await Closeup(s, () => (s.Renderer.ToLocal(new Vec3d(cx + 0.9, g + 3.3, z + 4.4)), s.Renderer.ToLocal(new Vec3d(cx + 0.5, g + 1.35, z + 0.4))),
                        $"zierat_{(int)group}{group}_{block * 4 + r}", 62, 0.3);
                }
                var clear = mine.Select(p => (p.Item1, BlockIds.Air)).ToList();
                await ClutterSet(s, clear, "abräumen");
            }
        }

        // die Lampen bei Nacht: links morsch, rechts wiederhergestellt
        var lamps = Enumerable.Range(0, Clutter.Count).Where(i => Clutter.All[i].Light > 0).ToList();
        var night = new List<(BlockPos, ushort)>();
        for (int k = 0; k < lamps.Count; k++)
        {
            var at = new BlockPos(cx - 7 + k * 2 - (k >= 5 ? 10 : 0), g + 1, cz - (k >= 5 ? 5 : 0) + 2);
            var piece = Clutter.All[lamps[k]];
            if (piece.Spot == ClutterSpot.Wall) night.Add((at.Offset(0, 0, -1), BlockIds.DryStoneWall));
            if (piece.Spot == ClutterSpot.Hang) night.Add((at.Offset(0, 1, 0), BlockIds.Planks));
            night.Add((at, Clutter.Make(lamps[k], true, 0)));
        }
        s.Client.SendChat("/zeit 23");
        await ClutterSet(s, night, "Lampen");
        await Seconds(1.5);
        await Closeup(s, () => (s.Renderer.ToLocal(new Vec3d(cx - 2.5, g + 3.4, cz + 8.5)), s.Renderer.ToLocal(new Vec3d(cx - 2.5, g + 1.2, cz))), "zierat_nacht", 60, 1.2);
        await Closeup(s, () => (s.Renderer.ToLocal(new Vec3d(cx - 4.5, g + 2.4, cz + 5)), s.Renderer.ToLocal(new Vec3d(cx - 4.5, g + 1.3, cz + 2))), "zierat_nacht_nah", 55, 0.8);
        // dieselben morsch: dunkel
        await ClutterSet(s, [.. night.Where(p => Clutter.Is(p.Item2)).Select(p => (p.Item1, Clutter.Make(Clutter.IndexOf(p.Item2), false, 0)))], "morsche Lampen");
        await Closeup(s, () => (s.Renderer.ToLocal(new Vec3d(cx - 2.5, g + 3.4, cz + 8.5)), s.Renderer.ToLocal(new Vec3d(cx - 2.5, g + 1.2, cz))), "zierat_nacht_morsch", 60, 1.2);
        s.Client.SendChat("/zeit 11");
        s.Hud.Visible = true;
    }

    private async Task ClutterItems(GameSession s)
    {
        var server = s.Server!;
        await ClutterGround(s, 80, 6);
        var items = Clutter.Items.ToList();
        for (int page = 0; page * 30 < items.Count; page++)
        {
            server.ClearInventoryForTest("Probe");
            var part = items.Skip(page * 30).Take(30).ToList();
            for (int i = 0; i < part.Count; i++) server.SetSlotForTest("Probe", i, new ItemStack(part[i], 1));
            await Until(() => s.Client.Inventory[part.Count - 1].Id == part[^1], 5, "Zierat im Rucksack");
            await Seconds(0.3);
            s.SetInventoryOpen(true);
            await Seconds(1.2);
            Shot($"symbole_{page}");
            s.SetInventoryOpen(false);
            await Seconds(0.3);
        }
        foreach (var key in new[] { "lantern_rusty", "amphora", "statue", "books_stack", "awning_red", "table_long", "skeleton", "toolrack", "rubble_stone" })
        {
            server.ClearInventoryForTest("Probe");
            server.SetSlotForTest("Probe", 0, new ItemStack(Clutter.Item(key), 1));
            await Until(() => s.Client.Inventory[0].Id == Clutter.Item(key), 3, $"{key} im Fach");
            s.Client.SelectSlot(0);
            await Seconds(0.7);
            Shot($"hand_{key}");
        }
        server.ClearInventoryForTest("Probe");
    }

    private async Task ClutterPlaces(GameSession s)
    {
        var server = s.Server!;
        var client = s.Client;
        var gen = server.Generator;

        // Wiederherstellen: Hinweis, Rechtsklick, abbauen
        var (cx, g, cz) = await ClutterGround(s, 112, 8);
        var statue = new BlockPos(cx, g + 1, cz);
        await ClutterSet(s, [(statue, Clutter.Make(Clutter.Find("statue"), false, 0))], "Statue");
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.Pitch, 2));
        await Until(() => client.Inventory[0].Id == ItemIds.Pitch, 3, "Pechleim im Fach");
        client.SelectSlot(0);
        var near = new Vec3d(cx + 0.5, g + 1.01, cz + 2.8);
        await RuinsStand(s, near);
        RuinsAim(s, near, new Vec3d(cx + 0.5, g + 1.55, cz + 0.5));
        await Seconds(0.8);
        Shot("wiederherstellen_1_morsch");
        client.UseBlock(statue);
        await Until(() => Clutter.IsRepaired(client.World.GetBlock(statue)), 5, "wiederhergestellt");
        await Seconds(0.8);
        Shot("wiederherstellen_2_heil");
        client.RequestBreak(statue);
        await Until(() => client.World.GetBlock(statue) == BlockIds.Air, 5, "abgebaut");
        await Until(() => server.CountForTest(Clutter.Item("statue")) == 1, 6, "die Statue kommt mit");
        Note("Zierat: wiederhergestellt und abgebaut, die Statue ist da");

        // Händlerlager: die Waren stehen als Schmuck herum
        foreach (var (type, away) in new[] { (CampType.Plains, 150), (CampType.Cold, 190) })
        {
            var (x, y, z) = await ClutterGround(s, away, 11);
            var plan = StructurePlan.Create(gen, CampBuilds.Def(type), x, z);
            var build = plan.Build();
            int lift = y - plan.GroundY;
            var put = build.Blocks.Select(b => (At: b.Key.Offset(0, lift, 0), Id: b.Value)).Where(b => b.At.Y >= y - 2).ToList();
            await ClutterSet(s, put, $"Lager {type}");
            s.Hud.Visible = false;
            await Closeup(s, () => (s.Renderer.ToLocal(new Vec3d(x + 6.5, y + 5, z + 9.5)), s.Renderer.ToLocal(new Vec3d(x + 0.5, y + 1, z))), $"lager_{type}_1", 62, 0.8);
            await Closeup(s, () => (s.Renderer.ToLocal(new Vec3d(x - 7.5, y + 4, z + 5.5)), s.Renderer.ToLocal(new Vec3d(x - 2, y + 1, z - 1))), $"lager_{type}_2", 62, 0.8);
            s.Hud.Visible = true;
        }

        // Ruinen: aus drei Bauwerken je die Stellen mit Kram, von nahem
        int n = 0;
        foreach (var key in new[] { "iron", "bronze", "stone", "mechanics" })
        {
            var def = StructureRegistry.All.Where(d => d.Epoch == key switch { "iron" => Epoch.Iron, "bronze" => Epoch.Bronze, "stone" => Epoch.Stone, _ => Epoch.Mechanics })
                .OrderByDescending(d => d.Radius).First();
            var (x, y, z) = await ClutterGround(s, 240 + n++ * 70, def.Radius + 8);
            if (server.PlaceStructureForTest(def.Key, x, z, 0) is not { } placed) { Fail($"{def.Key}: der Server kennt die Art nicht"); continue; }
            var things = placed.Build.Blocks.Where(b => Clutter.Is(b.Value)).OrderBy(b => b.Key.X).ThenBy(b => b.Key.Z).ToList();
            await RuinsWait(() => things.All(t => client.World.GetBlock(t.Key) == t.Value), 30);
            await RuinsSettle(s);
            Note($"{def.Name}: {things.Count} Stücke: {string.Join(", ", things.Select(t => Clutter.PieceOf(t.Value)!.Name))}");
            s.Hud.Visible = false;
            await Closeup(s, () => (s.Renderer.ToLocal(new Vec3d(x + 0.5, y + def.Up + 9, z + def.Radius + 6)), s.Renderer.ToLocal(new Vec3d(x + 0.5, y, z))), $"ruine_{def.Key}_oben", 62, 1);
            int shots = 0;
            foreach (var (pos, id) in things)
            {
                if (shots >= 4) break;
                // ein freies Feld daneben, von dem aus man es sieht
                var from = ClutterViews.Select(d => pos.Offset(d.X, 0, d.Z))
                    .FirstOrDefault(p => client.World.GetBlock(p) == BlockIds.Air && client.World.GetBlock(p.Offset(0, 1, 0)) == BlockIds.Air
                        && client.World.GetBlock(pos.Offset((p.X - pos.X) / 2, 0, (p.Z - pos.Z) / 2)) is var between && (between == BlockIds.Air || between == id));
                if (from == default) continue;
                var piece = Clutter.PieceOf(id)!;
                await Closeup(s, () => (s.Renderer.ToLocal(new Vec3d(from.X + 0.5, from.Y + 1.35, from.Z + 0.5)), s.Renderer.ToLocal(pos.Center)), $"ruine_{def.Key}_{shots++}_{piece.Key}", 66, 0.6);
            }
            s.Hud.Visible = true;
        }
    }

    private static readonly (int X, int Z)[] ClutterViews = [(2, 2), (-2, 2), (2, -2), (-2, -2), (0, 2), (2, 0), (-2, 0), (0, -2), (1, 1), (-1, 1), (1, -1), (-1, -1)];
}
