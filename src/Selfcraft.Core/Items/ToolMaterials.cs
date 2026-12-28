using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Was es aus einem Werkzeugmaterial gibt. Die Reihenfolge bestimmt Kennungen und Kacheln neuer Materialien: nur hinten anhängen.</summary>
public enum MaterialPart
{
    Ingot, Plate, Piece,
    Pickaxe, Axe, Shovel, Hoe, Knife, Sword, Hammer,                  // Reihenfolge wie MetalTool
    Helmet, Chest, Legs,                                               // wie ArmorPiece (Metallstiefel gibt es nicht mehr)
    Scythe, Tongs, Chisel,
    Hatchet, Mattock, BroadShovel, Karst, Cleaver, Longsword, Sledge, Sickle, HeavyTongs, HeavyChisel,
    Arrowhead, Arrow, Broadhead, Spear, Javelin, Bolt,
    Mace, BattleAxe, WarPick, Halberd, GreatAxe, Pike,                 // Reihenfolge wie ToolForms.WarForms
}

/// <summary>Wie ein Metall seine Werkzeuge formt: die Umrisse der Köpfe, Klingen und Griffe (Models.Smithed).</summary>
public enum ToolStyle
{
    /// <summary>Kupferzeit: flach, dick und rund, mit Schnur an den Stiel gebunden.</summary>
    Hammered,
    /// <summary>Bronzezeit: gegossen und geschwungen, mit Mittelrippe, Tülle und Zierringen.</summary>
    Cast,
    /// <summary>Eisenzeit: kantig geschmiedet, mit Bart, Keil und Hammernacken.</summary>
    Forged,
    /// <summary>Stahl: schlank und lang, mit Dornen, gebogenen Klingen und Stahlfedern am Stiel.</summary>
    Refined,
}

/// <summary>
/// Ein Werkzeugmaterial mit allem, worin sich seine Werkzeuge und Waffen von denen anderer Materialien unterscheiden. Ein neues
/// Material ist eine Zeile in <see cref="ToolMaterials.All"/> und ein Wert in <see cref="Metal"/>: Gegenstände, Amboss-Vorlagen,
/// Rezepte, Bilder und Körper entstehen daraus von selbst. Woher sein Barren kommt (Erz, Schmelzen), ist eigene Arbeit.
/// </summary>
public sealed record ToolMaterial
{
    public required Metal Metal { get; init; }

    /// <summary>Kürzel in den Gegenstandsnamen, ohne „_“.</summary>
    public required string Key { get; init; }

    public required string Name { get; init; }

    /// <summary>Welche Erze die Spitzhacke abbaut (Feuerstein ist 1).</summary>
    public required int Tier { get; init; }

    /// <summary>Abbautempo.</summary>
    /// <summary>Grundtempo (die Schere).</summary>
    public required float Speed { get; init; }

    /// <summary>Abbautempo je Werkzeugart wie in Vintage Story (itemtypes/tool, „miningspeed“).</summary>
    public required MiningSpeeds Mining { get; init; }

    /// <summary>Schaden eines Schwerts.</summary>
    public required float Damage { get; init; }


    /// <summary>
    /// Fester Schaden je Form (bei den vier alten Metallen nach Vintage Story, Bronze als Mittel der drei Bronzen dort); alles andere ergibt sich
    /// aus <see cref="ToolShapeValues.Share"/>.
    /// </summary>
    public IReadOnlyDictionary<MaterialPart, float> FixedDamage { get; init; } = new Dictionary<MaterialPart, float>();

    /// <summary>Haltbarkeit als Vielfaches von Kupfer; gilt für jede Form ohne eigenen Wert in <see cref="FixedDurability"/>.</summary>
    public required double Durability { get; init; }

    /// <summary>Feste Haltbarkeit je Grundform (bei den vier alten Metallen nach Vintage Story).</summary>
    public IReadOnlyDictionary<MaterialPart, int> FixedDurability { get; init; } = new Dictionary<MaterialPart, int>();

    public required (int R, int G, int B) Color { get; init; }

    public required ToolStyle Style { get; init; }

    public required double MeltPoint { get; init; }

    /// <summary>Kleinster Amboss, auf dem man es schmiedet.</summary>
    public required int AnvilTier { get; init; }

    /// <summary>Schaden und Stufe nur des Schwerts, wo sie vom Metall abweichen (Vintage Story: Silber und Gold schlagen mit 5,25 auf Stufe 5).</summary>
    public float? SwordDamage { get; init; }
    public int? SwordTier { get; init; }

    /// <summary>Schutz einer vollen Plattenrüstung und Treffer, die ein Teil aushält.</summary>
    public required float Protection { get; init; }

    public required int ArmorDurability { get; init; }

    public required Epoch Epoch { get; init; }

    /// <summary>Kann man daraus auch in Formen gießen (Barren und die sieben Werkzeuge)? Sonst nur schmieden.</summary>
    public bool Castable { get; init; }

    /// <summary>
    /// Erste Gegenstandsnummer des Blocks eines später hinzugekommenen Materials (die vier alten haben ihre verstreuten Nummern). Die Liste
    /// aller Gegenstände muss lückenlos bleiben: der nächste freie Block, nie mehr ändern, Spielstände merken sich die Nummern.
    /// </summary>
    public ushort FirstId { get; init; }

    /// <summary>
    /// Erste Nummer der Rezepte im Raster (Pfeile, Bolzen, Wurfspieß), wenn nicht <see cref="FirstId"/>: Materialien in der zweiten Reihe haben ihre
    /// Rezepte im Rezeptbereich des Kerns.
    /// </summary>
    public int FirstRecipe { get; init; }

    // Geschosse: ohne eigenen Wert ergibt er sich aus dem Schaden des Materials. Pfeile und Bolzen geben einen Zuschlag zum Schaden des
    // Bogens, Speer und Wurfspieß treffen mit ihrem eigenen
    public float? ArrowDamage { get; init; }
    public float? BroadheadDamage { get; init; }
    public float? BoltDamage { get; init; }
    public float? SpearThrow { get; init; }
    public float? JavelinThrow { get; init; }

    /// <summary>Wie oft ein Pfeil oder Bolzen beim Treffer eines Tiers und eines Blocks zerbricht.</summary>
    public (double Creature, double Block) ArrowBreak { get; init; } = (0.2, 0.07);

    public (double Creature, double Block) BroadheadBreak { get; init; } = (0.3, 0.12);

    private static float Half(float v) => (float)System.Math.Round(v * 2) / 2;

    public float ArrowShot => ArrowDamage ?? Half(Damage * 0.4f);
    public float BroadheadShot => BroadheadDamage ?? Half(Damage * 0.6f);
    public float BoltShot => BoltDamage ?? Half(Damage * 0.45f);
    public float SpearShot => SpearThrow ?? Half(Damage * 1.35f);
    public float JavelinShot => JavelinThrow ?? Half(Damage * 1f);
}

/// <summary>Grundwerte einer Werkzeugform. Die Werte eines Gegenstands entstehen aus Form mal Material.</summary>
/// <param name="Base">Haltbarkeit wie diese Grundform, mal <paramref name="Lasts"/>.</param>
/// <param name="Share">
/// Anteil am Schaden der Grundform <paramref name="Like"/> aus demselben Material; <paramref name="Damage"/> setzt stattdessen einen festen
/// Schaden, und <see cref="ToolMaterial.FixedDamage"/> geht vor.
/// </param>
/// <param name="Speed">Festes Tempo; ohne es gilt das Abbautempo des Materials für die Werkzeugart × <paramref name="Mul"/> + <paramref name="Extra"/>.</param>
/// <param name="Reach">Zuschlag beim Zielen und beim Stoß nach Fischen (<see cref="ToolInfo.ExtraReach"/>).</param>
public sealed record ToolShapeValues(ToolKind Kind, MaterialPart Base, double Lasts = 1, double Share = 0, float? Damage = null, float? Speed = null,
    float Mul = 1, float Extra = 0, float Reach = 0, bool Tiered = true, ToolForm Form = ToolForm.Standard,
    MaterialPart Like = MaterialPart.Sword)
{
    /// <summary>Wie man damit zuschlägt. Die Schadensstufe ist hier der Zuschlag auf die Stufe des Metalls; Zangen haben keine.</summary>
    public required Blow Blow { get; init; }
}

/// <summary>Abbautempo eines Metalls: Spitzhacke an Fels und Erz, Beil an Holz, Schaufel an Erde, Messer an Pflanzen, Beil an Laub.</summary>
public sealed record MiningSpeeds(float Pick, float Axe, float Shovel, float Knife, float Leaves)
{
    public float Of(ToolKind kind) => kind switch
    {
        ToolKind.Pickaxe => Pick,
        ToolKind.Axe => Axe,
        ToolKind.Shovel => Shovel,
        ToolKind.Knife => Knife,
        _ => throw new ArgumentException($"ohne Abbautempo: {kind}"),
    };
}

/// <summary>Die Materialtabelle, die Formentabelle und die Kennungen aller Gegenstände daraus.</summary>
public static class ToolMaterials
{
    private static Dictionary<MaterialPart, int> Wiki(int pickaxe, int axe, int shovel, int hoe, int knife, int sword, int hammer, int scythe,
        int tongs, int chisel, int spear, int javelin, int cleaver) => new()
    {
        [MaterialPart.Pickaxe] = pickaxe, [MaterialPart.Axe] = axe, [MaterialPart.Shovel] = shovel, [MaterialPart.Hoe] = hoe,
        [MaterialPart.Knife] = knife, [MaterialPart.Sword] = sword, [MaterialPart.Hammer] = hammer, [MaterialPart.Scythe] = scythe,
        [MaterialPart.Tongs] = tongs, [MaterialPart.Chisel] = chisel, [MaterialPart.Spear] = spear, [MaterialPart.Javelin] = javelin,
        [MaterialPart.Cleaver] = cleaver,
    };

    private static Dictionary<MaterialPart, float> Hits(float knife, float cleaver, float axe, float hammer, float pickaxe, float shovel, float hoe, float spear) => new()
    {
        [MaterialPart.Knife] = knife, [MaterialPart.Cleaver] = cleaver, [MaterialPart.Axe] = axe, [MaterialPart.Hammer] = hammer,
        [MaterialPart.Pickaxe] = pickaxe, [MaterialPart.Shovel] = shovel, [MaterialPart.Hoe] = hoe, [MaterialPart.Spear] = spear,
    };

    /// <summary>
    /// Alle Werkzeugmaterialien. Die ersten vier haben ihre alten Kennungen; ihre Haltbarkeit stammt aus dem Vintage-Story-Wiki, der Stahlmeißel aus dem Spiel (Stahlzange,
    /// Speere und alle Geschosswerte vorläufig von Claude). Weitere nur hinten anhängen. Die Kupferzeile ist zugleich der
    /// Grundwert der Formen.
    /// </summary>
    public static readonly IReadOnlyList<ToolMaterial> All =
    [
        new()
        {
            Metal = Metal.Copper, Key = "copper", Name = "Kupfer", Tier = 2, Speed = 3.2f, Damage = 3.75f, Durability = 1,
            FixedDamage = Hits(1.5f, 1.25f, 2, 1.25f, 1.25f, 1.25f, 1.25f, 2.75f),
            FixedDurability = Wiki(300, 250, 400, 200, 300, 250, 500, 450, 500, 600, 140, 60, 200),
            Color = (170, 110, 74), Style = ToolStyle.Hammered, MeltPoint = 1084, AnvilTier = Anvils.Copper, Protection = 0.9f, ArmorDurability = 120,
            Epoch = Epoch.Copper, Castable = true,
            Mining = new(4, 5.2f, 4, 1.5f, 2.4f),
            ArrowDamage = 0, BroadheadDamage = 1, SpearThrow = 5, JavelinThrow = 3.75f, ArrowBreak = (0.15, 0.08), BroadheadBreak = (0.35, 0.13),
        },
        new()
        {
            Metal = Metal.Bronze, Key = "bronze", Name = "Bronze", Tier = 3, Speed = 4f, Damage = 4.5f, Durability = 1.5,
            FixedDamage = Hits(2.5f, 1.75f, 2.75f, 1.75f, 1.75f, 1.75f, 1.75f, 3.75f),
            FixedDurability = Wiki(450, 400, 600, 280, 450, 450, 750, 600, 1000, 1000, 220, 90, 350),
            Color = (164, 129, 72), Style = ToolStyle.Cast, MeltPoint = 950, AnvilTier = Anvils.Copper, Protection = 0.94f, ArmorDurability = 208,
            Epoch = Epoch.Bronze, Castable = true,
            Mining = new(6, 6.3f, 5.4f, 1.8f, 3),
            ArrowDamage = 1, BroadheadDamage = 2, SpearThrow = 6, JavelinThrow = 4.5f, ArrowBreak = (0.125, 0.07), BroadheadBreak = (0.3, 0.12),
        },
        new()
        {
            Metal = Metal.Iron, Key = "iron", Name = "Eisen", Tier = 4, Speed = 5f, Damage = 5f, Durability = 3,
            FixedDamage = Hits(3.5f, 2.5f, 3, 2.25f, 2.25f, 2.25f, 2.25f, 4.2f),
            FixedDurability = Wiki(1000, 900, 1200, 500, 900, 850, 1800, 1350, 2500, 2000, 400, 170, 800),
            Color = (124, 124, 125), Style = ToolStyle.Forged, MeltPoint = 1538, AnvilTier = Anvils.Bronze, Protection = 0.96f, ArmorDurability = 336,
            Epoch = Epoch.Iron,
            Mining = new(7.5f, 8.4f, 6, 2, 3.2f),
            ArrowDamage = 2, BroadheadDamage = 3, BoltDamage = 2.25f, SpearThrow = 6.8f, JavelinThrow = 5, ArrowBreak = (0.1, 0.05),
            BroadheadBreak = (0.25, 0.1),
        },
        new()
        {
            Metal = Metal.Steel, Key = "steel", Name = "Stahl", Tier = 5, Speed = 6.5f, Damage = 5.25f, Durability = 7.5,
            FixedDamage = Hits(4, 2.75f, 4, 2.5f, 2.5f, 2.5f, 2.5f, 4.4f),
            FixedDurability = Wiki(2500, 1800, 3000, 1250, 2250, 2125, 4500, 3400, 5000, 6000, 700, 360, 2000),
            Color = (164, 165, 167), Style = ToolStyle.Refined, MeltPoint = 1450, AnvilTier = Anvils.Iron, Protection = 0.97f, ArmorDurability = 600,
            Epoch = Epoch.Industry,
            Mining = new(9, 11, 7, 2.4f, 4),
            ArrowDamage = 2.5f, BroadheadDamage = 3.5f, BoltDamage = 3, SpearThrow = 7, JavelinThrow = 5.4f, ArrowBreak = (0.07, 0.03),
            BroadheadBreak = (0.18, 0.08),
        },
        // Paket Erze (Content/Ores), Haltbarkeiten wie in Vintage Story, Tempo und Schaden auf unsere Stufen umgerechnet
        new()
        {
            Metal = Metal.Silver, Key = "silver", Name = "Silber", Tier = 2, Speed = 3.6f, Damage = 4, Durability = 0.55,
            SwordDamage = 5.25f, SwordTier = 5,
            FixedDamage = Hits(2.5f, 1.5f, 2.5f, 1.5f, 1.75f, 1.5f, 1.5f, 3),
            FixedDurability = Wiki(175, 125, 200, 90, 175, 2125, 250, 187, 400, 200, 120, 45, 80),
            Color = (198, 202, 208), Style = ToolStyle.Cast, MeltPoint = 961, AnvilTier = Anvils.Copper, Protection = 0.86f, ArmorDurability = 90,
            Epoch = Epoch.Copper, Castable = true, FirstId = 1451,
            Mining = new(5, 4.5f, 5.4f, 1.6f, 3),
            ArrowDamage = 1, BroadheadDamage = 2, SpearThrow = 5.5f, JavelinThrow = 4, ArrowBreak = (0.15, 0.09), BroadheadBreak = (0.38, 0.14),
        },
        new()
        {
            Metal = Metal.Gold, Key = "gold", Name = "Gold", Tier = 2, Speed = 3.6f, Damage = 4, Durability = 0.5,
            SwordDamage = 5.25f, SwordTier = 5,
            FixedDamage = Hits(2.5f, 1.5f, 2.5f, 1.5f, 1.75f, 1.5f, 1.5f, 3),
            FixedDurability = Wiki(150, 125, 200, 90, 150, 2125, 250, 90, 300, 150, 100, 40, 75),
            Color = (222, 180, 84), Style = ToolStyle.Cast, MeltPoint = GlazingItems.GoldMelts, AnvilTier = Anvils.Copper, Protection = 0.85f, ArmorDurability = 80,
            Epoch = Epoch.Copper, Castable = true, FirstId = 1489, // der Barren ist der alte Goldbarren (ItemIds.GoldIngot)
            Mining = new(5, 4.5f, 5.4f, 1.6f, 3),
            ArrowDamage = 1, BroadheadDamage = 2, SpearThrow = 5.5f, JavelinThrow = 4, ArrowBreak = (0.15, 0.1), BroadheadBreak = (0.4, 0.15),
        },
        new()
        {
            Metal = Metal.BlackBronze, Key = "blackbronze", Name = "Schwarzbronze", Tier = 3, Speed = 4.4f, Damage = 4.75f, Durability = 1.8,
            FixedDamage = Hits(3, 2, 3, 2, 2, 2, 2, 4),
            FixedDurability = Wiki(550, 600, 700, 330, 550, 600, 1100, 900, 1400, 1400, 300, 110, 450),
            Color = (108, 86, 74), Style = ToolStyle.Cast, MeltPoint = 1020, AnvilTier = Anvils.Copper, Protection = 0.95f, ArmorDurability = 250,
            Epoch = Epoch.Bronze, Castable = true, FirstId = 1527,
            Mining = new(6.5f, 6.6f, 5.5f, 1.9f, 3.1f),
            ArrowDamage = 1.5f, BroadheadDamage = 2.5f, SpearThrow = 6.5f, JavelinThrow = 4.75f, ArrowBreak = (0.1, 0.07), BroadheadBreak = (0.3, 0.12),
        },
        new()
        {
            Metal = Metal.MeteoricIron, Key = "meteoriciron", Name = "Meteoreisen", Tier = 4, Speed = 5.4f, Damage = 5.25f, Durability = 3.6,
            FixedDamage = Hits(3.75f, 2.6f, 3.5f, 2.35f, 2.5f, 2.35f, 2.3f, 4.3f),
            FixedDurability = Wiki(1300, 1200, 1400, 600, 1200, 1100, 2100, 1800, 3500, 2800, 450, 180, 950),
            Color = (112, 116, 130), Style = ToolStyle.Forged, MeltPoint = 1476, AnvilTier = Anvils.Iron, Protection = 0.965f, ArmorDurability = 400,
            Epoch = Epoch.Iron, FirstId = 1565,
            Mining = new(8, 9.6f, 6.5f, 2.2f, 3.6f),
            ArrowDamage = 2.25f, BroadheadDamage = 3.25f, SpearThrow = 6.9f, JavelinThrow = 5.2f, ArrowBreak = (0.1, 0.04), BroadheadBreak = (0.22, 0.09),
        },
        // Wismutbronze wie in Vintage Story: Haltbarkeit, Tempo und Schaden aus den Werkzeugdateien, Rüstung und Meißel ebenso; Wurfspieß (den es dort
        // nicht gibt), Zange und Grundtempo der Schere vorläufig (Claude)
        new()
        {
            Metal = Metal.BismuthBronze, Key = "bismuthbronze", Name = "Wismutbronze", Tier = 3, Speed = 3.8f, Damage = 4.25f, Durability = 1.65,
            FixedDamage = Hits(2, 1.5f, 2.5f, 1.5f, 1.5f, 1.5f, 1.5f, 3.25f),
            FixedDurability = Wiki(500, 500, 650, 300, 500, 530, 900, 750, 1200, 1200, 260, 105, 400),
            Color = (156, 146, 112), Style = ToolStyle.Cast, MeltPoint = 850, AnvilTier = Anvils.Copper, Protection = 0.94f, ArmorDurability = 187,
            Epoch = Epoch.Bronze, Castable = true, FirstId = ItemIds.BismuthBronzeFrom, FirstRecipe = 14300,
            Mining = new(5.5f, 5.8f, 5, 1.7f, 2.6f),
            ArrowDamage = 1, BroadheadDamage = 2, SpearThrow = 5.75f, JavelinThrow = 4.25f, ArrowBreak = (0.125, 0.07), BroadheadBreak = (0.3, 0.12),
        },
    ];

    /// <summary>So viele Materialien haben die alten, verstreuten Kennungen (Kupfer, Bronze, Eisen, Stahl).</summary>
    public const int ClassicCount = 4;

    /// <summary>Später angehängte Materialien: alle ihre Gegenstände stehen als ein Block ab <see cref="ToolMaterial.FirstId"/>.</summary>
    public static readonly IReadOnlyList<ToolMaterial> Added = All.Skip(ClassicCount).ToList();

    /// <summary>Die vier alten Metalle.</summary>
    public static readonly Metal[] Classic = All.Take(ClassicCount).Select(m => m.Metal).ToArray();

    /// <summary>
    /// Die Formentabelle: alles, was Werkzeug oder Stoßwaffe ist. Anteile der Grundwerkzeuge wie beim Eisen in Vintage Story; sie gelten nur für
    /// Materialien ohne festen Schaden. Die Kriegswaffen stehen zum Schwert, die zweiten Formen zu ihrem Werkzeug, wie sie es immer taten.
    /// </summary>
    public static readonly IReadOnlyDictionary<MaterialPart, ToolShapeValues> Shapes = new Dictionary<MaterialPart, ToolShapeValues>
    {
        [MaterialPart.Pickaxe] = new(ToolKind.Pickaxe, MaterialPart.Pickaxe, Share: 0.45) { Blow = new(1, 1.5, 0.5, 0.27) },
        [MaterialPart.Axe] = new(ToolKind.Axe, MaterialPart.Axe, Share: 0.6) { Blow = new(0, 2, 0.69, 0.45) },
        [MaterialPart.Shovel] = new(ToolKind.Shovel, MaterialPart.Shovel, Share: 0.45) { Blow = new(0, 1.5, 1, 0.5) },
        [MaterialPart.Hoe] = new(ToolKind.Hoe, MaterialPart.Hoe, Share: 0.45, Speed: 1) { Blow = new(0, 1.5, 0.8, 0.4) },
        [MaterialPart.Knife] = new(ToolKind.Knife, MaterialPart.Knife, Share: 0.7) { Blow = new(0, 1.5, 0.95, 0.27) },
        [MaterialPart.Sword] = new(ToolKind.Sword, MaterialPart.Sword, Share: 1, Speed: 1) { Blow = new(0, 2.5, 0.77, 0.27) },
        [MaterialPart.Hammer] = new(ToolKind.Hammer, MaterialPart.Hammer, Share: 0.45, Speed: 1) { Blow = new(1, 1.5, 0.75, 0.44) },
        // Sense, Meißel und Zange sind keine Waffen: Sie treffen wie die Faust
        [MaterialPart.Scythe] = new(ToolKind.Scythe, MaterialPart.Scythe, Damage: ItemRegistry.FistDamage, Speed: 2) { Blow = new(0, 1.5, 0.8, 0.4) },
        [MaterialPart.Tongs] = new(ToolKind.Tongs, MaterialPart.Tongs, Damage: ItemRegistry.FistDamage, Speed: 1, Tiered: false) { Blow = Blow.Fist },
        [MaterialPart.Chisel] = new(ToolKind.Chisel, MaterialPart.Chisel, Damage: ItemRegistry.FistDamage, Speed: 1) { Blow = new(0, 1.5, 0.6, 0.3) },
        // die zweiten Formen (Werkzeug-Varianten)
        [MaterialPart.Hatchet] = new(ToolKind.Axe, MaterialPart.Axe, 0.8, 0.55 / 0.7, Extra: 1, Form: ToolForm.Hatchet, Like: MaterialPart.Axe)
            { Blow = new(0, 2, 0.6, 0.39) },
        [MaterialPart.Mattock] = new(ToolKind.Pickaxe, MaterialPart.Pickaxe, 1.5, 0.65 / 0.55, Mul: 0.75f, Form: ToolForm.Mattock, Like: MaterialPart.Pickaxe)
            { Blow = new(1, 1.5, 0.6, 0.32) },
        [MaterialPart.BroadShovel] = new(ToolKind.Shovel, MaterialPart.Shovel, 1.25, 0.45 / 0.4, Mul: 0.7f, Form: ToolForm.BroadShovel, Like: MaterialPart.Shovel)
            { Blow = new(0, 1.5, 1.1, 0.55) },
        [MaterialPart.Karst] = new(ToolKind.Hoe, MaterialPart.Hoe, 1.25, 1, Speed: 1, Form: ToolForm.Karst, Like: MaterialPart.Hoe) { Blow = new(0, 1.5, 0.8, 0.4) },
        [MaterialPart.Cleaver] = new(ToolKind.Knife, MaterialPart.Knife, 0.8, 0.5, Form: ToolForm.Cleaver) { Blow = new(0, 1.5, 0.83, 0.5) },
        [MaterialPart.Longsword] = new(ToolKind.Sword, MaterialPart.Sword, 0.9, 1.3, Speed: 1, Reach: 0.75f, Form: ToolForm.Longsword) { Blow = new(0, 3.25, 1.1, 0.45) },
        [MaterialPart.Sledge] = new(ToolKind.Hammer, MaterialPart.Hammer, 1.3, 1.5, Speed: 1, Form: ToolForm.Sledge, Like: MaterialPart.Hammer) { Blow = new(2, 2, 1.1, 0.6) },
        [MaterialPart.Sickle] = new(ToolKind.Scythe, MaterialPart.Scythe, 0.7, Damage: ItemRegistry.FistDamage, Speed: 2, Form: ToolForm.Sickle) { Blow = new(0, 1.5, 0.8, 0.4) },
        [MaterialPart.HeavyTongs] = new(ToolKind.Tongs, MaterialPart.Tongs, 3, Damage: ItemRegistry.FistDamage, Speed: 1, Tiered: false, Form: ToolForm.Heavy) { Blow = Blow.Fist },
        [MaterialPart.HeavyChisel] = new(ToolKind.Chisel, MaterialPart.Chisel, 2, Damage: ItemRegistry.FistDamage, Speed: 1, Form: ToolForm.Heavy) { Blow = new(0, 1.5, 0.6, 0.3) },
        // Stoßwaffen
        [MaterialPart.Spear] = new(ToolKind.Spear, MaterialPart.Spear, Share: 0.84, Speed: 1, Reach: 1) { Blow = new(1, 3.5, 0.95, 0.23) },
        [MaterialPart.Javelin] = new(ToolKind.Spear, MaterialPart.Javelin, Share: 0.5, Speed: 1, Reach: 0.5f, Like: MaterialPart.Spear) { Blow = new(1, 3, 0.85, 0.22) },
        // Kriegswaffen: einhändig
        [MaterialPart.Mace] = new(ToolKind.Sword, MaterialPart.Sword, 1.3, 0.9, Speed: 1, Form: ToolForm.Mace) { Blow = new(2, 2.5, 0.9, 0.4) },
        [MaterialPart.BattleAxe] = new(ToolKind.Sword, MaterialPart.Sword, 1.1, 1.15, Speed: 1, Form: ToolForm.BattleAxe) { Blow = new(1, 2.5, 0.95, 0.42) },
        [MaterialPart.WarPick] = new(ToolKind.Sword, MaterialPart.Sword, 1, 0.8, Speed: 1, Form: ToolForm.WarPick) { Blow = new(4, 2.5, 0.9, 0.42) },
        // Kriegswaffen: zweihändig
        [MaterialPart.Halberd] = new(ToolKind.Spear, MaterialPart.Sword, 1.2, 1.5, Speed: 1, Reach: 1.25f, Form: ToolForm.Halberd) { Blow = new(1, 3.75, 1.35, 0.65) },
        [MaterialPart.GreatAxe] = new(ToolKind.Sword, MaterialPart.Sword, 1.2, 1.8, Speed: 1, Reach: 0.5f, Form: ToolForm.GreatAxe) { Blow = new(1, 3, 1.4, 0.68) },
        [MaterialPart.Pike] = new(ToolKind.Spear, MaterialPart.Sword, 1, 1.1, Speed: 1, Reach: 2, Form: ToolForm.Pike) { Blow = new(2, 4.5, 1.15, 0.45) },
    };

    // ---------------- Werte: Form mal Material ----------------

    public static ToolMaterial? Find(Metal m)
    {
        foreach (var material in All)
            if (material.Metal == m) return material;
        return null;
    }

    public static ToolMaterial Get(Metal m) => Find(m) ?? throw new ArgumentException($"kein Werkzeugmaterial: {m}");

    /// <summary>Haltbarkeit einer Grundform aus diesem Material.</summary>
    public static int DurabilityOf(ToolMaterial m, MaterialPart source) =>
        m.FixedDurability.TryGetValue(source, out int value) ? value
        : (int)System.Math.Round(All[0].FixedDurability[source] * m.Durability);

    /// <summary>Schaden je Schlag, auf Zwanzigstel gerundet, damit im Infofeld steht, was gilt; 0, wenn der Teil kein Werkzeug ist.</summary>
    public static float DamageOf(ToolMaterial m, MaterialPart part) => part == MaterialPart.Sword ? m.SwordDamage ?? m.Damage
        : m.FixedDamage.TryGetValue(part, out float set) ? set
        : !Shapes.TryGetValue(part, out var s) ? 0
        : s.Damage ?? (float)(System.Math.Round((s.Like == MaterialPart.Sword ? m.Damage : DamageOf(m, s.Like)) * s.Share * 20) / 20);

    /// <summary>Werkzeugwerte aus Form und Material; null, wenn der Teil kein Werkzeug ist.</summary>
    public static ToolInfo? ToolOf(ToolMaterial m, MaterialPart part)
    {
        if (!Shapes.TryGetValue(part, out var s)) return null;
        float speed = s.Speed ?? m.Mining.Of(s.Kind) * s.Mul + s.Extra;
        int lasts = m.FixedDurability.TryGetValue(part, out int own) ? own : (int)System.Math.Round(DurabilityOf(m, s.Base) * s.Lasts);
        int tier = part == MaterialPart.Sword ? m.SwordTier ?? m.Tier : m.Tier;
        return new ToolInfo(s.Kind, speed, lasts, DamageOf(m, part), s.Reach, s.Tiered ? tier : 1, s.Form)
        {
            LeafSpeed = s.Kind == ToolKind.Axe ? m.Mining.Leaves : 0,
            Blow = s.Tiered ? s.Blow with { Level = tier + s.Blow.Level } : s.Blow,
        };
    }

    // ---------------- Namen ----------------

    private static (string Key, string Word) Words(MaterialPart part) => part switch
    {
        MaterialPart.Ingot => ("ingot", "barren"),
        MaterialPart.Plate => ("plate", "blech"),
        MaterialPart.Piece => ("work_piece", "Schmiedestück aus "),
        MaterialPart.Pickaxe => ("pickaxe", "spitzhacke"),
        MaterialPart.Axe => ("axe", "beil"),
        MaterialPart.Shovel => ("shovel", "schaufel"),
        MaterialPart.Hoe => ("hoe", "hacke"),
        MaterialPart.Knife => ("knife", "messer"),
        MaterialPart.Sword => ("sword", "schwert"),
        MaterialPart.Hammer => ("hammer", "hammer"),
        MaterialPart.Helmet => ("helmet", "helm"),
        MaterialPart.Chest => ("chest", "brustpanzer"),
        MaterialPart.Legs => ("legs", "beinschienen"),
        MaterialPart.Scythe => ("scythe", "sense"),
        MaterialPart.Tongs => ("tongs", "zange"),
        MaterialPart.Chisel => ("chisel", "meißel"),
        MaterialPart.Hatchet => ("hatchet", "handbeil"),
        MaterialPart.Mattock => ("mattock", "keilhaue"),
        MaterialPart.BroadShovel => ("broad_shovel", "breitschaufel"),
        MaterialPart.Karst => ("karst", "karst"),
        MaterialPart.Cleaver => ("cleaver", "hackmesser"),
        MaterialPart.Longsword => ("longsword", "langschwert"),
        MaterialPart.Sledge => ("sledge", "vorschlaghammer"),
        MaterialPart.Sickle => ("sickle", "sichel"),
        MaterialPart.HeavyTongs => ("heavy_tongs", "zange"),
        MaterialPart.HeavyChisel => ("heavy_chisel", "meißel"),
        MaterialPart.Arrowhead => ("arrowhead", "pfeilspitze"),
        MaterialPart.Arrow => ("arrow", "pfeil"),
        MaterialPart.Broadhead => ("broadhead", "-Jagdpfeil"),
        MaterialPart.Spear => ("spear", "speer"),
        MaterialPart.Javelin => ("javelin", "wurfspieß"),
        MaterialPart.Mace => ("mace", "streitkolben"),
        MaterialPart.BattleAxe => ("battle_axe", "streitaxt"),
        MaterialPart.WarPick => ("war_pick", "-Rabenschnabel"),
        MaterialPart.Halberd => ("halberd", "hellebarde"),
        MaterialPart.GreatAxe => ("great_axe", "-Zweihandaxt"),
        MaterialPart.Pike => ("pike", "pike"),
        _ => ("bolt", "bolzen"),
    };

    public static string KeyOf(ToolMaterial m, MaterialPart part) => $"{m.Key}_{Words(part).Key}";

    public static string NameOf(ToolMaterial m, MaterialPart part) => part switch
    {
        MaterialPart.Piece => Words(part).Word + m.Name,
        MaterialPart.HeavyTongs => $"Schwere {m.Name}{Words(part).Word}",
        MaterialPart.HeavyChisel => $"Schwerer {m.Name}{Words(part).Word}",
        _ => m.Name + Words(part).Word,
    };

    // ---------------- Kennungen ----------------

    private static readonly Dictionary<(Metal, MaterialPart), ushort> Ids = BuildIds();

    private static readonly Dictionary<ushort, (Metal, MaterialPart)> Parts = Ids.ToDictionary(p => p.Value, p => p.Key);

    /// <summary>Gegenstand aus diesem Material, oder 0, wenn es ihn nicht gibt.</summary>
    public static ushort Id(Metal m, MaterialPart part) => Ids.GetValueOrDefault((m, part));

    /// <summary>Material und Teil eines Gegenstands, oder null.</summary>
    public static (Metal Metal, MaterialPart Part)? Of(ushort id) => Parts.TryGetValue(id, out var v) ? v : null;

    private static Dictionary<(Metal, MaterialPart), ushort> BuildIds()
    {
        var ids = new Dictionary<(Metal, MaterialPart), ushort>();
        ushort[] plates = [ItemIds.CopperPlate, ItemIds.BronzePlate, ItemIds.IronPlate, ItemIds.SteelPlate];
        for (int i = 0; i < ClassicCount; i++)
        {
            var m = All[i].Metal;
            int forms = i * ToolForms.MetalForms.Length;
            void Put(MaterialPart part, int id) => ids[(m, part)] = (ushort)id;
            Put(MaterialPart.Ingot, ItemIds.CopperIngot + (int)m);
            Put(MaterialPart.Plate, plates[i]);
            Put(MaterialPart.Piece, ItemIds.SmithPiece0 + i);
            for (int t = 0; t < Metals.ToolCount; t++) Put(MaterialPart.Pickaxe + t, ItemIds.MetalTool0 + i * Metals.ToolCount + t);
            for (int p = 0; p < 3; p++) Put(MaterialPart.Helmet + p, ItemIds.Armor0 + i * Metals.ArmorCount + p);
            Put(MaterialPart.Scythe, ItemIds.Scythe0 + i);
            Put(MaterialPart.Tongs, m == Metal.Steel ? ItemIds.SteelTongs : ItemIds.Tongs0 + i);
            Put(MaterialPart.Chisel, m == Metal.Steel ? ItemIds.SteelChisel : ItemIds.Chisel0 + i);
            for (int f = 0; f < ToolForms.MetalForms.Length; f++)
                Put(MaterialPart.Hatchet + f, ItemIds.FormTool0 + forms + f);
            Put(MaterialPart.HeavyTongs, ItemIds.HeavyTongs0 + i);
            Put(MaterialPart.HeavyChisel, ItemIds.HeavyChisel0 + i);
            Put(MaterialPart.Arrowhead, ItemIds.CopperArrowhead + i);
            Put(MaterialPart.Arrow, ItemIds.CopperArrow + i);
            Put(MaterialPart.Broadhead, ItemIds.CopperBroadhead + i);
            Put(MaterialPart.Spear, ItemIds.CopperSpear + i);
            Put(MaterialPart.Javelin, ItemIds.CopperJavelin + i);
            for (int w = 0; w < ToolForms.WarForms.Length; w++)
                Put(MaterialPart.Mace + w, ItemIds.WarWeapon0 + i * ToolForms.WarForms.Length + w);
        }
        ids[(Metal.Iron, MaterialPart.Bolt)] = ItemIds.IronBolt;
        ids[(Metal.Steel, MaterialPart.Bolt)] = ItemIds.SteelBolt;

        // Neue Materialien: jedes bekommt alle Teile in seinem Block. Ein später erfundener Teil braucht für die alten Blöcke eigene
        // Nummern am Ende, sonst stoßen sie an den nächsten Block.
        foreach (var m in Added)
        {
            if (m.FirstId < ItemIds.MaterialsFrom) throw new InvalidOperationException($"{m.Name}: erste Kennung ab {ItemIds.MaterialsFrom}");
            foreach (var part in Enum.GetValues<MaterialPart>())
                if (!Lacks(m, part)) ids[(m.Metal, part)] = (ushort)(m.FirstId + (int)part);
        }
        ids[(Metal.Gold, MaterialPart.Ingot)] = ItemIds.GoldIngot; // den Barren gibt es schon, und Gold kommt so in Schmiede und Gussform
        return ids;
    }

    /// <summary>
    /// Rüstung gibt es aus später hinzugekommenen Materialien nicht: Der Rüstungs-Baukasten kennt nur die vier alten Metalle (ArmorParts). Ihre
    /// Nummern im Block bleiben frei.
    /// </summary>
    private static bool IsArmorPart(MaterialPart part) => part is >= MaterialPart.Helmet and <= MaterialPart.Legs;

    /// <summary>Was es aus einem später hinzugekommenen Material nicht gibt: Rüstung, und Bolzen nur, wo ein Schaden dafür steht (wie bei Kupfer und Bronze).</summary>
    private static bool Lacks(ToolMaterial m, MaterialPart part) => IsArmorPart(part) || part == MaterialPart.Bolt && m.BoltDamage is null;

    // ---------------- Kacheln neuer Materialien ----------------

    /// <summary>So viele Teile hat ein Material; so lang ist sein Nummernblock.</summary>
    public const int PartCount = (int)MaterialPart.Pike + 1;

    /// <summary>Je neuem Material: eine Kachel je Teil, dazu Fläche und Schneide für die Körper.</summary>
    public const int TilesPerMaterial = PartCount + 2;

    public static int AddedTiles => Added.Count * TilesPerMaterial;

    private static int IndexOf(Metal m)
    {
        for (int i = 0; i < All.Count; i++)
            if (All[i].Metal == m) return i;
        return -1;
    }

    /// <summary>Kachel eines Teils aus einem neuen Material.</summary>
    private static int AddedTile(Metal m, int offset) => BlockRegistry.TileMaterials0 + (IndexOf(m) - ClassicCount) * TilesPerMaterial + offset;

    /// <summary>Kachel der geschliffenen Fläche dieses Materials an den Werkzeugkörpern.</summary>
    public static int SurfaceTile(Metal m) => IndexOf(m) < ClassicCount ? BlockRegistry.TileToolMetal0 + IndexOf(m) : AddedTile(m, PartCount);

    /// <summary>Kachel der helleren Schneiden und Spitzen.</summary>
    public static int EdgeTile(Metal m) => IndexOf(m) < ClassicCount ? BlockRegistry.TileToolEdge0 + 2 + IndexOf(m) : AddedTile(m, PartCount + 1);

    /// <summary>Was eine Kachel ab <see cref="BlockRegistry.TileMaterials0"/> zeigt: Material und Teil; Teil null bei Fläche und Schneide.</summary>
    public static (ToolMaterial Material, MaterialPart? Part, bool Edge) TileContent(int tile)
    {
        int i = tile - BlockRegistry.TileMaterials0, offset = i % TilesPerMaterial;
        return (Added[i / TilesPerMaterial], offset < PartCount ? (MaterialPart)offset : null, offset == PartCount + 1);
    }

    // ---------------- Gegenstände neuer Materialien ----------------

    /// <summary>Alle Gegenstände der neuen Materialien in der ersten Reihe.</summary>
    internal static IEnumerable<ItemDef> AddedDefs() => Defs(Added.Where(m => m.FirstId < ItemIds.SecondRowFrom));

    /// <summary>Alle Gegenstände der neuen Materialien, deren Block in der zweiten Reihe liegt (Kernbereich ab <see cref="ItemIds.BismuthBronzeFrom"/>).</summary>
    internal static IEnumerable<ItemDef> SecondRowDefs() => Defs(Added.Where(m => m.FirstId >= ItemIds.SecondRowFrom));

    private static IEnumerable<ItemDef> Defs(IEnumerable<ToolMaterial> materials)
    {
        foreach (var m in materials)
        foreach (var part in Enum.GetValues<MaterialPart>())
        {
            if (Lacks(m, part) || m.Metal == Metal.Gold && part == MaterialPart.Ingot) continue;
            yield return new ItemDef(Id(m.Metal, part), KeyOf(m, part), NameOf(m, part), AddedTile(m.Metal, (int)part), Tool: ToolOf(m, part));
        }
    }
}
