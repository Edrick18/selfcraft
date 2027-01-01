using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Was an einer Rute für sich beweglich ist.</summary>
public enum RodPiece : byte
{
    Fixed,  // Gestell der Rolle, sitzt fest
    Winder, // Wickelholz oder Spule: dreht mit der Schnur, hinein wie hinaus
    Gear,   // das große Zahnrad, gegen die Spule
    Crank,  // die Kurbel: dreht nur beim Einholen
    Bell,   // das Glöckchen, hängt immer nach unten
}

/// <summary>Ein Teil an einem Glied der Rute; seine Kästen liegen um den Punkt (X, Y, Z) des Glieds, dort ist auch die Achse (längs X).</summary>
public sealed record RodPart(RodPiece Piece, int Joint, float X, float Y, float Z, IReadOnlyList<ModelBox> Boxes);

/// <summary>
/// Bauplan einer Rute für das Spiel: so viele Glieder dieser Länge (Pixel), wie sie gewachsen sind, und was daran sitzt. <see cref="Bend"/>: so weit neigt
/// sich die Spitze bei voller Biegung (Bogenmaß); <see cref="Limber"/>: Je größer, desto mehr biegt sich nur die Spitze.
/// </summary>
public sealed record RodForm(int Joints, float JointLength, float Butt, Func<int, IReadOnlyList<ModelBox>> Joint, IReadOnlyList<RodPart> Parts)
{
    public Func<int, (float X, float Z)> Crook { get; init; } = _ => (0, 0);
    public float Bend { get; init; } = 2.05f;
    public float Limber { get; init; } = 1.25f;

    /// <summary>Wo am letzten Glied die Schnur die Rute verlässt.</summary>
    public (float Y, float Z) Tip { get; init; }

    /// <summary>So viele Bogenmaß dreht die Spule je Block Schnur.</summary>
    public float Wind { get; init; } = 5.5f;
}

/// <summary>
/// Die Ruten aus Metall und Holz (<see cref="RodLook"/>): Ringrute, Rollenrute, Grundrute, und was ohne Schwimmer an ihrer Schnur hängt. Der Angelstock
/// steht in Models.Angling.cs. Die Schnur läuft an der Unterseite (−Z) durch die Ringe.
/// </summary>
public static partial class Models
{
    /// <summary>Zähne der beiden Räder an der Rolle; danach drehen sie gegeneinander.</summary>
    public const int ReelTeeth = 7, ReelGearTeeth = 16;

    private static readonly RodForm?[] RodForms = new RodForm?[8];

    public static RodForm RodFormOf(RodLook look)
    {
        lock (Lock)
            return RodForms[(int)look] ??= look switch
            {
                RodLook.Ringed => RingedForm(),
                RodLook.Geared => GearedForm(),
                RodLook.Ledger => LedgerForm(),
                >= RodLook.Pole => VariantRodForm(look), // Content/Variants
                _ => new RodForm(RodJoints, RodJointLength, RodButt, RodJoint, [new RodPart(RodPiece.Winder, 1, 0, RodWinderAt.Y, RodWinderAt.Z, RodWinder)])
                    { Crook = RodCrook, Tip = (RodJointLength - 0.4f, -0.6f) },
            };
    }

    // ---------------- Bausteine ----------------

    /// <summary>Rundes Stück um die Achse der Rute (Y).</summary>
    private static void Rod8(List<ModelBox> l, float from, float to, float radius, int tile, int end = -1)
    {
        float c = radius * 0.6f;
        l.Add(AB(-radius, from, -c, radius, to, c, tile, end));
        l.Add(AB(-c, from + 0.03f, -radius, c, to - 0.03f, radius, tile, end));
    }

    /// <summary>Ein Ring quer zur Rute, durch den die Schnur läuft, um (0, y, z); seine zwei Füße sind mit Garn an die Rute gewickelt.</summary>
    private static void RodRing(List<ModelBox> l, float y, float z, float radius, float thick, float rod, int tile, int thread)
    {
        const int sides = 8;
        float wide = (radius + thick) * MathF.Tan(MathF.PI / sides) + 0.02f;
        for (int k = 0; k < sides; k++)
            l.Add(AB(-wide, y - thick - (k & 1) * 0.08f, z - radius - thick, wide, y + thick - (k & 1) * 0.08f, z - radius + thick, tile) with { RotY = k * 45, Ox = 0, Oy = y, Oz = z });
        l.Add(AB(-0.16f, y - 1.15f, -rod - 0.24f, 0.16f, y + 1.15f, -rod + 0.1f, tile));
        Rod8(l, y - 1.05f, y - 0.4f, rod + 0.17f, thread);
        Rod8(l, y + 0.4f, y + 1.05f, rod + 0.17f, thread);
    }

    /// <summary>Scheibe um die Achse X.</summary>
    private static void Disc(List<ModelBox> l, float x0, float x1, float radius, int tile, int end = -1)
    {
        float w = radius * 0.414f;
        for (int k = 0; k < 4; k++)
            l.Add(AB(x0 + k * 0.08f, -radius, -w, x1 + k * 0.08f, radius, w, tile, end) with { RotX = k * 45 });
    }

    /// <summary>Zahnrad um die Achse X.</summary>
    private static void Cog(List<ModelBox> l, float x0, float x1, float radius, int teeth, int tile)
    {
        Disc(l, x0, x1 - 0.24f, radius, tile);
        for (int k = 0; k < teeth; k++)
            l.Add(AB(x0 + 0.12f, radius - 0.25f, -0.2f, x1 - 0.12f, radius + 0.42f, 0.2f, tile) with { RotX = 360f * k / teeth });
    }

    /// <summary>Stab längs X auf dem Kreis um die Achse.</summary>
    private static ModelBox Pillar(float x0, float x1, float radius, float half, float around, int tile) =>
        AB(x0, radius - half, -half, x1, radius + half, half, tile) with { RotX = around };

    // ---------------- Ringrute ----------------

    private const int RingedJoints = 12;
    private const float RingedLength = 3.4f, RingedButt = 6.4f;

    private static float RingedRadius(int joint) => 0.82f - joint * 0.05f;

    /// <summary>Abstand der Schnur von der Achse der Rute; zur Spitze hin werden die Ringe kleiner.</summary>
    private static float RingedLine(int joint) => RingedRadius(joint) + 1.25f - joint * 0.07f;

    /// <summary>Geschabtes, helles Holz, schlank und lang; der Griff aus Kork, Kupferringe mit roten Wicklungen, eine Holzspule auf einem Kupferstift.</summary>
    private static RodForm RingedForm() => new(RingedJoints, RingedLength, RingedButt, RingedJoint, [new RodPart(RodPiece.Winder, 1, 0, 1.75f, -2.5f, WoodSpool())])
    {
        Crook = j => j switch { 3 => (0.8f, -1), 6 => (-0.6f, 1.2f), 9 => (0.7f, -0.8f), _ => (0, 0) },
        Bend = 2.35f, Limber = 1.1f, Tip = (RingedLength - 0.55f, -RingedLine(RingedJoints - 1)), Wind = 7,
    };

    private static IReadOnlyList<ModelBox> RingedJoint(int joint)
    {
        var l = new List<ModelBox>();
        const int wood = Angling.TileAsh, thread = Angling.TileThread, copper = Angling.TileBrightCopper;
        float r = RingedRadius(joint), z = -RingedLine(joint);
        bool last = joint == RingedJoints - 1;
        Rod8(l, joint == 0 ? 1.9f : -0.25f, RingedLength, r, wood, last ? Angling.TileRodEnd : -1);
        switch (joint)
        {
            case 0: // Griff aus Korkscheiben, bauchig, unten eine Kappe aus Kupfer
                Rod8(l, -RingedButt, -5.5f, r + 0.42f, copper);
                float[] belly = [0.34f, 0.5f, 0.6f, 0.62f, 0.54f, 0.4f, 0.28f];
                for (int k = 0; k < belly.Length; k++) Rod8(l, -5.55f + k * 1.08f, -4.52f + k * 1.08f, r + belly[k], Angling.TileCork);
                Rod8(l, 1.95f, 2.75f, r + 0.2f, thread);
                break;
            case 1: // Sattel der Spule: ein Holzfuß unter zwei Kupferbändern
                l.Add(AB(-0.42f, 0.3f, -r - 0.62f, 0.42f, 3.15f, -r + 0.2f, wood, Angling.TileRodEnd));
                l.Add(AB(-0.3f, 1.2f, -2.5f, 0.3f, 2.3f, -r - 0.5f, wood, Angling.TileRodEnd));
                foreach (float y in (float[])[0.45f, 2.5f])
                {
                    Rod8(l, y, y + 0.5f, r + 0.16f, copper);
                    l.Add(AB(-0.56f, y + 0.04f, -r - 0.76f, 0.56f, y + 0.46f, -r, copper));
                }
                break;
        }
        if (joint is 2 or 4 or 6 or 8 or 9 or 10) RodRing(l, 1.7f, z, 0.98f - joint * 0.055f, 0.15f, r, copper, thread);
        if (last)
        {
            RodRing(l, RingedLength - 0.75f, z, 0.36f, 0.13f, r, copper, thread);
            Rod8(l, RingedLength - 0.3f, RingedLength + 0.1f, r + 0.1f, copper);
        }
        if (joint > 0) l.Add(AB(-0.08f, joint == 1 ? 2.3f : -0.25f, z - 0.08f, 0.08f, last ? RingedLength - 0.6f : RingedLength + 0.1f, z + 0.08f, Angling.TileLine));
        return Separate(l);
    }

    /// <summary>Spule aus gedrechseltem Holz: zwei Scheiben, dazwischen die Schnur, durch die Mitte ein Kupferstift mit Knauf zum Drehen.</summary>
    private static IReadOnlyList<ModelBox> WoodSpool()
    {
        var l = new List<ModelBox>();
        Disc(l, -0.62f, 0.38f, 1.2f, Angling.TileLine);
        Disc(l, -1.15f, -0.78f, 1.65f, Angling.TileRodWood);
        Disc(l, 0.55f, 0.92f, 1.65f, Angling.TileRodWood);
        l.Add(AB(-1.6f, -0.26f, -0.26f, 1.6f, 0.26f, 0.26f, Angling.TileBrightCopper));
        l.Add(AB(-2.15f, 0.82f, -0.24f, -0.9f, 1.3f, 0.24f, Angling.TileCork, Angling.TileBrightCopper)); // Knauf am Rand
        l.Add(AB(1.1f, -1.3f, -0.2f, 1.4f, 1.3f, 0.2f, Angling.TileBrightCopper)); // Speiche: Man sieht, dass sie dreht
        return Separate(l);
    }

    // ---------------- Rolle mit Zahnrädern ----------------

    /// <summary>
    /// Rolle um ihre Achse (längs X): ein Gestell aus zwei Platten und Stäben, darin die Spule; links außen treibt das große Rad das Ritzel der Spule, an
    /// ihm sitzt die Kurbel. <paramref name="radius"/> und <paramref name="wide"/>: halbe Größe der Platten und halbe Breite dazwischen.
    /// </summary>
    private static List<RodPart> Reel(int joint, float y, float z, float radius, float wide, float rod, int plate, int fitting, int knob, bool star)
    {
        var frame = new List<ModelBox>();
        Disc(frame, -wide - 0.36f, -wide, radius, plate);
        Disc(frame, wide - 0.24f, wide + 0.12f, radius, plate);
        for (int k = 0; k < 5; k++) frame.Add(Pillar(-wide - 0.1f, wide + 0.2f, radius - 0.32f, 0.2f, 36 + k * 72, fitting));
        // Fuß: von der Rolle an die Rute, mit zwei Schellen
        float top = -z - rod; // so weit ist es von der Achse bis zur Rute
        frame.Add(AB(-0.4f, -0.9f, radius * 0.55f, 0.4f, 0.9f, top + 0.15f, fitting));
        frame.Add(AB(-0.5f, -2.1f, top - 0.3f, 0.5f, 2.1f, top + 0.2f, fitting));

        var spool = new List<ModelBox>();
        Disc(spool, -wide + 0.22f, wide - 0.62f, radius * 0.72f, Angling.TileFineLine);
        spool.Add(AB(-wide - 1.05f, -0.24f, -0.24f, wide + 0.75f, 0.24f, 0.24f, fitting));
        Cog(spool, -wide - 0.98f, -wide - 0.3f, 0.62f, ReelTeeth, Angling.TileGear);
        Disc(spool, wide + 0.24f, wide + 0.5f, radius * 0.62f, plate); // die drehende Scheibe rechts, mit vier Nieten
        for (int k = 0; k < 4; k++) spool.Add(Pillar(wide + 0.3f, wide + 0.92f, radius * 0.4f, 0.17f, 45 + k * 90, fitting));

        // Achse des großen Rads: so weit von der der Spule, dass die Zähne ineinandergreifen, schräg nach vorn unten
        const float big = 1.62f;
        float apart = big + 0.62f + 0.3f, gy = y - apart * 0.8f, gz = z - apart * 0.6f, left = -wide - 1.0f;
        var gear = new List<ModelBox>();
        Cog(gear, left, left + 0.62f, big, ReelGearTeeth, Angling.TileGear);
        gear.Add(AB(left - 0.2f, -0.45f, -0.45f, left + 0.3f, 0.45f, 0.45f, fitting));

        var crank = new List<ModelBox>
        {
            AB(left - 0.95f, -0.3f, -0.3f, -wide + 0.1f, 0.3f, 0.3f, fitting),
            AB(left - 0.88f, -0.75f, -0.34f, left - 0.5f, 2.55f, 0.34f, fitting),
            AB(left - 2.4f, 1.9f, -0.42f, left - 0.8f, 2.74f, 0.42f, knob, fitting),
            AB(left - 2.2f, 2.0f, -0.52f, left - 1.1f, 2.64f, 0.52f, knob),
        };
        if (star) // Bremsstern unter der Kurbel
            for (int k = 0; k < 5; k++) crank.Add(AB(left - 0.45f, 0.2f, -0.2f, left - 0.24f, 1.25f, 0.2f, Angling.TileBrass) with { RotX = 36 + k * 72 });
        return
        [
            new RodPart(RodPiece.Fixed, joint, 0, y, z, Separate(frame)),
            new RodPart(RodPiece.Winder, joint, 0, y, z, Separate(spool)),
            new RodPart(RodPiece.Gear, joint, 0, gy, gz, Separate(gear)),
            new RodPart(RodPiece.Crank, joint, 0, gy, gz, Separate(crank)),
        ];
    }

    // ---------------- Rollenrute ----------------

    private const int GearedJoints = 11;
    private const float GearedLength = 3.6f, GearedButt = 7.2f;

    private static float GearedRadius(int joint) => 0.9f - joint * 0.06f;

    private static float GearedLine(int joint) => GearedRadius(joint) + 1.05f - joint * 0.06f;

    /// <summary>Gesplisstes Rohr, honigfarben mit dunklen Knoten, aus drei Teilen mit Bronzehülsen gesteckt; ledergewickelter Griff, darüber die Rolle.</summary>
    private static RodForm GearedForm() => new(GearedJoints, GearedLength, GearedButt, GearedJoint,
        Reel(1, 1.3f, -4.1f, 2.35f, 1.15f, GearedRadius(1), Angling.TileReelSide, Angling.TileBrass, Angling.TileRodEnd, star: false))
    {
        Bend = 1.95f, Limber = 1.35f, Tip = (GearedLength - 0.55f, -GearedLine(GearedJoints - 1)), Wind = 6,
    };

    private static IReadOnlyList<ModelBox> GearedJoint(int joint)
    {
        var l = new List<ModelBox>();
        const int cane = Angling.TileCane, knot = Angling.TileCaneKnot, bronze = Angling.TileBrass, thread = Angling.TileFineLine;
        float r = GearedRadius(joint), z = -GearedLine(joint);
        bool last = joint == GearedJoints - 1;
        Rod8(l, joint == 0 ? 2.4f : -0.25f, GearedLength, r, cane, last ? Angling.TileRodEnd : -1);
        switch (joint)
        {
            case 0: // Griff: Leder zwischen zwei Bronzeringen, unten ein Knauf
                Rod8(l, -GearedButt, -6.3f, r + 0.62f, bronze);
                Rod8(l, -6.4f, -5.9f, r + 0.36f, bronze);
                for (int k = 0; k < 7; k++) Rod8(l, -5.95f + k * 1.1f, -4.9f + k * 1.1f, r + 0.36f + (k & 1) * 0.09f, Angling.TileLeather);
                Rod8(l, 1.75f, 2.5f, r + 0.42f, bronze);
                break;
            case 1:
                Rod8(l, -0.95f, -0.35f, r + 0.24f, bronze);
                Rod8(l, 2.9f, 3.45f, r + 0.24f, bronze);
                break;
            case 2: // zweiter Griff vor der Rolle
                for (int k = 0; k < 3; k++) Rod8(l, 0.2f + k * 0.85f, 1.0f + k * 0.85f, r + 0.28f - k * 0.05f, Angling.TileLeather);
                Rod8(l, 2.75f, 3.1f, r + 0.22f, bronze);
                break;
            case 4 or 8: // Steckhülse
                Rod8(l, -0.6f, 1.15f, r + 0.2f, bronze);
                Rod8(l, 1.1f, 1.5f, r + 0.32f, bronze);
                break;
            default:
                Rod8(l, 0.35f + joint * 0.13f % 0.5f, 0.75f + joint * 0.13f % 0.5f, r + 0.09f, knot);
                break;
        }
        if (joint is 3 or 5 or 6 or 7 or 9) RodRing(l, 2.3f, z, 0.86f - joint * 0.045f, 0.14f, r, bronze, thread);
        if (last)
        {
            RodRing(l, GearedLength - 0.75f, z, 0.34f, 0.13f, r, bronze, thread);
            Rod8(l, GearedLength - 0.3f, GearedLength + 0.12f, r + 0.12f, bronze);
        }
        if (joint > 0) l.Add(AB(-0.07f, joint == 1 ? 2.2f : -0.25f, z - 0.07f, 0.07f, last ? GearedLength - 0.6f : GearedLength + 0.1f, z + 0.07f, Angling.TileFineLine));
        return Separate(l);
    }

    // ---------------- Grundrute ----------------

    private const int LedgerJoints = 9;
    private const float LedgerLength = 3.1f, LedgerButt = 7.6f;

    private static float LedgerRadius(int joint) => joint < 6 ? 1.12f - joint * 0.085f : 0.44f - (joint - 6) * 0.08f;

    private static float LedgerLine(int joint) => LedgerRadius(joint) + 1.2f - joint * 0.07f;

    /// <summary>
    /// Kurz und dick, sechskantiger, blau angelassener Stahl; nur das letzte Drittel ist eine feine, blanke Zitterspitze, an der das Glöckchen hängt. Eine
    /// schwere Rolle mit Bremsstern, ein langer Griff, den man sich unter den Arm klemmt.
    /// </summary>
    private static RodForm LedgerForm() => new(LedgerJoints, LedgerLength, LedgerButt, LedgerJoint,
        [.. Reel(1, 1.2f, -4.75f, 2.75f, 1.45f, LedgerRadius(1), Angling.TileSteelBright, Angling.TileSteel, Angling.TileLeather, star: true),
            new RodPart(RodPiece.Bell, LedgerJoints - 1, -1.05f, 1.75f, 0, Bell())])
    {
        Bend = 1.5f, Limber = 2.6f, Tip = (LedgerLength - 0.55f, -LedgerLine(LedgerJoints - 1)), Wind = 4.5f,
    };

    private static IReadOnlyList<ModelBox> LedgerJoint(int joint)
    {
        var l = new List<ModelBox>();
        const int steel = Angling.TileSteel, bright = Angling.TileSteelBright, thread = Angling.TileFineLine;
        float r = LedgerRadius(joint), z = -LedgerLine(joint);
        bool last = joint == LedgerJoints - 1;
        Rod8(l, joint == 0 ? 2.3f : -0.25f, LedgerLength, r, joint < 6 ? steel : bright, last ? bright : -1);
        switch (joint)
        {
            case 0:
                Rod8(l, -LedgerButt, -6.5f, r + 0.5f, bright);
                Rod8(l, -6.6f, 1.6f, r + 0.24f, Angling.TileLeather);
                for (int k = 0; k < 4; k++) Rod8(l, -5.9f + k * 2.05f, -5.4f + k * 2.05f, r + 0.38f, Angling.TileLeather); // Wülste, damit die Hand nicht rutscht
                Rod8(l, 1.5f, 2.35f, r + 0.34f, bright);
                break;
            case 1:
                Rod8(l, -1.15f, -0.5f, r + 0.26f, bright);
                Rod8(l, 2.55f, 3.05f, r + 0.26f, bright);
                break;
            case 3:
                Rod8(l, 0.2f, 1.0f, r + 0.2f, bright);
                break;
            case 6: // hier steckt die Zitterspitze im Rohr
                Rod8(l, -0.7f, 0.85f, r + 0.34f, steel);
                Rod8(l, 0.8f, 1.2f, r + 0.2f, bright);
                break;
        }
        if (joint is 2 or 3 or 4 or 5 or 7) RodRing(l, 1.9f, z, 0.98f - joint * 0.055f, 0.18f, r, bright, thread);
        if (last)
        {
            RodRing(l, LedgerLength - 0.75f, z, 0.4f, 0.16f, r, bright, thread);
            Rod8(l, LedgerLength - 0.3f, LedgerLength + 0.12f, r + 0.14f, bright);
            // Klemme mit dem Arm, an dem das Glöckchen hängt
            Rod8(l, 1.35f, 1.7f, r + 0.2f, Angling.TileBrass);
            l.Add(AB(-1.2f, 1.62f, -0.13f, -r, 1.9f, 0.13f, Angling.TileBrass));
        }
        if (joint > 0) l.Add(AB(-0.09f, joint == 1 ? 2.2f : -0.25f, z - 0.09f, 0.09f, last ? LedgerLength - 0.6f : LedgerLength + 0.1f, z + 0.09f, thread));
        return Separate(l);
    }

    /// <summary>Glöckchen, Ursprung an der Öse: Krone, bauchiger Mantel, ausgestellter Rand, innen dunkel, darunter schaut der Klöppel hervor.</summary>
    private static IReadOnlyList<ModelBox> Bell()
    {
        var l = new List<ModelBox>();
        const int bronze = Angling.TileBell;
        l.Add(AB(-0.14f, -0.55f, -0.14f, 0.14f, 0.12f, 0.14f, Angling.TileSteelBright));
        Rod8(l, -0.85f, -0.4f, 0.45f, bronze);
        Rod8(l, -1.45f, -0.75f, 0.78f, bronze);
        Rod8(l, -1.95f, -1.35f, 0.94f, bronze);
        Rod8(l, -2.35f, -1.9f, 1.22f, bronze);
        l.Add(AB(-0.8f, -2.42f, -0.8f, 0.8f, -2.2f, 0.8f, Angling.TileBellMouth));
        l.Add(AB(-0.3f, -2.85f, -0.3f, 0.3f, -2.3f, 0.3f, Angling.TileGear));
        return Separate(l);
    }

    // ---------------- Blinker und Senkblei ----------------

    /// <summary>So lang ist ein Blinker von der Öse bis ans Ende der Quaste (Pixel).</summary>
    public const float SpinnerLength = 7.6f;

    /// <summary>Ein Blinker, Ursprung an der Öse, er hängt nach unten (−Y): gewölbter Löffel aus blankem Metall, hinten der Haken mit einer roten Quaste.</summary>
    public static IReadOnlyList<ModelBox> SpinnerShape(BaitKind kind)
    {
        var l = new List<ModelBox>();
        bool bronze = kind == BaitKind.BronzeSpinner;
        int metal = Angling.TileOf(bronze ? Angling.TileSpinnerBronze : Angling.TileSpinner);
        // Öse
        l.Add(AB(-0.34f, -0.16f, -0.13f, 0.34f, 0.12f, 0.13f, Angling.TileSteelBright));
        l.Add(AB(-0.34f, -0.75f, -0.12f, -0.1f, -0.1f, 0.12f, Angling.TileSteelBright));
        l.Add(AB(0.1f, -0.75f, -0.12f, 0.34f, -0.1f, 0.12f, Angling.TileSteelBright));
        // der Löffel: Bronze ist schmaler und dicker, Kupfer ein breites Blatt
        ReadOnlySpan<(float Half, float Z, float Tilt)> spoon = bronze
            ? [(0.42f, 0, 14), (0.78f, 0.24f, 8), (0.92f, 0.38f, 0), (0.8f, 0.3f, -8), (0.5f, 0.08f, -14)]
            : [(0.5f, 0, 20), (1.02f, 0.32f, 11), (1.3f, 0.52f, 0), (1.12f, 0.4f, -11), (0.62f, 0.1f, -20)];
        float thick = bronze ? 0.24f : 0.16f;
        for (int k = 0; k < spoon.Length; k++)
        {
            var (half, z, tilt) = spoon[k];
            float y = -0.95f - k * 0.92f;
            l.Add(new ModelBox(-half, y - 0.56f, z - thick, half, y + 0.56f, z + thick, metal) with { RotX = tilt, Ox = 0, Oy = y, Oz = z });
        }
        // Haken mit zwei Spitzen, daran die Quaste
        l.Add(AB(-0.13f, -6.6f, -0.13f, 0.13f, -4.7f, 0.13f, Angling.TileSteelBright));
        foreach (int side in (int[])[-1, 1])
        {
            l.Add(AB(System.Math.Min(0, side * 0.85f), -6.72f, -0.12f, System.Math.Max(0, side * 0.85f), -6.44f, 0.12f, Angling.TileSteelBright));
            l.Add(AB(System.Math.Min(side * 0.62f, side * 0.9f), -6.6f, -0.12f, System.Math.Max(side * 0.62f, side * 0.9f), -5.7f, 0.12f, Angling.TileSteelBright));
        }
        l.Add(AB(-0.3f, -5.6f, -0.3f, 0.3f, -5.05f, 0.3f, Angling.TileFineLine));
        for (int k = 0; k < 5; k++)
            l.Add(AB(-0.13f, -SpinnerLength + (k & 1) * 0.5f, 0.16f, 0.13f, -5.3f, 0.36f, Angling.TileTuft) with { RotY = k * 72, RotX = 0, Ox = 0, Oy = -5.3f, Oz = 0 });
        return Separate(l);
    }

    /// <summary>
    /// Senkblei (aus Zinn), Ursprung an der Öse, es hängt nach unten: eine Birne mit Gusskante. Der Haken mit dem Köder ist ein eigenes Teil
    /// (<see cref="HookWith"/>).
    /// </summary>
    public static IReadOnlyList<ModelBox> Sinker => field ??= Separate(BuildSinker());

    /// <summary>So weit reicht es unter seine Öse (Pixel).</summary>
    public const float SinkerDrop = 3.5f;

    private static List<ModelBox> BuildSinker()
    {
        var l = new List<ModelBox>();
        const int tin = Angling.TileSinker;
        l.Add(AB(-0.3f, -0.2f, -0.12f, 0.3f, 0.1f, 0.12f, Angling.TileSteelBright));
        foreach (int side in (int[])[-1, 1]) l.Add(AB(side < 0 ? -0.3f : 0.08f, -0.8f, -0.11f, side < 0 ? -0.08f : 0.3f, -0.1f, 0.11f, Angling.TileSteelBright));
        Rod8(l, -1.35f, -0.65f, 0.55f, tin);
        Rod8(l, -2.1f, -1.25f, 0.95f, tin);
        Rod8(l, -3.1f, -2.0f, 1.32f, tin);
        Rod8(l, -SinkerDrop, -3.0f, 1.0f, tin);
        l.Add(AB(-1.42f, -3.0f, -0.1f, 1.42f, -1.4f, 0.1f, tin)); // Naht der Gussform
        return l;
    }

    // ---------------- Als Gegenstand ----------------

    /// <summary>Einen Kasten, wie er liegt, als Ganzes noch um Z um (cx, cy) drehen.</summary>
    private static ModelBox Tilted(ModelBox b, float turn, float cx, float cy)
    {
        var (s, c) = SinCos(turn);
        float x = b.Ox - cx, y = b.Oy - cy, dx = x * c - y * s + cx - b.Ox, dy = x * s + y * c + cy - b.Oy;
        return b with { X0 = b.X0 + dx, X1 = b.X1 + dx, Y0 = b.Y0 + dy, Y1 = b.Y1 + dy, Ox = b.Ox + dx, Oy = b.Oy + dy, RotZ = b.RotZ + turn };
    }

    /// <summary>
    /// Eine der neuen Ruten als Gegenstand: gerade und schräg über das Feld, dicker als in der Hand, die Rolle größer; von der Spitze hängt, womit man sie
    /// wirft (Blinker, Schwimmer oder Senkblei).
    /// </summary>
    private static void RodSmallOf(List<ModelBox> l, RodLook look)
    {
        const float turn = -42, long0 = 20.25f;
        var form = RodFormOf(look);
        float whole = form.Joints * form.JointLength, shrink = long0 / (whole + form.Butt), middle = (whole - form.Butt) / 2, fat = look == RodLook.Ledger ? 0.82f : 0.8f;
        // Im Symbol zeigt die Unterseite nach rechts unten: X = −z, Z = x. Gedreht wird dabei nur um eine Achse je Kasten
        ModelBox Lay(ModelBox b, float at, float along, float across, float z0) => b with
        {
            X0 = 8 - z0 * fat - b.Z1 * across, X1 = 8 - z0 * fat - b.Z0 * across, Z0 = 8 + b.X0 * across, Z1 = 8 + b.X1 * across,
            Y0 = 8 + (at - middle) * shrink + b.Y0 * along, Y1 = 8 + (at - middle) * shrink + b.Y1 * along,
            Ox = 8 - z0 * fat - b.Oz * across, Oy = 8 + (at - middle) * shrink + b.Oy * along, Oz = 8 + b.Ox * across, RotX = 0, RotZ = b.RotX,
        };
        for (int j = 0; j < form.Joints; j++)
            foreach (var b in form.Joint(j)) l.Add(Tilted(Lay(b, j * form.JointLength, shrink, fat, 0), turn, 8, 8));
        foreach (var part in form.Parts)
        {
            if (part.Piece == RodPiece.Bell) continue;
            float size = look == RodLook.Ringed ? 0.86f : 0.68f;
            foreach (var b in part.Boxes)
            {
                // Rad und Kurbel sitzen um die Rolle, deshalb in ihrem Maß verschoben und nicht in dem der Rute
                var reel = form.Parts[0];
                var moved = b with { Y0 = b.Y0 + part.Y - reel.Y, Y1 = b.Y1 + part.Y - reel.Y, Oy = b.Oy + part.Y - reel.Y, Z0 = b.Z0 + part.Z - reel.Z, Z1 = b.Z1 + part.Z - reel.Z, Oz = b.Oz + part.Z - reel.Z };
                l.Add(Tilted(Lay(moved, part.Joint * form.JointLength + reel.Y, size, size, reel.Z * 0.85f), turn, 8, 8));
            }
        }
        var (s, c) = SinCos(turn);
        float reach = (whole - middle) * shrink, tipX = 8 - s * reach, tipY = 8 + c * reach;
        void Hang(IReadOnlyList<ModelBox> boxes, float line, float scale, float yaw = 0)
        {
            l.Add(AB(tipX - 0.13f, tipY - line, 7.87f, tipX + 0.13f, tipY - 0.2f, 8.13f, look == RodLook.Ringed ? Angling.TileLine : Angling.TileFineLine));
            foreach (var b in boxes)
                l.Add(b with
                {
                    X0 = tipX + b.X0 * scale, X1 = tipX + b.X1 * scale, Y0 = tipY - line + b.Y0 * scale, Y1 = tipY - line + b.Y1 * scale, Z0 = 8 + b.Z0 * scale, Z1 = 8 + b.Z1 * scale,
                    Ox = tipX + b.Ox * scale, Oy = tipY - line + b.Oy * scale, Oz = 8 + b.Oz * scale, RotY = b.RotY + yaw,
                });
        }
        switch (look)
        {
            case RodLook.Ringed: Hang(SpinnerShape(BaitKind.Spinner), 2.4f, 0.95f); break;
            case RodLook.Winch or RodLook.Carbon: Hang(SpinnerShape(BaitKind.BronzeSpinner), 2.4f, 0.95f); break;
            case RodLook.Pole: Hang([.. Float.Select(b => b with { Y0 = b.Y0 - 3, Y1 = b.Y1 - 3 })], 2.6f, 0.8f); break;
            case RodLook.Geared or RodLook.Power: Hang([.. Float.Select(b => b with { Y0 = b.Y0 - 3, Y1 = b.Y1 - 3 })], 3, 0.72f); break;
            default:
                Hang(Sinker, 3.4f, 1.05f);
                var bell = form.Parts.First(p => p.Piece == RodPiece.Bell);
                foreach (var b in bell.Boxes)
                    l.Add(b with { X0 = tipX - 1.5f + b.X0, X1 = tipX - 1.5f + b.X1, Y0 = tipY - 0.3f + b.Y0, Y1 = tipY - 0.3f + b.Y1, Z0 = 8.2f + b.Z0, Z1 = 8.2f + b.Z1 });
                break;
        }
    }

    /// <summary>Ein Blinker als Gegenstand: groß und schräg über das Feld.</summary>
    private static void SpinnerSmall(List<ModelBox> l, BaitKind kind)
    {
        const float scale = 2.1f;
        foreach (var b in SpinnerShape(kind))
            l.Add(Tilted(b with
            {
                X0 = 8 + b.X0 * scale, X1 = 8 + b.X1 * scale, Y0 = 16 + b.Y0 * scale, Y1 = 16 + b.Y1 * scale, Z0 = 8 + b.Z0 * scale, Z1 = 8 + b.Z1 * scale,
                Ox = 8 + b.Ox * scale, Oy = 16 + b.Oy * scale, Oz = 8 + b.Oz * scale,
            }, -38, 8, 8));
    }
}
