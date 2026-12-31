using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Marker und Erzproben eines Spielers, wie der Server sie hält. Alle Grenzen gelten hier: Anzahl, Namen, erlaubte Zeichen, eine Probe je Ort.
/// </summary>
public sealed class MarkBook
{
    private readonly List<MapMark> _marks = [];
    private readonly List<OreSample> _samples = [];
    private int _nextId = 1;

    public IReadOnlyList<MapMark> Marks => _marks;

    /// <summary>Die Erzproben auf der Karte, die älteste zuerst.</summary>
    public IReadOnlyList<OreSample> Samples => _samples;

    private int OwnCount => _marks.Count(m => m.Icon != MarkIcon.Death);

    /// <summary>
    /// Ein Marker, der an dieser Stelle schon dasselbe sagt; dann setzt die Taste N keinen zweiten. Zwei Erze nebeneinander sind an der Farbe zu
    /// unterscheiden, umbenennen darf man den alten. Pilze sind alle braun, solange man nicht weiß, was sie tun: Bei ihnen zählt der Name der Art.
    /// </summary>
    public MapMark? SameAt(BlockPos at, MarkLook look) => _marks.FirstOrDefault(m => m.Icon != MarkIcon.Death
        && (m.X == at.X && m.Y == at.Y && m.Z == at.Z || m.Icon == look.Icon && (m.Name == look.Name || m.Rgb == look.Rgb && !IsOtherShroom(m, look)) && (new Vec3d(m.X, m.Y, m.Z) - new Vec3d(at.X, at.Y, at.Z)).Length <= MarkRules.SamePlace));

    /// <summary>Trägt der alte Marker den Namen einer anderen Pilzart dieser Welt? Umbenannt hat ihn dann niemand, dort steht wirklich eine andere.</summary>
    private static bool IsOtherShroom(MapMark m, MarkLook look) => look.Icon == MarkIcon.Mushroom && m.Name != look.Name && Mushrooms.All.Any(k => k.Name == m.Name);

    /// <summary>Neuer Marker, oder null, wenn es schon zu viele sind oder der Ort nicht in der Welt liegt.</summary>
    public MapMark? Add(BlockPos at, string name, int rgb, MarkIcon icon, bool pinned)
    {
        if (OwnCount >= MapMark.MaxPerPlayer || !InWorld(at.X, at.Z)) return null;
        var mark = Valid(new MapMark(_nextId, at.X, at.Y, at.Z, name, rgb, icon, pinned), death: false);
        _nextId++;
        _marks.Add(mark);
        return mark;
    }

    /// <summary>Name, Farbe, Zeichen und Anheften ändern; der Ort bleibt. Null: Diesen Marker gibt es nicht.</summary>
    public MapMark? Change(int id, string name, int rgb, MarkIcon icon, bool pinned)
    {
        int i = _marks.FindIndex(m => m.Id == id);
        if (i < 0) return null;
        // das Zeichen „Tod“ behält nur der Marker, dem das Spiel es gab
        return _marks[i] = Valid(_marks[i] with { Name = name, Rgb = rgb, Icon = icon, Pinned = pinned }, death: _marks[i].Icon == MarkIcon.Death);
    }

    public bool Remove(int id) => _marks.RemoveAll(m => m.Id == id) > 0;

    /// <summary>Wo der Spieler gestorben ist: Nur der letzte Ort bleibt. Er zählt nicht zu <see cref="MapMark.MaxPerPlayer"/>.</summary>
    public (MapMark Mark, int[] Gone) Death(BlockPos at)
    {
        int[] gone = [.. _marks.Where(m => m.Icon == MarkIcon.Death).Select(m => m.Id)];
        _marks.RemoveAll(m => m.Icon == MarkIcon.Death);
        var mark = new MapMark(_nextId++, at.X, System.Math.Clamp(at.Y, 0, WorldConstants.WorldHeight - 1), at.Z, MarkRules.DeathName, MarkRules.ColorOf(MarkIcon.Death), MarkIcon.Death, true);
        _marks.Add(mark);
        return (mark, gone);
    }

    /// <summary>
    /// Trägt eine Probe ein. Liegt an diesem Ort schon eine, ersetzt die neue sie; was das neue Mittel nicht sagen kann, bleibt von der alten
    /// stehen (der Bohrkern kennt nur das getroffene Erz). Sind es zu viele, fällt die älteste heraus.
    /// </summary>
    public void Record(OreSample sample)
    {
        if (!InWorld(sample.X, sample.Z)) return;
        sample = Valid(sample);
        for (int i = _samples.Count - 1; i >= 0; i--)
        {
            var old = _samples[i];
            if (!Prospecting.SameSpot(old, sample)) continue;
            sample = Merge(old, sample);
            _samples.RemoveAt(i);
        }
        _samples.Add(sample);
        if (_samples.Count > Prospecting.MaxSamples) _samples.RemoveRange(0, _samples.Count - Prospecting.MaxSamples);
    }

    private static OreSample Merge(OreSample old, OreSample now)
    {
        byte[] levels = [.. now.Levels.Select((l, k) => l == OreTraces.Unknown ? old.Levels[k] : l)];
        if (old.Depths is null && now.Depths is null) return now with { Levels = levels };
        // Tiefen gehören zu einem Treffer: Sagt das neue Mittel, dass dort nichts mehr ist, gilt auch die alte Tiefe nicht mehr
        byte[] depths = [.. levels.Select((l, k) => now.Depths is { } n && n[k] > 0 ? n[k] : l is 0 or OreTraces.Unknown ? (byte)0 : old.Depths?[k] ?? 0)];
        return now with { Levels = levels, Depths = depths };
    }

    /// <summary>Aus dem Spielstand. Was nicht stimmen kann (fremde Werte, doppelte Nummern, zu viele), wird berichtigt oder fällt weg.</summary>
    public void Load(IEnumerable<MapMark?>? marks, IEnumerable<OreSample?>? samples)
    {
        _marks.Clear();
        _samples.Clear();
        bool died = false;
        foreach (var m in marks ?? [])
        {
            if (m is null || m.Id <= 0 || !InWorld(m.X, m.Z) || _marks.Any(o => o.Id == m.Id)) continue;
            bool death = m.Icon == MarkIcon.Death;
            if (death ? died : OwnCount >= MapMark.MaxPerPlayer) continue;
            died |= death;
            _marks.Add(Valid(m, death));
        }
        _nextId = _marks.Count == 0 ? 1 : _marks.Max(m => m.Id) + 1;
        foreach (var s in samples ?? [])
            if (s?.Levels is not null && InWorld(s.X, s.Z)) _samples.Add(Valid(s));
        if (_samples.Count > Prospecting.MaxSamples) _samples.RemoveRange(0, _samples.Count - Prospecting.MaxSamples);
    }

    private static bool InWorld(int x, int z) => x >= 0 && z >= 0 && x < WorldConstants.DefaultWorldSize && z < WorldConstants.DefaultWorldSize;

    /// <summary>Der Marker, wie er gespeichert werden darf; auch die Marker der Gruppen gehen hier durch.</summary>
    internal static MapMark Valid(MapMark m, bool death)
    {
        var icon = !Enum.IsDefined(m.Icon) || m.Icon == MarkIcon.Death && !death ? MarkIcon.Pin : m.Icon;
        string name = MarkRules.CleanName(m.Name);
        return m with
        {
            Y = System.Math.Clamp(m.Y, 0, WorldConstants.WorldHeight - 1), Name = name.Length > 0 ? name : MarkRules.Icons[(int)icon].Name, Rgb = m.Rgb & 0xFFFFFF, Icon = icon,
        };
    }

    /// <summary>Stufen und Tiefen für genau die Erze, die es heute gibt: Kam seit dem Speichern eines dazu, ist es unbekannt.</summary>
    private static OreSample Valid(OreSample s)
    {
        int n = OreScan.Kinds.Length;
        return s with
        {
            Source = Enum.IsDefined(s.Source) ? s.Source : SampleSource.Hammer,
            Levels = [.. Enumerable.Range(0, n).Select(k => k < s.Levels.Length && s.Levels[k] <= OreTraces.MaxLevel ? s.Levels[k] : OreTraces.Unknown)],
            Depths = s.Depths is { } d && d.Any(x => x > 0) ? [.. Enumerable.Range(0, n).Select(k => k < d.Length ? d[k] : (byte)0)] : null,
        };
    }
}
