using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Wool;

/// <summary>Das Vlies einer Rasse: Grundmenge und die Farbe der Rohwolle bei wilden und bei gezüchteten Tieren (<see cref="ItemStack.Hue"/>), dazu wie es am Tier aussieht.</summary>
public sealed record FleeceKind(double Base, byte Wild, byte Bred, int Rgb, int Stubble)
{
    /// <summary>Feinheit der Wolle: <see cref="Fleece.Medium"/>, <see cref="Fleece.Fine"/> oder <see cref="Fleece.Coarse"/>.</summary>
    public byte Grade { get; init; }

    /// <summary>Hausschaf: trägt schon in der ersten Generation Wolle statt Haar.</summary>
    public bool Domestic { get; init; }
}

/// <summary>
/// Das Vlies der Schafe: Es wird mit der Schere genommen, wächst in Wochen nach und ist bei gezüchteten Tieren dicht und hell. Vintage Story kennt keine Wolle vom Schaf;
/// alle Zahlen sind von Claude gesetzt und vorläufig.
/// </summary>
public static class Fleece
{
    /// <summary>Stufen des Vlieses, wie man sie sieht: frisch geschoren bis voll.</summary>
    public const byte Shorn = 0, Stubble = 1, Half = 2, Long = 3, Full = 4;

    /// <summary>Zeichen neben der Stufe: das dichte Wollkleid gezüchteter Tiere. Wilde tragen ihr Haarkleid, das man nur kurz geschoren anders sieht.</summary>
    public const byte Woolly = 8;

    /// <summary>So viele Spieltage braucht das volle Vlies.</summary>
    public const double GrowDays = 21;

    /// <summary>Ab diesem Anteil lohnt die Schere.</summary>
    public const double ShearFrom = 0.5;

    /// <summary>So lange (Sekunden) hält man die Schere an.</summary>
    public const double Seconds = 4;

    /// <summary>Ab dieser Generation trägt ein Schaf Wolle statt Haar.</summary>
    public const int WoollyGeneration = 2;

    /// <summary>Je Generation ein Fünftel mehr, höchstens bis zur fünften.</summary>
    public const double PerGeneration = 0.2;
    public const int BestGeneration = 5;

    /// <summary>Feinheit, bis zum Spinnen in <see cref="ItemStack.Extra"/>: Feine gibt mehr Garn (<see cref="WoolWorks.Graded"/>), grobe weniger, verfilzt aber leichter.</summary>
    public const byte Medium = 0, Fine = 1, Coarse = 2;

    public const byte White = 0, Black = 1 + (int)Dye.Black, Orange = 1 + (int)Dye.Orange, Brown = 1 + (int)Dye.Brown, Gray = 1 + (int)Dye.Gray;

    private static readonly FleeceKind Usual = new(5, White, White, 0xE4D9C2, 0xD8CAB2);

    /// <summary>Je Rasse (<see cref="Breeds"/>); eine Rasse ohne Eintrag gibt weiße Wolle.</summary>
    private static readonly Dictionary<byte, FleeceKind> Kinds = new()
    {
        [Breeds.Mouflon] = new(5, Brown, White, 0xE4D9C2, 0xCDBB9F),
        [Breeds.Bighorn] = new(6.5, Gray, Gray, 0xA5A29B, 0xB9B3A8),
        [Breeds.Merino] = new(8, White, White, 0xEFE8D8, 0xE8DAC6) { Grade = Fine, Domestic = true },
        [Breeds.HeathSheep] = new(4, Gray, Gray, 0x8F9195, 0x77787C) { Grade = Coarse, Domestic = true },
        [Breeds.Karakul] = new(5.5, Black, Black, 0x2E2826, 0x3A322E) { Grade = Coarse, Domestic = true },
        [Breeds.FoxSheep] = new(6.5, Orange, Orange, 0xC99A62, 0xB98452) { Domestic = true },
    };

    public static FleeceKind Of(byte breed) => Kinds.GetValueOrDefault(breed, Usual);

    /// <summary>Trägt dieses Tier ein Vlies? Lämmer noch nicht.</summary>
    public static bool Grows(EntityKind kind, byte variant) => kind == EntityKind.Sheep && !Livestock.IsYoung(variant);

    /// <summary>Wie lang das Vlies ist, 0 bis 1. <paramref name="shornAt"/>: Spielstunde der letzten Schur, null: noch nie geschoren.</summary>
    public static double Length(double? shornAt, double now) => shornAt is not { } at ? 1 : System.Math.Clamp((now - at) / (24 * GrowDays), 0, 1);

    public static byte StageOf(double length) => length >= 1 ? Full : (byte)System.Math.Clamp(length * Full, 0, Full - 1);

    /// <summary>So viele Tage, bis man es scheren kann; 0: jetzt.</summary>
    public static double DaysLeft(double length) => System.Math.Max(0, ShearFrom - length) * GrowDays;

    /// <summary>Was man dem Tier ansieht: Stufe und, bei gezüchteten und bei Hausschafen, das Zeichen <see cref="Woolly"/>.</summary>
    public static byte LookOf(double length, int generation, byte breed = 0) => (byte)(StageOf(length) | (WearsWool(breed, generation) ? Woolly : 0));

    /// <summary>Trägt es ein dichtes Wollkleid statt Haar? Hausschafe immer, wilde nach zwei Generationen in deiner Obhut.</summary>
    public static bool WearsWool(byte breed, int generation) => Of(breed).Domestic || generation >= WoollyGeneration;

    public static bool IsWoolly(byte look) => (look & Woolly) != 0;

    /// <summary>Wie es gezeichnet wird: Ein wildes Schaf hat nur sein gewöhnliches Fell oder kurz geschorenes, Lämmer immer ihr eigenes.</summary>
    public static byte Drawn(byte look, byte variant) =>
        Livestock.IsYoung(variant) ? Full : IsWoolly(look) ? look : (look & 7) >= Half ? Full : Shorn;

    // ---------------- Ausbeute ----------------

    /// <summary>Rohwolle einer Schur nach Rasse, Gewicht (<see cref="Remains.YieldFactor"/>), Generation und Länge des Vlieses; wenigstens ein Büschel.</summary>
    public static int Yield(byte breed, double nutrition, int generation, double length) =>
        System.Math.Max(1, (int)System.Math.Round(Of(breed).Base * Remains.YieldFactor(nutrition) * (1 + PerGeneration * System.Math.Clamp(generation, 0, BestGeneration)) * length));

    /// <summary>Was der Pelz eines ausgenommenen Schafs noch an Wolle gibt: etwa halb so viel wie eine Schur, nach dem Aussehen des Vlieses.</summary>
    public static int FromPelt(byte breed, double nutrition, byte look) =>
        (int)System.Math.Round(Of(breed).Base * Remains.YieldFactor(nutrition) * (IsWoolly(look) ? 1 + PerGeneration * WoollyGeneration : 1) * System.Math.Min(look & 7, Full) / Full / 2);

    public static byte HueOf(byte breed, bool woolly) => woolly ? Of(breed).Bred : Of(breed).Wild;

    /// <summary>Rohwolle dieser Rasse.</summary>
    public static ItemStack Wool(byte breed, bool woolly, int count) => count <= 0 ? ItemStack.Empty : new ItemStack(WoolIds.RawWool, count, 0, Of(breed).Grade) { Hue = HueOf(breed, woolly) };

    /// <summary>Trägt dieses Ding die Feinheit seiner Wolle noch? Garn, Tuch und Filz nicht mehr.</summary>
    public static bool HasGrade(ushort id) => id is WoolIds.RawWool or WoolIds.Washed or WoolIds.Roving;

    public static byte GradeOf(ItemStack s) => HasGrade(s.Id) && (s.Extra & ~DyeGoods.Flags) is var grade && grade is Fine or Coarse ? (byte)grade : Medium;

    /// <summary>Feinheit in einem Wort; leer bei mittlerer.</summary>
    public static string GradeName(byte grade) => grade switch { Fine => "fein", Coarse => "grob", _ => "" };

    /// <summary>Stand des Vlieses in Worten, für die Auskunft über das Tier.</summary>
    public static string Describe(double length) => DaysLeft(length) is > 0 and var days
        ? $"geschoren, Vlies in {(System.Math.Round(days, 1) is 1 ? "1 Tag" : $"{days:0.#} Tagen")} lang genug" : length >= 1 ? "volles Vlies" : "Vlies lang genug zum Scheren";
}
