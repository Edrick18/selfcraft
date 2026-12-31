using System.Globalization;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Heilmittel, Abgleich der Zahlen (docs/Heilmittel-Zahlen.md): hält die Maßstäbe fest, nach denen die zehn Heilmittel gesetzt wurden, damit spätere
/// Änderungen sie nicht verletzen. Gerechnet wird mit den echten Lebenswerten (<see cref="Vitals"/>), den Kreaturen, den Rezepten und den Beutetabellen.
/// Die Aufwandspunkte der Zutaten und alle Schwellen sind vorläufig, von Claude gesetzt.
/// </summary>
public static class HealingBalanceTests
{
    private const double Dt = 0.01;

    private static List<ItemDef> Heals() => [.. ItemRegistry.All.Where(d => d.Heal is not null)];

    /// <summary>Ohne Zusatz (keine Wärme, kein Rausch): ein reines Heilmittel.</summary>
    private static bool Pure(HealInfo h) => h.Warmth == 0 && h.Alcohol == 0;

    private static HealInfo H(ushort id) => Healing.Of(id)!;

    private static string Name(ushort id) => ItemRegistry.Get(id).Name;

    private static float BaseLife => new WorldSettings().PlayerHealth;

    /// <summary>Die Reihe der reinen Verbände, die mit jeder Zeit besser wird (die Salbe wirkt anders: langsam und lang).</summary>
    private static readonly ushort[] Chain =
        [ItemIds.Poultice, ItemIds.LinenBandage, ItemIds.HoneyBandage, ItemIds.WaxedBandage, ItemIds.FirstAidKit, ItemIds.SterileBandage];

    // ---------------- Rechnen mit den echten Lebenswerten ----------------

    /// <summary>
    /// Wendet das Heilmittel <paramref name="count"/>-mal an (die erste Anwendung ist nach <see cref="HealInfo.UseSeconds"/> fertig, jede weitere
    /// <paramref name="gap"/> Sekunden nach der vorigen) und lässt <paramref name="horizon"/> Sekunden laufen. Gibt zurück, wie viel Leben
    /// dazugekommen ist; die natürliche Heilung ist abgeschaltet, das Höchstleben sehr hoch, damit nichts verpufft, was nicht an der Vorratsgrenze liegt.
    /// </summary>
    private static float Run(HealInfo h, int count, double gap, double horizon)
    {
        var v = new Vitals(new WorldSettings { PlayerHealth = 1000, HealthRegenSpeed = 0 }) { Health = 100 };
        var damage = new List<(float Amount, DamageCause Cause)>();
        var input = new VitalsInput(0, false, 15);
        int steps = (int)System.Math.Round(horizon / Dt), used = 0;
        double next = h.UseSeconds;
        for (int i = 0; i < steps; i++)
        {
            if (used < count && i * Dt + 1e-9 >= next) { v.ApplyHeal(h); used++; next += gap; }
            v.Tick(Dt, input, damage);
        }
        return v.Health - 100;
    }

    /// <summary>Die Zeit zwischen zwei Anwendungen, wenn man die Taste gehalten lässt: die Anwendungsdauer, nie weniger als die Pause des Servers.</summary>
    private static double Cycle(HealInfo h) => System.Math.Max(h.UseSeconds, Healing.Pause);

    /// <summary>Leben in den ersten zehn Sekunden einer einzelnen Anwendung (das Tempo eines Heilmittels).</summary>
    private static float WithinTenSeconds(HealInfo h) => Run(h, 1, 0, 10);

    /// <summary>Leben je Sekunde, wenn man das Heilmittel zwanzig Sekunden lang ohne Pause nacheinander anwendet (Dauerfolge im Kampf).</summary>
    private static float Sustained(HealInfo h) => Run(h, int.MaxValue, Cycle(h), 20) / 20;

    /// <summary>Wie viel von <paramref name="count"/> Anwendungen ankommt, wenn man sie ohne Pause nacheinander anwendet (1 = nichts geht verloren).</summary>
    private static double ChainedEfficiency(HealInfo h, int count) =>
        Run(h, count, Cycle(h), h.UseSeconds + count * Cycle(h) + 2 * h.Seconds + 10) / (count * h.Total);

    /// <summary>Wie viel ankommt, wenn man jede nächste Anwendung erst anlegt, nachdem die vorige ausgewirkt hat.</summary>
    private static double SpacedEfficiency(HealInfo h, int count) =>
        Run(h, count, h.UseSeconds + h.Seconds + 1, h.UseSeconds + count * (h.UseSeconds + h.Seconds + 1) + 5) / (count * h.Total);

    // ---------------- Aufwand der Zutaten ----------------

    /// <summary>
    /// Aufwandspunkte der Rohstoffe (grob: eine Pflanze vom Feld ist 1; vorläufig, von Claude gesetzt). Leinen sind vier Zwirn aus je vier Flachsfasern, also
    /// vier Pflanzen; Wachs und Wabe je etwa ein halber Bienenstock; Talg ein Jagdfund; die Schüssel kommt zurück; ein Liter Wodka sind 50 Malz, zehn Liter
    /// Bier und 200 Sekunden an der Destille (für die Tinktur teilt er sich auf zwei Becher, siehe <see cref="HealingTinctures.YieldPerLiter"/>).
    /// </summary>
    private static readonly Dictionary<ushort, double> Raw = new()
    {
        [ItemIds.HerbYarrow] = 0.2, [ItemIds.HerbLavender] = 0.2, [ItemIds.ReedStalk] = 0.1, [ItemIds.Linen] = 4, [ItemIds.Beeswax] = 2,
        [ItemIds.Honeycomb] = 2, [ItemIds.Tallow] = 1.5, [ItemIds.Bowl] = 0, [ItemIds.IronPlate] = 8, [ItemIds.CupVodka] = 12,
        [ItemIds.Glass] = 2, [ItemIds.SteelPlate] = 10,
        [ItemIds.Salt] = 0.5, [Selfcraft.Core.Content.EpochIds.Rubber] = 1.5, [ItemIds.SteelTube] = 10, // Infusion und Autoinjektor
    };

    /// <summary>Was Nähzeug (Gewachster Verband) und Messer (Leinenverband) je Herstellung an Abnutzung kosten.</summary>
    private const double NeedleWear = 0.5, KnifeWear = 0.1;

    /// <summary>Aufwand für eine Anwendung dieses Heilmittels (der Verbandskasten geteilt durch seine Anwendungen).</summary>
    private static double Effort(ushort id)
    {
        if (Raw.TryGetValue(id, out double raw)) return raw;
        if (id == ItemIds.CoolPad) return Effort(ItemIds.GelPad); // der Kühlschrank macht den Rest
        if (id == ItemIds.HerbTea || MeadowItems.IsTeaCup(id)) return Cooking.TeaHerbsPerCup * Raw[ItemIds.HerbYarrow]; // Wasser und Feuer kosten nichts
        // ein Liter Wodka mit seinen Kräutern gibt mehrere Becher Tinktur: der Aufwand teilt sich; Honig und Lavendel kommen je Liter, also je Becher dazu
        double tincture = (Raw[ItemIds.CupVodka] + HealingTinctures.HerbsPerLiter * Raw[ItemIds.HerbYarrow]) / HealingTinctures.YieldPerLiter;
        if (id == ItemIds.Tincture) return tincture;
        if (id == ItemIds.HealingDraught)
            return tincture + HealingTinctures.CombsPerLiter * Raw[ItemIds.Honeycomb] + HealingTinctures.LavenderPerLiter * Raw[ItemIds.HerbLavender];
        var recipe = Recipes.All.FirstOrDefault(r => r.Output.Id == id && r.Id is < MeadowItems.FirstRecipe or > MeadowItems.FirstRecipe + 499) ?? throw new Exception($"{Name(id)}: kein Rezept und kein Rohstoff, der Aufwand ist unbekannt");
        double sum = recipe.Tool switch { ToolKind.None => 0, ToolKind.Knife => KnifeWear, _ => NeedleWear };
        for (int i = 0; i < recipe.Inputs.Length; i++) sum += recipe.Amount(i) * Effort(recipe.Inputs[i]);
        return sum / recipe.Output.Count / System.Math.Max(1, Healing.Of(id)?.Uses ?? 1);
    }

    // ---------------- Maßstab 1: jede Epoche heilt klar mehr und schneller ----------------

    [Test]
    public static void EachEpochHealsClearlyMoreAndFasterThanTheOneBefore()
    {
        double lastTotal = 0, lastQuick = 0;
        foreach (var epoch in Enum.GetValues<Epoch>())
        {
            var these = Healing.OfEpoch(epoch).ToList();
            Assert.True(these.Count > 0, $"{epoch}: es gibt Heilmittel");
            double best = these.Max(d => d.Heal!.Total), quick = these.Max(d => WithinTenSeconds(d.Heal!));
            if (epoch == Epoch.Modern)
            {
                // Mehr als das Grundleben soll keine Anwendung heilen, und darunter bleibt nach dem Strom kein ganzer Schritt mehr. Die Moderne heilt darum
                // nur wenig mehr; ihr Nutzen ist ein anderer: Sie verdirbt nie und hilft allen in der Nähe zugleich (OutfitTests).
                Assert.True(best > lastTotal && quick > lastQuick, $"{epoch}: gesamt {best} gegen {lastTotal}, in zehn Sekunden {quick:0.0} gegen {lastQuick:0.0}: nicht schwächer");
                Assert.True(these.All(d => !Farming.IsPerishable(d.Id) && d.Heal!.Uses > 1), $"{epoch}: verdirbt nie, reicht für mehrere Anwendungen");
            }
            else if (epoch > Epoch.Stone)
            {
                Assert.True(best >= lastTotal + 1 && best >= lastTotal * 1.1, $"{epoch}: gesamt {best} gegen {lastTotal} der Zeit davor: klar mehr (mindestens 1 und 10 %)");
                Assert.True(quick >= lastQuick * 1.1, $"{epoch}: in zehn Sekunden {quick:0.0} gegen {lastQuick:0.0}: klar schneller (mindestens 10 %)");
            }
            (lastTotal, lastQuick) = (best, quick);
        }
    }

    [Test]
    public static void ThePureBandagesGrowStepByStepAndCostMoreEachTime()
    {
        double lastEffort = 0, lastSustained = 0;
        for (int i = 0; i < Chain.Length; i++)
        {
            var h = H(Chain[i]);
            double effort = Effort(Chain[i]), sustained = Sustained(h);
            Assert.True(Pure(h), $"{Name(Chain[i])}: rein");
            if (i > 0)
            {
                var before = H(Chain[i - 1]);
                Assert.True(h.Epoch > before.Epoch, $"{Name(Chain[i])}: aus einer späteren Zeit");
                Assert.True(h.Total >= before.Total + 1, $"{Name(Chain[i])}: gesamt mindestens 1 mehr ({h.Total} gegen {before.Total})");
                Assert.True(h.Instant > before.Instant, $"{Name(Chain[i])}: gleich mehr");
                Assert.True(h.UseSeconds < before.UseSeconds, $"{Name(Chain[i])}: kürzer anzulegen");
                Assert.True(sustained > lastSustained, $"{Name(Chain[i])}: in Dauerfolge schneller ({sustained:0.00} gegen {lastSustained:0.00} Leben/s)");
                Assert.True(effort > lastEffort, $"{Name(Chain[i])}: kostet mehr je Anwendung ({effort:0.0} gegen {lastEffort:0.0})");
            }
            (lastEffort, lastSustained) = (effort, sustained);
        }
        // die Salbe: lang und langsam, mehr insgesamt als der Honigverband derselben Zeit, aber weniger gleich, länger anzulegen und wirkend
        var salve = H(ItemIds.WoundSalve);
        var honey = H(ItemIds.HoneyBandage);
        Assert.True(salve.Epoch == honey.Epoch && salve.Total > honey.Total && salve.Instant < honey.Instant && salve.UseSeconds > honey.UseSeconds && salve.Seconds > honey.Seconds,
            "Salbe: mehr, aber langsam und lang");
        Assert.True(salve.UseSeconds >= Heals().Max(d => d.Heal!.UseSeconds), "die Salbe ist das, was man am längsten anlegt");
        Assert.True(salve.Total < H(ItemIds.WaxedBandage).Total, "die Salbe heilt weniger als der Gewachste Verband der nächsten Zeit");
    }

    // ---------------- Maßstab 2: heilen lohnt sich, aber nichts macht den Kampf leicht ----------------

    [Test]
    public static void NoSingleApplicationHealsTheWholeBaseLifeAndHalfOfItComesLate()
    {
        foreach (var d in Heals())
        {
            var h = d.Heal!;
            Assert.True(h.Total < BaseLife, $"{d.Name}: {h.Total} heilen nicht das ganze Grundleben ({BaseLife}) in einer Anwendung");
            Assert.True(h.Instant <= BaseLife / 2, $"{d.Name}: sofort höchstens die Hälfte des Grundlebens");
            Assert.True(h.Instant <= h.Total / 2 + 1e-4, $"{d.Name}: höchstens die Hälfte gleich, der Rest braucht Zeit und gibt dem Gegner Raum");
        }
    }

    [Test]
    public static void NoChainOfApplicationsOutHealsTheStrongestCreature()
    {
        // der stärkste Gegner bei Tag, ohne Rüstung: Schaden je Hieb durch die Pause zwischen den Hieben
        var bear = Creatures.Get(EntityKind.Bear);
        double dps = bear.Damage / bear.StrikePause;
        Assert.True(dps > 3, $"der Bär schlägt mit mehr als drei Leben/s zu (hat {dps:0.0})");
        foreach (var d in Heals())
        {
            float sustained = Sustained(d.Heal!);
            Assert.True(sustained < dps * 0.95, $"{d.Name}: {sustained:0.00} Leben/s in Dauerfolge, der Bär nimmt {dps:0.00}");
        }
    }

    [Test]
    public static void TeaTinctureAndDraughtAreSomewhatWeakerThanTheBestBandageOfTheirTime()
    {
        var extras = Heals().Where(d => !Pure(d.Heal!)).ToList();
        Assert.True(extras.Count >= 3, "Tee, Tinktur und Trank haben Wärme oder Rausch");
        foreach (var d in extras)
        {
            var h = d.Heal!;
            double best = Heals().Where(x => Pure(x.Heal!) && x.Heal!.Epoch == h.Epoch).Max(x => x.Heal!.Total);
            Assert.True(h.Total < best && h.Total >= best * 0.75, $"{d.Name}: {h.Total} gegen {best} des besten reinen Mittels der Zeit: etwas schwächer, nicht nutzlos");
        }
        Assert.True(H(ItemIds.HealingDraught).Total > H(ItemIds.Tincture).Total && H(ItemIds.HealingDraught).Seconds > H(ItemIds.Tincture).Seconds, "der Trank heilt mehr und länger als die Tinktur");
    }

    [Test]
    public static void ThePoulticeIsTheCheapEmergencyFixAndNoMiracle()
    {
        var poultice = H(ItemIds.Poultice);
        Assert.True(poultice.Epoch == Epoch.Stone, "Steinzeit");
        Assert.True(poultice.Total <= BaseLife / 3 + 1e-4, "höchstens ein Drittel des Grundlebens");
        Assert.True(Heals().All(d => d.Heal!.Total >= poultice.Total), "kein Mittel heilt weniger als der Umschlag");
        Assert.True(Heals().Where(d => Pure(d.Heal!) && d.Id != ItemIds.Poultice).All(d => Effort(d.Id) >= Effort(ItemIds.Poultice)),
            "der Umschlag ist der billigste Verband: nur Kräuter und ein Halm (der Tee mit Wärme kostet je Becher auch kaum etwas)");
        Assert.True(Effort(ItemIds.Poultice) < Effort(ItemIds.LinenBandage) * 0.75, "der Umschlag kostet klar weniger als der erste Verband");
    }

    [Test]
    public static void PauseNeverSlowsHonestUseButStopsSpam()
    {
        double shortest = Heals().Min(d => d.Heal!.UseSeconds);
        Assert.True(Healing.Pause < shortest, $"die Pause ({Healing.Pause} s) ist kürzer als jede Anwendung (kürzeste {shortest} s): wer die Taste hält, wird nicht ausgebremst");
        Assert.True(Healing.Pause >= shortest / 2, "und doch nicht viel kürzer: wer die Nachricht ohne Halten schickt, ist höchstens doppelt so schnell");
    }

    // ---------------- Maßstab 3: der Vorrat hat eine Grenze, Anhäufen lohnt nicht ----------------

    [Test]
    public static void TheSupplyIsCappedAndStackingWastesWhatPausingKeeps()
    {
        float maxOver = Heals().Max(d => d.Heal!.Over);
        Assert.True(Healing.PoolCap <= BaseLife, "mehr als das Grundleben im Voraus anzuhäufen ist sinnlos");
        Assert.True(Healing.PoolCap >= 2 * maxOver, $"zwei der stärksten Anwendungen ({maxOver} über Zeit) passen ganz in den Vorrat ({Healing.PoolCap})");
        Assert.True(Healing.PoolCap < 3 * maxOver, "drei der stärksten passen nicht mehr hinein");
        double strongest = 1;
        foreach (var d in Heals().Where(d => d.Heal!.Over > 0))
        {
            var h = d.Heal!;
            Assert.True(ChainedEfficiency(h, 2) > 0.995, $"{d.Name}: zwei hintereinander kommen ganz an");
            double chained = ChainedEfficiency(h, 12);
            Assert.True(chained < 0.95, $"{d.Name}: zwölf hintereinander verlieren etwas (kommen zu {chained * 100:0} % an)");
            Assert.True(SpacedEfficiency(h, 3) > 0.995, $"{d.Name}: wer wartet, bekommt alles ({SpacedEfficiency(h, 3) * 100:0} %)");
            if (d.Id == ItemIds.SterileBandage) strongest = chained;
        }
        Assert.True(strongest < ChainedEfficiency(H(ItemIds.Poultice), 12), "je stärker das Mittel, desto mehr verpufft beim Anhäufen");
    }

    // ---------------- Maßstab 4: Preise ----------------

    [Test]
    public static void TheKitIsNotCheaperPerUseThanTheSingleBandageItIsMadeOf()
    {
        var kit = Recipes.All.Single(r => r.Output.Id == ItemIds.FirstAidKit);
        int bandages = kit.Amount(Array.IndexOf(kit.Inputs, ItemIds.WaxedBandage));
        Assert.Equal(H(ItemIds.FirstAidKit).Uses, bandages, "so viele Gewachste Verbände, wie der Kasten Anwendungen hat");
        Assert.True(Effort(ItemIds.FirstAidKit) >= Effort(ItemIds.WaxedBandage) + 0.5, $"der Kasten ist je Anwendung nicht billiger als der Einzelverband ({Effort(ItemIds.FirstAidKit):0.0} gegen {Effort(ItemIds.WaxedBandage):0.0})");
        Assert.True(!kit.Inputs.Contains(ItemIds.CopperPlate) && !kit.Inputs.Contains(ItemIds.BronzePlate), "Kupfer und Bronze reichen für den Kasten nicht");
        // und je Anwendung heilt er mehr als der Einzelverband (er kostet nicht nur mehr, er ist auch besser)
        Assert.True(H(ItemIds.FirstAidKit).Total > H(ItemIds.WaxedBandage).Total, "der Kasten heilt je Anwendung mehr");
    }

    [Test]
    public static void TinctureIsNotDearerThanTheWaxedBandageAndTheDraughtIsDearerThanTheTincture()
    {
        double tincture = Effort(ItemIds.Tincture), draught = Effort(ItemIds.HealingDraught), waxed = Effort(ItemIds.WaxedBandage);
        Assert.Equal(2, HealingTinctures.YieldPerLiter, "ein Liter Wodka gibt zwei Becher (vorläufig, von Claude gesetzt)");
        Assert.True(tincture <= waxed, $"die Tinktur (Bronzezeit) kostet nicht mehr als der Gewachste Verband der nächsten Zeit ({tincture:0.0} gegen {waxed:0.0})");
        Assert.True(draught > tincture, $"der Heiltrank kostet mehr als die Tinktur ({draught:0.0} gegen {tincture:0.0}): Honig und Lavendel kommen dazu");
        Assert.True(draught <= Effort(ItemIds.SterileBandage), $"und doch nicht mehr als der teuerste Verband, der Sterile ({draught:0.0} gegen {Effort(ItemIds.SterileBandage):0.0})");
        // je Lebenspunkt: die Tinktur nicht über dem Gewachsten Verband, der Trank höchstens die Hälfte darüber (der Honig macht gut ein Drittel seines Preises aus)
        double waxedPerPoint = waxed / H(ItemIds.WaxedBandage).Total;
        Assert.True(tincture / H(ItemIds.Tincture).Total <= waxedPerPoint, "Tinktur: je Lebenspunkt nicht teurer als der Gewachste Verband");
        Assert.True(draught / H(ItemIds.HealingDraught).Total <= waxedPerPoint * 1.5, "Heiltrank: je Lebenspunkt höchstens die Hälfte über dem Gewachsten Verband");
        double sterilePerPoint = Effort(ItemIds.SterileBandage) / H(ItemIds.SterileBandage).Total;
        Assert.True(draught / H(ItemIds.HealingDraught).Total < sterilePerPoint, $"Heiltrank: je Lebenspunkt nicht mehr das teuerste Mittel ({draught / H(ItemIds.HealingDraught).Total:0.00} gegen {sterilePerPoint:0.00} beim Sterilen Verband)");
        // und ehrlich gerechnet: ein ganzer Liter Wodka für einen Becher wäre der alte Preis (das Doppelte beim Wodka)
        double oldTincture = Raw[ItemIds.CupVodka] + HealingTinctures.HerbsPerLiter * Raw[ItemIds.HerbYarrow];
        Assert.True(System.Math.Abs(oldTincture / tincture - HealingTinctures.YieldPerLiter) < 1e-9, "der Preis der Tinktur ist durch die Ausbeute des Liters geteilt");
    }

    [Test]
    public static void NoHealingItemIsAnOutlierInPricePerLifePoint()
    {
        double waxed = Effort(ItemIds.WaxedBandage) / H(ItemIds.WaxedBandage).Total;
        foreach (var d in Heals())
        {
            double perPoint = Effort(d.Id) / d.Heal!.Total;
            Assert.True(perPoint <= waxed * 3, $"{d.Name}: {perPoint:0.00} Aufwand je Lebenspunkt, der Gewachste Verband {waxed:0.00}: kein Ausreißer nach oben");
        }
        // der Sterile Verband kostet je Stück gut die Hälfte mehr als eine Anwendung des Kastens, nicht das Doppelte
        Assert.True(Effort(ItemIds.SterileBandage) < Effort(ItemIds.FirstAidKit) * 1.6, "der Sterile Verband springt im Preis nicht davon");
        var sterile = Recipes.All.Single(r => r.Output.Id == ItemIds.SterileBandage);
        Assert.True(sterile.Output.Count == 2 && sterile.Amount(Array.IndexOf(sterile.Inputs, ItemIds.CupVodka)) == 1, "ein Becher Wodka wäscht zwei Verbände aus");
    }

    // ---------------- Maßstab 5: die Beute hilft, ersetzt aber keine Heilkunst ----------------

    /// <summary>Wie viel sofort anwendbares Leben eine Truhe dieser Epoche im Mittel an Heilmitteln hergibt (ein Verbandskasten zählt mit seinen übrigen Anwendungen).</summary>
    private static double ChestLife(Epoch epoch, bool rich)
    {
        var table = Loot.Table(epoch, rich);
        var (min, max) = Loot.Rolls(epoch, rich);
        double rolls = (min + max) / 2.0, total = table.Sum(e => e.Weight), life = 0;
        foreach (var e in table)
        {
            if (ItemRegistry.Get(e.Item).Heal is not { } h) continue;
            double uses = h.Uses > 1 ? h.Uses * (1 - (e.WearMin + e.WearMax) / 2) : 1;
            life += rolls * e.Weight / total * (e.Min + e.Max) / 2.0 * h.Total * uses;
        }
        return life;
    }

    [Test]
    public static void OldChestsHealALittleButNeverMuch()
    {
        // wie in Vintage Story: Umschläge und Verbände, egal aus welcher Zeit; was mehr kann, stellt man selbst her
        ushort[] simple = [ItemIds.Poultice, ItemIds.LinenBandage, ItemIds.HoneyBandage, ItemIds.WoundSalve];
        foreach (var epoch in RuinChests.Epochs)
        {
            double plain = ChestLife(epoch, false), rich = ChestLife(epoch, true);
            Console.WriteLine($"    {epoch}: gewöhnlich {plain:0.0}, reich {rich:0.0} Leben je Truhe");
            Assert.True(plain is > 0.4 and <= 4, $"{epoch}, gewöhnliche Truhe: {plain:0.0} Leben in Heilmitteln");
            Assert.True(rich > plain * 1.5 && rich <= 10, $"{epoch}, reiche Truhe: {rich:0.0} Leben in Heilmitteln, höchstens zwei Drittel des Grundlebens");
            foreach (ushort item in Loot.ItemsOf(epoch, true).Concat(Loot.ItemsOf(epoch, false)))
                Assert.True(ItemRegistry.Get(item).Heal is null || simple.Contains(item), $"{epoch}: {ItemRegistry.Get(item).Name} macht man selbst");
        }
    }

    // ---------------- Die Tabelle in docs/Heilmittel-Zahlen.md stimmt mit dem Spiel überein ----------------

    [Test]
    public static void TheNumbersFileMatchesTheGame()
    {
        string? dir = AppContext.BaseDirectory, file = null;
        while (dir is not null && file is null)
        {
            string candidate = Path.Combine(dir, "docs", "Heilmittel-Zahlen.md");
            if (File.Exists(candidate)) file = candidate;
            dir = Path.GetDirectoryName(dir);
        }
        if (file is null) return; // ohne die Quellen daneben (etwa ein kopiertes Testverzeichnis) gibt es nichts zu vergleichen

        var german = new NumberFormatInfo { NumberDecimalSeparator = "," };
        string N(float v) => v.ToString("0.#", german);
        var rows = File.ReadAllLines(file).Where(l => l.StartsWith('|')).Select(l => l.Trim('|').Split('|').Select(c => c.Trim()).ToArray()).ToList();
        foreach (var d in Heals())
        {
            var h = d.Heal!;
            var row = rows.FirstOrDefault(r => r.Length >= 7 && r[0] == d.Name) ?? throw new Exception($"{d.Name}: steht nicht in docs/Heilmittel-Zahlen.md");
            string[] expected = [N(h.Instant), N(h.Over), N(h.Seconds), N(h.UseSeconds), N(h.Total)];
            for (int i = 0; i < expected.Length; i++)
                Assert.Equal(expected[i], row[2 + i], $"{d.Name}: Spalte {2 + i} in docs/Heilmittel-Zahlen.md");
        }
        string text = File.ReadAllText(file);
        Assert.True(text.Contains($"Vorratsgrenze {Healing.PoolCap:0}") && text.Contains($"Pause {Healing.Pause.ToString("0.#", german)} s"), "die Konstanten stehen in der Datei");
    }
}
