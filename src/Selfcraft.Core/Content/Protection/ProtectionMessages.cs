using Selfcraft.Core.Math;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Content;

/// <summary>Server an Spiel: Beweise, wer du bist (Zufallszahl). Beim Anmelden, wenn der Name schon vergeben ist, sonst gleich nach dem Beitritt.</summary>
public sealed record IdentityAskMsg(byte[] Nonce) : ContentMsg
{
    public const byte Number = 0;
    public override ContentId Pack => ContentId.Protection;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) => ProtectionWire.Write(w, Nonce);
    public static IdentityAskMsg Read(BinaryReader r) => new(ProtectionWire.Bytes(r, 64));
}

/// <summary>Spiel an Server: öffentlicher Schlüssel und Unterschrift über die Zufallszahl und den Namen.</summary>
public sealed record IdentityAnswerMsg(byte[] PublicKey, byte[] Signature) : ContentMsg
{
    public const byte Number = 1;
    public override ContentId Pack => ContentId.Protection;
    public override byte Kind => Number;

    protected override void WriteBody(BinaryWriter w)
    {
        ProtectionWire.Write(w, PublicKey);
        ProtectionWire.Write(w, Signature);
    }

    public static IdentityAnswerMsg Read(BinaryReader r) => new(ProtectionWire.Bytes(r, 160), ProtectionWire.Bytes(r, 100));
}

/// <summary>Spiel an Server: Ist dieser Block verstärkt?</summary>
public sealed record ProtectAskMsg(BlockPos Pos) : ContentMsg
{
    public const byte Number = 2;
    public override ContentId Pack => ContentId.Protection;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) => w.Write(Pos);
    public static ProtectAskMsg Read(BinaryReader r) => new(r.ReadBlockPos());
}

/// <summary>Verstärkung eines Blocks; <paramref name="Strength"/> 0: keine.</summary>
public sealed record ProtectInfoMsg(BlockPos Pos, int Strength, string Owner, string Group, bool Locked) : ContentMsg
{
    public const byte Number = 3;
    public override ContentId Pack => ContentId.Protection;
    public override byte Kind => Number;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(Pos);
        w.Write(Strength);
        w.Write(Owner);
        w.Write(Group);
        w.Write(Locked);
    }

    public static ProtectInfoMsg Read(BinaryReader r) => new(r.ReadBlockPos(), r.ReadInt32(), r.ReadString(), r.ReadString(), r.ReadBoolean());
}

/// <summary>Spiel an Server: die Verstärkung entfernen (linke Taste mit Lot und Winkel).</summary>
public sealed record UnreinforceMsg(BlockPos Pos) : ContentMsg
{
    public const byte Number = 4;
    public override ContentId Pack => ContentId.Protection;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) => w.Write(Pos);
    public static UnreinforceMsg Read(BinaryReader r) => new(r.ReadBlockPos());
}

/// <summary>Server an Spiel: du fliegst hinaus, warum.</summary>
public sealed record KickedMsg(string Reason) : ContentMsg
{
    public const byte Number = 5;
    public override ContentId Pack => ContentId.Protection;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) => w.Write(Reason);
    public static KickedMsg Read(BinaryReader r) => new(r.ReadString());
}

internal static class ProtectionWire
{
    public static void Write(BinaryWriter w, byte[] bytes)
    {
        w.Write((ushort)bytes.Length);
        w.Write(bytes);
    }

    public static byte[] Bytes(BinaryReader r, int max)
    {
        int n = r.ReadUInt16();
        if (n > max) throw new InvalidDataException("Zu lang");
        var bytes = r.ReadBytes(n);
        return bytes.Length == n ? bytes : throw new InvalidDataException("Abgeschnitten");
    }
}
