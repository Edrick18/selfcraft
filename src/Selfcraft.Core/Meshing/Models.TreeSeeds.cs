using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Körper der Baumsamen, Keimlinge und Setzlinge (<see cref="TreeSeeds"/>) für Fach, Hand, Boden und Topf, aus den Bausteinen der Pflanzen (<c>Models.FormsPlant.cs</c>).
/// Der Setzling trägt Laub und Rinde seiner Art; als Erstes kommt immer das Stück Rasen, im Topf bleibt es weg.
/// </summary>
public static partial class Models
{
    private static List<ModelBox>? BuildTreeSprout(ushort id) =>
        TreeSeeds.KindOf(id) is not { } kind || kind == TreeKind.Oak ? null : TreeSeeds.IsSapling(id) ? TsSapling(kind) : TreeSeeds.IsSeedling(id) ? TsSeedling(kind) : TsSeed(kind);

    private static List<ModelBox> TsSapling(TreeKind kind)
    {
        var (log, leaves) = (BlockRegistry.Get(Trees.Def(kind).Log), BlockRegistry.Get(Trees.Def(kind).Leaves));
        int bark = log.TileSide, end = log.TileTop, leaf = leaves.TileSide;
        var l = new List<ModelBox> { PfSod() };

        void Stem(float top, float half = 0.6f) => l.Add(PB(8 - half, 4.6f, 8 - half, 8 + half, top, 8 + half, bark, end));
        void Twig(float y, float length, float tilt, float yaw) => PfLean(l, [PB(7.75f, y, 7.75f, 8.25f, y + length, 8.25f, bark)], tilt, yaw, 8, y, 8);
        void Crown(params (float X, float Y, float Z, float Size, float Turn)[] cubes)
        {
            foreach (var (x, y, z, size, turn) in cubes) l.Add(PfCube(x, y, z, size, turn, leaf));
        }
        // flache Lage aus Laub: Quirl eines Nadelbaums, Schirm einer Akazie, Stück einer Säule
        void Tier(float x, float y, float z, float wide, float high, float turn) => l.Add(PC(x, y, z, wide / 2, high / 2, wide / 2, leaf, 0, turn, 0));

        switch (kind)
        {
            case TreeKind.Birch:
                Stem(12.4f, 0.45f);
                Twig(7.6f, 3.4f, 50, 80);
                Twig(8.8f, 3.2f, 48, 215);
                Twig(10.2f, 2.6f, 45, 330);
                Crown((10.6f, 9.4f, 8.4f, 2.6f, 20), (6.4f, 10.6f, 6.0f, 2.5f, 55), (7.0f, 11.8f, 9.8f, 2.4f, 35), (8.1f, 13.2f, 8.0f, 3.2f, 12), (8.6f, 15.1f, 7.8f, 2.0f, 48), (10.0f, 12.0f, 7.0f, 2.0f, 70));
                break;
            case TreeKind.Walnut:
                Stem(9.0f, 0.7f);
                Twig(6.4f, 4.4f, 60, 95);
                Twig(7.2f, 4.2f, 58, 265);
                Crown((8.0f, 11.0f, 8.0f, 4.6f, 18), (11.4f, 9.6f, 7.8f, 3.8f, 50), (4.7f, 9.8f, 8.1f, 3.8f, 32), (8.3f, 10.0f, 11.0f, 3.4f, 8), (7.7f, 10.2f, 5.1f, 3.4f, 61));
                break;
            case TreeKind.Kapok:
                Stem(12.0f, 0.75f);
                l.Add(PR(8, 4.6f, 7.7f, 9.8f, 6.2f, 8.3f, bark, 0, 30, 0, 8, 4.6f, 8)); // Brettwurzeln
                l.Add(PR(8, 4.6f, 7.7f, 9.8f, 6.0f, 8.3f, bark, 0, 152, 0, 8, 4.6f, 8));
                l.Add(PR(8, 4.6f, 7.7f, 9.8f, 6.1f, 8.3f, bark, 0, 268, 0, 8, 4.6f, 8));
                Tier(8, 12.9f, 8, 8.4f, 2.2f, 20);
                Tier(8.3f, 14.7f, 7.8f, 5.2f, 1.8f, 52);
                Crown((4.9f, 12.2f, 9.6f, 2.8f, 41), (11.2f, 12.3f, 6.6f, 2.8f, 8));
                break;
            case TreeKind.Purpleheart:
                Stem(9.6f, 0.55f);
                Twig(6.8f, 3.2f, 42, 60);
                Crown((8.0f, 10.4f, 8.0f, 4.0f, 24), (8.4f, 13.2f, 7.7f, 3.4f, 51), (6.2f, 11.8f, 8.8f, 2.8f, 10), (9.9f, 11.6f, 8.6f, 2.8f, 38), (9.9f, 8.4f, 9.0f, 2.2f, 66), (7.8f, 15.2f, 8.1f, 2.0f, 5));
                break;
            case TreeKind.CrimsonKing:
                Stem(9.0f);
                Twig(6.6f, 3.0f, 45, 100);
                Crown((8.0f, 11.6f, 8.0f, 5.4f, 14), (5.5f, 10.4f, 7.2f, 3.2f, 48), (10.5f, 10.6f, 8.8f, 3.2f, 30), (7.6f, 10.0f, 10.4f, 3.0f, 61), (8.3f, 14.4f, 8.2f, 2.8f, 40));
                break;
            case TreeKind.Acacia:
                PfLean(l, [PB(7.4f, 4.6f, 7.4f, 8.6f, 9.0f, 8.6f, bark, end)], 12, 90, 8, 4.6f, 8);
                PfLean(l, [PB(8.5f, 8.2f, 7.6f, 9.3f, 13.0f, 8.4f, bark, end)], 34, 95, 8.9f, 8.2f, 8);
                PfLean(l, [PB(8.4f, 8.0f, 7.6f, 9.2f, 12.6f, 8.4f, bark, end)], 40, 275, 8.8f, 8.0f, 8);
                Tier(11.4f, 12.8f, 7.8f, 6.4f, 1.6f, 14);
                Tier(11.2f, 14.0f, 8.1f, 4.0f, 1.2f, 47);
                Tier(5.6f, 11.8f, 8.3f, 5.8f, 1.6f, 33);
                Tier(5.8f, 12.9f, 8.0f, 3.6f, 1.1f, 2);
                break;
            case TreeKind.MedCypress:
                Stem(6.6f, 0.5f);
                Tier(8, 7.4f, 8, 3.2f, 3.0f, 12);
                Tier(8, 10.0f, 8, 3.6f, 3.4f, 40);
                Tier(8, 12.7f, 8, 2.9f, 3.2f, 18);
                Tier(8, 14.8f, 8, 1.9f, 2.4f, 52);
                Tier(8, 16.0f, 8, 0.9f, 1.1f, 30);
                break;
            case TreeKind.Ebony:
                Stem(7.0f);
                Tier(8, 8.0f, 8, 5.0f, 2.8f, 10);
                Tier(8.2f, 10.6f, 7.9f, 6.0f, 3.4f, 42);
                Tier(7.8f, 13.2f, 8.1f, 4.8f, 2.8f, 21);
                Tier(8, 15.0f, 8, 2.8f, 1.6f, 55);
                break;
            case TreeKind.GreenBamboo or TreeKind.BrownBamboo:
                foreach (var (x, z, high, tilt, yaw) in ((float, float, float, float, float)[])[(7.0f, 7.4f, 11.2f, 4, 235), (9.3f, 7.9f, 8.4f, 9, 80), (7.9f, 9.3f, 6.2f, 13, 10)])
                {
                    var cane = new List<ModelBox>();
                    for (float y = 0; y < high - 0.5f; y += 2.8f)
                    {
                        float to = MathF.Min(y + 2.4f, high);
                        cane.Add(PB(x - 0.5f, 4.6f + y, z - 0.5f, x + 0.5f, 4.6f + to, z + 0.5f, bark, end));
                        if (to < high) cane.Add(PB(x - 0.65f, 4.6f + to, z - 0.65f, x + 0.65f, 5.0f + to, z + 0.65f, end)); // Knoten
                    }
                    PfLean(l, cane, tilt, yaw, x, 4.6f, z);
                    for (int i = 0; i < 6; i++)
                    {
                        var at = PfTip(x, 4.6f, z, high * (1 - i * 0.12f), tilt, yaw);
                        l.Add(PR(at.X - 0.75f, at.Y, at.Z, at.X + 0.75f, at.Y + 0.68f, at.Z + 4.0f - i * 0.2f, leaf, 16 + i % 3 * 8, yaw + 40 + i * 97, 0, at.X, at.Y, at.Z));
                    }
                }
                break;
            case TreeKind.Larch:
                Stem(15.2f, 0.45f);
                foreach (var (y, wide, turn) in ((float, float, float)[])[(6.6f, 7.0f, 8), (8.6f, 6.0f, 50), (10.5f, 4.9f, 24), (12.3f, 3.7f, 61), (14.0f, 2.4f, 15)]) Tier(8, y, 8, wide, 0.8f, turn);
                Tier(8, 15.6f, 8, 1.2f, 1.2f, 40);
                break;
            case TreeKind.BaldCypress:
                Stem(12.8f, 0.7f);
                foreach (var (x, y, z, wide, turn) in ((float, float, float, float, float)[])[(7.6f, 7.4f, 8.2f, 8.0f, 14), (8.5f, 9.6f, 7.7f, 7.0f, 57), (7.7f, 11.6f, 8.1f, 5.4f, 31), (8.2f, 13.4f, 8.0f, 3.6f, 72)]) Tier(x, y, z, wide, 1.1f, turn);
                break;
            case TreeKind.Redwood:
                Stem(14.0f, 0.75f);
                foreach (var (y, wide, turn) in ((float, float, float)[])[(6.8f, 6.6f, 20), (8.5f, 6.0f, 62), (10.2f, 5.2f, 35), (11.9f, 4.2f, 78), (13.5f, 3.1f, 12), (15.0f, 1.9f, 50)]) Tier(8, y, 8, wide, 1.3f, turn);
                break;
            case TreeKind.Pine:
                Stem(13.6f, 0.6f);
                foreach (var (y, wide, turn) in ((float, float, float)[])[(7.2f, 8.4f, 16), (9.6f, 6.8f, 58), (12.0f, 5.0f, 30), (14.2f, 3.0f, 70)]) Tier(8, y, 8, wide, 1.5f, turn);
                Tier(8, 15.7f, 8, 1.4f, 1.5f, 12);
                break;
            default: // Ahorn
                Stem(9.4f);
                Twig(6.8f, 3.2f, 42, 85);
                Twig(7.4f, 3.0f, 44, 240);
                Crown((8.0f, 11.8f, 8.0f, 5.0f, 28), (5.6f, 10.6f, 8.9f, 3.4f, 12), (10.4f, 10.8f, 7.3f, 3.4f, 57), (8.7f, 10.4f, 10.5f, 2.8f, 40), (7.5f, 13.9f, 7.9f, 3.0f, 9), (10.0f, 8.2f, 8.3f, 2.0f, 33));
                break;
        }
        return l;
    }

    /// <summary>Gesteckter Samen: Rasen, die Schale halb im Boden, ein Trieb mit den ersten Blättern oder einem Kranz aus Nadeln.</summary>
    private static List<ModelBox> TsSeedling(TreeKind kind)
    {
        int shell = TreeSeeds.SeedTile(kind), leaf = BlockRegistry.Get(Trees.Def(kind).Leaves).TileSide;
        var l = new List<ModelBox> { PfSod() };
        l.Add(PC(7.0f, 5.0f, 8.4f, 1.3f, 0.9f, 1.0f, shell, 0, 24, 14, top: shell));
        l.Add(PB(7.7f, 4.6f, 7.7f, 8.3f, 10.2f, 8.3f, PfStem));
        if (kind is TreeKind.Pine or TreeKind.Larch or TreeKind.Redwood or TreeKind.BaldCypress or TreeKind.MedCypress)
            for (int i = 0; i < 7; i++) PfLean(l, [PB(7.7f, 9.8f, 7.7f, 8.3f, 13.4f - i % 2 * 0.5f, 8.3f, leaf)], 52 + i % 2 * 14, i * 51.4f, 8, 9.8f, 8);
        else
        {
            l.Add(PR(8.1f, 9.9f, 7.1f, 11.6f, 10.4f, 8.9f, leaf, 0, 0, 20, 8.1f, 9.9f, 8));
            l.Add(PR(4.4f, 9.9f, 7.1f, 7.9f, 10.4f, 8.9f, leaf, 0, 0, -20, 7.9f, 9.9f, 8));
            l.Add(PR(7.3f, 10.2f, 8.1f, 8.7f, 10.7f, 10.7f, leaf, -34, 0, 0, 8, 10.2f, 8.1f));
            l.Add(PR(7.3f, 10.2f, 5.3f, 8.7f, 10.7f, 7.9f, leaf, 34, 0, 0, 8, 10.2f, 7.9f));
        }
        return l;
    }

    // ---------------- Samen ----------------

    private static List<ModelBox> TsSeed(TreeKind kind)
    {
        int skin = TreeSeeds.SeedTile(kind), bark = BlockRegistry.Get(Trees.Def(kind).Log).TileSide, cap = Pp(PlantParts.AcornCap);
        var l = new List<ModelBox>();
        switch (kind)
        {
            case TreeKind.Birch: // zwei Kätzchen an einem Zweig
                l.Add(PR(3.2f, 10.6f, 7.5f, 12.4f, 11.4f, 8.3f, bark, 0, 0, 8, 8, 11, 8));
                TsCone(l, 5.8f, 6.8f, 8.0f, 7.0f, 2.8f, 8, 90, skin);
                TsCone(l, 10.2f, 7.4f, 8.4f, 6.4f, 2.6f, 10, 250, skin);
                break;
            case TreeKind.Pine: // ein großer Zapfen, ein kleiner daneben
                TsCone(l, 7.0f, 7.0f, 7.4f, 9.8f, 6.8f, 14, 40, skin);
                TsCone(l, 11.4f, 4.4f, 10.8f, 6.2f, 4.4f, 82, 120, skin);
                break;
            case TreeKind.Larch:
                TsCone(l, 6.0f, 5.4f, 7.4f, 5.8f, 4.0f, 12, 20, skin);
                TsCone(l, 10.6f, 4.4f, 6.4f, 5.2f, 3.7f, 78, 60, skin);
                TsCone(l, 9.4f, 4.4f, 11.0f, 5.0f, 3.6f, 74, 205, skin);
                break;
            case TreeKind.Redwood:
                TsCone(l, 6.2f, 4.4f, 6.8f, 4.8f, 4.2f, 76, 110, skin);
                TsCone(l, 10.8f, 4.4f, 7.6f, 4.6f, 4.0f, 82, 15, skin);
                TsCone(l, 8.0f, 7.4f, 9.2f, 4.6f, 4.0f, 30, 250, skin);
                break;
            case TreeKind.BaldCypress:
                TsBall(l, 6.0f, 4.6f, 7.0f, 2.5f, 12, skin);
                TsBall(l, 10.6f, 4.4f, 8.0f, 2.3f, 40, skin);
                TsBall(l, 7.8f, 4.3f, 11.2f, 2.2f, 65, skin);
                l.Add(PR(5.7f, 6.6f, 6.7f, 6.3f, 8.8f, 7.3f, bark, 18, 60, 0, 6, 6.6f, 7));
                break;
            case TreeKind.MedCypress:
                TsBall(l, 6.6f, 5.0f, 7.4f, 3.0f, 25, skin);
                TsBall(l, 11.2f, 4.6f, 9.8f, 2.6f, 58, skin);
                l.Add(PR(6.3f, 7.4f, 7.1f, 6.9f, 9.8f, 7.7f, bark, 22, 200, 0, 6.6f, 7.4f, 7.4f));
                break;
            case TreeKind.Walnut:
                TsNut(l, 6.0f, 4.8f, 7.0f, 20, skin);
                TsNut(l, 10.8f, 4.8f, 7.8f, 75, skin);
                TsNut(l, 8.0f, 4.8f, 11.6f, 130, skin);
                break;
            case TreeKind.Ebony: // zwei Früchte mit Kelch
                TsFruit(l, 6.2f, 5.2f, 7.4f, 2.9f, 10, skin, cap);
                TsFruit(l, 11.0f, 4.8f, 9.2f, 2.5f, 40, skin, cap);
                break;
            case TreeKind.Acacia: // zwei krumme Schoten nebeneinander
                TsPod(l, 8, 3.7f, 5.6f, 13.5f, 2.4f, 2.0f, 100, 12, skin);
                TsPod(l, 8.2f, 4.8f, 11.0f, 12.5f, 2.3f, 2.0f, -85, -14, skin);
                break;
            case TreeKind.Purpleheart: // zwei breite, flache Schoten
                TsPod(l, 7.6f, 3.6f, 5.2f, 12.0f, 4.4f, 1.9f, 24, 8, skin);
                TsPod(l, 8.6f, 4.8f, 10.8f, 11.0f, 4.0f, 1.8f, -20, -22, skin);
                break;
            case TreeKind.Kapok: // eine aufgesprungene Schote, aus der die Wolle quillt
            {
                int wool = Pp(PlantParts.PetalWhite);
                TsCone(l, 8, 5.8f, 8, 10.6f, 5.4f, 84, 25, skin);
                foreach (var (x, y, z, size, turn) in ((float, float, float, float, float)[])[(7.0f, 8.2f, 6.0f, 2.8f, 20), (8.4f, 8.8f, 8.8f, 3.2f, 48), (9.6f, 8.0f, 10.8f, 2.4f, 10), (6.2f, 7.4f, 8.6f, 2.2f, 66)]) l.Add(PfCube(x, y, z, size, turn, wool, 12, 8));
                break;
            }
            default: // Ahorn: drei Paare Flügelfrüchte
                TsWings(l, 6.8f, 3.2f, 7.4f, 15, 24, skin);
                TsWings(l, 9.6f, 4.6f, 8.6f, 78, 30, skin);
                TsWings(l, 7.6f, 6.0f, 9.6f, 142, 26, skin);
                break;
        }
        return l;
    }

    private static readonly float[] TsConeRings = [0.5f, 0.88f, 0.72f, 1, 0.8f, 0.92f, 0.62f, 0.66f, 0.34f], TsSmallRings = [0.56f, 1, 0.76f, 0.96f, 0.6f, 0.42f],
        TsBallRings = [0.52f, 0.86f, 1, 1, 0.86f, 0.52f], TsNutRings = [0.56f, 1, 0.98f, 0.6f];

    /// <summary>
    /// Runder Körper aus gestapelten Ringen, um die eigene Mitte geneigt und gedreht. Jeder Ring besteht aus zwei gekreuzten Quadern, dadurch fehlen ihm die Ecken;
    /// der zweite ist etwas niedriger, damit ihre Deckflächen nicht in einer Ebene liegen.
    /// </summary>
    private static void TsRound(List<ModelBox> into, float cx, float cy, float cz, float length, float wide, float tilt, float yaw, int skin, float[] rings)
    {
        float step = length / rings.Length;
        for (int i = 0; i < rings.Length; i++)
        {
            float half = wide / 2 * rings[i], slim = half * 0.58f, y = cy - length / 2 + i * step;
            into.Add(PR(cx - half, y, cz - slim, cx + half, y + step, cz + slim, skin, tilt, yaw, 0, cx, cy, cz, top: skin));
            into.Add(PR(cx - slim, y + 0.12f, cz - half, cx + slim, y + step - 0.12f, cz + half, skin, tilt, yaw, 0, cx, cy, cz, top: skin));
        }
    }

    /// <summary>Zapfen oder Kätzchen: die Schuppen stehen abwechselnd weiter und weniger weit ab.</summary>
    private static void TsCone(List<ModelBox> into, float cx, float cy, float cz, float length, float wide, float tilt, float yaw, int skin) =>
        TsRound(into, cx, cy, cz, length, wide, tilt, yaw, skin, length > 8 ? TsConeRings : TsSmallRings);

    private static void TsBall(List<ModelBox> into, float cx, float cy, float cz, float r, float yaw, int skin, float tilt = 0) =>
        TsRound(into, cx, cy, cz, 2 * r, 2 * r, tilt, yaw, skin, TsBallRings);

    /// <summary>Walnuss: rund, mit umlaufender Naht und kleiner Spitze.</summary>
    private static void TsNut(List<ModelBox> into, float cx, float cy, float cz, float yaw, int skin)
    {
        TsRound(into, cx, cy, cz, 5.2f, 5.2f, 14, yaw, skin, TsNutRings);
        into.Add(PC(cx, cy, cz, 2.8f, 1.6f, 0.48f, skin, 14, yaw, 0, top: skin));
        into.Add(PC(cx, cy, cz, 1.6f, 2.85f, 0.56f, skin, 14, yaw, 0, top: skin));
        into.Add(PR(cx - 0.45f, cy + 2.4f, cz - 0.45f, cx + 0.45f, cy + 3.3f, cz + 0.45f, skin, 14, yaw, 0, cx, cy, cz, top: skin));
    }

    /// <summary>Frucht des Ebenholzbaums: eine kleine Kaki mit vier Kelchblättern.</summary>
    private static void TsFruit(List<ModelBox> into, float cx, float cy, float cz, float r, float yaw, int skin, int cap)
    {
        TsBall(into, cx, cy, cz, r, yaw, skin);
        into.Add(PC(cx, cy + r + 0.1f, cz, r * 0.8f, 0.42f, r * 0.34f, cap, 0, yaw, 0, top: cap));
        into.Add(PC(cx, cy + r + 0.3f, cz, r * 0.34f, 0.42f, r * 0.8f, cap, 0, yaw, 0, top: cap));
        into.Add(PC(cx, cy + r + 0.8f, cz, 0.35f, 0.7f, 0.35f, cap, 0, yaw, 0, top: cap));
    }

    /// <summary>
    /// Flache Schote, im Ganzen um <paramref name="bend"/> Grad gebogen, mit Wülsten über den Kernen und schmalen Enden. Sie liegt mit der Mitte bei (cx, cy, cz).
    /// </summary>
    private static void TsPod(List<ModelBox> into, float cx, float cy, float cz, float length, float wide, float thick, float bend, float yaw, int skin)
    {
        const int parts = 9;
        float step = length / parts;
        var at = new (float X, float Z, float Turn)[parts];
        float x = 0, z = 0, mx = 0, mz = 0;
        for (int i = 0; i < parts; i++)
        {
            float turn = yaw + bend * (i / (parts - 1f) - 0.5f);
            var (sin, cos) = MathF.SinCos(turn * MathF.PI / 180);
            at[i] = (x + cos * step / 2, z - sin * step / 2, turn);
            (x, z) = (x + cos * step, z - sin * step);
            (mx, mz) = (mx + at[i].X / parts, mz + at[i].Z / parts);
        }
        for (int i = 0; i < parts; i++)
        {
            bool tip = i is 0 or parts - 1, seed = i % 2 == 1;
            into.Add(PC(cx + at[i].X - mx, cy, cz + at[i].Z - mz, step / 2 + (tip ? 0 : 0.12f), thick / 2 * (seed ? 1 : 0.7f), wide / 2 * (tip ? 0.5f : seed ? 1 : 0.86f), skin, 0, at[i].Turn, 0, top: skin));
        }
    }

    /// <summary>Flügelfrucht des Ahorns: zwei Nüsschen, von denen zwei schmale Flügel schräg abstehen.</summary>
    private static void TsWings(List<ModelBox> into, float cx, float cy, float cz, float yaw, float up, int skin)
    {
        foreach (int side in (int[])[-1, 1])
        {
            var wing = new List<ModelBox>();
            void Part(float from, float to, float half, float high)
            {
                float a = cx + side * from, b = cx + side * to;
                wing.Add(PR(MathF.Min(a, b), cy - high, cz - half, MathF.Max(a, b), cy + high, cz + half, skin, 0, yaw, side * up, cx, cy, cz, top: skin));
            }
            Part(0.2f, 1.9f, 0.95f, 0.85f);
            Part(1.9f, 3.9f, 0.9f, 0.3f);
            Part(3.9f, 6.0f, 1.3f, 0.3f);
            into.AddRange(wing);
        }
    }
}
