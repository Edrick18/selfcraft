using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Bauen und Deko: die Deckungen und Dachziegel des Pakets. Die Grundform aller Dächer steht in Models.Roofs.cs.</summary>
public static partial class Models
{
    /// <summary>Dachziegel in der Hand, am Boden und im Fach: wie das rote, in seinem Ton.</summary>
    internal static IReadOnlyList<ModelBox> DecoRoofItem(ushort id)
    {
        if (id == DecoRoofIds.RawRed) return RoofTilePiece(BlockRegistry.TileRedClay, BlockRegistry.TileRedClay);
        if (id == DecoRoofIds.RawFire) return RoofTilePiece(BlockRegistry.TileFireClayFace, BlockRegistry.TileFireClayFace);
        int at = System.Array.IndexOf(DecoRoofIds.Colored, id) * DecoRoofTiles.PerColor;
        return RoofTilePiece(DecoRoofTiles.Tile(at + DecoRoofTiles.Cap), DecoRoofTiles.Tile(at + DecoRoofTiles.Edge));
    }

    /// <summary>Die Kachel, in der ein Stapel dieser Dachziegel in der Brenngrube liegt.</summary>
    internal static int DecoRoofStackTile(ushort id) => id == DecoRoofIds.RawRed ? BlockRegistry.TileRedClay
        : id == DecoRoofIds.RawFire ? BlockRegistry.TileFireClayFace
        : DecoRoofTiles.Tile(System.Array.IndexOf(DecoRoofIds.Colored, id) * DecoRoofTiles.PerColor + DecoRoofTiles.Cap);

    private sealed partial class RoofBuilder
    {
        /// <summary>Kachel der Ziegeldächer: beim roten die eigene, sonst die der Farbe.</summary>
        private int ClayTile(int tile) => _kind == RoofKind.Tile ? Tile(tile) : DecoRoofTiles.Tile(DecoRoofTiles.Color(_kind) * DecoRoofTiles.PerColor + tile switch
        {
            Clay => DecoRoofTiles.Cover, ClayEdge => DecoRoofTiles.Edge, ClayUnder => DecoRoofTiles.Under, _ => DecoRoofTiles.Cap,
        });

        /// <summary>Kachel der Strohdächer: beim alten ergraut und bemoost.</summary>
        private int StrawTile(int tile) => _kind != RoofKind.AgedThatch ? Tile(tile) : DecoRoofTiles.Tile(tile switch
        {
            Straw => DecoRoofTiles.AgedStraw, StrawEnds => DecoRoofTiles.AgedEnds, Fringe => DecoRoofTiles.AgedFringe, _ => DecoRoofTiles.AgedUnder,
        });

        /// <summary>
        /// Bambus: halbe Rohre die Schräge hinab, Rinne an Rinne, quer mit zwei Stangen je Block festgebunden; an der Traufe sieht man die
        /// hohlen Enden, auf First und Grat liegt ein dickes Rohr.
        /// </summary>
        private void BambooCover(RoofPlane p)
        {
            const float eave = 2.8f, over = 1.3f, top = 1.75f;
            var (from, to) = Span(p, eave);
            var cuts = Cuts(p, over, 1);
            int culm = DecoRoofTiles.Tile(DecoRoofTiles.Culm), end = DecoRoofTiles.Tile(DecoRoofTiles.CulmEnd), under = DecoRoofTiles.Tile(DecoRoofTiles.CulmUnder);
            Underside(p, cuts, from, to, under, culm, end, culm);
            (float D, float M)[] half = [(0.1f, 0.15f), (0.7f, 1.1f), (2, 1.55f), (3.3f, 1.1f), (3.9f, 0.15f)];
            for (float u = -4; u < 20; u += 4)
            {
                RoofPoint P(float du, float a, float m) => new(u + du, a, m, (u + du) / 16, -a * Run);
                for (int i = 0; i + 1 < half.Length; i++)
                    Add(p, cuts, culm, P(half[i].D, from, half[i].M), P(half[i + 1].D, from, half[i + 1].M), P(half[i + 1].D, to, half[i + 1].M), P(half[i].D, to, half[i].M));
                Add(p, cuts, under, P(-0.1f, from, 0.15f), P(0.1f, from, 0.15f), P(0.1f, to, 0.15f), P(-0.1f, to, 0.15f)); // Fuge zum Nachbarrohr
                if (!Eaves(p)) continue;
                RoofPoint E(float du, float m) => new(u + du, from, m, 0.5f + (du - 2) * 0.2f, 0.75f - (m - 0.15f) * 0.2f);
                Add(p, cuts, end, E(0.1f, 0.15f), E(3.9f, 0.15f), E(3.3f, 1.1f), E(2, 1.55f), E(0.7f, 1.1f));
            }
            if (Eaves(p)) Strip(p, cuts, under, from, Deck, from, 0.15f, 0, 0.9f); // Kante unter den Rohrenden
            // Die Querstangen liegen alle acht Pixel, über die Blockgrenze weg
            foreach (float a in (float[])[3, 11, 19])
            {
                const float wide = 0.9f, low = 1.35f, high = 2.05f;
                if (a <= MathF.Max(from, 0) || a + wide >= to) continue;
                RoofPoint L(float u, float at, float m, float s) => new(u, at, m, s, u / 16); // Maserung die Stange entlang
                Add(p, cuts, culm, L(-4, a, low, 0), L(20, a, low, 0), L(20, a, high, 0.08f), L(-4, a, high, 0.08f));
                Add(p, cuts, culm, L(-4, a, high, 0.08f), L(20, a, high, 0.08f), L(20, a + wide, high, 0.17f), L(-4, a + wide, high, 0.17f));
                Add(p, cuts, culm, L(-4, a + wide, high, 0.17f), L(20, a + wide, high, 0.17f), L(20, a + wide, low, 0.25f), L(-4, a + wide, low, 0.25f));
            }
            Borders(p, cuts, from, to, top, over, culm, end);
            Gables(p, culm, culm, 0.5f, 1.1f);
            Caps(p, culm, end, over + 0.8f, eave + 0.3f, 0.4f, [(2.6f, 1.2f), (2.3f, 2.4f), (1.2f, 3.0f), (0, 3.15f)], collars: true);
            SnowCoat(p, eave, over);
        }
    }
}
