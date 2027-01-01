using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>Gruppe „Ausführungen“ im Spiel: die bewegten Teile (<see cref="VariantRenderer"/>) und das Gebläse des Heizlüfters.</summary>
public partial class GameSession
{
    private VariantRenderer _variants = null!;

    public VariantRenderer Variants => _variants;

    private void ConnectVariants()
    {
        AddChild(_variants = new VariantRenderer(_client, _renderer) { Listener = () => _player.WorldPosition, Pours = (at, light) => _particles.PumpWater(at, 6.5f / 16, light) });
        _ambient.Sources.Add(() => _variants.Sounding);
        _watch.Add(VariantRenderer.Wants, _variants.Refresh);
    }
}
