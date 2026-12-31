using System.IO.Compression;

namespace Selfcraft.Core.World;

/// <summary>
/// Eine Zelle von 2 × 2 Blöcken, in der die Welt anders aussieht, als die Erzeugung das Land hinstellt: gebaut, gegraben, gerodet, geflutet.
/// <paramref name="Index"/>: Stelle in der Chunk-Säule (z × 16 + x). <paramref name="Was"/>: Höhe des Bodens, wie er entstanden ist. Die übrigen Werte wie in
/// <see cref="FarTile"/>.
/// </summary>
public readonly record struct BuiltCell(byte Index, byte Ground, byte Was, byte Water, byte Crown, ushort Top, ushort Flank, ushort Leaves, byte Under = 0, ushort Wood = 0, byte Stem = 0);

/// <summary>
/// Alles, was Spieler an der Oberfläche der Welt verändert haben, je Chunk-Säule in Zellen von 2 Blöcken. So steht ein Haus auch dann im Fernland, wenn sein
/// Chunk nicht geladen ist. Von jedem Thread aus zu benutzen: Die Felder je Säule ändern sich nie, sie werden im Ganzen ersetzt.
/// </summary>
public sealed class FarBuilt
{
    /// <summary>So viele Zellen hat eine Chunk-Säule je Seite, so viele Säulen eine Gegend (eine Datei im Spielstand).</summary>
    public const int Side = WorldConstants.ChunkSize / 2, Region = 32;

    /// <summary>Bis zu dieser Stufe stehen auch die Bauwerke der Welt da, in gröberen wären fast alle kleiner als eine Zelle.</summary>
    public const int WorksUntil = 2;

    private sealed class Lands
    {
        public readonly BuiltCell[]?[] Columns = new BuiltCell[Region * Region][];
        public bool Dirty;
    }

    private readonly Lock _lock = new();
    private readonly Dictionary<(int X, int Z), Lands> _regions = [];

    /// <summary>Die veränderten Zellen einer Chunk-Säule; null, wenn sie noch niemand angesehen hat.</summary>
    public BuiltCell[]? Of(int cx, int cz)
    {
        lock (_lock) return Find(cx, cz);
    }

    private BuiltCell[]? Find(int cx, int cz) => _regions.TryGetValue((cx >> 5, cz >> 5), out var r) ? r.Columns[(cz & 31) * Region + (cx & 31)] : null;

    /// <summary>Alle angesehenen Chunk-Säulen eines Rechtecks (Grenzen eingeschlossen).</summary>
    public List<(int X, int Z, BuiltCell[] Cells)> In(int cx0, int cz0, int cx1, int cz1)
    {
        var found = new List<(int, int, BuiltCell[])>();
        lock (_lock)
        {
            for (int rz = cz0 >> 5; rz <= cz1 >> 5; rz++)
            for (int rx = cx0 >> 5; rx <= cx1 >> 5; rx++)
            {
                if (!_regions.TryGetValue((rx, rz), out var r)) continue;
                for (int cz = System.Math.Max(cz0, rz * Region); cz <= System.Math.Min(cz1, rz * Region + Region - 1); cz++)
                for (int cx = System.Math.Max(cx0, rx * Region); cx <= System.Math.Min(cx1, rx * Region + Region - 1); cx++)
                    if (r.Columns[(cz & 31) * Region + (cx & 31)] is { } cells) found.Add((cx, cz, cells));
            }
        }
        return found;
    }

    /// <summary>
    /// Ersetzt die Zellen einer Chunk-Säule. Danach sieht sie jede Kachel, die von hier an entsteht; <paramref name="stale"/> nennt die, die vorher anders
    /// aussahen. <paramref name="before"/>: was dort bisher zu sehen war, wenn die Säule noch niemand angesehen hat (Bauwerke der Welt).
    /// </summary>
    public void Put(int cx, int cz, BuiltCell[] cells, BuiltCell[] before, HashSet<FarKey> stale)
    {
        lock (_lock)
        {
            var old = Find(cx, cz);
            if (old is not null && old.AsSpan().SequenceEqual(cells)) return;
            if (!_regions.TryGetValue((cx >> 5, cz >> 5), out var region)) _regions[(cx >> 5, cz >> 5)] = region = new Lands();
            region.Columns[(cz & 31) * Region + (cx & 31)] = cells;
            region.Dirty = true;
            for (int level = 0; level < FarLand.Levels; level++)
            {
                var (was, now) = (new FarBuckets(level), new FarBuckets(level));
                was.Add(cx, cz, old ?? (level <= WorksUntil ? before : []));
                now.Add(cx, cz, cells);
                // In Zellen, die breiter sind als ein Chunk, reden die Nachbarsäulen mit
                int wide = System.Math.Max(0, level - 4), x0 = cx >> wide << wide, z0 = cz >> wide << wide;
                for (int z = z0; z < z0 + (1 << wide); z++)
                for (int x = x0; x < x0 + (1 << wide); x++)
                    if ((x, z) != (cx, cz) && Find(x, z) is { } other)
                    {
                        was.Add(x, z, other);
                        now.Add(x, z, other);
                    }
                foreach (var at in was.Cells.Keys.Union(now.Cells.Keys))
                    if (was.Shown(at) != now.Shown(at)) Touch(level, at.X, at.Z, stale);
            }
        }
    }

    /// <summary>Die Kachel dieser Zelle und die Nachbarn, zu deren Rand sie gehört.</summary>
    private static void Touch(int level, int x, int z, HashSet<FarKey> keys)
    {
        for (int tz = z - 1 >> 6; tz <= z + 1 >> 6; tz++)
        for (int tx = x - 1 >> 6; tx <= x + 1 >> 6; tx++) keys.Add(new FarKey((byte)level, tx, tz));
    }

    // ---------------- Spielstand ----------------

    /// <summary>1 (bis Fassung 0.1) kannte weder Unterkante noch Stamm: Dort bleiben Kronen bis zum Boden gefüllt, bis der Chunk wieder geladen ist.</summary>
    private const byte Format = 2, OldFormat = 1;

    /// <summary>Alle Gegenden, die sich seit dem letzten Mal geändert haben, gepackt.</summary>
    public List<(int X, int Z, byte[] Data)> TakeDirty()
    {
        var dirty = new List<(int, int, BuiltCell[]?[])>();
        lock (_lock)
            foreach (var (at, r) in _regions)
            {
                if (!r.Dirty) continue;
                r.Dirty = false;
                dirty.Add((at.X, at.Z, [.. r.Columns]));
            }
        return [.. dirty.Select(d => (d.Item1, d.Item2, Pack(d.Item3)))];
    }

    private static byte[] Pack(BuiltCell[]?[] columns)
    {
        using var data = new MemoryStream();
        data.WriteByte(Format);
        using (var w = new BinaryWriter(new DeflateStream(data, CompressionLevel.Fastest, leaveOpen: true)))
        {
            w.Write((ushort)columns.Count(c => c is not null));
            for (int i = 0; i < columns.Length; i++)
            {
                if (columns[i] is not { } cells) continue;
                w.Write((ushort)i);
                w.Write((ushort)cells.Length);
                foreach (var c in cells)
                {
                    w.Write(c.Index); w.Write(c.Ground); w.Write(c.Was); w.Write(c.Water); w.Write(c.Crown);
                    w.Write(c.Top); w.Write(c.Flank); w.Write(c.Leaves);
                    w.Write(c.Under); w.Write(c.Wood); w.Write(c.Stem);
                }
            }
        }
        return data.ToArray();
    }

    /// <summary>Liest eine Gegend aus dem Spielstand. Wirft bei kaputten Daten und lässt dann alles, wie es war.</summary>
    public void Load(int x, int z, byte[] data)
    {
        if (data.Length == 0 || data[0] is not (Format or OldFormat)) throw new InvalidDataException("unbekanntes Format");
        var region = new Lands();
        using (var r = new BinaryReader(new DeflateStream(new MemoryStream(data, 1, data.Length - 1), CompressionMode.Decompress)))
            for (int left = r.ReadUInt16(); left > 0; left--)
            {
                int i = r.ReadUInt16(), n = r.ReadUInt16();
                if (i >= region.Columns.Length || n > Side * Side) throw new InvalidDataException("falsche Länge");
                var cells = new BuiltCell[n];
                for (int k = 0; k < n; k++)
                {
                    cells[k] = new BuiltCell(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadUInt16(), r.ReadUInt16(), r.ReadUInt16());
                    if (data[0] == Format) cells[k] = cells[k] with { Under = r.ReadByte(), Wood = r.ReadUInt16(), Stem = r.ReadByte() };
                }
                region.Columns[i] = cells;
            }
        lock (_lock) _regions[(x, z)] = region;
    }
}

/// <summary>Veränderte Zellen von 2 Blöcken, sortiert in die Zellen einer Stufe, und was jede davon zeigt.</summary>
public sealed class FarBuckets(int level)
{
    /// <summary>Je Zelle der Stufe (Weltzelle, nicht Kachel) die veränderten kleinen Zellen darin.</summary>
    public readonly Dictionary<(int X, int Z), List<BuiltCell>> Cells = [];

    public void Add(int cx, int cz, BuiltCell[] cells)
    {
        foreach (var c in cells)
        {
            var at = (cx * FarBuilt.Side + (c.Index & 15) >> level, cz * FarBuilt.Side + (c.Index >> 4) >> level);
            if (!Cells.TryGetValue(at, out var list)) Cells[at] = list = [];
            list.Add(c);
        }
    }

    /// <summary>Ab so vielen Blöcken über dem alten Boden ragt etwas auf.</summary>
    private const int Raised = 2;

    /// <summary>
    /// Ab der ersten Stufe ohne Unterkante zählt eine Krone nicht, unter der so viele Blöcke Luft sind: So hoch hängt sie nur über einer Felskante, und bis zum
    /// Boden gefüllt würde die ganze Wand grün.
    /// </summary>
    private const int Overhangs = 20;

    /// <summary>
    /// Was eine Zelle statt des Landes zeigt, null, wo zu wenig verändert ist. Flaches (Felder, Rodungen, Gruben) zählt ab der halben Zelle. Was aufragt, zählt
    /// schon ab knapp einem Drittel, und wenn es hoch genug ist, noch früher: Ein Turm bleibt eine Landmarke, auch wenn er schmaler ist als die Zelle.
    /// </summary>
    /// <remarks>
    /// Was hängt (ein Felsbogen, eine Brücke), zählt wie Aufragendes. Offen bleibt die Zelle darunter, wenn darin nicht auch etwas bis zum Boden reicht: Eine Hauswand ist
    /// nur eine kleine Zelle dick, und dahinter hängt das Dach.
    /// </remarks>
    public BuiltCell? Shown((int X, int Z) at)
    {
        if (!Cells.TryGetValue(at, out var some)) return null;
        if (level == 0) return some[0] with { Index = 0, Was = 0 };
        int side = 1 << level, all = side * side, tall = 0, rise = 0;
        if (some.Exists(IsHung))
        {
            int hung = 0, walls = 0, high = 0;
            foreach (var c in some)
                if (IsHung(c)) (hung, high) = (hung + 1, high + c.Crown);
                else if (c.Ground >= c.Was + Raised) (walls, high) = (walls + 1, high + c.Ground - c.Was);
            some = level <= FarTile.UnderUntil && hung > walls * 4 && ((hung + walls) * 10 >= all * 3 || high * 3 >= all * side * 2) ? some.FindAll(IsHung) : some.ConvertAll(Filled);
            if (IsHung(some[0])) return Mixed(some, false);
        }
        foreach (var c in some)
            if (c.Ground >= c.Was + Raised) (tall, rise) = (tall + 1, rise + c.Ground - c.Was);
        bool up = tall * 10 >= all * 3 || rise * 3 >= all * side * 2; // im Mittel ein Drittel der Zellbreite hoch
        if (!up && some.Count * 2 < all) return null;
        return Mixed(some, up);
    }

    /// <summary>Hängt in dieser kleinen Zelle etwas Festes mit Luft darunter?</summary>
    private static bool IsHung(BuiltCell c) => c.Under > 0 && c.Crown > 0 && FarTile.IsSolid(c.Leaves);

    /// <summary>Dasselbe bis zum Boden gefüllt: So sieht es aus, wo eine Stufe keine Unterkante kennt.</summary>
    private static BuiltCell Filled(BuiltCell c) => !IsHung(c) ? c : c with { Ground = (byte)(c.Ground + c.Crown), Water = 0, Crown = 0, Under = 0, Top = c.Leaves, Leaves = 0 };

    /// <summary>Mittel der kleinen Zellen; <paramref name="up"/>: nur derer, die aufragen.</summary>
    private BuiltCell Mixed(List<BuiltCell> some, bool up)
    {
        int n = 0, wet = 0;
        foreach (var c in some)
            if (!up || c.Ground >= c.Was + Raised) (n, wet) = (n + 1, wet + (c.Water > 0 ? 1 : 0));
        bool water = wet * 2 > n;
        int counted = 0, ground = 0, crowned = 0, crown = 0, under = 0, tallest = 0;
        BuiltCell stem = default; // der Stamm im höchsten Teil der Zelle
        byte level0 = 0;
        var (tops, flanks, leaves) = (new Votes(), new Votes(), new Votes());
        foreach (var c in some)
        {
            if (up && c.Ground < c.Was + Raised || c.Water > 0 != water) continue;
            counted++;
            ground += c.Ground;
            level0 = System.Math.Max(level0, c.Water);
            tops.Add(c.Top);
            flanks.Add(c.Flank);
            if (level == 1 && c.Wood != 0 && c.Ground + System.Math.Max(c.Crown, c.Under) is var reach && reach > tallest) (tallest, stem) = (reach, c);
            if (c.Crown == 0 || level > FarTile.UnderUntil && c.Under >= Overhangs) continue;
            crowned++;
            crown += c.Crown;
            under += c.Under;
            leaves.Add(c.Leaves);
        }
        var shown = new BuiltCell(0, Mean(ground, counted), 0, level0, 0, tops.Most, flanks.Most, 0);
        if (crowned * 2 > counted)
        {
            byte high = Mean(crown, crowned);
            shown = shown with { Crown = high, Leaves = leaves.Most, Under = level > FarTile.UnderUntil ? (byte)0 : System.Math.Min(Mean(under, crowned), (byte)(high - 1)) };
        }
        else if (stem.Wood != 0) shown = shown with { Under = stem.Under };
        if (stem.Wood == 0 || shown.Under == 0) return shown;
        int x = (stem.Index & 1) * 2 + (stem.Stem & 7), z = (stem.Index >> 4 & 1) * 2 + (stem.Stem >> 3 & 7);
        return shown with { Wood = stem.Wood, Stem = FarTile.StemOf(x, z, (stem.Stem & FarTile.ThickStem) != 0) };

        static byte Mean(int sum, int n) => (byte)((sum * 2 + n) / (n * 2));
    }

    /// <summary>Der häufigste Block; bei Gleichstand der mit der kleineren Kennung, damit es nicht auf die Reihenfolge ankommt.</summary>
    private sealed class Votes
    {
        private readonly Dictionary<ushort, int> _count = [];
        public void Add(ushort id) => _count[id] = _count.GetValueOrDefault(id) + 1;
        public ushort Most => _count.OrderByDescending(c => c.Value).ThenBy(c => c.Key).First().Key;
    }
}
