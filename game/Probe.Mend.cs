using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Selfcraft.Game.Ui;

namespace Selfcraft.Game;

/// <summary>
/// Behobene Mängel nachgesehen, je Schritt einer: <c>MendWoods</c> die vierzehn Brettersorten nebeneinander und Möbel daraus, dazu Tore aus Ebenholz;
/// <c>MendMounts</c> Geweihhalterungen; <c>MendHot</c> glühendes Metall am Boden, im Haufen und auf dem Band bei Nacht; <c>MendTrain</c> misst, ob ein Zug
/// Bild für Bild gleitet, auch wenn der Server stockt; <c>MendGlacier</c> derselbe Gletscher aus der Nähe und als Fernland; <c>MendPick</c> misst, wie lange
/// das Bild beim Öffnen und Wählen an Amboss und Ofen steht.
/// </summary>
public partial class Probe
{
    private async Task MendWoods(GameSession s)
    {
        var (cx, g, cz) = await ClutterGround(s, 48, 14);
        s.Hud.Visible = false;
        ushort[] planks = [.. Trees.AllPlanks, MoreWoods.PlanksOf(0), MoreWoods.PlanksOf(1)];
        Vec3d V(double x, double y, double z) => new(cx + 0.5 + x, g + 1 + y, cz + 0.5 + z);
        async Task Look(string name, Vec3d from, Vec3d to, float fov) => await Closeup(s, () => (s.Renderer.ToLocal(from), s.Renderer.ToLocal(to)), name, fov, 0.6);

        // Eine Wand, je Holz zwei Säulen breit; die Betrachter schauen nach Norden, die Sonne steht im Süden
        var wall = new List<(BlockPos, ushort)>();
        for (int w = 0; w < planks.Length; w++)
            for (int k = 0; k < 2; k++)
                for (int y = 0; y < 3; y++) wall.Add((new BlockPos(cx - planks.Length + 2 * w + k, g + 1 + y, cz - 8), planks[w]));
        await ClutterSet(s, wall, "Bretterwand");
        await Look("mend_1_bretter_alle", V(-0.5, 2.2, 5), V(-0.5, 1, -8), 62);
        await Look("mend_1_bretter_links", V(-7.5, 1.6, -1.5), V(-7.5, 1, -8), 74);
        await Look("mend_1_bretter_rechts", V(6.5, 1.6, -1.5), V(6.5, 1, -8), 74);

        // Möbel aus Eiche, Ahorn, Lärche, Walnuss, Akazie, Ebenholz
        int[] woods = [0, 3, 4, 5, 6, 10];
        var goods = new List<(BlockPos, ushort)>();
        for (int i = 0; i < woods.Length; i++)
        {
            int x = cx - 8 + i * 3;
            goods.Add((new BlockPos(x, g + 1, cz), WoodVariants.In((ushort)(Shelves.Cupboard + 0), woods[i])));
            goods.Add((new BlockPos(x + 1, g + 1, cz), WoodVariants.In(Stowage.Crate, woods[i])));
            ushort door = WoodVariants.In(BlockIds.WoodDoor, woods[i]);
            goods.Add((new BlockPos(x, g + 1, cz - 4), Doors.Make(door, 0, false, false)));
            goods.Add((new BlockPos(x, g + 2, cz - 4), Doors.Make(door, 0, false, true)));
        }
        await ClutterSet(s, goods, "Möbel");
        await Look("mend_1_moebel", V(0, 3, 6.5), V(0, 0.8, -2), 62);

        // Tore: Eiche, Ebenholz und Walnuss in der großen Größe
        await ClutterSet(s, [.. goods.Select(b => (b.Item1, BlockIds.Air)), .. wall.Select(b => (b.Item1, BlockIds.Air))], "Platz");
        var gates = new List<(BlockPos, ushort)>();
        int at = cx + 9;
        foreach (int wood in (int[])[0, 10, 5])
        {
            var cells = BigGates.Cells(new BlockPos(at, g + 1, cz - 4), wood, GateSize.Barn, 2, false, false).ToList();
            gates.AddRange(cells.Select(c => (c.Pos, c.Id)));
            at = cells.Min(c => c.Pos.X) - 2;
        }
        await ClutterSet(s, gates, "Tore");
        double mid = (gates.Min(b => b.Item1.X) + gates.Max(b => b.Item1.X)) / 2.0 - cx, high = gates.Max(b => b.Item1.Y) - g;
        await Look("mend_2_tore_mittag", V(mid, 2.4, 9), V(mid, high / 2, -4), 62);
        s.Client.SendChat("/zeit 18");
        await Seconds(1.5);
        await Look("mend_2_tore_abend", V(mid, 2.4, 9), V(mid, high / 2, -4), 62);
        s.Client.SendChat("/zeit 11");
        s.Hud.Visible = true;
    }

    private async Task MendMounts(GameSession s)
    {
        var (cx, g, cz) = await ClutterGround(s, 48, 14);
        s.Hud.Visible = false;
        int[] woods = [0, 3, 5, 10];
        var put = new List<(BlockPos, ushort)>();
        for (int i = 0; i < woods.Length; i++)
            for (int shape = 0; shape < 3; shape++)
            {
                var at = new BlockPos(cx - 2 + i, g + 3 - shape, cz - 3);
                put.Add((at.Offset(0, 0, -1), BlockIds.Limestone));
                put.Add((at, WoodVariants.In((ushort)(TrophyIds.MountOf(shape) + 0), woods[i])));
            }
        await ClutterSet(s, put, "Halterungen");
        Vec3d V(double x, double y, double z) => new(cx + 0.5 + x, g + 1 + y, cz + 0.5 + z);
        await Closeup(s, () => (s.Renderer.ToLocal(V(-0.5, 1.6, 0.9)), s.Renderer.ToLocal(V(-0.5, 1.5, -3))), "mend_3_halterungen", 55, 0.6);
        await Closeup(s, () => (s.Renderer.ToLocal(V(-2.9, 2, -1.7)), s.Renderer.ToLocal(V(-1.7, 1.5, -3))), "mend_3_halterungen_nah", 60, 0.6);
        s.Hud.Visible = true;
    }

    private async Task MendHot(GameSession s)
    {
        var server = s.Server!;
        var (cx, g, cz) = await ClutterGround(s, 48, 14);
        s.Hud.Visible = false;
        server.ClearLyingForTest();
        BlockPos P(int x, int z, int y = 0) => new(cx + x, g + 1 + y, cz + z);
        Vec3d V(double x, double y, double z) => new(cx + 0.5 + x, g + 1 + y, cz + 0.5 + z);
        ushort iron = Metals.Ingot(Metal.Iron);
        ItemStack Hot(ushort id, int count, double t) => Heat.With(new ItemStack(id, count), t);
        await ClutterSet(s, [.. from x in Enumerable.Range(-7, 15) from z in Enumerable.Range(-5, 9) select (P(x, z, -1), BlockIds.Granite)], "Boden");

        // Band mit Dampfmaschine
        var engine = P(-6, -4);
        var belt = new List<(BlockPos, ushort)> { (engine, Facings.Make(BlockIds.SteamEngine, 2)), (engine.Offset(0, -1, 0), BlockIds.Water), (P(-6, -3), Facings.Make(BlockIds.BeltRoller, 1)) };
        for (int x = -5; x <= 5; x++) belt.Add((P(x, -3), Facings.Make(BlockIds.Conveyor, 1)));
        await ClutterSet(s, belt, "Band");
        server.PutInContainerForTest(engine, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 16));
        server.LightForTest(engine);

        // Haufen und Einzelnes hingelegt, kalt daneben
        double[] heats = [20, 520, 700, 850, 1000, 1180];
        ItemStack[] laid = [.. heats.Select(t => Hot(iron, 12, t))];
        var piles = Enumerable.Range(0, laid.Length).Select(i => P(-5 + i * 2, -1)).ToArray();
        await ClutterSet(s, [.. piles.Select((p, i) => (p, GroundPiles.BlockFor([laid[i]]))), (P(-3, 3), BlockIds.GroundStorage), (P(-1, 3), BlockIds.GroundStorage)], "Haufen");
        for (int i = 0; i < piles.Length; i++) server.PutInContainerForTest(piles[i], 0, laid[i]);
        server.PutInContainerForTest(P(-3, 3), 0, Hot(ItemIds.Bloom, 1, 1100));
        server.PutInContainerForTest(P(-1, 3), 0, Hot(ToolHeads.HeadOf(Metals.Tool(Metal.Steel, MetalTool.Sword)), 1, 1000));

        s.Client.SendChat("/zeit 23");
        await Seconds(2);
        for (int i = 0; i < heats.Length; i++) server.DropItemForTest(V(-5 + i * 2, 0.3, 1), Hot(iron, 1, heats[i]));
        server.DropItemForTest(V(1, 0.3, 3), Hot(ItemIds.Bloom, 1, 1100));
        server.DropItemForTest(V(3, 0.3, 3), Hot(ToolHeads.HeadOf(Metals.Tool(Metal.Steel, MetalTool.Pickaxe)), 1, 1000));
        for (int i = 0; i < 4; i++) server.DropItemForTest(V(-5 + i * 1.4, 1.05, -3), Hot(iron, 1, heats[i + 2]));
        await Seconds(1.2);
        await Closeup(s, () => (s.Renderer.ToLocal(V(0, 4.6, 7.2)), s.Renderer.ToLocal(V(0, 0.2, -0.5))), "mend_5_nacht", 58, 0.4);
        await Closeup(s, () => (s.Renderer.ToLocal(V(3, 1.9, 1.4)), s.Renderer.ToLocal(V(3, 0.1, -1.6))), "mend_5_haufen_nah", 60, 0.4);
        await Closeup(s, () => (s.Renderer.ToLocal(V(-1, 2, -0.4)), s.Renderer.ToLocal(V(-1, 0.7, -3))), "mend_5_band_nah", 62, 0.2);
        await Seconds(20);
        for (int i = 0; i < 4; i++) server.DropItemForTest(V(-5 + i * 1.4, 1.05, -3), Hot(iron, 1, heats[i + 2]));
        await Closeup(s, () => (s.Renderer.ToLocal(V(0, 4.6, 7.2)), s.Renderer.ToLocal(V(0, 0.2, -0.5))), "mend_5_nacht_20s_spaeter", 58, 0.4);
        s.Client.SendChat("/zeit 11");
        await Seconds(1);
        await Closeup(s, () => (s.Renderer.ToLocal(V(0, 4.6, 7.2)), s.Renderer.ToLocal(V(0, 0.2, -0.5))), "mend_5_tag", 58, 0.4);
        server.ClearLyingForTest();
        s.Hud.Visible = true;
    }

    /// <summary>In der ersten Lore mitfahren und in jedem Bild vergleichen, wie weit Zug und Auge gekommen sind. Alle zwei Sekunden stockt im zweiten Teil der Server.</summary>
    private async Task MendTrain(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 80);
        await LayLoop(s, feet);
        var train = await MakeTrain(s, feet, -8);
        LookFrom(s, train[1].ToWorld(new Vec3d(-1.6, 0, 0)) with { Y = feet.Y }, train[1].ToWorld(new Vec3d(0, 0.5, 0)));
        await Seconds(0.3);
        await ShiftClick();
        await Until(() => s.Client.Riding?.Id == train[1].Id, 5, "wir sitzen in der ersten Lore");
        s.Player.Body.Yaw = train[1].Yaw;
        s.Player.Body.Pitch = -0.1;
        server.SetLeverForTest(train[0].Id, 1);
        var eye = s.Player.GetChildren().OfType<Camera3D>().First();
        Vec3d EyeAt()
        {
            var (o, p) = (s.Renderer.Origin, eye.GlobalPosition);
            return new Vec3d(o.X + p.X, o.Y + p.Y, o.Z + p.Z);
        }
        foreach (bool stall in new[] { false, true })
        {
            var clock = Stopwatch.StartNew();
            double was = train[1].Speed, jolt = 0, back = 0, stray = 0, longest = 0, top = 0, next = 2;
            var (seat, look) = (train[1].Seat, EyeAt());
            int frames = 0, rough = 0;
            while (clock.Elapsed.TotalSeconds < 40)
            {
                if (stall && clock.Elapsed.TotalSeconds > next)
                {
                    next += 2;
                    _ = Task.Run(() => server.HoldForTest(() => System.Threading.Thread.Sleep(300)));
                }
                await Frame();
                double dt = GetProcessDeltaTime();
                var w = train[1];
                var (seatNow, lookNow) = (w.Seat, EyeAt());
                double bump = Math.Abs(w.Speed - was) - 12 * dt;
                if (bump > 0.5) rough++;
                jolt = Math.Max(jolt, bump);
                if (Math.Abs(was) > 1.5) back = Math.Max(back, -Math.Sign(was) * w.Speed);
                stray = Math.Max(stray, ((lookNow - look) - (seatNow - seat)).Length);
                (was, seat, look) = (w.Speed, seatNow, lookNow);
                longest = Math.Max(longest, dt);
                top = Math.Max(top, Math.Abs(w.Speed));
                frames++;
            }
            Note($"Zug {(stall ? "mit stockendem Server" : "ohne Stocken")}: {frames} Bilder, längstes {longest * 1000:0} ms, Höchsttempo {top:0.0}, größter Ruck {jolt:0.00} Blöcke/s in einem Bild, {rough} Bilder mit Ruck über 0,5, "
                 + $"rückwärts {back:0.00} Blöcke/s, Auge gegen Sitz höchstens {stray * 100:0.0} cm in einem Bild");
            if (jolt > 0.6) Fail("der Zug ruckt im Bild");
        }
        s.Client.LeaveWagon();
        await Seconds(0.5);
        await ClearWagons(s);
    }

    /// <summary>Derselbe Berg mit Gletscher, dieselbe Kamera: erst mit kleiner Sichtweite (Fernland), dann mit großer (echtes Land).</summary>
    private async Task MendGlacier(GameSession s)
    {
        var gen = s.Server!.Generator;
        if (gen.MeanTemperature is not { } mean) { Fail("Welt ohne Klima"); return; }
        var home = s.Player.WorldPosition;
        int hx = (int)home.X, hz = (int)home.Z;
        int cold = Enumerable.Range(0, 1000).SelectMany(d => new[] { hz + d * 400, hz - d * 400 }).First(z => z > 0 && mean(hx, z) <= -15);
        // Der Fleck mit dem meisten Eis und freiem Blick von Süden
        var best = await Task.Run(() => Enumerable.Range(0, 60 * 60).AsParallel().Select(k =>
        {
            int x = hx + (k % 60 - 30) * 48, z = cold + (k / 60 - 30) * 48, h = gen.SurfaceHeight(x, z);
            if (h < WorldConstants.SeaLevel + 26 || gen.TopAt(x, z) != FloraIds.GlacierIce) return (X: x, Z: z, H: h, Ice: 0);
            return (X: x, Z: z, H: h, Ice: Enumerable.Range(0, 81).Count(i => gen.TopAt(x + (i % 9 - 4) * 6, z + (i / 9 - 4) * 6) == FloraIds.GlacierIce));
        }).MaxBy(p => p.Ice));
        if (gen.TopAt(512791, 482670) == FloraIds.GlacierIce) best = (512791, 482670, gen.SurfaceHeight(512791, 482670), 81); // in der Welt der Probe immer derselbe
        Note($"Gletscher bei {best.X}/{best.Z}, Höhe {best.H}, Eis auf {best.Ice} von 81 Stellen, Jahresmittel {mean(best.X, best.Z):0.0} °C");
        if (best.Ice < 20) { Fail("kein großer Gletscher gefunden"); return; }
        double before = GameSettings.Options[GameOptions.ViewDistance], farBefore = GameSettings.Options[GameOptions.FarLand];
        GameSettings.Set(GameOptions.FarLand, 4096);
        const int away = 130;
        int fx = best.X, fz = best.Z + away, fh = Math.Max(gen.SurfaceHeight(fx, fz), WorldConstants.SeaLevel);
        var stand = new Vec3d(fx + 0.5, Math.Max(fh + 3, best.H + 22), fz + 0.5);
        var target = new Vec3d(best.X + 0.5, best.H, best.Z + 0.5);
        s.Client.SendChat("/zeit 11");
        s.Client.SendChat("/wetter klar");
        s.Hud.Visible = false;
        foreach (int sight in new[] { 2, 8 })
        {
            GameSettings.Set(GameOptions.ViewDistance, sight);
            await PerfArrive(s, home + new Vec3d(-3000, 60, -3000), 0, 0, $"weit weg, Sichtweite {sight}");
            await PerfArrive(s, stand, 0, -0.2, $"vor dem Gletscher, Sichtweite {sight}");
            await Closeup(s, () => (s.Renderer.ToLocal(stand + new Vec3d(0, 1.6, 0)), s.Renderer.ToLocal(target)), sight == 2 ? "mend_8_gletscher_fern" : "mend_8_gletscher_echt", 40, 1);
        }
        await PerfArrive(s, new Vec3d(best.X + 0.5, best.H + 4, best.Z + 9.5), 0, -0.5, "auf dem Gletscher");
        double over = Enumerable.Range(0, 13).Max(k => gen.SurfaceHeight(best.X + 3 * k / 12, best.Z + k) - best.H) + 6; // über dem Hang, nicht darin
        await Closeup(s, () => (s.Renderer.ToLocal(target + new Vec3d(3, over, 12)), s.Renderer.ToLocal(target)), "mend_8_gletscher_nah", 60, 1);
        GameSettings.Set(GameOptions.ViewDistance, before);
        GameSettings.Set(GameOptions.FarLand, farBefore);
        s.Hud.Visible = true;
        await PerfArrive(s, home, 0, -0.1, "zurück");
    }

    /// <summary>Wie lange das Bild steht, wenn die Vorlagenwahl am Amboss und das Fenster des Ofens aufgehen, und wie lange es bis zur Vorlage im Bild dauert.</summary>
    private async Task MendPick(GameSession s)
    {
        var server = s.Server!;
        var (cx, g, cz) = await ClutterGround(s, 48, 14);
        BlockPos anvil = new(cx, g + 1, cz), oven = new(cx + 2, g + 1, cz), forge = new(cx - 2, g + 1, cz);
        await ClutterSet(s, [(anvil, BlockIds.AnvilSouth), (oven, Stoves.Make(Stoves.Kinds[0], false, 2)), (forge, BlockIds.Forge)], "Werkstatt");
        LookFrom(s, new Vec3d(cx + 0.5, g + 1, cz + 2.6), new Vec3d(cx + 0.5, g + 1.8, cz + 0.5));
        await HandTo(s, 0, new ItemStack(Metals.Tool(Metal.Steel, MetalTool.Hammer), 1));
        await Seconds(20); // bis das Land steht und die Bilder im Hintergrund gezeichnet sind

        // Das längste Bild, bis die Bedingung gilt, und zehn danach; dazu die Zeit bis dahin
        async Task<(double Frame, double Wait)> Watch(Action act, Func<bool> done, string what)
        {
            double quiet = 0;
            for (int i = 0; i < 20; i++) { var q = Stopwatch.StartNew(); await Frame(); quiet = Math.Max(quiet, q.Elapsed.TotalMilliseconds); }
            var whole = Stopwatch.StartNew();
            double worst = 0, wait = -1, painted = PaintedBox.Work.Milliseconds;
            int cleaned = GC.CollectionCount(0);
            var each = new List<string>();
            var one = Stopwatch.StartNew();
            act();
            for (int after = 0; after < 10 && whole.Elapsed.TotalSeconds < 5;)
            {
                await Frame();
                worst = Math.Max(worst, one.Elapsed.TotalMilliseconds);
                if (each.Count < 12) each.Add($"{one.Elapsed.TotalMilliseconds:0}");
                one.Restart();
                if (wait < 0 && done()) wait = whole.Elapsed.TotalMilliseconds;
                if (wait >= 0) after++;
            }
            Note($"{what}: längstes Bild {worst:0.0} ms (davor höchstens {quiet:0.0} ms), fertig nach {wait:0} ms, davon Rahmen und Felder malen {PaintedBox.Work.Milliseconds - painted:0.0} ms; Bilder {string.Join(" ", each)}; aufgeräumt {GC.CollectionCount(0) - cleaned}-mal");
            if (wait < 0) Fail(what + " wird nicht fertig");
            return (worst, wait);
        }

        foreach (var metal in new[] { Metal.Copper, Metal.Iron, Metal.Steel, Metal.Iron })
        {
            server.PutInContainerForTest(anvil, ContainerRules.AnvilInputSlot, ItemStack.Empty);
            server.PutInContainerForTest(anvil, ContainerRules.AnvilInputSlot, Heat.With(new ItemStack(Metals.Ingot(metal), 1), 1150));
            await Until(() => s.AnvilView.VoxelsAt(anvil) > 0, 3, "ein Barren liegt auf dem Amboss");
            await Seconds(0.6);
            if (metal == Metal.Steel)
            {
                var q = Stopwatch.StartNew();
                foreach (var r in Forging.For(Metals.Ingot(metal))) World.BlockMaterials.Icon(r.Output.Id);
                Note($"davon nur die Bilder der Vorlagen: {q.Elapsed.TotalMilliseconds:0.0} ms");
            }
            var (open, _) = await Watch(() => s.Client.UseBlock(anvil), () => s.AnvilPicker.IsOpen, $"Amboss mit {Metals.Name(metal)}: Vorlagen öffnen");
            if (!s.AnvilPicker.IsOpen) { Fail("die Vorlagenwahl geht nicht auf"); continue; }
            await Seconds(0.5);
            if (metal == Metal.Iron) Shot("mend_9_amboss_wahl");
            int recipe = Forging.For(Metals.Ingot(metal)).First(r => r.Ingots == 1 && !r.FromBloom).Id;
            var (pick, wait) = await Watch(() => s.AnvilPicker.Choose(recipe), () => !s.AnvilPicker.IsOpen && s.Client.Anvils.TryGetValue(anvil, out var v) && v.Recipe == recipe, $"Amboss mit {Metals.Name(metal)}: Vorlage wählen");
            if (open > 40 || pick > 40) Fail($"am Amboss steht das Bild {open:0} und {pick:0} ms");
            await Seconds(0.5);
            s.Client.SmithAction(Core.Net.SmithActionKind.TakeOff, anvil);
            server.ClearInventoryForTest("Probe");
            await HandTo(s, 0, new ItemStack(Metals.Tool(Metal.Steel, MetalTool.Hammer), 1));
            await Seconds(0.4);
        }
        foreach (string round in new[] { "zum ersten", "zum zweiten" })
        {
            await Watch(() => s.SetInventoryOpen(true), () => s.InventoryScreen.IsOpen, $"Rucksack {round} Mal öffnen");
            s.SetInventoryOpen(false);
            await Seconds(0.4);
        }
        foreach (var (pos, name) in new[] { (oven, "Herd"), (forge, "Esse"), (oven, "Herd zum zweiten Mal"), (forge, "Esse zum zweiten Mal") })
        {
            LookFrom(s, new Vec3d(pos.X + 0.5, g + 1, cz + 2.6), new Vec3d(pos.X + 0.5, g + 1.6, cz + 0.5));
            await HandTo(s, 0, ItemStack.Empty);
            await Seconds(0.4);
            var (open, _) = await Watch(() => s.Client.UseBlock(pos), () => s.InventoryScreen.IsOpen, $"{name}: Fenster öffnen");
            await Seconds(0.4);
            if (name == "Herd") Shot("mend_9_ofen");
            s.SetInventoryOpen(false);
            await Seconds(0.4);
            if (open > 40) Fail($"{name}: das Bild steht {open:0} ms");
        }
    }
}
