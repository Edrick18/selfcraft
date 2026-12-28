using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;

namespace Selfcraft.Tests;

public static class HeldRodTests
{
    /// <summary>Die Hand dreht Stäbe um <see cref="Models.RodSlant"/> gerade: Der Winkel muss zur Längsachse der gezeichneten Form passen.</summary>
    [Test]
    public static void SlantMatchesTheShape()
    {
        var wrong = new List<string>();
        int rods = 0;
        foreach (var item in ItemRegistry.All)
        {
            if (Models.RodSlant(item.Id) is not { } slant) continue;
            rods++;
            var mesh = Models.Item(item.Id);
            if (mesh.Positions.Count == 0) { wrong.Add($"{item.Name}: keine Form"); continue; }
            int n = mesh.Positions.Count / 3;
            double mx = 0, my = 0, xx = 0, yy = 0, xy = 0;
            for (int i = 0; i < n; i++) { mx += mesh.Positions[i * 3]; my += mesh.Positions[i * 3 + 1]; }
            mx /= n; my /= n;
            for (int i = 0; i < n; i++)
            {
                double x = mesh.Positions[i * 3] - mx, y = mesh.Positions[i * 3 + 1] - my;
                xx += x * x; yy += y * y; xy += x * y;
            }
            double axis = 0.5 * Math.Atan2(2 * xy, xx - yy) * 180 / Math.PI;
            if (Math.Abs(axis - slant) > 9) wrong.Add($"{item.Name}: Achse {axis:0} statt {slant:0} Grad");
        }
        Assert.True(wrong.Count == 0, string.Join("; ", wrong));
        Assert.True(rods > 10, $"nur {rods} Stäbe");
    }
}
