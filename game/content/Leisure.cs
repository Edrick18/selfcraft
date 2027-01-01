using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;

// Paket Leisure (36): die Spielseite (ContentHooks.cs); gezeichnet wird in game/world/, der Probelauf steht in Probe.Leisure.cs

namespace Selfcraft.Game
{
    public partial class GameSession
    {
        partial void LeisureNews(ContentMsg msg)
        {
            if (msg is FireworkMsg firework) Fireworks.Take(firework);
            else if (msg is BallRolledMsg rolled) SnowFigures.Rolled(rolled.From, rolled.To);
        }
    }
}

namespace Selfcraft.Game.Player
{
    public partial class PlayerController
    {
        /// <summary>Kugel rollen, Schneemann schmücken, Becken einrichten, Düse umstellen: einmal je Druck.</summary>
        partial void LeisureClick(ItemStack held, int? creature, RayHit? hit, ref bool done)
        {
            if (done || creature is not null || hit is not { } at) return;
            bool sneak = KeyMap.Held(GameAction.Sneak);
            if (LeisureRules.Job(_client.World.GetBlock(at.Block), held.IsEmpty ? (ushort)0 : held.Id, sneak) is null) return;
            _client.UseBlock(at.Block, sneak);
            _placeTimer = 1e9;
            done = true;
        }
    }
}
