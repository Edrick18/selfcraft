using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Samen und Saat als Säckchen mit Körnerhaufen (Farbe je Sorte), Eicheln, Maniokstecklinge, gemeißelte Steine und Hölzer als kleine Würfel mit
/// herausgeschlagenen Ecken, lose Steine, Erz- und Feuersteinbrocken und Stöcke (Gruppe „Pflanzen, Samen und lose Dinge“, siehe <c>Models.FormsPlant.cs</c>).
/// </summary>
public static partial class Models
{
    /// <summary>Stelle der Sorte in <see cref="PfSeedIds"/> und damit in den Kacheln der Körner, oder −1.</summary>
    private static int PfSeedKind(ushort id) => System.Array.IndexOf(PfSeedIds, id);

    // ---------------- Samen ----------------

    /// <summary>
    /// Bauchiger Beutel aus Sackleinen, oben mit einem Lederband zugebunden, davor ein paar Körner: Nur an ihnen erkennt man die Sorte, darum liegen sie groß und vorn.
    /// </summary>
    private static List<ModelBox> PfSeedSack(int kind)
    {
        int sack = Pp(PlantParts.Sack), seeds = Pp(PlantParts.Seed0 + kind);
        int tie = BlockRegistry.TileToolLeather;
        var list = new List<ModelBox>();
        // ein hoher runder Bauch, die Schulter, der enge Hals: achteckig aus drei Quadern je Lage
        void Layer(float y0, float y1, float r, int tile)
        {
            list.Add(PB(8 - r, y0, 7.6f - r * 0.5f, 8 + r, y1, 7.6f + r * 0.5f, tile));
            list.Add(PB(8 - r * 0.5f, y0 + 0.06f, 7.6f - r, 8 + r * 0.5f, y1 - 0.06f, 7.6f + r, tile));
            list.Add(PR(8 - r * 0.76f, y0 + 0.12f, 7.6f - r * 0.76f, 8 + r * 0.76f, y1 - 0.12f, 7.6f + r * 0.76f, tile, 0, 45, 0, 8, y0, 7.6f));
        }
        Layer(2.0f, 3.3f, 3.0f, sack);
        Layer(3.3f, 6.6f, 4.0f, sack);
        Layer(6.6f, 7.8f, 2.8f, sack);
        Layer(7.8f, 10.4f, 1.1f, sack);
        // das dunkle Band um den Hals, darüber der kleine aufspringende Kragen
        Layer(8.5f, 9.8f, 1.85f, tie);
        list.Add(PR(5.9f, 10.4f, 6.9f, 7.7f, 12.2f, 8.3f, sack, 0, 0, 36, 7.7f, 10.4f, 7.6f));
        list.Add(PR(8.3f, 10.4f, 6.9f, 10.1f, 12.2f, 8.3f, sack, 0, 0, -36, 8.3f, 10.4f, 7.6f));
        list.Add(PB(7.4f, 10.4f, 7.0f, 8.6f, 11.4f, 8.2f, sack));
        (float X, float Y, float Z)[] loose =
        [
            (4.2f, 2.0f, 10.9f), (5.8f, 2.0f, 11.4f), (7.5f, 2.0f, 11.0f), (9.2f, 2.0f, 11.6f), (10.9f, 2.0f, 10.9f), (6.6f, 2.0f, 12.9f), (8.5f, 2.0f, 13.1f),
            (3.0f, 2.0f, 12.0f), (10.6f, 2.0f, 12.8f), (12.4f, 2.0f, 9.6f), (6.2f, 2.9f, 11.6f), (8.6f, 2.9f, 11.7f),
        ];
        foreach (var (x, y, z) in loose) list.Add(PB(x, y, z, x + 1.3f, y + 0.9f, z + 1.3f, seeds));
        return list;
    }

    // ---------------- Eicheln und Stecklinge ----------------

    /// <summary>
    /// Eine Eichel um ihre Mitte (<paramref name="cx"/>, <paramref name="cy"/>, <paramref name="cz"/>): unten die Spitze, die dicke braune Nuss, oben das Hütchen mit Stiel
    /// (aufgeplatzt: ohne Hütchen, mit einem dunklen Riss). Zusammen um <paramref name="tilt"/> geneigt und um <paramref name="yaw"/> gedreht.
    /// </summary>
    private static void PfAcorn(List<ModelBox> list, float cx, float cy, float cz, float s, float tilt, float yaw, bool cracked = false)
    {
        int nut = Pp(PlantParts.Acorn), cap = Pp(PlantParts.AcornCap);
        ModelBox Part(float hx, float y0, float y1, float hz, int tile, int top = -1) =>
            PR(cx - hx * s, cy + y0 * s, cz - hz * s, cx + hx * s, cy + y1 * s, cz + hz * s, tile, tilt, yaw, 0, cx, cy, cz, top: top);
        list.Add(Part(0.45f, -2.7f, -1.9f, 0.45f, nut));
        list.Add(Part(1.1f, -1.9f, -0.6f, 1.1f, nut));
        list.Add(Part(1.45f, -0.6f, 0.9f, 1.45f, nut));
        if (cracked)
        {
            list.Add(Part(0.35f, 0.9f, 1.3f, 0.9f, cap));
        }
        else
        {
            list.Add(Part(1.65f, 0.9f, 1.9f, 1.65f, cap, cap));
            list.Add(Part(0.45f, 1.9f, 2.6f, 0.45f, cap));
        }
    }

    /// <summary>Eichensamen: eine Eichel, halb auf der Seite liegend: ein länglicher, runder Kern mit Spitze, darauf das gewölbte Hütchen mit Stiel.</summary>
    private static List<ModelBox> PfAcornSeed()
    {
        int nut = Pp(PlantParts.Acorn), cap = Pp(PlantParts.AcornCap);
        var list = new List<ModelBox>();
        const float lean = -55; // alles um dieselbe Mitte zur Seite gelegt
        // ein Ring aus zwei gekreuzten Quadern und, wo er dick genug ist, einem dritten über Eck, so ist er rund
        void Ring(float y0, float y1, float half, int tile)
        {
            float slim = half * 0.6f, corner = half * 0.78f;
            list.Add(PR(8 - half, y0, 8 - slim, 8 + half, y1, 8 + slim, tile, 0, 0, lean, 8, 8, 8, top: tile));
            list.Add(PR(8 - slim, y0 + 0.12f, 8 - half, 8 + slim, y1 - 0.12f, 8 + half, tile, 0, 0, lean, 8, 8, 8, top: tile));
            if (y1 - y0 > 0.95f) list.Add(PR(8 - corner, y0 + 0.06f, 8 - corner, 8 + corner, y1 - 0.06f, 8 + corner, tile, 0, 45, lean, 8, 8, 8, top: tile));
        }
        Ring(2.4f, 3.3f, 0.5f, nut); // Spitze
        Ring(3.3f, 4.3f, 1.5f, nut);
        Ring(4.3f, 5.8f, 2.2f, nut);
        Ring(5.8f, 8.4f, 2.5f, nut);
        Ring(8.4f, 9.4f, 2.3f, nut);
        Ring(9.4f, 11.0f, 2.9f, cap); // das Hütchen ist etwas weiter als der Kern
        Ring(11.0f, 12.1f, 2.3f, cap);
        Ring(12.1f, 12.9f, 1.3f, cap);
        list.Add(PR(7.6f, 12.9f, 7.6f, 8.4f, 14.5f, 8.4f, cap, 0, 0, lean, 8, 8, 8, top: cap));
        return list;
    }

    /// <summary>Maniokstecklinge: vier holzige Stängelstücke mit Knoten, unten mit Zwirn zusammengebunden und nach oben gefächert.</summary>
    private static List<ModelBox> PfCuttings()
    {
        var list = new List<ModelBox>();
        int wood = Pp(PlantParts.Cassava), pith = Pp(PlantParts.Stalk);
        (float X, float Z, float Len, float Tilt, float Yaw)[] sticks = [(7.1f, 7.6f, 10.5f, 9, 250), (8.9f, 7.5f, 9.5f, 12, 70), (7.7f, 8.9f, 11.0f, 7, 160), (8.4f, 8.8f, 8.5f, 15, 340)];
        foreach (var (x, z, len, tilt, yaw) in sticks)
            PfLean(list, [PB(x - 0.7f, 2, z - 0.7f, x + 0.7f, 2 + len, z + 0.7f, wood, pith, pith)], tilt, yaw, x, 2, z);
        list.Add(PB(6.2f, 4.6f, 6.6f, 9.8f, 5.6f, 9.9f, HealingParts.Tile(HealingParts.Twine)));
        return list;
    }

    // ---------------- gemeißelte Stücke ----------------

    /// <summary>
    /// Gemeißelter Stein, gemeißeltes Holz oder gemeißelte Ziegel: ein kleiner Würfel aus dem Stoff des Blocks (Kacheln des Materials), dem Ecken, ein Streifen unten an der
    /// Seite und die Vorderkante oben rechts herausgeschlagen sind; daneben zwei abgesprungene Splitter.
    /// </summary>
    private static List<ModelBox> PfChiseled(ushort id)
    {
        var def = BlockRegistry.Get(Chiseled.MaterialOf(id));
        int side = def.TileSide, top = def.TileTop;
        const float a = 3.5f, b = 12.5f, mid = 8.0f;
        var list = new List<ModelBox>
        {
            // unten: vorn und hinten ganz, in der Mitte links eine Rinne herausgeschlagen
            PB(a, a, a, b, mid, 6.5f, side, top: top),
            PB(a, a, 9.5f, b, mid, b, side, top: top),
            PB(6.0f, a, 6.5f, b, mid, 9.5f, side, top: top),
            // oben: hinten voll, vorn links voll, vorn rechts eine Stufe tiefer und die Ecke weg
            PB(a, mid, a, b, b, 8.0f, side, top: top),
            PB(a, mid, 8.0f, 8.0f, b, b, side, top: top),
            PB(8.0f, mid, 8.0f, b, 10.0f, b, side, top: top),
        };
        // abgeschlagene Splitter
        list.Add(PC(13.6f, 3.9f, 5.2f, 0.8f, 0.7f, 0.75f, side, 0, 30, 0, top: top));
        list.Add(PC(2.7f, 3.7f, 11.2f, 0.7f, 0.55f, 0.65f, side, 0, -20, 0, top: top));
        return list;
    }

    // ---------------- lose Dinge ----------------

    /// <summary>Lose Steine: ein Haufen aus fünf Brocken, die großen unten, einer obenauf.</summary>
    private static List<ModelBox> PfLooseStones(int stone = BlockRegistry.TileStone)
    {
        return
        [
            PC(6.6f, 4.1f, 8.6f, 2.3f, 1.6f, 1.9f, stone, 0, 25, 8),
            PC(10.2f, 3.7f, 7.4f, 1.8f, 1.2f, 1.6f, stone, 0, 60, -6),
            PC(8.6f, 6.0f, 8.0f, 1.6f, 1.3f, 1.5f, stone, 12, 10, 0),
            PC(7.4f, 3.4f, 11.2f, 1.3f, 0.9f, 1.1f, stone, 0, 45, 0),
            PC(11.8f, 3.1f, 10.8f, 0.95f, 0.75f, 0.9f, stone, 0, 20, 0),
        ];
    }

    /// <summary>Erzbrocken (Kupfer, Zinnstein, Eisenerz): ein grober Brocken aus drei verdrehten Stücken mit ein paar Splittern; jedes Erz hat seine Kachel.</summary>
    private static List<ModelBox> PfLump(int part) => LumpOf(Pp(part));

    /// <summary>Derselbe Brocken aus einer beliebigen Kachel.</summary>
    private static List<ModelBox> LumpOf(int t) =>
    [
        PC(7.4f, 4.2f, 8.2f, 2.7f, 2.1f, 2.3f, t, 4, 22, 6),
        PC(9.8f, 5.6f, 7.2f, 1.9f, 1.8f, 1.7f, t, -8, 61, 12),
        PC(6.6f, 6.2f, 9.4f, 1.7f, 1.4f, 1.6f, t, 10, 38, -10),
        PC(11.0f, 3.4f, 10.4f, 1.2f, 0.9f, 1.0f, t, 0, 15, 0),
        PC(4.0f, 3.0f, 10.4f, 0.8f, 0.6f, 0.7f, t, 0, 50, 0),
    ];

    /// <summary>Loser Feuerstein: zwei flache Knollen und ein paar dünne Abschläge, glasig dunkel mit kreidiger Rinde.</summary>
    private static List<ModelBox> PfLooseFlint()
    {
        int t = Pp(PlantParts.Flint);
        return
        [
            PC(7.0f, 3.4f, 8.0f, 3.0f, 1.4f, 2.0f, t, 0, 30, 6),
            PC(10.2f, 3.2f, 6.6f, 2.0f, 1.2f, 1.5f, t, 0, -35, -8),
            PC(8.4f, 4.9f, 8.4f, 1.6f, 0.8f, 1.0f, t, 6, 15, 12),
            PC(5.2f, 2.9f, 11.2f, 1.3f, 0.5f, 0.7f, t, 0, 60, 0),
            PC(11.4f, 2.8f, 10.4f, 1.0f, 0.45f, 0.6f, t, 0, 20, 0),
            PC(7.8f, 2.8f, 12.0f, 0.9f, 0.45f, 0.5f, t, 0, -40, 0),
        ];
    }

    /// <summary>Lose Stöcke: sechs Äste in drei Lagen kreuz und quer, die Enden hell geschnitten.</summary>
    private static List<ModelBox> PfLooseSticks()
    {
        int bark = BlockRegistry.TileLogSide, end = BlockRegistry.TileLogTop;
        (float X, float Y, float Z, float Len, float Yaw, float Tilt)[] sticks =
        [
            (7.0f, 2.5f, 6.2f, 5.0f, 8, 0), (8.2f, 2.5f, 8.4f, 4.6f, -12, 0), (6.4f, 2.5f, 10.4f, 4.2f, 14, 0),
            (7.8f, 3.6f, 7.2f, 4.6f, 84, 4), (6.6f, 3.6f, 9.8f, 4.2f, 98, -5),
            (7.6f, 4.7f, 8.4f, 4.4f, 40, 6),
        ];
        var list = new List<ModelBox>();
        foreach (var (x, y, z, len, yaw, tilt) in sticks)
            list.Add(PC(x + 1.0f, y, z, len / 2, 0.5f, 0.5f, bark, 0, yaw, tilt, end));
        return list;
    }
}
