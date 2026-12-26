namespace Selfcraft.Core.Items;

/// <summary>
/// Welche Zutaten in einer Portion stecken, als Zahl in 24 Bits. Die ersten 63 Einträge der Vorratsliste stehen wie immer aufsteigend zu je sechs Bits darin; was damit gekocht ist,
/// behält seine Zahl. Kommt ein späterer Eintrag vor, zählt die Zahl alle Mischungen durch und liegt dort, wo die beiden ersten Felder absteigen: So sieht eine Mischung nach der
/// alten Art nie aus.
/// </summary>
public static partial class Cooking
{
    private const int MixBits = 6, MixMask = (1 << MixBits) - 1, TailBits = 2 * MixBits;

    /// <summary>So lang darf die Vorratsliste werden, damit jede Mischung von <see cref="PotSlots"/> Zutaten eine eigene Zahl hat.</summary>
    public const int PantryRoom = 117;

    /// <summary>So viele Mischungen gibt es allein aus den ersten 63 Einträgen (auch mit leeren Feldern).</summary>
    private static readonly int OldMixes = Choose(MixMask + PotSlots, PotSlots);

    private static int Choose(int n, int k)
    {
        long c = 1;
        for (int i = 1; i <= k; i++) c = c * (n - k + i) / i;
        return n < k ? 0 : (int)c;
    }

    /// <summary>Nummern aus der Vorratsliste (ab 1) als eine Zahl; 0 steht für ein leeres Feld.</summary>
    public static int PackMix(IEnumerable<int> codes)
    {
        int[] sorted = [.. codes.Where(c => c > 0).Order().Take(PotSlots)];
        int mix = 0;
        if (sorted.Length == 0 || sorted[^1] <= MixMask)
        {
            for (int i = 0; i < sorted.Length; i++) mix |= sorted[i] << i * MixBits;
            return mix;
        }
        // leere Felder zählen als 0 und stehen vorn; jede aufsteigende Reihe bekommt eine Nummer, die mit der größten Zutat wächst
        int number = 0, empty = PotSlots - sorted.Length;
        for (int i = 0; i < PotSlots; i++) number += Choose((i < empty ? 0 : sorted[i - empty]) + i, i + 1);
        number -= OldMixes;
        int pair = number >> TailBits, high = 2;
        while (Choose(high, 2) <= pair) high++;
        return high | pair - Choose(high - 1, 2) + 1 << MixBits | (number & (1 << TailBits) - 1) << TailBits;
    }

    /// <summary>Die Nummern wieder heraus, aufsteigend. Was über den 24 Bits steht, zählt nicht.</summary>
    public static List<int> UnpackMix(int mix)
    {
        var codes = new List<int>(PotSlots);
        int first = mix & MixMask, second = mix >> MixBits & MixMask;
        if (second == 0 || first <= second)
        {
            for (int i = 0; i < PotSlots; i++)
                if ((mix >> i * MixBits & MixMask) is var code and > 0) codes.Add(code);
            return codes;
        }
        int number = OldMixes + ((Choose(first - 1, 2) + second - 1) << TailBits | mix >> TailBits & (1 << TailBits) - 1);
        for (int i = PotSlots - 1; i >= 0; i--)
        {
            int at = i;
            while (Choose(at + 1, i + 1) <= number) at++;
            number -= Choose(at, i + 1);
            if (at > i) codes.Insert(0, at - i);
        }
        return codes;
    }
}
