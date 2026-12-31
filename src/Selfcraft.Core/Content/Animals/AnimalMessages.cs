using Selfcraft.Core.Net;

namespace Selfcraft.Core.Content.Animals;

/// <summary>An alle, die das Tier sehen: Geweih, Wunde, Zutrauen oder Zusammenbruch haben sich geändert (<see cref="BeastMarks"/>).</summary>
public sealed record BeastMarksMsg(int Entity, byte Marks) : ContentMsg
{
    public const byte Number = 0;
    public override ContentId Pack => ContentId.Animals;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) { w.Write(Entity); w.Write(Marks); }
    public static BeastMarksMsg Read(BinaryReader r) => new(r.ReadInt32(), r.ReadByte());
}

/// <summary>An alle, die das Tier sehen: Es wird gestreichelt und genießt es.</summary>
public sealed record BeastPetMsg(int Entity) : ContentMsg
{
    public const byte Number = 1;
    public override ContentId Pack => ContentId.Animals;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) => w.Write(Entity);
    public static BeastPetMsg Read(BinaryReader r) => new(r.ReadInt32());
}

/// <summary>Vom Spieler: das Heilmittel im Feld <paramref name="Slot"/> bei diesem Tier anwenden (die Taste ist lange genug gehalten).</summary>
public sealed record BeastTreatMsg(int Entity, byte Slot) : ContentMsg
{
    public const byte Number = 2;
    public override ContentId Pack => ContentId.Animals;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) { w.Write(Entity); w.Write(Slot); }
    public static BeastTreatMsg Read(BinaryReader r) => new(r.ReadInt32(), r.ReadByte());
}

/// <summary>Server an Spiel: was auf den Stellplätzen eines Boots steht, welche Schilde an der Bordwand hängen und welches Tier an welchem Pfosten steht (0: nichts).</summary>
public sealed record BoatFitMsg(int Boat, ushort[] Items, ushort[] Shields, int[] Tied) : ContentMsg
{
    public const byte Number = 4;
    public override ContentId Pack => ContentId.Animals;
    public override byte Kind => Number;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(Boat);
        w.Write((byte)Items.Length);
        foreach (ushort id in Items) w.Write(id);
        w.Write((byte)Shields.Length);
        foreach (ushort id in Shields) w.Write(id);
        w.Write((byte)Tied.Length);
        foreach (int id in Tied) w.Write(id);
    }

    public static BoatFitMsg Read(BinaryReader r)
    {
        int boat = r.ReadInt32();
        ushort[] items = new ushort[r.ReadByte()];
        for (int i = 0; i < items.Length; i++) items[i] = r.ReadUInt16();
        ushort[] shields = new ushort[r.ReadByte()];
        for (int i = 0; i < shields.Length; i++) shields[i] = r.ReadUInt16();
        int[] tied = new int[r.ReadByte()];
        for (int i = 0; i < tied.Length; i++) tied[i] = r.ReadInt32();
        return new(boat, items, shields, tied);
    }

    public ushort ItemAt(int slot) => slot >= 0 && slot < Items.Length ? Items[slot] : (ushort)0;

    public bool Equals(BoatFitMsg? o) => o is not null && Boat == o.Boat && Items.SequenceEqual(o.Items) && Shields.SequenceEqual(o.Shields) && Tied.SequenceEqual(o.Tied);
    public override int GetHashCode() => Boat;
}

/// <summary>
/// Vom Spieler: Rechtsklick auf einen Stellplatz (<see cref="BoatFittings"/>, Schilde ab <see cref="BoatFittings.ShieldCode"/>); mit Umschalt und leerer Hand nimmt er
/// herunter, was dort steht.
/// </summary>
public sealed record BoatSlotMsg(int Boat, byte Slot, bool Sneak, bool Beside = false) : ContentMsg
{
    public const byte Number = 5;
    public override ContentId Pack => ContentId.Animals;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) { w.Write(Boat); w.Write(Slot); w.Write(Sneak); w.Write(Beside); }
    public static BoatSlotMsg Read(BinaryReader r) => new(r.ReadInt32(), r.ReadByte(), r.ReadBoolean(), r.ReadBoolean());
}
