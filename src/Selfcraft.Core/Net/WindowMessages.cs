using Selfcraft.Core.Math;

namespace Selfcraft.Core.Net;

/// <summary>
/// Tasten eines <see cref="ClickSlotMsg"/>. 0 bis 2 sind Links-, Rechts- und Umschalt-Klick; dahinter Mausrad, Wegwerfen und Zahlentasten.
/// </summary>
public static class SlotButton
{
    public const int Take = 0, Half = 1, Quick = 2;

    /// <summary>Rad nach oben: ein Stück weg von diesem Feld (ins andere Inventar oder an den Mauszeiger); nach unten: eins hierher.</summary>
    public const int WheelOut = 3, WheelIn = 4;

    /// <summary>Q über einem Feld: ein Stück oder (Strg) alles wegwerfen.</summary>
    public const int DropOne = 5, DropAll = 6;

    /// <summary>Taste X über einem Feld: mit der Nebenhand tauschen.</summary>
    public const int SwapOffhand = 7;

    /// <summary>Doppelklick: alles Gleiche auf den Mauszeiger sammeln; Umschalt und Doppelklick: alles Gleiche dieser Seite auf die andere.</summary>
    public const int Collect = 8, MoveAll = 9;

    /// <summary>Zahlentaste über einem Feld: mit diesem Feld der Schnellleiste tauschen (10 bis 19).</summary>
    public const int Number = 10;
}

/// <summary>
/// Mit offenem Fenster ein weiteres daneben öffnen: den Block, auf den der Mauszeiger zeigt, oder ein Fahrzeug (<paramref name="Entity"/>, sonst −1).
/// Ist er schon offen, schließt sich sein Fenster.
/// </summary>
public sealed record OpenBesideMsg(BlockPos Pos, int Entity = -1) : IMessage
{
    public MessageType Type => MessageType.OpenBeside;
    public void Write(BinaryWriter w) { w.Write(Pos); w.Write(Entity); }
    public static OpenBesideMsg Read(BinaryReader r) => new(r.ReadBlockPos(), r.ReadInt32());
}

/// <summary>Ein Nebenfenster schließen (0 bis <see cref="SideWindows.Max"/> − 1).</summary>
public sealed record CloseSideMsg(byte Window) : IMessage
{
    public MessageType Type => MessageType.CloseSide;
    public void Write(BinaryWriter w) => w.Write(Window);
    public static CloseSideMsg Read(BinaryReader r) => new(r.ReadByte());
}

/// <summary>Inhalt eines Nebenfensters; <see cref="ContainerMsg.Closed"/> schließt es.</summary>
public sealed record SideWindowMsg(byte Window, ContainerMsg State) : IMessage
{
    public MessageType Type => MessageType.SideWindow;
    public void Write(BinaryWriter w) { w.Write(Window); State.Write(w); }
    public static SideWindowMsg Read(BinaryReader r) => new(r.ReadByte(), ContainerMsg.Read(r));
}

/// <summary>
/// Nebenfenster: Neben dem Hauptfenster (Gepäck, Station oder der zuerst geöffnete Behälter) dürfen so viele einfache Behälter zugleich offen sein. Ihre
/// Felder sind eigene Bereiche hinter <see cref="SlotArea.Side0"/>, darum meint ein Klick immer das Fenster, in dem er geschah.
/// </summary>
public static class SideWindows
{
    public const int Max = 4;

    public static SlotArea Area(int window) => (SlotArea)((int)SlotArea.Side0 + window);

    /// <summary>Welches Nebenfenster dieser Bereich ist, sonst −1.</summary>
    public static int Of(SlotArea area) => (int)area - (int)SlotArea.Side0 is >= 0 and < Max and var window ? window : -1;
}
