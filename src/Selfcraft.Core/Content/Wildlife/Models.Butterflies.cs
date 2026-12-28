using Selfcraft.Core.Entities;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

public static partial class Models
{
    // ---------------- Der Kescher ----------------

    /// <summary>Mitte und Halbmesser des Kescherreifs (Pixel, aufrecht) und aus wie vielen Stücken er gebogen ist.</summary>
    private const float NetHoopY = 5.75f, NetHoop = 4.5f;

    private const int NetHoopSides = 20, NetBagSides = 14;

    /// <summary>
    /// Der Kescher als Werkzeug (aufrecht, Stiel entlang +Y, Pixel um die Mitte, wie <see cref="Tool"/>): Stock mit Knauf, Lederwicklung und
    /// Kupferhülse, darüber der runde Kupferreif, rundum mit Schnur vernäht, und dahinter (+Z, vom Auge weg) der Netzbeutel, der nach unten
    /// durchhängt und in einem verknoteten Zipfel endet. <paramref name="tiles"/>: erste Kachel nach den Faltern
    /// (<see cref="Content.ButterflyTextures"/>).
    /// </summary>
    private static List<ModelBox> ButterflyNetBody(int tiles)
    {
        int mesh = tiles + Content.ButterflyTextures.Mesh, wood = tiles + Content.ButterflyTextures.Handle, copper = tiles + Content.ButterflyTextures.Hoop;
        int grip = tiles + Content.ButterflyTextures.Grip, cord = BlockRegistry.TileToolCord;
        var list = new List<ModelBox>();
        void B(float x0, float y0, float z0, float x1, float y1, float z1, int tile) => list.Add(new ModelBox(x0, y0, z0, x1, y1, z1, tile));

        // Stiel und Knauf mit Kupferkappe
        B(-0.55f, -10.4f, -0.55f, 0.55f, 0.4f, 0.55f, wood);
        B(-0.8f, -11.2f, -0.8f, 0.8f, -10.4f, 0.8f, wood);
        B(-0.6f, -11.5f, -0.6f, 0.6f, -11.2f, 0.6f, copper);
        // drei Lagen Leder, wo die Faust fasst
        B(-0.74f, -9.2f, -0.74f, 0.74f, -7.75f, 0.74f, grip);
        B(-0.68f, -7.75f, -0.68f, 0.68f, -6.35f, 0.68f, grip);
        B(-0.74f, -6.35f, -0.74f, 0.74f, -4.9f, 0.74f, grip);
        // die Kupferhülse, in der der Reif steckt, mit einem Schnurbund
        B(-0.78f, -0.6f, -0.78f, 0.78f, 1.35f, 0.78f, copper);
        B(-0.9f, -0.1f, -0.9f, 0.9f, 0.45f, 0.9f, cord);

        // Werkzeugkörper drehen jeden Quader um den Ursprung: ein schräges Stück steht darum vor dem Drehen um den Ursprung zurückgedreht da
        void Slanted(float x, float y, float along, float across, float z0, float z1, float degrees, int tile)
        {
            var (s, c) = SinCos(degrees);
            var (ux, uy) = (x * c + y * s, y * c - x * s);
            list.Add(new ModelBox(ux - along / 2, uy - across / 2, z0, ux + along / 2, uy + across / 2, z1, tile, RotZ: degrees));
        }

        // der Reif: rund aus kurzen Stücken, jedes zweite eine Spur dünner, sonst flimmerte es an den Stößen
        float chord = 2 * NetHoop * MathF.Sin(MathF.PI / NetHoopSides) + 0.14f;
        for (int i = 0; i < NetHoopSides; i++)
        {
            float a = 360f * i / NetHoopSides - 90; // das erste Stück unten an der Hülse
            var (s, c) = SinCos(a);
            float deep = i % 2 == 0 ? 0.33f : 0.29f;
            Slanted(NetHoop * c, NetHoopY + NetHoop * s, chord, 0.5f, -deep, deep, a + 90, copper);
        }
        // die Schlaufen, mit denen das Netz am Reif hängt
        for (int i = 1; i < NetHoopSides; i += 2)
        {
            float a = 360f * i / NetHoopSides - 90;
            var (s, c) = SinCos(a);
            Slanted(NetHoop * c, NetHoopY + NetHoop * s, 0.3f, 0.82f, -0.44f, 0.44f, a + 90, cord);
        }

        // der Beutel: Ringe von Netzfeldern, nach hinten enger und tiefer
        (float Z, float Y, float R)[] rings = [(0.2f, NetHoopY, 4.4f), (2.1f, 5.45f, 3.95f), (3.9f, 4.85f, 3.15f), (5.5f, 4f, 2.1f), (6.75f, 3.1f, 0.9f)];
        for (int k = 0; k + 1 < rings.Length; k++)
        for (int i = 0; i < NetBagSides; i++)
            list.Add(NetPanel(rings[k], rings[k + 1], 360f * (i + 0.5f) / NetBagSides, mesh));
        B(-0.85f, 2.25f, 6.68f, 0.85f, 3.95f, 6.9f, mesh);
        B(-0.35f, 2.75f, 6.9f, 0.35f, 3.45f, 7.35f, cord);
        return list;
    }

    /// <summary>
    /// Ein Feld des Netzbeutels zwischen zwei Ringen (Mitte bei x 0, Höhe Y, Halbmesser R) beim Winkel <paramref name="around"/>: eine dünne Platte,
    /// die mit dem Durchhang schräg liegt, um den Ursprung gedreht wie alles am Werkzeug.
    /// </summary>
    private static ModelBox NetPanel((float Z, float Y, float R) from, (float Z, float Y, float R) to, float around, int tile)
    {
        var (sin, cos) = SinCos(around);
        (float X, float Y, float Z) a = (from.R * cos, from.Y + from.R * sin, from.Z), b = (to.R * cos, to.Y + to.R * sin, to.Z);
        var (dx, dy, dz) = (b.X - a.X, b.Y - a.Y, b.Z - a.Z);
        float length = MathF.Sqrt(dx * dx + dy * dy + dz * dz);
        // Neigung nach innen (um X) und Schräglage zur Seite (um Y), danach um Z an die Stelle im Ring
        float outward = (dx * cos + dy * sin) / length, sideways = (-dx * sin + dy * cos) / length;
        float tip = MathF.Asin(-outward), skew = MathF.Asin(-sideways / MathF.Cos(tip));
        float turn = around - 90;
        var c = ((a.X + b.X) / 2, (a.Y + b.Y) / 2, (a.Z + b.Z) / 2);
        var (ts, tc) = SinCos(-turn);
        c = (c.Item1 * tc - c.Item2 * ts, c.Item1 * ts + c.Item2 * tc, c.Item3);
        var (ks, kc) = (MathF.Sin(-skew), MathF.Cos(-skew));
        c = (c.Item1 * kc + c.Item3 * ks, c.Item2, -c.Item1 * ks + c.Item3 * kc);
        var (ps, pc) = (MathF.Sin(-tip), MathF.Cos(-tip));
        c = (c.Item1, c.Item2 * pc - c.Item3 * ps, c.Item2 * ps + c.Item3 * pc);
        float wide = (from.R + to.R) * MathF.Tan(MathF.PI / NetBagSides) * 1.04f;
        return new ModelBox(c.Item1 - wide / 2, c.Item2 - 0.05f, c.Item3 - length / 2, c.Item1 + wide / 2, c.Item2 + 0.05f, c.Item3 + length / 2, tile,
            RotX: tip * 180 / MathF.PI, RotY: skew * 180 / MathF.PI, RotZ: turn, Zoom: 1.5f);
    }

    // ---------------- Der gefangene Falter ----------------

    /// <summary>So weit sind die Flügel angestellt (Grad): innen kaum, außen etwas mehr, so sind sie leicht gewölbt.</summary>
    private const float WingInner = 6, WingOuter = 16;

    /// <summary>
    /// Ein gefangener Falter als Gegenstand, wie ein Präparat: aufrecht, die Oberseite nach vorn (+Z), Kopf oben. Die Flügel sind hauchdünne
    /// Platten mit Umriss und Zeichnung seiner Art (dieselbe Kachel wie beim fliegenden Falter), davor und dahinter der schlanke Leib mit Kopf,
    /// Augen, Brust, gegliedertem Hinterleib, sechs Beinen und zwei Fühlern. Atlasspinner und Brauner Bär haben als Nachtfalter einen dicken
    /// Pelzleib und gefiederte Fühler, der Madagaskar-Sonnenfalter Fadenfühler ohne Kolben. Große Arten sind auch als Gegenstand größer.
    /// </summary>
    public static IReadOnlyList<ModelBox> ButterflySpecimen(int species, int firstTile)
    {
        var s = Butterflies.All[species];
        int wing = firstTile + species, tiles = firstTile + Butterflies.All.Length;
        int skin = tiles + Content.ButterflyTextures.Body, mothFur = tiles + Content.ButterflyTextures.MothFur, tigerFur = tiles + Content.ButterflyTextures.TigerFur;
        bool atlas = s.Key == "atlas_moth", tiger = s.Key == "garden_tiger", threads = s.Key == "madagascan_sunset";
        var list = new List<ModelBox>();
        void B(float x0, float y0, float z0, float x1, float y1, float z1, int tile) => list.Add(new ModelBox(x0, y0, z0, x1, y1, z1, tile));

        SpecimenWings(list, wing);

        // Leib: Nachtfalter sind dick und pelzig
        float plump = atlas ? 1.6f : tiger ? 1.4f : 1;
        void Segment(float half, float deep, float y0, float y1, int tile) => B(8 - half * plump, y0, 8 - deep * plump, 8 + half * plump, y1, 8.15f + deep * plump, tile);
        int chest = atlas ? mothFur : skin, belly = atlas ? mothFur : tiger ? tigerFur : skin;
        Segment(0.68f, 0.72f, 9.15f, 11.55f, chest);
        Segment(0.52f, 0.92f, 8.95f, 11.75f, chest);
        Segment(0.55f, 0.68f, 7.0f, 9.15f, belly);
        Segment(0.48f, 0.58f, 5.2f, 7.0f, belly);
        Segment(0.33f, 0.42f, 3.9f, 5.2f, belly);
        Segment(0.16f, 0.26f, 3.25f, 3.9f, belly);
        if (tiger) Segment(0.72f, 0.76f, 11.3f, 11.75f, tigerFur); // der rote Halskragen
        B(7.36f, 11.7f, 7.38f, 8.64f, 12.75f, 8.8f, skin);  // Kopf
        B(7.55f, 12.7f, 7.55f, 8.45f, 13.0f, 8.6f, skin);
        foreach (int side in (int[])[-1, 1])
        {
            float eye = 8 + side * 0.66f;
            B(eye - 0.24f, 11.95f, 8.1f, eye + 0.24f, 12.55f, 8.9f, tiles + Content.ButterflyTextures.Handle);
        }
        // der eingerollte Rüssel
        B(7.89f, 11.6f, 8.7f, 8.11f, 11.9f, 9.2f, skin);
        B(7.89f, 11.3f, 8.98f, 8.11f, 11.6f, 9.2f, skin);
        B(7.89f, 11.3f, 8.75f, 8.11f, 11.48f, 8.98f, skin);

        foreach (int side in (int[])[-1, 1])
        {
            // Fühler: Glieder, die sich vom Kopf nach außen biegen
            (float X, float Y) at = (8 + side * 0.34f, 12.6f);
            const float Front = 8.45f;
            (float X, float Y) Limb((float X, float Y) from, float length, float lean, float wide, int tile)
            {
                list.Add(new ModelBox(from.X - wide / 2, from.Y, Front - wide / 2, from.X + wide / 2, from.Y + length, Front + wide / 2, tile,
                    RotZ: -side * lean, Ox: from.X, Oy: from.Y, Oz: Front));
                var (sin, cos) = SinCos(lean);
                return (from.X + side * length * sin, from.Y + length * cos);
            }
            if (atlas || tiger)
            {
                float barb = atlas ? 1.15f : 0.7f;
                foreach (var (length, lean) in ((float, float)[])[(1.5f, 38), (1.4f, 52), (0.9f, 66)])
                {
                    var (sin, cos) = SinCos(lean);
                    for (float along = 0.35f; along < length; along += 0.45f)
                    {
                        (float X, float Y) from = (at.X + side * along * sin, at.Y + along * cos);
                        Limb(from, barb * (lean > 60 ? 0.6f : 1), lean - 62, 0.15f, skin);
                        Limb(from, barb * (lean > 60 ? 0.6f : 1), lean + 62, 0.15f, skin);
                    }
                    at = Limb(at, length, lean, 0.22f, skin);
                }
            }
            else
            {
                at = Limb(at, 1.75f, 22, 0.26f, skin);
                at = Limb(at, 1.25f, 38, 0.24f, skin);
                if (threads) Limb(at, 1.0f, 56, 0.2f, skin);
                else Limb(at, 1.0f, 34, 0.55f, skin); // der Kolben
            }

            // drei Beine je Seite: unter der Brust hinaus und dann zum Boden
            foreach (var (y, lift) in ((float, float)[])[(11.1f, 34), (10.25f, -4), (9.4f, -40)])
            {
                (float X, float Y) hip = (8 + side * 0.55f, y);
                var (sin, cos) = SinCos(lift);
                list.Add(new ModelBox(MathF.Min(hip.X, hip.X + side * 1.7f), hip.Y - 0.13f, 6.95f, MathF.Max(hip.X, hip.X + side * 1.7f), hip.Y + 0.13f, 7.21f, skin,
                    RotZ: side * lift, Ox: hip.X, Oy: hip.Y, Oz: 7.08f));
                (float X, float Y) knee = (hip.X + side * 1.7f * cos, hip.Y + 1.7f * sin);
                B(knee.X - 0.12f, knee.Y - 0.12f, 5.9f, knee.X + 0.12f, knee.Y + 0.12f, 7.2f, skin);
                B(MathF.Min(knee.X, knee.X + side * 0.55f), knee.Y - 0.1f, 5.9f, MathF.Max(knee.X, knee.X + side * 0.55f), knee.Y + 0.1f, 6.12f, skin);
            }
        }

        // Spannweite 0,22 bis 0,62 Block im Flug: als Gegenstand zwei Drittel bis volle Größe
        float size = 0.66f + 0.34f * System.Math.Clamp((s.Size - 0.22f) / 0.4f, 0, 1);
        return [.. list.Select(b => ShrunkToMiddle(b, size))];
    }

    /// <summary>
    /// Die zwei Flügel des Präparats, je Seite zwei Felder: das innere leicht, das äußere stärker nach vorn angestellt. Gezeichnet werden nur
    /// Vorder- und Rückseite, an den Kanten stünden sonst dünne Striche in der Luft.
    /// </summary>
    private static void SpecimenWings(List<ModelBox> list, int tile)
    {
        const float Inner = 3.5f, Half = 0.07f, Middle = 8;
        const int Edges = 0b11_0011;
        var (sin, cos) = SinCos(WingInner);
        foreach (int side in (int[])[-1, 1])
        {
            float hinge = 8 + side * Inner, x = 8 + side * Inner * cos, z = Middle + Inner * sin;
            list.Add(new ModelBox(MathF.Min(8, hinge), 0, Middle - Half, MathF.Max(8, hinge), 16, Middle + Half, tile, Hide: Edges,
                RotY: -side * WingInner, Ox: 8, Oy: 8, Oz: Middle));
            // das äußere Feld schließt an die gedrehte Kante an; die Kachel rückt um so viel mit
            list.Add(new ModelBox(MathF.Min(x, x + side * (8 - Inner)), 0, z - Half, MathF.Max(x, x + side * (8 - Inner)), 16, z + Half, tile, Hide: Edges,
                RotY: -side * WingOuter, Ox: x, Oy: 8, Oz: z, Du: (hinge - x) / 16));
        }
    }

    /// <summary>Um die Blockmitte verkleinert; jede Kachel bleibt an ihrem Stück, wie sie war.</summary>
    private static ModelBox ShrunkToMiddle(ModelBox b, float by)
    {
        float At(float v) => 8 + (v - 8) * by;
        float shift = b.Zoom * (1 - 1 / by) / 2;
        return b with
        {
            X0 = At(b.X0), Y0 = At(b.Y0), Z0 = At(b.Z0), X1 = At(b.X1), Y1 = At(b.Y1), Z1 = At(b.Z1), Ox = At(b.Ox), Oy = At(b.Oy), Oz = At(b.Oz),
            Zoom = b.Zoom / by, Du = b.Du + shift, Dv = b.Dv + shift,
        };
    }

    // ---------------- Der fliegende Falter ----------------

    /// <summary>
    /// Ein Flügel eines fliegenden Falters als flache Platte: die halbe Kachel, der Leib liegt in der Mitte (X 0), Kopf nach −Z. Spannweite ein
    /// Block; das Spiel verkleinert sie auf die der Art. Nur Ober- und Unterseite: an den Kanten stünden sonst dünne Striche in der Luft.
    /// </summary>
    public static MeshData ButterflyWing(int tile, bool left)
    {
        const int Edges = 0b11_1100;
        var m = new MeshData();
        Emit(m, [new ModelBox(left ? 0 : 8, 7.9f, 0, left ? 8 : 16, 8.1f, 16, tile, Hide: Edges)], -0.5f, -0.5f, -0.5f, 1, 0);
        return m;
    }

    /// <summary>
    /// Der Leib eines fliegenden Falters, im selben Maß wie die Flügel: Kopf mit Augen, pelzige Brust, verjüngter Hinterleib und zwei Fühler mit
    /// Kolben. <paramref name="tiles"/> wie beim Kescher.
    /// </summary>
    public static MeshData ButterflyBody(int tiles)
    {
        int skin = tiles + Content.ButterflyTextures.Body;
        var boxes = new List<ModelBox>
        {
            new(7.3f, 7.55f, 3.6f, 8.7f, 8.7f, 5.2f, skin), new(7.25f, 7.5f, 5.0f, 8.75f, 8.85f, 8.6f, skin),
            new(7.45f, 7.6f, 8.4f, 8.55f, 8.6f, 11.4f, skin), new(7.65f, 7.7f, 11.2f, 8.35f, 8.45f, 13.2f, skin),
        };
        foreach (int s in new[] { -1, 1 })
        {
            // Auge und Fühler aus vier kurzen Gliedern, die sich überlappen, mit dem Kolben an der Spitze
            boxes.Add(new ModelBox(8 + s * 0.6f - 0.22f, 8.05f, 3.85f, 8 + s * 0.6f + 0.22f, 8.5f, 4.5f, skin));
            for (int i = 0; i < 4; i++)
            {
                float x = 8 + s * (0.5f + 0.34f * i), y = 8.55f + 0.3f * i, z = 3.55f - 0.65f * i;
                boxes.Add(new ModelBox(x - 0.21f, y - 0.2f, z - 0.4f, x + 0.21f, y + 0.2f, z + 0.4f, skin));
            }
            float tip = 8 + s * 1.82f;
            boxes.Add(new ModelBox(tip - 0.34f, 9.45f, 0.75f, tip + 0.34f, 10.1f, 1.5f, skin));
        }
        var m = new MeshData();
        Emit(m, boxes, -0.5f, -0.5f, -0.5f, 1, 0);
        return m;
    }
}
