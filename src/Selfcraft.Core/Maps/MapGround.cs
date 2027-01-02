using Selfcraft.Core.World;

namespace Selfcraft.Core.Maps;

/// <summary>Was eine Stelle auf der Karte ist; danach richten sich die Zeichen auf dem Pergament. Höchstens 16.</summary>
public enum MapKind : byte
{
    Unknown, // noch nicht erkundet
    Land,
    Water,
    Leafy,   // Laubwald
    Needles, // Nadelwald
    Snow,    // Schnee, Firn und Eis
    Sand,
    Rock,
    Field,   // Acker
    Built,   // Gebautes: Bretter, Mauern, Maschinen
}

/// <summary>
/// Eine Säule der Karte. <paramref name="Block"/>: was man von oben sieht (mit <see cref="MapGround.Snowy"/>, wenn Schnee darauf liegt).
/// <paramref name="Top"/>: seine Höhe. <paramref name="Ground"/>: der Boden darunter, also unter der Krone eines Baums oder der Grund eines
/// Gewässers; sonst gleich <paramref name="Top"/>.
/// </summary>
public readonly record struct MapColumn(int Block, byte Top, byte Ground);

/// <summary>Sucht zu jeder Säule den obersten sichtbaren Block. Was man auf einer Karte nicht sähe (Halme, lose Steine, Fackeln), zählt nicht.</summary>
public static class MapGround
{
    /// <summary>Auf dem Block liegt Schnee.</summary>
    public const int Snowy = 0x10000; // über allen Kennungen (ushort): Blöcke gibt es auch ab 32768

    /// <summary>Als was ein Block von oben zählt.</summary>
    internal enum Seen : byte { Nothing, Solid, Tree, Liquid, Snow }

    private static readonly Seen[] Kinds = BuildKinds();

    internal static Seen SeenAs(ushort id) => Kinds[id];

    private static Seen[] BuildKinds()
    {
        var kinds = new Seen[ushort.MaxValue + 1];
        for (int i = 0; i < kinds.Length; i++)
        {
            ushort id = (ushort)i;
            if (!BlockRegistry.Exists(id)) continue;
            var def = BlockRegistry.Get(id);
            // Ruinen-Zierat zählt nie: seine Kennungen (ab 34000) trügen sonst das Bit <see cref="Snowy"/>
            kinds[i] = Clutter.Is(id) ? Seen.Nothing
                : SnowLayers.Is(id) ? Seen.Snow
                : BlockRegistry.IsLiquid(id) ? Seen.Liquid
                : def.Material == BlockMaterial.Leaves || Trees.IsLog(id) ? Seen.Tree
                : id >= BlockIds.DetailFrom && id < BlockIds.DetailFrom + BlockIds.DetailCount && !BlockIds.IsErratic(id) || BlockIds.IsRubble(id) || DeadWood.IsFallen(id) || DeadWood.IsStump(id) ? Seen.Nothing // Geröll, Reisig, Stümpfe
                : def.Render is RenderKind.Invisible or RenderKind.Plant or RenderKind.Pebble or RenderKind.Torch or RenderKind.Workpiece ? Seen.Nothing
                : def.Render == RenderKind.Model && def.Material is BlockMaterial.None or BlockMaterial.Plant ? Seen.Nothing
                : Seen.Solid;
        }
        return kinds;
    }

    /// <summary>
    /// Alle Säulen eines Chunks (Index z × 32 + x), Lage für Lage von oben gelesen. <paramref name="layers"/>: die acht Chunks der Säule von
    /// unten nach oben. Lagen aus lauter Luft kosten fast nichts, nach dem Boden der letzten Säule ist Schluss.
    /// </summary>
    public static void Read(ReadOnlySpan<Chunk?> layers, Span<MapColumn> into)
    {
        const int s = WorldConstants.ChunkSize, area = s * s;
        into[..area].Clear();
        Span<Seen> found = stackalloc Seen[area]; // Nothing: noch nichts gesehen; Tree, Liquid: der Boden darunter fehlt; Solid: fertig
        Span<bool> snowy = stackalloc bool[area];
        found.Clear();
        snowy.Clear();
        Span<ushort> same = stackalloc ushort[area];
        int open = area;
        for (int cy = layers.Length - 1; cy >= 0 && open > 0; cy--)
        {
            if (layers[cy] is not { } chunk) continue;
            var blocks = chunk.Blocks;
            if (blocks.IsEmpty)
            {
                if (Kinds[chunk.UniformBlock] == Seen.Nothing) continue;
                same.Fill(chunk.UniformBlock);
            }
            for (int y = s - 1; y >= 0 && open > 0; y--)
            {
                var layer = blocks.IsEmpty ? same : blocks.Slice(y * area, area);
                int first = layer.IndexOfAnyExcept(BlockIds.Air);
                if (first < 0) continue;
                byte height = (byte)(cy * s + y);
                for (int i = first; i < area; i++)
                {
                    var before = found[i];
                    if (before == Seen.Solid) continue;
                    ushort id = layer[i];
                    if (id == BlockIds.Air) continue;
                    var here = Kinds[id];
                    if (here == Seen.Nothing) continue;
                    if (before != Seen.Nothing)
                    {
                        // unter der Krone zählt auch eine Wasserfläche als Boden, unter Wasser nur fester Grund
                        if (here != Seen.Solid && (here != Seen.Liquid || before != Seen.Tree)) continue;
                        into[i] = into[i] with { Ground = height };
                    }
                    else if (here == Seen.Snow)
                    {
                        snowy[i] = true; // die dünne Schicht zählt nicht als Höhe
                        continue;
                    }
                    else
                    {
                        into[i] = new MapColumn(id | (snowy[i] ? Snowy : 0), height, here == Seen.Solid ? height : (byte)0);
                        if (here != Seen.Solid)
                        {
                            found[i] = here;
                            continue;
                        }
                    }
                    found[i] = Seen.Solid;
                    open--;
                }
            }
        }
    }

    /// <summary>Legt die Tabellen an, damit der erste Chunk im Spiel nicht darauf wartet.</summary>
    internal static void Prepare() => _ = Classes[0];

    // ---------------- Art einer Stelle ----------------

    private static readonly MapKind[] Classes = BuildClasses();

    private static MapKind[] BuildClasses()
    {
        var classes = new MapKind[ushort.MaxValue + 1];
        for (int i = 0; i <= ushort.MaxValue; i++)
        {
            ushort id = (ushort)i;
            if (BlockRegistry.Exists(id)) classes[i] = Classify(id, BlockRegistry.Get(id));
        }
        return classes;
    }

    private static MapKind Classify(ushort id, BlockDef def)
    {
        if (BlockRegistry.IsLiquid(id)) return MapKind.Water;
        if (Kinds[id] == Seen.Tree)
            return Trees.DefOf(id)?.Log is BlockIds.PineLog or BlockIds.LarchLog or BlockIds.BaldCypressLog or BlockIds.MedCypressLog or BlockIds.RedwoodLog
                ? MapKind.Needles
                : MapKind.Leafy;
        if (id is BlockIds.Firn or BlockIds.Ice or BlockIds.SnowyIce or >= BlockIds.IceFloe and < BlockIds.IceFloeEnd) return MapKind.Snow;
        if (Falling.IsLoose(id)) return MapKind.Sand;
        if (Soil.IsFarmland(id)) return MapKind.Field;
        if (BlockRegistry.IsRock(id) || Ores.Of(id) is not null || Content.GradedOres.BaseOf(id) is Minerals.ZincOre or Minerals.BismuthOre or Minerals.ChromiteOre
            || id is Minerals.SulfurCrust or Minerals.LigniteOre or Minerals.AnthraciteOre || id is BlockIds.Bedrock or BlockIds.FlintVein or BlockIds.Quartz
            || BlockIds.IsErratic(id) || id == BlockIds.Air || Content.RelicIds.IsFossil(id)) return MapKind.Rock;
        return def.Material == BlockMaterial.Soil && def.Render == RenderKind.Opaque && !IsEarthenWall(id) ? MapKind.Land : MapKind.Built;
    }

    private static bool IsEarthenWall(ushort id) =>
        id is BlockIds.Cob or BlockIds.MudBrickDark or BlockIds.DaubWattleRaw or BlockIds.DaubWattleCracked or BlockIds.CharcoalPile || Charring.IsCoal(id) || Earthen.Is(id) || Content.GardenIds.Is(id) || Content.LeisureIds.Is(id) || Content.KilnIds.Is(id) || Content.HearthIds.IsStove(id) || Content.MusicIds.Is(id) || Content.PantryIds.IsGear(id) || Content.DyeingIds.IsWork(id) || Content.PreserveIds.Is(id) || Content.PipeIds.Is(id) || Content.GameIds.Is(id);

    /// <summary>Art einer Säule. Schnee auf offenem Land macht es weiß; ein verschneiter Wald bleibt Wald, ein verschneites Dach ein Dach.</summary>
    public static MapKind KindOf(int block)
    {
        var kind = Classes[block & ushort.MaxValue];
        return (block & Snowy) != 0 && kind is not (MapKind.Leafy or MapKind.Needles or MapKind.Built) ? MapKind.Snow : kind;
    }
}
