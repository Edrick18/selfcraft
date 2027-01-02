using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

// Paket Pipeline (42) auf der Spielseite: die Büchsen der Rohrpost (game/world/CapsuleRenderer.cs); die Fenster stehen in game/ui/InventoryScreen.Pipeline.cs.
namespace Selfcraft.Game
{
    public partial class GameSession
    {
        public CapsuleRenderer Capsules { get; private set; } = null!;

        private void ConnectPipeline() => AddChild(Capsules = new CapsuleRenderer(_client, _renderer));

        /// <summary>Tastenhinweis mit der Flasche in der Hand an Fass, Tank und Regentonne; null: nichts davon.</summary>
        private string? BottleHint()
        {
            if (_player.TargetCreature is not null || _player.Target is not { } t) return null;
            var held = _client.Inventory.SelectedStack;
            ushort block = _client.World.GetBlock(t.Block);
            if (!Bottles.Is(held.Id) || !Scoops.Is(held) || block != BlockIds.Barrel && !Stainless.IsTank(block) && !Stainless.IsTankTop(block) && ContainerRules.KindOf(block) != GardenIds.RainBarrelKind) return null;
            return Bottles.IsFull(held.Id) ? "Flasche ausgießen" : "Flasche füllen";
        }
    }
}
