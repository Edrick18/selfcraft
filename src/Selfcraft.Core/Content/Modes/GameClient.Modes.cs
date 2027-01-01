using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Client;

// Der Spielmodus in der Welt des Spiels (Paket Modes): was der Server sagt, und was das Spiel darum bittet.
public sealed partial class GameClient
{
    public GameMode Mode { get; private set; } = GameMode.Survival;

    public bool Creative => Mode == GameMode.Creative;

    public bool Spectator => Mode == GameMode.Spectator;

    /// <summary>Flugart; im Überleben immer aus.</summary>
    public FlyMode Fly { get; private set; }

    /// <summary>Tempo beim Fliegen und Gehen im Kreativ- und Zuschauermodus (F1 und F2).</summary>
    public float FlySpeed { get; private set; } = 1;

    internal void ApplyModes(ContentMsg msg)
    {
        if (msg is ModeMsg m) (Mode, Fly, FlySpeed) = (m.Mode, m.Mode == GameMode.Survival ? FlyMode.Off : m.Fly, m.Speed);
        else ApplyBuild(msg); // Build/GameClient.Build.cs
    }

    /// <summary>So will man fliegen; nur kreativ und beim Zuschauen, der Server merkt es sich.</summary>
    public void SetFly(FlyMode fly, float speed)
    {
        if (Mode == GameMode.Survival) return;
        if (Spectator && fly == FlyMode.Off) fly = FlyMode.Fly; // ein Zuschauer fällt nie
        (Fly, FlySpeed) = (fly, Flying.Clamp(speed));
        SendContent(new FlyMsg(Fly, FlySpeed));
    }

    /// <summary>Ein Griff ins Kreativinventar.</summary>
    public void CreativeClick(CreativeAct act, ushort item = 0) => SendContent(new CreativeMsg(act, item));
}
