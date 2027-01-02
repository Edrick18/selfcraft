using Selfcraft.Core.Items;

namespace Selfcraft.Core.Content;

/// <summary>Filterkanne, Espressokocher und Maschine: fertige Becher, Sorte, Wasser, Pulver im Sieb, Satz und ob es gerade läuft.</summary>
public readonly record struct BrewLook(int Cups, int Sort, int Water, int Powder, int PowderSort, int Grounds, bool Runs)
{
    public int Pack() => Cups | Sort << 3 | Water << 5 | Powder << 8 | PowderSort << 11 | Grounds << 13 | (Runs ? 1 << 16 : 0);
    public static BrewLook Of(int x) => new(x & 7, x >> 3 & 3, x >> 5 & 7, x >> 8 & 7, x >> 11 & 3, x >> 13 & 7, (x >> 16 & 1) != 0);
}

/// <summary>Kupferkessel: fertiger oder kochender Inhalt mit Menge, dazu die Zutaten, die noch nicht verrührt sind.</summary>
public readonly record struct CauldronLook(CauldronStuff Stuff, int Amount, int Mass, int Sugar, int Milk, int Flavor, bool Hot, int Part, bool Stirs = false)
{
    public int Pack() => (int)Stuff | Amount << 4 | Mass << 9 | Sugar << 13 | Milk << 17 | Flavor << 21 | (Hot ? 1 << 23 : 0) | Part << 24 | (Stirs ? 1 << 27 : 0);
    public static CauldronLook Of(int x) => new((CauldronStuff)(x & 15), x >> 4 & 31, x >> 9 & 15, x >> 13 & 15, x >> 17 & 15, x >> 21 & 3, (x >> 23 & 1) != 0, x >> 24 & 7, (x >> 27 & 1) != 0);
}

/// <summary>Gefüllte Form: Sorte (<see cref="MoldSorts"/>), Füllung der Pralinen, wie fest es schon ist (0 bis 7), Melasse im Untersatz.</summary>
public readonly record struct MoldLook(int Sort, int Filling, int Firm, int Molasses)
{
    public const int Done = 7;
    public int Pack() => Sort | Filling << 3 | Firm << 5 | Molasses << 8;
    public static MoldLook Of(int x) => new(x & 7, x >> 3 & 3, x >> 5 & 7, x >> 8 & 7);
}

/// <summary>Pfanne und Trommel: Stück, Kakao statt Kaffee, Röstgrad, Brennstoff unter der Trommel.</summary>
public readonly record struct RoastLook(int Count, bool Cocoa, int Stage, bool Fuel, bool Turns = false)
{
    public int Pack() => Count | (Cocoa ? 1 << 6 : 0) | Stage << 7 | (Fuel ? 1 << 10 : 0) | (Turns ? 1 << 11 : 0);
    public static RoastLook Of(int x) => new(x & 63, (x >> 6 & 1) != 0, x >> 7 & 7, (x >> 10 & 1) != 0, (x >> 11 & 1) != 0);
}

/// <summary>Gärkiste: Früchte, wie weit (0 bis 4) und ob Wenden gerade etwas bringt.</summary>
public readonly record struct FermentLook(int Pods, int Stage, bool Turn)
{
    public const int Done = 4;
    public int Pack() => Pods | Stage << 5 | (Turn ? 1 << 8 : 0);
    public static FermentLook Of(int x) => new(x & 31, x >> 5 & 7, (x >> 8 & 1) != 0);
}

/// <summary>Offener Essigtopf: Liter, wie weit (0 bis 4), schon Essig, rot oder hell, mit Essigmutter.</summary>
public readonly record struct VinegarLook(int Liters, int Stage, bool Vinegar, bool Red, bool Mother)
{
    public int Pack() => Liters | Stage << 4 | (Vinegar ? 1 << 7 : 0) | (Red ? 1 << 8 : 0) | (Mother ? 1 << 9 : 0);
    public static VinegarLook Of(int x) => new(x & 15, x >> 4 & 7, (x >> 7 & 1) != 0, (x >> 8 & 1) != 0, (x >> 9 & 1) != 0);
}

/// <summary>Wasserkessel: Liter und 0 kalt, 1 warm, 2 kocht.</summary>
public readonly record struct KettleLook(int Liters, int Heat)
{
    public int Pack() => Liters | Heat << 3;
    public static KettleLook Of(int x) => new(x & 7, x >> 3 & 3);
}

/// <summary>
/// Was in einem Gerät des Pakets zu sehen ist, als eine Zahl: Der Server schickt sie als <see cref="ItemStack.Extra"/> eines gezeigten Stücks, die Modelle und die Zeile
/// unter dem Fadenkreuz lesen sie. Ein Gerät, das samt Inhalt in die Hand kommt, trägt dieselbe Zahl, nur der Wasserkessel eine eigene (<see cref="PantryRules.PackKettle"/>).
/// </summary>
public static class PantryLook
{
    /// <summary>Was in einer Form steckt: zartbittere und Vollmilchschokolade, Karamell-, Kräuter- und Fruchtbonbons.</summary>
    public static readonly string[] MoldSorts = ["Zartbitterschokolade", "Vollmilchschokolade", "Karamellbonbons", "Kräuterbonbons", "Fruchtbonbons"];
    public static readonly string[] Fillings = ["", "Nuss", "Frucht", "Karamell"];

    /// <summary>Der Gegenstand aus einer festen Form.</summary>
    public static ItemStack Unmolded(PantryGear gear, MoldLook look) => gear switch
    {
        PantryGear.LoafMoldFull => new(PantryIds.SugarLoaf, 1),
        PantryGear.BarMoldFull => new(look.Sort == 1 ? PantryIds.BarMilk : PantryIds.BarDark, PantryRules.BarsPerPortion),
        _ => look.Sort >= 2 ? new((ushort)(PantryIds.Caramels + look.Sort - 2), PantryRules.CandiesPerPortion)
            : new(look.Filling == 0 ? PantryIds.PralinePlain : (ushort)(PantryIds.PralineNut + look.Filling - 1), PantryRules.PralinesPerPortion),
    };

    private static string Of(int n, string one, string many) => n == 1 ? $"1 {one}" : $"{n} {many}";

    /// <summary>Die Zeile unter dem Namen; null: nichts zu sagen.</summary>
    public static string? Describe(ushort block, int x)
    {
        if (PantryIds.IsCupSet(block))
        {
            int full = CupsIn(x).Count(c => c > 0);
            return full == 0 ? "Die Tassen sind leer." : $"{Of(full, "Tasse", "Tassen")} voll: {string.Join(", ", CupsIn(x).Where(c => c > 0).Select(c => PantryRules.Cups[c - 1].Name).Distinct())}";
        }
        if (!PantryIds.IsGear(block)) return null;
        var gear = PantryIds.GearOf(block);
        switch (gear)
        {
            case PantryGear.Kettle:
                var k = KettleLook.Of(x);
                return k.Liters == 0 ? "Leer" : $"{k.Liters} l Wasser, {k.Heat switch { 0 => "kalt", 1 => "warm", _ => "kocht" }}";
            case PantryGear.RoastPan or PantryGear.Drum or PantryGear.DrumLit:
                var r = RoastLook.Of(x);
                string coal = gear == PantryGear.RoastPan ? "" : gear == PantryGear.DrumLit ? " Die Kurbel halten und drehen." : r.Fuel ? " Der Brennstoff ist noch nicht an." : " Ohne Brennstoff.";
                return r.Count == 0 ? "Leer." + coal : $"{Of(r.Count, r.Cocoa ? "Kakaobohne" : "Kaffeebohne", r.Cocoa ? "Kakaobohnen" : "Kaffeebohnen")}, {PantryRules.RoastNames[r.Stage]}.{coal}";
            case PantryGear.Jug or PantryGear.Moka or PantryGear.Brewer or PantryGear.BrewerOn:
                var b = BrewLook.Of(x);
                var parts = new List<string>();
                if (b.Cups > 0) parts.Add($"{Of(b.Cups, "Becher", "Becher")} {ItemRegistry.Get(PantryRules.CupFrom(gear, b.Sort)).Name}");
                if (b.Runs) parts.Add(gear == PantryGear.Jug ? "tropft durch" : "brüht");
                else if (b.Water > 0) parts.Add(b.Powder == 0 ? $"{b.Water} l Wasser, das Pulver fehlt" : $"{b.Water} l Wasser");
                if (b.Powder > 0 && !b.Runs) parts.Add($"{b.Powder} Kaffeepulver im Sieb" + (b.Water == 0 ? gear == PantryGear.Jug ? ", kochendes Wasser fehlt" : ", Wasser fehlt" : ""));
                if (b.Grounds > 0) parts.Add("alter Kaffeesatz im Sieb");
                return parts.Count == 0 ? "Leer" : string.Join("; ", parts);
            case PantryGear.FermentBox:
                var f = FermentLook.Of(x);
                return f.Pods == 0 ? "Leer" : f.Stage >= FermentLook.Done ? $"{f.Pods * PantryRules.BeansPerPod} Bohnen, fertig vergoren"
                    : $"{Of(f.Pods, "Frucht", "Früchte")}, {f.Stage switch { 0 => "frisch aufgebrochen", 1 => "das Fruchtfleisch zerfließt", 2 => "warm, die Bohnen werden braun", _ => "fast fertig" }}{(f.Turn ? "; Zeit zum Wenden" : "")}";
            case PantryGear.Cauldron: return Describe(CauldronLook.Of(x));
            case PantryGear.BarMoldFull or PantryGear.PralineMoldFull:
                var m = MoldLook.Of(x);
                string what = MoldSorts[m.Sort] + (m.Filling > 0 ? $", gefüllt mit {Fillings[m.Filling]}" : "");
                return m.Firm >= MoldLook.Done ? $"{what}: fest, lässt sich ausklopfen" : m.Firm == 0 ? $"{what}: noch flüssig" : $"{what}: zieht an";
            case PantryGear.LoafMold or PantryGear.LoafMoldFull:
                var l = MoldLook.Of(x);
                string tray = l.Molasses > 0 ? $"{l.Molasses} l Melasse im Untersatz" : "";
                string loaf = gear == PantryGear.LoafMold ? "" : l.Firm >= MoldLook.Done ? "Der Zuckerhut ist trocken" : "Der Zuckerhut tropft noch ab";
                return loaf.Length > 0 && tray.Length > 0 ? $"{loaf}; {tray}" : loaf + tray is { Length: > 0 } t ? t : "Leer";
            case PantryGear.VinegarCrock:
                var v = VinegarLook.Of(x);
                return v.Liters == 0 ? v.Mother ? "Leer bis auf die Essigmutter" : "Leer" : v.Vinegar ? $"{v.Liters} l Essig" : $"{v.Liters} l, {v.Stage switch { 0 => "riecht noch nach Wein", 1 or 2 => "wird säuerlich", _ => "riecht schon nach Essig" }}";
            default: return null;
        }
    }

    private static string Describe(CauldronLook c)
    {
        string heat = c.Hot ? "" : ", kein Feuer darunter";
        switch (c.Stuff)
        {
            case CauldronStuff.Sap: return $"{c.Amount} l Zuckersaft{(c.Hot ? ", kocht ein" : heat)}";
            case CauldronStuff.Syrup: return $"{c.Amount} l Zuckersirup{(c.Hot ? ", kocht weiter zu Zuckermasse" : "")}";
            case CauldronStuff.Massecuite: return $"Zuckermasse für {Of(c.Amount, "Zuckerhut", "Zuckerhüte")}{(c.Hot ? ", brennt bald an" : "")}";
            case CauldronStuff.Charred: return "Verbrannter Zucker, auskratzen";
            case CauldronStuff.Dark or CauldronStuff.Milk: return $"Flüssige {MoldSorts[c.Stuff == CauldronStuff.Dark ? 0 : 1]} für {Of(c.Amount, "Form", "Formen")}";
            case CauldronStuff.Drink: return $"{Of(c.Amount, "Becher", "Becher")} Trinkschokolade";
            case >= CauldronStuff.Caramel: return $"Heiße Masse für {MoldSorts[c.Stuff - CauldronStuff.Caramel + 2]}, {Of(c.Amount, "Form", "Formen")}";
        }
        if (c.Mass == 0 && c.Sugar == 0 && c.Milk == 0 && c.Flavor == 0) return "Leer";
        var parts = new List<string>();
        if (c.Mass > 0) parts.Add($"{c.Mass} Kakaomasse");
        if (c.Sugar > 0) parts.Add($"{c.Sugar} Zucker");
        if (c.Milk > 0) parts.Add($"{c.Milk} l Milch");
        if (c.Flavor > 0) parts.Add(c.Flavor switch { 1 => "Butter", 2 => "Kräuter", _ => "Obst" });
        var (makes, _, problem) = PantryCook.Evaluate(c.Mass, c.Sugar, c.Milk, c.Flavor);
        return string.Join(", ", parts) + "; " + (makes == CauldronStuff.None ? problem : c.Hot ? makes >= CauldronStuff.Caramel ? "schmilzt" : "rühren: Rechtsklick halten" : "es fehlt ein Feuer darunter");
    }

    /// <summary>Die drei Tassen des Gedecks: 0 leer, sonst Nummer des Bechers + 1.</summary>
    public static int[] CupsIn(int x) => [x & 7, x >> 3 & 7, x >> 6 & 7];
}

/// <summary>Was aus den Zutaten im Kupferkessel wird.</summary>
public static class PantryCook
{
    /// <summary>Art, Portionen (Formen oder Becher) und was sonst noch fehlt.</summary>
    public static (CauldronStuff Makes, int Portions, string Problem) Evaluate(int mass, int sugar, int milk, int flavor)
    {
        if (mass == 0)
        {
            if (sugar == 0) return (CauldronStuff.None, 0, "Zucker oder Kakaomasse fehlt");
            if (flavor == 0) return (CauldronStuff.None, 0, "für Bonbons fehlt Butter, Obst oder ein Kraut");
            return sugar % PantryRules.SugarPerCandy != 0 ? (CauldronStuff.None, 0, $"je Form {PantryRules.SugarPerCandy} Zucker") : ((CauldronStuff)((int)CauldronStuff.Caramel + flavor - 1), sugar / PantryRules.SugarPerCandy, "");
        }
        if (flavor != 0) return (CauldronStuff.None, 0, "Nüsse, Obst und Karamell kommen erst in die Form");
        if (milk >= mass) return sugar * 2 < mass ? (CauldronStuff.None, 0, "es fehlt Zucker") : (CauldronStuff.Drink, mass, "");
        if (mass % PantryRules.MassPerPortion != 0) return (CauldronStuff.None, 0, $"je Form {PantryRules.MassPerPortion} Kakaomasse");
        int portions = mass / PantryRules.MassPerPortion;
        if (sugar < portions) return (CauldronStuff.None, 0, "es fehlt Zucker");
        return milk == 0 ? (CauldronStuff.Dark, portions, "") : milk < portions ? (CauldronStuff.None, 0, "für Vollmilch fehlt Milch") : (CauldronStuff.Milk, portions, "");
    }

    /// <summary>Was davon an Zucker und Milch verbraucht wird; der Rest bleibt für den nächsten Ansatz im Kessel.</summary>
    public static int SugarFor(CauldronStuff makes, int portions) => makes switch { CauldronStuff.Drink => (portions + 1) / 2, >= CauldronStuff.Caramel => portions * PantryRules.SugarPerCandy, _ => portions };
    public static int MilkFor(CauldronStuff makes, int portions) => makes is CauldronStuff.Drink or CauldronStuff.Milk ? portions : 0;
}
