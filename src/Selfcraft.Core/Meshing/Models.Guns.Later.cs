using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Waffen ab der Industrie. Was sich an ihnen bewegt, hängt an <see cref="GunLook.Open"/>: Trommel schwenkt links heraus, Läufe kippen, Hebel, Kammerstängel,
/// Vorderschaft und Schlitten fahren hin und her. Alle Maße in Pixeln ab dem hinteren Ende des Laufs.
/// </summary>
public static partial class Models
{
    private static int Blued => Gt(WeaponBench.TileBlued);
    private static int Ground => Gt(WeaponBench.TileSteel);
    private static int Matte => Gt(WeaponBench.TileDark);
    private static int Silver => Gt(WeaponBench.TileStainless);
    private static int Bright => Gt(WeaponBench.TileBright);
    private static int Hole => Gt(WeaponBench.TileBore);
    private static int Hide => Gt(WeaponBench.TileLeather);

    // ---------------- Bewegung ----------------

    /// <summary>Alles Folgende sitzt an den Läufen und kippt mit ihnen, soweit die Waffe offen steht.</summary>
    private static void Tipped(GunPen g, PartPose p)
    {
        if (p.Form is not { Tips: { Angle: not 0 } t }) return;
        (g.Tip, g.HingeY, g.HingeZ) = (t.Angle * p.Open, p.Form.Breech + t.Y, p.Form.Axis + t.Z);
    }

    /// <summary>Was an einem Schlitten oder Vorderschaft sitzt, fährt mit ihm.</summary>
    private static void MoveWithAction(GunPen g, PartPose p, PartSlot slot)
    {
        ushort gun = p.Look.Build.Gun;
        if (slot == PartSlot.Sight && gun == ItemIds.ModernPistol) g.Y -= SlideWay * p.Open;
        if (slot == PartSlot.Forend && gun == ItemIds.PumpShotgun) g.Y -= PumpWay * p.Open;
    }

    /// <summary>So weit (Pixel) fahren Schlitten, Vorderschaft und Verschluss zurück.</summary>
    private const float SlideWay = 1.9f, PumpWay = 2.7f, BoltWay = 2.5f;

    /// <summary>Ein Punkt am Unterhebel, wenn er so weit offen steht: Er schwenkt um den Bolzen am Gehäuse.</summary>
    private static (float Y, float Z) LeverAt(float y, float z, float open)
    {
        var (s, c) = MathF.SinCos(open * 62 * MathF.PI / 180);
        return (-1.4f + (y + 1.4f) * c - (z + 1.6f) * s, -1.6f + (y + 1.4f) * s + (z + 1.6f) * c);
    }

    /// <summary>Der Knauf des Kammerstängels, ab seinem Platz am Verschluss: erst hebt er sich, dann fährt er zurück.</summary>
    private static (float X, float Y, float Z) BoltKnob(float open)
    {
        var (s, c) = MathF.SinCos((-38 + 76 * System.Math.Clamp(open / 0.3f, 0, 1)) * MathF.PI / 180);
        return (2.1f * c, -0.3f - System.Math.Clamp((open - 0.3f) / 0.7f, 0, 1) * BoltWay, 2.1f * s);
    }

    /// <summary>Wo der Kammerstängel an dieser Waffe sitzt (ab dem hinteren Ende des Laufs).</summary>
    private static float BoltAt(ushort gun) => gun == ItemIds.PrecisionRifle ? -5.0f : -3.2f;

    /// <summary>So hoch über seinem Fuß schaut man durch ein Visier.</summary>
    private static float SightHeight(ushort sight) => sight switch
    {
        ItemIds.RedDot => 0.75f,
        ItemIds.FlipSight => 1.2f,
        ItemIds.Scope4 => 0.92f,
        ItemIds.Scope8 => 1.12f,
        _ => 1.1f,
    };

    /// <summary>Ein loses Teil sieht aus wie an der Waffe, für die es gemacht ist; nur das, was dort anders aussieht als sonst, steht hier.</summary>
    private static GunForm? LooseForm(ushort item) => item switch
    {
        ItemIds.FoldingStock or ItemIds.FrameStock => GunForms[ItemIds.AssaultRifle],
        >= ItemIds.DoubleBarrel0 and < ItemIds.DoubleBarrel0 + 3 => null,
        _ => null,
    };

    // ---------------- Bausteine ----------------

    /// <summary>Quader zwischen zwei Punkten in der Ebene quer zum Lauf (X, Z), etwa ein Kammerstängel.</summary>
    private static void Across(GunPen g, float x0, float z0, float x1, float z1, float y, float thick, int tile)
    {
        float dx = x1 - x0, dz = z1 - z0;
        g.Turned((x0 + x1) / 2, y, (z0 + z1) / 2, MathF.Sqrt(dx * dx + dz * dz), thick, thick, 0, -MathF.Atan2(dz, dx) * 180 / MathF.PI, tile);
    }

    /// <summary>
    /// Trommel: ein Kern und je Kammer ein Wulst, um die eigene Achse gedreht. Steht sie offen, sieht man von hinten in die Kammern: Patronen, leere Hülsen
    /// oder nichts.
    /// </summary>
    private static void Drum(GunPen g, float y0, float y1, float cx, float cz, float r, int chambers, float turn, GunLook look, int tile)
    {
        float at = r * 0.58f, rib = r * 0.8f, middle = (y0 + y1) / 2, length = y1 - y0;
        g.Turned(cx, middle, cz, r * 1.35f, length - 0.1f, r * 1.35f, 0, turn, tile);
        for (int i = 0; i < chambers; i++)
        {
            float angle = turn + 360f * i / chambers;
            var (s, c) = MathF.SinCos(angle * MathF.PI / 180);
            g.Turned(cx + s * at, middle, cz + c * at, rib, length - 0.02f * i, rib, 0, angle, tile);
            if (look.Open == 0) continue;
            int inside = i < look.Filled + look.Spent ? Gt(WeaponBench.TileBrass) : Hole;
            g.Turned(cx + s * at, y0 - 0.03f, cz + c * at, rib * 0.72f, 0.12f, rib * 0.72f, 0, angle, inside);
            if (i < look.Filled + look.Spent) g.Turned(cx + s * at, y0 - 0.1f, cz + c * at, rib * 0.26f, 0.08f, rib * 0.26f, 0, angle, i < look.Filled ? Gt(WeaponBench.TileCopper) : Hole);
        }
    }

    /// <summary>Schulterkappe; nur am Holzschaft, die anderen Schäfte haben ihre eigene.</summary>
    private static void ButtPlate(GunPen g, PartPose p, int tile)
    {
        if (p.Look.Build[PartSlot.Stock].Item == ItemIds.RifleStock) ButtPlate(g, tile);
    }

    /// <summary>Kimme hinten und Korn vorn.</summary>
    private static void IronSights(GunPen g, float rear, float front, float z, int tile, float post = 0.42f, float high = -1)
    {
        RearSight(g, rear, z, tile);
        float at = high >= 0 ? high : z;
        g.B(-0.1f, front, at, 0.1f, front + 0.5f, at + post, tile);
    }

    private static void RearSight(GunPen g, float y, float z, int tile)
    {
        g.B(-0.34f, y, z, 0.34f, y + 0.3f, z + 0.18f, tile);
        g.Both(0.12f, y + 0.02f, z + 0.12f, 0.34f, y + 0.28f, z + 0.4f, tile);
    }

    /// <summary>Schiene mit Kerben.</summary>
    private static void Rail(GunPen g, float y0, float y1, float z, int tile, float half = 0.4f)
    {
        g.B(-half * 0.8f, y0, z, half * 0.8f, y1, z + 0.14f, tile);
        for (float y = y0 + 0.1f; y + 0.3f < y1; y += 0.62f) g.B(-half, y, z + 0.1f, half, y + 0.34f, z + 0.3f, tile);
    }

    /// <summary>Griff unter dem Gehäuse, nach hinten geneigt; hier liegt die rechte Hand (0, <see cref="ToolGrip"/>).</summary>
    private static void PistolGrip(GunPen g, PartPose p, int tile, int cap)
    {
        float y = ToolGrip - p.Form!.Breech, z = -p.Form.Axis;
        g.Strip(-0.56f, 0.56f, y + 0.75f, z + 0.9f, y - 0.75f, z - 2.5f, 1.25f, tile);
        g.Strip(-0.44f, 0.44f, y + 0.72f, z + 0.9f, y - 0.78f, z - 2.45f, 1.5f, tile);
        g.Strip(-0.6f, 0.6f, y - 0.68f, z - 2.3f, y - 0.85f, z - 2.7f, 1.45f, cap);
    }

    /// <summary>Abzug und Bügel vor dem Griff.</summary>
    private static void GuardAhead(GunPen g, float y, float z, int tile)
    {
        g.B(-0.12f, y + 0.55f, z - 0.95f, 0.12f, y + 0.8f, z + 0.1f, Bright);
        g.B(-0.2f, y - 0.1f, z - 1.3f, 0.2f, y + 1.7f, z - 1.1f, tile);
        g.B(-0.22f, y + 1.55f, z - 1.25f, 0.22f, y + 1.78f, z + 0.1f, tile);
    }

    /// <summary>Hölzerner Kolben und Griff für Waffen, die ihr Gehäuse über der Hand haben.</summary>
    private static void WoodenButt(GunPen g, PartPose p)
    {
        int wood = p.Wood;
        float y = ToolGrip - p.Form!.Breech, z = -p.Form.Axis;
        // Griff, aus einem Stück mit dem Kolben
        g.Strip(-0.6f, 0.6f, y + 0.6f, z + 0.8f, y - 0.9f, z - 2.3f, 1.35f, wood);
        g.Strip(-0.46f, 0.46f, y + 0.58f, z + 0.8f, y - 0.92f, z - 2.2f, 1.6f, wood);
        g.Strip(-0.66f, 0.66f, y - 0.6f, z + 0.9f, y - 7.4f, z + 0.1f, 1.7f, wood);
        g.Strip(-0.5f, 0.5f, y - 0.6f, z + 1.05f, y - 7.4f, z + 0.25f, 1.9f, wood);
        g.Strip(-0.64f, 0.64f, y - 3.4f, z - 0.3f, y - 7.4f, z - 1.5f, 1.7f, wood);
        g.B(-0.7f, y - 7.8f, z - 2.3f, 0.7f, y - 7.35f, z + 1.05f, Matte);
    }

    // ---------------- Industrie: Grundkörper ----------------

    private static void RevolverBody(GunPen g, PartPose p) => RevolverFrame(g, p, 1, 6, Blued, Ground);

    private static void HeavyRevolverBody(GunPen g, PartPose p) => RevolverFrame(g, p, 1.16f, 5, Ground, Blued);

    /// <summary>Rahmen, Trommel, Hahn und Abzug eines Revolvers; <paramref name="k"/> macht ihn dicker.</summary>
    private static void RevolverFrame(GunPen g, PartPose p, float k, int chambers, int tile, int drum)
    {
        float r = 1.1f * k, low = -0.62f * k, back = -2.7f * k, open = p.Open;
        g.Step = 1;
        // Rahmen: Brücke oben, Steg unten, vorn das Lager des Laufs, hinten der Stoßboden
        float top = low + r + 0.06f, floor = low - r - 0.08f;
        g.B(-0.42f, back - 0.4f, top, 0.42f, 0.3f, top + 0.36f, tile);
        g.B(-0.5f, back - 0.4f, floor - 0.34f, 0.5f, 0.3f, floor, tile);
        g.B(-0.56f * k, -0.16f, floor - 0.3f, 0.56f * k, 0.42f, top + 0.3f, tile);
        g.B(-0.8f * k, back - 0.62f, low - r * 0.8f, 0.8f * k, back - 0.06f, top + 0.05f, tile);
        g.B(-0.52f, back - 1.5f, floor - 0.2f, 0.52f, back - 0.5f, top - 0.1f, tile);
        g.Strip(-0.5f, 0.5f, back - 1.0f, top - 0.35f, back - 2.3f, floor + 0.35f, 0.7f, tile);
        // Trommel, sie schwenkt nach links unten heraus
        float cx = -2.3f * k * open, cz = low - 0.75f * k * open;
        if (open > 0)
        {
            Across(g, 0, floor - 0.1f, cx, cz, 0.05f, 0.34f, tile);
            g.Round(-0.2f, 1.6f, 0.16f, Bright, cx, cz);
        }
        Drum(g, back, -0.22f, cx, cz, r, chambers, p.Look.Turn * 90f / chambers, p.Look, drum);
        g.Step = 2;
        // Hahn: gespannt liegt er weit zurückgeklappt, unter der Linie über Kimme und Korn
        float hy = back - 0.95f, hz = top - 0.45f;
        var (hammerY, hammerZ, spurY, spurZ) = p.Look.Ready ? (hy - 1.0f, hz + 0.18f, hy - 1.75f, hz + 0.3f) : (hy + 0.05f, hz + 0.72f, hy - 0.6f, hz + 0.95f);
        g.Strip(-0.16f, 0.16f, hy, hz - 0.5f, hammerY, hammerZ, 0.42f, Bright);
        g.Strip(-0.24f, 0.24f, hammerY, hammerZ, spurY, spurZ, 0.22f, Bright);
        // Abzug und Bügel
        float ty = back - 0.1f;
        g.Strip(-0.13f, 0.13f, ty, floor - 0.2f, ty + 0.15f, floor - 1.15f, 0.26f, Bright);
        g.B(-0.2f, ty - 0.95f, floor - 1.62f, 0.2f, ty + 1.1f, floor - 1.42f, tile);
        g.B(-0.22f, ty + 0.95f, floor - 1.55f, 0.22f, ty + 1.18f, floor - 0.2f, tile);
        g.B(-0.36f, back - 0.3f, top + 0.3f, 0.36f, back + 0.1f, top + 0.42f, tile); // Kimme mit Kerbe
        g.Both(0.13f, back - 0.28f, top + 0.4f, 0.36f, back + 0.08f, top + 0.6f, tile);
        g.Disc(0.5f, 0.62f, back - 1.0f, low + 0.1f, 0.2f, Bright); // Schraube
    }

    /// <summary>Doppelflinte: Verschlusskasten mit zwei Hähnen außen, zwei Abzüge; die Läufe kippen an seinem vorderen Ende ab.</summary>
    private static void DoubleShotgunBody(GunPen g, PartPose p)
    {
        g.Step = 1;
        g.B(-0.98f, -3.3f, -1.25f, 0.98f, -0.12f, 0.35f, Ground);
        g.B(-0.8f, -3.2f, -1.4f, 0.8f, -0.05f, 0.62f, Ground);
        g.B(-0.86f, -0.15f, -1.5f, 0.86f, 0.9f, -0.75f, Ground);
        g.Disc(-0.95f, 0.95f, 0.7f, -1.1f, 0.3f, Bright);
        g.Strip(-0.2f, 0.2f, -3.0f, 0.72f, -4.6f, 0.45f, 0.2f, Bright); // Öffnungshebel
        // außen zwei Hähne
        foreach (float x in (float[])[-0.78f, 0.78f])
        {
            var (tip, high) = p.Look.Ready ? (-3.75f, 0.36f) : (-2.55f, 0.8f);
            g.Strip(x - 0.15f, x + 0.15f, -2.9f, -0.1f, tip, high, 0.34f, Bright);
            g.Strip(x - 0.19f, x + 0.19f, tip, high - 0.05f, tip - 0.5f, high + 0.16f, 0.2f, Bright);
        }
        g.Step = 2;
        g.B(-0.12f, -4.3f, -2.3f, 0.12f, -4.05f, -1.3f, Bright);
        g.B(-0.12f, -3.4f, -2.3f, 0.12f, -3.15f, -1.3f, Bright);
        g.B(-0.24f, -5.0f, -2.75f, 0.24f, -2.4f, -2.52f, Ground);
        g.B(-0.24f, -2.6f, -2.6f, 0.24f, -2.36f, -1.3f, Ground);
        g.B(-0.24f, -5.05f, -2.7f, 0.24f, -4.82f, -1.5f, Ground);
        ButtPlate(g, p, Matte);
        // Patronen in den offenen Läufen
        if (p.Look.Open == 0) return;
        Tipped(g, p);
        for (int i = 0; i < 2; i++)
        {
            float x = i == 0 ? -0.58f : 0.58f;
            bool full = i < p.Look.Filled, brass = i < p.Look.Filled + p.Look.Spent;
            g.Round(-0.32f, 0.02f, 0.42f, brass ? Gt(WeaponBench.TileBrass) : Hole, x);
            if (brass) g.B(x - 0.12f, -0.42f, -0.12f, x + 0.12f, -0.28f, 0.12f, full ? Gt(WeaponBench.TileCopper) : Hole);
        }
        g.Tip = 0;
    }

    /// <summary>Unterhebelbüchse: blankes Gehäuse, Röhre unter dem Lauf, der Bügel ist zugleich der Hebel.</summary>
    private static void LeverRifleBody(GunPen g, PartPose p)
    {
        int brass = Gt(WeaponBench.TileBrass);
        float open = p.Open;
        g.Step = 1;
        g.B(-0.98f, -3.6f, -1.55f, 0.98f, 0.1f, 0.5f, brass);
        g.B(-0.7f, -3.5f, -1.7f, 0.7f, 0, 0.78f, brass);
        g.Round(0, p.Barrel - 1.4f, 0.42f, Blued, z: -1.12f);
        g.Round(p.Barrel - 1.5f, p.Barrel - 1.1f, 0.5f, brass, z: -1.12f);
        g.B(0.95f, -2.2f, -1.1f, 1.04f, -0.7f, -0.55f, Hole); // Ladeklappe
        g.B(0.98f, -2.25f, -0.62f, 1.08f, -0.65f, -0.45f, Bright);
        // Verschluss oben, fährt nach hinten heraus
        g.B(-0.4f, -3.3f - 2 * open, 0.6f, 0.4f, -1.0f - 2 * open, 0.98f, Bright);
        if (open > 0.3f) g.B(-0.36f, -1.0f - 2 * open, 0.72f, 0.36f, -0.9f, 0.84f, Hole);
        // Hahn: gespannt liegt er zurückgeklappt, damit Kimme und Korn frei sind
        var (tip, high) = p.Look.Ready || open > 0.3f ? (-4.75f, 0.3f) : (-3.9f, 0.92f);
        g.Strip(-0.18f, 0.18f, -3.6f, 0, tip, high, 0.4f, Bright);
        g.Strip(-0.22f, 0.22f, tip, high, tip - 0.6f, high + 0.2f, 0.22f, Bright);
        g.Step = 2;
        // Bügel mit der Schlaufe für die Hand, um den Bolzen am Gehäuse geschwenkt
        void Bar(float y0, float z0, float y1, float z1)
        {
            var (a, b) = LeverAt(y0, z0, open);
            var (d, e) = LeverAt(y1, z1, open);
            g.Strip(-0.24f, 0.24f, a, b, d, e, 0.26f, brass);
        }
        Bar(-1.3f, -1.6f, -2.2f, -2.75f);
        Bar(-2.2f, -2.75f, -6.7f, -3.35f);
        Bar(-6.7f, -3.35f, -7.0f, -2.3f);
        Bar(-7.0f, -2.35f, -3.7f, -1.85f);
        g.B(-0.12f, -2.9f, -2.5f, 0.12f, -2.65f, -1.6f, Bright);
        float end = p.Barrel * p.Forend;
        Band(g, end - 0.8f, 0.55f, brass);
        ButtPlate(g, p, brass);
    }

    // ---------------- Strom: Grundkörper ----------------

    /// <summary>Kammerstängel: hebt sich, dann fährt der Zylinder zurück.</summary>
    private static void BoltHandle(GunPen g, float y, float open, float r, bool ready)
    {
        var knob = BoltKnob(open);
        float back = -0.3f - knob.Y;
        g.Round(y - 0.9f - back, y + 2.4f - back, r, Bright);
        g.Round(y - (ready ? 1.75f : 1.45f) - back, y - 0.85f - back, r * 0.8f, Blued); // Schlagbolzen
        Across(g, 0.3f, 0, 0.9f * knob.X, 0.9f * knob.Z, y + knob.Y, 0.32f, Bright);
        g.Round(y + knob.Y - 0.32f, y + knob.Y + 0.32f, 0.36f, Bright, knob.X, knob.Z);
    }

    private static void BoltRifleBody(GunPen g, PartPose p)
    {
        g.Step = 1;
        g.Round(-3.7f, 0.5f, 0.64f, Blued);
        g.B(-0.86f, -3.5f, -1.0f, 0.86f, 0.4f, -0.35f, Blued);
        g.B(0.3f, -2.6f, 0.0f, 0.7f, -0.5f, 0.5f, p.Look.Ready && p.Open == 0 ? Bright : Hole); // Auswurf
        BoltHandle(g, BoltAt(ItemIds.BoltRifle), p.Open, 0.44f, p.Look.Ready);
        g.Step = 2;
        TriggerGuard(g, Blued);
        g.B(-0.5f, -2.7f, -2.05f, 0.5f, 0.4f, -1.6f, Blued); // Boden des Magazins
        g.B(-0.4f, -4.4f, -2.5f, 0.4f, -2.6f, -2.0f, Blued);
        float end = p.Barrel * p.Forend;
        Band(g, end * 0.62f, 0.5f, Blued);
        g.B(-0.7f, end - 0.3f, -1.35f, 0.7f, end + 0.25f, 0, Blued);
        ButtPlate(g, p, Matte);
    }

    private static void AutoPistolBody(GunPen g, PartPose p) => PistolFrame(g, p, 0.6f, Blued, Blued, modern: false);

    private static void ModernPistolBody(GunPen g, PartPose p) => PistolFrame(g, p, 0.66f, Silver, Matte, modern: true);

    /// <summary>Selbstladepistole: Der Schlitten umschließt den Lauf und fährt über den Rahmen zurück. Leer steht er ein Stück offen.</summary>
    private static void PistolFrame(GunPen g, PartPose p, float half, int slide, int frame, bool modern)
    {
        float back = SlideWay * p.Open, front = System.Math.Min(p.Barrel - 0.35f, 5.2f);
        g.Step = 1;
        g.B(-half, -3.9f - back, -0.4f, half, front - back, 0.5f, slide);
        g.B(-half * 0.74f, -3.86f - back, 0.45f, half * 0.74f, front - 0.05f - back, 0.74f, slide);
        for (int i = 0; i < 4; i++) g.Through(half + 0.05f, -3.6f + i * 0.36f - back, -0.25f, -3.44f + i * 0.36f - back, 0.42f, Hole);
        if (modern) for (int i = 0; i < 3; i++) g.Through(half + 0.05f, front - 1.4f + i * 0.36f - back, -0.25f, front - 1.24f + i * 0.36f - back, 0.42f, Hole);
        // Auswurf rechts oben: dahinter der blanke Lauf
        g.B(0.18f, -1.5f - back, 0.3f, half + 0.03f, -0.2f - back, 0.78f, p.Look.Ready ? Bright : Hole);
        IronSights(g, -3.75f - back, front - 0.9f - back, 0.72f, Hole, 0.32f);
        // Rahmen mit Griffstück
        g.B(-half * 0.9f, -3.9f, -1.0f, half * 0.9f, front - 0.5f, -0.44f, frame);
        g.B(-half * 0.6f, -4.6f, -1.05f, half * 0.6f, -3.6f, -0.6f, frame); // über der Hand
        float lean = MathF.Tan(p.Form!.MagazineLean * MathF.PI / 180);
        g.Strip(-0.5f, 0.5f, -3.15f, -0.8f, -3.15f - 3.9f * lean, -4.7f, 1.62f, frame);
        g.Strip(-0.56f, 0.56f, -3.15f - 3.5f * lean, -4.35f, -3.15f - 3.95f * lean, -4.8f, 1.7f, frame);
        g.Step = 2;
        g.Strip(-0.13f, 0.13f, -1.85f, -0.95f, -1.95f, -1.95f, 0.3f, Bright);
        if (modern)
        {
            g.B(-0.22f, -2.4f, -2.4f, 0.22f, -0.5f, -2.18f, frame);
            g.B(-0.24f, -0.7f, -2.4f, 0.24f, -0.46f, -0.95f, frame);
            Rail(g, 0.2f, front - 0.6f, -1.25f, frame, 0.36f);
        }
        else
        {
            g.B(-0.2f, -2.3f, -2.3f, 0.2f, -0.85f, -2.1f, frame);
            g.Strip(-0.2f, 0.2f, -0.95f, -2.2f, -0.55f, -1.0f, 0.24f, frame);
            // Hahn
            float hy = p.Look.Ready || p.Open > 0 ? -4.75f : -4.15f;
            g.Strip(-0.17f, 0.17f, -4.0f, -0.5f, hy, 0.35f, 0.34f, Bright);
            g.Disc(-0.2f, 0.2f, hy, 0.4f, 0.26f, Bright);
        }
        g.Disc(half * 0.88f, half * 0.88f + 0.1f, -2.6f, -0.7f, 0.2f, Bright); // Fanghebel
        g.B(half * 0.88f, -2.6f, -0.78f, half * 0.88f + 0.08f, -1.6f, -0.6f, Bright);
    }

    /// <summary>Pumpflinte: Röhre unter dem Lauf, auf ihr läuft der gerillte Vorderschaft.</summary>
    private static void PumpShotgunBody(GunPen g, PartPose p)
    {
        float back = PumpWay * p.Open, tube = p.Barrel * 0.82f;
        g.Step = 1;
        g.B(-0.94f, -4.3f, -1.7f, 0.94f, 0.3f, 0.45f, Blued);
        g.B(-0.74f, -4.2f, -1.85f, 0.74f, 0.2f, 0.72f, Blued);
        g.Strip(-0.72f, 0.72f, -4.1f, 0.35f, -5.0f, -0.4f, 0.7f, Blued);
        g.B(0.9f, -2.7f, -0.35f, 1.0f, -0.6f, 0.4f, p.Look.Ready && p.Open == 0 ? Bright : Hole);
        g.Round(0.1f, tube, 0.46f, Blued, z: -1.24f);
        g.Round(tube - 0.4f, tube + 0.1f, 0.56f, Ground, z: -1.24f);
        g.B(-0.3f, tube - 0.9f, -1.0f, 0.3f, tube - 0.45f, 0.2f, Blued);
        // Vorderschaft mit Rillen, dazu die Schubstangen
        float y = 3.4f - back;
        g.B(-0.84f, y, -1.9f, 0.84f, y + 4.4f, -0.75f, p.Wood);
        g.B(-0.62f, y + 0.05f, -2.1f, 0.62f, y + 4.35f, -0.62f, p.Wood);
        for (int i = 0; i < 5; i++) g.B(-0.92f, y + 0.5f + i * 0.8f, -1.8f, 0.92f, y + 0.86f + i * 0.8f, -0.85f, p.Wood);
        g.Both(0.5f, -0.2f, -1.2f, 0.68f, y + 0.2f, -1.0f, Bright);
        g.Step = 2;
        g.B(-0.14f, -4.2f, -2.7f, 0.14f, -3.9f, -1.7f, Bright);
        g.B(-0.26f, -5.3f, -3.1f, 0.26f, -3.0f, -2.88f, Blued);
        g.B(-0.26f, -3.2f, -3.0f, 0.26f, -2.96f, -1.7f, Blued);
        g.B(-0.26f, -5.4f, -3.0f, 0.26f, -5.15f, -1.9f, Blued);
        ButtPlate(g, p, Matte);
    }

    /// <summary>Selbstladebüchse: Blechgehäuse mit Magazin davor, über dem Lauf die Gasröhre im Handschutz.</summary>
    private static void SelfLoadingRifleBody(GunPen g, PartPose p)
    {
        float back = 1.7f * (p.Open > 0 ? p.Open : p.Look.Ready ? 0 : 0.35f);
        g.Step = 1;
        g.B(-0.84f, -4.5f, -1.3f, 0.84f, 0.5f, 0.35f, Ground);
        g.B(-0.68f, -4.3f, 0.3f, 0.68f, 0.4f, 0.72f, Blued);
        g.B(-0.46f, -4.2f, 0.68f, 0.46f, 0.3f, 0.95f, Blued);
        g.B(0.78f, -2.6f, 0, 0.9f, -0.6f, 0.52f, p.Look.Ready && p.Open == 0 ? Bright : Hole);
        g.Round(-1.2f - back, -0.8f - back, 0.2f, Bright, 1.2f, 0.28f); // Spannhebel
        g.B(0.6f, -1.15f - back, 0.16f, 1.1f, -0.85f - back, 0.4f, Bright);
        g.B(-0.62f, -2.6f, -1.75f, 0.62f, -0.4f, -1.25f, Ground); // Schacht
        g.Round(0.4f, p.Barrel * 0.62f, 0.3f, Ground, z: 0.88f);
        float end = p.Barrel * p.Forend;
        g.B(-0.7f, 0.8f, 0.3f, 0.7f, end - 0.6f, 1.0f, p.Wood);
        g.B(-0.5f, 0.9f, 0.95f, 0.5f, end - 0.7f, 1.24f, p.Wood);
        g.B(-0.4f, p.Barrel * 0.62f - 0.6f, -0.5f, 0.4f, p.Barrel * 0.62f + 0.2f, 1.2f, Ground);
        if (p.Look.Build[PartSlot.Sight].IsEmpty)
        {
            g.B(-0.4f, -4.1f, 0.9f, 0.4f, -3.4f, 1.22f, Blued);
            RearSight(g, -3.95f, 1.2f, Blued);
        }
        g.Step = 2;
        TriggerGuard(g, Ground);
        Band(g, end - 0.7f, 0.5f, Ground);
        ButtPlate(g, p, Matte);
    }

    /// <summary>Maschinenpistole: ein Rohr als Gehäuse, um den Lauf ein gelochter Mantel.</summary>
    private static void SmgBody(GunPen g, PartPose p)
    {
        float back = 2.4f * (p.Open > 0 ? p.Open : p.Look.Ready ? 0 : 0.6f), end = System.Math.Max(3.4f, p.Barrel - 1.1f);
        g.Step = 1;
        g.Round(-9.2f, 0.2f, 0.84f, Blued);
        g.Round(-9.5f, -8.8f, 0.94f, Ground);
        g.Round(0.1f, end, 0.72f, Ground);
        for (float y = 0.6f; y < end - 0.6f; y += 0.95f)
        {
            g.Through(0.76f, y, -0.18f, y + 0.5f, 0.18f, Hole);
            g.B(-0.18f, y, 0.66f, 0.18f, y + 0.5f, 0.76f, Hole);
        }
        g.B(-0.62f, -8.6f, -1.5f, 0.62f, -3.2f, -0.5f, Blued);
        g.B(-0.62f, -2.7f, -1.35f, 0.62f, -0.7f, -0.5f, Ground); // Schacht
        g.B(0.7f, -2.6f, -0.05f, 0.88f, -0.9f, 0.46f, p.Look.Ready && p.Open == 0 ? Bright : Hole);
        g.B(0.74f, -5.6f, 0.02f, 0.88f, -2.7f, 0.2f, Hole); // Schlitz des Spannhebels
        g.Round(-3.3f - back, -2.9f - back, 0.24f, Bright, 1.25f, 0.1f);
        g.B(0.7f, -3.25f - back, 0, 1.15f, -2.95f - back, 0.22f, Bright);
        IronSights(g, -4.4f, end - 0.6f, 0.82f, Blued, 0.6f, 0.7f);
        g.Step = 2;
        GuardAhead(g, -6.9f, -1.5f, Blued);
    }

    // ---------------- Moderne: Grundkörper ----------------

    /// <summary>Sturmgewehr: zweiteiliges Gehäuse mit durchgehender Schiene, eckiger Handschutz mit Schlitzen, schräger Griff.</summary>
    private static void AssaultRifleBody(GunPen g, PartPose p)
    {
        const float hand = 6.6f;
        float back = 1.6f * p.Open;
        g.Step = 1;
        g.B(-0.62f, -8.5f, -0.45f, 0.62f, 0.3f, 0.62f, Silver);
        g.B(-0.46f, -8.4f, 0.55f, 0.46f, 0.2f, 0.82f, Silver);
        g.B(-0.68f, -8.6f, -1.35f, 0.68f, -3.6f, -0.38f, Matte);
        g.B(-0.72f, -3.8f, -2.0f, 0.72f, -1.5f, -0.4f, Matte); // Schacht
        g.B(-0.6f, -1.6f, -1.0f, 0.6f, 0.1f, -0.4f, Matte);
        g.B(0.55f, -3.6f, -0.12f, 0.68f, -1.9f, 0.42f, p.Look.Ready && p.Open == 0 ? Bright : Hole);
        g.B(0.6f, -5.0f - back, 0.0f, 1.0f, -4.6f - back, 0.24f, Bright);
        // Handschutz
        g.B(-0.76f, 0.35f, -0.82f, 0.76f, hand, 0.6f, Matte);
        g.B(-0.56f, 0.4f, -1.0f, 0.56f, hand - 0.05f, 0.8f, Matte);
        for (float y = 1.0f; y < hand - 1; y += 1.35f) g.Through(0.8f, y, -0.3f, y + 0.85f, 0.16f, Hole);
        Rail(g, -8.2f, hand - 0.1f, 0.78f, Matte);
        g.Step = 2;
        PistolGrip(g, p, Hide, Matte);
        GuardAhead(g, -6.3f, -1.35f, Matte);
        g.Disc(0.66f, 0.78f, -6.6f, -0.85f, 0.24f, Bright); // Hebel: Einzel oder Dauerfeuer
        g.Strip(0.66f, 0.8f, -6.6f, -0.85f, p.Look.Ready ? -6.0f : -7.1f, -0.7f, 0.16f, Bright);
        if (p.Look.Build[PartSlot.Sight].IsEmpty) IronSights(g, -7.4f, hand - 0.9f, 1.08f, Matte, 0.5f);
    }

    /// <summary>Selbstladeflinte: kantig und dick, der Handschutz mit Rippen.</summary>
    private static void AutoShotgunBody(GunPen g, PartPose p)
    {
        const float hand = 6.2f;
        float back = 1.9f * p.Open;
        g.Step = 1;
        g.B(-0.86f, -8.4f, -0.6f, 0.86f, 0.4f, 0.7f, Silver);
        g.B(-0.62f, -8.3f, 0.6f, 0.62f, 0.3f, 0.95f, Silver);
        g.B(-0.8f, -8.5f, -1.5f, 0.8f, 0.2f, -0.55f, Matte);
        g.B(-0.9f, -4.0f, -1.95f, 0.9f, -1.2f, -1.4f, Matte);
        g.B(0.8f, -3.7f, -0.2f, 0.92f, -1.4f, 0.5f, p.Look.Ready && p.Open == 0 ? Bright : Hole);
        g.B(0.84f, -4.6f - back, 0.05f, 1.35f, -4.15f - back, 0.35f, Bright);
        g.B(-0.94f, 0.4f, -1.0f, 0.94f, hand, 0.5f, Matte);
        g.B(-0.7f, 0.45f, -1.2f, 0.7f, hand - 0.05f, 0.8f, Matte);
        for (float y = 0.9f; y < hand - 0.6f; y += 0.8f) g.B(-1.02f, y, -0.85f, 1.02f, y + 0.36f, 0.3f, Matte);
        Rail(g, -8.0f, 0.2f, 0.9f, Matte);
        g.Step = 2;
        PistolGrip(g, p, Hide, Matte);
        GuardAhead(g, -6.2f, -1.5f, Matte);
        if (p.Look.Build[PartSlot.Sight].IsEmpty) IronSights(g, -7.2f, p.Barrel - 0.9f, 1.18f, Matte, 1.0f, 0.6f);
    }

    /// <summary>Präzisionsgewehr: ein langer Lauf frei über einem kantigen Bett, Kammerstängel, oben eine Schiene.</summary>
    private static void PrecisionRifleBody(GunPen g, PartPose p)
    {
        g.Step = 1;
        g.Round(-5.6f, 0.5f, 0.8f, Silver);
        g.B(-0.72f, -8.4f, -1.4f, 0.72f, 7.6f, -0.5f, Matte);
        g.B(-0.54f, -8.3f, -1.6f, 0.54f, 7.4f, -0.4f, Matte);
        for (float y = 1.4f; y < 6.4f; y += 1.5f) g.Through(0.76f, y, -1.15f, y + 1.0f, -0.75f, Hole);
        g.B(-0.66f, -2.9f, -2.0f, 0.66f, -0.9f, -1.35f, Matte);
        g.B(0.4f, -2.9f, 0.1f, 0.88f, -0.9f, 0.6f, p.Look.Ready && p.Open == 0 ? Bright : Hole);
        BoltHandle(g, BoltAt(ItemIds.PrecisionRifle), p.Open, 0.46f, p.Look.Ready);
        Rail(g, -5.2f, 0.4f, 0.76f, Matte);
        g.Step = 2;
        PistolGrip(g, p, Hide, Matte);
        GuardAhead(g, -6.3f, -1.4f, Matte);
        if (p.Look.Build[PartSlot.Sight].IsEmpty) IronSights(g, -4.9f, p.Barrel - 1.2f, 1.04f, Matte, 0.95f, 0.5f);
    }

    // ---------------- Teile ----------------

    private static void LaterForms(Dictionary<ushort, Action<GunPen, PartPose>> map)
    {
        for (int k = 0; k < 3; k++)
        {
            map[(ushort)(ItemIds.RevolverBarrel0 + k)] = (g, p) => RevolverBarrelForm(g, p, 0.5f, Blued, heavy: false);
            map[(ushort)(ItemIds.HeavyBarrel0 + k)] = (g, p) => RevolverBarrelForm(g, p, 0.62f, Ground, heavy: true);
            map[(ushort)(ItemIds.DoubleBarrel0 + k)] = DoubleBarrelForm;
            map[(ushort)(ItemIds.LeverBarrel0 + k)] = (g, p) => LongBarrelForm(g, p, 0.62f, 0.62f, Blued, 0.58f);
            map[(ushort)(ItemIds.RifleBarrel0 + k)] = (g, p) => LongBarrelForm(g, p, 0.66f, 0.46f, Blued, 0.62f);
            map[(ushort)(ItemIds.ShotgunBarrel0 + k)] = (g, p) => LongBarrelForm(g, p, 0.7f, 0.62f, Blued, 0.5f);
            map[(ushort)(ItemIds.SteelPistolBarrel0 + k)] = SteelPistolBarrelForm;
            map[(ushort)(ItemIds.AssaultBarrel0 + k)] = AssaultBarrelForm;
            map[(ushort)(ItemIds.PrecisionBarrel0 + k)] = PrecisionBarrelForm;
        }
        map[ItemIds.RevolverGrip] = RevolverGripForm;
        map[ItemIds.GripPanels] = (g, p) => PanelsForm(g, p, p.Wood);
        map[ItemIds.ModernGrip] = (g, p) => PanelsForm(g, p, Hide);
        map[ItemIds.FoldingStock] = FoldingStockForm;
        map[ItemIds.FrameStock] = FrameStockForm;
        map[ItemIds.FlipSight] = FlipSightForm;
        map[ItemIds.Scope4] = (g, _) => ScopeForm(g, 3.0f, 0.38f, 0.58f, Blued);
        map[ItemIds.Scope8] = (g, _) => ScopeForm(g, 4.1f, 0.42f, 0.78f, Matte);
        map[ItemIds.RedDot] = RedDotForm;
        map[ItemIds.Foregrip] = ForegripForm;
        map[ItemIds.Bipod] = BipodForm;
        map[ItemIds.GunLamp] = GunLampForm;
        map[ItemIds.Choke] = ChokeForm;
        map[ItemIds.MuzzleBrake] = MuzzleBrakeForm;
        map[ItemIds.Silencer] = (g, _) => SilencerForm(g, SilencerLength, 0.78f, Blued, Ground);
        map[ItemIds.FineSilencer] = (g, _) => SilencerForm(g, FineSilencerLength, 0.7f, Silver, Matte);
        foreach (var part in GunParts.All.Where(x => x.Capacity > 0)) map[part.Item] = MagazineForms(part.Item);
    }

    private const float SilencerLength = 5, FineSilencerLength = 4.6f, BrakeLength = 2.1f;

    /// <summary>So weit ragt ein Mündungsgerät über den Lauf hinaus; dort blitzt es dann.</summary>
    private static float MuzzleLength(ushort item) => item switch
    {
        ItemIds.Silencer => SilencerLength,
        ItemIds.FineSilencer => FineSilencerLength,
        ItemIds.MuzzleBrake => BrakeLength,
        ItemIds.Choke => 0.4f,
        _ => 0,
    };

    private static void RevolverBarrelForm(GunPen g, PartPose p, float r, int tile, bool heavy)
    {
        g.Round(0, p.Barrel, r, tile);
        g.B(-0.2f, 0.2f, r * 0.7f, 0.2f, p.Barrel - 1.0f, r + 0.2f, tile); // Schiene
        // Hülse des Auswerfers; am schweren läuft sie bis zur Mündung
        float under = heavy ? p.Barrel - 0.3f : System.Math.Min(3.4f, p.Barrel - 0.8f);
        g.Round(0.2f, under, heavy ? 0.36f : 0.26f, tile, z: -r - 0.24f);
        g.B(-0.1f, p.Barrel - 0.95f, r + 0.1f, 0.1f, p.Barrel - 0.3f, heavy ? r + 0.52f : r + 0.78f, Bright);
        Bore(g, p.Barrel, r * 0.6f);
    }

    /// <summary>Zwei Läufe nebeneinander, dazwischen die Schiene. Nur gerade Quader: Sie kippen zum Laden.</summary>
    private static void DoubleBarrelForm(GunPen g, PartPose p)
    {
        foreach (float x in (float[])[-0.58f, 0.58f])
        {
            g.Round(0, p.Barrel, 0.6f, Blued, x);
            g.Round(0, 2.2f, 0.68f, Blued, x);
            g.Round(p.Barrel - 0.2f, p.Barrel + 0.1f, 0.4f, Hole, x);
        }
        g.B(-0.2f, 0.1f, 0.2f, 0.2f, p.Barrel - 0.1f, 0.66f, Blued);
        g.B(-0.1f, p.Barrel - 0.6f, 0.6f, 0.1f, p.Barrel - 0.35f, 0.88f, Gt(WeaponBench.TileBrass));
    }

    private static void LongBarrelForm(GunPen g, PartPose p, float thick, float thin, int tile, float sight)
    {
        g.Round(0, p.Barrel, thin, tile);
        if (thick > thin) g.Round(0, p.Barrel * 0.3f, thick, tile);
        if (p.Look.Build?.Gun == ItemIds.SelfLoadingRifle) // über dem Handschutz: ein hohes Korn, die Kimme sitzt auf dem Gehäuse
        {
            g.B(-0.2f, p.Barrel - 1.2f, 0.2f, 0.2f, p.Barrel - 0.5f, 1.0f, tile);
            g.B(-0.1f, p.Barrel - 1.0f, 0.9f, 0.1f, p.Barrel - 0.7f, 1.6f, tile);
        }
        else IronSights(g, 1.0f, p.Barrel - 1.1f, thick * 0.9f, tile, sight, thin * 0.8f);
        Bore(g, p.Barrel, thin * 0.62f);
    }

    private static void SteelPistolBarrelForm(GunPen g, PartPose p)
    {
        g.Round(0, p.Barrel, 0.4f, Bright);
        g.B(-0.42f, -1.6f, -0.36f, 0.42f, 0.3f, 0.4f, Bright);
        Bore(g, p.Barrel, 0.25f);
    }

    private static void AssaultBarrelForm(GunPen g, PartPose p)
    {
        g.Round(0, p.Barrel, 0.36f, Matte);
        g.Round(0, 1.4f, 0.5f, Matte);
        float block = System.Math.Min(7.2f, p.Barrel - 1.0f);
        g.B(-0.34f, block, -0.45f, 0.34f, block + 0.6f, 0.7f, Matte);
        g.Round(p.Barrel - 0.9f, p.Barrel, 0.48f, Ground);
        Bore(g, p.Barrel, 0.24f);
    }

    private static void PrecisionBarrelForm(GunPen g, PartPose p)
    {
        g.Round(0, p.Barrel, 0.52f, Silver);
        g.Round(0, 2.4f, 0.7f, Silver);
        g.Round(p.Barrel - 0.8f, p.Barrel, 0.62f, Silver);
        // Längsrillen
        g.Through(0.57f, 3.0f, -0.12f, p.Barrel - 1.4f, 0.12f, Matte);
        g.B(-0.12f, 3.0f, 0.5f, 0.12f, p.Barrel - 1.4f, 0.56f, Matte);
        Bore(g, p.Barrel, 0.3f);
    }

    /// <summary>Geschwungener Griff eines Revolvers, unten breiter.</summary>
    private static void RevolverGripForm(GunPen g, PartPose p)
    {
        int wood = p.Wood;
        g.Strip(-0.6f, 0.6f, -3.9f, -1.3f, -4.9f, -3.1f, 1.45f, wood);
        g.Strip(-0.46f, 0.46f, -3.85f, -1.2f, -4.95f, -3.1f, 1.7f, wood);
        g.Strip(-0.64f, 0.64f, -4.8f, -2.9f, -6.0f, -4.6f, 1.5f, wood);
        g.Strip(-0.5f, 0.5f, -4.8f, -2.9f, -6.0f, -4.6f, 1.76f, wood);
        g.Strip(-0.7f, 0.7f, -5.7f, -4.3f, -6.15f, -4.95f, 1.6f, wood);
        g.Disc(-0.7f, 0.7f, -4.9f, -3.1f, 0.2f, Gt(WeaponBench.TileBrass));
    }

    /// <summary>Griffschalen links und rechts am Griffstück.</summary>
    private static void PanelsForm(GunPen g, PartPose p, int tile)
    {
        float lean = MathF.Tan((p.Form?.MagazineLean ?? 18) * MathF.PI / 180);
        // quer durch das Griffstück, so schauen beide Schalen heraus
        g.Strip(-0.74f, 0.74f, -3.2f, -1.15f, -3.2f - 3.2f * lean, -4.35f, 1.36f, tile);
        g.Strip(-0.8f, 0.8f, -3.2f - 0.4f * lean, -1.55f, -3.2f - 2.8f * lean, -3.95f, 1.0f, tile);
        if (tile == Hide) for (int i = 0; i < 3; i++) g.Strip(-0.86f, 0.86f, -3.2f - (0.7f + i * 0.75f) * lean, -1.85f - i * 0.75f, -3.2f - (0.98f + i * 0.75f) * lean, -2.13f - i * 0.75f, 0.9f, Matte);
        else g.Disc(-0.86f, 0.86f, -3.2f - 1.6f * lean, -2.75f, 0.17f, Gt(WeaponBench.TileBrass));
        if (p.Form is null) g.Strip(-0.5f, 0.5f, -3.2f, -1.2f, -3.2f - 3.1f * lean, -4.3f, 1.1f, Matte); // lose liegen sie auf einem Rahmen
    }

    /// <summary>Klappschaft: zwei Streben und eine Schulterplatte. An einer Waffe ohne eigenen Griff kommt einer mit.</summary>
    private static void FoldingStockForm(GunPen g, PartPose p)
    {
        if (p.Style == GunStyle.Gripped)
        {
            float y = ToolGrip - p.Form!.Breech, z = -p.Form.Axis;
            if (p.Look.Build?.Gun == ItemIds.Smg) PistolGrip(g, p, Hide, Matte);
            Struts(g, y - 1.4f, z + 1.4f);
            return;
        }
        // statt des Holzschafts: ein Kasten unter dem Verschluss, Griff, Streben
        g.B(-0.8f, -3.6f, -1.45f, 0.8f, 0.2f, 0.1f, Matte);
        g.Strip(-0.56f, 0.56f, -3.4f, -1.1f, -4.9f, -3.9f, 1.25f, Hide);
        g.Strip(-0.44f, 0.44f, -3.4f, -1.1f, -4.9f, -3.9f, 1.5f, Hide);
        float end = p.Barrel * p.Forend;
        if (end > 1)
        {
            g.B(-0.86f, 0.2f, -1.15f, 0.86f, end, 0.05f, Matte);
            for (float y = 0.9f; y < end - 0.7f; y += 1.1f) g.Through(0.9f, y, -0.75f, y + 0.6f, -0.35f, Hole);
        }
        Struts(g, -3.5f, -0.3f);
    }

    private static void Struts(GunPen g, float y, float z)
    {
        g.B(-0.66f, y - 0.4f, z - 0.7f, 0.66f, y + 0.4f, z + 0.35f, Ground);
        foreach (float x in (float[])[-0.5f, 0.5f])
        {
            g.Strip(x - 0.13f, x + 0.13f, y - 0.2f, z + 0.1f, y - 6.4f, z + 0.15f, 0.3f, Ground);
            g.Strip(x - 0.13f, x + 0.13f, y - 0.2f, z - 0.45f, y - 6.4f, z - 1.75f, 0.3f, Ground);
        }
        g.B(-0.66f, y - 6.8f, z - 2.1f, 0.66f, y - 6.35f, z + 0.45f, Ground);
        g.B(-0.6f, y - 7.0f, z - 1.9f, 0.6f, y - 6.75f, z + 0.3f, Hide);
    }

    /// <summary>Rahmenschaft aus Edelstahl: ein Rohr, darunter eine Strebe, Wangenauflage und Schulterpolster aus Leder.</summary>
    private static void FrameStockForm(GunPen g, PartPose p)
    {
        float y, z;
        if (p.Style == GunStyle.Gripped) (y, z) = (ToolGrip - p.Form!.Breech - 1.2f, -p.Form.Axis + 1.9f);
        else
        {
            (y, z) = (-3.4f, -0.3f);
            g.B(-0.8f, -3.6f, -1.45f, 0.8f, 0.2f, 0.1f, Matte);
            g.Strip(-0.56f, 0.56f, -3.4f, -1.1f, -4.9f, -3.9f, 1.25f, Hide);
            g.Strip(-0.44f, 0.44f, -3.4f, -1.1f, -4.9f, -3.9f, 1.5f, Hide);
            float end = p.Barrel * p.Forend;
            if (end > 1)
            {
                g.B(-0.86f, 0.2f, -1.15f, 0.86f, end, 0.05f, Silver);
                for (float s = 0.9f; s < end - 0.7f; s += 1.1f) g.Through(0.9f, s, -0.75f, s + 0.6f, -0.35f, Hole);
            }
        }
        g.Round(y - 6.4f, y + 0.4f, 0.4f, Silver, z: z);
        g.Round(y - 0.5f, y + 0.1f, 0.56f, Matte, z: z);
        g.B(-0.46f, y - 5.8f, z + 0.3f, 0.46f, y - 2.4f, z + 0.72f, Hide);
        g.Strip(-0.22f, 0.22f, y - 2.6f, z - 0.35f, y - 6.4f, z - 2.2f, 0.42f, Silver);
        g.B(-0.3f, y - 6.6f, z - 2.5f, 0.3f, y - 6.1f, z + 0.4f, Silver);
        g.B(-0.62f, y - 7.0f, z - 2.7f, 0.62f, y - 6.55f, z + 0.7f, Hide);
    }

    private static void FlipSightForm(GunPen g, PartPose p)
    {
        g.B(-0.46f, -0.5f, -0.06f, 0.46f, 0.9f, 0.18f, Blued);
        g.Disc(-0.5f, 0.5f, 0, 0.2f, 0.18f, Bright);
        g.Both(0.3f, -0.14f, 0.15f, 0.5f, 0.14f, 1.5f, Blued);
        g.B(-0.5f, -0.13f, 1.36f, 0.5f, 0.13f, 1.56f, Blued);
        g.B(-0.42f, -0.17f, 0.72f, 0.42f, 0.17f, 0.96f, Bright);
        g.B(-0.1f, -0.19f, 0.9f, 0.1f, 0.19f, 1.04f, Hole);
    }

    /// <summary>Zielfernrohr: Rohr in zwei Schellen, vorn und hinten dicker, oben und rechts die Drehknöpfe.</summary>
    private static void ScopeForm(GunPen g, float half, float r, float front, int tile)
    {
        float z = front + 0.34f;
        g.Round(-half, half, r, tile, z: z);
        g.Round(half - 1.7f, half + 0.6f, front, tile, z: z);
        g.Round(half + 0.55f, half + 0.66f, front * 0.8f, Gt(WeaponBench.TileGlass), z: z);
        g.Round(-half - 0.4f, -half + 1.2f, front * 0.86f, tile, z: z);
        g.Round(-half - 0.48f, -half - 0.36f, front * 0.66f, Gt(WeaponBench.TileGlass), z: z);
        foreach (float y in (float[])[-half * 0.42f, half * 0.32f])
        {
            g.B(-r - 0.12f, y - 0.24f, z - r - 0.1f, r + 0.12f, y + 0.24f, z + r + 0.1f, Bright);
            g.B(-0.36f, y - 0.24f, -0.1f, 0.36f, y + 0.24f, z - r, Bright);
        }
        g.B(-0.24f, -0.28f, z + r - 0.05f, 0.24f, 0.2f, z + r + 0.34f, Bright);
        g.B(r - 0.05f, -0.28f, z - 0.24f, r + 0.34f, 0.2f, z + 0.24f, Bright);
    }

    /// <summary>Rotpunkt: ein Rahmen mit einer Scheibe, darauf der leuchtende Punkt.</summary>
    private static void RedDotForm(GunPen g, PartPose p)
    {
        g.B(-0.5f, -0.8f, -0.05f, 0.5f, 0.8f, 0.24f, Matte);
        g.Both(0.42f, 0.2f, 0.15f, 0.58f, 0.62f, 1.3f, Matte);
        g.B(-0.58f, 0.2f, 1.22f, 0.58f, 0.62f, 1.4f, Matte);
        g.B(-0.44f, 0.36f, 0.22f, 0.44f, 0.4f, 1.24f, Glazing.Tile(Glazing.TileClear)); // klar: Man zielt durch sie hindurch
        g.B(-0.07f, 0.3f, 0.68f, 0.07f, 0.36f, 0.82f, Gt(WeaponBench.TileRedDot));
        g.B(-0.3f, -0.7f, 0.2f, 0.3f, -0.1f, 0.42f, Matte);
    }

    private static void ForegripForm(GunPen g, PartPose p)
    {
        g.B(-0.44f, -0.7f, -0.3f, 0.44f, 0.7f, 0.1f, Matte);
        g.B(-0.5f, -0.42f, -3.0f, 0.5f, 0.42f, -0.2f, p.Wood);
        g.B(-0.36f, -0.56f, -2.95f, 0.36f, 0.56f, -0.24f, p.Wood);
        g.B(-0.54f, -0.5f, -3.2f, 0.54f, 0.5f, -2.85f, p.Wood);
    }

    /// <summary>Zweibein: angeklappt unter dem Lauf, aufgestützt gespreizt.</summary>
    private static void BipodForm(GunPen g, PartPose p)
    {
        g.B(-0.46f, -0.4f, -0.5f, 0.46f, 0.5f, 0.1f, Matte);
        if (p.Look.Rested)
        {
            foreach (int side in (int[])[-1, 1])
            {
                Across(g, side * 0.35f, -0.4f, side * 2.0f, -4.4f, 0.05f, 0.3f, Ground);
                g.B(side * 2.0f - 0.35f, -0.25f, -4.7f, side * 2.0f + 0.35f, 0.35f, -4.35f, Hide);
            }
            return;
        }
        foreach (float x in (float[])[-0.42f, 0.42f])
        {
            g.Round(0, 4.6f, 0.18f, Ground, x, -0.42f);
            g.Round(4.4f, 5.0f, 0.28f, Hide, x, -0.42f);
        }
    }

    private static void GunLampForm(GunPen g, PartPose p)
    {
        g.B(-0.3f, -0.5f, -0.35f, 0.3f, 0.5f, 0.1f, Matte);
        g.Round(-1.2f, 1.0f, 0.42f, Matte, z: -0.72f);
        g.Round(0.7f, 1.5f, 0.56f, Matte, z: -0.72f);
        g.Round(1.4f, 1.58f, 0.44f, Gt(p.Look.Lit ? WeaponBench.TileLampLit : WeaponBench.TileLamp), z: -0.72f);
        g.Round(-1.34f, -1.1f, 0.26f, Bright, z: -0.72f);
    }

    /// <summary>Würgebohrung: ein Ring an der Mündung, an der Doppelflinte an beiden.</summary>
    private static void ChokeForm(GunPen g, PartPose p)
    {
        foreach (float x in p.Look.Build?.Gun == ItemIds.DoubleShotgun ? (float[])[-0.58f, 0.58f] : [0])
        {
            g.Round(-1.3f, 0.4f, x == 0 ? 0.74f : 0.68f, Ground, x);
            g.Round(-0.8f, -0.45f, x == 0 ? 0.8f : 0.74f, Blued, x);
            g.Round(0.35f, 0.5f, 0.32f, Hole, x);
        }
    }

    private static void MuzzleBrakeForm(GunPen g, PartPose p)
    {
        g.Round(-0.6f, BrakeLength, 0.56f, Ground);
        for (int i = 0; i < 3; i++) g.B(-0.62f, 0.1f + i * 0.62f, -0.22f, 0.62f, 0.42f + i * 0.62f, 0.22f, Hole);
        g.Round(-0.7f, -0.25f, 0.64f, Matte);
        Bore(g, BrakeLength, 0.3f);
    }

    private static void SilencerForm(GunPen g, float length, float r, int tile, int ring)
    {
        g.Round(-0.7f, length, r, tile);
        g.Round(-0.8f, -0.2f, r * 0.84f, ring);
        g.Round(0.3f, 0.6f, r + 0.05f, ring);
        g.Round(length - 0.7f, length - 0.35f, r + 0.05f, ring);
        Bore(g, length, 0.26f);
    }

    // ---------------- Magazine ----------------

    private static Action<GunPen, PartPose> MagazineForms(ushort item) => item switch
    {
        ItemIds.PistolMag => (g, p) => BoxMagazine(g, p, 0.36f, 1.0f, 4.1f, Bright),
        ItemIds.PistolMagLong => (g, p) => BoxMagazine(g, p, 0.36f, 1.0f, 6.0f, Bright),
        ItemIds.ModernPistolMag => (g, p) => BoxMagazine(g, p, 0.42f, 1.06f, 4.1f, Matte),
        ItemIds.ModernPistolMagLong => (g, p) => BoxMagazine(g, p, 0.42f, 1.06f, 6.2f, Matte),
        ItemIds.SmgMagShort => (g, p) => BoxMagazine(g, p, 0.42f, 1.1f, 4.0f, Blued),
        ItemIds.SmgMag => (g, p) => BoxMagazine(g, p, 0.42f, 1.1f, 5.6f, Blued),
        ItemIds.RifleMag => (g, p) => BoxMagazine(g, p, 0.52f, 1.8f, 2.4f, Blued),
        ItemIds.RifleMagLong => (g, p) => BoxMagazine(g, p, 0.52f, 1.8f, 4.0f, Blued),
        ItemIds.PrecisionMag => (g, p) => BoxMagazine(g, p, 0.52f, 1.7f, 1.7f, Matte),
        ItemIds.PrecisionMagLong => (g, p) => BoxMagazine(g, p, 0.52f, 1.7f, 2.9f, Matte),
        ItemIds.ShellMag => (g, p) => BoxMagazine(g, p, 0.66f, 2.1f, 3.6f, Matte),
        ItemIds.AssaultMagShort => (g, p) => CurvedMagazine(g, 3, Silver),
        ItemIds.AssaultMag => (g, p) => CurvedMagazine(g, 4, Silver),
        ItemIds.AssaultDrum => (g, p) => DrumMagazine(g, 0.5f, 1.4f, 2.0f),
        _ => (g, p) => DrumMagazine(g, 0.62f, 1.9f, 2.3f),
    };

    /// <summary>Gerades Kastenmagazin, von oben (dem Schacht) nach unten, schräg wie der Griff, in dem es steckt.</summary>
    private static void BoxMagazine(GunPen g, PartPose p, float half, float deep, float length, int tile)
    {
        float lean = MathF.Tan((p.Form?.MagazineLean ?? 0) * MathF.PI / 180);
        g.Strip(-half, half, 0, 0, -length * lean, -length, deep, tile);
        g.Strip(-half * 0.7f, half * 0.7f, 0, 0.02f, -length * lean * 0.98f, -length * 0.98f, deep + 0.16f, tile);
        g.Strip(-half - 0.1f, half + 0.1f, -length * lean * 0.96f, -length + 0.12f, -(length + 0.2f) * lean, -length - 0.2f, deep + 0.3f, Matte);
        g.B(-half * 0.6f, -deep * 0.36f, 0, half * 0.6f, deep * 0.36f, 0.2f, Gt(WeaponBench.TileBrass));
    }

    /// <summary>Gebogenes Magazin aus schrägen Stücken, jedes etwas weiter nach vorn.</summary>
    private static void CurvedMagazine(GunPen g, int pieces, int tile)
    {
        float y = 0, z = 0.1f;
        for (int i = 0; i < pieces; i++)
        {
            float a = (4 + i * 9) * MathF.PI / 180, long1 = 1.35f;
            float y1 = y + MathF.Sin(a) * long1, z1 = z - MathF.Cos(a) * long1;
            g.Strip(-0.5f + i * 0.01f, 0.5f - i * 0.01f, y, z + 0.12f, y1, z1 - 0.12f, 1.7f, tile);
            g.Strip(-0.56f, 0.56f, y + (y1 - y) * 0.3f, z + (z1 - z) * 0.3f, y + (y1 - y) * 0.6f, z + (z1 - z) * 0.6f, 1.1f, tile);
            (y, z) = (y1, z1);
        }
        float end = (4 + pieces * 9) * MathF.PI / 180;
        g.Strip(-0.6f, 0.6f, y, z + 0.1f, y + MathF.Sin(end) * 0.3f, z - 0.3f, 1.95f, Matte);
        g.B(-0.3f, -0.5f, 0.1f, 0.3f, 0.6f, 0.36f, Gt(WeaponBench.TileBrass));
    }

    /// <summary>Trommelmagazin: ein kurzer Hals, darunter die runde Trommel.</summary>
    private static void DrumMagazine(GunPen g, float half, float deep, float r)
    {
        float z = -1.2f - r;
        g.B(-half, -deep / 2, z + r * 0.4f, half, deep / 2, 0, Matte);
        g.Disc(-1.15f, 1.15f, 0, z, r, Matte);
        g.Disc(-1.25f, 1.25f, 0, z, r * 0.72f, Silver);
        g.Disc(-1.34f, 1.34f, 0, z, r * 0.22f, Bright);
        g.B(-half * 0.6f, -deep * 0.3f, 0, half * 0.6f, deep * 0.3f, 0.22f, Gt(WeaponBench.TileBrass));
    }

    // ---------------- Patronen und Bauteile im Fach ----------------

    /// <summary>Halbmesser und Länge der Hülse und wie weit das Geschoss herausragt, nur fürs Auge.</summary>
    private static (float R, float Case, float Bullet) RoundSize(Caliber c) => c switch
    {
        Caliber.Revolver => (0.62f, 2.2f, 0.9f),
        Caliber.HeavyRevolver => (0.8f, 2.6f, 1.1f),
        Caliber.Lever => (0.7f, 3.3f, 1.1f),
        Caliber.Shell => (1.05f, 4.0f, 0),
        Caliber.Pistol => (0.56f, 1.7f, 0.9f),
        Caliber.Rifle => (0.74f, 4.3f, 1.5f),
        _ => (0.62f, 3.1f, 1.2f),
    };

    /// <summary>Eine Patrone aufrecht entlang Y, der Boden bei 0; <paramref name="ammo"/> null: nur die leere Hülse.</summary>
    private static void Cartridge(GunPen g, Caliber caliber, Ammo? ammo, float x = 0, float z = 0)
    {
        int brass = Gt(WeaponBench.TileBrass);
        var (r, length, tip) = RoundSize(caliber);
        g.Round(0, 0.3f, r + 0.1f, brass, x, z);
        if (caliber == Caliber.Shell)
        {
            int hull = Gt(ammo is { Pellets: 1 } ? WeaponBench.TileSlugHull : WeaponBench.TileHull);
            g.Round(0.25f, 1.3f, r + 0.03f, brass, x, z);
            g.Round(1.2f, length, r, hull, x, z);
            if (ammo is null) g.Round(length - 0.05f, length + 0.06f, r * 0.72f, Hole, x, z);
            else if (ammo.Pellets == 1) g.Round(length - 0.05f, length + 0.5f, r * 0.7f, Gt(WeaponBench.TileLead), x, z);
            else g.Round(length - 0.02f, length + 0.08f, r * 0.8f, hull, x, z);
            return;
        }
        bool necked = caliber is Caliber.Rifle or Caliber.ShortRifle;
        float neck = necked ? length * 0.76f : length;
        g.Round(0.25f, neck, r, brass, x, z);
        if (necked)
        {
            g.Round(neck - 0.05f, neck + 0.3f, r * 0.84f, brass, x, z);
            g.Round(neck + 0.2f, length, r * 0.64f, brass, x, z);
        }
        float thin = necked ? r * 0.56f : r * 0.86f;
        if (ammo is null)
        {
            g.Round(length - 0.05f, length + 0.05f, thin * 0.8f, Hole, x, z);
            return;
        }
        int metal = ammo.Hard ? Bright : Gt(WeaponBench.TileLead);
        g.Round(length - 0.05f, length + tip * 0.55f, thin, metal, x, z);
        g.Round(length + tip * 0.5f, length + tip * 0.85f, thin * 0.68f, metal, x, z);
        g.Round(length + tip * 0.8f, length + tip, thin * 0.36f, metal, x, z);
    }

    /// <summary>
    /// Patronen auf der Waffenbank: Die Hülsen stehen in einer Reihe im Ladebrett, im letzten Schritt wird eine nach der anderen fertig. Im Rahmen der Waffen
    /// zeigt +X nach oben und die Reihe läuft entlang Y; ihr Maßstab ist der einer Waffe auf der Bank.
    /// </summary>
    private static BenchScene RoundsOnTheBench(BenchView view, BenchPlan plan, Ammo ammo)
    {
        const float scale = 0.55f, board = 2.2f, sunk = 0.7f; // vorläufig (Claude)
        var (r, _, _) = RoundSize(ammo.Caliber);
        int count = plan.Count, last = plan.Steps.Length - 1;
        float share = view.Step > last ? 1 : view.Progress / (float)BenchView.Full, gap = r * 2.5f, half = count * gap / 2;
        int done = view.Step < last ? 0 : (int)(count * share);

        int wood = Gt(WeaponBench.TileWood0 + (int)TreeKind.Birch);
        List<ModelBox> work = [new(-board, -half - 0.5f, -r - 0.9f, 0, half + 0.5f, r + 0.9f, wood)];
        float Row(int i) => (i + 0.5f) * gap - half;
        if (!view.Laid[0].IsEmpty)
            for (int i = 0; i < count; i++)
            {
                var g = new GunPen();
                Cartridge(g, ammo.Caliber, i < done ? ammo : null);
                work.AddRange(g.Boxes.Select(b => Moved(b.Spun(-90), -sunk, Row(i), 0)));
            }
        var loose = new List<ItemStack>();
        for (int i = 1; i < plan.Parts.Length; i++)
            if (UsedIn(plan, i) >= view.Step && i < view.Laid.Length && !view.Laid[i].IsEmpty) loose.Add(view.Laid[i]);
        return new BenchScene(SeparateThin(work), scale, 0, Row(System.Math.Clamp((int)(count * share), 0, count - 1)), loose, false, 0) { Stands = true };
    }

    /// <summary>Eine leere Hülse, die aus der Waffe fliegt, oder eine Patrone in der Hand: aufrecht, die Mitte im Ursprung.</summary>
    public static MeshData RoundMesh(ushort item)
    {
        var g = new GunPen();
        var ammo = Calibers.Of(item);
        var caliber = ammo?.Caliber ?? Calibers.OfCase(item) ?? Caliber.Revolver;
        g.Y = -RoundSize(caliber).Case / 2;
        Cartridge(g, caliber, ammo);
        var m = new MeshData();
        Emit(m, SeparateThin([.. g.Boxes]), 0, 0, 0, 1, 0);
        return m;
    }

    private static List<ModelBox>? LaterGunItem(ushort id)
    {
        var g = new GunPen();
        if (Calibers.Of(id) is { Case: not 0 } ammo)
        {
            // drei stehen, eine liegt davor
            var (r, length, tip) = RoundSize(ammo.Caliber);
            float gap = r * 2.35f;
            Cartridge(g, ammo.Caliber, ammo, -gap / 2, -gap * 0.4f);
            Cartridge(g, ammo.Caliber, ammo, gap / 2, -gap * 0.4f);
            Cartridge(g, ammo.Caliber, ammo, 0, gap * 0.45f);
            var lying = new GunPen { Y = -(length + tip) / 2 };
            Cartridge(lying, ammo.Caliber, ammo);
            var all = g.Boxes;
            all.AddRange(lying.Boxes.Select(b => Moved(b.Spun(90), 0.4f, r + 0.1f, gap * 1.35f)));
            return GunFit(all, 5 + (length + tip) * 1.1f);
        }
        if (Calibers.OfCase(id) is { } caliber)
        {
            var (r, length, _) = RoundSize(caliber);
            Cartridge(g, caliber, null, 0, -r * 1.2f);
            var all = g.Boxes;
            foreach (var (x, z, spin) in ((float, float, float)[])[(0.6f, r * 1.3f, 78), (-0.4f, r * 3.6f, 104)])
            {
                var lying = new GunPen { Y = -length / 2 };
                Cartridge(lying, caliber, null);
                all.AddRange(lying.Boxes.Select(b => Moved(b.Spun(spin), x, r + 0.1f, z)));
            }
            return GunFit(all, 4 + length * 1.1f);
        }
        var l = new List<ModelBox>();
        switch (id)
        {
            case ItemIds.PrimerCap:
                for (int i = 0; i < 7; i++)
                {
                    float a = i * 1.05f, d = i == 0 ? 0 : 1.5f;
                    var cup = new GunPen { Y = i % 3 * 0.02f };
                    cup.Round(0, 0.75f, 0.6f, Gt(WeaponBench.TileCopper), MathF.Cos(a) * d, MathF.Sin(a) * d);
                    if (i % 2 == 0) cup.Round(0.7f, 0.8f, 0.42f, Hole, MathF.Cos(a) * d, MathF.Sin(a) * d);
                    l.AddRange(cup.Boxes);
                }
                l.Add(Block(-2.6f, -0.3f, -2.4f, 2.6f, 0, 2.4f, Gt(WeaponBench.TileLeather)));
                return GunFit(l, 8);
            case ItemIds.PropellantDough:
                MfDiscFlat(l, 8, 8, 5, 7.4f, 4.6f, Gt(WeaponBench.TileDough), Gt(WeaponBench.TileDough));
                MfDiscFlat(l, 8, 8, 7.2f, 8.4f, 3.4f, Gt(WeaponBench.TileDough), Gt(WeaponBench.TileDough), 20);
                return MfFit(l, 10);
            case ItemIds.Propellant:
                MfHeap(l, id, 8, 8, 4, 5, 5, Gt(WeaponBench.TilePropellant));
                return MfFit(l, 11);
            case ItemIds.LeadBullet or ItemIds.HardBullet:
            {
                int metal = id == ItemIds.HardBullet ? Bright : Gt(WeaponBench.TileLead);
                foreach (var (x, z) in ((float, float)[])[(-1, -0.7f), (1, -0.7f), (0, 0.9f), (2, 0.9f), (-2, 0.9f)])
                {
                    g.Round(0, 1.1f, 0.8f, metal, x, z);
                    g.Round(1.05f, 1.6f, 0.62f, metal, x, z);
                    g.Round(1.55f, 2.0f, 0.36f, metal, x, z);
                }
                return GunFit(g.Boxes, 8.5f);
            }
            case ItemIds.GunLens:
                g.Disc(-0.3f, 0.3f, 0, 0, 2.6f, Bright);
                g.Disc(-0.42f, 0.42f, 0, 0, 2.1f, Gt(WeaponBench.TileGlass));
                return GunFit([.. g.Boxes.Select(b => b with { RotY = b.RotX == 0 ? 35 : 0 })], 9);
        }
        if (GunItems.MadeOfLater(id) is null) return null;
        ComponentForm(g, id);
        return GunFit([.. g.Boxes.Select(b => b.Spun(-48))], 11.5f);
    }

    /// <summary>Bauteile, so wie sie in der Waffe stecken: der Länge nach, die Schlossseite vorn.</summary>
    private static void ComponentForm(GunPen g, ushort id)
    {
        switch (id)
        {
            case ItemIds.SteelFrame:
                g.B(-0.42f, -3, 0.6f, 0.42f, 0.6f, 1.0f, Ground);
                g.B(-0.5f, -3, -2.2f, 0.5f, 0.6f, -1.8f, Ground);
                g.B(-0.55f, 0.1f, -2.1f, 0.55f, 0.7f, 0.9f, Ground);
                g.B(-0.7f, -3.5f, -2.1f, 0.7f, -2.9f, 0.9f, Ground);
                g.Strip(-0.5f, 0.5f, -3.6f, -0.6f, -5.4f, -4.4f, 1.3f, Ground);
                g.B(-0.2f, -3.2f, -3.6f, 0.2f, -1.2f, -3.4f, Ground);
                g.B(-0.2f, -1.4f, -3.5f, 0.2f, -1.2f, -2.1f, Ground);
                break;
            case ItemIds.GunCylinder:
                Drum(g, -1.4f, 1.4f, 0, 0, 1.7f, 6, 12, default(GunLook) with { Open = 1 }, Ground);
                g.Round(-1.9f, 2.2f, 0.3f, Bright);
                break;
            case ItemIds.BreakBreech:
                g.B(-1, -2, -1.2f, 1, 1, 0.6f, Ground);
                g.B(-0.8f, 0.9f, -1.5f, 0.8f, 2.2f, -0.7f, Ground);
                g.Disc(-1.05f, 1.05f, 1.8f, -1.1f, 0.36f, Bright);
                g.Strip(-0.2f, 0.2f, -1.2f, 0.7f, -3, 0.5f, 0.24f, Bright);
                g.Both(0.35f, 0.9f, -0.2f, 0.75f, 1.05f, 0.2f, Hole);
                break;
            case ItemIds.LeverWorks:
                g.B(-0.7f, -1.4f, -0.6f, 0.7f, 2.2f, 0.6f, Ground);
                g.B(-0.4f, -2, 0.5f, 0.4f, 1.2f, 0.95f, Bright);
                g.Strip(-0.24f, 0.24f, 1.4f, -0.5f, 0.4f, -1.9f, 0.3f, Ground);
                g.Strip(-0.24f, 0.24f, 0.4f, -1.9f, -4.0f, -2.6f, 0.3f, Ground);
                g.Strip(-0.24f, 0.24f, -4.0f, -2.6f, -4.3f, -1.5f, 0.3f, Ground);
                g.Strip(-0.24f, 0.24f, -4.3f, -1.5f, -1.0f, -0.7f, 0.3f, Ground);
                break;
            case ItemIds.TriggerGroup:
                g.B(-0.7f, -2, -0.4f, 0.7f, 2, 0.8f, Ground);
                g.Strip(-0.18f, 0.18f, -0.2f, -0.4f, 0, -1.6f, 0.34f, Bright);
                g.B(-0.24f, -1.5f, -2.1f, 0.24f, 1.4f, -1.85f, Ground);
                g.B(-0.24f, 1.2f, -2, 0.24f, 1.45f, -0.4f, Ground);
                g.Strip(-0.2f, 0.2f, -1.2f, 0.6f, -1.9f, 1.8f, 0.5f, Bright);
                g.Strip(-0.3f, 0.3f, 0.2f, 0.8f, 1.7f, 1.1f, 0.16f, Gt(WeaponBench.TileSpring));
                break;
            case ItemIds.BoltWorks:
                BoltHandle(g, -0.6f, 0, 0.62f, true);
                g.Round(1.7f, 2.3f, 0.72f, Bright);
                g.B(-0.95f, 1.8f, -0.24f, 0.95f, 2.2f, 0.24f, Bright);
                break;
            case ItemIds.PumpWorks:
                g.Both(0.6f, -3, -0.2f, 0.9f, 3, 0.2f, Bright);
                g.Round(2, 3.6f, 1.0f, Ground);
                g.B(-1, -3.4f, -0.5f, 1, -2, 0.7f, Ground);
                break;
            case ItemIds.GunReceiver:
                g.B(-0.9f, -3, -1.2f, 0.9f, 3, 0.8f, Ground);
                g.B(-0.6f, -2.9f, 0.7f, 0.6f, 2.9f, 1.15f, Ground);
                g.B(0.85f, -0.8f, -0.2f, 0.98f, 1.8f, 0.5f, Hole);
                g.B(-0.65f, -0.6f, -1.6f, 0.65f, 1.8f, -1.1f, Ground);
                g.Round(2.9f, 3.4f, 0.75f, Bright);
                break;
            case ItemIds.SelfBreech:
                g.B(-0.7f, -2.2f, -0.6f, 0.7f, 1.6f, 0.6f, Bright);
                g.Round(1.5f, 2.6f, 0.5f, Bright);
                g.B(0.6f, -0.6f, 0, 1.5f, -0.2f, 0.4f, Bright);
                g.Round(-4.2f, -2.1f, 0.4f, Gt(WeaponBench.TileSpring));
                break;
            case ItemIds.PistolSlide:
                g.B(-0.62f, -3.4f, -0.4f, 0.62f, 3.4f, 0.5f, Ground);
                g.B(-0.45f, -3.36f, 0.45f, 0.45f, 3.36f, 0.76f, Ground);
                for (int i = 0; i < 4; i++) g.Through(0.68f, -3.1f + i * 0.4f, -0.25f, -2.92f + i * 0.4f, 0.42f, Hole);
                g.B(0.15f, -0.2f, 0.3f, 0.66f, 1.2f, 0.8f, Hole);
                break;
            case ItemIds.RotaryBolt:
                g.Round(-2.4f, 1.4f, 0.6f, Silver);
                g.Round(1.3f, 2.4f, 0.5f, Silver);
                for (int i = 0; i < 4; i++) g.Turned(0, 2.0f, 0, 1.7f, 0.7f, 0.34f, 0, i * 45, Silver);
                g.B(-0.2f, -0.6f, 0.4f, 0.2f, 0.2f, 0.9f, Bright);
                break;
            case ItemIds.ModernReceiver:
                g.B(-0.66f, -3.4f, -0.4f, 0.66f, 3.2f, 0.62f, Silver);
                g.B(-0.7f, -3.5f, -1.3f, 0.7f, 0.4f, -0.35f, Silver);
                g.B(-0.72f, 0.2f, -1.9f, 0.72f, 2.4f, -0.35f, Silver);
                g.B(0.6f, 0.2f, -0.1f, 0.74f, 1.8f, 0.42f, Hole);
                Rail(g, -3.2f, 3.0f, 0.6f, Silver);
                break;
        }
    }
}
