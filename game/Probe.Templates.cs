using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Was man formt, schlägt und schmiedet, neben dem, was man daraus hinstellt: links das fertige Werkstück, daneben dasselbe roh und gebrannt.
/// Dazu, wo die Stücke sonst stehen: Regal, Tisch, Feuer, Hand, und die Vorlagenauswahl.
/// </summary>
public partial class Probe
{
    private async Task TemplatesLook(GameSession s)
    {
        var feet = await CleanGround(s);
        s.Hud.Visible = false;
        await TemplatesWorked(s, feet);
        await TemplatesForged(s, feet);
        await TemplatesAround(s, feet);
        s.Hud.Visible = true;
        await TemplatesChosen(s, feet);
        s.Server!.ClearInventoryForTest("Probe");
        WearPacks(s);
    }

    /// <summary>Aus zwei Blöcken Abstand schräg von oben und von der Seite.</summary>
    private async Task TemplateShots(GameSession s, BlockPos middle, string name, double wide = 0)
    {
        var at = new Vec3d(middle.X + 0.5, middle.Y, middle.Z + 0.5);
        await Closeup(s, () => (s.Renderer.ToLocal(at + new Vec3d(0, 1.35, 1.9 + wide)), s.Renderer.ToLocal(at + new Vec3d(0, 0.1, 0))), name + "_a", 50, 0.12);
        await Closeup(s, () => (s.Renderer.ToLocal(at + new Vec3d(0, 0.28, 2.3 + wide)), s.Renderer.ToLocal(at + new Vec3d(0, 0.28, 0))), name + "_b", 50, 0.12);
    }

    /// <summary>Wo das Stück als Block steht und nicht abgelegt wird.</summary>
    private static ushort StandingBlock(ushort item) => item == ItemIds.RawVessel || !BlockRegistry.Exists(item) || BlockRegistry.Get(item).Render != RenderKind.Model ? BlockIds.Air : item;

    private async Task TemplatesWorked(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        var recipes = Workpieces.All.Where(r => r.Kind is WorkKind.Clay or WorkKind.FireClay or WorkKind.Knapping or WorkKind.Carving).ToArray();
        for (int from = 0; from < recipes.Length; from += 12)
        {
            var part = recipes.Skip(from).Take(12).ToArray();
            BlockPos At(int i) => feet.Offset(-5 + 5 * (i % 3), 0, -3 - 3 * (i / 3));
            var blocks = new List<(BlockPos, ushort)>();
            var lying = new List<(BlockPos At, ushort Block, ItemStack[] Items)>();
            for (int i = 0; i < part.Length; i++)
            {
                var made = part[i].Output;
                ushort fired = FireRules.Fired(made.Id), alone = StandingBlock(made.Id), done = fired == 0 ? BlockIds.Air : StandingBlock(fired);
                if (alone != 0) blocks.Add((At(i), alone));
                else if (GroundOf(made.WithCount(1)) is { } raw) lying.Add((At(i), 0, raw));
                if (done != 0) blocks.Add((At(i).Offset(1, 0, 0), done));
                else if (fired != 0 && Metals.MoldOf(fired) is not null) lying.Add((At(i).Offset(1, 0, 0), BlockIds.CastingMold, [new ItemStack(fired, 1)]));
                else if (GroundOf(fired != 0 ? new ItemStack(fired, 1) : made) is { } goods) lying.Add((At(i).Offset(1, 0, 0), 0, goods));
            }
            server.SetBlocks([.. blocks]);
            await Lay(s, [.. lying.Where(l => l.Block != BlockIds.CastingMold)]);
            server.SetBlocks([.. lying.Where(l => l.Block == BlockIds.CastingMold).Select(l => (l.At, l.Block))]);
            foreach (var l in lying.Where(l => l.Block == BlockIds.CastingMold)) server.PutInContainerForTest(l.At, 0, l.Items[0]);
            for (int i = 0; i < part.Length; i++) server.ShowFinishedForTest(At(i).Offset(-1, 0, 0), part[i]);
            await Until(() => Enumerable.Range(0, part.Length).All(i => s.Client.Workpieces.ContainsKey(At(i).Offset(-1, 0, 0))), 4, "Werkstücke liegen da");
            await Seconds(0.6);
            for (int i = 0; i < part.Length; i++) await TemplateShots(s, At(i), $"form_{from + i:00}_{ItemRegistry.Get(part[i].Output.Id).Key}{(part[i].Output.Count > 1 ? "_" + part[i].Output.Count : "")}");
            server.SetBlocks([.. Enumerable.Range(0, part.Length).SelectMany(i => Enumerable.Range(-1, 3).Select(x => (At(i).Offset(x, 0, 0), BlockIds.Air)))]);
            await Seconds(0.4);
        }
    }

    /// <summary>So liegen sie am Boden: eines allein, mehrere in ihren Vierteln oder als Haufen.</summary>
    private static ItemStack[]? GroundOf(ItemStack goods)
    {
        if (goods.Count <= 1 || GroundPiles.HeapOf(goods.Id) is not null) return [goods];
        return [.. Enumerable.Repeat(goods.WithCount(1), Math.Min(goods.Count, 4))];
    }

    private async Task TemplatesForged(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        var recipes = Forging.All.GroupBy(r => string.Join(",", r.Heights)).Select(g => g.First()).ToArray();
        for (int from = 0; from < recipes.Length; from += 12)
        {
            var part = recipes.Skip(from).Take(12).ToArray();
            BlockPos At(int i) => feet.Offset(-5 + 5 * (i % 3), 0, -3 - 3 * (i / 3));
            server.SetBlocks([.. Enumerable.Range(0, part.Length).Select(i => (At(i).Offset(-1, 0, 0), BlockIds.AnvilSouth))]);
            await Lay(s, [.. part.Select((r, i) => (At(i), (ushort)0, new[] { r.Output.WithCount(1) })), .. part.Select((r, i) => (At(i).Offset(1, 0, 0), (ushort)0,
                GroundPiles.HeapOf(r.Output.Id) is not null ? new[] { r.Output.WithCount(12) } : GroundPiles.IsLong(r.Output.Id) ? [r.Output.WithCount(1), r.Output.WithCount(1)] : GroundPiles.Layout(r.Output.Id).Spots == 1 ? [r.Output.WithCount(1)]
                    : [.. Enumerable.Repeat(r.Output.WithCount(1), 4)]))]);
            for (int i = 0; i < part.Length; i++) server.ShowForgedForTest(At(i).Offset(-1, 0, 0), part[i]);
            await Until(() => Enumerable.Range(0, part.Length).All(i => s.Client.Anvils.ContainsKey(At(i).Offset(-1, 0, 0))), 4, "Schmiedestücke liegen auf");
            await Seconds(0.5);
            for (int i = 0; i < part.Length; i++) await TemplateShots(s, At(i), $"schmied_{from + i:00}_{ItemRegistry.Get(part[i].Output.Id).Key}", 0.3);
            server.SetBlocks([.. Enumerable.Range(0, part.Length).SelectMany(i => Enumerable.Range(-1, 3).Select(x => (At(i).Offset(x, 0, 0), BlockIds.Air)))]);
            await Seconds(0.4);
        }
    }

    /// <summary>Regal, Tisch, Feuer, Gussformen leer und gefüllt, bepflanzte Töpfe, vier in einer Reihe am Boden und die Hand.</summary>
    private async Task TemplatesAround(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        static ItemStack I(ushort id, int n = 1) => new(id, n);
        ItemStack[] pots = [I(ItemIds.CookingPot), I(ItemIds.Crock), I(ItemIds.Bowl), I(ItemIds.Crucible)], raws = [I(ItemIds.RawCookingPot), I(ItemIds.RawCrock), I(ItemIds.RawBowl), I(ItemIds.RawCrucible)];
        ItemStack[] more = [I(ItemIds.Cup), I(Decor.FlowerPot), I(ItemIds.OilLampEmpty), I(ItemIds.PotMeal0)], heads = [I(ItemRegistry.Head(FlintHead.Blade)), I(ItemRegistry.Head(FlintHead.Axe)), I(ItemRegistry.Head(FlintHead.Shovel)), I(ItemRegistry.Head(FlintHead.Spear))];
        var stone = Enumerable.Range(-6, 13).Select(x => (feet.Offset(x, 0, -9), BlockIds.Granite)).Concat(Enumerable.Range(-6, 13).Select(x => (feet.Offset(x, 1, -9), BlockIds.Granite)));
        BlockPos shelfA = feet.Offset(-4, 1, -8), shelfB = feet.Offset(-3, 1, -8), shelfC = feet.Offset(-2, 1, -8), show = feet.Offset(-1, 0, -8), table = feet.Offset(2, 0, -5), fire = feet.Offset(5, 0, -5), fire2 = feet.Offset(6, 0, -5);
        ushort ingotMold = Metals.Mold(MoldShape.Ingot), pickMold = Metals.Mold(MoldShape.Pickaxe), axeMold = Metals.Mold(MoldShape.Axe), hammerMold = Metals.Mold(MoldShape.Hammer);
        BlockPos[] molds = [.. Enumerable.Range(0, 5).Select(i => feet.Offset(-5 + i, 0, -4))];
        BlockPos planted = feet.Offset(1, 0, -7), bowl = feet.Offset(2, 0, -7);
        server.SetBlocks([.. stone, (shelfA, Shelves.Board), (shelfB, Shelves.Board), (shelfC, Shelves.Board), (table, Furniture.StoneTable), (table.Offset(1, 0, 0), Furniture.StoneTable), (fire, BlockIds.Campfire), (fire2, BlockIds.Campfire),
            .. molds.Select(m => (m, BlockIds.CastingMold)), (planted, Decor.FlowerPot), (bowl, Decor.FlowerBowl)]);
        await Until(() => s.Client.World.GetBlock(bowl) == Decor.FlowerBowl, 5, "Regal, Tisch, Feuer und Formen stehen");
        void Fill(BlockPos p, params ItemStack[] goods) { for (int i = 0; i < goods.Length; i++) server.PutInContainerForTest(p, i, goods[i]); }
        Fill(shelfA, [.. pots, .. raws]);
        Fill(shelfB, [.. more, .. heads]);
        Fill(shelfC, I(ingotMold), I(pickMold), I(BlockIds.Vessel), I(ItemIds.Brick), I(ItemIds.RoofTile), I(Metals.Ingot(Metal.Copper)), I(ItemIds.CopperPlate), I(ItemIds.FlintArrowhead));
        server.PutInContainerForTest(fire, ContainerRules.InputSlot, I(ItemIds.PotMeal0));
        server.PutInContainerForTest(fire2, ContainerRules.InputSlot, Casting.Molten(Metal.Copper, 100, 1200));
        Fill(molds[0], I(ingotMold));
        Fill(molds[1], I(ingotMold));
        Fill(molds[2], I(pickMold));
        Fill(molds[3], I(axeMold));
        Fill(molds[4], I(hammerMold));
        server.SetContainerSettingForTest(molds[1], (int)Metal.Copper + 1, Casting.CastUnits(MoldShape.Ingot));
        server.SetContainerSettingForTest(molds[2], (int)Metal.Copper + 1, Casting.CastUnits(MoldShape.Pickaxe));
        server.SetContainerSettingForTest(molds[3], (int)Metal.Bronze + 1, Casting.CastUnits(MoldShape.Axe) / 2);
        Fill(planted, I(BlockIds.Flower0));
        Fill(bowl, I(BlockIds.Flower0), I(BlockIds.Fern), I((ushort)(BlockIds.Flower0 + 1)));
        await Lay(s, (table.Offset(0, 1, 0), 0, pots), (table.Offset(1, 1, 0), 0, more), (feet.Offset(-5, 0, -6), 0, raws), (feet.Offset(-4, 0, -6), 0, pots), (feet.Offset(-3, 0, -6), 0, more), (feet.Offset(-2, 0, -6), 0, heads),
            (feet.Offset(-1, 0, -6), 0, [I(ItemIds.Brick, 24)]), (feet.Offset(0, 0, -6), 0, [I(Metals.Ingot(Metal.Copper), 24)]));
        await Seconds(1);
        async Task Near(string name, double x, double y, double z, double back, double up = 1.2) =>
            await Closeup(s, () => (s.Renderer.ToLocal(Spot(feet, x, y + up, z + back)), s.Renderer.ToLocal(Spot(feet, x, y, z))), name, 48, 0.3);
        await Near("ort_1_regal", -3, 1.4, -8, 2.2, 0.3);
        await Near("ort_2_formen", -3, 0, -4, 3);
        await Near("ort_2_formen_nah", -4, 0, -4, 1.6, 1.1);
        await Near("ort_3_boden", -3.5, 0, -6, 2.4);
        await Near("ort_3_boden_rechts", -0.5, 0.1, -6, 2.2);
        await Near("ort_4_tisch", 2.5, 1, -5, 2);
        await Near("ort_5_feuer", 5.5, 0.4, -5, 2);
        await Near("ort_6_bepflanzt", 1.5, 0.3, -7, 1.7, 0.7);
        server.SetBlocks([.. stone.Select(b => (b.Item1, BlockIds.Air)), .. Enumerable.Range(-6, 14).SelectMany(x => Enumerable.Range(-8, 6).SelectMany(z => new[] { (feet.Offset(x, 0, z), BlockIds.Air), (feet.Offset(x, 1, z), BlockIds.Air) }))]);
        await Seconds(0.5);
        LookFrom(s, Spot(feet, 0, 0, 0), Spot(feet, 0, 0.6, -5));
        foreach (var (name, id) in new (string, ushort)[] { ("topf", ItemIds.CookingPot), ("schuessel", ItemIds.Bowl), ("gussform", pickMold), ("gefaess", BlockIds.Vessel), ("beilkopf", ItemRegistry.Head(FlintHead.Axe)),
            ("spitzhacke", Metals.Tool(Metal.Copper, MetalTool.Pickaxe)), ("schaufel", Metals.Tool(Metal.Iron, MetalTool.Shovel)), ("hacke", Metals.Tool(Metal.Iron, MetalTool.Hoe)), ("sense", Metals.Scythe(Metal.Bronze)) })
        {
            await HandTo(s, 0, I(id));
            await Seconds(0.5);
            Shot("ort_7_hand_" + name);
        }
    }

    /// <summary>Die Vorlagenauswahl offen, und die Bilder im Gepäck.</summary>
    private async Task TemplatesChosen(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        BlockPos ground = feet.Offset(0, -1, -2), work = feet.Offset(0, 0, -2);
        LookFrom(s, Spot(feet, 0, 0, 0), Spot(feet, 0, 0, -2));
        foreach (var (name, id) in new (string, ushort)[] { ("ton", ItemIds.ClayBall), ("feuerton", ItemIds.FireClay), ("stein", ItemIds.Flint) })
        {
            await HandTo(s, 0, new ItemStack(id, 40));
            s.Client.UseBlock(ground);
            await Until(() => s.WorkScreen.IsOpen, 4, "Vorlagen offen");
            await Seconds(0.8);
            Shot("wahl_" + name);
            await Tap(Godot.Key.Escape);
            await Until(() => !s.WorkScreen.IsOpen, 3, "Vorlagen zu");
            server.SetBlocks([(work, BlockIds.Air)]);
            await Until(() => s.Client.World.GetBlock(work) == BlockIds.Air, 3, "Platz wieder frei");
        }
        server.SetBlocks([(work, BlockIds.AnvilSouth)]);
        await Until(() => s.Client.World.GetBlock(work) == BlockIds.AnvilSouth, 3, "Amboss steht");
        server.SetOffHandForTest("Probe", new ItemStack(ItemIds.SteelTongs, 1)); // Heißes trägt man nur mit der Zange
        await HandTo(s, 0, Heat.With(new ItemStack(Metals.Ingot(Metal.Copper), 1), 900));
        s.Client.UseBlock(work);
        await Until(() => s.AnvilPicker.IsOpen, 4, "Vorlagenwahl am Amboss offen");
        await Seconds(0.8);
        Shot("wahl_amboss");
        await Tap(Godot.Key.Escape);
        await Seconds(0.3);
        server.SetBlocks([(work, BlockIds.Air)]);
        server.ClearInventoryForTest("Probe");
        ushort[] goods = [.. Workpieces.All.Where(r => r.Kind is WorkKind.Clay or WorkKind.FireClay).SelectMany(r => new[] { r.Output.Id, FireRules.Fired(r.Output.Id) }).Concat(Workpieces.For(WorkKind.Knapping).Select(r => r.Output.Id)).Where(id => id != 0).Distinct()];
        int[] free = [.. Enumerable.Range(0, s.Client.Inventory.Snapshot().Length).Where(i => !s.Client.Inventory.IsBagSlot(i))]; // ein Topf ist keine Tasche
        for (int page = 0; page * free.Length < goods.Length; page++)
        {
            var shown = goods.Skip(page * free.Length).Take(free.Length).ToArray();
            server.PlaceForTest("Probe", [.. free.Select((slot, i) => (slot, i < shown.Length ? new ItemStack(shown[i], 1) : ItemStack.Empty))]);
            await Until(() => free.Take(shown.Length).Select(slot => s.Client.Inventory[slot].Id).SequenceEqual(shown), 4, $"Gepäck, Seite {page + 1}");
            s.SetInventoryOpen(true);
            await Seconds(1.2);
            Shot($"bilder_{page + 1}");
            s.SetInventoryOpen(false);
        }
    }

    /// <summary>
    /// Was Töpferware kostet, seit sie aus der Vorlage gebaut ist: ein volles Regal, sechzehn Gefäße am Boden und sechzehn Vorratsgefäße, je mit und ohne an
    /// derselben Stelle und mit derselben Kamera, abwechselnd, damit ein langsamer Rechner beides gleich trifft.
    /// </summary>
    private async Task TemplatesCost(GameSession s)
    {
        var feet = await CleanGround(s);
        var server = s.Server!;
        s.Hud.Visible = false;
        static ItemStack I(ushort id) => new(id, 1);
        BlockPos shelf = feet.Offset(0, 1, -4);
        BlockPos[] spots = [.. Enumerable.Range(0, 4).Select(i => feet.Offset(i % 2, 0, -4 - i / 2))], big = [.. Enumerable.Range(0, 16).Select(i => feet.Offset(-2 + i % 4, 0, -4 - i / 4))];
        ItemStack[] ware = [I(ItemIds.CookingPot), I(ItemIds.Crock), I(ItemIds.Bowl), I(ItemIds.Crucible), I(ItemIds.RawCookingPot), I(ItemIds.Cup), I(ItemIds.RawFlowerPot), I(ItemIds.OilLampEmpty)];
        server.SetBlocks((shelf.Offset(0, 0, -1), BlockIds.Granite), (shelf, Shelves.Board));
        await Seconds(1);
        await TemplateCost(s, "ein volles Regal", "kosten_regal", (new Vec3d(shelf.X + 0.5, feet.Y, shelf.Z + 2.2), shelf.Center),
            () => server.HoldForTest(() => { for (int i = 0; i < 8; i++) server.PutInContainerForTest(shelf, i, ItemStack.Empty); }),
            () => server.HoldForTest(() => { for (int i = 0; i < 8; i++) server.PutInContainerForTest(shelf, i, ware[i]); }),
            full => s.DisplayView.PartsAt(shelf) > 0 == full);
        server.SetBlocks((shelf.Offset(0, 0, -1), BlockIds.Air), (shelf, BlockIds.Air));
        await TemplateCost(s, "sechzehn Gefäße am Boden", "kosten_boden", (Spot(feet, 0.5, 0, -1.6), Spot(feet, 0.5, 0, -4.5)),
            () => server.SetBlocks([.. spots.Select(p => (p, BlockIds.Air))]),
            () =>
            {
                server.SetBlocks([.. spots.Select(p => (p, BlockIds.GroundStorage))]);
                server.HoldForTest(() => { for (int i = 0; i < 16; i++) server.PutInContainerForTest(spots[i / 4], i % 4, ware[(i + i / 4) % 8]); });
            },
            full => spots.All(p => s.DisplayView.PartsAt(p) > 0 == full));
        await TemplateCost(s, "sechzehn Vorratsgefäße", "kosten_vorrat", (Spot(feet, -0.5, 0, -0.4), Spot(feet, -0.5, 0.4, -5.5)),
            () => server.SetBlocks([.. big.Select(p => (p, BlockIds.Air))]), () => server.SetBlocks([.. big.Select(p => (p, BlockIds.Vessel))]),
            full => big.All(p => s.Client.World.GetBlock(p) == (full ? BlockIds.Vessel : BlockIds.Air)));
        s.Hud.Visible = true;
    }

    private async Task TemplateCost(GameSession s, string what, string shot, (Vec3d Eye, Vec3d Target) view, Action clear, Action fill, Func<bool, bool> done)
    {
        LookFrom(s, view.Eye, view.Target);
        await Seconds(1);
        var viewport = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(viewport, true);
        var sync = DisplayServer.WindowGetVsyncMode();
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        List<Load> bare = [], full = [];
        for (int round = 0; round < 7; round++)
        {
            clear();
            await Until(() => done(false), 8, what + " weg");
            await Seconds(1);
            bare.Add(await Weigh(s, [], 3));
            if (round == 0) Shot(shot + "_ohne");
            fill();
            await Until(() => done(true), 8, what + " da");
            await Seconds(1);
            full.Add(await Weigh(s, [], 3));
            if (round == 0) Shot(shot + "_mit");
        }
        clear();
        DisplayServer.WindowSetVsyncMode(sync);
        RenderingServer.ViewportSetMeasureRenderTime(viewport, false);
        static double Middle(IEnumerable<double> all) => all.Order().ToList() is var sorted ? sorted[sorted.Count / 2] : 0;
        // je Wechsel der Unterschied, hin und zurück, davon die Mitte: läuft der Rechner währenddessen langsamer oder schneller, hebt sich das auf
        List<double> Steps(Func<Load, double> of) => [.. Enumerable.Range(0, 2 * full.Count - 1).Select(i => of(full[i / 2]) - of(bare[(i + 1) / 2]))];
        double Cost(Func<Load, double> of) => Middle(Steps(of));
        for (int i = 0; i < full.Count; i++)
            Note($"{what}, Durchgang {i + 1}: ohne {bare[i].Mean:0.00} ms, mit {full[i].Mean:0.00} ms; GPU ohne {bare[i].Gpu:0.00} ms, mit {full[i].Gpu:0.00} ms");
        Note($"{what}, Unterschied je Wechsel: {string.Join(", ", Steps(l => l.Mean).Select(d => $"{d:0.00}"))} ms; GPU: {string.Join(", ", Steps(l => l.Gpu).Select(d => $"{d:0.00}"))} ms");
        double before = Middle(bare.Select(l => (double)l.Mean));
        Note($"Kosten {what}: {Cost(l => l.Mean):0.00} ms je Bild ({100 * Cost(l => l.Mean) / before:0.0} % von {before:0.00} ms), "
            + $"Zeichnen CPU {Cost(l => l.Cpu):0.00} ms, GPU {Cost(l => l.Gpu):0.00} ms, {Cost(l => l.Calls):0} von {Middle(full.Select(l => (double)l.Calls)):0} Zeichenaufrufen");
    }
}
