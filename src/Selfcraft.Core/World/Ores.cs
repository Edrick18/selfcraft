using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

/// <summary>Güte eines Erzes wie in Vintage Story: arm, mittel, reich, ergiebig.</summary>
public enum OreGrade : byte { Poor, Medium, Rich, Bountiful }

/// <summary>
/// Vintage-Treue 7, Teil 2: Kupfer-, Zinn- und Eisenerz gibt es in vier Güten, ebenso Blei und Pyrit. Jede Lagerstätte hat eine Güte; der Block zeigt sie im
/// Namen. Die mittlere Güte behält bei den drei alten ihre Kennung (<see cref="BlockIds.CopperOre"/> usw.), die anderen drei liegen ab 299.
/// </summary>
public static class Ores
{
    /// <summary>Die drei alten Erze mit Güte (0 Kupfer, 1 Zinn, 2 Eisen); nur von ihnen gibt es Kristalle (<see cref="CrystalOres"/>).</summary>
    public const int Kinds = 3;

    /// <summary>Zwei weitere Erze mit Güte, aus der Gruppe „Erze“ (<see cref="Minerals"/>).</summary>
    public const int Lead = 3, Pyrite = 4;

    private static readonly ushort[] Medium = [BlockIds.CopperOre, BlockIds.TinOre, BlockIds.IronOre];

    /// <summary>Der Block für Erz <paramref name="kind"/> (0 Kupfer, 1 Zinn, 2 Eisen, 3 Blei als Bleiglanz, 4 Pyrit) in der Güte.</summary>
    public static ushort Block(int kind, OreGrade grade) => grade switch
    {
        _ when kind >= Kinds => (ushort)((kind == Lead ? Minerals.Galena0 : Minerals.Pyrite0) + (int)grade),
        OreGrade.Medium => Medium[kind],
        OreGrade.Poor => (ushort)(BlockIds.PoorCopperOre + kind * 3),
        OreGrade.Rich => (ushort)(BlockIds.PoorCopperOre + kind * 3 + 1),
        _ => (ushort)(BlockIds.PoorCopperOre + kind * 3 + 2),
    };

    /// <summary>Dasselbe in der Gestalt, die Wirtsgestein oder Tiefe ihm geben: Malachit für Kupfer, Limonit und Magnetit für Eisen, Weißbleierz für Blei.</summary>
    public static ushort Block(int kind, OreGrade grade, OreVariant variant) => variant == OreVariant.Common ? Block(kind, grade) : Minerals.Block(variant, grade);

    /// <summary>Welches Erz (0 Kupfer, 1 Zinn, 2 Eisen, 3 Blei, 4 Pyrit) und welche Güte, oder null, wenn der Block kein solches Erz ist.</summary>
    public static (int Kind, OreGrade Grade)? Of(ushort id)
    {
        int m = System.Array.IndexOf(Medium, id);
        if (m >= 0) return (m, OreGrade.Medium);
        if (id >= Minerals.Malachite0 && id < Minerals.ZincOre) return (id < Minerals.Limonite0 ? 0 : 2, (OreGrade)((id - Minerals.Malachite0) % 4));
        if (id >= Minerals.Pyrite0 && id < Minerals.LoosePyrite) return (id < Minerals.Galena0 ? Pyrite : Lead, (OreGrade)((id - Minerals.Pyrite0) % 4));
        int i = id - BlockIds.PoorCopperOre;
        if (i < 0 || i >= Kinds * 3) return null;
        return (i / 3, (i % 3) switch { 0 => OreGrade.Poor, 1 => OreGrade.Rich, _ => OreGrade.Bountiful });
    }

    /// <summary>
    /// Brocken je Erzblock wie in Vintage Story: Kupfer 3/4/5/7, ebenso Blei, Eisen (Hämatit) 4/5/6/8. Zinnstein vorläufig 1/2/3/4 (Vintage Story: 1–4), Pyrit
    /// 2/4/6/8, geröstet also 1/2/3/4 Schwefel (<see cref="Items.Cooking.InputPer"/>).
    /// </summary>
    public static int Nuggets(int kind, OreGrade grade) => kind == 1
        ? (int)grade + 1
        : kind == Pyrite ? 2 * ((int)grade + 1)
        : kind == 2 ? grade switch { OreGrade.Poor => 4, OreGrade.Medium => 5, OreGrade.Rich => 6, _ => 8 }
        : grade switch { OreGrade.Poor => 3, OreGrade.Medium => 4, OreGrade.Rich => 5, _ => 7 };

    /// <summary>
    /// Brocken dieses Erzblocks, 0, wenn er keine Güte hat: Malachit gibt so viel wie Kupferkies, Magnetit einen mehr und Limonit einen
    /// weniger als Hämatit derselben Güte (<see cref="Minerals.VariantNuggets"/>).
    /// </summary>
    public static int Nuggets(ushort id) => Of(id) is not var (kind, grade) ? 0
        : System.Math.Max(1, Nuggets(kind, grade) + Minerals.VariantOf(id) switch
        {
            OreVariant.Magnetite => Minerals.VariantNuggets,
            OreVariant.Limonite => -Minerals.VariantNuggets,
            _ => 0,
        });

    // ---------------- Brocken: mehrere Erze, dasselbe Metall ----------------

    /// <summary>Brocken der Kupfererze, die Hauptsorte zuerst. Alle geben je Stück gleich viel und lassen sich überall mischen.</summary>
    public static readonly ushort[] CopperChunks = [ItemIds.CopperNugget, ItemIds.MalachiteChunk];

    /// <summary>Brocken der Eisenerze, die Hauptsorte zuerst. Alle geben je Stück gleich viel und lassen sich überall mischen.</summary>
    public static readonly ushort[] IronChunks = [ItemIds.IronOreChunk, ItemIds.LimoniteChunk, ItemIds.MagnetiteChunk];

    public static bool IsCopperChunk(ushort id) => id is ItemIds.CopperNugget or ItemIds.MalachiteChunk;

    public static bool IsIronChunk(ushort id) => id is ItemIds.IronOreChunk or ItemIds.LimoniteChunk or ItemIds.MagnetiteChunk;

    /// <summary>Brocken der Bleierze, die Hauptsorte zuerst. Beide geben je Stück gleich viel und lassen sich überall mischen.</summary>
    public static readonly ushort[] LeadChunks = [ItemIds.Galena, ItemIds.Cerussite];

    public static bool IsLeadChunk(ushort id) => id is ItemIds.Galena or ItemIds.Cerussite;

    /// <summary>Ein Brocken, für den ein anderer desselben Metalls genauso gut ist?</summary>
    public static bool IsSharedChunk(ushort id) => IsCopperChunk(id) || IsIronChunk(id) || IsLeadChunk(id);

    /// <summary>Die Hauptsorte, unter der Rezepte und Verfahren einen Brocken führen; alles andere bleibt, was es ist.</summary>
    public static ushort MainChunk(ushort id) => IsCopperChunk(id) ? ItemIds.CopperNugget : IsIronChunk(id) ? ItemIds.IronOreChunk : IsLeadChunk(id) ? ItemIds.Galena : id;

    /// <summary>Alle Brocken, die dasselbe Metall geben wie dieser (die Hauptsorte zuerst), sonst nur das Stück selbst.</summary>
    public static ushort[] ChunksLike(ushort id) => IsCopperChunk(id) ? CopperChunks : IsIronChunk(id) ? IronChunks : IsLeadChunk(id) ? LeadChunks : [id];

    /// <summary>Wie alle Sorten zusammen heißen, leer, wenn es keine anderen gibt.</summary>
    public static string ChunkWord(ushort id) => IsCopperChunk(id) ? "Kupferbrocken" : IsIronChunk(id) ? "Eisenerzbrocken" : IsLeadChunk(id) ? "Bleierzbrocken" : "";

    /// <summary>Der Brocken, den dieser Erzblock gibt; 0, wenn er keine Güte hat.</summary>
    public static ushort Chunk(ushort blockId) => Of(blockId) is not var (kind, _) ? (ushort)0
        : Minerals.VariantOf(blockId) switch
        {
            OreVariant.Malachite => ItemIds.MalachiteChunk,
            OreVariant.Limonite => ItemIds.LimoniteChunk,
            OreVariant.Magnetite => ItemIds.MagnetiteChunk,
            OreVariant.Cerussite => ItemIds.Cerussite,
            _ => kind switch { 0 => ItemIds.CopperNugget, 1 => ItemIds.Cassiterite, Lead => ItemIds.Galena, Pyrite => ItemIds.Pyrite, _ => ItemIds.IronOreChunk },
        };

    public static string GradeName(OreGrade g) => g switch
    {
        OreGrade.Poor => "arm",
        OreGrade.Medium => "mittel",
        OreGrade.Rich => "reich",
        _ => "ergiebig",
    };

    /// <summary>
    /// Güte einer Lagerstätte aus ihrem Salz: vorläufig 20 % arm, 30 % mittel, 30 % reich, 20 % ergiebig
    /// (Vintage Story: ergiebig so häufig wie arm).
    /// </summary>
    public static OreGrade DepositGrade(double unit) => unit < 0.2 ? OreGrade.Poor : unit < 0.5 ? OreGrade.Medium : unit < 0.8 ? OreGrade.Rich : OreGrade.Bountiful;

    /// <summary>
    /// Eisen in der Tiefe wie in Vintage Story: je tiefer, desto eher eine Güte besser, auf Höhe 0 immer. <paramref name="unit"/> ist ein
    /// Zufallswert je Block.
    /// </summary>
    public static OreGrade DeepIron(OreGrade grade, int y, int sea, double unit) =>
        grade < OreGrade.Bountiful && y < sea && unit < (sea - y) / (double)sea ? grade + 1 : grade;
}
