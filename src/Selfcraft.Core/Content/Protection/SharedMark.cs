using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Ein Kartenmarker, den eine Gruppe gemeinsam hat (<see cref="PlayerGroup.Marks"/>). Namen von Spielern sind klein geschrieben.</summary>
public sealed class SharedMark
{
    public const int MaxPerGroup = 200;

    public MapMark Mark { get; set; } = null!;
    public string By { get; set; } = "";
    public string ByName { get; set; } = "";

    /// <summary>Wer ihn abgelehnt oder als eigenen übernommen hat, sieht ihn nicht mehr.</summary>
    public HashSet<string> Hidden { get; set; } = new(StringComparer.Ordinal);

    public static int NextId(PlayerGroup group) => group.Marks.Count == 0 ? 1 : group.Marks.Max(m => m.Mark.Id) + 1;

    /// <summary>Aus dem Spielstand: Was nicht stimmen kann, fällt weg oder wird berichtigt.</summary>
    internal static void Tidy(PlayerGroup group)
    {
        var good = new List<SharedMark>();
        foreach (var m in group.Marks ?? [])
        {
            if (m?.Mark is null || m.Mark.Id <= 0 || good.Count >= MaxPerGroup || good.Any(g => g.Mark.Id == m.Mark.Id)) continue;
            m.Mark = MarkBook.Valid(m.Mark, death: false);
            m.Hidden = new(m.Hidden ?? [], StringComparer.Ordinal);
            good.Add(m);
        }
        group.Marks = good;
    }
}
