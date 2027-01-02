using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Vintage-Treue 7, Teil 4b: Holzeimer und Fass (Wasser schöpfen, ausgießen, mischen).</summary>
public sealed partial class GameServer
{
    /// <summary>
    /// Rechtsklick mit einem Eimer: am Fass gießen oder schöpfen; ein leerer Eimer füllt sich mit Wasser, wenn man auf Wasser
    /// zielt, auf den Grund unter Wasser oder selbst im Wasser steht. Gibt false zurück, wenn der Eimer nichts zu tun hat.
    /// </summary>
    private bool UseBucket(PlayerSession s, BlockPos pos, ushort id, ItemStack? carry = null, int capacity = Barrels.BucketLiters, Func<ItemStack, ItemStack>? back = null)
    {
        var held = carry ?? s.Inventory.SelectedStack; // Krug (Paket Chests): rechnet wie ein Eimer, fasst aber weniger
        int liters = s.UseMany ? 1 : capacity;
        ItemStack Back(ItemStack bucket) => back is null ? bucket : back(bucket);
        if (held.Id == ItemIds.IceBucket && !held.IsEmpty) return PourIceBucket(s, pos, held); // GameServer.IceVessels.cs
        if (!Barrels.IsBucket(held.Id)) return false;
        if (id == BlockIds.Barrel && ContainerAt(pos) is { Kind: ContainerKind.Barrel } c)
        {
            int before = c.Slots[Barrels.LiquidSlot].Count;
            if (Barrels.UseBucket(c.Slots, held, liters) is not { } bucket)
            {
                var tank = c.Slots[Barrels.LiquidSlot];
                ushort carried = Barrels.LiquidIn(held.Id);
                int need = Barrels.BlendNeed(tank, carried); // Honig in Kräutertinktur: es muss für das ganze Fass reichen
                s.Conn.Send(new ChatMsg(ChatKind.Reply, held.Id == ItemIds.Bucket
                    ? "Das Fass ist leer."
                    : need > 0 && capacity == Content.Bottles.Liters ? $"Die Flasche reicht nicht: für die {tank.Count} l im Fass braucht es {need} l {Barrels.LiquidName(carried)}."
                    : need > 0 && back is not null ? $"Der Krug reicht nicht: für die {tank.Count} l im Fass braucht es {need} l {Barrels.LiquidName(carried)}."
                    : need > 0 ? $"Der Eimer reicht nicht: für die {tank.Count} l im Fass braucht es {need} l {Barrels.LiquidName(carried)}."
                    : carried != ItemIds.WaterLiquid && IceVessels.HasIce(c.Slots, IceVessels.Barrel) ? "Im Fass liegt Eis."
                    : tank.IsEmpty || tank.Id == carried ? BarrelFullText(carried) : $"Im Fass ist schon {Barrels.LiquidName(tank.Id)}."));
                return true;
            }
            SwapOneHeld(s, Back(bucket));
            EmitSound(held.Id == ItemIds.Bucket ? Sound.BucketFill : Sound.Pour, pos.Center);
            var poured = c.Slots[Barrels.LiquidSlot];
            // frischer Saft und frische Milch brauchen neu: Der Beginn ist das Mittel aus dem alten und jetzt, nach Litern
            if (poured.Count > before && c.Timer > 0 && (poured.Id == ItemIds.MilkLiquid || Drinks.ByLiquid(poured.Id) is { Ferments: not 0 }))
            {
                double begun = poured.Id == ItemIds.MilkLiquid ? System.Math.Max(c.Timer, _calendar.TotalDays - Dairy.CurdHours / 24) : c.Timer; // saurer als sauer wird ein Rest nicht
                c.Timer = (begun * before + _calendar.TotalDays * (poured.Count - before)) / poured.Count;
            }
            if (!Larder.MixBrine(c.Slots)) Barrels.Mix(c.Slots);
            SendInventory(s);
            UpdateViewers(c);
            s.Conn.Send(new ChatMsg(ChatKind.Reply, BarrelText(c)));
            return true;
        }
        if (held.Id != ItemIds.Bucket) return false;
        var feet = s.Position.ToBlockPos();
        bool water = HoldsWater(pos) || HoldsWater(pos.Offset(0, 1, 0)) || Waters.IsWet(_world, feet) || Waters.IsWet(_world, feet.Offset(0, -1, 0));
        if (!water) return false;
        SwapOneHeld(s, Back(IsSeaAt(pos, feet) ? Larder.SeaBucket(liters) : Barrels.Bucket(ItemIds.WaterLiquid, liters)));
        if (liters == Barrels.BucketLiters) ScoopSource(pos, feet); // GameServer.Water.cs; ein einzelner Liter und der Krug lassen die Quelle stehen
        EmitSound(Sound.BucketFill, pos.Center);
        SendInventory(s);
        return true;
    }

    /// <summary>So viele Liter schöpft oder gießt der Eimer mit einem Klick: alles, was geht, mit Strg einen einzigen.</summary>
    private static int LitersPerClick(PlayerSession s) => s.UseMany ? 1 : Barrels.BucketLiters;

    /// <summary>Ein Takt am Fass: mischen, sobald jemand etwas hineingelegt hat.</summary>
    private bool TickBarrel(BlockContainer c)
    {
        if (IceVessels.HasIce(c.Slots, IceVessels.Barrel)) return false; // solange Eis darin liegt, ruht alles andere
        if (Larder.MixBrine(c.Slots) || Barrels.Mix(c.Slots)) return true;
        if (TickBrew(c) is { } brewed) return brewed; // Rezepte mit Wartezeit (GameServer.Brewing.cs)
        if (TickCure(c) is { } cured) return cured; // Pökeln und Einlegen (GameServer.Curing.cs)
        if (Drinks.ByLiquid(c.Slots[Barrels.LiquidSlot].Id) is { Ferments: not 0 } juice) return TickFerment(c, juice);
        return TickCurd(c);
    }

    /// <summary>
    /// Saft wird im Fass zu Wein, Würze zu Bier (Dauer und Ausbeute in <see cref="Drinks"/>). Gezählt wird nach dem Kalender
    /// (<see cref="BlockContainer.Timer"/> = Spieltag, seit dem es steht), also auch, wenn niemand in der Nähe war.
    /// </summary>
    private bool TickFerment(BlockContainer c, Drinks.Drink juice)
    {
        if (c.Timer <= 0) c.Timer = _calendar.TotalDays;
        c.Progress = System.Math.Clamp((_calendar.TotalDays - c.Timer) * 24 / juice.Hours, 0, 1);
        int liters = c.Slots[Barrels.LiquidSlot].Count / juice.Per;
        if (c.Progress < 1 || liters == 0) return false; // zu wenig für einen Liter: bleibt stehen
        c.Slots[Barrels.LiquidSlot] = new ItemStack(juice.Ferments, liters);
        c.Timer = c.Progress = 0;
        return true;
    }

    /// <summary>
    /// Milch mit etwas Eingelegtem wird zu Quark: nach <see cref="Dairy.CurdHours"/> Spielstunden je <see cref="Dairy.CurdLiters"/> Liter und Stück
    /// Eingelegtem <see cref="Dairy.QuarkPerBatch"/> Quark. Gezählt wird wie beim Wein nach dem Kalender; ein Fass aus einem alten Stand kennt nur seinen
    /// Fortschritt, daraus folgt der Beginn.
    /// </summary>
    private bool TickCurd(BlockContainer c)
    {
        var tank = c.Slots[Barrels.LiquidSlot];
        var starter = c.Slots[Barrels.InputSlot];
        if (tank.Id != ItemIds.MilkLiquid || Dairy.CurdLack(tank.Count, starter).Length > 0) { c.Timer = c.Progress = 0; return false; }
        if (c.Timer <= 0) c.Timer = _calendar.TotalDays - c.Progress * Dairy.CurdHours / 24;
        c.Progress = System.Math.Clamp((_calendar.TotalDays - c.Timer) * 24 / Dairy.CurdHours, 0, 1);
        if (c.Progress < 1) return false;
        var output = c.Slots[Barrels.OutputSlot];
        if (!output.IsEmpty && output.Id != ItemIds.Quark) return false;
        int batches = System.Math.Min(System.Math.Min(tank.Count / Dairy.CurdLiters, starter.Count), (ItemRegistry.MaxStack(ItemIds.Quark) - output.Count) / Dairy.QuarkPerBatch);
        if (batches <= 0) return false;
        int n = batches * Dairy.QuarkPerBatch;
        c.Slots[Barrels.OutputSlot] = output.IsEmpty ? new ItemStack(ItemIds.Quark, n) : output.WithCount(output.Count + n);
        c.Slots[Barrels.InputSlot] = starter.Count > batches ? starter.WithCount(starter.Count - batches) : ItemStack.Empty;
        int rest = tank.Count - batches * Dairy.CurdLiters;
        c.Slots[Barrels.LiquidSlot] = rest > 0 ? tank.WithCount(rest) : ItemStack.Empty;
        c.Timer = c.Progress = 0;
        return true;
    }

    /// <summary>Warum nichts mehr hineingeht: das Fass ist voll, oder (Wodka) es fasst weniger, weil aus jedem Liter beim Ansetzen mehr wird.</summary>
    private static string BarrelFullText(ushort liquid) => Barrels.CapacityOf(liquid) < Barrels.Liters
        ? $"Das Fass ist voll: {Barrels.LiquidName(liquid)} wird beim Ansetzen mehr, es fasst davon nur {Barrels.CapacityOf(liquid)} l."
        : "Das Fass ist voll.";

    private static string BarrelText(BlockContainer c)
    {
        var tank = c.Slots[Barrels.LiquidSlot];
        if (IceVessels.HasIce(c.Slots, IceVessels.Barrel)) return $"Fass: {IceVessels.ContentLine(c.Slots[Barrels.IceSlot], c.Slots[Barrels.SnowSlot], tank)}.";
        string brew = Barrels.BrewText(c.Slots, c.Progress);
        if (tank.IsEmpty) return brew.Length > 0 ? $"Fass: {brew}" : "Fass: leer.";
        if (tank.Count > Barrels.CapacityOf(tank.Id)) return $"Fass: {tank.Count} l {Barrels.LiquidName(tank.Id)}. Zu viel zum Ansetzen: höchstens {Barrels.CapacityOf(tank.Id)} l, der Rest muss heraus."; // etwa aus einem alten Stand
        string curd = tank.Id != ItemIds.MilkLiquid ? "" : Dairy.CurdLack(tank.Count, c.Slots[Barrels.InputSlot]) is { Length: > 0 } lack ? " " + lack
            : c.Progress < 1 ? " " + Dairy.CurdText(c.Progress) : " Quark wartet: Platz im Ergebnisfeld nötig.";
        string wine = Drinks.ByLiquid(tank.Id) is not { Ferments: not 0 } juice ? ""
            : tank.Count < juice.Per ? $" {Barrels.LiquidName(juice.Ferments)} erst ab {juice.Per} l."
            : $" {Barrels.LiquidName(juice.Ferments)} in {(1 - c.Progress) * juice.Hours / 24:0.0} Spieltagen"
              + (juice.Per > 1 ? $" ({tank.Count / juice.Per} l)." : ".");
        string cure = Larder.CureText(c.Slots, c.Progress);
        return $"Fass: {tank.Count} l {Honey.LiquidName(tank)}.{curd}{wine}{(cure.Length > 0 ? " " + cure : "")}{(brew.Length > 0 ? " " + brew : "")}";
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Für Tests und den Probelauf: den Kalender so viele Tage vorstellen (etwa für die Gärung).</summary>
    public void PassDaysForTest(double days) => RunOnTick(() =>
    {
        _calendar.TotalDays += days;
        TotalDays = _calendar.TotalDays;
        foreach (var p in _players.Values) p.Conn.Send(new TimeMsg(_calendar.TotalDays, (float)_pace));
    });

    /// <summary>Für Tests: was im Fass ist (Zutat, Ergebnis, Flüssigkeit).</summary>
    public (ItemStack Input, ItemStack Output, ItemStack Liquid)? BarrelForTest(BlockPos pos)
    {
        (ItemStack, ItemStack, ItemStack)? result = null;
        RunOnTick(() =>
        {
            if (ContainerAt(pos) is { Kind: ContainerKind.Barrel } c)
                result = (c.Slots[Barrels.InputSlot], c.Slots[Barrels.OutputSlot], c.Slots[Barrels.LiquidSlot]);
        });
        return result;
    }
}
