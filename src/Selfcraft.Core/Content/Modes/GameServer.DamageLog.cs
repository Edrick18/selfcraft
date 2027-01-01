using Selfcraft.Core.Net;

namespace Selfcraft.Core.Server;

// Schadensprotokoll wie der Reiter „Damage log“ in Vintage Story: Jeder erfährt, was ihn getroffen hat und was er getroffen hat, mit dem, was nach Rüstung
// und Schild davon ankam. Der Server meldet nur; gezeigt wird es im eigenen Reiter des Chats (game/ui/Hud.Damage.cs).
public sealed partial class GameServer
{
    /// <summary>Ein Angriff, bevor Rüstung und Schild ihn abfangen: wie stark, von wem.</summary>
    private readonly record struct Blow(float Raw, string Who, PlayerSession? Rival);

    /// <summary>Weniger steht nicht im Protokoll: Hunger und Kälte kämen sonst in jedem Takt.</summary>
    private const float LogFrom = 0.005f;

    private void LogDamage(PlayerSession s, List<(float Amount, DamageCause Cause)> damage, Blow blow)
    {
        foreach (var (amount, cause) in damage)
        {
            if (amount < LogFrom) continue;
            float stopped = damage.Count == 1 && blow.Raw > amount + LogFrom ? blow.Raw - amount : 0;
            bool killed = s.Vitals.IsDead && cause == damage[^1].Cause;
            SendContent(s.Id, new DamageLogMsg(true, amount, stopped, cause, blow.Who ?? "", blow.Rival is not null, killed));
            if (blow.Rival is { } by && by != s) SendContent(by.Id, new DamageLogMsg(false, amount, stopped, cause, s.Name, true, killed));
        }
    }

    /// <summary>Schild oder Rüstung haben alles abgefangen.</summary>
    private void LogStopped(PlayerSession s, DamageCause cause, Blow blow)
    {
        if (blow.Raw < LogFrom) return;
        SendContent(s.Id, new DamageLogMsg(true, 0, blow.Raw, cause, blow.Who, blow.Rival is not null, false));
        if (blow.Rival is { } by && by != s) SendContent(by.Id, new DamageLogMsg(false, 0, blow.Raw, cause, s.Name, true, false));
    }

    /// <summary>Ein Tier, Monster, Fisch oder die Strohpuppe wurde von <paramref name="by"/> getroffen; mehr als das Leben, das da war, zählt nicht.</summary>
    private void LogStruck(PlayerSession? by, string who, float damage, float health)
    {
        float amount = System.Math.Min(damage, health);
        if (by is null || amount < LogFrom) return;
        SendContent(by.Id, new DamageLogMsg(false, amount, 0, DamageCause.Creature, who, false, damage >= health));
    }
}
