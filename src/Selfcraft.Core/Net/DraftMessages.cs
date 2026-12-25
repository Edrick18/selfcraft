using Selfcraft.Core.World;

namespace Selfcraft.Core.Net;

/// <summary>Server an Spiel: Ein Tier trägt ein Halfter (oder nicht mehr), <paramref name="LedBy"/> führt es (0: niemand), und das ist seine Arbeit.</summary>
public sealed record HarnessMsg(int EntityId, bool On, int LedBy, DraftWork Work) : IMessage
{
    public MessageType Type => MessageType.Harness;
    public void Write(BinaryWriter w) { w.Write(EntityId); w.Write(On); w.Write(LedBy); w.Write((byte)Work); }
    public static HarnessMsg Read(BinaryReader r) => new(r.ReadInt32(), r.ReadBoolean(), r.ReadInt32(), (DraftWork)r.ReadByte());
}
