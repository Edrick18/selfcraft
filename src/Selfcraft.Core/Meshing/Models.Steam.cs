using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Maschinen neu bauen, Dampf: Dampfmaschine, Pumpe, Blasebalg, Wasserrohre und Rieselrohr als genaue Modelle. Nur das Aussehen ist neu:
/// Auswahlkasten, Anschlüsse, Achsen, Drehrichtungen und Bewegungen sind dieselben wie vorher (die Stellen, an denen die Modelle
/// eingehängt sind, stehen in Models.Machines, Models.Driven und Models.Rest). Alle Maße in Pixeln; die Körper der Maschinen im
/// lokalen Rahmen (ab Blockmitte, +Z zum Anschluss, Vorderseite −Z).
/// </summary>
public static partial class Models
{
    // ---------------- Bausteine ----------------

    /// <summary>
    /// Rundkörper aus Quadern, mit der Achse längs <paramref name="axis"/> (0 = X, 1 = Y, 2 = Z) von <paramref name="a0"/> bis <paramref name="a1"/>,
    /// Mitte (<paramref name="cu"/>, <paramref name="cv"/>) in den beiden anderen Achsen (der Reihe nach), Halbmesser <paramref name="r"/> bis zu den
    /// Flächen. Ab 2,4 Pixeln ein genaues Achteck aus vier Quadern (zwei gerade, zwei um 45° gedreht), darunter zwei ineinander gesteckte
    /// Quader. Die Stirn zeigt <paramref name="end"/> (nur bei langen Körpern), bei senkrechten Körpern Deckel und Boden <paramref name="top"/>.
    /// </summary>
    private static void SteamRound(List<ModelBox> list, int axis, float a0, float a1, float cu, float cv, float r, int tile, int end = -1, int top = -1)
    {
        if (a1 - a0 <= 2 * r + 0.01f) end = -1;
        ModelBox Part(float hu, float hv, float turn) => axis switch
        {
            0 => new(a0, cu - hu, cv - hv, a1, cu + hu, cv + hv, tile, end, RotX: turn, Ox: a0, Oy: cu, Oz: cv, TopTile: top),
            1 => new(cu - hu, a0, cv - hv, cu + hu, a1, cv + hv, tile, end, RotY: turn, Ox: cu, Oy: a0, Oz: cv, TopTile: top),
            _ => new(cu - hu, cv - hv, a0, cu + hu, cv + hv, a1, tile, end, RotZ: turn, Ox: cu, Oy: cv, Oz: a0, TopTile: top),
        };
        if (r < 2.4f)
        {
            list.Add(Part(r * 0.97f, r * 0.97f, 0));
            list.Add(Part(r * 0.9f, r * 0.9f, 45));
            return;
        }
        float s = 0.4142f * r;
        list.Add(Part(r, s, 0));
        list.Add(Part(s, r, 0));
        list.Add(Part(r, s, 45));
        list.Add(Part(r, s, -45));
    }

    // ---------------- Dampfmaschine ----------------

    /// <summary>
    /// Körper der Dampfmaschine: Ziegelsockel, darauf der liegende Kessel aus genietetem Blech (vorn die Feuertür aus Messing, kalt
    /// schwarz, brennend glühend; zwei Messingbänder), links der Schornstein, obenauf Zylinder mit Dampfkasten, Gleitbahn für den
    /// Kreuzkopf, Dom mit Sicherheitsventil und Manometer, an der Seite das Lager des Schwungrads, links der Speisewasserstutzen.
    /// </summary>
    private static IReadOnlyList<ModelBox> SteamEngineBody(bool lit)
    {
        int brick = BlockRegistry.TileOvBrick, cast = BlockRegistry.TileSteamCast, plate = BlockRegistry.TileSteamPlate;
        int brass = BlockRegistry.TileSteamBrass, soot = BlockRegistry.TileSteamSoot, pipe = BlockRegistry.TileWaterPipe;
        var l = new List<ModelBox>
        {
            new(-7, -8, -7, 7, -6, 4.5f, brick),                                 // Sockel
            // Feuertür auf dem Kesselboden vorn: Messingrahmen, dahinter Glut oder Ruß; Griff
            new(-2.4f, -0.5f, -7.5f, 2.4f, 0.2f, -7, brass),
            new(-2.4f, -4.6f, -7.5f, 2.4f, -3.9f, -7, brass),
            new(-2.4f, -3.9f, -7.5f, -1.7f, -0.5f, -7, brass),
            new(1.7f, -3.9f, -7.5f, 2.4f, -0.5f, -7, brass),
            new(-1.7f, -3.9f, -7.4f, 1.7f, -0.5f, -7, lit ? BlockRegistry.TileOvGlow : BlockRegistry.TileOvSoot),
            new(1.2f, -2.8f, -8, 1.9f, -1.6f, -7.5f, brass),
        };
        // Kessel: liegendes Achteck aus Blech, zwei Messingbänder
        SteamRound(l, 2, -7, 4.5f, 0, -1, 4.5f, plate);
        SteamRound(l, 2, -5.9f, -5.1f, 0, -1, 4.75f, brass);
        SteamRound(l, 2, 2.9f, 3.7f, 0, -1, 4.75f, brass);
        // Schornstein auf der linken Kesselschulter: rußiger Schaft, Messingkragen, gusseiserne Kappe bis an die Blockkante (dort steigt der Rauch auf)
        SteamRound(l, 1, 0.5f, 7, -3.25f, -5.25f, 1.25f, soot);
        SteamRound(l, 1, 2.2f, 2.9f, -3.25f, -5.25f, 1.65f, brass);
        SteamRound(l, 1, 7, 8, -3.25f, -5.25f, 1.7f, cast);
        // Zylinder auf dem Kessel (Mitte 4,5 hoch), Deckel aus Messing, daneben der Dampfkasten, aus dem es dampft (Flames.SteamVent)
        SteamRound(l, 2, -1.6f, 2.4f, 0, 4.5f, 1.75f, cast);
        SteamRound(l, 2, -2.1f, -1.6f, 0, 4.5f, 2, brass);
        SteamRound(l, 2, 2.4f, 2.9f, 0, 4.5f, 2, brass);
        l.Add(new(1.8f, 3.4f, -1.2f, 3.3f, 5.2f, 1.8f, cast));
        l.Add(new(3.3f, 3.8f, -0.6f, 3.6f, 4.8f, 1.2f, brass));
        // Gleitbahn des Kreuzkopfs: linke Wand, Ober- und Unterschiene (nach rechts offen, dort läuft das Gestänge zum Rad)
        l.Add(new(-1.9f, 3.4f, -6.4f, -1.4f, 5.9f, -2.1f, cast));
        l.Add(new(-1.9f, 5.5f, -6.4f, 1.5f, 5.9f, -2.1f, cast));
        l.Add(new(-1.9f, 3.4f, -6.4f, 1.5f, 3.8f, -2.1f, cast));
        // Dom links hinter dem Zylinder mit Sicherheitsventil: Schaft und Gewicht
        SteamRound(l, 1, 1.2f, 4.2f, -3, 1, 1.4f, brass);
        SteamRound(l, 1, 4.2f, 4.7f, -3, 1, 1, brass);
        l.Add(new(-3.25f, 4.7f, 0.75f, -2.75f, 6, 1.25f, cast));
        l.Add(new(-3.8f, 5.6f, 0.2f, -2.2f, 6.8f, 1.8f, brass));
        // Manometer hinten rechts: Fuß, Messinggehäuse, Zifferblatt, Zeiger
        l.Add(new(2.9f, 2.2f, 2.5f, 3.5f, 4.4f, 3, brass));
        SteamRound(l, 2, 2.3f, 3.1f, 3.2f, 5.6f, 1.3f, brass);
        l.Add(new(2.25f, 4.65f, 2.15f, 4.15f, 6.55f, 2.3f, BlockRegistry.TileSteamDial));
        l.Add(new(3.1f, 5.6f, 1.95f, 3.3f, 6.5f, 2.15f, cast, RotZ: -35, Ox: 3.2f, Oy: 5.6f, Oz: 1.95f));
        // Speisewasserstutzen links (Wasser kommt von dort), mit Muffe und Flansch
        l.Add(new(-8, -1.8f, -1.8f, -4.2f, 1.8f, 1.8f, pipe));
        l.Add(new(-6.6f, -2.3f, -2.3f, -5.9f, 2.3f, 2.3f, brass));
        l.Add(new(-8, -2.5f, -2.5f, -7, 2.5f, 2.5f, BlockRegistry.TileSteamFlange));
        // Lager des Schwungrads außen: Fuß, Ständer, Messingkappe
        l.Add(new(6.9f, -8, -0.8f, 8, -6.8f, 1.8f, cast));
        l.Add(new(7.3f, -6.8f, -0.2f, 8, 1.5f, 1.2f, cast));
        l.Add(new(7.3f, 1.5f, -0.5f, 8, 2.1f, 1.5f, brass));
        return l;
    }

    /// <summary>Schwungrad (dreht) und Gestänge (gleitet) der Dampfmaschine; Achsen, Drehpunkt, Wege und Drehsinn wie bisher.</summary>
    private static IReadOnlyList<DrivenPart> SteamEngineDriven(int dir)
    {
        int cast = BlockRegistry.TileSteamCast, brass = BlockRegistry.TileSteamBrass;
        (float X, float Y, float Z) c = (6.25f, 0.5f, 0.5f);
        var wheel = new List<ModelBox>();
        // Kranz aus acht Stücken, vier Doppelspeichen, achteckige Nabe, Kurbelarm mit Zapfen nach innen, Gegengewicht gegenüber
        for (int k = 0; k < 8; k++)
            wheel.Add(new ModelBox(5.6f, c.Y + 3.4f, c.Z - 1.95f, 6.9f, c.Y + 4.5f, c.Z + 1.95f, cast, RotX: k * 45, Ox: c.X, Oy: c.Y, Oz: c.Z));
        var spokeA = new ModelBox(5.9f, c.Y - 3.6f, c.Z - 0.5f, 6.6f, c.Y + 3.6f, c.Z + 0.5f, cast);
        var spokeB = new ModelBox(5.9f, c.Y - 0.5f, c.Z - 3.6f, 6.6f, c.Y + 0.5f, c.Z + 3.6f, cast);
        wheel.Add(spokeA);
        wheel.Add(spokeB);
        wheel.Add(spokeA with { RotX = 45, Ox = c.X, Oy = c.Y, Oz = c.Z });
        wheel.Add(spokeB with { RotX = 45, Ox = c.X, Oy = c.Y, Oz = c.Z });
        wheel.Add(new ModelBox(5.5f, c.Y - 1.3f, c.Z - 1.3f, 7.3f, c.Y + 1.3f, c.Z + 1.3f, cast));
        wheel.Add(new ModelBox(5.5f, c.Y - 1.3f, c.Z - 1.3f, 7.3f, c.Y + 1.3f, c.Z + 1.3f, brass, RotX: 45, Ox: c.X, Oy: c.Y, Oz: c.Z));
        wheel.Add(new ModelBox(5.5f, c.Y - 0.6f, c.Z - 1.75f, 5.9f, c.Y + 0.6f, c.Z, cast));
        wheel.Add(new ModelBox(4.95f, c.Y - 0.5f, c.Z - 1.75f, 5.5f, c.Y + 0.5f, c.Z - 0.75f, brass));
        wheel.Add(new ModelBox(5.5f, c.Y - 1.4f, c.Z + 0.5f, 6, c.Y + 1.4f, c.Z + 3.3f, cast));
        // Kolbenstange mit Kreuzkopf, Lenkstange zum Rad und Kulissenrahmen um den Kurbelzapfen (gleitet in Z, 2,5 Pixel)
        ModelBox[] rod =
        [
            new(-0.45f, 4.05f, -4.7f, 0.45f, 4.95f, -1.7f, cast),
            new(-1.2f, 3.4f, -6.2f, 1.2f, 5.5f, -4.6f, brass),
            new(1.2f, 4, -5.9f, 4.7f, 5, -4.9f, cast),
            new(4.7f, 4, -5.9f, 5.4f, 5, 0.5f, cast),
            new(4.7f, -1.7f, -2, 5.4f, 4, -1.35f, cast),
            new(4.7f, -1.7f, -0.15f, 5.4f, 4, 0.5f, cast),
            new(4.7f, -2.4f, -2, 5.4f, -1.7f, 0.5f, cast),
        ];
        return
        [
            new DrivenPart(wheel, dir, DriveKind.Spin, (1, 0, 0), c),
            new DrivenPart(rod, dir, DriveKind.Slide, (0, 0, 1), (0, 0, 0), Amount: 2.5f),
        ];
    }

    // ---------------- Pumpe ----------------

    /// <summary>
    /// Körper der Pumpe: Steinsockel und Gussplatte, Zylinder mit Messingband und Kappe, oben das Gehäuse unter dem Antrieb, daneben die
    /// Führung der Kolbenstange, vorn der Auslauf mit Muffe, Windkessel und Flansch (an der Blockkante, wo das Rohr ansetzt).
    /// </summary>
    private static IReadOnlyList<ModelBox> SteamPumpBody()
    {
        int cast = BlockRegistry.TileSteamCast, brass = BlockRegistry.TileSteamBrass;
        var l = new List<ModelBox>
        {
            new(-6, -8, -6, 6, -6.4f, 6, BlockRegistry.TileOvStone),
            new(-5, -6.4f, -5, 5, -5, 5, cast, TopTile: cast),
        };
        SteamRound(l, 1, -4.2f, 1.4f, 0, 0, 3.3f, cast);
        SteamRound(l, 1, -5, -4.2f, 0, 0, 4, brass);
        SteamRound(l, 1, -2.2f, -1.4f, 0, 0, 3.65f, brass);
        SteamRound(l, 1, 1.4f, 3.2f, 0, 0, 3.7f, brass);
        l.Add(new(-3, 3.2f, -3, 3, 4.5f, 3, cast, TopTile: cast));
        // Führung der Kolbenstange rechts: Arm vom Zylinder, Hülse, Messingring (die Stange gleitet darin, siehe SteamPumpDriven)
        l.Add(new(3, 0, 1.4f, 4.2f, 1, 2.6f, cast));
        l.Add(new(3.9f, -1.2f, 1.2f, 5.5f, 2.4f, 2.8f, cast));
        l.Add(new(3.8f, 2.4f, 1.1f, 5.6f, 2.9f, 2.9f, brass));
        // Auslauf in Blickrichtung (bis an die Blockkante), Windkessel darauf, Flansch am Ende
        l.Add(new(-1.8f, -1.8f, 3, 1.8f, 1.8f, 8, BlockRegistry.TileWaterPipe));
        l.Add(new(-2.4f, -2.4f, 3.7f, 2.4f, 2.4f, 4.3f, brass));
        SteamRound(l, 1, 1, 4.6f, 0, 5.3f, 1.7f, BlockRegistry.TileWaterPipe);
        SteamRound(l, 1, 4.6f, 5.3f, 0, 5.3f, 1.3f, brass);
        l.Add(new(-2.5f, -2.5f, 7, 2.5f, 2.5f, 8, BlockRegistry.TileSteamFlange));
        return l;
    }

    /// <summary>Kolbenstange der Pumpe: Stange, Kopf und Anschlagring, hebt und senkt sich 3 Pixel je Umdrehung wie bisher.</summary>
    private static IReadOnlyList<DrivenPart> SteamPumpDriven(int dir)
    {
        int cast = BlockRegistry.TileSteamCast, brass = BlockRegistry.TileSteamBrass;
        ModelBox[] rod =
        [
            new(4.4f, -0.5f, 1.7f, 5, 4, 2.3f, cast),
            new(4.1f, 0.8f, 1.5f, 5.3f, 1.4f, 2.5f, brass),
            new(4, 4, 1.4f, 5.4f, 4.8f, 2.6f, brass),
        ];
        return [new DrivenPart(rod, dir, DriveKind.Slide, (0, 1, 0), (0, 0, 0), Amount: 3)];
    }

    // ---------------- Blasebalg ----------------

    /// <summary>
    /// Fester Teil des Blasebalgs (lokales +Z zeigt zum Feuer): Bodenbrett in Stufen wie ein Birnenblatt, darauf der untere Lederwulst, die
    /// gusseiserne Düse (der einzige Quader mit der Kachel des Ambosses) mit zwei Kragen.
    /// </summary>
    private static ModelBox[] SteamBellowsBody()
    {
        int wood = BlockRegistry.TileRotorTimber, leather = BlockRegistry.TileSteamLeather, cast = BlockRegistry.TileSteamCast;
        return
        [
            new(-6.5f, -8, -7, 6.5f, -6.8f, -1, wood, TopTile: wood),
            new(-5, -8, -1, 5, -6.8f, 2, wood, TopTile: wood),
            new(-3.2f, -8, 2, 3.2f, -6.8f, 3.6f, wood, TopTile: wood),
            new(-5.8f, -6.8f, -6.3f, 5.8f, -4.2f, -1, leather),
            new(-4.3f, -6.8f, -1, 4.3f, -4.2f, 2, leather),
            new(-2.5f, -6.8f, 2, 2.5f, -4.2f, 3.4f, leather),
            new(-2.6f, -8, 3.6f, 2.6f, -4.4f, 4.6f, cast),
            new(-1.8f, -7.7f, 4.6f, 1.8f, -4.7f, 5.4f, cast),
            new(-1.1f, -7.3f, 5.4f, 1.1f, -5.1f, 8, BlockRegistry.TileAnvilSide, EndTile: cast),
        ];
    }

    /// <summary>
    /// Der bewegte Teil des Blasebalgs: Deckbrett in Stufen, Lederbalg darüber, Eisenbänder, Scharnierplatte an der Düse und der Bügelgriff
    /// vorn. Gelenk, Achse, Weg (14 Grad) und Richtung wie bisher.
    /// </summary>
    private static DrivenPart SteamBellowsLid()
    {
        int wood = BlockRegistry.TileRotorTimber, leather = BlockRegistry.TileSteamLeather, cast = BlockRegistry.TileSteamCast;
        int log = BlockRegistry.TileLogSide, logEnd = BlockRegistry.TileLogTop;
        return new DrivenPart(
        [
            new(-6.5f, -3.8f, -7, 6.5f, -2.6f, -1, wood, TopTile: wood),
            new(-5, -3.8f, -1, 5, -2.6f, 2, wood, TopTile: wood),
            new(-3.2f, -3.8f, 2, 3.2f, -2.6f, 3.6f, wood, TopTile: wood),
            new(-6.2f, -6.8f, -6.7f, 6.2f, -3.8f, -1, leather),
            new(-4.7f, -6.8f, -1, 4.7f, -3.8f, 2, leather),
            new(-3, -6.8f, 2, 3, -3.8f, 3.4f, leather),
            new(-6.7f, -3.9f, -5.6f, 6.7f, -2.2f, -4.8f, cast),
            new(-6.7f, -3.9f, -2.6f, 6.7f, -2.2f, -1.8f, cast),
            new(-2.6f, -3.8f, 3.6f, 2.6f, -2.2f, 5, cast),
            new(-2.4f, -2.6f, -6.6f, -1.6f, -1.7f, -5.8f, log, logEnd),
            new(1.6f, -2.6f, -6.6f, 2.4f, -1.7f, -5.8f, log, logEnd),
            new(-2.4f, -1.7f, -6.6f, 2.4f, -0.9f, -5.8f, log, logEnd),
        ], 4, DriveKind.Breathe, (1, 0, 0), (0, -2, 5), Amount: 14, Ratio: 1); // positiv: das vordere Ende mit dem Griff hebt sich
    }

    // ---------------- Rohre und Rieselrohr ----------------

    /// <summary>
    /// Ein Rohrstück von der Blockmitte zu einer Seite: Rohr aus Kupfer (rund aus zwei Quadern), Messingmuffe, schwarzer Dichtring und
    /// ein eiserner Flansch mit vier Schrauben am Blockrand. <paramref name="start"/> ist, wo das Rohr beginnt (in der Mitte 8).
    /// </summary>
    private static void SteamArm(List<ModelBox> boxes, int axis, bool plus, float start, int pipe)
    {
        float a0 = plus ? start : 0, a1 = plus ? 16 : start;
        // Stück von bis (von der Mitte aus gezählt, 8 bis 16) auf die Seite gelegt: bei minus gespiegelt
        (float, float) Span(float from, float to) => plus ? (from, to) : (16 - to, 16 - from);
        boxes.Add(Rod(axis, a0, a1, 1.8f, pipe, 0));
        boxes.Add(Rod(axis, a0, a1, 1.8f * 0.95f, pipe, 45));
        var (m0, m1) = Span(11.6f, 13.2f);
        boxes.Add(Rod(axis, m0, m1, 2.4f, BlockRegistry.TileSteamBrass, 0));
        var (g0, g1) = Span(14.1f, 14.8f);
        boxes.Add(Rod(axis, g0, g1, 2.2f, BlockRegistry.TileSteamGasket, 0));
        var (f0, f1) = Span(14.8f, 16);
        boxes.Add(Rod(axis, f0, f1, 2.9f, BlockRegistry.TileSteamFlange, 0));
    }

    /// <summary>Wasserrohr nach den Nachbarn: je verbundener Seite ein Rohrstück, wo es nicht gerade durchläuft ein Messingknoten.</summary>
    private static IReadOnlyList<ModelBox> SteamPipe(int mask)
    {
        var boxes = new List<ModelBox>();
        for (int s = 0; s < ConnectSides.Length; s++)
            if ((mask & (1 << s)) != 0) SteamArm(boxes, s / 2, s % 2 == 0, 8, BlockRegistry.TileWaterPipe);
        bool straight = mask is 0b000011 or 0b001100 or 0b110000;
        if (!straight) SteamNode(boxes);
        return boxes;
    }

    /// <summary>Knoten in der Mitte eines Rohrs: ein Messingwürfel mit dem um 45° gedrehten Zwilling (achteckig von oben).</summary>
    private static void SteamNode(List<ModelBox> boxes)
    {
        int brass = BlockRegistry.TileSteamBrass;
        boxes.Add(new ModelBox(5.8f, 5.8f, 5.8f, 10.2f, 10.2f, 10.2f, brass));
        boxes.Add(new ModelBox(6, 5.8f, 6, 10, 10.2f, 10, brass, RotY: 45, Ox: 8, Oy: 8, Oz: 8));
    }

    /// <summary>
    /// Rieselrohr: Brause mit gusseisernem Fuß, Messingkörper und Rose (trocken mit dunklen, nass mit blauen Löchern; nass auch der Körper
    /// dunkel und tropfend), vier Messingtüllen mit Mündung (nass mit Strahlen); kommt das Wasser von oben oder von der Seite, führt ein
    /// Kupferrohr zum Steigrohr hinab in den Kopf.
    /// </summary>
    private static List<ModelBox> SteamIrrigator(ushort id, int mask)
    {
        bool wet = id == BlockIds.IrrigatorWet;
        int pipe = BlockRegistry.TileWaterPipe, jet = BlockRegistry.TileWaterJet;
        int brass = wet ? BlockRegistry.TileSteamBrassWet : BlockRegistry.TileSteamBrass, rose = wet ? BlockRegistry.TileSteamRoseWet : BlockRegistry.TileSteamRose;
        var boxes = new List<ModelBox>();
        SteamRound(boxes, 1, 0, 1, 8, 8, 3.3f, BlockRegistry.TileSteamCast);
        SteamRound(boxes, 1, 1, 3.6f, 8, 8, 2.6f, brass);
        boxes.Add(new ModelBox(6, 3.6f, 6, 10, 4.4f, 10, brass, TopTile: rose));
        // Tülle und Strahl je Seite, beschrieben für +X (a nach außen, b quer) und in die vier Seiten gelegt
        foreach (int s in new[] { 0, 1, 4, 5 })
        {
            ModelBox Side(float a0, float y0, float b0, float a1, float y1, float b1, int t)
            {
                float lo = s % 2 == 0 ? a0 : 16 - a1, hi = s % 2 == 0 ? a1 : 16 - a0;
                return s < 2 ? new(lo, y0, b0, hi, y1, b1, t) : new(b0, y0, lo, b1, y1, hi, t);
            }
            boxes.Add(Side(10.2f, 1.4f, 7.2f, 12, 2.6f, 8.8f, brass));
            boxes.Add(Side(12, 1.2f, 6.9f, 12.9f, 2.8f, 9.1f, brass));
            boxes.Add(Side(12.9f, 1.6f, 7.5f, 13, 2.4f, 8.5f, BlockRegistry.TileSteamGasket)); // die Mündung, dunkel
            if (!wet) continue;
            boxes.Add(Side(13, 1.7f, 7.5f, 14.4f, 3, 8.5f, jet));  // steigt aus der Tülle
            boxes.Add(Side(14.4f, 0.3f, 7.6f, 15.9f, 2.3f, 8.4f, jet)); // fällt auf den Boden
        }
        bool up = (mask & 0b100) != 0;
        int sides = mask & 0b110011;
        if (up || sides != 0)
        {
            float top = up ? 16 : 8 + 1.8f;
            boxes.Add(Rod(1, 4.2f, top, 1.8f, pipe, 0));
            boxes.Add(Rod(1, 4.2f, top, 1.8f * 0.95f, pipe, 45));
            if (up)
            {
                boxes.Add(Rod(1, 11.6f, 13.2f, 2.4f, BlockRegistry.TileSteamBrass, 0));
                boxes.Add(Rod(1, 14.1f, 14.8f, 2.2f, BlockRegistry.TileSteamGasket, 0));
                boxes.Add(Rod(1, 14.8f, 16, 2.9f, BlockRegistry.TileSteamFlange, 0));
            }
            for (int s = 0; s < 6; s++)
                if ((sides & (1 << s)) != 0) SteamArm(boxes, s / 2, s % 2 == 0, 8, pipe);
            if (sides != 0) SteamNode(boxes);
        }
        else if (wet)
        {
            boxes.Add(new ModelBox(7.5f, 4.4f, 7.5f, 8.5f, 9.5f, 8.5f, jet));
            boxes.Add(new ModelBox(6.5f, 9.5f, 6.5f, 9.5f, 10.3f, 9.5f, jet));
        }
        return boxes;
    }

    // ---------------- Symbole ----------------

    /// <summary>
    /// Die Quader, aus denen das Symbol (0 Dampfmaschine, 1 Pumpe, 2 Blasebalg, 3 Rohr, 4 Rieselrohr) gezeichnet wird: Körper, drehende
    /// und bewegte Teile in Ruhe, jeweils in Blockpixeln (0 bis 16), so gedreht, dass die Vorderseite zum Betrachter zeigt.
    /// </summary>
    internal static IReadOnlyList<ModelBox> SteamIconShape(int k)
    {
        switch (k)
        {
            case 0: return SteamAssembled(SteamFacing(BlockIds.SteamEngine, 1));
            case 1: return SteamAssembled(SteamFacing(BlockIds.Pump, 4));
            case 2: return SteamAssembled(SteamFacing(BlockIds.Bellows, 0));
            case 3: return Connected(BlockIds.WaterPipe, 0b000011);
            default: return Connected(BlockIds.Irrigator, 0);
        }
    }

    /// <summary>Die Richtung des Blocks, deren lokales +Z (Rückseite, Auslauf, Düse) nach <paramref name="dir"/> zeigt.</summary>
    private static ushort SteamFacing(ushort block, int dir)
    {
        for (int f = 0; f < 4; f++)
            if (PowerNet.FacingDir(f) == dir) return Facings.Make(block, f);
        return block;
    }

    private static List<ModelBox> SteamAssembled(ushort id)
    {
        var list = new List<ModelBox>(Block(id)!);
        foreach (var p in Driven(id)) list.AddRange(p.Boxes.Select(b => Lay(b, p.Dir)));
        foreach (var s in Spinning(id)) list.AddRange(s.Boxes.Select(b => Lay(b, s.Dir)));
        return list;
    }
}
