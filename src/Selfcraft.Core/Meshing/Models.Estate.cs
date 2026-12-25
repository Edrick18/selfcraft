using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Modelle der Gruppe „Hof von allein“ (<see cref="Estate"/>). Alles ist für die Richtung Norden gebaut und wird dann gedreht
/// (<see cref="EstateDir"/>): Beim Portal liegt das Feld im Norden (−Z), gefahren wird längs X; das Klimagerät hat die Wand im Norden und
/// bläst nach Süden. Schienen, Schaltkasten und Gehäuse stehen im Chunk. Portal, Katze, Arm, Räder und Lüfter bewegen sich und werden im
/// Spiel gezeichnet; ihre Maße zählen in Pixeln ab der Mitte der Schiene unter dem Portal (Höhe ab dem Boden) oder ab ihrer Achse.
/// </summary>
public static partial class Models
{
    /// <summary>Richtung für <see cref="Emit(MeshData, IReadOnlyList{ModelBox}, float, float, float, LightAt, int)"/> und <see cref="Lay"/>, in die ein nach Norden gebautes Teil gedreht wird.</summary>
    public static int EstateDir(int facing) => (facing & 3) switch { 0 => 4, 1 => 1, 2 => 5, _ => 0 };

    private static ModelBox[] EstateLaid(int facing, IEnumerable<ModelBox> parts)
    {
        int dir = EstateDir(facing);
        return [.. parts.Select(b => Lay(b with
        {
            X0 = b.X0 - 8, X1 = b.X1 - 8, Y0 = b.Y0 - 8, Y1 = b.Y1 - 8, Z0 = b.Z0 - 8, Z1 = b.Z1 - 8, Ox = b.Ox - 8, Oy = b.Oy - 8, Oz = b.Oz - 8,
        }, dir))];
    }

    /// <summary>Lämpchen, die selbst leuchten (für <see cref="TileGlows"/>).</summary>
    private static bool EstateGlows(int tile) =>
        tile == Estate.Tile(Estate.TileLampOn) || tile == Estate.Tile(Estate.TileLampCool) || tile == Estate.Tile(Estate.TileLampHeat);

    /// <summary>Form in der Welt; null zeichnet den Kasten des Blocks.</summary>
    private static IReadOnlyList<ModelBox>? EstateBlock(ushort id)
    {
        if (Estate.IsRail(id)) return EstateLaid(Estate.RailAxis(id), RailPiece(Estate.HasStop(id, false), Estate.HasStop(id, true)));
        if (Estate.IsGantry(id))
            return [.. EstateLaid(Estate.RailAxis(id), RailPiece(false, false)), .. EstateLaid(Modern.FacingOf(id), GantryCabinet(Modern.IsOn(id)))];
        if (Estate.IsClimateUnit(id)) return EstateLaid(Modern.FacingOf(id), ClimateCase(id));
        return null;
    }

    /// <summary>Form in der Hand und im Symbol; null nimmt bei Blöcken die Form in der Welt, bei Gegenständen ein Klötzchen.</summary>
    private static IReadOnlyList<ModelBox>? EstateItem(ushort id) => id switch
    {
        BlockIds.PlantingField => [new(0, 0, 0, 16, 16, 16, Es(Estate.TileSoil), TopTile: Es(Estate.TileSoilField))],
        BlockIds.FieldRail => RailSmall,
        BlockIds.FieldGantry => GantrySmall,
        BlockIds.ClimateUnit => ClimateSmall,
        _ => null,
    };

    private static int Es(int k) => Estate.Tile(k);

    // ---------------- Schiene ----------------

    /// <summary>
    /// Ein Block Schiene längs X: zwei geteerte Schwellen, die Schiene mit Fuß, Steg und Kopf, Klemmplatten und auf jeder Seite eine
    /// Kupferleiste auf Isolatoren für den Strom. Am freien Ende steht ein Prellbock.
    /// </summary>
    private static List<ModelBox> RailPiece(bool near, bool far)
    {
        int steel = Es(Estate.TileSteel), rail = Es(Estate.TileRail);
        var l = new List<ModelBox>
        {
            new(0, 1, 6, 16, 1.5f, 10, rail),
            new(0, 1.5f, 7.3f, 16, 2.3f, 8.7f, rail),
            new(0, 2.3f, 6.7f, 16, 3, 9.3f, rail, TopTile: steel),
        };
        foreach (float x in (float[])[4, 12])
        {
            l.Add(new(x - 1.7f, 0, 2.4f, x + 1.7f, 1, 13.6f, Es(Estate.TileSleeper)));
            foreach (float s in (float[])[-1, 1])
            {
                l.Add(new(x - 0.8f, 1, 8 + s * 2.4f - 0.6f, x + 0.8f, 1.8f, 8 + s * 2.4f + 0.6f, steel));       // Klemmplatte
                l.Add(new(x - 0.35f, 1.8f, 8 + s * 2.4f - 0.35f, x + 0.35f, 2.2f, 8 + s * 2.4f + 0.35f, Es(Estate.TileDark))); // Schraube
                l.Add(new(x - 0.6f, 1, 8 + s * 4.3f - 0.6f, x + 0.6f, 1.8f, 8 + s * 4.3f + 0.6f, StEnamel));    // Isolator
            }
        }
        foreach (float s in (float[])[-1, 1]) l.Add(new(0, 1.8f, 8 + s * 4.3f - 0.35f, 16, 2.4f, 8 + s * 4.3f + 0.35f, Es(Estate.TileContact)));
        foreach (bool end in (bool[])[false, true])
        {
            if (!(end ? far : near)) continue;
            float X(float x) => end ? x : 16 - x;
            void Add(float x0, float y0, float z0, float x1, float y1, float z1, int tile) =>
                l.Add(new(System.Math.Min(X(x0), X(x1)), y0, z0, System.Math.Max(X(x0), X(x1)), y1, z1, tile));
            Add(14, 1, 5, 15.4f, 7, 6.4f, steel);
            Add(14, 1, 9.6f, 15.4f, 7, 11, steel);
            Add(13.8f, 4.6f, 4.2f, 15.8f, 7.4f, 11.8f, Es(Estate.TileHazard));
            Add(13.1f, 5.1f, 6.6f, 13.8f, 6.9f, 9.4f, Es(Estate.TileDark));
            // Strebe nach hinten zur Schiene
            float sx = X(15.4f), turn = end ? 1 : -1;
            l.Add(new(sx - 0.4f, 1, 7.4f, sx + 0.4f, 5, 8.6f, steel, RotZ: -turn * 20, Ox: sx, Oy: 4.6f, Oz: 8));
        }
        return l;
    }

    /// <summary>Als Gegenstand liegt das Stück höher, sonst verschwände es in der Hand.</summary>
    private static IReadOnlyList<ModelBox> RailSmall => field ??= Separate([.. RailPiece(false, false).Select(b => b with { Y0 = b.Y0 + 6.5f, Y1 = b.Y1 + 6.5f })]);

    /// <summary>Anzeige: helle Emailleplatte mit Strichen am oberen Rand und einem roten Zeiger (<paramref name="at"/> 0 links bis 1 rechts).</summary>
    private static void ScalePlate(List<ModelBox> l, float x0, float y0, float x1, float y1, float z, float at)
    {
        float w = x1 - x0, h = y1 - y0;
        l.Add(new(x0, y0, z, x1, y1, z + 0.08f, Es(Estate.TileScale)));
        for (int i = 0; i <= 6; i++)
        {
            float x = x0 + w * (0.08f + 0.14f * i);
            l.Add(new(x - 0.09f, y1 - h * (i % 3 == 0 ? 0.5f : 0.3f), z + 0.08f, x + 0.09f, y1 - h * 0.08f, z + 0.17f, Es(Estate.TileDark)));
        }
        float n = x0 + w * (0.08f + 0.84f * at);
        l.Add(new(n - 0.13f, y0 + h * 0.06f, z + 0.17f, n + 0.13f, y1 - h * 0.14f, z + 0.26f, BlockRegistry.TileStove0 + 15));
    }

    // ---------------- Schaltkasten ----------------

    /// <summary>
    /// Schaltkasten auf der Seite, die vom Feld weg zeigt: Blechschrank auf Füßen unter einem Regendach, vorn eine Tür mit Scharnieren,
    /// Drehgriff, Anzeige und Lämpchen, unten Lüftungsschlitze, hinten zwei Kupferbügel hinüber zu den Leisten der Schiene.
    /// </summary>
    private static List<ModelBox> GantryCabinet(bool on)
    {
        int body = Es(Estate.TileCabinet), door = Es(Estate.TileCabinetDoor), steel = Es(Estate.TileSteel), dark = Es(Estate.TileDark);
        var l = new List<ModelBox>
        {
            new(2.6f, 0, 12.2f, 4.2f, 1.6f, 15, steel), new(11.8f, 0, 12.2f, 13.4f, 1.6f, 15, steel),
            new(2.2f, 1.6f, 11.9f, 13.8f, 14.6f, 14.9f, body),
            new(2.6f, 14.6f, 12.1f, 13.4f, 15, 15, dark),
            new(1.6f, 15, 11.5f, 14.4f, 15.7f, 16, body), new(2, 15.7f, 11.9f, 14, 16, 15.6f, door),
            // Tür: Dichtung, Blatt, aufgesetztes Feld
            new(2.8f, 2.4f, 14.9f, 13.2f, 14, 15.1f, dark),
            new(3, 2.6f, 15.1f, 13, 13.8f, 15.5f, door),
            new(4, 3.4f, 15.5f, 12, 6, 15.65f, Es(Estate.TileLouver)),
            // Anzeige: Rahmen, Skala, roter Zeiger (an: rechts)
            new(3.8f, 9.8f, 15.5f, 8.6f, 13, 15.7f, steel),
            // Lämpchen
            new(9.9f, 10.9f, 15.5f, 12.1f, 13.1f, 15.7f, steel),
            new(10.3f, 11.3f, 15.7f, 11.7f, 12.7f, 16, Es(on ? Estate.TileLampOn : Estate.TileLampOff)),
            // Drehgriff
            new(10.6f, 7.4f, 15.5f, 11.8f, 8.6f, 15.75f, steel), new(10.95f, 6.9f, 15.75f, 11.45f, 9.1f, 16, dark),
        };
        ScalePlate(l, 4.1f, 10.1f, 8.3f, 12.7f, 15.7f, on ? 0.75f : 0.06f);
        foreach (float y in (float[])[3.6f, 11.4f]) l.Add(new(2.5f, y, 14.7f, 3.2f, y + 1.6f, 15.7f, steel)); // Scharniere
        foreach (float x in (float[])[4.4f, 11.6f]) l.Add(new(x - 0.5f, 2.4f, 11.6f, x + 0.5f, 13.8f, 11.9f, steel)); // Rippen zum Feld hin
        foreach (float x in (float[])[7, 9])
        {
            l.Add(new(x - 0.35f, 1.9f, 11.4f, x + 0.35f, 4.4f, 11.95f, Es(Estate.TileContact)));
            l.Add(new(x - 0.6f, 4, 11.5f, x + 0.6f, 5.2f, 11.95f, StEnamel));
        }
        return l;
    }

    // ---------------- Portal ----------------

    /// <summary>Unterkante und Oberkante des Querträgers, Oberkante seiner Laufschienen, und wie weit der Arm vom gehobenen Stand hinunterreicht (Pixel).</summary>
    private const float GantryBeamY0 = 45, GantryBeamY1 = 52, GantryTrackY = 52.6f;
    public const float GantryArmTravel = 29;

    /// <summary>Räder: Halbmesser der Lauffläche, Abstand von der Mitte des Fahrwerks und Höhe ihrer Achse (Pixel).</summary>
    public const float GantryWheelRadius = 2.2f, GantryWheelX = 2.6f, GantryWheelY = 3 + GantryWheelRadius;

    /// <summary>Gelenke der beiden Greiferbacken am gehobenen Arm (Pixel) und so weit gehen sie auf (Grad).</summary>
    public const float GantryJawX = 1.5f, GantryJawY = 38.6f, GantryJawOpen = 34;

    /// <summary>
    /// Das Portal ohne Katze und Räder: zwei Fahrwerke auf den Schienen, darauf je zwei Stützen mit Kreuzverband, oben zwei Gitterträger mit
    /// den Laufschienen der Katze. Am Fahrwerk der eigenen Schiene sitzen Motor, Steuerkasten und Kabel; auf beiden Seiten eine Leuchte.
    /// </summary>
    public static IReadOnlyList<ModelBox> GantryBridge(int width, bool on)
    {
        int paint = Es(Estate.TilePaint), cap = Es(Estate.TilePaintEnd), steel = Es(Estate.TileSteel), dark = Es(Estate.TileDark), hazard = Es(Estate.TileHazard);
        var l = new List<ModelBox>();
        float other = -16 * (width + 1);
        foreach (float side in (float[])[1, -1]) // +1 die eigene Schiene, −1 die gegenüber; positive z zeigen vom Feld weg
        {
            float c = side > 0 ? 0 : other;
            void Add(float x0, float y0, float z0, float x1, float y1, float z1, int tile, int end = -1) =>
                l.Add(new(x0, y0, c + System.Math.Min(side * z0, side * z1), x1, y1, c + System.Math.Max(side * z0, side * z1), tile, end));
            // Fahrwerk: zwei Wangen, Deckel, Bürsten vor den Rädern, Achsstummel, Stirn in Warnfarben
            foreach (float z in (float[])[-2.1f, 1.5f]) Add(-4.5f, 5.6f, z, 4.5f, 8.6f, z + 0.6f, steel);
            Add(-4.7f, 8.4f, -2.7f, 4.7f, 9.4f, 2.7f, paint);
            foreach (float x in (float[])[-GantryWheelX, GantryWheelX]) SteamRound(l, 2, c - 2.4f, c + 2.4f, x, GantryWheelY, 0.7f, dark);
            foreach (float s in (float[])[-1, 1])
            {
                l.Add(new(System.Math.Min(s * 4.5f, s * 5), 5, c - 2.3f, System.Math.Max(s * 4.5f, s * 5), 8.4f, c + 2.3f, hazard));
                l.Add(new(s * 4.75f - 0.25f, 3.1f, c - 1.4f, s * 4.75f + 0.25f, 5, c + 1.4f, dark));
                // Stützen mit Fußplatte und Kopfplatte
                l.Add(new(s * 4.1f - 1.2f, 9.4f, c - 1.5f, s * 4.1f + 1.2f, 44, c + 1.5f, paint, cap));
                l.Add(new(s * 4.1f - 1.6f, 9.4f, c - 2.2f, s * 4.1f + 1.6f, 10.2f, c + 2.2f, steel));
                // Knieblech zum Querträger, zum Feld hin
                float k = c - side * 1.4f;
                l.Add(new(s * 4.1f - 0.55f, 32.4f, k - 0.7f, s * 4.1f + 0.55f, 45.4f, k + 0.7f, paint, cap, RotX: -side * 38, Oy: 32.4f, Oz: k));
            }
            // Kreuzverband zwischen den Stützen
            for (int bay = 0; bay < 3; bay++)
            {
                float y0 = 11.5f + bay * 10.6f, mid = y0 + 5.3f;
                foreach (float s in (float[])[-1, 1])
                    l.Add(new(-0.4f, mid - 5.7f, c + s * 0.35f - 0.3f, 0.4f, mid + 5.7f, c + s * 0.35f + 0.3f, steel, RotZ: s * 28, Oy: mid, Oz: c));
                Add(-3, y0 + 10.2f, -0.8f, 3, y0 + 11.2f, 0.8f, paint);
            }
            Add(-6, 43.6f, -2.8f, 6, 45, 2.8f, paint);
            // Stirn der Gitterträger mit Warnstreifen, darauf die Leuchte
            Add(-6.2f, 44.6f, 3, 6.2f, 52.6f, 3.7f, hazard);
            Add(-1.4f, 52.6f, 1.6f, 1.4f, 53.4f, 4, steel);
            SteamRound(l, 1, 53.4f, 55.6f, 0, c + side * 2.8f, 1, Es(on ? Estate.TileLampOn : Estate.TileLampOff));
            SteamRound(l, 1, 55.6f, 56.1f, 0, c + side * 2.8f, 1.25f, steel);
            // Stromabnehmer: Federarm zur Kupferleiste an der Außenseite
            Add(-0.9f, 4.4f, 2.1f, 0.9f, 7.4f, 2.9f, dark);
            Add(-1.3f, 2.4f, 3.7f, 1.3f, 2.9f, 4.7f, Es(Estate.TileContact));
            l.Add(new(-0.35f, 2.8f, c + side * 4.2f - 0.3f, 0.35f, 6.6f, c + side * 4.2f + 0.3f, steel, RotX: -side * 24, Oy: 2.8f, Oz: c + side * 4.2f));
        }
        // Motor zwischen den Stützen der eigenen Schiene, mit Kühlrippen und Kupferwicklung, daran die Kette zum Rad
        SteamRound(l, 0, -2.4f, 2.4f, 12.4f, 0, 2, Electrics.TileCoil);
        foreach (float x in (float[])[-2.8f, -0.6f, 1.6f]) SteamRound(l, 0, x, x + 1.2f, 12.4f, 0, 2.4f, steel);
        l.Add(new(-2.8f, 9.4f, -1.9f, 2.8f, 10.4f, 1.9f, dark));
        // Steuerkasten außen an den Stützen
        l.Add(new(-5, 21, 1.5f, 5, 32, 5.6f, Es(Estate.TileCabinet)));
        l.Add(new(-5.5f, 32, 1.3f, 5.5f, 32.8f, 6.4f, Es(Estate.TileCabinetDoor)));
        l.Add(new(-4.3f, 21.7f, 5.6f, 4.3f, 31.3f, 5.95f, Es(Estate.TileCabinetDoor)));
        l.Add(new(-3.4f, 27.4f, 5.95f, 3.4f, 30.6f, 6.05f, steel));
        ScalePlate(l, -3, 27.8f, 3, 30.2f, 6.05f, on ? 0.7f : 0.05f);
        // darunter zwei Lämpchen, der rote Notschalter auf gelbem Grund und der Türgriff an der Seite
        foreach (float x in (float[])[-3, -1.3f]) l.Add(new(x, 25.2f, 5.95f, x + 1, 26.2f, 6.25f, Es(!on ? Estate.TileLampOff : x < -2 ? Estate.TileLampOn : Estate.TileLampHeat)));
        l.Add(new(0.9f, 24.4f, 5.95f, 3.1f, 26.6f, 6.1f, paint));
        DiscZ(l, 2, 25.5f, 0.75f, 6, 6.75f, BlockRegistry.TileStove0 + 15);
        l.Add(new(3.6f, 22.6f, 5.9f, 4, 24, 6.5f, dark));
        for (int i = 0; i < 3; i++) l.Add(new(-3.2f, 22.3f + i * 0.7f, 5.95f, 0, 22.6f + i * 0.7f, 6.15f, dark));
        // Kabel: vom Fahrwerk in den Kasten, daraus hinauf in die Rinne am Träger
        l.Add(new(-0.4f, 9.4f, 1.9f, 0.4f, 21, 2.7f, dark));
        l.Add(new(5, 24, 2.6f, 5.8f, 47.4f, 3.4f, dark));
        // Zwei Gitterträger: Gurte, Stäbe, Schrägen, obenauf die Laufschienen; rechts die Kabelrinne
        float from = other - 3, to = 3, length = to - from;
        int bays = (int)System.Math.Round(length / 8);
        float step = length / bays, slope = System.MathF.Atan2(4.8f, step) * 180 / System.MathF.PI, brace = System.MathF.Sqrt(step * step + 4.8f * 4.8f) / 2 - 0.3f;
        foreach (float s in (float[])[-1, 1])
        {
            float x = s * 5;
            l.Add(new(x - 0.9f, GantryBeamY0, from, x + 0.9f, GantryBeamY0 + 1.2f, to, paint, cap));
            l.Add(new(x - 0.9f, GantryBeamY1 - 1.2f, from, x + 0.9f, GantryBeamY1, to, paint, cap));
            l.Add(new(x - 0.4f, GantryBeamY1, from + 1, x + 0.4f, GantryTrackY, to - 1, Es(Estate.TileRail)));
            for (int i = 0; i < bays; i++)
            {
                float z = from + i * step, m = z + step / 2, up = (i & 1) == 0 ? -1 : 1;
                if (i > 0) l.Add(new(x - 0.5f, GantryBeamY0 + 1.2f, z - 0.5f, x + 0.5f, GantryBeamY1 - 1.2f, z + 0.5f, paint));
                l.Add(new(x - 0.3f, GantryBeamY0 + 3.2f, m - brace, x + 0.3f, GantryBeamY0 + 3.8f, m + brace, steel, RotX: up * slope, Oy: GantryBeamY0 + 3.5f, Oz: m));
            }
        }
        l.Add(new(6, 46.4f, from + 2, 7, 47.6f, to - 0.4f, dark));
        for (float z = from + 6; z < to - 4; z += 16) l.Add(new(5.9f, 46.2f, z, 7.2f, 47.8f, z + 0.8f, steel));
        return Separate(l);
    }

    /// <summary>Laufrad um seine Achse (Z): Scheibe mit Spurkranz, Nabe und vier Schrauben, damit man es rollen sieht.</summary>
    public static IReadOnlyList<ModelBox> GantryWheel => field ??= Separate(BuildGantryWheel());

    private static ModelBox[] BuildGantryWheel()
    {
        var l = new List<ModelBox>();
        int tread = Es(Estate.TileTread), steel = Es(Estate.TileSteel);
        DiscZ(l, 0, 0, GantryWheelRadius, -1, 1, tread);
        DiscZ(l, 0, 0, 1.5f, -1.25f, 1.25f, steel);
        for (int k = 0; k < 4; k++) l.Add(new(-0.3f, 0.7f, -1.45f, 0.3f, 1.3f, 1.45f, Es(Estate.TileDark), RotZ: k * 90));
        return [.. l];
    }

    /// <summary>
    /// Katze über einem Feld (Mitte bei z = 0): Wagen auf vier Rollen, in der Mitte die Führung des Arms, vorn die Seiltrommel mit ihrem Motor,
    /// hinten die Erntekiste.
    /// </summary>
    public static IReadOnlyList<ModelBox> GantryTrolley => field ??= Separate(BuildGantryTrolley());

    private static ModelBox[] BuildGantryTrolley()
    {
        int paint = Es(Estate.TilePaint), steel = Es(Estate.TileSteel), dark = Es(Estate.TileDark), crate = Es(Estate.TileCrate), cab = Es(Estate.TileCabinet);
        var l = new List<ModelBox>();
        foreach (float x in (float[])[-5, 5])
        {
            foreach (float z in (float[])[-4.6f, 4.6f]) SteamRound(l, 0, x - 0.8f, x + 0.8f, GantryTrackY + 0.9f, z, 0.9f, Es(Estate.TileTread));
            l.Add(new(x - 1.2f, 53.6f, -6.4f, x + 1.2f, 55, 6.4f, paint, Es(Estate.TilePaintEnd)));
        }
        foreach (float z in (float[])[-6.4f, -3.6f, 2.4f, 5.2f]) l.Add(new(-3.8f, 53.8f, z, 3.8f, 54.8f, z + 1.2f, paint));
        // Führung des Arms: vier Winkel und zwei Kragen, dazwischen sieht man das Rohr
        foreach (float x in (float[])[-1, 1])
            foreach (float z in (float[])[-1, 1])
                l.Add(new(System.Math.Min(x * 2.3f, x * 3), 41, System.Math.Min(z * 2.3f, z * 3), System.Math.Max(x * 2.3f, x * 3), 58.4f, System.Math.Max(z * 2.3f, z * 3), steel));
        foreach (float y in (float[])[41, 48.6f, 57.4f])
        {
            foreach (float s in (float[])[-1, 1])
            {
                l.Add(new(-3.3f, y, System.Math.Min(s * 2.2f, s * 3.3f), 3.3f, y + 1.2f, System.Math.Max(s * 2.2f, s * 3.3f), paint));
                l.Add(new(System.Math.Min(s * 2.2f, s * 3.3f), y, -2.2f, System.Math.Max(s * 2.2f, s * 3.3f), y + 1.2f, 2.2f, paint));
            }
        }
        // Seiltrommel, Lagerböcke, Motor
        SteamRound(l, 0, -2.6f, 2.6f, 57, 4.9f, 1.5f, dark);
        foreach (float x in (float[])[-3.2f, 2.6f]) l.Add(new(x, 55, 3.9f, x + 0.6f, 58.6f, 5.9f, steel));
        l.Add(new(3.2f, 55, 3.6f, 6.4f, 58.4f, 6.2f, cab));
        l.Add(new(3.6f, 58.4f, 4, 6, 58.8f, 5.8f, dark));
        l.Add(new(-0.2f, 56.6f, 2.4f, 0.2f, 58.2f, 4, steel, RotX: -20, Oy: 57, Oz: 4));
        // Erntekiste: Boden, vier Wände, Eckleisten, ein wenig Korn darin
        l.Add(new(-4.4f, 55, -6.6f, 4.4f, 55.5f, -3.4f, crate));
        l.Add(new(-4.4f, 55.5f, -6.6f, 4.4f, 59.6f, -6.1f, crate));
        l.Add(new(-4.4f, 55.5f, -3.9f, 4.4f, 59.6f, -3.4f, crate));
        foreach (float s in (float[])[-1, 1]) l.Add(new(System.Math.Min(s * 3.9f, s * 4.4f), 55.5f, -6.1f, System.Math.Max(s * 3.9f, s * 4.4f), 59.6f, -3.9f, crate));
        l.Add(new(-3.9f, 55.5f, -6.1f, 3.9f, 58.4f, -3.9f, BlockRegistry.TileStrawMat));
        return [.. l];
    }

    /// <summary>Die zwei Rohre des Arms in gehobenem Stand; das äußere geht den halben Weg, am inneren hängt der Kopf des Greifers.</summary>
    public static IReadOnlyList<ModelBox> GantryArmOuter => field ??= Separate(
    [
        new(-2.1f, 40.6f, -2.1f, 2.1f, 57.4f, 2.1f, Es(Estate.TileSteel)), new(-2.35f, 40.4f, -2.35f, 2.35f, 41.6f, 2.35f, Es(Estate.TileDark)),
    ]);

    public static IReadOnlyList<ModelBox> GantryArmInner => field ??= Separate(BuildGantryArm());

    private static ModelBox[] BuildGantryArm()
    {
        int steel = Es(Estate.TileSteel), claw = Es(Estate.TileClaw), dark = Es(Estate.TileDark);
        var l = new List<ModelBox>
        {
            new(-1.4f, 40, -1.4f, 1.4f, 57, 1.4f, Es(Estate.TileRail)),
            new(-2.4f, 38.8f, -2.4f, 2.4f, 40.2f, 2.4f, claw),
            new(-1.8f, 38, -2.7f, 1.8f, 38.9f, 2.7f, steel),
        };
        foreach (float s in (float[])[-1, 1])
        {
            SteamRound(l, 2, -3.1f, 3.1f, s * GantryJawX, GantryJawY, 0.55f, dark);          // Bolzen der Backen
            l.Add(new(s * 2.9f - 0.4f, 39, -0.5f, s * 2.9f + 0.4f, 42.4f, 0.5f, steel));   // Stellzylinder
        }
        return [.. l];
    }

    /// <summary>Eine Greiferbacke um ihr Gelenk (<paramref name="side"/> ±1): drei Zinken, die sich unten treffen, mit einem Steg verbunden.</summary>
    public static IReadOnlyList<ModelBox> GantryJaw(int side)
    {
        int claw = Es(Estate.TileClaw), steel = Es(Estate.TileSteel);
        var l = new List<ModelBox>();
        foreach (float z in (float[])[-2.3f, 0, 2.3f])
        {
            // oben nach außen, unten nach innen gebogen
            l.Add(new(-0.45f, -3.4f, z - 0.4f, 0.45f, 0.3f, z + 0.4f, claw, RotZ: side * 38));
            float kx = side * 2.05f, ky = -2.6f;
            l.Add(new(kx - 0.4f, ky - 3.7f, z - 0.35f, kx + 0.4f, ky + 0.4f, z + 0.35f, claw, RotZ: -side * 42, Ox: kx, Oy: ky));
        }
        l.Add(new(side * 2 - 0.5f, -3, -2.9f, side * 2 + 0.5f, -2.1f, 2.9f, steel));
        return Separate(l);
    }

    /// <summary>Symbol und Form in der Hand: das ganze Portal im Kleinen über zwei Reihen Schiene.</summary>
    private static IReadOnlyList<ModelBox> GantrySmall => field ??= Separate(BuildGantrySmall());

    private static ModelBox[] BuildGantrySmall()
    {
        int paint = Es(Estate.TilePaint), steel = Es(Estate.TileSteel), dark = Es(Estate.TileDark), hazard = Es(Estate.TileHazard);
        var l = new List<ModelBox>();
        foreach (float x in (float[])[2.2f, 13.8f])
        {
            l.Add(new(x - 0.6f, 0, 2.5f, x + 0.6f, 0.9f, 13.5f, Es(Estate.TileRail)));
            foreach (float z in (float[])[6, 10]) SteamRound(l, 0, x - 0.6f, x + 0.6f, 1.9f, z, 1, dark);
            l.Add(new(x - 1, 2, 4.4f, x + 1, 3.4f, 11.6f, hazard));
            foreach (float z in (float[])[5.6f, 10.4f]) l.Add(new(x - 0.8f, 3.4f, z - 0.8f, x + 0.8f, 12.4f, z + 0.8f, paint));
            foreach (float s in (float[])[-1, 1]) l.Add(new(x - 0.25f, 4.6f, 7.7f, x + 0.25f, 11.4f, 8.3f, steel, RotX: s * 34, Oy: 8, Oz: 8));
        }
        foreach (float z in (float[])[5.6f, 10.4f]) l.Add(new(0.8f, 12.4f, z - 0.9f, 15.2f, 14, z + 0.9f, paint));
        l.Add(new(5.6f, 13.6f, 4.8f, 10.4f, 15.2f, 11.2f, Es(Estate.TileCabinet)));
        l.Add(new(6.9f, 7, 6.9f, 9.1f, 15.8f, 9.1f, steel));
        l.Add(new(6.4f, 6.2f, 6.4f, 9.6f, 7.2f, 9.6f, Es(Estate.TileClaw)));
        foreach (float s in (float[])[-1, 1])
        {
            l.Add(new(7.6f, 3.9f, 6.9f, 8.4f, 6.6f, 9.1f, Es(Estate.TileClaw), RotZ: s * 34, Ox: 8 + s * 0.8f, Oy: 6.4f, Oz: 8));
            l.Add(new(8 + s * 2.2f - 0.35f, 2.2f, 6.9f, 8 + s * 2.2f + 0.35f, 4.6f, 9.1f, Es(Estate.TileClaw), RotZ: -s * 24, Ox: 8 + s * 2.2f, Oy: 4.4f, Oz: 8));
        }
        l.Add(new(12.8f, 5.4f, 11.2f, 15, 10, 13, Es(Estate.TileCabinet)));
        l.Add(new(13.3f, 8.2f, 13, 14.1f, 9, 13.3f, Es(Estate.TileLampOn)));
        return [.. l];
    }

    // ---------------- Klimagerät ----------------

    /// <summary>Lüfterrad: Mitte in Pixeln (für die Richtung Norden, ab der Ecke des Blocks) und Halbmesser der Flügel.</summary>
    public static (float X, float Y, float Z, float Radius) ClimateFanAt(ushort id) => Estate.Standing(id) ? (8, 6.95f, 10, 4.2f) : (5.9f, 8, 6, 3.7f);

    /// <summary>Lüfterrad um seine Achse (Z): Nabe mit Kappe und fünf angestellte Flügel.</summary>
    public static IReadOnlyList<ModelBox> ClimateFan(ushort id)
    {
        float r = ClimateFanAt(id).Radius;
        int blade = Es(Estate.TileBlade), steel = Es(Estate.TileSteel);
        var l = new List<ModelBox>();
        for (int k = 0; k < 5; k++)
        {
            l.Add(new(-0.75f, 0.7f, -0.12f, 0.75f, r * 0.62f, 0.12f, blade, RotY: 28, RotZ: k * 72));
            l.Add(new(-1.15f, r * 0.55f, -0.12f, 1.15f, r, 0.12f, blade, RotY: 22, RotZ: k * 72));
        }
        DiscZ(l, 0, 0, 1.05f, -0.45f, 0.45f, steel);
        l.Add(new(-0.4f, -0.4f, 0.4f, 0.4f, 0.4f, 0.6f, Es(Estate.TileDark)));
        return Separate(l);
    }

    /// <summary>
    /// Gehäuse ohne Lüfterrad. An der Wand ein flacher Kasten mit dem Lüfter links und schrägen Ausblaslamellen rechts, am Boden eine Truhe auf
    /// Gummifüßen mit großem Lüfter. Beide mit Skala, Zeiger und einem Lämpchen: blau beim Kühlen, orange beim Heizen, sonst dunkel.
    /// </summary>
    private static List<ModelBox> ClimateCase(ushort id)
    {
        bool on = Modern.IsOn(id), heats = Estate.Heats(id), standing = Estate.Standing(id);
        int casing = Es(Estate.TileCasing), back = Es(Estate.TileCasingSide), steel = Es(Estate.TileSteel), dark = Es(Estate.TileDark);
        int lamp = Es(!on ? Estate.TileLampIdle : heats ? Estate.TileLampHeat : Estate.TileLampCool);
        var (fx, fy, _, r) = ClimateFanAt(id);
        var l = new List<ModelBox>();
        float front;
        if (standing)
        {
            front = 9;
            foreach (float x in (float[])[1.6f, 12.6f])
                foreach (float z in (float[])[2.6f, 7.6f]) l.Add(new(x, 0, z, x + 1.8f, 1, z + 1.8f, dark));
            l.Add(new(1.2f, 1, 2.3f, 14.8f, 2, 9.4f, back));
            l.Add(new(1.4f, 2, 2.6f, 14.6f, 14.2f, front, casing));
            foreach (float x in (float[])[1.1f, 14]) foreach (float z in (float[])[2.4f, 8.3f]) l.Add(new(x, 2, z, x + 0.9f, 14.2f, z + 0.9f, back)); // Eckleisten
            l.Add(new(1, 14.2f, 2.2f, 15, 15, 9.6f, casing));
            // Deckel mit Ausblasgitter und zwei Griffen
            l.Add(new(3, 15, 3.4f, 13, 15.2f, 8.2f, dark));
            for (int i = 0; i < 6; i++) l.Add(new(3.1f + i * 1.8f, 15, 3.4f, 3.6f + i * 1.8f, 15.6f, 8.2f, steel));
            foreach (float x in (float[])[1.6f, 13.8f]) l.Add(new(x, 15, 4.4f, x + 0.6f, 15.9f, 7.2f, dark));
            // Seiten: Lüftungsschlitze; Rückseite: Anschluss mit Kupferrohr und Kabel
            foreach (float x in (float[])[1.15f, 14.6f]) l.Add(new(x, 4, 3.8f, x + 0.25f, 11, 7.8f, Es(Estate.TileLouver)));
            l.Add(new(4, 2.6f, 2, 9, 6.6f, 2.6f, back));
            foreach (float x in (float[])[4.8f, 6.4f]) SteamRound(l, 1, 2, 9, x, 2.3f, 0.35f, BlockRegistry.TileWaterPipe);
            l.Add(new(10.6f, 1.6f, 2, 11.4f, 5, 2.6f, dark));
            // Bedienleiste über dem Lüfter
            l.Add(new(2.4f, 12.3f, front, 13.6f, 14, front + 0.4f, steel));
            ScalePlate(l, 3, 12.6f, 9, 13.8f, front + 0.4f, !on ? 0.5f : heats ? 0.8f : 0.12f);
            l.Add(new(11.6f, 12.6f, front + 0.4f, 13, 13.8f, front + 0.9f, lamp));
        }
        else
        {
            front = 5.2f;
            l.Add(new(1.6f, 3.6f, 0, 14.4f, 12.4f, 0.8f, back));
            l.Add(new(1, 3.5f, 0.8f, 15, 12.5f, front, casing));
            l.Add(new(1.5f, 3, 1.2f, 14.5f, 13, front - 0.4f, casing));
            foreach (float x in (float[])[0.8f, 14.6f]) l.Add(new(x, 5, 1.6f, x + 0.6f, 11, 4.4f, Es(Estate.TileLouver)));
            foreach (float x in (float[])[1.5f, 14]) foreach (float y in (float[])[3.9f, 11.6f]) l.Add(new(x, y, front, x + 0.5f, y + 0.5f, front + 0.2f, dark)); // Schrauben
            // Ausblas rechts: Schacht mit vier schrägen Lamellen
            l.Add(new(10.4f, 3.9f, front, 14, 9.6f, front + 0.1f, dark));
            foreach (float x in (float[])[10.2f, 13.8f]) l.Add(new(x, 3.7f, front, x + 0.4f, 9.8f, front + 1, steel));
            for (int i = 0; i < 4; i++) l.Add(new(10.6f, 4.6f + i * 1.4f, front + 0.1f, 13.8f, 4.85f + i * 1.4f, front + 1.1f, casing, RotX: 32, Oy: 4.7f + i * 1.4f, Oz: front + 0.6f));
            // Skala, Zeiger, Lämpchen
            l.Add(new(10.2f, 10.2f, front, 14.2f, 11.9f, front + 0.3f, steel));
            ScalePlate(l, 10.4f, 10.4f, 12.7f, 11.7f, front + 0.3f, !on ? 0.5f : heats ? 0.8f : 0.12f);
            l.Add(new(12.9f, 10.5f, front + 0.3f, 14, 11.6f, front + 0.7f, lamp));
            // Anschlüsse unten: zwei Kupferrohre und das Kabel
            foreach (float x in (float[])[11.2f, 12.6f]) l.Add(new(x, 2.4f, 1.8f, x + 0.7f, 3.2f, 2.5f, BlockRegistry.TileWaterPipe));
            l.Add(new(3.4f, 2.4f, 1.8f, 4.2f, 3.2f, 2.6f, dark));
        }
        // Lüfteröffnung: dunkler Grund, Ring, davor ein Gitter aus sechs Speichen, einem Reif und einer Kappe
        float depth = standing ? 1.6f : 1.5f;
        DiscZ(l, fx, fy, r + 0.1f, front - 0.4f, front + 0.34f, dark);
        EstateRing(l, fx, fy, r + 0.75f, 0.75f, front - 0.1f, front + depth, back);
        EstateRing(l, fx, fy, r * 0.55f, 0.28f, front + depth - 0.25f, front + depth, steel);
        for (int k = 0; k < 6; k++) l.Add(new(fx - 0.16f, fy + 0.6f, front + depth - 0.4f, fx + 0.16f, fy + r + 0.2f, front + depth + 0.12f, steel, RotZ: k * 60, Ox: fx, Oy: fy));
        l.Add(new(fx - 0.7f, fy - 0.7f, front + depth - 0.5f, fx + 0.7f, fy + 0.7f, front + depth + 0.34f, steel));
        l.Add(new(fx - 0.7f, fy - 0.7f, front + depth - 0.6f, fx + 0.7f, fy + 0.7f, front + depth + 0.24f, steel, RotZ: 45, Ox: fx, Oy: fy));
        return l;
    }

    /// <summary>Achteckiger Reif um die Z-Achse durch (<paramref name="cx"/> | <paramref name="cy"/>), außen <paramref name="r"/>, Wandstärke <paramref name="w"/>.</summary>
    private static void EstateRing(List<ModelBox> l, float cx, float cy, float r, float w, float z0, float z1, int tile)
    {
        float h = r * 0.4142f;
        for (int k = 0; k < 8; k++) l.Add(new(cx - h, cy + r - w, z0, cx + h, cy + r, z1, tile, RotZ: k * 45, Ox: cx, Oy: cy));
    }

    /// <summary>Symbol und Form in der Hand: das Wandgerät mitsamt Lüfterrad, etwas nach vorn gerückt.</summary>
    private static IReadOnlyList<ModelBox> ClimateSmall => field ??= Separate(
    [
        .. new[] { ClimateCase(BlockIds.ClimateUnit), [.. ClimateFan(BlockIds.ClimateUnit).Select(b =>
        {
            var (x, y, z, _) = ClimateFanAt(BlockIds.ClimateUnit);
            return b with { X0 = b.X0 + x, X1 = b.X1 + x, Y0 = b.Y0 + y, Y1 = b.Y1 + y, Z0 = b.Z0 + z, Z1 = b.Z1 + z, Ox = b.Ox + x, Oy = b.Oy + y, Oz = b.Oz + z };
        })] }.SelectMany(p => p).Select(b => b with { Z0 = b.Z0 + 4.5f, Z1 = b.Z1 + 4.5f, Oz = b.Oz + 4.5f }),
    ]);
}
