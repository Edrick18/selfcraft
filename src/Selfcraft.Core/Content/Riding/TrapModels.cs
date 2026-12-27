using Selfcraft.Core.Meshing;

namespace Selfcraft.Core.Content.Riding;

/// <summary>
/// Die Formen der Fallen aus Quadern (Pixel, 16 je Block, vorne ist −Z). Die Korbfalle ist ein umgestülpter Weidenkorb, der schräg auf einem Stock steht und beim
/// Zufallen flach liegt; die Kastenfalle eine Lattenkiste, deren Schieber oben wartet oder unten ist. Durch die Lücken sieht man das gefangene Tier.
/// </summary>
public static class TrapModels
{
    public static IReadOnlyList<ModelBox> Build(TrapKind trap, int state, int firstTile) =>
        Models.Separate(trap == TrapKind.Basket ? Basket(state, firstTile) : Crate(state, firstTile));

    private static ModelBox B(float x0, float y0, float z0, float x1, float y1, float z1, int tile) => new(x0, y0, z0, x1, y1, z1, tile);

    // ---------------- Korbfalle ----------------

    private const float Tip = 33, Back = 8 + 6.2f; // so weit kippt der Korb (Grad), um die hintere Kante am Boden

    private static List<ModelBox> Basket(int state, int tiles)
    {
        int weave = tiles + TrapTextures.Weave, rim = tiles + TrapTextures.Rim, reed = tiles + TrapTextures.Reed;
        var l = new List<ModelBox>();
        if (state == Traps.Broken) return Wreckage(tiles);
        bool shut = state >= Traps.FullFrom;
        var body = new List<ModelBox>();
        Ring(body, 6.2f, 0, 1.2f, 1.1f, rim);
        Ring(body, 5.8f, 1.2f, 4, 0.9f, weave, window: shut);
        Ring(body, 6, 2.4f, 3.2f, 0.5f, reed, window: shut);
        Ring(body, 5, 4, 6, 1, weave);
        Drum(body, 4.2f, 6, 7.2f, weave);
        Drum(body, 2, 7.2f, 8.1f, rim);
        if (shut)
        {
            l.AddRange(body);
            int hide = tiles + TrapTextures.Hide + state - Traps.FullFrom, eye = tiles + TrapTextures.Eye;
            l.Add(B(4, 0, 4.4f, 12, 4.2f, 11.6f, hide));       // Rumpf
            l.Add(B(6, 0.6f, 2.9f, 10, 3.8f, 4.6f, hide));     // Kopf an der Lücke
            l.Add(B(6.5f, 2.4f, 2.75f, 7.3f, 3.1f, 3, eye));
            l.Add(B(8.7f, 2.4f, 2.75f, 9.5f, 3.1f, 3, eye));
            return l;
        }
        // auf dem Stock: der Korb kippt um seine hintere Kante, vorne ist er offen
        foreach (var b in body) l.Add(b with { RotX = Tip, Ox = 8, Oy = 0, Oz = Back });
        float height = (float)System.Math.Sin(Tip * System.Math.PI / 180) * 11.6f, reach = Back - (float)System.Math.Cos(Tip * System.Math.PI / 180) * 11.6f;
        l.Add(B(7.6f, 0, reach - 0.4f, 8.4f, height + 0.4f, reach + 0.4f, reed)); // der Stock
        l.Add(B(7.4f, 0.2f, reach, 8.6f, 0.7f, 10.5f, rim));                        // die Schnur zum Köder
        if (state == Traps.Baited) Feed(l, tiles, 8, 9.2f);
        return l;
    }

    /// <summary>Ein achteckiger Ring aus vier Wänden und vier Ecken; <paramref name="window"/>: vorne eine Lücke, durch die man hineinsieht.</summary>
    private static void Ring(List<ModelBox> l, float r, float y0, float y1, float wall, int tile, bool window = false)
    {
        float s = r * 0.72f, c = 8;
        if (window)
        {
            l.Add(B(c - s, y0, c - r, c - 2.4f, y1, c - r + wall, tile));
            l.Add(B(c + 2.4f, y0, c - r, c + s, y1, c - r + wall, tile));
            if (y0 < 0.01f || y1 > 3.9f) l.Add(B(c - 2.4f, y0 < 0.01f ? y0 : 3.6f, c - r, c + 2.4f, y0 < 0.01f ? y0 + 0.6f : y1, c - r + wall, tile));
        }
        else l.Add(B(c - s, y0, c - r, c + s, y1, c - r + wall, tile));
        l.Add(B(c - s, y0, c + r - wall, c + s, y1, c + r, tile));
        l.Add(B(c - r, y0, c - s, c - r + wall, y1, c + s, tile));
        l.Add(B(c + r - wall, y0, c - s, c + r, y1, c + s, tile));
        float d = r - wall / 2 - 0.35f, k = (r - s) * 0.9f;
        foreach (int sx in (int[])[-1, 1])
        foreach (int sz in (int[])[-1, 1])
        {
            float x = c + sx * (s + k / 2), z = c + sz * (s + k / 2);
            x = c + sx * System.Math.Min(System.Math.Abs(x - c), d);
            z = c + sz * System.Math.Min(System.Math.Abs(z - c), d);
            l.Add(B(x - wall / 2, y0, z - wall / 2, x + wall / 2, y1, z + wall / 2, tile));
        }
    }

    /// <summary>Volle Scheibe (Boden des Korbs, jetzt oben).</summary>
    private static void Drum(List<ModelBox> l, float r, float y0, float y1, int tile)
    {
        l.Add(B(8 - r, y0, 8 - r * 0.6f, 8 + r, y1, 8 + r * 0.6f, tile));
        l.Add(B(8 - r * 0.6f, y0, 8 - r, 8 + r * 0.6f, y1, 8 + r, tile));
        l.Add(B(8 - r * 0.82f, y0, 8 - r * 0.82f, 8 + r * 0.82f, y1, 8 + r * 0.82f, tile));
    }

    /// <summary>Zerfetzt: ein paar Reste des Rands und lose Halme.</summary>
    private static List<ModelBox> Wreckage(int tiles)
    {
        int weave = tiles + TrapTextures.Weave, rim = tiles + TrapTextures.Rim, reed = tiles + TrapTextures.Reed;
        var l = new List<ModelBox>
        {
            B(2.2f, 0, 3, 7, 1.1f, 4.1f, rim),
            B(2.2f, 0, 4.1f, 3.3f, 2.4f, 9, weave),
            B(9.5f, 0, 11.5f, 13.5f, 1.8f, 12.6f, weave) with { RotY = -18, Ox = 11.5f, Oz = 12 },
            B(12.2f, 0, 5.5f, 13.3f, 3, 9.5f, weave) with { RotZ = -28, Ox = 12.7f, Oy = 0, Oz = 7.5f },
        };
        (float X, float Z, float Turn, float Long)[] stalks = [(5, 9, 25, 7), (9, 6, -50, 6), (7, 12, 80, 5), (11, 9, 15, 7.5f), (4, 6, -15, 4.5f), (8, 10, 120, 5.5f)];
        foreach (var (x, z, turn, len) in stalks)
            l.Add(B(x - len / 2, 0, z - 0.35f, x + len / 2, 0.6f, z + 0.35f, reed) with { RotY = turn, Ox = x, Oz = z });
        return l;
    }

    // ---------------- Kastenfalle ----------------

    private static List<ModelBox> Crate(int state, int tiles)
    {
        int plank = tiles + TrapTextures.Plank, beam = tiles + TrapTextures.Beam, iron = tiles + TrapTextures.Iron;
        var l = new List<ModelBox>();
        if (state == Traps.Broken) return Splinters(tiles);
        bool shut = state >= Traps.FullFrom;
        l.Add(B(1, 0, 1, 15, 1.2f, 15, plank));
        foreach (int x in (int[])[1, 13])
        foreach (int z in (int[])[1, 13])
            l.Add(B(x, 0, z, x + 2, 13, z + 2, beam));
        l.Add(B(1, 13, 1, 15, 14.2f, 15, plank)); // Deckel
        for (int i = 0; i < 3; i++)
        {
            float y = 2.4f + i * 3.6f;
            l.Add(B(1.2f, y, 3, 2.2f, y + 2, 13, plank));    // links
            l.Add(B(13.8f, y, 3, 14.8f, y + 2, 13, plank));  // rechts
            l.Add(B(3, y, 13.8f, 13, y + 2, 14.8f, plank));  // hinten
        }
        // Schieber vorn: oben wartet er, unten schließt er
        float door = shut ? 1.2f : 8.5f; // offen ragt er noch 1,5 Pixel über den Block, weiter passt er als Gegenstand nicht ins Feld
        l.Add(B(3, door + 6.8f, 0.3f, 13, door + 8.4f, 1.2f, beam));
        l.Add(B(3, door, 0.3f, 13, door + 1.4f, 1.2f, beam));
        foreach (float x in (float[])[3, 7.6f, 12.2f]) l.Add(B(x, door + 1.4f, 0.4f, x + 0.8f, door + 6.8f, 1.1f, plank));
        l.Add(B(7, door + 8.4f, 0.4f, 9, door + 9, 1.1f, iron)); // Griff
        foreach (int x in (int[])[3, 12]) l.Add(B(x, 14.2f, 0.2f, x + 1, 14.8f, 2, iron)); // Führung
        if (state == Traps.Baited) Feed(l, tiles, 8, 11);
        if (shut)
        {
            int hide = tiles + TrapTextures.Hide + state - Traps.FullFrom, eye = tiles + TrapTextures.Eye;
            l.Add(B(4, 1.2f, 5.5f, 12, 8.6f, 13, hide));         // Rumpf
            l.Add(B(5.5f, 7, 2.4f, 10.5f, 11.4f, 6, hide));      // Kopf an den Latten
            l.Add(B(5.6f, 11.4f, 4, 6.8f, 13, 5.2f, hide));      // Ohren
            l.Add(B(9.2f, 11.4f, 4, 10.4f, 13, 5.2f, hide));
            l.Add(B(6.2f, 9.2f, 2.2f, 7.2f, 10.1f, 2.5f, eye));
            l.Add(B(8.8f, 9.2f, 2.2f, 9.8f, 10.1f, 2.5f, eye));
        }
        return l;
    }

    private static List<ModelBox> Splinters(int tiles)
    {
        int plank = tiles + TrapTextures.Plank, beam = tiles + TrapTextures.Beam, iron = tiles + TrapTextures.Iron;
        var l = new List<ModelBox>
        {
            B(1, 0, 1, 15, 1.2f, 15, plank),
            B(1, 0, 1, 3, 9, 3, beam),
            B(13, 0, 13, 15, 6, 15, beam),
            B(13, 0, 1, 15, 3, 3, beam),
            B(2, 0, 6, 14, 1.4f, 8.4f, plank) with { RotZ = 22, Ox = 2, Oy = 1.2f, Oz = 7.2f },
            B(4, 1.2f, 3, 12, 2.6f, 5, plank) with { RotY = 30, Ox = 8, Oy = 1.2f, Oz = 4 },
            B(5, 1.2f, 9.5f, 15, 2.4f, 11, plank) with { RotY = -55, Ox = 10, Oy = 1.2f, Oz = 10 },
            B(3, 1.2f, 11, 9, 2.4f, 12.4f, plank) with { RotY = 12, Ox = 6, Oy = 1.2f, Oz = 11.7f },
            B(6, 2.4f, 7, 10, 3, 8, iron),
        };
        return l;
    }

    /// <summary>Der Köder: ein Häufchen Grünzeug.</summary>
    private static void Feed(List<ModelBox> l, int tiles, float x, float z)
    {
        int bait = tiles + TrapTextures.Bait;
        l.Add(B(x - 2.2f, 0.6f, z - 1.6f, x + 2.2f, 1.8f, z + 1.6f, bait));
        l.Add(B(x - 1.2f, 1.8f, z - 1, x + 1.4f, 2.8f, z + 0.8f, bait));
        l.Add(B(x + 1.4f, 0.6f, z - 2.6f, x + 3, 1.4f, z - 1.2f, bait));
        l.Add(B(x - 3, 0.6f, z + 1, x - 1.6f, 1.4f, z + 2.4f, bait));
    }
}
