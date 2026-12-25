using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Windrotoren wie an echten Segelmühlen: schwere, zur Spitze verjüngte Ruten, daran ein Gatter aus Sprossen und Saumlatten, über
/// das das Segeltuch gespannt ist, leicht verwunden (innen steiler angestellt als außen), außen bleibt ein Streifen Gatter offen.
/// Jeder Segelsatz ist ein eigenes Feld, man kann sie also zählen. Der kleine Rotor hat einen hölzernen Wellkopf mit Eisenbändern,
/// der große ein gegossenes Flügelkreuz aus Eisen und ab zwei Segelsätzen ein Windbrett vor der Rute. Dunkle Ruten, helle Latten und helles Tuch: so
/// liest man das Kreuz auch aus der Ferne. Die Segel stehen für den Lauf im
/// Gegenuhrzeigersinn (Gatter läuft hinter der Rute her); andersherum zeichnet das Spiel sie gespiegelt.
/// </summary>
public static partial class Models
{
    /// <summary>Anstellwinkel der Segel an der Wurzel und an der Spitze (Grad).</summary>
    private const float RootPitch = 22, TipPitch = 5;

    private static IReadOnlyList<ModelBox> Windmill(RotorState s)
    {
        bool large = s.Kind == RotorKind.WindLarge;
        int wood = BlockRegistry.TileRotorTimber, end = BlockRegistry.TileRotorTimberEnd, iron = BlockRegistry.TileRotorWrought;
        // die Welle ragt einen Pixel in die Achse dahinter, dünner als sie, sonst flimmern die Seiten (Models.Flicker.cs);
        // vorn steckt sie beim großen Rotor in der Nasenkappe
        var list = new List<ModelBox> { new(-1.9f, -1.9f, -9, 1.9f, 1.9f, large ? 7.5f : 8, BlockRegistry.TileAxle, end) };
        if (large)
        {
            // Flügelkreuz: gegossene Nabe, vorn eine Deckplatte mit vier Schraubenköpfen und die Nasenkappe über dem Wellenende
            Octagon(list, 4.5f, -4.4f, 4.6f, iron);
            Octagon(list, 2.9f, 4.4f, 5.6f, iron);
            list.Add(new ModelBox(-2.2f, -2.2f, 5.2f, 2.2f, 2.2f, 7.9f, iron));
            for (int k = 0; k < 4; k++) list.Add(new ModelBox(-0.65f, 2.9f, 4.2f, 0.65f, 4.2f, 5.3f, iron).Spun(k * 90 + 45));
        }
        else
        {
            // Wellkopf: achteckiger Eichenklotz mit Eisenband, vorn Eisenplatte, der Zapfen der Welle mit eisernem Reif
            Octagon(list, 3.8f, -3.3f, 3.9f, wood, end, wood);
            Octagon(list, 4.2f, 1.9f, 3f, iron);
            list.Add(new ModelBox(-2.4f, -2.4f, 3.5f, 2.4f, 2.4f, 4.4f, iron));
            list.Add(new ModelBox(-2.25f, -2.25f, 6.4f, 2.25f, 2.25f, 7.4f, iron));
        }
        var arm = SailArm(large, s.Level);
        for (int k = 0; k < 4; k++)
            foreach (var box in arm) list.Add(box.Spun(k * 90));
        return list;
    }

    /// <summary>Ein Flügel, nach oben zeigend; die Ruten werden mit jedem Segelsatz einen Block länger (Vintage Story).</summary>
    private static List<ModelBox> SailArm(bool large, int level)
    {
        int wood = BlockRegistry.TileRotorTimber, up = BlockRegistry.TileRotorTimberUp, end = BlockRegistry.TileRotorTimberEnd,
            cloth = BlockRegistry.TileSailCloth, iron = BlockRegistry.TileRotorWrought;
        var arm = new List<ModelBox>();
        float length = level > 0 ? level * 16 + 8 : large ? 11.6f : 10;
        int dark = BlockRegistry.TileRotorWetUp; // geteerte Ruten: das Kreuz hebt sich vom hellen Tuch und vom Himmel ab

        // Rute in drei Stufen verjüngt: Breite und Tiefe (halb). Sie beginnt erst bei 3,2, sonst überlappen die vier in den Ecken
        (float Wide, float Deep)[] taper = large ? [(3.1f, 2.2f), (2.6f, 1.85f), (2.1f, 1.45f)] : [(2.4f, 1.8f), (2f, 1.45f), (1.6f, 1.1f)];
        float[] cuts = [3.2f, MathF.Max(5.5f, length * 0.4f), length * 0.72f, length - 0.1f];
        for (int i = 0; i < 3; i++)
            arm.Add(new ModelBox(-taper[i].Wide, cuts[i], -taper[i].Deep, taper[i].Wide, cuts[i + 1], taper[i].Deep, dark, end));

        // Band um die Rute bei y, so dick wie sie dort
        void Band(float y, float high, int tile)
        {
            var (w, d) = taper[y < cuts[1] ? 0 : y < cuts[2] ? 1 : 2];
            arm.Add(new ModelBox(-w - 0.4f, y, -d - 0.4f, w + 0.4f, y + high, d + 0.4f, tile));
        }

        if (large)
        {
            // Flügelschuh: gegossene Hülse, in der die Rute steckt, außen Schraubbügel (nicht beim kurzen ersten Satz: sonst nur Eisen)
            arm.Add(new ModelBox(-3.6f, 3.7f, -2.7f, 3.6f, 6.4f, 2.7f, iron)); // ab 3,7: sonst überlappen die vier in den Ecken
            float[] clamps = level == 0 ? [6.8f, 9.4f] : level == 1 ? [] : [6.8f, 11f];
            foreach (float y in clamps)
            {
                arm.Add(new ModelBox(-3.5f, y, -2.6f, 3.5f, y + 1.6f, 2.6f, iron));
                foreach (float side in BothSides)
                    arm.Add(new ModelBox(side * 2.6f - 0.55f, y + 0.25f, 2.3f, side * 2.6f + 0.55f, y + 1.35f, 3.3f, iron));
            }
        }
        else Band(4.7f, 1.5f, iron);

        if (level == 0) return arm;
        Band(length - 1.9f, 1.2f, iron);
        if (large)
            for (int set = 1; set < level; set++) Band(set * 16 + 7.3f, 1.5f, iron); // Stöße, an denen die Rute angesetzt ist

        // Gatter von y0 bis y1; außen so breit wie outer, an der Spitze abgestuft, damit die Ecke im Kreis der Ruten bleibt
        // der erste Satz ist schmaler: die Rute ist noch kurz, breites Tuch sähe daran gestaucht aus
        float outer = large ? level == 1 ? 14f : 17.2f : level == 1 ? 10.5f : 13.2f;
        float open = large ? 1.4f : 1.7f, inner = large ? 2.2f : 1.8f;
        const float y0 = 6.5f;
        float y1 = length - 3.5f, circle = length - 0.1f;
        float Wide(float y) => MathF.Min(outer, MathF.Sqrt(circle * circle - (y + 0.65f) * (y + 0.65f)) - 1.2f);
        float Pitch(float y) => RootPitch + (TipPitch - RootPitch) * System.Math.Clamp((y - y0) / (y1 - y0), 0, 1);

        // je Segelsatz ein Feld Tuch mit eigener Saumlatte; dazwischen schaut die Rute durch
        float field = (y1 - y0) / level;
        for (int set = 0; set < level; set++)
        {
            float from = y0 + set * field + (set > 0 ? 1f : 0), to = y0 + (set + 1) * field - (set < level - 1 ? 1f : 0);
            int bays = System.Math.Max(2, (int)MathF.Round((to - from) / 6f));
            for (int j = 0; j <= bays; j++)
            {
                float y = from + (to - from) * j / bays;
                // beim großen Rotor gehen die Sprossen durch die Rute und tragen vorn das Windbrett
                float below = from + (to - from) * System.Math.Max(0, j - 1) / bays;
                float reach = Wide(j == 0 ? y : below + (to - from) / bays); // so breit wie das Fach darunter
                arm.Add(new ModelBox(large && level > 1 ? -6f : 0.4f, y - 0.65f, -0.8f, reach + 0.5f, y + 0.65f, 0.1f, wood, end, TopTile: wood)
                    with { RotY = Pitch(y) });
                if (j == bays) break;
                float next = from + (to - from) * (j + 1) / bays, wide = Wide(next), mid = Pitch((y + next) / 2);
                arm.Add(new ModelBox(inner, y, 0.2f, wide - open + 0.6f, next, 0.55f, cloth) with { RotY = mid });
                arm.Add(new ModelBox(wide - 0.7f, j == 0 ? y - 0.65f : y, -0.95f, wide + 0.8f, j == bays - 1 ? next + 0.65f : next, 0.3f, up, end)
                    with { RotY = mid });
            }
        }

        // Windbrett: auf der anderen Seite der Rute eine durchgehende Bohle auf den Sprossenenden (nur große Segel ab zwei Sätzen)
        if (large && level > 1)
        {
            int pieces = System.Math.Max(2, (int)MathF.Round((y1 - y0) / 9f));
            for (int i = 0; i < pieces; i++)
            {
                float a = y0 - 0.65f + (y1 - y0 + 1.3f) * i / pieces, b = y0 - 0.65f + (y1 - y0 + 1.3f) * (i + 1) / pieces;
                arm.Add(new ModelBox(-6.4f, a, -0.2f, -3.7f, b, 0.3f, up, end) with { RotY = Pitch((a + b) / 2) + 3 });
            }
        }
        return arm;
    }
}
