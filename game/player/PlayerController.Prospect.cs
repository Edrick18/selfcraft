using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

/// <summary>Erzsuche in der Hand: die schweren Körner in der Waschpfanne und die Schläge mit dem Geologenhammer.</summary>
public partial class PlayerController
{
    private void StepProspect(double delta)
    {
        ShowPanGrains();
        _hammerRest -= delta;
        if (_blow is not { } b) return;
        if (_client.Inventory.SelectedStack.Id != b.Hammer) { _blow = null; return; } // weggesteckt, bevor er traf
        if ((b.In -= delta) > 0) { _blow = b; return; }
        _blow = null;
        _client.HammerStrike(b.Pos, b.Face, b.Tap); // Klang und Splitter kommen vom Server, auch für die anderen
    }

    // ---------------- Geologenhammer ----------------

    /// <summary>Ein Schlag, der gerade ausholt: Er zählt erst, wenn der Hammer in der Hand den Fels trifft.</summary>
    private (ushort Hammer, BlockPos Pos, int Face, bool Tap, double In)? _blow;

    private double _hammerRest;

    /// <summary>
    /// Rechtsklick mit dem Geologenhammer auf Fels oder Erz: eine Probe schlagen (einmal je Klick), mit Umschalt abklopfen (Halten wiederholt, so geht man
    /// eine Wand ab). Wahr, wenn der Klick damit erledigt ist.
    /// </summary>
    private bool HammerClick(ushort held, in RayHit hit, ushort block)
    {
        if (ProspectItems.HammerMetal(held) is null || !Prospecting.IsHammerRock(block)) return false;
        bool tap = KeyMap.Held(GameAction.Sneak);
        _placeTimer = tap ? 0.05 : 1e9;
        if (_hammerRest > 0) return true;
        _hammerRest = tap ? Prospecting.TapPause : Prospecting.StrikePause;
        _blow = (held, hit.Block, StorageParts.FaceOf(hit.NormalX, hit.NormalY, hit.NormalZ), tap, Motion.HitSeconds(SwingStyle.Hammer));
        SwingHand();
        return true;
    }

    // ---------------- Waschpfanne ----------------

    /// <summary>
    /// Am Boden der leeren Waschpfanne liegt, was der Sand der letzten Füllung an schweren Körnern hatte. Das steht im Stapel, nicht im Gegenstand:
    /// Zwei Pfannen in der Schnellleiste können verschieden aussehen, darum hier und nicht beim Wechsel des Gegenstands.
    /// </summary>
    private void ShowPanGrains()
    {
        Show(_held, _client.Inventory.SelectedStack);
        Show(_offHeld, _client.OffHand);

        static void Show(MeshInstance3D hand, ItemStack stack)
        {
            if (stack.Id != ItemIds.WashPan) return;
            var mesh = ItemMeshes.Pan(stack.Extra);
            if (hand.Mesh != mesh) hand.Mesh = mesh;
        }
    }

    /// <summary>Für den Probelauf: Zeigt die Hand gerade eine Waschpfanne mit diesen Körnern?</summary>
    public bool PanShows(int grains) => _held.Visible && _held.Mesh == ItemMeshes.Pan(grains);
}
