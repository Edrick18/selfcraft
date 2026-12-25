using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Moderne, Gruppe „Denkendes Lager“ (<see cref="Cells"/>). Aufgerufen wird alles aus GameServer.Modern.cs. Der Inhalt der Speicherzellen
/// steht in GameServer.Cells.Book.cs, Fertiger und Aufträge in GameServer.Cells.Craft.cs, Lagerfenster und Handterminal in
/// GameServer.Cells.Terminal.cs.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Rechtsklick auf einen Block: Beide Geräte öffnen ihr Fenster wie jeder Behälter.</summary>
    private bool UseCells(PlayerSession s, BlockPos pos, ushort id, bool sneak) => false;

    /// <summary>Setzen: Die Front zeigt zum Spieler wie bei allen Maschinen.</summary>
    private bool PlaceCells(PlayerSession s, BlockPos pos, ushort item, int look, byte face, ref ushort? id, ref string refusal) => false;

    private void CellsPlaced(PlayerSession s, BlockPos pos, ushort id) { }

    /// <summary>Der Block ist weg; sein Inhalt (Zellen, geholte Zutaten) ist schon herausgefallen.</summary>
    private void CellsRemoved(BlockPos pos, ushort removed) => _jobs.Remove(pos);

    private void TickCells()
    {
        long began = System.Diagnostics.Stopwatch.GetTimestamp();
        TickPlans();
        if (_workTick % CrafterTicks == CrafterTicks / 2) TickCrafters(); // zwischen zwei Durchgängen des Stromnetzes
        _longestCells = System.Math.Max(_longestCells, System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds);
    }

    private double CellsWatts(BlockPos p, ushort id) => Cells.IsDrive(id)
        ? Cells.DriveWatts + Cells.WattsPerCell * (_containers.TryGetValue(p, out var c) ? c.Slots.Count(s => !s.IsEmpty) : 0)
        : _jobs.ContainsKey(p) ? Cells.CrafterWatts : Cells.CrafterIdleWatts;

    /// <summary>Das Gerät bekommt seinen Strom, zweimal je Sekunde.</summary>
    private void ServeCells(BlockPos p, ushort id, GridShare share, double dt)
    {
        if (ContainerAt(p) is { } c)
        {
            if (c.Kind == ContainerKind.CellDrive) SyncDrive(c);
            else if (_jobs.ContainsKey(p)) c.Progress = System.Math.Min(1, c.Progress + dt * share.Ratio / Cells.CraftSeconds);
        }
        SetElectric(p, id, share.Enough);
    }

    /// <summary>Was ein Fertiger zeigt: die Zutaten auf der Werkplatte, dahinter das Ergebnis, solange er daran arbeitet.</summary>
    private ItemStack[] CrafterDisplay(BlockContainer c) =>
        [.. c.Slots.Take(Cells.CrafterToolSlot), _jobs.TryGetValue(c.Pos, out var job) ? new ItemStack(job.Recipe.Output, 1) : ItemStack.Empty];

    /// <summary>Erste Zeile im Fenster.</summary>
    private string? CellsText(BlockPos p, ushort id, GridShare g)
    {
        if (!_containers.TryGetValue(p, out var c)) return null;
        string power = g.Enough ? $"braucht {Watts(g.Want)}" : g.Got > 0 ? $"zu wenig Strom: {Watts(g.Got)} von {Watts(g.Want)}" : "kein Strom";
        if (c.Kind == ContainerKind.CellDrive)
        {
            var cells = c.Slots.Where(s => !s.IsEmpty).ToArray();
            if (cells.Length == 0) return $"Leer, {power}";
            return $"{cells.Sum(Cells.PiecesOf)} von {cells.Length * Cells.CellPieces} Stück in {(cells.Length == 1 ? "einer Zelle" : $"{cells.Length} Zellen")}, {power}";
        }
        if (_jobs.TryGetValue(p, out var job))
            return (g.Got <= 0 ? "Steht: " : "") + $"{ItemRegistry.Get(job.Recipe.Output).Name}, {power}";
        if (!c.IsEmpty) return $"Wartet: Lager voll, {power}";
        return CraftNetAt(p).Net.Chests.Count == 0 ? $"Kein Lager angeschlossen, {power}" : $"Bereit, {power}";
    }
}
