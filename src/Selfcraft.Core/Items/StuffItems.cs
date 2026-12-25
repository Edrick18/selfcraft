using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    /// <summary>
    /// Stoffe aus der Natur (<see cref="StuffItems"/>): 2482–2519. Die Nummern liegen im Bereich des Denkenden Lagers, das nur die ersten zwei braucht;
    /// die Stoffe gehören nicht zur Moderne (<see cref="Modern.GroupOf"/>).
    /// </summary>
    public const ushort StuffFrom = CellsItemsFrom + 2, StuffTo = OutfitItemsFrom;

    public const ushort Rope = StuffFrom, Resin = StuffFrom + 1, Pitch = StuffFrom + 2, CattailRoot = StuffFrom + 3, CookedCattailRoot = StuffFrom + 4,
        Compost = StuffFrom + 5;

    /// <summary>Leinöl, literweise im Fass, und der Eimer damit.</summary>
    public const ushort LinseedOil = StuffFrom + 6, BucketLinseedOil = StuffFrom + 8;

    /// <summary>Ein abgeschnittenes Stück Liane.</summary>
    public const ushort VineStrand = StuffFrom + 7;
}

/// <summary>
/// Stoffe, die Vintage Story hat und die hier fehlten: Gegenstände, Rezepte (3750–3799) und Kurztexte. Mengen und Zeiten stammen, wo nicht anders vermerkt, aus
/// Vintage Story 1.22.7; die Herkunft steht im Bauplan.
/// </summary>
public static class StuffItems
{
    /// <summary>Alle Gegenstände der Gruppe mit eigenem Körper; das Leinöl sieht aus wie die anderen Flüssigkeiten. Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Ids = [ItemIds.Rope, ItemIds.VineStrand, ItemIds.Resin, ItemIds.Pitch, ItemIds.CattailRoot, ItemIds.CookedCattailRoot, ItemIds.Compost];

    public static bool Is(ushort id) => id >= ItemIds.StuffFrom && id < ItemIds.StuffTo;

    public static IEnumerable<ItemDef> Defs() =>
    [
        new(ItemIds.Rope, "rope", "Seil", StuffParts.Tile(StuffParts.Rope), Stack: 16),
        new(ItemIds.VineStrand, "vine_strand", "Lianenstrang", StuffParts.Tile(StuffParts.VineStem), Stack: 64),
        new(ItemIds.Resin, "resin", "Harz", StuffParts.Tile(StuffParts.Resin), Stack: 32),
        new(ItemIds.Pitch, "pitch", "Pech", StuffParts.Tile(StuffParts.Pitch), Stack: 64),
        new(ItemIds.CattailRoot, "cattail_root", "Rohrkolbenwurzel", StuffParts.Tile(StuffParts.RootSkin), Stack: 64),
        new(ItemIds.CookedCattailRoot, "cooked_cattail_root", "Gegarte Rohrkolbenwurzel", StuffParts.Tile(StuffParts.RootRoast), new FoodInfo(100, FoodGroup.Vegetable), Stack: 64),
        new(ItemIds.Compost, "compost", "Kompost", StuffParts.Tile(StuffParts.Compost), Stack: 64),
        new(ItemIds.LinseedOil, "linseed_oil", "Leinöl (Liter)", StuffParts.Tile(StuffParts.LinseedOil)),
        new(ItemIds.BucketLinseedOil, "bucket_linseed_oil", "Eimer mit Leinöl", StuffParts.Tile(StuffParts.OilBucket), Stack: 1),
    ];

    // ---------------- Seil ----------------

    /// <summary>Ein Seil: sechs Schilfhalme oder drei Lianenstränge, wie in Vintage Story.</summary>
    public const int ReedPerRope = 6, VinesPerRope = 3;

    public static IEnumerable<Recipe> Recipes()
    {
        static Recipe R(int id, ushort output, int count, string shape, params (ushort Item, int Count)[] parts) =>
            new(id, new ItemStack(output, count), [.. parts.Select(p => p.Item)]) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] };

        const int reed = ReedPerRope / 3, vine = VinesPerRope / 3;
        yield return R(3750, ItemIds.Rope, 1, "###", (ItemIds.ReedStalk, reed), (ItemIds.ReedStalk, reed), (ItemIds.ReedStalk, reed));
        yield return R(3751, ItemIds.Rope, 1, "###", (ItemIds.VineStrand, vine), (ItemIds.VineStrand, vine), (ItemIds.VineStrand, vine));
    }

    // ---------------- Pech ----------------

    /// <summary>
    /// Pech im Kochtopf: Je Liter zwei Harz und zwei Holzkohle (Vintage Story: dasselbe, die Holzkohle gemahlen). Ein Liter gibt so viele Stücke wie beim
    /// Hautleim. Zeiten wie beim Hautleim (vorläufig).
    /// </summary>
    public const int ResinPerPitch = 2, CharcoalPerPitch = 2, PitchPerLiter = 2;
    public const double PitchSeconds = Bowyer.GlueSeconds, PitchSecondsPerLiter = Bowyer.GlueSecondsPerHide;

    /// <summary>Gehört zum Pech in den Kochtopf.</summary>
    public static bool IsPitchPart(ushort id) => id is ItemIds.Resin or ItemIds.Charcoal;

    // ---------------- Pilze ----------------

    /// <summary>
    /// Die beiden Pilze des Waldbodens. Wie in Vintage Story ist der Pilz in der Hand derselbe wie im Wald, darum hat er keine eigene Nummer; so passt er auch
    /// in den Blumentopf.
    /// </summary>
    public const ushort Porcino = BlockIds.Mushroom0, FlyAgaric = BlockIds.Mushroom0 + 1;

    /// <summary>Was ein Pilz roh und je Portion im Topf bringt (Vintage Story: dasselbe für alle Sorten, auch die giftigen).</summary>
    public const float MushroomSatiety = 80, MushroomInPot = 120;

    /// <summary>Ein Fliegenpilz nimmt so viele Lebenspunkte, verteilt auf so viele Sekunden, und berauscht (Vintage Story: 6,5 in 10 s, Rausch 0,4).</summary>
    public const float AgaricHarm = 6.5f, AgaricSeconds = 10, AgaricHigh = 0.4f;

    /// <summary>Was diesen Block essbar macht, null = nichts.</summary>
    public static FoodInfo? FoodOf(ushort block) => BlockIds.IsMushroom(block) ? new FoodInfo(MushroomSatiety, FoodGroup.Vegetable) : null;

    // ---------------- Kompost ----------------

    /// <summary>Kompost reift im trockenen Fass: So viel Verdorbenes gibt einen, nach so vielen Spielstunden (Vintage Story: 64 geben 16 in 480 Stunden).</summary>
    public const int RotPerCompost = 4;
    public const double CompostHours = 480;

    public static IEnumerable<Barrels.Recipe> BarrelRecipes() => [new(0, ItemIds.Rot, RotPerCompost, 0, ItemIds.Compost, 1, Hours: CompostHours)];

    // ---------------- Leinöl ----------------

    /// <summary>
    /// So viele Leinsamen geben in der Obstpresse einen Liter, und ein Liter füllt eine Öllampe. Eine Lampe kostet also so viel Lein wie das Öl für eine in
    /// Vintage Story (dort gekocht: 3 Leinmehl je Zehntelliter, ein halber Liter je Lampe).
    /// </summary>
    public const int GrainPerLiter = 15;

    /// <summary>Für das Nachschlagewerk: pressen und Lampen füllen.</summary>
    public static IEnumerable<ProcessRecipe> Processes()
    {
        yield return new ProcessRecipe(ContainerKind.FruitPress, ItemIds.FlaxGrain, ItemIds.BucketLinseedOil, GrainPerLiter, 1, ItemIds.Bucket,
            $"In der Obstpresse ({GrainPerLiter} Leinsamen je Liter): Leinsamen in den Korb, einen Holzeimer darunter, mit leerer Hand die rechte Maustaste halten.");
        yield return new ProcessRecipe(ContainerKind.Barrel, ItemIds.BucketLinseedOil, BlockIds.OilLamp, 1, 1, ItemIds.OilLampEmpty,
            "Mit der leeren Öllampe in der Hand auf ein Fass mit Leinöl oder auf die Presse mit dem Eimer darunter klicken: Ein Liter füllt eine Lampe.");
    }

    // ---------------- Texte ----------------

    /// <summary>Wozu man es braucht (<see cref="ItemCatalog.OtherUses"/>), null für alles andere.</summary>
    public static string? Use(ushort id) => id switch
    {
        ItemIds.Rope => "Dicker als Zwirn und reißfest: zum Ziehen, Hängen und Festmachen",
        ItemIds.VineStrand => $"{VinesPerRope} Stränge, zusammengedreht, geben ein Seil",
        ItemIds.Resin => $"Klebt und dichtet ab; brennt kurz und heiß. {ResinPerPitch} Harz und {CharcoalPerPitch} Holzkohle geben im Kochtopf Pech",
        ItemIds.Pitch => "Kleber der Steinzeit: Warm ist es zäh, kalt wird es hart. Es hält Klingen am Schaft und macht Fugen dicht",
        ItemIds.CattailRoot => "Roh ist sie zäh und nicht zu essen; auf der Feuerstelle gegart macht sie satt",
        ItemIds.CookedCattailRoot => "Notnahrung aus dem Schlamm: stärkereich und auch im Frühling zu finden, wenn noch nichts reif ist",
        ItemIds.Compost => "Wie der gemischte Dünger, nur ohne Mist und Knochenmehl: Aus dem Verdorbenen der Vorratskammer wird wieder guter Boden",
        ItemIds.LinseedOil or ItemIds.BucketLinseedOil => "Ein Liter füllt eine Öllampe: Leere Lampe in die Hand und auf das Fass oder die Presse klicken",
        Porcino => "Schmeckt roh, macht in Suppe und Eintopf aber mehr satt",
        FlyAgaric => $"Giftig, roh wie gekocht: Er nimmt {AgaricHarm:0.#} Leben in {AgaricSeconds:0} Sekunden und steigt zu Kopf. Rot mit weißen Tupfen heißt Finger weg",
        _ => null,
    };

    /// <summary>Wo man es findet (<see cref="ItemCatalog.Source"/>), null für alles andere.</summary>
    public static string? Source(ushort id) => id switch
    {
        ItemIds.VineStrand => "Lianen abschneiden: In warmen, feuchten Wäldern hängen sie unter den Kronen, sonst selten an alten Mauern. Was unter dem Schnitt hängt, fällt mit herunter",
        ItemIds.Resin => $"Rechtsklick auf eine Kiefer, an der Harz herunterläuft (etwa einer von hundert Stammblöcken); es braucht kein Werkzeug. Nach {WildStuffs.ResinHours / 24:0} Tagen ist es wieder da",
        ItemIds.Pitch => $"{ResinPerPitch} Harz und {CharcoalPerPitch} Holzkohle im Kochtopf über dem Feuer, das gibt {PitchPerLiter} Pech",
        ItemIds.CattailRoot => "Rohrkolben am Ufer zweimal abschlagen: Beim ersten Mal gibt er seine Halme, die Stoppeln bleiben stehen; aus ihnen kommt beim zweiten Mal die Wurzel, dann ist die Pflanze weg",
        ItemIds.CookedCattailRoot => "Rohrkolbenwurzel auf der Feuerstelle garen",
        ItemIds.Compost => $"{RotPerCompost} Verdorbenes je Stück in ein trockenes Fass legen und {CompostHours / 24:0} Tage liegen lassen",
        Porcino => "Im Wald vom Boden pflücken, mit bloßer Hand; je feuchter der Wald, desto mehr. Hut und Stiel sind braun und hell, ohne Tupfen",
        FlyAgaric => "Steht im Wald zwischen den Steinpilzen, etwa jeder dritte Pilz ist einer",
        _ => null,
    };
}
