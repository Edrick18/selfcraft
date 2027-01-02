using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Ein Schlafplatz: Schlafsack (tragbar) oder Bett (fest, mit Wiedereinstieg), beide zwei Blöcke lang. <paramref name="Warmth"/> ist die
/// Wärme in °C, die er zur gefühlten Temperatur dazugibt, <paramref name="Hunger"/> der Anteil des üblichen Hungers, den man im Schlaf hat,
/// <paramref name="Reusable"/> heißt, dass man ihn nach dem Aufstehen wieder mitnehmen kann (sonst zerfällt er),
/// <paramref name="SetsSpawn"/>, dass man nach dem Tod hier wieder aufsteht. <paramref name="HeadFirst"/> ist die erste Kennung des
/// Kopfteils (<paramref name="First"/> ist das Fußteil und der Gegenstand). <paramref name="Surface"/> ist die Höhe der Liegefläche in
/// Sechzehnteln eines Blocks (darauf liegt die Figur). Alle Zahlen vorläufig.
/// </summary>
public sealed record SleepSpot(ushort First, string Key, string Name, double Warmth, double Hunger, bool Reusable, bool SetsSpawn, ushort HeadFirst, float Surface)
{
    /// <summary>Epoche: 0 Steinzeit, 1 Kupfer, 2 Bronze, 3 Eisen, 4 Mechanik, 5 Industrie (je zwei Säcke und zwei Betten), 6 Strom, 7 Moderne (je ein Bett, <see cref="Outfit"/>).</summary>
    public int Epoch { get; init; }

    /// <summary>So viel schneller als sonst heilt man darin.</summary>
    public double Recovery { get; init; } = 1;

    /// <summary>
    /// Wie erholsam (Vintage Story, sleepEfficiency): Heulager 0,58, Holzbett 0,71, das beste Bett 0,79. Ganz müde schläft man darin so
    /// viele Stunden, dann ist man ausgeschlafen und wacht auf.
    /// </summary>
    public double Efficiency => Recovery <= 1 ? 0.58 : Recovery < 2 ? 0.71 : 0.79;

    /// <summary>Hängematte: hängt zwischen zwei festen Blöcken an Kopf- und Fußende und braucht keinen Boden.</summary>
    public bool Hanging { get; init; }

    /// <summary>Felder der Truhe am Fußende (0: keine).</summary>
    public int Storage { get; init; }

    /// <summary>Stockbett: die erste Kennung des Fußteils der anderen Liege (0: nur eine).</summary>
    public ushort OtherLevel { get; init; }

    /// <summary>Die obere Liege eines Stockbetts: kein eigener Gegenstand, gibt beim Abbauen das Bett.</summary>
    public bool Upper { get; init; }

    /// <summary>„Du legst dich …“: in das Bett, auf den Sack.</summary>
    public string Into { get; init; } = SetsSpawn ? "in das" : "auf den";

    /// <summary>Kennung des Gegenstands, den das Abbauen gibt (bei der oberen Liege das ganze Stockbett).</summary>
    public ushort Item => Upper ? OtherLevel : First;
}

/// <summary>
/// Schlafen: wann es geht, was die Schlafplätze bieten und wie die Zeit dabei läuft. Jeder Schlafplatz hat vier Blöcke (Richtung wie beim
/// Bienenkorb, <see cref="Facings"/>), der erste ist zugleich der Gegenstand. Dazu kommen vier Blöcke fürs Kopfteil: der Schlafplatz liegt
/// in Richtung des Kopfendes, das Kopfteil ist der Nachbar in dieser Richtung.
/// </summary>
public static class Sleeping
{
    /// <summary>So viel schneller läuft die Spielzeit, solange alle schlafen (eine Nacht dauert dann etwa eine Minute).</summary>
    public const double TimeScale = 24;

    /// <summary>
    /// Müdigkeit wie in Vintage Story: Wach wächst sie je Spielstunde um <see cref="TirednessPerHour"/> bis <see cref="MostTired"/>; erst über
    /// <see cref="TiredEnough"/> kann man sich hinlegen (also nach gut zehn Stunden), bei Tag wie bei Nacht.
    /// </summary>
    public const double TirednessPerHour = 0.75, MostTired = 12, TiredEnough = 8;

    /// <summary>Unter so viel Himmelslicht ist es Nacht (für Heizbetten, Wecker und Bienen; schlafen kann man, wann man müde ist).</summary>
    public const double DarkBelow = 0.5;

    public static bool IsDark(double daylight) => daylight < DarkBelow;

    /// <summary>Müde genug zum Einschlafen?</summary>
    public static bool IsTired(double tiredness) => tiredness > TiredEnough;

    /// <summary>Monster und Raubtiere in dieser Nähe (Blöcke) lassen einen nicht einschlafen und wecken.</summary>
    public const double DangerRange = 12;

    /// <summary>Ein Schlafsack, der nicht wiederverwendbar ist, zerfällt nur, wenn man so lange darauf geschlafen hat (Spieltage, eine Stunde).</summary>
    public const double WornAfterDays = 1.0 / 24;

    /// <summary>Unter dieser Sättigung wacht man hungrig auf.</summary>
    public const float WakeHungry = 100;

    /// <summary>Zu kalt zum Schlafen: so nah über der Grenze, ab der man friert, wacht man auf (°C Körpertemperatur).</summary>
    public const float WakeColdMargin = 0.6f;

    // Betten je Epoche: die n-te neue Liege, ihr Kopfteil und die oberen Liegen der Stockbetten
    private static ushort Foot(int n) => (ushort)(BlockIds.SleepFrom + 4 * n);
    private static ushort Head(int n) => (ushort)(BlockIds.SleepHeadFrom + 4 * n);
    private static ushort UpperFoot(int n) => (ushort)(BlockIds.SleepUpper + 4 * n);
    private static ushort UpperHead(int n) => (ushort)(BlockIds.SleepUpper + 8 + 4 * n);

    /// <summary>So viele Schlafplätze kamen mit den Epochen dazu (ohne die oberen Liegen).</summary>
    public const int NewSpots = 20;

    /// <summary>Betten der Epochen Strom und Moderne: Blöcke der Gruppe „Ausrüstung“ mit eigenen Zuständen (<see cref="Outfit.BedState"/>), hinten in <see cref="Spots"/>.</summary>
    public const int ModernSpots = 6;

    /// <summary>
    /// Zuerst die fünf der Steinzeit, dann je Epoche zwei Säcke (einfach, besser) und zwei Betten (einfach, besser), zuletzt die oberen
    /// Liegen der beiden Stockbetten. Jeweils das Fußteil; die Kennungen folgen in Vierern aufeinander, die Kopfteile danach.
    /// </summary>
    public static readonly SleepSpot[] Spots =
    [
        new(BlockIds.StrawBag, "straw_bag", "Strohsack", 4, 0.6, false, false, BlockIds.StrawBagHead, 3),
        new(BlockIds.FurBag, "fur_bag", "Fellschlafsack", 9, 0.4, true, false, BlockIds.FurBagHead, 4),
        new(BlockIds.DownBag, "down_bag", "Daunenschlafsack", 14, 0.3, true, false, BlockIds.DownBagHead, 5),
        new(BlockIds.StrawBed, "straw_bed", "Strohbett", 9, 0.4, true, true, BlockIds.StrawBedHead, 10.8f),
        new(BlockIds.FeatherBed, "feather_bed", "Federbett", 16, 0.25, true, true, BlockIds.FeatherBedHead, 11),

        // Kupferzeit
        new(Foot(0), "linen_bag", "Leinensack", 10, 0.38, true, false, Head(0), 3.5f) { Epoch = 1, Recovery = 1.2 },
        new(Foot(1), "hide_bag", "Ledersack", 13, 0.33, true, false, Head(1), 4.5f) { Epoch = 1, Recovery = 1.2 },
        new(Foot(2), "strap_bed", "Gurtbett", 11, 0.34, true, true, Head(2), 8.5f) { Epoch = 1, Recovery = 1.3 },
        new(Foot(3), "box_bed", "Kastenbett", 16, 0.26, true, true, Head(3), 10) { Epoch = 1, Recovery = 1.3 },
        // Bronzezeit
        new(Foot(4), "travel_roll", "Reisebündel", 12, 0.32, true, false, Head(4), 4) { Epoch = 2, Recovery = 1.4, Into = "auf das" },
        new(Foot(5), "pelt_bag", "Pelzsack", 15, 0.28, true, false, Head(5), 5.5f) { Epoch = 2, Recovery = 1.4 },
        new(Foot(6), "bronze_couch", "Bronzeliege", 12, 0.30, true, true, Head(6), 9) { Epoch = 2, Recovery = 1.5, Into = "auf die" },
        new(Foot(7), "alcove_bed", "Wandbett", 17, 0.25, true, true, Head(7), 10) { Epoch = 2, Recovery = 1.6 },
        // Eisenzeit
        new(Foot(8), "soldier_bag", "Soldatensack", 15, 0.27, true, false, Head(8), 4.5f) { Epoch = 3, Recovery = 1.6 },
        new(Foot(9), "bivouac_bag", "Biwaksack", 17, 0.25, true, false, Head(9), 5.5f) { Epoch = 3, Recovery = 1.6 },
        new(Foot(10), "chest_bed", "Truhenbett", 16, 0.24, true, true, Head(10), 11) { Epoch = 3, Recovery = 1.7, Storage = 9 },
        new(Foot(11), "canopy_bed", "Himmelbett", 19, 0.22, true, true, Head(11), 11) { Epoch = 3, Recovery = 1.9 },
        // Mechanik
        new(Foot(12), "rope_hammock", "Seilhängematte", 6, 0.30, true, false, Head(12), 6) { Epoch = 4, Recovery = 1.9, Hanging = true, Into = "in die" },
        new(Foot(13), "linen_hammock", "Leinenhängematte", 9, 0.25, true, false, Head(13), 6) { Epoch = 4, Recovery = 2.1, Hanging = true, Into = "in die" },
        new(Foot(14), "folding_bed", "Klappbett", 15, 0.24, true, true, Head(14), 8) { Epoch = 4, Recovery = 1.8 },
        new(Foot(15), "bunk_bed", "Stockbett", 17, 0.22, true, true, Head(15), 8) { Epoch = 4, Recovery = 1.9, OtherLevel = UpperFoot(0) },
        // Industrie
        new(Foot(16), "wax_bag", "Wachstuchsack", 18, 0.24, true, false, Head(16), 5) { Epoch = 5, Recovery = 1.9 },
        new(Foot(17), "padded_bag", "Wattesack", 21, 0.20, true, false, Head(17), 6.5f) { Epoch = 5, Recovery = 2.1 },
        new(Foot(18), "iron_bunk", "Etagenbett", 19, 0.20, true, true, Head(18), 8) { Epoch = 5, Recovery = 2.1, OtherLevel = UpperFoot(1) },
        new(Foot(19), "spring_bed", "Stahlrohrbett", 21, 0.16, true, true, Head(19), 10) { Epoch = 5, Recovery = 2.5 },

        // die oberen Liegen der Stockbetten
        new(UpperFoot(0), "bunk_bed_upper", "Stockbett", 17, 0.22, true, true, UpperHead(0), 8) { Epoch = 4, Recovery = 1.9, OtherLevel = Foot(15), Upper = true },
        new(UpperFoot(1), "iron_bunk_upper", "Etagenbett", 19, 0.20, true, true, UpperHead(1), 8) { Epoch = 5, Recovery = 2.1, OtherLevel = Foot(18), Upper = true },

        // Strom und Moderne: Mit Strom können sie mehr (Outfit), ohne sind es gute Betten
        new(BlockIds.HeatBed, "heat_bed", "Heizdeckenbett", 16, 0.15, true, true, BlockIds.HeatBed + Outfit.HeadStep, 8) { Epoch = 6, Recovery = 2.7 },
        new(BlockIds.ComfortBed, "comfort_bed", "Verstellbett", 22, 0.12, true, true, BlockIds.ComfortBed + Outfit.HeadStep, 8) { Epoch = 7, Recovery = 3 },
        // je eine zweite Ausführung mit eigenem Können (Content/Late): Nickerchen und schnellere Erholung, eigenes Klima, schwimmt, eigenes Dach
        new(Content.LateIds.MassageBed, "massage_bed", "Massagebett", 13, 0.17, true, true, Content.LateIds.MassageBed + Content.LateBlocks.HeadStep, 9) { Epoch = 6, Recovery = 2.6 },
        new(Content.LateIds.Capsule, "sleep_capsule", "Schlafkapsel", 14, 0.14, true, true, Content.LateIds.Capsule + Content.LateBlocks.HeadStep, 7.5f) { Epoch = 7, Recovery = 2.8, Into = "in die" },
        new(Content.LateIds.AirMattress, "air_mattress", "Luftmatratze", 12, 0.22, true, false, Content.LateIds.AirMattress + Content.LateBlocks.SoftHeadStep, 4.3f) { Epoch = 6, Recovery = 2.3, Into = "auf die" },
        new(Content.LateIds.BivouacTent, "bivouac_tent", "Biwakzelt", 23, 0.18, true, false, Content.LateIds.BivouacTent + Content.LateBlocks.SoftHeadStep, 4.2f) { Epoch = 7, Recovery = 2.5, Into = "in das" },
    ];

    public static bool Is(ushort id) => id >= BlockIds.StrawBag && id < BlockIds.DownBagHead + 4 || id >= BlockIds.SleepFrom && id < BlockIds.SleepEnd || IsStateBed(id);

    /// <summary>Betten mit eigenen Zuständen (Strom und Moderne): Richtung und Kopfteil stecken anders in der Kennung als bei den übrigen.</summary>
    private static bool IsStateBed(ushort id) => Outfit.IsBed(id) || Content.LateBlocks.IsBed(id);

    private static bool IsStateHead(ushort id) => Outfit.IsBedHead(id) || Content.LateBlocks.IsBedHead(id);

    private static int StateHeadStep(ushort id) => Content.LateBlocks.IsBed(id) ? Content.LateBlocks.HeadStepOf(id) : Outfit.HeadStep;

    /// <summary>Der Schlafplatz mit diesem Schlüssel (für Rezepte, Tests und den Probelauf).</summary>
    public static SleepSpot ByKey(string key) => Array.Find(Spots, x => x.Key == key) ?? throw new ArgumentException($"Schlafplatz „{key}“ gibt es nicht");

    /// <summary>Erste Kennung der Vierergruppe (bei Betten Fußteil oder Kopfteil).</summary>
    public static ushort Base(ushort id) => IsStateBed(id) ? Modern.FacingBase(id) : (ushort)(BlockIds.StrawBag + (id - BlockIds.StrawBag) / 4 * 4);

    /// <summary>Der Schlafplatz, auf dem man hier liegen kann: ein Bett oder Sack, auch die Ofenbank, die sonst kein Schlafplatz ist.</summary>
    public static SleepSpot? Here(ushort id) => Of(id) ?? (Content.HearthIds.IsBench(id) ? Content.TileStove.ColdBank : null);

    public static SleepSpot? Of(ushort id)
    {
        if (!Is(id)) return null;
        ushort b = IsStateBed(id) ? Modern.KindAt(id)!.First : Base(id);
        foreach (var spot in Spots)
            if (spot.First == b || spot.HeadFirst == b) return spot;
        return null;
    }

    /// <summary>Richtung 0 bis 3, wie bei <see cref="Facings"/>: dahin zeigt das Kopfende.</summary>
    public static int Facing(ushort id) => IsStateBed(id) ? Modern.FacingOf(id) : (id - BlockIds.StrawBag) % 4;

    /// <summary>Ist es das Kopfteil eines Schlafplatzes (Bett oder Schlafsack)?</summary>
    public static bool IsHead(ushort id) => Is(id) && Of(id) is { HeadFirst: not 0 } spot && (IsStateBed(id) ? IsStateHead(id) : Base(id) == spot.HeadFirst);

    /// <summary>Ist es das Fußteil eines Schlafplatzes (der Teil, der auch der Gegenstand ist)?</summary>
    public static bool IsFoot(ushort id) => Is(id) && Of(id) is { HeadFirst: not 0 } spot && (IsStateBed(id) ? !IsStateHead(id) : Base(id) == spot.First);

    /// <summary>Der andere Teil des Schlafplatzes bei <paramref name="pos"/>: vom Fußteil aus das Kopfteil in Blickrichtung, sonst das Fußteil dahinter.</summary>
    public static (BlockPos Pos, ushort Id)? Partner(BlockPos pos, ushort id)
    {
        if (Of(id) is not { HeadFirst: not 0 } spot) return null;
        int f = Facing(id);
        var (dx, dz) = Facings.Dir(f);
        if (IsStateBed(id)) // beide Teile haben denselben Zustand
            return IsStateHead(id) ? (pos.Offset(-dx, 0, -dz), (ushort)(id - StateHeadStep(id))) : (pos.Offset(dx, 0, dz), (ushort)(id + StateHeadStep(id)));
        return IsHead(id)
            ? (pos.Offset(-dx, 0, -dz), Facings.Make(spot.First, f))
            : (pos.Offset(dx, 0, dz), Facings.Make(spot.HeadFirst, f));
    }
}
