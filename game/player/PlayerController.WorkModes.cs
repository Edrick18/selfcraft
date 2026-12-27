using System;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Player;

/// <summary>
/// Wie man am Werkstück und am Amboss arbeitet: Taste F öffnet das Menü mit den Modi (<see cref="WorkModes"/>), der gewählte bestimmt Klick und Rahmen.
/// Dazu das Formen von Ton, das immer nur in der markierten Schicht geschieht (<see cref="Workpieces.Aim"/>).
/// </summary>
public partial class PlayerController
{
    /// <summary>F am Werkstück mit Vorlage oder mit dem Hammer am Amboss: Überschrift, Stoff, Modi und der gewählte.</summary>
    public event Action<string, WorkKind, WorkMode[], WorkMode>? WorkMenuRequested;

    /// <summary>Beim Stauchen am Amboss: wohin, in Vierteldrehungen vom Blick aus (0 hoch, 1 rechts, 2 runter, 3 links).</summary>
    public int UpsetTurn { get; set; }

    /// <summary>Die Stauch-Richtung im Stück dieses Ambosses, wie der Spieler gerade schaut.</summary>
    private int UpsetDir(BlockPos anvil) => (AnvilWork.Forward(Anvils.Facing(_client.World.GetBlock(anvil)), _body.LookDirection) + UpsetTurn) & 3;

    private WorkMode _clayHand = WorkMode.ClayOne;

    /// <summary>Ton formen: Pinsel, Schicht übernehmen oder von selbst. Nur „von selbst“ steht in den Einstellungen.</summary>
    public WorkMode ClayMode
    {
        get => GameSettings.AutoClay ? WorkMode.ClayAuto : _clayHand;
        set
        {
            GameSettings.AutoClay = value == WorkMode.ClayAuto;
            if (value != WorkMode.ClayAuto) _clayHand = value;
        }
    }

    /// <summary>Die gehaltene rechte Taste hat schon Ton geformt: Ist das Stück fertig, legt sie nicht gleich neuen hin.</summary>
    private bool _clayHeld;

    private Workpiece? _strokeOf;
    private ClayStroke? _nextStroke;

    /// <summary>Der nächste Pinselstrich von selbst; neu gerechnet nur, wenn der Server einen neuen Stand geschickt hat.</summary>
    private ClayStroke? NextStroke(Workpiece w)
    {
        if (!ReferenceEquals(w, _strokeOf)) (_strokeOf, _nextStroke) = (w, AutoWork.NextStroke(w));
        return _nextStroke;
    }

    /// <summary>Öffnet das Menü zu dem, was man anschaut. Falsch, wenn dort nichts zu wählen ist.</summary>
    private bool AskWorkMode()
    {
        if (AimingAtAnvil(out _)) WorkMenuRequested?.Invoke("Schmieden", WorkKind.None, WorkModes.Smithing, WorkModes.Of(SmithMode, UpsetTurn));
        else if (!AimingAtPiece(out _, out var w)) return false;
        else if (Workpieces.IsClay(w.Kind)) WorkMenuRequested?.Invoke(Workpieces.Title(w.Kind), w.Kind, WorkModes.Clay, ClayMode);
        else WorkMenuRequested?.Invoke(Workpieces.Title(w.Kind), w.Kind, WorkModes.Knapping, KnapAuto ? WorkMode.KnapAuto : WorkMode.KnapHand);
        return true;
    }

    /// <summary>Im Menü gewählt. „Von selbst“ steht danach auch in den Einstellungen so.</summary>
    public void ChooseWorkMode(WorkMode m)
    {
        if (Array.IndexOf(WorkModes.Clay, m) >= 0) ClayMode = m;
        else if (Array.IndexOf(WorkModes.Knapping, m) >= 0) KnapAuto = m == WorkMode.KnapAuto;
        else
        {
            SmithMode = WorkModes.Smith(m);
            UpsetTurn = WorkModes.UpsetTurn(m);
            GameSettings.AutoSmith = m == WorkMode.SmithAuto;
        }
    }

    /// <summary>Blick auf ein Werkstück am Boden, dessen Vorlage schon gewählt ist.</summary>
    private bool AimingAtPiece(out BlockPos pos, out Workpiece piece)
    {
        piece = null!;
        if (!AimingAtWork(out pos) || !_client.Workpieces.TryGetValue(pos, out var w) || w.Recipe < 0) return false;
        piece = w;
        return true;
    }

    /// <summary>So lange dauert es am Werkstück bis zum nächsten Schlag oder Pinselstrich der gehaltenen Taste; der <paramref name="first"/> ist noch ein Klick, kein Halten.</summary>
    private double WorkPause(bool first = false)
    {
        if (!AimingAtPiece(out _, out var w) || Workpieces.IsClay(w.Kind) && ClayMode != WorkMode.ClayAuto) return first ? WorkRepeat * 1.6 : WorkRepeat;
        if (Workpieces.IsClay(w.Kind)) return AutoWork.ClaySeconds;
        return KnapsAlone(out _, out _) ? AutoWork.KnapSeconds : KnapRepeat;
    }

    /// <summary>
    /// Klick auf den Ton: rechts setzt, links nimmt weg, beides in der markierten Schicht und so breit wie der Pinsel. „Von selbst“ schicken beide
    /// Tasten nur den Takt, den Strich wählt der Server.
    /// </summary>
    private void ShapeClay(BlockPos pos, Workpiece w, bool right)
    {
        _clayHeld |= right;
        if (ClayMode == WorkMode.ClayAuto)
        {
            _client.WorkAction(pos, WorkActionKind.Auto);
            return;
        }
        if (right && ClayMode == WorkMode.ClayCopy)
        {
            _client.WorkAction(pos, WorkActionKind.CopyLayer, c: w.CurrentLayer());
            return;
        }
        if (WorkTarget is { } at && !Under(w, at).IsEmpty) _client.WorkAction(pos, right ? WorkActionKind.Add : WorkActionKind.Remove, at.X, at.Y, at.Layer, ClayBrush);
    }

    /// <summary>Breite des Pinsels. Wer Schichten übernimmt, nimmt mit der linken Taste 2 × 2 weg (Vintage Story).</summary>
    private int ClayBrush => WorkModes.Brush(ClayMode) is > 0 and var brush ? brush : 2;

    /// <summary>Was unter dem Pinsel liegt, soweit es dort etwas zu setzen oder wegzunehmen gibt.</summary>
    private CellArea Under(Workpiece w, WorkHit at) => Workpieces.Stroke(at.X, at.Y, ClayBrush).Cut(w.Reach());

    /// <summary>Rahmen am Werkstück um das, was der nächste Klick trifft: Ort im Block und Größe. Null, wenn er nichts träfe.</summary>
    private (Vector3 At, Vector3 Size)? WorkFrame(Workpiece w)
    {
        const float v = 1f / Workpieces.Size;
        if (Workpieces.IsClay(w.Kind))
        {
            int layer = w.CurrentLayer();
            var area = ClayMode switch
            {
                WorkMode.ClayAuto => NextStroke(w)?.Area ?? CellArea.None,
                WorkMode.ClayCopy => layer > 0 ? w.Template!.Area(layer) : CellArea.None,
                _ => WorkTarget is { } at ? Under(w, at) : CellArea.None,
            };
            if (area.IsEmpty) return null;
            return (new Vector3(area.X0, layer, area.Y0) * v, new Vector3(area.X1 - area.X0 + 1, 1, area.Y1 - area.Y0 + 1) * v);
        }
        // Von selbst: der Würfel, der als Nächstes abspringt, sonst der im Blick
        if (KnapsAlone(out _, out _) && NextChip(w) is var (x, y)) return (new Vector3(x, 0, y) * v, new Vector3(1, Selfcraft.Core.Meshing.Models.WorkTop(w, x, y, 0), 1) * v);
        if (WorkTarget is not { } hit) return null;
        float high = hit.Floor ? 1 : Selfcraft.Core.Meshing.Models.WorkTop(w, hit.X, hit.Y, hit.Layer) - hit.Layer;
        return (new Vector3(hit.X, hit.Floor ? 0 : hit.Layer, hit.Y) * v, new Vector3(1, high, 1) * v);
    }
}
