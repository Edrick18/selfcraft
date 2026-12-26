using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Körper der Pilze (<see cref="Mushrooms"/>) nach den Maßen der Tabelle (<see cref="ShroomLook"/>): in der Welt als Gruppe, je Stelle abgewandelt, in Hand, Fach und Topf als
/// kleiner Bund. Die Kachel eines Huts liegt von oben gesehen über dem ganzen Hut, ihre Mitte auf der Hutmitte: Jede Stufe zeigt den Ring, der auf ihr frei liegt, und an den
/// Seiten geht er weiter (<see cref="ModelBox.SideV"/>). Was abstehen soll (Warzen), sind eigene kleine Quader.
/// </summary>
public static partial class Models
{
    /// <summary>So viele verschiedene Gruppen gibt es je Art; welche dasteht, hängt an der Stelle in der Welt.</summary>
    public const int MushroomPatches = 8;

    private static readonly IReadOnlyList<ModelBox>?[] PatchCache = new IReadOnlyList<ModelBox>?[Mushrooms.All.Count * MushroomPatches * 2];

    /// <summary>
    /// Pilze einer Art, wie sie im Gras stehen. Baumpilze sind vor der Rinde bei −Z gebaut (<see cref="EmitMushroom"/> dreht sie). Aus der Ferne (<paramref name="far"/>) sind es höchstens
    /// drei Quader an denselben Plätzen: Dort ist die ganze Gruppe nur wenige Bildpunkte groß.
    /// </summary>
    public static IReadOnlyList<ModelBox> MushroomPatch(ushort id, int variant, bool far = false)
    {
        var kind = Mushrooms.Of(id)!;
        return PatchCache[(kind.Index * MushroomPatches + variant) * 2 + (far ? 1 : 0)] ??= Separate(BuildPatch(kind, variant, far));
    }

    /// <summary>Zeichnet die Gruppe an ihren Platz; (<paramref name="ox"/>, …) ist die Ecke des Blocks.</summary>
    public static void EmitMushroom(MeshData m, ushort id, int variant, float ox, float oy, float oz, LightAt light, bool far = false)
    {
        var boxes = MushroomPatch(id, variant, far);
        if (Mushrooms.Of(id)!.OnTrunk) EmitHanging(m, boxes, Mushrooms.Side(id) switch { 0 => 4, 1 => 3, 2 => 5, _ => 2 }, ox, oy, oz, light);
        else Emit(m, boxes, ox, oy, oz, light);
    }

    private static List<ModelBox> BuildPatch(Mushroom kind, int variant, bool far)
    {
        var look = ShroomLooks.Of(kind);
        var list = new List<ModelBox>();
        float U(int part, int k) => (float)Gen.Hashing.Unit(5921 + variant, part, k, kind.Index);
        int count = look.Least + (int)(U(99, 0) * (look.Most - look.Least + 1));
        if (kind.OnTrunk)
        {
            OnBark(list, kind, look, count, U, far);
            // zum Drehen an den Stamm rückt EmitHanging alles um einen halben Block; die Kacheln sollen dabei auf ihrem Hut bleiben
            return [.. list.Select(b => b with { Du = b.Du + b.Zoom / 2, Dv = b.Dv + b.Zoom / 2, SideV = b.SideV - b.Zoom })];
        }
        float round = U(99, 1) * 360, first = 0.94f + U(0, 0) * 0.2f;
        if (look.Group != ShroomGroup.Family)
        {
            bool tuft = look.Group == ShroomGroup.Tuft;
            for (int i = 0; i < count; i++)
            {
                // Büschel: Die Füße sitzen dicht zusammen, die Stiele streben auseinander. Lose: rings um die Mitte, keiner im anderen
                float s = (tuft ? 0.72f : 0.8f) + U(i, 0) * 0.34f, wide = look.Cap * s;
                float away = tuft ? (i == 0 ? 0 : MathF.Max(look.Thick * 2.4f, wide * 0.55f)) : i == 0 && count > 3 ? 0.6f : MathF.Min(MathF.Max(wide * 1.5f, 3.6f + U(i, 1) * 1.2f), 7.6f - wide * 0.8f);
                float at = round + (i == 0 && (tuft || count > 3) ? 0 : i * 360f / MathF.Max(count - (tuft || count > 3 ? 1 : 0), 1) + (U(i, 2) - 0.5f) * 24), rad = at * MathF.PI / 180;
                float lean = tuft ? i == 0 ? 3 : 15 : (U(i, 6) - 0.5f) * 12;
                // Um die eigene Achse so gedreht, dass die Neigung nach außen zeigt
                var a = new ShroomAt(8 + MathF.Cos(rad) * away, 0, 8 + MathF.Sin(rad) * away, s, U(i, 4) * 360, lean * MathF.Sin(rad), -lean * MathF.Cos(rad), wide < 2.6f || i > 1);
                if (!far) Shroom(list, kind, look, a, k => U(20 + i, k));
                else if (tuft && i == 0)
                {
                    // das ganze Büschel als einer, so breit wie alle zusammen
                    var (x0, _, z0, x1, _, z1) = Bounds(BuildPatch(kind, variant, far: false));
                    ShroomFar(list, kind, look, new ShroomAt((x0 + x1) * 8, 0, (z0 + z1) * 8, s, 0, 0, 0, true), stem: true, MathF.Min(x1 - x0, z1 - z0) * 8 / wide);
                }
                else if (!tuft && i < 2) ShroomFar(list, kind, look, a, stem: i == 0);
            }
            return list;
        }
        for (int i = 0; i < count; i++)
        {
            float s = i == 0 ? first : (look.Shape == ShroomShape.Ball ? 0.4f : 0.52f) + U(i, 0) * (look.Shape == ShroomShape.Ball ? 0.14f : 0.3f);
            // der große steht nahe der Mitte, die kleinen dicht um ihn, die Hüte berühren sich gerade
            float away = count == 1 ? 1.2f : i == 0 ? look.Cap * 0.35f : MathF.Min(look.Cap * (first * 0.65f + s * 0.8f), 7.4f - look.Cap * s * 0.8f);
            float at = (round + (i == 0 ? 180 : (i - 1) * 300f / MathF.Max(count - 1, 1) + (U(i, 2) - 0.5f) * 30)) * MathF.PI / 180;
            float bend = look.Shape is ShroomShape.Ball ? 6 : 14;
            var a = new ShroomAt(8 + MathF.Cos(at) * away, 0, 8 + MathF.Sin(at) * away, s, U(i, 4) * 360, 0, (U(i, 6) - 0.5f) * bend, i > 0);
            if (!far) Shroom(list, kind, look, a, k => U(20 + i, k));
            else if (i == 0) ShroomFar(list, kind, look, a, stem: true);
        }
        return list;
    }

    /// <summary>Ein Pilz aus der Ferne: ein Quader für den Hut (um <paramref name="spread"/> breiter) und einer für das, was darunter steht (<paramref name="stem"/>).</summary>
    private static void ShroomFar(List<ModelBox> list, Mushroom kind, ShroomLook look, ShroomAt a, bool stem, float spread = 1)
    {
        float r = look.Cap, d = look.Dome, h = look.Stem;
        int cap = ShroomParts.Cap(kind), stalk = look.Stalk == ShroomStalk.None ? cap : ShroomParts.Stalk(look.Stalk);
        // wie breit der Hut im Mittel ist, von wo bis wo er reicht; wie breit das darunter
        var (wide, low, high, foot, tile) = look.Shape switch
        {
            ShroomShape.Ball => (0.9f, -0.3f, d, 0f, cap),
            ShroomShape.Egg => (0.88f, d * 0.34f, d * 0.95f, r, stalk),
            ShroomShape.Lump => (0.88f, (h + d) * 0.5f, (h + d) * 0.95f, r * 0.62f, cap),
            ShroomShape.Trumpet => (0.86f, h * 0.8f, h + d * 0.4f, r * 0.4f, ShroomParts.Under(look.Under)),
            ShroomShape.Funnel => (0.86f, h * 0.7f, h + d, r * 0.4f, stalk),
            ShroomShape.Cone or ShroomShape.Bell => (0.7f, h, h + d * 0.8f, look.Thick, stalk),
            ShroomShape.Saddle => (0.78f, h - d * 0.35f, h + d * 0.6f, look.Thick * 1.2f, stalk),
            ShroomShape.Cushion => (0.86f, h, h + d * 0.9f, look.Thick * 1.25f, stalk),
            _ => (0.86f, h, h + d * 0.9f, look.Thick, stalk),
        };
        float w = r * wide * spread;
        list.Add(OverCap(ShroomBox(a, -w, low, -w, w, high, w, cap, HideFoot), a, r * spread, 0));
        if (stem && foot > 0) StemStep(list, a, MathF.Max(low, 1), foot * MathF.Min(spread, 1.4f), -0.3f, low, tile, false, HideTop | HideFoot);
    }

    /// <summary>Für Hand, Fach, Boden und Topf, als ein Stück, an dem nichts lose schwebt: ein großer und ein kleiner, Fächer als Büschel, wie man es vom Stamm schneidet.</summary>
    private static List<ModelBox> ShroomBunch(ushort id)
    {
        var kind = Mushrooms.Of(id)!;
        var look = ShroomLooks.Of(kind);
        var list = new List<ModelBox>();
        float U(int part, int k) => (float)Gen.Hashing.Unit(77, part, k, kind.Index);
        if (look.Shape == ShroomShape.Shelves) ShroomCut(list, kind, look, U);
        else if (kind.OnTrunk && look.Shape is not (ShroomShape.Button or ShroomShape.Bell)) OnBark(list, kind, look, 1, U, far: false);
        else
        {
            // die zierlichen etwas größer, damit man sie im Fach erkennt
            bool slight = look.Cap < 1.85f;
            float s = slight ? MathF.Min(1.7f, 12.6f / (look.Stem + look.Dome)) : 1.15f, by = MathF.Max(look.Cap, 1.8f);
            // Der kleine stößt mit dem Hut an den großen; was in Büscheln wächst, kommt wie am Boden aus einem Fuß und strebt auseinander
            bool joined = look.Group == ShroomGroup.Tuft;
            Shroom(list, kind, look, new(8, 0, 8, s, 20, 0, joined ? 5 : -4, slight), k => U(1, k));
            if (joined) by = look.Thick * s * 0.9f;
            if (look.Shape != ShroomShape.Ball || look.Cap < 4) Shroom(list, kind, look, new(8 + by * 1.25f, 0, 8 + by * 0.75f, s * 0.64f, 55, 0, joined ? -16 : 8, true), k => U(2, k));
        }
        var (x0, y0, z0, x1, y1, z1) = Bounds(list);
        // die breitesten etwas kleiner, damit sie ins Fach passen; die Kacheln schrumpfen mit
        float k = 14.2f / 16 / MathF.Max(x1 - x0, MathF.Max(y1 - y0, z1 - z0));
        if (k < 1)
        {
            for (int i = 0; i < list.Count; i++)
            {
                var b = list[i];
                list[i] = b with
                {
                    X0 = b.X0 * k, X1 = b.X1 * k, Y0 = b.Y0 * k, Y1 = b.Y1 * k, Z0 = b.Z0 * k, Z1 = b.Z1 * k, Ox = b.Ox * k, Oy = b.Oy * k, Oz = b.Oz * k,
                    Zoom = b.Zoom / k, SideV = b.SideV + b.Zoom * (1 - 1 / k),
                };
            }
            (x0, y0, z0, x1, y1, z1) = (x0 * k, y0 * k, z0 * k, x1 * k, y1 * k, z1 * k);
        }
        float dx = 8 - (x0 + x1) * 8, dy = 8 - (y0 + y1) * 8, dz = 8 - (z0 + z1) * 8;
        return [.. list.Select(b => b with
        {
            X0 = b.X0 + dx, X1 = b.X1 + dx, Y0 = b.Y0 + dy, Y1 = b.Y1 + dy, Z0 = b.Z0 + dz, Z1 = b.Z1 + dz, Ox = b.Ox + dx, Oy = b.Oy + dy, Oz = b.Oz + dz,
            Du = b.Du - b.Zoom * dx / 16, Dv = b.Dv - b.Zoom * dz / 16, SideV = b.SideV + b.Zoom * (dy + dz) / 16, // die Kachel wandert mit
        })];
    }

    /// <summary>
    /// Fächer, wie man sie im Stück vom Stamm schneidet: dicht übereinander und seitlich versetzt, der unterste am größten, hinten alle aus einem gemeinsamen Ansatz gewachsen.
    /// </summary>
    private static void ShroomCut(List<ModelBox> list, Mushroom kind, ShroomLook look, Func<int, int, float> u)
    {
        int cap = ShroomParts.Cap(kind), under = ShroomParts.Under(look.Under), count = System.Math.Min(3, look.Most);
        float side = u(0, 9) < 0.5f ? 1 : -1, y = 4, top = y;
        for (int i = 0; i < count; i++)
        {
            float s = 1.1f - 0.17f * i + u(i, 0) * 0.08f, aside = side * (i % 2 == 0 ? 1 : -1);
            ShroomShelf(list, look, new(8 + aside * look.Cap * (0.16f + u(i, 1) * 0.1f), y, look.Stem * s * 0.8f, s, aside * (9 + u(i, 3) * 8), 0, 0, false), i, cap, under, u);
            top = y + look.Dome * s;
            y = top + 1.15f + look.Tilt * 0.012f; // Platz für die Poren des nächsten und ein Spalt
        }
        // der Ansatz: das Fleisch der Unterseite, vorn rund, nach oben und unten schmaler; bei Fächern mit Stiel ein Stück Stiel, das sich gabelt
        bool stalk = look.Stem > 0;
        float half = stalk ? look.Thick * 1.4f : look.Cap * 0.5f, depth = stalk ? look.Stem * 0.42f : look.Cap * 0.42f, mid = 4 + (top - 4) * 0.55f;
        var root = new ShroomAt(8, 0, 0, 1, 0, 0, 0, false);
        foreach (var (x, z, low, high) in (ReadOnlySpan<(float, float, float, float)>)[(1, 0.6f, 3.4f, mid), (0.66f, 1, 3.4f, mid), (0.8f, 0.55f, mid, top - 0.3f), (0.5f, 0.9f, mid, top - 0.3f), (0.62f, 0.62f, 2.7f, 3.4f)])
            list.Add(OverCap(ShroomBox(root, -half * x, low, -0.4f, half * x, high, depth * z, stalk ? cap : under), root, look.Cap, 0));
    }

    /// <summary>Ein Pilz: Fuß, Größe, Drehung und Neigung (Grad um seinen Fuß); die kleinen haben weniger Teile.</summary>
    private readonly record struct ShroomAt(float X, float Y, float Z, float S, float Turn, float LeanX, float LeanZ, bool Small);

    private const int HideTop = 1, HideFoot = 2;

    private static ModelBox ShroomBox(in ShroomAt a, float x0, float y0, float z0, float x1, float y1, float z1, int tile, int hide = 0, int top = -1, int grain = -1) =>
        new(a.X + x0 * a.S, a.Y + y0 * a.S, a.Z + z0 * a.S, a.X + x1 * a.S, a.Y + y1 * a.S, a.Z + z1 * a.S, tile, -1, a.LeanX, a.Turn, a.LeanZ, a.X, a.Y, a.Z, TopTile: top, Hide: hide, Grain: grain,
            Du: 0.5f - a.X / 16, Dv: 0.5f - a.Z / 16);

    /// <summary>Legt die Kachel über den ganzen Hut mit dem halben Durchmesser <paramref name="cap"/>; die Seiten zeigen, was ab <paramref name="edge"/> nach außen folgt.</summary>
    private static ModelBox OverCap(ModelBox b, in ShroomAt a, float cap, float edge)
    {
        float zoom = 8 / (cap * a.S), dv = 0.5f - zoom * a.Z / 16;
        return b with { Zoom = zoom, Du = 0.5f - zoom * a.X / 16, Dv = dv, SideV = 0.5f + edge / (2 * cap) - zoom * (1 - b.Y1 / 16) - dv };
    }

    /// <summary>
    /// Eine Stufe des Huts, von oben gesehen rund aus drei (fein), zwei (gekreuzt) oder einem Quader. Alle Stufen eines Huts liegen gleich gedreht und werden nach oben schmaler, so
    /// ergeben sie eine Wölbung und keinen Stapel. An den Seiten ist die Haut überall wie auf dem Hut, nur am Saum (<paramref name="rim"/>) wie an seinem äußersten Rand.
    /// </summary>
    private static void HatStep(List<ModelBox> list, in ShroomAt a, float cap, float r, float y0, float y1, int tile, int parts, int hide = HideFoot, bool rim = false)
    {
        ReadOnlySpan<(float X, float Z)> plan = parts switch { 1 => [(0.9f, 0.9f)], 2 => [(1, 0.62f), (0.62f, 1)], _ => [(1, 0.42f), (0.78f, 0.78f), (0.42f, 1)] };
        foreach (var (x, z) in plan) list.Add(OverCap(ShroomBox(a, -r * x, y0, -r * z, r * x, y1, r * z, tile, hide), a, cap, rim ? cap : 0));
    }

    /// <summary>
    /// Ein Hut (oder eine Kugel) aus Stufen von unten nach oben: wie breit (Anteil des Huts) und bis zu welchem Anteil seiner Höhe. Was am kleinen Pilz dünner als ein halber Bildpunkt
    /// würde, geht in der Stufe darüber auf. Unterseiten gibt es nur, wo eine Stufe über die darunter hinausragt.
    /// </summary>
    private static void Hat(List<ModelBox> list, in ShroomAt a, float r, float h, float d, int cap, bool rim, ReadOnlySpan<(float Wide, float To)> steps)
    {
        float y = h, below = 0;
        for (int i = 0; i < steps.Length; i++)
        {
            bool last = i == steps.Length - 1;
            float y1 = h + d * steps[i].To, w = r * steps[i].Wide, thin = (i == 0 && !a.Small ? 0.9f : 0.72f) / a.S; // Separate rückt die Quader einer Stufe auseinander
            if (i == 0 || last) y1 = MathF.Max(y1, y + thin);
            else if (y1 - y < thin) continue;
            HatStep(list, a, r, w, y, y1, cap, w * a.S > 2.7f && !a.Small ? 3 : w * a.S > 1.25f ? 2 : 1, w > below && y > 0 ? 0 : HideFoot, rim && i == 0);
            (y, below) = (y1, w);
        }
    }

    /// <summary>Die Unterseite: eine Platte, die unter dem Hut hervorschaut.</summary>
    private static void Below(List<ModelBox> list, in ShroomAt a, float r, float h, int under, float wide = 0.72f)
    {
        float w = r * wide, thick = MathF.Max(0.65f, 0.7f / a.S);
        list.Add(OverCap(ShroomBox(a, -w, h - thick, -w, w, h, w, under, HideTop), a, r, r * 0.55f));
    }

    /// <summary>Ring und Hülle am Stiel der übrigen Arten.</summary>
    private static void StemExtras(List<ModelBox> list, in ShroomAt a, ShroomLook look, int stalk)
    {
        float h = look.Stem, t = look.Thick;
        if (look.Ring && t * a.S > 0.3f) StemStep(list, a, h, t * 1.75f, h * 0.62f, h * 0.62f + MathF.Max(h * 0.1f, 0.72f / a.S), stalk, !a.Small, 0);
        if (!look.Cup) return;
        StemStep(list, a, h, t * 2.3f, -0.3f, h * 0.15f, ShroomParts.Stalk(ShroomStalk.White), !a.Small, 0);
        StemStep(list, a, h, t * 1.8f, h * 0.15f, h * 0.26f, ShroomParts.Stalk(ShroomStalk.White), false, 0);
    }

    /// <summary>Ein Stück Stiel: Die Kachel liegt einmal über der ganzen Höhe <paramref name="h"/>, unten der Fuß, oben unter dem Hut.</summary>
    private static void StemStep(List<ModelBox> list, in ShroomAt a, float h, float r, float y0, float y1, int tile, bool round, int hide = HideFoot)
    {
        float zoom = 16 / (h * a.S), dv = -zoom * (1 - (a.Y + h * a.S) / 16), k = round ? 0.62f : 1;
        ModelBox Part(ModelBox b, in ShroomAt at) => b with { Zoom = zoom, Du = 0.5f - zoom * at.X / 16, Dv = dv };
        list.Add(Part(ShroomBox(a, -r, y0, -r * k, r, y1, r * k, tile, hide), a));
        if (round) list.Add(Part(ShroomBox(a, -r * k, y0, -r, r * k, y1, r, tile, hide), a));
    }

    private static void Shroom(List<ModelBox> list, Mushroom kind, ShroomLook look, ShroomAt a, Func<int, float> u)
    {
        int cap = ShroomParts.Cap(kind), under = ShroomParts.Under(look.Under), stalk = ShroomParts.Stalk(look.Stalk);
        float r = look.Cap, d = look.Dome, h = look.Stem, t = look.Thick;
        switch (look.Shape)
        {
            case ShroomShape.Dome:
                StemStep(list, a, h, t, -0.3f, h, stalk, false, HideTop | HideFoot);
                if (look.Bulb) // rundliche Knolle
                {
                    StemStep(list, a, h, t * 1.6f, -0.3f, h * 0.18f, stalk, !a.Small);
                    if (!a.Small) StemStep(list, a, h, t * 1.28f, h * 0.18f, h * 0.27f, stalk, false);
                }
                if (look.Ring && !a.Small) StemStep(list, a, h, t * 1.7f, h * 0.6f, h * 0.72f, stalk, true, 0);
                if (look.Cup) StemExtras(list, a, look with { Ring = false }, stalk);
                list.Add(OverCap(ShroomBox(a, -r * 0.74f, h - 0.65f, -r * 0.74f, r * 0.74f, h, r * 0.74f, under, HideTop), a, r, r * 0.6f));
                HatStep(list, a, r, r, h, h + d * 0.32f, cap, a.Small ? 2 : 3, 0);
                HatStep(list, a, r, r * 0.88f, h + d * 0.32f, h + d * 0.6f, cap, 2);
                HatStep(list, a, r, r * 0.68f, h + d * 0.6f, h + d * (a.Small ? 0.92f : 0.83f), cap, a.Small ? 1 : 2);
                if (!a.Small) HatStep(list, a, r, r * 0.42f, h + d * 0.83f, h + d, cap, 1);
                if (look.Bit == ShroomBit.Wart) Warts(list, a, r, d, h, ShroomParts.Bit(ShroomBit.Wart), u);
                break;
            case ShroomShape.Shield:
                StemStep(list, a, h, t, -0.3f, h, stalk, !a.Small, HideTop | HideFoot);
                Below(list, a, r, h, under);
                Hat(list, a, r, h, d, cap, false, [(1, 0.34f), (0.92f, 0.66f), (0.72f, 0.86f), (0.42f, 1)]);
                break;
            case ShroomShape.Dish:
            {
                StemStep(list, a, h, t, -0.3f, h, stalk, !a.Small, HideTop | HideFoot);
                Below(list, a, r, h, under);
                // die Mitte liegt tiefer als der Rand: ein Boden und darum vier Leisten
                float low = h + d * 0.62f, high = MathF.Max(h + d, low + 0.55f / a.S), w = r * 0.86f, b = r * 0.5f;
                HatStep(list, a, r, r, h, low, cap, a.Small ? 2 : 3, 0, rim: true);
                foreach (var (x0, z0, x1, z1) in (ReadOnlySpan<(float, float, float, float)>)[(-b, -w, b, -b), (-b, b, b, w), (-w, -b, -b, b), (b, -b, w, b)])
                    list.Add(OverCap(ShroomBox(a, x0, low, z0, x1, high, z1, cap, HideFoot), a, r, r));
                break;
            }
            case ShroomShape.Cone:
                StemStep(list, a, h, t, -0.3f, h, stalk, false, HideTop | HideFoot);
                StemExtras(list, a, look, stalk);
                Below(list, a, r, h, under);
                Hat(list, a, r, h, d, cap, true, [(1, 0.18f), (0.82f, 0.38f), (0.62f, 0.58f), (0.42f, 0.79f), (0.22f, 1)]);
                break;
            case ShroomShape.Bell:
                StemStep(list, a, h, t, -0.3f, h, stalk, false, HideTop | HideFoot);
                StemExtras(list, a, look, stalk);
                Below(list, a, r, h, under);
                Hat(list, a, r, h, d, cap, true, [(1, 0.26f), (0.94f, 0.55f), (0.74f, 0.82f), (0.42f, 1)]);
                break;
            case ShroomShape.Button:
                StemStep(list, a, h, t, -0.3f, h, stalk, false, HideTop | HideFoot);
                StemExtras(list, a, look, stalk);
                Below(list, a, r, h, under, 0.86f);
                Hat(list, a, r, h, d, cap, look.Skin == ShroomSkin.PaleRim, [(1, 0.48f), (0.84f, 0.8f), (0.5f, 1)]);
                break;
            case ShroomShape.Wavy:
            {
                StemStep(list, a, h, t, -0.3f, h, stalk, false, HideTop | HideFoot);
                Below(list, a, r, h, under);
                // eine flache Scheibe; darauf und darunter Ränder, gegenüber gleich, über Eck einmal hoch und einmal tief
                float edge = MathF.Max(d * 0.5f, 0.72f / a.S), w = r * 0.56f;
                HatStep(list, a, r, r * 0.86f, h, h + edge, cap, 2, 0);
                HatStep(list, a, r, r * 0.4f, h + edge, h + edge + 0.55f / a.S, cap, 1);
                foreach (float s in (ReadOnlySpan<float>)[-1, 1])
                {
                    float x = r * 0.62f * s, z = r * 0.62f * s, far = r * s;
                    list.Add(OverCap(ShroomBox(a, -w, h + edge * 0.7f, MathF.Min(z, far), w * 0.8f, h + edge * 1.8f, MathF.Max(z, far), cap), a, r, r));
                    list.Add(OverCap(ShroomBox(a, MathF.Min(x, far), h - edge * 0.75f, -w * 0.8f, MathF.Max(x, far), h + edge * 0.35f, w, cap), a, r, r));
                }
                break;
            }
            case ShroomShape.Trumpet:
            {
                // unten ein dünnes Rohr, das sich in drei Stufen öffnet; oben hängt der Rand nach außen, in der Mitte ist es schwarz
                StemStep(list, a, h, t, -0.3f, h * 0.36f, stalk, false, HideTop | HideFoot);
                StemStep(list, a, h, r * 0.42f, h * 0.36f, h * 0.62f, under, !a.Small, 0);
                float brim = MathF.Min(h * 0.86f, h - 0.85f / a.S);
                StemStep(list, a, h, r * 0.6f, h * 0.62f, brim, under, !a.Small, 0);
                HatStep(list, a, r, r * 0.7f, brim, h, cap, 2, 0);
                float rim = MathF.Max(d, 0.72f / a.S);
                for (int i = 0; i < 4; i++)
                {
                    float x0 = i < 2 ? -r * 0.62f : i == 2 ? -r : r * 0.44f, x1 = i < 2 ? r * 0.62f : i == 2 ? -r * 0.44f : r, z0 = i == 0 ? -r : i == 1 ? r * 0.44f : -r * 0.62f, z1 = i == 0 ? -r * 0.44f : i == 1 ? r : r * 0.62f;
                    float y = h - rim * 0.35f + (i - 1.5f) * 0.16f / a.S; // jede Seite anders hoch, sonst lägen ihre Flächen in einer Ebene
                    list.Add(OverCap(ShroomBox(a, x0, y, z0, x1, y + rim, z1, cap), a, r, r * 0.9f));
                }
                break;
            }
            case ShroomShape.Saddle:
            {
                // geripptes Rohr: ein Kern und vier Leisten
                StemStep(list, a, h, t, -0.3f, h, stalk, false, HideTop | HideFoot);
                if (!a.Small)
                    foreach (var (x, z) in (ReadOnlySpan<(float, float)>)[(1.35f, 0.4f), (0.4f, 1.35f)])
                        list.Add(ShroomBox(a, -t * x, -0.3f, -t * z, t * x, h * 0.85f, t * z, stalk, HideFoot));
                // zwei Lappen hängen links und rechts herab, der Sattel dazwischen ist an beiden Enden hochgezogen
                float w = r * 0.62f, top = h + d * 0.35f, edge = MathF.Max(0.85f, 0.72f / a.S);
                list.Add(OverCap(ShroomBox(a, -r * 0.5f, h - d * 0.1f, -w, r * 0.5f, top, w, cap), a, r, 0));
                for (int side = -1; side <= 1; side += 2)
                {
                    list.Add(OverCap(ShroomBox(a, side < 0 ? -r : r - edge * 1.2f, h - d * (side < 0 ? 0.62f : 0.45f), -w * 0.9f, side < 0 ? -r + edge * 1.2f : r, top + 0.2f, w * 0.9f, cap), a, r, r));
                    list.Add(OverCap(ShroomBox(a, side < 0 ? -r + edge : r * 0.45f, top - d * 0.14f, -w * 0.8f, side < 0 ? -r * 0.45f : r - edge, top + d * 0.2f, w * 0.8f, cap), a, r, r * 0.5f));
                    list.Add(OverCap(ShroomBox(a, -r * 0.42f, top - 0.1f, side < 0 ? -w * 1.12f : w * 0.4f, r * 0.42f, top + d * 0.5f, side < 0 ? -w * 0.4f : w * 1.12f, cap), a, r, r * 0.4f));
                }
                break;
            }
            case ShroomShape.Egg:
            {
                int cup = stalk;
                HatStep(list, a, r, r * 0.92f, -0.3f, d * 0.16f, cup, 2);
                HatStep(list, a, r, r * 1.14f, d * 0.16f, d * 0.36f, cup, a.Small ? 2 : 3, 0);
                Hat(list, a, r, d * 0.34f, d * 0.66f, cap, false, [(0.92f, 0.34f), (0.98f, 0.6f), (0.84f, 0.82f), (0.58f, 1)]);
                break;
            }
            case ShroomShape.Lump:
            {
                // jede Lage etwas anders verschoben, oben Buckel
                float y = -0.3f, all = h + d;
                ReadOnlySpan<(float Wide, float To)> steps = [(t / r, 0.22f), (t / r * 1.25f, 0.45f), (0.76f, 0.66f), (1, 0.84f), (0.88f, 0.93f)];
                for (int i = 0; i < steps.Length; i++)
                {
                    float w = r * steps[i].Wide, y1 = all * steps[i].To, x = i == 0 ? 0 : (u(i) - 0.5f) * r * 0.24f, z = i == 0 ? 0 : (u(i + 5) - 0.5f) * r * 0.24f;
                    if ((y1 - y) * a.S < 0.72f) y1 = y + 0.72f / a.S;
                    foreach (var (kx, kz) in (ReadOnlySpan<(float, float)>)(w * a.S > 1.6f ? [(1, 0.66f), (0.66f, 1)] : [(0.9f, 0.9f)]))
                        list.Add(OverCap(ShroomBox(a, x - w * kx, y, z - w * kz, x + w * kx, y1, z + w * kz, cap, i == 0 ? HideFoot : 0), a, r, 0));
                    y = y1;
                }
                int bumps = (a.Small ? 2 : 4) - (look.Bit == ShroomBit.None ? 0 : a.Small ? 2 : 1); // zwischen den Tropfen weniger
                for (int i = 0; i < bumps; i++)
                {
                    float at = (i * 90 + u(i + 10) * 50) * MathF.PI / 180, x = MathF.Cos(at) * r * 0.5f, z = MathF.Sin(at) * r * 0.5f, w = r * (0.24f + u(i + 14) * 0.1f);
                    list.Add(OverCap(ShroomBox(a, x - w, y - 0.2f, z - w, x + w, y + 0.55f / a.S + u(i + 18) * 0.7f, z + w, cap, HideFoot), a, r, 0));
                }
                break;
            }
            case ShroomShape.Cushion:
                // bauchiger Stiel
                StemStep(list, a, h, t * 1.2f, -0.3f, h * 0.16f, stalk, !a.Small);
                StemStep(list, a, h, t * 1.42f, h * 0.16f, h * 0.5f, stalk, !a.Small, 0);
                StemStep(list, a, h, t * 1.2f, h * 0.5f, h * 0.76f, stalk, !a.Small);
                StemStep(list, a, h, t, h * 0.76f, h, stalk, false, HideTop | HideFoot);
                list.Add(OverCap(ShroomBox(a, -r * 0.72f, h - 0.65f, -r * 0.72f, r * 0.72f, h, r * 0.72f, under, HideTop), a, r, r * 0.5f));
                float from = a.Small ? 0 : MathF.Max(0.2f, 0.65f / d);
                if (!a.Small) HatStep(list, a, r, r * 0.97f, h - 0.25f, h + d * from, cap, 3, 0, rim: true); // heller Saum
                Hat(list, a, r, h + d * from, d * (1 - from), cap, false, [(1, (0.43f - from) / (1 - from)), (0.91f, (0.67f - from) / (1 - from)), (0.74f, (0.86f - from) / (1 - from)), (0.48f, 1)]);
                break;
            case ShroomShape.Funnel:
            {
                // der Stiel geht ohne Absatz in den Trichter über
                StemStep(list, a, h, t, -0.3f, h * 0.5f, stalk, false, HideTop | HideFoot);
                HatStep(list, a, r, t * 1.35f, h * 0.45f, h * 0.68f, under, 1, HideTop);
                HatStep(list, a, r, r * 0.52f, h * 0.68f, h * 0.88f, under, a.Small ? 1 : 2, 0);
                HatStep(list, a, r, r * 0.62f, h * 0.86f, h + d * 0.6f, cap, a.Small ? 1 : 2); // die Mulde, unter den Lappen geschlossen
                int lobes = a.Small ? 5 : 6;
                float half = r * (a.Small ? 0.66f : 0.55f);
                for (int i = 0; i < lobes; i++) // der wellige Rand: Lappen, die sich seitlich überdecken und verschieden steil hochstehen
                    Lobe(list, a, i * 360f / lobes + (u(i) - 0.5f) * 8, 19 + i % 2 * 5 + u(i + 10) * 5, h * 0.9f, r * 0.25f, r * (0.94f + u(i + 20) * 0.14f), half, d, cap, under, r);
                break;
            }
            case ShroomShape.Comb:
            {
                StemStep(list, a, h, t * 1.12f, -0.3f, h * 0.45f, stalk, !a.Small);
                StemStep(list, a, h, t, h * 0.45f, h, stalk, false, HideTop | HideFoot);
                // spitz zulaufend; die Waben liegen einmal über der ganzen Höhe
                ReadOnlySpan<float> wide = [0.8f, 1, 0.93f, 0.76f, 0.52f, 0.28f], tall = [0.12f, 0.25f, 0.22f, 0.18f, 0.14f, 0.09f];
                float y = h - 0.4f, zoom = 16 / (d * a.S), dv = -zoom * (1 - (a.Y + (y + d) * a.S) / 16);
                for (int i = 0; i < wide.Length; i++)
                {
                    float w = r * wide[i], y1 = y + d * tall[i];
                    ModelBox Honey(ModelBox b, float x) => b with { Zoom = zoom, Du = 0.5f - zoom * x / 16, Dv = dv };
                    if (i is 0 or 5) list.Add(Honey(ShroomBox(a, -w, y, -w, w, y1, w, cap), a.X));
                    else
                    {
                        list.Add(Honey(ShroomBox(a, -w, y, -w * 0.6f, w, y1, w * 0.6f, cap), a.X));
                        list.Add(Honey(ShroomBox(a, -w * 0.6f, y, -w, w * 0.6f, y1, w, cap), a.X));
                    }
                    y = y1;
                }
                break;
            }
            case ShroomShape.Ball:
                Hat(list, a, r, -0.3f, d, cap, false, [(0.6f, 0.09f), (0.84f, 0.2f), (0.96f, 0.34f), (1, 0.61f), (0.93f, 0.77f), (0.78f, 0.9f), (0.5f, 1)]);
                break;
        }
        if (look.Bit is ShroomBit.RedDrop or ShroomBit.GoldDrop) Drops(list, a, look, u);
    }

    /// <summary>Tropfen: Rote treten oben und rings am Rand aus dem Klumpen, goldene hängen unter dem Hut.</summary>
    private static void Drops(List<ModelBox> list, in ShroomAt a, ShroomLook look, Func<int, float> u)
    {
        var at = a;
        float r = look.Cap, all = look.Stem + look.Dome;
        void Drop(float x, float y, float z, float half, float tall) => list.Add(ShroomBox(at, x - half, y, z - half, x + half, y + tall, z + half, ShroomParts.Bit(look.Bit)));
        if (look.Bit == ShroomBit.GoldDrop)
        {
            float half = MathF.Max(0.28f, 0.31f / a.S);
            for (int i = 0; i < (a.Small ? 2 : 4); i++)
            {
                float turn = (i * (a.Small ? 180 : 90) + u(i + 60) * 30) * MathF.PI / 180;
                Drop(MathF.Cos(turn) * r * 0.7f, look.Stem - half * 3.4f, MathF.Sin(turn) * r * 0.7f, half, half * 2.4f);
            }
            return;
        }
        for (int i = 0; i < (a.Small ? 2 : 7); i++)
        {
            float turn = (i * 137.5f + u(i + 60) * 30) * MathF.PI / 180, away = r * (a.Small ? 0.5f : 0.16f + 0.1f * i), half = MathF.Max(0.4f + 0.2f * u(i + 70), 0.45f / a.S);
            Drop(MathF.Cos(turn) * away, all * 0.93f - 0.2f, MathF.Sin(turn) * away, half, half * 1.5f + 0.2f);
        }
        // am Rand sitzen sie an der breitesten Lage; sie liegt so verschoben, wie der Klumpen sie gebaut hat
        float shiftX = (u(3) - 0.5f) * r * 0.24f, shiftZ = (u(8) - 0.5f) * r * 0.24f;
        for (int i = 0; i < (a.Small ? 1 : 7); i++)
        {
            int side = i & 3;
            float along = (i < 4 ? -0.3f : 0.26f) * r + (u(i + 80) - 0.5f) * r * 0.3f, half = MathF.Max(0.42f + 0.18f * u(i + 90), 0.45f / a.S), face = (side < 2 ? 1 : -1) * r, y = all * (0.68f + 0.06f * (i % 3));
            Drop(shiftX + ((side & 1) == 0 ? face : along), y, shiftZ + ((side & 1) == 0 ? along : face), half, half * 2);
        }
    }

    /// <summary>Warzen: flache Schuppen auf den Stufen, auf dem Scheitel und an der Seite des Rands, dort wo der Hut frei liegt.</summary>
    private static void Warts(List<ModelBox> list, in ShroomAt a, float r, float d, float h, int tile, Func<int, float> u)
    {
        var at = a;
        int n = 0;
        float Wide(float half) => MathF.Max(half, 0.42f); // schmaler flimmert es am kleinen Pilz
        void Flat(float angle, float away, float y, float size)
        {
            float rad = angle * MathF.PI / 180, x = MathF.Cos(rad) * away, z = MathF.Sin(rad) * away, w = Wide(size * (0.8f + 0.4f * u(n))), l = Wide(size * (0.8f + 0.4f * u(n + 30)));
            list.Add(ShroomBox(at, x - w, y - 0.38f, z - l, x + w, y + 0.32f, z + l, tile, HideFoot));
            n++;
        }
        if (!a.Small) Flat(u(90) * 360, r * 0.08f, h + d, r * 0.13f);
        int rings = a.Small ? 2 : 3;
        float start = u(91) * 90;
        for (int i = 0; i < rings; i++) Flat(start + i * 360f / rings + (u(i + 40) - 0.5f) * 30, r * 0.54f, h + d * (a.Small ? 0.92f : 0.83f), r * 0.1f);
        for (int i = 0; i < (a.Small ? 1 : 3); i++) Flat(start + 40 + i * 120f + (u(i + 50) - 0.5f) * 24, r * 0.77f, h + d * 0.6f, r * 0.1f);
        if (!a.Small) Flat(start + 15 + (u(60) - 0.5f) * 24, r * 0.93f, h + d * 0.32f, r * 0.085f);
        for (int side = 0; side < 4; side++) // an den Seiten des Rands und der Stufe darüber, je Seite an anderer Stelle
            for (int k = 0; k < (a.Small ? 1 : 2); k++)
            {
                if (side != 1 && (a.Small || k == 1)) continue;
                float face = k == 0 ? r : r * 0.88f, along = (k == 0 ? -0.14f : 0.15f) * r + (u(side * 2 + k + 70) - 0.5f) * r * 0.36f, w = Wide(r * 0.09f), y = h + d * (k == 0 ? 0.16f : 0.46f), e = Wide(d * 0.085f);
                list.Add((side & 1) == 0
                    ? ShroomBox(at, along - w, y - e, side == 0 ? face - 0.35f : -face - 0.25f, along + w, y + e, side == 0 ? face + 0.25f : -face + 0.35f, tile)
                    : ShroomBox(at, side == 1 ? face - 0.35f : -face - 0.25f, y - e, along - w, side == 1 ? face + 0.25f : -face + 0.35f, y + e, along + w, tile));
            }
    }

    /// <summary>
    /// Ein Lappen, der vom Punkt in der Höhe <paramref name="y"/> um <paramref name="up"/> Grad ansteigend nach außen reicht, in Richtung <paramref name="angle"/>. Gedreht wird
    /// um den Fuß des Pilzes; der Lappen liegt deshalb vorher so, dass er danach an seinem Platz ist.
    /// </summary>
    private static void Lobe(List<ModelBox> list, in ShroomAt a, float angle, float up, float y, float from, float to, float half, float thick, int tile, int side, float cap)
    {
        var (s, c) = SinCos(-up);
        // Punkt (y, 0) vor der Drehung um X
        float py = y * c, pz = -y * s;
        var b = new ModelBox(a.X - half * a.S, a.Y + py * a.S, a.Z + (pz + from) * a.S, a.X + half * a.S, a.Y + (py + thick) * a.S, a.Z + (pz + to) * a.S, side, -1, -up, a.Turn + angle, a.LeanZ, a.X, a.Y, a.Z,
            TopTile: tile);
        float zoom = 8 / (cap * a.S), dv = 0.5f - zoom * (a.Z + pz * a.S) / 16;
        list.Add(b with { Zoom = zoom, Du = 0.5f - zoom * a.X / 16, Dv = dv, SideV = 0.99f - zoom * (1 - b.Y0 / 16) - dv });
    }

    /// <summary>Pilze an der Rinde bei z = 0.</summary>
    private static void OnBark(List<ModelBox> list, Mushroom kind, ShroomLook look, int count, Func<int, int, float> u, bool far)
    {
        int cap = ShroomParts.Cap(kind), under = ShroomParts.Under(look.Under);
        float side = u(0, 9) < 0.5f ? 1 : -1, step = 11.5f / count;
        switch (look.Shape)
        {
            case ShroomShape.Shelves:
                ShroomShelves(list, look, count, cap, under, u, far);
                break;
            case ShroomShape.Hoof:
                for (int i = 0; i < count; i++)
                {
                    float s = (i == 0 ? 1.05f : 0.55f + u(i, 0) * 0.2f) * (0.92f + u(i, 4) * 0.16f), x = i == 0 ? 8 + side * u(0, 1) * 1.6f : 8 - side * (i == 1 ? 3.6f : -3.8f), y = i == 0 ? 4.5f + u(0, 2) * 2 : i == 1 ? 11 : 1.2f;
                    var a = new ShroomAt(x, y, 0, s, 0, 0, 0, i > 0);
                    if (far)
                    {
                        list.Add(OverCap(ShroomBox(a, -look.Cap * 0.8f, 0, -0.4f, look.Cap * 0.8f, look.Dome * (i == 0 ? 0.55f : 0.85f), look.Cap * 0.85f, cap), a, look.Cap * 3, look.Cap * 1.5f));
                        if (i == 0) list.Add(OverCap(ShroomBox(a, -look.Cap * 0.6f, look.Dome * 0.55f, -0.4f, look.Cap * 0.6f, look.Dome * 0.95f, look.Cap * 0.6f, cap, HideFoot), a, look.Cap * 3, look.Cap));
                        if (i == 1) break;
                        continue;
                    }
                    // nach unten breiter und weiter vor: eine Wulst je Jahr, jede zeigt einen anderen Ring
                    ReadOnlySpan<(float Wide, float To)> bands = [(0.96f, 0.16f), (1, 0.38f), (0.9f, 0.6f), (0.74f, 0.81f), (0.5f, 1)];
                    float low = 0;
                    for (int k = 0; k < bands.Length; k++)
                    {
                        float w = look.Cap * bands[k].Wide, high = look.Dome * bands[k].To;
                        foreach (var (kx, kz) in (ReadOnlySpan<(float, float)>)[(1, 0.62f), (0.7f, 1)])
                            list.Add(OverCap(ShroomBox(a, -w * kx, low, -0.4f, w * kx, high, w * kz * 1.05f, cap, k == 0 ? 0 : HideFoot), a, look.Cap * 3, look.Cap * 3 * (k switch { 0 => 0.9f, 1 => 0.65f, 2 => 0.46f, 3 => 0.28f, _ => 0.09f })));
                        low = high;
                    }
                }
                break;
            case ShroomShape.Tongue:
                for (int i = 0; i < count; i++)
                {
                    float s = (i == 0 ? 0.96f : 0.6f) + u(i, 1) * 0.16f, r = look.Cap, d = look.Dome;
                    var a = new ShroomAt(8 + side * (i == 0 ? 0.4f + u(i, 2) * 1.2f : -2.6f), i == 0 ? 7.5f : 2.4f, 0, s, (u(i, 3) - 0.5f) * 14, 0, 0, i > 0);
                    if (far)
                    {
                        list.Add(OverCap(ShroomBox(a, -r * 0.9f, d * -0.4f, -0.4f, r * 0.9f, d * 0.7f, r * 1.2f, cap), a, r * 1.5f, r * 0.5f));
                        continue;
                    }
                    // dick und fleischig, vorn abgerundet und leicht hängend
                    foreach (var (x, z, low, high) in (ReadOnlySpan<(float, float, float, float)>)[(0.46f, 0.5f, 0.5f, 1), (0.72f, 0.86f, 0.4f, 0.84f), (0.9f, 1.02f, -0.3f, 0.64f), (1, 0.78f, -0.3f, 0.44f), (0.72f, 1.34f, -0.36f, 0.48f), (0.48f, 1.52f, -0.42f, 0.28f)])
                        list.Add(OverCap(ShroomBox(a, -r * x, d * low, -0.4f, r * x, d * high, r * z, cap), a, r * 1.5f, r * 0.7f));
                    foreach (var (x, z) in (ReadOnlySpan<(float, float)>)[(0.86f, 0.9f), (0.6f, 1.24f)])
                        list.Add(OverCap(ShroomBox(a, -r * x, d * -0.62f, -0.4f, r * x, d * -0.36f, r * z, under, HideTop), a, r * 1.5f, 0));
                }
                break;
            case ShroomShape.Beard:
            {
                float s = 1 + u(0, 0) * 0.1f, r = look.Cap, d = look.Dome;
                var a = new ShroomAt(8 + side * u(0, 1), 8.4f, 0, s, 0, 0, 0, false);
                if (far)
                {
                    list.Add(ShroomBox(a, -r * 0.85f, 0.2f, -0.4f, r * 0.85f, 3.3f, r * 0.85f, cap));
                    list.Add(ShroomBox(a, -r * 0.7f, -d * 0.6f, -0.4f, r * 0.7f, 0.2f, r * 0.65f, cap, HideTop));
                    break;
                }
                // oben ein runder Leib, daran Vorhänge aus Stacheln, die vorderen am längsten
                foreach (var (x, z, low, high) in (ReadOnlySpan<(float, float, float, float)>)[(0.62f, 0.6f, 2.9f, 3.8f), (0.9f, 0.9f, 1.5f, 2.9f), (1, 1, 0.2f, 1.5f)])
                    foreach (var (kx, kz) in (ReadOnlySpan<(float, float)>)[(1, 0.66f), (0.7f, 1)])
                        list.Add(ShroomBox(a, -r * x * kx, low, -0.4f, r * x * kx, high, r * z * kz, cap));
                for (int k = 0; k < 17; k++)
                {
                    // auf drei Bögen: hinten breit, vorn schmal; jeder zweite kürzer, so bleiben Lücken
                    int row = k < 7 ? 0 : k < 13 ? 1 : 2, many = row == 0 ? 7 : row == 1 ? 6 : 4, at = k - (row == 0 ? 0 : row == 1 ? 7 : 13);
                    float x = (at / (many - 1f) * 2 - 1) * r * (row == 0 ? 0.92f : row == 1 ? 0.8f : 0.5f), z = r * (row == 0 ? 0.22f : row == 1 ? 0.6f : 0.9f), w = 0.34f + u(k, 20) * 0.08f;
                    float length = d * (0.62f + 0.3f * u(k, 30) + (at % 2 == 0 ? 0.12f : -0.1f)) * (1 - 0.3f * MathF.Abs(x) / r);
                    list.Add(ShroomBox(a, x - w, -length, z - w, x + w, 0.4f, z + w, cap, HideTop));
                }
                break;
            }
            default: // kleine Hüte auf Stielen, die aus der Rinde kommen und sich nach oben biegen
                int stalk = ShroomParts.Stalk(look.Stalk);
                for (int i = 0; i < count; i++)
                {
                    float s = 0.78f + u(i, 0) * 0.34f, w = look.Cap * s, t = MathF.Max(look.Thick, 0.4f / s);
                    float x = 8 + side * (i % 2 == 0 ? 1 : -1) * (0.9f + w * 0.55f + u(i, 1) * 1.7f), y = 1 + step * (i + 0.35f * u(i, 2)), z = w * 0.72f + 0.7f + u(i, 3) * 0.8f;
                    var a = new ShroomAt(x, y, z, s, u(i, 4) * 90, 4 + u(i, 5) * 8, 0, true);
                    if (far)
                    {
                        if (count <= 3 || i == 0 || i == count / 2 || i == count - 1) ShroomFar(list, kind, look, a, stem: false);
                        continue;
                    }
                    list.Add(ShroomBox(new(x, y, 0, s, 0, 0, 0, true), -t, -t * 1.6f, -0.4f, t, t * 0.6f, z / s + t, stalk));
                    Shroom(list, kind, look, a, k => u(40 + i, k));
                }
                break;
        }
    }

    /// <summary>Fächer übereinander an der Rinde bei z = 0, abwechselnd links und rechts, die unteren größer.</summary>
    private static void ShroomShelves(List<ModelBox> list, ShroomLook look, int count, int cap, int under, Func<int, int, float> u, bool far)
    {
        float side = u(0, 9) < 0.5f ? 1 : -1, step = 11.5f / count;
        for (int i = 0; i < count; i++)
        {
            float s = (1.12f - 0.45f * i / count) * (0.88f + u(i, 0) * 0.24f), r = look.Cap;
            float x = 8 + side * (i % 2 == 0 ? 1 : -1) * (1.2f + u(i, 1) * 2.2f), y = 2 + step * (i + 0.3f * u(i, 2)), stem = look.Stem * s;
            if (count == 1) (x, y) = (8 + side * u(i, 1), 5 + u(i, 2) * 3);
            if (r > 5) x = 8 + (x - 8) * 0.4f; // die ganz breiten bleiben am Stamm
            var a = new ShroomAt(x, y, stem, s, (u(i, 3) - 0.5f) * 16, 0, 0, false);
            if (far)
            {
                // je Fächer eine Platte, die ersten drei, dafür etwas höher
                float rise = look.Dome + MathF.Sin(look.Tilt * MathF.PI / 180) * r * 0.8f;
                if (i < 3) list.Add(OverCap(ShroomBox(a, -r * 0.92f, -0.5f, -0.4f - look.Stem, r * 0.92f, count > 3 ? rise * 1.3f : rise, r * 0.85f, cap), a, r, r * 0.6f));
                continue;
            }
            ShroomShelf(list, look, a, i, cap, under, u);
        }
    }

    /// <summary>Ein Fächer; <paramref name="a"/> ist die Mitte seiner geraden Hinterkante. Hat die Art einen Stiel an der Seite, reicht er von dort zurück bis z = 0.</summary>
    private static void ShroomShelf(List<ModelBox> list, ShroomLook look, in ShroomAt a, int i, int cap, int under, Func<int, int, float> u)
    {
        float r = look.Cap;
        if (a.Z > 0 && new ShroomAt(a.X, a.Y, 0, a.S, 0, 0, 0, false) is var bark) list.Add(OverCap(ShroomBox(bark, -look.Thick, -0.5f, -0.4f, look.Thick, look.Dome * 0.6f, a.Z / a.S + 0.3f, cap), bark, r * 1.2f, 0));
        // fünf Lappen nebeneinander geben einen halben Teller mit welligem Rand, darunter gleich die Poren
        float up = look.Tilt + u(i, 5) * 3, wave = look.Tilt > 20 ? 12 : 2;
        for (int k = 0; k < 5; k++)
            Lobe(list, a, -64 + 32 * k, up + u(i, 10 + k) * wave, 0.07f * (k % 2), -0.4f, r * (0.95f + u(i, 20 + k) * 0.12f), r * 0.3f, look.Dome, cap, cap, r);
        for (int k = 0; k < 3; k++) Lobe(list, a, -52 + 52 * k, up + wave * 0.4f, -0.62f, -0.2f, r * 0.84f, r * 0.42f, 0.75f, under, under, r);
    }
}
