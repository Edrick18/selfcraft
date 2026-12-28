using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    /// <summary>
    /// Wachstuch und was darin eingewickelt ist. Belegtes Brot, Pastete und Kuchen brauchen ihr ganzes <see cref="ItemStack.Extra"/> für den Belag und haben darum
    /// je eine eigene Kennung, alles andere teilt sich <see cref="WrappedFood"/>.
    /// </summary>
    public const ushort WaxCloth = ApiaryItemsFrom + 4, WrappedFood = ApiaryItemsFrom + 5, WrappedSandwich = ApiaryItemsFrom + 6, WrappedOpenBread = ApiaryItemsFrom + 7,
        WrappedPie = ApiaryItemsFrom + 8, WrappedPieSlice = ApiaryItemsFrom + 9, WrappedCake = ApiaryItemsFrom + 10, WrappedCakeSlice = ApiaryItemsFrom + 11;
}

/// <summary>
/// Wachstuch (Entscheidung des Nutzers): Leinen mit Bienenwachs hält Essen länger frisch, unterwegs wie im Keller. Eingewickelt wird im Handwerksfeld, gegessen
/// direkt daraus. Der Stapel trägt alles bei sich: <see cref="ItemStack.Data"/> bleibt der Verfallszeitpunkt des Essens, in <see cref="ItemStack.Extra"/> stehen
/// Inhalt, Stückzahl und wie abgenutzt das Tuch ist. Reine Regeln, Zahlen vorläufig (Claude).
/// </summary>
public static class Wrapping
{
    /// <summary>So schnell verdirbt es im Tuch: langsamer als offen, schneller als Gemüse im Vorratsgefäß. Es gilt zusätzlich zur Temperatur.</summary>
    public const double Rate = 0.85;

    /// <summary>So oft lässt sich ein Tuch benutzen, und so viele gleiche Stücke passen hinein (Brote, Pasteten und Kuchen einzeln).</summary>
    public const int Uses = 12, Pieces = 4;

    public const int WrapRecipe = 3326, UnwrapRecipe = 3327;

    // Extra: bei WrappedFood Kennung (16 Bit), Stückzahl − 1 (4), Extra des Essens (4); sonst das ganze Extra des Essens, das die Bits 26 bis 29 frei lässt
    private const int CountShift = 16, InnerShift = 20, Nibble = 15, WearShift = 26;

    private static readonly (ushort Food, ushort Wrapped)[] Whole =
    [
        (ItemIds.Sandwich, ItemIds.WrappedSandwich), (ItemIds.OpenBread, ItemIds.WrappedOpenBread), (ItemIds.Pie, ItemIds.WrappedPie), (ItemIds.PieSlice, ItemIds.WrappedPieSlice),
        (ItemIds.Cake, ItemIds.WrappedCake), (ItemIds.CakeSlice, ItemIds.WrappedCakeSlice),
    ];

    /// <summary>Was man oben aus dem Tuch schauen sieht; die Nummer des Bilds ist der Platz + 1 (<c>HiveLooks</c>). Alles andere ist rundum eingeschlagen.</summary>
    public static readonly ushort[] Seen =
    [
        ItemIds.Bread, ItemIds.Loaf, ItemIds.BreadSlice, ItemIds.Cheese, ItemIds.Quark, ItemIds.Egg, ItemIds.CookedEgg, ItemIds.RawMeat, ItemIds.CookedMeat, ItemIds.RawPoultry,
        ItemIds.CookedPoultry, ItemIds.RawFillet, ItemIds.FriedFillet, ItemIds.CuredMeat, ItemIds.CuredFish, ItemIds.Berries, ItemIds.Grapes, ItemIds.PineappleSlice, ItemIds.PumpkinSlice,
        ItemIds.Carrot, ItemIds.Onion, ItemIds.Turnip, ItemIds.Cabbage, ItemIds.Parsnip, ItemIds.Fennel, ItemIds.Cassava, ItemIds.Tallow, ItemIds.Rot,
        .. BerryItems.Berries.Skip(1), .. Breads.Perfect.Skip(1),
    ];

    public static bool Is(ushort id) => id is >= ItemIds.WrappedFood and <= ItemIds.WrappedCakeSlice;

    /// <summary>Was in diesem eigenen Gegenstand steckt; 0 bei <see cref="ItemIds.WrappedFood"/> und allem anderen.</summary>
    public static ushort WholeIn(ushort wrapped) => Whole.FirstOrDefault(w => w.Wrapped == wrapped).Food;

    /// <summary>Lässt sich das einwickeln? Alles Verderbliche, das nicht in Schüssel, Topf oder Becher steckt; Heilmittel und Rohes vor dem Backen nicht.</summary>
    public static bool Fits(ItemStack food) =>
        !food.IsEmpty && !Is(food.Id) && ItemRegistry.Exists(food.Id) && Farming.IsPerishable(food.Id) && Farming.LeftWhenSpoiled(food.Id) == 0 && Healing.Of(food.Id) is null
        && food.Id is not (ItemIds.RawPie or ItemIds.RawCake or ItemIds.Pumpkin or ItemIds.CoolPad) && !Breads.IsDough(food.Id) && !IceCream.IsMix(food.Id)
        // Häute verderben auch, sind aber kein Essen (Paket Chemistry)
        && food.Id is not (ItemIds.Hide or Content.Chemistry.ChemistryItems.SaltedHide or Content.Chemistry.ChemistryItems.OiledHide)
        && !Barrels.IsBucket(food.Id) && !Barrels.IsLiquid(food.Id) && (Whole.Any(w => w.Food == food.Id) || food.Extra is >= 0 and <= Nibble);

    /// <summary>So viele Stücke kommen von diesem Stapel in ein Tuch.</summary>
    public static int Takes(ItemStack food) => Whole.Any(w => w.Food == food.Id) ? 1 : System.Math.Min(food.Count, Pieces);

    /// <summary>Eingewickelt; das Tuch ist danach einmal mehr benutzt.</summary>
    public static ItemStack Wrap(ItemStack food, ItemStack cloth) => Pack(food.WithCount(Takes(food)), System.Math.Min(Uses, cloth.Data + 1));

    private static ItemStack Pack(ItemStack food, int wear) => Whole.FirstOrDefault(w => w.Food == food.Id) is { Wrapped: not 0 } own
        ? new(own.Wrapped, 1, food.Data, food.Extra & ~(Nibble << WearShift) | wear << WearShift)
        : new(ItemIds.WrappedFood, 1, food.Data, food.Id | System.Math.Clamp(food.Count - 1, 0, Nibble) << CountShift | (food.Extra & Nibble) << InnerShift | wear << WearShift);

    /// <summary>Das Essen darin, mit Stückzahl und Verfallszeit. Ein Bündel ohne Angabe (aus dem Kreativ-Inventar) ist ein Brot.</summary>
    public static ItemStack Inside(ItemStack s)
    {
        if (WholeIn(s.Id) is not 0 and var own) return new(own, 1, s.Data, s.Extra & ~(Nibble << WearShift));
        if (s.Id != ItemIds.WrappedFood) return ItemStack.Empty;
        ushort id = (ushort)(s.Extra & 0xFFFF);
        return ItemRegistry.Exists(id) ? new(id, (s.Extra >> CountShift & Nibble) + 1, s.Data, s.Extra >> InnerShift & Nibble) : new(ItemIds.Bread, 1, s.Data);
    }

    /// <summary>Wie oft das Tuch schon benutzt ist, dieses Mal eingeschlossen.</summary>
    public static int WearOf(ItemStack s) => Is(s.Id) ? s.Extra >> WearShift & Nibble : s.Id == ItemIds.WaxCloth ? s.Data : 0;

    /// <summary>Das Tuch, wenn man es auspackt; ist das Wachs abgenutzt, bleibt das Leinen.</summary>
    public static ItemStack ClothOf(ItemStack s) => WearOf(s) >= Uses ? new(ItemIds.Linen, 1) : new(ItemIds.WaxCloth, 1, WearOf(s));

    /// <summary>Ein Stück ist herausgegessen: der Rest im Tuch, nach dem letzten das Tuch.</summary>
    public static ItemStack Less(ItemStack s) => Inside(s) is var food && food.Count > 1 ? Pack(food.WithCount(food.Count - 1), WearOf(s)) : ClothOf(s);

    // ---------------- Verderben ----------------

    /// <summary>Ist der Inhalt verdorben? Das Tuch bleibt heil, man muss es nur auspacken.</summary>
    public static bool IsSpoiled(ItemStack s) => Is(s.Id) && Inside(s).Id == ItemIds.Rot;

    public static ItemStack Spoiled(ItemStack s) => Pack(Farming.Spoiled(Inside(s)), WearOf(s));

    /// <summary>
    /// So viele Minuten verschiebt sich der Verfallszeitpunkt nach hinten, während das Essen um <paramref name="aged"/> Minuten altern würde.
    /// <paramref name="chance"/> (0 bis 1) rundet, damit über viele kleine Schritte nichts verloren geht.
    /// </summary>
    public static int Spared(double aged, double chance) => (int)System.Math.Floor(System.Math.Max(0, aged) * (1 - Rate) + chance);

    /// <summary>Alle so viele gewonnenen Minuten (ein Vierteltag) bekommt der Spieler die neue Frist gemeldet.</summary>
    public const int ShownStep = (int)(Farming.MinutesPerDay / 4);

    // ---------------- Essen und Anzeige ----------------

    /// <summary>Lässt es sich direkt aus dem Tuch essen?</summary>
    public static bool CanEat(ItemStack s) => Is(s.Id) && ItemRegistry.Get(Inside(s).Id).IsFood;

    /// <summary>„Im Wachstuch: 4 × Brot (+240 Sättigung, Getreide, noch 9 Tage frisch)“.</summary>
    public static string Describe(ItemStack s, double? nowMinutes)
    {
        var food = Inside(s);
        if (nowMinutes is { } now && Farming.IsStamped(food)) food = food with { Data = (int)System.Math.Min(int.MaxValue, now + (food.Data - now) / Rate) };
        return $"Im Wachstuch: {(food.Count > 1 ? $"{food.Count} × " : "")}{ItemRegistry.Describe(food, nowMinutes)}";
    }

    /// <summary>Welches Bild das Bündel hat: 0 rundum eingeschlagen, sonst was herausschaut (<see cref="Seen"/>).</summary>
    public static int LookOf(ItemStack s) => s.Id == ItemIds.WrappedFood ? System.Array.IndexOf(Seen, Inside(s).Id) + 1 : 0;

    // ---------------- Handwerksfeld ----------------

    /// <summary>
    /// Wachstuch und Essen allein im Raster: Es wird eingewickelt, so viel hineinpasst. Ein Bündel allein: Es wird ausgepackt, das Tuch kommt dazu
    /// (<see cref="Leftover"/>). Sonst null.
    /// </summary>
    public static Recipe? Match(ReadOnlySpan<ItemStack> grid, int[] take)
    {
        int cloth = -1, food = -1, wrapped = -1, filled = 0;
        for (int i = 0; i < grid.Length; i++)
        {
            if (grid[i].IsEmpty) continue;
            filled++;
            if (grid[i].Id == ItemIds.WaxCloth) cloth = i;
            else if (Is(grid[i].Id)) wrapped = i;
            else if (Fits(grid[i])) food = i;
        }
        if (filled == 1 && wrapped >= 0)
        {
            take[wrapped] = 1;
            return new(UnwrapRecipe, Inside(grid[wrapped]), [grid[wrapped].Id]);
        }
        if (filled != 2 || cloth < 0 || food < 0) return null;
        (take[cloth], take[food]) = (1, Takes(grid[food]));
        return new(WrapRecipe, Wrap(grid[food], grid[cloth]), [ItemIds.WaxCloth, grid[food].Id]) { Amounts = [1, take[food]] };
    }

    /// <summary>Was beim Auspacken neben dem Essen übrig bleibt.</summary>
    public static ItemStack Leftover(Recipe r, ItemStack used) => r.Id == UnwrapRecipe && Is(used.Id) ? ClothOf(used) : ItemStack.Empty;
}
