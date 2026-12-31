using Selfcraft.Core.Players;

namespace Selfcraft.Core.Net;

/// <summary>Spiel an Server: Der Spieler schlägt seine Statistik auf.</summary>
public sealed record AskRecordMsg : IMessage
{
    public MessageType Type => MessageType.AskRecord;

    public void Write(BinaryWriter w) { }

    public static AskRecordMsg Read(BinaryReader r) => new();
}

/// <summary>Server an Spiel: die eigene Statistik, wie sie gerade steht.</summary>
public sealed record RecordMsg(PlayerRecord Record) : IMessage
{
    private const int Most = 1000; // mehr Arten gibt es nicht; schützt vor Unsinn

    public MessageType Type => MessageType.Record;

    public void Write(BinaryWriter w)
    {
        var r = Record;
        foreach (double number in new[] { r.Since, r.Seconds, r.Days }) w.Write(number);
        foreach (long number in new[] { r.Broken, r.Placed, r.Made, r.Fish, r.Harvested }) w.Write(number);
        WriteAll(w, r.Ways, w.Write);
        WriteAll(w, r.Kills, w.Write);
        WriteAll(w, r.Deaths, w.Write);
        WriteAll(w, r.Epochs, mark => { w.Write(mark.Day); w.Write(mark.Seconds); });
    }

    public static RecordMsg Read(BinaryReader r) => new(new PlayerRecord
    {
        Since = r.ReadDouble(), Seconds = r.ReadDouble(), Days = r.ReadDouble(),
        Broken = r.ReadInt64(), Placed = r.ReadInt64(), Made = r.ReadInt64(), Fish = r.ReadInt64(), Harvested = r.ReadInt64(),
        Ways = ReadAll(r, r.ReadDouble), Kills = ReadAll(r, r.ReadInt32), Deaths = ReadAll(r, r.ReadInt32),
        Epochs = ReadAll(r, () => new EpochMark(r.ReadDouble(), r.ReadDouble())),
    });

    private static void WriteAll<T>(BinaryWriter w, Dictionary<string, T> all, Action<T> write)
    {
        w.Write((ushort)System.Math.Min(all.Count, Most));
        foreach (var (name, value) in all.Take(Most))
        {
            w.Write(name);
            write(value);
        }
    }

    private static Dictionary<string, T> ReadAll<T>(BinaryReader r, Func<T> read)
    {
        int count = r.ReadUInt16();
        if (count > Most) throw new InvalidDataException($"Statistik mit {count} Arten");
        var all = new Dictionary<string, T>(count);
        for (int i = 0; i < count; i++) all[r.ReadString()] = read();
        return all;
    }
}
