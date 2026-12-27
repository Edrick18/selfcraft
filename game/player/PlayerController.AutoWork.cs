using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Game.Player;

/// <summary>Klopfen und Schmieden „von selbst“ (<see cref="AutoWork"/>): Taste halten, der Server wählt jeden Schlag. Ton: PlayerController.WorkModes.cs.</summary>
public partial class PlayerController
{
    /// <summary>Klopft man von selbst statt Würfel für Würfel? F am Werkstück öffnet die Wahl.</summary>
    public bool KnapAuto
    {
        get => GameSettings.AutoKnap;
        set => GameSettings.AutoKnap = value;
    }

    /// <summary>Die gehaltene linke Taste hat schon am Werkstück gearbeitet: Bis man sie loslässt, gräbt sie nichts weg.</summary>
    private bool _aloneHeld;

    // Der nächste Schlag wird nur neu gerechnet, wenn der Server einen neuen Stand geschickt hat
    private Workpiece? _chipOf;
    private (int X, int Y)? _chip;
    private AnvilView? _markOf;
    private StrikeMark? _mark;
    private SmithPiece? _planning; // behält den ausgerechneten Weg von Stand zu Stand

    /// <summary>Blick auf einen Stein am Boden, dessen Vorlage schon gewählt ist.</summary>
    private bool AimingAtKnapping(out BlockPos pos, out Workpiece piece) => AimingAtPiece(out pos, out piece) && Workpieces.IsKnapping(piece.Kind);

    /// <summary>
    /// Wählt der Server den nächsten Schlag? „Von selbst“ immer, von Hand dann, wenn unter dem Fadenkreuz nichts mehr weg muss
    /// (<see cref="AutoWork.AimsAtWaste"/>). Selbst zu zielen bleibt schneller.
    /// </summary>
    private bool KnapsAlone(out BlockPos pos, out Workpiece piece) => AimingAtKnapping(out pos, out piece) && (KnapAuto || !AutoWork.AimsAtWaste(piece, WorkTarget));

    private (int X, int Y)? NextChip(Workpiece w)
    {
        if (!ReferenceEquals(w, _chipOf)) (_chipOf, _chip) = (w, AutoWork.NextChip(w));
        return _chip;
    }

    /// <summary>Was der nächste Schlag von selbst am Amboss trifft; rot, wenn das Metall zu kalt ist. Null, wenn erst ein Barren fehlt.</summary>
    private StrikeMark? AutoMark(AnvilView v)
    {
        if (!ReferenceEquals(v, _markOf))
        {
            _markOf = v;
            if (v.Recipe < 0) _mark = null;
            else
            {
                if (_planning is null || _planning.Recipe != v.Recipe || _planning.Turns != v.Turns) _planning = new SmithPiece(v.Recipe, (byte[])v.Voxels.Clone(), v.Turns);
                else v.Voxels.CopyTo(_planning.Voxels, 0);
                _mark = SmithSolver.Next(_planning) is { AddIngot: false } m ? AnvilMarks.Strike(v.Voxels, m.Mode, m.X, m.Y, m.Layer, m.Dir) : null;
            }
        }
        bool cold = Forging.PieceMetal(v.Item.Id) is { } metal && Heat.Of(v.Item) < Forging.WorkableFrom(metal);
        return cold && _mark is { } mark ? mark with { Works = false } : _mark;
    }
}
