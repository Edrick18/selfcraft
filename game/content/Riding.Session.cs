using Selfcraft.Core.Content;
using Selfcraft.Core.Net;

namespace Selfcraft.Game;

// Mitspieler im Sattel sitzen dort, wo ihr Tier gerade gezeigt wird (Content/Riding). Verbunden wird bei der ersten Nachricht über ein Reittier.
public partial class GameSession
{
    partial void RidingNews(ContentMsg msg) => _others.RiderPlace ??= _mirror.RiderPlace ??= _player.RiderPlace ??= _entities.RiderPlace;
}
