using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Wintervorrat (Entscheidung des Nutzers): Bei Kälte zehrt ein Volk in der Beute vom Honig in seinen Waben. Wer ihm zu viel nimmt, hat im Frühling ein
/// schwaches Volk; solange noch Honig da ist, hungert es nicht. Nachgefüttert wird mit Honigwabe oder Honigeimer. Korb und wilder Stock kennen das nicht.
/// Reine Regeln, Zahlen vorläufig (Claude).
/// </summary>
public static class Wintering
{
    /// <summary>So viele Hundertstel eines vollen Rähmchens zehren tausend Bienen an einem kalten Tag; so viel schwindet ein Volk ohne Honig je kaltem Tag.</summary>
    public const double PerThousand = 0.5, StarvePerDay = 0.12;

    /// <summary>Sind es ohne Honig weniger als so viele, ist das Volk am Ende.</summary>
    public const int Dies = 1_000;

    /// <summary>So viele Tage vor dem ersten Frost warnt das Infofeld; so lange muss es am Stück mild bleiben, damit der Winter als vorbei gilt.</summary>
    public const int WarnDays = 9;

    public static bool IsCold(double temperature) => temperature <= Bees.SleepTemperature;

    /// <summary>So viel Honig (Hundertstel eines Rähmchens) braucht ein Volk für so viele kalte Tage.</summary>
    public static double Need(double bees, double coldDays) => bees / 1000 * PerThousand * coldDays;

    /// <summary>So viel Honig hängt im Stock, in Hundertsteln eines Rähmchens.</summary>
    public static double Stores(ItemStack[] slots, bool log)
    {
        int honey = 0;
        foreach (var s in slots) honey += Frames.Of(s).Honey;
        return honey * (log ? Colony.LogCombSize : 1);
    }

    /// <summary>
    /// So viele kalte Tage stehen bis zum Frühling noch bevor (zwei halbe zählen als einer); 0, wenn es in den nächsten <see cref="WarnDays"/> Tagen mild
    /// bleibt. <paramref name="temperature"/>: Luft in so vielen Tagen; weiter als <paramref name="horizon"/> Tage wird nicht geschaut.
    /// </summary>
    public static double ColdAhead(Func<double, double> temperature, int horizon)
    {
        const int perDay = 8;
        int cold = 0, mild = 0;
        for (int i = 0; i < horizon * perDay && mild < WarnDays * perDay; i++)
        {
            if (IsCold(temperature((i + 0.5) / perDay))) (cold, mild) = (cold + 1, 0);
            else mild++;
        }
        return (double)cold / perDay;
    }

    /// <summary>So viele kalte Tage hat ein ganzes Jahr ab jetzt.</summary>
    public static double ColdInYear(Func<double, double> temperature, int daysPerYear)
    {
        const int perDay = 8;
        int cold = 0;
        for (int i = 0; i < daysPerYear * perDay; i++) if (IsCold(temperature((i + 0.5) / perDay))) cold++;
        return (double)cold / perDay;
    }

    /// <summary>
    /// Ein Stück Zeit in der Kälte: Das Volk zehrt, angebrochene Waben zuerst. Ist nichts mehr da, werden es weniger. <see cref="BlockContainer.MeltProgress"/>
    /// geht dabei ins Minus, bis wieder ein Hundertstel gegessen ist.
    /// </summary>
    public static void Eat(BlockContainer c, bool log, double hours)
    {
        double size = log ? Colony.LogCombSize : 1, days = hours / 24, hunger = Need(c.Progress, days), bank = c.MeltProgress - hunger;
        while (bank <= -size && Opened(c.Slots) is >= 0 and var slot)
        {
            var f = Frames.Of(c.Slots[slot]);
            c.Slots[slot] = Frames.Make(f with { Honey = f.Honey - 1 });
            bank += size;
        }
        if (bank < -size && hunger > 0)
        {
            c.Progress *= System.Math.Exp(-StarvePerDay * days * System.Math.Min(1, (-size - bank) / hunger));
            bank = -size;
        }
        c.MeltProgress = bank;
    }

    /// <summary>Die Wabe mit dem wenigsten Honig, −1: keine mehr.</summary>
    private static int Opened(ItemStack[] slots)
    {
        int best = -1, least = int.MaxValue;
        for (int i = 0; i < slots.Length; i++)
            if (Frames.Of(slots[i]).Honey is > 0 and var honey && honey < least) (best, least) = (i, honey);
        return best;
    }

    // ---------------- Füttern ----------------

    /// <summary>
    /// Eine Honigwabe zurück in den Stock hängen, genau umgekehrt zum Schneiden: im Rähmchen füllt sie die Hälfte, in der Klotzbeute einen ganzen Platz.
    /// <paramref name="first"/>: dorthin zuerst. Gibt den Platz zurück, −1: nirgends passt eine hinein.
    /// </summary>
    public static int Hang(ItemStack[] slots, int magazines, bool log, int first, int sort)
    {
        int gives = 100 / (log ? Frames.CombsPerLogComb : Frames.CombsPerFrame), places = log ? Hives.LogCombs : magazines * Hives.FramesPerMagazine;
        for (int i = -1; i < places; i++)
        {
            int slot = i < 0 ? first : i;
            if (slot < 0 || slots[slot].IsEmpty && !log) continue;
            var f = Frames.Of(slots[slot]);
            if (f.Honey + gives > 100) continue;
            slots[slot] = Frames.Make(new(f.Honey + gives, 100, false, f.Honey == 0 ? sort : Honey.Mixed(f.Sort, sort)));
            return slot;
        }
        return -1;
    }

    /// <summary>So viele ganze Liter passen in die ausgebauten Waben.</summary>
    public static int LitersFit(ItemStack[] slots, bool log)
    {
        int room = 0;
        foreach (var s in slots) if (Frames.Of(s) is { Comb: >= 100 } f) room += 100 - f.Honey;
        return (int)(room * (log ? Colony.LogCombSize : 1) * Extracting.LitersPerFrame / 100 + 1e-9);
    }

    /// <summary>So viele Liter in die ausgebauten Waben gießen, die vollsten zuerst.</summary>
    public static void Pour(ItemStack[] slots, bool log, int liters, int sort)
    {
        int points = (int)System.Math.Round(liters * 100 / Extracting.LitersPerFrame / (log ? Colony.LogCombSize : 1));
        foreach (int i in Enumerable.Range(0, slots.Length).Where(i => Frames.Of(slots[i]) is { Comb: >= 100, Honey: < 100 }).OrderByDescending(i => Frames.Of(slots[i]).Honey).ToList())
        {
            var f = Frames.Of(slots[i]);
            int part = System.Math.Min(points, 100 - f.Honey);
            if (part <= 0) return;
            slots[i] = Frames.Make(f with { Honey = f.Honey + part, Sort = f.Honey == 0 ? sort : Honey.Mixed(f.Sort, sort) });
            points -= part;
        }
    }
}
