using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Was für Stücke im Glas liegen.</summary>
public enum CanSort : byte { None, Fruit, Vegetable, Meat }

/// <summary>Wie es um das Eingemachte steht. Die Zahlen stecken in <see cref="ItemStack.Extra"/>: nur hinten anfügen, höchstens acht.</summary>
public enum CanState : byte { Raw, Good, Short, Leaky, Spoiled, Opened }

/// <summary>Ein Handgriff an einem abgestellten Glas oder einer Dose.</summary>
public enum CanWork : byte
{
    None, AddPiece, AddServing, PutRing, PutLid, PutCork, PutWax, PutCanLid, SolderLid, HammerLid, PutLabel, OpenCan, CutCan, DrawServing, TakeBack, PourOut,
}

/// <summary>
/// Einmachgläser und Konservendosen: reine Regeln, von Server und Spiel gemeinsam benutzt. Ein Gefäß fasst vier Stücke Obst, Gemüse oder Fleisch oder zwei Portionen aus dem
/// Kochtopf. In <see cref="ItemStack.Extra"/> stehen die Zutaten (24 Bits, wie in der Schüssel), das Gericht, ob nur eine Portion darin ist, der Zustand und das Etikett; in
/// <see cref="ItemStack.Data"/> steht, wann es verdirbt. Alle Zahlen vorläufig.
/// </summary>
public static class Canning
{
    public const int Pieces = Cooking.PotSlots, Portions = 2;

    private const int MixMask = 0xFFFFFF, KindShift = 24, KindMask = 7, StateShift = 28, StateMask = 7;
    private const uint HalfBit = 1u << 27, LabelBit = 1u << 31;

    // ---------------- Was darin steht ----------------

    public static int MixOf(ItemStack s) => s.Extra & MixMask;

    /// <summary>Das Gericht aus dem Topf, oder null bei Stücken.</summary>
    public static MealKind? MealIn(ItemStack s) => PreserveIds.IsFilled(s.Id) && (s.Extra >> KindShift & KindMask) is > 0 and var k ? Meals[System.Math.Min(k, Meals.Length) - 1] : null;

    /// <summary>Was sich aus dem Topf abfüllen lässt; die Stelle + 1 steckt in Spielständen.</summary>
    public static readonly MealKind[] Meals = [MealKind.MeatStew, MealKind.VegetableStew, MealKind.Porridge, MealKind.Soup, MealKind.Jam, MealKind.Compote];

    public static CanState StateOf(ItemStack s) => (CanState)(s.Extra >> StateShift & StateMask);

    public static bool IsLabeled(ItemStack s) => ((uint)s.Extra & LabelBit) != 0;

    public static ItemStack With(ItemStack s, CanState state) => s with { Extra = (int)((uint)s.Extra & ~((uint)StateMask << StateShift) | (uint)state << StateShift) };

    public static ItemStack Labeled(ItemStack s) => s with { Extra = (int)((uint)s.Extra | LabelBit) };

    /// <summary>Die Stücke darin; leer, wenn ein Gericht darin ist.</summary>
    public static IReadOnlyList<ushort> PiecesIn(ItemStack s) => PreserveIds.IsFilled(s.Id) && MealIn(s) is null ? Cooking.Ingredients(MixOf(s)) : [];

    /// <summary>So viele Portionen eines Gerichts sind darin (0 bei Stücken).</summary>
    public static int PortionsIn(ItemStack s) => MealIn(s) is null ? 0 : ((uint)s.Extra & HalfBit) != 0 ? 1 : Portions;

    public static bool IsFull(ItemStack s) => MealIn(s) is null ? PiecesIn(s).Count >= Pieces : PortionsIn(s) >= Portions;

    private static int Pack(int mix, int kind, bool half, CanState state) => (int)((uint)(mix & MixMask) | (uint)kind << KindShift | (half ? HalfBit : 0) | (uint)state << StateShift);

    /// <summary>Ein Gefäß <paramref name="vessel"/> mit diesen Stücken.</summary>
    public static ItemStack OfPieces(ushort vessel, IEnumerable<ushort> pieces, CanState state = CanState.Raw) => new(vessel, 1, 0, Pack(Cooking.Mix(pieces), 0, false, state));

    /// <summary>Ein Gefäß <paramref name="vessel"/> mit Portionen dieses Gerichts.</summary>
    public static ItemStack OfMeal(ushort vessel, MealKind meal, int mix, int portions = Portions, CanState state = CanState.Raw) =>
        new(vessel, 1, 0, Pack(mix, System.Array.IndexOf(Meals, meal) + 1, portions < Portions, state));

    /// <summary>Dasselbe in einem anderen Gefäß oder mit anderem Verschluss.</summary>
    private static ItemStack In(ushort id, ItemStack s) => s with { Id = id, Count = 1 };

    /// <summary>Die Schüssel, die einer Portion daraus entspricht.</summary>
    public static ItemStack Bowl(ItemStack s) => MealIn(s) is { } meal ? new(Cooking.BowlMeal(meal), 1, 0, MixOf(s)) : ItemStack.Empty;

    private static bool IsGlass(ItemStack s) => PreserveIds.IsJar(s.Id);

    private static ushort EmptyOf(ItemStack s) => IsGlass(s) ? PreserveIds.Jar : PreserveIds.Can;

    // ---------------- Füllen ----------------

    private static bool IsOpen(ushort id) => id is PreserveIds.JarOpen or PreserveIds.CanOpen;

    /// <summary>Steht das Gefäß offen und ist noch Rohes darin (oder nichts)?</summary>
    private static bool TakesMore(ItemStack s) => s.Id is PreserveIds.Jar or PreserveIds.Can || IsOpen(s.Id) && StateOf(s) == CanState.Raw;

    /// <summary>Geht dieses Stück noch hinein?</summary>
    public static bool Takes(ItemStack vessel, ushort piece) =>
        TakesMore(vessel) && Cooking.CanSortOf(piece) != CanSort.None && (!PreserveIds.IsFilled(vessel.Id) || MealIn(vessel) is null && !IsFull(vessel));

    /// <summary>Ein Stück mehr darin. Roh hält es nicht länger als draußen: Die Frist ist die kürzeste von allen.</summary>
    public static ItemStack Add(ItemStack vessel, ItemStack piece)
    {
        var filled = OfPieces(IsGlass(vessel) ? PreserveIds.JarOpen : PreserveIds.CanOpen, [.. PiecesIn(vessel), piece.Id]);
        return filled with { Data = Sooner(PreserveIds.IsFilled(vessel.Id) ? vessel.Data : 0, piece.Data) };
    }

    private static int Sooner(int a, int b) => a == 0 ? b : b == 0 ? a : System.Math.Min(a, b);

    /// <summary>Lässt sich mit diesem leeren oder halb vollen Gefäß eine Portion aus dem Topf schöpfen?</summary>
    public static bool CanDraw(ItemStack pot, ItemStack vessel)
    {
        if (!Cooking.HoldsServings(pot.Id) || Cooking.Servings(pot) == 0 || !TakesMore(vessel)) return false;
        var meal = Cooking.MealOf(pot.Id);
        if (System.Array.IndexOf(Meals, meal) < 0) return false; // Tee und Rührei nicht
        return !PreserveIds.IsFilled(vessel.Id) || MealIn(vessel) == meal && MixOf(vessel) == (pot.Extra & MixMask) && !IsFull(vessel);
    }

    /// <summary>Schöpft so viel, wie hineingeht: der Topf danach und das Gefäß.</summary>
    public static (ItemStack Pot, ItemStack Vessel) Draw(ItemStack pot, ItemStack vessel)
    {
        int have = PortionsIn(vessel), spoil = PreserveIds.IsFilled(vessel.Id) ? vessel.Data : 0, mix = pot.Extra;
        var meal = Cooking.MealOf(pot.Id);
        while (have < Portions && Cooking.Servings(pot) > 0)
        {
            (pot, var bowl) = Cooking.Serve(pot);
            spoil = Sooner(spoil, bowl.Data);
            have++;
        }
        return (pot, OfMeal(IsGlass(vessel) ? PreserveIds.JarOpen : PreserveIds.CanOpen, meal, mix, have) with { Data = spoil });
    }

    // ---------------- Haltbarkeit ----------------

    /// <summary>Jahre: Bügelglas mit Gummi, Korken mit Wachs, Konservendose.</summary>
    public const double GlassYears = 3, WaxYears = 1, CanYears = 8;

    /// <summary>Tage: Korken ohne Wachs; roh; zu kurz gekocht; undicht; geöffnet.</summary>
    public const double CorkDays = 12, RawDays = 2, ShortDays = 7, LeakyDays = 4, OpenDays = 5;

    /// <summary>So lang ist ein Jahr, wenn niemand etwas anderes sagt (neun Tage je Monat).</summary>
    public const int UsualYear = 108;

    /// <summary>Wie viele Spieltage dieses Gefäß hält, von jetzt an und bei voller Wärme.</summary>
    public static double ShelfLifeDays(ItemStack s, int daysPerYear = UsualYear) => !PreserveIds.IsFilled(s.Id) ? 0 : StateOf(s) switch
    {
        CanState.Good => s.Id switch
        {
            PreserveIds.JarClosed => GlassYears * daysPerYear,
            PreserveIds.JarWaxed => WaxYears * daysPerYear,
            PreserveIds.CanSealed => CanYears * daysPerYear,
            PreserveIds.JarCork => CorkDays,
            _ => LeakyDays,
        },
        CanState.Short => ShortDays,
        CanState.Leaky => LeakyDays,
        CanState.Opened => OpenDays,
        _ => RawDays,
    };

    public static bool IsSpoiled(ItemStack s) => PreserveIds.IsFilled(s.Id) && StateOf(s) == CanState.Spoiled;

    /// <summary>Die Frist ist um: Es bleibt im Gefäß, man sieht es ihm an.</summary>
    public static ItemStack Spoil(ItemStack s) => With(s, CanState.Spoiled) with { Data = 0 };

    /// <summary>Weichen die Fristen so weit ab, dass die Anzeige eine andere Zeit nennt (ein Tag)?</summary>
    public static bool OtherDate(ItemStack a, ItemStack b) => a.Data != b.Data && (a.Data == 0 || b.Data == 0 || System.Math.Abs((long)a.Data - b.Data) >= Farming.MinutesPerDay);

    // ---------------- Einkochen ----------------

    /// <summary>So viele Plätze hat ein Kessel; im Druckkessel stehen auf einem Platz so viele Dosen.</summary>
    public const int Places = 4, CansPerPlace = 4;

    /// <summary>So viel Wasser braucht ein Kessel (Liter).</summary>
    public const int KettleLiters = 8;

    /// <summary>Unter Druck wird es heißer als 100 °C, dann geht es so viel schneller.</summary>
    public const double PressureFactor = 0.4;

    /// <summary>Jeder so vielte Korken sitzt nicht dicht.</summary>
    public const int CorkLeaks = 12;

    /// <summary>Sekunden im kochenden Wasser: Obst und Marmelade kurz, Gemüse, Suppe und Brei länger, Fleisch am längsten.</summary>
    public static double BoilSeconds(ItemStack s)
    {
        if (MealIn(s) is { } meal) return meal switch { MealKind.Jam or MealKind.Compote => 60, MealKind.MeatStew => 120, _ => 90 };
        var sorts = PiecesIn(s).Select(Cooking.CanSortOf).ToList();
        return sorts.Contains(CanSort.Meat) ? 120 : sorts.Contains(CanSort.Vegetable) ? 90 : 60;
    }

    /// <summary>Die Zeit in diesem Kessel.</summary>
    public static double BoilSeconds(ItemStack s, bool pressure) => BoilSeconds(s) * (pressure ? PressureFactor : 1);

    /// <summary>Braucht das Gefäß noch Hitze? Fertiges, Verdorbenes und Geöffnetes nicht.</summary>
    public static bool WantsHeat(ItemStack s) => PreserveIds.IsShut(s.Id) && StateOf(s) is CanState.Raw or CanState.Short or CanState.Leaky;

    /// <summary>Warum es nicht in diesen Kessel gehört; null, wenn es passt.</summary>
    public static string? Refused(ItemStack s, bool pressure)
    {
        if (s.IsEmpty || !PreserveIds.IsJar(s.Id) && !PreserveIds.IsCan(s.Id)) return pressure ? "In den Druckkessel kommen gefüllte Dosen und Bügelgläser." : "In den Einkochkessel kommen gefüllte, verschlossene Gläser.";
        if (!PreserveIds.IsFilled(s.Id)) return "Erst füllen und verschließen.";
        if (!pressure && PreserveIds.IsCan(s.Id)) return "Dosen brauchen den Druckkessel.";
        if (pressure && s.Id is PreserveIds.JarCork or PreserveIds.JarWaxed) return "Unter Druck fliegt der Korken heraus.";
        if (!PreserveIds.IsShut(s.Id)) return "Erst verschließen.";
        return StateOf(s) switch
        {
            CanState.Good => "Das ist schon eingekocht.",
            CanState.Spoiled => "Das ist verdorben.",
            _ => null,
        };
    }

    /// <summary>
    /// Fertig gekocht: dicht oder undicht. Ohne Gummiring oder mit nur aufgelegtem Deckel zieht es immer Luft, beim Korken entscheidet <paramref name="chance"/> (0 bis 1).
    /// </summary>
    public static ItemStack Cooked(ItemStack s, double chance = 1) =>
        With(s, s.Id is PreserveIds.JarLoose or PreserveIds.CanLidded || s.Id == PreserveIds.JarCork && chance < 1.0 / CorkLeaks ? CanState.Leaky : CanState.Good) with { Data = 0 };

    /// <summary>Zu früh aus dem heißen Wasser genommen.</summary>
    public static ItemStack TooShort(ItemStack s) => With(s, CanState.Short) with { Data = 0 };

    // ---------------- Handgriffe ----------------

    /// <summary>Schläge, bis der Falz rundum sitzt; Züge mit Dosenöffner und mit dem Messer.</summary>
    public const int HammerBlows = 6, OpenerTurns = 3, KnifeCuts = 8;

    public static int Strokes(CanWork work) => work switch { CanWork.HammerLid => HammerBlows, CanWork.OpenCan => OpenerTurns, CanWork.CutCan => KnifeCuts, _ => 1 };

    /// <summary>
    /// Was der Griff mit <paramref name="held"/> an diesem Stück tut. <see cref="CanWork.None"/>: nichts davon, dann nimmt man es auf oder stellt etwas daneben wie sonst.
    /// <paramref name="sneak"/>: Umschalt ist gedrückt.
    /// </summary>
    public static CanWork WorkOf(ItemStack held, ItemStack at, bool sneak)
    {
        if (at.IsEmpty || !PreserveIds.IsJar(at.Id) && !PreserveIds.IsCan(at.Id)) return CanWork.None;
        bool spoiled = IsSpoiled(at);
        if (held.IsEmpty)
            return !sneak || at.Id == PreserveIds.CanSealed ? CanWork.None : spoiled ? CanWork.PourOut : IsOpen(at.Id) && StateOf(at) == CanState.Raw && PiecesIn(at).Count > 0 ? CanWork.TakeBack : CanWork.None;
        if (sneak) return CanWork.None;
        if (at.Id == PreserveIds.CanSealed)
            return held.Id == PreserveIds.Opener ? CanWork.OpenCan : ItemRegistry.Tool(held)?.Kind == ToolKind.Knife ? CanWork.CutCan : held.Id == PreserveIds.Label && !IsLabeled(at) ? CanWork.PutLabel : CanWork.None;
        if (held.Id == PreserveIds.Label) return PreserveIds.IsShut(at.Id) && !IsLabeled(at) ? CanWork.PutLabel : CanWork.None;
        if (spoiled) return CanWork.None;
        if (Takes(at, held.Id)) return CanWork.AddPiece;
        if (CanDraw(held, at)) return CanWork.AddServing;
        if (held.Id == ItemIds.Bowl && IsOpen(at.Id) && PortionsIn(at) > 0) return CanWork.DrawServing;
        return at.Id switch
        {
            PreserveIds.JarOpen => held.Id switch { PreserveIds.Ring => CanWork.PutRing, PreserveIds.Lid => CanWork.PutLid, PreserveIds.Cork => CanWork.PutCork, _ => CanWork.None },
            PreserveIds.JarRing => held.Id == PreserveIds.Lid ? CanWork.PutLid : CanWork.None,
            PreserveIds.JarCork => held.Id == ItemIds.Beeswax ? CanWork.PutWax : CanWork.None,
            PreserveIds.CanOpen => held.Id == PreserveIds.CanLid ? CanWork.PutCanLid : CanWork.None,
            PreserveIds.CanLidded => held.Id is OreIds.SilverSolder or OreIds.LeadSolder ? CanWork.SolderLid : ItemRegistry.Tool(held)?.Kind == ToolKind.Hammer ? CanWork.HammerLid : CanWork.None,
            _ => CanWork.None,
        };
    }

    /// <summary>Was die Benutzen-Taste hier tut, für die Tastenhinweise; null, wenn es nichts Besonderes ist.</summary>
    public static string? WorkText(CanWork work) => work switch
    {
        CanWork.AddPiece or CanWork.AddServing => "einfüllen",
        CanWork.PutRing => "Gummiring auflegen",
        CanWork.PutLid or CanWork.PutCork => "verschließen",
        CanWork.PutWax => "mit Wachs abdichten",
        CanWork.PutCanLid => "Deckel auflegen",
        CanWork.SolderLid => "verlöten",
        CanWork.HammerLid => "Deckel falzen",
        CanWork.PutLabel => "Etikett aufkleben",
        CanWork.OpenCan => "Dose öffnen",
        CanWork.CutCan => "Dose aufschneiden",
        CanWork.DrawServing => "schöpfen",
        CanWork.TakeBack => "herausnehmen",
        CanWork.PourOut => "auskippen",
        _ => null,
    };

    /// <summary>Warum dieser Handgriff gerade nicht geht; null, wenn er geht.</summary>
    public static string? Trouble(CanWork work, ItemStack at) => work switch
    {
        CanWork.PutRing or CanWork.PutLid or CanWork.PutCork or CanWork.PutCanLid when !IsFull(at) => at.Id == PreserveIds.CanOpen ? "Die Dose ist noch nicht voll." : "Das Glas ist noch nicht voll.",
        CanWork.PutCanLid when StateOf(at) == CanState.Opened => "Eine geöffnete Dose lässt sich nicht wieder verschließen.",
        CanWork.PutWax when StateOf(at) != CanState.Good => StateOf(at) == CanState.Leaky ? "Der Korken sitzt nicht dicht. Noch einmal einkochen." : "Erst einkochen: Im heißen Wasser schmilzt das Wachs.",
        _ => null,
    };

    /// <summary>Das Gefäß nach einem Handgriff, der nur den Verschluss oder das Etikett ändert; was geöffnet war, fängt wieder roh an.</summary>
    public static ItemStack Done(CanWork work, ItemStack at)
    {
        var fresh = StateOf(at) == CanState.Opened ? With(at, CanState.Raw) : at;
        return work switch
        {
            CanWork.PutRing => In(PreserveIds.JarRing, at),
            CanWork.PutLid => In(at.Id == PreserveIds.JarRing ? PreserveIds.JarClosed : PreserveIds.JarLoose, fresh),
            CanWork.PutCork => In(PreserveIds.JarCork, fresh),
            CanWork.PutWax => In(PreserveIds.JarWaxed, at) with { Data = 0 },
            CanWork.PutCanLid => In(PreserveIds.CanLidded, at),
            CanWork.SolderLid or CanWork.HammerLid => Resealed(at),
            CanWork.PutLabel => Labeled(at.WithCount(1)),
            CanWork.OpenCan or CanWork.CutCan => Opened(at),
            _ => at,
        };
    }

    /// <summary>Was undicht gekocht war, muss nach dem Verschließen noch einmal ins Wasser; verdorben ist es davon nicht.</summary>
    private static ItemStack Resealed(ItemStack at) => StateOf(at) == CanState.Good ? In(PreserveIds.CanSealed, at) : With(In(PreserveIds.CanSealed, at), CanState.Raw);

    // ---------------- Öffnen und Essen ----------------

    /// <summary>Offen: Ab jetzt verdirbt es wie anderes Essen. Rohes bleibt roh, Verdorbenes verdorben.</summary>
    public static ItemStack Opened(ItemStack s)
    {
        var open = In(IsGlass(s) ? PreserveIds.JarOpen : PreserveIds.CanOpen, s) with { Extra = (int)((uint)s.Extra & ~LabelBit) };
        return StateOf(s) is CanState.Raw or CanState.Spoiled ? open : With(open, CanState.Opened) with { Data = 0 };
    }

    /// <summary>Was vom Verschluss übrig bleibt, wenn man das Glas öffnet: Bügeldeckel, Gummiring, Korken. Das Wachs bröckelt ab, das Dosenblech ist hin.</summary>
    public static IEnumerable<ushort> Closure(ushort id) => id switch
    {
        PreserveIds.JarRing => [PreserveIds.Ring],
        PreserveIds.JarClosed => [PreserveIds.Lid, PreserveIds.Ring],
        PreserveIds.JarLoose => [PreserveIds.Lid],
        PreserveIds.JarCork or PreserveIds.JarWaxed => [PreserveIds.Cork],
        PreserveIds.CanLidded => [PreserveIds.CanLid],
        _ => [],
    };

    /// <summary>Lässt sich das Stück in der Hand mit der Benutzen-Taste öffnen? Dosen nicht, die brauchen ein Werkzeug.</summary>
    public static bool OpensByHand(ushort id) => id is PreserveIds.JarRing or PreserveIds.JarClosed or PreserveIds.JarLoose or PreserveIds.JarCork or PreserveIds.JarWaxed or PreserveIds.CanLidded;

    /// <summary>Kann man daraus essen? Rohes Fleisch nicht.</summary>
    public static bool CanEat(ItemStack s) => IsOpen(s.Id) && !(StateOf(s) == CanState.Raw && NextPiece(s) is var next and not 0 && Cooking.CanSortOf(next) == CanSort.Meat);

    /// <summary>Hat das Halten der Benutzen-Taste hier einen Sinn: öffnen oder essen?</summary>
    public static bool HandUse(ItemStack s) => PreserveIds.IsFilled(s.Id) && (OpensByHand(s.Id) || CanEat(s) || s.Id == PreserveIds.CanSealed);

    private static ushort NextPiece(ItemStack s) => PiecesIn(s) is { Count: > 0 } all ? all[^1] : (ushort)0;

    /// <summary>Was der nächste Bissen ist, als gewöhnliches Essen: ein Stück oder eine Schüssel des Gerichts.</summary>
    public static ItemStack NextBite(ItemStack s) => MealIn(s) is not null ? Bowl(s) : NextPiece(s) is var id and not 0 ? new(id, 1) : ItemStack.Empty;

    /// <summary>Was ein Bissen bringt: ein Stück, oder eine ganze Portion.</summary>
    public static Cooking.Nourishment BiteOf(ItemStack s)
    {
        if (MealIn(s) is not null) return Cooking.NourishmentOf(Bowl(s));
        var groups = new float[ItemRegistry.FoodGroupCount];
        if (NextPiece(s) is not (> 0 and var id) || Cooking.Value(id) is not { } food) return new(0, groups);
        groups[(int)food.Group] = food.Satiety;
        return new(food.Satiety, groups);
    }

    /// <summary>Nach einem Bissen oder einer geschöpften Portion: weniger darin, zuletzt das leere Gefäß.</summary>
    public static ItemStack Less(ItemStack s)
    {
        if (PortionsIn(s) is > 0 and var portions) return portions > 1 ? s with { Extra = (int)((uint)s.Extra | HalfBit) } : Emptied(s);
        var pieces = PiecesIn(s);
        return pieces.Count > 1 ? s with { Extra = s.Extra & ~MixMask | Cooking.Mix(pieces.Take(pieces.Count - 1)) } : Emptied(s);
    }

    /// <summary>Das leere Gefäß: Das Glas ist wie neu, die aufgeschnittene Dose nicht.</summary>
    public static ItemStack Emptied(ItemStack s) => new(!IsGlass(s) && StateOf(s) != CanState.Raw ? PreserveIds.CanUsed : EmptyOf(s), 1);

    /// <summary>So viel Gesundheit kostet ein Bissen Verdorbenes.</summary>
    public const float SpoiledHarm = 4;

    // ---------------- Namen ----------------

    /// <summary>„Kompott aus Beeren und Kirschen“, „Eingemachtes Gemüse aus Möhre“, „Suppe mit Kohl“; roh nur die Zutaten.</summary>
    public static string ContentName(ItemStack s)
    {
        if (MealIn(s) is not null) return Cooking.DishName(Bowl(s));
        var pieces = PiecesIn(s);
        if (pieces.Count == 0) return "nichts";
        string what = Listed([.. pieces.Select(Cooking.NameInDish).Distinct()]);
        if (StateOf(s) == CanState.Raw) return what;
        var sorts = pieces.Select(Cooking.CanSortOf).Distinct().ToArray();
        return sorts is [CanSort.Fruit] ? $"Kompott aus {what}" : sorts is [CanSort.Vegetable] ? $"Eingemachtes Gemüse: {what}" : sorts is [CanSort.Meat] ? $"Eingemachtes Fleisch: {what}" : $"Eingemachtes: {what}";
    }

    private static string Listed(string[] names) => names.Length < 2 ? string.Concat(names) : $"{string.Join(", ", names[..^1])} und {names[^1]}";

    /// <summary>„3 von 4 Stück“, „1 von 2 Portionen“; leer, wenn es voll ist.</summary>
    private static string FillText(ItemStack s) => IsFull(s) ? "" : PortionsIn(s) is > 0 and var n ? $"{n} von {Portions} Portionen" : $"{PiecesIn(s).Count} von {Pieces} Stück";

    /// <summary>Woran man es dem Gefäß ansieht.</summary>
    public static string StateText(ItemStack s)
    {
        bool glass = IsGlass(s);
        return StateOf(s) switch
        {
            CanState.Raw => PreserveIds.IsShut(s.Id) ? "noch nicht eingekocht" : "roh",
            CanState.Good => s.Id == PreserveIds.JarCork ? "eingekocht, Korken ohne Wachs" : "eingekocht, dicht",
            CanState.Short => glass ? "zu kurz gekocht, der Saft ist trüb" : "zu kurz gekocht, der Deckel gibt nach",
            CanState.Leaky => glass ? "undicht, Blasen unter dem Deckel" : "undicht, Saft am Falz",
            CanState.Spoiled => glass ? "verdorben, Schimmel im Glas" : PreserveIds.IsShut(s.Id) ? "verdorben, die Dose ist aufgebläht" : "verdorben, es schäumt",
            _ => "geöffnet",
        };
    }

    /// <summary>Wie lange noch, etwa „noch 300 Tage“; leer, wenn es nicht verdirbt oder schon verdorben ist.</summary>
    public static string TimeText(ItemStack s, double? nowMinutes)
    {
        if (nowMinutes is not { } now || s.Data == 0 || IsSpoiled(s)) return "";
        double days = (s.Data - now) / Farming.MinutesPerDay;
        return days >= 1.5 ? $"noch {days:0} Tage" : days > 0.5 ? "noch 1 Tag" : "bald verdorben";
    }

    /// <summary>Alles in einer Zeile: Inhalt, Füllung, Zustand, Zeit.</summary>
    public static string Line(ItemStack s, double? nowMinutes) =>
        string.Join(", ", ((string[])[ContentName(s), FillText(s), StateText(s), TimeText(s, nowMinutes)]).Where(t => t.Length > 0));

    /// <summary>Was am Boden steht, wenn Eingemachtes dabei ist: je Glas eine Zeile; null, wenn nichts davon da steht.</summary>
    public static (string Name, ushort Item, string State)? OnGround(IReadOnlyList<ItemStack>? shown, double? nowMinutes)
    {
        var all = shown?.Take(ContainerRules.GroundSlots).Where(s => !s.IsEmpty).ToArray() ?? [];
        static bool Canned(ItemStack s) => PreserveIds.IsFilled(s.Id) && s.Extra != 0;
        var canned = all.Where(Canned).ToArray();
        if (canned.Length == 0) return null;
        static string Many(ItemStack s) => s.Count > 1 ? $"{s.Count} × " : "";
        string name = all.Length == 1 ? Many(all[0]) + ItemRegistry.Get(all[0].Id).Name : canned.Length == all.Length ? "Eingemachtes" : BlockRegistry.Get(BlockIds.GroundStorage).Name;
        return (name, canned[0].Id, string.Join("\n", all.Select(s => (all.Length == 1 ? "" : Many(s)) + (Canned(s) ? Line(s, nowMinutes) : ItemRegistry.Get(s.Id).Name))));
    }

    /// <summary>Name mit Inhalt für Gepäck und Infofeld; null, wenn es kein gefülltes Gefäß ist.</summary>
    public static string? Describe(ItemStack s, double? nowMinutes)
    {
        if (!PreserveIds.IsFilled(s.Id)) return null;
        string bite = BiteOf(s) is { Satiety: > 0 } food && !IsSpoiled(s) ? $", je {(PortionsIn(s) > 0 ? "Portion" : "Stück")} +{food.Satiety:0} Sättigung" : "";
        return $"{ItemRegistry.Get(s.Id).Name} ({Line(s, nowMinutes)}{bite})";
    }
}
