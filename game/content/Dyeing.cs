using System.Collections.Generic;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;

namespace Selfcraft.Game.Player;

// Paket Dyeing (38): die Spielseite (ContentHooks.cs); gezeichnet wird in game/world/DyeingRenderer.cs, der Probelauf steht in Probe.Dyeing.cs
public partial class PlayerController
{
    /// <summary>Färben, Raupen füttern, Seife gießen: einmal je Druck. Mit Seife in der Hand wäscht man sich an Becken, Wanne, Dusche und Wasser.</summary>
    partial void DyeingClick(ItemStack held, int? creature, RayHit? hit, ref bool done)
    {
        if (done || creature is not null) return;
        bool sneak = KeyMap.Held(GameAction.Sneak);
        if (hit is { } at && _client.World.GetBlock(at.Block) is var block && DyeingIds.IsWork(block))
        {
            if (DyeWorks.Job(block, held, sneak, _client.Displays.GetValueOrDefault(at.Block)) is not { } job) return;
            _placeTimer = 1e9;
            done = true;
            if (job != DyeWorks.Crank) _client.UseBlock(at.Block, sneak, many: KeyMap.Held(GameAction.Sprint)); // gekurbelt wird mit gehaltener Taste (HandleGrind)
            return;
        }
        if (held.IsEmpty || !DyeingIds.IsSoap(held.Id) || sneak || WashPlace(hit) is not { } place) return;
        _client.SendContent(new SoapMsg(place));
        _placeTimer = 1e9;
        done = true;
    }

    /// <summary>Womit man sich hier waschen könnte: was man ansieht, sonst das Wasser dahinter oder das, in dem man steht.</summary>
    private BlockPos? WashPlace(RayHit? hit)
    {
        if (hit is { } at && SoapWorks.IsWashPlace(_client.World.GetBlock(at.Block))) return at.Block;
        if (_client.AimAtWater(AimEye, AimLook, Reach) is { } water) return water;
        var feet = _body.Position.ToBlockPos();
        return BlockWet(feet) ? feet : null;
    }

    private bool BlockWet(BlockPos pos) => Selfcraft.Core.World.BlockRegistry.IsLiquid(_client.World.GetBlock(pos)) || SoapWorks.IsWashPlace(_client.World.GetBlock(pos));

    /// <summary>Für die Tastenhinweise.</summary>
    public bool CanWash(ItemStack held) => !held.IsEmpty && DyeingIds.IsSoap(held.Id) && WashPlace(Target) is not null;

    /// <summary>Haspel mit Kokons im heißen Wasser davor: Kurbeln, solange die Taste gehalten wird.</summary>
    private bool AimingAtReel(BlockPos at)
    {
        return DyeingIds.IsReel(_client.World.GetBlock(at)) && !KeyMap.Held(GameAction.Sneak) && DyeWorks.Reel(_client.Displays.GetValueOrDefault(at)).Stop == ReelStop.None;
    }
}
