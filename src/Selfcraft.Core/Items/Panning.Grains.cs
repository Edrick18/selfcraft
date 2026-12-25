using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Erzsuche der Steinzeit: Die Pfanne merkt sich, wo ihr Sand herkam, und nach dem Waschen liegt am Boden ein Saum schwerer Körner in der
/// Farbe der Erze dort (wenige = etwas, viele = viel). Beides steht in <see cref="ItemStack.Extra"/>; <see cref="ItemStack.Data"/> zählt wie
/// bisher die Durchgänge. Eine Pfanne aus einem alten Spielstand hat dort 0: Sie weiß nichts über die Gegend, wäscht aber weiter.
/// </summary>
public static partial class Panning
{
    // ---------------- Gefüllte Pfanne: woher der Sand ist ----------------

    // Je Achse 15 Bit, dazu eins als Zeichen, dass die Stelle bekannt ist. Die Welt ist größer: Es gilt die passende Stelle, die dem Spieler
    // am nächsten liegt. Eindeutig ist das bis 16384 Blöcke weit; so weit trägt niemand eine volle Pfanne.
    private const int AxisBits = 15, AxisMask = (1 << AxisBits) - 1, KnownFlag = 1 << (2 * AxisBits);

    /// <summary>Die gefüllte Pfanne mit Sand oder Kies von dieser Stelle.</summary>
    public static ItemStack Filled(ushort pan, int x, int z) => new(pan, 1, 0, KnownFlag | (z & AxisMask) << AxisBits | (x & AxisMask));

    /// <summary>Wo der Inhalt dieser Pfanne herkam (gesehen von <paramref name="nearX"/> | <paramref name="nearZ"/>), oder null, wenn sie es nicht weiß.</summary>
    public static (int X, int Z)? OriginOf(ItemStack pan, int nearX, int nearZ)
    {
        if (!IsFilled(pan.Id) || (pan.Extra & KnownFlag) == 0) return null;
        return (Nearest(pan.Extra & AxisMask, nearX), Nearest(pan.Extra >> AxisBits & AxisMask, nearZ));
    }

    /// <summary>Die Zahl mit diesen unteren Bits, die am nächsten bei <paramref name="near"/> liegt.</summary>
    private static int Nearest(int low, int near)
    {
        const int half = 1 << (AxisBits - 1);
        int off = (low - near) & AxisMask;
        return near + (off >= half ? off - (AxisMask + 1) : off);
    }

    // ---------------- Leere Pfanne: die Körner am Boden ----------------

    /// <summary>So viele Sorten Körner zeigt die Pfanne höchstens; liegt mehr in der Gegend, gehen die schwächsten unter.</summary>
    public const int MaxGrainKinds = 3;

    /// <summary>Ab dieser Stufe ist es „viel“, darunter „etwas“.</summary>
    public const int MuchFrom = 3;

    /// <summary>Die Stufen, die eine Pfanne in die Probe schreibt: nichts, etwas, viel.</summary>
    public static readonly byte[] SampleLevels = [0, 2, 4];

    /// <summary>Welche Erze Körner geben. Die Reihenfolge steckt in Spielständen: neue nur hinten anfügen.</summary>
    public static readonly int[] GrainOres = [OreScan.Gold, OreScan.Tin, OreScan.Copper, OreScan.Iron, OreScan.Coal, OreScan.Zinc, OreScan.Bismuth, OreScan.Chrome, OreScan.Lead];

    /// <summary>Bei gleicher Stufe zeigt die Pfanne das seltenere Erz zuerst.</summary>
    private static readonly int[] RarestFirst = [OreScan.Gold, OreScan.Bismuth, OreScan.Tin, OreScan.Zinc, OreScan.Copper, OreScan.Iron, OreScan.Coal, OreScan.Lead, OreScan.Chrome];

    /// <summary>Erze, die nur zu sehen sind, wo noch Platz ist: 0 alle anderen, danach Blei, zuletzt Chromit.</summary>
    private static int Standby(int ore) => ore switch { OreScan.Lead => 1, OreScan.Chrome => 2, _ => 0 };

    /// <summary>0 nichts, 1 etwas, 2 viel.</summary>
    public static int AmountOf(int level) => level <= 0 || level > OreTraces.MaxLevel ? 0 : level < MuchFrom ? 1 : 2;

    /// <summary>
    /// Was die Pfanne nach dem Waschen zeigt: höchstens <see cref="MaxGrainKinds"/> Sorten, die mit den höchsten Stufen, als Zahl für
    /// <see cref="ItemStack.Extra"/> (2 Bit je Erz in der Reihenfolge von <see cref="GrainOres"/>). Blei und Chromit zeigen sich nur, wo noch Platz ist: Wer mit
    /// der Pfanne sucht, kann sie noch lange nicht abbauen, und sie sollen ihm kein Zinn verdecken.
    /// </summary>
    public static int Grains(byte[] levels)
    {
        var shown = Enumerable.Range(0, GrainOres.Length).Where(i => AmountOf(LevelOf(levels, GrainOres[i])) > 0)
            .OrderBy(i => Standby(GrainOres[i])).ThenByDescending(i => LevelOf(levels, GrainOres[i])).ThenBy(i => Array.IndexOf(RarestFirst, GrainOres[i])).Take(MaxGrainKinds);
        return shown.Aggregate(0, (sum, i) => sum | AmountOf(LevelOf(levels, GrainOres[i])) << (2 * i));
    }

    /// <summary>Die Körner einer leeren Pfanne: Erz (<see cref="OreScan.Kinds"/>) und Menge (1 etwas, 2 viel).</summary>
    public static IEnumerable<(int Ore, int Amount)> GrainsOf(int extra)
    {
        for (int i = 0; i < GrainOres.Length; i++)
            if (System.Math.Min(extra >> (2 * i) & 3, 2) is > 0 and var amount) yield return (GrainOres[i], amount);
    }

    /// <summary>
    /// Die Probe, wie die Pfanne sie zeigt: Stufen 0, 2 oder 4. Was sie nicht zeigen kann (Salpeter, Schwefel und Phosphorit schwimmen fort, eine vierte
    /// Sorte geht unter), ist unbekannt.
    /// </summary>
    public static byte[] Sample(byte[] levels)
    {
        var sample = new byte[OreScan.Kinds.Length];
        Array.Fill(sample, OreTraces.Unknown);
        foreach (int ore in GrainOres)
            if (AmountOf(LevelOf(levels, ore)) == 0) sample[ore] = SampleLevels[0];
        foreach (var (ore, amount) in GrainsOf(Grains(levels))) sample[ore] = SampleLevels[amount];
        return sample;
    }
}
