using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Net;

// Nachrichten der Lorenbahn. Der Server rechnet alle Züge (World/Railway.cs); die Spiele schreiben sie entlang der Gleise fort (Client/WagonView.cs).

/// <summary>Was ein Spieler mit einem Fahrzeug macht. Einsteigen, Öffnen, Heizen und Füllen laufen über Rechtsklick (<see cref="UseEntityMsg"/>).</summary>
public enum WagonAct : byte
{
    Leave = 0,  // aussteigen
    Drive = 1,  // Fahrer: 1 vor, −1 zurück, 0 nichts davon
    Push = 2,   // dagegenlaufen, in Richtung X und Z
    Lever = 3,  // Fahrhebel: 1 vor, −1 zurück, 0 Halt; 2 umlegen, 3 umlegen in die andere Richtung
    Couple = 4, // Kupplung vorn (1) oder hinten (−1)
}

public sealed record WagonActMsg(WagonAct Act, int WagonId, sbyte Value = 0, float X = 0, float Z = 0) : IMessage
{
    public MessageType Type => MessageType.WagonAct;
    public void Write(BinaryWriter w) { w.Write((byte)Act); w.Write(WagonId); w.Write(Value); w.Write(X); w.Write(Z); }
    public static WagonActMsg Read(BinaryReader r) => new((WagonAct)r.ReadByte(), r.ReadInt32(), r.ReadSByte(), r.ReadFiniteSingle(), r.ReadFiniteSingle());
}

/// <summary>Lage eines Fahrzeugs, vorn ist seine eigene Vorderseite, und sein Tempo dorthin (Blöcke je Sekunde).</summary>
public readonly record struct WagonPlace(int Id, TrackSpot Spot, float Speed);

/// <summary>Server an Spiel: ein ganzer Zug, damit seine Fahrzeuge auch im Bild ihre Abstände behalten. Gesendet, wenn die Fortschreibung nicht mehr stimmt.</summary>
public sealed record WagonMoveMsg(WagonPlace[] Cars) : IMessage
{
    public MessageType Type => MessageType.WagonMove;

    public void Write(BinaryWriter w)
    {
        w.Write((byte)Cars.Length);
        foreach (var c in Cars)
        {
            w.Write(c.Id);
            w.Write(c.Spot.Pos);
            w.Write((byte)(c.Spot.From + 1 | c.Spot.To + 1 << 3)); // −1 (Gleisende) bis 3
            w.Write((float)c.Spot.At);
            w.Write(c.Speed);
        }
    }

    public static WagonMoveMsg Read(BinaryReader r)
    {
        var cars = new WagonPlace[r.ReadByte()];
        for (int i = 0; i < cars.Length; i++)
        {
            int id = r.ReadInt32();
            var pos = r.ReadBlockPos();
            byte way = r.ReadByte();
            cars[i] = new WagonPlace(id, new TrackSpot(pos, (way & 7) - 1, (way >> 3 & 7) - 1, r.ReadFiniteSingle()), r.ReadFiniteSingle());
        }
        return new WagonMoveMsg(cars);
    }

    public bool Equals(WagonMoveMsg? o) => o is not null && Cars.SequenceEqual(o.Cars);
    public override int GetHashCode() => Cars.Length == 0 ? 0 : Cars[0].GetHashCode();
}

[Flags]
public enum WagonFlags : byte
{
    None = 0,
    Lit = 1,         // das Feuer der Lok brennt
    CoupledFront = 2,
    CoupledBack = 4,
    Derailed = 8,    // steht nicht auf dem Gleis
}

/// <summary>
/// Server an Spiel: Zustand eines Fahrzeugs, bei jeder Änderung und wenn es in Sicht kommt. <paramref name="Fill"/>: wie voll die Lore ist (0 bis 255),
/// <paramref name="Cargo"/>: wovon am meisten darin liegt. Lok: Hebel, Druck, Vorrat, Wasser und Leistung der Maschine, je 0 bis 255.
/// </summary>
public sealed record WagonStateMsg(int WagonId, WagonFlags Flags, int Rider, byte Fill, ushort Cargo, sbyte Lever, byte Steam, byte Fuel, byte Water, byte Work) : IMessage
{
    public MessageType Type => MessageType.WagonState;

    public void Write(BinaryWriter w)
    {
        w.Write(WagonId); w.Write((byte)Flags); w.Write(Rider); w.Write(Fill); w.Write(Cargo); w.Write(Lever); w.Write(Steam); w.Write(Fuel); w.Write(Water); w.Write(Work);
    }

    public static WagonStateMsg Read(BinaryReader r) => new(r.ReadInt32(), (WagonFlags)r.ReadByte(), r.ReadInt32(), r.ReadByte(), r.ReadUInt16(), r.ReadSByte(),
        r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte());
}

/// <summary>Server an Spiel: Du sitzt jetzt in diesem Fahrzeug; 0 heißt: in keinem mehr.</summary>
public sealed record WagonSeatMsg(int WagonId) : IMessage
{
    public MessageType Type => MessageType.WagonSeat;
    public void Write(BinaryWriter w) => w.Write(WagonId);
    public static WagonSeatMsg Read(BinaryReader r) => new(r.ReadInt32());
}
