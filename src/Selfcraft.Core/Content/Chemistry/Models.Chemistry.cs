using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Chemistry;
using Selfcraft.Core.Content.Riding;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Körper der Gegenstände des Pakets Chemistry: Häute im Umriss des Rohfells (<c>MfHide</c>), Leder wie das gewöhnliche, Pulver als Haufen,
/// Zerstoßenes als Grus, Brocken als Klumpen, die festen Satteltaschen wie die einfachen mit robustem Leder. Flüssigkeiten und Eimer baut
/// <c>Models.FormsVessel.cs</c>.
/// </summary>
public static partial class Models
{
    /// <summary>Körper eines Gegenstands des Pakets, mit den Kacheln ab <paramref name="first"/>; null für alles andere.</summary>
    public static IReadOnlyList<ModelBox>? ChemistryForm(ushort id, int first)
    {
        int T(int k) => first + k;
        List<ModelBox> Hide(int fur, int flesh) => MfFit(MfHide(T(fur), T(flesh)), 11.5f);
        List<ModelBox> Heap(int seed, int tile)
        {
            var l = new List<ModelBox>();
            MfHeap(l, seed, 0, 0, 0, 4.6f, 4, T(tile));
            return MfFit(l, 10);
        }
        List<ModelBox> Grit(int seed, int tile)
        {
            var l = new List<ModelBox>();
            MfRubble(l, seed, T(tile));
            return MfFit(l, 10);
        }
        List<ModelBox> Chunk(int seed, int tile)
        {
            var l = new List<ModelBox>();
            MfLump(l, seed, 0, 0, 0, 3.6f, 2.8f, 3.3f, 5, T(tile), spread: 1.3f);
            MfLump(l, seed + 1, 3.4f, -1.2f, 1.6f, 1.6f, 1.3f, 1.5f, 2, T(tile));
            return MfFit(l, 9.5f);
        }
        switch (id)
        {
            case ChemistryItems.SturdyLeather:
                return MfFit([.. MfLeather().Select(b => b with { Tile = T(ChemistryTiles.SturdyLeather) })], 10);
            case ChemistryItems.ChromeHide: return Hide(ChemistryTiles.ChromeHide, ChemistryTiles.ChromeHide);
            case ChemistryItems.SaltedHide: return Hide(ChemistryTiles.SaltedFur, ChemistryTiles.SaltedFlesh);
            case ChemistryItems.OiledHide: return Hide(ChemistryTiles.OiledFur, ChemistryTiles.OiledFlesh);
            case ChemistryItems.Pelt: return Hide(ChemistryTiles.PeltFur, ChemistryTiles.PeltFlesh);
            case ChemistryItems.SulfurPowder: return Heap(611, ChemistryTiles.SulfurPowder);
            case ChemistryItems.BoraxPowder: return Heap(612, ChemistryTiles.BoraxPowder);
            case ChemistryItems.CrushedChromite: return Grit(613, ChemistryTiles.CrushedChromite);
            case ChemistryItems.CrushedAlum: return Grit(614, ChemistryTiles.CrushedAlum);
            case ChemistryItems.Borax or ChemistryBlocks.LooseBorax: return Chunk(615, ChemistryTiles.BoraxLump);
            case ChemistryItems.Alum or ChemistryBlocks.LooseAlum: return Chunk(617, ChemistryTiles.AlumLump);
            case ChemistryItems.SturdySaddlebags:
            {
                int tack = ContentPacks.Of(ContentId.Riding).FirstTile + TrapTextures.Count;
                return Tacks.Form(Tacks.Saddlebags, tack)!.Select(b => b.Tile == tack + Tacks.Leather ? b with { Tile = T(ChemistryTiles.SturdyLeather) } : b).ToList();
            }
            default: return null;
        }
    }

    /// <summary>Lose Borax- und Alaunbrocken am Boden (<see cref="Loose"/>).</summary>
    private static void ChemistryLoose(List<ModelBox> list, ushort id, int variant)
    {
        int tile = ContentPacks.Of(ContentId.Chemistry).FirstTile + (id == ChemistryBlocks.LooseBorax ? ChemistryTiles.BoraxLump : ChemistryTiles.AlumLump);
        LooseLumps(list, id, variant, tile, 3, 1.3f, 2.2f, 0.8f, 4, OreLumpScale);
    }
}
