using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>Findlinge, liegende Stämme, angeschwemmte Stämme und Maulwurfshügel eines Rasterfelds.</summary>
public sealed partial class TerrainGenerator
{
    /// <summary>
    /// Anteil der Felder mit einem Findling in der Ebene und am Fuß steiler Hänge oder in felsigem Land; Anteil der Findlinge, um die
    /// weitere Brocken liegen (vorläufig von Claude; im Mittel etwa ein auffälliger Findling alle 80 Blöcke).
    /// </summary>
    public const double BoulderPlain = 0.3, BoulderFoot = 0.85, BoulderGroup = 0.6;

    /// <summary>So tief darf das Wasser sein, in dem ein Findling am Ufer noch steht.</summary>
    public const int BoulderShore = 2;

    /// <summary>
    /// Zwei Versuche je Feld für einen liegenden Stamm mit diesem Anteil (im geschlossenen Wald etwa alle 50 Blöcke einer), Länge von bis;
    /// Anteil mit Wurzelteller, mit einem Stumpf am Ende, bemoost (vorläufig von Claude).
    /// </summary>
    public const double LogShare = 0.6, UprootedShare = 0.45, SnappedShare = 0.5, MossyShare = 0.5;
    public const int LogMin = 3, LogMax = 8;

    /// <summary>Anteil der Felder mit Strand, in denen ein Stamm angeschwemmt liegt, und der Wiesenfelder mit Maulwurfshügeln.</summary>
    public const double DriftLogShare = 0.5, MoleShare = 0.14;

    /// <summary>
    /// Rechnet die Formen eines Felds, nur aus Startzahl und Stelle. Alles bleibt im Feld, darum braucht kein Feld seine Nachbarn, und
    /// Formen überschneiden sich nie.
    /// </summary>
    private sealed partial class DetailCell(TerrainGenerator gen, int cx, int cz)
    {
        private const int Size = DetailCellSize, Reach = 5;

        private readonly int _x0 = cx * Size, _z0 = cz * Size;
        private readonly bool[] _taken = new bool[Size * Size];
        private readonly List<DetailForm> _forms = [];

        public DetailForm[] Build()
        {
            Boulders();
            for (int slot = 0; slot < 2; slot++)
                if (Roll(200 + slot, 0) < LogShare)
                    for (int attempt = 0; attempt < 6 && !FallenLog(200 + slot, attempt); attempt++) { }
            if (Roll(300, 0) < DriftLogShare)
                for (int attempt = 0; attempt < 8 && !DriftLog(attempt); attempt++) { }
            if (Roll(400, 0) < MoleShare)
                for (int attempt = 0; attempt < 2 && !Molehills(attempt); attempt++) { }
            BeachFinds(); // Walgerippe, Bootswracks und einzelnes Strandgut (TerrainGenerator.BeachFinds.cs)
            return _forms.ToArray();
        }

        private double Roll(int salt, int k) => Hashing.Unit(gen.Seed + 9200 + salt, cx, k, cz);

        /// <summary>Zufällige Säule des Felds, von der aus eine Form nach allen Seiten Platz hat.</summary>
        private (int X, int Z) Spot(int salt, int attempt) =>
            (_x0 + Reach + (int)(Roll(salt, 10 + 2 * attempt) * (Size - 2 * Reach)), _z0 + Reach + (int)(Roll(salt, 11 + 2 * attempt) * (Size - 2 * Reach)));

        private bool Inside(int x, int z) => x >= _x0 && z >= _z0 && x < _x0 + Size && z < _z0 + Size;

        /// <summary>Darf hier etwas liegen: im Feld, noch frei, trocken (oder flaches Ufer), kein Stamm, kein Höhleneingang, nicht am Start?</summary>
        private bool Free(int x, int z, int depth = 0)
        {
            if (!Inside(x, z) || _taken[(z - _z0) * Size + x - _x0]) return false;
            var g = gen.GroundAt(x, z);
            if (g.Water - g.Height > depth || g.Flooded && gen.IsRiver(x, z)) return false;
            return !gen.IsCaveMouth(x, z) && !gen.TrunkAt(x, z) && !gen.DeadWoodAt(x, z) && !gen.OverhangNear(x, z, 1) && !gen.NearStart(x, z, StartClear);
        }

        /// <summary>Nimmt die Form auf und hält ihre Säulen samt <paramref name="margin"/> Säulen Rand frei; nicht auf dem Grundriss eines Bauwerks.</summary>
        private bool Add(DetailKind kind, int x, int z, List<DetailBlock> blocks, int margin)
        {
            int x0 = blocks.Min(b => b.X), x1 = blocks.Max(b => b.X), z0 = blocks.Min(b => b.Z), z1 = blocks.Max(b => b.Z);
            if (gen._structures.PlansIn(x0 - 1, z0 - 1, x1 + 1, z1 + 1).Count > 0) return false;
            _forms.Add(new DetailForm(kind, x, z, blocks.ToArray()));
            foreach (var b in blocks)
                for (int dz = -margin; dz <= margin; dz++)
                for (int dx = -margin; dx <= margin; dx++)
                    if (Inside(b.X + dx, b.Z + dz)) _taken[(b.Z + dz - _z0) * Size + b.X + dx - _x0] = true;
            return true;
        }

        // ---------------- Findlinge ----------------

        private void Boulders()
        {
            double roll = Roll(100, 0);
            if (roll >= BoulderFoot) return;
            for (int attempt = 0; attempt < 5; attempt++)
            {
                var (x, z) = Spot(100, attempt);
                // derselbe Wurf für alle Versuche: Felder mit mittlerem Wurf finden nur am Hang einen Platz, so sammeln sich Findlinge dort
                if (roll >= BoulderPlain + (BoulderFoot - BoulderPlain) * Rockiness(x, z)) continue;
                double size = Roll(101, attempt), more = Roll(102, attempt);
                double radius = size < 0.3 ? 1.4 + 0.6 * more : size < 0.7 ? 2.1 + 0.8 * more : 3 + 0.9 * more;
                if (!Boulder(x, z, radius, 0)) continue;
                int around = Roll(103, attempt) < BoulderGroup ? 2 + (int)(Roll(104, attempt) * 5) : (int)(Roll(104, attempt) * 2);
                for (int k = 0; k < around; k++) Companion(x, z, radius, k);
                return;
            }
        }

        /// <summary>0 in der Ebene bis 1 am Fuß eines steilen Hangs, in steilem Gelände und hoch in den Bergen.</summary>
        private double Rockiness(int x, int z)
        {
            int h = gen.SurfaceHeight(x, z), above = h, below = h;
            for (int k = 0; k < 8; k++)
            {
                double a = k * System.Math.PI / 4;
                int there = gen.SurfaceHeight(x + (int)(System.Math.Cos(a) * 9), z + (int)(System.Math.Sin(a) * 9));
                above = System.Math.Max(above, there);
                below = System.Math.Min(below, there);
            }
            return System.Math.Clamp(SmoothStep(4, 12, above - h) + 0.5 * SmoothStep(6, 14, h - below) + 0.5 * SmoothStep(Sea + 40, Sea + 70, h), 0, 1);
        }

        /// <summary>Ein Stein in der Nähe eines Findlings: ein kleinerer Findling, ein einzelner Brocken oder etwas Geröll.</summary>
        private void Companion(int bx, int bz, double radius, int k)
        {
            double U(int n) => Hashing.Unit(gen.Seed + 9310 + k, bx, n, bz);
            double a = U(0) * 2 * System.Math.PI, far = radius + 1.2 + U(1) * U(1) * 8;
            int x = bx + (int)System.Math.Round(System.Math.Cos(a) * far), z = bz + (int)System.Math.Round(System.Math.Sin(a) * far);
            if (U(2) < 0.22 && Boulder(x, z, 1.15 + 0.5 * U(3), 1 + k)) return;
            if (!Free(x, z)) return;
            int h = gen.SurfaceHeight(x, z);
            ushort rock = gen.RockUnder(bx, bz, gen.SurfaceHeight(bx, bz));
            ushort id = U(4) < 0.7 ? BlockIds.ErraticOf(rock, gen.MossFits(x, z, h, gen.TopAt(x, z)) && U(5) < 0.6) : BlockIds.RubbleOf(rock);
            Add(DetailKind.Boulder, x, z, [new DetailBlock(x, h + 1, z, id)], 0);
        }

        /// <summary>
        /// Ein Findling: ein gekipptes, ungleiches Ellipsoid, an dem einige ebene Flächen abgeschlagen sind und dessen Oberfläche rauscht, ein
        /// Viertel bis knapp die Hälfte im Boden. Am Hang steckt er bergseitig tiefer.
        /// </summary>
        private bool Boulder(int x, int z, double radius, int salt)
        {
            double U(int n) => Hashing.Unit(gen.Seed + 9330 + salt, x, n, z);
            double a = System.Math.Min(radius * (1 + 0.3 * U(1)), Reach - 0.8), b = radius * (0.75 + 0.3 * U(2)), c = radius * (0.72 + 0.28 * U(3));
            double turn = U(4) * System.Math.PI, lean = (U(5) - 0.5) * 0.9, ox = U(6) - 0.5, oz = U(7) - 0.5;
            double ct = System.Math.Cos(turn), st = System.Math.Sin(turn), cl = System.Math.Cos(lean), sl = System.Math.Sin(lean);
            var cuts = new (double X, double Y, double Z, double Far)[5];
            for (int k = 0; k < cuts.Length; k++)
            {
                double ny = U(10 + 4 * k) * 1.5 - 0.5, around = U(11 + 4 * k) * 2 * System.Math.PI, flat = System.Math.Sqrt(System.Math.Max(0, 1 - ny * ny));
                cuts[k] = (System.Math.Cos(around) * flat, ny, System.Math.Sin(around) * flat, 0.68 + 0.24 * U(12 + 4 * k));
            }

            int core = (int)System.Math.Ceiling(radius * 0.6), foot = int.MaxValue;
            for (int dz = -core; dz <= core; dz++)
            for (int dx = -core; dx <= core; dx++) foot = System.Math.Min(foot, gen.SurfaceHeight(x + dx, z + dz));
            double cy = foot + 1 + b * (0.05 + 0.45 * U(8));

            // Abstand von der Mitte, 1 an der Oberfläche
            double Far(int dx, int y, int dz)
            {
                double px = dx - ox, py = y + 0.5 - cy, pz = dz - oz;
                double qx = px * ct + pz * st, qz = pz * ct - px * st;
                double tx = (qx * cl + py * sl) / a, ty = (py * cl - qx * sl) / b, tz = qz / c;
                double far = System.Math.Sqrt(tx * tx + ty * ty + tz * tz);
                foreach (var cut in cuts) far = System.Math.Max(far, (tx * cut.X + ty * cut.Y + tz * cut.Z) / cut.Far);
                return far + gen._detail.Noise((x + dx) / 2.7, y / 2.7, (z + dz) / 2.7) * 0.16;
            }

            ushort rock = gen.RockUnder(x, z, gen.SurfaceHeight(x, z));
            var blocks = new List<DetailBlock>();
            int reach = System.Math.Min(Reach, (int)System.Math.Ceiling(a) + 1), top = (int)(cy + System.Math.Max(a, b)) + 1, lowest = int.MaxValue, highest = 0, peak = 0;
            for (int dz = -reach; dz <= reach; dz++)
            for (int dx = -reach; dx <= reach; dx++)
            {
                int h = Inside(x + dx, z + dz) ? gen.SurfaceHeight(x + dx, z + dz) : -1, first = blocks.Count, seen = 0, bottom = int.MaxValue;
                for (int y = System.Math.Max(h, foot) - 1; y <= top; y++)
                {
                    if (Far(dx, y, dz) >= 1) continue;
                    blocks.Add(new DetailBlock(x + dx, y, z + dz, rock));
                    bottom = System.Math.Min(bottom, y);
                    if (y > h) seen = y;
                }
                if (seen == 0)
                {
                    blocks.RemoveRange(first, blocks.Count - first); // hier liegt er ganz unter dem Boden
                    continue;
                }
                if (!Free(x + dx, z + dz, BoulderShore)) return false;
                for (int y = h + 1; y < bottom; y++) blocks.Add(new DetailBlock(x + dx, y, z + dz, rock)); // nichts hängt über
                lowest = System.Math.Min(lowest, h);
                highest = System.Math.Max(highest, h);
                peak = System.Math.Max(peak, seen);
            }
            // nicht an Wänden und Kanten, und er muss aus Boden und Wasser ragen
            if (blocks.Count == 0 || highest - lowest > radius + 1 || peak <= highest || peak <= gen.GroundAt(x, z).Water) return false;
            Weather(blocks, rock, mossy: gen.MossFits(x, z, gen.SurfaceHeight(x, z), gen.TopAt(x, z)));
            return Add(DetailKind.Boulder, x, z, blocks, 1);
        }

        /// <summary>
        /// Macht aus dem Gestein, an das irgendwo Luft kommt (auch über Eck), verwitterte Oberfläche (Findling). Der Kern bleibt
        /// Fels. Im Boden bleibt der Rand Erde, damit das Gras bis an den Stein reicht.
        /// </summary>
        private void Weather(List<DetailBlock> blocks, ushort rock, bool mossy)
        {
            var own = new HashSet<(int, int, int)>(blocks.Select(b => (b.X, b.Y, b.Z)));
            // ein einzelner Würfel obenauf sähe aus wie vergessen: Zipfel ohne zwei Nachbarn neben sich fallen weg
            bool Spike(DetailBlock b) => b.Y > gen.SurfaceHeight(b.X, b.Z) + 1 && !own.Contains((b.X, b.Y + 1, b.Z))
                && (own.Contains((b.X + 1, b.Y, b.Z)) ? 1 : 0) + (own.Contains((b.X - 1, b.Y, b.Z)) ? 1 : 0)
                + (own.Contains((b.X, b.Y, b.Z + 1)) ? 1 : 0) + (own.Contains((b.X, b.Y, b.Z - 1)) ? 1 : 0) < 2;
            var spikes = blocks.Where(Spike).ToList();
            blocks.RemoveAll(spikes.Contains);
            own.ExceptWith(spikes.Select(b => (b.X, b.Y, b.Z)));
            ushort skin = BlockIds.ErraticOf(rock, mossy);
            bool Open(int px, int py, int pz) => !own.Contains((px, py, pz)) && py > gen.SurfaceHeight(px, pz);
            for (int i = blocks.Count - 1; i >= 0; i--)
            {
                var b = blocks[i];
                bool buried = b.Y <= gen.SurfaceHeight(b.X, b.Z), beside = false, above = false, below = false;
                for (int k = 0; k < 9; k++)
                {
                    int nx = b.X + k % 3 - 1, nz = b.Z + k / 3 - 1;
                    beside |= Open(nx, b.Y, nz);
                    above |= Open(nx, b.Y + 1, nz);
                    below |= Open(nx, b.Y - 1, nz);
                }
                if (beside || !buried && (above || below)) blocks[i] = b with { Id = skin };
                else if (buried && above) blocks.RemoveAt(i);
            }
        }

        // ---------------- Liegende Stämme ----------------

        /// <summary>
        /// Höhe eines geraden, waagrecht liegenden Stamms über den Säulen, oder null, wenn er dort nicht glaubhaft läge: er ruht auf
        /// mindestens zwei auseinander liegenden Säulen, ragt höchstens zwei Blöcke darüber hinaus und überbrückt nur flache Senken.
        /// </summary>
        private int? Rest(ReadOnlySpan<(int X, int Z)> columns, int dip)
        {
            Span<int> h = stackalloc int[columns.Length];
            int top = 0, first = -1, last = 0;
            for (int i = 0; i < h.Length; i++) top = System.Math.Max(top, h[i] = gen.SurfaceHeight(columns[i].X, columns[i].Z));
            for (int i = 0; i < h.Length; i++)
            {
                if (top - h[i] > dip) return null;
                if (h[i] != top) continue;
                if (first < 0) first = i;
                last = i;
            }
            return first <= 2 && h.Length - 1 - last <= 2 && last - first >= (h.Length - 1) / 2 ? top : null;
        }

        private bool FallenLog(int salt, int attempt)
        {
            var (x, z) = Spot(salt, attempt);
            if (gen.ForestNoise(x, z) < WoodForest) return false;
            var g = gen.GroundAt(x, z);
            int wood = WildWood.Of(gen.TreeKindAt(x, z, g.Height));
            if (wood < 0 || g.Height <= Sea + 1) return false;
            ushort top = gen.TopAt(x, z);
            if (!Soil.IsGrass(top)) return false;

            double U(int n) => Hashing.Unit(gen.Seed + 9400, x, n, z);
            bool alongZ = U(0) < 0.5, mossy = gen.MossFits(x, z, g.Height, top) && U(1) < MossyShare, uprooted = U(2) < UprootedShare;
            int length = LogMin + (int)(U(3) * (LogMax + 1 - LogMin)), dir = U(4) < 0.5 ? 1 : -1;
            if (uprooted) length = System.Math.Min(length, 2 * Reach - 3); // Teller und Grube brauchen drei Säulen
            int start = -(length + (uprooted ? 3 : 0)) / 2;
            (int X, int Z) At(int along, int across) =>
                alongZ ? (x + across, z + (start + along) * dir) : (x + (start + along) * dir, z + across);

            Span<(int X, int Z)> columns = stackalloc (int, int)[length];
            for (int i = 0; i < length; i++)
            {
                columns[i] = At(i, 0);
                if (!Free(columns[i].X, columns[i].Z)) return false;
            }
            if (Rest(columns, 2) is not { } ground) return false;
            var blocks = new List<DetailBlock>();
            ushort log = BlockIds.FallenLogOf(wood, alongZ, mossy);
            foreach (var (lx, lz) in columns) blocks.Add(new DetailBlock(lx, ground + 1, lz, log));
            if (uprooted) uprooted = RootPlate(blocks, At, length, ground, alongZ, U);
            if (!uprooted && U(5) < SnappedShare)
            {
                // abgebrochen: der Stumpf steht noch, ein bis zwei Säulen hinter dem dicken Ende
                var (sx, sz) = At(length + (U(6) < 0.5 ? 0 : 1), U(7) < 0.6 ? 0 : U(7) < 0.8 ? 1 : -1);
                int h = gen.SurfaceHeight(sx, sz);
                if (Free(sx, sz) && System.Math.Abs(h - ground) <= 1 && Soil.IsGrass(gen.TopAt(sx, sz)))
                    blocks.Add(new DetailBlock(sx, h + 1, sz, BlockIds.StumpOf(wood, mossy)));
            }
            return Add(DetailKind.FallenLog, x, z, blocks, 1);
        }

        /// <summary>
        /// Wurzelteller am dicken Ende: der Stamm ist mitsamt den Wurzeln gekippt, dahinter klafft eine einen Block tiefe Grube. Nur wo der
        /// Boden eben ist und kein Wasser in die Grube laufen könnte.
        /// </summary>
        private bool RootPlate(List<DetailBlock> blocks, System.Func<int, int, (int X, int Z)> at, int length, int ground, bool alongZ, System.Func<int, double> u)
        {
            for (int along = length; along < length + 4; along++)
            for (int across = -2; across <= 2; across++)
            {
                var (px, pz) = at(along, across);
                var g = gen.GroundAt(px, pz);
                if (g.Flooded || along < length + 3 && System.Math.Abs(across) < 2 && (g.Height != ground || !Free(px, pz))) return false;
            }
            ushort plate = (ushort)(BlockIds.RootPlate + (alongZ ? 1 : 0));
            for (int across = -1; across <= 1; across++)
            {
                var (px, pz) = at(length, across);
                blocks.Add(new DetailBlock(px, ground, pz, plate));
                blocks.Add(new DetailBlock(px, ground + 1, pz, plate));
                if (across == 0 || u(20 + across) < 0.6) blocks.Add(new DetailBlock(px, ground + 2, pz, plate));
                for (int deep = 1; deep <= 2; deep++)
                {
                    if (deep == 2 && across != 0 && u(30 + across) < 0.6) continue;
                    var (hx, hz) = at(length + deep, across);
                    blocks.Add(new DetailBlock(hx, ground, hz, BlockIds.Air));
                    blocks.Add(new DetailBlock(hx, ground + 1, hz, BlockIds.Air));
                }
            }
            return true;
        }

        // ---------------- Strand und Wiese ----------------

        private bool DriftLog(int attempt)
        {
            var (x, z) = Spot(300, attempt);
            var g = gen.GroundAt(x, z);
            if (g.Flooded || g.Water != Sea || g.Height > Sea + 1 || gen.TopAt(x, z) != BlockIds.Sand) return false;
            double U(int n) => Hashing.Unit(gen.Seed + 9500, x, n, z);
            bool alongZ = U(0) < 0.5;
            int length = 2 + (int)(U(1) * 4);
            Span<(int X, int Z)> columns = stackalloc (int, int)[length];
            for (int i = 0; i < length; i++)
            {
                columns[i] = alongZ ? (x, z + i - length / 2) : (x + i - length / 2, z);
                if (!Free(columns[i].X, columns[i].Z) || gen.TopAt(columns[i].X, columns[i].Z) != BlockIds.Sand) return false;
            }
            if (Rest(columns, 1) is not { } ground) return false;
            var blocks = new List<DetailBlock>();
            foreach (var (lx, lz) in columns) blocks.Add(new DetailBlock(lx, ground + 1, lz, (ushort)(BlockIds.DriftLog + (alongZ ? 1 : 0))));
            return Add(DetailKind.DriftLog, x, z, blocks, 1);
        }

        /// <summary>Vier bis acht Maulwurfshügel auf einer Wiese mit lockerem, nicht zu trockenem Boden in gemäßigtem Klima.</summary>
        private bool Molehills(int attempt)
        {
            var (x, z) = Spot(400, attempt);
            int h = gen.SurfaceHeight(x, z);
            if (h <= Sea + 2 || gen.ForestNoise(x, z) > -0.12 || (gen.MeanTemperature?.Invoke(x, z) ?? 10) is < 2 or > 20) return false;
            if (gen.SoilTier(x, z, h) < 2 || gen.IsSteppe(x, z) || !Soil.IsGrass(gen.TopAt(x, z))) return false;
            var blocks = new List<DetailBlock>();
            int count = 4 + (int)(Hashing.Unit(gen.Seed + 9600, x, 0, z) * 5);
            for (int k = 0; k < 3 * count && blocks.Count < count; k++)
            {
                double a = Hashing.Unit(gen.Seed + 9601, x, k, z) * 2 * System.Math.PI, far = System.Math.Sqrt(Hashing.Unit(gen.Seed + 9602, x, k, z)) * Reach;
                int mx = x + (int)(System.Math.Cos(a) * far), mz = z + (int)(System.Math.Sin(a) * far), mh = gen.SurfaceHeight(mx, mz);
                if (blocks.Any(b => System.Math.Abs(b.X - mx) + System.Math.Abs(b.Z - mz) < 2)) continue;
                if (System.Math.Abs(mh - h) <= 2 && Free(mx, mz) && Soil.IsGrass(gen.TopAt(mx, mz))) blocks.Add(new DetailBlock(mx, mh + 1, mz, BlockIds.Molehill));
            }
            return blocks.Count >= 3 && Add(DetailKind.Molehills, x, z, blocks, 0);
        }
    }
}
