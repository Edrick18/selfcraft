using Selfcraft.Core.Math;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Content;

/// <summary>Vom Server: der Stand eines Bretts, Kegelstands, einer Tafel oder Zielscheibe; leer: nichts mehr da.</summary>
public sealed record GameDataMsg(BlockPos Pos, byte[] Data) : ContentMsg
{
    public const byte Number = 0;
    public override ContentId Pack => ContentId.Games;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) { w.Write(Pos); w.Write((ushort)Data.Length); w.Write(Data); }
    public static GameDataMsg Read(BinaryReader r) => new(r.ReadBlockPos(), r.ReadBytes(r.ReadUInt16()));
}

/// <summary>Was ein Spieler am Brett tut.</summary>
public enum TableAct : byte { Move, Roll, New, Resign, Draw, Undo, Leave }

/// <summary>Vom Spieler: ein Zug, ein Wurf oder ein Knopf am Brett. Was davon gilt, entscheidet der Server.</summary>
public sealed record TableActMsg(BlockPos Pos, TableAct Act, GameMove Move = default) : ContentMsg
{
    public const byte Number = 1;
    public override ContentId Pack => ContentId.Games;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) { w.Write(Pos); w.Write((byte)Act); w.Write(Move.From); w.Write(Move.To); w.Write(Move.Extra); }
    public static TableActMsg Read(BinaryReader r) => new(r.ReadBlockPos(), (TableAct)r.ReadByte(), new GameMove(r.ReadByte(), r.ReadByte(), r.ReadByte()));
}

/// <summary>Vom Spieler: Er lässt die Kegelkugel los, mit dieser Kraft (0 bis 1) und Blickrichtung.</summary>
public sealed record BowlMsg(float Power, float Yaw) : ContentMsg
{
    public const byte Number = 2;
    public override ContentId Pack => ContentId.Games;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) { w.Write(Power); w.Write(Yaw); }
    public static BowlMsg Read(BinaryReader r) => new(r.ReadSingle(), r.ReadSingle());
}

/// <summary>Vom Server: Auf diesen Kegelstand rollt eine Kugel. Was geschieht, rechnet jedes Spiel selbst (<see cref="PinFall"/>).</summary>
public sealed record BowlThrowMsg(BlockPos Deck, byte Facing, int Player, double Side, double Distance, double Sideways, double Forward) : ContentMsg
{
    public const byte Number = 3;
    public override ContentId Pack => ContentId.Games;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) { w.Write(Deck); w.Write(Facing); w.Write(Player); w.Write(Side); w.Write(Distance); w.Write(Sideways); w.Write(Forward); }
    public static BowlThrowMsg Read(BinaryReader r) => new(r.ReadBlockPos(), r.ReadByte(), r.ReadInt32(), r.ReadDouble(), r.ReadDouble(), r.ReadDouble(), r.ReadDouble());
}

/// <summary>Was ein Spieler an der Tafel ändert.</summary>
public enum ScoreAct : byte { New, Rounds, Mode }

/// <summary>Vom Spieler: ein Knopf im Fenster der Tafel.</summary>
public sealed record ScoreActMsg(BlockPos Pos, ScoreAct Act) : ContentMsg
{
    public const byte Number = 4;
    public override ContentId Pack => ContentId.Games;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) { w.Write(Pos); w.Write((byte)Act); }
    public static ScoreActMsg Read(BinaryReader r) => new(r.ReadBlockPos(), (ScoreAct)r.ReadByte());
}
