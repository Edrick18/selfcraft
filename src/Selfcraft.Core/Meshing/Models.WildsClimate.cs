using Selfcraft.Core.Gen;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

// Wildnis, Gruppe Klimazonen: Modelle der Blöcke ab BlockIds.ClimateFrom
public static partial class Models
{
    /// <summary>So viele Abwandlungen hat dieser Block (mindestens 1); der Mesher wählt nach der Stelle in der Welt.</summary>
    private static int ClimateVariants(ushort id) => id switch
    {
        BlockIds.CactusStem => 1,
        BlockIds.CactusTop => 4,
        BlockIds.CactusArms or BlockIds.BarrelCactus or BlockIds.OrganCactus => 8,
        BlockIds.PricklyPear => 12,
        BlockIds.SavannaGrass or BlockIds.Heather or BlockIds.DryGrassTuft or BlockIds.SilverGrass => 12,
        >= BlockIds.DryShrub and <= BlockIds.Lichen => 8,
        _ => 1,
    };

    /// <summary>Modell eines Blocks der Gruppe, oder null (kein Modellblock).</summary>
    private static IReadOnlyList<ModelBox>? ClimateModel(ushort id, int variant)
    {
        var sketch = new ClimateSketch(id * 977 + variant);
        switch (id)
        {
            case BlockIds.CactusStem: sketch.Column(8, 8, CactusRadius, 0, 16, 0); break;
            case BlockIds.CactusArms: sketch.CactusArms(variant); break;
            case BlockIds.CactusTop: sketch.CactusTop(variant); break;
            case BlockIds.BarrelCactus: sketch.BarrelCactus(variant); break;
            case BlockIds.PricklyPear: sketch.PricklyPear(); break;
            case BlockIds.OrganCactus: sketch.OrganCactus(); break;
            case BlockIds.DryShrub: sketch.Tufts(ClimateTile.DryShrub, 2, 5.5f, 7.5f, 9, 15, 1.5f); break;
            case BlockIds.DryGrassTuft: sketch.Tufts(ClimateTile.DryGrass, 2, 4, 6.5f, 6, 11, 2.5f); break;
            case BlockIds.SavannaGrass: sketch.Tufts(ClimateTile.SavannaGrass, 3, 6.5f, 8.5f, 15, 25, 2.5f); break;
            case BlockIds.SilverGrass: sketch.Tufts(ClimateTile.SilverGrass, 2, 4, 6, 5, 9, 3); break;
            case BlockIds.CottonGrass: sketch.Tufts(ClimateTile.CottonGrass, 2, 5, 7, 9, 14, 2.5f); break;
            case BlockIds.Broom: sketch.Tufts(ClimateTile.Broom, 3, 6, 8.5f, 12, 21, 2); break;
            case BlockIds.Heather: sketch.Cushion(ClimateTile.Heather, ClimateTile.HeatherTop, 5, 3, 7); break;
            case BlockIds.DwarfShrub: sketch.Cushion(ClimateTile.DwarfShrub, ClimateTile.DwarfShrubTop, 4, 1.8f, 4.5f); break;
            case BlockIds.Lichen: sketch.Tufts(ClimateTile.LichenTuft, 3, 2.5f, 4, 2.5f, 4.5f, 4.5f); break;
            default: return null;
        }
        return sketch.Boxes;
    }

    /// <summary>Halbmesser des Säulenkaktus (Pixel).</summary>
    private const float CactusRadius = 4.4f;

    /// <summary>Baut Kakteen und Büschel mit Zufallswerten aus der Abwandlung: dieselbe Zahl gibt immer dasselbe Modell.</summary>
    private sealed class ClimateSketch(int seed)
    {
        private int _roll;

        public List<ModelBox> Boxes { get; } = [];

        private float Roll(float from, float to) => from + (to - from) * (float)Hashing.Unit(seed, _roll++, 0, 17);

        private static int Tile(ClimateTile t) => BlockRegistry.Tile(t);

        /// <summary>
        /// Stehende Säule aus zwei um 45° verdrehten Quadern: der Querschnitt ist ein Stern mit acht Kanten, das sind die Rippen des Kaktus.
        /// </summary>
        public void Column(float x, float z, float radius, float y0, float y1, float turn, ClimateTile skin = ClimateTile.CactusSkin)
        {
            float half = radius * 0.8f; // Kante des Quadrats; seine Ecken ragen auf 1,13 × Halbmesser
            for (int k = 0; k < 2; k++)
                Boxes.Add(new ModelBox(x - half, y0, z - half, x + half, y1 - k * 0.12f, z + half, Tile(skin), TopTile: Tile(ClimateTile.CactusCap),
                    RotY: turn + k * 45, Ox: x, Oy: y0, Oz: z));
        }

        /// <summary>Runde Kuppe auf einer Säule: Ringe, die wie bei einer Kugel schmaler werden.</summary>
        private void Dome(float x, float z, float radius, float y, float turn)
        {
            ReadOnlySpan<(float Up, float Wide)> rings = [(0.35f, 0.96f), (0.62f, 0.82f), (0.83f, 0.62f), (0.97f, 0.36f)];
            float from = y;
            foreach (var (up, wide) in rings)
            {
                Column(x, z, radius * wide, from, y + up * radius, turn);
                from = y + up * radius - 0.15f;
            }
        }

        private void Flower(float x, float y, float z, float size)
        {
            for (int k = 0; k < 2; k++)
                Boxes.Add(new ModelBox(x - size, y, z - size * 0.45f, x + size, y + size * 0.8f, z + size * 0.45f, Tile(ClimateTile.CactusFlower),
                    RotY: 20 + k * 90, Ox: x, Oy: y, Oz: z));
        }

        /// <summary>Glied mit ein bis drei Armen: ein kurzes Stück hinaus, dann nach oben, mit runder Spitze. Arme dürfen über den Block hinausragen.</summary>
        public void CactusArms(int variant)
        {
            Column(8, 8, CactusRadius, 0, 16, 0);
            int arms = variant < 3 ? 1 : variant < 7 ? 2 : 3;
            float turn = Roll(0, 360);
            for (int k = 0; k < arms; k++)
            {
                float out_ = Roll(8.4f, 10.2f), y = Roll(2, 7), up = Roll(6, 13), r = Roll(2.3f, 2.8f), a = turn + k * 360f / arms + Roll(-22, 22);
                var (s, c) = SinCos(a);
                // waagrechtes Stück und Knie (Drehung wie Models.Rotate: x' = x·c + z·s, z' = −x·s + z·c)
                float half = r * 0.8f;
                Boxes.Add(new ModelBox(8 + CactusRadius * 0.5f, y - half, 8 - half, 8 + out_ - 0.4f, y + half, 8 + half, Tile(ClimateTile.CactusSkin),
                    RotY: a, Ox: 8, Oy: 8, Oz: 8));
                Boxes.Add(new ModelBox(8 + CactusRadius * 0.5f, y - half * 0.7f, 8 - half * 1.25f, 8 + out_ + half * 0.6f, y + half * 0.7f, 8 + half * 1.25f, Tile(ClimateTile.CactusSkin),
                    RotY: a, Ox: 8, Oy: 8, Oz: 8));
                float x = 8 + out_ * c, z = 8 - out_ * s;
                Column(x, z, r, y - half * 0.6f, y + up, a);
                Dome(x, z, r, y + up - 0.1f, a);
            }
        }

        /// <summary>Kuppe des Säulenkaktus, bei jeder zweiten Abwandlung mit weißen Blüten im Kranz.</summary>
        public void CactusTop(int variant)
        {
            float y = 5 + variant * 1.3f;
            Column(8, 8, CactusRadius, 0, y, 0);
            Dome(8, 8, CactusRadius, y - 0.1f, 0);
            if (variant % 2 == 0) return;
            for (int k = 0; k < 3; k++)
            {
                var (s, c) = SinCos(Roll(0, 60) + k * 120);
                Flower(8 + c * 2.6f, y + 2.7f, 8 + s * 2.6f, 1.2f);
            }
        }

        /// <summary>Ein bis drei Kugeln; große tragen oben gelbe Blüten.</summary>
        public void BarrelCactus(int variant)
        {
            int balls = variant < 4 ? 1 : variant < 7 ? 2 : 3;
            float turn = Roll(0, 360);
            for (int k = 0; k < balls; k++)
            {
                var (s, c) = SinCos(turn + k * 360f / balls);
                float r = balls == 1 ? Roll(4, 5.8f) : Roll(2.6f, 4), far = balls == 1 ? 0 : 3.4f, x = 8 + c * far, z = 8 + s * far, spin = Roll(0, 45);
                ReadOnlySpan<(float Up, float Wide)> rings = [(0.3f, 0.8f), (1.1f, 1), (1.42f, 0.86f), (1.62f, 0.64f), (1.74f, 0.4f)];
                float from = 0;
                foreach (var (up, wide) in rings)
                {
                    Column(x, z, r * wide, from, up * r, spin);
                    from = up * r - 0.15f;
                }
                if (r > 3.2f)
                    for (int f = 0; f < 3; f++)
                    {
                        var (fs, fc) = SinCos(spin + f * 120);
                        Flower(x + fc * r * 0.34f, r * 1.68f, z + fs * r * 0.34f, 0.9f);
                    }
            }
        }

        /// <summary>Feigenkaktus: flache, ovale Glieder, die aufeinander sitzen und sich in verschiedene Richtungen neigen; am oberen Rand rote Früchte.</summary>
        public void PricklyPear()
        {
            int stems = Roll(0, 1) < 0.45f ? 2 : 1;
            for (int k = 0; k < stems; k++)
            {
                float turn = Roll(0, 180), x = 8 + (stems == 1 ? 0 : k * 5 - 2.5f), z = 8 + (stems == 1 ? 0 : Roll(-2.5f, 2.5f));
                Pad(x, 0, z, Roll(5, 6.4f), turn, Roll(-7, 7), depth: 0);
            }
        }

        private void Pad(float x, float y, float z, float height, float turn, float lean, int depth)
        {
            // Oval aus drei Quadern verschiedener Breite und Dicke; ihre abgestuften Ecken ergeben den runden Rand
            float w = height * 0.42f;
            ReadOnlySpan<(float Wide, float Low, float High, float Thick)> parts = [(0.62f, 0, 1, 0.62f), (0.86f, 0.1f, 0.92f, 0.74f), (1, 0.24f, 0.78f, 0.86f)];
            foreach (var (wide, low, high, thick) in parts)
                Boxes.Add(new ModelBox(x - w * wide, y + height * low, z - thick, x + w * wide, y + height * high, z + thick, Tile(ClimateTile.PearPad),
                    RotY: turn, RotZ: 0, RotX: lean, Ox: x, Oy: y, Oz: z));
            // Spitze des Glieds nach der Neigung (erst um X, dann um Y gedreht)
            var (sl, cl) = SinCos(lean);
            var (st, ct) = SinCos(turn);
            (float X, float Y, float Z) At(float side, float up)
            {
                float px = side, py = up * cl, pz = up * sl;
                return (x + px * ct + pz * st, y + py, z - px * st + pz * ct);
            }
            int children = depth == 0 ? 2 : depth == 1 && Roll(0, 1) < 0.55f ? 1 : 0;
            for (int k = 0; k < children; k++)
            {
                float side = children == 2 ? (k == 0 ? -0.6f : 0.6f) : Roll(-0.4f, 0.4f);
                var p = At(w * side, height * (0.88f - System.Math.Abs(side) * 0.12f));
                Pad(p.X, p.Y, p.Z, height * Roll(0.72f, 0.95f), turn + Roll(-65, 65), Roll(-24, 24), depth + 1);
            }
            if (children > 0) return;
            int fruits = (int)Roll(0, 3.6f);
            for (int k = 0; k < fruits; k++)
            {
                float side = fruits == 1 ? 0 : (k / (float)(fruits - 1) - 0.5f) * 1.3f;
                var p = At(w * side, height * (0.97f - side * side * 0.42f));
                Boxes.Add(new ModelBox(p.X - 0.55f, p.Y - 0.3f, p.Z - 0.55f, p.X + 0.55f, p.Y + 1.3f, p.Z + 0.55f, Tile(ClimateTile.PearFruit),
                    RotY: turn + 45, Ox: p.X, Oy: p.Y, Oz: p.Z));
            }
        }

        /// <summary>Orgelkaktus: fünf bis acht dünne Säulen verschiedener Höhe aus einem Fuß, die mittleren am höchsten.</summary>
        public void OrganCactus()
        {
            int pipes = 5 + (int)Roll(0, 3.99f);
            float turn = Roll(0, 360);
            for (int k = 0; k < pipes; k++)
            {
                bool inner = k == 0;
                var (s, c) = SinCos(turn + k * 360f / (pipes - 1) + Roll(-14, 14));
                float far = inner ? 0 : Roll(3.4f, 5.2f), r = Roll(1.5f, 2.1f), tall = inner ? Roll(17, 25) : Roll(6, 19), x = 8 + c * far, z = 8 + s * far, spin = Roll(0, 45);
                Column(x, z, r, 0, tall, spin);
                Dome(x, z, r, tall - 0.1f, spin);
            }
        }

        /// <summary>
        /// Büschel aus gekreuzten, ausgeschnittenen Flächen: jedes mit eigener Größe, Drehung und Lage. <paramref name="reach"/> ist die halbe
        /// Breite, <paramref name="spread"/> wie weit sie von der Mitte des Blocks abrücken (alles in Pixeln).
        /// </summary>
        public void Tufts(ClimateTile tile, int count, float minReach, float maxReach, float minHeight, float maxHeight, float spread)
        {
            float turn = Roll(0, 90);
            for (int k = 0; k < count; k++)
            {
                float x = 8 + Roll(-spread, spread), z = 8 + Roll(-spread, spread), half = Roll(minReach, maxReach) * 0.707f;
                Boxes.Add(new ModelBox(x - half, 0, z - half, x + half, Roll(minHeight, maxHeight), z + half, Tile(tile), Cross: true,
                    RotY: turn + k * 90f / count + Roll(-12, 12), Ox: x, Oy: 0, Oz: z));
            }
        }

        /// <summary>
        /// Niedriges Polster aus <paramref name="count"/> Büscheln: gekreuzte Zweige und in jedem eine dünne, geneigte, ausgeschnittene Deckfläche,
        /// damit es auch von oben dicht aussieht. Kein Quader steht senkrecht, sonst sähe man Kästen.
        /// </summary>
        public void Cushion(ClimateTile side, ClimateTile cover, int count, float minHeight, float maxHeight)
        {
            float turn = Roll(0, 360);
            for (int k = 0; k < count; k++)
            {
                var (s, c) = SinCos(turn + k * 360f / count + Roll(-25, 25));
                float far = k == 0 ? Roll(0, 1.5f) : Roll(2.8f, 5), x = 8 + c * far, z = 8 + s * far, half = Roll(3, 4.4f), tall = Roll(minHeight, maxHeight), spin = Roll(0, 90);
                Boxes.Add(new ModelBox(x - half, 0, z - half, x + half, tall + 1.5f, z + half, Tile(side), Cross: true, RotY: spin, Ox: x, Oy: 0, Oz: z));
                Boxes.Add(new ModelBox(x - half, tall - 0.3f, z - half, x + half, tall, z + half, Tile(cover), TopTile: Tile(cover),
                    RotX: Roll(-14, 14), RotY: spin + 45, RotZ: Roll(-14, 14), Ox: x, Oy: tall, Oz: z));
            }
        }
    }
}
