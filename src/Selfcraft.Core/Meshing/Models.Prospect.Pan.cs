using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

// Waschpfanne (Steinzeit): Die Pfanne selbst ist ein Gefäß (Models.FormsVessel.cs), hier liegen die schweren Körner auf ihrem Boden.
public static partial class Models
{
    private static IReadOnlyList<ModelBox>? PanItem(ushort id) => null; // keine eigenen Gegenstände

    /// <summary>
    /// Wohin sich der Saum legt (Grad von +Z nach +X): In der Hand ist die Pfanne gedreht und zum Auge gekippt, die Körner sammeln sich an der
    /// tiefsten Stelle, also vorn.
    /// </summary>
    private const float LipDegrees = 35;

    /// <summary>So weit sind die Haufen zweier Sorten auf dem Saum auseinander (Grad).</summary>
    private const float HeapDegrees = 58;

    /// <summary>Wo die Körner eines Haufens liegen: Abstand von der Mitte der Pfanne und Versatz längs des Saums, in Pixeln. Bei „etwas“ nur die ersten.</summary>
    private static readonly (float R, float T)[] GrainSpots =
        [(3.45f, -0.35f), (3.3f, 0.7f), (2.55f, 0.15f), (3.5f, -1.4f), (3.45f, 1.7f), (2.6f, -0.95f), (2.5f, 1.2f), (1.75f, 0.1f), (1.85f, -0.9f)];

    /// <summary>So viele Körner je Sorte zeigt die Pfanne bei „etwas“ und bei „viel“.</summary>
    public const int FewGrains = 3;
    public static int ManyGrains => GrainSpots.Length;

    /// <summary>Die Körner einer leeren Pfanne (<see cref="ItemStack.Extra"/>) in Pixeln von der Blockecke, ein Haufen je Sorte, zusammen ein Saum am Boden.</summary>
    public static IReadOnlyList<ModelBox> PanGrains(int extra)
    {
        var list = new List<ModelBox>();
        var kinds = Panning.GrainsOf(extra).ToList();
        for (int i = 0; i < kinds.Count; i++)
        {
            var (ore, amount) = kinds[i];
            float middle = LipDegrees + (i - (kinds.Count - 1) / 2f) * HeapDegrees;
            for (int n = 0; n < (amount == 1 ? FewGrains : ManyGrains); n++)
            {
                var (r, t) = GrainSpots[n];
                float at = middle * MathF.PI / 180 + t / r, x = 8 + MathF.Sin(at) * r, z = 8 + MathF.Cos(at) * r;
                int roll = (ore * 7 + n * 5 + 3) % 8; // jedes Korn etwas anders groß, hoch und gedreht, immer gleich
                var (w, h, d) = ore switch
                {
                    OreScan.Gold => (1.0f, 0.34f, 0.7f),    // Flitter: flach
                    OreScan.Tin => (0.72f, 0.72f, 0.72f),   // Würfelchen
                    OreScan.Iron => (1.05f, 0.5f, 0.66f),   // längliche Brocken
                    OreScan.Coal => (0.95f, 0.56f, 0.8f),   // Splitter mit blanker Bruchfläche
                    OreScan.Chrome => (0.78f, 0.62f, 0.78f), // kantige Körner
                    OreScan.Lead => (0.9f, 0.76f, 0.9f),    // Würfel, die größten von allen
                    _ => (0.86f, 0.6f, 0.86f),              // Kupfer: rundliche grüne Körner
                };
                float size = 0.86f + roll * 0.035f;
                w *= size;
                d *= size;
                // wo sich zwei berühren, darf nichts flimmern: keine zwei Nachbarn gleich hoch, sonst dieser etwas niedriger oder höher
                float wish = PanFloor + h * size, top = wish;
                for (int k = 1; top < PanFloor + 0.22f || list.Any(b => MathF.Abs(b.Y1 - top) < 0.07f && MathF.Abs(b.Ox - x) + MathF.Abs(b.Oz - z) < 2); k++)
                    top = wish + (k % 2 == 0 ? 0.07f : -0.07f) * ((k + 1) / 2);
                list.Add(new(x - w / 2, PanFloor - 0.5f, z - d / 2, x + w / 2, top, z + d / 2, Prospecting.GrainTile(ore),
                    RotY: at * 180 / MathF.PI + roll * 23, Ox: x, Oz: z, TopTile: ore == OreScan.Coal && n % 2 == 0 ? Prospecting.CoalGlintTile : ore == OreScan.Chrome && n % 3 == 0 ? Prospecting.ChromeGlintTile : -1,
                    Hide: 1 << 1)); // unten steckt es im Boden
            }
        }
        return list;
    }

    /// <summary>Netz der leeren Waschpfanne mit ihren Körnern, sonst wie <see cref="Item"/>.</summary>
    public static MeshData PanMesh(int extra)
    {
        var m = new MeshData();
        Emit(m, [.. ItemForm(ItemIds.WashPan)!, .. PanGrains(extra)], -0.5f, -0.5f, -0.5f, 1, 0);
        return m;
    }
}
