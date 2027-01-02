using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Paket Relics: <c>RelicsWrecks</c> besucht je Schiffsart das nächste echte Wrack, <c>RelicsTemples</c> je Baustil den nächsten Tempel, <c>RelicsIce</c> Schiffe im Packeis, <c>RelicsFossils</c> eine Fundschicht, das Freilegen
/// und einen Ausstellungsraum, <c>RelicsItems</c> Symbole, Hand und Lexikon.
/// </summary>
public partial class Probe
{
    /// <summary>Das nächste Bauwerk dieser Art, wie die Weltentstehung es hinstellt.</summary>
    private static StructurePlan? RelicNear(TerrainGenerator gen, string key, Func<StructurePlan, bool>? like = null, bool far = false)
    {
        int c = WorldConstants.WorldCenter >> 8;
        // nach Norden und Süden weiter: Dort liegen die heißen und die eisigen Gegenden
        if (far) return (from z in Enumerable.Range(-110, 221) from x in Enumerable.Range(-5, 11) orderby x * x + z * z
                         let p = gen.Structures.Relics!.PlanOfCell(c + x, c + z) where p?.Def.Key == key && like?.Invoke(p) != false select p).FirstOrDefault();
        return (from z in Enumerable.Range(-14, 28) from x in Enumerable.Range(-14, 28) orderby x * x + z * z
                let p = gen.Structures.Relics!.PlanOfCell(c + x, c + z) where p is not null && p.Def.Key == key && like?.Invoke(p) != false select p).FirstOrDefault();
    }

    private async Task RelicVisit(GameSession s, StructurePlan plan, string name, bool sunken, (double Long, double Wide)? hull = null)
    {
        var client = s.Client;
        double top = Math.Max(WorldConstants.SeaLevel, plan.GroundY) + 24;
        client.SendChat("/gamemode kreativ"); // der Sturz schadet dann nicht
        client.SendChat("/zeit 11");
        await RuinsStand(s, new Vec3d(plan.X + 0.5, top, plan.Z + 0.5));
        var own = plan.Build().Blocks.Where(b => b.Value != BlockIds.Air && !BlockRegistry.IsLiquid(b.Value)).ToList();
        if (!await RuinsWait(() => own.Count(b => client.World.GetBlock(b.Key) == b.Value) > own.Count * 0.9, 60))
            Fail($"{plan.Def.Name} bei {plan.X}, {plan.GroundY}, {plan.Z}: nur {own.Count(b => client.World.GetBlock(b.Key) == b.Value)} von {own.Count} Blöcken stehen");
        await RuinsSettle(s);
        await Seconds(2);
        Note($"Füße {s.Player.WorldPosition}, am Server {s.Server!.PositionForTest("Probe")}");
        Note($"{plan.Def.Name} ({plan.Def.Epoch}) bei {plan.X}, {plan.GroundY}, {plan.Z}, Drehung {plan.Rotation}: {own.Count} Blöcke");
        s.Hud.Visible = false;
        int floor = !sunken && plan.GroundY < WorldConstants.SeaLevel - 4 ? WorldConstants.SeaLevel : plan.GroundY; // im Packeis liegt es auf der Decke
        Vec3d At(double x, double up, double z) // im Plan, vom Boden aus
        {
            var (dx, dz) = (plan.Rotation & 3) switch { 0 => (x, z), 1 => (-z, x), 2 => (-x, -z), _ => (z, -x) };
            return new Vec3d(plan.X + 0.5 + dx, floor + up, plan.Z + 0.5 + dz);
        }
        int r = plan.Def.Radius;
        double low = sunken ? Math.Min(7, WorldConstants.SeaLevel - plan.GroundY - 0.7) : 6;
        if (hull is var (l, w) && sunken) // unter Wasser sieht man nur ein kurzes Stück weit: nahe heran
        {
            await FurnishShot(s, At(l * 0.35, low, w + 5), At(-l * 0.1, 1.5, 0), $"{name}_schraeg", 75, 1.2);
            await FurnishShot(s, At(-l * 0.9, low, -w - 4), At(0, 1.5, 0), $"{name}_hinten", 75, 1.2);
            await FurnishShot(s, At(l * 0.25, 1.2, 0), At(-l, 1.2, 0), $"{name}_innen", 75, 1.2);
            s.Hud.Visible = true;
            return;
        }
        if (hull is var (l2, _)) await FurnishShot(s, At(l2 * 0.25, 1.4, 0), At(-l2, 1.4, 0), $"{name}_innen", 75, 1.2);
        await FurnishShot(s, At(r * 0.55, low, r * 0.95), At(0, 2.5, 0), $"{name}_schraeg", 62, 1.2);
        await FurnishShot(s, At(-r * 0.7, low, -r * 0.8), At(0, 2.5, 0), $"{name}_hinten", 62, 1.2);
        await FurnishShot(s, At(0.5, r * 1.5 + 6, r * 0.9), At(0, 0, 0), $"{name}_luft", 60, 1.2);
        s.Hud.Visible = true;
    }

    private async Task RelicsWrecks(GameSession s)
    {
        var gen = s.Server!.Generator;
        foreach (var form in ShipWrecks.Forms)
            foreach (var (seat, like) in new (string, Func<StructurePlan, bool>)[]
                     { ("see", p => gen.GroundWithoutLakes(p.X, p.Z).Height < WorldConstants.SeaLevel - 4), ("strand", p => gen.GroundWithoutLakes(p.X, p.Z).Height >= WorldConstants.SeaLevel - 4) })
            {
                if (RelicNear(gen, form.Key, like) is not { } plan) { Note($"{form.Name}, {seat}: keins in der Nähe"); continue; }
                await RelicVisit(s, plan, $"{form.Key}_{seat}", seat == "see", (form.Length / 16.0, form.HalfBeam / 8.0));
            }
    }

    /// <summary>Im Packeis steckt das Schiff bis übers Deck heraus; die nächsten liegen weit im Norden oder Süden.</summary>
    private async Task RelicsIce(GameSession s)
    {
        var gen = s.Server!.Generator;
        int seen = 0;
        foreach (var form in ShipWrecks.Forms)
        {
            if (seen == 2) break;
            if (RelicNear(gen, form.Key, p => gen.SeaFreezes(p.X, p.Z) && gen.GroundWithoutLakes(p.X, p.Z) is { Height: >= WorldConstants.SeaLevel - 9 and <= WorldConstants.SeaLevel - 5 }, far: true) is not { } plan) { Note($"{form.Name}, Eis: keins in der Nähe"); continue; }
            seen++;
            await RelicVisit(s, plan, $"{form.Key}_eis", sunken: false, (form.Length / 16.0, form.HalfBeam / 8.0));
        }
        if (seen == 0) Fail("kein Wrack im Eis gefunden");
    }

    private async Task RelicsTemples(GameSession s)
    {
        var gen = s.Server!.Generator;
        foreach (var def in TempleStructures.Defs)
        {
            if (RelicNear(gen, def.Key, far: true) is not { } plan) { Fail($"{def.Name}: keiner in der Nähe"); continue; }
            await RelicVisit(s, plan, def.Key, sunken: false);
        }
    }

    private async Task RelicsFossils(GameSession s)
    {
        var server = s.Server!;
        var gen = server.Generator;
        int c = WorldConstants.WorldCenter / TerrainGenerator.FossilCell;
        var bed = (from z in Enumerable.Range(-30, 60) from x in Enumerable.Range(-30, 60) orderby x * x + z * z let b = gen.FossilBedOf(c + x, c + z) where b is { Outcrop.Count: > 0 } select b).First();
        s.Client.SendChat("/gamemode kreativ");
        s.Client.SendChat("/zeit 11");
        int top = gen.SurfaceHeight(bed.X, bed.Z);
        await RuinsStand(s, new Vec3d(bed.X + 3.5, top + 3, bed.Z + 4.5));
        await RuinsSettle(s);
        Note($"Fundschicht bei {bed.X}, {bed.Y}, {bed.Z}: {bed.Family}, {bed.Pieces.Count} Stücke, Gelände {top}");
        if (!bed.Outcrop.Any(o => s.Client.World.GetBlock(o.Pos) == o.Block)) Fail("der Felsbuckel über der Fundschicht fehlt");
        s.Hud.Visible = false;
        var hump = bed.Outcrop.OrderByDescending(o => o.Pos.Y).First().Pos;
        int shot = 0;
        foreach (var (dx, dz) in new[] { (5, 3), (-4, 5), (-5, -3), (4, -5) }) // auf der Seite, wo das Gelände nicht höher steht
            if (gen.SurfaceHeight(hump.X + dx, hump.Z + dz) <= hump.Y && shot++ < 2)
                await FurnishShot(s, new Vec3d(hump.X + 0.5 + dx, hump.Y + 3.6, hump.Z + 0.5 + dz), hump.Center, $"fossil_buckel_{shot}", 50, 1);

        var (cx, y, cz) = await FurnishRoom(s, 48, 9, 5);
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        // alle Stufen in allen Gesteinen
        await ClutterSet(s, [.. from h in Enumerable.Range(0, 4) from f in Enumerable.Range(0, 3) from st in Enumerable.Range(0, 4)
            select (At(h * 4 - 8 + st, f, 0), RelicIds.FossilId(h, (FossilFamily)f, (FossilStage)st))], "Fossilien");
        await FurnishShot(s, Eye(0.5, 2.2, 7.5), Eye(0.5, 1.5, 0.5), "fossil_stufen", 62);
        await FurnishShot(s, Eye(-5.5, 2, 3), Eye(-6, 1.5, 0.5), "fossil_stufen_nah", 52);
        await ClutterSet(s, [.. from x in Enumerable.Range(-9, 19) from up in Enumerable.Range(0, 3) select (At(x, up, 0), BlockIds.Air)], "leerer Raum");

        // Ausstellung: fünf Skelette auf Sockeln, acht Wandstücke, eine Vitrine
        var show = new List<(BlockPos, ushort)>();
        for (int i = 0; i < RelicIds.WallKinds; i++) show.Add((At(i * 2 - 7, 2, 0), RelicIds.WallOf(i)));
        int[] rows = [-8, -2, 4, -8, -1], depth = [2, 2, 2, 6, 6];
        for (int b = 0; b < Fossils.Beasts.Length; b++)
        {
            var beast = Fossils.Beasts[b];
            int facing = beast.Side ? 2 : 3;
            var (sx, sz) = Fossils.Step(beast, facing);
            for (int i = 0; i < beast.Count; i++)
            {
                var at = At(rows[b] + (beast.Side ? beast.Count - 1 : 0) + sx * i, 0, depth[b] + sz * i);
                show.Add((at, (ushort)(RelicIds.Plinth + b % 3)));
                show.Add((at.Offset(0, 1, 0), RelicIds.PartId(beast.First + i, facing)));
            }
        }
        show.Add((At(7, 0, 6), Shelves.Showcase));
        await ClutterSet(s, show, "Ausstellung");
        for (int i = 0; i < 4; i++) server.PutInContainerForTest(At(7, 0, 6), i, new ItemStack(i < 2 ? RelicIds.WallOf(i * 3) : RelicIds.PartId(i * 4), 1));
        await Seconds(1);
        await FurnishShot(s, Eye(0.5, 4.2, 13), Eye(0.5, 1.4, 2.5), "ausstellung", 62);
        for (int b = 0; b < Fossils.Beasts.Length; b++)
        {
            double mid = rows[b] + Fossils.Beasts[b].Count / 2.0;
            await FurnishShot(s, Eye(mid + 0.6, 2.4, depth[b] + 4.4), Eye(mid, 1.6, depth[b] + 0.5), $"skelett_{b}", 58);
        }
        await FurnishShot(s, Eye(-3.5, 2.6, 3.4), Eye(-3.5, 2.5, 0), "wandstuecke_1", 66);
        await FurnishShot(s, Eye(4.5, 2.6, 3.4), Eye(4.5, 2.5, 0), "wandstuecke_2", 66);
        await FurnishShot(s, Eye(8.3, 1.5, 8), Eye(7.5, 0.6, 6.5), "vitrine", 46);

        // mit Meißel und Pinsel, wie im Spiel
        server.RunCommand("/gamemode ueberleben Probe");
        var stone = At(0, 0, 9);
        await ClutterSet(s, [(stone, RelicIds.FossilId(0, FossilFamily.Shell, FossilStage.Buried))], "Fossil");
        s.Hud.Visible = true;
        await RuinsStand(s, Eye(0.5, 0.01, 11.4));
        ushort chisel = ItemRegistry.All.First(d => d.Tool?.Kind == ToolKind.Chisel).Id, hammer = ItemRegistry.All.First(d => d.Tool?.Kind == ToolKind.Hammer).Id;
        await HandTo(s, 0, new ItemStack(chisel, 1));
        server.SetOffHandForTest("Probe", new ItemStack(hammer, 1));
        await Until(() => s.Client.OffHand.Id == hammer, 3, "Hammer in der Nebenhand");
        FossilStage Stage() => RelicIds.StageOf(s.Client.World.GetBlock(stone));
        int strokes = 0;
        for (; strokes < Fossils.ChiselStrokes * 2 + 4 && Stage() != FossilStage.Dusty; strokes++) { s.Client.UseBlock(stone); await Seconds(0.3); }
        Note($"Fossil: {strokes} Schläge bis {Stage()} (Block {BlockRegistry.Get(s.Client.World.GetBlock(stone)).Name}, Hand {s.Client.Inventory[0].Id}, Nebenhand {s.Client.OffHand.Id}, Füße {s.Player.WorldPosition}, am Server {server.PositionForTest("Probe")})");
        await Until(() => RelicIds.StageOf(s.Client.World.GetBlock(stone)) == FossilStage.Dusty, 5, "voll Staub");
        LookFrom(s, Eye(0.5, 0.01, 11.4), Eye(0.5, 0.5, 9.5));
        await Seconds(1);
        Shot("freilegen_staubig");
        await HandTo(s, 0, new ItemStack(RelicIds.Brush, 1));
        for (int i = 0; i < Fossils.BrushStrokes; i++) { s.Client.UseBlock(stone); await Seconds(0.2); }
        await Until(() => RelicIds.StageOf(s.Client.World.GetBlock(stone)) == FossilStage.Clean, 5, "sauber");
        await Seconds(0.5);
        Shot("freilegen_sauber");
        server.SetOffHandForTest("Probe", ItemStack.Empty);
        s.Client.SendChat("/gamemode kreativ");
    }

    private async Task RelicsItems(GameSession s)
    {
        var server = s.Server!;
        var (cx, g, cz) = await ClutterGround(s, 48, 8);
        s.Hud.Visible = true;
        var all = ItemCatalog.Listed.Select(d => d.Id).Where(i => RelicIds.Is(i) || RelicIds.IsItem(i)).ToList();
        Note($"{all.Count} Dinge im Katalog: {string.Join(", ", all.Select(i => ItemRegistry.Get(i).Name))}");
        for (int page = 0; page * 30 < all.Count; page++)
        {
            server.ClearInventoryForTest("Probe");
            int n = 0;
            foreach (ushort id in all.Skip(page * 30).Take(30)) server.SetSlotForTest("Probe", n++, new ItemStack(id, 1));
            await Seconds(0.6);
            s.SetInventoryOpen(true);
            await Seconds(1.2);
            Shot($"symbole_{page}");
            s.SetInventoryOpen(false);
        }
        var feet = new Vec3d(cx + 0.5, g + 1.01, cz + 3.5);
        await RuinsStand(s, feet);
        LookFrom(s, feet, new Vec3d(cx + 0.5, g + 1.2, cz - 2));
        foreach (ushort id in new ushort[] { RelicIds.Brush, RelicIds.Shard, RelicIds.PartId(0), RelicIds.PartId(13), RelicIds.WallOf(1), RelicIds.WallOf(5), RelicIds.Plinth + 1, RelicIds.ShipPlanks })
        {
            await HandTo(s, 0, new ItemStack(id, 1));
            await Seconds(0.5);
            Shot($"hand_{BlockOrItemKey(id)}");
        }
        server.ClearInventoryForTest("Probe");

        // Lexikon bei 1280 × 720 und mit größerer Oberfläche
        var size = s.GetWindow().Size;
        double ui = GameSettings.Options[GameOptions.UiScale];
        foreach (var (w, h, scale) in new[] { (1280, 720, 1.0), (1920, 1080, 1.5) })
        {
            s.GetWindow().Size = new Vector2I(w, h);
            GameSettings.Set(GameOptions.UiScale, scale);
            await Seconds(0.8);
            foreach (string lexicon in (string[])["guide:fossilien", "guide:wracks"])
            {
                s.OpenLexicon(lexicon);
                await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == lexicon, 3, "Lexikon: " + lexicon);
                await Seconds(0.8);
                Shot($"lexikon_{lexicon[6..]}_{scale * 100:0}");
                await Tap(Key.Escape);
                await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon zu");
            }
        }
        GameSettings.Set(GameOptions.UiScale, ui);
        s.GetWindow().Size = size;

        static string BlockOrItemKey(ushort id) => ItemRegistry.Get(id).Key;
    }
}
