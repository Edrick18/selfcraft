using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Klopfen von Hand mit wirklich gehaltener Maustaste: Es geht immer voran, ob man auf die fertige Mitte, auf den Rand oder neben den Stein schaut, und
/// auch, nachdem das Fenster seine Größe oder den Fokus gewechselt hat oder ein anderes Fenster darüber offen war.
/// </summary>
public partial class Probe
{
    private async Task HoldKnapLook(GameSession s)
    {
        var server = s.Server!;
        bool auto = s.Player.KnapAuto;
        s.Player.KnapAuto = false; // so ist es, wenn man die Einstellungen nie offen hatte
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/zeit 11");
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        BlockPos ground = P(0, -1, -2), spot = P(0, 0, -2);
        server.SetBlocks([.. from x in Enumerable.Range(-4, 9) from z in Enumerable.Range(-6, 9) from y in Enumerable.Range(-1, 5) select (P(x, y, z), y < 0 ? Soil.Grass(2) : BlockIds.Air)]);
        await Until(() => Soil.IsGrass(s.Client.World.GetBlock(ground)) && s.Client.World.GetBlock(spot) == BlockIds.Air, 5, "die Wiese steht");
        var form = Workpieces.Making(ItemRegistry.Head(FlintHead.Blade)).Single();
        const int n = Workpieces.Size;

        Workpiece? Stone() => s.Client.Workpieces.GetValueOrDefault(spot);
        int Waste() => Stone()?.Wrong() ?? 0;
        int Blades() => s.Client.Inventory.CountOf(form.Output.Id);

        // Zwei Feuersteine: Einer liegt am Boden, mit dem anderen wird geschlagen
        async Task Lay()
        {
            await HandTo(s, 0, new ItemStack(ItemIds.Flint, 2));
            LookFrom(s, Spot(feet, 0, 0, -0.4), new Vec3d(spot.X + 0.5, spot.Y, spot.Z + 0.5));
            await Seconds(0.2);
            RightMouse(true);
            await Seconds(0.1);
            RightMouse(false);
            await Until(() => s.WorkScreen.IsOpen && Stone() is not null, 3, "Stein liegt, Bilder offen");
            s.WorkScreen.Choose(form.Id);
            await Until(() => Stone()?.Recipe == form.Id && !s.WorkScreen.IsOpen, 3, "Klinge gewählt");
            await Seconds(0.3);
        }
        async Task Look(int x, int y)
        {
            await AimAt(s, spot, x + 0.5, Stone() is { } w && w.At(x, y, 0) ? Models.WorkTop(w, x, y, 0) : 0, y + 0.5);
        }
        // Die Taste ist unten: Kommt das Stück in dieser Zeit voran?
        async Task Goes(string when, double seconds = 1.5)
        {
            int was = Waste(), have = Blades();
            await Seconds(seconds);
            Note($"  {when}: {was} → {Waste()} Würfel zu viel in {seconds:0.0} s, Blick auf {s.Player.WorkTarget?.ToString() ?? "nichts"}");
            if (Waste() >= was && Blades() == have) Fail($"Halten kommt nicht voran: {when}");
        }
        async Task Stands(string when, double seconds = 1)
        {
            await Seconds(0.3); // der letzte Schlag ist noch unterwegs
            int was = Waste();
            await Seconds(seconds);
            if (Waste() != was) Fail($"{when} wird weitergeschlagen ({was} → {Waste()})");
        }
        async Task Finish(string what, Stopwatch watch)
        {
            await Until(() => Stone() is null, 40, $"{what}: Klinge fertig");
            Note($"{what}: fertig nach {watch.Elapsed.TotalSeconds:0.0} s");
            await Seconds(1.5); // weiter gehalten: Der Boden darunter bleibt
            bool whole = Soil.IsGrass(s.Client.World.GetBlock(ground));
            LeftButton(false);
            await Seconds(0.3);
            if (!whole) Fail($"{what}: Die gehaltene Taste hat den Boden weggegraben");
            await Until(() => Blades() + server.LooseItemCount(form.Output.Id) > 0, 3, $"{what}: Klinge da");
            server.ClearInventoryForTest("Probe");
            await Until(() => Blades() == 0, 3, "Gepäck leer");
        }

        var cells = Enumerable.Range(0, n * n).Select(i => (X: i % n, Y: i / n)).ToList();
        var shape = cells.Where(c => form.At(c.X, c.Y, 0)).ToList();
        double mx = shape.Average(c => c.X), my = shape.Average(c => c.Y);
        var middle = shape.MinBy(c => (c.X - mx) * (c.X - mx) + (c.Y - my) * (c.Y - my));

        // ---------------- Mitte, Rand, daneben: die Maus bewegt sich nicht ----------------
        foreach (string where in (string[])["mitte", "rand", "daneben"])
        {
            await Lay();
            var stone = Stone()!;
            var at = where switch
            {
                "mitte" => middle,
                "rand" => cells.Where(c => stone.At(c.X, c.Y, 0) && !form.At(c.X, c.Y, 0)).MaxBy(c => c.Y),
                _ => cells.First(c => !stone.At(c.X, c.Y, 0)),
            };
            await Look(at.X, at.Y);
            var seen = s.Player.WorkTarget;
            bool waste = AutoWork.AimsAtWaste(stone, seen);
            Note($"Blick auf {where}: {seen?.ToString() ?? "nichts"}{(waste ? ", dort muss noch etwas weg" : "")}");
            if (!s.Player.AimingAtWork(out _)) Fail($"{where}: Der Blick trifft das Werkstück nicht");
            if (waste != (where == "rand")) Fail($"{where}: Der Blick liegt falsch ({seen})");
            Shot($"halten_{where}_1_vorher");
            var watch = Stopwatch.StartNew();
            LeftButton(true);
            await Goes(where);
            Shot($"halten_{where}_2_mittendrin");
            await Finish(where, watch);
        }

        // ---------------- Fenstergröße: vorher, währenddessen, danach ----------------
        var window = GetWindow();
        var whole = window.Size;
        await Lay();
        await Look(middle.X, middle.Y);
        var clock = Stopwatch.StartNew();
        LeftButton(true);
        await Goes("vor dem Größenwechsel", 1.2);
        window.Size = new Vector2I(1280, 720);
        await Goes("1280 × 720, ohne loszulassen", 1.2);
        Shot("halten_groesse_1280");
        LeftButton(false);
        await Stands("Losgelassen");
        window.Size = new Vector2I(1920, 1080);
        await Seconds(0.5);
        LeftButton(true);
        await Goes("1920 × 1080, neu gedrückt", 1.2);
        Shot("halten_groesse_1920");
        window.Size = whole;
        await Finish("Größenwechsel", clock);

        // ---------------- Fokus verloren: Godot lässt dabei alle Tasten los ----------------
        await Lay();
        await Look(middle.X, middle.Y);
        clock.Restart();
        LeftButton(true);
        await Goes("vor dem Fokuswechsel", 1.2);
        GetTree().Root.PropagateNotification((int)NotificationApplicationFocusOut);
        LeftButton(false);
        await Stands("Ohne Fokus");
        GetTree().Root.PropagateNotification((int)NotificationApplicationFocusIn);
        LeftButton(true);
        await Goes("Fokus zurück, neu gedrückt", 1.2);
        await Finish("Fokuswechsel", clock);

        // ---------------- Ein Fenster darüber auf und wieder zu, die Taste bleibt unten ----------------
        await Lay();
        await Look(middle.X, middle.Y);
        clock.Restart();
        LeftButton(true);
        await Goes("vor dem Gepäck", 0.9);
        foreach (var (name, open) in new (string, Action<bool>)[] { ("Gepäck", s.SetInventoryOpen), ("Pause", s.SetPaused) })
        {
            open(true);
            await Stands($"Bei offenem Fenster ({name})", 0.8);
            open(false);
            await Goes($"{name} wieder zu, Taste noch unten", 0.9);
        }
        await Finish("Fenster auf und zu", clock);

        s.Player.KnapAuto = auto;
        server.ClearInventoryForTest("Probe");
        WearPacks(s);
        await Seconds(0.5);
    }
}
