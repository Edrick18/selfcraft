using Selfcraft.Core.Math;

namespace Selfcraft.Core.Items;

/// <summary>
/// Ein Fund in einer alten Truhe: Gegenstand, Menge von bis, Gewicht in der Tabelle, und bei Werkzeugen, Waffen, Schilden und
/// Rüstungsteilen wie stark abgenutzt er sein kann (Anteil der Haltbarkeit, von bis). <paramref name="Also"/> macht aus dem Fund einen
/// Satz: dazu kommt je ein Stück der genannten Gegenstände (etwa Polster, Kette und Platte für eine Stelle), jedes mit eigener Abnutzung
/// im selben Bereich.
/// </summary>
public sealed record LootEntry(ushort Item, int Min, int Max, double Weight, double WearMin = 0, double WearMax = 0, IReadOnlyList<ushort>? Also = null)
{
    /// <summary>Alle Gegenstände dieses Fundes: der Hauptfund und, was dazugehört.</summary>
    public IEnumerable<ushort> Items => Also is null ? [Item] : [Item, .. Also];
}

/// <summary>
/// Die Beute der alten Truhen (<see cref="World.RuinChests"/>): je Epoche eine Tabelle für die gewöhnliche und eine für die reiche
/// Truhe (<see cref="LootTables"/>). Was darin liegt, sind Reste des Alltags wie in Vintage Story: Vorräte, Saat, Ton, Schnur, Leinen und
/// altes Steinwerkzeug, gefärbt nach der Epoche (Steinzeit Fell und Pfeile, Eisenzeit Kerzen und alte Fackelhalter, Mühle Korn und Mehl,
/// Fabrik Kohle und Ziegel). Metall gibt es nur in kleinen Mengen aus Kupfer und Zinn, Bronze ausnahmsweise. Keine Truhe erspart eine
/// Epoche, egal wie weit weg sie steht; die reiche hat mehr Würfe und besser Erhaltenes. Alle Zahlen sind vorläufig, von Claude gesetzt.
/// </summary>
public static class Loot
{
    public const int Slots = World.ContainerRules.ChestSlots;

    /// <summary>Die Tabelle dieser Epoche; <paramref name="rich"/> für die reiche Truhe. Wie viele Würfe: <see cref="Rolls"/>.</summary>
    public static IReadOnlyList<LootEntry> Table(Epoch epoch, bool rich) => LootTables.Of(epoch, rich);

    /// <summary>Wie viele Würfe die Truhe tut, von bis (beides eingeschlossen). Vorläufig: gewöhnlich 2–4, reich 4–6 (vorher 3–5 und 5–8).</summary>
    public static (int Min, int Max) Rolls(Epoch epoch, bool rich) => rich ? (4, 6) : (2, 4);

    /// <summary>Alle Gegenstände, die in dieser Truhe vorkommen können, einmal je Sorte, in der Reihenfolge der Tabelle.</summary>
    public static IReadOnlyList<ushort> ItemsOf(Epoch epoch, bool rich) => Table(epoch, rich).SelectMany(e => e.Items).Append(Content.Trade.TradeIds.Coin).Distinct().ToList();

    /// <summary>
    /// Füllt eine Truhe. Der Inhalt hängt nur von Startzahl, Stelle, Epoche und Güte ab: dieselbe Truhe ist in jeder Welt-Kopie gleich gefüllt.
    /// Die Funde liegen verstreut in den Feldern; Gleiches ohne Abnutzung wird zu einem Stapel. Abnutzung (<see cref="ItemStack.Data"/>)
    /// gibt es nur bei Dingen mit Haltbarkeit und liegt immer unter ihr: nichts ist schon zerbrochen.
    /// </summary>
    public static ItemStack[] Fill(Epoch epoch, bool rich, long seed, BlockPos pos)
    {
        var slots = new ItemStack[Slots];
        Array.Fill(slots, ItemStack.Empty);
        var table = Table(epoch, rich);
        var (min, max) = Rolls(epoch, rich);
        double U(int salt) => Gen.Hashing.Unit(seed + salt * 7919L + (int)epoch * 104729L + (rich ? 1299709L : 0), pos.X, pos.Y, pos.Z);
        int rolls = min + (int)(U(0) * (max - min + 1));
        double total = table.Sum(e => e.Weight);
        for (int i = 0; i < rolls && total > 0; i++)
        {
            int salt = 16 + i * 32;
            double pick = U(salt) * total;
            var entry = table[^1];
            foreach (var e in table)
                if ((pick -= e.Weight) < 0) { entry = e; break; }
            int count = entry.Min + (int)(U(salt + 1) * (entry.Max - entry.Min + 1));
            int part = 0;
            foreach (ushort item in entry.Items)
            {
                // Mehr als ein Stapel verteilt sich auf mehrere Felder
                int most = ItemRegistry.MaxStack(item);
                for (int left = System.Math.Max(1, part == 0 ? count : 1); left > 0; left -= most)
                    Put(slots, Stack(item, System.Math.Min(left, most), entry, U(salt + 2 + part)), U(salt + 12 + part));
                part++;
            }
        }
        // Alte Münzen (Händler, Content/Trade): in vielen Truhen ein paar, in reichen mehr
        if (U(7) < (rich ? 0.7 : 0.4)) Put(slots, new ItemStack(Content.Trade.TradeIds.Coin, rich ? 3 + (int)(U(8) * 6) : 1 + (int)(U(8) * 3)), U(9));
        return slots;
    }

    /// <summary>Ein Stapel dieses Fundes, bei Dingen mit Haltbarkeit mit Abnutzung.</summary>
    private static ItemStack Stack(ushort item, int count, LootEntry entry, double wearRoll)
    {
        int durability = ItemRegistry.Get(item).Durability;
        if (durability <= 0 || entry.WearMax <= 0) return new ItemStack(item, count);
        double wear = entry.WearMin + wearRoll * (entry.WearMax - entry.WearMin);
        return new ItemStack(item, count, System.Math.Clamp((int)System.Math.Round(durability * wear), 0, durability - 1));
    }

    /// <summary>Legt den Stapel ab: auf einen gleichen ohne Abnutzung, sonst ins erste freie Feld ab einer gewürfelten Stelle. Ist alles voll, geht er verloren.</summary>
    private static void Put(ItemStack[] slots, ItemStack stack, double roll)
    {
        int max = ItemRegistry.MaxStack(stack.Id);
        if (stack.Data == 0 && max > 1)
            for (int k = 0; k < Slots; k++)
                if (slots[k].Id == stack.Id && slots[k].Data == 0 && slots[k].Count + stack.Count <= max)
                {
                    slots[k] = slots[k].WithCount(slots[k].Count + stack.Count);
                    return;
                }
        int start = (int)(roll * Slots);
        for (int j = 0; j < Slots; j++)
        {
            int k = (start + j) % Slots;
            if (!slots[k].IsEmpty) continue;
            slots[k] = stack;
            return;
        }
    }
}
