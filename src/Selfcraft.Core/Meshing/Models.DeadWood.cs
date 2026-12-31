using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Abgestorbene Bäume (<see cref="DeadWood"/>): Der Stamm ist rund wie ein liegender, am Boden läuft er in Wurzeln aus, und wo über ihm nichts mehr kommt, ist er
/// abgebrochen und splittert. Ein Ast verjüngt sich von dort, wo er ansitzt, und endet in dürren Zweigen.
/// </summary>
public static partial class Models
{
    public const int DeadWoodVariants = 5;

    private static readonly Dictionary<(ushort, int, int), IReadOnlyList<ModelBox>> DeadWoodCache = new();

    /// <summary>Für Symbol, Hand und Staub: ein Stück für sich.</summary>
    internal static IReadOnlyList<ModelBox>? DeadWoodBlock(ushort id) => DeadWood.IsDry(id) ? null
        : Shrunk(DeadWoodForm(id, DeadWood.IsTrunk(id) ? DeadWood.Up | DeadWood.Down : DeadWood.IsLimb(id) ? 2 : 0, 0));

    /// <param name="mask">Wohin das Holz weitergeht (<see cref="DeadWood.Mask"/>).</param>
    public static IReadOnlyList<ModelBox> DeadWoodForm(ushort id, int mask, int variant)
    {
        lock (Lock)
        {
            if (DeadWoodCache.TryGetValue((id, mask, variant), out var cached)) return cached;
            var list = new List<ModelBox>();
            int wood = DeadWood.WoodOf(id);
            if (wood >= 0)
            {
                int bark = WildWood.Look(wood).Bark, bare = DeadWood.Tile(DeadWood.TileBare + wood);
                if (DeadWood.IsTrunk(id)) DeadTrunk(list, DeadWood.BarkOf(id), bark, bare, mask, variant);
                else if (DeadWood.IsLimb(id)) DeadLimb(list, DeadWood.BarkOf(id) == DeadBark.Bare ? bare : bark, mask, variant);
                else if (DeadWood.IsFallen(id)) DeadFallen(list, (id - DeadWood.Fallen0) % 2 == 1, bare, variant);
                else DeadStump(list, bare, variant);
            }
            return DeadWoodCache[(id, mask, variant)] = list;
        }
    }

    private const int DeadSalt = 31;

    private static float DeadRange(int variant, int k, float from, float to) => DetailRange(DeadSalt, variant, k, from, to);

    private static void DeadTrunk(List<ModelBox> list, DeadBark kind, int bark, int bare, int mask, int variant)
    {
        const float r = 6.9f;
        int side = kind == DeadBark.Bare ? bare : bark, broken = DeadWood.Tile(DeadWood.TileBroken);
        bool goesOn = (mask & DeadWood.Up) != 0;
        float top = goesOn ? 16 : DeadRange(variant, 1, 8, 11.5f);
        Trunk(list, r, 0, top, side, broken, 0);
        // Risse und Astlöcher sitzen in jedem Block woanders; die Fasern laufen senkrecht durch
        if (kind == DeadBark.Bare)
            for (int k = 0; k < list.Count; k++) list[k] = list[k] with { Du = 0.27f * k, Dv = 0.2f * variant };
        if (!goesOn) Splinters(list, r, top, side, broken, variant);
        if (kind != DeadBark.Bare)
            for (int k = 0; k < 3; k++) // wo die Rinde schon abgefallen ist, schaut graues Holz heraus
            {
                // drei Streifen nebeneinander, verschieden lang: die Rinde blättert, sie ist nicht ausgeschnitten
                float from = DeadRange(variant, 10 + k, 0, 7), left = -r * OctagonSide;
                int face = (variant * 3 + k * 3) % 8;
                for (int n = 0; n < 3; n++)
                {
                    float wide = DeadRange(variant, 30 + k * 4 + n, 1, 2.4f), low = System.Math.Max(0, from + DeadRange(variant, 340 + k * 4 + n, -2.5f, 3)), to = System.Math.Min(top, low + DeadRange(variant, 360 + k * 4 + n, 3, 9));
                    float right = System.Math.Min(left + wide, r * OctagonSide);
                    if (to - low > 1.5f && right - left > 0.6f) list.Add(new ModelBox(8 + left, low, 8 + r - 0.6f, 8 + right, to, 8 + r + 0.08f + 0.04f * n, bare, RotY: 45 * face, Ox: 8, Oy: 0, Oz: 8));
                    left = right;
                }
            }
        if (kind == DeadBark.Mossy) TrunkMoss(list, r, top, variant);
        // Aststummel an der Seite: dort brach einmal ein Ast ab
        if (variant % 2 == 0)
        {
            float up = DeadRange(variant, 40, 3, 10), turn = DeadRange(variant, 41, 0, 360), half = DeadRange(variant, 42, 1, 1.6f);
            if (up + 3 < top)
                list.Add(new ModelBox(8 - half, up - half, 8 + r - 1.5f, 8 + half, up + half, 8 + r + DeadRange(variant, 43, 1.6f, 3.4f), side, broken, RotX: -DeadRange(variant, 44, 14, 38), RotY: turn, Ox: 8, Oy: up, Oz: 8));
        }
        if ((mask & DeadWood.Down) == 0) RootFlares(list, DeadSalt, side, variant);
    }

    /// <summary>Bruchkante: ein Kranz aus Splittern, auf einer Seite hoch, auf der anderen weggebrochen, und dazwischen Späne aus dem Kern.</summary>
    private static void Splinters(List<ModelBox> list, float r, float top, int side, int broken, int variant)
    {
        float high = DeadRange(variant, 50, 0, 1);
        for (int k = 0; k < 12; k++)
        {
            float wave = 0.5f + 0.5f * MathF.Cos((k / 12f + high) * MathF.Tau), up = 0.8f + 4.6f * wave * wave + DeadRange(variant, 60 + k, 0, 1.5f);
            float half = DeadRange(variant, 80 + k, 0.8f, 1.7f);
            list.Add(new ModelBox(8 - half, top - 3 - 0.4f * (k % 3), 8 + r - 1.5f, 8 + half, top + up, 8 + r - 0.1f * (k % 4), side, broken, RotX: DeadRange(variant, 100 + k, -3, 5), RotY: 30 * k, Ox: 8, Oy: top - 3, Oz: 8));
        }
        for (int k = 0; k < 6; k++)
        {
            float half = DeadRange(variant, 120 + k, 0.5f, 0.9f), out_ = DeadRange(variant, 130 + k, 0.5f, 4), wave = 0.5f + 0.5f * MathF.Cos((k / 6f + high) * MathF.Tau);
            list.Add(new ModelBox(8 - half, top - 1, 8 + out_ - half, 8 + half, top + 0.8f + 2.8f * wave, 8 + out_ + half, broken, RotX: DeadRange(variant, 140 + k, -9, 9), RotY: 60 * k + 17, Ox: 8, Oy: top - 1, Oz: 8));
        }
    }

    /// <summary>Moos wächst am Stamm von einer Seite her hinauf, darin ein paar Baumpilze.</summary>
    private static void TrunkMoss(List<ModelBox> list, float r, float top, int variant)
    {
        float half = r * OctagonSide;
        for (int k = 0; k < 5; k++)
        {
            int moss = BlockRegistry.TileDetail0 + BlockRegistry.DetailMoss + (variant + k) % BlockRegistry.DetailMosses;
            float to = k is 1 or 2 or 3 ? top : top * DeadRange(variant, 150 + k, 0.4f, 0.8f);
            list.Add(new ModelBox(8 - half, 0, 8 + r - 0.5f, 8 + half, to, 8 + r + 0.3f, moss, RotY: 45 * k, Ox: 8, Oy: 0, Oz: 8));
        }
        if (variant % 2 == 0) return;
        int fungus = BlockRegistry.TileDetail0 + BlockRegistry.DetailFungus;
        for (int k = 0; k < 3; k++)
        {
            float wide = DeadRange(variant, 160 + k, 1.4f, 2.4f), up = 2.5f + 4.2f * k + DeadRange(variant, 170 + k, -1, 1);
            if (up + 1 > top) break;
            float turn = 200 + 25 * k + DeadRange(variant, 180 + k, -20, 20);
            list.Add(new ModelBox(8 - wide, up, 8 + r - 1, 8 + wide, up + 0.9f, 8 + r + wide * 0.8f, fungus, RotY: turn, Ox: 8, Oy: 0, Oz: 8));
            list.Add(new ModelBox(8 - wide * 0.6f, up + 0.15f, 8 + r - 1, 8 + wide * 0.6f, up + 0.75f, 8 + r + wide * 1.3f, fungus, RotY: turn, Ox: 8, Oy: 0, Oz: 8));
        }
    }

    /// <summary>
    /// Ein Ast: von der Mitte des Blocks zu jeder Seite, an der er weitergeht, ein achteckiges Stück. Hat er nur eine, läuft er über die Mitte hinaus dünner aus und
    /// verzweigt sich; ohne Anschluss liegt nur ein Knüppel da.
    /// </summary>
    private static void DeadLimb(List<ModelBox> list, int tile, int mask, int variant)
    {
        const float thick = 2.6f;
        int arms = System.Numerics.BitOperations.PopCount((uint)mask), broken = DeadWood.Tile(DeadWood.TileBroken);
        for (int s = 0; s < 6; s++)
            if ((mask & 1 << s) != 0) LimbArm(list, s, -1, 8.4f, thick, tile, broken, 0, 0);
        if (arms > 1) return;
        int out_ = arms == 0 ? 0 : System.Numerics.BitOperations.TrailingZeroCount(mask) ^ 1; // weiter in die Gegenrichtung
        // Das Ende steigt an, dann gabelt es sich. Senkrechte Äste neigen sich stattdessen ein wenig
        float bend = DeadRange(variant, 200, 12, 26);
        LimbArm(list, out_, -1.5f, 7, thick * 0.78f, tile, broken, bend * 0.4f, 0);
        for (int k = 0; k < 5; k++)
        {
            float half = thick * DeadRange(variant, 210 + k, 0.2f, 0.38f), len = DeadRange(variant, 220 + k, 5, 9.5f), from = 0.5f + 1.3f * k;
            LimbArm(list, out_, from, from + len, half, tile, broken, bend * 0.4f + DeadRange(variant, 230 + k, 8, 40), (k % 2 == 0 ? 1 : -1) * DeadRange(variant, 240 + k, 16, 50));
        }
    }

    /// <summary>
    /// Achteckiges Aststück von der Blockmitte aus zur Seite <paramref name="s"/> (Reihenfolge von <see cref="DeadWood.Sides"/>), von <paramref name="from"/> bis
    /// <paramref name="to"/> Pixel, um <paramref name="lift"/> Grad angehoben und um <paramref name="yaw"/> Grad zur Seite gedreht.
    /// </summary>
    private static void LimbArm(List<ModelBox> list, int s, float from, float to, float r, int tile, int end, float lift, float yaw)
    {
        int plates = r > 1.5f ? 2 : 1;
        for (int k = 0; k < plates; k++)
        {
            // zwei gekreuzte Quader um 45 Grad ergäben mit schrägen Achsen mehr als eine Drehung: statt dessen einer hochkant, einer flach
            float a = plates == 1 ? r : k == 0 ? r : r * 0.62f, b = plates == 1 ? r : k == 0 ? r * 0.62f : r;
            if (s is 2 or 3)
            {
                float y0 = s == 2 ? 8 + from : 8 - to, y1 = s == 2 ? 8 + to : 8 - from;
                list.Add(new ModelBox(8 - a, y0, 8 - b, 8 + a, y1, 8 + b, tile, end, RotX: (s == 2 ? 1 : -1) * lift, RotY: yaw * 3, Ox: 8, Oy: 8, Oz: 8));
            }
            else // längs Z gebaut, dann um Y in die Richtung gedreht: die Fasern laufen mit
            {
                float turn = s switch { 0 => 90, 1 => 270, 4 => 0, _ => 180 };
                list.Add(new ModelBox(8 - a, 8 - b, 8 + from, 8 + a, 8 + b, 8 + to, tile, end, RotX: -lift, RotY: turn + yaw, Ox: 8, Oy: 8, Oz: 8, Grain: 1));
            }
        }
    }

    private static void DeadFallen(List<ModelBox> list, bool alongZ, int bare, int variant)
    {
        int broken = DeadWood.Tile(DeadWood.TileBroken);
        LogBody(list, alongZ, LogRadius, bare, broken);
        LogStub(list, alongZ, bare, broken, variant is 1 or 3 ? variant == 1 ? 1 : 4 : 0);
        if (variant != 2) return;
        int fungus = BlockRegistry.TileDetail0 + BlockRegistry.DetailFungus;
        for (int k = 0; k < 3; k++)
        {
            float at = DeadRange(variant, 300 + k, 2.5f, 13.5f), up = DeadRange(variant, 310 + k, 6, 10.5f), half = DeadRange(variant, 320 + k, 1.2f, 2);
            list.Add(OnLog(alongZ, 5, up, at - half, LogRadius + half * 0.9f, up + 0.9f, at + half, 0, fungus));
        }
    }

    private static void DeadStump(List<ModelBox> list, int bare, int variant)
    {
        int broken = DeadWood.Tile(DeadWood.TileBroken);
        float height = DeadRange(variant, 400, 6, 9.5f);
        Trunk(list, 6.7f, 0, height, bare, broken, DeadRange(variant, 401, 0, 45));
        Splinters(list, 6.7f, height, bare, broken, variant);
        RootFlares(list, DeadSalt, bare, variant);
    }

    /// <summary>Trockenes Feuerholz: das Scheit aus frischem Holz, in Grau.</summary>
    private static List<ModelBox> DryFirewoodBoxes() => [.. MfFirewood().Select(b => b with { Tile = DryTile(b.Tile), TopTile = DryTile(b.TopTile) })];

    private static int DryTile(int tile) => tile == BlockRegistry.TileLogSide ? DeadWood.Tile(DeadWood.TileDrySide) : tile == BlockRegistry.TileSplit0 ? DeadWood.Tile(DeadWood.TileDrySplit)
        : tile == BlockRegistry.TileLogTop ? DeadWood.Tile(DeadWood.TileDryEnd) : tile;
}
