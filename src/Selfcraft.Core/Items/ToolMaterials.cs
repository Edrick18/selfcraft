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
    public required float Speed { get; init; }

    /// <summary>Schaden eines Schwerts.</summary>
    public required float Damage { get; init; }

    /// <summary>Haltbarkeit als Vielfaches von Kupfer; gilt für jede Form ohne eigenen Wert in <see cref="FixedDurability"/>.</summary>
    public required double Durability { get; init; }

    /// <summary>Feste Haltbarkeit je Grundform (bei den vier alten Metallen nach Vintage Story).</summary>
    public IReadOnlyDictionary<MaterialPart, int> FixedDurability { get; init; } = new Dictionary<MaterialPart, int>();

    public required (int R, int G, int B) Color { get; init; }

    public required ToolStyle Style { get; init; }

    /// <summary>Zuschlag auf die Rüstungsdurchdringung jeder Waffe aus diesem Material: härteres Metall beißt tiefer.</summary>
    public float Pierce { get; init; }

    public required double MeltPoint { get; init; }

    /// <summary>Kleinster Amboss, auf dem man es schmiedet.</summary>
    public required int AnvilTier { get; init; }

    /// <summary>Schutz einer vollen Rüstung und Treffer, die ein Teil aushält.</summary>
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

    // Geschosse: ohne eigenen Wert ergibt er sich aus dem Schaden des Materials
    public float? ArrowDamage { get; init; }
    public float? BroadheadDamage { get; init; }
    public float? BoltDamage { get; init; }
    public float? SpearThrow { get; init; }
    public float? JavelinThrow { get; init; }

    /// <summary>Wie oft ein Pfeil oder Bolzen beim Treffer eines Tiers und eines Blocks zerbricht.</summary>
    public (double Creature, double Block) ArrowBreak { get; init; } = (0.2, 0.07);

    public (double Creature, double Block) BroadheadBreak { get; init; } = (0.3, 0.12);

    private static float Half(float v) => (float)System.Math.Round(v * 2) / 2;

    public float ArrowShot => ArrowDamage ?? Half(Damage * 0.75f);
    public float BroadheadShot => BroadheadDamage ?? Half(Damage * 1.05f);
    public float BoltShot => BoltDamage ?? Half(Damage * 0.8f);
    public float SpearShot => SpearThrow ?? Half(Damage * 1.25f);
    public float JavelinShot => JavelinThrow ?? Half(Damage * 0.95f);
}

/// <summary>Grundwerte einer Werkzeugform. Die Werte eines Gegenstands entstehen aus Form mal Material.</summary>
/// <param name="Base">Haltbarkeit wie diese Grundform, mal <paramref name="Lasts"/>.</param>
/// <param name="Share">Anteil am Schwertschaden des Materials; <paramref name="Damage"/> setzt stattdessen einen festen Schaden.</param>
/// <param name="Speed">Festes Tempo; ohne es gilt (Material + <paramref name="Add"/>) × <paramref name="Mul"/> + <paramref name="Extra"/>.</param>
public sealed record ToolShapeValues(ToolKind Kind, MaterialPart Base, double Lasts = 1, float Share = 0, float? Damage = null, float? Speed = null,
    float Add = 0, float Mul = 1, float Extra = 0, float Reach = 0, bool Tiered = true, ToolForm Form = ToolForm.Standard,
    float Penetration = 0);

/// <summary>Die Materialtabelle, die Formentabelle und die Kennungen aller Gegenstände daraus.</summary>
public static class ToolMaterials
{
    private static Dictionary<MaterialPart, int> Wiki(int pickaxe, int axe, int shovel, int hoe, int knife, int sword, int hammer, int scythe,
        int tongs, int chisel, int spear, int javelin) => new()
    {
        [MaterialPart.Pickaxe] = pickaxe, [MaterialPart.Axe] = axe, [MaterialPart.Shovel] = shovel, [MaterialPart.Hoe] = hoe,
        [MaterialPart.Knife] = knife, [MaterialPart.Sword] = sword, [MaterialPart.Hammer] = hammer, [MaterialPart.Scythe] = scythe,
        [MaterialPart.Tongs] = tongs, [MaterialPart.Chisel] = chisel, [MaterialPart.Spear] = spear, [MaterialPart.Javelin] = javelin,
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
            Metal = Metal.Copper, Key = "copper", Name = "Kupfer", Tier = 2, Speed = 3.2f, Damage = 5f, Durability = 1,
            FixedDurability = Wiki(300, 250, 400, 200, 300, 250, 500, 450, 500, 600, 150, 60),
            Color = (170, 110, 74), Style = ToolStyle.Hammered, MeltPoint = 1084, AnvilTier = Anvils.Copper, Protection = 0.2f, ArmorDurability = 120,
            Epoch = Epoch.Copper, Castable = true,
            ArrowDamage = 4.5f, BroadheadDamage = 6, SpearThrow = 7, JavelinThrow = 5, ArrowBreak = (0.25, 0.08), BroadheadBreak = (0.35, 0.13),
        },
        new()
        {
            Metal = Metal.Bronze, Key = "bronze", Name = "Bronze", Tier = 3, Speed = 4f, Damage = 6f, Durability = 1.5,
            FixedDurability = Wiki(450, 400, 600, 280, 450, 450, 750, 600, 1000, 1000, 220, 90),
            Color = (164, 129, 72), Style = ToolStyle.Cast, Pierce = 0.03f, MeltPoint = 950, AnvilTier = Anvils.Copper, Protection = 0.32f, ArmorDurability = 208,
            Epoch = Epoch.Bronze, Castable = true,
            ArrowDamage = 5, BroadheadDamage = 7, SpearThrow = 8, JavelinThrow = 6, ArrowBreak = (0.2, 0.07), BroadheadBreak = (0.3, 0.12),
        },
        new()
        {
            Metal = Metal.Iron, Key = "iron", Name = "Eisen", Tier = 4, Speed = 5f, Damage = 7.5f, Durability = 3,
            FixedDurability = Wiki(1000, 900, 1200, 500, 900, 850, 1800, 1350, 2500, 2000, 420, 170),
            Color = (124, 124, 125), Style = ToolStyle.Forged, Pierce = 0.07f, MeltPoint = 1538, AnvilTier = Anvils.Bronze, Protection = 0.48f, ArmorDurability = 336,
            Epoch = Epoch.Iron,
            ArrowDamage = 5.5f, BroadheadDamage = 8, BoltDamage = 6, SpearThrow = 9.5f, JavelinThrow = 7, ArrowBreak = (0.15, 0.05),
            BroadheadBreak = (0.25, 0.1),
        },
        new()
        {
            Metal = Metal.Steel, Key = "steel", Name = "Stahl", Tier = 5, Speed = 6.5f, Damage = 9f, Durability = 7.5,
            FixedDurability = Wiki(2500, 1800, 3000, 1250, 2250, 2125, 4500, 3400, 5000, 6000, 900, 360),
            Color = (164, 165, 167), Style = ToolStyle.Refined, Pierce = 0.12f, MeltPoint = 1450, AnvilTier = Anvils.Iron, Protection = 0.62f, ArmorDurability = 600,
            Epoch = Epoch.Industry,
            ArrowDamage = 6.5f, BroadheadDamage = 9, BoltDamage = 7, SpearThrow = 11, JavelinThrow = 8.5f, ArrowBreak = (0.08, 0.03),
            BroadheadBreak = (0.18, 0.08),
        },
    ];

    /// <summary>So viele Materialien haben die alten, verstreuten Kennungen (Kupfer, Bronze, Eisen, Stahl).</summary>
    public const int ClassicCount = 4;

    /// <summary>Später angehängte Materialien: alle ihre Gegenstände stehen als ein Block ab <see cref="ToolMaterial.FirstId"/>.</summary>
    public static readonly IReadOnlyList<ToolMaterial> Added = All.Skip(ClassicCount).ToList();

    /// <summary>Die vier alten Metalle.</summary>
    public static readonly Metal[] Classic = All.Take(ClassicCount).Select(m => m.Metal).ToArray();

    /// <summary>Die Formentabelle: alles, was Werkzeug oder Stoßwaffe ist.</summary>
    public static readonly IReadOnlyDictionary<MaterialPart, ToolShapeValues> Shapes = new Dictionary<MaterialPart, ToolShapeValues>
    {
        [MaterialPart.Pickaxe] = new(ToolKind.Pickaxe, MaterialPart.Pickaxe, Share: 0.55f, Penetration: 0.4f),
        [MaterialPart.Axe] = new(ToolKind.Axe, MaterialPart.Axe, Share: 0.7f, Add: 0.3f, Penetration: 0.2f),
        [MaterialPart.Shovel] = new(ToolKind.Shovel, MaterialPart.Shovel, Share: 0.4f, Add: 0.3f, Penetration: 0.05f),
        [MaterialPart.Hoe] = new(ToolKind.Hoe, MaterialPart.Hoe, Share: 0.35f, Speed: 1),
        [MaterialPart.Knife] = new(ToolKind.Knife, MaterialPart.Knife, Share: 0.5f, Add: 0.3f, Penetration: 0.1f),
        [MaterialPart.Sword] = new(ToolKind.Sword, MaterialPart.Sword, Share: 1, Speed: 1, Penetration: 0.15f),
        [MaterialPart.Hammer] = new(ToolKind.Hammer, MaterialPart.Hammer, Share: 0.6f, Speed: 1, Penetration: 0.45f),
        [MaterialPart.Scythe] = new(ToolKind.Scythe, MaterialPart.Scythe, Share: 0.5f, Speed: 2, Penetration: 0.1f),
        [MaterialPart.Tongs] = new(ToolKind.Tongs, MaterialPart.Tongs, Damage: 1, Speed: 1, Tiered: false),
        [MaterialPart.Chisel] = new(ToolKind.Chisel, MaterialPart.Chisel, Share: 0.3f, Speed: 1, Penetration: 0.2f),
        // die zweiten Formen (Werkzeug-Varianten)
        [MaterialPart.Hatchet] = new(ToolKind.Axe, MaterialPart.Axe, 0.8, 0.55f, Add: 0.3f, Extra: 1, Form: ToolForm.Hatchet, Penetration: 0.15f),
        [MaterialPart.Mattock] = new(ToolKind.Pickaxe, MaterialPart.Pickaxe, 1.5, 0.65f, Mul: 0.75f, Form: ToolForm.Mattock, Penetration: 0.35f),
        [MaterialPart.BroadShovel] = new(ToolKind.Shovel, MaterialPart.Shovel, 1.25, 0.45f, Add: 0.3f, Mul: 0.7f, Form: ToolForm.BroadShovel, Penetration: 0.05f),
        [MaterialPart.Karst] = new(ToolKind.Hoe, MaterialPart.Hoe, 1.25, 0.35f, Speed: 1, Form: ToolForm.Karst),
        [MaterialPart.Cleaver] = new(ToolKind.Knife, MaterialPart.Knife, 0.8, 0.4f, Add: 0.3f, Form: ToolForm.Cleaver, Penetration: 0.05f),
        [MaterialPart.Longsword] = new(ToolKind.Sword, MaterialPart.Sword, 0.9, 1.3f, Speed: 1, Reach: 0.75f, Form: ToolForm.Longsword, Penetration: 0.25f),
        [MaterialPart.Sledge] = new(ToolKind.Hammer, MaterialPart.Hammer, 1.3, 0.9f, Speed: 1, Form: ToolForm.Sledge, Penetration: 0.6f),
        [MaterialPart.Sickle] = new(ToolKind.Scythe, MaterialPart.Scythe, 0.7, 0.35f, Speed: 2, Form: ToolForm.Sickle, Penetration: 0.05f),
        [MaterialPart.HeavyTongs] = new(ToolKind.Tongs, MaterialPart.Tongs, 3, Damage: 1, Speed: 1, Tiered: false, Form: ToolForm.Heavy),
        [MaterialPart.HeavyChisel] = new(ToolKind.Chisel, MaterialPart.Chisel, 2, 0.3f, Speed: 1, Form: ToolForm.Heavy, Penetration: 0.2f),
        // Stoßwaffen
        [MaterialPart.Spear] = new(ToolKind.Spear, MaterialPart.Spear, Share: 0.8f, Speed: 1, Reach: 1, Penetration: 0.35f),
        [MaterialPart.Javelin] = new(ToolKind.Spear, MaterialPart.Javelin, Share: 0.4f, Speed: 1, Reach: 0.5f, Penetration: 0.3f),
        // Kriegswaffen: einhändig
        [MaterialPart.Mace] = new(ToolKind.Sword, MaterialPart.Sword, 1.3, 0.9f, Speed: 1, Form: ToolForm.Mace, Penetration: 0.5f),
        [MaterialPart.BattleAxe] = new(ToolKind.Sword, MaterialPart.Sword, 1.1, 1.15f, Speed: 1, Form: ToolForm.BattleAxe, Penetration: 0.3f),
        [MaterialPart.WarPick] = new(ToolKind.Sword, MaterialPart.Sword, 1, 0.8f, Speed: 1, Form: ToolForm.WarPick, Penetration: 0.65f),
        // Kriegswaffen: zweihändig
        [MaterialPart.Halberd] = new(ToolKind.Spear, MaterialPart.Sword, 1.2, 1.5f, Speed: 1, Reach: 1.25f, Form: ToolForm.Halberd, Penetration: 0.45f),
        [MaterialPart.GreatAxe] = new(ToolKind.Sword, MaterialPart.Sword, 1.2, 1.8f, Speed: 1, Reach: 0.5f, Form: ToolForm.GreatAxe, Penetration: 0.35f),
        [MaterialPart.Pike] = new(ToolKind.Spear, MaterialPart.Sword, 1, 1.1f, Speed: 1, Reach: 2, Form: ToolForm.Pike, Penetration: 0.5f),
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

    /// <summary>Werkzeugwerte aus Form und Material; null, wenn der Teil kein Werkzeug ist.</summary>
    public static ToolInfo? ToolOf(ToolMaterial m, MaterialPart part)
    {
        if (!Shapes.TryGetValue(part, out var s)) return null;
        float speed = s.Speed ?? (m.Speed + s.Add) * s.Mul + s.Extra;
        float damage = s.Damage ?? m.Damage * s.Share;
        int lasts = (int)System.Math.Round(DurabilityOf(m, s.Base) * s.Lasts);
        float pierce = s.Penetration > 0 ? System.Math.Min(0.9f, s.Penetration + m.Pierce) : 0;
        return new ToolInfo(s.Kind, speed, lasts, damage, s.Reach, s.Tiered ? m.Tier : 1, s.Form, pierce);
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
                ids[(m.Metal, part)] = (ushort)(m.FirstId + (int)part);
        }
        return ids;
    }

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

    /// <summary>Alle Gegenstände der neuen Materialien.</summary>
    internal static IEnumerable<ItemDef> AddedDefs()
    {
        foreach (var m in Added)
        foreach (var part in Enum.GetValues<MaterialPart>())
        {
            ArmorInfo? armor = null;
            if (part is >= MaterialPart.Helmet and <= MaterialPart.Legs)
            {
                var piece = (ArmorPiece)(part - MaterialPart.Helmet);
                armor = new ArmorInfo(piece, m.Protection * Metals.PieceShare(piece), m.ArmorDurability);
            }
            yield return new ItemDef(Id(m.Metal, part), KeyOf(m, part), NameOf(m, part), AddedTile(m.Metal, (int)part),
                Tool: ToolOf(m, part), Armor: armor, Stack: part == MaterialPart.Piece ? 1 : 0);
        }
    }
}
