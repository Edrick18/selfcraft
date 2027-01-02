using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

public sealed partial class GameServer
{
    private const string BoardHint = "Das passt nicht aufs Brett.";

    /// <summary>
    /// Koch-Plan, Schritt 4: Teig, Mehl oder eine gebackene Pastete auf das leere Brett. Liefert false, wenn das Gehaltene nichts davon
    /// ist (dann gilt das belegte Brot).
    /// </summary>
    private bool StartOnBoard(PlayerSession s, BlockContainer c, ItemStack held)
    {
        if (Breads.IsDough(held.Id) || Breads.IsFlour(held.Id))
        {
            int need = Breads.IsDough(held.Id) ? Pies.BaseDough : Pies.CakeFlour;
            if (held.Count < need) return Reply(s, $"Dafür brauchst du {need} {ItemRegistry.Get(held.Id).Name}.");
            PutOnBoard(s, c, Pies.BaseSlot, held, need);
            return true;
        }
        if (!Pies.IsWhole(held.Id)) return false;
        // gebacken zum Anschneiden: vier Stücke, die noch zusammenliegen
        c.Slots[Pies.BaseSlot] = new ItemStack(Pies.SliceOf(held.Id), Pies.Pieces, held.Data, held.Extra);
        s.Inventory.Take(s.Inventory.Selected, 1);
        SendInventory(s);
        return true;
    }

    /// <summary>Rechtsklick mit etwas in der Hand auf ein Brett, auf dem eine Pastete oder ein Kuchen entsteht oder liegt.</summary>
    private bool UsePieBoard(PlayerSession s, BlockContainer c, ItemStack held) => c.Slots[Pies.BaseSlot].Id switch
    {
        var id when Breads.IsDough(id) => BuildPie(s, c, held),
        var id when Breads.IsFlour(id) => BuildCake(s, c, held),
        ItemIds.RawCake => Reply(s, "Der Teig ist fertig."),
        _ => CutPie(s, c, held),
    };

    private bool BuildPie(PlayerSession s, BlockContainer c, ItemStack held)
    {
        var bottom = c.Slots[Pies.BaseSlot];
        bool lid = bottom.Count > Pies.BaseDough;
        int layers = Pies.LayerCount(c.Slots);
        if (Breads.IsDough(held.Id)) // als Deckel tut es der Teig jedes Getreides
        {
            if (lid) return Reply(s, "Der Deckel liegt schon drauf.");
            if (layers < Pies.Layers) return Reply(s, $"Erst {Pies.Layers} Schichten Füllung, dann der Deckel.");
            int date = Pies.OldestDate([bottom, held]);
            c.Slots[Pies.BaseSlot] = bottom with { Count = bottom.Count + 1, Data = date };
            s.Inventory.Take(s.Inventory.Selected, 1);
            SendInventory(s);
            return true;
        }
        if (!Pies.IsFilling(held.Id)) return Reply(s, BoardHint);
        if (lid) return Reply(s, "Der Deckel liegt schon drauf.");
        int free = System.Array.FindIndex(c.Slots, Pies.FirstLayer, Pies.Layers, x => x.IsEmpty);
        if (free < 0) return Reply(s, "Die Pastete ist voll.");
        if (held.Count < Pies.PerLayer) return Reply(s, $"Eine Schicht braucht {Pies.PerLayer} Stück.");
        PutOnBoard(s, c, free, held, Pies.PerLayer);
        return true;
    }

    private bool BuildCake(PlayerSession s, BlockContainer c, ItemStack held)
    {
        var egg = c.Slots[Pies.CakeEggSlot];
        var first = c.Slots[Pies.CakeFruitSlot];
        var second = c.Slots[Pies.CakeFruitSlot + 1];
        if (held.Id == ItemIds.Egg)
        {
            if (!egg.IsEmpty) return Reply(s, "Ein Ei reicht.");
            PutOnBoard(s, c, Pies.CakeEggSlot, held);
            return true;
        }
        if (Pies.IsCakeFruit(held.Id))
        {
            if (!second.IsEmpty) return Reply(s, "Zwei Portionen Obst reichen.");
            PutOnBoard(s, c, first.IsEmpty ? Pies.CakeFruitSlot : Pies.CakeFruitSlot + 1, held);
            return true;
        }
        if (held.Id == Content.PantryIds.Sugar) // Paket Pantry: süßer, wer mag
        {
            if (!c.Slots[Pies.CakeSugarSlot].IsEmpty) return Reply(s, "Ein Zucker reicht.");
            PutOnBoard(s, c, Pies.CakeSugarSlot, held);
            return true;
        }
        if (held.Id != ItemIds.BucketMilk) return Reply(s, "Das gehört nicht in den Rührkuchen.");
        // die Milch kommt zuletzt, so läuft nie etwas vom Brett
        if (!Pies.IsCakeFruit(first.Id) || !Pies.IsCakeFruit(second.Id) || egg.Id != ItemIds.Egg)
            return Reply(s, "Erst ein Ei und zweimal Obst.");
        int date = Pies.OldestDate([c.Slots[Pies.BaseSlot], egg, first, second]);
        var batter = new ItemStack(ItemIds.RawCake, 1, date, Pies.CakeExtra(first.Id, second.Id) | (c.Slots[Pies.CakeSugarSlot].IsEmpty ? 0 : Pies.SugarFlag));
        System.Array.Clear(c.Slots);
        c.Slots[Pies.BaseSlot] = batter;
        s.Inventory.SlotRef(s.Inventory.Selected) = Barrels.Left(held, Barrels.LitersIn(held) - 1);
        SendInventory(s);
        return true;
    }

    private bool CutPie(PlayerSession s, BlockContainer c, ItemStack held)
    {
        var pie = c.Slots[Pies.BaseSlot];
        if (!Pies.IsSlice(pie.Id)) return Reply(s, BoardHint);
        if (ItemRegistry.Tool(held.Id)?.Kind != ToolKind.Knife) return Reply(s, "Zum Anschneiden fehlt ein Messer.");
        // angeschnitten hält sie nicht mehr so lange wie am Stück
        float speed = _info.Settings.FoodSpoilSpeed;
        if (speed > 0 && pie.Data > 0)
        {
            double now = _calendar.TotalDays * Farming.MinutesPerDay;
            int cut = (int)System.Math.Min(int.MaxValue, now + Farming.ShelfLifeDays(pie.Id) * Farming.MinutesPerDay / speed);
            pie = pie with { Data = System.Math.Min(pie.Data, cut) };
        }
        c.Slots[Pies.BaseSlot] = pie.WithCount(pie.Count - 1);
        GiveOrDrop(s, pie.WithCount(1), s.Position, send: false);
        WearSelected(s);
        SendInventory(s);
        return true;
    }
}
