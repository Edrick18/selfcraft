using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Stuff = Selfcraft.Core.Items.Metal; // hier gibt es schon eine Methode Metal

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Schilde als Körper: die Vorderseite zeigt nach +Z, die Mitte liegt im Ursprung. Die Fläche ist aus Pixelzellen gebaut, der Umriss
/// kommt von der Größe (Stahl läuft unten spitz zu), das Aussehen vom Werkstoff: Holz aus Brettern mit Lederrand, Kupfer gehämmert und
/// genietet, Bronze mit erhabenen Ringen, Eisen mit Bändern und Buckel, Stahl mit dunklem Saum und Mittelgrat. Hinten sitzen Griff und
/// Riemen. Die Inventarbilder werden aus diesen Körpern gezeichnet.
/// </summary>
public static partial class Models
{
    private static readonly Dictionary<ushort, IReadOnlyList<ModelBox>> ShieldCache = new();

    /// <summary>Körper eines Schilds, oder null, wenn der Gegenstand keiner ist.</summary>
    public static IReadOnlyList<ModelBox>? Shield(ushort itemId)
    {
        if (ItemRegistry.Shield(itemId) is not { } info) return null;
        lock (Lock)
        {
            if (!ShieldCache.TryGetValue(itemId, out var boxes)) ShieldCache[itemId] = boxes = Separate(Content.HomeShields.Is(itemId) ? HomeShield(itemId) : BuildShield(info));
            return boxes;
        }
    }

    /// <summary>Halbe Breite je Pixelzeile, von oben nach unten.</summary>
    private static float[] ShieldOutline(ShieldSize size, bool pointed) => (size, pointed) switch
    {
        (ShieldSize.Buckler, false) => [1.5f, 3.5f, 3.5f, 4.5f, 4.5f, 4.5f, 3.5f, 3.5f, 1.5f],
        (ShieldSize.Round, false) => [2.5f, 4.5f, 5.5f, 5.5f, 6.5f, 6.5f, 6.5f, 6.5f, 6.5f, 5.5f, 5.5f, 4.5f, 2.5f],
        (ShieldSize.Tower, false) => [4, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 4],
        (ShieldSize.Buckler, true) => [3.5f, 4.5f, 4.5f, 4.5f, 4.5f, 4.5f, 3.5f, 2.5f, 1.5f, 0.5f],
        (ShieldSize.Round, true) => [3.5f, 5.5f, 6.5f, 6.5f, 6.5f, 6.5f, 6.5f, 5.5f, 5.5f, 4.5f, 3.5f, 2.5f, 1.5f, 0.5f],
        _ => [5, 5, 5, 5, 5, 5, 5, 5, 5, 4, 4, 3, 3, 2, 2, 1],
    };

    private static List<ModelBox> BuildShield(ShieldInfo s)
    {
        float[] half = ShieldOutline(s.Size, s.Metal == Stuff.Steel);
        int rows = half.Length, cols = (int)(2 * half.Max());
        float Cx(int i) => -cols / 2f + i + 0.5f;
        float Cy(int j) => rows / 2f - j - 0.5f;
        bool Inside(int i, int j) => i >= 0 && i < cols && j >= 0 && j < rows && MathF.Abs(Cx(i)) < half[j];
        bool Rim(int i, int j) => Inside(i, j) && !(Inside(i - 1, j) && Inside(i + 1, j) && Inside(i, j - 1) && Inside(i, j + 1));
        bool NextToRim(int i, int j) => Inside(i, j) && !Rim(i, j) && (Rim(i - 1, j) || Rim(i + 1, j) || Rim(i, j - 1) || Rim(i, j + 1));
        // der Turmschild ist gewölbt: die äußeren Spalten liegen weiter hinten
        float Bend(int i) => s.Size == ShieldSize.Tower && MathF.Abs(Cx(i)) > 3 ? -0.7f : 0;

        int wood = BlockRegistry.TileToolWood, dark = BlockRegistry.TileLogSide, endGrain = BlockRegistry.TileWoodEnd;
        int leather = BlockRegistry.TileToolLeather, cord = BlockRegistry.TileToolCord;
        int plate = s.Metal is { } metal ? ToolMaterials.SurfaceTile(metal) : wood;
        int light = s.Metal is { } bright ? ToolMaterials.EdgeTile(bright) : endGrain;
        bool tower = s.Size == ShieldSize.Tower, buckler = s.Size == ShieldSize.Buckler;

        // Nieten auf dem Rand in acht Richtungen (beim Turmschild also auch in den Ecken)
        var rivets = new HashSet<(int, int)>();
        foreach (var (dx, dy) in new[] { (0f, 1f), (0f, -1f), (1f, 0f), (-1f, 0f), (0.7f, 0.7f), (-0.7f, 0.7f), (0.7f, -0.7f), (-0.7f, -0.7f) })
        {
            var best = (I: 0, J: 0, Score: float.MinValue);
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < cols; i++)
                {
                    if (!Rim(i, j)) continue;
                    float score = Cx(i) * dx + Cy(j) * dy - 0.1f * MathF.Abs(Cx(i) * dy - Cy(j) * dx);
                    if (score > best.Score) best = (i, j, score);
                }
            rivets.Add((best.I, best.J));
        }

        (int Tile, float Z0, float Z1)? Front(int i, int j)
        {
            if (!Inside(i, j)) return null;
            float x = Cx(i), y = Cy(j), bend = Bend(i);
            (int, float, float) Cell(int tile, float z1, float z0 = -0.5f) => (tile, z0 + bend, z1 + bend);
            bool rim = Rim(i, j);
            switch (s.Metal)
            {
                case null: // Bretter mit dunklen Fugen, Lederrand mit Stichen
                    if (rim) return Cell((i + 2 * j) % 3 == 0 ? cord : leather, 0.85f, -0.7f);
                    if (tower && (j == 3 || j == rows - 4)) return Cell(MathF.Abs(MathF.Abs(x) - 2.5f) < 0.1f ? cord : endGrain, 0.95f);
                    return i == cols / 3 || i == cols - 1 - cols / 3 ? Cell(dark, 0.25f) : Cell(wood, 0.5f);
                case Stuff.Copper: // Hammerschläge, heller Rand, Nieten
                    if (rim) return rivets.Contains((i, j)) ? Cell(light, 1.35f, -0.7f) : Cell(plate, 0.85f, -0.7f);
                    return ((i + 3 * j) % 7) switch
                    {
                        0 or 4 => Cell(BlockRegistry.TileToolMetal0 + 1, 0.2f), // Delle
                        2 => Cell(light, 0.65f),                                // Buckelchen, das glänzt
                        _ => Cell(plate, 0.5f),
                    };
                case Stuff.Bronze or Stuff.BismuthBronze or Stuff.BlackBronze: // erhabene Ringe
                {
                    if (rim) return Cell(buckler ? plate : light, 0.95f, -0.7f);
                    float d = tower ? MathF.Max(MathF.Abs(x) * 1.4f, MathF.Abs(y)) : MathF.Sqrt(x * x + y * y);
                    if (s.Metal == Stuff.BlackBronze && !rim && MathF.Abs(MathF.Abs(x) - MathF.Abs(y)) < 0.6f && d > 2.5f) return Cell(light, 1.25f); // Knöpfe auf den Schrägen
                    bool ring = s.Size switch
                    {
                        ShieldSize.Buckler => d is >= 2.7f and < 3.5f,
                        ShieldSize.Round => d is >= 3.3f and < 4.4f,
                        _ => d is >= 4.2f and < 5.4f,
                    };
                    return ring ? Cell(light, 0.95f) : Cell(plate, 0.5f);
                }
                case Stuff.Iron: // Bänder über Kreuz mit dunklen Nieten
                {
                    if (rim) return Cell(light, 0.85f, -0.7f);
                    bool band = MathF.Abs(x) < 1 || (tower ? MathF.Abs(MathF.Abs(y) - 4.5f) < 0.6f : MathF.Abs(y) < 0.6f);
                    if (band && NextToRim(i, j)) return Cell(dark, 1.3f);
                    return band ? Cell(light, 0.95f) : Cell(plate, 0.5f);
                }
                case Stuff.MeteoricIron or Stuff.Silver or Stuff.Gold: // Models.Metalwork.cs
                    return LaterShieldCell(s, x, y, i, j, rim, NextToRim(i, j), plate, light) is var (tile, z) ? Cell(tile, z, rim ? -0.7f : -0.5f) : null;
                default: // Stahl: dunkler Saum, Mittelgrat, Winkel
                    if (rim) return Cell(light, 0.9f, -0.7f);
                    if (NextToRim(i, j)) return Cell(BlockRegistry.TileToolMetal0 + 2, 0.5f);
                    if (MathF.Abs(x) < 1) return Cell(light, 1.05f);
                    // ein Winkel, der zur Spitze zeigt (beim Turmschild zwei)
                    float v = y - MathF.Abs(x) * 0.75f;
                    bool chevron = tower ? MathF.Abs(v - 1) < 0.5f || MathF.Abs(v + 4) < 0.5f : MathF.Abs(v + (buckler ? 2.5f : 3.5f)) < 0.5f;
                    return chevron ? Cell(light, 0.8f) : Cell(plate, 0.5f);
            }
        }

        var list = new List<ModelBox>();
        ShieldRuns(list, cols, rows, Front);
        // Holzfutter hinter dem Blech; am Rand sieht man auch von hinten das Metall
        if (s.Metal is not null)
            ShieldRuns(list, cols, rows, (i, j) => Inside(i, j) && !Rim(i, j) && !NextToRim(i, j) ? (wood, -0.85f + Bend(i), -0.5f + Bend(i)) : null);

        // Buckel in der Mitte, auf dem Pixelraster: bei ungerader Breite um 1 Pixel, sonst um 2 Pixel herum
        float c = cols % 2 == 0 ? 0 : 0.5f;
        void Dome(float r, float z0, float z1, int tile)
        {
            if (r <= 1)
            {
                list.Add(new ModelBox(-r, -r, z0, r, r, z1, tile));
                return;
            }
            // rundes Stück aus zwei gekreuzten Quadern
            list.Add(new ModelBox(-r, -r + 1, z0, r, r - 1, z1, tile));
            list.Add(new ModelBox(-r + 1, -r, z0, r - 1, r, z1 - 0.02f, tile));
        }
        float big = tower ? 2 : 2.5f; // beim Buckler deckt der Buckel fast die halbe Scheibe
        switch (s.Metal)
        {
            case null:
                Dome(big, 0.5f, 1.4f, endGrain);
                Dome(1 - c, 1.4f, 1.9f, leather);
                break;
            case Stuff.Steel:
                list.Add(new ModelBox(-1.5f, -1.5f, 0.6f, 1.5f, 1.5f, 1.6f, plate, RotZ: 45));
                list.Add(new ModelBox(-0.7f, -0.7f, 1.6f, 0.7f, 0.7f, 2.2f, light, RotZ: 45));
                break;
            default:
                bool darkFoot = s.Metal == Stuff.Iron || s.Metal == Stuff.Bronze && buckler;
                Dome(big, 0.5f, 1.5f, darkFoot ? plate : light);
                Dome(big - 1, 1.5f, 2.2f, darkFoot ? light : plate);
                break;
        }

        // Rückseite: Griff auf zwei Stegen, bei den großen dazu ein Armriemen
        float grip = tower ? 1.5f : 0;
        list.Add(new ModelBox(-2.5f, grip - 0.6f, -2.3f, 2.5f, grip + 0.6f, -1.6f, dark));
        list.Add(new ModelBox(-2.5f, grip - 0.6f, -1.6f, -1.6f, grip + 0.6f, -0.5f, dark));
        list.Add(new ModelBox(1.6f, grip - 0.6f, -1.6f, 2.5f, grip + 0.6f, -0.5f, dark));
        if (!buckler)
        {
            float strap = tower ? -3.5f : 2;
            list.Add(new ModelBox(-3, strap, -1.5f, 3, strap + 1.2f, -0.85f, leather));
        }
        return list;
    }

    /// <summary>Fasst gleiche Zellen einer Zeile zu einem Quader zusammen.</summary>
    private static void ShieldRuns(List<ModelBox> into, int cols, int rows, Func<int, int, (int Tile, float Z0, float Z1)?> cell)
    {
        for (int j = 0; j < rows; j++)
        {
            int i = 0;
            while (i < cols)
            {
                if (cell(i, j) is not { } first) { i++; continue; }
                int end = i + 1;
                while (end < cols && cell(end, j) == first) end++;
                float y1 = rows / 2f - j;
                into.Add(new ModelBox(-cols / 2f + i, y1 - 1, first.Z0, -cols / 2f + end, y1, first.Z1, first.Tile));
                i = end;
            }
        }
    }
}
