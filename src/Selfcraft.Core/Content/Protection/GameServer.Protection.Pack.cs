using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Content;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.Server;

// Paket Protection: Kommen, Gehen und der Stand zur Welt.
public sealed partial class GameServer
{
    internal void ProtectionJoined(int player)
    {
        if (PlayerById(player) is { } s) AskIdentity(s);
    }

    internal void ProtectionLeft(int player)
    {
        _identityAsked.Remove(player);
        _playerKeys.Remove(player);
        _deniedAt.Remove(player);
    }

    internal JsonNode? SaveProtection()
    {
        _protection.Bans.RemoveAll(b => !b.Active(DateTime.UtcNow));
        return _protection.Save();
    }

    internal void LoadProtection(JsonElement data) => _protection = ProtectionData.Load(data);

    // ---------------- Für Tests ----------------

    /// <summary>Für Tests: wie stark der Block verstärkt ist; 0: gar nicht.</summary>
    public int StrengthForTest(BlockPos pos)
    {
        int strength = 0;
        RunOnTick(() => strength = ReinforcedAt(pos, out _, out var r) ? r.Strength : 0);
        return strength;
    }

    /// <summary>Für Tests: den Block verstärken, als hätte <paramref name="owner"/> es getan.</summary>
    public void ReinforceForTest(BlockPos pos, string owner, int strength) =>
        RunOnTick(() => _protection.Reinforced[AnchorOf(pos)] = new Reinforcement { Owner = Low(owner), OwnerName = owner, Strength = strength });

    /// <summary>Für Tests: Hat der Server zum Namen einen Schlüssel?</summary>
    public bool NameBoundForTest(string name)
    {
        bool bound = false;
        RunOnTick(() => bound = _protection.Keys.ContainsKey(Low(name)));
        return bound;
    }

    /// <summary>Für Tests: wem das Land an dieser Stelle gehört, sonst null.</summary>
    public string? ClaimOwnerForTest(BlockPos pos)
    {
        string? owner = null;
        RunOnTick(() => owner = _protection.Claims.FirstOrDefault(c => c.Contains(pos))?.OwnerName);
        return owner;
    }
}
