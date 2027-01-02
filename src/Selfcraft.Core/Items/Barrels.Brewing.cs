using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Wie es um ein Fassrezept steht (<see cref="Barrels.StandOf"/>).</summary>
public enum BrewStand : byte
{
    /// <summary>Zutat und Flüssigkeit ergeben nichts, oder eins von beiden fehlt.</summary>
    None,
    Runs,
    /// <summary>Im Ergebnisfeld liegt etwas anderes, oder es ist voll.</summary>
    Blocked,
    NeedsItems,
    NeedsLiquid,
    /// <summary>Die Flüssigkeit wird mehr und passte dann nicht mehr ins Fass.</summary>
    TooMuch,
    /// <summary>Die Zutat braucht ein trockenes Fass.</summary>
    NeedsDry,
}

/// <summary>Stand, Umwandlung und Anzeige der Fassrezepte; die Rezepte selbst stehen in <see cref="All"/>.</summary>
public static partial class Barrels
{
    /// <summary>
    /// Wie es um Zutat und Flüssigkeit steht, wie viele Ansätze zusammen reifen (Liter, die sich verwandeln, oder so oft, wie Zutat und Flüssigkeit für das
    /// Ergebnis reichen) und wie viele Zutaten oder Liter fehlen oder zu viel sind.
    /// </summary>
    public static (BrewStand Stand, int Batches, int Missing) StandOf(IReadOnlyList<ItemStack> slots)
    {
        var liquid = slots[LiquidSlot];
        var input = slots[InputSlot];
        var output = slots[OutputSlot];
        if (input.IsEmpty) return (BrewStand.None, 0, 0);
        if (For(liquid.IsEmpty ? (ushort)0 : liquid.Id, input.Id) is not { } r)
            return (!liquid.IsEmpty && For(0, input.Id) is not null ? BrewStand.NeedsDry : BrewStand.None, 0, 0);
        if (Content.Wardrobe.HasColorOf(liquid.Id, input)) return (BrewStand.None, 0, 0); // das Kleid hat die Farbe schon
        if (r.OutLiquid != 0)
        {
            // Die ganze Flüssigkeit wird umgewandelt, oder gar nichts
            int n = liquid.Count, missing = r.Need(n) - input.Count;
            if (n * r.OutPerLiter > Liters) return (BrewStand.TooMuch, n, n - Liters / r.OutPerLiter); // das Ergebnis muss ins Fass passen (CapacityOf)
            return missing > 0 ? (BrewStand.NeedsItems, n, missing) : (BrewStand.Runs, n, 0);
        }
        int byItems = input.Count / r.ItemsPerLiter, byLiquid = r.Liquid == 0 ? byItems : liquid.Count / r.PerLiters;
        if (byItems == 0) return (BrewStand.NeedsItems, 0, r.ItemsPerLiter - input.Count);
        if (byLiquid == 0) return (BrewStand.NeedsLiquid, 0, r.PerLiters - liquid.Count);
        return (RoomFor(r, input, output) > 0 ? BrewStand.Runs : BrewStand.Blocked, System.Math.Min(byItems, byLiquid), 0);
    }

    /// <summary>Ausgestopfte Fische behalten die Größe des Fischs, Trophäen ihr Tier und Wolle ihre Feinheit; Verschiedenes passt nicht in ein Feld.</summary>
    private static int Kept(Recipe r, ItemStack input) => Content.TrophyIds.IsStuffed(r.OutItem) || Content.Herdbook.Trophies.Is(r.OutItem) || Content.Wool.Fleece.HasGrade(r.OutItem) ? input.Extra & ~Content.DyeGoods.Flags : 0;

    private static int RoomFor(Recipe r, ItemStack input, ItemStack output) =>
        !output.IsEmpty && (output.Id != r.OutItem || output.Extra != Kept(r, input) || Content.Wool.WoolIds.IsColoured(input.Id) && output.Hue != Content.Wardrobe.FromBath(r.Liquid, input).Hue) ? 0 : (ItemRegistry.MaxStack(r.OutItem) - output.Count) / r.OutPerLiter;

    /// <summary>
    /// Wandelt um, so viel wie möglich, ohne nach der Wartezeit zu fragen. Gibt zurück, ob sich etwas geändert hat.
    /// </summary>
    public static bool Convert(ItemStack[] slots)
    {
        if (StandOf(slots) is not (BrewStand.Runs, var n, _)) return false;
        var liquid = slots[LiquidSlot];
        var input = slots[InputSlot];
        var output = slots[OutputSlot];
        var r = For(liquid.IsEmpty ? (ushort)0 : liquid.Id, input.Id)!;
        int used;
        if (r.OutLiquid != 0)
        {
            used = r.Need(n);
            slots[LiquidSlot] = new ItemStack(r.OutLiquid, n * r.OutPerLiter);
        }
        else
        {
            n = System.Math.Min(n, RoomFor(r, input, output));
            used = n * r.ItemsPerLiter;
            int liters = r.Liquid == 0 ? 0 : n * r.PerLiters;
            slots[LiquidSlot] = liquid.Count > liters ? liquid.WithCount(liquid.Count - liters) : ItemStack.Empty;
            slots[OutputSlot] = output.IsEmpty ? Content.Wardrobe.Carries(input.Id) ? Content.Wardrobe.FromBath(liquid.Id, input) with { Id = r.OutItem, Count = n * r.OutPerLiter, Extra = Content.Wool.WoolIds.IsColoured(input.Id) ? Kept(r, input) : input.Extra } : new ItemStack(r.OutItem, n * r.OutPerLiter, Extra: Kept(r, input)) : output.WithCount(output.Count + n * r.OutPerLiter);
        }
        slots[InputSlot] = input.Count > used ? input.WithCount(input.Count - used) : ItemStack.Empty;
        return true;
    }

    /// <summary>
    /// Der Stand in Worten für Fenster, Eimer und Hinweis: was entsteht, wie viel und wie lange noch, sonst was fehlt; leer, wenn keine Zutat im Fass liegt.
    /// </summary>
    public static string BrewText(IReadOnlyList<ItemStack> slots, double progress)
    {
        var input = slots[InputSlot];
        var tank = slots[LiquidSlot];
        if (input.IsEmpty || !IsIngredient(input.Id)) return "";
        var (stand, batches, missing) = StandOf(slots);
        string name = NameOf(input.Id), held = progress > 0 ? "Angehalten: " : "";
        var r = For(tank.IsEmpty ? (ushort)0 : tank.Id, input.Id);
        switch (stand)
        {
            case BrewStand.Runs:
                string what = r!.OutItem != 0 ? $"{batches * r.OutPerLiter} {NameOf(r.OutItem)}" : $"{batches * r.OutPerLiter} l {LiquidName(r.OutLiquid)}";
                int rest = r.OutItem != 0 ? input.Count / r.ItemsPerLiter - batches : 0;
                return r.Hours == 0 ? "" : $"{what} in {RestText((1 - progress) * r.Hours)}."
                    + (rest > 0 ? $" Für {rest * r.ItemsPerLiter} {name} ist es zu wenig {LiquidName(r.Liquid)}." : "");
            case BrewStand.Blocked:
                return "Wartet: Ergebnisfeld voll.";
            case BrewStand.NeedsItems:
                return $"{held}{(missing == 1 ? "Es fehlt" : "Es fehlen")} {missing} {name}{(r!.OutLiquid != 0 ? $" für {tank.Count} l" : "")}.";
            case BrewStand.NeedsLiquid:
                return $"{held}Es {(missing == 1 ? "fehlt" : "fehlen")} {missing} l {LiquidName(r!.Liquid)}.";
            case BrewStand.TooMuch:
                return $"Zu viel zum Ansetzen: höchstens {CapacityOf(tank.Id)} l, der Rest muss heraus.";
            case BrewStand.NeedsDry:
                return $"{name} braucht ein trockenes Fass.";
            default:
                if (Larder.CureOf(input.Id) is not null) return ""; // gehört ebenso in Salz oder Lake: dazu sagt Larder.CureText das Nötige
                // falsche oder keine Flüssigkeit: sagen, welche es braucht
                var fits = All.Where(x => x.Item == input.Id && x.Liquid != 0).Select(x => DyeItems.KindOf(x.Liquid) == DyeItemKind.Bath || x.Liquid == Content.GlazeIds.PinkBath ? "ein Färbebad" : LiquidName(x.Liquid)).Distinct().ToList();
                if (input.Id == ItemIds.Linen && !tank.IsEmpty && (DyeItems.KindOf(tank.Id) == DyeItemKind.Bath || tank.Id == Content.GlazeIds.PinkBath)) return $"Die Farbe hält erst auf gebeiztem Leinen: vorher in {LiquidName(ItemIds.WeakTan)} legen.";
                return fits.Count > 0 ? $"{name} braucht {string.Join(" oder ", fits)}." : "";
        }
    }

    /// <summary>Restzeit nach „in“: „20 Spielstunden“, ab einem Tag „3,0 Spieltagen“.</summary>
    private static string RestText(double hours) => hours >= 24 ? $"{hours / 24:0.0} Spieltagen"
        : (int)System.Math.Max(1, System.Math.Ceiling(hours - 1e-6)) is var h && h == 1 ? "1 Spielstunde" : $"{h} Spielstunden";

    /// <summary>Die Wartezeit eines Rezepts in Texten: „sofort“, „nach 20 Spielstunden“, „nach 3 Spieltagen“.</summary>
    public static string After(double hours) => hours switch
    {
        0 => "sofort",
        1 => "nach 1 Spielstunde",
        24 => "nach 1 Spieltag",
        _ when hours % 12 == 0 && hours > 24 => $"nach {hours / 24:0.#} Spieltagen",
        _ => $"nach {hours:0.#} Spielstunden",
    };

    /// <summary>Name eines Gegenstands oder Blocks; die Rezepte stehen auch in Texten, bevor alle Namen geladen sind.</summary>
    private static string NameOf(ushort id) => ItemRegistry.Exists(id) ? ItemRegistry.Get(id).Name : "…";

    /// <summary>Der Hinweis im Nachschlagewerk: was ins Fass kommt, wie viel und wie lange.</summary>
    public static string Note(Recipe r)
    {
        string made = r.OutItem != 0 ? $"{(r.OutPerLiter == 1 ? "wird daraus" : "werden daraus")} {r.OutPerLiter} {NameOf(r.OutItem)}" : "";
        if (r.Liquid == 0) return $"{r.ItemsPerLiter} {NameOf(r.Item)} ins Feld „Zutat“ eines trockenen Fasses legen: {After(r.Hours)} {made}.";
        string per = r.PerLiters > 1 ? $"{r.PerLiters} Liter" : "Liter";
        return $"Mit dem Holzeimer {LiquidName(r.Liquid)} ins Fass gießen und je {per} {r.ItemsPerLiter} {NameOf(r.Item)} ins Feld „Zutat“ legen. " + (r.OutLiquid != 0
            ? $"Es muss für die ganze Flüssigkeit reichen; dann wird sie {After(r.Hours)} zu {LiquidName(r.OutLiquid)}"
              + (r.OutPerLiter > 1 ? $" (aus 1 l werden {r.OutPerLiter} l, darum fasst das Fass nur {CapacityOf(r.Liquid)} l {LiquidName(r.Liquid)})" : "")
              + ". Heraus holt man sie mit dem leeren Eimer."
            : $"Je {per} {made}, {After(r.Hours)}.")
            + (r.Hours > 0 ? " Die Zeit läuft nach dem Kalender weiter, auch wenn du weg bist oder schläfst; wer nachlegt, wartet anteilig länger." : "");
    }
}
