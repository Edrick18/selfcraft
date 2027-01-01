using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Kochherde je Epoche, eine Familie, die wächst: Lehmherd (ein Kochloch, eingeschlossenes Feuer mit kleinem Schürloch und Lehmstopfen),
/// Zweilochherd (zwei Ringe in einer Bronzeplatte über einem Feuer), Gemauerter Herd (Ziegel, Eisentür, grüne Ofenkacheln mit warmer
/// Bank und Kamin), Herd mit Bratenwender (dazu Spieß, Räderwerk, Trichter, Schöpfarm und Wellenanschlüsse hinten und an den Seiten)
/// und Dampfherd (genieteter Stahl ohne Feuer: Kesseltrommel mit Sicherheitsventil, Manometer, Ventilrad, Kolben und Rohrstutzen
/// hinten). Gebaut mit der Vorderseite nach Süden (+Z) und mit <see cref="StoveTurn"/> um <see cref="Facings.Of"/> gedreht. Flammen und
/// Dampf zeichnet das Spiel (<see cref="StoveFlames"/>), Töpfe und Bratgut <see cref="Shown"/> nach den Plätzen in
/// <see cref="StovePots"/>.
/// </summary>
public static partial class Models
{
    // Werkstoffkacheln (TextureAtlas.Stoves.cs); die ersten fünf gehören je einem Herd in der Reihenfolge von Stoves.Kinds
    private const int StDaub = BlockRegistry.TileStove0, StBronze = StDaub + 1, StBrick = StDaub + 2, StKlinker = StDaub + 3,
        StSteel = StDaub + 4, StKachel = StDaub + 5, StRubble = StDaub + 6, StIron = StDaub + 7, StCast = StDaub + 8,
        StBrass = StDaub + 9, StNickel = StDaub + 10, StEnamel = StDaub + 11, StHob = StDaub + 12, StOak = StDaub + 13,
        StBronzeDark = StDaub + 14, StRed = StDaub + 15;

    // ---------------- Plätze ----------------

    /// <summary>
    /// Ein Platz für einen Topf oder eine Pfanne: Mitte, Auflagefläche (Pixel) und Größe. Auf der Lehmfeuerstelle steht der Topf in voller Größe; wo zwei Ringe nebeneinander
    /// und Borde dahinter liegen, ist er etwas kleiner.
    /// </summary>
    private readonly record struct StoveSpot(float X, float Y, float Z, float Scale);

    /// <summary>Die zwei Kochringe der großen Herde (Gemauerter Herd, Bratenwender, Dampfherd).</summary>
    private static readonly StoveSpot[] RangePots = [new(4.2f, 10.7f, 8.8f, 0.75f), new(11.8f, 10.7f, 8.8f, 0.75f)];

    /// <summary>In der Reihenfolge von <see cref="Stoves.Kinds"/>.</summary>
    private static readonly StoveSpot[][] StovePots =
    [
        [new(8, 9, 8.42f, 1)], // eine Spur in den Ring gesunken, damit der Tiegel noch unter die Decke des Blocks passt
        [new(4.2f, 9.8f, 8, 0.85f), new(11.8f, 9.8f, 8, 0.85f)],
        RangePots,
        RangePots,
        RangePots,
        RangePots, // Elektroherd (Modell in Models.ElectricMachines.cs)
        RangePots, // Induktionsherd (Content/Epochs/Models.EpochStove.cs)
        [new(8, HearthGrate, 7, 0.8f)], // nach allen Herden der offene Kamin (Models.House.Living.cs)
        [new(8, 10.4f, 8, 0.85f)], // Kohlebecken (Content/Variants)
    ];

    private static ModelBox[] Stove(ushort id)
    {
        var kind = Stoves.Of(id)!;
        bool lit = Stoves.IsLit(id);
        var l = new List<ModelBox>();
        switch (kind.Key)
        {
            case "clay_hearth": ClayHearth(l, lit); break;
            case "twin_hearth": TwinHearth(l, lit); break;
            case "brick_stove": BrickStove(l, lit); break;
            case "jack_range": JackRange(l, lit); break;
            default: KitchenRange(l, lit); break;
        }
        return StoveTurn(Facings.Of(id), l);
    }

    /// <summary>
    /// Wie <see cref="TurnBoxes"/>, dreht aber auch die Achse stehender Scheiben und Zeiger mit: Ein Quader, der nur um X oder nur um Z
    /// gedreht ist, bekommt nach der Vierteldrehung die passende andere Achse. Teile mit mehreren Winkeln (die schrägen Achtkante des
    /// Lötkolbens) rechnet <see cref="Turned"/> um: Dort zählt die Reihenfolge der Drehungen.
    /// </summary>
    private static ModelBox[] StoveTurn(int facing, IReadOnlyList<ModelBox> parts)
    {
        var turned = TurnBoxes(facing, parts);
        for (int i = 0; i < turned.Length; i++)
        {
            var p = parts[i];
            if (p.RotX == 0 && p.RotZ == 0) continue;
            if (p.RotY != 0 || (p.RotX != 0 && p.RotZ != 0))
            {
                var (ax, ay, az) = Turned(facing, p.RotX, p.RotY, p.RotZ);
                turned[i] = turned[i] with { RotX = ax, RotY = ay, RotZ = az };
                continue;
            }
            var (rx, rz) = (facing & 3) switch
            {
                1 => (-p.RotZ, p.RotX),
                2 => (-p.RotX, -p.RotZ),
                3 => (p.RotZ, -p.RotX),
                _ => (p.RotX, p.RotZ),
            };
            turned[i] = turned[i] with { RotX = rx, RotZ = rz };
        }
        return turned;
    }

    /// <summary>
    /// Die Winkel eines Quaders (erst um X, dann um Y, dann um Z) nach Vierteldrehungen des ganzen Modells. Jede bringt die X-Achse auf Z
    /// und die Z-Achse auf −X; aus der gedrehten Matrix kommen die neuen Winkel.
    /// </summary>
    private static (float X, float Y, float Z) Turned(int facing, float rotX, float rotY, float rotZ)
    {
        const double deg = System.Math.PI / 180;
        var (sx, cx) = System.Math.SinCos(rotX * deg);
        var (sy, cy) = System.Math.SinCos(rotY * deg);
        var (sz, cz) = System.Math.SinCos(rotZ * deg);
        double[,] m =
        {
            { cz * cy, cz * sy * sx - sz * cx, cz * sy * cx + sz * sx },
            { sz * cy, sz * sy * sx + cz * cx, sz * sy * cx - cz * sx },
            { -sy, cy * sx, cy * cx },
        };
        for (int k = 0; k < (facing & 3); k++)
            m = new[,]
            {
                { m[2, 2], -m[2, 1], -m[2, 0] },
                { -m[1, 2], m[1, 1], m[1, 0] },
                { -m[0, 2], m[0, 1], m[0, 0] },
            };
        double y = System.Math.Asin(System.Math.Clamp(-m[2, 0], -1, 1));
        // Liegt die Y-Drehung bei 90°, fallen die beiden anderen Achsen zusammen: dann trägt Z den ganzen Winkel
        var (x, z) = System.Math.Abs(m[2, 0]) > 0.99999
            ? (0, System.Math.Atan2(-m[0, 1], m[1, 1]))
            : (System.Math.Atan2(m[2, 1], m[2, 2]), System.Math.Atan2(m[1, 0], m[0, 0]));
        return ((float)(x / deg), (float)(y / deg), (float)(z / deg));
    }

    // ---------------- Bausteine ----------------

    /// <summary>
    /// Achteckiger Zylinder (halbe Breite <paramref name="a"/>) aus vier überkreuzten Quadern. Deckel und Böden liegen je um eine
    /// Spur versetzt, damit nichts flimmert; für flache Scheiben (unter einem halben Pixel) <see cref="Plate"/> nehmen.
    /// </summary>
    private static void Octo(List<ModelBox> l, float cx, float cz, float a, float y0, float y1, int tile)
    {
        float h = a * 0.4142f, s = 0;
        foreach (float yaw in (float[])[0, 90, 45, 135])
        {
            l.Add(new(cx - a, y0 + s, cz - h, cx + a, y1 - s, cz + h, tile, RotY: yaw, Ox: cx, Oz: cz));
            s += 0.075f;
        }
    }

    /// <summary>
    /// Stehender Achteck-Zylinder mit der Achse nach vorn (Stopfen, Bronzebuckel, Kolbenzylinder), von z0 bis z1; mindestens 0,7 dick,
    /// weil die vier Quader gegeneinander versetzt sind.
    /// </summary>
    private static void DiscZ(List<ModelBox> l, float cx, float cy, float r, float z0, float z1, int tile)
    {
        float h = r * 0.4142f, s = 0;
        foreach (float roll in (float[])[0, 90, 45, 135])
        {
            l.Add(new(cx - r, cy - h, z0 + s, cx + r, cy + h, z1 - s, tile, RotZ: roll, Ox: cx, Oy: cy));
            s += 0.08f;
        }
    }

    /// <summary>Stehender Achteck-Zylinder mit der Achse quer (Kesseltrommel, Gelenk, Nabe), von x0 bis x1.</summary>
    private static void DiscX(List<ModelBox> l, float cz, float cy, float r, float x0, float x1, int tile)
    {
        float h = r * 0.4142f, s = 0;
        foreach (float roll in (float[])[0, 90, 45, 135])
        {
            l.Add(new(x0 + s, cy - h, cz - r, x1 - s, cy + h, cz + r, tile, RotX: roll, Oy: cy, Oz: cz));
            s += 0.08f;
        }
    }

    /// <summary>
    /// Stehende flache Scheibe aus fünf Streifen wie <see cref="Plate"/> (Manometerblatt, Lagerflansch): in der X-Y-Ebene
    /// (<paramref name="xy"/>) oder in der Z-Y-Ebene, Mitte (<paramref name="u"/>, <paramref name="y"/>), von d0 bis d1 dick.
    /// </summary>
    private static void Round(List<ModelBox> l, bool xy, float u, float y, float r, float d0, float d1, int tile)
    {
        float i = r * 0.45f, m = r * 0.76f;
        void P(float u0, float u1, float half) =>
            l.Add(xy ? new(u0, y - half, d0, u1, y + half, d1, tile) : new(d0, y - half, u0, d1, y + half, u1, tile));
        P(u - i, u + i, r);
        foreach (float side in (float[])[-1, 1])
        {
            P(u + System.Math.Min(side * i, side * m), u + System.Math.Max(side * i, side * m), m);
            P(u + System.Math.Min(side * m, side * r), u + System.Math.Max(side * m, side * r), i);
        }
    }

    /// <summary>Stehender achteckiger Reif mit der Achse quer (Schwungrad): außen halbe Breite <paramref name="r"/>.</summary>
    private static void RingX(List<ModelBox> l, float cz, float cy, float r, float w, float x0, float x1, int tile)
    {
        float h = r * 0.4142f;
        for (int k = 0; k < 8; k++)
            l.Add(new(x0, cy + r - w, cz - h, x1, cy + r, cz + h, tile, RotX: k * 45, Oy: cy, Oz: cz));
    }

    /// <summary>Flache runde Scheibe aus fünf Streifen, die sich nur an den Kanten berühren (Ruß, Glut und Asche in Ringen).</summary>
    private static void Plate(List<ModelBox> l, float cx, float cz, float a, float y0, float y1, int tile)
    {
        float i = a * 0.45f, m = a * 0.76f;
        l.Add(new(cx - i, y0, cz - a, cx + i, y1, cz + a, tile));
        foreach (float side in (float[])[-1, 1])
        {
            l.Add(new(cx + System.Math.Min(side * i, side * m), y0, cz - a * 0.76f, cx + System.Math.Max(side * i, side * m), y1, cz + a * 0.76f, tile));
            l.Add(new(cx + System.Math.Min(side * m, side * a), y0, cz - i, cx + System.Math.Max(side * m, side * a), y1, cz + i, tile));
        }
    }

    /// <summary>Achteckiger Reif: außen halbe Breite <paramref name="a"/>, Wandstärke <paramref name="w"/>.</summary>
    private static void Hoop8(List<ModelBox> l, float cx, float cz, float a, float w, float y0, float y1, int tile)
    {
        float h = a * 0.4142f;
        for (int k = 0; k < 8; k++)
            l.Add(new(cx - h, y0, cz + a - w, cx + h, y1, cz + a, tile, RotY: k * 45, Ox: cx, Oz: cz));
    }

    /// <summary>
    /// Zahnrad aus geraden Quadern: in der X-Y-Ebene (<paramref name="xy"/>) oder in der Z-Y-Ebene, Mitte (<paramref name="u"/>,
    /// <paramref name="y"/>), von <paramref name="d0"/> bis <paramref name="d1"/> dick. Die Nabe steht auf der Seite d1 vor.
    /// </summary>
    private static void Cog(List<ModelBox> l, bool xy, float u, float y, float d0, float d1, float r)
    {
        void P(float u0, float y0, float u1, float y1, float a, float b, int tile) =>
            l.Add(xy ? new(u0, y0, a, u1, y1, b, tile) : new(a, y0, u0, b, y1, u1, tile));
        float i = r * 0.72f, s = r * 0.4f, t = r * 0.22f;
        P(u - s, y - r, u + s, y + r, d0, d1, StBrass);
        foreach (float side in (float[])[-1, 1])
        {
            P(System.Math.Min(u + side * s, u + side * i), y - i, System.Math.Max(u + side * s, u + side * i), y + i, d0, d1, StBrass);
            P(System.Math.Min(u + side * i, u + side * r), y - s, System.Math.Max(u + side * i, u + side * r), y + s, d0, d1, StBrass);
        }
        float o = r * 1.32f, q = i + t * 1.5f;
        P(u - t, y + r, u + t, y + o, d0, d1, StBrass);
        P(u - t, y - o, u + t, y - r, d0, d1, StBrass);
        P(u - o, y - t, u - r, y + t, d0, d1, StBrass);
        P(u + r, y - t, u + o, y + t, d0, d1, StBrass);
        foreach (float sx in (float[])[-1, 1])
        foreach (float sy in (float[])[-1, 1])
            P(System.Math.Min(u + sx * i, u + sx * q), System.Math.Min(y + sy * i, y + sy * q),
                System.Math.Max(u + sx * i, u + sx * q), System.Math.Max(y + sy * i, y + sy * q), d0, d1, StBrass);
        P(u - s * 0.7f, y - s * 0.7f, u + s * 0.7f, y + s * 0.7f, d1, d1 + 0.35f, StIron);
    }

    /// <summary>Kleiner Nietkopf oder Knauf.</summary>
    private static void Rivet(List<ModelBox> l, float x0, float y0, float z0, float x1, float y1, float z1, int tile) =>
        l.Add(new(x0, y0, z0, x1, y1, z1, tile));

    /// <summary>Scheit, Stirnholz an den Enden (längste Seite); im Feuer verkohlt mit glühenden Enden.</summary>
    private static void StoveLog(List<ModelBox> l, float x0, float y0, float z0, float x1, float y1, float z1, bool lit, float yaw = 0) =>
        l.Add(new(x0, y0, z0, x1, y1, z1, lit ? BlockRegistry.TileCharred : BlockRegistry.TileLogSide, lit ? OvGlow : BlockRegistry.TileLogTop,
            RotY: yaw, Ox: (x0 + x1) / 2, Oz: (z0 + z1) / 2));

    // ---------------- Kupfer ----------------

    /// <summary>
    /// Lehmherd: runder Leib aus Lehmbewurf auf flachen Steinen, das Feuer eingeschlossen hinter einem kleinen Bogenloch mit
    /// Tonrahmen (davor lehnt der Stopfen, mit dem man es drosselt), ein Kochkragen mit Kupferring, hinten ein kurzer Lehmschlot,
    /// rechts wenige Scheite: Er braucht nicht viel.
    /// </summary>
    private static void ClayHearth(List<ModelBox> l, bool lit)
    {
        l.Add(new(0.6f, 0, 0.6f, 15.4f, 0.8f, 15.6f, StRubble));
        // Leib mit gestuft gerundeten Ecken
        l.Add(new(3, 0.8f, 2, 13, 7.2f, 10.5f, StDaub));
        l.Add(new(2, 0.8f, 3, 3, 6.4f, 12, StDaub));
        l.Add(new(13, 0.8f, 3, 14, 6.4f, 12, StDaub));
        l.Add(new(4, 0.8f, 1.2f, 12, 6.4f, 2, StDaub));
        l.Add(new(3.6f, 7.2f, 2.8f, 12.4f, 8, 12.4f, StDaub));
        // Front um das Schürloch
        l.Add(new(3, 0.8f, 10.5f, 6, 7.2f, 13, StDaub));
        l.Add(new(10, 0.8f, 10.5f, 13, 7.2f, 13, StDaub));
        l.Add(new(6, 4.8f, 10.5f, 10, 7.2f, 13, StDaub));
        l.Add(new(6, 0.8f, 10.5f, 10, 1.6f, 13, StDaub));
        l.Add(new(6, 4, 12, 6.8f, 4.8f, 13, StDaub));
        l.Add(new(9.2f, 4, 12, 10, 4.8f, 13, StDaub));
        // gebrannter Tonrahmen mit Bogen und Aschenlippe
        l.Add(new(5.1f, 0.8f, 13, 6, 4.4f, 13.9f, OvTerra));
        l.Add(new(10, 0.8f, 13, 10.9f, 4.4f, 13.9f, OvTerra));
        l.Add(new(5.4f, 4.4f, 13, 6.7f, 5.5f, 13.9f, OvTerra));
        l.Add(new(6.7f, 4.8f, 13, 9.3f, 5.9f, 13.9f, OvTerra));
        l.Add(new(9.3f, 4.4f, 13, 10.6f, 5.5f, 13.9f, OvTerra));
        l.Add(new(4.8f, 0.8f, 13, 11.2f, 1.6f, 15.6f, OvTerra));
        l.Add(new(6.6f, 5.9f, 13, 9.4f, 6.7f, 13.1f, OvSoot));
        // innen: Glutwand, Bett, zwei dünne Äste ragen heraus
        l.Add(new(6, 1.6f, 10.5f, 10, 4.8f, 10.8f, lit ? OvGlow : OvSoot));
        l.Add(new(6, 1.6f, 10.8f, 10, 1.9f, 13, lit ? OvGlow : BlockRegistry.TileAsh));
        StoveLog(l, 6.4f, 1.75f, 11, 7.6f, 2.75f, 15, lit, 6);
        StoveLog(l, 8.4f, 1.75f, 11.2f, 9.5f, 2.65f, 14.6f, lit, -8);
        // Lehmstopfen, lehnt rechts neben dem Loch
        DiscZ(l, 12.6f, 2.45f, 1.65f, 13.1f, 14, OvTerra);
        foreach (float x in (float[])[11.7f, 13.1f]) l.Add(new(x, 2.3f, 14, x + 0.4f, 2.8f, 14.6f, StOak));
        l.Add(new(11.4f, 2.2f, 14.6f, 13.8f, 2.9f, 15.1f, StOak));
        // Vorrat: drei Scheite rechts
        StoveLog(l, 14.1f, 0.8f, 3.4f, 15.9f, 2.4f, 10.6f, false);
        StoveLog(l, 14.2f, 2.4f, 4.3f, 15.6f, 3.8f, 9.9f, false);
        // Kochkragen mit eingelegtem Kupferring
        Plate(l, 8, 8, 2.3f, 7.85f, 8.15f, lit ? OvGlow : OvSoot);
        Hoop8(l, 8, 8, 3.7f, 1.5f, 7.8f, 8.8f, StDaub);
        Hoop8(l, 8, 8, 3.2f, 0.7f, 8.6f, 9.1f, BlockRegistry.TileOvCopper);
        // Lehmschlot mit Kupferband
        Octo(l, 8, 2.9f, 1.5f, 6.4f, 12.6f, StDaub);
        Octo(l, 8, 2.9f, 1.7f, 10, 10.6f, BlockRegistry.TileOvCopper);
        Hoop8(l, 8, 2.9f, 1.95f, 0.8f, 12.4f, 13.5f, StDaub);
        Plate(l, 8, 2.9f, 1.2f, 12.5f, 12.95f, OvSoot);
    }

    // ---------------- Bronze ----------------

    /// <summary>
    /// Zweilochherd: der Lehmherd, gewachsen. Ziegelsockel, breiter Lehmleib mit Bronzeschürze und Rost vor dem Feuermaul, darauf eine
    /// gegossene Bronzeplatte mit zwei Ringen, dazwischen der Zug vom einen Feuer, hinten der Bronzeschlot, rechts das Holzfach.
    /// </summary>
    private static void TwinHearth(List<ModelBox> l, bool lit)
    {
        l.Add(new(0.2f, 0, 0.8f, 15.8f, 1.2f, 15.4f, StBrick));
        // Leib mit Feuerraum vorn
        l.Add(new(1, 1.2f, 2.6f, 15, 8, 9.5f, StDaub));
        l.Add(new(2, 1.2f, 1.6f, 14, 8, 2.6f, StDaub));
        l.Add(new(1, 1.2f, 9.5f, 5, 8, 12.6f, StDaub));
        l.Add(new(11, 1.2f, 9.5f, 15, 8, 12.6f, StDaub));
        l.Add(new(5, 5.6f, 9.5f, 11, 8, 12.6f, StDaub));
        l.Add(new(5, 1.2f, 9.5f, 11, 5.6f, 9.8f, lit ? OvGlow : OvSoot));
        l.Add(new(5, 1.2f, 9.8f, 11, 1.6f, 13.2f, lit ? OvGlow : BlockRegistry.TileAsh));
        // Bronzeschürze mit Bogen um das Feuermaul, genietet
        l.Add(new(3.4f, 1.2f, 12.6f, 5, 6.2f, 13.3f, StBronze));
        l.Add(new(11, 1.2f, 12.6f, 12.6f, 6.2f, 13.3f, StBronze));
        l.Add(new(5, 5.2f, 12.6f, 11, 6.2f, 13.3f, StBronze));
        l.Add(new(5, 4.4f, 12.6f, 5.9f, 5.2f, 13.3f, StBronze));
        l.Add(new(10.1f, 4.4f, 12.6f, 11, 5.2f, 13.3f, StBronze));
        foreach (float x in (float[])[3.9f, 11.5f])
        foreach (float y in (float[])[2.6f, 5.1f])
            Rivet(l, x, y, 13.3f, x + 0.6f, y + 0.6f, 13.6f, StBronzeDark);
        // Rost: offen, noch keine Tür
        foreach (float x in (float[])[6.3f, 7.75f, 9.2f]) l.Add(new(x, 1.6f, 12.8f, x + 0.5f, 3.6f, 13.15f, StBronzeDark));
        l.Add(new(5, 3.6f, 12.7f, 11, 4.1f, 13.2f, StBronzeDark));
        StoveLog(l, 6.1f, 1.75f, 10.4f, 7.5f, 2.95f, 14.8f, lit, 5);
        StoveLog(l, 8.5f, 1.75f, 10.6f, 9.9f, 2.85f, 14.6f, lit, -7);
        // Aschenlippe und Rauchschirm mit Griff
        l.Add(new(4.4f, 1.2f, 13.3f, 11.6f, 1.9f, 15.4f, StBronze));
        l.Add(new(4.6f, 6.2f, 12.6f, 11.4f, 6.9f, 14.4f, StBronze));
        l.Add(new(5.4f, 6.9f, 12.6f, 10.6f, 7.5f, 13.6f, StBronzeDark));
        // Bronzebuckel und Eckbänder
        foreach (float x in (float[])[2.2f, 13.8f])
        {
            DiscZ(l, x, 4.4f, 1.15f, 12.5f, 13.3f, StBronze);
            DiscZ(l, x, 4.4f, 0.45f, 13.2f, 14, StBronzeDark);
        }
        foreach (var (x, z) in new[] { (0.7f, 11.7f), (14.1f, 11.7f), (0.7f, 2.4f), (14.1f, 2.4f) })
            l.Add(new(x, 1.2f, z, x + 1.2f, 8, z + 1.2f, StBronzeDark));
        // Holzfach rechts
        l.Add(new(15, 1.6f, 3.9f, 15.15f, 5.8f, 10.9f, OvSoot));
        l.Add(new(14.8f, 5.8f, 3.6f, 15.5f, 6.5f, 11.2f, StBronzeDark));
        foreach (var (z, y) in new[] { (4f, 1.2f), (5.7f, 1.2f), (7.4f, 1.2f), (9.1f, 1.2f), (4.85f, 2.9f), (6.55f, 2.9f), (8.25f, 2.9f) })
            StoveLog(l, 13.9f, y, z, 15.7f, y + 1.6f, z + 1.6f, false);
        // gegossene Bronzeplatte mit Kante und Nieten
        l.Add(new(0.3f, 8, 1.2f, 15.7f, 9.2f, 13.8f, StBronze));
        l.Add(new(0.1f, 8.1f, 13.8f, 15.9f, 9, 14.3f, StBronzeDark));
        for (float x = 1.3f; x < 15; x += 2.6f) Rivet(l, x, 8.3f, 14.3f, x + 0.6f, 8.8f, 14.6f, StBronze);
        // zwei Ringe über dem einen Feuer, dazwischen der Zug
        foreach (float x in (float[])[4.2f, 11.8f])
        {
            Plate(l, x, 8, 2, 9.05f, 9.35f, lit ? OvGlow : OvSoot);
            Hoop8(l, x, 8, 3.1f, 1.15f, 9.2f, 9.8f, StBronzeDark);
        }
        l.Add(new(7.6f, 9.1f, 5.4f, 8.4f, 9.4f, 10.8f, lit ? OvGlow : OvSoot));
        l.Add(new(7.25f, 9.2f, 5.4f, 7.6f, 9.65f, 10.8f, StBronzeDark));
        l.Add(new(8.4f, 9.2f, 5.4f, 8.75f, 9.65f, 10.8f, StBronzeDark));
        // Spritzwand aus Lehm mit Bronzesims
        foreach (float x in (float[])[1, 9.8f])
        {
            l.Add(new(x, 9.2f, 1.2f, x + 5.2f, 11, 2.4f, StDaub));
            l.Add(new(x - 0.2f, 11, 1, x + 5.4f, 11.7f, 2.6f, StBronze));
        }
        // Bronzeschlot mit Bändern und Kranz
        Octo(l, 8, 2.9f, 1.7f, 9.2f, 14.6f, StBronze);
        Octo(l, 8, 2.9f, 1.95f, 9.4f, 10, StBronzeDark);
        Octo(l, 8, 2.9f, 1.95f, 12.2f, 12.8f, StBronzeDark);
        Hoop8(l, 8, 2.9f, 2.4f, 1.1f, 14.4f, 15.4f, StBronzeDark);
        Plate(l, 8, 2.9f, 1.4f, 14.45f, 14.75f, OvSoot);
    }

    // ---------------- Eisen und danach ----------------

    /// <summary>
    /// Gemeinsamer Unterbau der großen Herde: Steinsockel, Leib aus <paramref name="wall"/>, rechts und vorn rechts grüne Ofenkacheln
    /// mit erhabener Mitte, davor die warme Bank aus Eiche mit rotem Kissen, oben die Eisenplatte. <paramref name="hollow"/>: vorn
    /// links bleibt der Feuerraum frei.
    /// </summary>
    private static void RangeCarcass(List<ModelBox> l, int wall, bool hollow)
    {
        l.Add(new(0, 0, 0.4f, 16, 1, 16, StRubble));
        if (hollow)
        {
            l.Add(new(1.8f, 1, 1.8f, 14, 9, 10.6f, wall));
            l.Add(new(1.8f, 1, 10.6f, 2.8f, 9, 13, wall));
            l.Add(new(7.6f, 1, 10.6f, 14, 9, 13, wall));
            l.Add(new(2.8f, 1, 10.6f, 7.6f, 1.6f, 13, wall));
            l.Add(new(2.8f, 6, 10.6f, 7.6f, 9, 13, wall));
        }
        else l.Add(new(1.8f, 1, 1.8f, 14, 9, 13, wall));
        // Kacheln: rechte Seite und vorn rechts, je Kachel ein Buckel (Raster wie in der Textur)
        l.Add(new(14, 1, 1.8f, 14.5f, 9, 13.5f, StKachel));
        l.Add(new(10, 1, 13, 14, 9, 13.5f, StKachel));
        foreach (float y in (float[])[3, 7])
        {
            foreach (float z in (float[])[4, 8, 12]) l.Add(new(14.5f, y - 0.9f, z - 0.9f, 14.8f, y + 0.9f, z + 0.9f, StKachel));
            l.Add(new(11.1f, y - 0.9f, 13.5f, 12.9f, y + 0.9f, 13.8f, StKachel));
        }
        // Ofenbank um die Kachelecke
        l.Add(new(14.5f, 3.4f, 1.8f, 16, 4.3f, 16, StOak));
        l.Add(new(9.8f, 3.4f, 13.5f, 14.5f, 4.3f, 16, StOak));
        foreach (var (x, z) in new[] { (14.8f, 2f), (14.8f, 14.8f), (10, 14.8f) })
            l.Add(new(x, 1, z, x + 0.9f, 3.4f, z + 0.9f, StOak));
        l.Add(new(10.2f, 4.3f, 13.9f, 14.2f, 5.2f, 15.7f, BlockRegistry.TileClothRed));
        // Herdplatte
        l.Add(new(1, 9, 1.4f, 14.4f, 10.2f, 14.4f, StHob));
    }

    /// <summary>Zwei Kochringe in der Platte; <paramref name="heart"/> füllt die Mitte (Glut, Ruß oder kaltes Gusseisen).</summary>
    private static void RangeRings(List<ModelBox> l, int heart, int ring)
    {
        foreach (float x in (float[])[4.2f, 11.8f])
        {
            Plate(l, x, 8.5f, 1.8f, 9.95f, 10.35f, heart);
            Hoop8(l, x, 8.5f, 3, 1.2f, 10.2f, 10.7f, ring);
        }
    }

    /// <summary>Geschlossene Eisentür mit Bändern und Knauf; durch den Luftschlitz unten sieht man, ob es brennt.</summary>
    private static void RangeDoor(List<ModelBox> l, bool lit)
    {
        l.Add(new(2.8f, 1.6f, 10.6f, 7.6f, 6, 10.9f, lit ? OvGlow : OvSoot));
        l.Add(new(2.8f, 1.6f, 10.9f, 7.6f, 2, 13, lit ? OvGlow : OvCoal));
        // Zarge
        l.Add(new(2.2f, 1.2f, 13, 3, 6.6f, 13.7f, StIron));
        l.Add(new(7.4f, 1.2f, 13, 8.2f, 6.6f, 13.7f, StIron));
        l.Add(new(3, 5.8f, 13, 7.4f, 6.6f, 13.7f, StIron));
        l.Add(new(3, 1.2f, 13, 7.4f, 1.9f, 13.7f, StIron));
        // Türblatt, unten der Luftschlitz mit zwei Stäben
        l.Add(new(3, 3.4f, 13, 7.4f, 5.8f, 13.4f, StCast));
        l.Add(new(3, 1.9f, 13, 3.5f, 3.4f, 13.4f, StCast));
        l.Add(new(6.9f, 1.9f, 13, 7.4f, 3.4f, 13.4f, StCast));
        foreach (float x in (float[])[4.45f, 5.75f]) l.Add(new(x, 1.9f, 13, x + 0.4f, 3.4f, 13.3f, StCast));
        foreach (float y in (float[])[3.7f, 5.1f]) l.Add(new(2.2f, y, 13.7f, 5.4f, y + 0.5f, 14, StIron));
        l.Add(new(6.1f, 4.1f, 13.4f, 7.1f, 5, 14.4f, StNickel));
    }

    /// <summary>
    /// Gemauerter Herd: Ziegel, geschlossene Eisentür, Kachelseite mit warmer Bank, Eisenplatte mit Messingstange, Ziegelkamin mit
    /// Steinkrone und Zugklappe.
    /// </summary>
    private static void BrickStove(List<ModelBox> l, bool lit)
    {
        RangeCarcass(l, StBrick, hollow: true);
        RangeDoor(l, lit);
        RangeRings(l, lit ? OvGlow : OvSoot, StIron);
        // Stange vorn
        l.Add(new(1.4f, 9.3f, 14.9f, 14, 9.9f, 15.4f, StBrass));
        foreach (float x in (float[])[1.8f, 13]) l.Add(new(x, 9.4f, 14.4f, x + 0.6f, 9.8f, 14.9f, StIron));
        // Spritzwand mit Steinsims
        foreach (float x in (float[])[1.4f, 10])
        {
            l.Add(new(x, 10.2f, 1.4f, x + 4.6f, 11.8f, 2.6f, StBrick));
            l.Add(new(x - 0.2f, 11.8f, 1.2f, x + 4.6f, 12.5f, 2.8f, OvStone));
        }
        // Kamin
        l.Add(new(6, 10.2f, 1.4f, 10, 14.8f, 4.8f, StBrick));
        l.Add(new(5.4f, 14.8f, 0.9f, 10.6f, 16, 2, OvStone));
        l.Add(new(5.4f, 14.8f, 4.2f, 10.6f, 16, 5.3f, OvStone));
        l.Add(new(5.4f, 14.8f, 2, 6.6f, 16, 4.2f, OvStone));
        l.Add(new(9.4f, 14.8f, 2, 10.6f, 16, 4.2f, OvStone));
        l.Add(new(6.6f, 14.8f, 2, 9.4f, 15.2f, 4.2f, OvSoot));
        l.Add(new(7, 12.4f, 4.8f, 9, 13, 5.2f, StIron));
        l.Add(new(8.6f, 12.2f, 5.2f, 9.4f, 13.2f, 5.8f, StBrass));
    }

    // ---------------- Mechanik ----------------

    /// <summary>
    /// Trichter hinten links auf der Platte, voll Vorrat: Der Herd füllt sich selbst. Holz mit Eisenbändern, oben offen.
    /// </summary>
    private static void RangeHopper(List<ModelBox> l)
    {
        l.Add(new(2.6f, 10.2f, 2.5f, 4.6f, 11.8f, 4.5f, StIron));
        l.Add(new(2.2f, 11.8f, 2.1f, 5, 12.9f, 4.9f, StOak));
        l.Add(new(1.7f, 12.9f, 1.6f, 5.5f, 14, 5.4f, StOak));
        l.Add(new(1.2f, 14, 1.2f, 6, 15.6f, 1.9f, StOak));
        l.Add(new(1.2f, 14, 4.9f, 6, 15.6f, 5.6f, StOak));
        l.Add(new(1.2f, 14, 1.9f, 1.9f, 15.6f, 4.9f, StOak));
        l.Add(new(5.3f, 14, 1.9f, 6, 15.6f, 4.9f, StOak));
        // Band um den Rand
        l.Add(new(1, 14.4f, 5.6f, 6.2f, 14.9f, 5.75f, StIron));
        l.Add(new(6, 14.4f, 1.2f, 6.15f, 14.9f, 5.6f, StIron));
        l.Add(new(1.05f, 14.4f, 1.2f, 1.2f, 14.9f, 5.6f, StIron));
        l.Add(new(1.9f, 14, 1.9f, 5.3f, 15, 4.9f, BlockRegistry.TileMalt));
        l.Add(new(2.1f, 15, 2.2f, 3.7f, 15.8f, 3.6f, BlockRegistry.TileLeaves));
        l.Add(new(3.7f, 15, 2.9f, 5, 15.7f, 4.2f, BlockRegistry.TileClothRed));
        l.Add(new(2.5f, 15, 3.6f, 3.7f, 15.6f, 4.7f, StEnamel));
        l.Add(new(3.9f, 15, 2, 5, 15.5f, 2.9f, BlockRegistry.TileYolk));
    }

    /// <summary>Schöpfarm von hinten (ab <paramref name="root"/>) in die Lücke zwischen den Töpfen, mit Gelenk und Kelle.</summary>
    private static void RangeArm(List<ModelBox> l, float root)
    {
        l.Add(new(7.2f, 13.4f, root, 8.8f, 15.2f, root + 0.6f, StBrass));
        l.Add(new(7.6f, 14, root + 0.6f, 8.4f, 14.8f, 8.3f, StIron));
        DiscX(l, 8.6f, 14.4f, 0.8f, 7.3f, 8.7f, StBrass);
        l.Add(new(7.75f, 12, 8.35f, 8.25f, 13.8f, 8.85f, StIron));
        // Kelle
        l.Add(new(7.3f, 11, 7.9f, 8.7f, 11.4f, 9.3f, StNickel));
        l.Add(new(7.1f, 11.4f, 7.7f, 8.9f, 12.1f, 8.1f, StNickel));
        l.Add(new(7.1f, 11.4f, 9.1f, 8.9f, 12.1f, 9.5f, StNickel));
        l.Add(new(7.1f, 11.4f, 8.1f, 7.5f, 12.1f, 9.1f, StNickel));
        l.Add(new(8.5f, 11.4f, 8.1f, 8.9f, 12.1f, 9.1f, StNickel));
    }

    /// <summary>
    /// Bratspieß quer vor der Front auf zwei Böcken, mit Fleischgabeln und dem Kettenrad rechts; die Kette läuft an der rechten Seite
    /// nach hinten zum Antrieb.
    /// </summary>
    private static void RangeSpit(List<ModelBox> l)
    {
        foreach (float x in (float[])[0.9f, 13])
        {
            l.Add(new(x, 7.2f, 13, x + 0.8f, 7.9f, 15.9f, StIron));
            l.Add(new(x, 7.9f, 14.5f, x + 0.8f, 9.1f, 14.9f, StIron));
            l.Add(new(x, 7.9f, 15.55f, x + 0.8f, 9.1f, 15.9f, StIron));
        }
        l.Add(new(0.3f, 7.9f, 14.9f, 14.2f, 8.5f, 15.55f, StNickel));
        foreach (float x in (float[])[3.9f, 6.5f, 9.1f])
        {
            l.Add(new(x, 7, 15.05f, x + 0.4f, 9.4f, 15.4f, StNickel));
            l.Add(new(x, 8, 14.2f, x + 0.4f, 8.4f, 16, StNickel));
        }
        // Handknauf links, Kettenrad rechts
        l.Add(new(0, 7.6f, 14.8f, 0.6f, 8.8f, 15.7f, StOak));
        Cog(l, true, 14.9f, 8.2f, 14.8f, 15.5f, 0.8f);
        l.Add(new(15.2f, 8.95f, 8, 15.5f, 9.25f, 14.9f, StIron));
        l.Add(new(15.2f, 7.15f, 8, 15.5f, 7.45f, 14.9f, StIron));
    }

    /// <summary>
    /// Anschluss für eine Welle (0 hinten, 1 links, 2 rechts): Lagerflansch, Wellenstumpf und Eisenmuffe genau wie am Ende einer Achse,
    /// in der Mitte der Blockseite.
    /// </summary>
    private static void ShaftPort(List<ModelBox> l, int side)
    {
        const int shaft = BlockRegistry.TileTransShaft, iron = BlockRegistry.TileTransIron;
        // gebaut von der Blockseite (Tiefe 0) nach innen, dann auf die Seite gelegt
        void Part(float u0, float y0, float u1, float y1, float d0, float d1, int tile) => l.Add(side switch
        {
            0 => new(u0, y0, d0, u1, y1, d1, tile),
            1 => new(d0, y0, u0, d1, y1, u1, tile),
            _ => new(16 - d1, y0, u0, 16 - d0, y1, u1, tile),
        });
        Part(6.25f, 6.25f, 9.75f, 9.75f, 0.9f, side == 2 ? 1.2f : 1.4f, shaft); // Wellenstumpf
        Part(6.6f, 6.6f, 9.4f, 9.4f, 0.2f, 0.9f, StBrass); // Lagerbuchse
        Part(7.25f, 7.25f, 8.75f, 8.75f, 0.1f, 0.2f, OvSoot); // Loch für den Zapfen der Achse
        Part(6, 6, 10, 6.6f, 0, 0.55f, iron); // Eisenreif
        Part(6, 9.4f, 10, 10, 0, 0.55f, iron);
        Part(6, 6.6f, 6.6f, 9.4f, 0, 0.55f, iron);
        Part(9.4f, 6.6f, 10, 9.4f, 0, 0.55f, iron);
        // Lagerflansch auf dem Leib (rechts trägt ihn das Zahnrad)
        if (side == 0) Round(l, true, 8, 8, 2.7f, 1.2f, 1.85f, StIron);
        else if (side == 1) Round(l, false, 8, 8, 2.3f, 1.15f, 1.85f, StIron);
        else Round(l, false, 8, 8, 1.6f, 14.45f, 14.75f, StIron);
    }

    /// <summary>
    /// Herd mit Bratenwender: alles vom Gemauerten Herd in dunklem Klinker, dazu Spieß, Antriebsrad und Wellenanschlüsse (hinten,
    /// links, rechts), Räderwerk an der Rückwand, Trichter und Schöpfarm.
    /// </summary>
    private static void JackRange(List<ModelBox> l, bool lit)
    {
        RangeCarcass(l, StKlinker, hollow: true);
        RangeDoor(l, lit);
        RangeRings(l, lit ? OvGlow : OvSoot, StIron);
        // Kamin mit Messingband und Steinkrone
        l.Add(new(6.2f, 10.2f, 1.4f, 9.8f, 15, 4.6f, StKlinker));
        l.Add(new(6, 13.2f, 1.2f, 10, 13.9f, 4.8f, StBrass));
        l.Add(new(5.8f, 15, 1, 10.2f, 16, 2.2f, OvStone));
        l.Add(new(5.8f, 15, 3.8f, 10.2f, 16, 5, OvStone));
        l.Add(new(5.8f, 15, 2.2f, 7, 16, 3.8f, OvStone));
        l.Add(new(9, 15, 2.2f, 10.2f, 16, 3.8f, OvStone));
        l.Add(new(7, 15, 2.2f, 9, 15.3f, 3.8f, OvSoot));
        // Räderwerk auf der Rückwand rechts
        l.Add(new(9.8f, 10.2f, 1.4f, 14.4f, 14.6f, 2.6f, StOak));
        l.Add(new(10, 14.6f, 1.3f, 14.5f, 15, 2.7f, StBrass));
        Cog(l, true, 11.8f, 12.6f, 2.6f, 3.4f, 1.35f);
        Cog(l, true, 13.7f, 11.2f, 2.6f, 3.2f, 0.65f);
        RangeHopper(l);
        RangeArm(l, 4.6f);
        RangeSpit(l);
        // Antrieb: Zahnrad auf der rechten Welle, Anschlüsse hinten und an den Seiten
        Cog(l, false, 8, 8, 14.8f, 15.35f, 2.6f);
        for (int side = 0; side < 3; side++) ShaftPort(l, side);
    }

    // ---------------- Industrie ----------------

    /// <summary>
    /// Dampfherd: genieteter Stahl ohne Feuer und ohne Tür. Hinten der Rohrstutzen wie an einem Wasserrohr, auf der Platte die
    /// Kesseltrommel mit Sicherheitsventil, vorn Manometer und rotes Ventilrad, rechts Kolben und Schwungrad für den Spieß; Kacheln,
    /// Bank, Trichter und Schöpfarm wie zuvor. Unter Dampf steigt der Zeiger, und am Ventil pufft es.
    /// </summary>
    private static void KitchenRange(List<ModelBox> l, bool lit)
    {
        const int pipe = BlockRegistry.TileWaterPipe;
        RangeCarcass(l, StSteel, hollow: false);
        RangeRings(l, StCast, StNickel);
        // Eckwinkel und Nietreihen
        foreach (var (x, z) in new[] { (1.5f, 12.5f), (1.5f, 1.6f) }) l.Add(new(x, 1, z, x + 0.8f, 9, z + 0.8f, StIron));
        l.Add(new(9.2f, 1, 13, 10, 9, 13.3f, StIron));
        for (float x = 2.6f; x < 9; x += 1.5f)
        {
            Rivet(l, x, 8.2f, 13, x + 0.45f, 8.65f, 13.3f, StNickel);
            Rivet(l, x, 1.2f, 13, x + 0.45f, 1.65f, 13.3f, StNickel);
        }
        for (float z = 3; z < 12; z += 1.75f)
        {
            Rivet(l, 1.5f, 8.2f, z, 1.8f, 8.65f, z + 0.45f, StNickel);
            Rivet(l, 1.5f, 1.35f, z, 1.8f, 1.8f, z + 0.45f, StNickel);
        }
        // Manometer: Messingring, weißes Blatt mit Strichen und rotem Feld, Zeiger
        const float gx = 4.3f, gy = 4.2f;
        Round(l, true, gx, gy, 2.6f, 13, 13.45f, StIron);
        Round(l, true, gx, gy, 2.35f, 13.45f, 13.85f, StBrass);
        Round(l, true, gx, gy, 1.9f, 13.85f, 14.2f, StEnamel);
        // Teilstriche links herum, rechts oben das rote Feld (Winkel gegen den Uhrzeigersinn ab oben)
        ModelBox Mark(float angle, float wide, float inner, float z1, int tile) =>
            new(gx - wide / 2, gy + inner, 14.2f, gx + wide / 2, gy + 1.8f, z1, tile, RotZ: angle, Ox: gx, Oy: gy);
        foreach (float a in (float[])[135, 90, 45, 0]) l.Add(Mark(a, 0.28f, 1.2f, 14.34f, StIron));
        foreach (float a in (float[])[-30, -60, -90]) l.Add(Mark(a, 0.55f, 1.2f, 14.34f, StRed));
        // Zeiger: kalt links unten, unter Dampf oben im roten Feld
        l.Add(new(gx - 0.22f, gy - 0.4f, 14.35f, gx + 0.22f, gy + 1.65f, 14.6f, OvSoot, RotZ: lit ? -42 : 132, Ox: gx, Oy: gy));
        Round(l, true, gx, gy, 0.45f, 14.6f, 14.95f, StBrass);
        // Ventilrad
        const float vx = 8.35f, vy = 4.2f;
        l.Add(new(vx - 0.3f, vy - 0.3f, 13, vx + 0.3f, vy + 0.3f, 14.05f, StBrass));
        foreach (float side in (float[])[-1, 1])
        {
            l.Add(new(vx - 0.6f, vy + side * 1.15f - 0.25f, 14.1f, vx + 0.6f, vy + side * 1.15f + 0.25f, 14.6f, StRed));
            l.Add(new(vx + side * 1.15f - 0.25f, vy - 0.6f, 14.1f, vx + side * 1.15f + 0.25f, vy + 0.6f, 14.6f, StRed));
            foreach (float up in (float[])[-1, 1])
                l.Add(new(vx + side * 0.82f - 0.3f, vy + up * 0.82f - 0.3f, 14.1f, vx + side * 0.82f + 0.3f, vy + up * 0.82f + 0.3f, 14.6f, StRed));
        }
        l.Add(new(vx - 0.9f, vy - 0.18f, 14.15f, vx + 0.9f, vy + 0.18f, 14.4f, StRed));
        l.Add(new(vx - 0.18f, vy - 0.9f, 14.2f, vx + 0.18f, vy + 0.9f, 14.5f, StRed));
        l.Add(new(vx - 0.35f, vy - 0.35f, 14.5f, vx + 0.35f, vy + 0.35f, 14.95f, StBrass));
        // Rohrstutzen hinten, Gegenstück zum Arm des Wasserrohrs (Flansch, Dichtring, Muffe, Kupferrohr)
        l.Add(new(7.2f, 7.2f, 0, 8.8f, 8.8f, 0.2f, OvSoot));
        l.Add(Rod(2, 0.05f, 0.5f, 1.8f, pipe, 0));
        l.Add(Rod(2, 0.05f, 0.5f, 1.7f, pipe, 45));
        l.Add(Rod(2, 0.35f, 1.3f, 2.9f, BlockRegistry.TileSteamFlange, 0));
        l.Add(Rod(2, 1.1f, 1.9f, 2.2f, BlockRegistry.TileSteamGasket, 0));
        l.Add(Rod(2, 1.2f, 1.8f, 1.8f, pipe, 45));
        l.Add(new(7.2f, 9, 0.7f, 8.8f, 11.4f, 1.9f, pipe));
        l.Add(new(7, 11.2f, 0.6f, 9, 12, 2, StBrass));
        // Kupferleitung an der linken Seite
        l.Add(new(0.9f, 5.4f, 2.6f, 1.8f, 6.3f, 12, pipe));
        foreach (float z in (float[])[3.4f, 7, 10.6f]) l.Add(new(0.7f, 5.2f, z, 1.8f, 6.5f, z + 0.8f, StBrass));
        // Kesseltrommel auf zwei Sätteln, Messingbänder, gewölbte Enden
        foreach (float x in (float[])[7, 12]) l.Add(new(x, 10.2f, 1.8f, x + 1.2f, 11, 4.6f, StIron));
        DiscX(l, 3.2f, 12.4f, 2.1f, 6.6f, 14, StSteel);
        foreach (float x in (float[])[7, 10, 13]) DiscX(l, 3.2f, 12.4f, 2.3f, x, x + 0.75f, StBrass);
        DiscX(l, 3.2f, 12.4f, 1.4f, 6, 6.8f, StNickel);
        DiscX(l, 3.2f, 12.4f, 1.4f, 13.9f, 14.7f, StNickel);
        // Sicherheitsventil mit Hebel und Gewicht
        Octo(l, 11.6f, 3.2f, 0.65f, 14.3f, 15.4f, StBrass);
        Octo(l, 11.6f, 3.2f, 1, 15.4f, 16, StBrass);
        l.Add(new(12, 14.8f, 3, 14.2f, 15.2f, 3.4f, StIron));
        l.Add(new(13.6f, 14.2f, 2.7f, 14.8f, 15.4f, 3.7f, StRed));
        RangeHopper(l);
        RangeArm(l, 5);
        RangeSpit(l);
        // Dampfkolben rechts: Leitung von der Trommel, Zylinder, Kolbenstange, Schwungrad
        l.Add(new(14.6f, 11.9f, 2.7f, 15.4f, 12.7f, 3.7f, pipe));
        l.Add(new(14.7f, 9, 2.8f, 15.4f, 11.9f, 3.6f, pipe));
        DiscZ(l, 15.1f, 8, 0.9f, 2.2f, 5, StBrass);
        l.Add(new(14.4f, 6.8f, 2.6f, 15, 9.2f, 3.2f, StIron));
        l.Add(new(14.4f, 6.8f, 4, 15, 9.2f, 4.6f, StIron));
        l.Add(new(14.9f, 7.75f, 5, 15.3f, 8.25f, 8, StNickel));
        RingX(l, 8, 8, 3.1f, 0.8f, 14.9f, 15.6f, StIron);
        l.Add(new(15, 5.5f, 7.7f, 15.4f, 10.5f, 8.3f, StNickel));
        l.Add(new(15, 7.7f, 5.5f, 15.4f, 8.3f, 10.5f, StNickel));
        DiscX(l, 8, 8, 0.8f, 14.5f, 16, StBrass);
    }

    // ---------------- Flammen und Dampf ----------------

    /// <summary>
    /// Wo es im brennenden Herd flackert und raucht und wo der Dampfherd unter Dampf pufft; leer, wenn er kalt ist (auch bei Glut), und
    /// immer beim Elektroherd: Er hat weder Flamme noch Dampf, heiß glühen seine Platten (Kachel im Modell).
    /// </summary>
    public static IReadOnlyList<FireSpot> StoveFlames(ushort id)
    {
        if (!Stoves.IsLit(id) || Stoves.Of(id) is { Electric: true }) return [];
        int facing = Facings.Of(id);
        FireSpot Spot(FireLook look, float x, float y, float z, float width, float height, bool smoke)
        {
            (x, z) = Anvils.Turn(facing, x, z);
            return new FireSpot(look, x, y, z, width, height, smoke);
        }
        FireSpot Fire(float x, float y, float z, float width, float height) => Spot(FireLook.Flame, x, y, z, width, height, false);
        FireSpot Smoke(float x, float y, float z) => Spot(FireLook.Smoke, x, y, z, 2.5f, 0, true);
        return Stoves.Of(id)!.Key switch
        {
            "clay_hearth" => [Fire(8, 2, 12, 3.4f, 3), Smoke(8, 13.5f, 2.9f)],
            "twin_hearth" => [Fire(8, 1.6f, 11.4f, 4.6f, 3.4f), Smoke(8, 15.4f, 2.9f)],
            "brick_stove" => [Fire(5.2f, 2, 12.1f, 3.4f, 2), Smoke(8, 16, 3.1f)],
            "jack_range" => [Fire(5.2f, 2, 12.1f, 3.4f, 2), Smoke(8, 16, 3)],
            "brazier" => [Fire(8, 8.2f, 8, 6.5f, 4.5f), Smoke(8, 12, 8)], // Content/Variants
            "fireplace" or "stone_fireplace" or "white_fireplace" => [Fire(8, 3.2f, 7, 7.5f, 6.5f), Smoke(8, 15.9f, 5)], // Paket House
            _ => [Spot(FireLook.Steam, 11.6f, 16, 3.2f, 2, 0, false)],
        };
    }

    // ---------------- Was darauf steht ----------------

    /// <summary>
    /// Töpfe und Bratgut auf dem Herd (Einträge nach <see cref="Stoves"/>: Topf A, Topf B). Töpfe stehen auf den Ringen, das Bratgut
    /// liegt in einer kleinen Pfanne.
    /// </summary>
    private static void StoveContents(List<ModelBox> list, ushort block, IReadOnlyList<ItemStack> items)
    {
        if (items.Count == 0 || Stoves.Of(block) is not { } kind) return;
        var spots = StovePots[kind.Index];
        var parts = new List<ModelBox>();
        for (int pot = 0; pot < spots.Length; pot++)
        {
            int at = pot == 0 ? Stoves.DisplayPotA : Stoves.DisplayPotB;
            if (at >= items.Count || items[at].IsEmpty) continue;
            ushort id = items[at].Id;
            var spot = spots[pot];
            if (Cooking.IsFireVessel(id)) Place(parts, spot.Scale == 1 ? Toned(Piece(id), items[at]).Select(QuarterTurn) : Toned(Piece(id), items[at]), spot.X, spot.Y, spot.Z, spot.Scale); // die Ösen neben die Rückwand, nicht hinein
            else if (Hardening.HoldsHeat(id)) Place(parts, LyingTool(id, Hardening.Look(items[at])), spot.X, spot.Y + 0.6f, spot.Z, 0.42f); // zum Anlassen
            else PanRoast(parts, id, spot);
        }
        list.AddRange(TurnBoxes(Facings.Of(block), parts));
    }

    /// <summary>Kleine Pfanne mit dem Bratgut auf dem Ring, mit Stiel nach vorn.</summary>
    private static void PanRoast(List<ModelBox> into, ushort id, StoveSpot spot)
    {
        const float r = 2.7f, w = 0.5f;
        float x = spot.X, z = spot.Z, y = spot.Y;
        into.Add(new(x - r, y, z - r, x + r, y + 0.6f, z + r, StCast));
        into.Add(new(x - r, y + 0.6f, z - r, x + r, y + 1.3f, z - r + w, StCast));
        into.Add(new(x - r, y + 0.6f, z + r - w, x + r, y + 1.3f, z + r, StCast));
        into.Add(new(x - r, y + 0.6f, z - r + w, x - r + w, y + 1.3f, z + r - w, StCast));
        into.Add(new(x + r - w, y + 0.6f, z - r + w, x + r, y + 1.3f, z + r - w, StCast));
        into.Add(new(x - 0.45f, y + 0.7f, z + r, x + 0.45f, y + 1.2f, z + r + 1.8f, StCast));
        Place(into, RoastShape(id), x, y + 0.6f, z, 1);
    }

    /// <summary>Was in der Pfanne liegt, um die Mitte mit dem Boden bei y = 0.</summary>
    private static IReadOnlyList<ModelBox> RoastShape(ushort id)
    {
        switch (id)
        {
            case ItemIds.RawMeat:
            case ItemIds.RawBushmeat:
                return
                [
                    new(-1.7f, 0, -1.2f, 1.5f, 0.9f, 1.2f, FillingTile(id)),
                    new(-1.1f, 0.9f, -0.8f, 1, 1.3f, 0.8f, FillingTile(id)),
                    new(1.5f, 0.2f, -0.3f, 2.1f, 0.8f, 0.3f, StEnamel), // Knochen
                ];
            case ItemIds.RawPoultry:
                return
                [
                    new(-1.5f, 0, -1.1f, 0.8f, 1.3f, 1.1f, FillingTile(id)),
                    new(0.8f, 0.1f, -0.6f, 1.6f, 0.9f, 0.6f, FillingTile(id)),
                    new(1.6f, 0.3f, -0.25f, 2.1f, 0.7f, 0.25f, StEnamel),
                ];
            case ItemIds.RawFillet:
                return FilletInPan();
            case ItemIds.Egg:
                return [new(-1.5f, 0, -1.3f, 1.5f, 0.35f, 1.3f, StEnamel), new(-0.6f, 0.35f, -0.6f, 0.6f, 0.9f, 0.6f, BlockRegistry.TileYolk)];
            default:
                int tile = id switch
                {
                    ItemIds.Wheat => BlockRegistry.TileQuernGrain,
                    ItemIds.WoodAsh => BlockRegistry.TileAsh,
                    ItemIds.Flint => BlockRegistry.TileToolFlint,
                    _ => StEnamel, // Kalk
                };
                return [new(-1.6f, 0, -1.4f, 1.6f, 0.6f, 1.4f, tile), new(-0.9f, 0.6f, -0.8f, 0.9f, 1.2f, 0.8f, tile)];
        }
    }
}
