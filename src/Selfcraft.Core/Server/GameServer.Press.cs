using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Getränke, Teil 1: die Obstpresse. Sie hat kein Fenster: mit Früchten in der Hand füllt man den Korb, mit einem Eimer stellt man ihn
/// darunter, die rechte Taste auf der Presse halten dreht die Spindel (wie bei der Handmühle), eine leere Hand nimmt heraus. Mit dem
/// Tonbecher schöpft man aus dem Eimer darunter oder aus einem Fass.
/// </summary>
public sealed partial class GameServer
{
    private const string PressRefusal = "Das kommt nicht in die Presse.";

    /// <summary>Wann zuletzt an welcher Presse gedreht wurde (Takt), solange die Taste gehalten wird.</summary>
    private readonly Dictionary<BlockPos, long> _cranked = new();

    private bool UsePress(PlayerSession s, BlockPos pos, ushort block, bool sneak)
    {
        if (ContainerRules.KindOf(block) != ContainerKind.FruitPress) return false;
        if (ContainerAt(pos) is not { } c) return true;
        var held = s.Inventory.SelectedStack;
        var fruit = c.Slots[Drinks.FruitSlot];
        var bucket = c.Slots[Drinks.BucketSlot];
        if (held.IsEmpty)
        {
            // Gibt es etwas zu drehen, hält man dafür die Taste; herausnehmen geht dann mit Umschalt
            if (!sneak && Drinks.CanPress(fruit, bucket) > 0) return true;
            int slot = !bucket.IsEmpty ? Drinks.BucketSlot : !fruit.IsEmpty ? Drinks.FruitSlot : -1;
            if (slot < 0) return Reply(s, "Die Presse ist leer.");
            var taken = c.Slots[slot];
            c.Slots[slot] = ItemStack.Empty;
            ResetPress(c);
            GiveOrDrop(s, taken, s.Position);
            return true;
        }
        if (Drinks.ByFruit(held.Id) is not null)
        {
            if (!fruit.IsEmpty && fruit.Id != held.Id) return Reply(s, $"In der Presse liegen schon {ItemRegistry.Get(fruit.Id).Name}.");
            int n = System.Math.Min(held.Count, Drinks.PressFruit - fruit.Count);
            if (n <= 0) return Reply(s, "Der Presskorb ist voll.");
            FillBasket(c, held, n); // GameServer.Outlets.cs
            s.Inventory.Take(s.Inventory.Selected, n);
        }
        else if (held.Id == ItemIds.Bucket || Drinks.ByBucket(held.Id) is { Fruit: not 0 })
        {
            if (!bucket.IsEmpty) return Reply(s, "Unter der Presse steht schon ein Eimer.");
            c.Slots[Drinks.BucketSlot] = held.WithCount(1); // nur ein Eimer passt darunter
            s.Inventory.TakeOne(s.Inventory.Selected);
        }
        else if (Content.TinCups.IsEmptyCup(held.Id))
        {
            if (Drinks.ByBucket(bucket.Id) is not { Cup: not 0 } drink) return Reply(s, "Unter der Presse steht noch nichts zu trinken.");
            c.Slots[Drinks.BucketSlot] = Barrels.Left(bucket, Barrels.LitersIn(bucket) - 1);
            FillCup(s, drink.Cup, bucket);
        }
        else if (Barrels.IsBucket(held.Id)) return Reply(s, "Unter die Presse kommt ein leerer Eimer oder einer mit Saft.");
        else return Reply(s, PressRefusal);
        SendInventory(s);
        s.Conn.Send(new ChatMsg(ChatKind.Reply, PressText(c)));
        return true;
    }

    /// <summary>Tonbecher am Fass: ein Liter Getränk aus dem Fass in den Becher.</summary>
    private bool UseCup(PlayerSession s, BlockPos pos, ushort block)
    {
        if (block != BlockIds.Barrel || !Content.TinCups.IsEmptyCup(s.Inventory.SelectedStack.Id)) return false;
        if (ContainerAt(pos) is not { Kind: ContainerKind.Barrel } c) return true;
        var tank = c.Slots[Barrels.LiquidSlot];
        ushort cup;
        if (HealingTinctures.ByLiquid(tank.Id) is { } brew) // Heilmittel: ein Becher davon wird angewendet, nicht getrunken
        {
            if (brew.Cup == 0) return Reply(s, "Das ist noch nicht fertig: es fehlt eine Zutat.");
            cup = brew.Cup;
        }
        else if (Drinks.ByLiquid(tank.Id) is { Cup: not 0 } drink) cup = drink.Cup;
        else return Reply(s, tank.IsEmpty ? "Das Fass ist leer." : "Das kann man noch nicht trinken.");
        c.Slots[Barrels.LiquidSlot] = tank.Count > 1 ? tank.WithCount(tank.Count - 1) : ItemStack.Empty;
        FillCup(s, cup, tank);
        SendInventory(s);
        UpdateViewers(c);
        s.Conn.Send(new ChatMsg(ChatKind.Reply, BarrelText(c)));
        return true;
    }

    private void FillCup(PlayerSession s, Drinks.Drink drink) => FillCup(s, drink.Cup);

    /// <summary>Einen Becher füllen; aus <paramref name="source"/> nimmt Saft und Gegorenes seine Frist mit.</summary>
    private void FillCup(PlayerSession s, ushort cup, ItemStack source = default)
    {
        EmitSound(Sound.Pour, s.Position + new Vec3d(0, 1, 0), 0.6f, 1.3f);
        var held = s.Inventory.SelectedStack;
        s.Inventory.TakeOne(s.Inventory.Selected);
        GiveOrDrop(s, Content.TinCups.Like(held, new ItemStack(cup, 1, Farming.IsPerishable(cup) ? Barrels.SpoilStamp(source) : 0)), s.Position, send: false);
    }

    private static string PressText(BlockContainer c)
    {
        var fruit = c.Slots[Drinks.FruitSlot];
        var bucket = c.Slots[Drinks.BucketSlot];
        string basket = fruit.IsEmpty ? "Korb leer"
            : $"{fruit.Count} {(fruit.Id == ItemIds.Honeycomb && fruit.Count > 1 ? "Honigwaben" : ItemRegistry.Get(fruit.Id).Name)}";
        string below = bucket.IsEmpty ? "kein Eimer darunter"
            : bucket.Id == ItemIds.Bucket ? "leerer Eimer"
            : $"Eimer mit {Barrels.LitersIn(bucket)} l {Honey.LiquidName(bucket)}";
        return $"Presse: {basket}, {below}.";
    }

    /// <summary>Jemand dreht an der Presse (die Meldung kommt, solange die Taste gehalten wird).</summary>
    private void CrankPress(BlockPos pos)
    {
        _cranked[pos] = _workTick;
        ContainerAt(pos); // legt den Behälter an, falls es ihn noch nicht gibt
    }

    /// <summary>Spindel drehen, mit der Hand oder an der Welle von oben: nach <see cref="Drinks.PressSeconds"/> Sekunden läuft der Saft in den Eimer.</summary>
    private bool TickPress(BlockContainer c)
    {
        int hold = (int)System.Math.Ceiling(PowerNet.HandPingSeconds * 1.6 * TicksPerSecond);
        bool byHand = _cranked.TryGetValue(c.Pos, out var last) && _workTick - last <= hold;
        double speed = System.Math.Max(byHand ? 1 : 0, WorksRate(c.Pos));
        if (speed <= 0) return false;
        var fruit = c.Slots[Drinks.FruitSlot];
        var bucket = c.Slots[Drinks.BucketSlot];
        int liters = byHand ? Drinks.CanPress(fruit, bucket) : Drinks.ShaftPresses(fruit, bucket);
        if (liters == 0) return false;
        c.Progress += speed / TicksPerSecond / Drinks.PressSeconds;
        if (c.Progress < 1)
        {
            ushort state = c.Progress < 1.0 / 3 ? BlockIds.FruitPress : c.Progress < 2.0 / 3 ? BlockIds.FruitPressHalf : BlockIds.FruitPressDown;
            if (Facings.Base(_world.GetBlock(c.Pos)) != state)
            {
                SetContainerBlock(c, state);
                EmitSound(Sound.PressCreak, c.Pos.Center);
            }
            return false;
        }
        var drink = Drinks.ByFruit(fruit.Id)!;
        // In alten Spielständen kann ein ganzer Stapel Eimer darunter stehen: die übrigen fallen heraus
        if (bucket.Count > 1) DropFromBlock(c.Pos, bucket.WithCount(bucket.Count - 1));
        var full = Barrels.Bucket(drink.Liquid, Drinks.PressedLiters(bucket) + liters);
        if (Barrels.SpoilStamp(bucket) is var old and not 0) full = full with { Data = old | full.Data }; // Zugepresstes macht den Rest nicht frischer
        c.Slots[Drinks.BucketSlot] = Honey.With(full, Honey.Poured(bucket, fruit));
        int pressed = drink.FruitFor(liters), rest = fruit.Count - pressed;
        // Teil 5: beim Auspressen der Waben bleibt das Wachs (Vintage Story: eines je Wabe)
        if (fruit.Id == ItemIds.Honeycomb)
        {
            var wax = new ItemStack(ItemIds.Beeswax, pressed);
            if (byHand) GiveWax(c.Pos, wax);
            else DropFromBlock(c.Pos, wax); // an der Welle steht niemand daneben
        }
        c.Slots[Drinks.FruitSlot] = rest > 0 ? fruit.WithCount(rest) : ItemStack.Empty;
        ResetPress(c);
        EmitSound(Sound.Pour, c.Pos.Center);
        return true;
    }

    /// <summary>Das Wachs bekommt, wer am nächsten an der Presse steht; ist niemand da, liegt es daneben.</summary>
    private void GiveWax(BlockPos pos, ItemStack wax)
    {
        var near = _players.Values.Where(p => !p.Dead && !Spectating(p) && (p.Position - pos.Center).Length <= ContainerReach)
            .OrderBy(p => (p.Position - pos.Center).Length).FirstOrDefault();
        if (near is null) DropFromBlock(pos, wax);
        else GiveOrDrop(near, wax, near.Position);
    }

    private void ResetPress(BlockContainer c)
    {
        c.Progress = 0;
        _cranked.Remove(c.Pos);
        if (Facings.Base(_world.GetBlock(c.Pos)) != BlockIds.FruitPress) SetContainerBlock(c, BlockIds.FruitPress);
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Für Tests: was in der Presse liegt und wie weit die Spindel zu ist (0–1).</summary>
    public (ItemStack Fruit, ItemStack Bucket, double Progress)? PressForTest(BlockPos pos)
    {
        (ItemStack, ItemStack, double)? result = null;
        RunOnTick(() =>
        {
            if (ContainerAt(pos) is { Kind: ContainerKind.FruitPress } c)
                result = (c.Slots[Drinks.FruitSlot], c.Slots[Drinks.BucketSlot], c.Progress);
        });
        return result;
    }
}
