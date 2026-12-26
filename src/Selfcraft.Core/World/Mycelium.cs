using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>Worin ein Myzel sitzt. Wild gibt es nur Erde und Stamm, die übrigen legt man selbst an.</summary>
public enum MyceliumHost : byte { Ground, Trunk, LaidLog, StrawBed, Box }

/// <summary>Was an einer Stelle als Nächstes geschieht (<see cref="Mycelium.Next"/>).</summary>
public enum MyceliumTurn : byte
{
    None,
    /// <summary>Zeit für Früchte: Wer die Stelle führt, sucht Plätze und meldet sie mit <see cref="Mycelium.Bear"/>.</summary>
    Bear,
    /// <summary>Die stehenden Pilze vergehen: Sie verschwinden aus der Welt, dann <see cref="Mycelium.Wither"/>.</summary>
    Wither,
    /// <summary>Der letzte Schub ist vorbei, der Wirt ist verbraucht.</summary>
    Spent,
}

/// <summary>Ein einzelner Pilz; bei Baumpilzen sagt <paramref name="Side"/>, wo der Stamm steht (<see cref="Facings.Dir"/>).</summary>
public readonly record struct ShroomFruit(BlockPos Pos, int Side = 0);

/// <summary>
/// Der Rhythmus einer Art: so lange stehen Früchte, so viele gute Tage ruht sie danach. <paramref name="Lasts"/>: vergeht weder bei Frost noch mit der Zeit (Zunderschwamm).
/// </summary>
public readonly record struct MyceliumLife(double FruitDays, double RestDays, bool Lasts = false)
{
    /// <summary>
    /// Einmal je Art und Welt gewürfelt, wie in Vintage Story (<c>BEMycelium</c>): Früchte 20 bis 40 Tage, Ruhe 10 bis 20 Tage. In einer Welt haben alle wilden Stellen einer Art
    /// denselben Rhythmus.
    /// </summary>
    public static MyceliumLife Of(long seed, Mushroom kind) => new(
        20 + 20 * Hashing.Unit(seed + 0x5a01, kind.Id, 1, 0),
        10 + 10 * Hashing.Unit(seed + 0x5a01, kind.Id, 2, 0), kind.Lasts);
}

/// <summary>
/// Eine Stelle, an der das Myzel einer Art lebt. Der Pilz ist nur die Frucht; das Myzel bringt ihn immer wieder hervor, bis sein Wirt zerstört ist. Reine Regeln: Woher die Stelle
/// stammt (aus der Weltzahl, <see cref="Wild"/>, oder von Hand angelegt, <see cref="Planted"/>), spielt für sie keine Rolle. Wärme und Feuchte fragt sie von außen ab, ob ein Tag gut
/// war, und wohin die Pilze kommen, sagt ihr, wer sie führt.
/// </summary>
public sealed class Mycelium
{
    /// <summary>Nur Tage über dieser Temperatur (°C, Mitte des Tages) zählen für die Ruhe.</summary>
    public const double WarmDay = 5;

    /// <summary>Unter dieser Temperatur (°C) vergehen stehende Pilze sofort. Das Myzel selbst überlebt.</summary>
    public const double Frost = 0;

    /// <summary>War niemand da, zählen höchstens so viele Tage zurück.</summary>
    public const double CatchUpDays = 50;

    /// <summary>Soweit reicht eine wilde Stelle in der Erde nach allen Seiten (Blöcke), am Stamm nach oben und unten.</summary>
    public const int GroundReach = 7, TrunkReach = 2;

    /// <summary>In einer neuen Welt fängt dieser Anteil der Arten ohne Früchte an.</summary>
    public const double BareShare = 0.33;

    /// <summary>Die Art, als ihr Block (<see cref="Mushroom.Id"/>).</summary>
    public ushort Kind { get; set; }

    /// <summary>Der Block, in dem das Myzel sitzt.</summary>
    public BlockPos Pos { get; set; }

    public MyceliumHost Host { get; set; }

    /// <summary>Von Hand angelegt: Dann stirbt es mit dem Baum, von dem es lebt; eine wilde Stelle nicht.</summary>
    public bool ByHand { get; set; }

    /// <summary>Der Block mit dem Myzel ist weg: Hier kommt nie wieder etwas. Was noch steht, bleibt stehen.</summary>
    public bool Dead { get; set; }

    /// <summary>So viele Schübe kommen noch, −1 = ohne Ende.</summary>
    public int FlushesLeft { get; set; } = -1;

    /// <summary>
    /// Trägt es gerade? Solange ruht es nicht. Bei einer Stelle, die niemand angerührt hat, gehört dazu nicht, dass wirklich ein Pilz steht: Ihr Rhythmus hängt nur an der Zeit, auch wenn
    /// überall Farn im Weg war.
    /// </summary>
    public bool Bearing { get; set; }

    /// <summary>Die Pilze, die gerade stehen. Ändert sich etwas, kommt eine neue Liste: Eine andere Aufgabe darf die alte zu Ende lesen.</summary>
    public IReadOnlyList<ShroomFruit> Fruits { get; set; } = [];

    /// <summary>Tag, an dem die Pilze kamen; gilt nur, solange welche stehen.</summary>
    public double FruitSince { get; set; }

    /// <summary>So viele gute Tage hat es seit den letzten Pilzen geruht.</summary>
    public double Rested { get; set; }

    /// <summary>Bis zu diesem Tag sind die Ruhetage gezählt.</summary>
    public double CountedTo { get; set; }

    /// <summary>Der wievielte Schub gerade steht oder zuletzt stand; jeder fällt anders aus.</summary>
    public int Flush { get; set; }

    /// <summary>
    /// Jemand hat hier etwas getan: gepflückt, den Wirt zerstört oder die Stelle angelegt. Sie geht jetzt ihren eigenen Weg und wird gespeichert. Alle übrigen ergeben sich jederzeit neu
    /// aus Weltzahl, Stelle und Zeit (<see cref="Unfold"/>).
    /// </summary>
    public bool Touched { get; set; }

    /// <summary>Für den, der die Stelle führt: Hat er schon nachgesehen, was von ihr wirklich steht?</summary>
    public bool Settled { get; set; }

    // Pilzzucht (GameServer.ShroomFarm.Growth.cs): Eine Stelle aus Brut braucht Feuchte wie ein Acker, eine wilde hat genug davon.

    /// <summary>Ist sie aus Brut gewachsen? Dann ist ihre Feuchte (0–1) bis zu einer Zeit (Spieltage) gerechnet.</summary>
    public bool Farmed => ByHand && MoistTo > 0;
    public double Moisture { get; set; }
    public double MoistTo { get; set; }

    /// <summary>War der letzte Mittag, der schon gerechnet ist, warm und feucht genug (und im Pilzkasten dunkel)?</summary>
    public bool GoodNoon { get; set; }

    /// <summary>Wann zuletzt ein Beregner goss (Spieltage), 0 = nie.</summary>
    public double Sprinkled { get; set; }

    /// <summary>Bis zu diesem Morgen (<see cref="MorningAt"/>) ist eine unberührte Stelle gerechnet.</summary>
    public int Morning { get; private set; }

    /// <summary>
    /// Eine Stelle, wie sie zu Beginn der Welt (<paramref name="start"/>) ist: Zwei Drittel der Arten tragen schon, verschieden weit in ihrer Zeit, die übrigen ruhen seit bis zu zehn
    /// Tagen. Trägt sie, sucht ihr <see cref="Roll"/> die Plätze aus.
    /// </summary>
    public static Mycelium Wild(long seed, Mushroom kind, BlockPos pos, double start)
    {
        double roll = Hashing.Unit(seed + 0x5a02 + kind.Id, pos.X, pos.Y, pos.Z);
        var m = new Mycelium { Kind = kind.Id, Pos = pos, Host = kind.OnTrunk ? MyceliumHost.Trunk : MyceliumHost.Ground, CountedTo = start, Morning = MorningAt(start) };
        if (StartsBare(seed, kind)) m.Rested = roll * 10;
        else (m.Bearing, m.FruitSince) = (true, start - roll * MyceliumLife.Of(seed, kind).FruitDays);
        return m;
    }

    /// <summary>
    /// Rechnet eine unberührte Stelle bis <paramref name="now"/> weiter, Tag für Tag, immer zur kältesten Stunde: Über Nacht kommen und gehen ihre Pilze. Weil alles nur an der Zeit hängt
    /// (<paramref name="air"/>: die Luft dort zu einer Zeit in Spieltagen), kommt dasselbe heraus, ob jemand dabei war oder nicht, in einem Zug oder in vielen. Wohin die Pilze eines neuen
    /// Schubs kommen, sagt danach <see cref="Roll"/>.
    /// </summary>
    public void Unfold(long seed, in MyceliumLife life, double now, Func<double, double> air)
    {
        for (int last = MorningAt(now); Morning < last;)
        {
            double dawn = ++Morning + DawnHour / 24;
            switch (Next(life, dawn, Bearing && !life.Lasts ? air(dawn) : 0, day => air(day) > WarmDay))
            {
                case MyceliumTurn.Wither: Wither(life, dawn); break;
                case MyceliumTurn.Bear:
                    StartFlush(life, dawn, Ahead(Roll(seed, next: true)));
                    Fruits = [];
                    break;
            }
        }
    }

    /// <summary>Die kälteste Stunde des Tages (<see cref="Climate"/>).</summary>
    private const double DawnHour = 5;

    /// <summary>An welchem Tag war zu dieser Zeit (Spieltage) der letzte Morgen?</summary>
    public static int MorningAt(double time) => (int)System.Math.Floor(time - DawnHour / 24);

    /// <summary>Eine Abschrift, die für sich weitergeht.</summary>
    public Mycelium Copy() => (Mycelium)MemberwiseClone();

    /// <summary>Fängt diese Art in dieser Welt ohne Früchte an?</summary>
    public static bool StartsBare(long seed, Mushroom kind) => Hashing.Unit(seed + 0x5a01, kind.Id, 3, 0) < BareShare;

    /// <summary>Eine von Hand angelegte Stelle: Sie trägt zum ersten Mal, wenn sie <paramref name="runUp"/> gute Tage hinter sich hat, und danach nach jeder Ruhe.</summary>
    public static Mycelium Planted(Mushroom kind, BlockPos pos, MyceliumHost host, in MyceliumLife life, double now, double runUp, int flushes = -1) =>
        new() { Kind = kind.Id, Pos = pos, Host = host, ByHand = true, Touched = true, CountedTo = now, Rested = life.RestDays - runUp, FlushesLeft = flushes };

    /// <summary>
    /// Zählt bis <paramref name="now"/> weiter und sagt, was jetzt ansteht. <paramref name="temperature"/> ist die Luft an der Stelle in diesem Augenblick, <paramref name="good"/>
    /// sagt zu einem Tag (seine Mitte), ob er warm und feucht genug war. Jeder Tag zählt nur einmal.
    /// </summary>
    public MyceliumTurn Next(in MyceliumLife life, double now, double temperature, Func<double, bool> good)
    {
        if (Dead) return MyceliumTurn.None;
        if (Bearing) return !life.Lasts && (temperature < Frost || now - FruitSince > life.FruitDays) ? MyceliumTurn.Wither : MyceliumTurn.None;
        if (FlushesLeft == 0) return MyceliumTurn.Spent;
        CountedTo = System.Math.Max(CountedTo, now - CatchUpDays);
        for (; now - CountedTo >= 1; CountedTo++)
            if (good(System.Math.Floor(CountedTo + 0.5) + 0.5)) Rested++; // der Mittag, der in diesen Tag fällt
        return Rested > life.RestDays - 1e-6 ? MyceliumTurn.Bear : MyceliumTurn.None;
    }

    /// <summary>
    /// Die Pilze stehen. Ihre Zeit ist wie zu Beginn der Welt schon zufällig weit fortgeschritten (<paramref name="ahead"/>, 0–1), von Hand Angelegtes trägt von vorn (0). Fand sich
    /// kein Platz, beginnt die Ruhe von neuem, und ein begrenzter Vorrat an Schüben bleibt.
    /// </summary>
    public void Bear(in MyceliumLife life, IEnumerable<ShroomFruit> fruits, double now, double ahead)
    {
        Fruits = [.. fruits];
        StartFlush(life, now, ahead);
        Bearing = Fruits.Count > 0;
        if (Bearing && FlushesLeft > 0) FlushesLeft--;
    }

    private void StartFlush(in MyceliumLife life, double now, double ahead)
    {
        (Bearing, Rested, CountedTo, FruitSince) = (true, 0, now, now - ahead * life.FruitDays);
        Flush++;
    }

    /// <summary>Wie weit die Pilze eines Schubs in ihrer Zeit schon sind, wenn sie kommen (0–1), aus seinem Wurf (<see cref="Roll"/>).</summary>
    public static double Ahead(long roll) => Hashing.Unit(roll, 7, 7, 7);

    /// <summary>
    /// Die Pilze sind vergangen; aus der Welt nimmt sie, wer die Stelle führt. Die Ruhe beginnt an dem Tag, an dem ihre Zeit um war, auch wenn das niemand gesehen hat, bei Frost
    /// jetzt.
    /// </summary>
    public void Wither(in MyceliumLife life, double now)
    {
        (Fruits, Bearing) = ([], false);
        CountedTo = System.Math.Max(CountedTo, System.Math.Min(now, FruitSince + life.FruitDays));
    }

    /// <summary>
    /// Ein Pilz ist gepflückt oder sonst verschwunden. Schadet dem Myzel nicht; war es der letzte, beginnt sofort die Ruhe. Stehen mehrere in einem Block, sagt <paramref name="side"/>,
    /// welcher (−1 = alle dort). Wahr, wenn er von dieser Stelle war.
    /// </summary>
    public bool Picked(BlockPos pos, double now, int side = -1)
    {
        ShroomFruit[] left = [.. Fruits.Where(f => f.Pos != pos || side >= 0 && f.Side != side)];
        if (left.Length == Fruits.Count) return false;
        Fruits = left;
        if (left.Length == 0) (Bearing, CountedTo) = (false, now);
        return true;
    }

    // ---------------- wohin die Pilze kommen ----------------

    /// <summary>Würfel für den Schub, der steht, oder für den nächsten: gleiche Welt, gleiche Stelle, gleicher Schub geben dieselben Pilze.</summary>
    public long Roll(long seed, bool next = false) => (long)Hashing.Hash(seed + 0x5a03 + Kind + ((long)(next ? Flush + 1 : Flush) << 20), Pos.X, Pos.Y, Pos.Z);

    /// <summary>
    /// Pilze aus der Erde: 2 bis 12 Versuche im Umkreis von <see cref="GroundReach"/>, jeder auf der Oberfläche seiner Säule, wenn sie höchstens ebenso viel höher oder tiefer liegt.
    /// <paramref name="top"/> gibt den Platz über dem Boden (Block, in dem der Pilz stünde) oder nichts, wo keiner wachsen kann.
    /// </summary>
    public static List<ShroomFruit> FromGround(long roll, BlockPos spot, Func<int, int, BlockPos?> top)
    {
        var fruits = new List<ShroomFruit>();
        const int wide = 2 * GroundReach + 1;
        for (int i = 0, tries = 2 + (int)(Hashing.Unit(roll, 0, 0, 0) * 11); i < tries; i++)
        {
            int x = spot.X - GroundReach + (int)(Hashing.Unit(roll, i, 1, 0) * wide), z = spot.Z - GroundReach + (int)(Hashing.Unit(roll, i, 2, 0) * wide);
            if (top(x, z) is { } at && System.Math.Abs(at.Y - 1 - spot.Y) <= GroundReach && !fruits.Exists(f => f.Pos == at)) fruits.Add(new(at));
        }
        return fruits;
    }

    /// <summary>
    /// Pilze an einem stehenden Stamm: 1 bis 5 Versuche, bis <see cref="TrunkReach"/> Blöcke über und unter der Stelle. <paramref name="trunk"/> sagt, ob dort ein Stamm ohne Harz ist;
    /// reihum bekommt die erste freie Seite (<paramref name="free"/>) den Pilz.
    /// </summary>
    public static List<ShroomFruit> FromTrunk(long roll, BlockPos spot, Func<BlockPos, bool> trunk, Func<BlockPos, bool> free)
    {
        var fruits = new List<ShroomFruit>();
        for (int i = 0, tries = 1 + (int)(Hashing.Unit(roll, 0, 0, 1) * 5); i < tries; i++)
        {
            var wood = spot.Offset(0, (int)(Hashing.Unit(roll, i, 1, 1) * (2 * TrunkReach + 1)) - TrunkReach, 0);
            if (!trunk(wood)) continue;
            int first = (int)(Hashing.Unit(roll, i, 2, 1) * 4);
            for (int k = 0; k < 4; k++)
            {
                int away = (first + k) & 3;
                var (dx, dz) = Facings.Dir(away);
                var at = wood.Offset(dx, 0, dz);
                if (!free(at) || fruits.Exists(f => f.Pos == at)) continue;
                fruits.Add(new(at, (away + 2) & 3)); // der Stamm steht in der Gegenrichtung
                break;
            }
        }
        return fruits;
    }
}
