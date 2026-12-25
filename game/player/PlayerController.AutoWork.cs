using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Game.Player;

/// <summary>Klopfen und Schmieden „von selbst“ (<see cref="AutoWork"/>): Taste halten, der Server wählt jeden Schlag.</summary>
public partial class PlayerController
{
    /// <summary>Klopft man von selbst statt Würfel für Würfel? F am Werkstück wechselt.</summary>
    public bool KnapAuto
    {
        get => GameSettings.AutoKnap;
        set => GameSettings.AutoKnap = value;
    }

    /// <summary>Die gehaltene Taste hat schon von selbst geklopft: Bis man sie loslässt, gräbt sie nichts weg.</summary>
    private bool _aloneHeld;

    // Der nächste Schlag wird nur neu gerechnet, wenn der Server einen neuen Stand geschickt hat
    private Workpiece? _chipOf;
    private (int X, int Y)? _chip;
    private AnvilView? _markOf;
    private StrikeMark? _mark;

    /// <summary>Blick auf einen Stein am Boden, dessen Vorlage schon gewählt ist.</summary>
    private bool AimingAtKnapping(out BlockPos pos, out Workpiece piece)
    {
        piece = null!;
        if (!AimingAtWork(out pos) || !_client.Workpieces.TryGetValue(pos, out var w) || w.Recipe < 0 || !Workpieces.IsKnapping(w.Kind)) return false;
        piece = w;
        return true;
    }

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
            _mark = v.Recipe >= 0 && SmithSolver.Next(new SmithPiece(v.Recipe, v.Voxels)) is { AddIngot: false } m
                ? AnvilMarks.Strike(v.Voxels, m.Mode, m.X, m.Y, m.Layer, m.Dir)
                : null;
        }
        bool cold = Forging.PieceMetal(v.Item.Id) is { } metal && Heat.Of(v.Item) < Forging.WorkableFrom(metal);
        return cold && _mark is { } mark ? mark with { Works = false } : _mark;
    }
}
