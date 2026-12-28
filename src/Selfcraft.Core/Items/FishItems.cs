using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    // Fische: 2640–2679. Bis 2659 die ganzen Fische in der Reihenfolge von FishKind, danach was man daraus macht
    public const ushort RawFillet = FishItemsFrom + 20, FriedFillet = FishItemsFrom + 21, FishBones = FishItemsFrom + 22;
}

/// <summary>Gegenstände, Rezepte (1620–1659, 3450–3469, 14600–14646) und Kurztexte der Fische (<see cref="Fishes"/>). Mengen und Werte vorläufig.</summary>
public static class FishItems
{
    /// <summary>So viele Arten gab es zuerst: Ihre Symbole stehen vor Filet und Gräten, die der späteren dahinter.</summary>
    public const int FirstKinds = 9;

    /// <summary>Alle Gegenstände der Gruppe; die Reihenfolge ist die ihrer Symbole, Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Ids =
        [.. Fishes.All.Take(FirstKinds).Select(f => f.Item), ItemIds.RawFillet, ItemIds.FriedFillet, ItemIds.FishBones,
         .. Fishes.All.Take(Fishes.LateFrom).Skip(FirstKinds).Select(f => f.Item)];

    /// <summary>Alle Gegenstände der Fische: <see cref="Ids"/> und die späteren Arten, deren Gegenstände das Paket Water hat.</summary>
    public static readonly ushort[] All = [.. Ids, .. Fishes.All.Skip(Fishes.LateFrom).Select(f => f.Item)];

    private static int Icon(ushort id) => Modern.IconTile(id);

    /// <summary>Das Symbol des ganzen Fischs: Die ersten Arten haben ihres in der Gruppe Fische, die späteren die Seitenansicht aus dem Paket Water.</summary>
    public static int IconOf(FishDef fish) => (int)fish.Kind < Fishes.LateFrom ? Icon(fish.Item) : Meshing.FishPaint.FirstTile(fish.Kind) + Meshing.FishPaint.Side;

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

    /// <summary>Sättigung des gebratenen Filets und was eins in Eintopf und Pastete bringt: rund zwei Drittel vom Fleisch, eigenes Maß.</summary>
    public const float RawSatiety = 50, FriedSatiety = 100, PotSatiety = 375;


    /// <summary>Unter dieser Rezeptnummer zerlegt ein Fertiger einen Fisch dieser Art; der Spieler tut es am Boden (<see cref="GroundWork"/>). Die ersten neun ab 1620, die späteren ab 3450, dort war mehr Platz.</summary>
    public static ushort CutRecipe(FishKind kind) => (ushort)((int)kind < FirstKinds ? 1620 + (int)kind
        : (int)kind < Fishes.LateFrom ? 3450 + (int)kind - FirstKinds : LateCutFrom + (int)kind - Fishes.LateFrom);

    /// <summary>Die Arten ab <see cref="Fishes.LateFrom"/> zählen ab hier (Kernbereich von Punkt 17).</summary>
    public const int LateCutFrom = 14600;

    /// <summary>So viele Filets gibt dieser Fisch; große mehr, wenigstens eins.</summary>
    public static int FilletsOf(ItemStack fish)
    {
        double share = fish.Extra switch { Small => 0.6, Big => 1.4, Huge => 1.8, _ => 1 };
        return System.Math.Max(1, (int)System.Math.Round(Fishes.OfItem(fish.Id)!.Fillets * share, MidpointRounding.AwayFromZero));
    }

    /// <summary>Die Filets aus diesem Fisch. Sie sind so frisch wie er: Zerlegen macht nichts haltbarer.</summary>
    public static ItemStack Cut(ItemStack fish) => new(ItemIds.RawFillet, FilletsOf(fish), fish.Data);

    /// <summary>Was vom Fisch übrig bleibt, wenn er zerlegt ist.</summary>
    public static ItemStack Leftover(ItemStack fish) => Fishes.OfItem(fish.Id) is null ? ItemStack.Empty : new ItemStack(ItemIds.FishBones, 1);

    public static IEnumerable<ItemDef> Defs() =>
    [
        .. Fishes.All.Take(Fishes.LateFrom).Select(f => new ItemDef(f.Item, KeyOf(f), f.Name, Icon(f.Item))),
        new(ItemIds.RawFillet, "raw_fillet", "Rohes Fischfilet", Icon(ItemIds.RawFillet), new FoodInfo(RawSatiety, FoodGroup.Protein)),
        new(ItemIds.FriedFillet, "fried_fillet", "Gebratenes Fischfilet", Icon(ItemIds.FriedFillet), new FoodInfo(FriedSatiety, FoodGroup.Protein)),
        new(ItemIds.FishBones, "fish_bones", "Gräten", Icon(ItemIds.FishBones)),
    ];

    /// <summary>Der Schlüssel des ganzen Fischs.</summary>
    public static string KeyOf(FishDef fish) => $"fish_{fish.Kind.ToString().ToLowerInvariant()}";

    public static IEnumerable<Recipe> Recipes() =>
    [
        // 1630 (Knochenmehl aus Gräten) mahlt nur noch die Mühle (Mechanics)
    ];

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id) => id switch
    {
        ItemIds.RawFillet => "Auch aus einem ganzen Fisch: auf dem Boden, einem Tisch oder dem Brotbrett mit dem Messer zerlegen. Roh essbar, ab 150 °C gebraten doppelt so satt; "
                             + "in Eintopf und Pastete am meisten.",
        ItemIds.FriedFillet => "Rohes Fischfilet an der Feuerstelle, auf dem Herd oder im Lehmbackofen braten. Schmeckt auch auf dem Brot.",
        ItemIds.FishBones => "Bleiben übrig, wenn ein Fisch zerlegt wird. Die Mühle macht daraus Knochenmehl für den Acker.",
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
        _ => Fishes.Get(kind).Way is { Length: > 0 } way ? way + " " : "",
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
