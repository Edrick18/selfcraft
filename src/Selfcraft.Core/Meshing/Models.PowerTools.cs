using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Bohrhammer und Kettensäge. Beide liegen längs in der Hand wie jedes andere Werkzeug, nur zeigt die Spitze nach vorn statt nach oben: Hinten
/// sitzt ein geschlossener Bügelgriff, dessen senkrechter Holm durch die Faust geht (<see cref="ToolGrip"/>), davor der Motor, vorn Schwert oder
/// Bohrer. In der aufrechten Lage der Werkzeugformen ist vorn +Y, oben −X und rechts +Z.
/// </summary>
public static partial class Models
{
    private static List<ModelBox>? BuildPowered(ushort id) => id switch
    {
        Items.ItemIds.PowerDrill => PowerDrillShape(),
        Items.ItemIds.Chainsaw => ChainsawShape(),
        _ => EpochTool(id), // Akkugeräte (Paket Epochs)
    };

    /// <summary>Teile eines Elektrowerkzeugs, angegeben in vorn, oben und rechts (Pixel ab der Mitte des Gegenstands).</summary>
    private sealed class PowerParts
    {
        public readonly List<ModelBox> List = [];

        /// <summary>Gerader Quader: von hinten nach vorn, von unten nach oben, von links nach rechts.</summary>
        public void Box(float back, float front, float low, float high, float left, float right, int tile) =>
            List.Add(new(-high, back, left, -low, front, right, tile));

        /// <summary>Dasselbe, links und rechts gleich weit.</summary>
        public void Box(float back, float front, float low, float high, float half, int tile) => Box(back, front, low, high, -half, half, tile);

        /// <summary>
        /// Gedrehter Quader um seine Mitte: erst um die Längsachse gerollt, dann die Nase um <paramref name="pitch"/> Grad gehoben. Werkzeuge werden
        /// als Ganzes noch einmal um den Ursprung gedreht (<see cref="ModelBox.Spun"/>), darum steckt die Lage im Quader und nicht im Drehpunkt.
        /// </summary>
        public void Piece(float at, float up, float side, float length, float height, float width, int tile, float pitch = 0, float roll = 0)
        {
            var (s, c) = MathF.SinCos(pitch * MathF.PI / 180);
            float x = -up * c + at * s, y = up * s + at * c, z = side;
            (s, c) = MathF.SinCos(roll * MathF.PI / 180);
            (x, z) = (x * c - z * s, x * s + z * c);
            List.Add(new(x - height / 2, y - length / 2, z - width / 2, x + height / 2, y + length / 2, z + width / 2, tile, RotY: roll, RotZ: pitch));
        }

        /// <summary>Gerade Strebe in der Längsebene zwischen zwei Punkten (vorn, oben), an beiden Enden um <paramref name="over"/> verlängert.</summary>
        public void Strut(float at0, float up0, float at1, float up1, float thick, float half, int tile, float over = 0.2f, float side = 0) =>
            Piece((at0 + at1) / 2, (up0 + up1) / 2, side, MathF.Sqrt((at1 - at0) * (at1 - at0) + (up1 - up0) * (up1 - up0)) + 2 * over, thick, 2 * half, tile,
                MathF.Atan2(up1 - up0, at1 - at0) * 180 / MathF.PI);

        /// <summary>
        /// Achteckige Walze um die Längsachse aus vier überkreuzten Platten. Ihre Enden liegen je 0,08 Pixel hintereinander: enger beieinander kürzte
        /// <see cref="Separate(IReadOnlyList{ModelBox})"/> die Platten. Für schmale Ringe ist das zu viel, siehe <see cref="Ring"/>.
        /// </summary>
        public void Drum(float back, float front, float r, int tile, float up = 0)
        {
            for (int k = 0; k < 4; k++) Piece((back + front) / 2, up, 0, front - back - k * 0.16f, 2 * r, 2 * r * 0.4142f, tile, roll: k * 45);
        }

        /// <summary>Achteckiger Ring um die Längsachse, Wandstärke <paramref name="wall"/>; jedes zweite der acht Stücke ist kaum merklich schmaler.</summary>
        public void Ring(float back, float front, float r, float wall, int tile, float up = 0)
        {
            for (int k = 0; k < 8; k++)
            {
                var (s, c) = MathF.SinCos(k * 45 * MathF.PI / 180);
                float mid = r - wall / 2;
                Piece((back + front) / 2, up + mid * c, mid * s, front - back - k % 2 * 0.16f, wall, 2 * r * 0.4142f, tile, roll: k * 45);
            }
        }

        /// <summary>
        /// Runde Scheibe an der Seite, von <paramref name="left"/> bis <paramref name="right"/>, aus Streifen wie ein Kreis aus Bildpunkten: große aus
        /// fünf, kleine (Naben, Muttern) aus drei, sonst wären die äußersten so dünn, dass ihre Ränder flimmerten.
        /// </summary>
        public void Disc(float at, float up, float r, float left, float right, int tile)
        {
            var strips = r < 0.6f
                ? ((float, float, float)[])[(-0.5f, 0.5f, 1), (0.5f, 1, 0.5f), (-1, -0.5f, 0.5f)]
                : [(-0.41f, 0.41f, 1), (0.41f, 0.74f, 0.74f), (-0.74f, -0.41f, 0.74f), (0.74f, 1, 0.41f), (-1, -0.74f, 0.41f)];
            foreach (var (low, high, half) in strips) Box(at - half * r, at + half * r, up + low * r, up + high * r, left, right, tile);
        }
    }

    /// <summary>
    /// Kettensäge: flacher Motor aus dunklem Guss mit oranger Haube, dahinter der Bügelgriff, darüber schräg der Rohrbügel, davor der Handschutz;
    /// vorn das lange Schwert mit runder Nase, um die einzeln die Glieder und Zähne der Kette laufen. Zwischen Haube und Schwert liegt die
    /// Kupferwicklung des Motors offen.
    /// </summary>
    private static List<ModelBox> ChainsawShape()
    {
        int paint = ElTile(ElPaint), rubber = Electrics.TileRubber, cast = BlockRegistry.TileSteamCast, iron = ElTile(ElChain), brass = BlockRegistry.TileSteamBrass,
            steel = StNickel, bright = BlockRegistry.TileToolEdge0 + 4, copper = ElTile(ElCoilAcross);
        var p = new PowerParts();

        // Bügelgriff: der Holm in der Faust, oben und unten nach vorn an den Motor
        p.Box(-7.5f, -6.5f, -1.5f, 2.4f, 0.5f, rubber);
        p.Strut(-7, 2.4f, -6.5f, 2.8f, 0.85f, 0.5f, rubber);
        p.Strut(-6.5f, 2.8f, -3.4f, 2.3f, 0.85f, 0.5f, rubber);
        p.Strut(-7, -1.5f, -6.5f, -1.85f, 0.6f, 0.45f, rubber);           // flach nach vorn, sonst schaute er unter der Faust heraus
        p.Strut(-6.5f, -1.85f, -3.4f, -1.2f, 0.6f, 0.45f, rubber);
        p.Box(-4.8f, -4.2f, 1.1f, 2.2f, 0.28f, StRed);                   // Abzug unter dem oberen Holm

        // Motor: Gehäuse unten, Haube oben, rundum gebrochene Kanten
        p.Box(-3.9f, 2.2f, -2, 0.4f, 1.45f, cast);
        p.Box(-3.6f, 1.9f, -2.4f, -1.9f, 1.05f, iron);
        p.Box(-3.8f, 0, 0.4f, 1.8f, 1.35f, paint);
        p.Box(-3.5f, -0.3f, 1.8f, 2.4f, 0.9f, paint);
        p.Drum(-0.6f, 1.8f, 1.2f, copper, 0.7f);                         // Wicklung
        p.Ring(1.6f, 2.15f, 1.4f, 0.5f, brass, 0.7f);
        // links der Lüfter mit Messingnabe, rechts der Kettenraddeckel mit zwei Muttern
        p.Disc(-2.1f, -0.8f, 1, -1.75f, -1.35f, Electrics.TileHousing);
        p.Disc(-2.1f, -0.8f, 0.4f, -2, -1.65f, brass);
        for (int k = 0; k < 3; k++) p.Box(-0.4f + k * 0.7f, -0.1f + k * 0.7f, -1.6f, 0, -1.65f, -1.35f, iron);
        p.Box(-0.8f, 3.2f, -1.6f, 0.8f, 1.35f, 1.75f, iron);
        foreach (float at in (float[])[0.6f, 2]) p.Disc(at, -0.4f, 0.38f, 1.7f, 2.05f, brass);

        // Rohrbügel: links tief am Gehäuse, quer über die Haube, nach hinten geneigt
        const float lean = 18;
        void Bow(float up, float side, float height, float width, float roll = 0)
        {
            var (s, c) = MathF.SinCos(lean * MathF.PI / 180);
            p.Piece(0.6f - up * s, up * c, side, 0.6f, height, width, rubber, lean, roll);
        }
        foreach (float s in (float[])[-1, 1])
        {
            Bow(1.15f, 2.2f * s, 4.5f, 0.6f);
            Bow(3.65f, 1.9f * s, 1.2f, 0.6f, 45 * s);
            Bow(-0.8f, 1.8f * s, 0.6f, 1);
        }
        Bow(3.95f, 0, 0.6f, 3.4f);
        // Handschutz davor
        foreach (float s in (float[])[-1, 1]) p.Strut(2.3f, 1.4f, 3, 3, 0.35f, 0.2f, iron, side: 0.85f * s);
        p.Strut(2.9f, 2.8f, 3.4f, 3.6f, 0.4f, 1.25f, iron);

        // Schwert mit Schlitzen, davor die Krallen
        const float axis = -0.4f, nose = 10.9f, half = 0.8f;
        p.Box(2, nose, axis - half, axis + half, 0.2f, steel);
        p.Disc(nose, axis, half, -0.2f, 0.2f, steel);
        for (int k = 0; k < 3; k++) p.Box(4.4f + k * 2.1f, 5.6f + k * 2.1f, axis - 0.2f, axis + 0.2f, 0.26f, iron);
        foreach (float up in (float[])[axis + 1.5f, axis - 1.9f]) p.Box(2.1f, 2.9f, up, up + 0.4f, 0.8f, steel);
        // Kette: abwechselnd ein dunkles Glied und ein heller Zahn, oben, unten und um die Nase
        for (int k = 0; k < 9; k++)
            foreach (float s in (float[])[-1, 1])
            {
                float at = 2.3f + k * 0.98f + (s > 0 ? 0 : 0.3f), mid = axis + s * (half + 0.22f);
                p.Piece(at, mid, 0, 0.62f, 0.44f, 0.76f, iron);
                p.Piece(at + 0.5f, mid + s * 0.12f, 0, 0.42f, 0.68f, 0.56f, bright);
            }
        for (int k = 0; k < 7; k++)
        {
            float turn = 78 - k * 26, r = half + (k % 2 == 0 ? 0.22f : 0.34f);
            var (s, c) = MathF.SinCos(turn * MathF.PI / 180);
            p.Piece(nose + r * c, axis + r * s, 0, k % 2 == 0 ? 0.44f : 0.68f, 0.6f, k % 2 == 0 ? 0.76f : 0.56f, k % 2 == 0 ? iron : bright, turn);
        }
        return p.List;
    }

    /// <summary>
    /// Bohrhammer: schlanker liegender Motor aus dunklem Eisen, in der Mitte die Kupferwicklung hinter vier Stegen, dann Getriebekopf und Bohrfutter mit
    /// Ring, vorn der lange gewendelte Bohrer. Hinten der Bügelgriff, vorn schräg nach links unten der Zusatzgriff.
    /// </summary>
    private static List<ModelBox> PowerDrillShape()
    {
        int paint = ElTile(ElPaint), rubber = Electrics.TileRubber, cast = BlockRegistry.TileSteamCast, iron = ElTile(ElChain), housing = Electrics.TileHousing,
            brass = BlockRegistry.TileSteamBrass, steel = StNickel, bright = BlockRegistry.TileToolEdge0 + 4, copper = ElTile(ElCoilAcross);
        const float axis = 0.6f;
        var p = new PowerParts();

        // Bügelgriff
        p.Box(-7.5f, -6.5f, -2, 2.6f, 0.5f, rubber);
        p.Strut(-7, 2.6f, -6.5f, 3, 0.85f, 0.5f, rubber);
        p.Strut(-6.5f, 3, -3.8f, 1.9f, 0.85f, 0.5f, rubber);
        p.Strut(-7, -2, -6.5f, -2.3f, 0.7f, 0.5f, rubber);
        p.Strut(-6.5f, -2.3f, -3.6f, -0.8f, 0.7f, 0.5f, rubber);
        p.Box(-5.2f, -4.6f, 0.9f, 1.8f, 0.28f, StRed);

        // Motor: hinten der Lagerdeckel, dann Mantel mit Rippen, Wicklung hinter Stegen, Messingring
        p.Ring(-4.6f, -3.5f, 1.45f, 0.5f, cast, axis);
        p.Drum(-4.4f, -2, 0.98f, iron, axis);
        p.Drum(-3.9f, -1.1f, 1.8f, housing, axis);
        p.Ring(-3.6f, -3, 1.95f, 0.15f, paint, axis);
        for (int k = 0; k < 8; k++)
        {
            var (s, c) = MathF.SinCos(k * 45 * MathF.PI / 180); // Lüftungsschlitze, einer je Seite
            p.Piece(-2, axis + 1.8f * c, 1.8f * s, 1.2f, 0.2f, 0.45f, rubber, roll: k * 45);
        }
        p.Drum(-1.8f, 0.8f, 1.45f, copper, axis);
        for (int k = 0; k < 4; k++)
        {
            var (s, c) = MathF.SinCos((k * 90 + 45) * MathF.PI / 180);
            p.Piece(-0.3f, axis + 1.6f * c, 1.6f * s, 1.8f, 0.4f, 0.55f, housing, roll: k * 90 + 45);
        }
        p.Ring(0.4f, 1, 1.85f, 0.5f, brass, axis);
        // Getriebekopf in zwei Stufen, Bohrfutter mit Ring
        p.Ring(0.7f, 2.2f, 1.6f, 0.45f, cast, axis);
        p.Ring(1.8f, 2.8f, 1.2f, 0.3f, cast, axis);
        p.Ring(2.4f, 4.2f, 0.95f, 0.35f, steel, axis);
        p.Ring(3.1f, 3.7f, 1.1f, 0.15f, iron, axis);
        p.Drum(3.4f, 4.9f, 0.62f, iron, axis);

        // Zusatzgriff: Schelle um den Getriebekopf, Griff schräg nach links unten
        p.Ring(1.2f, 1.8f, 1.75f, 0.15f, iron, axis);
        const float down = 0.7071f;
        void Grip(float from, float to, float thick, int tile) =>
            p.Piece(1.5f, axis - (from + to) / 2 * down, -(from + to) / 2 * down, thick, to - from, thick, tile, roll: -45);
        Grip(1.4f, 2.4f, 0.6f, steel);
        Grip(2.3f, 2.7f, 1.5f, rubber);
        Grip(2.6f, 5.2f, 1.05f, rubber);
        Grip(5.1f, 5.5f, 1.4f, rubber);

        // Bohrer: ein schmaler Kern, darum die Wendel in kleinen Stufen, vorn die Spitze
        p.Piece(8.4f, axis, 0, 7.4f, 0.5f, 0.5f, iron, roll: 45);
        for (int k = 0; k < 22; k++) p.Piece(4.95f + k * 0.33f, axis, 0, 0.35f, 1.3f, 0.38f, steel, roll: k * 27);
        p.Piece(12.1f, axis, 0, 0.5f, 0.95f, 0.45f, bright, roll: 234);
        p.Piece(12.4f, axis, 0, 0.5f, 0.5f, 0.3f, bright, roll: 234);
        return p.List;
    }
}
