using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Effects;

/// <summary>Art eines kleinen Teilchens (Grafik-Plan, Teil 7).</summary>
public enum ParticleKind : byte
{
    /// <summary>Splitter beim Abbauen: fällt, springt nicht, bleibt liegen und verblasst.</summary>
    Chip,
    /// <summary>Staub von Erde, Sand und Kies: schwebt langsam, halb durchsichtig.</summary>
    Dust,
    /// <summary>Blatt: trudelt im Wind, landet oder schwimmt auf dem Wasser.</summary>
    Leaf,
    /// <summary>Wassertropfen: fliegt im Bogen, verschwindet im Wasser oder am Boden.</summary>
    Drop,
    /// <summary>Funke: leuchtet, fällt leicht, erlischt an Blöcken.</summary>
    Spark,
    /// <summary>Mehlkrume: rieselt langsam aus der Handmühle und bleibt auf dem Brett liegen.</summary>
    Flour,
}

/// <summary>Ein Teilchen an einer Weltstelle.</summary>
public struct Particle
{
    public double X, Y, Z;
    public float Vx, Vy, Vz;
    public float Age, Life, Size, Angle, Spin, Phase;
    /// <summary>Höhe, auf der eine Mehlkrume liegen bleibt (das Brett der Mühle ist kein ganzer Block).</summary>
    public double Floor;
    public byte R, G, B;
    public ParticleKind Kind;
    public bool Resting;
    /// <summary>Licht an der Stelle, wo es entstand (0–15): Himmel und Lampen.</summary>
    public byte SkyLight, BlockLight;

    /// <summary>Deckkraft 0..1: blendet am Ende aus (liegende Teilchen erst im letzten Drittel).</summary>
    public readonly float Alpha
    {
        get
        {
            float t = Age / Life;
            float fadeFrom = Kind == ParticleKind.Dust ? 0.2f : 0.7f;
            float a = t < fadeFrom ? 1 : 1 - (t - fadeFrom) / (1 - fadeFrom);
            return Kind == ParticleKind.Dust ? a * 0.45f * MathF.Min(1, t * 6) : a;
        }
    }
}

/// <summary>
/// Grafik-Plan, Teil 7: Bewegung vieler kleiner Teilchen ohne Godot, damit sie sich prüfen lässt. Splitter, Tropfen und Funken fallen,
/// Blätter trudeln im Wind und Staub schwebt; feste Blöcke halten sie auf (Splitter und Blätter bleiben liegen, Tropfen und Funken
/// verschwinden), Wasser schluckt Tropfen, Splitter und Funken und trägt Blätter. Höchstens <see cref="Capacity"/> Teilchen; sind es
/// mehr, ersetzt ein neues das älteste.
/// </summary>
public sealed class ParticleSim
{
    public const int Capacity = 1200;

    private readonly Particle[] _items = new Particle[Capacity];
    private readonly Random _rng;
    private int _count;

    public ParticleSim(int seed = 1) => _rng = new Random(seed);

    /// <summary>So viele von den Teilchen, die entstehen sollen, entstehen wirklich (0 bis 1; Einstellung „Teilchen“).</summary>
    public float Share { get; set; } = 1;

    /// <summary>Licht für die nächsten neuen Teilchen (das Spiel fragt es einmal je Ausbruch ab).</summary>
    public (byte Sky, byte Block) SpawnLight { get; set; } = (15, 0);

    /// <summary>Bis zu acht deckende Farben aus dem Bild der Seitenfläche (und der Oberseite) eines Blocks, für seine Splitter.</summary>
    public static IReadOnlyList<(byte R, byte G, byte B)> BlockColors(ushort id)
    {
        var def = BlockRegistry.Get(id);
        var list = new List<(byte, byte, byte)>(8);
        int[] tiles = def.TileTop == def.TileSide ? [def.TileSide] : [def.TileSide, def.TileTop];
        for (int k = 0; k < 24 && list.Count < 8; k++)
        {
            int tile = tiles[k % tiles.Length];
            var (r, g, b, a) = Selfcraft.Core.Meshing.TextureAtlas.PixelHi(tile, (k * 13 + 5) % 32, (k * 7 + 11) % 32);
            if (a > 128) list.Add((r, g, b));
        }
        return list;
    }

    /// <summary>Bis zu acht deckende Farben eines Dings, das am Boden liegt, für seine Splitter.</summary>
    public static IReadOnlyList<(byte R, byte G, byte B)> ItemColors(ushort item)
    {
        int tile = Selfcraft.Core.Meshing.Models.MainTile(item);
        var list = new List<(byte, byte, byte)>(8);
        for (int k = 0; k < 24 && list.Count < 8; k++)
        {
            var (r, g, b, a) = Selfcraft.Core.Meshing.TextureAtlas.PixelHi(tile, (k * 13 + 5) % 32, (k * 7 + 11) % 32);
            if (a > 128) list.Add((r, g, b));
        }
        return list;
    }

    /// <summary>Farben der Späne eines angefangenen Stamms: meist frisches Holz, dazwischen etwas Rinde.</summary>
    public static IReadOnlyList<(byte R, byte G, byte B)> WoodColors(ushort worked)
    {
        int split = LaidLogs.SplitTile(worked), bark = BlockRegistry.Get(LaidLogs.ItemOf(worked)).TileSide;
        var list = new List<(byte, byte, byte)>(8);
        for (int k = 0; k < 8; k++)
        {
            var (r, g, b, _) = Selfcraft.Core.Meshing.TextureAtlas.PixelHi(k < 6 ? split : bark, (k * 13 + 5) % 32, (k * 7 + 11) % 32);
            list.Add((r, g, b));
        }
        return list;
    }

    /// <summary>Erde, Sand, Kies und Ton stauben beim Abbauen.</summary>
    public static bool IsDusty(ushort id) => BlockRegistry.Get(id).Material == BlockMaterial.Soil;

    public int Count => _count;

    public ReadOnlySpan<Particle> Items => _items.AsSpan(0, _count);

    public void Clear() => _count = 0;

    public void Add(in Particle p)
    {
        if (Share < 1 && _rng.NextDouble() >= Share) return;
        if (_count < Capacity) { _items[_count++] = p; return; }
        int oldest = 0;
        for (int i = 1; i < _count; i++) if (_items[i].Age / _items[i].Life > _items[oldest].Age / _items[oldest].Life) oldest = i;
        _items[oldest] = p;
    }

    private float Rand(float lo, float hi) => lo + (float)_rng.NextDouble() * (hi - lo);

    private Particle Make(ParticleKind kind, double x, double y, double z, (byte R, byte G, byte B) c, float life, float size) => new()
    {
        X = x, Y = y, Z = z, Kind = kind, R = c.R, G = c.G, B = c.B, Life = life, Size = size,
        Angle = Rand(0, MathF.Tau), Spin = Rand(-6, 6), Phase = Rand(0, MathF.Tau), SkyLight = SpawnLight.Sky, BlockLight = SpawnLight.Block,
    };

    /// <summary>Ein abgebauter Block zerfällt: Splitter in seinen Farben aus dem ganzen Block, bei Erde, Sand und Kies dazu Staub.</summary>
    public void Burst(BlockPos block, IReadOnlyList<(byte R, byte G, byte B)> colors, int count, bool dusty)
    {
        if (colors.Count == 0) return;
        for (int i = 0; i < count; i++)
        {
            var p = Make(ParticleKind.Chip, block.X + Rand(0.15f, 0.85f), block.Y + Rand(0.15f, 0.85f), block.Z + Rand(0.15f, 0.85f),
                colors[_rng.Next(colors.Count)], Rand(1.4f, 2.4f), Rand(0.04f, 0.075f));
            p.Vx = Rand(-1.6f, 1.6f); p.Vy = Rand(0.5f, 3f); p.Vz = Rand(-1.6f, 1.6f);
            Add(p);
        }
        if (!dusty) return;
        for (int i = 0; i < count / 3; i++)
        {
            var p = Make(ParticleKind.Dust, block.X + Rand(0.1f, 0.9f), block.Y + Rand(0.1f, 0.9f), block.Z + Rand(0.1f, 0.9f),
                colors[_rng.Next(colors.Count)], Rand(1.0f, 1.8f), Rand(0.25f, 0.45f));
            p.Vx = Rand(-0.4f, 0.4f); p.Vy = Rand(0.1f, 0.5f); p.Vz = Rand(-0.4f, 0.4f);
            Add(p);
        }
    }

    /// <summary>Beim Abbauen: wenige Splitter springen von der getroffenen Fläche (Mitte der Fläche ± ein wenig, nach außen).</summary>
    public void Chips(BlockPos block, int nx, int ny, int nz, IReadOnlyList<(byte R, byte G, byte B)> colors, int count, bool dusty)
    {
        if (colors.Count == 0) return;
        for (int i = 0; i < count; i++)
        {
            double x = block.X + 0.5 + nx * 0.52 + (nx == 0 ? Rand(-0.4f, 0.4f) : 0);
            double y = block.Y + 0.5 + ny * 0.52 + (ny == 0 ? Rand(-0.4f, 0.4f) : 0);
            double z = block.Z + 0.5 + nz * 0.52 + (nz == 0 ? Rand(-0.4f, 0.4f) : 0);
            var p = Make(dusty && i % 2 == 1 ? ParticleKind.Dust : ParticleKind.Chip, x, y, z, colors[_rng.Next(colors.Count)], Rand(0.9f, 1.5f),
                dusty && i % 2 == 1 ? Rand(0.18f, 0.3f) : Rand(0.03f, 0.06f));
            p.Vx = nx * Rand(0.8f, 1.8f) + Rand(-0.6f, 0.6f);
            p.Vy = ny * Rand(0.8f, 1.8f) + Rand(0.6f, 1.8f);
            p.Vz = nz * Rand(0.8f, 1.8f) + Rand(-0.6f, 0.6f);
            Add(p);
        }
    }

    /// <summary>Ein Splitter springt von einem Stein, der am Boden geschlagen wird: weg von der Mitte des Stücks (<paramref name="dx"/>, <paramref name="dz"/>).</summary>
    public void Flake(double x, double y, double z, float dx, float dz, (byte R, byte G, byte B) color)
    {
        var p = Make(ParticleKind.Chip, x, y, z, color, Rand(1.2f, 2.2f), Rand(0.03f, 0.055f));
        float away = Rand(0.5f, 1.5f);
        p.Vx = dx * away + Rand(-0.35f, 0.35f);
        p.Vy = Rand(0.7f, 1.7f);
        p.Vz = dz * away + Rand(-0.35f, 0.35f);
        Add(p);
    }

    /// <summary>Ein Blatt löst sich unter einem Laubblock.</summary>
    public void Leaf(double x, double y, double z, (byte R, byte G, byte B) color)
    {
        var p = Make(ParticleKind.Leaf, x, y, z, color, Rand(9f, 14f), Rand(0.11f, 0.16f));
        p.Vy = -0.3f;
        Add(p);
    }

    /// <summary>Wasser, das eine auftauchende Schaufel mit hochnimmt und das zurückfällt.</summary>
    public void Drip(double x, double y, double z)
    {
        for (int i = 0; i < 9; i++)
        {
            var p = Make(ParticleKind.Drop, x + Rand(-0.3f, 0.3f), y + Rand(0.1f, 0.5f), z + Rand(-0.3f, 0.3f),
                ((byte)Rand(200, 235), (byte)Rand(225, 245), 255), Rand(0.6f, 1.2f), Rand(0.05f, 0.09f));
            p.Vx = Rand(-0.5f, 0.5f); p.Vz = Rand(-0.5f, 0.5f); p.Vy = Rand(1.2f, 3.2f);
            Add(p);
        }
    }

    /// <summary>Spritzer: Tropfen im Kreis nach oben und außen; <paramref name="strength"/> 0..1 nach der Wucht.</summary>
    public void Splash(double x, double y, double z, float strength)
    {
        int count = (int)(6 + 30 * System.Math.Clamp(strength, 0, 1));
        for (int i = 0; i < count; i++)
        {
            float a = Rand(0, MathF.Tau), r = Rand(0.4f, 1.6f) * (0.5f + strength);
            var p = Make(ParticleKind.Drop, x + MathF.Cos(a) * 0.2f, y + 0.05, z + MathF.Sin(a) * 0.2f,
                ((byte)Rand(200, 235), (byte)Rand(225, 245), 255), Rand(0.6f, 1.2f), Rand(0.035f, 0.075f));
            p.Vx = MathF.Cos(a) * r; p.Vz = MathF.Sin(a) * r; p.Vy = Rand(1.5f, 3.5f) * (0.5f + strength);
            Add(p);
        }
        // Gischt: weißer Schleier über der Einschlagstelle, nur bei kräftigem Spritzer
        for (int i = 0; i < count / 5; i++)
        {
            var p = Make(ParticleKind.Dust, x + Rand(-0.3f, 0.3f), y + Rand(0.05f, 0.3f), z + Rand(-0.3f, 0.3f), (235, 242, 250), Rand(0.5f, 0.9f), Rand(0.35f, 0.6f));
            p.Vy = Rand(0.3f, 0.9f) * strength;
            Add(p);
        }
    }

    /// <summary>
    /// Mehlstaub an der Handmühle: Krumen rieseln aus der Fuge zwischen den Steinen (Kreis mit <paramref name="radius"/> um die
    /// Mitte) und bleiben auf <paramref name="floor"/> liegen, dazu ein kleines Wölkchen.
    /// </summary>
    public void FlourDust(double x, double y, double z, float radius, double floor, (byte R, byte G, byte B) color, int count)
    {
        for (int i = 0; i < count; i++)
        {
            float a = Rand(0, MathF.Tau);
            var p = Make(ParticleKind.Flour, x + MathF.Cos(a) * radius, y + Rand(-0.02f, 0.02f), z + MathF.Sin(a) * radius, color,
                Rand(0.9f, 1.6f), Rand(0.022f, 0.04f));
            float v = Rand(0.3f, 0.75f);
            p.Vx = MathF.Cos(a) * v; p.Vz = MathF.Sin(a) * v; p.Vy = Rand(0.05f, 0.45f);
            p.Floor = floor;
            Add(p);
        }
        float at = Rand(0, MathF.Tau);
        var puff = Make(ParticleKind.Dust, x + MathF.Cos(at) * radius, y + 0.04, z + MathF.Sin(at) * radius, color, Rand(0.6f, 1.1f), Rand(0.1f, 0.17f));
        puff.Vx = MathF.Cos(at) * 0.2f; puff.Vz = MathF.Sin(at) * 0.2f; puff.Vy = 0.2f;
        Add(puff);
    }

    /// <summary>Funken vom Schlag auf glühendes Metall.</summary>
    public void Sparks(double x, double y, double z, int count)
    {
        for (int i = 0; i < count; i++)
        {
            var p = Make(ParticleKind.Spark, x + Rand(-0.1f, 0.1f), y, z + Rand(-0.1f, 0.1f), (255, (byte)Rand(150, 230), (byte)Rand(40, 110)),
                Rand(0.35f, 0.8f), Rand(0.025f, 0.045f));
            p.Vx = Rand(-2.5f, 2.5f); p.Vy = Rand(1f, 3.5f); p.Vz = Rand(-2.5f, 2.5f);
            Add(p);
        }
    }

    /// <summary>Rauch vom Lötkolben: ein dünner grauer Faden, der senkrecht aufsteigt.</summary>
    public void SolderSmoke(double x, double y, double z, int count)
    {
        for (int i = 0; i < count; i++)
        {
            byte grey = (byte)Rand(176, 214);
            var p = Make(ParticleKind.Dust, x + Rand(-0.012f, 0.012f), y + i * 0.02, z + Rand(-0.012f, 0.012f), (grey, grey, (byte)(grey + 6)), Rand(0.7f, 1.2f), Rand(0.035f, 0.065f));
            p.Vx = Rand(-0.03f, 0.03f); p.Vz = Rand(-0.03f, 0.03f); p.Vy = Rand(0.25f, 0.5f);
            Add(p);
        }
    }

    /// <summary>Winzige Fünkchen vom flüssigen Zinn.</summary>
    public void SolderSparks(double x, double y, double z, int count)
    {
        for (int i = 0; i < count; i++)
        {
            var p = Make(ParticleKind.Spark, x, y, z, (255, (byte)Rand(200, 245), (byte)Rand(130, 190)), Rand(0.12f, 0.28f), Rand(0.008f, 0.016f));
            p.Vx = Rand(-0.7f, 0.7f); p.Vy = Rand(0.4f, 1.2f); p.Vz = Rand(-0.7f, 0.7f);
            Add(p);
        }
    }

    /// <summary>
    /// Funken, die rund um einen aufliegenden Hammerkopf hervorsprühen: Start auf einem Kreis mit <paramref name="radius"/>, Flug nach außen.
    /// </summary>
    public void SparkRing(double x, double y, double z, float radius, int count)
    {
        for (int i = 0; i < count; i++)
        {
            float a = Rand(0, 2 * MathF.PI), r = radius * Rand(0.9f, 1.15f);
            var p = Make(ParticleKind.Spark, x + MathF.Cos(a) * r, y, z + MathF.Sin(a) * r, (255, (byte)Rand(150, 230), (byte)Rand(40, 110)),
                Rand(0.3f, 0.7f), Rand(0.03f, 0.055f));
            float v = Rand(1.2f, 3f);
            p.Vx = MathF.Cos(a) * v; p.Vz = MathF.Sin(a) * v; p.Vy = Rand(0.6f, 2.6f);
            Add(p);
        }
    }

    /// <summary>
    /// Einen Schritt weiter: <paramref name="solid"/> und <paramref name="liquid"/> fragen die Welt, (<paramref name="windX"/>,
    /// <paramref name="windZ"/>) treibt Blätter und Staub (Blöcke je Sekunde).
    /// </summary>
    public void Update(float dt, Func<int, int, int, bool> solid, Func<int, int, int, bool> liquid, float windX, float windZ)
    {
        for (int i = 0; i < _count; i++)
        {
            ref var p = ref _items[i];
            p.Age += dt;
            if (p.Age >= p.Life) { _items[i--] = _items[--_count]; continue; }
            if (p.Resting) continue;
            switch (p.Kind)
            {
                case ParticleKind.Chip:
                case ParticleKind.Drop:
                    p.Vy -= 16 * dt;
                    break;
                case ParticleKind.Flour:
                    p.Vy -= 4 * dt;
                    p.Vx *= MathF.Exp(-1.2f * dt); p.Vz *= MathF.Exp(-1.2f * dt);
                    break;
                case ParticleKind.Spark:
                    p.Vy -= 5 * dt;
                    p.Vx *= MathF.Exp(-1.5f * dt); p.Vz *= MathF.Exp(-1.5f * dt);
                    break;
                case ParticleKind.Dust:
                    p.Vx += (windX * 0.5f - p.Vx) * MathF.Min(1, 2 * dt);
                    p.Vz += (windZ * 0.5f - p.Vz) * MathF.Min(1, 2 * dt);
                    p.Vy += (0.15f - p.Vy) * MathF.Min(1, 2 * dt);
                    break;
                case ParticleKind.Leaf:
                {
                    // trudeln: hin und her quer zum Fallen, sinkt langsam, mit dem Wind
                    float sway = MathF.Sin(p.Age * 2.6f + p.Phase);
                    p.Vx = windX + sway * 0.55f * MathF.Cos(p.Phase);
                    p.Vz = windZ + sway * 0.55f * MathF.Sin(p.Phase);
                    p.Vy += (-0.7f + MathF.Abs(sway) * 0.35f - p.Vy) * MathF.Min(1, 3 * dt);
                    break;
                }
            }
            p.Angle += p.Spin * dt * (p.Kind == ParticleKind.Leaf ? 0.6f : 1);

            double nx = p.X + p.Vx * dt, ny = p.Y + p.Vy * dt, nz = p.Z + p.Vz * dt;
            if (p.Kind == ParticleKind.Flour)
            {
                // fliegt nur ein kleines Stück innerhalb der Mühle: keine Blöcke prüfen, auf dem Brett liegen bleiben
                p.X = nx; p.Z = nz; p.Y = ny;
                if (p.Vy < 0 && p.Y <= p.Floor) { p.Y = p.Floor; p.Resting = true; p.Vx = p.Vy = p.Vz = 0; }
                continue;
            }
            int bx = (int)System.Math.Floor(nx), by = (int)System.Math.Floor(ny), bz = (int)System.Math.Floor(nz);
            if (liquid(bx, by, bz))
            {
                if (p.Kind == ParticleKind.Leaf)
                {
                    // schwimmt: bleibt an der Oberfläche und treibt langsam
                    p.Vy = 0;
                    p.X = nx; p.Z = nz;
                    p.Vx *= 0.3f; p.Vz *= 0.3f;
                    continue;
                }
                // Tropfen, Splitter und Funken verschwinden erst, wenn sie hineinfallen (Spritzer starten an der Oberfläche)
                if (p.Kind != ParticleKind.Dust && p.Vy < 0) { _items[i--] = _items[--_count]; continue; }
            }
            // Funken starten auf halbhohen Blöcken (Amboss), also in einem festen Feld: aus dem eigenen Feld dürfen sie hinausfliegen
            bool born = p.Kind is ParticleKind.Spark or ParticleKind.Dust && bx == (int)System.Math.Floor(p.X) && by == (int)System.Math.Floor(p.Y)
                        && bz == (int)System.Math.Floor(p.Z);
            if (!born && solid(bx, by, bz))
            {
                if (p.Kind is ParticleKind.Drop or ParticleKind.Spark) { _items[i--] = _items[--_count]; continue; }
                if (p.Vy < 0 && !solid(bx, (int)System.Math.Floor(p.Y), bz))
                {
                    // auf dem Block gelandet
                    p.Y = by + 1.002;
                    p.X = nx; p.Z = nz;
                    if (p.Kind is ParticleKind.Chip or ParticleKind.Leaf)
                    {
                        p.Resting = true;
                        p.Vx = p.Vy = p.Vz = 0;
                        if (p.Kind == ParticleKind.Leaf) p.Age = System.Math.Max(p.Age, p.Life * 0.55f); // liegt noch eine Weile
                    }
                    else p.Vy = 0;
                    continue;
                }
                // seitlich oder von unten: aufhalten
                p.Vx = p.Vz = 0;
                if (p.Vy > 0) p.Vy = 0;
                continue;
            }
            p.X = nx; p.Y = ny; p.Z = nz;
        }
    }
}
