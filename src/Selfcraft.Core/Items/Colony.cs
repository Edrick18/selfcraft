using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Ein Volk in Klotzbeute oder Magazinbeute (<see cref="Hives"/>): Es hat eine Stärke in Bienen, wächst bei Blumen und Wärme, ruht bei Kälte und schrumpft
/// bei strengem Frost und wo es zu wenig findet. Je stärker, desto schneller füllt es Waben. Korb und wilder Stock behalten ihre eigenen Regeln
/// (<see cref="Bees"/>). Alles hier sind reine Regeln in kleinen Zeitschritten; der Server holt damit auch lange Abwesenheit nach. Zahlen vorläufig (Claude).
/// </summary>
public static class Colony
{
    /// <summary>So viele Bienen fasst eine Klotzbeute, und eine Magazinbeute mit ein, zwei und drei Magazinen.</summary>
    public const int LogCap = 15_000;
    private static readonly int[] MagazineCaps = [20_000, 35_000, 50_000];

    public static int MagazineCap(int magazines) => MagazineCaps[System.Math.Clamp(magazines, 1, MagazineCaps.Length) - 1];

    /// <summary>So viele Bienen kommen mit einem bewohnten Korb und so viele, wenn ein Volk von selbst einzieht; weniger als <see cref="Least"/> werden es nie.</summary>
    public const int SkepBrings = 9_000, MovedIn = 5_000, Least = 2_000;

    /// <summary>So viele Bienen ernährt eine Blume in Reichweite.</summary>
    public const int BeesPerFlower = 1_500;

    /// <summary>Wachstum je Tag, solange viel Platz ist; Schwund je Tag, wenn die Blumen nicht reichen, und bei strengem Frost (<see cref="Bees.ResetTemperature"/>).</summary>
    public const double GrowthPerDay = 0.4, HungerPerDay = 0.15, FrostPerDay = 0.03;

    /// <summary>Ab dieser Temperatur fliegen die Bienen, so viel sie können; darunter weniger, bei <see cref="Bees.SleepTemperature"/> gar nicht.</summary>
    public const double WarmTemperature = 10;

    /// <summary>Arbeit: so viele Hundertstel eines Rähmchens füllen tausend Bienen je Stunde.</summary>
    public const double PointsPerThousand = 0.13;

    /// <summary>So viel Arbeit wie ein Rähmchen Honig kostet es, erst die Wabe zu bauen, ohne und mit Wachsplatte. Eine Wabe der Klotzbeute ist halb so groß.</summary>
    public const double CombWork = 0.6, FoundedWork = 0.3, LogCombSize = 0.5;

    /// <summary>In so langen Schritten (Spielstunden) wird gerechnet.</summary>
    public const double StepHours = 2;

    // ---------------- Umgebung ----------------

    public static int CapOf(ushort hive) => AutoHives.Is(hive) ? AutoHives.Cap : Hives.IsLog(hive) ? LogCap : MagazineCap(Hives.Magazines(hive));

    /// <summary>
    /// Was rings um <paramref name="at"/> steht (Reichweite wie beim Korb): Blumen, Körbe und wilde Stöcke mit Volk, und wie viele Bienen die anderen
    /// bewohnten Beuten zusammen fassen.
    /// </summary>
    public static (int Flowers, int Skeps, int Capacity, int Hives) Around(Func<int, int, int, ushort> block, BlockPos at)
    {
        int flowers = 0, skeps = 0, capacity = 0, hives = 0;
        for (int dy = -Bees.RangeV; dy <= Bees.RangeV; dy++)
        for (int dz = -Bees.RangeH; dz <= Bees.RangeH; dz++)
        for (int dx = -Bees.RangeH; dx <= Bees.RangeH; dx++)
        {
            if (dx == 0 && dy == 0 && dz == 0) continue;
            ushort id = block(at.X + dx, at.Y + dy, at.Z + dz);
            if (Bees.IsFlower(id)) flowers++;
            else if (Hives.IsInhabited(id)) (capacity, hives) = (capacity + CapOf(id), hives + 1);
            else if (Bees.IsColony(id)) skeps++;
        }
        return (flowers, skeps, capacity, hives);
    }

    /// <summary>
    /// So viele Blumen bleiben diesem Volk: Körbe und wilde Stöcke nehmen je <see cref="Bees.FlowersPerColony"/>, den Rest teilen sich die Beuten danach, wie
    /// viele Bienen sie fassen.
    /// </summary>
    public static double ShareOf(int flowers, int skeps, int cap, int othersCapacity) =>
        System.Math.Max(0, flowers - Bees.FlowersPerColony * skeps) * (double)cap / System.Math.Max(1, cap + othersCapacity);

    /// <summary>So viele Bienen können hier auf Dauer leben: so viele, wie hineinpassen und die Blumen ernähren; 0, wenn es zu wenige Blumen sind.</summary>
    public static double RoomFor(int cap, double flowers) => flowers < Bees.MinFlowers ? 0 : System.Math.Min(cap, flowers * BeesPerFlower);

    /// <summary>So viele Blumen braucht ein Volk, damit der Stock ganz voll wird.</summary>
    public static int FlowersFor(int cap) => (cap + BeesPerFlower - 1) / BeesPerFlower;

    // ---------------- Wachsen und Schrumpfen ----------------

    /// <summary>Wie eifrig sie bei dieser Temperatur sind: 0 bei Kälte, 1 ab <see cref="WarmTemperature"/>.</summary>
    public static double Warmth(double temperature) =>
        temperature <= Bees.SleepTemperature ? 0 : System.Math.Min(1, (temperature - Bees.SleepTemperature) / (WarmTemperature - Bees.SleepTemperature));

    /// <summary>Wie viele Bienen es nach <paramref name="hours"/> Spielstunden sind; <paramref name="room"/> aus <see cref="RoomFor"/>.</summary>
    public static double After(double bees, double room, double temperature, double hours)
    {
        double days = hours / 24;
        if (temperature <= Bees.ResetTemperature) return Shrink(bees, 0, FrostPerDay * days);
        if (temperature <= Bees.SleepTemperature) return bees;
        if (bees > room) return Shrink(bees, room, HungerPerDay * days);
        return System.Math.Min(room, bees + GrowthPerDay * bees * (1 - bees / room) * Warmth(temperature) * days);

        static double Shrink(double bees, double to, double by) => System.Math.Max(System.Math.Min(bees, Least), to + (bees - to) * System.Math.Exp(-by));
    }

    /// <summary>Stufe des Volks: 0 keins, 1 schwach, 2 mittel, 3 stark, 4 sehr stark.</summary>
    public static int StrengthOf(double bees) => bees <= 0 ? 0 : bees < 5_000 ? 1 : bees < 12_000 ? 2 : bees < 30_000 ? 3 : 4;

    public static string StrengthName(int strength) => strength switch { 1 => "schwach", 2 => "mittel", 3 => "stark", >= 4 => "sehr stark", _ => "keins" };

    // ---------------- Bauen und Sammeln ----------------

    /// <summary>So viel Arbeit schafft das Volk in dieser Zeit (1 = ein Hundertstel eines Rähmchens Honig).</summary>
    public static double Work(double bees, double temperature, double hours) => bees / 1000 * PointsPerThousand * Warmth(temperature) * hours;

    /// <summary>An so vielen Rähmchen arbeiten sie zugleich; jedes weitere ist um so viele Hundertstel zurück.</summary>
    private const int AtOnce = 4, Behind = 25;

    /// <summary>
    /// Verteilt die Arbeit in <paramref name="bank"/> auf die Rähmchen: oben zuerst, von der Mitte nach außen, ausgebaute vor leeren. Was für ein ganzes
    /// Hundertstel nicht reicht, bleibt für das nächste Mal. Gibt zurück, ob noch Platz ist. <paramref name="sort"/>: welchen Honig sie gerade eintragen
    /// (<see cref="Honey"/>); kommt er zu anderem in dieselbe Wabe, wird es Wiesenhonig.
    /// </summary>
    public static bool Store(ItemStack[] slots, int magazines, bool log, ref double bank, int sort = Honey.Meadow)
    {
        double size = log ? LogCombSize : 1;
        Span<int> order = stackalloc int[Hives.MagazineSlots];
        while (true)
        {
            int n = Order(slots, magazines, log, order);
            if (n == 0) { bank = 0; return false; }
            int next = order[0], least = int.MaxValue;
            for (int i = 0; i < System.Math.Min(n, AtOnce); i++)
            {
                var f = Frames.Of(slots[order[i]]);
                int done = f.Comb < 100 ? f.Comb : f.Honey;
                if (done + i * Behind < least) (next, least) = (order[i], done + i * Behind);
            }
            var frame = Frames.Of(slots[next]);
            double cost = (frame.Comb < 100 ? frame.Foundation ? FoundedWork : CombWork : 1) * size;
            if (bank < cost) return true;
            bank -= cost;
            frame = frame.Comb < 100 ? frame with { Comb = frame.Comb + 1 }
                : frame with { Honey = frame.Honey + 1, Sort = frame.Honey == 0 ? sort : Honey.Mixed(frame.Sort, sort) };
            slots[next] = Frames.Settled(Frames.Make(frame));
        }
    }

    /// <summary>Gibt es im Stock noch etwas zu bauen oder zu füllen?</summary>
    public static bool HasRoom(ItemStack[] slots, int magazines, bool log)
    {
        Span<int> order = stackalloc int[Hives.MagazineSlots];
        return Order(slots, magazines, log, order) > 0;
    }

    /// <summary>
    /// Die Rähmchen, an denen sie gerade arbeiten, in der Reihenfolge, in der sie sie nehmen: Solange ausgebaute Waben Platz haben, füllen sie die, erst dann
    /// bauen sie neue. 0: Es gibt nichts zu tun.
    /// </summary>
    private static int Order(ItemStack[] slots, int magazines, bool log, Span<int> order)
    {
        int n = 0;
        foreach (bool drawn in (ReadOnlySpan<bool>)[true, false])
        {
            if (n > 0) break;
            for (int m = magazines - 1; m >= 0; m--)
                for (int k = 0; k < (log ? Hives.LogCombs : Hives.FramesPerMagazine); k++)
                {
                    int middle = (log ? Hives.LogCombs : Hives.FramesPerMagazine) / 2, i = m * Hives.FramesPerMagazine + middle + ((k & 1) == 0 ? -1 - k / 2 : k / 2);
                    if (slots[i].IsEmpty && !log) continue; // in der Klotzbeute bauen sie frei von der Decke
                    var f = Frames.Of(slots[i]);
                    if (f.Honey < 100 && f.Comb >= 100 == drawn) order[n++] = i;
                }
        }
        return n;
    }

    /// <summary>
    /// Ein Schritt im Leben des Volks: wachsen oder schrumpfen, bauen und sammeln, bei Kälte vom Vorrat zehren (<see cref="Wintering"/>).
    /// <see cref="BlockContainer.Progress"/> sind die Bienen, <see cref="BlockContainer.MeltProgress"/> die angefangene Arbeit. Bei offenem Stock
    /// (<paramref name="open"/>) sammeln sie nicht.
    /// </summary>
    public static void Live(BlockContainer c, int magazines, bool log, bool open, double room, double temperature, double hours, int sort = Honey.Meadow)
    {
        c.Progress = After(c.Progress, room, temperature, hours); // auch in der Kälte: strenger Frost kostet Bienen, selbst wenn der Honig reicht
        if (Wintering.IsCold(temperature)) { Wintering.Eat(c, log, hours); return; }
        if (open || room <= 0) return;
        double bank = c.MeltProgress + Work(c.Progress, temperature, hours);
        Store(c.Slots, magazines, log, ref bank, sort);
        c.MeltProgress = bank;
    }

    // ---------------- Ertrag ----------------

    /// <summary>Ein Monat hat in der Grundeinstellung so viele Tage.</summary>
    private const int MonthDays = 9;

    /// <summary>
    /// Was ein volles Volk bei Wärme in einem Monat gibt, wenn man jeden Tag nimmt, was voll ist: Liter Honig und Stück Wachs. Mit dem Messer kommen leere
    /// Rähmchen zurück in den Stock, aus der Schleuder ausgebaute. Für Lexikon, Bauplan und Tests.
    /// </summary>
    public static (double Honey, double Wax) MonthlyYield(bool log, int magazines, bool extractor)
    {
        const int before = 2, months = 10, days = MonthDays;
        var c = new BlockContainer(default, log ? ContainerKind.LogHive : ContainerKind.MagazineHive);
        double cap = log ? LogCap : MagazineCap(magazines);
        c.Progress = cap;
        for (int i = 0; !log && i < magazines * Hives.FramesPerMagazine; i++) c.Slots[i] = Frames.Empty;
        int full = 0;
        for (int day = 0; day < (before + months) * days; day++)
        {
            for (double h = 0; h < 24; h += StepHours) Live(c, magazines, log, false, cap, WarmTemperature, StepHours);
            for (int i = 0; i < c.Slots.Length; i++)
            {
                if (!Frames.IsFull(c.Slots[i])) continue;
                c.Slots[i] = log ? ItemStack.Empty : extractor ? Frames.Drawn : Frames.Empty;
                if (day >= before * days) full++;
            }
        }
        double each = (double)full / months, combs = each * (log ? Frames.CombsPerLogComb : Frames.CombsPerFrame);
        return extractor ? (each * Extracting.LitersPerFrame, 0) : (combs / Drinks.CombsPerLiter, combs);
    }

    /// <summary>Dasselbe für einen Bienenkorb, den man jedes Mal neu flicht und bei so vielen Blumen wieder hinstellt.</summary>
    public static (double Honey, double Wax) SkepYield(int flowers)
    {
        double combs = Bees.CombsPerSkep * MonthDays / (Bees.SwarmDays(flowers, 0) + Bees.FillHours / 24);
        return (combs / Drinks.CombsPerLiter, combs);
    }
}
