using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    /// <summary>Eis und Schnee zum Mitnehmen (<see cref="Melting"/>). Ganze Eisblöcke gibt es nicht als Gegenstand (Wunsch des Nutzers).</summary>
    public const ushort IceLump = IceItemsFrom, Snow = IceItemsFrom + 1;

    /// <summary>Holzeimer mit Eis, Schnee und Schmelzwasser; was darin ist, steht in seinen Zahlen (<see cref="IceVessels.Pack"/>).</summary>
    public const ushort IceBucket = IceItemsFrom + 2;
}

/// <summary>
/// Gruppe „Kühlen ohne Strom“ (<see cref="Icebox"/>): Gegenstände (3520–3559), Rezepte (2800–2849) und Kurztexte. Alle Zahlen vorläufig (Claude).
/// </summary>
public static class IceItems
{
    /// <summary>Alle Gegenstände der Gruppe. Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Ids = [ItemIds.IceLump, ItemIds.Snow, ItemIds.IceBucket];

    /// <summary>So viele Stück passen in einen Stapel.</summary>
    public static int Stack => ItemRegistry.MaxStack(ItemIds.IceLump);

    /// <summary>Eisklumpen aus einem Block Eis und aus einer Eisscholle (von, bis).</summary>
    public const int LumpsPerBlock = 4, LumpsPerFloe = 1, LumpsPerFloeMost = 2;

    /// <summary>Schnee aus einer dünnen Schicht und aus einem Block Firn; beides nur mit einer Schaufel.</summary>
    public const int SnowPerLayer = 1, SnowPerFirn = 4;

    /// <summary>Gibt dieser Block nur mit der Schaufel Schnee her?</summary>
    public static bool OnlyShoveled(ushort block) => SnowLayers.Is(block) || block == BlockIds.Firn;

    /// <summary>Eis in jeder Form: ganze Blöcke und Schollen.</summary>
    public static bool IsIceBlock(ushort block) => BlockIds.IsIce(block) || IceFloes.Is(block);

    public static IEnumerable<ItemDef> Defs() =>
    [
        new(ItemIds.IceLump, "ice_lump", "Eisklumpen", Modern.IconTile(ItemIds.IceLump)),
        new(ItemIds.Snow, "snow", "Schnee", Modern.IconTile(ItemIds.Snow)),
        new(ItemIds.IceBucket, "ice_bucket", "Eimer mit Eis", Modern.IconTile(ItemIds.IceBucket)),
    ];

    public static IEnumerable<Recipe> Recipes()
    {
        static Recipe R(int id, ushort output, int count, string shape, params (ushort Item, int Count)[] parts) =>
            new(id, new ItemStack(output, count), [.. parts.Select(p => p.Item)]) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] };

        const ushort boards = Items.Recipes.AnyBoard, straw = ItemIds.DryGrass; // 2800 war der Eisbottich, die Nummer bleibt frei
        yield return R(2801, BlockIds.IceChest, 1, "###/###/###", (boards, 1), (boards, 1), (boards, 1), (boards, 1), (straw, 4), (boards, 1), (boards, 1), (boards, 1), (boards, 1)); // die Truhe, mit Trockengras ausgestopft
        yield return R(2802, BlockIds.IceCabinet, 1, "###/###/###", (boards, 2), (ItemIds.IronPlate, 1), (boards, 2), (boards, 2), (straw, 6), (boards, 2), (boards, 2), (ItemIds.IronPlate, 1), (boards, 2));
    }

    /// <summary>Wozu man es braucht (<see cref="ItemCatalog.OtherUses"/>), null für alles andere.</summary>
    public static string? Use(ushort id) => id switch
    {
        ItemIds.IceLump => $"Kühlt Eistruhe und Eisschrank, im Fass oder Eimer den ganzen Raum. Bei Frost hält er, bei {Heat.Ambient:0} °C schmilzt von jedem Stapel alle {Melting.IceHours:0} Spielstunden einer",
        ItemIds.Snow => $"Kühlt wie Eis, schmilzt aber schneller: bei {Heat.Ambient:0} °C von jedem Stapel {(Melting.SnowHours == 1 ? "jede Spielstunde" : $"alle {Melting.SnowHours:0} Spielstunden")} eine Handvoll",
        _ => null,
    };

    /// <summary>Kurztext der Möbel im Nachschlagewerk.</summary>
    public static string Help(ushort id) => id switch
    {
        BlockIds.IceChest => $"Eine Truhe mit {Icebox.ChestSlots} Feldern und einem Fach für Eis oder Schnee. Solange welches darin liegt, hat sie innen {Icebox.ChestTemperature:0} °C "
                             + "und Essen hält länger",
        BlockIds.IceCabinet => $"Ein Schrank mit {Icebox.CabinetSlots} Feldern und einem Eisfach, innen mit Blech ausgeschlagen. Mit Eis hat er {Icebox.CabinetTemperature:0} °C, "
                               + $"und das Eis hält {(Icebox.CabinetKeeps == 2 ? "doppelt" : $"{Icebox.CabinetKeeps:0}-mal")} so lange wie in der Eistruhe",
        _ => "",
    };

    /// <summary>Wo man es findet (<see cref="ItemCatalog.Source"/>), null für alles andere.</summary>
    public static string? Source(ushort id) => id switch
    {
        ItemIds.IceLump => $"Eis auf gefrorenen Gewässern hacken: {LumpsPerBlock} je Block, von Hand oder schneller mit der Spitzhacke. Eisschollen geben {LumpsPerFloe} bis {LumpsPerFloeMost}. "
                           + "Im Winter frieren viele Seen und Flüsse zu, danach liegt Eis nur noch weit im Norden",
        ItemIds.Snow => $"Mit einer Schaufel, auch aus Feuerstein: {SnowPerLayer} je Schneeschicht, {SnowPerFirn} je Block Firn. Firn liegt auf hohen Bergen auch im Sommer, in kalten Gegenden schon tiefer",
        _ => null,
    };
}

/// <summary>
/// Schmelzen von Eis und Schnee. Je Stapel schmilzt immer nur ein Stück auf einmal, im Verhältnis zur Temperatur, unter dem Gefrierpunkt nie.
///
/// <para>In <see cref="ItemStack.Data"/> steht, welcher Anteil je Stück im Mittel schon geschmolzen ist (<see cref="Whole"/> = ein ganzes). So bleibt beim
/// Teilen und Zusammenlegen gleich viel Eis übrig: Geteilte Stapel behalten den Anteil, zusammengelegte mitteln ihn nach Stückzahl wie die Frische beim Essen
/// (<see cref="Farming.MergedData"/>).</para>
/// </summary>
public static class Melting
{
    public const int Whole = 100_000_000;

    /// <summary>So viele Spielstunden braucht ein Stück bei <see cref="Heat.Ambient"/>, um zu schmelzen (im Gepäck und in offenen Behältern).</summary>
    public const double IceHours = 2, SnowHours = 1;

    public static bool Is(ushort id) => id is ItemIds.IceLump or ItemIds.Snow || id == Content.Thrown.ThrownItems.Snowball; // Schneeball (Content/Thrown)

    public static double HoursAtAmbient(ushort id) => id == ItemIds.Snow ? SnowHours : id == Content.Thrown.ThrownItems.Snowball ? Content.Thrown.ThrownItems.SnowballHours : IceHours;

    /// <summary>Wie schnell es bei dieser Temperatur schmilzt: 1 bei <see cref="Heat.Ambient"/>, ein Viertel im Keller, 0 bei Frost.</summary>
    public static double Speed(double temperature) => System.Math.Max(0, temperature / Heat.Ambient);

    /// <summary>So viele Stunden hält etwas, das bei <see cref="Heat.Ambient"/> <paramref name="hours"/> hält; bei Frost unendlich lange.</summary>
    public static double HoursAt(double hours, double temperature) => Speed(temperature) is > 0 and var speed ? hours / speed : double.PositiveInfinity;

    /// <summary>Wie viel vom ganzen Stapel schon geschmolzen ist, in Stücken.</summary>
    public static double Gone(ItemStack s) => s.Count * (System.Math.Clamp(s.Data, 0, Whole) / (double)Whole);

    /// <summary>Wie viel Eis der Stapel noch ist, in Stücken.</summary>
    public static double Left(ItemStack s) => s.IsEmpty ? 0 : s.Count - Gone(s);

    /// <summary>Der Stapel, nachdem <paramref name="pieces"/> Stück davon geschmolzen sind (auch Bruchteile und mehrere auf einmal).</summary>
    public static ItemStack After(ItemStack s, double pieces)
    {
        if (s.IsEmpty || !Is(s.Id) || !(pieces > 0)) return s;
        double gone = Gone(s) + pieces;
        if (gone >= s.Count) return ItemStack.Empty;
        int whole = (int)gone, count = s.Count - whole;
        return s with { Count = count, Data = (int)System.Math.Round((gone - whole) / count * Whole) };
    }

    /// <summary>Der Stapel nach so vielen Spielminuten offen an der Luft.</summary>
    public static ItemStack After(ItemStack s, double temperature, double minutes) =>
        s.IsEmpty || !Is(s.Id) ? s : After(s, minutes / 60 / HoursAt(HoursAtAmbient(s.Id), temperature));

    /// <summary>Mittlerer Anteil zweier zusammengelegter Stapel (<see cref="Farming.MergedData"/>).</summary>
    internal static int Merged(ItemStack a, ItemStack b) =>
        (int)System.Math.Round((Gone(a) + Gone(b)) / System.Math.Max(1, a.Count + b.Count) * Whole);

    /// <summary>
    /// Ein Vorrat, von dem immer nur ein Stück schmilzt, das hinterste Feld zuerst: Es vergehen <paramref name="hours"/> Spielstunden, ein Stück hält
    /// <paramref name="each"/>. Gibt zurück, wie viele Stunden davon kein Eis mehr da war.
    /// </summary>
    public static double Drain(ItemStack[] slots, int first, int count, double hours, Func<ushort, double> each)
    {
        for (int i = first + count - 1; i >= first && hours > 0; i--)
        {
            var s = slots[i];
            if (s.IsEmpty || !Is(s.Id)) continue;
            double one = each(s.Id), lasts = Left(s) * one;
            if (lasts > hours)
            {
                slots[i] = After(s, hours / one);
                return 0;
            }
            slots[i] = ItemStack.Empty;
            hours -= lasts;
        }
        return System.Math.Max(0, hours);
    }

    /// <summary>So viele Spielstunden reicht der Vorrat noch (<see cref="Drain"/>); unendlich, wenn nichts schmilzt, 0 ohne Eis.</summary>
    public static double HoursLeft(ItemStack[] slots, int first, int count, Func<ushort, double> each)
    {
        double hours = 0;
        for (int i = first; i < first + count; i++)
            if (!slots[i].IsEmpty && Is(slots[i].Id)) hours += Left(slots[i]) * each(slots[i].Id);
        return hours;
    }

    // ---------------- Anzeige ----------------

    /// <summary>Wie weit das eine Stück ist, das gerade schmilzt (0 bis 99 %).</summary>
    public static int Percent(ItemStack s) => System.Math.Min(99, (int)(Gone(s) * 100 + 1e-6));

    /// <summary>Sieht man, dass sich etwas getan hat (weniger Stücke oder ein neues Zwanzigstel)?</summary>
    public static bool Shows(ItemStack before, ItemStack after) => before.Count != after.Count || before.Id != after.Id || Percent(before) / 5 != Percent(after) / 5;

    /// <summary>Name mit Zustand: „Eisklumpen (zu 40 % geschmolzen)“, im Stapel „(ein Stück zu 40 % geschmolzen)“.</summary>
    public static string Describe(ItemStack s) =>
        Percent(s) is > 0 and var percent ? $"{ItemRegistry.Get(s.Id).Name} ({(s.Count > 1 ? "ein Stück " : "")}zu {percent} % geschmolzen)" : ItemRegistry.Get(s.Id).Name;
}
