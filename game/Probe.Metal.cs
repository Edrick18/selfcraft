using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Meilenstein 4 im Probelauf: Erze, Schmelzofen, Lagerkontor, Tür, Karren und Rüstung.</summary>
public partial class Probe
{
    private async Task MetalAndStorage(GameSession s)
    {
        var server = s.Server!;
        await ClearHotbar(s);
        void Give(ushort id, int n) => s.Client.SendChat($"/gib {ItemRegistry.Get(id).Key} {n}");
        int Slot(ushort id) => Array.FindIndex(s.Client.Inventory.Snapshot(), x => x.Id == id);

        // Bühne westlich des Spielers freiräumen: Steinboden, darüber Luft (Blick nach −X)
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(-ahead, up, side);
        var stage = new List<(BlockPos, ushort)>();
        for (int a = 1; a <= 7; a++)
        for (int sd = -4; sd <= 4; sd++)
        {
            stage.Add((At(a, sd, -1), BlockIds.Stone));
            for (int up = 0; up <= 3; up++) stage.Add((At(a, sd, up), BlockIds.Air));
        }
        for (int up = 0; up <= 1; up++) stage.Add((feet.Offset(0, up, 0), BlockIds.Air));
        server.SetBlocks(stage.ToArray());
        await Until(() => s.Client.World.GetBlock(At(3, 0, -1)) == BlockIds.Stone && s.Client.World.GetBlock(At(3, 0)) == BlockIds.Air, 3, "Bühne frei");
        s.Player.Body.Yaw = MathF.PI / 2;

        // Erze: Kupfer, Zinn und Eisen in einer kleinen Wand
        server.SetBlocks((At(6, -2), BlockIds.CopperOre), (At(6, -1), BlockIds.TinOre), (At(6, 0), BlockIds.IronOre),
            (At(6, -2, 1), BlockIds.Stone), (At(6, -1, 1), BlockIds.CopperOre), (At(6, 0, 1), BlockIds.Stone));
        await Until(() => s.Client.World.GetBlock(At(6, 0)) == BlockIds.IronOre, 3, "Erze gesetzt");
        s.Player.Body.Pitch = -0.15;
        await Seconds(1.0);
        Shot("34_erze");

        // Schmelzofen mit Blasebalg: Zinn und Kupfer, Barrenform, Holzkohle, anzünden
        var smelter = At(2, 1);
        server.SetBlocks((smelter, BlockIds.Smelter), (At(2, 2), BlockIds.Bellows));
        Give(ItemIds.Cassiterite, 1);
        Give(ItemIds.CopperNugget, 7);
        Give(Metals.Mold(MoldShape.Ingot), 1);
        Give(ItemIds.Charcoal, 8);
        Give(ItemIds.FireDrill, 1);
        await Until(() => s.Client.World.GetBlock(smelter) == BlockIds.Smelter && s.Client.Inventory.CountOf(ItemIds.FireDrill) == 1, 3, "Schmelzofen und Zutaten");
        s.Client.SelectSlot(Slot(ItemIds.Charcoal));
        await Seconds(0.1);
        s.Client.UseBlock(smelter);
        await Until(() => s.Client.Container?.Kind == ContainerKind.Smelter, 3, "Schmelzofen offen");
        foreach (var id in new[] { ItemIds.Cassiterite, ItemIds.CopperNugget, Metals.Mold(MoldShape.Ingot), ItemIds.Charcoal })
        {
            s.Client.ClickSlot(SlotArea.Inventory, Slot(id), 2);
            await Until(() => s.Client.Inventory.CountOf(id) == 0, 3, ItemRegistry.Get(id).Name + " in den Ofen");
        }
        await HoldIgnite(s, smelter);
        await Until(() => s.Client.Container is { Lit: true }, 3, "Schmelzofen brennt");
        await Seconds(2.5);
        Note($"Schmelzofen: {s.Client.Container!.Info}");
        Shot("35_schmelzofen");
        s.SetInventoryOpen(false);

        // Lager: Lagerkontor (als Platte an der Leitung, zum Spieler hin) – Leitung – zwei Truhen, dazu eine Annahmetruhe
        var terminal = At(3, -2);
        var pipe = At(4, -2);
        var chest1 = At(5, -2);
        var chest2 = At(5, -3);
        var input = At(3, -3);
        server.SetBlocks((terminal, StorageParts.Make(3, 1)), (pipe, BlockIds.StoragePipe), (chest1, BlockIds.Chest), (chest2, BlockIds.Chest),
            (input, BlockIds.InputChest));
        var goods = new (ushort Id, int Count)[]
        {
            (BlockIds.Log, 40), (ItemIds.Flint, 25), (ItemIds.Stick, 64), (ItemIds.Berries, 12), (ItemIds.Charcoal, 30),
            (ItemIds.CopperNugget, 18), (BlockIds.Stone, 64), (ItemIds.PlantFiber, 20), (ItemIds.RawMeat, 5),
        };
        foreach (var (id, n) in goods) Give(id, n);
        await Until(() => s.Client.World.GetBlock(input) == BlockIds.InputChest && s.Client.Inventory.CountOf(ItemIds.RawMeat) >= 5, 3, "Lager gebaut, Waren bekommen");
        s.Client.UseBlock(input);
        await Until(() => s.Client.Container?.Kind == ContainerKind.InputChest, 3, "Annahmetruhe offen");
        foreach (var (id, _) in goods)
            while (Slot(id) >= 0)
            {
                int before = s.Client.Inventory.CountOf(id);
                s.Client.ClickSlot(SlotArea.Inventory, Slot(id), 2);
                await Until(() => s.Client.Inventory.CountOf(id) < before, 3, ItemRegistry.Get(id).Name + " einlegen");
            }
        await Until(() => s.Client.Container is { } c && c.Slots.All(x => x.IsEmpty), 4, "Annahmetruhe hat eingelagert");
        s.SetInventoryOpen(false);
        await Seconds(0.3);
        s.Player.Body.Pitch = -0.35;
        await Seconds(0.5);
        Shot("36_lager_bloecke");
        s.Client.UseBlock(terminal);
        await Until(() => s.Client.Terminal is { Tier: 3 } t && t.Entries.Length >= goods.Length && s.InventoryScreen.IsOpen, 3, "Lagerkontor offen");
        await Seconds(0.5);
        Note($"Lagerkontor: {s.Client.Terminal!.Entries.Length} Sorten aus {s.Client.Terminal.Chests} Truhen, sichtbar {s.InventoryScreen.TerminalShown}");
        if (s.InventoryScreen.TerminalShown < goods.Length) Fail("Lagerkontor zeigt nicht alle Sorten");
        Shot("37_lagerkontor");
        s.SetInventoryOpen(false);
        await Seconds(0.3);

        // Holztür, zwei Blöcke hoch; dann öffnen
        var door = At(3, 2);
        int facing = Doors.FacingFromYaw(MathF.PI / 2);
        server.SetBlocks((door, Doors.Make(BlockIds.WoodDoor, facing, false, false)), (door.Offset(0, 1, 0), Doors.Make(BlockIds.WoodDoor, facing, false, true)),
            (At(3, 3), BlockIds.BrickWall), (At(3, 3, 1), BlockIds.BrickWall), (At(3, 1, 0), BlockIds.Air));
        await Until(() => Doors.IsDoor(s.Client.World.GetBlock(door.Offset(0, 1, 0))), 3, "Tür steht");
        s.Player.Body.Pitch = -0.1;
        await Seconds(0.6);
        Shot("38_tuer_zu");
        s.Client.UseBlock(door);
        await Until(() => Doors.IsOpen(s.Client.World.GetBlock(door)) && Doors.IsOpen(s.Client.World.GetBlock(door.Offset(0, 1, 0))), 3, "Tür offen (beide Hälften)");
        await Seconds(0.4);
        Shot("39_tuer_offen");

        // Karren abstellen und beladen
        Give(ItemIds.Cart, 1);
        await Until(() => s.Client.Inventory.CountOf(ItemIds.Cart) == 1, 3, "Karren bekommen");
        s.Client.SelectSlot(Slot(ItemIds.Cart));
        await Seconds(0.1);
        s.Client.UseBlock(At(2, -1, -1));
        try
        {
            await Until(() => s.Client.Entities.Values.Any(e => e.Kind == Selfcraft.Core.Entities.EntityKind.Cart), 3, "Karren steht");
        }
        catch
        {
            // Einmal im vollen Lauf ausgeblieben, einzeln nie: was in dem Moment da war, mitschreiben
            Note($"Karren blieb aus: Boden {BlockRegistry.Get(s.Client.World.GetBlock(At(2, -1, -1))).Name}, darüber {BlockRegistry.Get(s.Client.World.GetBlock(At(2, -1, 0))).Name}, " +
                 $"Karren im Inventar {s.Client.Inventory.CountOf(ItemIds.Cart)} (Platz {Slot(ItemIds.Cart)}), Inventar offen {s.InventoryScreen.IsOpen}, Spieler {s.Player.WorldPosition}");
            throw;
        }
        s.Player.Body.Pitch = -0.45;
        await Seconds(0.8);
        Note("Blickziel: " + s.Hud.LookAtText);
        Shot("40_karren");

        // Rüstung anlegen (Umschalt+Klick) und im Inventar zeigen
        var pieces = new[] { ArmorPiece.Helmet, ArmorPiece.Chest, ArmorPiece.Legs }; // Vintage-Treue 8, Teil 5: drei Rüstungsteile
        foreach (var p in pieces) Give(Metals.Armor(Metal.Bronze, p), 1);
        await Until(() => pieces.All(p => s.Client.Inventory.CountOf(Metals.Armor(Metal.Bronze, p)) == 1), 3, "Rüstung bekommen");
        s.SetInventoryOpen(true);
        s.SetCharacterOpen(true);
        foreach (var p in pieces)
        {
            ushort id = Metals.Armor(Metal.Bronze, p);
            s.Client.ClickSlot(SlotArea.Inventory, Slot(id), 2);
            await Until(() => s.Client.Inventory.CountOf(id) == 0, 3, ItemRegistry.Get(id).Name + " anlegen");
        }
        await Until(() => s.Client.Armor.Count(x => !x.IsEmpty) == 3, 3, "Rüstung angelegt");
        await Seconds(0.4);
        Note($"Schutz der Rüstung: {ArmorRules.Protection(s.Client.Armor):P0}");
        Shot("41_ruestung");
        s.SetInventoryOpen(false);
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = 0;
        await Seconds(0.3);
    }
}
