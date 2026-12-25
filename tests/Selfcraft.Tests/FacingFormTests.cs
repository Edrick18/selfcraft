using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Ein Gerät sieht in jeder Richtung gleich aus: Beim Drehen dürfen schräge Teile (Lehnen, Hebel, Kolben) nicht umkippen.</summary>
public static class FacingFormTests
{
    /// <summary>So viele Pixel dürfen die Ecken abweichen: Übereinander liegende Flächen rücken um Bruchteile auseinander.</summary>
    private const float Tolerance = 0.45f;

    [Test]
    public static void EveryDirectionHasTheSameForm()
    {
        int compared = 0;
        var wrong = new List<string>();
        for (int i = 0; i <= ushort.MaxValue; i++)
        {
            var id = (ushort)i;
            if (!BlockRegistry.Exists(id) || !Facings.Has(id) || Facings.Of(id) != 0 || Models.Block(id) is not { } north) continue;
            if (Signs.OnPost(id)) continue; // das Schild am Pfosten dreht sich in acht feineren Schritten
            if (Models.StubDir(id) == 2) continue; // Welle von oben (Greifer): der viereckige Lagerring darauf dreht nicht mit, er sieht von jeder Seite gleich aus
            for (int f = 1; f < 4; f++)
            {
                if (!BlockRegistry.Exists((ushort)(id + f)) || Facings.Of((ushort)(id + f)) != f || Models.Block((ushort)(id + f)) is not { } turned) continue;
                compared++;
                if (Difference(north, turned, f) is { } why) wrong.Add($"{BlockRegistry.Get(id).Name} ({id}), Richtung {f}: {why}");
            }
        }
        Assert.True(compared > 300, $"genug Formen verglichen: {compared}");
        Assert.True(wrong.Count == 0, $"{wrong.Count} Formen stehen gedreht anders: {string.Join("; ", wrong.Take(12))}");
    }

    private static string? Difference(IReadOnlyList<ModelBox> north, IReadOnlyList<ModelBox> turned, int facing)
    {
        if (north.Count != turned.Count) return $"{turned.Count} statt {north.Count} Teile";
        for (int k = 0; k < north.Count; k++)
        {
            var want = Corners(north[k]).Select(c =>
            {
                for (int t = 0; t < facing; t++) (c.X, c.Z) = (16 - c.Z, c.X);
                return c;
            }).ToList();
            // Spiegelgleiche Teile (Schienen) dürfen die Plätze tauschen, darum zählt der nächste passende Quader
            float off = Off(want, turned[k]);
            if (off > Tolerance) off = MathF.Min(off, turned.Min(t => Off(want, t)));
            if (off > Tolerance) return $"Teil {k} liegt {off:0.0} Pixel daneben";
        }
        return null;
    }

    private static float Off(List<(float X, float Y, float Z)> want, ModelBox box)
    {
        var have = Corners(box);
        return want.Max(w => have.Min(h => MathF.Max(MathF.Abs(h.X - w.X), MathF.Max(MathF.Abs(h.Y - w.Y), MathF.Abs(h.Z - w.Z)))));
    }

    private static List<(float X, float Y, float Z)> Corners(ModelBox box)
    {
        var mesh = new MeshData();
        Models.Emit(mesh, [box], 0, 0, 0, 1, 0);
        return [.. Enumerable.Range(0, mesh.VertexCount).Select(i => (mesh.Positions[i * 3] * 16, mesh.Positions[i * 3 + 1] * 16, mesh.Positions[i * 3 + 2] * 16)).Distinct()];
    }
}
