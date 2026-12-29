using Selfcraft.Core.Content;
using Selfcraft.Core.World;
using Pack = Selfcraft.Core.Content.TimberworkPack;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Formen des Pakets Timberwork. Balken, Palisaden und Tapeten richten sich nach den Nachbarn (<see cref="RenderKind.Pipe"/>, die Maske kommt aus
/// <see cref="Pack.Mask"/>); Banner und Möbel stehen fest. Maße in Pixeln.
/// </summary>
public static partial class Models
{
    private static int Tw(int tile) => BlockRegistry.TileContent0 + ContentPacks.TileOffset(ContentId.Timberwork) + tile;

    internal static IReadOnlyList<ModelBox> TimberworkForm(ushort id, int mask) =>
        Pack.IsBeam(id) ? BeamShape(id, mask)
        : Pack.IsPalisade(id) ? PalisadeShape(id, mask)
        : CoverShape(id, mask);

    internal static IReadOnlyList<ModelBox>? TimberworkModel(ushort id) =>
        Pack.IsBanner(id) ? Separate(BannerShape(id))
        : Pack.IsTable(id) ? Separate(MarbleTableShape(Pack.TableMarble(id)))
        : Pack.IsChair(id) ? Separate(Facing(Pack.ChairLooks(id), PinkChairShape()))
        : null;

    /// <summary>Um die senkrechte Achse durch die Mitte gedreht (0 Norden, 1 Osten, 2 Süden, 3 Westen), die Kachel dreht mit.</summary>
    private static ModelBox[] TurnedAround(int facing, IReadOnlyList<ModelBox> parts) => [.. parts.Select(p => p with { RotY = -90 * facing, Ox = 8, Oz = 8 })];

    /// <summary>
    /// Ein Banner ist höher als ein Block: als Gegenstand nur das Tuch am Querholz, ohne Stange und Fuß, damit das Zeichen zu erkennen bleibt.
    /// Das Tuch ist 9 × 18 statt 12 × 24, die Kacheln werden entsprechend mitgenommen.
    /// </summary>
    private static IReadOnlyList<ModelBox>? TimberworkItem(ushort id)
    {
        if (!Pack.IsBanner(id)) return null;
        int upper = Tw(Pack.TileBanner + 2 * Pack.BannerDesign(id)), wood = Tw(Pack.TileBeamSide + 5), end = Tw(Pack.TileBeamEnd + 5);
        const float zoom = 12f / 9, left = 3.5f, top = 16.5f, half = 9;
        float du = 2f / 16 - left / 16 * zoom; // linke Kante des Tuchs auf die Spalte 4 der Kachel
        ModelBox Cloth(float y, int tile, float from) => // y: Oberkante, from: Zeile der Kachel an der Oberkante
            new(left, y - half, 7.7f, left + 9, y, 8.3f, tile, Zoom: zoom, Du: du, Dv: from - (1 - y / 16) * zoom);
        return
        [
            Cloth(top, upper, 0.25f), Cloth(top - half, upper + 1, 0),
            new(2.6f, 15.9f, 6.7f, 13.4f, 17.4f, 7.7f, wood, end, Grain: ModelBox.TurnedX),
        ];
    }

    // ---------------- Balken ----------------

    /// <summary>
    /// Kantholz mit gefasten Kanten: ein Kern und auf zwei Seiten je eine Leiste. Die drei überlappen sich nicht, sonst rückte
    /// <see cref="Separate"/> eine Stirnfläche ein und zwischen zwei Blöcken klaffte eine Ritze. Die Faser läuft längs der Achse
    /// <paramref name="axis"/> (0 X, 1 Y, 2 Z).
    /// </summary>
    private static void Timber(List<ModelBox> l, float x0, float y0, float z0, float x1, float y1, float z1, int axis, int side, int end, float shift)
    {
        const float c = 0.7f;
        int grain = axis switch { 0 => ModelBox.TurnedX, 2 => 1, _ => -1 };
        var a = new ModelBox(x0, y0, z0, x1, y1, z1, side, end, Grain: grain, Du: shift % 1, Dv: shift * 1.7f % 1);
        if (axis == 0)
        {
            l.Add(a with { Z0 = z0 + c, Z1 = z1 - c });
            l.Add(a with { Y0 = y0 + c, Y1 = y1 - c, Z1 = z0 + c, Hide = HideSouth });
            l.Add(a with { Y0 = y0 + c, Y1 = y1 - c, Z0 = z1 - c, Hide = HideNorth });
            return;
        }
        // stehend und längs Z: die Leisten links und rechts
        var rail = axis == 1 ? a with { Z0 = z0 + c, Z1 = z1 - c } : a with { Y0 = y0 + c, Y1 = y1 - c };
        l.Add(a with { X0 = x0 + c, X1 = x1 - c });
        l.Add(rail with { X1 = x0 + c, Hide = HideEast });
        l.Add(rail with { X0 = x1 - c, Hide = HideWest });
    }

    private static List<ModelBox> BeamShape(ushort id, int mask)
    {
        int wood = Pack.BeamWood(id), part = Pack.BeamPart(id);
        int side = Tw(Pack.TileBeamSide + wood), end = Tw(Pack.TileBeamEnd + wood);
        var l = new List<ModelBox>();
        if (part == Pack.Post)
        {
            Timber(l, 5, 0, 5, 11, (mask & Pack.MaskAbove) != 0 ? 26 : 16, 11, 1, side, end, 0);
            return l;
        }
        if (part is Pack.BeamX or Pack.BeamZ)
        {
            float y0 = (mask & Pack.MaskLow) != 0 ? 0 : 10, y1 = y0 + 6;
            float a = (mask & Pack.MaskBack) != 0 ? -5 : 0, b = (mask & Pack.MaskFront) != 0 ? 21 : 16;
            var beam = new List<ModelBox>();
            Timber(beam, a, y0, 5, b, y1, 11, 0, side, end, 0.3f);
            // Holznägel an den Zapfen, auf beiden Seiten
            float mid = (y0 + y1) / 2;
            foreach (var (on, x) in ((bool, float)[])[((mask & Pack.MaskBack) != 0, 1.2f), ((mask & Pack.MaskFront) != 0, 13.2f)])
                if (on) beam.Add(new(x, mid - 0.8f, 4.55f, x + 1.6f, mid + 0.8f, 11.45f, end, Du: 0.4f, Dv: 0.4f));
            if (part == Pack.BeamX) return beam;
            // längs Z dasselbe, um die Mitte gedreht: aus −X wird −Z
            foreach (var p in beam)
                l.Add(p with
                {
                    X0 = p.Z0, X1 = p.Z1, Z0 = p.X0, Z1 = p.X1, Grain = p.Grain == ModelBox.TurnedX ? 1 : p.Grain,
                    Hide = p.Hide & 3 | (p.Hide >> 2 & 3) << 4 | (p.Hide >> 4 & 3) << 2,
                });
            return l;
        }
        return BraceShape(part - Pack.Brace, mask, side, end);
    }

    /// <summary>
    /// Strebe: ein Kantholz schräg von unten hinten nach oben vorn, unten senkrecht am Pfosten und oben waagerecht am Balken abgeschnitten.
    /// Gebaut steigt sie nach Norden.
    /// </summary>
    private static List<ModelBox> BraceShape(int facing, int mask, int side, int end)
    {
        const float t = 4.4f;
        float low = (mask & Pack.MaskBack) != 0 ? 21 : 16, top = (mask & Pack.MaskAbove) != 0 ? 26 : 16;
        double angle = System.Math.Atan2(top, low), lowY = 0, upZ = 0;
        for (int i = 0; i < 6; i++)
        {
            lowY = t / 2 / System.Math.Cos(angle);
            upZ = t / 2 / System.Math.Sin(angle);
            angle = System.Math.Atan2(top - lowY, low - upZ);
        }
        double s = System.Math.Sin(angle), c = System.Math.Cos(angle);
        float length = (float)System.Math.Sqrt((top - lowY) * (top - lowY) + (low - upZ) * (low - upZ));
        float midY = (float)(lowY + top) / 2, off = (float)(low + upZ) / 2 - 8;
        float cy = midY + off * (float)s, cz = 8 + off * (float)c;
        var brace = new ModelBox(8 - t / 2, cy - t / 2, cz - length / 2, 8 + t / 2, cy + t / 2, cz + length / 2, side, end,
            RotX: (float)(angle * 180 / System.Math.PI), Oy: midY, Ox: 8, Oz: 8, Grain: 1, Du: 0.13f,
            Lean0: (float)(c / s), Lean1: -(float)(s / c));
        return [brace with { RotY = -90 * facing }];
    }

    // ---------------- Palisade ----------------

    private static List<ModelBox> PalisadeShape(ushort id, int mask)
    {
        int wood = Pack.PalisadeWood(id), k = System.Array.IndexOf(Pack.PalisadeWoods, wood);
        int bark = Pack.Woods[wood].Bark, tip = Tw(Pack.TileTip + k);
        bool above = (mask & Pack.MaskPalisadeAbove) != 0;
        int sides = mask & 15;
        const float step = 16f / 3;
        var l = new List<ModelBox>();
        var trunks = new List<(float X, float Z)> { (8, 8) };
        bool alongX = (sides & ~(Pack.MaskEast | Pack.MaskWest)) == 0, alongZ = sides != 0 && (sides & ~(Pack.MaskSouth | Pack.MaskNorth)) == 0;
        if (alongX) trunks.AddRange([(8 - step, 8), (8 + step, 8)]);
        else if (alongZ) trunks.AddRange([(8, 8 - step), (8, 8 + step)]);
        else
        {
            if ((sides & Pack.MaskEast) != 0) trunks.Add((8 + step, 8));
            if ((sides & Pack.MaskWest) != 0) trunks.Add((8 - step, 8));
            if ((sides & Pack.MaskSouth) != 0) trunks.Add((8, 8 + step));
            if ((sides & Pack.MaskNorth) != 0) trunks.Add((8, 8 - step));
        }
        foreach (var (x, z) in trunks)
        {
            int n = (int)(x * 0.4f + z * 0.7f); // je Stamm eigene Höhe und eigener Ausschnitt der Rinde
            float h = above ? 16 : (n % 3) switch { 0 => 12.9f, 1 => 11.6f, _ => 12.3f };
            // rund: ein Kern und zwei Leisten, ohne Überlappung (sonst klafft zwischen zwei Lagen eine Ritze)
            var trunk = new ModelBox(x - 1.95f, 0, z - 2.65f, x + 1.95f, h, z + 2.65f, bark, tip, Du: n * 0.23f % 1);
            l.Add(trunk);
            l.Add(trunk with { X0 = x - 2.65f, X1 = x - 1.95f, Z0 = z - 1.95f, Z1 = z + 1.95f, Hide = HideEast });
            l.Add(trunk with { X0 = x + 1.95f, X1 = x + 2.65f, Z0 = z - 1.95f, Z1 = z + 1.95f, Hide = HideWest });
            if (!above) Point(l, x, z, h, 2.3f, 4.4f, tip);
        }
        if (!Pack.IsRoped(id)) return l;
        int rope = Tw(Pack.TileRopeBand);
        void Band(float x0, float z0, float x1, float z1) => l.Add(new(x0, 8.6f, z0, x1, 10.4f, z1, rope));
        if (alongX) { Band(0, 4.85f, 16, 5.4f); Band(0, 10.6f, 16, 11.15f); }
        else if (alongZ) { Band(4.85f, 0, 5.4f, 16); Band(10.6f, 0, 11.15f, 16); }
        else
        {
            if ((sides & Pack.MaskEast) != 0) { Band(10.6f, 4.85f, 16, 5.4f); Band(10.6f, 10.6f, 16, 11.15f); }
            if ((sides & Pack.MaskWest) != 0) { Band(0, 4.85f, 5.4f, 5.4f); Band(0, 10.6f, 5.4f, 11.15f); }
            if ((sides & Pack.MaskSouth) != 0) { Band(4.85f, 10.6f, 5.4f, 16); Band(10.6f, 10.6f, 11.15f, 16); }
            if ((sides & Pack.MaskNorth) != 0) { Band(4.85f, 0, 5.4f, 5.4f); Band(10.6f, 0, 11.15f, 5.4f); }
            // die offenen Seiten der Mitte
            if ((sides & Pack.MaskEast) == 0) Band(10.6f, 5.4f, 11.15f, 10.6f);
            if ((sides & Pack.MaskWest) == 0) Band(4.85f, 5.4f, 5.4f, 10.6f);
            if ((sides & Pack.MaskSouth) == 0) Band(5.4f, 10.6f, 10.6f, 11.15f);
            if ((sides & Pack.MaskNorth) == 0) Band(5.4f, 4.85f, 10.6f, 5.4f);
        }
        return l;
    }

    /// <summary>
    /// Spitze: eine vierseitige Pyramide aus vier Vierteln, jedes längs Z gebaut, am Ende nach außen abgeschrägt und aufgerichtet.
    /// </summary>
    private static void Point(List<ModelBox> l, float x, float z, float y, float half, float height, int tile)
    {
        float k = height / (2 * half);
        foreach (int sx in (int[])[-1, 1])
        foreach (int sz in (int[])[-1, 1])
        {
            float x0 = System.Math.Min(x, x + sx * half), y0 = System.Math.Min(z, z - sz * half); // vor dem Aufrichten liegt Süden unten
            l.Add(new(x0, y0, y, x0 + half, y0 + half, y + height / 2, tile, RotX: -90, Ox: x, Oy: z, Oz: z, Grain: 1,
                Cut1: -sx * k, Lean1: sz * k, Du: (sx + 1) * 0.19f, Dv: (sz + 1) * 0.27f));
        }
    }

    // ---------------- Tapeten ----------------

    private static List<ModelBox> CoverShape(ushort id, int mask)
    {
        int facing = Pack.CoverFacing(id);
        var l = new List<ModelBox>();
        void Sheet(int wall, int pattern, float from = 0, float to = 16) =>
            l.AddRange(TurnedAround(wall, [new ModelBox(from, 0, 0, to, 16, 0.3f, Tw(Pack.TileCover + pattern), Hide: HideNorth)]));
        Sheet(facing, Pack.CoverPattern(id));
        // die Bahnen über Eck enden an der ersten: überlappten sie, klaffte zwischen zwei Lagen eine Ritze
        if ((mask >> Pack.ShiftRight & 15) is > 0 and var right) Sheet((facing + 1) & 3, right - 1, from: 0.3f);
        if ((mask >> Pack.ShiftLeft & 15) is > 0 and var left) Sheet((facing + 3) & 3, left - 1, to: 15.7f);
        return l;
    }

    // ---------------- Banner ----------------

    /// <summary>
    /// Banner: das Tuch ist 12 breit und 24 hoch, in zwei Stücken, damit jede Kachel eine Hälfte trägt. Stehend hängt es an einem Querholz auf
    /// einer Stange mit Kreuzfuß, an der Wand an einer Stange in zwei Haltern und reicht in den Block darunter.
    /// </summary>
    private static IReadOnlyList<ModelBox> BannerShape(ushort id)
    {
        int design = Pack.BannerDesign(id), state = Pack.BannerState(id);
        int upper = Tw(Pack.TileBanner + 2 * design), lower = upper + 1, wood = Tw(Pack.TileBeamSide + 5), end = Tw(Pack.TileBeamEnd + 5);
        var l = new List<ModelBox>();
        void Cloth(float y, float z) // y: Oberkante
        {
            l.Add(new(2, y - 12, z, 14, y, z + 0.5f, upper, Dv: 0.25f - (1 - y / 16)));
            l.Add(new(2, y - 24, z, 14, y - 12, z + 0.5f, lower, Dv: -(1 - (y - 12) / 16)));
        }
        if (state < 2)
        {
            l.Add(new(7.1f, 0, 6.6f, 8.9f, 29.6f, 8.4f, wood, end));
            l.Add(new(3.6f, 0, 6.8f, 12.4f, 1.4f, 8.2f, wood, end, Grain: ModelBox.TurnedX));
            l.Add(new(7.3f, 0, 3.2f, 8.7f, 1.2f, 11.8f, wood, end, Grain: 1));
            l.Add(new(1, 27.4f, 7.6f, 15, 29, 8.8f, wood, end, Grain: ModelBox.TurnedX));
            l.Add(new(6.7f, 29.4f, 6.2f, 9.3f, 31.6f, 8.8f, end));
            Cloth(28, 8.85f);
            return state == 0 ? l : TurnedAround(3, l);
        }
        l.Add(new(0.9f, 14, 0.6f, 15.1f, 15.6f, 2, wood, end, Grain: ModelBox.TurnedX));
        foreach (float x in (float[])[2.2f, 12.4f]) l.Add(new(x, 13.5f, 0, x + 1.4f, 16.1f, 0.7f, end));
        foreach (float x in (float[])[0.1f, 14.5f]) l.Add(new(x, 13.6f, 0.2f, x + 1.4f, 16, 2.4f, end));
        Cloth(15, 2.05f);
        return TurnedAround(state - 2, l);
    }

    // ---------------- Möbel ----------------

    private static List<ModelBox> MarbleTableShape(int marble)
    {
        int stone = Tw(Pack.TileMarble + marble), oak = Furniture.TileOak;
        var l = new List<ModelBox>
        {
            new(0, 13.8f, 0, 16, 16, 16, stone, stone),
            new(0.5f, 13.2f, 0.5f, 15.5f, 13.85f, 15.5f, stone, stone, Du: 0.3f, Dv: 0.2f),
            Lath(2.2f, 11, 1.4f, 13.8f, 13.3f, 2.6f, oak, 1),
            Lath(2.2f, 11, 13.4f, 13.8f, 13.3f, 14.6f, oak, 2),
            Lath(1.4f, 11, 2.2f, 2.6f, 13.3f, 13.8f, oak, 3),
            Lath(13.4f, 11, 2.2f, 14.6f, 13.3f, 13.8f, oak, 4),
        };
        foreach (float x in (float[])[2.2f, 13.8f])
        foreach (float z in (float[])[2.2f, 13.8f])
            Spindle(l, x, z, oak, (0, 1.2f, 0.9f, false), (1.15f, 2.6f, 1.25f, false), (2.55f, 8.4f, 0.75f, false), (8.35f, 9.8f, 1.2f, false),
                (9.75f, 11.05f, 0.85f, false), (11, 13.25f, 1.25f, true));
        return l;
    }

    /// <summary>Der Stuhl der Möbel mit rosa Kissen.</summary>
    private static List<ModelBox> PinkChairShape()
    {
        int cloth = Fu(Furniture.TileCloth), piping = Fu(Furniture.TilePiping), pink = Tw(Pack.TilePinkCloth), rim = Tw(Pack.TilePinkPiping);
        return [.. ChairShape(0).Select(p => p.Tile == cloth ? p with { Tile = pink } : p.Tile == piping ? p with { Tile = rim } : p)];
    }
}
