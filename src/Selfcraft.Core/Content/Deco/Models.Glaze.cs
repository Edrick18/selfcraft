using System.Collections.Generic;
using System.Linq;
using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Körper des Teils „Glaze“ von Bauen und Deko: Fliesen, Quarzbrocken und Kristallgruppen, Quarzglas, rosa Tuch und Eimer, gefärbtes Leder.</summary>
public static partial class Models
{
    /// <summary>Form in der Hand, am Boden und im Fach; null für alles, was wie sein Block oder gar nicht zum Teil gehört.</summary>
    internal static IReadOnlyList<ModelBox>? GlazeForm(ushort id)
    {
        if (GlazeIds.IsCrystal(id)) return GlazeCluster(id); // wie die Quarzgruppen: eine Form auch für den Block
        if (GlazeIds.IsRawTile(id))
            return GlazePlates(id == GlazeIds.RawTileBlue ? BlockRegistry.TileClay : id == GlazeIds.RawTileRed ? BlockRegistry.TileRedClay : BlockRegistry.TileFireClayFace);
        if (GlazeIds.IsTileItem(id)) return GlazePlates(DecoPack.GlazeTile(GlazeTiles.Single + (id - GlazeIds.TileOrange)));
        if (id is GlazeIds.RoseQuartz or GlazeIds.SmokyQuartz)
            return GlazeQuartz(DecoPack.GlazeTile(id == GlazeIds.RoseQuartz ? GlazeTiles.RoseCrystal : GlazeTiles.SmokyCrystal), id == GlazeIds.RoseQuartz ? 0 : 1);
        if (id == GlazeIds.Amethyst) return GlazeQuartz(BlockRegistry.TileCrystalAmethyst, 1);
        if (id == GlazeIds.PinkLinen)
            return MfFit(MfLinenRoll(DecoPack.GlazeTile(GlazeTiles.PinkCloth), DecoPack.GlazeTile(GlazeTiles.PinkHem)), 10);
        if (id == GlazeIds.PinkBath) return DropForm(id);
        if (id == GlazeIds.PinkBucket) return BucketForm(id);
        if (GlazeIds.IsDyedLeather(id))
        {
            int tile = DecoPack.GlazeTile(GlazeTiles.Leather + (id - GlazeIds.LeatherFrom));
            return MfFit([.. MfLeather().Select(b => b with { Tile = tile })], 10);
        }
        return null;
    }

    /// <summary>Zwei Fliesen übereinander, die obere etwas verdreht.</summary>
    private static List<ModelBox> GlazePlates(int tile) => [MfB(-3.5f, 0, -3, 3.5f, 1, 3, tile)]; // eine Fliese, so groß wie in der Vorlage (7 × 6 × 1)

    /// <summary>Ein Büschel aus drei abgebrochenen Kristallen.</summary>
    private static List<ModelBox> GlazeQuartz(int tile, int variant)
    {
        float lean = variant == 0 ? 1 : -1;
        return MfFit(
        [
            MfR(-2.1f, -4.5f, -2.0f, 2.1f, 4.0f, 2.2f, tile, 0, 25, 7 * lean, 0, -4.5f, 0),
            MfR(-1.3f, 4.0f, -1.2f, 1.3f, 6.0f, 1.4f, tile, 0, 25, 7 * lean, 0, -4.5f, 0),
            MfR(1.4f, -4.5f, -0.4f, 4.2f, 1.4f, 2.4f, tile, 0, -18, -24, 1.4f, -4.5f, 0),
            MfR(-4.4f, -4.5f, -1.8f, -1.8f, 0.2f, 0.8f, tile, 12, 40, 26, -1.8f, -4.5f, 0),
        ], 10.5f);
    }

    /// <summary>Die Kristallgruppe als Block (Symbole, Vorschau); in der Welt zeichnet der Mesher ihre Abwandlungen (<see cref="Crystal"/>).</summary>
    internal static IReadOnlyList<ModelBox> GlazeCluster(ushort id)
    {
        int tile = DecoPack.CrystalTile(id);
        return [.. PfCrystals(false, GlazeIds.IsHangingCrystal(id)).Select(b => b.Tile == BlockRegistry.TileCrystalQuartz ? b with { Tile = tile } : b)];
    }

    /// <summary>Farbiges Glas als voller Block, nach seinen Nachbarn (<see cref="Glazing.Mask"/>).</summary>
    internal static List<ModelBox> GlazeCube(ushort id, int mask)
    {
        int k = System.Array.IndexOf(GlazeIds.Glasses, id);
        return GlassCube(mask, DecoPack.GlazeTile(GlazeTiles.Glass + 2 * k), DecoPack.GlazeTile(GlazeTiles.Glass + 2 * k + 1));
    }

    /// <summary>Fliesen in der Brenngrube: vier niedrige Stapel nebeneinander.</summary>
    private static IEnumerable<ModelBox> GlazeStack(int count, ushort id)
    {
        int tile = id == GlazeIds.RawTileBlue ? BlockRegistry.TileClay : id == GlazeIds.RawTileRed ? BlockRegistry.TileRedClay
            : id == GlazeIds.RawTileFire ? BlockRegistry.TileFireClayFace : DecoPack.GlazeTile(GlazeTiles.Single + (id - GlazeIds.TileOrange));
        for (int n = 0; n < count; n++)
        {
            float x = n % 2 == 0 ? -3.8f : 3.8f, z = n % 4 < 2 ? -3.3f : 3.3f, y = n / 4 * 0.95f;
            float off = (float)Gen.Hashing.Unit(5131, n, 0, 3) - 0.5f;
            yield return new ModelBox(x - 3.2f, y, z - 2.6f, x + 3.2f, y + 0.85f, z + 2.6f, tile, RotY: off * 9, Ox: x, Oy: y, Oz: z);
        }
    }
}
