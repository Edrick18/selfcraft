using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Stand einer Aufzugsplattform: wo sie ist, wie schnell sie fährt und wohin. Das Spiel rechnet die Fahrt selbst weiter (<see cref="Elevators.Step"/>).</summary>
public sealed record ElevatorMsg(int Id, ElevatorDeck Deck, double Y, double V, double Target, double Speed) : ContentMsg
{
    public const byte Number = 0;
    public override ContentId Pack => ContentId.Flora;
    public override byte Kind => Number;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(Id);
        w.Write(Deck.X);
        w.Write(Deck.Z);
        w.Write((byte)(Deck.Facing & 3 | (Deck.Side > 0 ? 4 : 0)));
        w.Write(Y);
        w.Write((float)V);
        w.Write(Target);
        w.Write((float)Speed);
    }

    public static ElevatorMsg Read(BinaryReader r)
    {
        int id = r.ReadInt32(), x = r.ReadInt32(), z = r.ReadInt32();
        byte way = r.ReadByte();
        return new(id, new ElevatorDeck(x, z, way & 3, (way & 4) != 0 ? 1 : -1), r.ReadDouble(), r.ReadSingle(), r.ReadDouble(), r.ReadSingle());
    }
}

/// <summary>Diese Plattform gibt es nicht mehr.</summary>
public sealed record ElevatorGoneMsg(int Id) : ContentMsg
{
    public const byte Number = 1;
    public override ContentId Pack => ContentId.Flora;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) => w.Write(Id);
    public static ElevatorGoneMsg Read(BinaryReader r) => new(r.ReadInt32());
}

/// <summary>Ein Spieler greift an die Plattform: Hebel hinauf oder hinab, oder er nimmt sie ab (Umschalt mit leerer Hand).</summary>
public sealed record ElevatorUseMsg(int Id, ElevatorPart Part, bool Take) : ContentMsg
{
    public const byte Number = 2;
    public override ContentId Pack => ContentId.Flora;
    public override byte Kind => Number;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(Id);
        w.Write((byte)Part);
        w.Write(Take);
    }

    public static ElevatorUseMsg Read(BinaryReader r) => new(r.ReadInt32(), (ElevatorPart)r.ReadByte(), r.ReadBoolean());
}
