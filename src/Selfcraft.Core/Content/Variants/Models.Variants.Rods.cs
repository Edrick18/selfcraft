using Selfcraft.Core.Content;
using Selfcraft.Core.World;
using T = Selfcraft.Core.Content.VariantTiles;

namespace Selfcraft.Core.Meshing;

/// <summary>Die vier Ruten der Gruppe „Ausführungen“ (<see cref="Angling.More"/>): Stipprute, Haspelrute, Elektrorute, Karbonrute. Gebaut aus denselben Bausteinen wie die übrigen.</summary>
public static partial class Models
{
    /// <summary>Kachel dieser Gruppe in der Zählung, die <see cref="AB"/> erwartet.</summary>
    private static int RodTile(int k) => Vt(k) - Angling.TileOf(0);

    private static RodForm VariantRodForm(RodLook look) => look switch
    {
        RodLook.Pole => PoleForm(),
        RodLook.Winch => WinchForm(),
        RodLook.Power => PowerForm(),
        _ => CarbonForm(),
    };

    /// <summary>Die Schnur an der Unterseite eines Glieds.</summary>
    private static void RodLine(List<ModelBox> l, int joint, float from, float length, bool last, float z, int tile) =>
        l.Add(AB(-0.08f, joint == 1 ? from : -0.25f, z - 0.08f, 0.08f, last ? length - 0.6f : length + 0.1f, z + 0.08f, tile));

    // ---------------- Stipprute ----------------

    private const int PoleJoints = 13;
    private const float PoleLength = 3.35f, PoleButt = 7.4f;

    private static float PoleRadius(int joint) => 1.02f - joint * 0.06f;

    /// <summary>Sehr lang und steif: drei Haselstangen, mit Bronzehülsen ineinandergesteckt. Die Schnur sitzt fest an einer Öse der Spitze, ihr Rest liegt auf einer Wickelgabel.</summary>
    private static RodForm PoleForm() => new(PoleJoints, PoleLength, PoleButt, PoleJoint, [new RodPart(RodPiece.Winder, 1, 0, 1.7f, -2.1f, PoleFork())])
    {
        Crook = j => j switch { 4 => (-0.5f, 0.7f), 8 => (0.6f, -0.6f), _ => (0, 0) },
        Bend = 1.55f, Limber = 1.5f, Tip = (PoleLength - 0.3f, -0.75f), Wind = 6,
    };

    private static IReadOnlyList<ModelBox> PoleJoint(int joint)
    {
        var l = new List<ModelBox>();
        int bronze = RodTile(T.Bronze);
        const int wood = Angling.TileRodWood, thread = Angling.TileThread;
        float r = PoleRadius(joint);
        bool last = joint == PoleJoints - 1;
        Rod8(l, joint == 0 ? 2.1f : -0.25f, PoleLength, r, wood, last ? Angling.TileRodEnd : -1);
        switch (joint)
        {
            case 0: // Griff: mit Leder umwickelt, unten ein Schuh aus Bronze zum Aufstützen
                Rod8(l, -PoleButt, -6.6f, r + 0.1f, bronze);
                Rod8(l, -6.7f, -5.7f, r + 0.36f, bronze);
                for (int k = 0; k < 8; k++) Rod8(l, -5.7f + k * 0.98f, -4.76f + k * 0.98f, r + 0.2f + (k & 1) * 0.08f, Angling.TileLeather);
                Rod8(l, 1.9f, 2.5f, r + 0.28f, bronze);
                break;
            case 1: // Sattel der Wickelgabel
                l.Add(AB(-0.3f, 1.1f, -1.7f, 0.3f, 2.3f, -r + 0.1f, wood, Angling.TileRodEnd));
                Rod8(l, 0.35f, 0.95f, r + 0.15f, thread);
                Rod8(l, 2.45f, 3.05f, r + 0.15f, thread);
                break;
            case 4 or 8: // Steckhülse mit zwei Wülsten
                Rod8(l, -1, 1.5f, r + 0.22f, bronze);
                Rod8(l, -1.1f, -0.7f, r + 0.38f, bronze);
                Rod8(l, 1.3f, 1.7f, r + 0.38f, bronze);
                break;
            default: // Astknoten
                Rod8(l, 0.6f + joint * 0.17f % 1.6f, 1.1f + joint * 0.17f % 1.6f, r + 0.1f, Angling.TileRodEnd);
                break;
        }
        if (last)
        {
            Rod8(l, PoleLength - 0.9f, PoleLength + 0.1f, r + 0.13f, bronze);
            l.Add(AB(-0.1f, PoleLength - 0.45f, -0.95f, 0.1f, PoleLength - 0.15f, -r, bronze));
        }
        else if (joint > 0) RodLine(l, joint, 2.6f, PoleLength, false, -r - 0.16f, Angling.TileLine);
        if (joint % 3 == 2) Rod8(l, 2.5f, 2.72f, r + 0.22f, Angling.TileLine); // hier läuft sie einmal herum
        return Separate(l);
    }

    private static List<ModelBox> PoleFork()
    {
        var l = new List<ModelBox>();
        int bronze = RodTile(T.Bronze);
        foreach (float y in (float[])[-1.5f, 1.2f])
        {
            l.Add(AB(-1.05f, y, -0.2f, 1.05f, y + 0.34f, 0.2f, bronze));
            foreach (float x in (float[])[-1.25f, 0.95f]) l.Add(AB(x, y < 0 ? y - 0.55f : y, -0.2f, x + 0.3f, y < 0 ? y + 0.34f : y + 0.9f, 0.2f, bronze));
        }
        l.Add(AB(-0.3f, -1.5f, -0.24f, 0.3f, 1.5f, 0.24f, bronze));
        for (int k = 0; k < 4; k++) l.Add(AB(-0.85f + k * 0.42f, -1.25f + (k & 1) * 0.05f, -0.42f, -0.5f + k * 0.42f, 1.3f - (k & 1) * 0.05f, 0.42f, Angling.TileLine));
        return l;
    }

    // ---------------- Haspelrute ----------------

    private const int WinchJoints = 12;
    private const float WinchLength = 3.35f, WinchButt = 7;

    private static float WinchRadius(int joint) => 0.94f - joint * 0.06f;

    private static float WinchLine(int joint) => WinchRadius(joint) + 1.15f - joint * 0.065f;

    /// <summary>Dunkles Holz mit Eisenringen; darunter eine offene Haspel aus Eisen: zwei vierarmige Kreuze, verbunden durch Stäbe, auf denen die Schnur liegt.</summary>
    private static RodForm WinchForm() => new(WinchJoints, WinchLength, WinchButt, WinchJoint,
        [new RodPart(RodPiece.Fixed, 1, 0, 1.5f, -3.5f, WinchFrame()), new RodPart(RodPiece.Winder, 1, 0, 1.5f, -3.5f, WinchHasp())])
    {
        Crook = j => j switch { 5 => (0.5f, 0.6f), 9 => (-0.5f, -0.4f), _ => (0, 0) },
        Bend = 2.05f, Limber = 1.25f, Tip = (WinchLength - 0.55f, -WinchLine(WinchJoints - 1)), Wind = 5,
    };

    private static IReadOnlyList<ModelBox> WinchJoint(int joint)
    {
        var l = new List<ModelBox>();
        int iron = RodTile(T.CastIron), wood = RodTile(T.RockerWood);
        const int thread = Angling.TileLine;
        float r = WinchRadius(joint), z = -WinchLine(joint);
        bool last = joint == WinchJoints - 1;
        Rod8(l, joint == 0 ? 2.2f : -0.25f, WinchLength, r, wood, last ? Angling.TileRodEnd : -1);
        switch (joint)
        {
            case 0:
                Rod8(l, -WinchButt, -6.1f, r + 0.44f, iron);
                for (int k = 0; k < 5; k++) Rod8(l, -6.1f + k * 1.62f, -4.55f + k * 1.62f, r + (k & 1) switch { 0 => 0.34f, _ => 0.2f }, k % 2 == 0 ? Angling.TileLeather : wood);
                Rod8(l, 1.95f, 2.6f, r + 0.28f, iron);
                break;
            case 1:
                foreach (float y in (float[])[-0.15f, 2.55f]) Rod8(l, y, y + 0.6f, r + 0.2f, iron);
                break;
            case 4 or 8:
                Rod8(l, -0.6f, 0.9f, r + 0.2f, iron);
                break;
        }
        if (joint is 2 or 3 or 5 or 6 or 7 or 9 or 10) RodRing(l, 1.8f, z, 0.95f - joint * 0.05f, 0.17f, r, iron, thread);
        if (last)
        {
            RodRing(l, WinchLength - 0.75f, z, 0.37f, 0.14f, r, iron, thread);
            Rod8(l, WinchLength - 0.3f, WinchLength + 0.1f, r + 0.12f, iron);
        }
        if (joint > 0) RodLine(l, joint, 2.6f, WinchLength, last, z, Angling.TileLine);
        return Separate(l);
    }

    /// <summary>Gabel, in der die Haspel läuft.</summary>
    private static IReadOnlyList<ModelBox> WinchFrame()
    {
        var l = new List<ModelBox>();
        int iron = RodTile(T.CastIron);
        foreach (float x in (float[])[-1.75f, 1.4f]) l.Add(AB(x, -0.4f, -0.4f, x + 0.35f, 0.4f, 2.5f, iron));
        l.Add(AB(-1.75f, -0.45f, 2.2f, 1.75f, 0.45f, 2.6f, iron));
        l.Add(AB(-0.45f, -1.6f, 2.45f, 0.45f, 1.6f, 2.8f, iron));
        return Separate(l);
    }

    private static IReadOnlyList<ModelBox> WinchHasp()
    {
        var l = new List<ModelBox>();
        int iron = RodTile(T.CastIron);
        l.Add(AB(-2.3f, -0.26f, -0.26f, 2.1f, 0.26f, 0.26f, iron));
        foreach (float x in (float[])[-1.2f, 0.95f])
            foreach (float turn in (float[])[0, 90]) l.Add(AB(x + turn * 0.0005f, -1.9f, -0.2f, x + 0.25f + turn * 0.0005f, 1.9f, 0.2f, iron) with { RotX = turn });
        for (int k = 0; k < 4; k++) l.Add(Pillar(-1.25f, 1.25f, 1.72f, 0.16f, k * 90, iron));
        Disc(l, -0.85f, 0.6f, 1.35f, Angling.TileLine);
        l.Add(AB(-3.3f, 1.2f, -0.3f, -2.1f, 1.8f, 0.3f, Angling.TileRodWood, Angling.TileRodEnd)); // Knauf zum Drehen
        l.Add(AB(-2.3f, -0.3f, -0.2f, -2.05f, 1.75f, 0.2f, iron));
        return Separate(l);
    }

    // ---------------- Elektrorute ----------------

    private const int PowerJoints = 10;
    private const float PowerLength = 3.3f, PowerButt = 7.6f;

    private static float PowerRadius(int joint) => 1.08f - joint * 0.075f;

    private static float PowerLine(int joint) => PowerRadius(joint) + 1.15f - joint * 0.07f;

    /// <summary>Kurze Bootsrute aus Glasfaser: gelber, durchscheinender Stab, Griff aus Gummi, große Rolle mit Motor und Zelle. Die Kurbel daran ist für den Fall, dass sie klemmt.</summary>
    private static RodForm PowerForm() => new(PowerJoints, PowerLength, PowerButt, PowerJoint,
        [.. Reel(1, 1.2f, -4.9f, 2.7f, 1.35f, PowerRadius(1), RodTile(T.Bakelite), Angling.TileSteelBright, RodTile(T.ThermoRed), star: true), new RodPart(RodPiece.Fixed, 1, 0, 1.2f, -4.9f, MotorCase())])
    {
        Bend = 1.7f, Limber = 1.7f, Tip = (PowerLength - 0.55f, -PowerLine(PowerJoints - 1)), Wind = 4.5f,
    };

    private static IReadOnlyList<ModelBox> PowerJoint(int joint)
    {
        var l = new List<ModelBox>();
        int glass = RodTile(T.Glassfibre), black = RodTile(T.Bakelite);
        const int bright = Angling.TileSteelBright, thread = Angling.TileThread;
        float r = PowerRadius(joint), z = -PowerLine(joint);
        bool last = joint == PowerJoints - 1;
        Rod8(l, joint == 0 ? 2.3f : -0.25f, PowerLength, r, glass, last ? bright : -1);
        switch (joint)
        {
            case 0:
                Rod8(l, -PowerButt, -6.7f, r + 0.6f, black); // Gummiknauf
                Rod8(l, -6.8f, 1.7f, r + 0.28f, black);
                for (int k = 0; k < 6; k++) Rod8(l, -6.1f + k * 1.3f, -5.6f + k * 1.3f, r + 0.42f, black);
                Rod8(l, 1.6f, 2.35f, r + 0.34f, bright);
                break;
            case 1:
                Rod8(l, -1.15f, -0.5f, r + 0.26f, bright);
                Rod8(l, 2.55f, 3.05f, r + 0.26f, bright);
                break;
            case 2:
                Rod8(l, 0.2f, 2.7f, r + 0.34f, black);
                break;
            case 5:
                Rod8(l, -0.5f, 1, r + 0.2f, bright);
                Rod8(l, 0.95f, 1.5f, r + 0.1f, thread);
                break;
        }
        if (joint is 3 or 4 or 6 or 7 or 8) RodRing(l, 1.9f, z, 1 - joint * 0.06f, 0.2f, r, bright, thread);
        if (last)
        {
            RodRing(l, PowerLength - 0.75f, z, 0.42f, 0.16f, r, bright, thread);
            Rod8(l, PowerLength - 0.3f, PowerLength + 0.12f, r + 0.14f, bright);
        }
        if (joint > 0) RodLine(l, joint, 2.2f, PowerLength, last, z, Angling.TileFineLine);
        return Separate(l);
    }

    /// <summary>Motor rechts an der Rolle, dahinter die Zelle, oben ein Schalter und ein kleines Zählwerk.</summary>
    private static IReadOnlyList<ModelBox> MotorCase()
    {
        var l = new List<ModelBox>();
        int black = RodTile(T.Bakelite), steel = RodTile(T.Steel), red = RodTile(T.ThermoRed), scale = RodTile(T.ThermoScale);
        Disc(l, 2.35f, 4.3f, 1.35f, steel);
        Disc(l, 4.25f, 4.75f, 1.05f, black);
        for (int k = 0; k < 6; k++) l.Add(Pillar(2.5f, 4.1f, 1.4f, 0.14f, 30 + k * 60, black)); // Kühlrippen
        l.Add(AB(-1.3f, 1.9f, -1.2f, 3.6f, 3.3f, 1.4f, black)); // Kasten mit der Zelle
        l.Add(AB(-0.9f, 3.25f, -0.8f, 1.1f, 3.45f, 0.8f, scale));
        l.Add(AB(1.9f, 3.25f, -0.5f, 2.9f, 3.6f, 0.5f, red));
        return Separate(l);
    }

    // ---------------- Karbonrute ----------------

    private const int CarbonJoints = 13;
    private const float CarbonLength = 3.3f, CarbonButt = 7;

    private static float CarbonRadius(int joint) => 0.74f - joint * 0.043f;

    private static float CarbonLine(int joint) => CarbonRadius(joint) + 1.1f - joint * 0.06f;

    /// <summary>Schlank und lang aus schwarzem Karbon mit sichtbarem Gewebe, Griff aus hellem Kork in zwei Stücken, feine Ringe mit roten Wicklungen, kleine Rolle aus blankem Metall.</summary>
    private static RodForm CarbonForm() => new(CarbonJoints, CarbonLength, CarbonButt, CarbonJoint,
        Reel(1, 1.3f, -3.7f, 2.05f, 1, CarbonRadius(1), RodTile(T.Steel), RodTile(T.Bakelite), RodTile(T.Bakelite), star: true))
    {
        Bend = 2.2f, Limber = 1.8f, Tip = (CarbonLength - 0.55f, -CarbonLine(CarbonJoints - 1)), Wind = 7,
    };

    private static IReadOnlyList<ModelBox> CarbonJoint(int joint)
    {
        var l = new List<ModelBox>();
        int carbon = RodTile(T.Carbon), black = RodTile(T.Bakelite), red = RodTile(T.ThermoRed);
        const int bright = Angling.TileSteelBright, cork = Angling.TileCork;
        float r = CarbonRadius(joint), z = -CarbonLine(joint);
        bool last = joint == CarbonJoints - 1;
        Rod8(l, joint == 0 ? -2.6f : -0.25f, CarbonLength, r, carbon, last ? carbon : -1);
        switch (joint)
        {
            case 0: // geteilter Griff: unten ein kurzer Knauf, dann blanker Stab, oben der Korken für die Hand
                Rod8(l, -CarbonButt, -6.4f, r + 0.4f, black);
                float[] belly = [0.44f, 0.56f, 0.5f, 0.34f];
                for (int k = 0; k < 4; k++) Rod8(l, -6.45f + k * 1, -5.4f + k * 1, r + belly[k], cork);
                Rod8(l, -2.5f, -2.2f, r + 0.16f, red);
                float[] hand = [0.3f, 0.48f, 0.54f, 0.42f];
                for (int k = 0; k < 4; k++) Rod8(l, -1.6f + k * 1, -0.55f + k * 1, r + hand[k], cork);
                Rod8(l, 2.45f, 3, r + 0.24f, bright);
                break;
            case 1:
                Rod8(l, -0.7f, -0.2f, r + 0.22f, bright);
                Rod8(l, 2.7f, 3.2f, r + 0.22f, bright);
                break;
            case 2:
                for (int k = 0; k < 2; k++) Rod8(l, 0.1f + k * 1.1f, 1.15f + k * 1.1f, r + 0.34f - k * 0.1f, cork);
                break;
            case 6:
                Rod8(l, -0.5f, 1.1f, r + 0.12f, black);
                Rod8(l, 1.1f, 1.35f, r + 0.16f, red);
                break;
        }
        if (joint is 3 or 4 or 5 or 7 or 8 or 9 or 10 or 11) RodRing(l, 1.8f, z, 0.84f - joint * 0.045f, 0.11f, r, bright, red);
        if (last)
        {
            RodRing(l, CarbonLength - 0.75f, z, 0.3f, 0.1f, r, bright, red);
            Rod8(l, CarbonLength - 0.3f, CarbonLength + 0.08f, r + 0.09f, bright);
        }
        if (joint > 0) RodLine(l, joint, 2.2f, CarbonLength, last, z, Angling.TileFineLine);
        return Separate(l);
    }

    /// <summary>Eine der Ruten als Gegenstand.</summary>
    private static List<ModelBox> VariantRodItem(ushort id)
    {
        var l = new List<ModelBox>();
        RodSmallOf(l, Angling.RodOf(id)!.Look);
        return l;
    }

    // ---------------- Alle Gegenstände der Gruppe ----------------

    private static readonly Dictionary<ushort, IReadOnlyList<ModelBox>?> VariantFormCache = [];

    /// <summary>Gegenstände der Gruppe in der Hand, am Boden und im Inventar.</summary>
    internal static IReadOnlyList<ModelBox>? VariantForm(ushort id)
    {
        if (VariantIds.IsBag(id)) return BagForm(id);
        lock (Lock)
        {
            if (VariantFormCache.TryGetValue(id, out var had)) return had;
            return VariantFormCache[id] = VariantIds.IsRod(id) ? SeparateThin(VariantRodItem(id)) : VariantIds.IsCan(id) ? SeparateThin(CanForm(id))
                : VariantIds.IsPot(id) ? SeparateThin(CookwareForm(id, Cookware.All.First(p => p.Id == id))) : null;
        }
    }
}
