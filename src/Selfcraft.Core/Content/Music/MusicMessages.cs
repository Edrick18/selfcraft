using Selfcraft.Core.Math;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Content;

/// <summary>Ein Ereignis beim freien Spielen: wann (Millisekunden auf der Uhr dessen, der spielt), welcher Ton, wie stark; Anschlag 0 lässt ihn los.</summary>
public readonly record struct KeyStroke(uint At, byte Note, byte Force);

/// <summary>Vom Spieler: Er beginnt zu spielen, aus der Liste (<see cref="Scores.All"/>) oder frei, auf dem Instrument in der Hand oder dem, das dort steht.</summary>
public sealed record PlayMsg(byte Piece, BlockPos? At) : ContentMsg
{
    public const byte Number = 0, Free = 255;
    public override ContentId Pack => ContentId.Music;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) { w.Write(Piece); w.Write(At is not null); if (At is { } p) w.Write(p); }
    public static PlayMsg Read(BinaryReader r) => new(r.ReadByte(), r.ReadBoolean() ? r.ReadBlockPos() : null);
}

/// <summary>Vom Spieler: Er hört auf.</summary>
public sealed record StopPlayMsg : ContentMsg
{
    public const byte Number = 1;
    public override ContentId Pack => ContentId.Music;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) { }
    public static StopPlayMsg Read(BinaryReader r) => new();
}

/// <summary>Frei gespielte Töne, ein paar auf einmal: vom Spieler (<paramref name="Player"/> 0) zum Server und von dort an alle in Hörweite.</summary>
public sealed record StrokesMsg(int Player, KeyStroke[] Strokes) : ContentMsg
{
    public const byte Number = 2;
    public const int Most = 48;
    public override ContentId Pack => ContentId.Music;
    public override byte Kind => Number;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(Player);
        w.Write((byte)Strokes.Length);
        foreach (var k in Strokes) { w.Write(k.At); w.Write(k.Note); w.Write(k.Force); }
    }

    public static StrokesMsg Read(BinaryReader r)
    {
        int player = r.ReadInt32(), n = r.ReadByte();
        if (n > Most) throw new InvalidDataException($"{n} Töne auf einmal");
        var list = new KeyStroke[n];
        for (int i = 0; i < n; i++) list[i] = new(r.ReadUInt32(), r.ReadByte(), r.ReadByte());
        return new(player, list);
    }
}

/// <summary>
/// An alle in Hörweite: Jemand spielt (oder hört auf). Wer in derselben <paramref name="Group"/> spielt, hat denselben Anfang; <paramref name="Elapsed"/> sagt, wie lange
/// der her ist (Millisekunden); negativ: Er hebt das Instrument noch, gleich geht es los.
/// </summary>
public sealed record PerformMsg(int Player, bool On, byte Instrument = 0, byte Piece = PlayMsg.Free, byte Role = 0, int Group = 0, int Elapsed = 0, BlockPos? At = null) : ContentMsg
{
    public const byte Number = 3;
    public override ContentId Pack => ContentId.Music;
    public override byte Kind => Number;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(Player);
        w.Write(On);
        if (!On) return;
        w.Write(Instrument);
        w.Write(Piece);
        w.Write(Role);
        w.Write(Group);
        w.Write(Elapsed);
        w.Write(At is not null);
        if (At is { } p) w.Write(p);
    }

    public static PerformMsg Read(BinaryReader r)
    {
        int player = r.ReadInt32();
        return !r.ReadBoolean() ? new(player, false) : new(player, true, r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadInt32(), r.ReadInt32(), r.ReadBoolean() ? r.ReadBlockPos() : null);
    }
}

/// <summary>Was ein Plattenspieler tut.</summary>
public enum DeckState : byte { Still, Plays, Records }

/// <summary>An alle in Hörweite: Was dieser Plattenspieler tut, wie weit die Platte ist (Millisekunden) und wie lange er noch läuft (Sekunden; ohne Feder 65535).</summary>
public sealed record DeckMsg(BlockPos At, DeckState State, ushort Disc = 0, int Record = 0, uint Elapsed = 0, ushort Spring = 0) : ContentMsg
{
    public const byte Number = 4;
    public override ContentId Pack => ContentId.Music;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) { w.Write(At); w.Write((byte)State); w.Write(Disc); w.Write(Record); w.Write(Elapsed); w.Write(Spring); }
    public static DeckMsg Read(BinaryReader r) => new(r.ReadBlockPos(), (DeckState)r.ReadByte(), r.ReadUInt16(), r.ReadInt32(), r.ReadUInt32(), r.ReadUInt16());
}

/// <summary>Vom Spieler: Er hat diese Aufnahme noch nicht und braucht sie. Der Server antwortet mit <see cref="DiscMsg"/>.</summary>
public sealed record DiscAskMsg(int Record) : ContentMsg
{
    public const byte Number = 5;
    public override ContentId Pack => ContentId.Music;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) => w.Write(Record);
    public static DiscAskMsg Read(BinaryReader r) => new(r.ReadInt32());
}

/// <summary>Eine selbst bespielte Platte: die Noten darauf (<see cref="Recording"/>).</summary>
public sealed record DiscMsg(int Record, byte[] Data) : ContentMsg
{
    public const byte Number = 6;
    public override ContentId Pack => ContentId.Music;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) { w.Write(Record); w.Write(Data.Length); w.Write(Data); }

    public static DiscMsg Read(BinaryReader r)
    {
        int record = r.ReadInt32(), n = r.ReadInt32();
        if (n is < 0 or > Recording.MostBytes) throw new InvalidDataException($"Aufnahme mit {n} Bytes");
        return new(record, r.ReadBytes(n));
    }
}

/// <summary>An alle in Hörweite: Die Turmglocke schlägt so oft (Zug am Seil: einmal, Stunde: so oft, wie sie zählt).</summary>
public sealed record BellMsg(BlockPos At, byte Strokes) : ContentMsg
{
    public const byte Number = 7;
    public override ContentId Pack => ContentId.Music;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) { w.Write(At); w.Write(Strokes); }
    public static BellMsg Read(BinaryReader r) => new(r.ReadBlockPos(), r.ReadByte());
}

/// <summary>Vom Spieler: Er schüttelt die Handglocke.</summary>
public sealed record HandBellMsg : ContentMsg
{
    public const byte Number = 8;
    public override ContentId Pack => ContentId.Music;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) { }
    public static HandBellMsg Read(BinaryReader r) => new();
}

public static class MusicMessages
{
    public static ContentMsg? Read(byte kind, BinaryReader r) => kind switch
    {
        PlayMsg.Number => PlayMsg.Read(r), StopPlayMsg.Number => StopPlayMsg.Read(r), StrokesMsg.Number => StrokesMsg.Read(r), PerformMsg.Number => PerformMsg.Read(r), DeckMsg.Number => DeckMsg.Read(r),
        DiscAskMsg.Number => DiscAskMsg.Read(r), DiscMsg.Number => DiscMsg.Read(r), BellMsg.Number => BellMsg.Read(r), HandBellMsg.Number => HandBellMsg.Read(r), _ => null,
    };
}
