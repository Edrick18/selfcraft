using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Höhlenmalerei (<see cref="Overlays"/>): In wenigen Höhlen hat vor langer Zeit jemand die Wand bemalt, mit einem großen Tier oder einer Jagd und ein paar Zeichen darum, in
/// Ocker und Kohle. Alles steht in einem einzigen Chunk und folgt nur aus Startzahl und Lage.
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>So oft wird in einem Chunk unter der Erde nach einer Wand gesucht. Die meisten haben keine Höhle oder keine passende Wand.</summary>
    private const double PaintedShare = 0.25;

    /// <summary>So viele Stellen werden versucht.</summary>
    private const int PaintTries = 160;

    private static readonly string[] GreatBeasts = ["bison", "mammoth", "stag", "horse", "hunters"], SmallSigns = ["archer", "dancer", "goat", "boar", "bird", "fish", "hand", "hand", "hand_blown", "hand_blown", "sun", "moon", "spiral", "waves", "dots", "canoe"];

    private void PaintCaves(Chunk chunk)
    {
        if (Distant) return;
        var o = chunk.Pos.Origin;
        if (Hashing.Unit(Seed + 3301, o.X, o.Y, o.Z) >= PaintedShare || o.Y > SurfaceHeight(o.X + S / 2, o.Z + S / 2)) return;

        var found = new Dictionary<int, ushort[]>();
        bool Paint(OverlayLook look, BlockPos at, int face, int hue)
        {
            var (ox, _, oz) = Overlays.Out(face);
            var cells = Overlays.Layout(look, at, face, 0, hue).ToList();
            foreach (var (p, _) in cells)
            {
                int x = p.X - o.X, y = p.Y - o.Y, z = p.Z - o.Z;
                if ((uint)x >= S || (uint)y >= S || (uint)z >= S || (uint)(x + ox) >= S || (uint)(z + oz) >= S) return false;
                if (!BlockRegistry.IsRock(chunk.Get(x, y, z)) || !Overlays.TakesPaint(chunk.Get(x, y, z)) || chunk.Get(x + ox, y, z + oz) != BlockIds.Air) return false;
                if (found.TryGetValue(Chunk.Index(x, y, z), out var six) && six[face] != 0) return false;
            }
            foreach (var (p, entry) in cells)
            {
                int i = Chunk.Index(p.X - o.X, p.Y - o.Y, p.Z - o.Z);
                if (!found.TryGetValue(i, out var six)) found[i] = six = new ushort[Overlays.Faces];
                six[face] = entry;
            }
            return true;
        }
        double R(int k, int salt) => Hashing.Unit(Seed + 3302 + salt, o.X + k, o.Y, o.Z);
        int Hue(int k) => R(k, 40) switch { < 0.45 => Overlays.RedOchre, < 0.75 => Overlays.Charcoal, < 0.95 => Overlays.YellowOchre, _ => Overlays.Chalk };
        for (int k = 0; k < PaintTries; k++)
        {
            int x = 1 + (int)(R(k, 1) * (S - 2)), y = 2 + (int)(R(k, 2) * (S - 6)), z = 1 + (int)(R(k, 3) * (S - 2)), face = (int)(R(k, 4) * 4) is var f && f > 1 ? f + 2 : f;
            var (ox, _, oz) = Overlays.Out(face);
            if (!BlockRegistry.IsRock(chunk.Get(x, y, z)) || chunk.Get(x + ox, y, z + oz) != BlockIds.Air) continue;
            // davor kann man stehen: Boden einen oder zwei Blöcke tiefer, und darüber ist Fels
            if (chunk.Get(x + ox, y - 1, z + oz) != BlockIds.Air || !BlockRegistry.IsOpaque(chunk.Get(x + ox, y - 2, z + oz))) continue;
            bool roofed = false;
            for (int up = y + 1; up < S && !roofed; up++) roofed = BlockRegistry.IsRock(chunk.Get(x + ox, up, z + oz));
            if (!roofed) continue;
            var at = new BlockPos(o.X + x, o.Y + y, o.Z + z);
            if (!Paint(Overlays.ByKey(GreatBeasts[(int)(R(k, 5) * GreatBeasts.Length)]), at, face, R(0, 40) < 0.55 ? Overlays.RedOchre : Overlays.Charcoal)) continue; // die großen Tiere in den kräftigen Farben
            // ringsum an derselben Wand ein paar kleine Zeichen
            for (int n = 0, set = 0; n < 24 && set < 4; n++)
            {
                int along = (int)(R(n, 6) * 11) - 5, up = (int)(R(n, 7) * 4) - 1, deep = (int)(R(n, 8) * 3) - 1;
                var there = new BlockPos(at.X + (oz != 0 ? along : deep * ox), at.Y + up, at.Z + (ox != 0 ? along : deep * oz));
                if (Paint(Overlays.ByKey(SmallSigns[(int)(R(n, 9) * SmallSigns.Length)]), there, face, Hue(n % 3))) set++;
            }
            break;
        }
        chunk.AddOverlays(found);
    }
}
