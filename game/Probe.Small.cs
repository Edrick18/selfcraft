using System;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Vintage-Treue 7, Teil 4 im Probelauf: rechts hinter dem Spieler eine Steinfläche. Eine Öllampe aus einem Tonklumpen formen,
/// rohe und gebrannte Lampe am Boden zeigen, die leere Lampe mit Fett füllen; eine einfache Tür aus Stöcken, Stämmen und Beil
/// im Raster bauen, in eine kleine Hütte setzen, öffnen und bei Nacht neben der Lampe fotografieren.
/// </summary>
public partial class Probe
{
    private async Task SmallThings(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);
        int Slot(ushort id) => Array.FindIndex(s.Client.Inventory.Snapshot(), x => x.Id == id);

        var stage = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int a = -9; a <= -1; a++)
        for (int sd = 3; sd <= 11; sd++)
        {
            stage.Add((At(a, sd, -1), BlockIds.Granite));
            for (int up = 0; up <= 4; up++) stage.Add((At(a, sd, up), BlockIds.Air));
        }
        // Hütte aus Stampflehm (innen 3 × 3), die Tür in der Wand zum Spieler hin
        for (int a = -8; a <= -4; a++)
        for (int sd = 6; sd <= 10; sd++)
        for (int up = 0; up <= 2; up++)
            if (a is -8 or -4 || sd is 6 or 10 || up == 2) stage.Add((At(a, sd, up), BlockIds.Cob));
        var door = At(-4, 8);
        int facing = Doors.FacingFromYaw(Math.PI / 2); // von außen gesetzt (Blick nach Westen), Blatt liegt in der Wand
        stage.Add((door, Doors.Make(BlockIds.CrudeDoor, facing, false, false)));
        stage.Add((door.Offset(0, 1, 0), Doors.Make(BlockIds.CrudeDoor, facing, false, true)));
        var work = At(-2, 4);
        BlockPos raw = At(-2, 6), fired = At(-2, 7);
        stage.Add((raw, BlockIds.GroundStorage));
        stage.Add((fired, BlockIds.GroundStorage));
        server.SetBlocks([.. stage]);
        // Alles weg: Die Waschpfanne wirft selten einen Tonklumpen aus. Läge der im Rucksack, käme der neue dazu und nicht in die Hand
        server.ClearInventoryForTest("Probe");
        await Until(() => s.Client.Inventory.Snapshot().All(x => x.IsEmpty), 3, "Inventar leer");
        s.Client.SendChat("/gib clay_ball 1");
        await Until(() => Doors.IsDoor(s.Client.World.GetBlock(door.Offset(0, 1, 0))) && s.Client.Inventory.CountOf(ItemIds.ClayBall) == 1, 3, "Fläche, Hütte und Ton");

        // Öllampe aus einem Tonklumpen formen (Vorlage wählen, beide Schichten setzen)
        s.Player.Body.Position = new Vec3d(work.X + 1.5, work.Y, work.Z + 0.5);
        s.Player.Body.Pitch = -0.8;
        await Seconds(0.3);
        s.Client.SelectSlot(Slot(ItemIds.ClayBall));
        await Seconds(0.1);
        s.Client.UseBlock(work.Offset(0, -1, 0));
        await Until(() => s.WorkScreen.IsOpen && s.Client.Workpieces.TryGetValue(work, out var w) && w.Kind == WorkKind.Clay, 3, "Ton liegt am Boden, Vorlagen offen");
        var lampForm = Workpieces.Making(ItemIds.RawOilLamp).Single();
        s.WorkScreen.Choose(lampForm.Id);
        await Until(() => s.Client.Workpieces[work].Recipe == lampForm.Id, 3, "Vorlage Öllampe");
        for (int l = 0; l < lampForm.Layers; l++)
        {
            for (int y = 0; y < Workpieces.Size; y++)
            for (int x = 0; x < Workpieces.Size; x++)
                if (lampForm.At(x, y, l)) s.Client.WorkAction(work, WorkActionKind.Add, x, y, l, 1);
            int layer = l;
            if (l < lampForm.Layers - 1)
                await Until(() => s.Client.Workpieces.TryGetValue(work, out var w) && w.CurrentLayer() == layer + 1, 3, $"Schicht {layer + 1} geformt");
        }
        await Until(() => s.Client.Inventory.CountOf(ItemIds.RawOilLamp) == 1, 3, "ungeformte Öllampe fertig");
        s.WorkScreen.Close();
        Note($"Öllampe aus {lampForm.Cost} Tonklumpen geformt ({lampForm.CellCount} Würfel), gebrannt wird sie zu: {ItemRegistry.Get(FireRules.Fired(ItemIds.RawOilLamp)).Name}");

        // Roh und gebrannt nebeneinander am Boden
        server.PutInContainerForTest(raw, 0, new ItemStack(ItemIds.RawOilLamp, 1));
        server.PutInContainerForTest(fired, 0, new ItemStack(ItemIds.OilLampEmpty, 1));
        s.Player.Body.Position = new Vec3d(raw.X + 0.5, raw.Y, raw.Z - 1.5);
        await AimAt(s, raw, 16, 4, 8);
        await Seconds(0.8);
        Shot("105_oellampe_roh_gebrannt");

        // Leere Lampe mit Fett füllen, einfache Tür aus 3 Stöcken, 2 Stämmen und dem Beil
        await ClearHotbar(s);
        s.Client.SendChat("/gib oil_lamp_empty 1");
        s.Client.SendChat("/gib tallow 1");
        s.Client.SendChat("/gib stick 3");
        s.Client.SendChat("/gib log 2");
        s.Client.SendChat("/gib flint_axe 1");
        await Until(() => s.Client.Inventory.CountOf(ItemIds.Tallow) == 1 && s.Client.Inventory.CountOf(BlockIds.Log) == 2
                          && s.Client.Inventory.CountOf(ItemIds.FlintAxe) == 1, 3, "Zutaten");
        s.SetInventoryOpen(true);
        s.Client.FillRecipe(Recipes.All.Single(r => r.Output.Id == BlockIds.OilLamp && r.Inputs.Contains(ItemIds.Tallow)).Id); // das zweite Rezept nimmt Bienenwachs
        await Until(() => s.Client.GridRecipe?.Output.Id == BlockIds.OilLamp, 3, "Lampen-Rezept eingelegt");
        s.Client.ClickSlot(Selfcraft.Core.Net.SlotArea.Output, 0, 2);
        await Until(() => s.Client.Inventory.CountOf(BlockIds.OilLamp) == 1, 3, "Öllampe gefüllt");
        s.Client.FillRecipe(Recipes.All.Single(r => r.Output.Id == BlockIds.CrudeDoor).Id);
        await Until(() => s.Client.GridRecipe?.Output.Id == BlockIds.CrudeDoor, 3, "Tür-Rezept eingelegt");
        await Seconds(0.4);
        Shot("106_einfache_tuer_raster");
        s.Client.ClickSlot(Selfcraft.Core.Net.SlotArea.Output, 0, 2);
        await Until(() => s.Client.Inventory.CountOf(BlockIds.CrudeDoor) == 1, 3, "einfache Tür hergestellt");
        s.Client.CloseInventory();
        s.SetInventoryOpen(false);
        await Until(() => s.Client.Inventory.CountOf(ItemIds.FlintAxe) == 1, 3, "Beil zurück im Inventar");
        Note($"Hergestellt: Öllampe {s.Client.Inventory.CountOf(BlockIds.OilLamp)}, einfache Tür {s.Client.Inventory.CountOf(BlockIds.CrudeDoor)}, Beil zurück");

        // Lampe vor die Hütte stellen, Tür öffnen (hier ohne Pech), bei Nacht fotografieren
        var lamp = At(-3, 7);
        server.SetBlocks((lamp, BlockIds.OilLamp));
        server.SetCrudeDoorFallChanceForTest(0);
        s.Player.Body.Position = new Vec3d(door.X + 3.5, door.Y, door.Z + 0.5);
        await Seconds(0.2);
        s.Client.UseBlock(door);
        await Until(() => Doors.IsOpen(s.Client.World.GetBlock(door)) && Doors.IsOpen(s.Client.World.GetBlock(door.Offset(0, 1, 0))), 3, "Tür offen");
        server.SetCrudeDoorFallChanceForTest(Doors.CrudeFallChance);
        s.Client.SendChat("/zeit 22");
        await Until(() => Math.Abs(s.Client.Calendar.HourOfDay - 22) < 0.2, 3, "Zeit auf 22 Uhr");
        s.Player.Body.Position = new Vec3d(door.X + 4.5, door.Y, door.Z - 1.5);
        await AimAt(s, door, 8, 16, 8);
        await Seconds(1.5);
        Shot("107_huette_lampe_nacht");
        Note($"Lampe leuchtet mit Stärke {BlockRegistry.Get(BlockIds.OilLamp).LightEmission}, einfache Tür offen");
        s.Client.SendChat("/zeit 12");
        await Seconds(0.3);

        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }
}
