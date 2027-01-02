using Selfcraft.Core.Math;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Content;

/// <summary>Was ein Spieler am Ballon tun kann; die Zahlen stehen im Netzprotokoll.</summary>
public enum BalloonAct : byte
{
    /// <summary>Den Korb aus der Hand aufstellen (<see cref="BalloonActMsg.At"/>).</summary>
    Place,
    /// <summary>Das Gehaltene anbringen: Brenner, Hülle, Sandsack, Anker, Brennstoff, Farbe (<see cref="BalloonActMsg.Value"/> 1: Zierfarbe).</summary>
    Fit,
    /// <summary>Mit leerer Hand das zuletzt Angebrachte abnehmen, am Ende den Korb selbst.</summary>
    Take,
    Board, Leave,
    /// <summary>Woran er gerade zieht: Bit 0 Brenner, Bit 1 Ventil.</summary>
    Pull,
    DropBag,
    /// <summary>Den Anker werfen oder einholen.</summary>
    Moor,
    /// <summary>Das nächste Muster der Hülle.</summary>
    Pattern,
}

/// <summary>Vom Spieler.</summary>
public sealed record BalloonActMsg(BalloonAct Act, int Id, Vec3d At, int Value) : ContentMsg
{
    public const byte Number = 1;
    public override ContentId Pack => ContentId.Travel;
    public override byte Kind => Number;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write((byte)Act);
        w.Write(Id);
        SpanWire.Write(w, At);
        w.Write(Value);
    }

    public static BalloonActMsg Read(BinaryReader r) => new((BalloonAct)r.ReadByte(), r.ReadInt32(), SpanWire.Vec(r), r.ReadInt32());
}

/// <summary>An alle: So steht dieser Ballon. In Fahrt viermal je Sekunde, sonst nur bei Änderungen.</summary>
public sealed record BalloonMsg(int Id, Vec3d At, Vec3d Velocity, float Yaw, byte Parts, byte Bags, byte Base, byte Trim, byte Pattern, float Fill, float Heat, float Fuel, Vec3d? Moored, int[] Riders) : ContentMsg
{
    public const byte Number = 2;
    public override ContentId Pack => ContentId.Travel;
    public override byte Kind => Number;

    /// <summary>Bits von <see cref="Parts"/>; die Bits 2 und 3 sind der Stoff.</summary>
    private const byte HasBurner = 1, HasAnchor = 2, IsBurning = 16, IsVented = 32, IsGrounded = 64, IsAfloat = 128;

    public static BalloonMsg Of(Balloon b) => new(b.Id, b.Position, b.Velocity, (float)b.Yaw,
        (byte)((b.Burner ? HasBurner : 0) | (b.Anchor ? HasAnchor : 0) | b.Cloth << 2 | (b.Burning ? IsBurning : 0) | (b.Vented ? IsVented : 0) | (b.Grounded ? IsGrounded : 0) | (b.Afloat ? IsAfloat : 0)),
        b.Bags, b.Base, b.Trim, (byte)b.Pattern, (float)b.Fill, (float)b.Heat, (float)b.Fuel, b.Moored, (int[])b.Riders.Clone());

    /// <summary>Alles außer der Lage in <paramref name="b"/> übernehmen.</summary>
    public void Into(Balloon b)
    {
        (b.Velocity, b.Yaw) = (Velocity, Yaw);
        (b.Burner, b.Anchor, b.Cloth) = ((Parts & HasBurner) != 0, (Parts & HasAnchor) != 0, (byte)System.Math.Min(Parts >> 2 & 3, 2));
        (b.Burning, b.Vented, b.Grounded, b.Afloat) = ((Parts & IsBurning) != 0, (Parts & IsVented) != 0, (Parts & IsGrounded) != 0, (Parts & IsAfloat) != 0);
        (b.Bags, b.Base, b.Trim, b.Pattern) = (System.Math.Min(Bags, (byte)Balloon.MostBags), Base, Trim, (EnvelopePattern)(Pattern % Balloon.Patterns));
        (b.Fill, b.Heat, b.Fuel, b.Moored) = (System.Math.Clamp(Fill, 0, 1), Heat, Fuel, Moored);
        b.Riders = Riders;
    }

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(Id);
        SpanWire.Write(w, At);
        w.Write((float)Velocity.X); w.Write((float)Velocity.Y); w.Write((float)Velocity.Z);
        w.Write(Yaw);
        w.Write(Parts); w.Write(Bags); w.Write(Base); w.Write(Trim); w.Write(Pattern);
        w.Write(Fill); w.Write(Heat); w.Write(Fuel);
        w.Write(Moored is not null);
        if (Moored is { } m) SpanWire.Write(w, m);
        foreach (int r in Riders) w.Write(r);
    }

    public static BalloonMsg Read(BinaryReader r) => new(r.ReadInt32(), SpanWire.Vec(r), new Vec3d(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()), r.ReadSingle(),
        r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadBoolean() ? SpanWire.Vec(r) : null,
        [r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32()]);
}

/// <summary>An alle: Diesen Ballon gibt es nicht mehr.</summary>
public sealed record BalloonGoneMsg(int Id) : ContentMsg
{
    public const byte Number = 3;
    public override ContentId Pack => ContentId.Travel;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) => w.Write(Id);
    public static BalloonGoneMsg Read(BinaryReader r) => new(r.ReadInt32());
}

/// <summary>Vom Spieler: Steigfelle auf die Ski an den Füßen ziehen oder abnehmen.</summary>
public sealed record SkinsMsg : ContentMsg
{
    public const byte Number = 4;
    public override ContentId Pack => ContentId.Travel;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) { }
}

/// <summary>Ein Sturz auf Ski oder Kufen. Vom Spieler: mit diesem Tempo irgendwo dagegen gefahren. An die anderen: Dieser Spieler liegt (<see cref="Player"/>).</summary>
public sealed record SpillMsg(int Player, float Speed) : ContentMsg
{
    public const byte Number = 5;
    public override ContentId Pack => ContentId.Travel;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) { w.Write(Player); w.Write(Speed); }
    public static SpillMsg Read(BinaryReader r) => new(r.ReadInt32(), r.ReadSingle());
}
