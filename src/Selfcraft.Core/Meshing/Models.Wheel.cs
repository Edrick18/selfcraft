using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Wasserräder wie an einer echten Mühle: eine achteckige Nabe aus Eiche mit Eisenreifen, kräftige Arme, auf jeder Seite ein breiter
/// Kranz aus gefügten Felgen mit einer Eisenlasche über jeder Fuge, dazwischen ein Bretterboden und dicke Schaufeln, die weit über den
/// Kranz hinausstehen. Außen sind die Schaufeln abgeknickt: mit dem Boden entsteht so zwischen zwei Schaufeln
/// eine Zelle, die das Wasser fängt. Gebaut ist es für den Lauf im Gegenuhrzeigersinn; andersherum zeichnet das Spiel es gespiegelt
/// (<see cref="Mirrored"/>). Dazu die Lagerböcke an beiden Seiten.
/// </summary>
public static partial class Models
{
    private static readonly float[] BothSides = [1, -1];

    /// <summary>Quader von (x0, y0) bis (x1, y1), in der Tiefe von za bis zb Pixel vor (sg = 1) oder hinter (−1) der Radmitte.</summary>
    private static ModelBox Slab(float x0, float y0, float x1, float y1, float sg, float za, float zb, int tile, int end = -1, int top = -1) =>
        new(x0, y0, MathF.Min(sg * za, sg * zb), x1, y1, MathF.Max(sg * za, sg * zb), tile, end, TopTile: top);

    /// <summary>
    /// Brett, dessen Mitte (cx, cy) mit dem Rad um <paramref name="spin"/> um die Nabe wandert und das dazu um <paramref name="tilt"/>
    /// um diese Mitte geneigt ist. Der Drehpunkt bleibt die Nabe, damit <see cref="ModelBox.Spun"/> auch dieses Brett um das Rad führt:
    /// dafür liegt die Mitte vor dem Drehen schon um die Neigung zurückgedreht.
    /// </summary>
    private static ModelBox Tilted(float cx, float cy, float halfX, float halfY, float z0, float z1, float tilt, float spin, int tile,
        int end = -1, int top = -1)
    {
        var (s, c) = SinCos(-tilt);
        float x = cx * c - cy * s, y = cx * s + cy * c;
        return new(x - halfX, y - halfY, z0, x + halfX, y + halfY, z1, tile, end, RotZ: spin + tilt, TopTile: top);
    }

    /// <summary>Achteckiger Klotz um die Achse (vier Bohlen um je 45° versetzt), <paramref name="r"/> bis zu den Flächen.</summary>
    private static void Octagon(List<ModelBox> list, float r, float z0, float z1, int tile, int end = -1, int top = -1)
    {
        float half = r * 0.4142f;
        var strip = new ModelBox(-r, -half, z0, r, half, z1, tile, end, TopTile: top);
        for (int k = 0; k < 4; k++) list.Add(strip.Spun(k * 45));
    }

    private static IReadOnlyList<ModelBox> WaterWheel(RotorState s)
    {
        bool large = s.Kind == RotorKind.WaterLarge;
        // Das große Rad ist in seinen Stufen fertig; beim kleinen sagt done, wie viele Stufen auf der Nabe sitzen (Speichen, Kranz, Streben, Beschläge, Schaufeln)
        int done = large || s.Level == 0 ? Rotors.SmallStages.Length : s.Level - 1;
        int stage = large ? s.Level : done >= 5 ? 3 : done >= 2 ? 2 : done >= 1 ? 1 : 0;
        int wood = BlockRegistry.TileRotorTimber, up = BlockRegistry.TileRotorTimberUp, end = BlockRegistry.TileRotorTimberEnd,
            wet = BlockRegistry.TileRotorWet, wetUp = BlockRegistry.TileRotorWetUp, iron = BlockRegistry.TileRotorWrought;
        var list = new List<ModelBox> { new(-2, -2, -8, 2, 2, 8, BlockRegistry.TileAxle, end) }; // Wellenkopf mit Jahresringen

        // Nabe mit zwei Eisenreifen, vorn und hinten eine Eisenplatte um die Welle
        float hub = large ? 7.2f : 5.4f, deep = large ? 6.8f : 6.6f, plate = large ? 4f : 3.2f;
        Octagon(list, hub, -deep, deep, wood, end, wood);
        foreach (float sg in BothSides)
        {
            Octagon(list, hub + 0.6f, MathF.Min(sg * (deep - 1.8f), sg * (deep - 0.4f)), MathF.Max(sg * (deep - 1.8f), sg * (deep - 0.4f)), iron);
            list.Add(Slab(-plate, -plate, plate, plate, sg, deep - 0.5f, deep + 0.3f, iron));
        }

        // Arme: kräftig, zum Kranz hin etwas schmaler; sie treffen den Kranz auf den Fugen
        int arms = large ? 8 : 6;
        float rimIn = large ? 25.6f : 12.8f, rimOut = large ? 32f : 18.2f;
        float middle = large ? 17f : 9.5f, armEnd = rimIn + 1.6f, broad = large ? 3f : 2.1f;
        for (int k = 0; k < arms && stage >= 1; k++)
        foreach (float sg in BothSides)
        {
            list.Add(Slab(-broad, 3, broad, middle, sg, 3.7f, 6.4f, up, end).Spun(k * 360f / arms));
            list.Add(Slab(-broad * 0.76f, middle, broad * 0.76f, armEnd, sg, 3.85f, 6.2f, up, end).Spun(k * 360f / arms));
        }
        // Streben des kleinen Rads: Hölzer von Arm zu Arm
        for (int k = 0; k < arms && !large && done >= 3; k++)
        foreach (float sg in BothSides)
            list.Add(Slab(-4.9f, 8.2f, 4.9f, 9.6f, sg, 4.2f, 5.4f, wood, end, wood).Spun((k + 0.5f) * 360f / arms));

        // Kränze: breite helle Wangen ganz außen, Felge an Felge; über jeder Fuge eine Lasche. Die Schaufeln sitzen dazwischen
        int parts = WaterWheels.PaddleCount(s);
        float slope = MathF.Tan(MathF.PI / parts), step = 360f / parts;
        if (stage >= 2)
        {
            float chord = (rimIn + (rimOut - rimIn) * 0.65f) * slope;
            for (int k = 0; k < parts; k++)
            foreach (float sg in BothSides)
            {
                float inset = (k & 1) * 0.12f; // jede zweite eine Spur dünner: die Fugen bleiben zu sehen
                list.Add(Slab(-chord, rimIn, chord, rimOut, sg, 4.8f + inset, 7f - inset, wood, end, wood).Spun((k + 0.5f) * step));
                if (large || done >= 4) list.Add(Slab(-0.9f, rimIn - 0.3f, 0.9f, rimOut + 0.3f, sg, 4.6f, 7.15f, iron).Spun(k * step));
            }
        }

        if (stage >= 3)
        {
            // Schaufeln (nass und dunkel): dicke Bretter, die weit über den Kranz stehen, außen eine abgeknickte Lippe;
            // dazu der Boden der Zellen
            float bend = large ? 34.2f : 19.8f, lip = large ? 6.2f : 4.6f, thick = large ? 2f : 1.5f;
            const float kink = 45, wide = 6.8f;
            var (sin, cos) = SinCos(kink);
            float floor = (rimIn + 0.7f) * slope + 0.15f;
            for (int k = 0; k < parts; k++)
            {
                float spin = (k + 0.5f) * step;
                list.Add(new ModelBox(-thick, rimIn + 0.4f, -wide, thick, bend + 0.45f, wide, wet, wetUp, TopTile: wetUp).Spun(spin));
                list.Add(Tilted(sin * lip / 2, bend + cos * lip / 2, thick * 0.85f, lip / 2, 0.1f - wide, wide - 0.1f, -kink, spin, wet, wetUp, wetUp));
                list.Add(new ModelBox(-floor, rimIn + 0.15f, -5f, floor, rimIn + 1.6f, 5f, wet, TopTile: wetUp).Spun(k * step));
            }
        }
        return list;
    }

    private static readonly Dictionary<(int Legs, bool Heavy), IReadOnlyList<ModelBox>> FrameCache = new();

    /// <summary>
    /// Die Lagerböcke eines Wasserrads (stehen still): je Seite ein Lagerholz um die Welle mit eisernem Deckel, darunter zwei
    /// gespreizte Ständer mit Riegel auf einer Schwelle, die auf zwei behauenen Steinen liegt, <paramref name="legs"/> Pixel unter
    /// der Nabenmitte. Ohne Grund (0) nur die Lager. <paramref name="heavy"/>: stärkere Hölzer und ein zweiter Riegel fürs große Rad.
    /// </summary>
    public static IReadOnlyList<ModelBox> WheelFrame(int legs, bool heavy = false)
    {
        lock (Lock)
        {
            if (FrameCache.TryGetValue((legs, heavy), out var cached)) return cached;
            int wood = BlockRegistry.TileRotorTimber, up = BlockRegistry.TileRotorTimberUp, end = BlockRegistry.TileRotorTimberEnd,
                iron = BlockRegistry.TileRotorWrought, stone = BlockRegistry.TileRotorFooting;
            var list = new List<ModelBox>();
            foreach (float sg in BothSides)
            {
                // Lagerholz, darüber der eiserne Deckel als flacher Bogen mit zwei Schrauben
                list.Add(Slab(-3.4f, -3.8f, 3.4f, 2.2f, sg, 7.45f, 8.9f, wood, end, wood)); // schmal: dahinter schaut die Nabe heraus
                list.Add(Slab(-3.4f, 2f, 3.4f, 2.9f, sg, 7.38f, 9.05f, iron));
                list.Add(Slab(-2f, 2.7f, 2f, 3.7f, sg, 7.4f, 9f, iron));
                foreach (float side in BothSides)
                    list.Add(Slab(side * 2.7f - 0.45f, 2.8f, side * 2.7f + 0.45f, 4f, sg, 7.8f, 8.7f, iron));
                if (legs <= 0) continue;

                float footing = 3.4f, sill = 2.8f, post = heavy ? 2.1f : 1.7f;
                float top = -3.4f, bottom = -legs + footing + sill - 0.5f;
                float spread = MathF.Min(10f, legs * 0.19f + 3f);
                if (top - bottom > 3)
                {
                    float drop = top - bottom, lean = spread - 1.8f;
                    float length = MathF.Sqrt(drop * drop + lean * lean), angle = MathF.Atan2(lean, drop) * 180 / MathF.PI;
                    foreach (float side in BothSides)
                        list.Add(Slab(side * 1.8f - post, top - length, side * 1.8f + post, top, sg, 7.5f, 8.8f, up, end)
                            with { RotZ = side * angle, Ox = side * 1.8f, Oy = top });
                    foreach (float at in heavy ? new[] { 0.3f, 0.68f } : [0.36f])
                    {
                        float y = top - drop * at, x = 1.8f + lean * at;
                        list.Add(Slab(-x - post - 0.3f, y - 1.3f, x + post + 0.3f, y + 1.3f, sg, 7.38f, 9.05f, wood, end, wood));
                        foreach (float side in BothSides)
                            list.Add(Slab(side * x - 0.6f, y - 0.6f, side * x + 0.6f, y + 0.6f, sg, 8.8f, 9.2f, iron));
                    }
                }
                // Schwelle auf den Steinen; die Steine sitzen eine Spur im Grund
                float reach = MathF.Min(11.8f, spread + 2.4f);
                list.Add(Slab(-reach, -legs + footing - 0.3f, reach, -legs + footing + sill - 0.3f, sg, 7.38f, 9.1f, wood, end, wood));
                foreach (float side in BothSides)
                {
                    float x = side * (reach - 2.8f);
                    list.Add(Slab(x - 3f, -legs - 0.2f, x + 3f, -legs + footing, sg, 7.35f, 9.2f, stone));
                }
            }
            return FrameCache[(legs, heavy)] = Separate(list);
        }
    }
}
