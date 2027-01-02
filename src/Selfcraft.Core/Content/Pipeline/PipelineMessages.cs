using Selfcraft.Core.Math;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Content;

/// <summary>Was sich am Fenster eines Ein- oder Auslasses und einer Station einstellen lässt. Steht in Nachrichten: nur hinten anfügen.</summary>
public enum PipeSetting : byte
{
    /// <summary>Flüssigkeit eine weiter (+1) oder zurück (−1); hängt ein volles Gefäß am Mauszeiger, dessen Inhalt.</summary>
    Liquid,

    /// <summary>So viele Liter mehr oder weniger.</summary>
    Liters,

    /// <summary>Ziel der Sendestation: der nächste oder vorige Name.</summary>
    Target,

    /// <summary>Name der Empfangsstation.</summary>
    Name,
}

/// <summary>Vom Spieler: eine Einstellung am offenen Fenster. Der Server rechnet die Wahl selbst nach.</summary>
public sealed record PipeSettingMsg(PipeSetting What, int Value, string Text = "") : ContentMsg
{
    public const byte Number = 0;
    public override ContentId Pack => ContentId.Pipeline;
    public override byte Kind => Number;
    protected override void WriteBody(BinaryWriter w) { w.Write((byte)What); w.Write(Value); w.Write(Text); }
    public static PipeSettingMsg Read(BinaryReader r) => new((PipeSetting)r.ReadByte(), r.ReadInt32(), r.ReadString());
}

/// <summary>Eine Büchse auf ihrem Weg: <paramref name="Way"/> sind die Seiten (<see cref="World.PowerNet.Dirs"/>), <paramref name="Done"/> und <paramref name="Speed"/> in Blöcken (je Sekunde).</summary>
public sealed record CapsuleRun(int Id, BlockPos Start, byte[] Way, double Done, double Speed);

/// <summary>Büchsen fliegen ab oder nehmen einen neuen Weg.</summary>
public sealed record CapsulesMsg(CapsuleRun[] Runs) : ContentMsg
{
    public const byte Number = 1;
    public override ContentId Pack => ContentId.Pipeline;
    public override byte Kind => Number;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write((ushort)Runs.Length);
        foreach (var c in Runs)
        {
            w.Write(c.Id);
            w.Write(c.Start);
            w.Write((ushort)c.Way.Length);
            w.Write(c.Way);
            w.Write((float)c.Done);
            w.Write((float)c.Speed);
        }
    }

    public static CapsulesMsg Read(BinaryReader r)
    {
        var runs = new CapsuleRun[r.ReadUInt16()];
        for (int i = 0; i < runs.Length; i++) runs[i] = new CapsuleRun(r.ReadInt32(), r.ReadBlockPos(), r.ReadBytes(r.ReadUInt16()), r.ReadSingle(), r.ReadSingle());
        return new CapsulesMsg(runs);
    }
}

/// <summary>Wie weit Büchsen sind und wie schnell sie fliegen: wenn sich der Druck ändert oder eine steht, und alle zehn Sekunden zum Abgleich.</summary>
public sealed record CapsulePaceMsg((int Id, float Done, float Speed)[] Runs) : ContentMsg
{
    public const byte Number = 2;
    public override ContentId Pack => ContentId.Pipeline;
    public override byte Kind => Number;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write((ushort)Runs.Length);
        foreach (var (id, done, speed) in Runs) { w.Write(id); w.Write(done); w.Write(speed); }
    }

    public static CapsulePaceMsg Read(BinaryReader r)
    {
        var runs = new (int, float, float)[r.ReadUInt16()];
        for (int i = 0; i < runs.Length; i++) runs[i] = (r.ReadInt32(), r.ReadSingle(), r.ReadSingle());
        return new CapsulePaceMsg(runs);
    }
}

/// <summary>Diese Büchsen sind angekommen oder herausgefallen.</summary>
public sealed record CapsulesGoneMsg(int[] Ids) : ContentMsg
{
    public const byte Number = 3;
    public override ContentId Pack => ContentId.Pipeline;
    public override byte Kind => Number;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write((ushort)Ids.Length);
        foreach (int id in Ids) w.Write(id);
    }

    public static CapsulesGoneMsg Read(BinaryReader r)
    {
        var ids = new int[r.ReadUInt16()];
        for (int i = 0; i < ids.Length; i++) ids[i] = r.ReadInt32();
        return new CapsulesGoneMsg(ids);
    }
}
