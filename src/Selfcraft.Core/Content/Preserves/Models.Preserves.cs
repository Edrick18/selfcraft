using System.Collections.Concurrent;
using System.Numerics;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using T = Selfcraft.Core.Content.PreserveTiles;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Formen des Pakets Preserves. Ein Glas oder eine Dose sieht nach ihrem Inhalt aus: vier Lagen in der Farbe der Zutaten, klar, trüb oder verdorben, mit Etikett. Was gleich
/// aussieht, teilt sich ein Netz (<see cref="PreserveMesh"/>). Gebaut wird aufrecht um die Blockmitte, die Vorderseite nach +Z; Glas Halbmesser 3, Dose 3.
/// </summary>
public static partial class Models
{
    private static int Pv(int k) => T.Tile(k);

    private const int PvEnds = 1 | 2, PvNoTop = 1, PvNoFoot = 2, PvOnlyX = 4 | 8;

    /// <summary>Achteckiges Rohr: vier Platten, von denen nur die Stirnseiten gezeichnet werden. <paramref name="caps"/>: 1 oben, 2 unten geschlossen.</summary>
    private static void PvTube(List<ModelBox> l, float y0, float y1, float r, int tile, int caps = 3, int top = -1, float cx = 8, float cz = 8, float zoom = 2, float dv = 0)
    {
        float s = 0.4142f * r + 0.01f;
        for (int i = 0; i < 4; i++)
            l.Add(new(cx - r, y0, cz - s, cx + r, y1, cz + s, tile, Hide: PvOnlyX | PvEnds, RotY: i * 45, Ox: cx, Oy: y0, Oz: cz, Zoom: zoom, Du: i * 0.31f, Dv: dv));
        if (caps != 0) PvOctagon(l, y0, y1, r, top >= 0 ? top : tile, caps, cx, cz, zoom);
    }

    /// <summary>Achteck in einer Ebene aus drei Stücken, die sich nicht überlappen (oben, unten oder beides); so flimmert auch Durchsichtiges nicht.</summary>
    private static void PvOctagon(List<ModelBox> l, float y0, float y1, float r, int tile, int caps = 1, float cx = 8, float cz = 8, float zoom = 1)
    {
        float s = 0.4142f * r, mid = (r + s) / 2;
        int hide = PvOnlyX | 16 | 32 | (~caps & 3);
        l.Add(new(cx - s, y0, cz - r, cx + s, y1, cz + r, tile, Hide: hide, Zoom: zoom));
        l.Add(new(cx - r, y0, cz - mid, cx - s, y1, cz + mid, tile, Hide: hide, Zoom: zoom, Cut0: -1, Cut1: 1));
        l.Add(new(cx + s, y0, cz - mid, cx + r, y1, cz + mid, tile, Hide: hide, Zoom: zoom, Cut0: 1, Cut1: -1));
    }

    /// <summary>Ring aus <paramref name="n"/> auf Gehrung geschnittenen Stücken, außen im Abstand <paramref name="r"/>.</summary>
    private static void PvRing(List<ModelBox> l, float r, float thick, float y0, float y1, int n, int tile)
    {
        float t = MathF.Tan(MathF.PI / n), half = (r - thick / 2) * t;
        for (int i = 0; i < n; i++)
            l.Add(new(8 + r - thick, y0, 8 - half, 8 + r, y1, 8 + half, tile, Hide: PvOnlyX, RotY: i * 360f / n, Ox: 8, Oy: y0, Oz: 8, Du: i * 0.13f, Cut0: -t, Cut1: t));
    }

    /// <summary>Was man einem Gefäß ansieht. Alles andere am Stapel (Frist, genaue Zutaten) ändert sein Bild nicht.</summary>
    private readonly record struct PreserveLook(ushort Id, (int A, int B, int C, int D) Fill, CanState State, bool Label);

    private static readonly ConcurrentDictionary<PreserveLook, MeshData> PreserveMeshes = new();

    private static PreserveLook PreserveLookOf(ItemStack s) =>
        PreserveIds.IsFilled(s.Id) ? new(s.Id, T.Layers(s), Canning.StateOf(s), Canning.IsLabeled(s)) : new(s.Id, (-1, -1, -1, -1), CanState.Raw, false);

    /// <summary>Gleich aussehende Gefäße haben denselben Text.</summary>
    public static string PreserveKey(ItemStack s) => PreserveLookOf(s) is var k ? $"{k.Fill.A},{k.Fill.B},{k.Fill.C},{k.Fill.D},{(int)k.State},{k.Label}" : "";

    /// <summary>Netz eines Glases oder einer Dose mit ihrem Inhalt, um die Blockmitte; null bei allem anderen.</summary>
    public static MeshData? PreserveMesh(ItemStack s) => !PreserveIds.IsJar(s.Id) && !PreserveIds.IsCan(s.Id) ? null : PreserveMeshes.GetOrAdd(PreserveLookOf(s), static look =>
    {
        var m = new MeshData();
        Emit(m, Separate(PreserveShape(look), 4, 0, []), -0.5f, -0.5f, -0.5f, 1, 0);
        m.Trim();
        return m;
    });

    /// <summary>Die Quader eines Gefäßes (Bauplan in Pixeln), für Anzeigen und Prüfungen.</summary>
    public static IReadOnlyList<ModelBox> PreserveBoxes(ItemStack s) => PreserveShape(PreserveLookOf(s));

    private static List<ModelBox> PreserveShape(PreserveLook look) => PreserveIds.IsJar(look.Id) ? JarShape(look) : CanShape(look);

    /// <summary>Am Boden steht ein Gefäß aufrecht in seinem Viertel, gleiche Dosen übereinander. Falsch bei allem anderen.</summary>
    private static bool StandsAsTower(MeshData m, ItemStack it, MeshData body, int slot, float sky, float light)
    {
        bool cup = it.Id == PreserveIds.TinCup;
        if (!PreserveIds.IsJar(it.Id) && !PreserveIds.IsCan(it.Id) && !cup) return false;
        const float scale = 0.75f, high = 7 * scale;
        float foot = (PreserveIds.IsCan(it.Id) || cup ? 4.5f : 2.5f) / 16 - 0.5f;
        var (x, _, z) = QuarterAt(slot);
        for (int n = 0; n < it.Count; n++)
            Put(m, body, scale, ((float)Gen.Hashing.Unit(5121, slot, n, it.Id) - 0.5f) * 16, 0, (x, n * high, z), (0, foot, 0), sky, light);
        return true;
    }

    // ---------------- Inhalt ----------------

    /// <summary>Die vier Lagen zwischen zwei Höhen; gleiche Nachbarn werden ein Stück. Ergebnis: wie hoch es steht.</summary>
    private static float PvFill(List<ModelBox> l, PreserveLook look, float y0, float y1, float r)
    {
        int[] at = [look.Fill.A, look.Fill.B, look.Fill.C, look.Fill.D];
        float step = (y1 - y0) / 4;
        int count = System.Array.FindLastIndex(at, x => x >= 0) + 1;
        for (int i = 0; i < count;)
        {
            int j = i;
            int Look(int k) => look.State == CanState.Spoiled ? T.Spoiled : look.State == CanState.Short || look.State == CanState.Leaky && k == 3 ? T.Cloudy + at[k] : T.Clear + at[k];
            while (j + 1 < count && Look(j + 1) == Look(i)) j++;
            bool top = j + 1 == count, lid = top && look.State != CanState.Good; // auf dem Guten steht der Saft
            PvTube(l, y0 + i * step, y0 + (j + 1) * step, r - i * 0.02f, Pv(Look(i)), lid ? 1 : 0, top && look.State == CanState.Spoiled ? Pv(T.Mold) : -1, dv: i * 0.13f);
            i = j + 1;
        }
        return y0 + count * step;
    }

    // ---------------- Einmachglas ----------------

    private static List<ModelBox> JarShape(PreserveLook look)
    {
        const float b = 2.5f, body = b + 7.5f, neck = b + 8.9f, rim = b + 9.5f;
        int glass = Glazing.Tile(Glazing.TileClear), edge = Glazing.Tile(Glazing.TileRim), gum = Pv(T.Gum), wire = Ck(Clutter.TileIron);
        bool filled = look.Fill.A >= 0, spoiled = look.State == CanState.Spoiled, leaky = look.State == CanState.Leaky, shut = look.Id is PreserveIds.JarClosed or PreserveIds.JarLoose;
        var l = new List<ModelBox>();
        if (filled)
        {
            float top = PvFill(l, look, b + 0.45f, b + 7.6f, 2.66f);
            if (look.State == CanState.Good) PvTube(l, top, top + 0.3f, 2.62f, Pv(T.Clear + System.Math.Max(0, look.Fill.D)), 1, dv: 0.4f); // der Saft steht bis unter den Rand
            if (leaky) // Blasen sitzen unter dem Deckel
            {
                PvTube(l, top, top + 0.44f, 2.3f, Pv(T.Foam), 1);
                foreach (var (x, z) in new[] { (6.6f, 9.1f), (9.3f, 8.8f), (8.1f, 6.6f) }) l.Add(new(x - 0.45f, top + 0.5f, z - 0.45f, x + 0.45f, top + 1, z + 0.45f, Pv(T.Foam), Hide: PvNoFoot));
            }
            if (spoiled) // Schimmelrasen in Polstern
                foreach (var (x, z, h) in new[] { (6.9f, 8.9f, 1), (9.1f, 9.2f, 0.45f), (8.6f, 6.8f, 1.2f), (7.1f, 7.1f, 0.34f) })
                    l.Add(new(x - 0.8f, top, z - 0.8f, x + 0.8f, top + h, z + 0.8f, Pv(T.Mold), Hide: PvNoFoot, Zoom: 2, RotY: x * 37, Ox: x, Oy: top, Oz: z));
        }
        // dicker Boden, Wand, Schulter in zwei Stufen, Hals und gepresster Rand
        PvTube(l, b, b + 0.62f, 2.95f, edge, 3, zoom: 1);
        PvTube(l, b + 0.4f, body, 3, glass, 0, zoom: 1);
        PvTube(l, body, body + 0.95f, 2.84f, glass, 1, zoom: 1);
        PvTube(l, body + 0.95f, neck, 2.5f, glass, 0, zoom: 1);
        PvRing(l, 2.72f, 0.5f, neck, rim, 8, edge);

        if (look.Id is PreserveIds.JarRing or PreserveIds.JarClosed) // Gummiring mit Lasche nach vorn
        {
            PvRing(l, 2.8f, 0.75f, rim, rim + 0.4f, 8, gum);
            l.Add(new(7.5f, rim + 0.12f, 10.7f, 8.5f, rim + 0.3f, 11.7f, gum));
        }
        if (shut)
        {
            float y = rim + (look.Id == PreserveIds.JarClosed ? 0.38f : 0.03f) + (spoiled ? 0.45f : 0);
            PvTube(l, y, y + 0.6f, 2.55f, edge, 0, zoom: 1);
            PvOctagon(l, y + 0.3f, y + 0.6f, 2.55f, glass);
            PvTube(l, y + 0.6f, y + 1.05f, 1.35f, edge, 1, zoom: 1); // Knauf, in dem der Bügel sitzt
            // Bügel: Drahtring um den Hals, zwei Bogen seitlich hoch, quer über den Knauf, vorn der Hebel
            PvRing(l, 2.95f, 0.28f, body + 0.95f, body + 1.25f, 8, wire);
            float high = y + 1.3f;
            foreach (int side in (int[])[-1, 1])
            {
                float x = 8 + side * 2.98f;
                l.Add(new(x - 0.16f, body + 0.9f, 7.84f, x + 0.16f, high - 0.35f, 8.16f, wire));
                l.Add(new(x - 0.3f, body + 0.75f, 7.55f, x + 0.3f, body + 1.4f, 8.45f, wire)); // Öse
                l.Add(LsTurned(8 + side * 2.2f, high - 0.17f, 8, 0.95f, 0.15f, 0.15f, wire, rz: -side * 24));
            }
            l.Add(new(6.6f, high - 0.1f, 7.83f, 9.4f, high + 0.22f, 8.17f, wire));
            foreach (float x in (float[])[7.05f, 8.95f]) l.Add(new(x - 0.14f, body + 1.17f, 10.9f, x + 0.14f, rim + 0.3f, 11.18f, wire));
            l.Add(new(6.9f, rim + 0.22f, 10.98f, 9.1f, rim + 0.52f, 11.28f, wire)); // Hebel, nach unten gedrückt
        }
        if (look.Id is PreserveIds.JarCork or PreserveIds.JarWaxed)
        {
            float lift = spoiled ? 0.7f : 0;
            PvTube(l, neck - 0.3f + lift, rim + 1.5f + lift, 2.15f, Pv(T.Cork), 1);
            if (look.Id == PreserveIds.JarWaxed)
            {
                int wax = Pv(T.Wax);
                PvTube(l, rim - 0.35f, rim + 0.55f, 2.9f, wax, 3);
                PvTube(l, rim + 0.55f, rim + 1.75f + lift, 2.45f, wax, 1);
                foreach (var (turn, len) in new[] { (12f, 1.5f), (78f, 0.8f), (150f, 1.2f), (205f, 1.8f), (262f, 0.7f), (318f, 1.1f) }) // Läufer
                    l.Add(new(7.62f, rim - 0.3f - len, 10.45f, 8.38f, rim - 0.3f, 10.98f, wax, RotY: turn, Ox: 8, Oy: rim, Oz: 8, Zoom: 2));
            }
        }
        if (leaky || spoiled) // ausgetretener Saft am Hals
            foreach (var (turn, len) in new[] { (28f, 2.6f), (190f, 1.7f) })
                l.Add(new(7.8f, neck - len, 10.5f, 8.2f, neck, 11.12f, Pv(spoiled ? T.Spoiled : T.Cloudy + System.Math.Max(0, look.Fill.D)), RotY: turn, Ox: 8, Oy: neck, Oz: 8, Zoom: 2));
        if (look.Label) PvLabel(l, look, b + 2.1f, 3.12f);
        return l;
    }

    /// <summary>Etikett über die drei vorderen Flächen; seine Kachel beginnt alle 4 Pixel neu, darum rückt <c>Dv</c> den oberen Rand zurecht.</summary>
    private static void PvLabel(List<ModelBox> l, PreserveLook look, float y, float r, bool around = false)
    {
        int tile = Pv(T.Label + System.Math.Max(0, new[] { look.Fill.A, look.Fill.B, look.Fill.C, look.Fill.D }.Max()));
        float s = 0.4142f * r + 0.02f, dv = (y + 4) * 2 / 16 % 1;
        for (int i = around ? -3 : -1; i <= (around ? 4 : 1); i++)
            l.Add(new(8 - s, y, 8 + r - 0.05f, 8 + s, y + 4, 8 + r, tile, Hide: 4 | 16 | 32, RotY: i * 45, Ox: 8, Oy: y, Oz: 8, Zoom: 2, Du: (i + 4) * 0.325f, Dv: dv));
    }

    // ---------------- Konservendose ----------------

    private static List<ModelBox> CanShape(PreserveLook look)
    {
        const float b = 4.5f, h = 7;
        int tin = Pv(T.Tin), lid = Pv(T.TinLid), rust = Pv(T.Rust);
        bool open = look.Id is PreserveIds.Can or PreserveIds.CanOpen or PreserveIds.CanUsed, shut = look.Id == PreserveIds.CanSealed, blown = shut && look.State == CanState.Spoiled;
        float bulge = blown ? 0.22f : 0;
        var l = new List<ModelBox>();
        if (open)
        {
            PvRing(l, 3, 0.28f, b + 0.42f, b + h - 0.35f, 8, tin);
            PvTube(l, b, b + 0.62f, 2.85f, lid, 3, zoom: 1);
            if (look.Fill.A >= 0)
            {
                float top = PvFill(l, look, b + 0.5f, b + 6.1f, 2.7f);
                if (look.State == CanState.Spoiled) PvTube(l, top, top + 0.42f, 1.9f, Pv(T.Foam), 1);
            }
            PvRing(l, 3.14f, 0.34f, b + h - 0.35f, b + h, 8, tin);
            if (look.Id == PreserveIds.CanUsed || look.Id == PreserveIds.CanOpen && look.State is CanState.Opened or CanState.Spoiled) // der aufgeschnittene Deckel steht hinten hoch, sein Rand ist gezackt
            {
                var up = new List<ModelBox>();
                PvTube(up, b + h - 0.2f, b + h + 0.42f, 2.6f, lid, 3, zoom: 1);
                for (int i = 0; i < 12; i++) up.Add(new(7.7f, b + h + 0.02f, 10.45f, 8.3f, b + h + 0.16f, 10.95f, tin, RotY: i * 30 + 8, Ox: 8, Oy: b + h, Oz: 8));
                l.AddRange(up.Select(p => PvTilt(p, -72, b + h, 5.2f)));
            }
        }
        else
        {
            PvTube(l, b + 0.3f, b + h - 0.35f, 3 + bulge, tin, 0);
            PvTube(l, b, b + 0.35f, 3.14f, tin, 3, lid, zoom: 1);
            PvRing(l, 3.14f, 0.4f, b + h - 0.35f, b + h, 8, tin);
            float y = b + h - 0.3f;
            PvTube(l, y - 0.34f, y, 2.8f, lid, 1, zoom: 1);
            if (blown) // der Boden des Deckels ist hochgedrückt
            {
                PvTube(l, y, y + 0.4f, 2.5f, lid, 1, zoom: 1);
                PvTube(l, y + 0.4f, y + 0.82f, 1.8f, lid, 1, zoom: 1);
                PvTube(l, y + 0.82f, y + 1.24f, 1, lid, 1, zoom: 1);
            }
            else if (shut && look.State == CanState.Short) PvTube(l, y, y + 0.4f, 1.7f, lid, 1, zoom: 1);
            if (shut) PvTube(l, y, y + (blown ? 0.64f : 0.25f), 0.62f, tin, 1, -1, 8, 10.05f, 1); // der Lötpunkt auf dem Füllloch
            if (look.State is CanState.Leaky or CanState.Spoiled) // Saft und Rost laufen vom Falz
                foreach (var (turn, len) in new[] { (35f, 3.4f), (140f, 1.6f), (262f, 2.5f) })
                    l.Add(new(7.7f, b + h - 0.35f - len, 10.6f, 8.3f, b + h - 0.3f, 11.2f + bulge, rust, RotY: turn, Ox: 8, Oy: b, Oz: 8, Zoom: 2));
        }
        if (look.Label && look.Id != PreserveIds.CanUsed) PvLabel(l, look, b + 1.45f, 3.12f + bulge, around: true);
        else
            foreach (float y in (float[])[b + 1.5f, b + 2.5f, b + 3.5f, b + 4.5f]) // Sicken
            {
                if (open) PvRing(l, 3.1f, 0.15f, y, y + 0.35f, 8, tin);
                else PvTube(l, y, y + 0.35f, 3.1f + bulge, tin);
            }
        return l;
    }

    /// <summary>Kippt ein flaches Stück um eine Achse längs X durch (y, z).</summary>
    private static ModelBox PvTilt(ModelBox p, float degrees, float y, float z) => PvMoved(p, Matrix4x4.CreateRotationX(degrees * MathF.PI / 180), new(8, y, z));

    /// <summary>Dreht ein schon gedrehtes Teil noch einmal um den Punkt <paramref name="around"/>; die drei Winkel werden dafür neu zerlegt (erst X, dann Y, dann Z).</summary>
    private static ModelBox PvMoved(ModelBox p, Matrix4x4 turn, Vector3 around)
    {
        const float deg = 180 / MathF.PI;
        var own = Matrix4x4.CreateRotationX(p.RotX / deg) * Matrix4x4.CreateRotationY(p.RotY / deg) * Matrix4x4.CreateRotationZ(p.RotZ / deg);
        Vector3 pivot = new(p.Ox, p.Oy, p.Oz), half = new Vector3(p.X1 - p.X0, p.Y1 - p.Y0, p.Z1 - p.Z0) / 2;
        var mid = Vector3.Transform(new Vector3(p.X0, p.Y0, p.Z0) + half - pivot, own) + pivot;
        mid = Vector3.Transform(mid - around, turn) + around;
        var m = own * turn;
        float ry = MathF.Asin(System.Math.Clamp(-m.M13, -1, 1)), rx = MathF.Atan2(m.M23, m.M33), rz = MathF.Atan2(m.M12, m.M11);
        var q = p with { X0 = mid.X - half.X, X1 = mid.X + half.X, Y0 = mid.Y - half.Y, Y1 = mid.Y + half.Y, Z0 = mid.Z - half.Z, Z1 = mid.Z + half.Z, Ox = mid.X, Oy = mid.Y, Oz = mid.Z, RotX = rx * deg, RotY = ry * deg, RotZ = rz * deg };
        return PvSameSkin(p, q);
    }

    /// <summary>Wie <see cref="StoveTurn"/>, aber auch schräg Geschnittenes (<see cref="PvOctagon"/>) dreht richtig mit: Ein Schnitt gehört zur Z-Achse und darf sie nicht wechseln.</summary>
    private static ModelBox[] PvFacing(int facing, IReadOnlyList<ModelBox> parts)
    {
        var turned = StoveTurn(facing, parts);
        var turn = Matrix4x4.CreateRotationY(-(facing & 3) * MathF.PI / 2);
        for (int i = 0; i < turned.Length; i++)
            if (parts[i].Cut0 != 0 || parts[i].Cut1 != 0) turned[i] = PvMoved(parts[i], turn, new(8, 8, 8));
        return turned;
    }

    /// <summary>Schiebt die Kachel mit: Auf <paramref name="to"/> beginnt sie dort, wo sie auf <paramref name="from"/> begann. Das Zifferblatt liegt oben, alles andere zählt von der Seite.</summary>
    private static ModelBox PvSameSkin(ModelBox from, ModelBox to) => to with
    {
        Du = from.Du + (from.X0 * from.Zoom - to.X0 * to.Zoom) / 16,
        Dv = from.TopTile == Pv(T.Gauge) ? from.Dv + (from.Z0 * from.Zoom - to.Z0 * to.Zoom) / 16 : from.Dv + from.Zoom - to.Zoom + (to.Y0 * to.Zoom - from.Y0 * from.Zoom) / 16,
    };

    // ---------------- Kleinteile ----------------

    /// <summary>Form eines Gegenstands des Pakets (Gläser und Dosen ohne Inhalt).</summary>
    public static IReadOnlyList<ModelBox>? PreserveThing(ushort id)
    {
        if (PreserveIds.IsJar(id) || PreserveIds.IsCan(id))
            return PreserveShape(PreserveLookOf(PreserveIds.IsFilled(id) ? Canning.OfPieces(id, [ItemIds.Berries, ItemIds.Berries, ItemIds.Berries, ItemIds.Berries], id == PreserveIds.JarWaxed ? CanState.Good : CanState.Raw) : new ItemStack(id, 1)));
        int tin = Pv(T.Tin), lid = Pv(T.TinLid), wire = Ck(Clutter.TileIron), gum = Pv(T.Gum);
        var l = new List<ModelBox>();
        switch (id)
        {
            case PreserveIds.Ring:
                PvRing(l, 5, 1.3f, 7.6f, 8.4f, 8, gum);
                l.Add(new(7.1f, 7.7f, 12.7f, 8.9f, 8.25f, 14.6f, gum));
                break;
            case PreserveIds.Lid: // Glasdeckel mit aufgeklapptem Bügel
                PvTube(l, 7, 8.1f, 4.4f, Glazing.Tile(Glazing.TileRim), 0, zoom: 1);
                PvOctagon(l, 7.5f, 8.1f, 4.4f, Glazing.Tile(Glazing.TileClear));
                PvTube(l, 8.1f, 8.9f, 2.2f, Glazing.Tile(Glazing.TileRim), 1, zoom: 1);
                PvRing(l, 4.75f, 0.35f, 6.55f, 6.95f, 8, wire);
                foreach (int side in (int[])[-1, 1])
                {
                    l.Add(LsTurned(8 + side * 4.7f, 8.6f, 7.2f, 0.2f, 2.3f, 0.2f, wire, rx: -24));
                    l.Add(new(8 + side * 4.7f - 0.4f, 6.3f, 7.6f, 8 + side * 4.7f + 0.4f, 7.2f, 8.6f, wire));
                }
                l.Add(new(3.1f, 10.45f, 6.05f, 12.9f, 10.85f, 6.45f, wire));
                foreach (float x in (float[])[6.6f, 9.4f]) l.Add(new(x - 0.18f, 6.6f, 12.6f, x + 0.18f, 9.4f, 12.95f, wire));
                l.Add(new(6.4f, 9.2f, 12.58f, 9.6f, 9.6f, 12.98f, wire));
                break;
            case PreserveIds.Cork: // leicht verjüngt
                for (int i = 0; i < 4; i++) PvTube(l, 5 + i * 1.5f, 6.5f + i * 1.5f, 2.9f + i * 0.18f, Pv(T.Cork), i == 3 ? 3 : i == 0 ? 2 : 0, dv: i * 0.2f);
                break;
            case PreserveIds.Tinplate: // drei Blätter, versetzt übereinander, eine Ecke hochgebogen
                for (int i = 0; i < 3; i++)
                    l.Add(new(2.2f + i * 0.5f, 7 + i * 0.42f, 3.4f + i * 0.3f, 13.2f + i * 0.3f, 7.3f + i * 0.42f, 12.4f + i * 0.2f, tin, RotY: i * 4 - 4, Ox: 8, Oy: 7, Oz: 8, Zoom: 1.5f, Dv: i * 0.3f));
                l.Add(LsTurned(12.9f, 8.5f, 11.6f, 1.3f, 0.12f, 1.2f, tin, rz: 24));
                break;
            case PreserveIds.CanLid:
                PvTube(l, 7.4f, 8.02f, 4.6f, tin, 3, lid, zoom: 1);
                PvRing(l, 4.85f, 0.4f, 7.5f, 8.27f, 8, tin);
                PvTube(l, 8, 8.42f, 2.7f, lid, 1, zoom: 1);
                break;
            case PreserveIds.Label: // ein Bogen Papier mit vier Etiketten
                for (int i = 0; i < 3; i++) l.Add(new(3, 7.2f + i * 0.2f, 3.2f, 13, 7.34f + i * 0.2f, 12.8f, Pv(T.Paper), RotY: i * 5 - 5, Ox: 8, Oy: 7, Oz: 8));
                foreach (var (x, z, f) in new[] { (3.8f, 4f, T.Red), (8.3f, 4, T.Orange), (3.8f, 8.3f, T.Green), (8.3f, 8.3f, T.Violet) })
                    l.Add(new(x, 7.74f, z, x + 4, 7.84f, z + 4, Pv(T.Label + f), Hide: PvNoFoot, RotY: 5, Ox: 8, Oy: 7, Oz: 8, Zoom: 2, Du: -x / 8, Dv: -z / 8));
                break;
            case PreserveIds.Opener: // Holzgriff mit Zwinge, gebogene Klinge, darunter der Dorn
            {
                int steel = Ck(Clutter.TileIron), wood = Ck(Clutter.TileOak);
                SteamRound(l, 1, 1, 7.2f, 8, 8, 1.15f, wood);
                SteamRound(l, 1, 0.6f, 1.3f, 8, 8, 0.9f, wood);
                SteamRound(l, 1, 6.9f, 8, 8, 8, 1.3f, Ck(Clutter.TileBrass));
                l.Add(new(7.3f, 8, 7.75f, 8.7f, 12.2f, 8.25f, steel));
                l.Add(LsTurned(8.9f, 13, 8, 1.7f, 0.65f, 0.24f, steel, rz: 32));
                l.Add(LsTurned(10.6f, 13.6f, 8, 1, 0.4f, 0.2f, steel, rz: -38));
                l.Add(LsTurned(6.5f, 11.2f, 8, 1.3f, 0.45f, 0.22f, steel, rz: -52));
                l.Add(new(7.5f, 10.1f, 7.4f, 8.5f, 11.1f, 8.6f, Ck(Clutter.TileBrass)));
                break;
            }
            case PreserveIds.TinCup:
                TinCupShape(l, -1);
                break;
            default: return null;
        }
        return l;
    }

    /// <summary>Blechbecher mit umgebördeltem Rand und gelötetem Henkel; <paramref name="drink"/> ist die Kachel des Getränks, −1 leer.</summary>
    private static void TinCupShape(List<ModelBox> l, int drink)
    {
        int tin = Pv(T.Tin);
        PvRing(l, 3.2f, 0.3f, 4.92f, 10.4f, 8, tin);
        PvTube(l, 4.5f, 5.12f, 3.05f, Pv(T.TinLid), 3, zoom: 1);
        PvRing(l, 3.38f, 0.4f, 10.3f, 10.75f, 8, tin);
        PvTube(l, 6.9f, 7.52f, 3.3f, tin, 3);
        foreach (float y in (float[])[6.1f, 9.2f]) l.Add(new(11, y, 7.5f, 13, y + 0.45f, 8.5f, tin));
        l.Add(new(12.7f, 6.1f, 7.5f, 13.15f, 9.65f, 8.5f, tin));
        if (drink >= 0) PvTube(l, 9.2f, 9.6f, 2.9f, drink, 1, zoom: 1);
    }

    /// <summary>Ein Getränk im Blechbecher: um die Mitte, Boden y = 0, so groß wie der Tonbecher.</summary>
    private static List<ModelBox> TinCupBoxes(ushort drink)
    {
        var (shape, l) = (new List<ModelBox>(), new List<ModelBox>());
        TinCupShape(shape, FillingOf(drink)?.Tile ?? -1);
        Place(l, shape, -8 * 0.75f, -4.5f * 0.75f, -8 * 0.75f, 0.75f);
        return l;
    }

    private static readonly ConcurrentDictionary<ushort, MeshData> TinCupMeshes = new();

    /// <summary>Dasselbe in der Hand und im Fach.</summary>
    private static MeshData TinCupMesh(ushort drink) => TinCupMeshes.GetOrAdd(drink, static id =>
    {
        var (shape, m) = (new List<ModelBox>(), new MeshData());
        TinCupShape(shape, FillingOf(id)?.Tile ?? -1);
        Emit(m, Separate(shape, 4, 0, []), -0.5f, -0.5f, -0.5f, 1, 0);
        return m;
    });

    // ---------------- Kessel ----------------

    /// <summary>Wo die vier Gläser im Kessel stehen (Pixel), und ihr Maßstab.</summary>
    private static readonly (float X, float Z)[] KettlePlaces = [(5.35f, 5.35f), (10.65f, 5.35f), (5.35f, 10.65f), (10.65f, 10.65f)];

    private const float KettleJar = 0.74f, CannerFloor = 2;

    private static List<ModelBox> KettleShape(ushort id)
    {
        bool cooker = PreserveIds.IsCooker(id), busy = PreserveIds.KettleState(id) == 2;
        int wall = Pv(cooker ? T.Iron : T.Copper), brass = Ck(Clutter.TileBrass), iron = Ck(Clutter.TileIron), wood = Ck(Clutter.TileOak);
        var l = new List<ModelBox>();
        float top = cooker ? 11.2f : 10.2f;
        foreach (var (x, z) in new[] { (4.2f, 4.2f), (11.8f, 4.2f), (4.2f, 11.8f), (11.8f, 11.8f) }) l.Add(new(x - 0.6f, 0, z - 0.6f, x + 0.6f, 1, z + 0.6f, iron));
        PvTube(l, 0.9f, 1.5f, 6.9f, wall, 3, zoom: 1);
        PvRing(l, 7.1f, 0.6f, 1.4f, top, 16, wall);
        PvRing(l, 7.4f, 0.95f, top, top + 0.5f, 16, cooker ? wall : brass); // Rand
        PvRing(l, 7.25f, 0.3f, 3.1f, 3.5f, 16, cooker ? iron : brass); // Reif
        // Rost, auf dem die Gläser stehen
        for (int i = 0; i < 5; i++) l.Add(new(2.9f + i * 2.45f, 1.55f, i is 0 or 4 ? 5 : 2.6f, 3.3f + i * 2.45f, 1.95f, i is 0 or 4 ? 11 : 13.4f, iron));
        foreach (float z in (float[])[5, 10.6f]) l.Add(new(2.5f, 1.5f, z, 13.5f, 1.85f, z + 0.4f, iron));
        foreach (int side in (int[])[-1, 1]) // Henkel
        {
            float x = 8 + side * 7.55f;
            foreach (float z in (float[])[6.2f, 9.4f]) l.Add(new(x - 0.5f, 8, z - 0.3f, x + 0.5f, 8.7f, z + 0.9f, brass));
            l.Add(new(x + side * 0.35f - 0.3f, 8.05f, 6.1f, x + side * 0.35f + 0.3f, 8.65f, 10.2f, cooker ? iron : wood));
        }
        if (!cooker) return l;
        for (int i = 0; i < 6; i++) // Flügelschrauben
        {
            float turn = i * 60 + 30;
            l.Add(new(7.6f, top - 1.1f, 15, 8.4f, top + (busy ? 1.5f : 0.1f), 15.7f, iron, RotY: turn, Ox: 8, Oy: 0, Oz: 8));
            if (busy) l.Add(new(7.1f, top + 1.5f, 15, 8.9f, top + 1.9f, 15.7f, brass, RotY: turn, Ox: 8, Oy: 0, Oz: 8));
        }
        var lid = new List<ModelBox>();
        float y = top + 0.5f;
        PvTube(lid, y, y + 0.8f, 7.35f, wall, 3, zoom: 1);
        PvTube(lid, y + 0.8f, y + 1.5f, 6, wall, 1, zoom: 1);
        PvTube(lid, y + 1.5f, y + 1.9f, 4, wall, 1, zoom: 1);
        // Druckmesser, Sicherheitsventil mit Gewicht, Griff
        SteamRound(lid, 1, y + 1.9f, y + 2.3f, 5.7f, 9.4f, 0.4f, brass);
        PvTube(lid, y + 2.15f, y + 2.77f, 1.6f, brass, 3, -1, 5.7f, 9.4f, 1);
        lid.Add(new(4.6f, y + 2.77f, 8.3f, 6.8f, y + 2.89f, 10.5f, brass, TopTile: Pv(T.Gauge), Hide: PvNoFoot, Zoom: 16 / 2.2f, Du: -4.6f / 2.2f, Dv: -8.3f / 2.2f));
        SteamRound(lid, 1, y + 1.9f, y + 3, 10.5f, 9.4f, 0.45f, brass);
        SteamRound(lid, 1, y + 3, y + 3.7f, 10.5f, 9.4f, 0.95f, iron);
        foreach (float x in (float[])[6.4f, 9.6f]) lid.Add(new(x - 0.25f, y + 1.9f, 5.2f, x + 0.25f, y + 2.9f, 5.8f, iron));
        lid.Add(new(6.1f, y + 2.7f, 5.1f, 9.9f, y + 3.3f, 5.9f, wood));
        // offen steht der Deckel hinten am Scharnier hoch
        l.Add(new(6.4f, top - 0.6f, 0.2f, 9.6f, top + 0.9f, 0.9f, iron));
        l.AddRange(busy ? lid : lid.Select(p => PvTilt(p, -84, y, 1.3f)));
        return l;
    }

    /// <summary>Wasser und Gefäße im Kessel (<c>GameServer.KettleDisplay</c>): vier Plätze, dahinter Wasserstand und Fortschritt.</summary>
    internal static void EmitKettle(List<ModelBox> list, ushort block, IReadOnlyList<ItemStack> items)
    {
        bool cooker = PreserveIds.IsCooker(block), busy = PreserveIds.KettleState(block) == 2;
        if (cooker && busy) return; // zu
        int liters = items.Count > Canning.Places ? items[Canning.Places].Count - 1 : 0;
        if (liters > 0)
        {
            float y = CannerFloor + 6.35f * liters / Canning.KettleLiters;
            PvOctagon(list, 1.6f, y, 6.54f, Pv(busy ? T.Boil : T.Water));
        }
        for (int i = 0; i < Canning.Places && i < items.Count; i++)
        {
            if (items[i].IsEmpty || !PreserveIds.IsJar(items[i].Id) && !PreserveIds.IsCan(items[i].Id)) continue;
            var body = PreserveShape(PreserveLookOf(items[i]));
            bool can = PreserveIds.IsCan(items[i].Id);
            float foot = can ? 4.5f : 2.5f;
            for (int n = 0; n < System.Math.Min(items[i].Count, can ? 2 : 1); n++) // zwei Dosen übereinander sieht man, die übrigen stehen dahinter
                foreach (var p in body) list.Add(PvPut(p, KettleJar, foot, KettlePlaces[i].X, CannerFloor + n * 7 * KettleJar, KettlePlaces[i].Z, i * 47));
        }
    }

    /// <summary>Ein Teil eines aufrecht um (8|8) gebauten Körpers verkleinert, um die Hochachse gedreht und an eine Stelle gesetzt.</summary>
    private static ModelBox PvPut(ModelBox p, float scale, float foot, float x, float y, float z, float turn = 0)
    {
        float X(float v) => x + (v - 8) * scale;
        float Y(float v) => y + (v - foot) * scale;
        float Z(float v) => z + (v - 8) * scale;
        var moved = PvSameSkin(p, p with { X0 = X(p.X0), X1 = X(p.X1), Y0 = Y(p.Y0), Y1 = Y(p.Y1), Z0 = Z(p.Z0), Z1 = Z(p.Z1), Ox = X(p.Ox), Oy = Y(p.Oy), Oz = Z(p.Oz), Zoom = p.Zoom / scale });
        return turn == 0 ? moved : PvMoved(moved, Matrix4x4.CreateRotationY(turn * MathF.PI / 180), new(x, y, z));
    }

    // ---------------- Falzmaschine ----------------

    /// <summary>
    /// Falzmaschine: gusseiserner Ständer, hinten die Welle mit Riemenscheibe, oben der Trichter für die Füllung, rechts die Rutsche mit leeren Dosen, links das Magazin mit
    /// den Deckeln, vorn der Teller mit den beiden Falzrollen.
    /// </summary>
    private static List<ModelBox> SeamerShape()
    {
        int guss = T.Iron, iron = Ck(Clutter.TileIron), brass = Ck(Clutter.TileBrass), copper = Pv(T.Copper), tin = Pv(T.Tin);
        int cast = Pv(guss);
        var l = new List<ModelBox>
        {
            new(1.2f, 0, 1.2f, 14.8f, 0.9f, 14.8f, cast),
            new(2, 0.9f, 1.8f, 14, 1.5f, 13.6f, cast),
            new(5, 1.5f, 2, 11, 9.5f, 6.5f, cast), // Ständer
            new(4.4f, 9.5f, 1.6f, 11.6f, 10.3f, 11.4f, cast), // Arm
            new(4.8f, 10.3f, 2, 11.2f, 11, 7, cast),
            new(3.2f, 1.5f, 7.6f, 12.8f, 2.2f, 13.4f, iron), // Tisch
        };
        foreach (var (x, z) in new[] { (1.9f, 1.9f), (14.1f, 1.9f), (1.9f, 14.1f), (14.1f, 14.1f) }) SteamRound(l, 1, 0.9f, 1.3f, x, z, 0.45f, iron); // Schrauben
        foreach (float x in (float[])[5.1f, 10.1f]) l.Add(LsTurned(x + 0.4f, 8, 8.1f, 0.35f, 2.6f, 0.5f, cast, rx: 38)); // Streben
        PvTube(l, 2.05f, 2.8f, 2.7f, brass, 1, -1, 8, 10.4f, 1); // Teller
        SteamRound(l, 1, 8.5f, 9.5f, 8, 10.4f, 1.2f, iron); // Spindel
        SteamRound(l, 1, 7.9f, 8.5f, 8, 10.4f, 2.2f, iron); // Falzkopf
        foreach (int side in (int[])[-1, 1]) // Rollen an ihren Hebeln
        {
            l.Add(new(8 + side * 3.3f - 0.3f, 7.1f, 10, 8 + side * 3.3f + 0.3f, 9.5f, 10.8f, iron));
            SteamRound(l, 1, 6.7f, 7.4f, 8 + side * 3.3f, 10.4f, 0.75f, brass);
        }
        // Trichter aus Kupfer
        for (int i = 0; i < 4; i++)
        {
            float a = 5.4f - i * 0.35f, y = 13.4f - i * 0.75f;
            foreach (int side in (int[])[-1, 1])
            {
                l.Add(new(8 - a / 1.6f, y, 6 + side * a / 1.9f - 0.2f, 8 + a / 1.6f, y + 0.8f, 6 + side * a / 1.9f + 0.2f, copper));
                l.Add(new(8 + side * a / 1.6f - 0.2f, y, 6 - a / 1.9f, 8 + side * a / 1.6f + 0.2f, y + 0.8f, 6 + a / 1.9f, copper));
            }
        }
        l.Add(new(4.4f, 14.1f, 2.9f, 11.6f, 14.45f, 3.3f, brass));
        l.Add(new(4.4f, 14.1f, 8.7f, 11.6f, 14.45f, 9.1f, brass));
        foreach (float x in (float[])[4.4f, 11.2f]) l.Add(new(x, 14.1f, 3.3f, x + 0.4f, 14.45f, 8.7f, brass));
        // Rutsche für die leeren Dosen (rechts) und Rohr für die Deckel (links)
        foreach (var (x, z) in new[] { (11.9f, 2.6f), (14.5f, 2.6f), (11.9f, 6.6f), (14.5f, 6.6f) }) l.Add(new(x - 0.2f, 1.5f, z - 0.2f, x + 0.2f, 13.6f, z + 0.2f, iron));
        foreach (float y in (float[])[7, 13.3f])
        {
            foreach (float z in (float[])[2.6f, 6.6f]) l.Add(new(11.7f, y, z - 0.28f, 14.7f, y + 0.4f, z + 0.28f, iron));
            foreach (float x in (float[])[11.9f, 14.5f]) l.Add(new(x - 0.28f, y + 0.02f, 2.6f, x + 0.28f, y + 0.38f, 6.6f, iron));
        }
        l.Add(new(11.7f, 1.5f, 2.4f, 14.7f, 2, 6.8f, tin));
        foreach (var (x, z) in new[] { (1.6f, 5f), (4.4f, 5f), (3f, 3.3f), (3f, 6.7f) }) l.Add(new(x - 0.18f, 1.5f, z - 0.18f, x + 0.18f, 10.5f, z + 0.18f, iron));
        PvTube(l, 1.5f, 2, 1.7f, iron, 1, -1, 3, 5, 1);
        return l;
    }

    /// <summary>Welle hinten mit Riemenscheibe und Schwungrad.</summary>
    private static List<ModelBox> SeamerWheel()
    {
        int iron = Ck(Clutter.TileIron), cast = Pv(T.Iron), brass = Ck(Clutter.TileBrass);
        var l = new List<ModelBox>();
        SteamRound(l, 2, 2, 8, 0, 0, 1.1f, iron);
        SteamRound(l, 2, 6.3f, 7.1f, 0, 0, 1.9f, brass);
        for (int i = 0; i < 8; i++) l.Add(new(-0.4f, 1.3f, 6.45f, 0.4f, 4.4f, 6.95f, cast, RotZ: i * 45)); // Speichen, erst außerhalb der Mitte, wo sie sich nicht mehr überdecken
        for (int i = 0; i < 12; i++) l.Add(new(-1.3f, 4.3f, 6.25f, 1.3f, 5.1f, 7.15f, cast, RotZ: i * 30));
        return l;
    }

    private static IReadOnlyList<SpinPart>? PreserveSpin(ushort id) => PreserveIds.IsSeamer(id) ? [new SpinPart(_seamerWheel ??= Separate(SeamerWheel()), PowerNet.FacingDir(Facings.Of(id)))] : null;
    private static IReadOnlyList<ModelBox>? _seamerWheel;

    /// <summary>Was in der Falzmaschine zu sehen ist: Dosen in der Rutsche, Deckel im Rohr, Füllung im Trichter, Fertiges auf dem Teller.</summary>
    internal static void EmitSeamer(List<ModelBox> list, ushort block, IReadOnlyList<ItemStack> items)
    {
        var l = new List<ModelBox>();
        void Body(ItemStack s, float scale, float x, float y, float z)
        {
            foreach (var p in PreserveShape(PreserveLookOf(s.WithCount(1)))) l.Add(PvPut(p, scale, 4.5f, x, y, z));
        }
        if (items.Count < CanLine.Slots) return;
        int cans = (items[CanLine.CanSlot].Count + 3) / 4, lids = (items[CanLine.LidSlot].Count + 3) / 4;
        for (int i = 0; i < System.Math.Min(4, cans); i++) {
            float y = 2.05f + i * 2.85f; // so klein genügen Mantel, Rand und der Blick auf den Boden
            PvTube(l, y, y + 2.6f, 0.93f, Pv(T.Tin), 2, -1, 13.2f, 4.6f);
            PvTube(l, y + 2.4f, y + 2.75f, 1, Pv(T.Tin), 1, Pv(T.TinLid), 13.2f, 4.6f, 1);
        }
        for (int i = 0; i < System.Math.Min(12, lids * 2); i++) PvTube(l, 2.15f + i * 0.5f, 2.5f + i * 0.5f, 1.3f - i % 2 * 0.03f, Pv(T.Tin), 1, Pv(T.TinLid), 3, 5, 1);
        int food = items.Skip(CanLine.FoodSlot).Take(CanLine.FoodSlots).Sum(x => x.Count);
        if (food > 0)
        {
            var first = items.Skip(CanLine.FoodSlot).First(x => !x.IsEmpty);
            float y = 11.6f + 2.2f * MathF.Min(1, food / 32f), a = 2.3f + (y - 11.6f) * 0.3f;
            l.Add(new(8 - a, 11.1f, 6 - a * 0.84f, 8 + a, y, 6 + a * 0.84f, Pv(T.Clear + T.FillOf(first.Id)), Hide: PvNoFoot, Zoom: 2));
        }
        for (int i = CanLine.OutSlots - 1; i >= 0; i--)
            if (items[CanLine.OutSlot + i] is { IsEmpty: false } done)
            {
                Body(done, 0.72f, 8, 2.75f, 10.4f);
                break;
            }
        list.AddRange(PvFacing(Facings.Of(block), l));
    }

    // ---------------- Dosenlaterne ----------------

    /// <summary>Eine leere Dose mit gestanzten Löchern, darin eine Kerze, darüber ein Drahtbügel.</summary>
    private static List<ModelBox> CanLanternShape()
    {
        int tin = Pv(T.Tin), wire = Ck(Clutter.TileIron), glow = BlockRegistry.TileLampFlame;
        var l = new List<ModelBox>();
        PvTube(l, 0, 0.62f, 3.1f, Pv(T.TinLid), 3, zoom: 1);
        PvRing(l, 3, 0.25f, 0.44f, 7, 8, tin);
        PvRing(l, 3.15f, 0.35f, 7, 7.35f, 8, tin);
        for (int side = 0; side < 8; side++) // Rauten aus Löchern
            foreach (var (x, y) in new[] { (0f, 5.4f), (-0.65f, 4.5f), (0.65f, 4.5f), (0, 3.6f), (0, 4.5f), (-0.65f, 2.2f), (0.65f, 2.2f) })
                l.Add(new(8 + x - 0.2f, y - 0.2f, 10.95f, 8 + x + 0.2f, y + 0.2f, 11.1f, glow, Hide: 4, RotY: side * 45, Ox: 8, Oy: 0, Oz: 8));
        SteamRound(l, 1, 0.5f, 3.6f, 8, 8, 0.9f, Pv(T.Wax));
        l.Add(new(7.9f, 3.6f, 7.9f, 8.1f, 4.1f, 8.1f, Ck(Clutter.TileDark)));
        l.Add(new(7.6f, 4.1f, 7.6f, 8.4f, 5.4f, 8.4f, glow));
        foreach (int side in (int[])[-1, 1])
        {
            l.Add(new(8 + side * 3.15f - 0.13f, 6.5f, 7.87f, 8 + side * 3.15f + 0.13f, 9.3f, 8.13f, wire));
            l.Add(LsTurned(8 + side * 2.3f, 9.95f, 8, 1.15f, 0.13f, 0.13f, wire, rz: -side * 42));
        }
        l.Add(new(6.5f, 10.55f, 7.86f, 9.5f, 10.82f, 8.14f, wire));
        return l;
    }

    // ---------------- Blöcke ----------------

    private static readonly ConcurrentDictionary<ushort, IReadOnlyList<ModelBox>> PreserveBlocks = new();

    internal static IReadOnlyList<ModelBox>? PreserveBlock(ushort id) =>
        PreserveIds.IsKettle(id) ? PreserveBlocks.GetOrAdd(id, static k => Separate(KettleShape(k)))
        : PreserveIds.IsSeamer(id) ? PreserveBlocks.GetOrAdd(id, static k => PvFacing(Facings.Of(k), Separate(SeamerShape())))
        : id == PreserveIds.CanLantern ? PreserveBlocks.GetOrAdd(id, static _ => Separate(CanLanternShape())) : null;

    /// <summary>In der Hand und im Fach: die Falzmaschine mit ihrer Welle.</summary>
    private static IReadOnlyList<ModelBox>? PreserveItem(ushort id) => !PreserveIds.Is(id) ? null : !PreserveIds.IsSeamer(id) ? PreserveBlock(id)
        : [.. PreserveBlock(PreserveIds.Seamer)!, .. SeamerWheel().Select(p => p with { X0 = p.X0 + 8, X1 = p.X1 + 8, Y0 = p.Y0 + 8, Y1 = p.Y1 + 8, Z0 = 8 - p.Z1, Z1 = 8 - p.Z0, Ox = 8, Oy = 8, Oz = 8, RotZ = -p.RotZ })];
}
