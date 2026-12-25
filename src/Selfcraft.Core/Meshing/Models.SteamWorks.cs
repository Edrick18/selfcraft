using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Industrie, Gruppe „Dampf“ (<see cref="Steam"/>). Kessel, Dampfhammer und Heizkörper stehen im lokalen Rahmen: Pixel ab der Blockmitte, +Z nach
/// hinten (Heizkörper: zur Wand), −Z zum Betrachter. Der Zeiger des Manometers und der Bär des Hammers bewegen sich, sie zeichnet das Spiel
/// (SteamRenderer); die Leitung richtet sich nach ihren Nachbarn.
/// </summary>
public static partial class Models
{
    /// <summary>Form eines Blocks der Gruppe; null nimmt den Notbehelf.</summary>
    private static IReadOnlyList<ModelBox>? SteamWorksBlock(ushort id)
    {
        int dir = SteamWorksDir(id);
        if (World.Steam.IsBoiler(id))
            return World.Steam.IsBoilerRear(id) ? [.. BoilerRear().Select(b => Lay(b, dir))]
                : [.. BoilerFront(Modern.IsOn(id)).Select(b => Lay(b, dir)), Painted(Lay(BoilerDial, dir))];
        if (World.Steam.IsHammer(id)) return [.. (World.Steam.IsHammerTop(id) ? SteamHammerHead() : SteamHammerStand()).Select(b => Lay(b, dir))];
        return null;
    }

    /// <summary>Leitung und Heizkörper nach ihren Nachbarn (<see cref="Connected"/>).</summary>
    private static IReadOnlyList<ModelBox> SteamWorksForm(ushort id, int mask) => World.Steam.IsMain(id) ? SteamMainForm(mask) : RadiatorForm(id, mask);

    /// <summary>Form in der Hand, am Boden und im Fach, wenn sie anders ist als der Block.</summary>
    private static IReadOnlyList<ModelBox>? SteamWorksItem(ushort id)
    {
        if (World.Steam.IsBoiler(id))
        {
            float needle = GaugeAngle(0);
            var whole = new List<ModelBox>([.. BoilerFront(false), BoilerDial, .. BoilerRear().Select(b => Moved(b, 0, 0, 16))]);
            whole.AddRange(BoilerNeedle.Select(b => Moved(b with { RotZ = needle }, BoilerGauge.X, BoilerGauge.Y, BoilerGauge.Z)));
            // Das Zifferblatt ist gemalt und muss mit der Platte kleiner werden
            return [.. MfFit([.. whole.Select(b => Lay(b, 5))], 16).Select(b => b.Tile == BoilerDial.Tile ? Painted(b) : b)];
        }
        if (World.Steam.IsHammer(id))
            return MfFit([.. SteamHammerStand().Concat(SteamHammerHead().Select(b => Moved(b, 0, 16, 0))).Concat(HammerRam.Select(b => Moved(b, 0, HammerRest + SteamHammerMotion.Travel, 0))).Select(b => Lay(b, 5))], 16);
        return World.Steam.IsJoining(id) ? SteamWorksForm(id, World.Steam.IsMain(id) ? 0b11 : 0) : null;
    }

    /// <summary>Wohin die Rückseite eines Blocks der Gruppe zeigt (PowerNet-Richtung).</summary>
    public static int SteamWorksDir(ushort id) => PowerNet.FacingDir(Modern.FacingOf(id));

    private static ModelBox Moved(ModelBox b, float x, float y, float z) => b with
    {
        X0 = b.X0 + x, X1 = b.X1 + x, Y0 = b.Y0 + y, Y1 = b.Y1 + y, Z0 = b.Z0 + z, Z1 = b.Z1 + z, Ox = b.Ox + x, Oy = b.Oy + y, Oz = b.Oz + z,
    };

    /// <summary>Die Kachel füllt die Vorderseite einer schon hingelegten Platte genau einmal (gemaltes Zifferblatt).</summary>
    private static ModelBox Painted(ModelBox b)
    {
        bool alongX = b.X1 - b.X0 > b.Z1 - b.Z0;
        float zoom = 16 / (b.Y1 - b.Y0), left = alongX ? b.X0 : b.Z0;
        return b with { Zoom = zoom, Du = -left / 16 * zoom, Dv = -(1 - b.Y1 / 16) * zoom };
    }

    // ---------------- Dampfkessel ----------------

    /// <summary>Halbmesser des Kessels; seine Achse liegt in der Blockmitte.</summary>
    private const float BoilerRadius = 5.6f;

    /// <summary>Mitte des Manometers vorn an der Feuerung (Pixel ab der Blockmitte) und das Stück, um das sich sein Zeiger dreht.</summary>
    public static readonly (float X, float Y, float Z) BoilerGauge = (0, 3.3f, -7.75f);

    private const float GaugeHalf = 2;

    private static readonly ModelBox BoilerDial = new(BoilerGauge.X - GaugeHalf, BoilerGauge.Y - GaugeHalf, -7.6f, BoilerGauge.X + GaugeHalf, BoilerGauge.Y + GaugeHalf, -7.2f, World.Steam.Tile(World.Steam.TileGauge));

    /// <summary>Der Zeiger, senkrecht nach oben, um seine eigene Achse.</summary>
    public static readonly ModelBox[] BoilerNeedle =
    [
        new(-0.17f, -0.5f, -0.1f, 0.17f, 1.55f, 0.1f, World.Steam.Tile(World.Steam.TileNeedle)),
        new(-0.32f, -0.32f, -0.2f, 0.32f, 0.32f, 0.2f, World.Steam.Tile(World.Steam.TileBrass)),
    ];

    /// <summary>Wie weit der Zeiger bei diesem Druck (0 bis 1) ausschlägt: Grad im Uhrzeigersinn, von vorn gesehen, 0 nach oben.</summary>
    public static float GaugeAngle(double pressure) => (float)(-120 + 240 * System.Math.Clamp(pressure, 0, 1));

    /// <summary>Mündung des Sicherheitsventils an der hinteren Hälfte und der Schornstein darauf (Pixel ab der Blockmitte).</summary>
    public static readonly (float X, float Y, float Z) BoilerValve = (0, 7.4f, -4.6f), BoilerFlue = (0, 20.4f, 2.4f);

    /// <summary>
    /// Vordere Hälfte: das gemauerte Bett der Feuerung, darin der genietete Kessel. Am Kesselboden die Feuertür mit drei Schlitzen, hinter denen die
    /// Glut steht, darüber das Manometer, links das Wasserstandsglas, rechts zwei Probierhähne; obenauf der Dampfdom mit seinem Flansch.
    /// </summary>
    private static List<ModelBox> BoilerFront(bool lit)
    {
        int brick = BlockRegistry.TileOvBrick, cast = BlockRegistry.TileSteamCast, brass = World.Steam.Tile(World.Steam.TileBrass), soot = BlockRegistry.TileSteamSoot;
        int bright = World.Steam.Tile(World.Steam.TileBright), plate = World.Steam.Tile(World.Steam.TilePlate), band = World.Steam.Tile(World.Steam.TileBand), fire = lit ? BlockRegistry.TileOvGlow : BlockRegistry.TileOvSoot;
        var l = new List<ModelBox>
        {
            // Bett aus Ziegeln: Boden und zwei Wangen, vorn der Aschekasten
            new(-7, -8, -6.4f, 7, -5, 8, brick),
            new(-7, -5, -5, -4.6f, -1.4f, 8, brick),
            new(4.6f, -5, -5, 7, -1.4f, 8, brick),
            new(-7.2f, -1.4f, -5.2f, -5, -0.9f, 8, cast),
            new(5, -1.4f, -5.2f, 7.2f, -0.9f, 8, cast),
            new(-2.8f, -7.7f, -6.7f, 2.8f, -5.6f, -6.2f, cast),
            new(-2.2f, -7.3f, -6.8f, 2.2f, -6.1f, -6.6f, fire),
            new(-2.2f, -6.95f, -7, 2.2f, -6.6f, -6.75f, cast),
        };
        SteamRound(l, 2, -5.6f, 8, 0, 0, BoilerRadius, plate);
        SteamRound(l, 2, -6.3f, -5.4f, 0, 0, BoilerRadius + 0.45f, band);
        SteamRound(l, 2, -0.2f, 0.8f, 0, 0, BoilerRadius + 0.22f, brass);
        // Feuertür: Messingrahmen, Glut, davor drei Querstäbe; links zwei Bänder, rechts der Riegel
        l.Add(new(-3.1f, -4.7f, -6.7f, 3.1f, -4, -6.2f, brass));
        l.Add(new(-3.1f, -0.2f, -6.7f, 3.1f, 0.5f, -6.2f, brass));
        l.Add(new(-3.1f, -4, -6.7f, -2.4f, -0.2f, -6.2f, brass));
        l.Add(new(2.4f, -4, -6.7f, 3.1f, -0.2f, -6.2f, brass));
        l.Add(new(-2.4f, -4, -6.5f, 2.4f, -0.2f, -6.25f, fire));
        for (int k = 0; k < 4; k++) l.Add(new(-2.4f, -4 + k * 1.05f, -6.95f, 2.4f, -3.4f + k * 1.05f, -6.55f, cast));
        l.Add(new(-3.5f, -3.6f, -7.05f, -1.9f, -3, -6.75f, cast));
        l.Add(new(-3.5f, -1.2f, -7.05f, -1.9f, -0.6f, -6.75f, cast));
        l.Add(new(1.7f, -2.45f, -7.3f, 3.6f, -1.85f, -6.95f, bright));
        l.Add(new(1.7f, -2.6f, -7.8f, 2.3f, -1.7f, -7.3f, BlockRegistry.TileRotorTimber));
        // Manometer: Gehäuse, Zifferblatt (BoilerDial, bemalt) und der rote Bereich am Ende der Skala
        SteamRound(l, 2, -6.95f, -5.9f, BoilerGauge.X, BoilerGauge.Y, GaugeHalf + 0.75f, brass);
        SteamRound(l, 2, -7.4f, -6.3f, BoilerGauge.X, BoilerGauge.Y, GaugeHalf + 0.5f, bright);
        for (int k = 0; k < 2; k++)
            l.Add(new(BoilerGauge.X - 0.32f, BoilerGauge.Y + 1.25f, -7.68f - k * 0.08f, BoilerGauge.X + 0.32f, BoilerGauge.Y + 1.75f, -7.4f + k * 0.08f, World.Steam.Tile(World.Steam.TileMark), RotZ: GaugeAngle(0.94 + k * 0.08), Ox: BoilerGauge.X, Oy: BoilerGauge.Y));
        // Wasserstandsglas links: Hähne oben und unten, dazwischen das Rohr, zu zwei Dritteln voll
        l.Add(new(-4.9f, 2.9f, -7, -3.9f, 3.6f, -6.2f, brass));
        l.Add(new(-4.9f, 0.1f, -7, -3.9f, 0.8f, -6.2f, brass));
        l.Add(new(-4.65f, 0.8f, -6.95f, -4.15f, 2.1f, -6.5f, World.Steam.Tile(World.Steam.TileGlass)));
        l.Add(new(-4.65f, 2.1f, -6.95f, -4.15f, 2.9f, -6.5f, BlockRegistry.TileSteamDial));
        // Probierhähne rechts
        for (int k = 0; k < 2; k++)
        {
            l.Add(new(4, 0.5f + k * 1.9f, -7.1f, 4.5f, 1 + k * 1.9f, -6.2f, brass));
            l.Add(new(3.7f, 1 + k * 1.9f, -7, 4.8f, 1.3f + k * 1.9f, -6.7f, bright));
        }
        // Dampfdom mit Flansch, dort setzt die Leitung an
        SteamRound(l, 1, 4.2f, 6.4f, 0, 0, 3.1f, plate);
        SteamRound(l, 1, 4.85f, 5.95f, 0, 0, 3.4f, brass);
        SteamRound(l, 1, 6.4f, 7.2f, 0, 0, 2.5f, brass);
        l.Add(new(-2.9f, 7.1f, -2.9f, 2.9f, 8, 2.9f, BlockRegistry.TileSteamFlange, TopTile: BlockRegistry.TileSteamFlange));
        // Schild des Erbauers an beiden Seiten
        l.Add(new(-5.95f, 0.3f, 2.4f, -5.5f, 1.8f, 6.2f, brass));
        l.Add(new(5.5f, 0.3f, 2.4f, 5.95f, 1.8f, 6.2f, brass));
        l.Add(new(-1, -5.4f, -6.35f, 1, -5, -5.9f, soot));
        return l;
    }

    /// <summary>
    /// Hintere Hälfte: der Kessel auf zwei gusseisernen Sätteln, obenauf Sicherheitsventil mit Hebel und Gewicht und der Schornstein, an beiden Seiten
    /// ein Flansch für die Leitung, am Ende der Speisewasserstutzen.
    /// </summary>
    private static List<ModelBox> BoilerRear()
    {
        int cast = BlockRegistry.TileSteamCast, brass = World.Steam.Tile(World.Steam.TileBrass), soot = BlockRegistry.TileSteamSoot, pipe = BlockRegistry.TileWaterPipe, flange = BlockRegistry.TileSteamFlange;
        int plate = World.Steam.Tile(World.Steam.TilePlate), band = World.Steam.Tile(World.Steam.TileBand);
        var l = new List<ModelBox>();
        SteamRound(l, 2, -8, 5, 0, 0, BoilerRadius, plate);
        SteamRound(l, 2, -6.6f, -5.6f, 0, 0, BoilerRadius + 0.22f, brass);
        SteamRound(l, 2, 4.3f, 5.5f, 0, 0, BoilerRadius + 0.45f, band);
        // Sättel: breiter Fuß, Steg, Schale
        foreach (float z in (float[])[-4, 3.2f])
        {
            l.Add(new(-6.4f, -8, z - 1.5f, 6.4f, -7.1f, z + 1.5f, cast));
            l.Add(new(-5, -7.1f, z - 0.8f, 5, -3.6f, z + 0.8f, cast));
            l.Add(new(-6, -4.6f, z - 1.2f, -4.4f, -2.6f, z + 1.2f, cast));
            l.Add(new(4.4f, -4.6f, z - 1.2f, 6, -2.6f, z + 1.2f, cast));
        }
        // Flansche an beiden Seiten in der Blockmitte
        foreach (int s in (int[])[-1, 1])
        {
            float a = s < 0 ? -7.2f : 5.2f;
            SteamRound(l, 0, a, a + 2, 0, 0, 2.1f, cast);
            l.Add(new(s < 0 ? -8 : 7.1f, -2.9f, -2.9f, s < 0 ? -7.1f : 8, 2.9f, 2.9f, flange));
        }
        // Speisewasser: Rohr aus dem Kesselboden, Muffe und Flansch bis an die Blockkante
        l.Add(new(-1.8f, -1.8f, 5.4f, 1.8f, 1.8f, 8, pipe));
        l.Add(new(-2.4f, -2.4f, 5.4f, 2.4f, 2.4f, 6.2f, brass));
        l.Add(new(-2.5f, -2.5f, 7, 2.5f, 2.5f, 8, flange));
        // Sicherheitsventil: Sitz, Haube, darüber der Hebel mit dem Gewicht
        var (vx, vy, vz) = BoilerValve;
        SteamRound(l, 1, 5.2f, 6, vx, vz, 1.8f, brass);
        SteamRound(l, 1, 6, vy, vx, vz, 1.2f, brass);
        l.Add(new(vx - 1.9f, 6, vz - 0.35f, vx - 1.4f, 8.2f, vz + 0.35f, cast));
        l.Add(new(vx - 2, vy + 0.1f, vz - 0.3f, vx + 5, vy + 0.7f, vz + 0.3f, cast));
        l.Add(new(vx + 3.4f, vy - 0.6f, vz - 0.9f, vx + 4.8f, vy + 1.4f, vz + 0.9f, brass));
        // Schornstein: Rauchkammer, verrußter Schaft mit zwei Bändern, Krone
        var (fx, fy, fz) = BoilerFlue;
        SteamRound(l, 1, 4.6f, 6.4f, fx, fz, 3, cast);
        SteamRound(l, 1, 6.4f, fy - 1.4f, fx, fz, 2.2f, soot);
        SteamRound(l, 1, 11, 11.7f, fx, fz, 2.42f, band);
        SteamRound(l, 1, fy - 1.4f, fy - 0.5f, fx, fz, 2.9f, cast);
        SteamRound(l, 1, fy - 0.7f, fy, fx, fz, 2.35f, soot, top: BlockRegistry.TileOvSoot);
        return l;
    }

    /// <summary>Der Rauch aus dem Schornstein der hinteren Hälfte.</summary>
    internal static FireSpot BoilerSmoke(ushort id)
    {
        var (x, _, z) = Orient(SteamWorksDir(id), BoilerFlue);
        return new FireSpot(FireLook.Smoke, 8 + x, 8 + BoilerFlue.Y, 8 + z, 3, 0, true);
    }

    // ---------------- Dampfleitung ----------------

    /// <summary>Halbmesser der gedämmten Leitung.</summary>
    private const float MainRadius = 2.7f;

    /// <summary>
    /// Dampfleitung: Stahlrohr unter Leinenbandagen, die Blechbänder halten, am Blockrand je ein verschraubter Flansch. Zwei Seiten im rechten Winkel
    /// verbindet ein Bogen, mehr Seiten ein gusseisernes Verteilerstück; ein freies Ende ist mit einem Deckel verschlossen.
    /// </summary>
    private static List<ModelBox> SteamMainForm(int mask)
    {
        int band = World.Steam.Tile(World.Steam.TileBand), cast = BlockRegistry.TileSteamCast;
        var l = new List<ModelBox>();
        int[] sides = [.. Enumerable.Range(0, 6).Where(s => (mask >> s & 1) != 0)];
        bool straight = sides.Length == 2 && sides[0] / 2 == sides[1] / 2, elbow = sides.Length == 2 && !straight;
        float start = elbow ? 11 : 8;
        foreach (int s in sides)
        {
            int axis = s / 2;
            // Stück von bis (von der Mitte aus gezählt, 8 bis 16) auf die Seite gelegt
            void Ring(float from, float to, float r, int tile) => MainRound(l, axis, s % 2 == 0 ? from : 16 - to, s % 2 == 0 ? to : 16 - from, r, tile);
            if (!straight) Ring(start, 15, MainRadius, World.Steam.Tile(World.Steam.TileLagging));
            Ring(12, 12.7f, MainRadius + 0.2f, band);
            var (f0, f1) = s % 2 == 0 ? (14.9f, 16f) : (0f, 1.1f);
            l.Add(Rod(axis, f0, f1, 3.3f, BlockRegistry.TileSteamFlange, 0));
        }
        if ((mask & SteamInWall) != 0) WallPlates(l, sides[0] / 2);
        if (straight)
        {
            MainRound(l, sides[0] / 2, 1, 15, MainRadius, World.Steam.Tile(World.Steam.TileLagging));
            MainRound(l, sides[0] / 2, 7.65f, 8.35f, MainRadius + 0.2f, band);
        }
        else if (elbow) Elbow(l, sides[0], sides[1]);
        else if (sides.Length > 0)
        {
            l.Add(new(4.7f, 4.7f, 4.7f, 11.3f, 11.3f, 11.3f, cast));
            for (int axis = 0; axis < 3; axis++) l.Add(Rod(axis, 4.4f, 11.6f, 2.6f, cast, 45));
        }
        else
        {
            MainRound(l, 1, 3, 13, MainRadius, World.Steam.Tile(World.Steam.TileLagging));
            foreach (float y in (float[])[2.4f, 12.6f]) l.Add(Rod(1, y, y + 1, 3.3f, BlockRegistry.TileSteamFlange, 0));
        }
        return l;
    }

    /// <summary>Zusatz zur Maske (<see cref="Connected"/>): Die Leitung geht gerade durch eine Wand.</summary>
    private const int SteamInWall = 1 << 6;

    /// <summary>
    /// Führt eine gerade Leitung durch eine Wand, liegen quer zu ihr ringsum volle Blöcke. Dann schließt auf beiden Seiten eine gusseiserne
    /// Platte das Loch, denn auch für die Räume ist die Leitung dort dicht.
    /// </summary>
    private static int SteamWallMask(int mask, Func<int, int, int, ushort> neighbor)
    {
        if (mask is not (0b000011 or 0b001100 or 0b110000)) return 0;
        for (int s = 0; s < ConnectSides.Length; s++)
        {
            var (dx, dy, dz) = ConnectSides[s];
            if ((mask >> s & 1) == 0 && !BlockRegistry.IsOpaque(neighbor(dx, dy, dz))) return 0;
        }
        return SteamInWall;
    }

    /// <summary>Die beiden Platten, etwas in die Wand eingelassen, mit einem Schraubenkopf in jeder Ecke.</summary>
    private static void WallPlates(List<ModelBox> list, int axis)
    {
        ModelBox Slab(float a0, float a1, float u0, float u1, float v0, float v1, int tile) => axis switch
        {
            0 => new(a0, u0, v0, a1, u1, v1, tile),
            1 => new(u0, a0, v0, u1, a1, v1, tile),
            _ => new(u0, v0, a0, u1, v1, a1, tile),
        };
        foreach (var (a0, a1, b0, b1) in ((float, float, float, float)[])[(0.6f, 1.8f, 0.3f, 0.7f), (14.2f, 15.4f, 15.3f, 15.7f)])
        {
            list.Add(Slab(a0, a1, 0.01f, 15.99f, 0.01f, 15.99f, BlockRegistry.TileSteamCast));
            foreach (float u in (float[])[1.6f, 13.2f])
                foreach (float v in (float[])[1.6f, 13.2f]) list.Add(Slab(b0, b1, u, u + 1.2f, v, v + 1.2f, World.Steam.Tile(World.Steam.TileBrass)));
        }
    }

    /// <summary>Achteckiges Stück um die Mittellinie des Blocks; die Bandagen laufen quer zur Achse.</summary>
    private static void MainRound(List<ModelBox> list, int axis, float a0, float a1, float r, int tile)
    {
        var parts = new List<ModelBox>();
        SteamRound(parts, axis, a0, a1, 8, 8, r, tile);
        list.AddRange(parts.Select(b => b with { Grain = axis }));
    }

    /// <summary>Bogen zwischen zwei Seiten im rechten Winkel: ein schräges Stück, an beiden Enden ein Blechband.</summary>
    private static void Elbow(List<ModelBox> list, int s, int t)
    {
        int a = s / 2, b = t / 2, w = 3 - a - b;
        int sa = s % 2 == 0 ? 1 : -1, sb = t % 2 == 0 ? 1 : -1;
        // Mitte der Schräge und ihre Drehung um die dritte Achse; gebaut wird sie längs der Achse a
        const float reach = 3.1f;
        float[] mid = [8, 8, 8];
        mid[a] += sa * reach / 2;
        mid[b] += sb * reach / 2;
        bool cyclic = b == (a + 1) % 3; // a → b ist um +w die positive Drehung
        float turn = (sa == sb ? -45 : 45) * (cyclic ? 1 : -1);
        ModelBox Part(float along, float hb, float hw, int tile)
        {
            float[] half = [0, 0, 0];
            half[a] = along;
            half[b] = hb;
            half[w] = hw;
            return new(mid[0] - half[0], mid[1] - half[1], mid[2] - half[2], mid[0] + half[0], mid[1] + half[1], mid[2] + half[2], tile,
                RotX: w == 0 ? turn : 0, RotY: w == 1 ? turn : 0, RotZ: w == 2 ? turn : 0, Ox: mid[0], Oy: mid[1], Oz: mid[2], Grain: a);
        }
        const float r = MainRadius, flat = 0.4142f * r, slope = 0.76f * r;
        int lagging = World.Steam.Tile(World.Steam.TileLagging), band = World.Steam.Tile(World.Steam.TileBand);
        list.Add(Part(3.1f, r, flat, lagging));
        list.Add(Part(3.1f, flat, r, lagging));
        list.Add(Part(3.1f, slope, slope, lagging));
        list.Add(Part(0.35f, r + 0.2f, flat + 0.1f, band));
        list.Add(Part(0.35f, flat + 0.1f, r + 0.2f, band));
        list.Add(Part(0.35f, slope + 0.2f, slope + 0.2f, band));
    }

    // ---------------- Dampfhammer ----------------

    /// <summary>Höhe der Ambossbahn im Rahmen der unteren Hälfte: Dort liegt die Schlagfläche des Bären, wenn der Amboss leer ist.</summary>
    public const float HammerRest = -24 + Anvils.Top;

    /// <summary>Wie viele Schichten (Pixel) das Werkstück unter der Schlagfläche hoch ist; 0 auf dem leeren Amboss.</summary>
    public static int PieceHeight(IReadOnlyList<byte> voxels)
    {
        if (voxels.Count != AnvilWork.Count) return 0;
        for (int layer = AnvilWork.Layers - 1; layer >= 0; layer--)
            for (int y = 5; y <= 10; y++)
            for (int x = 5; x <= 10; x++)
                if (voxels[AnvilWork.Index(x, y, layer)] != AnvilWork.Empty) return layer + 1;
        return 0;
    }

    /// <summary>
    /// Der Bär, von seiner Schlagfläche (y = 0) nach oben: gehärtete Bahn, der schwere Klotz mit Nuten für die Führung, darüber die blanke Kolbenstange,
    /// die im Zylinder verschwindet.
    /// </summary>
    public static readonly ModelBox[] HammerRam = BuildHammerRam();

    private static ModelBox[] BuildHammerRam()
    {
        int ram = World.Steam.Tile(World.Steam.TileRam), face = World.Steam.Tile(World.Steam.TileFace), cast = BlockRegistry.TileSteamCast;
        var l = new List<ModelBox>
        {
            new(-2.5f, 0, -2.5f, 2.5f, 1.8f, 2.5f, face),
            new(-3.1f, 1.8f, -3.1f, 3.1f, 9.6f, 3.1f, ram),
            new(-3.3f, 3, -3.3f, 3.3f, 3.9f, 3.3f, cast),
            new(-3.3f, 7.6f, -3.3f, 3.3f, 8.5f, 3.3f, cast),
            new(-2.3f, 9.6f, -2.3f, 2.3f, 10.6f, 2.3f, cast),
        };
        SteamRound(l, 1, 10.6f, 22.4f, 0, 0, 1.05f, face);
        l[^1] = l[^1] with { Y0 = 10.4f, Y1 = 22.3f }; // die beiden Quader der Stange enden verschieden hoch, sonst flimmert ihr Ende
        return [.. l];
    }

    /// <summary>
    /// Untere Hälfte: zwei gespreizte Ständer, die links und rechts am Amboss vorbei bis auf den Boden reichen, dazwischen die Führungen des Bären,
    /// vorn das Gestänge mit dem Handhebel.
    /// </summary>
    private static List<ModelBox> SteamHammerStand()
    {
        int frame = World.Steam.Tile(World.Steam.TileFrame), cast = BlockRegistry.TileSteamCast, brass = World.Steam.Tile(World.Steam.TileBrass);
        var l = new List<ModelBox>();
        foreach (int s in (int[])[-1, 1])
        {
            ModelBox Side(float x0, float y0, float z0, float x1, float y1, float z1, int tile, float tilt = 0) =>
                new(s < 0 ? -x1 : x0, y0, z0, s < 0 ? -x0 : x1, y1, z1, tile, RotX: tilt, Ox: s * 6.4f, Oy: -4, Oz: 0);
            l.Add(Side(4.9f, -24, -6.6f, 8, -22.7f, 6.6f, cast));                        // Fußplatte
            foreach (int k in (int[])[-1, 1])
            {
                l.Add(Side(5.2f, -23.2f, -1.4f, 7.7f, -2.6f, 1.4f, frame, k * 12));      // gespreizte Beine
                l.Add(Side(5.7f, -22.7f, k * 5.6f - 0.5f, 6.5f, -22, k * 5.6f + 0.5f, brass)); // Schrauben im Boden
            }
            l.Add(Side(5.6f, -15.5f, -2.4f, 7.3f, -13.7f, 2.4f, frame));                 // Riegel zwischen den Beinen
            l.Add(Side(4.7f, -5, -3.7f, 7.8f, 8, 3.7f, frame));                          // Kopf des Ständers
            l.Add(Side(7.4f, -3.6f, -2.6f, 8, 6.6f, 2.6f, cast));
            l.Add(Side(3.9f, -10, -1.5f, 5.2f, 8, 1.5f, cast));                          // Führung mit Messingleiste
            l.Add(Side(3.45f, -9.4f, -1, 3.95f, 8, 1, World.Steam.Tile(World.Steam.TileBright)));
        }
        // Querträger vorn und hinten
        foreach (int k in (int[])[-1, 1]) l.Add(new(-4.9f, 5.2f, k < 0 ? -4.4f : 3.5f, 4.9f, 8, k < 0 ? -3.5f : 4.4f, frame));
        // Steuergestänge: Schieberstange, Querwelle, Handhebel mit Holzgriff an der rechten Seite
        l.Add(new(-0.4f, 1.4f, -5.6f, 0.4f, 8, -4.9f, cast));
        l.Add(new(-1, 0.8f, -5.7f, 6.4f, 1.6f, -4.8f, cast));
        l.Add(new(-0.8f, 0.6f, -5.9f, 0.8f, 1.8f, -4.6f, World.Steam.Tile(World.Steam.TileBright)));
        l.Add(new(5.6f, 0.5f, -5.9f, 6.8f, 1.9f, -3.6f, brass));
        l.Add(new(5.9f, -6.2f, -5.6f, 6.6f, 1, -5, cast));
        l.Add(new(5.7f, -9.6f, -5.8f, 6.8f, -6.2f, -4.8f, BlockRegistry.TileRotorTimber, TopTile: BlockRegistry.TileRotorTimberEnd));
        return l;
    }

    /// <summary>Mündung des Auspuffs an der oberen Hälfte (Pixel ab ihrer Mitte): Dort pufft bei jedem Schlag der Dampf heraus.</summary>
    public static readonly (float X, float Y, float Z) HammerExhaust = (-6.4f, 8.2f, 0);

    /// <summary>
    /// Obere Hälfte: das Joch auf den Ständern, darauf der stehende Zylinder mit Messingbändern und Deckel, vorn der Schieberkasten, links der Auspuff,
    /// oben und hinten je ein Flansch für die Leitung.
    /// </summary>
    private static List<ModelBox> SteamHammerHead()
    {
        int frame = World.Steam.Tile(World.Steam.TileFrame), cast = BlockRegistry.TileSteamCast, brass = World.Steam.Tile(World.Steam.TileBrass), plate = World.Steam.Tile(World.Steam.TilePlate), flange = BlockRegistry.TileSteamFlange;
        var l = new List<ModelBox>
        {
            new(-7.8f, -8, -4.4f, 7.8f, -5.6f, 4.4f, frame),
            new(-7.2f, -5.6f, -1, -4, -3.4f, 1, frame),
            new(4, -5.6f, -1, 7.2f, -3.4f, 1, frame),
        };
        foreach (int s in (int[])[-1, 1]) // Schrauben auf dem Joch
            foreach (int k in (int[])[-1, 1])
                l.Add(new(s * 6.4f - 0.6f, -5.6f, k * 3 - 0.6f, s * 6.4f + 0.6f, -4.9f, k * 3 + 0.6f, brass));
        SteamRound(l, 1, -6.6f, 4.6f, 0, 0, 4.2f, plate);
        SteamRound(l, 1, -5.9f, -4.6f, 0, 0, 4.7f, cast);
        SteamRound(l, 1, -2, -1.2f, 0, 0, 4.4f, brass);
        SteamRound(l, 1, 1.8f, 2.6f, 0, 0, 4.4f, brass);
        SteamRound(l, 1, 4.3f, 5.5f, 0, 0, 4.7f, cast);
        for (int k = 0; k < 4; k++) l.Add(new ModelBox(-0.5f, 5.5f, 3.4f, 0.5f, 6, 4.4f, brass, RotY: 45 + k * 90));
        SteamRound(l, 1, 5.5f, 7.2f, 0, 0, 2.1f, cast);
        l.Add(new(-2.9f, 7.1f, -2.9f, 2.9f, 8, 2.9f, flange, TopTile: flange));
        SteamRound(l, 2, 3.8f, 7.2f, 0, 0, 2.1f, cast);
        l.Add(new(-2.9f, -2.9f, 7.1f, 2.9f, 2.9f, 8, flange));
        // Schieberkasten mit Deckel und Stopfbuchse
        l.Add(new(-2.6f, -3.6f, -6.2f, 2.6f, 3, -3.8f, cast));
        l.Add(new(-2, -3, -6.6f, 2, 2.4f, -6.2f, brass));
        l.Add(new(-0.8f, -4.6f, -6, 0.8f, -3.6f, -4.4f, brass));
        l.Add(new(-0.4f, -8, -5.6f, 0.4f, -4.6f, -4.9f, cast));
        // Auspuff: aus dem Zylinder nach links, dann nach oben
        var (ex, ey, ez) = HammerExhaust;
        l.Add(new(ex, 0.4f, ez - 0.8f, -3.8f, 2, ez + 0.8f, cast));
        SteamRound(l, 1, 0.2f, ey - 0.2f, ex, ez, 1.05f, cast, top: BlockRegistry.TileOvSoot);
        l.Add(new(ex - 1.3f, 5.4f, ez - 1.3f, ex + 1.3f, 6.1f, ez + 1.3f, brass));
        return l;
    }

    // ---------------- Heizkörper ----------------

    private const int RadiatorRibs = 7;

    /// <summary>Das Entlüftungsventil vorn oben (Pixel ab der Blockmitte): Unter Dampf zischelt es dort ein wenig.</summary>
    public static readonly (float X, float Y, float Z) RadiatorVent = (-5.4f, 6.2f, -2.6f);

    /// <summary>
    /// Heizkörper aus sieben gusseisernen Gliedern, jedes mit zwei Säulen, die oben und unten zusammenlaufen. Er hängt an zwei Haltern oder steht auf
    /// Füßen; wo Leitung oder Nachbar anschließt, sitzt ein Flansch.
    /// </summary>
    private static List<ModelBox> RadiatorForm(ushort id, int mask)
    {
        bool standing = (id - BlockIds.Radiator) >= 8;
        int rib = World.Steam.Tile(World.Steam.TileRib), cast = BlockRegistry.TileSteamCast, brass = World.Steam.Tile(World.Steam.TileBrass), dir = SteamWorksDir(id);
        float low = standing ? -6.4f : -6;
        const float high = 7, front = -2, back = 5.6f, pitch = 1.98f, wide = 1.32f;
        var l = new List<ModelBox>();
        for (int k = 0; k < RadiatorRibs; k++)
        {
            float x = (k - (RadiatorRibs - 1) / 2f) * pitch, x0 = x - wide / 2, x1 = x + wide / 2;
            l.Add(new(x0, low + 1.4f, front, x1, high - 1.4f, front + 2.7f, rib));               // vordere Säule
            l.Add(new(x - 0.42f, low + 1.9f, front - 0.45f, x + 0.42f, high - 1.9f, front + 0.2f, rib)); // ihre Wölbung
            l.Add(new(x0, low + 1.4f, back - 2.7f, x1, high - 1.4f, back, rib));                 // hintere Säule
            foreach (bool top in (bool[])[false, true])
            {
                float y0 = top ? high - 2.4f : low + 0.6f, y1 = top ? high - 0.6f : low + 2.4f;
                l.Add(new(x0 + 0.04f, y0, front + 0.6f, x1 - 0.04f, y1, back - 0.6f, rib));      // Bogen
                l.Add(new(x0 + 0.08f, top ? high - 0.6f : low, front + 1.5f, x1 - 0.08f, top ? high : low + 0.6f, back - 1.5f, rib));
            }
            if (standing && k is 0 or RadiatorRibs - 1)
                foreach (float z in (float[])[front + 0.7f, back - 2.3f]) l.Add(new(x0 - 0.1f, -8, z, x1 + 0.1f, low + 1.5f, z + 1.6f, rib));
        }
        // Zwischen den Gliedern bleibt es dunkel: Erst die Schatten lassen die Rippen hervortreten
        l.Add(new(-5.9f, low + 1.1f, front + 0.9f, 5.9f, high - 1.1f, back - 0.9f, cast));
        // Nippel zwischen den Gliedern, oben und unten durchgehend
        foreach (float y in (float[])[low + 1.7f, high - 1.7f]) l.Add(new(-6.4f, y - 0.8f, 1, 6.4f, y + 0.8f, 2.6f, cast));
        if (!standing)
            foreach (int s in (int[])[-1, 1]) // Halter an der Wand
            {
                l.Add(new(s * 3.96f - 0.45f, -1, back - 1, s * 3.96f + 0.45f, 0.2f, 8, cast));
                l.Add(new(s * 3.96f - 1, -2, 7.5f, s * 3.96f + 1, 1.2f, 8, cast));
            }
        // Handrad rechts unten, Entlüftung links oben
        l.Add(new(6.3f, low + 1.3f, -1.4f, 7.4f, low + 2.5f, 2, brass));
        l.Add(new(6.5f, low + 1.5f, -2.8f, 7.2f, low + 2.3f, -1.4f, brass));
        l.Add(new(6, low + 0.9f, -3.2f, 7.7f, low + 2.9f, -2.8f, cast));
        var (vx, vy, vz) = RadiatorVent;
        l.Add(new(vx - 0.35f, vy - 1.2f, vz, vx + 0.35f, vy - 0.6f, front + 0.8f, brass));
        l.Add(new(vx - 0.3f, vy - 1, vz - 0.4f, vx + 0.3f, vy, vz + 0.3f, brass));
        var laid = l.Select(b => Lay(b, dir)).ToList();
        // Anschlüsse in Weltrichtung; der Körper liegt um die Blockmitte, dort trifft ihn die Leitung
        for (int s = 0; s < 6; s++)
        {
            if ((mask >> s & 1) == 0) continue;
            float reach = s == 3 && !standing ? 6.2f : 7;
            var (a0, a1) = s % 2 == 0 ? (8 + 5.4f, 16f) : (0f, 8 - 5.4f);
            laid.Add(Rod(s / 2, a0, a1, 1.7f, cast, 0));
            laid.Add(Rod(s / 2, a0, a1, 1.7f * 0.95f, cast, 45));
            var (f0, f1) = s % 2 == 0 ? (8 + reach + 0.1f, 16f) : (0f, 8 - reach - 0.1f);
            if (s == 3 && !standing) (f0, f1) = (0, 1);
            laid.Add(Rod(s / 2, f0, f1, 2.5f, BlockRegistry.TileSteamFlange, 0));
        }
        return laid;
    }
}
