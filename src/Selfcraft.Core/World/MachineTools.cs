using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>
    /// Werkzeugmaschinen (Industrie und Moderne): je Maschine erst die Richtungen (von vorn nach hinten), dann bei denen mit Strom „an“ (+4), dahinter die
    /// übrigen Teile. Teil 0 steht von vorn gesehen unten links; nur er hat Welle und Inhalt.
    /// </summary>
    public const ushort MachiningFrom = ModernFrom + 35 * ModernGroupSize;

    public const ushort Lathe = MachiningFrom, LatheEnd = Lathe + 8;                                  // zwei breit
    public const ushort CasePress = LatheEnd, CasePressEnd = CasePress + 8;                           // zwei hoch
    public const ushort MillingMachine = CasePressEnd, MillingMachineEnd = MillingMachine + 16;       // zwei hoch, mit Strom
    public const ushort MachiningCenter = MillingMachineEnd, MachiningCenterEnd = MachiningCenter + 32; // zwei breit und zwei hoch, mit Strom
}

/// <summary>Was eine Werkzeugmaschine gerade tut.</summary>
public enum ToolState : byte
{
    Empty,   // nichts darin
    Waiting, // Rohling oder Zutat fehlt noch
    Works,   // arbeitet, sobald sie Kraft oder Strom hat
    Full,    // für das nächste Stück oder seine Späne ist kein Platz
}

/// <summary>
/// Was alle von einer Werkzeugmaschine sehen. Es geht als Zahl in <see cref="ItemStack.Extra"/> des ersten gezeigten Stapels übers Netz
/// (<see cref="MachineTools.Marker"/>); zwischen zwei Meldungen rechnet das Spiel mit <see cref="Rate"/> selbst weiter.
/// </summary>
/// <param name="Job">Nummer des Programms (<see cref="MachiningJob.Id"/>).</param>
/// <param name="Swarf">Wie voll die Spänewanne ist, 0 bis 7.</param>
/// <param name="Step">Fortschritt am Stück in Schritten zu einem <see cref="Steps"/>stel.</param>
/// <param name="Speed">Wie schnell sie arbeitet, in Achteln der vollen Leistung.</param>
public readonly record struct ToolView(int Job, ToolState State, int Swarf, int Step, int Speed)
{
    public const int Steps = 16, SpeedSteps = 8;

    public double Progress => Step / (double)Steps;
    public double Rate => Speed / (double)SpeedSteps;

    public int Pack() => Job & 255 | (int)State << 8 | (Swarf & 7) << 11 | (Step & 15) << 14 | (Speed & 31) << 18;

    public static ToolView Unpack(int v) => new(v & 255, (ToolState)(v >> 8 & 7), v >> 11 & 7, v >> 14 & 15, v >> 18 & 31);
}

/// <summary>
/// Industrie und Moderne, Gruppe „Werkzeugmaschinen“: Drehbank und Hülsenpresse an der Welle, Fräsmaschine und Fertigungszentrum am Strom. Hier stehen
/// ihr Bau, ihre Felder und ihr Zustand; was sie können und wie genau, steht in <see cref="Machining"/>, der Bewegungsablauf in <see cref="ToolMotion"/>.
/// Alle Zahlen vorläufig (Claude).
/// </summary>
public static class MachineTools
{
    /// <summary>
    /// Kacheln der Gruppe: grün lackiertes Gusseisen der Drehbank und seine Kanten, blanker Stahl und seine Stirn, geschliffene Führungsbahn, Messing, Zahnrad,
    /// Leder des Treibriemens, Späne (Stahl), Programmtafel, dunkles Gusseisen der Presse und seine Kanten, blaugrauer Lack der Fräsmaschine und seine Kanten,
    /// Bedienfeld, Kabel und Schlauch, helles Gehäuse des Fertigungszentrums und sein dunkler Rahmen, Fensterglas, Lampe an und aus, Bildschirm an und aus,
    /// Warnstreifen, Innenraum, Riffelblech, Stahlstange, Messingblech, Messingbarren, Schraube, Späne je Metall (sieben), Gummi, rote Griffe, Schrift.
    /// </summary>
    public const int TileCast = 0, TileCastEdge = 1, TileSteel = 2, TileSteelEnd = 3, TileWay = 4, TileBrass = 5, TileGear = 6, TileBelt = 7, TileSwarf = 8, TileBoard = 9,
        TilePress = 10, TilePressEdge = 11, TileLacquer = 12, TileLacquerEdge = 13, TilePanel = 14, TileHose = 15, TileCase = 16, TileFrame = 17, TileGlass = 18,
        TileLampOn = 19, TileLampOff = 20, TileScreenOn = 21, TileScreenOff = 22, TileStripe = 23, TileInside = 24, TileTread = 25, TileRod = 26, TileBrassSheet = 27,
        TileBrassIngot = 28, TileScrew = 29, TileSwarf0 = 30, TileRubber = 37, TileGrip = 38, TileCrate = 39, TileBlank = 40, TileWood = 41, TileOil = 42, TileDial = 43;

    /// <summary>Oberfläche der Gruppe (0–63).</summary>
    internal static int Tile(int k) => Modern.Tile(ModernGroup.Machining, k);

    public static readonly ModernKind[] Kinds =
    [
        new(BlockIds.Lathe, "lathe", "Drehbank")
        {
            Faced = true, Extra = BlockIds.LatheEnd - BlockIds.Lathe, Hardness = 4, Tile = TileCast, Container = ContainerKind.Lathe,
            Box = n => ((byte)0, (byte)0, (byte)0, (byte)16, n < 4 ? (byte)16 : (byte)14, (byte)16),
        },
        new(BlockIds.CasePress, "case_press", "Hülsenpresse")
        {
            Faced = true, Extra = BlockIds.CasePressEnd - BlockIds.CasePress, Hardness = 4, Tile = TilePress, Container = ContainerKind.CasePress,
        },
        new(BlockIds.MillingMachine, "milling_machine", "Fräsmaschine")
        {
            Faced = true, HasOn = true, OnName = "Fräsmaschine (läuft)", Part = ElectricPart.Device, Extra = BlockIds.MillingMachineEnd - BlockIds.MillingMachine, Hardness = 4,
            Tile = TileLacquer, Container = ContainerKind.MillingMachine,
        },
        new(BlockIds.MachiningCenter, "machining_center", "Fertigungszentrum")
        {
            Faced = true, HasOn = true, OnName = "Fertigungszentrum (läuft)", Part = ElectricPart.Device, Extra = BlockIds.MachiningCenterEnd - BlockIds.MachiningCenter,
            Hardness = 4, Tile = TileCase, Container = ContainerKind.MachiningCenter, Light = 9,
        },
    ];

    // ---------------- Bau ----------------

    /// <summary>Abmessungen je Maschine: Breite und Höhe in Blöcken, und ob sie an der Welle hängt oder am Strom.</summary>
    private static readonly (ushort First, ushort End, int Wide, int High, bool Electric)[] Plan =
    [
        (BlockIds.Lathe, BlockIds.LatheEnd, 2, 1, false),
        (BlockIds.CasePress, BlockIds.CasePressEnd, 1, 2, false),
        (BlockIds.MillingMachine, BlockIds.MillingMachineEnd, 1, 2, true),
        (BlockIds.MachiningCenter, BlockIds.MachiningCenterEnd, 2, 2, true),
    ];

    /// <summary>Welche Maschine das ist, null für jeden anderen Block.</summary>
    public static MachineTool? ToolOf(ushort id)
    {
        if (id < BlockIds.Lathe || id >= BlockIds.MachiningCenterEnd) return null;
        for (int t = 0; ; t++)
            if (id < Plan[t].End) return (MachineTool)t;
    }

    public static bool Is(ushort id) => ToolOf(id) is not null;

    public static MachineTool? ToolOf(ContainerKind kind) => kind switch
    {
        ContainerKind.Lathe => MachineTool.Lathe,
        ContainerKind.CasePress => MachineTool.CasePress,
        ContainerKind.MillingMachine => MachineTool.MillingMachine,
        ContainerKind.MachiningCenter => MachineTool.MachiningCenter,
        _ => null,
    };

    public static ContainerKind KindOf(MachineTool tool) => (ContainerKind)((int)ContainerKind.Lathe + (int)tool);

    /// <summary>Der Gegenstand: die erste Kennung.</summary>
    public static ushort Block(MachineTool tool) => Plan[(int)tool].First;

    public static int Wide(MachineTool tool) => Plan[(int)tool].Wide;

    public static int High(MachineTool tool) => Plan[(int)tool].High;

    /// <summary>Hängt sie am Strom (sonst an der Welle)?</summary>
    public static bool IsElectric(MachineTool tool) => Plan[(int)tool].Electric;

    /// <summary>
    /// Öffnet dieser Teil das Programmfenster? An den beiden Maschinen an der Welle sind das Spindelstock und Pressenkopf; an ihrer anderen Hälfte nimmt man mit
    /// leerer Hand heraus, und was man in der Hand hält, legt man an jeder Hälfte ein.
    /// </summary>
    public static bool IsPanel(ushort id) => ToolOf(id) is { } t && (IsElectric(t) || PartOf(id) == (t == MachineTool.Lathe ? 0 : 1));

    private static int Stride(MachineTool tool) => IsElectric(tool) ? 8 : 4;

    /// <summary>Der wievielte Teil das ist: von vorn gesehen von links nach rechts, dann die Reihe darüber.</summary>
    public static int PartOf(ushort id) => ToolOf(id) is { } t ? (id - Block(t)) / Stride(t) : 0;

    public static int Parts(MachineTool tool) => Wide(tool) * High(tool);

    /// <summary>Der Teil mit Welle und Inhalt.</summary>
    public static bool IsMain(ushort id) => Is(id) && PartOf(id) == 0;

    public static ushort BlockFor(MachineTool tool, int facing, int part, bool on = false) => (ushort)(Block(tool) + part * Stride(tool) + (on && IsElectric(tool) ? 4 : 0) + (facing & 3));

    /// <summary>Wo dieser Teil steht, wenn Teil 0 an <paramref name="main"/> steht.</summary>
    public static BlockPos PartPos(MachineTool tool, BlockPos main, int facing, int part)
    {
        var p = main;
        if (part % Wide(tool) == 1) p = PowerNet.Step(p, PowerNet.FacingDir(facing + 1));
        return p.Offset(0, part / Wide(tool), 0);
    }

    /// <summary>Wo der Teil mit Welle und Inhalt steht, zu dem dieser Block gehört.</summary>
    public static BlockPos Main(BlockPos pos, ushort id)
    {
        if (ToolOf(id) is not { } t) return pos;
        int part = PartOf(id);
        if (part % Wide(t) == 1) pos = PowerNet.Step(pos, PowerNet.FacingDir(Modern.FacingOf(id) + 3));
        return pos.Offset(0, -(part / Wide(t)), 0);
    }

    /// <summary>Gehört der Block <paramref name="other"/> an dieser Stelle als Teil <paramref name="part"/> zur selben Maschine?</summary>
    public static bool IsPart(MachineTool tool, int facing, int part, ushort other) => ToolOf(other) == tool && Modern.FacingOf(other) == (facing & 3) && PartOf(other) == part;

    /// <summary>
    /// Kennung beim Setzen an dieser Stelle; man steht vorn. Breite Maschinen wachsen nach rechts, wenn dort Platz ist, sonst nach links; hängt eine Welle
    /// daneben, steht der Teil mit dem Anschluss dort. Die Presse dreht sich wie das Walzwerk zu einer Welle, die quer liegt. Null, wenn es nirgends passt.
    /// </summary>
    public static ushort? BlockAt(MachineTool tool, IBlockAccess world, BlockPos pos, int look, Func<BlockPos, bool> free)
    {
        ushort? fits = null;
        foreach (int turn in tool == MachineTool.CasePress ? (int[])[0, 1, 3, 2] : [0])
            for (int part = 0; part < Wide(tool); part++)
            {
                ushort id = BlockFor(tool, look + turn, part);
                var main = Main(pos, id);
                if (!Enumerable.Range(0, Parts(tool)).All(p => PartPos(tool, main, look + turn, p) is var at && (at == pos || free(at)))) continue;
                if (IsElectric(tool)) return id;
                ushort foot = BlockFor(tool, look + turn, 0);
                for (int d = 0; d < 6; d++)
                {
                    var n = PowerNet.Step(main, d);
                    if (PowerNet.Links(foot, d, world.GetBlock(n.X, n.Y, n.Z))) return id;
                }
                fits ??= id;
            }
        return fits;
    }

    // ---------------- Antrieb ----------------

    /// <summary>Hängt der Block an der Welle?</summary>
    public static bool HasShaft(ushort id) => ToolOf(id) is { } t && !IsElectric(t) && PartOf(id) == 0;

    /// <summary>
    /// Anschlüsse der Welle: an der Drehbank links am Spindelstock und dahinter, an der Presse wie beim Walzwerk quer an beiden Seiten. 0 für alles andere.
    /// </summary>
    public static int Ports(ushort id)
    {
        if (!HasShaft(id)) return 0;
        int f = Modern.FacingOf(id);
        return ToolOf(id) == MachineTool.Lathe ? 1 << PowerNet.FacingDir(f + 3) | 1 << PowerNet.FacingDir(f) : (f & 1) == 0 ? 0b11 : 0b11 << 4;
    }

    /// <summary>So viel Kraft brauchen sie, während sie arbeiten (Walzwerk 10, die Dampfmaschine gibt 24). Leer laufen sie ohne Bedarf.</summary>
    public const int LatheDemand = 6, PressDemand = 8;

    public static int Demand(ushort id) => !HasShaft(id) ? 0 : ToolOf(id) == MachineTool.Lathe ? LatheDemand : PressDemand;

    /// <summary>So viel Strom ziehen sie bei der Arbeit (Elektroofen 120); das Fertigungszentrum braucht für Lampe und Steuerung auch im Leerlauf etwas.</summary>
    public const double MillWatts = 150, CenterWatts = 260, CenterIdleWatts = 10;

    public static double Watts(MachineTool tool, bool works) => tool switch
    {
        MachineTool.MillingMachine => works ? MillWatts : 0,
        MachineTool.MachiningCenter => works ? CenterWatts : CenterIdleWatts,
        _ => 0,
    };

    // ---------------- Ablage ----------------

    /// <summary>
    /// Wohin sie Fertiges und Späne abgibt, wenn dort Band, Rutsche, Trichter, Behälter oder Lagerzugang steht: die zwei Blöcke breiten rechts, die anderen hinten.
    /// </summary>
    public static BlockPos Outlet(BlockPos main, ushort id)
    {
        if (ToolOf(id) is not { } t) return main;
        int f = Modern.FacingOf(id);
        return Wide(t) == 1 ? PowerNet.Step(main, PowerNet.FacingDir(f)) : PowerNet.Step(PartPos(t, main, f, 1), PowerNet.FacingDir(f + 1));
    }

    /// <summary>Felder: Rohling, drei Zutaten, Fertiges, Späne.</summary>
    public const int BlankSlot = 0, PartSlot = 1, OutSlot = PartSlot + Machining.MaxParts, SwarfSlot = OutSlot + 1, Slots = SwarfSlot + 1;

    /// <summary>Das gewählte Programm; unbekannte Nummern (auch 0) gelten als das erste, das die Maschine kann.</summary>
    public static MachiningJob JobOf(MachineTool tool, int setting) => Machining.Job(setting) is { } j && Machining.Can(tool, j) ? j : Machining.For(tool)[0];

    /// <summary>Darf das bei diesem Programm in dieses Feld? Fertiges und Späne nimmt man nur heraus.</summary>
    public static bool Fits(MachiningJob job, int slot, ushort item) => slot switch
    {
        BlankSlot => Machining.IsBlank(job, item),
        >= PartSlot and < OutSlot => Machining.PartIndex(job, item) == slot - PartSlot,
        _ => false,
    };

    /// <summary>Könnte irgendein Programm dieser Maschine das in diesem Feld brauchen?</summary>
    public static bool FitsAny(MachineTool tool, int slot, ushort item) => Machining.For(tool).Any(j => Fits(j, slot, item));

    /// <summary>
    /// Zu heiß zum Einspannen: Keine Maschine nimmt Heißes, es kühlt vorher ab, wo es liegt (<see cref="Heat.Cool"/>). So ist in den Maschinen immer alles kalt,
    /// und niemand umgeht mit ihnen das Abkühlen.
    /// </summary>
    public static bool TooHot(ItemStack s) => !s.IsEmpty && Heat.CarriesHeat(s.Id) && Heat.Of(s) >= Heat.ColdBelow;

    /// <summary>In welches Feld das bei diesem Programm gehört, −1 für keines.</summary>
    public static int SlotFor(MachiningJob job, ushort item)
    {
        for (int i = BlankSlot; i < OutSlot; i++)
            if (Fits(job, i, item)) return i;
        return -1;
    }

    /// <summary>Kann dieses Programm mit allem etwas anfangen, was gerade darin liegt?</summary>
    public static bool Keeps(MachiningJob job, IReadOnlyList<ItemStack> slots)
    {
        for (int i = BlankSlot; i < OutSlot; i++)
            if (!slots[i].IsEmpty && !Fits(job, i, slots[i].Id)) return false;
        return true;
    }

    /// <summary>Ein Stück weiter an der Programmtafel; übersprungen wird, was mit dem Eingelegten nichts anfangen kann.</summary>
    public static MachiningJob Turn(MachineTool tool, MachiningJob job, IReadOnlyList<ItemStack> slots)
    {
        var all = Machining.For(tool);
        int at = 0;
        while (at < all.Count && all[at].Id != job.Id) at++;
        for (int i = 1; i < all.Count; i++)
        {
            var next = all[(at + i) % all.Count];
            if (Keeps(next, slots)) return next;
        }
        return job;
    }

    // ---------------- Programme im Fenster ----------------

    /// <summary>Die Rohlinge, aus denen diese Maschine etwas macht, in der Reihenfolge ihrer Programme: je einer ein Reiter im Fenster.</summary>
    public static IReadOnlyList<ushort> Blanks(MachineTool tool) => (BlanksOf ??= [.. Machining.Tools.Select(t => Machining.For(t.Tool).Select(j => j.Blank).Distinct().ToArray())])[(int)tool];

    private static ushort[][]? BlanksOf;

    /// <summary>Alles, was diese Maschine aus einem Rohling macht.</summary>
    public static IEnumerable<MachiningJob> From(MachineTool tool, ushort blank) => Machining.For(tool).Where(j => j.Blank == blank);

    /// <summary>
    /// Welchen Rohling das Fenster zuerst aufschlägt: den eingelegten, sonst den, den man in der Hand oder am Mauszeiger hält, sonst den des gewählten Programms.
    /// </summary>
    public static ushort BlankShown(MachineTool tool, MachiningJob job, IReadOnlyList<ItemStack> slots, params ReadOnlySpan<ItemStack> held)
    {
        if (!slots[BlankSlot].IsEmpty) return job.Blank; // im Feld liegt nur, was das Programm braucht
        foreach (var stack in held)
            if (!stack.IsEmpty && Blanks(tool).FirstOrDefault(b => Recipes.Accepts(b, stack.Id)) is var blank and not 0) return blank;
        return job.Blank;
    }

    // ---------------- Arbeiten ----------------

    private static bool Room(ItemStack slot, ushort item, int count) =>
        count == 0 || item == 0 || slot.IsEmpty || slot.Id == item && slot.Count + count <= ItemRegistry.MaxStack(item);

    /// <summary>Was die Maschine gerade tut. <paramref name="rest"/>: Hundertstel Rohling, die von früheren Stücken übrig sind.</summary>
    public static ToolState State(MachineTool tool, MachiningJob job, IReadOnlyList<ItemStack> slots, int rest)
    {
        if (Enumerable.Range(BlankSlot, OutSlot).All(i => slots[i].IsEmpty)) return ToolState.Empty;
        if (Missing(job, slots, rest) != 0) return ToolState.Waiting;
        return Room(slots[OutSlot], job.Output, job.Count) && Room(slots[SwarfSlot], Machining.SwarfOf(slots[BlankSlot].Id), Machining.Swarf(tool, job)) ? ToolState.Works : ToolState.Full;
    }

    /// <summary>
    /// Was zum nächsten Stück fehlt (der Rohling oder die Zutat), 0, wenn alles da ist. Ein Rohling muss immer eingespannt sein, auch wenn der Rest der früheren
    /// für ein Stück reicht: Dann verbraucht es ihn nicht.
    /// </summary>
    public static ushort Missing(MachiningJob job, IReadOnlyList<ItemStack> slots, int rest)
    {
        if (!Machining.IsBlank(job, slots[BlankSlot].Id) || slots[BlankSlot].Count < System.Math.Max(1, Machining.BlanksNeeded(job, rest))) return job.Blank;
        for (int i = 0; i < job.Parts.Length; i++)
            if (!Fits(job, PartSlot + i, slots[PartSlot + i].Id) || slots[PartSlot + i].Count < job.Parts[i].Count) return job.Parts[i].Item;
        return 0;
    }

    /// <summary>Ein Stück ist fertig: verbraucht, was es kostet, legt Teile und Späne ab. Gibt den neuen Rest vom Rohling zurück.</summary>
    public static int Finish(MachineTool tool, MachiningJob job, ItemStack[] slots, int rest)
    {
        ushort swarf = Machining.SwarfOf(slots[BlankSlot].Id);
        int chips = swarf == 0 ? 0 : Machining.Swarf(tool, job);
        Take(ref slots[BlankSlot], Machining.BlanksNeeded(job, rest));
        for (int i = 0; i < job.Parts.Length; i++) Take(ref slots[PartSlot + i], job.Parts[i].Count);
        slots[OutSlot] = new ItemStack(job.Output, slots[OutSlot].Count + job.Count);
        if (chips > 0) slots[SwarfSlot] = new ItemStack(swarf, slots[SwarfSlot].Count + chips);
        return Machining.RestAfter(tool, job, rest);

        static void Take(ref ItemStack s, int n) => s = n >= s.Count ? ItemStack.Empty : s.WithCount(s.Count - n);
    }

    // ---------------- Anzeige ----------------

    /// <summary>Der erste gezeigte Stapel: die Maschine selbst mit ihrem Stand, dahinter Rohling, Fertiges und Späne.</summary>
    public static ItemStack Marker(MachineTool tool, ToolView view) => new(Block(tool), 1, 0, view.Pack());

    /// <summary>Der Stand aus dem, was der Server zeigt; ohne Meldung eine leere Maschine mit dem ersten Programm.</summary>
    public static ToolView View(MachineTool tool, IReadOnlyList<ItemStack>? shown) =>
        shown is { Count: > 0 } && shown[0].Id == Block(tool) ? ToolView.Unpack(shown[0].Extra) : new ToolView(Machining.For(tool)[0].Id, ToolState.Empty, 0, 0, 0);

    /// <summary>Die Zeile beim Anschauen: Programm, was sie gerade tut, und ob ihr der Antrieb fehlt.</summary>
    public static string Line(MachineTool tool, IReadOnlyList<ItemStack>? shown, double progress, bool driven)
    {
        var view = View(tool, shown);
        var job = JobOf(tool, view.Job);
        ItemStack At(int i) => shown is not null && i < shown.Count ? shown[i] : ItemStack.Empty;
        string power = driven ? "" : IsElectric(tool) ? " · kein Strom" : $" · die Welle steht, braucht {Demand(Block(tool))} Kraft";
        string doing = view.State switch
        {
            ToolState.Waiting => $"es fehlt {Need(job, At(1))}",
            ToolState.Full => !Room(At(2), job.Output, job.Count) ? "Ablage voll" : "Späne voll",
            ToolState.Works => $"{System.Math.Clamp(progress, 0, 1) * 100:0} %",
            _ => "leer",
        };
        return $"{job.Name} · {doing}{power}" + (At(2).IsEmpty ? "" : $" · fertig {At(2).Count}");
    }

    private static string Need(MachiningJob job, ItemStack blank) =>
        blank.Count < job.BlankCount || !Machining.IsBlank(job, blank.Id) ? Amount(job.BlankCount, job.Blank) : string.Join(" und ", job.Parts.Select(p => Amount(p.Count, p.Item)));

    /// <summary>„2 × Stahlstange“ oder nur der Name, wenn es einer ist.</summary>
    public static string Amount(int count, ushort item) => (count > 1 ? $"{count} × " : "") + Recipes.IngredientName(item);

    /// <summary>Zustand beim Anschauen: wohin sie abgibt. Was sie gerade tut, steht in <see cref="Line"/>.</summary>
    public static string Info(IBlockAccess world, BlockPos pos, ushort id) =>
        ToolOf(id) is { } t ? $"Gibt nach {Facings.Name(Modern.FacingOf(id) + (Wide(t) == 1 ? 0 : 1) & 3)} ab" : "";
}

/// <summary>
/// Bewegung in den Werkzeugmaschinen, für Zeichner, Klang und Tests. Ein Stück entsteht in mehreren Durchgängen; nach jedem ist es etwas näher an seiner Form
/// (<see cref="MachiningJob.Profile"/>).
/// </summary>
public static class ToolMotion
{
    /// <summary>So viele Durchgänge (an der Presse: Hübe) braucht ein Stück.</summary>
    public static int Passes(MachineTool tool) => tool switch { MachineTool.Lathe => 3, MachineTool.CasePress => 4, MachineTool.MillingMachine => 4, _ => 6 };

    /// <summary>Dieser Teil eines Durchgangs ist der schnelle Rücklauf (Drehbank) oder das Zustellen (Fräsen).</summary>
    public const float ReturnShare = 0.2f;

    /// <summary>Nach dem letzten Durchgang fährt das Werkzeug weg, das Fertige wird gewechselt: dieser Teil der ganzen Zeit.</summary>
    public const float ChangeShare = 0.1f;

    /// <summary>
    /// Der wievielte Durchgang läuft, wo das Werkzeug steht (0 links, 1 rechts am Werkstück) und ob es gerade schneidet. Beim Wechsel ist der Durchgang
    /// gleich <see cref="Passes"/>.
    /// </summary>
    public static (int Pass, float At, bool Cuts) Tool(MachineTool tool, double progress)
    {
        int passes = Passes(tool);
        double t = System.Math.Clamp(progress, 0, 1) / (1 - ChangeShare) * passes;
        int pass = (int)t;
        if (pass >= passes) return (passes, tool == MachineTool.Lathe ? 1 : passes % 2, false);
        float share = (float)(t - pass);
        if (tool == MachineTool.Lathe) // von rechts nach links, eilig zurück
            return share < 1 - ReturnShare ? (pass, 1 - share / (1 - ReturnShare), true) : (pass, (share - (1 - ReturnShare)) / ReturnShare, false);
        float along = share < ReturnShare ? 0 : (share - ReturnShare) / (1 - ReturnShare); // erst zustellen, dann hinüber, abwechselnd hin und her
        return (pass, (pass & 1) == 0 ? along : 1 - along, share >= ReturnShare);
    }

    /// <summary>Wie viel an der Stelle <paramref name="at"/> (0 links bis 1 rechts) vom Rohling noch steht: vom ganzen (1) bis zum Profil des Teils.</summary>
    public static float Left(MachineTool tool, MachiningJob job, double progress, float at)
    {
        int section = System.Math.Clamp((int)(at * job.Profile.Length), 0, job.Profile.Length - 1);
        var (pass, now, cuts) = Tool(tool, progress);
        int passes = Passes(tool), done = pass;
        if (pass < passes)
        {
            bool passed = tool == MachineTool.Lathe ? !cuts || at >= now : cuts && ((pass & 1) == 0 ? at <= now : at >= now);
            if (passed) done++;
        }
        return 1 - (1 - job.Profile[section]) * done / passes;
    }

    /// <summary>Der Stößel der Presse: 0 oben, 1 unten. Er fällt schnell, zieht langsam und geht wieder hoch.</summary>
    public static float Ram(double progress)
    {
        int passes = Passes(MachineTool.CasePress);
        double t = System.Math.Clamp(progress, 0, 1) / (1 - ChangeShare) * passes;
        if (t >= passes) return 0;
        float s = (float)(t - (int)t);
        float down = s < 0.55f ? s / 0.55f : 1 - (s - 0.55f) / 0.45f;
        return down * down * (3 - 2 * down);
    }

    /// <summary>Wie tief der Becher schon gezogen ist (0 flaches Blech, 1 fertig): mit jedem Hub ein Stück tiefer.</summary>
    public static float Drawn(double progress)
    {
        int passes = Passes(MachineTool.CasePress);
        double t = System.Math.Clamp(progress, 0, 1) / (1 - ChangeShare) * passes;
        int stroke = System.Math.Min((int)t, passes);
        float s = (float)(t - stroke);
        return stroke >= passes ? 1 : (stroke + System.Math.Clamp((s - 0.35f) / 0.2f, 0, 1)) / passes;
    }

    /// <summary>In welchem Hub die Presse ist (für den Schlag im Klang): wechselt, wenn der Stößel unten ankommt.</summary>
    public static int Stroke(double progress) => (int)System.Math.Floor(System.Math.Clamp(progress, 0, 1) / (1 - ChangeShare) * Passes(MachineTool.CasePress) + 0.45);

    /// <summary>Umdrehungen je Sekunde von Spindel oder Fräser bei voller Leistung.</summary>
    public static float Turns(MachineTool tool) => tool switch { MachineTool.Lathe => 2.6f, MachineTool.CasePress => 0.8f, MachineTool.MillingMachine => 4f, _ => 6f };
}
