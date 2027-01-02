using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

// Was in den Blöcken des Pakets steht. Jeder Stand ist eine Bytefolge (BlockContainer.Game): So liegt er im Spielstand, und so bekommen ihn die Spieler.

/// <summary>Ein Brett mit seiner Partie: die Schritte, wer auf welcher Seite spielt und ob jemand ein Unentschieden anbietet.</summary>
public sealed class TableMatch(TableKind kind)
{
    public TableGame Game { get; set; } = TableGame.New(kind);

    /// <summary>Namen der Spieler, leer = Platz frei. Wer zuerst für eine Seite zieht, sitzt dort.</summary>
    public string[] Seats { get; } = ["", ""];

    /// <summary>Die Seite, die ein Unentschieden anbietet, oder -1.</summary>
    public int DrawBy { get; set; } = -1;

    public bool IsFresh => Game.History.Count == 0;

    /// <summary>Die Seite dieses Spielers; -1, wenn er keine hat.</summary>
    public int SideOf(string name) => Seats[0] == name && name.Length > 0 ? 0 : Seats[1] == name && name.Length > 0 ? 1 : -1;

    /// <summary>Spielt dieser Spieler allein, also beide Seiten? Solange kein anderer sitzt.</summary>
    public bool IsAlone(string name) => Seats.All(s => s.Length == 0 || s == name);

    /// <summary>
    /// Darf dieser Spieler für die Seite am Zug ziehen? Auf einen freien Platz setzt sich, wer zieht. Hat er schon die andere Seite, spielt er beide, bis sich
    /// jemand dazusetzt.
    /// </summary>
    public bool MayMove(string name) => Seats[Game.Turn] is var seat && (seat == name || seat.Length == 0);

    /// <summary>Nach einem Zug der Seite <paramref name="side"/>: Der Platz gehört jetzt diesem Spieler, es sei denn, er spielt schon die andere.</summary>
    public void Claim(int side, string name)
    {
        if (Seats[side].Length == 0 && Seats[1 - side] != name) Seats[side] = name;
    }

    public byte[] Pack()
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write((byte)Game.Kind);
        w.Write(Seats[0]);
        w.Write(Seats[1]);
        w.Write((sbyte)DrawBy);
        w.Write((ushort)Game.History.Count);
        foreach (var m in Game.History) { w.Write(m.From); w.Write(m.To); w.Write(m.Extra); }
        w.Flush();
        return ms.ToArray();
    }

    /// <summary>Liest einen Stand; <paramref name="before"/> spart das Nachspielen, wenn nur etwas dazukam. Unlesbares gibt ein frisches Brett.</summary>
    public static TableMatch Unpack(TableKind kind, byte[]? data, TableMatch? before = null)
    {
        var match = new TableMatch(kind);
        if (data is not { Length: > 0 }) return match;
        try
        {
            using var r = new BinaryReader(new MemoryStream(data));
            if (r.ReadByte() != (byte)kind) return match;
            (match.Seats[0], match.Seats[1], match.DrawBy) = (r.ReadString(), r.ReadString(), r.ReadSByte());
            var steps = new GameMove[System.Math.Min((int)r.ReadUInt16(), TableGame.MaxSteps)];
            for (int i = 0; i < steps.Length; i++) steps[i] = new GameMove(r.ReadByte(), r.ReadByte(), r.ReadByte());
            if (before is not null && before.Game.Kind == kind && before.Game.History.Count <= steps.Length && before.Game.History.SequenceEqual(steps.Take(before.Game.History.Count)))
            {
                match.Game = before.Game;
                foreach (var m in steps.Skip(before.Game.History.Count))
                    if (!match.Game.Enter(m)) break;
            }
            else match.Game = TableGame.Replay(kind, steps);
        }
        catch (Exception e) when (e is IOException or FormatException or ArgumentException) { return new TableMatch(kind); }
        return match;
    }
}

/// <summary>Was mit dem Kegelstand geschah, als sein Stand zuletzt gemeldet wurde: danach richtet sich, wie das Spiel die Kegel bewegt.</summary>
public enum DeckNews : byte { Rest, ByHand, ByMachine, Thrown }

/// <summary>Kegelstand: wo die neun Kegel sind und welche Kugeln im Fang liegen.</summary>
public sealed record PinDeckState(PinPose[] Pins, int Balls, DeckNews News)
{
    public static PinDeckState Fresh => new(PinFall.AllUpright(), 0, DeckNews.Rest);

    public int Standing => Pins.Count(PinFall.Stands);
    public int Lying => Pins.Count(p => !p.Away && !PinFall.Stands(p));

    public byte[] Pack()
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write((byte)News);
        w.Write((byte)Balls);
        foreach (var p in Pins)
        {
            w.Write(p.X); w.Write(p.Y); w.Write(p.Z);
            w.Write(p.Qx); w.Write(p.Qy); w.Write(p.Qz); w.Write(p.Qw);
            w.Write(p.Away);
        }
        w.Flush();
        return ms.ToArray();
    }

    private const int Length = 2 + PinFall.Pins * (7 * 4 + 1);

    public static PinDeckState Unpack(byte[]? data)
    {
        if (data is not { Length: Length }) return Fresh;
        using var r = new BinaryReader(new MemoryStream(data));
        var news = (DeckNews)r.ReadByte();
        int balls = r.ReadByte();
        var pins = new PinPose[PinFall.Pins];
        for (int i = 0; i < pins.Length; i++)
        {
            pins[i] = new PinPose(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadBoolean());
            if (!(MathF.Abs(pins[i].X) < 2 && MathF.Abs(pins[i].Y) < 2 && MathF.Abs(pins[i].Z) < 30)) return Fresh; // auch NaN
        }
        return new PinDeckState(pins, System.Math.Min(balls, GameIds.BallSlots), news);
    }
}

/// <summary>Kegeln: in die Vollen (immer alle neun) oder Abräumen (stehen bleibt, was steht, bis alle liegen).</summary>
public enum BowlMode : byte { Full, Clear }

/// <summary>Ein Spieler auf der Tafel mit seinen Würfen oder Schüssen.</summary>
public sealed record ScoreLine(string Name, bool Shots, List<byte> Throws)
{
    /// <summary>Kranz: alle bis auf den König; Ratz: kein Kegel oder in die Rinne.</summary>
    public const byte Wreath = 16, Gutter = 32;

    public int Sum => Throws.Sum(t => t & 15);

    public static string Write(byte t) => (t & Gutter) != 0 ? "–" : (t & Wreath) != 0 ? "K8" : (t & 15).ToString(System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>Die Tafel: wer wie viel geworfen oder geschossen hat.</summary>
public sealed class ScoreSheet
{
    public const int MaxLines = 6, MostThrows = 30;
    public static readonly int[] Rounds = [5, 10, 20, 30];

    public int PerGame { get; set; } = 10;
    public BowlMode Mode { get; set; }
    public List<ScoreLine> Lines { get; } = [];

    /// <summary>Schreibt einen Wurf an. Ist die Runde dieses Spielers voll, zählt er nicht mehr mit; der Siebte verdrängt, wer am längsten nichts warf.</summary>
    public bool Add(string name, bool shots, byte value)
    {
        int at = Lines.FindIndex(l => l.Name == name && l.Shots == shots);
        if (at < 0)
        {
            if (Lines.Count >= MaxLines) Lines.RemoveAt(0);
            Lines.Add(new ScoreLine(name, shots, []));
            at = Lines.Count - 1;
        }
        if (Lines[at].Throws.Count >= PerGame) return false;
        Lines[at].Throws.Add(value);
        return true;
    }

    public bool IsOver => Lines.Count > 0 && Lines.All(l => l.Throws.Count >= PerGame);

    public byte[] Pack()
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write((byte)PerGame);
        w.Write((byte)Mode);
        w.Write((byte)Lines.Count);
        foreach (var l in Lines)
        {
            w.Write(l.Name);
            w.Write(l.Shots);
            w.Write((byte)l.Throws.Count);
            w.Write(l.Throws.ToArray());
        }
        w.Flush();
        return ms.ToArray();
    }

    public static ScoreSheet Unpack(byte[]? data)
    {
        var sheet = new ScoreSheet();
        if (data is not { Length: > 0 }) return sheet;
        try
        {
            using var r = new BinaryReader(new MemoryStream(data));
            int per = r.ReadByte();
            if (Rounds.Contains(per)) sheet.PerGame = per;
            sheet.Mode = (BowlMode)System.Math.Min(r.ReadByte(), (byte)BowlMode.Clear);
            int n = System.Math.Min((int)r.ReadByte(), MaxLines);
            for (int i = 0; i < n; i++) sheet.Lines.Add(new ScoreLine(r.ReadString(), r.ReadBoolean(), [.. r.ReadBytes(r.ReadByte())]));
        }
        catch (Exception e) when (e is IOException or FormatException or ArgumentException) { return new ScoreSheet(); }
        return sheet;
    }
}

/// <summary>Ein Treffer: wo auf der Scheibe (Pixel um die Mitte, X nach rechts von vorn gesehen), wohin das Geschoss flog und was es ist; 0 = nur ein Loch.</summary>
public readonly record struct TargetMark(float X, float Y, float Yaw, float Pitch, ushort Item);

/// <summary>Zielscheibe: was darin steckt (gleiche Reihenfolge wie die vollen Felder des Behälters) und die Löcher von Kugeln und Steinen.</summary>
public sealed class TargetState
{
    public const int MaxHoles = 40;

    /// <summary>Halbmesser der Scheibe, Breite eines Rings, Höhe der Mitte und Lage der Vorderseite (Pixel, Scheibe nach Norden gestellt, also von Süden beschossen).</summary>
    public const double Radius = 7, RingWide = Radius / 10, Middle = 8.5, Face = 9;

    public List<TargetMark> Stuck { get; } = [];
    public List<TargetMark> Holes { get; } = [];

    public static int Ring(double x, double y) => System.Math.Sqrt(x * x + y * y) is var d && d <= Radius ? System.Math.Max(1, 10 - (int)(d / RingWide)) : 0;

    public byte[] Pack()
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        foreach (var list in (List<TargetMark>[])[Stuck, Holes])
        {
            w.Write((byte)list.Count);
            foreach (var m in list) { w.Write(m.X); w.Write(m.Y); w.Write(m.Yaw); w.Write(m.Pitch); w.Write(m.Item); }
        }
        w.Flush();
        return ms.ToArray();
    }

    public static TargetState Unpack(byte[]? data)
    {
        var state = new TargetState();
        if (data is not { Length: > 0 }) return state;
        try
        {
            using var r = new BinaryReader(new MemoryStream(data));
            foreach (var list in (List<TargetMark>[])[state.Stuck, state.Holes])
                for (int n = r.ReadByte(); n > 0; n--) list.Add(new TargetMark(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadUInt16()));
        }
        catch (IOException) { return new TargetState(); }
        return state;
    }

    /// <summary>Wo ein Strahl die Scheibe in diesem Block trifft: Abstand, Stelle und ob von vorn; null, wenn er vorbeigeht.</summary>
    public static (double Far, double X, double Y, bool Front)? Hit(BlockPos pos, int facing, Vec3d from, Vec3d dir, double within)
    {
        var (sx, sz) = GameIds.Step(facing); // dorthin schaut der Schütze
        double ahead = dir.X * sx + dir.Z * sz;
        if (System.Math.Abs(ahead) < 1e-6) return null;
        // Ebene der Vorderseite; von hinten die Rückwand drei Pixel dahinter
        double depth = ahead > 0 ? 8 - Face : 8 - Face + 3, cx = pos.X + 0.5 + sx * depth / 16, cz = pos.Z + 0.5 + sz * depth / 16;
        double t = ((cx - from.X) * sx + (cz - from.Z) * sz) / ahead;
        if (t < 0 || t > within) return null;
        var at = from + dir * t;
        double x = ((at.X - cx) * -sz + (at.Z - cz) * sx) * 16, y = (at.Y - pos.Y) * 16 - Middle;
        return x * x + y * y <= (Radius + 0.3) * (Radius + 0.3) ? (t, x, y, ahead > 0) : null;
    }
}
