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
/// Der weitere Zierat ab Kennung 50000: <c>FindsShow</c> stellt jedes Stück sortenweise aus und zeigt es aus der Nähe, dazu die Lampen bei Nacht;
/// <c>FindsItems</c> die Symbole und Stücke in der Hand; <c>FindsPlaces</c> Walgerippe und Wracks am Strand, die Lager aller Händlerarten und Ruinen.
/// </summary>
public partial class Probe
{
    private async Task FindsShow(GameSession s)
    {
        var (cx, g, cz) = await ClutterGround(s, 48, 14);
        await ClutterSet(s, [.. from x in Enumerable.Range(-10, 21) from z in Enumerable.Range(-9, 16) select (new BlockPos(cx + x, g, cz + z), BlockIds.PinePlanks)], "Boden");
        s.Hud.Visible = false;
        await RuinsStand(s, new Vec3d(cx + 0.5, g + 1.01, cz + 10.5));
        int shown = 0, page = 0;
        for (int i = Clutter.FirstCount; i < Clutter.Count;)
        {
            // eine Reihe: so viele Stücke derselben Sorte, wie nebeneinander passen; große brauchen auch links und rechts Platz
            var row = new List<(int Piece, int X)>();
            int at = 0, first = i;
            while (i < Clutter.Count && Clutter.All[i].Group == Clutter.All[first].Group && row.Count < 5)
            {
                var over = Clutter.All[i].Over;
                int west = over.West > 2 ? 1 : 0, east = over.East > 2 ? 1 : 0;
                if (row.Count > 0 && at + west + east > 9) break;
                row.Add((i, at + west));
                at += west + east + 2;
                i++;
            }
            double middle = (row[0].X + row[^1].X) / 2.0;
            var put = new List<(BlockPos, ushort)>();
            foreach (var (piece, x) in row)
            {
                var p = new BlockPos(cx + x - (int)middle, g + 1, cz);
                if (Clutter.All[piece].Spot is ClutterSpot.Wall or ClutterSpot.Lean)
                    for (int up = 0; up < 2; up++) put.Add((p.Offset(0, up, -1), BlockIds.DryStoneWall));
                put.Add((p, Clutter.Make(piece, true, 0)));
                shown++;
            }
            await ClutterSet(s, put, $"Reihe {page}");
            double mid = cx + 0.5 + middle - (int)middle, far = Math.Max(3.2, row[^1].X * 0.55 + 1.2);
            await Closeup(s, () => (s.Renderer.ToLocal(new Vec3d(mid + 0.9, g + 1.6 + far * 0.45, cz + 0.6 + far)), s.Renderer.ToLocal(new Vec3d(mid, g + 1.45, cz + 0.4))),
                $"funde_{page++:00}_{Clutter.All[row[0].Piece].Group}", 40, 0.3);
            await ClutterSet(s, [.. put.Select(p => (p.Item1, BlockIds.Air))], "abräumen");
        }
        Note($"Zierat: {shown} neue Stücke auf {page} Bildern");

        // was leuchtet, bei Nacht: links morsch, rechts heil
        s.Client.SendChat("/zeit 23");
        var night = new List<(BlockPos, ushort)>();
        int[] lamps = [.. Enumerable.Range(Clutter.FirstCount, Clutter.Count - Clutter.FirstCount).Where(k => Clutter.All[k].Light > 0)];
        for (int k = 0; k < lamps.Length; k++)
            foreach (bool whole in new[] { false, true })
            {
                var p = new BlockPos(cx + (whole ? 3 : -3), g + 1, cz + 2 - 4 * k);
                if (Clutter.All[lamps[k]].Spot == ClutterSpot.Wall) night.Add((p.Offset(0, 0, -1), BlockIds.DryStoneWall));
                night.Add((p, Clutter.Make(lamps[k], whole, 0)));
            }
        await ClutterSet(s, night, "Lampen");
        await Seconds(1.5);
        await Closeup(s, () => (s.Renderer.ToLocal(new Vec3d(cx + 0.5, g + 3.6, cz + 8.5)), s.Renderer.ToLocal(new Vec3d(cx + 0.5, g + 1.2, cz))), "funde_nacht", 60, 1.2);
        await ClutterSet(s, [.. night.Select(p => (p.Item1, BlockIds.Air))], "abräumen");
        s.Client.SendChat("/zeit 11");
        s.Hud.Visible = true;
    }

    private async Task FindsItems(GameSession s)
    {
        var server = s.Server!;
        await ClutterGround(s, 80, 6);
        var items = Clutter.Items.Skip(Clutter.FirstCount).ToList();
        for (int page = 0; page * 30 < items.Count; page++)
        {
            server.ClearInventoryForTest("Probe");
            var part = items.Skip(page * 30).Take(30).ToList();
            for (int i = 0; i < part.Count; i++) server.SetSlotForTest("Probe", i, new ItemStack(part[i], 1));
            await Until(() => s.Client.Inventory[part.Count - 1].Id == part[^1], 5, "Zierat im Rucksack");
            await Seconds(0.3);
            s.SetInventoryOpen(true);
            await Seconds(1.2);
            Shot($"funde_symbole_{page}");
            s.SetInventoryOpen(false);
            await Seconds(0.3);
        }
        foreach (var key in new[] { "whale_skull", "whale_ribs", "skeleton_lying", "fishbones", "boat_bow", "tank_glass_large", "boiler_big", "bottles", "pipe_lamp", "coat_stand", "pelt_large", "rocking_horse", "ware_clothes", "ware_jewels", "mine_cart", "sarcophagus", "wine_rack", "rowboat", "handcart", "urn", "miners_tools", "pit_lamp" })
        {
            server.ClearInventoryForTest("Probe");
            server.SetSlotForTest("Probe", 0, new ItemStack(Clutter.Item(key), 1));
            await Until(() => s.Client.Inventory[0].Id == Clutter.Item(key), 3, $"{key} im Fach");
            s.Client.SelectSlot(0);
            await Seconds(0.7);
            Shot($"funde_hand_{key}");
        }
        server.ClearInventoryForTest("Probe");
    }

    private async Task FindsPlaces(GameSession s)
    {
        var server = s.Server!;
        var client = s.Client;
        var gen = server.Generator;
        var home = s.Player.WorldPosition;
        var here = home.ToBlockPos();
        s.SetInventoryOpen(false);
        client.SendChat("/zeit 11");
        client.SendChat("/wetter klar");

        // Lager: jede Händlerart einmal, reihum in jeder Bauart
        foreach (var kind in Enum.GetValues<TraderKind>())
        {
            var type = (CampType)((int)kind % 6);
            var (x, y, z) = await ClutterGround(s, 60 + (int)kind * 24, 11);
            var plan = StructurePlan.Create(gen, CampBuilds.Def(type, kind), x, z);
            int lift = y - plan.GroundY;
            var blocks = plan.Build().Blocks.Select(b => (At: b.Key.Offset(0, lift, 0), Id: b.Value)).Where(b => b.At.Y >= y - 2).ToList();
            server.SetBlocks([.. blocks.Where(b => b.Id == BlockIds.Air)]); // ungeprüft: an einem Ufer liefe Wasser in die geräumten Felder
            await ClutterSet(s, [.. blocks.Where(b => b.Id != BlockIds.Air)], $"Lager {type}");
            s.Hud.Visible = false;
            await Closeup(s, () => (s.Renderer.ToLocal(new Vec3d(x + 3.5, y + 4.2, z + 10.5)), s.Renderer.ToLocal(new Vec3d(x + 0.3, y + 1.2, z + 2.5))), $"funde_lager_{kind}_{type}", 62, 0.8);
            s.Hud.Visible = true;
        }

        // Ruinen: die neuen Stücke von nahem
        int n = 0;
        foreach (var key in new[] { "factory_ruin", "castle_ruin", "homestead", "mill_ruin", "bronze_barrow", "chapel" })
        {
            var def = StructureRegistry.All.First(d => d.Key == key);
            var (x, y, z) = await ClutterGround(s, 300 + n++ * 80, def.Radius + 8);
            if (server.PlaceStructureForTest(def.Key, x, z, 0) is not { } placed) { Fail($"{def.Key}: der Server kennt die Art nicht"); continue; }
            var things = placed.Build.Blocks.Where(b => Clutter.Is(b.Value)).OrderBy(b => b.Key.X).ThenBy(b => b.Key.Z).ToList();
            await RuinsWait(() => things.All(t => client.World.GetBlock(t.Key) == t.Value), 30);
            await RuinsSettle(s);
            Note($"{def.Name}: {string.Join(", ", things.Select(t => Clutter.PieceOf(t.Value)!.Name))}");
            foreach (var (pos, id) in things.Where(t => Clutter.PieceOf(t.Value)!.Spot is ClutterSpot.Floor or ClutterSpot.Lean))
            {
                var under = pos.Offset(0, -1, 0);
                ushort real = client.World.GetBlock(under), meant = placed.Build.Blocks.GetValueOrDefault(under);
                // Sand und Kies fallen hier, weil der Probelauf das Gelände vorher eingeebnet hat; der Plan rechnet mit dem alten
                if (!BlockRegistry.IsOpaque(real) && !Selfcraft.Core.World.Falling.IsLoose(meant)) Fail($"{def.Name}: {Clutter.PieceOf(id)!.Name} schwebt, darunter {BlockRegistry.Get(real).Name} statt {BlockRegistry.Get(meant).Name}");
            }
            s.Hud.Visible = false;
            int shots = 0;
            foreach (var (pos, id) in things.Where(t => Clutter.IndexOf(t.Value) >= Clutter.FirstCount).OrderByDescending(t => Clutter.PieceOf(t.Value)!.Over.Any))
            {
                if (shots >= 3) break;
                var from = ClutterViews.Select(d => pos.Offset(d.X, 0, d.Z))
                    .FirstOrDefault(p => client.World.GetBlock(p) == BlockIds.Air && client.World.GetBlock(p.Offset(0, 1, 0)) == BlockIds.Air
                        && client.World.GetBlock(pos.Offset((p.X - pos.X) / 2, 0, (p.Z - pos.Z) / 2)) is var between && (between == BlockIds.Air || between == id));
                if (from == default) continue;
                await Closeup(s, () => (s.Renderer.ToLocal(new Vec3d(from.X + 0.5, from.Y + 1.35, from.Z + 0.5)), s.Renderer.ToLocal(pos.Center)), $"funde_ruine_{def.Key}_{shots++}_{Clutter.PieceOf(id)!.Key}", 66, 0.6);
            }
            s.Hud.Visible = true;
        }

        // die nächsten Strandfunde der echten Welt, wie die Weltentstehung sie hinlegt
        var forms = gen.DetailsIn(here.X - 4000, here.Z - 4000, here.X + 4000, here.Z + 4000).Where(f => f.Kind is DetailKind.Whale or DetailKind.Shipwreck or DetailKind.Flotsam)
            .OrderBy(f => (long)(f.X - here.X) * (f.X - here.X) + (long)(f.Z - here.Z) * (f.Z - here.Z)).ToList();
        Note($"Strandfunde im Umkreis von 4 km: {string.Join(", ", forms.GroupBy(f => f.Kind).Select(k => $"{k.Key} {k.Count()}"))}");
        foreach (var form in forms.Where(f => f.Kind == DetailKind.Whale).Take(2).Concat(forms.Where(f => f.Kind == DetailKind.Shipwreck).Take(3)).Concat(forms.Where(f => f.Kind == DetailKind.Flotsam).Take(3)))
        {
            int y = gen.SurfaceHeight(form.X, form.Z);
            await RuinsStand(s, new Vec3d(form.X + 4.5, Math.Max(gen.SurfaceHeight(form.X + 4, form.Z + 6), WorldConstants.SeaLevel) + 1.01, form.Z + 6.5));
            if (!await RuinsWait(() => form.Blocks.All(b => client.World.HasChunk(new BlockPos(b.X, b.Y, b.Z).Chunk) && client.World.GetBlock(new BlockPos(b.X, b.Y, b.Z)) == b.Id), 40)) Fail($"{form.Kind} bei ({form.X}, {form.Z}) steht nicht wie geplant");
            await RuinsSettle(s);
            client.SendChat("/zeit 11");
            s.Hud.Visible = false;
            bool big = form.Kind != DetailKind.Flotsam;
            string name = $"funde_strand_{form.Kind}_{form.X - here.X}_{form.Z - here.Z}";
            await Closeup(s, () => (s.Renderer.ToLocal(new Vec3d(form.X + (big ? 5 : 2), y + (big ? 4.5 : 2.6), form.Z + (big ? 7 : 3.4))), s.Renderer.ToLocal(new Vec3d(form.X + 0.5, y + 1.3, form.Z + 0.5))), name, 60, 1);
            if (big) await Closeup(s, () => (s.Renderer.ToLocal(new Vec3d(form.X - 5.5, y + 3, form.Z - 4.5)), s.Renderer.ToLocal(new Vec3d(form.X + 0.5, y + 1.3, form.Z + 0.5))), name + "_b", 60, 0.6);
            s.Hud.Visible = true;
        }
        await RuinsStand(s, home);
    }
}
