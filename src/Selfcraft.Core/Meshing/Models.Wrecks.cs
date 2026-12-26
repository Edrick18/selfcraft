using Selfcraft.Core.Gen;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Trümmer der Ruinen (<see cref="Wrecks"/>): jede Form ist dem heilen Stück nachgebaut und dann kaputt gemacht. Es fehlen Teile, anderes ist gebrochen,
/// abgerutscht oder liegt daneben, damit man schon von weitem sieht, dass nichts mehr geht. Maschinen sind um die Blockmitte gebaut (vorn ist −Z wie bei
/// ihren Vorbildern), Öfen, Fässer und Steine in Blockpixeln mit der Vorderseite nach Süden, Wellen, Räder und Rohre längs Z.
/// </summary>
public static partial class Models
{
    private static readonly int WkPlate = Wrecks.Tile(Wrecks.TilePlate), WkCast = Wrecks.Tile(Wrecks.TileCast), WkFlakes = Wrecks.Tile(Wrecks.TileFlakes),
        WkWood = Wrecks.Tile(Wrecks.TileWood), WkButt = Wrecks.Tile(Wrecks.TileButt), WkMossy = Wrecks.Tile(Wrecks.TileMossy), WkMoss = Wrecks.Tile(Wrecks.TileMoss),
        WkStone = Wrecks.Tile(Wrecks.TileMillstone), WkClay = Wrecks.Tile(Wrecks.TileClay), WkBrick = Wrecks.Tile(Wrecks.TileBrick), WkBelt = Wrecks.Tile(Wrecks.TileBelt),
        WkBrass = Wrecks.Tile(Wrecks.TileVerdigris), WkCloth = Wrecks.Tile(Wrecks.TileCloth), WkFace = Wrecks.Tile(Wrecks.TileMillface);

    private static IReadOnlyList<ModelBox> Wreck(ushort id)
    {
        int turn = Wrecks.TurnOf(id), look = Wrecks.LookOf(id);
        return Wrecks.EntryOf(id)!.Kind switch
        {
            WreckKind.SteamEngine => WreckQuarter(FromMiddle(WreckEngine()), turn + 2),
            WreckKind.Sawmill => WreckQuarter(FromMiddle(WreckSawmill()), turn + 2),
            WreckKind.WireDrawer => WreckQuarter(FromMiddle(WreckWireDrawer()), turn + 2),
            WreckKind.Millstone => Faced(WreckQuarter(WreckMill(), turn)),
            WreckKind.Axle => AlongAxis(WreckAxle(look, turn == 1), turn),
            WreckKind.Gear => WreckQuarter(FromMiddle(WreckGear(look == 0)), turn + 2),
            WreckKind.LargeGear => AlongAxis(WreckLargeGear(), 1),
            WreckKind.WaterWheel => AlongAxis(WreckWaterWheel(), turn * 2),
            WreckKind.WindHub => WreckQuarter(FromMiddle(WreckWindHub()), turn),
            WreckKind.Conveyor => WreckQuarter(WreckConveyor(look), turn),
            WreckKind.Pipe => AlongAxis(WreckPipe(look), turn),
            WreckKind.Rail => WreckQuarter(WreckRail(look), turn + 1),
            WreckKind.Barrel => WreckQuarter(look == 0 ? WreckBarrelStanding() : WreckBarrelLying(), turn),
            WreckKind.Forge => WreckQuarter(WreckForge(), turn),
            WreckKind.ClayOven => WreckQuarter(WreckClayOven(), turn),
            _ => WreckQuarter(WreckAnvilBlock(), turn),
        };
    }

    // ---------------- Bausteine ----------------

    /// <summary>
    /// Kippt und verschiebt einen Kasten, auch einen schon gedrehten: erst um X, dann um Y, dann um Z um den Punkt (ox, oy, oz), danach um (dx, dy, dz). Kanten und
    /// Maserung wandern mit.
    /// </summary>
    private static ModelBox Moved(ModelBox b, float rx, float ry, float rz, float ox, float oy, float oz, float dx = 0, float dy = 0, float dz = 0)
    {
        bool turned = b.RotX != 0 || b.RotY != 0 || b.RotZ != 0;
        if (!turned) b = b with { Ox = ox, Oy = oy, Oz = oz }; // ungedreht ist der Drehpunkt frei
        (float X, float Y, float Z) whole((float X, float Y, float Z) v) => Rotate(new ModelBox(0, 0, 0, 0, 0, 0, 0, RotX: rx, RotY: ry, RotZ: rz), v.X, v.Y, v.Z, false);
        (float X, float Y, float Z) own(float x, float y, float z) => Rotate(b with { Ox = 0, Oy = 0, Oz = 0 }, x, y, z, false);
        var p = whole((b.Ox - ox, b.Oy - oy, b.Oz - oz));
        float px = p.X + ox + dx, py = p.Y + oy + dy, pz = p.Z + oz + dz;
        // die gemeinsame Drehung wieder in drei Winkel zerlegen: wohin X, Y und Z zusammen zeigen
        var (ex, ey, ez) = (whole(own(1, 0, 0)), whole(own(0, 1, 0)), whole(own(0, 0, 1)));
        const float deg = 180 / MathF.PI;
        float a, c, turn = MathF.Asin(System.Math.Clamp(-ex.Z, -1, 1)) * deg;
        if (MathF.Abs(ex.Z) > 0.99999f) (a, c) = (MathF.Atan2(-ez.Y, ey.Y) * deg, 0);
        else (a, c) = (MathF.Atan2(ey.Z, ez.Z) * deg, MathF.Atan2(ex.Y, ex.X) * deg);
        return b with
        {
            X0 = b.X0 + px - b.Ox, X1 = b.X1 + px - b.Ox, Y0 = b.Y0 + py - b.Oy, Y1 = b.Y1 + py - b.Oy, Z0 = b.Z0 + pz - b.Oz, Z1 = b.Z1 + pz - b.Oz,
            Ox = px, Oy = py, Oz = pz, RotX = a, RotY = turn, RotZ = c,
        };
    }

    /// <summary>Kippt und verschiebt eine ganze Gruppe wie <see cref="Moved"/> einen Kasten.</summary>
    private static List<ModelBox> Tipped(List<ModelBox> list, float rx, float ry, float rz, float ox, float oy, float oz, float dx = 0, float dy = 0, float dz = 0) =>
        [.. list.Select(b => Moved(b, rx, ry, rz, ox, oy, oz, dx, dy, dz))];

    /// <summary>Um Viertel im Uhrzeigersinn um die Blockmitte (Norden wird Osten). Gerade Kästen tauschen nur ihre Kanten und bleiben genau im Raster.</summary>
    private static List<ModelBox> WreckQuarter(List<ModelBox> list, int turns)
    {
        turns &= 3;
        return turns == 0 ? list : [.. list.Select(b => b is { RotX: 0, RotY: 0, RotZ: 0 } ? Quarters([b], turns)[0] : Moved(b, 0, -90 * turns, 0, 8, 8, 8))];
    }

    /// <summary>Um die Blockmitte gebaut, jetzt in Blockpixeln.</summary>
    private static List<ModelBox> FromMiddle(List<ModelBox> list) => [.. list.Select(b => b with
    {
        X0 = b.X0 + 8, X1 = b.X1 + 8, Y0 = b.Y0 + 8, Y1 = b.Y1 + 8, Z0 = b.Z0 + 8, Z1 = b.Z1 + 8, Ox = b.Ox + 8, Oy = b.Oy + 8, Oz = b.Oz + 8,
    })];

    /// <summary>Um die Blockmitte längs Z gebaut; das Ende bei +Z zeigt danach nach +X, +Y oder +Z (0, 1, 2).</summary>
    private static List<ModelBox> AlongAxis(List<ModelBox> list, int axis) =>
        FromMiddle(axis == 2 ? list : Tipped(list, axis == 1 ? -90 : 0, axis == 0 ? 90 : 0, 0, 0, 0, 0));

    /// <summary>Morsches Holz: Die Maserung läuft längs der längsten Kante (oder längs <paramref name="grain"/>), jedes Stück zeigt eine andere Stelle der Kachel.</summary>
    private static ModelBox Rotten(float x0, float y0, float z0, float x1, float y1, float z1, int tile = -1, int grain = -1)
    {
        float dx = x1 - x0, dy = y1 - y0, dz = z1 - z0;
        if (grain < 0) grain = dx >= dy && dx >= dz ? 0 : dy >= dz ? 1 : 2;
        int at = (int)(x0 * 10 + z1 * 7), up = (int)(y0 * 10 + z0 * 3);
        return new(x0, y0, z0, x1, y1, z1, tile < 0 ? WkWood : tile, WkButt, Grain: grain, Du: (float)Hashing.Unit(14300, at, up, 1), Dv: (float)Hashing.Unit(14300, at, up, 2));
    }

    /// <summary>Rundholz oder Rohr wie <see cref="SteamRound"/>, die Maserung längs der Achse.</summary>
    private static void WreckRound(List<ModelBox> list, int axis, float a0, float a1, float cu, float cv, float r, int tile, int end = -1)
    {
        int from = list.Count;
        SteamRound(list, axis, a0, a1, cu, cv, r, tile);
        for (int i = from; i < list.Count; i++)
        {
            float b0 = i % 2 * 0.07f; // die Stirnflächen liegen sonst alle in einer Ebene
            var b = list[i] with { Grain = axis, EndTile = end };
            b = axis switch { 0 => b with { X0 = b.X0 + b0, X1 = b.X1 - b0 }, 1 => b with { Y0 = b.Y0 + b0, Y1 = b.Y1 - b0 }, _ => b with { Z0 = b.Z0 + b0, Z1 = b.Z1 - b0 } };
            if (end >= 0 && a1 - a0 <= 2 * r) b = axis == 1 ? b with { TopTile = end } : b; // kurze Stücke: die längste Kante ist nicht mehr die Achse
            list[i] = b;
        }
    }

    /// <summary>Ein loser Ziegel oder Brocken, der auf der Höhe <paramref name="y"/> liegt, verdreht und etwas gekippt.</summary>
    private static ModelBox Rubbled(float x, float y, float z, float dx, float dy, float dz, int tile, float yaw, float roll = 0)
    {
        var b = new ModelBox(x - dx / 2, y, z - dz / 2, x + dx / 2, y + dy, z + dz / 2, tile, Du: (float)Hashing.Unit(14301, (int)(x * 10), (int)(z * 10), 1),
            Dv: (float)Hashing.Unit(14301, (int)(x * 10), (int)(z * 10), 2));
        return Moved(b, 0, yaw, roll, x, y, z);
    }

    /// <summary>Moospolster auf einer Fläche, in der Mitte etwas höher.</summary>
    private static void Mossed(List<ModelBox> list, float x0, float y, float z0, float x1, float z1, float high = 0.7f)
    {
        float ix = (x1 - x0) * 0.2f, iz = (z1 - z0) * 0.22f;
        list.Add(new(x0, y - 0.15f, z0 + iz, x1, y + high * 0.6f, z1 - iz * 0.6f, WkMoss));
        list.Add(new(x0 + ix, y - 0.15f, z0, x1 - ix * 0.7f, y + high * 0.72f, z1, WkMoss));
        list.Add(new(x0 + ix * 1.3f, y, z0 + iz * 1.3f, x1 - ix * 1.4f, y + high, z1 - iz * 1.2f, WkMoss));
    }

    /// <summary>
    /// Eine Daube (oder Wandplatte) auf der Seite +Z der senkrechten Achse durch (8, 8), von Höhe <paramref name="y0"/> und Halbmesser <paramref name="r0"/> nach
    /// <paramref name="y1"/>, <paramref name="r1"/>, danach um <paramref name="turn"/> Grad um die Achse gedreht.
    /// </summary>
    private static ModelBox Stave(float y0, float r0, float y1, float r1, float half, float thick, float turn, int tile)
    {
        float len = MathF.Sqrt((y1 - y0) * (y1 - y0) + (r1 - r0) * (r1 - r0)), lean = MathF.Atan2(r1 - r0, y1 - y0) * 180 / MathF.PI;
        var b = Rotten(8 - half, y0, 8 + r0 - thick / 2, 8 + half, y0 + len, 8 + r0 + thick / 2, tile, 1) with { Du = turn / 360, Dv = turn / 97 };
        return Moved(Moved(b, lean, 0, 0, 8, y0, 8 + r0), 0, turn, 0, 8, 0, 8);
    }

    /// <summary>Ein Stück Reif aus Bandeisen um die senkrechte Achse durch (8, 8).</summary>
    private static ModelBox HoopPiece(float y0, float y1, float r, int count, int k) =>
        Moved(new ModelBox(8 - r * MathF.Tan(MathF.PI / count) - 0.1f, y0, 8 + r - 0.2f, 8 + r * MathF.Tan(MathF.PI / count) + 0.1f, y1, 8 + r + 0.25f, WkCast), 0, k * 360f / count, 0, 8, 0, 8);

    // ---------------- Dampfmaschine ----------------

    /// <summary>
    /// Der Kessel ist aufgeplatzt und zur Seite gesackt, man sieht hinein; die Feuertür hängt an einer Angel, der Schornstein ist abgebrochen und liegt daneben, der
    /// Zylinder ist vom Sattel gerutscht, dem Schwungrad fehlen Stücke, und es lehnt am Kessel.
    /// </summary>
    private static List<ModelBox> WreckEngine()
    {
        var l = new List<ModelBox>
        {
            new(-7, -8, -2.6f, 7, -6.2f, 4.5f, WkBrick), // Sockel, eine Ecke ist weggebrochen
            new(-7, -8, -7, 1.6f, -6.4f, -2.6f, WkBrick),
            Rubbled(3.6f, -8, -4.4f, 3, 1.5f, 1.7f, WkBrick, 24), Rubbled(6, -8, -6.4f, 3, 1.5f, 1.7f, WkBrick, -38, 9), Rubbled(3, -8, -7, 1.8f, 1.2f, 1.5f, WkBrick, 60),
            new(1.8f, -8, -5.6f, 7.4f, -7.7f, -2.6f, WkFlakes), new(-6.4f, -6.5f, -6.6f, 0.8f, -6.1f, -3, WkFlakes),
        };

        // Kessel aus einzelnen Blechen um (0, −1): vorn oben fehlen zwei, eines ist aufgebogen
        var k = new List<ModelBox> { new(-3, -4.9f, -6.3f, 3, -3.4f, 3.9f, OvSoot), new(-2.2f, -3.5f, -5.6f, 1.4f, -2.8f, 2, WkFlakes) };
        const float r = 4.5f, half = 1.93f;
        for (int i = 0; i < 8; i++)
        foreach (var (z0, z1, front) in new (float, float, bool)[] { (-7f, -1.4f, true), (-1.4f, 4.5f, false) })
        {
            if (front && i is 0 or 7) continue;
            k.Add(new(-half, r - 1.7f, z0, half, r - 1, z1, WkPlate, RotZ: i * 45, Oy: -1, Du: i * 0.31f, Dv: front ? 0.4f : 0));
        }
        k.Add(Moved(new(-half, 2.8f, -6.4f, half, 3.4f, -2.2f, WkPlate), -34, 0, 8, 0, 2.8f, -2, 0, 0.3f, 0.4f)); // aufgebogen
        k.Add(Moved(new(3, 1, -6.6f, 5.4f, 1.6f, -4.4f, WkPlate), 14, 20, -34, 4, 1, -5)); // abgerissener Fetzen
        SteamRound(k, 2, 3.7f, 4.3f, 0, -1, 4.2f, WkPlate);
        // Kesselboden mit der Feuertür: oben ausgebrochen
        k.Add(new(-4.2f, -2.9f, -6.9f, 4.2f, 0.9f, -6.2f, WkPlate));
        k.Add(new(-1.9f, -5.2f, -6.95f, 1.9f, 1.6f, -6.25f, WkPlate));
        k.Add(new(-4.1f, -2.8f, -6.85f, 1.9f, 0.6f, -6.3f, WkPlate, RotZ: 45, Oy: -1));
        k.Add(new(-1.7f, -3.9f, -7.1f, 1.7f, -0.5f, -6.8f, OvSoot));
        k.Add(new(-2.4f, -4.6f, -7.5f, 2.4f, -3.9f, -6.9f, WkBrass));
        k.Add(new(-2.4f, -3.9f, -7.5f, -1.7f, 0.2f, -6.9f, WkBrass));
        k.Add(new(1.7f, -3.9f, -7.5f, 2.4f, -1.4f, -6.9f, WkBrass));
        k.Add(Moved(new(-5.2f, -4, -7.7f, -1.9f, -0.4f, -7.2f, WkCast), 0, -52, 15, -2, -3.8f, -7.4f)); // die Tür
        // Bänder: das hintere hält noch, vom vorderen ist die Hälfte ab
        for (int i = 0; i < 8; i++)
        {
            k.Add(new(-2, r - 1.05f, 2.7f, 2, r - 0.7f, 3.5f, WkBrass, RotZ: i * 45, Oy: -1));
            if (i is 2 or 3 or 4 or 5) k.Add(new(-2, r - 1.05f, -5.9f, 2, r - 0.7f, -5.1f, WkBrass, RotZ: i * 45, Oy: -1));
        }
        k.Add(Moved(new(-2, 3.4f, -5.9f, 2, 3.8f, -5.1f, WkBrass), 0, 12, 0, 0, 0, 0, -5.4f, -4.4f, 0.4f));
        // Stumpf des Schornsteins, Dom ohne Ventil
        SteamRound(k, 1, 1, 3.6f, -2.6f, 1, 1.4f, WkBrass, top: OvSoot);
        k.Add(new(-3.6f, 3.4f, 0.4f, -3, 4.5f, 1.6f, WkBrass));
        Mossed(k, -1.6f, 3.5f, 0.2f, 1.9f, 3.9f, 0.9f);
        Mossed(k, -4.5f, 1.2f, 1.6f, -2.6f, 4.2f, 0.8f);
        l.AddRange(Tipped(k, 4, 3, -9, 0, -5.6f, 0));

        // Zylinder vom Sattel gerutscht, der hintere Deckel fehlt
        var c = new List<ModelBox>();
        SteamRound(c, 2, -2, 2.4f, 0, 0, 1.75f, WkCast, end: OvSoot);
        SteamRound(c, 2, -2.5f, -2, 0, 0, 2.05f, WkBrass);
        c.Add(new(1.6f, -1, -1, 3, 0.8f, 1.6f, WkCast));
        c.Add(new(-0.4f, -0.4f, -5.6f, 0.4f, 0.4f, -2.2f, WkCast)); // Kolbenstange
        l.AddRange(Tipped(c, -17, 34, -14, 0, 0, 0, 3.1f, 3.6f, 0.6f));

        // Schornstein liegt links auf dem Sockel, die Kappe ist abgefallen
        var s = new List<ModelBox>();
        SteamRound(s, 2, -7.3f, -0.4f, 0, 0, 1.3f, WkCast, end: OvSoot);
        SteamRound(s, 2, -5.4f, -4.7f, 0, 0, 1.7f, WkBrass);
        l.AddRange(Tipped(s, 5, -9, 0, 0, 0, -4, -6.2f, -5, 0.3f));
        SteamRound(l, 1, -6.2f, -5.2f, -6, 2.6f, 1.75f, WkCast, top: OvSoot);

        // Schwungrad: zwei Felgen und eine Speiche fehlen
        var w = new List<ModelBox>();
        for (int i = 0; i < 8; i++)
            if (i is not (1 or 2)) w.Add(new(-0.65f, 3.4f, -1.95f, 0.65f, 4.5f, 1.95f, WkCast, RotX: i * 45));
        w.Add(new(-0.35f, -3.6f, -0.5f, 0.35f, 3.6f, 0.5f, WkCast));
        w.Add(new(-0.35f, -0.5f, -3.6f, 0.35f, 0.5f, 1, WkCast));
        w.Add(new(-0.35f, -0.5f, -3.6f, 0.35f, 0.5f, 3.6f, WkCast, RotX: 45));
        w.Add(new(-0.75f, -1.3f, -1.3f, 1, 1.3f, 1.3f, WkCast));
        l.AddRange(Tipped(w, 25, 0, 13, 0, 0, 0, 6.5f, -3.2f, 0.9f));
        l.Add(Moved(new(-0.65f, 0, -1.95f, 0.65f, 1.1f, 1.95f, WkCast), 0, 62, 0, 0, 0, 0, 5.2f, -7.9f, -6.2f)); // ein Stück Felge
        l.Add(new(7.2f, -8, -0.8f, 8, -4.4f, 1.4f, WkCast)); // Rest vom Lagerbock
        l.Add(new(-8, -3.6f, 0.4f, -7.3f, 0.6f, 4.4f, WkCast, RotZ: -16, Ox: -8, Oy: -3.6f)); // Flansch vom Speiserohr
        Mossed(l, 1.6f, -6.2f, 2.2f, 6.6f, 4.6f, 0.9f);
        Mossed(l, -7.2f, -6.4f, -7.2f, -4.4f, -5, 0.8f);
        return l;
    }

    // ---------------- Fass ----------------

    /// <summary>Höhe jeder der zwölf Dauben des stehenden Fasses; wo das Fass geborsten ist, fehlen sie oder sind sie abgebrochen.</summary>
    private static readonly float[] StaveTops = [6.2f, 3.4f, 8.8f, 13.4f, 13.9f, 13.2f, 11.4f, 13.8f, 13.5f, 9.6f, 13.7f, 0];

    /// <summary>Steht noch, aber vorn geborsten: Dauben fehlen oder klaffen auseinander, der obere Reif ist gerissen und abgerutscht, innen wächst Moos.</summary>
    private static List<ModelBox> WreckBarrelStanding()
    {
        var l = new List<ModelBox>();
        for (int k = 0; k < 12; k++)
        {
            float top = StaveTops[k], turn = k * 30;
            if (top <= 0) continue;
            bool loose = k is 1 or 2; // diese sind nach außen gefallen
            int tile = k % 4 == 3 ? WkMossy : WkWood;
            if (loose)
            {
                l.Add(Stave(0, 5.6f, top, 5.6f + top * 0.42f, 1.5f, 0.9f, turn, tile));
                continue;
            }
            float belly = System.Math.Min(top, 7);
            l.Add(Stave(0, 5, belly, 5 + belly / 7, 1.56f, 0.9f, turn, tile));
            if (top <= 7) { l.Add(Moved(Stave(belly, 5.9f, belly + 1.5f, 6, 0.5f, 0.6f, turn, tile), 0, 5, 0, 8, 0, 8)); continue; }
            l.Add(Stave(7, 6, top, 6 - (top - 7) / 7 * 0.95f, 1.56f, 0.9f, turn, tile));
            if (top < 13) l.Add(Moved(Stave(top - 0.3f, 5.7f, top + 1.7f, 5.4f, 0.55f, 0.55f, turn, tile), 0, -6, 0, 8, 0, 8)); // Splitter
        }
        // Reifen: der untere hält, nur vorn fehlt ein Stück; der obere ist gerissen und schief abgerutscht
        for (int k = 0; k < 12; k++) if (k is not (0 or 1 or 11)) l.Add(HoopPiece(2, 3.3f, 5.8f, 12, k));
        var hoop = new List<ModelBox>();
        for (int k = 3; k < 11; k++) hoop.Add(HoopPiece(9, 10.2f, 6.25f, 12, k));
        l.AddRange(Tipped(hoop, 0, 0, 7, 8, 9.6f, 8));
        l.Add(Moved(HoopPiece(9, 10.2f, 6.25f, 12, 1), 0, 0, 0, 8, 9, 8, 0.9f, -7.6f, 0.4f));
        // Boden, darauf Erde und Moos, eine Daube ist hineingefallen, eine liegt davor
        l.Add(Rotten(3.6f, 0.6f, 4.4f, 12.4f, 1.4f, 11.6f, WkMossy, 0));
        l.Add(Rotten(4.6f, 0.6f, 3.4f, 11.4f, 1.45f, 12.6f, WkMossy, 0));
        Mossed(l, 4.4f, 1.4f, 4, 11, 10.6f, 1.5f);
        l.Add(Moved(Rotten(-1.4f, 0, -0.4f, 1.4f, 11.5f, 0.4f), -38, 18, 0, 0, 0, 0, 9.6f, 1.6f, 11.2f));
        l.Add(Moved(Rotten(-4.6f, 0, -1.4f, 4.6f, 0.9f, 1.4f, WkMossy), 0, 24, 2, 0, 0, 0, 5.4f, 0, 14.2f));
        return l;
    }

    /// <summary>Umgekippt und oben eingefallen: Man sieht durch die Lücke hinein; der Deckel ist halb heraus, ein Reif liegt daneben.</summary>
    private static List<ModelBox> WreckBarrelLying()
    {
        var b = new List<ModelBox>(); // stehend gebaut, die Seite k = 6 zeigt danach nach oben
        for (int k = 0; k < 12; k++)
        {
            int tile = k is 4 or 8 or 9 ? WkMossy : WkWood;
            if (k is 6 or 7) continue;
            float top = k is 5 ? 5.2f : k is 8 ? 10.4f : 13.6f;
            b.Add(Stave(0, 5, System.Math.Min(top, 7), 5 + System.Math.Min(top, 7) / 7, 1.56f, 0.9f, k * 30, tile));
            if (top > 7) b.Add(Stave(7, 6, top, 6 - (top - 7) / 7 * 0.95f, 1.56f, 0.9f, k * 30, tile));
        }
        for (int k = 0; k < 12; k++)
        {
            if (k is not (6 or 7)) b.Add(HoopPiece(1.8f, 3.1f, 5.8f, 12, k));
            if (k is not (5 or 6 or 7 or 8)) b.Add(HoopPiece(10.2f, 11.5f, 5.95f, 12, k));
        }
        b.Add(Rotten(3.4f, 0.8f, 4.2f, 7.3f, 1.6f, 11.8f, -1, 2)); // Boden, ein Brett fehlt
        b.Add(Rotten(9.6f, 0.8f, 4.4f, 12.4f, 1.6f, 11.6f, -1, 2));
        var l = Tipped(b, 90, 0, 0, 8, 7, 8, 0, -1.6f, 0.2f);
        l = Tipped(l, 0, 0, 6, 8, 0, 8);
        // zwei Dauben sind hineingefallen, ein Stück Deckel lehnt vorn, Moos innen und oben
        l.Add(Moved(Rotten(-1.4f, 0, -6, 1.4f, 0.8f, 6), 9, 14, 12, 0, 0, 0, 7.4f, 2, 7.6f));
        l.Add(Moved(Rotten(-1.4f, 0, -4, 1.4f, 0.8f, 4, WkMossy), -24, -20, -8, 0, 0, 0, 9.4f, 4.2f, 9));
        l.Add(Moved(Rotten(-4, 0, -0.4f, 1.6f, 6.4f, 0.4f, -1, 1), 18, -12, 0, 0, 0, 0, 10, 0, 14.6f));
        Mossed(l, 5, 1.6f, 2.6f, 11, 9.6f, 1.3f);
        l.Add(Rubbled(3.2f, 0, 14.6f, 4.4f, 0.4f, 1.2f, WkCast, -32));
        return l;
    }

    // ---------------- Mahlstein ----------------

    /// <summary>
    /// Bruchstück einer runden Steinscheibe um (8, 8), aus Streifen von einem Pixel, damit das Rund und das Auge zu sehen sind. Weggebrochen ist, was in Richtung
    /// (<paramref name="nx"/>, <paramref name="nz"/>) weiter als <paramref name="keep"/> von der Mitte liegt, mit zackiger Kante. Oben und unten die Mahlfläche.
    /// </summary>
    private static List<ModelBox> StonePiece(float r, float eye, float thick, float nx, float nz, float keep, int seed)
    {
        var l = new List<ModelBox>();
        for (float z = -r; z < r - 0.01f; z++)
        {
            float mid = z + 0.5f, half = MathF.Sqrt(r * r - mid * mid), x0 = -half, x1 = half;
            float jag = ((float)Hashing.Unit(14310, seed, (int)(z + 8), 1) - 0.5f) * 1.5f;
            if (nx > 0.01f) x1 = System.Math.Min(x1, (keep - nz * mid) / nx + jag);
            else if (nx < -0.01f) x0 = System.Math.Max(x0, (keep - nz * mid) / nx + jag);
            else if (nz * mid > keep) continue;
            float hole = MathF.Abs(mid) < eye ? MathF.Sqrt(eye * eye - mid * mid) : 0;
            foreach (var (a, b) in hole > 0 ? new (float, float)[] { (x0, System.Math.Min(x1, -hole)), (System.Math.Max(x0, hole), x1) } : [(x0, x1)])
                if (b - a > 0.3f) l.Add(new(8 + a, 0, 8 + z, 8 + b, thick, 8 + z + 1, WkStone, TopTile: WkFace));
        }
        return l;
    }

    /// <summary>Das Bild der Mahlfläche sitzt um die Mitte des Steins, wohin er auch gerutscht ist (sein Drehpunkt ist die Mitte).</summary>
    private static List<ModelBox> Faced(List<ModelBox> list) => [.. list.Select(b => b.TopTile == WkFace ? b with { Du = (8 - b.Ox) / 16, Dv = (8 - b.Oz) / 16 } : b)];

    /// <summary>
    /// Der Stein ist mitten durchgebrochen: Die hintere Hälfte liegt noch auf dem morschen Rahmen, die vordere ist heruntergerutscht und lehnt daran, die Mahlfläche
    /// mit ihren Furchen nach vorn. Im Auge steckt noch der Rest der Eisenspindel; Trichter und Bottich sind weg.
    /// </summary>
    private static List<ModelBox> WreckMill()
    {
        var l = new List<ModelBox>();
        // der Rahmen: drei Beine, vom vierten nur ein Stumpf, zwei lange und zwei kurze Balken
        l.Add(Rotten(1.2f, 0, 0.6f, 3.2f, 4, 2.6f));
        l.Add(Rotten(12.8f, 0, 0.6f, 14.8f, 4, 2.6f, WkMossy));
        l.Add(Rotten(1.2f, 0, 6.4f, 3.2f, 4, 8.4f, WkMossy));
        l.Add(Moved(Rotten(12.8f, 0, 6.2f, 14.6f, 2.2f, 8), 0, 0, -7, 13.7f, 0, 7));
        l.Add(Rotten(0.4f, 3.8f, 0.9f, 15.6f, 5.2f, 2.4f));
        l.Add(Moved(Rotten(0.6f, 3.7f, 6.7f, 13.4f, 5.1f, 8.2f), 0, 0, -3, 1, 4, 7.4f));
        l.Add(Rotten(3.6f, 3.9f, 0.2f, 5, 5.1f, 8.8f, WkMossy, 2));
        l.Add(Rotten(10.8f, 3.85f, 0.3f, 12.2f, 5.05f, 6.4f, -1, 2));
        // die Hälfte, die liegen blieb
        l.AddRange(Tipped(StonePiece(7, 1.7f, 2.8f, 0.24f, 0.97f, 0.7f, 1), 1.5f, 0, -2, 8, 0, 8, 0, 5.4f, -0.3f));
        // die andere, gut zwei Drittel mit dem ganzen Auge, lehnt vorn daran
        l.AddRange(Tipped(StonePiece(6.8f, 1.7f, 2.6f, -0.78f, -0.62f, 3.1f, 2), 63, 12, 4, 8, 0, 8, 1, 6.2f, 2.5f));
        // Spindel und Brocken
        l.Add(Moved(new(-0.6f, 0, -0.6f, 0.6f, 6.4f, 0.6f, WkCast), 7, 20, -13, 0, 0, 0, 7.8f, 4, 6.9f));
        l.Add(Rubbled(2.4f, 0, 11.6f, 3, 1.5f, 2.2f, WkStone, 28));
        l.Add(Rubbled(3.4f, 0, 14.2f, 1.7f, 1, 1.4f, WkStone, 64));
        l.Add(Moved(Rotten(-3.6f, 0, -0.6f, 3.6f, 1, 0.6f), 0, 62, 0, 0, 0, 0, 1.6f, 0, 10.4f));
        Mossed(l, 2.4f, 8.1f, 2.4f, 6.2f, 5.6f, 0.8f);
        Mossed(l, 9.4f, 7.9f, 1.4f, 12.4f, 3.8f, 0.7f);
        Mossed(l, 4.2f, 0, 13.6f, 8.6f, 15.8f, 1.1f);
        return l;
    }

    // ---------------- Sägewerk und Drahtzieherei ----------------

    /// <summary>Ein Bein ist weggebrochen, der halbe Tisch ist abgesackt, das Blatt schief, rostig und angebrochen; der letzte Stamm ist heruntergerollt und fault.</summary>
    private static List<ModelBox> WreckSawmill()
    {
        var l = new List<ModelBox>
        {
            Rotten(-7, -8, 3.1f, -5.6f, 4.6f, 4.5f), Rotten(5.6f, -8, 3.1f, 7, 2.4f, 4.5f), Rotten(-7, -8, -7, -5.6f, 3.4f, -5.6f, WkMossy),
            Rotten(5.6f, -8, -7, 7, -4.8f, -5.6f), // das abgebrochene Bein
            Moved(Rotten(-0.6f, 0, -0.6f, 0.6f, 6.4f, 0.6f), 0, 30, 78, 0, 0, 0, 7, -7.3f, -3.4f),
            Rotten(-5.6f, 3.2f, 3.2f, -1.6f, 4.4f, 4.3f), Rotten(-5.6f, -4.4f, 3.2f, 5.6f, -3.2f, 4.4f), Rotten(-6.8f, -4.4f, -5.6f, -5.8f, -3.2f, 3.1f),
            Moved(Rotten(-5.4f, -0.6f, -0.5f, 5.4f, 0.6f, 0.5f), 0, 6, -13, 0, 0, 0, -0.6f, -5.2f, -6.2f),
        };
        // Tisch: links liegen noch zwei Bretter, rechts ist er abgesackt und hat ein Loch
        l.Add(Rotten(-5.8f, 1, -7.2f, -3.5f, 2.7f, 4.6f, -1, 2));
        l.Add(Rotten(-3.4f, 1, -4.4f, -1.2f, 2.6f, 4.3f, WkMossy, 2));
        var right = new List<ModelBox> { Rotten(1.1f, 1, -7, 3.2f, 2.6f, 3.8f, -1, 2), Rotten(3.3f, 1, -1.6f, 5.5f, 2.7f, 4.4f, WkMossy, 2), new(1.1f, 2.5f, -5.4f, 1.7f, 3, 1.8f, WkCast) };
        l.AddRange(Tipped(right, -19, 0, -11, 1.1f, 1, 4.4f, 0, -0.6f, 0));
        l.Add(Moved(new(-0.3f, 0, -3.6f, 0.3f, 0.5f, 3.6f, WkCast), 24, 10, 0, 0, 0, 0, -1.4f, 3, -4.2f)); // lose Eisenleiste
        // Blatt: aus dem Schlitz gekippt, ein Viertel ist ausgebrochen
        var blade = new List<ModelBox>();
        for (int i = 0; i < 3; i++) blade.Add(new(-0.35f - i * 0.08f, -4, -4, 0.35f + i * 0.08f, 0.6f, 4, WkCast, RotX: i * 30)); // jedes Blech etwas dicker, sonst flimmern sie
        blade.Add(new(-0.27f, -0.4f, -4, 0.27f, 4, 0.6f, WkCast));
        blade.Add(new(-0.19f, -0.4f, -3.9f, 0.19f, 3.6f, 0.4f, WkCast, RotX: 28));
        foreach (float a in new[] { 0f, 45f }) blade.Add(new(-0.9f, -1.6f, -1.6f, 0.9f, 1.6f, 1.6f, WkCast, RotX: a));
        l.AddRange(Tipped(blade, -20, 7, 15, 0, 0, 0, 0.3f, 2.6f, -1));
        // Antriebskasten: die Klappe fehlt
        l.Add(new(-2.6f, -6.2f, 1.6f, 2.6f, -2.2f, 4.4f, WkCast));
        l.Add(new(-1.9f, -5.6f, 1.45f, 1.9f, -2.8f, 1.7f, OvSoot));
        l.Add(Moved(new(-1.8f, 0, -0.2f, 1.8f, 2.8f, 0.2f, WkPlate), -64, 24, 0, 0, 0, 0, -1.6f, -7.7f, -0.6f));
        // der Stamm vor der Säge, halb eingesunken und bemoost, daneben ein Rest Bretter
        var log = new List<ModelBox>();
        WreckRound(log, 0, -5.6f, 5.4f, 0, 0, 2.1f, WkMossy, WkButt);
        l.AddRange(Tipped(log, 0, 11, 2, 0, 0, 0, 0.6f, -6.3f, -5.6f));
        l.Add(Moved(Rotten(-1.3f, 0, -4.6f, 1.3f, 0.7f, 4.6f), -14, -17, 0, 0, 0, 0, -3.4f, -7.4f, -1.2f));
        Mossed(l, -5.6f, 2.7f, 0.6f, -2.2f, 4, 0.8f);
        Mossed(l, 2.4f, -8, 0.6f, 6.4f, 3.6f, 1.2f);
        return l;
    }

    /// <summary>Die Bank ist gerissen, die Trommel aus dem Lager gefallen, das Zieheisen steht schief; was vom Draht übrig ist, sind rostige Enden.</summary>
    private static List<ModelBox> WreckWireDrawer()
    {
        var l = new List<ModelBox>
        {
            Rotten(-7, -8, -7, 7, -6.5f, -3.4f), Rotten(-7, -8, -3.1f, 3.6f, -6.4f, 0.6f, WkMossy), Rotten(-7, -8, 0.9f, 7, -6.5f, 4.5f), // Bohlen, die mittlere ist abgebrochen
            Rotten(-7, -6.5f, -6.8f, -6.2f, -5.6f, 2, WkMossy), Moved(Rotten(-0.4f, 0, -4, 0.4f, 0.8f, 4), 0, 23, 0, 0, 0, 0, 5.4f, -6.4f, -0.4f),
            // Getriebekasten: vorn offen, der Deckel ist ab
            new(-3.2f, -6.4f, 3.7f, 3.2f, 1.9f, 4.5f, WkPlate), new(-3.2f, -6.4f, 2.6f, -2.5f, 2.3f, 3.8f, WkCast), new(2.5f, -6.4f, 2.6f, 3.2f, 0.6f, 3.8f, WkCast),
            new(-2.5f, -6.4f, 3.5f, 2.5f, 1.6f, 3.8f, OvSoot),
            Moved(new(-3.1f, 0, -0.3f, 3.1f, 0.6f, 1.7f, WkCast), 0, 0, -23, 0, 0, 0, 0.6f, 1.4f, 3),
            // Zieheisen: gekippt, in zwei Teile gerostet
            Moved(new(-0.6f, 0, -2, 0.6f, 3, 2, WkCast), 0, 8, 17, 0, 0, 0, 5, -6.4f, -5), Moved(new(-0.6f, 0, -1.9f, 0.6f, 2.2f, 1.9f, WkCast), 0, -34, 82, 0, 0, 0, 5.6f, -7.9f, -0.6f),
            new(4.2f, -5.2f, -5.8f, 5.6f, -4.4f, -5, OvSoot, RotZ: 17, Ox: 5, Oy: -6.4f),
        };
        SteamRound(l, 2, 2.2f, 3.6f, 0, -2.6f, 1.5f, WkCast); // Zahnrad im offenen Kasten
        for (int i = 0; i < 6; i++) if (i != 2) l.Add(new(-0.45f, 1.3f, 2.4f, 0.45f, 2.3f, 3.2f, WkCast, RotZ: i * 60, Oy: -2.6f));
        // Trommel: von der Achse gerutscht, lehnt am Kasten; der Draht sitzt festgerostet darauf, von der oberen Scheibe ist die Hälfte weg
        var d = new List<ModelBox>();
        WreckRound(d, 1, 0, 0.9f, 0, 0, 3.8f, WkWood, WkWood);
        for (int i = 0; i < 5; i++) SteamRound(d, 1, 0.9f + i, 1.9f + i, 0, 0, i % 2 == 0 ? 3.1f : 2.8f, i % 2 == 0 ? WkCast : WkFlakes);
        d.Add(Rotten(-3.8f, 5.9f, -1.55f, 3.8f, 6.8f, 1.55f, WkMossy, 0));
        d.Add(Rotten(-1.2f, 5.95f, -1.5f, 3.7f, 6.7f, 1.5f, -1, 0) with { RotY = 45 });
        d.Add(Rotten(-0.6f, 0, -0.6f, 0.6f, 8.8f, 0.6f));
        l.AddRange(Tipped(d, 21, 12, 13, 0, 0, 0, -1.8f, -5.9f, -1.9f));
        // ein Bund Draht ist heruntergefallen
        for (int ring = 0; ring < 2; ring++)
            for (int k = 0; k < 8; k++)
                if (k != 5 || ring == 0)
                    l.Add(Moved(new ModelBox(-1.02f, 0, 2.1f, 1.02f, 0.42f, 2.5f, WkCast), ring * 9, k * 45 + ring * 17, 0, 0, 0, 0, 3.7f + ring * 0.5f, -6.35f + ring * 0.45f, -4.4f + ring * 0.4f));
        // Drahtenden
        foreach (var (x, y, z, len, rx, ry) in new (float, float, float, float, float, float)[] { (-0.4f, -2.4f, -3.6f, 4.2f, 14, 62), (0.6f, -3.4f, -3.4f, 5.4f, 8, 98), (2.6f, -6.2f, -4.6f, 3.4f, -4, 24), (1.4f, -6.2f, -5.8f, 2.8f, 0, 130) })
            l.Add(Moved(new(-0.18f, -0.18f, 0, 0.18f, 0.18f, len, WkFlakes), rx, ry, 0, 0, 0, 0, x, y, z));
        l.Add(new(-1.4f, -6.45f, -3, 3.2f, -6.15f, 0.4f, WkFlakes));
        l.Add(new(2.8f, -6.55f, 1.2f, 6.4f, -6.2f, 4.2f, WkFlakes));
        Mossed(l, 3.4f, -6.5f, 1.8f, 6.9f, 4.4f, 0.8f);
        return l;
    }

    // ---------------- Wellen, Räder, Rohre (längs Z um die Blockmitte) ----------------

    /// <summary>Splitter an einem Bruch bei z = 0, sie zeigen nach +Z.</summary>
    private static void Splinters(List<ModelBox> l, float r, float z)
    {
        l.Add(Rotten(-r, 0.1f, z, -r + 1.1f, 1.2f, z + 2.1f));
        l.Add(Rotten(-0.5f, -r, z, 0.8f, -0.4f, z + 2.9f));
        l.Add(Rotten(0.5f, 0.2f, z, r, 1.1f, z + 1.3f));
        l.Add(new(-r + 0.5f, -r + 0.5f, z - 0.1f, r - 0.5f, r - 0.5f, z + 0.35f, OvSoot)); // dunkel im Bruch
    }

    /// <summary>
    /// Welle: 0 hält noch, hängt aber durch und ist gerissen, 1 in der Mitte durchgebrochen, 2 nur noch ein Stumpf am Ende −Z, das andere Ende liegt am Boden, 3 dasselbe
    /// am Ende +Z.
    /// <paramref name="upright"/>: senkrecht, das Ende −Z ist unten; dort hängt nichts durch.
    /// </summary>
    private static List<ModelBox> WreckAxle(int look, bool upright)
    {
        if (look == 3) return Tipped(WreckAxle(2, upright), 0, 180, 0, 0, 0, 0);
        var a = new List<ModelBox>(); // die Hälfte bei −Z, das andere Ende gespiegelt
        var b = new List<ModelBox>();
        if (look == 0)
        {
            WreckRound(a, 2, -8, 0.2f, 0, 0, 1.75f, WkWood, WkButt);
            WreckRound(b, 2, -0.2f, 8, 0, 0, 1.7f, WkMossy, WkButt);
            a.Add(new(-2, -2, -8, 2, 2, -6.9f, WkCast));
            b.Add(new(-2.05f, -2.05f, 2, 2.05f, 0.4f, 3.4f, WkCast)); // der Reif in der Mitte ist halb weg
            var l0 = Tipped(a, 4, 0, 0, 0, 0, -8);
            l0.AddRange(Tipped(b, -4, upright ? 0 : 1.5f, 0, 0, 0, 8));
            Mossed(l0, -1.5f, 1.1f, 1.4f, 1.3f, 6.4f, 0.9f);
            return l0;
        }
        WreckRound(a, 2, -8, look == 1 ? -1.4f : 0.6f, 0, 0, 1.75f, WkWood, WkButt);
        a.Add(new(-2, -2, -8, 2, 2, -6.9f, WkCast));
        Splinters(a, 1.7f, look == 1 ? -1.4f : 0.6f);
        if (look == 1)
        {
            WreckRound(b, 2, 0.9f, 8, 0, 0, 1.7f, WkMossy, WkButt);
            var ends = new List<ModelBox>();
            Splinters(ends, 1.6f, -0.9f);
            b.AddRange(Tipped(ends, 0, 180, 0, 0, 0, 0));
            b.Add(new(-2, -2, 6.9f, 2, 2, 8, WkCast));
            var l1 = Tipped(a, upright ? 6 : 15, upright ? 3 : 0, 0, 0, 0, -8);
            l1.AddRange(Tipped(b, upright ? -5 : -23, upright ? 0 : 4, 0, 0, 0, 8));
            if (!upright) Mossed(l1, -1.4f, 0.6f, 4.6f, 1.3f, 7.4f, 0.8f);
            return l1;
        }
        var l = Tipped(a, upright ? 5 : 31, 0, 0, 0, 0, -8);
        if (upright) return l;
        WreckRound(b, 2, -3.4f, 3.6f, 0, 0, 1.7f, WkMossy, WkButt);
        l.AddRange(Tipped(b, -3, -27, 0, 0, 0, 0, 2.6f, -6.3f, 3.6f));
        return l;
    }

    /// <summary>Winkelgetriebe: Das Kammrad auf der waagerechten Welle hat Zähne verloren und hängt schief, vom Stockrad auf der senkrechten fehlt die Hälfte der Stöcke.</summary>
    private static List<ModelBox> WreckGear(bool up)
    {
        var l = new List<ModelBox>();
        var wheel = new List<ModelBox>();
        WreckRound(wheel, 2, 0.6f, 8, 0, 0, 1.7f, WkWood, WkButt);
        for (int k = 0; k < 4; k++) if (k != 2) wheel.Add(Rotten(-4.7f, -1.95f, 1.2f, 4.7f, 1.95f, 2.8f, k == 1 ? WkMossy : WkWood, 0) with { RotZ = k * 45 });
        wheel.Add(Rotten(-2, -1.95f, 1.25f, 4.6f, 1.95f, 2.75f, -1, 0) with { RotZ = 90 }); // hier ist ein Stück Felge ausgebrochen
        for (int k = 0; k < 8; k++) if (k is not (1 or 2 or 6)) wheel.Add(new(-0.55f, 3.3f, -0.9f, 0.55f, 4.4f, k == 4 ? 0.4f : 1.3f, WkWood, WkButt, RotZ: k * 45, Grain: 2));
        wheel.Add(new(-2.1f, -2.1f, 2.8f, 2.1f, 2.1f, 3.8f, WkCast));
        l.AddRange(Tipped(wheel, -9, -6, 12, 0, 0, 8));

        var cage = new List<ModelBox>();
        WreckRound(cage, 1, 1.4f, 8, 0, 0, 1.6f, WkWood, WkButt);
        WreckRound(cage, 1, 1.9f, 2.8f, 0, 0, 3.4f, WkWood, WkWood);
        WreckRound(cage, 1, 5.6f, 6.4f, 0, 0, 3.3f, WkMossy, WkMossy);
        for (int k = 0; k < 8; k++) if (k is not (0 or 1 or 5)) cage.Add(Rotten(-0.4f, 2.7f, 2.2f, 0.4f, 5.7f, 3) with { RotY = k * 45 });
        cage.Add(Moved(Rotten(-0.4f, 0, -0.4f, 0.4f, 2.6f, 0.4f), 0, 0, 38, 0, 0, 0, 2.2f, 2.8f, -1.4f)); // ein Stock hängt heraus
        l.AddRange(up ? Tipped(cage, 5, 0, 5, 0, 8, 0) : Tipped(cage, 174, 0, 6, 0, 0, 0, 0, -0.4f, 0));
        Mossed(l, -2.6f, up ? 4.1f : 3.3f, 1.6f, 1.6f, 3.4f, 0.9f);
        return up ? Tipped(l, 0, 0, 0, 0, 0, 0, 0, -2.4f) : l; // Fassung 0 hat keine Welle mehr und steht am Boden
    }

    /// <summary>Großes Zahnrad, heruntergefallen: Es liegt schief am Boden, gut ein Drittel des Kranzes ist weg, Speichen und Zähne sind abgebrochen.</summary>
    private static List<ModelBox> WreckLargeGear()
    {
        var l = new List<ModelBox>();
        for (int k = 0; k < 4; k++) l.Add(Rotten(-4.8f, -2, -2, 4.8f, 2, 2, -1, 0).Spun(k * 45));
        l.Add(new ModelBox(-3.4f, -3.4f, 1.8f, 3.4f, 3.4f, 2.5f, WkCast).Spun(22.5f));
        WreckRound(l, 2, 1.8f, 5.4f, 0, 0, 1.7f, WkWood, WkButt);
        Splinters(l, 1.6f, 5.4f);
        float[] spokes = [19.8f, 19.8f, 12.4f, 7.2f, 19.8f, 19.8f, 19.8f, 14.6f];
        for (int k = 0; k < 8; k++)
        {
            l.Add(Rotten(-1.4f, 4.2f, -1.3f, 1.4f, spokes[k], 1.3f, k % 3 == 1 ? WkMossy : WkWood).Spun(k * 45));
            if (spokes[k] < 19) l.Add(Rotten(-1, spokes[k] - 0.2f, -0.6f, 0.1f, spokes[k] + 2.2f, 0.5f).Spun(k * 45)); // Splitter
        }
        for (int k = 0; k < 16; k++)
        {
            if (k is 3 or 4 or 5 or 6 or 13) continue;
            l.Add(Rotten(-4.4f, 18.6f, -1.8f + k % 2 * 0.15f, 4.4f, 21.8f, 1.8f - k % 2 * 0.15f, k % 4 == 0 ? WkMossy : WkWood).Spun(k * 22.5f));
            if (k is not (2 or 9 or 12)) l.Add(new ModelBox(-0.9f, 18.3f, -2.2f, 0.9f, 22.1f, 2.2f, WkCast).Spun(k * 22.5f + 11.25f));
            for (int t = 0; t < 2; t++) if ((k * 2 + t) % 5 is not (1 or 4)) l.Add(Rotten(-1, 21.6f, -1.5f, 1, (k + t) % 3 == 0 ? 22.8f : 24, 1.5f).Spun(k * 22.5f + t * 11.25f - 5.6f));
        }
        // ein Stück Kranz liegt in der Lücke, Moos auf dem Rad
        var piece = new List<ModelBox> { Rotten(-4.4f, -1.6f, -1.6f, 4.4f, 1.6f, 1.6f, WkMossy), Rotten(-3, 1.5f, -1.3f, -1, 3.8f, 1.3f), Rotten(1.4f, 1.5f, -1.3f, 3.2f, 3.2f, 1.3f) };
        l.AddRange(Tipped(piece, 9, 0, -63, 0, 0, 0, -17.6f, -8.4f, 0.4f));
        for (int i = 0; i < 4; i++)
        {
            float a = 0.4f + i * 1.7f, at = i % 2 == 0 ? 20 : 11;
            var pad = new List<ModelBox>();
            pad.Add(new(-2.6f, -1.6f, 1.2f, 2.6f, 1.6f, 2.1f, WkMoss));
            pad.Add(new(-1.5f, -2, 1.2f, 1.7f, 1.8f, 2.4f, WkMoss));
            l.AddRange(Tipped(pad, 0, 0, a * 40, 0, 0, 0, at * MathF.Sin(a), at * MathF.Cos(a), 0));
        }
        return Tipped(l, 4, -3, 0, 0, 0, 0, 0, 0, -5.4f);
    }

    /// <summary>
    /// Wasserrad: Die Nabe sitzt noch, aber nur auf einer Seite hängen Arme, Kranz und Schaufeln; auf der anderen stehen Stümpfe. Alles nass, bemoost und aus dem Lot.
    /// </summary>
    private static List<ModelBox> WreckWaterWheel()
    {
        var l = new List<ModelBox>();
        WreckRound(l, 2, -8, 8, 0, 0, 2, WkWood, WkButt);
        for (int k = 0; k < 4; k++) l.Add(Rotten(-7.2f, -3, -6.8f, 7.2f, 3, 6.8f, k == 1 ? WkMossy : WkWood, 2).Spun(k * 45));
        for (int k = 0; k < 8; k++) // Reifen: hinten ganz, vorn halb
        {
            l.Add(new ModelBox(-3.3f, 6.9f, -6.2f, 3.3f, 7.8f, -4.8f, WkCast).Spun(k * 45));
            if (k is not (0 or 1 or 7)) l.Add(new ModelBox(-3.3f, 6.9f, 4.8f, 3.3f, 7.8f, 6.2f, WkCast).Spun(k * 45));
        }
        // Arme je Seite: Länge, 0 = fehlt ganz
        float[] rear = [27, 27, 27, 11, 0, 9, 27, 27], front = [27, 27, 16, 0, 8, 0, 21, 27];
        for (int k = 0; k < 8; k++)
        foreach (var (len, z) in new (float, float)[] { (rear[k], -5.1f), (front[k], 5.1f) })
        {
            if (len <= 0) continue;
            l.Add(Rotten(-2.6f, 6.4f, z - 1.2f, 2.6f, System.Math.Min(len, 17), z + 1.2f, k % 3 == 0 ? WkMossy : WkWood).Spun(k * 45));
            if (len > 17) l.Add(Rotten(-2, 16.8f, z - 1, 2, len, z + 1).Spun(k * 45));
            if (len < 27) l.Add(Rotten(-1.2f, System.Math.Min(len, 17) - 0.2f, z - 0.6f, 0.3f, len + 2.6f, z + 0.5f).Spun(k * 45));
        }
        // Kranz in sechzehn Felgen, geblieben ist oben ein Bogen; Schaufeln nur, wo beide Seiten noch stehen
        const float step = 22.5f;
        float chord = 29.4f * MathF.Tan(MathF.PI / 16);
        for (int k = 0; k < 16; k++)
        {
            bool back = k is 0 or 1 or 2 or 3 or 12 or 13 or 14 or 15, near = k is 0 or 1 or 14 or 15;
            float inset = k % 2 * 0.15f;
            if (back) l.Add(Rotten(-chord, 25.6f, -7 + inset, chord, 32, -4.8f - inset, k % 3 == 0 ? WkMossy : WkWood).Spun((k + 0.5f) * step));
            if (near) l.Add(Rotten(-chord, 25.6f, 4.8f + inset, chord, 32, 7 - inset, k == 0 ? WkMossy : WkWood).Spun((k + 0.5f) * step));
            if (back && k != 13) l.Add(new ModelBox(-0.9f, 25.3f, -7.2f, 0.9f, 32.3f, -4.6f, WkCast).Spun(k * step));
            if (k is 0 or 14 or 15) l.Add(Rotten(-1.6f, 26, -6.6f, 1.6f, k == 14 ? 30.5f : 37.4f, k == 15 ? 1.4f : 6.6f, WkMossy, 2).Spun((k + 0.5f) * step));
            if (k is 1 or 12) l.Add(Rotten(-1.6f, 26, -6.6f, 1.6f, 34, k == 1 ? -1.8f : -3.4f, -1, 2).Spun((k + 0.5f) * step));
        }
        // eine Schaufel hängt nur noch an einem Nagel, eine Felge ist abgeknickt
        l.Add(Moved(Rotten(-1.4f, 0, -5.6f, 1.4f, 10.4f, 5.6f, WkMossy, 2), 9, 0, 38, 0, 0, 0, -26, 6, -0.6f));
        l.Add(Moved(Rotten(-1.2f, -11, -1, 1.2f, 0, 1), 0, 0, 14, 0, 0, 0, 23.5f, 12, -5.6f));
        l = Tipped(l, 0, 0, 13, 0, 0, 0);
        return Tipped(l, 3.5f, 2.5f, 0, 0, 0, 0);
    }

    /// <summary>Windradnabe, die Nase zeigt nach +Z: eine Rute ist noch lang und trägt Latten und einen Fetzen Tuch, eine hängt geknickt, zwei sind Stümpfe.</summary>
    private static List<ModelBox> WreckWindHub()
    {
        var l = new List<ModelBox>();
        WreckRound(l, 2, -8, 7.4f, 0, 0, 1.8f, WkWood, WkButt);
        for (int k = 0; k < 4; k++) l.Add(Rotten(-3.8f, -1.6f, -3.3f, 3.8f, 1.6f, 3.9f, k == 2 ? WkMossy : WkWood, 2).Spun(k * 45));
        for (int k = 0; k < 8; k++) if (k is not (2 or 3 or 4)) l.Add(new ModelBox(-1.75f, 3.6f, 1.9f, 1.75f, 4.3f, 3, WkCast).Spun(k * 45));
        l.Add(new(-2.4f, -2.4f, 3.7f, 2.4f, 1.2f, 4.4f, WkCast));

        var sail = new List<ModelBox> { Rotten(-2.2f, 3.2f, -1.6f, 2.2f, 11, 1.6f), Rotten(-1.8f, 10.8f, -1.3f, 1.8f, 19, 1.3f, WkMossy), Rotten(-1.4f, 18.8f, -1, 1.4f, 25.4f, 1) };
        sail.Add(Rotten(-1.1f, 25.2f, -0.5f, -0.1f, 27.6f, 0.4f));
        foreach (var (y, reach) in new (float, float)[] { (8.4f, 10.6f), (13, 7.4f), (17.6f, 11.2f), (22.2f, 9.4f) }) sail.Add(Moved(Rotten(-0.4f, -0.6f, -0.6f, reach, 0.6f, 0.2f), 0, 14, y == 13 ? -16 : 0, 0, 0, 0, 0, y, 0));
        sail.Add(Moved(Rotten(-0.7f, 0, -0.6f, 0.7f, 6.2f, 0.4f), 0, 14, 3, 0, 0, 0, 9.8f, 16.6f, -2.2f)); // Rest der Saumlatte
        sail.Add(Moved(new(1.6f, 17.8f, 0.1f, 9.4f, 22, 0.45f, WkCloth), 0, 14, 0, 0, 0, 0));
        sail.Add(Moved(new(1.6f, 13.4f, 0.1f, 5, 17.9f, 0.4f, WkCloth), 5, 14, 0, 0, 17.8f, 0));
        sail.Add(Moved(new(6.6f, 14.6f, 0.1f, 8.8f, 17.9f, 0.4f, WkCloth), -9, 14, 0, 0, 17.8f, 0));
        l.AddRange(sail.Select(b => Moved(b, 0, 0, 24, 0, 0, 0)));

        l.Add(Rotten(-2.2f, 3.2f, -1.6f, 2.2f, 8.6f, 1.6f).Spun(114));
        l.Add(Rotten(-1.6f, 8.4f, -0.6f, 0.2f, 11, 0.6f).Spun(114));
        var broken = new List<ModelBox> { Rotten(-2.2f, 3.2f, -1.6f, 2.2f, 10.6f, 1.6f, WkMossy) };
        broken.Add(Moved(Rotten(-1.6f, 0, -1.2f, 1.6f, 10.4f, 1.2f), 8, 0, -58, 0, 0, 0, -0.4f, 10.2f, 0.4f));
        l.AddRange(broken.Select(b => Moved(b, 0, 0, 294, 0, 0, 0)));
        l.Add(Rotten(-2.2f, 3.2f, -1.6f, 2.2f, 5.8f, 1.6f).Spun(204));
        l.Add(Rotten(-0.4f, 5.6f, -1, 1.8f, 8.4f, 0.2f).Spun(204));
        Mossed(l, -2.4f, 3.6f, -2.8f, 2, 1.4f, 0.8f);
        return l;
    }

    /// <summary>Rohr: 0 mit Löchern, aus denen der Rost gelaufen ist, 1 durchgerostet, die Enden stehen gegeneinander versetzt.</summary>
    private static List<ModelBox> WreckPipe(int look)
    {
        var l = new List<ModelBox>();
        void flange(List<ModelBox> list, float z, float turn)
        {
            foreach (float a in new[] { 0f, 45f }) list.Add(new(-2.6f, -2.6f, z, 2.6f, 2.6f, z + 1, WkCast, RotZ: a + turn));
            for (int k = 0; k < 4; k++) if (k != 1) list.Add(new(-0.5f, 2.1f, z - 0.4f, 0.5f, 3, z + 1.4f, WkFlakes, RotZ: k * 90 + turn));
        }
        if (look == 0)
        {
            SteamRound(l, 2, -8, 8, 0, 0, 1.95f, WkCast);
            flange(l, -8, 0);
            flange(l, 5.2f, 20);
            l.Add(new(-1, 1.2f, -3.4f, 1.1f, 2.1f, 0.4f, OvSoot)); // das Loch, der Rand aufgeplatzt
            l.Add(Moved(new(-1.1f, 0, -1.7f, 0.1f, 0.4f, 1.6f, WkFlakes), 0, 0, 52, 0, 0, 0, -0.9f, 1.6f, -1.5f));
            l.Add(Moved(new(-0.2f, 0, -1.4f, 1.2f, 0.4f, 1.7f, WkFlakes), 0, 0, -38, 0, 0, 0, 1, 1.7f, -1.6f));
            SteamRound(l, 2, 1.6f, 3.6f, 0, 0, 2.2f, WkPlate); // eine alte Schelle
            l.Add(new(-0.4f, -4.2f, 2.2f, 0.3f, -2, 2.9f, WkFlakes));
            l.Add(new(-1.2f, -3.2f, -2, -0.6f, -1.8f, -1.4f, WkFlakes));
            return l;
        }
        var a = new List<ModelBox>();
        SteamRound(a, 2, -8, -1.2f, 0, 0, 1.95f, WkCast, end: OvSoot);
        a.Add(new(-1.9f, -1.4f, -1.4f, -1.2f, 0.4f, 0.6f, WkFlakes)); // zackiger Rand
        a.Add(new(-0.4f, 1.3f, -1.4f, 1, 1.9f, 1.2f, WkFlakes));
        a.Add(new(0.9f, -1.8f, -1.4f, 1.8f, -1, 0.1f, WkFlakes));
        flange(a, -8, 0);
        l.AddRange(Tipped(a, 4, 3, 0, 0, 0, -8));
        var b = new List<ModelBox>();
        SteamRound(b, 2, 1.8f, 8, 0, 0, 1.95f, WkCast, end: OvSoot);
        b.Add(new(-1, -1.9f, 0.2f, 0.4f, -1.3f, 2, WkFlakes));
        b.Add(new(1.2f, -0.3f, 0.8f, 1.9f, 1.1f, 2, WkFlakes));
        flange(b, 7, 12);
        l.AddRange(Tipped(b, -13, -5, 0, 0, 0, 8));
        return l;
    }

    // ---------------- Förderband und Schienen ----------------

    /// <summary>
    /// Förderband längs X: 0 gerissen, das lose Ende hängt über die Rolle; 1 nur noch Rollen, der Riemen liegt darunter; 2 durchhängend und durchgescheuert; 3 ganz
    /// zusammengebrochen.
    /// </summary>
    private static List<ModelBox> WreckConveyor(int look)
    {
        var l = new List<ModelBox>();
        bool down = look == 3;
        void roller(float x, float y, float tilt, int tile)
        {
            var r = new List<ModelBox>();
            WreckRound(r, 2, 2.6f, 13.4f, x, y, 1.3f, tile, WkButt);
            l.AddRange(Tipped(r, tilt, tilt * 0.6f, 0, x, y, 2.6f));
        }
        // ein Stück Riemen von (x0, y0) nach (x1, y1), z von–bis
        void strap(float x0, float y0, float x1, float y1, float z0 = 3, float z1 = 13)
        {
            float len = MathF.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
            l.Add(new(x0, y0, z0, x0 + len + 0.15f, y0 + 0.7f, z1, WkBelt, RotZ: MathF.Atan2(y1 - y0, x1 - x0) * 180 / MathF.PI, Ox: x0, Oy: y0, Oz: 8));
        }
        if (!down)
        {
            // Rahmen auf Beinen, je Fassung fehlt etwas anderes
            l.Add(Rotten(0, 5.4f, 1.4f, look == 1 ? 11.4f : 16, 7.6f, 2.6f, WkMossy));
            l.Add(Rotten(look == 2 ? 4.6f : 0, 5.4f, 13.4f, 16, 7.6f, 14.6f));
            foreach (var (x, z, gone) in new (float, float, int)[] { (1.2f, 1.5f, 9), (1.2f, 13.5f, 2), (13.2f, 1.5f, 1), (13.2f, 13.5f, 0) })
                l.Add(gone == look ? Rotten(x, 0, z, x + 1.4f, 2.6f, z + 1) : Rotten(x, 0, z, x + 1.4f, 5.5f, z + 1));
            if (look == 0) l.Add(Moved(Rotten(-0.7f, 0, -0.5f, 0.7f, 4.6f, 0.5f), 74, 24, 0, 0, 0, 0, 13, 0.6f, 10.6f));
        }
        switch (look)
        {
            case 0:
                roller(2.6f, 7.4f, 0, WkWood);
                roller(8, 7.4f, 0, WkWood);
                roller(13.4f, 6.7f, 5, WkMossy);
                strap(0, 8.6f, 2.8f, 8.9f);
                strap(2.7f, 8.9f, 8, 8.7f);
                strap(8, 8.8f, 10.2f, 5.6f, 3.2f, 12.6f); // das Ende hängt über die Rolle herunter
                strap(10.1f, 5.8f, 10.8f, 2.6f, 3.4f, 9.8f);
                strap(10.7f, 2.8f, 10.2f, 0.7f, 4.2f, 7.4f);
                strap(9.9f, 5.7f, 10.4f, 3.8f, 10.8f, 12.4f);
                Mossed(l, 1, 9.3f, 4, 5.6f, 8.6f, 0.8f);
                break;
            case 1:
                roller(2.6f, 7.4f, 0, WkMossy);
                roller(8.2f, 5.2f, 24, WkWood); // aus dem Lager gesprungen
                roller(13.6f, 7.4f, 0, WkWood);
                strap(0.4f, 0, 4.6f, 0.4f, 4, 13.4f);
                strap(4.5f, 0.4f, 6.4f, 2, 4.2f, 13);
                strap(6.4f, 2, 8.2f, 0.4f, 4, 12.6f);
                strap(8.1f, 0.5f, 13.4f, 0.1f, 3.6f, 11.8f);
                l.Add(Moved(Rotten(-4, 0, -0.6f, 4, 2, 0.6f), 58, 9, -4, 0, 0, 0, 11.4f, 0.3f, 3));
                Mossed(l, 9, 0.7f, 5, 13, 10, 0.8f);
                break;
            case 2:
                roller(2.4f, 7.2f, 0, WkWood);
                roller(13.6f, 7.4f, 0, WkWood);
                strap(0, 8.5f, 2.8f, 8.7f);
                strap(2.7f, 8.7f, 5.6f, 6, 3, 13);
                strap(5.5f, 6, 8, 4.4f, 3, 8.2f); // in der Mitte durchgescheuert
                strap(5.5f, 6, 7.2f, 4.9f, 9.8f, 13);
                strap(8, 4.4f, 10.6f, 6, 3, 6.6f);
                strap(8.8f, 4.9f, 10.6f, 6, 8.8f, 13);
                strap(10.5f, 6, 13.4f, 8.8f, 3, 13);
                strap(13.3f, 8.8f, 16, 8.6f);
                Mossed(l, 4.4f, 6.4f, 9.4f, 7, 12.6f, 0.9f);
                l.Add(Rotten(0.4f, 0, 11.6f, 5.2f, 1.2f, 13));
                break;
            default:
                l.Add(Moved(Rotten(0, 0, -0.6f, 14.6f, 2.2f, 0.6f, WkMossy), 0, -7, 3, 0, 0, 0, 0.6f, 0, 2.6f));
                l.Add(Moved(Rotten(0, 0, -0.6f, 9.8f, 2.2f, 0.6f), 64, 9, 2, 0, 0, 0, 0.8f, 0.6f, 13.6f));
                l.Add(Moved(Rotten(0, 0, -0.6f, 5.4f, 2.2f, 0.6f), 0, 26, -6, 0, 0, 0, 10, 0.5f, 14.4f));
                roller(4.6f, 2.8f, 7, WkWood);
                roller(12.2f, 1.6f, 0, WkMossy);
                strap(1, 0.2f, 3.6f, 3.9f, 4, 12.6f);
                strap(3.5f, 4, 6.4f, 4.2f, 4, 12.6f);
                strap(6.3f, 4.3f, 7.8f, 0.8f, 4.2f, 12.2f);
                strap(7.7f, 0.8f, 9.4f, 1.8f, 4.4f, 12);
                strap(9.3f, 1.8f, 10.8f, 0.2f, 4.6f, 9.6f);
                Mossed(l, 2, 0, 12.6f, 7, 15.6f, 1.2f);
                Mossed(l, 3.6f, 4.8f, 5, 6.4f, 9.4f, 0.8f);
                break;
        }
        return l;
    }

    /// <summary>Gleis längs Z: 0 beide Schienen sind noch da, aber verbogen, eine Schwelle fehlt; 1 von einer Schiene ist nur ein Stück übrig, die Schwellen sind auseinandergefault.</summary>
    private static List<ModelBox> WreckRail(int look)
    {
        var l = new List<ModelBox>();
        void rail(float x, float z0, float z1, float yaw, float lift = 0)
        {
            var r = new List<ModelBox> { new(-1.1f, 1.45f, z0, 1.1f, 1.8f, z1, WkCast), new(-0.32f, 1.75f, z0, 0.32f, 2.35f, z1, WkCast), new(-0.7f, 2.3f, z0, 0.7f, 3, z1, WkCast) };
            l.AddRange(Tipped(r, lift, yaw, 0, 0, 1.4f, z0, x, 0, 0));
        }
        void sleeper(float z, float x0, float x1, float yaw, int tile, float high = 1.4f) => l.Add(Moved(Rotten(x0, 0, -1.3f, x1, high, 1.3f, tile), 0, yaw, 0, 8, 0, 0, 0, 0, z));
        if (look == 0)
        {
            sleeper(2.4f, 0.8f, 15.2f, 0, WkMossy);
            sleeper(12.9f, 1.4f, 15.6f, 6, WkWood);
            sleeper(7.8f, 0.6f, 4.8f, -14, WkWood, 1);
            rail(RailL, 0, 16, 0);
            rail(RailR, 0, 7, 0);
            rail(RailR, 6.9f, 15.8f, 6.5f);
            Mossed(l, 6.6f, 0, 5.2f, 10.4f, 9.6f, 1.1f);
            l.Add(new(RailL - 1.8f, 0, 6.4f, RailL + 1.8f, 0.3f, 11.4f, WkFlakes));
            return l;
        }
        sleeper(3, 0.6f, 9.4f, 4, WkWood);
        sleeper(8.2f, 1.2f, 14.8f, -9, WkMossy);
        sleeper(13.4f, 6.8f, 15.4f, 3, WkWood, 1.1f);
        rail(RailR, 0, 16, 0);
        rail(RailL, 0, 6.2f, 0);
        rail(RailL - 1.6f, 8, 15, -11, -4);
        Mossed(l, 1.6f, 0, 10.8f, 5.8f, 15, 1);
        Mossed(l, 10.6f, 0, 2, 14.4f, 5.4f, 0.9f);
        l.Add(new(RailR - 2, 0, 9.8f, RailR + 1.8f, 0.3f, 14.6f, WkFlakes));
        return l;
    }

    // ---------------- Esse, Lehmofen, Ambossklotz ----------------

    /// <summary>Esse: Hinten steht noch die halbe Mauer, vorn ist der Herd eingestürzt; der eiserne Rand hängt verbogen darüber, im Schutt liegt kalte Kohle.</summary>
    private static List<ModelBox> WreckForge()
    {
        var l = new List<ModelBox>
        {
            new(0.5f, 0, 0.5f, 15.5f, 2.3f, 11.6f, OvFoot), new(0.5f, 0, 11.6f, 7.4f, 2.2f, 15.5f, OvFoot),
            // Mauer in Stufen, nach vorn und rechts immer niedriger
            new(1.5f, 2.3f, 1.5f, 14.5f, 6.2f, 5.2f, WkBrick), new(1.4f, 6.2f, 1.4f, 11.4f, 8.8f, 4.6f, WkBrick), new(1.5f, 8.8f, 1.5f, 6.6f, 11, 4.2f, WkBrick), new(1.6f, 11, 1.7f, 3.8f, 12.4f, 4, WkBrick),
            new(1.5f, 2.3f, 5.2f, 4.8f, 7.2f, 9, WkBrick), new(1.4f, 2.2f, 9, 4.6f, 4.8f, 13.4f, WkBrick), new(1.6f, 7.2f, 5, 4, 9, 6.8f, WkBrick),
            new(11.6f, 2.3f, 5.2f, 14.5f, 4.4f, 8.4f, WkBrick), new(8.4f, 6.2f, 1.6f, 13, 7.4f, 4.2f, WkBrick),
            new(4.6f, 2.3f, 5, 11.8f, 3.2f, 11, BlockRegistry.TileAsh), new(4.6f, 3, 4.9f, 11.6f, 6, 5.4f, OvSoot), // Asche, dahinter die verrußte Wand
            Rubbled(6.4f, 3, 7.4f, 2, 1.4f, 1.8f, OvCoal, 20), Rubbled(8.8f, 3, 6.6f, 1.6f, 1.2f, 1.6f, OvCoal, 50), Rubbled(7.6f, 3, 9.4f, 1.5f, 1, 1.4f, OvCoal, -14),
        };
        // herabgefallene Ziegel vor und auf dem Schutt
        foreach (var (x, y, z, yaw, roll) in new (float, float, float, float, float)[]
                 {
                     (9.6f, 2.2f, 9.8f, 34f, 12f), (12.6f, 2.2f, 10, -22, 0), (11, 3.4f, 8.6f, 74, -18), (13, 0, 13, 12, 0), (9.4f, 0, 13.4f, -48, 0), (11.4f, 1.4f, 12.4f, 66, 16),
                     (5.8f, 2.2f, 12.6f, 28, 0), (14.2f, 4.4f, 6.4f, 8, 10), (6.6f, 0, 15, 82, 0), (13.6f, 1.4f, 14.4f, -30, -14), (3.2f, 4.7f, 11.4f, 18, 0),
                 })
            l.Add(Rubbled(x, y, z, 3.1f, 1.5f, 1.6f, WkBrick, yaw, roll));
        // der Rand: hinten links noch auf der Mauer, vorn heruntergebogen
        l.Add(Moved(new(0, 0, -0.8f, 11.4f, 0.6f, 0.8f, WkPlate), 0, -56, -29, 0, 0, 0, 4, 9, 6.4f));
        l.Add(Moved(new(0, 0, -0.8f, 5.6f, 0.6f, 0.8f, WkPlate), 12, -6, -14, 0, 0, 0, 6.4f, 9.2f, 3));
        l.Add(Moved(new(-0.35f, 0, -0.35f, 0.35f, 10, 0.35f, WkCast), 34, 28, 0, 0, 0, 0, 13.6f, 0.2f, 8.4f)); // eine Zangenhälfte
        Mossed(l, 1.6f, 11, 1.8f, 6, 4, 0.8f);
        Mossed(l, 2, 7.2f, 5.4f, 4.6f, 8.8f, 0.8f);
        Mossed(l, 8, 6.2f, 1.6f, 12.6f, 4.4f, 1);
        Mossed(l, 1, 0, 13.6f, 5.4f, 15.8f, 2.8f);
        return l;
    }

    /// <summary>Lehmofen: Die Kuppel ist eingestürzt. Hinten stehen noch die Rückwand und ein Rest des Gewölbes, die Schollen liegen im Ofen und davor.</summary>
    private static List<ModelBox> WreckClayOven()
    {
        var l = new List<ModelBox>
        {
            new(0.5f, 0, 0.5f, 15.5f, 3.8f, 14.8f, OvFoot), new(1, 0, 14.8f, 5.4f, 2, 15.8f, OvPebble), new(11.4f, 0, 14.6f, 14.8f, 1.6f, 16, OvPebble),
            new(1, 3.8f, 1, 15, 4.6f, 13.6f, WkClay), new(3.4f, 4.6f, 3.6f, 12.6f, 4.9f, 12.4f, OvSoot),
            // Rückwand, nach rechts abgebrochen, darüber der Rest der Kuppel
            new(3, 4.6f, 1.5f, 13, 9, 3.6f, WkClay), new(2.2f, 4.6f, 2.4f, 3.5f, 10, 3.8f, WkClay), new(12.4f, 4.6f, 2.4f, 13.8f, 7.6f, 3.8f, WkClay),
            new(3, 9, 1.6f, 10.4f, 11.4f, 3.7f, WkClay), new(3.6f, 11.2f, 2.2f, 8.4f, 12.8f, 4.8f, WkClay), new(4.4f, 9.8f, 3.6f, 9.6f, 11.6f, 5.4f, OvClaySoot),
            new(1.5f, 4.6f, 3.5f, 3.4f, 9.6f, 7, WkClay), new(1.5f, 4.6f, 7, 3.4f, 7.4f, 10, WkClay), new(1.6f, 4.6f, 10, 3.6f, 6, 13, WkClay), new(1.9f, 9.6f, 3.6f, 3.8f, 11, 5.6f, WkClay),
            new(12.6f, 4.6f, 3.6f, 14.4f, 6.4f, 8.2f, WkClay), new(12.7f, 4.6f, 8.2f, 14.3f, 5.6f, 11, WkClay),
            new(3.4f, 4.9f, 3.6f, 3.7f, 8.6f, 9, OvSoot), new(3.7f, 4.9f, 3.6f, 12.4f, 8.8f, 3.9f, OvSoot),
            // vom Bogen steht noch das linke Bein
            new(2.8f, 4.6f, 12.8f, 4.2f, 8, 14.2f, OvArch), new(3.3f, 8, 12.9f, 5, 9.4f, 14.1f, OvArch, RotZ: -12, Ox: 3.3f, Oy: 8),
        };
        // Schollen der Kuppel: innen rußig, außen Lehm
        foreach (var (x, y, z, dx, dz, yaw, roll, soot) in new (float, float, float, float, float, float, float, bool)[]
                 {
                     (7.4f, 5, 8.6f, 5.4f, 4.4f, 18f, 13f, true), (10.6f, 5.4f, 6.4f, 4.2f, 3.6f, -36, -20, false), (8.4f, 6.4f, 5.8f, 3.6f, 3.2f, 58, 22, false), (6, 5, 11.4f, 3, 2.8f, -20, 6, false),
                     (11.2f, 4.6f, 11.6f, 4, 3.4f, 30, 9, true), (9, 0, 15, 3.6f, 1.8f, -14, 0, false), (13.2f, 1.6f, 15, 2.2f, 1.6f, 22, 12, false),
                 })
            l.Add(Rubbled(x, y, z, dx, 1.3f, dz, soot ? OvClaySoot : WkClay, yaw, roll));
        l.Add(Rubbled(7.2f, 0, 15.2f, 2.6f, 1.2f, 1.4f, OvArch, 40));
        l.Add(Rubbled(12.4f, 5.9f, 9.6f, 2.6f, 1.2f, 1.4f, OvArch, -62, 14));
        Mossed(l, 3.8f, 12.8f, 2.4f, 8, 4.6f, 0.8f);
        Mossed(l, 1.6f, 7.4f, 7.2f, 3.4f, 9.8f, 0.8f);
        Mossed(l, 12.8f, 5.6f, 8, 14.6f, 11.4f, 0.9f);
        Mossed(l, 5, 3.8f, 12.6f, 9.4f, 14.8f, 1);
        return l;
    }

    /// <summary>Klotz, auf dem ein Amboss stand: oben der helle Abdruck seines Fußes mit krummen Nägeln, der Klotz längs gerissen, der Reif abgesprungen.</summary>
    private static List<ModelBox> WreckAnvilBlock()
    {
        var l = new List<ModelBox>();
        WreckRound(l, 1, 0, 9.4f, 8, 8, 5.6f, WkWood);
        for (int i = 0; i < l.Count; i++) l[i] = l[i] with { TopTile = WkButt, EndTile = -1 };
        // Spalt vorn, ein Keil ist herausgebrochen
        l.Add(new(7.5f, 1.2f, 13.2f, 8.4f, 9, 13.75f, OvSoot));
        l.Add(new(7.6f, 8.8f, 9.4f, 8.2f, 9.48f, 13.7f, OvSoot));
        l.Add(Moved(Rotten(-1.6f, 0, -1, 1.6f, 7.4f, 0.8f, WkMossy), 21, 14, 0, 0, 0, 0, 11.4f, 0, 13.6f));
        // Abdruck des Fußes: dunkler Rand aus Rost, innen helles Holz, an den Ecken Nägel
        l.Add(new(4, 9.3f, 5.2f, 12, 9.56f, 10.8f, WkFlakes));
        l.Add(new(4.5f, 9.3f, 5.7f, 11.5f, 9.64f, 10.3f, BlockRegistry.TileLogTop));
        foreach (var (x, z, rx, rz) in new (float, float, float, float)[] { (4.4f, 5.6f, 0, 24), (11.6f, 5.6f, -30, 0), (4.4f, 10.4f, 12, -40) }) l.Add(Moved(new(-0.25f, 0, -0.25f, 0.25f, 1.9f, 0.25f, WkCast), rx, 0, rz, 0, 0, 0, x, 9.2f, z));
        // Reif: hinten sitzt er noch, vorn ist er aufgesprungen und hängt
        for (int k = 0; k < 12; k++) if (k is not (0 or 1 or 2 or 11)) l.Add(HoopPiece(6.2f, 7.8f, 5.75f, 12, k));
        l.Add(Moved(HoopPiece(6.2f, 7.8f, 5.75f, 12, 11), 0, -14, 16, 4.6f, 7, 12.6f, 0, -0.6f, 0.7f));
        l.Add(Moved(new(-3, 0, -0.25f, 3, 1.5f, 0.25f, WkCast), 78, 21, 0, 0, 0, 0, 4.6f, 0.4f, 14.6f));
        Mossed(l, 3.2f, 9.3f, 10.6f, 7.4f, 13, 0.8f);
        Mossed(l, 1.2f, 0, 5, 3.4f, 11, 2.4f);
        Mossed(l, 9, 0, 1.4f, 14, 3.6f, 1.8f);
        return l;
    }
}
