using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

/// <summary>
/// Was man im Fass haltbar macht: <paramref name="Raw"/> wird in <paramref name="Days"/> Spieltagen zu <paramref name="Cured"/>. Je Stück braucht es
/// <paramref name="Salt"/> Salz im trockenen Fass oder <paramref name="Brine"/> Liter Lake.
/// </summary>
public sealed record Cure(ushort Raw, ushort Cured, double Days, int Salt, int Brine);

/// <summary>Wie es um das Pökeln in einem Fass steht.</summary>
public enum CureStand : byte
{
    /// <summary>Im Fass liegt nichts, was man pökelt oder einlegt.</summary>
    None,
    Runs,
    /// <summary>Fertig, aber im Ergebnisfeld liegt noch etwas anderes oder zu viel.</summary>
    Blocked,
    NeedsSalt,
    /// <summary>Fleisch und Fisch pökeln trocken: Die Flüssigkeit muss heraus.</summary>
    NeedsDry,
    NeedsBrine,
}

// Pökeln und Einlegen im Fass (Zahlen vorläufig, Entwurf von Claude)
public static partial class Larder
{
    /// <summary>Feld für das Salz im Fass; hinten angefügt, damit ältere Spielstände passen.</summary>
    public const int BarrelSaltSlot = 3;

    /// <summary>Spieltage bis zum Pökelfleisch und bis zum eingelegten Gemüse (Vintage Story: 480 und 336 Stunden).</summary>
    public const double MeatDays = 20, PickleDays = 14;

    /// <summary>Salz je Stück Fleisch oder Fisch; ein Salz macht so viele Liter Wasser zu Lake; Liter Lake je Stück Gemüse.</summary>
    public const int SaltPerPiece = 2, LitersPerSalt = 2, BrinePerPiece = 1;

    /// <summary>Haltbarkeit in Spielstunden, frisch und am Verderben, wie in Vintage Story (redmeat, fishfillet, pickledvegetable).</summary>
    public const double MeatKeepsHours = 8760, MeatTurnsHours = 4380, PickleKeepsHours = 1800, PickleTurnsHours = 240, SoyKeepsHours = 4320, SoyTurnsHours = 432;

    public static readonly Cure[] Cures =
    [
        new(ItemIds.RawMeat, ItemIds.CuredMeat, MeatDays, SaltPerPiece, 0),
        new(ItemIds.RawPoultry, ItemIds.CuredPoultry, MeatDays, SaltPerPiece, 0),
        new(ItemIds.RawBushmeat, ItemIds.CuredBushmeat, MeatDays, SaltPerPiece, 0),
        new(ItemIds.RawFillet, ItemIds.CuredFish, MeatDays, SaltPerPiece, 0),
        new(ItemIds.Cabbage, ItemIds.Sauerkraut, PickleDays, 0, BrinePerPiece),
        new(ItemIds.Carrot, ItemIds.PickledVegetables, PickleDays, 0, BrinePerPiece),
        new(ItemIds.Onion, ItemIds.PickledVegetables, PickleDays, 0, BrinePerPiece),
        new(ItemIds.Turnip, ItemIds.PickledVegetables, PickleDays, 0, BrinePerPiece),
        new(ItemIds.Parsnip, ItemIds.PickledVegetables, PickleDays, 0, BrinePerPiece),
        new(ItemIds.Soybean, ItemIds.PickledSoybeans, PickleDays, 0, BrinePerPiece),
        new(ItemIds.PumpkinSlice, ItemIds.PickledVegetables, PickleDays, 0, BrinePerPiece),
        new(ItemIds.Fennel, ItemIds.PickledVegetables, PickleDays, 0, BrinePerPiece),
        new(Content.Orchard.OrchardItems.Fruit(Content.Orchard.FruitKind.Olive), ItemIds.PickledVegetables, PickleDays, 0, BrinePerPiece), // Oliven in Lake
    ];

    /// <summary>Kachel, mit der Gepökeltes und Eingelegtes auf dem Brot liegt.</summary>
    public static int ToppingTile(ushort id) => TileOf(id switch
    {
        ItemIds.CuredFish => TileCuredFish,
        ItemIds.Sauerkraut => TileKraut,
        ItemIds.PickledVegetables or ItemIds.PickledSoybeans => TilePickles,
        _ => TileMeatTopping,
    });

    public static Cure? CureOf(ushort raw) => Array.Find(Cures, c => c.Raw == raw);

    /// <summary>Höchstens so viele Stück auf einmal: Das Salz ist ein Stapel, die Lake ein Fass voll.</summary>
    public static int CureLimit(Cure cure) => cure.Salt > 0 ? ItemRegistry.MaxStack(ItemIds.Salt) / cure.Salt : Barrels.Liters / cure.Brine;

    /// <summary>So viel Salz macht so viele Liter Wasser zu Lake.</summary>
    public static int SaltForBrine(int liters) => (liters + LitersPerSalt - 1) / LitersPerSalt;

    private static ItemStack SaltIn(IReadOnlyList<ItemStack> slots) =>
        slots.Count > BarrelSaltSlot && slots[BarrelSaltSlot].Id == ItemIds.Salt ? slots[BarrelSaltSlot] : ItemStack.Empty;

    /// <summary>
    /// Wasser und Salz im Fass werden sofort zu Lake, die ganze Flüssigkeit oder nichts (das Fass fasst nur eine). Gibt zurück, ob sich etwas
    /// geändert hat.
    /// </summary>
    public static bool MixBrine(ItemStack[] slots)
    {
        var tank = slots[Barrels.LiquidSlot];
        var salt = SaltIn(slots);
        if (IceVessels.HasIce(slots, IceVessels.Barrel)) return false; // erst muss das Eis weg sein
        if (tank.Id != ItemIds.WaterLiquid || tank.IsEmpty || SaltForBrine(tank.Count) is var need && salt.Count < need) return false;
        slots[Barrels.LiquidSlot] = new ItemStack(ItemIds.BrineLiquid, tank.Count);
        slots[BarrelSaltSlot] = salt.WithCount(salt.Count - need);
        return true;
    }

    /// <summary>Arbeitet die Flüssigkeit im Fass selbst (Saft gärt, Milch wird Quark)?</summary>
    public static bool IsWorking(ItemStack tank) => !tank.IsEmpty && (tank.Id == ItemIds.MilkLiquid || Drinks.ByLiquid(tank.Id) is { Ferments: not 0 });

    /// <summary>Wie es um das Pökeln steht, und wie viel Salz oder wie viele Liter Lake noch fehlen.</summary>
    public static (CureStand Stand, int Missing) StandOf(IReadOnlyList<ItemStack> slots)
    {
        var raw = slots[Barrels.InputSlot];
        if (raw.IsEmpty || CureOf(raw.Id) is not { } cure) return (CureStand.None, 0);
        var tank = slots[Barrels.LiquidSlot];
        if (cure.Salt > 0)
        {
            if (!tank.IsEmpty) return (CureStand.NeedsDry, 0);
            int salt = raw.Count * cure.Salt - SaltIn(slots).Count;
            if (salt > 0) return (CureStand.NeedsSalt, salt);
        }
        else
        {
            int brine = raw.Count * cure.Brine - (tank.Id == ItemIds.BrineLiquid ? tank.Count : 0);
            if (brine > 0) return (CureStand.NeedsBrine, brine);
        }
        var done = slots[Barrels.OutputSlot];
        bool room = done.IsEmpty || done.Id == cure.Cured && done.Count + raw.Count <= ItemRegistry.MaxStack(cure.Cured);
        return (room ? CureStand.Runs : CureStand.Blocked, 0);
    }

    /// <summary>
    /// Nimmt das Rohe samt Salz oder Lake heraus und legt das Fertige ins Ergebnisfeld; <paramref name="data"/> ist dessen Verfallszeitpunkt. Nur
    /// aufrufen, wenn <see cref="StandOf"/> <see cref="CureStand.Runs"/> sagt.
    /// </summary>
    public static void Finish(ItemStack[] slots, int data)
    {
        var raw = slots[Barrels.InputSlot];
        var cure = CureOf(raw.Id)!;
        var fresh = new ItemStack(cure.Cured, raw.Count, data);
        var done = slots[Barrels.OutputSlot];
        slots[Barrels.OutputSlot] = done.IsEmpty ? fresh : done with { Count = done.Count + raw.Count, Data = Farming.MergedData(done, fresh) };
        slots[Barrels.InputSlot] = ItemStack.Empty;
        if (cure.Salt > 0) slots[BarrelSaltSlot] = slots[BarrelSaltSlot].WithCount(slots[BarrelSaltSlot].Count - raw.Count * cure.Salt);
        else slots[Barrels.LiquidSlot] = slots[Barrels.LiquidSlot].WithCount(slots[Barrels.LiquidSlot].Count - raw.Count * cure.Brine);
    }

    /// <summary>Der Stand in Worten für Fenster und Eimer; leer, wenn es nichts zu pökeln gibt und kein Salz auf Wasser wartet.</summary>
    public static string CureText(IReadOnlyList<ItemStack> slots, double progress)
    {
        var (stand, missing) = StandOf(slots);
        if (stand == CureStand.None)
        {
            var tank = slots[Barrels.LiquidSlot];
            var salt = SaltIn(slots);
            return tank.Id == ItemIds.WaterLiquid && !salt.IsEmpty && SaltForBrine(tank.Count) > salt.Count
                ? $"Für Lake fehlen {SaltForBrine(tank.Count) - salt.Count} Salz." : "";
        }
        if (slots[Barrels.LiquidSlot] is { IsEmpty: false } other && Barrels.For(other.Id, slots[Barrels.InputSlot].Id) is not null) return ""; // liegt in Essig: dazu spricht Barrels.BrewText
        var cure = CureOf(slots[Barrels.InputSlot].Id)!;
        string held = progress > 0 && !IsWorking(slots[Barrels.LiquidSlot]) ? "Angehalten: " : "";
        return stand switch
        {
            CureStand.Runs => $"{ItemRegistry.Get(cure.Cured).Name} in {(1 - progress) * cure.Days:0.0} Spieltagen.",
            CureStand.Blocked => "Wartet: Ergebnisfeld voll.",
            CureStand.NeedsSalt => $"{held}Zum Pökeln fehlen {missing} Salz.",
            CureStand.NeedsDry => $"{held}Fleisch und Fisch pökeln nur im trockenen Fass.",
            _ => $"{held}Zum Einlegen fehlen {missing} l Lake.",
        };
    }

    /// <summary>
    /// Hinter Zutat, Ergebnis, Flüssigkeit und Salz meldet der Server, was im Fass gerade entsteht; die Stückzahl sind die Spielstunden, die es noch dauert.
    /// Leer, wenn nichts läuft. Liegt Eis darin, folgt das (<see cref="IceVessels.Shown"/>).
    /// </summary>
    public const int BarrelMakingSlot = BarrelSaltSlot + 1;

    /// <summary>Eine Zeile zum Fass: was entsteht und wie lange noch, sonst was fehlt, sonst was darin ist.</summary>
    private static string BarrelLine(IReadOnlyList<ItemStack>? shown)
    {
        static string Name(ushort id) => Barrels.LiquidName(id) is { Length: > 0 } liquid ? liquid : ItemRegistry.Get(id).Name;
        if (shown is null || shown.Count <= BarrelMakingSlot) return "Leer";
        if (shown.Count > BarrelMakingSlot + IceVessels.BucketSlots) return IceVessels.IceLine(shown[Barrels.LiquidSlot], [.. shown.Skip(BarrelMakingSlot + 1)]);
        if (shown[BarrelMakingSlot] is { IsEmpty: false } making) return Name(making.Id) is var name ? $"{char.ToUpper(name[0])}{name[1..]}, noch {RestText(making.Count)}" : "";
        if (StandOf(shown).Stand != CureStand.Runs && CureText(shown, 0) is { Length: > 0 } missing) return missing.TrimEnd('.');
        if (Barrels.BrewText(shown, 0) is { Length: > 0 } waits) return waits.TrimEnd('.');
        var parts = new List<string>();
        if (shown[Barrels.OutputSlot] is { IsEmpty: false } done) parts.Add($"{done.Count} {Name(done.Id)}");
        if (shown[Barrels.LiquidSlot] is { IsEmpty: false } tank) parts.Add($"{tank.Count} l {Name(tank.Id)}");
        if (shown[Barrels.InputSlot] is { IsEmpty: false } raw) parts.Add($"{raw.Count} {Name(raw.Id)}");
        if (SaltIn(shown) is { IsEmpty: false } salt) parts.Add($"{salt.Count} Salz");
        return parts.Count > 0 ? string.Join(", ", parts) : "Leer";
    }

    /// <summary>„2,5 Tage“, „1 Tag“, am letzten Tag „8 Stunden“.</summary>
    private static string RestText(int hours) => hours switch { 1 => "1 Stunde", < 24 => $"{hours} Stunden", 24 => "1 Tag", _ => $"{hours / 24.0:0.#} Tage" };

    private static (double FreshHours, double TransitionHours, double Rot)? SaltKeeps(ushort item) => item switch
    {
        ItemIds.CuredMeat or ItemIds.CuredFish or ItemIds.CuredPoultry or ItemIds.CuredBushmeat => (MeatKeepsHours, MeatTurnsHours, 1),
        ItemIds.PickledSoybeans => (SoyKeepsHours, SoyTurnsHours, 0.5),
        ItemIds.PickledVegetables or ItemIds.Sauerkraut => (PickleKeepsHours, PickleTurnsHours, 0.5),
        _ => null,
    };
}
