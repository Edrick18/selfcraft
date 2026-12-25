using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Vintage-Treue 2 im Probelauf: Wiese mit Wildpflanzen, Baum mit verzweigtem Laub fällen, Raster mit Form und Mengen,
/// Fackel an der Flamme anzünden, Stein klopfen, Lehmputz auf den Flechtzaun, Eichensamen pflanzen.
/// </summary>
public partial class Probe
{
    private async Task StoneAgeStart(GameSession s)
    {
        var server = s.Server!;
        await ClearHotbar(s);
        s.Client.SendChat("/zeit 12");
        int Slot(ushort id) => Array.FindIndex(s.Client.Inventory.Snapshot(), x => x.Id == id);
        async Task Hold(ushort id)
        {
            if (Slot(id) >= Inventory.HotbarSize)
            {
                int from = Slot(id), last = Inventory.HotbarSize - 1;
                s.Client.ClickSlot(SlotArea.Inventory, from, 0);
                s.Client.ClickSlot(SlotArea.Inventory, last, 0);
                s.Client.ClickSlot(SlotArea.Inventory, from, 0);
                await Until(() => Slot(id) is >= 0 and < Inventory.HotbarSize, 3, $"{ItemRegistry.Get(id).Name} in der Schnellleiste");
            }
            s.Client.SelectSlot(Slot(id));
            await Seconds(0.15);
        }

        // Schaufläche vor dem Spieler (Blick nach −Z): Wiese, Baum, Wildpflanzen, Lehmbau, Fackeln, Feuersteinader
        var feet = s.Player.WorldPosition.ToBlockPos();
        var set = new List<(BlockPos, ushort)>();
        for (int dz = -11; dz <= -1; dz++)
        for (int dx = -5; dx <= 5; dx++)
        {
            set.Add((feet.Offset(dx, -1, dz), Soil.Grass(2)));
            for (int dy = 0; dy <= 9; dy++) set.Add((feet.Offset(dx, dy, dz), BlockIds.Air));
        }
        var trunk = feet.Offset(0, 0, -6);
        var tree = new List<BlockPos>();
        for (int y = 0; y < 5; y++) { set.Add((trunk.Offset(0, y, 0), BlockIds.Log)); tree.Add(trunk.Offset(0, y, 0)); }
        for (int y = 3; y <= 6; y++)
        for (int oz = -1; oz <= 1; oz++)
        for (int ox = -1; ox <= 1; ox++)
            if (ox != 0 || oz != 0 || y > 4)
            {
                bool twiggy = ox == 0 && oz == 0 || System.Math.Abs(ox) + System.Math.Abs(oz) == 1 && y <= 4;
                set.Add((trunk.Offset(ox, y, oz), twiggy ? BlockIds.BranchyLeaves : BlockIds.Leaves));
                tree.Add(trunk.Offset(ox, y, oz));
            }
        ushort[] row = [Farming.Flax.FirstStage, (ushort)(Farming.Flax.FirstStage + 1), (ushort)(Farming.Flax.FirstStage + 2), Farming.Flax.RipeStage,
            Farming.Wheat.RipeStage, BlockIds.TallGrass, BlockIds.TallGrassCut];
        for (int i = 0; i < row.Length; i++) set.Add((feet.Offset(i - 3, 0, -3), row[i]));
        set.Add((feet.Offset(-4, 0, -4), BlockIds.LooseSticks));
        set.Add((feet.Offset(-3, 0, -4), BlockIds.LooseSticks));
        set.Add((feet.Offset(3, 0, -4), BlockIds.TorchBurnedOut));
        set.Add((feet.Offset(4, 0, -4), BlockIds.TorchUnlit));
        var flame = feet.Offset(2, 0, -2);
        set.Add((flame, BlockIds.Torch));
        ushort[] wall = [BlockIds.WattleFence, BlockIds.DaubWattleRaw, BlockIds.DaubWattleCracked, BlockIds.WattleDaub, BlockIds.Cob, BlockIds.MudBrick, BlockIds.MudBrickDark];
        for (int i = 0; i < wall.Length; i++) set.Add((feet.Offset(i - 3, 0, -10), wall[i]));
        // Feuersteinader angeschnitten, darüber loser Feuerstein
        set.Add((feet.Offset(4, -1, -6), BlockIds.FlintVein));
        set.Add((feet.Offset(4, -1, -7), BlockIds.FlintVein));
        set.Add((feet.Offset(4, -2, -6), BlockIds.FlintVein));
        set.Add((feet.Offset(-4, 0, -7), BlockIds.LooseFlint));
        server.SetBlocks(set.ToArray());
        await Until(() => s.Client.World.GetBlock(trunk.Offset(0, 6, 0)) == BlockIds.BranchyLeaves && s.Client.World.GetBlock(flame) == BlockIds.Torch, 4, "Schaufläche steht");
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = -0.22;
        await Seconds(1.2);
        Shot("67_steinzeit_wiese");

        // Baum fällen: Abbauzeit nach Größe, ein Schlag nimmt den ganzen Baum, jeder Stamm kostet das Beil einen Punkt
        var found = Trees.Find(s.Client.World, trunk);
        double resistance = Trees.Resistance(s.Client.World, found);
        Note($"Baum: {found.Count} Blöcke, Fällen dauert {resistance:0.0} × so lange wie ein Stamm");
        if (found.Count != tree.Count) Fail($"Baum nicht ganz gefunden ({found.Count} von {tree.Count})");
        s.Client.SendChat("/gib flint_axe");
        await Until(() => Slot(ItemIds.FlintAxe) >= 0, 3, "Beil");
        await Hold(ItemIds.FlintAxe);
        s.Client.RequestBreak(trunk);
        await Until(() => tree.All(p => s.Client.World.GetBlock(p) == BlockIds.Air), 4, "Baum gefällt");
        await Until(() => s.Client.Inventory.SelectedStack.Data == 5, 3, "fünf Stämme kosten das Beil fünf Punkte");
        await Seconds(0.6);
        Note($"Gefällt: {s.Entities.Count} Dinge liegen am Boden, Beil noch {ItemRegistry.Get(ItemIds.FlintAxe).Durability - s.Client.Inventory.SelectedStack.Data} von 60");
        Shot("68_baum_gefaellt");

        // Raster mit Form und Mengen: Fackel aus 2 Trockengras über dem Stock; Feuerholz mit dem Beil über dem Stamm
        s.Client.SendChat("/gib dry_grass 4");
        s.Client.SendChat("/gib stick 2");
        s.Client.SendChat("/gib log 2");
        await Until(() => s.Client.Inventory.CountOf(ItemIds.DryGrass) >= 4 && s.Client.Inventory.CountOf(BlockIds.Log) >= 2, 3, "Zutaten");
        s.SetInventoryOpen(true);
        var torchRecipe = Recipes.All.Single(r => r.Output.Id == BlockIds.TorchUnlit);
        s.Client.FillRecipe(torchRecipe.Id);
        await Until(() => s.Client.GridRecipe?.Output.Id == BlockIds.TorchUnlit, 3, "Fackel-Rezept eingelegt");
        await Seconds(0.4);
        Note($"Raster Fackel: {string.Join(" ", s.Client.Grid.Select(g => g.IsEmpty ? "_" : $"{ItemRegistry.Get(g.Id).Name}×{g.Count}"))}");
        Shot("69_raster_fackel");
        s.Client.ClickSlot(SlotArea.Output, 0, 2);
        await Until(() => s.Client.Inventory.CountOf(BlockIds.TorchUnlit) >= 1, 3, "unangezündete Fackel hergestellt");
        s.Client.FillRecipe(91);
        await Until(() => s.Client.GridRecipe?.Output.Id == ItemIds.Firewood, 3, "Feuerholz-Rezept eingelegt");
        await Seconds(0.4);
        Shot("70_raster_beil_feuerholz");
        s.Client.CloseInventory();
        s.SetInventoryOpen(false);
        await Seconds(0.3);

        // Fackel an der brennenden Fackel anzünden (2 s halten)
        await Hold(BlockIds.TorchUnlit);
        await AimAt(s, flame, 8, 6, 8);
        s.Client.Ignite(flame, false);
        await Seconds(Selfcraft.Core.Server.GameServer.LightTorchSeconds + 0.2);
        s.Client.Ignite(flame, true);
        await Until(() => s.Client.Inventory.SelectedStack.Id == BlockIds.Torch, 3, "Fackel in der Hand brennt");
        Note("Fackel an der Flamme angezündet.");
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = -0.4;
        await Seconds(0.4);
        Shot("71_fackel_angezuendet");

        // Stein klopfen am Boden wie Feuerstein
        var ground = feet.Offset(-2, -1, -2);
        server.SetBlocks((ground, BlockIds.Granite), (ground.Offset(0, 1, 0), BlockIds.Air));
        s.Client.SendChat("/gib stone_chunk 2");
        await Until(() => s.Client.Inventory.CountOf(ItemIds.StoneChunk) >= 2 && s.Client.World.GetBlock(ground) == BlockIds.Granite, 3, "Steinbrocken");
        await Hold(ItemIds.StoneChunk);
        var spot = ground.Offset(0, 1, 0);
        Workpiece? Piece() => s.Client.Workpieces.TryGetValue(spot, out var w) ? w : null;
        s.Client.UseBlock(ground);
        await Until(() => s.WorkScreen.IsOpen && Piece() is { Kind: WorkKind.StoneKnapping }, 3, "Stein liegt am Boden, Vorlagen offen");
        await Seconds(0.5);
        Shot("72_stein_klopfen");
        var blade = Workpieces.Making(ItemRegistry.StoneHead(FlintHead.Blade)).Single();
        s.WorkScreen.Choose(blade.Id);
        await Until(() => Piece()?.Recipe == blade.Id && !s.WorkScreen.IsOpen, 3, "Steinklinge gewählt");
        var startPiece = Piece()!;
        for (int y = 0; y < 16; y++)
        for (int x = 0; x < 16; x++)
            if (startPiece.At(x, y, 0) && !blade.At(x, y, 0)) s.Client.WorkAction(spot, WorkActionKind.Remove, x, y, 0, 1);
        await Until(() => Piece() is null && s.Client.Inventory.CountOf(ItemRegistry.StoneHead(FlintHead.Blade)) == 1, 4, "Steinklinge geklopft");
        s.SetInventoryOpen(true);
        s.Client.FillRecipe(Recipes.All.Single(r => r.Output.Id == ItemIds.StoneKnife).Id);
        await Until(() => s.Client.GridRecipe?.Output.Id == ItemIds.StoneKnife, 3, "Steinmesser-Rezept");
        s.Client.ClickSlot(SlotArea.Output, 0, 2);
        await Until(() => s.Client.Inventory.CountOf(ItemIds.StoneKnife) == 1, 3, "Steinmesser hergestellt");
        s.SetInventoryOpen(false);
        Note("Steinmesser aus Steinklinge über dem Stock.");

        // Lehmputz auf den Flechtzaun: 6, dann je 1
        var fence = feet.Offset(-1, 0, -2);
        server.SetBlocks((fence.Offset(0, -1, 0), BlockIds.Granite), (fence, BlockIds.WattleFence));
        s.Client.SendChat("/gib daub 7");
        await Until(() => s.Client.Inventory.CountOf(ItemIds.Daub) >= 7 && s.Client.World.GetBlock(fence) == BlockIds.WattleFence, 3, "Lehmputz");
        await Hold(ItemIds.Daub);
        s.Client.UseBlock(fence);
        await Until(() => s.Client.World.GetBlock(fence) == BlockIds.DaubWattleRaw, 3, "erste Schicht Lehmputz");
        s.Client.UseBlock(fence);
        await Until(() => s.Client.World.GetBlock(fence) == BlockIds.DaubWattleCracked, 3, "zweite Schicht");
        await AimAt(s, fence, 8, 8, 8);
        await Seconds(0.4);
        Shot("73_lehmputz");

        // Eichensamen pflanzen (Umschalt + Rechtsklick auf Gras)
        var soil = feet.Offset(1, -1, -2);
        s.Client.SendChat("/gib oak_seed 1");
        await Until(() => s.Client.Inventory.CountOf(ItemIds.OakSeed) == 1, 3, "Eichensamen");
        await Hold(ItemIds.OakSeed);
        s.Client.UseBlock(soil, sneak: true);
        await Until(() => s.Client.World.GetBlock(soil.Offset(0, 1, 0)) == BlockIds.TreeSeedling, 3, "Eichensamen gepflanzt");
        await AimAt(s, soil.Offset(0, 1, 0), 8, 4, 8);
        await Seconds(0.4);
        Shot("74_eichensamen");
        Note($"Keimt in {server.BlockTimerHoursLeftForTest(soil.Offset(0, 1, 0)):0} Spielstunden.");
    }
}
