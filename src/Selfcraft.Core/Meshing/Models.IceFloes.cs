using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Eisschollen (<see cref="IceFloes"/>): Platten mit ausgebrochenem Rand, die knapp aus dem Wasser schauen, jede etwas anders gekippt, dazwischen
/// Brocken und hochgestellte Bruchstücke. Der Rand jeder Platte besteht aus Streifen verschiedener Breite, dadurch ist ihr Umriss unregelmäßig. Sie ragen
/// über ihren Block hinaus, sonst sähe man das Raster der Blöcke als Lücken im Eis.
/// </summary>
public static partial class Models
{
    /// <summary>Abwandlungen; der Mesher wählt sie nach der Stelle in der Welt.</summary>
    public const int FloeVariants = 16;

    /// <summary>Höhenstufen für Nachbarblöcke, damit Platten, die sich überdecken, nicht in derselben Ebene liegen.</summary>
    public const int FloeLevels = 4;

    private static readonly Dictionary<int, IReadOnlyList<ModelBox>> FloeCache = new();

    /// <summary>Schollen eines Blocks: Kennung, Abwandlung und Höhenstufe (0 bis <see cref="FloeLevels"/> − 1).</summary>
    public static IReadOnlyList<ModelBox> IceFloe(ushort id, int variant, int level = 0)
    {
        int key = ((id - BlockIds.IceFloe) * FloeVariants + variant) * FloeLevels + level;
        lock (Lock)
        {
            if (!FloeCache.TryGetValue(key, out var boxes)) FloeCache[key] = boxes = Separate(BuildFloes(IceFloes.IsSnowy(id), IceFloes.IsKnit(id), variant, level));
            return boxes;
        }
    }

    /// <summary>So viele verschiedene lose Platten gibt es, die am Bug eines Eisbrechers hochkippen (<see cref="IceSlab"/>).</summary>
    public const int IceSlabs = 5;

    /// <summary>Eine lose Platte um ihre Mitte, Oberseite bei y = 0; mit <paramref name="snowy"/> liegt Schnee darauf.</summary>
    public static IReadOnlyList<ModelBox> IceSlab(int variant, bool snowy)
    {
        var rng = new Random(5113 + variant * 71);
        float R(float from, float to) => from + (to - from) * (float)rng.NextDouble();
        int edge = Harbor.TileOf(IceFloes.TileEdge), top = Harbor.TileOf(snowy ? IceFloes.TileSnow : IceFloes.TileFloe);
        var boxes = new List<ModelBox>();
        Floe(boxes, rng, R(8, 13), R(7, 11), R(2.4f, 3.2f), new ModelBox(0, 0, 0, 0, 0, 0, edge, TopTile: top, Du: R(0, 1), Dv: R(0, 1)));
        return Separate(boxes);
    }

    /// <summary>
    /// Eine Platte mit ausgebrochenem Rand, <paramref name="a"/> breit und <paramref name="b"/> lang, mit der Oberseite um den Drehpunkt von
    /// <paramref name="like"/>, der auch Kacheln und Drehung vorgibt. Innen ist sie ein Stück, nur der Rand besteht aus Streifen verschiedener Breite,
    /// die unter den Kern greifen: Stießen sie an ihn, blitzten durch die haarfeinen Fugen dunkle Punkte.
    /// </summary>
    private static void Floe(List<ModelBox> boxes, Random rng, float a, float b, float thick, in ModelBox like)
    {
        const float under = 1.5f, lower = 0.07f; // so weit, dass auch ein flacher Blick in der Stufe noch auf den Streifen trifft
        const int front = 1 << 2, behind = 1 << 3, left = 1 << 4, right = 1 << 5;
        float R(float from, float to) => from + (to - from) * (float)rng.NextDouble();
        int strips = b > 9 ? 4 : b > 5 ? 3 : 2;
        var cuts = new float[strips + 1];
        (cuts[0], cuts[strips]) = (-b / 2, b / 2);
        for (int i = 1; i < strips; i++) cuts[i] = b * ((i + R(-0.15f, 0.15f)) / strips - 0.5f);
        var wide = new float[2, strips];
        var core = new float[2];
        for (int s = 0; s < 2; s++)
        {
            core[s] = a;
            for (int i = 0; i < strips; i++)
            {
                wide[s, i] = a / 2 * (i == 0 || i == strips - 1 ? R(0.45f, 0.8f) : R(0.82f, 1));
                core[s] = System.Math.Min(core[s], wide[s, i] - 0.5f);
            }
        }
        var (x, y, z) = (like.Ox, like.Oy, like.Oz);
        boxes.Add(like with { X0 = x - core[0], X1 = x + core[1], Y0 = y - thick, Y1 = y, Z0 = z + cuts[0], Z1 = z + cuts[strips], Hide = left | right });
        for (int s = 0; s < 2; s++)
            for (int i = 0; i < strips; i++)
            {
                int hide = s == 0 ? right : left; // und die Seite zu einem breiteren Nachbarn sieht man nie
                if (i > 0 && wide[s, i - 1] >= wide[s, i]) hide |= front;
                if (i < strips - 1 && wide[s, i + 1] > wide[s, i]) hide |= behind;
                float inner = core[s] - under, z0 = cuts[i] + (i == 0 ? lower : 0), z1 = cuts[i + 1] - (i == strips - 1 ? lower : 0);
                boxes.Add(like with
                {
                    X0 = x + (s == 0 ? -wide[s, i] : inner), X1 = x + (s == 0 ? -inner : wide[s, i]), Y0 = y - thick - lower, Y1 = y - lower, Z0 = z + z0, Z1 = z + z1, Hide = hide,
                });
            }
    }

    private static List<ModelBox> BuildFloes(bool snowy, bool knit, int variant, int level)
    {
        var rng = new Random(9241 + variant * 977);
        var boxes = new List<ModelBox>();
        int edge = Harbor.TileOf(IceFloes.TileEdge), bare = Harbor.TileOf(IceFloes.TileFloe), snow = Harbor.TileOf(IceFloes.TileSnow);
        float water = BlockRegistry.LiquidHeight(BlockIds.Water) * 16, lift = water + 0.85f + level * 0.22f;
        float R(float from, float to) => from + (to - from) * (float)rng.NextDouble();

        // Platte um (cx, cz), a breit und b lang, um ihre Mitte gedreht und gekippt
        void Plate(float cx, float cz, float a, float b, float tilt, float thick, float raise = 0)
        {
            float top = lift + raise + boxes.Count * 0.01f, yaw = R(-44, 44), pitch = R(-tilt, tilt), roll = R(-tilt, tilt);
            int cover = snowy && rng.NextDouble() < 0.85 ? snow : bare; // manche Platte liegt auf dem Kopf
            Floe(boxes, rng, a, b, thick, new ModelBox(0, 0, 0, 0, 0, 0, edge, RotX: pitch, RotY: yaw, RotZ: roll, Ox: cx, Oy: top, Oz: cz,
                TopTile: cover, Du: variant * 0.31f + cx / 16, Dv: variant * 0.47f + cz / 16));
        }

        // Bruchstück, das sich im Gedränge aufgestellt hat
        void Upright(float cx, float cz, float a, float b)
        {
            float yaw = R(-70, 70), thick = R(1.8f, 2.4f);
            boxes.Add(new ModelBox(cx - a / 2, water - 1 - thick, cz - b / 2, cx + a / 2, water - 1, cz + b / 2, edge, RotX: R(32, 52), RotY: yaw, Ox: cx, Oy: water - 1, Oz: cz,
                TopTile: bare, Du: R(0, 1), Dv: R(0, 1)));
        }

        switch (variant % 4)
        {
            case 0:
                Plate(R(6, 8.5f), R(6, 9), R(11, 13.5f), R(9, 11), 3, 2.8f);
                Plate(R(13, 15), R(13, 15), R(5, 7), R(4, 6), 6, 2.2f);
                Plate(R(1, 3), R(13.5f, 15), R(3.5f, 5), R(3, 4), 9, 2);
                break;
            case 1:
                Plate(R(4, 5.5f), R(4, 6), R(8.5f, 10), R(7.5f, 9), 4, 2.6f);
                Plate(R(11.5f, 13), R(11, 12.5f), R(8, 9.5f), R(6.5f, 8.5f), 4.5f, 2.4f, 0.12f);
                Plate(R(12, 14), R(2, 4), R(3.5f, 5), R(3.5f, 5), 9, 2);
                break;
            case 2:
                Plate(R(3, 4.5f), R(3, 4.5f), R(5.5f, 7.5f), R(5, 6.5f), 7, 2.3f);
                Plate(R(11, 13), R(4, 5.5f), R(6, 8), R(4.5f, 6), 6, 2.4f, 0.1f);
                Plate(R(4, 6), R(11.5f, 13), R(6, 7.5f), R(5, 7), 6, 2.2f, 0.2f);
                Plate(R(12, 13.5f), R(12, 13.5f), R(4, 5.5f), R(4, 5), 9, 2);
                break;
            default:
                Plate(R(5, 7), R(9, 11), R(9, 11.5f), R(8, 9.5f), 4, 2.7f);
                Upright(R(11.5f, 13), R(4, 5.5f), R(5, 6.5f), R(4.5f, 6));
                Plate(R(3, 4), R(2, 3), R(4, 5.5f), R(3, 4.5f), 8, 2, 0.1f);
                break;
        }
        // Zusammengefroren: dünnes, dunkles neues Eis füllt die Lücken
        if (knit) boxes.Add(new ModelBox(0, water - 0.6f, 0, 16, water + 0.35f, 16, Harbor.TileOf(IceFloes.TileSkin), Hide: 0b111110));
        return boxes;
    }
}
