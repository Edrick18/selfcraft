using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Rüstungs-Baukasten: Rüstung wird wie im geplanten Baukasten von Vintage Story Stück für Stück am Rüstungsständer
/// zusammengesteckt. Jede <see cref="ArmorSpot">Stelle</see> hat bis zu drei <see cref="ArmorLayer">Schichten</see>; welche
/// <see cref="ArmorForm">Bauart</see> außen sitzt, wählt der Spieler. Jedes Teil hat sein eigenes Material. Alle Zahlen sind selbst
/// gewählt (die Werte von Vintage Story sind nicht öffentlich).
/// </summary>
public enum ArmorSpot : byte
{
    Helm,
    Chest,
    Shoulders,
    UpperArms,
    Forearms,
    Thighs,
    Knees,
    Shins,
    Visor, // am Helm, nur ein Feld
    Crest, // Helmzier, nur ein Feld
}

/// <summary>Von innen nach außen: die Lage eines Teils.</summary>
public enum ArmorLayer : byte
{
    Padding,
    Chain,
    Outer,
}

/// <summary>Bauart eines Teils. Neue Bauarten (später moderne Westen) hinten anhängen.</summary>
public enum ArmorForm : byte
{
    Padding,
    Chain,
    Plate,
    Scale,
    Lamellar,
    Brigandine,
    Visor,
    Crest,
    Leather, // gehärtetes Leder: außen, nur auf Polster, nur aus Leder
}

/// <summary>Material eines Teils. Neue Werkstoffe hinten anhängen.</summary>
public enum ArmorStuff : byte
{
    Linen,
    Fur,
    Copper,
    Bronze,
    Iron,
    Steel,
    Bone,
    Leather,
}

/// <summary>Ein einzelnes Rüstungsteil als Gegenstand. <see cref="ItemStack.Data"/> ist seine Abnutzung.</summary>
public sealed record ArmorPartInfo(ArmorSpot Spot, ArmorForm Form, ArmorStuff Stuff, int Durability)
{
    public ArmorLayer Layer => ArmorParts.LayerOf(Form);
}

/// <summary>Ob ein Teil so auf den Ständer passt.</summary>
public enum ArmorFit : byte
{
    Ok,
    NotAPart,
    Occupied,     // dort liegt schon eines
    Covered,      // etwas darüber: erst das abnehmen
    NeedsPadding, // darunter fehlt das Polster
    NeedsChain,   // darunter fehlt die Kette
    NeedsHelm,    // Visier und Helmzier sitzen an einem Helm
}

/// <summary>Die Regeln des Baukastens: Kennungen, Werte, Aufbau, Abnutzung.</summary>
public static class ArmorParts
{
    public const int Spots = 10, Layers = 3;

    /// <summary>Stellen mit drei Schichten; dahinter Visier und Helmzier mit je einem Feld.</summary>
    public const int BodySpots = 8;

    /// <summary>Felder des Ständers für Teile, dahinter das Feld für ein ganzes Stück (zum Zerlegen).</summary>
    public const int PartSlots = BodySpots * Layers + 2, WholeSlot = PartSlots, StandSlots = PartSlots + 1;

    /// <summary>Die Bauarten aus Metall, die außen sitzen können (dazu kommt <see cref="ArmorForm.Leather"/>, das nur aus Leder besteht).</summary>
    public static readonly ArmorForm[] OuterForms = [ArmorForm.Plate, ArmorForm.Scale, ArmorForm.Lamellar, ArmorForm.Brigandine];

    /// <summary>Die vier Metalle, aus denen es Metallteile gibt, in der Reihenfolge ihrer Kennungen.</summary>
    public static readonly Metal[] Metals_ = [Metal.Copper, Metal.Bronze, Metal.Iron, Metal.Steel];

    // ---------------- Kennungen ----------------

    private static readonly (ushort Id, ArmorSpot Spot, ArmorForm Form, ArmorStuff Stuff)[] Kinds = BuildKinds();

    private static readonly Dictionary<ushort, int> ById = Kinds.Select((k, i) => (k.Id, i)).ToDictionary(x => x.Id, x => x.i);

    private static readonly Dictionary<(ArmorSpot, ArmorForm, ArmorStuff), ushort> ByKind =
        Kinds.ToDictionary(k => (k.Spot, k.Form, k.Stuff), k => k.Id);

    private static readonly ArmorPartInfo[] Infos = [.. Kinds.Select(k => new ArmorPartInfo(k.Spot, k.Form, k.Stuff, Durability(k.Form, k.Stuff)))];

    /// <summary>
    /// Die Reihenfolge ist gespeichert (Kennungen ab <see cref="ItemIds.ArmorPart0"/> und <see cref="ItemIds.ArmorPart1"/>, Kacheln):
    /// nur hinten anhängen. Erst je Stelle Polster, Kette und Platte, dann je Stelle Schuppen, Lamellen und Brigantine, dann Visier
    /// und Helmzier, zuletzt je Stelle das Leder (ab <see cref="ItemIds.ArmorPart2"/>).
    /// </summary>
    private static (ushort, ArmorSpot, ArmorForm, ArmorStuff)[] BuildKinds()
    {
        ArmorStuff[] metals = [ArmorStuff.Copper, ArmorStuff.Bronze, ArmorStuff.Iron, ArmorStuff.Steel];
        var kinds = new List<(ushort, ArmorSpot, ArmorForm, ArmorStuff)>();
        int id = ItemIds.ArmorPart0;
        void Add(ArmorSpot spot, ArmorForm form, ArmorStuff stuff) => kinds.Add(((ushort)id++, spot, form, stuff));
        for (int s = 0; s < BodySpots; s++)
        {
            var spot = (ArmorSpot)s;
            Add(spot, ArmorForm.Padding, ArmorStuff.Linen);
            Add(spot, ArmorForm.Padding, ArmorStuff.Fur);
            foreach (var m in metals) Add(spot, ArmorForm.Chain, m);
            foreach (var m in metals) Add(spot, ArmorForm.Plate, m);
        }
        id = ItemIds.ArmorPart1;
        for (int s = 0; s < BodySpots; s++)
            foreach (var form in new[] { ArmorForm.Scale, ArmorForm.Lamellar, ArmorForm.Brigandine })
                foreach (var m in metals) Add((ArmorSpot)s, form, m);
        foreach (var m in metals) Add(ArmorSpot.Visor, ArmorForm.Visor, m);
        foreach (var stuff in new[] { ArmorStuff.Linen, ArmorStuff.Fur, ArmorStuff.Bone }) Add(ArmorSpot.Crest, ArmorForm.Crest, stuff);
        id = ItemIds.ArmorPart2;
        for (int s = 0; s < BodySpots; s++) Add((ArmorSpot)s, ArmorForm.Leather, ArmorStuff.Leather);
        return [.. kinds];
    }

    /// <summary>Wie viele verschiedene Teile es gibt.</summary>
    public static int Count => Kinds.Length;

    /// <summary>Das Teil an Stelle <paramref name="index"/> der festen Reihenfolge (auch die Reihenfolge der Kacheln).</summary>
    public static ushort IdAt(int index) => Kinds[index].Id;

    /// <summary>Platz eines Teils in der festen Reihenfolge, oder −1.</summary>
    public static int IndexOf(ushort id) => ById.TryGetValue(id, out int i) ? i : -1;

    public static bool IsPart(ushort id) => ById.ContainsKey(id);

    public static ArmorPartInfo? Info(ushort id) => ById.TryGetValue(id, out int i) ? Infos[i] : null;

    public static bool Exists(ArmorSpot spot, ArmorForm form, ArmorStuff stuff) => ByKind.ContainsKey((spot, form, stuff));

    public static ushort Id(ArmorSpot spot, ArmorForm form, ArmorStuff stuff) =>
        ByKind.TryGetValue((spot, form, stuff), out ushort id) ? id
            : throw new ArgumentException($"{FormName(form)} aus {StuffName(stuff)} gibt es an der Stelle {SpotName(spot)} nicht");

    /// <summary>Die Zone eines zusammengebauten Stücks (Kopf, Körper, Beine), oder null.</summary>
    public static ArmorPiece? AssembledZone(ushort id) => id switch
    {
        ItemIds.HeadArmor => ArmorPiece.Helmet,
        ItemIds.BodyArmor => ArmorPiece.Chest,
        ItemIds.LegArmor => ArmorPiece.Legs,
        _ => null,
    };

    public static bool IsAssembled(ushort id) => AssembledZone(id) is not null;

    public static ushort AssembledId(ArmorPiece zone) => zone switch
    {
        ArmorPiece.Helmet => ItemIds.HeadArmor,
        ArmorPiece.Chest => ItemIds.BodyArmor,
        ArmorPiece.Legs => ItemIds.LegArmor,
        _ => throw new ArgumentOutOfRangeException(nameof(zone)),
    };

    public static ushort ChainRings(Metal m) => (ushort)(ItemIds.ChainRings0 + Array.IndexOf(Metals_, m));

    public static bool IsChainRings(ushort id) => id >= ItemIds.ChainRings0 && id < ItemIds.ChainRings0 + Metals_.Length;

    /// <summary>Metallplättchen: daraus werden Schuppen, Lamellen und Brigantinen.</summary>
    public static ushort Platelets(Metal m) => (ushort)(ItemIds.Platelets0 + Array.IndexOf(Metals_, m));

    public static bool IsPlatelets(ushort id) => id >= ItemIds.Platelets0 && id < ItemIds.Platelets0 + Metals_.Length;

    public static Metal? MetalOf(ArmorStuff stuff) => stuff switch
    {
        ArmorStuff.Copper => Metal.Copper,
        ArmorStuff.Bronze => Metal.Bronze,
        ArmorStuff.Iron => Metal.Iron,
        ArmorStuff.Steel => Metal.Steel,
        _ => null,
    };

    public static ArmorStuff StuffOf(Metal m) => m switch
    {
        Metal.Copper => ArmorStuff.Copper,
        Metal.Bronze => ArmorStuff.Bronze,
        Metal.Iron => ArmorStuff.Iron,
        _ => ArmorStuff.Steel,
    };

    // ---------------- Stellen und Bauarten ----------------

    public static ArmorPiece Zone(ArmorSpot spot) => spot switch
    {
        ArmorSpot.Helm or ArmorSpot.Visor or ArmorSpot.Crest => ArmorPiece.Helmet,
        ArmorSpot.Chest or ArmorSpot.Shoulders or ArmorSpot.UpperArms or ArmorSpot.Forearms => ArmorPiece.Chest,
        _ => ArmorPiece.Legs,
    };

    public static IEnumerable<ArmorSpot> SpotsOf(ArmorPiece zone) => Enumerable.Range(0, Spots).Select(i => (ArmorSpot)i).Where(s => Zone(s) == zone);

    /// <summary>Sitzt an einem Helm und hat nur ein Feld.</summary>
    public static bool OnHelm(ArmorSpot spot) => spot is ArmorSpot.Visor or ArmorSpot.Crest;

    public static ArmorLayer LayerOf(ArmorForm form) => form switch
    {
        ArmorForm.Padding => ArmorLayer.Padding,
        ArmorForm.Chain => ArmorLayer.Chain,
        _ => ArmorLayer.Outer,
    };

    /// <summary>Anteil der Stelle an ihrer Zone. Was nicht belegt ist, fehlt dem Schutz des ganzen Stücks; das Visier kommt obendrauf.</summary>
    public static float Coverage(ArmorSpot spot) => spot switch
    {
        ArmorSpot.Helm => 1f,
        ArmorSpot.Chest => 0.55f,
        ArmorSpot.Shoulders or ArmorSpot.UpperArms or ArmorSpot.Forearms => 0.15f,
        ArmorSpot.Thighs => 0.5f,
        ArmorSpot.Knees => 0.15f,
        ArmorSpot.Visor => 0.2f,
        ArmorSpot.Crest => 0f,
        _ => 0.35f,
    };

    /// <summary>Gelenke und Schultern: hier dürfen Platte und Schuppen ohne Kette direkt auf das Polster.</summary>
    public static bool PlateOnPadding(ArmorSpot spot) => spot is ArmorSpot.Shoulders or ArmorSpot.Knees;

    /// <summary>
    /// Hält diese Bauart hier nur über der Kette? In Vintage Story steckt die Kette bei Platte und Schuppen im Rezept, hier trägt man sie darunter
    /// (vorläufig, folgt aus „so teuer wie im Vorbild“).
    /// </summary>
    public static bool OverMail(ArmorForm form, ArmorSpot spot) => form is ArmorForm.Plate or ArmorForm.Scale && !PlateOnPadding(spot);

    public static string SpotName(ArmorSpot spot) => spot switch
    {
        ArmorSpot.Helm => "Kopf",
        ArmorSpot.Chest => "Brust",
        ArmorSpot.Shoulders => "Schultern",
        ArmorSpot.UpperArms => "Oberarme",
        ArmorSpot.Forearms => "Unterarme",
        ArmorSpot.Thighs => "Oberschenkel",
        ArmorSpot.Knees => "Knie",
        ArmorSpot.Visor => "Visier",
        ArmorSpot.Crest => "Zier",
        _ => "Unterschenkel",
    };

    public static string LayerName(ArmorLayer layer) => layer switch
    {
        ArmorLayer.Padding => "Polster",
        ArmorLayer.Chain => "Kette",
        _ => "Außen",
    };

    public static string FormName(ArmorForm form) => form switch
    {
        ArmorForm.Padding => "Polster",
        ArmorForm.Chain => "Kette",
        ArmorForm.Plate => "Platte",
        ArmorForm.Scale => "Schuppen",
        ArmorForm.Lamellar => "Lamellen",
        ArmorForm.Brigandine => "Brigantine",
        ArmorForm.Visor => "Visier",
        ArmorForm.Leather => "Leder",
        _ => "Helmzier",
    };

    public static string StuffName(ArmorStuff stuff) => stuff switch
    {
        ArmorStuff.Linen => "Leinen",
        ArmorStuff.Fur => "Fell",
        ArmorStuff.Bone => "Knochen",
        ArmorStuff.Leather => "Leder",
        _ => Metals.Name(MetalOf(stuff)!.Value),
    };

    public static string PartName(ArmorSpot spot, ArmorForm form)
    {
        if (form == ArmorForm.Visor) return "Visier";
        if (form == ArmorForm.Crest) return "Helmzier";
        var names = spot switch
        {
            ArmorSpot.Helm => new[] { "Polsterhaube", "Kettenhaube", "Helm", "Schuppenhelm", "Lamellenhelm", "Brigantinenkappe", "Lederhaube" },
            ArmorSpot.Chest => ["Wams", "Kettenhemd", "Brustplatte", "Schuppenpanzer", "Lamellenpanzer", "Brigantine", "Lederharnisch"],
            ArmorSpot.Shoulders => ["Schulterpolster", "Kettenschultern", "Schulterplatten", "Schuppenschultern", "Lamellenschultern", "Brigantinenschultern", "Lederschultern"],
            ArmorSpot.UpperArms => ["Oberarmpolster", "Kettenärmel", "Oberarmschienen", "Schuppenärmel", "Lamellenärmel", "Brigantinenärmel", "Lederärmel"],
            ArmorSpot.Forearms => ["Unterarmpolster", "Kettenstulpen", "Unterarmschienen", "Schuppenstulpen", "Lamellenstulpen", "Brigantinenstulpen", "Lederstulpen"],
            ArmorSpot.Thighs => ["Schenkelpolster", "Kettenbeinlinge", "Schenkelplatten", "Schuppenschurz", "Lamellenschurz", "Brigantinenschurz", "Lederschurz"],
            ArmorSpot.Knees => ["Kniepolster", "Kettenkniestück", "Kniekacheln", "Schuppenkniestück", "Lamellenkniestück", "Brigantinenkniestück", "Lederkniestück"],
            _ => ["Wadenpolster", "Kettenwaden", "Beinschienen", "Schuppenwaden", "Lamellenwaden", "Brigantinenwaden", "Lederwaden"],
        };
        return names[form == ArmorForm.Leather ? 6 : (int)form];
    }

    public static string ZoneName(ArmorPiece zone) => zone switch
    {
        ArmorPiece.Helmet => "Kopfrüstung",
        ArmorPiece.Chest => "Körperrüstung",
        _ => "Beinrüstung",
    };

    // ---------------- Werte ----------------

    /// <summary>
    /// Schutz, den diese Bauart an einer voll bedeckten Zone brächte. Polster + Kette + Platte ≈ Schutz des Metalls; die anderen
    /// äußeren Bauarten schützen weniger als Platte, bremsen aber auch weniger.
    /// </summary>
    public static float Protection(ArmorForm form, ArmorStuff stuff) => form switch
    {
        ArmorForm.Padding => stuff == ArmorStuff.Fur ? 0.06f : 0.04f,
        ArmorForm.Crest => 0f,
        ArmorForm.Leather => LeatherProtection,
        _ => Factor(form) * Metals.SetProtection(MetalOf(stuff)!.Value),
    };

    /// <summary>Schutz des gehärteten Leders an einer voll bedeckten Zone: etwas weniger als eine Kupferbauart, dafür ohne Metall.</summary>
    public const float LeatherProtection = 0.08f;

    /// <summary>
    /// Wie gut eine Bauart gegen eine Schadensart hält, als Faktor auf ihren <see cref="Protection">Schutz</see>. Je Bauart ist der
    /// Durchschnitt der drei Arten genau 1: die Gesamtwerte bleiben, es verschiebt sich nur, wogegen eine Bauart gut ist. Polster
    /// fängt Wucht, Kette schneidet sich schlecht und sticht sich leicht, Platte hält Hieb und Stich, gibt aber Wucht weiter,
    /// Brigantine hält Stiche, Leder fängt Hieb und Wucht.
    /// </summary>
    public static float Resist(ArmorForm form, DamageType type)
    {
        var (slash, pierce, blunt) = ResistOf(form);
        return type switch { DamageType.Slash => slash, DamageType.Pierce => pierce, _ => blunt };
    }

    private static (float Slash, float Pierce, float Blunt) ResistOf(ArmorForm form) => form switch
    {
        ArmorForm.Padding => (0.8f, 0.6f, 1.6f),
        ArmorForm.Chain => (1.4f, 0.7f, 0.9f),
        ArmorForm.Scale => (1.15f, 0.95f, 0.9f),
        ArmorForm.Lamellar => (1.05f, 0.9f, 1.05f),
        ArmorForm.Brigandine => (0.85f, 1.25f, 0.9f),
        ArmorForm.Leather => (1.1f, 0.7f, 1.2f),
        ArmorForm.Crest => (0f, 0f, 0f),
        _ => (1.2f, 1.15f, 0.65f), // Platte und Visier
    };

    private static float Factor(ArmorForm form) => form switch
    {
        ArmorForm.Chain => 0.4f,
        ArmorForm.Brigandine => 0.45f,
        ArmorForm.Scale => 0.48f,
        ArmorForm.Lamellar => 0.52f,
        _ => 0.6f,
    };

    public static int Durability(ArmorForm form, ArmorStuff stuff)
    {
        if (form == ArmorForm.Padding) return stuff == ArmorStuff.Fur ? 180 : 120;
        if (form == ArmorForm.Crest) return 100; // Zier nutzt sich nicht ab
        if (form == ArmorForm.Leather) return 100;
        int metal = Metals.ArmorDurability(MetalOf(stuff)!.Value);
        return form switch
        {
            ArmorForm.Scale => metal * 5 / 4,
            ArmorForm.Lamellar => metal * 9 / 10,
            ArmorForm.Brigandine => metal * 3 / 4,
            _ => metal,
        };
    }

    /// <summary>So viel langsamer macht diese Bauart an einem rundum gerüsteten Körper. Hängt an der Bauart, nicht am Material.</summary>
    public static float LoadOf(ArmorForm form) => form switch
    {
        ArmorForm.Leather => 0.04f,
        ArmorForm.Chain => 0.05f,
        ArmorForm.Brigandine => 0.06f,
        ArmorForm.Lamellar => 0.08f,
        ArmorForm.Scale => 0.10f,
        ArmorForm.Plate or ArmorForm.Visor => 0.12f,
        _ => 0f,
    };

    private static float WarmthOf(ArmorPiece zone, ArmorStuff stuff) => (zone, stuff == ArmorStuff.Fur) switch
    {
        (ArmorPiece.Helmet, false) => 0.5f,
        (ArmorPiece.Helmet, true) => 1f,
        (ArmorPiece.Chest, false) => 1.5f,
        (ArmorPiece.Chest, true) => 2.5f,
        (_, false) => 1f,
        _ => 2f,
    };

    public static bool Broken(ItemStack part) => Info(part.Id) is { } i && part.Data >= i.Durability;

    // ---------------- Flicken ----------------

    /// <summary>Womit man ein Teil flickt, oder 0.</summary>
    public static ushort RepairItem(ArmorPartInfo part) => part.Form switch
    {
        ArmorForm.Padding => part.Stuff == ArmorStuff.Fur ? ItemIds.Hide : ItemIds.Linen,
        ArmorForm.Chain => ChainRings(MetalOf(part.Stuff)!.Value),
        ArmorForm.Plate or ArmorForm.Visor or ArmorForm.Brigandine => Forging.Plate(MetalOf(part.Stuff)!.Value),
        ArmorForm.Crest => 0,
        ArmorForm.Leather => ItemIds.Leather,
        _ => Platelets(MetalOf(part.Stuff)!.Value),
    };

    private static int RepairStep(ArmorPartInfo part) => (part.Durability + 1) / 2;

    /// <summary>Wie viele Stücke <see cref="RepairItem"/> das Teil wieder ganz machen; jedes gibt die halbe Haltbarkeit zurück.</summary>
    public static int RepairUnits(ItemStack part) =>
        Info(part.Id) is { } i && part.Data > 0 && i.Form != ArmorForm.Crest ? (part.Data + RepairStep(i) - 1) / RepairStep(i) : 0;

    /// <summary>Das Teil nach <paramref name="units"/> Stücken Material.</summary>
    public static ItemStack Repaired(ItemStack part, int units) =>
        Info(part.Id) is { } i ? part with { Data = System.Math.Max(0, part.Data - units * RepairStep(i)) } : part;

    /// <summary>Material (Gegenstand → Anzahl), das alle diese Teile wieder ganz macht.</summary>
    public static Dictionary<ushort, int> RepairCost(IEnumerable<ItemStack> parts)
    {
        var cost = new Dictionary<ushort, int>();
        foreach (var part in parts)
        {
            int units = RepairUnits(part);
            if (units == 0) continue;
            ushort item = RepairItem(Info(part.Id)!);
            cost[item] = cost.GetValueOrDefault(item) + units;
        }
        return cost;
    }

    // ---------------- Ein Stück und seine Teile ----------------

    /// <summary>
    /// Woraus ein angezogenes Stück besteht: bei zusammengebauten aus dem <paramref name="book"/>, bei den früheren Metallrüstungen
    /// (Helm, Harnisch, Beinschutz) ein voller Satz aus Polster, Kette und Platte dieses Metalls. Sonst leer.
    /// </summary>
    public static IReadOnlyList<ItemStack> Of(ItemStack piece, ArmorBook? book)
    {
        if (piece.IsEmpty) return [];
        if (IsAssembled(piece.Id)) return book?.Get(piece.Extra) ?? [];
        return Metals.ArmorOf(piece.Id) is { Piece: not ArmorPiece.Boots } old ? Legacy(old.Metal, old.Piece, piece.Data) : [];
    }

    /// <summary>Der volle Satz, den eine frühere Metallrüstung darstellt; ihre Abnutzung wird anteilig auf die Teile verteilt.</summary>
    public static ItemStack[] Legacy(Metal metal, ArmorPiece zone, int wear)
    {
        double worn = System.Math.Clamp(wear / (double)Metals.ArmorDurability(metal), 0, 0.99);
        var stuff = StuffOf(metal);
        return [.. SpotsOf(zone).Where(s => !OnHelm(s)).SelectMany(spot => new[]
        {
            (Form: ArmorForm.Padding, Stuff: ArmorStuff.Linen), (Form: ArmorForm.Chain, Stuff: stuff), (Form: ArmorForm.Plate, Stuff: stuff),
        }.Select(l => new ItemStack(Id(spot, l.Form, l.Stuff), 1, (int)(worn * Durability(l.Form, l.Stuff)))))];
    }

    /// <summary>Anteil des Schadens, den dieses Stück abhält (schon mit dem Anteil seiner Zone am Körper).</summary>
    public static float PieceProtection(IReadOnlyList<ItemStack> parts, ArmorPiece zone) =>
        Metals.PieceShare(zone) * Sum(parts, i => Protection(i.Form, i.Stuff));

    /// <summary>Wie <see cref="PieceProtection(IReadOnlyList{ItemStack}, ArmorPiece)"/>, aber gegen eine Schadensart (Bauarten halten die Arten verschieden aus).</summary>
    public static float PieceProtection(IReadOnlyList<ItemStack> parts, ArmorPiece zone, DamageType type) =>
        Metals.PieceShare(zone) * Sum(parts, i => Protection(i.Form, i.Stuff) * Resist(i.Form, type));

    /// <summary>So viel langsamer macht dieses Stück (0–1). Auch kaputte Teile wiegen.</summary>
    public static float PieceLoad(IReadOnlyList<ItemStack> parts, ArmorPiece zone) =>
        Metals.PieceShare(zone) * Sum(parts, i => LoadOf(i.Form), alsoBroken: true);

    /// <summary>Wärme des Polsters in °C.</summary>
    public static float PieceWarmth(IReadOnlyList<ItemStack> parts, ArmorPiece zone) =>
        Sum(parts, i => i.Form == ArmorForm.Padding ? WarmthOf(zone, i.Stuff) : 0);

    private static float Sum(IReadOnlyList<ItemStack> parts, Func<ArmorPartInfo, float> value, bool alsoBroken = false)
    {
        float sum = 0;
        foreach (var p in parts)
            if (Info(p.Id) is { } i && (alsoBroken || p.Data < i.Durability)) sum += Coverage(i.Spot) * value(i);
        return sum;
    }

    // ---------------- Treffer ----------------

    /// <summary>Wohin ein Treffer geht (Vintage Story: Kopf 20 %, Körper 50 %, Beine 30 %); <paramref name="roll"/> in 0–1.</summary>
    public static ArmorPiece HitZone(double roll) => roll < 0.2 ? ArmorPiece.Helmet : roll < 0.7 ? ArmorPiece.Chest : ArmorPiece.Legs;

    /// <summary>Welche Stelle der Zone getroffen wird, nach ihrem Anteil.</summary>
    public static ArmorSpot HitSpot(ArmorPiece zone, double roll)
    {
        var spots = SpotsOf(zone).Where(s => Coverage(s) > 0).ToArray();
        roll *= spots.Sum(Coverage);
        foreach (var spot in spots)
            if ((roll -= Coverage(spot)) < 0) return spot;
        return spots[^1];
    }

    /// <summary>
    /// Nutzt die Teile an der getroffenen Stelle ab, außen am meisten (4, darunter 2, ganz innen 1). Kaputte Teile bleiben im Stück,
    /// schützen aber nicht mehr. Ohne (heiles) Visier trifft ein Schlag aufs Gesicht den Helm. <paramref name="broke"/> bekommt, was bei
    /// diesem Treffer kaputtgegangen ist; <paramref name="points"/> rechnet die Abnutzung nach der Regel „Haltbarkeit“ um.
    /// </summary>
    public static ItemStack[] Hit(IReadOnlyList<ItemStack> parts, ArmorSpot spot, List<ushort>? broke = null, Func<int, int>? points = null)
    {
        if (spot == ArmorSpot.Visor && !parts.Any(p => Info(p.Id) is { Spot: ArmorSpot.Visor } v && p.Data < v.Durability)) spot = ArmorSpot.Helm;
        var result = parts.ToArray();
        int wear = 4;
        foreach (var (i, info) in result.Select((p, i) => (i, info: Info(p.Id)))
                     .Where(x => x.info is { } n && n.Spot == spot && result[x.i].Data < n.Durability)
                     .OrderByDescending(x => x.info!.Layer))
        {
            int data = System.Math.Min(info!.Durability, result[i].Data + (points?.Invoke(wear) ?? wear));
            result[i] = result[i] with { Data = data };
            if (data >= info.Durability) broke?.Add(result[i].Id);
            wear = System.Math.Max(1, wear / 2);
        }
        return result;
    }

    // ---------------- Ständer ----------------

    /// <summary>Feld eines Teils; Visier und Helmzier haben nur eines.</summary>
    public static int Slot(ArmorSpot spot, ArmorLayer layer) =>
        OnHelm(spot) ? BodySpots * Layers + (spot - ArmorSpot.Visor) : (int)spot * Layers + (int)layer;

    public static ArmorSpot SpotOfSlot(int slot) =>
        slot < BodySpots * Layers ? (ArmorSpot)(slot / Layers) : (ArmorSpot)((int)ArmorSpot.Visor + slot - BodySpots * Layers);

    public static ArmorLayer LayerOfSlot(int slot) => slot < BodySpots * Layers ? (ArmorLayer)(slot % Layers) : ArmorLayer.Outer;

    /// <summary>Alle Felder einer Stelle, von innen nach außen.</summary>
    public static IEnumerable<int> SlotsOf(ArmorSpot spot) => OnHelm(spot)
        ? [Slot(spot, ArmorLayer.Outer)]
        : Enumerable.Range(0, Layers).Select(l => Slot(spot, (ArmorLayer)l));

    /// <summary>Passt das Teil jetzt auf den Ständer mit diesen Feldern?</summary>
    public static ArmorFit CanPlace(IReadOnlyList<ItemStack> slots, ushort partId)
    {
        if (Info(partId) is not { } info) return ArmorFit.NotAPart;
        int at = Slot(info.Spot, info.Layer);
        if (!slots[at].IsEmpty) return ArmorFit.Occupied;
        if (Covered(slots, at)) return ArmorFit.Covered;
        if (OnHelm(info.Spot)) return slots[Slot(ArmorSpot.Helm, ArmorLayer.Outer)].IsEmpty ? ArmorFit.NeedsHelm : ArmorFit.Ok;
        if (info.Layer == ArmorLayer.Padding) return ArmorFit.Ok;
        if (OverMail(info.Form, info.Spot))
            return slots[Slot(info.Spot, ArmorLayer.Chain)].IsEmpty ? ArmorFit.NeedsChain : ArmorFit.Ok;
        return slots[Slot(info.Spot, ArmorLayer.Padding)].IsEmpty ? ArmorFit.NeedsPadding : ArmorFit.Ok;
    }

    /// <summary>Liegt über diesem Feld noch etwas? Dann lässt sich sein Teil nicht abnehmen.</summary>
    public static bool Covered(IReadOnlyList<ItemStack> slots, int slot)
    {
        if (slot >= PartSlots) return false;
        var spot = SpotOfSlot(slot);
        if (OnHelm(spot)) return false;
        for (int above = slot + 1; above <= Slot(spot, ArmorLayer.Outer); above++)
            if (!slots[above].IsEmpty) return true;
        return spot == ArmorSpot.Helm
            && (!slots[Slot(ArmorSpot.Visor, ArmorLayer.Outer)].IsEmpty || !slots[Slot(ArmorSpot.Crest, ArmorLayer.Outer)].IsEmpty);
    }

    /// <summary>Die Teile einer Zone, die auf dem Ständer stecken, in der Reihenfolge der Stellen.</summary>
    public static ItemStack[] PartsOfZone(IReadOnlyList<ItemStack> slots, ArmorPiece zone) =>
        [.. SpotsOf(zone).SelectMany(SlotsOf).Select(i => slots[i]).Where(s => !s.IsEmpty)];

    /// <summary>Steckt die Teile eines Stücks auf den Ständer; falsch (und nichts geändert), wenn ein Feld belegt ist.</summary>
    public static bool Split(ItemStack[] slots, IReadOnlyList<ItemStack> parts)
    {
        if (parts.Count == 0) return false;
        foreach (var p in parts)
            if (Info(p.Id) is not { } i || !slots[Slot(i.Spot, i.Layer)].IsEmpty) return false;
        foreach (var p in parts)
        {
            var i = Info(p.Id)!;
            slots[Slot(i.Spot, i.Layer)] = p;
        }
        return true;
    }

    /// <summary>Das Metall (oder der Stoff), das außen am meisten vorkommt: danach heißt ein zusammengebautes Stück.</summary>
    public static ArmorStuff? MainStuff(IReadOnlyList<ItemStack> parts) =>
        parts.Select(p => Info(p.Id)).Where(i => i is not null).GroupBy(i => i!.Spot)
            .Select(g => (Outer: g.OrderByDescending(i => i!.Layer).First()!, Weight: Coverage(g.Key)))
            .GroupBy(x => x.Outer.Stuff).OrderByDescending(g => g.Sum(x => x.Weight)).Select(g => (ArmorStuff?)g.Key).FirstOrDefault();

    /// <summary>Die Gegenstände: alle Teile, die drei zusammengebauten Stücke, Kettenringe, Plättchen und Nähzeug.</summary>
    internal static IEnumerable<ItemDef> Defs()
    {
        for (int i = 0; i < Count; i++)
        {
            ushort id = IdAt(i);
            var info = Info(id)!;
            yield return new ItemDef(id, $"armor_{info.Spot.ToString().ToLowerInvariant()}_{info.Form.ToString().ToLowerInvariant()}_{info.Stuff.ToString().ToLowerInvariant()}",
                info.Form == ArmorForm.Leather ? PartName(info.Spot, info.Form) : $"{PartName(info.Spot, info.Form)} aus {StuffName(info.Stuff)}",
                BlockRegistry.TileArmorPart0 + i, Stack: 1, Part: info);
        }
        foreach (var zone in new[] { ArmorPiece.Helmet, ArmorPiece.Chest, ArmorPiece.Legs })
            yield return new ItemDef(AssembledId(zone), "armor_" + zone.ToString().ToLowerInvariant(), ZoneName(zone),
                BlockRegistry.TileArmorPiece0 + (int)zone, Armor: new ArmorInfo(zone, 0, 0));
        for (int i = 0; i < Metals_.Length; i++)
            yield return new ItemDef(ChainRings(Metals_[i]), Metals.Key(Metals_[i]) + "_chain_rings", $"Kettenringe aus {Metals.Name(Metals_[i])}",
                BlockRegistry.TileChainRings0 + i);
        for (int i = 0; i < Metals_.Length; i++)
            yield return new ItemDef(Platelets(Metals_[i]), Metals.Key(Metals_[i]) + "_platelets", $"Metallplättchen aus {Metals.Name(Metals_[i])}",
                BlockRegistry.TilePlatelets0 + i);
        yield return new ItemDef(ItemIds.SewingKit, "sewing_kit", "Nähzeug", BlockRegistry.TileSewingKit, Tool: new ToolInfo(ToolKind.Needle, 1f, 60, 1));
    }
}

/// <summary>
/// Die zusammengebauten Rüstungsstücke einer Welt: welche Teile in welchem Stück stecken. Der Gegenstand trägt in
/// <see cref="ItemStack.Extra"/> seine Nummer. Der Server führt die Liste und meldet sie den Spielen.
/// </summary>
public sealed class ArmorBook
{
    private readonly Dictionary<int, ItemStack[]> _builds = new();
    private int _next = 1;

    public ItemStack[]? Get(int handle) => _builds.GetValueOrDefault(handle);

    public void Set(int handle, ItemStack[] parts)
    {
        _builds[handle] = parts;
        _next = System.Math.Max(_next, handle + 1);
    }

    /// <summary>Legt ein neues Stück an und gibt seine Nummer zurück.</summary>
    public int Add(ItemStack[] parts)
    {
        int handle = _next;
        Set(handle, parts);
        return handle;
    }

    public IEnumerable<KeyValuePair<int, ItemStack[]>> All => _builds;
}
