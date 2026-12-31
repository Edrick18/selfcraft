using System.Collections.Concurrent;
using System.Linq;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Wie weit ein Stück aus Eisen oder Stahl gehärtet ist.</summary>
public enum HardState : byte
{
    /// <summary>wie es vom Amboss kommt</summary>
    Plain = 0,
    /// <summary>mindestens einmal abgeschreckt</summary>
    Quenched = 1,
    /// <summary>abgeschreckt und danach angelassen</summary>
    Tempered = 2,
}

/// <summary>Was das Wasser aus dem heißen Stück gemacht hat.</summary>
public enum QuenchResult : byte
{
    /// <summary>nur abgekühlt (kein Stück zum Härten, oder die Glut war zu schwach)</summary>
    Cooled,
    /// <summary>gehärtet</summary>
    Hard,
    /// <summary>zersprungen: Stück und Metall sind weg</summary>
    Shattered,
}

/// <summary>
/// Härten wie in Vintage Story: Köpfe und Klingen aus Eisen, Meteoreisen und Stahl (dazu Werkzeug ohne eigenen Kopf, etwa Meißel und Zange) werden
/// gehärtet, wenn man sie glühend in Wasser taucht, beliebig oft. Ohne Ton wird das Stück jedes Mal schärfer, mit einer Schicht Feuerton (im Raster
/// aufgetragen) hält es länger; jedes weitere Mal bringt weniger. Dafür wächst die Gefahr, dass es beim nächsten Abschrecken zerspringt. Anlassen
/// (sanft erwärmen und an der Luft auskühlen) senkt nur diese Gefahr und nimmt dabei ein wenig Schärfe, höchstens so oft, wie abgeschreckt wurde.
/// Der Zustand steht zusammen mit der Temperatur in <see cref="ItemStack.Extra"/>: So übersteht er Truhe, Boden, Lager und Spielstand, und
/// <see cref="ItemStack.Data"/> bleibt die Abnutzung. Was ein Stück leistet, fragt man über <see cref="ItemRegistry.Tool(ItemStack)"/> und
/// <see cref="ItemRegistry.Durability(ItemStack)"/>, nie über die Kennung. Die Zahlen (Gewinn, Zerbrechgefahr) sind nach bestem Wissen gewählt.
/// </summary>
public static class Hardening
{
    /// <summary>Ab dieser Glut härtet das Wasser (<see cref="Heat.GlowText"/>: „glüht orange“).</summary>
    public const double QuenchFrom = 800;

    /// <summary>In diesem Bereich lässt man an; wird das Stück dabei heißer, ist der Versuch verloren.</summary>
    public const double TemperFrom = 200, TemperTo = Heat.GlowFrom;

    /// <summary>So oft zählt Abschrecken je Art und Anlassen höchstens.</summary>
    public const int MaxRepeats = 7;

    /// <summary>Um so viel schärfer (oder haltbarer) wird das Metall beim ersten Abschrecken; jedes weitere bringt die Hälfte des vorigen.</summary>
    public static float Gain(Metal m) => m == Metal.Steel ? 0.25f : 0.1f;

    /// <summary>Gewinn nach <paramref name="times"/> Mal: g, 1,5 g, 1,75 g …</summary>
    public static float Bonus(Metal m, int times) => times <= 0 ? 0 : Gain(m) * 2 * (1 - MathF.Pow(0.5f, times));

    /// <summary>Jedes Anlassen nimmt so viel von der gewonnenen Schärfe.</summary>
    public const float TemperCost = 0.05f;

    /// <summary>Zerbrechgefahr je Abschrecken, und wie viel davon jedes Anlassen übrig lässt.</summary>
    public const double ShatterPerQuench = 0.1, TemperKeeps = 0.75;

    /// <summary>
    /// Weitere Stücke aus Eisen oder Stahl, die kein Werkzeug sind und trotzdem gehärtet werden (Federn, Läufe): eine Zeile mit Kennung und Metall
    /// reicht, <see cref="ItemStack.Extra"/> muss dafür frei sein. Sie tragen dann Hitze, lassen sich in der Esse erhitzen, abschrecken und
    /// anlassen; ob sie gehärtet sind, sagt <see cref="StateOf"/>.
    /// </summary>
    private static readonly (ushort Id, Metal Metal)[] MoreParts = [];

    // ---------------- Welche Stücke ----------------

    private enum Sort : byte { None, Hot, Iron, Steel, Meteoric }

    /// <summary>Je Kennung: trägt Hitze, oder lässt sich härten. Einmal aufgebaut, der Hitzetakt fragt jedes Feld jeder Truhe danach.</summary>
    private static readonly Lazy<Sort[]> Sorts = new(() =>
    {
        var sorts = new Sort[ushort.MaxValue + 1];
        static Sort Of(Metal m, bool hardens) => !hardens ? Sort.Hot : m switch
        {
            Metal.Iron => Sort.Iron, Metal.Steel => Sort.Steel,
            Metal.MeteoricIron => Sort.Meteoric, // härtet wie Eisen (Vintage Story)
            _ => Sort.Hot,
        };
        foreach (var m in ToolMaterials.All)
        foreach (var part in ToolMaterials.Shapes.Keys)
            if (ToolMaterials.Id(m.Metal, part) is not 0 and var id) sorts[id] = Of(m.Metal, part is not (MaterialPart.Tongs or MaterialPart.HeavyTongs));
        foreach (var m in ProspectItems.HammerMetals) sorts[ProspectItems.HammerOf(m)] = Of(m, true);
        foreach (var m in Boards.SawMetals) sorts[Boards.SawOf(m)] = Of(m, true); // gehärtet wird die fertige Säge, nicht das Blatt allein
        foreach (var (id, m) in MoreParts) sorts[id] = Of(m, true);
        foreach (var m in Content.ToolItems.ToolMetals) sorts[Content.ToolItems.ShearsOf(m)] = sorts[Content.ToolItems.WrenchOf(m)] = Of(m, true); // Paket Tools
        foreach (var m in Crowbars.Metals_) sorts[Crowbars.Of(m)] = Of(m, true); // Vintage Story: ebenso, auch mit Ton
        foreach (var (head, tool, _, _) in Content.ToolHeads.All) sorts[head] = sorts[tool]; // der Kopf hält Hitze und Härtung
        return sorts;
    });

    /// <summary>Trägt dieses fertige Stück seine Hitze in <see cref="ItemStack.Extra"/>: alles, was als Werkzeug oder Waffe vom Amboss oder aus der Form kommt.</summary>
    public static bool HoldsHeat(ushort id) => Sorts.Value[id] != Sort.None;

    /// <summary>Trägt dieses Stück eine Härtung (Kopf und fertiges Werkzeug aus Eisen, Meteoreisen oder Stahl)?</summary>
    public static bool Hardenable(ushort id) => Sorts.Value[id] >= Sort.Iron;

    private static readonly Lazy<HashSet<ushort>> Headed = new(() => [.. Content.ToolHeads.All.Select(h => h.Tool)]);

    /// <summary>Lässt sich das abschrecken: ein Kopf oder eine Klinge, oder Werkzeug ohne eigenen Kopf.</summary>
    public static bool Quenchable(ushort id) => Hardenable(id) && !Headed.Value.Contains(id);

    /// <summary>Eisen, Stahl oder Meteoreisen, wenn es sich härten lässt, sonst null.</summary>
    public static Metal? MetalOf(ushort id) => Sorts.Value[id] switch
    {
        Sort.Iron => Metal.Iron, Sort.Steel => Metal.Steel, Sort.Meteoric => Metal.MeteoricIron, _ => null,
    };

    // ---------------- Zustand in Extra: Temperatur (12 Bit), Schärfen (3), Haltbarkeit (3), Anlassen (3), Ton, angelaufen, Kennbit ----------------

    private const int HeatMask = 0xFFF, PowerShift = 12, LastShift = 15, TemperShift = 18, ClayBit = 1 << 21, PendingBit = 1 << 22, FormatBit = 1 << 23, HardMask = 0xFFF000;

    public static double TemperatureOf(ItemStack s) => (s.Extra & HeatMask) is > 0 and var t ? t : Heat.Ambient;

    internal static ItemStack WithTemperature(ItemStack s, double t) =>
        s with { Extra = s.Extra & ~HeatMask | (t < Heat.ColdBelow ? 0 : System.Math.Min(HeatMask, (int)System.Math.Round(t))) };

    /// <summary>
    /// Wie oft ohne Ton (Schärfe) und mit Ton (Haltbarkeit) abgeschreckt, und wie oft angelassen. Alte Spielstände kennen nur spröde (einmal
    /// abgeschreckt) und gehärtet (dazu angelassen, hält länger).
    /// </summary>
    private static (int Power, int Lasting, int Tempers) Marks(int extra) => (extra & FormatBit) != 0
        ? (extra >> PowerShift & 7, extra >> LastShift & 7, extra >> TemperShift & 7)
        : (extra >> PowerShift & 3) switch { 1 => (1, 0, 0), 2 => (1, 1, 1), _ => (0, 0, 0) };

    private static int Encode(int power, int lasting, int tempers) =>
        power + lasting + tempers == 0 ? 0 : FormatBit | power << PowerShift | lasting << LastShift | tempers << TemperShift;

    /// <summary>Dieselben Angaben im heutigen Format, mit Ton und Anlaufen.</summary>
    private static int Upgraded(int extra)
    {
        var (p, l, t) = Marks(extra);
        int flags = (extra & FormatBit) != 0 ? extra & (ClayBit | PendingBit) : 0;
        return extra & ~HardMask | Encode(p, l, t) | (flags != 0 ? flags | FormatBit : 0);
    }

    public static (int Power, int Lasting, int Tempers) MarksOf(ItemStack s) => s.IsEmpty || !Hardenable(s.Id) ? default : Marks(s.Extra);

    /// <summary>Wie oft abgeschreckt.</summary>
    public static int Quenches(ItemStack s) => MarksOf(s) is var (p, l, _) ? p + l : 0;

    public static HardState StateOf(ItemStack s) => MarksOf(s) switch
    {
        (0, 0, _) => HardState.Plain,
        (_, _, 0) => HardState.Quenched,
        _ => HardState.Tempered,
    };

    /// <summary>Eine Schicht Feuerton liegt darauf.</summary>
    public static bool IsCoated(ItemStack s) => !s.IsEmpty && (s.Extra & FormatBit) != 0 && (s.Extra & ClayBit) != 0 && Hardenable(s.Id);

    public static ItemStack Coated(ItemStack s) => s with { Extra = Upgraded(s.Extra) | FormatBit | ClayBit };

    /// <summary>Im Anlassbereich gewesen: Kühlt das Stück so an der Luft aus, ist es angelassen.</summary>
    public static bool Tempering(ItemStack s) => !s.IsEmpty && (s.Extra & FormatBit) != 0 && (s.Extra & PendingBit) != 0 && Quenchable(s.Id);

    /// <summary>Abgeschreckt und noch nicht so oft angelassen: kann noch einmal auf ein sanftes Feuer.</summary>
    public static bool WantsTemper(ItemStack s) => !s.IsEmpty && Quenchable(s.Id) && MarksOf(s) is var (p, l, t) && t < p + l;

    /// <summary>Wie wahrscheinlich es beim nächsten Abschrecken zerspringt.</summary>
    public static double ShatterChance(ItemStack s)
    {
        var (p, l, t) = MarksOf(s);
        return p + l == 0 ? 0 : System.Math.Min(0.9, ShatterPerQuench * (p + l) * System.Math.Pow(TemperKeeps, t));
    }

    /// <summary>
    /// Dasselbe Stück so oft gehärtet und angelassen, mit derselben Temperatur. Wie weit es abgenutzt ist, bleibt im Verhältnis gleich: So zerbricht
    /// nichts beim Härten, und neu wird dabei auch nichts.
    /// </summary>
    public static ItemStack With(ItemStack s, int power, int lasting, int tempers = 0)
    {
        if (!Hardenable(s.Id)) return s;
        int before = ItemRegistry.Durability(s);
        var changed = s with { Extra = s.Extra & ~HardMask | Encode(System.Math.Min(MaxRepeats, power), System.Math.Min(MaxRepeats, lasting), System.Math.Min(MaxRepeats, tempers)) };
        int after = ItemRegistry.Durability(changed);
        return s.Data <= 0 || before <= 0 ? changed
            : changed with { Data = System.Math.Clamp((int)System.Math.Round(s.Data * (double)after / before), 1, System.Math.Max(1, after - 1)) };
    }

    /// <summary>Das Stück in diesem Zustand: einmal abgeschreckt, bei <see cref="HardState.Tempered"/> dazu einmal angelassen.</summary>
    public static ItemStack With(ItemStack s, HardState state) => state switch
    {
        HardState.Quenched => With(s, 1, 0),
        HardState.Tempered => With(s, 1, 0, 1),
        _ => With(s, 0, 0),
    };

    // ---------------- Abschrecken und Anlassen ----------------

    /// <summary>
    /// Das Stück kommt ins Wasser: Was dabei aus ihm wird, noch mit seiner Temperatur. Nur die Glut entscheidet, ob es härtet;
    /// <paramref name="roll"/> (0 bis 1) entscheidet, ob es dabei zerspringt, dann ist <paramref name="s"/> leer.
    /// </summary>
    public static QuenchResult Quench(ref ItemStack s, double roll)
    {
        if (s.IsEmpty || !Hardenable(s.Id)) return QuenchResult.Cooled;
        if ((s.Extra & FormatBit) != 0) s = s with { Extra = s.Extra & ~PendingBit }; // Wasser ist zu schnell zum Anlassen
        if (!Quenchable(s.Id) || Heat.Of(s) < QuenchFrom) return QuenchResult.Cooled;
        if (roll < ShatterChance(s))
        {
            s = ItemStack.Empty;
            return QuenchResult.Shattered;
        }
        var (p, l, t) = MarksOf(s);
        bool coated = IsCoated(s);
        s = With(s, coated ? p : p + 1, coated ? l + 1 : l, t);
        return QuenchResult.Hard;
    }

    /// <summary>
    /// Nach dem Erwärmen oder Abkühlen: Wer beim Aufheizen den Anlassbereich erreicht, ist angelaufen (zu heiß verdirbt den Versuch); kühlt ein
    /// angelaufenes Stück an der Luft aus, ist es angelassen.
    /// </summary>
    internal static ItemStack Soak(ItemStack s, bool heating)
    {
        if (!Quenchable(s.Id) || Quenches(s) == 0) return s;
        double t = TemperatureOf(s);
        bool pending = Tempering(s);
        if (heating && t > TemperTo) return pending ? s with { Extra = s.Extra & ~PendingBit } : s;
        if (heating && t >= TemperFrom && !pending && WantsTemper(s)) return s with { Extra = Upgraded(s.Extra) | FormatBit | PendingBit };
        if (t < Heat.ColdBelow && pending)
        {
            var (p, l, n) = MarksOf(s);
            return With(s, p, l, n + 1) is var tempered && IsCoated(s) ? Coated(tempered) : With(s, p, l, n + 1);
        }
        return s;
    }

    /// <summary>
    /// So heiß wird, was auf einer Kochstelle (Feuerstelle, Herd) liegt, wenn das Feuer <paramref name="fire"/> Grad hat: über Holz richtig zum
    /// Anlassen, über Kohle zu heiß.
    /// </summary>
    public static double OnFire(double fire) => System.Math.Max(System.Math.Min(fire, 250), fire * 0.36);

    // ---------------- Im Raster: Feuerton auftragen ----------------

    /// <summary>Ein Stück zum Abschrecken und ein Feuerton: Das Stück bekommt die Schicht.</summary>
    public static Recipe? GridCoat(System.ReadOnlySpan<ItemStack> grid, int[] take)
    {
        int piece = -1, clay = -1;
        for (int i = 0; i < grid.Length; i++)
        {
            if (grid[i].IsEmpty) continue;
            if (grid[i].Id == ItemIds.FireClay && clay < 0) clay = i;
            else if (piece < 0 && Quenchable(grid[i].Id) && !IsCoated(grid[i])) piece = i;
            else return null;
        }
        if (piece < 0 || clay < 0) return null;
        take[piece] = take[clay] = 1;
        return new Recipe(0, Coated(grid[piece]) with { Count = 1 }, [grid[piece].Id, ItemIds.FireClay], ToolKind.None);
    }

    // ---------------- Was das Stück leistet ----------------

    private static readonly ConcurrentDictionary<(ushort, int, int, int), ToolInfo> Tools = new();

    /// <summary>Die Werte dieses Stücks: schärfer oder haltbarer. Ungehärtet genau die aus der Tabelle.</summary>
    internal static ToolInfo Adjust(ToolInfo tool, ItemStack s)
    {
        if ((s.Extra & HardMask) == 0 || MetalOf(s.Id) is not { } metal) return tool;
        var (p, l, t) = Marks(s.Extra);
        return p + l == 0 ? tool : Tools.GetOrAdd((s.Id, p, l, t), _ => ToolIn(tool, metal, p, l, t));
    }

    /// <summary>Diese Werkzeugwerte so oft gehärtet (auch für die Tabelle im Lexikon). Tempo hat nur, was überhaupt schneller ist als die Hand.</summary>
    public static ToolInfo ToolIn(ToolInfo tool, Metal metal, int power, int lasting, int tempers = 0)
    {
        float sharp = SharpIn(metal, power, tempers);
        return tool with
        {
            Speed = tool.Speed > 1 ? tool.Speed * sharp : tool.Speed,
            Damage = tool.Damage * sharp,
            Durability = System.Math.Max(1, (int)System.Math.Round(tool.Durability * (1 + Bonus(metal, lasting)))),
        };
    }

    private static float SharpIn(Metal metal, int power, int tempers) => 1 + Bonus(metal, power) * MathF.Pow(1 - TemperCost, tempers);

    /// <summary>Um so viel trifft dieses Stück härter als ein ungehärtetes, auch geworfen.</summary>
    public static float Sharpness(ItemStack s) =>
        (MetalOf(s.Id) is { } metal && MarksOf(s) is var (p, _, t) ? SharpIn(metal, p, t) : 1) * Sharpening.Factor(s);

    // ---------------- Anzeige ----------------

    /// <summary>„gehärtet“ (oder „gehärtet ×3“), dazu „angelassen“ und „mit Feuerton“; leer bei einem gewöhnlichen Stück.</summary>
    public static string Word(ItemStack s)
    {
        int n = Quenches(s);
        string word = n switch { 0 => "", 1 => "gehärtet", _ => $"gehärtet ×{n}" };
        if (MarksOf(s).Tempers > 0) word = $"{word}, angelassen";
        if (!IsCoated(s)) return word;
        return word.Length > 0 ? $"{word}, mit Feuerton" : "mit Feuerton";
    }

    /// <summary>„wird angelassen“, solange das Stück im Anlassbereich war und noch warm ist.</summary>
    public static string TemperText(ItemStack s) => Tempering(s) ? "wird angelassen" : "";

    /// <summary>Name mit Zustand: „Klinge, gehärtet“, dazu die Gefahr beim nächsten Abschrecken.</summary>
    public static string Named(string name, ItemStack s)
    {
        string shown = Word(s) is { Length: > 0 } word ? $"{name}, {word}" : name;
        if (Quenchable(s.Id) && ShatterChance(s) is > 0 and var risk) shown = $"{shown}, Bruchgefahr {risk * 100:0} %";
        return Sharpening.Level(s) is > 0 and var level ? $"{shown}, geschärft +{level} %" : shown; // Paket Tools
    }

    /// <summary>Was hinter den Werten steht, solange das Stück warm ist: „, 850 °C, glüht orange“; leer, wenn es kalt ist.</summary>
    public static string HeatNote(ItemStack s)
    {
        if (!HoldsHeat(s.Id) || (s.Extra & HeatMask) == 0) return "";
        string temper = TemperText(s);
        return $", {Heat.Text(TemperatureOf(s))}{(temper.Length > 0 ? ", " + temper : "")}";
    }

    /// <summary>Zeile im Fenster von Esse und Kochstelle: „Klinge, gehärtet: 240 °C, wird angelassen“.</summary>
    public static string Status(ItemStack s)
    {
        string temper = TemperText(s);
        return $"{Named(ItemRegistry.Get(s.Id).Name, s)}: {Heat.Text(TemperatureOf(s))}{(temper.Length > 0 ? ", " + temper : "")}";
    }

    // ---------------- Aussehen ----------------

    /// <summary>
    /// Wie dieses Stück aussieht, in einem Byte fürs Netz und die Netze der Gegenstände: Zustand (Bits 0–1), dazu wie stark es glüht
    /// (Bits 2–4, <see cref="Heat.GlowStep"/>). 0: wie der Gegenstand aus dem Katalog.
    /// </summary>
    public static byte Look(ItemStack s) => s.IsEmpty || !Heat.CarriesHeat(s.Id) ? (byte)0
        : (byte)((int)StateOf(s) | (s.Id is ItemIds.CrucibleMolten or Content.SteelIds.FullLadle ? 0 : Heat.GlowStep(Heat.Of(s)) << 2));

    /// <summary>Zustand und Glutstufe aus <see cref="Look"/>.</summary>
    public static (HardState State, int Glow) SplitLook(byte look) => ((HardState)(look & 3), look >> 2);

    /// <summary>Umkehrung von <see cref="Look"/>: ein Stück, das so aussieht, so kalt wie in dieser Glutstufe möglich.</summary>
    public static ItemStack Looking(ushort id, byte look)
    {
        var (state, glow) = SplitLook(look);
        var s = With(new ItemStack(id, 1), state);
        return glow == 0 ? s : Heat.With(s, Heat.GlowAt(glow));
    }

    /// <summary>Zusammengesetzt wie <see cref="Look"/>.</summary>
    public static byte LookOf(HardState state, int glow) => (byte)((int)state | glow << 2);
}
