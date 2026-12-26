using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Pilze: alle Arten nebeneinander und aus der Nähe, in der Hand, im Fach und im Topf; mit der Maus gepflückt, nach der Ruhezeit wieder da, mit dem Boden verloren und
/// beim Fällen heruntergefallen; wo die Welt sie selbst hinsetzt (Wald, Stamm, Wiese); und was sie je Bild kosten.
/// </summary>
public partial class Probe
{
    private async Task MushroomsLook(GameSession s)
    {
        var server = s.Server!;
        string only = OS.GetEnvironment("PILZE_TEIL"); // beim Bauen nur ein Teil, leer: alles
        bool Part(string name) => only.Length == 0 || only.Contains(name);
        server.KeepBagsForTest = false;
        if (only == "sechs") { await MushroomSix(s); return; }
        if (only == "dicht") { await MushroomForest(s); return; }
        var feet = await CleanGround(s);
        if (Part("reihe")) await MushroomRows(s, feet);
        if (Part("hand")) await MushroomThings(s, feet);
        if (Part("stueck")) await MushroomPieces(s, feet);
        if (Part("myzel")) await MushroomRegrow(s, feet);
        if (Part("kosten")) await MushroomCost(s, feet);
        if (Part("lexikon")) await MushroomPages(s);
        if (Part("dicht")) await MushroomForest(s);
        if (Part("welt")) await MushroomWilds(s); // zuletzt: weit weg vom Anfang
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        WearPacks(s);
    }

    /// <summary>Sechs sehr verschiedene Arten auf echtem Waldboden, der Schwefelporling an einem Stamm: jede von nah, alle zusammen aus fünf Blöcken.</summary>
    private async Task MushroomSix(GameSession s)
    {
        var server = s.Server!;
        var gen = server.Generator;
        var home = s.Player.WorldPosition.ToBlockPos();
        // Ein ebenes Stück im Wald, auf dem kein Stamm steht: x −7 bis 7, z −1 bis 7
        BlockPos? place = null;
        for (int ring = 0; ring < 120 && place is null; ring++)
        for (int i = -ring; i <= ring && place is null; i++)
        foreach (var (dx, dz) in new[] { (i, -ring), (i, ring), (-ring, i), (ring, i) })
        {
            int x = home.X + dx * 24, z = home.Z + dz * 24, h = gen.SurfaceHeight(x, z);
            if (gen.Forest01(x, z) < 0.6 || gen.GroundAt(x, z).Flooded) continue;
            var strip = Enumerable.Range(-7, 15).SelectMany(a => Enumerable.Range(-1, 9).Select(b => (X: x + a, Z: z + b))).ToArray();
            if (strip.Any(p => gen.SurfaceHeight(p.X, p.Z) != h)) continue;
            var chunks = strip.SelectMany(p => new[] { new BlockPos(p.X, h, p.Z).Chunk, new BlockPos(p.X, h + 3, p.Z).Chunk }).Distinct().ToDictionary(c => c, gen.Generate);
            ushort Block(int a, int y, int b) => chunks[new BlockPos(a, y, b).Chunk].Get(a & 31, y & 31, b & 31);
            if (strip.Any(p => !Soil.IsGrass(Block(p.X, h, p.Z)) || Enumerable.Range(1, 3).Any(y => BlockRegistry.Get(Block(p.X, h + y, p.Z)).Solid))) continue;
            place = new BlockPos(x, h + 1, z);
            break;
        }
        if (place is not { } feet) { Fail("kein ebenes Stück Wald gefunden"); return; }
        s.Client.SendChat(FormattableString.Invariant($"/tp {feet.X + 0.5:0.0} {feet.Y + 0.2:0.0} {feet.Z + 5.5:0.0}"));
        await Until(() => (s.Player.WorldPosition - feet.Center).Length < 12, 10, "im Wald");
        await Until(() => new[] { -40, 0, 40 }.All(dx => new[] { -40, 0, 40 }.All(dz => s.Client.World.IsLoaded(feet.X + dx, feet.Y, feet.Z + dz))), 60, "Wald geladen");
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
        s.Client.SendChat("/zeit 11");
        s.Client.SendChat("/wetter klar");
        string[] keys = ["fly_agaric", "bolete", "chanterelle", "morel", "puffball", "sulphur_shelf"];
        var kinds = keys.Select(k => Mushrooms.All.Single(m => m.Key == k)).ToArray();
        int side = Enumerable.Range(0, 4).First(f => Facings.Dir(f) == (0, -1));
        BlockPos At(int i) => feet.Offset(i * 2 - 5, 0, 0);
        var b = new List<(BlockPos, ushort)>();
        for (int x = -6; x <= 6; x++)
        for (int z = 0; z <= 6; z++) b.Add((feet.Offset(x, 0, z), BlockIds.Air)); // Farn und Steine sollen nichts verdecken
        for (int y = 0; y < 5; y++) b.Add((At(5).Offset(0, y, -1), BlockIds.Log));
        for (int i = 0; i < 6; i++) b.Add(kinds[i].OnTrunk ? (At(i).Offset(0, 1, 0), (ushort)(kinds[i].Id + side)) : (At(i), kinds[i].Id));
        server.SetBlocks([.. b]);
        await Until(() => s.Client.World.GetBlock(At(0)) == kinds[0].Id, 5, "die Pilze stehen");
        LookFrom(s, Spot(feet, 0, 0, 5.5), Spot(feet, 0, 0.6, 0));
        await Seconds(5);
        Shot("sechs_1_fuenf_bloecke");
        for (int i = 0; i < 6; i++)
        {
            double x = i * 2 - 5, y = kinds[i].OnTrunk ? 1.45 : 0.28;
            await Closeup(s, () => (s.Renderer.ToLocal(Spot(feet, x + 0.35, y + 0.85, 1.45)), s.Renderer.ToLocal(Spot(feet, x, y, 0))), $"sechs_2_{keys[i]}_oben", 42, 0.5);
            await Closeup(s, () => (s.Renderer.ToLocal(Spot(feet, x + 0.35, y + 0.18, 1.7)), s.Renderer.ToLocal(Spot(feet, x, y, 0))), $"sechs_3_{keys[i]}_seite", 42, 0.5);
        }
        Note($"sechs Arten auf Waldboden bei {feet.X} {feet.Y} {feet.Z}: {string.Join(", ", kinds.Select(k => k.Name))}");
    }

    /// <summary>Alle Arten in Reihen zu neun, die vom Stamm an Stämmen; je Reihe ein Bild aus fünf Blöcken, je drei Arten eins aus der Nähe.</summary>
    private async Task MushroomRows(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        const int per = 9;
        const int north = 1; // der Stamm steht hinter dem Pilz
        int side = Enumerable.Range(0, 4).First(f => Facings.Dir(f) == (0, -1));
        var kinds = Mushrooms.All.OrderBy(m => m.OnTrunk).ToArray();
        for (int from = 0; from < kinds.Length; from += per)
        {
            var row = kinds.Skip(from).Take(per).ToArray();
            BlockPos At(int i) => feet.Offset(i * 2 - 8, 0, 4);
            var b = new List<(BlockPos, ushort)>();
            for (int i = 0; i < row.Length; i++)
            {
                if (row[i].OnTrunk)
                {
                    for (int y = 0; y < 4; y++) b.Add((At(i).Offset(0, y, -north), row[i].Wood == ShroomWood.Needle ? BlockIds.PineLog : BlockIds.Log));
                    b.Add((At(i).Offset(0, 1, 0), (ushort)(row[i].Id + side)));
                }
                else b.Add((At(i), row[i].Id));
            }
            server.SetBlocks([.. b]);
            await Until(() => b.All(p => s.Client.World.GetBlock(p.Item1) == p.Item2), 5, "Pilze stehen");
            LookFrom(s, Spot(feet, 0, 0, 7.9), Spot(feet, 0, 0.6, 4));
            await Seconds(0.8);
            string name = $"pilze_01_reihe_{from / per + 1}";
            foreach (double x in new[] { -4.5, 4.5 })
                await Closeup(s, () => (s.Renderer.ToLocal(Spot(feet, x, 1.9, 8.8)), s.Renderer.ToLocal(Spot(feet, x, 0.5, 4))), $"{name}_{(x < 0 ? "a" : "b")}", 50, 0.4);
            for (int i = 0; i < row.Length; i += 3)
            {
                double x = i * 2 - 8 + 2, y = row[i].OnTrunk ? 1.4 : 0.25;
                await Closeup(s, () => (s.Renderer.ToLocal(Spot(feet, x, y + 0.9, 6.9)), s.Renderer.ToLocal(Spot(feet, x, y, 4))), $"{name}_nah_{i / 3 + 1}", 55, 0.4);
            }
            Note($"{name}: {string.Join(", ", row.Select(k => k.Name))}");
            if (from == 0)
            {
                // Blickziel: am Boden steht nur die Art
                LookFrom(s, Spot(feet, -6, 0, 6), Spot(feet, -6, 0.15, 4));
                await Seconds(0.4);
                Note("Blickziel am Boden: " + s.Hud.LookAtText);
                if (s.Hud.LookAtText.Contains("giftig")) Fail("am Boden darf nicht stehen, dass der Pilz giftig ist");
            }
            server.SetBlocks([.. b.AsEnumerable().Reverse().Select(p => (p.Item1, BlockIds.Air))]);
            await Until(() => b.All(p => s.Client.World.GetBlock(p.Item1) == BlockIds.Air), 5, "wieder leer");
        }
    }

    /// <summary>Alle im Fach, einige in der Hand, am Boden abgelegt, im Kübel und ein Eintopf mit neuen Arten.</summary>
    private async Task MushroomThings(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        server.ClearInventoryForTest("Probe");
        for (int i = 0; i < 9; i++) server.SetSlotForTest("Probe", i, new ItemStack(Mushrooms.All[i * 5].Id, 3));
        s.SetInventoryOpen(true);
        await Seconds(0.6);
        Shot("pilze_10_inventar");
        s.SetInventoryOpen(false);
        LookFrom(s, Spot(feet, 0, 0, 0), Spot(feet, 0, 1.2, 6));
        foreach (string key in new[] { "chanterelle", "morel", "puffball", "sulphur_shelf", "death_cap", "liberty_cap" })
        {
            var kind = Mushrooms.All.Single(m => m.Key == key);
            await Holding(s, new ItemStack(kind.Id, 1));
            await Seconds(0.6);
            Shot($"pilze_11_hand_{key}");
            Note($"in der Hand: {ItemRegistry.Describe(s.Client.Inventory[0])}");
        }
        BlockPos Pot(int i) => feet.Offset(i - 4, 0, 4);
        var potted = Mushrooms.All.Where(m => !m.OnTrunk).Where((_, i) => i % 4 == 2).ToArray(); // Baumpilze passen nicht hinein
        server.SetBlocks([.. potted.Select((_, i) => (Pot(i), Decor.FlowerBowl))]);
        await Until(() => s.Client.World.GetBlock(Pot(potted.Length - 1)) == Decor.FlowerBowl, 4, "Kübel stehen");
        for (int i = 0; i < potted.Length; i++) server.PutInContainerForTest(Pot(i), 0, new ItemStack(potted[i].Id, 1));
        await Seconds(1);
        await Closeup(s, () => (s.Renderer.ToLocal(Spot(feet, 0, 1.8, 8)), s.Renderer.ToLocal(Spot(feet, 0, 0.4, 4))), "pilze_12_kuebel", 60, 0.6);
        server.SetBlocks([.. potted.Select((_, i) => (Pot(i), BlockIds.Air))]);

        ushort Id(string key) => Mushrooms.All.Single(m => m.Key == key).Id;
        var stew = new ItemStack(Cooking.BowlMeal(MealKind.VegetableStew), 1, 0, Cooking.Mix([Id("chanterelle"), Id("morel"), Id("shiitake"), ItemIds.Carrot]));
        await Holding(s, stew);
        await Seconds(0.5);
        Shot("pilze_13_eintopf");
        Note($"Eintopf: {ItemRegistry.Describe(stew)}");
        s.Client.SendChat("/heilen");
        await Seconds(0.5);
        float life = s.Client.Stats?.Health ?? 0;
        var bad = Mushrooms.All.First(m => server.ShroomsForTest.Effect(m)!.Value.Harm == 8); // in jeder Welt eine andere Art
        await EatOne(s, new ItemStack(bad.Id, 1), 0);
        await Seconds(12);
        Note($"{bad.Key}: Leben {life:0.0} → {s.Client.Stats?.Health:0.0}");
        if (life - (s.Client.Stats?.Health ?? 0) is < 6 or > 9.5f) Fail($"{bad.Key} wirkt nicht wie beschrieben");
        s.Client.SendChat("/heilen");
    }

    /// <summary>Was als ein Stück in der Hand liegt, die Fächer vom Stamm und die Büschel: in der Schnellleiste, in der Hand und am Boden.</summary>
    private async Task MushroomPieces(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        string[] keys = ["oyster", "pink_oyster", "dryads_saddle", "sulphur_shelf", "reishi", "deer_ear", "jack_o_lantern", "honey_fungus", "laughing_gym"];
        var kinds = keys.Select(k => Mushrooms.All.Single(m => m.Key == k)).ToArray();
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/zeit 11");
        LookFrom(s, Spot(feet, 0, 0, 0), Spot(feet, 0, 1.2, 6));
        for (int i = 0; i < kinds.Length; i++) await Holding(s, new ItemStack(kinds[i].Id, 3), i, 0.1);
        await Seconds(1);
        for (int i = 0; i < kinds.Length; i++)
        {
            s.Client.SelectSlot(i);
            await Seconds(0.7);
            Shot($"pilze_60_hand_{keys[i]}"); // unten darin die Schnellleiste mit allen
        }
        for (int i = 0; i < kinds.Length; i++) server.DropItemForTest(Spot(feet, i % 5 * 0.7 - 1.4 + i / 5 * 0.35, 0.3, 4 - i / 5 * 0.8), new ItemStack(kinds[i].Id, 1));
        await Until(() => s.Client.Entities.Values.Count(e => e.Kind == EntityKind.Item && kinds.Any(k => k.Id == e.ItemId)) == kinds.Length, 5, "Pilze liegen am Boden");
        await Seconds(1.5);
        await Closeup(s, () => (s.Renderer.ToLocal(Spot(feet, 0, 1.4, 5.6)), s.Renderer.ToLocal(Spot(feet, 0, 0.15, 3.6))), "pilze_61_boden", 55, 0.5);
        server.ClearInventoryForTest("Probe");
    }

    /// <summary>Eine Stelle im Boden und eine am Stamm: tragen, pflücken, ruhen, wieder tragen, dann umgraben und fällen.</summary>
    private async Task MushroomRegrow(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        var kind = Mushrooms.All.Single(m => m.Key == "chanterelle");
        var shelf = Mushrooms.All.Single(m => m.Key == "sulphur_shelf");
        BlockPos soil = feet.Offset(0, -1, 4), wood = feet.Offset(5, 1, 3);
        var trunk = Enumerable.Range(0, 5).Select(y => (feet.Offset(5, y, 3), BlockIds.Log)).ToList();
        server.SetBlocks([.. trunk]);
        await Until(() => s.Client.World.GetBlock(wood) == BlockIds.Log, 5, "der Stamm steht");
        server.PlantMyceliumForTest(kind.Id, soil, MyceliumHost.Ground);
        server.PlantMyceliumForTest(shelf.Id, wood, MyceliumHost.Trunk);
        ShroomFruit[] Fruits(BlockPos at) => server.MyceliaForTest(at, 0).FirstOrDefault(m => m.Pos == at).Fruits ?? [];
        async Task Days(double days)
        {
            server.PassDaysForTest(days);
            s.Client.SendChat("/zeit 10");
            s.Client.SendChat("/wetter klar");
            await Seconds(0.3);
            server.TendMyceliaForTest();
            await Seconds(1);
        }
        void View() => LookFrom(s, Spot(feet, 2, 0, 9), Spot(feet, 2, 0.4, 3.5));
        View();
        await Seconds(0.5);
        Shot("pilze_20_leer");
        for (int i = 0; i < 12 && (Fruits(soil).Length == 0 || Fruits(wood).Length == 0); i++) await Days(5);
        var first = Fruits(soil);
        Note($"trägt: {first.Length} {kind.Name}, {Fruits(wood).Length} {shelf.Name}");
        if (first.Length == 0 || Fruits(wood).Length == 0) { Fail("das Myzel trägt nicht"); return; }
        View();
        await Seconds(0.8);
        Shot("pilze_21_traegt");

        // Mit der Maus pflücken, einen nach dem anderen
        server.ClearInventoryForTest("Probe");
        s.Client.SelectSlot(0);
        foreach (var f in first)
        {
            var at = f.Pos.Center;
            LookFrom(s, new Vec3d(at.X, f.Pos.Y, at.Z + 1.7), new Vec3d(at.X, f.Pos.Y + 0.15, at.Z));
            await Seconds(0.3);
            await HoldLeft(() => s.Client.World.GetBlock(f.Pos) == BlockIds.Air, 5, "gepflückt");
            LookFrom(s, new Vec3d(at.X, f.Pos.Y, at.Z), new Vec3d(at.X, f.Pos.Y + 1, at.Z - 3));
            await Seconds(0.4);
        }
        await Until(() => CarriedCount(s, kind.Id) == first.Length, 6, "alle aufgesammelt");
        View();
        await Seconds(0.6);
        Shot("pilze_22_gepflueckt");
        double rested = 0;
        for (; rested < 80 && Fruits(soil).Length == 0; rested += 2) await Days(2);
        Note($"nach {rested:0} Tagen wieder {Fruits(soil).Length} {kind.Name}");
        if (Fruits(soil).Length == 0) Fail("nach der Ruhe kommt nichts wieder");
        View();
        await Seconds(0.8);
        Shot("pilze_23_wieder_da");

        // Der Boden mit dem Myzel weg: für immer
        server.SetBlocks([.. Fruits(soil).Select(f => (f.Pos, BlockIds.Air))]);
        server.SetBlocks((soil, BlockIds.Air));
        await Seconds(0.3);
        server.SetBlocks((soil, Soil.Grass(2)));
        if (server.MyceliaForTest(soil, 0).Exists(m => m.Pos == soil)) Fail("das Myzel lebt nach dem Umgraben weiter");

        // Den Stamm fällen: Die Baumpilze fallen herunter
        for (int i = 0; i < 12 && Fruits(wood).Length == 0; i++) await Days(5);
        int shelves = Fruits(wood).Length;
        server.ClearInventoryForTest("Probe");
        await Holding(s, new ItemStack(ItemIds.FlintAxe, 1));
        LookFrom(s, Spot(feet, 5, 0, 5.2), Spot(feet, 5, 0.5, 3));
        await Seconds(0.4);
        await HoldLeft(() => s.Client.World.GetBlock(feet.Offset(5, 0, 3)) == BlockIds.Air, 30, "gefällt");
        await Seconds(2);
        Shot("pilze_24_gefaellt");
        await Until(() =>
        {
            // hingehen, wo sie wirklich liegen
            if (s.Client.Entities.Values.FirstOrDefault(e => e.Kind == EntityKind.Item && e.ItemId == shelf.Id) is { } lies)
                LookFrom(s, new Vec3d(lies.Position.X, feet.Y, lies.Position.Z + 0.7), lies.Position);
            return CarriedCount(s, shelf.Id) >= shelves;
        }, 10, $"{shelves} Baumpilze aufgesammelt");
        server.SetBlocks([.. trunk.Select(t => (t.Item1, BlockIds.Air))]);
    }

    /// <summary>Dieselbe Wiese leer, voller Blumen und voller Pilze (Arten mit den meisten Quadern und bunt gemischt), abwechselnd gemessen.</summary>
    private async Task MushroomCost(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        var many = new List<BlockPos>();
        for (int x = -14; x <= 14; x++)
        for (int z = 2; z <= 8; z++) many.Add(feet.Offset(x, 0, z));
        LookFrom(s, Spot(feet, 0, 0, -1), Spot(feet, 0, 0.4, 5));
        await Seconds(1);
        var ground = Mushrooms.All.Where(m => !m.OnTrunk).ToArray();
        var kinds = new (string Name, Func<int, ushort> Block)[]
        {
            ("leer", _ => BlockIds.Air), ("Blumen", _ => BlockIds.Flower0), ("alle Arten gemischt", i => ground[i % ground.Length].Id),
            ("nur Fliegenpilze", _ => (ushort)(BlockIds.Mushroom0 + 1)),
        };
        await MushroomTurns(s, $"Wiese, {many.Count} Blöcke", [.. kinds.Select(k => (k.Name, (Func<Task>)(async () =>
        {
            server.SetBlocks([.. many.Select((p, i) => (p, k.Block(i)))]);
            await Until(() => s.Client.World.GetBlock(many[^1]) == k.Block(many.Count - 1), 5, "die Wiese: " + k.Name);
        })))], shot: (2, "pilze_30_viele"));
        server.SetBlocks([.. many.Select(p => (p, BlockIds.Air))]);
        await Seconds(0.5);
    }

    /// <summary>Misst mehrere Zustände derselben Szene abwechselnd, dreimal reihum: Ein langsamer Rechner trifft dann alle gleich.</summary>
    private async Task MushroomTurns(GameSession s, string what, (string Name, Func<Task> Show)[] scenes, (int Scene, string Name) shot = default)
    {
        var viewport = GetViewport().GetViewportRid();
        var sync = DisplayServer.WindowGetVsyncMode();
        int limit = Engine.MaxFps;
        RenderingServer.ViewportSetMeasureRenderTime(viewport, true);
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); // sonst misst man nur den Bildschirm
        Engine.MaxFps = 0;
        var loads = scenes.Select(_ => new List<Load>()).ToArray();
        var drawn = new (double Seen, double Shade, int N)[scenes.Length];
        try
        {
            for (int round = 0; round < 3; round++)
                for (int k = 0; k < scenes.Length; k++)
                {
                    await scenes[k].Show();
                    await Seconds(1);
                    if (round == 0 && shot.Name is not null && k == shot.Scene) Shot(shot.Name);
                    loads[k].Add(await Weigh(s, [], 3));
                    for (int i = 0; i < 60; i++) // Schatten in der Ferne werden nicht in jedem Bild neu gezeichnet
                    {
                        await Frame();
                        drawn[k].Seen += RenderingServer.ViewportGetRenderInfo(viewport, RenderingServer.ViewportRenderInfoType.Visible, RenderingServer.ViewportRenderInfo.PrimitivesInFrame);
                        drawn[k].Shade += RenderingServer.ViewportGetRenderInfo(viewport, RenderingServer.ViewportRenderInfoType.Shadow, RenderingServer.ViewportRenderInfo.PrimitivesInFrame);
                        drawn[k].N++;
                    }
                }
        }
        finally
        {
            Engine.MaxFps = limit;
            DisplayServer.WindowSetVsyncMode(sync);
            RenderingServer.ViewportSetMeasureRenderTime(viewport, false);
        }
        static double Middle(List<Load> all, Func<Load, double> of) => all.Select(of).Order().ElementAt(all.Count / 2);
        for (int k = 0; k < scenes.Length; k++)
            Note($"{what} {scenes[k].Name}: {Middle(loads[k], l => l.Mean):0.00} ms je Bild (Runden {string.Join(" / ", loads[k].Select(l => l.Mean.ToString("0.00")))}), "
                + $"langsamstes Prozent {Middle(loads[k], l => l.Slow):0.00} ms, CPU {Middle(loads[k], l => l.Cpu):0.00} ms, GPU {Middle(loads[k], l => l.Gpu):0.00} ms, {Middle(loads[k], l => l.Calls):0} Aufrufe, "
                + $"{drawn[k].Seen / drawn[k].N / 1000:0} Tsd. Dreiecke, {drawn[k].Shade / drawn[k].N / 1000:0} Tsd. im Schatten");
    }

    private async Task MushroomPages(GameSession s)
    {
        s.OpenLexicon("guide:pilze");
        await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:pilze", 3, "Lexikon: Pilze");
        await Seconds(0.5);
        for (int i = 1; i <= 8; i++)
        {
            Shot($"pilze_40_lexikon_{i}");
            if (!s.LexiconScreen.ScrollForProbe(620)) break;
            await Seconds(0.3);
        }
        foreach (string key in new[] { "chanterelle", "sulphur_shelf", "death_cap" })
        {
            ushort id = Mushrooms.All.Single(m => m.Key == key).Id;
            s.OpenLexicon($"item:{id}");
            await Seconds(0.6);
            if (s.LexiconScreen.PageId != $"item:{id}") Fail($"{ItemRegistry.Get(id).Name} hat keine eigene Seite, sondern {s.LexiconScreen.PageId}");
            Shot($"pilze_41_lexikon_{key}");
        }
        await Tap(Key.H);
        await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon zu");
    }

    /// <summary>
    /// Der dichte Wald, wie man ihn beim Gehen sieht: von den nächsten Stücken dichten Walds je eines mit mittelvielen Pilzen im Laub- und im Nadelwald und eines von den reichsten, aus
    /// Augenhöhe in vier Richtungen. Es sind unberührte Stellen, mittags.
    /// </summary>
    private async Task MushroomForest(GameSession s)
    {
        var gen = s.Server!.Generator;
        var home = s.Player.WorldPosition.ToBlockPos();
        var woods = new List<(int Cx, int Cz, int Fruits, bool Needles)>();
        bool Enough() => woods.Count(w => w.Needles) >= 24 && woods.Count(w => !w.Needles) >= 24;
        for (int ring = 0; ring < 110 && !Enough(); ring++)
        for (int i = -ring; i <= ring && !Enough(); i++)
        foreach (var (dx, dz) in new[] { (i, -ring), (i, ring), (-ring, i), (ring, i) })
        {
            int cx = (home.X >> 5) + dx * 3, cz = (home.Z >> 5) + dz * 3;
            // rundum dicht, nicht nur an einer Stelle
            if (new[] { -16, 16, 48 }.Any(a => new[] { -16, 16, 48 }.Any(b => gen.Forest01(cx * 32 + a, cz * 32 + b) < 0.75 || gen.GroundAt(cx * 32 + a, cz * 32 + b).Flooded))) continue;
            // nicht am Berghang: Dort sieht man nur Laub vor sich
            var land = new[] { -8, 16, 40 }.SelectMany(a => new[] { -8, 16, 40 }.Select(b => gen.SurfaceHeight(cx * 32 + a, cz * 32 + b))).ToArray();
            if (land.Max() - land.Min() > 9) continue;
            // fast nur Laub- oder fast nur Nadelbäume
            var trees = gen.TreesIn(cx * 32 - 8, cz * 32 - 8, cx * 32 + 40, cz * 32 + 40).Select(t => Larder.IsConifer(t.Plan.Kind)).ToArray();
            double needles = trees.Length == 0 ? 0.5 : trees.Count(t => t) / (double)trees.Length;
            if (needles is > 0.15 and < 0.85 || woods.Count(w => w.Needles == needles > 0.5) >= 40) continue;
            int fruits = Enumerable.Range(-1, 3).SelectMany(a => Enumerable.Range(-1, 3).SelectMany(b => gen.MyceliaIn(cx + a, cz + b)))
                .Sum(m => m.Fruits.Count(f => Math.Abs(f.Pos.X - cx * 32 - 16) <= 24 && Math.Abs(f.Pos.Z - cz * 32 - 16) <= 24));
            woods.Add((cx, cz, fruits, needles > 0.5));
        }
        woods = [.. woods.OrderBy(w => w.Fruits)];
        var (leaf, needle) = (woods.Where(w => !w.Needles).ToArray(), woods.Where(w => w.Needles).ToArray());
        foreach (var (some, what) in new[] { (leaf, "Laubwald"), (needle, "Nadelwald") })
            Note($"dichter {what}: {some.Length} Stücke von 48 × 48 Blöcken, Pilze je Stück {string.Join(" ", some.Select(w => w.Fruits))}");
        // ein mittleres unter denen, in denen überhaupt etwas wächst
        (leaf, needle) = ([.. leaf.Where(w => w.Fruits > 0)], [.. needle.Where(w => w.Fruits > 0)]);
        if (leaf.Length < 5 || needle.Length < 3) { Fail($"zu wenig dichter Wald mit Pilzen im weiten Umkreis ({leaf.Length} und {needle.Length} Stücke)"); return; }
        foreach (var (w, name) in new[] { (leaf[leaf.Length / 2], "laub"), (needle[needle.Length / 2], "nadel"), (woods[woods.Count * 9 / 10], "reich") })
        {
            int x = w.Cx * 32 + 16, z = w.Cz * 32 + 16, h = gen.SurfaceHeight(x, z);
            s.Client.SendChat(FormattableString.Invariant($"/tp {x + 0.5:0.0} {h + 1.2:0.0} {z + 0.5:0.0}"));
            await Until(() => (s.Player.WorldPosition - new Vec3d(x, h, z)).Length < 14, 10, $"versetzt: {name}");
            await Until(() => new[] { -48, 0, 48 }.All(dx => new[] { -48, 0, 48 }.All(dz => s.Client.World.IsLoaded(x + dx, h, z + dz))), 60, $"{name} geladen");
            s.Server!.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
            s.Client.SendChat("/zeit 12");
            s.Client.SendChat("/wetter klar");
            await Seconds(5);
            var here = new List<(BlockPos Pos, Mushroom Kind)>();
            for (int a = -24; a <= 24; a++)
            for (int b = -24; b <= 24; b++)
            for (int y = h - 14; y <= h + 18; y++)
                if (Mushrooms.Of(s.Client.World.GetBlock(new BlockPos(x + a, y, z + b))) is { } kind) here.Add((new(x + a, y, z + b), kind));
            Note($"{name} bei {x} {h} {z}: {here.Count} Pilze im Umkreis von 24 Blöcken: {string.Join(", ", here.CountBy(p => p.Kind.Name).OrderByDescending(n => n.Value).Select(n => $"{n.Value} {n.Key}"))}");
            // so stehen, wie man gehen würde: freier Platz auf dem Boden, vor dem die meisten Pilze offen liegen
            bool Free(Vec3d p) => !BlockRegistry.Get(s.Client.World.GetBlock(p.ToBlockPos())).Solid;
            bool Sees(Vec3d eye, Vec3d at) => Enumerable.Range(1, 23).All(j => Free(eye + (at - eye) * (j / 24.0)));
            for (int look = 0; look < 4; look++)
            {
                double turn = look * Math.PI / 2;
                var ahead = new Vec3d(Math.Sin(turn), 0, Math.Cos(turn));
                (Vec3d Eye, int Seen) best = (default, -1);
                for (int a = -12; a <= 12; a += 2)
                for (int b = -12; b <= 12; b += 2)
                {
                    int g = gen.SurfaceHeight(x + a, z + b);
                    var eye = new Vec3d(x + a + 0.5, g + 2.65, z + b + 0.5);
                    if (!Free(eye) || !Free(eye + new Vec3d(0, -1, 0)) || !Free(eye + ahead * 1.5) || !Free(eye + ahead * 3)) continue;
                    int seen = here.Count(p => p.Pos.Center - eye is var d && d.Length is > 2 and < 16 && (d.X * ahead.X + d.Z * ahead.Z) / d.Length > 0.75 && Sees(eye, p.Pos.Center));
                    if (seen > best.Seen) best = (eye, seen);
                }
                if (best.Seen < 0) continue;
                await Closeup(s, () => (s.Renderer.ToLocal(best.Eye), s.Renderer.ToLocal(best.Eye + ahead * 8 + new Vec3d(0, -1.7, 0))), $"pilze_60_dicht_{name}_{look + 1}", 70, 0.8);
                Note($"pilze_60_dicht_{name}_{look + 1}: {best.Seen} Pilze frei im Blick");
                if (look > 0 || name != "reich") continue;
                // was sie hier kosten: derselbe Blick mit und ohne die Pilze, die wirklich dort stehen
                LookFrom(s, best.Eye + new Vec3d(0, -1.62, 0), best.Eye + ahead * 8 + new Vec3d(0, -1.7, 0));
                var blocks = here.Select(p => (p.Pos, Id: s.Client.World.GetBlock(p.Pos))).ToArray();
                Func<Task> Show(bool there) => async () =>
                {
                    s.Server!.SetBlocks([.. blocks.Select(b => (b.Pos, there ? b.Id : BlockIds.Air))]);
                    await Until(() => s.Client.World.GetBlock(blocks[^1].Pos) == (there ? blocks[^1].Id : BlockIds.Air), 5, there ? "Pilze stehen" : "Pilze weg");
                };
                await MushroomTurns(s, $"dichter Wald, {blocks.Length} Pilze:", [("ohne sie", Show(false)), ("mit ihnen", Show(true))]);
            }
        }
    }

    /// <summary>Was die Welt selbst hinsetzt: die nächste reiche Gegend für Wald, Stamm und Wiese suchen, hingehen und ansehen.</summary>
    private async Task MushroomWilds(GameSession s)
    {
        var gen = s.Server!.Generator;
        var home = s.Player.WorldPosition.ToBlockPos();
        foreach (var (place, name) in new[] { (ShroomPlace.Woods, "wald"), (ShroomPlace.Trunk, "stamm"), (ShroomPlace.Meadow, "wiese") })
        {
            // Von innen nach außen in Schritten; genommen wird die erste Stelle mit mindestens drei Pilzen
            WildMyceliumSpot? found = null;
            for (int ring = 0; ring < 60 && found is null; ring++)
            for (int i = -ring; i <= ring && found is null; i++)
            foreach (var (dx, dz) in new[] { (i, -ring), (i, ring), (-ring, i), (ring, i) })
            {
                int cx = (home.X >> 5) + dx * 3, cz = (home.Z >> 5) + dz * 3;
                if (gen.MyceliaIn(cx, cz).FirstOrDefault(m => m.Kind.Place == place && m.Fruits.Count >= 3) is not { } m) continue;
                found = new(m.Kind, m.Fruits[0].Pos, m.Fruits.Count);
                break;
            }
            if (found is not { } spot)
            {
                Fail($"keine Stelle für {name} im weiten Umkreis");
                continue;
            }
            var (at, side) = (spot.Pos, 0);
            s.Client.SendChat(FormattableString.Invariant($"/tp {at.X + 0.5:0.0} {at.Y + 1.2:0.0} {at.Z + 2.5:0.0}"));
            await Until(() => (s.Player.WorldPosition - at.Center).Length < 12, 10, $"versetzt: {name}");
            await Until(() => new[] { -40, 0, 40 }.All(dx => new[] { -40, 0, 40 }.All(dz => s.Client.World.IsLoaded(at.X + dx, at.Y, at.Z + dz))), 60, $"{name} geladen");
            s.Client.SendChat("/zeit 11");
            s.Client.SendChat("/wetter klar");
            s.Client.SendChat("/heilen");
            await Seconds(4);
            // Was gerade wirklich dasteht: Die Stelle kann ruhen, dann nimmt das Bild den nächsten Pilz daneben, der ebenso wächst
            var near = (from y in Enumerable.Range(-6, 16) from z in Enumerable.Range(-12, 25) from x in Enumerable.Range(-12, 25) select at.Offset(x, y, z))
                .Where(p => Mushrooms.Of(s.Client.World.GetBlock(p))?.Place == place).OrderBy(p => (p.Center - at.Center).Length).ToList();
            if (near.Count == 0)
            {
                Fail($"{name}: Bei {at.X} {at.Y} {at.Z} steht gerade keiner");
                continue;
            }
            (at, side) = (near[0], Mushrooms.Side(s.Client.World.GetBlock(near[0])));
            Note($"{name}: {spot.Kind.Name} mit {spot.Count} Pilzen bei {at.X} {at.Y} {at.Z}, dort steht {BlockRegistry.Get(s.Client.World.GetBlock(at)).Name}");
            var aim = at.Center;
            foreach (var (shot, back, up, fov) in new[] { ("weit", 6.0, 2.6, 60f), ("nah", 2.0, 0.9, 50f) })
            {
                // von der Seite, von der man am weitesten freie Sicht hat, am Stamm von vorn, und nicht aus einem anderen Pilz heraus
                var (tx, tz) = place == ShroomPlace.Trunk ? Facings.Dir(side) : (0, 0);
                var from = Enumerable.Range(0, 12).Select(k => aim + new Vec3d(Math.Sin(k * Math.PI / 6) * back, up, Math.Cos(k * Math.PI / 6) * back))
                    .Where(p => (p.X - aim.X) * tx + (p.Z - aim.Z) * tz <= -0.8 * back * (Math.Abs(tx) + Math.Abs(tz)) + 1e-6)
                    .MinBy(p => Enumerable.Range(0, 20).Count(j => s.Client.World.GetBlock((aim + (p - aim) * (j / 20.0)).ToBlockPos()) is var id && (BlockRegistry.Get(id).Solid || j > 8 && Mushrooms.Is(id))))!;
                await Closeup(s, () => (s.Renderer.ToLocal(from), s.Renderer.ToLocal(aim)), $"pilze_50_{name}_{shot}", fov, 0.6);
            }
        }
    }

    private readonly record struct WildMyceliumSpot(Mushroom Kind, BlockPos Pos, int Count);
}
