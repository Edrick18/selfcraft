using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Modelle der Fenster je Epoche (<see cref="EpochWindows"/>), alle mit der Außenseite nach Norden gebaut (−Z) und dann gedreht. Ein Rahmen sitzt nur am Rand der
/// ganzen Fensterfläche; wo daneben dasselbe Fenster steht, trägt jeder die halbe Sprosse oder den halben Pfosten.
/// </summary>
public static partial class Models
{
    /// <summary>Auf welchen Seiten dieselbe Fensterfläche weitergeht, im gebauten Zustand (links ist West).</summary>
    private readonly record struct WindowEdges(bool Left, bool Right, bool Up, bool Down, int Below)
    {
        public static WindowEdges Of(ushort id, int mask)
        {
            var (west, east) = SlopeSides(EpochWindows.Facing(id));
            return new(Joins(mask, west), Joins(mask, east), Joins(mask, 2), Joins(mask, 3), mask & EpochWindows.BelowMask);
        }
    }

    private static List<ModelBox> WindowForm(ushort id, int mask)
    {
        var edges = WindowEdges.Of(id, mask);
        bool open = EpochWindows.IsOpen(id);
        var kind = EpochWindows.KindOf(id);
        var parts = kind switch
        {
            WindowKind.Linen or WindowKind.Parchment or WindowKind.Horn => MembraneWindow(kind, edges, open),
            WindowKind.Bullseye => BullseyeWindow(edges),
            WindowKind.Box => BoxWindow(edges, open),
            WindowKind.Insulated => InsulatedWindow(EpochWindows.SortOf(id), edges, EpochWindows.Position(id)),
            WindowKind.Roof => RoofWindow(EpochWindows.Facing(id), mask, open),
            _ => RoofLight(EpochWindows.Facing(id), mask, open),
        };
        var turned = WindowTurn(EpochWindows.Facing(id), parts);
        return kind is WindowKind.Bullseye or WindowKind.Box ? [.. WoodVariants.Retile(turned, EpochWindows.SortOf(id))] : turned;
    }

    /// <summary>
    /// Wie <see cref="Swing"/>, aber auch für Teile, die schon um eine eigene Achse gedreht sind: Die Achse wandert mit um die Blockmitte.
    /// </summary>
    private static List<ModelBox> WindowTurn(int facing, List<ModelBox> parts)
    {
        facing &= 3;
        if (facing == 0) return parts;
        var turn = new ModelBox(0, 0, 0, 0, 0, 0, 0, RotY: -90 * facing, Ox: 8, Oy: 8, Oz: 8);
        return
        [
            .. parts.Select(p =>
            {
                if (p is { RotX: 0, RotY: 0, RotZ: 0 }) return p with { RotY = -90 * facing, Ox = 8, Oy = 8, Oz = 8 };
                var o = Rotate(turn, p.Ox, p.Oy, p.Oz, normal: false);
                float dx = o.X - p.Ox, dz = o.Z - p.Oz;
                return p with { X0 = p.X0 + dx, X1 = p.X1 + dx, Z0 = p.Z0 + dz, Z1 = p.Z1 + dz, Ox = o.X, Oz = o.Z, RotY = p.RotY - 90 * facing };
            }),
        ];
    }

    /// <summary>Teile um eine Achse schwenken (ein Flügel in seinen Angeln).</summary>
    private static IEnumerable<ModelBox> Hinged(IEnumerable<ModelBox> parts, float rotX, float rotY, float ox, float oy, float oz) =>
        parts.Select(p => p with { RotX = rotX, RotY = rotY, Ox = ox, Oy = oy, Oz = oz });

    private static ModelBox Pane(float x0, float y0, float z0, float x1, float y1, float z1, int tile) => new(x0, y0, z0, x1, y1, z1, tile, Hide: Hidden(SidesX | SidesY));

    // ---------------- Leinen, Pergament, Horn ----------------

    /// <summary>
    /// Ein Rahmen aus entrindeten Stangen, an den Ecken mit Schnur gebunden; darin eine Klappe, oben angeschlagen. Sie ist mit gewachstem Leinen oder Pergament
    /// bespannt oder mit überlappenden Hornplatten ausgelegt. Offen steht sie unten nach außen, ein Stock hält sie.
    /// </summary>
    private static List<ModelBox> MembraneWindow(WindowKind kind, WindowEdges at, bool open)
    {
        bool horn = kind == WindowKind.Horn;
        int wood = horn ? Shelves.TilePlank : Shelves.TileRough, dark = horn ? Shelves.TileDark : Shelves.TileRough, end = horn ? Shelves.TileEnd : Shelves.TileRoughEnd,
            cord = ShT(Shelves.TileCord), peg = ShT(Shelves.TilePeg);
        float x0 = at.Left ? 0.6f : 1.5f, x1 = 16 - (at.Right ? 0.6f : 1.5f), y0 = at.Down ? 0.6f : 1.5f, y1 = 16 - (at.Up ? 0.6f : 1.5f);
        var l = new List<ModelBox>();

        // Rahmen: senkrecht durchgehende Stangen, dazwischen die Riegel; rund wirken sie durch die schmalere zweite Lage
        void Pole(float a0, float b0, float a1, float b1, int grain, bool half, int piece)
        {
            float deep = half ? 1.25f : 1.7f;
            l.Add(Timber(a0, b0, 8 - deep, a1, b1, 8 + deep, wood, end, grain, piece));
            if (half || horn) return;
            const float round = 0.35f;
            l.Add(grain == 1 ? Timber(a0 + round, b0, 8 - deep - 0.3f, a1 - round, b1, 8 + deep + 0.3f, wood, end, 1, piece)
                : Timber(a0, b0 + round, 8 - deep - 0.3f, a1, b1 - round, 8 + deep + 0.3f, wood, end, 0, piece));
        }
        Pole(0, 0, x0, 16, 1, at.Left, 1);
        Pole(x1, 0, 16, 16, 1, at.Right, 2);
        Pole(x0, y1, x1, 16, 0, at.Up, 3);
        Pole(x0, 0, x1, y0, 0, at.Down, 4);
        foreach (bool right in (bool[])[false, true])
        foreach (bool top in (bool[])[false, true])
        {
            if (right ? at.Right : at.Left) continue;
            if (top ? at.Up : at.Down) continue;
            float cx = right ? 16 - 0.75f : 0.75f, cy = top ? 16 - 0.75f : 0.75f;
            if (horn)
            {
                l.Add(new(cx - 0.3f, cy - 0.3f, 6.1f, cx + 0.3f, cy + 0.3f, 9.9f, peg)); // Holznagel
                continue;
            }
            // Bindung: zwei Wicklungen über die Stange, eine über den Riegel
            float y = top ? 16 - 2.1f : 1.55f;
            l.Add(new(cx - 0.83f, y, 5.9f, cx + 0.83f, y + 0.5f, 10.1f, cord));
            l.Add(new(cx - 0.82f, y + (top ? -0.65f : 0.65f), 5.92f, cx + 0.82f, y + 0.45f + (top ? -0.65f : 0.65f), 10.08f, cord));
            float x = right ? 16 - 2.1f : 1.6f;
            l.Add(new(x, cy - 0.83f, 5.91f, x + 0.5f, cy + 0.83f, 10.09f, cord));
        }
        if (!at.Down) // Sohlbank außen und innen
        {
            l.Add(Timber(0, 0, 4.9f, 16, 0.9f, 6.3f, dark, end, 0, 5));
            l.Add(Timber(0, 0, 9.7f, 16, 0.9f, 11.1f, dark, end, 0, 6));
        }

        // die Klappe
        var flap = new List<ModelBox>();
        float a = x0 + 0.1f, b = x1 - 0.1f, c = y0 + 0.1f, d = y1 - 0.1f;
        const float bar = 1;
        flap.Add(Timber(a, c, 7.2f, a + bar, d, 8.7f, wood, end, 1, 7));
        flap.Add(Timber(b - bar, c, 7.2f, b, d, 8.7f, wood, end, 1, 8));
        flap.Add(Timber(a + bar, d - bar, 7.25f, b - bar, d, 8.65f, wood, end, 0, 9));
        flap.Add(Timber(a + bar, c, 7.25f, b - bar, c + bar, 8.65f, wood, end, 0, 10));
        float u0 = a + bar, u1 = b - bar, v0 = c + bar, v1 = d - bar;
        if (horn) HornPlates(flap, u0, v0, u1, v1);
        else
        {
            int skin = HandTile(kind == WindowKind.Linen ? HandcraftPack.TileLinen : HandcraftPack.TileParchment);
            // die Bespannung liegt außen über dem Flügelrahmen und ist herumgeschlagen
            float over = kind == WindowKind.Linen ? 0.55f : 0.35f;
            flap.Add(new(u0 - over, v0 - over, 6.95f, u1 + over, v1 + over, 7.25f, skin));
            // Stäbe innen dahinter, in der Mitte gebunden
            flap.Add(Timber(7.65f, v0, 7.35f, 8.35f, v1, 8.05f, dark, end, 1, 11));
            flap.Add(Timber(u0, (v0 + v1) / 2 - 0.35f, 7.95f, u1, (v0 + v1) / 2 + 0.35f, 8.6f, dark, end, 0, 12));
            float mid = (v0 + v1) / 2;
            flap.Add(new(7.5f, mid - 0.5f, 7.3f, 8.5f, mid + 0.5f, 8.75f, cord));
            if (kind == WindowKind.Parchment)
            {
                // mit Schnur an den Rahmen genäht: kurze Stiche rundherum, außen und innen zu sehen
                for (float y = v0 + 1.1f; y < v1 - 0.6f; y += 2.15f)
                {
                    flap.Add(new(a - 0.06f, y, 6.8f, u0 + 0.5f, y + 0.32f, 8.85f, cord));
                    flap.Add(new(u1 - 0.5f, y, 6.8f, b + 0.06f, y + 0.32f, 8.85f, cord));
                }
                for (float x = u0 + 1.2f; x < u1 - 0.6f; x += 2.15f)
                {
                    flap.Add(new(x, c - 0.06f, 6.82f, x + 0.32f, v0 + 0.5f, 8.83f, cord));
                    flap.Add(new(x, v1 - 0.5f, 6.82f, x + 0.32f, d + 0.06f, 8.83f, cord));
                }
            }
            else
            {
                // Leinen ist mit dünnen Leisten und Pflöckchen aufgespannt
                flap.Add(Timber(a + 0.15f, c + 0.25f, 6.6f, a + 0.75f, d - 0.25f, 6.95f, dark, end, 1, 13));
                flap.Add(Timber(b - 0.75f, c + 0.25f, 6.6f, b - 0.15f, d - 0.25f, 6.95f, dark, end, 1, 14));
                flap.Add(Timber(a + 0.75f, d - 0.8f, 6.62f, b - 0.75f, d - 0.25f, 6.95f, dark, end, 0, 15));
                flap.Add(Timber(a + 0.75f, c + 0.25f, 6.62f, b - 0.75f, c + 0.8f, 6.95f, dark, end, 0, 16));
                foreach (float y in (float[])[c + 1.6f, (c + d) / 2, d - 1.6f])
                foreach (float x in (float[])[a + 0.45f, b - 0.45f])
                    flap.Add(new(x - 0.18f, y - 0.18f, 6.4f, x + 0.18f, y + 0.18f, 6.7f, peg));
            }
        }
        if (!open)
        {
            l.AddRange(flap);
            // Wirbel: ein Stück Holz auf einem Nagel hält sie zu
            l.Add(Timber(7.4f, y0 - 0.45f, 9.75f, 8.6f, y0 + 1, 10.25f, dark, end, 1, 17));
            l.Add(new(7.8f, y0 - 0.1f, 9.9f, 8.2f, y0 + 0.3f, 10.5f, peg));
            return l;
        }
        const float lift = 38;
        float top0 = d, tall = d - c, half = lift / 2;
        l.AddRange(Hinged(flap, lift, 0, 8, top0, 8));
        // der Stützstock von der Sohlbank zur Unterkante der Klappe: die Sehne des Bogens
        float chord = 2 * tall * MathF.Sin(half * MathF.PI / 180);
        l.Add(Timber(11.2f, c + 0.1f, 8 - chord - 0.4f, 11.8f, c + 0.7f, 8.2f, dark, end, 2, 18) with { RotX = half, Ox = 8, Oy = c + 0.4f, Oz = 8 });
        return l;
    }

    /// <summary>Neun dünne Hornplatten, jede liegt oben unter der nächsten, in Leisten mit Pflöcken.</summary>
    private static void HornPlates(List<ModelBox> flap, float u0, float v0, float u1, float v1)
    {
        int horn = HandTile(HandcraftPack.TileHorn), peg = ShT(Shelves.TilePeg);
        float w = (u1 - u0) / 3, h = (v1 - v0) / 3;
        for (int col = 0; col < 3; col++)
        for (int row = 0; row < 3; row++)
        {
            // die obere Platte liegt außen über der unteren: So läuft der Regen ab
            float z = 7.95f - row * 0.28f;
            int k = col * 3 + row;
            // am Rand steckt sie im Holz des Flügels, sonst bliebe ein Spalt
            flap.Add(new(u0 + col * w - (col == 0 ? 0.3f : 0), v0 + row * h - (row == 0 ? 0.3f : 0.6f), z - 0.26f, u0 + (col + 1) * w + (col == 2 ? 0.3f : 0), v0 + (row + 1) * h + (row == 2 ? 0.3f : 0), z, horn, Du: k * 0.31f % 1, Dv: k * 0.47f % 1));
        }
        for (int col = 1; col < 3; col++)
        {
            float x = u0 + col * w;
            flap.Add(Timber(x - 0.35f, v0, 6.75f, x + 0.35f, v1, 7.15f, Shelves.TileDark, Shelves.TileEnd, 1, 20 + col));
            flap.Add(Timber(x - 0.35f, v0, 8.05f, x + 0.35f, v1, 8.55f, Shelves.TileDark, Shelves.TileEnd, 1, 22 + col));
            for (int row = 0; row < 3; row++) flap.Add(new(x - 0.18f, v0 + (row + 0.5f) * h - 0.18f, 6.55f, x + 0.18f, v0 + (row + 0.5f) * h + 0.18f, 8.75f, peg));
        }
        for (int row = 1; row < 3; row++) flap.Add(Timber(u0, v0 + row * h - 0.3f, 8.1f, u1, v0 + row * h + 0.3f, 8.5f, Shelves.TileDark, Shelves.TileEnd, 0, 26 + row));
    }

    // ---------------- Butzenfenster ----------------

    /// <summary>
    /// Vier geblasene Butzen je Block in Bleiruten (die Ringe und Zwickel zeichnet die Kachel), ihre dicken Mitten stehen vor. Innen halten eiserne Windeisen das
    /// weiche Blei, mit Bleihaften daran gebunden.
    /// </summary>
    private static List<ModelBox> BullseyeWindow(WindowEdges at)
    {
        int glass = HandTile(HandcraftPack.TileBullseye), lead = HandTile(HandcraftPack.TileLead), iron = ShT(Shelves.TileIron);
        const int wood = Shelves.TilePlank, dark = Shelves.TileDark, end = Shelves.TileEnd;
        const float frame = 0.9f, fold = 0.12f;
        float x0 = at.Left ? 0 : frame, x1 = at.Right ? 16 : 16 - frame, y0 = at.Down ? 0 : frame, y1 = at.Up ? 16 : 16 - frame;
        // Glas, Blei und Windeisen stecken verschieden tief im Rahmen, sonst bliebe an der Kante ein Spalt
        float In(float edge, float deep) => edge is 0 or 16 ? edge : edge < 8 ? edge - deep : edge + deep;
        var l = new List<ModelBox> { Pane(In(x0, 0.3f), In(y0, 0.3f), 7.75f, In(x1, 0.3f), In(y1, 0.3f), 8.25f, glass) };
        // die Kante der Kuppe nimmt das Glas der Scheibenmitte, nicht das Blei vom Rand der Kachel
        void Boss(float cx, float cy, float r, float z0, float z1, int back)
        {
            l.Add(new(cx - r, cy - r, z0, cx + r, cy + r, z1, glass, Hide: Hidden(SidesX | SidesY | back)));
            l.Add(new(cx - r, cy - r, z0, cx + r, cy + r, z1, glass, Hide: Hidden(SidesY | SidesZ), Du: 0.25f));
            l.Add(new(cx - r, cy - r, z0, cx + r, cy + r, z1, glass, Hide: Hidden(SidesX | SidesZ), Dv: 0.25f));
        }
        // Bleiruten zwischen den Butzen; an der Fuge zum Nachbarn liegt die halbe
        foreach (float x in (float[])[0, 8, 16])
        {
            if (x == 0 && !at.Left || x == 16 && !at.Right) continue;
            l.Add(new(MathF.Max(x - 0.3f, 0), In(y0, 0.2f), 7.45f, MathF.Min(x + 0.3f, 16), In(y1, 0.2f), 8.55f, lead, Grain: 1));
        }
        foreach (float y in (float[])[0, 8, 16])
        {
            if (y == 0 && !at.Down || y == 16 && !at.Up) continue;
            l.Add(new(In(x0, 0.2f), MathF.Max(y - 0.3f, 0), 7.5f, In(x1, 0.2f), MathF.Min(y + 0.3f, 16), 8.5f, lead));
        }
        foreach (float cx in (float[])[4, 12])
        foreach (float cy in (float[])[4, 12])
        {
            // die Abrissstelle der Glasmacherpfeife: eine kleine Kuppe, außen stärker
            Boss(cx, cy, 1, 7.3f, 7.75f, 1 << 4);
            Boss(cx, cy, 0.55f, 7, 7.3f, 1 << 4);
            Boss(cx, cy, 0.8f, 8.25f, 8.55f, 1 << 5);
        }
        foreach (float y in (float[])[4, 12])
        {
            l.Add(new(In(x0, 0.4f), y - 0.22f, 8.85f, In(x1, 0.4f), y + 0.22f, 9.3f, iron));
            foreach (float x in (float[])[0, 8, 16])
            {
                if (x == 0 && !at.Left || x == 16 && !at.Right) continue;
                l.Add(new(MathF.Max(x - 0.28f, 0), y - 0.4f, 8.5f, MathF.Min(x + 0.28f, 16), y + 0.4f, 9.42f, lead));
            }
        }
        // Holzrahmen mit Falz, nur am Rand der Fläche
        void Side(float a0, float a1, float inner0, float inner1, int piece)
        {
            l.Add(Timber(a0, 0, 6.3f, a1, 16, 9.7f, wood, end, 1, piece));
            l.Add(Timber(inner0, In(y0, 0.5f), 7.1f, inner1, In(y1, 0.5f), 8.9f, dark, end, 1, piece + 1));
        }
        if (!at.Left) Side(0, frame, frame - 0.5f, frame + fold, 1);
        if (!at.Right) Side(16 - frame, 16, 16 - frame - fold, 16 - frame + 0.5f, 3);
        if (!at.Up)
        {
            l.Add(Timber(x0, 16 - frame, 6.35f, x1, 16, 9.65f, wood, end, 0, 5));
            l.Add(Timber(In(x0, 0.45f), 16 - frame - fold, 7.15f, In(x1, 0.45f), 16 - frame + 0.5f, 8.85f, dark, end, 0, 6));
        }
        if (!at.Down)
        {
            l.Add(Timber(x0, 0, 6.35f, x1, frame, 9.65f, wood, end, 0, 7));
            l.Add(Timber(In(x0, 0.45f), frame - 0.5f, 7.15f, In(x1, 0.45f), frame + fold, 8.85f, dark, end, 0, 8));
            l.Add(Timber(0, 0, 4.7f, 16, 0.95f, 6.3f, dark, end, 0, 9));
            l.Add(Timber(0, 0.1f, 9.7f, 16, 1, 11.5f, dark, end, 0, 10));
        }
        return l;
    }

    // ---------------- Kastenfenster ----------------

    /// <summary>
    /// Zwei Fenster hintereinander in einem gemeinsamen Futter: außen und innen je zwei Flügel, das Glas in Kitt, oben und unten Fischbänder, innen ein
    /// Olivengriff. Offen stehen alle vier Flügel nach innen; die äußeren sind schmaler und liegen dabei im Kasten.
    /// </summary>
    private static List<ModelBox> BoxWindow(WindowEdges at, bool open)
    {
        const int wood = Shelves.TilePlank, dark = Shelves.TileDark, end = Shelves.TileEnd;
        int glass = GT(Glazing.TileGlass), putty = HandTile(HandcraftPack.TilePutty), iron = ShT(Shelves.TileIron), brass = ShT(Shelves.TileBrass);
        const float front = 2.4f, back = 10.6f;
        float x0 = at.Left ? 0.6f : 1.1f, x1 = 16 - (at.Right ? 0.6f : 1.1f), y0 = at.Down ? 0 : 1.1f, y1 = at.Up ? 16 : 14.9f;
        var l = new List<ModelBox>
        {
            Timber(0, 0, front, x0, 16, back, wood, end, 1, 1), Timber(x1, 0, front, 16, 16, back, wood, end, 1, 2),
        };
        if (!at.Up) l.Add(Timber(x0, y1, front, x1, 16, back, wood, end, 0, 3));
        if (!at.Down)
        {
            l.Add(Timber(x0, 0, front, x1, y0, back, wood, end, 0, 4));
            l.Add(Timber(0, 0, 0.5f, 16, 0.8f, front, dark, end, 0, 5)); // Wasserschenkel außen, darunter die Tropfkante
            l.Add(Timber(0, 0.8f, 1.5f, 16, 1.05f, front, dark, end, 0, 6));
            l.Add(Timber(0, 0.05f, back, 16, 1.05f, 13.4f, wood, end, 0, 7)); // Fensterbank innen
        }
        // Anschläge der äußeren Flügel: Sie sind schmaler, damit sie nach innen durch den Kasten schlagen
        const float stop = 1.9f;
        l.Add(Timber(x0, y0, front + 0.15f, stop, y1, 4.3f, dark, end, 1, 9));
        l.Add(Timber(16 - stop, y0, front + 0.15f, x1, y1, 4.3f, dark, end, 1, 10));

        foreach (bool inner in (bool[])[false, true])
        foreach (bool right in (bool[])[false, true])
        {
            float edge = (!inner ? stop : right ? 16 - x1 : x0) + 0.12f, leaf = 8 - edge - 0.02f, z = inner ? 8.95f : 2.9f;
            const float deep = 1.2f, stile = 1;
            // u: Abstand von der Angel, t: Tiefe von außen nach innen
            void Part(float u0, float b0, float t0, float u1, float b1, float t1, int tile, int ends, int grain, int hide = 0, float shift = 0)
            {
                float a0, a1, z0, z1;
                if (!open) (a0, a1, z0, z1) = (edge + u0, edge + u1, z + t0, z + t1);
                else (a0, a1, z0, z1) = (edge + deep - t1, edge + deep - t0, z + u0, z + u1); // um die Angel nach innen: Die Außenseite zeigt zur Mitte
                if (right) (a0, a1) = (16 - a1, 16 - a0);
                l.Add(new(a0, b0, z0, a1, b1, z1, tile, ends, Grain: open && grain == 0 ? 2 : grain, Hide: hide, Du: shift * 0.37f % 1, Dv: shift * 0.61f % 1));
            }
            float low = at.Down ? 0 : y0 + 0.05f, high = at.Up ? 16 : y1 - 0.05f;
            int w = ShT(wood), d = ShT(dark), e = ShT(end), set = (inner ? 20 : 30) + (right ? 5 : 0);
            Part(0, low, 0, stile, high, deep, w, e, 1, 0, set);
            Part(leaf - stile, low, 0, leaf, high, deep, w, e, 1, 0, set + 1);
            float g0 = at.Down ? 0.3f : low + 1.15f, g1 = at.Up ? 15.7f : high - stile;
            Part(stile, low, 0.02f, leaf - stile, g0, deep - 0.02f, w, e, 0, 0, set + 2);
            Part(stile, g1, 0.02f, leaf - stile, high, deep - 0.02f, w, e, 0, 0, set + 3);
            Part(stile, 7.7f, 0.1f, leaf - stile, 8.3f, deep - 0.1f, w, e, 0, 0, set + 4); // Sprosse
            Part(stile, g0, 0.55f, leaf - stile, g1, 0.7f, glass, -1, -1, Hidden((open ? SidesZ : SidesX) | SidesY));
            // Kittfase außen um jede Scheibe
            foreach (var (p0, p1) in ((float, float)[])[(g0, 7.7f), (8.3f, g1)])
            {
                const float k = 0.28f;
                Part(stile, p0, 0.3f, leaf - stile, p0 + k, 0.55f, putty, -1, -1);
                Part(stile, p1 - k, 0.3f, leaf - stile, p1, 0.55f, putty, -1, -1);
                Part(stile, p0 + k, 0.3f, stile + k, p1 - k, 0.55f, putty, -1, -1);
                Part(leaf - stile - k, p0 + k, 0.3f, leaf - stile, p1 - k, 0.55f, putty, -1, -1);
            }
            // Fischbänder
            foreach (float y in (float[])[2.9f, 11.9f])
            {
                Part(-0.14f, y, deep - 0.25f, 0.3f, y + 1.3f, deep + 0.2f, iron, -1, 1);
                Part(0.3f, y + 0.25f, deep, 0.75f, y + 1.05f, deep + 0.1f, iron, -1, 1);
            }
            if (!inner && !at.Down) Part(0.2f, low + 0.15f, -0.55f, leaf - 0.15f, low + 0.75f, 0, d, e, 0, 0, set + 6); // Wetterschenkel
            if (!right) continue;
            Part(leaf - 0.35f, low, inner ? deep : -0.3f, leaf + (open ? 0 : 0.45f), high, inner ? deep + 0.3f : 0, d, e, 1, 0, set + 7); // Schlagleiste
            if (!inner) continue;
            // Olive auf ihrer Rosette
            if (at.Down) continue;
            float h = at.Up ? 12.4f : 6.2f;
            Part(leaf - 0.3f, h - 0.8f, deep + 0.3f, leaf + (open ? 0 : 0.4f), h + 0.8f, deep + 0.45f, brass, -1, 1);
            Part(leaf - 0.12f, h - 0.2f, deep + 0.45f, leaf + 0.22f, h + 0.2f, deep + 0.95f, brass, -1, 1);
            if (open) Part(leaf - 1.1f, h - 0.25f, deep + 0.95f, leaf + 0.3f, h + 0.25f, deep + 1.35f, brass, -1, 0);
            else Part(leaf - 0.2f, h - 0.75f, deep + 0.95f, leaf + 0.3f, h + 0.75f, deep + 1.35f, brass, -1, 1);
        }
        return l;
    }

    // ---------------- Isolierglas ----------------

    /// <summary>So weit kippt und öffnet ein Isolierglasflügel (Grad).</summary>
    private const float SashTilt = 6, SashSwing = 32;

    /// <summary>
    /// Schlanke glatte Profile, zwei Scheiben mit Abstandhalter und schwarzer Dichtung, außen eine Blechbank. Übereinander ist es ein einziger hoher Flügel: Er
    /// kippt um seine Unterkante oder schwenkt um die linke Angel nach innen.
    /// </summary>
    private static List<ModelBox> InsulatedWindow(int colour, WindowEdges at, int position)
    {
        int body = HandTile(HandcraftPack.TileProfile + colour), white = HandTile(HandcraftPack.TileProfile), seal = HandTile(HandcraftPack.TileSeal), glass = HandTile(HandcraftPack.TileInsulated),
            steel = GT(Glazing.TileHinge), sheet = colour == 1 ? body : HandTile(HandcraftPack.TileLead);
        int grain = colour == 2 ? 1 : -1, across = colour == 2 ? 0 : -1;
        float x0 = at.Left ? 0.8f : 1.4f, x1 = 16 - (at.Right ? 0.8f : 1.4f), y0 = at.Down ? 0 : 1.4f, y1 = at.Up ? 16 : 14.6f;
        var l = new List<ModelBox>
        {
            new(0, 0, 5.8f, x0, 16, 9.6f, body, Grain: grain), new(x1, 0, 5.8f, 16, 16, 9.6f, body, Grain: grain),
            // Anschlag mit Dichtung
            new(x0, y0, 6, x0 + 0.5f, y1, 7, body, Grain: grain), new(x1 - 0.5f, y0, 6, x1, y1, 7, body, Grain: grain),
            new(x0 + 0.02f, y0, 7, x0 + 0.42f, y1, 7.15f, seal), new(x1 - 0.42f, y0, 7, x1 - 0.02f, y1, 7.15f, seal),
        };
        if (!at.Up)
        {
            l.Add(new(x0, y1, 5.82f, x1, 16, 9.58f, body, Grain: across));
            l.Add(new(x0 + 0.5f, y1 - 0.5f, 6.02f, x1 - 0.5f, y1, 6.98f, body, Grain: across));
        }
        if (!at.Down)
        {
            l.Add(new(x0, 0, 5.82f, x1, y0, 9.58f, body, Grain: across));
            l.Add(new(x0 + 0.5f, y0, 6.02f, x1 - 0.5f, y0 + 0.5f, 6.98f, body, Grain: across));
            l.Add(new(0, 0.55f, 3.1f, 16, 0.85f, 5.95f, sheet, RotX: -6, Ox: 8, Oy: 0.7f, Oz: 5.9f)); // Blechbank mit Gefälle
            l.Add(new(0, 0, 3.2f, 16, 0.5f, 3.5f, sheet));
            l.Add(new(0, 0, 9.6f, 16, 0.8f, 13, colour == 0 ? white : body, Grain: across)); // Fensterbank innen
            l.Add(new(0.02f, -0.02f, 12.7f, 15.98f, 0.82f, 13.25f, colour == 0 ? white : body, Grain: across));
            foreach (float x in (float[])[4.6f, 11.4f]) l.Add(new(x - 0.6f, 0.95f, 5.7f, x + 0.6f, 1.2f, 5.85f, seal)); // Entwässerung
        }

        var sash = new List<ModelBox>();
        const float wide = 1.25f, near = 7.2f, far = 10.2f;
        float a = x0 + 0.08f, b = x1 - 0.08f, c = at.Down ? 0 : y0 + 0.08f, d = at.Up ? 16 : y1 - 0.08f, c1 = at.Down ? 0 : c + wide, d1 = at.Up ? 16 : d - wide;
        sash.Add(new(a, c, near, a + wide, d, far, body, Grain: grain));
        sash.Add(new(b - wide, c, near, b, d, far, body, Grain: grain));
        if (!at.Down) sash.Add(new(a + wide, c, near + 0.02f, b - wide, c1, far - 0.02f, body, Grain: across));
        if (!at.Up) sash.Add(new(a + wide, d1, near + 0.02f, b - wide, d, far - 0.02f, body, Grain: across));
        float g0 = a + wide, g1 = b - wide;
        foreach (float z in (float[])[7.9f, 9.3f]) sash.Add(Pane(g0, c1, z - 0.1f, g1, d1, z + 0.1f, glass));
        // Dichtung innen und außen, dazwischen der blanke Abstandhalter
        foreach (var (z0, z1, size, tile) in ((float, float, float, int)[])[(7.45f, 7.8f, 0.3f, seal), (9.4f, 9.75f, 0.3f, seal), (8.05f, 9.15f, 0.42f, sheet)])
        {
            sash.Add(new(g0, c1, z0, g0 + size, d1, z1, tile));
            sash.Add(new(g1 - size, c1, z0, g1, d1, z1, tile));
            if (!at.Down) sash.Add(new(g0 + size, c1, z0, g1 - size, c1 + size, z1, tile));
            if (!at.Up) sash.Add(new(g0 + size, d1 - size, z0, g1 - size, d1, z1, tile));
        }
        if (!at.Down)
        {
            // Griff: zu hängt er, zum Öffnen liegt er quer, gekippt steht er nach oben
            float h = at.Up ? 13 : 8, x = b - wide / 2;
            sash.Add(new(x - 0.38f, h - 1, far, x + 0.38f, h + 1, far + 0.22f, steel));
            sash.Add(new(x - 0.25f, h - 0.25f, far + 0.22f, x + 0.25f, h + 0.25f, far + 0.95f, steel));
            sash.Add(position switch
            {
                0 => new(x - 0.27f, h - 3, far + 0.75f, x + 0.27f, h + 0.27f, far + 1.2f, steel),
                1 => new(x - 0.27f, h - 0.27f, far + 0.75f, x + 0.27f, h + 3, far + 1.2f, steel),
                _ => new(x - 3, h - 0.27f, far + 0.75f, x + 0.27f, h + 0.27f, far + 1.2f, steel),
            });
            sash.Add(new(a - 0.3f, c + 0.3f, far - 0.3f, a + 0.3f, c + 2, far + 0.25f, steel)); // Ecklager
        }
        if (!at.Up) sash.Add(new(a - 0.3f, d - 1.7f, far - 0.3f, a + 0.3f, d - 0.2f, far + 0.24f, steel)); // Scherenlager

        if (position == 1)
        {
            // ganz unten beginnt der Flügel; weiter oben steht er schon entsprechend schräg, ab dem dritten Block nur noch parallel versetzt
            int below = System.Math.Min(at.Below, 2);
            float foot = below == 0 ? c : -16 * below + 1.48f, lean = MathF.Sin(SashTilt * MathF.PI / 180);
            if (below < 2) l.AddRange(Hinged(sash, SashTilt, 0, 8, foot, far));
            else
            {
                float shift = -foot * lean;
                l.AddRange(sash.Select(p => p with { Z0 = p.Z0 + shift, Z1 = p.Z1 + shift }));
            }
            if (!at.Up)
            {
                float off = below < 2 ? (d - foot) * lean : -foot * lean;
                l.Add(new(a + 2, d - 0.35f, 9.3f, a + 2.5f, d - 0.15f, far + off - 0.3f, steel)); // Kippschere
                l.Add(new(a + 0.6f, d - 0.5f, 9.35f, a + 2.5f, d - 0.3f, 9.75f, steel));
            }
        }
        else if (position == 2) l.AddRange(Hinged(sash, 0, -SashSwing, a, 8, far));
        else l.AddRange(sash);
        return l;
    }

    // ---------------- Dachfenster und Oberlicht ----------------

    /// <summary>
    /// Dachfenster für schräge Dächer, in der Neigung der Ziegeldächer und des Glasdachs: außen eine Einfassung aus Blech, innen helles Holz, darin ein
    /// Schwingflügel mit zwei Scheiben, der sich um seine Mitte dreht. Gebaut nach Norden ansteigend, alles unter 45° um die Blockmitte.
    /// </summary>
    private static List<ModelBox> RoofWindow(int facing, int mask, bool open)
    {
        const float half = 11.3137f; // halbe Länge der Schräge
        int cover = HandTile(HandcraftPack.TileProfile + 1), seal = HandTile(HandcraftPack.TileSeal), glass = HandTile(HandcraftPack.TileInsulated), brass = ShT(Shelves.TileBrass),
            plank = ShT(Shelves.TilePlank), end = ShT(Shelves.TileEnd);
        var (west, east) = SlopeSides(facing);
        bool left = Joins(mask, west), right = Joins(mask, east), up = (mask & Glazing.SlopeUp) != 0, down = (mask & Glazing.SlopeDown) != 0;
        float x0 = left ? 0.7f : 1.5f, x1 = 16 - (right ? 0.7f : 1.5f), top = 8 - half, foot = 8 + half, z0 = top + (up ? 0.7f : 1.6f), z1 = foot - (down ? 0.7f : 1.6f);
        ModelBox At(float ax, float ay, float az, float bx, float by, float bz, int tile, int grain = -1, int hide = 0) =>
            new(ax, ay, az, bx, by, bz, tile, tile == plank ? end : -1, RotX: 45, Ox: 8, Oy: 8, Oz: 8, Hide: hide, Grain: grain);
        var l = new List<ModelBox>
        {
            // Blendrahmen aus Holz, darüber die Blechabdeckung
            At(0, 6.2f, top, x0, 8.7f, foot, plank, 2), At(x1, 6.2f, top, 16, 8.7f, foot, plank, 2),
            At(x0, 6.22f, top, x1, 8.68f, z0, plank, 0), At(x0, 6.22f, z1, x1, 8.68f, foot, plank, 0),
            At(0, 8.7f, top, x0 + 0.15f, 9.35f, foot, cover), At(x1 - 0.15f, 8.7f, top, 16, 9.35f, foot, cover),
            At(x0 + 0.15f, 8.72f, top, x1 - 0.15f, 9.33f, z0 + 0.15f, cover), At(x0 + 0.15f, 8.72f, z1 - 0.15f, x1 - 0.15f, 9.33f, foot, cover),
        };
        if (!left) l.Add(At(0.05f, 8.2f, top, 0.5f, 9.6f, foot, cover)); // aufgestellte Kante der Einfassung
        if (!right) l.Add(At(15.5f, 8.2f, top, 15.95f, 9.6f, foot, cover));

        var sash = new List<ModelBox>();
        const float wide = 1.2f;
        float a = x0 + 0.1f, b = x1 - 0.1f, c = z0 + 0.1f, d = z1 - 0.1f;
        sash.Add(At(a, 6.7f, c, a + wide, 8.5f, d, plank, 2));
        sash.Add(At(b - wide, 6.7f, c, b, 8.5f, d, plank, 2));
        sash.Add(At(a + wide, 6.72f, c, b - wide, 8.48f, c + wide, plank, 0));
        sash.Add(At(a + wide, 6.72f, d - wide, b - wide, 8.48f, d, plank, 0));
        sash.Add(At(a + 0.15f, 8.5f, c + 0.1f, a + wide + 0.2f, 8.95f, d - 0.1f, cover));
        sash.Add(At(b - wide - 0.2f, 8.5f, c + 0.1f, b - 0.15f, 8.95f, d - 0.1f, cover));
        sash.Add(At(a + wide + 0.2f, 8.5f, c + 0.1f, b - wide - 0.2f, 8.93f, c + wide + 0.2f, cover));
        sash.Add(At(a + wide + 0.2f, 8.5f, d - wide - 0.2f, b - wide - 0.2f, 8.93f, d - 0.1f, cover));
        float g0 = a + wide, g1 = b - wide, h0 = c + wide, h1 = d - wide;
        foreach (float y in (float[])[7.3f, 8.2f]) sash.Add(At(g0, y - 0.1f, h0, g1, y + 0.1f, h1, glass, -1, Hidden(SidesX | SidesZ)));
        sash.Add(At(g0, 7.4f, h0, g0 + 0.35f, 8.1f, h1, seal));
        sash.Add(At(g1 - 0.35f, 7.4f, h0, g1, 8.1f, h1, seal));
        sash.Add(At(g0 + 0.35f, 7.4f, h0, g1 - 0.35f, 8.1f, h0 + 0.35f, seal));
        sash.Add(At(g0 + 0.35f, 7.4f, h1 - 0.35f, g1 - 0.35f, 8.1f, h1, seal));
        // Griffleiste oben innen, auf zwei Haltern
        sash.Add(At(a + 2.2f, 5.5f, c + 0.35f, b - 2.2f, 5.95f, c + 0.8f, brass));
        foreach (float x in (float[])[a + 2.8f, b - 3.3f]) sash.Add(At(x, 5.9f, c + 0.3f, x + 0.5f, 6.75f, c + 0.85f, brass));
        l.AddRange(open ? sash.Select(p => p with { RotX = 45 - 26 }) : sash); // die Oberkante schwingt herein, die Unterkante hinaus
        foreach (float x in (float[])[x0 - 0.05f, x1 - 0.35f]) l.Add(At(x, 6.9f, 7.3f, x + 0.4f, 8.3f, 8.7f, brass)); // Drehlager

        if (Glazing.HasGable((ushort)(Glazing.Slope + facing), mask))
        {
            int wood = GT(Glazing.TileBatten), rail = GT(Glazing.TileBattenLong), cut = GT(Glazing.TileFrameEnd);
            bool sill = (mask & Glazing.GableBelow) == 0, post = (mask & Glazing.GableBehind) == 0;
            if (sill) l.Add(new(7.5f, 0, post ? 1 : 0, 8.5f, 1, 14.4f, rail, cut, TopTile: wood));
            if (post) l.Add(new(7.5f, 0, 0, 8.5f, 14.4f, 1, GT(Glazing.TileFrame), cut));
        }
        return l;
    }

    /// <summary>
    /// Oberlicht fürs Flachdach: ein Kranz, darauf ein Flügel mit zwei Scheiben. Nebeneinander bleibt nur eine schmale Sprosse. Offen hebt er sich an der Seite
    /// gegenüber den Angeln, eine Spindel hält ihn.
    /// </summary>
    private static List<ModelBox> RoofLight(int facing, int mask, bool open)
    {
        int cover = HandTile(HandcraftPack.TileProfile + 1), white = HandTile(HandcraftPack.TileProfile), seal = HandTile(HandcraftPack.TileSeal), glass = HandTile(HandcraftPack.TileInsulated),
            steel = GT(Glazing.TileHinge), brass = ShT(Shelves.TileBrass);
        var (west, east) = SlopeSides(facing);
        int north = (facing & 3) switch { 0 => 5, 1 => 0, 2 => 4, _ => 1 };
        bool left = Joins(mask, west), right = Joins(mask, east), back = Joins(mask, north), front = Joins(mask, north ^ 1);
        static float Curb(bool joined) => joined ? 0.5f : 1.7f;
        static (float, float) High(bool joined) => joined ? (10.2f, 12.6f) : (7, 12.6f);
        float x0 = Curb(left), x1 = 16 - Curb(right), z0 = Curb(back), z1 = 16 - Curb(front);
        var l = new List<ModelBox>();
        var (lo, hi) = High(left);
        l.Add(new(0, lo, 0, x0, hi, 16, white));
        (lo, hi) = High(right);
        l.Add(new(x1, lo, 0, 16, hi, 16, white));
        (lo, hi) = High(back);
        l.Add(new(x0, lo + 0.02f, 0, x1, hi - 0.02f, z0, white));
        (lo, hi) = High(front);
        l.Add(new(x0, lo + 0.02f, z1, x1, hi - 0.02f, 16, white));
        // Blechkragen außen herum
        if (!left) l.Add(new(0, 11, 0, 0.35f, 13.1f, 16, cover));
        if (!right) l.Add(new(15.65f, 11, 0, 16, 13.1f, 16, cover));
        if (!back) l.Add(new(0.35f, 11, 0, 15.65f, 13.08f, 0.35f, cover));
        if (!front) l.Add(new(0.35f, 11, 15.65f, 15.65f, 13.08f, 16, cover));

        var sash = new List<ModelBox>();
        const float wide = 1.1f, y0 = 12.6f, y1 = 14.4f;
        float a = left ? 0.15f : 0.6f, b = right ? 15.85f : 15.4f, c = back ? 0.15f : 0.6f, d = front ? 15.85f : 15.4f;
        sash.Add(new(a, y0, c, a + wide, y1, d, cover));
        sash.Add(new(b - wide, y0, c, b, y1, d, cover));
        sash.Add(new(a + wide, y0 + 0.02f, c, b - wide, y1 - 0.02f, c + wide, cover));
        sash.Add(new(a + wide, y0 + 0.02f, d - wide, b - wide, y1 - 0.02f, d, cover));
        float g0 = a + wide, g1 = b - wide, h0 = c + wide, h1 = d - wide;
        foreach (float y in (float[])[13, 13.9f]) sash.Add(new(g0, y - 0.1f, h0, g1, y + 0.1f, h1, glass, Hide: Hidden(SidesX | SidesZ)));
        sash.Add(new(g0, 13.1f, h0, g0 + 0.35f, 13.8f, h1, seal));
        sash.Add(new(g1 - 0.35f, 13.1f, h0, g1, 13.8f, h1, seal));
        sash.Add(new(g0 + 0.35f, 13.1f, h0, g1 - 0.35f, 13.8f, h0 + 0.35f, seal));
        sash.Add(new(g0 + 0.35f, 13.1f, h1 - 0.35f, g1 - 0.35f, 13.8f, h1, seal));
        sash.Add(new(7.3f, 12.1f, d - wide + 0.1f, 8.7f, y0, d - 0.3f, steel)); // Öse der Spindel
        const float lift = 24;
        l.AddRange(open ? Hinged(sash, -lift, 0, 8, 12.9f, c) : sash);
        foreach (float x in (float[])[3.6f, 11.4f]) l.Add(new(x, 12.3f, c - 0.15f, x + 1, 13.3f, c + 0.45f, steel)); // Bänder
        // Spindeltrieb mit Kurbelöse am Kranz
        float arm = d - 0.9f - c, rise = open ? arm * MathF.Sin(lift * MathF.PI / 180) : 0, back0 = open ? arm * (1 - MathF.Cos(lift * MathF.PI / 180)) : 0;
        l.Add(new(7.4f, 8.6f, z1 - 1.1f, 8.6f, 10.4f, z1, steel));
        l.Add(new(7.75f, 7.4f, z1 - 0.8f, 8.25f, 8.6f, z1 - 0.3f, brass));
        float reach = MathF.Sqrt((rise + 2) * (rise + 2) + back0 * back0);
        l.Add(new(7.78f, 10.2f, z1 - 0.77f, 8.22f, 10.2f + reach, z1 - 0.33f, brass, RotX: -MathF.Atan2(back0, rise + 2) * 180 / MathF.PI, Ox: 8, Oy: 10.2f, Oz: z1 - 0.55f));
        return l;
    }

    // ---------------- Gegenstände ----------------

    /// <summary>Scheiben als Werkstoff: drei Hornplatten, zwei Butzen, eine Isolierglasscheibe mit Abstandhalter.</summary>
    private static List<ModelBox> WindowPaneForm(ushort id)
    {
        var l = new List<ModelBox>();
        if (id == HandIds.HornPane)
        {
            int horn = HandTile(HandcraftPack.TileHorn);
            for (int k = 0; k < 3; k++)
                l.Add(new(3.4f + k * 0.5f, 3 + k * 0.4f, 7.2f + k * 0.6f, 12.4f + k * 0.5f, 12.4f + k * 0.4f, 7.6f + k * 0.6f, horn, RotZ: k * 9 - 9, Ox: 8, Oy: 8, Oz: 8, Du: k * 0.3f, Dv: k * 0.4f));
            return l;
        }
        if (id == HandIds.BullseyePane)
        {
            int glass = HandTile(HandcraftPack.TileBullseye), rim = GT(Glazing.TileRim);
            void Disc(float cx, float cy, float z)
            {
                // die Kachel trägt vier Butzen: hier wird die erste auf die Scheibe gelegt
                const float r = 2.8f, s = r * 0.4142f;
                for (int k = 0; k < 2; k++)
                    l.Add(new(cx - r, cy - s - k * 0.1f, z + k * 0.1f, cx + r, cy + s + k * 0.1f, z + 0.6f - k * 0.1f, glass, RotZ: k * 90, Ox: cx, Oy: cy, Oz: z + 0.3f, Du: (4 - cx) / 16, Dv: (cy - 4) / 16));
                l.Add(new(cx - r * 0.72f, cy - r * 0.72f, z + 0.2f, cx + r * 0.72f, cy + r * 0.72f, z + 0.4f, glass, Du: (4 - cx) / 16, Dv: (cy - 4) / 16));
                MfRing(l, cx, cy, z - 0.1f, z + 0.7f, r - 0.1f, r + 0.35f, rim);
                l.Add(new(cx - 0.6f, cy - 0.6f, z - 0.3f, cx + 0.6f, cy + 0.6f, z + 0.9f, rim));
            }
            Disc(4.9f, 10.4f, 8.8f);
            Disc(11.1f, 9.3f, 7.9f);
            Disc(7.3f, 4.9f, 7);
            return l;
        }
        int pane = HandTile(HandcraftPack.TileInsulated), seal = HandTile(HandcraftPack.TileSeal), edge = HandTile(HandcraftPack.TileLead);
        foreach (float z in (float[])[7.3f, 8.5f]) l.Add(new(2.6f, 1.8f, z, 13.4f, 14.2f, z + 0.25f, pane));
        foreach (var (size, z0, z1, tile) in ((float, float, float, int)[])[(0.35f, 7.5f, 8.55f, seal), (0.75f, 7.6f, 8.45f, edge)])
        {
            l.Add(new(2.6f, 1.8f, z0, 2.6f + size, 14.2f, z1, tile));
            l.Add(new(13.4f - size, 1.8f, z0, 13.4f, 14.2f, z1, tile));
            l.Add(new(2.6f + size, 1.8f, z0, 13.4f - size, 1.8f + size, z1, tile));
            l.Add(new(2.6f + size, 14.2f - size, z0, 13.4f - size, 14.2f, z1, tile));
        }
        return l;
    }
}
