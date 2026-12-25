using Selfcraft.Core.World;

namespace Selfcraft.Core.Net;

// Nachrichten der Gruppe „Ausrüstung“ (Moderne)

/// <summary>Spiel an Server: Der Erzscanner in der Hand schickt einen Ping in diese Richtung (Bogenmaß).</summary>
public sealed record ScanMsg(float Yaw, float Pitch) : IMessage
{
    public MessageType Type => MessageType.Scan;
    public void Write(BinaryWriter w) { w.Write(Yaw); w.Write(Pitch); }
    public static ScanMsg Read(BinaryReader r) => new(r.ReadFiniteSingle(), r.ReadFiniteSingle());
}

/// <summary>Spiel an Server: die getragene Stirnlampe ein- oder ausschalten.</summary>
public sealed record HeadlampMsg : IMessage
{
    public MessageType Type => MessageType.Headlamp;
    public void Write(BinaryWriter w) { }
    public static HeadlampMsg Read(BinaryReader r) => new();
}

/// <summary>Server an Spiel: was der Ping gefunden hat, als grobe Punkte (<see cref="OreDot"/>). Auch leer, dann war da nichts.</summary>
public sealed record OreScanMsg(OreDot[] Dots) : IMessage
{
    public MessageType Type => MessageType.OreScan;

    public void Write(BinaryWriter w)
    {
        w.Write((ushort)Dots.Length);
        foreach (var d in Dots) { w.Write(d.Kind); w.Write(d.Sector); w.Write(d.Ring); w.Write(d.Strength); }
    }

    public static OreScanMsg Read(BinaryReader r)
    {
        var dots = new OreDot[r.ReadUInt16()];
        for (int i = 0; i < dots.Length; i++) dots[i] = new OreDot(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte());
        return new(dots);
    }

    public bool Equals(OreScanMsg? other) => other is not null && Dots.SequenceEqual(other.Dots);
    public override int GetHashCode() => Dots.Length;
}

/// <summary>Was mit einem Tier, einem Kadaver oder einer Harpune gerade ist.</summary>
public enum EntityMark : byte
{
    None = 0,   // nichts mehr
    Asleep = 1, // schläft (Betäubungsgewehr)
    Line = 2,   // hängt an der Leine der Harpune dieses Spielers
    Rope = 3,   // schläft und wird von diesem Spieler am Seil gezogen
}

/// <summary>Server an Spiel: Zeichen an einem Ding; kommt jede Sekunde neu, solange es gilt. <paramref name="PlayerId"/> hält das andere Ende.</summary>
public sealed record EntityMarkMsg(int EntityId, EntityMark Mark, int PlayerId) : IMessage
{
    /// <summary>So lange (Sekunden) gilt ein Zeichen im Spiel, wenn keines nachkommt.</summary>
    public const double Lasts = 2.5;

    public MessageType Type => MessageType.EntityMark;
    public void Write(BinaryWriter w) { w.Write(EntityId); w.Write((byte)Mark); w.Write(PlayerId); }
    public static EntityMarkMsg Read(BinaryReader r) => new(r.ReadInt32(), (EntityMark)r.ReadByte(), r.ReadInt32());
}
