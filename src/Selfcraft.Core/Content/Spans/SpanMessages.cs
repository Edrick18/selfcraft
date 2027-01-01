using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Was ein Spieler an Brücken, Seilen und Haken tun kann; die Zahlen stehen im Netzprotokoll.</summary>
public enum SpanAct : byte
{
    /// <summary>Seil, Kette oder Stahlseil hier anbringen (<see cref="SpanActMsg.Pos"/>): an Pfosten, Seilstütze, Winde oder Scharnier.</summary>
    Tie,
    /// <summary>Brett der Hängebrücke legen oder tauschen; mit Umschalt alle fehlenden.</summary>
    LayPlank, FillPlanks,
    /// <summary>Mit der Brechstange: ein Brett heraus, mit Umschalt die ganze Brücke abbauen.</summary>
    PryPlank, TakeBridge,
    /// <summary>Zugbrücke: Bretter an die Klappe, mit der Brechstange die äußerste Reihe ab.</summary>
    ExtendFlap, PryFlap,
    /// <summary>An der Winde drehen; die Taste wird gehalten.</summary>
    Crank,
    /// <summary>Tragseil abnehmen (Umschalt mit leerer Hand an der Stütze).</summary>
    TakeCable,
    /// <summary>Gondel oder Lastkorb an die Strecke hängen.</summary>
    HangCar,
    /// <summary>Fahrzeug rufen oder losschicken, an der Station oder aus der Gondel.</summary>
    SendCar,
    Board, Leave,
    /// <summary>Lastkorb: das Gehaltene hinein, mit leerer Hand heraus. Umschalt mit leerer Hand hängt ein leeres Fahrzeug ab.</summary>
    Load, TakeCar,
    /// <summary>Wurfhaken werfen oder an den Block davor hängen; einholen.</summary>
    Throw, TakeHook,
}

/// <summary>Vom Spieler.</summary>
public sealed record SpanActMsg(SpanAct Act, int Id, BlockPos Pos, int Value, Vec3d Look) : ContentMsg
{
    public const byte Number = 1;
    public override ContentId Pack => ContentId.Spans;
    public override byte Kind => Number;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write((byte)Act);
        w.Write(Id);
        SpanWire.Write(w, Pos);
        w.Write(Value);
        SpanWire.Write(w, Look);
    }

    public static SpanActMsg Read(BinaryReader r) => new((SpanAct)r.ReadByte(), r.ReadInt32(), SpanWire.Pos(r), r.ReadInt32(), SpanWire.Vec(r));
}

/// <summary>Arten der gespannten Dinge, um eines abzumelden.</summary>
public enum SpanSort : byte { Bridge, Flap, Cable, Car, Hook }

/// <summary>An alle: Diese Hängebrücke steht so.</summary>
public sealed record BridgeMsg(Footbridge Bridge) : ContentMsg
{
    public const byte Number = 2;
    public override ContentId Pack => ContentId.Spans;
    public override byte Kind => Number;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(Bridge.Id);
        SpanWire.Write(w, Bridge.A);
        SpanWire.Write(w, Bridge.B);
        w.Write(Bridge.AlongX);
        w.Write(Bridge.Width);
        w.Write(Bridge.Make);
        w.Write(Bridge.Planks); // ihre Zahl ergibt sich aus der Länge
    }

    public static BridgeMsg Read(BinaryReader r)
    {
        int id = r.ReadInt32();
        BlockPos a = SpanWire.Pos(r), b = SpanWire.Pos(r);
        bool alongX = r.ReadBoolean();
        byte width = r.ReadByte(), make = System.Math.Min(r.ReadByte(), (byte)2);
        int length = System.Math.Clamp(alongX ? b.X - a.X : b.Z - a.Z, 0, 64);
        return new(new Footbridge(id, a, b, alongX, width, make, r.ReadBytes(length * 2)));
    }
}

/// <summary>An alle: Diese Klappe einer Zugbrücke, mit Winkel und Tempo.</summary>
public sealed record FlapMsg(int Id, BlockPos Hinge, byte Facing, byte Width, byte[] Planks, (BlockPos Winch, BlockPos Left, BlockPos Right)? Chains, float Angle, float Speed) : ContentMsg
{
    public const byte Number = 3;
    public override ContentId Pack => ContentId.Spans;
    public override byte Kind => Number;

    public static FlapMsg Of(Drawbridge f) => new(f.Id, f.Hinge, (byte)f.Facing, (byte)f.Width, f.Planks, f.Chains, (float)f.Angle, (float)f.Speed);

    public Drawbridge Make() => new(Id, Hinge, Facing & 3, System.Math.Clamp((int)Width, 1, Drawbridge.MostWidth)) { Planks = Planks, Chains = Chains, Angle = Exact(Angle), Speed = Speed };

    private static double Exact(float angle) => angle <= 0 ? 0 : angle >= (float)Drawbridge.Upright ? Drawbridge.Upright : angle;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(Id);
        SpanWire.Write(w, Hinge);
        w.Write(Facing);
        w.Write(Width);
        w.Write((byte)Planks.Length);
        w.Write(Planks);
        w.Write(Chains is not null);
        if (Chains is var (winch, left, right)) { SpanWire.Write(w, winch); SpanWire.Write(w, left); SpanWire.Write(w, right); }
        w.Write(Angle);
        w.Write(Speed);
    }

    public static FlapMsg Read(BinaryReader r) => new(r.ReadInt32(), SpanWire.Pos(r), r.ReadByte(), r.ReadByte(), r.ReadBytes(r.ReadByte()),
        r.ReadBoolean() ? (SpanWire.Pos(r), SpanWire.Pos(r), SpanWire.Pos(r)) : null, r.ReadSingle(), r.ReadSingle());
}

/// <summary>An alle: Dieses Tragseil hängt jetzt.</summary>
public sealed record CableMsg(Cable Cable) : ContentMsg
{
    public const byte Number = 4;
    public override ContentId Pack => ContentId.Spans;
    public override byte Kind => Number;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(Cable.Id);
        Cable.A.Write(w);
        Cable.B.Write(w);
        w.Write(Cable.Make);
    }

    public static CableMsg Read(BinaryReader r) => new(new Cable(r.ReadInt32(), CableEnd.Read(r), CableEnd.Read(r), r.ReadByte()));
}

/// <summary>An alle: Gondel oder Lastkorb mit Ort, Fahrt, Mitfahrern und Ladung.</summary>
public sealed record CarMsg(int Id, CarKind Car, BlockPos Home, float D, float Speed, sbyte Goal, int[] Riders, ItemStack[] Cargo) : ContentMsg
{
    public const byte Number = 5;
    public override ContentId Pack => ContentId.Spans;
    public override byte Kind => Number;

    public static CarMsg Of(CableCar c) => new(c.Id, c.Kind, c.Home, (float)c.D, (float)c.Speed, (sbyte)c.Goal, [.. c.Riders], [.. c.Cargo]);

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(Id);
        w.Write((byte)Car);
        SpanWire.Write(w, Home);
        w.Write(D);
        w.Write(Speed);
        w.Write(Goal);
        foreach (int rider in Riders) w.Write(rider);
        foreach (var stack in Cargo) { w.Write(stack.IsEmpty ? (ushort)0 : stack.Id); w.Write((ushort)stack.Count); } // gezeigt wird nur, was und wie viel
    }

    public static CarMsg Read(BinaryReader r)
    {
        int id = r.ReadInt32();
        var kind = (CarKind)System.Math.Min(r.ReadByte(), (byte)1);
        var home = SpanWire.Pos(r);
        float d = r.ReadSingle(), speed = r.ReadSingle();
        sbyte goal = r.ReadSByte();
        var riders = new int[CableCar.Seats];
        for (int i = 0; i < riders.Length; i++) riders[i] = r.ReadInt32();
        var cargo = new ItemStack[CableCar.Slots];
        for (int i = 0; i < cargo.Length; i++)
        {
            ushort item = r.ReadUInt16(), count = r.ReadUInt16();
            cargo[i] = item == 0 || count == 0 ? ItemStack.Empty : new ItemStack(item, count);
        }
        return new(id, kind, home, d, speed, goal, riders, cargo);
    }
}

/// <summary>An alle: Dieser Wurfhaken hängt.</summary>
public sealed record HookMsg(HookRope Hook) : ContentMsg
{
    public const byte Number = 6;
    public override ContentId Pack => ContentId.Spans;
    public override byte Kind => Number;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(Hook.Id);
        SpanWire.Write(w, Hook.Edge);
        w.Write(Hook.Facing);
        w.Write(Hook.Length);
    }

    public static HookMsg Read(BinaryReader r) => new(new HookRope(r.ReadInt32(), SpanWire.Pos(r), (byte)(r.ReadByte() & 3), System.Math.Min(r.ReadByte(), (byte)HookRope.Rope)));
}

/// <summary>An alle: Das ist weg.</summary>
public sealed record SpanGoneMsg(SpanSort Sort, int Id) : ContentMsg
{
    public const byte Number = 7;
    public override ContentId Pack => ContentId.Spans;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) { w.Write((byte)Sort); w.Write(Id); }
    public static SpanGoneMsg Read(BinaryReader r) => new((SpanSort)r.ReadByte(), r.ReadInt32());
}

/// <summary>An den Bauenden: Hier ist das erste Ende angebunden (null: nichts mehr).</summary>
public sealed record SpanStartMsg(BlockPos? At) : ContentMsg
{
    public const byte Number = 8;
    public override ContentId Pack => ContentId.Spans;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) { w.Write(At is not null); if (At is { } p) SpanWire.Write(w, p); }
    public static SpanStartMsg Read(BinaryReader r) => new(r.ReadBoolean() ? SpanWire.Pos(r) : null);
}

/// <summary>An alle: Ein Wurfhaken fliegt, nach <paramref name="Time"/> Sekunden ist er da; fasst er nicht, holt das Seil ihn zurück.</summary>
public sealed record HookFlightMsg(int Player, Vec3d From, Vec3d Look, float Time, bool Holds) : ContentMsg
{
    public const byte Number = 9;
    public override ContentId Pack => ContentId.Spans;
    public override byte Kind => Number;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(Player);
        SpanWire.Write(w, From);
        SpanWire.Write(w, Look);
        w.Write(Time);
        w.Write(Holds);
    }

    public static HookFlightMsg Read(BinaryReader r) => new(r.ReadInt32(), SpanWire.Vec(r), SpanWire.Vec(r), r.ReadSingle(), r.ReadBoolean());
}

internal static class SpanWire
{
    public static void Write(BinaryWriter w, BlockPos p) { w.Write(p.X); w.Write(p.Y); w.Write(p.Z); }
    public static BlockPos Pos(BinaryReader r) => new(r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
    public static void Write(BinaryWriter w, Vec3d v) { w.Write(v.X); w.Write(v.Y); w.Write(v.Z); }
    public static Vec3d Vec(BinaryReader r) => new(r.ReadDouble(), r.ReadDouble(), r.ReadDouble());
}
