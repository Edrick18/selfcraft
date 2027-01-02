using Selfcraft.Core.Math;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Content;

/// <summary>Vom Spieler: Auf dieser Töpferscheibe soll aus dem Ton in der Hand diese Form werden (<see cref="PotteryWheel.Forms"/>).</summary>
public sealed record WheelFormMsg(BlockPos Pos, byte Form) : ContentMsg
{
    public const byte Number = 0;
    public override ContentId Pack => ContentId.Kiln;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) { w.Write(Pos); w.Write(Form); }
    public static WheelFormMsg Read(BinaryReader r) => new(r.ReadBlockPos(), r.ReadByte());
}

/// <summary>Vom Spieler: Er beginnt mit der Glasmacherpfeife einen Handgriff oder hat die Taste lange genug gehalten, an diesem Block oder frei in der Luft.</summary>
public sealed record GlassHandMsg(bool Finish, BlockPos? At) : ContentMsg
{
    public const byte Number = 1;
    public override ContentId Pack => ContentId.Kiln;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) { w.Write(Finish); w.Write(At is not null); if (At is { } p) w.Write(p); }
    public static GlassHandMsg Read(BinaryReader r) => new(r.ReadBoolean(), r.ReadBoolean() ? r.ReadBlockPos() : null);
}

/// <summary>Vom Spieler: Dieses Stück soll mit der leeren Pfeife in der Hand entstehen (<see cref="BlownForm"/>).</summary>
public sealed record PipeFormMsg(byte Form) : ContentMsg
{
    public const byte Number = 2;
    public override ContentId Pack => ContentId.Kiln;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) => w.Write(Form);
    public static PipeFormMsg Read(BinaryReader r) => new(r.ReadByte());
}
