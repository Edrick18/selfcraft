using Selfcraft.Core.Content;
using T = Selfcraft.Core.Content.PantryTiles;

namespace Selfcraft.Core.Meshing;

/// <summary>Kaffeestrauch, Zuckerrohr, Kakaobaum und Zuckerrübe in allen Stufen. Maße in Pixeln von der Blockecke, oben hinaus darf es ein Stück über den Block.</summary>
public static partial class Models
{
    private static int Pn(int k) => T.Tile(k);

    /// <summary>Nur Ober- und Unterseite: Blätter sind zu dünn für Kanten.</summary>
    private const int LeafEdges = 0b111100;

    /// <summary>
    /// Blatt vom Ansatz aus: <paramref name="pitch"/> Grad nach oben, in Richtung <paramref name="yaw"/>, zur Spitze schmaler und um <paramref name="droop"/> Grad je Stück
    /// weiter hängend. Die Mittelrippe der Kachel läuft durch alle Stücke.
    /// </summary>
    private static void PnLeaf(List<ModelBox> l, float x, float y, float z, float len, float wide, float pitch, float yaw, float droop, int tile, int parts = 3)
    {
        float step = len / parts;
        for (int i = 0; i < parts; i++)
        {
            float t = (i + 0.5f) / parts, w = wide * MathF.Max(0.28f, MathF.Sin(MathF.PI * MathF.Pow(t, 0.75f))), zoom = 16 / len;
            l.Add(new(x - w / 2, y - 0.07f, z - 0.05f, x + w / 2, y + 0.07f, z + step + 0.12f, tile, RotX: -pitch, RotY: yaw, Ox: x, Oy: y, Oz: z, Hide: LeafEdges, Zoom: zoom,
                Du: 0.5f - zoom * x / 16, Dv: i / (float)parts - zoom * z / 16));
            float p = pitch * MathF.PI / 180, a = yaw * MathF.PI / 180;
            x += MathF.Sin(a) * MathF.Cos(p) * step;
            z += MathF.Cos(a) * MathF.Cos(p) * step;
            y += MathF.Sin(p) * step;
            pitch -= droop;
        }
    }

    /// <summary>Runder Stab zwischen zwei Punkten, aus zwei gegeneinander verdrehten Vierkanten.</summary>
    private static void PnRod(List<ModelBox> l, float x0, float y0, float z0, float x1, float y1, float z1, float r, int tile, int grain = -1)
    {
        float dx = x1 - x0, dy = y1 - y0, dz = z1 - z0, len = MathF.Sqrt(dx * dx + dy * dy + dz * dz);
        float turn = MathF.Asin(System.Math.Clamp(-dz / len, -1, 1)) * 180 / MathF.PI, tip = MathF.Abs(dx) + MathF.Abs(dy) < 0.001f ? 0 : MathF.Atan2(dy, dx) * 180 / MathF.PI;
        foreach (float roll in (float[])[0, 45]) // längs X gebaut: So dreht ihn die erste Drehung um seine eigene Achse
            l.Add(new(x0, y0 - r * 0.92f, z0 - r * 0.92f, x0 + len, y0 + r * 0.92f, z0 + r * 0.92f, tile, RotX: roll, RotY: turn, RotZ: tip, Ox: x0, Oy: y0, Oz: z0, Grain: grain));
    }

    private static void PnRun(List<ModelBox> l, float r, int tile, params (float X, float Y, float Z)[] p)
    {
        for (int i = 0; i + 1 < p.Length; i++) PnRod(l, p[i].X, p[i].Y, p[i].Z, p[i + 1].X, p[i + 1].Y, p[i + 1].Z, r, tile);
    }

    /// <summary>Kleine runde Frucht aus drei verdrehten Würfeln: in der Mitte bauchig, oben und unten schmaler.</summary>
    private static void PnBerry(List<ModelBox> l, float x, float y, float z, float r, int tile, float turn = 0)
    {
        l.Add(LsTurned(x, y, z, r * 0.88f, r * 0.6f, r * 0.88f, tile, ry: turn));
        l.Add(LsTurned(x, y, z, r * 0.84f, r * 0.46f, r * 0.84f, tile, ry: turn + 45));
        l.Add(LsTurned(x, y, z, r * 0.56f, r * 0.96f, r * 0.56f, tile, ry: turn + 22));
    }

    private static float PnRand(int seed, int a, int b = 0) => (float)Gen.Hashing.Unit(7411 + seed, a, b, 3);

    // ---------------- Kaffee ----------------

    private static void CoffeeShape(List<ModelBox> l, int stage)
    {
        int leaf = Pn(T.CoffeeLeaf), young = Pn(T.YoungLeaf), bark = Pn(T.Bark);
        if (stage == 0) // Keimling: zwei runde Keimblätter, darüber das erste Paar
        {
            PnRod(l, 8, 0, 8, 8.2f, 4.2f, 8, 0.28f, Pn(T.CaneStem));
            PnLeaf(l, 8, 2.9f, 8, 2.8f, 2.6f, 12, 30, 12, young, 2);
            PnLeaf(l, 8, 2.9f, 8, 2.8f, 2.6f, 12, 210, 12, young, 2);
            PnLeaf(l, 8.2f, 4.2f, 8, 2.6f, 1.3f, 48, 120, 18, young, 2);
            PnLeaf(l, 8.2f, 4.2f, 8, 2.6f, 1.3f, 48, 300, 18, young, 2);
            return;
        }
        float high = stage == 1 ? 9 : 15;
        int tiers = stage == 1 ? 3 : 5;
        PnRod(l, 8, 0, 8, 7.8f, high * 0.55f, 8.2f, stage == 1 ? 0.4f : 0.75f, bark);
        PnRod(l, 7.8f, high * 0.5f, 8.2f, 8.1f, high, 7.9f, stage == 1 ? 0.3f : 0.5f, bark);
        for (int t = 0; t < tiers; t++)
        {
            float y = high * (0.3f + 0.66f * t / (tiers - 1)), reach = (stage == 1 ? 4.2f : 7.2f) * (1 - 0.42f * t / (tiers - 1)), turn = t * 67 + 15;
            int arms = stage == 1 ? 2 : t == tiers - 1 ? 2 : 3;
            for (int a = 0; a < arms; a++) // waagerechte Seitenäste, leicht hängend, daran Blattpaare
            {
                float yaw = turn + a * 360f / arms + (PnRand(1, t, a) - 0.5f) * 24, rad = yaw * MathF.PI / 180, sx = MathF.Sin(rad), cz = MathF.Cos(rad), rise = 0.12f - 0.02f * t;
                float ex = 8 + sx * reach, ez = 8 + cz * reach, ey = y + reach * rise;
                PnRod(l, 8, y, 8, ex, ey, ez, 0.24f, bark);
                int pairs = stage == 1 ? 1 : 2;
                for (int p = 0; p < pairs; p++)
                {
                    float at = pairs == 1 ? 0.55f : 0.4f + p * 0.36f, px = 8 + (ex - 8) * at, py = y + (ey - y) * at, pz = 8 + (ez - 8) * at;
                    foreach (int side in (int[])[-1, 1])
                        PnLeaf(l, px, py, pz, 4.2f - p * 0.4f, 1.9f, 14 + PnRand(12, t * 9 + a, p * 2 + side) * 12, yaw + side * 62, 16, t == tiers - 1 ? young : leaf, 2);
                    if (stage >= PantryPlants.Blossom) CoffeeNode(l, stage, px, py, pz, t * 31 + a * 7 + p);
                }
                PnLeaf(l, ex, ey, ez, 3.9f, 1.8f, 10, yaw, 18, t >= tiers - 2 ? young : leaf, 2);
            }
        }
        PnLeaf(l, 8.1f, high, 7.9f, 2.8f, 1.2f, 62, 20, 12, young, 2);
        PnLeaf(l, 8.1f, high, 7.9f, 2.8f, 1.2f, 62, 200, 12, young, 2);
    }

    /// <summary>Was an einem Knoten sitzt: ein Büschel Blütensterne oder die Kirschen dicht am Zweig.</summary>
    private static void CoffeeNode(List<ModelBox> l, int stage, float x, float y, float z, int seed)
    {
        if (stage == PantryPlants.Blossom)
        {
            for (int i = 0; i < 3; i++)
            {
                float yaw = PnRand(3, seed, i) * 360, rad = yaw * MathF.PI / 180, px = x + MathF.Sin(rad) * 0.7f, pz = z + MathF.Cos(rad) * 0.7f;
                l.Add(LsTurned(px, y + 0.5f + i * 0.19f, pz, 0.85f, 0.1f, 0.24f, Pn(T.Blossom), ry: yaw));
                l.Add(LsTurned(px, y + 0.56f + i * 0.19f, pz, 0.24f, 0.1f, 0.85f, Pn(T.Blossom), ry: yaw + 20));
            }
            return;
        }
        for (int i = 0; i < 3; i++)
        {
            float rad = (i * 120 + PnRand(4, seed, i) * 50) * MathF.PI / 180;
            bool late = stage == PantryPlants.Ripe && PnRand(5, seed, i) < 0.12f; // einzelne sind noch nicht so weit
            PnBerry(l, x + MathF.Sin(rad) * 0.8f, y - 0.45f + i * 0.29f + PnRand(8, seed, i) * 0.27f, z + MathF.Cos(rad) * 0.8f, stage == PantryPlants.Ripe ? 0.66f : 0.5f, Pn(stage == PantryPlants.Ripe && !late ? T.CherryRed : T.CherryGreen), PnRand(24, seed, i) * 90);
        }
    }

    // ---------------- Zuckerrohr ----------------

    private static readonly (float X, float Z, float R)[] CaneSpots = [(5.2f, 6, 0.95f), (10.6f, 5.4f, 0.85f), (8.4f, 10.4f, 1), (12, 10.8f, 0.75f), (4.4f, 11.4f, 0.8f)];

    /// <param name="form">0 Schoss, 1 jung, 2 Halm, 3 grüner Schopf, 4 reife Fahne, 5 Stoppel.</param>
    private static void CaneShape(List<ModelBox> l, int form)
    {
        int stem = Pn(T.CaneStem), blade = Pn(T.CaneLeaf), plume = Pn(T.CanePlume);
        if (form < 2)
        {
            int shoots = form == 0 ? 3 : 5;
            float high = form == 0 ? 6 : 13;
            for (int i = 0; i < shoots; i++)
            {
                var (x, z, r) = CaneSpots[i];
                if (form == 1) SteamRound(l, 1, 0, 3.4f + i % 3, x, z, r * 0.8f, stem);
                int blades = form == 0 ? 3 : 4;
                for (int b = 0; b < blades; b++)
                    PnLeaf(l, x, form == 0 ? 0 : 2.4f + b * 0.8f, z, high * (0.72f + 0.1f * b), form == 0 ? 0.9f : 1.25f, 80 - b * 4, i * 77 + b * 360f / blades, form == 0 ? 11 : 15, blade, 4);
            }
            return;
        }
        if (form == 5) // schräg abgehauene Stoppeln, unten neue Triebe
        {
            for (int i = 0; i < CaneSpots.Length; i++)
            {
                var (x, z, r) = CaneSpots[i];
                SteamRound(l, 1, 0, 1.8f + i * 0.37f, x, z, r, stem);
                SteamRound(l, 1, 1.78f + i * 0.37f, 1.95f + i * 0.37f, x, z, r * 0.8f, Pn(T.Pulp));
                if (i % 2 == 0) PnLeaf(l, x + r, 0, z, 3.4f, 0.8f, 72, i * 61, 10, blade, 2);
            }
            for (int i = 0; i < 5; i++) PnLeaf(l, 3 + i * 2.3f, 0.2f + i * 0.05f, 13 - i * 2.1f, 6, 1, 3, 110 + i * 34, 1, plume, 2); // dürres Laub am Boden
            return;
        }
        bool top = form >= 3;
        for (int i = 0; i < CaneSpots.Length; i++)
        {
            var (x, z, r) = CaneSpots[i];
            float high = top ? 7 + (i * 5 % 4) : 16;
            SteamRound(l, 1, 0, high, x, z, r, stem);
            if (!top)
            {
                if (i is 0 or 2) PnLeaf(l, x, 5 + i * 3, z, 10, 1.1f, 58, 40 + i * 110, 26, blade, 4); // einzelne Blätter am Halm
                if (i == 3) PnLeaf(l, x, 9, z, 8, 0.9f, -8, 190, 24, plume, 3);                          // ein dürres hängt herab
                continue;
            }
            for (int b = 0; b < 4; b++) PnLeaf(l, x, high - 1.5f + b * 0.5f, z, 11 - b * 0.8f, 1.35f, 70 - b * 5, i * 53 + b * 93, 23, blade, 4);
            PnLeaf(l, x, high, z, 7, 1, 86, i * 40, 6, blade, 3);
            if (form != 4 || i is 1 or 4) continue;
            PnRod(l, x, high, z, x + 0.3f, high + 7, z + 0.2f, 0.18f, plume); // die Fahne: ein Stiel, daran fedrige Ähren
            for (int f = 0; f < 7; f++) PnLeaf(l, x + 0.2f, high + 3 + f * 0.75f, z + 0.1f, 4.2f - f * 0.35f, 0.85f, 52 + f * 4, f * 137 + i * 20, 14, plume, 2);
        }
    }

    // ---------------- Kakao ----------------

    /// <param name="form">0 Keimling, 1 Setzling, 2 bis 5 Stamm.</param>
    private static void CocoaShape(List<ModelBox> l, int form)
    {
        int bark = Pn(T.Bark), leaf = Pn(T.CocoaLeaf), flush = Pn(T.Flush);
        if (form == 0)
        {
            PnRod(l, 8, 0, 8, 8, 4, 8, 0.32f, bark);
            for (int i = 0; i < 3; i++) PnLeaf(l, 8, 3.8f, 8, 3.8f, 1.8f, 28, i * 120 + 10, 18, i == 0 ? flush : leaf, 2);
            return;
        }
        if (form == 1)
        {
            PnRod(l, 8, 0, 8, 8.3f, 8, 7.8f, 0.5f, bark);
            PnRod(l, 8.3f, 7.8f, 7.8f, 8, 14, 8.2f, 0.36f, bark);
            for (int i = 0; i < 10; i++) PnLeaf(l, 8.1f, 5.5f + i * 0.9f, 8, 7.4f - i * 0.28f, 2.5f, 30 + i * 2, i * 137.5f, 30, i > 7 ? flush : leaf, 3); // lange Blätter, die hängen
            return;
        }
        l.Add(LsTurned(8, 8, 8, 2.7f, 8, 1.12f, bark));
        l.Add(LsTurned(8, 8, 8, 1.12f, 8, 2.7f, bark));
        l.Add(LsTurned(8, 8, 8, 2.66f, 8, 1.1f, bark, ry: 45));
        l.Add(LsTurned(8, 8, 8, 1.1f, 8, 2.66f, bark, ry: 45));
        foreach (var (y, yaw) in ((float, float)[])[(2.4f, 20), (9.6f, 150), (13.4f, 262)]) // Blütenpolster: knotige Stellen, aus denen Jahr für Jahr Früchte kommen
        {
            float rad = yaw * MathF.PI / 180;
            PnBerry(l, 8 + MathF.Sin(rad) * 2.6f, y, 8 + MathF.Cos(rad) * 2.6f, 0.75f, bark, yaw);
        }
        if (form == PantryPlants.Blossom)
            for (int i = 0; i < 9; i++)
            {
                float yaw = i * 137.5f, rad = yaw * MathF.PI / 180, y = 1.6f + i * 1.55f, x = 8 + MathF.Sin(rad) * 3, z = 8 + MathF.Cos(rad) * 3;
                l.Add(LsTurned(x, y, z, 0.55f, 0.16f, 0.55f, Pn(T.Blossom), rx: 60, ry: yaw));
                l.Add(LsTurned(x, y, z, 0.62f, 0.13f, 0.2f, Pn(T.Blossom), rx: 60, ry: yaw + 30));
                l.Add(LsTurned(8 + MathF.Sin(rad) * 3.25f, y, 8 + MathF.Cos(rad) * 3.25f, 0.2f, 0.2f, 0.2f, Pn(T.Flush), ry: yaw));
            }
        if (form < PantryPlants.Green) return;
        bool ripe = form == PantryPlants.Ripe;
        foreach (var (y, yaw, size) in ((float, float, float)[])[(10.6f, 24, 1), (14, 158, 0.92f), (7.4f, 268, 0.96f)])
        {
            float rad = yaw * MathF.PI / 180, k = size * (ripe ? 1 : 0.72f), x = 8 + MathF.Sin(rad) * (2.9f + 1.7f * k), z = 8 + MathF.Cos(rad) * (2.9f + 1.7f * k);
            PnRun(l, 0.3f, bark, (8 + MathF.Sin(rad) * 2.5f, y - 0.2f, 8 + MathF.Cos(rad) * 2.5f), (x, y + 0.2f, z), (x, y - 0.5f, z));
            PodShape(l, x, y - 0.4f, z, k, Pn(ripe ? T.PodRipe : T.PodGreen), yaw);
        }
    }

    /// <summary>Hängende Kakaofrucht, oben am Stiel, unten spitz.</summary>
    private static void PodShape(List<ModelBox> l, float x, float top, float z, float k, int tile, float yaw)
    {
        (float Y, float R)[] rings = [(0, 0.95f), (0.8f, 1.65f), (2, 2.05f), (3.6f, 1.9f), (5, 1.4f), (6.1f, 0.8f), (6.9f, 0.35f)];
        for (int i = 0; i + 1 < rings.Length; i++)
        {
            float r = (rings[i].R + rings[i + 1].R) / 2 * k + 0.1f, y1 = top - rings[i].Y * k, y0 = top - rings[i + 1].Y * k;
            l.Add(new(x - r, y0, z - r * 0.45f, x + r, y1, z + r * 0.45f, tile, RotY: yaw, Ox: x, Oy: y0, Oz: z));
            l.Add(new(x - r, y0, z - r * 0.45f, x + r, y1, z + r * 0.45f, tile, RotY: yaw + 60, Ox: x, Oy: y0, Oz: z, Du: 0.1f));
            l.Add(new(x - r, y0, z - r * 0.45f, x + r, y1, z + r * 0.45f, tile, RotY: yaw + 120, Ox: x, Oy: y0, Oz: z, Du: 0.2f));
        }
    }

    // ---------------- Zuckerrübe ----------------

    private static void BeetShape(List<ModelBox> l, int stage)
    {
        int leaf = Pn(T.BeetLeaf), root = Pn(T.BeetRoot);
        foreach (var (x, z, seed) in ((float, float, int)[])[(4.2f, 4.4f, 0), (11.8f, 4, 1), (4, 11.9f, 2), (12, 11.6f, 3)]) // vier Pflanzen je Feld
        {
            int count = stage switch { 0 => 2, 1 => 4, 2 => 5, 3 => 6, 4 => 7, _ => 7 };
            float len = stage switch { 0 => 2, 1 => 3.6f, 2 => 5.2f, 3 => 6.8f, 4 => 8, _ => 8.4f }, up = stage >= 3 ? (stage - 2) * 0.7f : 0;
            if (stage >= 3) // die Rübe schiebt sich aus der Erde
            {
                SteamRound(l, 1, -0.2f, up, x, z, 1 + (stage - 3) * 0.55f, root);
                SteamRound(l, 1, up, up + 0.45f, x, z, 0.7f + (stage - 3) * 0.3f, leaf);
            }
            for (int i = 0; i < count; i++)
            {
                float yaw = i * 360f / count + seed * 41 + PnRand(8, seed, i) * 22, pitch = 66 - (i % 3) * 13 - (stage == 5 ? 9 : 0), rad = yaw * MathF.PI / 180;
                float stalk = len * 0.36f, sx = x + MathF.Sin(rad) * 0.4f, sz = z + MathF.Cos(rad) * 0.4f, p = pitch * MathF.PI / 180;
                float ex = sx + MathF.Sin(rad) * MathF.Cos(p) * stalk, ey = up + MathF.Sin(p) * stalk, ez = sz + MathF.Cos(rad) * MathF.Cos(p) * stalk;
                if (stage > 0) l.Add(new(sx - 0.22f, up, sz, sx + 0.22f, up + 0.3f, sz + stalk, Pn(T.YoungLeaf), RotX: -pitch, RotY: yaw, Ox: sx, Oy: up, Oz: sz));
                PnLeaf(l, stage > 0 ? ex : sx, stage > 0 ? ey : 0.1f, stage > 0 ? ez : sz, len * 0.64f, len * 0.3f, pitch, yaw, stage >= 3 ? 30 : 20, leaf, stage < 2 ? 2 : 3);
            }
        }
    }

    private static List<ModelBox>? PantryPlantShape(ushort id)
    {
        var l = new List<ModelBox>();
        if (PantryIds.IsCoffee(id)) CoffeeShape(l, id - PantryIds.Coffee);
        else if (PantryIds.IsCane(id)) CaneShape(l, id - PantryIds.Cane);
        else if (PantryIds.IsBeet(id)) BeetShape(l, id - PantryIds.Beet);
        else if (PantryIds.IsCocoa(id) && id != PantryIds.CocoaLeaves) CocoaShape(l, id - PantryIds.Cocoa);
        else return null;
        return l;
    }
}
