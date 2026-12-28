using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Net;

// Nachrichten der Boote. Wer fährt, rechnet sein Boot selbst (Physics/BoatBody.cs) und meldet es; der Server prüft und verteilt.

/// <summary>
/// Spiel an Server, vom Fahrer: Lage und Tempo seines Boots. <paramref name="Stroke"/> ist die Stelle im Ruderzug (0 bis 1),
/// <paramref name="Rudder"/> der Ausschlag nach rechts (−1 bis 1), beides nur fürs Bild.
/// </summary>
public sealed record BoatMoveMsg(int BoatId, Vec3d Position, float Yaw, float Speed, float Slide, float Spin, float Stroke, float Rudder) : IMessage
{
    public MessageType Type => MessageType.BoatMove;

    public void Write(BinaryWriter w)
    {
        w.Write(BoatId); w.Write(Position); w.Write(Yaw); w.Write(Speed); w.Write(Slide); w.Write(Spin); w.Write(Stroke); w.Write(Rudder);
    }

    public static BoatMoveMsg Read(BinaryReader r) => new(r.ReadInt32(), new Vec3d(r.ReadFinite(), r.ReadFinite(), r.ReadFinite()), r.ReadFiniteSingle(), r.ReadFiniteSingle(), r.ReadFiniteSingle(),
        r.ReadFiniteSingle(), r.ReadFiniteSingle(), r.ReadFiniteSingle());
}

/// <summary>Was ein Insasse mit dem Boot macht. Einsteigen, Bauen und Beladen laufen über Rechtsklick (<see cref="UseEntityMsg"/>).</summary>
public enum BoatAct : byte
{
    Leave = 0,
    NextSeat = 1, // auf den nächsten freien Platz
    Sail = 2,     // Segel setzen oder reffen
    Lamp = 3,
    Net = 4,
    Engine = 5,   // Kessel oder Antrieb an und aus
    Hold = 6,     // Laderaum öffnen
    Use = 7,      // was in der Hand ist, am eigenen Boot benutzen (Brennstoff nachlegen, anzünden, Gerät anbauen)
}

public sealed record BoatActMsg(BoatAct Act) : IMessage
{
    public MessageType Type => MessageType.BoatAct;
    public void Write(BinaryWriter w) => w.Write((byte)Act);
    public static BoatActMsg Read(BinaryReader r) => new((BoatAct)r.ReadByte());
}

/// <summary>
/// Server an Spiel: Zustand eines Boots, bei jeder Änderung und wenn es in Sicht kommt. <paramref name="Step"/>: so viele Bauschritte sind
/// fertig (<see cref="BoatDef.Steps"/>), <paramref name="Added"/>: so viele Stücke liegen schon im laufenden. <paramref name="Power"/>:
/// was der Antrieb gerade hergibt (Anteil vom Reisetempo). <paramref name="Fuel"/>: Vorrat und <paramref name="Load"/>: Fang im Schleppnetz, je
/// 0 bis 1. <paramref name="Riders"/>: Spieler je Platz, 0 ist frei. <see cref="Cable"/>: die Ladesäule, an deren Kabel es hängt.
/// </summary>
public sealed record BoatStateMsg(int BoatId, BoatFlags Flags, byte Step, ushort Added, float Power, float Fuel, float Load, int[] Riders) : IMessage
{
    public BlockPos? Cable { get; init; }

    public MessageType Type => MessageType.BoatState;

    public void Write(BinaryWriter w)
    {
        w.Write(BoatId); w.Write((byte)Flags); w.Write(Step); w.Write(Added); w.Write(Power); w.Write(Fuel); w.Write(Load);
        w.Write((byte)Riders.Length);
        foreach (int id in Riders) w.Write(id);
        w.Write(Cable is not null);
        if (Cable is { } post) w.Write(post);
    }

    public static BoatStateMsg Read(BinaryReader r)
    {
        int boat = r.ReadInt32();
        var flags = (BoatFlags)r.ReadByte();
        byte step = r.ReadByte();
        ushort added = r.ReadUInt16(); // die 298 Bretter des Segelboots passen nicht in ein Byte
        float power = r.ReadFiniteSingle(), fuel = r.ReadFiniteSingle(), load = r.ReadFiniteSingle();
        var riders = new int[r.ReadByte()];
        for (int i = 0; i < riders.Length; i++) riders[i] = r.ReadInt32();
        return new(boat, flags, step, added, power, fuel, load, riders) { Cable = r.ReadBoolean() ? r.ReadBlockPos() : null };
    }

    public bool Equals(BoatStateMsg? o) => o is not null && (BoatId, Flags, Step, Added, Power, Fuel, Load) == (o.BoatId, o.Flags, o.Step, o.Added, o.Power, o.Fuel, o.Load)
        && Riders.SequenceEqual(o.Riders) && Cable == o.Cable;
    public override int GetHashCode() => HashCode.Combine(BoatId, Flags, Step, Added);
}

/// <summary>Server an Spiel: Du sitzt auf Platz <paramref name="Seat"/> dieses Boots; <paramref name="BoatId"/> 0 heißt: Du sitzt nicht mehr.</summary>
public sealed record BoatSeatMsg(int BoatId, byte Seat) : IMessage
{
    public MessageType Type => MessageType.BoatSeat;
    public void Write(BinaryWriter w) { w.Write(BoatId); w.Write(Seat); }
    public static BoatSeatMsg Read(BinaryReader r) => new(r.ReadInt32(), r.ReadByte());
}

/// <summary>Server an den Fahrer: Dein Boot ist hier und so schnell (die gemeldete Lage war nicht möglich, oder etwas hat es angeschoben).</summary>
public sealed record BoatPushMsg(int BoatId, Vec3d Position, float Yaw, float Speed) : IMessage
{
    public MessageType Type => MessageType.BoatPush;
    public void Write(BinaryWriter w) { w.Write(BoatId); w.Write(Position); w.Write(Yaw); w.Write(Speed); }
    public static BoatPushMsg Read(BinaryReader r) => new(r.ReadInt32(), r.ReadVec3d(), r.ReadFiniteSingle(), r.ReadFiniteSingle());
}
