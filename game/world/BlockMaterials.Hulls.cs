using System.Collections.Generic;
using Godot;

namespace Selfcraft.Game.World;

/// <summary>
/// Umriss eines Rumpfs in der Szene. <paramref name="At"/>: Mitte und Drehung; <paramref name="Size"/>: Länge nach vorn und nach hinten, halbe
/// Breite; <paramref name="Bend"/>: wie bauchig Bug und Heck sind (größer ist eckiger).
/// </summary>
public readonly record struct HullShape(Vector4 At, Vector4 Size, Vector4 Bend);

/// <summary>
/// Schollen im Rumpf weglassen. Der unsichtbare Deckel der Boote (<see cref="HullMask"/>) hält nur ab, was nach ihm gezeichnet wird, also das
/// Wasser. Schollen sind undurchsichtig und kommen vor ihm dran, darum schneidet der Shader der Blöcke sie am Umriss des Rumpfs ab.
/// </summary>
public static partial class BlockMaterials
{
    /// <summary>So viele Boote zwischen Schollen gelten höchstens zugleich (Länge der Felder im Shader).</summary>
    public const int MaxHulls = 8;

    private const string HullCut = """

        uniform int hull_count = 0;
        uniform vec4 hull_at[8];
        uniform vec4 hull_size[8];
        uniform vec4 hull_bend[8];

        bool in_hull(vec3 p) {
            for (int i = 0; i < hull_count; i++) {
                vec3 d = p - hull_at[i].xyz;
                if (abs(d.y - 0.5) > 1.2) continue;
                float hs = sin(hull_at[i].w), hc = cos(hull_at[i].w);
                float along = hs * d.x + hc * d.z, across = (hc * d.x - hs * d.z) / hull_size[i].z;
                float reach = along < 0.0 ? -along / hull_size[i].x : along / hull_size[i].y;
                if (across * across + pow(reach, along < 0.0 ? hull_bend[i].x : hull_bend[i].y) < 1.0) return true;
            }
            return false;
        }

        """;

    private static readonly Vector4[] HullAt = new Vector4[MaxHulls], HullSize = new Vector4[MaxHulls], HullBend = new Vector4[MaxHulls];
    private static int _hullCount;

    /// <summary>Boote zwischen Eisschollen, in jedem Bild. Ohne solche, und solange sie still liegen, kostet es nichts.</summary>
    public static void SetHulls(List<HullShape> hulls)
    {
        if (hulls.Count == 0 && _hullCount == 0) return;
        bool same = hulls.Count == _hullCount;
        for (int i = 0; i < hulls.Count; i++)
        {
            same &= HullAt[i] == hulls[i].At && HullSize[i] == hulls[i].Size;
            (HullAt[i], HullSize[i], HullBend[i]) = (hulls[i].At, hulls[i].Size, hulls[i].Bend);
        }
        if (same) return;
        _hullCount = hulls.Count;
        Opaque.Put("hull_count", _hullCount);
        BothSides.Put("hull_count", _hullCount);
        Opaque.Put("hull_at", HullAt);
        BothSides.Put("hull_at", HullAt);
        Opaque.Put("hull_size", HullSize);
        BothSides.Put("hull_size", HullSize);
        Opaque.Put("hull_bend", HullBend);
        BothSides.Put("hull_bend", HullBend);
    }
}
