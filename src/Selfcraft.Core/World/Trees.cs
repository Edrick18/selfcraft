using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Baumarten. Vintage Story hat 15; seit Vintage-Treue 6, Teil 4 Eiche, Birke, Kiefer, seit Vintage-Treue 7, Teil 1 dazu Ahorn,
/// Lärche, Walnuss und Akazie. Neue Arten hinten anhängen (die Nummer steht nirgends gespeichert, aber in Tests und Probelauf).
/// </summary>
public enum TreeKind : byte
{
    Oak,
    Birch,
    Pine,
    Maple,
    Larch,
    Walnut,
    Acacia,
    // Vintage-Treue 8, Teil 1
    BaldCypress,
    MedCypress,
    Redwood,
    Kapok,
    Ebony,
    Purpleheart,
    CrimsonKing,
    GreenBamboo,
    BrownBamboo,
}

/// <summary>
/// Eine Baumart: gewachsener Stamm, gesetzter Stamm (gehört zu keinem Baum; 0 = keiner), Laub, Klima nach Vintage Story (Jahresmittel
/// in °C), Gewicht unter den passenden Arten (vorläufig), Regen (0–255 wie im Wiki), Bretter aus dem Stamm (0 = keine). Wie sie wächst, steht
/// in ihren Genen (<see cref="TreeGenes"/>).
/// </summary>
public sealed record TreeDef(TreeKind Kind, string Name, ushort Log, ushort Placed, ushort Leaves, double Min, double Max, double Weight,
    double RainMin, double RainMax, ushort Planks);

/// <summary>
/// Bäume wie in Vintage Story (Vintage-Treue 2): Laub direkt am Stamm und über der Spitze ist verzweigt (gibt Stöcke).
/// Wer einen gewachsenen Stamm abbaut, fällt den Baum ab dort (<see cref="Find"/>); die Abbauzeit wächst mit
/// der Größe (<see cref="Resistance"/>). Gesetzte Stämme gehören zu keinem Baum. Die Arten verteilt das Klima (<see cref="KindFor"/>).
/// </summary>
public static partial class Trees
{
    /// <summary>
    /// Alle Arten in der Reihenfolge von <see cref="TreeKind"/>. Klima aus dem Vintage-Story-Wiki (Tree, 1.20.7, Tabelle „Worldgen
    /// regional conditions“; Regen 0–255, bei mehreren Spielarten der Bereich aller, die zur Temperatur passen): Eiche 2 bis 22 °C und
    /// Regen 95–170, Birke −15 bis 16 und 30–255 (Zwerg- bis Silberbirke), Kiefer −18 bis 15 und 50–150 (Berg- bis Weißkiefer und Tanne),
    /// Ahorn 3 bis 23 und 110–190 (Spitzahorn), Lärche −17 bis −3 und 100–255, Walnuss 6 bis 22 und 95–170, Akazie 22 bis 40 und 60–140
    /// (mit „Prickly Moses“). Vintage-Treue 8, Teil 1: Sumpfzypresse 15 bis 24 und 180–255, Mittelmeerzypresse 8 bis 22 und 30–90,
    /// Mammutbaum 14 bis 18 und 180–255, Kapok 27 bis 40 und 185–255, Ebenholz 28 bis 40 und 100–140, Purpurherz 27 bis 40 und 185–255,
    /// Crimson-King-Ahorn 8 bis 9 und 110–130, grüner Bambus 34 bis 40 und 170–235, brauner Bambus 25 bis 35 und 170–235.
    /// Fruchtbarkeit, Bewaldung und Höhe aus derselben Tabelle prüft Selfcraft nicht; Gewichte vorläufig.
    /// </summary>
    public static IReadOnlyList<TreeDef> All { get; } =
    [
        new(TreeKind.Oak, "Eiche", BlockIds.Log, BlockIds.LogPlaced, BlockIds.Leaves, 2, 22, 2, 95, 170, BlockIds.Planks),
        new(TreeKind.Birch, "Birke", BlockIds.BirchLog, BlockIds.BirchLogPlaced, BlockIds.BirchLeaves, -15, 16, 1, 30, 255, BlockIds.BirchPlanks),
        new(TreeKind.Pine, "Kiefer", BlockIds.PineLog, BlockIds.PineLogPlaced, BlockIds.PineLeaves, -18, 15, 1.5, 50, 150, BlockIds.PinePlanks),
        new(TreeKind.Maple, "Ahorn", BlockIds.MapleLog, BlockIds.MapleLogPlaced, BlockIds.MapleLeaves, 3, 23, 1, 110, 190, BlockIds.MaplePlanks),
        new(TreeKind.Larch, "Lärche", BlockIds.LarchLog, BlockIds.LarchLogPlaced, BlockIds.LarchLeaves, -17, -3, 1.5, 100, 255, BlockIds.LarchPlanks),
        new(TreeKind.Walnut, "Walnuss", BlockIds.WalnutLog, BlockIds.WalnutLogPlaced, BlockIds.WalnutLeaves, 6, 22, 0.5, 95, 170, BlockIds.WalnutPlanks),
        new(TreeKind.Acacia, "Akazie", BlockIds.AcaciaLog, BlockIds.AcaciaLogPlaced, BlockIds.AcaciaLeaves, 22, 40, 2, 60, 140, BlockIds.AcaciaPlanks),
        new(TreeKind.BaldCypress, "Sumpfzypresse", BlockIds.BaldCypressLog, BlockIds.BaldCypressLogPlaced, BlockIds.BaldCypressLeaves, 15, 24, 1.5,
            180, 255, BlockIds.BaldCypressPlanks),
        new(TreeKind.MedCypress, "Mittelmeerzypresse", BlockIds.MedCypressLog, 0, BlockIds.MedCypressLeaves, 8, 22, 1, 30, 90, 0),
        new(TreeKind.Redwood, "Mammutbaum", BlockIds.RedwoodLog, BlockIds.RedwoodLogPlaced, BlockIds.RedwoodLeaves, 14, 18, 1.5, 180, 255,
            BlockIds.RedwoodPlanks),
        new(TreeKind.Kapok, "Kapok", BlockIds.KapokLog, BlockIds.KapokLogPlaced, BlockIds.KapokLeaves, 27, 40, 2, 185, 255, BlockIds.KapokPlanks),
        new(TreeKind.Ebony, "Ebenholz", BlockIds.EbonyLog, BlockIds.EbonyLogPlaced, BlockIds.EbonyLeaves, 28, 40, 1, 100, 140, BlockIds.EbonyPlanks),
        new(TreeKind.Purpleheart, "Purpurherz", BlockIds.PurpleheartLog, BlockIds.PurpleheartLogPlaced, BlockIds.PurpleheartLeaves, 27, 40, 1.5,
            185, 255, BlockIds.PurpleheartPlanks),
        // Wiki: wie der Ahorn mit karminrotem Laub; der Stamm gibt Ahornholz
        new(TreeKind.CrimsonKing, "Crimson-King-Ahorn", BlockIds.MapleLog, BlockIds.MapleLogPlaced, BlockIds.CrimsonKingLeaves, 8, 9, 1, 110, 130,
            BlockIds.MaplePlanks),
        // Wiki: Bambus ist eine Sonderform ohne Stamm; das Rohr gibt Bambusstangen, aus vier Stangen wird gestapelter Bambus
        new(TreeKind.GreenBamboo, "Grüner Bambus", BlockIds.GreenBamboo, 0, BlockIds.GreenBambooLeaves, 34, 40, 1, 170, 235, 0),
        new(TreeKind.BrownBamboo, "Brauner Bambus", BlockIds.BrownBamboo, 0, BlockIds.BrownBambooLeaves, 25, 35, 1, 170, 235, 0),
    ];

    public static TreeDef Def(TreeKind k) => All[(int)k];

    // Nachschlagetabelle je Blockkennung (Laubzerfall und Welterzeugung fragen oft): 1 Stamm, 2 gesetzter Stamm, 3 Laub
    private static readonly byte[] Roles = BuildRoles();

    private static byte[] BuildRoles()
    {
        var roles = new byte[ushort.MaxValue + 1];
        foreach (var d in All)
        {
            roles[d.Log] = 1;
            if (d.Placed != 0) roles[d.Placed] = 2;
            roles[d.Leaves] = roles[Nature.Branchy(d.Kind)] = 3;
        }
        for (ushort id = LaidLogs.From; id < LaidLogs.End; id++)
            if (!LaidLogs.IsCut(id)) roles[id] = 2; // auch liegend und angefangen gehört er zu keinem Baum
        for (ushort id = LaidLogs.PlainFrom; id < LaidLogs.PlainEnd; id++) roles[id] = 2;
        for (int k = 0; k < LaidLogs.Blocks.Length; k++) roles[BlockIds.NotchedLog0 + k] = 2; // ebenso mit Kerben für Pilzbrut
        for (ushort id = DeadWood.First; id < DeadWood.End; id++) roles[id] = DeadWood.Stands(id) ? (byte)1 : DeadWood.IsDry(id) ? (byte)2 : (byte)0; // abgestorbene Bäume und ihr trockenes Holz
        roles[BlockIds.ResinLog] = roles[BlockIds.ResinLogPicked] = roles[MoreWoods.AcaciaResin] = roles[MoreWoods.AcaciaResinPicked] = 1; // Kiefer und Akazie mit Harz
        return roles;
    }

    /// <summary>Art eines Stamms (gewachsen oder gesetzt) oder Laubs, sonst null.</summary>
    public static TreeDef? DefOf(ushort id)
    {
        if (WildStuffs.IsResinLog(id)) return Def(WildStuffs.PlainLog(id) == BlockIds.PineLog ? TreeKind.Pine : TreeKind.Acacia);
        if (DeadWood.Is(id)) return DeadWood.DefOf(id);
        if (ShroomLogs.Is(id)) id = ShroomLogs.Whole(id);
        if (LaidLogs.LogOf(id) is > 0 and var laid) return DefOf(laid); // liegende und angefangene Stämme
        id = Nature.PlainLeaves(id);
        return id == 0 ? null : All.FirstOrDefault(d => d.Log == id || d.Placed == id || d.Leaves == id);
    }

    /// <summary>Bretter aus diesem Stamm (gewachsen oder gesetzt), 0 wenn er keine gibt.</summary>
    public static ushort PlanksOf(ushort log) => IsAnyLog(log) ? DefOf(log)?.Planks ?? 0 : (ushort)0;

    /// <summary>Bretter irgendeiner Holzart (gestapelter Bambus zählt nicht, vorläufig).</summary>
    public static bool IsPlanks(ushort id) => id == BlockIds.Planks || id >= BlockIds.BirchPlanks && id <= BlockIds.PurpleheartPlanks;

    /// <summary>Alle Bretter (Eiche zuerst).</summary>
    public static IEnumerable<ushort> AllPlanks => [BlockIds.Planks, .. Enumerable.Range(BlockIds.BirchPlanks, 11).Select(i => (ushort)i)];

    /// <summary>Was ein gewachsener Stamm beim Fällen gibt (sein Gegenstand: Stamm, Feuerholz oder Bambusstangen).</summary>
    public static ushort Drop(ushort log) => BlockRegistry.Get(log).Drop;

    public static bool IsLeaves(ushort id) => Roles[id] == 3;

    /// <summary>Gewachsener Stamm (gehört zu einem Baum).</summary>
    public static bool IsLog(ushort id) => Roles[id] == 1;

    /// <summary>Gesetzter Stamm, aufrecht oder liegend (gehört zu keinem Baum).</summary>
    public static bool IsPlacedLog(ushort id) => Roles[id] == 2;

    /// <summary>Irgendein Stamm, gewachsen oder gesetzt (Holz in der Nähe hält Laub).</summary>
    public static bool IsAnyLog(ushort id) => IsLog(id) || IsPlacedLog(id);

    /// <summary>Was aus einem gewachsenen Stamm wird, wenn man ihn als Gegenstand wieder setzt.</summary>
    public static ushort Placed(ushort log) => All.FirstOrDefault(d => d.Log == log) is { Placed: not 0 } d ? d.Placed : log;

    public static ushort LogOf(TreeKind k) => Def(k).Log;

    public static string Name(TreeKind k) => Def(k).Name;

    /// <summary>Klima der Art (Jahresmittel) und ihr Gewicht unter den passenden Arten.</summary>
    public static (double Min, double Max, double Weight) Range(TreeKind k) => (Def(k).Min, Def(k).Max, Def(k).Weight);

    /// <summary>
    /// Welche Art bei diesem Jahresmittel und Regen (0–255) wächst: unter den passenden Arten nach Gewicht, <paramref name="r"/> in [0, 1).
    /// Passt bei diesem Regen keine, zählt nur die Temperatur (Vintage Story: dort wächst kein Baum; vorläufig, damit der Wald bleibt).
    /// Passt auch dann keine (unter −18 °C), wächst die Kiefer.
    /// </summary>
    public static TreeKind KindFor(double meanTemperature, double rain, double r)
    {
        bool Fits(TreeDef d, bool withRain) =>
            meanTemperature >= d.Min && meanTemperature <= d.Max && (!withRain || rain >= d.RainMin && rain <= d.RainMax);
        foreach (bool withRain in new[] { true, false })
        {
            double total = All.Where(d => Fits(d, withRain)).Sum(d => d.Weight);
            if (total <= 0) continue;
            double pick = r * total;
            foreach (var d in All)
            {
                if (!Fits(d, withRain)) continue;
                if (pick < d.Weight) return d.Kind;
                pick -= d.Weight;
            }
            return All.Last(d => Fits(d, withRain)).Kind;
        }
        return meanTemperature > 0 ? TreeKind.Acacia : TreeKind.Pine;
    }

    // Gene in Trees.Genes.cs, daraus gebaute Bäume in Trees.Shapes.cs und Trees.Builder.cs, was beim Fällen fällt, in Trees.Felling.cs

    /// <summary>Vintage Story „treeResistance“: max(1, √(Summe / 1,45)); Laub 1, verzweigtes Laub 2, Stamm 5.</summary>
    public static double Resistance(IBlockAccess world, IReadOnlyList<BlockPos> tree)
    {
        double sum = 0;
        foreach (var p in tree)
        {
            ushort id = G(world, p);
            sum += IsLog(id) ? 5 : Nature.IsBranchy(id) ? 2 : 1;
        }
        return System.Math.Max(1, System.Math.Sqrt(sum / 1.45));
    }

    /// <summary>Was dort steht; ein Stamm mit Harz zählt als gewöhnlicher Stamm seiner Art.</summary>
    private static ushort G(IBlockAccess w, BlockPos p) => WildStuffs.PlainLog(w.GetBlock(p.X, p.Y, p.Z));

    /// <summary>
    /// Fällt der Baum, wenn dieser Block mit diesem Werkzeug abgebaut wird? Jeder gewachsene Stamm, auch von Hand (dann ohne Holz), damit
    /// nie ein halber Baum in der Luft hängt. Nur Handbeil und Handsäge nehmen einen einzelnen Stamm heraus.
    /// </summary>
    public static bool Fells(ushort block, ToolInfo? tool) => IsLog(block) && tool is not ({ Form: ToolForm.Hatchet } or { Kind: ToolKind.Saw });
}
