using System.Collections.Concurrent;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Wie weit ein Stück aus Eisen oder Stahl gehärtet ist.</summary>
public enum HardState : byte
{
    /// <summary>wie es vom Amboss kommt</summary>
    Plain = 0,
    /// <summary>aus der Glut abgeschreckt: scharf, aber spröde</summary>
    Brittle = 1,
    /// <summary>abgeschreckt und angelassen: scharf und zäh</summary>
    Hardened = 2,
}

/// <summary>Was das Wasser aus dem heißen Stück gemacht hat.</summary>
public enum QuenchResult : byte
{
    /// <summary>nur abgekühlt (kein Stück zum Härten, oder die Glut war zu schwach)</summary>
    Cooled,
    /// <summary>hart geworden</summary>
    Hard,
    /// <summary>hart geworden, aber gerissen: Es war zu heiß</summary>
    Cracked,
}

/// <summary>
/// Härten: Werkzeug, Klingen und Waffen aus Eisen und Stahl werden hart, wenn man sie orange glühend in Wasser taucht. Hart ist scharf, aber
/// spröde; erst das Anlassen (noch einmal sanft erwärmen, ohne dass es glüht) macht das Stück scharf und haltbar. Glüht es danach wieder,
/// ist die Härte weg. Der Zustand steht zusammen mit der Temperatur in <see cref="ItemStack.Extra"/>: So übersteht er Truhe, Boden, Lager und
/// Spielstand, und <see cref="ItemStack.Data"/> bleibt die Abnutzung. Was ein Stück leistet, fragt man über <see cref="ItemRegistry.Tool(ItemStack)"/>
/// und <see cref="ItemRegistry.Durability(ItemStack)"/>, nie über die Kennung. Alle Zahlen sind vorläufig (Entwurf von Claude).
/// </summary>
public static class Hardening
{
    /// <summary>
    /// In diesem Bereich wird das Stück im Wasser hart, es „glüht orange“ (<see cref="Heat.GlowText"/>). Darunter geschieht nichts, darüber
    /// bekommt es Risse.
    /// </summary>
    public const double QuenchFrom = 800, QuenchTo = 950;

    /// <summary>Ab hier lässt man an; sobald das Stück wieder glüht (<see cref="SoftenFrom"/>), ist die Härte weg.</summary>
    public const double TemperFrom = 200, SoftenFrom = Heat.GlowFrom;

    /// <summary>So viele Sekunden dauert das Anlassen in diesem Bereich.</summary>
    public const double TemperSeconds = 15;

    /// <summary>Haltbarkeit eines spröden und eines rissigen Stücks, als Anteil. Beides zusammen malgenommen.</summary>
    public const float BrittleLasts = 0.6f, CrackedLasts = 0.7f;

    /// <summary>Um so viel schärfer wird das Metall (Tempo und Schaden), und um so viel länger hält es angelassen.</summary>
    public static float Gain(Metal m) => m == Metal.Steel ? 0.25f : 0.1f;

    /// <summary>
    /// Weitere Stücke aus Eisen oder Stahl, die kein Werkzeug sind und trotzdem gehärtet werden (Federn, Läufe): eine Zeile mit Kennung und Metall
    /// reicht, <see cref="ItemStack.Extra"/> muss dafür frei sein. Sie tragen dann Hitze, lassen sich in der Esse erhitzen, abschrecken und
    /// anlassen; ob sie gehärtet sind, sagt <see cref="StateOf"/>.
    /// </summary>
    private static readonly (ushort Id, Metal Metal)[] MoreParts = [];

    // ---------------- Welche Stücke ----------------

    private enum Sort : byte { None, Hot, Iron, Steel }

    /// <summary>Je Kennung: trägt Hitze, oder lässt sich härten. Einmal aufgebaut, der Hitzetakt fragt jedes Feld jeder Truhe danach.</summary>
    private static readonly Lazy<Sort[]> Sorts = new(() =>
    {
        var sorts = new Sort[ushort.MaxValue + 1];
        static Sort Of(Metal m, bool hardens) => hardens && m == Metal.Iron ? Sort.Iron : hardens && m == Metal.Steel ? Sort.Steel : Sort.Hot;
        foreach (var m in ToolMaterials.All)
        foreach (var part in ToolMaterials.Shapes.Keys)
            if (ToolMaterials.Id(m.Metal, part) is not 0 and var id) sorts[id] = Of(m.Metal, part is not (MaterialPart.Tongs or MaterialPart.HeavyTongs));
        foreach (var m in ProspectItems.HammerMetals) sorts[ProspectItems.HammerOf(m)] = Of(m, true);
        foreach (var m in Boards.SawMetals) sorts[Boards.SawOf(m)] = Of(m, true); // gehärtet wird die fertige Säge, nicht das Blatt allein
        foreach (var (id, m) in MoreParts) sorts[id] = Of(m, true);
        foreach (var m in Content.ToolItems.Metals4) sorts[Content.ToolItems.ShearsOf(m)] = sorts[Content.ToolItems.WrenchOf(m)] = Of(m, true); // Paket Tools
        foreach (var (head, tool, _, _) in Content.ToolHeads.All) sorts[head] = sorts[tool]; // der Kopf hält Hitze und Härtung
        return sorts;
    });

    /// <summary>Trägt dieses fertige Stück seine Hitze in <see cref="ItemStack.Extra"/>: alles, was als Werkzeug oder Waffe vom Amboss oder aus der Form kommt.</summary>
    public static bool HoldsHeat(ushort id) => Sorts.Value[id] != Sort.None;

    /// <summary>Lässt sich das härten: Werkzeug und Waffen aus Eisen und Stahl, keine Zangen.</summary>
    public static bool Hardenable(ushort id) => Sorts.Value[id] >= Sort.Iron;

    /// <summary>Eisen oder Stahl, wenn es sich härten lässt, sonst null.</summary>
    public static Metal? MetalOf(ushort id) => Sorts.Value[id] switch { Sort.Iron => Metal.Iron, Sort.Steel => Metal.Steel, _ => null };

    // ---------------- Zustand in Extra: Temperatur (12 Bit), Zustand (2), Risse (1), Fortschritt beim Anlassen (8) ----------------

    private const int HeatMask = 0xFFF, StateShift = 12, CrackBit = 1 << 14, TemperShift = 16, TemperFull = 255;

    public static double TemperatureOf(ItemStack s) => (s.Extra & HeatMask) is > 0 and var t ? t : Heat.Ambient;

    internal static ItemStack WithTemperature(ItemStack s, double t) =>
        s with { Extra = s.Extra & ~HeatMask | (t < Heat.ColdBelow ? 0 : System.Math.Min(HeatMask, (int)System.Math.Round(t))) };

    public static HardState StateOf(ItemStack s) => s.IsEmpty || !Hardenable(s.Id) ? HardState.Plain : (HardState)System.Math.Min(2, s.Extra >> StateShift & 3);

    public static bool IsCracked(ItemStack s) => !s.IsEmpty && (s.Extra & CrackBit) != 0 && Hardenable(s.Id);

    /// <summary>Wie weit das Anlassen ist, 0 bis 1.</summary>
    public static double TemperOf(ItemStack s) => StateOf(s) == HardState.Brittle ? (s.Extra >> TemperShift & TemperFull) / (double)TemperFull : 0;

    /// <summary>Hart, aber noch nicht angelassen: gehört noch einmal auf ein sanftes Feuer.</summary>
    public static bool WantsTemper(ItemStack s) => StateOf(s) == HardState.Brittle;

    /// <summary>
    /// Dasselbe Stück in diesem Zustand, mit derselben Temperatur. Wie weit es abgenutzt ist, bleibt im Verhältnis gleich: So zerbricht nichts beim
    /// Härten, und neu wird dabei auch nichts.
    /// </summary>
    public static ItemStack With(ItemStack s, HardState state, bool cracked)
    {
        if (!Hardenable(s.Id)) return s;
        int before = ItemRegistry.Durability(s);
        var changed = s with { Extra = s.Extra & HeatMask | (int)state << StateShift | (cracked ? CrackBit : 0) };
        int after = ItemRegistry.Durability(changed);
        return s.Data <= 0 || before <= 0 ? changed
            : changed with { Data = System.Math.Clamp((int)System.Math.Round(s.Data * (double)after / before), 1, System.Math.Max(1, after - 1)) };
    }

    // ---------------- Abschrecken und Anlassen ----------------

    /// <summary>
    /// Das Stück kommt ins Wasser: Was dabei aus ihm wird, noch mit seiner Temperatur. Nur die Glut entscheidet, nicht das Glück, und ganz verloren ist
    /// es nie.
    /// </summary>
    public static QuenchResult Quench(ref ItemStack s)
    {
        double t = Heat.Of(s);
        if (s.IsEmpty || !Hardenable(s.Id) || t < QuenchFrom) return QuenchResult.Cooled;
        bool cracks = t >= QuenchTo;
        s = With(s, HardState.Brittle, cracks || IsCracked(s));
        return cracks ? QuenchResult.Cracked : QuenchResult.Hard;
    }

    /// <summary>
    /// Nach <paramref name="dt"/> Sekunden bei seiner Temperatur: Ein hartes Stück wird zwischen <see cref="TemperFrom"/> und <see cref="SoftenFrom"/>
    /// angelassen; erhitzt man es weiter, bis es glüht, verliert es die Härte.
    /// </summary>
    internal static ItemStack Soak(ItemStack s, double dt, bool heating)
    {
        if (StateOf(s) is not (var state and not HardState.Plain)) return s;
        double t = TemperatureOf(s);
        if (t >= SoftenFrom) return heating ? With(s, HardState.Plain, IsCracked(s)) : s;
        if (state != HardState.Brittle || t < TemperFrom) return s;
        int done = (s.Extra >> TemperShift & TemperFull) + System.Math.Max(1, (int)System.Math.Round(dt / TemperSeconds * TemperFull));
        return done >= TemperFull ? With(s, HardState.Hardened, IsCracked(s)) : s with { Extra = s.Extra & ~(TemperFull << TemperShift) | done << TemperShift };
    }

    /// <summary>
    /// So heiß wird, was auf einer Kochstelle (Feuerstelle, Herd) liegt, wenn das Feuer <paramref name="fire"/> Grad hat: über Holz richtig zum
    /// Anlassen, über Kohle glüht es wieder.
    /// </summary>
    public static double OnFire(double fire) => System.Math.Max(System.Math.Min(fire, 250), fire * 0.36);

    // ---------------- Was das Stück leistet ----------------

    private static float Lasts(Metal m, HardState state, bool cracked) =>
        (state switch { HardState.Brittle => BrittleLasts, HardState.Hardened => 1 + Gain(m), _ => 1 }) * (cracked ? CrackedLasts : 1);

    private static readonly ConcurrentDictionary<(ushort, HardState, bool), ToolInfo> Tools = new();

    /// <summary>Die Werte dieses Stücks: scharf und spröde, gehärtet, rissig. Ungehärtet genau die aus der Tabelle.</summary>
    internal static ToolInfo Adjust(ToolInfo tool, ItemStack s)
    {
        if (s.Extra >> StateShift == 0 || MetalOf(s.Id) is not { } metal) return tool;
        var (state, cracked) = (StateOf(s), IsCracked(s));
        if (state == HardState.Plain && !cracked) return tool;
        return Tools.GetOrAdd((s.Id, state, cracked), _ => ToolIn(tool, metal, state, cracked));
    }

    /// <summary>Diese Werkzeugwerte in diesem Zustand (auch für die Tabelle im Lexikon). Tempo hat nur, was überhaupt schneller ist als die Hand.</summary>
    public static ToolInfo ToolIn(ToolInfo tool, Metal metal, HardState state, bool cracked = false)
    {
        float sharp = SharpIn(metal, state);
        return tool with
        {
            Speed = tool.Speed > 1 ? tool.Speed * sharp : tool.Speed,
            Damage = tool.Damage * sharp,
            Durability = System.Math.Max(1, (int)System.Math.Round(tool.Durability * Lasts(metal, state, cracked))),
        };
    }

    private static float SharpIn(Metal metal, HardState state) => state == HardState.Plain ? 1 : 1 + Gain(metal);

    /// <summary>Um so viel trifft dieses Stück härter als ein ungehärtetes, auch geworfen.</summary>
    public static float Sharpness(ItemStack s) => (MetalOf(s.Id) is { } metal ? SharpIn(metal, StateOf(s)) : 1) * Sharpening.Factor(s);

    // ---------------- Anzeige ----------------

    /// <summary>„spröde“, „gehärtet“, dazu „rissig“; leer bei einem gewöhnlichen Stück.</summary>
    public static string Word(ItemStack s)
    {
        string word = StateOf(s) switch { HardState.Brittle => "spröde", HardState.Hardened => "gehärtet", _ => "" };
        return !IsCracked(s) ? word : word.Length > 0 ? word + ", rissig" : "rissig";
    }

    /// <summary>Welche Farbe der Stahl beim Anlassen schon hat; leer, solange er noch blank ist.</summary>
    public static string TemperText(ItemStack s) => TemperOf(s) switch
    {
        <= 0 => "",
        < 0.4 => "läuft strohgelb an",
        < 0.75 => "läuft purpurn an",
        _ => "läuft blau an",
    };

    /// <summary>Name mit Zustand: „Eisenschwert, gehärtet“.</summary>
    public static string Named(string name, ItemStack s)
    {
        string shown = Word(s) is { Length: > 0 } word ? $"{name}, {word}" : name;
        return Sharpening.Level(s) is > 0 and var level ? $"{shown}, geschärft +{level} %" : shown; // Paket Tools
    }

    /// <summary>Was hinter den Werten steht, solange das Stück warm ist: „, 850 °C, glüht orange“; leer, wenn es kalt ist.</summary>
    public static string HeatNote(ItemStack s)
    {
        if (!HoldsHeat(s.Id) || (s.Extra & HeatMask) == 0) return "";
        string temper = TemperText(s);
        return $", {Heat.Text(TemperatureOf(s))}{(temper.Length > 0 ? ", " + temper : "")}";
    }

    /// <summary>Zeile im Fenster von Esse und Kochstelle: „Eisenschwert, spröde: 240 °C, läuft purpurn an“.</summary>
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
        : (byte)((int)StateOf(s) | (s.Id == ItemIds.CrucibleMolten ? 0 : Heat.GlowStep(Heat.Of(s)) << 2));

    /// <summary>Zustand und Glutstufe aus <see cref="Look"/>.</summary>
    public static (HardState State, int Glow) SplitLook(byte look) => ((HardState)(look & 3), look >> 2);

    /// <summary>Umkehrung von <see cref="Look"/>: ein Stück, das so aussieht, so kalt wie in dieser Glutstufe möglich.</summary>
    public static ItemStack Looking(ushort id, byte look)
    {
        var (state, glow) = SplitLook(look);
        var s = With(new ItemStack(id, 1), state, cracked: false);
        return glow == 0 ? s : Heat.With(s, Heat.GlowAt(glow));
    }

    /// <summary>Zusammengesetzt wie <see cref="Look"/>.</summary>
    public static byte LookOf(HardState state, int glow) => (byte)((int)state | glow << 2);
}
