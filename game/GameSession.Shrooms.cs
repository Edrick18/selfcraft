using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Pilzzucht im Infofeld: was in Stamm, Beet, Kasten oder Boden wächst, und warum eine Brut hier nicht angeht.</summary>
public partial class GameSession
{
    /// <summary>Fragt beim Server nach, solange man auf einen Block blickt, in dem Pilze gezogen werden können.</summary>
    private void WatchShrooms()
    {
        bool asks = _player.Target is { } hit && _player.TargetCreature is null && _client.World.GetBlock(hit.Block) is var id
                    && (ShroomFarm.HostOf(id) is not null || Soil.GroundTier(id) >= 0 && !Soil.IsFarmland(id));
        _client.WatchShrooms(asks ? _player.Target!.Value.Block : null, GetProcessDeltaTime());
    }

    private string ShroomLine(Selfcraft.Core.Math.BlockPos pos, ushort id)
    {
        if (Shelves.IsShelf(id)) return BagLine(pos);
        bool host = ShroomFarm.HostOf(id) is not null;
        if (!host && Soil.GroundTier(id) < 0) return "";
        var known = _client.WatchedShrooms is { } told && told.Pos == pos ? told.Info : default;
        if (ShroomFarm.Text(known) is { Length: > 0 } growing) return growing;
        if (SpawnItems.KindOf(_client.Inventory.SelectedStack) is { } kind && _client.Inventory.SelectedStack.Id == ItemIds.Spawn)
        {
            if (ShroomFarm.WhyNot(_client.World, pos, kind) is { Length: > 0 } why) return $"{SpawnItems.NameOf(kind)} {why}";
            if (known.Stops.HasFlag(ShroomStop.Crowded)) return $"{SpawnItems.NameOf(kind)}: Hier lebt schon Pilzgeflecht";
        }
        return host ? ShroomFarm.Filling(id, _client.Displays.TryGetValue(pos, out var shown) ? shown : null, _client.World.ShapeAt(pos)) : "";
    }

    /// <summary>Der Zuchtsack auf dem Platz im Regal, auf den man blickt: wie es um ihn steht, oder warum er diese Brut nicht nimmt.</summary>
    private string BagLine(Selfcraft.Core.Math.BlockPos pos)
    {
        if (_player.AimedPlace is not { } place || !_client.Displays.TryGetValue(pos, out var shown) || place >= shown.Length) return "";
        if (ShroomFarm.Text(GrowBags.InfoOf(shown[place])) is { Length: > 0 } growing) return growing;
        return GrowBags.IsSterile(shown[place].Id) && _client.Inventory.SelectedStack is { Id: ItemIds.Spawn } held && SpawnItems.KindOf(held) is { } kind
            && GrowBags.WhyNot(shown[place].Id, kind) is { } why ? $"{SpawnItems.NameOf(kind)} {why}" : "";
    }
}
