using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

// Wildnis, Gruppe Ufer: Modelle der Blöcke ab BlockIds.ShoreFrom
public static partial class Models
{
    /// <summary>Höhe der Wasserfläche über dem Wasserspiegel-Block, vom Block darüber aus gesehen (Pixel, siehe <see cref="BlockRegistry.LiquidHeight"/>).</summary>
    private const float WaterLine = (0.88f - 1) * 16;

    /// <summary>So viele Abwandlungen hat dieser Block (mindestens 1); der Mesher wählt nach der Stelle in der Welt.</summary>
    private static int ShoreVariants(ushort id) => BlockIds.IsReed(id) ? 10 : id == BlockIds.WaterLily ? ShoreParts.PadLayouts * 4 : id == BlockIds.WaterLilyBloom ? 8 : 6;

    /// <summary>Modell eines Blocks der Gruppe, oder null (kein Modellblock).</summary>
    private static IReadOnlyList<ModelBox>? ShoreModel(ushort id, int variant) => id switch
    {
        BlockIds.Cattail or BlockIds.CattailInWater => CattailModel(variant, id == BlockIds.CattailInWater ? -16 : 0),
        BlockIds.Reed or BlockIds.ReedInWater => ReedModel(variant, id == BlockIds.ReedInWater ? -16 : 0),
        BlockIds.WaterLily => [Pads(variant % ShoreParts.PadLayouts, variant / ShoreParts.PadLayouts, WaterLine + 0.3f)],
        BlockIds.WaterLilyBloom => LilyBloom(variant),
        BlockIds.Pondweed => PondweedModel(variant),
        _ => null,
    };

    private static float ShoreRoll(int kind, int variant, int part, int k) => (float)Gen.Hashing.Unit(5501 + kind * 97 + variant, part, k, 5);

    /// <summary>
    /// Rohrkolben: aufrechte, schmale Blätter aus einem Horst, dazwischen Halme mit dem braunen Kolben und seiner Spitze. Jede Abwandlung
    /// steht anders dicht und hoch, die letzten sind junge Pflanzen ohne Kolben.
    /// </summary>
    private static List<ModelBox> CattailModel(int variant, float foot)
    {
        var list = new List<ModelBox>();
        float U(int part, int k) => ShoreRoll(0, variant, part, k);
        bool young = variant >= 8;
        float tall = young ? 13 + 4 * U(90, 0) : 20 + 9 * U(90, 0);
        int stalks = young ? 0 : 2 + variant % 3, leaves = young ? 8 : 9 + variant % 3;
        for (int i = 0; i < stalks; i++)
        {
            float x = 8 + (U(i, 0) - 0.5f) * 10, z = 8 + (U(i, 1) - 0.5f) * 10, top = tall * (0.82f + 0.3f * U(i, 2)), rz = (U(i, 4) - 0.5f) * 11;
            float spike = 4 + 1.8f * U(i, 5), at = top - spike - 1.6f;
            list.Add(Stick(x, z, foot, at, 0.6f, ShoreParts.Stalk, foot, 0, rz));
            var cob = Stick(x, z, at, at + spike, 1.6f, ShoreParts.Spike, foot, 0, rz);
            list.Add(cob);
            list.Add(cob with { RotY = 45, Y0 = cob.Y0 + 0.25f, Y1 = cob.Y1 - 0.25f }); // achteckig statt kantig, die Enden etwas gestuft
            list.Add(Stick(x, z, at + spike, top + 0.6f, 0.4f, ShoreParts.Stalk, foot, 0, rz));
        }
        for (int i = 0; i < leaves; i++)
        {
            float x = 8 + (U(20 + i, 0) - 0.5f) * 10, z = 8 + (U(20 + i, 1) - 0.5f) * 10, lean = 4 + 13 * U(20 + i, 2), turn = U(20 + i, 3) * 360;
            list.Add(Blade(x, z, foot, tall * (0.7f + 0.35f * U(20 + i, 4)), 1.5f, ShoreParts.CattailLeaf, foot, lean, turn));
        }
        return list;
    }

    /// <summary>
    /// Schilf: dichte, hohe Halme mit abstehenden Blättern und einer lockeren Rispe; bis gut zweieinhalb Blöcke, die letzten Abwandlungen niedrig.
    /// </summary>
    private static List<ModelBox> ReedModel(int variant, float foot)
    {
        var list = new List<ModelBox>();
        float U(int part, int k) => ShoreRoll(1, variant, part, k);
        bool young = variant >= 8;
        float tall = young ? 16 + 5 * U(90, 0) : 27 + 11 * U(90, 0);
        int stalks = 4 + variant % 2;
        for (int i = 0; i < stalks; i++)
        {
            float x = 8 + (U(i, 0) - 0.5f) * 12, z = 8 + (U(i, 1) - 0.5f) * 12, top = tall * (0.72f + 0.32f * U(i, 2)), rx = (U(i, 3) - 0.5f) * 10, rz = (U(i, 4) - 0.5f) * 10;
            list.Add(Stick(x, z, foot, top, 0.5f, ShoreParts.Stalk, foot, rx, rz));
            // oben eine Rispe oder, bei jungen Halmen, das eingerollte letzte Blatt
            bool plume = !young && U(i, 5) < 0.7f;
            float half = plume ? 1.5f : 0.5f;
            list.Add(new ModelBox(x - half, top - 2, z - half, x + half, top + (plume ? 6.5f : 5), z + half,
                BlockRegistry.TileShore0 + (plume ? ShoreParts.Plume : ShoreParts.ReedLeaf), RotX: rx, RotZ: rz, Ox: x, Oy: foot, Oz: z, Cross: true));
            // Blätter abwechselnd am Halm, unten länger, oben steiler
            for (int k = 0; k < 3; k++)
            {
                float at = top * (0.22f + 0.22f * k + 0.08f * U(i, 6 + k)), turn = U(i, 9) * 360 + k * 150;
                // Fuß des Blatts auf dem geneigten Halm
                float lift = at - foot, bx = x - MathF.Sin(rz * MathF.PI / 180) * lift, bz = z + MathF.Sin(rx * MathF.PI / 180) * lift;
                list.Add(Blade(bx, bz, at, at + 12 - 1.5f * k + 4 * U(i, 12 + k), 1.05f, ShoreParts.ReedLeaf, at, 46 - 10 * k, turn));
            }
        }
        return list;
    }

    /// <summary>Senkrechter Stab um (x, z), geneigt um seinen Fuß.</summary>
    private static ModelBox Stick(float x, float z, float y0, float y1, float width, int part, float foot, float rx, float rz) =>
        new(x - width / 2, y0, z - width / 2, x + width / 2, y1, z + width / 2, BlockRegistry.TileShore0 + part, RotX: rx, RotZ: rz, Ox: x, Oy: foot, Oz: z);

    /// <summary>Schmales Blatt aus zwei gekreuzten, spitz zulaufenden Flächen, um den Fuß geneigt und in die Richtung <paramref name="turn"/> gedreht.</summary>
    private static ModelBox Blade(float x, float z, float y0, float y1, float width, int part, float foot, float lean, float turn) =>
        new(x - width / 2, y0, z - width / 2, x + width / 2, y1, z + width / 2, BlockRegistry.TileShore0 + part, RotX: lean, RotY: turn, Ox: x, Oy: foot, Oz: z, Cross: true);

    /// <summary>Schwimmende Blätter: eine Fläche über das ganze Feld, die Blätter malt die Kachel (rund, mit Kerbe).</summary>
    private static ModelBox Pads(int layout, int quarter, float y) =>
        new(0, y, 0, 16, y + 0.2f, 16, BlockRegistry.TileShore0 + ShoreParts.Pads0 + layout, RotY: quarter * 90, Ox: 8, Oy: y, Oz: 8);

    /// <summary>Seerosenblüte über ihren Blättern: zwei Kränze aus schmalen Blütenblättern, innen steiler, gelbe Mitte; weiß oder rosa.</summary>
    private static List<ModelBox> LilyBloom(int variant)
    {
        float y = WaterLine + 0.3f;
        var list = new List<ModelBox> { Pads(variant % ShoreParts.PadLayouts, variant / 2 % 4, y) };
        int petal = BlockRegistry.TileShore0 + (variant % 4 == 3 ? ShoreParts.PetalPink : ShoreParts.PetalWhite);
        float cx = 8 + (ShoreRoll(2, variant, 0, 0) - 0.5f) * 5, cz = 8 + (ShoreRoll(2, variant, 0, 1) - 0.5f) * 5, size = 0.9f + 0.3f * ShoreRoll(2, variant, 0, 2);
        for (int ring = 0; ring < 2; ring++)
        for (int i = 0; i < 8 - ring * 2; i++)
        {
            float turn = i * 360f / (8 - ring * 2) + ring * 22, length = (ring == 0 ? 3.1f : 2.3f) * size, half = (ring == 0 ? 0.62f : 0.5f) * size;
            list.Add(new ModelBox(cx - half, y + 0.5f + ring * 0.25f, cz + 0.3f, cx + half, y + 0.85f + ring * 0.25f, cz + 0.3f + length, petal,
                RotX: ring == 0 ? -24 : -52, RotY: turn, Ox: cx, Oy: y + 0.5f + ring * 0.25f, Oz: cz));
        }
        list.Add(new ModelBox(cx - 0.6f, y + 0.4f, cz - 0.6f, cx + 0.6f, y + 1.6f, cz + 0.6f, BlockRegistry.TileShore0 + ShoreParts.Stamen, RotY: 45, Ox: cx, Oy: y, Oz: cz));
        return list;
    }

    /// <summary>Laichkraut: kleine schmale Schwimmblätter, darunter hängen die Stängel mit ihren Blättern ins Wasser.</summary>
    private static List<ModelBox> PondweedModel(int variant)
    {
        float y = WaterLine + 0.25f;
        var list = new List<ModelBox>
        {
            new(0, y, 0, 16, y + 0.2f, 16, BlockRegistry.TileShore0 + ShoreParts.WeedPads, RotY: variant % 4 * 90, Ox: 8, Oy: y, Oz: 8),
        };
        for (int i = 0; i < 3; i++)
        {
            float x = 8 + (ShoreRoll(3, variant, i, 0) - 0.5f) * 9, z = 8 + (ShoreRoll(3, variant, i, 1) - 0.5f) * 9, wide = 2.2f + ShoreRoll(3, variant, i, 2);
            list.Add(new ModelBox(x - wide, y - 13 - 3 * ShoreRoll(3, variant, i, 3), z - wide, x + wide, y - 0.4f, z + wide, BlockRegistry.TileShore0 + ShoreParts.WeedStems,
                RotX: (ShoreRoll(3, variant, i, 4) - 0.5f) * 18, RotZ: (ShoreRoll(3, variant, i, 5) - 0.5f) * 18, Ox: x, Oy: y, Oz: z, Cross: true));
        }
        return list;
    }
}
