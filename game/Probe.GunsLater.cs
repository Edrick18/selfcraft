using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Fernwaffen ab der Industrie: jede Waffe tragen, laden, anlegen, abfeuern und nachladen (je Epoche ein Schritt), Anbauteile im Umbaufenster und am Gewehr,
/// Zielfernrohr, Lampe bei Nacht, Werkzeugwand und Hülsen am Boden, die Maschinen und die Waffenbank bei der Arbeit, und ein Mitspieler mit jeder Waffe.
/// </summary>
public partial class Probe
{
    private static void GunKeyDown(Key key, bool down, bool shift = false) =>
        Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = key, Keycode = key, ShiftPressed = shift, Pressed = down });

    private async Task GunKeyTap(Key key, bool shift = false)
    {
        GunKeyDown(key, true, shift);
        await Seconds(0.08);
        GunKeyDown(key, false, shift);
        await Seconds(0.08);
    }

    /// <summary>Ein Schießplatz: Wiese, hinten eine Bretterwand. Gibt zurück, was vorher dort stand.</summary>
    private async Task<(BlockPos Feet, (BlockPos, ushort)[] Before)> GunRange(GameSession s, int hour = 12)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat($"/zeit {hour}");
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
        var area = new List<(BlockPos, ushort)>();
        for (int x = -6; x <= 6; x++)
        for (int z = -20; z <= 5; z++)
        {
            area.Add((feet.Offset(x, -1, z), Soil.Grass(2)));
            for (int y = 0; y <= 5; y++) area.Add((feet.Offset(x, y, z), z == -18 && Math.Abs(x) <= 4 && y <= 3 ? BlockIds.Planks : BlockIds.Air));
        }
        var before = Stage(s, area);
        await Until(() => s.Client.World.GetBlock(feet.Offset(0, 1, -18)) == BlockIds.Planks, 5, "Zielwand steht");
        return (feet, [.. before]);
    }

    private static Vec3d At(BlockPos feet, double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);

    private static ItemStack Equipped(Core.Server.GameServer server, ushort gun, ushort round, int count, params ushort[] parts)
    {
        var g = GunItems.Of(gun)!;
        ushort[] all = g.Load == LoadKind.Magazine && !parts.Any(p => GunParts.Of(p)!.Slot == PartSlot.Magazine) ? [g.Magazine, .. parts] : parts;
        return GunState.WithLoad(server.GunForTest(gun, [.. all.Select(p => new ItemStack(p, 1))]), round, count);
    }

    private Task GunsIndustry(GameSession s) => GunSeries(s, Epoch.Industry, 1);
    private Task GunsElectric(GameSession s) => GunSeries(s, Epoch.Electric, 2);
    private Task GunsModern(GameSession s) => GunSeries(s, Epoch.Modern, 3);

    /// <summary>Alle Waffen einer Epoche: tragen, jeder Ladeschritt, im Anschlag, Schuss, Verschluss offen, danach.</summary>
    private async Task GunSeries(GameSession s, Epoch epoch, int series)
    {
        var server = s.Server!;
        var (feet, before) = await GunRange(s);
        void Look() => GunLook(s, At(feet, 0, 0, 0), At(feet, 0, 1.7, -18));
        int nr = 0;
        foreach (var g in GunItems.All.Where(g => g.Epoch == epoch))
        {
            nr++;
            string name = $"g{series}{nr}_{g.Key}";
            ushort round = g.Ammo[0].Item;
            server.ClearInventoryForTest("Probe");
            var gun = g.Load == LoadKind.Magazine ? Equipped(server, g.Item, round, 1) : new ItemStack(g.Item, 1);
            server.SetSlotForTest("Probe", 0, gun);
            if (g.Load == LoadKind.Magazine) server.SetSlotForTest("Probe", 1, Magazines.With(new ItemStack(g.Magazine, 1), round, Magazines.Capacity(g.Magazine)));
            else server.SetSlotForTest("Probe", 1, new ItemStack(round, 16));
            await Until(() => s.Client.Inventory[0].Id == g.Item && !s.Client.Inventory[1].IsEmpty, 3, g.Name);
            s.Client.SelectSlot(0);
            Look();
            await Seconds(0.9);
            Shot($"{name}_a_getragen");

            // laden mit gehaltener Taste (R, damit eine halb geladene nicht anlegt): je Schritt ein Bild, bei Patronen die erste und die dritte
            int target = Math.Min(GunStats.Of(s.Client.Inventory[0], s.Client.Guns)!.Rounds is var r && r > 0 ? r : 1, 4);
            var seen = new Dictionary<(LoadStep, int), bool>();
            GunKeyDown(Key.R, true);
            await Until(() => s.Player.GunDoing.Loading, 3, $"{name}: Laden beginnt");
            var limit = DateTime.UtcNow.AddSeconds(14);
            while (DateTime.UtcNow < limit && (g.Load == LoadKind.Magazine ? GunState.Loaded(s.Client.Inventory[0]).Count < 2 : GunState.Loaded(s.Client.Inventory[0]).Count < target))
            {
                var (loading, step, share, _) = s.Player.GunDoing;
                int have = GunState.Loaded(s.Client.Inventory[0]).Count;
                foreach (var (from, part) in new[] { (0.2f, 0), (0.5f, 1), (0.8f, 2) })
                    if (loading && have is 0 or 1 or 2 && share >= from && share < from + 0.16f && seen.TryAdd((step, have * 4 + part), true) && (have != 1 || part == 1))
                        Shot($"{name}_b_{step.ToString().ToLowerInvariant()}{have}{"xyz"[part]}");
                await Seconds(0.02);
            }
            if (GunState.Loaded(s.Client.Inventory[0]).Count < Math.Min(target, 2)) Fail($"{g.Name} wird nicht geladen");
            GunKeyDown(Key.R, false);
            await Seconds(0.6);
            Note($"{g.Name}: geladen {GunState.Loaded(s.Client.Inventory[0]).Count}, Schritte {string.Join(", ", seen.Keys.Select(k => k.Item1).Distinct())}");

            // zielen und schießen
            Look();
            GunMouse(MouseButton.Right, true);
            await Until(() => s.Player.GunDoing.Aiming, 2, $"{g.Name}: angelegt");
            await Seconds(1.2);
            Shot($"{name}_c_im_anschlag");
            int hits = s.GunView.Shown.Hits, had = GunState.Loaded(s.Client.Inventory[0]).Count;
            GunMouse(MouseButton.Left, true);
            await Until(() => GunState.Loaded(s.Client.Inventory[0]).Count < had, 3, $"{g.Name}: Schuss");
            GunMouse(MouseButton.Left, false);
            if (g.KeepsCases || g.Action == GunAction.Self) Shot($"{name}_d_schuss"); // beim Repetieren verpasste das Bild danach die Hülse
            // ein Bild kostet fast so viel Zeit, wie eine Hülse fliegt: erst warten, dann fotografieren
            if (!g.KeepsCases) await Until(() => s.GunView.CasingsShown > 0, 1.5, $"{g.Name}: eine Hülse fliegt");
            await Seconds(0.05);
            Shot($"{name}_e_huelse");
            await Seconds(g.Cooldown + 0.4);
            GunMouse(MouseButton.Right, false);
            await Seconds(0.9);
            if (s.GunView.Shown.Hits == hits) Fail($"{g.Name}: kein Einschlag zu sehen");
            if (g.Automatic)
            {
                await GunKeyTap(Key.B);
                await Until(() => GunState.Auto(s.Client.Inventory[0]), 2, $"{g.Name}: Dauerfeuer eingeschaltet");
                GunMouse(MouseButton.Right, true);
                await Seconds(0.8);
                int from = GunState.Loaded(s.Client.Inventory[0]).Count;
                GunMouse(MouseButton.Left, true);
                await Seconds(0.6);
                Shot($"{name}_g_dauerfeuer");
                await Seconds(0.3);
                GunMouse(MouseButton.Left, false);
                GunMouse(MouseButton.Right, false);
                await Seconds(0.5);
                int shots = from - GunState.Loaded(s.Client.Inventory[0]).Count;
                Note($"{g.Name}: {shots} Schuss in 0,9 s");
                if (shots < 4) Fail($"{g.Name}: Dauerfeuer läuft nicht");
                Look();
            }
        }
        server.ClearInventoryForTest("Probe");
        GunLook(s, At(feet, 0, 0, 0), At(feet, 1.3, 0.1, -0.9));
        await Seconds(0.6);
        Shot($"g{series}9_huelsen_am_boden");
        server.SetBlocks(before);
        await Seconds(0.4);
    }

    /// <summary>Anbauteile: im Umbaufenster, in der Hand, im Anschlag, durchs Zielfernrohr, die Lampe bei Nacht, an der Werkzeugwand, als Bild im Fach.</summary>
    private async Task GunModsLook(GameSession s)
    {
        var server = s.Server!;
        var (feet, before) = await GunRange(s);
        ushort shortRound = ItemIds.ShortCase + 1, rifle = ItemIds.RifleCase + 1, pistol = ItemIds.PistolCase + 1;
        void Look() => GunLook(s, At(feet, 0, 0, 0), At(feet, 0, 1.7, -18));
        async Task Hold(ItemStack gun, params ItemStack[] pack)
        {
            server.ClearInventoryForTest("Probe");
            server.SetSlotForTest("Probe", 0, gun);
            for (int i = 0; i < pack.Length; i++) server.SetSlotForTest("Probe", i + 1, pack[i]);
            await Until(() => s.Client.Inventory[0] == gun, 3, "in der Hand");
            s.Client.SelectSlot(0);
            Look();
            await Seconds(0.8);
        }
        ItemStack One(ushort id) => new(id, 1);

        // ---------------- Umbaufenster ----------------
        await Hold(Equipped(server, ItemIds.AssaultRifle, shortRound, 21), One(ItemIds.RedDot), One(ItemIds.Scope4), One(ItemIds.FineSilencer), One(ItemIds.Foregrip),
            Magazines.With(One(ItemIds.AssaultDrum), shortRound, 60), One(ItemIds.FoldingStock), One(ItemIds.Bipod), One(ItemIds.GunLamp), One(ItemIds.Bayonet));
        s.Player.RequestRefitForProbe();
        await Until(() => s.GunWindow.IsOpen, 3, "das Umbaufenster ist offen");
        await Seconds(0.8);
        Shot("h01_umbau_leer");
        s.GunWindow.Try(3);
        await Seconds(0.4);
        Shot("h02_umbau_daempfer_probiert");
        Note("mit Schalldämpfer: " + string.Join(" | ", s.GunWindow.ValuesShown));
        foreach (int i in new[] { 1, 3, 4, 5 })
        {
            s.GunWindow.Fit(i);
            await Seconds(0.5);
        }
        GunBuild Build() => s.Client.Guns.Of(s.Client.Inventory[0])!;
        if (Build()[PartSlot.Sight].Item != ItemIds.RedDot || Build()[PartSlot.Muzzle].Item != ItemIds.FineSilencer || Build()[PartSlot.Magazine].Item != ItemIds.AssaultDrum || Build()[PartSlot.Forend].Item != ItemIds.Foregrip)
            Fail("nicht alle Teile sitzen");
        if (GunState.Loaded(s.Client.Inventory[0]).Count != 60) Fail("das Trommelmagazin hat seinen Inhalt nicht mitgebracht");
        s.GunWindow.Try(-1);
        await Seconds(0.4);
        Shot("h03_umbau_fertig");
        s.GunWindow.RequestClose();
        await Seconds(0.6);

        // ---------------- An der Waffe, getragen und im Anschlag ----------------
        var builds = new (string Name, ItemStack Gun)[]
        {
            ("sturm_rotpunkt", Equipped(server, ItemIds.AssaultRifle, shortRound, 30, ItemIds.RedDot, ItemIds.Foregrip, ItemIds.FineSilencer)),
            ("sturm_trommel_zweibein", Equipped(server, ItemIds.AssaultRifle, shortRound, 60, ItemIds.AssaultDrum, ItemIds.Bipod, ItemIds.MuzzleBrake, ItemIds.FoldingStock)),
            ("pistole_modern", Equipped(server, ItemIds.ModernPistol, pistol, 15, ItemIds.RedDot, ItemIds.GunLamp, ItemIds.FineSilencer)),
            ("mp_gedaempft", Equipped(server, ItemIds.Smg, pistol, 30, ItemIds.Silencer, ItemIds.Foregrip, ItemIds.FoldingStock)),
            ("pumpe_kurz", Equipped(server, ItemIds.PumpShotgun, ItemIds.ShotShell, 6, ItemIds.ShotgunBarrel0, ItemIds.FoldingStock, ItemIds.Choke)),
            ("hebel_klappvisier", Equipped(server, ItemIds.LeverRifle, ItemIds.LeverCase + 1, 8, ItemIds.FlipSight, ItemIds.LeverBarrel0)),
            ("selbstlader_modern", Equipped(server, ItemIds.SelfLoadingRifle, rifle, 20, ItemIds.RifleMagLong, ItemIds.FrameStock, ItemIds.FlipSight, ItemIds.MuzzleBrake)),
            ("flinte_trommel", Equipped(server, ItemIds.AutoShotgun, ItemIds.ShotShell, 20, ItemIds.ShellDrum, ItemIds.RedDot, ItemIds.GunLamp)),
        };
        foreach (var (name, gun) in builds)
        {
            await Hold(gun);
            Shot($"h1_{name}_a_getragen");
            GunMouse(MouseButton.Right, true);
            await Until(() => s.Player.GunDoing.Aiming, 2, $"{name}: angelegt");
            await Seconds(1.3);
            Shot($"h1_{name}_b_anschlag");
            int had = GunState.Loaded(s.Client.Inventory[0]).Count;
            GunMouse(MouseButton.Left, true);
            await Until(() => GunState.Loaded(s.Client.Inventory[0]).Count < had, 3, $"{name}: Schuss");
            GunMouse(MouseButton.Left, false);
            Shot($"h1_{name}_c_schuss");
            await Seconds(0.5);
            GunMouse(MouseButton.Right, false);
            await Seconds(0.4);
        }

        // ---------------- Durchs Zielfernrohr ----------------
        foreach (var (name, gun) in new[]
        {
            ("rohr4", Equipped(server, ItemIds.BoltRifle, rifle, 5, ItemIds.Scope4)),
            ("rohr8", Equipped(server, ItemIds.PrecisionRifle, rifle, 5, ItemIds.Scope8, ItemIds.Bipod)),
        })
        {
            await Hold(gun);
            Shot($"h2_{name}_a_getragen");
            GunMouse(MouseButton.Right, true);
            await Seconds(0.35);
            Shot($"h2_{name}_b_auf_dem_weg");
            await Seconds(1.8);
            if (s.Player.Scoped.Amount < 0.95f) Fail($"{name}: man blickt nicht hindurch");
            Shot($"h2_{name}_c_durchgeblickt");
            int had = GunState.Loaded(s.Client.Inventory[0]).Count;
            GunMouse(MouseButton.Left, true);
            await Until(() => GunState.Loaded(s.Client.Inventory[0]).Count < had, 3, $"{name}: Schuss");
            GunMouse(MouseButton.Left, false);
            await Seconds(0.05);
            Shot($"h2_{name}_d_schuss");
            await Seconds(1.6);
            GunMouse(MouseButton.Right, false);
            await Seconds(0.6);
        }

        // ---------------- Magazin in der Hand füllen, Gepäck ----------------
        await Hold(Magazines.With(One(ItemIds.AssaultMag), shortRound, 12), new ItemStack(shortRound, 20), Magazines.With(One(ItemIds.PistolMag), pistol, 8), Magazines.With(One(ItemIds.SmgMag), pistol, 17),
            new ItemStack(ItemIds.ShortCase + 2, 14), new ItemStack(ItemIds.ShotShell, 9), new ItemStack(ItemIds.SlugShell, 7), new ItemStack(ItemIds.ShellCase, 5), new ItemStack(ItemIds.RevolverCase + 1, 24), new ItemStack(rifle, 11),
            One(ItemIds.Revolver), One(ItemIds.DoubleShotgun), One(ItemIds.LeverRifle), One(ItemIds.BoltRifle), One(ItemIds.AutoPistol), One(ItemIds.PumpShotgun), One(ItemIds.Smg), builds[0].Gun, builds[2].Gun,
            One(ItemIds.PrecisionRifle), One(ItemIds.Scope4), One(ItemIds.Scope8), One(ItemIds.RedDot), One(ItemIds.Silencer), One(ItemIds.FineSilencer), One(ItemIds.Foregrip), One(ItemIds.Bipod));
        Shot("h30_magazin_in_der_hand");
        GunMouse(MouseButton.Right, true);
        await Until(() => s.Player.GunDoing.Loading, 2, "das Magazin wird gefüllt");
        for (int i = 0; i < 3; i++)
        {
            await Until(() => s.Player.GunDoing.Share is var share && share >= 0.25 * (i + 1) - 0.08 && share < 0.25 * (i + 1) + 0.12, 2, "die Patrone kommt ins Magazin");
            Shot($"h31_magazin_fuellen{i}");
        }
        await Seconds(0.6);
        GunMouse(MouseButton.Right, false);
        if (Magazines.Loaded(s.Client.Inventory[0]).Count <= 12) Fail("das Magazin füllt sich nicht");
        s.SetInventoryOpen(true);
        await Seconds(0.8);
        Shot("h32_gepaeck");
        s.SetInventoryOpen(false);

        // ---------------- Lampe bei Nacht ----------------
        s.Client.SendChat("/zeit 0");
        await Hold(Equipped(server, ItemIds.AssaultRifle, shortRound, 30, ItemIds.GunLamp, ItemIds.RedDot));
        await Seconds(1);
        Shot("h40_nacht_lampe_aus");
        await GunKeyTap(Key.V);
        await Until(() => GunState.LampOn(s.Client.Inventory[0]), 2, "die Lampe brennt");
        await Seconds(1);
        Shot("h41_nacht_lampe_an");
        GunMouse(MouseButton.Right, true);
        await Seconds(1.3);
        Shot("h42_nacht_rotpunkt");
        GunMouse(MouseButton.Right, false);
        s.Client.SendChat("/zeit 12");
        await Seconds(0.8);

        // ---------------- Werkzeugwand ----------------
        server.ClearInventoryForTest("Probe");
        var walls = Enumerable.Range(-2, 5).Select(x => feet.Offset(x, 1, -3)).ToArray();
        server.SetBlocks([.. Enumerable.Range(-3, 7).SelectMany(x => Enumerable.Range(0, 3).Select(y => (feet.Offset(x, y, -4), BlockIds.Planks)))]);
        server.SetBlocks([.. walls.Select(p => (p, Shelves.ToolWall))]);
        await Until(() => ContainerRules.KindOf(s.Client.World.GetBlock(walls[^1])) == ContainerKind.ToolWall, 4, "Werkzeugwände hängen");
        ItemStack[] hung = [.. GunItems.All.Where(g => g.Case != 0).Select(g => Equipped(server, g.Item, g.Ammo[0].Item, g.Load == LoadKind.Magazine ? 5 : 1)), .. builds.Select(b => b.Gun)];
        int places = Shelves.PlacesOf(ContainerKind.ToolWall);
        for (int i = 0; i < Math.Min(hung.Length, walls.Length * places); i++) server.PutInContainerForTest(walls[i / places], i % places, hung[i]);
        await Seconds(1.2);
        GunLook(s, At(feet, 0, 0, -0.6), At(feet, 0, 1.45, -3));
        await Seconds(0.8);
        Shot("h50_werkzeugwand");
        GunLook(s, At(feet, -1.2, 0, -1.6), At(feet, -1.2, 1.5, -3));
        await Seconds(0.6);
        Shot("h51_werkzeugwand_nah");
        server.SetBlocks([.. walls.Select(p => (p, BlockIds.Air))]);
        server.SetBlocks(before);
        server.ClearInventoryForTest("Probe");
        await Seconds(0.5);
    }

    /// <summary>Wie Patronen, Läufe und Gehäuse auf den Maschinen entstehen und Waffen auf der Bank.</summary>
    private async Task GunMachinesLook(GameSession s)
    {
        var server = s.Server!;
        await ToolHall(s);
        await ToolPower(s);
        (MachineTool Tool, ushort[] Items, (double, double, double) From, (double, double, double) To, float Fov)[] views =
        [
            (MachineTool.Lathe, [ItemIds.RifledBarrel0 + 1, ItemIds.RifleBarrel0 + 1, ItemIds.GunCylinder, ItemIds.Silencer], (1.05, 1.55, 1.15), (0.75, 0.75, 0), 44),
            (MachineTool.CasePress, [ItemIds.RifleCase, ItemIds.PistolCase + 1, ItemIds.SteelFrame], (0.35, 1.45, 1.5), (0, 0.95, 0), 40),
            (MachineTool.MillingMachine, [ItemIds.GunReceiver, ItemIds.PistolSlide, ItemIds.SmgMag], (-0.35, 1.7, 1.45), (0, 1.0, 0), 42),
            (MachineTool.MachiningCenter, [ItemIds.ModernReceiver, ItemIds.AssaultBarrel0 + 1, ItemIds.Scope8], (0.5, 1.4, 1.9), (0.35, 1.0, 0), 40),
        ];
        int nr = 0;
        foreach (var (tool, items, from, to, fov) in views)
        {
            var main = _tools[tool];
            double mid = (MachineTools.Wide(tool) - 1) / 2.0;
            await ToolLook(s, Spot(main, mid + 0.2, 0, 2.6), Spot(main, mid, 0.9, 0), 0.4);
            foreach (ushort item in items)
            {
                var job = Machining.Making(item).First(j => Machining.Can(tool, j));
                string name = $"m{++nr:00}_{Machining.Info(tool).Name[..3].ToLowerInvariant()}_{ItemRegistry.Get(item).Key}";
                ToolLoad(s, tool, job.Id, 2);
                await Until(() => s.MachineToolView.PoseAt(main) is { Works: true, Progress: < 0.25 }, 8, $"{job.Name} fängt an");
                await ToolAt(s, tool, 0.5);
                if (item == items[0]) { Shot(name + "_weit"); Note($"Blickziel: {s.Hud.LookAtText.Replace("\n", " / ")}"); }
                await ToolNear(s, tool, name + "_b", from, to, fov);
                await ToolAt(s, tool, 0.84);
                await ToolNear(s, tool, name + "_c", from, to, fov);
                server.SetProgressForTest(main, 0.97);
                await Until(() => server.ContainerSlotsForTest(main)[MachineTools.OutSlot].Count >= job.Count, 8, $"{job.Name}: ein Stück ist fertig");
                await Seconds(0.5);
                await ToolNear(s, tool, name + "_d", from, to, fov);
            }
        }

        // Das Programmfenster: aufgeschlagen ist der eingelegte Rohling, was fehlt, ist blass
        foreach (var (tool, item) in new[] { (MachineTool.Lathe, (ushort)(ItemIds.RifleBarrel0 + 1)), (MachineTool.CasePress, (ushort)(ItemIds.PistolCase + 1)),
                     (MachineTool.MillingMachine, ItemIds.GunReceiver), (MachineTool.MachiningCenter, ItemIds.ModernPistolMagLong) })
        {
            var at = _tools[tool];
            var job = Machining.Making(item).First(j => Machining.Can(tool, j));
            string name = Machining.Info(tool).Name, shot = $"m2_fenster_{name[..3].ToLowerInvariant()}";
            server.ClearInventoryForTest("Probe");
            foreach (var (slot, have) in new[] { (0, ItemIds.SteelRod), (1, Metals.Ingot(Metal.Steel)), (2, ItemIds.BrassSheet), (3, ItemIds.SteelPlate) }) server.SetSlotForTest("Probe", Inventory.FirstContent + slot, new ItemStack(have, 8));
            await HandTo(s, 0, ItemStack.Empty);
            ToolLoad(s, tool, job.Id, 3);
            await ToolLook(s, Spot(at, (MachineTools.Wide(tool) - 1) / 2.0, 0, 2.2), Spot(at, 0.2, 0.9, 0), 0.3);
            await Until(() => s.MachineToolView.PoseAt(at) is { Works: true, Progress: > 0.2 }, 12, name + " arbeitet");
            s.Client.UseBlock(tool == MachineTool.CasePress ? at.Offset(0, 1, 0) : at);
            await Until(() => s.InventoryScreen.IsOpen && s.Client.Container is { } c && c.Pos == at, 4, "Fenster: " + name);
            await Seconds(0.8);
            Note($"{name}: {s.Client.Container!.Info.Replace("\n", " / ")}");
            Shot(shot);
            if (s.InventoryScreen.ProgramsShown != (job.Blank, MachineTools.From(tool, job.Blank).Count())) Fail($"{name}: aufgeschlagen ist {s.InventoryScreen.ProgramsShown}, eingelegt {job.Blank}");
            var most = MachineTools.Blanks(tool).MaxBy(b => MachineTools.From(tool, b).Count());
            s.InventoryScreen.ShowBlank(most);
            await Seconds(0.4);
            Shot(shot + "_reiter");
            s.SetInventoryOpen(false);
            await Seconds(0.4);
        }
        server.ClearInventoryForTest("Probe");
    }

    /// <summary>Waffen und Patronen auf der Waffenbank: aufgelegte Teile und das fertige Stück.</summary>
    private async Task GunBenchLater(GameSession s)
    {
        var server = s.Server!;
        var (feet, before) = await GunRange(s);
        BlockPos bench = feet.Offset(0, 0, -3);
        server.SetBlocks((bench, Facings.Make(BlockIds.WeaponBench, 0)));
        await Until(() => WeaponBench.Is(s.Client.World.GetBlock(bench)), 5, "die Waffenbank steht");
        ushort Real(ushort id) => id == Recipes.AnyLog ? BlockIds.Log : id;
        ItemStack Tool(BenchTool tool) => new(tool switch
        {
            BenchTool.Knife => ItemIds.FlintKnife, BenchTool.Hammer => Metals.Tool(Metal.Iron, MetalTool.Hammer), BenchTool.Drill => ItemIds.SpoonBit, _ => ItemIds.GunFile,
        }, 1);
        async Task Hand(ItemStack stack)
        {
            server.ClearInventoryForTest("Probe");
            server.SetSlotForTest("Probe", 0, stack);
            await Until(() => s.Client.Inventory[0] == stack, 3, "in der Hand");
            s.Client.SelectSlot(0);
            await Seconds(0.12);
        }
        foreach (ushort item in new[] { ItemIds.Revolver, ItemIds.DoubleShotgun, ItemIds.LeverRifle, ItemIds.BoltRifle, ItemIds.Smg, ItemIds.AssaultRifle, (ushort)(ItemIds.RifleCase + 1), ItemIds.GunLamp })
        {
            var plan = WeaponBench.For(item)!;
            string name = $"b_{ItemRegistry.Get(item).Key}";
            await Hand(ItemStack.Empty);
            GunLook(s, At(feet, 0.35, 0, -1.65), At(feet, 0, 0.95, -3));
            await Seconds(0.3);
            s.Client.Bench(BenchAction.Choose, bench, plan.Id);
            await Until(() => s.Client.Benches.TryGetValue(bench, out var v) && v.Plan == plan.Id, 3, $"{plan.Id}: der Plan liegt auf");
            for (int step = 0; step < plan.Steps.Length; step++)
            {
                foreach (var (part, count) in plan.Steps[step].Parts)
                {
                    await Hand(new ItemStack(Real(part), count));
                    s.Client.UseBlock(bench);
                    await Until(() => s.Client.Inventory[0].IsEmpty, 3, $"{ItemRegistry.Get(Real(part)).Name} liegt auf der Bank");
                }
                if (step == plan.Steps.Length - 1) { await Hand(ItemStack.Empty); await Seconds(0.3); Shot($"{name}_aufgelegt"); }
                await Hand(Tool(plan.Steps[step].Tool));
                GunMouse(MouseButton.Left, true);
                int now = step;
                await Until(() => s.Player.BenchWorking, 3, $"Arbeit an „{plan.Steps[step].Name}“");
                if (step == plan.Steps.Length - 1) { await Seconds(plan.Steps[step].Seconds * 0.5); Shot($"{name}_arbeit"); }
                await Until(() => !s.Client.Benches.TryGetValue(bench, out var v) || v.Step > now || v.Progress >= BenchView.Full, plan.Steps[step].Seconds + 3, $"„{plan.Steps[step].Name}“ fertig");
                GunMouse(MouseButton.Left, false);
                await Seconds(0.2);
            }
            await Seconds(0.3);
            int got = s.Client.Inventory.CountOf(item);
            if (got != plan.Count) Fail($"{ItemRegistry.Get(item).Name}: {got} Stück statt {plan.Count}");
        }
        s.Client.UseBlock(bench);
        await Hand(ItemStack.Empty);
        s.Client.UseBlock(bench);
        await Until(() => s.BenchPicker.IsOpen, 3, "die Auswahl ist offen");
        await Seconds(0.4);
        foreach (var group in WeaponBench.Plans.Select(WeaponBench.GroupOf).Distinct())
        {
            s.BenchPicker.ShowGroup(group);
            await Seconds(0.3);
            Shot($"b2_auswahl_{group.ToString().ToLowerInvariant()}");
        }
        s.BenchPicker.RequestClose();
        server.SetBlocks(before);
        await Seconds(0.4);
    }

    /// <summary>Ein Mitspieler mit jeder Waffe: getragen, im Anschlag, beim Schuss, und mit brennender Lampe bei Nacht.</summary>
    private async Task GunOthersLook(GameSession s)
    {
        var server = s.Server!;
        var (feet, before) = await GunRange(s);
        using (var bernd = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10)))
        {
            void PollBernd() => bernd.Poll(_ => { });
            GetTree().ProcessFrame += PollBernd;
            try
            {
                await Until(() => s.Others.Count == 1, 5, "Bernd ist zu sehen");
                Vec3d spot = At(feet, 0, 0, -4), from = bernd.StartPosition;
                int steps = 10 + (int)(spot - from).Length;
                const float turn = MathF.PI * 0.75f;
                for (int k = 1; k <= steps; k++)
                {
                    bernd.SendMove(from + (spot - from) * (k / (double)steps), turn, 0);
                    await Seconds(0.05);
                }
                bernd.SelectSlot(0);
                var guns = GunItems.All.Where(g => g.Case != 0).Select(g => (g.Key, Gun: Equipped(server, g.Item, g.Ammo[0].Item, g.Load == LoadKind.Magazine ? 5 : 1))).ToList();
                guns.Add(("sturm_voll", Equipped(server, ItemIds.AssaultRifle, ItemIds.ShortCase + 1, 30, ItemIds.RedDot, ItemIds.Foregrip, ItemIds.FineSilencer)));
                guns.Add(("praezision_voll", Equipped(server, ItemIds.PrecisionRifle, ItemIds.RifleCase + 1, 5, ItemIds.Scope8, ItemIds.Bipod, ItemIds.MuzzleBrake)));
                foreach (var (name, gun) in guns)
                {
                    server.SetSlotForTest("Bernd", 0, gun);
                    await Until(() => s.Others.HeldShown(bernd.PlayerId).Main == gun.Id && bernd.Inventory[0] == gun, 4, "Bernd hält " + name);
                    GunLook(s, At(feet, 0.4, 0, -1.7), At(feet, 0, 1.1, -4));
                    await Seconds(0.7);
                    Shot($"o_{name}_a_getragen");
                    int had = GunState.Loaded(bernd.Inventory[0]).Count;
                    bernd.Gun(GunAct.Fire, turn, 0);
                    await Until(() => GunState.Loaded(bernd.Inventory[0]).Count < had, 3, "Bernd schießt");
                    await Seconds(0.05);
                    Shot($"o_{name}_b_schuss");
                    await Seconds(0.3);
                    if (!s.Others.AimShown(bernd.PlayerId)) Fail($"Bernd legt mit {name} nicht an");
                    Shot($"o_{name}_c_anschlag");
                    await Seconds(1.6);
                }
                s.Client.SendChat("/zeit 0");
                var lit = Equipped(server, ItemIds.AssaultRifle, ItemIds.ShortCase + 1, 30, ItemIds.GunLamp);
                server.SetSlotForTest("Bernd", 0, lit);
                await Until(() => bernd.Inventory[0] == lit, 3, "Bernd hält das Sturmgewehr mit Lampe");
                await Seconds(1);
                Shot("o_lampe_aus");
                bernd.Gun(GunAct.Lamp);
                await Until(() => GunState.LampOn(bernd.Inventory[0]), 3, "Bernds Lampe brennt");
                await Seconds(0.8);
                Shot("o_lampe_an");
                s.Client.SendChat("/zeit 12");
            }
            finally { GetTree().ProcessFrame -= PollBernd; }
        }
        await Until(() => s.Others.Count == 0, 5, "Bernd ist wieder weg");
        server.SetBlocks(before);
        await Seconds(0.5);
    }
}
