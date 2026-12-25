using Godot;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Player;

/// <summary>Löten am Lötplatz: Mit dem Blick auf der Platine setzt Linksklick den Lötkolben auf, statt den Tisch abzubauen (am Rand geht das weiter).</summary>
public partial class PlayerController
{
    /// <summary>Platine, die der Spieler ansieht, der Punkt darauf und ob er den Kolben gerade aufdrückt.</summary>
    public (BlockPos Table, int Spot, bool Down)? SolderAim { get; private set; }

    private bool _ironDown;
    private BlockPos _ironTable;

    private void AimIron()
    {
        SolderAim = null;
        if (TargetCreature is not null || Target is not { } t || _client.World.GetBlock(t.Block) is var id && !Chips.IsTable(id)) return;
        if (!_client.Solders.TryGetValue(t.Block, out var view) || view.Board == 0) return;
        int spot = Soldering.Pick(t.Block, Modern.FacingOf(id), _body.Eye, _body.LookDirection);
        if (spot >= 0) SolderAim = (t.Block, spot, _ironDown);
    }

    /// <summary>Den Lötkolben aufdrücken oder abheben; der Server prüft Strom, Zinn und Reichweite.</summary>
    public void PressIron(bool down)
    {
        if (down && SolderAim is { } aim)
        {
            _ironDown = true;
            _ironTable = aim.Table;
            _client.Solder(aim.Table, aim.Spot, true);
        }
        else if (!down && _ironDown)
        {
            _ironDown = false;
            _client.Solder(_ironTable, 0, false);
        }
    }

    /// <summary>Rahmen (ab der Blockecke, in Blöcken) um die Lötstelle oder den Klecks, den der nächste Druck träfe; null ohne Platine zum Löten im Blick.</summary>
    private (Vector3 At, Vector3 Size)? SolderFrame()
    {
        if (SolderAim is not { } aim || !_client.Solders.TryGetValue(aim.Table, out var view) || !view.Open) return null;
        var (x, z) = Soldering.Center(aim.Spot);
        float half = 0.3f, high = 0.2f;
        var (u, v) = Soldering.At(aim.Spot);
        if (view.Job.BlobAt(aim.Spot) is >= 0 and var blob)
        {
            (x, z) = Soldering.Center(view.Job.Blobs[blob]);
            (half, high) = (1.3f, 1.1f);
        }
        else if (Soldering.PadAt(u, v) is >= 0 and var pad)
        {
            (x, z) = Soldering.PadCenter(pad);
            (half, high) = (0.62f, view.Job.Has(pad) ? 0.9f : 0.25f);
        }
        var (bx, bz) = Anvils.Turn(Modern.FacingOf(_client.World.GetBlock(aim.Table)), x, z);
        float top = Soldering.TableTop + Soldering.BoardThick;
        return (new Vector3(bx - half, top, bz - half) / 16, new Vector3(2 * half, high, 2 * half) / 16);
    }
}
