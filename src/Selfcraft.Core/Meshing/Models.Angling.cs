using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Modelle der Gruppe „Angeln“ (<see cref="Angling"/>): die Reuse, der Schwimmer mit dem Haken darunter und die Rute aus Gliedern. Die Rute
/// biegt sich im Spiel: Jedes Glied (<see cref="RodJoint"/>) sitzt am Ende des vorigen und kippt für sich.
/// </summary>
public static partial class Models
{
    /// <summary>Form in der Welt; null zeichnet den Kasten des Blocks.</summary>
    private static IReadOnlyList<ModelBox>? AnglingBlock(ushort id)
    {
        if (!Angling.IsTrap(id)) return null;
        var l = new List<ModelBox>();
        TrapShape(l, Angling.FillOf(id));
        return StoveTurn(Modern.FacingOf(id), Separate(l));
    }

    private static readonly Dictionary<ushort, IReadOnlyList<ModelBox>?> AnglingItemCache = new();

    /// <summary>Form in der Hand und im Symbol; null nimmt bei Blöcken die Form in der Welt, bei Gegenständen ein Klötzchen.</summary>
    private static IReadOnlyList<ModelBox>? AnglingItem(ushort id)
    {
        lock (Lock)
        {
            if (AnglingItemCache.TryGetValue(id, out var cached)) return cached;
            var l = new List<ModelBox>();
            if (Angling.RodOf(id) is { } rod)
            {
                if (rod.Look == RodLook.Stick) RodSmall(l);
                else RodSmallOf(l, rod.Look);
            }
            else if (id == ItemIds.Worm) WormShape(l, 8, 7.6f, 8, 0.8f);
            else if (Angling.BaitOf(id) is var bait && Angling.IsSpinner(bait)) SpinnerSmall(l, bait);
            return AnglingItemCache[id] = l.Count == 0 ? null : Separate(l);
        }
    }

    private static ModelBox AB(float x0, float y0, float z0, float x1, float y1, float z1, int tile, int end = -1) =>
        new(x0, y0, z0, x1, y1, z1, Angling.TileOf(tile), end < 0 ? -1 : Angling.TileOf(end));

    // ---------------- Reuse ----------------

    private const float TrapX = 8, TrapY = 6.6f, TrapRadius = 5.4f;
    private const int TrapRods = 10;

    /// <summary>Stab in der Wand eines Kegels um die Achse der Reuse (Z): von Halbmesser <paramref name="r0"/> bei z0 bis r1 bei z1, um <paramref name="around"/> Grad herum.</summary>
    private static ModelBox TrapRib(float z0, float r0, float z1, float r1, float half, float around, int tile)
    {
        float dz = z1 - z0, dr = r1 - r0, length = MathF.Sqrt(dz * dz + dr * dr), sin = -dr / length, cos = dz / length;
        float high = r0 * cos, along = -r0 * sin;
        return AB(TrapX - half, TrapY + high - half, z0 + along, TrapX + half, TrapY + high + half, z0 + along + length, tile, Angling.TileRodEnd)
            with { RotX = MathF.Atan2(sin, cos) * 180 / MathF.PI, RotZ = around, Ox = TrapX, Oy = TrapY, Oz = z0 };
    }

    /// <summary>Ein Bogen im Ring um die Achse, <paramref name="wide"/> Grad breit.</summary>
    private static ModelBox TrapArc(float r, float half, float z0, float z1, float around, float wide, int tile)
    {
        float w = r * MathF.Tan(wide / 2 * MathF.PI / 180) + 0.06f;
        return AB(TrapX - w, TrapY + r - half, z0, TrapX + w, TrapY + r + half, z1, tile) with { RotZ = around, Ox = TrapX, Oy = TrapY, Oz = z0 };
    }

    /// <summary>
    /// Liegender Korb aus Weiden: Längsruten, um die sich die Bänder abwechselnd innen und außen schlingen, vorn (−Z) ein dick gewundener Reif und
    /// die Kehle aus spitzen Stäben nach innen, hinten laufen die Ruten zusammen und sind verschnürt. Zwei Steine halten ihn am Grund, oben sitzt
    /// ein Bügel aus Schnur. Durch die Ruten sieht man Köder und Fische.
    /// </summary>
    private static void TrapShape(List<ModelBox> l, TrapFill fill)
    {
        const int wicker = Angling.TileWicker, rim = Angling.TileWickerRim, inner = Angling.TileWickerInside, cord = Angling.TileLine;
        const float step = 360f / TrapRods;
        for (int k = 0; k < TrapRods; k++)
        {
            float around = (k + 0.5f) * step;
            l.Add(TrapRib(1, TrapRadius, 12.2f, TrapRadius, 0.3f, around, wicker));
            l.Add(TrapRib(12.1f, TrapRadius, 15.4f, 0.9f, 0.27f, around, wicker));
            l.Add(TrapArc(TrapRadius, 0.5f, 0.5f, 1.35f, around, step, rim));
            // Bänder: neben jeder Rute mal außen, mal innen, das zweite genau umgekehrt
            for (int band = 0; band < 4; band++)
            {
                float z = 2.6f + band * 2.95f;
                for (int strand = 0; strand < 2; strand++)
                {
                    float r = TrapRadius + ((k + band + strand) % 2 == 0 ? 0.42f : -0.42f);
                    l.Add(TrapArc(r, 0.24f, z + strand * 0.62f, z + strand * 0.62f + 0.52f, k * step, step, strand == 0 ? rim : wicker));
                }
            }
            if (k % 2 == 0) l.Add(TrapRib(1.2f, TrapRadius - 0.6f, 7, 1.7f, 0.22f, around, inner)); // die Kehle: hinein ja, heraus nein
            if (k % 2 == 1) l.Add(TrapRib(1.2f, TrapRadius - 0.6f, 6.4f, 1.9f, 0.22f, around, inner));
        }
        // hinten verschnürt
        l.Add(AB(TrapX - 1.35f, TrapY - 1.35f, 14.1f, TrapX + 1.35f, TrapY + 1.35f, 14.6f, cord) with { RotZ = 45, Ox = TrapX, Oy = TrapY });
        l.Add(AB(TrapX - 1.2f, TrapY - 1.2f, 14.7f, TrapX + 1.2f, TrapY + 1.2f, 15.2f, cord));
        // Kufen und die zwei Steine, die ihn unten halten
        foreach (float z in (float[])[2.4f, 10.6f])
        {
            l.Add(AB(3.2f, 0, z, 12.8f, 0.8f, z + 1, rim, Angling.TileRodEnd));
            foreach (float x in (float[])[3.9f, 11.3f]) l.Add(AB(x, 0.7f, z + 0.2f, x + 0.8f, 2.3f, z + 0.8f, cord));
        }
        foreach (float x in (float[])[1.2f, 12.6f])
        {
            l.Add(AB(x, 0, 5, x + 2.2f, 1.7f, 8.6f, Angling.TileStone));
            l.Add(AB(x + 0.3f, 1.5f, 5.6f, x + 1.9f, 2.2f, 8, Angling.TileStone));
            l.Add(AB(x - 0.15f, -0.02f, 6.5f, x + 2.35f, 2.35f, 7, cord));
        }
        // Bügel
        float top = TrapY + TrapRadius;
        foreach (float z in (float[])[5.2f, 9.6f]) l.Add(AB(7.7f, top + 0.1f, z, 8.3f, top + 1.7f, z + 0.6f, cord));
        l.Add(AB(7.65f, top + 1.45f, 5, 8.35f, top + 2.05f, 10.4f, cord));

        if (fill < TrapFill.Baited) return;
        // der Köder in einem Netz an der Decke
        l.Add(AB(7.85f, 8.1f, 9.35f, 8.15f, top - 0.5f, 9.65f, cord));
        l.Add(AB(7.1f, 6.5f, 8.6f, 8.9f, 8, 10.4f, cord));
        l.Add(AB(7.4f, 8, 8.9f, 8.6f, 8.5f, 10.1f, cord));
        l.Add(AB(6.8f, 6.9f, 9, 7.4f, 7.5f, 9.6f, Angling.TileWorm));
        l.Add(AB(8.4f, 6.2f, 9.7f, 9.2f, 6.8f, 10.3f, Angling.TileWorm));
        if (fill < TrapFill.Some) return;
        TrapFish(l, 8.2f, 9.9f, 7.6f, -94, 6.8f); // dicht unter den oberen Ruten und zwischen zwei Bändern, dort sieht man ihn vom Ufer aus
        TrapFish(l, 7.8f, 4.1f, 10.9f, 78, 7);
        if (fill < TrapFill.Full) return;
        TrapFish(l, 7.9f, 9.8f, 10.95f, 87, 6.4f);
        TrapFish(l, 8.2f, 3.9f, 8.3f, 102, 6.8f);
        TrapFish(l, 8, 6.5f, 12.1f, -86, 6.6f);
    }

    /// <summary>Kleiner Fisch im Korb: heller Rumpf, damit er sich im Wasser abhebt, schmaler dunkler Rücken, rote Flossen, um <paramref name="yaw"/> Grad gedreht.</summary>
    private static void TrapFish(List<ModelBox> l, float x, float y, float z, float yaw, float length)
    {
        float h = length / 2, fat = length / 3.6f;
        ModelBox Part(float x0, float y0, float z0, float x1, float y1, float z1, int tile) =>
            AB(x + x0 * fat, y + y0 * fat, z + z0, x + x1 * fat, y + y1 * fat, z + z1, tile) with { RotY = yaw, Ox = x, Oy = y, Oz = z };
        l.Add(Part(-0.62f, -0.6f, -h * 0.72f, 0.62f, 0.5f, h * 0.55f, Angling.TileFishSide));
        l.Add(Part(-0.4f, 0.45f, -h * 0.6f, 0.4f, 0.72f, h * 0.45f, Angling.TileFishSide));
        l.Add(Part(-0.44f, -0.45f, -h, 0.44f, 0.36f, -h * 0.7f, Angling.TileFishSide)); // Kopf
        l.Add(Part(-0.13f, 0.65f, -h * 0.55f, 0.13f, 0.82f, h * 0.4f, Angling.TileFishBack));
        l.Add(Part(-0.5f, 0, -h * 0.9f, 0.5f, 0.2f, -h * 0.8f, Angling.TileFishBack)); // Augen
        l.Add(Part(-0.25f, -0.35f, h * 0.52f, 0.25f, 0.3f, h * 0.78f, Angling.TileFishSide));
        l.Add(Part(-0.12f, -0.75f, h * 0.74f, 0.12f, 0.75f, h * 1.05f, Angling.TileFloatCap)); // Schwanz und Rückenflosse rot
        l.Add(Part(-0.1f, 0.75f, -h * 0.2f, 0.1f, 1.25f, h * 0.25f, Angling.TileFloatCap));
    }

    // ---------------- Regenwurm ----------------

    /// <summary>Ein Regenwurm in Schlingen, um die Mitte (x, y, z): Ringe, der helle Gürtel, dünneres Schwanzende.</summary>
    private static void WormShape(List<ModelBox> l, float x, float y, float z, float scale)
    {
        // Punkte der Schlangenlinie in Pixeln um die Mitte
        ReadOnlySpan<(float X, float Y)> way = [(-5.6f, -1.6f), (-4.5f, 0.9f), (-2.7f, 2.2f), (-1.1f, 0.6f), (-0.6f, -1.7f), (0.9f, -3), (2.7f, -1.9f), (3.4f, 0.4f), (4.6f, 2.2f), (6.2f, 2.4f)];
        ReadOnlySpan<float> thick = [0.52f, 0.68f, 0.8f, 0.86f, 0.98f, 0.84f, 0.8f, 0.72f, 0.56f];
        for (int i = 0; i < thick.Length; i++)
        {
            var (a, b) = (way[i], way[i + 1]);
            float dx = (b.X - a.X) * scale, dy = (b.Y - a.Y) * scale, length = MathF.Sqrt(dx * dx + dy * dy), t = thick[i] * scale;
            float mx = x + a.X * scale, my = y + a.Y * scale;
            l.Add(AB(mx - t * 0.4f, my - t, z - t + (i % 2) * 0.15f, mx + length + t * 0.4f, my + t, z + t + (i % 2) * 0.15f, i == 4 ? Angling.TileWormBand : Angling.TileWorm)
                with { RotZ = MathF.Atan2(dy, dx) * 180 / MathF.PI, Ox = mx, Oy = my, Oz = z });
        }
    }

    // ---------------- Rute ----------------

    /// <summary>
    /// Glieder der Rute von der Faust bis zur Spitze und wie lang jedes ist (Pixel). Das erste ist der Griff: Es reicht so weit unter die Faust,
    /// wie <see cref="RodButt"/> sagt.
    /// </summary>
    public const int RodJoints = 10;
    public const float RodJointLength = 3.5f, RodButt = 5.5f;

    /// <summary>Wo am zweiten Glied das Wickelholz sitzt (Pixel im Glied, die Achse liegt quer).</summary>
    public static readonly (float Y, float Z) RodWinderAt = (1.7f, -1.9f);

    private static float RodRadius(int joint) => 0.86f - joint * 0.058f;

    /// <summary>Von Natur aus krumm: So schief wächst dieses Glied aus dem vorigen (Grad um X und um Z).</summary>
    public static (float X, float Z) RodCrook(int joint) => joint switch { 2 => (2.5f, -3), 3 => (-1.5f, 3.5f), 5 => (2, 3), 6 => (-3, -4), 8 => (1.5f, 2.5f), _ => (0, 0) };

    /// <summary>
    /// Ein Glied: von seinem Gelenk im Ursprung nach oben (+Y), die Schnur läuft an der Unterseite (−Z). Rinde mit Astknoten, der Griff mit
    /// Bast umwickelt, je zweites Glied eine Schlaufe für die Schnur.
    /// </summary>
    public static IReadOnlyList<ModelBox> RodJoint(int joint)
    {
        var l = new List<ModelBox>();
        const int wood = Angling.TileRodWood, bind = Angling.TileBinding, cord = Angling.TileLine;
        float r = RodRadius(joint), y0 = joint == 0 ? -RodButt : -0.25f, y1 = RodJointLength;
        void Round(float from, float to, float radius, int tile, int end = -1)
        {
            float c = radius * 0.6f;
            l.Add(AB(-radius, from, -c, radius, to, c, tile, end));
            l.Add(AB(-c, from + 0.03f, -radius, c, to - 0.03f, radius, tile, end));
        }
        // Die Schnittfläche nur ganz unten: Oben schaute sie als heller Rand unter dem dünneren nächsten Glied hervor
        Round(y0, joint == 0 ? y0 + 0.6f : y1, r, wood, joint is 0 or RodJoints - 1 ? Angling.TileRodEnd : -1);
        if (joint == 0) Round(y0 + 0.55f, y1, r - 0.02f, wood);
        switch (joint)
        {
            case 0:
                for (int k = 0; k < 5; k++) Round(-3.7f + k * 0.92f, -2.95f + k * 0.92f, r + 0.2f + (k % 2) * 0.07f, bind);
                break;
            case 1: // Lager des Wickelholzes
                l.Add(AB(-0.5f, RodWinderAt.Y - 0.45f, RodWinderAt.Z - 0.25f, 0.5f, RodWinderAt.Y + 0.45f, -0.4f, wood, Angling.TileRodEnd));
                Round(RodWinderAt.Y - 1.25f, RodWinderAt.Y - 0.65f, r + 0.16f, bind);
                Round(RodWinderAt.Y + 0.65f, RodWinderAt.Y + 1.25f, r + 0.16f, bind);
                break;
            case 3: // Stümpfe abgeschnittener Zweige
                l.Add(AB(r * 0.3f, 0.9f, -0.28f, r + 0.75f, 1.45f, 0.28f, wood, Angling.TileRodEnd) with { RotZ = 38, Ox = 0, Oy = 1.2f });
                break;
            case 6:
                l.Add(AB(-r - 0.6f, 1.2f, -0.22f, -r * 0.3f, 1.65f, 0.22f, wood, Angling.TileRodEnd) with { RotZ = -40, Ox = 0, Oy = 1.4f });
                break;
        }
        if (joint > 1 && joint % 2 == 0) // Schlaufe aus Bast
        {
            Round(1.5f, 2.15f, r + 0.13f, bind);
            l.Add(AB(-0.24f, 1.62f, -r - 0.62f, 0.24f, 2.03f, -r, bind));
        }
        if (joint == RodJoints - 1)
        {
            Round(y1 - 0.9f, y1 - 0.35f, r + 0.15f, bind);
            l.Add(AB(-0.2f, y1 - 0.75f, -r - 0.5f, 0.2f, y1 - 0.42f, -r, bind));
        }
        if (joint > 0) // die Schnur an der Rute entlang
        {
            float z = -r - 0.32f, from = joint == 1 ? RodWinderAt.Y + 0.3f : -0.2f;
            l.Add(AB(-0.09f, from, z - 0.09f, 0.09f, y1 + 0.1f, z + 0.09f, cord));
        }
        return Separate(l);
    }

    /// <summary>Das Wickelholz um seine Achse (X): ein gekerbtes Brettchen, darauf die Schnur, am Rand der Zapfen zum Drehen.</summary>
    public static IReadOnlyList<ModelBox> RodWinder => field ??= Separate(
    [
        AB(-0.3f, -2.1f, -0.62f, 0.3f, 2.1f, 0.62f, Angling.TileRodWood, Angling.TileRodEnd),
        AB(-0.34f, 1.35f, -0.95f, 0.34f, 2.02f, 0.95f, Angling.TileRodWood), AB(-0.34f, -2.02f, -0.95f, 0.34f, -1.35f, 0.95f, Angling.TileRodWood),
        AB(-0.62f, -1.3f, -0.78f, 0.62f, 1.3f, 0.78f, Angling.TileLine), AB(-0.76f, -0.95f, -0.6f, 0.76f, 0.95f, 0.6f, Angling.TileLine),
        AB(0.3f, 1.5f, -0.22f, 1.7f, 1.94f, 0.22f, Angling.TileBinding, Angling.TileRodEnd),
    ]);

    /// <summary>Als Gegenstand: die ganze Rute schräg über das Feld, dicker als in der Hand, die Schnur hängt mit Schwimmer und Haken von der Spitze.</summary>
    private static void RodSmall(List<ModelBox> l)
    {
        const float turn = -42, shrink = 0.5f, fat = 0.86f;
        float at = 0;
        var straight = new List<ModelBox>();
        for (int j = 0; j < RodJoints; j++)
        {
            foreach (var b in RodJoint(j))
                if (b.RotZ == 0) straight.Add(b with { Y0 = b.Y0 + at, Y1 = b.Y1 + at });
            at += RodJointLength;
        }
        straight.AddRange(RodWinder.Select(b => b with
        {
            Y0 = b.Y0 + RodJointLength + RodWinderAt.Y, Y1 = b.Y1 + RodJointLength + RodWinderAt.Y, Z0 = b.Z0 + RodWinderAt.Z, Z1 = b.Z1 + RodWinderAt.Z,
        }));
        float middle = (at - RodButt) / 2;
        foreach (var b in straight) // die Unterseite mit der Schnur zeigt im Symbol nach rechts unten
            l.Add(b with
            {
                X0 = 8 - b.Z1 * fat, X1 = 8 - b.Z0 * fat, Z0 = 8 + b.X0 * fat, Z1 = 8 + b.X1 * fat,
                Y0 = 8 + (b.Y0 - middle) * shrink, Y1 = 8 + (b.Y1 - middle) * shrink, RotZ = turn, Ox = 8, Oy = 8, Oz = 8,
            });
        // Spitze: (at − middle) · shrink über der Mitte, um turn gekippt
        float reach = (at - middle) * shrink, tipX = 8 + reach * MathF.Sin(-turn * MathF.PI / 180), tipY = 8 + reach * MathF.Cos(turn * MathF.PI / 180);
        l.Add(AB(tipX - 0.14f, tipY - 8.2f, 7.86f, tipX + 0.14f, tipY - 0.2f, 8.14f, Angling.TileLine));
        l.Add(AB(tipX - 0.75f, tipY - 5.6f, 7.25f, tipX + 0.75f, tipY - 3.9f, 8.75f, Angling.TileCork));
        l.Add(AB(tipX - 0.6f, tipY - 3.9f, 7.4f, tipX + 0.6f, tipY - 3.3f, 8.6f, Angling.TileFloatCap));
        l.Add(AB(tipX - 0.22f, tipY - 9.4f, 7.78f, tipX + 0.22f, tipY - 8, 8.22f, Angling.TileHook));
        l.Add(AB(tipX - 1.2f, tipY - 9.7f, 7.8f, tipX + 0.2f, tipY - 9.3f, 8.2f, Angling.TileHook));
        l.Add(AB(tipX - 1.4f, tipY - 9.5f, 7.79f, tipX - 1, tipY - 8.6f, 8.21f, Angling.TileHook));
    }

    // ---------------- Schwimmer und Haken ----------------

    /// <summary>So hoch über der Wasserfläche ist die Schnur am Schwimmer festgemacht, und so tief unter ihr hängt der Haken (Pixel).</summary>
    public const float FloatEye = 1.9f, HookDepth = 10.5f;

    /// <summary>Der Schwimmer, Ursprung auf der Wasserfläche: Körper aus Kork, rot gestrichene Kappe, eine Gänsefeder, die man von weitem sieht, unten ein Kiel.</summary>
    public static IReadOnlyList<ModelBox> Float => field ??= Separate(
    [
        AB(-1.1f, -1.9f, -1.1f, 1.1f, -1.1f, 1.1f, Angling.TileCork), AB(-1.55f, -1.2f, -1.55f, 1.55f, 0.5f, 1.55f, Angling.TileCork),
        AB(-1.8f, -0.85f, -1.05f, 1.8f, 0.2f, 1.05f, Angling.TileCork), AB(-1.05f, -0.86f, -1.8f, 1.05f, 0.21f, 1.8f, Angling.TileCork),
        AB(-1.3f, 0.45f, -1.3f, 1.3f, 1.2f, 1.3f, Angling.TileFloatCap), AB(-0.8f, 1.15f, -0.8f, 0.8f, 1.75f, 0.8f, Angling.TileFloatCap),
        AB(-0.4f, 1.7f, -0.4f, 0.4f, 2.15f, 0.4f, Angling.TileBinding),
        AB(-0.3f, -3.4f, -0.3f, 0.3f, -1.8f, 0.3f, Angling.TileRodWood, Angling.TileRodEnd), AB(-0.42f, -2.5f, -0.42f, 0.42f, -2.1f, 0.42f, Angling.TileBinding),
        // die Feder: Kiel, beide Fahnen, oben gefärbt
        AB(-0.14f, 1.7f, -0.14f, 0.14f, 8.6f, 0.14f, Angling.TileFeather),
        AB(0.1f, 3, -0.11f, 0.95f, 6.1f, 0.11f, Angling.TileFeather), AB(-0.75f, 3.4f, -0.1f, -0.1f, 6.1f, 0.1f, Angling.TileFeather),
        AB(0.1f, 6.1f, -0.12f, 0.8f, 8.1f, 0.12f, Angling.TileFeatherTip), AB(-0.6f, 6.1f, -0.13f, -0.1f, 8.4f, 0.13f, Angling.TileFeatherTip),
    ]);

    /// <summary>Unter dem Schwimmer: die Schnur, der Haken aus Knochen und was daran steckt, Ursprung auf der Wasserfläche.</summary>
    public static IReadOnlyList<ModelBox> HookWith(BaitKind bait)
    {
        const float y = -HookDepth;
        var l = new List<ModelBox>
        {
            AB(-0.09f, y + 1.2f, -0.09f, 0.09f, -3.2f, 0.09f, Angling.TileLine),
            AB(-0.2f, y - 0.5f, -0.2f, 0.2f, y + 1.3f, 0.2f, Angling.TileHook), AB(-0.2f, y - 0.8f, -0.22f, 1.1f, y - 0.4f, 0.22f, Angling.TileHook),
            AB(0.8f, y - 0.6f, -0.18f, 1.15f, y + 0.4f, 0.18f, Angling.TileHook), AB(0.5f, y + 0.1f, -0.13f, 0.85f, y + 0.35f, 0.13f, Angling.TileHook),
        };
        switch (bait)
        {
            case BaitKind.Worm: WormShape(l, 0.4f, y - 0.8f, 0.05f, 0.3f); break;
            case BaitKind.Dough:
                l.Add(AB(-0.7f, y - 1.5f, -0.75f, 0.9f, y - 0.1f, 0.75f, Angling.TileDough));
                l.Add(AB(-0.45f, y - 1.75f, -0.5f, 0.65f, y + 0.15f, 0.5f, Angling.TileDough));
                break;
            case BaitKind.StinkMeat or BaitKind.StinkDough: // ein Klumpen mit Fenchel darin
                l.Add(AB(-0.75f, y - 1.6f, -0.7f, 0.95f, y - 0.1f, 0.7f, bait == BaitKind.StinkDough ? Angling.TileDough : Angling.TileMeat));
                l.Add(AB(-0.3f, y - 1.9f, -0.35f, 0.5f, y - 1.5f, 0.35f, Angling.TileWorm));
                break;
            case BaitKind.Meat:
                l.Add(AB(-0.8f, y - 2, -0.55f, 1, y - 0.1f, 0.55f, Angling.TileMeat));
                l.Add(AB(-0.5f, y - 2.5f, -0.35f, 0.5f, y - 1.9f, 0.4f, Angling.TileMeat));
                break;
            case BaitKind.SmallFish: TrapFish(l, 0.35f, y - 0.9f, 0, 70, 3.4f); break;
            case BaitKind.Spinner or BaitKind.BronzeSpinner: return SpinnerShape(bait);
        }
        return Separate(l);
    }

    // ---------------- Netze für das Spiel ----------------

    /// <summary>Netz aus Teilen der Angel in Blöcken, Ursprung wie bei den Teilen; Licht stellt das Spiel je Stück.</summary>
    public static MeshData AnglingMesh(IReadOnlyList<ModelBox> boxes)
    {
        var m = new MeshData();
        Emit(m, boxes, 0, 0, 0, 1, 0);
        return m;
    }

    /// <summary>
    /// Die Angelschnur von <paramref name="from"/> (Rutenspitze) nach <paramref name="to"/>, in der Mitte <paramref name="sag"/> Blöcke
    /// durchhängend; auf dem Wasser (<paramref name="floor"/>) bleibt sie liegen. Vorn und hinten verschieden dick, dicht vor dem Auge wirkte
    /// sie sonst wie ein Balken.
    /// </summary>
    public static void EmitLine(MeshData m, Vec3d from, Vec3d to, double sag, double floor, BlockPos origin, (float Sky, float Block) lightFrom,
        (float Sky, float Block) lightTo, float halfFrom, float halfTo)
    {
        const int steps = 18;
        Vec3d At(int i)
        {
            double t = i / (double)steps;
            var p = from + (to - from) * t;
            double y = p.Y - sag * 4 * t * (1 - t);
            return p with { Y = i is 0 or steps ? p.Y : System.Math.Max(y, System.Math.Min(floor, p.Y)) };
        }
        var flat = new Vec3d(to.X - from.X, 0, to.Z - from.Z);
        double run = flat.Length;
        var side = run < 1e-3 ? new Vec3d(1, 0, 0) : new Vec3d(-flat.Z / run, 0, flat.X / run);
        for (int i = 0; i < steps; i++)
        {
            var (p, q) = (At(i), At(i + 1));
            var along = (q - p).Normalized();
            var up = new Vec3d(side.Y * along.Z - side.Z * along.Y, side.Z * along.X - side.X * along.Z, side.X * along.Y - side.Y * along.X);
            if (up.Y < 0) up *= -1;
            foreach (var (n, u) in ((Vec3d, Vec3d)[])[(up, side), (side, up), (up * -1, side), (side * -1, up)])
            {
                int b = m.VertexCount;
                float shade = Shade((float)n.X, (float)n.Y, (float)n.Z);
                foreach (var (end, s, v) in ((Vec3d, int, int)[])[(p, -1, 0), (p, 1, 0), (q, 1, 1), (q, -1, 1)])
                {
                    float t = (i + v) / (float)steps, half = halfFrom + (halfTo - halfFrom) * t;
                    var c = end + n * half + u * (s * half);
                    Vertex(m, (float)(c.X - origin.X), (float)(c.Y - origin.Y), (float)(c.Z - origin.Z), ((float)n.X, (float)n.Y, (float)n.Z), s < 0 ? 0.42f : 0.58f, v,
                        Angling.TileOf(Angling.TileLine), shade, lightFrom.Sky + (lightTo.Sky - lightFrom.Sky) * t, lightFrom.Block + (lightTo.Block - lightFrom.Block) * t);
                }
                foreach (int k in (int[])[0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2]) m.Indices.Add(b + k); // beide Umläufe, wie beim Draht
            }
        }
    }
}
