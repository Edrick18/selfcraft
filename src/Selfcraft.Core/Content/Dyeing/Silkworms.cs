using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Die Seidenraupen auf dem Gestell. Ein Gelege Eier gibt acht Raupen; sie fressen Maulbeerlaub, häuten sich viermal, spinnen sich ein, und nach ein paar Tagen sind die Kokons
/// fertig. Wer sie hängen lässt, bekommt Falter und neue Eier. Fehlt Laub oder ist es zu kalt, warten sie; sterben können sie nicht. Zahlen von Claude, vorläufig.
/// </summary>
public static class Silkworms
{
    public const int WormSlot = 0, LeafSlot = 1, CocoonSlot = 2;

    /// <summary>Raupen je Gelege, Gelege je Gestell, Blätter auf dem Gestell.</summary>
    public const int PerClutch = 8, MostClutches = 3, MostLeaves = 48;

    /// <summary>Was auf dem Gestell geschieht (<see cref="BlockContainer.Setting"/>).</summary>
    public enum Stage : byte { Empty, Eggs, Worm1, Worm2, Worm3, Worm4, Spinning, Cocoons }

    /// <summary>Spielstunden je Stufe; fertige Kokons halten so lange, dann schlüpfen die Falter.</summary>
    public static double Hours(Stage s) => s switch { Stage.Eggs => 24, Stage.Spinning => 24, Stage.Cocoons => 96, Stage.Empty => 0, _ => 20 };

    /// <summary>Blätter je Gelege in dieser Stufe: am Ende fressen sie am meisten.</summary>
    public static int Leaves(Stage s) => s switch { Stage.Worm1 => 1, Stage.Worm2 => 2, Stage.Worm3 => 4, Stage.Worm4 => 6, _ => 0 };

    public static int LeavesInAll => Enumerable.Range(0, 8).Sum(i => Leaves((Stage)i));

    /// <summary>Darunter (°C) ruhen sie.</summary>
    public const double Warm = 12;

    public static bool IsWorm(Stage s) => s is >= Stage.Worm1 and <= Stage.Worm4;

    /// <summary>So viele Gelege legen die Falter aus <paramref name="cocoons"/> Kokons: eines mehr, als hineinging, damit man die Zucht erweitern oder ein Gelege tauschen kann.</summary>
    public static int Clutches(int cocoons) => cocoons <= 0 ? 0 : cocoons / PerClutch + 1;

    /// <summary>Beim Laubpflücken sitzt mit dieser Aussicht ein Gelege unter einem Blatt.</summary>
    public const double FindChance = 0.14;

    /// <summary>Blätter je Griff ins Laub, und nach so vielen Spieltagen ist der Ast nachgewachsen.</summary>
    public const int PickLeast = 3, PickMost = 5;
    public const double RegrowDays = 6;

    // ---------------- Abhaspeln ----------------

    /// <summary>So viele Kokons liegen höchstens im heißen Wasser; zwei geben einen Strang Rohseide, so lange (Sekunden) dreht man.</summary>
    public const int MostInKettle = 24, PerSkein = 2, MostSkeins = 16;
    public const double ReelSeconds = 5;
    public const float HotEnough = 65;

    public static string StageName(Stage s) => s switch
    {
        Stage.Eggs => "Eier", Stage.Worm1 => "frisch geschlüpfte Raupen", Stage.Worm2 => "kleine Raupen", Stage.Worm3 => "größere Raupen", Stage.Worm4 => "dicke Raupen",
        Stage.Spinning => "Raupen spinnen sich ein", Stage.Cocoons => "fertige Kokons", _ => "leer",
    };
}

/// <summary>Seife: Lauge aus Asche oder Soda mit Fett sieden, gießen, schneiden, reifen lassen. Zahlen von Claude, vorläufig.</summary>
public static class SoapWorks
{
    /// <summary>Ein Duft: Schlüssel, Name des Stücks, Satzteil, das Kraut dazu (0: keins) und die Farbe der Seife.</summary>
    public sealed record Scent(string Key, string Name, string With, ushort Herb, int Rgb);

    public static readonly Scent[] Scents =
    [
        new("plain", "Kernseife", "", 0, 0xE4D8B6),
        new("lavender", "Lavendelseife", "Lavendel", ItemIds.HerbLavender, 0xC9BCD6),
        new("yarrow", "Schafgarbenseife", "Schafgarbe", ItemIds.HerbYarrow, 0xD3D9AE),
        new("resin", "Harzseife", "Harz", ItemIds.Resin, 0xD9A865),
    ];

    public static int ScentOf(ushort soap) => (soap - DyeingIds.FreshSoap) % DyeingIds.Scents;

    /// <summary>Welcher Duft aus diesem Kraut wird; 0: keiner.</summary>
    public static int ScentFrom(ushort herb) => System.Math.Max(0, Array.FindIndex(Scents, s => s.Herb != 0 && s.Herb == herb));

    public const int HerbsPerKettle = 2;

    // ---------------- Lauge ----------------

    /// <summary>Im Fass: Asche oder Soda in Wasser; die Lauge steht über Nacht, Soda löst sich schneller.</summary>
    public static IEnumerable<Barrels.Recipe> BarrelRecipes() =>
    [
        new(ItemIds.WaterLiquid, ItemIds.WoodAsh, 1, DyeingIds.Lye, 0, 1, 2, 8),
        new(ItemIds.WaterLiquid, ItemIds.Potash, 1, DyeingIds.Lye, 0, 1, 5, 1),
        new(ItemIds.WaterLiquid, DyeingIds.Soda, 1, DyeingIds.Lye, 0, 1, 5, 1),
    ];

    // ---------------- Form ----------------

    /// <summary>Eine Form nimmt 10 l Seifenmasse und gibt so viele Stücke.</summary>
    public const int Liters = Barrels.BucketLiters, Bars = 8;

    /// <summary>Spielstunden bis zum Schneiden; dann reifen die Stücke in der Form oder am Trockengestell.</summary>
    public const double SetHours = 8, RipeHours = 48;

    /// <summary>Was in der Form ist (<see cref="BlockContainer.Setting"/>, der Duft steht in Setting2).</summary>
    public enum Stage : byte { Empty, Poured, Firm, Cut, Ripe }

    // ---------------- Waschen ----------------

    /// <summary>So oft kann man sich mit einem Stück waschen.</summary>
    public const int Washes = 24;

    /// <summary>Ein Block, an dem man sich waschen kann, wenn Wasser darin ist: Becken, Spüle, Wanne, Dusche, Brunnenbecken, Vogelbad, Fass und Regentonne.</summary>
    public static bool IsWashPlace(ushort id) =>
        HouseIds.Is(id) && HouseIds.PartOf(id) is HousePart.Basin or HousePart.Sink or HousePart.Tub or HousePart.Shower || LeisureIds.IsBasin(id) || LeisureIds.IsBowl(id) || LeisureIds.IsBirdbath(id)
        || ContainerRules.KindOf(id) is ContainerKind.Barrel or GardenIds.RainBarrelKind;

    /// <summary>Frisch gewaschen: so viele Spielstunden; Hunger kommt etwas langsamer, Wunden heilen sauberer. Ohne Waschen geschieht nichts.</summary>
    public const double FreshHours = 12, FreshHunger = 0.95, FreshHealing = 1.15;
}
