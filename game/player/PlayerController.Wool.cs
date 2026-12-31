using System.Collections.Generic;
using Selfcraft.Core.Client;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Content.Wool;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Player;

/// <summary>Handkarden und Handspindel: rechte Taste halten, das Material kommt aus dem Inventar. Dazu Spinnrad und Webstühle, an denen man mit leerer Hand arbeitet.</summary>
public partial class PlayerController
{
    private ushort _woolTool;
    private double _woolProgress;
    private bool _woolIdle;

    public double WoolProgress => _woolProgress;

    private void HandleWoolWork(double delta)
    {
        ushort held = _client.Inventory.SelectedStack.Id;
        // wer dabei auf etwas zum Bedienen oder ein Tier blickt, meint das
        bool busy = TargetCreature is not null || Target is { } t && BlockRegistry.Get(_client.World.GetBlock(t.Block)).Interactable;
        if (!KeyMap.Held(GameAction.Use) || !WoolWorks.IsHandTool(held) || busy && _woolTool == 0)
        {
            if (_woolTool != 0) _workBeat = 0;
            (_woolTool, _woolProgress, _woolIdle) = (0, 0, false);
            return;
        }
        if (_woolTool != held)
        {
            // Beginn: dem Server melden; ohne Material antwortet er mit einem Hinweis
            (_woolTool, _woolProgress, _woolIdle) = (held, 0, false);
            _client.SendContent(new WoolHandMsg(false));
        }
        if (_woolIdle) return;
        if (WoolWorks.NextByHand(held, i => _client.Inventory[i], _client.Inventory.Size) is not { } next)
        {
            (_woolIdle, _woolProgress) = (true, 0); // aufgebraucht
            return;
        }
        bool cards = held == WoolIds.Cards;
        Work(delta, cards ? Sound.WearCloth : Sound.Stringing, _body.Position + new Vec3d(0, 1.1, 0), cards ? 0.55 : 0.9);
        _woolProgress += delta / next.Step.Seconds;
        if (_woolProgress < 1) return;
        _woolProgress = 0;
        _client.SendContent(new WoolHandMsg(true)); // wer weiter hält, arbeitet gleich weiter
    }

    /// <summary>Spinnrad oder Webstuhl mit Material darauf: Gemeldet und gedreht wird das Feld unten links.</summary>
    private bool AimingAtWool(BlockPos at, out BlockPos pos)
    {
        pos = at;
        ushort id = _client.World.GetBlock(at);
        if (!WoolIds.Is(id) || WoolIds.Of(id).Kind.HasShaft) return false;
        pos = WoolIds.Main(at, id);
        var view = WoolWorks.View(_client.Displays.GetValueOrDefault(pos));
        return WoolWorks.Running(WoolIds.Of(id).Kind.Part, view.In, view.Out) is not null;
    }

    /// <summary>Umschalt und Rechtsklick: ein einzelnes Stück auflegen, das restliche Material abnehmen, die Wolldecke vom Bett nehmen.</summary>
    private bool WoolSneakUse(BlockPos at, ushort block, ushort held)
    {
        if (WoolIds.Is(block)) return held == 0 || WoolWorks.Takes(WoolIds.Of(block).Kind.Part, held);
        if (held != 0 || !Sleeping.Is(block)) return false;
        var foot = Sleeping.IsHead(block) && Sleeping.Partner(at, block) is { } other ? other.Pos : at;
        return _client.BedBlankets.ContainsKey(foot);
    }
}
