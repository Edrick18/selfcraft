using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Content.Wool;

/// <summary>Vom Spieler: Er fängt an, mit Handkarden oder Handspindel zu arbeiten, oder hat die Taste lange genug gehalten.</summary>
public sealed record WoolHandMsg(bool Finish) : ContentMsg
{
    public const byte Number = 0;
    public override ContentId Pack => ContentId.Wool;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) => w.Write(Finish);
    public static WoolHandMsg Read(BinaryReader r) => new(r.ReadBoolean());
}

/// <summary>An alle: Auf dem Bett mit diesem Fußteil liegt eine Wolldecke in dieser Farbe (<see cref="ItemStack.Hue"/>), oder es liegt keine mehr da.</summary>
public sealed record BedBlanketMsg(BlockPos Bed, bool Lies, byte Hue) : ContentMsg
{
    public const byte Number = 1;
    public override ContentId Pack => ContentId.Wool;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) { w.Write(Bed); w.Write(Lies); w.Write(Hue); }
    public static BedBlanketMsg Read(BinaryReader r) => new(r.ReadBlockPos(), r.ReadBoolean(), r.ReadByte());
}
