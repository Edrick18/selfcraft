using Selfcraft.Core.Entities;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Was Rüstung kostet, je als Anteil: langsamer gehen, schlechter zielen (Abzug vom Zuschlag der Waffe, <see cref="Aiming.Best"/>), langsamer zur
/// Ruhe kommen beim Zielen, länger am Verband (0 = wie ohne Rüstung, 1 = <see cref="Healing.SlowestUse"/>) und mehr Hunger.
/// </summary>
public readonly record struct Burden(double Walk, double Aim, double AimPace, double Heal, double Hunger)
{
    public static Burden operator +(Burden a, Burden b) => new(a.Walk + b.Walk, a.Aim + b.Aim, a.AimPace + b.AimPace, a.Heal + b.Heal, a.Hunger + b.Hunger);
    public static Burden operator *(Burden a, double f) => new(a.Walk * f, a.Aim * f, a.AimPace * f, a.Heal * f, a.Hunger * f);
}

/// <summary>
/// Rüstungs-Baukasten: Rüstung wird wie im geplanten Baukasten von Vintage Story Stück für Stück am Rüstungsständer
/// zusammengesteckt. Jede <see cref="ArmorSpot">Stelle</see> hat bis zu drei <see cref="ArmorLayer">Schichten</see>; welche
/// <see cref="ArmorForm">Bauart</see> außen sitzt, wählt der Spieler. Jedes Teil hat sein eigenes Material. Schutz und Nachteile sind die
/// Zahlen aus Vintage Story, Haltbarkeit, Preise und die Faktoren für Hieb, Stich und Wucht sind eigene.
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
    Pelt,      // Bärenfell: außen, braucht kein Polster darunter (Paket Clothing)
    Makeshift, // Behelfsholz aus Scheiten und Gras: nur an der Brust, braucht nichts darunter (Paket Clothing)
    Splinter = 30, // Industrie: Splitterschutz aus Manganstahl, auf Polster (Paket Epochs, 30–39)
    Welding = 31, // Strom: Schweißerschutz aus Spaltleder, über der Kleidung
    Ballistic = 32, // Moderne: Schutzweste mit Keramikplatten, über der Kleidung
    Diving = 33, // Strom: Taucheranzug, über der Kleidung (Content/Late, 33–34)
    Titan = 34, // Moderne: leichte Titanrüstung auf Polster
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
    BrownBear,
    BlackBear,
    PolarBear,
    Wood,
    BismuthBronze,
    PandaBear,
    SunBear,
    BlackBronze = 20, // Gruppe Metall (MetalItems); feste Zahlen, damit andere daneben anhängen können
    MeteoricIron = 21,
    Silver = 22,
    Gold = 23,
    Tailored = 24, // geschneidertes Leinenpolster
    ManganeseSteel = 30, // Paket Epochs, 30–39
    SplitLeather = 31,
    Ceramic = 32,
    DiveRubber = 33, // Content/Late
    Titanium = 34,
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
public static partial class ArmorParts
{
    public const int Spots = 10, Layers = 3;

    /// <summary>Stellen mit drei Schichten; dahinter Visier und Helmzier mit je einem Feld.</summary>
    public const int BodySpots = 8;

    /// <summary>Felder des Ständers für Teile, dahinter das Feld für ein ganzes Stück (zum Zerlegen).</summary>
    public const int PartSlots = BodySpots * Layers + 2, WholeSlot = PartSlots, StandSlots = PartSlots + 1;

    /// <summary>Die Bauarten aus Metall, die außen sitzen können (dazu kommt <see cref="ArmorForm.Leather"/>, das nur aus Leder besteht).</summary>
    public static readonly ArmorForm[] OuterForms = [ArmorForm.Plate, ArmorForm.Scale, ArmorForm.Lamellar, ArmorForm.Brigandine];

    /// <summary>Die vier ersten Metalle, aus denen es Metallteile gibt, in der Reihenfolge ihrer Kennungen (danach rechnen sich Kennungen und Werte).</summary>
    public static readonly Metal[] Metals_ = [Metal.Copper, Metal.Bronze, Metal.Iron, Metal.Steel];

    /// <summary>
    /// Alle Metalle, aus denen es Metallteile gibt, auch die später hinzugekommene Wismutbronze (ihre Kennungen liegen im Paket Erze): für Anzeige,
    /// Symbole und Listen.
    /// </summary>
    public static readonly Metal[] AllMetals = [.. Metals_, Metal.BismuthBronze, .. MetalItems.ArmorMetals];

    /// <summary>Die davon, aus denen es Plättchen und so auch Schuppen und Lamellen gibt: Silber und Gold gibt es wie in Vintage Story nur als Kette und Platte.</summary>
    public static readonly Metal[] PlateletMetals = [.. AllMetals.Where(m => m is not (Metal.Silver or Metal.Gold))];

    /// <summary>In dieser Folge nennt das Handbuch die Metalle: die Bronzen nebeneinander, der Stahl zuletzt.</summary>
    public static readonly Metal[] ShownMetals = [Metal.Copper, Metal.Gold, Metal.Silver, Metal.BismuthBronze, Metal.Bronze, Metal.BlackBronze, Metal.Iron, Metal.MeteoricIron, Metal.Steel];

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
        // Paket Clothing (Kennungen in seinem Bereich): Lamellen aus Holz, der Behelfspanzer, dann je Bär alle acht Stellen aus seinem Fell
        id = ItemIds.ClothingParts;
        for (int s = 0; s < BodySpots; s++) Add((ArmorSpot)s, ArmorForm.Lamellar, ArmorStuff.Wood);
        Add(ArmorSpot.Chest, ArmorForm.Makeshift, ArmorStuff.Wood);
        foreach (var bear in NorthernBears)
            for (int s = 0; s < BodySpots; s++) Add((ArmorSpot)s, ArmorForm.Pelt, bear);
        // Paket Wildlife: Panda- und Sonnenbärenfell, in dessen Bereich
        id = ItemIds.PandaArmor;
        foreach (var bear in SouthernBears)
            for (int s = 0; s < BodySpots; s++) Add((ArmorSpot)s, ArmorForm.Pelt, bear);
        // Wismutbronze (Kennungen im Paket Erze): je Stelle Kette und Platte, dann Schuppen, Lamellen und Brigantine, zuletzt das Visier
        id = Content.OreIds.BismuthArmor0;
        for (int s = 0; s < BodySpots; s++)
        {
            Add((ArmorSpot)s, ArmorForm.Chain, ArmorStuff.BismuthBronze);
            Add((ArmorSpot)s, ArmorForm.Plate, ArmorStuff.BismuthBronze);
        }
        for (int s = 0; s < BodySpots; s++)
            foreach (var form in new[] { ArmorForm.Scale, ArmorForm.Lamellar, ArmorForm.Brigandine }) Add((ArmorSpot)s, form, ArmorStuff.BismuthBronze);
        Add(ArmorSpot.Visor, ArmorForm.Visor, ArmorStuff.BismuthBronze);
        // Gruppe Metall: je Metall ein Block, je Stelle Kette, Platte und die übrigen Bauarten, die es daraus gibt, zuletzt das Visier
        foreach (var m in MetalItems.ArmorMetals)
        {
            id = MetalItems.ArmorOf(m);
            for (int s = 0; s < BodySpots; s++)
                foreach (var form in MetalItems.FormsOf(m)) Add((ArmorSpot)s, form, StuffOf(m));
            Add(ArmorSpot.Visor, ArmorForm.Visor, StuffOf(m));
        }
        id = MetalItems.Tailored0;
        for (int s = 0; s < BodySpots; s++) Add((ArmorSpot)s, ArmorForm.Padding, ArmorStuff.Tailored);
        return [.. kinds, .. LateKinds(), .. SecondKinds()]; // die späten Rüstungen immer zuletzt: Sie haben eigene Kacheln (Content/Epochs)
    }

    /// <summary>Die Bären, aus deren Fell es Teile gibt, in der Reihenfolge ihrer Kennungen: die nordischen (Paket Clothing), dann Panda- und Sonnenbär (Paket Wildlife).</summary>
    public static ArmorStuff[] Bears => [.. NorthernBears, .. SouthernBears];

    public static ArmorStuff[] NorthernBears => [ArmorStuff.BrownBear, ArmorStuff.BlackBear, ArmorStuff.PolarBear];

    public static ArmorStuff[] SouthernBears => [ArmorStuff.PandaBear, ArmorStuff.SunBear];

    public static bool IsBear(ArmorStuff stuff) => stuff is ArmorStuff.BrownBear or ArmorStuff.BlackBear or ArmorStuff.PolarBear or ArmorStuff.PandaBear or ArmorStuff.SunBear;

    /// <summary>Braucht diese Bauart überhaupt eine Schicht darunter? Fell und Behelfsholz trägt man auch auf der Kleidung.</summary>
    public static bool NeedsPadding(ArmorForm form) => form is not (ArmorForm.Padding or ArmorForm.Pelt or ArmorForm.Makeshift or ArmorForm.Welding or ArmorForm.Ballistic or ArmorForm.Diving);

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

    public static ushort ChainRings(Metal m) => MetalItems.RingsOf(m) is var later and not 0 ? later : m == Metal.BismuthBronze ? Content.OreIds.BismuthChainRings : (ushort)(ItemIds.ChainRings0 + Array.IndexOf(Metals_, m));

    public static bool IsChainRings(ushort id) => id >= ItemIds.ChainRings0 && id < ItemIds.ChainRings0 + Metals_.Length || id == Content.OreIds.BismuthChainRings || MetalItems.IsRings(id);

    /// <summary>Metallplättchen: daraus werden Schuppen, Lamellen und Brigantinen.</summary>
    public static ushort Platelets(Metal m) => MetalItems.PlateletsOf(m) is var later and not 0 ? later : m == Metal.BismuthBronze ? Content.OreIds.BismuthPlatelets : (ushort)(ItemIds.Platelets0 + Array.IndexOf(Metals_, m));

    public static bool IsPlatelets(ushort id) => id >= ItemIds.Platelets0 && id < ItemIds.Platelets0 + Metals_.Length || id == Content.OreIds.BismuthPlatelets || MetalItems.IsPlatelets(id);

    public static Metal? MetalOf(ArmorStuff stuff) => stuff switch
    {
        ArmorStuff.Copper => Metal.Copper,
        ArmorStuff.Bronze => Metal.Bronze,
        ArmorStuff.Iron => Metal.Iron,
        ArmorStuff.Steel => Metal.Steel,
        ArmorStuff.BismuthBronze => Metal.BismuthBronze,
        ArmorStuff.BlackBronze => Metal.BlackBronze,
        ArmorStuff.MeteoricIron => Metal.MeteoricIron,
        ArmorStuff.Silver => Metal.Silver,
        ArmorStuff.Gold => Metal.Gold,
        _ => null,
    };

    public static ArmorStuff StuffOf(Metal m) => m switch
    {
        Metal.Copper => ArmorStuff.Copper,
        Metal.Bronze => ArmorStuff.Bronze,
        Metal.Iron => ArmorStuff.Iron,
        Metal.BismuthBronze => ArmorStuff.BismuthBronze,
        Metal.BlackBronze => ArmorStuff.BlackBronze,
        Metal.MeteoricIron => ArmorStuff.MeteoricIron,
        Metal.Silver => ArmorStuff.Silver,
        Metal.Gold => ArmorStuff.Gold,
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
        ArmorForm.Pelt => "Fell",
        ArmorForm.Makeshift => "Behelf",
        ArmorForm.Splinter => "Splitterschutz",
        ArmorForm.Welding => "Schweißerschutz",
        ArmorForm.Ballistic => "Schutzweste",
        ArmorForm.Diving => "Taucheranzug",
        ArmorForm.Titan => "Titanrüstung",
        _ => "Helmzier",
    };

    public static string StuffName(ArmorStuff stuff) => stuff switch
    {
        ArmorStuff.Linen => "Leinen",
        ArmorStuff.Tailored => "Steppleinen",
        ArmorStuff.Fur => "Fell",
        ArmorStuff.Bone => "Knochen",
        ArmorStuff.Leather => "Leder",
        ArmorStuff.BrownBear => "Braunbärenfell",
        ArmorStuff.BlackBear => "Schwarzbärenfell",
        ArmorStuff.PolarBear => "Eisbärenfell",
        ArmorStuff.PandaBear => "Pandabärenfell",
        ArmorStuff.SunBear => "Sonnenbärenfell",
        ArmorStuff.Wood => "Holz",
        ArmorStuff.ManganeseSteel => "Manganstahl",
        ArmorStuff.SplitLeather => "Spaltleder",
        ArmorStuff.Ceramic => "Keramik",
        ArmorStuff.DiveRubber => "Gummituch",
        ArmorStuff.Titanium => "Titan",
        _ => Metals.Name(MetalOf(stuff)!.Value),
    };

    public static string PartName(ArmorSpot spot, ArmorForm form)
    {
        if (form == ArmorForm.Visor) return "Visier";
        if (form == ArmorForm.Crest) return "Helmzier";
        if (form == ArmorForm.Makeshift) return "Behelfspanzer";
        if (LateName(spot, form) is { } late) return late;
        if (form == ArmorForm.Pelt)
            return spot switch
            {
                ArmorSpot.Helm => "Fellhaube",
                ArmorSpot.Chest => "Fellharnisch",
                ArmorSpot.Shoulders => "Fellschultern",
                ArmorSpot.UpperArms => "Fellärmel",
                ArmorSpot.Forearms => "Fellstulpen",
                ArmorSpot.Thighs => "Fellschurz",
                ArmorSpot.Knees => "Fellkniestück",
                _ => "Fellwaden",
            };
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
    /// Was eine Bauart dort abhält, wo sie sitzt: Anteil, Abzug und Schutzstufe wie in Vintage Story (armor.json), je Metall in der Reihenfolge
    /// von <see cref="Metals_"/>. Platte und Schuppen liegen über der Kette, sie steckt in ihren Zahlen schon mit drin. Polster ist nur die
    /// Unterschicht und zählt, wo nichts darüber liegt.
    /// </summary>
    public static Guard GuardOf(ArmorForm form, ArmorStuff stuff)
    {
        // Zahlen aus Vintage Story (armor.json, armor-hide.json): Bärenfell, Holzlamellen und Behelfsholz
        if (form == ArmorForm.Pelt)
            return stuff is ArmorStuff.PandaBear or ArmorStuff.SunBear ? new(0.45, 0.4, 1, 0.5, 0.5) : new(0.55, 0.5, 1, 0.5, 0.5);
        if (form == ArmorForm.Makeshift) return new(0.55, 0, 0);
        if (form == ArmorForm.Lamellar && stuff == ArmorStuff.Wood) return new(0.65, 0.5, 0);
        if (stuff == ArmorStuff.BismuthBronze) return BismuthGuard(form);
        if (MetalItems.GuardOf(form, stuff) is { } later) return later;
        if ((LateGuard(stuff) ?? SecondGuard(stuff)) is { } lateGuard) return lateGuard;
        int m = MetalOf(stuff) is { } metal ? Array.IndexOf(Metals_, metal) : 0;
        return form switch
        {
            ArmorForm.Padding => stuff == ArmorStuff.Fur ? new(0.5, 0.4, 1) : stuff == ArmorStuff.Tailored ? new(0.45, 0.25, 1) : new(0.4, 0.25, 1),
            ArmorForm.Leather => new(0.6, 0.6, 1, 0.5, 0.5),
            ArmorForm.Chain => new(0.8 + 0.02 * m, 1.1 + 0.1 * m, 1 + m),
            ArmorForm.Lamellar => new(0.75 + 0.02 * m, 0.5 + 0.1 * m, 1 + m),
            ArmorForm.Brigandine => new(0.78 + 0.02 * m, 1 + 0.1 * m, 1 + m),
            ArmorForm.Scale => new(0.84 + 0.02 * m, ScaleFlat[m], 1 + m),
            ArmorForm.Crest => default,
            _ => new(Metals.SetProtection(Metals_[m]), 1.5 + 0.1 * m, 1 + m, Beyond: 0.5), // Platte; das Visier rechnet GuardAt
        };
    }

    private static readonly double[] ScaleFlat = [1.3, 1.35, 1.5, 1.6];

    /// <summary>Wismutbronze (armor.json): in jeder Bauart ein Hundertstel schwächer als die Bronze, Schutzstufe 2; die Platte mit Abzug 1,55.</summary>
    private static Guard BismuthGuard(ArmorForm form) => form switch
    {
        ArmorForm.Chain => new(0.81, 1.2, 2),
        ArmorForm.Lamellar => new(0.76, 0.58, 2),
        ArmorForm.Brigandine => new(0.79, 1.1, 2),
        ArmorForm.Scale => new(0.85, 1.3, 2),
        _ => new(Metals.SetProtection(Metal.BismuthBronze), 1.55, 2, Beyond: 0.5),
    };

    /// <summary>
    /// Zwei Schichten übereinander, die nicht zusammengehören (Kette unter Lamellen, Brigantine oder Leder): Von dem, was durch die bessere
    /// kommt, hält die andere noch so viel ab. Ein heiles Visier nimmt von jedem Treffer am Kopf so viel weg.
    /// </summary>
    public const double SecondLayer = 0.1, VisorHolds = 0.2;

    /// <summary>
    /// Was einen Treffer an dieser Stelle aufhält. Es zählt nur, was dort heil sitzt: die beste Schicht, dazu ein Zehntel, wenn noch eine andere
    /// darunter oder darüber liegt. Eine leere Stelle schützt nicht.
    /// </summary>
    public static Guard GuardAt(IReadOnlyList<ItemStack> parts, ArmorSpot spot, DamageType type)
    {
        if (spot == ArmorSpot.Visor) spot = ArmorSpot.Helm; // das Gesicht deckt der Helm mit
        ArmorPartInfo? best = null;
        Guard held = default;
        int layers = 0;
        bool visor = false;
        foreach (var p in parts)
        {
            if (Info(p.Id) is not { } i || p.Data >= i.Durability) continue;
            visor |= i.Spot == ArmorSpot.Visor;
            if (i.Spot != spot) continue;
            if (i.Form != ArmorForm.Padding) layers++;
            var guard = GuardOf(i.Form, i.Stuff);
            if (best is not null && guard.Share < held.Share) continue;
            (best, held) = (i, guard);
        }
        if (best is null) return new Guard(0);
        double rest = 2 - Resist(best.Form, type);
        if (layers > 1 && best.Form is not (ArmorForm.Plate or ArmorForm.Scale)) rest *= 1 - SecondLayer;
        if (visor && spot == ArmorSpot.Helm) rest *= 1 - VisorHolds;
        return held with { Rest = rest };
    }

    /// <summary>So viel vom Schaden hält diese Bauart an ihrer Stelle ab, ohne Abzug und Schadensstufe: die Zahl für die Anzeige.</summary>
    public static float Protection(ArmorForm form, ArmorStuff stuff) => (float)GuardOf(form, stuff).Share;

    /// <summary>
    /// Wie gut eine Bauart gegen eine Schadensart hält: Vom Rest, der durchkommt, bleibt 2 minus dieser Faktor (<see cref="GuardAt"/>). Je Bauart ist der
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
        ArmorForm.Pelt => (1.0f, 0.8f, 1.2f), // der dicke Pelz fängt Wucht, Spitzen dringen leichter durch
        ArmorForm.Makeshift => (1.05f, 0.9f, 1.05f),
        ArmorForm.Splinter => (1.05f, 1.1f, 0.85f),
        ArmorForm.Welding => (1.15f, 0.7f, 1.15f),
        ArmorForm.Ballistic => (0.95f, 1.2f, 0.85f),
        ArmorForm.Diving => (0.9f, 0.7f, 1.4f),
        ArmorForm.Titan => (1.2f, 1.1f, 0.7f),
        _ => (1.2f, 1.15f, 0.65f), // Platte und Visier
    };

    public static int Durability(ArmorForm form, ArmorStuff stuff)
    {
        if (form == ArmorForm.Padding) return stuff == ArmorStuff.Fur ? 180 : 120;
        if (form == ArmorForm.Crest) return 100; // Zier nutzt sich nicht ab
        if (form == ArmorForm.Leather) return 100;
        // eigener Maßstab; das Verhältnis der Werkstoffe zueinander wie in Vintage Story (Panda- und Sonnenbär 120, Schwarz-, Braun-, Eisbär 200, 300, 400)
        if (form == ArmorForm.Pelt) return stuff switch { ArmorStuff.PandaBear or ArmorStuff.SunBear => 40, ArmorStuff.BlackBear => 60, ArmorStuff.PolarBear => 100, _ => 80 };
        if (form == ArmorForm.Makeshift) return 30;
        if (stuff == ArmorStuff.Wood) return 60;
        if (IsLate(stuff)) return LateDurability(form, stuff);
        int metal = Metals.ArmorDurability(MetalOf(stuff)!.Value);
        return form switch
        {
            ArmorForm.Scale => metal * 5 / 4,
            ArmorForm.Lamellar => metal * 9 / 10,
            ArmorForm.Brigandine => metal * 3 / 4,
            _ => metal,
        };
    }

    /// <summary>
    /// Was diese Bauart an einem rundum gerüsteten Körper kostet, wie in Vintage Story (armor.json, „statModifiersByType“, drei Stücke
    /// zusammengezählt). Hängt an der Bauart, nicht am Material. Bei Platte und Schuppen ist die Kette darunter schon dabei.
    /// </summary>
    public static Burden BurdenOf(ArmorForm form) => form switch
    {
        ArmorForm.Leather => new(0.04, 0, 0, 0, 0),
        ArmorForm.Pelt => new(0.08, 0.06, 0.09, 0.12, 0.06),
        ArmorForm.Chain => new(0.09, 0.09, 0.18, 0.3, 0.225),
        ArmorForm.Lamellar => new(0.09, 0.09, 0.21, 0.3, 0.24),
        ArmorForm.Brigandine => new(0.15, 0.21, 0.42, 0.51, 0.36),
        ArmorForm.Scale => new(0.21, 0.3, 0.6, 0.51, 0.36),
        ArmorForm.Plate => new(0.42, 0.3, 0.6, 1, 0.72),
        ArmorForm.Visor => new(0.12, 0, 0, 0, 0),
        ArmorForm.Splinter => new(0.24, 0.2, 0.4, 0.5, 0.36),
        ArmorForm.Welding => new(0.06, 0.06, 0.1, 0.1, 0.1),
        ArmorForm.Ballistic => new(0.1, 0, 0, 0.2, 0.15),
        ArmorForm.Diving => new(0.14, 0.05, 0.05, 0.2, 0.3), // die Bleisohlen
        ArmorForm.Titan => new(0.03, 0.05, 0.1, 0.25, 0.2),
        _ => default,
    };

    /// <summary>So viel langsamer macht diese Bauart an einem rundum gerüsteten Körper.</summary>
    public static float LoadOf(ArmorForm form) => (float)BurdenOf(form).Walk;

    private static float WarmthOf(ArmorPiece zone, ArmorStuff stuff) => (zone, stuff == ArmorStuff.Fur) switch
    {
        (ArmorPiece.Helmet, false) => 1.5f,
        (ArmorPiece.Helmet, true) => 3f,
        (ArmorPiece.Chest, false) => 4.5f,
        (ArmorPiece.Chest, true) => 7.5f,
        (_, false) => 3f,
        _ => 6f,
    };

    public static bool Broken(ItemStack part) => Info(part.Id) is { } i && part.Data >= i.Durability;

    // ---------------- Flicken ----------------

    /// <summary>Womit man ein Teil flickt, oder 0.</summary>
    public static ushort RepairItem(ArmorPartInfo part) => part.Form switch
    {
        _ when IsLate(part.Stuff) => LateRepair(part),
        ArmorForm.Padding => part.Stuff == ArmorStuff.Fur ? ItemIds.Hide : ItemIds.Linen,
        ArmorForm.Pelt => part.Stuff switch
        {
            ArmorStuff.BlackBear => ItemIds.BlackBearPiece, ArmorStuff.PolarBear => ItemIds.PolarBearPiece,
            ArmorStuff.PandaBear => ItemIds.PandaPiece, ArmorStuff.SunBear => ItemIds.SunBearPiece, _ => ItemIds.BrownBearPiece,
        },
        ArmorForm.Makeshift => ItemIds.Firewood,
        ArmorForm.Lamellar when part.Stuff == ArmorStuff.Wood => ItemIds.Firewood,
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

    /// <summary>
    /// Womit man statt <paramref name="item"/> flicken kann, in dieser Reihenfolge: Für das Rohfell geht auch der Pelz (gefettete Haut, Paket Chemistry).
    /// Rohe Häute gehen zuerst, denn die verderben.
    /// </summary>
    public static ushort[] RepairChoices(ushort item) => item == ItemIds.Hide ? [ItemIds.Hide, Content.Chemistry.ChemistryItems.Pelt] : [item];

    /// <summary>
    /// Flicken im Herstellraster (wie in Vintage Story): genau ein abgenutztes einzelnes Teil und sein Material, ohne Werkzeug. Jedes Stück gibt die halbe
    /// Haltbarkeit zurück; verbraucht wird nur, was nötig ist. <paramref name="take"/> sagt je Feld, wie viel. Zusammengebaute Rüstung flickt der Ständer.
    /// </summary>
    public static Recipe? GridRepair(System.ReadOnlySpan<ItemStack> grid, int[] take)
    {
        int at = -1;
        for (int i = 0; i < grid.Length; i++)
            if (!grid[i].IsEmpty && Info(grid[i].Id) is not null)
            {
                if (at >= 0) return null;
                at = i;
            }
        if (at < 0) return null;
        var part = grid[at];
        int need = RepairUnits(part);
        if (need == 0) return null;
        ushort item = RepairItem(Info(part.Id)!);
        var choices = RepairChoices(item);
        int have = 0;
        for (int i = 0; i < grid.Length; i++)
        {
            if (i == at || grid[i].IsEmpty) continue;
            if (System.Array.IndexOf(choices, grid[i].Id) < 0) return null;
            have += grid[i].Count;
        }
        if (have == 0) return null;
        int units = System.Math.Min(need, have), left = units;
        for (int i = 0; i < grid.Length && left > 0; i++)
        {
            if (i == at || grid[i].IsEmpty) continue;
            take[i] = System.Math.Min(left, grid[i].Count);
            left -= take[i];
        }
        take[at] = 1;
        return new Recipe(0, Repaired(part, units), [part.Id, item], ToolKind.None);
    }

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

    /// <summary>
    /// Was dieses Stück im Mittel von allen Treffern am ganzen Körper abhält: jede Stelle so oft, wie sie getroffen wird
    /// (<see cref="Metals.PieceShare"/>, dann nach Fläche). Für die Anzeige; ein wirklicher Treffer fragt <see cref="GuardAt"/>.
    /// </summary>
    public static float PieceProtection(IReadOnlyList<ItemStack> parts, ArmorPiece zone) => DamageTypes.All.Average(t => PieceProtection(parts, zone, t));

    /// <summary>Wie <see cref="PieceProtection(IReadOnlyList{ItemStack}, ArmorPiece)"/>, aber gegen eine Schadensart (Bauarten halten die Arten verschieden aus).</summary>
    public static float PieceProtection(IReadOnlyList<ItemStack> parts, ArmorPiece zone, DamageType type) =>
        Metals.PieceShare(zone) * ZoneProtection(parts, zone, type);

    /// <summary>Was dieses Stück im Mittel von den Treffern an seiner Zone abhält; eine leere Stelle zählt mit 0.</summary>
    public static float ZoneProtection(IReadOnlyList<ItemStack> parts, ArmorPiece zone, DamageType type) =>
        parts.Count == 0 ? 0 : (float)SpotsOf(zone).Where(s => !OnHelm(s)).Sum(s => Coverage(s) * GuardAt(parts, s, type).Holds);

    /// <summary>So viel langsamer macht dieses Stück (0–1). Auch kaputte Teile wiegen.</summary>
    public static float PieceLoad(IReadOnlyList<ItemStack> parts, ArmorPiece zone) => (float)PieceBurden(parts).Walk;

    /// <summary>So viel zählt eine Schicht unter einer schwereren an derselben Stelle (Kette unter Lamellen), siehe <see cref="PieceBurden"/>.</summary>
    public const double SecondBurden = 1 / 3.0;

    /// <summary>
    /// Was dieses Stück seinen Träger kostet: jede Zone ein Drittel des ganzen Satzes, jede Stelle nach ihrer Fläche. An einer Stelle zählt die
    /// schwerste Schicht ganz und eine zweite zu einem Drittel; unter Platte und Schuppen zählt die Kette nicht noch einmal. Auch kaputte Teile
    /// wiegen.
    /// </summary>
    public static Burden PieceBurden(IReadOnlyList<ItemStack> parts)
    {
        var sum = default(Burden);
        foreach (var at in parts.Select(p => Info(p.Id)).OfType<ArmorPartInfo>().GroupBy(i => i.Spot))
        {
            var forms = at.Select(i => i.Form).Where(f => f != ArmorForm.Padding).OrderByDescending(LoadOf).ToArray();
            for (int i = 0; i < forms.Length; i++)
                if (i == 0 || forms[0] is not (ArmorForm.Plate or ArmorForm.Scale))
                    sum += BurdenOf(forms[i]) * (Coverage(at.Key) / 3 * (i == 0 ? 1 : SecondBurden));
        }
        return sum;
    }

    /// <summary>Wärme des Polsters und des Bärenfells in °C.</summary>
    public static float PieceWarmth(IReadOnlyList<ItemStack> parts, ArmorPiece zone) =>
        Sum(parts, i => i.Form == ArmorForm.Padding ? WarmthOf(zone, i.Stuff)
            : i.Form == ArmorForm.Pelt ? i.Stuff switch { ArmorStuff.PolarBear => 4.5f, ArmorStuff.PandaBear or ArmorStuff.SunBear => 1.5f, _ => 3f } : 0); // Bärenfell wärmt obendrauf (Vintage Story)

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
        if (!NeedsPadding(info.Form)) return ArmorFit.Ok;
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

    /// <summary>Die Gegenstände der Teile, die <paramref name="wanted"/> (Platz in der festen Reihenfolge) haben will; die des Pakets Clothing meldet das Paket selbst.</summary>
    internal static IEnumerable<ItemDef> PartDefs(Func<int, bool> wanted)
    {
        for (int i = 0; i < Count; i++)
        {
            if (!wanted(i)) continue;
            ushort id = IdAt(i);
            var info = Info(id)!;
            yield return new ItemDef(id, $"armor_{info.Spot.ToString().ToLowerInvariant()}_{info.Form.ToString().ToLowerInvariant()}_{info.Stuff.ToString().ToLowerInvariant()}",
                IsLate(info.Stuff) ? LateName(info.Spot, info.Form, info.Stuff)! : info.Form == ArmorForm.Leather ? PartName(info.Spot, info.Form) : $"{PartName(info.Spot, info.Form)} aus {StuffName(info.Stuff)}",
                IsSecond(info.Stuff) ? Content.LateTiles.Icon(id) : IsLate(info.Stuff) ? Content.EpochTiles.Icon(id) : BlockRegistry.TileArmorPart0 + i, Part: info);
        }
    }

    /// <summary>Kettenringe des <paramref name="i"/>. Metalls in <see cref="AllMetals"/>.</summary>
    private static ItemDef ChainRingsDef(int i) => new(ChainRings(AllMetals[i]), Metals.Key(AllMetals[i]) + "_chain_rings",
        $"Kettenringe aus {Metals.Name(AllMetals[i])}", BlockRegistry.TileChainRings0 + i);

    private static ItemDef PlateletsDef(int i) => new(Platelets(PlateletMetals[i]), Metals.Key(PlateletMetals[i]) + "_platelets",
        $"Metallplättchen aus {Metals.Name(PlateletMetals[i])}", BlockRegistry.TilePlatelets0 + i);

    /// <summary>Was das Paket Erze anmeldet: die Teile, Ringe und Plättchen der Wismutbronze.</summary>
    internal static IEnumerable<ItemDef> LaterMetalDefs()
    {
        foreach (var def in PartDefs(i => Kinds[i].Stuff == ArmorStuff.BismuthBronze)) yield return def;
        int bismuth = Array.IndexOf(AllMetals, Metal.BismuthBronze);
        yield return ChainRingsDef(bismuth);
        yield return PlateletsDef(bismuth);
    }

    /// <summary>Teile, Ringe und Plättchen der Gruppe Metall (<see cref="MetalItems"/>).</summary>
    internal static IEnumerable<ItemDef> MetalGroupDefs()
    {
        foreach (var def in PartDefs(i => MetalItems.Is(Kinds[i].Id))) yield return def;
        for (int i = 0; i < AllMetals.Length; i++)
            if (MetalItems.Is(ChainRings(AllMetals[i]))) yield return ChainRingsDef(i);
        for (int i = 0; i < PlateletMetals.Length; i++)
            if (MetalItems.Is(Platelets(PlateletMetals[i]))) yield return PlateletsDef(i);
    }

    /// <summary>Die Gegenstände: alle Teile, die drei zusammengebauten Stücke, Kettenringe, Plättchen und Nähzeug.</summary>
    internal static IEnumerable<ItemDef> Defs()
    {
        foreach (var def in PartDefs(i => IdAt(i) < ItemIds.SecondRowFrom)) yield return def;
        foreach (var zone in new[] { ArmorPiece.Helmet, ArmorPiece.Chest, ArmorPiece.Legs })
            yield return new ItemDef(AssembledId(zone), "armor_" + zone.ToString().ToLowerInvariant(), ZoneName(zone),
                BlockRegistry.TileArmorPiece0 + (int)zone, Armor: new ArmorInfo(zone, 0, 0));
        for (int i = 0; i < Metals_.Length; i++) yield return ChainRingsDef(i);
        for (int i = 0; i < Metals_.Length; i++) yield return PlateletsDef(i);
        yield return new ItemDef(ItemIds.SewingKit, "sewing_kit", "Nähzeug", BlockRegistry.TileSewingKit, Tool: new ToolInfo(ToolKind.Needle, 1f, 60, ItemRegistry.FistDamage));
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

/// <summary>
/// Merkt sich, was die getragene Rüstung ihren Träger kostet (<see cref="ArmorRules.BurdenOf"/>). Der Server fragt in jedem Takt; neu gerechnet wird
/// nur, wenn sich an der Rüstung etwas geändert hat, auch an den Teilen eines zusammengebauten Stücks.
/// </summary>
public sealed class BurdenMemo
{
    private readonly (ItemStack Stack, ItemStack[]? Parts)[] _seen = new (ItemStack, ItemStack[]?)[ArmorRules.Slots];
    private Burden _burden;

    public Burden Of(IReadOnlyList<ItemStack> armor, ArmorBook book)
    {
        bool same = true;
        for (int i = 0; i < _seen.Length && i < armor.Count; i++)
        {
            var parts = ArmorParts.IsAssembled(armor[i].Id) ? book.Get(armor[i].Extra) : null;
            if (_seen[i].Stack == armor[i] && ReferenceEquals(_seen[i].Parts, parts)) continue;
            _seen[i] = (armor[i], parts);
            same = false;
        }
        if (!same) _burden = ArmorRules.BurdenOf(armor, book);
        return _burden;
    }
}
