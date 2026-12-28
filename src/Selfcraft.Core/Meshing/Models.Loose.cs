using System;
using System.Collections.Generic;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Lose Funde am Boden (Steine, Feuerstein, Erzbrocken, Stöcke) in der Welt: kleine Haufen, die auf dem Grund liegen, je Stelle anders.
/// In der Hand und im Inventar gelten die Formen aus <see cref="PlantForm"/>.
/// </summary>
public static partial class Models
{
    /// <summary>So viele verschiedene Haufen gibt es je Fund.</summary>
    public const int LooseVariants = 12;

    /// <summary>Der Haufen im Symbol beim Anschauen: liegt bei jedem Fund dicht beieinander und füllt das Bild gut.</summary>
    internal const int LooseIconVariant = 5;

    private static readonly Dictionary<(ushort, int), IReadOnlyList<ModelBox>> LooseCache = new();

    /// <summary>Der Fund, wie er auf dem Boden liegt; <paramref name="variant"/> von 0 bis <see cref="LooseVariants"/> − 1.</summary>
    public static IReadOnlyList<ModelBox> Loose(ushort id, int variant)
    {
        lock (Lock)
        {
            if (LooseCache.TryGetValue((id, variant), out var cached)) return cached;
            var list = new List<ModelBox>();
            switch (id)
            {
                case BlockIds.LooseSticks: LooseTwigs(list, variant); break;
                case var _ when Content.Chemistry.ChemistryBlocks.IsLoose(id): ChemistryLoose(list, id, variant); break; // Paket Chemistry
                case BlockIds.LooseFlint: LooseLumps(list, id, variant, Pp(PlantParts.Flint), 2, 1.5f, 2.6f, 0.5f, 4); break;
                case BlockIds.LooseCopper: LooseLumps(list, id, variant, Pp(PlantParts.NuggetCopper), 2, 1.3f, 2.1f, 0.75f, 3, OreLumpScale); break;
                case BlockIds.LooseTin: LooseLumps(list, id, variant, Pp(PlantParts.NuggetTin), 2, 1.3f, 2.1f, 0.75f, 3, OreLumpScale); break;
                case BlockIds.LooseIron: LooseLumps(list, id, variant, Pp(PlantParts.NuggetIron), 2, 1.5f, 2.4f, 0.75f, 3, OreLumpScale); break;
                case Minerals.LooseMalachite: LooseLumps(list, id, variant, Minerals.Tile(Minerals.TileMalachiteLump), 2, 1.3f, 2.1f, 0.75f, 3, OreLumpScale); break;
                case Minerals.LooseLimonite: LooseLumps(list, id, variant, Minerals.Tile(Minerals.TileLimoniteLump), 2, 1.5f, 2.4f, 0.75f, 3, OreLumpScale); break;
                case Minerals.LooseLignite: LooseLumps(list, id, variant, Minerals.Tile(Minerals.TileLigniteLump), 3, 1.4f, 2.5f, 0.45f, 4, OreLumpScale); break;
                case Minerals.LooseZinc: LooseLumps(list, id, variant, Minerals.Tile(Minerals.TileZincLump), 2, 1.3f, 2.1f, 0.8f, 3, OreLumpScale); break;
                case Minerals.LooseBismuth: LooseLumps(list, id, variant, Minerals.Tile(Minerals.TileBismuthLump), 2, 1.2f, 2.2f, 0.65f, 4, OreLumpScale); break;
                case Minerals.LooseMagnetite: LooseLumps(list, id, variant, Minerals.Tile(Minerals.TileMagnetiteLump), 3, 1.3f, 2.2f, 0.95f, 3, OreLumpScale); break;
                case Minerals.LoosePyrite: LooseLumps(list, id, variant, Minerals.Tile2(Minerals.Tile2PyriteLump), 3, 1.2f, 2.0f, 0.95f, 3, OreLumpScale); break;
                case Minerals.LooseCerussite: LooseLumps(list, id, variant, Minerals.Tile2(Minerals.Tile2CerussiteLump), 2, 1.3f, 2.2f, 0.65f, 4, OreLumpScale); break;
                case Content.OreIds.LooseObsidian: LooseLumps(list, id, variant, BlockRegistry.Get(id).TileSide, 3, 1.4f, 2.4f, 0.7f, 5); break; // Paket Ores
                default:
                {
                    // Form des Gesteins: Schiefer und Tonstein brechen in flache Platten, Basalt in kantige Brocken, Konglomerat zerfällt in Kiesel
                    int rock = System.Array.IndexOf(BlockRegistry.StainedRocks, Rocks.RockOfLoose(id)), tile = BlockRegistry.WeatheredTile(rock, variant % BlockRegistry.MossVariants);
                    var (lumps, small, large, flat, chips) = Rocks.RockOfLoose(id) switch
                    {
                        BlockIds.Granite => (3, 1.5f, 2.6f, 0.8f, 2),
                        BlockIds.Sandstone => (3, 1.6f, 2.9f, 0.45f, 4),
                        BlockIds.Slate => (3, 1.7f, 3.0f, 0.26f, 4),
                        BlockIds.Basalt => (3, 1.4f, 2.4f, 0.85f, 3),
                        Rocks.Gneiss => (3, 1.6f, 2.8f, 0.55f, 3),
                        Rocks.Marble => (3, 1.4f, 2.5f, 0.75f, 3),
                        Rocks.Chalk => (4, 1.2f, 2.1f, 0.75f, 5),
                        Rocks.Conglomerate => (4, 1.2f, 2.2f, 0.85f, 6),
                        Rocks.Claystone => (4, 1.3f, 2.5f, 0.32f, 5),
                        Content.StoneRocks.Travertine => (3, 1.5f, 2.7f, 0.42f, 3),
                        Content.StoneRocks.Tuff => (4, 1.3f, 2.3f, 0.75f, 5),
                        _ => (3, 1.4f, 2.7f, 0.65f, 3),
                    };
                    LooseLumps(list, id, variant, tile, lumps, small, large, flat, chips);
                    break;
                }
            }
            return LooseCache[(id, variant)] = list;
        }
    }

    /// <summary>So viel größer als lose Steine und Feuerstein sind die Erzbrocken: Sie sollen im Gras auffallen (Entscheidung vom 26.12.2026).</summary>
    private const float OreLumpScale = 1.6f;

    /// <summary>
    /// Ein paar Brocken, je aus zwei gegeneinander gedrehten Stücken (dadurch kantig statt würfelig), und Splitter ringsum. <paramref name="scale"/>
    /// nimmt Brocken und Splitter mal; die Brocken rücken dann nur wenig weiter auseinander, sonst ragten sie aus ihrem Feld.
    /// </summary>
    private static void LooseLumps(List<ModelBox> list, ushort id, int variant, int tile, int lumps, float small, float large, float flat, int chips, float scale = 1)
    {
        int salt = 700 + id;
        float R(int k, float from, float to) => DetailRange(salt, variant, k, from, to);
        float turn = R(0, 0, 360);
        for (int i = 0; i < lumps; i++)
        {
            // rings um die Mitte, damit sich die Brocken nicht ineinander schieben
            float a = (turn + i * 360f / lumps + R(10 + i, -25, 25)) * MathF.PI / 180, away = R(20 + i, 2.4f, 4.2f) * (scale > 1 ? 1.08f : 1);
            float x = 8 + MathF.Cos(a) * away, z = 8 + MathF.Sin(a) * away, size = R(30 + i, small, large) * scale, high = size * flat, spin = R(40 + i, 0, 90);
            float y = high * 0.62f; // ein Stück im Boden
            list.Add(PC(x, y, z, size, high, size * 0.72f, tile, R(50 + i, -9, 9), spin, R(60 + i, -9, 9)));
            list.Add(PC(x + R(70 + i, -0.4f, 0.4f), y * 1.12f, z + R(80 + i, -0.4f, 0.4f), size * 0.8f, high * 0.86f, size * 0.78f, tile, R(90 + i, -14, 14), spin + 47, R(100 + i, -14, 14)));
        }
        for (int i = 0; i < chips; i++)
        {
            float size = R(110 + i, 0.45f, 0.9f) * scale;
            list.Add(PC(R(120 + i, 2, 14), size * 0.3f, R(130 + i, 2, 14), size, size * 0.42f, size * 0.7f, tile, R(140 + i, -12, 12), R(150 + i, 0, 180), 0));
        }
    }

    /// <summary>Vier bis fünf Stöcke, die kreuz und quer liegen, die oberen auf den unteren; Bruchstellen hell.</summary>
    private static void LooseTwigs(List<ModelBox> list, int variant)
    {
        const int salt = 699;
        float R(int k, float from, float to) => DetailRange(salt, variant, k, from, to);
        int count = 4 + variant % 2;
        for (int i = 0; i < count; i++)
        {
            float half = R(10 + i, 3.2f, 5.6f), thick = R(20 + i, 0.38f, 0.6f);
            list.Add(PC(8 + R(30 + i, -2.4f, 2.4f), thick * 0.8f + i * 0.55f, 8 + R(40 + i, -2.4f, 2.4f), half, thick, thick,
                BlockRegistry.TileLogSide, 0, R(50, 0, 180) + i * 180f / count + R(60 + i, -18, 18), R(70 + i, -4, 4), BlockRegistry.TileWoodEnd));
        }
    }
}
