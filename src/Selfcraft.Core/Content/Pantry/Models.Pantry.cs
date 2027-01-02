using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using House = Selfcraft.Core.Content.HousePack;
using T = Selfcraft.Core.Content.PantryTiles;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Geräte des Pakets Pantry. Bei Blickrichtung 0 gebaut: vorn ist +Z, dann gedreht. Der Block zeigt das leere Gerät; was darin ist, kommt aus <see cref="PantryShown"/>
/// obendrauf, und was sich dreht (Rösttrommel, Rührspatel), zeichnet das Spiel selbst (<see cref="PantryDrum"/>, <see cref="PantrySpatula"/>). Maße in Pixeln.
/// </summary>
public static partial class Models
{
    private static int PnIron => Ck(Clutter.TileIron);
    private static int PnWood => Ck(Clutter.TileOak);
    private static int PnGlass => Glazing.Tile(Glazing.TileClear);
    private static int PnWater => Hs(House.TileBath);

    /// <summary>Runder Körper aus schrägen Tafeln, unten und oben mit einem Deckel; je Höhe und Halbmesser von unten nach oben.</summary>
    private static void PnTurned(List<ModelBox> l, float cx, float cz, int tile, params (float Y, float R)[] p)
    {
        PnWall(l, cx, cz, 0.35f, tile, p);
        if (p[0].R > 0.6f) PnDisc(l, cx, cz, p[0].R * 0.97f, p[0].Y + 0.02f, p[0].Y + 0.3f, tile);
        if (p[^1].R > 0.35f) PnDisc(l, cx, cz, p[^1].R * 0.97f, p[^1].Y - 0.3f, p[^1].Y - 0.02f, tile);
    }

    /// <summary>Hohle Wand aus Tafeln, die der Schräge zwischen zwei Höhen folgen: glatt wie auf der Drehscheibe, ohne Stufen.</summary>
    private static void PnWall(List<ModelBox> l, float cx, float cz, float thick, int tile, params (float Y, float R)[] p)
    {
        float widest = p.Max(q => q.R);
        int n = widest > 4.4f ? 12 : widest > 1.8f ? 8 : 6;
        for (int i = 0; i + 1 < p.Length; i++)
        {
            var (a, b) = (p[i], p[i + 1]);
            float dy = b.Y - a.Y, dr = b.R - a.R, lean = MathF.Atan2(dr, dy), slope = MathF.Sqrt(dy * dy + dr * dr), grow = MathF.Tan(MathF.PI / n);
            float mid = (a.Y + b.Y) / 2, r = (a.R + b.R) / 2, up = r * MathF.Sin(lean), far = r * MathF.Cos(lean);
            int cuts = System.Math.Max(1, (int)MathF.Ceiling(MathF.Abs(dr) * grow / 0.16f)); // schmalere Stücke zum engen Ende hin, sonst stehen dort die Ecken vor
            for (int c = 0; c < cuts; c++)
            {
                float from = slope * (c / (float)cuts - 0.5f) - (c == 0 ? 0.05f : 0), to = slope * ((c + 1) / (float)cuts - 0.5f) + (c == cuts - 1 ? 0.05f : 0);
                float half = MathF.Max(a.R + dr * c / cuts, a.R + dr * (c + 1) / cuts) * grow + 0.02f;
                int hide = (c < cuts - 1 ? 1 : 0) | (c > 0 ? 2 : 0);
                for (int k = 0; k < n; k++) // erst kippen, dann um die Achse stellen
                    l.Add(new(cx - half, mid + up + from, cz + far - thick, cx + half, mid + up + to + (c == cuts - 1 ? k % 2 * 0.02f : 0), cz + far, tile,
                        RotX: lean * 180 / MathF.PI, RotY: k * 360f / n, Ox: cx, Oy: mid, Oz: cz, Hide: hide, Du: k * 0.13f, Dv: a.Y * 0.03f));
            }
        }
    }

    /// <summary>Halbmesser einer solchen Wand in einer Höhe.</summary>
    private static float PnAt((float Y, float R)[] p, float y)
    {
        for (int i = 0; i + 1 < p.Length; i++)
            if (y < p[i + 1].Y) return p[i].R + (p[i + 1].R - p[i].R) * MathF.Max(0, (y - p[i].Y) / (p[i + 1].Y - p[i].Y));
        return p[^1].R;
    }

    /// <summary>Flüssigkeit hinter Glas: folgt innen der Wand und hat oben einen glatten Spiegel.</summary>
    private static void PnFill(List<ModelBox> l, float cz, float top, int tile, float inset, (float Y, float R)[] wall)
    {
        var part = wall.Where(q => q.Y < top - 0.05f).Append((Y: top, R: PnAt(wall, top))).Select(q => (q.Y, q.R - inset)).ToArray();
        PnWall(l, 8, cz, 0.4f, tile, part);
        PnDisc(l, 8, cz, part[^1].Item2, top - 0.15f, top + 0.02f, tile, hide: 0b111110);
    }

    /// <summary>Achteckige Platte mit sauberer Kante.</summary>
    private static void PnPlate(List<ModelBox> l, float cx, float cz, float r, float y0, float y1, int tile)
    {
        LsRing(l, r, r * 0.3f, y0, y1, r > 4.4f ? 12 : 8, tile, cx, cz);
        PnDisc(l, cx, cz, r * 0.86f, y0 + 0.04f, y1 - 0.04f, tile);
    }

    private static readonly (float Y, float R)[] JugGlass = [(0.3f, 3.5f), (1, 4), (2.2f, 4.15f), (3.8f, 3.8f), (5, 3), (6.2f, 2.1f)],
        CarafeGlass = [(1.9f, 2.6f), (2.6f, 3), (3.8f, 3.1f), (5.4f, 2.8f), (6.8f, 2.2f)],
        CauldronTin = [(0.6f, 4.3f), (1.3f, 4.95f), (2.4f, 5.6f), (4.1f, 6), (6.6f, 6.25f)],
        CrockWall = [(0.2f, 4.5f), (1.6f, 5.3f), (4, 5.8f), (7, 5.8f), (9, 5.3f), (10.2f, 4.8f)],
        LoafTray = [(0.2f, 4.5f), (2, 5), (4, 5), (5.4f, 4.6f)];

    /// <summary>Runde Fläche (Spiegel, Bohnenbett, Boden) aus schmalen Streifen nebeneinander: oben eine einzige glatte Ebene ohne Kerben.</summary>
    private static void PnDisc(List<ModelBox> l, float cx, float cz, float r, float y0, float y1, int tile, int hide = 0)
    {
        int n = System.Math.Clamp((int)MathF.Ceiling(r * 3), 5, 20) | 1; // ungerade: kein Stoß in der Mitte
        float w = 2 * r / n;
        for (int k = 0; k < n; k++)
        {
            float z = -r + (k + 0.5f) * w, half = MathF.Sqrt(r * r - z * z);
            l.Add(LsBox(cx - half, y0, cz - r + k * w, cx + half, y1, cz - r + (k + 1) * w, tile, hide));
        }
    }

    /// <summary>Der Spiegel einer Flüssigkeit: nur die Haut, damit unten nichts durch die schräge Wand sticht.</summary>
    private static void PnSkin(List<ModelBox> l, float r, float top, int tile) => PnSkin(l, 8, 8, r, top, tile);
    private static void PnSkin(List<ModelBox> l, float cx, float cz, float r, float top, int tile) => PnDisc(l, cx, cz, r, top - 0.12f, top, tile, hide: 0b111110);

    /// <summary>So weit reicht der Spiegel in dieser Höhe: bis in die Wand, aber nicht durch sie hindurch.</summary>
    private static float CauldronWide(float top) => PnAt(CauldronTin, top) + 0.1f;
    private static float CrockWide(float top) => PnAt(CrockWall, top) - 0.35f;

    private static List<ModelBox> Stood(List<ModelBox> l, int mask, int facing)
    {
        l = WreckQuarter(l, facing);
        if ((mask & PantryShapes.OverFire) == 0) return l;
        LsRing(l, 5.6f, 0.9f, -0.95f, -0.15f, 12, PnIron);
        for (int i = 0; i < 3; i++) // die Beine stehen weit genug außen, dass sie das Feuer nicht berühren
        {
            float a = (i * 120 + 45) * MathF.PI / 180, s = MathF.Sin(a), c = MathF.Cos(a);
            PnRun(l, 0.42f, PnIron, (8 + s * 5.3f, -0.5f, 8 + c * 5.3f), (8 + s * 6.6f, -6, 8 + c * 6.6f), (8 + s * 7.2f, -15.6f, 8 + c * 7.2f));
            l.Add(LsTurned(8 + s * 7.5f, -15.75f, 8 + c * 7.5f, 0.7f, 0.25f, 1, PnIron, ry: i * 120 + 45));
            PnRod(l, 8 + s * 5.3f, -0.55f, 8 + c * 5.3f, 8 + s * 2.6f, -0.45f, 8 + c * 2.6f, 0.32f, PnIron); // Zapfen nach innen, darauf sitzt der Topf
        }
        return l;
    }

    // ---------------- Geräte ----------------

    private static void KettleShape(List<ModelBox> l)
    {
        int copper = Pn(T.Copper), wood = PnWood;
        PnTurned(l, 8, 8, copper, (0, 4.2f), (0.8f, 4.85f), (2.3f, 5), (3.8f, 4.7f), (5.1f, 4), (6.1f, 3.15f), (6.9f, 2.3f));
        LsRing(l, 2.7f, 0.4f, 6.7f, 7.15f, 8, copper);
        PnTurned(l, 8, 8, copper, (7, 2.25f), (7.6f, 1.8f), (8, 0.9f));
        PnBerry(l, 8, 8.5f, 8, 0.75f, wood);
        PnRun(l, 0.78f, copper, (12, 2.6f, 8), (13.6f, 3.9f, 8), (14.2f, 5.6f, 8));
        PnRun(l, 0.58f, copper, (14.15f, 5.4f, 8), (14.9f, 6.5f, 8), (15.7f, 6.7f, 8));
        foreach (int side in (int[])[-1, 1]) // der Bügel steht quer zur Tülle
        {
            l.Add(LsTurned(8, 5.6f, 8 + side * 3.9f, 0.75f, 0.7f, 0.35f, copper));
            PnRun(l, 0.3f, PnIron, (8, 5.7f, 8 + side * 4), (8, 9, 8 + side * 4), (8, 10.9f, 8 + side * 2.6f));
        }
        PnRod(l, 8, 11, 5.3f, 8, 11, 10.7f, 0.68f, wood);
    }

    private static void RoastPanShape(List<ModelBox> l)
    {
        int iron = PnIron;
        PnPlate(l, 8, 8, 5.55f, 0, 0.6f, iron);
        PnWall(l, 8, 8, 0.5f, iron, (0.1f, 5.6f), (2.6f, 6.6f));
        LsRing(l, 6.75f, 0.55f, 2.5f, 2.85f, 12, iron);
        PnRun(l, 0.5f, iron, (14, 1.9f, 8), (16.5f, 2.9f, 8));
        PnRod(l, 16.3f, 2.85f, 8, 21, 4.6f, 8, 0.72f, PnWood);
        LsRing(l, 0.8f, 0.3f, 4.55f, 4.9f, 8, iron, 21.5f, 8);
        l.Add(LsTurned(8, 2.1f, 1.5f, 1, 0.3f, 0.5f, iron)); // kleiner Ausguss
    }

    /// <summary>Kohlen in der Wanne unter der Trommel, kalt oder glühend.</summary>
    private static void TroughCoals(List<ModelBox> l, bool lit)
    {
        int coal = MaterialFormParts.Tile(MaterialFormParts.Coal);
        for (int i = 0; i < 9; i++)
        {
            float x = 4.2f + i % 3 * 3.8f + PnRand(20, i), z = 5.6f + i / 3 * 2.3f + PnRand(21, i) * 0.7f;
            l.Add(LsTurned(x, 2, z, 0.9f, 0.55f, 0.8f, lit && i % 4 != 3 ? BlockRegistry.TileEmbers : coal, ry: i * 47, rx: i * 13 % 20));
        }
    }

    /// <summary>Das Gestell der Rösttrommel: zwei Böcke, dazwischen die Feuerwanne.</summary>
    private static void DrumStand(List<ModelBox> l, bool lit)
    {
        int iron = PnIron;
        foreach (float x in (float[])[1.6f, 14.4f])
        {
            PnRod(l, x, 0.2f, 2.4f, x, 9.1f, 7.4f, 0.5f, iron);
            PnRod(l, x, 0.2f, 13.6f, x, 9.1f, 8.6f, 0.5f, iron);
            PnRod(l, x, 3.2f, 4.2f, x, 3.2f, 11.8f, 0.36f, iron);
            SteamRound(l, 0, x - 0.55f, x + 0.55f, 9.3f, 8, 1.3f, iron);
            foreach (float z in (float[])[2.2f, 13.8f]) l.Add(LsTurned(x, 0.2f, z, 0.85f, 0.2f, 1.1f, iron));
        }
        l.Add(LsBox(3, 1, 4.3f, 13, 1.6f, 11.7f, iron));
        foreach (float z in (float[])[4, 11.5f]) l.Add(LsBox(2.7f, 1.2f, z, 13.3f, 3.4f, z + 0.5f, iron));
        foreach (float x in (float[])[2.6f, 12.9f]) l.Add(LsBox(x, 1.25f, 4.2f, x + 0.5f, 3.35f, 11.8f, iron));
        foreach (float x in (float[])[4, 8, 12]) l.Add(LsBox(x - 0.3f, 0, 11.4f, x + 0.3f, 1.1f, 12, iron));
        if (lit) TroughCoals(l, lit); // die Flammen darüber zeichnet das Spiel (Flames)
    }

    /// <summary>Die Trommel um ihre Achse (längs X, Mitte im Ursprung): Stäbe mit Lücken, damit man die Bohnen sieht, zwei Böden, rechts die Kurbel.</summary>
    public static IReadOnlyList<ModelBox> PantryDrum()
    {
        var l = new List<ModelBox>();
        int iron = PnIron, steel = Pn(T.Steel);
        for (int i = 0; i < 14; i++) l.Add(new(-4.9f, 3.45f, -0.5f, 4.9f, 3.8f, 0.5f, steel, RotX: i * 360f / 14));
        foreach (float x in (float[])[-5.2f, -0.25f, 4.7f])
            for (int i = 0; i < 12; i++) l.Add(new(x, 3.55f, -1.06f, x + 0.5f, 4.05f, 1.06f, iron, RotX: i * 30));
        foreach (float x in (float[])[-5.05f, 4.8f]) SteamRound(l, 0, x, x + 0.25f, 0, 0, 3.6f, iron);
        PnRod(l, -7.4f, 0, 0, 8.4f, 0, 0, 0.45f, iron);
        PnRod(l, 8.2f, 0, 0, 8.2f, 3.2f, 0, 0.42f, iron);
        PnRod(l, 8, 3.2f, 0, 11, 3.2f, 0, 0.55f, PnWood);
        return SeparateThin(l);
    }

    private static void DrumPart(List<ModelBox> l, float turn)
    {
        foreach (var b in PantryDrum()) l.Add(b with { X0 = b.X0 + 8, X1 = b.X1 + 8, Y0 = b.Y0 + 9.3f, Y1 = b.Y1 + 9.3f, Z0 = b.Z0 + 8, Z1 = b.Z1 + 8, Ox = b.Ox + 8, Oy = b.Oy + 9.3f, Oz = b.Oz + 8 });
    }

    /// <summary>Filterkanne: gläserner Bauch mit Holzkragen, darauf der Trichter mit dem Leinenfilter.</summary>
    private static void JugShape(List<ModelBox> l)
    {
        int glass = PnGlass, copper = Pn(T.Copper), cloth = Pn(T.Filter);
        PnWall(l, 8, 8, 0.3f, glass, JugGlass);
        LsRing(l, 2.2f, 0.5f, 5.9f, 7.6f, 8, PnWood);
        LsRing(l, 2.35f, 0.3f, 6.6f, 6.95f, 8, Ck(Clutter.TileRope));
        PnWall(l, 8, 8, 0.35f, copper, (7.3f, 1.5f), (11, 3.9f));
        PnWall(l, 8, 8, 0.25f, cloth, (7.8f, 1.35f), (11.5f, 3.75f));
        PnRun(l, 0.42f, copper, (4.2f, 4.6f, 8), (2.2f, 4.9f, 8), (2, 2.2f, 8), (4, 1.6f, 8)); // Henkel links
        l.Add(LsTurned(10.4f, 6.1f, 8, 0.9f, 0.3f, 0.7f, glass, rz: 30));
    }

    /// <summary>Espressokocher: unten der achteckige Kessel, oben die Kanne mit offenem Deckel, in der Mitte das Steigrohr.</summary>
    private static void MokaShape(List<ModelBox> l, bool open)
    {
        int steel = Pn(T.Steel), grip = Pn(T.Shell);
        SteamRound(l, 1, 0, 1.4f, 8, 8, 3.1f, steel);
        SteamRound(l, 1, 1.4f, 4.2f, 8, 8, 2.85f, steel);
        SteamRound(l, 1, 4.2f, 5, 8, 8, 2.5f, steel);
        LsRing(l, 2.95f, 0.5f, 3.7f, 4.35f, 8, steel);
        PnDisc(l, 8, 8, 2.35f, 5, 5.4f, steel);
        PnWall(l, 8, 8, 0.35f, steel, (4.9f, 2.45f), (9.8f, 3.15f));
        SteamRound(l, 1, 5.2f, 8.4f, 8, 8, 0.55f, steel);
        l.Add(LsTurned(11.2f, 9, 8, 0.8f, 0.7f, 0.9f, steel, rz: 24)); // Schnaupe
        l.Add(LsTurned(10.6f, 2.5f, 8, 0.5f, 0.4f, 0.4f, Ck(Clutter.TileBrass))); // Sicherheitsventil
        PnRun(l, 0.5f, grip, (5.1f, 9.3f, 8), (2.7f, 9.1f, 8), (2.3f, 6.4f, 8), (2.7f, 4.3f, 8));
        var lid = new List<ModelBox>();
        PnPlate(lid, 3, 0, 3.1f, 0, 0.4f, steel);
        PnWall(lid, 3, 0, 0.3f, steel, (0.35f, 2.8f), (1, 0.7f));
        PnDisc(lid, 3, 0, 0.8f, 0.75f, 0.98f, steel);
        lid.Add(LsBox(2.5f, 1, -0.5f, 3.5f, 2, 0.5f, grip));
        l.AddRange(Tipped(lid, 0, 0, open ? 104 : 0, 0, 0, 0, 4.9f, 9.85f, 8));
    }

    /// <summary>Elektrische Kaffeemaschine: hinten der Wassertank mit Sichtfenster, vorn die Glaskanne auf der Warmhalteplatte, darüber der Filterkorb.</summary>
    private static void BrewerShape(List<ModelBox> l, bool on)
    {
        int shell = Pn(T.Shell), steel = Pn(T.Steel), glass = PnGlass;
        l.Add(LsBox(3, 0, 2.6f, 13, 1.5f, 13.4f, shell));
        l.Add(LsBox(3.4f, 1.5f, 13.05f, 12.6f, 1.65f, 13.3f, steel));
        l.Add(LsBox(3.2f, 1.5f, 2.8f, 12.8f, 13.4f, 6, shell));
        l.Add(LsBox(3, 11, 2.7f, 13, 14, 12.4f, shell));
        l.Add(LsBox(3.1f, 13.95f, 2.9f, 12.9f, 14.35f, 12.2f, steel));
        l.Add(LsBox(3.3f, 11.4f, 12.35f, 12.7f, 12, 12.6f, steel));
        SteamRound(l, 1, 9, 11.05f, 8, 9.3f, 2.5f, shell);
        SteamRound(l, 1, 8.4f, 9.05f, 8, 9.3f, 1.3f, shell);
        PnDisc(l, 8, 9.3f, 3.1f, 1.45f, 1.85f, PnIron);
        l.Add(LsBox(2.95f, 3, 3.5f, 3.25f, 10.4f, 5.2f, glass));
        PnWall(l, 8, 9.3f, 0.25f, glass, CarafeGlass);
        LsRing(l, 2.4f, 0.4f, 6.7f, 7.4f, 8, shell, 8, 9.3f);
        PnRun(l, 0.42f, shell, (10.3f, 6.9f, 9.9f), (12.2f, 6.7f, 10.9f), (12.2f, 3.6f, 10.9f), (10.7f, 3.2f, 10.2f));
        l.Add(LsBox(10.3f, 0.45f, 13.35f, 11.7f, 1.05f, 13.65f, on ? BlockRegistry.TileOvMolten : Ck(Clutter.TileRust))); // der Schalter glimmt, solange sie an ist
        l.Add(LsBox(4.4f, 0.5f, 13.35f, 8.4f, 1, 13.5f, steel));
        PnRun(l, 0.3f, shell, (11.5f, 1, 2.7f), (11.5f, 0.6f, 1.2f), (10.6f, 0.4f, 0.2f)); // Kabel
    }

    /// <summary>Gärkiste: Latten mit Spalten, damit der Saft abläuft, auf zwei Kufen, innen mit Blättern ausgelegt.</summary>
    private static void FermentShape(List<ModelBox> l)
    {
        int wood = PnWood, dark = Ck(Clutter.TileDark), leaf = Pn(T.CocoaLeaf);
        foreach (float z in (float[])[2.6f, 12.2f]) l.Add(new(0.8f, 0, z, 15.2f, 1.3f, z + 1.2f, dark, Grain: 0));
        for (int i = 0; i < 5; i++) l.Add(new(1.5f + i * 2.64f, 1.3f, 1.6f, 1.5f + i * 2.64f + 2.4f, 2.1f, 14.4f, wood, Grain: 2, Dv: i * 0.17f));
        for (int i = 0; i < 4; i++)
        {
            float y = 2.2f + i * 2.45f;
            foreach (float z in (float[])[1.1f, 14.1f]) l.Add(new(0.9f, y, z, 15.1f, y + 2.1f, z + 0.8f, wood, Grain: 0, Dv: i * 0.21f + z * 0.03f));
            foreach (float x in (float[])[0.9f, 14.3f]) l.Add(new(x, y + 0.04f, 1.9f, x + 0.8f, y + 2.06f, 14.1f, wood, Grain: 2, Dv: i * 0.19f + x * 0.03f));
        }
        foreach (var (x, z) in ((float, float)[])[(1.75f, 1.95f), (13.35f, 1.95f), (1.75f, 13.15f), (13.35f, 13.15f)]) l.Add(new(x, 2.1f, z, x + 0.9f, 11.6f, z + 0.9f, dark, Grain: 1));
        foreach (var (x, z, yaw) in ((float, float, float)[])[(3, 2.2f, 4), (7.8f, 2.1f, -6), (12.4f, 2.3f, 9), (4, 13.8f, 176), (9, 13.9f, 186), (13, 13.7f, 171)]) // Blätter über dem Rand
            PnLeaf(l, x, 11.3f, z, 6, 3.4f, -34, yaw, 14, leaf, 3);
    }

    private static void CauldronShape(List<ModelBox> l)
    {
        int copper = Pn(T.Copper), tin = Pn(T.Tin);
        PnPlate(l, 8, 8, 4.6f, 0, 0.5f, copper);
        PnDisc(l, 8, 8, 4.75f, 0.5f, 0.8f, tin);
        PnWall(l, 8, 8, 0.5f, copper, (0.1f, 4.6f), (1.1f, 5.45f), (2.3f, 6.05f), (4, 6.45f), (6.8f, 6.75f));
        PnWall(l, 8, 8, 0.2f, tin, CauldronTin);
        LsRing(l, 7.1f, 0.75f, 6.6f, 7.3f, 12, copper);
        foreach (int side in (int[])[-1, 1]) // Griffe an genieteten Laschen
        {
            l.Add(LsTurned(8 + side * 6.75f, 5.4f, 8, 0.25f, 0.8f, 1.9f, copper));
            PnRun(l, 0.42f, PnIron, (8 + side * 6.9f, 5.4f, 6.6f), (8 + side * 8.6f, 6, 6.6f), (8 + side * 8.6f, 6, 9.4f), (8 + side * 6.9f, 5.4f, 9.4f));
        }
    }

    /// <summary>Rührspatel für den Kupferkessel, das Blatt am Boden im Ursprung, der Stiel nach oben gelehnt.</summary>
    public static IReadOnlyList<ModelBox> PantrySpatula()
    {
        var l = new List<ModelBox>();
        int wood = Ck(Clutter.TilePale);
        l.Add(LsTurned(0, 1.8f, 0, 1.3f, 1.7f, 0.25f, wood));
        PnRod(l, 0, 3.2f, 0, 0, 13, 0, 0.42f, wood);
        return SeparateThin(l);
    }

    private const int BarCells = 4;

    private static void BarMoldShape(List<ModelBox> l)
    {
        int tin = Pn(T.Tin);
        l.Add(LsBox(1.4f, 0, 2.4f, 14.6f, 0.5f, 13.6f, tin));
        foreach (float z in (float[])[2.4f, 13.1f]) l.Add(LsBox(1.4f, 0.5f, z, 14.6f, 1.9f, z + 0.5f, tin));
        for (int i = 0; i < 4; i++) l.Add(LsBox(1.4f + i * 4.233f, 0.5f, 2.9f, 1.9f + i * 4.233f, i is 0 or 3 ? 1.88f : 1.75f, 13.1f, tin));
        foreach (float x in (float[])[0.6f, 14.5f]) l.Add(LsBox(x, 1.45f, 6, x + 0.9f, 1.75f, 10, tin)); // Griffbleche
    }

    /// <summary>Drei Tafeln in der Form, in Riegel gekerbt; flüssig sind sie glatt.</summary>
    private static void BarsIn(List<ModelBox> l, int tile, bool firm)
    {
        for (int i = 0; i < 3; i++)
        {
            float x0 = 1.95f + i * 4.233f, x1 = x0 + 3.63f;
            l.Add(LsBox(x0, 0.5f, 2.95f, x1, firm ? 1.15f : 1.5f, 13.05f, tile));
            if (!firm) continue;
            for (int r = 0; r < 5; r++)
            for (int c = 0; c < 2; c++) l.Add(LsBox(x0 + 0.15f + c * 1.72f, 1.1f, 3.1f + r * 1.98f, x0 + 1.75f + c * 1.72f, 1.55f, 4.9f + r * 1.98f, tile));
        }
    }

    private static readonly (float X, float Z)[] PralineSpots = [(4.2f, 5.6f), (8, 5.6f), (11.8f, 5.6f), (4.2f, 10.4f), (8, 10.4f), (11.8f, 10.4f)];

    private static void PralineMoldShape(List<ModelBox> l)
    {
        int tin = Pn(T.Tin);
        l.Add(LsBox(1.8f, 0, 2.8f, 14.2f, 0.45f, 13.2f, tin));
        foreach (var (x, z) in PralineSpots) LsRing(l, 1.9f, 0.3f, 0.4f, 1.8f, 8, tin, x, z);
        foreach (float z in (float[])[2.8f, 7.65f, 12.5f]) l.Add(LsBox(1.8f, 0.45f, z, 14.2f, 1.35f, z + 0.7f, tin));
        foreach (float x in (float[])[1.8f, 13.75f]) l.Add(LsBox(x, 0.45f, 3.5f, x + 0.45f, 1.3f, 12.5f, tin));
    }

    private static void PralinesIn(List<ModelBox> l, int sort, int filling, bool firm)
    {
        int tile = MoldTile(sort);
        foreach (var (x, z) in PralineSpots)
        {
            if (!firm)
            {
                PnSkin(l, x, z, 1.62f, 1.5f, tile);
                if (filling > 0) Topping(l, x, 1.6f, z, filling);
                continue;
            }
            PnWall(l, x, z, 0.4f, tile, (1.2f, 1.56f), (1.65f, 1.5f), (2.1f, 1.1f), (2.3f, 0.5f)); // gewölbt
            SteamRound(l, 1, 2, 2.27f, x, z, 0.55f, tile);
            if (filling > 0) Topping(l, x, 2.3f, z, filling);
        }
    }

    /// <summary>Was oben auf der Praline sitzt und verrät, was drin ist.</summary>
    private static void Topping(List<ModelBox> l, float x, float y, float z, int filling)
    {
        switch (filling)
        {
            case 1: l.Add(LsTurned(x, y + 0.1f, z, 0.62f, 0.34f, 0.4f, Ck(Clutter.TilePale), ry: 30)); break;
            case 2: PnBerry(l, x, y + 0.15f, z, 0.45f, Pn(T.RedSweet)); break;
            default: l.Add(LsTurned(x, y, z, 1, 0.16f, 0.16f, Pn(T.Amber), ry: 40)); l.Add(LsTurned(x, y + 0.02f, z, 1, 0.16f, 0.16f, Pn(T.Amber), ry: -25)); break;
        }
    }

    private static int MoldTile(int sort) => Pn(sort switch { 0 => T.Dark, 1 => T.MilkChoc, 2 => T.Amber, 3 => T.HerbSweet, _ => T.RedSweet });

    /// <summary>Zuckerhutform: der Tonkegel mit der Spitze nach unten in seinem Untersatz.</summary>
    private static void LoafMoldShape(List<ModelBox> l)
    {
        int clay = Ck(Clutter.TileTerra), glaze = Pn(T.Glaze);
        PnPlate(l, 8, 8, 4.4f, 0, 0.6f, glaze);
        PnWall(l, 8, 8, 0.6f, glaze, LoafTray);
        LsRing(l, 4.95f, 0.7f, 5.3f, 5.9f, 12, glaze);
        PnWall(l, 8, 8, 0.5f, clay, (1.6f, 0.7f), (7.5f, 2.55f), (13.6f, 4.45f));
        LsRing(l, 4.85f, 0.8f, 13.4f, 14.2f, 12, clay);
        for (int i = 0; i < 3; i++) // drei Holzkeile halten ihn gerade
            l.Add(LsTurned(8 + MathF.Sin(i * 2.094f) * 3.1f, 5.5f, 8 + MathF.Cos(i * 2.094f) * 3.1f, 0.6f, 0.45f, 1.5f, PnWood, ry: i * 120));
    }

    private static void VinegarCrockShape(List<ModelBox> l)
    {
        int glaze = Pn(T.Glaze), cloth = Pn(T.Filter);
        PnPlate(l, 8, 8, 4.4f, 0, 0.7f, glaze);
        PnWall(l, 8, 8, 0.7f, glaze, CrockWall);
        LsRing(l, 5.1f, 0.9f, 10, 10.9f, 12, glaze);
        foreach (int side in (int[])[-1, 1]) PnRun(l, 0.5f, glaze, (8 + side * 5.5f, 8.4f, 7), (8 + side * 6.9f, 8.2f, 7), (8 + side * 6.9f, 8.2f, 9), (8 + side * 5.5f, 8.4f, 9));
        // das Leinentuch ist zurückgeschlagen: Luft muss daran, Fliegen nicht
        l.Add(LsTurned(8, 11, 4.9f, 4.4f, 0.14f, 2, cloth, rx: -4));
        l.Add(LsTurned(8, 9.6f, 2.9f, 4.2f, 1.5f, 0.14f, cloth, rx: 8));
        l.Add(LsTurned(8, 11.25f, 6.8f, 4.5f, 0.3f, 0.35f, cloth, ry: 3));
        PnRun(l, 0.22f, Ck(Clutter.TileRope), (3.6f, 9.1f, 3.6f), (8, 9, 2.4f), (12.4f, 9.1f, 3.6f));
    }

    private static void GearShape(List<ModelBox> l, PantryGear gear, bool whole)
    {
        switch (gear)
        {
            case PantryGear.Kettle: KettleShape(l); break;
            case PantryGear.RoastPan: RoastPanShape(l); break;
            case PantryGear.Drum or PantryGear.DrumLit:
                DrumStand(l, gear == PantryGear.DrumLit);
                if (whole) DrumPart(l, 0);
                break;
            case PantryGear.Jug: JugShape(l); break;
            case PantryGear.Moka: MokaShape(l, open: !whole); break;
            case PantryGear.Brewer or PantryGear.BrewerOn: BrewerShape(l, gear == PantryGear.BrewerOn); break;
            case PantryGear.FermentBox: FermentShape(l); break;
            case PantryGear.Cauldron: CauldronShape(l); break;
            case PantryGear.BarMold or PantryGear.BarMoldFull: BarMoldShape(l); break;
            case PantryGear.PralineMold or PantryGear.PralineMoldFull: PralineMoldShape(l); break;
            case PantryGear.LoafMold or PantryGear.LoafMoldFull: LoafMoldShape(l); break;
            case PantryGear.VinegarCrock: VinegarCrockShape(l); break;
        }
    }

    // ---------------- Anschluss ----------------

    /// <summary>Feste Form eines Blocks; null, wenn er sich nach dem Block darunter richtet (<see cref="PantryForm"/>).</summary>
    internal static IReadOnlyList<ModelBox>? PantryBlock(ushort id)
    {
        if (!PantryIds.Is(id) || PantryIds.Joins(id) || id == PantryIds.CocoaLeaves) return null;
        if (PantryPlantShape(id) is { } plant) return SeparateThin(plant);
        if (!PantryIds.IsGear(id)) return null;
        var l = new List<ModelBox>();
        GearShape(l, PantryIds.GearOf(id), whole: false);
        return SeparateThin(WreckQuarter(l, PantryIds.Facing(id)));
    }

    internal static IReadOnlyList<ModelBox> PantryForm(ushort id, int mask)
    {
        var l = new List<ModelBox>();
        GearShape(l, PantryIds.GearOf(id), whole: false);
        return SeparateThin(Stood(l, mask, PantryIds.Facing(id)));
    }

    /// <summary>In Hand, Fach und am Boden: das ganze Gerät, eine gefüllte Form mit Inhalt.</summary>
    internal static IReadOnlyList<ModelBox>? PantryItem(ushort id)
    {
        if (!PantryIds.IsGear(id)) return null;
        var l = new List<ModelBox>();
        var gear = PantryIds.GearOf(id);
        GearShape(l, gear, whole: true);
        if (gear == PantryGear.BarMoldFull) BarsIn(l, Pn(T.Dark), true);
        if (gear == PantryGear.PralineMoldFull) PralinesIn(l, 0, 0, true);
        if (gear == PantryGear.LoafMoldFull) PnSkin(l, 4.15f, 13.1f, Pn(T.Loaf));
        return SeparateThin(FdCentre(gear == PantryGear.RoastPan ? WreckQuarter(l, 1) : l)); // die Pfanne mit dem Stiel zur Faust
    }

    // ---------------- Was darin ist ----------------

    /// <summary>Der sichtbare Inhalt zu der Zahl aus <see cref="PantryLook"/>.</summary>
    internal static IReadOnlyList<ModelBox> PantryShown(ushort block, IReadOnlyList<ItemStack> items)
    {
        if (items.Count == 0) return [];
        int x = items[0].Extra;
        if (PantryIds.IsCupSet(block)) return CupSetShown(block, x);
        var l = new List<ModelBox>();
        var gear = PantryIds.GearOf(block);
        switch (gear)
        {
            case PantryGear.Kettle:
                break; // das Wasser sieht man nicht, den Dampf zeichnet das Spiel
            case PantryGear.RoastPan: BeansInPan(l, RoastLook.Of(x)); break;
            case PantryGear.Drum or PantryGear.DrumLit:
                BeansInDrum(l, RoastLook.Of(x));
                if (gear == PantryGear.Drum && RoastLook.Of(x).Fuel) TroughCoals(l, false);
                break;
            case PantryGear.Jug: JugShown(l, BrewLook.Of(x)); break;
            case PantryGear.Moka: MokaShown(l, BrewLook.Of(x)); break;
            case PantryGear.Brewer or PantryGear.BrewerOn: BrewerShown(l, BrewLook.Of(x)); break;
            case PantryGear.FermentBox: FermentShown(l, FermentLook.Of(x)); break;
            case PantryGear.Cauldron: CauldronShown(l, CauldronLook.Of(x)); break;
            case PantryGear.BarMoldFull:
                var bar = MoldLook.Of(x);
                BarsIn(l, MoldTile(bar.Sort), bar.Firm >= 4);
                break;
            case PantryGear.PralineMoldFull:
                var praline = MoldLook.Of(x);
                PralinesIn(l, praline.Sort, praline.Filling, praline.Firm >= 4);
                break;
            case PantryGear.LoafMold or PantryGear.LoafMoldFull:
                var loaf = MoldLook.Of(x);
                if (gear == PantryGear.LoafMoldFull) PnSkin(l, 4.15f, 13.2f - loaf.Firm * 0.06f, Pn(loaf.Firm >= 5 ? T.Loaf : T.Massecuite));
                if (loaf.Molasses > 0) PnSkin(l, PnAt(LoafTray, 1.4f + loaf.Molasses * 0.85f) - 0.3f, 1.4f + loaf.Molasses * 0.85f, Pn(T.Molasses));
                if (gear == PantryGear.LoafMoldFull && loaf.Firm is > 0 and < MoldLook.Done) SteamRound(l, 1, 0.9f, 1.6f, 8, 8, 0.25f, Pn(T.Molasses)); // der Tropfen an der Spitze
                break;
            case PantryGear.VinegarCrock: VinegarShown(l, VinegarLook.Of(x)); break;
        }
        if (l.Count == 0) return [];
        var around = PantryIds.Joins(block) ? PantryForm(block, PantryShapes.OverFire) : PantryBlock(block);
        return SeparateThin(WreckQuarter(l, PantryIds.Facing(block)), FacesIn(around, 4, 0)); // nichts darin liegt in einer Ebene mit der Wand
    }

    private static int BeanTile(bool cocoa, int stage) => Pn(stage >= 4 ? T.Beans + 4 : cocoa ? stage == 0 ? T.CocoaRaw : T.CocoaRoast : T.Beans + stage);

    /// <summary>Einzelne Bohne: länglich, oben die Furche.</summary>
    private static void Bean(List<ModelBox> l, float x, float y, float z, float size, float yaw, int tile)
    {
        l.Add(LsTurned(x, y, z, size, size * 0.52f, size * 0.62f, tile, ry: yaw));
        l.Add(LsTurned(x, y + size * 0.1f, z, size * 0.72f, size * 0.6f, size * 0.74f, tile, ry: yaw));
        l.Add(LsTurned(x, y + size * 0.72f, z, size * 0.7f, size * 0.08f, size * 0.1f, Pn(T.Beans + 4), ry: yaw));
    }

    private static void BeansInPan(List<ModelBox> l, RoastLook r)
    {
        if (r.Count == 0) return;
        int tile = BeanTile(r.Cocoa, r.Stage);
        float top = 1 + r.Count * 0.12f;
        PnDisc(l, 8, 8, 3.6f + r.Count * 0.25f, 0.7f, top, tile);
        for (int i = 0; i < 6 + r.Count; i++)
        {
            float a = i * 2.4f, d = 0.9f + MathF.Sqrt(i) * 1.3f;
            Bean(l, 8 + MathF.Cos(a) * d, top + 0.15f, 8 + MathF.Sin(a) * d, 0.62f, i * 67, tile);
        }
    }

    private static void BeansInDrum(List<ModelBox> l, RoastLook r)
    {
        if (r.Count == 0) return;
        int tile = BeanTile(r.Cocoa, r.Stage);
        float fill = 0.7f + r.Count * 0.085f; // Höhe über dem Trommelboden
        for (float y = 0; y < fill; y += 0.55f) // der Haufen liegt unten in der Rundung
        {
            float half = MathF.Sqrt(MathF.Max(0.2f, 3.3f * 3.3f - MathF.Pow(3.3f - y - 0.3f, 2)));
            l.Add(LsBox(3.5f, 6 + y, 8 - half, 12.5f, 6 + MathF.Min(fill, y + 0.55f), 8 + half, tile));
        }
        for (int i = 0; i < 8; i++) Bean(l, 4.4f + i * 1.05f, 6.1f + fill, 7.3f + PnRand(30, i) * 1.5f, 0.55f, i * 71, tile);
    }

    private static int BrewTile(BrewLook b) => Pn(b.Sort == PantryRules.WithMilk ? T.MilkCoffee : T.Coffee);

    private static void JugShown(List<ModelBox> l, BrewLook b)
    {
        int coffee = BrewTile(b);
        if (b.Cups > 0) PnFill(l, 8, 0.6f + b.Cups * 1.05f, coffee, 0.4f, JugGlass);
        bool wet = b.Runs || b.Grounds > 0;
        if (b.Powder > 0 || b.Grounds > 0) PnSkin(l, 2.45f, 9.3f + System.Math.Max(b.Powder, b.Grounds) * 0.14f, Pn(wet ? T.Dark : T.Powder + b.PowderSort));
        if (b.Runs)
        {
            PnSkin(l, 2.95f, 10.5f, Pn(T.Coffee));
            SteamRound(l, 1, 1 + b.Cups * 1.05f, 7.4f, 8, 8, 0.16f, Pn(T.Coffee)); // der dünne Strahl
        }
    }

    private static void MokaShown(List<ModelBox> l, BrewLook b)
    {
        if (b.Cups > 0) PnSkin(l, 2.37f + b.Cups * 0.1f, 6 + b.Cups * 0.75f, BrewTile(b));
        else if (b.Powder > 0) PnDisc(l, 8, 8, 2.1f, 5.35f, 5.75f, Pn(T.Powder + b.PowderSort));
        else if (b.Grounds > 0) PnDisc(l, 8, 8, 2.1f, 5.35f, 5.7f, Pn(T.Dark));
    }

    private static void BrewerShown(List<ModelBox> l, BrewLook b)
    {
        if (b.Cups > 0) PnFill(l, 9.3f, 2.3f + b.Cups * 0.95f, BrewTile(b), 0.35f, CarafeGlass);
        if (b.Water > 0) l.Add(LsBox(3, 3.1f, 3.6f, 3.18f, 3.3f + b.Water * 1.7f, 5.1f, PnWater));
        if (b.Runs) SteamRound(l, 1, 2.4f + b.Cups * 0.95f, 8.5f, 8, 9.3f, 0.16f, Pn(T.Coffee));
        if (b.Powder > 0 || b.Grounds > 0) l.Add(LsBox(6.4f, 9.3f, 11.7f, 9.6f, 10.6f, 11.95f, Pn(b.Powder > 0 && !b.Runs ? T.Powder + b.PowderSort : T.Dark))); // Sichtfenster im Korb
    }

    private static void FermentShown(List<ModelBox> l, FermentLook f)
    {
        if (f.Pods == 0) return;
        int tile = Pn(f.Stage switch { 0 => T.Pulp, 1 => T.Pulp, 2 => T.WetBeans, 3 => T.WetBeans, _ => T.CocoaRaw });
        float top = 2.6f + f.Pods * 0.5f - f.Stage * f.Pods * 0.03f;
        l.Add(LsBox(1.75f, 2.1f, 1.95f, 14.25f, top, 14.05f, tile));
        for (int i = 0; i < 14; i++) // der Haufen ist nicht glatt
        {
            float x = 3 + PnRand(40, i) * 10, z = 3 + PnRand(41, i) * 10;
            if (f.Stage < 2) PnBerry(l, x, top + 0.15f, z, 0.85f, tile, i * 31);
            else Bean(l, x, top + 0.15f, z, 0.8f, i * 53, tile);
        }
        int leaf = Pn(f.Stage >= 2 ? T.Wilted : T.CocoaLeaf);
        PnLeaf(l, 2.4f, top + 0.7f, 4.4f, 9, 3.4f, 2, 62, 3, leaf, 3); // ein paar Blätter decken zu, verwelken mit der Zeit
        PnLeaf(l, 13.4f, top + 0.8f, 11.4f, 9, 3.2f, 2, 250, 3, leaf, 3);
    }

    /// <summary>So hoch (Pixel) steht der fertige Inhalt; auch für den Dampf darüber.</summary>
    public static float CauldronTop(CauldronLook c) => 1.3f + 4.9f * c.Stuff switch
    {
        CauldronStuff.Sap => c.Amount / 20f, CauldronStuff.Syrup => c.Amount / 14f, CauldronStuff.Drink => c.Amount / 10f, CauldronStuff.Charred => 0.1f, _ => c.Amount / 7f,
    };

    private static void CauldronShown(List<ModelBox> l, CauldronLook c)
    {
        if (c.Stuff != CauldronStuff.None)
        {
            int tile = Pn(c.Stuff switch
            {
                CauldronStuff.Sap => T.Sap, CauldronStuff.Syrup => T.Syrup, CauldronStuff.Massecuite => T.Massecuite, CauldronStuff.Charred => T.Charred, CauldronStuff.Dark => T.Dark,
                CauldronStuff.Milk => T.MilkChoc, CauldronStuff.Drink => T.Drink, CauldronStuff.Caramel => T.Amber, CauldronStuff.Herb => T.HerbSweet, _ => T.RedSweet,
            });
            float top = CauldronTop(c);
            PnSkin(l, CauldronWide(top), top, tile);
            if (c.Stuff == CauldronStuff.Charred)
                for (int i = 0; i < 7; i++) l.Add(LsTurned(8 + MathF.Cos(i * 2.4f) * (1 + i * 0.5f), top + 0.1f, 8 + MathF.Sin(i * 2.4f) * (1 + i * 0.5f), 1, 0.3f, 0.7f, tile, ry: i * 50, rx: 10));
            if (c.Hot && c.Stuff is CauldronStuff.Sap or CauldronStuff.Syrup or CauldronStuff.Massecuite)
                for (int i = 0; i < 9; i++) // Blasen
                    SteamRound(l, 1, top - 0.1f, top + 0.25f + i % 3 * 0.12f, 8 + MathF.Cos(i * 2.4f) * (0.8f + i * 0.5f), 8 + MathF.Sin(i * 2.4f) * (0.8f + i * 0.5f), 0.35f + i % 3 * 0.18f, tile);
            return;
        }
        float floor = 0.8f;
        if (c.Milk > 0) PnSkin(l, CauldronWide(1.3f + c.Milk * 0.42f), floor = 1.3f + c.Milk * 0.42f, Pn(c.Part > 2 ? T.Drink : T.Blossom));
        if (c.Mass > 0)
            if (c.Part > 1) PnSkin(l, CauldronWide(floor + c.Mass * 0.2f) - 0.5f, floor + c.Mass * 0.2f, Pn(T.Dark)); // schon geschmolzen
            else
                for (int i = 0; i < c.Mass; i++) l.Add(LsTurned(6.2f + MathF.Cos(i * 2.2f) * (0.5f + i * 0.28f), floor + 0.55f + i / 4 * 0.9f, 7.4f + MathF.Sin(i * 2.2f) * (0.5f + i * 0.28f), 1.05f, 0.55f, 0.8f, Pn(T.Dark), ry: i * 41));
        float side = c.Mass > 0 ? 10.2f : 8;
        if (c.Sugar > 0)
            if (c.Part > 1) PnSkin(l, CauldronWide(floor + 0.3f + c.Sugar * 0.16f) - 0.7f, floor + 0.3f + c.Sugar * 0.16f, Pn(c.Mass > 0 ? T.Dark : T.Syrup));
            else MfHeap(l, 77, side, 9, floor - 0.1f, 1.6f + c.Sugar * 0.2f, 2 + c.Sugar / 3, Pn(T.Sugar), 0.6f);
        if (c.Flavor == 1) l.Add(LsTurned(6.4f, floor + 0.9f, 6.6f, 1.4f, 0.8f, 0.9f, Pn(T.Filter), ry: 25));
        if (c.Flavor == 2) for (int i = 0; i < 5; i++) PnLeaf(l, 6.4f, floor + 0.5f + i * 0.2f, 6.6f, 2.4f, 1.1f, 15, i * 72, 10, Pn(T.YoungLeaf), 2);
        if (c.Flavor == 3) for (int i = 0; i < 5; i++) PnBerry(l, 6 + MathF.Cos(i * 1.3f) * 1.1f, floor + 0.6f, 6.6f + MathF.Sin(i * 1.3f) * 1.1f, 0.65f, Pn(T.RedSweet), i * 30);
    }

    private static void VinegarShown(List<ModelBox> l, VinegarLook v)
    {
        if (v.Liters > 0)
        {
            float top = 1.1f + v.Liters * 0.82f;
            PnSkin(l, CrockWide(top), top, Pn(v.Red ? T.Wine : T.Vinegar));
            if (v.Stage > 0 || v.Mother) PnDisc(l, 8.2f, 8.4f, 1.1f + v.Stage * 0.55f, top - 0.05f, top + 0.22f, Pn(T.Mother)); // die Essigmutter wächst als Haut auf dem Spiegel
        }
        else if (v.Mother) PnDisc(l, 8, 8, 3.6f, 0.7f, 1.2f, Pn(T.Mother));
    }

    /// <summary>Die drei Tassen des Gedecks (Paket House), gefüllt.</summary>
    private static IReadOnlyList<ModelBox> CupSetShown(ushort block, int x)
    {
        var l = new List<ModelBox>();
        int[] cups = PantryLook.CupsIn(x);
        (float X, float Z)[] at = [(3.6f, 11.8f), (8.2f, 12.6f), (12.7f, 11.2f)];
        for (int i = 0; i < 3; i++)
            if (cups[i] > 0) Plate(l, at[i].X, at[i].Z, 1.1f, 1.9f, 2.05f, CupTile((ushort)(PantryIds.CupMild + cups[i] - 1)));
        return l.Count == 0 ? [] : HouseTurned(HouseIds.Of(block), l);
    }

    /// <summary>Steht in diesem Kochtopf Kaffee statt Tee?</summary>
    private static bool CoffeeIn(ItemStack s) => s.Id == ItemIds.HerbTeaPot && Cooking.TeaIn(s) >= TeaKind.CoffeeMild;

    /// <summary>Derselbe Topf mit dunklem Spiegel.</summary>
    private static IEnumerable<ModelBox> CoffeePot(IEnumerable<ModelBox> boxes, ItemStack s)
    {
        int tea = HealingParts.Tile(HealingParts.TeaSurface), coffee = Pn(T.Coffee);
        return Toned(boxes, s with { Extra = 0 }).Select(b => b with { Tile = b.Tile == tea ? coffee : b.Tile, TopTile = b.TopTile == tea ? coffee : b.TopTile });
    }

    /// <summary>Der Spiegel eines Bechers dieses Pakets.</summary>
    internal static int CupTile(ushort cup) => Pn(cup switch { PantryIds.CupMilk => T.MilkCoffee, PantryIds.CupChocolate => T.Drink, PantryIds.CupMild => T.MildCoffee, PantryIds.CupStrong => T.StrongCoffee,
        PantryIds.CupEspresso => T.Crema, _ => T.Coffee });
}
