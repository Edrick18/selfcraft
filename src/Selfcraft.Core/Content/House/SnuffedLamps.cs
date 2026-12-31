using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Von Hand gelöschte Lampen mit Flamme: zu jeder gesetzten Kerze, Laterne, Öllampe und Gaslaterne eine zweite Kennung ohne Licht. Alles außer Licht und Flamme fragt die brennende
/// (<see cref="Lit"/>): Form, Halt, Anbringung, Fund. Als Gegenstand gibt es sie nicht.
/// </summary>
public static class SnuffedLamps
{
    /// <summary>
    /// Bereiche brennender Lampen: erste Kennung und Anzahl, der Reihe nach ab <see cref="HouseIds.Snuffed"/>. Die Kennungen stehen in Spielständen; neue Bereiche nur hinten anfügen.
    /// </summary>
    private static readonly (ushort First, int Count)[] Ranges =
    [
        (BlockIds.LampFrom, BlockIds.LampEnd - BlockIds.LampFrom),
        (BlockIds.ChandelierLitFrom, Lamps.MaxCandles),
        (JoineryIds.Bunch2, Lamps.MaxBunch - 1),
        (Lanterns.First, Lanterns.End - Lanterns.First),
        (Lanterns.SmallFirst, Lanterns.SmallEnd - Lanterns.SmallFirst),
        (BlockIds.OilLamp, 1),
        (Lamps.OilWall, Lamps.OilHung - Lamps.OilWall + 1),
        (Clays.First + 128, Clays.Hues - 1),
        (Clays.First + 144, (Clays.Hues - 1) * (Lamps.OilHung - Lamps.OilWall + 1)),
    ];

    private static readonly ushort[] All = Build();

    private static ushort[] Build()
    {
        ushort[] all = [.. Ranges.SelectMany(r => Enumerable.Range(r.First, r.Count)).Select(i => (ushort)i)];
        if (HouseIds.Snuffed + all.Length > HouseIds.End) throw new InvalidOperationException($"Gelöschte Lampen enden bei {HouseIds.Snuffed + all.Length}");
        return all;
    }

    public static int Count => All.Length;

    public static bool Is(ushort id) => id >= HouseIds.Snuffed && id < HouseIds.Snuffed + All.Length;

    /// <summary>Dieselbe Lampe brennend; alles andere bleibt, wie es ist.</summary>
    public static ushort Lit(ushort id) => id < HouseIds.Snuffed || !Is(id) ? id : All[id - HouseIds.Snuffed];

    /// <summary>Dieselbe Lampe gelöscht; 0, wenn es keine Lampe mit Flamme ist.</summary>
    public static ushort Out(ushort id)
    {
        int at = HouseIds.Snuffed;
        foreach (var (first, count) in Ranges)
        {
            if (id >= first && id < first + count) return (ushort)(at + id - first);
            at += count;
        }
        return 0;
    }

    /// <summary>Lässt sich diese Lampe von Hand löschen oder wieder anzünden? Der leere Radleuchter hat nichts, was brennt.</summary>
    public static bool Switches(ushort id) => (Is(id) || Out(id) != 0) && !(Lamps.Of(id) is { Key: "chandelier" } && Lamps.CandlesOn(id) == 0);

    /// <summary>Schaltet die leere Hand diese Lampe? Auch die elektrischen des Kerns.</summary>
    public static bool HandSwitched(ushort id) => ElectricLamps.Is(id) || Switches(id);

    /// <summary>Die Blöcke zu den gelöschten Lampen, abgeleitet von den brennenden.</summary>
    public static IEnumerable<BlockDef> Blocks(Func<ushort, BlockDef> def)
    {
        for (int i = 0; i < All.Length; i++)
        {
            var lit = def(All[i]);
            yield return lit with { Id = (ushort)(HouseIds.Snuffed + i), Key = lit.Key + "_out", LightEmission = 0 };
        }
    }
}
