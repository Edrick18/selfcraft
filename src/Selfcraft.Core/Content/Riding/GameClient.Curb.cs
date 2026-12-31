using Selfcraft.Core.Content.Riding;

namespace Selfcraft.Core.Client;

public sealed partial class GameClient
{
    /// <summary>Das eigene Tier trägt die Kandare: Dann läuft es weiter, wenn man die Taste loslässt.</summary>
    public CurbRein Curb { get; } = new();

    private MountInput Reined(MountInput keys)
    {
        if (MountStates.TryGetValue(MountId, out var seen) && (seen.Tack & Tack.Curb) != 0) return Curb.Steer(keys);
        Curb.Drop();
        return keys;
    }
}
