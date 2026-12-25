using Selfcraft.Core.Gen;

namespace Selfcraft.Core.World;

/// <summary>
/// Aus Genen wird ein Baum: erst das Holz (Stamm, Gabel, Äste, Wurzeln), dann das Laub darum. Alles Laub hängt über höchstens
/// <see cref="LeafHold"/> Blätter am Holz, sonst fällt es weg: So schwebt nichts, und nichts zerfällt.
/// </summary>
public static partial class Trees
{
    /// <summary>Kronen und Wurzeln reichen höchstens so weit waagrecht vom Stamm (Rand, den die Welterzeugung um jeden Chunk mitrechnet).</summary>
    public const int MaxReach = 8;

    /// <summary>So weit reicht eine Krone höchstens über die Stammspitze und eine Wurzel am Hang unter den Stammfuß.</summary>
    public const int MaxAboveTop = 6, MaxBelow = 3;

    /// <summary>So hoch reicht ein Baum höchstens über den Boden (höchster Stamm samt Krone).</summary>
    public static int MaxHeight { get; } =
        Enum.GetValues<TreeKind>().SelectMany(TreeGenes.Of).Max(g => (int)System.Math.Round(g.Trunk.Max)) + MaxAboveTop;

    /// <summary>In dieser Säule steht keine Wurzel (Wasser, Höhleneingang): Wert der Bodenfunktion von <see cref="Shape(TreePlan, Func{int, int, int, double}, Func{int, int, int}?)"/>.</summary>
    public const int NoGround = -1000;

    /// <summary>So viele Blätter weit hängt Laub höchstens am Holz (wie der Laubzerfall des Servers).</summary>
    private const int LeafHold = 4;

    /// <summary>So viel Luft bleibt unter jedem Ast: Zwischen Ästen und Fels säße man sonst fest.</summary>
    private const int Headroom = 3;

    /// <summary>So viel macht der Würfel bei jedem Gen aus, der Rest ist Wuchs; so krumm steigt der Wuchs (gewöhnlich ist näher an jung als am Riesen).</summary>
    private const double Luck = 0.25, GrowthCurve = 1.5;

    /// <summary>Stammhöhe dieses Baums.</summary>
    public static int TrunkHeight(TreePlan plan) => new Traits(plan).Trunk;

    /// <summary>Stammbreite dieses Baums (1 oder 2 Säulen, bei 2 von der Stammstelle nach +x und +z).</summary>
    public static int TrunkWidth(TreePlan plan) => new Traits(plan).Width;

    /// <summary>So viele Blöcke weit steht der Stamm senkrecht über seinem Fuß, bevor er sich neigen oder gabeln kann.</summary>
    public static int StraightTrunk(TreePlan plan) => new Traits(plan).Straight;

    /// <summary>
    /// Platz, den dieser Baum um sich braucht (Halbmesser in Blöcken, etwa seine Krone): Zwei Stämme stehen nie näher als ein Teil der Summe
    /// ihrer beiden Halbmesser.
    /// </summary>
    public static double Footprint(TreePlan plan) => new Traits(plan).CrownRadius();

    /// <summary>
    /// Der ganze Baum relativ zum untersten Stammblock: Stamm von 0 bis <see cref="TrunkHeight(TreePlan)"/> − 1, darum Äste und Laub, unten die
    /// Wurzeln. <paramref name="coin"/> liefert für eine Stelle (relativ) eine Zufallszahl in [0, 1) für ausgefranste Ränder.
    /// <paramref name="ground"/> sagt, wie viele Blöcke der Boden einer Säule höher liegt als am Stammfuß (oder <see cref="NoGround"/>); ohne
    /// sie ist er eben. Wurzeln folgen ihm, Äste halten Abstand, und im Hang wächst nichts.
    /// </summary>
    public static List<(int Dx, int Dy, int Dz, ushort Id)> Shape(TreePlan plan, Func<int, int, int, double> coin, Func<int, int, int>? ground = null) =>
        TreeBuilder.Build(plan.Kind, new Traits(plan), coin, ground);

    /// <summary>
    /// Die mittlere Form der Art mit dieser Stammhöhe: gewöhnliche Wuchsform, jedes Gen in der Mitte seiner Spanne, gerader Stamm. Wohin die Äste
    /// zeigen, sagt <paramref name="coin"/>.
    /// </summary>
    public static List<(int Dx, int Dy, int Dz, ushort Id)> Shape(TreeKind kind, int trunk, Func<int, int, int, double> coin) =>
        TreeBuilder.Build(kind, new Traits(kind, trunk, Hashing.Mix((ulong)(coin(0, trunk + 200, 0) * (1L << 53)))), coin, null);

    /// <summary>Stammhöhe eines gewöhnlichen Baums der Art; <paramref name="h"/> ist eine beliebige Zufallszahl.</summary>
    public static int TrunkHeight(TreeKind kind, ulong h) => new Traits(kind, TreeGenes.Common(kind), 0.5, h).Trunk;

    /// <summary>Wurzelsäulen dieses Baums auf ebenem Boden (am Hang sind es höchstens so viele).</summary>
    public static IEnumerable<(int Dx, int Dz)> RootColumns(TreePlan plan) => new Traits(plan).RootArms().SelectMany(arm => arm);

    /// <summary>Was an einem Baum gewürfelt wird; die Nummer steht in jedem Wurf, damit neue Gene die alten nicht verschieben.</summary>
    private enum Gene
    {
        Form, Trunk, Girth, Lean, LeanTo, LeanAt, Boughs, Reach, Ball, Cap, Roots, RootLength, Turn, BoughAt, BoughTurn, BoughLength, BoughRise, BoughBall, Twig, TwigTurn, Lump, LumpTurn,
        RootTurn, RootTo, Tier, TierArms, TierTurn, Layer, Hang, Sway,
    }

    /// <summary>Die Werte eines Baums, aus seinen Genen, seinem Wuchs und seinem Würfel.</summary>
    private readonly struct Traits
    {
        private readonly TreeKind _kind;
        private readonly ulong _dice;
        private readonly double _grown; // Stelle in jeder Spanne, 0 bis 1 − Luck; bei der mittleren Form die Stelle selbst
        private readonly bool _mean;

        public Traits(TreePlan plan) : this(plan.Kind, TreeGenes.Pick(plan.Kind, Roll(plan.Dice, Gene.Form)), plan.Size, plan.Dice) { }

        public Traits(TreeKind kind, TreeGenome genome, double size, ulong dice)
        {
            (_kind, Genome, _dice) = (kind, genome, dice);
            _grown = System.Math.Pow(System.Math.Clamp(size, 0, 1), GrowthCurve) * (1 - Luck);
            Trunk = (int)System.Math.Round(At(genome.Trunk, Gene.Trunk));
        }

        /// <summary>Die mittlere Form mit dieser Stammhöhe.</summary>
        public Traits(TreeKind kind, int trunk, ulong dice)
        {
            (_kind, Genome, _dice, Trunk, _mean) = (kind, TreeGenes.Common(kind), dice, trunk, true);
            _grown = System.Math.Clamp((trunk - Genome.Trunk.Min) / (Genome.Trunk.Max - Genome.Trunk.Min), 0, 1);
        }

        /// <summary>Die mittlere Form der Art (gerade, ohne Gabel) statt eines gewürfelten Baums.</summary>
        public bool Mean => _mean;

        public TreeGenome Genome { get; }
        public int Trunk { get; }
        public int Width => At(Genome.Girth, Gene.Girth) >= 1.5 ? 2 : 1;
        public int Straight => System.Math.Clamp(Trunk - 2, 3, 5);
        public int Lean => _mean ? 0 : Count(Genome.Lean, Gene.Lean);
        public int Boughs => Count(Genome.Boughs, Gene.Boughs);
        public double Ball => At(Genome.Ball, Gene.Ball);
        public double Cap => At(Genome.Cap, Gene.Cap);

        private static double Roll(ulong dice, Gene gene, int i = 0, int k = 0) => Hashing.Unit((long)dice, (int)gene, i, k);

        /// <summary>Wurf in [0, 1) für dieses Gen, für den Ast (die Etage, die Wurzel) <paramref name="i"/>.</summary>
        public double Roll(Gene gene, int i = 0, int k = 0) => Roll(_dice, gene, i, k);

        private double At(Span span, Gene gene) => span.At(_mean ? _grown : _grown + Luck * Roll(gene));

        private int Count(Span span, Gene gene) => System.Math.Max(0, (int)System.Math.Round(At(span, gene)));

        /// <summary>Höhe in der Krone (0 unterster Ast, 1 oberster), Länge und Laubballen des Asts <paramref name="i"/>. Unten sind sie am längsten.</summary>
        public (double Height, double Length, double Ball) Bough(int i, int count)
        {
            double height = count == 1 ? 0.5 : (i + 0.7 * (Roll(Gene.BoughAt, i) - 0.5)) / (count - 1);
            height = System.Math.Clamp(height, 0, 1);
            double length = At(Genome.Reach, Gene.Reach) * (Genome.Level ? 1 : 1 - 0.45 * height) * (0.8 + 0.4 * Roll(Gene.BoughLength, i));
            return (height, length, Ball * (Genome.Level ? 1 : 1 - 0.12 * height) * (0.84 + 0.32 * Roll(Gene.BoughBall, i)));
        }

        /// <summary>
        /// Halbmesser der Krone, wie sie im Mittel ringsum steht: Wohin ein Ast zeigt, reicht sie bis ans Ende seiner Laubwolke, sonst nur so weit
        /// wie die Wolke auf der Spitze. Fünf Äste stehen ringsum.
        /// </summary>
        public double CrownRadius()
        {
            double half = (Width - 1) / 2.0;
            if (Genome.Crown != CrownKind.Boughs) return System.Math.Min(MaxReach, half + Ball + 0.3);
            int count = Boughs;
            double wider = 0;
            for (int i = 0; i < count; i++)
            {
                var (_, length, ball) = Bough(i, count);
                wider += System.Math.Max(0, System.Math.Min(length + ball, MaxReach) - Cap);
            }
            return System.Math.Min(MaxReach, half + Cap + wider / System.Math.Max(5, count) + (Genome.Fork > 0 ? 0.5 : 0));
        }

        /// <summary>Die Wurzeln, jede als Reihe von Säulen vom Stamm nach außen, eine neben der anderen.</summary>
        public List<List<(int Dx, int Dz)>> RootArms()
        {
            var arms = new List<List<(int, int)>>();
            int count = _mean ? 0 : Count(Genome.Roots, Gene.Roots), w = Width;
            if (count == 0) return arms;
            var taken = new HashSet<(int, int)>();
            double turn = Roll(Gene.RootTurn) * System.Math.Tau, c = (w - 1) / 2.0;
            for (int i = 0; i < count; i++)
            {
                double angle = turn + (i + 0.5 * (Roll(Gene.RootTo, i) - 0.5)) / count * System.Math.Tau;
                double ux = System.Math.Cos(angle), uz = System.Math.Sin(angle);
                int length = System.Math.Clamp((int)System.Math.Round(At(Genome.RootLength, Gene.RootLength) * (0.7 + 0.6 * Roll(Gene.RootLength, i + 1))), 1, 3);
                var arm = new List<(int, int)>();
                int x = ux > 0 ? w - 1 : 0, z = uz > 0 ? w - 1 : 0;
                while (arm.Count < length)
                {
                    // immer ein Schritt über eine Seite, sonst hinge die Wurzel nur an einer Ecke; der näher an der Richtung bleibt
                    int sx = ux > 0 ? 1 : -1, sz = uz > 0 ? 1 : -1;
                    double offX = System.Math.Abs((x + sx - c) * uz - (z - c) * ux), offZ = System.Math.Abs((x - c) * uz - (z + sz - c) * ux);
                    if (offX <= offZ) x += sx;
                    else z += sz;
                    if (!taken.Add((x, z))) break;
                    arm.Add((x, z));
                }
                if (arm.Count > 0) arms.Add(arm);
            }
            return arms;
        }
    }
}
