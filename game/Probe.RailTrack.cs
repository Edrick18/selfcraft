using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Industrie: Gleise, Weiche, Haltegleis, Prellbock. Erst mit der Maus gelegt (auch eine Stufe hinauf, Weiche umgestellt), dann eine kleine Anlage:
/// Runde mit einer Kuppe von zwei Blöcken, beide Weichenstellungen, Stichgleise mit Prellbock, dazu alles aus der Nähe und in der Hand.
/// </summary>
public partial class Probe
{
    private async Task RailTrack(GameSession s)
    {
        const int N = 0, E = 1, S = 2, W = 3;
        var server = s.Server!;
        var feet = await BuildingSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        async Task Put(Dictionary<BlockPos, ushort> b, string what)
        {
            server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
            await Until(() => b.All(p => At(p.Key) == p.Value), 10, what);
            await Seconds(0.6);
        }
        void Look(Vec3d from, Vec3d to)
        {
            s.Player.Teleport(from);
            double x = to.X - from.X, y = to.Y - (from.Y + 1.62), z = to.Z - from.Z;
            s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
            s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
        }
        void Right(bool down) => Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, ButtonIndex = MouseButton.Right, Pressed = down });
        async Task Click(Vec3d from, Vec3d to, double hold = 0.1)
        {
            Look(from, to);
            await Seconds(0.4);
            Right(true);
            await Seconds(hold);
            Right(false);
        }
        async Task Hold(ushort item, int count)
        {
            server.ClearInventoryForTest("Probe");
            if (item != 0) server.SetSlotForTest("Probe", 0, new ItemStack(item, count));
            s.Client.SelectSlot(0);
            await Until(() => s.Client.Inventory[0].Id == item, 4, "in der Hand");
        }

        // ---------------- Mit der Maus ----------------
        var hill = new Dictionary<BlockPos, ushort>();
        for (int z = -8; z <= -5; z++) hill[P(0, 0, z)] = BlockIds.Granite;
        for (int z = -8; z <= -6; z++) hill[P(0, 1, z)] = BlockIds.Granite;
        await Put(hill, "Stufen stehen");
        await Hold(Rails.Rail, 20);
        await Click(V(0, 0, 0), V(0, 0, -2));
        await Until(() => At(P(0, 0, -2)) == Rails.Straight(N), 3, "das erste Gleis liegt in Blickrichtung");
        await Click(V(0, 0, 0), V(0, 0.1, -2), 2.4);
        await Until(() => At(P(0, 2, -6)) == Rails.Straight(N), 3, "bei gehaltener Taste wächst die Strecke bis auf die Kuppe");
        if (At(P(0, 0, -4)) != Rails.Slope(N) || At(P(0, 1, -5)) != Rails.Slope(N)) Fail("Zwei Steigungen führen hinauf");
        Note($"Verlegt: {20 - s.Client.Inventory[0].Count} Gleise mit zwei Klicks");
        await BuildingShot(s, "gleis_01_verlegt", V(2.6, 0, 0.4), V(0, 0.8, -4));

        await Hold(Rails.Switch, 2);
        await Click(V(3, 0, 0), V(3.3, 0, -2));
        await Until(() => Rails.IsSwitch(At(P(3, 0, -2))), 3, "Weiche gesetzt");
        ushort laid = At(P(3, 0, -2));
        if (laid != Rails.Points(S, right: true)) Fail($"Weiche: Spitze zum Spieler, Abzweig nach rechts (liegt als {laid - Rails.Switch})");
        await Hold(0, 0);
        int before = s.Audio.PlayedCount(Sound.RailSwitch);
        await Click(V(3, 0, 0), V(3, 0.1, -2));
        await Until(() => At(P(3, 0, -2)) == Rails.Thrown(laid), 3, "Rechtsklick stellt sie um");
        await Seconds(0.3);
        if (s.Audio.PlayedCount(Sound.RailSwitch) <= before) Fail("Die Weiche ist nicht zu hören");
        await Hold(Rails.Rail, 5);
        await Click(V(1.9, 0, -0.6), V(2.56, 0.45, -1.85));
        await Until(() => At(P(3, 0, -2)) == laid, 3, "mit Gleisen in der Hand trifft der Klick den Hebel");
        await Click(V(3, 0, 0), V(3, 0.1, -2.3));
        await Until(() => At(P(3, 0, -3)) == Rails.Straight(N), 3, "ein Klick auf die Weiche verlängert sie");
        await BuildingShot(s, "gleis_02_weiche_gesetzt", V(3.2, 0, -0.2), V(3, 0, -2.2));
        await Hold(0, 0);

        // ---------------- Anlage ----------------
        await BuildingSite(s);
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -9; x <= -3; x++) b[P(x, 0, -5)] = Rails.Straight(E);
        for (int z = -11; z <= -6; z++) b[P(-10, 0, z)] = b[P(-2, 0, z)] = Rails.Straight(N);
        b[P(-10, 0, -12)] = Rails.Curve(E, S);
        b[P(-2, 0, -12)] = Rails.Curve(S, W);
        b[P(-2, 0, -5)] = Rails.Curve(W, N);
        b[P(-10, 0, -5)] = Rails.Curve(N, E);
        // Kuppe im Norden
        for (int x = -8; x <= -4; x++) b[P(x, 0, -12)] = BlockIds.Granite;
        for (int x = -7; x <= -5; x++)
        {
            b[P(x, 1, -12)] = BlockIds.Granite;
            b[P(x, 2, -12)] = Rails.Straight(E);
        }
        b[P(-9, 0, -12)] = b[P(-8, 1, -12)] = Rails.Slope(E);
        b[P(-3, 0, -12)] = b[P(-4, 1, -12)] = Rails.Slope(W);
        // Stichgleise: rechts steht die Weiche gerade, links auf Abzweig
        b[P(-2, 0, -8)] = Rails.Points(S, right: true);
        for (int x = -1; x <= 2; x++) b[P(x, 0, -8)] = Rails.Straight(E);
        b[P(1, 0, -8)] = Rails.Halting(E);
        b[P(3, 0, -8)] = Rails.Stop(W);
        b[P(-10, 0, -8)] = Rails.Points(N, right: true, set: true);
        b[P(-11, 0, -8)] = b[P(-12, 0, -8)] = Rails.Straight(E);
        b[P(-13, 0, -8)] = Rails.Stop(E);
        b[P(-6, 0, -5)] = Rails.Halting(E);
        // der engste Kreis: vier Bögen
        b[P(7, 0, -7)] = Rails.Curve(E, S);
        b[P(8, 0, -7)] = Rails.Curve(S, W);
        b[P(8, 0, -6)] = Rails.Curve(W, N);
        b[P(7, 0, -6)] = Rails.Curve(N, E);
        // Standplätze: ein Pfeiler für den Blick von oben, Gruben für den Blick knapp über dem Boden
        b[P(-6, 6, -1)] = b[P(6, 4, -4)] = BlockIds.Granite;
        foreach (var (x, z) in ((int, int)[])[(-6, -3), (-4, -10), (0, -10), (-12, -10), (3, -6), (-1, -6), (-11, -3), (-8, -10)]) b[P(x, -1, z)] = BlockIds.Air;
        await Put(b, "Anlage steht");

        // Rundfahrt der Rechnung: Die Strecke, die man sieht, schließt sich
        var start = Track.Middle(s.Client.World, P(-6, 0, -5), W)!.Value; // nach Westen: dort kommt man von hinten durch die Weiche, die auf Abzweig steht
        double round = 0;
        var spot = start;
        do
        {
            (spot, double left) = Track.Move(s.Client.World, spot, 0.5);
            round += 0.5;
            if (left != 0) { Fail($"Die Runde ist bei {spot.Pos} unterbrochen"); break; }
        } while (round < 60 && !(spot.Pos == start.Pos && round > 5));
        Note($"Runde: etwa {round:0.0} Blöcke");

        await BuildingShot(s, "gleis_03_von_oben", V(-6, 7, -1), V(-5.6, 0, -8.4), 1.2);
        await BuildingShot(s, "gleis_04_vom_boden", V(-3.6, 0, -2.4), V(-7, 0.4, -10));
        await BuildingShot(s, "gleis_05_gerade_nah", V(-6, -1, -3), V(-7.3, 0.1, -5));
        await BuildingShot(s, "gleis_06_bogen_nah", V(-11, -1, -3), V(-9.9, 0, -5));
        await BuildingShot(s, "gleis_07_bogen_oben", V(-8.7, 0, -6.2), V(-10, 0, -5));
        await BuildingShot(s, "gleis_08_steigung_seite", V(-4, -1, -10), V(-3.6, 0.9, -12));
        await BuildingShot(s, "gleis_09_steigung_hinauf", V(-1.9, 0, -12), V(-5, 1.6, -12));
        await BuildingShot(s, "gleis_10_steigung_knick", V(-8, -1, -10), V(-9.4, 0.3, -12));
        await BuildingShot(s, "gleis_11_weiche_gerade", V(-2, 0, -5.9), V(-1.8, 0, -8));
        await BuildingShot(s, "gleis_12_weiche_abzweig", V(-10, 0, -10.1), V(-10.2, 0, -8));
        await BuildingShot(s, "gleis_13_weiche_nah", V(-1, -1, -6), V(-2, 0.1, -8));
        await BuildingShot(s, "gleis_14_hebel", V(-3.6, 0, -7), V(-2.4, 0.4, -7.9));
        await BuildingShot(s, "gleis_15_herzstueck", V(-1.1, 0, -9.3), V(-1.75, 0.1, -8.2));
        await BuildingShot(s, "gleis_16_haltegleis", V(-0.4, 0, -6.7), V(1.1, 0.3, -8));
        await BuildingShot(s, "gleis_17_prellbock", V(1.4, 0, -6.9), V(3, 0.3, -8));
        await BuildingShot(s, "gleis_18_prellbock_nah", V(3, -1, -6), V(3, 0.3, -8));
        await BuildingShot(s, "gleis_19_prellbock_hinten", V(4.6, 0, -9.2), V(3, 0.3, -8));
        await BuildingShot(s, "gleis_20_kreis", V(6, 5, -4), V(7.5, 0, -6.5));

        // Haltetafel aus ein paar Blöcken Entfernung, von beiden Seiten: eine liegt in der Sonne, eine im Schatten
        await BuildingShot(s, "gleis_30_tafel_von_westen", V(-3.5, 0, -7.4), V(1, 0.1, -7.4));
        await BuildingShot(s, "gleis_31_tafel_von_osten", V(5.5, 0, -7.4), V(1, 0.1, -7.4));

        // Laufflächen in der Sonne und, unter einer kleinen Platte, im Schatten
        await BuildingShot(s, "gleis_32_sonne", V(-6.5, 0, -3), V(-8, 0, -5));
        Dictionary<BlockPos, ushort> roof = [], open = [];
        for (int x = -9; x <= -5; x++)
        for (int z = -5; z <= -2; z++)
            if (At(P(x, 4, z)) == BlockIds.Air) { roof[P(x, 4, z)] = BlockIds.Granite; open[P(x, 4, z)] = BlockIds.Air; }
        await Put(roof, "Platte hängt");
        await BuildingShot(s, "gleis_33_schatten", V(-6.5, 0, -3), V(-8, 0, -5), 1.5);
        await Put(open, "Platte ist weg");

        // umstellen und noch einmal von der Spitze aus
        Look(V(-2, 0, -5.9), V(-1.8, 0, -8));
        await Seconds(0.5);
        s.Client.UseBlock(P(-2, 0, -8));
        await Until(() => At(P(-2, 0, -8)) == Rails.Points(S, right: true, set: true), 3, "umgestellt");
        await BuildingShot(s, "gleis_21_weiche_umgestellt", V(-2, 0, -5.9), V(-1.8, 0, -8));

        // man läuft darüber, der Prellbock hält auf
        async Task<double> Walk(Vec3d from, Vec3d to)
        {
            Look(from, to);
            await Seconds(0.3);
            void W2(bool down) => Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Key.W, Keycode = Key.W, Pressed = down });
            W2(true);
            await Seconds(1);
            W2(false);
            await Seconds(0.2);
            return s.Player.Body.Position.Z - from.Z;
        }
        double over = await Walk(V(-1, 0, -10), V(-1, 1, 0)), against = await Walk(V(3, 0, -10), V(3, 1, 0));
        Note($"Gelaufen in einer Sekunde: über das Gleis {over:0.0}, gegen den Prellbock {against:0.0} Blöcke");
        if (over < 3) Fail("Das Gleis hält auf");
        if (against > 2) Fail("Der Prellbock hält nicht auf");

        // ---------------- Hand und Fach ----------------
        ushort[] items = [Rails.Rail, Rails.Switch, Rails.Halt, Rails.Buffer];
        server.ClearInventoryForTest("Probe");
        for (int i = 0; i < items.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(items[i], 8));
        await Until(() => items.Select((id, i) => s.Client.Inventory[i].Id == id).All(ok => ok), 4, "Gleise im Gepäck");
        Look(V(0, 0, 4), V(0, 1.2, 0));
        for (int i = 0; i < items.Length; i++)
        {
            s.Client.SelectSlot(i);
            await Seconds(0.7);
            Shot($"gleis_{22 + i}_hand");
        }
        server.DropItemForTest(V(-0.8, 0.5, 1.6), new ItemStack(Rails.Rail, 1));
        server.DropItemForTest(V(0.8, 0.5, 1.6), new ItemStack(Rails.Buffer, 1));
        await BuildingShot(s, "gleis_26_am_boden", V(0, 0, 4), V(0, 0.3, 1.6));
        s.SetInventoryOpen(true);
        s.InventoryScreen.SetSearch("gleis");
        s.InventoryScreen.ShowRecipeOf(Rails.Rail);
        await Seconds(1);
        Shot("gleis_27_fach");
        s.InventoryScreen.SetSearch("");
        s.InventoryScreen.ShowRecipeOf(0);
        s.SetInventoryOpen(false);
        await Seconds(0.3);
        s.OpenLexicon("guide:lorenbahn");
        await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:lorenbahn", 3, "Lexikon: Lorenbahn");
        await Seconds(0.8);
        Shot("gleis_28_lexikon");
        s.LexiconScreen.ScrollForProbe(620);
        await Seconds(0.4);
        Shot("gleis_29_lexikon_unten");
        s.CloseLexicon();
        server.ClearInventoryForTest("Probe");
    }
}
