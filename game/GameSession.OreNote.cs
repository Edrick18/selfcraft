using Selfcraft.Core.Items;
using Selfcraft.Game.Ui;

namespace Selfcraft.Game;

/// <summary>Der Zettel des Geologenhammers hängt an der Anzeige, unter allen Fenstern.</summary>
public partial class GameSession
{
    private OreNote _oreNote = null!;

    public OreNote OreNote => _oreNote;

    private void ConnectOreNote() => _hud.AddNote(_oreNote = new OreNote());

    private void StepOreNote(double delta) => _oreNote.Step(delta, ProspectItems.HammerMetal(_client.Inventory.SelectedStack.Id) is not null, _player.WorldPosition);
}
