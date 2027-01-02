using Selfcraft.Core.Items;

namespace Selfcraft.Core.Content.Trade;

/// <summary>Die neun Händlerarten wie in Vintage Story. Die Zahl steht in Spielständen und Nachrichten: neue nur hinten anfügen.</summary>
public enum TraderKind : byte { Agriculture, Artisan, BuildMaterials, Clothing, Commodities, Furniture, Luxuries, SurvivalGoods, TreasureHunter }

/// <summary>
/// Eine Ware in einer Liste: Kennwort des Dings, Stück je Posten, Vorrat (bei Ankauf: Bedarf) in Posten mit Streuung und Preis je Posten in Münzen mit Streuung.
/// </summary>
public readonly record struct Ware(string Key, int Lot, double Stock, double StockVar, double Price, double PriceVar)
{
    public ushort Item => TraderLists.IdOf(Key);
}

/// <summary>
/// Eine Händlerart: Name, Kasse mit Streuung, wie viele Posten er höchstens verkauft und ankauft, und die Listen, aus denen je Nachschub gelost wird.
/// Zahlen wie in Vintage Story 1.22 (Kasse, Posten, Vorrat, Preis); wo es das Ding dort nur bei uns nicht gibt, steht ein gleichwertiges von uns.
/// </summary>
public sealed record TraderDef(TraderKind Kind, string Name, double Money, double MoneyVar, int Sells, int Buys, Ware[] Selling, Ware[] Buying);

public static class TraderLists
{
    private static Dictionary<string, ushort>? _ids;

    /// <summary>Kennung zu einem Kennwort aus den Listen.</summary>
    public static ushort IdOf(string key) =>
        (_ids ??= ItemRegistry.All.GroupBy(d => d.Key).ToDictionary(g => g.Key, g => g.First().Id, StringComparer.Ordinal))
        .TryGetValue(key, out ushort id) ? id : throw new InvalidOperationException($"Handel: das Ding „{key}“ gibt es nicht");

    private static Ware W(string key, int lot, double stock, double stockVar, double price, double priceVar) => new(key, lot, stock, stockVar, price, priceVar);

    /// <summary>Kurz: die übliche Streuung (ein Viertel).</summary>
    private static Ware W(string key, int lot, double stock, double price) => new(key, lot, stock, stock / 4, price, price / 4);

    public static TraderDef Of(TraderKind kind) => All[(int)kind];

    /// <summary>Wie das Lager auf der Karte heißt, je Händlerart (in der Reihenfolge von <see cref="TraderKind"/>).</summary>
    public static readonly string[] MarkNames =
    [
        "Händler: Bauernwaren", "Händler: Handwerk", "Händler: Baustoffe", "Händler: Kleidung", "Händler: Rohstoffe", "Händler: Möbel", "Händler: Luxus",
        "Händler: Ausrüstung", "Händler: Schatzsucher",
    ];

    public const string TreasureMark = "Alter Schatz";

    public static string MarkName(TraderKind kind) => MarkNames[(int)kind];

    public static readonly TraderDef[] All =
    [
        new(TraderKind.Agriculture, "Bauernhändler", 20, 4, 10, 10,
        [
            W("cactus_fig", 4, 4, 2), W("berries", 8, 8, 1), W("cranberry", 8, 8, 1), W("parsnip", 8, 8, 2), W("bowl", 4, 2, 1), W("beeswax", 2, 4, 2),
            W("honeycomb", 1, 16, 1), W("loaf", 8, 4, 2), W("cooked_meat", 8, 4, 2), W("tallow", 3, 4, 2), W("oak_seed", 2, 4, 4), W("seed_maple", 2, 4, 4),
            W("seed_pine", 2, 4, 4), W("seed_redwood", 1, 2, 8), W("seed_kapok", 1, 2, 8), W("flax_seeds", 4, 2, 4), W("cabbage_seeds", 2, 2, 6),
            W("madder_seeds", 4, 2, 4), W("woad_seeds", 4, 2, 4), W("weld_seeds", 4, 2, 4), W("mulberry_cutting", 1, 2, 6), // Paket Dyeing
            W("parsnip_seeds", 4, 2, 4), W("compost", 8, 4, 4), W("cheese", 4, 1, 10), W("smoked_cheese", 4, 1, 8),
            // Zierat: die eigenen Auslagen und was dazu passt
            W("clutter_ware_crops", 1, 1, 5), W("clutter_ware_seeds", 1, 1, 4), W("clutter_clay_dishes", 1, 2, 2), W("clutter_handcart", 1, 1, 6), W("clutter_wine_rack", 1, 1, 6),
            W("raw_wool", 8, 4, 3), // Paket Wool
            W("coffee_cherries", 4, 2, 5), W("sugar_cane_stalk", 4, 2, 4), W("sugar_beet_seeds", 4, 2, 4), // Paket Pantry
        ],
        [
            W("bronze_hoe", 1, 1, 5), W("bronze_knife", 1, 1, 6), W("bronze_scythe", 1, 1, 6), W("linen_bag", 1, 2, 1), W("skep", 1, 1, 1),
            W("linen_shoes", 1, 2, 1), W("linen_hood", 1, 2, 1.5), W("linen_trousers", 1, 2, 1.5), W("linen_shirt", 1, 2, 1.5), W("fur_boots", 1, 2, 4),
            W("fur_leggings", 1, 2, 2), W("bowl", 6, 4, 1), W("pumpkin", 4, 5, 1), W("soybean", 16, 5, 1),
            W("garb_wool_socks", 1, 2, 1.5), W("wool_blanket", 1, 1, 5), // Paket Wool
        ]),
        new(TraderKind.Artisan, "Handwerkshändler", 40, 8, 14, 14,
        [
            W("vessel", 1, 6, 4), W("crock", 4, 8, 10), W("flower_pot", 1, 10, 2), W("flower_bowl", 1, 8, 3), W("planter", 1, 6, 5), W("bowl", 4, 8, 2),
            W("picture_lake", 1, 1, 5), W("picture_boat", 1, 1, 12), W("picture_poppies", 1, 1, 5), W("picture_bread", 1, 1, 6), W("hanging_red", 1, 1, 6),
            W("glass_jar", 2, 4, 3), W("jar_cork", 4, 4, 1), // Paket Preserves
            W("hanging_blue", 1, 1, 6), W("hanging_green", 1, 1, 7), W("hanging_yellow", 1, 1, 7), W("roof_tile", 16, 8, 8), W("candlestick", 1, 4, 3),
            W("clay_tile_red", 16, 8, 8), W("clay_tile_red_centre", 16, 8, 8), W("clay_tile_red_circle", 16, 8, 8),
            // Glasiertes und Bemaltes macht niemand selbst (World/Clays.cs); Mengen und Preise aus Vintage Story
            W("vessel_red", 1, 6, 4), W("flower_pot_red", 1, 10, 2), W("flower_bowl_cream", 1, 8, 3),
            W("vessel_copper", 1, 4, 8), W("vessel_earthen", 1, 2, 8), W("vessel_ash_forest", 1, 4, 6), W("vessel_rain", 1, 1, 6),
            W("vessel_rime", 1, 6, 7), W("vessel_undergrowth", 1, 4, 7), W("vessel_oxblood", 1, 2, 8), W("vessel_cowrie", 1, 1, 11),
            W("vessel_sea_salt", 1, 2, 8), W("vessel_honeydew", 1, 4, 6), W("vessel_beehive", 1, 4, 7), W("vessel_harvest", 1, 1, 12),
            W("vessel_spring_flowers", 1, 1, 12), W("vessel_volcanic", 1, 1, 14), W("vessel_rutile", 1, 1, 9), W("vessel_cloisonne", 1, 1, 11),
            W("vessel_cornflower", 1, 1, 10), W("vessel_talik", 1, 1, 9),
            W("flower_pot_amber", 1, 6, 4), W("flower_pot_bone_ash", 1, 5, 3), W("flower_pot_celadon", 1, 6, 3), W("flower_pot_copper", 1, 4, 6),
            W("flower_pot_earthen", 1, 4, 6), W("flower_pot_moss", 1, 7, 5), W("flower_pot_ochre", 1, 7, 5), W("flower_pot_rutile", 1, 5, 5),
            W("flower_pot_sea_salt", 1, 2, 7), W("flower_pot_tenmoku", 1, 5, 5),
            W("flower_bowl_amber", 1, 6, 5), W("flower_bowl_ash_forest", 1, 5, 5), W("flower_bowl_copper", 1, 4, 7), W("flower_bowl_earthen", 1, 4, 7),
            W("flower_bowl_ochre", 1, 7, 6), W("flower_bowl_rime", 1, 5, 6), W("flower_bowl_sea_salt", 1, 2, 9), W("flower_bowl_tenmoku", 1, 5, 6),
            W("flower_bowl_undergrowth", 1, 5, 6),
            // Zierat: die eigenen Auslagen und was dazu passt
            W("clutter_ware_pottery", 1, 1, 6), W("clutter_ware_crafts", 1, 1, 6), W("clutter_clay_figures", 1, 2, 4), W("clutter_clay_horse", 1, 1, 5), W("clutter_clay_kettle", 1, 2, 3), W("clutter_wooden_toys", 1, 1, 4),
            W("belly_vase", 1, 4, 5), W("slim_vase", 1, 4, 5), W("handled_amphora", 1, 3, 7), W("wine_jug", 1, 4, 5), W("clay_plate", 4, 6, 3), // Paket Kiln: von der Töpferscheibe
            W("stove_tile", 8, 4, 4), W("stove_tile_cream", 8, 3, 5), W("stove_tile_glaze_sea_salt", 8, 2, 7), W("stove_tile_glaze_moss", 8, 2, 7), W("stove_tile_glaze_copper", 8, 2, 8), // Paket Hearth
            W("mosaic_glass_blue", 8, 4, 3), W("mosaic_glass_yellow", 8, 4, 3), W("mosaic_clay_red", 8, 4, 2), W("mosaic_rock_marble", 8, 4, 2),
        ],
        [
            W("clay_ball", 64, 3, 1), W("fire_clay", 32, 1, 1), W("tallow", 8, 2, 1), W("beeswax", 6, 2, 1), W("peat_piece", 12, 2, 1), W("charcoal", 12, 4, 1),
            W("quartz", 8, 4, 2), W("resin", 4, 2, 2), W("fur_coat", 1, 1, 5), W("fur_vest", 1, 1, 3), W("linen_shirt", 1, 1, 1.5), W("cordage", 8, 3, 1),
            W("flax_fibers", 32, 2, 1), W("gold_nugget", 8, 2, 3),
            W("vessel_chthonic", 1, 1, 12), W("vessel_loam", 1, 1, 9), W("flower_bowl_loam", 1, 4, 7), W("flower_bowl_chthonic", 1, 4, 10),
        ]),
        new(TraderKind.BuildMaterials, "Baustoffhändler", 25, 5, 14, 14,
        [
            W("planks", 32, 4, 2), W("birch_planks", 32, 4, 2), W("maple_planks", 32, 4, 2), W("pine_planks", 32, 4, 2), W("fire_brick", 8, 4, 2),
            W("brick", 8, 8, 2), W("wood_shingle", 9, 6, 2), W("roof_tile", 9, 6, 2), W("polished_granite", 16, 4, 6), W("polished_limestone", 16, 4, 6),
            W("polished_sandstone", 16, 4, 6), W("polished_slate", 16, 4, 6), W("polished_basalt", 16, 4, 6), W("polished_stone", 16, 4, 6), W("daub", 32, 4, 3),
            W("glass_block", 8, 4, 2), W("glass_pane", 8, 4, 2), W("reed_mat", 16, 4, 6),
            W("oak_staves", 16, 4, 2), W("walnut_staves", 16, 3, 3), W("maple_staves", 16, 3, 3), W("stove_pipe", 4, 4, 4), // Paket Hearth
            W("planks_scorched_narrow", 16, 3, 7), W("planks_blackened", 16, 3, 7), W("planks_charred_narrow", 16, 3, 7), W("planks_charred", 16, 3, 7), // verbrannt (Paket Joinery)
            // Zierat: die eigenen Auslagen und was dazu passt
            W("clutter_ware_timber", 1, 1, 5), W("clutter_ware_bricks", 1, 1, 5), W("clutter_copper_pipe", 1, 2, 4), W("clutter_metal_shelf", 1, 1, 6), W("clutter_porthole", 1, 1, 7),
        ],
        [
            W("metal_scrap", 4, 4, 1),
            W("bronze_saw", 1, 1, 6), W("bronze_axe", 1, 1, 5), W("bronze_hammer", 1, 1, 5), W("tool_belt", 1, 5, 2), W("quicklime", 16, 5, 1),
            W("copper_lamp", 1, 4, 5), W("copper_lantern", 1, 4, 5), W("bronze_lantern", 1, 4, 7), W("bismuth_bronze_lantern", 1, 4, 8), W("black_bronze_lantern", 1, 4, 9), W("iron_lantern", 1, 4, 7), W("lime", 16, 4, 1), W("firewood", 16, 4, 1), W("clay_ball", 16, 3, 1),
            W("charcoal", 12, 4, 1), W("cordage", 8, 3, 1), W("leather", 2, 3, 1), W("resin", 4, 2, 1),
            W("copper_bracelet", 1, 1, 1), W("copper_torc", 1, 1, 4), // Schmuck (Paket Deco); Armreif unter seinem Verkaufspreis
        ]),
        new(TraderKind.Clothing, "Kleiderhändler", 35, 7, 16, 12,
        [
            W("linen_shoes", 1, 2, 2), W("linen_hood", 1, 2, 2), W("linen_trousers", 1, 2, 3), W("linen_shirt", 1, 2, 3), W("fur_boots", 1, 1, 6),
            W("fur_leggings", 1, 1, 4), W("fur_vest", 1, 1, 5), W("fur_coat", 1, 1, 8), W("fur_hat", 1, 1, 3), W("straw_hat", 1, 2, 5), W("grass_cape", 1, 2, 2),
            W("tool_belt", 1, 1, 10), W("linen", 2, 8, 6), W("linen_bag", 1, 2, 3), W("armor_helm_padding_linen", 1, 1, 8),
            W("armor_chest_padding_linen", 1, 1, 34), W("armor_thighs_padding_linen", 1, 1, 14), W("armor_forearms_leather_leather", 1, 1, 8),
            W("merchant_bracelet", 1, 1, 2), W("merchant_amulet", 1, 1, 3), W("copper_bracelet", 1, 1, 2), W("leather_bracers", 1, 1, 2), W("blanket_wool", 1, 1, 3),
            // Garderobe: Wollenes (Preise nach Vintage Story)
            W("garb_shepherd_cowl", 1, 2, 2), W("garb_shepherd_tunic", 1, 2, 3), W("garb_shepherd_trousers", 1, 2, 3), W("garb_shepherd_sandals", 1, 2, 2), W("garb_loden_cloak", 1, 1, 5),
            W("garb_merchant_beret", 1, 1, 3), W("garb_merchant_doublet", 1, 1, 4), W("garb_merchant_hose", 1, 1, 4), W("garb_merchant_shoes", 1, 1, 3), W("garb_merchant_belt", 1, 1, 3),
            W("garb_wool_vest", 1, 1, 3), W("garb_wool_shirt", 1, 2, 3), W("garb_wool_trousers", 1, 2, 3), W("garb_wool_jacket", 1, 1, 5), W("garb_wool_scarf", 1, 2, 3),
            W("garb_wool_mittens", 1, 2, 2), W("garb_wool_mask", 1, 2, 2), W("garb_knit_cap", 1, 2, 2), W("garb_felt_hat", 1, 1, 4), W("garb_forester_hat", 1, 1, 4),
            W("garb_cuffed_boots", 1, 1, 5), W("garb_leather_belt", 1, 2, 3), W("garb_jester_cap", 1, 1, 6), W("garb_jester_shoes", 1, 1, 4), W("garb_spectacles", 1, 1, 6),
            // Zierat: die eigenen Auslagen und was dazu passt
            W("clutter_ware_clothes", 1, 1, 7), W("clutter_ware_hats", 1, 1, 6), W("clutter_clothes_pile", 1, 2, 3), W("clutter_fabric_pile", 1, 2, 4), W("clutter_coat_stand", 1, 1, 5),
            // Paket Wool: Garn und Tuch, wie Zwirn und Leinen
            W("wool_yarn", 4, 4, 3), W("wool_cloth", 2, 6, 7), W("wool_felt", 2, 4, 8), W("garb_knit_pullover", 1, 2, 4), W("garb_bobble_hat", 1, 2, 2), W("wool_blanket", 1, 1, 9),
            W("silk_thread", 2, 4, 6), W("silk_cloth", 1, 4, 11), W("madder_root", 8, 4, 3), W("woad_ball", 2, 4, 4), // Paket Dyeing
        ],
        [
            W("cordage", 6, 5, 1), W("leather", 2, 4, 1), W("copper_ingot", 1, 4, 1), W("linen", 2, 5, 1), W("hide", 4, 4, 1), W("flax_fibers", 16, 3, 1),
            W("feather", 16, 3, 1), W("flax_grain", 16, 3, 1), W("tallow", 4, 3, 1), W("backpack", 1, 1, 8), W("sewing_kit", 1, 2, 2), W("wax_bag", 1, 2, 4),
            W("noble_necklace", 1, 1, 6),
            W("raw_wool", 16, 4, 1), W("wool_yarn", 6, 5, 1), W("wool_cloth", 2, 5, 1.5), W("wool_felt", 2, 4, 2), // Paket Wool
            W("raw_silk", 2, 4, 2), W("silk_cloth", 1, 4, 5), W("madder_root", 8, 4, 1), W("weld", 8, 4, 1), // Paket Dyeing
        ]),
        new(TraderKind.Commodities, "Rohstoffhändler", 30, 6, 8, 8,
        [
            W("feather", 8, 8, 2), W("beeswax", 2, 4, 3), W("charcoal", 8, 8, 2), W("cordage", 4, 4, 3), W("copper_nugget", 16, 4, 2),
            W("cassiterite", 5, 6, 2), W("bismuthinite", 5, 6, 2), W("sphalerite", 5, 6, 2), W("sulfur", 8, 4, 4), W("saltpeter", 8, 8, 2), W("lime", 16, 12, 2),
            W("peat_piece", 16, 4, 2), W("linen", 2, 4, 6), W("salt_lump", 16, 12, 3), W("potash", 10, 4, 3), W("resin", 2, 5, 2), W("sewing_kit", 1, 2, 3.5),
            W("copper_nails", 2, 2, 2), W("fire_clay", 16, 5, 2),
            W("green_coffee", 8, 3, 5), W("sugar_loaf", 1, 3, 7), // Paket Pantry
            // Zierat: die eigenen Auslagen und was dazu passt
            W("clutter_ware_ores", 1, 1, 6), W("clutter_ware_hides", 1, 1, 5), W("clutter_pelt_stack", 1, 2, 4), W("clutter_mine_cart", 1, 1, 9), W("clutter_hand_truck", 1, 2, 4), W("clutter_cask_rack", 1, 1, 7),
            W("raw_wool", 8, 4, 4), W("wool_yarn", 4, 4, 3), // Paket Wool
            W("soda", 8, 4, 3), W("soap_plain", 1, 4, 3), // Paket Dyeing
        ],
        [
            W("metal_parts", 1, 4, 2),
            W("fur_hat", 1, 2, 1.5), W("straw_hat", 1, 2, 3), W("linen_hood", 1, 2, 1.5), W("linen_shirt", 1, 2, 1.5), W("linen_trousers", 1, 2, 1.5),
            W("tool_belt", 1, 2, 4), W("fur_rug", 1, 2, 3), W("fur_vest", 1, 2, 3), W("skep", 1, 2, 2), W("wood_shingle", 32, 3, 3), W("brick", 32, 3, 3),
            W("leather", 2, 4, 1), W("merchant_bracelet", 1, 1, 1), W("merchant_amulet", 1, 1, 1.5),
            // Beutekrüge aus den Ruinen; in Vintage Story ebenfalls über dem Preis des Schatzsuchers: Wer sie hinträgt, verdient daran
            W("explore_jar_supply", 1, 4, 11), W("explore_jar_craft", 1, 4, 9), W("explore_jar_ore", 1, 4, 9), W("explore_jar_tool", 1, 4, 9), W("explore_jar_farm", 1, 4, 9),
            W("washed_wool", 16, 4, 1.5), W("wool_felt", 2, 3, 2), // Paket Wool
        ]),
        new(TraderKind.Furniture, "Möbelhändler", 25, 5, 14, 14,
        [
            W("picture_aurochs", 1, 1, 9), W("picture_smith", 1, 1, 9), W("picture_moon", 1, 1, 10), W("iron_fence", 1, 32, 2), W("iron_lantern", 1, 2, 12), W("copper_lantern", 1, 2, 11), W("brass_lantern", 1, 2, 13),
            W("bronze_lantern", 1, 2, 14), W("bismuth_bronze_lantern", 1, 2, 14), W("black_bronze_lantern", 1, 2, 14),
            W("copper_lamp", 1, 2, 11), W("candelabrum", 1, 2, 13), W("strap_bed", 1, 1, 8), W("chair", 1, 4, 2), W("wood_table", 1, 2, 2),
            W("wood_ladder", 16, 4, 2), W("shelf_board", 1, 6, 2), W("chest", 1, 16, 2), W("barrel", 1, 8, 2), W("wood_door", 1, 2, 8), W("iron_door", 1, 1, 20),
            W("sconce", 1, 2, 12),
            W("green_glass", 4, 5, 1), W("violet_glass", 4, 5, 1), W("blue_glass", 4, 5, 1), W("red_glass", 4, 5, 1), W("yellow_glass", 4, 5, 1),
            W("brown_glass", 4, 5, 1), // Vintage Story: farbiges Glas beim Möbel- und beim Luxushändler
            // heiler Zierat aus den Ruinen (World/Clutter.cs), herstellen kann man ihn nicht
            W("clutter_table_noble", 1, 1, 6), W("clutter_bed_canopy", 1, 1, 12), W("clutter_wardrobe", 1, 1, 7), W("clutter_cupboard", 1, 2, 6), W("clutter_chair_highback", 1, 2, 4),
            W("clutter_table_cloth_red", 1, 1, 5), W("clutter_table_cloth_blue", 1, 1, 5), W("clutter_lectern", 1, 1, 4), W("clutter_shelf_jars", 1, 2, 3), W("clutter_stall_counter", 1, 2, 4),
            W("clutter_awning_red", 1, 4, 3), W("clutter_awning_blue", 1, 4, 3), W("clutter_barrel_big", 1, 2, 4), W("clutter_crate_stack", 1, 2, 3),
            // Paket Homeware: Bildteppiche (Vintage Story: smallcarpet beim Möbel- und beim Luxushändler), ein Hocker
            W("carpet_small_black", 1, 2, 5), W("carpet_small_blue", 1, 2, 5), W("carpet_small_brown", 1, 2, 4), W("carpet_small_turquoise", 1, 2, 5), W("pouf_red", 1, 2, 3),
            W("morris_board", 1, 1, 5), W("draughts_board", 1, 1, 6), W("score_board", 1, 1, 4), // Paket Games
            W("clutter_ware_furniture", 1, 1, 7), W("clutter_ware_lamps", 1, 1, 8), W("clutter_crib", 1, 1, 5), W("clutter_rocking_horse", 1, 1, 6), W("clutter_wall_hooks", 1, 2, 3), W("clutter_storage_rack", 1, 1, 6),
        ],
        [
            W("glass_block", 8, 5, 1), W("glass_pane", 8, 5, 1), W("glass", 8, 5, 1), W("chandelier", 1, 1, 10), W("rug_blue", 1, 1, 6),
            W("rug_brown", 1, 1, 5), W("rug_red", 1, 1, 6), W("linen", 2, 5, 1), W("copper_nails", 2, 2, 1), W("bronze_nails", 2, 2, 2),
            W("iron_nails", 2, 2, 2), W("tool_belt", 1, 1, 4), W("leather", 4, 3, 2), W("linen_shirt", 1, 1, 1),
        ]),
        new(TraderKind.Luxuries, "Luxushändler", 50, 10, 14, 14,
        [
            W("chandelier", 1, 1, 17), W("small_gold_lantern", 1, 4, 18), W("glass_block", 4, 16, 1), W("glass_pane", 4, 16, 1), W("rug_blue", 1, 1, 10), W("rug_brown", 1, 1, 8),
            W("rug_red", 1, 1, 10), W("rug_purple", 1, 1, 10), W("picture_winter", 1, 1, 12), W("picture_herd", 1, 1, 12), W("candelabrum", 1, 2, 15),
            W("fur_hat", 1, 2, 9), W("bronze_tower_shield", 1, 1, 24), W("bronze_round_shield", 1, 1, 20), W("armor_forearms_leather_leather", 1, 2, 9),
            W("linen_bag", 1, 2, 7), W("sconce", 1, 2, 14), W("flower_pot", 1, 4, 6),
            W("bronze_gem_necklace", 1, 1, 8), W("pearl_necklace", 1, 1, 13), W("silver_diadem", 1, 1, 17), W("silver_chain", 1, 1, 13), W("silver_bracelet", 1, 1, 9),
            W("green_glass", 4, 16, 1), W("violet_glass", 4, 16, 1), W("blue_glass", 4, 16, 1), W("red_glass", 4, 16, 1), W("yellow_glass", 4, 16, 1),
            W("brown_glass", 4, 16, 1),
            // Paket Furnish: Gomoku mit zwei Farben Steinen, große und kleine Gemälde, ein großer Teppich
            W("gomoku", 1, 1, 10), W("gomoku_stone_copper", 32, 2, 4), W("gomoku_stone_lead", 32, 2, 4), W("gomoku_stone_gold", 32, 1, 14),
            W("chess_board", 1, 1, 14), W("backgammon_board", 1, 1, 12), // Paket Games
            W("painting_lighthouse", 1, 1, 9), W("painting_pears", 1, 1, 9), W("painting_harbour", 1, 1, 10), W("painting_horse", 1, 1, 10),
            W("painting_sunflowers", 1, 1, 9), W("painting_valley", 1, 1, 16), W("painting_whales", 1, 1, 16), W("painting_waterfall", 1, 1, 16),
            W("tapestry_ship", 1, 1, 26), W("tapestry_stag", 1, 1, 20),
            // Paket Homeware: vornehme Satteldecken (Vintage Story: Prinz etwa 9), Bildteppiche
            W("blanket_prince", 1, 1, 9), W("blanket_king", 1, 1, 14), W("blanket_noble", 1, 1, 11), W("blanket_alchemist", 1, 1, 9),
            W("carpet_small_purple", 1, 1, 8), W("carpet_small_red", 1, 1, 8), W("carpet_medium_turquoise", 1, 1, 15), W("carpet_large_red", 1, 1, 34),
            W("shield_leather_purple_steel", 1, 1, 22),
            // Zierat für das herrschaftliche Haus
            // Paket Kiln: Geblasenes
            W("glass_vase", 1, 3, 9), W("glass_vase_blue", 1, 2, 11), W("glass_vase_red", 1, 2, 12), W("glass_vase_green", 1, 2, 11), W("glass_jug", 1, 3, 7), W("glass_tumbler", 4, 4, 7), W("glass_ball", 1, 4, 4),
            W("clutter_statue", 1, 1, 14), W("clutter_bust", 1, 1, 10), W("clutter_globe", 1, 1, 12), W("clutter_armillary", 1, 1, 14), W("clutter_candelabra", 1, 2, 8),
            W("clutter_vase_painted", 1, 2, 5), W("clutter_music_box", 1, 1, 11), W("clutter_chandelier", 1, 1, 9),
            W("clutter_ware_jewels", 1, 1, 12), W("clutter_ware_rugs", 1, 1, 9), W("clutter_cushion_pile", 1, 2, 5), W("clutter_table_dishes", 1, 1, 7), W("clutter_sundial_equatorial", 1, 1, 12),
            // in Vintage Story bei der Dorfhändlerin, die es hier nicht gibt
            W("vessel_cave_aurora", 1, 1, 11), W("vessel_colonnade", 1, 1, 12), W("vessel_rattlesnake", 1, 1, 11), W("vessel_waves", 1, 1, 11), W("vessel_winter_sea", 1, 1, 11),
            // Garderobe: Seide, Samt und Broschen
            W("garb_noble_beret", 1, 1, 9), W("garb_noble_shirt", 1, 1, 10), W("garb_noble_breeches", 1, 1, 12), W("garb_noble_shoes", 1, 1, 9), W("garb_silk_gloves", 1, 1, 6),
            W("garb_noble_gown", 1, 1, 16), W("garb_merchant_robe", 1, 1, 15), W("garb_noble_sash", 1, 1, 7), W("garb_golden_mask", 1, 1, 14), W("garb_lily_pin", 1, 1, 8),
            W("garb_falcon_pin", 1, 1, 8), W("garb_garnet_brooch", 1, 1, 10),
            W("peridot_necklace", 1, 1, 11), W("leaded_bronze_candlestick", 1, 1, 12), // aus seltenen Metallen (Content/Late)
            W("cocoa_pod", 2, 2, 7), W("dark_chocolate", 3, 2, 9), // Paket Pantry
            W("silk_cloth", 2, 3, 20), W("silk_parachute", 1, 1, 34), W("soap_lavender", 1, 3, 4), // Paket Dyeing
            // Paket Music: Schallplatten mit der Musik des Spiels
            W("disc_morning", 1, 1, 9), W("disc_noon", 1, 1, 9), W("disc_evening", 1, 1, 9), W("disc_night", 1, 1, 9), W("disc_rain", 1, 1, 9), W("disc_journey", 1, 1, 9),
            W("disc_cave", 1, 1, 12), W("disc_halls", 1, 1, 12), W("disc_deep", 1, 1, 12), W("gramophone", 1, 1, 30),
        ],
        [
            W("silk_cloth", 2, 3, 11), W("soap_lavender", 1, 3, 2), W("soap_resin", 1, 3, 2), // Paket Dyeing
            W("gold_ingot", 1, 2, 4), W("picture_cave", 1, 1, 9), W("picture_mill", 1, 1, 9), W("picture_boat", 1, 1, 7), W("quartz", 4, 5, 2),
            W("gold_nugget", 8, 2, 4), W("hanging_purple", 1, 2, 9), W("hanging_white", 1, 2, 9), W("fur_coat", 1, 1, 5), W("fur_rug", 1, 2, 7),
            W("honeycomb", 4, 3, 3), W("cheese", 4, 2, 6), W("cup_berry_wine", 1, 2, 4), W("cup_mead", 1, 2, 4),
            W("noble_necklace", 1, 1, 6), W("golden_necklace", 1, 1, 9), W("gold_coronet", 1, 1, 16), W("royal_collar", 1, 1, 12), W("vessel_chthonic", 1, 1, 8),
            W("garb_noble_mantle", 1, 1, 14), W("garb_noble_breeches", 1, 1, 6), W("garb_noble_shoes", 1, 1, 4), W("garb_gold_belt", 1, 1, 12), W("garb_sun_pin", 1, 1, 5),
            W("electrum_goblet", 1, 1, 12), W("electrum_diadem", 1, 1, 16), W("emerald_bracelet", 1, 1, 12), W("cupronickel_cutlery", 2, 2, 5),
            W("milk_chocolate", 3, 2, 6), W("nut_praline", 6, 2, 6), W("candied_fruit", 4, 2, 4), // Paket Pantry
        ]),
        new(TraderKind.SurvivalGoods, "Ausrüstungshändler", 25, 5, 14, 14,
        [
            W("linen_bag", 1, 8, 2), W("bronze_arrow", 8, 8, 2), W("simple_bow", 1, 2, 4), W("long_bow", 1, 2, 9), W("composite_bow", 1, 2, 10),
            W("bronze_sword", 1, 2, 10), W("bronze_pickaxe", 1, 4, 11), W("bronze_axe", 1, 2, 10), W("bronze_spear", 1, 2, 10), W("fur_coat", 1, 2, 8),
            W("armor_forearms_leather_leather", 1, 2, 4), W("fur_boots", 1, 2, 6), W("straw_bed", 1, 1, 1), W("salt_lump", 16, 12, 3), W("lime", 16, 12, 2),
            W("bronze_round_shield", 1, 1, 10), W("bronze_tower_shield", 1, 1, 13), W("shield_leather_brown_iron", 1, 1, 9), W("shield_oak_bronze", 1, 1, 6), W("sewing_kit", 1, 2, 3.5), W("leather_bracers", 1, 1, 2), W("bronze_armlet", 1, 1, 3),
            W("bone_skates", 1, 2, 3), W("wooden_skis", 1, 1, 9), W("ski_poles", 1, 2, 2), W("climbing_skins", 1, 2, 4), W("balloon_sandbag", 4, 2, 2), // Paket Travel
            // Zierat: die eigenen Auslagen und was dazu passt
            W("clutter_ware_weapons", 1, 1, 8), W("clutter_ware_travel", 1, 1, 5), W("clutter_rope_heap", 1, 2, 2), W("clutter_oars", 1, 1, 3), W("clutter_rowboat", 1, 1, 10), W("clutter_pit_lamp", 1, 2, 5),
        ],
        [
            W("tool_belt", 1, 1, 6), W("cordage", 8, 2, 1), W("feather", 32, 2, 1), W("charcoal", 12, 4, 1), W("leather", 2, 5, 1), W("loaf", 8, 5, 1),
            W("bowl", 4, 3, 1), W("copper_lamp", 1, 2, 5), W("small_copper_lantern", 1, 2, 5), W("small_bronze_lantern", 1, 2, 7), W("small_bismuth_bronze_lantern", 1, 2, 8), W("small_black_bronze_lantern", 1, 2, 9), W("copper_ingot", 1, 5, 1), W("tin_ingot", 1, 5, 2),
            W("steel_ingot", 1, 3, 3), W("sewing_kit", 1, 4, 1), W("torch", 16, 3, 1),
        ]),
        new(TraderKind.TreasureHunter, "Schatzsucher", 25, 5, 14, 14,
        [
            W("treasure_sketch", 1, 1, 12), W("explore_treasure_map", 1, 2, 14), W("explore_glider_plan", 1, 1, 18), W("picture_cave", 1, 1, 14), W("picture_herd", 1, 1, 8), W("linen_shoes", 1, 2, 2),
            W("linen_hood", 1, 2, 6), W("linen_trousers", 1, 2, 10), W("linen_shirt", 1, 2, 10), W("straw_hat", 1, 1, 5), W("rope", 2, 3, 2),
            W("copper_nails", 4, 2, 2), W("candle", 4, 4, 2), W("quartz", 4, 4, 3.5), W("fur_hat", 1, 1, 6), W("grass_cape", 1, 1, 3),
            // Paket Furnish
            W("gomoku", 1, 1, 9), W("painting_owl", 1, 1, 9), W("painting_harvest", 1, 1, 9), W("painting_birches", 1, 1, 9), W("painting_caravan", 1, 1, 15),
            W("painting_tower", 1, 1, 15), W("painting_heron", 1, 1, 15),
            W("shield_raven_iron", 1, 1, 11), W("shield_wolves_bronze", 1, 1, 8), // Paket Homeware
            // Fundstücke aus den Ruinen
            W("explore_jar_supply", 1, 4, 8), W("explore_jar_craft", 1, 4, 6), W("explore_jar_ore", 1, 4, 6), W("explore_jar_tool", 1, 4, 6), W("explore_jar_farm", 1, 4, 6),
            W("clutter_amphora", 1, 2, 4), W("clutter_tablet_stone", 1, 1, 6), W("clutter_tablet_clay", 1, 2, 4), W("clutter_scrolls", 1, 2, 4), W("clutter_astrolabe", 1, 1, 9),
            W("clutter_skeleton", 1, 1, 3), W("clutter_chain_pile", 1, 2, 2), W("clutter_grave_cross", 1, 1, 4), W("clutter_urn", 1, 2, 5), W("clutter_sarcophagus", 1, 1, 12), W("clutter_votive_bowl", 1, 2, 5),
            W("clutter_ware_treasure", 1, 1, 10), W("clutter_ware_maps", 1, 1, 9), W("clutter_bottles", 1, 2, 4), W("clutter_anchor", 1, 1, 7), W("clutter_ship_wheel", 1, 1, 8), W("clutter_sundial_diptych", 1, 1, 8), W("clutter_whale_vertebra", 1, 1, 5),
        ],
        [
            W("metal_parts", 1, 2, 2),
            W("bronze_sword", 1, 1, 5), W("bronze_pickaxe", 1, 1, 5), W("bronze_shovel", 1, 1, 5), W("backpack", 1, 1, 5), W("linen_bag", 1, 2, 1),
            W("candle", 2, 4, 1), W("cooked_meat", 8, 2, 1), W("loaf", 8, 4, 1), W("sewing_kit", 1, 4, 1), W("long_bow", 1, 1, 5), W("composite_bow", 1, 1, 6),
            W("iron_round_shield", 1, 1, 10), W("bronze_hammer", 1, 1, 4), W("torch", 16, 3, 1),
        ]),
    ];
}
