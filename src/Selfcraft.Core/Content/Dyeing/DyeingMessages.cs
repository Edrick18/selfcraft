using Selfcraft.Core.Math;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Content;

/// <summary>Vom Spiel: Ich wasche mich mit der Seife in der Hand, an diesem Becken oder Wasser (sonst dort, wo ich stehe).</summary>
public sealed record SoapMsg(BlockPos At) : ContentMsg
{
    public const byte Number = 0;
    public override ContentId Pack => ContentId.Dyeing;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) => w.Write(At);
    public static SoapMsg Read(BinaryReader r) => new(r.ReadBlockPos());
}
