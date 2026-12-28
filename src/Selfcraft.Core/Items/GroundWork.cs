using Selfcraft.Core.Audio;
using Selfcraft.Core.Effects;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Wie ein Stück am Boden bearbeitet wird; daran hängen Tempo, Handbewegung, Klang und Bild.</summary>
public enum GroundGrip : byte { Crush, Fillet, Slice, Scrape, Wring }

/// <summary>
/// Ein Handgriff an etwas, das am Boden oder auf einem Tisch liegt: <paramref name="Input"/> wird mit dem Werkzeug zu <paramref name="Output"/>.
/// <paramref name="Recipe"/> ist die Rezeptnummer, unter der ein Fertiger dasselbe macht; im Raster gibt es das Rezept nicht (mehr).
/// Mit <paramref name="Held"/> hält man statt eines Werkzeugs die zweite Zutat, <paramref name="HeldCount"/> Stück davon gehen mit hinein, dazu
/// <paramref name="AddedCount"/> Stück <paramref name="Added"/> aus dem Gepäck. Mit <paramref name="Keeps"/> ist <paramref name="Input"/> nur Hilfsmittel und bleibt übrig.
/// </summary>
public sealed record GroundTask(ushort Input, ItemStack Output, ToolKind Tool, GroundGrip Grip, int Recipe, ushort Held = 0, int HeldCount = 0, ushort Added = 0, int AddedCount = 0,
    bool Keeps = false)
{
    /// <summary>Ist das in der Hand das Richtige dafür?</summary>
    public bool Suits(ItemStack held) => Held != 0 ? held.Id == Held && held.Count >= HeldCount : Recipes.Serves(held, Tool);

    /// <summary>Nur auf Stein, Mauerwerk oder Metall: Weicher Boden gibt unter dem Hammer nach.</summary>
    public bool NeedsFirmGround => Grip == GroundGrip.Crush;

    /// <summary>Das Ergebnis springt daneben, statt liegen zu bleiben.</summary>
    public bool Spills => Grip == GroundGrip.Crush;

    /// <summary>
    /// So viele Schläge, Schnitte oder Züge braucht ein Stück. Wer einen ganzen Stapel Klumpen hat, soll nicht verzweifeln: Mit Eisen und mit dem
    /// Vorschlaghammer reicht ein Schlag.
    /// </summary>
    public int Strokes(ToolInfo? tool) => Grip switch
    {
        GroundGrip.Crush => tool is { Tier: >= 4 } or { Form: ToolForm.Sledge } ? 1 : 2,
        GroundGrip.Fillet => 4,
        GroundGrip.Slice => Output.Count - 1,
        GroundGrip.Wring => WringStrokes,
        _ => ScrapeStrokes,
    };

    private const int ScrapeStrokes = 8, WringStrokes = 8;

    /// <summary>Sekunden von einem Schlag zum nächsten; besseres Werkzeug ist schneller, nur das Schaben braucht seine Zeit.</summary>
    public double Pause(ToolInfo? tool) => Grip switch
    {
        GroundGrip.Crush => 0.44 - 0.03 * System.Math.Clamp(tool?.Tier ?? 1, 1, 6),
        GroundGrip.Fillet => 0.46 - 0.03 * System.Math.Clamp(tool?.Tier ?? 1, 1, 6),
        GroundGrip.Slice => 0.34,
        GroundGrip.Wring => Dairy.WringSeconds / WringStrokes,
        _ => Tanning.ScrapeSeconds / ScrapeStrokes,
    };

    /// <summary>Wie die Hand sich bewegt; null: wie sonst mit diesem Werkzeug.</summary>
    public SwingStyle? Style => Grip switch
    {
        GroundGrip.Scrape or GroundGrip.Wring => SwingStyle.Drill,
        GroundGrip.Slice => SwingStyle.Saw,
        _ => null,
    };

    /// <summary>Klang je Schlag, und der, mit dem das Stück fertig ist.</summary>
    public (Sound Stroke, Sound Done) Sounds => Grip switch
    {
        GroundGrip.Crush => (Sound.RockChip, Sound.StampCrush),
        GroundGrip.Scrape => (Sound.SaltScrape, Sound.StepCloth),
        GroundGrip.Wring => (Sound.StepCloth, Sound.Pour),
        _ => (Sound.Carve, Sound.Carve),
    };

    /// <summary>Tätigkeit für Lexikon und Rezeptliste.</summary>
    public string Verb => Grip switch
    {
        GroundGrip.Crush => "zerschlagen",
        GroundGrip.Fillet => "zerlegen",
        GroundGrip.Slice => "schneiden",
        GroundGrip.Wring => "auswringen",
        _ => "schaben",
    };
}

/// <summary>
/// Am Boden Liegendes mit dem Werkzeug in der Hand bearbeiten (Wunsch des Nutzers: was man in der Welt herstellen kann, wird auch dort hergestellt).
/// Man legt das Stück hin (<see cref="GroundPiles"/>), nimmt das Werkzeug und hält die rechte Maustaste. Das Stück selbst zeigt, wie weit es ist, und was
/// daraus wird, liegt an derselben Stelle. Alles steht hier als Tabelle; neue Handgriffe sind eine Zeile. Zahlen vorläufig.
/// </summary>
public static class GroundWork
{
    /// <summary>Rezeptnummern der Handgriffe, die es im Raster nie gab.</summary>
    public const int ScrapeRecipe = 3500;

    public static readonly IReadOnlyList<GroundTask> All =
    [
        .. OreLumps.All.Select(id => new GroundTask(id, OreLumps.Chunks(id), ToolKind.Hammer, GroundGrip.Crush, OreLumps.RecipeOf(id))),
        .. CrystalOres.All.Select(id => new GroundTask(id, CrystalOres.Chunks(id), ToolKind.Hammer, GroundGrip.Crush, CrystalOres.RecipeOf(id))),
        .. Fishes.All.Select(f => new GroundTask(f.Item, new ItemStack(ItemIds.RawFillet, f.Fillets), ToolKind.Knife, GroundGrip.Fillet, FishItems.CutRecipe(f.Kind))),
        new(ItemIds.Loaf, new ItemStack(ItemIds.BreadSlice, Baking.SlicesPerLoaf), ToolKind.Knife, GroundGrip.Slice, 154),
        .. Enumerable.Range(Breads.Rye, Breads.Kinds - Breads.Rye).Select(k => // die Brote der anderen Getreide, 4170–4175
            new GroundTask(Breads.Perfect[k], new ItemStack(ItemIds.BreadSlice, Breads.Slices(k)), ToolKind.Knife, GroundGrip.Slice, 4170 + k - Breads.Rye)),
        new(ItemIds.SoakedHide, new ItemStack(ItemIds.ScrapedHide, 1), ToolKind.Knife, GroundGrip.Scrape, ScrapeRecipe),
        new(ItemIds.Linen, new ItemStack(ItemIds.CheeseYoung, 4), ToolKind.None, GroundGrip.Wring, 152, Held: ItemIds.Quark, HeldCount: 4, Added: ItemIds.Salt, AddedCount: 10, Keeps: true), // Vintage Story: 5 Salz an den Quark, 5 auf den Laib
    ];

    private static readonly Dictionary<ushort, GroundTask> ByInput = All.ToDictionary(t => t.Input);

    /// <summary>Der Handgriff für dieses Stück, gleich womit, null: keiner.</summary>
    public static GroundTask? For(ushort lying) => ByInput.GetValueOrDefault(lying);

    /// <summary>Was sich mit dem Werkzeug in der Hand an diesem Stück machen lässt, null: nichts.</summary>
    public static GroundTask? Of(ItemStack held, ItemStack lying) => !lying.IsEmpty && For(lying.Id) is { } task && task.Suits(held) ? task : null;

    /// <summary>Was aus diesem einen Stück wird, das Wichtigste zuerst. Beim Fisch zählt seine Größe, und die Gräten bleiben übrig; beim Käse bleibt es das Tuch.</summary>
    public static ItemStack[] Make(GroundTask task, ItemStack piece) =>
        task.Grip == GroundGrip.Fillet ? [FishItems.Cut(piece.WithCount(1)), FishItems.Leftover(piece)] : task.Keeps ? [task.Output, piece.WithCount(1)] : [task.Output];

    /// <summary>
    /// Welches der Felder am Boden gemeint ist, wenn das Fadenkreuz im Block auf (<paramref name="x"/>, <paramref name="z"/>) zeigt: das im selben Viertel,
    /// sonst das nächste, an dem es etwas zu tun gibt. So geht die Arbeit von selbst beim nächsten Stück weiter. −1: keines.
    /// </summary>
    public static int Aim(IReadOnlyList<ItemStack> lying, ItemStack held, double x, double z)
    {
        int best = -1;
        double nearest = double.MaxValue;
        for (int i = 0; i < lying.Count && i < ContainerRules.GroundSlots; i++)
        {
            if (Of(held, lying[i]) is null) continue;
            var (cx, cz) = Center(lying, i);
            double far = (cx - x) * (cx - x) + (cz - z) * (cz - z);
            if (far < nearest) (best, nearest) = (i, far);
        }
        return best;
    }

    /// <summary>
    /// Mitte des Felds im Block: Haufen und was den Platz allein füllt, liegen in der Mitte, von lose Verstreutem das oberste an seiner Stelle, sonst hat jedes sein Viertel
    /// (<c>Models.EmitGoods</c>).
    /// </summary>
    private static (double X, double Z) Center(IReadOnlyList<ItemStack> lying, int slot) =>
        GroundPiles.HeapAt(lying) is { Shape: PileShape.Loose } && GroundHeaps.Place(lying[0].Id, lying[0].Count - 1) is var top ? (top.X / 16, top.Z / 16)
        : GroundPiles.IsHeap(lying) || GroundPiles.FillsBlock(lying, slot) ? (0.5, 0.5) : (slot % 2 == 0 ? 0.25 : 0.75, slot < 2 ? 0.25 : 0.75);

    /// <summary>Wo das Stück in diesem Feld liegt: Von dort kommen Klang und Splitter.</summary>
    public static Math.Vec3d Spot(Math.BlockPos pos, IReadOnlyList<ItemStack> lying, int slot)
    {
        var (x, z) = Center(lying, slot);
        double below = GroundPiles.HeapAt(lying) is { Shape: not PileShape.Loose } heap ? 0.9 * heap.Tall / GroundPiles.Stages * System.Math.Min(1, (lying[0].Count - 1.0) / heap.Size) : 0; // auf einem Haufen trifft man das oberste
        return new Math.Vec3d(pos.X + x, pos.Y + 0.12 + below, pos.Z + z);
    }

    /// <summary>Liegt es auf hartem Boden? Unter einem Haufen auf Haufen zählt, worauf der unterste liegt.</summary>
    public static bool OnFirmGround(IBlockAccess world, Math.BlockPos pos)
    {
        int y = pos.Y - 1;
        while (GroundPiles.Is(world.GetBlock(pos.X, y, pos.Z))) y--;
        return Sounds.Ground(world.GetBlock(pos.X, y, pos.Z)) is SoundGround.Stone or SoundGround.Metal;
    }

    // ---------------- Wie weit es ist ----------------

    /// <summary>Das Stück, an dem gerade gearbeitet wird: sein Feld, was es ist, wie viele Schläge es hat und wie viele es braucht.</summary>
    public readonly record struct Progress(int Slot, ushort Item, int Done, int Need)
    {
        /// <summary>So geht es hinter den vier Feldern an die Spieler (Anzeige der Ablage).</summary>
        public ItemStack Pack() => new(Item, Done, 0, Slot | Need << 4);

        public static Progress? Read(IReadOnlyList<ItemStack> shown) =>
            shown.Count > ContainerRules.GroundSlots && shown[ContainerRules.GroundSlots] is { IsEmpty: false } s ? new Progress(s.Extra & 15, s.Id, s.Count, s.Extra >> 4) : null;

        /// <summary>Gehört es noch zu dem, was da liegt?</summary>
        public bool Fits(IReadOnlyList<ItemStack> lying) => Slot < lying.Count && lying[Slot].Id == Item && !lying[Slot].IsEmpty;
    }

    // ---------------- Lexikon und Fertiger ----------------

    /// <summary>Wie das Nachschlagewerk die Handgriffe zeigt. Bei Klumpen steht wie überall die mittlere Güte für alle.</summary>
    public static IEnumerable<ProcessRecipe> Processes() => All.Where(t => !OreLumps.IsOtherGrade(t.Input)).Select(t => t.Held != 0
        ? new ProcessRecipe(ContainerKind.GroundStorage, t.Held, t.Output.Id, t.HeldCount, t.Output.Count, Needs: t.Input, Extra: t.Added, ExtraCount: t.AddedCount, Place: "Am Boden", Deed: t.Verb, Note: Note(t))
        : new ProcessRecipe(ContainerKind.GroundStorage, t.Input, t.Output.Id, OutputCount: t.Output.Count, Needs: BlockInfo.SimplestTool(t.Tool, 1)!.Id,
            Place: t.NeedsFirmGround ? "Auf hartem Boden" : "Am Boden", Deed: t.Verb, Note: Note(t)));

    private static string Note(GroundTask t)
    {
        string lay = t.Grip switch
        {
            GroundGrip.Crush => "Den Klumpen mit Umschalt und Rechtsklick auf Stein, Mauerwerk oder Metall legen, einen Hammer, Klöpfel oder Schlägel in die Hand nehmen und die rechte Maustaste halten. "
                                + "Auf Erde und Holz gibt er nur nach.",
            GroundGrip.Fillet => "Den Fisch mit Umschalt und Rechtsklick auf den Boden oder einen Tisch legen, das Messer in die Hand nehmen und die rechte Maustaste halten. Große geben mehr. Auch auf dem Brotbrett.",
            GroundGrip.Slice => "Den Laib mit Umschalt und Rechtsklick auf den Boden oder einen Tisch legen, das Messer in die Hand nehmen und die rechte Maustaste halten.",
            GroundGrip.Wring => $"Das Leinen mit Umschalt und Rechtsklick auf den Boden oder einen Tisch legen, {t.HeldCount} Quark in die Hand nehmen und die rechte Maustaste halten, bis die Molke heraus ist. "
                                + "Das Salz kommt aus dem Gepäck dazu, das Leinen bleibt dir.",
            _ => "Die Haut mit Umschalt und Rechtsklick auf den Boden legen, das Messer in die Hand nehmen und die rechte Maustaste halten, bis Haare und Fett ab sind.",
        };
        return lay;
    }

    /// <summary>Fertiger nehmen dem Spieler diese Handarbeit ab, mit dem passenden Werkzeug aus dem Lager (<see cref="CraftBook"/>).</summary>
    public static IEnumerable<CraftRecipe> CrafterRecipes() =>
        All.Select(t => t.Held != 0
            ? new CraftRecipe(new Recipe(t.Recipe, t.Output, [t.Held, t.Input, t.Added]) { Amounts = [t.HeldCount, 1, t.AddedCount] }, t.Output.Id,
                [new CraftNeed(0, t.HeldCount, t.Held, [t.Held]), new CraftNeed(1, 1, t.Input, [t.Input]), new CraftNeed(2, t.AddedCount, t.Added, [t.Added])]) { Back = t.Keeps ? t.Input : (ushort)0 }
            : new CraftRecipe(new Recipe(t.Recipe, t.Output, [t.Input], t.Tool), t.Output.Id, [new CraftNeed(0, 1, t.Input, [t.Input])]));
}
