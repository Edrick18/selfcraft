using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Erddach (<see cref="RoofKind.Earth"/>): grobe Erde auf dicht gelegten Stöcken, an der Traufe von einer Stange gehalten.</summary>
public static partial class Models
{
    private sealed partial class RoofBuilder
    {
        /// <summary>So hoch liegt die Erde an der dicksten Stelle über der Ebene der Form.</summary>
        private const float SodTop = 3.3f;

        /// <summary>Höhe der Erde die Schräge hinauf, je Block einmal: buckelig, aber an beiden Blockgrenzen gleich hoch.</summary>
        private static readonly (float A, float M)[] Lumps = [(0, 2.7f), (3.5f, SodTop), (7, 2.5f), (11, 3.1f), (13.5f, 2.4f), (16, 2.7f)];

        private static float LumpAt(float a)
        {
            a -= 16 * MathF.Floor(a / 16);
            int i = 1;
            while (Lumps[i].A < a) i++;
            var (l, h) = (Lumps[i - 1], Lumps[i]);
            return l.M + (h.M - l.M) * (a - l.A) / (h.A - l.A);
        }

        private static int Soil(int k) => Earthen.Tile(k);

        private void EarthCover(RoofPlane p)
        {
            const float eave = 3.4f, over = 1.7f, log = 1.7f;
            int sod = Soil(Earthen.TileSod), edge = Soil(Earthen.TileSodEdge), stick = Soil(Earthen.TileStick), end = Soil(Earthen.TileStickEnd), stalks = Soil(Earthen.TileStalks);
            var (from, to) = Span(p, eave);
            var cuts = Cuts(p, over, 1.2f);
            Underside(p, cuts, from, to, Soil(Earthen.TileUnder), stick, end, stick);
            float foot = from;
            if (Eaves(p))
            {
                // Die Stange an der Traufe hält die Erde; darunter schauen die Enden der Stöcke heraus
                foot = from + log;
                Strip(p, cuts, stick, from + 0.3f, Deck - 0.35f, from, 0.5f, 0, 0.9f);
                Strip(p, cuts, stick, from, 0.5f, from + 0.4f, 1.35f, 0, 0.8f);
                Strip(p, cuts, stick, from + 0.4f, 1.35f, foot, 1.5f, 0, 0.7f);
                Under(p, cuts, stick, from + 0.3f, foot, Deck - 0.35f);
                foreach (bool left in (bool[])[true, false])
                    if ((left ? p.Left && LeftSide(p) == Roofs.Open : p.Right && RightSide(p) == Roofs.Open)) Rim(p, cuts, end, left ? -over : 16 + over, left, from + 0.1f, foot, Deck - 0.35f, 1.4f);
                foreach (var (u, w, reach) in ((float, float, float)[])[(1.6f, 0.62f, 1.3f), (6.7f, 0.5f, 0.7f), (9.3f, 0.5f, 0.7f), (14.4f, 0.62f, 1.3f)])
                    Beam(p, cuts, stick, end, u - w, u + w, Deck - 1.5f, Deck - 0.4f, from - reach, from + 4, top: true, foot: true);
                Strip(p, cuts, edge, foot, 1.2f, foot + 0.5f, 2.1f, 0, 0.9f); // die Erde quillt über die Stange
                Hang(p, cuts, stalks, from - 0.1f, 2.0f, from - 0.9f, -1.5f);
            }
            else if (p.Low && LowSide(p) == Roofs.Seam) Strip(p, cuts, edge, from, Deck, from, LumpAt(from), 0, 0.9f);

            // Die Erde selbst, Buckel für Buckel
            float a0 = foot + (Eaves(p) ? 0.5f : 0), m0 = Eaves(p) ? 2.1f : LumpAt(a0);
            foreach (float at in Bends(a0, to))
            {
                float m1 = LumpAt(at);
                RoofPoint P(float u, float a, float m) => new(u, a, m, u / 16, -a * Run);
                Add(p, cuts, sod, P(-4, a0, m0), P(20, a0, m0), P(20, at, m1), P(-4, at, m1));
                foreach (bool left in (bool[])[true, false])
                {
                    if (!(left ? p.Left : p.Right)) continue;
                    int side = left ? LeftSide(p) : RightSide(p);
                    if (side is Roofs.Joined or Roofs.Wall) continue;
                    float u = side == Roofs.Open ? left ? -over : 16 + over : left ? 0 : 16;
                    RoofPoint E(float a, float m) => new(u, a, m, m / 16, -a * Run);
                    if (left) Add(p, cuts, edge, E(at, Deck), E(a0, Deck), E(a0, m0), E(at, m1));
                    else Add(p, cuts, edge, E(a0, Deck), E(at, Deck), E(at, m1), E(a0, m0));
                    if (side != Roofs.Open) continue;
                    // unter dem Ortgang läuft ein Stock die Schräge hinauf und trägt den Rand
                    var wide = Cuts(p, over + 0.7f, 1.2f);
                    Beam(p, wide, stick, end, left ? u - 0.4f : u - 0.75f, left ? u + 0.75f : u + 0.4f, Deck - 1.1f, 0.35f, a0 - (Eaves(p) && a0 < 0 ? 2.6f : 0), at, top: true, foot: Eaves(p) && a0 < 0);
                }
                (a0, m0) = (at, m1);
            }
            // Dürre Halme wachsen noch aus der Erde; der Schnee drückt sie flach, sonst stächen nur ihre Spitzen als Striche heraus
            foreach (float a in (float[])[2.6f, 9.8f])
                if ((_mask & Roofs.Snowy) == 0 && a > from && a < to) Hang(p, Cuts(p, 0), Soil(Earthen.TileTufts), a, LumpAt(a) - 0.1f, a - 0.5f, LumpAt(a) + 2.1f);

            if (p.Low && LowSide(p) == Roofs.Flush) Chop(p, cuts, edge, 0, front: true, Deck, 2.4f);
            if (p.High && HighSide(p) is Roofs.Open or Roofs.Flush) Chop(p, cuts, edge, HighSide(p) == Roofs.Open ? 17.2f : 16, front: false, Deck, 2.4f);
            if (p.High && HighSide(p) == Roofs.Seam) Strip(p, cuts, edge, 16, LumpAt(16), 16, Deck, 0, 0.9f);
            Gables(p, Soil(Earthen.TilePacked), Soil(Earthen.TilePacked), 0.5f, 0.9f);
            Caps(p, sod, edge, over + 0.5f, eave - 0.5f, 1.2f, [(4.2f, 2.5f), (3.3f, 3.5f), (1.5f, 3.85f), (0, 4.05f)]);
            SnowCoat(p, eave, over);
        }

        /// <summary>Die Stellen, an denen die Erde zwischen zwei Höhen die Neigung wechselt, dazu das Ende.</summary>
        private static IEnumerable<float> Bends(float from, float to)
        {
            for (int block = -1; block <= 1; block++)
            for (int i = 1; i < Lumps.Length; i++)
                if (block * 16 + Lumps[i].A is var a && a > from + 0.01f && a < to - 0.01f) yield return a;
            yield return to;
        }

        /// <summary>Eine Reihe Halme, von beiden Seiten zu sehen: angewachsen bei (a0, m0), mit den Spitzen bei (a1, m1).</summary>
        private void Hang(RoofPlane p, List<RoofCut> cuts, int tile, float a0, float m0, float a1, float m1)
        {
            float t = MathF.Sqrt(Sq(a1 - a0) + 2 * Sq(m1 - m0)) / 16;
            RoofPoint[] row = [new(-4, a1, m1, -0.25f, t), new(20, a1, m1, 1.25f, t), new(20, a0, m0, 1.25f, 0), new(-4, a0, m0, -0.25f, 0)];
            Add(p, cuts, tile, row);
            Array.Reverse(row);
            Add(p, cuts, tile, row);
        }
    }
}
