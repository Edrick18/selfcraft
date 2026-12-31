using System.Numerics;
using Selfcraft.Core.Gen;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Weiterer Zierat (Clutter.Finds.cs): Gerippe, Walknochen, Bootswracks und Strandgut. Gebaut wie in Models.Clutter.cs bei Blickrichtung 0, vorn ist +Z, hinten
/// die Wand. Wal und Boot liegen längs X, Schädel und Bug bei +X; ihre Teile passen Zelle an Zelle aneinander. Gelehrtes und Technik stehen in
/// Models.Finds.Lab.cs, Wohnen und Händlerauslagen in Models.Finds.House.cs.
/// </summary>
public static partial class Models
{
    private static void FindShape(List<ModelBox> l, string key, bool lit)
    {
        if (!BoneShape(l, key) && !ShoreShape(l, key) && !LabShape(l, key) && !MachineShape(l, key, lit) && !HouseShape(l, key) && !WareShape(l, key, lit) && !DepthShape(l, key, lit))
            throw new InvalidOperationException($"kein Modell für den Zierat {key}");
    }

    /// <summary>Bilder, die ganz auf ihre Fläche gehören: Zifferblatt, Karte, Plan, Teppich, Schildchen.</summary>
    private static readonly int[] Pictures = [Ck(Clutter.TileDial), Ck(Clutter.TileChart), Ck(Clutter.TilePlan), Ck(Clutter.TileRugRed), Ck(Clutter.TileRugBlue), Ck(Clutter.TileLabel)];

    /// <summary>Passt solche Bilder in die flachen Kästen ein, auf denen sie liegen; sonst zeigte jedes nur einen zufälligen Ausschnitt.</summary>
    private static List<ModelBox> Fitted(List<ModelBox> list)
    {
        for (int i = 0; i < list.Count; i++)
        {
            var b = list[i];
            if (!Pictures.Contains(b.Tile)) continue;
            float dx = b.X1 - b.X0, dy = b.Y1 - b.Y0, dz = b.Z1 - b.Z0;
            int thin = dy <= dx && dy <= dz ? 1 : dz <= dx ? 2 : 0;
            float wide = thin == 0 ? dz : dx, high = thin == 1 ? dz : dy, flat = thin == 0 ? dx : thin == 1 ? dy : dz;
            if (flat > 0.4f * System.Math.Min(wide, high)) continue; // eine Rolle
            float zoom = 16 / System.Math.Max(wide, high);
            float u = thin == 0 ? (b.Z0 + b.Z1) / 32 : (b.X0 + b.X1) / 32, v = thin == 1 ? (b.Z0 + b.Z1) / 32 : 1 - (b.Y0 + b.Y1) / 32;
            list[i] = b with { Grain = -1, Zoom = zoom, Du = 0.5f - u * zoom, Dv = 0.5f - v * zoom };
        }
        return list;
    }

    // ---------------- Bausteine ----------------

    /// <summary>Eine Gruppe, um den Ursprung gebaut, gedreht und an ihre Stelle gesetzt.</summary>
    private static void At(List<ModelBox> l, float x, float y, float z, Action<List<ModelBox>> build, float rx = 0, float ry = 0, float rz = 0, float scale = 1)
    {
        var part = new List<ModelBox>();
        build(part);
        if (scale != 1)
            for (int i = 0; i < part.Count; i++)
            {
                var b = part[i];
                part[i] = b with { X0 = b.X0 * scale, Y0 = b.Y0 * scale, Z0 = b.Z0 * scale, X1 = b.X1 * scale, Y1 = b.Y1 * scale, Z1 = b.Z1 * scale, Ox = b.Ox * scale, Oy = b.Oy * scale, Oz = b.Oz * scale };
            }
        l.AddRange(Tipped(part, rx, ry, rz, 0, 0, 0, x, y, z));
    }

    /// <summary>Brett von a nach b: <paramref name="normal"/> steht senkrecht auf der breiten Seite, <paramref name="width"/> liegt quer.</summary>
    private static void Slat(List<ModelBox> l, Vector3 a, Vector3 b, Vector3 normal, float width, float thick, int tile, int grain = 0)
    {
        var ex = Vector3.Normalize(b - a);
        var ey = Vector3.Normalize(normal - Vector3.Dot(normal, ex) * ex);
        var ez = Vector3.Cross(ex, ey);
        const float deg = 180 / MathF.PI;
        float turn = MathF.Asin(System.Math.Clamp(-ex.Z, -1, 1)) * deg, rx, rz;
        if (MathF.Abs(ex.Z) > 0.99999f) (rx, rz) = (MathF.Atan2(-ez.Y, ey.Y) * deg, 0);
        else (rx, rz) = (MathF.Atan2(ey.Z, ez.Z) * deg, MathF.Atan2(ex.Y, ex.X) * deg);
        l.Add(new(a.X, a.Y - thick / 2, a.Z - width / 2, a.X + (b - a).Length(), a.Y + thick / 2, a.Z + width / 2, Ck(tile), RotX: rx, RotY: turn, RotZ: rz, Ox: a.X, Oy: a.Y, Oz: a.Z, Grain: grain));
    }

    /// <summary>Gebogener Stab durch die Punkte, vom ersten zum letzten dünner werdend.</summary>
    private static void Bow(List<ModelBox> l, int tile, float thick, float thin, params Vector3[] points)
    {
        for (int i = 0; i + 1 < points.Length; i++)
        {
            float t = thick + (thin - thick) * i / System.Math.Max(1, points.Length - 2);
            var (a, b) = (points[i], points[i + 1]);
            var on = Vector3.Normalize(b - a) * t * 0.22f; // ein wenig über das Gelenk hinaus, sonst klafft außen eine Kerbe
            Rod3(l, a.X - on.X, a.Y - on.Y, a.Z - on.Z, b.X + on.X, b.Y + on.Y, b.Z + on.Z, t, tile);
        }
    }

    private static Vector3 V(float x, float y, float z) => new(x, y, z);

    /// <summary>Gewürfelter Wert 0 bis 1, für kleine Unregelmäßigkeiten.</summary>
    private static float Dice(int seed, int i) => (float)Hashing.Unit(seed, i, 0, 77);

    /// <summary>Liegender runder Körper längs X.</summary>
    private static void RollAlongX(List<ModelBox> l, float x0, float x1, float cy, float cz, float r, int tile, int end = -1) => SteamRound(l, 0, x0, x1, cy, cz, r, Ck(tile), end < 0 ? -1 : Ck(end));

    /// <summary>Runder Körper längs Z.</summary>
    private static void RollAlongZ(List<ModelBox> l, float cx, float cy, float z0, float z1, float r, int tile, int end = -1) => SteamRound(l, 2, z0, z1, cx, cy, r, Ck(tile), end < 0 ? -1 : Ck(end));

    // ---------------- Knochen ----------------

    /// <summary>Röhrenknochen von a nach b mit verdickten Gelenkenden.</summary>
    private static void LongBone(List<ModelBox> l, Vector3 a, Vector3 b, float t, int tile = Clutter.TileBone)
    {
        var d = Vector3.Normalize(b - a);
        Rod3(l, a.X, a.Y, a.Z, b.X, b.Y, b.Z, t, tile);
        foreach (var (at, way) in new[] { (a, -1f), (b, 1f) })
        {
            var from = at - d * way * t * 0.7f;
            var to = at + d * way * t * 0.35f;
            Rod3(l, from.X, from.Y, from.Z, to.X, to.Y, to.Z, t * 1.7f, tile);
        }
    }

    /// <summary>Tierschädel, am Ursprung auf dem Unterkiefer liegend, Schnauze nach +X; <paramref name="horn"/> 0 keine, 1 Hörner, 2 Geweihstangen.</summary>
    private static void BeastSkull(List<ModelBox> l, int horn, bool tusks = false)
    {
        const int b = Clutter.TileBone, d = Clutter.TileDark;
        Cb(l, -1.7f, 1, -1.25f, 0.6f, 2.9f, 1.25f, b);
        Cb(l, -1.3f, 2.9f, -0.95f, 0.4f, 3.4f, 0.95f, b);
        Cb(l, -2.1f, 1.3f, -0.8f, -1.7f, 2.5f, 0.8f, b); // Hinterkopf
        Cb(l, 0.6f, 1, -0.95f, 2, 2.5f, 0.95f, b);
        Cb(l, 2, 1, -0.7f, 3.5f, 2.05f, 0.7f, b);
        Cb(l, 3.5f, 1, -0.5f, 4.1f, 1.7f, 0.5f, b);
        Cb(l, 3.45f, 1.7f, -0.35f, 3.95f, 2.1f, 0.35f, d); // Nasenloch
        foreach (float s in new[] { -1f, 1f })
        {
            Cb(l, 0, 1.75f, s * 1.3f - 0.18f, 0.95f, 2.65f, s * 1.3f + 0.18f, d); // Augenhöhle
            Rod3(l, -1.3f, 1.45f, s * 1.45f, 1.5f, 1.4f, s * 1.1f, 0.5f, b); // Jochbein
            Bow(l, b, 0.65f, 0.45f, V(-1, 1.4f, s * 0.95f), V(-0.7f, 0.35f, s * 0.95f), V(1.4f, 0.32f, s * 0.75f), V(3.7f, 0.35f, s * 0.3f)); // Unterkiefer
            for (int i = 0; i < 5; i++) Cb(l, 0.9f + i * 0.5f, 0.6f, s * (0.78f - i * 0.05f) - 0.14f, 1.2f + i * 0.5f, 1.05f, s * (0.78f - i * 0.05f) + 0.14f, Clutter.TileWhaleBone);
            if (tusks) Bow(l, Clutter.TileWhaleBone, 0.6f, 0.3f, V(3, 0.7f, s * 0.7f), V(3.5f, 1, s * 1.5f), V(3.6f, 2, s * 1.8f), V(3.3f, 2.8f, s * 1.7f));
            if (horn == 1) Bow(l, d, 1, 0.45f, V(-0.9f, 3, s), V(-1.2f, 3.7f, s * 2.2f), V(-0.8f, 4.4f, s * 3.4f), V(0.2f, 5.4f, s * 3.9f), V(1, 6.2f, s * 3.6f));
            if (horn == 2)
            {
                Bow(l, b, 0.6f, 0.4f, V(-0.9f, 3, s * 0.7f), V(-1.6f, 4.4f, s * 1.5f), V(-1.4f, 6, s * 2.6f), V(-0.4f, 7.4f, s * 3));
                Rod3(l, -1.6f, 4.4f, s * 1.5f, -0.1f, 5.4f, s * 1.3f, 0.4f, b);
                Rod3(l, -1.4f, 6, s * 2.6f, 0, 6.6f, s * 2, 0.35f, b);
            }
        }
    }

    /// <summary>
    /// Tiergerippe auf dem Bauch, um den Ursprung, Kopf nach +X: Wirbelsäule mit Dornen, Rippenkorb bis zum Boden, Becken, ausgestreckte Läufe und Schwanz.
    /// </summary>
    private static void Beast(List<ModelBox> l, int seed, float half, float high, float wide, int ribs, float t, float leg, float skull, int horn, bool tusks = false)
    {
        const int b = Clutter.TileBone;
        float SpineY(float x) => high * (0.78f + 0.22f * MathF.Cos(x / half * 1.5f));
        int joints = (int)(half * 2 / (t * 1.5f));
        for (int i = 0; i < joints; i++)
        {
            float x = -half + (i + 0.5f) * 2 * half / joints, y = SpineY(x), s = half / joints * 0.8f;
            Cb(l, x - s, y - t * 0.6f, -t * 0.55f, x + s, y + t * 0.4f, t * 0.55f, b);
            Ct(l, x - s * 0.5f, y + t * 0.3f, -t * 0.18f, x + s * 0.4f, y + t * 1.35f, t * 0.18f, b, rz: 14); // Dornfortsatz
        }
        for (int i = 0; i < ribs; i++)
        {
            float x = -half * 0.3f + i * half * 1.15f / (ribs - 1), y = SpineY(x), swell = wide * (0.72f + 0.28f * MathF.Sin((i + 0.6f) / ribs * MathF.PI));
            foreach (float s in new[] { -1f, 1f })
            {
                bool snapped = Dice(seed, i * 2 + (s > 0 ? 1 : 0)) < 0.2f;
                var p1 = V(x - t * 0.3f, y, s * swell * 0.55f);
                var p2 = V(x - t * 0.7f, y * 0.62f, s * swell);
                if (snapped) Bow(l, b, t * 0.6f, t * 0.5f, V(x, y - t * 0.1f, s * t * 0.3f), p1, p2);
                else Bow(l, b, t * 0.6f, t * 0.42f, V(x, y - t * 0.1f, s * t * 0.3f), p1, p2, V(x - t * 0.6f, t * 0.25f, s * swell * 0.78f));
            }
        }
        // Hals, Schwanz, Becken
        float ny = SpineY(half);
        var neck = V(half + skull * 1.6f, skull * 0.55f + 0.6f, 0.6f * t);
        Bow(l, b, t, t * 0.9f, V(half, ny, 0), V(half + skull * 0.8f, ny * 0.8f, 0), neck);
        At(l, half + skull * 2.6f, 0, 0.8f * t, m => BeastSkull(m, horn, tusks), ry: -14 + Dice(seed, 90) * 30, scale: skull * 0.53f);
        Bow(l, b, t * 0.7f, t * 0.3f, V(-half, SpineY(half), 0), V(-half - t * 1.6f, high * 0.45f, 0.4f * t), V(-half - t * 2.8f, 0.3f, 1.2f * t), V(-half - t * 3.6f, 0.25f, 2.4f * t));
        foreach (float s in new[] { -1f, 1f })
        {
            Ct(l, -half - t * 0.6f, SpineY(half) - t * 1.6f, s * t * 1.1f - t * 0.3f, -half + t * 1.6f, SpineY(half) + t * 0.5f, s * t * 1.1f + t * 0.3f, b, rx: s * 24, rz: 12);
            float splay = s * (wide * 0.6f + leg * 0.35f), fore = Dice(seed, 50 + (int)s) * leg * 0.3f;
            // Hinterlauf nach vorn geknickt, Vorderlauf nach hinten
            LongBone(l, V(-half + t * 0.5f, high * 0.5f, s * t * 1.7f), V(-half + leg * 0.55f, 0.75f * t, splay + s * t), t * 0.75f);
            LongBone(l, V(-half + leg * 0.55f, 0.6f * t, splay + s * t * 1.1f), V(-half - leg * 0.3f + fore, 0.55f * t, splay + s * leg * 0.2f + s * t), t * 0.6f);
            LongBone(l, V(half * 0.8f, high * 0.45f, s * wide * 0.7f), V(half * 0.8f + leg * 0.2f, 0.7f * t, splay + s * t * 1.3f), t * 0.7f);
            LongBone(l, V(half * 0.8f + leg * 0.2f, 0.55f * t, splay + s * t * 1.4f), V(half * 0.8f + leg * 0.95f, 0.5f * t, splay + s * t * 0.6f), t * 0.55f);
            Ct(l, half * 0.45f, high * 0.55f, s * wide * 0.86f - t * 0.2f, half * 0.45f + t * 2.4f, high * 0.55f + t * 2.6f, s * wide * 0.86f + t * 0.2f, b, rx: s * 26, rz: -24); // Schulterblatt
        }
    }

    /// <summary>Menschlicher Schädel um den Ursprung, Gesicht nach +Z, auf dem Kinn stehend; 3 breit, 4 hoch.</summary>
    private static void ManSkull(List<ModelBox> l)
    {
        const int b = Clutter.TileBone, d = Clutter.TileDark;
        Cb(l, -1.5f, 1.5f, -1.9f, 1.5f, 3.6f, 1, b);
        Cb(l, -1.15f, 3.6f, -1.5f, 1.15f, 4.15f, 0.6f, b);
        Cb(l, -1.2f, 1.7f, -2.25f, 1.2f, 3.2f, -1.9f, b);
        Cb(l, -1.75f, 1.9f, -1.4f, 1.75f, 3.1f, 0.3f, b);
        Cb(l, -1.3f, 2.75f, 1, 1.3f, 3.35f, 1.35f, b); // Stirnwulst
        Cb(l, -0.22f, 1.6f, 1, 0.22f, 2.8f, 1.3f, b); // Nasenbein
        foreach (float s in new[] { -1f, 1f })
        {
            Cb(l, s * 0.72f - 0.45f, 1.95f, 0.9f, s * 0.72f + 0.45f, 2.75f, 1.12f, d);
            Cb(l, s * 1.22f - 0.22f, 1.45f, 0.5f, s * 1.22f + 0.22f, 1.95f, 1.25f, b); // Wange
            Cb(l, s * 1.25f - 0.18f, 0.3f, -0.5f, s * 1.25f + 0.18f, 1.7f, 0.25f, b); // Kieferast
        }
        Cb(l, -0.3f, 1.45f, 0.98f, 0.3f, 1.95f, 1.16f, d); // Nasenloch
        Cb(l, -0.95f, 1.05f, 0.3f, 0.95f, 1.5f, 1.22f, Clutter.TileWhaleBone); // obere Zähne
        Cb(l, -0.9f, 0.5f, 0.35f, 0.9f, 0.92f, 1.18f, Clutter.TileWhaleBone);
        Cb(l, -1.3f, 0, 0.1f, 1.3f, 0.62f, 1.08f, b);
    }

    /// <summary>
    /// Brustkorb eines Menschen: Wirbelsäule vom Ursprung aus 6,4 nach +Y, Brust nach +Z, mit Rippenbögen, Brustbein und Schlüsselbeinen.
    /// </summary>
    private static void ManTorso(List<ModelBox> l, int seed)
    {
        const int b = Clutter.TileBone;
        for (int i = 0; i < 10; i++)
        {
            float y = i * 0.72f, z = -0.25f * MathF.Sin(i / 9f * MathF.PI * 2);
            Cb(l, -0.45f, y, z - 0.4f, 0.45f, y + 0.55f, z + 0.4f, b);
            Cb(l, -0.14f, y + 0.05f, z - 0.85f, 0.14f, y + 0.4f, z - 0.35f, b);
        }
        for (int i = 0; i < 6; i++)
        {
            float y = 6 - i * 0.72f, w = 1.35f + MathF.Min(i, 4) * 0.24f, deep = 1.5f + MathF.Min(i, 4) * 0.17f;
            foreach (float s in new[] { -1f, 1f })
            {
                bool snapped = i > 1 && Dice(seed, i * 2 + (s > 0 ? 1 : 0)) < 0.18f;
                var a = V(s * 0.3f, y, -0.3f);
                var c = V(s * w * 0.85f, y - 0.1f, -0.1f);
                var e = V(s * w, y - 0.45f, deep * 0.6f);
                if (snapped) Bow(l, b, 0.38f, 0.34f, a, c, e);
                else Bow(l, b, 0.38f, 0.32f, a, c, e, V(s * (i < 4 ? 0.35f : 0.8f), y - 0.85f, deep + 0.35f));
            }
        }
        Cb(l, -0.35f, 2.9f, 1.75f, 0.35f, 5.5f, 2.15f, b); // Brustbein
        foreach (float s in new[] { -1f, 1f })
        {
            Rod3(l, s * 0.2f, 5.9f, 1.4f, s * 2.2f, 6.4f, 0.3f, 0.36f, b); // Schlüsselbein
            Ct(l, s * 1.35f - 0.55f, 4.4f, -0.75f, s * 1.35f + 0.55f, 6.1f, -0.45f, b, rz: s * 10); // Schulterblatt
        }
    }

    private static void ManPelvis(List<ModelBox> l)
    {
        const int b = Clutter.TileBone;
        Cb(l, -0.6f, 0, -0.6f, 0.6f, 1.5f, 0.1f, b); // Kreuzbein
        foreach (float s in new[] { -1f, 1f })
        {
            Ct(l, s * 1.25f - 0.75f, 0.3f, -0.45f, s * 1.25f + 0.75f, 1.9f, 0.05f, b, ry: s * -24, rz: s * -12);
            Ct(l, s * 0.9f - 0.65f, -0.55f, 0.1f, s * 0.9f + 0.65f, 0.15f, 0.75f, b, rz: s * 16);
            Cb(l, s * 1.55f - 0.4f, -0.3f, -0.35f, s * 1.55f + 0.4f, 0.5f, 0.35f, b);
        }
    }

    /// <summary>Hand oder Fuß: Mittelstück und fünf Strahlen, vom Ursprung nach +X.</summary>
    private static void ManHand(List<ModelBox> l, float len)
    {
        Cb(l, -0.2f, 0, -0.55f, len * 0.35f, 0.35f, 0.55f, Clutter.TileBone);
        for (int i = 0; i < 5; i++)
        {
            float z = -0.7f + i * 0.35f;
            Rod3(l, len * 0.3f, 0.18f, z * 0.8f, len * (i == 0 ? 0.7f : 1 - MathF.Abs(i - 2.4f) * 0.06f), 0.14f, z * 1.35f, 0.24f, Clutter.TileBone);
        }
    }

    /// <summary>Mensch auf dem Rücken, um den Ursprung: Scheitel bei −11, Füße bei +12 längs X.</summary>
    private static void LyingMan(List<ModelBox> l, int seed)
    {
        At(l, -7.7f, 2.2f, 0.2f, ManSkull, rx: -76, ry: 90, scale: 0.92f); // blickt schräg nach oben
        At(l, -0.4f, 0.75f, 0, m => ManTorso(m, seed), rx: -90, ry: 90);
        At(l, 1.3f, 0.75f, 0, ManPelvis, rx: -90, ry: 90);
        LongBone(l, V(1.4f, 0.8f, -1.7f), V(6.2f, 0.65f, -2.3f), 0.62f);
        LongBone(l, V(6.8f, 0.6f, -2.35f), V(11, 0.45f, -2), 0.5f);
        Rod3(l, 6.9f, 0.4f, -2.9f, 10.9f, 0.35f, -2.6f, 0.32f, Clutter.TileBone);
        LongBone(l, V(1.4f, 0.8f, 1.7f), V(5.8f, 1.9f, 3), 0.62f); // das andere Knie ist zur Seite gefallen
        LongBone(l, V(6.3f, 1.7f, 3), V(9.6f, 0.45f, 0.9f), 0.5f);
        Rod3(l, 6.4f, 1.2f, 3.4f, 9.8f, 0.3f, 1.4f, 0.32f, Clutter.TileBone);
        At(l, 11.4f, 0, -2, m => ManHand(m, 2), ry: 18);
        At(l, 10, 0, 0.8f, m => ManHand(m, 2), ry: -26);
        LongBone(l, V(-6.4f, 0.9f, -2.5f), V(-3, 0.5f, -3.9f), 0.5f);
        LongBone(l, V(-2.6f, 0.45f, -3.9f), V(0.5f, 0.4f, -3.4f), 0.4f);
        At(l, 1, 0, -3.3f, m => ManHand(m, 1.8f), ry: -12);
        LongBone(l, V(-6.4f, 0.9f, 2.5f), V(-3.4f, 0.6f, 3.6f), 0.5f);
        LongBone(l, V(-3.1f, 0.9f, 3.5f), V(-1.6f, 2.9f, 0.9f), 0.4f); // Unterarm über dem Leib
        At(l, -1.5f, 2.9f, 0.7f, m => ManHand(m, 1.7f), ry: 70);
    }

    private static bool BoneShape(List<ModelBox> l, string key)
    {
        const int b = Clutter.TileBone;
        switch (key)
        {
            case "carcass_tiny": // Maus oder Eidechse
                At(l, 7.6f, 0, 8, m => Beast(m, 11, 2.1f, 1.5f, 1, 6, 0.42f, 2.1f, 1.1f, 0), ry: 18);
                break;
            case "carcass_small": // Hase, Fuchs
                At(l, 6.8f, 0, 8, m => Beast(m, 12, 3.3f, 2.6f, 1.6f, 7, 0.58f, 3.4f, 1.55f, 0), ry: -14);
                break;
            case "carcass_medium": // Schaf, Wildschwein
                At(l, 5.1f, 0, 8, m => Beast(m, 13, 4.2f, 4.4f, 2.5f, 8, 0.8f, 4.4f, 2, 0, tusks: true), ry: 9, scale: 0.87f);
                break;
            case "carcass_large": // Rind
                At(l, 5.4f, 0, 8, m => Beast(m, 14, 6.6f, 7.2f, 4.1f, 9, 1.15f, 6.4f, 2.9f, 1), ry: 5);
                break;
            case "fishbones":
                for (int i = 0; i < 11; i++)
                {
                    float x = 3.4f + i * 0.78f, w = 2.1f * MathF.Sin((i + 1.6f) / 12.4f * MathF.PI);
                    Cb(l, x - 0.26f, 0.2f, 7.7f, x + 0.3f, 0.8f, 8.3f, b);
                    foreach (float s in new[] { -1f, 1f })
                        if (Dice(17, i * 2 + (int)s) > 0.12f) Bow(l, b, 0.26f, 0.22f, V(x, 0.45f, 8 + s * 0.3f), V(x - 0.5f, 0.55f, 8 + s * w * 0.6f), V(x - 1, 0.2f, 8 + s * w));
                }
                // Kopf: Kiemendeckel, Auge, offenes Maul
                Cb(l, 11.8f, 0.1f, 6.7f, 13, 1.3f, 9.3f, b);
                Cb(l, 13, 0.2f, 7, 13.9f, 1.15f, 9, b);
                Ct(l, 13.7f, 0.1f, 6.9f, 15.1f, 0.6f, 7.6f, b, ry: -14);
                Ct(l, 13.7f, 0.15f, 8.3f, 15, 0.65f, 9, b, ry: 16);
                Cb(l, 12.6f, 1, 7.6f, 13.3f, 1.45f, 8.4f, Clutter.TileDark);
                foreach (float s in new[] { -1f, 0.2f, 1.2f }) Rod3(l, 3.2f, 0.4f, 8, 1.2f, 0.3f, 8 + s * 2, 0.34f, b); // Schwanzflosse
                break;
            case "ribcage":
            case "ribcage_broken":
            {
                bool broken = key == "ribcage_broken";
                for (int i = 0; i < 8; i++)
                {
                    float x = 2.2f + i * 1.62f, y = 7.6f - MathF.Abs(i - 3.4f) * 0.28f;
                    Cb(l, x - 0.62f, y - 0.8f, 7.3f, x + 0.62f, y + 0.4f, 8.7f, b);
                    Ct(l, x - 0.4f, y + 0.3f, 7.75f, x + 0.2f, y + 1.7f, 8.25f, b, rz: 16);
                    float w = 4.2f + 1.5f * MathF.Sin((i + 0.7f) / 8 * MathF.PI);
                    foreach (float s in new[] { -1f, 1f })
                    {
                        var p = new[] { V(x, y - 0.2f, 8 + s * 0.5f), V(x - 0.3f, y - 0.1f, 8 + s * w * 0.6f), V(x - 0.7f, y * 0.68f, 8 + s * w), V(x - 0.8f, y * 0.3f, 8 + s * w * 0.95f), V(x - 0.4f, 0.4f, 8 + s * w * 0.66f) };
                        int keep = !broken ? 5 : s > 0 ? (int)(1 + Dice(31, i) * 3.4f) : i is 2 or 5 ? 3 : 5;
                        if (keep > 1) Bow(l, b, 0.85f, 0.55f, p[..keep]);
                    }
                }
                if (broken)
                {
                    foreach (var (x, z, turn) in new[] { (4.4f, 13f, 20f), (9, 12.4f, -34), (12.6f, 13.2f, 8) })
                        At(l, x, 0, z, m => Bow(m, b, 0.7f, 0.5f, V(-2, 0.35f, 0), V(-0.8f, 0.4f, 0.8f), V(0.8f, 0.4f, 0.8f), V(2, 0.35f, -0.1f)), ry: turn);
                }
                else Cb(l, 3, 0.05f, 7.4f, 11, 0.7f, 8.6f, b); // Brustbein
                break;
            }
            case "skeleton_lying": At(l, 7.6f, 0, 8, m => LyingMan(m, 5), ry: 6); break;
            case "skeleton_sitting":
                At(l, 8, 1.2f, 3.6f, ManPelvis, rx: -14);
                At(l, 8, 2.9f, 3.1f, m => ManTorso(m, 8), rx: -9);
                At(l, 8.3f, 9.6f, 2.7f, ManSkull, rx: 14, ry: 10, rz: -9, scale: 0.92f);
                LongBone(l, V(6.3f, 1.3f, 4), V(5.2f, 5, 8), 0.62f); // ein Knie angezogen
                LongBone(l, V(5.2f, 4.9f, 8.6f), V(5.4f, 0.8f, 10.6f), 0.5f);
                Rod3(l, 4.7f, 4.5f, 8.6f, 4.9f, 0.6f, 10.4f, 0.3f, b);
                At(l, 5.4f, 0, 10.6f, m => ManHand(m, 2.2f), ry: -84);
                LongBone(l, V(9.7f, 1, 4), V(10.6f, 0.8f, 8.8f), 0.62f);
                LongBone(l, V(10.6f, 0.7f, 9.3f), V(11, 0.5f, 13), 0.5f);
                At(l, 11, 0.1f, 13.2f, m => ManHand(m, 1.9f), rz: 62, ry: -90);
                LongBone(l, V(5.7f, 9, 2.8f), V(4, 5.6f, 4), 0.5f);
                LongBone(l, V(4, 5.3f, 4.4f), V(4.7f, 5.5f, 7.6f), 0.4f); // Unterarm auf dem Knie
                At(l, 4.8f, 5.6f, 7.8f, m => ManHand(m, 1.7f), ry: -70, rz: -16);
                LongBone(l, V(10.3f, 9, 2.8f), V(12, 5.2f, 3.2f), 0.5f);
                LongBone(l, V(12, 4.8f, 3.4f), V(12.4f, 0.9f, 4.6f), 0.4f);
                At(l, 12.4f, 0.1f, 4.8f, m => ManHand(m, 1.8f), ry: -40);
                break;
            case "skeleton_curled":
                At(l, 4.6f, 2, 4.6f, ManSkull, rx: 0, ry: 62, rz: 78);
                At(l, 10.2f, 1.9f, 9.2f, m => ManTorso(m, 21), rx: -90, ry: 58, rz: 0);
                At(l, 11.4f, 1.6f, 10.2f, ManPelvis, rx: -80, ry: 58);
                LongBone(l, V(11, 1.4f, 11.2f), V(6.4f, 1.1f, 12), 0.62f);
                LongBone(l, V(6.2f, 0.9f, 12.2f), V(10.2f, 0.5f, 13.4f), 0.5f);
                LongBone(l, V(11.6f, 0.7f, 9.8f), V(7, 0.6f, 10.8f), 0.62f);
                LongBone(l, V(6.8f, 0.5f, 11), V(11.2f, 0.45f, 12.4f), 0.5f);
                At(l, 11.4f, 0, 13.4f, m => ManHand(m, 2), ry: -14);
                At(l, 11.8f, 0, 12.2f, m => ManHand(m, 2), ry: 10);
                LongBone(l, V(5.8f, 1, 7.4f), V(3.8f, 0.6f, 10), 0.5f);
                LongBone(l, V(3.7f, 0.5f, 9.8f), V(3, 0.45f, 6.6f), 0.4f);
                At(l, 3, 0, 6.4f, m => ManHand(m, 1.8f), ry: 96);
                break;
            case "skeleton_bed":
            {
                Cb(l, 1.4f, 0, 0.6f, 14.6f, 1.2f, 23, Clutter.TileStraw);
                Cb(l, 2, 1, 1, 14, 1.6f, 22.4f, Clutter.TileStraw);
                for (int i = 0; i < 16; i++) // Halme, die herausstehen
                {
                    bool side = i % 2 == 0;
                    float along = 1.6f + Dice(61, i) * 20, x = side ? 1.6f : 14.4f;
                    Rod3(l, x, 0.4f + Dice(62, i) * 0.8f, along, x + (side ? -1.2f : 1.2f), 0.15f + Dice(63, i) * 0.6f, along + Dice(64, i) * 3 - 1.5f, 0.3f, Clutter.TileStraw);
                }
                At(l, 8, 1.55f, 11.4f, m => LyingMan(m, 33), ry: -90, scale: 0.92f);
                At(l, 8, 1.55f, 1.4f, m => { Cb(m, -3.2f, 0, -0.6f, 3.2f, 0.9f, 3.4f, Clutter.TileCanvas); Cb(m, -2.8f, 0.9f, -0.2f, 2.8f, 1.4f, 0.3f, Clutter.TileCanvas); }); // Kopfpolster
                // Rest einer Decke über den Beinen
                Slat(l, V(4, 3.4f, 14.6f), V(4.1f, 3, 21.4f), V(0, 1, 0), 3.4f, 0.35f, Clutter.TileBrownCloth, -1);
                Slat(l, V(2.2f, 2.4f, 14.8f), V(2.2f, 2, 21.8f), V(-0.8f, 0.6f, 0), 2.6f, 0.3f, Clutter.TileBrownCloth, -1);
                break;
            }
            default: return WhaleShape(l, key);
        }
        return true;
    }

    // ---------------- Wal ----------------

    /// <summary>Ein Walwirbel um den Ursprung, Achse längs X: Körper mit wulstigen Rändern, hoher Dorn und zwei Querfortsätze.</summary>
    private static void WhaleVertebra(List<ModelBox> l, float len, float r, bool wings = true, bool thorn = true)
    {
        const int w = Clutter.TileWhaleBone;
        RollAlongX(l, -len / 2, len / 2, 0, 0, r * 0.86f, w);
        RollAlongX(l, -len / 2, -len * 0.28f, 0, 0, r, w, Clutter.TileBone);
        RollAlongX(l, len * 0.28f, len / 2, 0, 0, r, w, Clutter.TileBone);
        foreach (float s in new[] { -1f, 1f }) Ct(l, -len * 0.3f, r * 0.7f, s * r * 0.4f - 0.3f, len * 0.3f, r * 1.7f, s * r * 0.4f + 0.3f, w, rx: s * -10); // Wirbelbogen
        if (thorn) Ct(l, -len * 0.42f, r * 1.4f, -0.45f, len * 0.22f, r * 2.35f, 0.45f, w, rz: 14);
        if (!wings) return;
        foreach (float s in new[] { -1f, 1f }) Slat(l, V(0, 0.1f * r, s * r * 0.7f), V(-len * 0.1f, -0.35f * r, s * r * 2.1f), V(0, 1, 0), len * 0.5f, 0.7f, w, 0);
    }

    private static bool WhaleShape(List<ModelBox> l, string key)
    {
        const int w = Clutter.TileWhaleBone;
        switch (key)
        {
            case "whale_spine":
                foreach (float x in new[] { 4f, 12f }) At(l, x, 3.4f, 8 + (x > 8 ? 0.25f : -0.2f), m => WhaleVertebra(m, 7, 3.1f), rx: x > 8 ? 5 : -6);
                break;
            case "whale_ribs":
                foreach (float x in new[] { 4f, 12f })
                {
                    At(l, x, 3.2f, 8, m => WhaleVertebra(m, 7, 3, wings: false, thorn: false), rx: x > 8 ? 4 : -5); // auf dem Rücken: der Dorn steckt im Sand
                    foreach (float s in new[] { -1f, 1f })
                    {
                        bool stub = x > 8 && s > 0;
                        var p = new[]
                        {
                            V(x, 3.6f, 8 + s * 2), V(x, 3.4f, 8 + s * 7), V(x - 0.6f, 5.4f, 8 + s * 12), V(x - 1.2f, 10, 8 + s * 15.6f), V(x - 1.6f, 15.4f, 8 + s * 16.6f),
                            V(x - 1.6f, 20.4f, 8 + s * 15), V(x - 1.2f, 24.2f, 8 + s * 12),
                        };
                        Bow(l, w, 1.9f, 1.15f, stub ? p[..5] : p);
                        if (stub) At(l, x + 1, 0.6f, 22, m => Bow(m, w, 1.4f, 1.1f, V(-3.4f, 0, 0.4f), V(0, 0.1f, 1), V(3.4f, 0, 0)), ry: 18); // die Spitze liegt daneben
                    }
                }
                break;
            case "whale_tail":
                for (int i = 0; i < 6; i++)
                {
                    float r = 2.9f - i * 0.42f, x = 13.6f - i * 3.7f + i * i * 0.08f;
                    At(l, x, r + 0.2f, 8 + i * i * 0.12f, m => WhaleVertebra(m, 3.4f - i * 0.18f, r, wings: i < 3), rx: Dice(71, i) * 24 - 12, ry: i * 3);
                }
                break;
            case "whale_vertebra": At(l, 8, 3.5f, 8, m => WhaleVertebra(m, 4.6f, 3.6f), rx: 14, rz: -4, ry: 24); break;
            case "whale_limb":
            {
                RollAlongX(l, -4.4f, -1.4f, 2, 8, 2, w);
                Slat(l, V(-2, 1.7f, 8), V(4, 1.5f, 8), V(0, 1, 0), 3, 2.2f, w);
                Slat(l, V(4.2f, 1.2f, 6.4f), V(10.4f, 1, 5.6f), V(0, 1, 0), 2, 1.5f, w);
                Slat(l, V(4.2f, 1.2f, 9.4f), V(10, 1, 9.8f), V(0, 1, 0), 1.8f, 1.4f, w);
                for (int i = 0; i < 5; i++) Ct(l, 10.6f + i % 2 * 0.9f, 0, 4.4f + i * 1.3f, 12 + i % 2 * 0.9f, 1.1f, 5.5f + i * 1.3f, w, ry: i * 13); // Handwurzel
                float[] turns = [-13, -3, 7, 19];
                int[] joints = [4, 5, 4, 3];
                for (int f = 0; f < 4; f++)
                    At(l, 12.6f, 0.55f, 4.9f + f * 1.6f, m =>
                    {
                        for (int j = 0; j < joints[f]; j++) RollAlongX(m, j * 1.75f + 0.1f, j * 1.75f + 1.5f, -0.05f * j, 0, 0.62f - j * 0.07f, w);
                    }, ry: -turns[f]);
                break;
            }
            case "whale_jaw":
                foreach (float s in new[] { -1f, 1f })
                {
                    Bow(l, w, 3, 1.5f, V(8 + s * 13.4f, 1.2f, 8), V(8 + s * 14.2f, 7, 8), V(8 + s * 13.2f, 14, 7.9f), V(8 + s * 10.4f, 21, 7.8f), V(8 + s * 6, 27, 7.8f), V(8 + s * 0.8f, 30.6f, 7.9f));
                    Ct(l, 8 + s * 13.4f - 2, 0, 6.1f, 8 + s * 13.4f + 2, 2.4f, 9.9f, w, ry: s * 16); // Gelenkkopf
                }
                Cb(l, 6.9f, 29.6f, 6.9f, 9.1f, 31, 8.9f, Clutter.TileRope);
                break;
            case "whale_skull":
            {
                // Hinterhaupt mit Gelenk zur Wirbelsäule, darüber der breite Scheitel
                RollAlongX(l, -12, -8, 5, 8, 2.6f, w);
                Cb(l, -9.4f, 1, 1.6f, -1, 8, 14.4f, w);
                Cb(l, -8.4f, 8, 3, -1.4f, 10.4f, 13, w);
                Cb(l, -7, 10.2f, 5, -2.4f, 11.6f, 11, w);
                foreach (float s in new[] { -1f, 1f })
                {
                    // Schläfe und Augenbogen
                    Ct(l, -8.6f, 2.4f, 8 + s * 9.6f - 3.6f, -2.6f, 7.4f, 8 + s * 9.6f + 3.6f, w, ry: s * 14);
                    Ct(l, -2.4f, 4.6f, 8 + s * 10.4f - 3.4f, 1.8f, 7, 8 + s * 10.4f + 3.4f, w, ry: s * -10);
                    Cb(l, -2.7f, 2.4f, 8 + s * 10 - 1.7f, 0.4f, 4.7f, 8 + s * 10 + 1.7f, Clutter.TileDark);
                    // Unterkiefer: ein langer, weit ausladender Bogen
                    Bow(l, w, 2.5f, 1.5f, V(-7, 2.6f, 8 + s * 12.4f), V(0, 1.5f, 8 + s * 14), V(8, 1.3f, 8 + s * 13.2f), V(17, 1.2f, 8 + s * 10.2f), V(25, 1.1f, 8 + s * 6), V(31, 1, 8 + s * 1.4f));
                    // Oberkiefer in vier Stufen, zur Spitze schmal und nach unten gebogen
                    Bow(l, w, 3, 1.5f, V(-1, 7, 8 + s * 4.6f), V(7, 7.6f, 8 + s * 4), V(15, 6.8f, 8 + s * 3), V(22, 5, 8 + s * 2.1f), V(29.6f, 2.6f, 8 + s * 0.9f));
                    Slat(l, V(-1, 5.6f, 8 + s * 7.4f), V(12, 5.2f, 8 + s * 4.6f), V(0, 1, 0), 3, 1.2f, w);
                }
                Slat(l, V(-2, 8.2f, 8), V(8, 8.8f, 8), V(0, 1, 0), 6.4f, 1.6f, w);
                Slat(l, V(7.6f, 8.8f, 8), V(16, 7.8f, 8), V(0, 1, 0), 4.6f, 1.3f, w);
                Slat(l, V(15.6f, 7.8f, 8), V(23, 5.8f, 8), V(0, 1, 0), 3.2f, 1.1f, w);
                Slat(l, V(22.6f, 5.9f, 8), V(30, 3, 8), V(0, 1, 0), 2, 1, w);
                Cb(l, 0.4f, 9.2f, 6.8f, 3.4f, 9.9f, 7.6f, Clutter.TileDark); // Blaslöcher
                Cb(l, 0.4f, 9.2f, 8.4f, 3.4f, 9.9f, 9.2f, Clutter.TileDark);
                break;
            }
            default: return false;
        }
        return true;
    }

    // ---------------- Boot ----------------

    /// <summary>Querschnitt des Boots bei x (0 bis 48, Heck bei 0): halbe Breite, Bordhöhe und Kielhöhe.</summary>
    private static (float Beam, float Sheer, float Keel) HullAt(float x)
    {
        float bow = System.Math.Clamp((x - 32) / 18f, 0, 1), stern = System.Math.Clamp((16 - x) / 17f, 0, 1);
        float beam = 6.6f * MathF.Sqrt(System.Math.Max(0, 1 - MathF.Pow(bow, 1.9f))) * (1 - 0.42f * stern * stern);
        return (beam, 8.6f + bow * bow * 2.4f + stern * stern * 1.4f, 0.5f + bow * bow * bow * 4.4f + stern * stern * 0.8f);
    }

    /// <summary>Punkt der Bordwand: k von 0 (Kiel) bis 4 (Bordrand).</summary>
    private static Vector3 HullPoint(float x, int k, float side)
    {
        var (beam, sheer, keel) = HullAt(x);
        (float Out, float Up) = k switch { 0 => (0.06f, 0), 1 => (0.5f, 0.1f), 2 => (0.8f, 0.36f), 3 => (0.95f, 0.68f), _ => (1f, 1f) };
        return V(x, keel + (sheer - keel) * Up, 8 + side * (beam * Out + 0.15f));
    }

    /// <summary>Ein Drittel des Wracks; <paramref name="from"/> 0 Heck, 16 Mitte, 32 Bug. Klinkerplanken, wo sie noch da sind, dahinter die Spanten.</summary>
    private static void HullPart(List<ModelBox> l, float from, float to, int seed)
    {
        float step = 16f / 3;
        for (float a = from; a < to - 0.5f; a += step)
        {
            float b = System.Math.Min(a + step, to);
            int cell = (int)(a * 3);
            foreach (float s in new[] { -1f, 1f })
                for (int k = 0; k < 4; k++)
                {
                    float gone = s > 0 ? k switch { 3 => 0.66f, 2 => 0.36f, _ => 0.06f } : k == 3 ? 0.16f : 0.05f; // die eine Seite ist stärker zerschlagen
                    if (Dice(seed, cell + k * 211 + (s > 0 ? 7 : 0)) < gone) continue;
                    Vector3 a0 = HullPoint(a, k, s), a1 = HullPoint(a, k + 1, s), b0 = HullPoint(b, k, s), b1 = HullPoint(b, k + 1, s);
                    var (p, q) = ((a0 + a1) / 2, (b0 + b1) / 2);
                    float width = System.Math.Max((a1 - a0).Length(), (b1 - b0).Length()) + 0.7f;
                    if (width < 0.9f || (q - p).Length() < 0.5f) continue;
                    var normal = Vector3.Cross(q - p, a1 - a0) * s;
                    if (normal.LengthSquared() < 0.001f) continue;
                    normal = Vector3.Normalize(normal);
                    var lap = normal * (k * 0.12f); // jede Planke liegt über der darunter
                    var on = Vector3.Normalize(q - p) * (0.08f + k * 0.19f); // die Enden nicht alle in einer Ebene, sie flimmerten
                    int tile = k == 3 ? Clutter.TileHullPaint : k == 0 ? Clutter.TileTarWood : Clutter.TileGreyWood; // unten geteert, oben ein bemalter Gang
                    Slat(l, p + lap - on, q + lap + on, normal, width, 0.65f, tile);
                }
        }
        for (float x = from + step / 2; x < to; x += step)
            foreach (float s in new[] { -1f, 1f })
            {
                if (HullAt(x).Beam < 1.6f) continue;
                var inside = V(0, 0.5f, -s * 0.7f);
                Bow(l, Clutter.TileGreyWood, 1.1f, 0.85f, HullPoint(x, 0, s) + inside, HullPoint(x, 1, s) + inside, HullPoint(x, 2, s) + inside, HullPoint(x, 3, s) + inside, HullPoint(x, 4, s) + inside);
            }
        // Kiel und Bordleiste der heilen Seite
        for (float a = from; a < to - 0.5f; a += step)
        {
            float b = System.Math.Min(a + step, to);
            Rod3(l, a, HullAt(a).Keel + 0.35f, 8, b, HullAt(b).Keel + 0.35f, 8, 1.3f, Clutter.TileTarWood);
            var (p, q) = (HullPoint(a, 4, -1), HullPoint(b, 4, -1));
            if (HullAt(b).Beam > 1) Slat(l, p, q, V(0, 1, 0), 1.5f, 0.7f, Clutter.TileGreyWood);
        }
    }

    private static List<ModelBox> Shifted(List<ModelBox> list, float dx) => [.. list.Select(b => b with { X0 = b.X0 + dx, X1 = b.X1 + dx, Ox = b.Ox + dx })];

    /// <summary>Fischernetz als flacher Haufen mit Korken und Bleien.</summary>
    private static void NetHeap(List<ModelBox> l, float cx, float cz, float r, float h)
    {
        Turned(l, cx, cz, 0, Clutter.TileNet, (h * 0.35f, r), (h * 0.35f, r * 0.74f), (h * 0.3f, r * 0.42f));
        for (int i = 0; i < 5; i++)
        {
            float a = i * 1.26f + 0.4f, x = cx + r * 0.72f * MathF.Cos(a), z = cz + r * 0.72f * MathF.Sin(a);
            Ct(l, x - r * 0.4f, 0, z - r * 0.3f, x + r * 0.4f, h * (0.3f + Dice(91, i) * 0.3f), z + r * 0.3f, Clutter.TileNet, ry: i * 47, rz: i % 2 * 8 - 4);
        }
    }

    private static bool ShoreShape(List<ModelBox> l, string key)
    {
        switch (key)
        {
            case "boat_middle":
            {
                var hull = new List<ModelBox>();
                HullPart(hull, 16, 32, 7);
                l.AddRange(Shifted(hull, -16));
                Cb(l, 9.2f, 5.6f, 1.8f, 12.4f, 6.5f, 14.2f, Clutter.TileGreyWood, 2); // Ruderbank
                Ct(l, 2.6f, 1.1f, 5.4f, 14, 1.8f, 7.4f, Clutter.TileGreyWood, ry: 3, grain: 0); // Bodenbretter
                Ct(l, 1, 1.3f, 8.8f, 9.4f, 2, 10.6f, Clutter.TileGreyWood, ry: -5, rz: 3, grain: 0);
                foreach (float x in new[] { 6.6f, 8f }) Cb(l, x, 9, 1.3f, x + 0.5f, 10.4f, 1.8f, Clutter.TileDark, 1); // Dollen
                break;
            }
            case "boat_bow":
            {
                var hull = new List<ModelBox>();
                HullPart(hull, 32, 48.6f, 11);
                l.AddRange(Shifted(hull, -32));
                Bow(l, Clutter.TileTarWood, 1.7f, 1.5f, V(8, 1, 8), V(13, 2.2f, 8), V(16.4f, 5, 8), V(18, 9, 8), V(18.6f, 13.4f, 8)); // Vordersteven
                Ct(l, 9.4f, 8.6f, 4.8f, 14.6f, 9.3f, 11.2f, Clutter.TileGreyWood, rz: 6, grain: 0); // Bugdeck
                RimXY(l, 13.4f, 10.6f, 7.7f, 8.3f, 1, 0.4f, Clutter.TileRust);
                break;
            }
            case "boat_stern":
            {
                HullPart(l, 0, 16, 23);
                var (beam, sheer, keel) = HullAt(0);
                for (int i = 0; i < 3; i++) // Heckspiegel
                {
                    float y0 = keel + i * (sheer - keel) / 3, wide = beam * (0.62f + i * 0.2f);
                    Cb(l, -0.8f, y0, 8 - wide, 0.1f + i * 0.08f, y0 + (sheer - keel) / 3 + 0.2f, 8 + wide, i == 2 ? Clutter.TileHullPaint : Clutter.TileGreyWood, 2);
                }
                Cb(l, -1.7f, 0.6f, 7.4f, -0.7f, sheer + 1.2f, 8.6f, Clutter.TileTarWood, 1); // Achtersteven
                Slat(l, V(-2.2f, 1, 8), V(-2.2f, 7.4f, 8), V(0, 0, 1), 1.6f, 0.7f, Clutter.TileGreyWood); // Rest des Ruderblatts
                foreach (float y in new[] { 2.2f, 5.6f }) Cb(l, -2.8f, y, 7.5f, -0.6f, y + 0.6f, 8.5f, Clutter.TileRust);
                Cb(l, 4, 5.6f, 2.6f, 7, 6.5f, 13.4f, Clutter.TileGreyWood, 2);
                break;
            }
            case "boat_ribs":
            {
                Rod3(l, 0, 0.75f, 8, 16, 0.75f, 8, 1.6f, Clutter.TileTarWood);
                for (int i = 0; i < 4; i++)
                {
                    float x = 2 + i * 4;
                    foreach (float s in new[] { -1f, 1f })
                    {
                        float cut = 0.45f + Dice(41, i * 2 + (s > 0 ? 1 : 0)) * 0.6f;
                        var p = new[] { V(x, 1.1f, 8 + s * 0.5f), V(x, 1.4f, 8 + s * 3.4f), V(x + 0.1f, 4, 8 + s * 5.4f), V(x + 0.3f, 4 + 6 * cut, 8 + s * (5.4f + 1.4f * cut)) };
                        Bow(l, i % 2 == 0 ? Clutter.TileGreyWood : Clutter.TileTarWood, 1.3f, 1, p);
                    }
                    Cb(l, x - 0.6f, 1.2f, 7.1f, x + 0.6f, 2.1f, 8.9f, Clutter.TileRust); // Bolzenplatte
                }
                Slat(l, V(0.2f, 1.8f, 12.4f), V(9.4f, 2.2f, 12.6f), V(0, 0.8f, 0.6f), 2.4f, 0.6f, Clutter.TileGreyWood);
                Slat(l, V(5, 2.6f, 3), V(15.8f, 2.3f, 3.2f), V(0, 0.75f, -0.65f), 2.4f, 0.6f, Clutter.TileTarWood);
                Ct(l, 2, 0, 0.6f, 8, 0.7f, 2.2f, Clutter.TileGreyWood, ry: 12, grain: 0);
                break;
            }
            case "wreck_planks":
                foreach (var (x, y, z, len, turn, tilt, tile) in new[]
                         {
                             (7.2f, 0f, 5f, 13f, 14f, 0f, Clutter.TileGreyWood), (8.6f, 0, 10.6f, 12, -22, 0, Clutter.TileTarWood), (7.6f, 0.8f, 8, 12.4f, 58, 3, Clutter.TileHullPaint),
                             (9, 1.6f, 7.4f, 11, -6, -5, Clutter.TileGreyWood),
                         })
                {
                    At(l, x, y, z, m =>
                    {
                        Cb(m, -len / 2, 0, -1.2f, len / 2 - 1.2f, 0.75f, 1.2f, tile, 0);
                        Cb(m, len / 2 - 1.2f, 0, -1.2f, len / 2 - 0.3f, 0.7f, -0.2f, tile, 0); // gesplittertes Ende
                        Cb(m, len / 2 - 1.2f, 0, 0.4f, len / 2 + 0.3f, 0.65f, 0.9f, tile, 0);
                        foreach (float at in new[] { -len / 2 + 0.7f, len / 2 - 2.4f }) Cb(m, at, 0.6f, -0.25f, at + 0.5f, 1, 0.25f, Clutter.TileRust);
                    }, ry: turn, rz: tilt);
                }
                At(l, 11.4f, 0, 5, m => Bow(m, Clutter.TileGreyWood, 1.2f, 1, V(-3, 0.6f, 0), V(-0.6f, 1.6f, 0), V(1.4f, 3.4f, 0.2f), V(2.4f, 5.6f, 0.3f)), ry: 36); // ein Spant ragt heraus
                Ct(l, 1.6f, 0, 11.6f, 4.8f, 2, 13.8f, Clutter.TileBarnacle, ry: 24);
                break;
            case "wreck_mast":
                RollAlongX(l, -6, 15, 2.1f, 8, 1.9f, Clutter.TileGreyWood, Clutter.TileButt);
                for (int i = 0; i < 4; i++) Rod3(l, 14, 1.4f + i * 0.45f, 7 + i * 0.6f, 18 + Dice(14, i) * 3.6f, 1.2f + i * 0.6f, 6.8f + i * 0.7f, 0.75f, Clutter.TileGreyWood); // Bruchstelle
                foreach (float x in new[] { -4.4f, 3.4f }) RollAlongX(l, x, x + 1.2f, 2.1f, 8, 2.2f, Clutter.TileRust);
                At(l, 8, 2.4f, 8, m => { RollAlongX(m, -7, 7.6f, 1.6f, 0, 0.9f, Clutter.TileTarWood, Clutter.TileButt); }, ry: 38, rz: 4); // Rah
                RimXY(l, 8, 2.8f, 7.2f, 8.8f, 2.8f, 0.7f, Clutter.TileRope);
                Slat(l, V(3, 1.4f, 11), V(12, 0.6f, 13.6f), V(0, 1, 0.1f), 4.2f, 0.4f, Clutter.TileCanvas, -1); // Fetzen des Segels
                Slat(l, V(4, 2.8f, 9.6f), V(11.6f, 2.6f, 10.6f), V(0, 0.8f, 0.6f), 2.6f, 0.4f, Clutter.TileCanvas, -1);
                Bow(l, Clutter.TileRope, 0.6f, 0.5f, V(-3.8f, 3.8f, 8), V(-3, 1, 5.6f), V(0, 0.4f, 4), V(3.4f, 0.35f, 4.6f));
                break;
            case "oar_broken":
                At(l, 5.2f, 0, 6.4f, m =>
                {
                    RollAlongX(m, -5, 3.2f, 0.65f, 0, 0.6f, Clutter.TileGreyWood);
                    RollAlongX(m, -5.2f, -3, 0.7f, 0, 0.75f, Clutter.TileLeather);
                    Rod3(m, 3, 0.8f, 0.1f, 4.6f, 0.9f, 0.2f, 0.45f, Clutter.TileGreyWood);
                    Rod3(m, 3, 0.45f, -0.2f, 4, 0.5f, -0.3f, 0.45f, Clutter.TileGreyWood);
                }, ry: 11);
                At(l, 11.2f, 0, 10, m =>
                {
                    RollAlongX(m, -4.6f, -0.4f, 0.65f, 0, 0.6f, Clutter.TileGreyWood);
                    Rod3(m, -5.8f, 0.9f, 0.1f, -4.4f, 0.8f, 0, 0.4f, Clutter.TileGreyWood);
                    Cb(m, -0.8f, 0.3f, -0.9f, 0.8f, 1, 0.9f, Clutter.TileGreyWood, 0);
                    Cb(m, 0.8f, 0.35f, -1.5f, 4.6f, 0.95f, 1.5f, Clutter.TileHullPaint, 0);
                    Cb(m, 4.6f, 0.4f, -1.2f, 5.2f, 0.9f, 1.1f, Clutter.TileHullPaint, 0);
                }, ry: -24);
                break;
            case "oars":
                foreach (var (x, lean, tile) in new[] { (5.2f, 1.5f, Clutter.TileGreyWood), (9.6f, -2f, Clutter.TileOak) })
                    At(l, x, 0, 5, m =>
                    {
                        Cb(m, -1.4f, 0, -0.4f, 1.4f, 6.4f, 0.4f, tile, 1);
                        Cb(m, -1, 6.4f, -0.45f, 1, 7.8f, 0.45f, tile, 1);
                        Cb(m, -0.3f, 0.6f, -0.55f, 0.3f, 7.6f, 0.55f, tile, 1); // Mittelrippe
                        Disk(m, 0, 0, 7.6f, 22, 0.62f, tile);
                        Disk(m, 0, 0, 13, 15.4f, 0.8f, Clutter.TileLeather);
                        Disk(m, 0, 0, 20.4f, 22.3f, 0.8f, Clutter.TileDark);
                    }, rx: -11, rz: lean);
                break;
            case "rope_heap":
                foreach (var (x, z, r, y, turn) in new[] { (7f, 8f, 5.2f, 0f, 0f), (8.6f, 7.4f, 4.4f, 1, 20), (7.4f, 8.8f, 3.6f, 2, 40), (8.4f, 8, 2.4f, 2.9f, 10) })
                    At(l, x, y, z, m => { RimXZ(m, 0, 0, 0, 1.25f, r, 1.3f, Clutter.TileRope); }, ry: turn, rx: Dice(3, (int)(r * 10)) * 8 - 4);
                Bow(l, Clutter.TileRope, 1.1f, 1, V(11.6f, 0.6f, 10), V(13.4f, 0.55f, 11.8f), V(13, 0.55f, 13.6f), V(10.4f, 0.55f, 14.2f), V(8.4f, 0.55f, 13.6f));
                Bow(l, Clutter.TileRope, 1, 1, V(4, 1, 5), V(6.4f, 2.6f, 6.4f), V(9.4f, 3.6f, 8.6f), V(12, 1.6f, 10));
                Rod3(l, 8.4f, 0.5f, 13.6f, 7, 0.35f, 13.9f, 0.5f, Clutter.TileStraw);
                break;
            case "mooring_rope":
                for (int i = 0; i < 4; i++) RimXZ(l, 8 + (i % 2) * 0.3f, 8 - (i % 2) * 0.25f, i * 1.35f, i * 1.35f + 1.3f, 6.7f - i * 0.12f, 1.4f, Clutter.TileRope);
                for (int i = 0; i < 3; i++) RimXZ(l, 8, 8, i * 1.35f + 0.2f, i * 1.35f + 1.45f, 5.2f, 1.4f, Clutter.TileRope);
                RimXZ(l, 8, 8, 0.1f, 1.4f, 3.7f, 1.4f, Clutter.TileRope);
                Bow(l, Clutter.TileRope, 1.2f, 1.1f, V(13.6f, 4.8f, 6), V(12.4f, 5.7f, 10), V(9, 5.6f, 11.4f), V(6.4f, 4.4f, 9.4f), V(5.8f, 2.4f, 8)); // das Ende hängt innen hinunter
                foreach (float a in new[] { 40f, 160f, 280f })
                    At(l, 8, 0, 8, m => Cb(m, 4.8f, 1.2f, -0.35f, 7, 5.8f, 0.35f, Clutter.TileTarWood), ry: a); // Bändsel
                break;
            case "anchor":
                At(l, 8, 0.4f, 3.4f, m => AnchorShape(m, Clutter.TileRust), rx: -8, scale: 0.94f);
                Chain(l, 13.2f, 3, 0, 3.4f, Clutter.TileRust, 0.8f);
                break;
            case "anchor_buried":
                At(l, 5.8f, 0.2f, 8, m => AnchorShape(m, Clutter.TileRust, buried: true), rz: -38, ry: 16, scale: 0.98f);
                Turned(l, 6, 8.4f, 0, Clutter.TileDamp, (0.5f, 4.6f), (0.5f, 3.4f), (0.5f, 1.9f)); // aufgewühlter Grund
                Ct(l, 3.2f, 0, 5.4f, 5.8f, 1.6f, 7.4f, Clutter.TileBarnacle, ry: 30);
                break;
            case "fishing_net":
                NetHeap(l, 7.6f, 8, 6.2f, 3);
                for (int i = 0; i < 7; i++)
                {
                    float a = i * 0.62f - 0.6f, r = 5.8f + Dice(5, i);
                    Ct(l, 7.6f + r * MathF.Cos(a) - 0.7f, 0.4f, 8 + r * MathF.Sin(a) - 0.7f, 7.6f + r * MathF.Cos(a) + 0.7f, 1.5f, 8 + r * MathF.Sin(a) + 0.7f, Clutter.TileCork, ry: i * 33);
                }
                Bow(l, Clutter.TileRope, 0.5f, 0.45f, V(2, 0.3f, 12.6f), V(5, 0.8f, 13.8f), V(9, 0.7f, 14), V(12.6f, 0.9f, 11.6f), V(13.8f, 0.6f, 8));
                Turned(l, 5.6f, 6.4f, 2, Clutter.TileLiquidGreen, (0.6f, 1.1f), (1, 1.6f), (0.6f, 1.1f)); // eine Glaskugel als Schwimmer
                break;
            case "ship_wheel":
                At(l, 8, 7.6f, 2.4f, m =>
                {
                    RimXY(m, 0, 0, -0.6f, 0.6f, 5.4f, 1.3f, Clutter.TileDark);
                    RimXY(m, 0, 0, -0.75f, 0.75f, 4.9f, 0.4f, Clutter.TileBrass);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * MathF.PI / 4 + 0.2f, c = MathF.Cos(a), s = MathF.Sin(a);
                        if (i == 3) { Rod3(m, c * 1.2f, s * 1.2f, 0, c * 3, s * 3, 0, 0.6f, Clutter.TileOak); continue; } // eine Speiche fehlt
                        Rod3(m, c * 1.2f, s * 1.2f, 0, c * 5.4f, s * 5.4f, 0, 0.6f, Clutter.TileOak);
                        Rod3(m, c * 2.6f, s * 2.6f, 0, c * 3.6f, s * 3.6f, 0, 0.95f, Clutter.TileOak);
                        Rod3(m, c * 5.3f, s * 5.3f, 0, c * 7.6f, s * 7.6f, 0, 0.85f, Clutter.TileOak);
                    }
                    RollAlongZ(m, 0, 0, -0.9f, 0.9f, 1.6f, Clutter.TileDark);
                    RollAlongZ(m, 0, 0, 0.8f, 1.3f, 0.9f, Clutter.TileBrass);
                }, rx: -9);
                break;
            case "washed_crate":
                At(l, 8, 0.8f, 8, m =>
                {
                    CrateBox(m, -5, 0, -4.4f, 5, 7.6f, 4.4f, open: true);
                    Ct(m, -4, 7.4f, -3.6f, 4.6f, 8, -0.8f, Clutter.TileGreyWood, rx: 6, ry: 5, grain: 0);
                    Ct(m, -4, 1.4f, -3.2f, 4, 2.6f, 3.2f, Clutter.TileDamp, rz: 4);
                }, ry: 17, rz: -7);
                Ct(l, 2.6f, 0, 3.4f, 5.4f, 2.6f, 4.8f, Clutter.TileBarnacle, ry: 17, rz: -7);
                break;
            case "washed_barrel":
                At(l, 8, 4.2f, 8, m =>
                {
                    RollAlongX(m, -6, -3.8f, 0, 0, 3.6f, Clutter.TileGreyWood, Clutter.TileGreyWood);
                    RollAlongX(m, -3.8f, 3.6f, 0, 0, 4.1f, Clutter.TileGreyWood);
                    RollAlongX(m, 3.6f, 5.4f, 0, 0, 3.6f, Clutter.TileGreyWood);
                    foreach (float x in new[] { -5.4f, -2.8f, 2.2f, 4.2f }) RollAlongX(m, x, x + 0.8f, 0, 0, MathF.Abs(x) > 3.6f ? 3.85f : 4.35f, Clutter.TileRust);
                    RollAlongX(m, 5.38f, 5.9f, 0, 0, 2.7f, Clutter.TileDark); // der Deckel fehlt, innen ist es dunkel
                }, ry: 14, rz: 3);
                Ct(l, 4, 0.2f, 11, 8, 2, 12.2f, Clutter.TileBarnacle, ry: 14);
                Ct(l, 6.6f, 7.8f, 6.6f, 9.4f, 8.8f, 8.8f, Clutter.TileBarnacle, ry: 30);
                break;
            case "fish_basket":
                At(l, 8, 3.9f, 8, m =>
                {
                    foreach (var (x, r) in new[] { (-6f, 2f), (-3.4f, 3), (-0.4f, 3.5f), (2.8f, 3.6f), (5.4f, 3.7f) })
                        for (int i = 0; i < 10; i++)
                            m.Add(new(x - 0.3f, r - 0.6f, -r * 0.35f, x + 0.3f, r, r * 0.35f, Ck(Clutter.TileStraw), RotX: i * 36, Ox: x, Oy: 0, Oz: 0));
                    for (int i = 0; i < 12; i++)
                    {
                        if (i == 4) continue; // ein Stab fehlt
                        float a = i * MathF.Tau / 12, c = MathF.Cos(a), s = MathF.Sin(a);
                        Bow(m, Clutter.TileOak, 0.42f, 0.42f, V(-6.6f, c * 1.6f, s * 1.6f), V(-3.4f, c * 2.8f, s * 2.8f), V(0, c * 3.4f, s * 3.4f), V(5.8f, c * 3.6f, s * 3.6f));
                        if (i % 2 == 0) Rod3(m, 5.6f, c * 3.4f, s * 3.4f, 2, c * 0.9f, s * 0.9f, 0.4f, Clutter.TileOak); // Trichter, durch den der Fisch hineinfindet
                    }
                    Rod3(m, -6.6f, 0, 0, -7.4f, 0, 0, 1.4f, Clutter.TileRope);
                }, ry: 8);
                break;
            default: return false;
        }
        return true;
    }

    /// <summary>Stockanker, aufrecht auf dem Kreuz stehend: Schaft mit Ring, hölzerner Stock, zwei Arme mit Schaufeln. 16 hoch, 14 breit.</summary>
    private static void AnchorShape(List<ModelBox> l, int iron, bool buried = false)
    {
        Slat(l, V(0, 1.2f, 0), V(0, 14, 0), V(0, 0, 1), 1.5f, 1.2f, iron);
        foreach (float s in new[] { -1f, 1f })
        {
            if (buried && s < 0) continue; // steckt im Grund
            Bow(l, iron, 1.7f, 1.2f, V(0, 1, 0), V(s * 2.8f, 1.6f, 0), V(s * 5, 3.4f, 0), V(s * 6.4f, 6, 0));
            Slat(l, V(s * 4.6f, 4.2f, 0), V(s * 6.3f, 7, 0), V(s * -0.85f, 0.5f, 0), 3, 0.6f, iron); // Schaufel
            Rod3(l, s * 6.2f, 6, 0, s * 6.7f, 7.6f, 0, 0.8f, iron);
        }
        Cb(l, -4.6f, 11.4f, -0.8f, 4.6f, 12.9f, 0.8f, Clutter.TileGreyWood, 0); // Stock
        foreach (float x in new[] { -3.6f, -1.5f, 0.8f, 2.8f }) Cb(l, x, 11.2f, -1, x + 0.7f, 13.1f, 1, iron);
        RimXY(l, 0, 15, -0.3f, 0.3f, 1.4f, 0.5f, iron);
    }
}
