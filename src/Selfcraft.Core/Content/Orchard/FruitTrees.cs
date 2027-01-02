using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Orchard;

/// <summary>Die Obstsorten; die Nummer steckt in Blöcken, Gegenständen und Spielständen: nur anhängen.</summary>
public enum FruitKind : byte { PinkApple, RedApple, YellowApple, Cherry, Mango, Olive, Orange, Peach, Pear, Breadfruit, Lychee, Pomegranate, Mulberry }

/// <summary>
/// Die Formen eines Baumblocks: Stamm, Ast nach oben, Ast längs x oder z, Laub (mit Blüten, jungen oder reifen Früchten, oder kahl), Steckling (auch aufrecht
/// aufgepfropft) und Edelreis längs x oder z. Je Sorte <see cref="FruitTrees.Forms"/> Blöcke; die Reihenfolge steckt in Spielständen.
/// </summary>
public enum FruitForm : byte { Trunk, Up, AlongX, AlongZ, Leaves, Blossom, Unripe, Ripe, Bare, Cutting, GraftX, GraftZ }

/// <summary>Was ein Ast gerade tut.</summary>
public enum FruitStage : byte { Leaves, Dormant, Blossom, Unripe, Ripe, Dead }

/// <summary>
/// Eine Sorte mit den Zahlen aus Vintage Story (fruittreebranch.json): Klima der Wildbäume; laubwerfend mit Kältebedarf (unter <paramref name="ColdBelow"/> °C,
/// rund <see cref="FruitTrees.ColdHours"/> Stunden) oder immergrün mit Blüte zu einer festen Jahreszeit; Tage an jungen und reifen Früchten; Ertrag je Laubblock;
/// ab wann er Winterruhe hält und erfriert; Sättigung und Haltbarkeit einer Frucht.
/// </summary>
public sealed record FruitVariety(FruitKind Kind, string Key, string[] Names, bool Evergreen, double MinTemperature, double MaxTemperature, double MinRain, double MaxRain,
    double ColdBelow, double FruitDays, double FruitVar, double RipeDays, double RipeVar, int Yield, double EnterDormancy, double EnterVar, double DieBelow,
    double LooseLeaves, double BlossomAt, float Satiety, double FreshHours)
{
    // Namen in der Reihenfolge: Baum, Frucht, Stamm, Ast, Laub, Blüte, junge Früchte, reife Früchte, kahle Zweige, Steckling
    public string Tree => Names[0];
    public string Fruit => Names[1];
    public string Cutting => Names[9];
    public string Block(FruitForm form) => form switch
    {
        FruitForm.Trunk => Names[2],
        FruitForm.Up or FruitForm.AlongX or FruitForm.AlongZ => Names[3],
        FruitForm.Leaves => Names[4],
        FruitForm.Blossom => Names[5],
        FruitForm.Unripe => Names[6],
        FruitForm.Ripe => Names[7],
        FruitForm.Bare => Names[8],
        _ => Names[9],
    };
}

public static class FruitTrees
{
    /// <summary>Die Sorten des Pakets Orchard. Dahinter steht in <see cref="All"/> noch der Maulbeerbaum mit Kennungen des Pakets Dyeing (<see cref="DyeingIds.Mulberry"/>).</summary>
    public const int Count = 12, Forms = 12;

    /// <summary>Erste Kennung des Pakets (Blöcke); je Sorte <see cref="Forms"/> Blöcke hintereinander.</summary>
    public const ushort First = (ushort)(BlockIds.ContentFrom + (int)ContentId.Orchard * ContentPacks.BlocksPerPack);

    /// <summary>Ein Steckling, der nicht angewachsen ist.</summary>
    public const ushort DeadCutting = First + 150;

    /// <summary>Rund so viele Kältestunden braucht ein laubwerfender Baum, um zu blühen.</summary>
    public const double ColdHours = 250, ColdHoursVar = 30;

    public const double FlowerDays = 4.5, FlowerVar = 1.5, GrowDays = 5, GrowVar = 1;
    public const double RootingChance = 0.4, GraftChance = 0.6;

    /// <summary>So viele Grad muss es mittags haben, damit ein Baum wächst.</summary>
    public const double GrowTemperature = 12;

    public static readonly FruitVariety[] All =
    [
        new(FruitKind.PinkApple, "pink_apple",
            ["Rosenapfelbaum", "Rosenapfel", "Rosenapfelstamm", "Rosenapfelast", "Rosenapfellaub", "Rosenapfelblüten", "Rosenapfellaub mit jungen Äpfeln", "Rosenapfellaub mit reifen Äpfeln",
                "Kahle Rosenapfelzweige", "Rosenapfel-Steckling"],
            false, -5, 18, 0.5, 1.0, 3, 21, 12, 9, 10, 6, -3, 2, -24, 0, 0, 80, 960),
        new(FruitKind.RedApple, "red_apple",
            ["Rotapfelbaum", "Rotapfel", "Rotapfelstamm", "Rotapfelast", "Rotapfellaub", "Rotapfelblüten", "Rotapfellaub mit jungen Äpfeln", "Rotapfellaub mit reifen Äpfeln",
                "Kahle Rotapfelzweige", "Rotapfel-Steckling"],
            false, -9, 18, 0.5, 0.9, 2, 18, 12, 12, 10, 4, -3, 2, -28, 0, 0, 80, 960),
        new(FruitKind.YellowApple, "yellow_apple",
            ["Gelbapfelbaum", "Gelbapfel", "Gelbapfelstamm", "Gelbapfelast", "Gelbapfellaub", "Gelbapfelblüten", "Gelbapfellaub mit jungen Äpfeln", "Gelbapfellaub mit reifen Äpfeln",
                "Kahle Gelbapfelzweige", "Gelbapfel-Steckling"],
            false, 0, 22, 0.6, 1.0, 4, 23, 12, 10, 10, 5, -3, 2, -22, 0, 0, 80, 960),
        new(FruitKind.Cherry, "cherry",
            ["Kirschbaum", "Kirsche", "Kirschbaumstamm", "Kirschbaumast", "Kirschbaumlaub", "Kirschblüten", "Kirschbaumlaub mit jungen Kirschen", "Kirschbaumlaub mit reifen Kirschen",
                "Kahle Kirschbaumzweige", "Kirschbaum-Steckling"],
            false, 0, 24, 0.6, 1.0, 5, 11, 8, 9, 10, 8, -3, 4, -20, 0, 0, 40, 48),
        new(FruitKind.Mango, "mango",
            ["Mangobaum", "Mango", "Mangostamm", "Mangoast", "Mangolaub", "Mangoblüten", "Mangolaub mit jungen Mangos", "Mangolaub mit reifen Mangos", "Kahle Mangozweige",
                "Mangobaum-Steckling"],
            true, 28, 50, 0.6, 1.0, 0, 50, 12, 10, 10, 4, -99, 0, 10, 3, 0.2, 80, 360),
        new(FruitKind.Olive, "olive",
            ["Olivenbaum", "Olive", "Olivenstamm", "Olivenast", "Olivenlaub", "Olivenblüten", "Olivenlaub mit jungen Oliven", "Olivenlaub mit reifen Oliven", "Kahle Olivenzweige",
                "Olivenbaum-Steckling"],
            true, 22, 50, 0.3, 0.5, 0, 40, 12, 24, 10, 4, -99, 0, 7, 0, 0.3, 100, 504),
        new(FruitKind.Orange, "orange",
            ["Orangenbaum", "Orange", "Orangenbaumstamm", "Orangenbaumast", "Orangenlaub", "Orangenblüten", "Orangenlaub mit grünen Orangen", "Orangenlaub mit reifen Orangen",
                "Kahle Orangenzweige", "Orangenbaum-Steckling"],
            true, 25, 30, 0.45, 1.0, 0, 60, 12, 12, 10, 5, -99, 0, 6, 3, 0.5, 80, 360),
        new(FruitKind.Peach, "peach",
            ["Pfirsichbaum", "Pfirsich", "Pfirsichstamm", "Pfirsichast", "Pfirsichlaub", "Pfirsichblüten", "Pfirsichlaub mit jungen Pfirsichen", "Pfirsichlaub mit reifen Pfirsichen",
                "Kahle Pfirsichzweige", "Pfirsichbaum-Steckling"],
            false, 10, 17, 0.55, 1.0, 5, 17, 10, 8, 8, 5, -3, 2, -12, 0, 0, 80, 48),
        new(FruitKind.Pear, "pear",
            ["Birnbaum", "Birne", "Birnbaumstamm", "Birnbaumast", "Birnbaumlaub", "Birnenblüten", "Birnbaumlaub mit jungen Birnen", "Birnbaumlaub mit reifen Birnen",
                "Kahle Birnbaumzweige", "Birnbaum-Steckling"],
            false, -10, 19, 0.5, 1.0, 2, 20, 12, 28, 10, 5, -4.5, 2, -28, 0, 0, 80, 960),
        new(FruitKind.Breadfruit, "breadfruit",
            ["Brotfruchtbaum", "Brotfrucht", "Brotfruchtstamm", "Brotfruchtast", "Brotfruchtlaub", "Brotfruchtblüten", "Brotfruchtlaub mit jungen Früchten",
                "Brotfruchtlaub mit reifen Früchten", "Kahle Brotfruchtzweige", "Brotfruchtbaum-Steckling"],
            true, 28, 50, 0.6, 1.0, 0, 50, 12, 10, 10, 3, -99, 0, 10, 12, 0.3, 200, 960),
        new(FruitKind.Lychee, "lychee",
            ["Litschibaum", "Litschi", "Litschistamm", "Litschiast", "Litschilaub", "Litschiblüten", "Litschilaub mit jungen Litschis", "Litschilaub mit reifen Litschis",
                "Kahle Litschizweige", "Litschibaum-Steckling"],
            true, 22, 50, 0.6, 1.0, 0, 50, 12, 10, 10, 8, -99, 0, 10, 12, 0.3, 40, 360),
        new(FruitKind.Pomegranate, "pomegranate",
            ["Granatapfelbaum", "Granatapfel", "Granatapfelstamm", "Granatapfelast", "Granatapfellaub", "Granatapfelblüten", "Granatapfellaub mit jungen Früchten",
                "Granatapfellaub mit reifen Früchten", "Kahle Granatapfelzweige", "Granatapfelbaum-Steckling"],
            true, 22, 50, 0.3, 0.7, 0, 50, 12, 10, 10, 5, -99, 0, 10, 12, 0.3, 80, 360),
        // Paket Dyeing: nicht in Vintage Story; Zahlen von Claude, vorläufig. Sein Laub fressen die Seidenraupen
        new(FruitKind.Mulberry, "mulberry",
            ["Maulbeerbaum", "Maulbeere", "Maulbeerstamm", "Maulbeerast", "Maulbeerlaub", "Maulbeerblüten", "Maulbeerlaub mit jungen Beeren", "Maulbeerlaub mit reifen Beeren",
                "Kahle Maulbeerzweige", "Maulbeerbaum-Steckling"],
            false, 3, 24, 0.35, 0.9, 5, 14, 8, 12, 10, 8, -4, 2, -24, 0, 0, 40, 60),
    ];

    /// <summary>Nur die Sorten des Pakets Orchard, ohne den Maulbeerbaum.</summary>
    public static IEnumerable<FruitVariety> Fruits => All.Take(Count);

    public static FruitVariety Of(FruitKind kind) => All[(int)kind];

    /// <summary>Gehört dieser Block zu einem Obstbaum (auch der abgestorbene Steckling)?</summary>
    public static bool Is(ushort id) => IsPart(id) || id == DeadCutting;

    public static bool IsPart(ushort id) => id >= First && id < First + Count * Forms || DyeingIds.IsMulberry(id);

    public static FruitKind KindOf(ushort id) => DyeingIds.IsMulberry(id) ? FruitKind.Mulberry : (FruitKind)((id - First) / Forms);

    public static FruitForm FormOf(ushort id) => (FruitForm)((DyeingIds.IsMulberry(id) ? id - DyeingIds.Mulberry : id - First) % Forms);

    public static ushort Block(FruitKind kind, FruitForm form) => (ushort)((kind == FruitKind.Mulberry ? DyeingIds.Mulberry : First + (int)kind * Forms) + (int)form);

    /// <summary>Holz (Stamm, Ast, Steckling, Edelreis), nicht das Laub.</summary>
    public static bool IsWood(ushort id) => IsPart(id) && FormOf(id) is var f && (f <= FruitForm.AlongZ || f >= FruitForm.Cutting);

    public static bool IsFoliage(ushort id) => IsPart(id) && FormOf(id) is >= FruitForm.Leaves and <= FruitForm.Bare;

    public static bool IsRipe(ushort id) => IsPart(id) && FormOf(id) == FruitForm.Ripe;

    public static bool IsTrunk(ushort id) => IsPart(id) && FormOf(id) == FruitForm.Trunk;
}
