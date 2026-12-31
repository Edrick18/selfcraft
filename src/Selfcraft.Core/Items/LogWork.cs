using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Einen Stamm dort bearbeiten, wo er liegt oder steht (Wunsch des Nutzers): Das Beil spaltet Scheit für Scheit ab, die Säge schneidet Brett für Brett, das
/// Messer schält die Rinde. Der Stamm selbst zeigt, wie weit er ist (<see cref="LaidLogs.Rest"/>). Wer aufhört, lässt den Rest liegen.
/// </summary>
public static class LogWork
{
    /// <summary>
    /// Ein Handgriff am Stamm: gesägt oder gespalten, was dabei herauskommt und wie viele Stück ein ganzer Stamm hergibt (ein Teiler von
    /// <see cref="LaidLogs.Parts"/>).
    /// </summary>
    public readonly record struct Cut(bool Sawn, ushort Product, int PerLog)
    {
        /// <summary>So viele Zwölftel des Stamms stecken in einem Stück.</summary>
        public int Share => LaidLogs.Parts / PerLog;
    }

    /// <summary>Scheite aus einem Stamm. Kapok, Purpurherz und Ebenholz sind schwer zu spalten und geben eins weniger.</summary>
    public static int Firewood(ushort log) => (LaidLogs.IsPeeled(log) ? LaidLogs.LogOf(log) : log) is BlockIds.KapokLog or BlockIds.PurpleheartLog or BlockIds.EbonyLog ? 3 : 4;

    /// <summary>Was die Scheite aus diesem Stamm sind: Ein abgestorbener Baum gibt trockenes Feuerholz.</summary>
    public static ushort FirewoodOf(ushort log) => log == DeadWood.DryLog ? DeadWoodItems.DryFirewood : ItemIds.Firewood;

    /// <summary>Was sich mit dem Stück in der Hand aus diesem Stamm (Gegenstand) machen lässt, null: nichts. Kurbel- und Kettensäge sägen, auch wenn sie als Beile zählen.</summary>
    public static Cut? Of(ItemStack held, ushort log) =>
        Boards.IsSaw(held) ? Boards.OfLog(log) is > 0 and var board ? new Cut(true, board, Boards.PerLog) : null
        : ItemRegistry.Tool(held)?.Kind == ToolKind.Axe ? new Cut(false, FirewoodOf(log), Firewood(log)) : null;

    /// <summary>
    /// Sekunden von Hieb zu Hieb oder Brett zu Brett: mit dem Steinbeil gut zwei Sekunden für einen Stamm, mit der Kupfersäge gut vier, mit besserem Werkzeug schneller.
    /// </summary>
    public static double Pause(ToolInfo tool) => Boards.IsSaw(tool)
        ? System.Math.Clamp(0.36 * System.Math.Pow(4 / System.Math.Max(0.5, tool.Speed), 0.8), 0.1, 0.6) // 4: die Kupfersäge
        : System.Math.Clamp(0.58 * System.Math.Pow(2.8 / System.Math.Max(0.5, tool.Speed), 0.75), 0.18, 0.9);

    // ---------------- Schälen ----------------

    /// <summary>So lange schält man einen Stamm, in Sekunden, mit jedem Messer.</summary>
    public const double PeelSeconds = 3;

    public const double PeelPause = PeelSeconds / LaidLogs.PeelStrokes;

    /// <summary>
    /// Lässt sich dieser Stamm (Block und Form) mit dem Stück in der Hand schälen? Jeder mit Rinde, je Stamm einmal und nicht, wenn schon gehackt oder gesägt
    /// wurde; Rinde zum Gerben geben nur Eiche und Akazie (<see cref="LaidLogs.HasBark"/>). Ob er frei genug liegt, sagt <see cref="LogAt"/>.
    /// </summary>
    public static bool Peels(ItemStack held, ushort block, byte[]? shape) => ItemRegistry.Tool(held)?.Kind == ToolKind.Knife && !ShroomLogs.Is(block) && Start(block) is > 0 and var worked
        && !LaidLogs.IsPeeled(worked) && LaidLogs.Peeled(LaidLogs.LogOf(worked)) != 0 && (!LaidLogs.IsWorked(block) || LaidLogs.PeelStage(shape) > 0);

    /// <summary>
    /// Welcher Stamm (Gegenstand) sich hier zerlegen lässt, 0: keiner. Über ihm muss frei sein, und ein aufrechter Stamm neben oder auf einem anderen gehört zu
    /// einem Bauwerk: Das Beil in der Hand soll kein Holzhaus zerlegen. Gewachsene Bäume werden gefällt, nicht gespalten.
    /// </summary>
    public static ushort LogAt(IBlockAccess world, BlockPos pos)
    {
        ushort id = world.GetBlock(pos.X, pos.Y, pos.Z);
        ushort log = LaidLogs.ItemOf(Start(id));
        if (log == 0 || LaidLogs.IsCut(id)) return 0;
        if (!BlockRegistry.Get(world.GetBlock(pos.X, pos.Y + 1, pos.Z)).Replaceable) return 0;
        if (LaidLogs.IsWorked(id) || LaidLogs.Lies(id) || BlockIds.IsFallenLog(id) || DeadWood.IsFallen(id) || ShroomLogs.Is(id)) return log;
        foreach (var (x, y, z) in ((int, int, int)[])[(0, -1, 0), (1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1)])
            if (Trees.IsAnyLog(world.GetBlock(pos.X + x, pos.Y + y, pos.Z + z)) && !LaidLogs.IsWorked(world.GetBlock(pos.X + x, pos.Y + y, pos.Z + z))) return 0;
        return log;
    }

    /// <summary>
    /// Der Stamm wird bei der Arbeit schmaler und weicht unter dem Fadenkreuz weg. Wer die Taste hält und weiter durch seinen Platz schaut, arbeitet trotzdem an
    /// ihm weiter: Dann zählt <paramref name="log"/> statt <paramref name="hit"/>, außer es steht etwas davor.
    /// </summary>
    public static RayHit? Keep(Vec3d eye, Vec3d look, BlockPos log, double reach, RayHit? hit)
    {
        if (hit?.Block == log || Client.GameClient.RayBox(eye, look, new Vec3d(log.X, log.Y, log.Z), new Vec3d(log.X + 1, log.Y + 1, log.Z + 1)) is not { } far || far > reach) return hit;
        return hit is { } other && other.Distance < far - 1e-6 ? hit : new RayHit(log, 0, 1, 0, far);
    }

    /// <summary>
    /// Der angefangene Stamm, der aus diesem Block wird, sobald das erste Stück ab ist; 0 für alles, was sich nicht zerlegen lässt. Umgestürzte Stämme aus dem
    /// Wald liegen schon.
    /// </summary>
    public static ushort Start(ushort id)
    {
        if (BlockIds.IsFallenLog(id))
        {
            ushort drop = WildWood.Look((id - BlockIds.FallenLog0) / 4).Drop;
            return LaidLogs.CanLay(drop) ? LaidLogs.Worked(LaidLogs.Laid(drop, (id - BlockIds.FallenLog0) % 2 == 1 ? LaidLogs.AlongZ : LaidLogs.AlongX)) : (ushort)0;
        }
        if (DeadWood.IsFallen(id)) return (ushort)(DeadWood.DryRest + ((id - DeadWood.Fallen0) % 2 == 1 ? LaidLogs.AlongZ : LaidLogs.AlongX));
        if (ShroomLogs.Is(id)) id = ShroomLogs.Whole(id); // Kerben hindern Beil und Säge nicht
        return LaidLogs.Is(id) || LaidLogs.IsWorked(id) || Trees.IsPlacedLog(id) ? LaidLogs.Worked(id) : (ushort)0;
    }

    /// <summary>
    /// Ein Hieb oder Schnitt an einem Stamm, in dem noch <paramref name="left"/> Zwölftel stecken: was abfällt und was übrig bleibt. Reicht der Rest für kein
    /// ganzes Stück mehr (angesägt und dann gespalten), fällt er als Bretter mit ab, statt verloren zu gehen.
    /// </summary>
    public static (int Left, ItemStack[] Drops) Strike(Cut cut, ushort log, int left)
    {
        int after = left - cut.Share;
        if (after >= cut.Share) return (after, [new ItemStack(cut.Product, 1)]);
        return (0, [.. Split(cut, log, left)]);
    }

    /// <summary>
    /// Was der Rest eines Stamms hergibt, wenn man ihn abbaut, statt ihn fertig zu zerlegen: so viele Scheite oder Bretter, wie noch in ihm stecken. Ein halb
    /// geschälter ist noch ein ganzer Stamm.
    /// </summary>
    public static IEnumerable<ItemStack> Rest(ushort worked, byte[]? shape)
    {
        ushort log = LaidLogs.LogOf(worked);
        if (LaidLogs.PeelStage(shape) > 0) return [new ItemStack(log, 1)];
        if (shape is not null && LaidLogs.IsSawn(shape, LaidLogs.AxisOf(worked)) && Boards.OfLog(log) is > 0 and var board) return [new ItemStack(board, LaidLogs.Left(shape))];
        return Split(new Cut(false, FirewoodOf(log), Firewood(log)), log, LaidLogs.Left(shape));
    }

    private static IEnumerable<ItemStack> Split(Cut cut, ushort log, int left)
    {
        if (left >= cut.Share) yield return new ItemStack(cut.Product, left / cut.Share);
        if (left % cut.Share is > 0 and var thin && Boards.OfLog(log) is > 0 and var board) yield return new ItemStack(board, thin);
    }

    /// <summary>Steht dieses Verfahren auch für diesen Stamm? Das Feuerholz zeigt das Nachschlagewerk nur einmal je Ausbeute.</summary>
    public static bool Means(ProcessRecipe p, ushort log) => p.Output == ItemIds.Firewood && (Trees.IsLog(log) || LaidLogs.IsPeeled(log)) && Trees.PlanksOf(log) != 0
        && p.Input == (Firewood(log) == Firewood(BlockIds.Log) ? BlockIds.Log : BlockIds.KapokLog);

    /// <summary>Taugt dieses Werkzeug für einen Handgriff am Boden oder am Stamm? Das Verfahren nennt nur das einfachste seiner Art. Sägen hacken nicht.</summary>
    public static bool WorksWith(ProcessRecipe p, ushort tool) => p.Place.Length > 0 && ItemRegistry.Tool(tool) is { } held && ItemRegistry.Tool(p.Needs) is { } simplest
        && Recipes.Serves(held, simplest.Kind) && Boards.IsSaw(held) == Boards.IsSaw(simplest);

    /// <summary>Wie das Nachschlagewerk die Handgriffe zeigt: Feuerholz einmal je Ausbeute, Bretter je Holz, Rinde.</summary>
    public static IEnumerable<ProcessRecipe> Processes()
    {
        foreach (ushort log in (ushort[])[BlockIds.Log, BlockIds.KapokLog])
            yield return new ProcessRecipe(ContainerKind.GroundStorage, log, ItemIds.Firewood, OutputCount: Firewood(log), Needs: ItemIds.StoneAxe, Place: "Am Stamm", Deed: "spalten",
                Note: "Den Stamm hinlegen (mit Umschalt liegt er längs), das Beil in die Hand nehmen und die rechte Maustaste halten: Jeder Hieb gibt ein Scheit. "
                      + (log == BlockIds.Log ? "Das geht mit fast allen Hölzern." : "Kapok, Purpurherz und Ebenholz geben eins weniger."));
        yield return new ProcessRecipe(ContainerKind.GroundStorage, DeadWood.DryLog, DeadWoodItems.DryFirewood, OutputCount: DeadWoodItems.FirewoodPerLog, Needs: ItemIds.StoneAxe, Place: "Am Stamm", Deed: "spalten",
            Note: "Den Stamm hinlegen (mit Umschalt liegt er längs), das Beil in die Hand nehmen und die rechte Maustaste halten: Jeder Hieb gibt ein Scheit.");
        yield return new ProcessRecipe(ContainerKind.GroundStorage, DeadWood.DryLog, Boards.OfLog(DeadWood.DryLog), OutputCount: Boards.PerLog, Needs: Boards.SawOf(Metal.Copper), Place: "Am Stamm", Deed: "sägen",
            Note: "Den Stamm hinlegen (mit Umschalt liegt er längs), eine Säge in die Hand nehmen und die rechte Maustaste halten: Sie schneidet ein Brett nach dem anderen ab.");
        foreach (var wood in Sawable())
            yield return new ProcessRecipe(ContainerKind.GroundStorage, wood.Key, Boards.OfLog(wood.Key), OutputCount: Boards.PerLog, Needs: Boards.SawOf(Metal.Copper), Place: "Am Stamm", Deed: "sägen",
                Note: "Den Stamm hinlegen (mit Umschalt liegt er längs), eine Säge in die Hand nehmen und die rechte Maustaste halten: Sie schneidet ein Brett nach dem anderen ab.");
        foreach (ushort log in (ushort[])[BlockIds.Log, BlockIds.AcaciaLog])
            yield return new ProcessRecipe(ContainerKind.GroundStorage, log, ItemIds.OakBark, OutputCount: Tanning.BarkPerLog, Needs: ItemIds.FlintKnife, Place: "Am Stamm", Deed: "schälen",
                Note: "Den Stamm hinlegen (mit Umschalt liegt er längs), das Messer in die Hand nehmen und die rechte Maustaste halten. Der geschälte Stamm bleibt liegen und gibt noch genauso viel Feuerholz oder Bretter.");
        foreach (ushort bare in LaidLogs.PeeledItems.Skip(LaidLogs.BarkedCount)) // die übrigen Hölzer: geschält, ohne Rinde
            yield return new ProcessRecipe(ContainerKind.GroundStorage, LaidLogs.LogOf(bare), bare, OutputCount: 1, Needs: ItemIds.FlintKnife, Place: "Am Stamm", Deed: "schälen",
                Note: "Den Stamm hinlegen (mit Umschalt liegt er längs), das Messer in die Hand nehmen und die rechte Maustaste halten. Rinde zum Gerben gibt dieses Holz nicht; abgebaut kommt der geschälte Stamm zurück.");
    }

    /// <summary>Alle Stämme, die Bretter geben, nach Holz: der gewachsene und dazu der geschälte.</summary>
    private static IEnumerable<IGrouping<ushort, ushort>> Sawable() =>
        Recipes.Variants(Recipes.AnyLog, false).Distinct().Where(l => Boards.OfLog(l) != 0).GroupBy(l => LaidLogs.IsPeeled(l) ? LaidLogs.LogOf(l) : l);

    /// <summary>Rezeptnummern der Fertiger fürs Sägen, je Holz eine (3501–3512).</summary>
    public const int SawRecipe = 3501;

    /// <summary>
    /// Fertiger nehmen dem Spieler die Handarbeit ab: Mit einem Beil aus dem Lager spalten sie Stämme so, wie er es am Boden täte, mit einer Säge schneiden
    /// sie Bretter (<see cref="CraftBook"/>). Im Raster gibt es beides nicht mehr, die Nummern 91 und 18 bleiben vergeben.
    /// </summary>
    public static IEnumerable<CraftRecipe> CrafterRecipes() => Recipes.Variants(Recipes.AnyLog, false).Distinct().GroupBy(Firewood).OrderByDescending(g => g.Key)
        .Select(g => new CraftRecipe(new Recipe(91, new ItemStack(ItemIds.Firewood, g.Key), [Recipes.AnyLog], ToolKind.Axe), ItemIds.Firewood, [new CraftNeed(0, 1, Recipes.AnyLog, [.. g])]))
        .Concat(Sawable().Select(w => (Log: w.Key, Board: Boards.OfLog(w.Key), All: w.ToArray())).Select(w =>
            new CraftRecipe(new Recipe(SawRecipe + Boards.WoodOf(w.Board), new ItemStack(w.Board, Boards.PerLog), [w.Log], ToolKind.Saw), w.Board, [new CraftNeed(0, 1, w.Log, w.All)])))
        .Append(OfDryLog(0, DeadWoodItems.DryFirewood, DeadWoodItems.FirewoodPerLog, ToolKind.Axe)).Append(OfDryLog(1, Boards.OfLog(DeadWood.DryLog), Boards.PerLog, ToolKind.Saw));

    private static CraftRecipe OfDryLog(int n, ushort made, int count, ToolKind tool) =>
        new(new Recipe(DeadWoodItems.FirstRecipe + n, new ItemStack(made, count), [DeadWood.DryLog], tool), made, [new CraftNeed(0, 1, DeadWood.DryLog, [DeadWood.DryLog])]);
}
