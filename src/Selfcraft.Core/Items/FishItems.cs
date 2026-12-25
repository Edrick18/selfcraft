using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    // Fische: 2640–2679. Bis 2659 die ganzen Fische in der Reihenfolge von FishKind, danach was man daraus macht
    public const ushort RawFillet = FishItemsFrom + 20, FriedFillet = FishItemsFrom + 21, FishBones = FishItemsFrom + 22;
}

/// <summary>Gegenstände, Rezepte (1620–1659, 3450–3469) und Kurztexte der Fische (<see cref="Fishes"/>). Mengen und Werte vorläufig.</summary>
public static class FishItems
{
    /// <summary>So viele Arten gab es zuerst: Ihre Symbole stehen vor Filet und Gräten, die der späteren dahinter.</summary>
    public const int FirstKinds = 9;

    /// <summary>Alle Gegenstände der Gruppe; die Reihenfolge ist die ihrer Symbole, Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Ids =
        [.. Fishes.All.Take(FirstKinds).Select(f => f.Item), ItemIds.RawFillet, ItemIds.FriedFillet, ItemIds.FishBones, .. Fishes.All.Skip(FirstKinds).Select(f => f.Item)];

    private static int Icon(ushort id) => Modern.IconTile(id);

    // ---------------- Größe ----------------

    /// <summary>
    /// Größenklasse eines gefangenen Fischs, in <see cref="ItemStack.Extra"/>: <see cref="ItemStack.Data"/> gehört dem Verderb. 0 ist mittel, damit ein
    /// Fisch ohne Angabe ein gewöhnlicher ist. Verschieden große liegen in getrennten Stapeln.
    /// </summary>
    public const int Medium = 0, Small = 1, Big = 2, Huge = 3;

    /// <summary>Ab diesen Größen (1 = mittel) gilt er als mittel, groß und kapital.</summary>
    private const double MediumFrom = 0.85, BigFrom = 1.15, HugeFrom = 1.3;

    public static int SizeClass(double size) => size >= HugeFrom ? Huge : size >= BigFrom ? Big : size >= MediumFrom ? Medium : Small;

    /// <summary>Ein Fisch dieser Klasse ist ungefähr so groß (1 = mittel): für Bild und Filets.</summary>
    public static double SizeOf(int extra) => extra switch { Small => 0.78, Big => 1.2, Huge => 1.4, _ => 1 };

    /// <summary>Der gefangene Fisch als Gegenstand.</summary>
    public static ItemStack Caught(FishDef def, double size) => new(def.Item, 1, 0, SizeClass(size));

    /// <summary>„Großer Barsch“, „Kleine Forelle“, „Kapitales Rotauge“; ein mittlerer heißt nur nach seiner Art.</summary>
    public static string NameOf(ItemStack fish)
    {
        var def = Fishes.OfItem(fish.Id)!;
        string size = fish.Extra switch { Small => "Kleine", Big => "Große", Huge => "Kapitale", _ => "" };
        return size.Length == 0 ? def.Name : $"{size}{def.Ending} {def.Name}";
    }

    public static string Describe(ItemStack fish, string fresh)
    {
        int fillets = FilletsOf(fish);
        return $"{NameOf(fish)} ({fillets} {(fillets == 1 ? "Filet" : "Filets")}{(fresh.Length > 0 ? ", " + fresh : "")})";
    }

    // ---------------- Zerlegen ----------------

    /// <summary>Sättigung der Filets und was eins in Eintopf und Pastete bringt (vorläufig): nahrhaft, aber etwas weniger als Fleisch.</summary>
    public const float RawSatiety = 90, FriedSatiety = 260;

    /// <summary>Knochenmehl aus Gräten.</summary>
    private const ushort BoneMealRecipe = 1630;

    /// <summary>Rezept: ein Fisch dieser Art unter dem Messer. Die ersten neun ab 1620, die späteren ab 3450, dort war mehr Platz.</summary>
    public static ushort CutRecipe(FishKind kind) => (ushort)((int)kind < FirstKinds ? 1620 + (int)kind : 3450 + (int)kind - FirstKinds);

    /// <summary>So viele Filets gibt dieser Fisch; große mehr, wenigstens eins.</summary>
    public static int FilletsOf(ItemStack fish)
    {
        double share = fish.Extra switch { Small => 0.6, Big => 1.4, Huge => 1.8, _ => 1 };
        return System.Math.Max(1, (int)System.Math.Round(Fishes.OfItem(fish.Id)!.Fillets * share, MidpointRounding.AwayFromZero));
    }

    /// <summary>Die Filets aus diesem Fisch. Sie sind so frisch wie er: Zerlegen macht nichts haltbarer.</summary>
    public static ItemStack Cut(ItemStack fish) => new(ItemIds.RawFillet, FilletsOf(fish), fish.Data);

    /// <summary>Das Rezept so, wie es der Fisch im Raster hergibt (<see cref="Items.Recipes.Match"/>); andere Rezepte bleiben, wie sie sind.</summary>
    public static Recipe OfFish(Recipe r, ReadOnlySpan<ItemStack> grid)
    {
        if (r.Output.Id != ItemIds.RawFillet || Fishes.OfItem(r.Inputs[0]) is not { } def || r.Id != CutRecipe(def.Kind)) return r;
        foreach (var s in grid)
            if (!s.IsEmpty && s.Id == def.Item) return r with { Output = Cut(s) };
        return r;
    }

    /// <summary>Dasselbe im Handwerksfeld: Gräten gibt nur das Zerlegen, nicht jedes Rezept mit einem Fisch (das Wachstuch wickelt ihn ein und gibt ihn heil zurück).</summary>
    public static ItemStack Leftover(Recipe r, ItemStack used) => Fishes.OfItem(used.Id) is { } def && r.Id == CutRecipe(def.Kind) ? Leftover(used) : ItemStack.Empty;

    /// <summary>Was vom Fisch übrig bleibt, wenn er zerlegt ist.</summary>
    public static ItemStack Leftover(ItemStack fish) => Fishes.OfItem(fish.Id) is null ? ItemStack.Empty : new ItemStack(ItemIds.FishBones, 1);

    public static IEnumerable<ItemDef> Defs() =>
    [
        .. Fishes.All.Select(f => new ItemDef(f.Item, $"fish_{f.Kind.ToString().ToLowerInvariant()}", f.Name, Icon(f.Item), Stack: 8)),
        new(ItemIds.RawFillet, "raw_fillet", "Rohes Fischfilet", Icon(ItemIds.RawFillet), new FoodInfo(RawSatiety, FoodGroup.Protein)),
        new(ItemIds.FriedFillet, "fried_fillet", "Gebratenes Fischfilet", Icon(ItemIds.FriedFillet), new FoodInfo(FriedSatiety, FoodGroup.Protein)),
        new(ItemIds.FishBones, "fish_bones", "Gräten", Icon(ItemIds.FishBones)),
    ];

    public static IEnumerable<Recipe> Recipes() =>
    [
        // Messer über dem Fisch, wie beim Kürbis; wie viele Filets es wirklich werden, sagt seine Größe (OfFish)
        .. Fishes.All.Select(f => new Recipe(CutRecipe(f.Kind), new ItemStack(ItemIds.RawFillet, f.Fillets), [f.Item], ToolKind.Knife) { Shape = "T/#" }),
        new(BoneMealRecipe, new ItemStack(ItemIds.BoneMeal, 1), [ItemIds.FishBones]),
    ];

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id) => id switch
    {
        ItemIds.RawFillet => "Aus einem ganzen Fisch: im Raster das Messer darüber oder den Fisch auf dem Brotbrett zerlegen. Ab 150 °C gebraten macht es satt, "
                             + "roh gehört es in Eintopf und Pastete.",
        ItemIds.FriedFillet => "Rohes Fischfilet an der Feuerstelle, auf dem Herd oder im Lehmbackofen braten. Schmeckt auch auf dem Brot.",
        ItemIds.FishBones => "Bleiben übrig, wenn ein Fisch zerlegt wird. Zerrieben werden sie zu Knochenmehl für den Acker.",
        _ when Fishes.OfItem(id) is { } fish => $"{WatersOf(fish)}, bei {fish.MinTemp:0} bis {fish.MaxTemp:0} °C. {WayOf(fish.Kind)}Gefangen wird er mit der Angel; "
                                                + "strandet ein Fisch auf dem Trockenen, liest man ihn auf. Mit dem Messer gibt er Filets und Gräten.",
        _ => "",
    };

    /// <summary>Woran man die Art im Wasser erkennt, mit Leerzeichen dahinter; leer, wenn sie nichts Besonderes tut.</summary>
    private static string WayOf(FishKind kind) => kind switch
    {
        FishKind.Eel => "Bei Tag liegt er still am Grund, nachts zieht er umher. ",
        FishKind.Mackerel => "Ihr Schwarm steht nie still. ",
        FishKind.Flounder => "Sie liegt flach auf dem Grund und ist kaum zu sehen. ",
        FishKind.Tuna => "Er zieht schnell durch tiefes Wasser und jagt Heringe und Makrelen; dünne Schnüre reißt er. ",
        FishKind.Butterflyfish => "Er lebt zu zweit an den Korallen. ",
        FishKind.Parrotfish => "Mit seinem Schnabel schabt er an den Korallen. ",
        FishKind.Surgeonfish => "In Scharen weidet er das Riff ab. ",
        FishKind.Anemonefish => "Er bleibt bei seiner Seeanemone und versteckt sich darin. ",
        _ => "",
    };

    /// <summary>„Lebt in Seen und Flüssen“.</summary>
    private static string WatersOf(FishDef fish) => "Lebt in " + (fish.MinTemp >= ReefFrom ? "warmen " : "") + Listed(WaterNames.Where(w => fish.Water.HasFlag(w.Water)).Select(w => w.Many));

    /// <summary>Arten, die es erst ab dieser Temperatur gibt, sind Fische der warmen Riffe.</summary>
    public const double ReefFrom = 18;

    /// <summary>Die Gewässer in Worten: eines und viele.</summary>
    public static readonly (FishWater Water, string One, string Many)[] WaterNames =
        [(FishWater.Lake, "See", "Seen"), (FishWater.River, "Fluss", "Flüssen"), (FishWater.Sea, "Meer", "Meeren"), (FishWater.Cave, "Höhle", "Höhlengewässern")];

    private static string Listed(IEnumerable<string> words) => string.Join(" und ", words);
}
