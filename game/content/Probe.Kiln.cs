using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Paket Kiln: <c>KilnWheel</c> Töpferscheiben, der Ton in allen Stufen und eine Runde mit echter Maus, <c>KilnGlass</c> Glashütte, jeder Handgriff in der Hand und ein Stück von vorn bis
/// hinten, <c>KilnThings</c> Symbole, Hand, Boden und aufgestellte Gefäße, <c>KilnBook</c> Lexikon und Fenster in kleinen Fenstern und mit größerer Oberfläche.
/// </summary>
public partial class Probe
{
    private async Task KilnHeld(GameSession s, ItemStack stack)
    {
        s.Server!.ClearInventoryForTest("Probe");
        s.Server.SetSlotForTest("Probe", 0, stack);
        await Until(() => s.Client.Inventory[0] is var now && now.Id == stack.Id && now.Extra == stack.Extra && now.Hue == stack.Hue, 4, "im Fach: " + stack.Id);
        s.Client.SelectSlot(0);
        await Seconds(0.3);
    }

    private async Task KilnWheel(GameSession s)
    {
        var server = s.Server!;
        var (cx, y, cz) = await FurnishRoom(s, 48, 11, 4);
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        KilnPart[] parts = [KilnPart.BronzeWheel, KilnPart.IronWheel, KilnPart.BeltWheel, KilnPart.MotorWheel];
        for (int i = 0; i < 4; i++) server.BuildKilnForTest(At(i * 2 - 3), parts[i], 0);
        await ClutterSet(s, [(At(0), BlockIds.Axle), (At(-10), BlockIds.Air)], "Welle");
        await HouseWaits(() => parts.Select((_, i) => s.Client.World.GetBlock(At(i * 2 - 3))).All(KilnIds.IsWheel), "Die Scheiben stehen nicht");
        await FurnishShot(s, Eye(0.5, 1.9, 4.4), Eye(0.5, 0.5, 0.5), "scheiben_leer", 70);
        for (int i = 0; i < 4; i++)
        {
            await FurnishShot(s, Eye(i * 2 - 3 + 1.5, 1.5, 1.9), Eye(i * 2 - 2.5, 0.45, 0.5), $"scheibe_{parts[i]}", 45);
            await FurnishShot(s, Eye(i * 2 - 3 - 0.5, 1.1, 1.7), Eye(i * 2 - 2.5, 0.4, 0.5), $"scheibe_{parts[i]}_links", 45);
        }

        // jede Form wächst in acht Stufen, vier Scheiben nebeneinander
        (WheelPhase Phase, double Progress)[] stages = [(WheelPhase.Center, 0), (WheelPhase.Center, 1), (WheelPhase.Open, 0.5), (WheelPhase.Open, 1), (WheelPhase.Pull, 0.3), (WheelPhase.Pull, 0.6), (WheelPhase.Pull, 1), (WheelPhase.Done, 1)];
        WorkKind[] clays = [WorkKind.Clay, WorkKind.RedClay, WorkKind.Clay, WorkKind.FireClay];
        for (int form = 0; form < PotteryWheel.Forms.Length; form++)
        {
            var clay = clays[form % clays.Length];
            if (!PotteryWheel.Takes(PotteryWheel.Forms[form], clay)) clay = WorkKind.Clay;
            for (int half = 0; half < 2; half++)
            {
                for (int i = 0; i < 4; i++)
                {
                    var (phase, progress) = stages[half * 4 + i];
                    server.SetWheelForTest(At(i * 2 - 3), form, phase, progress, 0, clay);
                }
                await Seconds(0.3);
                await FurnishShot(s, Eye(0.5, 1.75, 3.9), Eye(0.5, 0.95, 0.5), $"ton_{form:00}_{half}", 68, 0.4);
            }
        }
        for (int form = 0; form < PotteryWheel.Forms.Length; form += 4)
        {
            for (int i = 0; i < 4 && form + i < PotteryWheel.Forms.Length; i++) server.SetWheelForTest(At(i * 2 - 3), form + i, WheelPhase.Done, 1, 0, WorkKind.Clay);
            await Seconds(0.3);
            for (int i = 0; i < 4 && form + i < PotteryWheel.Forms.Length; i++) await FurnishShot(s, Eye(i * 2 - 2.5, 1.5, 1.7), Eye(i * 2 - 2.5, 0.95, 0.5), $"fertig_{form + i:00}", 42, 0.2);
        }

        // eine Runde mit der Maus: Fenster, drehen, folgen, abnehmen
        int vase = PotteryWheel.FormOf(KilnIds.RawWare(WareForm.BellyVase));
        var wheel = At(-1);
        await ClutterSet(s, [(wheel, BlockIds.Air), (At(-3), BlockIds.Air), (At(1), BlockIds.Air)], "Abgeräumt");
        server.BuildKilnForTest(wheel, KilnPart.IronWheel, 0);
        server.BuildKilnForTest(At(-3), KilnPart.BronzeWheel, 0);
        server.BuildKilnForTest(At(1), KilnPart.BeltWheel, 0);
        await HouseWaits(() => KilnIds.IsWheel(s.Client.World.GetBlock(wheel)) && s.Client.Displays.GetValueOrDefault(wheel) is not { Length: > 1 }, "Die Scheibe steht nicht leer da");
        await Seconds(0.5);
        await KilnHeld(s, new ItemStack(Workpieces.Material(WorkKind.Clay), 40));
        await RuinsStand(s, Eye(-0.5, 0.01, 1.9));
        s.Hud.Visible = true;
        Face(s, Eye(-0.5, 0.75, 0.5));
        await Seconds(0.5);
        Shot("infofeld_leer");
        await Click(s);
        if (!s.KilnWindow.IsOpen) { Fail("Das Fenster der Formen geht nicht auf"); return; }
        await Seconds(0.6);
        Shot("fenster_formen");
        await InAllSizes("fenster_formen", () => null);
        s.KilnWindow.Choose(vase);
        await HouseWaits(() => PotteryWheel.View(s.Client.Displays.GetValueOrDefault(wheel)) is { } v && v.Form == vase, "Der Ton kam nicht auf die Scheibe");
        await Seconds(0.3);
        Shot("infofeld_ton");
        await KilnThrow(s, wheel, vase, true);
        if (PotteryWheel.View(s.Client.Displays.GetValueOrDefault(wheel)) is not { Phase: WheelPhase.Done }) { Fail("Die Vase wurde nicht fertig"); return; }
        await Seconds(0.8);
        Shot("fertig_auf_der_scheibe");
        await Click(s);
        await HouseWaits(() => s.Client.Inventory.CountOf(KilnIds.RawWare(WareForm.BellyVase)) == 1, "Die Vase kam nicht ins Gepäck");

        // daneben gesehen: es eiert
        Face(s, Eye(-0.5, 0.75, 0.5));
        await Seconds(0.2);
        await Click(s);
        if (s.KilnWindow.IsOpen) s.KilnWindow.Choose(vase);
        await HouseWaits(() => PotteryWheel.View(s.Client.Displays.GetValueOrDefault(wheel)) is not null, "Zweiter Ton kam nicht auf die Scheibe");
        server.SetWheelForTest(wheel, vase, WheelPhase.Pull, 0.7, 0.8);
        await Seconds(0.2);
        Face(s, Eye(-0.5, 0.9, 0.5));
        GunMouse(MouseButton.Right, true);
        await Seconds(0.25);
        Shot("eiert");
        GunMouse(MouseButton.Right, false);

        // Riemen an der Welle: dreht von selbst
        await ClutterSet(s, [(At(0), Facings.Make(BlockIds.ElectricMotor, 1))], "Motor an der Welle");
        await HousePower(s, [At(0, 0, 1)]);
        await RuinsWait(() => s.Kilns.PaceAt(At(1)) > 1, 10);
        Note($"Riemenscheibe dreht mit {s.Kilns.PaceAt(At(1)):0.00} Umdrehungen je Sekunde");
        await FurnishShot(s, Eye(1.9, 1.5, 2.4), Eye(1.1, 0.5, 0.5), "riemen_an_der_welle", 55);
        s.Hud.Visible = true;
    }

    /// <summary>Das Stück auf der Scheibe mit gehaltener Maustaste fertig drehen, der Blick folgt dem Ring.</summary>
    private async Task KilnThrow(GameSession s, BlockPos wheel, int vase, bool shoot)
    {
        var server = s.Server!;
        GunMouse(MouseButton.Right, true);
        var shots = new Queue<double>([0.04, 0.5, 0.96, 1.5, 2.1, 2.5, 2.9]);
        double began = Time.GetTicksMsec();
        double noted = 0;
        while (PotteryWheel.View(s.Client.Displays.GetValueOrDefault(wheel)) is { Phase: not WheelPhase.Done } v && Time.GetTicksMsec() - began < 60000)
        {
            var target = PotteryWheel.Target(PotteryWheel.Forms[v.Form], v.Phase, v.Progress, s.Player.Body.Eye - new Vec3d(wheel.X, wheel.Y, wheel.Z));
            Face(s, target + new Vec3d(wheel.X, wheel.Y, wheel.Z));
            double at = (int)v.Phase + v.Progress;
            if (v.Wobble > 0.05 && Time.GetTicksMsec() - noted > 400)
            {
                noted = Time.GetTicksMsec();
                Note($"  {(noted - began) / 1000:0.0} s: {at:0.00}, eiert {v.Wobble:0.00}, {1 / Math.Max(0.001, GetProcessDeltaTime()):0} Bilder je Sekunde, im Griff {s.Player.GrindingAt}, Server {server.WheelForTest(wheel)}, Blick {s.Player.Target?.Block}");
            }
            if (shoot && shots.Count > 0 && at >= shots.Peek())
            {
                await Seconds(0.02);
                Shot($"drehen_{shots.Dequeue():0.0}");
            }
            await Seconds(0.02);
        }
        Note($"Vase auf der Eisenscheibe in {(Time.GetTicksMsec() - began) / 1000.0:0.0} s, vorgesehen {PotteryWheel.Seconds(vase) / PotteryWheel.Pace(KilnPart.IronWheel).Speed:0.0} s");
        GunMouse(MouseButton.Right, false);
    }

    /// <summary>Acht Vasen hintereinander: dauert es jedes Mal so lange wie vorgesehen?</summary>
    private async Task KilnRounds(GameSession s)
    {
        var (cx, y, cz) = await FurnishRoom(s, 48, 5, 3);
        var wheel = new BlockPos(cx, y, cz);
        s.Server!.BuildKilnForTest(wheel, KilnPart.IronWheel, 0);
        await HouseWaits(() => KilnIds.IsWheel(s.Client.World.GetBlock(wheel)), "Die Scheibe steht nicht");
        await RuinsStand(s, new Vec3d(cx + 0.5, y + 0.01, cz + 1.9));
        await KilnHeld(s, ItemStack.Empty);
        int vase = PotteryWheel.FormOf(KilnIds.RawWare(WareForm.BellyVase));
        for (int i = 0; i < 8; i++)
        {
            s.Server.SetWheelForTest(wheel, vase, WheelPhase.Center, 0);
            await HouseWaits(() => PotteryWheel.View(s.Client.Displays.GetValueOrDefault(wheel)) is { Phase: WheelPhase.Center }, "Kein Ton auf der Scheibe");
            await KilnThrow(s, wheel, vase, false);
        }
    }

    private async Task Click(GameSession s)
    {
        GunMouse(MouseButton.Right, true);
        await Seconds(0.12);
        GunMouse(MouseButton.Right, false);
        await Seconds(0.35);
    }

    private async Task KilnGlass(GameSession s)
    {
        var server = s.Server!;
        var (cx, y, cz) = await FurnishRoom(s, 80, 8, 4);
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        BlockPos furnace = At(-3), marver = At(0), lehr = At(3), cold = At(-6), coldLehr = At(6);
        server.BuildKilnForTest(furnace, KilnPart.GlassFurnace, 0);
        server.BuildKilnForTest(cold, KilnPart.GlassFurnace, 0);
        server.BuildKilnForTest(marver, KilnPart.Marver, 0);
        server.BuildKilnForTest(lehr, KilnPart.Lehr, 0);
        server.BuildKilnForTest(coldLehr, KilnPart.Lehr, 0);
        await ClutterSet(s, [.. Enumerable.Range(0, 10).Select(i => (At(i - 5, 0, 3), (ushort)(KilnIds.MoldFirst + i)))], "Blasformen");
        await HouseWaits(() => KilnIds.IsLehr(s.Client.World.GetBlock(coldLehr)) && KilnIds.IsTop(s.Client.World.GetBlock(furnace.Offset(0, 1, 0))), "Die Glashütte steht nicht");
        await FurnishShot(s, Eye(0.5, 2.7, 7.4), Eye(0.5, 0.8, 0), "huette_kalt", 72);
        server.SetKilnForTest(cold, 900, 0, 0, true, new ItemStack(ItemIds.Charcoal, 8), new ItemStack(ItemIds.GlassBatch, 12));
        server.SetKilnForTest(furnace, 1300, 20, 0, true, new ItemStack(ItemIds.Charcoal, 32));
        server.SetKilnForTest(lehr, 500, 0, 0, true, new ItemStack(ItemIds.Charcoal, 32), KilnIds.Piece(BlownForm.Bottle, 3) with { Data = 60 }, KilnIds.Piece(BlownForm.Jug, 0) with { Data = 30 }, KilnIds.Piece(BlownForm.Ball, 5) with { Data = 20 });
        server.SetKilnForTest(marver, 0, 0, 0, false, new ItemStack(ToolItems.ShearsOf(ToolItems.ToolMetals[0]), 1));
        await HouseWaits(() => KilnIds.IsLit(s.Client.World.GetBlock(furnace)) && KilnIds.IsLit(s.Client.World.GetBlock(lehr)), "Die Öfen brennen nicht");
        await FurnishShot(s, Eye(0.5, 2.7, 7.4), Eye(0.5, 0.8, 0), "huette_brennt", 72);
        foreach (var (name, x) in new[] { ("ofen_kalt_gemenge", -6), ("ofen", -3), ("kuehlofen", 3), ("kuehlofen_kalt", 6) })
        {
            bool tall = name.StartsWith("ofen");
            await FurnishShot(s, Eye(x + 0.9, tall ? 1.9 : 1.3, 2.4), Eye(x + 0.5, tall ? 0.95 : 0.5, 0.5), "nah_" + name, 50);
            await FurnishShot(s, Eye(x + 0.5, tall ? 1.55 : 0.85, 1.7), Eye(x + 0.5, tall ? 1.3 : 0.5, 0.5), "loch_" + name, 42);
        }
        await FurnishShot(s, Eye(1.2, 1.7, 1.9), Eye(0.5, 0.7, 0.5), "nah_platte", 48);
        await FurnishShot(s, Eye(-2.5, 1.2, 5.1), Eye(-2.5, 0.25, 3.5), "formen_holz", 55);
        await FurnishShot(s, Eye(2.5, 1.2, 5.1), Eye(2.5, 0.25, 3.5), "formen_eisen", 55);
        server.SetKilnForTest(furnace, 1300, 20, 6, true, new ItemStack(ItemIds.Charcoal, 32));
        await FurnishShot(s, Eye(-2.5, 1.55, 1.7), Eye(-2.5, 1.3, 0.5), "loch_ofen_gefaerbt", 42, 1);
        server.SetKilnForTest(furnace, 1300, 20, 0, true, new ItemStack(ItemIds.Charcoal, 32));

        // die Pfeife in Ruhe, in jedem Schritt von Flasche und Krug
        s.Hud.Visible = true;
        await RuinsStand(s, Eye(0.5, 0.01, 7));
        foreach (var form in new[] { BlownForm.Bottle, BlownForm.Jug, BlownForm.Vase })
            for (int step = 0; step <= Glassworks.Way(form).Count; step++)
            {
                if (form != BlownForm.Bottle && step < 2) continue;
                await KilnHeld(s, step == 0 ? Glassworks.Empty(form) : Glassworks.Loaded(form, step, form == BlownForm.Vase ? 6 : 0, step % 3 == 0 ? 760 : 1100));
                Face(s, Eye(0.5, 1.2, 0));
                await Seconds(0.35);
                Shot($"pfeife_{form}_{step}");
            }

        // jeder Handgriff an seinem Platz, je drei Bilder der Bewegung
        foreach (var (step, x, up, pipe) in new (GlassStep, double, double, ItemStack)[]
        {
            (GlassStep.Gather, -2.5, 1.3, Glassworks.Empty(BlownForm.Bottle)), (GlassStep.Marver, 0.5, 0.75, Glassworks.Loaded(BlownForm.Bottle, 1, 0, 1100)), (GlassStep.Blow, 0.5, 2.2, Glassworks.Loaded(BlownForm.Bottle, 2, 0, 1100)),
            (GlassStep.Swing, 0.5, 2.2, Glassworks.Loaded(BlownForm.Vase, 5, 0, 1100)), (GlassStep.Reheat, -2.5, 1.3, Glassworks.Loaded(BlownForm.Bottle, 3, 0, 760)),
            (GlassStep.Shear, 0.5, 0.75, Glassworks.Loaded(BlownForm.Bottle, Glassworks.Way(BlownForm.Bottle).Count - 1, 0, 1100)),
            (GlassStep.Handle, 0.5, 0.75, Glassworks.Loaded(BlownForm.Jug, Glassworks.Way(BlownForm.Jug).Count - 1, 0, 1100)),
            (GlassStep.Done, 3.5, 0.5, Glassworks.Loaded(BlownForm.Bottle, Glassworks.Way(BlownForm.Bottle).Count, 0, 1000)),
        })
        {
            await KilnHeld(s, pipe);
            await RuinsStand(s, Eye(x, 0.01, step is GlassStep.Blow or GlassStep.Swing ? 7 : 2.1));
            Face(s, Eye(x, up, 0.6));
            s.Player.GlassPoseForTest = step;
            for (int i = 0; i < 3; i++)
            {
                await Seconds(i == 0 ? 0.6 : 0.45);
                Shot($"griff_{step}_{i}");
            }
            s.Player.GlassPoseForTest = null;
            await Seconds(0.3);
        }
        await KilnHeld(s, Glassworks.Loaded(BlownForm.Bottle, 4, 0, 1100));
        await RuinsStand(s, Eye(-4.5, 0.01, 4.9));
        Face(s, Eye(-4.5, 0.4, 3.5));
        s.Player.GlassPoseForTest = GlassStep.Mold;
        for (int i = 0; i < 2; i++) { await Seconds(0.6); Shot($"griff_Mold_{i}"); }
        s.Player.GlassPoseForTest = null;

        // ein Trinkglas mit echter Maus von vorn bis hinten
        await KilnHeld(s, Glassworks.Empty(BlownForm.Tumbler));
        server.SetSlotForTest("Probe", 1, new ItemStack(ToolItems.ShearsOf(ToolItems.ToolMetals[0]), 1));
        foreach (var step in Glassworks.Way(BlownForm.Tumbler).Append(GlassStep.Done))
        {
            (double x, double up, double z) = step switch { GlassStep.Gather or GlassStep.Reheat => (-2.5, 1.3, 2.1), GlassStep.Marver or GlassStep.Shear or GlassStep.Handle => (0.5, 0.75, 2.1), GlassStep.Done => (3.5, 0.5, 2.1), _ => (0.5, 2.4, 7.0) };
            var before = s.Client.Inventory[0];
            if (before.Id == KilnIds.LoadedPipe) server.SetSlotForTest("Probe", 0, before with { Data = 1100 });
            await RuinsStand(s, Eye(x, 0.01, z));
            Face(s, Eye(x, up, 0.6));
            await Seconds(0.3);
            before = s.Client.Inventory[0];
            GunMouse(MouseButton.Right, true);
            await Seconds(Glassworks.Seconds(step) * 0.6);
            if (s.Player.GlassWorking != step) Fail($"Trinkglas: {step} läuft nicht, sondern {s.Player.GlassWorking}");
            Shot($"trinkglas_{step}_{Glassworks.Steps(before)}");
            if (!await RuinsWait(() => s.Client.Inventory[0].Id != before.Id || s.Client.Inventory[0].Extra != before.Extra, 6)) Fail($"Trinkglas: {step} wirkt nicht");
            GunMouse(MouseButton.Right, false);
            await Seconds(0.2);
        }
        if (server.KilnForTest(lehr) is not { } oven || !oven.Slots.Any(i => i.Id == KilnIds.Tumbler)) Fail("Das Trinkglas steht nicht im Kühlofen");
        await Seconds(0.5);
        Shot("infofeld_kuehlofen");
        await FurnishShot(s, Eye(3.5, 0.85, 1.7), Eye(3.5, 0.5, 0.5), "loch_kuehlofen_voll", 42);
        s.Hud.Visible = true;
        await KilnHeld(s, new ItemStack(ItemIds.GlassBatch, 8));
        await RuinsStand(s, Eye(-2.5, 0.01, 2.1));
        Face(s, Eye(-2.5, 1.3, 0.6));
        await Seconds(0.5);
        Shot("infofeld_ofen");
    }

    private static List<ItemStack> KilnAll() => [.. ItemCatalog.Listed.Select(d => d.Id).Where(i => KilnIds.Is(i) || KilnIds.IsItem(i)).Select(i => new ItemStack(i, 1)),
        .. Glassworks.Forms.Select((f, n) => KilnIds.Piece(f, 1 + n % (KilnIds.Colors - 1))), new ItemStack(KilnIds.Cullet, 1) { Hue = 4 },
        .. Glassworks.Forms.Select(f => Glassworks.Loaded(f, Glassworks.Way(f).Count, 0, 1050))];

    private async Task KilnThings(GameSession s)
    {
        var server = s.Server!;
        var (cx, y, cz) = await FurnishRoom(s, 112, 11, 4);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        s.Hud.Visible = true;
        static int Place(int i) => i < 10 ? i : i + 4; // dazwischen die Taschenfelder
        var items = KilnAll();
        for (int page = 0; page * 24 < items.Count; page++)
        {
            server.ClearInventoryForTest("Probe");
            var part = items.Skip(page * 24).Take(24).ToList();
            for (int i = 0; i < part.Count; i++) server.SetSlotForTest("Probe", Place(i), part[i]);
            await Until(() => s.Client.Inventory[Place(part.Count - 1)].Id == part[^1].Id, 5, "im Rucksack");
            s.SetInventoryOpen(true);
            await Seconds(1.2);
            Shot($"symbole_{page}");
            s.SetInventoryOpen(false);
            await Seconds(0.3);
        }
        foreach (var stack in items.Where(i => i.Id != KilnIds.LoadedPipe && !(KilnIds.IsWare(i.Id) && KilnIds.WareHue(i.Id) > 0) && !(KilnIds.IsGlassVase(i.Id) && KilnIds.ColorOf(i) > 1)).DistinctBy(i => i.Id))
        {
            await KilnHeld(s, stack);
            await Seconds(0.3);
            Shot($"hand_{ItemRegistry.Get(stack.Id).Key}");
        }
        server.ClearInventoryForTest("Probe");
        for (int i = 0; i < items.Count; i++) server.DropItemForTest(Eye(-5 + i % 11 * 1.0, 0.5, 1 + i / 11 * 1.0), items[i]);
        await Seconds(1.5);
        await FurnishShot(s, Eye(0, 4.6, 9), Eye(0, 0, 3), "am_boden", 62);
        await FurnishShot(s, Eye(-3, 1.8, 4.6), Eye(-3, 0, 2), "am_boden_links", 60);
        await FurnishShot(s, Eye(3, 1.8, 4.6), Eye(3, 0, 2), "am_boden_rechts", 60);

        // aufgestellt
        var put = new List<(BlockPos, ushort)>();
        for (int f = 0; f < KilnIds.WareForms; f++) for (int h = 0; h < 4; h++) put.Add((new BlockPos(cx - 9 + f * 2, y, cz + h * 2), KilnIds.Ware((WareForm)f, h * 3 % Clays.Hues)));
        for (int c = 0; c < KilnIds.Colors; c++) put.Add((new BlockPos(cx + 2 + c % 6, y, cz + c / 6 * 2), (ushort)(KilnIds.VaseFirst + c)));
        await ClutterSet(s, put, "Gefäße");
        await FurnishShot(s, Eye(-4.5, 2.6, 9.2), Eye(-4.5, 0.2, 2.5), "gefaesse", 62);
        for (int f = 0; f < KilnIds.WareForms; f++) await FurnishShot(s, Eye(-8.5 + f * 2, 0.9, 1.9), Eye(-8.5 + f * 2, 0.35, 0.5), $"gefaess_{(WareForm)f}", 42, 0.3);
        await FurnishShot(s, Eye(5, 1.5, 4.4), Eye(5, 0.3, 1), "glasvasen", 60);
        await FurnishShot(s, Eye(2.5, 0.8, 1.7), Eye(2.5, 0.3, 0.5), "glasvase_nah", 42);
    }

    private async Task KilnBook(GameSession s)
    {
        foreach (var page in new KilnPack().Pages().Select(l => l.Id))
        {
            s.OpenLexicon(page);
            await Seconds(0.8);
            await InAllSizes("lexikon_" + page.Replace(':', '_'), () => null);
        }
        s.CloseLexicon();
        await KilnHeld(s, Glassworks.Empty(BlownForm.Bottle));
        s.Player.Body.Pitch = 0.6;
        await Seconds(0.4);
        Shot("hinweis_pfeife");
        s.OpenPipeForms();
        await Seconds(0.5);
        if (!s.KilnWindow.IsOpen) Fail("Das Fenster der Pfeife geht nicht auf");
        await InAllSizes("fenster_pfeife", () => null);
        s.KilnWindow.Choose((int)BlownForm.Ball);
        await HouseWaits(() => Glassworks.FormOf(s.Client.Inventory[0]) == BlownForm.Ball, "Die Wahl an der Pfeife kam nicht an");
    }
}
