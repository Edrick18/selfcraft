using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>Welches Erz ein Lager führt. Neue nur hinten anfügen.</summary>
public enum DepositKind : byte
{
    Copper,
    Tin,
    Iron,
    Coal,
    Zinc,
    Bismuth,
    Phosphorite,
    Chromite,
    Lead,
    Pyrite,
}

/// <summary>Gestalt eines Erzkörpers.</summary>
public enum DepositForm : byte
{
    Lens, // flache Linse; im Schichtgestein fällt sie mit den Schichten ein
    Vein, // steiler Gang: lang, schmal und geneigt, in Granit, Gneis und Marmor
    Seam, // Flöz: eine Schicht voll Kohle, Phosphorit oder Chromerz, überall gleich dick und erst am Rand dünner
    Nest, // kleiner Klumpen
}

/// <summary>
/// Eine Lagerstätte: ein Erzkörper um (X, Y, Z). <see cref="Long"/>, <see cref="Wide"/> und <see cref="Thick"/> sind halbe Maße: längs der
/// Richtung (<see cref="Ux"/>, <see cref="Uz"/>), quer dazu und in der Dicke. Bei einem Gang ist <see cref="Wide"/> die halbe Höhe und
/// <see cref="Thick"/> die halbe Breite; <see cref="Lean"/> ist seine Neigung (Blöcke zur Seite je Block Höhe). Flache Körper folgen im
/// Schichtgestein den Schichten (<see cref="Layer"/>), sonst steigen sie längs um <see cref="Lean"/> je Block an. Was genau Erz ist, sagt
/// <see cref="OreSlice"/>: Der Rand ist unregelmäßig, das Innere hängt zusammen.
/// </summary>
/// <param name="Layer">Höhe der Schicht, der ein flacher Körper folgt, oder NaN.</param>
/// <param name="Folded">Diese Schichten gehören zum Faltengürtel und sind stärker verkippt.</param>
/// <param name="Nest">Kleines Vorkommen gleich unter der Erde: Es verrät sich nur aus der Nähe, dafür immer mit Brocken im Gras.</param>
/// <param name="Rise">So weit reicht der Körper höchstens über und unter seine Mitte.</param>
/// <param name="Ore">Der Erzblock. Kupfer, Zinn und Eisen werden in der Tiefe öfter eine Güte besser (<see cref="TerrainGenerator.OreAt"/>).</param>
/// <param name="Hint">Loser Brocken im Gras darüber, wenn das Lager flach genug liegt; 0 = keiner.</param>
/// <param name="Casing">Gestein, das ein Ersatzvorkommen mitbringt (etwa ein Granitgang im Schichtgestein); 0 = keines.</param>
public readonly record struct Deposit(DepositKind Kind, DepositForm Form, bool Nest, int X, int Y, int Z, float Long, float Wide, float Thick,
    float Ux, float Uz, float Lean, float Layer, bool Folded, int Rise, ushort Ore, ushort Hint, ushort Casing, OreGrade Grade, int Salt)
{
    /// <summary>So viel schlängelt sich ein Gang nach der Seite, und so dick ist die Hülle eines Ersatzvorkommens (Blöcke).</summary>
    public const float Bend = 1.2f, Rim = 2.5f;

    /// <summary>Folgt der Körper den Schichten des Gesteins?</summary>
    public bool Layered => !float.IsNaN(Layer);

    /// <summary>Eine der kleinen zusätzlichen Linsen: Sie verrät sich der Erzsuche wie ein Nest erst aus der Nähe (<see cref="World.OreTraces"/>).</summary>
    public bool Faint { get; init; }

    /// <summary>Gestalt, die das Wirtsgestein dem Erz gegeben hat (Malachit, Limonit, Magnetit), bei Blei die Tiefe (Weißbleierz).</summary>
    public OreVariant Variant => Minerals.VariantOf(Ore);

    /// <summary>Halbe Breite des Umrisses von oben, quer zu <see cref="Long"/>: Ein geneigter Gang überdeckt mehr, als er dick ist.</summary>
    private float Side => Form == DepositForm.Vein ? Wide * MathF.Abs(Lean) + Thick + Bend : Wide;

    private float Skin => Casing == 0 ? 0 : Rim;

    /// <summary>So weit reicht der Körper waagrecht höchstens von seiner Mitte weg, und so weit nach oben und unten.</summary>
    public int RadiusH => (int)MathF.Ceiling(MathF.Max(Long, Side) + Skin);

    public int RadiusV => Rise;

    /// <summary>Halbe Ausdehnung nach Osten und Westen, nach Norden und Süden.</summary>
    public int HalfX => (int)MathF.Ceiling(MathF.Abs(Ux) * Long + MathF.Abs(Uz) * Side + Skin);

    public int HalfZ => (int)MathF.Ceiling(MathF.Abs(Uz) * Long + MathF.Abs(Ux) * Side + Skin);

    /// <summary>Ungefähre Zahl der Erzblöcke (für Tests und Abschätzungen).</summary>
    public double Volume => FillOf(Form) * Long * Wide * Thick;

    /// <summary>Erzblöcke je Long × Wide × Thick, an erzeugten Körpern gemessen: die unregelmäßigen Ränder sind abgezogen.</summary>
    internal static double FillOf(DepositForm form) => form switch
    {
        DepositForm.Vein => 4.1,
        DepositForm.Seam => 4.6,
        _ => 3.4,
    };

    /// <summary>Berührt der Körper dieses Rechteck?</summary>
    public bool Overlaps(int x0, int z0, int x1, int z1)
    {
        int hx = HalfX, hz = HalfZ;
        return X + hx >= x0 && X - hx <= x1 && Z + hz >= z0 && Z - hz <= z1;
    }

    /// <summary>
    /// Waagrechter Abstand dieser Stelle zum Umriss des Körpers in Blöcken; 0 oder weniger heißt: Er liegt genau darunter. Der Umriss ist
    /// rund oder langgestreckt mit runden Enden, die ausgefransten Ränder zählen mit.
    /// </summary>
    public double EdgeDistance(int x, int z)
    {
        double dx = x - X, dz = z - Z, u = System.Math.Abs(dx * Ux + dz * Uz), v = System.Math.Abs(dz * Ux - dx * Uz), side = Form == DepositForm.Vein ? Side - Bend : Side;
        double small = System.Math.Min(Long, side);
        if (Long > side) u = System.Math.Max(0, u - (Long - side));
        else v = System.Math.Max(0, v - (side - Long));
        return System.Math.Sqrt(u * u + v * v) - small;
    }
}

/// <summary>Was ein Lager in einer einzelnen Säule belegt; einmal je Säule gerechnet, dann Block für Block gefragt.</summary>
public readonly struct OreSlice
{
    private readonly SlopeNoise _noise;
    private readonly long _seed;
    private readonly float _u, _v, _mid, _half, _round;
    private readonly int _x, _z;

    public readonly Deposit Deposit;

    /// <summary>In diesen Höhen kann Erz oder Hülle liegen; leer, wenn <see cref="To"/> unter <see cref="From"/> liegt.</summary>
    public readonly int From, To;

    /// <param name="layer">Um wie viel die Schichten an dieser Säule verschoben sind (nur für Körper gefragt, die ihnen folgen).</param>
    internal OreSlice(SlopeNoise noise, long seed, in Deposit d, int x, int z, double layer)
    {
        (_noise, _seed, _x, _z, Deposit, From, To) = (noise, seed, x, z, d, 0, -1);
        float dx = x - d.X, dz = z - d.Z, skin = d.Casing == 0 ? 0 : Deposit.Rim;
        (_u, _v) = (dx * d.Ux + dz * d.Uz, dz * d.Ux - dx * d.Uz);
        if (MathF.Abs(_u) >= d.Long + skin) return;
        if (d.Form == DepositForm.Vein)
        {
            // |v − Neigung × Höhe| ≤ Dicke + Biegung, nach der Höhe aufgelöst
            float room = d.Thick + Deposit.Bend + skin, lean = MathF.Abs(d.Lean), low = -(d.Wide + skin), high = d.Wide + skin;
            if (lean > 0.01f)
            {
                float middle = _v / d.Lean;
                (low, high) = (MathF.Max(low, middle - room / lean), MathF.Min(high, middle + room / lean));
            }
            else if (MathF.Abs(_v) > room) return;
            (From, To) = (d.Y + (int)MathF.Ceiling(low), d.Y + (int)MathF.Floor(high));
            return;
        }
        if (MathF.Abs(_v) >= d.Wide + skin) return;
        _round = Round(_u, _v, d.Long, d.Wide);
        float edge = _round + Fray(x, z), rim = skin > 0 ? Round(_u, _v, d.Long + skin, d.Wide + skin) : 2;
        if (edge >= 1 && rim >= 1) return;
        _round = edge;
        _mid = d.Y + (d.Layered ? MathF.Max(-d.Rise, MathF.Min(d.Rise, (float)(d.Layer - layer - d.Y))) : d.Lean * _u);
        _half = edge >= 1 ? -1 : d.Form == DepositForm.Seam ? d.Thick * MathF.Min(1, 0.45f + 2.2f * (1 - edge)) : d.Thick * (0.3f + 0.8f * MathF.Sqrt(1 - edge));
        if (_half >= 0) _half = MathF.Max(0.5f, _half);
        float reach = rim < 1 ? MathF.Max(_half, 0) + Deposit.Rim * MathF.Sqrt(1 - rim) + 0.5f : _half;
        (From, To) = ((int)MathF.Ceiling(_mid - reach), (int)MathF.Floor(_mid + reach));
    }

    private static float Round(float u, float v, float a, float b) => u * u / (a * a) + v * v / (b * b);

    /// <summary>Wie weit der Rand hier eingebuchtet ist (0 bis 0,45): große Buchten und kleine Zacken.</summary>
    private float Fray(double a, double b) =>
        MathF.Max(0, (float)(0.2 + 0.18 * _noise.At(a, b, 9.3, Deposit.Salt & 255) + 0.12 * _noise.At(a, b, 3.7, Deposit.Salt >> 8 & 255)));

    /// <summary>Liegt in dieser Höhe Erz des Lagers?</summary>
    public bool Holds(int y) => At(y) == Part.Ore;

    /// <summary>Was in dieser Höhe liegt.</summary>
    internal Part At(int y)
    {
        if (y < From || y > To) return Part.None;
        if (Deposit.Form == DepositForm.Vein) return VeinAt(y);
        if (_half < 0 || MathF.Abs(y - _mid) > _half) return Part.Casing; // From und To reichen ohne Hülle nur bis zum Erz
        return Broken(_round, y) ? Deposit.Casing == 0 ? Part.None : Part.Casing : Part.Ore;
    }

    private Part VeinAt(int y)
    {
        var d = Deposit;
        float h = y - d.Y, phase = (d.Salt & 1023) / 163f;
        float off = MathF.Abs(_v - d.Lean * h - Deposit.Bend * 0.6f * MathF.Sin(_u * 0.27f + phase) - Deposit.Bend * 0.4f * MathF.Sin(h * 0.36f + phase * 2));
        float edge = Round(_u, h, d.Long, d.Wide);
        if (edge < 1)
        {
            edge += Fray(_u + d.X, h + d.Z);
            // Mindestens so breit, dass schräg verlaufende Gänge nicht in einzelne Blöcke zerfallen
            float least = 0.5f * (MathF.Abs(d.Ux) + MathF.Abs(d.Uz)), half = MathF.Max(least, d.Thick * (0.55f + 0.6f * MathF.Sqrt(MathF.Max(0, 1 - edge))));
            if (edge < 1 && off <= half && !Broken(edge, y)) return Part.Ore;
        }
        return d.Casing != 0 && off <= d.Thick + Deposit.Rim * 0.8f && Round(_u, h, d.Long + Deposit.Rim, d.Wide + Deposit.Rim) < 1 ? Part.Casing : Part.None;
    }

    /// <summary>Am äußersten Rand bröckelt das Erz: einzelne Blöcke bleiben taub.</summary>
    private bool Broken(float edge, int y) => edge > 0.8f && Hashing.Unit(_seed + Deposit.Salt * 31L, _x, y, _z) < (edge - 0.8f) * 2.5f;

    internal enum Part : byte { None, Ore, Casing }
}
