using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Klopfen und Schmieden von selbst: mit F wählen, dann nur noch die linke Maustaste halten. Ton: Probe.WorkMenu.cs.</summary>
public partial class Probe
{
    private async Task AutoWorkLook(GameSession s)
    {
        var server = s.Server!;
        server.ClearInventoryForTest("Probe");
        server.ClearLyingForTest(); // vom Gießen davor kann noch Heißes herumliegen
        var feet = s.Player.Body.Position.ToBlockPos();
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        BlockPos spot = P(-1, 0, -2), ground = P(-1, -1, -2), anvil = P(2, 0, -2);
        server.SetBlocks([.. Enumerable.Range(-3, 8).SelectMany(x => Enumerable.Range(-5, 7).SelectMany(z =>
            Enumerable.Range(0, 4).Select(y => (P(x, y, z), BlockIds.Air)).Append((P(x, -1, z), Soil.Grass(2))))),
            (anvil, BlockIds.AnvilSouth)]);
        await Until(() => s.Client.World.GetBlock(anvil) == BlockIds.AnvilSouth && Soil.IsGrass(s.Client.World.GetBlock(ground)), 4, "Bühne steht");
        s.Player.KnapAuto = false;
        s.Player.SmithMode = SmithMode.Hit;

        // ---- Klopfen, auf Gras: Darunter darf hinterher kein Loch sein
        await HandTo(s, 0, new ItemStack(ItemIds.Flint, 2));
        LookFrom(s, new Vec3d(spot.X + 0.5, feet.Y, spot.Z + 1.6), new Vec3d(spot.X + 0.5, spot.Y, spot.Z + 0.5));
        s.Client.UseBlock(ground);
        await Until(() => s.WorkScreen.IsOpen, 3, "Vorlagen offen");
        await Seconds(0.4);
        Shot("auto_0_vorlagen");
        var axe = Workpieces.Making(ItemRegistry.Head(FlintHead.Axe)).Single();
        s.WorkScreen.Choose(axe.Id);
        Workpiece? Stone() => s.Client.Workpieces.TryGetValue(spot, out var w) ? w : null;
        await Until(() => Stone()?.Recipe == axe.Id && !s.WorkScreen.IsOpen, 3, "Beilkopf gewählt");
        await Seconds(0.5);
        Shot("auto_1_klopfen_von_hand");
        await Tap(Key.F);
        await Until(() => s.WorkModeMenu.IsOpen, 2, "Wahl am Stein offen");
        await Tap(Key.Key2);
        await Until(() => s.Player.KnapAuto && !s.WorkModeMenu.IsOpen, 2, "2 wählt von selbst");
        await Seconds(0.3);
        Shot("auto_2_klopfen_von_selbst");
        int waste = Stone()!.Wrong();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        LeftButton(true);
        await Until(() => Stone() is { } w && w.Wrong() <= waste * 0.7, 30, "Taste gehalten: das erste Stück ist ab");
        Shot("auto_3_klopfen_stueck_faellt");
        await Until(() => Stone() is { } w && w.Wrong() <= waste / 2, 30, "Taste gehalten: halb fertig");
        Shot("auto_3_klopfen_halb");
        await Until(() => Stone() is null, 30, "Beilkopf fertig");
        Note($"Klopfen von selbst: {waste} Würfel in {watch.Elapsed.TotalSeconds:0.0} s");
        await Seconds(2);
        bool whole = Soil.IsGrass(s.Client.World.GetBlock(ground));
        LeftButton(false);
        await Seconds(0.2);
        if (!whole) Fail("Die gehaltene Taste hat nach dem Klopfen den Boden weggegraben");
        if (s.Client.Inventory.CountOf(axe.Output.Id) + server.LooseItemCount(axe.Output.Id) != 1) Fail("Beilkopf fehlt");

        // ---- Ein Steinbrocken aus dem Stand, wie man ihn wirklich sieht, und ein Speerblatt; geschlagen wird mit Feuerstein
        s.Player.KnapAuto = false;
        foreach (var (stone, part, picture) in new[] { (ItemIds.StoneChunk, FlintHead.Blade, "stein"), (ItemIds.Flint, FlintHead.Spear, "speer") })
        {
            await HandTo(s, 0, new ItemStack(stone, 1));
            LookFrom(s, new Vec3d(spot.X + 0.5, feet.Y, spot.Z + 1.9), new Vec3d(spot.X + 0.5, spot.Y, spot.Z + 0.5));
            s.Client.UseBlock(ground);
            await Until(() => s.WorkScreen.IsOpen && Stone() is not null, 3, "Stein liegt, Vorlagen offen");
            await Seconds(0.3);
            Shot($"auto_4_{picture}_roh");
            var form = Workpieces.For(Stone()!.Kind).Single(r => r.Output.Id == (stone == ItemIds.Flint ? ItemRegistry.Head(part) : ItemRegistry.StoneHead(part)));
            s.WorkScreen.Choose(form.Id);
            await Until(() => Stone()?.Recipe == form.Id, 3, "Form gewählt");
            int all = Stone()!.FilledCount;
            LeftButton(true); // leere Hand: der Hinweis kommt, der Stein bleibt ganz, der Boden auch
            await Seconds(0.6);
            LeftButton(false);
            await Seconds(0.2);
            if (Stone()?.FilledCount != all || !Soil.IsGrass(s.Client.World.GetBlock(ground))) Fail("mit leerer Hand hat sich etwas verändert");
            await HandTo(s, 0, new ItemStack(ItemIds.Flint, 1));
            await Seconds(0.3);
            Shot($"auto_4_{picture}_form");
            for (int i = 0; i < 12 && Stone() is { } now && AutoWork.NextChip(now) is var (x, y); i++)
            {
                s.Client.WorkAction(spot, WorkActionKind.Remove, x, y, 0, 1);
                await Seconds(0.12);
            }
            LeftButton(true);
            await Seconds(0.15);
            Shot($"auto_4_{picture}_schlag");
            LeftButton(false);
            for (int i = 0; i < 120 && Stone() is { } now && AutoWork.NextChip(now) is var (x, y); i++)
            {
                s.Client.WorkAction(spot, WorkActionKind.Remove, x, y, 0, 1);
                await Seconds(0.05);
            }
            await Until(() => Stone() is null, 5, "Stück fertig");
        }

        // ---- Schmieden: zwei glühende Barren, der zweite kommt von selbst dazu
        ushort cu = Metals.Ingot(Metal.Copper);
        var pick = Forging.For(cu).First(r => r.Output.Id == ToolForms.Of(Metal.Copper, ToolForm.Mattock));
        server.SetOffHandForTest("Probe", new ItemStack(ItemIds.SteelTongs, 1)); // Heißes trägt man nur mit der Zange
        server.SetSlotForTest("Probe", 3, new ItemStack(ItemIds.Stick, 1)); // für den Stiel
        await HandTo(s, 1, Heat.With(new ItemStack(cu, 2), 1080));
        LookFrom(s, new Vec3d(anvil.X + 0.5, feet.Y, anvil.Z + 1.9), new Vec3d(anvil.X + 0.5, anvil.Y + 0.9, anvil.Z + 0.5));
        s.Client.UseBlock(anvil);
        await Until(() => s.AnvilPicker.IsOpen, 3, "Vorlagenwahl offen");
        s.AnvilPicker.Choose(pick.Id);
        await Until(() => !s.AnvilPicker.IsOpen && s.Client.PieceOn(anvil)?.Recipe == pick.Id, 3, "Keilhaue gewählt");
        await HandTo(s, 2, new ItemStack(Metals.Tool(Metal.Bronze, MetalTool.Hammer), 1));
        await Tap(Key.F);
        await Until(() => s.WorkModeMenu.IsOpen, 2, "Hammer-Wahl offen");
        await Seconds(0.4);
        Shot("auto_4_hammer_wahl");
        await Tap(Key.Key4);
        await Until(() => !s.WorkModeMenu.IsOpen && s.Player.SmithMode == SmithMode.Auto, 2, "4 wählt von selbst");
        await Seconds(0.3);
        watch.Restart();
        LeftButton(true);
        await Until(() => s.Client.PieceOn(anvil)?.Volume == 2 * Forging.VoxelsPerIngot, 5, "zweiter Barren von selbst nachgelegt");
        int wrong = s.Client.PieceOn(anvil)!.Wrong();
        await Until(() => s.Client.PieceOn(anvil) is { } p && p.Wrong() < wrong * 2 / 3, 30, "er nähert sich der Vorlage");
        await Until(() => s.AnvilView.AimAt(anvil) is not null, 2, "Rahmen um den nächsten Schlag");
        Shot("auto_5_schmieden");
        await Until(() => s.Client.PieceOn(anvil) is null, 60, "Keilhaue fertig");
        Note($"Schmieden von selbst: Keilhaue in {watch.Elapsed.TotalSeconds:0.0} s");
        await Seconds(1);
        LeftButton(false);
        await Seconds(0.3);
        Shot("auto_6_fertig");
        if (s.Client.World.GetBlock(anvil) != BlockIds.AnvilSouth) Fail("Der Amboss ist weg");
        if (s.Client.Inventory.CountOf(pick.Output.Id) != 1) Fail("Mit der Zange in der Nebenhand kommt die Keilhaue nicht ins Gepäck");

        // ---- Dasselbe ohne Zange: Das fertige Stück bleibt glühend auf dem Amboss, niemand verbrennt sich. Wer dann hingreift, lässt es vor sich fallen
        var chisel = Forging.For(cu).First(r => r.Output.Id == Chisels.Of(Metal.Copper));
        await HandTo(s, 1, Heat.With(new ItemStack(cu, 1), 1080));
        s.Client.UseBlock(anvil);
        await Until(() => s.AnvilPicker.IsOpen, 3, "Vorlagenwahl offen");
        s.AnvilPicker.Choose(chisel.Id);
        await Until(() => !s.AnvilPicker.IsOpen && s.Client.PieceOn(anvil)?.Recipe == chisel.Id, 3, "Meißel gewählt");
        server.ClearInventoryForTest("Probe");
        server.SetOffHandForTest("Probe", ItemStack.Empty);
        server.SetHealthForTest("Probe", 15);
        await HandTo(s, 2, new ItemStack(Metals.Tool(Metal.Bronze, MetalTool.Hammer), 1));
        await Until(() => s.Client.OffHand.IsEmpty, 2, "keine Zange");
        LeftButton(true);
        await Until(() => s.AnvilView.ToolAt(anvil), 60, "der fertige Meißel liegt auf dem Amboss");
        LeftButton(false);
        await Seconds(0.5);
        Shot("auto_7_ohne_zange_fertig");
        if (s.Client.Inventory.CountOf(chisel.Output.Id) != 0 || s.Client.Stats!.Health < 14.5f) Fail("Ohne Zange kam das fertige Stück von selbst in die Hand");
        await HandTo(s, 0, ItemStack.Empty);
        s.Client.UseBlock(anvil);
        await Until(() => s.Client.Stats!.Health < 14 && server.LooseItemCount(chisel.Output.Id) == 1, 3, "zugegriffen, verbrannt und fallen gelassen");
        await Seconds(0.8);
        Shot("auto_8_ohne_zange_genommen");
        var lies = server.LyingForTest().First(x => x.Item.Id == chisel.Output.Id).At;
        Note($"Ohne Zange genommen: Leben {s.Client.Stats!.Health:0.0}, der Meißel liegt {(lies - s.Player.Body.Position).Length:0.0} Blöcke vor den Füßen, {anvil.Z + 0.5 - lies.Z:0.0} hinter der Mitte des Ambosses");
        if (s.Client.Inventory.CountOf(chisel.Output.Id) != 0) Fail("Der heiße Meißel blieb ohne Zange im Gepäck");
        if (lies.Z < anvil.Z) Fail("Der Meißel fiel hinter den Amboss");
        server.ClearLyingForTest();
        s.Player.SmithMode = SmithMode.Hit;
        s.Player.KnapAuto = false;
        server.ClearInventoryForTest("Probe");
        server.SetBlocks((anvil, BlockIds.Air));
    }
}
