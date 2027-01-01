using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Wie ein Stück geschnitten ist. Figur (PlayerModel.Wardrobe*.cs) und Gegenstand (Models.Wardrobe.cs) bauen danach ihre Form.</summary>
public enum GarbCut : byte
{
    // Kopf
    Coif, Headscarf, Cowl, FurCap, Beret, Cap, KnitCap, BroadHat, PointedHat, Jester, Wreath,
    // Gesicht
    Goggles, ScarfMask, EyePatch, Bandage, Beast, Domino,
    // Oberkörper und Mantel
    Shirt, Vest, Dress, Coat,
    // Beine
    Trousers, Skirt,
    // Füße
    Shoe, Boot, Sandals, Clogs,
    // Hände
    Gloves, Mittens, Cuffs,
    // Schulter
    Cloak, Sash, Ruff, BibApron, Scarf, Neckerchief, Points, Shawl,
    // Gürtel
    Belt, ClothBelt, Rope, Apron, Chain, CoinScarf,
    // Anstecker
    Fibula, Brooch, Star, Sun, Bird, Lily, Feather, Flower, Anchor, Seal, Butterfly,
    Socks, // Füße (Content/Wool)
}

/// <summary>Einzelheiten zum Schnitt.</summary>
[System.Flags]
public enum Trimming
{
    None = 0, Belted = 1, Buttons = 2, Laced = 4, Collar = 8, Puffed = 16, Striped = 32, Parti = 64, Hooded = 128, FurTrim = 256, Wide = 512, Short = 1024, Long = 2048,
    Buckle = 4096, Pointed = 8192, Cuff = 16384, Feather = 32768, Pouches = 65536, Patched = 131072, Bells = 262144, Sleeveless = 524288, Tight = 1048576, Open = 2097152,
}

/// <summary>Woraus ein Stück ist: die Art des Stoffs bestimmt seine Oberfläche, der Farbton steht in <see cref="Wardrobe.Fabrics"/>.</summary>
public enum Weave : byte { Linen, Wool, Silk, Leather, Fur, Straw, Wood, Metal, Petal, Glass, Bone, Stripe, Denim, Nylon, Check, Plastic, Reflex, Knit }

/// <summary>Die Stoffe der Garderobe, jeder mit einer Kachel. Nur hinten anfügen.</summary>
public enum Fab : byte
{
    Linen, Hem, // ungefärbt; nur diese beiden nehmen Farbe an
    WoolGray, WoolBrown, WoolCream, WoolMoss, WoolRust, WoolNavy,
    SilkPurple, SilkCrimson, SilkGold, SilkTeal, SilkBlack, SilkWhite,
    Leather, LeatherDark, LeatherTan, LeatherBlack,
    FurBrown, FurWhite, FurGray, FurFox, FurDark,
    Straw, Wood, WoodDark,
    Gold, Silver, Iron, Bronze, Copper,
    Leaf, PetalRed, PetalYellow, PetalBlue, PetalWhite,
    Glass, GlassDark, Bone,
    ClothRed, ClothBlue, ClothGreen, ClothYellow, ClothBlack, ClothWhite,
    Stripes, Oilskin, Garnet, Jade,
    // moderne Kleidung (EpochClothes), Kacheln beim Paket Epochs
    Denim, DenimDark, Topstitch, Workwear, WorkwearDark, Olive, OliveDark, Suiting, SuitingDark, Check, CheckDark, Nylon, NylonDark, Down, DownDark,
    HiVis, HiVisOrange, Reflex, RubberWhite, RubberGreen, PlasticYellow, PlasticBlack, GlassSmoke,
    Knit, KnitHem, Loden, LodenHem, // eigene Wolle (Content/Wool): nehmen Farbe an, Kacheln in WoolTiles
}

/// <summary>
/// Ein Stück der Garderobe: Feld, Schnitt, Stoffe (Hauptstoff, zweiter Stoff, Besatz), Wärme und Hitzeschutz in °C, Haltbarkeit in Punkten (0: nutzt sich nicht ab, wie Schmuck).
/// </summary>
public sealed record Garb(string Key, string Name, int Slot, GarbCut Cut, Fab Main, Fab Second, Fab Trim, float Cold, float Heat, int Durability, Trimming Details = Trimming.None,
    Fashion Look = Fashion.None)
{
    /// <summary>Nimmt es Farbe an? Alles aus ungefärbtem Leinen und aus eigener Wolle.</summary>
    public bool Dyes => Main is Fab.Linen or >= Fab.Knit;

    public bool Has(Trimming t) => (Details & t) != 0;
}

/// <summary>
/// Die Garderobe: Trachten und Alltagskleider über alle Felder, dazu die zwei Felder Gürtel und Anstecker (Vintage Story: waist, emblem). Eine Tabelle, aus der alles andere
/// folgt: Gegenstände 26200–26399, Anstecker aus Schmetterlingen 26400–26499, Rezepte 44000–44999. Die Farbe eines Leinenstücks steht in <see cref="ItemStack.Hue"/>
/// (0: ungefärbt, sonst 1 + <see cref="Dye"/>), auch bei den alten Leinenkleidern. Wärme und Preise richten sich nach Vintage Story, umgerechnet auf unsere Skala.
/// </summary>
public static partial class Wardrobe
{
    public const ushort First = 26200, FirstPin = 26400, End = 26900;
    public const int FirstRecipe = 44000, FirstPinRecipe = 44500;

    /// <summary>Die zwei Felder hinter dem Handgelenk.</summary>
    public const int WaistSlot = 14, EmblemSlot = 15;

    private const int Head = 3, Torso = 4, Legs = 5, Feet = 6, Hands = Garments.HandsSlot, Coat = Garments.CoatSlot, Shoulder = Garments.ShoulderSlot, Face = Garments.FaceSlot;

    /// <summary>Art und Farbton (0xRRGGBB) je <see cref="Fab"/>, in seiner Reihenfolge.</summary>
    public static readonly (Weave Weave, int Rgb)[] Fabrics =
    [
        (Weave.Linen, 0xD3C7A9), (Weave.Linen, 0x9B8A66),
        (Weave.Wool, 0x86827A), (Weave.Wool, 0x6E5238), (Weave.Wool, 0xCDBFA0), (Weave.Wool, 0x5F6B40), (Weave.Wool, 0x9A5433), (Weave.Wool, 0x34425E),
        (Weave.Silk, 0x5F3570), (Weave.Silk, 0x8E2230), (Weave.Silk, 0xC79A3C), (Weave.Silk, 0x23656B), (Weave.Silk, 0x2B2833), (Weave.Silk, 0xE9E3D6),
        (Weave.Leather, 0x7B5230), (Weave.Leather, 0x4C3322), (Weave.Leather, 0xAD8454), (Weave.Leather, 0x2C2724),
        (Weave.Fur, 0x6B4A2F), (Weave.Fur, 0xE8E3D6), (Weave.Fur, 0x8E8B86), (Weave.Fur, 0xB9622C), (Weave.Fur, 0x3B312B),
        (Weave.Straw, 0xD3B263), (Weave.Wood, 0xB98A55), (Weave.Wood, 0x7B5434),
        (Weave.Metal, 0xD4AC4A), (Weave.Metal, 0xC3C6CA), (Weave.Metal, 0x6A6D72), (Weave.Metal, 0xA5814A), (Weave.Metal, 0xB8714A),
        (Weave.Petal, 0x5E8A3C), (Weave.Petal, 0xC23B34), (Weave.Petal, 0xE6C13C), (Weave.Petal, 0x4F6FC0), (Weave.Petal, 0xF0EEE4),
        (Weave.Glass, 0xBFD8DA), (Weave.Glass, 0x2F3B36), (Weave.Bone, 0xDCD0B0),
        (Weave.Linen, 0xA6352C), (Weave.Linen, 0x3B5C8E), (Weave.Linen, 0x4D7040), (Weave.Linen, 0xD0A236), (Weave.Linen, 0x35323A), (Weave.Linen, 0xE4DDCB),
        (Weave.Stripe, 0xE4DDCB), (Weave.Leather, 0xCF9F2E), (Weave.Glass, 0x9A2630), (Weave.Glass, 0x4E8A62),
        (Weave.Denim, 0x3F5F92), (Weave.Denim, 0x2A3F66), (Weave.Linen, 0xCE8F3C), (Weave.Linen, 0x57606C), (Weave.Linen, 0x2F343C), (Weave.Linen, 0x6B6D47), (Weave.Linen, 0x4B4D33),
        (Weave.Wool, 0x3E4454), (Weave.Wool, 0x2A2E3A), (Weave.Check, 0xA8332B), (Weave.Check, 0x7C2622), (Weave.Nylon, 0x1F7F9C), (Weave.Nylon, 0x14566C), (Weave.Nylon, 0xC2482E),
        (Weave.Nylon, 0x8E3220), (Weave.Nylon, 0xD6F02C), (Weave.Nylon, 0xF47A24), (Weave.Reflex, 0xD2D8DC), (Weave.Plastic, 0xE8E6DE), (Weave.Plastic, 0x3E6145),
        (Weave.Plastic, 0xF2C022), (Weave.Plastic, 0x292B30), (Weave.Glass, 0x22252C),
        (Weave.Knit, 0xDED3BC), (Weave.Knit, 0xC6B99E), (Weave.Wool, 0xD8CCB3), (Weave.Wool, 0xCCC0A8), // Paket Wool: Strick, Strickbund, Loden, Lodensaum; gemalt in TextureAtlas.Wool.cs
    ];

    /// <summary>Alle Stücke; die Stelle ist die Kennung ab <see cref="First"/>: nur hinten anfügen.</summary>
    public static readonly Garb[] All =
    [
        // ---------------- Bauer ----------------
        new("peasant_smock", "Bauernkittel", Torso, GarbCut.Shirt, Fab.Linen, Fab.Hem, Fab.Hem, 5, 3, 300, Trimming.Wide | Trimming.Laced | Trimming.Long | Trimming.Cuff),
        new("peasant_trousers", "Bauernhose", Legs, GarbCut.Trousers, Fab.WoolBrown, Fab.WoolRust, Fab.LeatherDark, 5, 0, 320, Trimming.Patched | Trimming.Wide),
        new("peasant_coif", "Bundhaube", Head, GarbCut.Coif, Fab.Linen, Fab.Hem, Fab.Hem, 2, 2, 250),
        new("headscarf", "Kopftuch", Head, GarbCut.Headscarf, Fab.Linen, Fab.Hem, Fab.Hem, 2, 4, 250),
        new("peasant_apron", "Bauernschürze", WaistSlot, GarbCut.Apron, Fab.Linen, Fab.Hem, Fab.Hem, 0.5f, 0, 250),
        new("wooden_clogs", "Holzschuhe", Feet, GarbCut.Clogs, Fab.Wood, Fab.WoodDark, Fab.Straw, 2, 0, 350),
        // ---------------- Hirte ----------------
        new("shepherd_cowl", "Hirtenkapuze", Head, GarbCut.Cowl, Fab.WoolGray, Fab.WoolBrown, Fab.Leather, 4, 1, 300),
        new("shepherd_tunic", "Hirtentunika", Torso, GarbCut.Shirt, Fab.WoolCream, Fab.WoolBrown, Fab.Leather, 6, 1, 300, Trimming.Long | Trimming.Belted | Trimming.Cuff),
        new("shepherd_trousers", "Hirtenhose", Legs, GarbCut.Trousers, Fab.WoolGray, Fab.WoolBrown, Fab.LeatherDark, 6, 0, 300),
        new("shepherd_sandals", "Riemensandalen", Feet, GarbCut.Sandals, Fab.Leather, Fab.LeatherDark, Fab.Bronze, 1, 2, 250),
        new("loden_cloak", "Lodenumhang", Shoulder, GarbCut.Cloak, Fab.WoolBrown, Fab.WoolGray, Fab.Bone, 6, 1, 350, Trimming.Hooded | Trimming.Long),
        new("rope_belt", "Strickgürtel", WaistSlot, GarbCut.Rope, Fab.Hem, Fab.Hem, Fab.Linen, 0, 0, 0),
        // ---------------- Jäger der Kälte ----------------
        new("frost_cap", "Frostjägermütze", Head, GarbCut.FurCap, Fab.FurGray, Fab.FurWhite, Fab.LeatherDark, 7, 0, 450),
        new("frost_shirt", "Frostjägerhemd", Torso, GarbCut.Shirt, Fab.LeatherTan, Fab.FurGray, Fab.ClothRed, 9, 0, 450, Trimming.Long | Trimming.FurTrim | Trimming.Belted | Trimming.Cuff),
        new("frost_trousers", "Frostjägerhose", Legs, GarbCut.Trousers, Fab.FurGray, Fab.LeatherTan, Fab.LeatherDark, 10, 0, 450, Trimming.Laced),
        new("frost_boots", "Frostjägerstiefel", Feet, GarbCut.Boot, Fab.FurGray, Fab.FurWhite, Fab.LeatherDark, 7, 0, 450, Trimming.Long | Trimming.FurTrim | Trimming.Laced),
        new("frost_mittens", "Frostjägerfäustlinge", Hands, GarbCut.Mittens, Fab.FurGray, Fab.FurWhite, Fab.LeatherDark, 4, 0, 450),
        new("frost_coat", "Frostjägermantel", Coat, GarbCut.Coat, Fab.FurGray, Fab.FurWhite, Fab.LeatherDark, 17, 0, 500, Trimming.Long | Trimming.FurTrim | Trimming.Hooded | Trimming.Belted),
        new("snow_goggles", "Schneebrille aus Knochen", Face, GarbCut.Goggles, Fab.Bone, Fab.ClothBlack, Fab.LeatherDark, 0.5f, 0, 200),
        new("wool_mask", "Wollenes Halswärmertuch", Face, GarbCut.ScarfMask, Fab.WoolNavy, Fab.WoolGray, Fab.WoolGray, 2, 0, 250),
        // ---------------- Kaufmann ----------------
        new("merchant_beret", "Kaufmannsbarett", Head, GarbCut.Beret, Fab.WoolMoss, Fab.WoolBrown, Fab.Gold, 3, 1, 300, Trimming.Feather),
        new("merchant_doublet", "Kaufmannswams", Torso, GarbCut.Shirt, Fab.WoolMoss, Fab.ClothWhite, Fab.Gold, 6, 0, 350, Trimming.Buttons | Trimming.Collar | Trimming.Cuff),
        new("merchant_hose", "Beinlinge", Legs, GarbCut.Trousers, Fab.WoolBrown, Fab.WoolMoss, Fab.LeatherDark, 4, 1, 300, Trimming.Tight),
        new("merchant_robe", "Kaufmannsschaube", Coat, GarbCut.Coat, Fab.SilkCrimson, Fab.FurBrown, Fab.Gold, 11, 0, 400, Trimming.Open | Trimming.FurTrim | Trimming.Long),
        new("merchant_belt", "Geldgürtel", WaistSlot, GarbCut.Belt, Fab.Leather, Fab.LeatherTan, Fab.Gold, 0, 0, 0, Trimming.Pouches),
        new("merchant_shoes", "Halbschuhe", Feet, GarbCut.Shoe, Fab.Leather, Fab.LeatherDark, Fab.Bronze, 2, 0, 350, Trimming.Laced),
        // ---------------- Adel ----------------
        new("noble_beret", "Samtbarett", Head, GarbCut.Beret, Fab.SilkPurple, Fab.SilkGold, Fab.Gold, 2, 1, 350, Trimming.Feather),
        new("noble_shirt", "Seidenhemd", Torso, GarbCut.Shirt, Fab.SilkWhite, Fab.SilkGold, Fab.Gold, 4, 4, 350, Trimming.Puffed | Trimming.Collar | Trimming.Cuff),
        new("noble_breeches", "Samtkniehose", Legs, GarbCut.Trousers, Fab.SilkPurple, Fab.SilkWhite, Fab.SilkGold, 4, 1, 350, Trimming.Short | Trimming.Puffed),
        new("noble_shoes", "Schnallenschuhe", Feet, GarbCut.Shoe, Fab.LeatherBlack, Fab.LeatherDark, Fab.Silver, 2, 0, 350, Trimming.Buckle),
        new("noble_mantle", "Hermelinmantel", Shoulder, GarbCut.Cloak, Fab.SilkCrimson, Fab.FurWhite, Fab.Gold, 8, 0, 450, Trimming.FurTrim | Trimming.Long),
        new("silk_gloves", "Seidenhandschuhe", Hands, GarbCut.Gloves, Fab.SilkWhite, Fab.SilkGold, Fab.SilkGold, 1, 1, 250),
        new("noble_gown", "Festkleid", Torso, GarbCut.Dress, Fab.SilkTeal, Fab.SilkWhite, Fab.SilkGold, 6, 2, 350, Trimming.Long | Trimming.Puffed | Trimming.Belted | Trimming.Open),
        new("noble_sash", "Prunkschärpe", Shoulder, GarbCut.Sash, Fab.SilkCrimson, Fab.SilkGold, Fab.Gold, 0.5f, 0, 300),
        new("gold_belt", "Goldener Gliedergürtel", WaistSlot, GarbCut.Chain, Fab.Gold, Fab.Garnet, Fab.Gold, 0, 0, 0),
        new("ruff", "Halskrause", Shoulder, GarbCut.Ruff, Fab.SilkWhite, Fab.ClothWhite, Fab.SilkWhite, 1, 0, 250),
        // ---------------- Schmied ----------------
        new("smith_cap", "Lederkappe", Head, GarbCut.Cap, Fab.LeatherDark, Fab.Leather, Fab.Iron, 2, 1, 400),
        new("smith_apron", "Schmiedeschürze", Shoulder, GarbCut.BibApron, Fab.Leather, Fab.LeatherDark, Fab.Iron, 2, 6, 450),
        new("smith_gloves", "Stulpenhandschuhe", Hands, GarbCut.Gloves, Fab.LeatherDark, Fab.Leather, Fab.Iron, 2, 3, 400, Trimming.Long),
        new("smith_goggles", "Schmiedebrille", Face, GarbCut.Goggles, Fab.LeatherDark, Fab.GlassDark, Fab.Bronze, 0.5f, 2, 300, Trimming.Wide),
        new("work_boots", "Arbeitsstiefel", Feet, GarbCut.Boot, Fab.LeatherDark, Fab.Leather, Fab.Iron, 3, 0, 450, Trimming.Laced),
        new("broad_belt", "Breiter Ledergürtel", WaistSlot, GarbCut.Belt, Fab.LeatherDark, Fab.Leather, Fab.Iron, 0, 0, 0, Trimming.Wide),
        // ---------------- Seemann ----------------
        new("sailor_shirt", "Ringelhemd", Torso, GarbCut.Shirt, Fab.Stripes, Fab.ClothBlue, Fab.ClothBlue, 4, 3, 300, Trimming.Striped),
        new("sailor_trousers", "Schlaghose", Legs, GarbCut.Trousers, Fab.WoolNavy, Fab.ClothBlack, Fab.Bronze, 5, 1, 300, Trimming.Pointed | Trimming.Buttons),
        new("knit_cap", "Strickmütze", Head, GarbCut.KnitCap, Fab.WoolRust, Fab.WoolCream, Fab.WoolCream, 4, 0, 300),
        new("southwester", "Südwester", Head, GarbCut.BroadHat, Fab.Oilskin, Fab.Oilskin, Fab.LeatherDark, 2, 1, 350, Trimming.Short),
        new("oilskin_coat", "Ölmantel", Coat, GarbCut.Coat, Fab.Oilskin, Fab.LeatherTan, Fab.Bone, 8, 0, 400, Trimming.Buttons | Trimming.Collar | Trimming.Long),
        new("sea_boots", "Seestiefel", Feet, GarbCut.Boot, Fab.LeatherBlack, Fab.LeatherDark, Fab.LeatherDark, 4, 0, 450, Trimming.Long),
        new("neckerchief", "Halstuch", Shoulder, GarbCut.Neckerchief, Fab.Linen, Fab.Hem, Fab.Hem, 1, 1, 250),
        // ---------------- Narr ----------------
        new("jester_cap", "Narrenkappe", Head, GarbCut.Jester, Fab.ClothRed, Fab.ClothYellow, Fab.Gold, 2, 1, 300, Trimming.Bells),
        new("jester_doublet", "Narrenwams", Torso, GarbCut.Shirt, Fab.ClothRed, Fab.ClothYellow, Fab.Gold, 4, 1, 300, Trimming.Parti | Trimming.Buttons | Trimming.Cuff),
        new("jester_hose", "Narrenhose", Legs, GarbCut.Trousers, Fab.ClothRed, Fab.ClothYellow, Fab.Gold, 4, 1, 300, Trimming.Parti | Trimming.Tight),
        new("jester_shoes", "Schnabelschuhe", Feet, GarbCut.Shoe, Fab.ClothYellow, Fab.ClothRed, Fab.Gold, 1.5f, 0, 300, Trimming.Pointed | Trimming.Bells),
        new("jester_collar", "Schellenkragen", Shoulder, GarbCut.Points, Fab.ClothYellow, Fab.ClothRed, Fab.Gold, 1, 0, 300, Trimming.Bells),
        // ---------------- Alltag, Reise, Werkstatt ----------------
        new("linen_tunic", "Leinentunika", Torso, GarbCut.Shirt, Fab.Linen, Fab.Hem, Fab.Leather, 4, 3, 300, Trimming.Long | Trimming.Short | Trimming.Belted),
        new("linen_dress", "Leinenkleid", Torso, GarbCut.Dress, Fab.Linen, Fab.Hem, Fab.Leather, 5, 4, 300, Trimming.Long | Trimming.Laced),
        new("linen_skirt", "Leinenrock", Legs, GarbCut.Skirt, Fab.Linen, Fab.Hem, Fab.Hem, 3, 3, 300),
        new("stockings", "Strumpfhose", Legs, GarbCut.Trousers, Fab.Linen, Fab.Hem, Fab.Hem, 3, 2, 250, Trimming.Tight),
        new("wool_vest", "Wollweste", Torso, GarbCut.Vest, Fab.WoolRust, Fab.ClothWhite, Fab.Bone, 7, 0, 350, Trimming.Buttons),
        new("leather_vest", "Lederweste", Torso, GarbCut.Vest, Fab.Leather, Fab.ClothWhite, Fab.LeatherDark, 5, 0, 400, Trimming.Laced),
        new("wool_shirt", "Wollhemd", Torso, GarbCut.Shirt, Fab.WoolGray, Fab.WoolBrown, Fab.Bone, 8, 0, 350, Trimming.Collar | Trimming.Buttons | Trimming.Cuff),
        new("wool_trousers", "Wollhose", Legs, GarbCut.Trousers, Fab.WoolBrown, Fab.LeatherDark, Fab.LeatherDark, 7, 0, 350),
        new("riding_breeches", "Reithose", Legs, GarbCut.Trousers, Fab.LeatherTan, Fab.LeatherDark, Fab.LeatherDark, 5, 0, 450, Trimming.Patched),
        new("wool_jacket", "Walkjacke", Coat, GarbCut.Coat, Fab.WoolMoss, Fab.WoolBrown, Fab.Bone, 10, 0, 400, Trimming.Short | Trimming.Buttons | Trimming.Collar),
        new("travel_robe", "Reiserobe", Coat, GarbCut.Coat, Fab.WoolBrown, Fab.WoolCream, Fab.LeatherDark, 9, 2, 350, Trimming.Long | Trimming.Hooded | Trimming.Belted),
        new("scholar_robe", "Gelehrtenrobe", Coat, GarbCut.Coat, Fab.SilkBlack, Fab.SilkGold, Fab.SilkGold, 8, 1, 350, Trimming.Long | Trimming.Open | Trimming.Collar),
        new("felt_hat", "Filzhut", Head, GarbCut.BroadHat, Fab.WoolBrown, Fab.LeatherDark, Fab.Bronze, 3, 5, 350, Trimming.Feather),
        new("forester_hat", "Försterhut", Head, GarbCut.PointedHat, Fab.WoolMoss, Fab.LeatherDark, Fab.PetalRed, 3, 2, 350, Trimming.Feather),
        new("flower_wreath", "Blütenkranz", Head, GarbCut.Wreath, Fab.Leaf, Fab.PetalYellow, Fab.PetalRed, 0.5f, 0, 60),
        new("leather_shoes", "Lederschuhe", Feet, GarbCut.Shoe, Fab.LeatherTan, Fab.LeatherDark, Fab.LeatherDark, 3, 0, 350),
        new("cuffed_boots", "Stulpenstiefel", Feet, GarbCut.Boot, Fab.Leather, Fab.LeatherTan, Fab.Bronze, 4, 0, 450, Trimming.Long | Trimming.Cuff | Trimming.Buckle),
        new("wool_scarf", "Wollschal", Shoulder, GarbCut.Scarf, Fab.WoolRust, Fab.WoolCream, Fab.WoolCream, 3, 0, 300),
        new("shawl", "Schultertuch", Shoulder, GarbCut.Shawl, Fab.Linen, Fab.Hem, Fab.Hem, 2, 2, 300),
        new("linen_mantle", "Reiseumhang", Shoulder, GarbCut.Cloak, Fab.Linen, Fab.Hem, Fab.Bronze, 3, 3, 300, Trimming.Short),
        new("wool_mittens", "Wollfäustlinge", Hands, GarbCut.Mittens, Fab.WoolNavy, Fab.WoolCream, Fab.WoolCream, 2.5f, 0, 300),
        new("linen_cuffs", "Leinenmanschetten", Hands, GarbCut.Cuffs, Fab.Linen, Fab.Hem, Fab.Hem, 0.5f, 0, 250),
        new("leather_belt", "Ledergürtel", WaistSlot, GarbCut.Belt, Fab.Leather, Fab.LeatherDark, Fab.Bronze, 0, 0, 0),
        new("cloth_belt", "Bauchbinde", WaistSlot, GarbCut.ClothBelt, Fab.Linen, Fab.Hem, Fab.Hem, 0.5f, 0, 250),
        new("coin_scarf", "Münztuch", WaistSlot, GarbCut.CoinScarf, Fab.ClothRed, Fab.ClothRed, Fab.Gold, 0.5f, 0, 300),
        // ---------------- Gesicht ----------------
        new("eye_patch", "Augenklappe", Face, GarbCut.EyePatch, Fab.LeatherBlack, Fab.LeatherDark, Fab.LeatherDark, 0.25f, 0, 200),
        new("head_bandage", "Kopfverband", Face, GarbCut.Bandage, Fab.Linen, Fab.Hem, Fab.ClothRed, 0.25f, 0, 150),
        new("spectacles", "Brille", Face, GarbCut.Goggles, Fab.Silver, Fab.Glass, Fab.Silver, 0.25f, 0, 200, Trimming.Tight),
        new("fox_mask", "Fuchsmaske", Face, GarbCut.Beast, Fab.FurFox, Fab.FurWhite, Fab.FurDark, 0.5f, 0, 200),
        new("wolf_mask", "Wolfsmaske", Face, GarbCut.Beast, Fab.FurGray, Fab.FurWhite, Fab.FurDark, 0.5f, 0, 200),
        new("hare_mask", "Hasenmaske", Face, GarbCut.Beast, Fab.FurBrown, Fab.FurWhite, Fab.PetalRed, 0.5f, 0, 200),
        new("owl_mask", "Eulenmaske", Face, GarbCut.Beast, Fab.FurBrown, Fab.Bone, Fab.Gold, 0.5f, 0, 200),
        new("stag_mask", "Hirschmaske", Face, GarbCut.Beast, Fab.FurBrown, Fab.FurWhite, Fab.Bone, 0.5f, 0, 200),
        new("golden_mask", "Goldene Festmaske", Face, GarbCut.Domino, Fab.Gold, Fab.SilkPurple, Fab.Garnet, 0.25f, 0, 200),
        // ---------------- Anstecker ----------------
        new("bronze_fibula", "Bronzefibel", EmblemSlot, GarbCut.Fibula, Fab.Bronze, Fab.Bronze, Fab.Bronze, 0, 0, 0),
        new("silver_fibula", "Silberfibel", EmblemSlot, GarbCut.Fibula, Fab.Silver, Fab.Jade, Fab.Silver, 0, 0, 0),
        new("garnet_brooch", "Brosche mit rotem Stein", EmblemSlot, GarbCut.Brooch, Fab.Gold, Fab.Garnet, Fab.Gold, 0, 0, 0),
        new("jade_brooch", "Brosche mit grünem Stein", EmblemSlot, GarbCut.Brooch, Fab.Silver, Fab.Jade, Fab.Silver, 0, 0, 0),
        new("silver_star", "Silberstern", EmblemSlot, GarbCut.Star, Fab.Silver, Fab.Silver, Fab.Gold, 0, 0, 0),
        new("sun_pin", "Sonnennadel", EmblemSlot, GarbCut.Sun, Fab.Gold, Fab.Copper, Fab.Gold, 0, 0, 0),
        new("falcon_pin", "Falkennadel", EmblemSlot, GarbCut.Bird, Fab.Bronze, Fab.Gold, Fab.Garnet, 0, 0, 0),
        new("lily_pin", "Liliennadel", EmblemSlot, GarbCut.Lily, Fab.Silver, Fab.Gold, Fab.Gold, 0, 0, 0),
        new("feather_pin", "Federanstecker", EmblemSlot, GarbCut.Feather, Fab.PetalWhite, Fab.LeatherDark, Fab.Copper, 0, 0, 0),
        new("flower_pin", "Blumenanstecker", EmblemSlot, GarbCut.Flower, Fab.PetalBlue, Fab.PetalYellow, Fab.Leaf, 0, 0, 0),
        new("anchor_pin", "Ankernadel", EmblemSlot, GarbCut.Anchor, Fab.Iron, Fab.Silver, Fab.Iron, 0, 0, 0),
        new("guild_seal", "Zunftsiegel", EmblemSlot, GarbCut.Seal, Fab.ClothRed, Fab.Gold, Fab.ClothRed, 0, 0, 0),
    ];

    // ---------------- Kennungen ----------------

    public static ushort Of(int index) => (ushort)(First + index);

    private static readonly Dictionary<string, ushort> ByKey = All.Select((g, i) => (g.Key, Id: Of(i)))
        .Concat(EpochClothes.All.Select((g, i) => (g.Key, Id: EpochClothes.Of(i))))
        .Concat(Wool.WoolClothes.Ids.Select(id => (Wool.WoolClothes.Info(id)!.Key, Id: id)))
        .Concat(DustClothes.Ids.Select(id => (DustClothes.Info(id)!.Key, Id: id))).ToDictionary(p => p.Key, p => p.Id, System.StringComparer.Ordinal);

    /// <summary>Kennung zum Kennwort (etwa „felt_hat“).</summary>
    public static ushort Of(string key) => ByKey[key];

    /// <summary>Der Anstecker aus einem Falter dieser Art.</summary>
    public static ushort PinOf(int species) => (ushort)(FirstPin + species);

    /// <summary>Aus welchem Falter dieser Anstecker ist, sonst null.</summary>
    public static int? PinSpecies(ushort id) => id >= FirstPin && id < FirstPin + Butterflies.All.Length ? id - FirstPin : null;

    private static readonly Garb[] Pins =
        [.. Butterflies.All.Select(s => new Garb("pin_" + s.Key, $"Anstecker „{s.Name}“", EmblemSlot, GarbCut.Butterfly, Fab.Copper, Fab.Copper, Fab.Copper, 0, 0, 0))];

    /// <summary>Das Stück zu einer Kennung, auch zu einem Anstecker aus einem Falter; sonst null.</summary>
    public static Garb? Info(ushort id) => id >= First && id < First + All.Length ? All[id - First] : PinSpecies(id) is { } s ? Pins[s] : EpochClothes.Info(id) ?? Wool.WoolClothes.Info(id) ?? DustClothes.Info(id);

    public static bool Is(ushort id) => Info(id) is not null;

    /// <summary>Kennungen aller Stücke, zuletzt die Falter und was aus eigener Wolle ist.</summary>
    public static IEnumerable<ushort> Ids => Enumerable.Range(0, All.Length).Select(Of).Concat(Enumerable.Range(0, Pins.Length).Select(PinOf)).Concat(Wool.WoolClothes.Ids);

    public static int Tile(Fab f) => f >= Fab.Knit ? Wool.WoolTiles.Of(f) : f > Fab.Jade ? EpochTiles.Tile(EpochTiles.Fabric + (int)f - (int)Fab.Jade - 1) : ContentPacks.Of(ContentId.Clothing).FirstTile + (int)f;

    public static IEnumerable<ItemDef> Defs() => Defs(Ids);

    public static IEnumerable<ItemDef> Defs(IEnumerable<ushort> ids)
    {
        foreach (ushort id in ids)
        {
            var g = Info(id)!;
            var piece = g.Slot switch { Head or Face => ArmorPiece.Helmet, Legs => ArmorPiece.Legs, Feet => ArmorPiece.Boots, _ => ArmorPiece.Chest };
            yield return new ItemDef(id, "garb_" + g.Key, g.Name, Tile(g.Main), Armor: g.Durability == 0 ? null : new ArmorInfo(piece, 0, g.Durability, g.Cold, g.Heat));
        }
    }

    // ---------------- Regen ----------------

    /// <summary>Anteil des Regens, den ein Stück abhält (Vintage Story: Hüte 85 bis 90 %, sonstige Kopfbedeckung 50 %, Umhänge 80 %).</summary>
    public static double Rain(ushort id) => Info(id) is not { } g ? 0 : g.Look != Fashion.None ? EpochClothes.Rain(g) : g.Main == Fab.Oilskin ? 0.9 : g.Cut switch
    {
        GarbCut.BroadHat or GarbCut.PointedHat => 0.85,
        GarbCut.Cloak or GarbCut.Shawl => 0.8,
        GarbCut.Cowl or GarbCut.FurCap or GarbCut.Beret or GarbCut.Cap or GarbCut.Headscarf => 0.5,
        GarbCut.Coat when g.Has(Trimming.Hooded) => 0.8,
        _ => 0,
    };
}
