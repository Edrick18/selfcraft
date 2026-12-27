using System;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Umbau Schritt 3 im Probelauf: Barren in der Esse erhitzen, auf dem Amboss mit Würfeln zur Keilhaue schmieden (seit dem
/// Amboss-Umbau, Teil C, in der Welt: Vorlagenwahl, Modus-Menü, echte Klicks auf Würfel, Umriss, Drehen).
/// </summary>
public partial class Probe
{
    private async Task SmithingOnAnvil(GameSession s)
    {
        var server = s.Server!;
        await ClearHotbar(s);
        int Count(ushort id) => s.Client.Inventory.CountOf(id);
        int Slot(ushort id) => Array.FindIndex(s.Client.Inventory.Snapshot(), x => x.Id == id);
        // Umschalt-Klick aus der Esse legt zuerst in die Taschen; in die Hand nimmt man nur, was in der Schnellleiste liegt
        async Task HotIntoHand(ushort id, int heat)
        {
            int At() => Array.FindIndex(s.Client.Inventory.Snapshot(), x => x.Id == id && Heat.Of(x) > heat);
            if (At() >= Inventory.HotbarSize)
            {
                s.Client.ClickSlot(SlotArea.Inventory, At(), 2);
                await Until(() => At() < Inventory.HotbarSize, 3, "glühender Barren in der Schnellleiste");
            }
            s.Client.SelectSlot(At());
            await Seconds(0.1);
        }
        ushort cu = Metals.Ingot(Metal.Copper), hammer = Metals.Tool(Metal.Copper, MetalTool.Hammer), mattock = ToolForms.Of(Metal.Copper, ToolForm.Mattock); // braucht zwei Barren
        var given = new[] { cu, ItemIds.Charcoal, ItemIds.FireDrill, hammer };
        var before = given.ToDictionary(id => id, Count);
        int picksBefore = Count(mattock);
        foreach (var cmd in new[] { "copper_ingot 2", "charcoal 4", "fire_drill 1", "copper_hammer 1", "stick 1" })
            s.Client.SendChat("/gib " + cmd);
        await Until(() => given.All(id => Count(id) > before[id]), 3, "Barren, Holzkohle und Hammer bekommen");

        // Granitboden, Esse links, Amboss rechts davor
        var feet = s.Player.WorldPosition.ToBlockPos();
        var build = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int dz = -4; dz <= -1; dz++)
        for (int dx = -2; dx <= 2; dx++)
        {
            build.Add((feet.Offset(dx, -1, dz), BlockIds.Granite));
            for (int dy = 0; dy <= 2; dy++) build.Add((feet.Offset(dx, dy, dz), BlockIds.Air));
        }
        var forge = feet.Offset(-1, 0, -3);
        var anvil = feet.Offset(1, 0, -2);
        build.Add((forge, BlockIds.Forge));
        build.Add((anvil, BlockIds.Anvil));
        server.SetBlocks(build.ToArray());
        await Until(() => s.Client.World.GetBlock(anvil) == BlockIds.Anvil, 3, "Esse und Amboss stehen");
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = -0.5;

        // Esse anzünden, Barren im Feld „Erhitzen“ aufheizen
        s.Client.UseBlock(forge);
        await Until(() => s.Client.Container?.Kind == ContainerKind.Forge, 3, "Esse offen");
        int charcoal = Count(ItemIds.Charcoal);
        s.Client.ClickSlot(SlotArea.Inventory, Slot(ItemIds.Charcoal), 2);
        await Until(() => Count(ItemIds.Charcoal) < charcoal, 3, "Holzkohle in der Esse");
        await HoldIgnite(s, forge);
        await Until(() => s.Client.Container is { Lit: true }, 3, "Esse brennt");
        server.SetFireTemperatureForTest(forge, 1300); // statt eine Minute aufzuheizen
        int ingots = Count(cu);
        s.Client.ClickSlot(SlotArea.Inventory, Slot(cu), 2);
        await Until(() => s.Client.Container!.Slots[ContainerRules.ForgeHeatSlot].Id == cu && Count(cu) < ingots, 3, "Barren im Feld „Erhitzen“");
        await Until(() => Heat.Of(s.Client.Container!.Slots[ContainerRules.ForgeHeatSlot]) > 700, 40, "Barren glühen");
        Note($"Esse: {s.Client.Container!.Info}");
        Shot("57_esse_erhitzen");
        server.SetOffHandForTest("Probe", new ItemStack(ItemIds.SteelTongs, 1)); // Glühendes hält nur, wer eine Zange hat
        await Until(() => s.Client.OffHand.Id == ItemIds.SteelTongs, 3, "Zange in der Nebenhand");
        s.Client.ClickSlot(SlotArea.Container, ContainerRules.ForgeHeatSlot, 2);
        await Until(() => s.Client.Inventory.Snapshot().Count(x => x.Id == cu && Heat.Of(x) > 700) >= 1, 3, "glühende Barren zurück");
        s.SetInventoryOpen(false);
        await Seconds(0.2);

        // Auflegen: die kleine Vorlagenwahl erscheint (Amboss-Umbau, Teil C)
        await HotIntoHand(cu, 700);
        s.Client.UseBlock(anvil);
        await Until(() => s.AnvilPicker.IsOpen && s.Client.Smith is { } v && v.Item.Id == cu && s.AnvilView.VoxelsAt(anvil) == Forging.VoxelsPerIngot,
            3, "Vorlagenwahl offen, Barren auf dem Amboss");
        await Seconds(0.4);
        Shot("58_amboss_vorlagen");
        var recipe = Forging.For(cu).First(r => r.Output.Id == mattock);
        s.AnvilPicker.Choose(recipe.Id);
        await Until(() => !s.AnvilPicker.IsOpen && s.Client.PieceOn(anvil)?.Recipe == recipe.Id && s.AnvilView.OutlineAt(anvil).Missing > 0, 3,
            "Vorlage Keilhaue gewählt, Umriss zu sehen");

        // Zweiten glühenden Barren mit Rechtsklick nachlegen, dann den Hammer in die Hand
        await HotIntoHand(cu, 600);
        s.Client.UseBlock(anvil);
        await Until(() => s.Client.PieceOn(anvil)?.Volume == 2 * Forging.VoxelsPerIngot, 3, "zweiter Barren nachgelegt");
        s.Client.SelectSlot(Slot(hammer));
        await Seconds(0.1);

        // F öffnet die Modus-Wahl; „Schwerer Schlag“ wählen
        s.Player.Body.Position = new Vec3d(anvil.X + 0.5, feet.Y, anvil.Z + 1.9);
        await AimAt(s, anvil, 8.5, Anvils.Top + 3.5, 7.5);
        await Tap(Godot.Key.F);
        await Until(() => s.WorkModeMenu.IsOpen, 2, "Modus-Wahl offen");
        await Seconds(0.4);
        Shot("58b_hammer_modus");
        s.WorkModeMenu.Choose(WorkMode.SmithHit);
        await Seconds(0.2);

        // Echte Klicks: auf die Würfel in der Mitte zielen und schlagen
        int hits = 0;
        var struck = new System.Collections.Generic.List<string>();
        foreach (var x in new[] { 8, 6, 10, 8 })
        {
            var p = s.Client.PieceOn(anvil)!;
            await AimAt(s, anvil, x + 0.5, Anvils.Top + p.Height(x, 7) - 0.05, 7.5);
            // Der erste Schlag muss genau treffen; danach können höhere Säulen davor den Blick verdecken, dann zählt der getroffene Würfel
            if (hits == 0) await Until(() => s.Player.AnvilTarget is { } t && t.Hit.X == x && t.Hit.Y == 7, 2, $"Blick trifft den Würfel {x}/7");
            else await Until(() => s.Player.AnvilTarget is not null, 2, $"Blick trifft das Stück bei {x}/7");
            var aimed = s.Player.AnvilTarget!.Value.Hit;
            struck.Add($"{aimed.X}/{aimed.Y}");
            if (hits == 0)
            {
                await Until(() => s.AnvilView.AimAt(anvil) is { SizeX: 3 }, 2, "Rahmen für den Schlag zu sehen");
                await Seconds(0.3);
                Shot("58c_rahmen_schlagen");
                s.Player.SmithMode = SmithMode.Upset;
                await Until(() => s.AnvilView.AimAt(anvil) is { SizeX: 1, Target: not null }, 2, "Rahmen und Pfeil beim Stauchen");
                await Seconds(0.3);
                Shot("58d_rahmen_stauchen");
                s.Player.SmithMode = SmithMode.Hit;
                await Seconds(0.1);
            }
            var snapshot = s.Client.PieceOn(anvil)!.Voxels.ToArray();
            if (s.Player.StrikeAnvil()) hits++;
            if (hits == 1)
            {
                await Seconds(0.1);
                Shot("58e_eigene_funken");
            }
            await Until(() => !s.Client.PieceOn(anvil)!.Voxels.SequenceEqual(snapshot), 2, $"Schlag auf {aimed.X}/{aimed.Y} wirkt");
            await Seconds(0.35);
        }
        var plan = SmithSolver.Plan(s.Client.PieceOn(anvil)!);
        Note($"Nach {hits} echten Schlägen (auf {string.Join(", ", struck)}): {s.Client.PieceOn(anvil)!.Wrong()} Würfel falsch, noch {plan.Count} Züge");
        int part = plan.Count * 2 / 3;
        var expected = s.Client.PieceOn(anvil)!.Copy();
        foreach (var m in plan.Take(part))
        {
            s.Client.SmithMove(anvil, m);
            if (m.AddIngot) expected.AddIngot();
            else expected.Apply(m.Mode, m.X, m.Y, m.Dir, m.Layer);
        }
        await Until(() => s.Client.PieceOn(anvil) is { } p && p.Voxels.SequenceEqual(expected.Voxels), 5, "zwei Drittel geschmiedet");
        await AimAt(s, anvil, 8, Anvils.Top, 8);
        await Seconds(0.5);
        var (missing, extra) = s.AnvilView.OutlineAt(anvil);
        Note($"Amboss: {s.Client.PieceOn(anvil)!.Wrong()} Würfel falsch (grün {missing}, lila {extra}); Blickziel: {s.Hud.LookAtText}");
        if (!s.Hud.LookAtText.Contains("Würfel falsch") || !s.Hud.LookAtText.Contains("Schwerer Schlag")) throw new Exception("Blickziel am Amboss ohne Stand");
        Shot("59_schmieden");

        // Rechtsklick mit dem Hammer dreht das Stück
        var beforeTurn = s.Client.PieceOn(anvil)!.Voxels;
        s.Client.UseBlock(anvil);
        await Until(() => !s.Client.PieceOn(anvil)!.Voxels.SequenceEqual(beforeTurn), 3, "Stück gedreht");
        await Seconds(0.4);
        Shot("59b_gedreht");
        s.Client.UseBlock(anvil);
        s.Client.UseBlock(anvil);
        s.Client.UseBlock(anvil);
        await Until(() => s.Client.PieceOn(anvil)!.Voxels.SequenceEqual(beforeTurn), 3, "viermal gedreht: wie vorher");

        var rest = SmithSolver.Plan(s.Client.PieceOn(anvil)!);
        foreach (var m in rest) s.Client.SmithMove(anvil, m);
        await Until(() => Count(mattock) > picksBefore && s.AnvilView.VoxelsAt(anvil) == 0, 5, "Kupferkeilhaue geschmiedet");
        Note($"Geschmiedet: {ItemRegistry.Describe(s.Client.Inventory.Snapshot().First(x => x.Id == hammer))}");

        // Aufräumen
        server.SetOffHandForTest("Probe", ItemStack.Empty);
        server.SetBlocks((forge, BlockIds.Air), (anvil, BlockIds.Air));
        s.Player.Body.Pitch = 0;
        await Seconds(0.5);
    }
}
