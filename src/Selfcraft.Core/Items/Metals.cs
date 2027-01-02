using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Metalle der Kupfer-, Bronze- und Eisenzeit. Nie umnummerieren, die Kennungen der Gegenstände hängen daran.</summary>
public enum Metal : byte
{
    Copper,
    Tin,
    Bronze,
    Iron,
    Steel,
    CastIron, // Hochofen-Weg B, Teil 3: nur zum Gießen, kein Barren (MetalCount bleibt 5)
    Gold,     // Moderne: nur als Barren (GlazingItems)
    Glass,    // Moderne: kein Metall, schmilzt und gießt sich aber im Tiegel wie eines (GlazingItems)
    Stainless, // Moderne: Edelstahl, nur Barren und Blech (StainlessItems)
    Lead,     // Fernwaffen: nur Barren und Kugeln (GunItems)
    Brass,    // Werkzeugmaschinen: nur Barren und Blech (MachiningItems)
    Silver,   // Paket Erze: Werkzeugmaterial (Content/Ores), ebenso BlackBronze und MeteoricIron, und Gold wird eines
    Nickel,   // Paket Erze: nur Barren, wie die fünf danach (OreMetals)
    BlackBronze,
    Electrum,
    Cupronickel,
    Molybdochalkos,
    SilverSolder,
    LeadSolder,
    MeteoricIron,
    Zinc,    // Paket Erze: nur Barren, wie Wismut (OreMetals)
    Bismuth,
    BismuthBronze, // Werkzeugmaterial wie die Schwarzbronze: aus Kupfer mit Zink und Wismut (Casting)
}

/// <summary>Werkzeuge und Waffen, die es aus jedem Werkzeugmetall gibt (Kupfer, Bronze, Eisen, Stahl).</summary>
public enum MetalTool : byte
{
    Pickaxe,
    Axe,
    Shovel,
    Hoe,
    Knife,
    Sword,
    Hammer,
}

/// <summary>Rüstungsteile, je ein Feld am Spieler.</summary>
public enum ArmorPiece : byte
{
    Helmet,
    Chest,
    Legs,
    Boots,
}

/// <summary>Formen zum Gießen im Schmelzofen: Barren und die sieben Werkzeuge.</summary>
public enum MoldShape : byte
{
    Ingot,
    Pickaxe,
    Axe,
    Shovel,
    Hoe,
    Knife,
    Sword,
    Hammer,
    Anvil, // Teil D: eigene Kennungen (ItemIds.RawAnvilMold, AnvilMold), nicht in ShapeCount
    Pot,   // Hochofen-Weg B, Teil 3: Formen für Gusseisen, ebenfalls mit eigenen Kennungen
    Gear,
    Pipe,
    Pane,  // Moderne: flache Wanne für eine Glasscheibe
    Ball,  // Fernwaffen: acht runde Mulden für Kugeln aus Blei
    Platelets,       // Paket Erze (eigene Kennungen): neun kleine Mulden für Metallplättchen (Vintage Story: Lamellenform)
    ProspectingPick, // Kopf der Prospektierhacke
    GeoHammer,       // Kopf des Geologenhammers
    HelveHead,       // der schwere Kopf des Hammerwerks
    Bell,            // Paket Music: die Turmglocke, nur aus Bronze
}

/// <summary>
/// Alles über Metalle: Namen, Werte der Werkzeuge und Rüstungen, Kennungen, was im Schmelzofen schmilzt, wie viel eine Form braucht
/// und wie Bronze entsteht. Zahlen sind vorläufig (Entwurf von Claude, Meilenstein 4).
/// </summary>
public static class Metals
{
    public const int MetalCount = 5;
    public const int ToolCount = 7;
    public const int ArmorCount = 4;
    public const int ShapeCount = 8;

    /// <summary>Aus diesen Metallen gibt es Werkzeuge, Waffen und Rüstungen (Tabelle in <see cref="ToolMaterials"/>). Zinn ist zu weich.</summary>
    public static readonly Metal[] ToolMetals = ToolMaterials.All.Select(m => m.Metal).ToArray();

    public static string Name(Metal m) => m switch
    {
        Metal.Tin => "Zinn",
        Metal.CastIron => "Gusseisen",
        Metal.Gold => "Gold",
        Metal.Glass => "Glas",
        Metal.Stainless => "Edelstahl",
        Metal.Lead => "Blei",
        Metal.Brass => "Messing",
        _ when OreMetals.IsIngotOnly(m) => OreMetals.Name(m),
        _ => ToolMaterials.Get(m).Name,
    };

    /// <summary>Wortanfang für Namen wie „Kupferspitzhacke“ oder „Bronzeschwert“.</summary>
    internal static string Prefix(Metal m) => Name(m);

    public static string ToolName(MetalTool t) => t switch
    {
        MetalTool.Pickaxe => "spitzhacke",
        MetalTool.Axe => "beil",
        MetalTool.Shovel => "schaufel",
        MetalTool.Hoe => "hacke",
        MetalTool.Knife => "messer",
        MetalTool.Sword => "schwert",
        _ => "hammer",
    };

    public static string ArmorName(ArmorPiece p) => p switch
    {
        ArmorPiece.Helmet => "helm",
        ArmorPiece.Chest => "brustpanzer",
        ArmorPiece.Legs => "beinschienen",
        _ => "stiefel",
    };

    public static string ShapeName(MoldShape s) => s switch
    {
        MoldShape.Ingot => "Barren",
        MoldShape.Pickaxe => "Spitzhacke",
        MoldShape.Axe => "Beil",
        MoldShape.Shovel => "Schaufel",
        MoldShape.Hoe => "Hacke",
        MoldShape.Knife => "Messer",
        MoldShape.Sword => "Schwert",
        MoldShape.Anvil => "Amboss",
        MoldShape.Pot => "Topf",
        MoldShape.Gear => "Zahnrad",
        MoldShape.Pipe => "Rohr",
        MoldShape.Pane => "Scheibe",
        MoldShape.Ball => "Kugeln",
        MoldShape.Platelets => "Plättchen",
        MoldShape.ProspectingPick => "Prospektierhacke",
        MoldShape.GeoHammer => "Geologenhammer",
        MoldShape.HelveHead => "Stielhammerkopf",
        MoldShape.Bell => "Glocke",
        _ => "Hammer",
    };

    internal static string Key(Metal m) => m switch
    {
        Metal.Tin => "tin",
        Metal.CastIron => "cast_iron",
        Metal.Gold => "gold",
        Metal.Glass => "glass",
        Metal.Stainless => "stainless",
        Metal.Lead => "lead",
        Metal.Brass => "brass",
        _ when OreMetals.IsIngotOnly(m) => OreMetals.Key(m),
        _ => ToolMaterials.Get(m).Key,
    };

    private static string ToolKey(MetalTool t) => t.ToString().ToLowerInvariant();

    // ---------------- Kennungen ----------------

    public static ushort Ingot(Metal m) => m == Metal.Tin ? (ushort)(ItemIds.CopperIngot + (int)m) : m == Metal.Gold ? ItemIds.GoldIngot : m == Metal.Stainless ? ItemIds.StainlessIngot : m == Metal.Lead ? ItemIds.LeadIngot : m == Metal.Brass ? ItemIds.BrassIngot : OreMetals.IsIngotOnly(m) ? OreMetals.Ingot(m) : ToolMaterials.Id(m, MaterialPart.Ingot);

    /// <summary>Kann man daraus in Formen gießen? Zinn nur zu Barren.</summary>
    public static bool Castable(Metal m) => ToolMaterials.Find(m)?.Castable == true;

    /// <summary>Formen mit eigenen Kennungen (hinter den acht ersten): Amboss, Topf, Zahnrad, Rohr, Scheibe, Kugeln.</summary>
    private static readonly (MoldShape Shape, ushort Raw, ushort Fired)[] ExtraMolds =
    [
        (MoldShape.Anvil, ItemIds.RawAnvilMold, ItemIds.AnvilMold), (MoldShape.Pot, ItemIds.RawPotMold, ItemIds.PotMold),
        (MoldShape.Gear, ItemIds.RawGearMold, ItemIds.GearMold), (MoldShape.Pipe, ItemIds.RawPipeMold, ItemIds.PipeMold),
        (MoldShape.Pane, ItemIds.RawPaneMold, ItemIds.PaneMold), (MoldShape.Ball, ItemIds.RawBallMold, ItemIds.BallMold),
        .. Content.OreIds.MoldShapes.Select((s, i) => (s, (ushort)(Content.OreIds.RawMold0 + i), (ushort)(Content.OreIds.FiredMold0 + i))),
        (MoldShape.Bell, Content.MusicIds.RawBellMold, Content.MusicIds.BellMold),
    ];

    /// <summary>Die Formen nur für Gusseisen (Hochofen-Weg B, Teil 3).</summary>
    public static readonly MoldShape[] CastIronShapes = [MoldShape.Pot, MoldShape.Gear, MoldShape.Pipe];

    public static ushort RawMold(MoldShape s) => (int)s < ShapeCount ? (ushort)(ItemIds.RawMold0 + (int)s) : ExtraMolds.First(e => e.Shape == s).Raw;

    public static ushort Mold(MoldShape s) => (int)s < ShapeCount ? (ushort)(ItemIds.Mold0 + (int)s) : ExtraMolds.First(e => e.Shape == s).Fired;

    /// <summary>Die gebrannte Form zu einer ungebrannten, 0 = keine.</summary>
    public static ushort FiredMold(ushort raw) =>
        raw >= ItemIds.RawMold0 && raw < ItemIds.RawMold0 + ShapeCount ? (ushort)(raw - ItemIds.RawMold0 + ItemIds.Mold0)
        : ExtraMolds.FirstOrDefault(e => e.Raw == raw).Fired;

    private static MaterialPart Part(MetalTool t) => MaterialPart.Pickaxe + (int)t;

    public static ushort Tool(Metal m, MetalTool t) => ToolMaterials.Id(m, Part(t));

    /// <summary>Rüstungsteil; Stiefel gibt es nur noch als alte Gegenstände der vier ersten Metalle.</summary>
    public static ushort Armor(Metal m, ArmorPiece p)
    {
        if (p != ArmorPiece.Boots) return ToolMaterials.Id(m, MaterialPart.Helmet + (int)p);
        int i = Array.IndexOf(ToolMaterials.Classic, m);
        return i < 0 ? (ushort)0 : (ushort)(ItemIds.Armor0 + i * ArmorCount + (int)p);
    }

    /// <summary>Barren dieses Metalls? Gibt das Metall zurück.</summary>
    public static Metal? IngotMetal(ushort id) =>
        id == ItemIds.CopperIngot + (int)Metal.Tin ? Metal.Tin : id == ItemIds.GoldIngot ? Metal.Gold : id == ItemIds.StainlessIngot ? Metal.Stainless : id == ItemIds.LeadIngot ? Metal.Lead : id == ItemIds.BrassIngot ? Metal.Brass : OreMetals.MetalOfIngot(id) is { } own ? own : ToolMaterials.Of(id) is (var m, MaterialPart.Ingot) ? m : null;

    public static MoldShape? MoldOf(ushort id) =>
        id >= ItemIds.Mold0 && id < ItemIds.Mold0 + ShapeCount ? (MoldShape)(id - ItemIds.Mold0)
        : ExtraMolds.Any(e => e.Fired == id) ? ExtraMolds.First(e => e.Fired == id).Shape : null;

    public static bool IsRawMold(ushort id) => id >= ItemIds.RawMold0 && id < ItemIds.RawMold0 + ShapeCount || ExtraMolds.Any(e => e.Raw == id);

    /// <summary>Metall und Art eines Werkzeugs aus Metall, oder null.</summary>
    public static (Metal Metal, MetalTool Tool)? ToolOf(ushort id) =>
        ToolMaterials.Of(id) is (var m, var part) && part >= MaterialPart.Pickaxe && part <= MaterialPart.Hammer
            ? (m, (MetalTool)(part - MaterialPart.Pickaxe)) : null;

    /// <summary>Metall und Teil einer Rüstung, oder null.</summary>
    public static (Metal Metal, ArmorPiece Piece)? ArmorOf(ushort id)
    {
        int i = id - ItemIds.Armor0; // die vier alten Metalle, samt Stiefeln
        if (i >= 0 && i < ToolMaterials.ClassicCount * ArmorCount) return (ToolMaterials.Classic[i / ArmorCount], (ArmorPiece)(i % ArmorCount));
        return ToolMaterials.Of(id) is (var m, var part) && part >= MaterialPart.Helmet && part <= MaterialPart.Legs
            ? (m, (ArmorPiece)(part - MaterialPart.Helmet)) : null;
    }

    // ---------------- Werte ----------------

    /// <summary>Stufe eines Werkzeugmetalls (Feuerstein ist 1): bestimmt, welche Erze die Spitzhacke abbaut.</summary>
    public static int Tier(Metal m) => ToolMaterials.Get(m).Tier;

    /// <summary>Haltbarkeit je Werkzeug und Metall.</summary>
    public static int Durability(Metal m, MetalTool t) => ToolMaterials.DurabilityOf(ToolMaterials.Get(m), Part(t));

    /// <summary>Schaden eines Schwerts aus diesem Metall (Feuersteinspeer: 2, Faust: 0,5).</summary>
    public static float SwordDamage(Metal m) => ToolMaterials.Get(m).Damage;

    /// <summary>Schutz einer vollen Plattenrüstung: Anteil des Schadens durch Tiere und Monster, der abgehalten wird (<see cref="ArmorParts.GuardOf"/>).</summary>
    public static float SetProtection(Metal m) => ToolMaterials.Get(m).Protection;

    /// <summary>
    /// So oft trifft ein Schlag diese Zone (<see cref="ArmorParts.HitZone"/>), so viel zählt sie also am ganzen Körper: 20, 50 und 30 % wie in Vintage
    /// Story. Metallstiefel gibt es nicht mehr.
    /// </summary>
    public static float PieceShare(ArmorPiece p) => p switch
    {
        ArmorPiece.Helmet => 0.2f,
        ArmorPiece.Chest => 0.5f,
        ArmorPiece.Legs => 0.3f,
        _ => 0f,
    };

    /// <summary>
    /// So viele Treffer hält ein Rüstungsteil aus (vorläufig, unverändert seit Meilenstein 4; über die Rüstung entscheidet
    /// Vintage-Treue 8, Teil 5).
    /// </summary>
    public static int ArmorDurability(Metal m) => ToolMaterials.Get(m).ArmorDurability;

    public static ToolInfo ToolInfoOf(Metal m, MetalTool t) => ToolMaterials.ToolOf(ToolMaterials.Get(m), Part(t))!;

    /// <summary>Alle Gegenstände der Metallzeit in der Reihenfolge ihrer Kennungen ab <see cref="ItemIds.CopperIngot"/>.</summary>
    internal static IEnumerable<ItemDef> Defs()
    {
        for (int i = 0; i < MetalCount; i++)
        {
            var m = (Metal)i;
            yield return new ItemDef(Ingot(m), Key(m) + "_ingot", Name(m) + "barren", BlockRegistry.TileIngot0 + i);
        }
        for (int i = 0; i < ShapeCount; i++)
            yield return new ItemDef(RawMold((MoldShape)i), "raw_mold_" + ((MoldShape)i).ToString().ToLowerInvariant(),
                $"Ungebrannte Gussform ({ShapeName((MoldShape)i)})", BlockRegistry.TileRawMold0 + i);
        for (int i = 0; i < ShapeCount; i++)
            yield return new ItemDef(Mold((MoldShape)i), "mold_" + ((MoldShape)i).ToString().ToLowerInvariant(),
                $"Gussform ({ShapeName((MoldShape)i)})", BlockRegistry.TileMold0 + i);
        for (int mi = 0; mi < ToolMaterials.ClassicCount; mi++)
        for (int t = 0; t < ToolCount; t++)
        {
            var m = ToolMetals[mi];
            var tool = (MetalTool)t;
            yield return new ItemDef(Tool(m, tool), $"{Key(m)}_{ToolKey(tool)}", Prefix(m) + ToolName(tool),
                BlockRegistry.TileMetalTool0 + mi * ToolCount + t, Tool: ToolInfoOf(m, tool));
        }
        for (int mi = 0; mi < ToolMaterials.ClassicCount; mi++)
        for (int p = 0; p < ArmorCount; p++)
        {
            var m = ToolMetals[mi];
            var piece = (ArmorPiece)p;
            yield return new ItemDef(Armor(m, piece), $"{Key(m)}_{piece.ToString().ToLowerInvariant()}", Prefix(m) + ArmorName(piece),
                BlockRegistry.TileArmor0 + mi * ArmorCount + p,
                Armor: new ArmorInfo(piece, SetProtection(m) * PieceShare(piece), ArmorDurability(m)));
        }
    }

    // ---------------- Sense (Vintage-Treue 6, Teil 4) ----------------

    /// <summary>Die Sense dieses Werkzeugmetalls (eigene Kennungen ab <see cref="ItemIds.Scythe0"/>, nicht in <see cref="MetalTool"/>).</summary>
    public static ushort Scythe(Metal m) => ToolMaterials.Id(m, MaterialPart.Scythe);

    public static Metal? ScytheMetal(ushort id) => ToolMaterials.Of(id) is (var m, MaterialPart.Scythe) ? m : null;

    /// <summary>Haltbarkeit der Sense (bei den vier alten Metallen wie in Vintage Story, Wiki „Scythe“).</summary>
    public static int ScytheDurability(Metal m) => ToolMaterials.DurabilityOf(ToolMaterials.Get(m), MaterialPart.Scythe);

    /// <summary>So viele Pflanzen mäht ein Schwung höchstens (Vintage Story: 3 × 2 Blöcke, bis zu sechs).</summary>
    public const int ScytheReach = 6;

    internal static IEnumerable<ItemDef> ScytheDefs()
    {
        for (int mi = 0; mi < ToolMaterials.ClassicCount; mi++)
        {
            var m = ToolMetals[mi];
            yield return new ItemDef(Scythe(m), $"{Key(m)}_scythe", Prefix(m) + "sense", BlockRegistry.TileScythe0 + mi,
                Tool: ToolMaterials.ToolOf(ToolMaterials.Get(m), MaterialPart.Scythe));
        }
    }

    // ---------------- Schmelzofen und Gießen ----------------

    /// <summary>Einheiten Metall, die ein Stück im Schmelzofen hergibt (Erzbrocken 1, Barren 2). 0 = schmilzt dort nicht.</summary>
    public static int MeltUnits(ushort id, out Metal metal)
    {
        metal = Metal.Copper;
        if (Ores.IsCopperChunk(id)) return 1;
        if (id == ItemIds.Cassiterite)
        {
            metal = Metal.Tin;
            return 1;
        }
        if (IngotMetal(id) is { } m && m is Metal.Copper or Metal.Tin or Metal.Bronze)
        {
            metal = m;
            return 2;
        }
        return 0;
    }

    /// <summary>Wie viele Einheiten flüssiges Metall eine Form braucht.</summary>
    public static int CastCost(MoldShape s) => s switch
    {
        MoldShape.Ingot => 2,
        MoldShape.Knife => 1,
        MoldShape.Shovel or MoldShape.Hoe => 2,
        MoldShape.Sword => 4,
        _ => 3,
    };

    /// <summary>Was aus der Form kommt, wenn man dieses Metall hineingießt; 0, wenn es nicht geht (Zinn nur als Barren, Eisen gar nicht).</summary>
    public static ushort CastResult(MoldShape s, Metal m)
    {
        // Hochofen-Weg B, Teil 3: Gusseisen gießt man zu Töpfen, Zahnrädern und Rohren; in der Barrenform wird es wieder eine Massel Roheisen
        if (m == Metal.CastIron)
            return s switch
            {
                MoldShape.Ingot => ItemIds.PigIron, MoldShape.Pot => Content.VariantIds.IronPot, MoldShape.Gear => ItemIds.CastIronGear,
                MoldShape.Pipe => ItemIds.CastIronPipe, _ => 0,
            };
        if (CastIronShapes.Contains(s)) return 0;
        // Moderne: Glas gießt man nur zur Scheibe und in die Scheibenform nur Glas; Gold gibt es nur als Barren
        if (m == Metal.Glass || s == MoldShape.Pane) return m == Metal.Glass && s == MoldShape.Pane ? ItemIds.Glass : (ushort)0;
        // Fernwaffen: Blei gibt Barren und Kugeln, und in die Kugelform passt nur Blei
        if (m == Metal.Lead || s == MoldShape.Ball) return m != Metal.Lead ? (ushort)0 : s switch { MoldShape.Ingot => ItemIds.LeadIngot, MoldShape.Ball => ItemIds.LeadBall, _ => (ushort)0 };
        // Paket Erze: Legierungen ohne Werkzeug und Meteoreisen (geschmiedet, nicht gegossen) gibt es aus der Form nur als Barren
        if (m is Metal.Brass or Metal.MeteoricIron || OreMetals.IsIngotOnly(m)) return s == MoldShape.Ingot ? Ingot(m) : (ushort)0;
        // Formen des Pakets Erze: Plättchen (nur die Metalle, aus denen es Rüstung gibt), die Köpfe der Suchwerkzeuge und des Hammerwerks
        switch (s)
        {
            case MoldShape.Platelets: return m is Metal.Copper or Metal.Bronze or Metal.BismuthBronze or Metal.BlackBronze ? ArmorParts.Platelets(m) : (ushort)0;
            case MoldShape.HelveHead: return m is Metal.Bronze or Metal.BismuthBronze or Metal.BlackBronze ? Content.OreIds.HelveHead(m) : (ushort)0;
            case MoldShape.Bell: return m is Metal.Bronze or Metal.BismuthBronze or Metal.BlackBronze ? Content.MusicIds.BellBody : (ushort)0;
            case MoldShape.ProspectingPick:
                return Castable(m) && Content.OreIds.PickMetals.Contains(m) ? Content.ToolHeads.HeadOf(Content.OreIds.Pick(m)) : (ushort)0;
            case MoldShape.GeoHammer:
                return Castable(m) && ProspectItems.HammerMetals.Contains(m) ? Content.ToolHeads.HeadOf(ProspectItems.HammerOf(m)) : (ushort)0;
        }
        if (s == MoldShape.Ingot) return m == Metal.Tin || Castable(m) ? Ingot(m) : (ushort)0;
        if (s == MoldShape.Anvil)
            return m switch
            {
                Metal.Copper => BlockIds.CopperAnvil, Metal.Bronze => BlockIds.BronzeAnvil, Metal.BismuthBronze => Content.OreIds.BismuthAnvil,
                Metal.BlackBronze => Content.OreIds.BlackAnvil, _ => (ushort)0,
            };
        if (!Castable(m)) return 0;
        return Content.ToolHeads.HeadOf(Tool(m, (MetalTool)((int)s - 1))); // nur der Kopf
    }

    /// <summary>Kleinster und größter Anteil Zinn an der Schmelze, damit Kupfer und Zinn zu Bronze werden.</summary>
    public const double BronzeTinMin = 0.08, BronzeTinMax = 0.12; // Vintage Story: Zinnbronze 88–92 % Kupfer, 8–12 % Zinn

    /// <summary>
    /// Wismutbronze, die Bronze ohne Zinn: kleinster und größter Anteil Zink und Wismut an der Schmelze, der Rest ist Kupfer (Anteile wie in
    /// Vintage Story). Sie ist ein eigenes Metall und zählt in Rezepten im Raster auch als Bronze.
    /// </summary>
    public const double BronzeZincMin = 0.20, BronzeZincMax = 0.30, BronzeBismuthMin = 0.10, BronzeBismuthMax = 0.20;

    /// <summary>Messing: kleinster und größter Anteil Zink, der Rest ist Kupfer; ohne Zinn und Wismut.</summary>
    public const double BrassZincMin = 0.30, BrassZincMax = 0.40;

    /// <summary>Liegt der Anteil in den Grenzen (Rundungsfehler zählen nicht)?</summary>
    public static bool Within(double share, double min, double max) => share >= min - 1e-9 && share <= max + 1e-9;

    /// <summary>Der alte Schmelzofen (nur noch in alten Welten) behält seine Regel bis 25 % Zinn; Zink und Wismut nimmt er nicht.</summary>
    public const double SmelterTinMax = 0.25;

    /// <summary>Werden Kupfer und Zinn in dieser Menge zu Bronze?</summary>
    public static bool IsBronzeMix(int copper, int tin, double tinMax = BronzeTinMax)
    {
        if (copper <= 0 || tin <= 0) return false;
        double share = tin / (double)(copper + tin);
        return share >= BronzeTinMin - 1e-9 && share <= tinMax + 1e-9;
    }

    /// <summary>Text zur Schmelze, etwa „5 Einheiten Kupfer“ oder „6 Kupfer, 1 Zinn: zu wenig Zinn für Bronze“.</summary>
    public static string MeltText(int copper, int tin, int bronze)
    {
        if (copper + tin + bronze == 0) return "Schmelze: leer";
        var parts = new List<string>();
        if (copper > 0) parts.Add($"{copper} Kupfer");
        if (tin > 0) parts.Add($"{tin} Zinn");
        if (bronze > 0) parts.Add($"{bronze} Bronze");
        string text = "Schmelze: " + string.Join(", ", parts) + " (Einheiten)";
        if (copper > 0 && tin > 0)
        {
            double share = tin / (double)(copper + tin);
            if (share < BronzeTinMin) text += " – zu wenig Zinn für Bronze";
            else if (share > SmelterTinMax) text += " – zu viel Zinn für Bronze";
        }
        if (bronze > 0 && (copper > 0 || tin > 0)) text += " – Bronze nicht mit anderem Metall mischen";
        return text;
    }
}
