using Selfcraft.Core.Gen;

namespace Selfcraft.Core.World;

/// <summary>
/// Wie stark sich ein Erz an einer Stelle der Welt verrät, in Stufen von 0 (keine Spur) bis <see cref="MaxLevel"/> (das Lager liegt genau
/// darunter). Es zählt nur der waagrechte Abstand, nicht die Tiefe: Wer der höheren Stufe nachgeht, kommt also hin, weiß dann aber noch nicht,
/// wie tief er graben muss. Das geht in zwei Schritten: Die schwachen Stufen 1 und 2 zeigen von weitem ein Erzfeld, ab Stufe 3 ist es ein Lager.
/// Die kleinen Nester unter dem Gras und die kleinen zusätzlichen Linsen verraten sich nur aus der Nähe, sonst käme vor lauter kleinen Lagern niemand
/// auf die Spur eines Felds.
/// </summary>
public static class OreTraces
{
    public const int MaxLevel = 5;

    /// <summary>Stufe „kann dieses Mittel nicht sagen“.</summary>
    public const byte Unknown = 255;

    /// <summary>
    /// Bis zu diesem Abstand (Blöcke bis zum Rand des Lagers) gilt die Stufe 5, 4, 3, 2, 1; weiter weg ist keine Spur mehr. So weit verrät sich,
    /// was für sich allein liegt (Gold, Salz, Salpeter, Schwefelkrusten, Phosphorit); für die Lager der Erzfelder gelten nur die ersten drei.
    /// </summary>
    public static readonly int[] Reach = [0, 12, 28, 52, 88];

    /// <summary>Dasselbe für ein kleines Nest unter dem Gras.</summary>
    public static readonly int[] NestReach = [0, 6, 12, 20, 30];

    /// <summary>Bis zu diesem Abstand zum Rand eines Erzfelds gilt die Stufe 2 und 1; im Feld selbst also mindestens 2.</summary>
    public static readonly int[] FieldReach = [40, 220];

    /// <summary>Ab dieser Stufe liegt ein Lager in der Nähe, darunter ist es die Spur eines Felds (oder ein Nest gleich nebenan).</summary>
    public const int NearLevel = 3;

    public static readonly string[] LevelNames = ["keine Spur", "kaum etwas", "wenig", "einiges", "viel", "sehr viel"];

    /// <summary>Stufe in diesem Abstand zum Rand eines einzelnen Lagers.</summary>
    public static byte LevelAt(double edge) => LevelAt(edge, Reach, MaxLevel);

    /// <summary>Stufe in diesem Abstand; die erste Reichweite gilt für <paramref name="best"/>, jede weitere für eine Stufe weniger.</summary>
    private static byte LevelAt(double edge, int[] reach, int best)
    {
        for (int i = 0; i < reach.Length && i < best; i++)
            if (edge <= reach[i]) return (byte)(best - i);
        return 0;
    }

    /// <summary>Stufe, mit der sich dieses Lager in diesem Abstand zu seinem Rand verrät.</summary>
    public static byte LevelOf(in Deposit d, double edge) => LevelAt(edge, d.Nest || d.Faint ? NestReach : Reach, MaxLevel) is var level
        && (d.Nest || d.Kind == DepositKind.Phosphorite || level >= NearLevel) ? level : (byte)0;

    /// <summary>
    /// Stufen aller Erze an dieser Stelle, in der Reihenfolge von <see cref="OreScan.Kinds"/>. <paramref name="empty"/> sagt, ob ein Lager
    /// schon leergeräumt ist (dann zählt es nicht mehr); ohne die Angabe gelten alle, wie die Welt sie angelegt hat.
    /// </summary>
    public static byte[] At(TerrainGenerator gen, int x, int z, Func<Deposit, bool>? empty = null)
    {
        var levels = new byte[OreScan.Kinds.Length];
        void Raise(int kind, double edge) => levels[kind] = System.Math.Max(levels[kind], LevelAt(edge));

        var extra = gen.ExtraOresIn(x - Reach[^1], z - Reach[^1], x + Reach[^1], z + Reach[^1]); // die zusätzlichen Lager nach denselben Stufen wie die alten
        foreach (var d in gen.DepositsNear(x, z, Reach[^1]).Concat(extra))
        {
            byte level = LevelOf(d, d.EdgeDistance(x, z));
            ref byte best = ref levels[KindOf(d.Kind)];
            if (level > best && empty?.Invoke(d) != true) best = level;
        }
        foreach (var f in gen.FieldsNear(x, z, FieldReach[^1]))
        {
            double dx = x - f.X, dz = z - f.Z;
            byte level = LevelAt(System.Math.Sqrt(dx * dx + dz * dz) - f.Radius, FieldReach, NearLevel - 1);
            ref byte best = ref levels[KindOf(f.Kind)];
            if (level > best && f.Deposits.Any(d => empty?.Invoke(d) != true)) best = level;
        }
        foreach (var p in gen.SaltpeterNear(x, z, Reach[^1]))
        {
            double dx = x - p.X, dz = z - p.Z;
            Raise(OreScan.Saltpeter, System.Math.Sqrt(dx * dx + dz * dz) - p.Radius);
        }
        foreach (var p in gen.SulfurNear(x, z, Reach[^1]))
        {
            double dx = x - p.X, dz = z - p.Z;
            Raise(OreScan.Sulfur, System.Math.Sqrt(dx * dx + dz * dz) - p.Radius);
        }
        if (gen.Seams)
            foreach (var s in gen.SeamsNear(x, z, Reach[^1] + 24).Concat(gen.ExtraSeamsNear(x, z, Reach[^1] + 24))) // ein Gang ist höchstens 24 Blöcke halb so lang (SeamIn)
            {
                double dx = x - s.X, dz = z - s.Z, along = System.Math.Clamp(dz * s.Nx - dx * s.Nz, -s.HalfLength, s.HalfLength);
                double ax = dx + along * s.Nz, az = dz - along * s.Nx;
                Raise(OreScan.Gold, System.Math.Sqrt(ax * ax + az * az) - GoldWidth);
            }
        foreach (var (kind, block) in ((int, ushort)[])[(OreScan.Silver, Content.OreIds.SilverQuartz), (OreScan.Silver, Content.OreIds.SilverGalena), (OreScan.Nickel, Content.OreIds.NickelOre)])
            foreach (var p in gen.OrePocketsNear(block, x, z, NestReach[^1] + 4)) // Paket Ores: kleine Nester, verraten sich nur nah
                levels[kind] = System.Math.Max(levels[kind], LevelAt(System.Math.Sqrt((double)(x - p.X) * (x - p.X) + (double)(z - p.Z) * (z - p.Z)) - p.RadiusH, NestReach, MaxLevel));
        if (gen.SaltBeds)
            foreach (var b in gen.SaltBedsNear(x, z, Reach[^1] + TerrainGenerator.SaltReach))
            {
                double dx = x - b.X, dz = z - b.Z;
                Raise(OreScan.Salt, System.Math.Sqrt(dx * dx + dz * dz) - b.RadiusH);
            }
        return levels;
    }

    /// <summary>So weit links und rechts von seiner Mittellinie gilt ein Quarzgang noch als „genau darunter“: Er steht schräg.</summary>
    private const double GoldWidth = 4;

    // ---------------- Seifen: was ein Fluss von oben mitbringt ----------------

    /// <summary>So viele Blöcke Flusslauf trägt das Wasser schwere Körner; je Viertel davon wird die Spur eine Stufe schwächer.</summary>
    public const int StreamReach = 400;

    /// <summary>
    /// Stufen für Sand aus einem Fluss: Er zeigt, was hier liegt, und dazu, was flussaufwärts am Ufer liegt. Wer dem Wasser entgegen geht, sieht
    /// die Körner mehr werden, bis er am Lager vorbei ist. <paramref name="upstream"/> sind Stellen des Flusslaufs oberhalb mit ihrem Weg im
    /// Wasser bis hierher (alle 12 bis 20 Blöcke genügt eine, höchstens <see cref="StreamReach"/> weit). Nur schwere Körner wandern mit
    /// (<see cref="Items.Panning.GrainOres"/>); Salz, Salpeter, Schwefel und Phosphorit löst das Wasser auf.
    /// </summary>
    public static byte[] InStream(TerrainGenerator gen, int x, int z, IEnumerable<(int X, int Z, double Way)> upstream, Func<Deposit, bool>? empty = null)
    {
        byte[] levels = At(gen, x, z, empty);
        foreach (var (ux, uz, way) in upstream)
        {
            int most = CarriedLevel(way);
            if (most <= 0) continue;
            byte[] there = At(gen, ux, uz, empty);
            foreach (int ore in Items.Panning.GrainOres) levels[ore] = System.Math.Max(levels[ore], (byte)System.Math.Min(there[ore], most));
        }
        return levels;
    }

    /// <summary>
    /// Stufen für eine Pfanne voll Sand oder Kies von dieser Stelle: am Fluss oder Bach auch, was das Wasser von oben mitbringt
    /// (<see cref="TerrainGenerator.Upstream"/>), sonst nur, was hier liegt.
    /// </summary>
    public static byte[] ForPan(TerrainGenerator gen, int x, int z, Func<Deposit, bool>? empty = null) =>
        InStream(gen, x, z, gen.Upstream(x, z, StreamReach).Where((_, i) => i % 2 == 0).Select(p => (p.X, p.Z, (double)p.Way)), empty);

    /// <summary>Höchste Stufe, die nach so vielen Blöcken Flusslauf noch ankommt: 4 dicht unter dem Lager, 0 ab <see cref="StreamReach"/>.</summary>
    public static int CarriedLevel(double way) => way < 0 || way >= StreamReach ? 0 : MaxLevel - 1 - (int)(way * (MaxLevel - 1) / StreamReach);

    public static int KindOf(DepositKind kind) => kind switch
    {
        DepositKind.Copper => 0,
        DepositKind.Tin => 1,
        DepositKind.Iron => 2,
        DepositKind.Zinc => OreScan.Zinc,
        DepositKind.Bismuth => OreScan.Bismuth,
        DepositKind.Phosphorite => OreScan.Phosphorite,
        DepositKind.Chromite => OreScan.Chrome,
        DepositKind.Lead => OreScan.Lead,
        DepositKind.Pyrite => OreScan.Sulfur,
        _ => OreScan.Coal,
    };
}
