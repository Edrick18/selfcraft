using System;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Vintage-Treue 6, Teil 4 im Probelauf: weit hinter dem Spieler eine ebene Fläche. Hinten Eiche, Birke und Kiefer nebeneinander,
/// davor ein Acker mit Zwiebeln, Rüben und Roggen in allen vier Stufen, vorn ein Roggenfeld, das ein Sensenschwung mäht.
/// Danach Kälte: −15 °C, Fellkleidung an, der Körper kühlt trotzdem langsam aus.
/// </summary>
public partial class Probe
{
    private async Task WorldAndLife(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);
        int Slot(ushort id) => Array.FindIndex(s.Client.Inventory.Snapshot(), x => x.Id == id);
        // die Taschenplätze zählen nicht mit: Jeder Probelauf behält die angezogenen Taschen (WearPacks)
        bool Bare() => s.Client.Inventory.Snapshot().Where((_, i) => !s.Client.Inventory.IsBagSlot(i)).All(x => x.IsEmpty);

        var stage = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int a = -22; a <= -9; a++)
        for (int sd = -9; sd <= 9; sd++)
        {
            stage.Add((At(a, sd, -1), BlockIds.Granite));
            for (int up = 0; up <= 12; up++) stage.Add((At(a, sd, up), BlockIds.Air));
        }
        // drei Bäume nebeneinander
        var kinds = new[] { TreeKind.Oak, TreeKind.Birch, TreeKind.Pine };
        for (int k = 0; k < 3; k++)
        {
            var root = At(-19, -6 + k * 6);
            int trunk = Trees.TrunkHeight(kinds[k], 1);
            foreach (var (dx, dy, dz, id) in Trees.Shape(kinds[k], trunk, (x, y, z) => ((x * 7 + y * 3 + z * 5) & 3) / 4.0))
                stage.Add((root.Offset(dx, dy, dz), id));
        }
        // Acker: Zwiebel, Rübe, Roggen je in vier Stufen
        var crops = new[] { Farming.Onion, Farming.Turnip, Farming.Rye };
        for (int c = 0; c < 3; c++)
        for (int st = 0; st < 4; st++)
        {
            var p = At(-16, -7 + c * 5 + st);
            stage.Add((p.Offset(0, -1, 0), Soil.Farmland(2)));
            stage.Add((p, (ushort)(crops[c].FirstStage + st)));
        }
        // Roggenfeld 3 × 3 zum Mähen: Spalten vorwärts −13 bis −11, Reihen seitlich −2 bis −4
        var hit = At(-12, -2);
        for (int row = 0; row < 3; row++)
        for (int col = -1; col <= 1; col++)
        {
            var p = hit.Offset(col, 0, -row);
            stage.Add((p.Offset(0, -1, 0), Soil.Farmland(2)));
            stage.Add((p, Farming.Rye.RipeStage));
        }
        server.SetBlocks([.. stage]);
        // nach den vielen Schritten ist das Inventar voll und die Bronzerüstung belegt die Felder
        server.ClearInventoryForTest("Probe");
        await Until(() => Bare() && s.Client.Armor.All(x => x.IsEmpty), 3, "Inventar und Rüstung leer");
        ushort scythe = Metals.Scythe(Metal.Bronze);
        s.Client.SendChat($"/gib {ItemRegistry.Get(scythe).Key} 1");
        await Until(() => s.Client.World.GetBlock(hit.Offset(1, 0, -2)) == Farming.Rye.RipeStage && s.Client.Inventory.CountOf(scythe) == 1, 3,
            "Bäume, Acker, Roggenfeld und Sense");
        Note("Bäume: " + string.Join(", ", kinds.Select(k => $"{Trees.Name(k)} {Trees.Find(s.Client.World, At(-19, -6 + Array.IndexOf(kinds, k) * 6)).Count} Blöcke")));

        async Task Look(double ahead, double side, double up, float yaw, double pitch, string shot)
        {
            s.Player.Body.Position = new Vec3d(feet.X + ahead, feet.Y + up, feet.Z + side);
            s.Player.Body.Yaw = yaw;
            s.Player.Body.Pitch = pitch;
            await Seconds(0.8);
            Shot(shot);
        }
        float west = MathF.PI / 2;
        await Look(-8.5, 0.5, 2.5, west, -0.12, "92_eiche_birke_kiefer");
        await Look(-12.5, 0.5, 1.4, west, -0.55, "93_zwiebel_ruebe_roggen");

        // Sense: Blick nach Norden auf das Roggenfeld, ein Schwung
        await Look(-11.5, 0.5, 0, 0, -0.55, "94_roggenfeld_vorher");
        s.Client.SelectSlot(Slot(scythe));
        await Until(() => s.Client.Inventory.SelectedStack.Id == scythe, 3, "Sense in der Hand");
        await Seconds(0.2);
        s.Client.RequestBreak(hit);
        bool Gone(int row) => Enumerable.Range(-1, 3).All(col => s.Client.World.GetBlock(hit.Offset(col, 0, -row)) == BlockIds.Air);
        string Field() => string.Join(" | ", Enumerable.Range(0, 3).Select(row =>
            string.Join(" ", Enumerable.Range(-1, 3).Select(col => s.Client.World.GetBlock(hit.Offset(col, 0, -row)) == BlockIds.Air ? "." : "R"))));
        for (int i = 0; i < 60 && !(Gone(0) && Gone(1)); i++) await Seconds(0.05);
        if (!(Gone(0) && Gone(1))) Note($"Roggenfeld danach: {Field()}, Blick {s.Player.Body.Yaw:0.00}");
        await Until(() => Gone(0) && Gone(1), 1, "Sense mäht zwei Reihen zu je drei");
        int left = Enumerable.Range(-1, 3).Count(col => s.Client.World.GetBlock(hit.Offset(col, 0, -2)) == Farming.Rye.RipeStage);
        await Seconds(0.6);
        Note($"Sense: sechs gemäht, {left} stehen noch; {ItemRegistry.Describe(s.Client.Inventory.SelectedStack)}");
        if (left != 3) Fail("Die Sense hat mehr als sechs gemäht");
        Shot("95_sense_gemaeht");

        // Kälte: −15 °C, Fellkleidung an
        server.AirTemperatureForTest = -15;
        server.ClearInventoryForTest("Probe");
        await Until(Bare, 3, "Inventar leer");
        foreach (var id in new[] { ItemIds.FurHat, ItemIds.FurCoat, ItemIds.FurLeggings, ItemIds.FurBoots })
            s.Client.SendChat($"/gib {ItemRegistry.Get(id).Key} 1");
        await Until(() => s.Client.Inventory.CountOf(ItemIds.FurBoots) == 1, 3, "Fellkleidung bekommen");
        foreach (var id in new[] { ItemIds.FurHat, ItemIds.FurCoat, ItemIds.FurLeggings, ItemIds.FurBoots })
        {
            s.Client.ClickSlot(SlotArea.Inventory, Slot(id), 2);
            await Until(() => s.Client.Armor.Any(x => x.Id == id), 3, $"{ItemRegistry.Get(id).Name} angezogen");
        }
        await Until(() => s.Client.Stats is { Felt: < -6.5f and > -7.5f, BodyTemperature: < 36.95f }, 5, "gefühlt −7 °C, der Körper kühlt aus");
        Note($"Kälte: Luft −15 °C, Kleidung {ArmorRules.Warmth(s.Client.Armor):0} °C, gefühlt {s.Client.Stats!.Felt:0} °C, Körper {s.Client.Stats.BodyTemperature:0.00} °C");
        s.SetInventoryOpen(true);
        s.SetCharacterOpen(true);
        await Seconds(0.8);
        Shot("96_kaelte_fellkleidung");
        s.SetInventoryOpen(false);
        server.AirTemperatureForTest = null;

        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }
}
