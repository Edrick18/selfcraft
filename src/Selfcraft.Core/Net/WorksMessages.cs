using Selfcraft.Core.Math;

namespace Selfcraft.Core.Net;

/// <summary>
/// Server an alle: wie schnell ein Schöpfrad oder Pochwerk gerade arbeitet, in Tausendsteln der vollen Leistung (0 ohne Kraft oder wenn es weg ist).
/// Welche Maschine an der Welle gerade ruht, weiß nur der Server; darum rechnet das Spiel es nicht selbst aus.
/// </summary>
public sealed record WorksRateMsg(BlockPos Pos, ushort Rate) : IMessage
{
    public MessageType Type => MessageType.WorksRate;
    public void Write(BinaryWriter w) { w.Write(Pos); w.Write(Rate); }
    public static WorksRateMsg Read(BinaryReader r) => new(r.ReadBlockPos(), r.ReadUInt16());
}
