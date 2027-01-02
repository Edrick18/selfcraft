using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Was im Kupferkessel ist. Nur hinten anfügen: Die Zahl steht in Spielständen.</summary>
public enum CauldronStuff : byte { None, Sap, Syrup, Massecuite, Charred, Dark, Milk, Drink, Caramel, Herb, Fruit }

/// <summary>Ein Kaffeebecher: wie viel Müdigkeit er nimmt (Stunden Wachsein), wie viel er wärmt (°C) und wie satt er macht.</summary>
public sealed record PantryCup(ushort Id, string Key, string Name, double Awake, double Warmth, float Satiety, FoodGroup Group);

/// <summary>
/// Regeln und Zahlen des Pakets Pantry: Kaffee, Kakao, Zucker und Essig. Vintage Story 1.22 kennt davon nur den Essig als Flüssigkeit; die Abläufe sind eigene, grob nach
/// dem wirklichen Handwerk. Alle Zahlen vorläufig (Claude).
/// </summary>
public static class PantryRules
{
    // ---------------- Kaffee ----------------

    public static readonly PantryCup[] Cups =
    [
        new(PantryIds.CupMild, "mild_coffee", "Milder Kaffee", 1.5, 0.6, 10, FoodGroup.Vegetable),
        new(PantryIds.CupCoffee, "coffee", "Kaffee", 2, 0.6, 10, FoodGroup.Vegetable),
        new(PantryIds.CupStrong, "strong_coffee", "Kräftiger Kaffee", 2.5, 0.6, 10, FoodGroup.Vegetable),
        new(PantryIds.CupEspresso, "espresso", "Espresso", 3, 0.3, 5, FoodGroup.Vegetable),
        new(PantryIds.CupMilk, "milk_coffee", "Milchkaffee", 1.5, 0.7, 90, FoodGroup.Dairy),
        new(PantryIds.CupChocolate, "hot_chocolate", "Trinkschokolade", 0.5, 0.9, 240, FoodGroup.Dairy),
    ];

    public static PantryCup? CupOf(ushort id) => PantryIds.IsCup(id) ? Cups[id - PantryIds.CupMild] : null;

    /// <summary>Waschen, trocknen und gären in Spielstunden; je Liter Wasser oder Sirup so viele Stück.</summary>
    public const double WashHours = 24, DryHours = 48, CandyHours = 72, PickleHours = 48;
    public const int PerLiter = 4, PicklesPerLiter = 2;

    /// <summary>Röstgrad nach Sekunden auf dem Feuer: roh, hell, mittel, dunkel, verbrannt. In der Trommel bewegt sich alles gleichmäßig, dort hat man länger Zeit.</summary>
    public static readonly double[] PanRoast = [40, 70, 100, 130], DrumRoast = [50, 95, 140, 190];
    public const int PanRoom = 8, DrumRoom = 32;

    public static int RoastStage(double seconds, bool drum)
    {
        var steps = drum ? DrumRoast : PanRoast;
        int n = 0;
        while (n < steps.Length && seconds >= steps[n]) n++;
        return n;
    }

    public static readonly string[] RoastNames = ["noch roh", "hell geröstet", "mittel geröstet", "dunkel geröstet", "verbrannt"];

    public static bool IsRoastable(ushort id) => id is PantryIds.GreenCoffee or PantryIds.CocoaBeans;

    /// <summary>Was man bei diesem Röstgrad aus Pfanne oder Trommel nimmt. Kakao ist von hell bis dunkel gleich gut.</summary>
    public static ushort Roasted(ushort raw, int stage) => stage switch
    {
        0 => raw,
        >= 4 => PantryIds.Burnt,
        _ => raw == PantryIds.CocoaBeans ? PantryIds.RoastedCocoa : (ushort)(PantryIds.RoastLight + stage - 1),
    };

    /// <summary>Welcher Becher aus diesem Pulver wird (0 mild, 1 mittel, 2 kräftig).</summary>
    public static int SortOf(ushort ground) => ground - PantryIds.GroundLight;

    public const int KettleLiters = 4, BrewCups = 4, MokaCups = 3;

    /// <summary>Sekunden, bis ein Liter im Wasserkessel kocht, bis ein Becher durch den Filter ist, bis der Espressokocher oben ist, je Becher in der Maschine.</summary>
    public const double KettleSecondsPerLiter = 8, DripSeconds = 5, MokaSeconds = 30, BrewerSeconds = 5;
    public const double Boiling = 95, WarmFrom = 45;

    /// <summary>So lange bleibt der Kessel nach dem Kochen heiß genug für Kaffee (Spielminuten), auch in der Hand.</summary>
    public const int HotMinutes = 90;
    public const int BrewerWatts = 800;

    public static IEnumerable<ushort> BrewingGear => [PantryIds.Jug, PantryIds.Moka, PantryIds.Brewer];

    public static int CupsOf(PantryGear gear) => gear == PantryGear.Moka ? MokaCups : BrewCups;
    public static double SecondsPerCup(PantryGear gear) => gear switch { PantryGear.Moka => MokaSeconds / MokaCups, PantryGear.Jug => DripSeconds, _ => BrewerSeconds };

    /// <summary>Was ein Becher aus diesem Gerät ist.</summary>
    public static ushort CupFrom(PantryGear gear, int sort) => sort == WithMilk ? PantryIds.CupMilk : gear == PantryGear.Moka ? PantryIds.CupEspresso : (ushort)(PantryIds.CupMild + sort);

    /// <summary>Sorte in der Kanne, wenn Milch darin ist; ein Liter reicht für die ganze Kanne.</summary>
    public const int WithMilk = 3;

    // ---------------- Kakao ----------------

    public const int BoxPods = 16, BeansPerPod = 2;
    public const double FermentHours = 96, TurnFrom = 20, TurnGains = 12, FermentCold = 15;

    /// <summary>Im Kupferkessel: zwei Kakaomasse und ein Zucker füllen eine Form, mit einem Liter Milch wird es Vollmilch. Mit einem Liter je Masse wird es Trinkschokolade, ein Becher je Liter.</summary>
    public const int MassRoom = 8, SugarRoom = 8, MilkRoom = 8, MassPerPortion = 2;

    /// <summary>Sekunden Rühren auf dem Feuer, bis Schokolade glatt ist; ohne Rühren steht sie still.</summary>
    public const double StirSeconds = 12;

    /// <summary>So lange muss eine gefüllte Form in der Kühle stehen (Spielstunden), ab dieser Temperatur wird sie nicht mehr fest, und ab dieser schmilzt Schokolade.</summary>
    public const double SetHours = 2, SetBelow = 20, MeltsFrom = 30, MeltSoftHours = 1.5;
    public const int BarsPerPortion = 3, PralinesPerPortion = 6, CandiesPerPortion = 6;

    public static bool IsChocolate(ushort id) => id is PantryIds.BarDark or PantryIds.BarMilk || PantryIds.IsPraline(id);

    /// <summary>Was geschmolzen davon bleibt.</summary>
    public static ushort Molten(ushort id) => id == PantryIds.BarDark ? PantryIds.MoltenDark : PantryIds.MoltenMilk;

    // ---------------- Zucker ----------------

    public const int CaneLiters = 5, CanePerPress = 16;

    /// <summary>Ein Ansatz sind fünf Liter Saft: eingekocht zwei Liter Sirup, weiter gekocht eine Zuckerhutform voll. Sekunden je Ansatz.</summary>
    public const int SapPerBatch = 5, SyrupPerBatch = 2, CauldronBatches = 4;
    public const double SyrupSeconds = 25, MasseSeconds = 30, CharSeconds = 45;

    /// <summary>So lange tropft die Melasse aus dem Zuckerhut (Spielstunden), und so viel Zucker gibt einer.</summary>
    public const double LoafHours = 12;
    public const int SugarPerLoaf = 8, MolassesPerLoaf = 1, TrayLiters = 4;

    /// <summary>Bonbonmasse: je Portion zwei Zucker und eine Zutat.</summary>
    public const int SugarPerCandy = 2;
    public const double CandySeconds = 20;

    /// <summary>Was eine Zutat aus der Zuckermasse macht; null: gehört nicht hinein.</summary>
    public static CauldronStuff? CandyOf(ushort item) =>
        MeadowItems.IsButter(item) ? CauldronStuff.Caramel
        : MeadowItems.Seasons(item) || MeadowItems.TeaOf(item) is not null && !IsGroundCoffee(item) ? CauldronStuff.Herb
        : IsSweetFruit(item) ? CauldronStuff.Fruit : null;

    private static bool IsGroundCoffee(ushort id) => PantryIds.IsGround(id);

    /// <summary>Obst für Bonbons, kandierte Früchte und Fruchtpralinen.</summary>
    public static bool IsSweetFruit(ushort item) => Pies.IsCakeFruit(item);

    /// <summary>So viel Zucker ersetzt einen Eimer Honig in Marmelade, Brei und Kompott: je Portion einer.</summary>
    public const float SugarSatiety = 140, CaneSatiety = 40;

    // ---------------- Essig ----------------

    public const int CrockLiters = 10;

    /// <summary>So lange wird Gegorenes im offenen Topf zu Essig (Spielstunden bei <see cref="VinegarWarm"/> °C), und wie viel schneller es mit einem Rest Essig darin geht.</summary>
    public const double VinegarHours = 168, VinegarWarm = 20, VinegarCold = 8, MotherFactor = 2;

    public const double VinegarKeepsHours = 8640, VinegarTurnsHours = 960;
    public const int SaladVinegar = 1;

    public static readonly ushort[] Pickles = [ItemIds.Carrot, ItemIds.Onion, ItemIds.Turnip, ItemIds.Parsnip, ItemIds.Cabbage, ItemIds.PumpkinSlice, ItemIds.Fennel];

    /// <summary>Obst, das in Sirup kandiert.</summary>
    public static readonly ushort[] Candied = [ItemIds.Berries, ItemIds.Grapes, ItemIds.PineappleSlice, .. Orchard.OrchardItems.InPot.Where(f => !f.Vegetable).Select(f => f.Id)];

    /// <summary>Wird dieses Getränk an der Luft sauer? Wein, Bier, Met, aber nicht Gebranntes.</summary>
    public static bool Sours(ushort liquid) => Drinks.ByLiquid(liquid) is { Alcohol: > 0, Distilled: false };

    /// <summary>Essig im Eimer wischt Rost ab, einen Liter je Fleck.</summary>
    public static bool Dissolves(ItemStack held, OverlayGroup group) => group == OverlayGroup.Rust && held.Id == PantryIds.BucketVinegar;

    // ---------------- Anschluss an Fass, Mühle, Gestell, Presse ----------------

    public static IEnumerable<Barrels.Recipe> BarrelRecipes() =>
    [
        new(ItemIds.WaterLiquid, PantryIds.Cherries, PerLiter, 0, PantryIds.WashedBeans, PerLiter, Hours: WashHours),
        .. Pickles.Select(p => new Barrels.Recipe(PantryIds.VinegarLiquid, p, PicklesPerLiter, 0, PantryIds.VinegarPickles, PicklesPerLiter, Hours: PickleHours)),
        .. Candied.Select(f => new Barrels.Recipe(PantryIds.SyrupLiquid, f, PerLiter, 0, PantryIds.CandiedFruit, PerLiter, Hours: CandyHours)),
    ];

    public static IEnumerable<MachineRecipe> MillRecipes() =>
    [
        new(ContainerKind.Mill, PantryIds.RoastLight, PantryIds.GroundLight, 1, 3),
        new(ContainerKind.Mill, PantryIds.RoastMedium, PantryIds.GroundMedium, 1, 3),
        new(ContainerKind.Mill, PantryIds.RoastDark, PantryIds.GroundDark, 1, 3),
        new(ContainerKind.Mill, PantryIds.RoastedCocoa, PantryIds.CocoaMass, 1, 4),
        new(ContainerKind.Mill, PantryIds.SugarLoaf, PantryIds.Sugar, SugarPerLoaf, 4),
    ];

    public static IEnumerable<DryJob> DryJobs => [new(PantryIds.WashedBeans, PantryIds.GreenCoffee, DryHours), new(PantryIds.Fermented, PantryIds.CocoaBeans, DryHours)];

    /// <summary>Hinten an <see cref="Drinks.All"/>: zum Kochen, nicht zum Trinken, aber aus denselben Eimern und Fässern.</summary>
    public static IEnumerable<Drinks.Drink> DrinkList() =>
    [
        new("Zuckersaft", PantryIds.SapLiquid, PantryIds.BucketSap, 0, PantryIds.CaneStalk, FruitCount: CanePerPress, FruitLiters: CaneLiters) { Surface = 0 },
        new("Zuckersirup", PantryIds.SyrupLiquid, PantryIds.BucketSyrup, 0) { Surface = 1 },
        new("Melasse", PantryIds.MolassesLiquid, PantryIds.BucketMolasses, 0) { Surface = 2 },
        new("Essig", PantryIds.VinegarLiquid, PantryIds.BucketVinegar, 0) { Surface = 3 },
    ];

    /// <summary>In der Presse ist Rübe gleich Rohr.</summary>
    public static ushort Pressed(ushort fruit) => fruit == PantryIds.SugarBeet ? PantryIds.CaneStalk : fruit;

    public static bool IsBucket(ushort id) => id is PantryIds.BucketSap or PantryIds.BucketSyrup or PantryIds.BucketMolasses or PantryIds.BucketVinegar;
    public static bool IsLiquid(ushort id) => id is PantryIds.SapLiquid or PantryIds.SyrupLiquid or PantryIds.MolassesLiquid or PantryIds.VinegarLiquid;

    public static (double FreshHours, double TransitionHours, double Rot)? Perish(ushort id) => id switch
    {
        PantryIds.Cherries => (240, 72, 1),
        PantryIds.Pod => (336, 96, 1),
        PantryIds.WashedBeans or PantryIds.Fermented => (168, 48, 1),
        PantryIds.CaneStalk => (360, 120, 1),
        PantryIds.SugarBeet => (4320, 720, 1),
        PantryIds.CandiedFruit => (4320, 720, 0.5),
        PantryIds.VinegarPickles => (VinegarKeepsHours, VinegarTurnsHours, 0.5),
        PantryIds.Salad => (36, 12, 1),
        PantryIds.BarDark or PantryIds.BarMilk or PantryIds.MoltenDark or PantryIds.MoltenMilk => (6480, 720, 0.5),
        >= PantryIds.PralineNut and <= PantryIds.PralinePlain => (1440, 240, 0.5),
        >= PantryIds.CupMild and < PantryIds.CupMild + PantryIds.CupKinds => (24, 24, 1),
        _ => null,
    };

    /// <summary>Hält es auf, wenn man dagegen läuft? Kannen, Pfanne und flache Formen schiebt man beiseite.</summary>
    public static bool HasBody(ushort id) => PantryIds.IsGear(id) && PantryIds.GearOf(id) is PantryGear.Drum or PantryGear.DrumLit or PantryGear.Brewer or PantryGear.BrewerOn or PantryGear.FermentBox
        or PantryGear.Cauldron or PantryGear.LoafMold or PantryGear.LoafMoldFull or PantryGear.VinegarCrock;

    // ---------------- Mit der Hand ----------------

    /// <summary>Was ein Rechtsklick damit hier tut, für den Hinweis an der Taste; null: Dieses Paket geht der Klick nichts an.</summary>
    public static string? Job(ushort block, ushort held, bool sneak)
    {
        if (!sneak && Plants(held) is { } plant && Soil.CanPlant(block)) return plant == PantryPlant.Cane ? "Halm stecken" : "einpflanzen";
        if (PantryIds.IsCupSet(block)) return sneak ? null : held == 0 ? "trinken" : PantryIds.IsCup(held) || PantryIds.Is(held, PantryGear.Jug) || PantryIds.Is(held, PantryGear.Moka) ? "einschenken" : null;
        if (PantryIds.IsPlant(block))
            return sneak || held != 0 && BlockRegistry.Exists(held) ? null : block switch
            {
                PantryIds.CoffeeRipe => "Kirschen pflücken",
                PantryIds.CocoaRipe => "Frucht abnehmen",
                >= PantryIds.CaneStem and <= PantryIds.CanePlume => "Rohr schneiden",
                _ => null,
            };
        if (!PantryIds.IsGear(block)) return null;
        var gear = PantryIds.GearOf(block);
        if (sneak) return held != 0 ? null : PantryIds.IsPortable(block) ? "samt Inhalt nehmen" : gear switch { PantryGear.Drum or PantryGear.DrumLit => "Bohnen herausnehmen", PantryGear.Cauldron => "Zutaten herausnehmen", _ => null };
        bool empty = held == 0;
        switch (gear)
        {
            case PantryGear.Kettle: return held == ItemIds.BucketWater ? "Wasser eingießen" : held == ItemIds.Bucket ? "Wasser ausgießen" : empty ? "ansehen" : null;
            case PantryGear.RoastPan: return IsRoastable(held) ? "Bohnen einfüllen" : empty ? "Bohnen herausnehmen" : null;
            case PantryGear.Drum or PantryGear.DrumLit:
                return IsRoastable(held) ? "Bohnen einfüllen" : empty ? gear == PantryGear.DrumLit ? "drehen: halten" : "Bohnen herausnehmen" : FeedsDrum(held) ? "Brennstoff nachlegen" : null;
            case PantryGear.Jug or PantryGear.Moka or PantryGear.Brewer or PantryGear.BrewerOn:
                return PantryIds.IsGround(held) ? "Kaffeepulver einfüllen" : held == ItemIds.Cup ? "Becher füllen" : held == ItemIds.BucketMilk ? "Milch zugeben"
                    : gear == PantryGear.Jug && PantryIds.Is(held, PantryGear.Kettle) ? "aufgießen" : gear != PantryGear.Jug && held == ItemIds.BucketWater ? "Wasser eingießen"
                    : !empty ? null : PantryIds.IsBrewer(block) ? gear == PantryGear.Brewer ? "einschalten" : "ausschalten" : "Kaffeesatz ausklopfen";
            case PantryGear.FermentBox: return held == PantryIds.Pod ? "aufbrechen und einfüllen" : empty ? "wenden oder herausnehmen" : null;
            case PantryGear.Cauldron:
                return held is PantryIds.BucketSap or PantryIds.BucketSyrup or ItemIds.BucketMilk ? "eingießen" : held is PantryIds.CocoaMass or PantryIds.Sugar or PantryIds.MoltenDark or PantryIds.MoltenMilk || CandyOf(held) is not null ? "hineingeben"
                    : held == ItemIds.Cup ? "Becher füllen" : held == ItemIds.Bucket ? "ausschöpfen" : PantryIds.IsMold(held) && !PantryIds.IsFullMold(held) ? "Form ausgießen" : empty ? "rühren: halten" : null;
            case PantryGear.BarMoldFull or PantryGear.PralineMoldFull or PantryGear.LoafMoldFull or PantryGear.LoafMold:
                return gear == PantryGear.PralineMoldFull && FillingOf(held) > 0 ? "Füllung eindrücken" : gear is PantryGear.LoafMold or PantryGear.LoafMoldFull && held is ItemIds.Bucket or PantryIds.BucketMolasses ? "Melasse abgießen"
                    : !empty ? null : gear == PantryGear.LoafMold ? "ansehen" : "ausklopfen";
            case PantryGear.VinegarCrock: return held == ItemIds.Bucket ? "ausschöpfen" : Sours(Barrels.LiquidIn(held)) || held == PantryIds.BucketVinegar ? "eingießen" : empty ? "ansehen" : null;
            default: return null;
        }
    }

    /// <summary>Was daraus wächst, steckt man es in den Boden.</summary>
    public static PantryPlant? Plants(ushort item) => item switch { PantryIds.Cherries => PantryPlant.Coffee, PantryIds.CaneStalk => PantryPlant.Cane, PantryIds.Pod => PantryPlant.Cocoa, _ => null };

    /// <summary>Füllung einer Praline (<see cref="PantryLook.Fillings"/>): Nuss, Frucht, Karamell; 0: keine.</summary>
    public static int FillingOf(ushort item) => IsNut(item) ? 1 : IsSweetFruit(item) || item == PantryIds.CandiedFruit ? 2 : item == PantryIds.Caramels ? 3 : 0;

    public static bool IsNut(ushort item) => item is ItemIds.Peanut or ItemIds.Walnut;

    /// <summary>Brennstoff unter der Trommel: trockenes Kleinholz und Kohle; so viele Sekunden fasst die Wanne.</summary>
    public const double DrumFuelRoom = 400;
    public static bool FeedsDrum(ushort item) => item is ItemIds.Firewood or ItemIds.Stick or ItemIds.Charcoal or ItemIds.Coal or ItemIds.Coke or ItemIds.Lignite or ItemIds.Anthracite or ItemIds.PeatPiece;

    /// <summary>Dreht oder rührt man hier gerade mit gehaltener Taste (mit leerer Hand)?</summary>
    public static bool Cranks(ushort block, int look)
    {
        if (PantryIds.Is(block, PantryGear.DrumLit)) return RoastLook.Of(look).Count > 0;
        return PantryIds.Is(block, PantryGear.Cauldron) && CauldronLook.Of(look) is { Hot: true, Stuff: CauldronStuff.None } c && Stirred(PantryCook.Evaluate(c.Mass, c.Sugar, c.Milk, c.Flavor).Makes);
    }

    /// <summary>Schokolade will gerührt werden, Zuckermasse schmilzt von selbst.</summary>
    public static bool Stirred(CauldronStuff makes) => makes is CauldronStuff.Dark or CauldronStuff.Milk or CauldronStuff.Drink;

    /// <summary>In welche Form gehört das?</summary>
    public static bool Fits(PantryGear mold, CauldronStuff stuff) => mold switch
    {
        PantryGear.LoafMold => stuff == CauldronStuff.Massecuite,
        PantryGear.BarMold => stuff is CauldronStuff.Dark or CauldronStuff.Milk,
        PantryGear.PralineMold => stuff is CauldronStuff.Dark or CauldronStuff.Milk or >= CauldronStuff.Caramel,
        _ => false,
    };

    /// <summary>Sorte in der Form (<see cref="PantryLook.MoldSorts"/>).</summary>
    public static int MoldSort(CauldronStuff stuff) => stuff switch { CauldronStuff.Milk => 1, >= CauldronStuff.Caramel => stuff - CauldronStuff.Caramel + 2, _ => 0 };

    // ---------------- In der Hand mit Inhalt ----------------

    /// <summary>Der Wasserkessel in der Hand: Liter und bis zu welcher Spielminute das Wasser heiß genug zum Aufgießen ist.</summary>
    public static int PackKettle(int liters, int hotUntil) => liters | System.Math.Max(0, hotUntil) << 3;
    public static (int Liters, int HotUntil) KettleOf(int extra) => (extra & 7, extra >> 3);

    /// <summary>Was in einem Gerät in der Hand ist, für Name und Lexikon; null: leer.</summary>
    public static string? Inside(ItemStack s)
    {
        if (!PantryIds.IsPortable(s.Id) || s.Extra == 0 && !PantryIds.IsFullMold(s.Id)) return null;
        return PantryIds.Is(s.Id, PantryGear.Kettle) ? $"{KettleOf(s.Extra).Liters} l Wasser" : PantryLook.Describe(s.Id, s.Extra);
    }
}
