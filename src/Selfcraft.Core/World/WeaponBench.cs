using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>Waffenbank, vier Richtungen (<see cref="Selfcraft.Core.World.WeaponBench"/>).</summary>
    public const ushort WeaponBench = GunPartsFrom;
}

/// <summary>Womit man an der Waffenbank arbeitet.</summary>
public enum BenchTool : byte
{
    Knife,  // Messer jeder Art: schnitzen
    Hammer, // Hammer jeder Art: treiben, zusammensetzen
    Drill,  // Löffelbohrer oder Brustbohrer: Läufe bohren
    File,   // Feile: Züge ziehen, glätten
}

/// <summary>
/// Ein Schritt an der Waffenbank: Erst liegen die Teile auf (<see cref="Parts"/>), dann arbeitet man <paramref name="Seconds"/> Sekunden mit dem
/// Werkzeug. Als Zutat geht auch „jeder Stamm“ (<see cref="Recipes.AnyLog"/>): Seine Holzart behält das Ergebnis (<see cref="GunWood"/>). In einem Plan
/// für eine Schusswaffe steht ein Lauf oder Schaft für jeden, der an sie passt (<see cref="BenchPlan.Accepts"/>).
/// </summary>
public sealed record BenchStep(string Name, BenchTool Tool, double Seconds, params (ushort Item, int Count)[] Parts)
{
    /// <summary>Wie die Arbeit klingt, wenn es nicht nach dem Werkzeug geht (Leimen, Wickeln).</summary>
    public Sound Own { get; init; }
}

/// <summary>
/// Was man auf der Waffenbank bauen kann: die Schritte der Reihe nach. <paramref name="Id"/> steht im Spielstand der Bank: nie umnummerieren, auf der
/// sicheren Seite ist die Kennung des Gegenstands.
/// </summary>
public sealed record BenchPlan(int Id, ushort Output, Epoch Epoch, BenchStep[] Steps)
{
    /// <summary>Alle Teile in der Reihenfolge, in der sie aufgelegt werden: je Eintrag ein Feld der Bank.</summary>
    public (ushort Item, int Count, int Step)[] Parts { get; } = [.. Steps.SelectMany((s, i) => s.Parts.Select(p => (p.Item, p.Count, i)))];

    public double Seconds => Steps.Sum(s => s.Seconds);

    /// <summary>Entsteht hier ein Teil zum Anbauen (und keine ganze Waffe)? Danach ordnet die Auswahl.</summary>
    public bool MakesPart => GunParts.Of(Output) is not null;

    /// <summary>Womit man das fertige Stück später ausbessert (<see cref="WeaponBench.Repair"/>), 0 = gar nicht.</summary>
    public ushort RepairWith { get; init; } = ItemIds.IronPlate;

    /// <summary>So viele Stück entstehen auf einmal; mehr als eines nur bei Patronen.</summary>
    public int Count { get; init; } = 1;

    /// <summary>Wird hier etwas Abgenutztes ausgebessert statt gebaut? Dann liegt es auf dem ersten Feld.</summary>
    public bool IsRepair => Id < 0;

    /// <summary>Passt dieser Gegenstand auf das Feld <paramref name="part"/>?</summary>
    public bool Accepts(int part, ushort item)
    {
        ushort want = Parts[part].Item;
        return GunItems.Of(Output) is not null && GunParts.Of(want) is { } p ? GunParts.Fits(Output, p.Slot, item) : Recipes.Accepts(want, item);
    }

    /// <summary>Wie die Zutat heißt: „Lauf (kurz, normal oder lang)“ oder „Rahmenschaft oder Klappschaft“, wenn jeder passende geht, sonst der Gegenstand.</summary>
    public string PartName(int part) => GunItems.Of(Output) is not null && GunParts.Of(Parts[part].Item) is { } p && GunParts.For(Output, p.Slot).Skip(1).Any()
        ? p.Slot == PartSlot.Barrel ? $"{p.Name} (kurz, normal oder lang)" : string.Join(" oder ", GunParts.For(Output, p.Slot).OrderBy(x => x.Item != p.Item).Select(x => x.Name))
        : Recipes.IngredientName(Parts[part].Item);

    /// <summary>
    /// Das fertige Stück aus dem, was auf der Bank liegt: mit der Holzart des Stamms oder Stabs, der zuerst aufliegt, und der Sehne (<see cref="Bowyer"/>).
    /// Bei einer Schusswaffe gehört noch die Nummer ihrer Bauart dazu (<see cref="Build"/>).
    /// </summary>
    public ItemStack Result(IReadOnlyList<ItemStack> laid) => Bowyer.Finished(IsRepair ? laid[0] with { Data = 0 } :
        GunWood.Carries(Output) ? GunWood.With(new ItemStack(Output, 1), laid.Select(GunWood.In).FirstOrDefault(w => w > 0)) : new ItemStack(Output, Count), laid);

    /// <summary>Reicht dafür der Schnitzbock (<see cref="BlockIds.CarvingHorse"/>)? Alles bis zur Kupferzeit, was nur Messer und Hammer braucht.</summary>
    public bool OnHorse => Epoch <= Epoch.Copper && Steps.All(s => s.Tool is BenchTool.Knife or BenchTool.Hammer);

    /// <summary>Die Bauart der fertigen Schusswaffe aus den aufgelegten Teilen, null bei allem anderen.</summary>
    public GunBuild? Build(IEnumerable<ItemStack> laid) => IsRepair || GunItems.Of(Output) is null ? null : GunBuild.Of(Output, laid.Select(FittedPart.Of));
}

/// <summary>
/// Die Waffenbank (ab der Bronzezeit): Man wählt einen Bauplan, legt die Teile auf und arbeitet sie mit gehaltener Taste Schritt für Schritt
/// zusammen; die Waffe wächst dabei sichtbar. Bögen und Armbrüste benutzen dieselbe Bank mit eigenen Schrittlisten: einen Plan an
/// <see cref="Plans"/> anhängen genügt. Alle Zahlen sind vorläufig (Entwurf von Claude).
/// </summary>
public static partial class WeaponBench
{
    /// <summary>So viele verschiedene Teile hat ein Plan höchstens.</summary>
    public const int Slots = 10;

    /// <summary>Genauer als sauber geht es an der Bank nicht (<see cref="PartGrade"/>): Teile darüber kommen von den Werkzeugmaschinen.</summary>
    public const PartGrade BestGrade = PartGrade.Clean;

    public static readonly ModernKind[] Kinds =
    [
        new(BlockIds.WeaponBench, "weapon_bench", "Waffenbank")
        {
            Faced = true, Container = ContainerKind.WeaponBench, Hardness = 2, Material = BlockMaterial.Wood, Tile = TileTop,
            Box = _ => (0, 0, 0, 16, 14, 16),
        },
    ];

    /// <summary>Waffenbank oder Schnitzbock (<see cref="Horse"/>): Beide bedient man gleich.</summary>
    public static bool Is(ushort id) => Modern.ItemOf(id) is BlockIds.WeaponBench or BlockIds.CarvingHorse;

    /// <summary>Geht dieser Bauplan an diesem Block? Am Schnitzbock nur, was ohne Schraubstock auskommt.</summary>
    public static bool Allows(ushort block, BenchPlan plan) => !IsHorse(block) || plan.OnHorse;

    // ---------------- Kacheln ----------------

    /// <summary>Oberflächen der ganzen Gruppe: Bank, Metalle, Pulver und Zubehör. Ab <see cref="TileWood0"/> je Holzart ein geölter Schaft (<see cref="TreeKind"/>).</summary>
    public const int TileTop = 0, TileSide = 1, TileEnd = 2, TileBarrel = 3, TileBright = 4, TileBrass = 5, TileBore = 6, TileLead = 7, TilePowder = 8, TilePaper = 9,
        TileMatch = 10, TileEmber = 11, TileLeather = 12, TileSulfur = 13, TileRaw = 14, TileDamp = 15, TileCake = 16, TileFlint = 17, TileSpring = 18, TileTeeth = 19,
        TileWood0 = 20, TileHorn = 40, TileMix = 41;

    /// <summary>Ab der Industrie: brünierter, geschliffener und mattschwarzer Stahl, Edelstahl, Flintenhülsen für Schrot und Kugel, Gläser, Leuchtpunkt, Lampe, Pulver.</summary>
    public const int TileBlued = 42, TileSteel = 43, TileDark = 44, TileStainless = 45, TileHull = 46, TileSlugHull = 47, TileGlass = 48, TileRedDot = 49, TileLamp = 50,
        TileLampLit = 51, TilePropellant = 52, TileDough = 53, TileCopper = 54;

    /// <summary>Kachel eines Schafts aus dieser Holzart (<see cref="GunWood"/>); ohne gemerkte Holzart Walnuss.</summary>
    public static int WoodTile(int wood) => Tile(TileWood0 + (int)(GunWood.Kind(wood) ?? TreeKind.Walnut));

    public static int Tile(int k) => Modern.Tile(ModernGroup.GunParts, k);

    // ---------------- Pläne ----------------

    /// <summary>
    /// Ein Lauf in seinen drei Längen: Der kurze kommt aus dem kurzen Rohling, der lange aus beiden zusammen; beim Pistolenlauf ist auch der normale kurz.
    /// </summary>
    private static IEnumerable<BenchPlan> Barrels(ushort first, Epoch epoch, double drill, bool pistol, params BenchStep[] finish)
    {
        BenchStep Drill(ushort blank) => new("Lauf bohren", BenchTool.Drill, drill, (blank, 1));
        BenchStep trim = new("Kürzen", BenchTool.File, 4);
        BenchPlan Plan(int length, params BenchStep[] steps) => new(first + length, (ushort)(first + length), epoch, [.. steps, .. finish]);
        yield return pistol ? Plan(0, Drill(ItemIds.ShortBarrelBlank), trim) : Plan(0, Drill(ItemIds.ShortBarrelBlank));
        yield return Plan(1, Drill(pistol ? ItemIds.ShortBarrelBlank : ItemIds.BarrelBlank));
        yield return pistol ? Plan(2, Drill(ItemIds.BarrelBlank), trim)
            : Plan(2, new BenchStep("Rohlinge verbinden", BenchTool.Hammer, 6, (ItemIds.BarrelBlank, 1), (ItemIds.ShortBarrelBlank, 1)), new BenchStep("Lauf bohren", BenchTool.Drill, drill * 1.3));
    }

    private static BenchPlan Stock(ushort item, Epoch epoch, double seconds, bool oiled) => new(item, item, epoch,
        [oiled ? new("Schaft schnitzen", BenchTool.Knife, seconds, (Recipes.AnyLog, 1), (ItemIds.Tallow, 1)) : new("Schaft schnitzen", BenchTool.Knife, seconds, (Recipes.AnyLog, 1))]);

    /// <summary>Eine Waffe aus fertigen Teilen: Lauf und Schaft, dann das Schloss, dann die Beschläge.</summary>
    private static BenchPlan Gun(ushort gun, double seconds, params BenchStep[] rest)
    {
        var g = GunItems.Of(gun)!;
        return new(gun, gun, g.Epoch, [new("Lauf einlegen", BenchTool.Hammer, seconds, [.. g.Standard.Select(p => (p, 1))]), .. rest]);
    }

    private static readonly BenchStep Lock = new("Schloss einsetzen", BenchTool.Hammer, 5, (ItemIds.Flintlock, 1));

    public static readonly IReadOnlyList<BenchPlan> Plans =
    [
        // Waffen
        Gun(ItemIds.HandCannon, 4, new BenchStep("Lunte anbringen", BenchTool.Hammer, 4, (ItemIds.IronPlate, 1), (ItemIds.MatchCord, 1))),
        Gun(ItemIds.Matchlock, 5, new("Luntenschloss einsetzen", BenchTool.Hammer, 5, (ItemIds.MatchMechanism, 1)), new("Stützgabel schnitzen", BenchTool.Knife, 5, (ItemIds.Stick, 2)),
            new("Beschläge anbringen", BenchTool.Hammer, 4, (ItemIds.IronPlate, 1))),
        Gun(ItemIds.Musket, 5, Lock, new BenchStep("Beschläge anbringen", BenchTool.Hammer, 5, (ItemIds.IronPlate, 1))),
        Gun(ItemIds.FlintRifle, 5, Lock, new BenchStep("Beschläge anbringen", BenchTool.Hammer, 6, (ItemIds.BronzePlate, 1))),
        Gun(ItemIds.FlintPistol, 4, Lock, new BenchStep("Beschläge anbringen", BenchTool.Hammer, 4, (ItemIds.IronPlate, 1))),
        Gun(ItemIds.Blunderbuss, 5, Lock, new BenchStep("Beschläge anbringen", BenchTool.Hammer, 5, (ItemIds.BronzePlate, 1))),
        // Teile
        .. Barrels(ItemIds.RoughBarrel0, Epoch.Iron, 8, pistol: false),
        .. Barrels(ItemIds.SmoothBarrel0, Epoch.Mechanics, 12, pistol: false, new BenchStep("Lauf glätten", BenchTool.File, 5)),
        .. Barrels(ItemIds.RifledBarrel0, Epoch.Mechanics, 12, pistol: false, new BenchStep("Züge ziehen", BenchTool.File, 16)),
        .. Barrels(ItemIds.PistolBarrel0, Epoch.Mechanics, 7, pistol: true, new BenchStep("Lauf glätten", BenchTool.File, 4)),
        .. Barrels(ItemIds.FunnelBarrel0, Epoch.Mechanics, 10, pistol: false, new BenchStep("Trichter treiben", BenchTool.Hammer, 7, (ItemIds.BronzePlate, 1))),
        Stock(ItemIds.PoleStock, Epoch.Iron, 6, oiled: false),
        Stock(ItemIds.RifleStock, Epoch.Iron, 9, oiled: true),
        Stock(ItemIds.PistolStock, Epoch.Mechanics, 7, oiled: true),
        new(ItemIds.Bayonet, ItemIds.Bayonet, Epoch.Mechanics,
        [
            new("Klinge treiben", BenchTool.Hammer, 6, (ItemIds.IronPlate, 2)),
            new("Klinge schleifen", BenchTool.File, 6),
        ]),
        .. Later(),
        .. Bowyer.Plans(), // Bögen, Armbrüste und ihre Teile
    ];

    private static readonly Dictionary<int, BenchPlan> ById = Plans.ToDictionary(p => p.Id);

    /// <summary>Der Plan mit dieser Nummer; eine negative bessert den Gegenstand mit dieser Kennung aus.</summary>
    public static BenchPlan? Plan(int id) => id is < 0 and >= -ushort.MaxValue ? Repair((ushort)-id) : ById.GetValueOrDefault(id);

    private static readonly Dictionary<ushort, BenchPlan> ByOutput = Plans.ToDictionary(p => p.Output);

    public static BenchPlan? For(ushort output) => ByOutput.GetValueOrDefault(output);

    /// <summary>
    /// Ausbessern: das abgenutzte Stück auflegen, ein Ersatzteil dazu und mit dem Hammer arbeiten. Bauart, Ladung und Holzart bleiben. Null, wenn sich dieser
    /// Gegenstand nicht abnutzt oder nicht von der Bank kommt.
    /// </summary>
    public static BenchPlan? Repair(ushort item) => Bowyer.Repair(item) ??
        (For(item) is { RepairWith: not 0 } plan && ItemRegistry.Get(item).Durability > 0
            ? new BenchPlan(-item, item, plan.Epoch, [new("Ausbessern", BenchTool.Hammer, RepairSeconds, (item, 1), (plan.RepairWith, 1))]) : null);

    public const double RepairSeconds = 6;

    /// <summary>Lässt sich dieses Stück jetzt ausbessern?</summary>
    public static bool Worn(ItemStack s) => !s.IsEmpty && s.Data > 0 && Repair(s.Id) is not null;

    // ---------------- Lexikon ----------------

    public static string ToolName(BenchTool tool) => tool switch
    {
        BenchTool.Knife => "Messer",
        BenchTool.Hammer => "Hammer",
        BenchTool.Drill => "Löffelbohrer",
        _ => "Feile",
    };

    /// <summary>Das Bauen im Nachschlagewerk: je Teil ein Eintrag, damit man es von jedem Teil aus findet.</summary>
    public static IEnumerable<ProcessRecipe> Processes()
    {
        foreach (var plan in Plans)
        {
            int at = 0;
            string how = (plan.OnHorse ? "Am Schnitzbock oder auf der Waffenbank" : "Auf der Waffenbank") + ", Schritt für Schritt: " + string.Join(", ", plan.Steps.Select(s =>
            {
                var parts = s.Parts.Select(p => (p.Count > 1 ? $"{p.Count} × " : "") + plan.PartName(at++)).ToList();
                return $"{s.Name} ({ToolName(s.Tool)}{(parts.Count > 0 ? ": " + string.Join(", ", parts) : "")})";
            })) + ".";
            foreach (var (item, count, _) in plan.Parts)
            {
                // Lauf und Schaft einer Waffe: jeder, der passt
                var fitting = GunItems.Of(plan.Output) is not null && GunParts.Of(item) is { } p ? GunParts.For(plan.Output, p.Slot).Select(x => x.Item) : [item == Recipes.AnyLog ? BlockIds.Log : item];
                foreach (ushort input in fitting) yield return new ProcessRecipe(ContainerKind.WeaponBench, input, plan.Output, count, plan.Count, Note: how);
            }
        }
    }
}
