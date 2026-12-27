using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Regeln der Welt (<see cref="WorldRules"/>) in der laufenden Welt: der Befehl /regel, und was sofort geschehen muss, wenn sich eine ändert.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>
    /// /regel nennt, was von der Vorgabe abweicht; /regel hunger, was dort gilt und was geht; /regel hunger × 2 stellt um (nur Admins). Alles
    /// nach dem Namen der Regel ist die Stufe.
    /// </summary>
    private string RuleCommand(bool admin, string[] parts)
    {
        var settings = _info.Settings;
        if (parts.Length < 2)
        {
            var changed = WorldRules.All.Where(r => !r.IsDefault(settings)).Select(r => $"{r.Name} ({r.Key}): {r.Chosen(settings).Text}").ToList();
            return changed.Count == 0 ? "Alle Regeln dieser Welt sind gewöhnlich." : "Anders als gewöhnlich: " + string.Join(" · ", changed);
        }
        if (WorldRules.Find(parts[1]) is not { } rule)
            return $"Die Regel „{parts[1]}“ gibt es nicht. Es gibt: {string.Join(", ", WorldRules.All.Select(r => r.Key))}";
        string choices = string.Join(" · ", rule.Choices.Select(c => c.Text));
        if (parts.Length == 2) return $"{rule.Name}: {rule.Chosen(settings).Text}. {(rule.Live ? "Zur Wahl" : "Steht fest, seit es die Welt gibt. Zur Wahl beim Erschaffen")}: {choices}";
        if (!admin) return "Dazu fehlen dir die Rechte.";
        if (!rule.Live) return $"„{rule.Name}“ steht fest, seit es die Welt gibt.";
        string wish = string.Join(' ', parts[2..]);
        if (rule.Match(wish) is not { } choice) return $"„{wish}“ geht bei „{rule.Name}“ nicht. Zur Wahl: {choices}";
        ChangeRule(rule.Key, choice.Value);
        return $"{rule.Name}: {choice.Text}.";
    }

    /// <summary>Stellt eine Regel um: gilt sofort für alle, steht im Spielstand, und jedes Spiel erfährt es.</summary>
    private void ChangeRule(string key, double value)
    {
        var rule = WorldRules.Find(key)!;
        var before = _info.Settings with { };
        rule.Set(_info.Settings, value);
        ApplyRules(before, _info.Settings);
        _world.Storage.SaveInfo(_info);
        var msg = new WorldRulesMsg(_info.Settings with { }); // eine Kopie: Der Sendefaden schreibt sie später
        foreach (var p in _players.Values) p.Conn.Send(msg);
    }

    /// <summary>Was beim Umstellen mit dem geschehen muss, das schon da ist. Alles andere liest die Regeln laufend.</summary>
    private void ApplyRules(WorldSettings before, WorldSettings now)
    {
        if (before.FireSpread && !now.FireSpread)
            foreach (var p in _blazes.Keys.ToList()) PutOutBlaze(p);
        if (now.SaplingGrowthRate != before.SaplingGrowthRate)
            foreach (var (pos, t) in _blockTimers.Where(t => TreeSeeds.IsSeedling(t.Value.Block) || TreeSeeds.IsSapling(t.Value.Block)).ToList())
                _blockTimers[pos] = t with { Due = GameHours + (t.Due - GameHours) * before.SaplingGrowthRate / now.SaplingGrowthRate };
        if (now.SpawnRadius != before.SpawnRadius)
        {
            _starts.Clear();
            FillStarts();
        }
        ApplyClassRules(before); // Content/Classes
        foreach (var s in _players.Values)
        {
            if (s.Dead)
            {
                if (now.PlayerLives != before.PlayerLives) SendDeath(s);
                continue;
            }
            s.Vitals.Health = System.Math.Min(s.Vitals.Health, s.Vitals.MaxHealth);
            s.Vitals.Air = System.Math.Min(s.Vitals.Air, s.Vitals.MaxAir);
            SendStats(s);
        }
    }

    /// <summary>Für Tests und den Probelauf: eine Regel umstellen wie mit /regel, auf jede Zahl.</summary>
    public void ChangeRuleForTest(string key, double value) => RunOnTick(() => ChangeRule(key, value));
}
