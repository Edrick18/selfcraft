using Selfcraft.Core.Content;
using T = Selfcraft.Core.Content.EpochTiles;

namespace Selfcraft.Core.Meshing;

/// <summary>Körper der Werkstoffe des Pakets Epochs, gebaut mit den Helfern der Gruppe Rohstoffe (<c>Models.FormsMaterial.cs</c>).</summary>
public static partial class Models
{
    private static int Et(int k) => T.Tile(k);

    /// <summary>Form eines Gegenstands des Pakets, null für alles andere (Werkzeuge baut Models.EpochTools.cs, Rüstung Models.EpochArmor.cs).</summary>
    public static IReadOnlyList<ModelBox>? EpochForm(ushort id)
    {
        if (Items.ArmorParts.Info(id) is { } part) return ArmorPartForm(part) is { } worn ? SeparateThin(worn) : null; // viele dünne Lagen übereinander
        if (Wardrobe.Is(id)) return WardrobeForm(id) is { } cloth ? SeparateThin(cloth) : null;
        var l = new List<ModelBox>();
        switch (id)
        {
            case EpochIds.RawRubber: // ein gewickelter Klumpen aus geronnenen Strängen
                MfBall(l, 0, 0, 0, 3.6f, 3, 3.4f, Et(T.RawRubber));
                for (int i = 0; i < 5; i++)
                    l.Add(MfR(-3.9f + i * 0.1f, -0.5f, -0.5f, 3.9f - i * 0.1f, 0.5f, 0.5f, Et(T.RawRubber), 0, i * 37, -22 + i * 13, 0, 0.6f, 0));
                return MfFit(l, 8.5f);
            case EpochIds.RubberMix:
                MfHeap(l, 9001, 0, 0, 0, 4.4f, 4, Et(T.RubberMix));
                return MfFit(l, 9.5f);
            case EpochIds.Rubber: // drei Platten übereinander, die oberste halb aufgerollt
                l.Add(MfB(-5, 0, -3.6f, 5, 0.9f, 3.6f, Et(T.Rubber)));
                l.Add(MfR(-4.8f, 1, -3.5f, 4.7f, 1.9f, 3.4f, Et(T.Rubber), 0, 4, 0, 0, 1, 0));
                l.Add(MfB(-4.9f, 2, -3.5f, 2.2f, 2.8f, 3.5f, Et(T.Rubber)));
                for (int k = 0; k < 8; k++)
                    l.Add(MfR(2.6f, 1.95f, -3.4f - k % 2 * 0.1f, 4.2f, 2.65f, 3.4f + k % 2 * 0.1f, Et(T.Rubber), 0, 0, k * 45, 3.4f, 3.75f, 0));
                return MfFit(l, 9.5f);

            case EpochIds.Grit: return Pile(9010, T.Grit);
            case EpochIds.DiamondDust: return Pile(9011, T.DiamondDust);
            case EpochIds.Flux: return Pile(9012, T.Flux);

            case EpochIds.GrindingDisc: return MfFit(DiscShape(T.Abrasive, T.Abrasive, false), 9.5f);
            case EpochIds.DiamondDisc: return MfFit(DiscShape(T.Disc, T.DiamondRim, true), 9.5f);
            case EpochIds.DiamondCrown: return MfFit(CrownShape(), 8.5f);

            case EpochIds.RawCrucible or EpochIds.Crucible or EpochIds.FilledCrucible or EpochIds.CastCrucible: return MfFit(CrucibleShape(id), 8.5f);
            case EpochIds.ManganesePlate: // gekantetes Blech mit zwei Sicken
                l.Add(MfB(-5.5f, 0, -4, 5.5f, 0.8f, 4, Et(T.Manganese)));
                foreach (float z in (float[])[-2, 2]) l.Add(MfB(-4.6f, 0.8f, z - 0.45f, 4.6f, 1.25f, z + 0.45f, Et(T.Manganese)));
                foreach (float x in (float[])[-1, 1]) l.Add(MfR(x * 5.5f - 0.4f, 0, -4, x * 5.5f + 0.4f, 1.8f, 4, Et(T.Manganese), 0, 0, -x * 12, x * 5.5f, 0, 0));
                return MfFit(l, 10);

            case EpochIds.RawCeramic: return MfFit(CeramicShape(T.RawCeramic, T.RawCeramic), 9);
            case EpochIds.Ceramic: return MfFit(CeramicShape(T.Ceramic, T.Aramid), 9);
            case EpochIds.WelderGlass: // im Rahmen
                l.Add(MfB(-4, -2.4f, -0.35f, 4, 2.4f, 0.35f, Et(T.WelderGlass)));
                foreach (float s in (float[])[-1, 1])
                {
                    l.Add(MfB(-4.5f, s * 2.6f - 0.4f, -0.6f, 4.5f, s * 2.6f + 0.4f, 0.6f, Et(T.Mask)));
                    l.Add(MfB(s * 4.2f - 0.4f, -2.3f, -0.55f, s * 4.2f + 0.4f, 2.3f, 0.55f, Et(T.Mask)));
                }
                return MfFit(l, 8.5f);

            case EpochIds.Aramid: return MfFit(BoltShape(T.Aramid, T.Webbing), 10);
            case EpochIds.Membrane: return MfFit(BoltShape(T.Membrane, T.Accent), 10);
            case EpochIds.BatteryPack: return MfFit(BatteryShape(), 7.5f);
        }
        return null;

        List<ModelBox> Pile(int seed, int tile)
        {
            MfHeap(l, seed, 0, 0, 0, 4.2f, 4, Et(tile));
            return MfFit(l, 9);
        }
    }

    /// <summary>Trennscheibe: dünnes Achteck mit Flansch und Bohrung; die mit Diamant hat einen geschlitzten Rand aus Segmenten.</summary>
    private static List<ModelBox> DiscShape(int face, int rim, bool segments)
    {
        var l = new List<ModelBox>();
        MfDisc(l, 0, 0, -0.3f, 0.3f, segments ? 4.4f : 4.9f, Et(face), Et(rim));
        if (segments)
            for (int k = 0; k < 16; k++)
                l.Add(MfR(-0.72f, 4.1f, -0.5f, 0.72f, 5.1f, 0.5f, Et(T.DiamondRim), 0, 0, k * 22.5f, 0, 0, 0));
        MfRing(l, 0, 0, -0.75f, 0.75f, 0.75f, 1.75f, Et(segments ? T.Contact : T.Chrome));
        return l;
    }

    /// <summary>Bohrkrone: Stahlrohr mit Gewindeschaft, unten acht Segmente mit Diamanten, dazwischen Schlitze für den Schlamm.</summary>
    private static List<ModelBox> CrownShape()
    {
        var l = new List<ModelBox>();
        for (int k = 0; k < 8; k++)
        {
            l.Add(MfR(-1.24f, 0, 2.3f, 1.24f, 5.6f - k % 2 * 0.05f, 3, Et(T.Disc), 0, k * 45, 0, 0, 0, 0));
            l.Add(MfR(-0.85f, -1.3f, 2.15f, 0.85f, 0.4f, 3.25f, Et(T.DiamondRim), 0, k * 45, 0, 0, 0, 0));
        }
        MfDiscFlat(l, 0, 0, 5.4f, 6.2f, 3, Et(T.Disc));
        MfDiscFlat(l, 0, 0, 6.2f, 7.1f, 1.7f, Et(T.Contact));
        for (int k = 0; k < 4; k++) MfDiscFlat(l, 0, 0, 7.4f + k * 0.75f, 7.85f + k * 0.75f, 1.2f, Et(T.Chrome), turn: 22);
        MfDiscFlat(l, 0, 0, 7, 10.4f, 0.95f, Et(T.Disc));
        return l;
    }

    /// <summary>Graphittiegel: unten schmal, oben weit, mit Wulst und Schnauze; beschickt liegen Stahl und Erz darin, gegossen steht der Block bis zum Rand.</summary>
    private static List<ModelBox> CrucibleShape(ushort id)
    {
        var l = new List<ModelBox>();
        int steel = Items.ToolMaterials.SurfaceTile(Items.Metal.Steel);
        int wall = Et(id == EpochIds.RawCrucible ? T.RawGraphite : T.Graphite);
        MfDiscFlat(l, 0, 0, 0, 0.9f, 2.4f, wall);
        (float Y0, float Y1, float R)[] rings = [(0.5f, 2.6f, 2.7f), (2.4f, 4.8f, 3.15f), (4.6f, 7, 3.55f), (6.8f, 7.9f, 3.95f)];
        foreach (var (y0, y1, r) in rings)
            for (int k = 0; k < 8; k++)
                l.Add(MfR(-r * MfTan22, y0 + k % 2 * 0.06f, r - 0.8f, r * MfTan22, y1 - k % 2 * 0.06f, r, wall, 0, k * 45, 0, 0, 0, 0));
        l.Add(MfB(-0.8f, 7, 3.7f, 0.8f, 7.8f, 4.9f, wall)); // Schnauze
        if (id == EpochIds.FilledCrucible)
        {
            MfDiscFlat(l, 0, 0, 4.6f, 5.4f, 2.7f, Et(T.Flux));
            l.Add(MfR(-2.2f, 5.4f, -1, 1.8f, 7, 0.5f, steel, 0, 24, 8, 0, 5.4f, 0));
            l.Add(MfR(-1.4f, 5.6f, 0.4f, 2.2f, 7.4f, 1.8f, steel, 0, -31, -10, 0, 5.4f, 0));
            l.Add(MfR(-0.6f, 6.4f, -1.9f, 1, 8, -0.4f, Et(T.Grit), 20, 40, 12, 0, 7, -1));
        }
        if (id == EpochIds.CastCrucible) MfDiscFlat(l, 0, 0, 5.8f, 7, 3, Et(T.Melt));
        return l;
    }

    /// <summary>Panzerplatte: leicht gewölbt aus drei Streifen mit gebrochenen oberen Ecken, hinten das Gewebe.</summary>
    private static List<ModelBox> CeramicShape(int face, int back)
    {
        var l = new List<ModelBox> { MfB(-2, -4.2f, 0, 2, 4.6f, 0.9f, Et(face)), MfB(-1.95f, -4.1f, -0.4f, 1.95f, 4.5f, 0.05f, Et(back)) };
        foreach (float s in (float[])[-1, 1])
        {
            l.Add(MfR(s < 0 ? -4 : 1.9f, -4.1f, 0, s < 0 ? -1.9f : 4, 3.1f, 0.9f, Et(face), 0, s * 14, 0, s * 1.9f, 0, 0));
            l.Add(MfR(s < 0 ? -3.9f : 1.9f, -4, -0.4f, s < 0 ? -1.9f : 3.9f, 3, 0.05f, Et(back), 0, s * 14, 0, s * 1.9f, 0, 0));
            l.Add(MfR(s * 2.75f - 0.75f, 2.3f, 0.02f, s * 2.75f + 0.75f, 4, 0.82f, Et(face), 0, s * 14, 0, s * 1.9f, 0, 0));
        }
        return l;
    }

    /// <summary>Stoffballen mit Banderole und einem losen Ende.</summary>
    private static List<ModelBox> BoltShape(int cloth, int band)
    {
        var l = new List<ModelBox>();
        MfRoll(l, -5.4f, 5.4f, 2.4f, 0, 2.4f, Et(cloth));
        MfRoll(l, -5.7f, 5.7f, 2.4f, 0, 0.7f, Et(T.Webbing));
        foreach (float x in (float[])[-2.6f, 2.6f]) MfTubeX(l, x - 0.6f, x + 0.6f, 2.4f, 0, 2.35f, 2.65f, Et(band));
        l.Add(MfB(-5.2f, 0, 0.6f, 5.2f, 0.5f, 5.2f, Et(cloth)));
        return l;
    }

    /// <summary>Akkublock: Gehäuse mit gebrochenen Kanten, Schiebeschuh mit Kontakten, Rasttaste und Ladeanzeige.</summary>
    private static List<ModelBox> BatteryShape()
    {
        int body = Et(T.Battery);
        var l = new List<ModelBox>
        {
            MfB(-3.8f, 0, -2.4f, 3.8f, 3.4f, 2.4f, body), MfB(-3.4f, -0.35f, -2, 3.4f, 3.75f, 2, body),
            MfB(-3.85f, 1.1f, -1.9f, 3.85f, 1.9f, 1.9f, Et(T.Accent)),
            MfB(-2.7f, 3.6f, -1.5f, 2.3f, 4.9f, 1.5f, body), MfB(-2.9f, 4.4f, -1.8f, 2.1f, 5, 1.8f, body),
            MfB(2.9f, 2.6f, -1.1f, 4.1f, 3.3f, 1.1f, Et(T.Shell)),
        };
        foreach (float z in (float[])[-1, 0, 1]) l.Add(MfB(-2.2f, 4.9f, z - 0.25f, 0.9f, 5.25f, z + 0.25f, Et(T.Contact)));
        for (int i = 0; i < 4; i++) l.Add(MfB(-1.5f + i * 0.8f, 0.45f, 2.3f, -1 + i * 0.8f, 0.85f, 2.6f, Et(i < 3 ? T.Led : T.Mask)));
        return l;
    }
}
