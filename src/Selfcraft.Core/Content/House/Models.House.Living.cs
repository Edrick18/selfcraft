using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using House = Selfcraft.Core.Content.HousePack;

namespace Selfcraft.Core.Meshing;

/// <summary>Wohnen: Sofa, Kommode, Nachttisch, Garderobe, Uhren, Kamin, Radio, Ventilatoren.</summary>
public static partial class Models
{
    // ---------------- Sofa ----------------

    private const float SofaBack = 4.2f, SofaFront = 14.6f, SofaSeat = 7;

    /// <summary>
    /// Sofa: Holzfüße, bezogener Rahmen, lose Sitz- und Rückenkissen mit Keder. An freien Enden steht eine Armlehne; in der Ecke läuft die Lehne auch an der Seitenwand weiter.
    /// </summary>
    private static List<ModelBox> SofaShape(int cover, int mask)
    {
        bool cornerLeft = (mask & HouseShapes.CornerLeft) != 0, cornerRight = (mask & HouseShapes.CornerRight) != 0;
        bool left = (mask & HouseShapes.Left) != 0, right = (mask & HouseShapes.Right) != 0;
        int cloth = Hs(House.TileCover + cover), wood = HomeIds.WoodTile(5);
        bool leather = cover == HouseIds.LeatherSofa;
        var l = new List<ModelBox>();
        float a = left ? 0 : cornerLeft ? SofaBack : 2.8f, b = right ? 16 : cornerRight ? 16 - SofaBack : 13.2f; // Sitzfläche von a bis b
        bool corner = cornerLeft || cornerRight;
        float front = corner ? 16 : SofaFront;
        int sides = (left || cornerLeft ? HideWest : 0) | (right || cornerRight ? HideEast : 0);

        // Rahmen und Füße
        l.Add(new(0, 1.6f, 0.6f, 16, 4, corner ? 16 : 13.9f, cloth, Hide: sides | (corner ? HideSouth : 0)));
        foreach (float x in (float[])[0.7f, 13.7f])
        {
            if (x < 8 ? left : right) continue;
            foreach (float z in (float[])[1.4f, 11.9f])
            {
                l.Add(new(x, 0.7f, z, x + 1.6f, 1.6f, z + 1.6f, wood, Grain: 1));
                l.Add(new(x + 0.3f, 0, z + 0.3f, x + 1.3f, 0.7f, z + 1.3f, wood, Grain: 1, Du: 0.3f));
            }
        }

        // Rückenlehne mit losem Kissen davor
        l.Add(new(0, 4, 0.4f, 16, 13, 2.6f, cloth, Hide: sides, Du: 0.13f));
        l.Add(new(0, 13, 0.7f, 16, 13.6f, 2.3f, cloth, Hide: sides, Du: 0.13f));
        Cushion(l, a, SofaSeat, 2.3f, b, 13.1f, SofaBack + 0.6f, cloth, false);
        // Sitzkissen
        Cushion(l, a, 4, SofaBack - 0.4f, b, SofaSeat, front, cloth, true, corner);

        if (cornerLeft || cornerRight) // zweite Lehne an der Seitenwand
        {
            float W(float x) => cornerLeft ? x : 16 - x;
            void Side(float x0, float y0, float z0, float x1, float y1, float z1, int hide) =>
                l.Add(new(MathF.Min(W(x0), W(x1)), y0, z0, MathF.Max(W(x0), W(x1)), y1, z1, cloth, Hide: hide, Du: 0.21f));
            Side(0.4f, 4, 2.6f, 2.6f, 13, 16, HideNorth | HideSouth);
            Side(0.7f, 13, 2.3f, 2.3f, 13.6f, 16, HideNorth | HideSouth);
            Side(2.3f, SofaSeat, 5.1f, SofaBack + 0.6f, 12.6f, 15.8f, 0);
            Side(2.6f, 12.6f, 5.5f, SofaBack + 0.2f, 13.1f, 15.4f, 0);
        }

        foreach (bool far in (bool[])[false, true])
        {
            if (far ? right || cornerRight : left || cornerLeft) continue;
            float x0 = far ? 13.2f : 0, x1 = far ? 16 : 2.8f;
            l.Add(new(x0 + 0.1f, 4, 2.6f, x1 - 0.1f, 9.3f, 14.4f, cloth, Du: 0.37f));
            // runde Oberkante
            l.Add(new(x0, 9.3f, 2.4f, x1, 10.3f, 14.7f, cloth, Du: 0.37f));
            l.Add(new(x0 + 0.5f, 10.3f, 2.6f, x1 - 0.5f, 10.8f, 14.4f, cloth, Du: 0.37f));
            if (leather) // Ziernägel an der Stirn
                for (int i = 0; i < 5; i++) l.Add(new((x0 + x1) / 2 - 0.2f, 4.6f + i, 14.4f, (x0 + x1) / 2 + 0.2f, 5 + i, 14.6f, BlockRegistry.TileSteamBrass));
        }
        if (leather) // Knöpfe in der Lehne
            for (int i = 0; i < 3; i++)
            for (int j = 0; j < 2; j++)
            {
                float x = a + (b - a) * (i + 0.5f) / 3;
                l.Add(new(x - 0.25f, 8.8f + j * 2.2f, SofaBack + 0.5f, x + 0.25f, 9.3f + j * 2.2f, SofaBack + 0.75f, BlockRegistry.TileSteamBrass));
            }
        else if (!corner && (left ^ right || !left && !right)) // Zierkissen am freien Ende
        {
            float x = left ? 10.6f : 5.6f;
            int other = Hs(House.TileCover + (cover == (int)Dye.White ? (int)Dye.Blue : (int)Dye.White));
            var pillow = new List<ModelBox> { new(-2.2f, -2.2f, -0.9f, 2.2f, 2.2f, 0.9f, other), new(-1.6f, -1.6f, -1.2f, 1.6f, 1.6f, 1.2f, other, Du: 0.2f) };
            l.AddRange(Tipped(pillow, -18, 0, left ? 14 : -14, 0, 0, 0, x, 9.6f, 6.4f));
        }
        return l;
    }

    /// <summary>Kissen mit abgerundeten Kanten; der Keder sitzt in der Fuge ringsum.</summary>
    private static void Cushion(List<ModelBox> l, float x0, float y0, float z0, float x1, float y1, float z1, int tile, bool seat, bool open = false)
    {
        const float r = 0.45f, gap = 0.12f;
        x0 += gap; x1 -= gap;
        if (seat)
        {
            l.Add(new(x0, y0, z0, x1, y1 - r, z1, tile, Hide: open ? HideSouth : 0, Dv: 0.3f));
            l.Add(new(x0 + r, y1 - r, z0, x1 - r, y1, open ? z1 : z1 - r, tile, Hide: open ? HideSouth : 0, Dv: 0.3f));
            if (!open) l.Add(new(x0 + 0.1f, y0 + 1.1f, z1, x1 - 0.1f, y0 + 1.5f, z1 + 0.18f, tile, Dv: 0.05f)); // Keder
        }
        else
        {
            l.Add(new(x0, y0, z0, x1, y1 - r, z1 - r, tile, Dv: 0.6f));
            l.Add(new(x0 + r, y0 + r, z1 - r, x1 - r, y1 - r * 2, z1, tile, Dv: 0.6f));
            l.Add(new(x0 + r, y1 - r, z0, x1 - r, y1, z1 - r * 2, tile, Dv: 0.6f));
        }
    }

    // ---------------- Schränkchen ----------------

    /// <summary>Kommode: zwei kleine und zwei breite Schubladen mit Messinggriffen, gedrechselte Füße, überstehende Platte.</summary>
    private static List<ModelBox> DresserShape(int wood)
    {
        int tile = HomeIds.WoodTile(wood), brass = BlockRegistry.TileSteamBrass;
        var l = new List<ModelBox>
        {
            new(0, 15.1f, 0, 16, 16, 15.4f, tile, Grain: 0),
            new(0.25f, 14.6f, 0, 15.75f, 15.1f, 15, tile, Grain: 0, Dv: 0.3f),
            new(0.5f, 2.2f, 0.2f, 15.5f, 14.6f, 13.6f, tile, Grain: 1, Du: 0.2f, Hide: HideUp),
            new(0.5f, 2.2f, 13.6f, 15.5f, 3, 14.2f, tile, Grain: 0, Dv: 0.5f), // Sockelleiste
        };
        foreach (float x in (float[])[0.7f, 13.3f])
        foreach (float z in (float[])[0.7f, 11.6f])
        {
            l.Add(new(x, 1.4f, z, x + 2, 2.2f, z + 2, tile, Grain: 1));
            l.Add(new(x + 0.35f, 0, z + 0.35f, x + 1.65f, 1.4f, z + 1.65f, tile, Grain: 1, Du: 0.4f));
        }
        void Drawer(float x0, float y0, float x1, float y1)
        {
            PanelFront(l, x0, y0, x1, y1, 13.6f, tile, 0.6f);
            float cx = (x0 + x1) / 2, cy = (y0 + y1) / 2;
            foreach (float x in x1 - x0 > 9 ? (float[])[cx - 3.6f, cx + 3.6f] : [cx])
            {
                l.Add(new(x - 0.9f, cy - 0.1f, 14.1f, x + 0.9f, cy + 0.65f, 14.35f, brass));      // Schild
                l.Add(new(x - 0.75f, cy - 0.75f, 14.55f, x + 0.75f, cy - 0.4f, 14.9f, brass));    // Bügel
                foreach (float s in (float[])[-0.75f, 0.45f]) l.Add(new(x + s, cy - 0.7f, 14.35f, x + s + 0.3f, cy + 0.35f, 14.75f, brass));
            }
        }
        Drawer(0.9f, 11.2f, 7.85f, 14.3f);
        Drawer(8.15f, 11.2f, 15.1f, 14.3f);
        Drawer(0.9f, 7.3f, 15.1f, 10.9f);
        Drawer(0.9f, 3.2f, 15.1f, 7);
        return l;
    }

    /// <summary>Nachttisch: eine Schublade, darunter ein offenes Fach mit zwei Büchern, schlanke Beine.</summary>
    private static List<ModelBox> NightstandShape(int wood)
    {
        int tile = HomeIds.WoodTile(wood), brass = BlockRegistry.TileSteamBrass;
        var l = new List<ModelBox>
        {
            new(1, 15.1f, 0.4f, 15, 16, 14.2f, tile, Grain: 0),
            new(1.4f, 14.7f, 0.6f, 14.6f, 15.1f, 13.8f, tile, Grain: 0, Dv: 0.4f),
            new(1.8f, 10.4f, 1, 14.2f, 14.7f, 12.4f, tile, Grain: 0, Dv: 0.2f, Hide: HideUp),
            new(2.4f, 4.4f, 1.2f, 13.6f, 5.2f, 12.9f, tile, Grain: 0, Dv: 0.6f), // Zwischenboden
            new(2.6f, 5.2f, 1.2f, 13.4f, 10.4f, 1.8f, tile, Grain: 1, Du: 0.5f),
        };
        foreach (float x in (float[])[1.5f, 12.9f])
        foreach (float z in (float[])[0.8f, 11.9f])
        {
            l.Add(new(x, 4.2f, z, x + 1.6f, 14.7f, z + 1.6f, tile, Grain: 1, Du: x * 0.07f));
            l.Add(new(x + 0.2f, 1.4f, z + 0.2f, x + 1.4f, 4.2f, z + 1.4f, tile, Grain: 1, Du: x * 0.05f));
            l.Add(new(x + 0.35f, 0, z + 0.35f, x + 1.25f, 1.4f, z + 1.25f, brass));
        }
        PanelFront(l, 3.3f, 10.8f, 12.7f, 14.4f, 12.4f, tile, 0.7f);
        Knob(l, 8, 12.6f, 12.9f, 0.7f, brass);
        l.Add(new(4.2f, 5.2f, 3.6f, 9.6f, 6.4f, 11, Hs(House.TileLacquer + 2)));
        l.Add(new(4.3f, 5.35f, 3.7f, 9.75f, 6.25f, 10.9f, Hs(House.TilePorcelain)));
        l.Add(new(4.7f, 6.4f, 4, 9.4f, 7.3f, 10.4f, Hs(House.TileLacquer + 4)));
        l.Add(new(4.8f, 6.52f, 4.1f, 9.55f, 7.18f, 10.3f, Hs(House.TilePorcelain)));
        return l;
    }

    /// <summary>Garderobe: Brett mit vier doppelten Messinghaken, darüber eine Hutablage auf Konsolen.</summary>
    private static List<ModelBox> CoatRackShape(int wood)
    {
        int tile = HomeIds.WoodTile(wood), brass = BlockRegistry.TileSteamBrass;
        var l = new List<ModelBox>
        {
            new(0.3f, 10.4f, 0, 15.7f, 13.6f, 0.9f, tile, Grain: 0),
            new(0.6f, 10.8f, 0.9f, 15.4f, 13.2f, 1.15f, tile, Grain: 0, Dv: 0.4f),
            new(0.2f, 14.6f, 0, 15.8f, 15.3f, 6.2f, tile, Grain: 0, Dv: 0.7f),
            new(0.2f, 15.3f, 5.6f, 15.8f, 15.8f, 6.2f, tile, Grain: 0, Dv: 0.2f), // Leiste, damit nichts herunterrollt
        };
        foreach (float x in (float[])[1.2f, 13.9f])
        {
            l.Add(new(x, 13.4f, 0, x + 0.9f, 14.6f, 5.2f, tile, Grain: 2, Du: 0.3f));
            l.Add(new(x + 0.02f, 11.9f, 1.4f, x + 0.88f, 12.8f, 5, tile, RotX: -42, Oy: 12.3f, Oz: 3.2f, Du: 0.1f, Grain: 2, Dv: 0.6f));
        }
        foreach (float x in CoatHooks)
        {
            l.Add(new(x - 0.6f, 10.9f, 1.15f, x + 0.6f, 13.1f, 1.4f, brass));
            l.Add(new(x - 0.25f, 11.2f, 1.4f, x + 0.25f, 11.7f, 3.1f, brass));
            l.Add(new(x - 0.25f, 11.7f, 2.7f, x + 0.25f, 12.5f, 3.1f, brass));
            l.Add(new(x - 0.4f, 12.5f, 2.5f, x + 0.4f, 13.1f, 3.3f, brass));
            l.Add(new(x - 0.2f, 10.7f, 1.4f, x + 0.2f, 11.1f, 2.2f, brass));
            l.Add(new(x - 0.2f, 11.1f, 1.9f, x + 0.2f, 11.45f, 2.2f, brass));
        }
        return l;
    }

    private static readonly float[] CoatHooks = [2.6f, 6.2f, 9.8f, 13.4f];

    /// <summary>Was auf dem Teller und in der Obstschale liegt und an der Garderobe hängt, in seiner eigenen Form.</summary>
    private static void HouseDisplay(MeshData m, ushort block, IReadOnlyList<ItemStack> items, float sky, float light, GunBook? guns)
    {
        int facing = HouseIds.Facing(block);
        bool rack = HouseIds.PartOf(block) == HousePart.CoatRack, plate = !rack && HouseIds.Places(block) == 1;
        ReadOnlySpan<(float X, float Y, float Z)> bowl = [(5.9f, 2.6f, 6.2f), (10.1f, 2.6f, 6.4f), (7.9f, 2.6f, 10), (8, 4.5f, 7.6f)];
        for (int i = 0; i < items.Count && i < HouseIds.Places(block); i++)
        {
            if (items[i].IsEmpty) continue;
            var body = GoodsBody(items[i], guns);
            if (rack) // oben am Haken, so tief das Stück eben reicht
            {
                if (body.IsEmpty) continue;
                var (low, high) = BoundsOf(body);
                (float X, float Y, float Z) room = (5, 10, 4.4f);
                float scale = MathF.Min(0.7f, MathF.Min(room.X / MathF.Max(0.01f, (high.X - low.X) * 16), MathF.Min(room.Y / MathF.Max(0.01f, (high.Y - low.Y) * 16), room.Z / MathF.Max(0.01f, (high.Z - low.Z) * 16))));
                Pile(m, body, 1, 1, i, facing, (CoatHooks[i], 12.3f - (high.Y - low.Y) * 16 * scale, 3.4f), room, 0.7f, sky, light);
            }
            else if (plate) Pile(m, Laid(body), 1, 1, items[i].Id, facing, (8, 1.1f, 8), (6.4f, 6, 6.4f), 0.55f, sky, light);
            else Pile(m, body, 1, 1, i * 7 + items[i].Id, facing, bowl[i], (4.4f, 4, 4.4f), 0.5f, sky, light);
        }
    }

    // ---------------- Uhren ----------------

    private static List<ModelBox> WallClockShape(int style)
    {
        var l = new List<ModelBox>();
        switch (style)
        {
            case 0: // Küchenuhr: runder Lackrand in Mint
                DiscZ(l, 8, 8, 6, 0, 1.4f, Hs(House.TileGlaze + 1));
                Rim(5.7f, 0.9f, 1.4f, 2.8f, Hs(House.TileGlaze + 1));
                FaceDisc(l, 8, 8, 5, 1.4f, 2, Hs(House.TileFace));
                break;
            case 1: // Bahnhofsuhr: schwarzer Rand, weißes Blatt
                DiscZ(l, 8, 8, 6.9f, 0, 1.5f, Hs(House.TilePlastic));
                Rim(6.8f, 0.7f, 1.5f, 3, Hs(House.TileSteel));
                FaceDisc(l, 8, 8, 6.2f, 1.5f, 2, Hs(House.TileFace + 1));
                break;
            default: // Holz: achteckiger Rahmen, unten ein kleines Kästchen
            {
                int wood = HomeIds.WoodTile(5), brass = BlockRegistry.TileSteamBrass;
                DiscZ(l, 8, 8.8f - 0.8f, 6.5f, 0, 1.6f, wood);
                Rim(6.4f, 1.3f, 1.5f, 2.7f, wood);
                Rim(5.15f, 0.35f, 1.6f, 2.9f, brass);
                FaceDisc(l, 8, 8, 5, 1.6f, 2, Hs(House.TileFace + 2));
                l.Add(new(6.2f, 0.1f, 0, 9.8f, 2.2f, 1.9f, wood, Grain: 0));
                l.Add(new(6.8f, 0.5f, 1.9f, 9.2f, 1.5f, 2.1f, brass));
                l.Add(new(6.6f, 14.2f, 0, 9.4f, 15.6f, 1.8f, wood, Grain: 0));
                break;
            }
        }
        return l;

        void Rim(float r, float w, float z0, float z1, int tile)
        {
            var ring = new List<ModelBox>();
            ElRing(ring, r, w, z0, z1, tile);
            l.AddRange(ring.Select(b => Moved(b, 8, 8, 0)));
        }
    }

    /// <summary>Drei Zeiger um die Mitte (<paramref name="x"/>, <paramref name="y"/>), in Ruhe auf zehn nach zehn.</summary>
    private static HouseMove[] ClockHands(float x, float y, float z, float length, int style)
    {
        int ink = Hs(House.TilePlastic), gold = BlockRegistry.TileSteamBrass, main = style >= 2 ? BlockRegistry.TileAnvilSide : ink;
        ModelBox[] Hand(float r, float w, float z0, int tile) => [new(-w / 2, -r * 0.18f, z0, w / 2, r, z0 + 0.12f, tile)];
        return
        [
            new(HouseMotion.HourHand, x, y, z, 2, 55, [.. Hand(length * 0.62f, 0.62f, 0, main)]),
            new(HouseMotion.MinuteHand, x, y, z, 2, -60, [.. Hand(length * 0.94f, 0.44f, 0.16f, main)]),
            new(HouseMotion.SecondHand, x, y, z, 2, 180, [.. Hand(length * 0.9f, 0.16f, 0.32f, StRed), new(-0.35f, -0.35f, 0.3f, 0.35f, 0.35f, 0.55f, style == 1 ? StRed : gold)]),
        ];
    }

    /// <summary>Standuhr, zwei Blöcke hoch: Sockel, schlanker Kasten mit verglaster Tür, dahinter Pendel und Gewichte; oben der Kopf mit dem Zifferblatt und einem geschweiften Giebel.</summary>
    private static List<ModelBox> TallClockShape(int wood, int half)
    {
        int tile = HomeIds.WoodTile(wood), brass = BlockRegistry.TileSteamBrass, glass = Glazing.Tile(Glazing.TileClear), dark = Hs(House.TilePlastic);
        var l = new List<ModelBox>();
        if (half == 0)
        {
            foreach (float x in (float[])[1.8f, 12.2f])
            foreach (float z in (float[])[0.6f, 10.8f]) l.Add(new(x, 0, z, x + 2, 0.9f, z + 2, tile, Grain: 1));
            l.Add(new(1.6f, 0.9f, 0.3f, 14.4f, 1.8f, 13.2f, tile, Grain: 0));
            l.Add(new(2.2f, 1.8f, 0.5f, 13.8f, 5.4f, 12.6f, tile, Grain: 1));
            PanelFront(l, 3, 2.1f, 13, 5.1f, 12.2f, tile, 0.7f);
            l.Add(new(1.9f, 5.4f, 0.4f, 14.1f, 6.1f, 12.9f, tile, Grain: 0, Dv: 0.4f));
            // Kasten: Rückwand, Seiten, vorn ein Türrahmen
            l.Add(new(3, 6.1f, 0.6f, 13, 16, 1.6f, tile, Grain: 1, Du: 0.3f, Hide: HideUp));
            l.Add(new(3, 6.1f, 1.6f, 4, 16, 11.4f, tile, Grain: 1, Hide: HideUp));
            l.Add(new(12, 6.1f, 1.6f, 13, 16, 11.4f, tile, Grain: 1, Hide: HideUp));
            l.Add(new(4, 6.1f, 10.5f, 5.2f, 16, 11.6f, tile, Grain: 1, Du: 0.5f, Hide: HideUp));
            l.Add(new(10.8f, 6.1f, 10.5f, 12, 16, 11.6f, tile, Grain: 1, Du: 0.6f, Hide: HideUp));
            l.Add(new(5.2f, 6.1f, 10.5f, 10.8f, 7.3f, 11.6f, tile, Grain: 0));
            l.Add(new(5.2f, 7.3f, 10.9f, 10.8f, 16, 11.2f, glass, Hide: HideUp));
            l.Add(new(4.3f, 10.8f, 11.6f, 4.8f, 12, 12, brass)); // Schlüsselschild
            foreach (float x in (float[])[6, 10]) // Gewichte an Ketten
            {
                float y = x < 8 ? 9.4f : 11.2f;
                Round(l, x, 4, 0.7f, y, y + 3, brass);
                l.Add(new(x - 0.12f, y + 3, 3.9f, x + 0.12f, 16, 4.1f, brass));
            }
            return l;
        }
        // Kasten läuft weiter bis zum Kopf
        l.Add(new(3, 0, 0.6f, 13, 1.4f, 11.4f, tile, Grain: 1, Hide: HideDown));
        l.Add(new(2, 1.4f, 0.3f, 14, 2.2f, 13, tile, Grain: 0));
        l.Add(new(2.4f, 2.2f, 0.5f, 13.6f, 12.2f, 12, tile, Grain: 1, Du: 0.4f));
        foreach (float x in (float[])[2.1f, 12.7f]) // Säulchen
        {
            Round(l, x + 0.6f, 12.4f, 0.5f, 2.6f, 11.8f, tile);
            Round(l, x + 0.6f, 12.4f, 0.72f, 2.2f, 2.7f, brass);
            Round(l, x + 0.6f, 12.4f, 0.72f, 11.7f, 12.2f, brass);
        }
        FaceDisc(l, 8, 7, 3.9f, 12, 12.6f, Hs(House.TileFace + 3));
        var ring = new List<ModelBox>();
        ElRing(ring, 4.35f, 0.5f, 12, 13, brass);
        l.AddRange(ring.Select(b => Moved(b, 8, 7, 0)));
        l.Add(new(1.7f, 12.2f, 0.2f, 14.3f, 13, 13.3f, tile, Grain: 0, Dv: 0.3f));
        // Giebel: zwei Bögen und in der Mitte ein Knauf
        l.Add(new(2.4f, 13, 1, 13.6f, 13.8f, 12.4f, tile, Grain: 0));
        l.Add(new(2.4f, 13.8f, 11, 5.6f, 14.6f, 12.4f, tile, Grain: 0));
        l.Add(new(10.4f, 13.8f, 11, 13.6f, 14.6f, 12.4f, tile, Grain: 0));
        l.Add(new(3.6f, 14.6f, 11, 6.6f, 15.3f, 12.4f, tile, Grain: 0, Dv: 0.5f));
        l.Add(new(9.4f, 14.6f, 11, 12.4f, 15.3f, 12.4f, tile, Grain: 0, Dv: 0.5f));
        Round(l, 8, 11.7f, 0.5f, 13.8f, 14.8f, brass);
        Round(l, 8, 11.7f, 0.85f, 14.6f, 15.9f, brass);
        l.Add(new(6.6f, 2.4f, 12, 9.4f, 2.9f, 12.2f, dark));
        return l;
    }

    /// <summary>Pendel der Standuhr: Stange mit Messinglinse, schwingt um seinen Aufhänger im oberen Block.</summary>
    private static HouseMove PendulumPart()
    {
        int brass = BlockRegistry.TileSteamBrass;
        var l = new List<ModelBox> { new(-0.18f, -9.6f, -0.12f, 0.18f, 0, 0.12f, brass) };
        Round(l, true, 0, -9.4f, 1.5f, -0.35f, 0.35f, brass);
        Round(l, true, 0, -9.4f, 0.8f, 0.35f, 0.5f, Hs(House.TileChrome));
        l.Add(new(-0.2f, -11.4f, -0.12f, 0.2f, -10.8f, 0.12f, brass));
        return new(HouseMotion.Pendulum, 8, 19, 8, 2, 0, l);
    }

    // ---------------- Kamin ----------------

    /// <summary>Oberkante des Rosts, auf dem ein Topf steht.</summary>
    private const float HearthGrate = 6;

    /// <summary>Offener Kamin: Mauerwerk mit rußiger Feuerstelle, Feuerböcke mit Scheiten, Herdplatte davor und ein Sims, auf dem etwas stehen kann. Der Rauch geht oben hinaus.</summary>
    private static List<ModelBox> FireplaceShape(int style, bool lit)
    {
        int wall = Hs(style switch { 0 => House.TileBrickwork, 1 => House.TileRubble, _ => House.TileMarble });
        int trim = style switch { 0 => Hs(House.TileMarble), 1 => HomeIds.WoodTile(0), _ => Hs(House.TileMarble) }, grate = StCast;
        var l = new List<ModelBox>
        {
            new(0, 0, 0, 16, 1, 15.8f, style == 1 ? Hs(House.TileRubble) : Hs(House.TileMarble), Dv: 0.3f),
            new(0, 1, 0, 2.8f, 13.6f, 13, wall), new(13.2f, 1, 0, 16, 13.6f, 13, wall),
            new(2.8f, 10.6f, 0, 13.2f, 13.6f, 13, wall),
            // Feuerraum: Rückwand und schräge Wangen aus Ruß
            new(2.8f, 1, 0, 13.2f, 10.6f, 2.4f, StSootBrick(style)),
            new(2.4f, 1, 1.4f, 3.4f, 10.6f, 10.4f, StSootBrick(style), RotY: 8, Ox: 2.9f, Oz: 10),
            new(12.6f, 1, 1.4f, 13.6f, 10.6f, 10.4f, StSootBrick(style), RotY: -8, Ox: 13.1f, Oz: 10),
            new(2.8f, 1, 2.4f, 13.2f, 1.3f, 12, OvSoot),
        };
        // Sims auf zwei Konsolen
        l.Add(new(-0.0f, 14.6f, 0, 16, 16, 15.4f, trim, Grain: 0));
        l.Add(new(0.4f, 13.6f, 0, 15.6f, 14.6f, 14.4f, style == 1 ? wall : trim, Grain: 0, Dv: 0.4f));
        foreach (float x in (float[])[0.7f, 13.5f])
        {
            l.Add(new(x, 11.2f, 13, x + 1.8f, 13.6f, 14.1f, trim, Grain: 1));
            l.Add(new(x + 0.2f, 10, 13, x + 1.6f, 11.2f, 13.6f, trim, Grain: 1));
        }
        if (style == 2) // Pilaster und ein Fries mit Rosette
        {
            foreach (float x in (float[])[0.5f, 13.7f])
            {
                l.Add(new(x, 1, 13, x + 1.8f, 2.4f, 13.9f, trim));
                for (int i = 0; i < 3; i++) l.Add(new(x + 0.15f + i * 0.55f, 2.4f, 13, x + 0.5f + i * 0.55f, 10, 13.45f, trim, Grain: 1));
            }
            l.Add(new(4, 11.4f, 13, 12, 12.9f, 13.4f, trim));
            DiscZ(l, 8, 12.15f, 1, 13.3f, 14.1f, trim);
        }
        else // Bogen aus stehenden Steinen über der Öffnung
            for (int i = 0; i < 7; i++) l.Add(new(3 + i * 1.45f, 10.3f + (i is 0 or 6 ? 0 : i is 1 or 5 ? 0.25f : 0.4f), 12.4f, 4.3f + i * 1.45f, 12.6f + (i == 3 ? 0.5f : 0), 13.5f, wall, Grain: 1, Du: i * 0.17f));
        // Feuerböcke, darauf Scheite, darunter Glut oder Asche
        foreach (float x in (float[])[4.6f, 10.6f])
        {
            l.Add(new(x, 1.3f, 4, x + 0.8f, 2.4f, 11, grate));
            l.Add(new(x, 1.3f, 11, x + 0.8f, 4.6f, 11.8f, grate));
            l.Add(new(x - 0.2f, 4.6f, 10.9f, x + 1, 5.6f, 11.9f, BlockRegistry.TileSteamBrass));
        }
        l.Add(new(3.8f, 1.3f, 3.6f, 12.2f, lit ? 1.9f : 1.6f, 10.2f, lit ? OvGlow : Hs(House.TileAsh)));
        int bark = BlockRegistry.TileLogSide, end = BlockRegistry.TileLogTop;
        SteamRound(l, 0, 3.6f, 12.4f, 3.4f, 5.4f, 1.1f, bark, end);
        SteamRound(l, 0, 3.9f, 12.1f, 3.3f, 8.2f, 1, bark, end);
        var upper = new List<ModelBox>();
        SteamRound(upper, 0, -4, 4, 0, 0, 0.95f, bark, end);
        l.AddRange(Tipped(upper, 0, 14, 4, 0, 0, 0, 8, 5.1f, 6.8f));
        if (lit) l.Add(new(4.4f, 2.6f, 6.1f, 11.6f, 3.6f, 7.5f, OvGlow));
        // Schürhaken und Schaufel an der Wange
        l.Add(new(14, 2.2f, 13, 14.35f, 9.8f, 13.35f, grate));
        l.Add(new(14.9f, 2.2f, 13, 15.25f, 9.8f, 13.35f, grate));
        l.Add(new(14.7f, 1, 13, 15.45f, 2.4f, 13.4f, grate));
        l.Add(new(13.8f, 9.4f, 13, 15.45f, 9.75f, 13.6f, BlockRegistry.TileSteamBrass));
        return l;

        static int StSootBrick(int style) => OvSoot;
    }

    // ---------------- Radio ----------------

    private static List<ModelBox> RadioShape(int style, bool on)
    {
        var l = new List<ModelBox>();
        int dial = Hs(on ? House.TileDialOn : House.TileDialOff), brass = BlockRegistry.TileSteamBrass, cream = Hs(House.TilePorcelain);
        if (style == 0) // Tischradio: Bakelit mit runden Schultern, Stoffbespannung, Skala, zwei Knöpfe
        {
            int shell = Hs(House.TileBakelite);
            l.Add(new(1.4f, 0.4f, 4, 14.6f, 7.4f, 11.4f, shell));
            l.Add(new(1.8f, 7.4f, 4.2f, 14.2f, 8.3f, 11.2f, shell));
            l.Add(new(2.8f, 8.3f, 4.6f, 13.2f, 8.9f, 10.8f, shell));
            foreach (float x in (float[])[2, 12.6f]) l.Add(new(x, 0, 4.6f, x + 1.4f, 0.4f, 10.8f, Hs(House.TilePlastic)));
            l.Add(new(2, 1.2f, 11.4f, 8.6f, 7.4f, 11.6f, Hs(House.TileSpeaker)));
            for (int i = 0; i < 4; i++) l.Add(new(2.6f + i * 1.65f, 1.1f, 11.5f, 3 + i * 1.65f, 7.5f, 11.95f, shell)); // Stege
            l.Add(new(1.8f, 7.3f, 11.4f, 8.8f, 7.7f, 11.9f, brass));
            l.Add(new(1.8f, 0.9f, 11.4f, 8.8f, 1.3f, 11.9f, brass));
            l.Add(new(9, 4.2f, 11.4f, 14.2f, 7.5f, 11.7f, brass));
            l.Add(Sheet(9.3f, 4.5f, 11.7f, 13.9f, 7.2f, 11.85f, dial));
            foreach (float x in (float[])[10.3f, 12.9f])
            {
                DiscZ(l, x, 2.4f, 1, 11.4f, 12.7f, cream);
                l.Add(new(x - 0.12f, 2.6f, 12.7f, x + 0.12f, 3.3f, 12.8f, shell));
            }
            return l;
        }
        // Kofferradio: Blech und Lack, Tragegriff, ausgezogene Antenne
        int body = Hs(House.TileGlaze + 1), chrome = Hs(House.TileChrome);
        l.Add(new(2, 0.4f, 5, 14, 7.6f, 10.4f, body));
        l.Add(new(1.7f, 0.2f, 5.3f, 2.4f, 7.8f, 10.1f, chrome));
        l.Add(new(13.6f, 0.2f, 5.3f, 14.3f, 7.8f, 10.1f, chrome));
        l.Add(new(2.7f, 1, 10.4f, 8.4f, 6.9f, 10.7f, chrome));
        for (int i = 0; i < 7; i++) l.Add(new(3, 1.35f + i * 0.78f, 10.7f, 8.1f, 1.75f + i * 0.78f, 10.95f, Hs(House.TilePlastic)));
        l.Add(new(8.8f, 3.9f, 10.4f, 13.3f, 6.9f, 10.65f, chrome));
        l.Add(Sheet(9.05f, 4.2f, 10.65f, 13.05f, 6.6f, 10.8f, dial));
        foreach (float x in (float[])[9.8f, 12.2f]) DiscZ(l, x, 2.2f, 0.9f, 10.4f, 11.5f, cream);
        foreach (float x in (float[])[3.2f, 12.2f]) l.Add(new(x, 7.6f, 7.4f, x + 0.6f, 10, 8, chrome));
        l.Add(new(3.2f, 9.9f, 7.2f, 12.8f, 10.6f, 8.2f, Hs(House.TilePlastic)));
        l.Add(new(13.1f, 7.6f, 5.6f, 13.45f, 15.4f, 5.95f, chrome, RotZ: 16, Ox: 13.2f, Oy: 7.6f, Oz: 5.8f));
        l.Add(new(12.95f, 15.2f, 5.45f, 13.6f, 15.8f, 6.1f, chrome, RotZ: 16, Ox: 13.2f, Oy: 7.6f, Oz: 5.8f));
        return l;
    }

    // ---------------- Ventilatoren ----------------

    private static List<ModelBox> CeilingFanShape(int style)
    {
        int metal = style == 0 ? BlockRegistry.TileSteamBrass : Hs(House.TileSteel);
        var l = new List<ModelBox>();
        Octo(l, 8, 8, 2.2f, 14.8f, 16, metal);
        Octo(l, 8, 8, 1.3f, 14, 15, metal);
        Round(l, 8, 8, 0.45f, 11, 14.2f, metal);
        Octo(l, 8, 8, 1.5f, 11.2f, 12.1f, metal);
        Octo(l, 8, 8, 2.7f, 10, 11.4f, metal);
        Octo(l, 8, 8, 2.2f, 8.3f, 9.1f, metal);
        Octo(l, 8, 8, 1.2f, 7.4f, 8.4f, metal);
        l.Add(new(9.4f, 4.4f, 7.9f, 9.6f, 7.8f, 8.1f, BlockRegistry.TileSteamBrass)); // Zugkette
        l.Add(new(9.25f, 3.7f, 7.75f, 9.75f, 4.5f, 8.25f, BlockRegistry.TileSteamBrass));
        return l;
    }

    /// <summary>Vier Flügel an Auslegern, leicht angestellt, um die Hochachse.</summary>
    private static List<ModelBox> CeilingFanRotor(int style)
    {
        int metal = style == 0 ? BlockRegistry.TileSteamBrass : Hs(House.TileSteel), blade = style == 0 ? HomeIds.WoodTile(5) : Hs(House.TileSteel);
        var l = new List<ModelBox>();
        Octo(l, 0, 0, 2.4f, -0.35f, 0.65f, metal);
        var one = new List<ModelBox>
        {
            new(-0.45f, -0.1f, 1.8f, 0.45f, 0.25f, 4.4f, metal),
            new(-1.5f, -0.1f, 3.9f, 1.5f, 0.2f, 13.2f, blade, Grain: 2),
            new(-1.1f, -0.1f, 13.2f, 1.1f, 0.2f, 13.8f, blade, Grain: 2),
        };
        one = Tipped(one, 0, 0, 11, 0, 0, 0);
        for (int k = 0; k < 4; k++) l.AddRange(Tipped(one, 0, k * 90, 0, 0, 0, 0));
        return l;
    }

    /// <summary>Tischventilator auf hohem Fuß: runde Platte, Rohr, Motorgehäuse, Drahtkorb.</summary>
    private static List<ModelBox> StandFanShape(bool on)
    {
        int mint = Hs(House.TileGlaze + 1), chrome = Hs(House.TileChrome);
        var l = new List<ModelBox>();
        Octo(l, 8, 7.4f, 4, 0, 0.9f, mint);
        Octo(l, 8, 7.4f, 2.6f, 0.8f, 1.7f, mint);
        Round(l, 8, 7.4f, 0.55f, 1.6f, 9.6f, chrome);
        for (int i = 0; i < 3; i++) l.Add(new(6.7f + i, 0.9f, 10, 7.4f + i, 1.35f, 10.7f, i == 0 ? StRed : Hs(House.TilePorcelain)));
        l.Add(new(9.9f, 0.95f, 9.6f, 10.4f, 1.3f, 10.1f, ElTile(on ? ElLensOn : ElLensOff)));
        l.Add(new(7.2f, 8.6f, 6.4f, 8.8f, 10, 8, mint));
        DiscZ(l, 8, 11, 1.9f, 4.6f, 8.4f, mint);
        DiscZ(l, 8, 11, 1.2f, 3.8f, 4.9f, chrome);
        // Korb: zwei Reifen vorn und hinten, Speichen
        var cage = new List<ModelBox>();
        ElRing(cage, 4.9f, 0.3f, 8.1f, 8.4f, chrome);
        ElRing(cage, 4.9f, 0.3f, 10.7f, 11, chrome);
        ElRing(cage, 3.2f, 0.18f, 11, 11.2f, chrome);
        for (int k = 0; k < 12; k++)
        {
            cage.Add(new(-0.09f, 0.7f, 11.05f, 0.09f, 4.8f, 11.2f, chrome, RotZ: k * 30));
            cage.Add(new(-0.09f, 1.6f, 8, 0.09f, 4.8f, 8.15f, chrome, RotZ: k * 30));
            cage.Add(new(-0.09f, 4.65f, 8.3f, 0.09f, 4.85f, 10.8f, chrome, RotZ: k * 30));
        }
        l.AddRange(cage.Select(b => Moved(b, 8, 11, 0)));
        DiscZ(l, 8, 11, 0.95f, 10.9f, 11.6f, mint);
        return l;
    }

    private static List<ModelBox> StandFanRotor()
    {
        var l = new List<ModelBox>();
        DiscZ(l, 0, 0, 0.9f, -0.7f, 0.7f, Hs(House.TileChrome));
        for (int k = 0; k < 4; k++)
        {
            var blade = new List<ModelBox> { new(-1.3f, 0.7f, -0.08f, 1.3f, 3.6f, 0.12f, Hs(House.TileSteel)), new(-0.9f, 3.6f, -0.08f, 0.9f, 4.3f, 0.12f, Hs(House.TileSteel)) };
            l.AddRange(Tipped(Tipped(blade, 0, 24, 0, 0, 0, 0), 0, 0, k * 90, 0, 0, 0));
        }
        return l;
    }
}
