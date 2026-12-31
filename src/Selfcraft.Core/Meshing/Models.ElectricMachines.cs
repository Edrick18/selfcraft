using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Dynamo, Dampfgenerator, Motor, Türantrieb, Elektroofen, Kühlschrank, Ladestation, Funkbrett, Elektroherd; Spule und Elektrowerkzeuge.
/// Alle Maße in Pixeln. Die drei Maschinen mit Welle und der Türantrieb sind im lokalen Rahmen gebaut (ab Blockmitte, +Z zur Welle bzw.
/// zur Wand, Vorderseite −Z), die übrigen wie die Herde von der Blockecke mit der Vorderseite nach Süden (+Z). Was sich an den Maschinen dreht,
/// steht in <see cref="ElectricSpin"/>; das Spiel dreht es, sobald ihr Kraftnetz läuft.
/// </summary>
public static partial class Models
{
    // Kacheln der Maschinen, die nur diese Modelle brauchen, auf den freien Plätzen hinter den benannten (Electrics.Tile…);
    // gemalt in TextureAtlas.ElectricMachines.cs
    internal const int ElLensOff = 24, ElLensOn = 25, ElPlateOff = 26, ElPlateOn = 27, ElCoilAcross = 28, ElGrille = 29, ElPaint = 30, ElChain = 31;

    private static int ElTile(int k) => BlockRegistry.TileElectric0 + k;

    /// <summary>Kacheln, die selbst leuchten: Heizdrähte, Kochplatten, Anzeige und Meldeglas (siehe <see cref="TileGlows"/>).</summary>
    private static bool ElectricGlows(int tile) => (tile - BlockRegistry.TileElectric0) switch
    {
        ElLensOn or ElPlateOn => true,
        _ => tile == Electrics.TileHeaterOn || tile == Electrics.TileScreenOn,
    };

    private static IReadOnlyList<ModelBox> ElectricMachine(ushort id)
    {
        bool on = Electrics.IsOn(id);
        var l = new List<ModelBox>();
        switch (Electrics.PartOf(id))
        {
            case ElectricPart.Dynamo: DynamoBody(l); return ElectricLaid(id, l);
            case ElectricPart.SteamGenerator: GeneratorBody(l); return ElectricLaid(id, l);
            case ElectricPart.Motor: MotorBody(l, on); return ElectricLaid(id, l);
            case ElectricPart.DoorDrive: DoorDriveBody(l, on); return ElectricLaid(id, l);
            case ElectricPart.Furnace: FurnaceBody(l, on); break;
            case ElectricPart.Fridge: FridgeBody(l, on); break;
            case ElectricPart.Charger: ChargerBody(l, on); break;
            case ElectricPart.RadioBoard: RadioBody(l, on); break;
            case ElectricPart.Stove: if (Content.EpochIds.IsStove(id)) InductionRange(l, on); else ElectricRange(l, on); break;
            default: return ElectricStub(id);
        }
        return StoveTurn(Facings.Of(id), l);
    }

    /// <summary>
    /// Vom lokalen Rahmen in den Block. Liegende Spulen haben ihre Drähte oben quer zur Welle: Läuft die nach dem Drehen längs X statt Z, tauscht
    /// die Deckfläche ihre Kachel, sonst lägen die Drähte dort längs.
    /// </summary>
    private static ModelBox[] ElectricLaid(ushort id, List<ModelBox> l)
    {
        int dir = BodyDir(id), coil = Electrics.TileCoil, across = ElTile(ElCoilAcross);
        bool swap = PowerNet.AxisOf(dir) == 0;
        return [.. l.Select(b => Lay(b, dir)).Select(b => !swap ? b : b.TopTile == coil ? b with { TopTile = across }
            : b.TopTile == across ? b with { TopTile = coil } : b)];
    }

    // ---------------- Bausteine ----------------

    /// <summary>Achteckiger Reif um die Z-Achse (Mitte 0 | 0), außen <paramref name="r"/> bis zu den Flächen, Wandstärke <paramref name="w"/>.</summary>
    private static void ElRing(List<ModelBox> l, float r, float w, float z0, float z1, int tile, int top = -1)
    {
        float h = r * 0.4142f;
        for (int k = 0; k < 8; k++) l.Add(new(-h, r - w, z0, h, r, z1, tile, RotZ: k * 45, TopTile: top));
    }

    /// <summary>Liegende Spule um die Z-Achse: Kupferdraht rundherum, die Stirnen mit den Köpfen der Wicklung.</summary>
    private static void ElWound(List<ModelBox> l, float r, float z0, float z1) =>
        SteamRound(l, 2, z0, z1, 0, 0, r, ElTile(ElCoilAcross), top: Electrics.TileCoil);

    /// <summary>
    /// Wellenende auf der Rückseite, dreht mit: Kupplungsscheibe, Welle und zuletzt dieselbe Muffe wie am Ende einer Holzachse, damit beide
    /// bündig aneinander stoßen.
    /// </summary>
    private static void ElShaftEnd(List<ModelBox> l, float from, float flange)
    {
        l.Add(TransCore(from, 6.8f));
        l.Add(TransCollar(6.8f, 8));
        SteamRound(l, 2, flange, flange + 0.8f, 0, 0, 2.7f, BlockRegistry.TileTransIron);
        for (int k = 0; k < 4; k++) // Schraubenköpfe: daran sieht man die Drehung
            l.Add(new(-0.45f, 1.75f, flange + 0.8f, 0.45f, 2.55f, flange + 1.15f, BlockRegistry.TileSteamBrass, RotZ: k * 90 + 22.5f));
    }

    /// <summary>Was sich an Dynamo, Dampfgenerator und Motor dreht: Läufer, Schwungscheibe oder Lüfter samt Wellenende, oder null.</summary>
    private static IReadOnlyList<SpinPart>? ElectricSpin(ushort id)
    {
        if (!Electrics.HasShaft(id)) return null;
        var l = new List<ModelBox>();
        switch (Electrics.PartOf(id))
        {
            case ElectricPart.Dynamo: DynamoRotor(l); break;
            case ElectricPart.SteamGenerator: GeneratorRotor(l); break;
            default: MotorRotor(l); break;
        }
        return [new SpinPart(l, BodyDir(id))];
    }

    // ---------------- Dynamo ----------------

    /// <summary>So weit reicht der Läufer des Dynamos; der Eisenring außen beginnt knapp dahinter.</summary>
    private const float DynamoRotorR = 3.9f, DynamoRingR = 5.7f;

    /// <summary>
    /// Dynamo: Eichenbrett mit Kufen, darauf ein Ring aus dunklem Eisen mit vier Kupferspulen, vorn offen, sodass man den gewickelten Läufer
    /// sieht. Vorn ein Lagersteg mit Messingbuchse, oben das Klemmbrett mit zwei Messingklemmen, hinten der Lagerdeckel.
    /// </summary>
    private static void DynamoBody(List<ModelBox> l)
    {
        int iron = Electrics.TileHousing, brass = BlockRegistry.TileSteamBrass, across = ElTile(ElCoilAcross);
        l.Add(new(-8, -8, -6.6f, 8, -7, -3.6f, StOak));       // zwei Kufen quer
        l.Add(new(-8, -8, 0.8f, 8, -7, 3.8f, StOak));
        l.Add(new(-6.6f, -7, -6.2f, 6.6f, -6, 4.4f, StOak));  // Grundbrett
        foreach (float s in (float[])[-1, 1])                 // Füße des Rings, mit Schraube
        {
            l.Add(new(System.Math.Min(s * 2.2f, s * 5.8f), -6, -3, System.Math.Max(s * 2.2f, s * 5.8f), -4.6f, 2.6f, iron));
            l.Add(new(s * 5.1f - 0.5f, -4.6f, -0.7f, s * 5.1f + 0.5f, -4, 0.3f, brass));
        }
        ElRing(l, DynamoRingR, 1.6f, -3.4f, 3, iron);
        // Feldspulen: Kupfer um den Ring gewickelt, je in der Mitte der vier schrägen Seiten, von Eisenbacken gehalten
        for (int k = 1; k < 8; k += 2)
        {
            l.Add(new(-1.7f, DynamoRingR - 1.6f, -4.1f, 1.7f, DynamoRingR + 0.6f, 3.6f, across, RotZ: k * 45, TopTile: across));
            foreach (float s in (float[])[-1, 1])
                l.Add(new(System.Math.Min(s * 1.7f, s * 2.2f), DynamoRingR - 1.6f, -4.3f, System.Math.Max(s * 1.7f, s * 2.2f), DynamoRingR + 0.9f, 3.8f, StIron, RotZ: k * 45));
        }
        // Lagersteg vorn: quer über die Öffnung, die Buchse aus Messing
        l.Add(new(-5.3f, -0.8f, -5, 5.3f, 0.8f, -4.3f, iron));
        foreach (float s in (float[])[-1, 1])
            l.Add(new(System.Math.Min(s * 4.3f, s * 5.6f), -1.1f, -5, System.Math.Max(s * 4.3f, s * 5.6f), 1.1f, -3.4f, iron));
        DiscZ(l, 0, 0, 2, -5.7f, -4.3f, brass);
        // Lagerdeckel hinten mit Messingring
        SteamRound(l, 2, 2.4f, 3.3f, 0, 0, 4.3f, iron);
        SteamRound(l, 2, 3.3f, 4.2f, 0, 0, 2.5f, brass);
        // Klemmbrett: zwei Klemmen, von jeder ein Draht zur Wicklung
        l.Add(new(-3, 5.6f, -2.4f, 3, 6.5f, 2, StOak));
        foreach (float s in (float[])[-1, 1])
        {
            SteamRound(l, 1, 6.5f, 7.1f, s * 1.8f, -0.2f, 0.95f, BlockRegistry.TileSteamCast);
            SteamRound(l, 1, 7.1f, 7.9f, s * 1.8f, -0.2f, 0.7f, brass);
            l.Add(new(s * 1.8f - 0.25f, 6.5f, -2.4f, s * 1.8f + 0.25f, 7, -0.6f, Electrics.TileCopperWire));
            l.Add(new(s * 1.8f - 0.25f, 5, -3.9f, s * 1.8f + 0.25f, 7, -2.4f, Electrics.TileCopperWire));
        }
    }

    /// <summary>Läufer des Dynamos: gewickelte Trommel zwischen acht Eisennuten, vorn der Stromwender aus Kupfer und das Wellenende.</summary>
    private static void DynamoRotor(List<ModelBox> l)
    {
        ElWound(l, 3.5f, -3, 2);
        for (int k = 0; k < 8; k++)
            l.Add(new(-0.45f, 2.9f, -3.2f, 0.45f, DynamoRotorR, 2.2f, StIron, RotZ: k * 45 + 22.5f));
        SteamRound(l, 2, -4.2f, -3.2f, 0, 0, 2.2f, StIron);
        for (int k = 0; k < 6; k++) // Lamellen des Stromwenders
            l.Add(new(-0.5f, 1.2f, -4.1f, 0.5f, 2.5f, -3.3f, Electrics.TileCopperWire, RotZ: k * 60));
        l.Add(new(-1, -1, -6.4f, 1, 1, -5.5f, StNickel));      // Wellenstumpf vorn, mit Schlitz
        l.Add(new(-1.15f, -0.25f, -6.6f, 1.15f, 0.25f, -5.9f, StIron));
        ElShaftEnd(l, 3.4f, 4.6f);
    }

    // ---------------- Dampfgenerator ----------------

    /// <summary>So weit reicht die Schwungscheibe des Dampfgenerators (bis zu den Flächen; an den Ecken acht Hundertstel mehr).</summary>
    private const float FlywheelR = 6.1f;

    /// <summary>
    /// Dampfgenerator: füllt den Block. Unten ein genietetes Stahlbett, darin die Trommel mit zwei Spannbändern, vorn der offene Ständer mit
    /// großer Kupferwicklung hinter der Schwungscheibe, oben drei Isolatoren mit Sammelschienen, vorn oben rechts das Zifferblatt.
    /// </summary>
    private static void GeneratorBody(List<ModelBox> l)
    {
        int steel = Electrics.TileSteelDark, cast = BlockRegistry.TileSteamCast, brass = BlockRegistry.TileSteamBrass, across = ElTile(ElCoilAcross);
        l.Add(new(-8, -8, -8, 8, -7, 4.5f, cast));                  // Grundplatte
        l.Add(new(-7.6f, -7, -3, 7.6f, -0.6f, 4, steel));           // Bett
        l.Add(new(-7.9f, -1.4f, -3.3f, 7.9f, -0.4f, 4.3f, cast));   // Rand des Betts
        SteamRound(l, 2, -3.2f, 3.8f, 0, 0, 7, steel);              // Trommel
        foreach (float z in (float[])[-2.6f, 2.2f]) SteamRound(l, 2, z, z + 0.9f, 0, 0, 7.3f, cast);
        // Ständer: Eisenrand, darin die Köpfe der Wicklung strahlenförmig, dunkle Tiefe für den Läufer
        ElRing(l, 6.9f, 1, -4.2f, -3, cast);
        ElRing(l, 5.9f, 1.7f, -4.6f, -3.1f, across, across);
        ElRing(l, 4.2f, 0.5f, -4.2f, -3.1f, StIron);
        // Lagerbock vorn unter der Scheibe durch bis zur Nabe, zwei Füße an den Seiten
        foreach (float s in (float[])[-1, 1])
        {
            l.Add(new(System.Math.Min(s * 6.6f, s * 7.9f), -7, -7.4f, System.Math.Max(s * 6.6f, s * 7.9f), -5.6f, -4, cast));
            l.Add(new(s * 7.25f - 0.45f, -5.6f, -6.2f, s * 7.25f + 0.45f, -5, -5.3f, brass));
        }
        // Zifferblatt vorn oben rechts, hinter der Schwungscheibe
        const float gx = -5.9f, gy = 5.9f; // im lokalen Rahmen schaut man von −Z: rechts ist −X
        l.Add(new(gx - 1.4f, gy - 1.6f, -3.6f, gx + 1.8f, gy + 1.4f, -1.2f, cast));
        Round(l, true, gx, gy, 2.05f, -4.4f, -3.6f, brass);
        Round(l, true, gx, gy, 1.6f, -4.75f, -4.4f, StEnamel);
        foreach (float a in (float[])[-100, -50, 0, 50, 100])
            l.Add(new(gx - 0.14f, gy + 0.95f, -4.88f, gx + 0.14f, gy + 1.5f, -4.75f, StIron, RotZ: a, Ox: gx, Oy: gy));
        l.Add(new(gx - 0.17f, gy - 0.3f, -5.05f, gx + 0.17f, gy + 1.3f, -4.9f, StRed, RotZ: 28, Ox: gx, Oy: gy));
        // Isolatoren und Sammelschienen obenauf
        foreach (float x in (float[])[-3, 0, 3])
        {
            SteamRound(l, 1, 6.9f, 7.5f, x, 0, 0.95f, StEnamel);
            l.Add(new(x - 0.45f, 7.4f, -1.4f, x + 0.45f, 8, 2, Electrics.TileCopperWire));
        }
        // Lager hinten, in Stufen
        SteamRound(l, 2, 3.8f, 4.5f, 0, 0, 4.2f, cast);
        DiscZ(l, 0, 0, 2.9f, 4.2f, 5.05f, brass);
    }

    /// <summary>Läufer des Dampfgenerators: vier Pole mit Kupfer, davor die schwere Schwungscheibe mit acht roten Speichen, hinten die Welle.</summary>
    private static void GeneratorRotor(List<ModelBox> l)
    {
        int cast = BlockRegistry.TileSteamCast, brass = BlockRegistry.TileSteamBrass;
        SteamRound(l, 2, -3.9f, -3.3f, 0, 0, 2.6f, StIron);
        for (int k = 0; k < 4; k++)
        {
            l.Add(new(-1, 0.8f, -4.4f, 1, 2.9f, -3.4f, Electrics.TileCoil, RotZ: k * 90 + 45));
            l.Add(new(-1.25f, 2.9f, -4.5f, 1.25f, 3.4f, -3.4f, StIron, RotZ: k * 90 + 45)); // die Ecken bleiben im Eisenring des Ständers frei
        }
        // Schwungscheibe: Kranz, Laufband aus Messing, Speichen, Nabe
        ElRing(l, FlywheelR, 1.3f, -7.4f, -5.5f, StIron);
        ElRing(l, FlywheelR - 0.35f, 0.6f, -7.6f, -5.3f, cast);
        for (int k = 0; k < 4; k++)
            l.Add(new(-0.5f, -5, -6.8f, 0.5f, 5, -6, StRed, RotZ: k * 45));
        DiscZ(l, 0, 0, 2, -7.7f, -5.2f, brass);
        DiscZ(l, 0, 0, 1.1f, -8, -6.6f, StIron);
        l.Add(new(-1, -1, -5.3f, 1, 1, -4, StIron)); // Welle zwischen Scheibe und Läufer
        ElShaftEnd(l, 4.6f, 5.2f);
    }

    // ---------------- Elektromotor ----------------

    /// <summary>So weit reicht der Lüfter des Motors in seinem Käfig.</summary>
    private const float MotorFanR = 3.6f;

    /// <summary>
    /// Elektromotor: liegende Trommel mit Kühlrippen rundum auf zwei Füßen, vorn der Käfig mit dem Lüfter, oben der Klemmkasten mit
    /// Kabelstutzen und dem Meldeglas (leuchtet, wenn er läuft), an der Seite das Typenschild.
    /// </summary>
    private static void MotorBody(List<ModelBox> l, bool on)
    {
        int iron = Electrics.TileHousing, cast = BlockRegistry.TileSteamCast, brass = BlockRegistry.TileSteamBrass;
        l.Add(new(-8, -8, -6.5f, 8, -7, 4, cast)); // Grundplatte
        foreach (float s in (float[])[-1, 1])
        {
            l.Add(new(System.Math.Min(s * 2, s * 5.6f), -7, -3.4f, System.Math.Max(s * 2, s * 5.6f), -3.6f, 2, iron));
            foreach (float z in (float[])[-2.6f, 0.6f])
                l.Add(new(s * 6.4f - 0.5f, -7, z, s * 6.4f + 0.5f, -6.4f, z + 1, brass));
        }
        SteamRound(l, 2, -3.8f, 3, 0, 0, 4.7f, cast);
        for (int k = 0; k < 24; k++) // Kühlrippen über dem dunklen Mantel; oben ist Platz für den Klemmkasten
            if (k is > 1 and < 23) l.Add(new(-0.28f, 4.3f, -3.6f, 0.28f, 6, 2.8f, iron, RotZ: k * 15));
        SteamRound(l, 2, 2.6f, 3.5f, 0, 0, 5.8f, iron);        // Lagerschild hinten
        SteamRound(l, 2, 3.5f, 4.3f, 0, 0, 2.8f, brass);
        SteamRound(l, 2, -4.4f, -3.4f, 0, 0, 5.8f, iron);      // Lagerschild vorn
        // Käfig des Lüfters: Mantel, zwei Reifen und ein Kreuz, dahinter die Flügel
        ElRing(l, 5.1f, 0.8f, -7.2f, -4.3f, iron);
        ElRing(l, 3, 0.45f, -7.5f, -6.9f, StNickel);
        l.Add(new(-4.7f, -0.35f, -7.1f, 4.7f, 0.35f, -6.8f, StNickel)); // hinter der Vorderkante des Mantels, sonst flimmert es dort
        l.Add(new(-0.35f, -4.7f, -7.02f, 0.35f, 4.7f, -6.74f, StNickel));
        DiscZ(l, 0, 0, 1.3f, -7.8f, -6.8f, StNickel);
        // Klemmkasten mit Deckel, Kabelstutzen und Meldeglas nach vorn
        l.Add(new(-2.9f, 4.2f, -3, 2.9f, 7, 2, iron));
        l.Add(new(-3.2f, 7, -3.3f, 3.2f, 7.7f, 2.3f, cast));
        SteamRound(l, 0, 2.9f, 4.4f, 5.9f, -0.5f, 0.8f, Electrics.TileRubber);
        l.Add(new(-1.1f, 5.1f, -3.4f, 1.1f, 6.7f, -3, brass));
        l.Add(new(-0.75f, 5.4f, -3.75f, 0.75f, 6.4f, -3.4f, ElTile(on ? ElLensOn : ElLensOff)));
        // Typenschild links
        l.Add(new(4.6f, -1.3f, -2.2f, 6.3f, 1.3f, 1.4f, brass));
    }

    /// <summary>Was sich am Motor dreht: vorn im Käfig der Lüfter mit sechs roten Flügeln, hinten das Wellenende.</summary>
    private static void MotorRotor(List<ModelBox> l)
    {
        SteamRound(l, 2, -6.6f, -4.8f, 0, 0, 1.3f, StIron);
        for (int k = 0; k < 6; k++)
            l.Add(new(-0.75f, 1, -6.1f, 0.75f, MotorFanR, -5.4f, StRed, RotZ: k * 60));
        ElShaftEnd(l, 3.8f, 4.9f);
    }

    // ---------------- Türantrieb ----------------

    /// <summary>
    /// Türantrieb an der Wand (+Z): flacher Messingkasten mit einer liegenden Spule, darüber die Zahnstange, die die Tür zieht, dazwischen das
    /// Ritzel. Das Meldeglas leuchtet, solange er Strom hat; dann steht die Zahnstange ein Stück weiter.
    /// </summary>
    private static void DoorDriveBody(List<ModelBox> l, bool on)
    {
        int brass = BlockRegistry.TileSteamBrass, across = ElTile(ElCoilAcross);
        l.Add(new(-5, -5, 7, 5, 5, 8, StOak));                       // Wandbrett
        l.Add(new(-4.6f, -4.6f, 5.6f, 4.6f, 0.4f, 7, brass));        // Kasten
        foreach (var (x, y) in new[] { (-4.4f, -4.4f), (3.6f, -4.4f), (-4.4f, -0.6f), (3.6f, -0.6f) })
            l.Add(new(x, y, 5.3f, x + 0.8f, y + 0.8f, 5.6f, StIron));
        // Spule zwischen zwei Eisenbacken
        SteamRound(l, 0, -3, 0.8f, -2.4f, 5, 1.45f, across, top: across);
        foreach (float x in (float[])[-3.5f, 0.7f]) SteamRound(l, 0, x, x + 0.6f, -2.4f, 5, 1.8f, StIron);
        // Ritzel in der Mitte, greift oben in die Zahnstange
        Round(l, true, 0.4f, 1.3f, 1.35f, 5, 5.7f, StNickel);
        for (int k = 0; k < 8; k++)
            l.Add(new(0.4f - 0.28f, 1.3f + 1.2f, 5.05f, 0.4f + 0.28f, 1.3f + 1.85f, 5.65f, StNickel, RotZ: k * 45 + 22.5f, Ox: 0.4f, Oy: 1.3f));
        Round(l, true, 0.4f, 1.3f, 0.5f, 4.6f, 5, StIron);
        // Zahnstange in zwei Führungen; wach ist sie einen Zahn weiter
        float at = on ? 0.55f : -0.55f;
        l.Add(new(-4.4f + at, 3.3f, 5, 4.4f + at, 4.3f, 5.8f, StNickel));
        for (int k = 0; k < 8; k++) l.Add(new(-4.1f + at + k * 1.1f, 2.7f, 5.1f, -3.6f + at + k * 1.1f, 3.3f, 5.7f, StNickel));
        foreach (float x in (float[])[-3.6f, 2.6f])
        {
            l.Add(new(x, 4.3f, 4.7f, x + 1, 4.9f, 7, StIron));
            l.Add(new(x, 2.9f, 4.5f, x + 1, 4.9f, 5, StIron));
        }
        // Meldeglas in einer Fassung neben der Spule
        DiscZ(l, 2.9f, -2.4f, 1.3f, 4.8f, 5.7f, StIron);
        DiscZ(l, 2.9f, -2.4f, 0.9f, 4.3f, 5.1f, ElTile(on ? ElLensOn : ElLensOff));
    }

    // ---------------- Elektroofen ----------------

    /// <summary>
    /// Rundes Zifferblatt in der Fläche nach vorn (Mitte 8 | 12,5: dort liegt das Bild der Kachel <see cref="Electrics.TileDial"/>), mit Zeiger;
    /// <paramref name="angle"/> gegen den Uhrzeigersinn ab oben.
    /// </summary>
    private static void ElDial(List<ModelBox> l, float z, float angle)
    {
        const float x = 8, y = 12.5f;
        Round(l, true, x, y, 2.6f, z, z + 0.35f, StIron);
        Round(l, true, x, y, 2.25f, z + 0.35f, z + 0.65f, Electrics.TileDial);
        l.Add(new(x - 0.17f, y - 0.5f, z + 0.65f, x + 0.17f, y + 1.75f, z + 0.85f, StRed, RotZ: angle, Ox: x, Oy: y));
        l.Add(new(x - 0.4f, y - 0.4f, z + 0.65f, x + 0.4f, y + 0.4f, z + 1, StIron));
    }

    /// <summary>
    /// Elektroofen: genieteter Stahlkasten auf Füßen, vorn ein Sichtfenster in einer Ziegelfassung, dahinter die Heizdrähte (kalt grau, sonst
    /// glühend), darüber Zifferblatt, Schalter und Meldeglas, oben zwei Stromschienen in Isolatoren, an den Seiten Lochblech.
    /// </summary>
    private static void FurnaceBody(List<ModelBox> l, bool on)
    {
        int steel = Electrics.TileSteelDark, brick = BlockRegistry.TileFireBrickFace, heater = on ? Electrics.TileHeaterOn : Electrics.TileHeaterOff;
        l.Add(new(0, 0, 0.6f, 16, 1, 15, BlockRegistry.TileSteamCast));
        // Gehäuse um die Kammer herum
        l.Add(new(1, 1, 1.4f, 15, 15, 9, steel));
        l.Add(new(1, 1, 9, 3, 15, 13.4f, steel));
        l.Add(new(13, 1, 9, 15, 15, 13.4f, steel));
        l.Add(new(3, 9.4f, 9, 13, 15, 13.4f, steel));
        l.Add(new(3, 1, 9, 13, 2, 13.4f, steel));
        // Kammer: Ziegel ringsum, hinten die Heizdrähte, davor zwei freie Stäbe
        l.Add(new(3, 2, 9, 3.8f, 9.4f, 13, brick));
        l.Add(new(12.2f, 2, 9, 13, 9.4f, 13, brick));
        l.Add(new(3.8f, 8.6f, 9, 12.2f, 9.4f, 13, brick));
        l.Add(new(3.8f, 2, 9, 12.2f, 2.8f, 13, brick));
        l.Add(new(3.8f, 2.8f, 9, 12.2f, 8.6f, 9.5f, heater));
        foreach (float y in (float[])[4.2f, 6.6f])
            l.Add(new(3.8f, y, 10.8f, 12.2f, y + 0.6f, 11.4f, heater));
        // Fensterrahmen mit zwei Stäben und Griff
        l.Add(new(2.4f, 1.6f, 13.4f, 3.8f, 9.6f, 14.2f, StIron));
        l.Add(new(12.2f, 1.6f, 13.4f, 13.6f, 9.6f, 14.2f, StIron));
        l.Add(new(3.8f, 8.6f, 13.4f, 12.2f, 9.6f, 14.2f, StIron));
        l.Add(new(3.8f, 1.6f, 13.4f, 12.2f, 2.8f, 14.2f, StIron));
        foreach (float x in (float[])[6.4f, 9.2f]) l.Add(new(x, 2.8f, 13.2f, x + 0.4f, 8.6f, 13.7f, StIron));
        l.Add(new(12.6f, 3.6f, 14.2f, 13.2f, 4.4f, 15.2f, StNickel));
        l.Add(new(12.6f, 7, 14.2f, 13.2f, 7.8f, 15.2f, StNickel));
        l.Add(new(12.5f, 3.4f, 15, 13.3f, 8, 15.7f, StNickel));
        // Schalttafel: Zifferblatt, links der Drehschalter, rechts das Meldeglas
        l.Add(new(1.8f, 9.8f, 13.4f, 14.2f, 14.6f, 13.7f, StNickel));
        ElDial(l, 13.7f, on ? -70 : 100);
        DiscZ(l, 3.9f, 12.2f, 1.2f, 13.7f, 14.7f, StCast);
        l.Add(new(3.65f, 11.2f, 14.7f, 4.15f, 13.2f, 15.1f, StNickel, RotZ: on ? -45 : 0, Ox: 3.9f, Oy: 12.2f));
        DiscZ(l, 12.1f, 12.2f, 1.1f, 13.7f, 14.4f, StIron);
        DiscZ(l, 12.1f, 12.2f, 0.75f, 14.1f, 14.8f, ElTile(on ? ElLensOn : ElLensOff));
        // Lochblech an den Seiten, Stromschienen oben
        l.Add(new(0.7f, 3, 3.4f, 2, 10, 10.6f, ElTile(ElGrille)));
        l.Add(new(14, 3, 3.4f, 15.3f, 10, 10.6f, ElTile(ElGrille)));
        l.Add(new(0.6f, 15, 1, 15.4f, 15.5f, 13.8f, BlockRegistry.TileSteamCast));
        foreach (float x in (float[])[4.6f, 11.4f])
        {
            l.Add(new(x - 1, 15.4f, 3.6f, x + 1, 15.8f, 5.6f, StEnamel));
            l.Add(new(x - 0.5f, 15.5f, 1.4f, x + 0.5f, 16, 5.1f, Electrics.TileCopperWire));
        }
        l.Add(new(3.4f, 9, 0.8f, 5.8f, 15.6f, 1.4f, Electrics.TileCopperWire));
        l.Add(new(10.2f, 9, 0.8f, 12.6f, 15.6f, 1.4f, Electrics.TileCopperWire));
    }

    // ---------------- Kühlschrank ----------------

    /// <summary>
    /// Kühlschrank nach den ersten mit dem Aggregat obenauf: weißer Emailkasten auf dunklem Sockel, eine Tür mit Dichtung, Hebelgriff und
    /// Scharnieren, oben der runde Verdichter in Kühllamellen, hinten das Schlangenrohr. Kühlt er, liegt Reif am Verdichter und das
    /// Meldeglas leuchtet.
    /// </summary>
    private static void FridgeBody(List<ModelBox> l, bool on)
    {
        int enamel = Electrics.TileEnamel, cold = on ? Electrics.TileFrost : Electrics.TileHousing;
        l.Add(new(0.4f, 0, 1.6f, 15.6f, 1, 13.4f, Electrics.TileRubber));
        // Kasten mit gebrochenen Kanten
        l.Add(new(1, 1, 2, 15, 11, 12.4f, enamel));
        l.Add(new(1.5f, 1, 1.5f, 14.5f, 11.4f, 12.8f, enamel));
        // Dichtung und Tür (oben und unten je ein Absatz), Zierleiste
        l.Add(new(1.4f, 1.5f, 12.8f, 14.6f, 10.9f, 13.2f, Electrics.TileRubber));
        l.Add(new(1.2f, 1.3f, 13.2f, 14.8f, 11.1f, 14.2f, enamel));
        l.Add(new(2, 2.1f, 14.2f, 14, 10.3f, 14.6f, enamel));
        l.Add(new(3, 3.1f, 14.6f, 9.8f, 3.5f, 14.8f, StNickel));
        // Hebelgriff rechts, Scharniere links
        l.Add(new(11.2f, 6.1f, 14.6f, 13.2f, 8.3f, 15, StNickel));
        l.Add(new(11.8f, 6.7f, 15, 12.6f, 7.7f, 15.6f, StNickel));
        l.Add(new(11.9f, 3.9f, 15.3f, 12.5f, 7.9f, 15.9f, StNickel));
        foreach (float y in (float[])[2.4f, 8.6f])
        {
            l.Add(new(0.6f, y, 12.4f, 1.4f, y + 1.4f, 14.4f, StNickel));
            l.Add(new(1.2f, y + 0.2f, 14.2f, 3.4f, y + 1.2f, 14.75f, StNickel));
        }
        // Schild mit Meldeglas oben in der Tür
        l.Add(new(6.2f, 8.4f, 14.6f, 9.8f, 9.6f, 14.9f, StIron));
        l.Add(new(6.7f, 8.65f, 14.9f, 9.3f, 9.35f, 15.15f, ElTile(on ? ElLensOn : ElLensOff)));
        // Verdichter: Trommel zwischen Lamellen, Kappe aus Email
        Octo(l, 8, 7, 4, 11.2f, 15, cold);
        for (int k = 0; k < 4; k++) Plate(l, 8, 7, 5.3f, 11.8f + k * 0.85f, 12.2f + k * 0.85f, k == 3 ? enamel : StNickel);
        Plate(l, 8, 7, 4.7f, 14.8f, 15.4f, enamel);
        Plate(l, 8, 7, 3.4f, 15.4f, 15.9f, enamel);
        // Schlangenrohr hinten in zwei Haltern
        for (int k = 0; k < 5; k++)
        {
            l.Add(new(3, 2.4f + k * 1.7f, 0.8f, 13, 3 + k * 1.7f, 1.4f, BlockRegistry.TileWaterPipe));
            if (k < 4) l.Add(k % 2 == 0 ? new(12.4f, 3 + k * 1.7f, 0.8f, 13, 4.1f + k * 1.7f, 1.4f, BlockRegistry.TileWaterPipe)
                : new(3, 3 + k * 1.7f, 0.8f, 3.6f, 4.1f + k * 1.7f, 1.4f, BlockRegistry.TileWaterPipe));
        }
        foreach (float x in (float[])[5, 10.4f]) l.Add(new(x, 2, 0.6f, x + 0.6f, 10.2f, 1.6f, StIron));
    }

    // ---------------- Ladestation ----------------

    /// <summary>
    /// Ladestation: Pult aus Eiche und Blech mit zwei Halterungen (Gummimulde, Bügel, zwei Kupferkontakte an der Rückwand), dazwischen das
    /// Zifferblatt, vorn im Sockel die Spule hinter Lochblech. Lädt sie, leuchtet über jeder Halterung ein Meldeglas und der Zeiger steht rechts.
    /// </summary>
    private static void ChargerBody(List<ModelBox> l, bool on)
    {
        int iron = Electrics.TileHousing;
        l.Add(new(0, 0, 1.4f, 16, 1.2f, 15, StOak));
        l.Add(new(0.8f, 1.2f, 2, 15.2f, 5.6f, 14, iron));
        l.Add(new(0.5f, 5.6f, 1.7f, 15.5f, 6.4f, 14.3f, StOak));
        // Spule vorn im Sockel: Fenster mit Messingrand, davor zwei Stege
        l.Add(new(3.4f, 1.8f, 14, 12.6f, 5.2f, 14.3f, StBrass));
        l.Add(new(4, 2.3f, 14.3f, 12, 4.7f, 14.6f, ElTile(ElCoilAcross)));
        foreach (float x in (float[])[4, 7.65f, 11.3f]) l.Add(new(x, 2.1f, 14.5f, x + 0.7f, 4.9f, 14.95f, StIron));
        // Rückwand mit Kappe
        l.Add(new(1, 6.4f, 2.4f, 15, 14.9f, 4.4f, iron));
        l.Add(new(0.6f, 14.9f, 2, 15.4f, 15.7f, 4.9f, StOak));
        ElDial(l, 4.4f, on ? -75 : 95);
        foreach (float c in (float[])[3.6f, 12.4f])
        {
            // Mulde: Gummiboden, Bügel links und rechts, Lippe vorn
            l.Add(new(c - 2.4f, 6.4f, 5.4f, c + 2.4f, 7, 13.2f, Electrics.TileRubber));
            l.Add(new(c - 2.8f, 6.4f, 6, c - 2, 9.4f, 12.6f, StNickel));
            l.Add(new(c + 2, 6.4f, 6, c + 2.8f, 9.4f, 12.6f, StNickel));
            l.Add(new(c - 2.4f, 6.4f, 12.6f, c + 2.4f, 7.9f, 13.4f, StNickel));
            l.Add(new(c - 2.9f, 9, 7.6f, c - 1.7f, 9.8f, 11, Electrics.TileRubber));
            l.Add(new(c + 1.7f, 9, 7.6f, c + 2.9f, 9.8f, 11, Electrics.TileRubber));
            // Kontakte auf einer Isolierplatte
            l.Add(new(c - 1.9f, 7.4f, 4.4f, c + 1.9f, 11, 4.9f, StEnamel));
            foreach (float s in (float[])[-1, 1]) l.Add(new(c + s * 0.95f - 0.45f, 7.9f, 4.9f, c + s * 0.95f + 0.45f, 10.5f, 5.6f, BlockRegistry.TileWaterPipe));
            // Meldeglas darüber
            DiscZ(l, c, 13, 1.15f, 4.4f, 5.2f, StIron);
            DiscZ(l, c, 13, 0.8f, 4.9f, 5.7f, ElTile(on ? ElLensOn : ElLensOff));
        }
    }

    // ---------------- Funkbrett ----------------

    /// <summary>
    /// Funkbrett: das große Lagerbrett (derselbe Schrank, dieselben Beschläge) mit einer Anzeige statt der Fächer, daneben zwei Drehknöpfe und
    /// Lautsprecher, obenauf links die Abstimmspule und rechts der Mast mit Querstäben. An leuchten Anzeige und Mastspitze.
    /// </summary>
    private static void RadioBody(List<ModelBox> l, bool on)
    {
        int frame = BlockRegistry.Get(StorageParts.Terminals[3]).TileTop, front = BlockRegistry.TileCupboard0 + 3, iron = BlockRegistry.TileStoreIron, brass = StBrass;
        int lens = ElTile(on ? ElLensOn : ElLensOff);
        l.Add(new(0, 0, 1.6f, 16, 1, 14.6f, frame));
        l.Add(new(1.4f, 1, 2.6f, 14.6f, 7.8f, 13, front, TopTile: frame));
        foreach (var (x, z) in new[] { (0.8f, 2.2f), (13.4f, 2.2f), (0.8f, 11.8f), (13.4f, 11.8f) })
            l.Add(new(x, 1, z, x + 1.8f, 7.8f, z + 1.8f, iron));
        l.Add(new(0.4f, 7.8f, 1.8f, 15.6f, 8.7f, 14.4f, frame));
        // Anzeige in einem Messingrahmen
        l.Add(new(2.6f, 1.4f, 13, 13.4f, 7.6f, 13.5f, frame));
        l.Add(new(2.8f, 2.1f, 13.5f, 10.6f, 6.9f, 13.8f, on ? Electrics.TileScreenOn : Electrics.TileScreenOff));
        l.Add(new(2.4f, 6.9f, 13.5f, 11, 7.5f, 14.2f, brass));
        l.Add(new(2.4f, 1.5f, 13.5f, 11, 2.1f, 14.2f, brass));
        l.Add(new(2.4f, 2.1f, 13.5f, 2.9f, 6.9f, 14.2f, brass));
        l.Add(new(10.5f, 2.1f, 13.5f, 11, 6.9f, 14.2f, brass));
        // Bedienung rechts: zwei Drehknöpfe, darunter das Lochblech des Lautsprechers
        foreach (float y in (float[])[6.7f, 4.7f])
        {
            DiscZ(l, 12.2f, y, 0.85f, 13.5f, 14.4f, StCast);
            l.Add(new(12.05f, y, 14.4f, 12.35f, y + 0.8f, 14.6f, StNickel, RotZ: y > 6 ? 40 : -60, Ox: 12.2f, Oy: y));
        }
        l.Add(new(11.2f, 1.5f, 13.5f, 13.2f, 3.6f, 13.9f, ElTile(ElGrille)));
        // Abstimmspule zwischen zwei Keramikscheiben, von ihrem Kopf ein Draht zum Mast
        Octo(l, 3.8f, 7.6f, 2.1f, 8.7f, 9.5f, StEnamel);
        Octo(l, 3.8f, 7.6f, 1.6f, 9.3f, 12.3f, Electrics.TileCoil);
        Octo(l, 3.8f, 7.6f, 2.1f, 12.1f, 12.9f, StEnamel);
        l.Add(new(3.4f, 12.9f, 7.2f, 4.2f, 13.5f, 8, brass));
        l.Add(new(3.6f, 13, 7.4f, 10.6f, 13.3f, 7.8f, Electrics.TileCopperWire));
        // Mast auf seinem Fuß: vier Querstäbe, nach oben kürzer, an der Spitze das Meldeglas
        l.Add(new(9, 8.7f, 5.8f, 12.6f, 9.2f, 9.4f, iron));
        l.Add(new(10, 9.2f, 6.8f, 11.6f, 10, 8.4f, StEnamel));
        l.Add(new(10.45f, 10, 7.25f, 11.15f, 15.1f, 7.95f, StNickel));
        foreach (var (y, half) in new[] { (10.6f, 4.6f), (11.8f, 3.8f), (13.4f, 2.9f), (14.5f, 1.9f) })
            l.Add(new(10.8f - half, y, 7.35f, 10.8f + half, y + 0.45f, 7.85f, StNickel));
        l.Add(new(10.2f, 14.9f, 7, 11.4f, 16, 8.2f, lens));
        // Rückseite: Kabelanschluss
        l.Add(new(6.4f, 3, 1.8f, 9.6f, 6.2f, 2.6f, iron));
        l.Add(new(7.2f, 3.8f, 1.2f, 8.8f, 5.4f, 1.8f, StEnamel));
    }

    // ---------------- Elektroherd ----------------

    /// <summary>
    /// Elektroherd: weißes Email mit Nickelbeschlägen, zwei Kochplatten an denselben Stellen wie die Ringe der großen Herde
    /// (<see cref="RangePots"/>), hinten eine Rückwand mit Zifferblatt, vorn Drehknöpfe, Meldeglas und die Backofentür. Heiß glühen nur die
    /// Platten: kein Feuer, kein Rauch.
    /// </summary>
    private static void ElectricRange(List<ModelBox> l, bool hot)
    {
        int enamel = Electrics.TileEnamel;
        l.Add(new(0.2f, 0, 1.6f, 15.8f, 1, 13.2f, Electrics.TileRubber));
        l.Add(new(0.8f, 1, 1, 15.2f, 9.2f, 13.6f, enamel));
        // Platte mit Nickelleiste
        l.Add(new(0.3f, 9.2f, 0.7f, 15.7f, 10.2f, 14.2f, enamel));
        l.Add(new(0.3f, 9.3f, 14.2f, 15.7f, 10, 14.6f, StNickel));
        foreach (var pot in RangePots)
        {
            Hoop8(l, pot.X, pot.Z, 3, 0.7f, 10, pot.Y, StNickel);
            Plate(l, pot.X, pot.Z, 2.5f, 10.1f, pot.Y - 0.05f, ElTile(hot ? ElPlateOn : ElPlateOff));
        }
        // Rückwand mit Zifferblatt und Bord
        l.Add(new(0.6f, 10.2f, 0.8f, 15.4f, 15.2f, 1.9f, enamel));
        l.Add(new(0.4f, 15.2f, 0.6f, 15.6f, 15.7f, 3.4f, StNickel));
        foreach (float x in (float[])[1.2f, 14.2f]) l.Add(new(x, 14, 1.9f, x + 0.6f, 15.2f, 3, StNickel));
        ElDial(l, 1.9f, hot ? -80 : 60);
        // Bedienleiste: vier Drehknöpfe (heiß stehen die beiden inneren schräg), in der Mitte das Meldeglas
        l.Add(new(1.4f, 7.3f, 13.6f, 14.6f, 9, 13.9f, StNickel));
        foreach (float x in (float[])[2.8f, 5.2f, 10.8f, 13.2f])
        {
            DiscZ(l, x, 8.15f, 0.75f, 13.9f, 14.8f, StCast);
            l.Add(new(x - 0.15f, 8.15f, 14.8f, x + 0.15f, 8.85f, 15, StEnamel, RotZ: hot && x is > 5 and < 11 ? -60 : 0, Ox: x, Oy: 8.15f));
        }
        l.Add(new(7.1f, 7.7f, 13.9f, 8.9f, 8.6f, 14.3f, ElTile(hot ? ElLensOn : ElLensOff)));
        // Backofentür mit Fenster und Griffstange
        l.Add(new(1.6f, 1.4f, 13.6f, 14.4f, 6.8f, 14.4f, enamel));
        l.Add(new(4, 2, 14.4f, 12, 5, 14.6f, StNickel));
        l.Add(new(4.5f, 2.4f, 14.6f, 11.5f, 4.6f, 14.75f, OvSoot));
        foreach (float x in (float[])[3, 12.4f]) l.Add(new(x, 5.6f, 14.4f, x + 0.6f, 6.3f, 15.2f, StNickel));
        l.Add(new(2.6f, 5.6f, 15.2f, 13.4f, 6.3f, 15.8f, StNickel));
        // Kabel hinten
        l.Add(new(7, 2, 0.4f, 9, 4, 1, StIron));
    }

    // ---------------- Gegenstände ----------------

    /// <summary>Für das Symbol: Kupferspule, Bohrhammer und Kettensäge; die Werkzeuge liegen wie alle mit der Spitze nach rechts oben.</summary>
    internal static IReadOnlyList<ModelBox> ElectricItem(ushort id) => Tool(id) ?? ItemForm(id)!;

    /// <summary>Kupferspule: Kupferdraht auf einer Holzspule um einen Eisenkern, ein Drahtende hängt heraus (Pixel ab der Blockecke, Mitte 8 | 8 | 8).</summary>
    private static List<ModelBox>? BuildCoil(ushort id)
    {
        if (id != Items.ItemIds.Coil) return null;
        var l = new List<ModelBox>();
        SteamRound(l, 1, 3.6f, 4.8f, 8, 8, 4.4f, StOak);
        SteamRound(l, 1, 4.8f, 11.2f, 8, 8, 3.5f, Electrics.TileCoil);
        SteamRound(l, 1, 11.2f, 12.4f, 8, 8, 4.4f, StOak);
        SteamRound(l, 1, 2.8f, 13.2f, 8, 8, 1.3f, StIron);
        l.Add(new(9.6f, 9.8f, 11, 10.2f, 10.4f, 12.6f, Electrics.TileCopperWire));
        l.Add(new(9.6f, 5.4f, 12.2f, 10.2f, 10.4f, 12.8f, Electrics.TileCopperWire));
        l.Add(new(9.6f, 5.4f, 12.8f, 10.2f, 6, 14, Electrics.TileCopperWire));
        return l;
    }
}
