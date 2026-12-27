using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.Net;

/// <summary>Server: Dein Spielmodus, deine Flugart und dein Tempo (beim Beitreten im Kreativmodus, beim Wechsel und wenn er einen Flugwunsch abweist).</summary>
public sealed record ModeMsg(GameMode Mode, FlyMode Fly, float Speed) : ContentMsg
{
    public override ContentId Pack => ContentId.Modes;
    public override byte Kind => 0;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write((byte)Mode);
        w.Write((byte)Fly);
        w.Write(Speed);
    }
}

/// <summary>Spiel: So will ich fliegen. Gilt nur im Kreativmodus.</summary>
public sealed record FlyMsg(FlyMode Fly, float Speed) : ContentMsg
{
    public override ContentId Pack => ContentId.Modes;
    public override byte Kind => 1;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write((byte)Fly);
        w.Write(Speed);
    }
}

/// <summary>Was man im Kreativinventar tut.</summary>
public enum CreativeAct : byte
{
    Take,  // ein voller Stapel an den Mauszeiger
    One,   // ein Stück an den Mauszeiger
    Stow,  // ein voller Stapel gleich ins Inventar
    Trash, // was am Mauszeiger hängt, ist weg
}

public sealed record CreativeMsg(CreativeAct Act, ushort Item) : ContentMsg
{
    public override ContentId Pack => ContentId.Modes;
    public override byte Kind => 2;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write((byte)Act);
        w.Write(Item);
    }
}

/// <summary>Server: Dieser Spieler schaut nur zu, seine Figur ist nicht zu sehen (oder wieder).</summary>
public sealed record HiddenMsg(int PlayerId, bool Hidden) : ContentMsg
{
    public override ContentId Pack => ContentId.Modes;
    public override byte Kind => 3;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(PlayerId);
        w.Write(Hidden);
    }
}

/// <summary>Server: Hier schlägt ein Blitz ein.</summary>
public sealed record LightningMsg(Vec3d At) : ContentMsg
{
    public override ContentId Pack => ContentId.Modes;
    public override byte Kind => 4;

    protected override void WriteBody(BinaryWriter w)
    {
        w.Write(At.X);
        w.Write(At.Y);
        w.Write(At.Z);
    }
}
