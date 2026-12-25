using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Eine Vorlage am Amboss (Umbau Schritt 3): welche Höhe an Würfeln jedes der 16 × 16 Felder am Ende haben muss, aus welchem
/// Metall und was herauskommt. Ein Barren bringt <see cref="Forging.VoxelsPerIngot"/> Würfel mit.
/// </summary>
public sealed class SmithRecipe
{
    public required int Id { get; init; }
    public required Metal Metal { get; init; }

    /// <summary>Aus einer Luppe statt aus Barren (Eisen).</summary>
    public bool FromBloom { get; init; }

    /// <summary>Vintage-Treue 7, Teil 4c: aus Blasenstahl (Schlacke abschlagen, wie bei der Luppe).</summary>
    public bool FromBlister { get; init; }

    public required ItemStack Output { get; init; }

    /// <summary>Soll-Höhe je Feld, Index y × 16 + x.</summary>
    public required byte[] Heights { get; init; }

    public int Volume => Heights.Sum(h => h);

    /// <summary>So viele Barren braucht es mindestens (bei einer Luppe: die Luppe allein).</summary>
    public int Ingots => FromBloom || FromBlister ? 0 : (Volume + Forging.VoxelsPerIngot - 1) / Forging.VoxelsPerIngot;

    public ushort Input => FromBloom ? ItemIds.Bloom : FromBlister ? ItemIds.BlisterSteel : Metals.Ingot(Metal);

    public int Height(int x, int y) => Heights[y * Forging.Size + x];

    public string Name => ItemRegistry.Get(Output.Id).Name;
}

/// <summary>Was man mit dem Hammer am Werkstück tut.</summary>
public enum SmithMode : byte
{
    Hit = 0,    // Schlagen: drückt die Würfel in einem 3 × 3-Feld flacher, das Metall weicht zur Seite aus
    Upset = 1,  // Stauchen: schiebt den obersten Würfel eines Feldes um eins in eine Richtung
    Split = 2,  // Trennen: schlägt den getroffenen Würfel ab (Metall ist verloren), was darüber liegt, rutscht nach
    Auto = 3,   // Von selbst: Taste halten, der Server wählt jeden Schlag (AutoWork)
}

/// <summary>
/// Schmieden mit Würfeln wie in Vintage Story. Das Werkstück liegt auf dem Amboss als Höhenfeld aus 16 × 16 Säulen (höchstens
/// <see cref="MaxHeight"/> Würfel hoch). Ein Barren bringt 7 × 3 × 2 Würfel mit, eine Luppe einen unregelmäßigen Klumpen.
/// Schlagen, Stauchen und Trennen wirken nur, solange das Metall heiß genug ist (<see cref="WorkableFrom"/>).
/// Gleicht das Stück der Vorlage, ist es fertig. Ein angefangenes Stück ist ein eigener Gegenstand („Schmiedestück“), der die
/// Kennung seines Standes und seine Temperatur in <see cref="ItemStack.Data"/> trägt; den Stand selbst hebt der Server auf.
/// Alle Zahlen und Formen sind vorläufig (Entwurf von Claude).
/// </summary>
public static class Forging
{
    public const int Size = 16;
    public const int MaxHeight = 6;
    public const int VoxelsPerIngot = 42;

    /// <summary>Der Hammer nutzt sich bei jedem dritten wirksamen Schlag um eins ab (ein Kupferhammer hält so etwa 450 Schläge).</summary>
    public const int BlowsPerWear = 3;

    /// <summary>Wo ein Barren auf dem Amboss liegt: 7 × 3 Felder, 2 Würfel hoch.</summary>
    public const int IngotX0 = 5, IngotX1 = 11, IngotY0 = 6, IngotY1 = 8, IngotHeight = 2;

    /// <summary>Ab dieser Temperatur lässt sich das Metall schmieden: die Hälfte des Schmelzpunkts.</summary>
    public static double WorkableFrom(Metal m) => Heat.MeltPoint(m) * 0.5;

    /// <summary>So viele Grad darf ein Stück in der Esse noch unter der Glut liegen, damit es als durchgeglüht gilt.</summary>
    public const double GlowedThroughWithin = 100;

    /// <summary>
    /// Ist das Stück im Feld „Erhitzen“ durchgeglüht, sodass ein Greifer oder Trichter es holen darf: schmiedbar und fast so heiß wie die
    /// Glut? Früher geholt wäre es auf dem Amboss gleich wieder zu kalt.
    /// </summary>
    public static bool GlowedThrough(ItemStack s, double fire) => Hardening.Hardenable(s.Id) ? Heat.Of(s) >= Hardening.QuenchFrom + 25 : // fertiges Werkzeug: gleich zum Abschrecken, sonst wird es zu heiß
        HeatMetal(s.Id) is { } metal && Heat.Of(s) is var t && t >= WorkableFrom(metal) && t >= fire - GlowedThroughWithin;

    public static bool InIngot(int x, int y) => x >= IngotX0 && x <= IngotX1 && y >= IngotY0 && y <= IngotY1;

    // ---------------- Gegenstände ----------------

    /// <summary>Das angefangene Schmiedestück aus diesem Metall.</summary>
    public static ushort PieceItem(Metal m) => ToolMaterials.Id(m, MaterialPart.Piece);

    /// <summary>Metall eines angefangenen Schmiedestücks, sonst null.</summary>
    public static Metal? PieceMetal(ushort id) => ToolMaterials.Of(id) is (var m, MaterialPart.Piece) ? m : null;

    public static bool IsPiece(ushort id) => PieceMetal(id) is not null;

    /// <summary>Blech aus diesem Metall (für Rüstung und Maschinen).</summary>
    public static ushort Plate(Metal m) => ToolMaterials.Id(m, MaterialPart.Plate);

    /// <summary>Welches Metall man aus dem Gegenstand schmieden kann: Barren der Werkzeugmetalle, Luppe (Eisen), Schmiedestück.</summary>
    public static Metal? SmithMetal(ushort id)
    {
        if (id == ItemIds.Bloom) return Metal.Iron;
        if (id == ItemIds.BlisterSteel) return Metal.Steel;
        if (PieceMetal(id) is { } p) return p;
        return Metals.IngotMetal(id) is { } m && m is not (Metal.Tin or Metal.Gold or Metal.Stainless or Metal.Lead or Metal.Brass) ? m : null;
    }

    /// <summary>Darf auf den Amboss?</summary>
    public static bool IsSmithable(ushort id) => SmithMetal(id) is not null;

    /// <summary>
    /// Welches Metall man im Feld „Erhitzen“ der Esse zum Glühen bringt: alles Schmiedbare, dazu Edelstahl und Messing, die danach ins Walzwerk
    /// kommen (<see cref="Rolling"/>; für den Amboss ist das eine zu zäh, das andere zu brüchig), und fertiges Werkzeug aus Eisen und Stahl zum Härten (<see cref="Hardening"/>).
    /// </summary>
    public static Metal? HeatMetal(ushort id) => SmithMetal(id) ?? Hardening.MetalOf(id) ?? (id == ItemIds.StainlessIngot ? Metal.Stainless : id == ItemIds.BrassIngot ? Metal.Brass : null);

    /// <summary>
    /// Das fertige Stück, so heiß wie das Schmiedestück zuletzt war. Kleinteile, Rüstung und dünnes Blech kühlen gleich aus, alles andere trägt seine
    /// Hitze weiter (<see cref="Heat.CarriesHeat"/>).
    /// </summary>
    public static ItemStack Finished(SmithRecipe r, double temperature) => RollingItems.IsRolled(r.Output.Id) ? r.Output : Heat.With(r.Output, temperature);

    /// <summary>
    /// Kommt an dieses Stück noch ein Stiel? Wer Werkzeug oder eine Waffe vom Amboss oder aus der Gussform nimmt, braucht dafür einen Stock.
    /// Zange und Meißel sind ganz aus Metall.
    /// </summary>
    public static bool NeedsHandle(ushort id) => ItemRegistry.Tool(id)?.Kind is ToolKind.Pickaxe or ToolKind.Axe or ToolKind.Shovel or ToolKind.Hoe or ToolKind.Knife
        or ToolKind.Sword or ToolKind.Hammer or ToolKind.Scythe or ToolKind.Spear or ToolKind.GeoHammer;

    /// <summary>Was mit dem glühenden Metall geht.</summary>
    public static string WorkWord(Metal m) => m is Metal.Stainless or Metal.Brass ? "walzbar" : "schmiedbar";

    /// <summary>Daten des Schmiedestücks: Temperatur in den unteren 12 Bit (0 = kalt), Kennung des Standes darüber.</summary>
    public static int PackPiece(int pieceId, double temperature) =>
        pieceId << 12 | (temperature < Heat.ColdBelow ? 0 : System.Math.Clamp((int)System.Math.Round(temperature), 0, 4095));

    public static int PieceId(ItemStack s) => s.Data >> 12;

    public static double PieceTemperature(ItemStack s) => (s.Data & 0xFFF) is var t and > 0 ? t : Heat.Ambient;

    // ---------------- Vorlagen ----------------

    /// <summary>
    /// Höhenfelder in der Reihenfolge von <see cref="MetalTool"/>, je 16 Zeilen zu 16 Zeichen ('.' = leer, Ziffer = Höhe). Jedes kommt mit einem
    /// Barren aus (höchstens <see cref="VoxelsPerIngot"/> Würfel), wie in Vintage Story.
    /// </summary>
    private static readonly string[][] ToolShapes =
    [
        [ // Spitzhacke: zwei Spitzen, in der Mitte das dicke Auge für den Stiel
            "................",
            "................",
            "................",
            ".....111111.....",
            "...1111111111...",
            "..11..2222..11..",
            ".1....2222....1.",
            "................",
            "................",
            "................",
            "................",
            "................",
            "................",
            "................",
            "................",
            "................",
        ],
        [ // Beil: Schneide rechts, Auge links
            "................",
            "................",
            "................",
            ".........111....",
            "........1111....",
            "...222111111....",
            "...222111111....",
            "........1111....",
            ".........111....",
            "................",
            "................",
            "................",
            "................",
            "................",
            "................",
            "................",
        ],
        [ // Schaufel: Tülle oben, Blatt darunter
            "................",
            "................",
            "................",
            "......22........",
            "......22........",
            "....111111......",
            "....111111......",
            "....111111......",
            "....111111......",
            ".....1111.......",
            "......11........",
            "................",
            "................",
            "................",
            "................",
            "................",
        ],
        [ // Hacke: Tülle, breites Blatt
            "................",
            "................",
            "................",
            "................",
            ".......22.......",
            ".......22.......",
            "..111111111111..",
            "..111111111111..",
            "...1111111111...",
            "................",
            "................",
            "................",
            "................",
            "................",
            "................",
            "................",
        ],
        [ // Messer: Klinge und dicke Angel
            "................",
            ".......1........",
            ".......11.......",
            ".......11.......",
            ".......11.......",
            ".......11.......",
            ".......11.......",
            ".......11.......",
            ".......11.......",
            ".......11.......",
            ".......11.......",
            ".......22.......",
            ".......22.......",
            ".......22.......",
            "................",
            "................",
        ],
        [ // Schwert: lange Klinge, Parierstange, Griff
            ".......1........",
            ".......11.......",
            ".......11.......",
            ".......11.......",
            ".......11.......",
            ".......11.......",
            ".......11.......",
            ".......11.......",
            ".......11.......",
            ".......11.......",
            ".......11.......",
            ".......11.......",
            "....11122111....",
            ".......22.......",
            ".......22.......",
            "................",
        ],
        [ // Hammer: dicker Kopf
            "................",
            "................",
            "................",
            "................",
            "................",
            ".....22222......",
            ".....22222......",
            ".....22222......",
            ".....22222......",
            "................",
            "................",
            "................",
            "................",
            "................",
            "................",
            "................",
        ],
    ];

    /// <summary>Blech: eine Lage, 12 × 7 Felder, zwei Barren wie in Vintage Story (seit Amboss-Umbau, Teil E; vorher ein Barren).</summary>
    private static readonly string[] PlateShape = Rect(2, 4, 13, 10, '1');

    public const int ArrowheadsPerIngot = 9; // Vintage Story ebenso

    /// <summary>Rüstungs-Baukasten: so viele Barren stecken in einem Bund Kettenringe, wie in Vintage Story. Ein Satz Kette sind 20 Bund.</summary>
    public const int IngotsPerChainRings = 2;

    /// <summary>Rüstungs-Baukasten: so viele Bund Metallplättchen gibt ein Barren. Vier Bund sind eine Schuppe oder Lamelle in Vintage Story.</summary>
    public const int PlateletsPerIngot = 4;

    /// <summary>Sieben Drahtringe in drei Reihen, versetzt wie im Kettengeflecht.</summary>
    private static string[] ChainRingsShape =>
    [
        "................",
        "....11....11....",
        "...1..1..1..1...",
        "...1..1..1..1...",
        "....11....11....",
        "................",
        "..11...11...11..",
        ".1..1.1..1.1..1.",
        ".1..1.1..1.1..1.",
        "..11...11...11..",
        "................",
        "....11....11....",
        "...1..1..1..1...",
        "...1..1..1..1...",
        "....11....11....",
        "................",
    ];

    /// <summary>Sechs kleine Plättchen in zwei Reihen.</summary>
    private static string[] PlateletsShape =>
    [
        "................",
        "................",
        "................",
        "................",
        "..111..111..111.",
        "..111..111..111.",
        "................",
        "................",
        "................",
        "..111..111..111.",
        "..111..111..111.",
        "................",
        "................",
        "................",
        "................",
        "................",
    ];

    /// <summary>Neun kleine Spitzen in drei Reihen.</summary>
    private static string[] ArrowheadsShape =>
    [
        "................",
        "................",
        "................",
        "...1...1...1....",
        "..111.111.111...",
        "................",
        "...1...1...1....",
        "..111.111.111...",
        "................",
        "...1...1...1....",
        "..111.111.111...",
        "................",
        "................",
        "................",
        "................",
        "................",
    ];

    /// <summary>Speerblatt wie ein Lorbeerblatt mit Tülle.</summary>
    private static string[] SpearBladeShape =>
    [
        "................",
        "................",
        ".......11.......",
        "......1111......",
        ".....111111.....",
        ".....112211.....",
        ".....112211.....",
        "......1221......",
        ".......22.......",
        ".......22.......",
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
    ];

    private static string[] Rect(int x0, int y0, int x1, int y1, char h) =>
        Enumerable.Range(0, Size).Select(y => new string(Enumerable.Range(0, Size)
            .Select(x => x >= x0 && x <= x1 && y >= y0 && y <= y1 ? h : '.').ToArray())).ToArray();

    private static byte[] Parse(string[] rows)
    {
        var h = new byte[Size * Size];
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
            h[y * Size + x] = rows[y][x] == '.' ? (byte)0 : (byte)(rows[y][x] - '0');
        return h;
    }

    /// <summary>Höhenfeld des Barrens (auch Ziel beim Ausschmieden der Luppe).</summary>
    public static byte[] IngotHeights() => Parse(Rect(IngotX0, IngotY0, IngotX1, IngotY1, (char)('0' + IngotHeight)));

    /// <summary>Höhenfeld eines Werkzeugs (auch für das Bild im Nachschlagewerk).</summary>
    public static byte[] ToolHeights(MetalTool t) => Parse(ToolShapes[(int)t]);

    private static readonly SmithRecipe[] Recipes_ = Build().ToArray();

    public static IReadOnlyList<SmithRecipe> All => Recipes_;

    private static readonly Dictionary<int, SmithRecipe> ById = Recipes_.ToDictionary(r => r.Id);

    public static SmithRecipe? Get(int id) => ById.GetValueOrDefault(id);

    /// <summary>Was man aus diesem Gegenstand (Barren, Luppe) schmieden kann.</summary>
    public static IEnumerable<SmithRecipe> For(ushort input) =>
        input == ItemIds.Bloom ? Recipes_.Where(r => r.FromBloom)
        : input == ItemIds.BlisterSteel ? Recipes_.Where(r => r.FromBlister)
        : Metals.IngotMetal(input) is { } m ? Recipes_.Where(r => !r.FromBloom && !r.FromBlister && r.Metal == m)
        : [];

    /// <summary>Die Kennungen nie umsortieren, nur anhängen: angefangene Stücke merken sich die Vorlage.</summary>
    private static IEnumerable<SmithRecipe> Build()
    {
        int id = 0;
        foreach (var m in ToolMaterials.Classic)
        {
            for (int t = 0; t < Metals.ToolCount; t++)
                yield return new SmithRecipe { Id = id++, Metal = m, Output = new ItemStack(Metals.Tool(m, (MetalTool)t), 1), Heights = ToolHeights((MetalTool)t) };
            yield return new SmithRecipe { Id = id++, Metal = m, Output = new ItemStack(Plate(m), 1), Heights = Parse(PlateShape) };
        }
        yield return new SmithRecipe { Id = id++, Metal = Metal.Iron, FromBloom = true, Output = new ItemStack(Metals.Ingot(Metal.Iron), 1), Heights = IngotHeights() };
        // Vintage-Treue 6, Teil 4: Sensen aus einem Barren
        foreach (var m in ToolMaterials.Classic)
            yield return new SmithRecipe { Id = id++, Metal = m, Output = new ItemStack(Metals.Scythe(m), 1), Heights = Parse(ScytheShape) };
        // Vintage-Treue 7, Teil 4c: Blasenstahl zu einem Stahlbarren (Schlacke abschlagen, Vintage Story: Trennen und Stauchen)
        yield return new SmithRecipe { Id = id++, Metal = Metal.Steel, FromBlister = true, Output = new ItemStack(Metals.Ingot(Metal.Steel), 1), Heights = IngotHeights() };
        // Amboss-Umbau, Teil B: Zangen aus einem Barren (Vintage Story: Kupfer, Bronze, Eisen)
        foreach (var m in Tongs.Metals_)
            yield return new SmithRecipe { Id = id++, Metal = m, Output = new ItemStack(Tongs.Of(m), 1), Heights = Parse(TongsShape) };
        // Umbau Schritt 7: Meißel aus einem Barren (Kupfer, Bronze, Eisen)
        foreach (var m in Chisels.Metals_)
            yield return new SmithRecipe { Id = id++, Metal = m, Output = new ItemStack(Chisels.Of(m), 1), Heights = Parse(ChiselShape) };
        // Jagd, Teil 2: neun Pfeilspitzen oder ein Speerblatt aus einem Barren
        foreach (var m in ToolMaterials.Classic)
        {
            yield return new SmithRecipe { Id = id++, Metal = m, Output = new ItemStack(Hunting.Arrowhead(m), ArrowheadsPerIngot), Heights = Parse(ArrowheadsShape) };
            yield return new SmithRecipe { Id = id++, Metal = m, Output = new ItemStack(Hunting.SpearOf(m), 1), Heights = Parse(SpearBladeShape) };
        }
        // Werkzeug-Varianten: die zweite Form jedes Werkzeugs, schwere Zangen und Meißel, Zange und Meißel aus Stahl
        foreach (var m in ToolMaterials.Classic)
        {
            foreach (var form in ToolForms.MetalForms)
                yield return new SmithRecipe { Id = id++, Metal = m, Output = new ItemStack(ToolForms.Of(m, form), 1), Heights = Parse(FormShape(form)) };
            yield return new SmithRecipe { Id = id++, Metal = m, Output = new ItemStack(ToolForms.HeavyTongs(m), 1), Heights = Parse(HeavyTongsShape) };
            yield return new SmithRecipe { Id = id++, Metal = m, Output = new ItemStack(ToolForms.HeavyChisel(m), 1), Heights = Parse(HeavyChiselShape) };
        }
        yield return new SmithRecipe { Id = id++, Metal = Metal.Steel, Output = new ItemStack(ItemIds.SteelTongs, 1), Heights = Parse(TongsShape) };
        yield return new SmithRecipe { Id = id++, Metal = Metal.Steel, Output = new ItemStack(ItemIds.SteelChisel, 1), Heights = Parse(ChiselShape) };
        // Kriegswaffen: je Metall sechs, ein- und zweihändig
        foreach (var m in ToolMaterials.Classic)
        foreach (var form in ToolForms.WarForms)
            yield return new SmithRecipe { Id = id++, Metal = m, Output = new ItemStack(ToolForms.Of(m, form), 1), Heights = Parse(WarShape(form)) };
        // Rüstungs-Baukasten: Ringe für die Kettenschicht aus einem Barren
        foreach (var m in ArmorParts.Metals_)
            yield return new SmithRecipe { Id = id++, Metal = m, Output = new ItemStack(ArmorParts.ChainRings(m), 1), Heights = Parse(ChainRingsShape) };
        // Plättchen für Schuppen, Lamellen und Brigantinen aus einem Barren
        foreach (var m in ArmorParts.Metals_)
            yield return new SmithRecipe { Id = id++, Metal = m, Output = new ItemStack(ArmorParts.Platelets(m), PlateletsPerIngot), Heights = Parse(PlateletsShape) };

        // Später hinzugekommene Materialien: jede Vorlage hat die feste Nummer „erste Kennung des Materials + Teil“
        foreach (var m in ToolMaterials.Added)
        foreach (var (part, shape) in PartShapes())
            yield return new SmithRecipe
            {
                Id = m.FirstId + (int)part, Metal = m.Metal, Heights = Parse(shape),
                Output = new ItemStack(ToolMaterials.Id(m.Metal, part), part == MaterialPart.Arrowhead ? ArrowheadsPerIngot : 1),
            };

        foreach (var r in ProspectItems.HammerForgings(Parse)) yield return r; // Geologenhammer, eigene feste Nummern
        foreach (var r in Boards.Forgings(Parse)) yield return r; // Sägeblätter, ebenso
        foreach (var r in Nails.Forgings(Parse)) yield return r; // Nägel und Bänder, ebenso
        foreach (var r in GunItems.Forgings(Parse)) yield return r; // Fernwaffen, ebenso
    }

    /// <summary>Alles, was man aus dem Barren eines neuen Materials am Amboss schmiedet.</summary>
    private static IEnumerable<(MaterialPart Part, string[] Shape)> PartShapes()
    {
        for (int t = 0; t < Metals.ToolCount; t++) yield return (MaterialPart.Pickaxe + t, ToolShapes[t]);
        yield return (MaterialPart.Plate, PlateShape);
        yield return (MaterialPart.Scythe, ScytheShape);
        yield return (MaterialPart.Tongs, TongsShape);
        yield return (MaterialPart.Chisel, ChiselShape);
        yield return (MaterialPart.Arrowhead, ArrowheadsShape);
        yield return (MaterialPart.Spear, SpearBladeShape);
        foreach (var form in ToolForms.MetalForms) yield return (ToolForms.Part(form), FormShape(form));
        yield return (MaterialPart.HeavyTongs, HeavyTongsShape);
        yield return (MaterialPart.HeavyChisel, HeavyChiselShape);
        foreach (var form in ToolForms.WarForms) yield return (ToolForms.Part(form), WarShape(form));
    }

    private static string[] FormShape(ToolForm form) => form switch
    {
        ToolForm.Hatchet => HatchetShape,
        ToolForm.Mattock => MattockShape,
        ToolForm.BroadShovel => BroadShovelShape,
        ToolForm.Karst => KarstShape,
        ToolForm.Cleaver => CleaverShape,
        ToolForm.Longsword => LongswordShape,
        ToolForm.Sledge => SledgeShape,
        _ => SickleShape,
    };

    // ---------------- Vorlagen der Werkzeug-Varianten: die sparsamen aus einem Barren, die besseren aus zweien ----------------

    private static string[] HatchetShape =>
    [
        "................",
        "................",
        "................",
        ".........11.....",
        "........111.....",
        "....2222111.....",
        "....2222111.....",
        "........111.....",
        ".........11.....",
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
    ];

    private static string[] MattockShape =>
    [
        "................",
        "................",
        "................",
        "..11............",
        "..11...1111.....",
        "..11111122111...",
        "..11111122111111",
        "..11....22....11",
        "..11....22.....1",
        "........22......",
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
    ];

    private static string[] BroadShovelShape =>
    [
        "................",
        "................",
        ".......22.......",
        ".......22.......",
        "..222222222222..",
        "..111111111111..",
        "..111111111111..",
        "..111111111111..",
        "..111111111111..",
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
    ];

    private static string[] KarstShape =>
    [
        "................",
        "................",
        "......22........",
        "......22........",
        "..111122221111..",
        "..11..11..11..11",
        "..11..11..11..11",
        "..11..11..11..11",
        "..11..11..11..11",
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
    ];

    private static string[] CleaverShape =>
    [
        "................",
        "................",
        ".....11111......",
        ".....11111......",
        ".....11111......",
        ".....11111......",
        ".....11111......",
        ".......22.......",
        ".......22.......",
        ".......22.......",
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
    ];

    private static string[] LongswordShape =>
    [
        ".......11.......",
        ".......22.......",
        ".......22.......",
        ".......22.......",
        ".......22.......",
        ".......22.......",
        ".......22.......",
        ".......22.......",
        ".......22.......",
        ".......22.......",
        ".......22.......",
        "...2222222222...",
        ".......22.......",
        ".......22.......",
        ".......22.......",
        "......1111......",
    ];

    private static string[] SledgeShape =>
    [
        "................",
        "................",
        "................",
        "....33333333....",
        "....33333333....",
        "....33333333....",
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
    ];

    private static string[] SickleShape =>
    [
        "................",
        "................",
        ".....11111......",
        "....111..111....",
        "...11......11...",
        "..........111...",
        ".........111....",
        "........111.....",
        ".......22.......",
        ".......22.......",
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
    ];

    private static string[] HeavyTongsShape =>
    [
        "................",
        ".........12.12..",
        ".........12.12..",
        "..........2222..",
        "...........22...",
        "..........2222..",
        ".........22.22..",
        "........22..22..",
        ".......22...22..",
        "......12....12..",
        ".....12.....12..",
        "....12......12..",
        "...12.......12..",
        "................",
        "................",
        "................",
    ];

    private static string[] HeavyChiselShape =>
    [
        "................",
        ".....111111.....",
        ".....133331.....",
        ".....133331.....",
        "......2222......",
        "......2222......",
        "......2222......",
        "......1111......",
        "......1111......",
        ".....111111.....",
        ".....111111.....",
        "................",
        "................",
        "................",
        "................",
        "................",
    ];

    // ---------------- Vorlagen der Kriegswaffen: Kolben, Streitaxt, Rabenschnabel und Pike aus zwei Barren, die großen aus dreien ----------------

    private static string[] WarShape(ToolForm form) => form switch
    {
        ToolForm.Mace => MaceShape,
        ToolForm.BattleAxe => BattleAxeShape,
        ToolForm.WarPick => WarPickShape,
        ToolForm.Halberd => HalberdShape,
        ToolForm.GreatAxe => GreatAxeShape,
        _ => PikeShape,
    };

    /// <summary>Kolbenkopf mit Schlagblättern, darunter die Tülle.</summary>
    private static string[] MaceShape =>
    [
        "................",
        "................",
        ".......22.......",
        "......3333......",
        "....22333322....",
        "....22333322....",
        "......3333......",
        ".......22.......",
        ".......11.......",
        ".......11.......",
        ".......11.......",
        ".......11.......",
        "................",
        "................",
        "................",
        "................",
    ];

    /// <summary>Breites Halbmondblatt an kurzem Hals.</summary>
    private static string[] BattleAxeShape =>
    [
        "................",
        "................",
        "........1111....",
        "..........111...",
        "...........111..",
        "....22221111111.",
        "....22221111111.",
        "...........111..",
        "..........111...",
        "........1111....",
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
    ];

    /// <summary>Links die dicke Schlagfläche, rechts der gebogene Schnabel.</summary>
    private static string[] WarPickShape =>
    [
        "................",
        "................",
        "................",
        "................",
        "......222.......",
        ".33322222.......",
        ".333222221111...",
        ".333222....111..",
        "......222....11.",
        "..............1.",
        "................",
        "................",
        "................",
        "................",
        "................",
        "................",
    ];

    /// <summary>Stoßdorn, Beilblatt, Haken und die lange Tülle.</summary>
    private static string[] HalberdShape =>
    [
        ".......1........",
        ".......11.......",
        ".......11.......",
        ".......22.......",
        ".......22.1111..",
        ".....1122211111.",
        "...111.22211111.",
        "..11...22211111.",
        "..1....222.1111.",
        ".......333......",
        ".......333......",
        ".......22.......",
        ".......22.......",
        "................",
        "................",
        "................",
    ];

    /// <summary>Zwei große Blätter an einem dicken Auge.</summary>
    private static string[] GreatAxeShape =>
    [
        "................",
        "................",
        "................",
        ".11..........11.",
        ".111...22...111.",
        ".1111..22..1111.",
        ".11111333311111.",
        ".11111333311111.",
        ".11111333311111.",
        ".1111..22..1111.",
        ".111...22...111.",
        ".11..........11.",
        "................",
        "................",
        "................",
        "................",
    ];

    /// <summary>Kleines Blatt, lange Tülle und zwei Schaftbänder.</summary>
    private static string[] PikeShape =>
    [
        "................",
        ".......1........",
        ".......22.......",
        "......1221......",
        "......1221......",
        ".......22.......",
        ".......22.......",
        ".......33.......",
        ".......33.......",
        ".......33.......",
        "......1..1......",
        "......1..1......",
        "......1..1......",
        "................",
        "................",
        "................",
    ];

    /// <summary>Meißel: gerader Schaft mit breiterem Kopf oben, unten die flache Schneide (42 Würfel, ein Barren).</summary>
    private static string[] ChiselShape =>
    [
        "................",
        "................",
        "......1111......",
        "......1221......",
        "......1221......",
        ".......11.......",
        ".......11.......",
        ".......11.......",
        ".......11.......",
        ".......11.......",
        ".......11.......",
        "......1111......",
        "......1111......",
        ".....111111.....",
        "................",
        "................",
    ];

    /// <summary>Zange: zwei Schenkel, die sich am Niet kreuzen, oben die Backen (dicker am Niet).</summary>
    private static string[] TongsShape =>
    [
        "................",
        "................",
        "..........1.1...",
        "..........1.1...",
        "...........11...",
        "...........2....",
        "..........121...",
        ".........1..1...",
        "........1...1...",
        ".......1....1...",
        "......1.....1...",
        ".....1......1...",
        "....1.......1...",
        "...1........1...",
        "................",
        "................",
    ];

    /// <summary>Sensenblatt: lange gebogene Klinge, unten die dickere Angel (42 Würfel, ein Barren).</summary>
    private static string[] ScytheShape =>
    [
        "................",
        "................",
        "................",
        "...111..........",
        "....11111.......",
        "......11111.....",
        ".......11111....",
        "........1111....",
        ".........111....",
        ".........111....",
        "..........11....",
        "..........22....",
        "..........22....",
        "..........22....",
        "................",
        "................",
    ];

    /// <summary>
    /// Die Luppe als Klumpen: rundlich, 1 bis 3 Würfel hoch, je Stück etwas anders; immer mehr Würfel als ein Barren, damit man die
    /// Schlacke abschlagen muss.
    /// </summary>
    /// <summary>
    /// Blasenstahl auf dem Amboss: der Barren (7 × 3, 2 hoch) mit Schlackenblasen obenauf und daneben, die man abschlägt.
    /// </summary>
    public static byte[] BlisterHeights(int seed)
    {
        var h = IngotHeights();
        for (int y = IngotY0 - 1; y <= IngotY1 + 1; y++)
        for (int x = IngotX0 - 1; x <= IngotX1 + 1; x++)
        {
            bool inside = x is >= IngotX0 and <= IngotX1 && y is >= IngotY0 and <= IngotY1;
            double r = Gen.Hashing.Unit(seed, x, y, 21);
            if (inside && r < 0.4) h[y * Size + x]++;
            else if (!inside && r < 0.25) h[y * Size + x] = 1;
        }
        return h;
    }

    /// <summary>Wie ein Stück aussieht, das noch keine Vorlage hat (Barren, Luppe, Blasenstahl).</summary>
    public static byte[] StartHeights(ushort id, int seed) =>
        id == ItemIds.Bloom ? BloomHeights(seed) : id == ItemIds.BlisterSteel ? BlisterHeights(seed) : IngotHeights();

    /// <summary>
    /// Amboss-Umbau, Teil C: die Würfel am Anfang. Ein Barren ist reines Metall. Beim Blasenstahl ist alles außer dem Barren Schlacke.
    /// Die Luppe ist ein Klumpen, in dem so viele Würfel Schlacke stecken (bevorzugt obenauf), dass genau ein Barren Metall bleibt.
    /// </summary>
    public static byte[] StartVoxels(ushort id, int seed)
    {
        var v = AnvilWork.FromHeights(StartHeights(id, seed));
        if (id == ItemIds.BlisterSteel)
        {
            for (int l = 0; l < AnvilWork.Layers; l++)
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
                if (v[AnvilWork.Index(x, y, l)] != AnvilWork.Empty && !(InIngot(x, y) && l < IngotHeight)) v[AnvilWork.Index(x, y, l)] = AnvilWork.Slag;
        }
        else if (id == ItemIds.Bloom)
        {
            var filled = new List<(int X, int Y, int L, double Key)>();
            for (int l = 0; l < AnvilWork.Layers; l++)
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
                if (v[AnvilWork.Index(x, y, l)] != AnvilWork.Empty)
                {
                    bool top = l == AnvilWork.Layers - 1 || v[AnvilWork.Index(x, y, l + 1)] == AnvilWork.Empty;
                    filled.Add((x, y, l, Gen.Hashing.Unit(seed, x * 7 + l, y, 13) + (top ? 0 : 1)));
                }
            foreach (var f in filled.OrderBy(f => f.Key).Take(System.Math.Max(0, filled.Count - VoxelsPerIngot)))
                v[AnvilWork.Index(f.X, f.Y, f.L)] = AnvilWork.Slag;
        }
        return v;
    }

    public static byte[] BloomHeights(int seed)
    {
        var h = new byte[Size * Size];
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
        {
            double dx = (x - 7.5) / 3.6, dy = (y - 7.0) / 3.1;
            double wobble = Gen.Hashing.Unit(seed, x, y, 11) * 0.35;
            if (dx * dx + dy * dy + wobble > 1.05) continue;
            h[y * Size + x] = (byte)(1 + (int)(Gen.Hashing.Unit(seed, x, y, 12) * 2.99));
        }
        int volume = h.Sum(v => v);
        for (int i = 0; volume < VoxelsPerIngot + 16 && i < h.Length * MaxHeight; i++)
        {
            int c = (i * 37) % h.Length;
            if (h[c] is > 0 and < 3) { h[c]++; volume++; }
        }
        return h;
    }
}

/// <summary>
/// Amboss-Umbau, Teil C: der Stand eines Schmiedestücks als echte Würfel im Raster 16 × 16 × 6 (<see cref="AnvilWork"/>: leer, Metall,
/// Schlacke). Würfel liegen immer auf: nimmt man einen heraus, rutscht die Säule darüber nach. Die Vorlage beschreibt nur Metall;
/// Schlacke muss ganz weg. Der Server hebt den Stand auf, die Spieler sehen ihn auf dem Amboss.
/// </summary>
public sealed class SmithPiece
{
    public SmithPiece(int recipe, byte[] voxels)
    {
        Recipe = recipe;
        Voxels = voxels;
    }

    /// <summary>Altes Stück aus Höhen (Spielstände vor Teil C): alles Metall.</summary>
    public static SmithPiece FromHeights(int recipe, byte[] heights) => new(recipe, AnvilWork.FromHeights(heights));

    public int Recipe { get; }

    /// <summary>Würfel, Index <see cref="AnvilWork.Index"/>.</summary>
    public byte[] Voxels { get; }

    public SmithRecipe? Template => Forging.Get(Recipe);

    private const int S = Forging.Size, L = AnvilWork.Layers;

    public byte At(int x, int y, int layer) =>
        (uint)x < S && (uint)y < S && (uint)layer < L ? Voxels[AnvilWork.Index(x, y, layer)] : AnvilWork.Empty;

    /// <summary>Wie viele Würfel in der Säule liegen (sie liegen immer lückenlos von unten).</summary>
    public int Height(int x, int y)
    {
        if ((uint)x >= S || (uint)y >= S) return 0;
        int h = 0;
        while (h < L && Voxels[AnvilWork.Index(x, y, h)] != AnvilWork.Empty) h++;
        return h;
    }

    /// <summary>Höhen aller Säulen, Index y × 16 + x.</summary>
    public byte[] Heights
    {
        get
        {
            var h = new byte[S * S];
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++) h[y * S + x] = (byte)Height(x, y);
            return h;
        }
    }

    public int Volume => Voxels.Count(v => v != AnvilWork.Empty);

    public int MetalCount => Voxels.Count(v => v == AnvilWork.Metal);

    public int SlagCount => Voxels.Count(v => v == AnvilWork.Slag);

    /// <summary>Neues Stück aus Barren, Luppe oder Blasenstahl.</summary>
    public static SmithPiece Start(SmithRecipe r, int seed) => new(r.Id, Forging.StartVoxels(r.Input, seed));

    public bool Matches() => Template is not null && Wrong() == 0;

    /// <summary>Wie viele Würfel noch nicht stimmen: fehlendes Metall, überzähliges Metall und jede Schlacke.</summary>
    public int Wrong()
    {
        if (Template is not { } t) return 0;
        int n = 0;
        for (int y = 0; y < S; y++)
        for (int x = 0; x < S; x++)
        {
            int want = t.Height(x, y);
            for (int l = 0; l < L; l++)
            {
                byte v = Voxels[AnvilWork.Index(x, y, l)];
                if (l < want ? v != AnvilWork.Metal : v != AnvilWork.Empty) n++;
            }
        }
        return n;
    }

    /// <summary>Soll an dieser Stelle laut Vorlage Metall sein?</summary>
    public bool Wanted(int x, int y, int layer) => Template is { } t && layer < t.Height(x, y);

    /// <summary>Noch einen Barren auflegen: zwei Lagen Metall auf den Platz des Barrens. Falsch, wenn dort kein Platz mehr ist.</summary>
    public bool AddIngot()
    {
        for (int y = Forging.IngotY0; y <= Forging.IngotY1; y++)
        for (int x = Forging.IngotX0; x <= Forging.IngotX1; x++)
            if (Height(x, y) + Forging.IngotHeight > L) return false;
        for (int y = Forging.IngotY0; y <= Forging.IngotY1; y++)
        for (int x = Forging.IngotX0; x <= Forging.IngotX1; x++)
            for (int k = 0; k < Forging.IngotHeight; k++) Push(x, y, AnvilWork.Metal);
        return true;
    }

    /// <summary>Das Stück um 90° drehen (im Uhrzeigersinn von oben gesehen); die Vorlage bleibt, wie sie ist.</summary>
    public void Rotate()
    {
        var old = (byte[])Voxels.Clone();
        for (int l = 0; l < L; l++)
        for (int y = 0; y < S; y++)
        for (int x = 0; x < S; x++)
            Voxels[AnvilWork.Index(S - 1 - y, x, l)] = old[AnvilWork.Index(x, y, l)];
    }

    private static readonly (int Dx, int Dy)[] Dirs = [(0, -1), (1, 0), (0, 1), (-1, 0)];

    /// <summary>Richtung 0 = −y, 1 = +x (zum Horn), 2 = +y, 3 = −x.</summary>
    public static (int Dx, int Dy) Dir(int d) => Dirs[((d % 4) + 4) % 4];

    /// <summary>Richtung zu einem Schritt (dx, dy); 0 bei (0, −1).</summary>
    public static int DirOf(int dx, int dy) => dy < 0 ? 0 : dx > 0 ? 1 : dy > 0 ? 2 : 3;

    /// <summary>
    /// Den Hammer an der Säule (x, y) anwenden; <paramref name="layer"/> ist der getroffene Würfel (nur beim Trennen von Belang,
    /// −1 = der oberste), <paramref name="radius"/> die halbe Breite des Schlags (1 = 3 × 3, Vorschlaghammer 2). Wahr, wenn sich etwas
    /// geändert hat.
    /// </summary>
    public bool Apply(SmithMode mode, int x, int y, int dir, int layer = -1, int radius = 1)
    {
        if ((uint)x >= S || (uint)y >= S) return false;
        return mode switch
        {
            SmithMode.Hit => Hit(x, y, radius),
            SmithMode.Upset => Upset(x, y, dir),
            SmithMode.Split => Split(x, y, layer),
            _ => false,
        };
    }

    // ---------------- Säulen ----------------

    private void Push(int x, int y, byte m)
    {
        int h = Height(x, y);
        if (h < L) Voxels[AnvilWork.Index(x, y, h)] = m;
    }

    private byte Pop(int x, int y)
    {
        int h = Height(x, y);
        if (h == 0) return AnvilWork.Empty;
        int i = AnvilWork.Index(x, y, h - 1);
        byte m = Voxels[i];
        Voxels[i] = AnvilWork.Empty;
        return m;
    }

    /// <summary>Den Würfel in Schicht <paramref name="layer"/> herausnehmen; was darüber liegt, rutscht nach.</summary>
    private void RemoveAt(int x, int y, int layer)
    {
        for (int l = layer; l < L - 1; l++) Voxels[AnvilWork.Index(x, y, l)] = Voxels[AnvilWork.Index(x, y, l + 1)];
        Voxels[AnvilWork.Index(x, y, L - 1)] = AnvilWork.Empty;
    }

    private bool Split(int x, int y, int layer)
    {
        int h = Height(x, y);
        if (h == 0) return false;
        if (layer < 0 || layer >= h) layer = h - 1;
        RemoveAt(x, y, layer);
        return true;
    }

    private bool Upset(int x, int y, int dir)
    {
        var (dx, dy) = Dir(dir);
        int nx = x + dx, ny = y + dy;
        if (Height(x, y) == 0 || (uint)nx >= S || (uint)ny >= S || Height(nx, ny) >= L) return false;
        Push(nx, ny, Pop(x, y));
        return true;
    }

    /// <summary>
    /// Schlagen wie in Vintage Story: Schlacke obenauf springt in den Feldern um den Treffer ab (3 × 3, Vorschlaghammer 5 × 5). Dann weicht von jeder Säule, die
    /// mindestens zwei Würfel höher ist als ein Nachbar, der oberste Würfel zum niedrigsten Nachbarn aus. Bei gleich hohen Nachbarn
    /// bevorzugt der Schlag den, an dem die Vorlage noch Metall will, dann den, der vom Treffer weg liegt.
    /// </summary>
    private bool Hit(int x, int y, int radius)
    {
        var t = Template;
        var cells = new List<(int X, int Y)>();
        for (int oy = -radius; oy <= radius; oy++)
        for (int ox = -radius; ox <= radius; ox++)
            if ((uint)(x + ox) < S && (uint)(y + oy) < S) cells.Add((x + ox, y + oy));
        bool changed = false;
        foreach (var (cx, cy) in cells)
        {
            int h = Height(cx, cy);
            if (h > 0 && Voxels[AnvilWork.Index(cx, cy, h - 1)] == AnvilWork.Slag)
            {
                Pop(cx, cy);
                changed = true;
            }
        }
        foreach (var (cx, cy) in cells.OrderByDescending(c => Height(c.X, c.Y)).ToList())
        {
            int h = Height(cx, cy);
            if (h < 2) continue;
            int best = -1, bestScore = int.MaxValue;
            for (int d = 0; d < 4; d++)
            {
                var (dx, dy) = Dirs[d];
                int nx = cx + dx, ny = cy + dy;
                if ((uint)nx >= S || (uint)ny >= S) continue;
                int nh = Height(nx, ny);
                if (nh > h - 2) continue;
                bool wanted = t is not null && t.Height(nx, ny) > nh;
                bool outward = System.Math.Abs(nx - x) + System.Math.Abs(ny - y) > System.Math.Abs(cx - x) + System.Math.Abs(cy - y);
                int score = nh * 4 + (wanted ? 0 : 2) + (outward ? 0 : 1);
                if (score < bestScore) { bestScore = score; best = d; }
            }
            if (best < 0) continue;
            var (bx, by) = Dirs[best];
            Push(cx + bx, cy + by, Pop(cx, cy));
            changed = true;
        }
        return changed;
    }

    public SmithPiece Copy() => new(Recipe, (byte[])Voxels.Clone());
}

/// <summary>Ein Zug beim Schmieden: Hammer an einer Stelle (beim Trennen mit Schicht, −1 = oberste), oder einen Barren nachlegen.</summary>
public readonly record struct SmithMove(bool AddIngot, SmithMode Mode, int X, int Y, int Dir, int Layer = -1);

/// <summary>
/// Schmiedet ein Stück Zug für Zug zur Vorlage (für Tests, den Probelauf und das Hammerwerk): zuerst wird die Schlacke abgetrennt; fehlt
/// Metall, wird ein Barren nachgelegt; überschüssige Würfel werden zum nächsten Feld gestaucht, das noch Metall braucht; was übrig
/// bleibt, wird abgetrennt.
/// </summary>
public static class SmithSolver
{
    public static SmithMove? Next(SmithPiece p)
    {
        if (p.Template is not { } t || p.Matches()) return null;
        for (int l = AnvilWork.Layers - 1; l >= 0; l--)
        for (int y = 0; y < Forging.Size; y++)
        for (int x = 0; x < Forging.Size; x++)
            if (p.At(x, y, l) == AnvilWork.Slag) return new SmithMove(false, SmithMode.Split, x, y, 0, l);
        var excess = new List<(int X, int Y)>();
        var lack = new List<(int X, int Y)>();
        for (int y = 0; y < Forging.Size; y++)
        for (int x = 0; x < Forging.Size; x++)
        {
            int d = p.Height(x, y) - t.Height(x, y);
            if (d > 0) excess.Add((x, y));
            else if (d < 0) lack.Add((x, y));
        }
        if (lack.Count > 0 && (excess.Count == 0 || p.Volume < t.Volume && CanAddIngot(p)))
            return new SmithMove(true, SmithMode.Hit, 0, 0, 0);
        if (lack.Count == 0) return new SmithMove(false, SmithMode.Split, excess[0].X, excess[0].Y, 0);

        // Nächstes Paar aus Überschuss und Lücke; einen Schritt in Richtung der Lücke stauchen
        foreach (var (e, l) in excess.SelectMany(e => lack.Select(l => (e, l)))
                     .OrderBy(pair => System.Math.Abs(pair.e.X - pair.l.X) + System.Math.Abs(pair.e.Y - pair.l.Y)))
        {
            int dx = System.Math.Sign(l.X - e.X), dy = System.Math.Sign(l.Y - e.Y);
            var tries = System.Math.Abs(l.X - e.X) >= System.Math.Abs(l.Y - e.Y)
                ? new[] { (dx, 0), (0, dy) }
                : new[] { (0, dy), (dx, 0) };
            foreach (var (sx, sy) in tries)
            {
                if (sx == 0 && sy == 0) continue;
                if (p.Height(e.X + sx, e.Y + sy) >= Forging.MaxHeight) continue;
                return new SmithMove(false, SmithMode.Upset, e.X, e.Y, SmithPiece.DirOf(sx, sy));
            }
        }
        return new SmithMove(false, SmithMode.Split, excess[0].X, excess[0].Y, 0);
    }

    /// <summary>Alle Züge bis zum fertigen Stück, ausgerechnet an einer Kopie (höchstens <paramref name="limit"/>).</summary>
    public static List<SmithMove> Plan(SmithPiece start, int limit = 5000)
    {
        var p = start.Copy();
        var moves = new List<SmithMove>();
        while (moves.Count < limit && Next(p) is { } m)
        {
            bool ok = m.AddIngot ? p.AddIngot() : p.Apply(m.Mode, m.X, m.Y, m.Dir, m.Layer);
            if (!ok) break;
            moves.Add(m);
        }
        return moves;
    }

    private static bool CanAddIngot(SmithPiece p)
    {
        for (int y = Forging.IngotY0; y <= Forging.IngotY1; y++)
        for (int x = Forging.IngotX0; x <= Forging.IngotX1; x++)
            if (p.Height(x, y) + Forging.IngotHeight > Forging.MaxHeight) return false;
        return true;
    }
}
