using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Menü der Modi an Ton, Stein und Amboss (Taste F), Tonformen in der markierten Schicht und Ton von selbst, alles mit echten Tasten.</summary>
public partial class Probe
{
    private async Task WorkMenuLook(GameSession s)
    {
        var server = s.Server!;
        server.ClearInventoryForTest("Probe");
        server.ClearLyingForTest();
        s.Client.SendChat("/zeit 11");
        s.Client.SendChat("/wetter klar");
        var feet = s.Player.Body.Position.ToBlockPos();
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        BlockPos spot = P(-1, 0, -2), ground = P(-1, -1, -2), anvil = P(2, 0, -2);
        server.SetBlocks([.. Enumerable.Range(-4, 10).SelectMany(x => Enumerable.Range(-6, 9).SelectMany(z =>
            Enumerable.Range(0, 4).Select(y => (P(x, y, z), BlockIds.Air)).Append((P(x, -1, z), Soil.Grass(2))))),
            (anvil, BlockIds.AnvilSouth)]);
        await Until(() => s.Client.World.GetBlock(anvil) == BlockIds.AnvilSouth && Soil.IsGrass(s.Client.World.GetBlock(ground)), 4, "Bühne steht");
        (GameSettings.AutoClay, s.Player.KnapAuto, s.Player.SmithMode) = (false, false, SmithMode.Hit);
        s.Player.ClayMode = WorkMode.ClayOne;
        var window = GetWindow();
        var whole = window.Size;
        Workpiece? Piece() => s.Client.Workpieces.GetValueOrDefault(spot);
        int Balls() => s.Client.Inventory.CountOf(ItemIds.ClayBall) + s.Client.Inventory.CountOf(ItemIds.RedClayBall);
        void Stand() => LookFrom(s, new Vec3d(spot.X + 0.5, feet.Y, spot.Z + 1.7), new Vec3d(spot.X + 0.5, spot.Y + 0.1, spot.Z + 0.5));

        async Task Lay(ushort ball, int count, ushort output)
        {
            await HandTo(s, 0, new ItemStack(ball, count));
            Stand();
            await Seconds(0.2);
            s.Client.UseBlock(ground);
            await Until(() => s.WorkScreen.IsOpen && Piece() is not null, 3, "Ton liegt, Vorlagen offen");
            s.WorkScreen.Choose(Workpieces.For(Piece()!.Kind).First(r => r.Output.Id == output).Id);
            await Until(() => Piece() is { Recipe: >= 0 } && !s.WorkScreen.IsOpen, 3, "Vorlage gewählt");
            await Seconds(0.3);
        }

        // Das erste Öffnen: So lange stockt das Bild, bis das Fenster steht
        async Task FirstOpen()
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Key.F, Keycode = Key.F, Pressed = true });
            Input.FlushBufferedEvents();
            double built = watch.Elapsed.TotalMilliseconds;
            bool open = s.WorkModeMenu.IsOpen;
            watch.Restart();
            await Frame();
            await Frame();
            Note($"Erstes Öffnen am Ton: {built:0.0} ms bis das Menü gebaut ist, die zwei Bilder danach zusammen {watch.Elapsed.TotalMilliseconds:0.0} ms");
            Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Key.F, Keycode = Key.F, Pressed = false });
            if (!open) Fail("F öffnet das Menü nicht sofort");
            if (built > 16) Fail("Das erste Öffnen dauert länger als ein Bild");
            await Tap(Key.Escape);
            await Until(() => !s.WorkModeMenu.IsOpen, 2, "Menü wieder zu");
        }

        async Task Menu(Key key, Func<bool> done, string what, string? shot = null)
        {
            await Tap(Key.F);
            await Until(() => s.WorkModeMenu.IsOpen, 2, what + ": Menü offen");
            if (shot is not null)
                foreach (var size in RuleScreens)
                {
                    window.Size = size;
                    await Seconds(0.5);
                    CheckWindow($"{shot}_{size.X}", s.WorkModeMenu);
                    Shot($"{shot}_{size.X}");
                }
            window.Size = whole;
            await Seconds(0.2);
            await Tap(key);
            await Until(() => !s.WorkModeMenu.IsOpen && done(), 2, what);
            await Seconds(0.15);
        }

        async Task Click(bool right)
        {
            if (right) RightMouse(true); else LeftButton(true);
            await Seconds(0.05);
            if (right) RightMouse(false); else LeftButton(false);
            await Seconds(0.15);
        }

        // ---------------- Schüssel von Hand ----------------
        var bowl = Workpieces.For(WorkKind.Clay).Single(r => r.Output is { Id: ItemIds.RawBowl, Count: 1 });
        await Lay(ItemIds.ClayBall, bowl.Cost + 3, ItemIds.RawBowl);
        int had = Balls();
        await FirstOpen();
        await Menu(Key.Escape, () => s.Player.ClayMode == WorkMode.ClayOne, "Esc ändert nichts", "menue_1_ton");
        await Menu(Key.F, () => s.Player.ClayMode == WorkMode.ClayOne, "F ändert nichts");
        await Menu(Key.E, () => s.Player.ClayMode == WorkMode.ClayOne && !s.InventoryScreen.IsOpen, "E ändert nichts");
        var clock = System.Diagnostics.Stopwatch.StartNew();
        int clicks = 0, layers = 1;
        while (Piece() is { } w && AutoWork.NextStroke(w) is { } next && clicks < 200)
        {
            int before = w.Wrong();
            s.Player.ClayMode = next.Brush switch { 1 => WorkMode.ClayOne, 2 => WorkMode.ClayTwo, _ => WorkMode.ClayThree };
            await AimAt(s, spot, next.X + 0.5, next.Layer + 1, next.Y + 0.5);
            if (s.Player.WorkTarget is not { } at || (at.X, at.Y, at.Layer) != (next.X, next.Y, next.Layer)) Fail($"Blick auf {next} meint {s.Player.WorkTarget}");
            await Click(right: true);
            clicks++;
            await Until(() => Piece() is not { } now || now.Wrong() < before, 2, $"Klick auf {next} setzt Ton");
            if (Piece() is { } on && on.CurrentLayer() >= layers)
            {
                layers = on.CurrentLayer() + 1;
                // Außen an die fertige Wand geschaut: gemeint ist trotzdem die markierte Schicht darüber
                s.Player.ClayMode = WorkMode.ClayOne;
                await AimAt(s, spot, 7.5, layers - 1.5, Enumerable.Range(0, 16).Last(y => bowl.At(7, y, 0)) + 1);
                await Seconds(0.3);
                Note($"Blick an die Wand der fertigen Schicht: {s.Player.WorkTarget}, oben steht „{s.Hud.LookAtText}“");
                if (s.Player.WorkTarget is not { } side || side.Layer != on.CurrentLayer()) Fail("Der Blick an die Wand meint nicht die markierte Schicht");
                Shot("ton_1_hand_an_der_wand");
            }
            if (clicks == 8)
            {
                Stand();
                await Seconds(0.3);
                Shot("ton_2_hand_markierte_schicht");
            }
        }
        await Until(() => s.Client.Inventory.CountOf(ItemIds.RawBowl) == 1, 3, "Schüssel von Hand geformt");
        Note($"Schüssel von Hand: {clicks} Klicks in {clock.Elapsed.TotalSeconds:0.0} s (die Probe zielt neu vor jedem), {had - Balls()} Klumpen");
        if (had - Balls() != bowl.Cost) Fail($"Die Schüssel kostet {bowl.Cost} Klumpen");

        // ---------------- Daneben, darüber, falsch und zurück ----------------
        await Lay(ItemIds.RedClayBall, 12, ItemIds.RawCookingPot);
        await Menu(Key.Key3, () => s.Player.ClayMode == WorkMode.ClayThree, "3 wählt den breiten Pinsel");
        await AimAt(s, spot, 0.6, 0, 0.6);
        await Click(right: true);
        if (Piece()!.FilledCount != 0) Fail("Neben dem Rechteck der Vorlage ließ sich Ton setzen");
        await AimAt(s, spot, 8, 0.5, 8);
        await Seconds(0.2);
        Shot("ton_3_pinsel_drei");
        await Click(right: true);
        await Until(() => Piece() is { FilledCount: > 0 }, 2, "drei mal drei gesetzt");
        await Click(right: false);
        await Until(() => Piece() is { FilledCount: 0 }, 2, "und wieder weggenommen");
        await Menu(Key.Key4, () => s.Player.ClayMode == WorkMode.ClayCopy, "4 wählt Schicht übernehmen");

        // ---------------- Kochtopf von selbst ----------------
        var pot = Workpieces.For(WorkKind.RedClay).Single(r => r.Output is { Id: ItemIds.RawCookingPot, Count: 1 });
        await Menu(Key.Key5, () => s.Player.ClayMode == WorkMode.ClayAuto && GameSettings.AutoClay, "5 wählt von selbst", "menue_2_ton_gewaehlt");
        Stand();
        clock.Restart();
        RightMouse(true);
        await Until(() => Piece() is { } w && w.Wrong() <= pot.CellCount / 2, 60, "Taste gehalten: halb fertig");
        Shot("ton_4_von_selbst_halb");
        RightMouse(false);
        double half = clock.Elapsed.TotalSeconds;
        await Seconds(0.4);
        int left = Piece()!.Wrong();
        await Seconds(0.8);
        if (Piece()!.Wrong() != left) Fail("Losgelassen formt es sich weiter");
        Note("Oben steht: " + s.Hud.LookAtText);
        clock.Restart();
        LeftButton(true);
        await Until(() => Piece() is null, 60, "mit der linken Taste fertig");
        Note($"Kochtopf von selbst: {half + clock.Elapsed.TotalSeconds:0.0} s, {12 - Balls()} Klumpen");
        await Seconds(1.5);
        LeftButton(false);
        await Seconds(0.3);
        Shot("ton_5_von_selbst_fertig");
        if (12 - Balls() != pot.Cost) Fail($"Der Kochtopf kostet {pot.Cost} Klumpen");
        if (!Soil.IsGrass(s.Client.World.GetBlock(ground))) Fail("Die gehaltene linke Taste hat den Boden weggegraben");

        // ---------------- Schüssel von selbst mit rechts: danach liegt kein neuer Ton da ----------------
        await Lay(ItemIds.ClayBall, 6, ItemIds.RawBowl);
        clock.Restart();
        RightMouse(true);
        await Until(() => Piece() is null, 30, "Schüssel von selbst");
        Note($"Schüssel von selbst: {clock.Elapsed.TotalSeconds:0.0} s, {6 - Balls()} Klumpen");
        await Seconds(1.5);
        if (Piece() is not null || s.WorkScreen.IsOpen) Fail("Die gehaltene rechte Taste hat gleich neuen Ton hingelegt");
        RightMouse(false);

        // ---------------- Kein Ton mehr: einmal gemeldet ----------------
        await Lay(ItemIds.ClayBall, 1, ItemIds.RawBowl);
        RightMouse(true);
        await Until(() => Balls() == 0 && Piece() is { FilledCount: Workpieces.VoxelsPerClay }, 20, "ein Klumpen ist verbaut");
        await Seconds(2.5);
        RightMouse(false);
        Shot("ton_6_kein_ton_mehr");
        GameSettings.AutoClay = false;
        s.Client.RequestBreak(spot);
        await Until(() => Piece() is null, 3, "aufgeräumt");

        // ---------------- Stein ----------------
        await HandTo(s, 1, new ItemStack(ItemIds.Flint, 2));
        Stand();
        await Seconds(0.2);
        s.Client.UseBlock(ground);
        await Until(() => s.WorkScreen.IsOpen, 3, "Vorlagen für Feuerstein");
        s.WorkScreen.Choose(Workpieces.Making(ItemRegistry.Head(FlintHead.Axe)).Single().Id);
        await Until(() => Piece() is { Recipe: >= 0 } && !s.WorkScreen.IsOpen, 3, "Beilkopf gewählt");
        await Seconds(0.3);
        await Menu(Key.Key2, () => s.Player.KnapAuto, "2 wählt Klopfen von selbst", "menue_3_stein");
        await Menu(Key.Key1, () => !s.Player.KnapAuto, "1 wählt von Hand");
        s.Client.RequestBreak(spot);
        await Until(() => Piece() is null, 3, "Stein weg");

        // ---------------- Bogenholz ----------------
        await HandTo(s, 2, new ItemStack(ItemIds.BowStave, 2));
        s.Client.UseBlock(ground);
        await Until(() => s.WorkScreen.IsOpen, 3, "Vorlagen für Bogenholz");
        s.WorkScreen.Choose(Workpieces.For(Piece()!.Kind).First().Id);
        await Until(() => Piece() is { Recipe: >= 0 } && !s.WorkScreen.IsOpen, 3, "Stab gewählt");
        await HandTo(s, 3, new ItemStack(Metals.Tool(Metal.Bronze, MetalTool.Knife), 1));
        await Menu(Key.Key1, () => !s.Player.KnapAuto, "1 wählt Schnitzen von Hand", "menue_4_holz");
        s.Client.RequestBreak(spot);
        await Until(() => Piece() is null, 3, "Holz weg");

        // ---------------- Amboss ----------------
        ushort cu = Metals.Ingot(Metal.Copper);
        server.SetOffHandForTest("Probe", new ItemStack(ItemIds.SteelTongs, 1));
        await HandTo(s, 1, Heat.With(new ItemStack(cu, 1), 1080));
        LookFrom(s, new Vec3d(anvil.X + 0.5, feet.Y, anvil.Z + 1.9), new Vec3d(anvil.X + 0.5, anvil.Y + 0.7, anvil.Z + 0.5)); // aufs Werkstück, darüber sieht man am Amboss vorbei
        s.Client.UseBlock(anvil);
        await Until(() => s.AnvilPicker.IsOpen, 3, "Vorlagen am Amboss");
        s.AnvilPicker.Choose(Forging.For(cu).First().Id);
        await Until(() => !s.AnvilPicker.IsOpen && s.Client.PieceOn(anvil) is { Recipe: >= 0 }, 3, "Vorlage am Amboss gewählt");
        await HandTo(s, 2, new ItemStack(Metals.Tool(Metal.Bronze, MetalTool.Hammer), 1));
        await Menu(Key.Key3, () => s.Player.SmithMode == SmithMode.Upset && s.Player.UpsetTurn == 1, "3 wählt Stauchen rechts", "menue_5_amboss");
        await Menu(Key.Key7, () => s.Player.SmithMode == SmithMode.Auto && GameSettings.AutoSmith, "7 wählt Schmieden von selbst");
        await Menu(Key.Key1, () => s.Player.SmithMode == SmithMode.Hit && !GameSettings.AutoSmith, "1 wählt den schweren Schlag");

        // Mit der Maus: Klick auf das Bild
        await Tap(Key.F);
        await Until(() => s.WorkModeMenu.IsOpen, 2, "Menü für den Klick");
        await Seconds(0.3);
        var cell = Below<Button>(s.WorkModeMenu).Single(b => b.Name == $"mode_{WorkMode.SmithSplit}");
        var middle = cell.GetGlobalRect().GetCenter();
        Input.ParseInputEvent(new InputEventMouseMotion { Device = MouseCapture.ProbeDevice, Position = middle, GlobalPosition = middle });
        await Seconds(0.3);
        Shot("menue_6_zeigen");
        cell.EmitSignal(BaseButton.SignalName.Pressed);
        await Until(() => !s.WorkModeMenu.IsOpen && s.Player.SmithMode == SmithMode.Split, 2, "Klick wählt Trennen");
        s.Player.SmithMode = SmithMode.Hit;
        server.SetOffHandForTest("Probe", ItemStack.Empty);
        server.ClearInventoryForTest("Probe");
        server.SetBlocks((anvil, BlockIds.Air));
    }
}
