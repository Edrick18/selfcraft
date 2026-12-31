using Selfcraft.Core.Items;

namespace Selfcraft.Core.Content;

/// <summary>Woraus ein Schmuckstück ist; jeder Stoff hat eine Farbe für Bild, Form und Figur.</summary>
public enum JewelStuff : byte
{
    Cord, Leather, Copper, Bronze, Silver, Gold, Pearl, Jade, Garnet, Shell, Feather, Flint,
    Acorn, Birch, Pine, Maple, Larch, Walnut, Acacia, Cypress, Redwood, Kapok, Ebony, Purpleheart, Crimson, Bamboo, Cattail, Coral,
    Electrum, Nickel, Emerald, Peridot, Dial, // Content/Late, Kacheln dort
}

/// <summary>Wo man es trägt.</summary>
public enum JewelPlace : byte { Neck, Wrist, Head }

/// <summary>Wie es gebaut ist.</summary>
public enum JewelStyle : byte
{
    /// <summary>Schnur mit aufgezogenen Samen (Armband).</summary>
    Seeds,

    /// <summary>Schnur mit einem Anhänger.</summary>
    Amulet,

    /// <summary>Breite Lederschienen an beiden Handgelenken.</summary>
    Bracers,

    /// <summary>Metallreif.</summary>
    Band,

    Chain,

    /// <summary>Gedrehter Halsring, vorn offen mit zwei Knöpfen.</summary>
    Torc,

    /// <summary>Kette mit gefasstem Stein.</summary>
    Gem,

    Pearls,

    /// <summary>Breiter Kragen.</summary>
    Collar,

    Diadem,
    Coronet,

    /// <summary>Armbanduhr: Lederband, Gehäuse, Zifferblatt.</summary>
    Watch,
}

/// <summary>Ein Schmuckstück. <see cref="Sold"/>: ein Händler verkauft es, <see cref="Found"/>: es liegt in Gefäßen oder im Sand.</summary>
public sealed record Jewel(string Key, string Name, JewelPlace Place, JewelStyle Style, JewelStuff Main, JewelStuff Accent, bool Craft = false,
    bool Sold = false, bool Found = false);

/// <summary>
/// Schmuck wie in Vintage Story: Samenarmbänder und -amulette zum Selbermachen, Metallschmuck aus Handel, Ruinen und Waschrinne. Reine Zierde,
/// ohne Wärme und ohne Verschleiß. Hals und Handgelenk haben eigene Felder, Diadem und Krone sitzen im Feld der Kopfbedeckung.
/// </summary>
public static class DecoJewels
{
    public const ushort First = 24160;

    public const int NeckSlot = 12, WristSlot = 13;

    public static readonly Jewel[] All =
    [
        // ---------------- Samenarmbänder (Leder und Samen) ----------------
        Seeds("oak", "Armband aus Eicheln", JewelStuff.Acorn),
        Seeds("birch", "Armband aus Birkensamen", JewelStuff.Birch),
        Seeds("pine", "Armband aus Kiefernsamen", JewelStuff.Pine),
        Seeds("maple", "Armband aus Ahornsamen", JewelStuff.Maple),
        Seeds("larch", "Armband aus Lärchensamen", JewelStuff.Larch),
        Seeds("walnut", "Armband aus Walnüssen", JewelStuff.Walnut),
        Seeds("acacia", "Armband aus Akaziensamen", JewelStuff.Acacia),
        Seeds("cypress", "Armband aus Zypressensamen", JewelStuff.Cypress),
        Seeds("redwood", "Armband aus Mammutbaumsamen", JewelStuff.Redwood),
        Seeds("kapok", "Armband aus Kapoksamen", JewelStuff.Kapok),
        Seeds("ebony", "Armband aus Ebenholzsamen", JewelStuff.Ebony),
        Seeds("purpleheart", "Armband aus Amarantholzsamen", JewelStuff.Purpleheart),
        Seeds("crimson", "Armband aus Blutahornsamen", JewelStuff.Crimson),
        Seeds("bamboo", "Armband aus Bambusgliedern", JewelStuff.Bamboo),
        Seeds("cattail", "Armband aus Rohrkolbenwurzel", JewelStuff.Cattail),
        Seeds("feather", "Federarmband", JewelStuff.Feather),
        Seeds("flint", "Feuersteinarmband", JewelStuff.Flint),
        // ---------------- Amulette (Seil und Samen) ----------------
        Amulet("acorn", "Eichelamulett", JewelStuff.Acorn),
        Amulet("pinecone", "Zapfenamulett", JewelStuff.Pine),
        Amulet("larch", "Lärchenamulett", JewelStuff.Larch),
        Amulet("redwood", "Mammutbaumamulett", JewelStuff.Redwood),
        Amulet("walnut", "Walnussamulett", JewelStuff.Walnut),
        Amulet("cypress", "Zypressenamulett", JewelStuff.Cypress),
        new("amulet_seashell", "Muschelkette", JewelPlace.Neck, JewelStyle.Amulet, JewelStuff.Cord, JewelStuff.Shell, Craft: true),
        // ---------------- Leder und Metall ----------------
        new("leather_bracers", "Lederne Armschienen", JewelPlace.Wrist, JewelStyle.Bracers, JewelStuff.Leather, JewelStuff.Cord, Craft: true, Sold: true),
        new("copper_bracelet", "Kupferarmband", JewelPlace.Wrist, JewelStyle.Band, JewelStuff.Copper, JewelStuff.Copper, Sold: true),
        new("bronze_bracelet", "Bronzearmband", JewelPlace.Wrist, JewelStyle.Band, JewelStuff.Bronze, JewelStuff.Bronze, Found: true),
        new("bronze_armlet", "Bronzearmreif", JewelPlace.Wrist, JewelStyle.Band, JewelStuff.Bronze, JewelStuff.Jade, Sold: true, Found: true),
        new("silver_bracelet", "Silberarmband", JewelPlace.Wrist, JewelStyle.Band, JewelStuff.Silver, JewelStuff.Silver, Sold: true, Found: true),
        new("silver_chain", "Silberkette", JewelPlace.Neck, JewelStyle.Chain, JewelStuff.Silver, JewelStuff.Silver, Sold: true, Found: true),
        new("merchant_bracelet", "Händlerarmband", JewelPlace.Wrist, JewelStyle.Band, JewelStuff.Gold, JewelStuff.Garnet, Sold: true),
        new("merchant_amulet", "Händleramulett", JewelPlace.Neck, JewelStyle.Gem, JewelStuff.Silver, JewelStuff.Jade, Sold: true),
        new("copper_torc", "Kupferhalsreif", JewelPlace.Neck, JewelStyle.Torc, JewelStuff.Copper, JewelStuff.Copper, Found: true),
        new("bronze_gem_necklace", "Bronzekette mit Stein", JewelPlace.Neck, JewelStyle.Gem, JewelStuff.Bronze, JewelStuff.Garnet, Sold: true, Found: true),
        new("pearl_necklace", "Perlenkette", JewelPlace.Neck, JewelStyle.Pearls, JewelStuff.Pearl, JewelStuff.Silver, Sold: true),
        new("golden_necklace", "Goldkette", JewelPlace.Neck, JewelStyle.Chain, JewelStuff.Gold, JewelStuff.Gold, Found: true),
        new("noble_necklace", "Adelskette", JewelPlace.Neck, JewelStyle.Gem, JewelStuff.Gold, JewelStuff.Jade, Found: true),
        new("royal_collar", "Königskragen", JewelPlace.Neck, JewelStyle.Collar, JewelStuff.Gold, JewelStuff.Garnet, Found: true),
        new("silver_diadem", "Silberdiadem", JewelPlace.Head, JewelStyle.Diadem, JewelStuff.Silver, JewelStuff.Jade, Sold: true, Found: true),
        new("gold_coronet", "Goldkrone", JewelPlace.Head, JewelStyle.Coronet, JewelStuff.Gold, JewelStuff.Garnet, Found: true),
    ];

    private static Jewel Seeds(string tree, string name, JewelStuff seed) =>
        new("bracelet_seed_" + tree, name, JewelPlace.Wrist, JewelStyle.Seeds, JewelStuff.Cord, seed, Craft: true);

    private static Jewel Amulet(string tree, string name, JewelStuff seed) =>
        new("amulet_" + tree, name, JewelPlace.Neck, JewelStyle.Amulet, JewelStuff.Cord, seed, Craft: true);

    public static int Count => All.Length;

    /// <summary>Armband aus Korallenstücken. Der Bereich oben ist voll, darum liegt es bei der Gruppe Natur (<see cref="NatureItems.Bracelet"/>).</summary>
    public static readonly Jewel Coral = Seeds("coral", "Korallenarmband", JewelStuff.Coral);

    // ---------------- Fundorte (Aussichten vorläufig von Claude) ----------------

    /// <summary>Alte Gefäße mit Schätzen; jedes Stück mit eigener Aussicht.</summary>
    public static (ushort Item, double Chance)[] TreasureLoot =>
    [
        (Of("silver_chain"), 0.04), (Of("silver_bracelet"), 0.04), (Of("copper_torc"), 0.04), (Of("bronze_bracelet"), 0.05), (Of("golden_necklace"), 0.03),
        (Of("noble_necklace"), 0.03), (Of("silver_diadem"), 0.02), (Of("gold_coronet"), 0.015), (Of("royal_collar"), 0.01), (Of("bronze_gem_necklace"), 0.03),
    ];

    /// <summary>Gewöhnliche Vorratsgefäße: nur Bronze.</summary>
    public static (ushort Item, double Chance)[] SupplyLoot => [(Of("bronze_bracelet"), 0.02), (Of("bronze_armlet"), 0.02)];

    /// <summary>Im Waschsand (Vintage Story pan.json, „manMade“): sehr selten.</summary>
    public static (ushort Item, double Chance)[] PanLoot =>
    [
        (Of("bronze_armlet"), 0.0008), (Of("golden_necklace"), 0.0001), (Of("bronze_gem_necklace"), 0.0001), (Of("silver_chain"), 0.0001),
        (Of("silver_diadem"), 0.0001), (Of("gold_coronet"), 0.0001),
    ];

    public static ushort Of(int k) => (ushort)(First + k);

    /// <summary>Kennung zum Kennwort (etwa „gold_coronet“).</summary>
    public static ushort Of(string key)
    {
        for (int k = 0; k < All.Length; k++)
            if (All[k].Key == key) return Of(k);
        return 0;
    }

    public static bool Is(ushort id) => id >= First && id < First + All.Length || id == NatureItems.Bracelet || LateIds.IsJewel(id);

    public static Jewel? Info(ushort id) => id == NatureItems.Bracelet ? Coral : LateIds.IsJewel(id) ? LateJewels.All[id - LateIds.Jewels] : Is(id) ? All[id - First] : null;

    /// <summary>Das Feld, in das es gehört; null für alles, was kein Schmuck ist. Kopfschmuck sitzt im Feld der Kopfbedeckung.</summary>
    public static int? Slot(ushort id) => Info(id)?.Place switch
    {
        JewelPlace.Neck => NeckSlot,
        JewelPlace.Wrist => WristSlot,
        JewelPlace.Head => ArmorRules.ClothingFirst,
        _ => null,
    };

    /// <summary>Farbe des Stoffs (0xRRGGBB).</summary>
    public static int Color(JewelStuff s) => s switch
    {
        JewelStuff.Cord => 0x8A6A44,
        JewelStuff.Leather => 0x6E4A2C,
        JewelStuff.Copper => 0xB8714A,
        JewelStuff.Bronze => 0xA5814A,
        JewelStuff.Silver => 0xC3C6CA,
        JewelStuff.Gold => 0xD4AC4A,
        JewelStuff.Pearl => 0xE6E0D2,
        JewelStuff.Jade => 0x4E8A62,
        JewelStuff.Garnet => 0x8E2E36,
        JewelStuff.Shell => 0xD8C3A6,
        JewelStuff.Feather => 0xD9D5CB,
        JewelStuff.Flint => 0x4A4A50,
        JewelStuff.Acorn => 0x9C6B30,
        JewelStuff.Birch => 0xC9B27A,
        JewelStuff.Pine => 0x6F4A2E,
        JewelStuff.Maple => 0xB0813C,
        JewelStuff.Larch => 0x8D5E3A,
        JewelStuff.Walnut => 0x6A4B30,
        JewelStuff.Acacia => 0x7A5C28,
        JewelStuff.Cypress => 0x76683F,
        JewelStuff.Redwood => 0x8C3F2A,
        JewelStuff.Kapok => 0xB9A98A,
        JewelStuff.Ebony => 0x2C2420,
        JewelStuff.Purpleheart => 0x6B3A5E,
        JewelStuff.Crimson => 0x9C3428,
        JewelStuff.Bamboo => 0xA8A854,
        JewelStuff.Coral => 0xB06A5E,
        JewelStuff.Electrum => 0xE2CE80,
        JewelStuff.Nickel => 0xCEC8B8,
        JewelStuff.Emerald => 0x229258,
        JewelStuff.Peridot => 0x94B83E,
        JewelStuff.Dial => 0xF4F3EC,
        _ => 0x9A7C50,
    };
}
