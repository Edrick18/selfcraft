using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Player;

/// <summary>
/// Heilmittel anwenden, Teil andere Spieler (Mehrspieler): Hält man einen Verband, Umschlag oder eine Salbe (<see cref="HealingOthers.CanTreat(ushort)"/>)
/// und zielt mit dem Fadenkreuz auf einen anderen Spieler, höchstens <see cref="HealingOthers.Reach"/> Blöcke entfernt und ohne Wand oder Tier davor, dann läuft
/// der Fortschritt bei der rechten Taste auf diesen Spieler (gleiche Zeit wie bei einem selbst) und danach geht <see cref="Selfcraft.Core.Net.HealOtherMsg"/>
/// an den Server. Mit Umschalt verarztet man immer sich selbst; zielt man auf niemanden, gilt die Selbstanwendung wie bisher. Der Spieler vor einem
/// verdeckt, was hinter ihm liegt (Block und Tier), damit die rechte Taste nicht nebenbei eine Kiste hinter ihm öffnet.
/// </summary>
public partial class PlayerController
{
    private RemotePlayers? _treatables; // die Figuren der anderen Spieler, ein Geschwister dieses Knotens in der Sitzung
    private int _treatAim = -1;         // auf wen das Fadenkreuz zeigt (verarztbar), sonst -1; unabhängig von der Taste

    /// <summary>Für den Probelauf: auf wen zielt das Fadenkreuz (Kennung des Spielers, sonst -1), auch ohne gedrückte Taste.</summary>
    public int TreatAim => _treatAim;

    /// <summary>
    /// Läuft jeden Takt vor dem Essen und Verarzten: wen würde ein Heilmittel in der Hand treffen? Setzt <see cref="TreatTarget"/> auf die Kennung dieses
    /// Spielers, solange die rechte Taste ihn verarztet, sonst -1. Ändert sich das Ziel, beginnt der Fortschritt von vorn. Ein Mitspieler mit vollem Leben ist
    /// kein Ziel (<see cref="HealingOthers.NeedsHealing(byte)"/>): die Hand streckt sich nicht zu ihm, und es gilt die gewohnte Selbstanwendung.
    /// </summary>
    private void UpdateTreatTarget()
    {
        int aim = AimedTreatable();
        _treatsBeast = aim < 0 && AimedBeast(ref aim); // ein verletztes Tier (content/Animals.cs)
        if (aim >= 0)
        {
            // der Spieler steht davor: was dahinter liegt, wird nicht angeklickt
            Target = null;
            TargetCreature = null;
        }
        if (aim != _treatAim) _eatProgress = 0; // der Fortschritt gehört dem, den man gerade verarztet
        _treatAim = aim;
        TreatTarget = aim >= 0 && KeyMap.Held(GameAction.Use) ? aim : -1;
    }

    /// <summary>Die Anwendung ist fertig: an den anderen Spieler, den man verarztet, sonst an einen selbst.</summary>
    private void SendEat()
    {
        if (TreatTarget >= 0 && _treatsBeast) _client.TreatBeast(TreatTarget);
        else if (TreatTarget >= 0) _client.HealOther(TreatTarget);
        else _client.Eat();
    }

    /// <summary>Die Steuerung ist gerade aus (Fenster offen, tot, schlafend): nichts wird verarztet.</summary>
    private void StopTreat()
    {
        _treatAim = -1;
        TreatTarget = -1;
    }

    /// <summary>
    /// Der andere Spieler, den ein Heilmittel in der Hand jetzt treffen würde, sonst -1: nur mit etwas, das sich anderen anlegen lässt, ohne Umschalt, lebend
    /// und wach; die Figur eines verletzten Mitspielers auf dem Blickstrahl innerhalb von <see cref="HealingOthers.Reach"/> Blöcken, kein fester Block und kein
    /// Tier näher davor. Wen der Server als gesund meldet, nimmt das Fadenkreuz nicht als Ziel.
    /// </summary>
    private int AimedTreatable()
    {
        var held = _client.Inventory.SelectedStack;
        if (held.IsEmpty || !HealingOthers.CanTreat(held.Id) || KeyMap.Held(GameAction.Sneak)) return -1;
        if (_client.IsDead || _client.Sleeping is not null) return -1;
        if (_treatables is null || !IsInstanceValid(_treatables))
            _treatables = GetParent()?.GetChildren().OfType<RemotePlayers>().FirstOrDefault();
        if (_treatables is null || _treatables.Count == 0) return -1;
        var eye = AimEye;
        var dir = AimLook;
        if (_treatables.PickWounded(eye, dir, HealingOthers.Reach) is not { } hit) return -1; // nur ein verletzter Mitspieler; ein gesunder ist kein Ziel
        // nicht durch Wände: ein fester Block vor der Figur (ein wenig Spiel, weil ihr Quader etwas großzügig ist)
        if (VoxelRaycast.Cast(_client.World, eye, dir, System.Math.Max(0, hit.Distance - 0.15), BlockRegistry.IsSolid) is not null) return -1;
        // und kein Tier davor
        if (_client.PickCreature(eye, dir, hit.Distance) is not null) return -1;
        return hit.Id;
    }
}
