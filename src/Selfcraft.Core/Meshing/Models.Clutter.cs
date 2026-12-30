using Selfcraft.Core.Gen;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Ruinen-Zierat (<see cref="Clutter"/>). Alle Stücke sind bei Blickrichtung 0 gebaut: vorn ist +Z (zum Betrachter), hinten −Z, wo auch die Wand steht.
/// Gedreht wird mit <see cref="WreckQuarter"/>. Morsch und wiederhergestellt sehen gleich aus, nur Lampen und Feuerschalen leuchten erst wiederhergestellt.
/// Die Flammen zeichnet das Spiel (<see cref="Flames"/>, Fußpunkte in <see cref="ClutterPiece.Flames"/>).
/// </summary>
public static partial class Models
{
    private static int Ck(int k) => Clutter.Tile(k);

    private static IReadOnlyList<ModelBox> ClutterModel(ushort id)
    {
        var list = new List<ModelBox>();
        ClutterShape(list, Clutter.PieceOf(id)!.Key, Clutter.IsRepaired(id));
        // die Funde haben viele dünne Teile dicht beieinander: Separate allein trennt sie nicht
        return Fitted(WreckQuarter(Clutter.IndexOf(id) < Clutter.FirstCount ? list : [.. SeparateThin(list)], Clutter.FacingOf(id)));
    }

    // ---------------- Bausteine ----------------

    private static void Cb(List<ModelBox> l, float x0, float y0, float z0, float x1, float y1, float z1, int tile, int grain = -1) =>
        l.Add(new(x0, y0, z0, x1, y1, z1, Ck(tile), Grain: grain));

    /// <summary>Kasten, um seine Mitte gekippt und gedreht.</summary>
    private static void Ct(List<ModelBox> l, float x0, float y0, float z0, float x1, float y1, float z1, int tile, float rx = 0, float ry = 0, float rz = 0, int grain = -1) =>
        l.Add(new(x0, y0, z0, x1, y1, z1, Ck(tile), RotX: rx, RotY: ry, RotZ: rz, Ox: (x0 + x1) / 2, Oy: (y0 + y1) / 2, Oz: (z0 + z1) / 2, Grain: grain));

    /// <summary>Stab von a nach b, so dick wie <paramref name="t"/>: für schräge Beine, Streben, Seile und Ketten.</summary>
    private static void Rod3(List<ModelBox> l, float ax, float ay, float az, float bx, float by, float bz, float t, int tile)
    {
        float dx = bx - ax, dy = by - ay, dz = bz - az, len = MathF.Sqrt(dx * dx + dy * dy + dz * dz), flat = MathF.Sqrt(dx * dx + dz * dz), h = t / 2;
        // der Kasten liegt längs +Z ab a, wird um X angehoben und um Y gedreht
        float up = MathF.Atan2(dy, flat) * 180 / MathF.PI, turn = MathF.Atan2(dx, dz) * 180 / MathF.PI;
        l.Add(new(ax - h, ay - h, az, ax + h, ay + h, az + len, Ck(tile), RotX: -up, RotY: turn, Ox: ax, Oy: ay, Oz: az, Grain: 2));
    }

    /// <summary>Stehender runder Körper um (cx, cz).</summary>
    private static void Disk(List<ModelBox> l, float cx, float cz, float y0, float y1, float r, int tile, int top = -1) =>
        SteamRound(l, 1, y0, y1, cx, cz, r, Ck(tile), -1, top < 0 ? -1 : Ck(top));

    /// <summary>Körper aus übereinandergestapelten runden Lagen: (bis Höhe, Halbmesser), beginnend bei <paramref name="y"/>.</summary>
    private static float Turned(List<ModelBox> l, float cx, float cz, float y, int tile, params (float H, float R)[] layers)
    {
        foreach (var (h, r) in layers)
        {
            Disk(l, cx, cz, y, y + h, r, tile);
            y += h;
        }
        return y;
    }

    /// <summary>Reifen in der X-Y-Ebene (Rad, Ring) um (cx, cy) mit Halbmesser r, aus zwölf Stücken.</summary>
    private static void RimXY(List<ModelBox> l, float cx, float cy, float z0, float z1, float r, float w, int tile)
    {
        float half = r * 0.29f;
        for (int i = 0; i < 12; i++)
            l.Add(new(cx - half, cy + r - w, z0, cx + half, cy + r, z1, Ck(tile), RotZ: i * 30, Ox: cx, Oy: cy, Oz: z0, Grain: 0));
    }

    /// <summary>Waagerechter Reifen um (cx, cz) in Höhe y0 bis y1.</summary>
    private static void RimXZ(List<ModelBox> l, float cx, float cz, float y0, float y1, float r, float w, int tile)
    {
        float half = r * 0.43f;
        for (int i = 0; i < 8; i++)
            l.Add(new(cx - half, y0, cz + r - w, cx + half, y1, cz + r, Ck(tile), RotY: i * 45, Ox: cx, Oy: y0, Oz: cz));
    }

    /// <summary>Kette senkrecht von y0 bis y1, die Glieder abwechselnd quer.</summary>
    private static void Chain(List<ModelBox> l, float x, float z, float y0, float y1, int tile = Clutter.TileIron, float w = 1.2f)
    {
        int n = 0;
        for (float y = y0; y < y1 - 0.5f; y += 1.6f, n++)
        {
            float top = System.Math.Min(y1, y + 2);
            float ax = n % 2 == 0 ? w : 0.35f, az = n % 2 == 0 ? 0.35f : w;
            if (n % 2 == 0)
            {
                Cb(l, x - ax, y, z - az, x - ax + 0.45f, top, z + az, tile);
                Cb(l, x + ax - 0.45f, y, z - az, x + ax, top, z + az, tile);
            }
            else
            {
                Cb(l, x - ax, y, z - az, x + ax, top, z - az + 0.45f, tile);
                Cb(l, x - ax, y, z + az - 0.45f, x + ax, top, z + az, tile);
            }
            Cb(l, x - ax, top - 0.45f, z - az, x + ax, top, z + az, tile);
        }
    }

    /// <summary>Kiste: Bretterwände mit Eckleisten und Querlatte, wahlweise offen.</summary>
    private static void CrateBox(List<ModelBox> l, float x0, float y0, float z0, float x1, float y1, float z1, bool open = false)
    {
        const float e = 1.2f, w = 0.4f;
        if (open)
        {
            Cb(l, x0 + w, y0, z0 + w, x1 - w, y0 + 1, z1 - w, Clutter.TilePale, 0);
            Cb(l, x0 + w, y0 + 1, z0 + w, x1 - w, y1 - 0.5f, z0 + w + 0.8f, Clutter.TilePale, 0);
            Cb(l, x0 + w, y0 + 1, z1 - w - 0.8f, x1 - w, y1 - 0.5f, z1 - w, Clutter.TilePale, 0);
            Cb(l, x0 + w, y0 + 1, z0 + w + 0.8f, x0 + w + 0.8f, y1 - 0.5f, z1 - w - 0.8f, Clutter.TilePale, 2);
            Cb(l, x1 - w - 0.8f, y0 + 1, z0 + w + 0.8f, x1 - w, y1 - 0.5f, z1 - w - 0.8f, Clutter.TilePale, 2);
        }
        else Cb(l, x0 + w, y0 + w, z0 + w, x1 - w, y1 - w, z1 - w, Clutter.TilePale, 0);
        foreach (float x in new[] { x0, x1 - e })
        foreach (float z in new[] { z0, z1 - e })
            Cb(l, x, y0, z, x + e, y1, z + e, Clutter.TileOak, 1); // Eckpfosten
        foreach (float y in new[] { y0, y1 - e })
        {
            Cb(l, x0 + e, y, z0, x1 - e, y + e, z0 + e, Clutter.TileOak, 0);
            Cb(l, x0 + e, y, z1 - e, x1 - e, y + e, z1, Clutter.TileOak, 0);
            Cb(l, x0, y, z0 + e, x0 + e, y + e, z1 - e, Clutter.TileOak, 2);
            Cb(l, x1 - e, y, z0 + e, x1, y + e, z1 - e, Clutter.TileOak, 2);
        }
        float len = MathF.Sqrt((x1 - x0 - 2 * e) * (x1 - x0 - 2 * e) + (y1 - y0 - 2 * e) * (y1 - y0 - 2 * e));
        float angle = MathF.Atan2(y1 - y0 - 2 * e, x1 - x0 - 2 * e) * 180 / MathF.PI, mx = (x0 + x1) / 2, my = (y0 + y1) / 2;
        Ct(l, mx - len / 2, my - 0.55f, z1 - 0.45f, mx + len / 2, my + 0.55f, z1 - 0.1f, Clutter.TileOak, rz: angle, grain: 0); // Diagonale vorn
    }

    /// <summary>Fass aus Dauben mit Bauch und zwei bis drei Reifen.</summary>
    private static void CaskUpright(List<ModelBox> l, float cx, float cz, float y, float r, float h, int hoop = Clutter.TileIron)
    {
        Disk(l, cx, cz, y, y + h * 0.18f, r * 0.84f, Clutter.TileOak, Clutter.TileButt);
        Disk(l, cx, cz, y + h * 0.18f, y + h * 0.82f, r, Clutter.TileOak);
        Disk(l, cx, cz, y + h * 0.82f, y + h, r * 0.84f, Clutter.TileOak, Clutter.TileButt);
        foreach (float at in new[] { 0.08f, 0.3f, 0.7f, 0.9f })
            Disk(l, cx, cz, y + h * at - 0.45f, y + h * at + 0.45f, (at is < 0.18f or > 0.82f ? r * 0.84f : r) + 0.25f, hoop);
    }

    /// <summary>Bauchiger Topf: Fuß, Bauch, Hals und Rand.</summary>
    private static void Pot(List<ModelBox> l, float cx, float y, float cz, float r, float h, int tile)
    {
        // Dünne Lagen reichen nach unten in die darunter: Scheiben unter einem halben Pixel kann Separate nicht mehr trennen, sie flimmerten
        void Layer(float from, float to, float radius) =>
            Disk(l, cx, cz, y + System.Math.Max(0, System.Math.Min(h * from, h * to - 0.5f)), y + System.Math.Max(h * to, 0.5f), radius, tile);
        if (h < 3) // Töpfchen: drei Lagen genügen
        {
            Layer(0, 0.3f, r * 0.75f);
            Layer(0.3f, 0.72f, r);
            Layer(0.72f, 1, r * 0.7f);
        }
        else
        {
            Layer(0, 0.12f, r * 0.62f);
            Layer(0.12f, 0.3f, r * 0.85f);
            Layer(0.3f, 0.66f, r);
            Layer(0.66f, 0.8f, r * 0.82f);
            Layer(0.8f, 0.9f, r * 0.55f);
            Layer(0.9f, 1, r * 0.7f);
        }
        Disk(l, cx, cz, y + h - 0.3f, y + h + 0.2f, r * 0.45f, Clutter.TileDark); // die dunkle Öffnung
    }

    /// <summary>Verschnürter Sack mit Zipfel.</summary>
    private static void SackShape(List<ModelBox> l, float cx, float y, float cz, float rx, float h, float rz, float turn = 0)
    {
        void Part(float hx, float y0, float y1, float hz) =>
            l.Add(new(cx - hx, y0, cz - hz, cx + hx, y1, cz + hz, Ck(Clutter.TileCanvas), RotY: turn, Ox: cx, Oy: y, Oz: cz));
        Part(rx * 0.85f, y, y + h * 0.12f, rz * 0.85f);
        Part(rx, y + h * 0.12f, y + h * 0.55f, rz);
        Part(rx * 0.86f, y + h * 0.55f, y + h * 0.72f, rz * 0.86f);
        Part(rx * 0.55f, y + h * 0.72f, y + h * 0.82f, rz * 0.55f);
        Part(rx * 0.3f, y + h * 0.82f, y + h * 0.9f, rz * 0.3f);
        Disk(l, cx, cz, y + h * 0.82f, y + h * 0.86f, System.Math.Min(rx, rz) * 0.4f, Clutter.TileRope);
        Part(rx * 0.45f, y + h * 0.9f, y + h, rz * 0.4f);
    }

    /// <summary>Liegendes Buch: Deckel, Seitenblock und Rücken an der linken Seite.</summary>
    private static void Book(List<ModelBox> l, float cx, float y, float cz, float w, float h, float d, int cover, float turn)
    {
        void Part(float x0, float y0, float z0, float x1, float y1, float z1, int tile) =>
            l.Add(new(cx + x0, y0, cz + z0, cx + x1, y1, cz + z1, Ck(tile), RotY: turn, Ox: cx, Oy: y, Oz: cz));
        Part(-w / 2, y, -d / 2, w / 2, y + 0.4f, d / 2, cover);
        Part(-w / 2, y + h - 0.4f, -d / 2, w / 2, y + h, d / 2, cover);
        Part(-w / 2, y + 0.4f, -d / 2, -w / 2 + 0.6f, y + h - 0.4f, d / 2, cover);
        Part(-w / 2 + 0.6f, y + 0.4f, -d / 2 + 0.3f, w / 2 - 0.3f, y + h - 0.4f, d / 2 - 0.3f, Clutter.TilePaper);
    }

    /// <summary>Vier gerade Beine unter einer Platte.</summary>
    private static void Legs(List<ModelBox> l, float x0, float z0, float x1, float z1, float h, float w, int tile)
    {
        foreach (float x in new[] { x0, x1 - w })
        foreach (float z in new[] { z0, z1 - w })
            Cb(l, x, 0, z, x + w, h, z + w, tile, 1);
    }

    /// <summary>Lose Brocken, gewürfelt: <paramref name="seed"/> legt fest, wo jeder liegt und wie er gedreht ist.</summary>
    private static void Scatter(List<ModelBox> l, int seed, int count, float x0, float z0, float x1, float z1, float min, float max, float heap, params int[] tiles)
    {
        double U(int i, int k) => Hashing.Unit(seed, i, k, 3);
        for (int i = 0; i < count; i++)
        {
            float s = min + (float)U(i, 0) * (max - min), h = s * (0.45f + (float)U(i, 1) * 0.5f);
            float cx = x0 + s / 2 + (float)U(i, 2) * (x1 - x0 - s), cz = z0 + s / 2 + (float)U(i, 3) * (z1 - z0 - s);
            float mid = MathF.Max(0, 1 - (MathF.Abs(cx - (x0 + x1) / 2) + MathF.Abs(cz - (z0 + z1) / 2)) / ((x1 - x0) / 2 + (z1 - z0) / 2));
            float y = i % 3 == 0 ? 0 : heap * mid * (float)(0.4 + U(i, 4) * 0.6); // jedes dritte liegt unten auf
            Ct(l, cx - s / 2, y, cz - s / 2, cx + s / 2, y + h, cz + s / 2, tiles[i % tiles.Length], (float)(U(i, 5) - 0.5) * 24, (float)U(i, 6) * 90, (float)(U(i, 7) - 0.5) * 24);
        }
    }

    /// <summary>Ein Knochen mit dicken Enden.</summary>
    private static void Bone(List<ModelBox> l, float cx, float y, float cz, float len, float turn, float tilt = 0)
    {
        void Part(float x0, float y0, float z0, float x1, float y1, float z1) =>
            l.Add(new(cx + x0, y + y0, cz + z0, cx + x1, y + y1, cz + z1, Ck(Clutter.TileBone), RotY: turn, RotZ: tilt, Ox: cx, Oy: y, Oz: cz));
        Part(-len / 2, 0.15f, -0.35f, len / 2, 0.85f, 0.35f);
        foreach (float x in new[] { -len / 2 - 0.5f, len / 2 - 0.5f })
        {
            Part(x, 0, -0.85f, x + 1, 0.95f, -0.1f);
            Part(x, 0, 0.1f, x + 1, 0.95f, 0.85f);
        }
    }

    private static void Skull(List<ModelBox> l, float cx, float y, float cz)
    {
        Cb(l, cx - 2, y + 0.9f, cz - 2.2f, cx + 2, y + 3.8f, cz + 1.4f, Clutter.TileBone);
        Cb(l, cx - 1.5f, y + 3.8f, cz - 1.7f, cx + 1.5f, y + 4.4f, cz + 0.9f, Clutter.TileBone);
        Cb(l, cx - 1.6f, y, cz - 0.6f, cx + 1.6f, y + 0.9f, cz + 2, Clutter.TileBone); // Kiefer
        Cb(l, cx - 1.6f, y + 0.9f, cz + 1.4f, cx + 1.6f, y + 2.4f, cz + 2, Clutter.TileBone);
        foreach (float x in new[] { -1.3f, 0.4f }) Cb(l, cx + x, y + 2, cz + 1.9f, cx + x + 0.9f, y + 3, cz + 2.2f, Clutter.TileDark); // Augen
        Cb(l, cx - 0.3f, y + 1.3f, cz + 1.9f, cx + 0.3f, y + 1.9f, cz + 2.2f, Clutter.TileDark);
    }

    // ---------------- Die Stücke ----------------

    private static void ClutterShape(List<ModelBox> l, string key, bool lit)
    {
        switch (key)
        {
            case "stall_counter": Counter(l); break;
            case "stall_counter_cloth":
                Counter(l);
                Cb(l, 0.2f, 13, 2.9f, 15.8f, 13.3f, 13.1f, Clutter.TileRed);
                Cb(l, 1.5f, 5.5f, 12.95f, 14.5f, 13, 13.3f, Clutter.TileRed);
                for (float x = 1.5f; x < 14.4f; x += 2.6f) Cb(l, x + 0.3f, 4.4f, 12.95f, x + 2, 5.5f, 13.25f, Clutter.TileRed); // Zacken
                Cb(l, 1.5f, 6.6f, 13.05f, 14.5f, 7.2f, 13.4f, Clutter.TileGold);
                break;
            case "goods_table": GoodsTable(l); break;
            case "vegetable_stand": VegetableStand(l); break;
            case "pottery_stand": PotteryStand(l); break;
            case "awning_red": Awning(l, Clutter.TileStripeRed); break;
            case "awning_blue": Awning(l, Clutter.TileStripeBlue); break;
            case "awning_canvas":
                Awning(l, Clutter.TileCanvas);
                l.Add(new(3, 14.3f, 4, 7, 14.55f, 9, Ck(Clutter.TileLeather), RotX: 12, Ox: 8, Oy: 14, Oz: 8)); // Flicken
                l.Add(new(10, 14.3f, 9, 13, 14.55f, 12.5f, Ck(Clutter.TileRed), RotX: 12, Ox: 8, Oy: 14, Oz: 8));
                break;
            case "awning_pelt":
                AwningFrame(l);
                for (int i = 0; i < 3; i++)
                {
                    float x0 = i * 5.2f, lift = i % 2 * 0.35f;
                    l.Add(new(x0, 13.7f + lift, 0, x0 + 5.6f, 14.5f + lift, 15.4f + (i == 1 ? 1 : 0), Ck(Clutter.TileFur), RotX: 12, Ox: 8, Oy: 14, Oz: 8));
                    l.Add(new(x0 + 1.4f, 13.7f + lift, 15.4f, x0 + 3.8f, 14.3f + lift, 16.4f, Ck(Clutter.TileFur), RotX: 12, Ox: 8, Oy: 14, Oz: 8));
                }
                break;
            case "awning_wood":
                AwningFrame(l);
                for (int i = 0; i < 5; i++)
                    l.Add(new(i * 3.2f + 0.1f, 13.6f + i % 2 * 0.3f, 0, i * 3.2f + 3, 14.5f + i % 2 * 0.3f, 16.2f - i % 3 * 0.8f, Ck(Clutter.TileOak), RotX: 12, Ox: 8, Oy: 14, Oz: 8, Grain: 2));
                foreach (float z in new[] { 3f, 12f })
                    l.Add(new(0, 14.6f, z, 16, 15.3f, z + 1.2f, Ck(Clutter.TileDark), RotX: 12, Ox: 8, Oy: 14, Oz: 8, Grain: 0));
                break;
            case "stall_post":
                Cb(l, 6, 0, 6, 10, 1.4f, 10, Clutter.TileDark);
                Cb(l, 7, 1.4f, 7, 9, 16, 9, Clutter.TileOak, 1);
                Cb(l, 6.6f, 14.4f, 6.6f, 9.4f, 15.2f, 9.4f, Clutter.TileIron);
                Cb(l, 9, 12, 7.5f, 12.4f, 13, 8.5f, Clutter.TileDark, 0); // Haken
                Rod3(l, 12, 12, 8, 10.4f, 9, 6.4f, 0.4f, Clutter.TileRope);
                Rod3(l, 12, 12, 8, 13.6f, 9, 9.6f, 0.4f, Clutter.TileRope);
                Turned(l, 12, 8, 5.4f, Clutter.TileStraw, (0.6f, 1.9f), (1.4f, 2.4f), (1.2f, 2.7f));
                RimXZ(l, 12, 8, 8.4f, 9.2f, 2.9f, 0.7f, Clutter.TileRope);
                Disk(l, 12, 8, 8.4f, 9.4f, 1.9f, Clutter.TileFruit);
                break;
            case "stall_sign":
                Cb(l, 1.6f, 13.8f, 0.4f, 14.4f, 14.8f, 1.6f, Clutter.TileIron);
                foreach (float x in new[] { 4f, 11.2f }) Chain(l, x + 0.4f, 1.5f, 12, 14.4f, Clutter.TileIron, 0.6f);
                Cb(l, 2.4f, 4, 1, 13.6f, 12, 2, Clutter.TilePale, 0);
                Cb(l, 2, 3.2f, 0.9f, 14, 4.2f, 2.4f, Clutter.TileDark, 0);
                Cb(l, 2, 11.8f, 0.9f, 14, 12.8f, 2.4f, Clutter.TileDark, 0);
                Cb(l, 2, 4.2f, 0.9f, 3, 11.8f, 2.4f, Clutter.TileDark, 1);
                Cb(l, 13, 4.2f, 0.9f, 14, 11.8f, 2.4f, Clutter.TileDark, 1);
                // gemalter Krug und ein Laib
                Cb(l, 4.6f, 5.4f, 2, 7.6f, 8.4f, 2.3f, Clutter.TileRed);
                Cb(l, 5.3f, 8.4f, 2, 6.9f, 9.6f, 2.3f, Clutter.TileRed);
                Cb(l, 7.6f, 6.6f, 2, 8.3f, 8.2f, 2.25f, Clutter.TileRed);
                Cb(l, 9, 5.6f, 2, 12.4f, 7.2f, 2.3f, Clutter.TileGold);
                Cb(l, 9.5f, 7.2f, 2, 11.9f, 8.2f, 2.3f, Clutter.TileGold);
                foreach (float x in new[] { 9.8f, 10.8f }) Cb(l, x, 6, 2.2f, x + 0.35f, 7.8f, 2.45f, Clutter.TileDark);
                break;
            case "market_scale":
                Turned(l, 8, 8, 0, Clutter.TileDark, (0.9f, 3), (0.5f, 2));
                Cb(l, 7.5f, 1.4f, 7.5f, 8.5f, 11.6f, 8.5f, Clutter.TileBrass);
                Cb(l, 7.1f, 11.6f, 7.1f, 8.9f, 13, 8.9f, Clutter.TileBrass);
                Rod3(l, 2.5f, 10.8f, 8, 13.5f, 12.2f, 8, 0.7f, Clutter.TileBrass);
                foreach (var (x, y, pan) in new[] { (3f, 10.9f, 4.6f), (13f, 12.1f, 6.4f) })
                {
                    Rod3(l, x, y, 8, x - 1.9f, pan + 0.5f, 6.6f, 0.25f, Clutter.TileIron);
                    Rod3(l, x, y, 8, x + 1.9f, pan + 0.5f, 6.6f, 0.25f, Clutter.TileIron);
                    Rod3(l, x, y, 8, x, pan + 0.5f, 10.2f, 0.25f, Clutter.TileIron);
                    Disk(l, x, 8, pan, pan + 0.5f, 2.3f, Clutter.TileBrass);
                }
                Cb(l, 2, 5.1f, 7.2f, 3.8f, 6.2f, 8.8f, Clutter.TileIron); // ein Gewicht
                break;

            // ---------------- Licht ----------------
            case "lantern_rusty":
                LanternShape(l, 8, 8, 1.2f, Clutter.TileRust, lit);
                Cb(l, 7.6f, 10.6f, 7.6f, 8.4f, 11.4f, 8.4f, Clutter.TileRust);
                RimXY(l, 8, 11.2f, 7.7f, 8.3f, 1.4f, 0.4f, Clutter.TileRust);
                foreach (float x in new[] { 4.6f, 10.4f }) Cb(l, x, 0, 4.6f, x + 1, 1.2f, 11.4f, Clutter.TileRust);
                break;
            case "lantern_hanging":
                LanternShape(l, 8, 8, 5.2f, Clutter.TileIron, lit);
                Chain(l, 8, 8, 13.8f, 15.2f, Clutter.TileIron, 0.8f);
                Cb(l, 6.6f, 15, 6.6f, 9.4f, 16, 9.4f, Clutter.TileIron);
                break;
            case "lantern_wall":
                Cb(l, 6.4f, 6, 0, 9.6f, 15, 0.8f, Clutter.TileIron);
                Cb(l, 7.5f, 14, 0.8f, 8.5f, 14.8f, 6.6f, Clutter.TileIron);
                Rod3(l, 8, 9.5f, 0.6f, 8, 14, 4.8f, 0.6f, Clutter.TileIron);
                LanternShape(l, 8, 6, 5.2f, Clutter.TileIron, lit);
                break;
            case "chandelier":
                Chain(l, 8, 8, 11.6f, 16, Clutter.TileIron, 1);
                Disk(l, 8, 8, 10.6f, 11.8f, 1.4f, Clutter.TileIron);
                RimXZ(l, 8, 8, 6.6f, 7.8f, 6.2f, 0.9f, Clutter.TileIron);
                for (int i = 0; i < 6; i++)
                {
                    float a = i * MathF.PI / 3, x = 8 + 5.5f * MathF.Cos(a), z = 8 + 5.5f * MathF.Sin(a);
                    Disk(l, x, z, 7.4f, 8.2f, 1.2f, Clutter.TileIron);
                    Candle(l, x, 8.2f, z, 1.6f, 1.2f);
                    if (i % 2 == 0) Rod3(l, x, 7.6f, z, 8, 11, 8, 0.45f, Clutter.TileIron);
                    else Rod3(l, x, 7.2f, z, 8, 7.2f, 8, 0.5f, Clutter.TileIron);
                }
                Disk(l, 8, 8, 5.4f, 7.8f, 1, Clutter.TileIron);
                Disk(l, 8, 8, 4.4f, 5.4f, 0.6f, Clutter.TileIron);
                break;
            case "chandelier_broken":
            {
                var ring = new List<ModelBox>();
                RimXZ(ring, 8, 8, 0.6f, 1.8f, 6.2f, 0.9f, Clutter.TileRust);
                for (int i = 0; i < 4; i++) Rod3(ring, 8 + 5.5f * MathF.Cos(i * 2.1f), 1.2f, 8 + 5.5f * MathF.Sin(i * 2.1f), 8, 1.4f, 8, 0.5f, Clutter.TileRust);
                l.AddRange(Tipped(ring, 7, 0, -6, 8, 1, 8, 0, 0.4f, 0));
                Disk(l, 8, 8, 0, 2.4f, 1.3f, Clutter.TileRust);
                Chain(l, 3.6f, 10.5f, 0, 3, Clutter.TileRust, 0.8f);
                Ct(l, 11, 0, 3, 14.6f, 1.2f, 4.2f, Clutter.TileBone, ry: 34);
                Ct(l, 2.4f, 0, 2.8f, 5.6f, 1.2f, 4, Clutter.TileBone, ry: -52);
                Ct(l, 10, 1.6f, 11.6f, 11.2f, 4.6f, 12.8f, Clutter.TileBone, rz: 18);
                break;
            }
            case "candelabra":
                Turned(l, 8, 8, 0, Clutter.TileBrass, (0.6f, 2.6f), (0.6f, 1.6f), (1, 0.8f));
                Cb(l, 7.5f, 2.2f, 7.5f, 8.5f, 10, 8.5f, Clutter.TileBrass);
                Disk(l, 8, 8, 4.6f, 5.8f, 1.1f, Clutter.TileBrass);
                Cb(l, 3.6f, 7, 7.6f, 12.4f, 7.8f, 8.4f, Clutter.TileBrass);
                foreach (float x in new[] { 4f, 8f, 12f })
                {
                    float top = x == 8 ? 10 : 8.2f;
                    if (x != 8) Cb(l, x - 0.4f, 7.8f, 7.6f, x + 0.4f, top, 8.4f, Clutter.TileBrass);
                    Disk(l, x, 8, top, top + 0.6f, 1.3f, Clutter.TileBrass);
                    Candle(l, x, top + 0.6f, 8, x == 8 ? 2.4f : 2.2f, 1.2f);
                }
                break;
            case "candlestick_tall":
                for (int i = 0; i < 3; i++)
                {
                    float a = i * MathF.Tau / 3 + 0.5f;
                    Rod3(l, 8 + 3 * MathF.Cos(a), 0.4f, 8 + 3 * MathF.Sin(a), 8, 2.8f, 8, 0.8f, Clutter.TileIron);
                }
                Cb(l, 7.5f, 2.2f, 7.5f, 8.5f, 12.6f, 8.5f, Clutter.TileIron);
                Disk(l, 8, 8, 6, 7, 1, Clutter.TileBrass);
                Disk(l, 8, 8, 12.6f, 13.4f, 2, Clutter.TileBrass);
                Candle(l, 8, 13.4f, 8, 2.2f, 1.6f);
                break;
            case "candle_stubs":
                Cb(l, 4.2f, 0, 5.6f, 10.6f, 0.45f, 9.2f, Clutter.TileBone); // verlaufenes Wachs, jede Lage etwas anders dick
                Cb(l, 5.6f, 0, 4.2f, 9.2f, 0.62f, 10.6f, Clutter.TileBone);
                Cb(l, 8.2f, 0, 7.8f, 12.4f, 0.8f, 11.4f, Clutter.TileBone);
                Candle(l, 5.5f, 0.3f, 6, 5.5f, 1.8f);
                Candle(l, 9.5f, 0.4f, 5.5f, 3.6f, 1.6f);
                Candle(l, 8, 0.4f, 10, 2.4f, 2.2f);
                Candle(l, 11, 0.5f, 9.5f, 4.3f, 1.4f);
                Cb(l, 6.4f, 0.3f, 6.6f, 6.8f, 3.4f, 7, Clutter.TileBone); // Wachstropfen
                break;
            case "brazier": Brazier(l, lit ? Clutter.TileEmber : Clutter.TileAsh); break;
            case "brazier_cold": Brazier(l, Clutter.TileAsh); break;
            case "censer":
                Disk(l, 8, 8, 14.8f, 16, 1.1f, Clutter.TileBrass);
                for (int i = 0; i < 3; i++)
                {
                    float a = i * MathF.Tau / 3, x = 8 + 2.6f * MathF.Cos(a), z = 8 + 2.6f * MathF.Sin(a);
                    Rod3(l, 8, 15, 8, x, 8.6f, z, 0.35f, Clutter.TileIron);
                }
                Turned(l, 8, 8, 4, Clutter.TileBrass, (0.6f, 1.2f), (0.7f, 2.2f), (1.6f, 2.9f), (0.9f, 2.6f));
                RimXZ(l, 8, 8, 7.8f, 8.8f, 3, 0.7f, Clutter.TileBrass);
                Disk(l, 8, 8, 8.4f, 9, 1.9f, lit ? Clutter.TileEmber : Clutter.TileAsh);
                Turned(l, 8, 8, 9.6f, Clutter.TileBrass, (0.7f, 2), (0.6f, 1.2f), (0.8f, 0.5f));
                break;
            case "clay_lamp":
                Turned(l, 7.6f, 8, 0, Clutter.TileTerra, (0.6f, 2.2f), (1, 3), (1, 2.6f), (0.4f, 1.5f));
                Cb(l, 9.6f, 0.8f, 7, 13.4f, 2.6f, 9, Clutter.TileTerra);
                Cb(l, 12.2f, 2.6f, 7.6f, 13, 3.8f, 8.4f, Clutter.TileDark); // Docht
                Cb(l, 3.2f, 1, 7.6f, 4.8f, 1.8f, 8.4f, Clutter.TileTerra);
                Cb(l, 3.2f, 1.8f, 7.6f, 4, 3.8f, 8.4f, Clutter.TileTerra);
                Cb(l, 4, 3, 7.6f, 6, 3.8f, 8.4f, Clutter.TileTerra);
                Disk(l, 7.6f, 8, 3, 3.3f, 0.7f, Clutter.TileDark);
                break;
            case "firepit_cold":
                for (int i = 0; i < 9; i++)
                {
                    float a = i * MathF.Tau / 9, x = 8 + 5.6f * MathF.Cos(a), z = 8 + 5.6f * MathF.Sin(a), s = 1.3f + i * 7 % 3 * 0.25f;
                    Ct(l, x - s, 0, z - s, x + s, 1.8f + i % 3 * 0.5f, z + s, Clutter.TileStone, ry: -a * 180 / MathF.PI + i % 2 * 14);
                }
                Disk(l, 8, 8, 0, 1.1f, 4.6f, Clutter.TileAsh);
                Ct(l, 3.6f, 0.7f, 7, 12.4f, 2.1f, 8.4f, Clutter.TileDark, ry: 28, rz: 4, grain: 0);
                Ct(l, 4.2f, 1, 7.8f, 11.8f, 2.3f, 9, Clutter.TileDark, ry: -46, grain: 0);
                Ct(l, 6, 0.7f, 4.4f, 9.6f, 1.6f, 5.6f, Clutter.TileDark, ry: 74, grain: 0);
                break;

            // ---------------- Möbel ----------------
            case "table_long": LongTable(l); break;
            case "table_cloth_red": LongTable(l); Runner(l, Clutter.TileRed); break;
            case "table_cloth_blue": LongTable(l); Runner(l, Clutter.TileBlue); break;
            case "table_tavern":
                Disk(l, 8, 8, 11.2f, 13, 7.2f, Clutter.TileOak, Clutter.TileOak);
                RimXZ(l, 8, 8, 11, 13.2f, 7.4f, 0.7f, Clutter.TileDark);
                Turned(l, 8, 8, 1.6f, Clutter.TileDark, (1.6f, 2), (5, 1.3f), (1.4f, 1.9f), (1.6f, 1.3f));
                Cb(l, 2.6f, 0, 7, 13.4f, 1.6f, 9, Clutter.TileDark, 0);
                Cb(l, 7, 0, 2.6f, 9, 1.5f, 13.4f, Clutter.TileDark, 2);
                Disk(l, 10.6f, 6, 13, 15.2f, 1.1f, Clutter.TileTerra); // ein vergessener Becher
                Disk(l, 6, 10, 13, 13.4f, 2, Clutter.TilePale);
                break;
            case "table_noble":
                Cb(l, 0, 12.2f, 1, 16, 14, 15, Clutter.TileDark, 0);
                Cb(l, 0.3f, 12.6f, 15, 15.7f, 13.4f, 15.2f, Clutter.TileGold);
                Cb(l, 1.6f, 10, 2.4f, 14.4f, 12.2f, 13.6f, Clutter.TileDark, 0);
                for (float x = 3; x < 13; x += 3.6f) Cb(l, x, 10.4f, 13.6f, x + 2.4f, 11.8f, 14, Clutter.TileOak);
                foreach (float x in new[] { 2.4f, 13.6f })
                foreach (float z in new[] { 3.2f, 12.8f })
                    Turned(l, x, z, 0, Clutter.TileDark, (1, 1.7f), (1.4f, 1), (4.6f, 1.4f), (1.2f, 1.8f), (1.8f, 1.2f));
                Cb(l, 3, 2.4f, 7.4f, 13, 3.6f, 8.6f, Clutter.TileDark, 0);
                break;
            case "table_broken":
                l.Add(new(0.5f, 7.4f, 2, 15.5f, 9, 14, Ck(Clutter.TileOak), RotZ: -19, Ox: 3, Oy: 9, Oz: 8, Grain: 0));
                Cb(l, 1, 0, 3, 3, 8.4f, 5, Clutter.TileDark, 1);
                Cb(l, 1, 0, 11, 3, 8.4f, 13, Clutter.TileDark, 1);
                Ct(l, 9, 0, 11.6f, 16, 2, 13.6f, Clutter.TileDark, ry: 24, grain: 0);
                Ct(l, 12.6f, 0, 3.4f, 14.6f, 2.6f, 5.4f, Clutter.TileDark, rz: 9);
                Ct(l, 6, 0, 3, 11, 0.6f, 4.2f, Clutter.TilePale, ry: -37, grain: 0);
                Ct(l, 8, 0, 6, 10, 0.5f, 6.8f, Clutter.TilePale, ry: 61, grain: 0);
                break;
            case "chair_old": Chair(l); break;
            case "chair_highback":
                Cb(l, 3, 7.6f, 3, 13, 9, 13, Clutter.TileDark, 0);
                Cb(l, 4, 9, 4.6f, 12, 10, 12, Clutter.TileRed);
                Legs(l, 3, 3, 13, 13, 7.6f, 1.6f, Clutter.TileDark);
                Cb(l, 3, 9, 3, 4.6f, 16, 4.6f, Clutter.TileDark, 1);
                Cb(l, 11.4f, 9, 3, 13, 16, 4.6f, Clutter.TileDark, 1);
                Cb(l, 4.6f, 10.6f, 3.4f, 11.4f, 15, 4.2f, Clutter.TileRed);
                Cb(l, 4.6f, 15, 3.2f, 11.4f, 15.8f, 4.4f, Clutter.TileDark, 0);
                foreach (float x in new[] { 3f, 11.6f })
                {
                    Cb(l, x, 11.6f, 4.6f, x + 1.4f, 12.6f, 13, Clutter.TileDark, 2);
                    Cb(l, x + 0.1f, 9, 11.4f, x + 1.3f, 11.6f, 12.6f, Clutter.TileDark, 1);
                    Cb(l, x - 0.1f, 15.4f, 2.9f, x + 1.7f, 16, 4.7f, Clutter.TileGold);
                }
                break;
            case "chair_broken":
                Cb(l, 4, 0, 2.6f, 5.2f, 1.2f, 10, Clutter.TileOak, 2); // die Lehne liegt am Boden
                Cb(l, 10.8f, 0, 2.6f, 12, 1.2f, 10, Clutter.TileOak, 2);
                Cb(l, 5.2f, 0.2f, 3.6f, 10.8f, 0.9f, 5.2f, Clutter.TileOak, 0);
                Cb(l, 5.2f, 0.2f, 6.6f, 10.8f, 0.9f, 7.8f, Clutter.TileOak, 0);
                Cb(l, 4, 0, 10, 12, 8, 11.4f, Clutter.TileOak, 0); // die Sitzfläche steht
                Cb(l, 4, 6.4f, 11.4f, 5.4f, 7.8f, 14, Clutter.TileDark, 2);
                Cb(l, 10.6f, 6.4f, 11.4f, 12, 7.8f, 14, Clutter.TileDark, 2);
                Cb(l, 10.6f, 0.2f, 11.4f, 12, 1.6f, 13, Clutter.TileDark, 2); // abgebrochen
                Ct(l, 1.6f, 0, 12.4f, 8, 1.4f, 13.8f, Clutter.TileDark, ry: 31, grain: 0);
                break;
            case "bench_long":
                Cb(l, 0, 7.4f, 4.6f, 16, 9, 7.9f, Clutter.TileOak, 0);
                Cb(l, 0, 7.4f, 8.1f, 16, 9, 11.4f, Clutter.TileOak, 0);
                foreach (float x in new[] { 1.6f, 12.8f })
                {
                    Cb(l, x, 0, 4.4f, x + 1.6f, 1.6f, 11.6f, Clutter.TileDark, 2);
                    Cb(l, x + 0.2f, 1.6f, 6, x + 1.4f, 7.4f, 10, Clutter.TileDark, 1);
                }
                Cb(l, 2, 3.4f, 7.4f, 14, 4.8f, 8.6f, Clutter.TileDark, 0);
                break;
            case "stool":
                Disk(l, 8, 8, 7.6f, 9, 3.9f, Clutter.TileOak, Clutter.TileButt);
                for (int i = 0; i < 3; i++)
                {
                    float a = i * MathF.Tau / 3 + 0.4f;
                    Rod3(l, 8 + 3.6f * MathF.Cos(a), 0.4f, 8 + 3.6f * MathF.Sin(a), 8 + 1.8f * MathF.Cos(a), 7.8f, 8 + 1.8f * MathF.Sin(a), 1.1f, Clutter.TileDark);
                }
                break;
            case "bed_canopy":
                Cb(l, 0, 2, 0, 16, 4.6f, 16, Clutter.TileDark, 2);
                Cb(l, 0.8f, 4.6f, 0.8f, 15.2f, 6.4f, 15.2f, Clutter.TileCanvas);
                Cb(l, 0.6f, 6.4f, 6, 15.4f, 7.2f, 15.4f, Clutter.TileRed);
                Cb(l, 0.6f, 6.4f, 5, 15.4f, 7.5f, 6.4f, Clutter.TileCanvas);
                Cb(l, 2.6f, 6.4f, 1.4f, 13.4f, 8.4f, 4.6f, Clutter.TileCanvas);
                Cb(l, 1.4f, 4.6f, 0, 14.6f, 13, 1, Clutter.TileDark, 0);
                Cb(l, 3, 9, 1, 13, 11.6f, 1.4f, Clutter.TileOak, 0);
                foreach (float x in new[] { 0f, 14.6f })
                foreach (float z in new[] { 0f, 14.6f })
                    Cb(l, x, 0, z, x + 1.4f, 14.4f, z + 1.4f, Clutter.TileDark, 1);
                Cb(l, 0, 14.4f, 0, 16, 15.6f, 16, Clutter.TileRed);
                for (float x = 0; x < 15.9f; x += 3.2f) Cb(l, x + 0.2f, 13.2f, 15.6f, x + 3, 14.4f, 16, Clutter.TileRed);
                Cb(l, 0, 15.6f, 0, 16, 16, 16, Clutter.TileDark, 0);
                Cb(l, 0.2f, 5, 1.4f, 1.2f, 14.4f, 3.4f, Clutter.TileRed);
                Cb(l, 14.8f, 5, 1.4f, 15.8f, 14.4f, 3.4f, Clutter.TileRed);
                break;
            case "bed_straw":
                Cb(l, 1, 0, 0, 2.6f, 2.4f, 16, Clutter.TileOak, 2);
                Cb(l, 13.4f, 0, 0, 15, 2.4f, 16, Clutter.TileOak, 2);
                Cb(l, 2.6f, 0, 0, 13.4f, 2, 1.4f, Clutter.TileOak, 0);
                Cb(l, 2.6f, 0, 1.4f, 13.4f, 2.6f, 15.6f, Clutter.TileStraw);
                Scatter(l, 301, 9, 2, 1, 14, 15.5f, 2, 4, 2.2f, Clutter.TileStraw);
                Ct(l, 2.4f, 2.8f, 8, 13.6f, 3.6f, 15.4f, Clutter.TileFur, ry: 4);
                Cb(l, 4, 2.6f, 1.8f, 12, 4, 4.6f, Clutter.TileCanvas);
                break;
            case "bed_iron":
                Legs(l, 1, 0, 15, 16, 6.4f, 1.2f, Clutter.TileRust);
                Cb(l, 1, 4.6f, 1.2f, 2.2f, 6, 14.8f, Clutter.TileRust);
                Cb(l, 13.8f, 4.6f, 1.2f, 15, 6, 14.8f, Clutter.TileRust);
                for (float z = 2.6f; z < 14; z += 2.3f) Cb(l, 2.2f, 5, z, 13.8f, 5.3f, z + 0.35f, Clutter.TileRust);
                for (float x = 4; x < 13; x += 2.6f) Cb(l, x, 5.3f, 1.2f, x + 0.3f, 5.55f, 14.8f, Clutter.TileIron);
                Cb(l, 2.2f, 11.8f, 0.2f, 13.8f, 13, 1.2f, Clutter.TileRust);
                for (float x = 3.8f; x < 13; x += 2.6f) Cb(l, x, 6, 0.4f, x + 0.6f, 11.8f, 1, Clutter.TileRust);
                Cb(l, 1, 6.4f, 0, 2.2f, 13.4f, 1.2f, Clutter.TileRust);
                Cb(l, 13.8f, 6.4f, 0, 15, 13.4f, 1.2f, Clutter.TileRust);
                Cb(l, 2.2f, 8, 14.9f, 13.8f, 8.8f, 15.7f, Clutter.TileRust);
                Ct(l, 3, 5.6f, 3, 12, 6.6f, 9, Clutter.TileCanvas, ry: 7); // ein Rest Matratze
                break;
            case "bed_ruined":
                Legs(l, 1, 0, 15, 16, 4, 1.6f, Clutter.TileDark);
                Cb(l, 1, 2, 1.6f, 2.6f, 4, 14.4f, Clutter.TileOak, 2);
                l.Add(new(13.4f, 2, 1.6f, 15, 4, 14.4f, Ck(Clutter.TileOak), RotX: 8, Ox: 14, Oy: 3, Oz: 2, Grain: 2)); // durchgesackt
                Cb(l, 1, 4, 0, 15, 9, 1.4f, Clutter.TileOak, 0);
                Ct(l, 2.6f, 2.4f, 1.6f, 13.6f, 4.4f, 9, Clutter.TileCanvas, rx: 3, rz: -4);
                Ct(l, 3, 0.8f, 8.6f, 13, 2.6f, 15, Clutter.TileCanvas, rx: 7, ry: 6);
                Scatter(l, 302, 6, 3, 7, 13, 14, 1.5f, 3, 2.4f, Clutter.TileStraw);
                Ct(l, 4, 0, 9, 12, 0.7f, 11, Clutter.TileDark, ry: -18, grain: 0);
                break;
            case "cradle":
                foreach (float z in new[] { 2.4f, 12.4f })
                {
                    Cb(l, 4.6f, 0, z, 11.4f, 1, z + 1.2f, Clutter.TileDark, 0);
                    l.Add(new(2.8f, 0.6f, z, 5.2f, 1.6f, z + 1.2f, Ck(Clutter.TileDark), RotZ: -24, Ox: 4.8f, Oy: 0.8f, Oz: z, Grain: 0));
                    l.Add(new(10.8f, 0.6f, z, 13.2f, 1.6f, z + 1.2f, Ck(Clutter.TileDark), RotZ: 24, Ox: 11.2f, Oy: 0.8f, Oz: z, Grain: 0));
                    Cb(l, 7, 1, z, 9, 2.4f, z + 1.2f, Clutter.TileDark);
                }
                Cb(l, 3.6f, 2.4f, 2.4f, 12.4f, 3.4f, 13.6f, Clutter.TileOak, 2);
                Cb(l, 3.2f, 3.4f, 2.4f, 4.4f, 7, 13.6f, Clutter.TileOak, 2);
                Cb(l, 11.6f, 3.4f, 2.4f, 12.8f, 7, 13.6f, Clutter.TileOak, 2);
                Cb(l, 4.4f, 3.4f, 2.4f, 11.6f, 9, 3.6f, Clutter.TileOak, 0);
                Cb(l, 4.4f, 3.4f, 12.4f, 11.6f, 6.4f, 13.6f, Clutter.TileOak, 0);
                Cb(l, 4.4f, 3.4f, 3.6f, 11.6f, 4.6f, 12.4f, Clutter.TileCanvas);
                Cb(l, 4.4f, 4.6f, 7, 11.6f, 5.3f, 12.4f, Clutter.TileBlue);
                break;
            case "mattress":
                Cb(l, 1.4f, 0, 0.4f, 14.6f, 2.2f, 15.6f, Clutter.TileCanvas);
                Cb(l, 1, 0.4f, 0, 15, 1.8f, 16, Clutter.TileCanvas);
                foreach (float x in new[] { 4f, 8f, 12f }) Cb(l, x - 0.4f, 2.2f, 0.6f, x + 0.4f, 2.35f, 15.4f, Clutter.TileBlue);
                Ct(l, 8, 2.2f, 9, 13, 2.5f, 13, Clutter.TileLeather, ry: 25);
                Ct(l, 2, 1.6f, 12, 5, 2.8f, 15.4f, Clutter.TileStraw, ry: -30);
                break;
            case "cupboard":
                Cb(l, 1, 0, 0, 15, 1.4f, 8, Clutter.TileDark, 0);
                Cb(l, 1.4f, 1.4f, 0, 14.6f, 8, 6.8f, Clutter.TileOak, 0);
                foreach (float x in new[] { 2f, 8.2f })
                {
                    Cb(l, x, 2, 6.8f, x + 5.8f, 7.4f, 7.3f, Clutter.TileOak, 1);
                    Cb(l, x + 1.2f, 3.2f, 7.3f, x + 4.6f, 6.2f, 7.5f, Clutter.TileDark, 1);
                    float knob = x < 5 ? x + 4.8f : x + 0.4f;
                    Cb(l, knob, 4.4f, 7.5f, knob + 0.6f, 5.2f, 7.9f, Clutter.TileBrass);
                }
                Cb(l, 1, 8, 0, 15, 9, 8, Clutter.TileDark, 0);
                Cb(l, 1.4f, 9, 0, 14.6f, 15, 0.6f, Clutter.TileOak, 1);
                Cb(l, 1.4f, 9, 0.6f, 2.4f, 15, 5, Clutter.TileOak, 1);
                Cb(l, 13.6f, 9, 0.6f, 14.6f, 15, 5, Clutter.TileOak, 1);
                Cb(l, 2.4f, 12, 0.6f, 13.6f, 12.6f, 5, Clutter.TileOak, 0);
                Cb(l, 1, 15, 0, 15, 16, 6, Clutter.TileDark, 0);
                Pot(l, 4.6f, 9, 3, 1.5f, 2.8f, Clutter.TileGlaze);
                Pot(l, 8.4f, 9, 3, 1.2f, 2.2f, Clutter.TileTerra);
                Cb(l, 10.4f, 9, 1.4f, 12.8f, 11.8f, 2, Clutter.TilePainted); // ein angelehnter Teller
                Pot(l, 11.4f, 12.6f, 3, 1.3f, 2.2f, Clutter.TilePainted);
                Disk(l, 5, 3, 12.6f, 14, 1.1f, Clutter.TileTerra);
                break;
            case "wardrobe":
                Cb(l, 1, 0, 0, 3, 1.6f, 10, Clutter.TileDark);
                Cb(l, 13, 0, 0, 15, 1.6f, 10, Clutter.TileDark);
                Cb(l, 1.4f, 1.4f, 0, 14.6f, 14.8f, 8.6f, Clutter.TileOak, 1);
                Cb(l, 1, 14.8f, 0, 15, 16, 9.6f, Clutter.TileDark, 0);
                Cb(l, 2, 2.4f, 8.6f, 7.9f, 14, 9.2f, Clutter.TileOak, 1);
                Cb(l, 3, 8.6f, 9.2f, 6.9f, 13, 9.4f, Clutter.TileDark, 1);
                Cb(l, 3, 3.4f, 9.2f, 6.9f, 7.4f, 9.4f, Clutter.TileDark, 1);
                l.Add(new(8.1f, 2.4f, 8.6f, 14, 14, 9.2f, Ck(Clutter.TileOak), RotY: 16, Ox: 14, Oy: 8, Oz: 8.6f, Grain: 1)); // eine Tür klafft
                Cb(l, 8.2f, 2.4f, 8.2f, 13.6f, 14, 8.6f, Clutter.TileDark);
                Cb(l, 6.7f, 8, 9.2f, 7.4f, 9, 9.7f, Clutter.TileBrass);
                break;
            case "coatrack":
                Cb(l, 5, 0, 7.4f, 11, 1.2f, 8.6f, Clutter.TileDark, 0);
                Cb(l, 7.4f, 0, 5, 8.6f, 1.1f, 11, Clutter.TileDark, 2);
                Cb(l, 7.4f, 1.2f, 7.4f, 8.6f, 15.4f, 8.6f, Clutter.TileDark, 1);
                Rod3(l, 8, 12.4f, 8, 5.4f, 14, 8, 0.7f, Clutter.TileDark);
                Rod3(l, 8, 12.4f, 8, 10.6f, 14, 8, 0.7f, Clutter.TileDark);
                Rod3(l, 8, 13, 8, 8, 14.6f, 10.6f, 0.7f, Clutter.TileDark);
                Disk(l, 8, 8, 14.2f, 15.2f, 2.8f, Clutter.TileLeather);
                Disk(l, 8, 8, 15, 16, 1.6f, Clutter.TileLeather);
                Cb(l, 4.8f, 6, 7.2f, 6.6f, 13.8f, 9.6f, Clutter.TileBlue); // ein alter Mantel
                Cb(l, 4.6f, 5, 7.6f, 6, 8, 10, Clutter.TileBlue);
                Cb(l, 5.2f, 11, 8.6f, 7.2f, 13.6f, 9.8f, Clutter.TileBlue);
                break;
            case "shelf_empty":
                ShelfBoards(l);
                Ct(l, 3, 13, 1, 7, 13.5f, 3.4f, Clutter.TilePale, ry: 14, grain: 0);
                break;
            case "shelf_jars":
                ShelfBoards(l);
                Pot(l, 3, 8, 2.4f, 1.7f, 3.4f, Clutter.TileGlaze);
                Pot(l, 7.4f, 8, 2.4f, 1.3f, 2.4f, Clutter.TileTerra);
                Jar(l, 11.4f, 8, 2.4f, 1.2f, 3, Clutter.TileGreens);
                Jar(l, 14, 8, 2.4f, 1.1f, 2.4f, Clutter.TileFruit);
                Jar(l, 2.6f, 13, 2.2f, 1.1f, 2.2f, Clutter.TileFruit);
                Pot(l, 11.6f, 13, 2.2f, 1.4f, 2.8f, Clutter.TilePainted);
                Disk(l, 6.8f, 2.2f, 13, 14, 1.6f, Clutter.TilePale);
                Cb(l, 4, 2.6f, 0.4f, 5, 7, 1.4f, Clutter.TileRope); // ein Zopf Zwiebeln
                Turned(l, 4.5f, 1.4f, 2.6f, Clutter.TileStraw, (1, 0.8f), (1, 1.1f), (0.8f, 0.6f));
                break;

            // ---------------- Kisten, Fässer, Töpfe ----------------
            case "crate_small": CrateBox(l, 3, 0, 3, 13, 10, 13); break;
            case "crate_stack":
                CrateBox(l, 1, 0, 2, 15, 9, 14);
                CrateBox(l, 4, 9, 3, 13, 16, 12);
                break;
            case "crate_broken":
                Cb(l, 2.4f, 0, 2.4f, 13.6f, 1, 13.6f, Clutter.TilePale, 0);
                Cb(l, 2, 0, 2, 3.2f, 7, 3.2f, Clutter.TileOak, 1);
                Cb(l, 12.8f, 0, 2, 14, 4, 3.2f, Clutter.TileOak, 1);
                Cb(l, 2, 0, 12.8f, 3.2f, 5, 14, Clutter.TileOak, 1);
                Cb(l, 3.2f, 1, 2.2f, 12.8f, 3.4f, 3, Clutter.TilePale, 0);
                Cb(l, 3.2f, 3.6f, 2.2f, 8, 6, 3, Clutter.TilePale, 0);
                Cb(l, 2.2f, 1, 3.2f, 3, 4.6f, 12.8f, Clutter.TilePale, 2);
                Ct(l, 5, 1.4f, 9, 15, 2.2f, 11.6f, Clutter.TilePale, ry: 17, rz: 12, grain: 0);
                Ct(l, 4, 0.9f, 6, 11, 1.7f, 8.4f, Clutter.TileOak, ry: -35, grain: 0);
                Ct(l, 9, 0, 12, 14, 0.7f, 13.4f, Clutter.TilePale, ry: 52, grain: 0);
                break;
            case "crate_pots":
                CrateBox(l, 2, 0, 2, 14, 8, 14, true);
                Disk(l, 8, 8, 1, 4, 4.8f, Clutter.TileStraw);
                Pot(l, 5.4f, 3, 5.4f, 2.6f, 7, Clutter.TileTerra);
                Pot(l, 10.6f, 2, 6, 2.6f, 9.4f, Clutter.TileGlaze);
                Pot(l, 7.2f, 3, 10.6f, 2.4f, 8, Clutter.TilePainted);
                Ct(l, 9.6f, 6.6f, 9, 12.6f, 7.6f, 12.4f, Clutter.TileTerra, rz: 24, ry: 20);
                break;
            case "crate_junk":
                CrateBox(l, 1, 0, 2, 15, 8, 14, true);
                Cb(l, 2.4f, 1, 3.4f, 13.6f, 4.4f, 12.6f, Clutter.TileDark);
                Scatter(l, 303, 8, 2.6f, 3.6f, 13.4f, 12.4f, 2, 4, 1.4f, Clutter.TileRust, Clutter.TileLeather, Clutter.TileCanvas, Clutter.TileOak);
                RimXY(l, 10.6f, 8, 5, 5.8f, 3.4f, 1, Clutter.TileRust);
                Cb(l, 10.2f, 4.6f, 5, 11, 11.4f, 5.8f, Clutter.TileRust);
                Rod3(l, 3, 4, 10, 6, 12, 4, 1.2f, Clutter.TilePale);
                Turned(l, 5, 9.6f, 4.4f, Clutter.TileGlass, (2.4f, 1.4f), (0.8f, 0.9f), (1.6f, 0.5f));
                Ct(l, 6.4f, 5, 9, 11.4f, 6, 12, Clutter.TileBlue, rz: -9, ry: 14);
                break;
            case "barrel_big": CaskUpright(l, 8, 8, 0, 6.8f, 16); break;
            case "barrel_tapped":
                foreach (float z in new[] { 3.6f, 11 })
                {
                    Cb(l, 2, 0, z, 14, 2, z + 1.6f, Clutter.TileDark, 0);
                    l.Add(new(2.4f, 2, z, 6.4f, 3.6f, z + 1.6f, Ck(Clutter.TileDark), RotZ: -16, Ox: 2.4f, Oy: 2, Oz: z, Grain: 0));
                    l.Add(new(9.6f, 2, z, 13.6f, 3.6f, z + 1.6f, Ck(Clutter.TileDark), RotZ: 16, Ox: 13.6f, Oy: 2, Oz: z, Grain: 0));
                }
                SteamRound(l, 2, 2, 4, 8, 8, 5.2f, Ck(Clutter.TileOak), Ck(Clutter.TileButt));
                SteamRound(l, 2, 4, 12, 8, 8, 6, Ck(Clutter.TileOak));
                SteamRound(l, 2, 12, 14, 8, 8, 5.2f, Ck(Clutter.TileOak), Ck(Clutter.TileButt));
                foreach (float z in new[] { 2.6f, 4.6f, 10.6f, 12.6f })
                    SteamRound(l, 2, z, z + 0.8f, 8, 8, (z is < 4 or > 12 ? 5.2f : 6) + 0.25f, Ck(Clutter.TileIron));
                Cb(l, 7.4f, 3.8f, 14, 8.6f, 5, 15.2f, Clutter.TileBrass);
                Cb(l, 7.6f, 2.8f, 14.4f, 8.4f, 3.8f, 15.2f, Clutter.TileBrass);
                Cb(l, 7, 5, 14.4f, 9, 5.6f, 15, Clutter.TileDark);
                break;
            case "barrel_metal":
                Disk(l, 8, 8, 0, 14.6f, 4.6f, Clutter.TileRust, Clutter.TileIron);
                foreach (float y in new[] { 0.5f, 4.4f, 9.2f, 13 }) Disk(l, 8, 8, y, y + 1.1f, 4.95f, Clutter.TileIron); // Reifen nicht bündig mit Boden und Deckel
                Disk(l, 9.6f, 6.6f, 14.6f, 15.2f, 1, Clutter.TileIron);
                break;
            case "bucket_old":
                Disk(l, 8, 8, 0, 0.8f, 3.4f, Clutter.TileDark);
                RimXZ(l, 8, 8, 0.6f, 4, 3.6f, 0.8f, Clutter.TileOak);
                RimXZ(l, 8, 8, 4, 7, 3.9f, 0.8f, Clutter.TileOak);
                RimXZ(l, 8, 8, 1.4f, 2.2f, 3.85f, 0.5f, Clutter.TileRust);
                RimXZ(l, 8, 8, 5.6f, 6.4f, 4.15f, 0.5f, Clutter.TileRust);
                Rod3(l, 4.4f, 6.6f, 8, 6, 8.6f, 10, 0.45f, Clutter.TileRust);
                Rod3(l, 6, 8.6f, 10, 10, 8.6f, 10, 0.45f, Clutter.TileRust);
                Rod3(l, 10, 8.6f, 10, 11.6f, 6.6f, 8, 0.45f, Clutter.TileRust);
                break;
            case "trough_old":
                Cb(l, 1, 0, 5, 3, 1.6f, 11, Clutter.TileDark, 2);
                Cb(l, 13, 0, 5, 15, 1.6f, 11, Clutter.TileDark, 2);
                Cb(l, 0.6f, 1.6f, 5.4f, 15.4f, 2.6f, 10.6f, Clutter.TileOak, 0);
                Cb(l, 0, 2.6f, 4, 16, 6, 5.4f, Clutter.TileOak, 0);
                Cb(l, 0, 2.6f, 10.6f, 9.4f, 6, 12, Clutter.TileOak, 0);
                Cb(l, 9.4f, 2.6f, 10.6f, 16, 4.6f, 12, Clutter.TileOak, 0); // ausgebrochen
                Cb(l, 0, 1.6f, 4.6f, 0.9f, 6, 11.4f, Clutter.TileDark, 2);
                Cb(l, 15.1f, 1.6f, 4.6f, 16, 6, 11.4f, Clutter.TileDark, 2);
                Scatter(l, 304, 5, 2, 6, 14, 10, 1.5f, 2.6f, 0.3f, Clutter.TileStraw);
                break;
            case "sack_pile":
                SackShape(l, 4.6f, 0, 6.4f, 4, 9, 3.6f, 12);
                SackShape(l, 11.4f, 0, 8.4f, 3.8f, 8.4f, 3.8f, -20);
                l.Add(new(3.6f, 6.4f, 7.4f, 12.4f, 10.6f, 13.4f, Ck(Clutter.TileCanvas), RotX: 10, RotY: 6, Ox: 8, Oy: 8, Oz: 10));
                Cb(l, 2.4f, 0, 9, 9, 3.6f, 14, Clutter.TileCanvas);
                Cb(l, 12.4f, 7.6f, 9.6f, 13.4f, 9.2f, 10.8f, Clutter.TileRope);
                break;
            case "sack": SackShape(l, 8, 0, 8, 3.9f, 12, 3.6f, 9); break;
            case "amphora":
                RimXZ(l, 8, 8, 0.8f, 1.8f, 3, 0.8f, Clutter.TileDark);
                foreach (float x in new[] { 5.4f, 10 }) Cb(l, x, 0, 7.5f, x + 0.6f, 1.4f, 8.5f, Clutter.TileDark);
                Turned(l, 8, 8, 0.4f, Clutter.TileTerra, (1.2f, 0.9f), (1.4f, 2), (1.8f, 3), (3.4f, 3.8f), (1.6f, 3.2f), (1, 2), (3, 1.3f), (0.8f, 2));
                foreach (float s in new[] { -1f, 1f })
                {
                    Rod3(l, 8 + s * 1.2f, 13.6f, 8, 8 + s * 3.6f, 13, 8, 0.8f, Clutter.TileTerra);
                    Rod3(l, 8 + s * 3.6f, 13, 8, 8 + s * 3.2f, 9.6f, 8, 0.8f, Clutter.TileTerra);
                }
                Disk(l, 8, 8, 14.35f, 14.85f, 1.1f, Clutter.TileDark);
                break;
            case "jug_tall":
                Turned(l, 7.8f, 8, 0, Clutter.TileGlaze, (1, 2), (2.4f, 2.8f), (2.2f, 3), (1.4f, 2.2f), (2.6f, 1.3f), (1, 1.6f));
                Disk(l, 7.8f, 8, 10.5f, 10.8f, 1, Clutter.TileDark);
                Cb(l, 5.4f, 9.6f, 7.5f, 6.4f, 10.6f, 8.5f, Clutter.TileGlaze); // Ausguss
                Rod3(l, 9, 9.6f, 8, 11.6f, 8.6f, 8, 0.8f, Clutter.TileGlaze);
                Rod3(l, 11.6f, 8.6f, 8, 10.4f, 4.6f, 8, 0.8f, Clutter.TileGlaze);
                break;
            case "vase_painted":
                Turned(l, 8, 8, 0, Clutter.TilePainted, (1, 2.4f), (1.2f, 2), (2, 3.2f), (3.6f, 3.9f), (1.6f, 3.2f), (1.2f, 2), (1.8f, 1.6f), (1, 2.6f));
                Disk(l, 8, 8, 13.2f, 13.75f, 1.8f, Clutter.TileDark);
                break;
            case "pots_stacked":
                Pot(l, 5, 0, 7, 3, 7, Clutter.TileTerra);
                Pot(l, 11, 0, 9.2f, 3, 6.4f, Clutter.TileTerra);
                Pot(l, 8, 6.4f, 8, 2.8f, 6.4f, Clutter.TileGlaze);
                Disk(l, 11.4f, 4, 0, 2.2f, 2, Clutter.TileTerra);
                Disk(l, 11.4f, 4, 2.2f, 2.9f, 2.3f, Clutter.TileTerra);
                break;
            case "pot_shards":
                Disk(l, 6, 7, 0, 0.8f, 2.6f, Clutter.TileTerra);
                RimXZ(l, 10, 10, 0, 1.4f, 2.2f, 0.6f, Clutter.TileTerra);
                Scatter(l, 305, 11, 2, 2, 14, 14, 1.4f, 3.6f, 0.4f, Clutter.TileTerra, Clutter.TileTerra, Clutter.TilePainted, Clutter.TileGlaze);
                break;
            case "cauldron_empty":
                for (int i = 0; i < 3; i++)
                {
                    float a = i * MathF.Tau / 3 + 0.9f;
                    Rod3(l, 8 + 4.6f * MathF.Cos(a), 0.4f, 8 + 4.6f * MathF.Sin(a), 8 + 3 * MathF.Cos(a), 3.6f, 8 + 3 * MathF.Sin(a), 1.2f, Clutter.TileIron);
                }
                Turned(l, 8, 8, 2, Clutter.TileIron, (1, 3), (1.4f, 4.6f), (3.6f, 5.4f), (1.4f, 4.9f));
                RimXZ(l, 8, 8, 9.4f, 11, 5.4f, 1, Clutter.TileIron);
                Disk(l, 8, 8, 8.6f, 9.9f, 4.4f, Clutter.TileDark);
                foreach (float x in new[] { 2.2f, 12.8f }) Cb(l, x, 8.6f, 7, x + 1, 10.4f, 9, Clutter.TileIron);
                break;
            case "samovar":
                Cb(l, 5, 0, 5, 11, 1, 11, Clutter.TileBrass);
                Turned(l, 8, 8, 1, Clutter.TileBrass, (1.2f, 1.6f), (1, 3), (5, 3.4f), (1, 2.6f), (0.8f, 1.6f), (2, 1), (0.6f, 1.4f));
                Disk(l, 8, 8, 12.6f, 14.4f, 1.6f, Clutter.TilePainted); // Kännchen obenauf
                Disk(l, 8, 8, 14.4f, 15, 0.6f, Clutter.TileBrass);
                Cb(l, 7.5f, 3.8f, 11.2f, 8.5f, 4.8f, 13.4f, Clutter.TileBrass);
                Cb(l, 7.5f, 3, 12.6f, 8.5f, 3.8f, 13.4f, Clutter.TileBrass);
                Cb(l, 7, 4.8f, 12.4f, 9, 5.6f, 13, Clutter.TileDark);
                foreach (float x in new[] { 3.6f, 11.6f })
                {
                    Cb(l, x, 7.6f, 7.5f, x + 0.8f, 9.6f, 8.5f, Clutter.TileDark);
                    Cb(l, x < 8 ? x : x - 1, 9, 7.5f, x < 8 ? x + 1.8f : x + 0.8f, 9.6f, 8.5f, Clutter.TileBrass);
                }
                break;
            case "jars":
                Jar(l, 4.6f, 0, 7, 2.4f, 7.6f, Clutter.TileGreens);
                Jar(l, 10, 0, 6, 2.6f, 9.4f, Clutter.TileFruit);
                Jar(l, 9.4f, 0, 10.8f, 1.9f, 5, Clutter.TileStraw);
                Jar(l, 13, 0, 10, 1.1f, 3.6f, Clutter.TileGlass);
                break;

            // ---------------- Gelehrtenkram ----------------
            case "books_pile":
                Book(l, 6, 0, 7, 7, 1.8f, 5, Clutter.TileRed, 16);
                Book(l, 10.4f, 0, 10, 5.6f, 1.4f, 4.4f, Clutter.TileBlue, -34);
                Book(l, 6.6f, 1.8f, 7.6f, 6, 1.5f, 4.6f, Clutter.TileLeather, -12);
                Book(l, 7, 3.3f, 7, 5.4f, 1.2f, 4, Clutter.TileDark, 38);
                Book(l, 7.6f, 4.5f, 7.4f, 4.6f, 1.6f, 3.6f, Clutter.TileRed, -58);
                Ct(l, 9.6f, 0.8f, 3, 13.6f, 2, 8, Clutter.TileSpines, rz: 24, ry: 20);
                break;
            case "books_stack":
            {
                float y = 0;
                int[] covers = [Clutter.TileBlue, Clutter.TileRed, Clutter.TileDark, Clutter.TileLeather, Clutter.TileBlue, Clutter.TileRed];
                for (int i = 0; i < 6; i++)
                {
                    float h = 2.2f - i % 3 * 0.35f;
                    Book(l, 8 + (i % 2 - 0.5f), y, 8, 8 - i * 0.55f, h, 6.4f - i * 0.4f, covers[i], (i * 37 % 23) - 11);
                    y += h;
                }
                break;
            }
            case "books_row":
            {
                float x = 2;
                int[] covers = [Clutter.TileRed, Clutter.TileDark, Clutter.TileBlue, Clutter.TileLeather, Clutter.TileRed, Clutter.TileBlue];
                for (int i = 0; i < 6; i++)
                {
                    float w = 1.3f + i * 5 % 3 * 0.35f, h = 6.6f + i * 7 % 4 * 0.6f;
                    Cb(l, x, 0, 5.6f, x + w, h, 10.4f, covers[i]);
                    Cb(l, x + 0.25f, 0.4f, 5.4f, x + w - 0.25f, h - 0.4f, 5.6f, Clutter.TilePaper);
                    Cb(l, x, h - 2, 10.4f, x + w, h - 1.5f, 10.55f, Clutter.TileGold);
                    x += w + 0.05f;
                }
                l.Add(new(x + 0.6f, 0, 5.8f, x + 2, 6.4f, 10.2f, Ck(Clutter.TileDark), RotZ: 17, Ox: x + 0.6f, Oy: 0, Oz: 8)); // das letzte lehnt
                Cb(l, 0.8f, 0, 6, 1.9f, 4.6f, 10, Clutter.TileStone);
                break;
            }
            case "book_open":
                Cb(l, 1.8f, 0, 4, 14.2f, 0.6f, 12, Clutter.TileLeather);
                l.Add(new(2.2f, 0.6f, 4.4f, 7.9f, 1.8f, 11.6f, Ck(Clutter.TilePaper), RotZ: 6, Ox: 8, Oy: 0.6f, Oz: 8));
                l.Add(new(8.1f, 0.6f, 4.4f, 13.8f, 1.8f, 11.6f, Ck(Clutter.TilePaper), RotZ: -6, Ox: 8, Oy: 0.6f, Oz: 8));
                Cb(l, 7.6f, 0.6f, 4.2f, 8.4f, 1.1f, 11.8f, Clutter.TileDark);
                Cb(l, 8.6f, 1.5f, 8, 9.2f, 1.8f, 13, Clutter.TileRed);
                break;
            case "lectern_book":
                Lectern(l);
                foreach (var (x0, x1, t) in new[] { (3.4f, 7.9f, Clutter.TilePaper), (8.1f, 12.6f, Clutter.TilePaper), (3, 13, Clutter.TileRed) })
                {
                    bool cover = x1 - x0 > 6;
                    l.Add(new(x0, cover ? 13.6f : 14.1f, cover ? 4 : 4.4f, x1, cover ? 14.1f : 15, cover ? 11.6f : 11.2f, Ck(t), RotX: 20, Ox: 8, Oy: 13, Oz: 8));
                }
                break;
            case "lectern": Lectern(l); break;
            case "scrolls":
                SteamRound(l, 0, 2.6f, 12, 1.4f, 5.4f, 1.4f, Ck(Clutter.TilePaper), Ck(Clutter.TileButt));
                SteamRound(l, 0, 3.6f, 13.4f, 1.3f, 8.4f, 1.3f, Ck(Clutter.TilePaper), Ck(Clutter.TileButt));
                SteamRound(l, 0, 3, 11, 3.6f, 6.9f, 1.2f, Ck(Clutter.TilePaper), Ck(Clutter.TileButt));
                Cb(l, 6.4f, 2.2f, 5.6f, 7.4f, 5, 8.2f, Clutter.TileRed);
                Ct(l, 4, 0, 9.8f, 11.6f, 0.3f, 12.8f, Clutter.TilePaper, ry: -8);
                SteamRound(l, 0, 4, 11.8f, 0.8f, 12.8f, 0.8f, Ck(Clutter.TilePaper));
                Disk(l, 12.6f, 11.6f, 0, 1.8f, 0.9f, Clutter.TileDark); // Tintenfass
                Rod3(l, 12.6f, 1.6f, 11.6f, 13.6f, 5.6f, 10.2f, 0.35f, Clutter.TileBone);
                break;
            case "tablet_clay":
                Ct(l, 2.6f, 0, 5, 8.6f, 1.2f, 12, Clutter.TileSlab, ry: -14);
                Ct(l, 3, 1.2f, 5.4f, 8, 2.4f, 11.2f, Clutter.TileSlab, ry: 11);
                l.Add(new(8.4f, 0, 4, 13.8f, 6, 5.2f, Ck(Clutter.TileSlab), RotX: -20, Ox: 11, Oy: 0, Oz: 5));
                Ct(l, 9, 0, 8.4f, 13.4f, 1, 11.4f, Clutter.TileSlab, ry: 28);
                Ct(l, 11.4f, 0, 11.6f, 13.8f, 0.9f, 13, Clutter.TileSlab, ry: -39);
                break;
            case "tablet_stone":
            {
                var slab = new List<ModelBox>();
                Cb(slab, 2.6f, 0, 3, 13.4f, 12, 4.8f, Clutter.TileCarved);
                Cb(slab, 4, 12, 3.2f, 12, 13.6f, 4.6f, Clutter.TileStone);
                Cb(slab, 6, 13.6f, 3.4f, 10, 14.6f, 4.4f, Clutter.TileStone);
                l.AddRange(Tipped(slab, -9, 0, 0, 8, 0, 4));
                Cb(l, 2, 0, 3.4f, 4.4f, 1.4f, 6, Clutter.TileRubble);
                break;
            }
            case "globe":
                foreach (var (x, z) in new[] { (4f, 4f), (12f, 4f), (8f, 12.4f) }) Rod3(l, x, 0.4f, z, 8, 4.2f, 8, 1, Clutter.TileDark);
                Disk(l, 8, 8, 3.4f, 4.8f, 1.6f, Clutter.TileDark);
                Turned(l, 8, 8, 5.4f, Clutter.TileGlobe, (0.8f, 2), (1, 3.3f), (1.3f, 4.2f), (2.4f, 4.6f), (1.3f, 4.2f), (1, 3.3f), (0.8f, 2));
                RimXY(l, 8, 9.7f, 7.6f, 8.4f, 5.6f, 0.6f, Clutter.TileBrass);
                Cb(l, 7.5f, 4.2f, 7.5f, 8.5f, 5.4f, 8.5f, Clutter.TileBrass);
                Cb(l, 7.6f, 14, 7.6f, 8.4f, 15.4f, 8.4f, Clutter.TileBrass);
                break;
            case "armillary":
                Turned(l, 8, 8, 0, Clutter.TileDark, (1, 4), (0.8f, 2.4f), (2.6f, 1), (0.8f, 1.6f));
                RimXY(l, 8, 10, 7.7f, 8.3f, 5, 0.6f, Clutter.TileBrass);
                RimXZ(l, 8, 8, 9.7f, 10.3f, 4.7f, 0.6f, Clutter.TileBrass);
                var tilted = new List<ModelBox>();
                RimXZ(tilted, 8, 8, 9.75f, 10.25f, 4.2f, 0.5f, Clutter.TileCopper);
                l.AddRange(Tipped(tilted, 32, 0, 18, 8, 10, 8));
                Turned(l, 8, 8, 8.8f, Clutter.TileGold, (0.5f, 0.8f), (1.4f, 1.3f), (0.5f, 0.8f));
                Rod3(l, 5.6f, 5.6f, 8, 10.4f, 14.6f, 8, 0.4f, Clutter.TileIron);
                Cb(l, 7.6f, 5, 7.6f, 8.4f, 5.6f, 8.4f, Clutter.TileBrass);
                break;
            case "astrolabe":
                Cb(l, 5, 0, 6, 11, 1.4f, 10, Clutter.TileDark);
                Cb(l, 7.4f, 1.4f, 7.4f, 8.6f, 3, 8.6f, Clutter.TileBrass);
                SteamRound(l, 2, 7.6f, 8.4f, 8, 6.8f, 3.8f, Ck(Clutter.TileBrass));
                RimXY(l, 8, 6.8f, 8.4f, 8.8f, 3.8f, 0.6f, Clutter.TileGold);
                RimXY(l, 8, 7.4f, 8.4f, 8.65f, 2, 0.4f, Clutter.TileCopper);
                Ct(l, 4.8f, 6.45f, 8.75f, 11.2f, 7.15f, 9.05f, Clutter.TileIron, rz: 36);
                RimXY(l, 8, 11, 7.7f, 8.3f, 1, 0.35f, Clutter.TileBrass);
                break;
            case "abacus":
                Cb(l, 2, 0, 6.6f, 14, 1, 9.4f, Clutter.TileDark, 0);
                Cb(l, 2, 1, 7.4f, 3, 9, 8.6f, Clutter.TileDark, 1);
                Cb(l, 13, 1, 7.4f, 14, 9, 8.6f, Clutter.TileDark, 1);
                Cb(l, 3, 8, 7.4f, 13, 9, 8.6f, Clutter.TileDark, 0);
                for (int row = 0; row < 3; row++)
                {
                    float y = 2.6f + row * 2;
                    Cb(l, 3, y - 0.15f, 7.85f, 13, y + 0.15f, 8.15f, Clutter.TileBrass);
                    float x = 3.2f;
                    for (int i = 0; i < 6; i++)
                    {
                        if (i == 2 + row) x += 2.6f;
                        Cb(l, x, y - 0.75f, 7.25f, x + 1, y + 0.75f, 8.75f, row == 1 ? Clutter.TileRed : Clutter.TilePale);
                        x += 1.15f;
                    }
                }
                break;
            case "music_box":
                Cb(l, 4, 0.6f, 5, 12, 4.6f, 11, Clutter.TileDark, 0);
                foreach (float x in new[] { 4f, 10.8f })
                foreach (float z in new[] { 5f, 9.8f })
                    Cb(l, x, 0, z, x + 1.2f, 0.6f, z + 1.2f, Clutter.TileBrass);
                Cb(l, 3.9f, 3.6f, 4.9f, 12.1f, 4.2f, 11.1f, Clutter.TileBrass);
                SteamRound(l, 0, 5, 11, 4.7f, 8, 0.9f, Ck(Clutter.TileBrass));
                Cb(l, 5, 4.6f, 9.4f, 11, 5, 9.9f, Clutter.TileIron);
                l.Add(new(4, 4.6f, 4.2f, 12, 10, 5, Ck(Clutter.TileDark), RotX: -14, Ox: 8, Oy: 4.6f, Oz: 5, Grain: 0));
                l.Add(new(5, 5.6f, 5, 11, 8.8f, 5.2f, Ck(Clutter.TileRed), RotX: -14, Ox: 8, Oy: 4.6f, Oz: 5));
                Cb(l, 12, 2, 7.6f, 13, 2.8f, 8.4f, Clutter.TileBrass);
                Cb(l, 13, 2, 7.6f, 13.6f, 4.2f, 8.4f, Clutter.TileBrass);
                break;
            case "flasks":
                Cb(l, 2, 0, 5, 14, 1, 11, Clutter.TileDark, 0);
                Turned(l, 5, 8, 1, Clutter.TileGlass, (0.6f, 2), (1.6f, 2.6f), (0.8f, 2), (3, 0.8f), (0.5f, 1.1f));
                Turned(l, 10, 7.4f, 1, Clutter.TileGreens, (1.6f, 2.4f), (1.2f, 1.9f));
                Turned(l, 10, 7.4f, 3.8f, Clutter.TileGlass, (1.4f, 1.4f), (1.2f, 0.9f), (3, 0.6f));
                Turned(l, 12.8f, 9.6f, 1, Clutter.TileFruit, (1.6f, 1));
                Turned(l, 12.8f, 9.6f, 2.6f, Clutter.TileGlass, (2, 1), (0.6f, 0.6f), (0.8f, 0.8f));
                Rod3(l, 5, 7.2f, 8, 10, 10, 7.4f, 0.4f, Clutter.TileCopper);
                break;
            case "drafting_table":
                foreach (float x in new[] { 2f, 12.8f })
                {
                    Rod3(l, x + 0.6f, 0.4f, 3, x + 0.6f, 10, 9, 1.2f, Clutter.TileOak);
                    Rod3(l, x + 0.6f, 0.4f, 13.4f, x + 0.6f, 11, 6, 1.2f, Clutter.TileOak);
                }
                Cb(l, 3, 4, 7.4f, 13, 5, 8.6f, Clutter.TileDark, 0);
                l.Add(new(1, 10.4f, 2.4f, 15, 11.6f, 13.6f, Ck(Clutter.TilePale), RotX: 24, Ox: 8, Oy: 11, Oz: 8, Grain: 0));
                l.Add(new(2.6f, 11.6f, 3.6f, 12.6f, 11.8f, 12.4f, Ck(Clutter.TilePaper), RotX: 24, Ox: 8, Oy: 11, Oz: 8));
                l.Add(new(1.4f, 11.6f, 12.4f, 14.6f, 12.3f, 13.4f, Ck(Clutter.TileDark), RotX: 24, Ox: 8, Oy: 11, Oz: 8, Grain: 0));
                l.Add(new(3.4f, 11.8f, 8, 11, 12, 8.7f, Ck(Clutter.TileBrass), RotX: 24, Ox: 8, Oy: 11, Oz: 8));
                l.Add(new(8.4f, 11.8f, 4.6f, 9, 12, 8, Ck(Clutter.TileIron), RotX: 24, Ox: 8, Oy: 11, Oz: 8));
                break;
            case "alidade":
                Disk(l, 8, 8, 0, 0.9f, 5.6f, Clutter.TilePale);
                RimXZ(l, 8, 8, 0.7f, 1.3f, 5.6f, 0.8f, Clutter.TileBrass);
                Ct(l, 2, 1.3f, 7.3f, 14, 2, 8.7f, Clutter.TileBrass, ry: 24);
                foreach (var (x, z) in new[] { (3f, 10.2f), (13f, 5.8f) })
                {
                    Cb(l, x - 0.6f, 2, z - 0.6f, x - 0.25f, 4.2f, z + 0.6f, Clutter.TileBrass);
                    Cb(l, x + 0.25f, 2, z - 0.6f, x + 0.6f, 4.2f, z + 0.6f, Clutter.TileBrass);
                }
                Disk(l, 8, 8, 2, 2.6f, 1, Clutter.TileIron);
                break;

            // ---------------- Werkstatt ----------------
            case "anvil_broken":
                Disk(l, 8, 8, 0, 5.4f, 4.8f, Clutter.TileOak, Clutter.TileButt);
                Disk(l, 8, 8, 3.6f, 4.4f, 5.05f, Clutter.TileRust);
                Cb(l, 4.4f, 5.4f, 5.4f, 11.6f, 6.6f, 10.6f, Clutter.TileRust);
                Cb(l, 6, 6.6f, 6.4f, 10, 8.2f, 9.6f, Clutter.TileRust);
                Cb(l, 4, 8.2f, 5.6f, 8.4f, 10.4f, 10.4f, Clutter.TileIron);
                Ct(l, 8.8f, 7.9f, 5.6f, 12.4f, 10.1f, 10.4f, Clutter.TileIron, rz: -9); // die Bahn ist durchgeborsten
                Cb(l, 2, 8.8f, 6.8f, 4, 10, 9.2f, Clutter.TileIron);
                Ct(l, 11.6f, 0, 11.4f, 15, 1.8f, 13.8f, Clutter.TileIron, ry: 33, rz: 8); // das abgebrochene Horn
                break;
            case "vise":
                Cb(l, 4, 0, 4, 12, 6.4f, 12, Clutter.TileOak, 1);
                Cb(l, 3, 6.4f, 3, 13, 8, 13, Clutter.TileDark, 0);
                Cb(l, 5.6f, 8, 6, 10.4f, 9, 10, Clutter.TileRust);
                Cb(l, 5, 9, 6, 11, 13, 7.4f, Clutter.TileRust);
                Cb(l, 5, 9, 8.6f, 11, 13, 10, Clutter.TileRust);
                Cb(l, 5.2f, 12.2f, 7.4f, 10.8f, 12.8f, 7.7f, Clutter.TileIron);
                SteamRound(l, 2, 3.4f, 12, 8, 10.2f, 0.7f, Ck(Clutter.TileIron));
                Rod3(l, 6, 8, 12.2f, 10, 12.4f, 12.2f, 0.6f, Clutter.TileIron);
                break;
            case "bellows_old":
                Cb(l, 3, 0, 4, 5, 2, 12, Clutter.TileDark, 2);
                Cb(l, 11, 0, 4, 13, 2, 12, Clutter.TileDark, 2);
                Cb(l, 2, 2, 3.4f, 11, 3.2f, 12.6f, Clutter.TileOak, 0);
                Cb(l, 11, 2, 5.4f, 13, 3.2f, 10.6f, Clutter.TileOak, 0);
                Cb(l, 2.6f, 3.2f, 4, 10, 4.6f, 12, Clutter.TileLeather);
                l.Add(new(2.6f, 4.6f, 4.4f, 11, 5.8f, 11.6f, Ck(Clutter.TileLeather), RotZ: -8, Ox: 12, Oy: 4, Oz: 8));
                l.Add(new(1, 5.8f, 3.6f, 12, 7, 12.4f, Ck(Clutter.TileOak), RotZ: -11, Ox: 12, Oy: 4, Oz: 8, Grain: 0));
                Cb(l, 13, 2.6f, 7.2f, 16, 4, 8.8f, Clutter.TileRust);
                Rod3(l, 3, 8, 8, 0.6f, 8.8f, 8, 1.1f, Clutter.TileDark);
                Cb(l, 6, 4.8f, 11.95f, 8.4f, 5.6f, 12.15f, Clutter.TileDark); // ein Riss im Leder
                break;
            case "grindstone":
                foreach (float z in new[] { 3.4f, 11.4f })
                {
                    Rod3(l, 3, 0.4f, z + 0.6f, 8, 8.4f, z + 0.6f, 1.2f, Clutter.TileOak);
                    Rod3(l, 13, 0.4f, z + 0.6f, 8, 8.4f, z + 0.6f, 1.2f, Clutter.TileOak);
                }
                SteamRound(l, 2, 6.4f, 9.6f, 8, 8.4f, 5.4f, Ck(Clutter.TileStone));
                SteamRound(l, 2, 3, 13, 8, 8.4f, 0.8f, Ck(Clutter.TileIron));
                Cb(l, 7.6f, 5.6f, 12.6f, 8.4f, 9, 13.4f, Clutter.TileIron);
                Cb(l, 7.5f, 5.6f, 11.6f, 8.5f, 6.4f, 12.6f, Clutter.TileDark);
                Cb(l, 4, 0, 5.4f, 12, 2.4f, 10.6f, Clutter.TileDark, 0);
                break;
            case "toolrack":
                Cb(l, 0, 12.6f, 0, 16, 14.6f, 1, Clutter.TileOak, 0);
                Cb(l, 0, 5, 0, 16, 7, 1, Clutter.TileOak, 0);
                foreach (float x in new[] { 2.4f, 5.8f, 9.6f, 13.4f }) Cb(l, x - 0.3f, 13.2f, 1, x + 0.3f, 13.8f, 2.4f, Clutter.TileIron);
                Cb(l, 2, 4, 1.4f, 2.8f, 13.6f, 2.2f, Clutter.TilePale, 1); // Hammer
                Cb(l, 1, 3, 1.1f, 3.8f, 5, 2.5f, Clutter.TileRust);
                Cb(l, 5, 9, 1.4f, 6.6f, 13.6f, 2, Clutter.TileDark); // Säge
                Cb(l, 4.6f, 2.4f, 1.5f, 6.2f, 9, 1.8f, Clutter.TileIron);
                for (float y = 2.8f; y < 9; y += 1.2f) Cb(l, 6.2f, y, 1.5f, 6.8f, y + 0.6f, 1.8f, Clutter.TileIron);
                Rod3(l, 9, 13.4f, 1.8f, 10.8f, 5.6f, 1.8f, 0.6f, Clutter.TileRust); // Zange
                Rod3(l, 10.2f, 13.4f, 1.8f, 8.6f, 5.6f, 1.8f, 0.6f, Clutter.TileRust);
                Cb(l, 13, 9.6f, 1.4f, 13.8f, 13.6f, 2.2f, Clutter.TilePale, 1); // Feile
                Cb(l, 13.1f, 4.6f, 1.5f, 13.7f, 9.6f, 2, Clutter.TileIron);
                break;
            case "tool_pile":
                Ct(l, 2, 0, 7, 13, 0.9f, 8.2f, Clutter.TilePale, ry: 24, grain: 0); // Hammer
                Ct(l, 11.2f, 0, 2.4f, 13.8f, 1.8f, 6.2f, Clutter.TileRust, ry: 24);
                Ct(l, 3, 0.6f, 4, 13.6f, 1.5f, 5.2f, Clutter.TileOak, ry: -33, grain: 0); // Hacke
                Ct(l, 1.6f, 0.4f, 1.4f, 3.4f, 1.4f, 8.4f, Clutter.TileRust, ry: -33);
                Ct(l, 5, 0, 10.6f, 12.6f, 0.7f, 11.6f, Clutter.TileOak, ry: 8, grain: 0); // Schaufel
                Ct(l, 11.4f, 0, 9.4f, 15, 0.5f, 12.8f, Clutter.TileRust, ry: 8);
                Ct(l, 2.4f, 0, 12, 7.6f, 0.8f, 12.8f, Clutter.TileIron, ry: -12);
                Scatter(l, 306, 5, 2, 2, 14, 14, 0.8f, 1.6f, 0.6f, Clutter.TileRust);
                break;
            case "carpentry_tools":
                Cb(l, 2, 0, 3.6f, 9, 3, 6.4f, Clutter.TileOak, 0); // Hobel
                Ct(l, 4.6f, 3, 4.4f, 5.6f, 5.6f, 5.6f, Clutter.TileIron, rz: 30);
                Disk(l, 7.6f, 5, 3, 4.6f, 0.8f, Clutter.TileDark);
                Ct(l, 3, 0, 9, 12, 0.3f, 11.4f, Clutter.TileIron, ry: -14); // Säge
                Ct(l, 11.4f, 0, 8.6f, 14.6f, 1.2f, 11.4f, Clutter.TileDark, ry: -14, grain: 0);
                Ct(l, 9.6f, 0, 3, 13.6f, 2.4f, 5.6f, Clutter.TileButt, ry: 20); // Klüpfel
                Ct(l, 11, 0.6f, 5, 12, 1.6f, 9, Clutter.TilePale, ry: 20, grain: 2);
                Ct(l, 2.4f, 0, 12.6f, 8, 0.8f, 13.4f, Clutter.TileIron, ry: 9); // Beitel
                Ct(l, 8, 0, 12.3f, 10.6f, 1.2f, 13.7f, Clutter.TilePale, ry: 9, grain: 0);
                Scatter(l, 307, 5, 1, 2, 15, 14, 0.8f, 1.8f, 0, Clutter.TilePale);
                break;
            case "wheel_spoked":
            {
                var wheel = new List<ModelBox>();
                RimXY(wheel, 8, 8, 1, 3, 7.9f, 1.4f, Clutter.TileOak);
                RimXY(wheel, 8, 8, 1.2f, 2.8f, 8, 0.4f, Clutter.TileRust);
                for (int i = 0; i < 4; i++) wheel.Add(new(7.45f, 1.4f, 1.6f, 8.55f, 14.6f, 2.4f, Ck(Clutter.TilePale), RotZ: i * 45 + 8, Ox: 8, Oy: 8, Oz: 2, Grain: 1));
                SteamRound(wheel, 2, 0.6f, 4, 8, 8, 1.9f, Ck(Clutter.TileDark), Ck(Clutter.TileButt));
                l.AddRange(Tipped(wheel, -7, 0, 0, 8, 0, 3, 0, 0, 0.6f));
                break;
            }
            case "wheel_solid":
            {
                var wheel = new List<ModelBox>();
                SteamRound(wheel, 2, 1.4f, 3.4f, 8, 7, 6.9f, Ck(Clutter.TileOak));
                foreach (float x in new[] { 5.4f, 10.4f }) Cb(wheel, x, 1, 3.4f, x + 0.25f, 13, 3.5f, Clutter.TileDark);
                Cb(wheel, 2.6f, 9, 3.4f, 13.4f, 10.6f, 4, Clutter.TileDark, 0);
                Cb(wheel, 2.6f, 3.4f, 3.4f, 13.4f, 5, 4, Clutter.TileDark, 0);
                SteamRound(wheel, 2, 1, 4.6f, 8, 7, 1.5f, Ck(Clutter.TileDark), Ck(Clutter.TileButt));
                l.AddRange(Tipped(wheel, -8, 0, 0, 8, 0, 3, 0, 0, 0.4f));
                break;
            }
            case "rope_coil":
                for (int i = 0; i < 3; i++) RimXZ(l, 8 + i % 2 * 0.3f, 8, i * 1.15f, i * 1.15f + 1.2f, 4.8f - i * 0.25f, 1.5f, Clutter.TileRope);
                RimXZ(l, 8, 8, 0, 1.1f, 2.9f, 1.2f, Clutter.TileRope);
                Rod3(l, 11.6f, 3.2f, 8, 13, 0.6f, 11.6f, 1.1f, Clutter.TileRope);
                Cb(l, 9.6f, 0, 11, 13, 1.1f, 12.2f, Clutter.TileRope);
                break;
            case "pulley":
                Cb(l, 6.6f, 15.4f, 6.6f, 9.4f, 16, 9.4f, Clutter.TileIron);
                Chain(l, 8, 8, 12.4f, 15.6f, Clutter.TileIron, 0.7f);
                Cb(l, 6, 7.4f, 6.4f, 10, 12.6f, 7.2f, Clutter.TileOak, 1);
                Cb(l, 6, 7.4f, 8.8f, 10, 12.6f, 9.6f, Clutter.TileOak, 1);
                Cb(l, 6.6f, 12, 7.2f, 9.4f, 12.8f, 8.8f, Clutter.TileDark);
                SteamRound(l, 2, 7.4f, 8.6f, 8, 9.6f, 2.4f, Ck(Clutter.TilePale));
                SteamRound(l, 2, 6.2f, 9.8f, 8, 9.6f, 0.6f, Ck(Clutter.TileIron));
                Cb(l, 5.4f, 2, 7.6f, 6.1f, 9.6f, 8.4f, Clutter.TileRope);
                Cb(l, 9.9f, 4.4f, 7.6f, 10.6f, 9.6f, 8.4f, Clutter.TileRope);
                Cb(l, 9.6f, 3.6f, 7.4f, 10.9f, 4.4f, 8.6f, Clutter.TileIron);
                Cb(l, 9.6f, 2.4f, 7.6f, 10.2f, 3.6f, 8.4f, Clutter.TileIron);
                break;
            case "ladder_old":
                foreach (float x in new[] { 3.6f, 11.4f }) Rod3(l, x + 0.5f, 0.4f, 7, x + 0.5f, 15.6f, 0.8f, 1.1f, Clutter.TileOak);
                for (int i = 0; i < 6; i++)
                {
                    float y = 2 + i * 2.5f, z = 7 - 6.2f * (y - 0.4f) / 15.2f;
                    if (i == 3) Rod3(l, 4.5f, y, z, 8.6f, y - 1.6f, z + 0.5f, 0.8f, Clutter.TileDark); // eine Sprosse hängt
                    else Cb(l, 4.6f, y - 0.4f, z - 0.4f, 11.4f, y + 0.4f, z + 0.4f, Clutter.TilePale, 0);
                }
                break;
            case "scrap_pile":
                Scatter(l, 308, 10, 2, 2, 14, 14, 2, 4.6f, 2.4f, Clutter.TileRust, Clutter.TileIron, Clutter.TileRust);
                RimXZ(l, 6, 6.6f, 1.2f, 2.2f, 3.8f, 0.9f, Clutter.TileRust);
                Rod3(l, 2, 0.8f, 12, 13, 4.4f, 8, 1.3f, Clutter.TileRust);
                Rod3(l, 9, 0.8f, 2.4f, 12, 5.8f, 7, 0.8f, Clutter.TileCopper);
                Ct(l, 8, 3, 9, 13, 3.6f, 13, Clutter.TileIron, rx: 18, ry: 25);
                break;
            case "bloomery_ruined":
                Disk(l, 8, 8, 0, 2, 6.8f, Clutter.TileRubble);
                Cb(l, 3, 2, 2, 13, 11, 4, Clutter.TileTerra);
                Cb(l, 2, 2, 3, 4, 10, 12.4f, Clutter.TileTerra);
                Cb(l, 12, 2, 3, 14, 7, 12.4f, Clutter.TileTerra);
                Cb(l, 4, 2, 12, 6, 5.4f, 14, Clutter.TileTerra);
                Cb(l, 10, 2, 12, 12, 4, 14, Clutter.TileTerra);
                Cb(l, 4, 11, 2.4f, 9, 13, 3.8f, Clutter.TileTerra);
                Cb(l, 2.2f, 10, 3.4f, 3.8f, 11.6f, 7, Clutter.TileTerra);
                Cb(l, 4, 2, 4, 12, 3.4f, 12, Clutter.TileAsh);
                Scatter(l, 309, 6, 4.4f, 4.4f, 11.6f, 11.6f, 2, 4, 2.4f, Clutter.TileRust, Clutter.TileAsh);
                Cb(l, 2.9f, 5, 1.9f, 13.1f, 5.8f, 2, Clutter.TileDark);
                Ct(l, 11, 0, 12.8f, 15, 2.4f, 15.2f, Clutter.TileTerra, ry: -24, rz: 6);
                break;

            // ---------------- Ketten, Statuen, Gräber ----------------
            case "chain_hanging":
                Cb(l, 6.4f, 15.3f, 6.4f, 9.6f, 16, 9.6f, Clutter.TileRust);
                Chain(l, 8, 8, 0.8f, 15.6f, Clutter.TileRust, 1.3f);
                RimXY(l, 8, 1.6f, 7.6f, 8.4f, 1.6f, 0.5f, Clutter.TileRust);
                break;
            case "manacles":
                foreach (float x in new[] { 4f, 12f })
                {
                    Cb(l, x - 1.4f, 10.4f, 0, x + 1.4f, 13, 0.7f, Clutter.TileRust);
                    RimXY(l, x, 11.2f, 0.9f, 1.5f, 1, 0.4f, Clutter.TileIron);
                    Chain(l, x, 1.4f, 4.4f, 10.6f, Clutter.TileRust, 0.8f);
                    RimXY(l, x, 2.9f, 0.6f, 2.4f, 1.8f, 0.7f, Clutter.TileRust);
                }
                break;
            case "chain_pile":
                for (int i = 0; i < 18; i++)
                {
                    float a = i * 0.72f, r = 2 + i * 0.22f, x = 8 + r * MathF.Cos(a), z = 8 + r * MathF.Sin(a), y = i % 2 * 0.35f + (i < 6 ? 0.9f : 0);
                    float turn = -a * 180 / MathF.PI;
                    if (i % 2 == 0)
                    {
                        Ct(l, x - 0.9f, y, z - 0.6f, x + 0.9f, y + 0.5f, z - 0.2f, Clutter.TileRust, ry: turn);
                        Ct(l, x - 0.9f, y, z + 0.2f, x + 0.9f, y + 0.5f, z + 0.6f, Clutter.TileRust, ry: turn);
                    }
                    else Ct(l, x - 1, y, z - 0.2f, x + 1, y + 1.4f, z + 0.2f, Clutter.TileRust, ry: turn);
                }
                RimXZ(l, 12, 4.4f, 0, 0.8f, 1.7f, 0.6f, Clutter.TileIron);
                break;
            case "pillory":
                Cb(l, 0.4f, 0, 6.4f, 2.4f, 15, 9.6f, Clutter.TileOak, 1);
                Cb(l, 13.6f, 0, 6.4f, 15.6f, 15, 9.6f, Clutter.TileOak, 1);
                Cb(l, 2.4f, 8.4f, 7, 13.6f, 10.4f, 9, Clutter.TileDark, 0);
                Cb(l, 2.4f, 12.4f, 7, 13.6f, 14.4f, 9, Clutter.TileDark, 0);
                foreach (var (x0, x1) in new[] { (2.4f, 3.4f), (5.2f, 6.2f), (9.8f, 10.8f), (12.6f, 13.6f) }) Cb(l, x0, 10.4f, 7, x1, 12.4f, 9, Clutter.TileDark, 0);
                Cb(l, 13.2f, 9.4f, 9, 14.4f, 11.2f, 9.5f, Clutter.TileRust);
                Cb(l, 1.2f, 9.8f, 9.6f, 3.2f, 11.4f, 9.9f, Clutter.TileRust);
                Cb(l, 0, 0, 6, 3, 1, 10, Clutter.TileDark);
                Cb(l, 13, 0, 6, 16, 1, 10, Clutter.TileDark);
                break;
            case "iron_fence":
                Cb(l, 0, 3, 7.6f, 16, 3.8f, 8.4f, Clutter.TileIron);
                Cb(l, 0, 11, 7.6f, 16, 11.8f, 8.4f, Clutter.TileIron);
                for (float x = 1; x < 16; x += 2.8f)
                {
                    Cb(l, x - 0.4f, 0, 7.6f, x + 0.4f, 13.4f, 8.4f, Clutter.TileIron);
                    Cb(l, x - 0.8f, 13.4f, 7.55f, x + 0.8f, 14.2f, 8.45f, Clutter.TileIron);
                    Cb(l, x - 0.35f, 14.2f, 7.65f, x + 0.35f, 15.4f, 8.35f, Clutter.TileIron);
                }
                foreach (float x in new[] { 2.4f, 8, 13.6f }) RimXY(l, x, 7.4f, 7.7f, 8.3f, 2.4f, 0.5f, Clutter.TileRust);
                break;
            case "statue":
                Cb(l, 3, 0, 3, 13, 2, 13, Clutter.TileStone);
                Cb(l, 4, 2, 4, 12, 3, 12, Clutter.TileCarved);
                Cb(l, 5.4f, 3, 5.8f, 10.6f, 6, 10.4f, Clutter.TileStone); // Gewand, nach oben schmaler
                Cb(l, 5.8f, 6, 6, 10.2f, 8.4f, 10, Clutter.TileStone);
                Cb(l, 5.4f, 8.4f, 6.2f, 10.6f, 12.4f, 9.8f, Clutter.TileStone);
                Cb(l, 7.4f, 12.4f, 7.2f, 8.6f, 13, 8.8f, Clutter.TileStone);
                Cb(l, 6.4f, 13, 6.6f, 9.6f, 16, 9.6f, Clutter.TileStone);
                Cb(l, 6.2f, 14.6f, 6.2f, 9.8f, 16, 8, Clutter.TileStone);
                Cb(l, 4.2f, 8.6f, 7, 5.4f, 12.2f, 9, Clutter.TileStone);
                Cb(l, 10.6f, 8.6f, 7, 11.8f, 12.2f, 9, Clutter.TileStone);
                Cb(l, 4.6f, 8.6f, 9, 8, 9.8f, 11, Clutter.TileStone); // die Hände halten eine Schale
                Cb(l, 8, 8.6f, 9, 11.4f, 9.8f, 11, Clutter.TileStone);
                Disk(l, 8, 10.6f, 9.8f, 10.8f, 1.4f, Clutter.TileStone);
                foreach (float x in new[] { 6.2f, 8.2f }) Cb(l, x, 3, 10.4f, x + 0.5f, 7.6f, 10.6f, Clutter.TileCarved);
                break;
            case "bust":
                Cb(l, 4, 0, 4, 12, 1.4f, 12, Clutter.TileStone);
                Turned(l, 8, 8, 1.4f, Clutter.TileStone, (1, 3), (5.6f, 2.4f), (1, 3));
                Cb(l, 4.6f, 9, 4.6f, 11.4f, 10, 11.4f, Clutter.TileCarved);
                Cb(l, 4.4f, 10, 6, 11.6f, 11.6f, 10.4f, Clutter.TileStone);
                Cb(l, 5.6f, 11.6f, 6.6f, 10.4f, 12.4f, 9.8f, Clutter.TileStone);
                Cb(l, 7, 12.2f, 7.2f, 9, 12.8f, 8.8f, Clutter.TileStone);
                Cb(l, 6, 12.8f, 6.4f, 10, 16, 9.8f, Clutter.TileStone);
                Cb(l, 7.6f, 13.8f, 9.8f, 8.4f, 14.8f, 10.5f, Clutter.TileStone); // Nase
                Cb(l, 5.6f, 13.6f, 6, 10.4f, 16, 8.4f, Clutter.TileStone);
                Cb(l, 6.6f, 12.9f, 9.8f, 9.4f, 13.4f, 10.1f, Clutter.TileStone);
                break;
            case "statue_broken":
                Cb(l, 2, 0, 2, 9.4f, 2, 9.4f, Clutter.TileStone);
                Cb(l, 3, 2, 3, 8, 6, 8, Clutter.TileStone);
                Cb(l, 3, 6, 3, 5.6f, 8.6f, 6, Clutter.TileStone); // gebrochen
                Cb(l, 6, 6, 5, 8, 7.2f, 8, Clutter.TileStone);
                Ct(l, 6.4f, 0, 9, 13.4f, 4, 13, Clutter.TileStone, ry: -23, rz: 5); // der Rumpf liegt
                Ct(l, 10.4f, 0, 2.6f, 13.6f, 3.2f, 5.8f, Clutter.TileStone, rx: 22, ry: 35, rz: -15); // der Kopf
                Ct(l, 2.4f, 0, 10.6f, 5.4f, 1.6f, 12.4f, Clutter.TileStone, ry: 48);
                Scatter(l, 310, 6, 2, 2, 14, 14, 1, 2.4f, 0.4f, Clutter.TileRubble);
                break;
            case "grave_round":
                Cb(l, 2, 0, 5.4f, 14, 1.4f, 10, Clutter.TileStone);
                Cb(l, 3.2f, 1.4f, 6.4f, 12.8f, 9.4f, 8.6f, Clutter.TileCarved);
                Cb(l, 3.8f, 9.4f, 6.4f, 12.2f, 11, 8.6f, Clutter.TileStone);
                Cb(l, 4.8f, 11, 6.4f, 11.2f, 12.4f, 8.6f, Clutter.TileStone);
                Cb(l, 6.2f, 12.4f, 6.4f, 9.8f, 13.4f, 8.6f, Clutter.TileStone);
                Cb(l, 7.4f, 10.2f, 8.6f, 8.6f, 12.6f, 8.9f, Clutter.TileDark);
                Cb(l, 6.4f, 11.2f, 8.6f, 9.6f, 11.9f, 8.95f, Clutter.TileDark);
                Scatter(l, 311, 4, 2, 9, 14, 12, 1, 2, 0, Clutter.TileGreens);
                break;
            case "grave_cross":
                Cb(l, 4, 0, 6, 12, 1.6f, 10, Clutter.TileRubble);
                Cb(l, 5.4f, 1.6f, 6.4f, 10.6f, 3, 9.6f, Clutter.TileStone);
                Cb(l, 7, 3, 7, 9, 16, 9, Clutter.TileStone);
                Cb(l, 3, 10.4f, 7.05f, 13, 12.4f, 8.95f, Clutter.TileStone);
                RimXY(l, 8, 11.4f, 7.4f, 8.6f, 3.4f, 0.9f, Clutter.TileStone);
                Cb(l, 6.4f, 4.4f, 9, 9.6f, 6.6f, 9.3f, Clutter.TileCarved);
                break;
            case "grave_broken":
                Cb(l, 2, 0, 4, 14, 1.4f, 8, Clutter.TileStone);
                Cb(l, 3.2f, 1.4f, 5, 12.8f, 4.6f, 7.2f, Clutter.TileCarved);
                Cb(l, 3.2f, 4.6f, 5, 7.6f, 6.6f, 7.2f, Clutter.TileStone);
                Cb(l, 7.6f, 4.6f, 5, 9.4f, 5.4f, 7.2f, Clutter.TileStone);
                Ct(l, 4.4f, 0, 8.6f, 12.4f, 1.8f, 12, Clutter.TileCarved, ry: 17, rx: -6);
                Ct(l, 11, 0, 9.4f, 13.4f, 1.4f, 11.4f, Clutter.TileStone, ry: -30);
                Scatter(l, 312, 4, 2, 7, 14, 12, 1, 2.2f, 0, Clutter.TileRubble);
                break;
            case "coffin":
                Cb(l, 4, 0, 1, 12, 1, 15, Clutter.TileDark, 2);
                Cb(l, 3.4f, 1, 0.4f, 4.6f, 5, 15.6f, Clutter.TileOak, 2);
                Cb(l, 11.4f, 1, 0.4f, 12.6f, 5, 15.6f, Clutter.TileOak, 2);
                Cb(l, 4.6f, 1, 0.4f, 11.4f, 5, 1.6f, Clutter.TileOak, 0);
                Cb(l, 4.6f, 1, 14.4f, 11.4f, 5, 15.6f, Clutter.TileOak, 0);
                Cb(l, 4.6f, 1, 1.6f, 11.4f, 1.6f, 14.4f, Clutter.TileCanvas);
                l.Add(new(3, 5, 0, 13, 6.2f, 16, Ck(Clutter.TileDark), RotY: 7, RotZ: -5, Ox: 3, Oy: 5, Oz: 8, Grain: 2)); // der Deckel ist verrutscht
                l.Add(new(7.4f, 6.2f, 3, 8.6f, 6.5f, 11, Ck(Clutter.TileIron), RotY: 7, RotZ: -5, Ox: 3, Oy: 5, Oz: 8));
                l.Add(new(5.8f, 6.2f, 4.6f, 10.2f, 6.55f, 5.8f, Ck(Clutter.TileIron), RotY: 7, RotZ: -5, Ox: 3, Oy: 5, Oz: 8));
                foreach (float z in new[] { 3f, 12 })
                {
                    Cb(l, 3, 2.4f, z, 3.4f, 3.6f, z + 1.6f, Clutter.TileRust);
                    Cb(l, 12.6f, 2.4f, z, 13, 3.6f, z + 1.6f, Clutter.TileRust);
                }
                break;
            case "skeleton":
                Skull(l, 4.4f, 0, 4);
                for (int i = 0; i < 8; i++) Cb(l, 6 + i * 0.6f, 0, 5.4f + i * 0.75f, 6.9f + i * 0.6f, 0.9f, 6 + i * 0.75f, Clutter.TileBone); // Wirbel
                for (int i = 0; i < 4; i++)
                {
                    float x = 6.6f + i * 0.9f, z = 6 + i * 1.1f;
                    Rod3(l, x, 0.5f, z, x + 2.6f, 1.8f, z - 1.6f, 0.55f, Clutter.TileBone);
                    Rod3(l, x + 2.6f, 1.8f, z - 1.6f, x + 3.9f, 0.4f, z - 2.4f, 0.55f, Clutter.TileBone); // genau in Richtung der Rippe, fast gleiche Flächen flimmerten
                    Rod3(l, x, 0.5f, z, x - 2.2f, 1.6f, z + 1.6f, 0.55f, Clutter.TileBone);
                }
                Bone(l, 9, 0, 13.4f, 6, -18);
                Bone(l, 12.4f, 0, 11.4f, 5, -62);
                Bone(l, 3.6f, 0, 10, 5, 70);
                break;
            case "bell":
                Cb(l, 3, 0, 4, 13, 1.6f, 6, Clutter.TileDark, 0);
                Cb(l, 3, 0, 10, 13, 1.6f, 12, Clutter.TileDark, 0);
                Turned(l, 8, 8, 1.6f, Clutter.TileCopper, (1, 5), (1.2f, 4.3f), (3, 3.6f), (2, 3.2f), (1, 2.6f), (0.6f, 1.6f));
                RimXY(l, 8, 11.4f, 7.4f, 8.6f, 1.6f, 0.7f, Clutter.TileRust);
                Cb(l, 9.2f, 1.8f, 12.3f, 9.6f, 5, 12.6f, Clutter.TileDark); // der Sprung
                Cb(l, 9.5f, 4.8f, 11.4f, 9.9f, 7.4f, 11.7f, Clutter.TileDark);
                break;

            // ---------------- Schutt ----------------
            case "rubble_stone":
                Scatter(l, 320, 16, 0.4f, 0.4f, 15.6f, 15.6f, 2, 5.4f, 2.6f, Clutter.TileRubble, Clutter.TileStone);
                break;
            case "rubble_brick":
            {
                for (int i = 0; i < 9; i++)
                {
                    float x = 2.4f + i * 7 % 11, z = 2.4f + i * 5 % 11, y = i >= 6 ? 1.8f : 0, turn = i * 47 % 180;
                    Ct(l, x - 2, y, z - 1, x + 2, y + 1.8f, z + 1, Clutter.TileBrick, rx: (i % 3 - 1) * 6, ry: turn);
                }
                Scatter(l, 321, 7, 1, 1, 15, 15, 1, 2, 0.6f, Clutter.TileBrick);
                break;
            }
            case "rubble_wood":
                Ct(l, 1, 0, 4, 14, 1.2f, 6.4f, Clutter.TileOak, ry: 18, grain: 0);
                Ct(l, 3, 1, 8, 16, 2, 10, Clutter.TileOak, ry: -29, rz: 7, grain: 0);
                Ct(l, 0.6f, 0, 10.6f, 9, 1, 12.4f, Clutter.TilePale, ry: 41, grain: 0);
                Ct(l, 6, 1.6f, 3, 8, 3.6f, 13, Clutter.TileDark, rx: 12, ry: 8, grain: 2);
                Ct(l, 9, 0, 11.6f, 15, 0.8f, 13, Clutter.TilePale, ry: -12, grain: 0);
                Scatter(l, 322, 9, 1, 1, 15, 15, 0.8f, 2.2f, 0.8f, Clutter.TilePale, Clutter.TileOak);
                Cb(l, 11.6f, 2, 5, 12, 4.4f, 5.4f, Clutter.TileRust); // ein Nagel
                break;
            case "rubble_mixed":
                Scatter(l, 323, 12, 0.4f, 0.4f, 15.6f, 15.6f, 2, 5, 3, Clutter.TileRubble, Clutter.TileBrick, Clutter.TileStone, Clutter.TileTerra);
                Ct(l, 2, 1.6f, 5, 14, 3, 7, Clutter.TileOak, ry: 33, rz: 8, grain: 0);
                Ct(l, 4, 2, 9, 15, 3, 10.6f, Clutter.TileDark, ry: -20, rz: -10, grain: 0);
                break;
            case "cloth_pile":
                Ct(l, 2.4f, 0, 3, 11, 1.8f, 11.4f, Clutter.TileCanvas, ry: 14);
                Ct(l, 6, 0.6f, 6, 13.4f, 2.4f, 13, Clutter.TileBlue, rz: 6, ry: -25);
                Ct(l, 4, 1.6f, 5, 10.6f, 3.2f, 10, Clutter.TileRed, rx: -8, ry: 37);
                Ct(l, 7, 2.6f, 5.4f, 11, 3.8f, 9.4f, Clutter.TileCanvas, rz: -12, ry: 8);
                Ct(l, 2, 0, 10.6f, 7, 0.8f, 13.8f, Clutter.TileLeather, ry: -33);
                Ct(l, 9.6f, 0, 2.2f, 13.8f, 1, 5.6f, Clutter.TileRed, ry: 52);
                break;
            case "bone_pile":
                Skull(l, 8.6f, 1.2f, 7);
                Bone(l, 6, 0, 5, 7, 24);
                Bone(l, 9.6f, 0, 11.4f, 8, -16);
                Bone(l, 4.6f, 0.4f, 9.4f, 6, 78, 8);
                Bone(l, 11.4f, 0.6f, 6.4f, 6, -71, -10);
                Bone(l, 7.4f, 1, 10, 5, 46);
                Bone(l, 7, 1.4f, 7.4f, 6, -38, 12);
                Bone(l, 11, 0, 9, 4, 8);
                break;
            case "trash":
                Disk(l, 5, 5.4f, 0, 0.7f, 2.4f, Clutter.TileTerra);
                Scatter(l, 324, 13, 1, 1, 15, 15, 1, 3, 1.2f, Clutter.TileTerra, Clutter.TileCanvas, Clutter.TileRust, Clutter.TilePale, Clutter.TileStraw, Clutter.TileLeather);
                RimXZ(l, 10.6f, 10, 0.4f, 1.2f, 2.4f, 0.5f, Clutter.TileRust);
                Bone(l, 6, 0, 11.6f, 3.4f, 30);
                Ct(l, 9, 0, 4, 13.4f, 0.4f, 7, Clutter.TilePaper, ry: 19);
                break;
            default: FindShape(l, key, lit); break; // Knochen, Wracks, Tanks, Kleider, Händlerauslagen (Models.Finds.cs)
        }
    }

    // ---------------- Gemeinsame Gestelle ----------------

    private static void Counter(List<ModelBox> l)
    {
        Cb(l, 0, 11.4f, 3, 16, 13, 13, Clutter.TileOak, 0);
        for (int i = 0; i < 5; i++) Cb(l, 0.6f + i * 3, 0.8f, 11.4f, 3.4f + i * 3, 11.4f, 12.2f + i % 2 * 0.25f, Clutter.TilePale, 1);
        foreach (float x in new[] { 0.4f, 14.2f })
        {
            Cb(l, x, 0, 11, x + 1.4f, 11.4f, 12.8f, Clutter.TileDark, 1);
            Cb(l, x, 0, 3.4f, x + 1.4f, 11.4f, 4.8f, Clutter.TileDark, 1);
            Cb(l, x + 0.3f, 1.4f, 4.8f, x + 1.1f, 10.6f, 11, Clutter.TileOak, 2);
        }
        Cb(l, 1.6f, 5, 3.6f, 14.4f, 6, 11.4f, Clutter.TileOak, 0);
        Cb(l, 0.6f, 2.6f, 12.2f, 15.4f, 3.6f, 12.7f, Clutter.TileDark, 0);
        Cb(l, 10.6f, 13, 4.6f, 14, 15, 7.6f, Clutter.TileDark, 0); // Geldkasten
        Cb(l, 11.9f, 13.4f, 7.6f, 12.7f, 14.4f, 7.9f, Clutter.TileBrass);
        Cb(l, 3, 6, 5, 7, 9, 9, Clutter.TileCanvas);
    }

    private static void GoodsTable(List<ModelBox> l)
    {
        Cb(l, 0, 8.4f, 2, 16, 10, 14, Clutter.TileOak, 0);
        foreach (float x in new[] { 1.4f, 13.4f })
        {
            Rod3(l, x + 0.6f, 0.4f, 3, x + 0.6f, 8.4f, 12, 1.3f, Clutter.TileDark);
            Rod3(l, x + 0.6f, 0.4f, 13, x + 0.6f, 8.4f, 4, 1.3f, Clutter.TileDark);
        }
        Cb(l, 2, 3.8f, 7.4f, 14, 5, 8.6f, Clutter.TileDark, 0);
        SteamRound(l, 0, 1, 8, 11.4f, 4.4f, 1.4f, Ck(Clutter.TileRed), Ck(Clutter.TilePaper));
        SteamRound(l, 0, 1.4f, 7.4f, 11.4f, 7.4f, 1.4f, Ck(Clutter.TileBlue), Ck(Clutter.TilePaper));
        SteamRound(l, 0, 1.8f, 7, 13.4f, 5.8f, 1.2f, Ck(Clutter.TileCanvas), Ck(Clutter.TilePaper));
        Pot(l, 12.4f, 10, 5.2f, 2, 4.6f, Clutter.TileGlaze);
        Turned(l, 11, 10.6f, 10, Clutter.TileStraw, (0.6f, 2.4f), (1.2f, 2.9f));
        Turned(l, 10.2f, 10.4f, 11.4f, Clutter.TilePale, (0.8f, 1.3f), (0.6f, 0.9f));
        Turned(l, 12, 11.2f, 11.6f, Clutter.TilePale, (0.7f, 1.2f), (0.5f, 0.8f));
        RimXZ(l, 4.4f, 11, 10, 10.9f, 1.9f, 0.9f, Clutter.TileRope);
    }

    private static void VegetableStand(List<ModelBox> l)
    {
        foreach (float x in new[] { 0.6f, 14 })
        {
            Cb(l, x, 0, 2.6f, x + 1.4f, 9.6f, 4, Clutter.TileDark, 1);
            Cb(l, x, 0, 12, x + 1.4f, 5.6f, 13.4f, Clutter.TileDark, 1);
        }
        const float rx = 20, oy = 7, oz = 8;
        void Slant(float x0, float y0, float z0, float x1, float y1, float z1, int tile, int grain = -1) =>
            l.Add(new(x0, y0, z0, x1, y1, z1, Ck(tile), RotX: rx, Ox: 8, Oy: oy, Oz: oz, Grain: grain));
        Slant(0, 6, 2, 16, 7, 14, Clutter.TileOak, 0);
        Slant(0, 7, 2, 0.8f, 9.4f, 14, Clutter.TilePale, 2);
        Slant(15.2f, 7, 2, 16, 9.4f, 14, Clutter.TilePale, 2);
        Slant(7.6f, 7, 2, 8.4f, 9, 14, Clutter.TilePale, 2);
        Slant(0.8f, 7, 13.2f, 15.2f, 8.6f, 14, Clutter.TilePale, 0);
        Slant(0.8f, 7, 2, 15.2f, 9.6f, 2.8f, Clutter.TilePale, 0);
        Slant(0.8f, 7, 2.8f, 7.6f, 8.2f, 13.2f, Clutter.TileGreens);
        Slant(8.4f, 7, 2.8f, 15.2f, 8.2f, 13.2f, Clutter.TileFruit);
        for (int i = 0; i < 9; i++)
        {
            float x = 1.4f + i % 3 * 2 + i / 6 * 0.4f, z = 3.6f + i / 3 * 3.2f;
            Slant(x, 8.2f, z, x + 1.8f, 9.6f + i % 2 * 0.4f, z + 1.8f, Clutter.TileGreens);
            Slant(x + 7.6f, 8.2f, z + 0.4f, x + 9.2f, 9.4f, z + 2, Clutter.TileFruit);
        }
        Cb(l, 3, 0, 5, 9, 3.6f, 11, Clutter.TileStraw);
    }

    private static void PotteryStand(List<ModelBox> l)
    {
        foreach (float x in new[] { 1f, 13.8f })
        foreach (float z in new[] { 3f, 11.8f })
            Cb(l, x, 0, z, x + 1.2f, 10.8f, z + 1.2f, Clutter.TileDark, 1);
        Cb(l, 1, 2.8f, 3, 15, 3.8f, 13, Clutter.TileOak, 0);
        Cb(l, 1, 9.2f, 3, 15, 10.2f, 13, Clutter.TileOak, 0);
        Pot(l, 4.2f, 3.8f, 7, 2.4f, 5, Clutter.TileTerra);
        Pot(l, 9.2f, 3.8f, 9, 2, 4.4f, Clutter.TileTerra);
        Disk(l, 12.6f, 6, 3.8f, 5.6f, 1.8f, Clutter.TileGlaze);
        Pot(l, 3.8f, 10.2f, 8, 1.8f, 3.8f, Clutter.TileGlaze);
        Pot(l, 8.2f, 10.2f, 7, 2.2f, 3.6f, Clutter.TilePainted);
        Pot(l, 12.4f, 10.2f, 9, 1.6f, 3.4f, Clutter.TileTerra);
        Disk(l, 11, 5, 10.2f, 10.8f, 1.6f, Clutter.TileTerra);
        Disk(l, 11, 5, 10.8f, 11.4f, 1.6f, Clutter.TilePainted);
        Disk(l, 6, 8, 0, 2.6f, 2.4f, Clutter.TileTerra);
    }

    /// <summary>Wandleiste und zwei Streben unter einem Vordach.</summary>
    private static void AwningFrame(List<ModelBox> l)
    {
        Cb(l, 0, 6.6f, 0, 16, 8, 1, Clutter.TileOak, 0);
        foreach (float x in new[] { 1.2f, 14.8f })
        {
            Rod3(l, x, 7.4f, 0.6f, x, 12.4f, 12.4f, 1, Clutter.TileDark);
            Cb(l, x - 0.6f, 6, 0, x + 0.6f, 16, 1.2f, Clutter.TileDark, 1);
        }
        l.Add(new(0.4f, 13, 14.2f, 15.6f, 13.8f, 15.4f, Ck(Clutter.TileDark), RotX: 12, Ox: 8, Oy: 14, Oz: 8, Grain: 0));
    }

    /// <summary>Tuchdach, schräg nach vorn, mit gezacktem Behang.</summary>
    private static void Awning(List<ModelBox> l, int cloth)
    {
        AwningFrame(l);
        l.Add(new(0, 13.8f, 0, 16, 14.4f, 16, Ck(cloth), RotX: 12, Ox: 8, Oy: 14, Oz: 8));
        for (float x = 0; x < 15.9f; x += 3.2f)
        {
            l.Add(new(x, 12.4f, 15.6f, x + 3.2f, 13.8f, 16.05f, Ck(cloth), RotX: 12, Ox: 8, Oy: 14, Oz: 8));
            l.Add(new(x + 0.8f, 11.4f, 15.6f, x + 2.4f, 12.4f, 16.05f, Ck(cloth), RotX: 12, Ox: 8, Oy: 14, Oz: 8));
        }
    }

    private static void LanternShape(List<ModelBox> l, float cx, float cz, float y, int metal, bool lit)
    {
        Cb(l, cx - 3, y, cz - 3, cx + 3, y + 1, cz + 3, metal);
        foreach (float x in new[] { cx - 2.8f, cx + 2.1f })
        foreach (float z in new[] { cz - 2.8f, cz + 2.1f })
            Cb(l, x, y + 1, z, x + 0.7f, y + 6.6f, z + 0.7f, metal);
        Cb(l, cx - 2.1f, y + 1, cz - 2.6f, cx + 2.1f, y + 6.6f, cz - 2.3f, lit ? Clutter.TileGlow : Clutter.TileGlass); // Scheibe hinten
        Cb(l, cx - 2.1f, y + 3.6f, cz + 2.3f, cx + 2.1f, y + 4, cz + 2.6f, metal);
        Cb(l, cx - 3, y + 6.6f, cz - 3, cx + 3, y + 7.6f, cz + 3, metal);
        Cb(l, cx - 2, y + 7.6f, cz - 2, cx + 2, y + 8.6f, cz + 2, metal);
        Cb(l, cx - 1, y + 8.6f, cz - 1, cx + 1, y + 9.4f, cz + 1, metal);
        Candle(l, cx, y + 1, cz, 1.9f, 1.6f);
    }

    private static void Brazier(List<ModelBox> l, int inside)
    {
        for (int i = 0; i < 3; i++)
        {
            float a = i * MathF.Tau / 3 + 0.5f;
            Rod3(l, 8 + 5 * MathF.Cos(a), 0.4f, 8 + 5 * MathF.Sin(a), 8 + 2.6f * MathF.Cos(a), 6.4f, 8 + 2.6f * MathF.Sin(a), 1.1f, Clutter.TileIron);
        }
        RimXZ(l, 8, 8, 2.6f, 3.4f, 3.8f, 0.6f, Clutter.TileIron);
        Turned(l, 8, 8, 5.6f, Clutter.TileIron, (1, 3.2f), (1.2f, 4.8f), (0.8f, 5.4f));
        RimXZ(l, 8, 8, 8.6f, 10.4f, 6, 1.1f, Clutter.TileIron);
        Disk(l, 8, 8, 8.6f, 9.4f, 4.8f, inside);
        Scatter(l, 330, 7, 4.6f, 4.6f, 11.4f, 11.4f, 1.4f, 2.6f, 9.6f, inside == Clutter.TileEmber ? Clutter.TileEmber : Clutter.TileAsh, Clutter.TileDark);
    }

    private static void LongTable(List<ModelBox> l)
    {
        for (int i = 0; i < 3; i++) Cb(l, 0, 12.2f, 2 + i * 4.05f, 16, 14, 2 + i * 4.05f + 3.9f, Clutter.TileOak, 0);
        Legs(l, 1, 3, 15, 13, 12.2f, 1.8f, Clutter.TileDark);
        Cb(l, 2.8f, 3, 7.3f, 13.2f, 4.4f, 8.7f, Clutter.TileDark, 0);
        foreach (float x in new[] { 1.2f, 13.6f }) Cb(l, x, 3, 4.8f, x + 1.2f, 4.4f, 11.2f, Clutter.TileDark, 2);
    }

    private static void Runner(List<ModelBox> l, int cloth)
    {
        Cb(l, 0, 14, 5, 16, 14.3f, 11, cloth);
        foreach (float x in new[] { -0.25f, 16 })
        {
            Cb(l, x, 9.6f, 5, x + 0.25f, 14.3f, 11, cloth);
            Cb(l, x, 8.8f, 5.6f, x + 0.25f, 9.6f, 10.4f, Clutter.TileGold);
        }
        Disk(l, 4.4f, 8, 14.3f, 14.7f, 2.2f, Clutter.TilePale);
        Turned(l, 10.6f, 6.6f, 14.3f, Clutter.TileBrass, (0.3f, 1.2f), (0.9f, 0.4f), (1.1f, 1.1f));
    }

    private static void Chair(List<ModelBox> l)
    {
        Cb(l, 4, 7.6f, 4, 12, 9, 12, Clutter.TileOak, 0);
        Legs(l, 4, 4, 12, 12, 7.6f, 1.3f, Clutter.TileDark);
        Cb(l, 4, 9, 4, 5.3f, 16, 5.3f, Clutter.TileDark, 1);
        Cb(l, 10.7f, 9, 4, 12, 16, 5.3f, Clutter.TileDark, 1);
        Cb(l, 5.3f, 11.4f, 4.2f, 10.7f, 12.6f, 5, Clutter.TileOak, 0);
        Cb(l, 5.3f, 13.8f, 4.2f, 10.7f, 15.4f, 5, Clutter.TileOak, 0);
        Cb(l, 5.3f, 2.6f, 4.3f, 10.7f, 3.6f, 5, Clutter.TileDark, 0);
        Cb(l, 4.3f, 3.4f, 5.3f, 5, 4.4f, 10.7f, Clutter.TileDark, 2);
        Cb(l, 11, 3.4f, 5.3f, 11.7f, 4.4f, 10.7f, Clutter.TileDark, 2);
    }

    private static void ShelfBoards(List<ModelBox> l)
    {
        Cb(l, 0, 7, 0, 16, 8, 5, Clutter.TileOak, 0);
        Cb(l, 0, 12, 0, 16, 13, 4.4f, Clutter.TileOak, 0);
        foreach (float x in new[] { 1.4f, 13.6f })
        {
            Cb(l, x, 4, 0, x + 1, 7, 1, Clutter.TileDark, 1);
            Rod3(l, x + 0.5f, 4.4f, 0.6f, x + 0.5f, 7, 4.2f, 0.8f, Clutter.TileDark);
            Cb(l, x, 8, 0, x + 1, 12, 0.7f, Clutter.TileDark, 1);
        }
    }

    private static void Jar(List<ModelBox> l, float cx, float y, float cz, float r, float h, int inside)
    {
        Disk(l, cx, cz, y, y + h * 0.66f, r, inside);
        Disk(l, cx, cz, y + h * 0.62f, y + h * 0.84f, r, Clutter.TileGlass); // keine Lage unter einem halben Pixel (sonst flimmert es)
        Disk(l, cx, cz, y + h * 0.74f, y + h, r * 0.7f, Clutter.TileGlass);
        Disk(l, cx, cz, y + h * 0.94f, y + h + 0.35f, r * 0.82f, Clutter.TileLeather);
    }

    private static void Lectern(List<ModelBox> l)
    {
        Cb(l, 3.4f, 0, 3.4f, 12.6f, 1.4f, 12.6f, Clutter.TileDark, 0);
        Turned(l, 8, 8, 1.4f, Clutter.TileDark, (1, 2.4f), (7.4f, 1.3f), (1.2f, 2));
        l.Add(new(3, 12.6f, 3.6f, 13, 13.6f, 12.4f, Ck(Clutter.TileOak), RotX: 20, Ox: 8, Oy: 13, Oz: 8, Grain: 0));
        l.Add(new(3, 13.6f, 11.6f, 13, 14.6f, 12.4f, Ck(Clutter.TileDark), RotX: 20, Ox: 8, Oy: 13, Oz: 8, Grain: 0));
        Cb(l, 6, 11, 6, 10, 12.4f, 10, Clutter.TileDark);
    }
}
