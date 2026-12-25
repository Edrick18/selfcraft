using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Eistruhe und Eisschrank (<see cref="Icebox"/>), aus rohem Holz, dazwischen Stroh, im Schrank mit Blech ausgeschlagen. Sie stehen im lokalen Rahmen: Pixel ab der
/// Blockmitte, +Z nach hinten, −Z zum Betrachter, der hat −X zur Rechten; beim Schrank gelten die Maße ab der Mitte der unteren Hälfte (−8 bis 24). Deckel, Türen,
/// das Eis im Fach und die Vorräte zeichnet das Spiel (IceboxRenderer).
/// </summary>
public static partial class Models
{
    /// <summary>In die Richtung des Möbels legen; quer gestellt läuft auch die Maserung in die andere Richtung.</summary>
    private static ModelBox[] IceboxLay(IEnumerable<ModelBox> parts, ushort id)
    {
        int dir = SteamWorksDir(id);
        bool across = (Modern.FacingOf(id) & 1) != 0;
        return [.. parts.Select(b => Lay(b, dir)).Select(b => across && b.Grain is 0 or 2 ? b with { Grain = 2 - b.Grain } : b)];
    }

    // ---------------- Eistruhe ----------------

    /// <summary>Oberkante der Wände, halbe Breite und Tiefe außen; die Höhlung: halbe Breite und Tiefe, Boden, und wo die Trennwand zum Eisfach steht.</summary>
    private const float IceChestRim = 2.6f, IceChestX = 7.5f, IceChestZ = 6.5f, IceHollowX = 5.2f, IceHollowZ = 4.2f, IceHollowFloor = -5.6f, IceWallFrom = 2, IceWallTo = 2.6f;

    /// <summary>Scharnier des Deckels und wie weit er aufgeht.</summary>
    public static readonly (float X, float Y, float Z) IceChestHinge = (0, IceChestRim + 0.2f, IceChestZ - 0.4f);

    public const float IceChestOpenAngle = 82;

    /// <summary>Kasten aus groben Brettern auf zwei Kufen: außen Brett, dann gestopftes Stroh, innen ein glattes Brett. Links teilt eine Wand das Eisfach ab.</summary>
    private static List<ModelBox> IceChestBody()
    {
        const int rough = Shelves.TileRough, roughEnd = Shelves.TileRoughEnd, dark = Shelves.TileDark, end = Shelves.TileEnd, inside = Shelves.TileInside, peg = Shelves.TilePeg;
        int straw = Ib(Icebox.TileStraw), cord = ShT(Shelves.TileCord);
        var l = new List<ModelBox>();
        foreach (float s in BothSides)
        {
            float a = MathF.Min(s * 4.4f, s * 6.2f), b = MathF.Max(s * 4.4f, s * 6.2f);
            l.Add(Timber(a, -8, -6.1f, b, -7.1f, 6.1f, dark, end, 2, s > 0 ? 1 : 2)); // Kufen
        }
        l.Add(Timber(-7, -7.1f, -6, 7, -6.2f, 6, rough, roughEnd, 0, 3));
        l.Add(Timber(-IceHollowX - 0.3f, -6.2f, -IceHollowZ - 0.3f, IceHollowX + 0.3f, IceHollowFloor, IceHollowZ + 0.3f, inside, -1, 0, 4));
        (float From, float To, float Out)[] boards = [(-7.1f, -4, 0), (-3.9f, -0.7f, 0.12f), (-0.6f, 2.4f, -0.06f)]; // drei Bretter übereinander, jedes sitzt etwas anders
        for (int k = 0; k < boards.Length; k++)
        {
            var (y0, y1, o) = boards[k];
            l.Add(Timber(-6.9f, y0, -IceChestZ - o, 6.9f, y1, -IceChestZ + 0.9f, rough, roughEnd, 0, k));
            l.Add(Timber(-6.9f, y0, IceChestZ - 0.9f, 6.9f, y1, IceChestZ + o, rough, roughEnd, 0, k + 3));
            foreach (float s in BothSides)
                l.Add(Timber(MathF.Min(s * (IceChestX - 0.9f), s * (IceChestX + o)), y0, -5.6f, MathF.Max(s * (IceChestX - 0.9f), s * (IceChestX + o)), y1, 5.6f, rough, roughEnd, 2, k + (s > 0 ? 6 : 9)));
        }
        foreach (float s in BothSides)
        foreach (float t in BothSides) // Eckpfosten mit Holznägeln
        {
            float x0 = MathF.Min(s * 6.3f, s * 7.8f), x1 = MathF.Max(s * 6.3f, s * 7.8f);
            l.Add(Timber(x0, -7.6f, MathF.Min(t * 5.5f, t * 6.85f), x1, 2.55f, MathF.Max(t * 5.5f, t * 6.85f), dark, end, 1, (s > 0 ? 1 : 0) + (t > 0 ? 2 : 0)));
            if (t > 0) continue;
            foreach (float y in new[] { -5.4f, -2.2f, 1 }) l.Add(Timber(s * 7.05f - 0.25f, y - 0.25f, -7.05f, s * 7.05f + 0.25f, y + 0.25f, -6.7f, peg, -1, 2));
        }
        // Stroh zwischen den Wänden, obenauf etwas herausgequollen; innen glatte Bretter
        const float strawTop = 2.05f;
        l.Add(new(-6.6f, -6, -5.6f, 6.6f, strawTop, -4.7f, straw));
        l.Add(new(-6.6f, -6, 4.7f, 6.6f, strawTop - 0.1f, 5.6f, straw));
        foreach (float s in BothSides)
        {
            l.Add(new(MathF.Min(s * 5.7f, s * 6.6f), -6, -4.7f, MathF.Max(s * 5.7f, s * 6.6f), strawTop + 0.1f, 4.7f, straw));
            l.Add(Timber(MathF.Min(s * IceHollowX, s * 5.7f), IceHollowFloor, -IceHollowZ, MathF.Max(s * IceHollowX, s * 5.7f), 2.35f, IceHollowZ, inside, end, 2, s > 0 ? 5 : 6));
            l.Add(Timber(-5.7f, IceHollowFloor, MathF.Min(s * IceHollowZ, s * 4.7f), 5.7f, 2.3f, MathF.Max(s * IceHollowZ, s * 4.7f), inside, end, 0, s > 0 ? 7 : 8));
        }
        // Halme, die aus den Fugen schauen
        for (int i = 0; i < 9; i++)
        {
            float x = -5.8f + 11.6f * MfRand(611, i, 0), y = i % 3 == 0 ? 2.1f : i % 3 == 1 ? -0.65f : -3.95f, z = i % 3 == 0 ? -5.5f : -6.7f, len = 0.7f + 0.9f * MfRand(611, i, 1);
            l.Add(MfR(x - len, y - 0.12f, z - 0.12f, x + len, y + 0.12f, z + 0.12f, straw, 0, (MfRand(611, i, 2) - 0.5f) * 50, (MfRand(611, i, 3) - 0.5f) * 60, x, y, z));
        }
        // Trennwand aus zwei Brettern mit einem Spalt, durch den die Kälte zieht
        l.Add(Timber(IceWallFrom, IceHollowFloor, -IceHollowZ, IceWallTo, -2.7f, IceHollowZ, Shelves.TilePanel, end, 2, 9));
        l.Add(Timber(IceWallFrom, -1.9f, -IceHollowZ, IceWallTo, 1.3f, IceHollowZ, Shelves.TilePanel, end, 2, 10));
        // Zapfen vorn links: Hier läuft das Schmelzwasser ab. Seitlich Griffe aus Schnur
        l.Add(Timber(3.4f, -6.4f, -7.6f, 4.3f, -5.5f, -6.4f, peg, end, 2, 11));
        foreach (float s in BothSides)
        {
            float x0 = MathF.Min(s * 7.6f, s * 8), x1 = MathF.Max(s * 7.6f, s * 8);
            l.Add(new(x0, -2.3f, -2.1f, x1, -1.8f, 2.1f, cord));
            foreach (float t in BothSides) l.Add(new(x0, -1.9f, MathF.Min(t * 1.7f, t * 2.2f), x1, -0.2f, MathF.Max(t * 1.7f, t * 2.2f), cord));
        }
        return l;
    }

    /// <summary>
    /// Der Deckel, um sein Scharnier gebaut (<see cref="IceChestHinge"/>): drei Bretter unter zwei Querleisten, darunter ein mit Stroh gefüllter Stopfen, der in die
    /// Truhe greift. Gedreht wird er um die X-Achse, nach vorn oben.
    /// </summary>
    public static IReadOnlyList<ModelBox> IceChestLid => _iceChestLid ??= [.. BuildIceChestLid()];

    private static ModelBox[]? _iceChestLid;

    private static IEnumerable<ModelBox> BuildIceChestLid()
    {
        const int rough = Shelves.TileRough, roughEnd = Shelves.TileRoughEnd, dark = Shelves.TileDark, end = Shelves.TileEnd, inside = Shelves.TileInside, peg = Shelves.TilePeg;
        float back = 0.7f, mid = -IceChestHinge.Z;
        for (int k = 0; k < 3; k++) // von hinten nach vorn
            yield return Timber(-7.8f, k == 1 ? 0.04f : 0, back - 4.6f * (k + 1) + 0.1f, 7.8f, k == 1 ? 1.32f : 1.2f, back - 4.6f * k, rough, roughEnd, 0, k + 4);
        foreach (float s in BothSides)
        {
            float x0 = MathF.Min(s * 3.9f, s * 5.6f), x1 = MathF.Max(s * 3.9f, s * 5.6f);
            yield return Timber(x0, 1.2f, back - 13.3f, x1, 2.1f, back - 0.3f, dark, end, 2, s > 0 ? 3 : 4);
            for (int k = 0; k < 3; k++) yield return Timber(s * 4.75f - 0.25f, 2, back - 2.4f - k * 4.4f, s * 4.75f + 0.25f, 2.25f, back - 1.9f - k * 4.4f, peg, -1, 1);
            yield return new(MathF.Min(s * 4.2f, s * 5.3f), -1.8f, back - 0.2f, MathF.Max(s * 4.2f, s * 5.3f), 0.8f, back + 0.2f, ShT(Shelves.TileCord)); // Bänder als Scharnier
        }
        yield return new(-4.95f, -0.75f, mid - 3.95f, 4.95f, 0.05f, mid + 3.95f, Ib(Icebox.TileStraw));
        yield return Timber(-4.8f, -1.2f, mid - 3.8f, 4.8f, -0.7f, mid + 3.8f, inside, end, 0, 6);
        yield return Timber(-1.7f, 0.1f, back - 14.6f, 1.7f, 0.95f, back - 13.6f, dark, end, 0, 5); // Griffleiste
    }

    // ---------------- Eisschrank ----------------

    /// <summary>
    /// Maße ab der Mitte der unteren Hälfte: halbe Breite, Vorder- und Rückseite, die beiden Kammern (von, bis), innen halbe Breite, und die Böden der Vorräte.
    /// </summary>
    private const float CabinetX = 7.5f, CabinetFront = -6.4f, CabinetBack = 7, CabinetLow = -5.2f, CabinetMid = 12, IceRoomLow = 13.6f, IceRoomHigh = 21, CabinetInsideX = 6.1f,
        CabinetInsideBack = 5.7f;

    private static readonly float[] CabinetShelves = [CabinetLow, 0.6f, 6.4f];

    /// <summary>Wo die Türen hängen (links, vom Betrachter) und wie weit die untere und die obere aufgehen (Grad, zum Betrachter hin).</summary>
    public static readonly (float X, float Y, float Z) IceCabinetHinge = (7.3f, 0, CabinetFront - 0.1f);

    public const float IceCabinetOpenAngle = 104, IceRoomOpenAngle = 118;

    /// <summary>
    /// Der Schrank ohne Türen: dunkle Pfosten und Füllungen, Kranz und Sockel, innen Blech. Unten drei Böden für die Vorräte, oben auf Latten das Eis.
    /// </summary>
    private static List<ModelBox> IceCabinetBody()
    {
        const int dark = Shelves.TileDark, panel = Shelves.TilePanel, end = Shelves.TileEnd, wood = Shelves.TilePlank;
        int sheet = Ib(Icebox.TileSheet), rim = Ib(Icebox.TileSheetEdge);
        var l = new List<ModelBox>();
        const float top = 22;
        foreach (float s in BothSides)
        {
            void Side(float a, float y0, float z0, float b, float y1, float z1, int tile, int ends, int grain, int piece) =>
                l.Add(Timber(MathF.Min(s * a, s * b), y0, z0, MathF.Max(s * a, s * b), y1, z1, tile, ends, grain, piece + (s > 0 ? 1 : 0)));
            Side(6.5f, -6.6f, CabinetFront, CabinetX, top, -4.8f, dark, end, 1, 0);                         // Pfosten
            Side(6.5f, -6.6f, 5.4f, CabinetX, top, CabinetBack, dark, end, 1, 2);
            Side(6.55f, -6.6f, -4.8f, CabinetX - 0.1f, -4.8f, 5.4f, dark, -1, 2, 4);                             // Riegel
            Side(6.55f, 11.9f, -4.8f, CabinetX - 0.1f, 13.5f, 5.4f, dark, -1, 2, 6);
            Side(6.55f, 20.4f, -4.8f, CabinetX - 0.1f, top, 5.4f, dark, -1, 2, 8);
            Side(6.6f, -4.8f, -4.8f, CabinetX - 0.4f, 11.9f, 5.4f, panel, -1, 1, 10);                        // Füllungen
            Side(6.6f, 13.5f, -4.8f, CabinetX - 0.4f, 20.4f, 5.4f, panel, -1, 1, 12);
            l.Add(new(MathF.Min(s * CabinetInsideX, s * 6.55f), CabinetLow, -5.9f, MathF.Max(s * CabinetInsideX, s * 6.55f), CabinetMid, CabinetInsideBack, sheet, rim)); // Blech
            l.Add(new(MathF.Min(s * CabinetInsideX, s * 6.55f), IceRoomLow - 0.6f, -5.9f, MathF.Max(s * CabinetInsideX, s * 6.55f), IceRoomHigh, CabinetInsideBack, sheet, rim));
            Side(5.6f, -8, -6.7f, 7.7f, -6.5f, -4.8f, dark, end, 1, 14);                                  // Füße
            Side(5.6f, -8, 5.2f, 7.7f, -6.5f, 7.1f, dark, end, 1, 16);
            l.Add(new(MathF.Min(s * 6.95f, s * 7.75f), 1.6f, -1.6f, MathF.Max(s * 6.95f, s * 7.75f), 2.4f, 1.6f, ShT(Shelves.TileIron))); // Tragegriff
        }
        l.Add(Timber(-6.6f, -6.6f, CabinetBack - 0.8f, 6.6f, top, CabinetBack - 0.1f, panel, -1, 1, 5));
        l.Add(new(-6.2f, CabinetLow, CabinetInsideBack, 6.2f, CabinetMid, CabinetBack - 0.8f, sheet));
        l.Add(new(-6.2f, IceRoomLow - 0.6f, CabinetInsideBack, 6.2f, IceRoomHigh, CabinetBack - 0.8f, sheet));
        // Böden: unten, zwischen den Kammern, oben; die vorderen Kanten sind Holz
        l.Add(Timber(-6.55f, -6.6f, CabinetFront + 0.1f, 6.55f, -5.5f, 6.1f, dark, end, 0, 3));
        l.Add(new(-6.2f, -5.55f, -5.8f, 6.2f, CabinetLow, 5.9f, sheet));
        l.Add(Timber(-6.55f, CabinetMid - 0.1f, CabinetFront + 0.1f, 6.55f, IceRoomLow - 0.6f, 6.1f, dark, end, 0, 4));
        l.Add(Timber(-6.55f, IceRoomHigh - 0.1f, CabinetFront + 0.1f, 6.55f, top, 6.1f, dark, end, 0, 5));
        l.Add(new(-6.2f, IceRoomLow - 0.7f, -5.8f, 6.2f, IceRoomLow - 0.35f, 5.9f, sheet)); // Wanne unter dem Eis
        for (int k = 0; k < 5; k++) l.Add(Timber(-5 + k * 2.5f - 0.45f, IceRoomLow - 0.4f, -5.5f, -5 + k * 2.5f + 0.45f, IceRoomLow, 5.6f, wood, end, 2, k)); // Latten
        foreach (float y in CabinetShelves.Skip(1)) // Einlegeböden aus Latten
        {
            for (int k = 0; k < 4; k++) l.Add(Timber(-6.05f, y - 0.5f, -4.9f + k * 2.7f, 6.05f, y, -4.9f + k * 2.7f + 2.1f, wood, end, 0, k + (int)y));
            foreach (float s in BothSides) l.Add(Timber(s * 5.6f - 0.4f, y - 0.95f, -4.8f, s * 5.6f + 0.4f, y - 0.45f, 5.5f, dark, end, 2, 7)); // Leisten darunter
        }
        // Kranz in zwei Stufen
        l.Add(Timber(-7.8f, top, -7.1f, 7.8f, top + 0.8f, 7.1f, dark, end, 0, 8));
        l.Add(Timber(-7.4f, top + 0.8f, -6.7f, 7.4f, top + 1.5f, 6.9f, wood, end, 0, 9));
        return l;
    }

    /// <summary>Der Teil des Schranks, der in der unteren (−8 bis 8) oder in der oberen Hälfte steht.</summary>
    private static IEnumerable<ModelBox> IceCabinetHalf(bool upper)
    {
        float from = upper ? 8 : -8, to = upper ? 24 : 8;
        foreach (var b in IceCabinetBody())
            if (MathF.Max(b.Y0, from) + 0.01f < MathF.Min(b.Y1, to)) yield return Moved(b with { Y0 = MathF.Max(b.Y0, from), Y1 = MathF.Min(b.Y1, to) }, 0, upper ? -16 : 0, 0);
    }

    /// <summary>Die untere Tür (Vorräte) und die obere (Eis), um ihr Band gebaut (<see cref="IceCabinetHinge"/>): Rahmen und Füllung, innen Blech, eiserne Bänder und Riegel.</summary>
    public static IReadOnlyList<ModelBox> IceCabinetDoor => _iceCabinetDoor ??= [.. BuildIceDoor(-5.9f, 12.5f, 1)];

    public static IReadOnlyList<ModelBox> IceRoomDoor => _iceRoomDoor ??= [.. BuildIceDoor(12.9f, 21.7f, 5)];

    private static ModelBox[]? _iceCabinetDoor, _iceRoomDoor;

    private static IEnumerable<ModelBox> BuildIceDoor(float y0, float y1, int piece)
    {
        const int panel = Shelves.TilePanel, end = Shelves.TileEnd, wood = Shelves.TilePlank;
        int iron = ShT(Shelves.TileIron), sheet = Ib(Icebox.TileSheet), rim = Ib(Icebox.TileSheetEdge);
        const float wide = 14.6f, frame = 1.9f, thick = -1;
        yield return Timber(-frame, y0, thick, 0, y1, 0, wood, end, 1, piece);                                  // Rahmen
        yield return Timber(-wide, y0, thick, -wide + frame, y1, 0, wood, end, 1, piece + 1);
        yield return Timber(-wide + frame, y0, thick + 0.05f, -frame, y0 + frame, -0.05f, wood, -1, 0, piece + 2);
        yield return Timber(-wide + frame, y1 - frame, thick + 0.05f, -frame, y1, -0.05f, wood, -1, 0, piece + 3);
        yield return Timber(-wide + frame, y0 + frame, thick + 0.45f, -frame, y1 - frame, -0.1f, panel, -1, 1, piece + 4);
        yield return Timber(-wide + frame + 0.9f, y0 + frame + 0.9f, thick + 0.2f, -frame - 0.9f, y1 - frame - 0.9f, thick + 0.6f, panel, -1, 1, piece + 5); // aufgesetzte Füllung
        yield return new(-wide + 1.5f, y0 + 1, -0.1f, -1.5f, y1 - 1, 0.35f, sheet, rim);                                        // Blech innen, ringsum angenagelt
        for (int k = 0; k < 4; k++)
        foreach (float y in new[] { y0 + 1.6f, y1 - 1.6f })
            yield return new(-wide + 2.1f + k * 3.47f - 0.2f, y - 0.2f, 0.2f, -wide + 2.1f + k * 3.47f + 0.2f, y + 0.2f, 0.5f, iron);
        foreach (float y in new[] { y0 + 1.4f, y1 - 1.4f }) // Bänder
        {
            yield return new(-3.8f, y - 0.4f, thick - 0.18f, 0.1f, y + 0.4f, thick + 0.3f, iron);
            yield return new(-0.5f, y - 0.75f, thick - 0.4f, 0.4f, y + 0.75f, thick + 0.4f, iron);
        }
        float at = (y0 + y1) / 2; // Riegel mit Griff
        yield return new(-wide + 0.2f, at - 0.9f, thick - 0.22f, -wide + 1.7f, at + 0.9f, thick + 0.3f, iron);
        yield return new(-wide + 0.55f, at - 0.3f, thick - 0.75f, -wide + 1.2f, at + 0.3f, thick - 0.1f, iron);
        yield return new(-wide + 0.4f, at - 0.32f, thick - 1.05f, -wide + 3.3f, at + 0.28f, thick - 0.65f, iron);
        yield return new(-wide - 0.35f, at - 0.35f, thick - 0.1f, -wide + 0.4f, at + 0.35f, thick + 0.45f, iron);
    }

    // ---------------- Eis und Vorräte darin ----------------

    /// <summary>Das Eis im Fach, so viel, wie noch da ist. Im selben Rahmen wie das Möbel.</summary>
    public static IReadOnlyList<ModelBox> IceboxIce(ushort block, IceView v)
    {
        if (v.Kind == 0) return [];
        bool chest = Icebox.IsChest(block);
        var l = new List<ModelBox>();
        float share = v.Fill / (float)Icebox.FillSteps;
        if (chest) IceBin(l, IceWallTo + 0.05f, -IceHollowZ + 0.05f, IceHollowX - 0.05f, IceHollowZ - 0.05f, IceHollowFloor, 1 + 5.8f * share, v, 1, 3);
        else IceBin(l, -CabinetInsideX + 0.2f, -4.8f, CabinetInsideX - 0.2f, 5.4f, IceRoomLow, 1.2f + 5 * share, v, 5, 3);
        return l;
    }

    /// <summary>Ein Fach voll Eis oder Schnee: ein Bett bis kurz unter die Oberkante, davor und darüber lose Stücke, je Lage <paramref name="nx"/> mal <paramref name="nz"/>.</summary>
    private static void IceBin(List<ModelBox> l, float x0, float z0, float x1, float z1, float floor, float high, IceView v, int nx, int nz)
    {
        int ice = Ib(Icebox.TileIce), broken = Ib(Icebox.TileIceBroken), snow = Ib(Icebox.TileSnow);
        bool snowy = (v.Kind & Icebox.HasSnow) != 0;
        float top = floor + high, wide = (x1 - x0) / nx, deep = (z1 - z0) / nz;
        int layers = System.Math.Max(1, (int)MathF.Round(high / 1.9f));
        if (snowy) l.Add(new(x0 + 0.1f, floor - 0.05f, z0 + 0.5f, x1 - 0.1f, top - 0.7f, z1, snow));
        else if (layers > 1) l.Add(new(x0 + 0.1f, floor - 0.05f, z0 + 1.3f, x1 - 0.1f, top - 1.3f, z1, ice));
        for (int y = 0; y < layers; y++)
        for (int z = 0; z < nz; z++)
        for (int x = 0; x < nx; x++)
        {
            if (y < layers - 1 && z > 0) continue; // innen sieht man nichts
            if (v.Fill <= 1 && (x + z) % 2 == 1) continue;
            int i = y * 100 + z * 10 + x;
            float rnd(int k) => MfRand(91, i, k);
            // große und kleine Brocken durcheinander, jede Lage um ein halbes Stück versetzt
            float w = wide * (0.34f + 0.28f * rnd(0)), d = deep * (0.36f + 0.16f * rnd(1)), h = high / layers * (0.42f + 0.26f * rnd(2));
            float cx = x0 + (x + 0.5f + (nx > 1 ? (y % 2 - 0.5f) * 0.5f + (rnd(6) - 0.5f) * 0.3f : 0)) * wide, cz = z0 + (z + 0.5f) * deep, cy = floor + (y + 0.5f) * high / layers;
            if (snowy) (h, cy) = (h * 0.8f, cy - 0.1f);
            // nicht durch Wand oder Trennwand: gekippte Stücke sind etwas kleiner
            d = MathF.Min(d, deep / 2 * 0.95f);
            if (nx == 1) w = MathF.Min(w, wide / 2 * 0.92f);
            else cx = System.Math.Clamp(cx, x0 + w * 1.15f, x1 - w * 1.15f);
            float tilt = nx > 1 ? 30 : 18;
            l.Add(MfR(cx - w, cy - h, cz - d, cx + w, cy + h, cz + d, snowy ? snow : i % 2 == 0 ? broken : ice, (rnd(3) - 0.5f) * tilt, (rnd(4) - 0.5f) * tilt * 1.4f, (rnd(5) - 0.5f) * tilt, cx, cy, cz,
                top: snowy ? snow : i % 3 == 0 ? ice : broken));
        }
    }

    /// <summary>
    /// Die Vorräte in der offenen Truhe oder auf den Böden des Schranks, jedes Ding als sein Körper. <paramref name="shown"/> ist die Anzeige des Servers: vorn der
    /// Stand des Möbels, dahinter der Inhalt. Maße in Blöcken ab der Ecke der unteren Hälfte.
    /// </summary>
    public static void EmitIceboxGoods(MeshData m, ushort block, IReadOnlyList<ItemStack> shown, float sky, float light)
    {
        int facing = Modern.FacingOf(block);
        bool chest = Icebox.IsChest(block);
        for (int i = 0; i < Icebox.SeenSlots(chest ? ContainerKind.IceChest : ContainerKind.IceCabinet) && i + 1 < shown.Count; i++)
        {
            var s = shown[i + 1];
            if (s.IsEmpty) continue;
            // Bauplan: Rückwand bei z = 0, x nach rechts
            (float X, float Y, float Z) at, room;
            if (chest)
            {
                float wide = (IceHollowX + IceWallFrom) / 2, deep = 2 * IceHollowZ / 3;
                at = (8 - IceWallFrom + (i % 2 + 0.5f) * wide, 8 + IceHollowFloor + 0.05f, 8 - IceHollowZ + (i / 2 + 0.5f) * deep);
                room = (wide - 0.4f, 5.4f, deep - 0.3f);
            }
            else
            {
                float wide = 2 * CabinetInsideX / 3;
                int level = 2 - i / 3; // in Augenhöhe beginnen
                at = (8 - CabinetInsideX + (i % 3 + 0.5f) * wide, 8 + CabinetShelves[level] + 0.05f, 8.2f);
                room = (wide - 0.5f, 4.6f, 7.6f);
            }
            int per = System.Math.Clamp(ItemRegistry.MaxStack(s.Id), 1, 4);
            var body = GoodsBody(s.Id);
            Pile(m, per > 1 ? Laid(body) : body, System.Math.Clamp(s.Count, 1, per), per, i * 5 + s.Id, facing, at, room, 0.6f, sky, light, SizeOf(s.Id, per > 1));
        }
    }

    /// <summary>Geschlossen und ganz, für Hand und Fach.</summary>
    private static IReadOnlyList<ModelBox> WholeIcebox(bool chest)
    {
        var whole = chest ? IceChestBody() : IceCabinetBody();
        if (chest) whole.AddRange(IceChestLid.Select(b => Moved(b, IceChestHinge.X, IceChestHinge.Y, IceChestHinge.Z)));
        else whole.AddRange(IceCabinetDoor.Concat(IceRoomDoor).Select(b => Moved(b, IceCabinetHinge.X, IceCabinetHinge.Y, IceCabinetHinge.Z)));
        return MfFit([.. whole.Select(b => Lay(b, 5))], 16);
    }
}
