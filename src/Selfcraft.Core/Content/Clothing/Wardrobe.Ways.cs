using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Wie man an die Garderobe kommt: Leinen, Leder und Fell näht jeder selbst (die Rezepte folgen Vintage Story, dort sind manche einer Klasse vorbehalten), aus Wolle ebenso
/// (<see cref="Wool.WoolClothes"/>), aus Seide (Paket Dyeing) auch das meiste vom Adel, und Feines liegt in Schatzkrügen und morschen Kleiderschränken alter Ruinen.
/// </summary>
public static partial class Wardrobe
{
    /// <summary>
    /// Ein Rezept: Zeilen mit „/“, „_“ leer, „T“ das Werkzeug. L Leinen jeder Farbe, W R B Y G O K gefärbtes Leinen (weiß, rot, blau, gelb, grün, braun, schwarz), Z Zwirn,
    /// M Seil, H Rohfell, E Leder, N Nägel, F Feder, X Bienenwachs; weitere Buchstaben und Mengen über eins stehen dabei.
    /// </summary>
    private sealed record Sewn(string Key, string Lay, ToolKind Tool = ToolKind.None, string Many = "", params (char Mark, ushort Item)[] Goods);

    private static Sewn[] SewnList()
    {
        const ToolKind knife = ToolKind.Knife, hammer = ToolKind.Hammer;
        ushort silver = Forging.Plate(Metal.Silver), gold = Forging.Plate(Metal.Gold), bronze = ItemIds.BronzePlate, iron = ItemIds.IronPlate;
        ushort Paint(Dye d) => ItemIds.DyeOf(d);
        return
        [
            // Bauer
            new("peasant_smock", "LZL/LLL"),
            new("peasant_trousers", "O_O/OZO"),
            new("peasant_coif", "LZ/LL"),
            new("headscarf", "LL/_L"),
            new("peasant_apron", "LZ/L_"),
            new("wooden_clogs", "gTg/b_b", knife, "b2", ('g', ItemIds.DryGrass), ('b', Items.Recipes.AnyBoard)),
            // Hirte: das meiste ist Wolle (Content/Wool)
            new("shepherd_sandals", "Z_Z/E_E"),
            new("rope_belt", "MZ"),
            // Jäger der Kälte
            new("frost_cap", "HTH/HZH", knife),
            new("frost_shirt", "HHR/HHT", knife, "H2"),
            new("frost_trousers", "HTH/HRH/Z_Z", knife),
            new("frost_boots", "HTH/EZE", knife, "H2"),
            new("frost_mittens", "HTH/_R_", knife, "H2"),
            new("frost_coat", "HTH/HRH/HHH", knife, "H2"),
            new("snow_goggles", "oTo/_Z_", knife, "", ('o', ItemIds.Bone)),
            // Kaufmann
            new("merchant_belt", "ENE/_E_"),
            new("merchant_shoes", "ETE/EZE", knife),
            // Adel
            new("ruff", "WZW/_W_"),
            // Schmied
            new("smith_cap", "ETE", knife),
            new("smith_apron", "_Z_/ETE/EEE", knife),
            new("smith_gloves", "ETE/E_E", knife),
            new("smith_goggles", "gZg/_E_", ToolKind.None, "", ('g', ItemIds.Glass)),
            new("work_boots", "ETE/ENE", knife),
            new("broad_belt", "EEE/_N_"),
            // Seemann
            new("sailor_shirt", "WBW/BWB"),
            new("sailor_trousers", "BZB/B_B"),
            new("southwester", "_Y_/YXY"),
            new("oilskin_coat", "YXY/YYY/YXY"),
            new("sea_boots", "ETE/EXE", knife, "E2"),
            new("neckerchief", "L_L/_L_"),
            // Narr
            new("jester_cap", "R_Y/RNY"),
            new("jester_doublet", "RZY/RRY/YYR"),
            new("jester_hose", "RZY/R_Y"),
            new("jester_shoes", "Y_R/E_E"),
            new("jester_collar", "RYR/YNY"),
            // Alltag
            new("linen_tunic", "LLL/LEL"),
            new("linen_dress", "LZL/LLL/LLL"),
            new("linen_skirt", "LLL/LZL"),
            new("stockings", "L_L/L_L"),
            new("leather_vest", "E_E/EZE", ToolKind.None, "E2"),
            new("riding_breeches", "ETE/E_E/Z_Z", knife),
            new("travel_robe", "O_O/OLO/OEO"),
            new("scholar_robe", "K_K/KYK/KYK"),
            new("flower_wreath", "gpg/pZp", ToolKind.None, "", ('g', DyeItems.Buttercup), ('p', DyeItems.Poppy)),
            new("leather_shoes", "ETE/Z_Z", knife),
            new("shawl", "LLL/ZLZ"),
            new("linen_mantle", "LNL/LLL"),
            new("linen_cuffs", "L_L/Z_Z"),
            new("leather_belt", "EEN"),
            new("cloth_belt", "LLL"),
            new("coin_scarf", "RRR/cZc", ToolKind.None, "c2", ('c', Trade.TradeIds.Coin)),
            // Gesicht
            new("eye_patch", "ZZ/E_"),
            new("head_bandage", "L/L/L"),
            new("spectacles", "gpg/_T_", hammer, "", ('g', ItemIds.Glass), ('p', silver)),
            new("fox_mask", "HTH/cZH", knife, "", ('c', Paint(Dye.Orange))),
            new("wolf_mask", "HTH/cZH", knife, "", ('c', Paint(Dye.Gray))),
            new("hare_mask", "HTH/cZH", knife, "", ('c', Paint(Dye.White))),
            new("owl_mask", "FTF/FZF", knife, "F4"),
            new("stag_mask", "aTa/HZH", knife, "", ('a', ItemIds.Antler)),
            // Anstecker
            new("bronze_fibula", "Tp/_N", hammer, "", ('p', bronze)),
            new("silver_fibula", "Tp/_N", hammer, "", ('p', silver)),
            new("jade_brooch", "Tp/eN", hammer, "", ('p', silver), ('e', OreIds.Emerald)),
            new("silver_star", "Tp/N_", hammer, "", ('p', silver)),
            new("sun_pin", "Tp/_N", hammer, "", ('p', gold)),
            new("anchor_pin", "Tp/_N", hammer, "", ('p', iron)),
            new("feather_pin", "F/N", ToolKind.None, "F2"),
            new("flower_pin", "f/N", ToolKind.None, "", ('f', DyeItems.Cornflower)),
            new("guild_seal", "XR/_N"),
            // Paket Dyeing: aus selbst gewebter Seide; was eine feste Farbe hat, braucht den Farbstoff dazu
            new("noble_shirt", "SYS/SSS", ToolKind.None, "", ('S', DyeingIds.SilkCloth), ('Y', DyeingIds.SilkThread)),
            new("silk_gloves", "S_S/Y_Y", ToolKind.None, "", ('S', DyeingIds.SilkCloth), ('Y', DyeingIds.SilkThread)),
            new("noble_beret", "SSS/cF_", ToolKind.None, "", ('S', DyeingIds.SilkCloth), ('c', Paint(Dye.Purple))),
            new("noble_breeches", "ScS/S_S", ToolKind.None, "", ('S', DyeingIds.SilkCloth), ('c', Paint(Dye.Purple))),
            new("noble_gown", "SYS/ScS/SSS", ToolKind.None, "", ('S', DyeingIds.SilkCloth), ('Y', DyeingIds.SilkThread), ('c', Paint(Dye.Green))),
            new("noble_sash", "Sc_/_SS", ToolKind.None, "", ('S', DyeingIds.SilkCloth), ('c', Paint(Dye.Red))),
            new("merchant_robe", "ScS/SHS/SHS", ToolKind.None, "", ('S', DyeingIds.SilkCloth), ('c', Paint(Dye.Red))),
            new("noble_mantle", "HHH/ScS/SSS", ToolKind.None, "", ('S', DyeingIds.SilkCloth), ('c', Paint(Dye.Red))),
        ];
    }

    private static ushort Good(char mark, Sewn s) => s.Goods.FirstOrDefault(g => g.Mark == mark) is { Item: not 0 } own ? own.Item : mark switch
    {
        'L' => Items.Recipes.AnyLinen,
        'W' => ItemIds.LinenOf(Dye.White),
        'R' => ItemIds.LinenOf(Dye.Red),
        'B' => ItemIds.LinenOf(Dye.Blue),
        'Y' => ItemIds.LinenOf(Dye.Yellow),
        'G' => ItemIds.LinenOf(Dye.Green),
        'O' => ItemIds.LinenOf(Dye.Brown),
        'K' => ItemIds.LinenOf(Dye.Black),
        'Z' => ItemIds.Cordage,
        'M' => ItemIds.Rope,
        'H' => ItemIds.Hide,
        'E' => ItemIds.Leather,
        'N' => Items.Recipes.AnyNails,
        'F' => ItemIds.Feather,
        'X' => ItemIds.Beeswax,
        _ => throw new System.InvalidOperationException($"Garderobe {s.Key}: Zutat {mark}"),
    };

    /// <summary>Die Rezepte: 44000 + Stelle des Stücks, die Schmetterlinge ab 44500 (Vintage Story kennt für sie nur den Fund).</summary>
    public static IEnumerable<Recipe> Recipes()
    {
        foreach (var s in SewnList())
        {
            var marks = s.Lay.Where(c => char.IsLetter(c) && c != 'T').ToArray();
            int Many(char c) => s.Many.IndexOf(c) is var at && at >= 0 ? s.Many[at + 1] - '0' : 1;
            ushort id = Of(s.Key);
            yield return new Recipe(FirstRecipe + id - First, new ItemStack(id, 1), [.. marks.Select(c => Good(c, s))], s.Tool)
            {
                Shape = string.Concat(s.Lay.Select(c => char.IsLetter(c) && c != 'T' ? '#' : c)),
                Amounts = marks.All(c => Many(c) == 1) ? null : [.. marks.Select(Many)],
            };
        }
        for (int k = 0; k < Pins.Length; k++)
            yield return new Recipe(FirstPinRecipe + k, new ItemStack(PinOf(k), 1), [Entities.Butterflies.ItemOf(k), ItemIds.Resin, Items.Recipes.AnyNails]) { Shape = "#/#/#" };
    }

    // ---------------- Funde (Aussichten vorläufig von Claude) ----------------

    private static readonly string[] Finery =
    [
        "noble_beret", "noble_shirt", "noble_breeches", "noble_shoes", "noble_mantle", "silk_gloves", "noble_gown", "noble_sash", "gold_belt", "merchant_robe",
        "golden_mask", "garnet_brooch", "falcon_pin", "lily_pin", "silver_star", "sun_pin",
    ];

    private static readonly string[] Everyday =
    [
        "shepherd_cowl", "shepherd_tunic", "shepherd_trousers", "loden_cloak", "merchant_beret", "merchant_doublet", "merchant_hose", "merchant_shoes", "knit_cap",
        "wool_vest", "wool_shirt", "wool_trousers", "wool_jacket", "felt_hat", "forester_hat", "cuffed_boots", "wool_scarf", "wool_mittens", "wool_mask", "jester_cap",
        "jester_shoes", "spectacles", "bronze_fibula", "leather_belt",
    ];

    /// <summary>Alte Gefäße mit Schätzen: Seide, Samt und Broschen, jedes mit eigener kleiner Aussicht.</summary>
    public static (ushort Item, double Chance)[] TreasureLoot => [.. Finery.Select(k => (Of(k), 0.02))];

    /// <summary>Gewöhnliche Vorratsgefäße: ab und zu etwas Wollenes.</summary>
    public static (ushort Item, double Chance)[] SupplyLoot =>
        [(Of("wool_scarf"), 0.015), (Of("knit_cap"), 0.015), (Of("wool_mittens"), 0.015), (Of("bronze_fibula"), 0.015), (Of("felt_hat"), 0.01)];

    /// <summary>Was in morschen Kleiderschränken hängen kann.</summary>
    public static IEnumerable<ushort> ClosetItems => Everyday.Concat(Finery).Select(Of);

    /// <summary>
    /// Zerfällt ein morscher Kleiderschrank einer Ruine, liegen ein bis drei alte Kleider darin, abgetragen und nie neu; jedes vierte ist fein. Ein wiederhergestellter
    /// Schrank kommt ganz mit und gibt keine: So lohnt sich Umstellen nicht.
    /// </summary>
    public static List<ItemStack> ClosetDrops(ushort block, System.Random rng)
    {
        var found = new List<ItemStack>();
        if (Clutter.IsRepaired(block) || Clutter.ItemOf(block) != Closet) return found;
        for (int n = 1 + rng.Next(3); n > 0; n--)
        {
            string[] rack = rng.NextDouble() < 0.25 ? Finery : Everyday;
            ushort id = Of(rack[rng.Next(rack.Length)]);
            if (found.Any(s => s.Id == id)) continue;
            int wear = Info(id)!.Durability;
            found.Add(new ItemStack(id, 1, wear == 0 ? 0 : (int)(wear * (0.35 + 0.4 * rng.NextDouble()))));
        }
        return found;
    }

    private static readonly ushort Closet = Clutter.Make(System.Array.FindIndex(Clutter.All, p => p.Key == "wardrobe"), true);

    // ---------------- Texte ----------------

    private static readonly System.Lazy<HashSet<ushort>> SewnIds = new(() => [.. SewnList().Select(s => Of(s.Key)), .. Wool.WoolClothes.SewnKeys.Select(Of), SkyIds.SandGoggles]);

    /// <summary>Woher ein Stück kommt, das man nicht (nur) selbst näht.</summary>
    public static string? Source(ushort id)
    {
        if (Info(id) is not { } g) return null;
        if (PinSpecies(id) is not null) return "Aus einem gefangenen Falter, mit Harz auf eine Nadel gesetzt. Die Flügel behalten die Farben seiner Art";
        var ways = new List<string>();
        var traders = Trade.TraderLists.All.Where(t => t.Selling.Any(w => w.Item == id)).Select(t => t.Name).ToArray();
        if (traders.Length > 0) ways.Add("Zu kaufen: " + string.Join(", ", traders));
        if (Finery.Contains(g.Key)) ways.Add("Selten in Schatzkrügen und in morschen Kleiderschränken alter Ruinen");
        else if (Everyday.Contains(g.Key)) ways.Add("Abgetragen in morschen Kleiderschränken alter Ruinen");
        return ways.Count == 0 ? null : string.Join(". ", ways);
    }

    public static string? Uses(ushort id)
    {
        var parts = new List<string>();
        if (Info(id) is { Durability: 0 } g)
            parts.Add($"Zum Schmuck: Umschalt+Klick oder ins Feld „{ArmorRules.SlotName(g.Slot)}“. Nutzt sich nicht ab.");
        if (SilkWear.Contains(id)) parts.Add("Aus Seide: leicht und kühl.");
        if (Wool.WoolClothes.IsWoollen(id)) parts.Add("Aus Wolle: hält warm, trocknet aber langsam.");
        if (Carries(id)) parts.Add($"Lässt sich im Fass färben, auch getragen und mehrmals: {DyeItems.LitersPerLinen} l Färbebad, {DyeItems.Hours:0} Spielstunden.");
        return parts.Count == 0 ? null : string.Join(" ", parts);
    }

    /// <summary>Näht man es selbst?</summary>
    public static bool IsSewn(ushort id) => SewnIds.Value.Contains(id) || PinSpecies(id) is not null;
}
