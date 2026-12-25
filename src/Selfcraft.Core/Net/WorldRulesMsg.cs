using Selfcraft.Core.Server;

namespace Selfcraft.Core.Net;

/// <summary>
/// Alle Regeln der Welt (<see cref="WorldRules.All"/>). Kommt an jeden, wenn ein Admin eine ändert; beim Beitreten stehen sie in
/// <see cref="WelcomeMsg"/>.
/// </summary>
public sealed record WorldRulesMsg(WorldSettings Rules) : IMessage
{
    public MessageType Type => MessageType.WorldRules;
    public void Write(BinaryWriter w) => WriteRules(w, Rules);
    public static WorldRulesMsg Read(BinaryReader r) => new(ReadRules(r));

    /// <summary>Je Regel ihre Zahl, in der Reihenfolge der Liste; Server und Spiel haben dieselbe (<see cref="Protocol.Version"/>).</summary>
    internal static void WriteRules(BinaryWriter w, WorldSettings rules)
    {
        foreach (var rule in WorldRules.All) w.Write(rule.Get(rules));
    }

    internal static WorldSettings ReadRules(BinaryReader r)
    {
        var rules = new WorldSettings();
        foreach (var rule in WorldRules.All)
        {
            double value = r.ReadDouble();
            rule.Set(rules, double.IsFinite(value) ? value : rule.Get(WorldRules.Defaults));
        }
        return rules;
    }
}
