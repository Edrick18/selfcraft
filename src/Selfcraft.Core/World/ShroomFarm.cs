using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Time;

namespace Selfcraft.Core.World;

/// <summary>
/// Was ein Wirt hergibt: gute Tage bis zum ersten Schub, wie viele Schübe (−1 = ohne Ende), wie viele Pilze je Schub, gute Tage Ruhe dazwischen (0 = der Anteil <c>Share</c> von dem,
/// was die Art in der Wildnis ruht) und was am Ende bleibt.
/// </summary>
public readonly record struct HostRhythm(double RunUp, int Flushes, int Least, int Most, double Rest, int Compost, double Share = 1)
{
    /// <summary>Pilze je gutem Tag über das ganze Leben, wenn jeder Schub gleich gepflückt wird und die Art im Schnitt so lange ruht. Danach ist das Gleichgewicht gerechnet.</summary>
    public double PerDay(double wildRest) => Flushes * (Least + Most) / 2.0 / (RunUp + (Flushes - 1) * (Rest > 0 ? Rest : wildRest * Share));
}

/// <summary>Was gerade mit einer angelegten Stelle los ist.</summary>
public enum ShroomStage : byte { None, Spreading, Bearing, Resting }

/// <summary>Warum es nicht weitergeht; bei <see cref="Crowded"/> nimmt der Boden die Brut nicht an.</summary>
[Flags]
public enum ShroomStop : byte { None = 0, Cold = 1, Dry = 2, Bright = 4, Crowded = 8, Hot = 16 }

/// <summary>Eine angelegte Stelle, wie der Server sie dem meldet, der sie ansieht: Art (Block), Stufe, Tage bis zum nächsten Wechsel, was sie aufhält, Schübe, die noch kommen, und stehende Pilze.</summary>
public readonly record struct ShroomInfo(ushort Kind, ShroomStage Stage, float Days, ShroomStop Stops, sbyte Left, byte Fruits);

/// <summary>
/// Pilzzucht: Zahlen und Regeln an einer Stelle. Zeiten, Schübe und Mengen hat der Nutzer bestätigt; was er offengelassen hat, ist als vorläufig (Claude) gekennzeichnet.
/// </summary>
public static class ShroomFarm
{
    // ---------------- Brut im Steintopf ----------------

    /// <summary>Ein Topf braucht so viel Trockengras und Wasser in Litern und gibt so viele Portionen Brut.</summary>
    public const int GrassPerCrock = 8, WaterPerCrock = 1, SpawnPerCrock = 4;

    /// <summary>So viele Tage über <see cref="Mycelium.WarmDay"/> °C braucht die Brut im versiegelten Topf. Kältere Zeit zählt nicht.</summary>
    public const double CrockDays = 9;

    /// <summary>So lange hält Brut, davon die letzten Tage schon am Verderben (die Aufteilung ist vorläufig, Claude).</summary>
    public const double SpawnDays = 36, SpawnFadeDays = 6;

    public const int CrockMinutes = (int)(CrockDays * 24 * 60);

    // ---------------- Böden ----------------

    /// <summary>Trockengras für ein Strohbeet; Kompost und Tiermist für einen Pilzkasten.</summary>
    public const int GrassPerBed = 16, CompostPerBox = 4, ManurePerBox = 4;

    /// <summary>
    /// Die Rhythmen. Schübe und Kompost hat der Nutzer bestätigt, Tage und Mengen sind gegen den Acker gerechnet (vorläufig, Claude): Ein Kasten macht so satt wie ein Acker mit Möhren,
    /// ein Stamm rund ein Drittel davon. Am lebenden Baum und auf der Wiese trägt das Myzel wie ein wildes; die Ruhe hängt dort und auf Stamm und Stroh an der Art
    /// (<see cref="MyceliumLife.Of"/>), auf Stamm und Stroh ist sie halb so lang, im Kasten fest.
    /// </summary>
    public static HostRhythm RhythmOf(MyceliumHost host) => host switch
    {
        MyceliumHost.LaidLog => new(18, 5, 3, 5, 0, 2, 0.5),
        MyceliumHost.StrawBed => new(12, 4, 3, 6, 0, 2, 0.5),
        MyceliumHost.Box => new(6, 3, 6, 8, 4, 4),
        _ => new(108, -1, 0, 0, 0, 0),
    };

    /// <summary>So viele gute Tage ruht ein wildes Myzel, je nach Art (<see cref="MyceliumLife.Of"/>).</summary>
    public const double WildRestLeast = 10, WildRestMost = 20;

    /// <summary>Der Rhythmus einer Art auf diesem Wirt.</summary>
    public static MyceliumLife LifeOf(long seed, Mushroom kind, MyceliumHost host) =>
        MyceliumLife.Of(seed, kind) is var life && RhythmOf(host) is var rhythm ? life with { RestDays = rhythm.Rest > 0 ? rhythm.Rest : life.RestDays * rhythm.Share } : life;

    /// <summary>Unter freiem Himmel ohne Blätterdach trocknet es so viel schneller als ein Acker (<see cref="Farming.DryPerHour"/>).</summary>
    public const double OpenDrying = 2;

    /// <summary>Der Pilzkasten braucht Dunkelheit: kein Himmelslicht und höchstens so viel Kunstlicht (vorläufig, Claude; eine Fackel hat 14 und verliert je Block eins).</summary>
    public const int MostLight = 7;

    /// <summary>
    /// Zählt ein Tag mit dieser Luft? Sonst wie in der Wildnis über <see cref="Mycelium.WarmDay"/>; dem Pilzkasten genügen auch die 5 °C, die ein Keller vom Frühling bis in den Herbst hält
    /// (Zuchtpilze zieht man im Keller). Im Winter ist der Keller so kalt wie draußen, dann ruht er.
    /// </summary>
    public static bool IsWarm(MyceliumHost host, double temperature) => temperature > Mycelium.WarmDay - (host == MyceliumHost.Box ? 0.05 : 0);

    // ---------------- Zuchtsack ----------------

    /// <summary>In einen Zuchtsack kommen so viel Kunstfaser und dazu Feuerholz oder Trockengras (vorläufig, Claude).</summary>
    public const int FiberPerBag = 2, WoodPerBag = 4, GrassPerBag = 8;

    /// <summary>Der Rhythmus im Zuchtsack (vom Nutzer bestätigt). Kompost bleibt wie bei Stamm und Stroh.</summary>
    public static readonly HostRhythm BagRhythm = new(4, 4, 4, 8, 4, 2);

    /// <summary>In dieser Luft wächst der Zuchtsack, sonst steht er still. Das hält das Klimagerät (<see cref="Estate"/>).</summary>
    public const double BagColdest = 15, BagWarmest = 22;

    /// <summary>So viele Tage reicht das Wasser im Zuchtsack. Es ist die Frist, in der ein Beregner auch als gelaufen gilt, wenn niemand in der Nähe war.</summary>
    public const double BagWetDays = Controls.KeptDays;

    /// <summary>Ab dieser Hitze wird er im Dampf keimfrei, und so viele Sekunden dauert einer (vorläufig, Claude).</summary>
    public const double SteamFrom = 100, SteamSeconds = 40;

    /// <summary>So weit weg darf der Stamm des lebenden Baums sein, und in diesem Umkreis lebt im Boden je Art nur eine Stelle.</summary>
    public const int TreeReach = 2, Apart = 7;

    /// <summary>Wovon eine Art leben muss, damit sie auf diesem Wirt gedeiht.</summary>
    public static ShroomDiet DietOf(MyceliumHost host) => host switch
    {
        MyceliumHost.LaidLog or MyceliumHost.Trunk => ShroomDiet.DeadWood,
        MyceliumHost.StrawBed => ShroomDiet.Straw,
        MyceliumHost.Box => ShroomDiet.Compost,
        _ => ShroomDiet.Meadow | ShroomDiet.LivingTree,
    };

    /// <summary>Gedeiht die Art auf diesem Wirt? Beim Stamm zählt dazu das Holz: Manche mögen nur Laub- oder nur Nadelholz.</summary>
    public static bool Fits(Mushroom? kind, MyceliumHost host, TreeKind? wood = null) => kind is not null && (kind.Diet & DietOf(host)) != 0 && (wood is not { } tree || kind.Likes(tree));

    /// <summary>Welcher Wirt dieser Block ist, null: keiner von den angelegten.</summary>
    public static MyceliumHost? HostOf(ushort block) =>
        ShroomLogs.Is(block) ? MyceliumHost.LaidLog : ShroomBeds.IsBed(block) ? MyceliumHost.StrawBed : block == BlockIds.ShroomBox ? MyceliumHost.Box : null;

    /// <summary>Der Behälter eines solchen Wirts: Was darin ist, wächst und verdirbt nicht.</summary>
    public static bool IsHost(ContainerKind kind) => kind is ContainerKind.StrawBed or ContainerKind.ShroomBox or ContainerKind.NotchedLog;

    /// <summary>Steht höchstens <see cref="TreeReach"/> Blöcke neben diesem Boden ein lebender Baum, bei dem die Art wächst? Ein Stumpf zählt nicht.</summary>
    public static bool HasTree(IBlockAccess world, BlockPos ground, Mushroom kind)
    {
        for (int dy = 0; dy <= 2; dy++)
        for (int dz = -TreeReach; dz <= TreeReach; dz++)
        for (int dx = -TreeReach; dx <= TreeReach; dx++)
            if (world.GetBlock(ground.X + dx, ground.Y + dy, ground.Z + dz) is var id && Trees.IsLog(id) && Trees.IsLog(world.GetBlock(ground.X + dx, ground.Y + dy + 1, ground.Z + dz))
                && Trees.DefOf(id) is { } tree && kind.Likes(tree.Kind)) return true;
        return false;
    }

    /// <summary>Grasboden, über dem nur der Himmel ist, auch kein Laub.</summary>
    private static bool IsOpenMeadow(IBlockAccess world, BlockPos ground) =>
        world.GetBlock(ground.X, ground.Y, ground.Z) is var id && !Soil.IsDirt(id) && Weather.UnderSky(world, ground.X, ground.Y, ground.Z);

    /// <summary>
    /// Nimmt dieser Block die Brut einer Art an? <c>null</c>: ja. Sonst steht hier, worauf sie wächst, für das Infofeld; leer, wenn das gar kein Boden für Pilze ist. Ob in der Nähe schon
    /// eine Stelle derselben Art lebt, weiß nur der Server (<see cref="ShroomStop.Crowded"/>).
    /// </summary>
    public static string? WhyNot(IBlockAccess world, BlockPos pos, Mushroom kind)
    {
        ushort id = world.GetBlock(pos.X, pos.Y, pos.Z);
        if (HostOf(id) is { } host)
            return Fits(kind, host, host == MyceliumHost.LaidLog ? Trees.DefOf(id)?.Kind : null) ? null : Where(kind);
        if (Soil.GroundTier(id) < 0) return "";
        if (Mushrooms.Feeds(id) && (kind.Diet.HasFlag(ShroomDiet.Meadow) && IsOpenMeadow(world, pos) || kind.Diet.HasFlag(ShroomDiet.LivingTree) && HasTree(world, pos, kind))) return null;
        return Where(kind);
    }

    /// <summary>Worauf eine Art wächst, in Worten: „wächst nur auf liegenden Stämmen von Laubbäumen und im Strohbeet“.</summary>
    public static string Where(Mushroom kind)
    {
        string trees = kind.Wood switch { ShroomWood.Leaf => "Laubbäumen", ShroomWood.Needle => "Nadelbäumen", ShroomWood.Tropical => "Bäumen der Tropen", _ => "Bäumen" };
        var places = new List<string>();
        if (kind.Diet.HasFlag(ShroomDiet.LivingTree)) places.Add($"in der Erde neben lebenden {trees}");
        if (kind.Diet.HasFlag(ShroomDiet.Meadow)) places.Add("im Grasboden unter freiem Himmel");
        if (kind.Diet.HasFlag(ShroomDiet.DeadWood)) places.Add($"auf liegenden Stämmen von {trees}");
        if (kind.Diet.HasFlag(ShroomDiet.Straw)) places.Add("im Strohbeet");
        if (kind.Diet.HasFlag(ShroomDiet.Compost)) places.Add("im Pilzkasten");
        return "wächst nur " + (places.Count < 2 ? string.Concat(places) : $"{string.Join(", ", places.SkipLast(1))} und {places[^1]}");
    }

    /// <summary>Eine angelegte Stelle in Worten für das Infofeld: Art, Stufe, restliche Tage und warum es stockt.</summary>
    public static string Text(ShroomInfo info)
    {
        if (Mushrooms.Of(info.Kind) is not { } kind || info.Stage == ShroomStage.None) return "";
        int days = System.Math.Max(1, (int)System.Math.Ceiling(info.Days));
        string name = SpawnItems.NameOf(kind), left = days == 1 ? "noch 1 Tag" : $"noch {days} Tage";
        string text = info.Stage switch
        {
            ShroomStage.Bearing => $"{name}: {(info.Fruits == 1 ? "ein Pilz" : $"{info.Fruits} Pilze")}{(info.Days > 0 ? $", {left}" : "")}",
            ShroomStage.Spreading => $"{name} breitet sich aus, {left}",
            _ => $"{name} ruht, {left}",
        };
        if (info.Left > 0) text += info.Left == 1 ? " · noch ein Schub" : $" · noch {info.Left} Schübe";
        string[] stops = [.. new[] { (ShroomStop.Cold, "zu kalt"), (ShroomStop.Hot, "zu warm"), (ShroomStop.Dry, "zu trocken"), (ShroomStop.Bright, "zu hell") }.Where(x => info.Stops.HasFlag(x.Item1)).Select(x => x.Item2)];
        return stops.Length == 0 ? text : $"{text}\nSteht still: {string.Join(", ", stops)}";
    }

    /// <summary>Was an Beet, Kasten oder Stamm noch fehlt, bevor etwas wächst, aus ihrer Anzeige; leer, sobald Brut an ihrem Platz und zugedeckt ist.</summary>
    public static string Filling(ushort block, IReadOnlyList<ItemStack>? shown, byte[]? shape)
    {
        ItemStack At(int slot) => shown is not null && slot < shown.Count ? shown[slot] : default;
        string Kind(ItemStack spawn) => SpawnItems.KindOf(spawn) is { } kind ? SpawnItems.NameOf(kind) : "Pilzbrut";
        switch (HostOf(block))
        {
            case MyceliumHost.StrawBed:
                return ShroomBeds.IsFullBed(block) ? "" : $"{System.Math.Max(At(ShroomBeds.BedStraw).Count, 1)} von {GrassPerBed} Trockengras";
            case MyceliumHost.Box when At(ShroomBeds.BoxSpawn).IsEmpty:
                return $"{At(ShroomBeds.BoxCompost).Count} von {CompostPerBox} Kompost, {At(ShroomBeds.BoxManure).Count} von {ManurePerBox} Tiermist";
            case MyceliumHost.Box:
                return At(ShroomBeds.BoxEarth).IsEmpty ? $"{Kind(At(ShroomBeds.BoxSpawn))}, noch ohne Erde darüber" : "";
            case MyceliumHost.LaidLog when At(ShroomLogs.SpawnSlot).IsEmpty:
                return $"{ShroomLogs.Count(shape)} von {ShroomLogs.Notches.Length} Kerben";
            case MyceliumHost.LaidLog:
                return At(ShroomLogs.SealSlot).IsEmpty ? $"{Kind(At(ShroomLogs.SpawnSlot))}, noch nicht versiegelt" : "";
            default:
                return "";
        }
    }

    /// <summary>
    /// Gilt ein Rechtsklick mit diesem Stück diesem Block, obwohl er sich sonst nicht benutzen lässt? Brut, Siegel und Wasser am gekerbten Stamm, Trockengras und Brut auf Erde
    /// (<paramref name="top"/>: von oben).
    /// </summary>
    public static bool TakesClick(IBlockAccess world, BlockPos pos, ushort held, bool top)
    {
        ushort block = world.GetBlock(pos.X, pos.Y, pos.Z);
        if (ShroomLogs.Is(block)) return held is ItemIds.Spawn or ItemIds.BucketWater || Cooking.IsSealant(held);
        return top && (held == ItemIds.DryGrass && ShroomBeds.CanLay(world, pos) || held == ItemIds.Spawn && Soil.GroundTier(block) >= 0);
    }
}
