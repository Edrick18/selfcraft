using System;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Vintage-Treue 7, Teil 2 im Probelauf: eine Wand aus Kupfer-, Zinn- und Eisenerz in den vier Güten (links arm, rechts ergiebig),
/// das Blickziel zeigt die Güte; dann eine Holzpfanne aus Stamm und Messer im Raster herstellen und Kies im Wasser auswaschen.
/// </summary>
public partial class Probe
{
    private async Task OresAndPan(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);

        var stage = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int a = 1; a <= 7; a++)
        for (int sd = -14; sd <= -4; sd++)
        {
            stage.Add((At(a, sd, -1), BlockIds.Granite));
            for (int up = 0; up <= 4; up++) stage.Add((At(a, sd, up), BlockIds.Air));
        }
        BlockPos Ore(int kind, OreGrade g) => At(6, -11 + (int)g * 2, 2 - kind);
        for (int k = 0; k < Ores.Kinds; k++)
            foreach (OreGrade g in Enum.GetValues<OreGrade>())
                stage.Add((Ore(k, g), Ores.Block(k, g)));
        server.SetBlocks([.. stage]);
        await Until(() => s.Client.World.GetBlock(Ore(2, OreGrade.Bountiful)) == BlockIds.BountifulIronOre, 3, "Erzwand steht");

        s.Player.Body.Position = new Vec3d(feet.X + 2.5, feet.Y, feet.Z - 7.5);
        await AimAt(s, Ore(0, OreGrade.Rich), 8, 8, 8);
        await Seconds(0.6);
        Note("Blickziel: " + s.Hud.LookAtText);
        if (!s.Hud.LookAtText.Contains("Reicher Kupferkies")) Fail("Blickziel zeigt die Güte nicht");
        Shot("100_erzgueten");
        var copper = Enum.GetValues<OreGrade>().Select(g => OreLumps.Chunks(OreLumps.Of(Ores.Block(0, g))).Count);
        Note("Kupferbrocken je Güte (arm, mittel, reich, ergiebig): " + string.Join(", ", copper));

        // Holzpfanne im Raster: ein Stamm und das Messer
        // auch den Rucksack: Stämme oder Messer aus früheren Schritten brächten die Zählung durcheinander
        server.ClearInventoryForTest("Probe");
        await Until(() => s.Client.Inventory.CountOf(BlockIds.Log) == 0 && s.Client.Inventory.CountOf(ItemIds.FlintKnife) == 0, 3, "Gepäck leer");
        s.Client.SendChat("/gib log 1");
        s.Client.SendChat("/gib flint_knife 1");
        await Until(() => s.Client.Inventory.CountOf(BlockIds.Log) == 1 && s.Client.Inventory.CountOf(ItemIds.FlintKnife) == 1, 3, "Stamm und Messer");
        s.SetInventoryOpen(true);
        var recipe = Recipes.All.Single(r => r.Output.Id == ItemIds.WashPan);
        s.Client.FillRecipe(recipe.Id);
        await Until(() => s.Client.GridRecipe?.Output.Id == ItemIds.WashPan, 3, "Pfannen-Rezept eingelegt");
        await Seconds(0.4);
        Shot("101_holzpfanne_raster");
        s.Client.ClickSlot(Selfcraft.Core.Net.SlotArea.Output, 0, 2);
        await Until(() => s.Client.Inventory.CountOf(ItemIds.WashPan) == 1, 3, "Holzpfanne hergestellt");
        // Das Messer bleibt wie in Vintage Story im Raster liegen und kommt beim Schließen zurück
        s.Client.CloseInventory();
        s.SetInventoryOpen(false);
        await Until(() => s.Client.Inventory.CountOf(ItemIds.FlintKnife) == 1, 3, "Messer zurück im Inventar");
        Note($"Holzpfanne hergestellt, Messer zurück mit {Array.Find(s.Client.Inventory.Snapshot(), x => x.Id == ItemIds.FlintKnife).Data} Abnutzung");

        // Kies auswaschen: zwei Durchgänge, die Pfanne zeigt, wie viel noch drin ist
        var gravel = At(3, -8, -1);
        var stand = At(2, -8);
        server.SetBlocks((gravel, BlockIds.Gravel), (stand.Offset(0, -1, 0), BlockIds.Water));
        await Until(() => s.Client.World.GetBlock(gravel) == BlockIds.Gravel, 3, "Kies liegt");
        s.Player.Body.Position = new Vec3d(stand.X + 0.5, stand.Y, stand.Z + 0.5);
        s.Client.SelectSlot(Array.FindIndex(s.Client.Inventory.Snapshot(), x => x.Id == ItemIds.WashPan));
        await AimAt(s, gravel, 8, 15, 8);
        s.Client.UseBlock(gravel);
        await Until(() => s.Client.Inventory.CountOf(ItemIds.WashPanGravel) == 1, 3, "Pfanne mit Kies");
        float satiety = s.Client.Stats?.Satiety ?? 0;
        for (int pass = 1; pass <= 2; pass++)
        {
            s.Client.Pan(false);
            await Seconds(Panning.Seconds + 0.3);
            s.Client.Pan(true);
            int want = pass;
            await Until(() => Array.Find(s.Client.Inventory.Snapshot(), x => x.Id == ItemIds.WashPanGravel) is { Data: var d } && d == want, 3, $"Durchgang {pass}");
        }
        s.Player.Body.Yaw = MathF.PI;
        s.Player.Body.Pitch = -0.25;
        await Seconds(0.6);
        Shot("102_waschpfanne_kies");
        Note($"Waschpfanne mit Kies: zwei Durchgänge, noch {Panning.Passes - 2} übrig, Sättigung {satiety:0} → {s.Client.Stats?.Satiety ?? 0:0}");

        server.SetBlocks((stand.Offset(0, -1, 0), BlockIds.Granite));
        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }
}
