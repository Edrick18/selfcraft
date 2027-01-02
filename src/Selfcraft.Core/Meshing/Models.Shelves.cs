using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Bauen und Einrichten, Gruppe „Ablagen“ (<see cref="Shelves"/>). Gebaut ist alles mit dem Rücken nach Norden (z = 0) und der Vorderseite
/// nach +Z, dann in seine Richtung gedreht. Wo das gleiche Möbel weitergeht, fallen Wangen, Pfosten und Kanten weg.
/// </summary>
public static partial class Models
{
    private static int ShT(int k) => Shelves.Tile(k);

    /// <summary>Form eines Blocks der Gruppe; null nimmt den Notbehelf. Was sich nach seinen Nachbarn richtet, steht hier für sich allein.</summary>
    private static IReadOnlyList<ModelBox>? ShelvesBlock(ushort id) =>
        Shelves.Joins(id) ? ShelvesForm(id, 0)
        : Shelves.IsShowcase(id) ? FurnitureTurn(Modern.FacingOf(id), ShowcaseForm())
        : Signs.OnPost(id) ? PostSign(Signs.Yaw(id))
        : Shelves.IsSign(id) ? FurnitureTurn(Modern.FacingOf(id), WallSign()) : null;

    /// <summary>Form in der Hand, am Boden und im Fach: in die Mitte gerückt, denn an der Wand sitzt alles hinten im Block.</summary>
    private static IReadOnlyList<ModelBox>? ShelvesItem(ushort id)
    {
        if (ShelvesBlock(id) is not { } form) return null;
        float forward = (16 - Shelves.DepthOf(id)) / 2f;
        return Separate([.. form.Select(p => p with { Z0 = p.Z0 + forward, Z1 = p.Z1 + forward, Oz = p.Oz + forward })]);
    }

    /// <summary>Form nach den Nachbarn (<see cref="Shelves.Mask"/>).</summary>
    private static IReadOnlyList<ModelBox> ShelvesForm(ushort id, int mask)
    {
        bool standing = Shelves.IsStanding(id);
        var parts = Modern.ItemOf(id) switch
        {
            Shelves.Branch => BranchShelf(standing, mask),
            Shelves.Board => BoardShelf(standing, mask),
            Shelves.ToolWall => ToolWallForm(mask),
            _ => CupboardForm(Modern.IsOn(id), mask),
        };
        return FurnitureTurn(Modern.FacingOf(id), parts);
    }

    /// <summary>In seine Richtung drehen; quer gestellt läuft auch die Maserung in die andere Richtung.</summary>
    private static IReadOnlyList<ModelBox> FurnitureTurn(int facing, List<ModelBox> parts) =>
        (facing & 1) == 0 ? StoveTurn(facing, parts) : [.. StoveTurn(facing, parts).Select(p => p.Grain is 0 or 2 ? p with { Grain = 2 - p.Grain } : p)];

    /// <summary>Ein Stück Holz: Maserung entlang <paramref name="grain"/> (0 X, 1 Y, 2 Z), Stirnholz quer zur längsten Seite, je Stück eine andere Stelle der Kachel.</summary>
    private static ModelBox Timber(float x0, float y0, float z0, float x1, float y1, float z1, int tile, int end, int grain, int piece = 0) =>
        new(x0, y0, z0, x1, y1, z1, ShT(tile), end < 0 ? -1 : ShT(end), Grain: grain, Du: piece * 0.37f % 1, Dv: piece * 0.61f % 1);

    // ---------------- Regal aus Brettern ----------------

    /// <summary>
    /// Regal: zwei Böden aus je zwei Dielen zwischen geschweiften Wangen, die Zapfen kommen außen durch. An der Wand hängt es an zwei
    /// Leisten und stützt sich auf kleine Konsolen, frei steht es auf Pfosten mit Sprossen und einem Kreuz im Rücken.
    /// </summary>
    private static List<ModelBox> BoardShelf(bool standing, int mask)
    {
        bool left = (mask & Shelves.Left) != 0, right = (mask & Shelves.Right) != 0, up = (mask & Shelves.Up) != 0, down = (mask & Shelves.Down) != 0;
        const int wood = Shelves.TilePlank, dark = Shelves.TileDark, end = Shelves.TileEnd, peg = Shelves.TilePeg;
        const float thick = 1.1f;
        float side = standing ? 1.1f : 0.9f, x0 = left ? 0 : side, x1 = right ? 16 : 16 - side;
        var l = new List<ModelBox>();

        for (int k = 0; k < 2; k++)
        {
            float top = k == 0 ? Shelves.LowBoard : Shelves.HighBoard, y = top - thick;
            l.Add(Timber(x0, y, 0.7f, x1, top, 4.2f, wood, end, 0, k * 2));
            l.Add(Timber(x0, y + 0.04f, 4.32f, x1, top - 0.03f, 7.8f, wood, end, 0, k * 2 + 1));
            l.Add(Timber(x0, y + 0.25f, 7.8f, x1, top - 0.25f, 8, wood, end, 0, k * 2 + 1)); // gerundete Vorderkante
        }

        if (standing)
        {
            float high = up ? 16 : 14.7f;
            void Posts(float a, float b, int piece)
            {
                l.Add(Timber(a, 0, 0, b, high, 1.1f, dark, end, 1, piece));
                l.Add(Timber(a, 0, 6.95f, b, high, 8.1f, dark, end, 1, piece + 1));
                if (!up) // Kappen
                {
                    l.Add(Timber(a - 0.12f, high, -0.05f, b + 0.12f, high + 0.45f, 1.25f, dark, end, 1));
                    l.Add(Timber(a - 0.12f, high, 6.8f, b + 0.12f, high + 0.45f, 8.25f, dark, end, 1));
                }
                float mid = (a + b) / 2;
                foreach (float y in (float[])[0.05f, 8.05f]) l.Add(Timber(mid - 0.35f, y, 1.1f, mid + 0.35f, y + 0.95f, 6.95f, dark, end, 2, piece));
                if (!up) l.Add(Timber(mid - 0.35f, 13.2f, 1.1f, mid + 0.35f, 14, 6.95f, dark, end, 2, piece + 2));
                foreach (float y in (float[])[1.55f, 9.55f]) l.Add(Timber(mid - 0.22f, y - 0.22f, 8.1f, mid + 0.22f, y + 0.22f, 8.22f, peg, -1, 0)); // Holznägel
            }
            if (left) Posts(-0.55f, 0.55f, 3); else Posts(0, side, 3);
            if (!right) Posts(16 - side, 16, 5);
            // Kreuz im Rücken: hält das Gestell gerade
            foreach (int way in (int[])[1, -1])
                l.Add(Timber(-1.4f, 7.5f, way > 0 ? 0.05f : 0.4f, 17.4f, 8.5f, way > 0 ? 0.35f : 0.68f, dark, end, 0, 7 + way) with { RotZ = way * 40.6f, Ox = 8, Oy = 8, Oz = 0 });
            return l;
        }

        // Wangen: unten und oben geschweift
        void Cheek(float a, float b, float outer, int piece)
        {
            l.Add(Timber(a, down ? 0 : 0.9f, 0, b, up ? 16 : 10.4f, 8, dark, end, 1, piece));
            if (!down) l.Add(Timber(a, 0, 0, b, 0.9f, 6.3f, dark, end, 1, piece));
            if (!up)
            {
                l.Add(Timber(a, 10.4f, 0, b, 12.2f, 6.9f, dark, end, 1, piece));
                l.Add(Timber(a, 12.2f, 0, b, 13.6f, 5.4f, dark, end, 1, piece));
                l.Add(Timber(a, 13.6f, 0, b, 14.6f, 3.6f, dark, end, 1, piece));
                l.Add(Timber(a, 14.6f, 0, b, 15.2f, 2, dark, end, 1, piece));
            }
            foreach (float y in (float[])[1.2f, 9.2f]) // durchgesteckte Zapfen
                foreach (float z in (float[])[1.8f, 5.4f])
                    l.Add(Timber(outer - 0.14f, y, z, outer + 0.14f, y + 0.7f, z + 1.2f, end, -1, 1));
        }
        if (!left) Cheek(0, side, 0, 3);
        if (!right) Cheek(16 - side, 16, 16, 4);

        // Leisten an der Wand, die obere mit zwei Nägeln
        l.Add(Timber(x0, 13, 0, x1, 14.2f, 0.7f, dark, end, 0, 5));
        l.Add(Timber(x0, 7.9f, 0, x1, 9, 0.7f, dark, end, 0, 6));
        l.Add(Timber(x0, 0, 0, x1, 1, 0.7f, dark, end, 0, 8));
        foreach (float x in (float[])[3, 13]) l.Add(Timber(x - 0.25f, 13.35f, 0.7f, x + 0.25f, 13.85f, 0.92f, Shelves.TileIron, -1, 0));

        // Konsolen zwischen den Plätzen
        foreach (float x in (float[])[5.5f, 10.5f])
        {
            l.Add(Timber(x - 0.35f, 6.1f, 0, x + 0.35f, 7.9f, 1.25f, dark, end, 1, 9));
            l.Add(Timber(x - 0.34f, 7.9f, 0.7f, x + 0.34f, 9, 5.8f, dark, end, 2, 9));
            l.Add(Timber(x - 0.33f, 7.1f, 1.25f, x + 0.33f, 7.9f, 3, dark, -1, 2, 9));
            l.Add(Timber(x - 0.34f, 0.05f, 0.7f, x + 0.34f, 1, 5.8f, dark, end, 2, 10));
        }
        return l;
    }

    // ---------------- Steckregal aus Ästen ----------------

    /// <summary>
    /// Steckregal: gespaltene Bretter mit Rinde an der Kante auf dünnen Ästen. An der Wand tragen zwei Äste mit Armen und schrägen Streben, frei
    /// stehen vier Äste; jede Kreuzung ist mit Schnur umwickelt.
    /// </summary>
    private static List<ModelBox> BranchShelf(bool standing, int mask)
    {
        bool left = (mask & Shelves.Left) != 0, right = (mask & Shelves.Right) != 0, up = (mask & Shelves.Up) != 0;
        const int rough = Shelves.TileRough, roughEnd = Shelves.TileRoughEnd, bark = Shelves.TileBark, cut = Shelves.TileBranchEnd, cord = Shelves.TileCord;
        var l = new List<ModelBox>();
        for (int k = 0; k < 2; k++)
        {
            // ungleich lange Bretter, darum steht an freien Enden mal das eine, mal das andere vor
            float top = k == 0 ? Shelves.LowBoard : Shelves.HighBoard, y = top - 1;
            float a = left ? 0 : 0.35f + 0.5f * k, b = right ? 16 : 15.2f + 0.5f * k, c = left ? 0 : 0.95f - 0.6f * k, d = right ? 16 : 15.75f - 0.55f * k;
            l.Add(Timber(a, y, 0.9f, b, top, 4.15f, rough, roughEnd, 0, k * 3));
            l.Add(Timber(c, y + 0.1f, 4.35f, d, top - 0.06f, 7.55f, rough, roughEnd, 0, k * 3 + 1));
            l.Add(Timber(c + (left ? 0 : 0.2f), y + 0.22f, 7.55f, d - (right ? 0 : 0.3f), top - 0.2f, 7.95f, bark, cut, 0, k * 3 + 2)); // Rinde an der Kante
        }

        void Wrap(float x, float y, float z0, float z1, float r) // Schnur um eine Kreuzung: zwei Lagen, leicht versetzt
        {
            l.Add(Timber(x - r, y - 0.55f, z0, x + r, y + 0.05f, z1, cord, -1, 0));
            l.Add(Timber(x - r + 0.08f, y + 0.12f, z0 + 0.06f, x + r - 0.08f, y + 0.6f, z1 - 0.06f, cord, -1, 0, 3));
        }

        if (standing)
        {
            void Pair(float x, int piece)
            {
                foreach (bool front in (bool[])[false, true])
                {
                    float z = front ? 7.1f : 1.1f, high = up ? 16 : 14.4f + 1.1f * ((piece + (front ? 1 : 0)) % 2);
                    float lean = (piece % 2 == 0 ? 1.1f : -0.9f) * (front ? 1 : -0.7f);
                    l.Add(Timber(x - 0.6f, 0, z - 0.6f, x + 0.6f, high, z + 0.6f, bark, cut, 1, piece + (front ? 1 : 0)) with { RotZ = lean, Ox = x, Oy = 1, Oz = z });
                    foreach (float y in (float[])[0.6f, 8.6f]) Wrap(x, y, z - 0.8f, z + 0.8f, 0.8f);
                }
                foreach (float y in (float[])[0.15f, 8.15f]) l.Add(Timber(x - 0.42f, y, 0, x + 0.42f, y + 0.9f, 8.2f, bark, cut, 2, piece));
            }
            Pair(left ? 0 : 1.15f, 1);
            if (!right) Pair(14.85f, 2);
            return l;
        }

        foreach (float x in (float[])[5.5f, 10.5f])
        {
            float lean = x < 8 ? 0.9f : -0.7f;
            l.Add(Timber(x - 0.55f, 0, 0, x + 0.55f, up ? 16 : x < 8 ? 15.3f : 14.2f, 1.1f, bark, cut, 1, x < 8 ? 4 : 5) with { RotZ = lean, Ox = x, Oy = 1, Oz = 0 });
            foreach (float y in (float[])[0.15f, 8.15f])
            {
                l.Add(Timber(x - 0.42f, y, 0.6f, x + 0.42f, y + 0.9f, 7.3f, bark, cut, 2, x < 8 ? 6 : 7));
                Wrap(x, y + 0.45f, 0.02f, 1.3f, 0.75f);
            }
            // Strebe von der Wand schräg unter den Arm
            l.Add(Timber(x - 0.33f, 4.4f, 0.3f, x + 0.33f, 10.2f, 0.95f, bark, cut, 1, 8) with { RotX = 52, Ox = x, Oy = 4.8f, Oz = 0.6f });
        }
        return l;
    }

    // ---------------- Werkzeugwand ----------------

    /// <summary>Wo der Stiel eines Werkzeugs hängt (Mitte, Pixel) und die Mitte seiner Höhe: links höher, rechts tiefer, je Hälfte.</summary>
    private static readonly (float X, float Y)[] ToolHooks = [(2.6f, 10.05f), (6.4f, 5.75f), (10.4f, 10.05f), (13.4f, 5.75f)];

    /// <summary>Unterkante der beiden Hakenleisten (Pixel); darüber liegt der Kopf auf den Haken.</summary>
    private const float HookHigh = 10.5f, HookLow = 6.2f;

    /// <summary>Werkzeugwand: waagerechte Dielen in einem Rahmen, davor zwei Leisten mit gedrechselten Holzhaken, je Platz ein Paar links und rechts vom Stiel.</summary>
    private static List<ModelBox> ToolWallForm(int mask)
    {
        bool left = (mask & Shelves.Left) != 0, right = (mask & Shelves.Right) != 0, up = (mask & Shelves.Up) != 0, down = (mask & Shelves.Down) != 0;
        const int wood = Shelves.TilePlank, dark = Shelves.TileDark, end = Shelves.TileEnd, peg = Shelves.TilePeg;
        const float frame = 1.1f;
        float x0 = left ? 0 : frame, x1 = right ? 16 : 16 - frame, y0 = down ? 0 : frame, y1 = up ? 16 : 16 - frame;
        var l = new List<ModelBox> { Timber(x0, y0, 0.05f, x1, y1, 0.4f, Shelves.TileInside, -1, 0) }; // hinter den Fugen
        for (int k = 0; k < 4; k++)
            l.Add(Timber(x0, MathF.Max(y0, k * 4 + 0.07f), 0.1f, x1, MathF.Min(y1, k * 4 + 3.93f), 0.8f + 0.07f * (k * 3 % 4 % 3), wood, end, 0, k));
        if (!left) l.Add(Timber(0, 0, 0, frame, 16, 1.25f, dark, end, 1, 1));
        if (!right) l.Add(Timber(16 - frame, 0, 0, 16, 16, 1.25f, dark, end, 1, 2));
        if (!down) l.Add(Timber(x0, 0, 0, x1, frame, 1.15f, dark, end, 0, 3));
        if (!up)
        {
            l.Add(Timber(x0, 16 - frame, 0, x1, 16, 1.15f, dark, end, 0, 4));
            foreach (float x in (float[])[4, 12]) l.Add(Timber(x - 0.25f, 15.2f, 1.15f, x + 0.25f, 15.7f, 1.32f, Shelves.TileIron, -1, 0)); // Nägel in der Wand
        }
        foreach (float y in (float[])[HookHigh, HookLow]) l.Add(Timber(x0, y, 0.6f, x1, y + 1.15f, 1.3f, dark, end, 0, y > 8 ? 5 : 6));
        for (int i = 0; i < Shelves.ToolPlaces; i++)
            foreach (int side in (int[])[-1, 1])
            {
                float x = ToolHooks[i].X + side * 1.05f, y = (i % 2 == 0 ? HookHigh : HookLow) + 0.32f;
                l.Add(Timber(x - 0.24f, y, 1.2f, x + 0.24f, y + 0.48f, 3.05f, peg, end, 2, i) with { RotX = -9, Ox = x, Oy = y, Oz = 1.2f }); // leicht nach oben geneigt
            }
        return l;
    }

    /// <summary>
    /// Werkzeug aufrecht, so wie es gebaut wird (<see cref="BuildTool"/>). Angeln gibt es nur schräg wie in der Hand, sie werden zurückgedreht. Eine
    /// Schusswaffe hängt mit den Teilen da, die an ihr sitzen; <paramref name="guns"/> kennt ihre Bauart.
    /// </summary>
    private static MeshData UprightTool(ItemStack tool, GunBook? guns)
    {
        if (GunState.Has(tool.Id)) return GunMesh(GunLook.Of(tool, guns), inHand: false);
        var m = new MeshData();
        if ((WoodOf(tool) is > 0 and var wood && Hunting.LauncherOf(tool.Id) is { } bow ? LauncherShape(bow, 0, false, true, wood) : BuildTool(tool.Id, Hardening.Look(tool))) is { } upright)
        {
            Emit(m, Separate(upright), 0, 0, 0, 1, 0);
            return m;
        }
        var body = Item(tool, guns);
        var (s, c) = SinCos(-ToolTurn);
        for (int i = 0; i < body.VertexCount; i++)
            Vertex(m, body.Positions[i * 3] * c - body.Positions[i * 3 + 1] * s, body.Positions[i * 3] * s + body.Positions[i * 3 + 1] * c, body.Positions[i * 3 + 2],
                (body.Normals[i * 3] * c - body.Normals[i * 3 + 1] * s, body.Normals[i * 3] * s + body.Normals[i * 3 + 1] * c, body.Normals[i * 3 + 2]),
                body.Uvs[i * 2], body.Uvs[i * 2 + 1], (int)body.Layers[i], 1, 1, 0);
        m.Indices.AddRange(body.Indices);
        return m;
    }

    private static void HangTools(MeshData m, int facing, IReadOnlyList<ItemStack> items, float sky, float light, GunBook? guns)
    {
        for (int i = 0; i < items.Count && i < Shelves.ToolPlaces; i++)
        {
            if (items[i].IsEmpty) continue;
            int half = i / 2 * 2;
            bool shield = ItemRegistry.Shield(items[i].Id) is not null, quarter = Shelves.ByQuarter(items, half);
            // Neben einem Schild ist nur ein Viertel frei: Dort hängt das Werkzeug schräg wie in der Hand
            var body = quarter ? Item(items[i], guns) : UprightTool(items[i], guns);
            var (low, high) = BoundsOf(body);
            float w = (high.X - low.X) * 16, h = (high.Y - low.Y) * 16;
            float scale = quarter ? MathF.Min(0.56f, MathF.Min(7.5f / w, 7.6f / h)) : MathF.Min(0.5f, 10.9f / h);
            float x, y;
            (float X, float Y, float Z) foot;
            if (quarter)
            {
                (x, y) = (half * 4 + 4, i % 2 == 0 ? 12 : 4);
                foot = ((low.X + high.X) / 2, (low.Y + high.Y) / 2, low.Z);
            }
            else
            {
                (x, y) = ToolHooks[i];
                foot = (0, (low.Y + high.Y) / 2, low.Z);
                // breite Köpfe nicht über den Rand der Wand
                x = System.Math.Clamp(x, 0.1f - low.X * 16 * scale, MathF.Max(0.1f - low.X * 16 * scale, 15.9f - high.X * 16 * scale));
            }
            Put(m, body, scale, 0, facing, (x, y, shield ? 2.6f : i % 2 == 0 ? 1.36f : 1.9f), foot, sky, light); // rechts hängt eine Spur weiter vorn, so stoßen Köpfe nicht zusammen
        }
    }

    // ---------------- Schrank ----------------

    /// <summary>Oberkanten der beiden Böden im Schrank, unten zuerst (Pixel).</summary>
    private const float CupboardLow = 2.6f, CupboardHigh = 8.6f;

    /// <summary>
    /// Schrank: Korpus aus Rahmen und Füllungen auf Füßen, oben ein Kranz. Die zwei Türen hängen an langen eisernen Bändern; offen stehen sie
    /// gerade nach vorn und geben die Böden frei. Zwei übereinander: Füße nur unten, Kranz nur oben.
    /// </summary>
    private static List<ModelBox> CupboardForm(bool open, int mask)
    {
        bool up = (mask & Shelves.Up) != 0, down = (mask & Shelves.Down) != 0;
        const int wood = Shelves.TilePlank, dark = Shelves.TileDark, panel = Shelves.TilePanel, end = Shelves.TileEnd, iron = Shelves.TileIron, inside = Shelves.TileInside;
        float y0 = down ? 0 : 1.7f, y1 = up ? 16 : 14.7f;
        var l = new List<ModelBox>();
        void Both(float a, float y, float z, float b, float yy, float zz, int tile, int ends, int grain, int piece = 0) // links und rechts gleich
        {
            l.Add(Timber(a, y, z, b, yy, zz, tile, ends, grain, piece));
            l.Add(Timber(16 - b, y, z, 16 - a, yy, zz, tile, ends, grain, piece + 1));
        }
        // Seiten: zwei Pfosten, Querhölzer, dazwischen die Füllung
        Both(0.1f, y0, 0, 1.1f, y1, 1.6f, dark, end, 1);
        Both(0.1f, y0, 9.4f, 1.1f, y1, 11, dark, end, 1, 2);
        Both(0.15f, y0, 1.6f, 1.05f, y0 + 1.4f, 9.4f, dark, -1, 2, 4);
        Both(0.15f, y1 - 1.4f, 1.6f, 1.05f, y1, 9.4f, dark, -1, 2, 6);
        Both(0.45f, y0 + 1.4f, 1.6f, 0.95f, y1 - 1.4f, 9.4f, panel, -1, 1, 8);
        l.Add(Timber(1.1f, y0, 0.1f, 14.9f, y1, 0.6f, inside, -1, 1));
        l.Add(Timber(1.1f, CupboardLow - 0.9f, 0.6f, 14.9f, CupboardLow, 10.9f, wood, end, 0, 1));
        l.Add(Timber(1.1f, CupboardHigh - 0.8f, 0.6f, 14.9f, CupboardHigh, 10.2f, wood, end, 0, 2));
        l.Add(Timber(1.1f, 13.8f, 0.6f, 14.9f, 14.7f, 10.9f, inside, end, 0, 3));
        if (!down)
        {
            // Füße, vorn und an den Seiten mit einem flachen Bogen dazwischen
            Both(0, 0, 9.2f, 1.2f, 1.7f, 11.5f, dark, end, 1, 10);
            Both(1.2f, 0, 10.6f, 3.2f, 1.7f, 11.5f, dark, end, 1, 12);
            Both(3.2f, 0.45f, 10.65f, 4.2f, 1.7f, 11.45f, dark, end, 1, 13);
            l.Add(Timber(4.2f, 0.95f, 10.65f, 11.8f, 1.7f, 11.45f, dark, -1, 0, 14));
            Both(0, 0, 0, 1.2f, 1.7f, 2.2f, dark, end, 1, 15);
            Both(0.05f, 0.95f, 2.2f, 1.1f, 1.7f, 9.2f, dark, -1, 2, 16);
        }
        if (!up) // Kranz in drei Stufen
        {
            l.Add(Timber(0.05f, 14.7f, 0, 15.95f, 15.05f, 11.9f, wood, end, 0, 4));
            l.Add(Timber(0.02f, 15.05f, 0, 15.98f, 15.5f, 12.3f, dark, end, 0, 5));
            l.Add(Timber(0, 15.5f, 0, 16, 16, 12.8f, dark, end, 0, 6));
        }

        // Türen. Maße der Tür: u ab der Angel, t von innen nach außen
        float d0 = down ? 0.12f : 1.85f, d1 = up ? 15.88f : 14.55f;
        const float wide = 7.8f, thick = 0.9f, stile = 1.35f, rail = 1.4f;
        foreach (bool other in (bool[])[false, true])
        {
            void Part(float u0, float y, float t0, float u1, float yy, float t1, int tile, int ends, int grain, int piece = 0)
            {
                float a, b, z, zz;
                if (open) (a, b, z, zz) = (0.15f + thick - t1, 0.15f + thick - t0, 11.05f + u0, 11.05f + u1);
                else (a, b, z, zz) = (0.15f + u0, 0.15f + u1, 11.05f + t0, 11.05f + t1);
                if (other) (a, b) = (16 - b, 16 - a);
                l.Add(Timber(a, y, z, b, yy, zz, tile, ends, open && grain == 0 ? 2 : grain, piece + (other ? 5 : 0)));
            }
            Part(0, d0, 0, stile, d1, thick, dark, end, 1, 1);
            Part(wide - stile, d0, 0, wide, d1, thick, dark, end, 1, 2);
            Part(stile, d0, 0.03f, wide - stile, d0 + rail, thick - 0.03f, dark, -1, 0, 3);
            Part(stile, d1 - rail, 0.03f, wide - stile, d1, thick - 0.03f, dark, -1, 0, 4);
            Part(stile, 7.9f, 0.03f, wide - stile, 9.1f, thick - 0.03f, dark, -1, 0, 5);
            foreach (var (from, to) in ((float, float)[])[(d0 + rail, 7.9f), (9.1f, d1 - rail)]) // Füllungen mit erhabenem Feld
            {
                Part(stile, from, 0.2f, wide - stile, to, 0.5f, panel, -1, 1, 6);
                Part(stile + 0.75f, from + 0.75f, 0.12f, wide - stile - 0.75f, to - 0.75f, 0.74f, panel, -1, 1, 7);
            }
            foreach (float y in (float[])[d0 + 0.35f, d1 - 1.05f]) // Bänder, vorn spitz zulaufend
            {
                Part(-0.12f, y - 0.1f, thick - 0.2f, 0.4f, y + 0.8f, thick + 0.32f, iron, -1, 1);
                Part(0.4f, y, thick - 0.05f, 3.2f, y + 0.7f, thick + 0.12f, iron, -1, 0);
                Part(3.2f, y + 0.17f, thick - 0.05f, 4, y + 0.53f, thick + 0.1f, iron, -1, 0);
            }
            Part(wide - 1, 8, thick - 0.05f, wide - 0.35f, 9, thick + 0.1f, iron, -1, 1); // Knopf auf seinem Blech
            Part(wide - 0.9f, 8.27f, thick + 0.1f, wide - 0.45f, 8.73f, thick + 0.75f, Shelves.TileBrass, -1, 1);
            if (!other) Part(wide - 0.05f, d0, thick - 0.1f, wide + 0.3f, d1, thick + 0.12f, dark, end, 1, 9); // Schlagleiste über der Fuge
        }
        return l;
    }

    // ---------------- Vitrine ----------------

    /// <summary>
    /// Vitrine: ein Sockel mit Füllungen und einer Schublade, darauf roter Stoff mit einer Stufe unter Glas, das in Messingkanten sitzt. Von
    /// allen Seiten zu sehen; vorn ist die Schublade.
    /// </summary>
    private static List<ModelBox> ShowcaseForm()
    {
        const int wood = Shelves.TilePlank, dark = Shelves.TileDark, panel = Shelves.TilePanel, end = Shelves.TileEnd, brass = Shelves.TileBrass, cloth = Shelves.TileCloth;
        const float a = 0.7f, b = 15.3f, post = 1.5f, top = 6.4f;
        int glass = Glazing.Tile(Glazing.TileClear);
        var l = new List<ModelBox>();
        foreach (float x in (float[])[a, b - post]) // Pfosten als Füße
            foreach (float z in (float[])[a, b - post]) l.Add(Timber(x, 0, z, x + post, top, z + post, dark, end, 1, (int)(x + z)));
        // je Seite: Schwelle, Fries und Füllung
        foreach (float z in (float[])[a + 0.15f, b - 1.15f])
        {
            bool front = z > 8;
            l.Add(Timber(a + post, 0.9f, z, b - post, 1.9f, z + 1, dark, -1, 0, front ? 1 : 2));
            l.Add(Timber(a + post, 5.7f, z, b - post, top, z + 1, dark, -1, 0, front ? 3 : 4));
            l.Add(Timber(a + post, 1.9f, z + (front ? 0.25f : 0.35f), b - post, 5.7f, z + (front ? 0.65f : 0.75f), panel, -1, 0, 5));
        }
        foreach (float x in (float[])[a + 0.15f, b - 1.15f])
        {
            l.Add(Timber(x, 0.9f, a + post, x + 1, 1.9f, b - post, dark, -1, 2, 6));
            l.Add(Timber(x, 5.7f, a + post, x + 1, top, b - post, dark, -1, 2, 7));
            l.Add(Timber(x + 0.3f, 1.9f, a + post, x + 0.7f, 5.7f, b - post, panel, -1, 2, 8));
        }
        // Schublade
        l.Add(Timber(3, 2.35f, 14.4f, 13, 5.25f, 15.15f, wood, end, 0, 9));
        l.Add(Timber(3.5f, 2.85f, 15.05f, 12.5f, 4.75f, 15.32f, panel, -1, 0, 10));
        foreach (float x in (float[])[5.4f, 10.6f])
        {
            l.Add(Timber(x - 0.55f, 3.4f, 15.3f, x + 0.55f, 4.2f, 15.42f, brass, -1, 0));
            l.Add(Timber(x - 0.3f, 3.5f, 15.42f, x + 0.3f, 4.1f, 16, brass, -1, 0));
        }
        l.Add(Timber(a + 1, 1.2f, a + 1, b - 1, 1.8f, b - 1, Shelves.TileInside, -1, 0)); // Boden, damit man nirgends hindurchsieht
        // Platte mit Kehle darunter
        l.Add(Timber(0.45f, top, 0.45f, 15.55f, top + 0.4f, 15.55f, dark, -1, 0, 11));
        l.Add(Timber(0.1f, top + 0.4f, 0.1f, 15.9f, top + 1.1f, 15.9f, wood, end, 0, 12));
        // Stoff, hinten auf einer Stufe
        l.Add(Timber(1.2f, top + 1.1f, 1.2f, 14.8f, Shelves.ClothFront, 14.8f, cloth, -1, 0));
        l.Add(Timber(1.6f, Shelves.ClothFront, 1.5f, 14.4f, Shelves.ClothBack, 7.7f, cloth, -1, 0, 1));
        // Glas in Messingkanten
        const float g0 = 0.6f, g1 = 15.4f, low = top + 1.1f, high = 15;
        const float t = 0.4f;
        foreach (float x in (float[])[g0, g1 - t])
            foreach (float z in (float[])[g0, g1 - t]) l.Add(Timber(x, low, z, x + t, high, z + t, brass, -1, 1));
        foreach (float z in (float[])[g0, g1 - t])
        {
            l.Add(Timber(g0 + t, high - t, z, g1 - t, high, z + t, brass, -1, 0));
            l.Add(Timber(g0 + t, low, z, g1 - t, low + t * 0.7f, z + t, brass, -1, 0));
            l.Add(new(g0 + t, low + t * 0.7f, z + 0.12f, g1 - t, high - t, z + 0.28f, glass, Hide: Hidden(SidesX | SidesY)));
        }
        foreach (float x in (float[])[g0, g1 - t])
        {
            l.Add(Timber(x, high - t, g0 + t, x + t, high, g1 - t, brass, -1, 2));
            l.Add(Timber(x, low, g0 + t, x + t, low + t * 0.7f, g1 - t, brass, -1, 2));
            l.Add(new(x + 0.12f, low + t * 0.7f, g0 + t, x + 0.28f, high - t, g1 - t, glass, Hide: Hidden(SidesY | SidesZ)));
        }
        l.Add(new(g0 + t, high - 0.28f, g0 + t, g1 - t, high - 0.12f, g1 - t, glass, Hide: Hidden(SidesX | SidesZ)));
        return l;
    }

    // ---------------- Schild ----------------

    /// <summary>Brett eines Schilds: zwei Dielen, nicht ganz gleich lang, mit eingebranntem Rand. Vorderseite bei <paramref name="front"/>.</summary>
    private static List<ModelBox> SignBoard(float low, float high, float front)
    {
        const int wood = Shelves.TileSign, end = Shelves.TileRoughEnd, scorch = Shelves.TileScorch;
        const float x0 = Signs.X0, x1 = Signs.X1, line = 0.3f, inset = 1.15f;
        float mid = (low + high) / 2 + 0.2f, back = front - 1;
        var l = new List<ModelBox>
        {
            Timber(x0, low, back, x1 - 0.35f, mid - 0.06f, front, wood, end, 0, 1),
            Timber(x0 + 0.3f, mid + 0.06f, back, x1, high, front - 0.05f, wood, end, 0, 2),
            Timber(x0 + 0.6f, mid - 0.1f, back + 0.1f, x1 - 0.6f, mid + 0.1f, front - 0.3f, scorch, -1, 0), // in der Fuge
        };
        float a = x0 + inset, b = x1 - inset, c = low + 0.65f, d = high - 0.65f, z = front - 0.2f, zz = front + 0.1f; // flacher würde es als gleiche Ebene gelten (Separate)
        l.Add(Timber(a, c, z, b, c + line, zz, scorch, -1, 0));
        l.Add(Timber(a, d - line, z, b, d, zz, scorch, -1, 0));
        l.Add(Timber(a, c + line, z, a + line, d - line, zz, scorch, -1, 1));
        l.Add(Timber(b - line, c + line, z, b, d - line, zz, scorch, -1, 1));
        return l;
    }

    /// <summary>Schild an der Wand: das Brett auf zwei Leisten, vier geschmiedete Nägel.</summary>
    private static List<ModelBox> WallSign()
    {
        var l = SignBoard(Signs.WallLow, Signs.WallHigh, Signs.WallFront);
        foreach (float x in (float[])[2.6f, 12.4f]) l.Add(Timber(x, Signs.WallLow + 0.5f, 0, x + 1, Signs.WallHigh - 0.5f, Signs.WallFront - 1, Shelves.TileDark, Shelves.TileEnd, 1, (int)x));
        Nails(l, Signs.WallLow, Signs.WallHigh, Signs.WallFront);
        return l;
    }

    /// <summary>Schild auf einem Pfosten, um seine Mitte gedreht; der Pfosten steht hinter dem Brett und endet in einer stumpfen Spitze.</summary>
    private static IReadOnlyList<ModelBox> PostSign(float yaw)
    {
        const float back = Signs.PostFront - 1;
        var l = SignBoard(Signs.PostLow, Signs.PostHigh, Signs.PostFront);
        l.Add(Timber(7.1f, 0, back - 1.9f, 8.9f, 15, back - 0.1f, Shelves.TileDark, Shelves.TileEnd, 1, 1));
        l.Add(Timber(7.35f, 15, back - 1.65f, 8.65f, 15.6f, back - 0.35f, Shelves.TileDark, Shelves.TileEnd, 1, 2));
        l.Add(Timber(7.65f, 15.6f, back - 1.35f, 8.35f, 15.95f, back - 0.65f, Shelves.TileDark, Shelves.TileEnd, 1, 3));
        foreach (float y in (float[])[Signs.PostLow + 1.3f, Signs.PostHigh - 2.3f]) // Querleisten halten die Dielen am Pfosten
            l.Add(Timber(2, y, back - 0.5f, 14, y + 1, back, Shelves.TileDark, Shelves.TileEnd, 0, (int)y));
        foreach (float x in (float[])[6.7f, 8.5f]) l.Add(Timber(x, 0, back - 1.5f, x + 0.8f, 0.7f, back - 0.5f, Shelves.TileDark, Shelves.TileEnd, 1, 4)); // Keile im Boden
        Nails(l, Signs.PostLow, Signs.PostHigh, Signs.PostFront);
        return [.. l.Select(p => p with { RotY = yaw, Ox = 8, Oy = 0, Oz = 8 })];
    }

    private static void Nails(List<ModelBox> l, float low, float high, float front)
    {
        foreach (float x in (float[])[0.85f, 14.7f]) // außerhalb des Rands, dort steht keine Schrift
            foreach (float y in (float[])[low + 1.9f, high - 2.3f]) l.Add(Timber(x, y, front - 0.15f, x + 0.4f, y + 0.4f, front + 0.2f, Shelves.TileIron, -1, 0));
    }

    // ---------------- Waren ----------------

    /// <summary>Größte Ware auf einem Platz im Regal (Pixel) und wie weit ein Gegenstand höchstens verkleinert ist, damit Kleines klein bleibt.</summary>
    private const float GoodsWide = 3.5f, GoodsHigh = 5.75f, GoodsDeep = 5.6f, GoodsScale = 0.5f, BagFit = 0.75f;

    /// <summary>Mitten der vier Plätze auf einem Boden, von links nach rechts.</summary>
    private static readonly float[] GoodsAt = [2.3f, 6.1f, 9.9f, 13.7f];

    /// <summary>
    /// Was auf einer Ablage steht, jedes Ding als sein Körper (<see cref="Item"/>), verkleinert, damit es auf den Platz passt. <paramref name="items"/>
    /// hat je Platz ein Feld (<see cref="Shelves.PlaceAt"/>).
    /// </summary>
    public static void EmitShelved(MeshData m, ushort block, IReadOnlyList<ItemStack> items, float sky, float light, GunBook? guns = null)
    {
        if (Content.HouseIds.IsDisplay(block))
        {
            HouseDisplay(m, block, items, sky, light, guns); // Paket House: Teller, Obstschale, Garderobe
            return;
        }
        int facing = Shelves.Facing(block);
        if (Shelves.IsToolWall(block)) HangTools(m, facing, items, sky, light, guns);
        else if (Shelves.IsGlassCase(block)) ShowPieces(m, facing, items, sky, light, guns, tall: !Shelves.IsShowcase(block));
        else if (Content.Cabinets.Is(block)) CabinetGoods(m, block, items, sky, light, guns); // Paket Handcraft
        else if (Shelves.IsShelf(block) || Shelves.IsCupboard(block) && Modern.IsOn(block))
        {
            bool shelf = Shelves.IsShelf(block);
            int places = shelf ? Shelves.ShelfPlaces : Shelves.CupboardShown, row = places / 2;
            for (int i = 0; i < items.Count && i < places; i++)
            {
                if (items[i].IsEmpty) continue;
                bool top = i < row;
                var at = shelf ? (X: GoodsAt[i % row], Y: top ? Shelves.HighBoard : Shelves.LowBoard, Z: Shelves.GoodsDepth)
                    : (X: 3.6f + 4.4f * (i % row), Y: top ? CupboardHigh : CupboardLow, Z: 6);
                int per = Shelves.PerPlace(ContainerKind.Shelf, items[i].Id);
                var body = GoodsBody(items[i], guns);
                // ein Sack steht kleiner: Seine Pilze wachsen zur Seite über ihn hinaus und dürfen den Nachbarn nicht berühren
                float fit = shelf && GrowBags.IsLive(items[i].Id) ? BagFit : 1;
                Pile(m, per > 1 ? Laid(body, GoodsBody(SizedLike(items[i].Id))) : body, System.Math.Clamp(items[i].Count, 1, per), per, i * 7 + items[i].Id, facing, at,
                    shelf ? (GoodsWide * fit, GoodsHigh * fit, GoodsDeep * fit) : (4, 4.9f, 6.4f), GoodsScale * fit, sky, light, SizeOf(items[i].Id, per > 1), stays: GrowBags.IsLive(items[i].Id));
            }
        }
    }

    /// <summary>Stücke in der Vitrine: hinten auf der Stufe zwei, vorn zwei; ein einzelnes groß in der Mitte. In der hohen haben sie mehr Höhe.</summary>
    private static void ShowPieces(MeshData m, int facing, IReadOnlyList<ItemStack> items, float sky, float light, GunBook? guns, bool tall)
    {
        float front = tall ? Shelves.TallCloth : Shelves.ClothFront, rear = tall ? Shelves.TallStep : Shelves.ClothBack;
        bool alone = items.Count(i => !i.IsEmpty) == 1;
        for (int i = 0; i < items.Count && i < Shelves.ShowPlaces; i++)
        {
            if (items[i].IsEmpty) continue;
            var body = GoodsBody(items[i], guns);
            if (Entities.Butterflies.SpeciesOf(items[i].Id) is not null) body = Laid(body); // Falter liegen wie im Schaukasten flach auf dem Tuch
            var like = SizeOf(items[i].Id, false);
            if (alone) Pile(m, body, 1, 1, items[i].Id, facing, (8, front, 11), (11, tall ? 11.5f : 6.7f, 6), tall ? 0.9f : 0.75f, sky, light, like);
            else if (i < 2) Pile(m, body, 1, 1, i, facing, (i == 0 ? 4.7f : 11.3f, rear, 4.6f), (5.6f, tall ? 8.8f : 5.2f, 5), tall ? 0.65f : 0.55f, sky, light, like);
            else Pile(m, body, 1, 1, i, facing, (i == 2 ? 4.7f : 11.3f, front, 11.1f), (5.6f, tall ? 7.5f : 5.2f, 5.6f), tall ? 0.6f : 0.55f, sky, light, like);
        }
    }

    /// <summary>Der Körper, der die Größe vorgibt, wenn es nicht der eigene ist (<see cref="SizedLike"/>), sonst null.</summary>
    private static MeshData? SizeOf(ushort item, bool laid) => SizedLike(item) is var like && like == item ? null : laid ? Laid(GoodsBody(like)) : GoodsBody(like);

    /// <summary>Grenzen eines Netzes: kleinste und größte Ecke.</summary>
    private static ((float X, float Y, float Z) Low, (float X, float Y, float Z) High) BoundsOf(MeshData body)
    {
        (float X, float Y, float Z) low = (float.MaxValue, float.MaxValue, float.MaxValue), high = (float.MinValue, float.MinValue, float.MinValue);
        for (int i = 0; i < body.VertexCount; i++)
        {
            float x = body.Positions[i * 3], y = body.Positions[i * 3 + 1], z = body.Positions[i * 3 + 2];
            low = (MathF.Min(low.X, x), MathF.Min(low.Y, y), MathF.Min(low.Z, z));
            high = (MathF.Max(high.X, x), MathF.Max(high.Y, y), MathF.Max(high.Z, z));
        }
        return (low, high);
    }

    private static MeshData GoodsBody(ushort item) => GoodsBody(new ItemStack(item, 1), null);

    /// <summary>
    /// Der Körper einer Ware auf einer Ablage. Fackeln und Lampen sind aus: Im Regal machen sie kein Licht, eine Flamme sähe wie ein Fehler aus.
    /// </summary>
    private static MeshData GoodsBody(ItemStack goods, GunBook? guns)
    {
        ushort item = goods.Id;
        var body = item == BlockIds.Torch ? Item(BlockIds.TorchUnlit) : Item(goods, guns);
        if (!Lamps.IsOil(item) && !Lamps.Is(item)) return body;
        var cold = new MeshData();
        for (int i = 0; i < body.Indices.Count; i += 6) // je Fläche vier Ecken und sechs Verweise
        {
            int from = Enumerable.Range(i, 6).Min(k => body.Indices[k]), start = cold.VertexCount;
            if ((int)body.Layers[from] == BlockRegistry.TileLampFlame) continue;
            for (int c = from; c < from + 4; c++)
                Vertex(cold, body.Positions[c * 3], body.Positions[c * 3 + 1], body.Positions[c * 3 + 2], (body.Normals[c * 3], body.Normals[c * 3 + 1], body.Normals[c * 3 + 2]),
                    body.Uvs[c * 2], body.Uvs[c * 2 + 1], (int)body.Layers[c], 1, 1, 0);
            for (int k = 0; k < 6; k++) cold.Indices.Add(start + body.Indices[i + k] - from);
        }
        return cold;
    }

    /// <summary>Flaches wie Knochen, Stöcke und Felle, das in der Hand aufrecht gezeigt wird, liegt auf dem Brett: mit der Vorderseite nach oben. Anderes bleibt, wie es ist.
    /// <paramref name="like"/> entscheidet, wenn Verwandtes gleich herum liegen soll (<see cref="SizeOf"/>).</summary>
    private static MeshData Laid(MeshData body, MeshData? like = null)
    {
        if (body.IsEmpty) return body;
        var (low, high) = BoundsOf(like ?? body);
        return high.Z - low.Z > 0.5f * MathF.Min(high.X - low.X, high.Y - low.Y) ? body : OnItsBack(body);
    }

    /// <summary>Aufrecht Gebautes auf den Rücken gelegt: was vorn war, liegt oben, was oben war, hinten.</summary>
    private static MeshData OnItsBack(MeshData body)
    {
        var flat = new MeshData();
        for (int i = 0; i < body.VertexCount; i++)
            Vertex(flat, body.Positions[i * 3], body.Positions[i * 3 + 2], -body.Positions[i * 3 + 1], (body.Normals[i * 3], body.Normals[i * 3 + 2], -body.Normals[i * 3 + 1]),
                body.Uvs[i * 2], body.Uvs[i * 2 + 1], (int)body.Layers[i], 1, 1, 0);
        flat.Indices.AddRange(body.Indices);
        return flat;
    }

    /// <summary>
    /// Ein Ding oder ein kleiner Stapel davon: <paramref name="count"/> von höchstens <paramref name="per"/> Stück. Die Größe gilt für den vollen
    /// Platz, sonst schrumpfte das erste Brot, wenn ein zweites dazukommt. Flaches liegt aufeinander, Hohes steht nebeneinander.
    /// <paramref name="like"/> gibt Maßstab und Anordnung vor, wenn Verwandtes in einer Größe zueinander stehen soll; mit <paramref name="stays"/> auch, wo der Fuß steht: Was daran wächst,
    /// verschiebt es nicht.
    /// </summary>
    private static void Pile(MeshData m, MeshData body, int count, int per, int seed, int facing, (float X, float Y, float Z) at, (float X, float Y, float Z) room, float most, float sky, float light,
        MeshData? like = null, bool lit = false, bool stays = false)
    {
        if (body.IsEmpty) return;
        var (low, high) = BoundsOf(like ?? body);
        float w = MathF.Max(0.01f, (high.X - low.X) * 16), h = MathF.Max(0.01f, (high.Y - low.Y) * 16), d = MathF.Max(0.01f, (high.Z - low.Z) * 16);
        (int X, int Y, int Z) grid = (1, 1, 1);
        float scale = 0, best = 0;
        foreach (var g in per <= 1 ? [(1, 1, 1)] : per == 2 ? [(1, 1, 2)] : ((int X, int Y, int Z)[])[(2, 1, 2), (1, 2, 2), (1, 4, 1), (2, 2, 1)])
        {
            float s = MathF.Min(most, MathF.Min(room.X / (g.X * w), MathF.Min(room.Y / (g.Y * h), room.Z / (g.Z * d))));
            float worth = g.Y == 1 ? s * 1.3f : s; // lieber etwas kleiner nebeneinander als gestapelt: Eier und Beeren türmt niemand auf
            if (worth > best * 1.02f) (grid, scale, best) = (g, s, worth);
        }
        if (like is not null && !stays)
        {
            (low, high) = BoundsOf(body);
            (w, h, d) = ((high.X - low.X) * 16, (high.Y - low.Y) * 16, (high.Z - low.Z) * 16);
        }
        for (int n = 0; n < count; n++)
        {
            // erst die untere Lage, darin vorn beginnen
            int lower = grid.X * grid.Z, y = n / lower, z = n % lower / grid.X, x = n % lower % grid.X;
            float yaw = ((float)Gen.Hashing.Unit(5101, seed, n, 1) - 0.5f) * (per > 1 ? 16 : 10);
            float ox = (x - (grid.X - 1) / 2f) * w * scale, oz = ((grid.Z - 1) / 2f - z) * d * scale;
            if (count <= lower / 2) oz = 0; // eine halbe Reihe steht in der Mitte
            Put(m, body, scale, yaw, facing, (at.X + ox, at.Y + y * h * scale, at.Z + oz), ((low.X + high.X) / 2, low.Y, (low.Z + high.Z) / 2), sky, light, lit);
        }
    }

    /// <summary>Ein fertiges Netz verkleinert, um die Hochachse gedreht und mit dem Punkt <paramref name="foot"/> an die Stelle <paramref name="at"/> (Pixel im Bauplan) gestellt.</summary>
    private static void Put(MeshData m, MeshData body, float scale, float yaw, int facing, (float X, float Y, float Z) at, (float X, float Y, float Z) foot, float sky, float light, bool lit = false)
    {
        var (s, c) = SinCos(yaw);
        int start = m.VertexCount;
        for (int i = 0; i < body.VertexCount; i++)
        {
            (float X, float Z) Turn(float x, float z)
            {
                (x, z) = (x * c + z * s, -x * s + z * c);
                for (int k = 0; k < (facing & 3); k++) (x, z) = (-z, x);
                return (x, z);
            }
            float px = (body.Positions[i * 3] - foot.X) * scale, py = (body.Positions[i * 3 + 1] - foot.Y) * scale, pz = (body.Positions[i * 3 + 2] - foot.Z) * scale;
            var p = Turn(px, pz);
            var (bx, bz) = (at.X / 16 - 0.5f, at.Z / 16 - 0.5f);
            for (int k = 0; k < (facing & 3); k++) (bx, bz) = (-bz, bx);
            var n = Turn(body.Normals[i * 3], body.Normals[i * 3 + 2]);
            float ny = body.Normals[i * 3 + 1];
            // auch was sonst glüht oder leuchtet, bekommt hier nur das Licht des Raums; Lampen am Boden brennen (lit)
            Vertex(m, 0.5f + bx + p.X, at.Y / 16 + py, 0.5f + bz + p.Z, (n.X, ny, n.Z), body.Uvs[i * 2], body.Uvs[i * 2 + 1], (int)body.Layers[i],
                Shade(n.X, ny, n.Z), sky, lit && body.BlockLight[i] >= 1 ? 1 : light);
        }
        foreach (int i in body.Indices) m.Indices.Add(start + i);
    }
}
