using Selfcraft.Core.Net;

namespace Selfcraft.Core.Content.Animals;

/// <summary>Alles, was man einem Haustier ansieht: Haltung, Zeichen, Halsband, was es im Maul trägt, und sein Name.</summary>
public readonly record struct PetLook(PetPose Pose, PetMarks Marks, byte Collar, ushort Carries, string Name);

/// <summary>Server an Spiel: So sieht dieses Haustier jetzt aus.</summary>
public sealed record PetLookMsg(int Entity, PetLook Look) : ContentMsg
{
    public const byte Number = 6;
    public override ContentId Pack => ContentId.Animals;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(Entity);
        w.Write((byte)Look.Pose);
        w.Write((byte)Look.Marks);
        w.Write(Look.Collar);
        w.Write(Look.Carries);
        w.Write(Look.Name);
    }
    public static PetLookMsg Read(BinaryReader r) => new(r.ReadInt32(), new PetLook((PetPose)r.ReadByte(), (PetMarks)r.ReadByte(), r.ReadByte(), r.ReadUInt16(), r.ReadString()));
}

/// <summary>Server an Spiel: Frag nach dem Namen (das Halsband ist angelegt). Spiel an Server: So soll es heißen.</summary>
public sealed record PetNameMsg(int Entity, string Name) : ContentMsg
{
    public const byte Number = 7;
    public override ContentId Pack => ContentId.Animals;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) { w.Write(Entity); w.Write(Name); }
    public static PetNameMsg Read(BinaryReader r) => new(r.ReadInt32(), r.ReadString());
}

/// <summary>Spiel an Server: in die Hundepfeife blasen; mit <paramref name="Herd"/> sollen die Hunde das Vieh zusammentreiben.</summary>
public sealed record PetWhistleMsg(bool Herd) : ContentMsg
{
    public const byte Number = 8;
    public override ContentId Pack => ContentId.Animals;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) => w.Write(Herd);
    public static PetWhistleMsg Read(BinaryReader r) => new(r.ReadBoolean());
}

/// <summary>Spiel an Server: beim Händler dieses Lagers einen Welpen oder ein Kätzchen kaufen.</summary>
public sealed record PetBuyMsg(int CellX, int CellZ, bool Cat) : ContentMsg
{
    public const byte Number = 9;
    public override ContentId Pack => ContentId.Animals;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) { w.Write(CellX); w.Write(CellZ); w.Write(Cat); }
    public static PetBuyMsg Read(BinaryReader r) => new(r.ReadInt32(), r.ReadInt32(), r.ReadBoolean());
}
