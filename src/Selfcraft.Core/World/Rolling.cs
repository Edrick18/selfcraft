using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>Was das Walzwerk gerade walzt. Die Zahl steht im Spielstand und geht übers Netz: neue nur hinten anhängen.</summary>
public enum RollProgram : byte { Sheet, Rail, BoilerPlate, Tube, Rod }

/// <summary>Was das Walzwerk gerade tut.</summary>
public enum RollState : byte
{
    Empty,   // nichts darin
    Waiting, // es fehlen noch Barren
    TooCold, // das Stück ist abgekühlt und liegt fest
    Works,   // walzt, sobald die Welle dreht
    Blocked, // fertig, aber dahinter ist kein Platz
}

/// <summary>Was aus einem Barren wird, den man dem Walzwerk hinhält.</summary>
public enum RollFeed : byte { Lay, NoIngot, WrongMetal, TooCold, Busy }

/// <summary>Ein Programm mit einem Metall: was hineingeht und was hinten herauskommt.</summary>
public sealed record RollRecipe(RollProgram Program, Metal Metal, int InputCount, ushort Output, int OutputCount)
{
    public ushort Input => Metals.Ingot(Metal);
}

/// <summary>
/// Was alle vom Walzwerk sehen. Es geht als Zahl in <see cref="ItemStack.Extra"/> des ersten gezeigten Stapels übers Netz (<see cref="Rolling.Marker"/>);
/// den Weg innerhalb eines Stichs rechnet das Spiel mit der gemeldeten Leistung selbst.
/// </summary>
/// <param name="Pass">Der wievielte Stich läuft (0 bis <see cref="RollMotion.Passes"/>, das Letzte ist der Auslauf).</param>
/// <param name="Bars">So viele Barren liegen darin.</param>
/// <param name="Heat">Temperatur in Stufen zu <see cref="HeatStep"/> Grad.</param>
public readonly record struct RollView(RollProgram Program, RollState State, int Pass, int Bars, int Heat)
{
    public const int HeatStep = 25;

    public double Temperature => Heat * HeatStep;

    public int Pack() => (int)Program | (int)State << 3 | Pass << 6 | Bars << 10 | Heat << 13;

    public static RollView Unpack(int v) => new((RollProgram)(v & 7), (RollState)(v >> 3 & 7), v >> 6 & 15, v >> 10 & 7, v >> 13 & 127);
}

/// <summary>
/// Industrie, Gruppe „Walzwerk“: Zwischen zwei Walzen wird aus glühenden Barren Blech, Schienenprofil, Kesselblech und Stahlrohr. Kennungen ab
/// <see cref="BlockIds.RollingFrom"/>. Hier stehen Regeln und Zahlen (alle vorläufig, Claude), der Bewegungsablauf in <see cref="RollMotion"/>.
/// </summary>
public static class Rolling
{
    /// <summary>
    /// Walzwerk: die untere Hälfte mit Welle, unterer Walze und Rollgang in vier Richtungen (die erste ist der Gegenstand; sie zeigt dorthin, wo
    /// das Fertige herauskommt), dahinter die obere mit Anstellung und Handrad.
    /// </summary>
    public const ushort Mill = BlockIds.RollingFrom, MillTop = Mill + 4, MillEnd = Mill + 8;

    public static readonly ModernKind[] Kinds =
    [
        new(Mill, "rolling_mill", "Walzwerk")
        {
            Faced = true, Extra = MillEnd - Mill, Hardness = 4, Material = BlockMaterial.Stone, Tile = TileIron, Container = ContainerKind.RollingMill,
        },
    ];

    /// <summary>
    /// Kacheln der Gruppe: dunkles Gusseisen, seine bearbeiteten Kanten, blanker Walzenstahl und seine Stirn, Messing der Lager, Ziegelsockel und
    /// seine Rollschicht, Zunder in der Grube, Zahnrad, das rote Handrad, Fett; dann die Walzprodukte (Schiene, ihre Schnittfläche, Kesselblech,
    /// Rohr und sein Inneres), Schraubenköpfe und der Lack des Wendekastens.
    /// </summary>
    public const int TileIron = 0, TileEdge = 1, TileRoll = 2, TileRollEnd = 3, TileBrass = 4, TileBrick = 5, TileBrickTop = 6, TileScale = 7, TileGear = 8,
        TileWheel = 9, TileGrease = 10, TileRail = 11, TileCut = 12, TilePlate = 13, TileTube = 14, TileBore = 15, TileRivet = 16, TileCase = 17;

    /// <summary>Oberfläche der Gruppe (0–63).</summary>
    internal static int Tile(int k) => Modern.Tile(ModernGroup.Rolling, k);

    // ---------------- Block ----------------

    public static bool IsMill(ushort id) => id >= Mill && id < MillEnd;

    public static bool IsTop(ushort id) => id >= MillTop && id < MillEnd;

    /// <summary>Wo die untere Hälfte steht, zu der dieser Block gehört; nur sie hat Welle und Inhalt.</summary>
    public static BlockPos Foot(BlockPos pos, ushort id) => IsTop(id) ? pos.Offset(0, -1, 0) : pos;

    /// <summary>Der Platz hinter den Walzen, an dem das Fertige herauskommt.</summary>
    public static BlockPos Outlet(BlockPos foot, ushort id) => PowerNet.Step(foot, PowerNet.FacingDir(Facings.Of(id)));

    /// <summary>Hängt der Block an der Welle (nur die untere Hälfte)?</summary>
    public static bool HasShaft(ushort id) => id >= Mill && id < MillTop;

    /// <summary>Anschlüsse der Welle: quer zum Walzgut, an beiden Seiten. 0 für alles andere.</summary>
    public static int Ports(ushort id) => HasShaft(id) ? 0b11 << PowerNet.HammerShaftDir(id) : 0;

    /// <summary>So viel Kraft braucht es, während es walzt (Sägewerk 4, Hammerwerk 5, die Dampfmaschine gibt 24). Leer läuft es ohne Bedarf.</summary>
    public const int Demand = 10;

    /// <summary>Richtung beim Setzen: man steht vorn, wo die Barren hineingehen; liegt quer schon eine Welle, dreht es sich zu ihr.</summary>
    public static ushort MillFor(IBlockAccess world, BlockPos pos, int look)
    {
        foreach (int turn in (int[])[0, 1, 3, 2])
        {
            ushort id = Facings.Make(Mill, look + turn);
            for (int d = 0; d < 6; d++)
            {
                var n = PowerNet.Step(pos, d);
                if (PowerNet.Links(id, d, world.GetBlock(n.X, n.Y, n.Z))) return id;
            }
        }
        return Facings.Make(Mill, look);
    }

    // ---------------- Programme ----------------

    public static readonly RollProgram[] Programs = Enum.GetValues<RollProgram>();

    /// <summary>So viele Bleche, Schienen, Rohre und Stangen gibt ein Barren; so viele Barren braucht ein Kesselblech.</summary>
    public const int SheetsPerIngot = 1, RailsPerIngot = 2, TubesPerIngot = 2, IngotsPerBoilerPlate = 2, RodsPerIngot = 3;

    /// <summary>Aus diesen Metallen walzt es Blech, dazu aus Edelstahl und Messing, die nicht auf den Amboss gehören; Schiene, Kesselblech und Rohr gibt es nur aus Eisen und Stahl, die Stange nur aus Stahl.</summary>
    public static readonly Metal[] SheetMetals = [Metal.Copper, Metal.Bronze, Metal.Iron, Metal.Steel, Metal.BismuthBronze], HardMetals = [Metal.Iron, Metal.Steel];

    /// <summary>Alles, was das Walzwerk kann.</summary>
    public static IReadOnlyList<RollRecipe> Recipes => field ??=
    [
        .. SheetMetals.Select(m => new RollRecipe(RollProgram.Sheet, m, 1, Forging.Plate(m), SheetsPerIngot)),
        .. HardMetals.Select(m => new RollRecipe(RollProgram.Rail, m, 1, ItemIds.RailProfile, RailsPerIngot)),
        .. HardMetals.Select(m => new RollRecipe(RollProgram.BoilerPlate, m, IngotsPerBoilerPlate, ItemIds.BoilerPlate, 1)),
        .. HardMetals.Select(m => new RollRecipe(RollProgram.Tube, m, 1, ItemIds.SteelTube, TubesPerIngot)),
        new(RollProgram.Sheet, Metal.Stainless, 1, ItemIds.StainlessSheet, SheetsPerIngot),
        new(RollProgram.Sheet, Metal.Brass, 1, ItemIds.BrassSheet, SheetsPerIngot),
        new(RollProgram.Rod, Metal.Steel, 1, ItemIds.SteelRod, RodsPerIngot),
    ];

    public static RollRecipe? RecipeFor(RollProgram program, ushort ingot) =>
        Metals.IngotMetal(ingot) is { } metal ? Recipes.FirstOrDefault(r => r.Program == program && r.Metal == metal) : null;

    public static string Name(RollProgram p) => p switch
    {
        RollProgram.Sheet => "Blech",
        RollProgram.Rail => "Schiene",
        RollProgram.BoilerPlate => "Kesselblech",
        RollProgram.Rod => "Stange",
        _ => "Rohr",
    };

    /// <summary>Das Programm zu einer gespeicherten Einstellung; Unbekanntes gilt als Blech.</summary>
    public static RollProgram ProgramOf(int setting) => setting > 0 && setting < Programs.Length ? (RollProgram)setting : RollProgram.Sheet;

    /// <summary>Eine Rast weiter am Handrad.</summary>
    public static RollProgram Next(RollProgram p) => (RollProgram)(((int)p + 1) % Programs.Length);

    /// <summary>
    /// Darf man auf dieses Programm umstellen? Nicht, wenn ein Stück angefangen ist oder etwas Fertiges darin liegt, und nicht, wenn das neue
    /// Programm mit den Barren darin nichts anfangen kann.
    /// </summary>
    public static bool MaySwitch(RollProgram to, ItemStack inside, ItemStack ready, double progress) =>
        ready.IsEmpty && progress <= 0 && (inside.IsEmpty || RecipeFor(to, inside.Id) is { } r && inside.Count <= r.InputCount);

    // ---------------- Beschicken und Walzen ----------------

    /// <summary>
    /// Nimmt das Walzwerk diesen Barren? Von Hand, von Greifer, Band, Rutsche und Trichter gilt dasselbe: Er muss heiß genug zum Schmieden sein,
    /// zum Programm passen, und es darf nichts anderes zwischen den Walzen sein. <paramref name="inside"/>: die Barren darin,
    /// <paramref name="ready"/>: Fertiges, das noch nicht herauskonnte.
    /// </summary>
    public static RollFeed Feed(RollProgram program, ItemStack inside, ItemStack ready, double progress, ItemStack bar)
    {
        if (bar.IsEmpty || Metals.IngotMetal(bar.Id) is not { } metal) return RollFeed.NoIngot;
        if (RecipeFor(program, bar.Id) is not { } r) return RollFeed.WrongMetal;
        if (Heat.Of(bar) < Forging.WorkableFrom(metal)) return RollFeed.TooCold;
        return !ready.IsEmpty || progress > 0 || !inside.IsEmpty && (inside.Id != bar.Id || inside.Count >= r.InputCount) ? RollFeed.Busy : RollFeed.Lay;
    }

    /// <summary>Die Barren darin mit einem weiteren; die Temperatur gleicht sich aus.</summary>
    public static ItemStack Lay(ItemStack inside, ItemStack bar)
    {
        if (inside.IsEmpty) return bar.WithCount(1);
        double t = (Heat.Of(inside) * inside.Count + Heat.Of(bar)) / (inside.Count + 1);
        return Heat.With(inside.WithCount(inside.Count + 1), t);
    }

    public static RollState State(RollProgram program, ItemStack inside, ItemStack ready)
    {
        if (!ready.IsEmpty) return RollState.Blocked;
        if (inside.IsEmpty) return RollState.Empty;
        if (RecipeFor(program, inside.Id) is not { } r) return RollState.Waiting;
        if (Heat.Of(inside) < Forging.WorkableFrom(r.Metal)) return RollState.TooCold;
        return inside.Count < r.InputCount ? RollState.Waiting : RollState.Works;
    }

    // ---------------- Anzeige ----------------

    /// <summary>Der erste gezeigte Stapel: das Walzwerk selbst mit seinem Stand (<see cref="RollView"/>), dahinter kommt das Stück darin.</summary>
    public static ItemStack Marker(RollView view) => new(Mill, 1, 0, view.Pack());

    /// <summary>Der Stand aus dem, was der Server zeigt; ohne Meldung ein leeres Walzwerk mit dem ersten Programm.</summary>
    public static RollView View(IReadOnlyList<ItemStack>? shown) => shown is { Count: > 0 } && shown[0].Id == Mill ? RollView.Unpack(shown[0].Extra) : default;

    /// <summary>
    /// Die Zeile beim Anschauen: Programm, was es gerade tut und, solange die Welle steht, dass ihm die Kraft fehlt. <paramref name="speed"/>:
    /// wie schnell sich die Welle dreht.
    /// </summary>
    public static string Line(RollView view, double speed)
    {
        string power = speed > 0 ? "" : $" · die Welle steht, braucht {Demand} Kraft";
        string doing = view.State switch
        {
            RollState.Waiting => $"{view.Bars} von {IngotsPerBoilerPlate} Barren",
            RollState.TooCold => $"zu kalt ({view.Temperature:0} °C)",
            RollState.Blocked => "fertig, dahinter ist kein Platz",
            RollState.Works => view.Pass >= RollMotion.Passes ? "läuft aus" : $"Stich {view.Pass + 1} von {RollMotion.Passes}",
            _ => "leer",
        };
        return $"{Name(view.Program)} · {doing}{power}";
    }

    /// <summary>Zustand beim Anschauen: wohin es auswirft. Was es gerade tut, steht in <see cref="Line"/>.</summary>
    public static string Info(IBlockAccess world, BlockPos pos, ushort id) => IsMill(id) ? $"Wirft nach {Facings.Name(Facings.Of(id))} aus" : "";
}

/// <summary>Querschnitt und Länge des Stücks in Pixeln: Breite quer zum Walzgut, Dicke, Länge.</summary>
public readonly record struct RollShape(float Wide, float High, float Long);

/// <summary>
/// Bewegung im Walzwerk, für Server, Zeichner und Klang. In <see cref="Passes"/> Stichen geht das Stück zwischen den Walzen hindurch, hin und
/// zurück; vor jedem Stich stellt das Handrad die obere Walze tiefer. Die Zahl der Stiche ist ungerade: vorn hinein, hinten heraus. Danach läuft es aus.
/// </summary>
public static class RollMotion
{
    public const int Passes = 5;

    /// <summary>Sekunden bei voller Kraft: ein Stich mit dem Zustellen davor, der Auslauf nach dem letzten, und alles zusammen.</summary>
    public const double PassSeconds = 1.5, ExitSeconds = 0.5, Seconds = Passes * PassSeconds + ExitSeconds;

    /// <summary>Dieser Teil eines Stichs gehört dem Zustellen: Die Walzen kehren um und rücken zusammen, dann erst greifen sie.</summary>
    public const float SetShare = 0.22f;

    /// <summary>So weit läuft das fertige Stück noch nach hinten (Pixel).</summary>
    public const float ExitTravel = 3;

    /// <summary>Halbmesser der Walzen (Pixel), von ihm hängt ab, wie weit sie sich je Stich drehen.</summary>
    public const float Radius = 5;

    /// <summary>Der wievielte Stich bei diesem Fortschritt (0 bis 1) läuft; <see cref="Passes"/> ist der Auslauf.</summary>
    public static int PassAt(double progress) => System.Math.Clamp((int)(progress * Seconds / PassSeconds + 1e-9), 0, Passes);

    /// <summary>Bei welchem Fortschritt dieser Stich beginnt (Passes + 1: das Ende).</summary>
    public static double StartOf(int pass) => pass > Passes ? 1 : pass * PassSeconds / Seconds;

    /// <summary>Welcher Stich, wie weit ist zugestellt und wie weit ist das Stück hindurch (je 0 bis 1).</summary>
    public static (int Pass, float Set, float Through) At(double progress)
    {
        int pass = PassAt(progress);
        double share = pass >= Passes ? (progress - StartOf(Passes)) * Seconds / ExitSeconds : (progress - StartOf(pass)) * Seconds / PassSeconds;
        float t = (float)System.Math.Clamp(share, 0, 1);
        if (pass >= Passes) return (pass, 1, t);
        return t < SetShare ? (pass, Smooth(t / SetShare), 0) : (pass, 1, Smooth((t - SetShare) / (1 - SetShare)));
    }

    /// <summary>Anlaufen und Auslaufen etwas weicher als gleichmäßig.</summary>
    private static float Smooth(float t) => t * 0.55f + t * t * (3 - 2 * t) * 0.45f;

    /// <summary>Läuft das Stück in diesem Stich nach hinten (+1) oder zurück nach vorn (−1)?</summary>
    public static int Way(int pass) => pass >= Passes || (pass & 1) == 0 ? 1 : -1;

    private static readonly RollShape[][] Shapes =
    [
        [new(3.4f, 3f, 6.2f), new(4f, 2.4f, 6.6f), new(4.8f, 1.9f, 7f), new(5.8f, 1.5f, 7.4f), new(6.8f, 1.1f, 8.6f), new(7.6f, 0.7f, 11f)],
        [new(3.4f, 3f, 6.2f), new(3.3f, 2.8f, 6.8f), new(3.2f, 2.65f, 7.7f), new(3.1f, 2.5f, 8.9f), new(3.05f, 2.4f, 10.2f), new(3f, 2.3f, 11.6f)],
        [new(7f, 3f, 6.2f), new(7.3f, 2.7f, 6.6f), new(7.6f, 2.4f, 7.2f), new(7.9f, 2.1f, 8f), new(8.2f, 1.8f, 9.2f), new(8.5f, 1.5f, 10.8f)],
        [new(3.4f, 3f, 6.2f), new(3.6f, 2.8f, 6.6f), new(3.4f, 2.65f, 7.4f), new(3.1f, 2.5f, 8.6f), new(2.7f, 2.4f, 10f), new(2.3f, 2.3f, 11.6f)],
        [new(3.4f, 3f, 6.2f), new(3.4f, 2.8f, 6.8f), new(3f, 2.6f, 7.8f), new(2.6f, 2.4f, 9f), new(2.2f, 2.1f, 10.4f), new(1.8f, 1.8f, 11.8f)],
    ];

    /// <summary>Wie das Stück nach so vielen Stichen aussieht: mit jedem flacher und länger.</summary>
    public static RollShape Shape(RollProgram program, int passes) => Shapes[(int)program][System.Math.Clamp(passes, 0, Passes)];

    /// <summary>Walzspalt in Pixeln: so hoch wie das Stück nach dem Stich, für den er gestellt ist.</summary>
    public static float Gap(RollProgram program, int pass) => Shape(program, System.Math.Min(pass, Passes - 1) + 1).High;

    /// <summary>
    /// Wo das Stück liegt (Pixel ab der Walzenmitte, + ist hinten): der Teil, der noch durch den Spalt muss, mit dem alten Querschnitt, und der
    /// Teil, der schon hindurch ist, mit dem neuen. Beide stoßen im Spalt aneinander.
    /// </summary>
    public static ((float From, float To) Before, (float From, float To) After) Piece(RollProgram program, int pass, float through)
    {
        if (pass >= Passes)
        {
            float at = through * ExitTravel;
            return ((at, at), (at, at + Shape(program, Passes).Long));
        }
        float left = Shape(program, pass).Long * (1 - through), done = Shape(program, pass + 1).Long * through;
        return Way(pass) > 0 ? ((-left, 0), (0, done)) : ((0, left), (-done, 0));
    }

    /// <summary>Wie weit das Fertige im Auslauf liegt, wenn es nicht hinauskann: sein hinteres Ende stößt an die Blockgrenze.</summary>
    public static float Held(RollProgram program) => System.Math.Min(1, (7.9f - Shape(program, Passes).Long) / ExitTravel);

    /// <summary>Drehung der unteren Walze (Bogenmaß, + treibt nach hinten), während das Stück um <paramref name="through"/> weiterkommt.</summary>
    public static float Turn(RollProgram program, int pass, float through) =>
        Way(pass) * (pass >= Passes ? ExitTravel : Shape(program, pass + 1).Long) * through / Radius;
}
