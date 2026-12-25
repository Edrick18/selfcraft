using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

/// <summary>
/// Fertigungsgüte: wie genau ein Teil gearbeitet ist und was es dafür mindestens braucht. Die Zahl steht im Lexikon und wird verglichen: höher ist besser.
/// </summary>
public enum MachiningGrade : byte
{
    None = 0,
    Anvil = 1,  // Amboss
    Hand = 2,   // Waffenbank und alles andere von Hand
    Shaft = 3,  // Drehbank und Hülsenpresse an der Welle
    Mill = 4,   // Fräsmaschine
    Center = 5, // Fertigungszentrum
}

/// <summary>Wie das Werkstück bearbeitet wird. Ein Rezept nennt alle Arten, auf die es geht; eine davon genügt.</summary>
[Flags]
public enum MachiningOp : byte
{
    None = 0,
    Turn = 1,  // drehen: das Werkstück dreht sich, der Meißel steht
    Mill = 2,  // fräsen: der Fräser dreht sich, das Werkstück liegt fest
    Press = 4, // pressen: Blech zwischen Stempel und Matrize
}

/// <summary>Die Werkzeugmaschinen. Die Zahl steht nirgends im Spielstand.</summary>
public enum MachineTool : byte { Lathe, CasePress, MillingMachine, MachiningCenter }

/// <summary>Was eine Maschine kann.</summary>
public sealed record MachineToolInfo(MachineTool Tool, string Name, MachiningGrade Grade, MachiningOp Ops);

/// <summary>
/// Ein Bearbeitungsrezept, das Programm einer Werkzeugmaschine: aus einem Rohling (und Zutaten) wird ein Teil.
/// </summary>
/// <param name="Id">
/// Steht als gewähltes Programm im Spielstand: nie umnummerieren, neue nur mit neuer Nummer. 1–99 gehören den Maschinen selbst
/// (<see cref="MachiningItems.Jobs"/>), 100–199 den Fernwaffen (<see cref="GunMachining.Jobs"/>).
/// </param>
/// <param name="Name">Kurz, wie es am Programmschild steht („Schrauben“).</param>
/// <param name="Ops">Auf diese Arten geht es, eine davon genügt.</param>
/// <param name="Grade">Mindestens so genau muss die Maschine sein.</param>
/// <param name="Seconds">Dauer bei gerade genügender Güte und voller Kraft; bessere Maschinen sind schneller (<see cref="Machining.Seconds"/>).</param>
/// <param name="Blank">Der Rohling; auch eine Zutat mit Auswahl wie <see cref="Recipes.AnyLog"/>.</param>
public sealed record MachiningJob(int Id, string Name, MachiningOp Ops, MachiningGrade Grade, double Seconds, ushort Blank, ushort Output)
{
    /// <summary>So viele Rohlinge gehen hinein, so viele Teile kommen heraus.</summary>
    public int BlankCount { get; init; } = 1;
    public int Count { get; init; } = 1;

    /// <summary>Was sonst noch hineingeht, höchstens <see cref="Machining.MaxParts"/> verschiedene.</summary>
    public (ushort Item, int Count)[] Parts { get; init; } = [];

    /// <summary>Späne bei gerade genügender Güte (Stück, 20 geben wieder einen Barren). Aus Holz fallen keine.</summary>
    public int Swarf { get; init; } = 2;

    /// <summary>
    /// Wie das fertige Stück in der Maschine aussieht: gleich lange Abschnitte von links nach rechts, je Abschnitt der Anteil, der vom Rohling
    /// stehen bleibt (0–1). An der Drehbank ist das der Durchmesser, an der Fräsmaschine die Höhe, in der Presse zählt nur der erste (die Weite des Bechers).
    /// </summary>
    public float[] Profile { get; init; } = [0.6f];
}

/// <summary>
/// Werkzeugmaschinen: Was man bauen kann, hängt an der Genauigkeit der Maschine. Jedes Teil nennt seine Güte (<see cref="MachiningGrade"/>) und die Art
/// der Bearbeitung; jede Maschine, die mindestens so genau ist und die Art beherrscht, macht es. Je Stufe über der verlangten geht es schneller und
/// mit weniger Verlust. Die Gegenstände stehen in <see cref="MachiningItems"/>. Alle Zahlen sind vorläufig (Claude).
/// </summary>
public static class Machining
{
    /// <summary>
    /// Alle Bearbeitungsrezepte. Eine neue Gruppe hängt ihre Liste hier an, wie bei <see cref="Recipes.All"/>; auf der Maschine, im Fenster, im
    /// Nachschlagewerk und bei Trichter und Greifer steht sie damit von allein.
    /// </summary>
    public static IReadOnlyList<MachiningJob> All => field ??= Check(
    [
        .. MachiningItems.Jobs(),
        .. GunMachining.Jobs(),
    ]);

    /// <summary>So viele verschiedene Zutaten nimmt ein Rezept neben dem Rohling.</summary>
    public const int MaxParts = 3;

    public static readonly MachineToolInfo[] Tools =
    [
        new(MachineTool.Lathe, "Drehbank", MachiningGrade.Shaft, MachiningOp.Turn),
        new(MachineTool.CasePress, "Hülsenpresse", MachiningGrade.Shaft, MachiningOp.Press),
        new(MachineTool.MillingMachine, "Fräsmaschine", MachiningGrade.Mill, MachiningOp.Mill),
        new(MachineTool.MachiningCenter, "Fertigungszentrum", MachiningGrade.Center, MachiningOp.Turn | MachiningOp.Mill),
    ];

    public static MachineToolInfo Info(MachineTool tool) => Tools[(int)tool];

    // ---------------- Wer kann was ----------------

    /// <summary>Kann die Maschine das? Sie muss genau genug sein und eine der Arten beherrschen.</summary>
    public static bool Can(MachineTool tool, MachiningJob job) => Info(tool).Grade >= job.Grade && (Info(tool).Ops & job.Ops) != 0;

    /// <summary>Alle Programme einer Maschine, in fester Reihenfolge.</summary>
    public static IReadOnlyList<MachiningJob> For(MachineTool tool) => (ByTool ??= [.. Tools.Select(t => All.Where(j => Can(t.Tool, j)).ToArray())])[(int)tool];

    private static MachiningJob[][]? ByTool;

    public static MachiningJob? Job(int id) => (ById ??= All.ToDictionary(j => j.Id)).GetValueOrDefault(id);

    private static Dictionary<int, MachiningJob>? ById;

    /// <summary>Alle Wege, dieses Teil zu machen.</summary>
    public static IEnumerable<MachiningJob> Making(ushort output) => All.Where(j => j.Output == output);

    /// <summary>Um so viele Stufen ist die Maschine genauer als nötig (0: gerade genau genug).</summary>
    public static int Better(MachineTool tool, MachiningJob job) => System.Math.Max(0, (int)Info(tool).Grade - (int)job.Grade);

    // ---------------- Schneller und sparsamer ----------------

    /// <summary>Je Stufe über der verlangten Güte arbeitet die Maschine um so viel schneller (0,5 = anderthalbmal, dann doppelt so schnell).</summary>
    public const double SpeedPerGrade = 0.5;

    /// <summary>Je Stufe über der verlangten Güte bleibt so viel vom Rohling übrig (Hundertstel).</summary>
    public const int RestPerGrade = 20;

    /// <summary>So lange braucht die Maschine für ein Stück bei voller Kraft oder vollem Strom.</summary>
    public static double Seconds(MachineTool tool, MachiningJob job) => job.Seconds / (1 + SpeedPerGrade * Better(tool, job));

    /// <summary>
    /// Was je Stück vom Rohling übrig bleibt (Hundertstel). Es sammelt sich in der Maschine; ist ein ganzer beisammen, kostet das nächste Stück einen
    /// weniger (<see cref="BlanksNeeded"/>).
    /// </summary>
    public static int Rest(MachineTool tool, MachiningJob job) => RestPerGrade * Better(tool, job) * job.BlankCount;

    /// <summary>So viele Rohlinge kostet das nächste Stück, wenn schon <paramref name="rest"/> Hundertstel übrig sind.</summary>
    public static int BlanksNeeded(MachiningJob job, int rest) => System.Math.Max(0, job.BlankCount - rest / 100);

    /// <summary>Der Rest nach einem Stück: Ganze Rohlinge daraus sind verbraucht, der neue kommt dazu.</summary>
    public static int RestAfter(MachineTool tool, MachiningJob job, int rest) =>
        rest - (job.BlankCount - BlanksNeeded(job, rest)) * 100 + Rest(tool, job);

    /// <summary>So viele Späne fallen je Stück: je Stufe über der verlangten Güte einer weniger.</summary>
    public static int Swarf(MachineTool tool, MachiningJob job) => SwarfOf(job.Blank) == 0 ? 0 : System.Math.Max(0, job.Swarf - Better(tool, job));

    /// <summary>Welche Späne von diesem Rohling fallen; 0 für alles, was kein Metall ist.</summary>
    public static ushort SwarfOf(ushort blank) => MachiningItems.SwarfOf(blank);

    // ---------------- Zutaten ----------------

    /// <summary>Taugt das als Rohling für dieses Programm?</summary>
    public static bool IsBlank(MachiningJob job, ushort item) => item != 0 && Recipes.Accepts(job.Blank, item);

    /// <summary>Die wievielte Zutat des Programms das ist, −1 für keine.</summary>
    public static int PartIndex(MachiningJob job, ushort item)
    {
        for (int i = 0; i < job.Parts.Length; i++)
            if (item != 0 && Recipes.Accepts(job.Parts[i].Item, item)) return i;
        return -1;
    }

    // ---------------- Namen ----------------

    public static string GradeName(MachiningGrade g) => g switch
    {
        MachiningGrade.Anvil => "geschmiedet",
        MachiningGrade.Hand => "von Hand",
        MachiningGrade.Shaft => "gedreht oder gepresst",
        MachiningGrade.Mill => "gefräst",
        MachiningGrade.Center => "aus dem Fertigungszentrum",
        _ => "",
    };

    public static string OpName(MachiningOp op) => op switch
    {
        MachiningOp.Turn => "drehen",
        MachiningOp.Mill => "fräsen",
        MachiningOp.Press => "pressen",
        _ => string.Join(" oder ", Ops.Where(o => (op & o) != 0).Select(OpName)),
    };

    public static readonly MachiningOp[] Ops = [MachiningOp.Turn, MachiningOp.Mill, MachiningOp.Press];

    // ---------------- Prüfen ----------------

    /// <summary>Jede Nummer nur einmal, und jedes Rezept muss auf mindestens einer Maschine gehen. Läuft beim ersten Zugriff.</summary>
    private static MachiningJob[] Check(MachiningJob[] jobs)
    {
        var ids = new HashSet<int>();
        foreach (var j in jobs)
        {
            if (j.Id <= 0 || !ids.Add(j.Id)) throw new InvalidOperationException($"Bearbeitungsrezept {j.Id} doppelt oder ohne Nummer");
            if (j.BlankCount < 1 || j.Count < 1 || j.Seconds <= 0 || j.Parts.Length > MaxParts || j.Profile.Length == 0)
                throw new InvalidOperationException($"Bearbeitungsrezept {j.Id} ({j.Name}): Mengen stimmen nicht");
            if (!Tools.Any(t => Can(t.Tool, j))) throw new InvalidOperationException($"Bearbeitungsrezept {j.Id} ({j.Name}) geht auf keiner Maschine");
        }
        return jobs;
    }
}
