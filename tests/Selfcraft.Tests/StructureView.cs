using System.Text;
using Selfcraft.Core.Gen;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Hilfe zum Ansehen von Bauwerken ohne Spiel: schreibt einen Bau Schicht für Schicht als Zeichen (Zeilen = Süden nach unten, Spalten =
/// Osten nach rechts, von oben gesehen) mit einer Legende. Nutzung in einem eigenen Test: <c>Console.WriteLine(StructureView.Layers(plan))</c>.
/// </summary>
public static class StructureView
{
    private const string Symbols = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";

    /// <summary>Alle Schichten von unten nach oben (leere werden ausgelassen); y ist relativ zur Höhe des Bodens in der Mitte.</summary>
    public static string Layers(StructurePlan plan)
    {
        var build = plan.Build();
        var symbols = new Dictionary<ushort, char>();
        char Of(ushort id)
        {
            if (id == BlockIds.Air) return ' ';
            if (!symbols.TryGetValue(id, out char c)) symbols[id] = c = symbols.Count < Symbols.Length ? Symbols[symbols.Count] : '?';
            return c;
        }
        var sb = new StringBuilder();
        sb.AppendLine($"{plan.Def.Name} ({plan.Def.Key}), Halbmesser {plan.Def.Radius}, Drehung {plan.Rotation}, Boden {plan.GroundY}");
        int minY = build.Blocks.Keys.Min(p => p.Y), maxY = build.Blocks.Keys.Max(p => p.Y);
        for (int y = minY; y <= maxY; y++)
        {
            var layer = build.Blocks.Where(b => b.Key.Y == y && b.Value != BlockIds.Air).ToList();
            if (layer.Count == 0) continue;
            sb.AppendLine($"--- y = {y - plan.GroundY} ({layer.Count} Blöcke) ---");
            for (int z = plan.MinZ; z <= plan.MaxZ; z++)
            {
                var row = new StringBuilder();
                for (int x = plan.MinX; x <= plan.MaxX; x++)
                    row.Append(build.Blocks.TryGetValue(new Core.Math.BlockPos(x, y, z), out var id) ? Of(id) : '.');
                sb.AppendLine(row.ToString().TrimEnd('.').PadRight(1));
            }
        }
        sb.AppendLine("Legende:");
        foreach (var (id, c) in symbols) sb.AppendLine($"  {c} = {BlockRegistry.Get(id).Name} ({id})");
        foreach (var chest in build.Chests) sb.AppendLine($"  Truhe bei {chest.Pos} ({(chest.Rich ? "reich" : "gewöhnlich")})");
        return sb.ToString();
    }
}
