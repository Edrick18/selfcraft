using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;

namespace Selfcraft.Core.Server;

// Schlachten mit dem Hackmesser (Vintage Story: Das Hackbeil tötet Tiere ab der dritten gezüchteten Generation mit einem Schlag)
public sealed partial class GameServer
{
    /// <summary>Ab dieser Generation hält zahmes Vieh still (Vintage Story).</summary>
    public const int SlaughterGeneration = 3;

    /// <summary>
    /// Stirbt es unter diesem Hieb sofort? Nur mit dem Hackmesser, nur ausgewachsenes zahmes Vieh ab der dritten Generation. Reittiere, Zugtiere am
    /// Halfter, Jungtiere und alles Jüngere trifft das Hackmesser wie jedes Messer.
    /// </summary>
    private bool Slaughters(ToolInfo? weapon, ServerEntity e, CreatureBrain b) =>
        weapon?.Form == ToolForm.Cleaver && b.Tame && b.Generation >= SlaughterGeneration && !e.Harnessed && MountOf(e) is null
        && (e.Kind == EntityKind.Chicken ? Chickens.IsAdult(b.Variant) : Livestock.Of(e.Kind) is { Breeds: true } && Livestock.IsAdult(b.Variant));

    /// <summary>Ein sauberer Hieb: Der Kadaver liegt da, und die Herde frisst weiter.</summary>
    private void Slaughter(ServerEntity e, CreatureDef def)
    {
        e.Health = 0;
        CreatureDies(e, def);
    }
}
