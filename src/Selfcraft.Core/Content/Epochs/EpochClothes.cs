using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using F = Selfcraft.Core.Content.Trimming;
using L = Selfcraft.Core.Content.Fashion;

namespace Selfcraft.Core.Content;

/// <summary>
/// Der Schnitt eines modernen Stücks. <see cref="GarbCut"/> sagt weiter, was es ist (Hemd, Mantel, Hose); danach richten sich Dicke, Säume und Haar. Die Einzelheiten zeichnen
/// PlayerModel.Fashion.cs an der Figur und Models.EpochClothes.cs als Gegenstand.
/// </summary>
public enum Fashion : byte
{
    None,
    Tee, Pullover, Hoodie, Checked, Shirt,
    Raincoat, WorkJacket, Puffer, Biker, Blazer, LabCoat,
    Jeans, Cargo, Dungarees, Shorts, Joggers, SuitTrousers,
    Sneakers, SafetyBoots, Wellingtons,
    BallCap, Beanie, HardHat, EarDefenders,
    Sunglasses, SafetyGlasses, DustMask,
    WorkGloves, HiVis, Tie,
}

/// <summary>
/// Moderne Kleidung, die zweite Tabelle der <see cref="Wardrobe"/>: Alltag, Büro, Werkstatt und Baustelle. Kennungen ab <see cref="EpochIds.Clothes"/>, Rezepte ab 50100. Was aus
/// ungefärbter Baumwolle ist (<see cref="Fab.Linen"/>), nimmt wie das Leinen der Garderobe jede Farbe an.
/// </summary>
public static class EpochClothes
{
    private const int Head = 3, Torso = 4, Legs = 5, Feet = 6, Hands = Garments.HandsSlot, Coat = Garments.CoatSlot, Shoulder = Garments.ShoulderSlot, Face = Garments.FaceSlot;

    /// <summary>Die Stelle ist die Kennung ab <see cref="EpochIds.Clothes"/>: nur hinten anfügen.</summary>
    public static readonly Garb[] All =
    [
        // Oberteile
        new("t_shirt", "T-Shirt", Torso, GarbCut.Shirt, Fab.Linen, Fab.Hem, Fab.Hem, 2, 5, 300, F.Short, L.Tee),
        new("pullover", "Pullover", Torso, GarbCut.Shirt, Fab.Linen, Fab.Hem, Fab.Hem, 9, 0, 400, F.Cuff, L.Pullover),
        new("hoodie", "Kapuzenpullover", Torso, GarbCut.Shirt, Fab.Linen, Fab.Hem, Fab.ClothWhite, 8, 0, 400, F.Hooded, L.Hoodie),
        new("checked_shirt", "Karohemd", Torso, GarbCut.Shirt, Fab.Check, Fab.CheckDark, Fab.Bone, 6, 1, 350, F.Buttons | F.Collar, L.Checked),
        new("dress_shirt", "Oberhemd", Torso, GarbCut.Shirt, Fab.Linen, Fab.Hem, Fab.ClothWhite, 4, 3, 300, F.Buttons | F.Collar, L.Shirt),
        // Jacken
        new("rain_jacket", "Regenjacke", Coat, GarbCut.Coat, Fab.Nylon, Fab.NylonDark, Fab.Reflex, 7, 0, 500, F.Hooded, L.Raincoat),
        new("work_jacket", "Arbeitsjacke", Coat, GarbCut.Coat, Fab.Workwear, Fab.WorkwearDark, Fab.HiVisOrange, 9, 1, 650, F.Collar, L.WorkJacket),
        new("puffer_jacket", "Daunenjacke", Coat, GarbCut.Coat, Fab.Down, Fab.DownDark, Fab.Silver, 18, 0, 450, F.Collar, L.Puffer),
        new("leather_jacket", "Lederjacke", Coat, GarbCut.Coat, Fab.LeatherBlack, Fab.LeatherBlack, Fab.Silver, 10, 1, 600, F.Collar, L.Biker),
        new("blazer", "Sakko", Coat, GarbCut.Coat, Fab.Suiting, Fab.SuitingDark, Fab.PlasticBlack, 7, 0, 350, F.Collar, L.Blazer),
        new("lab_coat", "Laborkittel", Coat, GarbCut.Coat, Fab.ClothWhite, Fab.ClothWhite, Fab.PlasticBlack, 4, 3, 350, F.Long | F.Buttons | F.Collar, L.LabCoat),
        // Hosen
        new("jeans", "Jeans", Legs, GarbCut.Trousers, Fab.Denim, Fab.DenimDark, Fab.Topstitch, 5, 1, 500, F.None, L.Jeans),
        new("cargo_trousers", "Cargohose", Legs, GarbCut.Trousers, Fab.Olive, Fab.OliveDark, Fab.WorkwearDark, 5, 1, 500, F.Wide, L.Cargo),
        new("dungarees", "Latzhose", Legs, GarbCut.Trousers, Fab.Denim, Fab.DenimDark, Fab.Topstitch, 6, 0, 600, F.Wide, L.Dungarees),
        new("shorts", "Kurze Hose", Legs, GarbCut.Trousers, Fab.Linen, Fab.Hem, Fab.ClothWhite, 1, 5, 300, F.None, L.Shorts),
        new("joggers", "Jogginghose", Legs, GarbCut.Trousers, Fab.Linen, Fab.Hem, Fab.ClothWhite, 6, 1, 350, F.None, L.Joggers),
        new("suit_trousers", "Anzughose", Legs, GarbCut.Trousers, Fab.Suiting, Fab.SuitingDark, Fab.PlasticBlack, 4, 1, 350, F.None, L.SuitTrousers),
        // Schuhe
        new("sneakers", "Turnschuhe", Feet, GarbCut.Shoe, Fab.Linen, Fab.RubberWhite, Fab.ClothWhite, 2.5f, 1, 400, F.Laced, L.Sneakers),
        new("safety_boots", "Sicherheitsstiefel", Feet, GarbCut.Boot, Fab.LeatherTan, Fab.LeatherDark, Fab.PlasticBlack, 4, 1, 700, F.Laced, L.SafetyBoots),
        new("wellingtons", "Gummistiefel", Feet, GarbCut.Boot, Fab.RubberGreen, Fab.PlasticBlack, Fab.RubberWhite, 3, 0, 600, F.Long, L.Wellingtons),
        // Kopf
        new("ball_cap", "Schirmmütze", Head, GarbCut.Cap, Fab.Linen, Fab.Hem, Fab.ClothWhite, 1, 4, 300, F.None, L.BallCap),
        new("beanie", "Beanie", Head, GarbCut.KnitCap, Fab.Linen, Fab.Hem, Fab.ClothWhite, 4, 0, 300, F.None, L.Beanie),
        new("hard_hat", "Bauhelm", Head, GarbCut.Cap, Fab.PlasticYellow, Fab.PlasticBlack, Fab.Reflex, 1, 1, 600, F.Wide, L.HardHat),
        new("ear_defenders", "Gehörschützer", Head, GarbCut.Wreath, Fab.HiVisOrange, Fab.PlasticBlack, Fab.Silver, 2, 0, 400, F.None, L.EarDefenders),
        // Gesicht
        new("sunglasses", "Sonnenbrille", Face, GarbCut.Goggles, Fab.PlasticBlack, Fab.GlassSmoke, Fab.PlasticBlack, 0.25f, 2, 200, F.Tight, L.Sunglasses),
        new("safety_glasses", "Schutzbrille", Face, GarbCut.Goggles, Fab.PlasticBlack, Fab.Glass, Fab.HiVisOrange, 0.5f, 0, 250, F.Tight, L.SafetyGlasses),
        new("dust_mask", "Staubmaske", Face, GarbCut.Domino, Fab.ClothWhite, Fab.PlasticYellow, Fab.Silver, 1, 0, 200, F.None, L.DustMask),
        // Hände und Schulter
        new("work_gloves", "Arbeitshandschuhe", Hands, GarbCut.Gloves, Fab.Workwear, Fab.HiVisOrange, Fab.PlasticBlack, 2, 1, 400, F.None, L.WorkGloves),
        new("hi_vis_vest", "Warnweste", Shoulder, GarbCut.Points, Fab.HiVis, Fab.Reflex, Fab.HiVisOrange, 1, 0, 350, F.None, L.HiVis),
        new("tie", "Krawatte", Shoulder, GarbCut.Neckerchief, Fab.Linen, Fab.Hem, Fab.Hem, 0.25f, 0, 250, F.None, L.Tie),
    ];

    public const int FirstRecipe = 100;

    public static ushort Of(int index) => (ushort)(EpochIds.Clothes + index);

    public static Garb? Info(ushort id) => id >= EpochIds.Clothes && id < EpochIds.Clothes + All.Length ? All[id - EpochIds.Clothes] : null;

    public static IEnumerable<ushort> Ids => Enumerable.Range(0, All.Length).Select(Of);

    /// <summary>Was man zusammen trägt.</summary>
    public static readonly (string Name, string[] Keys)[] Outfits =
    [
        ("Alltag", ["ball_cap", "sunglasses", "t_shirt", "jeans", "sneakers"]),
        ("Kalte Tage", ["beanie", "hoodie", "puffer_jacket", "joggers", "sneakers"]),
        ("Regen", ["rain_jacket", "checked_shirt", "cargo_trousers", "wellingtons"]),
        ("Baustelle", ["hard_hat", "safety_glasses", "work_jacket", "hi_vis_vest", "cargo_trousers", "work_gloves", "safety_boots"]),
        ("Werkstatt", ["ear_defenders", "dust_mask", "t_shirt", "dungarees", "safety_boots"]),
        ("Büro", ["dress_shirt", "tie", "blazer", "suit_trousers"]),
    ];

    /// <summary>Anteil des Regens, den ein Stück abhält, wie <see cref="Wardrobe.Rain"/>.</summary>
    public static double Rain(Garb g) => g.Look switch
    {
        L.Raincoat => 0.95,
        L.HardHat => 0.6,
        L.WorkJacket or L.Biker or L.Puffer or L.BallCap or L.Beanie => 0.4,
        _ => 0,
    };

    // ---------------- Rezepte ----------------

    /// <summary>
    /// Je Stück eine Anordnung: L Leinen jeder Farbe, sonst W weiß, R rot, B blau, G grün, Y gelb, O braun, K schwarz; S Kunstfaser, M Funktionsstoff, U Gummi, E Leder, N Nägel,
    /// F Federn, P Eisenblech, V Stahlblech, g Glas, d Schweißglas, H Harz, C Holzkohle; „T“ das Nähzeug, „_“ leer.
    /// </summary>
    /// <remarks>Was feste Farben hat, liegt anders als alles aus Leinen jeder Farbe, sonst käme aus dem schwarzen Leinen des Sakkos ein schwarzes Oberhemd.</remarks>
    private static readonly (string Key, string Lay)[] Sewn =
    [
        ("t_shirt", "LTL/_L_"), ("pullover", "LTL/LSL"), ("hoodie", "_S_/LTL/LLL"), ("checked_shirt", "RTK/KRK/_S_"), ("dress_shirt", "LTL/LSL/L_L"),
        ("rain_jacket", "MTM/MSM"), ("work_jacket", "OTO/OEO/_S_"), ("puffer_jacket", "MTM/FFF/MSM"), ("leather_jacket", "ETE/ESE/_N_"), ("blazer", "KTK/KKK/KSK"), ("lab_coat", "WTW/WWW/WSW"),
        ("jeans", "BTB/BNB/B_B"), ("cargo_trousers", "GTG/GNG/GSG"), ("dungarees", "B_B/BTB/BNB"), ("shorts", "LSL/LTL"), ("joggers", "SLS/LTL/L_L"), ("suit_trousers", "KTK/K_K/KSK"),
        ("sneakers", "LTL/USU"), ("safety_boots", "ETE/UVU"), ("wellingtons", "U_U/UTU"),
        ("ball_cap", "LLT/_S_"), ("beanie", "_S_/LTL"), ("hard_hat", "SHS/_E_"), ("ear_defenders", "UPU"),
        ("sunglasses", "dSd"), ("safety_glasses", "gUg"), ("dust_mask", "WCW/_S_"),
        ("work_gloves", "LTL/U_U"), ("hi_vis_vest", "YTY/YgY"), ("tie", "_L_/_L_/TS_"),
    ];

    private static ushort Good(char mark) => mark switch
    {
        'L' => Items.Recipes.AnyLinen,
        'W' => ItemIds.LinenOf(Dye.White), 'R' => ItemIds.LinenOf(Dye.Red), 'B' => ItemIds.LinenOf(Dye.Blue), 'G' => ItemIds.LinenOf(Dye.Green),
        'Y' => ItemIds.LinenOf(Dye.Yellow), 'O' => ItemIds.LinenOf(Dye.Brown), 'K' => ItemIds.LinenOf(Dye.Black),
        'S' => ItemIds.SyntheticFiber, 'M' => EpochIds.Membrane, 'U' => EpochIds.Rubber, 'E' => ItemIds.Leather, 'N' => Items.Recipes.AnyNails, 'F' => ItemIds.Feather,
        'P' => ItemIds.IronPlate, 'V' => ItemIds.SteelPlate, 'g' => ItemIds.Glass, 'd' => EpochIds.WelderGlass, 'H' => ItemIds.Resin, 'C' => ItemIds.Charcoal,
        _ => throw new System.InvalidOperationException($"Zutat {mark}"),
    };

    public static IEnumerable<Recipe> Recipes()
    {
        foreach (var (key, lay) in Sewn)
        {
            ushort id = Wardrobe.Of(key);
            var marks = lay.Where(c => char.IsLetter(c) && c != 'T').ToArray();
            yield return new Recipe(EpochIds.FirstRecipe + FirstRecipe + id - EpochIds.Clothes, new ItemStack(id, 1), [.. marks.Select(Good)],
                lay.Contains('T') ? ToolKind.Needle : ToolKind.None)
            {
                Shape = string.Concat(lay.Select(c => char.IsLetter(c) && c != 'T' ? '#' : c)),
                Amounts = marks.Contains('F') ? [.. marks.Select(c => c == 'F' ? 3 : 1)] : null,
            };
        }
    }
}
