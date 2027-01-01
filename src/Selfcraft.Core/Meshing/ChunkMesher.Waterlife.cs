using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

// Wasserwelt: Pflanzen und Tiere am Grund (Waterlife); das Wasser um sie zeichnet der Mesher danach wie in jedem Wasserblock
public static partial class ChunkMesher
{
    /// <summary>
    /// Aus der Ferne (<see cref="FarFrom"/>) nicht mehr zu sehen: was mindestens vier Blöcke unter der Wasserfläche steht. Unter Wasser reicht der
    /// Blick nicht so weit, und von oben verschluckt ihn das Wasser. Blätterdach, Seerosen und flache Riffe bleiben.
    /// </summary>
    private static bool TooDeepFar(ushort[] blocks, int x, int y, int z) => BlockRegistry.IsLiquid(blocks[I(x, y + 4, z)]);

    private static void AddWaterlife(MeshData m, LightRegion region, int x, int y, int z, ushort id, ChunkPos pos, in TideCorners tides = default)
    {
        if (Waterlife.Clings(id))
        {
            AddClinging(m, region, x, y, z, id, pos);
            return;
        }
        var blocks = region.Blocks;
        bool tall = Waterlife.IsTall(id);
        ushort above = blocks[I(x, y + 1, z)];
        // hohe Pflanzen stehen in jedem Block ihrer Säule an derselben Stelle: Die Abwandlung hängt dort nicht von der Höhe ab
        ulong h = Gen.Hashing.Hash(0xd3, pos.X * S + x, tall ? 0 : pos.Y * S + y, pos.Z * S + z);
        var end = tall && above == id ? WaterlifeEnd.Continues : !BlockRegistry.IsLiquid(above) ? WaterlifeEnd.Surface
            : tall && !BlockRegistry.IsLiquid(blocks[I(x, y + 2, z)]) ? WaterlifeEnd.Canopy : WaterlifeEnd.Free;
        int first = m.VertexCount;
        Models.Emit(m, Models.WaterlifeForm(id, (int)(h % (ulong)Models.VariantsOf(id)), end), x, y, z, ModelLight(region, x, y, z));
        if (id is BlockIds.TubeWorms or BlockIds.SeaPen)
            for (int i = first; i < m.VertexCount; i++) m.BlockLight[i] = MathF.Max(m.BlockLight[i], Waterlife.Glimmer(id, (int)m.Layers[i]));
        if (!Waterlife.Sways(id)) return;
        // Der Ausschlag wächst im untersten Block vom Fuß zur Oberkante; darüber schwingt alles gleich weit, sonst risse die Säule an den Blockgrenzen
        bool foot = blocks[I(x, y - 1, z)] != id;
        int stream = Waterlife.StreamOf(id);
        int sway = stream < 0 && !tides.Still && IsTidal(blocks, x, y, z, id, pos.Y * S + y) && tides.At(x + 0.5, z + 0.5).Share > 0.4
            ? foot && BlockRegistry.IsOpaque(blocks[I(x, y - 1, z)]) ? Waterlife.SwayLies : Waterlife.SwaySinks : stream;
        for (int i = first; i < m.VertexCount; i++) m.Tints[i] = Waterlife.Sway(sway, foot ? m.Positions[i * 3 + 1] - y : 1);
        if (stream >= 0) AddBank(m, region, x, y, z, stream, h, stones: true);
    }

    /// <summary>Froschlöffel, Seggen und was auf dem Wasser liegt: der Block über der Fläche; im Wasser reicht der Fuß einen Block tiefer.</summary>
    private static void AddAfloat(MeshData m, LightRegion region, int x, int y, int z, ushort id, ChunkPos pos)
    {
        ulong h = Gen.Hashing.Hash(0xd4, pos.X * S + x, pos.Y * S + y, pos.Z * S + z);
        var end = BlockRegistry.IsOpaque(region.Blocks[I(x, y - 1, z)]) ? WaterlifeEnd.Free : WaterlifeEnd.Surface;
        Models.Emit(m, Models.WaterlifeForm(id, (int)(h % (ulong)Models.VariantsOf(id)), end), x, y, z, ModelLight(region, x, y, z));
    }

    /// <summary>Die Flächen, an denen etwas haften kann, in der Reihenfolge von <see cref="Models.EmitClinging"/>: Boden, Decke, −X, +X, −Z, +Z.</summary>
    private static readonly (int X, int Y, int Z)[] Backs = [(0, -1, 0), (0, 1, 0), (-1, 0, 0), (1, 0, 0), (0, 0, -1), (0, 0, 1)];

    /// <summary>
    /// Haftendes: bewächst eine oder, in jedem zweiten Winkel, zwei der festen Flächen ringsum, jede mit einer anderen Abwandlung. So genügt eine Kennung für Grund, Wand und
    /// Überhang, und in Winkeln schließt sich der Bewuchs.
    /// </summary>
    private static void AddClinging(MeshData m, LightRegion region, int x, int y, int z, ushort id, ChunkPos pos)
    {
        ulong h = Gen.Hashing.Hash(0xd3, pos.X * S + x, pos.Y * S + y, pos.Z * S + z);
        int from = (int)(h % 6), grown = 0, most = (h >> 20 & 1) == 0 ? 1 : 2;
        for (int k = 0; k < 6 && grown < most; k++)
        {
            int wall = (from + k) % 6;
            var (dx, dy, dz) = Backs[wall];
            if (BlockRegistry.IsOpaque(region.Blocks[I(x + dx, y + dy, z + dz)])) Grow(wall, Gen.Hashing.Mix(h + (ulong)wall));
        }
        if (grown == 0) Grow(0, h);

        void Grow(int wall, ulong turn)
        {
            grown++;
            int first = m.VertexCount;
            Models.EmitClinging(m, Models.WaterlifeForm(id, (int)(turn % (ulong)Models.VariantsOf(id)), WaterlifeEnd.Free), wall, x, y, z, ModelLight(region, x, y, z));
            if (!Waterlife.Sways(id)) return;
            var (dx, dy, dz) = Backs[wall];
            float back = 0.5f + 0.5f * (dx + dy + dz); // wo die Fläche liegt, auf ihrer Achse
            int axis = dx != 0 ? 0 : dy != 0 ? 1 : 2, at = axis == 0 ? x : axis == 1 ? y : z;
            for (int i = first; i < m.VertexCount; i++) m.Tints[i] = Waterlife.Sway(-1, MathF.Abs(m.Positions[i * 3 + axis] - at - back));
        }
    }

    /// <summary>
    /// Am Ufer eines Flusses: An Erde hängen dicht unter der Grasnarbe Wurzeln herab, an Stein sitzt neben Wasserpflanzen Moos
    /// (<paramref name="stones"/>).
    /// </summary>
    private static void AddBank(MeshData m, LightRegion region, int x, int y, int z, int stream, ulong h, bool stones)
    {
        for (int wall = 2; wall < 6; wall++)
        {
            var (dx, _, dz) = Backs[wall];
            ushort side = region.Blocks[I(x + dx, y, z + dz)];
            if (!BlockRegistry.IsOpaque(side)) continue;
            bool earth = Soil.IsDirt(side) || Soil.IsGrass(side);
            if (earth ? (h >> wall & 3) == 0 || BlockRegistry.IsOpaque(region.Blocks[I(x + dx, y + 2, z + dz)]) : !stones) continue;
            int first = m.VertexCount;
            var form = Models.BankGrowth(earth, (int)((h >> wall * 3) % Models.WaterlifeVariants));
            if (earth) Models.EmitHanging(m, form, wall, x, y, z, ModelLight(region, x, y, z));
            else Models.EmitClinging(m, form, wall, x, y, z, ModelLight(region, x, y, z));
            for (int i = first; i < m.VertexCount; i++)
                m.Tints[i] = Waterlife.Sway(stream, 0.7f * MathF.Abs(dx != 0 ? m.Positions[i * 3] - x - (dx > 0 ? 1 : 0) : m.Positions[i * 3 + 2] - z - (dz > 0 ? 1 : 0)));
        }
    }

    /// <summary>Der oberste Block eines Flusses: Hier reichen die Wurzeln der Uferpflanzen ins Wasser, in Büscheln und nicht überall.</summary>
    private static void AddRiverEdge(MeshData m, LightRegion region, int x, int y, int z, ushort id, ChunkPos pos)
    {
        int wx = pos.X * S + x, wz = pos.Z * S + z;
        if (BlockRegistry.IsLiquid(region.Blocks[I(x, y + 1, z)]) || Gen.Hashing.Unit(0xd5, wx >> 2, 0, wz >> 2) < 0.4) return;
        AddBank(m, region, x, y, z, Streams.IndexOf(id), Gen.Hashing.Hash(0xd3, wx, pos.Y * S + y, wz), stones: false);
    }

    /// <summary>
    /// Übergang am Grund der Gewässer: Liegt neben dieser Oberseite unter Wasser Sand, wehen seine Flecken herüber, neben Kies liegen einzelne Steine
    /// darauf. So stoßen Sand, Kies, Erde und Fels nicht in geraden Kanten aneinander. 0: nichts.
    /// </summary>
    private static int DriftAt(ushort[] blocks, int x, int y, int z, ushort id)
    {
        if (!BlockRegistry.IsLiquid(blocks[I(x, y + 1, z)]) || !(BlockIds.IsLandCover(id) || Soil.IsDirt(id) || BlockRegistry.IsRock(id) || Waterlife.IsReefRock(id))) return 0;
        bool sand = MoreSands.IsSand(id), gravel = MoreSands.IsGravel(id), sandy = false, pebbly = false;
        for (int wall = 2; wall < 6; wall++)
        {
            var (dx, _, dz) = Backs[wall];
            ushort n = blocks[I(x + dx, y, z + dz)];
            if (!BlockRegistry.IsOpaque(n)) n = blocks[I(x + dx, y - 1, z + dz)];
            // die Flecken sind gelb und grau wie gewöhnlicher Sand und Kies: neben dunklen Sorten lägen sie falsch
            sandy |= n is BlockIds.Sand or BlockIds.StonySand || MoreSands.IsSand(n) && MoreSands.Pale(MoreSands.KindOf(MoreSands.RockOf(n)));
            pebbly |= MoreSands.IsGravel(n);
        }
        return sandy && !sand && id != BlockIds.StonySand ? Waterlife.Tile(Waterlife.TileSandDrift) : pebbly && !gravel ? Waterlife.Tile(Waterlife.TilePebbleDrift) : 0;
    }
}
