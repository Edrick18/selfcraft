namespace Selfcraft.Core.Items;

/// <summary>Ein angebautes Teil: sein Gegenstand und dessen <see cref="ItemStack.Extra"/> (beim Schaft die Holzart). Leer: Kennung 0.</summary>
public readonly record struct FittedPart(ushort Item, int Extra = 0)
{
    public bool IsEmpty => Item == 0;

    public ItemStack Stack => Item == 0 ? ItemStack.Empty : new ItemStack(Item, 1, 0, Extra);

    public static FittedPart Of(ItemStack s) => s.IsEmpty ? default : new FittedPart(s.Id, s.Extra);
}

/// <summary>
/// Eine Zusammenstellung („Bauart“): welche Teile an einem Grundkörper sitzen. Unveränderlich und nach Inhalt vergleichbar. Es gibt nur gültige: Was nicht
/// passt oder nicht mehr existiert, wird beim Anlegen durch die Grundausstattung der Waffe ersetzt.
/// </summary>
public sealed class GunBuild : IEquatable<GunBuild>
{
    private readonly FittedPart[] _parts;

    public ushort Gun { get; }

    private GunBuild(ushort gun, FittedPart[] parts) => (Gun, _parts) = (gun, parts);

    /// <summary>Die Grundausstattung: So kommt die Waffe ohne eigene Nummer daher.</summary>
    public static GunBuild Standard(ushort gun) => new(gun, StandardParts(gun));

    /// <summary>
    /// Wie sie zum Schießen gehört: die Grundausstattung, beim Selbstlader mit seinem gewöhnlichen Magazin. Für Tabellen und Bilder; aus der Bank kommt sie
    /// ohne Magazin.
    /// </summary>
    public static GunBuild Equipped(ushort gun) =>
        GunItems.Of(gun) is { Load: LoadKind.Magazine } g ? Standard(gun).With(PartSlot.Magazine, new FittedPart(g.Magazine)) ?? Standard(gun) : Standard(gun);

    private static FittedPart[] StandardParts(ushort gun)
    {
        var parts = new FittedPart[GunParts.SlotCount];
        foreach (ushort item in GunItems.Of(gun)?.Standard ?? [])
            if (GunParts.Of(item) is { } p) parts[(int)p.Slot] = new FittedPart(item);
        return parts;
    }

    /// <summary>Diese Waffe mit diesen Teilen; Plätze, die niemand nennt, bekommen die Grundausstattung.</summary>
    public static GunBuild Of(ushort gun, IEnumerable<FittedPart> parts)
    {
        var all = StandardParts(gun);
        foreach (var part in parts)
            if (GunParts.Of(part.Item) is { } p && p.Fits.Contains(gun)) all[(int)p.Slot] = GunParts.Coarse(part);
        return new GunBuild(gun, all);
    }

    public FittedPart this[PartSlot slot] => _parts[(int)slot];

    /// <summary>Alles, was angebaut ist, in der Reihenfolge der Plätze.</summary>
    public IEnumerable<FittedPart> Parts => _parts.Where(p => !p.IsEmpty);

    /// <summary>Muss auf diesem Platz etwas sitzen? Dann lässt sich das Teil nur tauschen.</summary>
    public bool Needs(PartSlot slot) => !StandardParts(Gun)[(int)slot].IsEmpty;

    /// <summary>Dieselbe Waffe mit einem anderen Teil (oder keinem) auf diesem Platz; null, wenn das nicht geht.</summary>
    public GunBuild? With(PartSlot slot, FittedPart part)
    {
        if (part.IsEmpty ? Needs(slot) : !GunParts.Fits(Gun, slot, part.Item)) return null;
        var parts = (FittedPart[])_parts.Clone();
        parts[(int)slot] = GunParts.Coarse(part);
        return new GunBuild(Gun, parts);
    }

    public bool IsStandard => _parts.AsSpan().SequenceEqual(StandardParts(Gun));

    public bool Equals(GunBuild? other) => other is not null && other.Gun == Gun && _parts.AsSpan().SequenceEqual(other._parts);

    public override bool Equals(object? obj) => Equals(obj as GunBuild);

    public override int GetHashCode()
    {
        var h = new HashCode();
        h.Add(Gun);
        foreach (var p in _parts) h.Add(p);
        return h.ToHashCode();
    }
}

/// <summary>
/// Die Bauarten einer Welt. Eine Waffe trägt nur eine Nummer (<see cref="GunState.Build"/>, 16 Bit); gleiche Zusammenstellungen teilen sich eine. Der Server
/// vergibt die Nummern, schreibt die Liste in den Spielstand (guns.json) und meldet sie den Spielen, immer bevor ein Gegenstand sie trägt. Nummer 0, eine
/// unbekannte und die einer anderen Waffe bedeuten: Grundausstattung.
/// </summary>
/// <remarks>
/// Eine Tabelle statt der Teile im Gegenstand selbst: In die 32 Bit von <see cref="ItemStack.Extra"/> passten neben Munition, Schusszahl und Ladeschritt
/// zwar die heutigen Teile, aber kein siebter Platz und kein Teil mit eigenem Zustand (etwa ein abgenutzter Schalldämpfer). Damit die 65535 Nummern auch
/// für eine lange Welt reichen, geht ein Zustand nur grob ein (<see cref="GunPart.States"/>); ist trotzdem keine mehr frei, wird nicht umgebaut.
/// </remarks>
public sealed class GunBook
{
    public const int Last = ushort.MaxValue;

    private readonly Dictionary<int, GunBuild> _builds = [];
    private readonly Dictionary<GunBuild, int> _numbers = [];
    private int _next = 1;

    public GunBuild? Get(int number) => _builds.GetValueOrDefault(number);

    /// <summary>Die Bauart dieses Gegenstands; null nur, wenn er keine Schusswaffe ist.</summary>
    public GunBuild? Of(ItemStack gun) => BuildOf(gun, this);

    public static GunBuild? BuildOf(ItemStack gun, GunBook? book) =>
        GunItems.Of(gun.Id) is null ? null : book?.Get(GunState.Build(gun)) is { } b && b.Gun == gun.Id ? b : GunBuild.Standard(gun.Id);

    /// <summary>Aus dem Spielstand oder vom Server.</summary>
    public void Set(int number, GunBuild build)
    {
        if (number is < 1 or > Last) return;
        _builds[number] = build;
        _numbers.TryAdd(build, number);
        _next = System.Math.Max(_next, number + 1);
    }

    /// <summary>Diese Nummer nicht neu vergeben (ein Eintrag im Spielstand, dessen Waffe es nicht mehr gibt).</summary>
    public void Reserve(int number) => _next = System.Math.Max(_next, number + 1);

    /// <summary>
    /// Die Nummer dieser Zusammenstellung: 0 für die Grundausstattung, die vorhandene, oder eine neue (<paramref name="added"/>). −1, wenn keine mehr frei ist.
    /// </summary>
    public int NumberOf(GunBuild build, out bool added)
    {
        added = false;
        if (build.IsStandard) return 0;
        if (_numbers.TryGetValue(build, out int known)) return known;
        if (_next > Last) return -1;
        int number = _next;
        Set(number, build);
        added = true;
        return number;
    }

    public IEnumerable<KeyValuePair<int, GunBuild>> All => _builds;
}
