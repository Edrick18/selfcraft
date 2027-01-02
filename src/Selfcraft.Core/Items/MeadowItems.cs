using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Welcher Tee aus den Kräutern im Topf wird; steht in <see cref="ItemStack.Extra"/> des Kochtopfs mit Tee, nur hinten anfügen.</summary>
public enum TeaKind : byte { Healing, Chamomile, Mint, Cough, CoffeeMild, Coffee, CoffeeStrong }

/// <summary>
/// Gegenstände und Rezepte der Gruppe Wiese (<see cref="Meadow"/>): getrocknete Kräuter, Kräutertees, gewürzter Braten, Pemmikan und Butter. Gegenstände
/// 27600–27799, Rezepte 47000–47499. Wo Vintage Story Zahlen hat (Pemmikan, Butter), gelten sie; Tees und Würzen sind eine eigene Regel mit kleinen Boni.
/// </summary>
public static partial class MeadowItems
{
    public const ushort First = 27600, End = 27800;

    public const int FirstRecipe = 47000;

    public static bool Is(ushort id) => id is >= First and < End;

    // ---------------- Kennungen ----------------

    /// <summary>Getrocknete Kräuter nach ihrem Zweck.</summary>
    public const ushort KitchenHerbs = First, DriedChamomile = First + 1, DriedMint = First + 2, CoughHerbs = First + 3, WoundHerbs = First + 4, DriedFoxglove = First + 5;

    public const ushort ChamomileTea = First + 6, MintTea = First + 7, CoughTea = First + 8;

    public const ushort RawPemmican = First + 10, RawSaltPemmican = First + 11, Pemmican = First + 12, SaltPemmican = First + 13;

    public const ushort Butter = First + 20, SaltButter = First + 21, HerbButter = First + 22;

    public const ushort HerbMeat = First + 25, HerbPoultry = First + 26, HerbFish = First + 27;

    public const ushort ElevatorPlatform = First + 40;

    /// <summary>Platzhalter „Wundkraut (beliebig)“ in Rezepten: Ringelblume, Arnika und Zistrose frisch oder die getrocknete Mischung.</summary>
    public const ushort AnyWoundHerb = WoundHerbs;

    /// <summary>Platzhalter „Würzkraut (beliebig)“ in Rezepten.</summary>
    public const ushort AnySeasoning = KitchenHerbs;

    // ---------------- Kräuter: wozu ----------------

    /// <summary>Würzkräuter, frisch: Sie gehören in Eintopf, Suppe und Braten.</summary>
    private static readonly ushort[] FreshSeasonings =
        [Herbs.Basil, Herbs.Cilantro, Herbs.Marjoram, Herbs.Mint, Herbs.Saffron, Herbs.Sage, Herbs.Thyme, Herbs.Angelica, Herbs.Chicory, Herbs.Rosemary, Herbs.Borage, WildFlowers.Mugwort];

    private static readonly ushort[] FreshWoundHerbs = [Herbs.Marigold, Herbs.Arnica, Herbs.Rockrose];

    public static IEnumerable<ushort> Seasonings => FreshSeasonings.Append(KitchenHerbs).Append(DriedMint);

    public static IEnumerable<ushort> AllWoundHerbs => FreshWoundHerbs.Append(WoundHerbs);

    /// <summary>Würzt es ein Gericht?</summary>
    public static bool Seasons(ushort id) => id is KitchenHerbs or DriedMint || Array.IndexOf(FreshSeasonings, id) >= 0;

    public static bool IsWoundHerb(ushort id) => id == WoundHerbs || Array.IndexOf(FreshWoundHerbs, id) >= 0;

    public static bool IsFoxglove(ushort id) => id is Herbs.Foxglove or DriedFoxglove;

    public static bool IsButter(ushort id) => id is Butter or SaltButter or HerbButter;

    /// <summary>Als welcher Eintrag der Vorratsliste es im Kochtopf zählt: jede Würze als Küchenkräuter, jede Butter als Butter.</summary>
    public static ushort InPot(ushort id) => Seasons(id) ? KitchenHerbs : IsFoxglove(id) ? DriedFoxglove : IsButter(id) ? Butter : id;

    /// <summary>So viel Schaden macht Fingerhut je Portion, die damit gekocht ist: ein Drittel des Grundlebens.</summary>
    public const float FoxgloveHarm = 5;

    /// <summary>Um so viel nahrhafter macht eine Portion Würzkräuter ein ganzes Gericht.</summary>
    public const float SeasonBonus = 0.15f;

    /// <summary>In welchen Tee dieses Kraut gehört; null = in keinen. Schafgarbe, Lavendel und Süßholz geben wie bisher Heilkräutertee.</summary>
    public static TeaKind? TeaOf(ushort id) => id switch
    {
        Herbs.Chamomile or DriedChamomile => TeaKind.Chamomile,
        Herbs.Mint or DriedMint => TeaKind.Mint,
        Herbs.Thyme or Herbs.Sage or Herbs.Coltsfoot or Herbs.Horehound or CoughHerbs => TeaKind.Cough,
        Herbs.Marigold or WoundHerbs => TeaKind.Healing,
        _ => HealingHerbs.IsHerb(id) ? TeaKind.Healing : null,
    };

    /// <summary>Nur eine Sorte im Topf gibt ihren eigenen Tee, alles Gemischte den Heilkräutertee.</summary>
    public static TeaKind TeaFrom(IEnumerable<ushort> herbs) => herbs.Select(h => TeaOf(h) ?? TeaKind.Healing).Distinct().ToList() is [var one] ? one : TeaKind.Healing;

    public static ushort TeaCup(TeaKind kind) => kind switch { TeaKind.Chamomile => ChamomileTea, TeaKind.Mint => MintTea, TeaKind.Cough => CoughTea, >= TeaKind.CoffeeMild => (ushort)(Content.PantryIds.CupMild + (kind - TeaKind.CoffeeMild)), _ => ItemIds.HerbTea };

    public static string TeaName(TeaKind kind) => kind == TeaKind.CoffeeMild ? "mildem Kaffee" : kind == TeaKind.CoffeeStrong ? "kräftigem Kaffee" : ItemRegistry.Get(TeaCup(kind)).Name;

    public static bool IsTeaCup(ushort id) => id is ChamomileTea or MintTea or CoughTea;

    /// <summary>Gehört in die Saatguttasche: frische und getrocknete Kräuter.</summary>
    public static bool InHerbBag(ushort id) => Herbs.Is(id) || id is >= KitchenHerbs and <= DriedFoxglove || Meadow.IsBundle(id);

    /// <summary>Kachel des Tees im Becher und im Topf.</summary>
    public static int TeaTile(TeaKind kind) => Meadow.Of(kind switch { TeaKind.Chamomile => Tint.Gold, TeaKind.Mint => Tint.DryLeaf, _ => Tint.Straw }, dried: kind == TeaKind.Cough);

    /// <summary>Zu welchen getrockneten Kräutern ein Bündel zerrieben wird.</summary>
    public static ushort DriedFrom(ushort herb) => herb switch
    {
        Herbs.Chamomile => DriedChamomile,
        Herbs.Mint => DriedMint,
        Herbs.Coltsfoot or Herbs.Horehound => CoughHerbs,
        Herbs.Foxglove => DriedFoxglove,
        Herbs.Arnica or Herbs.Marigold or Herbs.Rockrose or ItemIds.HerbYarrow or ItemIds.HerbLavender => WoundHerbs,
        _ => KitchenHerbs,
    };

    /// <summary>Der gewürzte Braten zu diesem Stück, 0 = lässt sich nicht würzen.</summary>
    public static ushort SeasonedOf(ushort roast) => roast switch { ItemIds.CookedMeat => HerbMeat, ItemIds.CookedPoultry => HerbPoultry, ItemIds.FriedFillet => HerbFish, _ => 0 };

    /// <summary>Das ungewürzte Stück dazu, 0 für alles andere.</summary>
    public static ushort PlainOf(ushort id) => id switch { HerbMeat => ItemIds.CookedMeat, HerbPoultry => ItemIds.CookedPoultry, HerbFish => ItemIds.FriedFillet, _ => 0 };

    // ---------------- Zahlen ----------------

    /// <summary>Pemmikan, roh und getrocknet (Vintage Story: 1000 und 800).</summary>
    public const float RawPemmicanSatiety = 1000, PemmicanSatiety = 800;

    public const double PemmicanDryHours = 48;

    /// <summary>Butter (Vintage Story: 100 in der Mahlzeit); Kräuterbutter bringt auf dem Brot etwas mehr.</summary>
    public const float ButterSatiety = 100, HerbButterSatiety = 130;

    public const float HerbMeatSatiety = 320, HerbPoultrySatiety = 230, HerbFishSatiety = 1.15f * FishItems.FriedSatiety;

    /// <summary>Haltbarkeit in Spielstunden: Pemmikan und Butter nach Vintage Story, gesalzene Butter doppelt so lang, das Übrige wie seine Verwandten.</summary>
    public static (double FreshHours, double TransitionHours, double Rot)? Perish(ushort id) => id switch
    {
        RawPemmican => (66, 18, 4),
        RawSaltPemmican => (96, 24, 2),
        Pemmican => (1000, 48, 4),
        SaltPemmican => (2000, 96, 2),
        Butter or HerbButter => (168, 48, 0.5),
        SaltButter => (336, 96, 0.5),
        ChamomileTea or MintTea or CoughTea => (48, 24, 0),
        HerbMeat or HerbPoultry => Farming.Perish(ItemIds.CookedMeat),
        HerbFish => Farming.Perish(ItemIds.FriedFillet),
        _ => null,
    };

    internal static IEnumerable<DryJob> DryJobs =>
    [
        .. Enumerable.Range(0, HerbBundles.Count).Select(i => new DryJob(HerbBundles.Fresh(i), HerbBundles.Dried(i), HerbBundles.DryHours)),
        new(RawPemmican, Pemmican, PemmicanDryHours), new(RawSaltPemmican, SaltPemmican, PemmicanDryHours),
    ];

    public static IEnumerable<ItemDef> Defs()
    {
        int T(Tint t, bool dried = false) => Meadow.Of(t, dried);
        HealInfo Tea(float over, float seconds, float warmth) => new(Instant: 0, Over: over, Seconds: seconds, UseSeconds: 1.5f, Warmth: warmth, Leftover: ItemIds.Cup, Epoch: Epoch.Copper);
        ItemDef Food(ushort id, string key, string name, Tint tint, float satiety, FoodGroup group) => new(id, key, name, T(tint), new FoodInfo(satiety, group));
        yield return new(KitchenHerbs, "dried_kitchen_herbs", "Getrocknete Küchenkräuter", T(Tint.Leaf, true));
        yield return new(DriedChamomile, "dried_chamomile", "Getrocknete Kamille", T(Tint.Yellow, true));
        yield return new(DriedMint, "dried_mint", "Getrocknete Minze", T(Tint.BrightLeaf, true));
        yield return new(CoughHerbs, "dried_cough_herbs", "Getrocknete Hustenkräuter", T(Tint.GreyLeaf, true));
        yield return new(WoundHerbs, "dried_wound_herbs", "Getrocknete Wundkräuter", T(Tint.Orange, true));
        yield return new(DriedFoxglove, "dried_foxglove", "Getrockneter Fingerhut", T(Tint.Magenta, true));
        // Tees neben dem Heilkräutertee (5 über 30 Sekunden, 1,5 °C): Jeder kann eines besser und dafür anderes schlechter
        yield return new(ChamomileTea, "chamomile_tea", "Kamillentee", T(Tint.Gold), Heal: Tea(6, 48, 1.5f));
        yield return new(MintTea, "mint_tea", "Minztee", T(Tint.DryLeaf), Heal: Tea(5, 16, 0.5f));
        yield return new(CoughTea, "cough_tea", "Hustentee", T(Tint.Straw, true), Heal: Tea(5, 45, 3));
        yield return Food(RawPemmican, "raw_pemmican", "Pemmikan (roh)", Tint.Pemmikan, RawPemmicanSatiety, FoodGroup.Protein);
        yield return Food(RawSaltPemmican, "raw_salted_pemmican", "Gesalzener Pemmikan (roh)", Tint.SaltPemmikan, RawPemmicanSatiety, FoodGroup.Protein);
        yield return Food(Pemmican, "pemmican", "Pemmikan", Tint.Pemmikan, PemmicanSatiety, FoodGroup.Protein) with { Tile = T(Tint.Pemmikan, true) };
        yield return Food(SaltPemmican, "salted_pemmican", "Gesalzener Pemmikan", Tint.SaltPemmikan, PemmicanSatiety, FoodGroup.Protein) with { Tile = T(Tint.SaltPemmikan, true) };
        yield return Food(Butter, "butter", "Butter", Tint.Butter, ButterSatiety, FoodGroup.Dairy);
        yield return Food(SaltButter, "salted_butter", "Gesalzene Butter", Tint.SaltButter, ButterSatiety, FoodGroup.Dairy);
        yield return Food(HerbButter, "herb_butter", "Kräuterbutter", Tint.HerbButter, ButterSatiety, FoodGroup.Dairy);
        yield return Food(HerbMeat, "herb_roast_meat", "Kräuterbraten", Tint.Wood, HerbMeatSatiety, FoodGroup.Protein);
        yield return Food(HerbPoultry, "herb_roast_poultry", "Kräuterhähnchen", Tint.Gold, HerbPoultrySatiety, FoodGroup.Protein);
        yield return Food(HerbFish, "herb_fried_fish", "Kräuterfisch", Tint.Cream, HerbFishSatiety, FoodGroup.Protein);
        foreach (var bar in Crowbars.Defs()) yield return bar;
        yield return new(ElevatorPlatform, "elevator_platform", "Aufzugsplattform", T(Tint.Wood));
    }

    public static IEnumerable<Recipe> Recipes()
    {
        int n = FirstRecipe;
        for (int i = 0; i < HerbBundles.Count; i++) // 47000–47029: binden
            yield return new(n + i, new ItemStack(HerbBundles.Fresh(i), 1), [.. Enumerable.Repeat(HerbBundles.All[i].Herb, HerbBundles.PerBundle), ItemIds.Cordage]);
        n += 30;
        for (int i = 0; i < HerbBundles.Count; i++) // 47030–47059: zerreiben
            yield return new(n + i, new ItemStack(DriedFrom(HerbBundles.All[i].Herb), HerbBundles.Portions), [HerbBundles.Dried(i)]);
        n += 30;
        // Umschläge und Salbe wie mit Schafgarbe (HealingHerbs, HealingBandages)
        const ushort w = AnyWoundHerb, s = AnySeasoning, b = Items.Recipes.AnyBerry;
        yield return new(n, new ItemStack(ItemIds.Poultice, 2), [w, w, w, w, ItemIds.ReedStalk, ItemIds.ReedStalk]);
        yield return new(n + 1, new ItemStack(ItemIds.WoundSalve, 1), [ItemIds.Bowl, ItemIds.Tallow, w, ItemIds.Beeswax]);
        yield return new(n + 2, new ItemStack(ItemIds.DyeOf(Dye.Yellow), DyeItems.PerPigment), [Herbs.Saffron, Herbs.Saffron, Items.Recipes.AnyClay]);
        int k = 0;
        foreach (ushort roast in (ushort[])[ItemIds.CookedMeat, ItemIds.CookedPoultry, ItemIds.FriedFillet]) // 47063–47065
            yield return new(n + 3 + k++, new ItemStack(SeasonedOf(roast), 1), [roast, s]);
        yield return new(n + 6, new ItemStack(SaltButter, 1), [Butter, ItemIds.Salt]);
        yield return new(n + 7, new ItemStack(HerbButter, 1), [Butter, s]);
        // Pemmikan (Vintage Story): in der Mitte Fett, zwei Stück Fleisch, ringsum Beeren, an zwei Ecken doppelt
        k = 0;
        foreach (var (meat, made) in ((ushort, ushort)[])[(ItemIds.CookedMeat, RawPemmican), (ItemIds.CookedPoultry, RawPemmican), (ItemIds.CookedBushmeat, RawPemmican), (ItemIds.FriedFillet, RawPemmican),
                     (ItemIds.CuredMeat, RawSaltPemmican), (ItemIds.CuredPoultry, RawSaltPemmican), (ItemIds.CuredBushmeat, RawSaltPemmican), (ItemIds.CuredFish, RawSaltPemmican)]) // 47070–47077
            yield return new(n + 10 + k++, new ItemStack(made, 1), [b, b, meat, b, ItemIds.RenderedFat, b, meat, b, b]) { Shape = "###/###/###", Amounts = [2, 1, 1, 1, 1, 1, 1, 1, 2] };
        // Butterfass (Vintage Story): Hammer, Leder, Säge / Bretter, Fass, Bretter / Bretter, Harz, Bretter
        yield return new Recipe(FirstRecipe + 80, new ItemStack(BlockIds.Churn, 1), [ItemIds.Leather, Items.Recipes.AnyBoard, BlockIds.Barrel, Items.Recipes.AnyBoard, Items.Recipes.AnyBoard, ItemIds.Resin, Items.Recipes.AnyBoard], ToolKind.Hammer)
            { Shape = "T#T/###/###", More = [ToolKind.Saw], Amounts = [1, 2, 1, 2, 2, 1, 2] };
        // Aufzug: Vintage Story hat dafür keine Rezepte; Holz, Eisen und Zahnräder wie bei Leiter, Lore und Getriebe
        const ushort board = Items.Recipes.AnyBoard, nail = Items.Recipes.AnyNails, gear = Items.Recipes.AnyGear;
        yield return new Recipe(FirstRecipe + 81, new ItemStack(BlockIds.ElevatorRail, 8), [board, board, nail, ItemIds.IronPlate, nail, board, board], ToolKind.Hammer)
            { Shape = "#T#/###/#_#", Amounts = [2, 2, 2, 1, 2, 2, 2] };
        yield return new Recipe(FirstRecipe + 82, new ItemStack(BlockIds.ElevatorSwitch, 2), [ItemIds.Stick, gear, board]) { Shape = "#/#/#" };
        yield return new Recipe(FirstRecipe + 83, new ItemStack(BlockIds.ElevatorWinch, 1), [BlockIds.AngledGear, board, gear, board, board, ItemIds.IronPlate, board], ToolKind.Hammer)
            { Shape = "T#_/###/###", Amounts = [1, 4, 2, 4, 4, 1, 4] };
        yield return new Recipe(FirstRecipe + 84, new ItemStack(ElevatorPlatform, 1), [board, board, board, nail, gear, nail, ItemIds.IronPlate, ItemIds.Stick, ItemIds.IronPlate])
            { Shape = "###/###/###", Amounts = [8, 8, 8, 4, 1, 4, 1, 1, 1] };
    }

    // ---------------- Texte ----------------

    private const string TeaBrew = "Im Kochtopf je Becher zwei Kräuter und ein Liter Wasser aus dem Eimer, dann mit dem leeren Tonbecher schöpfen. ";

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string? Help(ushort id)
    {
        if (Herbs.Of(id) is { } h) return $"Wächst wild {h.Where}. {h.Look} Abgebaut gibt sie sich selbst; man kann sie wieder einpflanzen oder in Topf und Schale stellen.";
        if (Meadow.IsFreshBundle(id)) return $"Vier frische Kräuter mit Schnur gebunden. Unter eine Decke, einen Balken oder Laub gehängt trocknet es in {HerbBundles.DryHours:0} Spielstunden (bei 15 °C; Wärme macht es schneller), "
            + "am Trockengestell ebenso.";
        if (Crowbars.Is(id)) return Crowbars.Help;
        if (Meadow.IsChurn(id)) return $"Aus einem Fass, Brettern, Leder und Harz mit Hammer und Säge. Milch aus dem Eimer hineingießen (bis {Churning.Liters} l), dann mit leerer Hand die rechte Taste halten und stampfen. Eine Welle von der Seite ({PowerNet.HandGearDemand} Kraft) stampft auch allein.";
        if (Meadow.IsElevatorRail(id)) return "Kommt an eine feste Wand. Wer mit Schienen in der Hand auf eine Schiene klickt, verlängert sie nach oben, sonst nach unten; vier Blöcke weit trägt sie sich ohne Wand dahinter selbst.";
        if (Meadow.IsElevatorSwitch(id)) return $"An eine Wand neben dem Schacht setzen, höchstens {Elevators.SwitchReach} Blöcke neben der Plattform. Rechtsklick ruft sie her: Sie hält bündig mit dem Boden unter dem Schalter.";
        if (Meadow.IsElevatorWinch(id)) return "Neben oder über eine Schiene des Aufzugs setzen, die Welle an eine Achse. Dreht sie sich, fährt die Plattform mehr als viermal so schnell wie von Hand gekurbelt.";
        if (id == ElevatorPlatform) return "Mit Rechtsklick an eine Aufzugsschiene hängen. Sie braucht davor und daneben zwei mal zwei freie Felder. Am Pfosten sind zwei Hebel, einer hinauf und einer hinab.";
        if (Meadow.IsDriedBundle(id)) return $"Aufgehängt und getrocknet. Im Raster zerrieben gibt es {HerbBundles.Portions} Portionen getrocknete Kräuter; als Schmuck bleibt es hängen.";
        return id switch
        {
            KitchenHerbs => "Aus getrockneten Bündeln von Basilikum, Koriander, Majoran, Safran, Salbei, Thymian, Engelwurz, Wegwarte, Rosmarin, Borretsch oder Beifuß zerrieben. Verdirbt nicht.",
            DriedChamomile => "Aus einem getrockneten Bündel Kamille zerrieben. Verdirbt nicht.",
            DriedMint => "Aus einem getrockneten Bündel Minze zerrieben. Verdirbt nicht.",
            CoughHerbs => "Aus getrockneten Bündeln von Huflattich oder Andorn zerrieben. Verdirbt nicht.",
            WoundHerbs => "Aus getrockneten Bündeln von Ringelblume, Arnika, Zistrose, Schafgarbe oder Lavendel zerrieben. Verdirbt nicht.",
            DriedFoxglove => "Aus einem getrockneten Bündel Fingerhut zerrieben. Giftig.",
            ChamomileTea => TeaBrew + "Aus Kamille allein. Heilt langsam, dafür am meisten von allen Tees.",
            MintTea => TeaBrew + "Aus Minze allein. Hilft schnell und wärmt kaum.",
            CoughTea => TeaBrew + "Aus Thymian, Salbei, Huflattich oder Andorn. Heilt langsam, wärmt aber doppelt so gut wie Heilkräutertee.",
            RawPemmican => "Gebratenes Fleisch, Geflügel oder Fisch mit ausgelassenem Fett und Beeren zu einem Riegel gestampft. Am Trockengestell hält er wochenlang.",
            RawSaltPemmican => "Wie gewöhnlicher Pemmikan, aber aus Gepökeltem. Am Trockengestell hält er monatelang.",
            Pemmican => "Roher Pemmikan, zwei Spieltage am Trockengestell. Ein Riegel macht mehr als halb satt und hält sich auf langen Reisen.",
            SaltPemmican => "Roher gesalzener Pemmikan, zwei Spieltage am Trockengestell. Hält doppelt so lange wie ungesalzener.",
            Butter => "Aus Milch im Butterfass gestampft.",
            SaltButter => "Butter mit Salz verknetet. Hält doppelt so lange wie ungesalzene.",
            HerbButter => "Butter mit frischen oder getrockneten Würzkräutern verknetet.",
            HerbMeat or HerbPoultry or HerbFish => "Fertig Gebratenes mit einem Würzkraut eingerieben; macht etwas satter.",
            _ => null,
        };
    }

    public static string? UsesOf(ushort id)
    {
        if (Crowbars.Is(id)) return Crowbars.Uses;
        if (Meadow.IsChurn(id)) return $"{Churning.Liters} l Milch geben {Churning.ButterFrom(Churning.Liters, false)} Butter. Steht sie vorher {Churning.CreamHours:0} Spielstunden, schwimmt Rahm oben: Dann sind es {Churning.ButterFrom(Churning.Liters, true)}, und es geht doppelt so schnell";
        var parts = new List<string>();
        if (IsFoxglove(id)) parts.Add($"Giftig: Eine Portion, in die er gerät, kostet {FoxgloveHarm:0} Leben. In den Tee gehört er nicht");
        if (Seasons(id)) parts.Add($"Würzt: Ein Feld davon im Kochtopf macht Eintopf, Suppe, Brei und Rührei um {SeasonBonus * 100:0} % nahrhafter; im Raster auf Gebratenes oder in Butter");
        if (id is Herbs.Chamomile or DriedChamomile) parts.Add("Kamillentee im Kochtopf");
        if (id is Herbs.Mint or DriedMint) parts.Add("Minztee im Kochtopf");
        if (TeaOf(id) == TeaKind.Cough) parts.Add("Hustentee im Kochtopf");
        if (id is Herbs.Marigold or WoundHerbs) parts.Add("Heilkräutertee im Kochtopf");
        if (IsWoundHerb(id)) parts.Add("Für Umschlag und Wundsalbe statt Schafgarbe");
        if (id == Herbs.Saffron) parts.Add("Im Raster zwei mit Ton: gelbe Farbe");
        if (id is Butter or SaltButter or HerbButter) parts.Add("Aufs Brot, als ein Feld in den Kochtopf und in Pasteten");
        if (Herbs.Is(id) && id != Herbs.Bellflower) parts.Add("Vier mit Schnur zum Bündel binden und trocknen");
        if (id == Herbs.Bellflower) parts.Add("Zierde für Beet und Blumentopf");
        if (Meadow.IsDriedBundle(id)) parts.Add("Schmuck unter Decken und Balken");
        return parts.Count == 0 ? null : string.Join(". ", parts);
    }
}
