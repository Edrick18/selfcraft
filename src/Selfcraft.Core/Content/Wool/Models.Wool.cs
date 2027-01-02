using System.Numerics;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Wool;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Wie sich ein Teil bewegt: gar nicht, rundherum, hin und her gedreht, hin und her geschoben, geworfen (hin, Pause, zurück, Pause).</summary>
public enum WoolGait : byte { Still, Turn, Rock, Glide, Throw }

/// <summary>
/// Ein beweglicher Teil: Kästen um seine Achse, wo die Achse liegt (Pixel über das ganze Gerät, von unten links vorn gesehen), worum oder wohin (0 X, 1 Y, 2 Z),
/// wie weit (Grad oder Pixel), wie viele Hübe je Takt, um wie viel versetzt. <paramref name="Idle"/>: läuft auch leer mit, wenn die Welle dreht.
/// </summary>
public readonly record struct WoolMove(WoolGait Gait, float X, float Y, float Z, int Axis, float Amount, float Rate, float Shift, bool Idle, IReadOnlyList<ModelBox> Boxes)
{
    /// <summary>Stellung nach so vielen Takten: Winkel (Grad) um die Achse und Weg (Pixel) entlang der Achse.</summary>
    public (float Angle, float Way) At(double beats)
    {
        double t = beats * Rate + Shift;
        double wave = System.Math.Sin(t * System.Math.Tau);
        return Gait switch
        {
            WoolGait.Turn => ((float)(t % 1 * 360), 0),
            WoolGait.Rock => ((float)(wave * Amount), 0),
            WoolGait.Glide => (0, (float)(wave * Amount)),
            WoolGait.Throw => (0, (float)(System.Math.Clamp(wave * 2.6, -1, 1) * Amount)),
            _ => (0, 0),
        };
    }
}

/// <summary>Was man einem Gerät ansieht: Farbe und Art des Materials, wie voll es ist (0 bis 4), Farbe und Art der Ware, wie viel davon da ist (0 bis 4), wie weit der Gang ist (0 bis 16).</summary>
public readonly record struct WoolLook(ushort In, byte InHue, int Full, ushort Out, byte OutHue, int Done, int Grown)
{
    public static WoolLook Of(WoolView v)
    {
        static int Step(int count, int most) => count <= 0 ? 0 : System.Math.Clamp((count * 4 + most - 1) / most, 1, 4);
        return new(v.In.Id, v.In.Hue, Step(v.In.Count, WoolWorks.MostIn), v.Out.Id, v.Out.Hue, Step(v.Out.Count, WoolWorks.MostOut), v.In.IsEmpty ? 0 : v.Percent * 16 / 100);
    }

    public bool IsEmpty => In == 0 && Out == 0;
}

/// <summary>
/// Spinnrad, Webstühle und Maschinen des Pakets Wool. Gebaut wird über das ganze Gerät: X nach rechts (0 bis 16 je Feld), Y nach oben, +Z nach vorn zum Betrachter; das Feste wird
/// auf die Blöcke verteilt, Bewegtes, Vlies, Garn und Tuch zeichnet das Spiel (WoolRenderer).
/// </summary>
public static partial class Models
{
    private static int WoOak => Ck(Clutter.TileOak);
    private static int WoDark => Ck(Clutter.TileDark);
    private static int WoPale => Ck(Clutter.TilePale);
    private static int WoIron => StIron;
    private static int WoCast => WoolTiles.Tile(WoolTiles.Paint);
    private static int WoTeeth => WoolTiles.Tile(WoolTiles.Teeth);
    private static int WoBelt => BlockRegistry.TileSteamLeather;
    private static int WoBrass => BlockRegistry.TileSteamBrass;

    // ---------------- Bausteine ----------------

    /// <summary>Brett oder Balken, die Maserung längs.</summary>
    private static ModelBox Wb(float x0, float y0, float z0, float x1, float y1, float z1, int tile, float du = 0) =>
        new(x0, y0, z0, x1, y1, z1, tile, Grain: x1 - x0 >= y1 - y0 ? x1 - x0 >= z1 - z0 ? 0 : 2 : y1 - y0 >= z1 - z0 ? 1 : 2, Du: du, Dv: du * 0.7f);

    /// <summary>Ein Kasten, um seine Mitte gedreht.</summary>
    private static ModelBox Wt(ModelBox b, float rx = 0, float ry = 0, float rz = 0) =>
        b with { RotX = rx, RotY = ry, RotZ = rz, Ox = (b.X0 + b.X1) / 2, Oy = (b.Y0 + b.Y1) / 2, Oz = (b.Z0 + b.Z1) / 2 };

    /// <summary>Stab von a nach b.</summary>
    private static void WRod(List<ModelBox> l, Vector3 a, Vector3 b, float thick, int tile)
    {
        int at = l.Count;
        Rod3(l, a.X, a.Y, a.Z, b.X, b.Y, b.Z, thick, 0);
        l[at] = l[at] with { Tile = tile };
    }

    /// <summary>Rad um die Achse Z (Mitte im Ursprung): Kranz aus Segmenten, gedrechselte Speichen, Nabe.</summary>
    private static List<ModelBox> WSpokes(float r, float rim, float thick, int segments, int spokes, int wood, int hub)
    {
        var l = new List<ModelBox>();
        float chord = (r + 0.05f) * MathF.Tan(MathF.PI / segments);
        for (int k = 0; k < segments; k++)
            l.Add(new(-chord, r - rim, -thick / 2 + (k % 2) * 0.06f, chord, r, thick / 2 - (k % 2) * 0.06f, wood, RotZ: k * 360f / segments, Grain: 0, Du: k * 0.13f));
        for (int k = 0; k < spokes; k++)
        {
            l.Add(new(-0.24f, 0.8f, -0.24f, 0.24f, r - rim + 0.1f, 0.24f, wood, RotZ: k * 360f / spokes, Grain: 1, Du: k * 0.21f));
            l.Add(new(-0.42f, r * 0.42f, -0.42f, 0.42f, r * 0.62f, 0.42f, wood, RotZ: k * 360f / spokes, Grain: 1, Du: k * 0.17f)); // die Verdickung in der Mitte
        }
        SteamRound(l, 2, -thick * 0.8f, thick * 0.8f, 0, 0, 1.15f, hub);
        return l;
    }

    /// <summary>Zahnrad oder Riemenscheibe um die Achse X (Mitte im Ursprung).</summary>
    private static List<ModelBox> WGear(float r, float x0, float x1, int teeth, int tile)
    {
        var l = new List<ModelBox>();
        SteamRound(l, 0, x0, x1, 0, 0, r * (teeth > 0 ? 0.86f : 1), tile);
        for (int k = 0; k < teeth; k++) l.Add(new(x0 + 0.1f, r * 0.7f, -0.3f, x1 - 0.1f, r, 0.3f, tile, RotX: k * 360f / teeth));
        SteamRound(l, 0, x0 - 0.35f, x1 + 0.35f, 0, 0, r * 0.3f, WoIron);
        return l;
    }

    /// <summary>Walze um die Achse X (Mitte im Ursprung, von x0 bis x1).</summary>
    private static List<ModelBox> WRoll(float x0, float x1, float r, int tile, int end = -1)
    {
        var l = new List<ModelBox>();
        SteamRound(l, 0, x0, x1, 0, 0, r, tile, end);
        return l;
    }

    /// <summary>Kachel einer Ware: Wolle, Garn, Tuch und Filz in ihrer Farbe, Flachs, Zwirn und Leinen wie sie sind.</summary>
    private static int WGoods(ushort item, byte hue) => item switch
    {
        WoolIds.RawWool or WoolIds.Washed or WoolIds.Roving => WoolTiles.Of(WoolStuff.Fibre, hue),
        WoolIds.Yarn => WoolTiles.Of(WoolStuff.Yarn, hue),
        WoolIds.Felt => WoolTiles.Of(WoolStuff.Felt, hue),
        ItemIds.FlaxFibers => Ck(Clutter.TileStraw),
        ItemIds.Cordage => Ck(Clutter.TileRope),
        ItemIds.Linen => Ck(Clutter.TileCanvas),
        DyeingIds.RawSilk or DyeingIds.SilkThread => DyeingTiles.Thread(hue), // Paket Dyeing
        DyeingIds.SilkCloth => DyeingTiles.Silk(hue),
        _ => WoolTiles.Of(WoolStuff.Cloth, hue),
    };

    /// <summary>Das Tuch, das aus dem aufliegenden Faden wird; ohne Faden das fertige.</summary>
    private static ushort SpunOf(ushort fibre) => fibre switch { ItemIds.FlaxFibers => ItemIds.Cordage, DyeingIds.RawSilk => DyeingIds.SilkThread, _ => WoolIds.Yarn };

    /// <summary>Das Tuch, das aus dem aufliegenden Faden wird; ohne Faden das fertige.</summary>
    private static ushort WovenOf(WoolLook look) => look.In switch { 0 => look.Out, ItemIds.Cordage => ItemIds.Linen, DyeingIds.SilkThread => DyeingIds.SilkCloth, _ => WoolIds.Cloth };

    // ---------------- Spinnrad ----------------

    private const float SwX = 10.1f, SwY = 8.9f, SwZ = 7.4f, SwR = 5.7f, FlyX = 2.7f, FlyY = 10.2f;

    private static List<ModelBox> WheelFixed()
    {
        int oak = WoOak, dark = WoDark;
        var l = new List<ModelBox>
        {
            Wt(Wb(1.2f, 4.3f, 5.6f, 13.2f, 5.3f, 9.2f, oak), rz: -13), // schräge Bank
            Wt(Wb(0.9f, 5.6f, 5.9f, 2.6f, 6.3f, 8.9f, dark, 0.3f), rz: -13),
        };
        // drei Beine, gespreizt
        WRod(l, new(2.4f, 5.6f, 7.4f), new(0.9f, 0, 7.4f), 0.85f, oak);
        WRod(l, new(11.6f, 3.4f, 6.2f), new(13.4f, 0, 2.6f), 0.85f, oak);
        WRod(l, new(11.6f, 3.4f, 8.6f), new(13.4f, 0, 12.2f), 0.85f, oak);
        // zwei Docken halten das Rad
        foreach (float z in (float[])[SwZ - 1.9f, SwZ + 1.3f])
        {
            l.Add(Wb(SwX - 0.35f, 4.2f, z, SwX + 0.35f, SwY + 0.9f, z + 0.6f, dark, z * 0.1f));
            l.Add(Wb(SwX - 0.55f, SwY - 0.55f, z - 0.05f, SwX + 0.55f, SwY + 0.55f, z + 0.65f, dark, 0.4f));
        }
        // Spinnkopf: Querholz mit zwei Lederlagern für den Flügel
        l.Add(Wb(FlyX - 0.5f, 5.8f, 7, FlyX + 0.5f, FlyY - 1.5f, 8, oak, 0.2f));
        l.Add(Wb(FlyX - 0.55f, FlyY - 2.1f, 4.1f, FlyX + 0.55f, FlyY - 1.4f, 11.1f, oak, 0.5f));
        foreach (float z in (float[])[4.4f, 10.2f])
        {
            l.Add(Wb(FlyX - 0.35f, FlyY - 1.4f, z, FlyX + 0.35f, FlyY + 0.9f, z + 0.6f, dark, z * 0.2f));
            l.Add(new(FlyX - 0.5f, FlyY - 0.4f, z - 0.08f, FlyX + 0.5f, FlyY + 0.4f, z + 0.68f, WoBelt));
        }
        // Antriebsschnur vom Rad zum Wirtel, oben und unten
        WRod(l, new(SwX - 0.9f, SwY + SwR - 0.15f, SwZ), new(FlyX - 0.1f, FlyY + 0.85f, SwZ), 0.16f, Ck(Clutter.TileRope));
        WRod(l, new(SwX - 1.6f, SwY - SwR + 0.35f, SwZ), new(FlyX - 0.1f, FlyY - 0.85f, SwZ), 0.16f, Ck(Clutter.TileRope));
        // Rocken: Stock mit Querarm, trägt das Vlies
        WRod(l, new(4.6f, 5.5f, 9.4f), new(4.6f, 11.4f, 11.6f), 0.55f, oak);
        l.Add(Wb(4.35f, 11.2f, 11.35f, 4.85f, 15.7f, 11.85f, oak, 0.6f));
        l.Add(Wb(3.9f, 11.1f, 10.9f, 5.3f, 11.5f, 12.3f, dark, 0.1f));
        return l;
    }

    private static List<WoolMove> WheelMoves(WoolLook look)
    {
        int oak = WoOak, dark = WoDark;
        var wheel = WSpokes(SwR, 1, 1.05f, 14, 8, oak, dark);
        SteamRound(wheel, 2, -2.3f, 2.6f, 0, 0, 0.38f, WoIron);
        wheel.Add(new(-0.25f, -1.6f, 2.55f, 0.25f, 0.3f, 2.85f, WoIron)); // Kurbel
        var flyer = new List<ModelBox>();
        SteamRound(flyer, 2, -3.1f, 3.3f, 0, 0, 0.26f, WoIron);
        SteamRound(flyer, 2, -0.35f, 0.35f, 0, 0, 0.95f, dark); // Wirtel, gegenüber der Schnur
        flyer.Add(new(-1.75f, -0.2f, 2.2f, 1.75f, 0.2f, 2.6f, dark));
        foreach (float x in (float[])[-1.75f, 1.4f])
        {
            flyer.Add(new(x, -0.18f, 0.5f, x + 0.35f, 0.18f, 2.2f, dark));
            for (int k = 0; k < 3; k++) flyer.Add(new(x + (x < 0 ? 0.35f : -0.16f), -0.07f, 0.6f + k * 0.55f, x + (x < 0 ? 0.51f : 0), 0.07f, 0.72f + k * 0.55f, WoIron)); // Häkchen
        }
        foreach (float z in (float[])[0.55f, 1.95f]) SteamRound(flyer, 2, z, z + 0.2f, 0, 0, 1.05f, oak); // Spule
        if (look.In != 0 || look.Out != 0)
        {
            int yarn = look.Out != 0 ? WGoods(look.Out, look.OutHue) : WGoods(SpunOf(look.In), look.InHue);
            SteamRound(flyer, 2, 0.75f, 1.95f, 0, 0, 0.45f + 0.12f * look.Done + 0.012f * look.Grown, yarn);
        }
        var l = new List<WoolMove>
        {
            new(WoolGait.Turn, SwX, SwY, SwZ, 2, 0, -1, 0, false, wheel),
            new(WoolGait.Turn, FlyX, FlyY, SwZ, 2, 0, -5, 0, false, flyer),
            // Tritt und Stange zur Kurbel
            new(WoolGait.Rock, 8.4f, 0.9f, 3.4f, 0, 7, 1, 0.25f, false, [Wb(-2.6f, -0.3f, 0.4f, 2.6f, 0.25f, 9.6f, dark), Wb(-3.6f, -0.35f, -0.4f, 4.2f, 0.35f, 0.5f, oak)]),
            new(WoolGait.Glide, SwX, 0, SwZ + 2.95f, 1, 1.2f, 1, 0.25f, false, [Wb(-0.18f, 2.2f, 0, 0.18f, SwY - 1, 0.32f, oak)]),
        };
        if (look.In == 0) return l;
        int wool = WGoods(look.In, look.InHue);
        float s = 0.62f + 0.12f * look.Full;
        var fleece = new List<ModelBox>();
        for (int k = 0; k < 5; k++) fleece.Add(new(-1.5f * s, -1.1f * s, -1.4f * s, 1.5f * s, 1.1f * s, 1.4f * s, wool, RotX: k * 23, RotY: k * 71, RotZ: k * 37, Du: k * 0.2f));
        fleece.Add(new(-0.3f, -1.5f * s - 0.6f, -0.3f, 0.3f, -0.6f * s, 0.3f, wool)); // hängt herab
        WRod(fleece, new(0, -1.4f * s, -0.2f), new(FlyX - 4.6f, FlyY - 13.4f, SwZ + 3.2f - 11.6f), 0.14f, wool); // der Faden zum Flügel
        l.Add(new(WoolGait.Rock, 4.6f, 13.4f, 11.6f, 1, 5, 0.5f, 0, false, fleece));
        return l;
    }

    // ---------------- Gewichtswebstuhl ----------------

    private const float WlTop = 29.2f, WlZ = 4.9f, WlX0 = 3.4f, WlX1 = 12.6f;

    private static List<ModelBox> WeightLoomFixed()
    {
        int oak = WoOak, dark = WoDark;
        var l = new List<ModelBox>();
        foreach (float x in (float[])[1.5f, 14.5f])
        {
            WRod(l, new(x, 0, 6.6f), new(x, 31, 2.9f), 1.35f, oak);              // Ständer, leicht nach hinten gelehnt
            WRod(l, new(x, 24, 2.6f), new(x, 0, 0.9f), 0.8f, dark);              // Stütze dahinter
            l.Add(Wb(x - 0.45f, WlTop - 1.3f, 3.2f, x + 0.45f, WlTop - 0.6f, 6.2f, dark, x * 0.1f)); // Gabel für den Tuchbaum
            l.Add(Wb(x - 0.35f, 15.2f, 4.8f, x + 0.35f, 15.8f, 9.4f, dark, x * 0.13f));              // Halter für den Litzenstab
            l.Add(Wb(x - 0.35f, 15.8f, 8.7f, x + 0.35f, 16.9f, 9.4f, dark, x * 0.13f));
            l.Add(Wb(x - 1.1f, 0, 1, x + 1.1f, 0.8f, 8.4f, dark, x * 0.17f));    // Fuß
        }
        l.Add(Wb(2.1f, 8.4f, 6.4f, 13.9f, 9.3f, 7.3f, oak, 0.25f));              // Trennstab: hält das vordere Fach
        l.Add(Wb(2.1f, 2.2f, 1.6f, 13.9f, 3, 2.3f, dark, 0.45f));                // Querholz hinten
        return l;
    }

    private static List<WoolMove> WeightLoomMoves(WoolLook look)
    {
        int oak = WoOak, dark = WoDark;
        var beam = WRoll(-7.6f, 7.6f, 0.85f, oak, WoPale);
        beam.Add(Wb(6.9f, -1.9f, -0.2f, 7.3f, 1.9f, 0.2f, dark)); // Knebel zum Drehen
        var l = new List<WoolMove>();
        ushort yarn = look.In, cloth = WovenOf(look);
        byte hue = look.In != 0 ? look.InHue : look.OutHue;
        if (look.Out != 0) SteamRound(beam, 0, WlX0 - 8, WlX1 - 8, 0, 0, 0.95f + 0.22f * look.Done, WGoods(look.Out, look.OutHue)); // fertiges Tuch, aufgerollt
        l.Add(new(WoolGait.Still, 8, WlTop, WlZ, 0, 0, 0, 0, false, beam));
        l.Add(new(WoolGait.Glide, 8, 16.2f, 7.6f, 2, 1.1f, 0.5f, 0, false, [Wb(-7.2f, -0.32f, -0.32f, 7.2f, 0.32f, 0.32f, dark)])); // Litzenstab
        if (yarn == 0) return l;
        int thread = WGoods(yarn, hue), web = WGoods(cloth, hue);
        float woven = 1.6f + look.Grown * 0.72f, edge = WlTop - 0.6f - woven;
        var back = new List<ModelBox> { new(WlX0, edge, WlZ + 0.62f, WlX1, WlTop - 0.2f, WlZ + 0.92f, web) };
        back.Add(new(WlX0 - 0.02f, edge - 0.18f, WlZ + 0.52f, WlX1 + 0.02f, edge + 0.12f, WlZ + 1.02f, web)); // die letzten Schüsse, noch locker
        for (int k = 0; k < 8; k++) back.Add(new(WlX0 + 0.25f + k * 1.22f, 4.1f, WlZ - 0.1f, WlX0 + 0.45f + k * 1.22f, edge, WlZ + 0.1f, thread));
        for (int k = 0; k < 7; k++) // das vordere Fach läuft über den Trennstab
        {
            float x = WlX0 + 0.95f + k * 1.22f;
            WRod(back, new(x, edge, WlZ + 0.75f), new(x, 9.2f, 7.45f), 0.2f, thread);
            back.Add(new(x - 0.1f, 3.4f, 7.35f, x + 0.1f, 9.3f, 7.55f, thread));
        }
        l.Add(new(WoolGait.Still, 0, 0, 0, 0, 0, 0, 0, false, back));
        // Webgewichte: gebrannte Tonringe in zwei Reihen, sie pendeln leise
        foreach (var (z, y, n, from) in ((float, float, int, float)[])[(WlZ, 3.3f, 4, 0.95f), (7.45f, 2.6f, 4, 0.35f)])
        {
            var weights = new List<ModelBox>();
            for (int k = 0; k < n; k++)
            {
                float x = WlX0 + from + k * 2.44f - 8;
                SteamRound(weights, 2, -0.55f, 0.55f, x, -0.9f, 1.02f, Ck(Clutter.TileTerra));
                weights.Add(new(x - 0.35f, -0.1f, -0.62f, x + 0.35f, 0.5f, 0.62f, Ck(Clutter.TileRope)));
            }
            l.Add(new(WoolGait.Rock, 8, y, z, 0, 5, 0.5f, z * 0.1f, false, weights));
        }
        var shuttle = new List<ModelBox> { Wb(-1.5f, -0.18f, -0.18f, 1.5f, 0.18f, 0.18f, oak) };
        SteamRound(shuttle, 0, -0.8f, 0.8f, 0, 0, 0.42f, thread);
        l.Add(new(WoolGait.Throw, 8, edge - 0.9f, 6.5f, 0, 6.6f, 0.5f, 0.1f, false, shuttle));
        l.Add(new(WoolGait.Rock, 8, edge - 1.9f, 7.4f, 0, 16, 0.5f, 0.35f, false, [Wb(-5.4f, -0.12f, -1, 5.8f, 0.12f, 0.4f, WoPale), Wb(5.8f, -0.25f, -0.55f, 7.4f, 0.25f, 0.05f, dark)])); // Webschwert
        return l;
    }

    // ---------------- Trittwebstuhl ----------------

    private const float TlX0 = 7, TlX1 = 25, TlSheet = 17.2f;

    private static List<ModelBox> TreadleLoomFixed()
    {
        int oak = WoOak, dark = WoDark;
        var l = new List<ModelBox>();
        foreach (float x in (float[])[2, 28])
        {
            l.Add(Wb(x, 0, 0.8f, x + 2, 21, 2.8f, oak, x * 0.1f));            // hinten
            l.Add(Wb(x, 0, 13, x + 2, 18.4f, 15, oak, x * 0.12f));            // vorn
            l.Add(Wb(x + 0.2f, 0, 7, x + 1.8f, 30, 9, oak, x * 0.14f));       // der hohe Pfosten in der Mitte trägt Lade und Schäfte
            l.Add(Wb(x + 0.3f, 14.8f, 2.8f, x + 1.7f, 16.4f, 13, dark, x * 0.2f));
            l.Add(Wb(x + 0.3f, 3, 2.8f, x + 1.7f, 4.4f, 13, dark, x * 0.22f));
            l.Add(Wb(x + 0.1f, 30, 3.4f, x + 1.9f, 31.2f, 12.8f, dark, x * 0.24f)); // Ausleger oben
            WRod(l, new(x + 1, 25.5f, 8.6f), new(x + 1, 30.2f, 11.8f), 0.8f, oak);
        }
        l.Add(Wb(3.8f, 28.6f, 7.2f, 28.2f, 30, 8.8f, oak, 0.4f));             // Querbalken
        l.Add(Wb(4, 3.1f, 0.9f, 28, 4.3f, 2, oak, 0.5f));
        l.Add(Wb(4, 3.1f, 13.6f, 28, 4.3f, 14.6f, oak, 0.6f));
        l.Add(Wb(4, 16, 13.4f, 28, 17, 15, WoPale, 0.7f));                    // Brustbaum
        l.Add(Wb(4, 16, 1, 28, 17, 2.4f, WoPale, 0.8f));                      // Streichbaum
        foreach (float x in (float[])[10.4f, 20.9f]) SteamRound(l, 0, x, x + 0.7f, 27.6f, 7.9f, 1.05f, dark); // Rollen der Schäfte
        return l;
    }

    /// <summary>Ein Schaft: Rahmen aus zwei Stäben, dazwischen die Litzen mit ihren Augen. Ursprung in der Mitte.</summary>
    private static List<ModelBox> HealdFrame(float half, int litzen, int wood)
    {
        var l = new List<ModelBox> { Wb(-half, 3.6f, -0.3f, half, 4.4f, 0.3f, wood), Wb(-half, -4.4f, -0.3f, half, -3.6f, 0.3f, wood, 0.3f) };
        for (int k = 0; k < litzen; k++)
        {
            float x = -half + 1 + k * (2 * half - 2) / (litzen - 1);
            l.Add(new(x - 0.07f, -3.6f, -0.07f, x + 0.07f, 3.6f, 0.07f, StSteel));
            l.Add(new(x - 0.17f, -0.35f, -0.17f, x + 0.17f, 0.35f, 0.17f, StSteel));
        }
        return l;
    }

    /// <summary>Lade: hängt oben, trägt unten das Webeblatt mit seinen feinen Stäben. Ursprung an der Aufhängung, <paramref name="deep"/> Pixel tief.</summary>
    private static List<ModelBox> Batten(float half, float deep, int wood, int rail)
    {
        var l = new List<ModelBox>
        {
            Wb(-half, -deep - 1.4f, -0.55f, half, -deep, 0.75f, rail),
            Wb(-half + 0.6f, -deep + 2.6f, -0.45f, half - 0.6f, -deep + 3.5f, 0.45f, rail, 0.3f),
            Wb(-half + 0.2f, -deep, -0.35f, -half + 1.1f, 0.7f, 0.35f, wood),
            Wb(half - 1.1f, -deep, -0.35f, half - 0.2f, 0.7f, 0.35f, wood, 0.2f),
        };
        for (float x = -half + 1.7f; x < half - 1.6f; x += 0.72f) l.Add(new(x, -deep, -0.12f, x + 0.14f, -deep + 2.6f, 0.12f, StSteel));
        return l;
    }

    /// <summary>Kette, Tuch, Kettbaum und Warenbaum eines liegenden Webstuhls; das Tuch wächst vom Brustbaum nach hinten.</summary>
    private static void Webbing(List<WoolMove> l, WoolLook look, float x0, float x1, float y, float zBack, float zFront, float rollY, float backY, bool idle)
    {
        float mid = (x0 + x1) / 2, half = (x1 - x0) / 2;
        var warp = WRoll(-half - 1.6f, half + 1.6f, 0.75f, idle ? WoIron : WoOak);
        var take = WRoll(-half - 1.6f, half + 1.6f, 0.75f, idle ? WoIron : WoOak);
        foreach (float x in (float[])[-half - 0.7f, half + 0.3f]) SteamRound(warp, 0, x, x + 0.4f, 0, 0, 2.3f, idle ? WoCast : WoDark);
        if (look.In != 0)
        {
            int thread = WGoods(look.In, look.InHue);
            SteamRound(warp, 0, -half - 0.3f, half + 0.3f, 0, 0, 1.05f + 0.22f * look.Full, thread);
        }
        ushort cloth = WovenOf(look);
        byte hue = look.In != 0 ? look.InHue : look.OutHue;
        if (look.Out != 0) SteamRound(take, 0, -half, half, 0, 0, 0.95f + 0.27f * look.Done, WGoods(look.Out, look.OutHue));
        l.Add(new(WoolGait.Turn, mid, backY, zBack + 0.7f, 0, 0, -0.02f, 0, false, warp));
        l.Add(new(WoolGait.Turn, mid, rollY, zFront - 1.2f, 0, 0, 0.02f, 0, false, take));
        if (look.In == 0) return;
        int yarn = WGoods(look.In, look.InHue), web = WGoods(cloth, hue);
        float edge = zFront - 0.6f - look.Grown * 0.16f;
        var sheet = new List<ModelBox>
        {
            new(x0, y - 0.16f, edge, x1, y + 0.16f, zFront + 1.5f, web),
            new(x0, y - 0.12f, edge - 0.2f, x1, y + 0.24f, edge + 0.12f, web),
            new(x0, rollY + 0.4f, zFront + 1.3f, x1, y + 0.05f, zFront + 1.55f, web), // vor dem Brustbaum hinunter zum Warenbaum
        };
        int n = (int)(x1 - x0);
        for (int k = 0; k < n; k++)
        {
            float x = x0 + 0.42f + k * (x1 - x0 - 0.7f) / (n - 1), up = k % 2 == 0 ? 0.55f : -0.55f, half2 = (zBack + edge) / 2;
            WRod(sheet, new(x, y, zBack + 0.8f), new(x, y + up, half2), 0.17f, yarn); // das Fach: jeder zweite Faden oben
            WRod(sheet, new(x, y + up, half2), new(x, y, edge), 0.17f, yarn);
        }
        l.Add(new(WoolGait.Still, 0, 0, 0, 0, 0, 0, 0, false, sheet));
    }

    /// <summary>Schützen: spitz zulaufend, in der Mitte die Spule.</summary>
    private static List<ModelBox> Shuttle(int wood, int yarn)
    {
        var l = new List<ModelBox>
        {
            Wb(-1.7f, -0.3f, -0.45f, 1.7f, 0.12f, 0.45f, wood), Wb(-2.3f, -0.2f, -0.25f, 2.3f, 0.02f, 0.25f, wood, 0.2f),
            new(-2.7f, -0.16f, -0.1f, 2.7f, -0.02f, 0.1f, StSteel),
        };
        SteamRound(l, 0, -1.1f, 1.1f, 0.12f, 0, 0.27f, yarn);
        return l;
    }

    private static List<WoolMove> TreadleLoomMoves(WoolLook look)
    {
        int oak = WoOak, dark = WoDark;
        var l = new List<WoolMove>();
        Webbing(l, look, TlX0, TlX1, TlSheet, 1.4f, 13.4f, 11.2f, 11.6f, false);
        for (int k = 0; k < 2; k++) // zwei Schäfte gegeneinander, jeder an seinem Tritt
        {
            var frame = HealdFrame(10.6f, 14, dark);
            foreach (float x in (float[])[-5.25f, 5.25f]) frame.Add(new(x - 0.1f, 4.4f, -0.1f, x + 0.1f, 9.4f, 0.1f, Ck(Clutter.TileRope)));
            frame.Add(new(-1.6f + k * 3.2f - 0.1f, -14, -0.1f, -1.6f + k * 3.2f + 0.1f, -4.4f, 0.1f, Ck(Clutter.TileRope)));
            l.Add(new(WoolGait.Glide, 16, TlSheet, 5 + k * 1.3f, 1, 1.1f, 0.5f, k * 0.5f, false, frame));
            l.Add(new(WoolGait.Rock, 14.4f + k * 3.2f, 2, 2.2f, 0, 6, 0.5f, k * 0.5f + 0.5f, false, [Wb(-0.9f, -0.4f, 0, 0.9f, 0.3f, 11.6f, k == 0 ? oak : WoPale)]));
        }
        l.Add(new(WoolGait.Rock, 16, 29.2f, 9.6f, 0, 7, 1, 0, false, Batten(11.4f, 13.4f, oak, dark)));
        if (look.In != 0) l.Add(new(WoolGait.Throw, 16, TlSheet + 0.45f, 10.6f, 0, 10.4f, 0.5f, 0.1f, false, Shuttle(WoPale, WGoods(look.In, look.InHue))));
        return l;
    }

    // ---------------- Maschinen an der Welle ----------------

    /// <summary>Gusseiserner Seitenrahmen: Füße, Streben und Kopf, dazwischen offen.</summary>
    private static void CastSide(List<ModelBox> l, float x, float high, float zBack = 1.2f, float zFront = 14.8f)
    {
        int c = WoCast;
        l.Add(new(x - 0.2f, 0, zBack - 0.6f, x + 1.6f, 1.1f, zBack + 2.8f, c));
        l.Add(new(x - 0.2f, 0, zFront - 2.8f, x + 1.6f, 1.1f, zFront + 0.6f, c));
        l.Add(new(x, 1.1f, zBack, x + 1.4f, high, zBack + 1.5f, c));
        l.Add(new(x, 1.1f, zFront - 1.5f, x + 1.4f, high, zFront, c));
        l.Add(new(x + 0.1f, high - 1.4f, zBack + 1.5f, x + 1.3f, high, zFront - 1.5f, c));
        l.Add(new(x + 0.1f, 2.2f, zBack + 1.5f, x + 1.3f, 3.4f, zFront - 1.5f, c));
        SteamRound(l, 0, x - 0.35f, x + 1.75f, 8, 8, 2.1f, c);                         // Lager der Welle
        l.Add(new(x + 0.1f, 7.3f, zBack + 1.5f, x + 1.3f, 8.7f, zFront - 1.5f, c));
        SteamRound(l, 0, x + 0.3f, x + 1.1f, 11.2f, 8, 0.45f, WoBrass);                // Öler
        foreach (float z in (float[])[zBack + 0.75f, zFront - 0.75f]) SteamRound(l, 0, x - 0.25f, x + 1.65f, 5, z, 0.35f, WoIron); // Bolzen
    }

    /// <summary>Die Welle geht unten quer durch, links sitzt die Riemenscheibe, daneben das Zahnrad.</summary>
    private static List<ModelBox> MainShaft(float gearAt, float gear, int teeth)
    {
        var l = new List<ModelBox> { new(-16, -1.2f, -1.2f, 16, 1.2f, 1.2f, BlockRegistry.TileAxle, BlockRegistry.TileRotorTimberEnd, TopTile: -1) };
        l.AddRange(WGear(gear, gearAt, gearAt + 1.2f, teeth, WoIron));
        return l;
    }

    private const float CdR = 4.7f;

    private static List<ModelBox> CarderFixed()
    {
        var l = new List<ModelBox>();
        CastSide(l, 6.2f, 12.6f);
        CastSide(l, 24.4f, 12.6f);
        l.Add(new(7.6f, 0.9f, 1.4f, 24.4f, 1.9f, 2.6f, WoCast));
        l.Add(new(7.6f, 0.9f, 13.4f, 24.4f, 1.9f, 14.6f, WoCast));
        // Einlegetisch hinten, schräg zur Trommel
        l.Add(Wt(Wb(8.2f, 9.8f, -0.4f, 23.8f, 10.4f, 3.6f, WoOak), rx: 10));
        l.Add(Wb(7.8f, 9.6f, 0.1f, 8.3f, 11.6f, 3.4f, WoDark));
        l.Add(Wb(23.7f, 9.6f, 0.1f, 24.2f, 11.6f, 3.4f, WoDark));
        // Kasten vorn: darin legt sich das kardierte Band ab
        l.Add(Wb(9, 2, 12.6f, 23, 2.5f, 15.6f, WoOak));
        l.Add(Wb(9, 2.5f, 15.1f, 23, 4.4f, 15.6f, WoOak, 0.3f));
        foreach (float x in (float[])[9, 22.5f]) l.Add(Wb(x, 2.5f, 12.6f, x + 0.5f, 4.4f, 15.1f, WoOak, x * 0.1f));
        l.Add(new(7.2f, 12.6f, 5.6f, 7.9f, 14.6f, 6.4f, WoCast)); // Lagerböcke der Arbeiterwalzen
        l.Add(new(7.2f, 12.6f, 9.6f, 7.9f, 14.6f, 10.4f, WoCast));
        l.Add(new(24.1f, 12.6f, 5.6f, 24.8f, 14.6f, 6.4f, WoCast));
        l.Add(new(24.1f, 12.6f, 9.6f, 24.8f, 14.6f, 10.4f, WoCast));
        l.Add(new(15, 2.9f, 15.55f, 17, 3.8f, 15.7f, WoBrass)); // Schild
        return l;
    }

    private static List<WoolMove> CarderMoves(WoolLook look)
    {
        var drum = MainShaft(-12.2f, 2.9f, 14);
        SteamRound(drum, 0, -7.7f, 7.7f, 0, 0, CdR, WoTeeth);
        foreach (float x in (float[])[-8.1f, 7.7f]) SteamRound(drum, 0, x, x + 0.4f, 0, 0, CdR + 0.25f, WoIron);
        var l = new List<WoolMove> { new(WoolGait.Turn, 16, 8, 8, 0, 0, 1, 0, true, drum) };
        foreach (var (y, z, r, rate) in ((float, float, float, float)[])[(13.9f, 6, 1.15f, -2.4f), (13.9f, 10, 1.15f, -2.4f), (11.3f, 3.7f, 1, 1.5f), (6.9f, 14.1f, 1.45f, -1.6f)])
        {
            var roll = WRoll(-7.6f, 7.6f, r, WoTeeth);
            SteamRound(roll, 0, -9.9f, 8.9f, 0, 0, 0.35f, WoIron);
            roll.AddRange(WGear(r + 0.45f, -9.9f, -9.2f, 8, WoIron));
            l.Add(new(WoolGait.Turn, 16, y, z, 0, 0, rate, 0.1f, true, roll));
        }
        if (look.In != 0)
        {
            int wool = WGoods(look.In, look.InHue);
            var feed = new List<ModelBox>();
            for (int k = 0; k < 5; k++)
            {
                float h = 0.6f + 0.3f * look.Full + k % 2 * 0.35f, x = 8.7f + k * 3;
                feed.Add(Wt(new(x, 10.4f, 0.2f, x + 2.9f, 10.4f + h, 3.2f, wool, Du: k * 0.23f), 10, k * 7 - 14));
            }
            l.Add(new(WoolGait.Glide, 0, 0, 0, 2, 0.25f, 1, 0, false, feed));
            l.Add(new(WoolGait.Glide, 16, 5.1f, 14.9f, 1, 0.12f, 2, 0, false, [new(-6.9f, -1.6f, -0.08f, 6.9f, 0.8f, 0.08f, wool)])); // der Flor löst sich von der Abnehmerwalze
        }
        if (look.Out != 0)
        {
            var heap = new List<ModelBox>();
            int band = WGoods(look.Out, look.OutHue);
            for (int k = 0; k < 2 + look.Done; k++)
            {
                float x = 9.7f + k % 5 * 2.6f;
                SteamRound(heap, 2, 12.9f, 14.9f, x + 1.1f, 3.3f + (k / 5) * 1.1f, 1.05f, band);
            }
            l.Add(new(WoolGait.Still, 0, 0, 0, 0, 0, 0, 0, false, heap));
        }
        return l;
    }

    private const int SfSpindles = 8;
    public const int WoolSpindles = SfSpindles;
    private static float SfX(int k) => 5.75f + k * 2.93f;

    private static List<ModelBox> SpinFrameFixed()
    {
        var l = new List<ModelBox>();
        CastSide(l, 1.6f, 20);
        CastSide(l, 29, 20);
        foreach (float x in (float[])[1.9f, 29.3f]) l.Add(new(x, 20, 5.4f, x + 0.9f, 30.6f, 6.8f, WoCast)); // Ständer für das Gatter
        l.Add(new(3, 10.4f, 10.7f, 29, 11.4f, 14.3f, WoCast));                 // Spindelbank
        l.Add(new(3, 2.2f, 1.6f, 29, 3.2f, 2.6f, WoCast));
        l.Add(new(3, 19.4f, 9.6f, 29, 20.2f, 11.6f, WoCast));                  // Streckwerk: Träger
        l.Add(Wb(2.8f, 23.6f, 5.6f, 29.2f, 24.2f, 6.6f, WoOak));               // Gatter mit zwei Leisten
        l.Add(Wb(2.8f, 30, 5.6f, 29.2f, 30.6f, 6.6f, WoOak, 0.4f));
        l.Add(new(14, 20.2f, 11.4f, 18, 21, 11.6f, WoBrass));
        for (int k = 0; k < SfSpindles; k++) l.Add(new(SfX(k) - 0.12f, 24.2f, 6, SfX(k) + 0.12f, 30, 6.24f, StSteel));
        return l;
    }

    private static List<WoolMove> SpinFrameMoves(WoolLook look)
    {
        var shaft = MainShaft(-12.6f, 3.1f, 16);
        SteamRound(shaft, 0, -10.8f, 12.6f, 0, 0, 2.3f, StSteel); // Blechtrommel, treibt alle Spindeln mit Schnüren
        var l = new List<WoolMove> { new(WoolGait.Turn, 16, 8, 8, 0, 0, 1, 0, true, shaft) };
        foreach (var (y, z, rate) in ((float, float, float)[])[(20.9f, 10, 1.2f), (20.7f, 11.1f, -1.8f)])
        {
            var roll = WRoll(-12.6f, 12.6f, 0.42f, StSteel);
            for (int k = 0; k < SfSpindles; k++) SteamRound(roll, 0, SfX(k) - 16.7f, SfX(k) - 15.3f, 0, 0, 0.58f, WoBelt);
            l.Add(new(WoolGait.Turn, 16, y, z, 0, 0, rate, 0, true, roll));
        }
        bool has = look.In != 0, made = look.Out != 0;
        int wool = has ? WGoods(look.In, look.InHue) : 0, yarn = made ? WGoods(look.Out, look.OutHue) : has ? WGoods(SpunOf(look.In), look.InHue) : 0;
        var cords = new List<ModelBox>();
        for (int k = 0; k < SfSpindles; k++)
        {
            var spindle = new List<ModelBox>();
            SteamRound(spindle, 1, -1.8f, 6.8f, 0, 0, 0.2f, StSteel);
            SteamRound(spindle, 1, -1.6f, -0.9f, 0, 0, 0.6f, WoIron); // Wirtel unter der Bank
            foreach (float y in (float[])[0.5f, 5.4f]) SteamRound(spindle, 1, y, y + 0.3f, 0, 0, 0.8f, WoPale);
            if (has || made) SteamRound(spindle, 1, 0.8f, 5.4f, 0, 0, 0.42f + 0.09f * look.Done + 0.012f * look.Grown, yarn);
            spindle.Add(new(0.55f, 2.7f, -0.09f, 1.05f, 2.9f, 0.09f, StSteel)); // der Läufer auf dem Ring
            l.Add(new(WoolGait.Turn, SfX(k), 11.6f, 12.6f, 1, 0, 9, k * 0.13f, false, spindle));
            WRod(cords, new(SfX(k), 10.3f, 12.4f), new(SfX(k) + 0.4f, 9.6f, 9.4f), 0.13f, Ck(Clutter.TileRope));
            if (!has) continue;
            var bobbin = new List<ModelBox>();
            SteamRound(bobbin, 1, -2.1f, 2.1f, 0, 0, 0.6f + 0.14f * look.Full, wool);
            foreach (float y in (float[])[-2.5f, 2.1f]) SteamRound(bobbin, 1, y, y + 0.4f, 0, 0, 0.9f, WoOak);
            l.Add(new(WoolGait.Turn, SfX(k), 27.1f, 6.1f, 1, 0, 0.3f, k * 0.21f, false, bobbin));
            WRod(cords, new(SfX(k) + 0.5f, 25.4f, 6.6f), new(SfX(k), 21.4f, 10), 0.2f, wool);  // Vorgarn zum Streckwerk
            WRod(cords, new(SfX(k), 20.4f, 11.6f), new(SfX(k), 15, 13.2f), 0.12f, yarn);       // Faden zur Spindel
        }
        l.Add(new(WoolGait.Still, 0, 0, 0, 0, 0, 0, 0, false, cords));
        // die Ringbank fährt auf und ab und verteilt das Garn auf der Spule
        var rail = new List<ModelBox> { new(-12.8f, -0.25f, 1.15f, 12.8f, 0.35f, 1.7f, StSteel), new(-12.8f, -0.25f, -1.7f, 12.8f, 0.35f, -1.15f, StSteel) };
        for (int k = 0; k <= SfSpindles; k++) rail.Add(new(SfX(k) - 16 - 1.62f, -0.2f, -1.15f, SfX(k) - 16 - 1.3f, 0.3f, 1.15f, StSteel));
        l.Add(new(WoolGait.Glide, 16, 14.6f, 12.6f, 1, 1.5f, 0.25f, 0, false, rail));
        return l;
    }

    private static List<ModelBox> PowerLoomFixed()
    {
        var l = new List<ModelBox>();
        CastSide(l, 2.6f, 16.2f);
        CastSide(l, 28, 16.2f);
        foreach (float x in (float[])[2.9f, 28.3f])
        {
            l.Add(new(x, 16.2f, 3.4f, x + 0.9f, 29, 4.8f, WoCast)); // Bogen über den Schäften
            l.Add(new(x, 27.6f, 4.8f, x + 0.9f, 29, 8, WoCast));
        }
        l.Add(new(2.9f, 29, 4, 29.2f, 30.4f, 6.4f, WoCast));
        l.Add(new(4, 16, 13.4f, 28, 17, 15, StSteel));   // Brustbaum
        l.Add(new(4, 16, 1, 28, 17, 2.2f, StSteel));     // Streichbaum
        l.Add(new(4, 2.2f, 2, 28, 3.4f, 3, WoCast));
        l.Add(new(11.5f, 29.3f, 6.35f, 20.5f, 30.1f, 6.55f, WoBrass)); // Schild am Bogen
        foreach (float x in (float[])[11, 20.4f]) SteamRound(l, 0, x, x + 0.6f, 28.2f, 5.4f, 0.8f, WoIron);
        l.Add(new(29.6f, 13.2f, 13.6f, 30.2f, 19, 14.2f, StSteel)); // Ausrücker
        l.Add(new(29.5f, 19, 13.45f, 30.3f, 20.4f, 14.35f, Ck(Clutter.TileRed)));
        return l;
    }

    private static List<WoolMove> PowerLoomMoves(WoolLook look)
    {
        var shaft = MainShaft(-15.4f, 4.4f, 20);
        foreach (float x in (float[])[-10.6f, 9.4f]) shaft.Add(new(x, -1.7f, -1, x + 1.2f, 2.6f, 1, WoIron)); // Kurbeln für die Lade
        var l = new List<WoolMove> { new(WoolGait.Turn, 16, 8, 8, 0, 0, 1, 0, true, shaft) };
        var pinion = WGear(2.6f, -15.3f, -14.3f, 12, WoIron);
        SteamRound(pinion, 0, -14.3f, -12.4f, 0, 0, 0.5f, WoIron);
        l.Add(new(WoolGait.Turn, 16, 14.2f, 9.6f, 0, 0, -1.67f, 0.05f, true, pinion));
        Webbing(l, look, 7, 25, TlSheet, 1.2f, 13.4f, 11, 12.2f, true);
        for (int k = 0; k < 2; k++)
        {
            var frame = HealdFrame(10.6f, 18, WoIron);
            foreach (float x in (float[])[-4.7f, 4.7f]) frame.Add(new(x - 0.12f, 4.4f, -0.12f, x + 0.12f, 9.8f, 0.12f, WoBelt));
            l.Add(new(WoolGait.Glide, 16, TlSheet, 4.7f + k * 1.4f, 1, 1.2f, 0.5f, k * 0.5f, false, frame));
        }
        // die Lade steht hier auf Füßen und schwingt unten; an ihren Enden die Schützenkästen
        var lay = new List<ModelBox>();
        foreach (var b in Batten(11.8f, 0, WoIron, WoOak)) if (b.Y1 - b.Y0 < 3.8f && b.Y1 <= 3.6f) lay.Add(Moved(b, 0, 13.4f, 0));
        foreach (float x in (float[])[-11.2f, 10.2f]) lay.Add(new(x, 0, -0.4f, x + 1, 17, 0.4f, WoIron));
        foreach (float x in (float[])[-14.8f, 11.2f])
        {
            lay.Add(Wb(x, 12.4f, 0.5f, x + 3.6f, 13, 2, WoOak));
            lay.Add(Wb(x, 13, 1.7f, x + 3.6f, 14.2f, 2, WoOak, 0.4f));
        }
        l.Add(new(WoolGait.Rock, 16, 4, 9.4f, 0, 6, 1, 0, false, lay));
        if (look.In != 0) l.Add(new(WoolGait.Throw, 16, TlSheet + 0.45f, 10.8f, 0, 11.6f, 0.5f, 0.12f, false, Shuttle(WoPale, WGoods(look.In, look.InHue))));
        return l;
    }

    private const float FmPivotY = 27.4f, FmPivotZ = 6.4f;

    private static List<ModelBox> FullingFixed()
    {
        int oak = WoOak, dark = WoDark;
        var l = new List<ModelBox>();
        foreach (float x in (float[])[1.4f, 27.8f])
        {
            l.Add(Wb(x, 0, 0.6f, x + 2.8f, 1.8f, 15.4f, dark, x * 0.1f));                    // Schwelle
            l.Add(Wb(x + 0.3f, 1.8f, 4.6f, x + 2.5f, 30.4f, 8.2f, oak, x * 0.12f));          // Ständer
            WRod(l, new(x + 1.4f, 1.4f, 1.4f), new(x + 1.4f, 18, 5.2f), 1.5f, dark);
            WRod(l, new(x + 1.4f, 14, 14), new(x + 1.4f, 24, 7.6f), 1.3f, dark);
            l.Add(Wb(x + 0.35f, 1.8f, 12.6f, x + 2.45f, 14, 15, oak, x * 0.14f));            // vorderer Pfosten am Trog
            SteamRound(l, 0, x - 0.2f, x + 3, 8, 8, 1.9f, WoIron);
            SteamRound(l, 0, x - 0.1f, x + 2.9f, FmPivotY, FmPivotZ, 1.2f, WoIron);
        }
        l.Add(Wb(1.7f, 30.4f, 4.4f, 30.3f, 31.9f, 8.4f, oak, 0.5f));                         // Holm
        // Trog: Boden, Wände, vorn höher als hinten
        l.Add(Wb(4.2f, 4.6f, 9.8f, 27.8f, 5.6f, 15.2f, oak, 0.3f));
        l.Add(Wb(4.2f, 5.6f, 14.3f, 27.8f, 12.4f, 15.2f, oak, 0.6f));
        l.Add(Wb(4.2f, 5.6f, 9.8f, 27.8f, 7, 10.5f, oak, 0.7f));
        l.Add(Wb(4.2f, 5.6f, 10.5f, 5, 12.4f, 14.3f, oak, 0.8f));
        l.Add(Wb(27, 5.6f, 10.5f, 27.8f, 12.4f, 14.3f, oak, 0.9f));
        foreach (float x in (float[])[8, 23]) l.Add(new(x, 4.4f, 15.1f, x + 1.2f, 12.6f, 15.45f, WoIron)); // Bänder
        foreach (float x in (float[])[6, 25]) l.Add(Wb(x - 0.8f, 0, 10.8f, x + 0.8f, 4.6f, 14.2f, dark, x * 0.03f));
        l.Add(new(5, 5.6f, 10.5f, 27, 7.1f, 14.3f, BlockRegistry.TileWater));
        return l;
    }

    private static List<WoolMove> FullingMoves(WoolLook look)
    {
        int oak = WoOak, dark = WoDark;
        var shaft = MainShaft(-9.4f, 0.1f, 0);
        shaft.RemoveRange(1, shaft.Count - 1); // kein Zahnrad: Die Nocken heben die Hämmer selbst
        foreach (var (x, turn) in ((float, float)[])[(-6.4f, 0), (4.2f, 90)])
            for (int k = 0; k < 2; k++) shaft.Add(new(x, 0.8f, -0.7f, x + 2.2f, 3.4f, 0.7f, WoIron, RotX: turn + k * 180));
        foreach (float x in (float[])[-10.6f, 9.8f]) SteamRound(shaft, 0, x, x + 0.8f, 0, 0, 1.75f, WoIron);
        var l = new List<WoolMove> { new(WoolGait.Turn, 16, 8, 8, 0, 0, 0.5f, 0, true, shaft) };
        for (int k = 0; k < 2; k++) // zwei schwere Hämmer an langen Stielen, sie schlagen abwechselnd
        {
            var hammer = new List<ModelBox>
            {
                Wb(-1.1f, -15.5f, -0.9f, 1.1f, 1.8f, 0.9f, oak, k * 0.3f),
                Wb(-4.4f, -18.6f, -1.5f, 4.4f, -13.6f, 2.6f, dark, k * 0.2f),                // Kopf
                Wb(-4.4f, -18.6f, 2.6f, 4.4f, -17.2f, 3.6f, dark, 0.4f),                     // gestufte Schlagfläche wendet das Tuch
                Wb(-4.4f, -17.2f, 2.6f, 4.4f, -15.6f, 3.1f, dark, 0.5f),
                new(-1.25f, -13.7f, -1.05f, 1.25f, -13, 1.05f, WoIron), new(-4.5f, -14.8f, -1.6f, -3.6f, -14, 2.7f, WoIron), new(3.6f, -14.8f, -1.6f, 4.5f, -14, 2.7f, WoIron),
            };
            SteamRound(hammer, 0, k == 0 ? -6.6f : -5.25f, k == 0 ? 5.25f : 6.6f, 0, 0, 0.6f, WoIron); // bis in die Lager der Ständer
            l.Add(new(WoolGait.Rock, 10.7f + k * 10.6f, FmPivotY, FmPivotZ + 0.6f, 0, 6, 1, k * 0.5f, false, hammer));
        }
        if (look.In != 0 || look.Out != 0)
        {
            int cloth = look.In != 0 ? WGoods(look.In, look.InHue) : WGoods(look.Out, look.OutHue);
            var wad = new List<ModelBox>();
            int folds = 3 + System.Math.Max(look.Full, look.Done);
            for (int k = 0; k < folds; k++)
                wad.Add(Wt(new(5.6f + k % 4 * 5.2f, 6.4f + k / 4 * 1.1f, 11.6f, 10.6f + k % 4 * 5.2f, 7.9f + k / 4 * 1.2f, 13.3f, cloth, Du: k * 0.27f), k * 5 - 8, k * 9 - 12, k % 2 * 8 - 4));
            l.Add(new(WoolGait.Glide, 0, 0, 0, 2, 0.35f, 1, 0.25f, false, wad));
        }
        if (look.Out != 0) // fertiger Filz hängt über dem vorderen Rand
            l.Add(new(WoolGait.Still, 0, 0, 0, 0, 0, 0, 0, false, [new(11, 12.4f, 13.9f, 21, 12.9f, 15.7f, WGoods(look.Out, look.OutHue)), new(11, 7.6f - look.Done * 0.5f, 15.45f, 21, 12.4f, 15.9f, WGoods(look.Out, look.OutHue), Dv: 0.4f)]));
        return l;
    }

    // ---------------- Ausgabe ----------------

    private static List<ModelBox> WoolFixed(WoolPart part) => part switch
    {
        WoolPart.Wheel => WheelFixed(),
        WoolPart.WeightLoom => WeightLoomFixed(),
        WoolPart.TreadleLoom => TreadleLoomFixed(),
        WoolPart.Carder => CarderFixed(),
        WoolPart.SpinFrame => SpinFrameFixed(),
        WoolPart.PowerLoom => PowerLoomFixed(),
        _ => FullingFixed(),
    };

    /// <summary>Alles, was sich bewegt oder vom Inhalt abhängt, über das ganze Gerät in Richtung 0. Das Spiel dreht es mit dem Gerät.</summary>
    public static IReadOnlyList<WoolMove> WoolMoving(WoolPart part, WoolLook look) =>
        [.. (part switch
        {
            WoolPart.Wheel => WheelMoves(look),
            WoolPart.WeightLoom => WeightLoomMoves(look),
            WoolPart.TreadleLoom => TreadleLoomMoves(look),
            WoolPart.Carder => CarderMoves(look),
            WoolPart.SpinFrame => SpinFrameMoves(look),
            WoolPart.PowerLoom => PowerLoomMoves(look),
            _ => FullingMoves(look),
        }).Select(m => m with { Boxes = SeparateThin(m.Boxes) })];

    private static readonly Dictionary<WoolPart, List<ModelBox>[]> WoolCells = [];

    /// <summary>Das Feste auf die Felder verteilt: Gerade Kästen werden an der Grenze geschnitten, schräge gehören dem Feld ihrer Mitte.</summary>
    private static List<ModelBox>[] WoolCellsOf(WoolKind kind)
    {
        lock (WoolCells)
        {
            if (WoolCells.TryGetValue(kind.Part, out var known)) return known;
            var cells = new List<ModelBox>[kind.Cells];
            for (int k = 0; k < cells.Length; k++) cells[k] = [];
            foreach (var b in SeparateThin(WoolFixed(kind.Part)))
            {
                if (b.RotX != 0 || b.RotY != 0 || b.RotZ != 0)
                {
                    var mid = Rotate(b with { Ox = 0, Oy = 0, Oz = 0 }, (b.X0 + b.X1) / 2 - b.Ox, (b.Y0 + b.Y1) / 2 - b.Oy, (b.Z0 + b.Z1) / 2 - b.Oz, false);
                    int col = System.Math.Clamp((int)((mid.X + b.Ox) / 16), 0, kind.Wide - 1), row = System.Math.Clamp((int)((mid.Y + b.Oy) / 16), 0, kind.High - 1);
                    cells[row * kind.Wide + col].Add(Moved(b, -16 * col, -16 * row, 0));
                    continue;
                }
                for (int row = 0; row < kind.High; row++)
                    for (int col = 0; col < kind.Wide; col++)
                    {
                        // was außen übersteht, bleibt beim Feld am Rand
                        float left = col == 0 ? -99 : col * 16, right = col == kind.Wide - 1 ? 999 : col * 16 + 16, low = row == 0 ? -99 : row * 16, high = row == kind.High - 1 ? 999 : row * 16 + 16;
                        float x0 = MathF.Max(b.X0, left), x1 = MathF.Min(b.X1, right), y0 = MathF.Max(b.Y0, low), y1 = MathF.Min(b.Y1, high);
                        if (x1 <= x0 || y1 <= y0) continue;
                        int hide = b.Hide | (y1 < b.Y1 ? 1 : 0) | (y0 > b.Y0 ? 2 : 0) | (x0 > b.X0 ? 16 : 0) | (x1 < b.X1 ? 32 : 0);
                        cells[row * kind.Wide + col].Add(Moved(b with { X0 = x0, X1 = x1, Y0 = y0, Y1 = y1, Hide = hide }, -16 * col, -16 * row, 0));
                    }
            }
            return WoolCells[kind.Part] = cells;
        }
    }

    public static IReadOnlyList<ModelBox>? WoolBlock(ushort id)
    {
        if (!WoolIds.Is(id)) return null;
        var s = WoolIds.Of(id);
        return WreckQuarter(WoolCellsOf(s.Kind)[s.Row * s.Kind.Wide + s.Col], s.Facing);
    }

    /// <summary>Form in Hand, Fach und am Boden: Geräte ganz, mit allem, was sich daran bewegt.</summary>
    public static IReadOnlyList<ModelBox>? WoolItem(ushort id)
    {
        if (WoolIds.Is(id))
        {
            var part = WoolIds.Of(id).Kind.Part;
            var look = part switch // mit etwas Wolle darauf, damit man sieht, wozu es gut ist
            {
                WoolPart.Wheel or WoolPart.Carder or WoolPart.SpinFrame => new WoolLook(WoolIds.Roving, 0, 2, 0, 0, 0, 8),
                WoolPart.FullingMill => new WoolLook(WoolIds.Cloth, 0, 2, 0, 0, 0, 8),
                _ => new WoolLook(WoolIds.Yarn, 0, 2, 0, 0, 0, 8),
            };
            var l = new List<ModelBox>(WoolFixed(part));
            foreach (var m in WoolMoving(part, look))
            {
                var (angle, way) = m.At(0);
                var boxes = angle == 0 ? [.. m.Boxes] : Tipped([.. m.Boxes], m.Axis == 0 ? angle : 0, m.Axis == 1 ? angle : 0, m.Axis == 2 ? angle : 0, 0, 0, 0);
                l.AddRange(boxes.Select(b => Moved(b, m.X + (m.Axis == 0 ? way : 0), m.Y + (m.Axis == 1 ? way : 0), m.Z + (m.Axis == 2 ? way : 0))));
            }
            return l;
        }
        return id switch
        {
            WoolIds.RawWool => WoolHeap(0, true),
            WoolIds.Washed => WoolHeap(0, false),
            WoolIds.Roving => RovingForm(),
            WoolIds.Yarn => YarnForm(),
            WoolIds.Cloth => ClothForm(WoolStuff.Cloth, 4),
            WoolIds.Felt => ClothForm(WoolStuff.Felt, 3),
            WoolIds.Cards => CardsForm(),
            WoolIds.Spindle => SpindleForm(),
            WoolIds.Needles => NeedlesForm(),
            WoolIds.Blanket => BlanketForm(),
            _ => null,
        };
    }

    // ---------------- Gegenstände (Mitte 8 | 8 | 8) ----------------

    /// <summary>Ein Haufen Vlies; ungewaschen flacher, mit Schmutz und Halmen darin.</summary>
    private static List<ModelBox> WoolHeap(byte hue, bool raw)
    {
        int wool = WoolTiles.Of(WoolStuff.Fibre, hue);
        var l = new List<ModelBox>();
        (float X, float Y, float Z, float R)[] lumps = raw
            ? [(8, 5.6f, 8, 4.1f), (4.6f, 5, 7.2f, 2.9f), (11.6f, 5, 8.8f, 3), (7.2f, 5, 11.4f, 2.7f), (9, 5, 4.6f, 2.8f), (8.4f, 8.2f, 8, 2.8f)]
            : [(8, 6.8f, 8, 4.3f), (5, 5.8f, 8.6f, 3.2f), (11, 5.9f, 7.4f, 3.3f), (8.4f, 5.6f, 11, 3), (7.6f, 5.7f, 5, 3), (8, 10.2f, 8.2f, 3), (10.2f, 9, 9.4f, 2.2f)];
        for (int k = 0; k < lumps.Length; k++)
        {
            var (x, y, z, r) = lumps[k];
            for (int t = 0; t < 3; t++)
                l.Add(new(x - r * 0.86f, y - r * 0.6f, z - r * 0.78f, x + r * 0.86f, y + r * 0.6f, z + r * 0.78f, wool, RotX: t * 27 - 20, RotY: k * 40 + t * 58, RotZ: t * 19 - 17, Ox: x, Oy: y, Oz: z, Du: k * 0.19f, Dv: t * 0.31f));
        }
        if (!raw) return l;
        foreach (var (x, y, z, turn) in ((float, float, float, float)[])[(6, 9.2f, 9.6f, 30), (10.6f, 8, 10.4f, -50), (4.4f, 7, 8.8f, 80), (9.4f, 10.4f, 6.6f, 10)])
            l.Add(new(x - 1.4f, y, z - 0.14f, x + 1.4f, y + 0.28f, z + 0.14f, Ck(Clutter.TileStraw), RotY: turn, RotZ: turn / 4, Ox: x, Oy: y, Oz: z)); // Halme
        foreach (var (x, y, z) in ((float, float, float)[])[(7.4f, 10.6f, 9.2f), (12, 7.4f, 9.8f), (5.2f, 7.6f, 6.4f)]) l.Add(new(x, y, z, x + 0.7f, y + 0.5f, z + 0.6f, WoDark, RotY: x * 40, Ox: x, Oy: y, Oz: z));
        return l;
    }

    /// <summary>Kardierte Wolle: drei lockere Rollen, wie sie von den Karden kommen.</summary>
    private static List<ModelBox> RovingForm()
    {
        int wool = WoolTiles.Of(WoolStuff.Fibre);
        var l = new List<ModelBox>();
        foreach (var (y, z, turn) in ((float, float, float)[])[(5.6f, 5.6f, 4), (5.6f, 10.4f, -5), (9.6f, 8, 2)])
        {
            var roll = new List<ModelBox>();
            SteamRound(roll, 0, 1.6f, 14.4f, y, z, 2.45f, wool);
            SteamRound(roll, 0, 1, 15, y, z, 1.5f, wool);
            SteamRound(roll, 0, 0.6f, 15.4f, y + 0.2f, z, 0.6f, wool);
            l.AddRange(Tipped(roll, 0, turn, 0, 8, y, z));
        }
        return l;
    }

    /// <summary>Ein Knäuel: Lagen von Garn kreuz und quer, dazu das lose Ende.</summary>
    private static List<ModelBox> YarnForm()
    {
        int yarn = WoolTiles.Of(WoolStuff.Yarn);
        var l = new List<ModelBox>();
        for (int k = 0; k < 7; k++)
            l.Add(new(8 - 4.1f, 7.6f - 3.6f, 8 - 3.5f, 8 + 4.1f, 7.6f + 3.6f, 8 + 3.5f, yarn, RotX: k * 51, RotY: k * 77, RotZ: k * 33, Ox: 8, Oy: 7.6f, Oz: 8, Du: k * 0.17f, Grain: k % 2));
        foreach (var (turn, tilt) in ((float, float)[])[(20, 25), (110, -20), (65, 60)]) // einzelne Fäden stehen ein wenig vor
            for (int s = 0; s < 8; s++)
                l.Add(new(-1.02f + 8, 7.6f + 5.05f, 7.86f, 8 + 1.98f, 7.6f + 5.4f, 8.2f, yarn, RotX: 0, RotY: turn, RotZ: tilt + s * 45, Ox: 8, Oy: 7.6f, Oz: 8));
        WRod(l, new(10.6f, 3.4f, 11), new(14.4f, 2.6f, 12.6f), 0.4f, yarn);
        WRod(l, new(14.4f, 2.6f, 12.6f), new(13.2f, 2.6f, 14.8f), 0.4f, yarn);
        return l;
    }

    /// <summary>Gefaltetes Tuch; Filz liegt in dickeren Lagen.</summary>
    private static List<ModelBox> ClothForm(WoolStuff stuff, int folds)
    {
        int tile = WoolTiles.Of(stuff);
        var l = new List<ModelBox>();
        float thick = stuff == WoolStuff.Felt ? 2.1f : 1.45f, y = 5;
        for (int k = 0; k < folds; k++)
        {
            float inset = k * 0.28f, off = k % 2 * 0.35f;
            l.Add(new(1.6f + inset, y, 3 + inset + off, 14.4f - inset, y + thick - 0.22f, 13 - inset + off, tile, Du: k * 0.21f, Dv: k * 0.13f));
            l.Add(new(1.9f + inset, y + 0.2f, 12.9f - inset + off, 14.1f - inset, y + thick - 0.45f, 13.5f - inset + off, tile, Du: k * 0.3f)); // die Falte vorn, gerundet
            y += thick;
        }
        l.Add(Wt(new(1.9f, y - 0.05f, 3.4f, 8.6f, y + thick * 0.55f, 9.4f, tile, Dv: 0.5f), rz: 4)); // eine Ecke ist aufgeschlagen
        return l;
    }

    /// <summary>Handkarden: zwei Brettchen mit Griff, dicht mit Drahthäkchen besetzt, dazwischen ein Rest Wolle.</summary>
    private static List<ModelBox> CardsForm()
    {
        List<ModelBox> One(bool up)
        {
            var l = new List<ModelBox>
            {
                Wb(2, 0, 3.4f, 14, 0.9f, 9.4f, WoOak), Wb(2.3f, -0.35f, 5.4f, 13.7f, 0, 7.4f, WoDark), new(2.5f, 0.9f, 3.8f, 13.5f, 1.45f, 9, WoTeeth),
                Wb(7.2f, 0, 9.4f, 8.8f, 0.8f, 10.6f, WoOak, 0.2f),
            };
            SteamRound(l, 2, 10.2f, 15.6f, 8, 0.4f, 0.75f, WoOak);
            SteamRound(l, 2, 14.7f, 15.9f, 8, 0.4f, 0.95f, WoOak);
            foreach (float x in (float[])[3, 8, 12.8f]) l.Add(new(x, 0.95f, 3.7f, x + 0.35f, 1.55f, 4.05f, WoIron));
            return up ? l : Tipped(l, 0, 0, 180, 8, 0, 0);
        }
        return
        [
            .. One(true).Select(b => Moved(b, 0, 5, 0)), .. Tipped([.. One(false).Select(b => Moved(b, 0, 9.4f, 0))], 0, 14, 0, 8, 9, 8),
            new(3.6f, 6.4f, 4.4f, 12.4f, 7.9f, 8.6f, WoolTiles.Of(WoolStuff.Fibre)), new(2.7f, 6.7f, 6, 13.4f, 7.5f, 9.6f, WoolTiles.Of(WoolStuff.Fibre), RotY: 8, Ox: 8, Oz: 8),
        ];
    }

    /// <summary>Handspindel, aufrecht: Stab mit Kerbe, unten der Wirtel, darüber der Anfang eines Garnkegels.</summary>
    private static List<ModelBox> SpindleForm()
    {
        int yarn = WoolTiles.Of(WoolStuff.Yarn);
        var l = new List<ModelBox>();
        SteamRound(l, 1, 0.8f, 15, 8, 8, 0.38f, WoOak);
        SteamRound(l, 1, 15, 15.5f, 8, 8, 0.55f, WoDark);
        SteamRound(l, 1, 2.6f, 3.9f, 8, 8, 2.9f, WoDark);
        SteamRound(l, 1, 2.2f, 4.3f, 8, 8, 1.8f, WoOak);
        foreach (var (y0, y1, r) in ((float, float, float)[])[(4.3f, 5.2f, 1.9f), (5.2f, 6.6f, 1.6f), (6.6f, 7.8f, 1.15f), (7.8f, 8.8f, 0.75f)]) SteamRound(l, 1, y0, y1, 8, 8, r, yarn);
        WRod(l, new(8.6f, 8.4f, 8), new(8.3f, 14.8f, 8.3f), 0.24f, yarn);
        return l;
    }

    private static List<ModelBox> NeedlesForm()
    {
        var l = new List<ModelBox>();
        foreach (float side in (float[])[-1, 1])
        {
            var needle = new List<ModelBox>();
            SteamRound(needle, 1, 0.8f, 14, 8, 8 + side * 0.45f, 0.34f, Ck(Clutter.TileBone));
            SteamRound(needle, 1, 0, 0.9f, 8, 8 + side * 0.45f, 0.24f, Ck(Clutter.TileBone));
            SteamRound(needle, 1, 14, 15.2f, 8, 8 + side * 0.45f, 0.8f, Ck(Clutter.TileBone));
            l.AddRange(Tipped(needle, 0, 0, side * 24, 8, 6, 8));
        }
        return l;
    }

    /// <summary>Wolldecke, gefaltet und mit zwei Streifen am Rand.</summary>
    private static List<ModelBox> BlanketForm()
    {
        int cloth = WoolTiles.Of(WoolStuff.Cloth), band = WoolTiles.Of(WoolStuff.Rib);
        var l = new List<ModelBox>();
        for (int k = 0; k < 3; k++)
        {
            float y = 3.6f + k * 2.7f, i = k * 0.22f;
            l.Add(new(0.8f + i, y, 2.4f + i, 15.2f - i, y + 2.45f, 13.2f - i, cloth, Du: k * 0.3f));
            l.Add(new(1 + i, y + 0.3f, 13 - i, 15 - i, y + 2.15f, 13.9f - i, cloth, Du: k * 0.2f));
            foreach (float x in (float[])[2.6f, 4.4f, 11.2f, 13]) l.Add(new(x, y - 0.06f, 2.3f + i, x + 1, y + 2.51f, 13.98f - i, band));
        }
        for (int k = 0; k < 9; k++) l.Add(new(1.5f + k * 1.5f, 2.9f, 13.6f, 1.9f + k * 1.5f, 5.6f, 14.05f, band)); // Fransen
        return l;
    }

    /// <summary>
    /// Wolldecke auf dem Bett, über zwei Blöcke ab dem Fußende (Ursprung: Mitte des Fußteils, Liegefläche; −Z zeigt zum Kopfende): liegt auf, fällt an den Seiten herunter,
    /// ist oben umgeschlagen.
    /// </summary>
    public static IReadOnlyList<ModelBox> BedBlanket(byte hue)
    {
        int cloth = WoolTiles.Of(WoolStuff.Cloth, hue), band = WoolTiles.Of(WoolStuff.Rib, hue);
        const float from = -13.5f, to = 7.5f, half = 7.5f;
        var l = new List<ModelBox>
        {
            new(-half, 0.1f, from, half, 1, to, cloth),
            new(-half - 0.55f, -2.6f, from, -half + 0.05f, 0.95f, to, cloth, Du: 0.3f), new(half - 0.05f, -2.6f, from, half + 0.55f, 0.95f, to, cloth, Du: 0.6f),
            new(-half, -2.6f, to - 0.05f, half, 0.95f, to + 0.5f, cloth, Dv: 0.4f),
            new(-half - 0.62f, 0.95f, from - 0.3f, half + 0.62f, 1.7f, from + 3, cloth, Dv: 0.2f), // Umschlag
            new(-5.8f, 0.9f, -6, -1.2f, 1.18f, 5.6f, cloth, RotY: 4, Dv: 0.35f), new(1.4f, 0.9f, -8, 4.4f, 1.24f, 3, cloth, RotY: -6, Dv: 0.15f), // Falten
        };
        foreach (float z in (float[])[4.2f, 5.7f]) l.Add(new(-half - 0.6f, -2.65f, z, half + 0.6f, 1.06f, z + 0.8f, band));
        return SeparateThin(l);
    }
}
