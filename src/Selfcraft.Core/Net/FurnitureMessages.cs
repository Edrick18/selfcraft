using Selfcraft.Core.Math;

namespace Selfcraft.Core.Net;

/// <summary>
/// Sitzen auf Möbeln. Server an Spiel: Dieser Spieler (auch man selbst) sitzt jetzt auf dem Möbel an <paramref name="Seat"/> und schaut nach
/// <paramref name="Facing"/> (0–3), oder er sitzt nicht mehr. Spiel an Server: Ich will aufstehen, am liebsten in Richtung <paramref name="Facing"/>
/// (<see cref="Anywhere"/>: egal); hingesetzt wird mit einem Rechtsklick auf das Möbel (<see cref="UseBlockMsg"/>). Ohne Möbel, auf dem Boden: In beide
/// Richtungen <paramref name="Sitting"/> mit <see cref="Anywhere"/>.
/// </summary>
public sealed record SitMsg(int PlayerId, bool Sitting, BlockPos Seat, byte Facing) : IMessage
{
    public const byte Anywhere = 4;

    public MessageType Type => MessageType.Sit;
    public void Write(BinaryWriter w) { w.Write(PlayerId); w.Write(Sitting); w.Write(Seat); w.Write(Facing); }
    public static SitMsg Read(BinaryReader r) => new(r.ReadInt32(), r.ReadBoolean(), r.ReadBlockPos(), System.Math.Min(r.ReadByte(), Anywhere));
}
