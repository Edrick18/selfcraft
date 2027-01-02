using Selfcraft.Core.Content;
using Selfcraft.Core.World;
using T = Selfcraft.Core.Content.RelicTiles;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Die Formen des Pakets Relics: Fossilien im Gestein, Wandstücke, Skelettteile, Kiste vom Meeresgrund, Pinsel. Skelette blicken im Plan nach Norden (−z), ihre Wirbelsäule
/// läuft durch die Blockmitte, damit die Teile aneinander anschließen.
/// </summary>
public static partial class Models
{
    private static ModelBox Rl(float x0, float y0, float z0, float x1, float y1, float z1, int tile, float tilt = 0, float turn = 0, float roll = 0, int piece = 0) =>
        new(x0, y0, z0, x1, y1, z1, T.Tile(tile), RotX: tilt, RotY: turn, RotZ: roll, Ox: (x0 + x1) / 2, Oy: (y0 + y1) / 2, Oz: (z0 + z1) / 2, Du: piece * 0.37f % 1, Dv: piece * 0.53f % 1);

    /// <summary>Körper eines Blocks des Pakets, null für volle Würfel.</summary>
    internal static IReadOnlyList<ModelBox>? RelicBlock(ushort id) =>
        RelicIds.IsSeaChest(id) ? FurnitureTurn(RelicIds.FacingOf(id), SeaChest(!RelicIds.IsShutSeaChest(id)))
        : RelicIds.IsWall(id) ? FurnitureTurn(RelicIds.FacingOf(id), WallFossil(RelicIds.WallKindOf(id)))
        : RelicIds.IsPart(id) ? FurnitureTurn(RelicIds.FacingOf(id), SkeletonPart(RelicIds.PartOf(id)))
        : RelicIds.IsFossil(id) && RelicIds.StageOf(id) != FossilStage.Buried ? FossilInRock(RelicIds.HostOf(id), RelicIds.FamilyOf(id), RelicIds.StageOf(id))
        : null;

    internal static IReadOnlyList<ModelBox>? RelicThing(ushort id)
    {
        switch (id)
        {
            case RelicIds.Brush: // Knochengriff, Zwinge aus Schnur, Borsten; liegt schräg wie anderes Werkzeug
                return [Rl(7.2f, 1, 7.4f, 8.8f, 8.6f, 8.8f, T.Bone), Rl(6.6f, 8.6f, 7, 9.4f, 10.4f, 9.2f, T.Dark), Rl(6.1f, 10.4f, 6.8f, 9.9f, 15, 9.4f, T.Hair), Rl(6.9f, 15, 7.3f, 9.1f, 15.9f, 8.9f, T.Hair, piece: 1)];
            case RelicIds.Shard:
                return [Rl(4, 4, 6.4f, 9.4f, 7.6f, 9, T.Bone, 0, 0, 24), Rl(8, 7.4f, 6.8f, 12.4f, 10.2f, 9.2f, T.Mother, 0, 0, -18, 1), Rl(6, 10.4f, 7, 9.4f, 12.4f, 8.8f, T.Shell, 0, 0, 40, 2)];
            default: return null;
        }
    }

    // ---------------- Kiste vom Meeresgrund ----------------

    private static List<ModelBox> SeaChest(bool open)
    {
        int wood = 1, iron = 3;
        var m = new List<ModelBox>
        {
            Rl(1, 0, 3, 15, 1.4f, 13, wood), Rl(1, 1.4f, 3, 15, 8, 4.3f, wood, piece: 1), Rl(1, 1.4f, 11.7f, 15, 8, 13, wood, piece: 2),
            Rl(1, 1.4f, 4.3f, 2.3f, 8, 11.7f, wood, piece: 3), Rl(13.7f, 1.4f, 4.3f, 15, 8, 11.7f, wood, piece: 4),
            Rl(3, 0.2f, 2.5f, 4.6f, 8.2f, 3, iron), Rl(11.4f, 0.2f, 2.5f, 13, 8.2f, 3, iron, piece: 1), Rl(3, 0.2f, 13, 4.6f, 8.2f, 13.5f, iron, piece: 2), Rl(11.4f, 0.2f, 13, 13, 8.2f, 13.5f, iron, piece: 3),
        };
        float y = 8.05f;
        if (!open)
        {
            m.Add(Rl(0.7f, y, 2.7f, 15.3f, y + 2, 13.3f, wood, piece: 5));
            m.Add(Rl(0.7f, y + 2, 4, 15.3f, y + 3.4f, 12, wood, piece: 6));
            foreach (float x in new[] { 3f, 11.4f })
            {
                m.Add(Rl(x, y, 2.2f, x + 1.6f, y + 2.5f, 2.7f, iron));
                m.Add(Rl(x, y + 3.4f, 3.8f, x + 1.6f, y + 3.9f, 12.2f, iron, piece: 1));
            }
            m.Add(Rl(7, 5.6f, 2.3f, 9, 9.2f, 3, iron, piece: 2)); // Schloss
            return m;
        }
        // der Deckel lehnt hinten, innen nur noch Sand und Scherben
        m.Add(Rl(0.7f, 7.6f, 13.6f, 15.3f, 17.6f, 15.4f, wood, piece: 5));
        m.Add(Rl(2.4f, 1.4f, 4.4f, 13.6f, 3, 11.6f, T.DustyBone));
        m.Add(Rl(8.4f, 3, 6, 11, 4, 8.2f, 7, 0, 20));
        return m;
    }

    // ---------------- Fossil im Gestein ----------------

    private static List<ModelBox> FossilInRock(ushort host, FossilFamily family, FossilStage stage)
    {
        int rock = BlockRegistry.Get(host).TileSide;
        ModelBox Stone(float x0, float y0, float z0, float x1, float y1, float z1, int piece = 0) => new(x0, y0, z0, x1, y1, z1, rock, Du: piece * 0.29f % 1, Dv: piece * 0.47f % 1);
        float deep = stage == FossilStage.Carved ? 1.1f : 2.6f;
        var m = new List<ModelBox> { Stone(deep, 0, deep, 16 - deep, 16 - deep, 16 - deep) };
        if (stage == FossilStage.Carved) // noch grobe Brocken ringsum
        {
            m.Add(Stone(0.1f, 0.1f, 0.1f, 5, 6.3f, 4.8f, 1));
            m.Add(Stone(10.2f, 0.2f, 0.2f, 15.9f, 4.4f, 5.6f, 2));
            m.Add(Stone(9.4f, 0.15f, 10.4f, 15.8f, 7.6f, 15.9f, 3));
            m.Add(Stone(0.2f, 0.25f, 11, 4.4f, 4, 15.8f, 4));
        }
        int tile = stage == FossilStage.Clean ? family switch { FossilFamily.Bone => T.Bone, FossilFamily.Shell => T.Shell, _ => T.Carbon } : T.DustyBone;
        float top = 16 - deep, rise = stage == FossilStage.Carved ? 0.7f : stage == FossilStage.Dusty ? 1.2f : 1.5f;
        // dasselbe Stück an jeder Seite und oben, so sieht man es, wo immer der Stein offen liegt
        for (int side = 0; side < 5; side++)
        {
            var relief = new List<(float U, float V, float W, float H, float D)>();
            switch (family)
            {
                case FossilFamily.Bone:
                    relief.Add((4.2f, 10.3f, 7.8f, 1.9f, rise));
                    for (int i = 0; i < 4; i++) relief.Add((4.4f + i * 2, 4.4f + i * 0.5f, 0.95f, 5.9f - i * 0.5f, rise * 0.72f));
                    relief.Add((3.9f, 9.9f, 1.6f, 2.8f, rise * 1.2f));
                    relief.Add((10.8f, 9.9f, 1.6f, 2.8f, rise * 1.2f));
                    break;
                case FossilFamily.Shell:
                    for (int i = 0; i < 15; i++)
                    {
                        double a = i * 0.72, r = 3.9 * System.Math.Pow(0.87, i);
                        float size = (float)(2.5 * System.Math.Pow(0.91, i));
                        relief.Add((8 + (float)(System.Math.Cos(a) * r) - size / 2, 7.6f + (float)(System.Math.Sin(a) * r) - size / 2, size, size, rise * (0.66f + i * 0.021f)));
                    }
                    break;
                default:
                    relief.Add((7.6f, 3.4f, 0.9f, 9.2f, rise * 0.4f));
                    for (int i = 0; i < 6; i++)
                    {
                        float w = 3.9f - i * 0.5f;
                        relief.Add((7.6f - w, 4.4f + i * 1.35f, w, 0.7f, rise * 0.3f));
                        relief.Add((8.5f, 4.9f + i * 1.35f, w, 0.7f, rise * 0.3f));
                    }
                    break;
            }
            int n = 0;
            foreach (var (u, v, w, h, d) in relief)
            {
                float a = deep - d, b = deep + 0.3f, c = 16 - deep - 0.3f, e = 16 - deep + d, y0 = v - 1, y1 = v + h - 1; // tiefer als die Mitte, weil der Stein unten aufsitzt
                m.Add(side switch
                {
                    0 => Rl(u, y0, a, u + w, y1, b, tile, piece: n),
                    1 => Rl(16 - u - w, y0, c, 16 - u, y1, e, tile, piece: n),
                    2 => Rl(a, y0, 16 - u - w, b, y1, 16 - u, tile, piece: n),
                    3 => Rl(c, y0, u, e, y1, u + w, tile, piece: n),
                    _ => Rl(u, top - 0.3f, v, u + w, top + d, v + h, tile, piece: n),
                });
                n++;
            }
        }
        return m;
    }

    // ---------------- Wandstücke (die Wand liegt im Norden, z = 0) ----------------

    private static List<ModelBox> WallFossil(int kind)
    {
        var m = new List<ModelBox>();
        void Board(float x0, float y0, float x1, float y1) // geschliffene Platte auf einer dunklen Leiste
        {
            m.Add(Rl(x0, y0, 0.4f, x1, y1, 1.6f, T.Mother));
            m.Add(Rl(x0 + 1, y0 + 1, 0.05f, x1 - 1, y1 - 1, 0.4f, T.Plinth));
        }
        switch (kind)
        {
            case 0:
                Board(3, 3, 13, 13);
                Spiral(8, 7.7f, 3.7f, 2.6f, 17, 1.6f);
                break;
            case 1:
                Spiral(8, 7.8f, 6, 4.1f, 21, 0.3f);
                break;
            case 2: // Trilobit: Kopfschild, Spindel mit Ringen, Schwanzschild
                Board(3, 2, 13, 14);
                m.Add(Rl(5, 9.8f, 1.5f, 11, 12.2f, 2.7f, T.Carbon));
                m.Add(Rl(6.8f, 9.4f, 1.5f, 9.2f, 12.8f, 3.3f, T.Carbon, piece: 1));
                m.Add(Rl(4.5f, 8.4f, 1.5f, 5.5f, 11, 2.3f, T.Carbon, piece: 2));
                m.Add(Rl(10.5f, 8.4f, 1.5f, 11.5f, 11, 2.3f, T.Carbon, piece: 3));
                for (int i = 0; i < 6; i++)
                {
                    float w = 2.9f - i * 0.26f, y = 8.5f - i * 0.95f;
                    m.Add(Rl(8 - w, y, 1.5f, 8 + w, y + 0.7f, 2.4f - i * 0.05f, T.Carbon, piece: i));
                    m.Add(Rl(7.3f + i * 0.05f, y - 0.1f, 1.5f, 8.7f - i * 0.05f, y + 0.78f, 3 - i * 0.07f, T.Carbon, piece: i + 7));
                }
                m.Add(Rl(6.9f, 2.9f, 1.5f, 9.1f, 3.9f, 2.2f, T.Carbon, piece: 4));
                break;
            case 3: // Seelilie: Stiel aus Gliedern, Kelch, Arme
                Board(3.5f, 1, 12.5f, 15);
                for (int i = 0; i < 9; i++) m.Add(Rl(7.3f + (i % 2) * 0.15f, 1.8f + i * 0.85f, 1.5f, 8.7f - (i % 2) * 0.15f, 2.5f + i * 0.85f, 2.5f - (i % 2) * 0.2f, T.Shell, piece: i));
                m.Add(Rl(6.6f, 9.3f, 1.5f, 9.4f, 10.7f, 3, T.Shell, piece: 3));
                for (int i = 0; i < 6; i++)
                {
                    float x = 5.2f + i * 0.98f, up = 13.9f - System.Math.Abs(i - 2.5f) * 0.55f;
                    m.Add(Rl(x, 10.5f + System.Math.Abs(i - 2.5f) * 0.1f, 1.5f, x + 0.6f, up, 2.35f + (i % 2) * 0.2f, T.Shell, 0, 0, (2.5f - i) * 5, i + 4));
                }
                break;
            default: // Platte mit gemaltem Abdruck
            {
                int tile = T.Tile(T.Print + kind - 4);
                m.Add(new(1.5f, 1.5f, 0.4f, 14.5f, 14.5f, 1.9f, T.Tile(T.Mother)));
                m.Add(new(2.4f, 2.4f, 1.9f, 13.6f, 13.6f, 2.2f, tile, Du: 0, Dv: 0, Zoom: 16f / 11.2f));
                m.Add(Rl(2.5f, 2.5f, 0.05f, 13.5f, 13.5f, 0.4f, T.Plinth));
                break;
            }
        }
        return m;

        void Spiral(float cx, float cy, float radius, float width, int pieces, float from)
        {
            for (int i = 0; i < pieces; i++)
            {
                double a = -0.6 + i * 0.56, r = radius * System.Math.Pow(0.9, i), size = width * System.Math.Pow(0.915, i);
                float x = cx + (float)(System.Math.Cos(a) * r), y = cy + (float)(System.Math.Sin(a) * r), half = (float)size / 2, high = from + (float)(size * 0.62 + i * 0.017);
                m.Add(Rl(x - half, y - half * 0.84f, from - 0.1f, x + half, y + half * 0.84f, high, T.Shell, 0, 0, (float)(a * 180 / System.Math.PI % 90), i));
            }
        }
    }

    // ---------------- Skelettteile ----------------

    private sealed class Bones
    {
        public readonly List<ModelBox> Boxes = [];
        private int _n;

        public void Add(float x0, float y0, float z0, float x1, float y1, float z1, float tilt = 0, float roll = 0, int tile = T.Bone) => Boxes.Add(Rl(x0, y0, z0, x1, y1, z1, tile, tilt, 0, roll, ++_n));

        /// <summary>Dasselbe links und rechts der Mitte; x zählt von der Mitte nach außen.</summary>
        public void Pair(float x0, float y0, float z0, float x1, float y1, float z1, float tilt = 0, float roll = 0)
        {
            Add(8 + x0, y0, z0, 8 + x1, y1, z1, tilt, roll);
            Add(8 - x1, y0, z0, 8 - x0, y1, z1, tilt, -roll);
        }

        /// <summary>Wirbel von z0 bis z1, die Höhe läuft von y0 nach y1, die Dicke von a nach b; mit Dornfortsätzen der Länge <paramref name="spine"/>.</summary>
        public void Spine(float z0, float z1, float y0, float y1, float a, float b, float spine = 1.5f)
        {
            int n = System.Math.Max(1, (int)MathF.Round((z1 - z0) / 2.7f));
            float step = (z1 - z0) / n;
            for (int i = 0; i < n; i++)
            {
                float t = (i + 0.5f) / n, y = y0 + (y1 - y0) * t, s = a + (b - a) * t, z = z0 + step * i;
                Add(8 - s / 2, y - s / 2, z + step * 0.09f, 8 + s / 2, y + s / 2, z + step * 0.91f);
                if (spine > 0) Add(8 - s * 0.14f, y + s / 2 - 0.1f, z + step * 0.32f, 8 + s * 0.14f, y + s / 2 + spine, z + step * 0.78f, 12);
                if (s > 1.7f) Pair(s / 2 - 0.1f, y - s * 0.16f, z + step * 0.36f, s / 2 + s * 0.42f, y + s * 0.12f, z + step * 0.66f);
            }
        }

        /// <summary>Rippen von z0 bis z1: oben vom Wirbel weg, außen hinab, unten wieder nach innen.</summary>
        public void Ribs(float z0, float z1, int count, float top, Func<float, float> wide, Func<float, float> deep)
        {
            for (int i = 0; i < count; i++)
            {
                float t = count == 1 ? 0.5f : i / (count - 1f), z = z0 + (z1 - z0) * t, w = wide(t), d = deep(t), e = i * 0.013f;
                Pair(0.7f, top - 0.9f - e, z, w * 0.72f, top - 0.1f - e, z + 0.8f, 0, -14);
                Pair(w * 0.66f, top - 0.45f * d, z + 0.03f, w * 0.66f + 0.85f, top - 0.6f - e, z + 0.83f, 0, 16);
                Pair(w * 0.84f, top - 0.84f * d, z + 0.06f, w * 0.84f + 0.8f, top - 0.38f * d, z + 0.86f, 0, -8);
                Pair(w * 0.46f, top - d - e, z + 0.02f, w * 0.9f, top - d + 0.75f - e, z + 0.78f, 0, 20);
            }
        }

        /// <summary>Flosse aus Knochenplättchen, schräg nach hinten und außen.</summary>
        public void Paddle(float y, float z, float length, float width)
        {
            for (int i = 0; i < (int)(length / 1.7f); i++)
            {
                float w = width * (1 - i * 0.11f), x = 3.2f + i * 1.75f, back = z + i * 0.85f, low = y - i * 0.55f;
                for (int k = 0; k < 3; k++) Pair(x, low - 0.3f + k * 0.03f, back + k * w / 3, x + 1.45f, low + 0.45f + k * 0.03f, back + (k + 0.82f) * w / 3);
            }
        }

        /// <summary>Eisenstab vom Sockel bis unter den Knochen.</summary>
        public void Rod(float y, float z, float x = 8) => Add(x - 0.32f, 0, z - 0.32f, x + 0.32f, y, z + 0.32f, tile: T.Dark);

        public void Teeth(float y, float z0, float z1, int count, float x, float size, bool down)
        {
            for (int i = 0; i < count; i++)
            {
                float z = z0 + (z1 - z0) * i / count;
                Pair(x, down ? y - size * (0.7f + i % 2 * 0.3f) : y, z, x + 0.42f, down ? y + 0.1f : y + size * (0.7f + i % 2 * 0.3f), z + 0.5f);
            }
        }
    }

    private static List<ModelBox> SkeletonPart(int part)
    {
        var b = new Bones();
        switch (part)
        {
            // Fischsaurier: lange Schnauze, großes Auge, Flossen, Sichelschwanz; die Wirbelsäule auf Höhe 9
            case 0:
                b.Add(7.1f, 7.2f, -6, 8.9f, 8.3f, 2); b.Add(6.5f, 7.1f, 2, 9.5f, 9.3f, 6.6f); b.Add(5.6f, 7, 6.6f, 10.4f, 11.2f, 13); b.Add(6.5f, 7.6f, 13, 9.5f, 10.6f, 16);
                b.Add(7.2f, 5.9f, -5.4f, 8.8f, 6.7f, 3, -3); b.Add(6.3f, 5.5f, 3, 9.7f, 6.6f, 11.4f, -4);
                b.Pair(2.3f, 7.9f, 7.6f, 2.75f, 10.6f, 8.3f); b.Pair(2.3f, 7.9f, 10.9f, 2.75f, 10.6f, 11.6f); b.Pair(2.32f, 10.3f, 8.1f, 2.8f, 11, 11.1f); b.Pair(2.32f, 7.5f, 8.1f, 2.8f, 8.2f, 11.1f);
                b.Add(5.4f, 8.2f, 8.3f, 10.6f, 10.3f, 10.9f, tile: T.Dark);
                b.Teeth(7.25f, -5.6f, 5.6f, 11, 0.45f, 0.75f, down: true);
                b.Rod(5.6f, 7);
                break;
            case 1:
                b.Spine(0, 16, 9.2f, 9.6f, 2.6f, 2.7f, 1.9f);
                b.Ribs(1, 14.4f, 6, 9.6f, t => 4.3f + t * 1.1f, t => 6 + t * 0.9f);
                b.Paddle(4.6f, 1.6f, 9, 3.6f);
                b.Rod(8, 8);
                break;
            case 2:
                b.Spine(0, 16, 9.6f, 8.8f, 2.7f, 2.1f, 1.8f);
                b.Ribs(0.6f, 13, 6, 9.6f, t => 5.3f - t * 2.6f, t => 6.6f - t * 3.2f);
                b.Paddle(5.2f, 10, 5.4f, 2.4f);
                b.Rod(8.1f, 8);
                break;
            case 3:
                b.Spine(0, 11, 8.8f, 6.4f, 2, 1.1f, 1.1f);
                b.Add(7.4f, 1, 12, 8.6f, 6.6f, 13.3f, 28); b.Add(7.5f, 5.6f, 11.6f, 8.5f, 13.6f, 13.2f, 26); // der untere Lappen mit der Wirbelsäule, der obere
                b.Add(7.55f, 12, 14.4f, 8.45f, 16.4f, 15.6f, 30); b.Add(7.6f, 3.2f, 9.9f, 8.4f, 7, 11, 24);
                b.Rod(7.1f, 5);
                break;
            // Schlangenhalssaurier: kleiner Kopf auf langem Hals
            case 4:
                b.Add(6.8f, 13.2f, 1, 9.2f, 14.6f, 5); b.Add(6.1f, 13.1f, 5, 9.9f, 15.8f, 9.6f); b.Add(6.9f, 12, 1.4f, 9.1f, 12.8f, 8.8f, -4); b.Add(5.9f, 14, 6, 10.1f, 15.1f, 7.5f, tile: T.Dark);
                b.Teeth(13.25f, 1.2f, 5, 5, 0.7f, 1.1f, down: true); b.Teeth(12.7f, 1.6f, 5, 4, 0.6f, 0.9f, down: false);
                b.Spine(9.6f, 16, 13.8f, 12.6f, 1.7f, 1.8f, 0.7f);
                b.Rod(13, 12.6f);
                break;
            case 5:
                b.Spine(0, 16, 12.6f, 9.4f, 1.8f, 2.4f, 1);
                b.Rod(10.2f, 8);
                break;
            case 6:
                b.Spine(0, 16, 9.4f, 9.8f, 2.4f, 2.8f, 1.7f);
                b.Ribs(1.4f, 14.6f, 6, 9.8f, t => 4.6f + t * 1.8f, t => 5.6f + t * 1.5f);
                b.Pair(1.2f, 3.3f, 1.2f, 4.8f, 4, 5.4f, 0, 8);
                b.Paddle(4.2f, 1.8f, 12, 3.4f);
                b.Rod(8.3f, 9);
                break;
            case 7:
                b.Spine(0, 16, 9.8f, 8.6f, 2.8f, 2.1f, 1.6f);
                b.Ribs(0.8f, 9.4f, 4, 9.8f, t => 6.2f - t * 2.6f, t => 6.9f - t * 2.8f);
                b.Pair(1.1f, 5.2f, 9.8f, 2, 9.2f, 11.8f, 0, 14); b.Pair(1.2f, 4.2f, 9.2f, 4, 4.9f, 14, 0, 6);
                b.Paddle(4.6f, 9.6f, 10, 3.1f);
                b.Rod(8, 6);
                break;
            case 8:
                b.Spine(0, 14, 8.6f, 4.4f, 2, 0.7f, 0.9f);
                b.Rod(6.2f, 6);
                break;
            // Raubsaurier: steht auf den Hinterbeinen, die Wirbelsäule auf Höhe 17
            case 9:
                b.Add(6.6f, 19, -4, 9.4f, 22.2f, 3); b.Add(5.8f, 19.2f, 3, 10.2f, 24, 8.6f); b.Add(6.7f, 22.2f, -2.6f, 9.3f, 23, 3, 6);
                b.Add(6.7f, 16.6f, -3.6f, 9.3f, 18, 4, -7); b.Add(6.1f, 16.8f, 4, 9.9f, 18.8f, 8, -7);
                b.Add(5.6f, 20.8f, 4.3f, 10.4f, 22.6f, 6.3f, tile: T.Dark); b.Add(6.4f, 20, -0.6f, 9.6f, 21.4f, 1.8f, tile: T.Dark);
                b.Teeth(19.1f, -3.8f, 4, 8, 0.95f, 1.5f, down: true); b.Teeth(17.9f, -3.4f, 3.4f, 7, 0.85f, 1.1f, down: false);
                b.Spine(8.2f, 16, 20.6f, 17.4f, 2, 2.4f, 1.3f);
                b.Rod(18, 12);
                break;
            case 10:
                b.Spine(0, 16, 17.4f, 17, 2.5f, 2.9f, 2.1f);
                b.Ribs(1, 14.2f, 6, 17.4f, t => 4.3f + t * 0.7f, t => 7.4f - t * 0.9f);
                b.Pair(2.4f, 10, 0.4f, 3.4f, 15.6f, 2, -12); // Schulterblatt, Oberarm, Unterarm, Krallen
                b.Pair(3.5f, 8.2f, -0.6f, 4.3f, 11.6f, 0.3f, 30); b.Pair(3.5f, 7.6f, -3.4f, 4.2f, 8.3f, 0, 6);
                b.Pair(3.2f, 6.4f, -4.3f, 3.6f, 8.2f, -3.7f, -20); b.Pair(4, 6.3f, -4.2f, 4.4f, 8.1f, -3.6f, -14);
                b.Rod(15.7f, 9);
                break;
            case 11:
                b.Spine(0, 16, 17, 16.4f, 2.9f, 2.5f, 2);
                b.Pair(1.3f, 15.4f, 3.4f, 2.3f, 19.2f, 10.4f); // Darmbein
                b.Pair(1.5f, 10.4f, 6.4f, 2.4f, 15.8f, 7.5f, -14); b.Pair(1.6f, 11.4f, 9.2f, 2.4f, 15.6f, 10.2f, 24);
                b.Pair(2.6f, 9, 4, 4.3f, 16.6f, 5.9f, -20); // Oberschenkel nach vorn, Schienbein zurück, Lauf, Zehen
                b.Pair(2.8f, 3.6f, 4.6f, 4.1f, 9.8f, 6, 30); b.Pair(2.9f, 0.9f, 5.7f, 3.9f, 4.6f, 6.9f, -16);
                b.Pair(2.2f, 0.05f, 2.4f, 2.9f, 0.9f, 5.8f); b.Pair(3.1f, 0.06f, 1.7f, 3.8f, 1, 5.9f); b.Pair(4, 0.05f, 2.4f, 4.7f, 0.9f, 5.8f);
                break;
            case 12:
                b.Spine(0, 16, 16.4f, 13.4f, 2.3f, 0.8f, 1.3f);
                b.Rod(14, 8);
                break;
            // Mammut: gebogene Stoßzähne, hoher Schädel, Säulenbeine; die Wirbelsäule auf Höhe 24
            case 13:
                b.Add(4.6f, 17.4f, 4, 11.4f, 26, 12); b.Add(5.4f, 26, 5.4f, 10.6f, 28, 11); b.Add(5.6f, 13.4f, 2.2f, 10.4f, 17.4f, 8); b.Add(5.9f, 11.2f, 5.6f, 10.1f, 13, 12.6f, -8);
                b.Add(4.3f, 19.6f, 5.2f, 11.7f, 22, 7.6f, tile: T.Dark); b.Add(6.8f, 18, 3.5f, 9.2f, 20.4f, 4.2f, tile: T.Dark);
                for (int i = 0; i < 8; i++) // Stoßzähne: hinab, nach vorn und wieder hinauf
                {
                    float a = i * 19 - 62, z = 2.4f - i * 1.75f, y = 12.4f - 5.4f * MathF.Sin(i / 7f * MathF.PI * 0.82f), s = 1.75f - i * 0.14f, x = 2.4f + i * 0.42f - (i > 4 ? (i - 4) * 0.5f : 0);
                    b.Pair(x, y, z - 1.1f, x + s, y + s, z + 1.2f, a * 0.55f);
                }
                b.Spine(12, 16, 23.6f, 24.2f, 2.8f, 3, 2);
                b.Rod(17.4f, 10);
                break;
            case 14:
                b.Spine(0, 16, 24.4f, 24, 3, 3, 4.2f);
                b.Ribs(3.6f, 15, 5, 24.4f, t => 6.4f + t * 0.5f, t => 12 - t * 0.5f);
                b.Pair(4.2f, 15.6f, 1.2f, 5.1f, 24, 5, -8); // Schulterblatt
                b.Pair(3.7f, 8.6f, 2.4f, 5.5f, 16.2f, 4.3f, 12); b.Pair(3.8f, 2, 2.9f, 5.3f, 9.2f, 4.4f, -6); b.Pair(3.2f, 0.05f, 1.6f, 5.9f, 2.2f, 4.9f);
                b.Rod(22.8f, 9);
                break;
            case 15:
                b.Spine(0, 11, 24, 20.4f, 3, 2.2f, 2);
                b.Ribs(0.6f, 3.4f, 2, 24, t => 6.6f - t * 0.8f, t => 11 - t * 2);
                b.Pair(1.6f, 17, 6, 5.6f, 23, 8.8f, 14); // Becken
                b.Pair(3.5f, 9, 6.8f, 5.3f, 18, 8.7f, -8); b.Pair(3.6f, 2, 7.6f, 5.1f, 9.6f, 9.1f, 6); b.Pair(3, 0.05f, 6.2f, 5.7f, 2.2f, 9.4f);
                b.Spine(11, 15.4f, 19.8f, 13.6f, 1.6f, 0.8f, 0);
                break;
            // Flugsaurier: die Flügel quer, in der Mitte der Körper mit langem Schnabel und Kamm
            case 16: Wing(left: true); break;
            case 18: Wing(left: false); break;
            case 17:
                b.Add(7.3f, 14.6f, -6, 8.7f, 15.6f, 2, -4); b.Add(7.4f, 13.6f, -5, 8.6f, 14.3f, 2.4f, -7); b.Add(6.8f, 14, 2, 9.2f, 16.6f, 5.6f); b.Add(7.7f, 16, 4.6f, 8.3f, 17.6f, 12, 20);
                b.Add(6.6f, 15, 3.2f, 9.4f, 16, 4.4f, tile: T.Dark);
                b.Spine(5.4f, 9, 14.2f, 11.8f, 1.5f, 1.8f, 0.5f);
                b.Spine(9, 15.4f, 11.4f, 8, 2, 1, 0.9f);
                b.Ribs(9, 12.6f, 3, 11.2f, t => 3.5f - t * 0.8f, t => 4.4f - t);
                b.Add(7.5f, 7, 7.4f, 8.5f, 9, 11, 10); // Brustbein
                b.Add(0, 11.2f, 7.7f, 6.6f, 12.3f, 8.8f, 0, 3); b.Add(9.4f, 11.2f, 7.7f, 16, 12.3f, 8.8f, 0, -3);
                b.Pair(1.2f, 4, 13.6f, 1.9f, 8.6f, 14.3f, 16); b.Pair(1.2f, 0.9f, 14.4f, 1.8f, 4.6f, 15, -8); b.Pair(1, 0.06f, 12.9f, 2, 0.8f, 15.2f);
                b.Rod(8, 10);
                break;
        }
        return b.Boxes;

        void Wing(bool left)
        {
            void Add(float x0, float y0, float z0, float x1, float y1, float z1, float roll = 0, float turn = 0)
            {
                if (!left) (x0, x1, roll, turn) = (16 - x1, 16 - x0, -roll, -turn);
                b.Boxes.Add(Rl(x0, y0, z0, x1, y1, z1, T.Bone, 0, turn, roll, b.Boxes.Count));
            }
            Add(8.6f, 11.4f, 7.8f, 16, 12.3f, 8.7f, -2); Add(8.6f, 11.3f, 6.9f, 15.4f, 11.9f, 7.5f, -2); // Elle und Speiche
            Add(7.2f, 11.2f, 6.6f, 8.6f, 12.7f, 9);
            for (int i = 0; i < 3; i++) Add(6.6f + i * 0.5f, 10.4f, 4.4f + i * 0.2f, 7 + i * 0.5f, 10.9f, 6.8f); // die drei freien Finger
            Add(1.6f, 11.6f, 8, 7.4f, 12.5f, 8.9f, -5, -8); Add(-4.6f, 11.9f, 9.2f, 1.7f, 12.6f, 9.9f, -2, -18); Add(-8, 11.9f, 11.4f, -4.3f, 12.4f, 11.9f, 3, -34); // der Flugfinger
            var rod = Rl(7.7f, 0, 7.7f, 8.3f, 11.3f, 8.3f, T.Dark);
            b.Boxes.Add(left ? rod : rod with { X0 = 7.7f, X1 = 8.3f });
        }
    }
}
