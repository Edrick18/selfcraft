using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    /// <summary>Magazin zum Aufsetzen, Rähmchen (Zustand siehe <see cref="Frames"/>), Wachsplatte.</summary>
    public const ushort HiveMagazine = HiveItemsFrom, HiveFrame = HiveItemsFrom + 1, WaxSheet = HiveItemsFrom + 2;
}

/// <summary>
/// Zustand eines Rähmchens: wie viel Honig darin ist und wie weit die Wabe gebaut ist (je 0 bis 100), ob eine Wachsplatte darin steckt, und die Sorte des Honigs
/// (<see cref="Items.Honey"/>).
/// </summary>
public readonly record struct Frame(int Honey, int Comb, bool Foundation, int Sort = 0);

/// <summary>
/// Rähmchen: ein Gegenstand, dessen Zustand in <see cref="ItemStack.Data"/> steht, die Sorte des Honigs in <see cref="ItemStack.Extra"/>. Gleiche stapeln sich,
/// volle einer Sorte sind immer gleich. In der Klotzbeute hängen freie Waben mit demselben Zustand (halb so groß, <see cref="Colony.LogCombSize"/>).
/// </summary>
public static class Frames
{
    /// <summary>So viele Honigwaben gibt ein volles Rähmchen unter dem Messer und eine volle Wabe der Klotzbeute; so viel Wachs eine ausgebaute ohne Honig.</summary>
    public const int CombsPerFrame = 2, CombsPerLogComb = 1, WaxPerDrawn = 1;

    /// <summary>Ab so viel Honig sieht ein Rähmchen teils gefüllt aus.</summary>
    public const int HalfFrom = 35;

    public static bool Is(ushort item) => item == ItemIds.HiveFrame;

    public static Frame Of(ItemStack s) =>
        !Is(s.Id) ? default : new(System.Math.Min(100, s.Data & 127), System.Math.Min(100, s.Data >> 7 & 127), (s.Data >> 14 & 1) != 0, Honey.SortOf(s));

    public static ItemStack Make(Frame f, int count = 1) =>
        new(ItemIds.HiveFrame, count, f.Honey | f.Comb << 7 | (f.Foundation ? 1 << 14 : 0), f.Honey > 0 ? f.Sort : 0);

    /// <summary>Volle Wabe einer Sorte.</summary>
    public static ItemStack FullOf(int sort) => Make(new(100, 100, false, sort));

    public static ItemStack Empty => new(ItemIds.HiveFrame, 1);
    public static ItemStack Founded => Make(new(0, 0, true));

    /// <summary>Ausgebaut, wie es aus der Schleuder kommt; voll und verdeckelt.</summary>
    public static ItemStack Drawn => Make(new(0, 100, false));
    public static ItemStack Full => Make(new(100, 100, false));

    public static bool IsFull(ItemStack s) => Is(s.Id) && Of(s).Honey >= 100;

    public static FrameLook LookOf(ItemStack s)
    {
        if (s.IsEmpty) return FrameLook.None;
        var f = Of(s);
        return f.Honey >= 100 ? FrameLook.Full : f.Honey >= HalfFrom ? FrameLook.Half : f.Comb >= 100 ? FrameLook.Drawn : f.Comb > 0 ? FrameLook.Building
            : f.Foundation ? FrameLook.Foundation : FrameLook.Empty;
    }

    /// <summary>Voll gefüllt ist es gleich, womit die Wabe angefangen hat: So stapeln sich alle vollen und alle ausgebauten.</summary>
    public static ItemStack Settled(ItemStack s) => Of(s) is { Comb: >= 100, Foundation: true } f ? Make(f with { Foundation = false }, s.Count) : s;

    /// <summary>
    /// Was das Messer aus dem Rähmchen schneidet: Honigwaben nach dem Honig darin, aus einer leeren Wabe Wachs; leer, wenn es nichts herzugeben hat.
    /// Danach ist das Rähmchen leer.
    /// </summary>
    public static ItemStack Cut(ItemStack frame)
    {
        var f = Of(frame);
        int combs = f.Honey * CombsPerFrame / 100;
        return combs > 0 ? new ItemStack(ItemIds.Honeycomb, combs, 0, f.Sort) : f is { Honey: 0, Comb: >= 100 } ? new ItemStack(ItemIds.Beeswax, WaxPerDrawn) : ItemStack.Empty;
    }

    /// <summary>„Rähmchen (ausgebaut)“, „Rähmchen (60 % Honig)“.</summary>
    public static string Describe(ItemStack s)
    {
        var f = Of(s);
        string kind = f.Sort > 0 ? Honey.Name(f.Sort) : "Honig";
        string state = f.Honey >= 100 ? $"voll, verdeckelt{(f.Sort > 0 ? ", " + kind : "")}" : f.Honey > 0 ? $"{f.Honey} % {kind}" : f.Comb >= 100 ? "ausgebaut" : f.Comb > 0 ? $"zu {f.Comb} % ausgebaut"
            : f.Foundation ? "mit Wachsplatte" : "leer";
        return $"{ItemRegistry.Get(s.Id).Name} ({state})";
    }
}

/// <summary>Was alle von der Honigschleuder sehen: die vier Rähmchen, wie voll der Kessel und wie voll der Eimer ist.</summary>
/// <param name="Looks">Bilder der Rähmchen (<see cref="Hives.PackLooks"/>).</param>
/// <param name="Tenths">Honig im Kessel in Zehntellitern.</param>
/// <param name="Bucket">0: kein Eimer, sonst Liter + 1.</param>
/// <param name="Work">Ist noch etwas zu schleudern (<see cref="Extracting.HasWork"/>)?</param>
/// <param name="Sort">Sorte des Honigs im Kessel (<see cref="Honey"/>).</param>
/// <param name="Tapped">Sorte des Honigs im Eimer.</param>
public readonly record struct ExtractorView(int Looks, int Tenths, int Bucket, bool Work, int Sort = 0, int Tapped = 0)
{
    public int Pack() => Looks & 0xFFF | (Tenths & 63) << 12 | (Bucket & 15) << 18 | (Work ? 1 << 22 : 0) | (Sort & 7) << 23 | (Tapped & 7) << 26;

    public static ExtractorView Unpack(int v) => new(v & 0xFFF, v >> 12 & 63, v >> 18 & 15, (v >> 22 & 1) != 0, v >> 23 & 7, v >> 26 & 7);

    public FrameLook LookAt(int i) => (FrameLook)(Looks >> i * 3 & 7);
}

/// <summary>
/// Honigschleuder: Vier Rähmchen drehen sich in einem Kessel, der Honig fliegt heraus und läuft unten in einen Eimer. Die ausgebaute Wabe bleibt im
/// Rähmchen. Gedreht wird mit der Kurbel oder über eine Welle von oben. Zahlen vorläufig (Claude).
/// </summary>
public static class Extracting
{
    /// <summary>Plätze: vier Rähmchen, dahinter der Honig im Kessel (ganze Liter; Bruchteile in <see cref="BlockContainer.Progress2"/>) und der Eimer.</summary>
    public const int FrameSlots = 4, HoneySlot = 4, BucketSlot = 5, Slots = 6;

    /// <summary>So viel Honig gibt ein volles Rähmchen, so viel fasst der Kessel (Liter).</summary>
    public const double LitersPerFrame = 0.75;
    public const int KettleLiters = 6;

    /// <summary>So lange dauert ein Gang mit vollen Rähmchen, von Hand und bei voller Kraft der Welle (Sekunden); so viel Kraft braucht sie dabei.</summary>
    public const double Seconds = 10;
    public const int Demand = 2;

    /// <summary>Unterhalb davon (Pixel) greift man vorn nach dem Eimer.</summary>
    public const float TapHeight = 6.5f;

    /// <summary>Darf dieses Rähmchen hinein? Nur, wenn Honig darin ist.</summary>
    public static bool Takes(ItemStack s) => Frames.Is(s.Id) && Frames.Of(s).Honey > 0;

    /// <summary>Ist noch etwas zu schleudern (und Platz im Kessel)?</summary>
    public static bool HasWork(ItemStack[] slots)
    {
        if (slots[HoneySlot].Count >= KettleLiters) return false;
        for (int i = 0; i < FrameSlots; i++) if (Frames.Of(slots[i]).Honey > 0) return true;
        return false;
    }

    /// <summary>Welche Sorte gerade herausfliegt: die der Rähmchen, aus verschiedenen Wiesenhonig; −1, wenn keines mehr Honig hat.</summary>
    public static int Spinning(ItemStack[] slots)
    {
        int sort = -1;
        for (int i = 0; i < FrameSlots; i++)
            if (Frames.Of(slots[i]) is { Honey: > 0 } f) sort = sort < 0 ? f.Sort : Honey.Mixed(sort, f.Sort);
        return sort;
    }

    /// <summary>
    /// Ein Stück Drehen: Aus jedem Rähmchen fliegen <paramref name="points"/> Hundertstel. Gibt die Liter zurück, die dabei in den Kessel laufen.
    /// </summary>
    public static double Spin(ItemStack[] slots, int points)
    {
        int gone = 0;
        for (int i = 0; i < FrameSlots; i++)
        {
            if (slots[i].IsEmpty) continue;
            var f = Frames.Of(slots[i]);
            int part = System.Math.Min(points, f.Honey);
            if (part <= 0) continue;
            gone += part;
            slots[i] = Frames.Make(f with { Honey = f.Honey - part });
        }
        return gone * LitersPerFrame / 100;
    }

    // ---------------- Anzeige ----------------

    public static ItemStack Marker(ExtractorView view) => new(BlockIds.Extractor, 1, 0, view.Pack());

    public static ExtractorView View(IReadOnlyList<ItemStack>? shown) =>
        shown is { Count: > 0 } && shown[0].Id == BlockIds.Extractor ? ExtractorView.Unpack(shown[0].Extra) : default;

    /// <summary>„4 Rähmchen · 1,5 l im Kessel · 3 l im Eimer“.</summary>
    public static string Line(ExtractorView v)
    {
        int frames = Enumerable.Range(0, FrameSlots).Count(i => v.LookAt(i) != FrameLook.None);
        string kettle = v.Tenths >= KettleLiters * 10 ? "Kessel voll" : $"{v.Tenths / 10}{(v.Tenths % 10 > 0 ? $",{v.Tenths % 10}" : "")} l im Kessel";
        return $"{frames} von {FrameSlots} Rähmchen · {kettle} · {(v.Bucket == 0 ? "kein Eimer" : $"{v.Bucket - 1} l im Eimer")}";
    }
}

/// <summary>
/// Gruppe „Bienenstöcke“ (<see cref="Hives"/>): Gegenstände (3840–3879), Rezepte (3280–3319) und Kurztexte. Alle Zahlen vorläufig (Claude).
/// </summary>
public static class HiveItems
{
    /// <summary>Alle Gegenstände der Gruppe. Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Ids = [ItemIds.HiveMagazine, ItemIds.HiveFrame, ItemIds.WaxSheet];

    public const int FrameStack = 8, FramesPerCraft = 4, SheetsPerWax = 2;

    /// <summary>Die Rezepte, bei denen es auf das Rähmchen im Raster ankommt.</summary>
    private const int FoundRecipe = 3285, CutRecipe = 3286;

    public static IEnumerable<ItemDef> Defs() =>
    [
        new(ItemIds.HiveMagazine, "hive_magazine", "Magazin", Modern.IconTile(ItemIds.HiveMagazine), Stack: 8),
        new(ItemIds.HiveFrame, "hive_frame", "Rähmchen", Modern.IconTile(ItemIds.HiveFrame), Stack: FrameStack),
        new(ItemIds.WaxSheet, "wax_sheet", "Wachsplatte", Modern.IconTile(ItemIds.WaxSheet)),
    ];

    public static IEnumerable<Recipe> Recipes()
    {
        static Recipe R(int id, ushort output, int count, string shape, params (ushort Item, int Count)[] parts) =>
            new(id, new ItemStack(output, count), [.. parts.Select(p => p.Item)]) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] };

        const ushort boards = Items.Recipes.AnyBoard, log = Items.Recipes.AnyLog, stick = ItemIds.Stick, cord = ItemIds.Cordage;
        // Klotzbeute: ein Stamm, mit der Axt ausgehöhlt, Boden und Dach aus Brettern, die Klappe hängt in Metallbändern
        yield return new Recipe(3280, new ItemStack(BlockIds.LogHive, 1), [log, boards, Items.Recipes.AnyNails], ToolKind.Axe) { Shape = "T#/##", Amounts = [2, 2, 1] };
        // Magazinbeute: ein Magazin, mit Eisenbändern gehalten, Boden mit Flugbrett und Füßen
        yield return R(3281, BlockIds.MagazineHive, 1, "_#_/#_#/###", (Nails.Of(Metal.Iron), 1), (boards, 2), (boards, 2), (stick, 2), (boards, 2), (stick, 2));
        yield return R(3282, ItemIds.HiveMagazine, 1, "#_#/###", (boards, 1), (boards, 1), (boards, 1), (cord, 1), (boards, 1));
        yield return R(3283, ItemIds.HiveFrame, FramesPerCraft, "#/#/#", (stick, 1), (cord, 1), (boards, 1));
        yield return R(3284, ItemIds.WaxSheet, SheetsPerWax, "#", (ItemIds.Beeswax, 1));
        yield return new Recipe(FoundRecipe, Frames.Founded, [ItemIds.HiveFrame, ItemIds.WaxSheet]);
        yield return new Recipe(CutRecipe, new ItemStack(ItemIds.Honeycomb, Frames.CombsPerFrame), [ItemIds.HiveFrame], ToolKind.Knife) { Shape = "T/#" };
        // Honigschleuder: Kessel aus Kupferblech auf Eisenbeinen, Lager und Kegelräder obenauf, Kurbel mit Holzgriff
        yield return R(3287, BlockIds.Extractor, 1, "###/#_#/###", (stick, 1), (Items.Recipes.AnyGear, 2), (Metals.Ingot(Metal.Iron), 1), (ItemIds.CopperPlate, 2),
            (ItemIds.CopperPlate, 2), (ItemIds.IronPlate, 1), (ItemIds.CopperPlate, 1), (ItemIds.IronPlate, 1));
    }

    /// <summary>
    /// Das Rezept so, wie es die Zutaten hergeben: Beuten und Magazine behalten die Holzart (<see cref="ItemStack.Extra"/>), das Messer schneidet heraus, was im
    /// Rähmchen ist, eine Wachsplatte passt nur in ein leeres. Null, wenn es so nicht geht.
    /// </summary>
    public static Recipe? OfHive(Recipe r, ReadOnlySpan<ItemStack> grid)
    {
        if (r.Id == FoundRecipe || r.Id == CutRecipe)
        {
            var frame = ItemStack.Empty;
            foreach (var s in grid) if (Frames.Is(s.Id)) frame = s;
            if (r.Id == FoundRecipe) return frame.Data == 0 ? r : null;
            return Frames.Cut(frame) is { IsEmpty: false } cut ? r with { Output = cut } : null;
        }
        if (r.Output.Id != BlockIds.LogHive && r.Output.Id != BlockIds.MagazineHive && r.Output.Id != ItemIds.HiveMagazine) return r;
        foreach (var s in grid)
            if (!s.IsEmpty && Hives.WoodOf(s.Id) is >= 0 and var wood) return r with { Output = r.Output with { Extra = wood } };
        return r;
    }

    /// <summary>Kommt es bei diesem Rezept darauf an, was in dem Rähmchen ist? Fertiger zählen nur Gegenstände und lassen es.</summary>
    public static bool NeedsLook(Recipe r) => r.Id is FoundRecipe or CutRecipe;

    /// <summary>Was nach dem Herstellen von einer Zutat übrig bleibt: das leere Rähmchen, aus dem die Wabe geschnitten ist.</summary>
    public static ItemStack Leftover(Recipe r, ItemStack used) => r.Id == CutRecipe && Frames.Is(used.Id) ? Frames.Empty : ItemStack.Empty;

    /// <summary>„Magazin (Birke)“; null für alles, was hier nicht hingehört.</summary>
    public static string? Describe(ItemStack s) =>
        Frames.Is(s.Id) ? Frames.Describe(s)
        : s.Id == BlockIds.LogHive || s.Id == BlockIds.MagazineHive || s.Id == ItemIds.HiveMagazine ? $"{ItemRegistry.Get(s.Id).Name} ({Hives.TreeOf(s.Extra).Name})" : null;

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id) => id switch
    {
        BlockIds.LogHive => $"Ein ausgehöhlter Stamm mit Klappe für bis zu {Colony.LogCap:N0} Bienen. Darin hängen {Hives.LogCombs} Waben, die man bei offener Klappe mit dem Messer "
                            + "herausschneidet. Das Volk bleibt und baut neu",
        BlockIds.MagazineHive => $"Ein Stock aus bis zu {Hives.MaxMagazines} Magazinen mit je {Hives.FramesPerMagazine} Rähmchen. Bei offenem Deckel nimmt man die Rähmchen einzeln heraus und "
                                 + $"setzt sie wieder ein. Volk: bis {Colony.MagazineCap(1):N0} Bienen mit einem, bis {Colony.MagazineCap(Hives.MaxMagazines):N0} mit {Hives.MaxMagazines} Magazinen",
        BlockIds.Extractor => $"Schleudert den Honig aus bis zu {Extracting.FrameSlots} Rähmchen, {Extracting.LitersPerFrame:0.##} l aus einem vollen. Die ausgebaute Wabe bleibt darin. "
                              + $"Kurbel oder Welle von oben ({Extracting.Demand} Kraft), darunter ein Eimer",
        ItemIds.HiveMagazine => $"Kommt auf eine Magazinbeute, bis {Hives.MaxMagazines} übereinander. Mehr Platz für Bienen und {Hives.FramesPerMagazine} weitere Rähmchen",
        ItemIds.HiveFrame => $"Hängt in der Magazinbeute. Ein volles gibt mit dem Messer {Frames.CombsPerFrame} Honigwaben, in der Honigschleuder {Extracting.LitersPerFrame:0.##} l Honig",
        ItemIds.WaxSheet => $"Kommt in ein leeres Rähmchen. Darauf bauen die Bienen {Colony.CombWork / Colony.FoundedWork:0.#}-mal so schnell",
        _ => "",
    };
}
