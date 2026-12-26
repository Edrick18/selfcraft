using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    /// <summary>
    /// Beeren und Stecklinge (<see cref="BerryItems"/>): 1930–1979. Die Heidelbeere behält die Nummer der alten Beere (<see cref="Berries"/>); ab 1930 stehen die anderen in
    /// der Reihenfolge von <see cref="BerryBushes.Kinds"/>, ab 1940 die Stecklinge aller Arten.
    /// </summary>
    public const ushort BerriesFrom = 1930, Cranberries = BerriesFrom, BushCuttings = 1940;

    /// <summary>Frucht des Feigenkaktus.</summary>
    public const ushort CactusFig = 1950;
}

/// <summary>
/// Beeren und Stecklinge der zehn Straucharten (<see cref="BerryBushes"/>), dazu die Kaktusfeige. Wo eine Beere verlangt wird, geht jede: Presse und
/// Rezepte zählen sie alle als <see cref="ItemIds.Berries"/> (<see cref="Canonical"/>), Topf, Pastete und Brot fast alle (<see cref="InFood"/>). Ein Steckling trägt die Eigenschaften seines Strauchs in <see cref="ItemStack.Extra"/>.
/// </summary>
public static class BerryItems
{
    /// <summary>Was wie eine Beere aussieht und schmeckt, die Heidelbeere vorn, die Kaktusfeige hinten. Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Berries = [.. BerryBushes.Kinds.Select(BerryOf), ItemIds.CactusFig];

    public static readonly ushort[] Cuttings = [.. BerryBushes.Kinds.Select(k => (ushort)(ItemIds.BushCuttings + k.Index))];

    /// <summary>Sättigung der Kaktusfeige: dieselbe, die sie als „Beeren“ schon hatte.</summary>
    private const float FigSatiety = 80;

    public static ushort BerryOf(BerryKind kind) => kind.Index == 0 ? ItemIds.Berries : (ushort)(ItemIds.BerriesFrom + kind.Index - 1);

    /// <summary>Die Art dieser Beere, null für die Kaktusfeige und alles andere.</summary>
    public static BerryKind? KindOf(ushort id) =>
        id == ItemIds.Berries ? BerryBushes.Kinds[0] : id >= ItemIds.BerriesFrom && id - ItemIds.BerriesFrom < BerryBushes.Count - 1 ? BerryBushes.Kinds[id - ItemIds.BerriesFrom + 1] : null;

    public static bool IsBerry(ushort id) => id == ItemIds.CactusFig || KindOf(id) is not null;

    /// <summary>Als was diese Beere in Presse und Rezepten zählt: jede als „Beeren“. Alles andere bleibt, was es ist.</summary>
    public static ushort Canonical(ushort id) => IsBerry(id) ? ItemIds.Berries : id;

    /// <summary>Als was sie in Topf, Pastete und Brot zählt: als „Beeren“, nur die Moosbeere bringt dort weniger (<see cref="BerryKind.InMeal"/>) und steht für sich.</summary>
    public static ushort InFood(ushort id) => KindOf(id) is { InMeal: not BerryKind.CommonMeal } ? id : Canonical(id);

    public static BerryKind? CuttingKind(ushort id) =>
        id >= ItemIds.BushCuttings && id - ItemIds.BushCuttings < BerryBushes.Count ? BerryBushes.Kinds[id - ItemIds.BushCuttings] : null;

    public static ItemStack CuttingOf(BerryKind kind, BushTraits traits) => new((ushort)(ItemIds.BushCuttings + kind.Index), 1, 0, (int)traits);

    public static BushTraits TraitsOf(ItemStack cutting) => CuttingKind(cutting.Id) is null ? BushTraits.None : (BushTraits)(byte)cutting.Extra;

    public static IEnumerable<ItemDef> Defs()
    {
        int skins = BerryTiles.Shared(BerryTiles.Skins);
        foreach (var k in BerryBushes.Kinds.Skip(1)) yield return new(BerryOf(k), k.Key, k.Name, skins, new FoodInfo(k.Satiety, FoodGroup.Fruit));
        foreach (var k in BerryBushes.Kinds) yield return new((ushort)(ItemIds.BushCuttings + k.Index), "cutting_" + k.Key, k.Cutting, BerryTiles.Leaf(k));
        yield return new(ItemIds.CactusFig, "cactus_fig", "Kaktusfeige", skins, new FoodInfo(FigSatiety, FoodGroup.Fruit));
    }

    // ---------------- Haltbarkeit ----------------

    /// <summary>So lange lebt ein geschnittener Steckling (Spielstunden), danach ist er nur noch ein Stock.</summary>
    public const double CuttingHours = 360;

    /// <summary>Haltbarkeit für <see cref="Farming.Perish"/>, null für alles andere.</summary>
    public static (double FreshHours, double TransitionHours, double Rot)? Perish(ushort id) =>
        CuttingKind(id) is not null ? (CuttingHours, 0, 0) : IsBerry(id) ? (KindOf(id)?.FreshHours ?? 48, 12, 0.25) : null;

    // ---------------- Texte ----------------

    /// <summary>„Heidelbeersteckling (trägt reich, noch 12 Tage frisch)“; null für alles andere.</summary>
    public static string? Describe(ItemStack s, string fresh)
    {
        if (CuttingKind(s.Id) is not { } kind) return null;
        string traits = BerryBushes.TraitText(TraitsOf(s));
        string more = traits.Length > 0 && fresh.Length > 0 ? traits + ", " + fresh : traits + fresh;
        return more.Length > 0 ? $"{kind.Cutting} ({more})" : kind.Cutting;
    }

    /// <summary>Wo man es findet (<see cref="ItemCatalog.Source"/>), null für alles andere.</summary>
    public static string? Source(ushort id)
    {
        if (id == ItemIds.CactusFig) return "Feigenkakteen in der Wüste abbauen, je Kaktus im Mittel zwei";
        if (KindOf(id) is { } berry) return $"{berry.Bush}: Wenn die Beeren reif sind, die rechte Maustaste halten. {Where(berry)}"
            + (berry.Key == "cranberry" ? " Auch die Zwergsträucher der Tundra tragen manchmal welche" : "");
        if (CuttingKind(id) is { } kind) return $"{kind.Bush}: mit dem Messer in der Hand die rechte Maustaste {BerryBushes.CutSeconds:0} Sekunden halten, einmal im Jahr. Auf Erde, Gras oder Acker setzen, bevor er nach "
            + $"{CuttingHours / 24:0} Tagen vertrocknet. {Where(kind)}";
        return null;
    }

    /// <summary>Wozu man es braucht (<see cref="ItemCatalog.OtherUses"/>), null für alles andere.</summary>
    public static string? Use(ushort id) => IsBerry(id) ? $"Zählt überall als Beere: {Drinks.FruitPerPress} geben in der Obstpresse {Drinks.LitersPerPress} Liter Beerensaft, dazu geht sie in Speiseeis, Farbe und Kranz"
        : CuttingKind(id) is not null ? "Wächst zu einem Strauch mit denselben Eigenschaften wie der, von dem er stammt" : null;

    /// <summary>Wo eine Art wild wächst, aus ihren Zahlen: „Wild bei −2 bis 18 °C im Jahresmittel, im Wald.“</summary>
    public static string Where(BerryKind kind) => $"Wild bei {Degrees(kind.Wild.MinT)} bis {Degrees(kind.Wild.MaxT)} °C im Jahresmittel, {Woods(kind)}.";

    public static string Woods(BerryKind kind) => kind.Wild switch { { MinForest: >= 0.5 } => "im Wald", { MaxForest: <= 0.5 } => "im offenen Land", _ => "im offenen Land und im lichten Wald" };

    /// <summary>Gradzahl mit richtigem Minus.</summary>
    public static string Degrees(double t) => $"{t:0}".Replace('-', '−');
}
