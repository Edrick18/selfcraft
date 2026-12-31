using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using House = Selfcraft.Core.Content.HousePack;

namespace Selfcraft.Core.Meshing;

/// <summary>Bad: Waschbecken, Wanne, Dusche, Toilette, Spiegel, Handtuchhalter, Waschmaschine.</summary>
public static partial class Models
{
    /// <summary>Waschbecken an der Wand: Becken aus zwei Stufen, Rand mit runden Ecken, Ablage mit Hahn, darunter der Siphon.</summary>
    private static List<ModelBox> BasinShape(int style, bool runs)
    {
        int glaze = Hs(House.TileGlaze + style), chrome = Hs(House.TileChrome);
        var l = new List<ModelBox>
        {
            // Rand: hinten die breite Ablage, vorn abgerundet
            new(1.4f, 11.4f, 0, 14.6f, 13, 3.9f, glaze),
            new(1.4f, 11.4f, 3.9f, 3.3f, 13, 10, glaze),
            new(12.7f, 11.4f, 3.9f, 14.6f, 13, 10, glaze),
            new(3.3f, 11.4f, 9.9f, 12.7f, 13, 11.8f, glaze),
            new(1.96f, 11.42f, 9.35f, 4.6f, 12.98f, 10.95f, glaze, RotY: -45, Ox: 3.1f, Oz: 10.1f),
            new(11.4f, 11.42f, 9.35f, 14.04f, 12.98f, 10.95f, glaze, RotY: 45, Ox: 12.9f, Oz: 10.1f),
            new(1.2f, 13, 0, 14.8f, 14, 0.7f, glaze), // Spritzkante an der Wand
            // Schale: Boden, vier Wände um die Mulde, darunter zwei Stufen
            new(2.3f, 8.8f, 0, 13.7f, 9.4f, 10.4f, glaze),
            new(3.6f, 8.82f, 10.4f, 12.4f, 9.4f, 10.9f, glaze),
            new(3.3f, 9.4f, 3.9f, 12.7f, 9.8f, 9.9f, glaze),
            new(2.3f, 9.4f, 3.9f, 3.3f, 11.4f, 10.4f, glaze),
            new(12.7f, 9.4f, 3.9f, 13.7f, 11.4f, 10.4f, glaze),
            new(3.3f, 9.4f, 9.9f, 12.7f, 11.4f, 10.9f, glaze),
            new(2.3f, 9.4f, 0, 13.7f, 11.4f, 3.9f, glaze),
            new(4, 7.2f, 0, 12, 8.8f, 8.4f, glaze),
            new(5.4f, 6.3f, 0, 10.6f, 7.2f, 6.2f, glaze),
        };
        Plate(l, 8, 7.2f, 0.9f, 9.8f, 9.95f, chrome);
        Plate(l, 8, 7.2f, 0.45f, 9.95f, 10.02f, Hs(House.TilePlastic));
        // Siphon: Rohr hinunter, Becher, Rohr in die Wand
        Round(l, 8, 4.4f, 0.55f, 3.9f, 6.4f, chrome);
        Round(l, 8, 4.4f, 1.05f, 2.2f, 4.3f, chrome);
        Round(l, 8, 4.4f, 0.4f, 0.3f, 2.3f, chrome); // hinunter zum Rohr im Boden
        Round(l, 8, 4.4f, 0.8f, 0, 0.6f, chrome);
        l.Add(new(7.5f, 3.4f, 0.4f, 8.5f, 4.4f, 4, chrome));
        l.Add(new(6.9f, 2.8f, 0, 9.1f, 5, 0.4f, chrome));
        foreach (float x in (float[])[5.9f, 10.1f]) // Eckventile
        {
            l.Add(new(x - 0.5f, 4.6f, 0, x + 0.5f, 5.6f, 0.9f, chrome));
            Round(l, x, 1.4f, 0.32f, 4.7f, 6.6f, chrome);
        }
        if (runs) l.Add(new(3.3f, 9.8f, 3.9f, 12.7f, 10.5f, 9.9f, Hs(House.TileBath), Hide: HideDown));
        Tap(l, 8, 13, 1.7f, 2.4f, 4.6f, runs, 10.5f);
        // Seife in ihrer Mulde
        l.Add(new(11.7f, 13, 1.2f, 13.9f, 13.2f, 3, chrome));
        l.Add(new(12, 13.2f, 1.45f, 13.6f, 13.9f, 2.75f, Hs(House.TileGlaze + (style + 1) % HouseIds.Ceramics.Length)));
        return l;
    }

    /// <summary>
    /// Freistehende Wanne auf Messingfüßen, zwei Blöcke lang: der linke Teil mit dem Hahn, der rechte mit der hohen Rückenlehne. Ausgeformt in drei Stufen, oben ein runder Wulst.
    /// </summary>
    private static List<ModelBox> TubShape(HouseSpot s)
    {
        int glaze = Hs(House.TileGlaze + s.Style), chrome = Hs(House.TileChrome), brass = BlockRegistry.TileSteamBrass;
        bool head = s.Half == 1, runs = s.Phase >= HouseIds.TubLevels;
        int level = s.Phase % HouseIds.TubLevels;
        var l = new List<ModelBox>(); // gebaut als linkes Ende (freies Ende bei x = 0), das rechte ist sein Spiegelbild
        l.Add(new(3.4f, 1.9f, 4, 16, 2.6f, 12, glaze, Hide: HideEast));
        l.Add(new(2.2f, 2.6f, 2.9f, 16, 3.4f, 13.1f, glaze, Hide: HideEast));
        // Wände in zwei Stufen, unten enger als oben
        foreach (bool far in (bool[])[false, true])
        {
            float a = far ? 12.2f : 2.4f, b = far ? 13.6f : 3.8f, c = far ? 12.9f : 1.7f, d = far ? 14.3f : 3.1f;
            l.Add(new(3, 3.4f, a, 16, 6, b, glaze, Hide: HideEast));
            l.Add(new(2.8f, 6, c, 16, 8.8f, d, glaze, Hide: HideEast));
            float e = far ? 12.6f : 1.1f, f = far ? 14.9f : 3.4f;
            l.Add(new(2.6f, 8.6f, e, 16, 9.7f, f, glaze, Hide: HideEast));                                       // Wulst
            l.Add(new(2.6f, 8.85f, far ? 14.7f : 0.8f, 16, 9.45f, far ? 15.2f : 1.3f, glaze, Hide: HideEast));
            // runde Ecken
            float cz = far ? 12.4f : 3.6f, turn = far ? 45 : -45;
            l.Add(new(0.75f, 8.62f, cz - 1.9f, 3, 9.68f, cz + 1.9f, glaze, RotY: turn, Ox: 3.1f, Oz: cz));
            l.Add(new(1.3f, 6.02f, cz - 1.5f, 2.8f, 8.8f, cz + 1.5f, glaze, RotY: turn, Ox: 3.4f, Oz: cz));
            l.Add(new(1.9f, 3.42f, cz - 1.3f, 3.2f, 6, cz + 1.3f, glaze, RotY: turn, Ox: 3.8f, Oz: cz));
        }
        l.Add(new(1.4f, 3.4f, 4.4f, 2.8f, 6, 11.6f, glaze));
        l.Add(new(0.8f, 6, 4.2f, 2.2f, 8.8f, 11.8f, glaze));
        l.Add(new(0.2f, 8.6f, 4, 2.4f, 9.7f, 12, glaze));
        l.Add(new(-0.05f, 8.85f, 4.2f, 0.3f, 9.45f, 11.8f, glaze));
        // Klauenfüße
        foreach (float z in (float[])[3.4f, 11.2f])
        {
            l.Add(new(3.2f, 0.9f, z, 4.6f, 2.8f, z + 1.4f, brass));
            l.Add(new(2.8f, 0, z - 0.3f, 4.6f, 0.9f, z + 1.7f, brass));
            l.Add(new(2.5f, 0, z, 2.8f, 0.55f, z + 0.5f, brass));
            l.Add(new(2.5f, 0, z + 0.9f, 2.8f, 0.55f, z + 1.4f, brass));
        }
        if (level > 0 || runs) // Wasser: drei Stände; beim Einlaufen steht schon ein wenig darin
        {
            float y = level switch { 0 => 3.8f, 1 => 4.9f, 2 => 6.5f, _ => 8.1f };
            bool wide = y > 6;
            if (wide) l.Add(new(2.2f, 6, 3.1f, 16, y, 12.9f, Hs(House.TileBath), Hide: HideEast | HideDown)); // unten ist die Wanne enger, breit bleibt nur das obere Wasser
            l.Add(new(2.8f, 3.4f, 3.8f, 16, wide ? 6.1f : y, 12.2f, Hs(House.TileBath), Hide: HideEast | HideDown));
        }
        if (head)
        {
            l = [.. l.Select(b => MirrorX(b))];
            // Schwamm und Bürste auf dem Rand
            l.Add(new(3.2f, 9.7f, 1.4f, 5.8f, 10.9f, 3.1f, BlockRegistry.TileStraw));
            return l;
        }
        Plate(l, 6.4f, 8, 0.8f, 3.4f, 3.6f, chrome);
        // Hahn am hinteren Rand mit Handbrause
        Tap(l, 9.2f, 9.7f, 2.1f, 3.1f, 3.9f, runs, level switch { 0 => 3.8f, 1 => 4.9f, 2 => 6.5f, _ => 8.1f });
        Round(l, 14, 2.2f, 0.35f, 9.7f, 13, chrome);
        l.Add(new(13.3f, 12.8f, 1.6f, 14.7f, 13.5f, 2.8f, chrome));
        l.Add(new(12.4f, 13.4f, 1.75f, 15.4f, 14, 2.65f, Hs(House.TilePorcelain)));
        DiscZ(l, 12.2f, 13.8f, 1.1f, 1.7f, 2.9f, chrome);
        return l;
    }

    /// <summary>Spiegelbild an der Mitte des Blocks (links und rechts vertauscht).</summary>
    private static ModelBox MirrorX(ModelBox b) => b with
    {
        X0 = 16 - b.X1, X1 = 16 - b.X0, Ox = 16 - b.Ox, RotY = -b.RotY, RotZ = -b.RotZ, Hide = b.Hide & ~(HideWest | HideEast) | (b.Hide & HideWest) << 1 | (b.Hide & HideEast) >> 1,
    };

    /// <summary>Dusche: Tasse mit Ablauf, geflieste Rückwand, zwei Glasscheiben in Chrom, Stange mit Mischer und Kopfbrause; vorn offen.</summary>
    private static List<ModelBox> ShowerShape(int half, bool runs)
    {
        int glaze = Hs(House.TileGlaze), chrome = Hs(House.TileChrome), glass = Glazing.Tile(Glazing.TileClear), tiles = Hs(House.TileTiles);
        var l = new List<ModelBox>();
        bool top = half == 1;
        float low = top ? 0 : 1.6f, high = top ? 14.6f : 16;
        l.Add(new(0, low, 0, 16, high, 0.8f, tiles, Hide: top ? HideDown : HideUp));
        foreach (bool far in (bool[])[false, true])
        {
            float a = far ? 15.35f : 0.35f;
            l.Add(new(a, low, 0.8f, a + 0.3f, high - (top ? 0.4f : 0), 14.6f, glass, Hide: top ? HideDown : HideUp));
            l.Add(new(a - 0.2f, low, 14.6f, a + 0.5f, high, 15.2f, chrome, Hide: top ? HideDown : HideUp)); // senkrechte Leiste
            if (top) l.Add(new(a - 0.2f, high - 0.4f, 0.8f, a + 0.5f, high, 14.6f, chrome));
        }
        if (!top)
        {
            l.Add(new(0, 0, 0, 16, 1, 15.8f, glaze));
            l.Add(new(0, 1, 0, 16, 1.9f, 1.4f, glaze));
            l.Add(new(0, 1, 14.3f, 16, 1.9f, 15.8f, glaze));
            l.Add(new(0, 1, 1.4f, 1.3f, 1.9f, 14.3f, glaze));
            l.Add(new(14.7f, 1, 1.4f, 16, 1.9f, 14.3f, glaze));
            Plate(l, 8, 8, 1.5f, 1, 1.15f, chrome);
            for (int i = 0; i < 3; i++) l.Add(new(7.1f, 1.15f, 7.1f + i * 0.75f, 8.9f, 1.22f, 7.4f + i * 0.75f, Hs(House.TilePlastic)));
            if (runs) l.Add(new(1.3f, 1, 1.4f, 14.7f, 1.35f, 14.3f, Hs(House.TileBath), Hide: HideDown));
            // Mischer
            l.Add(new(4.6f, 12.4f, 1.3f, 11.4f, 13.8f, 2.7f, chrome));
            foreach (float x in (float[])[4.9f, 10.1f])
            {
                l.Add(new(x, 12.7f, 0.8f, x + 1, 13.5f, 1.4f, chrome));
                DiscX(l, 2, 13.1f, 0.95f, x < 8 ? 3.4f : 11.4f, x < 8 ? 4.6f : 12.6f, chrome);
            }
            l.Add(new(3.35f, 12.9f, 2.9f, 3.65f, 13.3f, 3.1f, StRed));
            Round(l, 8, 2, 0.38f, 13.8f, 16, chrome);
            l.Add(new(1.6f, 8.4f, 0.8f, 5.6f, 8.8f, 3.4f, chrome));                                    // Ablage mit Flaschen
            l.Add(new(2, 8.8f, 1.3f, 3.2f, 11.4f, 2.6f, Hs(House.TileLacquer + 4)));
            l.Add(new(2.3f, 11.4f, 1.65f, 2.9f, 12, 2.25f, Hs(House.TilePorcelain)));
            l.Add(new(3.7f, 8.8f, 1.4f, 5, 10.8f, 2.6f, Hs(House.TileLacquer + 3)));
        }
        else
        {
            Round(l, 8, 2, 0.38f, 0, 12.4f, chrome);
            l.Add(new(7.6f, 11, 0.8f, 8.4f, 11.8f, 2, chrome));
            l.Add(new(7.62f, 11.95f, 1.7f, 8.38f, 12.75f, 7.4f, chrome));
            Round(l, 8, 7.2f, 0.5f, 10.9f, 12.4f, chrome);
            Octo(l, 8, 7.2f, 3, 10, 10.9f, chrome);
            Plate(l, 8, 7.2f, 2.5f, 9.85f, 10, Hs(House.TilePlastic));
        }
        return l;
    }

    /// <summary>Toilette: Fuß, ovale Schüssel mit Brille, hochgeklappter Deckel, Spülkasten mit Taste, daneben die Papierrolle.</summary>
    private static List<ModelBox> ToiletShape(int style, bool flush)
    {
        int glaze = Hs(House.TileGlaze + style), chrome = Hs(House.TileChrome), seat = Hs(House.TilePorcelain);
        var l = new List<ModelBox>
        {
            new(5.4f, 0, 2.6f, 10.6f, 0.8f, 11.6f, glaze), new(5.9f, 0.8f, 3, 10.1f, 3.4f, 10.8f, glaze), new(5.2f, 3.4f, 2.6f, 10.8f, 4.6f, 12, glaze),
        };
        // Schüssel: drei Wände und Boden, vorn gerundet
        l.Add(new(4.2f, 4.6f, 3.4f, 5.4f, 7, 11.4f, glaze));
        l.Add(new(10.6f, 4.6f, 3.4f, 11.8f, 7, 11.4f, glaze));
        l.Add(new(5.8f, 4.6f, 12.6f, 10.2f, 7, 13.8f, glaze));
        l.Add(new(3.95f, 4.62f, 11.2f, 6.4f, 6.98f, 12.4f, glaze, RotY: -45, Ox: 5.2f, Oz: 11.8f));
        l.Add(new(9.6f, 4.62f, 11.2f, 12.05f, 6.98f, 12.4f, glaze, RotY: 45, Ox: 10.8f, Oz: 11.8f));
        l.Add(new(4.2f, 4.6f, 1, 11.8f, 7, 4.6f, glaze));
        l.Add(new(5.2f, 4.6f, 4.6f, 10.8f, 5.1f, 12.6f, glaze));
        l.Add(new(5.8f, 5.1f, 5.2f, 10.2f, flush ? 6.1f : 5.5f, 12.2f, Hs(flush ? House.TileJet : House.TileBath)));
        if (flush) l.Add(new(6, 6, 4.6f, 10, 6.9f, 5, Hs(House.TileJet)));
        // Brille
        l.Add(new(4, 7, 4.8f, 5.7f, 7.55f, 11.5f, seat));
        l.Add(new(10.3f, 7, 4.8f, 12, 7.55f, 11.5f, seat));
        l.Add(new(5.7f, 7, 12.4f, 10.3f, 7.55f, 14.1f, seat));
        l.Add(new(5.7f, 7, 4.8f, 10.3f, 7.55f, 5.9f, seat));
        l.Add(new(3.75f, 7.02f, 11.05f, 6.5f, 7.53f, 12.65f, seat, RotY: -45, Ox: 5.1f, Oz: 11.9f));
        l.Add(new(9.5f, 7.02f, 11.05f, 12.25f, 7.53f, 12.65f, seat, RotY: 45, Ox: 10.9f, Oz: 11.9f));
        // Deckel, an den Kasten gelehnt
        l.Add(new(4.1f, 7.6f, 4.4f, 11.9f, 14.4f, 5, seat, RotX: -7, Oy: 7.6f, Oz: 4.7f));
        l.Add(new(5.3f, 14.4f, 4.42f, 10.7f, 15.7f, 4.98f, seat, RotX: -7, Oy: 7.6f, Oz: 4.7f));
        foreach (float x in (float[])[5, 10.2f]) l.Add(new(x, 7.3f, 4, x + 0.8f, 8, 4.9f, chrome));
        // Spülkasten
        l.Add(new(3, 7, 0, 13, 14.2f, 3.6f, glaze));
        l.Add(new(2.7f, 14.2f, 0, 13.3f, 15, 3.9f, glaze));
        Plate(l, 8, 1.9f, 0.95f, 15, flush ? 15.1f : 15.35f, chrome);
        // Papierrolle an einem Bügel seitlich am Kasten
        l.Add(new(13, 9.4f, 1.6f, 15.4f, 9.7f, 1.9f, chrome));
        DiscX(l, 1.75f, 9.55f, 1.25f, 13.4f, 15.2f, seat);
        l.Add(new(13.45f, 7.1f, 2.7f, 15.15f, 9.55f, 2.85f, seat));
        return l;
    }

    private static List<ModelBox> MirrorShape(int style)
    {
        var l = new List<ModelBox>();
        int glass = Hs(House.TileMirror), chrome = Hs(House.TileChrome), wood = HomeIds.WoodTile(5), white = Hs(House.TileLacquer);
        switch (style)
        {
            case 0: // Holzrahmen
                l.Add(Sheet(2.4f, 1.4f, 0.2f, 13.6f, 14.6f, 0.9f, glass));
                l.Add(new(1.3f, 0.3f, 0, 2.7f, 15.7f, 1.5f, wood, Grain: 1));
                l.Add(new(13.3f, 0.3f, 0, 14.7f, 15.7f, 1.5f, wood, Grain: 1));
                l.Add(new(2.7f, 0.3f, 0, 13.3f, 1.7f, 1.5f, wood, Grain: 0));
                l.Add(new(2.7f, 14.3f, 0, 13.3f, 15.7f, 1.5f, wood, Grain: 0));
                break;
            case 1: // oval in Messing, mit Zierknauf
            {
                int brass = BlockRegistry.TileSteamBrass;
                void Oval(float rx, float ry, float z0, float z1, int tile, bool face)
                {
                    foreach (var (a, b) in ((float, float)[])[(0.42f, 1), (0.74f, 0.84f), (0.93f, 0.6f), (1, 0.32f)])
                    {
                        var p = new ModelBox(8 - rx * a, 8 - ry * b, z0 + a * 0.15f, 8 + rx * a, 8 + ry * b, z1, tile);
                        l.Add(face ? p with { Zoom = 8 / ry, Du = -(8 - ry) / 16 * 8 / ry, Dv = -(1 - (8 + ry) / 16) * 8 / ry, Z1 = z1 - a * 0.1f } : p with { Z1 = z1 - a * 0.1f });
                    }
                }
                Oval(5.8f, 7.6f, 0, 1.1f, brass, false);
                Oval(5, 6.8f, 0.6f, 1.45f, glass, true);
                l.Add(new(7.2f, 15.3f, 0, 8.8f, 16, 1.4f, brass));
                l.Add(new(7.2f, 0, 0, 8.8f, 0.7f, 1.4f, brass));
                break;
            }
            default: // Spiegelschrank mit zwei Türen und Leuchtleiste
                l.Add(new(0.6f, 1, 0, 15.4f, 14.6f, 3.6f, white));
                foreach (float x in (float[])[0.8f, 8.1f])
                {
                    l.Add(new(x, 1.2f, 3.6f, x + 7.1f, 14.4f, 3.9f, chrome));
                    l.Add(Sheet(x + 0.3f, 1.5f, 3.9f, x + 6.8f, 14.1f, 4.15f, glass));
                }
                l.Add(new(7.2f, 6.6f, 4.15f, 7.6f, 8.4f, 4.7f, chrome));
                l.Add(new(8.4f, 6.6f, 4.15f, 8.8f, 8.4f, 4.7f, chrome));
                l.Add(new(0.4f, 14.6f, 0, 15.6f, 15.5f, 4.6f, chrome));
                break;
        }
        return l;
    }

    /// <summary>Handtuch über einer Chromstange, unten die Bordüre; der hintere Teil hängt etwas tiefer.</summary>
    private static List<ModelBox> TowelRailShape(int cloth)
    {
        int chrome = Hs(House.TileChrome), towel = Hs(House.TileTowel + cloth);
        var l = new List<ModelBox> { new(1, 12.4f, 1.9f, 15, 13.1f, 2.6f, chrome) };
        foreach (float x in (float[])[1, 14.1f])
        {
            l.Add(new(x, 12.3f, 0.4f, x + 0.9f, 13.2f, 2.8f, chrome));
            l.Add(new(x - 0.4f, 11.8f, 0, x + 1.3f, 13.7f, 0.45f, chrome));
        }
        l.Add(Sheet(3, 1.6f, 1.2f, 13, 12.9f, 1.75f, towel, 1.06f)); // hinten
        l.Add(Sheet(3, 3.2f, 2.75f, 13, 12.9f, 3.35f, towel, 1.03f));
        l.Add(new(3, 12.9f, 1.2f, 13, 13.5f, 3.35f, towel));
        l.Add(new(3.05f, 2.9f, 2.8f, 12.95f, 3.2f, 3.3f, towel, Dv: 0.2f)); // Fransenkante
        return l;
    }

    /// <summary>Waschmaschine: Blechkasten auf Füßen, Bullauge in einem Chromring, Bedienfeld mit Schublade und Drehknopf.</summary>
    private static List<ModelBox> WasherShape(bool on)
    {
        int white = Hs(House.TileLacquer), chrome = Hs(House.TileChrome), dark = Hs(House.TilePlastic), steel = Hs(House.TileSteel);
        var l = new List<ModelBox> { new(0.4f, 0.8f, 0.4f, 15.6f, 15.2f, 12.8f, white), new(0.2f, 15.2f, 0.2f, 15.8f, 16, 14.6f, white) };
        foreach (float x in (float[])[1, 13])
        foreach (float z in (float[])[1, 11.4f]) l.Add(new(x, 0, z, x + 2, 0.8f, z + 2, dark));
        // Front mit Öffnung in der Mitte
        l.Add(new(0.4f, 11.7f, 12.8f, 15.6f, 15.2f, 14.4f, white));
        l.Add(new(0.4f, 0.8f, 12.8f, 15.6f, 2.3f, 14.4f, white));
        l.Add(new(0.4f, 2.3f, 12.8f, 3.3f, 11.7f, 14.4f, white));
        l.Add(new(12.7f, 2.3f, 12.8f, 15.6f, 11.7f, 14.4f, white));
        foreach (float x in (float[])[3.3f, 12.7f])
        foreach (float y in (float[])[2.3f, 11.7f])
        {
            float a = x < 8 ? 3.3f : 10.9f, b = y < 8 ? 2.3f : 9.9f; // Zwickel hinter dem Ring
            l.Add(new(a, b, 12.8f, a + 1.8f, b + 1.8f, 14.35f, white));
        }
        l.Add(new(3.3f, 2.3f, 12.8f, 12.7f, 11.7f, 13, dark));
        var ring = new List<ModelBox>();
        ElRing(ring, 5.1f, 1, 14.2f, 15.1f, chrome);
        ElRing(ring, 4.2f, 0.7f, 13.1f, 14.7f, steel);
        l.AddRange(ring.Select(b => Moved(b, 8, 7, 0)));
        l.Add(new(12.4f, 6, 14.9f, 13.6f, 8, 15.7f, chrome)); // Griff
        l.Add(new(2.4f, 6.2f, 14.4f, 3.2f, 7.8f, 15.2f, chrome));
        // Bedienfeld
        l.Add(new(0.9f, 12.4f, 14.4f, 5.4f, 14.8f, 14.8f, steel));
        l.Add(new(2.2f, 12.7f, 14.8f, 4.1f, 13.1f, 15.1f, dark));
        l.Add(new(6, 12.4f, 14.4f, 15.1f, 14.8f, 14.65f, dark));
        DiscZ(l, 8, 13.6f, 1, 14.6f, 15.5f, chrome);
        l.Add(new(7.85f, 13.7f, 15.5f, 8.15f, 14.5f, 15.6f, dark));
        for (int i = 0; i < 3; i++) l.Add(new(10 + i * 1.3f, 13.2f, 14.65f, 10.8f + i * 1.3f, 14, 14.85f, white));
        l.Add(new(14, 13.3f, 14.65f, 14.6f, 13.9f, 14.95f, ElTile(on ? ElLensOn : ElLensOff)));
        return l;
    }

    /// <summary>Was sich im Bullauge dreht: Lochblech der Trommel, drei Mitnehmer, bunte Wäsche und ein Spiegel Wasser.</summary>
    private static List<ModelBox> WasherDrum()
    {
        var l = new List<ModelBox>();
        Round(l, true, 0, 0, 3.7f, -1.1f, -0.9f, Hs(House.TileSteel));
        for (int k = 0; k < 3; k++) l.Add(new(-0.45f, 1.4f, -0.9f, 0.45f, 3.6f, -0.1f, Hs(House.TilePorcelain), RotZ: k * 120));
        l.Add(new(-2.7f, -2.9f, -0.9f, 1.3f, -0.6f, -0.2f, Hs(House.TileLaundry)));
        l.Add(new(-0.8f, -2.4f, -0.9f, 2.7f, 0.1f, -0.3f, Hs(House.TileLaundry), Du: 0.4f, Dv: 0.3f, RotZ: 24));
        l.Add(new(-2.3f, -1.2f, -0.9f, 0, 0.9f, -0.35f, Hs(House.TileLaundry), Du: 0.7f, Dv: 0.6f, RotZ: -18));
        return l;
    }
}
