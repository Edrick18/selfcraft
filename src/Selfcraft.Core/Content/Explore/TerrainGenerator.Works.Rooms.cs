using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Explore;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

// Wie Bergwerk, Katakomben und Keller eingerichtet sind. Von jeder Öffnung bis zur Raummitte bleibt der Boden frei (WorkHall.Lanes); alles andere steht daneben.
public sealed partial class TerrainGenerator
{
    /// <summary>Stellt Dinge in einen Raum: an die Wand, auf den Boden, unter die Decke, jedes nur auf freien Platz.</summary>
    private sealed class Fitter(Works w, WorkHall h)
    {
        /// <summary>Rücken eines Stücks je Blickrichtung (0 Norden, im Uhrzeigersinn).</summary>
        private static readonly (int X, int Z)[] Back = [(0, -1), (1, 0), (0, 1), (-1, 0)];

        public bool Free(int x, int y, int z) =>
            w.B.IsOpen(x, y, z) && w.B.Get(x, y, z) is BlockIds.Air or BlockIds.Water && w.B.IsOpen(x, y, z) && !h.Taken.Contains((x, y, z));

        /// <summary>Wo die Ebene unter Wasser steht, steht alles auf Podesten aus Bohlen, einen Block höher.</summary>
        private readonly bool _wet = Wet(w, h);

        private int Base => h.Y + (_wet ? 1 : 0);

        /// <summary>Podest unter einem Stück, wo der Boden unter Wasser steht.</summary>
        private void Raise(int x, int z)
        {
            if (_wet && Free(x, h.Y, z)) Set(x, h.Y, z, w.Rng.Next(2) == 0 ? JoineryIds.AgedPlanks : JoineryIds.VeryAgedPlanks);
        }

        private bool Stands(int x, int y, int z) => _wet && y == h.Y + 1 ? Free(x, h.Y, z) || BlockRegistry.IsOpaque(w.B.Get(x, h.Y, z)) : w.B.Get(x, y - 1, z) is var under && under != BlockIds.Air && under != BlockIds.Water && under != ExploreIds.BrittleFloor;

        private bool Wall(int x, int y, int z, int facing) => !w.B.IsOpen(x + Back[facing].X, y, z + Back[facing].Z);

        private List<(int X, int Z)> Cells()
        {
            var cells = new List<(int X, int Z)>();
            for (int z = h.Z - h.HZ; z <= h.Z + h.HZ; z++)
            for (int x = h.X - h.HX; x <= h.X + h.HX; x++) cells.Add((x, z));
            for (int i = cells.Count - 1; i > 0; i--)
            {
                int j = w.Rng.Next(i + 1);
                (cells[i], cells[j]) = (cells[j], cells[i]);
            }
            return cells;
        }

        private void Set(int x, int y, int z, ushort id)
        {
            w.B.Set(x, y, z, id);
            h.Taken.Add((x, y, z));
        }

        /// <summary>Setzt das Stück hierhin, wenn es samt allem, worein es ragt, Platz hat.</summary>
        public bool TryPiece(int x, int y, int z, ushort id)
        {
            if (!Free(x, y, z)) return false;
            foreach (var (dx, dy, dz) in Clutter.ReachOf(id))
                if (!Free(x + dx, y + dy, z + dz) || h.Lanes.Contains((x + dx, z + dz)) || !h.Inside(x + dx, z + dz) || dy == 0 && !Stands(x + dx, y, z + dz)) return false;
            foreach (var (dx, dy, dz) in Clutter.ReachOf(id))
            {
                if (dy == 0 && y == Base) Raise(x + dx, z + dz);
                h.Taken.Add((x + dx, y + dy, z + dz));
            }
            if (y == Base && Clutter.PieceOf(id)?.Spot is ClutterSpot.Floor or ClutterSpot.Lean) Raise(x, z);
            Set(x, y, z, id);
            return true;
        }

        /// <summary>Ein morsches Stück Zierat an einen passenden Platz; Schränke und Regale an die Wand, Kleines auch mitten in den Raum.</summary>
        public bool Piece(string key, bool middle = false)
        {
            int index = Clutter.Find(key);
            var piece = Clutter.All[index];
            foreach (var (x, z) in Cells())
            {
                int turn = w.Rng.Next(4);
                switch (piece.Spot)
                {
                    case ClutterSpot.Hang:
                        if (System.Math.Abs(x - h.X) == h.HX || System.Math.Abs(z - h.Z) == h.HZ || w.B.IsOpen(x, h.Y + h.High, z)) continue;
                        if (TryPiece(x, h.Y + h.High - 1, z, Clutter.Make(index, false, turn))) return true;
                        continue;
                    case ClutterSpot.Wall:
                        for (int k = 0; k < 4; k++)
                            if (Wall(x, h.Y + 1, z, turn + k & 3) && !w.B.IsOpen(x + Back[turn + k & 3].X, h.Y, z + Back[turn + k & 3].Z) && TryPiece(x, h.Y + 1, z, Clutter.Make(index, false, turn + k & 3))) return true;
                        continue;
                    default:
                        if (h.Lanes.Contains((x, z)) || !Stands(x, Base, z)) continue;
                        if (middle && piece.Spot == ClutterSpot.Floor)
                        {
                            if (TryPiece(x, Base, z, Clutter.Make(index, false, turn))) return true;
                            continue;
                        }
                        for (int k = 0; k < 4; k++)
                            if (Wall(x, Base, z, turn + k & 3) && TryPiece(x, Base, z, Clutter.Make(index, false, turn + k & 3))) return true;
                        continue;
                }
            }
            return false;
        }

        public void Pieces(params string[] keys)
        {
            foreach (string key in keys) Piece(key);
        }

        public void Middle(params string[] keys)
        {
            foreach (string key in keys) Piece(key, true);
        }

        /// <summary>Einen Block an die Wand: Truhe, Krug, Fass.</summary>
        public bool Put(ushort id, bool middle = false)
        {
            foreach (var (x, z) in Cells())
            {
                if (h.Lanes.Contains((x, z)) || !Free(x, Base, z) || !Stands(x, Base, z)) continue;
                if (!middle && !Enumerable.Range(0, 4).Any(k => Wall(x, Base, z, k))) continue;
                Raise(x, z);
                Set(x, Base, z, id);
                return true;
            }
            return false;
        }

        public void Jars(JarKind kind, int count)
        {
            for (int i = 0; i < count; i++) Put(ExploreIds.Jar(kind));
        }

        public void Chest(bool rich) => Put(RuinChests.Id(w.Epoch, rich));

        /// <summary>Zwei leere Bücherregale übereinander an einer Wand.</summary>
        public bool Shelves()
        {
            foreach (var (x, z) in Cells())
                for (int k = 0; k < 4; k++)
                {
                    if (h.Lanes.Contains((x, z)) || !Wall(x, Base, z, k) || !Free(x, Base, z) || !Free(x, Base + 1, z) || !Stands(x, Base, z)) continue;
                    Raise(x, z);
                    for (int up = 0; up < 2; up++) Set(x, Base + up, z, (ushort)(DecoShelf.BookShelf(2 + (x + z + up & 1)) + k));
                    return true;
                }
            return false;
        }

        /// <summary>Säule vom Boden bis zur Decke, wenn die ganze Säule frei ist.</summary>
        public bool Column(int x, int z, Func<int, ushort> part)
        {
            if (h.Lanes.Contains((x, z)) || Enumerable.Range(0, h.High).Any(k => !Free(x, h.Y + k, z)) || !Stands(x, h.Y, z)) return false;
            for (int k = 0; k < h.High && w.B.IsOpen(x, h.Y + k, z); k++) Set(x, h.Y + k, z, part(k));
            return true;
        }

        /// <summary>Lose Stücke auf freien Bodenstellen, je Stelle mit dieser Aussicht.</summary>
        public void Strew(double chance, params ushort[] ids)
        {
            foreach (var (x, z) in Cells())
                if (!h.Lanes.Contains((x, z)) && w.B.Get(x, h.Y, z) == BlockIds.Air && Free(x, h.Y, z) && Stands(x, h.Y, z) && w.Rng.NextDouble() < chance) Set(x, h.Y, z, ids[w.Rng.Next(ids.Length)]);
        }

        /// <summary>Spinnennetze oben in den Winkeln.</summary>
        public void Webs(int count)
        {
            foreach (int sx in new[] { -1, 1 })
            foreach (int sz in new[] { -1, 1 })
            {
                var (x, y, z) = (h.X + sx * h.HX, h.Y + h.High - 1, h.Z + sz * h.HZ);
                if (count <= 0 || w.Rng.Next(2) == 0 || !Free(x, y, z)) continue;
                Set(x, y, z, JoineryIds.Cobweb);
                count--;
            }
        }
    }

    private static JarKind AnyJar(Random rng) => rng.Next(7) switch { 0 => JarKind.Craft, 1 => JarKind.Ore, 2 => JarKind.Tool, 3 => JarKind.Farm, _ => JarKind.Supply };

    // ---------------- Räume ----------------

    private void FurnishHall(Works w, WorkHall h)
    {
        var fit = new Fitter(w, h);
        var rng = w.Rng;
        if (w.Style == SiteStyle.Mine) Timbering(w, h, fit);
        else if (h.High >= 5) Springers(w, h);
        if (h.Rich)
        {
            fit.Chest(true);
            fit.Jars(JarKind.Treasure, 2);
        }
        switch (h.Kind)
        {
            case SiteRoomKind.Entrance when w.Style == SiteStyle.Mine:
                fit.Pieces("miners_tools", "crate_small", "coatrack");
                fit.Middle("rope_coil");
                fit.Piece("pit_lamp");
                fit.Jars(JarKind.Supply, 1);
                break;
            case SiteRoomKind.Entrance when w.Style == SiteStyle.Catacombs:
                fit.Pieces("grave_tablet", "grave_tablet", "votive_bowl", "candlestick_tall");
                break;
            case SiteRoomKind.Entrance:
                fit.Pieces("lantern_wall", "coat_stand", "crate_stack", "wall_hooks");
                fit.Jars(JarKind.Supply, 1);
                break;

            // ---------------- Bergwerk ----------------
            case SiteRoomKind.Station:
                Siding(w, h, fit);
                fit.Pieces("crate_stack", "barrel_big", "toolrack", "hand_truck");
                fit.Middle("ore_heap", "ore_heap");
                fit.Piece("pit_lamp");
                fit.Piece("pit_lamp");
                fit.Jars(JarKind.Ore, 1);
                break;
            case SiteRoomKind.Stope:
                OreFaces(w, h, 11 + rng.Next(8));
                fit.Jars(JarKind.Ore, 1);
                fit.Pieces("miners_tools", "ladder_old");
                fit.Middle("ore_heap", "ore_heap", "bucket_old");
                if (rng.Next(3) == 0) fit.Piece("skeleton_sitting");
                fit.Piece("pit_lamp");
                fit.Strew(0.12, BlockIds.LooseStones);
                break;
            case SiteRoomKind.OreStore:
                if (!h.Rich) fit.Chest(false);
                fit.Jars(JarKind.Ore, 2 + rng.Next(2));
                fit.Pieces("storage_rack", "storage_rack", "crate_stack", "ware_ores");
                fit.Middle("ore_heap", "market_scale");
                fit.Piece("pit_lamp");
                break;
            case SiteRoomKind.MinersRoom:
                fit.Chest(false);
                fit.Jars(JarKind.Supply, 1);
                fit.Pieces("bench_long", "bed_straw", "bed_straw", "coatrack", "wall_hooks", "wall_coat", "shelf_jars");
                fit.Middle("table_long", "stool", "clay_dishes", "firepit_cold");
                fit.Piece("pit_lamp");
                break;
            case SiteRoomKind.Forge:
                fit.Jars(JarKind.Tool, 2);
                fit.Pieces("bloomery_ruined", "bellows_old", "grindstone", "toolrack", "miners_tools", "barrel_big");
                fit.Middle("anvil_broken", "scrap_pile", "bucket_old");
                fit.Piece("chain_hanging");
                break;
            case SiteRoomKind.Sump:
                fit.Jars(JarKind.Tech, 1);
                fit.Pieces("pump_broken", "pipe_riser", "bucket_old", "ladder_old");
                fit.Piece("pit_lamp");
                break;

            // ---------------- Katakomben ----------------
            case SiteRoomKind.Chapel:
                Altar(w, h, fit);
                break;
            case SiteRoomKind.Ossuary:
                for (int i = 0; i < 6; i++) fit.Piece("skull_stack");
                fit.Middle("bone_pile", "bone_pile", "skeleton");
                fit.Pieces("candle_stubs", "urn_row");
                fit.Jars(JarKind.Treasure, 1);
                break;
            case SiteRoomKind.Tomb:
                fit.Middle("sarcophagus", "sarcophagus");
                if (rng.Next(2) == 0) fit.Middle("coffin");
                if (!h.Rich) fit.Chest(false);
                fit.Pieces("urn_row", "urn", "grave_tablet", "grave_tablet", "votive_bowl");
                fit.Jars(JarKind.Craft, 1);
                break;
            case SiteRoomKind.Pillars:
                foreach (int dx in new[] { -1, 1 })
                foreach (int dz in new[] { -1, 1 })
                    fit.Column(h.X + dx * (h.HX - 2), h.Z + dz * (h.HZ - 2), k => k == 0 || k == h.High - 1 ? Masonry.Ashlar(w.Rock) : k == 1 || k == h.High - 2 ? StoneWalls.AgedPolished(w.Rock) : Masonry.Polished(w.Rock));
                fit.Pieces("bust", "statue_broken", "candelabra", "urn", "urn", "grave_tablet");
                fit.Piece("chandelier");
                fit.Jars(JarKind.Supply, 1);
                break;

            // ---------------- Keller ----------------
            case SiteRoomKind.Flooded:
                // auf dem Grund des Beckens steht noch etwas, wer taucht, findet es
                for (int k = 0; k < 2; k++)
                {
                    int sx = rng.Next(2) * 2 - 1, sz = rng.Next(2) * 2 - 1;
                    var (cx, cz) = (h.X + sx * (h.HX - 1), h.Z + sz * (h.HZ - 1));
                    if (w.B.Get(cx, h.Y - 2, cz) == BlockIds.Water) w.B.Set(cx, h.Y - 2, cz, k == 0 ? RuinChests.Id(w.Epoch, false) : ExploreIds.Jar(JarKind.Treasure));
                }
                foreach (int dx in new[] { -1, 1 })
                foreach (int dz in new[] { -1, 1 }) Pier(w, h, h.X + dx * 2, h.Z + dz * 2);
                fit.Pieces("washed_crate", "washed_barrel", "bucket_old", "lantern_wall");
                break;
            case SiteRoomKind.WineCellar:
                fit.Jars(JarKind.Farm, 1);
                for (int i = 0; i < 4; i++) fit.Piece("wine_rack");
                fit.Pieces("cask_rack", "cask_rack", "barrel_tapped", "barrel_big");
                fit.Middle("bottles", "table_tavern");
                fit.Piece("lantern_hanging");
                break;
            case SiteRoomKind.Pantry:
                fit.Jars(JarKind.Supply, 2);
                fit.Jars(JarKind.Farm, 1);
                fit.Pieces("storage_rack", "sack_pile", "pots_stacked", "crate_pots", "shelf_jars", "shelf_jars", "amphora");
                fit.Middle("sack", "jug_tall");
                break;
            case SiteRoomKind.Warehouse:
                fit.Chest(false);
                fit.Jars(AnyJar(rng), 1);
                fit.Jars(AnyJar(rng), 1);
                for (int i = 0; i < 6; i++) fit.Piece("storage_rack");
                fit.Pieces("crate_stack", "hand_truck", "barrel_big");
                fit.Middle("crate_stack", "crate_stack", "crate_junk", "sack_pile", "crate_small");
                fit.Piece("lantern_hanging");
                fit.Piece("pulley");
                break;
            case SiteRoomKind.Library:
                fit.Chest(false);
                fit.Jars(JarKind.Craft, 1);
                for (int i = 0; i < 6; i++) fit.Shelves();
                fit.Pieces("lectern_book", "drafting_table", "candlestick_tall", "globe");
                fit.Middle("books_pile", "books_stack", "scrolls", "table_long", "chair_highback");
                break;
            case SiteRoomKind.Kitchen:
                Hearth(w, h, fit);
                fit.Jars(JarKind.Supply, 1);
                fit.Pieces("cupboard", "shelf_jars", "barrel_big", "crate_pots", "wash_tub");
                fit.Middle("table_long", "table_dishes", "stool");
                break;

            // ---------------- wie in den gemauerten Anlagen ----------------
            case SiteRoomKind.Workshop:
                fit.Chest(false);
                fit.Jars(JarKind.Craft, 1);
                fit.Jars(JarKind.Tool, 1 + rng.Next(2));
                fit.Pieces("vise", "toolrack", "grindstone", "carpentry_tools", "shelf_empty");
                fit.Middle("scrap_pile", "wheel_spoked");
                break;
            case SiteRoomKind.Quarters:
                fit.Jars(JarKind.Supply, 1);
                fit.Pieces("bed_ruined", "bed_straw", "wardrobe", "chair_old", "shelf_clothes");
                fit.Middle("clothes_pile", "candle_stubs");
                break;
            case SiteRoomKind.Storage:
                for (int i = 3 + rng.Next(3); i > 0; i--) fit.Jars(AnyJar(rng), 1);
                fit.Pieces("storage_rack", "crate_broken");
                break;
            case SiteRoomKind.Cistern:
                fit.Jars(JarKind.Supply, 1);
                fit.Pieces("bucket_old", "jug_tall");
                break;
            case SiteRoomKind.Collapsed:
                fit.Jars(rng.Next(2) == 0 ? JarKind.Ore : JarKind.Craft, 1 + rng.Next(2));
                fit.Middle("rubble_stone", "rubble_wood", "skeleton_lying");
                fit.Strew(0.3, BlockIds.LooseStones, BlockIds.LooseStones, w.Style == SiteStyle.Mine ? BlockIds.LooseSticks : BlockIds.DryStoneWall);
                break;
            case SiteRoomKind.Vault:
                foreach (var (dx, dz) in new[] { (-2, -2), (2, -2), (-2, 2), (2, 2) })
                    fit.Column(h.X + dx, h.Z + dz, k => MoreWoods.Column(k == 0 ? MoreWoods.Foot : k == h.High - 1 ? MoreWoods.Head : MoreWoods.Shaft, Hashing.Unit(Seed + 993, h.X + dx, h.Y + k, h.Z + dz) < 0.4));
                fit.Pieces("iron_fence", "candelabra", "bust", "crate_stack");
                fit.Piece("chandelier");
                break;
        }
        fit.Webs(w.Style == SiteStyle.Mine ? 1 : 2);
    }

    /// <summary>Freistehende Stempel in den hohen Räumen des Bergwerks, unter der Decke ein Balken.</summary>
    private static void Timbering(Works w, WorkHall h, Fitter fit)
    {
        if (h.High < 5 && h.Kind != SiteRoomKind.Station) return;
        foreach (int dx in new[] { -1, 1 })
        foreach (int dz in new[] { -1, 1 })
            if (w.Rng.Next(5) > 0) fit.Column(h.X + dx * (h.HX - 2), h.Z + dz * System.Math.Max(2, h.HZ - 2), _ => LaidLogs.Laid(w.Timber, LaidLogs.Upright));
    }

    /// <summary>Ansatz eines Gewölbes: ringsum unter der Decke umgekehrte Stufen.</summary>
    private static void Springers(Works w, WorkHall h)
    {
        int y = h.Y + h.High - 1;
        ushort stuff = StepStuff(w);
        for (int dz = -h.HZ; dz <= h.HZ; dz++)
        for (int dx = -h.HX; dx <= h.HX; dx++)
        {
            bool sx = System.Math.Abs(dx) == h.HX, sz = System.Math.Abs(dz) == h.HZ;
            if (!sx && !sz || w.B.Get(h.X + dx, y, h.Z + dz) != BlockIds.Air) continue;
            w.B.Set(h.X + dx, y, h.Z + dz, sx && sz ? stuff : StairOf(stuff, sz ? dz < 0 ? 0 : 2 : dx > 0 ? 1 : 3, true));
        }
    }

    /// <summary>Zweites Gleis im Füllort, mit Loren darauf.</summary>
    private static void Siding(Works w, WorkHall h, Fitter fit)
    {
        bool along = h.HX > h.HZ;
        int side = w.Rng.Next(2) == 0 ? -3 : 3, reach = along ? h.HX : h.HZ, carts = 0;
        for (int t = -reach; t <= reach; t++)
        {
            var (x, z) = along ? (h.X + t, h.Z + side) : (h.X + side, h.Z + t);
            if (h.Lanes.Contains((x, z)) || !fit.Free(x, h.Y, z)) continue;
            if (carts < 2 && w.Rng.Next(3) == 0 && fit.TryPiece(x, h.Y, z, Clutter.Make(Clutter.Find("mine_cart"), false, along ? 1 : 0))) { carts++; continue; }
            w.B.Set(x, h.Y, z, Wrecks.Make(WreckKind.Rail, along ? 0 : 1, w.Rng.Next(2)));
            h.Taken.Add((x, h.Y, z));
        }
    }

    /// <summary>Erz in den Wänden einer Abbaukammer: Was hier abgebaut wurde, ist nicht ganz zu Ende gegangen.</summary>
    private static void OreFaces(Works w, WorkHall h, int count)
    {
        ushort[] ores = w.Epoch >= Epoch.Iron ? [BlockIds.CopperOre, BlockIds.CoalOre, BlockIds.IronOre, BlockIds.TinOre] : w.Epoch >= Epoch.Bronze ? [BlockIds.CopperOre, BlockIds.CoalOre, BlockIds.TinOre] : [BlockIds.CopperOre, BlockIds.CoalOre];
        ushort ore = ores[w.Rng.Next(ores.Length)];
        ushort poor = ore switch { BlockIds.CopperOre => BlockIds.PoorCopperOre, BlockIds.TinOre => BlockIds.PoorTinOre, BlockIds.IronOre => BlockIds.PoorIronOre, _ => ore };
        // zwei, drei Stellen, um die herum es dichter sitzt
        var wall = new List<(int X, int Y, int Z)>();
        for (int y = h.Y; y < h.Y + h.High - 1; y++)
        for (int dz = -h.HZ - 1; dz <= h.HZ + 1; dz++)
        for (int dx = -h.HX - 1; dx <= h.HX + 1; dx++)
            if (w.B.Get(h.X + dx, y, h.Z + dz) == ExploreSite.Rock && new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }.Any(s => h.Inside(h.X + dx + s.Item1, h.Z + dz + s.Item2) && w.B.IsOpen(h.X + dx + s.Item1, y, h.Z + dz + s.Item2))) wall.Add((h.X + dx, y, h.Z + dz));
        for (int vein = 0; vein < 3 && wall.Count > 0; vein++)
        {
            var heart = wall[w.Rng.Next(wall.Count)];
            foreach (var p in wall.OrderBy(p => System.Math.Abs(p.X - heart.X) + System.Math.Abs(p.Y - heart.Y) + System.Math.Abs(p.Z - heart.Z)).Take(count / 3 + 1).ToList())
            {
                if (w.Rng.Next(4) == 0) continue;
                w.B.Set(p.X, p.Y, p.Z, w.Rng.Next(3) == 0 ? poor : ore);
                wall.Remove(p);
            }
        }
    }

    /// <summary>Altar an einer Wand ohne Gang, davor Bänke zu beiden Seiten.</summary>
    private void Altar(Works w, WorkHall h, Fitter fit)
    {
        foreach (int f in Enumerable.Range(0, 4).OrderBy(f => (f % 2 == 0) == (h.HZ >= h.HX) ? f : f + 4))
        {
            var (bx, bz) = Facings.Dir(f); // zur Altarwand hin
            int reach = bx != 0 ? h.HX : h.HZ;
            var (ax, az) = (h.X + bx * reach, h.Z + bz * reach);
            if (h.Lanes.Contains((ax, az))) continue;
            for (int s = -1; s <= 1; s++)
            {
                int x = ax + (bx == 0 ? s : 0), z = az + (bz == 0 ? s : 0);
                w.B.Set(x, h.Y, z, s == 0 ? Masonry.Polished(w.Rock) : StairOf(Masonry.Ashlar(w.Rock), f));
                h.Taken.Add((x, h.Y, z));
            }
            w.B.Set(ax, h.Y + 1, az, Clutter.Make(Clutter.Find("statue"), false, f));
            h.Taken.Add((ax, h.Y + 1, az));
            for (int row = 0; row < 3; row++) // Bänke, mit dem Rücken zum Eingang
                foreach (int s in new[] { -2, 2 })
                {
                    int along = reach - 3 - row * 2, x = h.X + bx * along + (bx == 0 ? s : 0), z = h.Z + bz * along + (bz == 0 ? s : 0);
                    if (!h.Lanes.Contains((x, z)) && h.Inside(x, z)) fit.TryPiece(x, h.Y, z, Clutter.Make(Clutter.Find("bench_long"), false, f + 2));
                }
            break;
        }
        fit.Pieces("votive_bowl", "candelabra", "candlestick_tall", "lectern_book", "grave_tablet");
        fit.Chest(false);
    }

    /// <summary>Gemauerter Herd an einer Wand mit einem leeren Kessel.</summary>
    private static void Hearth(Works w, WorkHall h, Fitter fit)
    {
        for (int f = 0; f < 4; f++)
        {
            var (bx, bz) = Facings.Dir(f);
            int side = 2; // neben der Gasse, falls dort ein Gang mündet
            int cx = h.X + bx * h.HX + (bx == 0 ? side : 0), cz = h.Z + bz * h.HZ + (bz == 0 ? side : 0);
            int nx = cx + (bx == 0 ? 1 : 0), nz = cz + (bz == 0 ? 1 : 0);
            if (h.Lanes.Contains((cx, cz)) || !fit.Free(cx, h.Y, cz)) continue;
            for (int k = 0; k < h.High; k++)
            {
                if (k == 1) continue; // die Feuerstelle
                w.B.Set(cx, h.Y + k, cz, k == 2 ? StairOf(BlockIds.BrickWall, f, true) : BlockIds.BrickWall);
                h.Taken.Add((cx, h.Y + k, cz));
            }
            w.B.Set(cx, h.Y + 1, cz, Clutter.Make(Clutter.Find("cauldron_empty"), false, f));
            h.Taken.Add((cx, h.Y + 1, cz));
            if (h.Inside(nx, nz) && fit.Free(nx, h.Y, nz) && !h.Lanes.Contains((nx, nz))) { w.B.Set(nx, h.Y, nz, BlockIds.BrickWall); h.Taken.Add((nx, h.Y, nz)); }
            return;
        }
    }

    /// <summary>Pfeiler im Becken: vom Grund bis zur Decke.</summary>
    private static void Pier(Works w, WorkHall h, int x, int z)
    {
        for (int y = h.Y - 2; y < h.Y + h.High; y++)
        {
            if (w.B.Get(x, y, z) is not (BlockIds.Water or BlockIds.Air)) continue;
            w.B.Set(x, y, z, BlockIds.BrickWall);
            h.Taken.Add((x, y, z));
        }
    }

    // ---------------- Gänge ----------------

    private void FurnishPassage(Works w, Passage p)
    {
        switch (w.Style)
        {
            case SiteStyle.Mine:
                for (int t = 1; t < p.Length; t += 3) Frame(w, p, t);
                if (!p.Flat || p.Width < 2) break;
                for (int t = 0; t < p.Length; t++) Track(w, p.At(t, 0), p.A.Y, p.AlongX);
                foreach (var (h, away) in new[] { (p.A, 1), (p.B, -1) }) // im Raum weiter bis zur Mitte
                    for (int t = 0; t <= (p.AlongX ? h.HX : h.HZ); t++) Track(w, p.AlongX ? (h.X + away * t, h.Z) : (h.X, h.Z + away * t), h.Y, p.AlongX);
                if (p.Width == 3 && w.Rng.Next(2) == 0)
                {
                    var (x, z) = p.At(p.Length / 2, 0);
                    w.B.Set(x, p.A.Y, z, Clutter.Make(Clutter.Find("mine_cart"), false, p.AlongX ? 1 : 0));
                }
                break;
            case SiteStyle.Cellar when p is { Flat: true, Width: 3 }:
                for (int t = 0; t < p.Length; t++)
                    foreach (bool low in new[] { true, false })
                    {
                        var (x, z) = p.At(t, low ? p.Lo : p.Hi);
                        w.B.Set(x, p.A.Y + 2, z, StairOf(BlockIds.BrickWall, p.AlongX ? low ? 0 : 2 : low ? 3 : 1, true));
                    }
                break;
            case SiteStyle.Catacombs when p.Flat && w.Rng.Next(3) == 0:
                var (wx, wz) = p.At(p.Length / 2, p.Lo);
                if (w.B.Get(wx, p.A.Y + 2, wz) == BlockIds.Air) w.B.Set(wx, p.A.Y + 2, wz, JoineryIds.Cobweb);
                break;
        }
    }

    /// <summary>Türstock: zwei Stempel in der Wand und die Kappe darüber.</summary>
    private static void Frame(Works w, Passage p, int t)
    {
        var (y, step) = PassageFloor(p, t);
        int cap = y + (step > 0 ? 4 : 2); // über Stufen höher: Wer von oben kommt, steht noch halb auf der nächsthöheren
        for (int side = p.Lo - 1; side <= p.Hi + 1; side++)
        {
            var (x, z) = p.At(t, side);
            bool post = side < p.Lo || side > p.Hi;
            if (post)
                for (int k = y; k < cap; k++) w.B.Set(x, k, z, LaidLogs.Laid(w.Timber, LaidLogs.Upright));
            w.B.Set(x, cap, z, LaidLogs.Laid(w.Timber, p.AlongX ? LaidLogs.AlongZ : LaidLogs.AlongX));
        }
    }

    /// <summary>Ein Stück Gleis, wo der Boden frei ist; ab und zu fehlt eines.</summary>
    private static void Track(Works w, (int X, int Z) at, int y, bool alongX)
    {
        if (w.B.Get(at.X, y, at.Z) == BlockIds.Air && w.Rng.Next(8) > 0) w.B.Set(at.X, y, at.Z, Wrecks.Make(WreckKind.Rail, alongX ? 0 : 1, w.Rng.Next(2)));
    }

    private static void FurnishBlind(Works w, Blind blind)
    {
        int y = blind.From.Y;
        var (x, z) = blind.At(blind.Length - 1, 0);
        ushort there = w.B.Get(x, y, z);
        if (there == BlockIds.Water) w.B.Set(x, y++, z, JoineryIds.AgedPlanks); // auf einem Podest über dem Wasser
        else if (there != BlockIds.Air) return;
        int facing = blind.DX > 0 ? 1 : blind.DX < 0 ? 3 : blind.DZ > 0 ? 2 : 0; // der Rücken zur Stirnwand
        switch (w.Style)
        {
            case SiteStyle.Mine:
                for (int side = 0; side < blind.Width; side++) // vor Ort: Erz in der Stirn
                for (int k = 0; k < 3; k++)
                {
                    var (ox, oz) = blind.At(blind.Length, side);
                    if (w.Rng.Next(2) == 0) w.B.Set(ox, y + k, oz, w.Epoch >= Epoch.Iron && w.Rng.Next(2) == 0 ? BlockIds.PoorIronOre : BlockIds.PoorCopperOre);
                }
                w.B.Set(x, y, z, w.Rng.Next(3) switch { 0 => ExploreIds.Jar(JarKind.Ore), 1 => Clutter.Make(Clutter.Find("miners_tools"), false, facing), _ => Clutter.Make(Clutter.Find("ore_heap"), false, facing) });
                for (int t = 1; t < blind.Length - 1; t += 3)
                    for (int side = -1; side <= blind.Width; side++)
                    {
                        var (px, pz) = blind.At(t, side);
                        if (side < 0 || side == blind.Width)
                            for (int k = 0; k < 2; k++) w.B.Set(px, y + k, pz, LaidLogs.Laid(w.Timber, LaidLogs.Upright));
                        w.B.Set(px, y + 2, pz, LaidLogs.Laid(w.Timber, blind.DX != 0 ? LaidLogs.AlongZ : LaidLogs.AlongX));
                    }
                break;
            case SiteStyle.Catacombs:
                w.B.Set(x, y, z, w.Rng.Next(3) switch { 0 => ExploreIds.Jar(JarKind.Treasure), 1 => Clutter.Make(Clutter.Find("skeleton_sitting"), false, facing), _ => Clutter.Make(Clutter.Find("urn_row"), false, facing) });
                break;
            default:
                w.B.Set(x, y, z, w.Rng.Next(3) switch { 0 => ExploreIds.Jar(AnyJar(w.Rng)), 1 => Clutter.Make(Clutter.Find("barrel_big"), false, facing), _ => Clutter.Make(Clutter.Find("cask_rack"), false, facing) });
                break;
        }
    }

    private static void FurnishNiche(Works w, int x, int y, int z, int facing)
    {
        string? key = w.Rng.Next(12) switch { < 3 => "urn", < 5 => "skull_stack", 5 => "urn_row", 6 => "votive_bowl", 7 => "bone_pile", 8 => "candle_stubs", _ => null };
        if (key is not null) w.B.Set(x, y, z, Clutter.Make(Clutter.Find(key), false, facing));
        else if (w.Rng.Next(14) == 0) w.B.Set(x, y, z, ExploreIds.Jar(JarKind.Craft));
    }
}
