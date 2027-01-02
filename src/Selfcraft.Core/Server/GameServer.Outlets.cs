using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Anschlüsse von Geräten, die man sonst von Hand leert und füllt: Lehmbackofen, Zementationsofen, Steinsarg, Waschmaschine, Räucher- und
/// Trockengestell, Reuse, Butterfass und Obstpresse geben Greifer, Trichter und Schraube nur, was fertig ist. In Gestelle, Reuse und Presse legen
/// Greifer, Band, Trichter und Rutsche auch nach. Die Hand arbeitet überall wie zuvor.
/// </summary>
public sealed partial class GameServer
{
    // ---------------- Abgeben ----------------

    /// <summary>In welchen Feldern gerade etwas Fertiges liegt; null, wenn das Gerät hier keine eigene Regel hat.</summary>
    private IEnumerable<int>? FinishedIn(BlockContainer c) => c.Kind switch
    {
        // Rohes und halb Gebackenes bleibt liegen, ebenso Werkzeug, das im Ofen anlässt: das nimmt der Schmied selbst heraus
        ContainerKind.Oven => Ready(c, s => !Baking.Bakes(s.Id) && !Hardening.HoldsHeat(s.Id)),
        ContainerKind.Cementation => Ready(c, s => s.Id == ItemIds.BlisterSteel),
        ContainerKind.Coffin => CoffinCovered(c.Pos) ? [] : Ready(c, s => s.Id == ItemIds.BlisterSteel), // unter Deckeln kommt niemand heran
        ContainerKind.WashingMachine => Ready(c, s => !Laundry.IsDyed(s)),
        ContainerKind.SmokeRack or ContainerKind.DryRack => Ready(c, s => !HangsRaw(c, s.Id)),
        ContainerKind.FruitPress => Ready(c, s => Drinks.PressedLiters(s) >= Barrels.BucketLiters),
        PreserveIds.KettleKind => KettleFinished(c), // Paket Preserves
        _ => null,
    };

    private static IEnumerable<int> Ready(BlockContainer c, Func<ItemStack, bool> finished) =>
        ContainerRules.OutputSlots(c.Kind).Where(i => i < c.Slots.Length && !c.Slots[i].IsEmpty && finished(c.Slots[i]));

    /// <summary>So geht ein Stück aus dem Gerät: Brot verliert den angefangenen Backstand, damit es sich stapelt (wie in der Hand).</summary>
    private static ItemStack HandedOut(BlockContainer c, ItemStack s) => c.Kind == ContainerKind.Oven ? Baking.Taken(s) : s;

    /// <summary>Ein Gerät ohne Fenster zeigt, dass etwas fehlt.</summary>
    private void OutletTaken(BlockContainer c)
    {
        switch (c.Kind)
        {
            case ContainerKind.SmokeRack or ContainerKind.DryRack:
                for (int i = 0; i < c.Slots.Length; i++)
                    if (c.Slots[i].IsEmpty) c.Smoke?.Clear(i);
                ShowRack(c);
                break;
            case ContainerKind.FishTrap: ShowTrap(c); break;
            case ContainerKind.Churn: ShowChurn(c); break;
            case ContainerKind.FruitPress: ResetPress(c); break;
            case PreserveIds.KettleKind or PreserveIds.SeamerKind: ShowNow(c, PreservesDisplay(c)); break;
        }
    }

    private void ShowRack(BlockContainer c)
    {
        if (c.Kind == ContainerKind.DryRack) ShowDrying(c);
        else ShowSmoke(c);
    }

    // ---------------- Nachlegen ----------------

    /// <summary>Greifer, Band oder Trichter bringen etwas an ein Gerät, das man sonst nur von Hand füllt. Gibt den Rest zurück; null, wenn das Gerät hier keine eigene Regel hat.</summary>
    private ItemStack? FeedDevice(BlockContainer c, ItemStack stack) => c.Kind switch
    {
        ContainerKind.FruitPress => FeedPress(c, stack),
        ContainerKind.SmokeRack or ContainerKind.DryRack => FeedRack(c, stack),
        ContainerKind.FishTrap => FeedTrap(c, stack),
        _ => null,
    };

    /// <summary>In den Korb kommt dieselbe Frucht, die schon darin liegt, unter den Ausguss ein leerer Eimer.</summary>
    private static ItemStack FeedPress(BlockContainer c, ItemStack stack)
    {
        if (stack.Id == ItemIds.Bucket)
        {
            if (!c.Slots[Drinks.BucketSlot].IsEmpty) return stack;
            c.Slots[Drinks.BucketSlot] = stack.WithCount(1);
            return stack.WithCount(stack.Count - 1);
        }
        var fruit = c.Slots[Drinks.FruitSlot];
        if (Drinks.ByFruit(stack.Id) is null || !fruit.IsEmpty && fruit.Id != stack.Id) return stack;
        int n = System.Math.Min(stack.Count, Drinks.PressFruit - fruit.Count);
        if (n <= 0) return stack;
        FillBasket(c, stack, n);
        return stack.WithCount(stack.Count - n);
    }

    /// <summary>Früchte in den Presskorb: gemischt gilt das ältere Verfallsdatum, aus verschiedenen Waben wird Wiesenhonig.</summary>
    private static void FillBasket(BlockContainer c, ItemStack held, int n)
    {
        var fruit = c.Slots[Drinks.FruitSlot];
        int data = fruit.Data == 0 ? held.Data : held.Data == 0 ? fruit.Data : System.Math.Min(fruit.Data, held.Data);
        c.Slots[Drinks.FruitSlot] = Honey.With(held with { Count = fruit.Count + n, Data = data }, Honey.Poured(fruit, held));
    }

    /// <summary>An die Haken kommt nur, was sich hier räuchern oder trocknen lässt.</summary>
    private ItemStack FeedRack(BlockContainer c, ItemStack stack)
    {
        if (!HangsRaw(c, stack.Id)) return stack;
        int left = HangUp(c, stack, stack.Count);
        if (left < stack.Count) ShowRack(c);
        return stack.WithCount(left);
    }

    /// <summary>Hängt bis zu <paramref name="many"/> Stück auf; gibt zurück, wie viele keinen Haken fanden.</summary>
    private static int HangUp(BlockContainer c, ItemStack held, int many)
    {
        var smoke = c.Smoke ??= new SmokeState();
        int left = many;
        while (left > 0 && HookFor(c, smoke, held) is >= 0 and var hook)
        {
            var there = c.Slots[hook];
            int have = there.IsEmpty ? 0 : there.Count, put = System.Math.Min(left, HookLimit(c, held.Id) - have);
            var added = held.WithCount(put);
            smoke.Hours[hook] = have == 0 ? 0 : smoke.Hours[hook] * have / (have + put); // was neu dazukommt, muss erst aufholen
            c.Slots[hook] = held.WithCount(have + put) with { Data = have == 0 ? held.Data : Farming.MergedData(there, added) };
            smoke.Raw[hook] = held.WithCount(have + put) with { Data = 0 };
            left -= put;
        }
        return left;
    }

    /// <summary>Köder für die Reuse, eine Sorte zur Zeit.</summary>
    private ItemStack FeedTrap(BlockContainer c, ItemStack stack)
    {
        var bait = c.Slots[Angling.TrapBaitSlot];
        if (!Angling.FitsTrap(stack.Id) || !bait.IsEmpty && (!bait.SameKind(stack) || bait.Count >= Angling.TrapBait)) return stack;
        TickTrap(c);
        bait = c.Slots[Angling.TrapBaitSlot]; // inzwischen kann einer den letzten gefressen haben
        int have = bait.IsEmpty ? 0 : bait.Count, put = System.Math.Min(stack.Count, Angling.TrapBait - have);
        c.Slots[Angling.TrapBaitSlot] = stack.WithCount(have + put) with { Data = bait.IsEmpty ? stack.Data : Farming.MergedData(bait, stack.WithCount(put)) };
        if (bait.IsEmpty) c.Timer = _calendar.TotalDays;
        ShowTrap(c);
        return stack.WithCount(stack.Count - put);
    }

    // ---------------- Destille auf dem Herd ----------------

    /// <summary>Steht auf diesem Herd eine Destille, die gerade Hitze braucht? Dann brennt er nicht im Leerlauf, und ein Elektroherd zieht dafür Strom.</summary>
    private bool HeatsStill(BlockPos stove) =>
        _containers.TryGetValue(stove.Offset(0, 1, 0), out var c) && (c.Kind == ContainerKind.Still && StillWants(c) || PantryWantsHeat(stove.Offset(0, 1, 0)) || c.Kind == PreserveIds.KettleKind && KettleWants(c));

    /// <summary>Hat die Destille zu tun, wenn sie Hitze bekommt?</summary>
    private static bool StillWants(BlockContainer c)
    {
        var spirit = c.Slots[Distilling.SpiritSlot];
        ushort target = SpiritOf(c);
        return !c.Slots[Distilling.KettleSlot].IsEmpty && target != 0 && (spirit.IsEmpty || spirit.Id == target) && spirit.Count < Distilling.SpiritLiters;
    }
}
