using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;
using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Eine Feldfrucht wie in Vintage Story (blocktypes/plant/crop): <paramref name="Main"/> ist der Nährstoff, von dem sie zehrt,
/// <paramref name="Consumption"/> wie viel sie davon über das ganze Wachsen verbraucht, <paramref name="GrowthMonths"/> wie lange
/// sie bei bestem Wetter braucht. Unter <paramref name="ColdDamageBelow"/> und über <paramref name="HeatDamageAbove"/> nimmt sie
/// Schaden; das mindert die Ernte (<paramref name="StuntMul"/>, reif im Frost <paramref name="ColdRipeMul"/>) oder lässt sie absterben.
/// <paramref name="StageCount"/> Wachstumsstufen als Blöcke (die älteren Arten vier, vorläufig; Vintage Story: Dinkel und Flachs 9, Möhren 7;
/// seit Vintage-Treue 8, Teil 3 die neuen Arten mit ihrer Zahl aus dem Wiki). Reif gibt sie <paramref name="Produce"/>
/// (Mittel ± Streuung), eine Stufe davor bei Wurzel- und Zwiebelgemüse schon etwas (<paramref name="AlmostAvg"/>). Ab Stufe
/// <paramref name="SeedsFrom"/> (0 = nur kurz vor reif) gibt sie unreif fast sicher einen Samen (Vintage Story: Ananas ab Stufe 11).
/// </summary>
public sealed record CropDef(string Name, ushort Seed, ushort FirstStage, Nutrient Main, double Consumption, double GrowthMonths,
    double ColdDamageBelow = -5, double HeatDamageAbove = 40, double StuntMul = 0.5, double ColdRipeMul = 0.5,
    ushort Produce = 0, double RipeAvg = 0, double RipeVar = 0, double AlmostAvg = 0, double AlmostVar = 0,
    int StageCount = 4, int SeedsFrom = 0)
{
    public int Stages => StageCount;
    public ushort RipeStage => (ushort)(FirstStage + Stages - 1);
    public bool IsStage(ushort id) => id >= FirstStage && id <= RipeStage;

    /// <summary>Verbrauch des Hauptnährstoffs je Stufe.</summary>
    public double ConsumptionPerStage => Consumption / (Stages - 1);

    /// <summary>Spielstunden je Stufe bei bestem Wetter: 24 × Monate × Tage je Monat / (Stufen − 1).</summary>
    public double StageHours(int daysPerMonth) => 24 * GrowthMonths * daysPerMonth / (Stages - 1);
}

/// <summary>Ackerbau, Tierhaltung und Haltbarkeit von Essen.</summary>
public static class Farming
{
    // Monate und Verbrauch aller Früchte wie in den Spieldaten 1.22 (blocktypes/plant/crop/*.json); die übrigen Zahlen unten aus dem Wiki.
    // Vintage Story 1.22: Dinkel (N 35, 1,78 Monate), Flachs (K 44,4, 1,78 Monate), Möhren (K 34,3, 1,03 Monate, Kälte ab −10, Hitze ab 32)
    public static readonly CropDef Wheat = new("Dinkel", ItemIds.WheatSeeds, BlockIds.Wheat0, Nutrient.Nitrogen, 35, 1.78);
    public static readonly CropDef Carrot = new("Möhren", ItemIds.CarrotSeeds, BlockIds.Carrot0, Nutrient.Potassium, 34.3, 1.03,
        ColdDamageBelow: -10, HeatDamageAbove: 32, StuntMul: 0.75, Produce: ItemIds.Carrot, RipeAvg: 11, RipeVar: 2, AlmostAvg: 3, AlmostVar: 1);
    public static readonly CropDef Flax = new("Flachs", ItemIds.FlaxSeeds, BlockIds.Flax0, Nutrient.Potassium, 44.4, 1.78);

    // Vintage-Treue 6, Teil 4 (Vintage Story, Wiki 1.18): Zwiebel (P 30, 1,54 Monate, −1 bis 40 °C, 10 bis 14 Stück),
    // Rübe (N 24, 0,8 Monate, −5 bis 27 °C, 6 bis 8), Roggen (N 35, 1,78 Monate, −12 bis 27 °C, 4 bis 7 Körner)
    public static readonly CropDef Onion = new("Zwiebeln", ItemIds.OnionSeeds, BlockIds.Onion0, Nutrient.Phosphorus, 30, 1.54,
        ColdDamageBelow: -1, HeatDamageAbove: 40, Produce: ItemIds.Onion, RipeAvg: 12, RipeVar: 2, AlmostAvg: 3, AlmostVar: 1);
    public static readonly CropDef Turnip = new("Rüben", ItemIds.TurnipSeeds, BlockIds.Turnip0, Nutrient.Nitrogen, 24, 0.8,
        ColdDamageBelow: -5, HeatDamageAbove: 27, Produce: ItemIds.Turnip, RipeAvg: 7, RipeVar: 1, AlmostAvg: 3, AlmostVar: 1);
    public static readonly CropDef Rye = new("Roggen", ItemIds.RyeSeeds, BlockIds.Rye0, Nutrient.Nitrogen, 35, 1.78,
        ColdDamageBelow: -12, HeatDamageAbove: 27, Produce: ItemIds.Rye, RipeAvg: 5.5, RipeVar: 1.5);

    // Vintage-Treue 7, Teil 1 (Vintage Story, Wiki Farming 1.20.7 und die Seiten der Früchte): Kohl (N 36,7, 1,375 Monate, −5 bis 35 °C,
    // 2 Köpfe, kurz vor reif zu 85 % einer), Pastinake (P 17,5, 1,75 Monate, −10 bis 32 °C, 10 bis 14, kurz vor reif 3 bis 5, Kälte 75 %),
    // Sojabohne (K 32, 1,14 Monate, −5 bis 40 °C, 5 bis 7, kurz vor reif 1 bis 3), Erdnuss (P 40, 2,2 Monate, 10 bis 42 °C, 8 bis 12,
    // kurz vor reif 3 bis 5), Amaranth (N 13,3, 1,78 Monate, 6 bis 42 °C, 2,5 bis 3,5), Sonnenblume (N 36, 1,7 Monate, −5 bis 40 °C, 5,5 bis 7,5)
    public static readonly CropDef Cabbage = new("Kohl", ItemIds.CabbageSeeds, BlockIds.Cabbage0, Nutrient.Nitrogen, 36.67, 1.375,
        ColdDamageBelow: -5, HeatDamageAbove: 35, Produce: ItemIds.Cabbage, RipeAvg: 2, RipeVar: 0, AlmostAvg: 0.85, AlmostVar: 0);
    public static readonly CropDef Parsnip = new("Pastinaken", ItemIds.ParsnipSeeds, BlockIds.Parsnip0, Nutrient.Phosphorus, 17.5, 1.75,
        ColdDamageBelow: -10, HeatDamageAbove: 32, StuntMul: 0.75, Produce: ItemIds.Parsnip, RipeAvg: 12, RipeVar: 2, AlmostAvg: 4, AlmostVar: 1);
    public static readonly CropDef Soybean = new("Sojabohnen", ItemIds.SoybeanSeeds, BlockIds.Soybean0, Nutrient.Potassium, 32, 1.14,
        ColdDamageBelow: -5, HeatDamageAbove: 40, Produce: ItemIds.Soybean, RipeAvg: 6, RipeVar: 1, AlmostAvg: 2, AlmostVar: 1);
    public static readonly CropDef Peanut = new("Erdnüsse", ItemIds.PeanutSeeds, BlockIds.Peanut0, Nutrient.Phosphorus, 40, 2.2,
        ColdDamageBelow: 10, HeatDamageAbove: 42, Produce: ItemIds.Peanut, RipeAvg: 10, RipeVar: 2, AlmostAvg: 4, AlmostVar: 1);
    public static readonly CropDef Amaranth = new("Amaranth", ItemIds.AmaranthSeeds, BlockIds.Amaranth0, Nutrient.Nitrogen, 13.33, 1.78,
        ColdDamageBelow: 6, HeatDamageAbove: 42, Produce: ItemIds.Amaranth, RipeAvg: 3, RipeVar: 0.5);
    public static readonly CropDef Sunflower = new("Sonnenblumen", ItemIds.SunflowerSeeds, BlockIds.Sunflower0, Nutrient.Nitrogen, 36, 1.7,
        ColdDamageBelow: -5, HeatDamageAbove: 40, Produce: ItemIds.Sunflower, RipeAvg: 6.5, RipeVar: 1);

    // Vintage-Treue 8, Teil 3 (Wiki „Farming“ 1.20.7, Tabelle der Feldfrüchte: Stufen, Monate, Nährstoff, Kälte und Hitze, Ertrag;
    // Erträge der Stufe vor reif aus den Spieldaten 1.22): Reis (K 45, 10 Stufen, 2 Monate, 8 bis 46 °C, 5,5 bis 7,5),
    // Maniok (K 22,2, 9, 4,4 Monate, 4 bis 44 °C, 14 bis 18, Stufe 8: 5 ± 0,8), Ananas (N 14, 16, 5,6 Monate, 6 bis 48 °C, eine),
    // Kürbis (P 30, 8, 1,7 Monate, −5 bis 40 °C, Früchte an Ranken), Fenchel (N 35) und Süßholz (P 35) je 9 Stufen, 2,67 Monate,
    // −8 bis 35 °C, 9 bis 13, Stufe 8: 3 ± 1
    public static readonly CropDef Rice = new("Reis", ItemIds.RiceSeeds, BlockIds.Rice0, Nutrient.Potassium, 45, 2.0,
        ColdDamageBelow: 8, HeatDamageAbove: 46, Produce: ItemIds.Rice, RipeAvg: 6.5, RipeVar: 1, StageCount: 10);
    public static readonly CropDef Cassava = new("Maniok", ItemIds.CassavaSeeds, BlockIds.Cassava0, Nutrient.Potassium, 22.2, 4.4,
        ColdDamageBelow: 4, HeatDamageAbove: 44, Produce: ItemIds.CassavaRaw, RipeAvg: 16, RipeVar: 2, AlmostAvg: 5, AlmostVar: 0.8, StageCount: 9);
    public static readonly CropDef Pineapple = new("Ananas", ItemIds.PineappleSeeds, BlockIds.Pineapple0, Nutrient.Nitrogen, 14, 5.6,
        ColdDamageBelow: 6, HeatDamageAbove: 48, Produce: ItemIds.Pineapple, RipeAvg: 1, RipeVar: 0, StageCount: 16, SeedsFrom: 11);
    public static readonly CropDef Pumpkin = new("Kürbis", ItemIds.PumpkinSeeds, BlockIds.Pumpkin0, Nutrient.Phosphorus, 30, 1.7,
        ColdDamageBelow: -5, HeatDamageAbove: 40, StageCount: 8);
    public static readonly CropDef Fennel = new("Fenchel", ItemIds.FennelSeeds, BlockIds.Fennel0, Nutrient.Nitrogen, 35, 2.67,
        ColdDamageBelow: -8, HeatDamageAbove: 35, StuntMul: 0.75, Produce: ItemIds.Fennel, RipeAvg: 11, RipeVar: 2, AlmostAvg: 3, AlmostVar: 1, StageCount: 9);
    public static readonly CropDef Licorice = new("Süßholz", ItemIds.LicoriceSeeds, BlockIds.Licorice0, Nutrient.Phosphorus, 35, 2.67,
        ColdDamageBelow: -8, HeatDamageAbove: 35, StuntMul: 0.75, Produce: ItemIds.Licorice, RipeAvg: 11, RipeVar: 2, AlmostAvg: 3, AlmostVar: 1, StageCount: 9);

    /// <summary>Paket Pantry: Zuckerrübe für gemäßigte Gegenden, 2 Monate (vorläufig).</summary>
    public static readonly CropDef SugarBeet = new("Zuckerrüben", Content.PantryIds.BeetSeeds, Content.PantryIds.Beet, Nutrient.Potassium, 30, 2.0,
        ColdDamageBelow: -6, HeatDamageAbove: 30, Produce: Content.PantryIds.SugarBeet, RipeAvg: 5, RipeVar: 1, AlmostAvg: 2, AlmostVar: 1, StageCount: Content.PantryIds.BeetStages);

    // Paket Dyeing: Färbepflanzen; Zahlen von Claude, vorläufig. Krapp wächst lange, seine Wurzel färbt; Waid gibt viele Blätter
    public static readonly CropDef Madder = new("Krapp", Content.DyeingIds.MadderSeeds, Content.DyeingIds.Madder0, Nutrient.Potassium, 30, 2.2,
        ColdDamageBelow: -10, HeatDamageAbove: 36, Produce: Content.DyeingIds.Madder, RipeAvg: 7, RipeVar: 1, AlmostAvg: 2, AlmostVar: 1, StageCount: Content.DyeingIds.Stages);
    public static readonly CropDef Woad = new("Waid", Content.DyeingIds.WoadSeeds, Content.DyeingIds.Woad0, Nutrient.Nitrogen, 34, 1.4,
        ColdDamageBelow: -12, HeatDamageAbove: 34, Produce: Content.DyeingIds.WoadLeaves, RipeAvg: 10, RipeVar: 2, AlmostAvg: 4, AlmostVar: 1, StageCount: Content.DyeingIds.Stages);
    public static readonly CropDef Weld = new("Wau", Content.DyeingIds.WeldSeeds, Content.DyeingIds.Weld0, Nutrient.Phosphorus, 26, 1.5,
        ColdDamageBelow: -8, HeatDamageAbove: 38, Produce: Content.DyeingIds.Weld, RipeAvg: 7, RipeVar: 1, AlmostAvg: 2, AlmostVar: 1, StageCount: Content.DyeingIds.Stages);

    public static IReadOnlyList<CropDef> Crops { get; } =
        [Wheat, Carrot, Flax, Onion, Turnip, Rye, Cabbage, Parsnip, Soybean, Peanut, Amaranth, Sunflower, Rice, Cassava, Pineapple, Pumpkin, Fennel, Licorice, SugarBeet, Madder, Woad, Weld];

    // Je Blocknummer die Feldfrucht: CropOf wird sehr oft gefragt, eine Suche durch die Liste erzeugt jedes Mal Müll. Muss nach Crops stehen.
    private static readonly CropDef?[] CropByBlock = TabulateCrops();

    private static CropDef?[] TabulateCrops()
    {
        var table = new CropDef?[Crops.Max(c => c.RipeStage) + 1];
        foreach (var crop in Crops)
            for (int id = crop.FirstStage; id <= crop.RipeStage; id++) table[id] ??= crop;
        return table;
    }

    // ---------------- Acker (Vintage Story BEFarmland) ----------------

    /// <summary>Der Acker rechnet in Schritten von so vielen Spielstunden (Vintage Story: 3 bis 4).</summary>
    public const double StepHours = 3.5;

    /// <summary>Hat eine Pflanze so viele Spielstunden Kälte- oder Hitzeschaden gesammelt, stirbt sie ab.</summary>
    public const double DeadAfterDamageHours = 48;

    /// <summary>Wasser zählt bis zu so vielen Blöcken Abstand (auf gleicher Höhe, auch schräg).</summary>
    public const int WaterReach = 3;

    /// <summary>Feuchte verdunstet um 1/96 je Spielstunde: Der Boden hält das Wasser vier Tage.</summary>
    public const double DryPerHour = 1.0 / 96;

    /// <summary>Unter dieser Feuchte wächst nichts („zu trocken“).</summary>
    public const double MinMoisture = 0.1;

    /// <summary>Leerer Acker: Chance je Schritt, dass Unkraut (hohes Gras) wächst.</summary>
    public const double WeedChance = 0.006;

    /// <summary>Wilde Pflanzen (nicht auf dem Acker): Wachstumschance je Zufallstakt, und was von der Ernte außer Samen bleibt.</summary>
    public const double WildGrowthChance = 0.05, WildYield = 0.25;

    /// <summary>
    /// Abstand zum nächsten Wasser auf gleicher Höhe (1 bis <see cref="WaterReach"/>, Schachbrett-Abstand), 0 ohne Wasser.
    /// Ein Rieselrohr mit Wasser in <see cref="IrrigatorRadius"/> zählt wie Wasser direkt daneben, eine Holzrinne (<see cref="Draft.FlumeRadius"/>) auch.
    /// </summary>
    public static int WaterDistance(IBlockAccess world, BlockPos farmland)
    {
        int best = 0;
        for (int dz = -WaterReach; dz <= WaterReach; dz++)
        for (int dx = -WaterReach; dx <= WaterReach; dx++)
        {
            int d = System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dz));
            if (d == 0 || best != 0 && d >= best) continue;
            if (BlockRegistry.IsLiquid(world.GetBlock(farmland.X + dx, farmland.Y, farmland.Z + dz))) best = d;
        }
        if (best == 1) return 1;
        int r = IrrigatorRadius;
        for (int dy = 0; dy <= 1; dy++)
        for (int dz = -r; dz <= r; dz++)
        for (int dx = -r; dx <= r; dx++)
            if (world.GetBlock(farmland.X + dx, farmland.Y + dy, farmland.Z + dz) == BlockIds.IrrigatorWet) return 1;
        return Draft.FlumeWaters(world, farmland) ? 1 : best;
    }

    /// <summary>Feuchte, die Wasser in diesem Abstand mindestens hält: 1 − Abstand / 4 (0,75, 0,5, 0,25).</summary>
    public static double MoistureFromWater(int distance) => distance <= 0 ? 0 : 1 - distance / 4.0;

    /// <summary>Hält Wasser in der Nähe den Acker feucht genug zum Wachsen?</summary>
    public static bool IsHydrated(IBlockAccess world, BlockPos farmland) => WaterDistance(world, farmland) > 0;

    /// <summary>So weit (in Blöcken, auch schräg) bewässert ein Rieselrohr mit Wasser den Acker.</summary>
    public const int IrrigatorRadius = 3;

    /// <summary>Wachstum nach Feuchte: max(0,01; Feuchte × 100 / 70 − 0,143)^0,35 (bei voller Feuchte etwa 1,09).</summary>
    public static double MoistureFactor(double moisture) =>
        System.Math.Pow(System.Math.Max(0.01, moisture * 100 / 70 - 0.143), 0.35);

    /// <summary>Wachstum nach dem Hauptnährstoff: über 75 → 1,1, über 50 → 1, über 35 → 0,9, über 20 → 0,6, über 5 → 0,3, sonst 0,1. Über 100 kommt nur Pflanzerde: bei 150 → 1,3, bei 200 → 1,5.</summary>
    public static double NutrientFactor(double level) => level > Nutrients.Max ? 1.1 + (System.Math.Min(level, Nutrients.MadeMax) - Nutrients.Max) * RichFactor :
        level > 75 ? 1.1 : level > 50 ? 1.0 : level > 35 ? 0.9 : level > 20 ? 0.6 : level > 5 ? 0.3 : 0.1;

    /// <summary>So viel schneller wächst es je Punkt über 100 (Pflanzerde).</summary>
    public const double RichFactor = 0.004;

    /// <summary>
    /// Die eine Stelle für die Pflanzengrenzen. Falsch (vorerst, Vorgabe des Nutzers): Jede Feldfrucht behält ihre eigenen Kälte- und Hitzegrenzen. Wahr:
    /// gleiche Grenzen für alle wie in RimWorld (voll zwischen 6 und 42 °C, nichts unter 0 und über 58 °C, Tod unter −10 °C).
    /// </summary>
    public static readonly bool SameLimitsForAll = false;

    public const double RimFullFrom = 6, RimFullTo = 42, RimNoneAbove = 58, RimDeadBelow = -10;

    /// <summary>Chance je Schritt, dass die Pflanze weiterkommt: 1 + (T − 10) × 0,1; ab 10 °C immer, bei 0 °C und darunter nie (siehe <see cref="SameLimitsForAll"/>).</summary>
    public static double TemperatureChance(double temperature) => System.Math.Clamp(SameLimitsForAll
        ? System.Math.Min(temperature / RimFullFrom, (RimNoneAbove - temperature) / (RimNoneAbove - RimFullTo))
        : 1 + (temperature - 10) * 0.1, 0, 1);

    /// <summary>Wächst die Pflanze bei dieser Temperatur überhaupt (über 0 °C)?</summary>
    public static bool CanGrow(CropDef crop, double temperature) => temperature > 0 && (!SameLimitsForAll || temperature < RimNoneAbove);

    /// <summary>Unter dieser Temperatur schadet die Kälte, über der zweiten die Hitze.</summary>
    public static double ColdLimit(CropDef crop) => SameLimitsForAll ? RimDeadBelow : crop.ColdDamageBelow;

    public static double HeatLimit(CropDef crop) => SameLimitsForAll ? RimNoneAbove : crop.HeatDamageAbove;

    /// <summary>Nimmt die Pflanze bei dieser Temperatur Kälte- oder Hitzeschaden?</summary>
    public static bool Damaging(CropDef crop, double temperature) => temperature < ColdLimit(crop) || temperature > HeatLimit(crop);

    /// <summary>Welche Feldfrucht ein Block ist (irgendeine Stufe), oder null.</summary>
    public static CropDef? CropOf(ushort blockId) => blockId < CropByBlock.Length ? CropByBlock[blockId] : null;

    /// <summary>Was aus diesem Gegenstand gesät wird (auf Ackerboden), oder null.</summary>
    public static CropDef? PlantedBy(ushort itemId) => Crops.FirstOrDefault(c => c.Seed == itemId);


    /// <summary>Was ein Tier frisst (aus dem Trog oder vom Boden). Hühner: Körner (Vintage Story: Getreide).</summary>
    public static bool IsFeedFor(EntityKind kind, ushort itemId) =>
        kind == EntityKind.Chicken && itemId is ItemIds.Wheat or ItemIds.FlaxGrain or ItemIds.Rye or ItemIds.Amaranth or ItemIds.Sunflower or ItemIds.Rice;

    // ---------------- Haltbarkeit ----------------

    /// <summary>
    /// Haltbarkeit wie in Vintage Story: so viele Spielstunden frisch, danach so viele Stunden am Verderben, dann wird es zu
    /// Verdorbenem (je Stück <c>Rot</c> Teile). Die Summe ist die Frist; in der Zeit am Verderben sättigt es immer weniger (<see cref="Goodness"/>).
    /// </summary>
    public static (double FreshHours, double TransitionHours, double Rot) Perish(ushort id) => id switch
    {
        ItemIds.RawMeat or ItemIds.RawPoultry or ItemIds.RawBushmeat => (36, 24, 1),
        ItemIds.Hide => (120, 24, 1), // Paket Chemistry: rohe Haut wie in Vintage Story, gesalzen hält sie (ChemistryPack)
        ItemIds.CookedMeat or ItemIds.CookedPoultry or ItemIds.CookedBushmeat => (120, 36, 1),
        ItemIds.RawFillet => (36, 24, 1), // Vintage Story (fishfillet): wie rohes Fleisch, ganz wie zerlegt
        ItemIds.FriedFillet => (120, 36, 1),
        _ when World.Fishes.OfItem(id) is not null => Perish(ItemIds.RawFillet),
        _ when WaterlifeItems.Perish(id) is { } kept => kept,
        _ when BerryItems.Perish(id) is { } kept => kept, // Beeren und Stecklinge
        ItemIds.Grapes => (48, 12, 0.25), // wie Beeren (vorläufig)
        ItemIds.SoakedGrain => (72, 24, 0.25), // Keimkorn will bald gedarrt werden (vorläufig)
        ItemIds.Malt => (2160, 224, 0.25), // hält wie Korn
        // Saft und Gegorenes im Becher und im Eimer (Vintage Story); der Becher und der Eimer bleiben (LeftWhenSpoiled)
        _ when (Drinks.ByCup(id) ?? Drinks.ByBucket(id)) is { } drink && Drinks.ShelfHours(drink) > 0 => (Drinks.ShelfHours(drink), Drinks.SpoilHours, 0),
        ItemIds.JugJuice => (Drinks.JuiceHours, Drinks.SpoilHours, 0),
        ItemIds.JugWine => (Drinks.CiderHours, Drinks.SpoilHours, 0),
        ItemIds.Carrot => (504, 96, 0.5),
        ItemIds.Turnip => (504, 96, 0.5), // wie Möhren (vorläufig)
        ItemIds.Onion => (672, 120, 0.5),
        ItemIds.Wheat or ItemIds.FlaxGrain or ItemIds.Rye or ItemIds.Amaranth or ItemIds.Sunflower or ItemIds.Rice => (2160, 224, 0.25),
        _ when Breads.PerishOf(id) is { } bread => bread, // Mehl, Teig und Brot je Getreide
        // Vintage-Treue 8, Teil 3 (Spieldaten 1.22): roher Maniok 28 + 5 Tage, geschält 10 + 2, ganze Ananas 6,5 + 2 (2 Verdorbenes),
        // Scheibe 2 Tage + 12 h, ganzer Kürbis 18 + 6 (2 Verdorbenes), Stück 9 + 3, Fenchel 21 + 4, Süßholz 28 + 5
        ItemIds.CassavaRaw => (672, 120, 0.5),
        ItemIds.Cassava => (240, 48, 1),
        ItemIds.Pineapple => (156, 48, 2),
        ItemIds.PineappleSlice => (48, 12, 0.25),
        ItemIds.Pumpkin => (432, 144, 2),
        ItemIds.PumpkinSlice => (216, 72, 0.55),
        ItemIds.Fennel => (504, 96, 0.5),
        ItemIds.Licorice => (672, 120, 0.25),
        // Vintage-Treue 7, Teil 1 (Wiki): Kohl und Pastinake 21 Tage + 4 Tage, Sojabohne und Erdnuss 365 + 36,5 Tage
        ItemIds.Cabbage or ItemIds.Parsnip => (504, 96, 0.5),
        ItemIds.Soybean => (8760, 876, 0.31),
        ItemIds.Peanut => (8760, 876, 0.34),
        ItemIds.Walnut => Perish(ItemIds.Peanut), // in der Schale ebenso lange (vorläufig)
        ItemIds.Egg or ItemIds.FertileEgg => (120, 24, 0.5),
        ItemIds.BreadSlice => (96, 24, 1),
        ItemIds.Sandwich or ItemIds.OpenBread => (48, 24, 1), // Schritt 3 (vorläufig): belegt hält Brot kürzer
        ItemIds.RawPie or ItemIds.RawCake => (48, 36, 1), // Vintage Story (blocktypes/food/pie)
        ItemIds.Pie or ItemIds.Cake or ItemIds.PieSlice or ItemIds.CakeSlice => (192, 36, 1), // angeschnitten hält er dort gleich lang
        ItemIds.Quark => (96, 24, 0.5), // Koch-Plan, Schritt 1 (vorläufig)
        ItemIds.Cheese => (4320, 192, 0.5),
        ItemIds.BucketMilk => (96, 96, 0), // der Eimer bleibt (LeftWhenSpoiled)
        ItemIds.Tallow => (72, 48, 0.55),
        ItemIds.CookedCattailRoot => (48, 18, 0.5), // roh hält sie sich
        _ when BlockIds.IsMushroom(id) => (432, 72, 1),
        // Heilmittel (vorläufig, von Claude gesetzt): Was pflanzlich oder feucht ist, verdirbt; Verbände (Leinen, Honig, Wachs, Blech) und alles auf
        // Branntwein (Tinktur, Heiltrank, auch ihre Flüssigkeiten im Fass und im Eimer) halten sich. Wo ein Gefäß dazugehört (Becher, Schüssel,
        // Topf), bleibt es beim Verderben zurück (siehe LeftWhenSpoiled), darum dort 0 Verdorbenes.
        ItemIds.HerbYarrow or ItemIds.HerbLavender => (168, 48, 0.5), // frisch gepflückt: 7 Tage frisch, 2 am Verderben
        ItemIds.Poultice => (48, 24, 1),                              // ein feuchtes Bündel: 3 Tage
        ItemIds.HerbTea => (48, 24, 0),                               // Tee im Becher: 3 Tage, der Becher bleibt
        ItemIds.WoundSalve => (576, 144, 0),                          // Talgbasis mit Wachs: 30 Tage, die Schüssel bleibt
        ItemIds.CoolPad => (24, 12, 0.5),                             // Kräutergel, nur gekühlt haltbar: draußen anderthalb Tage
        // ohne Vorbild in Vintage Story (vorläufig)
        ItemIds.RoastedGrain => (720, 0, 0.25),
        ItemIds.CookedEgg => (96, 0, 0.5),
        _ when World.Larder.Keeps(id) is { } kept => kept, // Gepökeltes und Geräuchertes
        _ when IceCream.IsMix(id) => (24, 12, 0), // rohe Milch mit Obst; gefroren verdirbt nichts, das Eis schmilzt nur
        _ when SpawnItems.Perish(id) is { } spawn => spawn, // Pilzbrut
        _ when Wrapping.Is(id) => (24, 0, 1), // nur dass es verdirbt; wie lange, sagt der Inhalt (ShelfLifeDays des Stapels)
        _ when Cooking.IsMeal(id) => Cooking.PerishOf(id),
        _ when ContentPacks.Perish(id) is { } own => own, // Inhaltspakete
        _ when Nature.Perish(id) is { } dying => dying, // Korallen, Schwämme und Anemonen außerhalb des Wassers
        _ => (0, 0, 0),
    };

    /// <summary>
    /// Wie viel von Sättigung und Nährwert noch da ist, 0 bis 1 (Vintage Story: in der Zeit am Verderben nimmt beides stetig ab).
    /// <paramref name="speed"/> ist die Welteinstellung, wie schnell Essen verdirbt. Ungestempeltes und Unverderbliches ist ganz.
    /// </summary>
    public static float Goodness(ItemStack s, double nowMinutes, double speed)
    {
        ushort id = Wrapping.Is(s.Id) ? Wrapping.Inside(s).Id : s.Id;
        var (_, transition, _) = Perish(id);
        if (transition <= 0 || speed <= 0 || Cures(id) || !IsStamped(s)) return 1;
        double left = ((s.Data & ~CountBits(s.Id)) - nowMinutes) * speed / 60;
        return (float)System.Math.Clamp(left / transition, 0, 1);
    }

    /// <summary>Wie viele Spieltage ein Essen hält (frisch und am Verderben), 0 = verdirbt nicht.</summary>
    public static double ShelfLifeDays(ushort id)
    {
        var (fresh, transition, _) = Perish(id);
        return (fresh + transition) / 24;
    }

    /// <summary>Dasselbe für diesen Stapel: Im Wachstuch zählt, was darin ist.</summary>
    public static double ShelfLifeDays(ItemStack s) => Content.PreserveIds.IsFilled(s.Id) ? Content.Canning.ShelfLifeDays(s) : ShelfLifeDays(Wrapping.Is(s.Id) ? Wrapping.Inside(s).Id : s.Id);

    public static bool IsPerishable(ushort id) => ShelfLifeDays(id) > 0;

    /// <summary>
    /// Verdirbt nicht, sondern reift (Vintage Story „Cure“): Gefettete Haut wird nach der Uhr zum Pelz, gleich wie warm sie liegt und auch in einer Welt,
    /// in der nichts verdirbt. Sonst bliebe sie dort für immer gefettet und wäre zu nichts zu gebrauchen.
    /// </summary>
    public static bool Cures(ushort id) => id == Content.Chemistry.ChemistryItems.OiledHide;

    /// <summary>
    /// Legen sich Stapel mit verschiedenem Stand (<see cref="ItemStack.Data"/>) zusammen und mitteln ihn? Essen seine Frische, Eis und Schnee, wie weit sie
    /// geschmolzen sind (<see cref="Melting"/>).
    /// </summary>
    public static bool Blends(ushort id) => Melting.Is(id) || IsPerishable(id);

    /// <summary>
    /// Was von einem Stück bleibt, wenn es verdirbt, statt Verdorbenem: bei Mahlzeiten Kochtopf, Steintopf oder Schüssel, bei Saft der Becher, bei Milch der Eimer, beim Steckling ein Stock, bei einem
    /// Heilmittel sein Hinterlassenes (<see cref="HealInfo.Leftover"/>: Becher beim Tee, Schüssel bei der Salbe). 0 = es wird zu Verdorbenem.
    /// </summary>
    public static ushort LeftWhenSpoiled(ushort id) =>
        Cooking.IsPotMeal(id) ? ItemIds.CookingPot
        : Cooking.IsCrockMeal(id) || id == ItemIds.SpawnCrockGrown ? ItemIds.Crock
        : Cooking.IsBowlMeal(id) || IceCream.Is(id) ? ItemIds.Bowl
        : Drinks.ByCup(id) is not null ? ItemIds.Cup
        : Content.PantryIds.IsCup(id) ? ItemIds.Cup // Paket Pantry
        : id == Content.PantryIds.Salad ? ItemIds.Bowl
        : Barrels.SpoilsInBucket(id) ? ItemIds.Bucket
        : id == Content.Chemistry.ChemistryItems.OiledHide ? Content.Chemistry.ChemistryItems.Pelt // Paket Chemistry: gefettet trocknet sie zum Pelz
        : BerryItems.CuttingKind(id) is not null ? ItemIds.Stick
        : Stowage.LeftWhenSpoiled(id) is var jug and not 0 ? jug // Paket Chests: der Krug bleibt
        : Content.Bottles.LeftWhenSpoiled(id) is var bottle and not 0 ? bottle // Paket Pipeline: die Flasche bleibt
        : Nature.DeadOf(id) is var bleached and not 0 ? bleached // Korallen und Schwämme bleichen aus
        : Healing.Of(id)?.Leftover ?? (ushort)0;

    /// <summary>Was aus einem Stapel wird, dessen Frist um ist: das Hinterlassene (<see cref="LeftWhenSpoiled"/>), sonst Verdorbenes (<see cref="RotCount"/>).</summary>
    public static ItemStack Spoiled(ItemStack s) =>
        Content.PreserveIds.IsFilled(s.Id) ? Content.Canning.Spoil(s) : // bleibt im Glas, man sieht es
        Wrapping.Is(s.Id) ? Wrapping.Spoiled(s) :
        LeftWhenSpoiled(s.Id) is var left and not 0 ? Content.Herdbook.BreedMarks.Like(s, Content.TinCups.Like(s, Clays.Like(s, new ItemStack(left, Cooking.HoldsServings(s.Id) ? 1 : s.Count) { Hue = Content.Bottles.IsFull(s.Id) ? s.Hue : (byte)0 }))) : new ItemStack(ItemIds.Rot, RotCount(s.Id, s.Count));

    /// <summary>
    /// Die unteren Bits von <see cref="ItemStack.Data"/>, in denen neben dem Verfallszeitpunkt noch etwas steht: bei Kochtopf und Steintopf mit Mahlzeit die
    /// Portionen (<see cref="Cooking.PackPot"/>), beim Eimer und Krug mit Verderblichem die Liter (<see cref="Barrels.LitersIn"/>).
    /// </summary>
    public static int CountBits(ushort id) => Cooking.HoldsServings(id) ? 7 : Barrels.SpoilsInBucket(id) ? Barrels.MilkLiterBits : Stowage.CountBits(id) | Content.Bottles.CountBits(id);

    /// <summary>
    /// Hat der Stapel schon seinen Verfallszeitpunkt? Steht über den <see cref="CountBits"/> nichts, ist er noch nicht gestempelt (so auch ein Topf mit Tee
    /// oder ein Eimer Milch aus einem alten Spielstand).
    /// </summary>
    public static bool IsStamped(ItemStack s) => (s.Data & ~CountBits(s.Id)) != 0;

    /// <summary>Wie viel Verdorbenes aus so vielen Stück wird (mindestens eins).</summary>
    public static int RotCount(ushort id, int count) => System.Math.Max(1, (int)System.Math.Round(count * Perish(id).Rot));

    /// <summary>Ab dieser Temperatur verdirbt Essen mit voller Geschwindigkeit.</summary>
    public const double PerishFullFrom = 10;

    /// <summary>
    /// Verderben nach Temperatur wie in RimWorld: ab 10 °C voll (wärmer macht es nicht schneller), darunter anteilig, ab 0 °C ist es gefroren und hält
    /// unbegrenzt.
    /// </summary>
    public static double PerishRate(double temperature) => System.Math.Clamp(temperature / PerishFullFrom, 0, 1);

    /// <summary>Im Vorratsgefäß verdirbt Gemüse mit 0,75, Getreide mit 0,5 der Geschwindigkeit, alles andere wie sonst (Vintage Story).</summary>
    public static double VesselFactor(ushort id) => ItemRegistry.Get(id).Food?.Group switch
    {
        FoodGroup.Vegetable => 0.75,
        FoodGroup.Grain => 0.5,
        _ => 1,
    };

    /// <summary>
    /// Kühlschrank mit Strom: immer diese Temperatur, egal wo er steht. Weil er dicht schließt und trocken ist, verdirbt darin dazu alles
    /// nur mit diesem Anteil dessen, was die Temperatur ergäbe: zusammen fünfmal so lange frisch wie im Keller (vorläufig).
    /// </summary>
    public const double FridgeTemperature = 4, FridgeFactor = 0.25;

    /// <summary>So schnell verdirbt Essen im laufenden Kühlschrank (1 = im Rucksack).</summary>
    public static double FridgeRate => PerishRate(FridgeTemperature) * FridgeFactor;

    /// <summary>Ein Keller zieht die Temperatur gegen diesen Wert, wärmer als draußen wird es darin nie.</summary>
    public const double CellarTemperature = 5;

    public const double MinutesPerDay = 24 * 60;

    /// <summary>
    /// Bei verderblichem Essen ist <see cref="ItemStack.Data"/> der Zeitpunkt (Spielminuten seit Weltbeginn), ab dem es verdorben ist;
    /// 0 = noch nicht gestempelt (gerade entstanden). Text für die Anzeige, etwa „frisch, noch 2 Tage“.
    /// </summary>
    public static string FreshnessText(ItemStack s, double nowMinutes)
    {
        if (!IsPerishable(s.Id)) return "";
        if (!IsStamped(s)) return "frisch";
        double daysLeft = (s.Data - nowMinutes) / MinutesPerDay;
        if (s.Id == Content.Chemistry.ChemistryItems.OiledHide) // sie verdirbt nicht, sie trocknet
            return daysLeft >= 1.5 ? $"in {daysLeft:0} Tagen ein Pelz" : "bald ein Pelz";
        if (daysLeft <= 0.5) return "bald verdorben";
        ushort kept = Wrapping.Is(s.Id) ? Wrapping.Inside(s).Id : s.Id;
        if (ItemRegistry.Get(kept).Food is not null && daysLeft * 24 < Perish(kept).TransitionHours) return $"am Verderben, noch {daysLeft * 24:0} Stunden, sättigt weniger";
        return daysLeft >= 1.5 ? $"noch {daysLeft:0} Tage frisch" : "noch 1 Tag frisch";
    }

    /// <summary>Stand zweier zusammengelegter Stapel (<see cref="Blends"/>): Verfallszeit oder Schmelzen nach Stückzahl gemittelt.</summary>
    public static int MergedData(ItemStack a, ItemStack b)
    {
        if (a.Data == b.Data || !Blends(a.Id)) return a.Data;
        if (Melting.Is(a.Id)) return Melting.Merged(a, b);
        if (a.Data == 0) return b.Data;
        if (b.Data == 0) return a.Data;
        return (int)System.Math.Round(((double)a.Data * a.Count + (double)b.Data * b.Count) / System.Math.Max(1, a.Count + b.Count));
    }
}
