using System.Numerics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Weiterer Zierat: Sonnenuhren, Laborgerät, Flaschen, Zeichen- und Messzeug, dann Tanks, Rohre, Pumpen, Kessel und Metallmöbel. Glas ist hier wirklich
/// durchsichtig (<see cref="Clutter.TileClear"/>): dünne Scheiben im Achteck, die Flüssigkeit steht als eigener Körper darin.
/// </summary>
public static partial class Models
{
    // ---------------- Glas ----------------

    /// <summary>Gläserne Röhre, unten und oben offen.</summary>
    private static void GlassRing(List<ModelBox> l, float cx, float cz, float y0, float y1, float r, float w = 0.3f)
    {
        if (r < 0.9f) Cb(l, cx - r, y0, cz - r, cx + r, y1, cz + r, Clutter.TileClear);
        else RimXZ(l, cx, cz, y0, y1, r, w, Clutter.TileClear);
    }

    /// <summary>Bauchiger Kolben mit Hals und Lippe, zum Teil gefüllt (<paramref name="liquid"/> −1: leer).</summary>
    private static void Flask(List<ModelBox> l, float cx, float y, float cz, float r, float neck, int liquid, float fill = 0.5f)
    {
        GlassRing(l, cx, cz, y, y + r * 0.45f, r * 0.72f);
        GlassRing(l, cx, cz, y + r * 0.45f, y + r * 1.45f, r);
        GlassRing(l, cx, cz, y + r * 1.45f, y + r * 1.9f, r * 0.7f);
        GlassRing(l, cx, cz, y + r * 1.9f, y + r * 1.9f + neck, System.Math.Max(0.5f, r * 0.32f));
        Disk(l, cx, cz, y + r * 1.9f + neck - 0.25f, y + r * 1.9f + neck + 0.3f, System.Math.Max(0.65f, r * 0.42f), Clutter.TileGlass);
        Disk(l, cx, cz, y, y + 0.5f, r * 0.55f, Clutter.TileGlass);
        if (liquid < 0) return;
        Disk(l, cx, cz, y + 0.4f, y + r * 0.5f + 0.3f, r * 0.6f, liquid);
        Disk(l, cx, cz, y + r * 0.45f, y + r * (0.5f + 0.95f * fill) + 0.35f, r - 0.35f, liquid);
    }

    /// <summary>Kegelkolben.</summary>
    private static void Cone(List<ModelBox> l, float cx, float y, float cz, float r, float h, int liquid)
    {
        for (int i = 0; i < 4; i++)
        {
            float at = r * (1 - i * 0.2f);
            GlassRing(l, cx, cz, y + h * i * 0.17f, y + h * (i + 1) * 0.17f, at);
            if (liquid >= 0 && i < 2) Disk(l, cx, cz, y + System.Math.Max(0.1f, h * i * 0.17f - 0.1f), y + h * (i + 1) * 0.17f, at - 0.35f, liquid);
        }
        GlassRing(l, cx, cz, y + h * 0.68f, y + h, System.Math.Max(0.5f, r * 0.3f));
        Disk(l, cx, cz, y + h - 0.2f, y + h + 0.4f, System.Math.Max(0.65f, r * 0.42f), Clutter.TileGlass);
    }

    /// <summary>Flasche: farbiges Glas, Schulter, Hals und Korken, wahlweise mit Schildchen vorn.</summary>
    private static void Bottle(List<ModelBox> l, float cx, float y, float cz, float r, float h, int glass, bool cork = true, bool label = false)
    {
        Disk(l, cx, cz, y, y + h * 0.56f, r, glass);
        Disk(l, cx, cz, y + h * 0.5f, y + h * 0.7f, r * 0.72f, glass);
        Disk(l, cx, cz, y + h * 0.66f, y + h * 0.94f, r * 0.38f, glass);
        Disk(l, cx, cz, y + h * 0.86f, y + h * 0.86f + 0.55f, r * 0.5f, glass);
        if (cork) Disk(l, cx, cz, y + h * 0.9f, y + h + 0.3f, r * 0.3f, Clutter.TileCork);
        if (label) Cb(l, cx - r * 0.72f, y + h * 0.14f, cz + r * 0.8f, cx + r * 0.72f, y + h * 0.44f, cz + r + 0.12f, Clutter.TileLabel);
    }

    /// <summary>Glasgefäß mit Stopfen, sichtbar gefüllt.</summary>
    private static void Reagent(List<ModelBox> l, float cx, float y, float cz, float r, float h, int inside, float fill = 0.7f, bool label = true)
    {
        GlassRing(l, cx, cz, y, y + h * 0.78f, r);
        Disk(l, cx, cz, y + 0.05f, y + System.Math.Max(0.6f, h * 0.74f * fill), r - 0.35f, inside);
        Disk(l, cx, cz, y + h * 0.76f, y + h * 0.76f + 0.5f, r * 0.8f, Clutter.TileGlass);
        Disk(l, cx, cz, y + h * 0.8f, y + h * 0.8f + 0.8f, r * 0.5f, Clutter.TileCork);
        if (label) Cb(l, cx - r * 0.6f, y + h * 0.2f, cz + r * 0.86f, cx + r * 0.6f, y + h * 0.55f, cz + r + 0.14f, Clutter.TileLabel);
    }

    /// <summary>Rohr oder Stab mit rundem Querschnitt von a nach b.</summary>
    private static void Tube(List<ModelBox> l, Vector3 a, Vector3 b, float r, int tile)
    {
        var d = Vector3.Normalize(b - a);
        var up = MathF.Abs(d.Y) > 0.8f ? V(1, 0, 0) : V(0, 1, 0);
        var n = Vector3.Normalize(up - Vector3.Dot(up, d) * d);
        var side = Vector3.Cross(d, n);
        Slat(l, a, b, n, r * 1.88f, r * 1.88f, tile);
        Slat(l, a, b, Vector3.Normalize(n + side), r * 1.8f, r * 1.8f, tile);
    }

    private static void TubeRun(List<ModelBox> l, float r, int tile, params Vector3[] p)
    {
        for (int i = 0; i + 1 < p.Length; i++)
        {
            var on = Vector3.Normalize(p[i + 1] - p[i]) * r * 0.25f;
            Tube(l, i == 0 ? p[i] : p[i] - on, i + 2 == p.Length ? p[i + 1] : p[i + 1] + on, r, tile);
        }
    }

    /// <summary>Zerbrochene Scheiben am Boden.</summary>
    private static void Shards(List<ModelBox> l, int seed, int count, float cx, float cz, float r, float y = 0)
    {
        for (int i = 0; i < count; i++)
        {
            float a = Dice(seed, i) * 6.3f, d = r * (0.35f + 0.65f * Dice(seed + 1, i)), s = 0.7f + Dice(seed + 2, i) * 1.1f, x = cx + d * MathF.Cos(a), z = cz + d * MathF.Sin(a);
            Ct(l, x - s, y + 0.05f + i % 4 * 0.1f, z - s * 0.5f, x + s, y + 0.35f + i % 4 * 0.1f, z + s * 0.5f, i % 3 == 0 ? Clutter.TileGlass : Clutter.TileClear, ry: a * 57, rz: Dice(seed + 3, i) * 20 - 10);
        }
    }

    private static bool LabShape(List<ModelBox> l, string key)
    {
        const int dark = Clutter.TileDark, brass = Clutter.TileBrass, paper = Clutter.TilePaper;
        switch (key)
        {
            case "sundial_diptych":
            {
                // zwei Klapptafeln: die untere liegt, die obere steht; dazwischen der gespannte Faden
                Cb(l, 4.2f, 0, 5.6f, 11.8f, 1.1f, 12, Clutter.TileOak, 0);
                Cb(l, 4.7f, 1, 6.2f, 11.3f, 1.55f, 11.6f, Clutter.TileDial);
                foreach (float x in new[] { 4.2f, 11.2f }) Cb(l, x, 0.9f, 5.7f, x + 0.6f, 1.8f, 11.9f, brass);
                Cb(l, 4.2f, 0.9f, 11.4f, 11.8f, 1.75f, 12.05f, brass);
                At(l, 8, 1.2f, 5.2f, m =>
                {
                    Cb(m, -3.8f, 0, -0.55f, 3.8f, 7.6f, 0.5f, Clutter.TileOak, 0);
                    Cb(m, -3.2f, 0.7f, 0.4f, 3.2f, 6.9f, 0.8f, Clutter.TileDial);
                    Cb(m, -3.75f, 6.9f, -0.6f, 3.75f, 7.7f, 0.9f, brass);
                    foreach (float x in new[] { -3.8f, 3.2f }) Cb(m, x, 0.4f, -0.5f, x + 0.6f, 7, 0.95f, brass);
                    Disk(m, 0, 0.6f, 5.6f, 6.2f, 0.35f, brass);
                }, rx: -5);
                foreach (float x in new[] { 5f, 9.6f }) RollAlongX(l, x, x + 1.4f, 1.2f, 5.4f, 0.65f, brass); // Scharniere
                Rod3(l, 8, 6.9f, 5.6f, 8, 1.7f, 10.8f, 0.24f, Clutter.TileCanvas);
                Disk(l, 8, 10.9f, 1.4f, 2, 0.45f, brass);
                Disk(l, 5.9f, 7.8f, 1.5f, 2.05f, 1, Clutter.TileGlass); // kleiner Kompass
                Rod3(l, 5.3f, 2.1f, 7.6f, 6.5f, 2.1f, 8, 0.2f, Clutter.TileToyRed);
                break;
            }
            case "sundial_equatorial":
                Turned(l, 8, 8, 0, Clutter.TileStone, (1, 4.6f), (0.8f, 3.6f), (0.7f, 2.4f));
                Turned(l, 8, 8, 2.4f, brass, (0.8f, 1.5f), (1.4f, 0.8f));
                At(l, 8, 7.6f, 8, m =>
                {
                    RimXZ(m, 0, 0, -0.55f, 0.55f, 4.6f, 0.8f, brass); // Äquatorring mit Stunden
                    for (int i = 0; i < 12; i++) At(m, 0, 0, 0, t => Cb(t, 3.4f, 0.4f, -0.14f, 4.4f, 0.75f, 0.14f, dark), ry: i * 30);
                    Rod3(m, 0, -4.7f, 0, 0, 5, 0, 0.4f, Clutter.TileIron); // Polstab
                    Disk(m, 0, 0, 4.6f, 5.4f, 0.55f, Clutter.TileGold);
                }, rx: 40);
                At(l, 8, 7.6f, 8, m =>
                {
                    for (int i = 0; i < 9; i++) m.Add(new(-0.45f, -5.6f, -1.05f, 0.45f, -4.8f, 1.05f, Ck(brass), RotX: i * 26 - 104)); // Bügel
                });
                Cb(l, 7.6f, 3.4f, 7.6f, 8.4f, 3.9f, 8.4f, brass);
                break;
            case "lab_set":
                Cb(l, 1, 0, 3.6f, 15, 0.9f, 12.6f, dark, 0);
                // Stativ mit Ring und Kolben über dem Brenner
                Cb(l, 2, 0.8f, 4.6f, 6.6f, 1.5f, 8.8f, Clutter.TileIron);
                Rod3(l, 2.8f, 1.2f, 5.4f, 2.8f, 12.8f, 5.4f, 0.55f, Clutter.TileSteel);
                Cb(l, 2.3f, 6.4f, 4.9f, 3.3f, 7.4f, 5.9f, brass);
                Rod3(l, 2.8f, 6.9f, 5.4f, 4, 6.9f, 6.4f, 0.4f, Clutter.TileSteel);
                RimXZ(l, 5.2f, 7.4f, 6.6f, 7.1f, 1.9f, 0.4f, Clutter.TileSteel);
                Turned(l, 5.2f, 7.4f, 1.4f, brass, (0.7f, 1.3f), (1.7f, 0.6f), (0.5f, 0.85f));
                Flask(l, 5.2f, 6.2f, 7.4f, 2, 1.6f, Clutter.TileLiquidAmber, 0.4f);
                Rod3(l, 2.8f, 11.4f, 5.4f, 4.4f, 11.4f, 6.8f, 0.4f, Clutter.TileSteel);
                // Glasrohr hinüber in den Kegelkolben
                Bow(l, Clutter.TileGlass, 0.42f, 0.42f, V(5.2f, 11.4f, 7.4f), V(5.4f, 12.6f, 7.4f), V(7.4f, 12.4f, 7.5f), V(10.2f, 8, 7.6f), V(10.6f, 5.6f, 7.6f));
                Cone(l, 10.6f, 0.9f, 7.6f, 2.3f, 5, Clutter.TileLiquidGreen);
                // Reagenzglasständer
                Cb(l, 8.8f, 0.8f, 10.4f, 14.4f, 1.4f, 12, Clutter.TileOak, 0);
                Cb(l, 8.8f, 3, 10.4f, 14.4f, 3.5f, 12, Clutter.TileOak, 0);
                foreach (float x in new[] { 8.8f, 13.9f }) Cb(l, x, 1.2f, 10.6f, x + 0.5f, 3.2f, 11.8f, Clutter.TileOak, 1);
                for (int i = 0; i < 4; i++)
                {
                    float x = 10 + i * 1.15f;
                    Cb(l, x - 0.38f, 1.3f, 10.8f, x + 0.38f, 4.9f, 11.56f, Clutter.TileClear);
                    if (i != 2) Cb(l, x - 0.26f, 1.4f, 10.92f, x + 0.26f, 2.7f + Dice(9, i), 11.44f, new[] { Clutter.TileLiquidBlue, Clutter.TileLiquidRed, 0, Clutter.TileLiquidAmber }[i]);
                }
                Reagent(l, 13.4f, 0.9f, 5.4f, 1.2f, 3.4f, Clutter.TileLiquidBlue);
                break;
            case "lab_broken":
                Ct(l, 1.6f, 0.3f, 2, 11, 1.1f, 9.4f, dark, ry: 12, rz: -4, grain: 0);
                At(l, 11.4f, 1.9f, 11, m =>
                {
                    Cb(m, -2, 0, -2, 2, 0.7f, 2, Clutter.TileIron);
                    Rod3(m, -1.4f, 0.4f, -1.4f, -1.4f, 10, -1.4f, 0.55f, Clutter.TileSteel);
                    RimXZ(m, 0.6f, -0.4f, 5.4f, 5.9f, 1.9f, 0.4f, Clutter.TileSteel);
                }, ry: 40, rz: 84);
                At(l, 5.4f, 1, 5.4f, m => // der Kolben, oben weggebrochen
                {
                    GlassRing(m, 0, 0, 0, 0.8f, 1.6f);
                    GlassRing(m, 0, 0, 0.8f, 2, 2.2f);
                    for (int i = 0; i < 5; i++) At(m, 0, 0, 0, t => Cb(t, -0.8f, 1.9f, 1.75f, 0.7f, 2.4f + Dice(6, i) * 1.4f, 2.05f, Clutter.TileClear), ry: i * 45);
                    Disk(m, 0, 0, 0.05f, 0.9f, 1.4f, Clutter.TileLiquidAmber);
                }, rz: 7);
                Disk(l, 8.4f, 6.2f, 0.1f, 0.62f, 2.4f, Clutter.TileLiquidGreen); // eingetrocknete Lache
                At(l, 11.6f, 1.3f, 5.4f, m => Cone(m, 0, -2.4f, 0, 2, 4.6f, -1), rx: 86, ry: 30);
                foreach (var (x, z, turn) in new[] { (4f, 12f, 20f), (6.4f, 13.4f, -30), (2.6f, 9.8f, 70) }) Ct(l, x - 1.7f, 0.05f, z - 0.35f, x + 1.7f, 0.75f, z + 0.35f, Clutter.TileClear, ry: turn);
                Shards(l, 523, 14, 8, 8, 6.6f);
                break;
            case "alembic":
                // Kupferblase auf dem Dreifuß, der Helm mit langem Schnabel, die Vorlage aus Ton
                for (int i = 0; i < 3; i++) { float a = i * 2.09f + 0.5f; Rod3(l, 5 + 2.9f * MathF.Cos(a), 0, 8 + 2.9f * MathF.Sin(a), 5 + 2.2f * MathF.Cos(a), 3, 8 + 2.2f * MathF.Sin(a), 0.6f, Clutter.TileIron); }
                RimXZ(l, 5, 8, 2.6f, 3.2f, 2.7f, 0.6f, Clutter.TileIron);
                Turned(l, 5, 8, 2.6f, Clutter.TileCopper, (0.9f, 2.2f), (2.4f, 3.1f), (0.9f, 2.4f), (1, 1.4f), (0.7f, 1.8f));
                Turned(l, 5, 8, 8.2f, Clutter.TileCopperBright, (1.8f, 2.4f), (1.1f, 1.8f), (0.7f, 1), (0.8f, 0.5f));
                TubeRun(l, 0.62f, Clutter.TileCopperBright, V(6.8f, 9.6f, 8), V(9, 9.4f, 8), V(11.6f, 7, 8), V(12.4f, 5, 8));
                Turned(l, 12.4f, 8, 0, Clutter.TileTerra, (0.6f, 1.4f), (2, 2.2f), (0.8f, 1.6f), (1, 0.8f), (0.6f, 1.2f));
                Disk(l, 5, 8, 0, 0.6f, 2, Clutter.TileAsh);
                Turned(l, 5, 8, 0.5f, brass, (0.6f, 1), (0.8f, 0.5f));
                break;
            case "bottles":
                Bottle(l, 4.4f, 0, 6.4f, 1.6f, 8.8f, Clutter.TileLiquidGreen);
                Bottle(l, 7.8f, 0, 5.6f, 1.5f, 9.4f, dark, label: true);
                Bottle(l, 11.2f, 0, 6.6f, 1.8f, 6.6f, Clutter.TileLiquidAmber, cork: false);
                Bottle(l, 6, 0, 9.6f, 1.3f, 5.6f, Clutter.TileLiquidBlue, label: true);
                Reagent(l, 9.4f, 0, 9.2f, 1.3f, 4.6f, Clutter.TileLiquidRed);
                At(l, 11.8f, 1.2f, 11.2f, m => Bottle(m, 0, -3, 0, 1.2f, 6.4f, Clutter.TileLiquidGreen, cork: false), rx: 90, ry: 72); // eine liegt
                break;
            case "reagents":
                Cb(l, 1.2f, 0, 3.6f, 14.8f, 0.8f, 9.4f, Clutter.TileOak, 0);
                Cb(l, 1.2f, 0.8f, 3.6f, 14.8f, 4, 4.3f, Clutter.TileOak, 0);
                foreach (float x in new[] { 1.2f, 14.1f }) Cb(l, x, 0.7f, 4.2f, x + 0.7f, 2.6f, 9.4f, Clutter.TileOak, 2);
                Cb(l, 1.9f, 1.8f, 8.9f, 14.1f, 2.4f, 9.4f, Clutter.TileOak, 0);
                foreach (var (x, h, inside) in new[] { (3.4f, 5.4f, Clutter.TileLiquidRed), (6.2f, 6.4f, Clutter.TileGold), (9.2f, 5, Clutter.TileLiquidGreen), (12.4f, 6, Clutter.TileLiquidBlue) })
                    Reagent(l, x, 0.8f, 6.6f, 1.25f, h, inside);
                Turned(l, 4.4f, 11.2f, 0, Clutter.TileCream, (0.6f, 1.2f), (1.3f, 1.7f), (0.5f, 1.9f)); // Mörser
                Rod3(l, 4.2f, 1.6f, 11.2f, 6, 3.9f, 11.8f, 0.6f, Clutter.TileCream);
                Disk(l, 10, 11.4f, 0, 0.6f, 1.7f, Clutter.TileGlass);
                Turned(l, 10, 11.4f, 0.5f, Clutter.TileGold, (0.5f, 1.2f), (0.5f, 0.7f)); // Häufchen Schwefel
                break;
            case "medicine":
                CrateBox(l, 2.4f, 0, 4, 10.6f, 3.4f, 9.6f, open: true);
                Cb(l, 2.6f, 2.9f, 3.4f, 10.4f, 3.6f, 4.2f, dark, 0);
                foreach (var (x, z, tile) in new[] { (4.6f, 5.8f, Clutter.TileLiquidAmber), (7, 5.6f, Clutter.TileLiquidGreen), (8.8f, 7.6f, Clutter.TileLiquidRed), (5.8f, 8, dark) }) Bottle(l, x, 0.9f, z, 0.95f, 4.8f, tile, label: z > 7);
                Turned(l, 12.6f, 7, 0, Clutter.TileDelft, (0.5f, 1.2f), (2, 1.6f), (0.5f, 1.2f)); // Salbentopf
                Disk(l, 12.6f, 7, 2.8f, 3.4f, 1.5f, Clutter.TileLeather);
                RollAlongX(l, 5, 9.6f, 0.9f, 11.6f, 0.9f, Clutter.TileWhiteCloth, Clutter.TileCanvas); // Verband
                Slat(l, V(9, 0.15f, 11.8f), V(12.6f, 0.15f, 11), V(0, 1, 0), 1.6f, 0.3f, Clutter.TileWhiteCloth, -1);
                break;
            case "drafting_tools":
                Slat(l, V(1.2f, 0.25f, 8), V(14.6f, 0.25f, 7.4f), V(0, 1, 0), 10.4f, 0.5f, Clutter.TilePlan, -1);
                RollAlongX(l, 1.6f, 14.4f, 0.7f, 2.8f, 0.75f, paper, paper); // eingerollter Rand
                At(l, 6.2f, 0.7f, 8.8f, m => // Winkel
                {
                    Cb(m, -3, 0, -2.6f, 3.4f, 0.4f, -1.9f, Clutter.TilePale, 0);
                    Cb(m, -3, 0, -1.9f, -2.3f, 0.4f, 3.2f, Clutter.TilePale, 2);
                    Slat(m, V(-2.6f, 0.2f, 2.9f), V(3.1f, 0.2f, -2.2f), V(0, 1, 0), 0.7f, 0.38f, Clutter.TilePale);
                }, ry: 14);
                At(l, 11.4f, 0.6f, 8, m => // Zirkel
                {
                    Rod3(m, 0, 0.45f, -3, -1.6f, 0.2f, 2.6f, 0.45f, brass);
                    Rod3(m, 0, 0.5f, -3, 1.7f, 0.2f, 2.4f, 0.45f, brass);
                    Disk(m, 0, -3.1f, 0.05f, 1, 0.65f, brass);
                    Rod3(m, -1.6f, 0.2f, 2.6f, -1.9f, 0.15f, 3.6f, 0.26f, Clutter.TileSteel);
                    Rod3(m, 1.7f, 0.2f, 2.4f, 2, 0.15f, 3.4f, 0.26f, dark);
                }, ry: -20);
                Ct(l, 2.4f, 0.5f, 12.2f, 12.6f, 0.95f, 13.2f, Clutter.TileOak, ry: 3, grain: 0); // Lineal
                for (int i = 0; i < 9; i++) Cb(l, 3 + i * 1.1f, 0.9f, 12.6f, 3.2f + i * 1.1f, 1.05f, 13.1f, dark);
                Rod3(l, 9.4f, 0.8f, 11.4f, 13.6f, 0.75f, 10.4f, 0.5f, Clutter.TileToyRed);
                Disk(l, 13.4f, 4.6f, 0.4f, 1.9f, 0.9f, dark); // Tuschefässchen
                Disk(l, 13.4f, 4.6f, 1.8f, 2.3f, 0.5f, brass);
                break;
            case "precision_tools":
                Cb(l, 1.4f, 0, 3, 14.6f, 0.8f, 11, dark, 0); // Kasten mit Samt
                Cb(l, 2, 0.6f, 3.6f, 14, 1.15f, 10.4f, Clutter.TileVelvet);
                foreach (var (x0, z0, x1, z1) in new[] { (1.4f, 3f, 14.6f, 3.6f), (1.4f, 10.4f, 14.6f, 11), (1.4f, 3.6f, 2, 10.4f), (14, 3.6f, 14.6f, 10.4f) }) Cb(l, x0, 0.7f, z0, x1, 1.7f, z1, dark, x1 - x0 > 2 ? 0 : 2);
                l.Add(new(1.4f, 1, 2.2f, 14.6f, 7.4f, 3, Ck(dark), RotX: -14, Ox: 8, Oy: 1, Oz: 3, Grain: 0));
                l.Add(new(2.2f, 1.7f, 2.95f, 13.8f, 6.7f, 3.25f, Ck(Clutter.TileVelvet), RotX: -14, Ox: 8, Oy: 1, Oz: 3));
                Cb(l, 3, 1.1f, 5, 12.4f, 1.7f, 5.9f, Clutter.TileSteel); // Schieblehre
                Cb(l, 3, 1.05f, 5.8f, 3.8f, 1.65f, 7.8f, Clutter.TileSteel);
                Cb(l, 5.6f, 1.08f, 5.7f, 6.4f, 1.68f, 7.8f, Clutter.TileSteel);
                Cb(l, 5.4f, 1.3f, 4.7f, 7.6f, 2, 6.2f, brass);
                RimXZ(l, 11, 8.6f, 1.1f, 1.7f, 1.4f, 0.4f, Clutter.TileSteel); // Lupe
                Disk(l, 11, 8.6f, 1.12f, 1.62f, 1, Clutter.TileGlass);
                Rod3(l, 9.6f, 1.4f, 8.8f, 7, 1.4f, 9.2f, 0.6f, Clutter.TileOak);
                Turned(l, 4.4f, 12.8f, 0, brass, (1.6f, 0.9f), (0.5f, 0.6f)); // Gewichtssatz
                Turned(l, 6.6f, 12.8f, 0, brass, (1.2f, 0.75f), (0.5f, 0.45f));
                Turned(l, 8.4f, 12.8f, 0, brass, (0.8f, 0.6f), (0.5f, 0.35f));
                Turned(l, 12, 12.6f, 0, Clutter.TileSteel, (0.6f, 1.4f), (0.5f, 1)); // Uhrwerk im Glas
                Disk(l, 12, 12.6f, 1, 1.55f, 0.8f, Clutter.TileGold);
                break;
            case "sea_charts":
                Slat(l, V(1.6f, 0.25f, 7.4f), V(14.4f, 0.25f, 8.4f), V(0, 1, 0), 10, 0.5f, Clutter.TileChart, -1);
                RollAlongX(l, 2, 13.4f, 0.9f, 12.9f, 0.9f, Clutter.TileChart, paper);
                RollAlongX(l, 3, 13.8f, 2.2f, 12.3f, 0.75f, paper, paper);
                Disk(l, 8.2f, 12.3f, 1.4f, 3.2f, 1.05f, Clutter.TileRed);
                Turned(l, 11.4f, 5.6f, 0.5f, brass, (0.9f, 2), (0.5f, 1.8f)); // Kompass
                Disk(l, 11.4f, 5.6f, 1.3f, 2.1f, 1.45f, Clutter.TileDial);
                Rod3(l, 10.3f, 2.2f, 5.2f, 12.5f, 2.2f, 6, 0.24f, Clutter.TileToyRed);
                At(l, 5, 0.6f, 6.4f, m => { Rod3(m, 0, 0.4f, -2.4f, -1, 0.3f, 2.2f, 0.4f, brass); Rod3(m, 0, 0.45f, -2.4f, 1.1f, 0.3f, 2.1f, 0.4f, brass); Disk(m, 0, -2.4f, 0, 0.9f, 0.5f, brass); }, ry: 34);
                Ct(l, 2, 0.4f, 9.8f, 9, 0.9f, 10.6f, Clutter.TileOak, ry: -8, grain: 0);
                Turned(l, 2.9f, 4.2f, 0.4f, Clutter.TileStone, (0.9f, 1), (0.5f, 0.7f)); // Beschwerer
                break;
            case "writing_set":
                Slat(l, V(3, 0.2f, 9.4f), V(12.4f, 0.2f, 9), V(0, 1, 0), 6.6f, 0.4f, paper, -1);
                Slat(l, V(3.8f, 0.45f, 9.8f), V(12.8f, 0.45f, 10.2f), V(0, 1, 0), 5.8f, 0.4f, paper, -1);
                Cb(l, 3, 0, 3.6f, 9, 1, 5.6f, dark, 0); // Schreibgarnitur
                Turned(l, 4.6f, 4.6f, 0.9f, Clutter.TileGlaze, (0.7f, 1.1f), (1, 0.9f), (0.5f, 0.6f));
                Disk(l, 4.6f, 4.6f, 2.8f, 3.35f, 0.42f, dark);
                Turned(l, 7.4f, 4.6f, 0.9f, brass, (0.8f, 0.9f), (0.5f, 0.6f));
                Bow(l, Clutter.TileWhiteFur, 0.5f, 0.4f, V(7.4f, 1.6f, 4.6f), V(7.9f, 3.4f, 4.2f), V(8.8f, 5.2f, 3.9f), V(10.2f, 6.6f, 3.8f)); // Federkiel
                Slat(l, V(8, 3.4f, 4.2f), V(10.6f, 6.9f, 3.7f), V(0.1f, 0, 1), 1.5f, 0.22f, Clutter.TileWhiteCloth, -1);
                RollAlongX(l, 10.6f, 13.6f, 0.6f, 5.6f, 0.65f, Clutter.TileRed, Clutter.TileRed); // Siegellack
                Turned(l, 12.4f, 7.2f, 0.3f, brass, (0.6f, 0.8f), (0.5f, 0.5f), (1.4f, 0.4f), (0.6f, 0.6f)); // Petschaft
                Disk(l, 10.6f, 11.6f, 0.5f, 1, 0.8f, Clutter.TileRed);
                break;
            case "lens_stand":
                Turned(l, 8, 8, 0, dark, (0.8f, 3.6f), (0.6f, 2.8f));
                Turned(l, 8, 8, 1.4f, brass, (0.6f, 1.2f), (5, 0.55f), (0.6f, 0.9f));
                Rod3(l, 8, 7.2f, 3, 8, 7.2f, 13.4f, 0.7f, brass);
                foreach (var (z, r, y) in new[] { (3.6f, 2.8f, 9.8f), (8.4f, 2.1f, 9.8f), (12.6f, 1.5f, 9.8f) })
                {
                    RimXY(l, 8, y, z - 0.35f, z + 0.35f, r, 0.45f, brass);
                    RollAlongZ(l, 8, y, z - 0.25f, z + 0.25f, r - 0.35f, Clutter.TileClear);
                    Rod3(l, 8, 7.2f, z, 8, y - r + 0.2f, z, 0.5f, brass);
                    Cb(l, 7.4f, 6.7f, z - 0.6f, 8.6f, 7.7f, z + 0.6f, brass);
                }
                break;
            case "shelf_bottles":
                ShelfBoards(l);
                foreach (var (x, y, r, h, tile, tag) in new[]
                         {
                             (2.6f, 8f, 1.3f, 3.9f, Clutter.TileLiquidGreen, false), (5.6f, 8, 1, 3.3f, dark, true), (8, 8, 1.4f, 3.7f, Clutter.TileLiquidAmber, false), (12, 8, 1.1f, 3.8f, Clutter.TileLiquidGreen, true),
                             (3.4f, 13, 1.1f, 2.8f, Clutter.TileLiquidBlue, false), (9.4f, 13, 1.2f, 2.9f, dark, true), (12.4f, 13, 0.9f, 2.7f, Clutter.TileLiquidRed, false),
                         }) Bottle(l, x, y, 2.4f, r, h, tile, label: tag);
                At(l, 6.4f, 13.8f, 2.4f, m => Bottle(m, 0, -1.4f, 0, 0.8f, 3, Clutter.TileLiquidGreen), rz: 90);
                break;
            case "shelf_reagents":
                ShelfBoards(l);
                foreach (var (x, y, h, tile) in new[]
                         {
                             (2.7f, 8f, 3.8f, Clutter.TileLiquidRed), (6, 8, 3.4f, Clutter.TileGold), (9.4f, 8, 3.8f, Clutter.TileLiquidGreen), (12.8f, 8, 3.2f, Clutter.TileAsh),
                             (3.4f, 13, 2.8f, Clutter.TileLiquidBlue), (6.6f, 13, 2.8f, Clutter.TileCopperOre), (11.6f, 13, 2.8f, Clutter.TileLiquidAmber),
                         }) Reagent(l, x, y, 2.4f, 1.25f, h, tile);
                break;
            case "shelf_instruments":
                ShelfBoards(l);
                Turned(l, 3, 2.4f, 8, brass, (0.6f, 1.3f), (0.6f, 0.5f)); // kleine Waage
                Rod3(l, 3, 9, 2.4f, 3, 11.4f, 2.4f, 0.35f, brass);
                Rod3(l, 1.4f, 11, 2.4f, 4.6f, 11.2f, 2.4f, 0.3f, brass);
                foreach (float x in new[] { 1.5f, 4.5f }) { Rod3(l, x, 11, 2.4f, x, 9.7f, 2.4f, 0.2f, Clutter.TileIron); Disk(l, x, 2.4f, 9.3f, 9.8f, 0.8f, brass); }
                Cb(l, 6.2f, 8, 1, 9.8f, 8.6f, 4, dark, 0); // Chronometer im Kasten
                Cb(l, 6.4f, 8.5f, 1.2f, 9.6f, 10.4f, 3.8f, dark, 0);
                Disk(l, 8, 2.5f, 10.2f, 10.9f, 1.15f, brass);
                Disk(l, 8, 2.5f, 10.5f, 11.1f, 0.9f, Clutter.TileDial);
                Tube(l, V(11, 9.2f, 1.4f), V(14.4f, 9.2f, 3.6f), 0.75f, brass); // Fernrohr
                Tube(l, V(10.2f, 9.2f, 0.9f), V(11.2f, 9.2f, 1.5f), 0.55f, dark);
                Cb(l, 12.2f, 8, 2, 13.2f, 8.8f, 3, brass);
                RimXY(l, 3.6f, 14.4f, 2, 2.5f, 1.35f, 0.35f, brass); // Winkelmesser
                Cb(l, 2.4f, 14.2f, 2.05f, 4.8f, 14.6f, 2.45f, brass);
                RollAlongX(l, 6.4f, 10.8f, 13.7f, 2.4f, 0.7f, Clutter.TilePlan, paper);
                RollAlongX(l, 6.8f, 11.2f, 14.8f, 2.2f, 0.55f, paper, paper);
                Turned(l, 13, 2.4f, 13, Clutter.TileSteel, (0.6f, 1), (1.4f, 0.4f), (0.7f, 0.8f));
                break;
            default: return false;
        }
        return true;
    }

    // ---------------- Tanks, Rohre, Kessel ----------------

    private const float PipeR = 2.2f, PipeY = 3.5f;

    /// <summary>Flansch quer zur Achse mit Schraubenköpfen; <paramref name="axis"/> wie bei <see cref="SteamRound"/>.</summary>
    private static void Flange(List<ModelBox> l, int axis, float at, float u, float v, float r, int tile)
    {
        SteamRound(l, axis, at, at + 0.9f, u, v, r, Ck(tile));
        for (int i = 0; i < 6; i++)
        {
            float a = i * MathF.PI / 3 + 0.26f, p = u + (r - 0.55f) * MathF.Cos(a), q = v + (r - 0.55f) * MathF.Sin(a);
            const float s = 0.3f, o = 0.32f; // die Köpfe stehen vor allen Lagen des Kranzes, die gegen Flimmern auseinanderrücken
            if (axis == 0) Cb(l, at - o, p - s, q - s, at + 0.9f + o, p + s, q + s, Clutter.TileIron);
            else if (axis == 1) Cb(l, p - s, at - o, q - s, p + s, at + 0.9f + o, q + s, Clutter.TileIron);
            else Cb(l, p - s, q - s, at - o, p + s, q + s, at + 0.9f + o, Clutter.TileIron);
        }
    }

    /// <summary>Handrad in der X-Y-Ebene um (cx, cy) vor z.</summary>
    private static void HandWheel(List<ModelBox> l, float cx, float cy, float z, float r, int tile)
    {
        RimXY(l, cx, cy, z, z + 0.7f, r, 0.6f, tile);
        for (int i = 0; i < 4; i++)
        {
            float a = i * MathF.PI / 2 + 0.4f;
            Rod3(l, cx, cy, z + 0.35f, cx + (r - 0.4f) * MathF.Cos(a), cy + (r - 0.4f) * MathF.Sin(a), z + 0.35f, 0.45f, tile);
        }
        RollAlongZ(l, cx, cy, z - 0.3f, z + 1, 0.7f, tile);
    }

    /// <summary>Druckmesser, Blatt nach +Z.</summary>
    private static void DialGauge(List<ModelBox> l, float cx, float cy, float z, float r, float needle)
    {
        RollAlongZ(l, cx, cy, z, z + 1.2f, r, Clutter.TileBrass);
        RollAlongZ(l, cx, cy, z + 0.9f, z + 1.45f, r * 0.84f, Clutter.TileDial);
        float a = needle * MathF.PI / 180;
        Rod3(l, cx - 0.2f * r * MathF.Cos(a), cy - 0.2f * r * MathF.Sin(a), z + 1.55f, cx + r * 0.62f * MathF.Cos(a), cy + r * 0.62f * MathF.Sin(a), z + 1.55f, MathF.Max(0.22f, r * 0.1f), Clutter.TileToyRed);
        RollAlongZ(l, cx, cy, z + 1.3f, z + 1.85f, r * 0.16f, Clutter.TileBrass);
    }

    private static void GlassTank(List<ModelBox> l, float r, float bottom, float top, bool broken)
    {
        const int steel = Clutter.TileSteel, brass = Clutter.TileBrass;
        Turned(l, 8, 8, 0, Clutter.TileIron, (0.8f, r + 0.7f), (bottom - 1.6f, r + 0.2f));
        Disk(l, 8, 8, bottom - 0.9f, bottom, r + 0.5f, brass);
        float half = (top - bottom) / 2;
        for (int i = 0; i < 4; i++)
        {
            float a = i * MathF.PI / 2 + MathF.PI / 4, x = 8 + (r + 0.35f) * MathF.Cos(a), z = 8 + (r + 0.35f) * MathF.Sin(a);
            if (!broken) Disk(l, x, z, bottom - 0.4f, top + 0.4f, 0.5f, steel);
            else if (i < 3) Rod3(l, x, bottom - 0.4f, z, x + (i - 1) * 1.1f, bottom + half * (1.5f - i * 0.4f), z + (i - 1) * 0.6f, 0.9f, steel);
        }
        Cb(l, 7, 0.6f, 8 + r, 9, 2, 8 + r + 1, brass); // Ablass
        if (!broken)
        {
            GlassRing(l, 8, 8, bottom - 0.2f, top + 0.2f, r, 0.35f);
            Disk(l, 8, 8, bottom - 0.1f, bottom + (top - bottom) * 0.42f, r - 0.6f, Clutter.TileLiquidGreen);
            Disk(l, 8, 8, top, top + 0.9f, r + 0.5f, brass);
            Turned(l, 8, 8, top + 0.8f, Clutter.TileIron, (0.9f, r + 0.1f), (0.7f, r * 0.62f));
            Rod3(l, 8.8f, bottom, 7.4f, 8.8f, top + 0.4f, 7.4f, 0.5f, steel); // Steigrohr innen
            return;
        }
        for (int i = 0; i < 8; i++) // gezackter Rand
        {
            float h = (top - bottom) * (0.12f + 0.55f * Dice(77, i)), wide = r * 0.41f;
            At(l, 8, 0, 8, m =>
            {
                Cb(m, -wide, bottom - 0.2f, r - 0.35f, wide, bottom + h * 0.55f, r, Clutter.TileClear);
                Cb(m, -wide, bottom + h * 0.55f, r - 0.35f, wide * (0.5f - Dice(78, i)), bottom + h, r, Clutter.TileClear);
            }, ry: i * 45);
        }
        Disk(l, 8, 8, bottom - 0.1f, bottom + 0.6f, r - 0.7f, Clutter.TileLiquidGreen);
        Shards(l, 530, 6, 8, 8, r - 1.6f, bottom + 0.6f);
    }

    /// <summary>Metallregal: Winkelpfosten und drei Böden mit Kante.</summary>
    private static void MetalShelf(List<ModelBox> l)
    {
        const int steel = Clutter.TileSteel, iron = Clutter.TileIron;
        foreach (float x in new[] { 0.3f, 14.7f })
        foreach (float z in new[] { 0.4f, 5.8f })
        {
            Cb(l, x, 0, z, x + 1, 16, z + 0.35f, iron);
            Cb(l, x < 8 ? x : x + 0.65f, 0, z < 3 ? z : z - 0.65f, x < 8 ? x + 0.35f : x + 1, 16, z < 3 ? z + 1 : z + 0.35f, iron);
        }
        foreach (float y in new[] { 1.4f, 7, 12.6f })
        {
            Cb(l, 0.7f, y, 0.7f, 15.3f, y + 0.5f, 5.9f, steel);
            Cb(l, 0.8f, y - 0.5f, 5.5f, 15.2f, y + 0.4f, 6, steel);
        }
        Slat(l, V(1, 1.4f, 0.55f), V(15, 7, 0.55f), V(0, 0, 1), 0.7f, 0.3f, iron); // Kreuzstrebe hinten
        Slat(l, V(1, 7, 0.75f), V(15, 1.4f, 0.75f), V(0, 0, 1), 0.7f, 0.3f, iron);
    }

    private static void MetalChair(List<ModelBox> l)
    {
        const int pipe = Clutter.TileSteel;
        foreach (float s in new[] { -1f, 1f })
        {
            Bow(l, pipe, 0.75f, 0.75f, V(s * 3.4f, 0.4f, 3.6f), V(s * 3.4f, 7.6f, 3.2f)); // Vorderbein
            Bow(l, pipe, 0.75f, 0.75f, V(s * 3.4f, 0.4f, -4), V(s * 3.4f, 8, -3), V(s * 3.4f, 15.6f, -4)); // Hinterbein und Lehne in einem
            Rod3(l, s * 3.4f, 3.2f, 3.4f, s * 3.4f, 3.2f, -3.6f, 0.5f, pipe);
            Disk(l, s * 3.4f, 3.6f, 0, 0.6f, 0.65f, Clutter.TileDark);
        }
        Cb(l, -3.8f, 7.6f, -3.4f, 3.8f, 8.2f, 3.8f, Clutter.TileIron);
        Cb(l, -3.3f, 8, -2.8f, 3.3f, 8.8f, 3.3f, Clutter.TileDarkLeather); // Polster
        At(l, 0, 13, -3.7f, m => { Cb(m, -3.6f, -2.2f, -0.3f, 3.6f, 2.4f, 0.2f, Clutter.TileIron); Cb(m, -3, -1.7f, 0.1f, 3, 1.9f, 0.7f, Clutter.TileDarkLeather); }, rx: -7.5f); // genau so geneigt wie die Rohre
        Rod3(l, -3.4f, 3.2f, 0, 3.4f, 3.2f, 0, 0.5f, pipe);
    }

    private static bool MachineShape(List<ModelBox> l, string key, bool lit)
    {
        const int iron = Clutter.TileIron, rust = Clutter.TileRust, steel = Clutter.TileSteel, brass = Clutter.TileBrass, rivets = Clutter.TileRivets;
        switch (key)
        {
            case "tank_glass": GlassTank(l, 5.2f, 2.8f, 12.8f, false); break;
            case "tank_glass_broken": GlassTank(l, 5.2f, 2.8f, 12.8f, true); break;
            case "tank_glass_large":
                GlassTank(l, 6.2f, 3.4f, 28.4f, false);
                RimXZ(l, 8, 8, 15.2f, 16.2f, 6.8f, 0.7f, brass);
                break;
            case "tank_glass_large_broken":
                GlassTank(l, 6.2f, 3.4f, 26, true);
                Shards(l, 543, 7, 8, 8, 7.2f);
                break;
            case "tank_metal":
                for (int i = 0; i < 4; i++) { float a = i * MathF.PI / 2 + 0.785f; Cb(l, 8 + 5 * MathF.Cos(a) - 0.7f, 0, 8 + 5 * MathF.Sin(a) - 0.7f, 8 + 5 * MathF.Cos(a) + 0.7f, 2.4f, 8 + 5 * MathF.Sin(a) + 0.7f, iron); }
                Turned(l, 8, 8, 1.4f, rivets, (0.9f, 5), (10.6f, 6.2f), (0.9f, 5.4f), (0.7f, 3.8f));
                foreach (float y in new[] { 2.2f, 7, 12 }) RimXZ(l, 8, 8, y, y + 0.8f, 6.55f, 0.6f, iron);
                Turned(l, 8, 8, 13.4f, steel, (1, 2.2f), (0.6f, 2.6f), (0.7f, 1)); // Einfüllstutzen
                DialGauge(l, 8, 9.8f, 13.9f, 1.5f, 130);
                Cb(l, 5.4f, 3.6f, 13.8f, 6.4f, 4.6f, 15.2f, brass); // Hahn
                Cb(l, 5.5f, 2.4f, 14.6f, 6.3f, 3.8f, 15.3f, brass);
                Cb(l, 4.9f, 4.6f, 14.5f, 6.9f, 5.1f, 15, rust);
                break;
            case "tank_metal_lying":
                foreach (float x in new[] { 0f, 12.6f })
                {
                    Cb(l, x, 0, 3, x + 3.4f, 1, 13, iron);
                    foreach (float s in new[] { -1f, 1f }) Slat(l, V(x + 1.7f, 0.6f, 8 + s * 4), V(x + 1.7f, 4.8f, 8 + s * 5.4f), V(0, 0, s), 2.8f, 0.8f, iron);
                }
                RollAlongX(l, -2.4f, 18.4f, 7.6f, 8, 5.8f, rivets);
                RollAlongX(l, -3.6f, -2.3f, 7.6f, 8, 4.7f, rivets, rust);
                RollAlongX(l, 18.3f, 19.6f, 7.6f, 8, 4.7f, rivets, rust);
                foreach (float x in new[] { -1.8f, 7.6f, 17 }) RollAlongX(l, x, x + 0.9f, 7.6f, 8, 6.05f, iron);
                Disk(l, 11.6f, 8, 12.8f, 14.4f, 2.4f, steel); // Mannloch
                Disk(l, 11.6f, 8, 13.9f, 14.7f, 2.9f, iron);
                Disk(l, 3.6f, 8, 12.8f, 15, 0.9f, brass);
                Cb(l, 2.6f, 14.8f, 7.6f, 4.6f, 15.4f, 8.4f, rust);
                At(l, 19.4f, 7.6f, 8, m => DialGauge(m, 0, 0, 0, 1.4f, 60), ry: 90, scale: 0.6f);
                break;
            case "pump_broken":
                Cb(l, 2.4f, 0, 3.6f, 13.6f, 1.2f, 12.4f, iron);
                Turned(l, 5.6f, 8, 1.2f, rivets, (0.8f, 2.9f), (6, 2.4f), (0.8f, 2.9f)); // Zylinder
                Disk(l, 5.6f, 8, 8.8f, 9.6f, 1, steel);
                Rod3(l, 5.6f, 9, 8, 6.2f, 13, 8, 0.7f, steel);
                Slat(l, V(4.6f, 12.4f, 8), V(12.4f, 10.4f, 8), V(0, 1, 0), 1.2f, 1.2f, rust); // Schwinge
                foreach (float z in new[] { 6.6f, 9.4f }) Rod3(l, 11.2f, 1, z, 11, 11, 8 + (z - 8) * 0.6f, 0.9f, iron);
                Tube(l, V(7.6f, 3.4f, 8), V(12.4f, 3.4f, 8), 1.1f, rust);
                Flange(l, 0, 12.2f, 3.4f, 8, 1.7f, rust);
                At(l, 10.4f, 1.2f, 11.4f, m => { RimXZ(m, 0, 0, 0, 0.7f, 2.4f, 0.6f, rust); Rod3(m, -2, 0.35f, 0, 0.8f, 0.35f, 0, 0.5f, rust); Rod3(m, 0, 0.35f, -2, 0, 0.35f, 2, 0.5f, rust); }, rx: 5, ry: 20); // Handrad abgefallen
                Ct(l, 3, 1.2f, 11, 5, 1.9f, 11.8f, steel, ry: 30);
                break;
            case "pipe_rusty":
            case "copper_pipe":
            {
                int tile = key == "pipe_rusty" ? rust : Clutter.TileCopper;
                RollAlongX(l, 0, 16, PipeY, 8, PipeR, tile);
                foreach (float x in new[] { 0f, 15.1f }) Flange(l, 0, x, PipeY, 8, 3.1f, tile);
                foreach (float x in new[] { 4f, 11f })
                {
                    Cb(l, x, 0, 5.4f, x + 1, 1.5f, 10.6f, iron);
                    RollAlongX(l, x + 0.1f, x + 0.9f, PipeY, 8, PipeR + 0.35f, iron);
                }
                if (tile == rust) Ct(l, 7, 5.3f, 7.2f, 9.6f, 6, 8.8f, Clutter.TileAsh, ry: 20); // Flicken
                break;
            }
            case "pipe_riser":
            case "copper_riser":
            {
                int tile = key == "pipe_riser" ? rust : Clutter.TileCopper;
                Disk(l, 8, 8, 0, 16, PipeR, tile);
                foreach (float y in new[] { 0f, 15.1f }) Flange(l, 1, y, 8, 8, 3.1f, tile);
                Disk(l, 8, 8, 7.4f, 8.4f, PipeR + 0.4f, iron);
                break;
            }
            case "pipe_elbow":
            case "copper_elbow":
            {
                int tile = key == "pipe_elbow" ? rust : Clutter.TileCopper;
                Disk(l, 8, 8, 7.4f, 16, PipeR, tile);
                RollAlongX(l, 11.9f, 16, PipeY, 8, PipeR, tile);
                TubeRun(l, PipeR + 0.12f, tile, V(8, 8, 8), V(8.4f, 5.9f, 8), V(9.9f, 4.2f, 8), V(12.4f, PipeY, 8));
                Flange(l, 1, 15.1f, 8, 8, 3.1f, tile);
                Flange(l, 0, 15.1f, PipeY, 8, 3.1f, tile);
                RimXZ(l, 8, 8, 8, 8.9f, 2.7f, 0.7f, iron);
                Cb(l, 8.4f, 0, 6.6f, 10.4f, 2.4f, 9.4f, iron); // Fuß
                Cb(l, 7.6f, 0, 5.8f, 11.2f, 0.7f, 10.2f, iron);
                break;
            }
            case "pipe_bend":
                RollAlongX(l, 11.9f, 16, PipeY, 8, PipeR, rust);
                RollAlongZ(l, 8, PipeY, 11.9f, 16, PipeR, rust);
                TubeRun(l, PipeR + 0.12f, rust, V(12.4f, PipeY, 8), V(9.9f, PipeY, 8.6f), V(8.6f, PipeY, 9.9f), V(8, PipeY, 12.4f));
                Flange(l, 0, 15.1f, PipeY, 8, 3.1f, rust);
                Flange(l, 2, 15.1f, 8, PipeY, 3.1f, rust);
                Cb(l, 7.6f, 0, 7.6f, 10.4f, 1.6f, 10.4f, iron);
                break;
            case "pipe_tee":
                RollAlongX(l, 0, 16, PipeY, 8, PipeR, rust);
                Disk(l, 8, 8, PipeY, 16, PipeR, rust);
                Disk(l, 8, 8, 5.2f, 6.6f, PipeR + 0.7f, rust);
                RollAlongX(l, 4.6f, 5.6f, PipeY, 8, PipeR + 0.45f, iron);
                RollAlongX(l, 10.4f, 11.4f, PipeY, 8, PipeR + 0.45f, iron);
                foreach (float x in new[] { 0f, 15.1f }) Flange(l, 0, x, PipeY, 8, 3.1f, rust);
                Flange(l, 1, 15.1f, 8, 8, 3.1f, rust);
                Cb(l, 7, 0, 5.8f, 9, 1.5f, 10.2f, iron);
                break;
            case "pipe_broken":
                At(l, 6, 2, 6, m =>
                {
                    RollAlongX(m, -4.4f, 5, 0, 0, 1.9f, rust);
                    Flange(m, 0, -5, 0, 0, 2.8f, rust);
                    RollAlongX(m, 4.9f, 5.3f, 0, 0, 1.4f, Clutter.TileDark);
                    for (int i = 0; i < 5; i++) m.Add(new(4.8f, 1.2f, -0.6f, 5.8f + Dice(8, i) * 1.4f, 1.8f, 0.6f, Ck(rust), RotX: i * 72)); // aufgerissener Rand
                }, ry: -16, rz: 3);
                At(l, 10.4f, 1.6f, 11.6f, m => { RollAlongX(m, -4, 3.4f, 0, 0, 1.5f, rust); RollAlongX(m, 3.3f, 3.6f, 0, 0, 1.05f, Clutter.TileDark); TubeRun(m, 1.5f, rust, V(-3.8f, 0, 0), V(-5, 0.6f, 0), V(-5.2f, 2.6f, 0)); }, ry: 26);
                Ct(l, 11.6f, 0, 3.4f, 14.4f, 0.7f, 5.4f, rust, ry: 40, rz: 4);
                Ct(l, 3, 0, 12.6f, 4.6f, 0.8f, 13.6f, iron, ry: 10);
                break;
            case "pipe_lamp":
                Cb(l, 5.6f, 4, 0, 10.4f, 11, 0.8f, iron);
                foreach (float y in new[] { 4.6f, 9.8f }) foreach (float x in new[] { 6f, 9.4f }) Cb(l, x, y, 0.7f, x + 0.6f, y + 0.6f, 1.2f, brass);
                TubeRun(l, 0.85f, Clutter.TileCopper, V(8, 5.6f, 0.6f), V(8, 5.6f, 3.6f), V(8, 5.2f, 5), V(8, 6.4f, 5.6f));
                Turned(l, 8, 5.6f, 6, brass, (0.9f, 1.5f), (0.7f, 2.4f));
                Disk(l, 8, 5.6f, 7.6f, 10.6f, 1.2f, lit ? Clutter.TileGlow : Clutter.TileGlass);
                GlassRing(l, 8, 5.6f, 7.4f, 12, 2.1f);
                Turned(l, 8, 5.6f, 11.8f, brass, (0.7f, 2.4f), (0.6f, 1.5f), (0.7f, 0.6f));
                for (int i = 0; i < 4; i++) { float a = i * MathF.PI / 2 + 0.785f; Cb(l, 8 + 2.3f * MathF.Cos(a) - 0.2f, 7.4f, 5.6f + 2.3f * MathF.Sin(a) - 0.2f, 8 + 2.3f * MathF.Cos(a) + 0.2f, 12, 5.6f + 2.3f * MathF.Sin(a) + 0.2f, brass); }
                break;
            case "porthole":
                RollAlongZ(l, 8, 8, 0, 0.9f, 3.6f, Clutter.TileDark);
                RimXY(l, 8, 8, 0, 1.5f, 5.8f, 1.6f, brass);
                RimXY(l, 8, 8, 1, 2.1f, 4.7f, 0.9f, brass);
                RollAlongZ(l, 8, 8, 1.2f, 1.6f, 4, Clutter.TileClear);
                for (int i = 0; i < 8; i++) { float a = i * MathF.PI / 4 + 0.39f; RollAlongZ(l, 8 + 5 * MathF.Cos(a), 8 + 5 * MathF.Sin(a), 1.4f, 1.95f, 0.45f, iron); }
                Cb(l, 2.2f, 7, 0.4f, 3.6f, 9, 2.4f, brass); // Scharnier
                Cb(l, 12.4f, 7.5f, 0.8f, 14, 8.5f, 2.2f, brass);
                Cb(l, 13, 7.1f, 2, 13.8f, 8.9f, 2.9f, brass); // Flügelmutter
                break;
            case "sight_glass":
                foreach (float y in new[] { 2.2f, 12.4f })
                {
                    Cb(l, 6.6f, y - 0.8f, 0, 9.4f, y + 2.2f, 0.7f, iron);
                    RollAlongZ(l, 8, y + 0.7f, 0.6f, 2.6f, 0.75f, brass);
                    Cb(l, 7, y - 0.4f, 2, 9, y + 1.8f, 4, brass);
                    Rod3(l, 9, y + 0.7f, 3, 10.6f, y + 0.7f, 3, 0.45f, brass);
                    Cb(l, 10.2f, y, 2.7f, 10.8f, y + 1.4f, 3.3f, rust);
                }
                Cb(l, 7.35f, 4, 2.35f, 8.65f, 12, 3.65f, Clutter.TileClear);
                Cb(l, 7.6f, 4, 2.6f, 8.4f, 7.6f, 3.4f, Clutter.TileLiquidBlue);
                foreach (float x in new[] { 6.6f, 9 }) Rod3(l, x + 0.2f, 3.6f, 3, x + 0.2f, 12.4f, 3, 0.35f, steel);
                for (int i = 0; i < 6; i++) Cb(l, 6.3f, 4.6f + i * 1.3f, 3.1f, 7, 4.85f + i * 1.3f, 3.4f, brass);
                break;
            case "gauge":
                Cb(l, 5, 2.4f, 0, 11, 13.4f, 0.8f, iron);
                Tube(l, V(8, 2.6f, 1.8f), V(8, 6, 1.8f), 0.7f, Clutter.TileCopper);
                Disk(l, 8, 1.8f, 2.6f, 3.6f, 1.2f, brass);
                RollAlongZ(l, 8, 8.6f, 0.6f, 3.2f, 4.4f, brass);
                RollAlongZ(l, 8, 8.6f, 3, 3.6f, 3.8f, Clutter.TileDial);
                RimXY(l, 8, 8.6f, 2.8f, 4.2f, 4.7f, 0.8f, brass);
                Rod3(l, 8.6f, 8.2f, 3.8f, 5.8f, 10.4f, 3.8f, 0.35f, Clutter.TileToyRed);
                RollAlongZ(l, 8, 8.6f, 3.4f, 4.15f, 0.6f, brass);
                break;
            case "valve":
                RollAlongX(l, 2, 14, 3, 8, 1.9f, rust);
                foreach (float x in new[] { 2f, 13.1f }) Flange(l, 0, x, 3, 8, 2.9f, rust);
                Turned(l, 8, 8, 0.2f, brass, (5.4f, 2.7f), (0.8f, 2), (1.2f, 1.2f));
                Disk(l, 8, 8, 7.4f, 10.4f, 0.45f, steel);
                RimXZ(l, 8, 8, 9.8f, 10.6f, 3.4f, 0.7f, Clutter.TileToyRed);
                for (int i = 0; i < 3; i++) { float a = i * 2.09f; Rod3(l, 8, 10.2f, 8, 8 + 3 * MathF.Cos(a), 10.2f, 8 + 3 * MathF.Sin(a), 0.55f, Clutter.TileToyRed); }
                Disk(l, 8, 8, 9.9f, 11, 0.8f, brass);
                break;
            case "boiler_big":
                foreach (float x in new[] { -5f, 5.6f, 16.4f }) { Cb(l, x, 0, 1.4f, x + 4.4f, 3.4f, 14.6f, Clutter.TileBrick); Cb(l, x - 0.4f, 0, 1, x + 4.8f, 0.8f, 15, Clutter.TileStone); }
                RollAlongX(l, -5.4f, 21.4f, 10, 8, 7.4f, rivets);
                RollAlongX(l, -6.4f, -5.3f, 10, 8, 6.6f, iron);
                RollAlongX(l, 21.3f, 22.4f, 10, 8, 6.6f, iron);
                foreach (float x in new[] { -4.4f, 4.4f, 12.8f, 20 }) RollAlongX(l, x, x + 0.9f, 10, 8, 7.7f, brass);
                // Feuertür und Schilder an der langen Seite
                Cb(l, 4.8f, 4, 15, 11.2f, 10, 16, iron);
                Cb(l, 5.4f, 4.6f, 15.8f, 10.6f, 9.4f, 16.6f, rust);
                for (int i = 0; i < 4; i++) Cb(l, 6 + i * 1.1f, 5.4f, 16.4f, 6.5f + i * 1.1f, 7, 16.9f, Clutter.TileDark);
                Cb(l, 9.4f, 7.6f, 16.4f, 10, 8.8f, 17.2f, brass);
                DialGauge(l, 15.6f, 11, 14.8f, 1.9f, 40);
                Cb(l, -2.4f, 9, 15, 2.4f, 11.4f, 15.7f, brass); // Fabrikschild
                // Dom, Sicherheitsventil und Rauchrohr
                Turned(l, 12, 8, 16.6f, rivets, (1.2f, 3.8f), (2.2f, 3.2f), (0.9f, 2.4f));
                Disk(l, 12, 8, 20.6f, 21.6f, 0.9f, brass);
                Rod3(l, 11, 21.4f, 8, 15.6f, 21.9f, 8, 0.6f, steel);
                Disk(l, 15.4f, 8, 20.4f, 22, 0.9f, iron);
                Disk(l, -1.4f, 8, 16.2f, 23.6f, 2.3f, iron);
                RimXZ(l, -1.4f, 8, 22.6f, 23.8f, 2.8f, 0.8f, rust);
                TubeRun(l, 0.8f, Clutter.TileCopper, V(4.6f, 17, 5.6f), V(4.6f, 18.6f, 5.6f), V(6, 19.4f, 5.6f), V(9.4f, 19, 6.8f));
                break;
            case "boiler_door":
                At(l, 8, 0.2f, 3.2f, m =>
                {
                    Cb(m, -6.6f, 0, -0.8f, 6.6f, 14, 0, iron);
                    Cb(m, -5.4f, 1.6f, -0.2f, 5.4f, 12.4f, 0.8f, rivets);
                    RimXY(m, 0, 7, 0.4f, 1.3f, 4, 0.8f, rust);
                    for (int i = 0; i < 5; i++) Cb(m, -2.4f + i * 1.1f, 5, 0.6f, -1.8f + i * 1.1f, 9, 1, Clutter.TileDark); // Luftschlitze
                    foreach (float y in new[] { 2.6f, 10 }) { Cb(m, -7, y, -0.6f, -3.6f, y + 1.3f, 1.2f, iron); Disk(m, -6.5f, 0.6f, y - 0.4f, y + 1.7f, 0.7f, iron); }
                    Rod3(m, 4.4f, 6.4f, 1, 4.4f, 9, 1.2f, 0.7f, brass);
                    Cb(m, 3.9f, 5.8f, 0.6f, 6.4f, 6.8f, 1.6f, iron);
                }, rx: -9, rz: 2);
                break;
            case "metal_shelf":
                MetalShelf(l);
                Turned(l, 3.6f, 3.2f, 7.5f, rust, (3, 1.7f), (0.5f, 1.4f)); // Kanister
                CrateBox(l, 6.4f, 7.5f, 1.2f, 10.4f, 10.2f, 5, open: true);
                Reagent(l, 12.8f, 7.5f, 3.2f, 1.3f, 4, Clutter.TileLiquidAmber);
                At(l, 4.6f, 3.6f, 3, m => { RimXY(m, 0, 0, -0.5f, 0.5f, 1.7f, 0.7f, brass); for (int i = 0; i < 8; i++) m.Add(new(-0.35f, 1.6f, -0.45f, 0.35f, 2.1f, 0.45f, Ck(brass), RotZ: i * 45)); }, rx: -14); // Zahnrad
                RollAlongX(l, 7.4f, 13.4f, 2.6f, 2.6f, 0.75f, Clutter.TileCopper);
                RollAlongX(l, 8, 13.8f, 2.6f, 4.3f, 0.75f, rust);
                RollAlongX(l, 7.6f, 13, 3.9f, 3.4f, 0.75f, steel);
                Ct(l, 9, 13.1f, 1.4f, 14, 14.4f, 5, Clutter.TileOak, ry: 5, grain: 0);
                break;
            case "metal_shelf_broken":
            {
                var shelf = new List<ModelBox>();
                MetalShelf(shelf);
                shelf.RemoveAll(b => b.Y0 > 12 && b.X1 - b.X0 > 10); // der oberste Boden ist heruntergefallen
                for (int i = 0; i < shelf.Count; i++) if (shelf[i] is { RotX: 0, RotY: 0, RotZ: 0 } b && b.Y1 > 15 && b.X0 > 8) shelf[i] = b with { Y1 = 10.4f, RotZ = 5, Ox = b.X0, Oy = 0, Oz = b.Z0 };
                l.AddRange(Tipped(shelf, 0, 0, 0, 0, 0, 0, 0, 0, 1));
                for (int i = 0; i < l.Count; i++) if (l[i].Y1 > 15) l[i] = l[i] with { Y1 = 13 - i % 3 };
                At(l, 8.4f, 2.5f, 7, m => { Cb(m, -7, 0, -2.4f, 6.6f, 0.5f, 2.6f, steel); Cb(m, -7, -0.4f, 2.1f, 6.6f, 0.5f, 2.7f, steel); }, rx: 9, rz: 17, ry: -6);
                Turned(l, 4, 4, 0, rust, (2.6f, 1.6f));
                Ct(l, 9.8f, 7.5f, 2.2f, 13, 8.6f, 5.4f, rust, ry: 24);
                break;
            }
            case "metal_chair": At(l, 8, 0, 8, MetalChair); break;
            case "metal_chair_broken":
                At(l, 8.4f, 4.5f, 8.6f, m => At(m, 0, -6.4f, 0, MetalChair), rz: 90, ry: 24, scale: 0.86f);
                break;
            case "metal_table":
                Cb(l, 0.2f, 12.6f, 2, 15.8f, 13.4f, 14, steel);
                Cb(l, 0.6f, 11.4f, 2.4f, 15.4f, 12.7f, 3.2f, iron);
                Cb(l, 0.6f, 11.4f, 12.8f, 15.4f, 12.7f, 13.6f, iron);
                foreach (float x in new[] { 1f, 14f }) foreach (float z in new[] { 2.8f, 12.2f }) { Cb(l, x, 0.4f, z, x + 1, 12.6f, z + 1, iron); Disk(l, x + 0.5f, z + 0.5f, 0, 0.6f, 0.9f, Clutter.TileDark); }
                foreach (float x in new[] { 1.2f, 14.2f }) Cb(l, x, 3, 3.6f, x + 0.6f, 3.7f, 12.4f, iron);
                Cb(l, 1.6f, 3.1f, 7.6f, 14.4f, 3.6f, 8.4f, iron);
                Cb(l, 9.6f, 9.2f, 4, 14.2f, 11.6f, 13.2f, iron); // Schublade
                Cb(l, 10.8f, 10.2f, 13.1f, 13, 10.8f, 13.9f, brass);
                Ct(l, 2, 13.4f, 4, 8, 13.75f, 9, Clutter.TilePlan, ry: 12);
                Disk(l, 11.6f, 6, 13.3f, 15.2f, 1, Clutter.TileCream);
                Rod3(l, 9, 13.7f, 10.4f, 13.6f, 13.7f, 11.2f, 0.5f, steel);
                break;
            default: return false;
        }
        return true;
    }
}
