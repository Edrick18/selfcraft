using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Gebrochener Fels: Wände bestehen aus Quadern von einigen Blöcken Breite, die verschieden weit vorstehen und auf verschiedener Höhe enden, statt aus gleichmäßigen
/// senkrechten Rippen. Was oben auf der Kante und auf den Absätzen wächst, gehört dazu: Gras bis an den Rand, Büsche und herabhängende Ranken.
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>
    /// −1 bis 1, gleich auf einem Quader von etwa <paramref name="size"/> Blöcken, ohne Übergang zum nächsten. Die Reihen sind gegeneinander versetzt und ungleich breit,
    /// gerade Salze reihen nach x, ungerade nach z, damit zwei Lagen kein Raster ergeben.
    /// </summary>
    private double Block(int x, int z, int size, int salt) => Quader(x, z, size, salt).Value;

    /// <summary>Wie <see cref="Block"/>, dazu der Weg von dieser Säule zur Mitte ihres Quaders.</summary>
    private (double Value, double Dx, double Dz) Quader(int x, int z, int size, int salt)
    {
        bool swapped = (salt & 1) == 1;
        if (swapped) (x, z) = (z, x);
        int row = FloorDiv(z, size), at = x + (int)(Hashing.Unit(Seed + 2011, row, salt, 0) * size * 2);
        int pair = FloorDiv(at, size * 2), split = size - size / 3 + (int)(Hashing.Unit(Seed + 2012, pair, salt, row) * (size * 2 / 3 + 1));
        int within = at - pair * size * 2, half = within < split ? 0 : 1;
        double along = (half == 0 ? split / 2.0 : split / 2.0 + size) - within - 0.5, across = row * size + size / 2.0 - z - 0.5, value = Hashing.Unit(Seed + 2013, pair * 2 + half, salt, row) * 2 - 1;
        return swapped ? (value, across, along) : (value, along, across);
    }

    /// <summary>
    /// Eine Wand läuft in glatten Linien durchs Land; im Blockraster werden daraus Rippen von einem Block Breite. Darum gilt für alle Säulen eines Quaders der Abstand zur Wand in
    /// seiner Mitte (<c>X</c>, <c>Z</c>), dazu ein Vorsprung je Quader (<c>Out</c>, bis etwa zwei Blöcke, kleiner als der Quader: sonst entstünden dahinter Kessel). <c>Block</c> ist sein Wert, −1 bis 1.
    /// </summary>
    private (int X, int Z, double Out, double Block) Chunky(int x, int z, int salt)
    {
        var (value, dx, dz) = Quader(x, z, 5, salt);
        int mx = x + (int)System.Math.Floor(dx), mz = z + (int)System.Math.Floor(dz);
        return (mx, mz, Block(mx, mz, 11, salt + 1) * 1.1 + value * 0.6, value);
    }

    /// <summary>In diesem Abstand vor und hinter einer Felswand zählt der Quader, weiter weg sieht und kostet er nichts.</summary>
    private const double CragFront = -12, CragBack = 24;

    /// <summary>Wie weit die Wand hier vor- oder zurücktritt, etwa −1 bis 1: große Pfeiler, darauf kleinere Quader.</summary>
    private double Crag(int x, int z, int salt) => Block(x, z, 9, salt) * 0.55 + Block(x, z, 4, salt + 1) * 0.45;

    /// <summary>
    /// Anteil der Wandhöhe an der Stelle <paramref name="t"/> (0 Fuß bis 1 Oberkante der Wandfläche): in <paramref name="steps"/> Stufen, die auf jedem Quader
    /// (<paramref name="block"/>, −1 bis 1) auf anderer Höhe liegen. Alle Säulen eines Quaders enden gleich hoch, darum stehen keine einzelnen Rippen.
    /// </summary>
    private static double Broken(double t, int steps, double block)
    {
        if (t <= 0) return 0;
        if (t >= 1) return 1;
        double k = System.Math.Floor(t * steps);
        return System.Math.Clamp((k + 0.5 + block * 0.42) / steps, 0, 1);
    }

    /// <summary>
    /// Hänge liegen nicht glatt: Eine gleichmäßige Steigung gäbe im Blockraster lauter gleich tiefe, gleich lange Stufen übereinander. So weit (ganze Blöcke, meist zwei bis acht) ist die
    /// Stelle verschoben, deren Höhe hier gilt. Auf ebenem Land ändert das nichts, am Hang wandern die Stufen, und mal liegen zwei dicht beieinander, mal keine.
    /// </summary>
    /// <param name="share">So viel davon; zur Küste hin nichts, damit ihre Linie bleibt.</param>
    private (int X, int Z) Tousled(int x, int z, double share = 1) =>
        (x + (int)System.Math.Round((_form.At(x, z, 9, 104) * 5 + _form.At(x, z, 23, 105) * 6 + Furrowed(x, z, 187)) * share),
         z + (int)System.Math.Round((_form.At(x, z, 9, 106) * 5 + _form.At(x, z, 23, 107) * 6 + Furrowed(x, z, 189)) * share));

    // ---------------- Bewuchs an Kanten ----------------

    /// <summary>Anteil der Felskanten, auf denen Gras bis an den Rand wächst, und wie dick die Erde dort höchstens liegt.</summary>
    private const double RimShare = 0.72;
    private const int RimSoil = 1;

    /// <summary>
    /// Die oberste Säule einer Felswand, hinter der es eben weitergeht: Dort hält sich Erde mit Gras. Auf Graten und Nadeln, wo es nach mehreren Seiten abfällt, nicht.
    /// </summary>
    private bool GrassyRim(int x, int z, int h)
    {
        if (h > Sea + BareHeight || Block(x, z, 5, 90) > RimShare * 2 - 1) return false;
        int level = 0;
        foreach (var (dx, dz) in RimSides)
        {
            int up = SurfaceHeight(x + dx, z + dz) - h;
            if (up > 2) return false; // mitten in der Wand
            if (up >= -1) level++;
        }
        return level >= 2;
    }

    private static readonly (int X, int Z)[] RimSides = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    /// <summary>Ranken an Felswänden: ab diesem Jahresmittel und Regen (0–1), Anteil der Kanten im dichtesten Fleck, größte Länge.</summary>
    private const double CreeperWarmth = 2, CreeperRain = 0.36, CreeperShare = 0.55;
    private const int CreeperLength = 7;

    /// <summary>Hängende Ranken unter bewachsenen Felskanten, in Flecken. Nur in Luft und nur innerhalb des Chunks, nach allem anderen Bewuchs.</summary>
    private void PlaceCreepers(Chunk chunk, int x0, int y0, int z0, in GroundPatch ground)
    {
        if (MeanTemperature is null || ground.Lowest >= y0 + S || ground.Highest < y0) return;
        for (int lz = 0; lz < S; lz++)
        for (int lx = 0; lx < S; lx++)
        {
            var g = ground[lx, lz];
            if (g.Flooded || g.Height + 1 >= y0 + S) continue;
            for (int facing = 0; facing < 4; facing++)
            {
                var (dx, dz) = Facings.Dir(facing);
                int wx = lx + dx, wz = lz + dz, x = x0 + lx, z = z0 + lz;
                if ((uint)wx >= S || (uint)wz >= S) continue;
                int top = ground[wx, wz].Height;
                if (top - g.Height < 3 || top < y0) continue;
                double patch = _detail.Noise(x / 11.0 - 620, top / 9.0, z / 11.0 + 410);
                if (patch < 0.02 || Hashing.Unit(Seed + 2021, x, facing, z) >= CreeperShare * System.Math.Min(1, patch * 3)) continue;
                if (MeanTemperature(x, z) < CreeperWarmth || Rain(x, z, g.Height) < CreeperRain * 255) continue;
                int length = System.Math.Min(2 + (int)(Hashing.Unit(Seed + 2022, x, facing, z) * (CreeperLength - 1)), top - g.Height);
                int from = System.Math.Min(top, y0 + S - 1);
                // nur wo oben etwas wächst oder der Fels ansteht; eine Ranke ohne Wand fiele
                for (int y = from; y > top - length && y >= y0; y--)
                {
                    if (chunk.Get(lx, y - y0, lz) != BlockIds.Air || !BlockRegistry.IsOpaque(chunk.Get(wx, y - y0, wz))) break;
                    chunk.Set(lx, y - y0, lz, (ushort)(FloraIds.WildVine + facing));
                }
                break; // je Säule hängt sie an einer Wand
            }
        }
    }
}
