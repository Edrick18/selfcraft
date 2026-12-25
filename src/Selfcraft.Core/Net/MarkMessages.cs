using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Net;

// Nachrichten zu Markern und Erzproben

/// <summary>
/// Spiel an Server, Taste N: einen Marker setzen. <paramref name="Entity"/> ist das angeschaute Tier, Boot oder der Karren (0: keines) und geht
/// vor, <paramref name="Block"/> der angeschaute Block; beides leer heißt: dort, wo der Spieler steht. Name und Zeichen findet der Server.
/// </summary>
public sealed record QuickMarkMsg(BlockPos? Block, int Entity) : IMessage
{
    public MessageType Type => MessageType.QuickMark;
    public void Write(BinaryWriter w) { w.Write(Entity); w.Write(Block.HasValue); if (Block is { } b) w.Write(b); }

    public static QuickMarkMsg Read(BinaryReader r)
    {
        int entity = r.ReadInt32();
        return new(r.ReadBoolean() ? r.ReadBlockPos() : null, entity);
    }
}

public enum MarkEdit : byte { Add, Change, Remove }

/// <summary>Spiel an Server: auf der Karte einen Marker setzen (seine Nummer vergibt der Server), ändern oder löschen (dann zählt nur die Nummer).</summary>
public sealed record EditMarkMsg(MarkEdit Edit, MapMark Mark) : IMessage
{
    public MessageType Type => MessageType.EditMark;
    public void Write(BinaryWriter w) { w.Write((byte)Edit); w.Write(Mark); }
    public static EditMarkMsg Read(BinaryReader r) => new((MarkEdit)r.ReadByte(), r.ReadMark());
}

/// <summary>Server an Spiel: alle eigenen Marker, beim Beitreten und wenn die Welt die Karte erlaubt oder verbietet (dann leer).</summary>
public sealed record MarksMsg(MapMark[] Marks) : IMessage
{
    public MessageType Type => MessageType.Marks;
    public void Write(BinaryWriter w) { w.Write((ushort)Marks.Length); foreach (var m in Marks) w.Write(m); }

    public static MarksMsg Read(BinaryReader r)
    {
        var marks = new MapMark[r.ReadUInt16()];
        for (int i = 0; i < marks.Length; i++) marks[i] = r.ReadMark();
        return new(marks);
    }

    public bool Equals(MarksMsg? other) => other is not null && Marks.SequenceEqual(other.Marks);
    public override int GetHashCode() => Marks.Length;
}

/// <summary>Server an Spiel: Dieser Marker ist neu, sieht jetzt so aus, oder ist weg (<paramref name="Gone"/>).</summary>
public sealed record MarkChangedMsg(MapMark Mark, bool Gone) : IMessage
{
    public MessageType Type => MessageType.MarkChanged;
    public void Write(BinaryWriter w) { w.Write(Mark); w.Write(Gone); }
    public static MarkChangedMsg Read(BinaryReader r) => new(r.ReadMark(), r.ReadBoolean());
}

/// <summary>Server an Spiel: alle Erzproben des Spielers, die älteste zuerst. Kommt neu, sobald eine dazukommt.</summary>
public sealed record SamplesMsg(OreSample[] Samples) : IMessage
{
    public MessageType Type => MessageType.Samples;

    public void Write(BinaryWriter w)
    {
        w.Write((ushort)Samples.Length);
        foreach (var s in Samples)
        {
            w.Write((byte)s.Source); w.Write(s.X); w.Write(s.Z);
            w.Write((byte)s.Levels.Length); w.Write(s.Levels);
            w.Write((byte)(s.Depths?.Length ?? 0)); if (s.Depths is { } d) w.Write(d);
        }
    }

    public static SamplesMsg Read(BinaryReader r)
    {
        var samples = new OreSample[r.ReadUInt16()];
        for (int i = 0; i < samples.Length; i++)
        {
            var (source, x, z) = ((SampleSource)r.ReadByte(), r.ReadInt32(), r.ReadInt32());
            byte[] levels = r.ReadBytes(r.ReadByte());
            samples[i] = new OreSample(source, x, z, levels, r.ReadByte() is > 0 and var n ? r.ReadBytes(n) : null);
        }
        return new(samples);
    }

    public bool Equals(SamplesMsg? other) => other is not null && Samples.Length == other.Samples.Length
        && Samples.Zip(other.Samples).All(p => p.First.Source == p.Second.Source && p.First.X == p.Second.X && p.First.Z == p.Second.Z
            && p.First.Levels.SequenceEqual(p.Second.Levels) && (p.First.Depths ?? []).SequenceEqual(p.Second.Depths ?? []));

    public override int GetHashCode() => Samples.Length;
}

internal static class MarkWire
{
    internal static void Write(this BinaryWriter w, MapMark m)
    {
        w.Write(m.Id); w.Write(m.X); w.Write(m.Y); w.Write(m.Z); w.Write(m.Name); w.Write(m.Rgb); w.Write((byte)m.Icon); w.Write(m.Pinned);
    }

    /// <summary>Der Name wird schon hier gekürzt; alles andere prüft <see cref="MarkBook"/>.</summary>
    internal static MapMark ReadMark(this BinaryReader r) =>
        new(r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), MarkRules.CleanName(r.ReadString()), r.ReadInt32(), (MarkIcon)r.ReadByte(), r.ReadBoolean());
}
