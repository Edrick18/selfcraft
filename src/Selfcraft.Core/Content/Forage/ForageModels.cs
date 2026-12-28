using Selfcraft.Core.Meshing;

namespace Selfcraft.Core.Content.Forage;

/// <summary>Die Körper des Pakets aus Quadern (Pixel, 16 je Block): Schösslinge, morsche Stämme, Termitenhügel und die neuen Dinge in der Hand.</summary>
public static class ForageModels
{
    private static ModelBox B(float x0, float y0, float z0, float x1, float y1, float z1, int tile, int end = -1, int top = -1, int grain = -1) =>
        new(x0, y0, z0, x1, y1, z1, tile, end, TopTile: top, Grain: grain);

    /// <summary>Flache achteckige Scheibe aus drei Quadern, die sich nicht überlappen.</summary>
    private static void Disc(List<ModelBox> l, float cx, float cz, float r, float y0, float y1, int tile, int top = -1)
    {
        float a = r * 0.55f;
        l.Add(B(cx - a, y0, cz - r, cx + a, y1, cz + r, tile, top: top));
        l.Add(B(cx - r, y0, cz - a, cx - a, y1, cz + a, tile, top: top));
        l.Add(B(cx + a, y0, cz - a, cx + r, y1, cz + a, tile, top: top));
    }

    // ---------------- Blöcke ----------------

    public static IReadOnlyList<ModelBox>? Block(ushort id, int t)
    {
        if (ForageIds.IsShoot(id)) return Shoot(t + (id == ForageIds.ShootGreen ? ForageArt.ShootGreenSkin : ForageArt.ShootBrownSkin), t + ForageArt.ShootCut);
        if (id == ForageIds.RottenLogX) return Log(t, alongX: true);
        if (id == ForageIds.RottenLogZ) return Log(t, alongX: false);
        if (id == ForageIds.RottenStump) return Stump(t);
        if (ForageIds.IsMound(id))
        {
            int earth = t + (ForageIds.IsSandy(id) ? ForageArt.MoundSand : ForageArt.MoundRed), hole = t + ForageArt.MoundHole;
            return ForageIds.IsHarvested(id) ? Broken(ForageIds.IsLarge(id), earth, hole) : Mound(ForageIds.IsLarge(id), earth, hole);
        }
        return null;
    }

    private static List<ModelBox> Shoot(int skin, int cut) =>
    [
        B(5.5f, 0, 5.5f, 10.5f, 3, 10.5f, skin), B(6, 3, 6, 10, 5.5f, 10, skin), B(6.6f, 5.5f, 6.6f, 9.4f, 8, 9.4f, skin),
        B(7.2f, 8, 7.2f, 8.8f, 10, 8.8f, skin), B(7.5f, 10, 7.5f, 8.5f, 11, 8.5f, cut),
        // abstehende Schuppen
        new(5, 1, 7, 5.6f, 5, 9, skin, RotZ: -14, Ox: 5.3f, Oy: 1, Oz: 8), new(10.4f, 2, 7, 11, 6, 9, skin, RotZ: 14, Ox: 10.7f, Oy: 2, Oz: 8),
        // ein kleiner daneben
        B(10.6f, 0, 10, 13.2f, 2.2f, 12.6f, skin), B(11.1f, 2.2f, 10.5f, 12.7f, 4.2f, 12.1f, skin), B(11.5f, 4.2f, 10.9f, 12.3f, 5.6f, 11.7f, cut),
    ];

    /// <summary>Liegender morscher Stamm, halb so hoch wie ein Block, mit Moos und Fraßloch.</summary>
    private static List<ModelBox> Log(int t, bool alongX)
    {
        int bark = t + ForageArt.RottenBark, end = t + ForageArt.RottenEnd, moss = t + ForageArt.Moss, hole = t + ForageArt.MoundHole;
        List<ModelBox> l =
        [
            B(0, 0, 3, 16, 7, 13, bark, end, grain: ModelBox.TurnedX),
            B(0, 7, 4.5f, 16, 8, 11.5f, bark, end, grain: ModelBox.TurnedX),
            B(2, 8, 5.5f, 6, 8.3f, 9, moss), B(9.5f, 8, 7, 14, 8.3f, 10.5f, moss),
            B(6, 2, 2.8f, 9, 4.5f, 3, hole), B(10.5f, 3, 13, 12.5f, 5.5f, 13.2f, hole),
        ];
        if (alongX) return l;
        // längs Z: um die Blockmitte gespiegelt (x ↔ z)
        return [.. l.Select(b => new ModelBox(b.Z0, b.Y0, b.X0, b.Z1, b.Y1, b.X1, b.Tile, b.EndTile, Grain: b.Grain == ModelBox.TurnedX ? 1 : b.Grain))];
    }

    private static List<ModelBox> Stump(int t)
    {
        int bark = t + ForageArt.RottenBark, end = t + ForageArt.RottenEnd, moss = t + ForageArt.Moss, hole = t + ForageArt.MoundHole;
        return
        [
            B(3, 0, 3, 13, 10, 13, bark, end, top: end),
            B(3, 10, 3, 7.5f, 12, 8, bark, end, top: end), B(9, 10, 8, 13, 11.5f, 13, bark, end, top: end),
            B(1, 0, 6, 3, 3, 9, bark, end), B(13, 0, 8, 15, 2.5f, 11, bark, end), B(6, 0, 13, 9, 3, 15, bark, end), B(8, 0, 1, 11, 2.5f, 3, bark, end),
            B(6.5f, 10, 6, 10, 10.3f, 9.5f, moss),
            B(7, 3, 2.8f, 9.5f, 7, 3, hole),
        ];
    }

    private static List<ModelBox> Mound(bool large, int earth, int hole)
    {
        List<ModelBox> l = large
            ?
            [
                B(1, 0, 1, 15, 4, 15, earth), B(2, 4, 2, 14, 7, 14, earth), B(3, 7, 3, 13, 10, 13, earth), B(4, 10, 4, 12, 12.5f, 12, earth),
                B(5.5f, 12.5f, 5, 11, 14.5f, 10.5f, earth), B(7, 14.5f, 6, 9.5f, 16, 9, earth), B(11, 7, 2.5f, 13.5f, 11, 5, earth),
                B(6, 2, 0.8f, 8, 3.6f, 1, hole), B(10, 8, 12.9f, 11.5f, 9.4f, 13.1f, hole), B(2.9f, 5, 9, 3.1f, 6.4f, 10.5f, hole),
            ]
            :
            [
                B(2, 0, 2, 14, 3, 14, earth), B(3, 3, 3, 13, 5.5f, 13, earth), B(4, 5.5f, 4, 12, 7.5f, 12, earth), B(5, 7.5f, 5, 11, 9.5f, 11, earth),
                B(6, 9.5f, 6.5f, 9.5f, 11, 10, earth),
                B(6, 1, 1.8f, 8, 2.4f, 2, hole), B(10, 4, 12.9f, 11, 5, 13.1f, hole),
            ];
        return l;
    }

    private static List<ModelBox> Broken(bool large, int earth, int hole) => large
        ?
        [
            B(1, 0, 1, 15, 4, 15, earth), B(2, 4, 2, 7, 8, 8, earth), B(9, 4, 9.5f, 14, 6.5f, 14, earth), B(10, 4, 3, 12.5f, 7, 6, earth),
            B(6, 4, 6.5f, 10, 4.2f, 11, hole), B(3, 4, 10, 5, 5.5f, 12, earth),
        ]
        :
        [
            B(2, 0, 2, 14, 3, 14, earth), B(3, 3, 3, 8, 5.5f, 8.5f, earth), B(9.5f, 3, 9, 13, 4.5f, 13, earth),
            B(6.5f, 3, 6, 10.5f, 3.2f, 10.5f, hole), B(10, 3, 4, 12, 4, 6, earth),
        ];

    // ---------------- Dinge in der Hand ----------------

    public static IReadOnlyList<ModelBox>? Item(ushort id, int t)
    {
        return id switch
        {
            ForageIds.Grubs => Grubs(t),
            ForageIds.Termites => Termites(t),
            ForageIds.BambooShootFood => Peeled(t),
            ForageIds.WaxedRawCheese => Wheel(t, t + ForageArt.WaxRind, t + ForageArt.RawRind, null),
            ForageIds.WaxedCheese => Wheel(t, t + ForageArt.WaxRind, -1, null),
            ForageIds.BlueCheese => Wheel(t, t + ForageArt.BlueRind, -1, t + ForageArt.BluePaste),
            >= ForageIds.StinkDough and <= ForageIds.StinkFish => Stink(t, t + ForageArt.StinkDoughSkin + (id - ForageIds.StinkDough)),
            ForageIds.Conehat => Hat(t, [6.5f, 5, 3.6f, 2.2f, 1], 1.5f),
            ForageIds.LargeConehat => Hat(t, [7.9f, 6.4f, 5, 3.6f, 2.3f, 1], 1.4f),
            _ => null,
        };
    }

    /// <summary>Drei Kugeln aus dem Grundstoff, mit Fenchelstückchen obenauf.</summary>
    private static List<ModelBox> Stink(int t, int skin)
    {
        int speck = t + ForageArt.StinkSpeck;
        var l = new List<ModelBox>();
        foreach (var (x, z, r) in new[] { (5f, 5f, 3f), (11.2f, 6.5f, 2.6f), (7.8f, 11.2f, 2.8f) })
        {
            l.Add(B(x - r, 0.4f, z - r + 0.8f, x + r, r * 1.5f, z + r - 0.8f, skin));
            l.Add(B(x - r + 0.8f, 0.4f, z - r, x + r - 0.8f, r * 1.5f, z + r, skin));
            l.Add(B(x - r + 0.8f, 0, z - r + 0.8f, x + r - 0.8f, r * 1.7f, z + r - 0.8f, skin));
            l.Add(B(x - 0.9f, r * 1.7f, z - 0.3f, x - 0.1f, r * 1.7f + 0.25f, z + 0.3f, speck));
            l.Add(B(x + 0.5f, r * 1.7f, z + 0.4f, x + 1.1f, r * 1.7f + 0.25f, z + 1.2f, speck));
        }
        return l;
    }

    private static List<ModelBox> Grubs(int t)
    {
        int skin = t + ForageArt.GrubSkin, head = t + ForageArt.GrubHead;
        var l = new List<ModelBox>();
        (float X, float Z, float Bend)[] at = [(2.5f, 4, 1), (6, 8, -1), (3, 11.5f, -1)];
        foreach (var (x0, z0, bend) in at)
            for (int k = 0; k < 6; k++)
            {
                float x = x0 + k * 1.3f, z = z0 + bend * (float)System.Math.Sin(k * 0.55) * 2.2f, r = k is 0 or 5 ? 0.75f : 1.1f;
                l.Add(B(x, 0, z - r, x + 1.35f, r * 1.8f, z + r, k == 5 ? head : skin));
            }
        return l;
    }

    private static List<ModelBox> Termites(int t)
    {
        int body = t + ForageArt.TermiteSkin, head = t + ForageArt.TermiteHead, leg = t + ForageArt.MoundHole;
        var l = new List<ModelBox>();
        (float X, float Z)[] at = [(2, 3), (8.5f, 5.5f), (3.5f, 9.5f), (9, 12)];
        foreach (var (x, z) in at)
        {
            l.Add(B(x, 0.2f, z, x + 2.4f, 1.7f, z + 2, body));
            l.Add(B(x + 2.4f, 0.3f, z + 0.3f, x + 3.8f, 1.4f, z + 1.7f, body));
            l.Add(B(x + 3.8f, 0.3f, z + 0.4f, x + 5.2f, 1.5f, z + 1.6f, head));
            for (int i = 0; i < 3; i++)
            {
                float lx = x + 1.6f + i * 1.1f;
                l.Add(B(lx, 0, z - 0.6f, lx + 0.25f, 0.4f, z, leg));
                l.Add(B(lx, 0, z + 2, lx + 0.25f, 0.4f, z + 2.6f, leg));
            }
        }
        return l;
    }

    private static List<ModelBox> Peeled(int t)
    {
        int skin = t + ForageArt.ShootCut, peel = t + ForageArt.ShootGreenSkin;
        var l = new List<ModelBox>();
        (float Z, float From, float Length)[] at = [(5.5f, 1.5f, 1), (10.5f, 3, 0.86f)];
        foreach (var (z, from, length) in at)
        {
            float x = from;
            foreach (var (r, len, tile) in new[] { (1.9f, 3.4f, peel), (1.7f, 3f, skin), (1.3f, 2.6f, skin), (0.8f, 2.2f, skin) })
            {
                l.Add(B(x, 1.9f - r, z - r, x + len * length, 1.9f + r, z + r, tile));
                x += len * length;
            }
        }
        return l;
    }

    /// <summary>Ein Käselaib; <paramref name="top"/> ≥ 0 ist das Siegel obenauf, <paramref name="paste"/> das Innere, wenn ein Viertel fehlt.</summary>
    private static List<ModelBox> Wheel(int t, int rind, int top, int? paste)
    {
        const float h = 4.6f;
        var l = new List<ModelBox>();
        if (paste is { } inner)
        {
            (float Z0, float Z1, float Hx, bool Half)[] rows = [(2.6f, 4.0f, 2.8f, false), (4.0f, 5.6f, 4.2f, false), (5.6f, 8.0f, 5.2f, false), (8.0f, 9.8f, 5.2f, true), (9.8f, 11.2f, 4.2f, true), (11.2f, 12.6f, 2.8f, true)];
            foreach (var (z0, z1, hx, half) in rows) l.Add(B(8 - hx, 0, z0, half ? 8 : 8 + hx, h, z1, rind));
            l.Add(B(8, 0, 8, 8.4f, h, 12.6f, inner));
            l.Add(B(8, 0, 8, 13.2f, h, 8.4f, inner));
            return l;
        }
        Disc(l, 8, 8, 5.6f, 0, h, rind);
        if (top >= 0) l.Add(B(6, h, 6, 10, h + 0.25f, 10, top));
        else
        {
            Disc(l, 8, 8, 4.4f, h, h + 0.3f, rind);
            l.Add(B(7, h + 0.3f, 7, 9, h + 0.55f, 9, t + ForageArt.CheesePaste));
        }
        return l;
    }

    private static List<ModelBox> Hat(int t, float[] radii, float step)
    {
        int straw = t + ForageArt.Straw, band = t + ForageArt.StrawBand;
        var l = new List<ModelBox>();
        Disc(l, 8, 8, radii[0], 0, 0.6f, band);
        float y = 0.6f;
        for (int i = 1; i < radii.Length; i++, y += step) Disc(l, 8, 8, radii[i], y, y + step, straw);
        return l;
    }
}
