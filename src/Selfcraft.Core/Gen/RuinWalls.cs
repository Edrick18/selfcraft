using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Was an den Wänden einer Ruine wächst und klebt (<see cref="Overlays"/>), deterministisch aus ihrer Startzahl: Moos und Flechten draußen, Schimmel drinnen, Rost unter den
/// alten Metallplatten, Putzreste und Papierfetzen in den jüngeren, Staub am Boden, und an ein, zwei Stellen hat jemand etwas an die Wand gekritzelt. Alles in Flecken:
/// Die meisten Wände bleiben, wie sie sind.
/// </summary>
internal static class RuinWalls
{
    /// <summary>Anteil der Flecken von 3 × 2 × 3 Blöcken, in denen etwas wächst, und wie viele Flächen darin es trägt.</summary>
    private const double Patches = 0.3, Grown = 0.62;

    /// <summary>Anteil der Flecken mit Putzresten drinnen, ab der Eisenzeit.</summary>
    private const double Plastered = 0.22;

    /// <summary>Höchstens so viele Kritzeleien.</summary>
    private const int MaxScribbles = 3;

    private static readonly string[] Written = ["tally", "tally", "tally_many", "text", "text_lines", "scrawl", "maze_small", "house", "face", "arrow", "cross", "grid", "sulfur", "mercury", "circle_small", "eye", "hand"];

    /// <param name="local">Weltkoordinaten zurück in den Plan: gedreht sieht dieselbe Ruine gleich aus.</param>
    /// <param name="open">Ist diese Stelle, die der Bau nicht belegt, freie Luft?</param>
    /// <param name="dry">Ohne Moos (<see cref="StructureDef.Dry"/>).</param>
    internal static Dictionary<BlockPos, ushort[]> Of(long seed, Epoch epoch, int groundY, IReadOnlyDictionary<BlockPos, ushort> blocks, System.Func<int, int, (int X, int Z)> local, System.Func<BlockPos, bool> open, bool dry = false)
    {
        var walls = new Dictionary<BlockPos, ushort[]>();
        // Dach über einer Stelle: das oberste Deckende je Säule
        var roofs = new Dictionary<(int, int), int>();
        foreach (var (p, id) in blocks)
            if (BlockRegistry.IsOpaque(id) && (!roofs.TryGetValue((p.X, p.Z), out int top) || p.Y > top)) roofs[(p.X, p.Z)] = p.Y;
        ushort At(BlockPos p) => blocks.GetValueOrDefault(p);
        bool Free(BlockPos p) => blocks.TryGetValue(p, out ushort id) ? id == BlockIds.Air : open(p);
        void Put(BlockPos p, int face, ushort entry)
        {
            if (!walls.TryGetValue(p, out var six)) walls[p] = six = new ushort[Overlays.Faces];
            if (six[face] == 0) six[face] = entry;
        }
        void Lay(string key, BlockPos p, int face, int hue = 0)
        {
            var look = Overlays.ByKey(key);
            var (variant, turn) = Overlays.Scatter(look, p, face);
            Put(p, face, Overlays.Entry(look.Image(0, 0, variant), turn, hue));
        }
        var spots = new List<(double Roll, BlockPos Pos, int Face)>();
        int plaster = Overlays.PlasterHue(Hashing.Unit(seed + 1201, 0, 0, 0) switch { < 0.6 => Dye.White, < 0.75 => Dye.Yellow, < 0.88 => Dye.Red, _ => Dye.Blue });
        foreach (var (p, id) in blocks.OrderBy(b => b.Key.Y).ThenBy(b => b.Key.X).ThenBy(b => b.Key.Z))
        {
            if (id == BlockIds.Air || !Overlays.Carries(id)) continue;
            var material = BlockRegistry.Get(id).Material;
            bool stone = material == BlockMaterial.Stone, wood = material == BlockMaterial.Wood;
            if (!stone && !wood) continue;
            for (int face = 0; face < Overlays.Faces; face++)
            {
                var (ox, oy, oz) = Overlays.Out(face);
                var front = p.Offset(ox, oy, oz);
                if (!Free(front)) continue;
                bool side = face is not (2 or 3), indoors = roofs.TryGetValue((front.X, front.Z), out int roof) && roof > front.Y, foot = side && !Free(front.Offset(0, -1, 0));
                var (lx, lz) = local(p.X, p.Z);
                int fx = lx, fy = p.Y - groundY, fz = lz;
                int salt = indoors ? 40 : 0;
                double patch = Hashing.Unit(seed + 1203 + salt, FloorDiv(fx, 3), FloorDiv(fy, 2), FloorDiv(fz, 3)), kind = Hashing.Unit(seed + 1204 + salt, FloorDiv(fx, 3), FloorDiv(fy, 2), FloorDiv(fz, 3));
                double roll = Hashing.Unit(seed + 1205 + face, fx, fy, fz), more = Hashing.Unit(seed + 1215 + face, fx, fy, fz);
                // Rost läuft unter Eisen herunter und sitzt darauf
                if (Corroded.Is(id) && Corroded.Block(Corroded.Copper) != id)
                {
                    if (roll < 0.7) Lay("rust", p, face);
                    continue;
                }
                if (side && At(p.Offset(0, 1, 0)) is var above && Corroded.Is(above) && above != Corroded.Block(Corroded.Copper))
                {
                    Lay("rust_drip", p, face);
                    continue;
                }
                if (side && Free(front.Offset(0, -1, 0)) && !Free(front.Offset(0, -2, 0)) && Overlays.TakesPaint(id)) spots.Add((Hashing.Unit(seed + 1230 + face, fx, fy, fz), p, face));
                if (patch < Patches * (epoch == Epoch.Stone ? 0.8 : 1) && roll < Grown)
                {
                    string? grown = indoors
                        ? kind < 0.5 ? (more < 0.3 ? "mold" : more < 0.7 ? "mold_spotty" : "mold_sparse") : kind < 0.72 ? (foot ? "moss_spotty" : "mold_sparse") : wood ? (side ? "dead_fungi" : null) : foot ? "grime_low" : side ? "grime" : null
                        : kind < 0.62 ? (more < (foot || face == 2 ? 0.45 : 0.14) ? "moss" : "moss_spotty") : wood ? (side ? "dead_fungi" : "moss_spotty")
                        : kind < 0.8 ? "lichen_grey" : kind < 0.9 ? "lichen_yellow" : "lichen_rust";
                    if (dry && grown is ("moss" or "moss_spotty")) grown = indoors || more > 0.25 ? null : "lichen_yellow";
                    if (grown is not null) Lay(grown, p, face);
                }
                else if (indoors && side && stone && epoch >= Epoch.Iron && Hashing.Unit(seed + 1206, FloorDiv(fx, 4), FloorDiv(fy, 3), FloorDiv(fz, 4)) < Plastered && roll < 0.8)
                    Lay(more < 0.4 ? "plaster_damaged" : more < 0.7 ? "plaster_crumbled" : more < 0.85 ? "plaster_cracked" : "plaster", p, face, plaster);
                else if (indoors && side && wood && epoch >= Epoch.Iron && roll < 0.05) Lay(more < 0.5 ? "paper_scraps" : "paper_torn", p, face);
                else if (indoors && face == 2 && roll < 0.14) Lay(more < 0.5 ? "dust_sparse" : more < 0.85 ? "dust_light" : "dust", p, face);
                else if (indoors && foot && roll < 0.1) Lay("grime_low", p, face);
            }
        }
        Scribble(seed, spots, walls, blocks, Free);
        return walls;
    }

    /// <summary>In Augenhöhe, mit freiem Boden davor; über Bewachsenes wird nicht geschrieben.</summary>
    private static void Scribble(long seed, List<(double Roll, BlockPos Pos, int Face)> spots, Dictionary<BlockPos, ushort[]> walls, IReadOnlyDictionary<BlockPos, ushort> blocks, System.Func<BlockPos, bool> free)
    {
        int count = (int)(Hashing.Unit(seed + 1240, 0, 0, 0) * (MaxScribbles + 1)), k = 0;
        int hue = Hashing.Unit(seed + 1241, 0, 0, 0) < 0.6 ? Overlays.Charcoal : Overlays.Chalk;
        foreach (var (_, pos, face) in spots.OrderBy(s => s.Roll).Take(24))
        {
            if (k >= count) break;
            var look = Overlays.ByKey(Written[(int)(Hashing.Unit(seed + 1242, k, 0, 0) * Written.Length)]);
            var (ox, oy, oz) = Overlays.Out(face);
            var cells = Overlays.Layout(look, pos, face, 0, hue).ToList();
            if (!cells.TrueForAll(c => blocks.TryGetValue(c.Pos, out ushort id) && Overlays.TakesPaint(id) && free(c.Pos.Offset(ox, oy, oz)) && (!walls.TryGetValue(c.Pos, out var six) || six[face] == 0))) continue;
            foreach (var (at, entry) in cells)
            {
                if (!walls.TryGetValue(at, out var six)) walls[at] = six = new ushort[Overlays.Faces];
                six[face] = entry;
            }
            k++;
        }
    }

    private static int FloorDiv(int a, int b) => (int)System.Math.Floor((double)a / b);

    /// <summary>Trägt ein, was davon in diesen Chunk fällt und dort noch Halt findet.</summary>
    internal static void Apply(Chunk chunk, Dictionary<BlockPos, ushort[]> walls)
    {
        const int s = WorldConstants.ChunkSize;
        var o = chunk.Pos.Origin;
        var own = new Dictionary<int, ushort[]>();
        foreach (var (p, six) in walls)
        {
            int x = p.X - o.X, y = p.Y - o.Y, z = p.Z - o.Z;
            if ((uint)x >= s || (uint)y >= s || (uint)z >= s) continue;
            ushort id = chunk.Get(x, y, z);
            if (System.Array.TrueForAll(six, e => e == 0 || Overlays.Holds(id, e))) own[Chunk.Index(x, y, z)] = six;
        }
        chunk.AddOverlays(own);
    }
}
