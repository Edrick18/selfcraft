using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Deckung der Bretterdächer (<see cref="Roofs.IsWooden"/>).</summary>
public static partial class Models
{
    private sealed partial class RoofBuilder
    {
        /// <summary>Höhe der Deckbretter über der Ebene der Form; Ortgang und Kappe richten sich danach.</summary>
        private const float BoardTop = 1.5f;

        /// <summary>
        /// Deckelschalung: eine Lage Bretter die Schräge hinab, über jeder Fuge ein breites Deckbrett. Die Fugen liegen spiegelgleich im Block, so
        /// treffen sich die Bretter an Grat und Kehle. Darunter Sparren, auf First und Grat zwei Bretter im Winkel, alles aus demselben Holz.
        /// </summary>
        private void BoardCover(RoofPlane p)
        {
            const float eave = 3, over = 1.4f, low = 0.55f, half = 2.4f;
            int wood = Roofs.WoodOf(_kind), boards = WareTiles.RoofBoards(wood), planks = BuildBlocks.PlanksTile(wood), end = BuildBlocks.EndTile(wood, 1);
            var (from, to) = Span(p, eave);
            var cuts = Cuts(p, over, 1);
            Underside(p, cuts, from, to, planks, planks, end, planks);
            Flat(p, cuts, boards, from, to, low);
            if (Eaves(p)) Strip(p, cuts, end, from, Deck, from, low, 0, 0.9f);
            foreach (float u in (float[])[-4, 4, 12, 20])
            {
                // Das Bild eines Deckbretts ist die Mitte eines Bretts der Kachel, jedes zweite Mal das andere
                float s = (u is -4 or 12 ? 0.25f : 0.75f) - u / 16;
                RoofPoint P(float du, float a, float m, float side = 0) => new(u + du, a, m, (u + du + side) / 16 + s, -a * Run);
                Add(p, cuts, boards, P(-half, from, BoardTop), P(half, from, BoardTop), P(half, to, BoardTop), P(-half, to, BoardTop));
                Add(p, cuts, planks, P(-half, to, low, -1), P(-half, from, low, -1), P(-half, from, BoardTop), P(-half, to, BoardTop));
                Add(p, cuts, planks, P(half, from, low, 1), P(half, to, low, 1), P(half, to, BoardTop), P(half, from, BoardTop));
                if (Eaves(p)) Add(p, cuts, end, P(-half, from, low), P(half, from, low), P(half, from, BoardTop), P(-half, from, BoardTop));
            }
            Borders(p, cuts, from, to, BoardTop + 0.2f, over, planks, end);
            Gables(p, planks, planks, 0.5f, 1.1f);
            Caps(p, boards, end, over + 0.9f, eave + 0.4f, 0.3f, [(3.6f, BoardTop), (3.6f, 2.3f), (0, 2.5f)]);
            SnowCoat(p, eave, over);
        }
    }
}
