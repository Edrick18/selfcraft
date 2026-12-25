namespace Selfcraft.Core.World;

/// <summary>
/// Ein Baum, wie ihn die Welt wachsen lässt: Art, Wuchs und Würfel. Der Wuchs geht von 0 (junger Baum am Waldrand oder Ufer) über 0,5 (gewöhnlich)
/// bis 1 (Riese tief im Wald); aus dem Würfel kommt alles, worin sich zwei Bäume gleicher Art und Größe unterscheiden.
/// </summary>
public readonly record struct TreePlan(TreeKind Kind, double Size, ulong Dice);

/// <summary>Spanne eines Gens: vom jüngsten, kleinsten Baum der Art bis zum größten Riesen.</summary>
public readonly record struct Span(double Min, double Max)
{
    public double At(double t) => Min + (Max - Min) * t;

    public static Span operator *(Span s, double f) => new(s.Min * f, s.Max * f);
}

/// <summary>Bauweise der Krone.</summary>
public enum CrownKind : byte
{
    /// <summary>Äste, an jeder Spitze eine Laubwolke (Laubbäume, Schirme).</summary>
    Boughs,

    /// <summary>Etagen um einen durchgehenden Stamm, nach unten breiter (Nadelbäume).</summary>
    Tiers,

    /// <summary>Laub dicht um den Stamm (Zypresse, Ebenholz).</summary>
    Column,

    /// <summary>Ein Rohr mit lichtem Laub oben (Bambus).</summary>
    Cane,
}

/// <summary>
/// Die Gene einer Baumart: Spannen statt fester Werte. Der Wuchs (<see cref="TreePlan.Size"/>) schiebt alle zugleich vom kleinsten zum
/// größten Wert, der Würfel jedes für sich ein Stück. Verwandte Arten erben mit <c>with</c> und nennen nur, was anders ist. Längen in
/// Blöcken, Anteile von der Stammhöhe.
/// </summary>
public sealed record TreeGenome
{
    public CrownKind Crown { get; init; }

    /// <summary>Stammhöhe und Stammbreite (ab 1,5 steht der Stamm auf 2 × 2 Säulen), dazu der Anteil, bis zu dem er so dick bleibt.</summary>
    public Span Trunk { get; init; }
    public Span Girth { get; init; } = new(0.7, 1.9);
    public double Taper { get; init; } = 0.62;

    /// <summary>Um so viele Säulen steht die Spitze neben dem Fuß.</summary>
    public Span Lean { get; init; }

    /// <summary>In dieser Höhe gabelt sich der Stamm in zwei Gipfel; 0: gar nicht.</summary>
    public double Fork { get; init; }

    /// <summary>Äste: Zahl, Länge, Blöcke hinauf je Block hinaus, Ansatz des untersten.</summary>
    public Span Boughs { get; init; }
    public Span Reach { get; init; }
    public double Rise { get; init; } = 0.5;
    public double From { get; init; } = 0.45;

    /// <summary>Schirm: Alle Äste enden auf Höhe der Stammspitze.</summary>
    public bool Level { get; init; }

    /// <summary>Halbmesser der Laubwolken an den Ästen (bei Etagen und Säulen der Krone) und auf der Spitze, ihre Höhe zu Breite.</summary>
    public Span Ball { get; init; }
    public Span Cap { get; init; }
    public double Tall { get; init; } = 0.85;

    /// <summary>Statt Wolken flache Schirme aus zwei Lagen.</summary>
    public bool Flat => Tall < 0.45;

    /// <summary>Anteil fehlender Blätter und Anteil der Blätter am unteren Rand, an denen noch welche hängen.</summary>
    public double Gaps { get; init; } = 0.05;
    public double Hanging { get; init; }

    /// <summary>
    /// Dieser Anteil der Krone, von oben gerechnet, ist um den Stamm geschlossen: Sonst sähe er wie ein durchgestoßener Pfahl aus. 0: Die Art
    /// zeigt ihren Stamm bis oben.
    /// </summary>
    public double Closed { get; init; } = 0.45;

    /// <summary>Etagen: So schnell werden sie nach unten breiter (1 ein Kegel, kleiner eher eine Walze).</summary>
    public double Slope { get; init; } = 0.85;

    /// <summary>Wurzeln: Zahl (unter null: noch keine) und Länge. Sie zeigen sich erst an großen Bäumen.</summary>
    public Span Roots { get; init; } = new(-4.5, 5.2);
    public Span RootLength { get; init; } = new(1, 3.2);
}

/// <summary>
/// Die Gene aller Arten, je Art zwei bis vier Wuchsformen mit ihrem Gewicht; die erste ist die gewöhnliche. Alle Zahlen vorläufig von Claude
/// (nach Bildern eingestellt).
/// </summary>
public static class TreeGenes
{
    // ---------------- Laubbäume ----------------

    private static readonly TreeGenome Oak = new()
    {
        Crown = CrownKind.Boughs, Trunk = new(3.6, 16.7), Lean = new(-0.4, 1.6), Boughs = new(1.6, 9.2), Reach = new(1.4, 6.4), Ball = new(1.3, 2.7), Cap = new(1.6, 2.7),
    };

    private static readonly TreeGenome Maple = Oak with
    {
        Trunk = new(3.6, 17.7), Boughs = new(0.7, 10.2), Reach = new(1, 5.2), Rise = 0.8, From = 0.36, Tall = 1.15, Ball = new(1.2, 2.5), Cap = new(1.5, 2.6),
    };

    private static readonly TreeGenome CrimsonKing = Maple with { Reach = new(1, 4.8), Tall = 1.05, Gaps = 0.02, From = 0.32 };

    private static readonly TreeGenome Walnut = Oak with { Trunk = new(3.6, 17), Reach = new(1.6, 6.5), Rise = 0.35, Tall = 0.7, Boughs = new(1, 8.2) };

    /// <summary>Birke: immer eine Säule dick, die Krone schmal und fast bis unten geschlossen.</summary>
    private static readonly TreeGenome Birch = Oak with
    {
        Trunk = new(5.6, 18.2), Girth = new(1, 1), Lean = new(-0.3, 1.9), Boughs = new(-1.8, 9.2), Reach = new(0.5, 3.1), Rise = 0.75, From = 0.38, Tall = 1.15,
        Ball = new(0.95, 1.8), Cap = new(1.15, 1.9), Gaps = 0.12, Hanging = 0.22, Closed = 0.8, Roots = new(-4, 4.4), RootLength = new(1, 1.6),
    };

    /// <summary>Kapok: hoher kahler Stamm, oben ein weiter Schirm, unten Brettwurzeln.</summary>
    private static readonly TreeGenome Kapok = Oak with
    {
        Trunk = new(5, 24.8), Girth = new(0.8, 2.1), Taper = 0.75, Lean = new(-0.5, 1), Boughs = new(1.5, 10.2), Reach = new(1.4, 6.4), Rise = 0.3, From = 0.7, Tall = 0.55,
        Ball = new(1.3, 2.8), Cap = new(1.6, 2.8), Hanging = 0.05, Roots = new(-4, 6.4), RootLength = new(1.5, 3.4),
    };

    private static readonly TreeGenome Purpleheart = Kapok with
    {
        Trunk = new(3.7, 21.3), Boughs = new(0.8, 10.2), Reach = new(1, 5.2), Rise = 0.6, From = 0.52, Tall = 0.9, Ball = new(1.2, 2.7), Roots = new(-4.5, 5.4),
    };

    /// <summary>Akazie: kahler Stamm, der sich in wenige steile Äste teilt, darauf flache Schirme.</summary>
    private static readonly TreeGenome Acacia = Oak with
    {
        Trunk = new(3.6, 11.4), Girth = new(0.6, 1.7), Taper = 0.5, Closed = 0, Lean = new(-0.3, 1.8), Boughs = new(2, 6.2), Reach = new(1.2, 5), Rise = 0.6, Level = true, Tall = 0.3,
        Ball = new(1.2, 2.6), Cap = new(2.5, 2.9), Gaps = 0.04, Roots = new(-4, 4.4), RootLength = new(1, 2.2),
    };

    /// <summary>Ebenholz: Laub dicht um den Stamm, bis weit hinunter.</summary>
    private static readonly TreeGenome Ebony = Oak with
    {
        Crown = CrownKind.Column, Trunk = new(3.6, 15.2), Boughs = new(0, 0), From = 0.16, Closed = 0.75, Ball = new(1.5, 3.8), Cap = new(0.9, 2.4), Gaps = 0.03, Roots = new(-4, 4.6),
        RootLength = new(1, 2.2),
    };

    // ---------------- Nadelbäume ----------------

    private static readonly TreeGenome Pine = new()
    {
        Crown = CrownKind.Tiers, Trunk = new(5, 25.3), Girth = new(0.6, 1.4), Lean = new(-0.8, 0.8), From = 0.4, Ball = new(1.8, 6), Slope = 0.65, Gaps = 0.1, Roots = new(-4.5, 4.8),
        RootLength = new(1, 2.4),
    };

    private static readonly TreeGenome Larch = Pine with { Trunk = new(5.3, 26.8), From = 0.38, Ball = new(1.6, 5), Slope = 0.6, Gaps = 0.24, Hanging = 0.08 };

    /// <summary>Mammutbaum: auch ein gewöhnlicher steht schon auf 2 × 2 Säulen; schlanke Krone hoch oben.</summary>
    private static readonly TreeGenome Redwood = Pine with
    {
        Trunk = new(8, 34.4), Girth = new(1.2, 2.5), Taper = 0.82, Lean = new(0, 0), From = 0.42, Ball = new(1.9, 5.7), Slope = 0.45, Gaps = 0.08, Roots = new(-4, 6.4),
        RootLength = new(1.2, 3.4),
    };

    /// <summary>Sumpfzypresse: gerader Stamm mit abstehenden Ästen, an jeder Spitze ein Büschel Nadeln.</summary>
    private static readonly TreeGenome BaldCypress = Oak with
    {
        Trunk = new(5.3, 21.7), Girth = new(0.7, 1.8), Taper = 0.45, Lean = new(0, 0), Boughs = new(1.8, 8.2), Reach = new(1.5, 3.9), Rise = 0, From = 0.3, Tall = 0.7,
        Ball = new(1.1, 1.9), Cap = new(1.6, 2.3), Hanging = 0.1, Roots = new(-3.5, 6), RootLength = new(1, 2.4),
    };

    private static readonly TreeGenome MedCypress = Ebony with
    {
        Trunk = new(5, 15.7), Girth = new(1, 1), Lean = new(0, 0), From = 0.15, Ball = new(1.2, 2), Cap = new(1.4, 3), Roots = new(0, 0),
    };

    /// <summary>Bambus: immer gerade, ein Knick risse das dünne Rohr auseinander.</summary>
    private static readonly TreeGenome Bamboo = new()
    {
        Crown = CrownKind.Cane, Closed = 0, Trunk = new(5.3, 16.7), Girth = new(1, 1), From = 0.55, Ball = new(1.35, 1.8), Gaps = 0.25, Roots = new(0, 0),
    };

    // ---------------- Wuchsformen ----------------

    /// <summary>Hoch, die Laubwolken deutlich voneinander abgesetzt.</summary>
    private static TreeGenome Lofty(TreeGenome g) => g with
    {
        Trunk = g.Trunk * 1.2, From = System.Math.Max(g.From, 0.42), Reach = g.Reach * 0.85, Ball = g.Ball * 0.86, Cap = g.Cap * 0.85, Boughs = g.Boughs * 1.1,
    };

    /// <summary>Der Stamm teilt sich in zwei Gipfel.</summary>
    private static TreeGenome Twin(TreeGenome g) => g with { Fork = 0.45, Boughs = g.Boughs * 1.1, Reach = g.Reach * 0.8, Cap = g.Cap * 0.92, Lean = new(1, 2.6) };

    /// <summary>Niedrig und knorrig: krummer Stamm, lange flache Äste.</summary>
    private static TreeGenome Gnarled(TreeGenome g) => g with
    {
        Trunk = new(g.Trunk.Min, g.Trunk.Max * 0.72), Lean = new(0.8, 3), Rise = 0.25, From = 0.4, Reach = g.Reach * 1.12, Tall = g.Tall * 0.8,
    };

    /// <summary>Schief gewachsen.</summary>
    private static TreeGenome Bent(TreeGenome g) => g with { Lean = new(1, 3.4), Boughs = g.Boughs * 0.9 };

    /// <summary>Zwei Stockwerke: ein Teil der Äste setzt weit unter dem Schirm an.</summary>
    private static TreeGenome Storeyed(TreeGenome g) => g with { Level = false, From = 0.42, Boughs = g.Boughs * 1.15, Rise = System.Math.Max(0.35, g.Rise * 0.8) };

    /// <summary>Schlank, die Krone reicht weiter hinunter.</summary>
    private static TreeGenome Slender(TreeGenome g) => g with { Trunk = g.Trunk * 1.06, Ball = g.Ball * 0.72, From = g.From * 0.75, Slope = g.Slope * 0.8 };

    /// <summary>Breite Etagen auf kürzerem Stamm.</summary>
    private static TreeGenome Spreading(TreeGenome g) => g with { Trunk = g.Trunk * 0.88, Ball = g.Ball * 1.14, Slope = 1.05 };

    /// <summary>Freistehende alte Kiefer: langer kahler Stamm, oben ein paar flache Nadelwolken auf krummen Ästen.</summary>
    private static TreeGenome Umbrella(TreeGenome g) => g with
    {
        Crown = CrownKind.Boughs, Lean = new(0.4, 2.8), Boughs = new(1.5, 7), Reach = new(1.2, 4.4), Rise = 0.3, From = 0.62, Tall = 0.5, Ball = new(1.5, 2.4), Cap = new(1.6, 2.4),
        Gaps = 0.08,
    };

    private static readonly (double Weight, TreeGenome Genome)[][] Forms = Table();

    private static (double, TreeGenome)[][] Table()
    {
        var table = new (double, TreeGenome)[System.Enum.GetValues<TreeKind>().Length][];
        table[(int)TreeKind.Oak] = [(4, Oak), (3, Lofty(Oak)), (2, Twin(Oak)), (2, Gnarled(Oak))];
        table[(int)TreeKind.Birch] = [(4, Birch), (2, Twin(Birch)), (2, Bent(Birch)), (2, Lofty(Birch))];
        table[(int)TreeKind.Pine] = [(4, Pine), (2, Slender(Pine)), (2, Spreading(Pine)), (2, Umbrella(Pine))];
        table[(int)TreeKind.Maple] = [(4, Maple), (2, Lofty(Maple)), (2, Twin(Maple)), (1, Gnarled(Maple))];
        table[(int)TreeKind.Larch] = [(4, Larch), (3, Slender(Larch)), (2, Spreading(Larch))];
        table[(int)TreeKind.Walnut] = [(4, Walnut), (2, Gnarled(Walnut)), (2, Twin(Walnut)), (1, Lofty(Walnut))];
        table[(int)TreeKind.Acacia] = [(4, Acacia), (3, Bent(Acacia)), (3, Storeyed(Acacia))];
        table[(int)TreeKind.BaldCypress] = [(3, BaldCypress), (1, BaldCypress with { Rise = 0.3, Reach = BaldCypress.Reach * 0.85 })];
        table[(int)TreeKind.MedCypress] = [(3, MedCypress), (1, MedCypress with { From = 0.28, Trunk = MedCypress.Trunk * 0.9 })];
        table[(int)TreeKind.Redwood] = [(4, Redwood), (2, Slender(Redwood)), (2, Redwood with { From = 0.55, Ball = Redwood.Ball * 1.12, Gaps = 0.16 })];
        table[(int)TreeKind.Kapok] = [(4, Kapok), (3, Storeyed(Kapok)), (2, Twin(Kapok) with { Fork = 0.6 })];
        table[(int)TreeKind.Ebony] = [(3, Ebony), (2, Ebony with { From = 0.3, Trunk = Ebony.Trunk * 1.1 }), (2, Ebony with { Fork = 0.4, Lean = new(1, 2.4), Ball = Ebony.Ball * 0.85 })];
        table[(int)TreeKind.Purpleheart] = [(4, Purpleheart), (3, Lofty(Purpleheart)), (2, Twin(Purpleheart))];
        table[(int)TreeKind.CrimsonKing] = [(4, CrimsonKing), (2, Lofty(CrimsonKing)), (2, Twin(CrimsonKing))];
        table[(int)TreeKind.GreenBamboo] = table[(int)TreeKind.BrownBamboo] = [(3, Bamboo), (2, Bamboo with { From = 0.42, Ball = Bamboo.Ball * 0.9, Trunk = Bamboo.Trunk * 1.1 })];
        return table;
    }

    /// <summary>Die gewöhnliche Wuchsform der Art.</summary>
    public static TreeGenome Common(TreeKind kind) => Forms[(int)kind][0].Genome;

    /// <summary>Alle Wuchsformen der Art.</summary>
    public static IEnumerable<TreeGenome> Of(TreeKind kind) => Forms[(int)kind].Select(f => f.Genome);

    /// <summary>Eine Wuchsform nach Gewicht, <paramref name="r"/> in [0, 1).</summary>
    public static TreeGenome Pick(TreeKind kind, double r)
    {
        var forms = Forms[(int)kind];
        double left = 0;
        foreach (var form in forms) left += form.Weight;
        left *= r;
        foreach (var (weight, genome) in forms)
        {
            if (left < weight) return genome;
            left -= weight;
        }
        return forms[^1].Genome;
    }
}
