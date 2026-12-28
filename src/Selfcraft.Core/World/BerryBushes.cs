using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>Beerensträucher (<see cref="BerryBushes"/>): je Art <see cref="BerryBushes.Forms"/> Blöcke, der Bereich reicht bis 14299.</summary>
    public const ushort BerryBushFrom = 14100, BerryBushEnd = 14300;
}

/// <summary>Was der Strauch gerade tut. Jung, leer, Winterruhe, Blüte, reifend, reif; dazu der Steckling, der noch keine Wurzeln hat.</summary>
public enum BushStage : byte { Young, Empty, Dormant, Blossom, Ripening, Ripe, Cutting }

/// <summary>Zustand: davon hängt ab, wie viel er trägt und wie viel er vom Boden zehrt.</summary>
public enum BushHealth : byte { Barren, Poor, Healthy, Lush }

public enum BushSize : byte { Low, Medium, Large }

/// <summary>Eigenschaften, je Paar höchstens eine. Der Steckling erbt sie von der Mutter und trägt sie in <see cref="ItemStack.Extra"/>.</summary>
[Flags]
public enum BushTraits : byte
{
    None = 0,
    PoorYield = 1, RichYield = 2,
    ShortHold = 4, LongHold = 8,
    WeakRoots = 16, StrongRoots = 32,
    SingleBerries = 64, Clusters = 128,
}

/// <summary>
/// Wo eine Art wild wächst. Je Chunk-Säule mit <paramref name="Chance"/> mal <see cref="Tries"/> ein Fleck: Seine Mitte liegt irgendwo darin, dort müssen Jahresmittel (°C),
/// Regen, Fruchtbarkeit und Wald (0 bis 1) passen, und sie darf höchstens zu diesem Anteil zwischen Meer und Himmel liegen. Mehrere Sträucher je Fleck, gestreut um die Mitte.
/// </summary>
public sealed record BerryPatch(double Chance, double MinT, double MaxT, double MinRain, double MaxRain, double MinSoil, double MaxSoil, double MinForest, double MaxForest,
    double MaxHigh, BerryRoll Amount, BerryRoll Spread)
{
    /// <summary>In Vintage Story wird jede Menge mit einem Wurf von 0,5 bis 4,5 malgenommen. Bei so kleinen Mengen ist das dasselbe wie das Mittel davon.</summary>
    public const double Tries = 2.5;

    /// <summary>Wächst auch unter Bäumen: im dichten Wald kommen weitere Flecken dazu (<see cref="TreeChance"/>).</summary>
    public bool UnderTrees { get; init; }

    /// <summary>
    /// Chance auf den zweiten Fleck: In Vintage Story versucht es dort jeder Baum mit 0,003 mal dem Walddichte-Wert, und je Chunk-Säule stehen etwa 70 Bäume mal Dichte zum
    /// Quadrat. Hier ist das je Säule zusammengerechnet.
    /// </summary>
    public double TreeChance(double forest, double fertility)
    {
        double floor = forest * forest * 4 * (fertility + 0.25);
        return !UnderTrees || floor <= 0.4 || fertility <= 0.25 ? 0 : 70 * forest * forest * 0.003 * floor * Chance * Tries;
    }
}

/// <summary>Gewürfelte Menge oder Weite: gleichmäßig um die Mitte, zur Mitte hin gehäuft oder ab der Mitte aufwärts und nach oben immer seltener.</summary>
public readonly record struct BerryRoll(BerryRoll.Shape Kind, double Mid, double Span)
{
    public enum Shape : byte { Even, Bell, Rare }

    public double At(double a, double b, double c) => Kind switch
    {
        Shape.Bell => Mid + ((a + b + c) / 3 - 0.5) * 2 * Span,
        Shape.Rare => Mid + a * b * Span,
        _ => Mid + (a - 0.5) * 2 * Span,
    };
}

/// <summary>Eine Beerenart: Namen, Wuchs, Ertrag und wo sie wächst. Farben und Blätter stehen beim Zeichnen (<see cref="BerryTiles"/>).</summary>
public sealed record BerryKind(string Key, string Name, string Bush, string Cutting, BushSize Size, double Yield, BerryPatch Wild)
{
    /// <summary>Stelle in <see cref="BerryBushes.Kinds"/>, daraus werden alle Nummern gerechnet.</summary>
    public int Index { get; internal set; }

    /// <summary>Sättigung roh und je Portion in der Mahlzeit, Stunden frisch.</summary>
    public float Satiety { get; init; } = 80;
    public float InMeal { get; init; } = CommonMeal;

    /// <summary>Was fast jede Beere in einer Mahlzeit bringt.</summary>
    public const float CommonMeal = 120;
    public double FreshHours { get; init; } = 48;

    /// <summary>Unter dieser Temperatur geht er in die Winterruhe, über dieser treibt er wieder aus.</summary>
    public double RestBelow { get; init; } = -5;
    public double WakeAbove { get; init; } = 15;

    /// <summary>Zehrt nur halb so viel vom Boden.</summary>
    public bool Frugal { get; init; }

    /// <summary>So viel vom Lauftempo bleibt, wenn man durch ihn hindurchgeht.</summary>
    public double Pace { get; init; } = 1;

    /// <summary>Farbe seines Markers auf der Karte (<see cref="MarkRules.Colors"/>): die der reifen Beeren.</summary>
    public string Mark { get; init; } = "Rot";
}

/// <summary>Der Stand eines Strauchs: Stufe, Spielstunden bis zur nächsten, Zustand, Eigenschaften und wie viele Stufen er schon hinter sich hat (Würfelzahl).</summary>
public record struct BushState(BushStage Stage, double Left, BushHealth Health, BushTraits Traits, int Round);

/// <summary>
/// Beerensträucher wie in Vintage Story 1.22 (Zahlen aus den Spieldaten, Ablauf aus dem offenen Quelltext; Herkunft im Bauplan): zehn Arten, die im Jahreslauf blühen,
/// reifen und ruhen. Den Strauch selbst bekommt man nie, vermehrt wird er über Stecklinge. Hier stehen die Arten, ihre Nummern und die Regeln; was davon der Server
/// macht, steht in <c>GameServer.Berries.cs</c>.
/// </summary>
public static class BerryBushes
{
    private static BerryRoll Even(double mid, double span) => new(BerryRoll.Shape.Even, mid, span);
    private static BerryRoll Bell(double mid, double span) => new(BerryRoll.Shape.Bell, mid, span);
    private static BerryRoll Rare(double mid, double span) => new(BerryRoll.Shape.Rare, mid, span);

    /// <summary>Alle Arten. Die Heidelbeere steht vorn, sie ist die alte Beere (<see cref="ItemIds.Berries"/>). Neues nur hinten anfügen.</summary>
    public static readonly BerryKind[] Kinds = Numbered(
        new("blueberry", "Heidelbeeren", "Heidelbeerstrauch", "Heidelbeersteckling", BushSize.Medium, 5.5,
            new(0.1, -2, 18, 0.3, 0.7, 0, 0.5, 0.5, 1, 0.85, Even(5, 12), Bell(0, 15)) { UnderTrees = true }) { Mark = "Blau" },
        new("cranberry", "Moosbeeren", "Moosbeerstrauch", "Moosbeersteckling", BushSize.Low, 5.5,
            new(0.08, -2, 18, 0.45, 1, 0, 1, 0, 0.7, 0.4, Even(5, 12), Bell(0, 15)) { UnderTrees = true }) { Satiety = 60, InMeal = 90, FreshHours = 96 },
        new("strawberry", "Erdbeeren", "Erdbeerpflanze", "Erdbeersteckling", BushSize.Low, 2.75,
            new(0.08, -2, 18, 0.45, 1, 0, 1, 0.6, 1, 0.4, Even(10, 24), Bell(0, 10)) { UnderTrees = true }) { Frugal = true },
        new("cloudberry", "Moltebeeren", "Moltebeerpflanze", "Moltebeersteckling", BushSize.Low, 2.75,
            new(0.02, -20, -3, 0.5, 1, 0, 0.5, 0, 0.7, 0.1, Even(10, 8), Bell(0, 10)) { UnderTrees = true }) { Frugal = true, Mark = "Orange" },
        new("blackberry", "Brombeeren", "Brombeerstrauch", "Brombeersteckling", BushSize.Large, 5.5,
            new(0.08, -2, 23, 0.35, 1, 0, 0.8, 0.5, 1, 0.8, Even(7, 10), Bell(5, 2)) { UnderTrees = true }) { Pace = 0.3, Mark = "Schwarz" },
        // Fruchtbarkeit in den Spieldaten ab 0,6: Wo es so viel regnet, steht bei uns fast immer Wald, sie wüchse nirgends (0,45 vorläufig von Claude)
        new("raspberry", "Himbeeren", "Himbeerstrauch", "Himbeersteckling", BushSize.Medium, 5.5,
            new(0.08, -15, 10, 0.3, 1, 0.45, 1, 0, 0.4, 0.62, Rare(0, 15), Bell(5, 2))) { Pace = 0.6, Mark = "Rosa" },
        new("blackcurrant", "Schwarze Johannisbeeren", "Schwarzer Johannisbeerstrauch", "Schwarzer Johannisbeersteckling", BushSize.Medium, 5.5,
            new(0.12, -2, 23, 0.3, 0.7, 0.25, 0.6, 0, 0.5, 0.62, Rare(2, 4), Bell(0, 5))) { RestBelow = -2, WakeAbove = 12, Mark = "Schwarz" },
        new("redcurrant", "Rote Johannisbeeren", "Roter Johannisbeerstrauch", "Roter Johannisbeersteckling", BushSize.Medium, 5.5,
            new(0.12, -3, 22, 0.3, 0.7, 0.25, 0.6, 0, 0.4, 0.62, Rare(2, 4), Bell(0, 5))) { RestBelow = -2, WakeAbove = 12 },
        new("whitecurrant", "Weiße Johannisbeeren", "Weißer Johannisbeerstrauch", "Weißer Johannisbeersteckling", BushSize.Medium, 5.5,
            new(0.03, 0, 24, 0.3, 0.7, 0.25, 0.6, 0, 0.4, 0.62, Rare(2, 4), Bell(0, 5))) { RestBelow = -2, WakeAbove = 12, Mark = "Weiß" },
        new("beautyberry", "Schönfruchtbeeren", "Schönfruchtstrauch", "Schönfruchtsteckling", BushSize.Large, 5.5,
            new(0.08, 10, 22, 0.45, 1, 0, 1, 0, 0.4, 0.4, Even(5, 12), Bell(0, 15)) { UnderTrees = true }) { Mark = "Violett" });

    private static BerryKind[] Numbered(params BerryKind[] kinds)
    {
        for (int i = 0; i < kinds.Length; i++) kinds[i].Index = i;
        return kinds;
    }

    public static int Count => Kinds.Length;

    // ---------------- Kennungen ----------------

    /// <summary>Blöcke je Art: jung, leer, Winterruhe, Steckling; dann Blüte, reifend und reif, je in vier Zuständen (karg bis üppig), damit man sieht, wie viel er trägt.</summary>
    public const int Forms = 16;
    internal const int Healths = 4;

    /// <summary>Ein Strauch oder ein gesteckter Steckling aus diesem Bereich.</summary>
    public static bool Is(ushort id) => id >= BlockIds.BerryBushFrom && id < BlockIds.BerryBushFrom + Kinds.Length * Forms;

    public static ushort BlockOf(BerryKind kind, BushStage stage, BushHealth health = BushHealth.Healthy) => (ushort)(BlockIds.BerryBushFrom + kind.Index * Forms + stage switch
    {
        BushStage.Young => 0,
        BushStage.Empty => 1,
        BushStage.Dormant => 2,
        BushStage.Cutting => 3,
        _ => 4 + (stage - BushStage.Blossom) * Healths + (int)health,
    });

    /// <summary>Art, Stufe und (bei Blüten und Früchten) Zustand eines Blocks; die Art ist null, wenn es kein Beerenstrauch ist.</summary>
    public static (BerryKind? Kind, BushStage Stage, BushHealth Health) Read(ushort id)
    {
        if (!Is(id)) return default;
        int at = id - BlockIds.BerryBushFrom, form = at % Forms;
        return (Kinds[at / Forms], form switch
        {
            0 => BushStage.Young,
            1 => BushStage.Empty,
            2 => BushStage.Dormant,
            3 => BushStage.Cutting,
            _ => (BushStage)((int)BushStage.Blossom + (form - 4) / Healths),
        }, form < 4 ? BushHealth.Healthy : (BushHealth)((form - 4) % Healths));
    }

    public static BerryKind? KindOf(ushort id) => Read(id).Kind;
    public static BushStage StageOf(ushort id) => Read(id).Stage;

    /// <summary>Strauch mit reifen Beeren, auch einer der alten.</summary>
    public static bool IsRipe(ushort id) => id == BlockIds.BerryBushRipe || Is(id) && Read(id).Stage == BushStage.Ripe;

    /// <summary>Irgendein Beerenstrauch, auch die beiden alten Blöcke, die nicht mehr neu wachsen.</summary>
    public static bool IsAny(ushort id) => Is(id) || id is BlockIds.BerryBush or BlockIds.BerryBushRipe;

    /// <summary>Kann in diesem Boden ein Strauch oder Steckling wurzeln? Alles, worin auch sonst etwas wächst.</summary>
    public static bool Roots(ushort ground) => Soil.CanPlant(ground);

    /// <summary>So viel vom Lauftempo bleibt an dieser Stelle: Brombeeren und Himbeeren halten einen fest.</summary>
    public static double PaceAt(IBlockAccess world, Vec3d feet)
    {
        ushort id = world.GetBlock((int)System.Math.Floor(feet.X), (int)System.Math.Floor(feet.Y + 0.01), (int)System.Math.Floor(feet.Z));
        return Is(id) && Read(id) is { Kind: { } kind, Stage: not BushStage.Cutting } ? kind.Pace : 1;
    }

    // ---------------- Jahreslauf ----------------

    /// <summary>Unter und über diesen Temperaturen steht das Wachstum still.</summary>
    public const double GrowFrom = 4, GrowTo = 30;

    /// <summary>Darunter und darüber verliert der Strauch Blüten und Früchte.</summary>
    public const double LoseBelow = -3, LoseAbove = 38;

    /// <summary>Dauer einer Stufe in Monaten, Mitte und halbe Streuung.</summary>
    public static (double Mid, double Span) Months(BushStage stage) => stage switch
    {
        BushStage.Young or BushStage.Cutting => (3, 1),
        BushStage.Blossom => (0.5, 0.1),
        _ => (1, 0.1),
    };

    /// <summary>Spielstunden, die diese Stufe dauert; <paramref name="roll"/> von 0 bis 1.</summary>
    public static double Hours(BushStage stage, BushTraits traits, double roll, double monthHours)
    {
        var (mid, span) = Months(stage);
        return (mid + (roll * 2 - 1) * span) * monthHours * (stage == BushStage.Ripe ? HoldFactor(traits) : 1);
    }

    /// <summary>Der nächste Wurf dieses Strauchs, immer derselbe für dieselbe Stelle.</summary>
    private static double Roll(long seed, BlockPos pos, int round) => Hashing.Unit(seed + 7300 + round, pos.X, pos.Y, pos.Z);

    /// <summary>Neue Stufe mit frisch gewürfelter Dauer.</summary>
    public static void Enter(ref BushState s, BushStage stage, long seed, BlockPos pos, double monthHours)
    {
        s.Round++;
        s.Stage = stage;
        s.Left = Hours(stage, s.Traits, Roll(seed, pos, s.Round), monthHours);
    }

    /// <summary>
    /// Ein Schritt von <paramref name="hours"/> Spielstunden bei der Temperatur <paramref name="temp"/>. Kälte und Hitze halten ihn an, Frost nimmt Blüten und Früchte,
    /// strenge Kälte schickt ihn in die Winterruhe. Reife Früchte fallen nach ihrer Zeit, auch bei Kälte. Der Steckling richtet sich nur nach dem Kalender.
    /// Wahr, wenn er gerade reif geworden ist (dann zehrt er vom Boden).
    /// </summary>
    public static bool Step(BerryKind kind, ref BushState s, double temp, double hours, double monthHours, long seed, BlockPos pos)
    {
        s.Left -= hours;
        if (s.Stage == BushStage.Cutting)
        {
            if (s.Left <= 0) Enter(ref s, BushStage.Young, seed, pos, monthHours);
            return false;
        }
        if (s.Stage == BushStage.Dormant)
        {
            if (temp > kind.WakeAbove) Enter(ref s, BushStage.Empty, seed, pos, monthHours);
            return false;
        }
        if (temp < kind.RestBelow && s.Stage != BushStage.Young) { s.Stage = BushStage.Dormant; return false; }
        if (temp is < LoseBelow or > LoseAbove && s.Stage is BushStage.Blossom or BushStage.Ripening or BushStage.Ripe) s.Stage = BushStage.Empty;
        if (temp is < GrowFrom or > GrowTo && s.Stage != BushStage.Ripe) s.Left += hours;
        if (s.Left > 0) return false;
        var next = s.Stage switch
        {
            BushStage.Empty => BushStage.Blossom,
            BushStage.Blossom => BushStage.Ripening,
            BushStage.Ripening => BushStage.Ripe,
            _ => BushStage.Empty, // reif gefallen oder groß geworden
        };
        Enter(ref s, next, seed, pos, monthHours);
        return next == BushStage.Ripe;
    }

    /// <summary>
    /// Ein wilder Strauch, wie er am Anfang der Welt dasteht: in einer der vier Stufen des Jahres, gesund oder kümmerlich, manche mit einer Eigenschaft. Nur
    /// aus Startzahl und Stelle. <paramref name="epoch"/> zählt die Neuanfänge der Rechnung (<see cref="BushClock"/>).
    /// </summary>
    public static BushState WildStart(long seed, BlockPos pos, int epoch, double monthHours)
    {
        double U(int salt) => Hashing.Unit(seed + 7200 + salt, pos.X, pos.Y, pos.Z);
        var stage = (int)(Hashing.Unit(seed + 7250, pos.X, pos.Y + epoch * 512, pos.Z) * 4) switch { 0 => BushStage.Empty, 1 => BushStage.Blossom, 2 => BushStage.Ripening, _ => BushStage.Ripe };
        var traits = RollTraits(U);
        var s = new BushState(stage, 0, U(20) < 0.5 ? BushHealth.Healthy : BushHealth.Poor, traits, epoch * 97);
        s.Left = Hours(stage, traits, Roll(seed, pos, s.Round), monthHours);
        return s;
    }

    // ---------------- Eigenschaften ----------------

    /// <summary>So viele wilde Sträucher haben von einem Paar eine Eigenschaft, und so oft ist es die schlechtere.</summary>
    public const double TraitChance = 0.15, TraitWorse = 0.6;

    private static BushTraits RollTraits(Func<int, double> roll)
    {
        int bits = 0;
        for (int pair = 0; pair < 4; pair++)
            if (roll(pair * 2) < TraitChance) bits |= (roll(pair * 2 + 1) < TraitWorse ? 1 : 2) << pair * 2;
        return (BushTraits)bits;
    }

    private static double Pick(BushTraits have, BushTraits worse, BushTraits better, double low, double high) => (have & worse) != 0 ? low : (have & better) != 0 ? high : 1;

    public static double YieldFactor(BushTraits t) => Pick(t, BushTraits.PoorYield, BushTraits.RichYield, 0.85, 1.15);
    public static double HoldFactor(BushTraits t) => Pick(t, BushTraits.ShortHold, BushTraits.LongHold, 0.65, 1.35);
    public static double DrainFactor(BushTraits t) => Pick(t, BushTraits.WeakRoots, BushTraits.StrongRoots, 1.3, 0.7);
    public static double PickFactor(BushTraits t) => Pick(t, BushTraits.SingleBerries, BushTraits.Clusters, 1.35, 0.65);

    public static readonly (BushTraits Trait, string Name, string Effect)[] TraitNames =
    [
        (BushTraits.PoorYield, "trägt schwach", "15 % weniger Beeren"), (BushTraits.RichYield, "trägt reich", "15 % mehr Beeren"),
        (BushTraits.ShortHold, "Früchte halten kurz", "reife Beeren fallen um 35 % früher"), (BushTraits.LongHold, "Früchte halten lange", "reife Beeren hängen 35 % länger"),
        (BushTraits.WeakRoots, "schwache Wurzeln", "zehrt 30 % mehr vom Boden"), (BushTraits.StrongRoots, "starke Wurzeln", "zehrt 30 % weniger vom Boden"),
        (BushTraits.SingleBerries, "Beeren einzeln", "Pflücken dauert 35 % länger"), (BushTraits.Clusters, "Beeren in Trauben", "Pflücken geht 35 % schneller"),
    ];

    /// <summary>Die Eigenschaften in Worten, etwa „trägt reich, starke Wurzeln“; leer ohne.</summary>
    public static string TraitText(BushTraits t) => string.Join(", ", TraitNames.Where(n => (t & n.Trait) != 0).Select(n => n.Name));

    // ---------------- Ernte und Boden ----------------

    /// <summary>So lange hält man die Maustaste zum Pflücken und zum Schneiden eines Stecklings (Sekunden).</summary>
    public const double PickSeconds = 0.5, CutSeconds = 2;

    /// <summary>So viele Jahre muss der nächste Steckling warten.</summary>
    public const double CuttingYears = 1;

    /// <summary>Schneidet dieses Werkzeug einen Steckling?</summary>
    public static bool Cuts(ushort held) => ItemRegistry.Tool(held)?.Kind == ToolKind.Knife;

    public static double HealthFactor(BushHealth h) => (int)h * 0.5;

    /// <summary>Beeren einer Ernte im Mittel.</summary>
    public static double Harvest(BerryKind kind, BushHealth health, BushTraits traits) => kind.Yield * HealthFactor(health) * YieldFactor(traits);

    /// <summary>Was ein abgeschlagener Strauch hergibt: reif seine Beeren, der Steckling sich selbst, sonst nichts. <paramref name="more"/>: so viel mehr durch Bienen.</summary>
    public static List<ItemStack> Drops(ushort id, BushTraits traits, double more, Random rng)
    {
        var (kind, stage, health) = Read(id);
        if (kind is null) return [];
        if (stage == BushStage.Cutting) return [BerryItems.CuttingOf(kind, traits)];
        int count = stage == BushStage.Ripe ? BlockDrops.Amount(rng, Harvest(kind, health, traits) * more) : 0;
        return count > 0 ? [new ItemStack(BerryItems.BerryOf(kind), count)] : [];
    }

    /// <summary>Zustand eines gepflanzten Strauchs nach dem Mittel aus Stickstoff, Phosphor und Kalium unter ihm.</summary>
    public static BushHealth HealthOn(SoilNutrients s) => ((s.N + s.P + s.K) / 3) switch { < 10 => BushHealth.Barren, < 30 => BushHealth.Poor, < 80 => BushHealth.Healthy, _ => BushHealth.Lush };

    /// <summary>So viel zehrt eine Reife von jedem der drei Nährstoffe; alte Sträucher brauchen jedes Jahr 15 % weniger.</summary>
    public static double Drain(BerryKind kind, BushHealth health, BushTraits traits, double years) =>
        (1 + 3 * (int)health) * (kind.Frugal ? 0.5 : 1) * DrainFactor(traits) * System.Math.Pow(0.85, System.Math.Max(0, System.Math.Floor(years)));

    // ---------------- Texte ----------------

    public static string StageName(BushStage stage) => stage switch
    {
        BushStage.Young => "jung",
        BushStage.Empty => "ohne Früchte",
        BushStage.Dormant => "Winterruhe",
        BushStage.Blossom => "blüht",
        BushStage.Ripening => "Früchte reifen",
        BushStage.Ripe => "reif",
        _ => "Steckling",
    };

    public static string HealthName(BushHealth health) => health switch { BushHealth.Barren => "karg", BushHealth.Poor => "kümmerlich", BushHealth.Healthy => "gesund", _ => "üppig" };

    /// <summary>Etwa „3 Monaten“ (nach „in“).</summary>
    public static string MonthsText(double months) => months < 1 ? "weniger als einem Monat" : System.Math.Round(months) is 1 ? "etwa einem Monat" : $"etwa {months:0} Monaten";

    /// <summary>„3 Tagen“, „einem Tag“ (nach „in“), angefangene zählen ganz.</summary>
    public static string DaysText(double days) => System.Math.Ceiling(days) is <= 1 ? "einem Tag" : $"{System.Math.Ceiling(days):0} Tagen";

    /// <summary>
    /// Was das Infofeld über einen Strauch sagt, Zeile für Zeile: Stufe mit den Tagen bis zur nächsten, Zustand, Eigenschaften und wann der nächste Steckling geht.
    /// </summary>
    public static string InfoText(ushort id, Net.BushInfoMsg? info)
    {
        var (kind, stage, _) = Read(id);
        if (kind is null) return "";
        if (info is null) return StageName(stage);
        string days = DaysText(info.Days);
        var lines = new List<string>
        {
            stage switch
            {
                BushStage.Cutting => $"Steckling, treibt in etwa {days} aus",
                BushStage.Young => $"jung, trägt frühestens in etwa {days}",
                BushStage.Empty => $"ohne Früchte, blüht in etwa {days}, wenn das Wetter mitspielt",
                BushStage.Blossom => $"blüht noch etwa {days.Replace("Tagen", "Tage").Replace("einem", "einen")}",
                BushStage.Ripening => $"Früchte reifen, reif in etwa {days}, wenn das Wetter mitspielt",
                BushStage.Ripe => $"reif, noch etwa {days.Replace("Tagen", "Tage").Replace("einem", "einen")}",
                _ => $"Winterruhe, treibt ab {kind.WakeAbove:0} °C aus",
            },
        };
        if (stage != BushStage.Cutting) lines.Add((info.Planted ? "gepflanzt, " : "wild, ") + HealthName(info.Health));
        if (info.Traits != BushTraits.None) lines.Add(TraitText(info.Traits));
        if (stage is not (BushStage.Cutting or BushStage.Young))
            lines.Add(info.CuttingMonths > 0 ? $"nächster Steckling in {MonthsText(info.CuttingMonths)}" : "Steckling: mit dem Messer schneiden");
        if (info.Warmer >= 0.5) lines.Add($"hier {info.Warmer:0} °C wärmer als draußen");
        return string.Join("\n", lines);
    }

    // ---------------- Blöcke ----------------

    /// <summary>Rahmen um den Strauch, den man ansieht (Blöcke): von der Mitte bis zur Seite und vom Boden bis oben.</summary>
    public static (float Half, float High) Frame(ushort id) => Read(id) switch
    {
        (null, _, _) => (0.5f, 1),
        (_, BushStage.Cutting, _) => (0.25f, 0.5f),
        ({ Size: BushSize.Low }, BushStage.Young, _) => (0.4f, 0.4f),
        (_, BushStage.Young, _) => (0.45f, 0.6f),
        ({ Key: "strawberry" }, _, _) => (0.5f, 0.375f),
        ({ Size: BushSize.Low }, _, _) => (0.5f, 0.5f),
        ({ Size: BushSize.Medium }, _, _) => (0.6f, 1.1f),
        _ => (0.8f, 1.4f),
    };
}

/// <summary>
/// Zeit der wilden Sträucher. Solange niemand sie anfasst, hängt ihr Stand nur von Stelle und Zeit ab und braucht keinen Speicher: Gerechnet wird ab dem Anfang der
/// Welt in Schritten von <see cref="Farming.StepHours"/> Stunden, die Rechnung beginnt alle <see cref="EpochYears"/> Jahre von vorn (sonst dauerte sie mit jedem Jahr
/// länger). Die Temperaturen aller Schritte liegen als Jahres- und Tageswelle bereit.
/// </summary>
public sealed class BushClock
{
    public const int EpochYears = 4;

    private readonly Time.GameCalendar _calendar;
    private readonly bool _seasons, _harsh, _held;
    private readonly long _seed;
    private readonly object _gate = new();
    private readonly Climate _climate; // für die Wetterwellen: Hitzewellen und Kälteeinbrüche treffen auch die Sträucher
    private (int Epoch, float[] Wave, float[] Day, float[] Spell)? _table;

    public BushClock(Time.GameCalendar calendar, Server.WorldSettings settings, long seed)
    {
        _calendar = new Time.GameCalendar(calendar.DayLengthMinutes, calendar.DaysPerMonth) { Seasons = calendar.Seasons, HeldMonth = calendar.HeldMonth };
        (_seasons, _harsh, _seed) = (settings.Seasons, settings.HarshWinters, seed);
        _climate = new Climate(seed, settings, 0);
        _held = settings.HeldMonth != Time.GameCalendar.StartMonth;
        MonthHours = calendar.DaysPerMonth * 24;
        EpochSteps = (int)(EpochYears * calendar.DaysPerYear * 24 / Farming.StepHours);
    }

    public double MonthHours { get; }
    public int EpochSteps { get; }

    /// <summary>Der letzte ganze Schritt bis zu diesem Zeitpunkt (Spieltage).</summary>
    public int StepAt(double totalDays) => (int)System.Math.Floor((totalDays - _calendar.StartTime) * 24 / Farming.StepHours + 1e-6);

    /// <summary>Zeitpunkt eines Schritts in Spieltagen.</summary>
    public double DaysAt(int step) => _calendar.StartTime + step * (Farming.StepHours / 24);

    /// <summary>Temperatur bei diesem Schritt im Freien; dieselbe wie <see cref="Climate.Temperature"/>.</summary>
    public double Temperature(double mean, int y, int step)
    {
        int epoch = EpochOf(step), i = step - epoch * EpochSteps;
        var (_, wave, day, spell) = TableOf(epoch);
        return Air(mean, wave[i], day[i], spell[i], Climate.HeightCooling(y));
    }

    private double Air(double mean, double wave, double day, double spell, double cooling)
    {
        double season = _seasons || _held ? SeasonFrost.Offset(mean, wave, _harsh) : 0;
        return mean + season + day - cooling + (spell != 0 ? Climate.SpellShift(mean + season, spell) : 0);
    }

    private int EpochOf(int step) => step >= 0 ? step / EpochSteps : -((-step - 1) / EpochSteps) - 1;

    private (int Epoch, float[] Wave, float[] Day, float[] Spell) TableOf(int epoch)
    {
        lock (_gate)
        {
            if (_table is { } have && have.Epoch == epoch) return have;
            var (wave, day, spell) = (new float[EpochSteps], new float[EpochSteps], new float[EpochSteps]);
            for (int i = 0; i < EpochSteps; i++)
            {
                _calendar.TotalDays = DaysAt(epoch * EpochSteps + i);
                wave[i] = (float)SeasonFrost.WaveAt(_seasons ? _calendar.YearFraction : (_calendar.HeldMonth + 0.5) / Time.GameCalendar.MonthsPerYear);
                day[i] = (float)Climate.DayWave(_calendar.HourOfDay);
                spell[i] = _seasons ? (float)_climate.SpellStrength(_calendar) : 0;
            }
            _calendar.TotalDays = 0;
            _table = (epoch, wave, day, spell);
            return (epoch, wave, day, spell);
        }
    }

    /// <summary>Ein unberührter wilder Strauch nach diesem Schritt.</summary>
    public BushState WildAt(BerryKind kind, BlockPos pos, double mean, int step)
    {
        int epoch = EpochOf(step), first = epoch * EpochSteps;
        var s = BerryBushes.WildStart(_seed, pos, epoch, MonthHours);
        var (_, wave, day, spell) = TableOf(epoch);
        double cooling = Climate.HeightCooling(pos.Y);
        for (int i = 1; i <= step - first; i++)
            BerryBushes.Step(kind, ref s, Air(mean, wave[i], day[i], spell[i], cooling), Farming.StepHours, MonthHours, _seed, pos);
        return s;
    }
}

public static partial class BlockRegistry
{
    private static IEnumerable<BlockDef> BerryBushBlocks()
    {
        foreach (var kind in BerryBushes.Kinds)
            for (int form = 0; form < BerryBushes.Forms; form++)
            {
                ushort id = (ushort)(BlockIds.BerryBushFrom + kind.Index * BerryBushes.Forms + form);
                var (stage, health) = form switch
                {
                    0 => (BushStage.Young, BushHealth.Healthy),
                    1 => (BushStage.Empty, BushHealth.Healthy),
                    2 => (BushStage.Dormant, BushHealth.Healthy),
                    3 => (BushStage.Cutting, BushHealth.Healthy),
                    _ => ((BushStage)((int)BushStage.Blossom + (form - 4) / BerryBushes.Healths), (BushHealth)((form - 4) % BerryBushes.Healths)),
                };
                bool cutting = stage == BushStage.Cutting;
                int leaf = BerryTiles.Leaf(kind);
                yield return new(id, $"bush_{kind.Key}_{stage.ToString().ToLowerInvariant()}" + (form < 4 ? "" : "_" + health.ToString().ToLowerInvariant()), cutting ? kind.Cutting : kind.Bush,
                    RenderKind.Plant, false, 0.5f, BlockIds.Air, leaf, leaf, leaf) { NeedsSupport = true, SeasonTinted = true, Material = BlockMaterial.Plant };
            }
    }
}
