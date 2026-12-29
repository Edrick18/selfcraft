using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Audio;

/// <summary>
/// Was ein Ohr an seinem Ort umgibt. <paramref name="Bright"/> und <paramref name="Dull"/>: wie viel Schall (Leistung, freies Feld = 1) von draußen
/// ungehindert und durch Wände ankommt. <paramref name="Closed"/>: Anteil der Richtungen, in denen etwas steht; <paramref name="Reach"/>: wie weit es im
/// Mittel weg ist (Blöcke); <paramref name="Soak"/>: wie viel Schall bei jedem Anstoßen verloren geht, 0 bis 1; <paramref name="Leaves"/>: Anteil des Laubs daran.
/// </summary>
public readonly record struct Surroundings(double Bright, double Dull, double Closed, double Reach, double Soak, double Leaves)
{
    public static readonly Surroundings Field = new(1, 0, 0.5, 4, 0.8, 0);

    /// <summary>Wie laut draußen hier ist, als Faktor: im Freien 1, tief im Fels 0.</summary>
    public double Outside => Bright + Dull is var all && all < 1e-4 ? 0 : System.Math.Min(1, System.Math.Sqrt(all));

    /// <summary>Bis zu welcher Frequenz man draußen hört: im Freien alles, hinter der Wand nur das Dumpfe, an der offenen Tür dazwischen.</summary>
    public double OutsideCutoff => Bright + Dull is var all && all < 1e-4 ? Acoustics.WallHz : Acoustics.WallHz * System.Math.Pow(Acoustics.OpenHz / Acoustics.WallHz, System.Math.Sqrt(Bright / all));
}

/// <summary>Nachhall: Dauer in Sekunden, bis er 60 dB leiser ist, Anteil gegenüber dem Klang in dB und wie schnell die Höhen darin verschwinden, 0 bis 1.</summary>
public readonly record struct Echo(double Seconds, double Db, double Damping)
{
    public static readonly Echo None = new(0.6, Loudness.Silence, 0.6);
}

/// <summary>
/// Raum für die Klänge: Strahlen vom Ohr in alle Richtungen sagen, ob man im Freien, im Wald, im Haus oder in einer Höhle steht; dazu, was zwischen
/// Ohr und Quelle steht und was die Entfernung nimmt. Reine Regeln über Blöcke, das Spiel (<c>Hearing</c>) stellt danach Hall und Filter.
/// </summary>
public static class Acoustics
{
    /// <summary>So viele Richtungen, gleichmäßig verteilt, und so weit reicht jeder Strahl. Mit einem Viertel davon ging jede offene Tür zwischen zwei Strahlen verloren.</summary>
    public const int Rays = 384;
    public const double Reach = 32;

    /// <summary>Hinter der Wand bleibt nur, was darunter liegt; im Freien geht alles durch.</summary>
    public const double WallHz = 650, OpenHz = 20000;

    /// <summary>Mehr als so viel nimmt nichts, was dazwischen steht: Danach ist ohnehin Stille.</summary>
    private const double MostLoss = 48;

    /// <summary>Mehr nimmt eine Krone dem Schall von draußen nicht.</summary>
    private const double MostFoliage = 2;

    /// <summary>So viel vom Schall des Himmels kommt von Boden und Mauern draußen zurück, wenn sie nichts schlucken.</summary>
    private const double Bounce = 0.7;

    /// <summary>Im freien Feld geht gut die Hälfte der Strahlen in den Boden; dieser Anteil offener Richtungen zählt als ganz draußen.</summary>
    private const double FieldShare = 0.42;

    private static readonly Vec3d[] Ways = Sphere();

    private static Vec3d[] Sphere()
    {
        var all = new Vec3d[Rays];
        for (int i = 0; i < Rays; i++)
        {
            double y = 1 - (2 * i + 1.0) / Rays, r = System.Math.Sqrt(1 - y * y), a = i * System.Math.PI * (3 - System.Math.Sqrt(5));
            all[i] = new Vec3d(r * System.Math.Cos(a), y, r * System.Math.Sin(a));
        }
        return all;
    }

    /// <summary>So weit nach oben wird nach einem Dach gesehen.</summary>
    public const int Overhead = 20;

    // ---------------- Baustoffe ----------------

    /// <summary>
    /// Was ein Block Schall antut: so viele dB nimmt er dem, was hindurch will (0: er steht nicht im Weg), und so viel schluckt er, statt es zurückzuwerfen.
    /// </summary>
    public static (float Loss, float Soak) Wall(ushort id)
    {
        if (id == BlockIds.Air || BlockRegistry.IsLiquid(id)) return default;
        bool leaves = Trees.IsLeaves(id);
        if (!leaves && !BlockRegistry.IsSolid(id)) return default;
        if (Doors.IsDoor(id) && Doors.IsOpen(id) || Gates.Is(id) && (Gates.IsOpen(id) || Gates.IsFenceGate(id)) || Fences.Is(id) || Content.JoineryIds.IsBars(id)) return default;
        if (leaves) return (1.2f, 0.75f);
        float part = BlockRegistry.IsOpaque(id) || Doors.IsDoor(id) || Glazing.IsGlazed(id) || Gates.Is(id) || BigGates.Is(id) ? 1 : 0.5f; // Möbel, Treppen und Maschinen lassen am Rand etwas vorbei
        var (loss, soak) = Sounds.Ground(id) switch
        {
            SoundGround.Stone => (22f, 0.06f),
            SoundGround.Metal => (18f, 0.08f),
            SoundGround.Dirt => (20f, 0.35f),
            SoundGround.Grass => (20f, 0.5f),
            SoundGround.Gravel or SoundGround.Sand => (18f, 0.45f),
            SoundGround.Wood => (12f, 0.18f),
            SoundGround.Glass => (11f, 0.06f),
            SoundGround.Ice => (14f, 0.06f),
            SoundGround.Snow => (6f, 0.85f),
            SoundGround.Cloth => (4f, 0.7f),
            _ => (3f, 0.6f),
        };
        return (loss * part, soak);
    }

    private static readonly (float Loss, float Soak)[] Walls = Enumerable.Range(0, BlockRegistry.Count).Select(id => Wall((ushort)id)).ToArray();

    private static (float Loss, float Soak) Of(ushort id) => id < Walls.Length ? Walls[id] : default;

    // ---------------- Rundum ----------------

    /// <summary>Ein Strahl: was er von draußen bringt (Leistung), frei und durch Wände, ob er anstieß, wie weit und woran.</summary>
    public readonly record struct Ray(double Bright, double Dull, double Distance, double Soak, bool Hit, bool Leaves);

    /// <summary>Strahl Nummer <paramref name="index"/> (0 bis <see cref="Rays"/> − 1) vom Ohr aus.</summary>
    public static Ray Cast(IBlockAccess world, Vec3d ear, int index)
    {
        double loss = 0, foliage = 0, first = Reach, soak = 1, bounced = 0;
        bool hit = false, leaves = false, walled = false;
        var walk = new Walk(world, ear, Ways[index], Reach);
        while (loss < MostLoss && walk.Next())
        {
            bool leaf = Trees.IsLeaves(walk.Id);
            if (!hit) (hit, first, soak, leaves) = (true, walk.Distance, walk.Soak, leaf);
            if (leaf)
            {
                if (foliage < MostFoliage) (loss, foliage) = (loss + walk.Loss, foliage + walk.Loss); // im Laub rauscht es selbst
                continue;
            }
            // Was unter freiem Himmel liegt, wirft zurück, was von oben kommt: So hört man durch die Tür auch, wo man nur den Boden davor sieht
            if (!walled && walk.UnderSky()) bounced = Bounce * (1 - walk.Soak) * System.Math.Pow(10, -loss / 10);
            walled = true;
            loss += walk.Loss;
        }
        double through = loss < MostLoss ? System.Math.Pow(10, -loss / 10) : 0;
        return new Ray(walled ? bounced : through, walled ? through : 0, first, soak, hit, leaves);
    }

    /// <summary>Fasst die Strahlen zusammen.</summary>
    public static Surroundings Sum(ReadOnlySpan<Ray> rays)
    {
        double bright = 0, dull = 0, far = 0, soak = 0;
        int hits = 0, leaves = 0;
        foreach (var r in rays)
        {
            bright += r.Bright;
            dull += r.Dull;
            soak += r.Hit ? r.Soak : 1;
            if (!r.Hit) continue;
            hits++;
            far += r.Distance;
            if (r.Leaves) leaves++;
        }
        double n = System.Math.Max(1, rays.Length), field = n * FieldShare, all = (bright + dull) / field, scale = all > 1 ? 1 / all : 1;
        // Was durch Tür und Fenster fällt, füllt den Raum: Es kommt mehr davon an, als man vom Himmel sieht
        double bare = System.Math.Pow(bright / field * scale, 0.75);
        return new Surroundings(bare, System.Math.Min(dull / field * scale, 1 - bare), hits / n, hits == 0 ? Reach : far / hits, soak / n, hits == 0 ? 0 : (double)leaves / hits);
    }

    /// <summary>Alles auf einmal (für Tests; im Spiel kommen die Strahlen nach und nach).</summary>
    public static Surroundings Feel(IBlockAccess world, Vec3d ear)
    {
        var rays = new Ray[Rays];
        for (int i = 0; i < Rays; i++) rays[i] = Cast(world, ear, i);
        return Sum(rays);
    }

    /// <summary>
    /// Der Nachhall nach Sabine und Eyring: Er dauert umso länger, je weiter die Wände weg sind und je weniger sie schlucken, und ist umso stärker, je
    /// kleiner und härter der Raum ist. Im Freien gibt es keinen; im Wald werfen Stämme und Kronen ein wenig zurück.
    /// </summary>
    public static Echo Hall(Surroundings s)
    {
        double closed = System.Math.Clamp((s.Closed - 0.6) / 0.35, 0, 1);
        if (closed <= 0) return Echo.None;
        double soak = System.Math.Clamp(s.Soak, 0.03, 0.97);
        double seconds = 0.04 * s.Reach / -System.Math.Log(1 - soak);
        double db = 10 * System.Math.Log10(3.7 * (1 - soak) / (soak * System.Math.Max(4, s.Reach * s.Reach))) - 10;
        double woods = s.Leaves * closed;
        seconds = System.Math.Max(seconds, 1.1 * System.Math.Min(1, woods * 2));
        if (woods > 0.15) db = System.Math.Max(db, -21);
        seconds = System.Math.Clamp(seconds, 0.5, 3.2);
        db = System.Math.Clamp(db, -30, -13) + 4 * System.Math.Clamp((seconds - 0.8) / 1.6, 0, 1); // im kleinen Haus dezent, in der Höhle deutlich
        return new Echo(seconds, db + 20 * System.Math.Log10(System.Math.Max(closed, 1e-3)), System.Math.Clamp(0.25 + 1.2 * soak, 0.25, 0.9));
    }

    /// <summary>
    /// Die Raumgröße (0 bis 1) für den Hall im Spiel: Er läuft in Schleifen von rund 30 ms um, die Größe sagt, wie viel davon jedes Mal übrig bleibt
    /// (0,7 bis 0,98).
    /// </summary>
    public static double RoomSize(double seconds) => System.Math.Clamp((System.Math.Pow(10, -0.08 / System.Math.Max(seconds, 0.05)) - 0.7) / 0.28, 0, 1);

    /// <summary>Der Regler „Wet“ für diesen Hall: Je länger er umläuft, desto mehr sammelt sich an, das wird hier abgezogen (im Spiel nachgemessen).</summary>
    public static double Wet(Echo echo)
    {
        double left = 0.7 + 0.28 * RoomSize(echo.Seconds);
        return Loudness.FromDb(echo.Db) * System.Math.Sqrt(1 - left * left);
    }

    // ---------------- Dazwischen ----------------

    /// <summary>So viel (dB) nimmt die Wasserfläche dem, was darüber klingt, wenn man taucht.</summary>
    public const double Surface = 18;

    /// <summary>Mehr (dB) nimmt Laub nicht, wie dicht es auch steht: Schall geht zwischen den Blättern hindurch, ein Vogel in der Krone singt nicht hinter einer Wand.</summary>
    private const double MostLeaves = 3;

    /// <summary>
    /// Was Wände dem Klang von <paramref name="at"/> nehmen (dB, 0: freie Bahn). Drei Wege nebeneinander zählen, damit ein Pfosten nichts verdeckt und
    /// ein Fenster daneben etwas durchlässt; der Block, der klingt, steht sich nicht selbst im Weg.
    /// </summary>
    public static double Between(IBlockAccess world, Vec3d ear, Vec3d at)
    {
        var way = at - ear;
        double length = way.Length;
        if (length < 1.6) return 0;
        double flat = System.Math.Sqrt(way.X * way.X + way.Z * way.Z);
        var side = flat < 0.01 ? new Vec3d(1, 0, 0) : new Vec3d(-way.Z / flat, 0, way.X / flat);
        double sum = Path(at) + Path(at + side * 1.8) + Path(at - side * 1.8 + new Vec3d(0, 0.8, 0));
        return System.Math.Min(MostLoss, -10 * System.Math.Log10(System.Math.Max(sum / 3, 1e-6)));

        double Path(Vec3d to)
        {
            double loss = 0, foliage = 0;
            var walk = new Walk(world, ear, to - ear, (to - ear).Length - 1.2);
            while (loss < MostLoss && walk.Next())
            {
                if (!Trees.IsLeaves(walk.Id)) loss += walk.Loss;
                else if (foliage < MostLeaves) (loss, foliage) = (loss + walk.Loss, foliage + walk.Loss);
            }
            return System.Math.Pow(10, -loss / 10);
        }
    }

    /// <summary>
    /// So viel wird der Klang hinter <paramref name="walls"/> dB Wand und in <paramref name="blocks"/> Abstand leiser (dB, zusätzlich zur Entfernung selbst)
    /// und so viel verlieren die Höhen über <c>Hz</c>: Wände nehmen sie zuerst, die Luft nur auf langem Weg.
    /// </summary>
    public static (double Db, double Highs, double Hz) Dampen(double walls, double blocks, double near)
    {
        double wall = System.Math.Min(20, walls * 0.65), air = System.Math.Clamp((blocks - near) * 0.3, 0, 12);
        double highs = System.Math.Min(26, wall + air);
        double share = wall + air <= 0 ? 0 : wall / (wall + air);
        return (-walls * 0.6, -highs, 4000 * System.Math.Pow(900 / 4000.0, share));
    }

    /// <summary>Geht einen Strahl Block für Block ab und hält bei jedem, der dem Schall im Weg steht.</summary>
    private struct Walk
    {
        private readonly IBlockAccess _world;
        private readonly double _most, _dx, _dy, _dz;
        private readonly int _sx, _sy, _sz;
        private int _x, _y, _z, _wasX, _wasY, _wasZ;
        private double _tx, _ty, _tz;

        public Walk(IBlockAccess world, Vec3d from, Vec3d way, double most)
        {
            double length = System.Math.Max(way.Length, 1e-9);
            (_world, _most) = (world, most);
            (_x, _sx, _dx, _tx) = Start(from.X, way.X / length);
            (_y, _sy, _dy, _ty) = Start(from.Y, way.Y / length);
            (_z, _sz, _dz, _tz) = Start(from.Z, way.Z / length);
        }

        private static (int At, int Step, double Each, double First) Start(double from, double way)
        {
            int at = (int)System.Math.Floor(from), step = System.Math.Sign(way);
            if (step == 0) return (at, 0, double.PositiveInfinity, double.PositiveInfinity);
            double each = 1 / System.Math.Abs(way);
            return (at, step, each, (step > 0 ? at + 1 - from : from - at) * each);
        }

        public ushort Id { get; private set; }
        public double Distance { get; private set; }
        public float Loss { get; private set; }
        public float Soak { get; private set; }

        /// <summary>Weiter bis zum nächsten Hindernis; falsch, wenn bis zum Ende keines mehr kommt.</summary>
        public bool Next()
        {
            while (true)
            {
                (_wasX, _wasY, _wasZ) = (_x, _y, _z);
                if (_tx < _ty && _tx < _tz) (_x, Distance, _tx) = (_x + _sx, _tx, _tx + _dx);
                else if (_ty < _tz) (_y, Distance, _ty) = (_y + _sy, _ty, _ty + _dy);
                else (_z, Distance, _tz) = (_z + _sz, _tz, _tz + _dz);
                if (!(Distance < _most)) return false;
                Id = _world.GetBlock(_x, _y, _z);
                if (Id == BlockIds.Air) continue;
                (Loss, Soak) = Of(Id);
                if (Loss <= 0) continue;
                Loss *= (float)(System.Math.Min(System.Math.Min(_tx, _ty), System.Math.Min(_tz, _most)) - Distance); // eine gestreifte Ecke zählt wenig
                return true;
            }
        }

        /// <summary>Liegt die Stelle vor dem Hindernis unter freiem Himmel (Laub zählt nicht)?</summary>
        public readonly bool UnderSky()
        {
            for (int k = 0; k <= Overhead; k++)
                if (_world.GetBlock(_wasX, _wasY + k, _wasZ) is var id && id != BlockIds.Air && Of(id).Loss > 0 && !Trees.IsLeaves(id)) return false;
            return true;
        }
    }
}
