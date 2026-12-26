namespace Selfcraft.Core.World;

public static partial class Trees
{
    /// <summary>
    /// Wo unten an einem Baum Holz und Laub sein können, ohne ihn zu bauen: Holz auf den Säulen seines Stamms und seiner Wurzeln und erst ab <paramref name="Limbs"/> Blöcken über dem
    /// Fuß auch daneben (Äste, ein schiefer Stamm), Laub ab <paramref name="Leaves"/>. Alle Höhen gelten eher zu früh als zu spät.
    /// </summary>
    public readonly record struct TrunkBase(int Width, int Limbs, int Leaves, HashSet<(int Dx, int Dz)> Roots)
    {
        /// <summary>So hoch reicht eine Wurzel höchstens: Sie steigt je Säule um eine Stufe, am Stamm ist sie zwei Blöcke hoch.</summary>
        private const int RootTop = 3;

        /// <summary>Kann an dieser Stelle (vom untersten Stammblock aus) Holz sein?</summary>
        public bool MayBeWood(int dx, int dy, int dz) =>
            dy >= Limbs || dx >= 0 && dx < Width && dz >= 0 && dz < Width || dy <= RootTop && Roots.Contains((dx, dz));

        /// <summary>Ist hier ganz sicher nichts von diesem Baum?</summary>
        public bool IsClear(int dx, int dy, int dz) => dy < Leaves && !MayBeWood(dx, dy, dz);
    }

    /// <summary>Der Fuß dieses Baums, siehe <see cref="TrunkBase"/>.</summary>
    public static TrunkBase FootOf(TreePlan plan)
    {
        var t = new Traits(plan);
        var g = t.Genome;
        int from = (int)System.Math.Round(g.From * t.Trunk), limbs, leaves;
        switch (g.Crown)
        {
            case CrownKind.Boughs:
                // ein Zweig geht bis zu zwei Blöcke unter seinem Ast ab, und um jede Spitze hängt eine Wolke
                limbs = g.Level ? Headroom : System.Math.Max(Headroom, from - 2);
                leaves = limbs - 1 - (int)System.Math.Ceiling(System.Math.Max(t.Ball * 1.16, t.Cap) * System.Math.Max(g.Tall, 0.5) * 1.3 + 0.5);
                break;
            case CrownKind.Tiers: (limbs, leaves) = (System.Math.Max(Headroom, from - 1), from - 2); break; // unter jeder Etage hängen Zweigenden
            case CrownKind.Column: (limbs, leaves) = (System.Math.Max(Headroom, from), from); break;
            default: (limbs, leaves) = (int.MaxValue, from); break; // ein Rohr hat keine Äste
        }
        if (g.Hanging > 0) leaves -= 2;
        if (t.Lean > 0) limbs = System.Math.Min(limbs, t.Straight);
        return new TrunkBase(t.Width, limbs, System.Math.Max(1, leaves), [.. t.RootArms().SelectMany(arm => arm)]);
    }
}
