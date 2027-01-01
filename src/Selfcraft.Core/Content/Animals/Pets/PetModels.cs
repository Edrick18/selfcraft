using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using A = Selfcraft.Core.Content.Animals.PetArt;

namespace Selfcraft.Core.Content.Animals
{
    /// <summary>Körbchen, Hundehütte, Napf, Mausefalle, Halsband, Pfeife und Leckerli aus Quadern (Pixel, 16 je Block).</summary>
    public static class PetModels
    {
        private static ModelBox B(float x0, float y0, float z0, float x1, float y1, float z1, int tile, int end = -1, int top = -1, int grain = -1) =>
            new(x0, y0, z0, x1, y1, z1, tile, end, TopTile: top, Grain: grain);

        public static IReadOnlyList<ModelBox>? Block(ushort id, int t)
        {
            if (id == PetIds.Basket) return Basket(t);
            if (PetIds.IsBowl(id)) return Bowl(t, PetIds.Portions(id));
            if (PetIds.IsKennel(id)) return Models.Quartered(Kennel(t), id - PetIds.Kennel + 3);
            return PetIds.IsTrap(id) ? Models.Quartered(Trap(t, (id - PetIds.Trap) / 4), (id - PetIds.Trap) % 4 + 3) : null;
        }

        public static IReadOnlyList<ModelBox>? Item(ushort id, int t) => id switch
        {
            PetIds.Collar => Collar(t),
            PetIds.Treat => Treats(t),
            PetIds.Whistle => Whistle(t),
            _ => null,
        };

        /// <summary>Ein Achteck aus Wandstücken um die Mitte (<paramref name="cx"/>, <paramref name="cz"/>); die Ecken greifen ineinander.</summary>
        private static IEnumerable<ModelBox> Ring(float cx, float cz, float outer, float thick, float y0, float y1, int tile, int top = -1)
        {
            float half = outer * 0.4142f;
            for (int k = 0; k < 8; k++)
            {
                bool odd = (k & 1) != 0;
                float lift = odd ? 0.05f : 0, h = odd ? half - 0.04f : half;
                yield return new ModelBox(cx - h, y0 + lift, cz + outer - thick, cx + h, y1 - lift, cz + outer, tile, TopTile: top, RotY: k * 45, Ox: cx, Oy: 0, Oz: cz);
            }
        }

        /// <summary>Flache achteckige Scheibe aus drei Quadern, die sich nicht überlappen.</summary>
        private static IEnumerable<ModelBox> Disc(float cx, float cz, float r, float y0, float y1, int tile)
        {
            float a = r * 0.5f;
            yield return B(cx - a, y0, cz - r, cx + a, y1, cz + r, tile);
            yield return B(cx - r, y0, cz - a, cx - a, y1, cz + a, tile);
            yield return B(cx + a, y0, cz - a, cx + r, y1, cz + a, tile);
        }

        // ---------------- Blöcke ----------------

        /// <summary>Geflochtenes Körbchen mit dickem Kissen, vorn eine niedrige Stelle zum Hineinsteigen.</summary>
        private static List<ModelBox> Basket(int t)
        {
            List<ModelBox> l = [.. Disc(8, 8, 6.2f, 0.05f, 0.6f, t + A.Wicker)];
            int k = 0;
            foreach (var b in Ring(8, 8, 7.3f, 0.9f, 0, 3.4f, t + A.Wicker)) l.Add(k++ == 0 ? b with { Y1 = 2.1f } : b);
            k = 0;
            foreach (var b in Ring(8, 8, 7.55f, 1.4f, 3.35f, 4.3f, t + A.WickerRim)) l.Add(k++ == 0 ? b with { Y0 = 2.05f, Y1 = 2.9f } : b);
            l.AddRange(Disc(8, 8, 5.9f, 0.6f, 1.7f, t + A.Cushion));
            l.AddRange(Disc(8, 8, 5.1f, 1.7f, 2.25f, t + A.Cushion));
            // der gestopfte Wulst am Rand und die Knöpfe in der Mulde
            l.Add(B(4.9f, 2.25f, 3.2f, 11.1f, 2.7f, 4.5f, t + A.Cushion));
            l.Add(B(3.1f, 2.25f, 5.6f, 4.3f, 2.65f, 10.4f, t + A.Cushion));
            l.Add(B(11.7f, 2.25f, 5.6f, 12.9f, 2.65f, 10.4f, t + A.Cushion));
            l.Add(B(7.6f, 2.25f, 7.6f, 8.4f, 2.4f, 8.4f, t + A.Cord));
            return l;
        }

        /// <summary>Hundehütte, die Öffnung nach Westen, der First längs X: Stülpschalung, Schindeldach, Stroh am Boden.</summary>
        private static List<ModelBox> Kennel(int t)
        {
            int board = t + A.Board, end = t + A.BoardEnd, shingle = t + A.Shingle, straw = t + A.Straw;
            List<ModelBox> l =
            [
                B(1.6f, 0.1f, 1.7f, 14.5f, 1, 14.3f, board, end, grain: 0),
                B(2.1f, 1, 2.2f, 13.9f, 1.9f, 13.8f, straw),
                new(4, 1.9f, 4.5f, 10.5f, 2.3f, 5.3f, straw, RotY: 24, Ox: 7, Oy: 2, Oz: 5), new(5, 1.9f, 9.5f, 12, 2.25f, 10.2f, straw, RotY: -31, Ox: 8, Oy: 2, Oz: 10),
                new(0.9f, 0.9f, 7, 4.2f, 1.3f, 7.5f, straw, RotY: 18, Ox: 2, Oy: 1, Oz: 7), new(0.7f, 0.9f, 9, 3.6f, 1.2f, 9.4f, straw, RotY: -22, Ox: 2, Oy: 1, Oz: 9),
            ];
            // Eckpfosten
            foreach (float x in new[] { 0.8f, 14f })
            foreach (float z in new[] { 0.8f, 14f }) l.Add(B(x, 0, z, x + 1.2f, 9.9f, z + 1.2f, board, end));
            // Seitenwände aus drei Brettern, jedes steht über das untere
            for (int k = 0; k < 3; k++)
            {
                float y = k * 3.25f + 0.05f, out_ = k * 0.1f;
                l.Add(B(2, y, 1.25f - out_, 14, y + 3.25f, 2, board, end, grain: 0));
                l.Add(B(2, y, 14, 14, y + 3.25f, 14.75f + out_, board, end, grain: 0));
                l.Add(B(14, y, 2, 14.75f + out_, y + 3.25f, 14, board, end)); // Rückwand
                if (k < 2) l.AddRange([B(1.25f - out_, y, 2, 2, y + 3.25f, 4.4f, board, end), B(1.25f - out_, y, 11.6f, 2, y + 3.25f, 14, board, end)]);
            }
            // über der Öffnung, mit gestuftem Bogen
            l.AddRange([B(1.05f, 6.55f, 2, 2, 9.8f, 4.4f, board, end), B(1.05f, 6.55f, 11.6f, 2, 9.8f, 14, board, end), B(1.1f, 8.9f, 4.4f, 2, 9.8f, 11.6f, board, end),
                B(1.15f, 7.9f, 4.4f, 2, 8.9f, 5.5f, board, end), B(1.15f, 7.9f, 10.5f, 2, 8.9f, 11.6f, board, end),
                // der Rahmen der Öffnung
                B(0.75f, 1, 4, 1.35f, 7.9f, 4.7f, t + A.Bow), B(0.75f, 1, 11.3f, 1.35f, 7.9f, 12, t + A.Bow), B(0.7f, 8.8f, 4.9f, 1.3f, 9.5f, 11.1f, t + A.Bow), B(0.72f, 1, 4.7f, 1.6f, 1.5f, 11.3f, t + A.Bow)]);
            // Giebel: Stufen, deren Ecken im Dach stecken
            const float slope = 0.671f, step = 1.16f;
            for (int k = 0; k < 4; k++)
            {
                float y0 = 9.8f + k * step, y1 = y0 + step, z = 1.15f + System.Math.Max(0, y1 - 1.2f - 9.8f) / slope;
                l.Add(B(1.2f - k * 0.03f, y0, z, 2, y1, 16 - z, board, end));
                l.Add(B(14, y0, z, 14.8f + k * 0.03f, y1, 16 - z, board, end));
            }
            l.Add(B(0.85f, 10.5f, 6.2f, 1.25f, 12, 9.8f, t + A.TrapWood, end)); // Namensbrett
            l.Add(B(0.75f, 10.95f, 7.4f, 0.9f, 11.5f, 8.6f, t + A.Bow));
            // Dach: je Seite drei Reihen Schindeln, die obere liegt auf der unteren
            const float ridge = 14.45f;
            foreach (int side in new[] { 1, -1 })
                for (int k = 0; k < 3; k++)
                {
                    float from = 7.1f - k * 3.4f, to = k == 0 ? 10.6f : from + 4.1f, up = 0.12f + k * 0.28f, inset = 0.3f - k * 0.12f;
                    from = System.Math.Max(from, 0);
                    var (z0, z1) = side > 0 ? (8 + from, 8 + to) : (8 - to, 8 - from);
                    l.Add(new ModelBox(inset, ridge + up - 0.25f, z0, 16 - inset, ridge + up + 0.55f, z1, shingle, end, RotX: side * 33.9f, Ox: 8, Oy: ridge, Oz: 8));
                }
            l.Add(B(0, 15.1f, 7.1f, 16, 15.95f, 8.9f, t + A.Bow, end, grain: 0));
            return l;
        }

        /// <summary>Gedrechselter Napf mit dickem Rand, das Futter steigt mit jeder Portion.</summary>
        private static List<ModelBox> Bowl(int t, int portions)
        {
            int wood = t + A.Turned, food = t + A.Food;
            List<ModelBox> l = [.. Disc(8, 8, 2.9f, 0, 0.7f, wood), .. Ring(8, 8, 3.5f, 0.7f, 0.25f, 2.1f, wood), .. Ring(8, 8, 3.8f, 0.85f, 2.05f, 2.7f, wood)];
            if (portions <= 0) return l;
            float top = 0.9f + portions * 0.5f;
            l.AddRange(Disc(8, 8, 2.75f, 0.7f, top, food));
            (float X, float Z, float R, float Turn)[] bits = [(6.9f, 7.2f, 0.75f, 20), (9.1f, 8.1f, 0.8f, 52), (7.7f, 9.4f, 0.7f, 75), (8.3f, 6.7f, 0.55f, 38)];
            for (int k = 0; k <= portions; k++)
            {
                var (x, z, r, turn) = bits[k];
                l.Add(new ModelBox(x - r, top - 0.1f, z - r, x + r, top + 0.45f + k * 0.07f, z + r, food, RotY: turn, Ox: x, Oy: top, Oz: z));
            }
            return l;
        }

        /// <summary>Schlagfalle aus Holz und gedrehter Schnur, vorn im Westen; 0 entspannt, 1 gespannt mit Köder, 2 mit Maus.</summary>
        private static List<ModelBox> Trap(int t, int state)
        {
            int wood = t + A.TrapWood, cord = t + A.Cord, bow = t + A.Bow;
            List<ModelBox> l =
            [
                B(3.4f, 0, 5.6f, 12.6f, 0.75f, 10.4f, wood, t + A.BoardEnd, grain: 0),
                B(7.45f, 0.75f, 5.9f, 8.55f, 1.75f, 10.1f, cord), B(7.65f, 1.75f, 6.1f, 8.35f, 1.95f, 9.9f, cord),
                B(7.2f, 0.75f, 5.35f, 8.8f, 1.9f, 5.9f, bow), B(7.2f, 0.75f, 10.1f, 8.8f, 1.9f, 10.65f, bow),
                B(4.3f, 0.75f, 7.3f, 5.9f, 0.95f, 8.7f, bow), // Trittbrettchen
            ];
            bool set = state == 1;
            float lift = state == 2 ? 1.05f : 0;
            float X(float x) => set ? 16 - x : x;
            ModelBox Arm(float x0, float y, float z0, float x1, float z1) => B(System.Math.Min(X(x0), X(x1)), y + lift, z0, System.Math.Max(X(x0), X(x1)), y + 0.42f + lift, z1, bow);
            l.Add(Arm(4, 1, 6.05f, 7.5f, 6.45f));
            l.Add(Arm(4, 1, 9.55f, 7.5f, 9.95f));
            l.Add(Arm(3.6f, 0.97f, 6, 4.05f, 10));
            if (set)
            {
                l.AddRange([B(5.4f, 1.5f, 7.85f, 12.3f, 1.75f, 8.15f, bow), B(4.55f, 0.95f, 7.45f, 5.7f, 1.75f, 8.55f, t + A.Bait), B(4.8f, 1.75f, 7.7f, 5.4f, 1.95f, 8.2f, t + A.Bait)]);
                return l;
            }
            if (state != 2) return l;
            int fur = t + A.Fur, pink = t + A.Pink, dark = t + A.Hole;
            l.AddRange([
                B(4.6f, 0.95f, 7.05f, 7.3f, 2, 8.95f, fur), B(5, 2, 7.35f, 7, 2.3f, 8.65f, fur), B(3.1f, 0.85f, 7.25f, 4.6f, 1.9f, 8.75f, fur), B(2.4f, 0.9f, 7.6f, 3.1f, 1.45f, 8.4f, fur),
                B(2.2f, 1.05f, 7.85f, 2.4f, 1.3f, 8.15f, pink), B(4, 1.9f, 7.1f, 4.25f, 2.45f, 7.7f, pink), B(4, 1.9f, 8.3f, 4.25f, 2.45f, 8.9f, pink),
                B(3.1f, 1.45f, 7.18f, 3.45f, 1.7f, 7.25f, dark), B(3.1f, 1.45f, 8.75f, 3.45f, 1.7f, 8.82f, dark),
                B(7.3f, 1.95f, 7.85f, 9.6f, 2.2f, 8.15f, pink), B(9.6f, 0.75f, 7.85f, 12, 0.98f, 8.12f, pink), B(9.4f, 0.98f, 7.86f, 9.62f, 1.95f, 8.14f, pink),
                B(4.9f, 0.75f, 6.6f, 5.3f, 1, 7.05f, pink), B(4.9f, 0.75f, 8.95f, 5.3f, 1, 9.4f, pink)]);
            return l;
        }

        // ---------------- Gegenstände ----------------

        private static List<ModelBox> Collar(int t) =>
        [
            .. Ring(8, 8, 5.4f, 0.6f, 0.2f, 2.4f, t + A.Strap),
            // Schnalle vorn, Ring und Marke
            B(6.6f, 0, 13.35f, 7.05f, 2.6f, 13.8f, t + A.Buckle), B(8.95f, 0, 13.35f, 9.4f, 2.6f, 13.8f, t + A.Buckle), B(7.05f, 2.2f, 13.35f, 8.95f, 2.6f, 13.75f, t + A.Buckle), B(7.05f, 0, 13.35f, 8.95f, 0.4f, 13.75f, t + A.Buckle),
            B(7.85f, 0.4f, 13.45f, 8.15f, 2.2f, 13.65f, t + A.Buckle),
            B(9.9f, 0.6f, 13, 10.3f, 1, 14.4f, t + A.Buckle), B(9.3f, 0.35f, 14.2f, 10.9f, 0.6f, 15.8f, t + A.Buckle),
        ];

        /// <summary>Drei Hundekuchen, wie kleine Knochen geformt.</summary>
        private static List<ModelBox> Treats(int t)
        {
            var l = new List<ModelBox>();
            (float X, float Y, float Z, float Turn)[] at = [(6, 0, 5.5f, 18), (9.6f, 0, 10.4f, -28), (8.2f, 1.25f, 8, 64)];
            foreach (var (x, y, z, turn) in at)
            {
                ModelBox P(float x0, float z0, float x1, float z1, float high) => new(x + x0, y, z + z0, x + x1, y + high, z + z1, t + A.Biscuit, RotY: turn, Ox: x, Oy: y, Oz: z);
                l.AddRange([P(-2.6f, -0.85f, 2.6f, 0.85f, 1.2f), P(-4, -1.75f, -2.5f, -0.1f, 1.3f), P(-4, 0.1f, -2.5f, 1.75f, 1.3f), P(2.5f, -1.75f, 4, -0.1f, 1.3f), P(2.5f, 0.1f, 4, 1.75f, 1.3f)]);
            }
            return l;
        }

        /// <summary>Pfeife aus einem Röhrenknochen mit Schnur zum Umhängen.</summary>
        private static List<ModelBox> Whistle(int t)
        {
            int bone = t + A.Ivory, dark = t + A.Hole, cord = t + A.Cord;
            return
            [
                B(3, 0.35f, 7, 12, 1.85f, 9, bone, dark), B(3.1f, 0.1f, 7.3f, 11.9f, 2.1f, 8.7f, bone, dark),
                B(1.9f, 0.3f, 7.15f, 3, 1.5f, 8.85f, bone), // Mundstück
                B(4.6f, 2.1f, 7.5f, 5.6f, 2.16f, 8.5f, dark), B(8.3f, 2.1f, 7.65f, 8.95f, 2.16f, 8.35f, dark),
                B(11.1f, 0, 6.85f, 11.7f, 2.3f, 9.15f, cord),
                new(11.6f, 0.4f, 8.1f, 15, 0.9f, 8.6f, cord, RotY: 38, Ox: 11.6f, Oy: 0.5f, Oz: 8.3f), new(11.6f, 0.4f, 7.5f, 15, 0.9f, 8, cord, RotY: -38, Ox: 11.6f, Oy: 0.5f, Oz: 7.7f),
                B(13.9f, 0.3f, 5.8f, 14.45f, 0.85f, 10.2f, cord),
            ];
        }
    }
}

namespace Selfcraft.Core.Meshing
{
    public static partial class Models
    {
        /// <summary>Ein Modell um so viele Viertel um die Blockmitte gedreht (Paket Animals: Hütte und Falle).</summary>
        internal static List<ModelBox> Quartered(List<ModelBox> parts, int turns) => Quarters(parts, turns & 3);
    }
}
