using System.Numerics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Weiterer Zierat: Kleider, Stoffe, Schuhe, Geschirr, Spielzeug und Felle, dazu die Auslagen der neun Händlerarten.</summary>
public static partial class Models
{
    // ---------------- Stoff und Leder ----------------

    /// <summary>Zusammengelegtes Stück Stoff, der runde Bug nach vorn; Mitte unten bei (cx, y, cz).</summary>
    private static void Folded(List<ModelBox> l, float cx, float y, float cz, float w, float h, float d, int tile, float turn = 0) =>
        At(l, cx, y, cz, m =>
        {
            float t = h / 2;
            Cb(m, -w / 2, 0, -d / 2, w / 2, t - 0.08f, d / 2 - t * 0.8f, tile);
            Cb(m, -w / 2 + 0.12f, t + 0.04f, -d / 2 + 0.2f, w / 2 - 0.1f, h, d / 2 - t * 0.8f, tile);
            RollAlongX(m, -w / 2 + 0.05f, w / 2 - 0.05f, t, d / 2 - t, t * 0.98f, tile);
        }, ry: turn);

    /// <summary>Schuh um den Ursprung, Spitze nach +Z; <paramref name="shaft"/> ist die Höhe des Schafts.</summary>
    private static void Shoe(List<ModelBox> l, float shaft, int tile)
    {
        const int sole = Clutter.TileDark;
        Cb(l, -0.95f, 0, -2.1f, 0.95f, 0.4f, 1.5f, sole);
        Cb(l, -0.75f, 0, 1.5f, 0.75f, 0.4f, 2.4f, sole);
        Cb(l, -0.9f, 0.4f, -2, 0.9f, 1.7f, 0.2f, tile);
        Ct(l, -0.85f, 0.5f, -0.4f, 0.85f, 1.45f, 1.7f, tile, rx: 10);
        Cb(l, -0.65f, 0.4f, 1.5f, 0.65f, 1.1f, 2.3f, tile);
        Cb(l, -0.88f, 1.6f, -1.95f, 0.88f, 1.7f + shaft, -0.1f, tile);
        Cb(l, -0.98f, 1.2f + shaft, -2.05f, 0.98f, 1.9f + shaft, 0, tile);
        Cb(l, -0.65f, 1.5f + shaft, -1.7f, 0.65f, 2 + shaft, -0.35f, Clutter.TileAsh);
        for (int i = 0; i < 2 + (int)(shaft / 1.2f); i++) Cb(l, -0.55f, 1 + i * 0.75f, i == 0 ? 0.5f : -0.15f, 0.55f, 1.25f + i * 0.75f, i == 0 ? 0.95f : 0.12f, Clutter.TileRope); // Schnürung
    }

    /// <summary>Kleidungsstück an einem Haken, Schultern bei y; hängt nach unten, Vorderseite +Z.</summary>
    private static void Hung(List<ModelBox> l, float x, float y, float z, float len, float wide, int tile, int trim, bool sleeves = true, float turn = 0) =>
        At(l, x, y, z, m =>
        {
            foreach (float s in new[] { -1f, 1f })
            {
                Slat(m, V(0, 0.2f, 0), V(s * wide * 0.5f, -0.9f, 0), V(0, 1, 0), 1.7f, 0.9f, tile, -1); // Schultern
                if (sleeves) Bow(m, tile, 1.35f, 1.2f, V(s * wide * 0.46f, -1, 0), V(s * wide * 0.6f, -len * 0.3f, 0.2f), V(s * wide * 0.56f, -len * 0.62f, 0.4f));
                if (sleeves) Cb(m, s * wide * 0.56f - 0.7f, -len * 0.66f, -0.35f, s * wide * 0.56f + 0.7f, -len * 0.6f, 1.1f, trim);
            }
            Cb(m, -wide * 0.44f, -len * 0.45f, -0.8f, wide * 0.44f, -0.5f, 0.8f, tile);
            Cb(m, -wide * 0.4f, -len * 0.5f, -0.92f, wide * 0.4f, -len * 0.42f, 0.92f, trim); // Gürtel
            Cb(m, -wide * 0.5f, -len * 0.8f, -0.95f, wide * 0.5f, -len * 0.46f, 0.95f, tile);
            Cb(m, -wide * 0.56f, -len, -1.1f, wide * 0.1f, -len * 0.76f, 1.1f, tile);
            Cb(m, wide * 0.02f, -len * 0.97f, -1.2f, wide * 0.56f, -len * 0.74f, 1, tile);
            Cb(m, -wide * 0.55f, -len - 0.2f, -1.18f, wide * 0.09f, -len + 0.4f, 1.18f, trim);
            Cb(m, -0.3f, -len * 0.42f, 0.7f, 0.3f, -0.4f, 0.98f, trim); // Knopfleiste
            Cb(m, -0.9f, -0.5f, -0.7f, 0.9f, 0.5f, 0.7f, trim); // Kragen
        }, ry: turn);

    /// <summary>
    /// Tierfell, flach ausgebreitet, um den Ursprung, Kopf nach −Z, Maß 1 = 12 lang; unten die helle Hautseite, die an den Rändern hervorschaut.
    /// </summary>
    private static void Pelt(List<ModelBox> l, float s, int fur, float thick = 0.55f, bool head = false)
    {
        void Part(float x0, float z0, float x1, float z1, float turn = 0, float lift = 0)
        {
            Ct(l, x0 * s, thick * 0.4f + lift, z0 * s, x1 * s, thick + lift, z1 * s, fur, ry: turn);
            Ct(l, x0 * s - 0.22f, 0, z0 * s - 0.22f, x1 * s + 0.22f, thick * 0.55f, z1 * s + 0.22f, Clutter.TileSkin, ry: turn);
        }
        Part(-2.6f, -4, 2.6f, 4.2f);
        Part(-3.2f, -2.4f, 3.1f, 2.6f, 0, 0.12f);
        Part(-1.4f, -5.8f, 1.4f, -3.6f, 0, 0.06f);
        Part(-0.4f, 4, 0.45f, 6.2f, 6);
        foreach (float d in new[] { -1f, 1f })
        {
            Part(d * 3.6f - 1.7f, -4.3f, d * 3.6f + 1.7f, -2.7f, d * 24, 0.18f);
            Part(d * 5.3f - 0.8f, -4.9f, d * 5.3f + 0.8f, -3.8f, d * 34, 0.05f);
            Part(d * 3.4f - 1.7f, 2.7f, d * 3.4f + 1.7f, 4.4f, d * -28, 0.18f);
            Part(d * 5.1f - 0.8f, 3.9f, d * 5.1f + 0.8f, 5, d * -38, 0.05f);
        }
        Ct(l, -0.55f * s, thick * 0.5f, -5 * s, 0.55f * s, thick + 0.28f, 4 * s, Clutter.TileFur); // dunkler Aalstrich
        if (!head) return;
        Cb(l, -1.3f * s, 0.2f, -7.6f * s, 1.3f * s, 1.9f, -5.4f * s, fur);
        Cb(l, -0.75f * s, 0.2f, -8.9f * s, 0.75f * s, 1.3f, -7.4f * s, fur);
        Cb(l, -0.4f * s, 0.7f, -9.15f * s, 0.4f * s, 1.4f, -8.7f * s, Clutter.TileDark);
        foreach (float d in new[] { -1f, 1f }) Ct(l, d * 1.1f * s - 0.55f, 1.6f, -6.1f * s, d * 1.1f * s + 0.55f, 2.7f, -5.6f * s, fur, rz: d * -18);
    }

    /// <summary>Pralles Kissen mit Quasten, um den Ursprung.</summary>
    private static void Cushion(List<ModelBox> l, float w, float h, float d, int tile, int trim)
    {
        Cb(l, -w / 2, h * 0.32f, -d / 2, w / 2, h * 0.68f, d / 2, tile);
        Cb(l, -w * 0.42f, h * 0.12f, -d * 0.42f, w * 0.42f, h * 0.88f, d * 0.42f, tile);
        Cb(l, -w * 0.3f, 0, -d * 0.3f, w * 0.3f, h, d * 0.3f, tile);
        Cb(l, -0.4f, h - 0.15f, -0.4f, 0.4f, h + 0.25f, 0.4f, trim);
        foreach (float x in new[] { -1f, 1f })
        foreach (float z in new[] { -1f, 1f }) Ct(l, x * w / 2 - 0.45f, h * 0.3f, z * d / 2 - 0.45f, x * w / 2 + 0.45f, h * 0.72f, z * d / 2 + 0.45f, trim, ry: 45);
    }

    // ---------------- Geschirr und Spielzeug ----------------

    private static void Plate(List<ModelBox> l, float cx, float y, float cz, float r, int tile)
    {
        Disk(l, cx, cz, y, y + 0.5f, r * 0.62f, tile);
        RimXZ(l, cx, cz, y + 0.25f, y + 0.8f, r, r * 0.42f, tile);
    }

    private static void Bowl(List<ModelBox> l, float cx, float y, float cz, float r, float h, int tile, int inside = -1)
    {
        Disk(l, cx, cz, y, y + h * 0.3f + 0.1f, r * 0.55f, tile);
        Disk(l, cx, cz, y + h * 0.25f, y + h * 0.62f, r * 0.84f, tile);
        RimXZ(l, cx, cz, y + h * 0.55f, y + h, r, 0.5f, tile);
        Disk(l, cx, cz, y + h * 0.6f, y + h * 0.78f, r * 0.8f, inside < 0 ? Clutter.TileDark : inside);
    }

    private static void Mug(List<ModelBox> l, float cx, float y, float cz, float r, float h, int tile, float turn = 0)
    {
        Disk(l, cx, cz, y, y + h, r, tile);
        Disk(l, cx, cz, y + h - 0.35f, y + h + 0.12f, r * 0.74f, Clutter.TileDark);
        At(l, cx, y, cz, m => { Cb(m, r * 0.9f, h * 0.68f, -0.25f, r + 1, h * 0.86f, 0.25f, tile); Cb(m, r * 0.9f, h * 0.18f, -0.25f, r + 1, h * 0.36f, 0.25f, tile); Cb(m, r + 0.6f, h * 0.2f, -0.27f, r + 1.06f, h * 0.84f, 0.27f, tile); }, ry: turn);
    }

    /// <summary>Pferdchen um den Ursprung, Kopf nach +X, 7 hoch.</summary>
    private static void ToyHorse(List<ModelBox> l, int body, int mane, int saddle)
    {
        RollAlongX(l, -2.6f, 2.6f, 3.8f, 0, 1.3f, body);
        foreach (float x in new[] { -2f, 1.9f }) foreach (float z in new[] { -0.8f, 0.8f }) Rod3(l, x, 3.4f, z, x + (x > 0 ? 0.4f : -0.4f), 0.2f, z * 1.15f, 0.75f, body);
        Slat(l, V(1.9f, 4.2f, 0), V(3.4f, 6.8f, 0), V(1, -0.5f, 0), 1.3f, 1.4f, body);
        Slat(l, V(3, 6.8f, 0), V(5.1f, 6, 0), V(0.3f, 1, 0), 1.1f, 1.2f, body);
        Slat(l, V(1.2f, 4.9f, 0), V(2.8f, 7.5f, 0), V(1, -0.6f, 0), 0.5f, 0.8f, mane);
        foreach (float z in new[] { -0.4f, 0.4f }) Ct(l, 2.9f, 7, z - 0.2f, 3.4f, 7.9f, z + 0.2f, body, rz: -10);
        Cb(l, 4, 6.3f, -0.62f, 4.35f, 6.65f, 0.62f, Clutter.TileDark); // Augen
        Bow(l, mane, 0.7f, 0.5f, V(-2.5f, 4.4f, 0), V(-3.6f, 4, 0), V(-3.8f, 2.4f, 0));
        Cb(l, -0.9f, 4.6f, -1.05f, 1, 5.35f, 1.05f, saddle);
    }

    /// <summary>Stehendes Figürchen aus Ton oder Holz, 6 hoch, Gesicht nach +Z.</summary>
    private static void Figurine(List<ModelBox> l, int body, int robe, int head = -1)
    {
        Turned(l, 0, 0, 0, robe, (0.6f, 1.5f), (1.4f, 1.25f), (1.2f, 0.95f));
        Turned(l, 0, 0, 3.1f, body, (0.9f, 1.15f), (0.5f, 0.5f));
        Turned(l, 0, 0, 4.4f, head < 0 ? body : head, (1.3f, 0.85f), (0.5f, 0.55f));
        foreach (float s in new[] { -1f, 1f }) { Bow(l, body, 0.55f, 0.5f, V(s * 1.05f, 3.7f, 0), V(s * 1.5f, 2.6f, 0.4f), V(s * 0.5f, 2.3f, 1.2f)); Cb(l, s * 0.35f - 0.12f, 5, 0.75f, s * 0.35f + 0.12f, 5.3f, 0.95f, Clutter.TileDark); }
    }

    /// <summary>Offener Sack mit umgeschlagenem Rand, darin sichtbar <paramref name="inside"/>.</summary>
    private static void OpenSack(List<ModelBox> l, float cx, float y, float cz, float r, float h, int inside, int cloth = Clutter.TileCanvas)
    {
        Turned(l, cx, cz, y, cloth, (h * 0.14f, r * 0.84f), (h * 0.5f, r), (h * 0.2f, r * 0.92f));
        RimXZ(l, cx, cz, y + h * 0.78f, y + h, r * 1.02f, r * 0.3f, cloth);
        Disk(l, cx, cz, y + h * 0.8f, y + h * 0.93f, r * 0.78f, inside);
        Disk(l, cx + r * 0.1f, cz, y + h * 0.9f, y + h * 1.06f, r * 0.45f, inside);
    }

    private static void IngotBar(List<ModelBox> l, float cx, float y, float cz, float turn, int tile) =>
        At(l, cx, y, cz, m => { Cb(m, -1.9f, 0, -0.75f, 1.9f, 0.5f, 0.75f, tile); Cb(m, -1.7f, 0.45f, -0.58f, 1.7f, 1, 0.58f, tile); }, ry: turn);

    /// <summary>Runder Hut mit Krempe.</summary>
    private static void Hat(List<ModelBox> l, float cx, float y, float cz, float r, float h, int tile, int band)
    {
        Disk(l, cx, cz, y, y + 0.5f, r, tile);
        Disk(l, cx, cz, y + 0.4f, y + h * 0.9f, r * 0.58f, tile);
        Disk(l, cx, cz, y + h * 0.8f, y + h, r * 0.46f, tile);
        Disk(l, cx, cz, y + 0.5f, y + 1.2f, r * 0.63f, band);
    }

    private static bool HouseShape(List<ModelBox> l, string key)
    {
        const int oak = Clutter.TileOak, dark = Clutter.TileDark, pale = Clutter.TilePale, canvas = Clutter.TileCanvas;
        switch (key)
        {
            case "clothes_pile":
                foreach (var (x, y, z, w, h, d, tile, turn) in new[]
                         {
                             (4.8f, 0f, 8f, 6.4f, 1.5f, 6.6f, Clutter.TileBrownCloth, 3f), (4.9f, 1.5f, 8, 6.1f, 1.4f, 6.2f, Clutter.TileBlue, -4), (4.7f, 2.9f, 8.1f, 6.2f, 1.7f, 6.4f, Clutter.TilePlaid, 2),
                             (4.9f, 4.6f, 7.9f, 5.8f, 1.3f, 6, canvas, 6), (4.6f, 5.9f, 8, 5.6f, 1.5f, 5.6f, Clutter.TileGreenCloth, -7),
                             (11.4f, 0, 8.2f, 6, 1.6f, 6, Clutter.TileOchreCloth, -5), (11.5f, 1.6f, 8, 5.6f, 1.4f, 5.8f, Clutter.TileWhiteCloth, 4),
                         }) Folded(l, x, y, z, w, h, d, tile, turn);
                Slat(l, V(9.4f, 3.2f, 7.8f), V(13.6f, 3.4f, 8.6f), V(-0.1f, 1, 0.1f), 3.4f, 0.8f, Clutter.TileRed, -1); // nachlässig obenauf geworfen
                Slat(l, V(13.4f, 3.3f, 8.6f), V(14.7f, 0.4f, 9.4f), V(1, 0.4f, 0), 2.8f, 0.7f, Clutter.TileRed, -1);
                Slat(l, V(10.4f, 3.1f, 9), V(10, 1, 11.9f), V(0, 0.7f, 1), 1.8f, 0.7f, Clutter.TileRed, -1);
                break;
            case "fabric_pile":
                foreach (var (y, w, h, d, tile, turn) in new[]
                         {
                             (0f, 11.6f, 1.6f, 9f, Clutter.TilePurpleCloth, 1f), (1.6f, 11.2f, 1.2f, 8.8f, Clutter.TileWhiteCloth, -2), (2.8f, 11.4f, 1.8f, 8.6f, Clutter.TileGreenCloth, 2), (4.6f, 10.8f, 1.3f, 8.8f, Clutter.TileOchreCloth, -3),
                             (5.9f, 11, 1.6f, 8.4f, Clutter.TileBlue, 1), (7.5f, 10.4f, 1.3f, 8.2f, Clutter.TileRed, 5),
                         }) Folded(l, 8, y, 8, w, h, d, tile, turn);
                break;
            case "fabric_bolts":
                foreach (var (y, z, r, tile) in new[] { (2.4f, 5.4f, 2.4f, Clutter.TileBlue), (2.3f, 10.4f, 2.3f, Clutter.TileOchreCloth), (6.3f, 7.9f, 2.3f, Clutter.TilePurpleCloth) })
                {
                    RollAlongX(l, 1.8f, 14.2f, y, z, r, tile, canvas);
                    RollAlongX(l, 1.1f, 14.9f, y, z, 0.7f, pale, pale);
                    Cb(l, 1.9f, y - 0.3f, z + r - 0.35f, 14, y + 0.7f, z + r + 0.2f, tile); // das lose Ende
                }
                Slat(l, V(4, 1.6f, 12.7f), V(4, 0.2f, 14), V(0, 0.8f, 1), 4, 0.35f, Clutter.TileOchreCloth, -1);
                break;
            case "shoe_pile":
                foreach (var (x, y, z, turn, rx, rz, shaft, tile) in new[]
                         {
                             (4f, 0f, 5f, 20f, 0f, 0f, 2.6f, Clutter.TileLeather), (6.6f, 0, 4.4f, -14, 0, 0, 2.6f, Clutter.TileLeather), (11.6f, 0, 5, 72, 0, 0, 0.4f, Clutter.TileDarkLeather),
                             (4, 1, 10.8f, 150, 0, 86, 0.5f, Clutter.TileDarkLeather), (8.2f, 0, 10.4f, -62, 0, 0, 0.3f, Clutter.TileRed), (12, 1, 11, -20, 0, -84, 1.8f, Clutter.TileLeather),
                             (7.6f, 2, 7.6f, 110, 12, 10, 0.4f, Clutter.TileDarkLeather), (9.8f, 1.8f, 7.4f, 10, -14, 34, 0.3f, Clutter.TileRed),
                         }) At(l, x, y, z, m => Shoe(m, shaft, tile), rx, turn, rz);
                break;
            case "coat_stand":
                StandBase(l, 8, 8);
                Turned(l, 8, 8, 1.8f, dark, (0.9f, 1.2f), (9, 0.65f), (0.8f, 1), (8.4f, 0.6f), (0.7f, 0.95f), (0.8f, 0.5f));
                for (int i = 0; i < 4; i++)
                {
                    float a = i * MathF.PI / 2 + 0.6f, c = MathF.Cos(a), s = MathF.Sin(a);
                    Bow(l, dark, 0.7f, 0.6f, V(8, 18.4f, 8), V(8 + c * 2, 18, 8 + s * 2), V(8 + c * 3.2f, 18.8f, 8 + s * 3.2f), V(8 + c * 3.4f, 20, 8 + s * 3.4f));
                }
                Hung(l, 5.8f, 17.6f, 9, 13, 5, Clutter.TileBrownCloth, Clutter.TileDarkLeather, turn: -62);
                Hung(l, 10.6f, 17.6f, 9.6f, 10.4f, 4.4f, Clutter.TileBlue, Clutter.TileOchreCloth, turn: 48);
                At(l, 9.6f, 20.2f, 6.2f, m => Hat(m, 0, 0, 0, 2.6f, 2.2f, Clutter.TileLeather, dark), rx: -14, rz: -8);
                Bow(l, Clutter.TileRed, 1, 0.9f, V(6.2f, 18.6f, 6), V(5.4f, 15, 5.4f), V(5.6f, 11.4f, 5.6f)); // Schal
                break;
            case "coat_stand_fallen":
                At(l, 1.6f, 2.2f, 8.4f, m => { StandBase(m, 0, 0); Turned(m, 0, 0, 1.8f, dark, (0.9f, 1.2f), (8, 0.65f), (0.8f, 1), (6.6f, 0.6f), (0.7f, 0.95f)); for (int i = 0; i < 4; i++) { float a = i * MathF.PI / 2 + 0.6f, c = MathF.Cos(a), s = MathF.Sin(a); if (i != 2) Bow(m, dark, 0.7f, 0.6f, V(0, 17, 0), V(c * 2, 16.7f, s * 2), V(c * 3, 17.5f, s * 3)); } }, rz: -88, ry: 0);
                Slat(l, V(5.4f, 2.6f, 7), V(12, 1.2f, 11), V(0, 1, 0.2f), 5, 0.9f, Clutter.TileBrownCloth, -1);
                Slat(l, V(5, 1, 10.4f), V(11, 0.45f, 13), V(0, 1, 0.1f), 3, 0.8f, Clutter.TileBrownCloth, -1);
                Slat(l, V(9.4f, 0.5f, 5), V(14, 0.45f, 3.6f), V(0, 1, 0), 2.6f, 0.8f, Clutter.TileBlue, -1);
                At(l, 15.4f, 0, 12, m => Hat(m, 0, 0, 0, 2.4f, 2.1f, Clutter.TileLeather, dark), rz: 6);
                break;
            case "wall_hooks":
                Cb(l, 1, 9.6f, 0, 15, 12.6f, 0.8f, oak, 0);
                Cb(l, 0.7f, 12.4f, 0, 15.3f, 13, 1.1f, dark, 0);
                for (int i = 0; i < 5; i++)
                {
                    float x = 2.4f + i * 2.8f;
                    if (i == 3) { Cb(l, x - 0.25f, 10.8f, 0.7f, x + 0.25f, 11.4f, 1.1f, Clutter.TileRust); continue; } // hier ist der Haken abgebrochen
                    Cb(l, x - 0.5f, 10, 0.7f, x + 0.5f, 12, 1.05f, Clutter.TileIron);
                    Bow(l, Clutter.TileIron, 0.5f, 0.45f, V(x, 10.9f, 0.9f), V(x, 10.2f, 2.2f), V(x, 10.6f, 3.2f), V(x, 11.8f, 3.5f));
                }
                Bow(l, Clutter.TileRope, 0.5f, 0.45f, V(5.2f, 10.8f, 2.4f), V(4.4f, 8.8f, 2), V(5.2f, 7.4f, 1.8f), V(6, 8.8f, 2), V(5.3f, 10.7f, 2.6f)); // vergessene Schlinge
                Cb(l, 7.5f, 8, 2, 8.4f, 9.4f, 2.5f, Clutter.TileBrass); // Schlüssel
                Cb(l, 7.8f, 9.2f, 2.05f, 8.1f, 10.6f, 2.45f, Clutter.TileBrass);
                break;
            case "wall_coat":
                Cb(l, 4, 12.6f, 0, 12, 14.8f, 0.7f, dark, 0);
                foreach (float x in new[] { 6f, 10f }) { Cb(l, x - 0.4f, 13.2f, 0.6f, x + 0.4f, 14.2f, 2, Clutter.TileBrass); Disk(l, x, 2, 13.1f, 14.5f, 0.5f, Clutter.TileBrass); }
                Hung(l, 7, 13.2f, 1.9f, 12.4f, 6.4f, Clutter.TileGreenCloth, Clutter.TileLeather);
                Bow(l, Clutter.TileOchreCloth, 1, 0.9f, V(10, 13.6f, 2.2f), V(10.7f, 10, 2.8f), V(10.6f, 6.4f, 3)); // Schal
                Cb(l, 10, 5.6f, 2.4f, 11.2f, 6.4f, 3.6f, Clutter.TileOchreCloth);
                break;
            case "wash_tub":
            {
                for (int i = 0; i < 12; i++) // Dauben
                    l.Add(new(6.2f, 0, 8 + 5.7f, 9.8f, 6.4f, 8 + 6.6f, Ck(oak), RotY: i * 30, Ox: 8, Oy: 0, Oz: 8, Grain: 1));
                Disk(l, 8, 8, 0.2f, 1, 5.9f, pale);
                Disk(l, 8, 8, 1, 4.6f, 5.75f, Clutter.TileLiquidBlue);
                RimXZ(l, 8, 8, 1, 1.9f, 7.05f, 0.7f, Clutter.TileIron);
                RimXZ(l, 8, 8, 4.8f, 5.7f, 7.05f, 0.7f, Clutter.TileIron);
                Slat(l, V(7.4f, 4.8f, 10.6f), V(6.6f, 3.6f, 15), V(0, 1, 0.4f), 3, 0.6f, Clutter.TileWhiteCloth, -1);
                Folded(l, 10.4f, 4.4f, 10.4f, 3.6f, 1.2f, 3, Clutter.TilePlaid, 28);
                At(l, 6.4f, 1.4f, 7, Washboard, rx: -24, ry: 14, scale: 0.9f);
                break;
            }
            case "washboard": At(l, 8, 0.1f, 4.2f, Washboard, rx: -13); break;
            case "clay_dishes":
                Bowl(l, 4.6f, 0, 6, 2.6f, 2, Clutter.TileTerra);
                Bowl(l, 4.7f, 1.3f, 6, 2.5f, 2, Clutter.TilePainted);
                Bowl(l, 4.6f, 2.6f, 6.1f, 2.4f, 2, Clutter.TileTerra);
                Pot(l, 9, 0, 5.4f, 2, 6.4f, Clutter.TilePainted);
                Mug(l, 12.8f, 0, 6, 1.2f, 2.8f, Clutter.TileTerra, 30);
                Plate(l, 11.4f, 0, 10.4f, 2.6f, Clutter.TileTerra);
                Plate(l, 11.3f, 0.6f, 10.5f, 2.5f, Clutter.TileTerra);
                At(l, 6.6f, 1.05f, 11, m => Mug(m, 0, -1.2f, 0, 1.05f, 2.5f, Clutter.TileTerra), rx: 90, ry: 50); // umgefallen
                Ct(l, 2, 0, 10.8f, 4.2f, 0.5f, 12, Clutter.TileTerra, ry: 24, rz: 6); // Scherbe
                break;
            case "table_dishes":
                for (int i = 0; i < 4; i++) Plate(l, 4.6f + i % 2 * 0.1f, i * 0.62f, 6.4f, 2.8f, Clutter.TileDelft);
                Bowl(l, 4.6f, 2.7f, 6.4f, 1.9f, 1.6f, Clutter.TileDelft, Clutter.TileCream);
                Turned(l, 9.4f, 5.6f, 0, Clutter.TileDelft, (0.6f, 1.2f), (2.4f, 1.9f), (1, 1.3f), (1.2f, 0.9f), (0.6f, 1.2f)); // Kanne
                Bow(l, Clutter.TileDelft, 0.5f, 0.5f, V(10.8f, 4.6f, 5.6f), V(12, 4.2f, 5.6f), V(12, 2, 5.6f), V(11.1f, 1.4f, 5.6f));
                Slat(l, V(7.8f, 3.4f, 5.6f), V(6.9f, 5.6f, 5.6f), V(-1, -0.4f, 0), 0.8f, 0.7f, Clutter.TileDelft);
                Plate(l, 11.4f, 0, 10.4f, 2.9f, Clutter.TileCream);
                Rod3(l, 14.7f, 0.25f, 8.8f, 14.5f, 0.25f, 12.4f, 0.35f, Clutter.TileSilver); // Messer und Gabel
                Cb(l, 14.2f, 0.05f, 12, 14.9f, 0.45f, 13.3f, Clutter.TileSilver);
                Rod3(l, 7.8f, 0.25f, 12.6f, 8, 0.25f, 9.8f, 0.35f, Clutter.TileSilver);
                foreach (float x in new[] { 7.7f, 8, 8.3f }) Rod3(l, x, 0.25f, 9.9f, x, 0.3f, 8.5f, 0.2f, Clutter.TileSilver);
                Turned(l, 4.8f, 11.2f, 0, Clutter.TileSilver, (0.6f, 1.2f), (1.4f, 0.35f), (0.6f, 0.9f), (1.4f, 1.25f)); // Kelch
                Disk(l, 4.8f, 11.2f, 3.8f, 4.15f, 1, dark);
                break;
            case "clay_kettle":
                Turned(l, 8, 8, 0, Clutter.TileTerra, (0.7f, 2.6f), (1, 3.6f), (2.2f, 4), (1, 3.3f), (0.8f, 2.3f));
                RimXZ(l, 8, 8, 5.4f, 6.2f, 2.4f, 0.7f, Clutter.TilePainted);
                Turned(l, 8, 8, 5.7f, Clutter.TileTerra, (0.8f, 1.9f), (0.6f, 1), (0.8f, 0.6f)); // Deckel
                TubeRun(l, 0.72f, Clutter.TileTerra, V(11.2f, 2.8f, 8), V(12.8f, 4, 8), V(13.5f, 5.8f, 8));
                Bow(l, Clutter.TileLeather, 0.7f, 0.7f, V(8, 5.4f, 5), V(8, 7.6f, 5.4f), V(8, 8.8f, 7), V(8, 8.8f, 9), V(8, 7.6f, 10.6f), V(8, 5.4f, 11));
                Cb(l, 5.4f, 0, 5.4f, 10.6f, 0.6f, 10.6f, Clutter.TileAsh);
                break;
            case "clay_figures":
                At(l, 3.4f, 0, 7.6f, m => Figurine(m, Clutter.TileTerra, Clutter.TilePainted), ry: 14, scale: 1.12f);
                At(l, 7.8f, 0, 6.8f, m => Figurine(m, Clutter.TileSlab, Clutter.TileTerra), ry: -8, scale: 1.42f);
                At(l, 12.4f, 0, 7.6f, m => ToyHorse(m, Clutter.TileTerra, dark, Clutter.TilePainted), ry: -50, scale: 0.72f);
                Turned(l, 5.4f, 10.6f, 0, Clutter.TileTerra, (0.7f, 1.2f), (0.7f, 1.4f), (0.6f, 0.9f)); // Schildkröte
                foreach (var (x, z) in new[] { (4.2f, 9.8f), (6.6f, 9.8f), (4.2f, 11.4f), (6.6f, 11.4f) }) Cb(l, x - 0.4f, 0, z - 0.4f, x + 0.4f, 0.7f, z + 0.4f, Clutter.TileTerra);
                Cb(l, 5, 0.5f, 11.6f, 5.8f, 1.3f, 12.8f, Clutter.TileTerra);
                At(l, 9.6f, 0.8f, 10.8f, m => At(m, 0, -2.4f, 0, f => Figurine(f, Clutter.TileTerra, Clutter.TileTerra)), rx: 88, ry: 62, scale: 0.8f); // eine liegt
                break;
            case "clay_horse":
                Cb(l, 3, 0, 5.4f, 13, 1.1f, 10.6f, Clutter.TilePainted);
                At(l, 7.6f, 1, 8, m => ToyHorse(m, Clutter.TileTerra, Clutter.TilePainted, Clutter.TileGlaze), scale: 1.36f);
                break;
            case "wooden_toys":
                At(l, 4.8f, 1, 6, m => // Wägelchen mit Pferd
                {
                    Cb(m, -2.6f, 0.2f, -1.4f, 2.6f, 0.9f, 1.4f, pale, 0);
                    foreach (float x in new[] { -1.8f, 1.8f }) foreach (float z in new[] { -1.8f, 1.35f }) RollAlongZ(m, x, 0.1f, z, z + 0.45f, 1.1f, Clutter.TileToyRed);
                    At(m, -0.2f, 0.8f, 0, h => ToyHorse(h, Clutter.TileToyYellow, dark, Clutter.TileToyBlue), scale: 0.62f);
                }, ry: 16);
                foreach (var (x, y, z, turn, tile) in new[] { (9.6f, 0f, 5f, 12f, Clutter.TileToyBlue), (12.2f, 0, 5.4f, -20, Clutter.TileToyRed), (10.8f, 2, 5.2f, 34, Clutter.TileToyYellow), (13, 0, 8.6f, 50, pale) }) Ct(l, x - 1, y, z - 1, x + 1, y + 2, z + 1, tile, ry: turn);
                At(l, 5, 1.2f, 11.6f, m => { Turned(m, 0, 0, -1.2f, Clutter.TileToyRed, (0.6f, 0.3f), (0.6f, 1), (0.8f, 1.5f)); Disk(m, 0, 0, 0.7f, 1.4f, 1.1f, Clutter.TileToyYellow); Disk(m, 0, 0, 1.3f, 2.4f, 0.3f, pale); }, rz: 50); // Kreisel
                At(l, 10, 0, 11.4f, m => // Schiffchen
                {
                    Cb(m, -2.2f, 0.3f, -0.9f, 1.6f, 1.4f, 0.9f, Clutter.TileToyBlue);
                    Ct(m, 1, 0.45f, -0.6f, 2.6f, 1.35f, 0.6f, Clutter.TileToyBlue, rz: 8);
                    Rod3(m, 0, 1.3f, 0, 0, 5, 0, 0.35f, pale);
                    Cb(m, 0.2f, 1.9f, -0.1f, 1.9f, 4.4f, 0.1f, Clutter.TileWhiteCloth);
                }, ry: -18);
                Disk(l, 13.4f, 12, 0, 1.7f, 0.85f, Clutter.TileToyRed);
                break;
            case "rocking_horse":
                foreach (float z in new[] { 5.6f, 10.4f })
                {
                    Bow(l, dark, 1, 1, V(1.4f, 2, z), V(4, 0.8f, z), V(8, 0.45f, z), V(12, 0.8f, z), V(14.6f, 2, z));
                    Rod3(l, 4.4f, 0.8f, z, 5.6f, 6.6f, 8 + (z - 8) * 0.6f, 1, oak);
                    Rod3(l, 11.6f, 0.8f, z, 10.2f, 6.6f, 8 + (z - 8) * 0.6f, 1, oak);
                }
                foreach (float x in new[] { 4.2f, 11.8f }) Rod3(l, x, 0.9f, 5.6f, x, 0.9f, 10.4f, 0.8f, dark);
                RollAlongX(l, 3.8f, 11.4f, 7.4f, 8, 1.9f, pale);
                Slat(l, V(10.2f, 7.8f, 8), V(12.4f, 12.6f, 8), V(1, -0.45f, 0), 1.8f, 2.2f, pale);
                Slat(l, V(11.6f, 12.8f, 8), V(15, 11.2f, 8), V(0.4f, 1, 0), 1.7f, 1.8f, pale);
                Slat(l, V(9, 9.2f, 8), V(11.2f, 14, 8), V(1, -0.5f, 0), 0.7f, 1.2f, Clutter.TileFur);
                foreach (float z in new[] { 7.4f, 8.6f }) Ct(l, 11.2f, 13.4f, z - 0.3f, 12, 15, z + 0.3f, pale, rz: 10);
                Cb(l, 13, 11.9f, 7.05f, 13.6f, 12.5f, 8.95f, dark);
                RollAlongX(l, 14.2f, 14.8f, 11.4f, 8, 1.15f, Clutter.TileRed); // Zaum
                Rod3(l, 12, 10.6f, 6, 12, 10.6f, 10, 0.7f, dark); // Haltegriff
                Bow(l, Clutter.TileFur, 1.2f, 0.7f, V(4, 8.4f, 8), V(2.4f, 7.8f, 8), V(1.6f, 5.4f, 8));
                Cb(l, 5.4f, 8.8f, 6, 9.4f, 9.6f, 10, Clutter.TileRed);
                Ct(l, 5.2f, 9.2f, 6.4f, 6.2f, 11, 9.6f, Clutter.TileLeather, rz: 12);
                break;
            case "toy_chest":
                CrateBox(l, 1.4f, 0, 3.6f, 14.6f, 7, 12.6f, open: true);
                Cb(l, 2, 1, 4.4f, 14, 4.4f, 12, Clutter.TileBrownCloth);
                l.Add(new(1.4f, 7, 2.6f, 14.6f, 13.4f, 3.6f, Ck(pale), RotX: -10, Ox: 8, Oy: 7, Oz: 3.6f, Grain: 0)); // Deckel steht offen
                At(l, 5, 4.2f, 8, m => ToyHorse(m, pale, dark, Clutter.TileToyRed), rz: 24, ry: 20, scale: 0.72f);
                Ct(l, 9, 4.4f, 5.4f, 11.4f, 6.8f, 7.8f, Clutter.TileToyBlue, ry: 24, rz: 12);
                Ct(l, 10.6f, 4.2f, 9, 12.8f, 6.4f, 11.2f, Clutter.TileToyYellow, ry: -14, rx: 14);
                Turned(l, 8, 10.2f, 4.4f, Clutter.TileToyRed, (0.8f, 1), (1.2f, 1.6f), (0.8f, 1)); // Ball
                At(l, 12.6f, 4.6f, 6, m => Figurine(m, Clutter.TileCream, Clutter.TileGreenCloth), rz: -20, scale: 0.8f); // Puppe
                break;
            case "crib":
                foreach (float x in new[] { 2.4f, 13.6f })
                    foreach (float s in new[] { -1f, 1f }) Rod3(l, x, 0.3f, 8 + s * 4.2f, x, 10.4f, 8 - s * 3.4f, 1.1f, dark); // gekreuzte Beine
                Rod3(l, 2.4f, 4.6f, 8, 13.6f, 4.6f, 8, 1, dark);
                foreach (float s in new[] { -1f, 1f })
                {
                    for (int i = 0; i < 3; i++) Slat(l, V(1.2f, 5.6f + i * 2.2f, 8 + s * (1.4f + i * 1.3f)), V(14.8f, 5.6f + i * 2.2f, 8 + s * (1.4f + i * 1.3f)), V(0, -0.5f, s), 2, 0.6f, i == 1 ? pale : oak);
                }
                foreach (float x in new[] { 1.8f, 13.6f }) { Cb(l, x, 5, 6.2f, x + 0.6f, 7.4f, 9.8f, oak, 2); Cb(l, x, 7.4f, 5, x + 0.6f, 9.8f, 11, oak, 2); }
                Cb(l, 2.4f, 5.6f, 6.4f, 13.6f, 7.8f, 9.6f, Clutter.TileStraw);
                Cb(l, 2.6f, 7.6f, 5.2f, 13.4f, 9.6f, 10.8f, Clutter.TileStraw);
                for (int i = 0; i < 12; i++) if (i is < 3 or > 8) Rod3(l, 3 + i * 0.9f, 9.2f, 6 + Dice(4, i) * 4, 3.4f + i * 0.9f + Dice(2, i) * 2 - 1, 10.4f + Dice(3, i) * 1.4f, 5 + Dice(5, i) * 6, 0.28f, Clutter.TileStraw);
                Folded(l, 8.6f, 9.5f, 8, 5.4f, 0.9f, 4.4f, Clutter.TileWhiteCloth, 8);
                break;
            case "pelt_small": At(l, 8, 0, 8.4f, m => Pelt(m, 1, Clutter.TileRedFur), ry: 24); break;
            case "pelt_large": At(l, 8, 0, 9.4f, m => Pelt(m, 1.72f, Clutter.TileFur, 0.7f, head: true), ry: 90); break;
            case "pelt_frame":
                At(l, 8, 0.2f, 4, m =>
                {
                    foreach (float x in new[] { -6.6f, 5.8f }) Cb(m, x, 0, -0.5f, x + 0.9f, 15.8f, 0.4f, oak, 1);
                    foreach (float y in new[] { 0.8f, 14.4f }) Cb(m, -7, y, -0.4f, 7, y + 0.9f, 0.5f, dark, 0);
                    At(m, 0, 8, 0.1f, p => Pelt(p, 0.88f, Clutter.TileWhiteFur, 0.5f), rx: 90);
                    foreach (var (x, y, tx, ty) in new[] { (-4.4f, 12, -6.2f, 13.4f), (4.4f, 12, 6.2f, 13.4f), (-4.2f, 4.2f, -6.2f, 2.6f), (4.2f, 4.2f, 6.2f, 2.6f), (-2.8f, 8.4f, -6.2f, 8.8f), (2.8f, 8, 6.2f, 7.8f), (0, 13, 0, 14.6f), (0.2f, 2.6f, 0.2f, 1.6f) })
                        Rod3(m, x, y, 0.35f, tx, ty, 0.1f, 0.3f, Clutter.TileRope);
                }, rx: -12);
                break;
            case "pelt_stack":
                foreach (var (y, tile, turn, s) in new[] { (0f, Clutter.TileFur, 4f, 1f), (1.5f, Clutter.TileRedFur, -5, 0.94f), (3, Clutter.TileWhiteFur, 7, 0.97f), (4.5f, Clutter.TileFur, -3, 0.9f) })
                    At(l, 8, y, 8, m =>
                    {
                        Cb(m, -5.9f, 0, -4.8f, 5.9f, 0.5f, 4.6f, Clutter.TileSkin);
                        Cb(m, -6, 0.4f, -4.9f, 6, 1.45f, 4.8f, tile);
                        RollAlongX(m, -5.8f, 5.8f, 0.75f, 4.8f, 0.74f, tile);
                        Ct(m, 4.6f, 0.3f, -2, 7, 1, 0.6f, tile, rz: -12); // ein Lauf hängt heraus
                    }, ry: turn, scale: s);
                At(l, 8, 5.9f, 8, m => { Cb(m, -0.4f, -5.8f, -5.2f, 0.4f, 0.3f, -4.9f, Clutter.TileRope); Cb(m, -0.4f, 0, -5.2f, 0.4f, 0.35f, 5.4f, Clutter.TileRope); Cb(m, -0.4f, -5.8f, 5.3f, 0.4f, 0.3f, 5.65f, Clutter.TileRope); });
                break;
            case "cushion_pile":
                foreach (var (x, y, z, rx, ry, rz, w, tile, trim) in new[]
                         {
                             (5f, 0f, 5.4f, 0f, 14f, 0f, 7f, Clutter.TileRed, Clutter.TileGold), (11.2f, 0, 6, 0, -22, 0, 6.6f, Clutter.TileBlue, Clutter.TileWhiteCloth), (7.6f, 0, 11, 0, 40, 0, 6.6f, Clutter.TileOchreCloth, Clutter.TileRed),
                             (8.4f, 2.6f, 7.2f, 6, 8, -5, 6.8f, Clutter.TilePurpleCloth, Clutter.TileGold), (6.6f, 5, 5.2f, 16, -20, 6, 5.8f, Clutter.TileGreenCloth, Clutter.TileOchreCloth),
                         }) At(l, x, y, z, m => Cushion(m, w, 2.9f, w * 0.88f, tile, trim), rx, ry, rz);
                break;
            case "shelf_clothes":
                ShelfBoards(l);
                foreach (var (x, y, h, tile) in new[] { (4f, 8f, 1.3f, Clutter.TileBlue), (4, 9.3f, 1.2f, Clutter.TilePlaid), (4, 10.5f, 1.2f, canvas), (11, 8, 1.4f, Clutter.TileGreenCloth), (11, 9.4f, 1.3f, Clutter.TileOchreCloth), (4.4f, 13, 1.3f, Clutter.TileRed), (4.4f, 14.3f, 1.2f, Clutter.TileWhiteCloth) })
                    Folded(l, x, y, 2.5f, 5, h, 4, tile, Dice(12, (int)(y * 10)) * 6 - 3);
                Hat(l, 11.4f, 13, 2.4f, 2.2f, 2.4f, Clutter.TileStraw, Clutter.TileRed);
                break;
            case "shelf_shoes":
                ShelfBoards(l);
                foreach (var (x, y, turn, shaft, tile) in new[]
                         {
                             (2.8f, 8f, -6f, 1.6f, Clutter.TileLeather), (5, 8, 4, 1.6f, Clutter.TileLeather), (8.4f, 8, 0, 0.3f, Clutter.TileDarkLeather), (10.6f, 8, 6, 0.3f, Clutter.TileDarkLeather), (13.8f, 8, -10, 1.2f, Clutter.TileRed),
                             (4, 13, 4, 0.3f, Clutter.TileOchreCloth), (6.2f, 13, -3, 0.3f, Clutter.TileOchreCloth), (11, 13, 8, 0.6f, Clutter.TileLeather),
                         }) At(l, x, y, 2.5f, m => Shoe(m, shaft, tile), ry: turn, scale: 0.92f);
                break;
            case "shelf_toys":
                ShelfBoards(l);
                At(l, 3.6f, 8, 2.4f, m => ToyHorse(m, Clutter.TileToyYellow, dark, Clutter.TileToyRed), ry: -12, scale: 0.5f);
                At(l, 8, 8, 2.4f, m => Figurine(m, pale, Clutter.TileToyBlue), scale: 0.62f);
                At(l, 10.6f, 8, 2.4f, m => Figurine(m, pale, Clutter.TileToyRed), scale: 0.56f);
                Ct(l, 12.4f, 8, 1.4f, 14.4f, 10, 3.4f, Clutter.TileToyYellow, ry: 14);
                Ct(l, 12.6f, 10, 1.6f, 14, 11.4f, 3, Clutter.TileToyBlue, ry: 40);
                Turned(l, 3.4f, 2.4f, 13, Clutter.TileToyRed, (0.7f, 0.9f), (1, 1.4f), (0.7f, 0.9f));
                Cb(l, 6.4f, 13, 1.4f, 10.4f, 13.9f, 3.4f, Clutter.TileToyBlue, 0); // Häuschen
                Cb(l, 6.8f, 13.8f, 1.7f, 10, 15, 3.1f, pale);
                Ct(l, 6.6f, 14.8f, 1.5f, 10.2f, 15.4f, 3.3f, Clutter.TileToyRed);
                foreach (float x in new[] { 7.4f, 8.9f }) Cb(l, x, 14.1f, 3, x + 0.6f, 14.7f, 3.3f, dark);
                Disk(l, 13, 2.4f, 13, 14.6f, 1.1f, Clutter.TileToyYellow); // Trommel
                RimXZ(l, 13, 2.4f, 14.3f, 14.9f, 1.25f, 0.3f, Clutter.TileToyRed);
                break;
            case "sewing_things":
                for (int i = 0; i < 8; i++) l.Add(new(3.8f, 0.2f, 9.6f, 6.2f, 3.2f, 10.2f, Ck(Clutter.TileStraw), RotY: i * 45, Ox: 5, Oy: 0, Oz: 7)); // Körbchen
                Disk(l, 5, 7, 0, 0.7f, 2.8f, Clutter.TileStraw);
                RimXZ(l, 5, 7, 2.8f, 3.6f, 3.5f, 0.7f, Clutter.TileStraw);
                foreach (var (x, z, tile) in new[] { (4f, 6f, Clutter.TileRed), (6.2f, 6.4f, Clutter.TileBlue), (4.8f, 8.3f, Clutter.TileOchreCloth) }) { Disk(l, x, z, 1.4f, 4, 1, tile); Disk(l, x, z, 3.9f, 4.4f, 0.6f, pale); }
                Folded(l, 11, 0, 6.4f, 5.4f, 1.3f, 4.6f, Clutter.TileGreenCloth, -8);
                At(l, 10.6f, 1.3f, 6.4f, m => // Schere
                {
                    Rod3(m, -1.6f, 0.2f, -0.5f, 1.8f, 0.2f, 0.3f, 0.36f, Clutter.TileSteel);
                    Rod3(m, -1.6f, 0.3f, 0.5f, 1.8f, 0.3f, -0.3f, 0.36f, Clutter.TileSteel);
                    foreach (float z in new[] { -0.9f, 0.9f }) RimXZ(m, -2.3f, z, 0, 0.5f, 0.75f, 0.3f, Clutter.TileIron);
                }, ry: 30);
                Cushion2(l);
                break;
            default: return false;
        }
        return true;

        static void Cushion2(List<ModelBox> l)
        {
            At(l, 10.6f, 0, 11, m => Cushion(m, 3.4f, 1.8f, 3, Clutter.TileRed, Clutter.TileGold), ry: 16); // Nadelkissen
            foreach (var (x, z, h) in new[] { (10f, 10.6f, 1.6f), (11.2f, 11.2f, 1.9f), (10.8f, 10.2f, 1.4f) }) { Rod3(l, x, 1.6f, z, x + 0.3f, 1.6f + h, z, 0.18f, Clutter.TileSteel); Cb(l, x + 0.1f, 1.5f + h, z - 0.2f, x + 0.5f, 1.9f + h, z + 0.2f, Clutter.TileCream); }
        }
    }

    /// <summary>Fuß eines Kleiderständers: vier geschweifte Beine.</summary>
    private static void StandBase(List<ModelBox> l, float cx, float cz)
    {
        for (int i = 0; i < 4; i++)
        {
            float a = i * MathF.PI / 2 + 0.785f, c = MathF.Cos(a), s = MathF.Sin(a);
            Bow(l, Clutter.TileDark, 0.95f, 0.8f, V(cx, 3, cz), V(cx + c * 2, 2.2f, cz + s * 2), V(cx + c * 3.6f, 0.8f, cz + s * 3.6f), V(cx + c * 4.6f, 0.45f, cz + s * 4.6f));
        }
    }

    /// <summary>Waschbrett um den Ursprung, 14 hoch, Rillen nach +Z.</summary>
    private static void Washboard(List<ModelBox> l)
    {
        foreach (float x in new[] { -3.4f, 2.6f }) Cb(l, x, 0, -0.45f, x + 0.8f, 13.6f, 0.45f, Clutter.TileOak, 1);
        Cb(l, -2.6f, 10.8f, -0.4f, 2.6f, 13.8f, 0.4f, Clutter.TileOak, 0);
        Cb(l, -2.7f, 1.6f, -0.35f, 2.7f, 2.5f, 0.4f, Clutter.TileOak, 0);
        Cb(l, -2.6f, 2.4f, -0.2f, 2.6f, 10.9f, 0.1f, Clutter.TileSteel);
        for (int i = 0; i < 9; i++) RollAlongX(l, -2.6f, 2.6f, 3 + i * 0.92f, 0.12f, 0.34f, Clutter.TileSteel);
        Cb(l, -1.6f, 11.6f, 0.3f, 1.6f, 12.8f, 0.62f, Clutter.TilePale, 0);
    }

    // ---------------- Auslagen der Händler ----------------

    /// <summary>Tisch einer Auslage: Platte auf Böcken, 7,4 hoch, wahlweise mit Tuch.</summary>
    private static void WareTable(List<ModelBox> l, float x0, float x1, float z0, float z1, int cloth = -1)
    {
        Cb(l, x0, 6.4f, z0, x1, 7.4f, z1, Clutter.TileOak, 0);
        foreach (float x in new[] { x0 + 1.4f, x1 - 1.4f })
        {
            Rod3(l, x, 0.3f, z0 + 0.8f, x, 6.6f, (z0 + z1) / 2 - 0.8f, 1, Clutter.TileDark);
            Rod3(l, x, 0.3f, z1 - 0.8f, x, 6.6f, (z0 + z1) / 2 + 0.8f, 1, Clutter.TileDark);
            Rod3(l, x, 2.4f, z0 + 2, x, 2.4f, z1 - 2, 0.7f, Clutter.TileDark);
        }
        Cb(l, x0 + 1.6f, 2, (z0 + z1) / 2 - 0.4f, x1 - 1.6f, 2.9f, (z0 + z1) / 2 + 0.4f, Clutter.TileDark, 0);
        if (cloth < 0) return;
        Cb(l, x0 - 0.15f, 7.3f, z0 - 0.15f, x1 + 0.15f, 7.7f, z1 + 0.15f, cloth);
        Cb(l, x0 + 0.1f, 4, z1 - 0.05f, x1 - 0.1f, 7.5f, z1 + 0.3f, cloth);
        for (float x = x0 + 0.4f; x < x1 - 1.6f; x += 2.4f) Cb(l, x, 3.2f, z1 - 0.02f, x + 1.6f, 4.2f, z1 + 0.26f, cloth);
    }

    private static bool WareShape(List<ModelBox> l, string key, bool lit)
    {
        const int oak = Clutter.TileOak, dark = Clutter.TileDark, pale = Clutter.TilePale, canvas = Clutter.TileCanvas;
        switch (key)
        {
            case "ware_crops":
                // zwei schräge Steigen übereinander, davor ein Korb
                foreach (float x in new[] { 0.6f, 14.4f }) { Cb(l, x, 0, 2.6f, x + 1, 11.4f, 3.6f, dark, 1); Cb(l, x, 0, 9.4f, x + 1, 5.4f, 10.4f, dark, 1); Rod3(l, x + 0.5f, 4.4f, 10, x + 0.5f, 10.6f, 3, 0.9f, dark); }
                foreach (var (y, z, i) in new[] { (8.4f, 4.2f, 0), (4, 8.6f, 1) })
                    At(l, 8, y, z, m =>
                    {
                        Cb(m, -7, 0, -2.6f, 7, 0.6f, 2.8f, pale, 0);
                        foreach (float at in new[] { -2.8f, 2.4f }) Cb(m, -7.2f, 0, at, 7.2f, 2, at + 0.6f, oak, 0);
                        foreach (float at in new[] { -7.2f, -0.3f, 6.6f }) Cb(m, at, 0.05f, -2.3f, at + 0.6f, 1.9f, 2.5f, oak, 2);
                        for (int k = 0; k < 12; k++)
                        {
                            float x = -5.6f + k % 4 * 1.55f + (k / 4 == 1 ? 0.5f : 0), zz = -1.5f + k / 4 * 1.5f, x2 = x + 6.9f;
                            if (x < -0.9f)
                            {
                                if (i == 0) Turned(m, x, zz, 0.6f, Clutter.TileFruit, (0.6f, 0.65f), (0.7f, 0.85f), (0.5f, 0.5f)); // Äpfel
                                else { Rod3(m, x, 1.2f, zz - 0.9f, x + 0.3f, 1.3f, zz + 1, 0.8f, Clutter.TileToyRed); Rod3(m, x, 1.4f, zz - 0.9f, x - 0.2f, 1.9f, zz - 1.8f, 0.4f, Clutter.TileGreenCloth); } // Rüben mit Laub
                            }
                            if (k % 4 == 3 || x2 > 6) continue;
                            if (i == 0) Rod3(m, x2 - 0.8f, 1 + k % 3 * 0.35f, zz, x2 + 0.9f, 1.3f + k % 2 * 0.4f, zz + 0.3f, 0.75f, Clutter.TileToyYellow); // Mais
                            else if (k % 2 == 0) Turned(m, x2 + 0.3f, zz + 0.2f, 0.5f, Clutter.TileGreens, (0.6f, 0.9f), (0.9f, 1.3f), (0.6f, 0.8f)); // Kohl
                        }
                    }, rx: 22);
                Turned(l, 4, 12.4f, 0, Clutter.TileOchreCloth, (0.8f, 1.4f), (1.4f, 2), (0.7f, 1.4f)); // Kürbis
                Disk(l, 4, 12.4f, 2.8f, 3.7f, 0.35f, Clutter.TileGreens);
                OpenSack(l, 11.4f, 0, 12, 2.1f, 3.6f, Clutter.TileGrain);
                break;
            case "ware_seeds":
                OpenSack(l, 4.8f, 0, 5.8f, 3.2f, 7.4f, Clutter.TileGrain);
                OpenSack(l, 11.4f, 0, 5.8f, 3, 6.8f, Clutter.TileSeeds);
                OpenSack(l, 8, 0, 11.2f, 2.7f, 5, Clutter.TileFruit, Clutter.TileBrownCloth);
                Rod3(l, 5.6f, 7.6f, 6.4f, 7.4f, 9.2f, 7.4f, 0.6f, oak); // Schaufel
                Ct(l, 4.2f, 7.2f, 5, 6, 7.9f, 6.6f, pale, ry: 30, rz: 16);
                foreach (var (x, y, z) in new[] { (4.8f, 3.6f, 9.05f), (11.4f, 3.2f, 8.85f), (8, 2.2f, 13.95f) }) Cb(l, x - 1.1f, y, z, x + 1.1f, y + 1.5f, z + 0.25f, Clutter.TileLabel);
                Bowl(l, 12.8f, 0, 11.6f, 1.7f, 1.4f, oak, Clutter.TileSeeds);
                Bowl(l, 3, 0, 11.4f, 1.6f, 1.4f, oak, Clutter.TileGreens);
                break;
            case "ware_pottery":
                foreach (float x in new[] { 0.6f, 14.4f }) { Cb(l, x, 0, 2.6f, x + 1, 15.6f, 3.6f, dark, 1); Cb(l, x, 0, 12, x + 1, 5, 13, dark, 1); Rod3(l, x + 0.5f, 4.6f, 12.6f, x + 0.5f, 14.8f, 3.2f, 0.9f, dark); }
                Cb(l, 0.2f, 4.4f, 7.6f, 15.8f, 5.2f, 13.4f, oak, 0);
                Cb(l, 0.2f, 9.4f, 2.6f, 15.8f, 10.2f, 8.2f, oak, 0);
                Pot(l, 3.4f, 5.2f, 10.6f, 2, 4.6f, Clutter.TileGlaze);
                Bowl(l, 7.6f, 5.2f, 10.8f, 2, 1.8f, Clutter.TilePainted);
                Bowl(l, 7.6f, 6.5f, 10.8f, 1.9f, 1.8f, Clutter.TileTerra);
                Mug(l, 10.9f, 5.2f, 11.6f, 1, 2.4f, Clutter.TileGlaze, -40);
                Turned(l, 13.4f, 10, 5.2f, Clutter.TileDelft, (0.6f, 1.1f), (2, 1.6f), (1, 1), (0.6f, 1.3f));
                Pot(l, 3.6f, 10.2f, 5.4f, 1.9f, 5, Clutter.TilePainted);
                Pot(l, 7.8f, 10.2f, 5.2f, 1.6f, 4, Clutter.TileTerra);
                Turned(l, 12, 5.4f, 10.2f, Clutter.TileTerra, (0.6f, 1.2f), (2.6f, 2), (0.8f, 1.2f), (1, 0.8f), (0.6f, 1.2f));
                Pot(l, 4.4f, 0, 8, 2.7f, 4, Clutter.TileTerra);
                Pot(l, 10.8f, 0, 8.4f, 2.4f, 3.8f, Clutter.TileGlaze);
                break;
            case "ware_crafts":
                WareTable(l, 1, 15, 3, 13, Clutter.TileOchreCloth);
                At(l, 3.6f, 7.7f, 5.4f, m => Figurine(m, pale, dark), scale: 1.08f);
                At(l, 8, 7.7f, 5, m => ToyHorse(m, dark, pale, Clutter.TileRed), ry: -16, scale: 0.86f);
                Turned(l, 13, 5.6f, 7.7f, oak, (0.7f, 1.2f), (2.4f, 1.6f), (0.8f, 1.1f), (0.7f, 1.5f)); // gedrechselte Vase
                Bowl(l, 4, 7.7f, 10.4f, 2, 1.7f, dark);
                Bowl(l, 8, 7.7f, 10.6f, 1.5f, 1.4f, Clutter.TileCopperBright, Clutter.TileCopperBright);
                for (int i = 0; i < 3; i++) Rod3(l, 10.4f + i * 0.9f, 8, 9.2f, 11 + i * 0.9f, 8, 12.4f, 0.45f, pale); // Löffel
                for (int i = 0; i < 3; i++) Disk(l, 11 + i * 0.9f, 12.4f, 7.75f, 8.35f, 0.55f, pale);
                At(l, 8, 0.1f, 11, m => Turned(m, 0, 0, 0, Clutter.TileStraw, (0.8f, 2.2f), (2, 2.8f), (0.8f, 3)));
                break;
            case "ware_timber":
                foreach (float x in new[] { 2.4f, 12.6f })
                {
                    Cb(l, x, 0, 3, x + 1, 1, 13, dark, 2);
                    Cb(l, x, 1, 7.4f, x + 1, 12.8f, 8.6f, dark, 1);
                    foreach (float y in new[] { 4.8f, 8.8f }) foreach (float s in new[] { -1f, 1f }) Slat(l, V(x + 0.5f, y, 8 + s * 0.5f), V(x + 0.5f, y + 0.6f, 8 + s * 5), V(0, 1, 0), 0.9f, 0.8f, dark);
                }
                foreach (var (y, z, w, h, tile, end) in new[]
                         {
                             (1f, 5.4f, 3.4f, 2.8f, oak, true), (1, 10.6f, 3.4f, 2.8f, oak, true),
                             (5.8f, 5, 3.6f, 0.8f, pale, false), (6.7f, 5.1f, 3.4f, 0.8f, pale, false), (7.6f, 5, 3.6f, 0.8f, dark, false), (5.8f, 11, 3.6f, 0.8f, oak, false), (6.7f, 10.9f, 3.4f, 0.8f, oak, false),
                             (9.8f, 5, 3.6f, 0.8f, dark, false), (10.7f, 4.9f, 3.2f, 0.8f, pale, false), (9.8f, 11, 2.4f, 1.8f, oak, true),
                         })
                {
                    float off = Dice(19, (int)(y * 10 + z)) * 0.8f - 0.4f;
                    l.Add(new(0.5f + off, y, z - w / 2, 15.5f + off, y + h, z + w / 2, Ck(tile), end ? Ck(Clutter.TileButt) : -1, Grain: end ? -1 : 0));
                }
                break;
            case "ware_bricks":
                foreach (float z in new[] { 3f, 7.2f, 11.4f }) Cb(l, 1, 0, z, 15, 1, z + 1.6f, dark, 0); // Palette
                for (int i = 0; i < 5; i++) Cb(l, 1.2f + i * 2.85f, 1, 2.6f, 3.4f + i * 2.85f, 1.6f, 13.4f, oak, 2);
                for (int row = 0; row < 4; row++)
                for (int i = 0; i < 6; i++)
                {
                    if (row == 3 && i is 1 or 5) continue;
                    float x = 1.6f + i % 2 * 3.3f + row % 2 * 0.15f, z = 3 + i / 2 * 3.4f;
                    Ct(l, x, 1.6f + row * 1.75f, z, x + 3.1f, 3.25f + row * 1.75f, z + 3.1f, Clutter.TileBrick, ry: Dice(23, row * 6 + i) * 6 - 3);
                }
                for (int i = 0; i < 3; i++) Ct(l, 9.2f, 1.6f + i * 1.9f, 3 + i * 0.2f, 14.4f, 3.4f + i * 1.9f, 8 - i * 0.1f, Clutter.TileStone, ry: i * 3 - 2);
                Ct(l, 9.8f, 7.4f, 3.6f, 13.8f, 8.8f, 7.6f, Clutter.TileCarved, ry: 6);
                for (int i = 0; i < 6; i++) l.Add(new(9.2f + i * 0.85f, 1.6f, 9.2f, 9.8f + i * 0.85f, 5.6f, 13, Ck(Clutter.TileTerra), RotZ: -10, Ox: 9.2f + i * 0.85f, Oy: 1.6f, Oz: 9)); // Dachziegel hochkant
                break;
            case "ware_clothes":
                foreach (float x in new[] { 0.6f, 14.6f }) { Cb(l, x, 0, 5, x + 0.8f, 0.9f, 11, dark, 2); Cb(l, x + 0.05f, 0.9f, 7.6f, x + 0.75f, 20.4f, 8.4f, dark, 1); }
                Rod3(l, 0.4f, 19.4f, 8, 15.8f, 19.4f, 8, 0.8f, oak);
                Rod3(l, 1, 2.4f, 8, 15, 2.4f, 8, 0.7f, dark);
                foreach (var (x, len, tile, trim, sleeves) in new[]
                         {
                             (3f, 13.4f, Clutter.TileRed, Clutter.TileGold, true), (5.4f, 11, Clutter.TileWhiteCloth, Clutter.TileBlue, true), (7.8f, 14.6f, Clutter.TileGreenCloth, Clutter.TileLeather, false), (10.2f, 10.6f, Clutter.TileBlue, Clutter.TileOchreCloth, true),
                             (12.8f, 14, Clutter.TilePurpleCloth, Clutter.TileSilver, true),
                         })
                {
                    Hung(l, x, 17.6f, 8, len, 6, tile, trim, sleeves, turn: 74 + Dice(33, (int)(x * 10)) * 18);
                    Bow(l, Clutter.TileIron, 0.3f, 0.3f, V(x, 17.8f, 8), V(x, 19.2f, 8), V(x, 20.1f, 7.8f), V(x, 19.8f, 7.3f)); // Haken
                }
                break;
            case "ware_hats":
                // zwei Stufen: unten Schuhe, oben Hüte auf Ständern
                Cb(l, 1.2f, 0, 3.4f, 14.8f, 7.6f, 7.4f, oak, 0);
                Cb(l, 1, 7.4f, 3.2f, 15, 8.2f, 8, dark, 0);
                Cb(l, 1.2f, 0, 7.4f, 14.8f, 3.4f, 12.4f, oak, 0);
                Cb(l, 1, 3.3f, 7.4f, 15, 4, 12.8f, dark, 0);
                foreach (var (x, turn, shaft, tile) in new[] { (2.8f, 5f, 1.8f, Clutter.TileLeather), (5, -4, 1.8f, Clutter.TileLeather), (8, 3, 0.3f, Clutter.TileRed), (10.1f, 0, 0.3f, Clutter.TileRed), (12.6f, 8, 0.6f, Clutter.TileDarkLeather) }) At(l, x, 4, 10.4f, m => Shoe(m, shaft, tile), ry: turn, scale: 0.95f);
                foreach (var (x, h, r, tile, band) in new[] { (3.6f, 3f, 2.3f, Clutter.TileStraw, Clutter.TileRed), (8.2f, 4.2f, 2.4f, Clutter.TileDarkLeather, Clutter.TileGold), (12.8f, 2.6f, 2.2f, Clutter.TileGreenCloth, Clutter.TileOchreCloth) })
                {
                    Turned(l, x, 5.6f, 8.2f, dark, (0.5f, 1.2f), (h - 0.5f, 0.45f));
                    Hat(l, x, 8.2f + h - 0.6f, 5.6f, r, 2.7f, tile, band);
                }
                Slat(l, V(9.4f, 11.6f, 4.6f), V(6.6f, 14.6f, 3.6f), V(0, 0.2f, 1), 1, 0.3f, Clutter.TileWhiteCloth, -1); // Feder am Hut
                break;
            case "ware_ores":
                Cb(l, 0.2f, 0, 2.6f, 15.8f, 1, 13.4f, dark, 0);
                foreach (float x in new[] { 0.2f, 5.2f, 10.2f, 15f }) Cb(l, x, 0.9f, 2.6f, x + 0.8f, 5, 13.4f, oak, 2);
                Cb(l, 0.9f, 0.9f, 2.6f, 15.1f, 6.4f, 3.4f, oak, 0);
                Cb(l, 0.9f, 0.9f, 12.6f, 15.1f, 3.8f, 13.4f, oak, 0);
                foreach (var (x, tile, tile2, seed) in new[] { (1f, Clutter.TileCopperOre, Clutter.TileStone, 3), (6, Clutter.TileIronOre, Clutter.TileIronOre, 5), (11, dark, Clutter.TileAsh, 9) })
                    for (int i = 0; i < 10; i++)
                    {
                        float s = 1.1f + Dice(seed, i) * 0.8f, cx = x + 1 + i % 2 * 2 + Dice(seed + 1, i) * 0.6f, cz = 4.8f + i / 2 % 4 * 2.1f, y = i < 8 ? 1 + (9 - cz) * 0.12f : 3.2f;
                        Ct(l, cx - s, y, cz - s, cx + s, y + s * 1.7f, cz + s, i % 4 == 3 ? tile2 : tile, Dice(seed + 2, i) * 30 - 15, Dice(seed + 3, i) * 90, Dice(seed + 4, i) * 30 - 15);
                    }
                Cb(l, 1, 6.2f, 2.2f, 15, 7, 6.2f, oak, 0); // Bord mit Barren
                foreach (var (x, tile) in new[] { (3.4f, Clutter.TileCopperBright), (8, Clutter.TileIron), (12.6f, Clutter.TileGold) })
                {
                    IngotBar(l, x, 7, 3.4f, 0, tile);
                    IngotBar(l, x, 7, 5.1f, 0, tile);
                    IngotBar(l, x, 8, 4.2f, 4, tile);
                }
                foreach (float x in new[] { 3.2f, 8, 12.8f }) Cb(l, x - 1.1f, 2, 13.3f, x + 1.1f, 3.3f, 13.65f, Clutter.TileLabel);
                break;
            case "ware_hides":
                foreach (float x in new[] { 0.6f, 14.2f })
                {
                    Rod3(l, x + 0.6f, 0.4f, 3.6f, x + 0.6f, 14.6f, 7.6f, 1, dark);
                    Rod3(l, x + 0.6f, 0.4f, 12.4f, x + 0.6f, 14.6f, 8.4f, 1, dark);
                }
                Rod3(l, 0.4f, 14.6f, 8, 15.6f, 14.6f, 8, 1, oak);
                Rod3(l, 0.8f, 6, 11, 15.2f, 6, 11, 0.8f, oak);
                foreach (var (x, w, len, tile, back) in new[] { (3.8f, 5f, 9f, Clutter.TileFur, 7f), (9.2f, 4.4f, 11, Clutter.TileRedFur, 8), (13, 3, 7.4f, Clutter.TileWhiteFur, 9) })
                {
                    Slat(l, V(x, 15.3f, 8), V(x, 15.3f - len, 8 + len * 0.3f), V(0, 0.3f, 1), w, 0.6f, tile, -1);
                    Slat(l, V(x, 15.2f, 8), V(x + 0.2f, 15.2f - back, 8 - back * 0.3f), V(0, 0.3f, -1), w * 0.94f, 0.6f, tile, -1);
                    Cb(l, x - w / 2, 14.8f, 7.3f, x + w / 2, 15.6f, 8.8f, tile);
                    foreach (float s in new[] { -1f, 1f }) Slat(l, V(x + s * w * 0.34f, 15.5f - len, 8 + len * 0.3f), V(x + s * w * 0.42f, 13.6f - len, 8.4f + len * 0.3f), V(0, 0.3f, 1), w * 0.24f, 0.5f, tile, -1); // Läufe
                }
                foreach (var (x, tile) in new[] { (4f, Clutter.TileStraw), (8.2f, Clutter.TileOchreCloth) }) { RollAlongX(l, x - 1.8f, x + 1.8f, 1.5f, 8, 1.5f, tile); RollAlongX(l, x - 0.4f, x + 0.4f, 1.5f, 8, 1.7f, Clutter.TileRope); } // Faserbündel
                Turned(l, 12, 8, 0, Clutter.TileRope, (0.8f, 1.7f), (1.4f, 1.4f), (1, 0.9f), (0.7f, 0.5f)); // Garnkegel
                break;
            case "ware_furniture":
                Cb(l, 1.2f, 1, 3, 8.8f, 11.4f, 12.6f, oak, 0); // Schränkchen
                Cb(l, 0.8f, 11.3f, 2.6f, 9.2f, 12.2f, 13.2f, dark, 0);
                Legs(l, 1.2f, 3, 8.8f, 12.6f, 1.2f, 1.2f, dark);
                foreach (float y in new[] { 1.9f, 5.1f, 8.3f })
                {
                    Cb(l, 1.9f, y, 12.5f, 8.1f, y + 2.6f, 13.1f, pale, 0);
                    Cb(l, 4.3f, y + 1, 13, 5.7f, y + 1.6f, 13.6f, Clutter.TileBrass);
                }
                At(l, 5, 12.2f, 7.8f, m => At(m, -8, 0, -8, Chair), scale: 0.54f, ry: 20); // ein Stühlchen obenauf
                Turned(l, 12.2f, 9.6f, 0, dark, (0.8f, 1.6f), (4.6f, 0.7f), (0.7f, 1.2f)); // Hocker mit Kissen
                Disk(l, 12.2f, 9.6f, 6, 7, 2.6f, oak);
                Disk(l, 12.2f, 9.6f, 6.9f, 8, 2.3f, Clutter.TileRed);
                At(l, 12, 0.1f, 5.4f, m => // Spiegelrahmen, angelehnt
                {
                    Cb(m, -2.4f, 0, -0.4f, 2.4f, 15, 0.1f, Clutter.TileGold, 1);
                    Cb(m, -1.8f, 0.7f, 0, 1.8f, 14.3f, 0.35f, Clutter.TileSilver);
                }, rx: -11);
                break;
            case "ware_lamps":
                foreach (float x in new[] { 0.6f, 14.4f }) { Cb(l, x, 0, 4, x + 1, 1, 12, dark, 2); Cb(l, x, 1, 7.4f, x + 1, 15.8f, 8.4f, dark, 1); }
                Cb(l, 0.2f, 14.8f, 7.3f, 15.8f, 15.9f, 8.5f, oak, 0);
                Cb(l, 1.6f, 4, 5, 14.4f, 4.8f, 11, oak, 0);
                foreach (var (x, y, metal) in new[] { (4f, 6.6f, Clutter.TileBrass), (12, 7.4f, Clutter.TileIron) })
                {
                    At(l, x, y, 8, m => LanternShape(m, 0, 0, 0, metal, lit), scale: 0.72f);
                    Chain(l, x, 8, y + 6, 14.9f, Clutter.TileIron, 0.6f);
                }
                At(l, 8, 4.8f, 7.4f, m => // Bilderrahmen
                {
                    Cb(m, -2.4f, 0, -0.3f, 2.4f, 6.4f, 0.2f, Clutter.TileGold, 1);
                    Cb(m, -1.8f, 0.6f, 0.1f, 1.8f, 5.8f, 0.45f, Clutter.TileGlobe);
                }, rx: -10);
                Turned(l, 3.2f, 9.6f, 4.8f, Clutter.TileBrass, (0.5f, 0.9f), (0.8f, 0.35f), (0.5f, 0.8f));
                Candle(l, 3.2f, 6.5f, 9.6f, 1.4f, 0.8f);
                At(l, 8, 0.1f, 11.4f, m => { Cb(m, -4.6f, 0, -0.3f, 4.6f, 3.6f, 0.3f, dark, 0); Cb(m, -4, 0.6f, 0.2f, 4, 3, 0.5f, Clutter.TileChart); }, rx: -16); // breites Bild unten
                break;
            case "ware_jewels":
                WareTable(l, 1.4f, 14.6f, 3.4f, 12.6f, Clutter.TilePurpleCloth);
                Cb(l, 2.2f, 7.6f, 8, 9.2f, 8.4f, 12, dark, 0); // Schmuckkasten mit Samt
                Cb(l, 2.7f, 8.2f, 8.5f, 8.7f, 8.75f, 11.5f, Clutter.TileVelvet);
                for (int i = 0; i < 6; i++) { float x = 3.6f + i % 3 * 2.1f, z = 9.3f + i / 3 * 1.5f; RimXY(l, x, 9.1f, z - 0.15f, z + 0.15f, 0.5f, 0.2f, i % 2 == 0 ? Clutter.TileGold : Clutter.TileSilver); Ct(l, x - 0.22f, 9.45f, z - 0.22f, x + 0.22f, 9.9f, z + 0.22f, Clutter.TileGem, ry: 45); }
                Turned(l, 5, 5.8f, 7.6f, dark, (0.6f, 1.6f), (1, 0.7f)); // Büste mit Halskette
                Cb(l, 3.2f, 9.2f, 5, 6.8f, 11.4f, 6.6f, Clutter.TileVelvet);
                Turned(l, 5, 5.8f, 11.2f, Clutter.TileVelvet, (1.8f, 0.9f), (0.6f, 0.6f));
                Bow(l, Clutter.TileGold, 0.35f, 0.35f, V(4, 11.9f, 6.6f), V(4.2f, 10.8f, 6.8f), V(5, 10.2f, 6.9f), V(5.8f, 10.8f, 6.8f), V(6, 11.9f, 6.6f));
                Ct(l, 4.6f, 9.5f, 6.6f, 5.4f, 10.4f, 7.1f, Clutter.TileGem, rz: 45);
                RimXY(l, 10.6f, 11, 5.4f, 5.9f, 2.6f, 0.5f, Clutter.TileSilver); // Spiegel
                RollAlongZ(l, 10.6f, 11, 5.5f, 5.8f, 2.2f, Clutter.TileSilver);
                Turned(l, 10.6f, 5.6f, 7.6f, Clutter.TileSilver, (0.5f, 1.4f), (0.7f, 0.4f));
                Turned(l, 12.4f, 9.6f, 7.6f, Clutter.TileGold, (0.5f, 1), (1, 0.35f), (0.5f, 0.8f), (1.2f, 1.2f)); // Pokal
                foreach (var (x, z) in new[] { (10.4f, 9.4f), (10.9f, 11), (13.2f, 11.6f) }) Ct(l, x - 0.45f, 7.7f, z - 0.45f, x + 0.45f, 8.5f, z + 0.45f, Clutter.TileGem, ry: x * 40);
                break;
            case "ware_rugs":
                // vier Rollen stehen im Gestell, ein Teppich liegt darüber
                foreach (float x in new[] { 1.4f, 13.6f }) foreach (float z in new[] { 3f, 9 }) Cb(l, x, 0, z, x + 1, 8.4f, z + 1, dark, 1);
                foreach (float y in new[] { 1.4f, 7 }) { foreach (float z in new[] { 3.1f, 9.1f }) Cb(l, 2, y, z, 14, y + 0.9f, z + 0.8f, oak, 0); foreach (float x in new[] { 1.5f, 13.7f }) Cb(l, x, y + 0.1f, 3.6f, x + 0.8f, y + 0.8f, 9.4f, oak, 2); }
                foreach (var (x, h, r, tile, rz) in new[] { (4f, 15.6f, 1.9f, Clutter.TileRugRed, 3f), (7.8f, 14, 1.8f, Clutter.TileRugBlue, -2), (11.4f, 15, 1.9f, Clutter.TileOchreCloth, -5) })
                    At(l, x, 0.2f, 6.4f, m => { Disk(m, 0, 0, 0, h, r, tile, Clutter.TileBrownCloth); Disk(m, 0, 0, h - 0.4f, h + 0.15f, r * 0.4f, dark); Disk(m, 0, 0, h * 0.62f, h * 0.62f + 0.7f, r + 0.18f, Clutter.TileRope); }, rz: rz, rx: -2);
                Slat(l, V(8, 7.9f, 9.9f), V(8, 0.6f, 11.8f), V(0, 0.3f, 1), 8.4f, 0.5f, Clutter.TileRugBlue, -1);
                Slat(l, V(8, 0.45f, 11.6f), V(8, 0.3f, 14), V(0, 1, 0), 8.4f, 0.45f, Clutter.TileRugBlue, -1);
                Cb(l, 3.8f, 7.6f, 8.8f, 12.2f, 8.4f, 10.2f, Clutter.TileRugBlue);
                break;
            case "ware_weapons":
                foreach (float x in new[] { 0.6f, 14.4f }) { Cb(l, x, 0, 3.4f, x + 1, 1, 12.6f, dark, 2); Slat(l, V(x + 0.5f, 0.8f, 9.4f), V(x + 0.5f, 14.8f, 5.6f), V(0, 0.3f, 1), 1, 1, dark); }
                Cb(l, 1, 12, 5.8f, 15, 13, 6.8f, oak, 0);
                Cb(l, 1, 2.4f, 8.4f, 15, 3.4f, 9.6f, oak, 0);
                At(l, 3, 1, 9.6f, m => // Schwert
                {
                    Cb(m, -0.65f, 3, -0.15f, 0.65f, 13.4f, 0.15f, Clutter.TileSteel, 1);
                    Cb(m, -0.35f, 13.3f, -0.12f, 0.35f, 14.4f, 0.12f, Clutter.TileSteel);
                    Cb(m, -2, 2.4f, -0.45f, 2, 3.1f, 0.45f, Clutter.TileBrass);
                    Cb(m, -0.4f, 0.2f, -0.4f, 0.4f, 2.5f, 0.4f, Clutter.TileLeather);
                    Disk(m, 0, 0, -0.4f, 0.4f, 0.6f, Clutter.TileBrass);
                }, rx: -14);
                At(l, 5.8f, 0.4f, 10, m => // Speer
                {
                    Disk(m, 0, 0, 0, 15.4f, 0.45f, oak);
                    Cb(m, -0.8f, 15.2f, -0.2f, 0.8f, 17.4f, 0.2f, Clutter.TileSteel);
                    Cb(m, -0.4f, 17.3f, -0.15f, 0.4f, 19, 0.15f, Clutter.TileSteel);
                    Disk(m, 0, 0, 14.6f, 15.4f, 0.65f, Clutter.TileRope);
                }, rx: -14);
                At(l, 13.2f, 0.6f, 9.8f, m => // Axt
                {
                    Disk(m, 0, 0, 0, 13, 0.5f, oak);
                    Cb(m, -2.4f, 9.8f, -0.25f, 0.4f, 12.6f, 0.25f, Clutter.TileSteel);
                    Cb(m, -3.1f, 9.2f, -0.12f, -2.3f, 13.2f, 0.12f, Clutter.TileSteel);
                    Cb(m, 0.4f, 10.6f, -0.35f, 1.3f, 11.8f, 0.35f, Clutter.TileSteel);
                }, rx: -14);
                At(l, 9, 6.6f, 9.4f, m => // Rundschild
                {
                    RollAlongZ(m, 0, 0, -0.4f, 0.5f, 4.2f, Clutter.TileRed);
                    Cb(m, -4, -0.7f, 0.3f, 4, 0.7f, 0.72f, Clutter.TileOchreCloth);
                    RimXY(m, 0, 0, -0.55f, 0.8f, 4.5f, 0.6f, Clutter.TileIron);
                    RollAlongZ(m, 0, 0, 0.4f, 1.6f, 1.3f, Clutter.TileBrass);
                    for (int i = 0; i < 6; i++) { float a = i * MathF.PI / 3 + 0.5f; RollAlongZ(m, 3 * MathF.Cos(a), 3 * MathF.Sin(a), 0.4f, 0.95f, 0.35f, Clutter.TileIron); }
                }, rx: -14);
                break;
            case "ware_travel":
                CrateBox(l, 1.4f, 0, 2.8f, 14.6f, 5.6f, 9.4f);
                At(l, 5, 5.6f, 6, m => // Rucksack
                {
                    Cb(m, -2.8f, 0, -1.8f, 2.8f, 5.6f, 1.6f, Clutter.TileLeather);
                    Ct(m, -2.9f, 5, -1.9f, 2.9f, 6.2f, 2, Clutter.TileDarkLeather, rx: 8);
                    Cb(m, -2, 0.6f, 1.5f, 2, 3, 2.5f, Clutter.TileLeather);
                    foreach (float x in new[] { -1.6f, 1 }) { Cb(m, x, 2.6f, 1.6f, x + 0.6f, 5.6f, 2.7f, Clutter.TileDarkLeather); Cb(m, x - 0.05f, 3.6f, 2.5f, x + 0.65f, 4.3f, 2.9f, Clutter.TileBrass); }
                    RollAlongX(m, -3.6f, 3.6f, 7.4f, 0, 1.4f, Clutter.TileBlue, canvas); // Schlafrolle
                    foreach (float x in new[] { -2.2f, 1.6f }) RollAlongX(m, x, x + 0.6f, 7.4f, 0, 1.55f, Clutter.TileDarkLeather);
                }, ry: 8);
                At(l, 11.6f, 5.6f, 5.2f, m => LanternShape(m, 0, 0, 0, Clutter.TileBrass, false), scale: 0.62f);
                Turned(l, 11.2f, 8, 5.6f, Clutter.TileDarkLeather, (0.6f, 0.9f), (1, 1.3f), (0.6f, 0.8f), (0.6f, 0.4f)); // Trinkflasche
                for (int i = 0; i < 3; i++) RimXZ(l, 4.4f, 12, i * 0.95f, i * 0.95f + 0.9f, 2.3f - i * 0.1f, 0.9f, Clutter.TileRope);
                Pot(l, 9.4f, 0, 11.8f, 1.7f, 3.2f, Clutter.TileCopper);
                Rod3(l, 13.6f, 0.4f, 12.8f, 13, 14, 8.8f, 0.7f, oak); // Wanderstab
                Disk(l, 13, 8.8f, 13.4f, 14.7f, 0.65f, Clutter.TileBrass);
                break;
            case "ware_treasure":
                WareTable(l, 1.2f, 14.8f, 3, 13, Clutter.TileBrownCloth);
                Turned(l, 4, 5.6f, 7.6f, Clutter.TilePainted, (0.7f, 0.9f), (1.2f, 1.6f), (1.2f, 1.9f), (0.7f, 1.2f), (0.9f, 0.7f), (0.6f, 1.1f)); // Amphore
                foreach (float s in new[] { -1f, 1f }) Bow(l, Clutter.TilePainted, 0.4f, 0.4f, V(4 + s * 0.8f, 12.2f, 5.6f), V(4 + s * 1.9f, 11.9f, 5.6f), V(4 + s * 1.7f, 10.4f, 5.6f));
                At(l, 8.8f, 7.6f, 5.4f, m => // Goldmaske auf dem Ständer
                {
                    Cb(m, -1.4f, 0, -0.9f, 1.4f, 0.6f, 0.9f, dark, 0);
                    Rod3(m, 0, 0.4f, -0.3f, 0, 3, -0.3f, 0.5f, dark);
                    Cb(m, -1.5f, 1.6f, 0, 1.5f, 5, 0.6f, Clutter.TileGold);
                    Cb(m, -1.1f, 1, 0.05f, 1.1f, 5.5f, 0.55f, Clutter.TileGold);
                    Cb(m, -0.3f, 2.4f, 0.5f, 0.3f, 3.8f, 1.15f, Clutter.TileGold);
                    foreach (float x in new[] { -0.75f, 0.75f }) Cb(m, x - 0.4f, 3.6f, 0.5f, x + 0.4f, 4.1f, 0.72f, dark);
                    Cb(m, -0.7f, 1.7f, 0.5f, 0.7f, 2, 0.7f, dark);
                });
                At(l, 12.6f, 7.6f, 6, m => Figurine(m, Clutter.TileStone, Clutter.TileStone), ry: -14, scale: 0.86f);
                foreach (var (x, z, n) in new[] { (4f, 10.8f, 4), (5.6f, 11.4f, 2), (5.2f, 9.8f, 3) }) for (int i = 0; i < n; i++) Disk(l, x + i % 2 * 0.12f, z, 7.65f + i * 0.5f, 8.2f + i * 0.5f, 0.8f, Clutter.TileGold); // Münzen
                Ct(l, 7.4f, 7.7f, 9.4f, 10.6f, 8.3f, 12.2f, Clutter.TileSlab, ry: 10);
                Turned(l, 12.6f, 10.8f, 7.6f, Clutter.TileCopper, (0.5f, 1.7f), (1, 1.6f), (0.7f, 1.2f), (0.6f, 0.6f)); // Bronzehelm
                Ct(l, 12.2f, 7.8f, 12, 13, 9, 12.6f, Clutter.TileCopper);
                RollAlongX(l, 2, 7, 1, 8, 1, Clutter.TileChart, Clutter.TilePaper); // Rollen unter dem Tisch
                RollAlongX(l, 8.2f, 13.6f, 0.9f, 8.2f, 0.9f, Clutter.TilePaper, Clutter.TilePaper);
                break;
            case "ware_maps":
                Cb(l, 1.4f, 0, 5.6f, 14.6f, 5.8f, 6.4f, dark, 0); // Fächerkasten für Rollen
                foreach (float y in new[] { 0f, 2.6f, 5.2f }) Cb(l, 1.4f, y, 6.2f, 14.6f, y + 0.6f, 12.4f, oak, 0);
                for (int i = 0; i < 5; i++) Cb(l, 1.4f + i * 3.15f, 0.2f, 6.3f, 2 + i * 3.15f, 5.6f, 12.3f, oak, 2);
                for (int i = 0; i < 8; i++)
                {
                    if (i == 5) continue;
                    float x = 3.3f + i % 4 * 3.15f, y = 1.55f + i / 4 * 2.6f;
                    RollAlongZ(l, x, y, 6.6f, 12.6f + Dice(29, i) * 1.4f, 0.92f, i % 3 == 0 ? Clutter.TileChart : Clutter.TilePaper, Clutter.TilePaper);
                    if (i % 2 == 0) RollAlongZ(l, x, y, 11.6f, 12.2f, 1.02f, Clutter.TileRed);
                }
                At(l, 8, 5.8f, 7, m => // Tafel mit aufgespannter Karte
                {
                    Cb(m, -6.4f, 0, -0.5f, 6.4f, 9.8f, 0, oak, 0);
                    Cb(m, -5.7f, 0.6f, -0.1f, 5.7f, 9.2f, 0.25f, Clutter.TileChart);
                    foreach (float x in new[] { -6.8f, 6 }) Cb(m, x, -0.3f, -0.7f, x + 0.8f, 10.2f, 0.35f, dark, 1);
                    foreach (var (x, y) in new[] { (-5.4f, 8.7f), (5, 8.7f), (-5.4f, 0.8f), (5, 0.8f) }) Cb(m, x, y, 0.2f, x + 0.45f, y + 0.45f, 0.6f, Clutter.TileBrass);
                }, rx: -9);
                Turned(l, 12.4f, 10.4f, 5.8f, Clutter.TileBrass, (0.6f, 1.2f), (0.5f, 1)); // Kompass obenauf
                Disk(l, 12.4f, 10.4f, 6.7f, 7.2f, 0.85f, Clutter.TileDial);
                Slat(l, V(2.4f, 6, 10), V(9.6f, 6, 10.4f), V(0, 1, 0), 3.4f, 0.4f, Clutter.TilePlan, -1);
                break;
            default: return false;
        }
        return true;
    }
}
