using Selfcraft.Core.Content;

namespace Selfcraft.Core.Net;

/// <summary>
/// Nachricht eines Inhaltspakets. Alle laufen über <see cref="MessageType.Content"/>: ein Byte Paketnummer, ein Byte Unterart, dann die Felder. So braucht ein
/// Paket keine eigene Zahl in <see cref="MessageType"/> und keinen Eintrag in <see cref="Protocol.Read"/>: Es schreibt hier seinen Inhalt und liest ihn in
/// <see cref="ContentPack.ReadMessage"/> wieder.
/// </summary>
public abstract record ContentMsg : IMessage
{
    public MessageType Type => MessageType.Content;

    public abstract ContentId Pack { get; }

    /// <summary>Unterart, je Paket ab 0.</summary>
    public abstract byte Kind { get; }

    public void Write(BinaryWriter w)
    {
        w.Write((byte)Pack);
        w.Write(Kind);
        WriteBody(w);
    }

    protected abstract void WriteBody(BinaryWriter w);
}
