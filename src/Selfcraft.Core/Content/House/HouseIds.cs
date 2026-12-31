using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Die Stücke des Pakets House. Die Reihenfolge ist die von <see cref="HouseIds.Kinds"/>.</summary>
public enum HousePart : byte
{
    Base, Drawers, Sink, WallCabinet, Crockery,                                     // Küche
    Basin, Tub, Shower, Toilet, Mirror, TowelRail, Washer,                          // Bad
    Sofa, Dresser, Nightstand, CoatRack, WallClock, TallClock, Fireplace,           // Wohnen
    Radio, CeilingFan, StandFan,                                                    // Geräte
    Tube, Spot, ArcLamp, TableLamp, PathLight, LampPost, Fairy, WallLight,          // Lampen
}

/// <summary>
/// Ein Stück mit allen seinen Kennungen. Sie liegen ab <see cref="First"/> hintereinander: Ausführung (Farbe, Holz), darin Teil (untere oder obere Hälfte,
/// Kopf und Fuß), darin Anbringung, darin Zustand, darin Richtung. Die erste Kennung jeder Ausführung ist der Gegenstand.
/// </summary>
/// <param name="Halves">So viele Blöcke gehören zusammen: bei der Wanne nebeneinander, sonst übereinander.</param>
/// <param name="Phases">Zustände: bei Geräten ohne Strom, an, von Hand aus; bei Wasser siehe <see cref="HouseIds"/>.</param>
/// <param name="Faces">Vier Richtungen oder nur eine, wenn das Stück ringsum gleich aussieht.</param>
public sealed record HouseKind(HousePart Part, string Key, int Styles, int Halves, int Phases, int Faces, params Mount[] Mounts)
{
    public ushort First { get; init; }

    public int PerStyle => Halves * Mounts.Length * Phases * Faces;

    public int Count => Styles * PerStyle;

    /// <summary>Verbrauch in Watt; 0: hängt nicht am Strom.</summary>
    public double Watts { get; init; }

    /// <summary>Licht, wenn es an ist (0–15).</summary>
    public byte Light { get; init; }

    /// <summary>Teil, der leuchtet (beim Laternenmast der Kopf).</summary>
    public int LitHalf => Halves - 1;

    public bool IsLamp => Part >= HousePart.Tube;

    public bool IsPowered => Watts > 0;
}

/// <summary>Was eine Kennung sagt: Ausführung, Teil, Anbringung, Zustand und Richtung (0 bis 3, dort ist die Wand oder die Rückseite).</summary>
public readonly record struct HouseSpot(HouseKind Kind, int Style, int Half, int MountNo, int Phase, int Facing)
{
    public Mount Mount => Kind.Mounts[MountNo];
}

/// <summary>
/// Kennungen des Pakets House (docs/BEREICHE.md: Blöcke 57000–58999, Gegenstände 27900–28199, Rezepte 48000–48999) und die Fragen an sie.
/// Sie stecken in Spielständen: nie umnummerieren, neue Stücke nur hinten anfügen.
/// </summary>
public static class HouseIds
{
    public const ushort First = 57000, End = 59000, FirstItem = 27900, EndItem = 28200;
    public const int FirstRecipe = 48000, Recipes = 1000, FirstProbe = 9600;

    /// <summary>Von Hand ausgeschaltete elektrische Lampen des Kerns, dahinter gelöschte Lampen mit Flamme (<see cref="SnuffedLamps"/>).</summary>
    public const ushort LampsOff = 58240, Snuffed = 58260;

    /// <summary>Sanitärkeramik aus Feuerton: geformt und nach dem Brand in der Grube.</summary>
    public const ushort RawCeramic = FirstItem, Ceramic = FirstItem + 1;

    // ---------------- Ausführungen ----------------

    /// <summary>Küchenfronten: fünf Lacke, dahinter Eiche, Walnuss und Birke.</summary>
    public const int Lacquers = 5;
    public static readonly (string Key, string Name)[] Lacks = [("white", "Weiß"), ("grey", "Grau"), ("red", "Rot"), ("green", "Grün"), ("blue", "Blau")];
    public static readonly int[] FrontWoods = [0, 5, 1];
    public static int Fronts => Lacquers + FrontWoods.Length;

    /// <summary>Geschirr: eigene Formen, in der Reihenfolge ihrer Kennungen.</summary>
    public static readonly (string Key, string Name)[] Wares =
    [
        ("plate_stack", "Tellerstapel"), ("dinner_plate", "Teller mit Besteck"), ("mug_set", "Kaffeetassen"), ("glass_set", "Trinkgläser"),
        ("water_carafe", "Karaffe"), ("knife_block", "Messerblock"), ("fruit_bowl", "Obstschale"), ("dish_rack", "Abtropfgestell"),
    ];
    public const int WarePlate = 1, WareBowl = 6;

    /// <summary>Sanitärkeramik: weiß, mintgrün und rosa.</summary>
    public static readonly (string Key, string Name)[] Ceramics = [("white", "Weiß"), ("mint", "Mintgrün"), ("rose", "Rosa")];

    public static readonly (string Key, string Name)[] Mirrors = [("wall_mirror", "Wandspiegel"), ("oval_mirror", "Ovaler Wandspiegel"), ("mirror_cabinet", "Spiegelschrank")];

    /// <summary>Sofa: die elf Tücher von <see cref="HomeIds.Cloths"/>, dahinter Leder.</summary>
    public const int LeatherSofa = HomeIds.Cloths;

    public static readonly (string Key, string Name)[] Clocks = [("kitchen_clock", "Küchenuhr"), ("office_clock", "Bahnhofsuhr"), ("wood_clock", "Hölzerne Wanduhr")];

    /// <summary>Standuhren: Eiche, Kiefer, Ahorn, Walnuss, Mammutbaum, Ebenholz.</summary>
    public static readonly int[] ClockWoods = [0, 2, 3, 5, 8, 10];

    public static readonly (string Key, string Name)[] Hearths = [("fireplace", "Offener Kamin aus Ziegel"), ("stone_fireplace", "Offener Kamin aus Bruchstein"), ("white_fireplace", "Weißer Kamin")];

    public static readonly (string Key, string Name)[] Radios = [("radio", "Radio"), ("portable_radio", "Kofferradio")];
    public static readonly (string Key, string Name)[] CeilingFans = [("ceiling_fan", "Deckenventilator"), ("steel_ceiling_fan", "Deckenventilator aus Edelstahl")];

    /// <summary>Schirme der Tischlampe: Tücher.</summary>
    public static readonly int[] Shades = [(int)Dye.White, (int)Dye.Yellow, (int)Dye.Red, (int)Dye.Green, (int)Dye.Blue, HomeIds.Pink];

    public static readonly (string Key, string Name)[] Posts = [("lamp_post", "Laternenmast"), ("street_light", "Straßenleuchte")];
    public static readonly (string Key, string Name)[] Spots = [("spotlight", "Strahler"), ("white_spotlight", "Weißer Strahler")];
    public static readonly (string Key, string Name)[] Fairies = [("fairy_lights", "Lichterkette"), ("colored_fairy_lights", "Bunte Lichterkette")];
    public static readonly (string Key, string Name)[] WallLights = [("wall_light", "Wandleuchte"), ("up_down_light", "Fassadenleuchte")];

    // ---------------- Zustände ----------------

    /// <summary>Geräte und Lampen: wartet auf Strom, läuft, von Hand aus.</summary>
    public const int Waiting = 0, On = 1, Off = 2;

    /// <summary>Wasserhahn, Dusche und Spülung: zu, läuft. Die Wanne zählt dazu ihren Stand, 0 bis <see cref="TubFull"/>.</summary>
    public const int TubFull = 3, TubLevels = TubFull + 1;

    // ---------------- Tabelle ----------------

    public static readonly HouseKind[] Kinds = Number(
    [
        new(HousePart.Base, "kitchen_cabinet", 8, 1, 1, 4, Mount.Floor),
        new(HousePart.Drawers, "kitchen_drawers", 8, 1, 1, 4, Mount.Floor),
        new(HousePart.Sink, "kitchen_sink", 8, 1, 2, 4, Mount.Floor),
        new(HousePart.WallCabinet, "wall_cabinet", 8, 1, 1, 4, Mount.Wall),
        new(HousePart.Crockery, "", 8, 1, 1, 4, Mount.Floor),
        new(HousePart.Basin, "washbasin", 3, 1, 2, 4, Mount.Wall),
        new(HousePart.Tub, "bathtub", 3, 2, 2 * TubLevels, 4, Mount.Floor),
        new(HousePart.Shower, "shower", 1, 2, 2, 4, Mount.Floor),
        new(HousePart.Toilet, "toilet", 3, 1, 2, 4, Mount.Floor),
        new(HousePart.Mirror, "", 3, 1, 1, 4, Mount.Wall),
        new(HousePart.TowelRail, "towel_rail", HomeIds.Cloths, 1, 1, 4, Mount.Wall),
        new(HousePart.Washer, "washing_machine", 1, 1, 2, 4, Mount.Floor) { Watts = 60 },
        new(HousePart.Sofa, "sofa", HomeIds.Cloths + 1, 1, 1, 4, Mount.Floor),
        new(HousePart.Dresser, "dresser", HomeIds.Woods, 1, 1, 4, Mount.Floor),
        new(HousePart.Nightstand, "nightstand", HomeIds.Woods, 1, 1, 4, Mount.Floor),
        new(HousePart.CoatRack, "coat_rack", HomeIds.Woods, 1, 1, 4, Mount.Wall),
        new(HousePart.WallClock, "", 3, 1, 1, 4, Mount.Wall),
        new(HousePart.TallClock, "grandfather_clock", 6, 2, 1, 4, Mount.Floor),
        new(HousePart.Fireplace, "", 3, 1, 2, 4, Mount.Floor) { Light = 14 },
        new(HousePart.Radio, "", 2, 1, 3, 4, Mount.Floor) { Watts = 4 },
        new(HousePart.CeilingFan, "", 2, 1, 3, 1, Mount.Ceiling) { Watts = 10 },
        new(HousePart.StandFan, "stand_fan", 1, 1, 3, 4, Mount.Floor) { Watts = 8 },
        new(HousePart.Tube, "tube_light", 1, 1, 3, 4, Mount.Ceiling, Mount.Wall) { Watts = 6, Light = 15 },
        new(HousePart.Spot, "", 2, 1, 3, 4, Mount.Ceiling, Mount.Wall, Mount.Floor) { Watts = 7, Light = 15 },
        new(HousePart.ArcLamp, "arc_lamp", 1, 2, 3, 4, Mount.Floor) { Watts = 5, Light = 14 },
        new(HousePart.TableLamp, "table_lamp", 6, 1, 3, 1, Mount.Floor) { Watts = 3, Light = 12 },
        new(HousePart.PathLight, "path_light", 1, 1, 3, 1, Mount.Floor) { Watts = 3, Light = 12 },
        new(HousePart.LampPost, "", 2, 3, 3, 4, Mount.Floor) { Watts = 12, Light = 15 },
        new(HousePart.Fairy, "", 2, 1, 3, 4, Mount.Ceiling, Mount.Wall) { Watts = 1, Light = 9 },
        new(HousePart.WallLight, "", 2, 1, 3, 4, Mount.Wall) { Watts = 4, Light = 13 },
    ]);

    private static HouseKind[] Number(HouseKind[] all)
    {
        int at = First;
        for (int i = 0; i < all.Length; i++)
        {
            if ((int)all[i].Part != i) throw new InvalidOperationException($"{all[i].Part} steht an Stelle {i}");
            all[i] = all[i] with { First = (ushort)at };
            at += all[i].Count;
        }
        if (at > LampsOff) throw new InvalidOperationException($"Paket House endet bei {at}, Platz ist bis {LampsOff}");
        return all;
    }

    /// <summary>Ende der Kennungen von <see cref="Kinds"/>.</summary>
    public static readonly int EndKinds = Kinds[^1].First + Kinds[^1].Count;

    /// <summary>Die Art zu jeder Kennung; so ist jede Frage nur ein Blick in die Tabelle.</summary>
    private static readonly byte[] Table = [.. Kinds.SelectMany((k, i) => Enumerable.Repeat((byte)i, k.Count))];

    public static HouseKind Kind(HousePart part) => Kinds[(int)part];

    /// <summary>Ein Stück dieses Pakets (ohne die ausgeschalteten Lampen des Kerns).</summary>
    public static bool Is(ushort id) => id >= First && id < EndKinds;

    public static bool IsItem(ushort id) => id is >= FirstItem and < EndItem;

    public static bool IsCeramic(ushort id) => id is RawCeramic or Ceramic;

    public static bool Is(ushort id, HousePart part) => Is(id) && Table[id - First] == (int)part;

    public static HousePart PartOf(ushort id) => (HousePart)Table[id - First];

    public static HouseSpot Of(ushort id)
    {
        var k = Kinds[Table[id - First]];
        int n = id - k.First, facing = n % k.Faces;
        n /= k.Faces;
        int phase = n % k.Phases;
        n /= k.Phases;
        int mount = n % k.Mounts.Length;
        n /= k.Mounts.Length;
        return new(k, n / k.Halves, n % k.Halves, mount, phase, facing);
    }

    public static ushort Make(HouseKind k, int style, int facing = 0, int phase = 0, int half = 0, int mount = 0) =>
        (ushort)(k.First + (((style * k.Halves + half) * k.Mounts.Length + mount) * k.Phases + phase) * k.Faces + (k.Faces == 1 ? 0 : facing & 3));

    public static ushort Make(HousePart part, int style = 0, int facing = 0, int phase = 0, int half = 0, int mount = 0) => Make(Kind(part), style, facing, phase, half, mount);

    public static ushort With(ushort id, int phase) => Of(id) is var s ? Make(s.Kind, s.Style, s.Facing, phase, s.Half, s.MountNo) : id;

    public static ushort AtHalf(ushort id, int half) => Of(id) is var s ? Make(s.Kind, s.Style, s.Facing, s.Phase, half, s.MountNo) : id;

    /// <summary>Der Gegenstand zu einem Block: die erste Kennung seiner Ausführung.</summary>
    public static ushort ItemOf(ushort id)
    {
        var k = Kinds[Table[id - First]];
        return (ushort)(id - (id - k.First) % k.PerStyle);
    }

    public static int StyleOf(ushort id) => Of(id).Style;

    /// <summary>Alle Gegenstände einer Art, in der Reihenfolge ihrer Ausführungen.</summary>
    public static IEnumerable<ushort> Items(HousePart part) => Kind(part) is var k ? Enumerable.Range(0, k.Styles).Select(i => (ushort)(k.First + i * k.PerStyle)) : [];

    public static IEnumerable<ushort> AllItems => Kinds.SelectMany(k => Items(k.Part));

    // ---------------- Richtungen ----------------

    /// <summary>Erste Kennung der Vierergruppe (Richtungen); 0, wenn der Block keine vier Richtungen hat.</summary>
    public static ushort FacingBase(ushort id) => Is(id) && Kinds[Table[id - First]] is { Faces: 4 } k ? (ushort)(id - (id - k.First) % 4) : (ushort)0;

    /// <summary>Wo die Wand oder die Rückseite ist.</summary>
    public static int Facing(ushort id) => Of(id).Facing;

    // ---------------- Fragen ----------------

    /// <summary>Die Unterschränke mit durchgehender Arbeitsplatte.</summary>
    public static bool IsCounter(ushort id) => Is(id) && PartOf(id) is HousePart.Base or HousePart.Drawers or HousePart.Sink;

    /// <summary>Steht als Klotz da: fest, und oben kann etwas darauf stehen.</summary>
    public static bool IsBlocky(HousePart part) => part is HousePart.Base or HousePart.Drawers or HousePart.Sink or HousePart.Washer or HousePart.Dresser or HousePart.Nightstand or HousePart.Fireplace;

    public static bool HasBody(ushort id) => Is(id) && IsBlocky(PartOf(id));

    /// <summary>Hängt an Wand oder Decke und fällt ohne sie herunter.</summary>
    public static bool Hangs(ushort id) => Is(id) && Of(id).Mount != Mount.Floor;

    /// <summary>An welcher Seite das Stück befestigt ist (<see cref="PowerNet.Dirs"/>): Wand, Decke oder Boden; −1 bei allem, was als Klotz dasteht.</summary>
    public static int MountDir(ushort id) => Of(id) is var s && s.Mount == Mount.Wall ? PowerNet.FacingDir(s.Facing) : s.Mount == Mount.Ceiling ? 2 : IsBlocky(s.Kind.Part) ? -1 : 3;

    /// <summary>Hängt flach an der Wand und hält niemanden auf.</summary>
    public static bool IsFlat(ushort id) => Is(id) && Of(id) is var s && (s.Kind.Part is HousePart.Mirror or HousePart.TowelRail or HousePart.CoatRack or HousePart.WallClock or HousePart.Fairy or HousePart.CeilingFan
        || s.Kind.IsLamp && s.Mount != Mount.Floor);

    /// <summary>Klein und lose, man geht darüber hinweg.</summary>
    public static bool IsLoose(ushort id) => Is(id) && PartOf(id) is HousePart.Crockery or HousePart.TableLamp or HousePart.Radio;

    /// <summary>Hat einen Wasseranschluss: Spüle, Waschbecken, Toilette, Waschmaschine, die Hahnseite der Wanne und der Fuß der Dusche.</summary>
    public static bool HasWater(ushort id) => Is(id) && Of(id) is { Half: 0 } s && TakesWater(s.Kind.Part);

    private static bool TakesWater(HousePart part) => part is HousePart.Sink or HousePart.Basin or HousePart.Tub or HousePart.Shower or HousePart.Toilet or HousePart.Washer;

    /// <summary>Läuft hier gerade Wasser?</summary>
    public static bool Runs(ushort id) => Is(id) && Of(id) is var s && TakesWater(s.Kind.Part) && (s.Kind.Part == HousePart.Tub ? s.Phase >= TubLevels : s.Phase == 1);

    /// <summary>Stand in der Wanne, 0 bis <see cref="TubFull"/>.</summary>
    public static int TubLevel(ushort id) => Of(id).Phase % TubLevels;

    /// <summary>Liter je Minute, wenn es läuft.</summary>
    public static double WaterUse(ushort id) => !Runs(id) ? 0 : PartOf(id) switch
    {
        HousePart.Tub => 24, HousePart.Shower => 8, HousePart.Toilet => 6, HousePart.Washer => 5, _ => 6,
    };

    /// <summary>Hängt am Stromnetz: alle Geräte und Lampen, bei hohen nur der Fuß.</summary>
    public static bool IsPowered(ushort id) => Is(id) && Kinds[Table[id - First]].IsPowered && Of(id).Half == 0;

    public static bool IsLamp(ushort id) => Is(id) && Kinds[Table[id - First]].IsLamp;

    /// <summary>Leuchtröhren und Lichterketten geben den Strom weiter: Eine ganze Reihe braucht nur ein Kabel.</summary>
    public static bool Conducts(ushort id) => Is(id) && PartOf(id) is HousePart.Tube or HousePart.Fairy;

    /// <summary>Sitzgelegenheiten: Sofa, Toilette und die gefüllte Wanne.</summary>
    public static bool IsSeat(ushort id) => Is(id) && (PartOf(id) is HousePart.Sofa or HousePart.Toilet || IsBath(id));

    /// <summary>Eine Wanne, in der man liegen kann: mindestens zu zwei Dritteln voll.</summary>
    public static bool IsBath(ushort id) => Is(id) && PartOf(id) == HousePart.Tub && TubLevel(id) >= 2;

    public static bool IsFireplace(ushort id) => Is(id) && PartOf(id) == HousePart.Fireplace;

    /// <summary>Aus Tuch: klingt weich.</summary>
    public static bool IsSoft(ushort id) => Is(id) && PartOf(id) == HousePart.Sofa;

    public static bool IsMetal(ushort id) => Is(id) && PartOf(id) is HousePart.Washer or HousePart.StandFan or HousePart.CeilingFan or HousePart.LampPost or HousePart.PathLight or HousePart.ArcLamp or HousePart.Spot;

    public static bool IsDisplay(ushort id) => Is(id) && (PartOf(id) == HousePart.CoatRack || PartOf(id) == HousePart.Crockery && StyleOf(id) is WarePlate or WareBowl);

    /// <summary>So viele Dinge zeigt das Stück: ein Essen auf dem Teller, vier Früchte in der Schale, vier Kleidungsstücke an den Haken.</summary>
    public static int Places(ushort id) => PartOf(id) == HousePart.Crockery && StyleOf(id) == WarePlate ? 1 : 4;

    public static ContainerKind KindOf(ushort id) => PartOf(id) switch
    {
        HousePart.Base or HousePart.Drawers or HousePart.Dresser => ContainerKind.HouseCabinet,
        HousePart.WallCabinet or HousePart.Nightstand => ContainerKind.HouseSmallCabinet,
        HousePart.Mirror when StyleOf(id) == 2 => ContainerKind.HouseSmallCabinet,
        HousePart.Washer => ContainerKind.WashingMachine,
        HousePart.Fireplace => ContainerKind.Stove,
        _ when IsDisplay(id) => ContainerKind.HouseDisplay,
        _ => ContainerKind.None,
    };

    // ---------------- Zusammengehöriges ----------------

    /// <summary>Alle Blöcke eines Stücks, zu dem <paramref name="id"/> an <paramref name="pos"/> gehört, mit ihren Kennungen: übereinander, bei der Wanne nebeneinander.</summary>
    public static IEnumerable<(BlockPos Pos, ushort Id)> Group(BlockPos pos, ushort id)
    {
        var s = Of(id);
        for (int h = 0; h < s.Kind.Halves; h++) yield return (Step(pos, s, h - s.Half), AtHalf(id, h));
    }

    private static BlockPos Step(BlockPos pos, HouseSpot s, int by)
    {
        if (s.Kind.Part != HousePart.Tub) return pos.Offset(0, by, 0);
        var (x, z) = Facings.Dir(s.Facing + 1);
        return pos.Offset(x * by, 0, z * by);
    }
}
