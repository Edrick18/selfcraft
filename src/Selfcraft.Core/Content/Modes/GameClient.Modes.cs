using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Client;

// Der Spielmodus in der Welt des Spiels (Paket Modes): was der Server sagt, und was das Spiel darum bittet.
public sealed partial class GameClient
{
    public GameMode Mode { get; private set; } = GameMode.Survival;

    public bool Creative => Mode == GameMode.Creative;

    /// <summary>Flugart; außerhalb des Kreativmodus immer aus.</summary>
    public FlyMode Fly { get; private set; }

    /// <summary>Tempo beim Fliegen und Gehen im Kreativmodus (F1 und F2).</summary>
    public float FlySpeed { get; private set; } = 1;

    internal void ApplyModes(ContentMsg msg)
    {
        if (msg is ModeMsg m) (Mode, Fly, FlySpeed) = (m.Mode, m.Mode == GameMode.Creative ? m.Fly : FlyMode.Off, m.Speed);
    }

    /// <summary>So will man fliegen; nur im Kreativmodus, der Server merkt es sich.</summary>
    public void SetFly(FlyMode fly, float speed)
    {
        if (!Creative) return;
        (Fly, FlySpeed) = (fly, Flying.Clamp(speed));
        SendContent(new FlyMsg(Fly, FlySpeed));
    }

    /// <summary>Ein Griff ins Kreativinventar.</summary>
    public void CreativeClick(CreativeAct act, ushort item = 0) => SendContent(new CreativeMsg(act, item));
}
