using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Handgriffe an der Glasmacherpfeife.</summary>
public enum GlassStep : byte { Gather, Marver, Blow, Swing, Reheat, Mold, Shear, Handle, Done }

/// <summary>Ein Handgriff, der jetzt möglich ist, und wie lange man die Taste dafür hält; sonst der Grund, warum nicht.</summary>
public readonly record struct GlassWork(GlassStep Step, double Seconds, string? Refusal = null)
{
    public bool Possible => Refusal is null;
}

/// <summary>
/// Glasbläserei: Glasposten aus dem Hafen nehmen, auf der Marmorplatte wälzen, blasen, schwenken, am Ofen wieder anwärmen, in eine Form blasen oder frei formen, mit der
/// Schere abtrennen und im Kühlofen langsam abkühlen lassen. Zu kaltes Glas lässt sich nicht formen und springt schließlich an der Pfeife, zu schnell gekühltes im Ofen.
/// Der Stand steckt in der Pfeife: <see cref="ItemStack.Extra"/> Form und Schritt, <see cref="ItemStack.Data"/> Grad Celsius, <see cref="ItemStack.Hue"/> Farbe.
/// Vintage Story hat keine Glasbläserei: Alle Zahlen sind eigene und vorläufig.
/// </summary>
public static class Glassworks
{
    // ---------------- Wege ----------------

    private static readonly GlassStep[][] Ways =
    [
        [GlassStep.Gather, GlassStep.Marver, GlassStep.Blow, GlassStep.Swing, GlassStep.Reheat, GlassStep.Blow, GlassStep.Shear], // Flasche
        [GlassStep.Gather, GlassStep.Marver, GlassStep.Blow, GlassStep.Reheat, GlassStep.Shear], // Trinkglas
        [GlassStep.Gather, GlassStep.Gather, GlassStep.Marver, GlassStep.Blow, GlassStep.Reheat, GlassStep.Blow, GlassStep.Shear, GlassStep.Handle], // Krug
        [GlassStep.Gather, GlassStep.Gather, GlassStep.Marver, GlassStep.Blow, GlassStep.Swing, GlassStep.Reheat, GlassStep.Blow, GlassStep.Shear], // Vase
        [GlassStep.Gather, GlassStep.Marver, GlassStep.Blow, GlassStep.Swing, GlassStep.Reheat, GlassStep.Blow, GlassStep.Shear], // Lampenglas
        [GlassStep.Gather, GlassStep.Blow, GlassStep.Reheat, GlassStep.Blow], // Kugel
        [GlassStep.Gather, GlassStep.Gather, GlassStep.Marver, GlassStep.Blow, GlassStep.Reheat, GlassStep.Blow, GlassStep.Shear], // Einmachglas
    ];

    public static readonly BlownForm[] Forms = Enum.GetValues<BlownForm>();

    /// <summary>Der Weg frei von Hand.</summary>
    public static IReadOnlyList<GlassStep> Way(BlownForm form) => Ways[(int)form];

    /// <summary>So viele Posten Glas braucht das Stück.</summary>
    public static int Gathers(BlownForm form) => Ways[(int)form].Count(s => s == GlassStep.Gather);

    /// <summary>Sekunden je Handgriff.</summary>
    public static double Seconds(GlassStep step) => step switch
    {
        GlassStep.Gather => 1.6, GlassStep.Marver => 2.4, GlassStep.Blow => 2.6, GlassStep.Swing => 2.6, GlassStep.Reheat => 2.4, GlassStep.Mold => 2.8, GlassStep.Shear => 1.4, GlassStep.Handle => 2.4, _ => 0.6,
    };

    public static string StepName(GlassStep step) => step switch
    {
        GlassStep.Gather => "Glas aufnehmen", GlassStep.Marver => "wälzen", GlassStep.Blow => "blasen", GlassStep.Swing => "schwenken", GlassStep.Reheat => "anwärmen",
        GlassStep.Mold => "in die Form blasen", GlassStep.Shear => "Rand schneiden", GlassStep.Handle => "Henkel ansetzen", _ => "in den Kühlofen stellen",
    };

    /// <summary>Wo der Handgriff geschieht.</summary>
    public static string StepPlace(GlassStep step) => step switch
    {
        GlassStep.Gather or GlassStep.Reheat => "am Glasmacherofen", GlassStep.Marver or GlassStep.Shear or GlassStep.Handle => "an der Marmorplatte", GlassStep.Mold => "an der Blasform",
        GlassStep.Blow or GlassStep.Swing => "frei in der Luft", _ => "am Kühlofen",
    };

    public static string FormName(BlownForm form) => form switch
    {
        BlownForm.Bottle => "Flasche", BlownForm.Tumbler => "Trinkglas", BlownForm.Jug => "Krug", BlownForm.Vase => "Vase", BlownForm.Chimney => "Lampenglas", BlownForm.Ball => "Glaskugel", _ => "Einmachglas",
    };

    // ---------------- Die Pfeife ----------------

    private const int FormBits = 15, StepShift = 4, MoldedBit = 1 << 8;

    /// <summary>Welches Stück mit dieser Pfeife entstehen soll, leer wie beladen.</summary>
    public static BlownForm FormOf(ItemStack pipe) => (pipe.Extra & FormBits) is var f && f < Forms.Length ? (BlownForm)f : BlownForm.Bottle;

    /// <summary>Wie viele Handgriffe daran schon getan sind.</summary>
    public static int Steps(ItemStack pipe) => pipe.Id == KilnIds.LoadedPipe ? System.Math.Min(pipe.Extra >> StepShift & 15, Ways[(int)FormOf(pipe)].Length) : 0;

    public static bool Molded(ItemStack pipe) => (pipe.Extra & MoldedBit) != 0;

    public static ItemStack Empty(BlownForm form) => new(KilnIds.Pipe, 1, 0, (int)form);

    public static ItemStack Loaded(BlownForm form, int steps, int color, double temperature, bool molded = false) =>
        new(KilnIds.LoadedPipe, 1, (int)temperature, (int)form | steps << StepShift | (molded ? MoldedBit : 0)) { Hue = (byte)color };

    /// <summary>Was als Nächstes kommt.</summary>
    public static GlassStep Next(ItemStack pipe) => Steps(pipe) is var n && Ways[(int)FormOf(pipe)] is var way && n < way.Length ? way[n] : GlassStep.Done;

    public static bool Finished(ItemStack pipe) => pipe.Id == KilnIds.LoadedPipe && Next(pipe) == GlassStep.Done;

    /// <summary>Wie viele Posten schon an der Pfeife hängen.</summary>
    public static int GathersOn(ItemStack pipe) => Ways[(int)FormOf(pipe)].Take(Steps(pipe)).Count(s => s == GlassStep.Gather);

    /// <summary>Ist schon Luft darin? Erst dann darf es in eine Form.</summary>
    private static bool Blown(ItemStack pipe) => Ways[(int)FormOf(pipe)].Take(Steps(pipe)).Contains(GlassStep.Blow);

    private static int ShearAt(BlownForm form) => Array.IndexOf(Ways[(int)form], GlassStep.Shear);

    // ---------------- Hitze ----------------

    /// <summary>Das Glas im Hafen wird ab <see cref="GlazingItems.GlassMelts"/> flüssig; ab hier lässt sich schöpfen und anwärmen.</summary>
    public const double WorkOven = 1000;

    /// <summary>So heiß kommt Glas höchstens aus dem Ofen; darunter ist es zu steif zum Formen; darunter springt es.</summary>
    public const double Hottest = 1150, SoftFrom = 700, CracksBelow = 450;

    /// <summary>Zeitkonstante (Sekunden), mit der das Glas an der Pfeife abkühlt: gut eine halbe Minute zum Arbeiten, nach gut einer springt es.</summary>
    public const double CoolTau = 70;

    /// <summary>Ofenraum über der Flamme: um so viel heißer als das Feuer allein, der Zug unter dem Hafen.</summary>
    public const double FurnaceBonus = 200;

    public const double HeatTau = 25, OvenCoolTau = 120;

    public const string ClearOnly = "Ein Einmachglas gelingt nur aus klarem Glas.";

    /// <summary>Die nächste Arbeit mit dieser Pfeife an diesem Block (0: frei in der Luft). Rechnet bei Spieler und Server gleich; was im Ofen ist, prüft der Server.</summary>
    public static GlassWork At(ItemStack pipe, ushort block)
    {
        static GlassWork No(string why) => new(GlassStep.Done, 0, why);
        static GlassWork Do(GlassStep step) => new(step, Seconds(step));
        bool empty = pipe.Id == KilnIds.Pipe;
        var next = empty ? GlassStep.Gather : Next(pipe);
        if (KilnIds.IsFurnace(block)) return next == GlassStep.Gather ? Do(GlassStep.Gather) : next == GlassStep.Done ? No("Das Stück ist fertig. Es muss in den Kühlofen.") : Do(GlassStep.Reheat);
        if (empty) return No(KilnIds.IsMarver(block) || KilnIds.IsMold(block) || KilnIds.IsLehr(block) ? "Erst Glas aus dem Glasmacherofen aufnehmen." : "");
        if (KilnIds.IsLehr(block)) return next == GlassStep.Done ? Do(GlassStep.Done) : No($"Das Stück ist noch nicht fertig. Als Nächstes: {StepName(next)}, {StepPlace(next)}.");
        bool marver = KilnIds.IsMarver(block), mold = KilnIds.IsMold(block);
        if (next == GlassStep.Done) return No(marver || mold ? "Das Stück ist fertig. Es muss in den Kühlofen." : "");
        if (mold)
        {
            if (!Blown(pipe) || Steps(pipe) > ShearAt(FormOf(pipe)) && ShearAt(FormOf(pipe)) >= 0) return No("In die Form kommt das Glas, sobald es einmal aufgeblasen ist.");
            if (GathersOn(pipe) < Gathers(KilnIds.MoldForm(block))) return No("Dafür ist zu wenig Glas an der Pfeife.");
            if (KilnIds.MoldForm(block) == BlownForm.Jar && pipe.Hue != 0) return No(ClearOnly);
        }
        else if (marver ? next is not (GlassStep.Marver or GlassStep.Shear or GlassStep.Handle) : next is not (GlassStep.Blow or GlassStep.Swing))
            return No(marver ? $"Als Nächstes: {StepName(next)}, {StepPlace(next)}." : "");
        if (pipe.Data < SoftFrom) return No("Das Glas ist zu steif. Erst am Ofen anwärmen.");
        return Do(mold ? GlassStep.Mold : next);
    }

    /// <summary>Die Pfeife nach dem Handgriff. In der Form bekommt das Glas deren Gestalt, danach bleibt nur das Abschneiden (und der Henkel).</summary>
    public static ItemStack After(ItemStack pipe, GlassWork work, ushort block, double oven, int color)
    {
        switch (work.Step)
        {
            case GlassStep.Gather:
                return pipe.Id == KilnIds.Pipe ? Loaded(FormOf(pipe), 1, color, System.Math.Min(Hottest, oven)) : Step(pipe) with { Data = (int)System.Math.Min(Hottest, oven) };
            case GlassStep.Reheat:
                return (Next(pipe) == GlassStep.Reheat ? Step(pipe) : pipe) with { Data = (int)System.Math.Min(Hottest, oven) };
            case GlassStep.Mold:
                var form = KilnIds.MoldForm(block);
                return Loaded(form, ShearAt(form), pipe.Hue, pipe.Data, molded: true);
            default:
                return Step(pipe);
        }
    }

    private static ItemStack Step(ItemStack pipe) => pipe with { Extra = pipe.Extra + (1 << StepShift) };

    /// <summary>Was die Pfeife von außen zeigt (<see cref="HeldLook"/>): Form, Schritt, Glut. Die Farbe steht wie bei Ton und Leinen in den obersten acht Bits.</summary>
    public static int Look(ItemStack pipe) => pipe.Extra & 511 | (pipe.Id == KilnIds.LoadedPipe ? Glow(pipe.Data) << 9 : 0);

    public static ItemStack Looking(ushort id, int look) => new(id, 1, id == KilnIds.LoadedPipe ? GlowFrom[look >> 9 & 3] : 0, look & 511);

    private static readonly int[] GlowFrom = [20, 480, 700, 950];

    /// <summary>Wie stark das Glas glüht: 0 gar nicht bis 3 hell orange.</summary>
    public static int Glow(double t) => t >= GlowFrom[3] ? 3 : t >= GlowFrom[2] ? 2 : t >= GlowFrom[1] ? 1 : 0;

    // ---------------- Glasmacherofen ----------------

    public const int FuelSlot = 0, BatchSlot = 1, FurnaceSlots = 2;

    /// <summary>So viele Posten fasst der Hafen; Sekunden, bis ein Stück Gemenge eingeschmolzen ist.</summary>
    public const int PotHolds = 24;
    public const double MeltSeconds = 3;

    /// <summary>So viele Posten gibt ein Stück im Hafen, 0: gehört nicht hinein. Eine Scheibe Glas ist aus zwei Gemenge geschmolzen und gibt sie wieder her.</summary>
    public static int Units(ushort id) => id switch { ItemIds.GlassBatch or KilnIds.Cullet => 1, ItemIds.Glass => GlazingItems.BatchesPerPane, _ => 0 };

    public static bool Melts(ushort id) => Units(id) > 0;

    /// <summary>Wird der Ofen davon heiß genug für Glas?</summary>
    public static bool Fuels(ushort id) => FireRules.FuelSeconds(id) > 0 && Target(id) >= GlazingItems.GlassMelts;

    public static double Target(ushort fuel) => Heat.FuelTemperature(fuel) + FurnaceBonus;

    /// <summary>Metalloxide, die Glas färben, neben den Farbpulvern. Ein Stück färbt den ganzen Hafen.</summary>
    public static readonly (ushort Item, Dye Color)[] Oxides =
    [
        (ItemIds.Cassiterite, Dye.White), (ItemIds.GoldNugget, Dye.Red), (OreIds.Lapis, Dye.Blue), (OreIds.SilverNugget, Dye.Yellow), (ItemIds.CopperNugget, Dye.Green), (ItemIds.IronOreChunk, Dye.Brown),
        (OreIds.Rhodochrosite, Dye.Purple), (OreIds.NickelNugget, Dye.Gray),
    ];

    /// <summary>Glasfarbe (1 bis 10), die dieser Gegenstand gibt, 0: keine.</summary>
    public static int Tints(ushort id)
    {
        foreach (var d in Dyes.All)
            if (id == ItemIds.DyeOf(d)) return (int)d + 1;
        foreach (var (item, color) in Oxides)
            if (id == item) return (int)color + 1;
        return 0;
    }

    /// <summary>Name der Glasfarbe für Texte, leer bei klarem Glas.</summary>
    public static string ColorName(int color) => color is > 0 and < KilnIds.Colors ? Dyes.Adjective((Dye)(color - 1)).ToLowerInvariant() : "";

    // ---------------- Kühlofen ----------------

    public const int FirstPiece = 1, LehrPieces = 4, LehrSlots = FirstPiece + LehrPieces;

    /// <summary>So warm hält ihn das Feuer; ab hier nimmt er Glas an; darunter springt, was noch nicht fertig gekühlt ist.</summary>
    public const double LehrTarget = 520, LehrReady = 380, LehrCracks = 260;

    /// <summary>So viele Sekunden kühlt ein Stück; sie stehen so lange in <see cref="ItemStack.Data"/>.</summary>
    public const int AnnealSeconds = 90;

    public const double LehrHeatTau = 15, LehrCoolTau = 80;

    /// <summary>Was alle von einem Ofen sehen: Feuer, Hitze, Füllung und Farbe des Hafens, dahinter die Felder.</summary>
    public static ItemStack[] Marker(bool lit, double temperature, int units, int color, IEnumerable<ItemStack> slots) =>
        [new ItemStack(KilnIds.First, 1, 0, (lit ? 1 : 0) | System.Math.Clamp((int)(temperature / 10), 0, 255) << 1 | units << 9 | color << 15), .. slots];

    public static (bool Lit, double Temperature, int Units, int Color, ItemStack[] Slots)? View(ItemStack[]? shown) => shown is { Length: > 1 } && shown[0].Id == KilnIds.First
        ? ((shown[0].Extra & 1) != 0, (shown[0].Extra >> 1 & 255) * 10, shown[0].Extra >> 9 & 63, shown[0].Extra >> 15 & 15, shown[1..]) : null;
}
