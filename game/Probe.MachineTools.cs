using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Werkzeugmaschinen: Drehbank und Hülsenpresse an ihren Dampfmaschinen, Fräsmaschine und Fertigungszentrum an Akkus, alle vier in einer Reihe. Erst leer von
/// mehreren Seiten, dann jedes Programm mitten in der Arbeit, die Bedienung von Hand, die beiden Fenster, die neuen Gegenstände und die Seiten im Lexikon.
/// </summary>
public partial class Probe
{
    private readonly Dictionary<MachineTool, BlockPos> _tools = new();
    private BlockPos _toolYard;

    private async Task ToolLook(GameSession s, Vec3d from, Vec3d to, double wait = 0.6)
    {
        s.Player.Teleport(from);
        await Seconds(0.1);
        LookFrom(s, from, to);
        await Seconds(wait);
    }

    /// <summary>Nahbild mit eigener Kamera; Angaben in Blöcken von der Mitte der Hauptzelle aus (vorn ist +Z, rechts +X).</summary>
    private Task ToolNear(GameSession s, MachineTool tool, string name, (double X, double Y, double Z) from, (double X, double Y, double Z) to, float fov = 42)
    {
        var at = _tools[tool];
        return Closeup(s, () => (s.Renderer.ToLocal(Spot(at, from.X, from.Y, from.Z)), s.Renderer.ToLocal(Spot(at, to.X, to.Y, to.Z))), name, fov);
    }

    /// <summary>Die vier Maschinen nebeneinander, vorn im Süden; noch ohne Kraft und Strom.</summary>
    private async Task ToolHall(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1400);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 10");
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
        if (_tools.Count == 0) _toolYard = s.Player.WorldPosition.ToBlockPos().Offset(-7, 0, -5);
        var o = _toolYard;
        _tools[MachineTool.Lathe] = o.Offset(2, 0, 0);
        _tools[MachineTool.CasePress] = o.Offset(7, 0, 0);
        _tools[MachineTool.MillingMachine] = o.Offset(10, 0, 0);
        _tools[MachineTool.MachiningCenter] = o.Offset(13, 0, 0);
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -4; x <= 18; x++)
        for (int z = -6; z <= 9; z++)
        {
            for (int y = -4; y <= -2; y++) b[o.Offset(x, y, z)] = BlockIds.Stone;
            b[o.Offset(x, -1, z)] = z is >= -2 and <= 3 ? Masonry.Ashlar0 : BlockIds.Gravel;
            for (int y = 0; y <= 8; y++) b[o.Offset(x, y, z)] = BlockIds.Air;
        }
        foreach (var (tool, main) in _tools)
            for (int part = 0; part < MachineTools.Parts(tool); part++) b[MachineTools.PartPos(tool, main, 0, part)] = MachineTools.BlockFor(tool, 0, part);
        server.SetBlocks([.. b.Select(x => (x.Key, x.Value))]);
        await Until(() => _tools.Values.All(p => MachineTools.Is(s.Client.World.GetBlock(p)) && s.Client.Displays.ContainsKey(p) && s.MachineToolView.PoseAt(p) is not null), 15, "die vier Maschinen stehen und werden gezeichnet");
        foreach (var p in _tools.Values)
            for (int slot = 0; slot < MachineTools.Slots; slot++) server.PutInContainerForTest(p, slot, ItemStack.Empty);
    }

    /// <summary>Dampfmaschinen links von Drehbank und Presse, Akkus unter den elektrischen.</summary>
    private async Task ToolPower(GameSession s)
    {
        var server = s.Server!;
        var b = new List<(BlockPos, ushort)>();
        BlockPos lathe = _tools[MachineTool.Lathe], press = _tools[MachineTool.CasePress];
        BlockPos[] engines = [lathe.Offset(-2, 0, 0), press.Offset(-2, 0, 0)], batteries = [_tools[MachineTool.MillingMachine].Offset(0, -1, 0), _tools[MachineTool.MachiningCenter].Offset(0, -1, 0)];
        foreach (var e in engines)
        {
            b.Add((e.Offset(0, -1, 0), BlockIds.Water));
            b.Add((e, Facings.Make(BlockIds.SteamEngine, 1)));
            b.Add((e.Offset(1, 0, 0), BlockIds.Axle));
        }
        foreach (var a in batteries) b.Add((a, BlockIds.Battery));
        server.SetBlocks([.. b]);
        foreach (var e in engines)
        {
            await Until(() => s.Client.World.GetBlock(e) == Facings.Make(BlockIds.SteamEngine, 1), 5, "die Dampfmaschine steht");
            server.PutInContainerForTest(e, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 60));
            server.LightForTest(e);
        }
        foreach (var a in batteries) server.SetBatteryForTest(a, 1);
        await Until(() => server.PowerAt(lathe).Supply == Mechanics.SteamEnginePower && server.PowerAt(press).Supply == Mechanics.SteamEnginePower, 20, "beide Dampfmaschinen treiben");
    }

    /// <summary>Stellt ein Programm ein und legt für so viele Stücke ein.</summary>
    private void ToolLoad(GameSession s, MachineTool tool, int program, int pieces)
    {
        var (server, at, job) = (s.Server!, _tools[tool], Machining.Job(program)!);
        ushort One(ushort item) => item == Recipes.AnyLog ? BlockIds.Log : item;
        for (int slot = 0; slot < MachineTools.Slots; slot++) server.PutInContainerForTest(at, slot, ItemStack.Empty);
        server.SetContainerSettingForTest(at, program, 0);
        server.SetProgressForTest(at, 0);
        for (int i = 0; i < job.Parts.Length; i++) server.PutInContainerForTest(at, MachineTools.PartSlot + i, new ItemStack(One(job.Parts[i].Item), job.Parts[i].Count * pieces));
        server.PutInContainerForTest(at, MachineTools.BlankSlot, new ItemStack(One(job.Blank), job.BlankCount * pieces));
    }

    private Task ToolAt(GameSession s, MachineTool tool, double progress) =>
        Until(() => s.MachineToolView.PoseAt(_tools[tool]) is { } p && p.Progress >= progress && p.Progress < progress + 0.2, 25, $"{Machining.Info(tool).Name} bei {progress * 100:0} %");

    // ---------------- Leer und in Arbeit ----------------

    private async Task MachineToolsLook(GameSession s)
    {
        var server = s.Server!;
        await ToolHall(s);
        var o = _toolYard;
        await ToolLook(s, Spot(o, 7.5, 0, 6.5), Spot(o, 7.5, 0.7, 0), 1.2);
        Shot("wm_01_reihe_aus");
        foreach (var (tool, main) in _tools)
        {
            string name = Machining.Info(tool).Name.ToLowerInvariant();
            double mid = (MachineTools.Wide(tool) - 1) / 2.0, high = MachineTools.High(tool) - 1;
            await ToolLook(s, Spot(main, mid, 0, 1.9), Spot(main, mid, 0.5 + high * 0.4, 0), 0.6);
            Note($"Blickziel {name}: " + s.Hud.LookAtText.Replace("\n", " / "));
            if (tool != MachineTool.MillingMachine && !s.Hud.LookAtText.Contains(IsElectricWord(tool))) Fail($"{name}: Beim Anschauen steht nicht, dass der Antrieb fehlt");
            Shot($"wm_02_{name}_vorn");
            await ToolNear(s, tool, $"wm_03_{name}_links", (mid - 1.9 - high * 0.4, 1.5 + high * 0.7, 1.9 + high * 0.4), (mid, 0.5 + high * 0.45, 0));
            await ToolNear(s, tool, $"wm_04_{name}_rechts", (mid + 1.9 + high * 0.4, 1.3 + high * 0.6, 1.8 + high * 0.4), (mid, 0.5 + high * 0.45, 0));
            await ToolNear(s, tool, $"wm_05_{name}_hinten", (mid + 1.5, 1.6 + high * 0.6, -2 - high * 0.5), (mid, 0.5 + high * 0.45, 0));
        }

        await ToolPower(s);
        ToolLoad(s, MachineTool.Lathe, 1, 4);
        ToolLoad(s, MachineTool.CasePress, 10, 4);
        ToolLoad(s, MachineTool.MillingMachine, 20, 4);
        ToolLoad(s, MachineTool.MachiningCenter, 30, 4);
        await Until(() => _tools.Values.All(p => s.MachineToolView.PoseAt(p) is { Works: true }), 10, "alle vier arbeiten");
        await ToolLook(s, Spot(o, 7.5, 0, 6.5), Spot(o, 7.5, 0.7, 0), 2.5);
        Shot("wm_10_reihe_an");

        // ---- jedes Programm: Anfang, Mitte und kurz vor dem Ende
        (MachineTool Tool, int[] Jobs, (double, double, double) From, (double, double, double) To, float Fov)[] views =
        [
            (MachineTool.Lathe, [1, 2, 3, 4], (1.05, 1.55, 1.15), (0.75, 0.75, 0), 44),
            (MachineTool.CasePress, [10, 11, 12], (0.35, 1.45, 1.5), (0, 0.95, 0), 40),
            (MachineTool.MillingMachine, [20, 21, 22, 23], (-0.35, 1.7, 1.45), (0, 1.0, 0), 42),
            (MachineTool.MachiningCenter, [30, 1, 20, 22], (0.5, 1.4, 1.9), (0.35, 1.0, 0), 40),
        ];
        foreach (var (tool, jobs, from, to, fov) in views)
        {
            var main = _tools[tool];
            double mid = (MachineTools.Wide(tool) - 1) / 2.0;
            await ToolLook(s, Spot(main, mid + 0.2, 0, 2.6), Spot(main, mid, 0.9, 0), 0.4);
            foreach (int program in jobs)
            {
                var job = Machining.Job(program)!;
                string name = $"wm_2{(int)tool}_{job.Name.ToLowerInvariant().Replace('ä', 'a').Replace('ü', 'u').Replace('ö', 'o').Replace("ß", "ss")}_{Machining.Info(tool).Name[..3].ToLowerInvariant()}";
                ToolLoad(s, tool, program, 2);
                await Until(() => s.MachineToolView.PoseAt(main) is { Works: true, Progress: < 0.25 }, 8, $"{job.Name} fängt an");
                await ToolAt(s, tool, 0.12);
                await ToolNear(s, tool, name + "_a", from, to, fov);
                await ToolAt(s, tool, 0.5);
                await ToolNear(s, tool, name + "_b", from, to, fov);
                await ToolAt(s, tool, 0.84);
                await ToolNear(s, tool, name + "_c", from, to, fov);
                if (program == jobs[0]) Note($"Blickziel {job.Name}: " + s.Hud.LookAtText.Replace("\n", " / "));
                server.SetProgressForTest(main, 0.97);
                await Until(() => server.ContainerSlotsForTest(main)[MachineTools.OutSlot].Count >= job.Count, 8, $"{job.Name}: ein Stück ist fertig");
                await Seconds(0.5);
                await ToolNear(s, tool, name + "_d", from, to, fov);
            }
        }
        Note($"Zu hören: {s.PressHitsHeard} Hübe der Presse, {s.PiecesHeard} fertige Stücke");
        if (s.PressHitsHeard < 6 || s.PiecesHeard < 10) Fail("Hübe oder fertige Stücke sind nicht zu hören");
    }

    private static string IsElectricWord(MachineTool tool) => MachineTools.IsElectric(tool) ? "kein Strom" : "die Welle steht";

    // ---------------- Bedienen, Ablage und Späne, Nacht ----------------

    private async Task MachineToolsUse(GameSession s)
    {
        var server = s.Server!;
        await ToolHall(s);
        await ToolPower(s);
        var o = _toolYard;
        BlockPos lathe = _tools[MachineTool.Lathe], press = _tools[MachineTool.CasePress], mill = _tools[MachineTool.MillingMachine], center = _tools[MachineTool.MachiningCenter];
        ushort steel = Metals.Ingot(Metal.Steel);

        // Drehbank von Hand: Stange einspannen, Programm wechseln, herausnehmen
        await ToolLook(s, Spot(lathe, 0.7, 0, 1.8), Spot(lathe, 0.8, 0.7, 0), 0.3);
        await HandTo(s, 0, new ItemStack(ItemIds.SteelRod, 3));
        s.Client.UseBlock(lathe.Offset(1, 0, 0));
        await Until(() => server.ContainerSlotsForTest(lathe)[MachineTools.BlankSlot] == new ItemStack(ItemIds.SteelRod, 1), 3, "eine Stange eingespannt");
        await Until(() => MachineTools.View(MachineTool.Lathe, s.Client.Displays[lathe]).Job == 2, 3, "leer stellt sie sich auf Schrauben ein");
        await ToolAt(s, MachineTool.Lathe, 0.4);
        await Seconds(0.3);
        Shot("wm_40_drehbank_hand");
        server.SetProgressForTest(lathe, 0.97);
        await Until(() => !server.ContainerSlotsForTest(lathe)[MachineTools.OutSlot].IsEmpty, 5, "Schrauben fertig");
        await HandTo(s, 0, ItemStack.Empty);
        await Seconds(0.4);
        s.Client.UseBlock(lathe.Offset(1, 0, 0));
        await Until(() => s.Client.Inventory.CountOf(ItemIds.Screws) == Machining.Job(2)!.Count, 3, "Schrauben in der Hand");
        await HandTo(s, 0, ItemStack.Empty);
        s.Client.UseBlock(lathe.Offset(1, 0, 0));
        await Until(() => s.Client.Inventory.CountOf(ItemIds.SwarfSteel) > 0, 3, "Späne herausgenommen");
        await HandTo(s, 0, ItemStack.Empty);
        for (int i = 0; i < Math.Min(8, Machining.For(MachineTool.Lathe).Count); i++) // die übrigen Programme zeigt GunMachinesLook
        {
            int before = MachineTools.View(MachineTool.Lathe, s.Client.Displays[lathe]).Job;
            s.Client.UseBlock(lathe, sneak: true);
            await Until(() => MachineTools.View(MachineTool.Lathe, s.Client.Displays[lathe]).Job != before, 3, "nächstes Programm");
            await ToolNear(s, MachineTool.Lathe, $"wm_41_tafel_{i}", (-0.1, 0.75, 1.5), (-0.17, 0.25, 0.3), 34);
        }

        // Volle Ablage und viele Späne
        foreach (var (tool, at) in _tools)
        {
            var job = Machining.For(tool)[0];
            server.SetContainerSettingForTest(at, job.Id, 0);
            server.PutInContainerForTest(at, MachineTools.OutSlot, new ItemStack(job.Output, 24));
            server.PutInContainerForTest(at, MachineTools.SwarfSlot, new ItemStack(Machining.SwarfOf(job.Blank == Recipes.AnyLog ? ItemIds.PigIron : job.Blank), 55));
        }
        await ToolLook(s, Spot(lathe, 0.5, 0, 2.6), Spot(lathe, 0.5, 0.5, 0), 0.8);
        await ToolNear(s, MachineTool.Lathe, "wm_45_drehbank_voll", (1.3, 1.5, 1.5), (0.7, 0.45, 0));
        await ToolNear(s, MachineTool.CasePress, "wm_45_presse_voll", (0.4, 1, 1.5), (0, 0.25, 0.2));
        await ToolNear(s, MachineTool.MillingMachine, "wm_45_fraese_voll", (-0.5, 1.2, 1.5), (0, 0.3, 0.2));
        await ToolNear(s, MachineTool.MachiningCenter, "wm_45_zentrum_voll", (0.9, 1, 1.9), (0.5, 0.35, 0.3));

        // Fenster
        async Task Window(MachineTool tool, int program, string name)
        {
            var at = _tools[tool];
            ToolLoad(s, tool, program, 3);
            await ToolLook(s, Spot(at, (MachineTools.Wide(tool) - 1) / 2.0, 0, 2.2), Spot(at, 0.2, 0.9, 0), 0.3);
            await Until(() => s.MachineToolView.PoseAt(at) is { Works: true, Progress: > 0.3 }, 12, name + " arbeitet");
            s.Client.UseBlock(at);
            await Until(() => s.InventoryScreen.IsOpen && s.Client.Container is { } c && c.Pos == at, 4, "Fenster: " + name);
            await Seconds(0.9);
            Note($"{name}: {s.Client.Container!.Info.Replace("\n", " / ")}");
            Shot($"wm_50_fenster_{name}");
        }
        server.SetSlotForTest("Probe", 3, new ItemStack(steel, 6));
        await Window(MachineTool.MillingMachine, 22, "fraesmaschine");
        s.Client.ContainerSetting(SettingKey.MachineProgram, 20);
        await Until(() => s.Client.Container is { Setting: 20 }, 3, "Zahnräder gewählt");
        await Seconds(0.5);
        Shot("wm_51_fenster_zahnrad");
        s.SetInventoryOpen(false);
        await Seconds(0.3);
        await Window(MachineTool.MachiningCenter, 30, "fertigungszentrum");
        s.Client.ContainerSetting(SettingKey.MachineProgram, 11);
        await Seconds(0.4);
        if (s.Client.Container is not { Setting: 30 }) Fail("Das Fertigungszentrum nimmt ein Pressprogramm an");
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");

        // Nacht: die Lampen von Fräsmaschine und Fertigungszentrum
        s.Client.SendChat("/zeit 23");
        ToolLoad(s, MachineTool.Lathe, 2, 4);
        ToolLoad(s, MachineTool.CasePress, 11, 6);
        ToolLoad(s, MachineTool.MillingMachine, 23, 4);
        ToolLoad(s, MachineTool.MachiningCenter, 30, 4);
        await ToolLook(s, Spot(o, 11.5, 0, 4.6), Spot(o, 12, 0.9, 0), 2.5);
        Shot("wm_60_nacht");
        await ToolNear(s, MachineTool.MachiningCenter, "wm_61_nacht_zentrum", (0.5, 1.4, 1.9), (0.35, 1.0, 0), 40);
        await ToolNear(s, MachineTool.MillingMachine, "wm_61_nacht_fraese", (-0.35, 1.7, 1.45), (0, 1.0, 0));
        s.Client.SendChat("/zeit 10");
        await Seconds(0.5);

        // ohne Welle bleibt alles stehen
        ToolLoad(s, MachineTool.Lathe, 1, 2);
        await ToolLook(s, Spot(lathe, 0.5, 0, 2.2), Spot(lathe, 0.5, 0.6, 0), 0.2);
        await ToolAt(s, MachineTool.Lathe, 0.3);
        server.SetBlocks((lathe.Offset(-1, 0, 0), BlockIds.Air));
        await Until(() => server.PowerAt(lathe).Ratio == 0 && s.MachineToolView.PoseAt(lathe) is { Works: false }, 4, "ohne Welle");
        await Seconds(2.6); // das Spiel sieht erst nach einer halben Sekunde wieder nach, wie schnell sich Wellen drehen
        var held = s.MachineToolView.PoseAt(lathe)!.Value;
        await Seconds(0.8);
        var later = s.MachineToolView.PoseAt(lathe)!.Value;
        if (held.Progress != later.Progress || held.Pose.Spin != later.Pose.Spin) Fail($"Ohne Welle dreht sich das Werkstück weiter: {held} → {later}, Welle {s.RotorView.SpeedAt(lathe)}");
        Note("Blickziel ohne Welle: " + s.Hud.LookAtText.Replace("\n", " / "));
        Shot("wm_62_ohne_welle");
    }

    // ---------------- Gegenstände und Lexikon ----------------

    private async Task MachineToolsThings(GameSession s)
    {
        var server = s.Server!;
        await ToolHall(s);
        var o = _toolYard;
        ushort[] parts = [ItemIds.SteelRod, ItemIds.BrassIngot, ItemIds.BrassSheet, ItemIds.Screws, ItemIds.PrecisionPart];
        ushort[] swarf = [.. MachiningItems.Swarfs.Select(x => x.Swarf)], blocks = [BlockIds.Lathe, BlockIds.CasePress, BlockIds.MillingMachine, BlockIds.MachiningCenter];
        foreach (ushort id in (ushort[])[.. parts, ItemIds.SwarfSteel, .. blocks])
        {
            await HandTo(s, 0, new ItemStack(id, 1));
            await ToolLook(s, Spot(o, 7, 0, 5), Spot(o, 7, 1.4, 9), 0.8);
            Shot($"wm_70_hand_{ItemRegistry.Get(id).Key}");
        }
        server.ClearInventoryForTest("Probe");
        var ground = o.Offset(7, 0, 6);
        ushort[] lying = [.. parts, .. swarf];
        for (int i = 0; i < lying.Length; i++) server.DropItemForTest(Spot(ground, i % 6 * 0.7 - 1.75, 0.3, i / 6 * -0.9), new ItemStack(lying[i], 1));
        for (int i = 0; i < 2; i++)
        {
            await ToolLook(s, Spot(ground, 0, 0, 3.4), Spot(ground, 0, 0.1, -0.4), 0.4);
            await Closeup(s, () => (s.Renderer.ToLocal(Spot(ground, 0, 1.5, 1.7)), s.Renderer.ToLocal(Spot(ground, 0, 0.1, -0.45))), $"wm_71_boden_{i}", 60);
        }
        var room = Room(s);
        for (int i = 0; i < lying.Length; i++) server.SetSlotForTest("Probe", room[i], new ItemStack(lying[i], Math.Min(12, ItemRegistry.MaxStack(lying[i]))));
        for (int i = 0; i < blocks.Length; i++) server.SetSlotForTest("Probe", room[20 + i], new ItemStack(blocks[i], 1));
        await Seconds(0.5);
        s.SetInventoryOpen(true);
        await Seconds(0.8);
        Shot("wm_72_rucksack");
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        await Seconds(0.3);

        foreach (string page in (string[])["genau", "drehbank", "huelsenpresse", "fraesmaschine", "fertigungszentrum"])
        {
            s.OpenLexicon("guide:" + page);
            await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:" + page, 3, "Lexikon: " + page);
            await Seconds(0.5);
            Shot($"wm_80_lexikon_{page}_0");
            if (s.LexiconScreen.Overflow() is { } over) Fail($"Lexikon {page}: {over}");
            for (int n = 1; n <= 4 && s.LexiconScreen.ScrollForProbe(620); n++)
            {
                await Seconds(0.3);
                Shot($"wm_80_lexikon_{page}_{n}");
            }
            s.CloseLexicon();
        }
        foreach (ushort id in (ushort[])[ItemIds.PrecisionPart, ItemIds.Screws, BlockIds.MachiningCenter])
        {
            s.OpenLexicon($"item:{id}");
            await Seconds(0.8);
            Shot($"wm_82_lexikon_{ItemRegistry.Get(id).Key}");
            s.CloseLexicon();
        }
        await Seconds(0.3);
    }
}
