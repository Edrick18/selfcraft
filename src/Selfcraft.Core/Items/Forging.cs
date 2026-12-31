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
    Hit = 0,    // Schwerer Schlag: das Metall um den Treffer sinkt oder spritzt auseinander
    Upset = 1,  // Stauchen: schiebt den getroffenen Würfel in eine Richtung (hoch, rechts, runter, links vom Blick aus)
    Split = 2,  // Trennen: schlägt den getroffenen Würfel ab (Metall ist verloren), bei Schlacke 3 × 3 derselben Schicht
    Auto = 3,   // Von selbst: Taste halten, der Server wählt jeden Schlag (AutoWork)
}

/// <summary>
/// Schmieden mit Würfeln wie in Vintage Story. Das Werkstück liegt auf dem Amboss als Höhenfeld aus 16 × 16 Säulen (höchstens
/// <see cref="MaxHeight"/> Würfel hoch). Ein Barren bringt 7 × 3 × 2 Würfel mit, eine Luppe einen unregelmäßigen Klumpen.
/// Schlagen, Stauchen und Trennen wirken nur, solange das Metall heiß genug ist (<see cref="WorkableFrom"/>).
/// Gleicht das Stück der Vorlage, ist es fertig. Ein angefangenes Stück ist ein eigener Gegenstand („Schmiedestück“), der die
/// Kennung seines Standes und seine Temperatur in <see cref="ItemStack.Data"/> trägt; den Stand selbst hebt der Server auf.
/// Die Zeichnungen der Vorlagen stehen in Forging.Shapes.cs.
/// </summary>
public static partial class Forging
{
    public const int Size = 16;
    public const int MaxHeight = 6;
    public const int VoxelsPerIngot = 42;

    /// <summary>So lange dauert ein Hammerschlag von Hand; die gehaltene Taste schlägt in diesem Takt weiter (Vintage Story).</summary>
    public const double StrikeSeconds = 0.75;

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
    public static bool GlowedThrough(ItemStack s, double fire) => Hardening.Quenchable(s.Id) ? Heat.Of(s) >= Hardening.QuenchFrom + 25 : // fertiges Werkzeug: gleich zum Abschrecken, sonst wird es zu heiß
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
        return Metals.IngotMetal(id) is { } m && m is not (Metal.Tin or Metal.Stainless or Metal.Lead or Metal.Brass) && !Content.OreMetals.IsIngotOnly(m) ? m : null;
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
    public static ItemStack Finished(SmithRecipe r, double temperature) => RollingItems.IsRolled(r.Output.Id) ? r.Output
        : Heat.With(r.Output with { Id = Content.ToolHeads.HeadOf(r.Output.Id) }, temperature); // Werkzeuge: nur der Kopf

    /// <summary>
    /// Kommt an dieses Stück noch ein Stiel? Wer Werkzeug oder eine Waffe vom Amboss oder aus der Gussform nimmt, braucht dafür einen Stock.
    /// Zange und Meißel sind ganz aus Metall.
    /// </summary>
    public static bool NeedsHandle(ushort id) => ItemRegistry.Tool(id)?.Kind is ToolKind.Pickaxe or ToolKind.Axe or ToolKind.Shovel or ToolKind.Hoe or ToolKind.Knife
        or ToolKind.Sword or ToolKind.Hammer or ToolKind.Scythe or ToolKind.Spear or ToolKind.GeoHammer || Content.OreMetals.PickMetalOfItem(id) is not null;

    /// <summary>Was mit dem glühenden Metall geht.</summary>
    public static string WorkWord(Metal m) => m is Metal.Stainless or Metal.Brass ? "walzbar" : "schmiedbar";

    /// <summary>Daten des Schmiedestücks: Temperatur in den unteren 12 Bit (0 = kalt), Kennung des Standes darüber.</summary>
    public static int PackPiece(int pieceId, double temperature) =>
        pieceId << 12 | (temperature < Heat.ColdBelow ? 0 : System.Math.Clamp((int)System.Math.Round(temperature), 0, 4095));

    public static int PieceId(ItemStack s) => s.Data >> 12;

    public static double PieceTemperature(ItemStack s) => (s.Data & 0xFFF) is var t and > 0 ? t : Heat.Ambient;

    // ---------------- Vorlagen ----------------

    /// <summary>Höhenfeld des Barrens (auch Ziel beim Ausschmieden der Luppe).</summary>
    public static byte[] IngotHeights() => Parse(Rect(IngotX1 - IngotX0 + 1, IngotY1 - IngotY0 + 1, (char)('0' + IngotHeight)));

    /// <summary>Höhenfeld eines Werkzeugs (auch für das Bild im Nachschlagewerk).</summary>
    public static byte[] ToolHeights(MetalTool t) => Parse(ToolShape(t));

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
            yield return new SmithRecipe { Id = id++, Metal = m, Output = new ItemStack(Hunting.SpearOf(m), 1), Heights = Parse(SpearBladeShape(m)) };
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

        // Ringe und Plättchen der Wismutbronze: feste Nummer wie der Gegenstand, damit sich die Nummern darüber nicht verschieben
        foreach (var m in ArmorParts.AllMetals.Skip(ArmorParts.Metals_.Length))
        {
            yield return new SmithRecipe { Id = ArmorParts.ChainRings(m), Metal = m, Output = new ItemStack(ArmorParts.ChainRings(m), 1), Heights = Parse(ChainRingsShape) };
            if (ArmorParts.PlateletMetals.Contains(m))
                yield return new SmithRecipe { Id = ArmorParts.Platelets(m), Metal = m, Output = new ItemStack(ArmorParts.Platelets(m), PlateletsPerIngot), Heights = Parse(PlateletsShape) };
        }

        // Später hinzugekommene Materialien: jede Vorlage hat die feste Nummer „erste Kennung des Materials + Teil“
        foreach (var m in ToolMaterials.Added)
        foreach (var (part, shape) in PartShapes(m.Metal))
            yield return new SmithRecipe
            {
                Id = m.FirstId + (int)part, Metal = m.Metal, Heights = Parse(shape),
                Output = new ItemStack(ToolMaterials.Id(m.Metal, part), part == MaterialPart.Arrowhead ? ArrowheadsPerIngot : 1),
            };

        foreach (var r in ProspectItems.HammerForgings(Parse)) yield return r; // Geologenhammer, eigene feste Nummern
        foreach (var r in Boards.Forgings(Parse)) yield return r; // Sägeblätter, ebenso
        foreach (var r in Nails.Forgings(Parse)) yield return r; // Nägel und Bänder, ebenso
        foreach (var r in GunItems.Forgings(Parse)) yield return r; // Fernwaffen, ebenso
        foreach (var r in Content.ToolsForgings.All(Parse)) yield return r; // Paket Tools: Schere und Schraubenschlüssel
        foreach (var r in Content.OreMetals.Forgings(Parse)) yield return r; // Paket Erze: Prospektierhacken, feste Nummern (die der Gegenstände)
        // Koksofentür wie in Vintage Story am Amboss aus Eisen (rund vier Barren): eine Platte mit Rahmen und Knauf
        yield return new SmithRecipe
        {
            Id = BlockIds.CokeOvenDoor, Metal = Metal.Iron, Output = new ItemStack(BlockIds.CokeOvenDoor, 1),
            Heights = Parse(["2222222222", "2111111112", "2111111112", "2111111112", "2111121112", "2111111112", "2111111112", "2111111112", "2111111112", "2222222222"]),
        };
        foreach (var r in Crowbars.Forgings(Parse)) yield return r; // Brechstangen, ebenso
        foreach (var r in Content.ProtectionItems.Forgings(Parse)) yield return r; // Paket Schutz: Vorhängeschlösser und Nägel aus Gold, Silber …
    }

    /// <summary>Alles, was man aus dem Barren eines neuen Materials am Amboss schmiedet.</summary>
    private static IEnumerable<(MaterialPart Part, string[] Shape)> PartShapes(Metal m)
    {
        for (int t = 0; t < Metals.ToolCount; t++) yield return (MaterialPart.Pickaxe + t, ToolShape((MetalTool)t));
        yield return (MaterialPart.Plate, PlateShape);
        yield return (MaterialPart.Scythe, ScytheShape);
        yield return (MaterialPart.Tongs, TongsShape);
        yield return (MaterialPart.Chisel, ChiselShape);
        yield return (MaterialPart.Arrowhead, ArrowheadsShape);
        yield return (MaterialPart.Spear, SpearBladeShape(m));
        foreach (var form in ToolForms.MetalForms) yield return (ToolForms.Part(form), FormShape(form));
        yield return (MaterialPart.HeavyTongs, HeavyTongsShape);
        yield return (MaterialPart.HeavyChisel, HeavyChiselShape);
        foreach (var form in ToolForms.WarForms) yield return (ToolForms.Part(form), WarShape(form));
    }

    /// <summary>Wie viele verschiedene Klumpen (Luppe, Blasenstahl) es gibt. So wenige, dass der Test jede einzelne fertig schmieden kann.</summary>
    public const int StartVariants = 256;

    /// <summary>Wie ein Stück aussieht, das noch keine Vorlage hat (Barren, Luppe, Blasenstahl).</summary>
    public static byte[] StartHeights(ushort id, int seed)
    {
        var v = StartVoxels(id, seed);
        var h = new byte[Size * Size];
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
            for (int l = 0; l < MaxHeight; l++)
                if (v[AnvilWork.Index(x, y, l)] != AnvilWork.Empty) h[y * Size + x] = (byte)(l + 1);
        return h;
    }

    /// <summary>
    /// Die Würfel am Anfang, wie in Vintage Story. Ein Barren ist reines Metall (7 × 3, 2 hoch). Blasenstahl trägt darauf eine dritte Lage aus
    /// Schlackenblasen (jeder zweite Würfel) und etwas Metall. Die Luppe ist ein loser Klumpen um den Barren herum: außen und oben mehr
    /// Schlacke als Metall, und immer mindestens ein Barren Metall.
    /// </summary>
    public static byte[] StartVoxels(ushort id, int seed)
    {
        var v = AnvilWork.FromHeights(IngotHeights());
        int variant = (int)((uint)(seed ^ (seed >> 16)) % StartVariants);
        if (id == ItemIds.BlisterSteel)
        {
            for (int y = IngotY0; y <= IngotY1; y++)
            for (int x = IngotX0; x <= IngotX1; x++)
            {
                if (Gen.Hashing.Unit(variant, x, y, 21) < 0.5) v[AnvilWork.Index(x, y, IngotHeight)] = AnvilWork.Metal;
                if (Gen.Hashing.Unit(variant, x, y, 22) < 0.5) v[AnvilWork.Index(x, y, IngotHeight)] = AnvilWork.Slag;
            }
        }
        else if (id == ItemIds.Bloom) Lump(v, variant);
        return v;
    }

    /// <summary>Wo die Würfel der Luppe liegen können: der Barren mit einem Rand, zum Horn und quer etwas breiter.</summary>
    private const int LumpX0 = IngotX0 - 1, LumpY0 = IngotY0 - 1, LumpWidth = 9, LumpDepth = 6, LumpHeight = 5;

    private static void Lump(byte[] v, int variant)
    {
        for (int x = LumpX0; x < LumpX0 + LumpWidth; x++)
        for (int y = LumpY0; y < LumpY0 + LumpDepth; y++)
        for (int l = 0; l < LumpHeight; l++)
        {
            int i = AnvilWork.Index(x, y, l);
            if (l == 0 && v[i] == AnvilWork.Metal) continue;
            // je weiter von der Mitte, desto eher leer, sonst eher Schlacke
            int away = System.Math.Max(0, System.Math.Abs(x - (IngotX0 + 3)) - 1) + System.Math.Max(0, System.Math.Abs(y - (IngotY0 + 2)) - 1) + System.Math.Max(0, l - 1);
            if (Gen.Hashing.Unit(variant, x * 8 + l, y, 31) < away / 3.0 - 0.4 + (l - 1.5) / 4.0) continue;
            v[i] = Gen.Hashing.Unit(variant, x * 8 + l, y, 32) > away / 2.0 ? AnvilWork.Metal : AnvilWork.Slag;
        }
        // Es bleibt immer mindestens ein Barren: fehlendes Metall schiebt sich unten in zufällige Säulen
        int metal = 0;
        foreach (var c in v)
            if (c == AnvilWork.Metal) metal++;
        for (int n = 0; metal < VoxelsPerIngot; n++)
        {
            int at = (int)(Gen.Hashing.Unit(variant, n, 0, 33) * LumpWidth * LumpDepth);
            int x = LumpX0 + at % LumpWidth, y = LumpY0 + at / LumpWidth;
            if (v[AnvilWork.Index(x, y, MaxHeight - 1)] == AnvilWork.Metal) continue;
            if (v[AnvilWork.Index(x, y, MaxHeight - 1)] == AnvilWork.Slag) v[AnvilWork.Index(x, y, MaxHeight - 1)] = AnvilWork.Empty;
            for (int l = MaxHeight - 1; l > 0; l--) v[AnvilWork.Index(x, y, l)] = v[AnvilWork.Index(x, y, l - 1)];
            v[AnvilWork.Index(x, y, 0)] = AnvilWork.Metal;
            metal++;
        }
    }
}

/// <summary>
/// Der Stand eines Schmiedestücks als Würfel im Raster 16 × 16 × 6 (<see cref="AnvilWork"/>: leer, Metall, Schlacke), bearbeitet nach den
/// Regeln von Vintage Story. Die Würfel fallen nicht von selbst: Wer unten einen abtrennt, lässt die darüber stehen. Fertig ist das
/// Stück, wenn alle sechs Schichten genau der Vorlage gleichen (nur Metall, keine Schlacke). Dreht man das Stück, dreht sich die Vorlage
/// mit. Der Server hebt den Stand auf, die Spieler sehen ihn auf dem Amboss.
/// </summary>
public sealed class SmithPiece
{
    public SmithPiece(int recipe, byte[] voxels, int turns = 0)
    {
        Recipe = recipe;
        Voxels = voxels;
        Turns = turns & 3;
    }

    /// <summary>Altes Stück aus Höhen (Spielstände vor Teil C): alles Metall.</summary>
    public static SmithPiece FromHeights(int recipe, byte[] heights) => new(recipe, AnvilWork.FromHeights(heights));

    public int Recipe { get; }

    /// <summary>Würfel, Index <see cref="AnvilWork.Index"/>.</summary>
    public byte[] Voxels { get; }

    /// <summary>Vierteldrehungen im Uhrzeigersinn (von oben), um die Stück und Vorlage gedreht sind.</summary>
    public int Turns { get; private set; }

    public SmithRecipe? Template => Forging.Get(Recipe);

    /// <summary>Die Züge, die <see cref="SmithSolver"/> schon ausgerechnet hat, je Stand des Stücks.</summary>
    internal Dictionary<ulong, SmithMove> Planned { get; } = new();

    private const int S = Forging.Size, L = AnvilWork.Layers;

    private static bool InGrid(int x, int y) => (uint)x < S && (uint)y < S;

    public byte At(int x, int y, int layer) =>
        InGrid(x, y) && (uint)layer < L ? Voxels[AnvilWork.Index(x, y, layer)] : AnvilWork.Empty;

    /// <summary>Bis wohin die Säule reicht: Schicht des obersten Würfels plus eins (darunter kann es Lücken geben).</summary>
    public int Height(int x, int y)
    {
        if (!InGrid(x, y)) return 0;
        int h = L;
        while (h > 0 && Voxels[AnvilWork.Index(x, y, h - 1)] == AnvilWork.Empty) h--;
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

    /// <summary>Wie viele Würfel die Vorlage an dieser Stelle will, wenn sie um <paramref name="turns"/> Vierteldrehungen gedreht liegt.</summary>
    public static int WantedHeight(SmithRecipe r, int turns, int x, int y)
    {
        for (int i = 0; i < (turns & 3); i++) (x, y) = (y, S - 1 - x);
        return r.Height(x, y);
    }

    /// <summary>Wie viele Würfel noch nicht stimmen: fehlendes Metall, überzähliges Metall und jede Schlacke.</summary>
    public int Wrong()
    {
        if (Template is not { } t) return 0;
        int n = 0;
        for (int y = 0; y < S; y++)
        for (int x = 0; x < S; x++)
        {
            int want = WantedHeight(t, Turns, x, y);
            for (int l = 0; l < L; l++)
            {
                byte v = Voxels[AnvilWork.Index(x, y, l)];
                if (l < want ? v != AnvilWork.Metal : v != AnvilWork.Empty) n++;
            }
        }
        return n;
    }

    /// <summary>Soll an dieser Stelle laut Vorlage Metall sein?</summary>
    public bool Wanted(int x, int y, int layer) => Template is { } t && InGrid(x, y) && layer >= 0 && layer < WantedHeight(t, Turns, x, y);

    /// <summary>So viele Würfel eines Barrens fänden jetzt Platz (höchstens <see cref="Forging.VoxelsPerIngot"/>).</summary>
    public int IngotRoom
    {
        get
        {
            int room = 0;
            for (int y = Forging.IngotY0; y <= Forging.IngotY1; y++)
            for (int x = Forging.IngotX0; x <= Forging.IngotX1; x++)
            {
                int here = 0;
                for (int l = 0; l < L && here < Forging.IngotHeight; l++)
                    if (Voxels[AnvilWork.Index(x, y, l)] == AnvilWork.Empty) here++;
                room += here;
            }
            return room;
        }
    }

    /// <summary>
    /// Noch einen Barren auflegen: je Säule auf dem Platz des Barrens zwei Würfel Metall in die untersten Lücken (wo weniger frei ist,
    /// geht der Rest verloren). Falsch, wenn gar kein Platz ist, und bei Luppe und Blasenstahl (da passt kein Barren dazu).
    /// </summary>
    public bool AddIngot()
    {
        if (Template is { Ingots: 0 }) return false;
        bool any = false;
        for (int y = Forging.IngotY0; y <= Forging.IngotY1; y++)
        for (int x = Forging.IngotX0; x <= Forging.IngotX1; x++)
        {
            int here = 0;
            for (int l = 0; l < L && here < Forging.IngotHeight; l++)
            {
                int i = AnvilWork.Index(x, y, l);
                if (Voxels[i] != AnvilWork.Empty) continue;
                Voxels[i] = AnvilWork.Metal;
                here++;
                any = true;
            }
        }
        return any;
    }

    /// <summary>Das Stück um 90° drehen (im Uhrzeigersinn von oben gesehen, sonst dagegen); die Vorlage dreht sich mit.</summary>
    public void Rotate(bool clockwise = true)
    {
        int quarters = clockwise ? 1 : 3;
        for (int q = 0; q < quarters; q++)
        {
            var old = (byte[])Voxels.Clone();
            for (int l = 0; l < L; l++)
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
                Voxels[AnvilWork.Index(S - 1 - y, x, l)] = old[AnvilWork.Index(x, y, l)];
        }
        Turns = (Turns + quarters) & 3;
    }

    private static readonly (int Dx, int Dy)[] Dirs = [(0, -1), (1, 0), (0, 1), (-1, 0)];

    /// <summary>Richtung 0 = −y, 1 = +x (zum Horn), 2 = +y, 3 = −x.</summary>
    public static (int Dx, int Dy) Dir(int d) => Dirs[((d % 4) + 4) % 4];

    /// <summary>Richtung zu einem Schritt (dx, dy); 0 bei (0, −1).</summary>
    public static int DirOf(int dx, int dy) => dy < 0 ? 0 : dx > 0 ? 1 : dy > 0 ? 2 : 3;

    /// <summary>
    /// Den Hammer auf den Würfel (x, y, <paramref name="layer"/>) anwenden; −1 = der oberste der Säule. <paramref name="dir"/> zählt nur
    /// beim Stauchen. Wahr, wenn sich etwas geändert hat.
    /// </summary>
    public bool Apply(SmithMode mode, int x, int y, int dir, int layer = -1)
    {
        if (layer < 0) layer = Height(x, y) - 1;
        if (At(x, y, layer) == AnvilWork.Empty) return false;
        return mode switch
        {
            SmithMode.Hit => Hit(x, y, layer),
            SmithMode.Upset => Upset(x, y, layer, dir),
            SmithMode.Split => Split(x, y, layer),
            _ => false,
        };
    }

    /// <summary>
    /// Schwerer Schlag: Er wirkt nur auf Metall über der untersten Schicht. Erst sinken die acht Nachbarn derselben Schicht und dann der
    /// getroffene Würfel in die nächste Lücke daneben oder darunter. Kann nichts sinken, spritzt das Metall auseinander: jeder Nachbar
    /// rückt ein Feld nach außen, wo dort frei ist. Die Vorlage spielt keine Rolle, Schlacke bleibt liegen.
    /// </summary>
    private bool Hit(int x, int y, int l)
    {
        if (l == 0 || Voxels[AnvilWork.Index(x, y, l)] != AnvilWork.Metal) return false;
        bool sank = false;
        for (int dx = -1; dx <= 1; dx++)
        for (int dy = -1; dy <= 1; dy++)
            if ((dx != 0 || dy != 0) && At(x + dx, y + dy, l) == AnvilWork.Metal) sank |= Sink(x + dx, y + dy, l);
        if (At(x, y, l) == AnvilWork.Metal) sank |= Sink(x, y, l);
        if (sank) return true;

        bool changed = false;
        (int X, int Y)? aside = null;
        for (int dx = -1; dx <= 1; dx++)
        for (int dy = -1; dy <= 1; dy++)
        {
            int fx = x + 2 * dx, fy = y + 2 * dy;
            if ((dx == 0 && dy == 0) || !InGrid(fx, fy) || At(fx, fy, l) != AnvilWork.Empty) continue;
            if (At(x + dx, y + dy, l) != AnvilWork.Metal) aside = (x + dx, y + dy);
            else
            {
                Move(AnvilWork.Index(x + dx, y + dy, l), AnvilWork.Index(fx, fy, At(fx, fy, l - 1) == AnvilWork.Empty ? l - 1 : l));
                changed = true;
            }
        }
        if (aside is var (ax, ay) && At(x, y, l) == AnvilWork.Metal)
        {
            int to = At(ax, ay, l - 1) == AnvilWork.Empty ? l - 1 : l;
            if (At(ax, ay, to) == AnvilWork.Empty)
            {
                Move(AnvilWork.Index(x, y, l), AnvilWork.Index(ax, ay, to));
                changed = true;
            }
        }
        return changed;
    }

    private bool Sink(int x, int y, int l)
    {
        int to = Below(x, y, l, -1, 1);
        if (to < 0) return false;
        Move(AnvilWork.Index(x, y, l), to);
        return true;
    }

    private void Move(int from, int to)
    {
        byte m = Voxels[from];
        Voxels[from] = AnvilWork.Empty;
        Voxels[to] = m;
    }

    /// <summary>
    /// Wohin ein Würfel aus Schicht <paramref name="l"/> fallen kann: Schicht für Schicht darunter die nächste Lücke, erreichbar über
    /// Metall, höchstens <paramref name="reach"/> Felder weit und (ab <paramref name="dir"/> 0) nur geradeaus in diese Richtung. Er landet
    /// auf dem untersten freien Platz der Säule. Index des Platzes, sonst −1.
    /// </summary>
    private int Below(int x, int y, int l, int dir, int reach)
    {
        Span<int> queue = stackalloc int[32];
        Span<bool> seen = stackalloc bool[25];
        for (int k = l - 1; k >= 0; k--)
        {
            seen.Clear();
            int head = 0, tail = 0;
            queue[tail++] = y * S + x;
            while (head < tail)
            {
                int cx = queue[head] % S, cy = queue[head] / S;
                head++;
                foreach (var (dx, dy) in Dirs)
                {
                    int nx = cx + dx, ny = cy + dy, ox = nx - x, oy = ny - y;
                    if (!InGrid(nx, ny) || ox * ox + oy * oy > reach * reach || seen[(oy + 2) * 5 + ox + 2]) continue;
                    seen[(oy + 2) * 5 + ox + 2] = true;
                    byte v = Voxels[AnvilWork.Index(nx, ny, k)];
                    if (v == AnvilWork.Metal) queue[tail++] = ny * S + nx;
                    if (v != AnvilWork.Empty) continue;
                    var (wx, wy) = dir < 0 ? default : Dir(dir);
                    if (dir >= 0 && (ox * wy != oy * wx || ox * wx + oy * wy <= 0)) continue;
                    for (int low = 0; low <= k; low++)
                        if (Voxels[AnvilWork.Index(nx, ny, low)] == AnvilWork.Empty) return AnvilWork.Index(nx, ny, low);
                }
            }
        }
        return -1;
    }

    /// <summary>
    /// Wohin Stauchen den Würfel bringt (Index), oder −1, wenn es nicht geht. Nur Metall, das von oben frei ist. Über der untersten
    /// Schicht: auf gleicher Höhe weiterschieben, wenn darunter etwas liegt; auf den Nachbarn hinauf, wenn dahinter frei ist; sonst
    /// hinunter, ein oder zwei Felder geradeaus. In der untersten Schicht nur hinauf auf den Nachbarn.
    /// </summary>
    internal int UpsetTarget(int x, int y, int l, int dir)
    {
        if (Voxels[AnvilWork.Index(x, y, l)] != AnvilWork.Metal || At(x, y, l + 1) != AnvilWork.Empty) return -1;
        var (dx, dy) = Dir(dir);
        int nx = x + dx, ny = y + dy, bx = x - dx, by = y - dy;
        if (!InGrid(nx, ny)) return -1;
        if (l > 0 && At(nx, ny, l) == AnvilWork.Empty && At(nx, ny, l - 1) != AnvilWork.Empty) return AnvilWork.Index(nx, ny, l);
        if (!InGrid(bx, by)) return -1;
        if (l + 1 < L && At(nx, ny, l + 1) == AnvilWork.Empty && At(nx, ny, l) != AnvilWork.Empty && At(bx, by, l) == AnvilWork.Empty)
            return AnvilWork.Index(nx, ny, l + 1);
        if (l == 0) return -1;
        int near = Below(x, y, l, dir, 1);
        return near >= 0 ? near : Below(x, y, l, dir, 2);
    }

    private bool Upset(int x, int y, int l, int dir)
    {
        int to = UpsetTarget(x, y, l, dir);
        if (to < 0) return false;
        Move(AnvilWork.Index(x, y, l), to);
        return true;
    }

    /// <summary>Trennen: der Würfel ist weg. Trifft es Schlacke, geht alle Schlacke im 3 × 3 Feld derselben Schicht mit.</summary>
    private bool Split(int x, int y, int l)
    {
        if (Voxels[AnvilWork.Index(x, y, l)] == AnvilWork.Slag)
            for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
                if (At(x + dx, y + dy, l) == AnvilWork.Slag) Voxels[AnvilWork.Index(x + dx, y + dy, l)] = AnvilWork.Empty;
        Voxels[AnvilWork.Index(x, y, l)] = AnvilWork.Empty;
        return true;
    }

    public SmithPiece Copy() => new(Recipe, (byte[])Voxels.Clone(), Turns);
}

/// <summary>Ein Zug beim Schmieden: Hammer auf einen Würfel (Schicht −1 = der oberste), oder einen Barren nachlegen.</summary>
public readonly record struct SmithMove(bool AddIngot, SmithMode Mode, int X, int Y, int Dir, int Layer = -1);
