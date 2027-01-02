using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Zeiten von Rennofen, Zementationsofen und Schmelzofen. Geschmiedet wird seit Umbau Schritt 3 mit Würfeln am Amboss (siehe <see cref="Forging"/>).
/// Werte vorläufig (Entwurf von Claude, Meilenstein 4 und Umbau Schritt 4).
/// </summary>
public static class Smithing
{
    /// <summary>
    /// Rennofen wie in Vintage Story (seit Vintage-Treue 6, Teil 3): ein Brand dauert 10 Spielstunden; je Luppe 20 Eisenerzbrocken und ein
    /// Brennstoff von mindestens 1200 °C (Holz- oder Steinkohle), höchstens 6 Luppen je Brand. Kein Blasebalg.
    /// </summary>
    public const double BloomHours = 10, BloomeryMinFuelTemperature = 1200;

    public const int MaxBlooms = 6;

    /// <summary>So viele Kaminteile muss der Rennofen über sich haben, damit er zieht (Vintage Story: ein Kamin).</summary>
    public const int ChimneyParts = 1;

    /// <summary>Steht der Kamin auf diesem Rennofen?</summary>
    public static bool HasChimney(IBlockAccess world, BlockPos bloomery)
    {
        for (int n = 1; n <= ChimneyParts; n++)
            if (world.GetBlock(bloomery.X, bloomery.Y + n, bloomery.Z) != BlockIds.BloomeryChimney) return false;
        return true;
    }

    /// <summary>
    /// Zementationsofen: ab dieser Temperatur zieht Kohlenstoff ins Eisen; so viele Spielstunden dauert es (Vintage-Treue 7, Teil 4c:
    /// wie in Vintage Story 160 Stunden, vorher ein Spieltag).
    /// </summary>
    public const double CementMinTemperature = 1000, CementHours = 160;

    /// <summary>So viele Spielstunden hält ein Stück Kohle unter einem Steinsarg; ein voller Haufen (16) also rund einen Tag (Vintage Story).</summary>
    public const double CoalPieceHours = 1.5;

    /// <summary>
    /// Koksofen wie in Vintage Story: In 12 Stunden werden aus Steinkohle drei Viertel Koks, aus Braunkohle die Hälfte, je Lage 4 Kohle. Die Kohle
    /// brennt selbst, ein eigener Brennstoff ist nicht nötig. Ab 1000 °C verkokt sie (Temperatur vorläufig, Claude).
    /// </summary>
    public const int CokeCoalPerBatch = 4;

    /// <summary>So viel Koks gibt eine Lage (<see cref="CokeCoalPerBatch"/>) dieser Kohle, 0 = wird nicht zu Koks.</summary>
    public static int CokePerBatch(ushort coal) => coal switch { ItemIds.Coal => 3, ItemIds.Lignite => 2, _ => 0 };

    public const double CokeHours = 12, CokeMinTemperature = 1000;

    /// <summary>
    /// Packkohle wie in Vintage Story: 16 Barren liegen in 40 Holzkohle oder Koks (2,5 je Barren), nach dem Brand sind noch 36 übrig
    /// (eine je 4 Barren verbraucht). Aus Eisen wird Blasenstahl.
    /// </summary>
    public static bool IsCementPack(ushort id) => id is ItemIds.Charcoal or ItemIds.Coke;

    /// <summary>Brennstoff der Esse (Vintage Story): Holzkohle, Koks und die drei Kohlen.</summary>
    public static bool IsForgeFuel(ushort id) => id is ItemIds.Charcoal or ItemIds.Coke or ItemIds.Coal or ItemIds.Lignite or ItemIds.Anthracite;

    /// <summary>Der Rennofen braucht einen heißen Brennstoff (ab <see cref="BloomeryMinFuelTemperature"/> °C): Braunkohle reicht dafür nicht.</summary>
    public static bool IsBloomeryFuel(ushort id) => IsForgeFuel(id) && Heat.FuelTemperature(id) >= BloomeryMinFuelTemperature;

    /// <summary>So viele Eisenbarren fasst ein Brand (Vintage Story: zwei Steinsärge zu je 8).</summary>
    public const int CementCharge = 16;

    public static int CementPackNeeded(int ingots) => (ingots * 5 + 1) / 2;

    public static int CementPackUsed(int ingots) => (ingots + 3) / 4;

    /// <summary>Im gedämmten Zementationsofen hält Brennstoff so viel länger als in einem offenen Ofen.</summary>
    public const double CementFuelFactor = 4;

    public const int OrePerBloom = 20;

    /// <summary>So lange schmilzt ein Stück im Schmelzofen, und so lange dauert ein Guss (Sekunden, ohne Blasebalg).</summary>
    public const double MeltSeconds = 8, CastSeconds = 5;
}

/// <summary>
/// Rüstung und Kleidung (seit Vintage-Treue 8, Teil 5 wie in Vintage Story getrennt): Felder 0–2 Rüstung (Kopf, Körper, Beine),
/// 3–6 Kleidung darunter (Kopf, Oberkörper, Beine, Füße), 7 die Stirnlampe (<see cref="World.Outfit.HeadlampSlot"/>), 8–11 Hände, Mantel,
/// Schulter und Gesicht (<see cref="Garments"/>), 12 und 13 Schmuck, 14 Gürtel, 15 Anstecker (<see cref="Content.Wardrobe"/>). Bei einem Treffer
/// schützt nur, was an der getroffenen Stelle sitzt (<see cref="GuardAt"/>); Wärme kommt aus allen Feldern.
/// </summary>
public static class ArmorRules
{
    public const int Slots = 16;
    public const int ArmorSlots = 3, ClothingFirst = 3;

    /// <summary>
    /// Anteil des Schadens durch Tiere und Monster, den die Rüstung im Mittel über alle Stellen abhält, für die Anzeige. Ein wirklicher Treffer
    /// geht auf eine Stelle (<see cref="GuardAt"/>). Ohne <paramref name="book"/> zählen zusammengebaute Stücke nicht (ihre Teile stehen dort).
    /// </summary>
    public static float Protection(IReadOnlyList<ItemStack> armor, ArmorBook? book = null)
    {
        float sum = 0;
        foreach (var s in armor)
        {
            if (s.IsEmpty) continue;
            if (ZoneOf(s.Id) is { } zone) sum += ArmorParts.PieceProtection(ArmorParts.Of(s, book), zone);
            else if (ItemRegistry.Armor(s.Id) is { } a) sum += a.Protection;
        }
        return System.Math.Min(sum, 1);
    }

    /// <summary>
    /// Wie <see cref="Protection(IReadOnlyList{ItemStack}, ArmorBook?)"/>, aber gegen eine Schadensart: Hieb, Stich und Wucht treffen jede
    /// Bauart verschieden (<see cref="ArmorParts.Resist"/>). Stücke ohne Teile (Kleidung, Sonderfälle) schützen gegen alle Arten gleich.
    /// </summary>
    public static float Protection(IReadOnlyList<ItemStack> armor, ArmorBook? book, DamageType type)
    {
        float sum = 0;
        foreach (var s in armor)
        {
            if (s.IsEmpty) continue;
            if (ZoneOf(s.Id) is { } zone) sum += ArmorParts.PieceProtection(ArmorParts.Of(s, book), zone, type);
            else if (ItemRegistry.Armor(s.Id) is { } a) sum += a.Protection;
        }
        return System.Math.Min(sum, 1);
    }

    /// <summary>Wie viel Kälte die angezogenen Teile zusammen abhalten (°C): Kleidung und das Polster der Rüstung.</summary>
    public static float Warmth(IReadOnlyList<ItemStack> armor, ArmorBook? book = null)
    {
        float sum = 0;
        foreach (var s in armor)
        {
            if (s.IsEmpty) continue;
            if (ZoneOf(s.Id) is { } zone) sum += ArmorParts.PieceWarmth(ArmorParts.Of(s, book), zone);
            else sum += Garments.WarmthOf(s); // abgetragene Kleidung wärmt weniger
        }
        return sum;
    }

    /// <summary>Wie viel Hitze die angezogenen Kleider zusammen abhalten (°C): Strohhut und Leichtes.</summary>
    public static float Shade(IReadOnlyList<ItemStack> armor)
    {
        float sum = 0;
        foreach (var s in armor)
            if (!s.IsEmpty) sum += Garments.HeatOf(s); // auch hier: ab halb abgetragen weniger
        return sum;
    }

    /// <summary>Alle Teile der angezogenen Rüstung (Stelle, Schicht und Material stehen in ihrer Kennung), für die Figur.</summary>
    public static ItemStack[] Parts(IReadOnlyList<ItemStack> armor, ArmorBook? book) =>
        [.. armor.Take(ArmorSlots).SelectMany(s => ArmorParts.Of(s, book))];

    /// <summary>Was einen Treffer an dieser Stelle aufhält: die Rüstung, die dort sitzt (<see cref="ArmorParts.GuardAt"/>).</summary>
    public static Entities.Guard GuardAt(IReadOnlyList<ItemStack> armor, ArmorBook? book, ArmorSpot spot, DamageType type) =>
        ArmorParts.GuardAt(ArmorParts.Of(armor[(int)ArmorParts.Zone(spot)], book), spot, type);

    /// <summary>Was die angezogene Rüstung ihren Träger kostet: Tempo, Zielen, Zeit am Verband und Hunger.</summary>
    public static Burden BurdenOf(IReadOnlyList<ItemStack> armor, ArmorBook? book = null)
    {
        var sum = default(Burden);
        foreach (var s in armor)
            if (!s.IsEmpty && ZoneOf(s.Id) is not null) sum += ArmorParts.PieceBurden(ArmorParts.Of(s, book));
        return sum;
    }

    /// <summary>So viel langsamer macht die angezogene Rüstung (0–1).</summary>
    public static float Load(IReadOnlyList<ItemStack> armor, ArmorBook? book = null) => (float)BurdenOf(armor, book).Walk;

    /// <summary>Die Zone eines Rüstungsstücks aus Teilen (zusammengebaut oder frühere Metallrüstung), sonst null.</summary>
    public static ArmorPiece? ZoneOf(ushort id) =>
        ArmorParts.AssembledZone(id) ?? (Metals.ArmorOf(id) is { Piece: not ArmorPiece.Boots } old ? old.Piece : null);

    /// <summary>Kleidung schützt nicht, sie wärmt nur (Fellmütze, Pelzmantel, Leinenhemd …).</summary>
    public static bool IsClothing(ArmorInfo a) => a.Protection == 0;

    /// <summary>
    /// Das Feld für dieses Teil, oder −1: Rüstung nach Kopf, Körper, Beine; Kleidung ab <see cref="ClothingFirst"/>. Metallstiefel gibt es
    /// in Vintage Story nicht, sie haben kein Feld.
    /// </summary>
    public static int SlotOf(ushort id) => id == ItemIds.Headlamp ? World.Outfit.HeadlampSlot
        : ArmorParts.AssembledZone(id) is { } assembled ? (int)assembled
        : Garments.NewSlot(id) is { } garment ? garment
        : ItemRegistry.Armor(id) is not { } a ? -1
        : Metals.ArmorOf(id) is null ? ClothingFirst + (int)a.Piece
        : a.Piece == ArmorPiece.Boots ? -1 : (int)a.Piece;

    /// <summary>Gehört das Teil in dieses Feld?</summary>
    public static bool Fits(int slot, ushort id) => SlotOf(id) is var s && s >= 0 && s == slot;

    /// <summary>Name des Felds im Inventar.</summary>
    public static string SlotName(int slot) => slot switch
    {
        0 => "Kopf",
        1 => "Körper",
        2 => "Beine",
        3 => "Kopf",
        4 => "Oberkörper",
        5 => "Beine",
        World.Outfit.HeadlampSlot => "Stirn",
        Garments.HandsSlot => "Hände",
        Garments.CoatSlot => "Mantel",
        Garments.ShoulderSlot => "Schulter",
        Garments.FaceSlot => "Gesicht",
        Content.DecoJewels.NeckSlot => "Hals",
        Content.DecoJewels.WristSlot => "Handgelenk",
        Content.Wardrobe.WaistSlot => "Gürtel",
        Content.Wardrobe.EmblemSlot => "Anstecker",
        _ => "Füße",
    };

    /// <summary>
    /// Alte Spielstände: ein Teil aus den früheren vier Feldern an sein neues Feld; Metallstiefel werden zu ihren zwei Blechen
    /// (<see cref="OldBootsRefund"/>).
    /// </summary>
    public static bool IsOldMetalBoots(ushort id) => Metals.ArmorOf(id) is { Piece: ArmorPiece.Boots };

    /// <summary>
    /// Rüstungs-Baukasten: die früheren Metallrüstungen aus einem Stück (und die Stiefel). Es gibt sie nur noch in alten Spielständen;
    /// Helm, Brustpanzer und Beinschienen lassen sich weiter tragen (<see cref="ArmorParts.Legacy"/>).
    /// </summary>
    public static bool IsOldMetalArmor(ushort id) => Metals.ArmorOf(id) is not null;

    /// <summary>Was Metallstiefel aus alten Spielständen zurückgeben: die zwei Bleche ihres Rezepts.</summary>
    public static ItemStack OldBootsRefund(ushort id) => Metals.ArmorOf(id) is { } a ? new ItemStack(Forging.Plate(a.Metal), 2) : ItemStack.Empty;
}

/// <summary>Grobe Sorten von Gegenständen: für Reiter im Lagerbuch und Einlager-Regeln von Truhen.</summary>
public enum ItemCategory : byte
{
    All = 0,
    Raw = 1,       // Erze, Metall, Ton, Holzkohle, Rohstoffe
    Food = 2,
    Building = 3,  // Blöcke zum Bauen
    Gear = 4,      // Werkzeuge, Waffen, Rüstungen, Gussformen
    Farming = 5,   // Samen, Dünger, Pflanzen
    Single = 6,    // nur eine bestimmte Sorte (Truhen-Regel)
    Liquid = 7,    // in Fässern und Tanks am Lager, in Litern; keine Truhen-Regel (Content/Pipeline)
}

public static class ItemCategories
{
    public static readonly ItemCategory[] Tabs = [ItemCategory.All, ItemCategory.Raw, ItemCategory.Food, ItemCategory.Building, ItemCategory.Gear, ItemCategory.Farming];

    /// <summary>Die Reiter am Lager: dazu die Flüssigkeiten.</summary>
    public static readonly ItemCategory[] StorageTabs = [.. Tabs, ItemCategory.Liquid];

    public static string Name(ItemCategory c) => c switch
    {
        ItemCategory.All => "Alles",
        ItemCategory.Raw => "Rohstoffe und Metall",
        ItemCategory.Food => "Essen",
        ItemCategory.Building => "Bauen",
        ItemCategory.Gear => "Werkzeug und Rüstung",
        ItemCategory.Farming => "Acker und Pflanzen",
        ItemCategory.Liquid => "Flüssigkeiten in Fässern und Tanks",
        _ => "Nur eine Sorte",
    };

    public static string ShortName(ItemCategory c) => c switch
    {
        ItemCategory.All => "Alles",
        ItemCategory.Raw => "Rohstoffe",
        ItemCategory.Food => "Essen",
        ItemCategory.Building => "Bauen",
        ItemCategory.Gear => "Werkzeug",
        ItemCategory.Farming => "Acker",
        ItemCategory.Liquid => "Flüssiges",
        _ => "Sorte",
    };

    public static ItemCategory Of(ushort id)
    {
        if (!ItemRegistry.Exists(id)) return ItemCategory.Raw;
        if (Barrels.IsLiquid(id)) return ItemCategory.Liquid;
        var def = ItemRegistry.Get(id);
        if (def.Food is not null || Wrapping.Is(id)) return ItemCategory.Food;
        if (def.Tool is not null || def.Armor is not null || def.Shield is not null || def.Part is not null || Metals.MoldOf(id) is not null) return ItemCategory.Gear;
        if (Nutrients.IsFertilizer(id) || Farming.PlantedBy(id) is not null || id == ItemIds.Wheat || TreeSeeds.Is(id)) return ItemCategory.Farming;
        if (ItemRegistry.IsBlockId(id)) return BlockRegistry.Get(id).Material == BlockMaterial.Stone && BlockRegistry.Get(id).MinTier > 1
            ? ItemCategory.Raw : ItemCategory.Building;
        return ItemCategory.Raw;
    }

    /// <summary>Passt der Gegenstand zur Regel einer Truhe?</summary>
    public static bool Fits(ItemCategory rule, ushort ruleItem, ushort id) => rule switch
    {
        ItemCategory.All => true,
        ItemCategory.Single => id == ruleItem,
        _ => Of(id) == rule,
    };
}
