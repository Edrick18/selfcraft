using Selfcraft.Core.Content.Thrown;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Die Archimedische Schraube: ein kupfernes Gestell mit offenen Seiten (fest im Chunk-Netz), darin die Welle mit dem Gewinde, die sich mit der Drehkraft
/// dreht. Die mit Anschluss hat an ihrer Seite einen Stutzen. Eigener Entwurf.
/// </summary>
public static partial class Models
{
    /// <summary>Das Gestell aus dunklem Kupfer: zwei Kragen und vier schmale Eckschienen, damit das Gewinde zu sehen ist; Richtung 0 zeigt den Stutzen nach Norden.</summary>
    internal static IReadOnlyList<ModelBox> ScrewLiftHull(ushort id, int copper, int dark)
    {
        var list = new List<ModelBox>();
        void Ring(float y0, float y1)
        {
            list.Add(new(2, y0, 2, 14, y1, 3.5f, dark));
            list.Add(new(2, y0, 12.5f, 14, y1, 14, dark));
            list.Add(new(2, y0, 3.5f, 3.5f, y1, 12.5f, dark));
            list.Add(new(12.5f, y0, 3.5f, 14, y1, 12.5f, dark));
        }
        Ring(0, 1.5f);
        Ring(14.5f, 16);
        foreach (float x in new[] { 2f, 12.8f })
        foreach (float z in new[] { 2f, 12.8f })
            list.Add(new(x, 1.5f, z, x + 1.2f, 14.5f, z + 1.2f, dark));
        if (ScrewLift.IsPorted(id))
        {
            void Spout(float x0, float y0, float x1, float y1, int tile)
            {
                var (ax, az, bx, bz) = Anvils.TurnRect(ScrewLift.Facing(id), x0, 0, x1, 3.5f);
                list.Add(new(ax, y0, az, bx, y1, bz, tile));
            }
            Spout(4, 3.5f, 12, 4.5f, copper);   // Boden
            Spout(4, 11.5f, 12, 12.5f, copper); // Deckel
            Spout(4, 4.5f, 5, 11.5f, dark);     // Wangen
            Spout(11, 4.5f, 12, 11.5f, dark);
        }
        return list;
    }

    /// <summary>
    /// Die Welle mit dem Gewinde: je halbes Pixel ein Blatt, jedes um 22,5° weitergedreht, zusammen zwei Gänge. Wie alle Drehteile um die Blockmitte und entlang der Z-Achse gebaut
    /// (<see cref="SpinPart"/>), hier nach oben gestellt.
    /// </summary>
    internal static IReadOnlyList<SpinPart> ScrewLiftShaft(int copper, int dark)
    {
        var list = new List<ModelBox> { new(-1, -1, -8, 1, 1, 8, dark) };
        for (int i = 0; i < 31; i++)
            list.Add(new(0.7f, -1.4f, i * 0.5f - 8, 4.4f, 1.4f, i * 0.5f - 7, copper, RotZ: i * 22.5f));
        return [new SpinPart(list, 2)];
    }
}
