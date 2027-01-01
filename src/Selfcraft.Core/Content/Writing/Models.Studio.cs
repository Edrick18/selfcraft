using System.Numerics;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Wool;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Was sich an Kamera, Tisch und Presse bewegt (<see cref="Models.StudioPose"/>).</summary>
public enum StudioMove : byte { Still, Bed, Platen, Screw, Roller, Lifted, Cylinder, Shaft, FlatBed, Drum, Fed, Rock }

/// <summary>Ein Teil eines Geräts: Kästen um seine Achse, und wo die Achse liegt (Pixel über das ganze Gerät, von unten links vorn gesehen).</summary>
public readonly record struct StudioPiece(StudioMove Move, float X, float Y, float Z, IReadOnlyList<ModelBox> Boxes);

/// <summary>Was man einem Gerät ansieht: welche Vorlage, wie viel Papier und Fertiges (0 bis 4), welche Farbe auf Ballen und Walzen ist, ob Lettern oder Bäder da sind.</summary>
public readonly record struct StudioLook(ushort Work, int Paper, ushort PaperItem, int Out, ushort OutItem, bool Inked, byte Hue, bool Extra)
{
    public static StudioLook Of(StudioView v)
    {
        static int Step(ItemStack s) => s.IsEmpty ? 0 : System.Math.Clamp((s.Count + 7) / 8, 1, 4);
        return new(v.Work.Id, Step(v.Paper), v.Paper.Id, Step(v.Out), v.Out.Id, v.InkLeft > 0 || !v.Ink.IsEmpty, v.InkLeft > 0 ? v.InkHue : v.Ink.Hue, !v.Extra.IsEmpty);
    }
}

/// <summary>
/// Ein Bild oder Blatt, das an einem Gerät oder an der Wand zu sehen ist: Mitte und Größe in Pixeln über das ganze Gerät in Richtung 0, liegend (Gesicht nach
/// oben) oder hängend (Gesicht nach vorn), <paramref name="Show"/> von 0 (leeres Blatt) bis 1.
/// </summary>
public readonly record struct StudioSheet(float X, float Y, float Z, float Wide, float High, bool Lies, ItemStack Item, float Show = 1, float Turn = 0);

/// <summary>
/// Kamera auf dem Stativ, Dunkelkammertisch, Spindel- und Schnellpresse, Rahmen und Blätter. Gebaut wird über das ganze Gerät: X nach rechts (16 je Feld), Y nach
/// oben, +Z nach vorn zum Betrachter; das Objektiv der Kamera zeigt nach −Z, weg von dem, der sie hinstellt.
/// </summary>
public static partial class Models
{
    private static int SaInk(byte hue) => WoolTiles.Of(WoolStuff.Felt, hue == 0 ? (byte)((int)Dye.Black + 1) : hue);
    private static int Sa(int index) => StudioArt.Tile(index);

    /// <summary>Wo das Auge der Plattenkamera sitzt (Pixel über das ganze Gerät).</summary>
    public const float PlateLensX = 8, PlateLensY = 25, PlateLensZ = 0.6f;

    // ---------------- Plattenkamera ----------------

    private static List<ModelBox> PlateCameraFixed()
    {
        int oak = WoOak, dark = WoDark, brass = WoBrass, hide = Sa(StudioArt.Bellows);
        var l = new List<ModelBox>();
        foreach (var (x, z) in ((float, float)[])[(2.2f, 13.4f), (13.8f, 13.4f), (8, 1)]) // drei Beine, unten schlanker, mit Spitze
        {
            var (hip, knee, foot) = (new Vector3(8 + (x - 8) * 0.16f, 18.6f, 8 + (z - 8) * 0.16f), new Vector3(8 + (x - 8) * 0.56f, 9.6f, 8 + (z - 8) * 0.56f), new Vector3(x, 0.5f, z));
            WRod(l, hip, knee, 1.25f, oak);
            WRod(l, knee + new Vector3(0, 0.8f, 0), foot, 0.85f, oak);
            WRod(l, knee + new Vector3(0, 0.9f, 0), knee - new Vector3(0, 0.1f, 0), 1.6f, brass);
            WRod(l, foot, foot with { Y = 0 }, 0.5f, WoIron);
        }
        SteamRound(l, 1, 18, 19.4f, 8, 8, 1.9f, brass);
        SteamRound(l, 1, 19.4f, 20, 8, 8, 2.6f, dark);
        l.Add(Wb(4.2f, 20, 2.6f, 11.8f, 20.9f, 13.4f, oak)); // Laufboden
        l.Add(Wb(4.2f, 20.9f, 2.6f, 4.9f, 21.3f, 13.4f, brass));
        l.Add(Wb(11.1f, 20.9f, 2.6f, 11.8f, 21.3f, 13.4f, brass));
        // hinterer Rahmen mit der Mattscheibe
        l.Add(Wb(3.6f, 20.9f, 10.4f, 4.8f, 29.4f, 12.6f, oak));
        l.Add(Wb(11.2f, 20.9f, 10.4f, 12.4f, 29.4f, 12.6f, oak));
        l.Add(Wb(4.8f, 20.9f, 10.4f, 11.2f, 21.9f, 12.6f, oak));
        l.Add(Wb(4.8f, 28.4f, 10.4f, 11.2f, 29.4f, 12.6f, oak));
        l.Add(new(4.8f, 21.9f, 11.6f, 11.2f, 28.4f, 12.1f, Ck(Clutter.TileGlobe)));
        // Balgen: Falten, nach vorn enger
        for (int k = 0; k < 9; k++)
        {
            float t = k / 8f, half = 3.5f - t * 1.15f + (k % 2 == 0 ? 0.28f : 0), z1 = 11.2f - k * 0.72f;
            l.Add(new(8 - half, 25.1f - half, z1 - 0.72f, 8 + half, 25.1f + half, z1, hide, Du: k * 0.13f));
        }
        // vorderer Rahmen und Objektiv
        l.Add(Wb(4.6f, 20.9f, 3.6f, 11.4f, 28.6f, 4.8f, oak));
        l.Add(Wb(5.4f, 21.9f, 3.35f, 10.6f, 27.9f, 3.6f, dark));
        LensRing(l, 0.9f, 3.5f, 1.75f, brass);
        LensRing(l, 0.5f, 1.4f, 2.15f, brass);
        LensRing(l, 0.38f, 0.9f, 1.65f, dark);
        LensRing(l, 0.25f, 0.8f, 1.35f, Sa(StudioArt.Lens));
        SteamRound(l, 0, 3, 4.4f, 21.9f, 7, 0.75f, brass); // Triebknopf
        SteamRound(l, 0, 11.6f, 13, 21.9f, 7, 0.75f, brass);
        // schwarzes Tuch, hinten aufgeschlagen
        int cloth = SaInk(0);
        l.Add(new(3.2f, 29.4f, 7.6f, 12.8f, 29.9f, 13.3f, cloth));
        l.Add(Wt(new(3, 24.6f, 8, 3.5f, 29.8f, 13.2f, cloth, Du: 0.3f), rz: -5));
        l.Add(Wt(new(12.5f, 24, 8, 13, 29.8f, 13.2f, cloth, Du: 0.1f), rz: 5));
        l.Add(Wt(new(4, 29.5f, 12.8f, 12, 30.4f, 14.4f, cloth, Du: 0.6f), rx: 14));
        return l;
    }

    /// <summary>Achteckige Scheibe um die Achse des Objektivs; <paramref name="r"/> reicht bis zur Mitte einer Seite.</summary>
    private static void LensRing(List<ModelBox> l, float z0, float z1, float r, int tile)
    {
        float s = r * 0.4142f;
        foreach (var (w, h, turn) in ((float, float, float)[])[(r, s, 0), (s, r, 0), (r, s, 45), (r, s, -45)])
            l.Add(new(8 - w, 25 - h, z0, 8 + w, 25 + h, z1, tile, RotZ: turn, Ox: 8, Oy: 25, Oz: z0));
    }

    /// <summary>Die Kassette hinter der Mattscheibe.</summary>
    private static List<ModelBox> PlateHolder() =>
    [
        Wb(4.5f, 21.7f, 12.6f, 11.5f, 28.8f, 13.3f, WoDark),
        new(5.2f, 22.4f, 13.3f, 10.8f, 28.1f, 13.45f, Sa(StudioArt.Body)),
        Wb(5.6f, 28.8f, 12.75f, 10.4f, 29.6f, 13.15f, WoBrass),
        new(7.3f, 29.6f, 12.7f, 8.7f, 30.4f, 13.2f, BlockRegistry.TileSteamLeather),
    ];

    // ---------------- Dunkelkammertisch ----------------

    private const float TrayY = 9.5f;

    private static void Tray(List<ModelBox> l, float x0, float x1, int water)
    {
        int tin = Sa(StudioArt.Enamel);
        l.Add(new(x0, 9, 4.6f, x1, 9.4f, 13.4f, tin));
        l.Add(new(x0, 9.4f, 4.6f, x0 + 0.5f, 10.7f, 13.4f, tin));
        l.Add(new(x1 - 0.5f, 9.4f, 4.6f, x1, 10.7f, 13.4f, tin));
        l.Add(new(x0 + 0.5f, 9.4f, 4.6f, x1 - 0.5f, 10.7f, 5.1f, tin));
        l.Add(new(x0 + 0.5f, 9.4f, 12.9f, x1 - 0.5f, 10.7f, 13.4f, tin));
        if (water >= 0) l.Add(new(x0 + 0.5f, 9.4f, 5.1f, x1 - 0.5f, 9.75f, 12.9f, water));
    }

    private static List<ModelBox> DarkTableFixed()
    {
        int oak = WoOak, dark = WoDark, iron = WoIron, brass = WoBrass, glass = Ck(Clutter.TileGlass), label = Ck(Clutter.TilePaper);
        var l = new List<ModelBox>
        {
            Wb(0.4f, 8, 1.4f, 31.6f, 9, 14.8f, oak),
            Wb(1.4f, 6.6f, 2.4f, 30.6f, 8, 3.4f, dark),
            Wb(1.4f, 6.6f, 12.8f, 30.6f, 8, 13.8f, dark),
            Wb(2, 2.2f, 3, 30, 2.8f, 13.2f, dark), // Ablage
        };
        foreach (float x in (float[])[1.2f, 29.2f])
            foreach (float z in (float[])[2.2f, 12.2f]) l.Add(Wb(x, 0, z, x + 1.6f, 8, z + 1.6f, oak));
        // Flaschen auf der Ablage
        foreach (var (x, z, r, h) in ((float, float, float, float)[])[(5, 6, 1, 2.3f), (7.8f, 5, 1.2f, 2.7f), (10.8f, 6.4f, 0.9f, 2.1f), (22, 5.4f, 1.1f, 2.5f), (25, 6.6f, 1, 2.2f)])
        {
            SteamRound(l, 1, 2.8f, 2.8f + h, x, z, r, glass);
            SteamRound(l, 1, 2.8f + h, 3.5f + h, x, z, r * 0.45f, dark);
            l.Add(new(x - r * 0.7f, 3.2f, z + r * 0.9f, x + r * 0.7f, 2.6f + h * 0.8f, z + r * 1.02f, label));
        }
        // Leine zwischen zwei Pfosten
        l.Add(Wb(0.6f, 9, 1.8f, 1.5f, 16, 2.7f, oak));
        l.Add(Wb(21.4f, 9, 1.8f, 22.3f, 16, 2.7f, oak));
        WRod(l, new(1, 15.5f, 2.9f), new(21.9f, 15.5f, 2.9f), 0.22f, Ck(Clutter.TileRope));
        // Vergrößerer: Säule, Lampenhaus, Linse
        l.Add(Wb(23.2f, 9, 3.6f, 30.8f, 9.7f, 13.6f, Ck(Clutter.TilePale)));
        SteamRound(l, 1, 9.7f, 16, 27, 4.8f, 0.55f, iron);
        l.Add(new(25, 12.9f, 4.4f, 29, 15.9f, 10.6f, Sa(StudioArt.Body)));
        l.Add(new(25.4f, 15.9f, 6.4f, 28.6f, 16.5f, 9.8f, iron));
        SteamRound(l, 1, 11.9f, 12.9f, 27, 8.4f, 1.1f, brass);
        l.Add(new(24.4f, 9.7f, 5, 29.6f, 9.9f, 12.6f, Sa(StudioArt.Paper)));
        // rote Lampe
        SteamRound(l, 1, 9, 9.7f, 19.4f, 3.2f, 1.3f, iron);
        SteamRound(l, 1, 9.7f, 12.1f, 19.4f, 3.2f, 1.05f, Sa(StudioArt.RedGlass));
        SteamRound(l, 1, 12.1f, 12.9f, 19.4f, 3.2f, 1.25f, iron);
        return l;
    }

    private static List<StudioPiece> DarkTablePieces(StudioLook look)
    {
        int water = Sa(StudioArt.Bath);
        var l = new List<ModelBox>();
        Tray(l, 2, 11.4f, look.Inked ? water : -1);
        Tray(l, 12.4f, 21.8f, look.Extra ? water : -1);
        if (look.Out > 0) // Klammern an der Leine, je Blatt zwei
            for (int k = 0; k < System.Math.Min(4, look.Out); k++)
                foreach (float x in (float[])[2.6f, 5.2f]) l.Add(Wb(x + k * 4.9f, 14.6f, 2.7f, x + 0.5f + k * 4.9f, 15.8f, 3.3f, WoPale));
        if (look.Paper > 0) l.Add(new(23.6f, 2.8f, 8.6f, 29.4f, 2.8f + look.Paper * 0.4f, 12.4f, Sa(StudioArt.Paper)));
        return [new(StudioMove.Still, 0, 0, 0, l)];
    }

    // ---------------- Spindelpresse ----------------

    private static List<ModelBox> ScrewPressFixed()
    {
        int oak = WoOak, dark = WoDark, iron = WoIron, brass = WoBrass;
        var l = new List<ModelBox>();
        foreach (float x in (float[])[0.6f, 12.8f])
        {
            l.Add(Wb(x, 0, 1.4f, x + 2.6f, 1.8f, 13.6f, dark)); // Fuß
            l.Add(Wb(x + 0.1f, 1.8f, 4.4f, x + 2.5f, 30.2f, 8.4f, oak)); // Ständer
            l.Add(Wb(x - 0.2f, 29.4f, 4, x + 2.8f, 31, 8.8f, dark));
            WRod(l, new(x + 1.3f, 1.6f, 12.8f), new(x + 1.3f, 8.6f, 8), 1, dark); // Strebe
            l.Add(new(x + 0.4f, 23.1f, 8.4f, x + 2.2f, 24.9f, 8.75f, iron));
        }
        l.Add(Wb(3.1f, 22, 4.6f, 12.9f, 26, 8.2f, oak)); // Balken mit der Mutter
        l.Add(Wb(3.1f, 29.6f, 4.9f, 12.9f, 30.8f, 7.9f, dark));
        SteamRound(l, 1, 21.5f, 22, 8, 6.4f, 2, iron);
        SteamRound(l, 1, 26, 26.4f, 8, 6.4f, 1.9f, brass);
        // Schienen und Querholz für den Karren
        l.Add(Wb(4, 8, 0.6f, 5.2f, 9.2f, 16, oak));
        l.Add(Wb(10.8f, 8, 0.6f, 12, 9.2f, 16, oak));
        l.Add(Wb(3.1f, 6.6f, 5, 12.9f, 8, 7.8f, dark));
        l.Add(Wb(4.2f, 0, 14, 5.2f, 8, 15, oak));
        l.Add(Wb(10.8f, 0, 14, 11.8f, 8, 15, oak));
        l.Add(Wb(5.2f, 2.4f, 14.1f, 10.8f, 3.2f, 14.9f, dark));
        // Ablage links für Farbe, rechts für Gedrucktes
        l.Add(Wb(13, 12, 9, 16, 12.5f, 15.4f, WoPale));
        WRod(l, new(14.2f, 12, 14), new(14.2f, 8.6f, 8.4f), 0.5f, iron);
        return l;
    }

    private static List<StudioPiece> ScrewPressPieces(StudioLook look)
    {
        int oak = WoOak, iron = WoIron, brass = WoBrass, ink = look.Inked ? SaInk(look.Hue) : Ck(Clutter.TilePale);
        var bed = new List<ModelBox>
        {
            Wb(3.6f, 9.2f, -5.6f, 12.4f, 10, 5.6f, oak), // der Karren, Mitte bei Z 0
            new(4, 10, -5.2f, 12, 10.5f, 5.2f, Ck(Clutter.TileStone)),
        };
        if (look.Work != 0)
        {
            int face = StudioWorks.IsText(look.Work) ? Sa(StudioArt.Letters) : look.Work == StudioIds.Woodcut ? Sa(StudioArt.Cut) : Sa(StudioArt.Plate);
            bed.Add(new(4.5f, 10.5f, -4.6f, 11.5f, 11.4f, 4.6f, iron, TopTile: face, Zoom: 2)); // die Form im eisernen Rahmen
            bed.Add(new(4.2f, 10.5f, -4.9f, 11.8f, 11.2f, -4.6f, iron));
            bed.Add(new(4.2f, 10.5f, 4.6f, 11.8f, 11.2f, 4.9f, iron));
        }
        var platen = new List<ModelBox> { Wb(3.9f, 0, -3.6f, 12.1f, 1.2f, 3.6f, oak), new(4.6f, 1.2f, -1.4f, 11.4f, 1.8f, 1.4f, iron) };
        foreach (float x in (float[])[4.4f, 11.1f]) platen.Add(new(x, 1.2f, -0.25f, x + 0.5f, 7, 0.25f, iron)); // Zugstangen
        var screw = new List<ModelBox>();
        SteamRound(screw, 1, 0, 11.6f, 0, 0, 1.05f, iron);
        for (int k = 0; k < 8; k++) screw.Add(new(-1.15f, 1.6f + k * 1.15f, -1.15f, 1.15f, 2 + k * 1.15f, 1.15f, brass, RotY: k * 24));
        screw.Add(new(-7.4f, 2.1f, -0.4f, 7.4f, 2.9f, 0.4f, iron)); // Bengel
        foreach (float x in (float[])[-7.9f, 6.3f]) screw.Add(Wb(x, 1.95f, -0.55f, x + 1.6f, 3.05f, 0.55f, oak));
        var roller = new List<ModelBox>();
        SteamRound(roller, 0, 4.6f, 11.4f, 0, 0, 1, ink);
        SteamRound(roller, 0, 3.4f, 4.6f, 0, 0, 0.35f, oak);
        SteamRound(roller, 0, 11.4f, 12.6f, 0, 0, 0.35f, oak);
        var still = new List<ModelBox>();
        // Farbstein mit Topf und die Stapel
        if (look.Inked) SteamRound(still, 1, 12.5f, 14, 14.5f, 10.4f, 0.9f, WoBrass, -1, SaInk(look.Hue));
        if (look.Paper > 0) still.Add(new(5.3f, 3.2f, 9.4f, 10.7f, 3.2f + look.Paper * 0.55f, 13.9f, look.PaperItem == StudioIds.PosterPaper ? Sa(StudioArt.Paper) : WritingTile(WritingIds.IsBook(look.PaperItem) ? WritingArt.Cover(look.PaperItem) : WritingArt.Parchment)));
        if (look.Out > 0) still.Add(new(13.2f, 12.5f, 11.4f, 15.8f, 12.5f + look.Out * 0.45f, 15.2f, WritingIds.IsBook(look.OutItem) ? WritingTile(WritingArt.Cover(look.OutItem)) : Sa(StudioArt.Paper)));
        return
        [
            new(StudioMove.Still, 0, 0, 0, still),
            new(StudioMove.Bed, 0, 0, 6.4f, bed),
            new(StudioMove.Platen, 0, 14.4f, 6.4f, platen),
            new(StudioMove.Screw, 8, 15.8f, 6.4f, screw),
            new(StudioMove.Roller, 0, 12.5f, 13, roller),
        ];
    }

    // ---------------- Schnellpresse ----------------

    private static List<ModelBox> RapidPressFixed()
    {
        int cast = WoCast, iron = WoIron, brass = WoBrass, pale = WoPale;
        var l = new List<ModelBox>();
        foreach (float z in (float[])[0.8f, 13.6f]) // zwei gusseiserne Gestelle, vorn und hinten, mit Durchblick
        {
            float y = z + 1.6f;
            l.Add(new(1, 0, z, 31, 1.6f, y, cast));
            l.Add(new(1.4f, 1.6f, z, 4, 10.2f, y, cast));
            l.Add(new(28, 1.6f, z, 30.6f, 10.2f, y, cast));
            l.Add(new(0.8f, 10.2f, z, 31.2f, 11.4f, y, cast));
            l.Add(new(13.6f, 11.4f, z, 18.4f, 27, y, cast)); // Bock für Zylinder und Farbwerk
            l.Add(new(11.6f, 25.4f, z, 20.4f, 27, y, cast));
            WRod(l, new(6.8f, 10.8f, z + 0.8f), new(14.4f, 17, z + 0.8f), 1.3f, cast);
            WRod(l, new(25.2f, 10.8f, z + 0.8f), new(17.6f, 17, z + 0.8f), 1.3f, cast);
            SteamRound(l, 2, z == 0.8f ? 0.3f : 13.3f, z == 0.8f ? 2.7f : 15.7f, 16, 18.6f, 1.5f, brass);
        }
        l.Add(new(4, 2, 2.4f, 6, 3.4f, 13.6f, iron));
        l.Add(new(26, 2, 2.4f, 28, 3.4f, 13.6f, iron));
        l.Add(new(2, 10.4f, 3, 30, 10.9f, 4, iron)); // Laufschienen
        l.Add(new(2, 10.4f, 12, 30, 10.9f, 13, iron));
        // Farbkasten oben
        l.Add(new(12.6f, 27, 2.4f, 19.4f, 27.6f, 13.6f, iron));
        l.Add(new(12.6f, 27.6f, 2.4f, 13.2f, 30, 13.6f, cast));
        l.Add(new(18.8f, 27.6f, 2.4f, 19.4f, 30, 13.6f, cast));
        l.Add(new(13.2f, 27.6f, 2.4f, 18.8f, 30, 3, cast));
        l.Add(new(13.2f, 27.6f, 13, 18.8f, 30, 13.6f, cast));
        // Anlegetisch rechts, schräg; Auslage links
        l.Add(Wt(Wb(20.6f, 21.9f, 2.6f, 31, 22.6f, 13.4f, pale), rz: 10));
        WRod(l, new(29.4f, 22.4f, 3.4f), new(29.4f, 11, 1.8f), 0.6f, iron);
        WRod(l, new(29.4f, 22.4f, 12.6f), new(29.4f, 11, 14.2f), 0.6f, iron);
        l.Add(Wb(0.6f, 16.4f, 2.6f, 9, 17, 13.4f, pale));
        WRod(l, new(1.6f, 16.4f, 3.4f), new(1.6f, 11, 1.8f), 0.6f, iron);
        WRod(l, new(1.6f, 16.4f, 12.6f), new(1.6f, 11, 14.2f), 0.6f, iron);
        return l;
    }

    private static List<StudioPiece> RapidPressPieces(StudioLook look)
    {
        int iron = WoIron, brass = WoBrass, cast = WoCast, ink = look.Inked ? SaInk(look.Hue) : Ck(Clutter.TilePale);
        var shaft = new List<ModelBox>();
        SteamRound(shaft, 0, -16, 16, 0, 0, 1.1f, iron);
        SteamRound(shaft, 0, -7.4f, -5.8f, 0, 0, 2.6f, brass);
        for (int k = 0; k < 8; k++) shaft.Add(new(-7.3f, 2.3f, -0.45f, -5.9f, 3.2f, 0.45f, brass, RotX: k * 45));
        var cylinder = new List<ModelBox>();
        SteamRound(cylinder, 2, -5.4f, 5.4f, 0, 0, 5.4f, iron);
        cylinder.Add(new(-1.2f, 5, -5.2f, 1.2f, 5.55f, 5.2f, brass)); // Greiferleiste: daran sieht man ihn drehen
        cylinder.Add(new(-5.55f, -0.7f, -5.2f, -5, 0.7f, 5.2f, cast));
        foreach (float z in (float[])[6.9f]) // Zahnkranz vorn
        {
            SteamRound(cylinder, 2, z, z + 1, 0, 0, 4.6f, cast);
            for (int k = 0; k < 16; k++) cylinder.Add(new(-0.45f, 4.3f, z + 0.1f, 0.45f, 5.3f, z + 0.9f, cast, RotZ: k * 22.5f));
        }
        var bed = new List<ModelBox> { new(-8, 0, -5, 8, 1, 5, iron) };
        if (look.Work != 0)
            bed.Add(new(-6.4f, 1, -4.4f, 6.4f, 1.55f, 4.4f, iron, TopTile: StudioWorks.IsText(look.Work) ? Sa(StudioArt.Letters) : look.Work == StudioIds.Woodcut ? Sa(StudioArt.Cut) : Sa(StudioArt.Plate), Zoom: 2));
        var drums = new List<StudioPiece>();
        foreach (var (x, y) in ((float, float)[])[(14.7f, 25.1f), (17.3f, 25.1f)])
        {
            var drum = new List<ModelBox>();
            SteamRound(drum, 2, -5.3f, 5.3f, 0, 0, 1.15f, ink);
            SteamRound(drum, 2, -6, 6, 0, 0, 0.4f, iron);
            drums.Add(new(StudioMove.Drum, x, y, 8, drum));
        }
        var still = new List<ModelBox>();
        if (look.Inked) still.Add(new(13.2f, 27.6f, 3, 18.8f, 29.2f, 13, SaInk(look.Hue)));
        int paper = look.PaperItem == StudioIds.PosterPaper ? Sa(StudioArt.Paper) : WritingTile(WritingIds.IsBook(look.PaperItem) ? WritingArt.Cover(look.PaperItem) : WritingArt.Parchment);
        if (look.Paper > 0) still.Add(new(22.2f, 22.6f, 3.6f, 30, 22.6f + look.Paper * 0.5f, 12.4f, paper, RotZ: 10, Ox: 25.8f, Oy: 22.25f, Oz: 8));
        if (look.Out > 0) still.Add(new(1.4f, 17, 3.8f, 8.2f, 17 + look.Out * 0.5f, 12.2f, WritingIds.IsBook(look.OutItem) ? WritingTile(WritingArt.Cover(look.OutItem)) : Sa(StudioArt.Paper)));
        return
        [
            new(StudioMove.Still, 0, 0, 0, still),
            new(StudioMove.Shaft, 16, 8, 8, shaft),
            new(StudioMove.Cylinder, 16, 18.6f, 8, cylinder),
            new(StudioMove.FlatBed, 16, 10.9f, 8, bed),
            .. drums,
        ];
    }

    // ---------------- Bewegung ----------------

    private static float Ramp(float p, float from, float to) => System.Math.Clamp((p - from) / (to - from), 0, 1) is var t ? t * t * (3 - 2 * t) : 0;

    /// <summary>
    /// Wo ein Teil gerade steht: Verschiebung (Pixel), Achse (0 X, 1 Y, 2 Z) und Winkel (Grad). <paramref name="p"/> ist, wie weit der Druck ist (0 bis 1),
    /// <paramref name="turns"/>, wie oft sich die Welle seit dem Einschalten gedreht hat.
    /// An der Spindelpresse: einfärben, Karren hinein, zudrehen, lösen, Karren heraus, Blatt abheben.
    /// </summary>
    public static (Vector3 Way, int Axis, float Angle) StudioPose(StudioMove move, float p, double turns)
    {
        static float Spin(double t) => (float)(t % 1 * 360);
        float inside = Ramp(p, 0.3f, 0.42f) - Ramp(p, 0.72f, 0.84f), down = Ramp(p, 0.42f, 0.54f) - Ramp(p, 0.6f, 0.72f);
        switch (move)
        {
            case StudioMove.Bed: return (new(0, 0, (1 - inside) * 6), 0, 0);
            case StudioMove.Platen: return (new(0, -down * 2.95f, 0), 0, 0);
            case StudioMove.Screw: return (new(0, -down * 2.95f, 0), 1, 20 - down * 150);
            case StudioMove.Roller: // zweimal über die Form, sonst ruht die Walze vorn am Karren
            {
                float roll = p < 0.28f ? MathF.Sin(p / 0.28f * MathF.PI * 2) * -3.4f : 0;
                return (new(0, 0, roll - inside * 0), 0, roll * 40);
            }
            case StudioMove.Shaft: return (default, 0, Spin(turns));
            case StudioMove.Cylinder: return (default, 2, -Spin(turns * 0.5));
            case StudioMove.Drum: return (default, 2, Spin(turns * 2.2));
            case StudioMove.FlatBed: return (new(MathF.Sin((float)(turns * 0.5 % 1 * MathF.Tau)) * 6.4f, 0, 0), 0, 0);
            default: return (default, 0, 0);
        }
    }

    // ---------------- Blätter und Bilder daran ----------------

    /// <summary>Was an einem Gerät als Bild oder Blatt zu sehen ist; gezeichnet wird es vom Spiel, denn jedes sieht anders aus.</summary>
    public static IEnumerable<StudioSheet> StudioSheets(StudioPart part, StudioView v)
    {
        float p = v.Percent / 100f;
        switch (part)
        {
            case StudioPart.DarkTable:
            {
                // das Werkstück schwimmt im Bad: beim Entwickeln kommt das Negativ langsam, beim Vergrößern der Abzug; das Negativ liegt dann im Vergrößerer
                if (v.Work.Id == StudioIds.Exposed)
                    yield return new(p < 0.6f ? 6.7f : 17.1f, TrayY + 0.4f, 9, 7.6f, 5.1f, true, new ItemStack(StudioIds.Negative, 1, 0, v.Work.Extra), Ramp(p, 0.05f, 0.75f));
                else if (v.Work.Id == StudioIds.Negative)
                {
                    yield return new(27, 9.95f, 8.6f, 4.8f, 3.2f, true, v.Work, v.Paper.IsEmpty ? 1 : 0.55f);
                    if (p > 0.02f) yield return new(p < 0.6f ? 6.7f : 17.1f, TrayY + 0.4f, 9, 7.6f, 5.1f, true, new ItemStack(StudioIds.Photo, 1, 0, v.Work.Extra), Ramp(p, 0.08f, 0.7f));
                }
                int hang = v.Out.IsEmpty ? 0 : System.Math.Min(4, v.Out.Count);
                for (int k = 0; k < hang; k++) yield return new(4.15f + k * 4.9f, 13.1f, 3.05f + k % 2 * 0.1f, 4.5f, 3, false, v.Out);
                break;
            }
            case StudioPart.ScrewPress:
                if (p > 0.84f && !v.Work.IsEmpty && StudioWorks.Printed(v.Work.Id, v.Paper.Id) is { } fresh && !WritingIds.IsBook(fresh)) // das frische Blatt wird abgehoben
                    yield return new(8, 11.6f + Ramp(p, 0.84f, 1) * 4, 12.6f, 7, 4.7f, true, new ItemStack(fresh, 1, 0, v.Work.Extra) { Hue = v.InkHue });
                if (!v.Out.IsEmpty && !WritingIds.IsBook(v.Out.Id)) yield return new(14.5f, 12.55f + StudioLook.Of(v).Out * 0.45f, 13.3f, 3.6f, 2.4f, true, v.Out, 1, 90);
                break;
            case StudioPart.RapidPress:
                if (!v.Out.IsEmpty && !WritingIds.IsBook(v.Out.Id)) yield return new(4.8f, 17.06f + StudioLook.Of(v).Out * 0.5f, 8, 6.6f, 4.4f, true, v.Out);
                if (v.Runs && p > 0.35f && StudioWorks.Printed(v.Work.Id, v.Paper.Id) is { } run && !WritingIds.IsBook(run))
                    yield return new(13 - Ramp(p, 0.35f, 1) * 8, 20.5f - Ramp(p, 0.5f, 1) * 1.2f, 8, 6.6f, 4.4f, true, new ItemStack(run, 1, 0, v.Work.Extra) { Hue = v.InkHue });
                break;
        }
    }

    // ---------------- Rahmen und Blätter an der Wand ----------------

    /// <summary>Ein Rahmen mit Passepartout, oder ein angeheftetes Blatt mit Nägeln; das Bild darin zeichnet das Spiel.</summary>
    private static List<ModelBox> WallPiece(ushort id)
    {
        var s = StudioIds.ShapeOf(id);
        var l = new List<ModelBox>();
        int paper = Sa(StudioArt.Paper);
        if (StudioIds.IsSheet(id))
        {
            l.Add(new(s.X0, s.Y0, 0.05f, s.X1, s.Y1, 0.22f, paper));
            foreach (float x in (float[])[s.X0 + 0.7f, s.X1 - 1.1f])
                foreach (float y in s.High > 1 ? (float[])[s.Y0 + 0.7f, s.Y1 - 1.1f] : [s.Y1 - 1.1f]) l.Add(new(x, y, 0.2f, x + 0.4f, y + 0.4f, 0.75f, WoIron));
            return l;
        }
        int style = StudioIds.FrameStyle(id), size = StudioIds.FrameSize(id);
        float w = (style == 2 ? 0.55f : 1.1f) * (size == 0 ? 1 : 1.35f), deep = style == 2 ? 0.9f : 1.3f;
        int rim = style switch { 0 => WoOak, 1 => Ck(Clutter.TileGold), _ => WoIron }, lip = style switch { 0 => WoDark, 1 => WoDark, _ => WoIron };
        l.Add(Wb(s.X0, s.Y1 - w, 0, s.X1, s.Y1, deep, rim));
        l.Add(Wb(s.X0, s.Y0, 0, s.X1, s.Y0 + w, deep, rim));
        l.Add(Wb(s.X0, s.Y0 + w, 0, s.X0 + w, s.Y1 - w, deep - 0.05f, rim));
        l.Add(Wb(s.X1 - w, s.Y0 + w, 0, s.X1, s.Y1 - w, deep - 0.05f, rim));
        if (style != 2)
        {
            float a = w, b = w + 0.35f; // eine Stufe nach innen
            l.Add(Wb(s.X0 + a, s.Y1 - b, 0, s.X1 - a, s.Y1 - a, deep * 0.7f, lip));
            l.Add(Wb(s.X0 + a, s.Y0 + a, 0, s.X1 - a, s.Y0 + b, deep * 0.7f, lip));
            l.Add(Wb(s.X0 + a, s.Y0 + b, 0, s.X0 + b, s.Y1 - b, deep * 0.66f, lip));
            l.Add(Wb(s.X1 - b, s.Y0 + b, 0, s.X1 - a, s.Y1 - b, deep * 0.66f, lip));
        }
        if (style == 1) // Eckstücke am Goldrahmen
            foreach (float x in (float[])[s.X0 - 0.2f, s.X1 - w - 0.3f])
                foreach (float y in (float[])[s.Y0 - 0.2f, s.Y1 - w - 0.3f]) l.Add(new(x, y, 0, x + w + 0.5f, y + w + 0.5f, deep + 0.25f, rim));
        l.Add(new(s.X0 + w, s.Y0 + w, 0.05f, s.X1 - w, s.Y1 - w, 0.3f, paper));
        return l;
    }

    /// <summary>Wo in diesem Wandstück das Bild liegt: Mitte, Breite und Höhe (Pixel über das ganze Stück) und der Abstand von der Wand.</summary>
    public static (float X, float Y, float Wide, float High, float Z) WallWindow(ushort id, ushort item)
    {
        var s = StudioIds.ShapeOf(id);
        float x = (s.X0 + s.X1) / 2, y = (s.Y0 + s.Y1) / 2, wide = s.X1 - s.X0, high = s.Y1 - s.Y0;
        if (StudioIds.IsSheet(id)) return (x, y, wide, high, 0.26f);
        float w = (StudioIds.FrameStyle(id) == 2 ? 0.75f : 1.7f) * (StudioIds.FrameSize(id) == 0 ? 1 : 1.35f) * 2 + (StudioIds.FrameSize(id) == 0 ? 0.3f : 1.2f);
        (wide, high) = (wide - w, high - w);
        float ratio = item == StudioIds.Leaflet ? 0.75f : 1.5f;
        return wide / high > ratio ? (x, y, high * ratio, high, 0.36f) : (x, y, wide, wide / ratio, 0.36f);
    }

    // ---------------- Ausgabe ----------------

    private static List<ModelBox> StudioFixed(StudioPart part) => part switch
    {
        StudioPart.PlateCamera => PlateCameraFixed(),
        StudioPart.DarkTable => DarkTableFixed(),
        StudioPart.ScrewPress => ScrewPressFixed(),
        _ => RapidPressFixed(),
    };

    /// <summary>Alles, was sich bewegt oder vom Inhalt abhängt, über das ganze Gerät in Richtung 0. Das Spiel dreht es mit dem Gerät.</summary>
    public static IReadOnlyList<StudioPiece> StudioPieces(StudioPart part, StudioLook look) =>
        [.. (part switch
        {
            StudioPart.PlateCamera => look.Work == 0 ? [] : [new(StudioMove.Still, 0, 0, 0, PlateHolder())],
            StudioPart.DarkTable => DarkTablePieces(look),
            StudioPart.ScrewPress => ScrewPressPieces(look),
            _ => (List<StudioPiece>)RapidPressPieces(look),
        }).Where(q => q.Boxes.Count > 0).Select(q => q with { Boxes = SeparateThin(q.Boxes) })];

    private static readonly Dictionary<ushort, List<ModelBox>[]> StudioCells = [];

    /// <summary>Das Feste auf die Felder verteilt, wie beim Webstuhl: gerade Kästen werden geschnitten, schräge gehören dem Feld ihrer Mitte.</summary>
    private static List<ModelBox>[] CutToCells(IReadOnlyList<ModelBox> boxes, int wide, int high)
    {
        var cells = new List<ModelBox>[wide * high];
        for (int k = 0; k < cells.Length; k++) cells[k] = [];
        foreach (var b in SeparateThin(boxes))
        {
            if (b.RotX != 0 || b.RotY != 0 || b.RotZ != 0)
            {
                var mid = Rotate(b with { Ox = 0, Oy = 0, Oz = 0 }, (b.X0 + b.X1) / 2 - b.Ox, (b.Y0 + b.Y1) / 2 - b.Oy, (b.Z0 + b.Z1) / 2 - b.Oz, false);
                int col = System.Math.Clamp((int)((mid.X + b.Ox) / 16), 0, wide - 1), row = System.Math.Clamp((int)((mid.Y + b.Oy) / 16), 0, high - 1);
                cells[row * wide + col].Add(Moved(b, -16 * col, -16 * row, 0));
                continue;
            }
            for (int row = 0; row < high; row++)
                for (int col = 0; col < wide; col++)
                {
                    float left = col == 0 ? -99 : col * 16, right = col == wide - 1 ? 999 : col * 16 + 16, low = row == 0 ? -99 : row * 16, top = row == high - 1 ? 999 : row * 16 + 16;
                    float x0 = MathF.Max(b.X0, left), x1 = MathF.Min(b.X1, right), y0 = MathF.Max(b.Y0, low), y1 = MathF.Min(b.Y1, top);
                    if (x1 <= x0 || y1 <= y0) continue;
                    int hide = b.Hide | (y1 < b.Y1 ? 1 : 0) | (y0 > b.Y0 ? 2 : 0) | (x0 > b.X0 ? 16 : 0) | (x1 < b.X1 ? 32 : 0);
                    cells[row * wide + col].Add(Moved(b with { X0 = x0, X1 = x1, Y0 = y0, Y1 = y1, Hide = hide }, -16 * col, -16 * row, 0));
                }
        }
        return cells;
    }

    /// <summary>
    /// Der Körper eines Felds. Wandstücke zeichnet ihr erstes Feld ganz (sie sind flach und ragen nur entlang der Wand hinaus); die anderen Felder sind leer
    /// bis auf einen Hauch Papier, damit man sie ansehen und abbauen kann.
    /// </summary>
    public static IReadOnlyList<ModelBox>? StudioBlock(ushort id)
    {
        if (!StudioIds.Is(id)) return null;
        if (StudioIds.IsFiller(id)) return [];
        ushort form = StudioIds.IsWorks(id) ? StudioIds.Of(id).Kind.First : (ushort)(id - StudioIds.Facing(id));
        List<ModelBox>[]? cells;
        lock (StudioCells)
            if (!StudioCells.TryGetValue(form, out cells))
                StudioCells[form] = cells = StudioIds.IsWorks(id) ? CutToCells(StudioFixed(StudioIds.Of(id).Kind.Part), StudioIds.Of(id).Kind.Wide, StudioIds.Of(id).Kind.High) : [[.. SeparateThin(WallPiece(form))]];
        if (!StudioIds.IsWorks(id)) return WreckQuarter(cells[0], StudioIds.Facing(id));
        var s = StudioIds.Of(id);
        return WreckQuarter(cells[s.Row * s.Kind.Wide + s.Col], s.Facing);
    }

    /// <summary>Form in Hand, Fach und am Boden: Geräte ganz, mit allem, was sich daran bewegt, Rahmen mit einem Bild darin.</summary>
    internal static IReadOnlyList<ModelBox>? StudioBlockItem(ushort id)
    {
        if (!StudioIds.Is(id)) return null;
        if (StudioIds.IsWall(id))
        {
            if (StudioIds.IsFiller(id)) return [];
            var frame = WallPiece((ushort)(id - StudioIds.Facing(id)));
            return [.. frame.Select(b => Moved(b, 0, 0, 7.5f))];
        }
        var part = StudioIds.Of(id).Kind.Part;
        var look = part switch
        {
            StudioPart.PlateCamera => default,
            StudioPart.DarkTable => new StudioLook(0, 1, StudioIds.PhotoPaper, 0, 0, true, 0, true),
            _ => new StudioLook(StudioIds.Woodcut, 2, WritingIds.Parchment, 0, 0, true, 0, false),
        };
        var l = new List<ModelBox>(StudioFixed(part));
        foreach (var q in StudioPieces(part, look))
        {
            var (way, axis, angle) = StudioPose(q.Move, 0, 0);
            var boxes = angle == 0 ? [.. q.Boxes] : Tipped([.. q.Boxes], axis == 0 ? angle : 0, axis == 1 ? angle : 0, axis == 2 ? angle : 0, 0, 0, 0);
            l.AddRange(boxes.Select(b => Moved(b, q.X + way.X, q.Y + way.Y, q.Z + way.Z)));
        }
        return l;
    }

    // ---------------- Gegenstände (0 bis 16) ----------------

    internal static IReadOnlyList<ModelBox>? StudioItem(ushort id)
    {
        if (!StudioIds.IsItem(id)) return null;
        int paper = Sa(StudioArt.Paper), glass = Ck(Clutter.TileGlass), brass = WoBrass, dark = WoDark;
        var l = new List<ModelBox>();
        void B(float x0, float y0, float z0, float x1, float y1, float z1, int tile, int top = -1) => l.Add(new(x0, y0, z0, x1, y1, z1, tile, TopTile: top));
        void Jar(int inside, int lid, float fill) // Glas mit Deckel und Zettel
        {
            SteamRound(l, 1, 0, 0.6f, 8, 8, 3.7f, glass);
            SteamRound(l, 1, 0.6f, 0.6f + 6.4f * fill, 8, 8, 3.4f, inside);
            if (fill < 0.9f) SteamRound(l, 1, 0.6f + 6.4f * fill, 7.6f, 8, 8, 3.5f, glass);
            SteamRound(l, 1, 7.6f, 9.2f, 8, 8, 3, lid);
            B(5.7f, 2, 11.55f, 10.3f, 5.6f, 11.8f, Ck(Clutter.TilePaper));
        }
        void Flat(int face, int edge, float thick) => B(1, 0, 3.33f, 15, thick, 12.67f, edge, face);
        switch (id)
        {
            case StudioIds.SilverSalt: Jar(Sa(StudioArt.Powder), dark, 0.7f); break;
            case StudioIds.Developer:
                SteamRound(l, 1, 0, 8, 8, 8, 2.9f, BlockRegistry.TileSteamLeather); // braune Flasche
                SteamRound(l, 1, 8, 9.4f, 8, 8, 2, BlockRegistry.TileSteamLeather);
                SteamRound(l, 1, 9.4f, 11.6f, 8, 8, 1.1f, BlockRegistry.TileSteamLeather);
                SteamRound(l, 1, 11.6f, 13, 8, 8, 1.3f, dark);
                B(5.9f, 2, 10.75f, 10.1f, 6, 11, Ck(Clutter.TilePaper));
                break;
            case StudioIds.Fixer: Jar(Sa(StudioArt.Powder), WoIron, 0.95f); break;
            case StudioIds.Plate: Flat(Sa(StudioArt.Plate), Sa(StudioArt.Plate), 0.6f); break;
            case StudioIds.Exposed: // in der Kassette, lichtdicht
                B(1, 0, 3, 15, 1.3f, 13, dark);
                B(2.2f, 1.3f, 4, 13.8f, 1.6f, 12, Sa(StudioArt.Body));
                B(15, 0.3f, 6, 16, 1, 10, brass);
                break;
            case StudioIds.Negative: Flat(Sa(StudioArt.Negative), Sa(StudioArt.Plate), 0.6f); break;
            case StudioIds.PhotoPaper:
                B(1.6f, 0, 3.2f, 14.4f, 1.6f, 12.8f, dark); // schwarze Schachtel, ein Blatt schaut heraus
                B(3, 1.6f, 4.4f, 14.9f, 1.9f, 12, paper);
                B(1.6f, 1.6f, 3.2f, 8, 2.2f, 12.8f, Sa(StudioArt.Body));
                break;
            case StudioIds.Photo: Flat(Sa(StudioArt.Photo), paper, 0.3f); break;
            case StudioIds.InstantCamera:
            {
                int body = Sa(StudioArt.Body);
                B(2.5f, 1, 5, 13.5f, 8.6f, 11, body);          // Gehäuse; das Objektiv schaut nach vorn (−Z), der Sucher nach hinten
                B(2, 1, 2.6f, 14, 4, 11.4f, body);             // Schacht für das Bild
                B(3.4f, 2.2f, 2.5f, 12.6f, 2.7f, 2.7f, Ck(Clutter.TilePaper));
                B(3.4f, 8.6f, 5.6f, 12.6f, 10.4f, 10.4f, body);
                SteamRound(l, 2, 2.9f, 5, 8, 6.3f, 2.1f, WoIron);
                SteamRound(l, 2, 2.5f, 3.2f, 8, 6.3f, 1.5f, body);
                B(7, 5.3f, 2.35f, 9, 7.3f, 2.6f, glass);
                B(3.9f, 8.8f, 5.35f, 6.4f, 10, 5.6f, Ck(Clutter.TileGlow)); // Blitz
                B(9.2f, 8.9f, 5.35f, 11.6f, 9.9f, 5.6f, glass);
                B(9.2f, 8.9f, 10.4f, 11.6f, 9.9f, 10.9f, WoIron);
                B(11, 8.6f, 4.9f, 12.4f, 9.1f, 5.6f, Sa(StudioArt.RedGlass)); // Auslöser
                B(2.5f, 4.6f, 4.9f, 13.5f, 5, 5.05f, Ck(Clutter.TileGold));
                break;
            }
            case StudioIds.InstantFilm: B(2.6f, 0, 3.6f, 13.4f, 2.6f, 12.4f, Sa(StudioArt.Body), Sa(StudioArt.Film)); break;
            case StudioIds.Album:
                B(2, 0, 3, 14, 0.8f, 13, Sa(StudioArt.Album));
                B(2.6f, 0.8f, 3.4f, 13.6f, 3, 12.6f, paper);
                B(2, 3, 3, 14, 3.8f, 13, Sa(StudioArt.Album), Sa(StudioArt.Album));
                B(1.5f, 0, 3, 2.6f, 3.8f, 13, Sa(StudioArt.Album));
                foreach (float z in (float[])[5, 10.4f]) B(1.3f, 1.6f, z, 2.2f, 2.2f, z + 0.6f, Ck(Clutter.TileGold));
                break;
            case StudioIds.WoodBlock: B(1, 0, 3.33f, 15, 2.6f, 12.67f, WoPale, WoPale); break;
            case StudioIds.Woodcut: B(1, 0, 3.33f, 15, 2.6f, 12.67f, WoPale, Sa(StudioArt.Cut)); break;
            case StudioIds.PrintInk:
                SteamRound(l, 1, 0, 5.4f, 8, 8, 4.4f, WoIron);
                SteamRound(l, 1, 5.4f, 5.7f, 8, 8, 3.9f, SaInk(0));
                WRod(l, new(9, 5, 8.6f), new(13.2f, 11.6f, 10), 0.9f, WoOak); // Spachtel
                break;
            case StudioIds.Varnish: Jar(Ck(Clutter.TileBrass), dark, 0.8f); break;
            case StudioIds.Type:
                B(2, 0, 3.6f, 14, 0.8f, 12.4f, WoOak);
                B(2, 0.8f, 3.6f, 14, 2.4f, 4.2f, WoOak);
                B(2, 0.8f, 11.8f, 14, 2.4f, 12.4f, WoOak);
                B(2, 0.8f, 4.2f, 2.6f, 2.4f, 11.8f, WoOak);
                B(13.4f, 0.8f, 4.2f, 14, 2.4f, 11.8f, WoOak);
                B(2.6f, 0.8f, 4.2f, 13.4f, 1.9f, 11.8f, WoIron, Sa(StudioArt.Letters));
                break;
            case StudioIds.Print: Flat(Sa(StudioArt.Print), paper, 0.3f); break;
            case StudioIds.Leaflet: B(3.3f, 0, 2, 12.7f, 0.3f, 14, paper, Sa(StudioArt.Text)); break;
            case StudioIds.PosterPaper:
                SteamRound(l, 0, 0.6f, 15.4f, 1.9f, 8, 1.9f, paper); // gerollte Bogen, mit Band
                SteamRound(l, 0, 7, 9, 1.9f, 8, 2.05f, Ck(Clutter.TileRope));
                break;
            case StudioIds.Poster: B(0.4f, 0, 2.9f, 15.6f, 0.3f, 13.1f, paper, Sa(StudioArt.Print)); break;
            case StudioIds.TextPoster: B(2.6f, 0, 0.6f, 13.4f, 0.3f, 15.4f, paper, Sa(StudioArt.Notice)); break;
            default: Flat(Sa(StudioArt.Map), WritingTile(WritingArt.Parchment), 0.4f); break;
        }
        return l;
    }
}
