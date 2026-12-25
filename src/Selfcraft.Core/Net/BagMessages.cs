namespace Selfcraft.Core.Net;

/// <summary>Welche Taschen ein anderer Spieler in seinen vier Taschenplätzen trägt (0 = keine), damit seine Figur sie zeigt.</summary>
public sealed record PlayerBagsMsg(int PlayerId, ushort[] Bags) : IMessage
{
    public MessageType Type => MessageType.PlayerBags;

    public void Write(BinaryWriter w)
    {
        w.Write(PlayerId);
        for (int i = 0; i < Items.Inventory.BagSlots; i++) w.Write(i < Bags.Length ? Bags[i] : (ushort)0);
    }

    public static PlayerBagsMsg Read(BinaryReader r)
    {
        int id = r.ReadInt32();
        var bags = new ushort[Items.Inventory.BagSlots];
        for (int i = 0; i < bags.Length; i++) bags[i] = r.ReadUInt16();
        return new PlayerBagsMsg(id, bags);
    }
}
