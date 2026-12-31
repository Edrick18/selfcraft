using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Content.Riding;

/// <summary>Rechtsklick auf ein Reittier: Sattelzeug in der Hand anlegen, mit leerer Hand aufsitzen, mit Umschalt das Sattelzeug öffnen.</summary>
public sealed record MountUseMsg(int Entity, bool Sneak) : ContentMsg
{
    public const byte Number = 2;
    public override ContentId Pack => ContentId.Riding;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) { w.Write(Entity); w.Write(Sneak); }
    public static MountUseMsg Read(BinaryReader r) => new(r.ReadInt32(), r.ReadBoolean());
}

/// <summary>Vom Reiter: wo das Tier jetzt ist.</summary>
public sealed record MountMoveMsg(int Entity, Vec3d Position, float Yaw, float Speed, bool OnGround) : ContentMsg
{
    public const byte Number = 3;
    public override ContentId Pack => ContentId.Riding;
    public override byte Kind => Number;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(Entity);
        w.Write(Position.X); w.Write(Position.Y); w.Write(Position.Z);
        w.Write(Yaw);
        w.Write(Speed);
        w.Write(OnGround);
    }

    public static MountMoveMsg? Read(BinaryReader r)
    {
        var m = new MountMoveMsg(r.ReadInt32(), new Vec3d(r.ReadDouble(), r.ReadDouble(), r.ReadDouble()), r.ReadSingle(), r.ReadSingle(), r.ReadBoolean());
        return double.IsFinite(m.Position.X) && double.IsFinite(m.Position.Y) && double.IsFinite(m.Position.Z) && float.IsFinite(m.Yaw) && float.IsFinite(m.Speed) ? m : null;
    }
}

/// <summary>Vom Reiter: absteigen.</summary>
public sealed record MountLeaveMsg() : ContentMsg
{
    public const byte Number = 4;
    public override ContentId Pack => ContentId.Riding;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) { }
}

/// <summary>An alle, die das Tier sehen: was es trägt, wer darauf sitzt, wer hinten mitreitet (0: niemand) welche Satteldecke (0: keine, <see cref="Content.DecoBlankets.Code"/>) und welche Laterne (0: keine), was in den beiden Haltern vorn steckt und welche Bettrolle hinten liegt (0: keine).</summary>
public sealed record MountStateMsg(int Entity, Tack Tack, int Rider, int Passenger, byte Blanket = 0, ushort Lantern = 0, ItemStack Right = default, ItemStack Left = default, ushort Bedroll = 0) : ContentMsg
{
    public const byte Number = 5;
    public override ContentId Pack => ContentId.Riding;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) { w.Write(Entity); w.Write((ushort)Tack); w.Write(Rider); w.Write(Passenger); w.Write(Blanket); w.Write(Lantern); w.Write(Right); w.Write(Left); w.Write(Bedroll); }
    public static MountStateMsg Read(BinaryReader r) => new(r.ReadInt32(), (Tack)r.ReadUInt16(), r.ReadInt32(), r.ReadInt32(), r.ReadByte(), r.ReadUInt16(), r.ReadStack(), r.ReadStack(), r.ReadUInt16());
}

/// <summary>Vom Spieler: die Knochenflöte blasen.</summary>
public sealed record MountCallMsg() : ContentMsg
{
    public const byte Number = 7;
    public override ContentId Pack => ContentId.Riding;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) { }
}

/// <summary>An den Besitzer: wo sein Reittier steht (<paramref name="Has"/> false: Er hat keines).</summary>
public sealed record MountMarkMsg(bool Has, float X, float Z) : ContentMsg
{
    public const byte Number = 8;
    public override ContentId Pack => ContentId.Riding;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) { w.Write(Has); w.Write(X); w.Write(Z); }
    public static MountMarkMsg? Read(BinaryReader r)
    {
        var m = new MountMarkMsg(r.ReadBoolean(), r.ReadSingle(), r.ReadSingle());
        return float.IsFinite(m.X) && float.IsFinite(m.Z) ? m : null;
    }
}

/// <summary>
/// An den Reiter: Er sitzt jetzt auf <paramref name="Entity"/> (0: abgestiegen); <paramref name="Wild"/>: Es geht mit ihm durch,
/// <paramref name="Behind"/>: Er sitzt hinten auf dem Sozius-Sitz und lenkt nicht.
/// </summary>
public sealed record MountSeatMsg(int Entity, bool Wild, bool Behind, Vec3d Position, float Yaw) : ContentMsg
{
    public const byte Number = 6;
    public override ContentId Pack => ContentId.Riding;
    public override byte Kind => Number;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(Entity);
        w.Write(Wild);
        w.Write(Behind);
        w.Write(Position.X); w.Write(Position.Y); w.Write(Position.Z);
        w.Write(Yaw);
    }

    public static MountSeatMsg Read(BinaryReader r) => new(r.ReadInt32(), r.ReadBoolean(), r.ReadBoolean(), new Vec3d(r.ReadDouble(), r.ReadDouble(), r.ReadDouble()), r.ReadSingle());
}
