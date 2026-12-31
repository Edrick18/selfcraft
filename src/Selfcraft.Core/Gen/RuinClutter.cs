using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Der Kram, den die Bewohner zurückgelassen haben (<see cref="Clutter"/>): Er wird wie das Altern (<see cref="RuinDecay"/>) erst gewürfelt, wenn der
/// Plan gebaut ist, deterministisch aus der Startzahl und der Stelle. Alles steht auf festem Grund, lehnt oder hängt an einer Wand oder hängt an der
/// Decke, und alles ist morsch.
///
/// Frei bleiben die Stellen für Bewohner und die Felder neben Truhen. Was einen im Weg stehen lässt (<see cref="ClutterPiece.Solid"/>), steht außerdem nur,
/// wo keiner vorbeimuss: nie in Durchgängen, an Türen, Treppen, Leitern, Stufen und Absätzen, und nur, wo die Wege ringsum auch ohne dieses Feld
/// zueinander finden.
/// </summary>
public static partial class RuinClutter
{
    /// <summary>Höchstens so viele Stücke: nach der Größe des Bauwerks.</summary>
    public static int Most(int radius) => radius >= 20 ? 20 : radius >= 12 ? 13 : radius >= 9 ? 9 : 6;

    /// <summary>Anteil der Stücke an der Decke, an der Wand und angelehnt; der Rest steht frei auf dem Boden.</summary>
    private const double HangShare = 0.13, WallShare = 0.15, LeanShare = 0.1;

    /// <summary>Anteil der Stellen, an denen ein großes oder ein festes Stück den Vorzug bekommt, wenn eines passt.</summary>
    private const double BigShare = 0.18, SolidShare = 0.35;

    /// <summary>Anteil der Stellen, an denen nur Stücke aus der Zeit des Bauwerks oder der davor in Frage kommen.</summary>
    private const double OwnTimeShare = 0.4;

    /// <summary>Trockene Kadaver und alte Heuballen, als Anteil an der Zahl der Stücke.</summary>
    private const double CarcassShare = 0.07, HayShare = 0.06;

    private readonly record struct Spot(BlockPos Pos, double Roll, int Facing, bool Passage);

    internal static (BlockPos Pos, ushort Id)[] Of(StructurePlan plan, IReadOnlyDictionary<BlockPos, ushort> blocks, IReadOnlyList<StructureChest> chests,
        IReadOnlyList<StructureMarker> markers)
    {
        ushort At(int x, int y, int z) => blocks.TryGetValue(new BlockPos(x, y, z), out ushort id) ? id : ushort.MaxValue;
        bool Full(int x, int y, int z) => At(x, y, z) is var id && id != ushort.MaxValue && BlockRegistry.IsOpaque(id);
        bool Air(int x, int y, int z) => At(x, y, z) == BlockIds.Air;
        // Trägt der Boden auf Dauer? Sand und Kies rutschen an einer Kante ab (Falling), auch einer nach dem andern, und das Stück darauf schwebte.
        // Darum muss dort zwei Felder ringsum fester Boden sein, und darunter keine Lücke
        bool Firm(int x, int y, int z)
        {
            if (!Full(x, y, z)) return false;
            if (!Falling.IsLoose(At(x, y, z))) return true;
            for (int dx = -2; dx <= 2; dx++)
            for (int dz = -2; dz <= 2; dz++)
                if (!Full(x + dx, y, z + dz)) return false;
            int deep = y - 1;
            while (Falling.IsLoose(At(x, deep, z))) deep--;
            return At(x, deep, z) == ushort.MaxValue || Full(x, deep, z);
        }
        bool Kept(BlockPos p) => markers.Any(m => m.Pos.X == p.X && m.Pos.Z == p.Z && p.Y >= m.Pos.Y - 1 && p.Y <= m.Pos.Y + 1)
            || chests.Any(c => System.Math.Abs(c.Pos.X - p.X) + System.Math.Abs(c.Pos.Y - p.Y) + System.Math.Abs(c.Pos.Z - p.Z) <= 1);
        // Durchgang: Wände an zwei gegenüberliegenden Seiten, oder daneben eine Tür, Treppe oder Leiter
        bool Passage(BlockPos p)
        {
            bool w = Full(p.X - 1, p.Y, p.Z), e = Full(p.X + 1, p.Y, p.Z), n = Full(p.X, p.Y, p.Z - 1), s = Full(p.X, p.Y, p.Z + 1);
            if (w && e || n && s) return true;
            foreach (var (dx, dy, dz) in Around)
            {
                ushort id = At(p.X + dx, p.Y + dy, p.Z + dz);
                if (id != ushort.MaxValue && (Doors.IsDoor(id) || Gates.Is(id) || Ladders.Is(id) || Shapes.IsStair(id))) return true;
            }
            return false;
        }

        List<Spot> floor = [], wall = [], lean = [], hang = [];
        foreach (var (p, id) in blocks)
        {
            if (id != BlockIds.Air || Kept(p)) continue;
            var (x, z) = plan.Local(p.X, p.Z); // gewürfelt wird im Plan: gedreht steht dasselbe am selben Platz
            double Roll(int salt) => Hashing.Unit(plan.Seed + salt, x, p.Y, z);
            // Wände ringsum, als Blickrichtung des Stücks, das ihr den Rücken kehrt (im Plan gezählt, damit gedreht dieselbe gewählt wird)
            var walls = new List<int>(4);
            for (int k = 0; k < 4; k++)
            {
                int facing = (k + plan.Rotation) & 3;
                var (dx, dz) = Back[facing];
                if (Full(p.X + dx, p.Y, p.Z + dz)) walls.Add(facing);
            }
            int against = walls.Count > 0 ? walls[(int)(Roll(1401) * walls.Count)] : -1;
            if (Full(p.X, p.Y - 1, p.Z))
            {
                if (!Firm(p.X, p.Y - 1, p.Z)) continue;
                bool roofed = false;
                for (int up = 1; up <= 8 && !roofed; up++) roofed = Full(p.X, p.Y + up, p.Z);
                if (!roofed && (against < 0 || p.Y > plan.GroundY + 2)) continue; // unter freiem Himmel nur unten an einer Mauer
                int turn = against >= 0 ? against : ((int)(Roll(1402) * 4) + plan.Rotation) & 3;
                bool passage = Passage(p); // erst hier gefragt: Das kostet bei tausenden Feldern Luft die meiste Zeit
                floor.Add(new(p, Roll(1403), turn, passage));
                if (against >= 0) lean.Add(new(p, Roll(1404), against, passage));
            }
            else if (Air(p.X, p.Y - 1, p.Z))
            {
                if (Full(p.X, p.Y + 1, p.Z)) hang.Add(new(p, Roll(1405), ((int)(Roll(1406) * 4) + plan.Rotation) & 3, false));
                if (against >= 0 && (Full(p.X, p.Y - 2, p.Z) || Air(p.X, p.Y - 2, p.Z) && Full(p.X, p.Y - 3, p.Z))) wall.Add(new(p, Roll(1407), against, Passage(p)));
            }
        }

        int count = System.Math.Min(Most(plan.Def.Radius), (floor.Count + wall.Count + hang.Count + 4) / 5);
        if (count == 0) return [];
        // Anteile zufällig gerundet, damit auch kleine Bauwerke einmal etwas an der Decke haben
        int Quota(double share, int salt) => (int)(count * share + Hashing.Unit(plan.Seed + salt, count, 0, 0));

        var placed = new Dictionary<BlockPos, ushort>();
        var used = new HashSet<int>();
        var covered = new HashSet<BlockPos>(); // Felder, in die ein großes Stück ragt
        var place = PlaceOf(plan.Def.Key);

        bool Wall3(int x, int y, int z) => placed.TryGetValue(new BlockPos(x, y, z), out ushort own) ? BlockRegistry.IsSolid(own)
            : At(x, y, z) is var id && id != ushort.MaxValue && (BlockRegistry.IsSolid(id) || Gates.Blocks(id));
        // Darf hier etwas stehen, an dem man nicht vorbeikommt? Ringsum Wand oder ebener Weg, und alle ebenen Nachbarn hängen auch außen herum zusammen.
        bool Spare(BlockPos p)
        {
            if (chests.Any(c => System.Math.Abs(c.Pos.X - p.X) + System.Math.Abs(c.Pos.Z - p.Z) <= 1 && System.Math.Abs(c.Pos.Y - p.Y) <= 1)) return false;
            var level = new bool[8];
            for (int i = 0; i < 8; i++)
            {
                int x = p.X + Ring[i].X, z = p.Z + Ring[i].Z;
                bool open = !Wall3(x, p.Y, z) && !Wall3(x, p.Y + 1, z);
                level[i] = open && (At(x, p.Y - 1, z) == ushort.MaxValue || Wall3(x, p.Y - 1, z)); // außerhalb des Plans: ebenes Gelände
                if (i % 2 != 0 || level[i]) continue; // die vier Nachbarn: weder Absatz noch Stufe
                if (open || !Wall3(x, p.Y + 1, z) && !Wall3(x, p.Y + 2, z)) return false;
            }
            int start = Array.IndexOf(level, false), arcs = 0;
            if (start < 0) return true;
            bool counted = false;
            for (int k = 1; k <= 8; k++)
            {
                int i = (start + k) % 8;
                if (!level[i]) counted = false;
                else if (i % 2 == 0 && !counted) { counted = true; arcs++; }
            }
            return arcs <= 1;
        }

        // Ragt es nur in freie Felder, unten mit festem Grund, und an keinem andern Stück?
        bool Room(int index, BlockPos p, int facing) => Clutter.ReachOf(Clutter.Make(index, false, facing)).All(d =>
            new BlockPos(p.X + d.X, p.Y + d.Y, p.Z + d.Z) is var q && Air(q.X, q.Y, q.Z) && (d.Y > 0 || Firm(q.X, q.Y - 1, q.Z)) && !Kept(q)
            && !placed.ContainsKey(q) && !covered.Contains(q));

        void Put(List<Spot> spots, ClutterSpot kind, int want)
        {
            foreach (var spot in spots.OrderBy(s => s.Roll).ThenBy(s => plan.Local(s.Pos.X, s.Pos.Z)).ThenBy(s => s.Pos.Y))
            {
                if (want <= 0 || placed.Count >= count) return;
                var p = spot.Pos;
                // nicht Stück an Stück
                if (placed.ContainsKey(p) || covered.Contains(p) || Around.Any(d => d.Y == 0 && placed.ContainsKey(new BlockPos(p.X + d.X, p.Y, p.Z + d.Z)))) continue;
                // an der Wand in Kopfhöhe stieße man sich: was fest ist, hängt dort nur zwei Felder über dem Boden
                bool inWay = spot.Passage || (kind == ClutterSpot.Wall ? !Air(p.X, p.Y - 2, p.Z) : !Spare(p));
                var fits = Enumerable.Range(0, Clutter.Count)
                    .Where(i => Clutter.All[i] is var piece && piece.Spot == kind && (piece.In & place) != 0 && piece.Since <= plan.Def.Epoch && !(piece.Solid && inWay)
                        && (!piece.Over.Any || Room(i, p, spot.Facing))).ToList();
                if (fits.Count == 0) continue;
                var fresh = fits.Where(i => !used.Contains(i)).ToList();
                if (fresh.Count > 0) fits = fresh;
                var (x, z) = plan.Local(p.X, p.Z);
                // Wo ein großes oder festes Stück Platz hat, bekommt es öfter den Vorzug: Solche Stellen sind selten
                double rare = Hashing.Unit(plan.Seed + 1415, x, p.Y, z);
                if (rare < BigShare && fits.Where(i => Clutter.All[i].Over.Any).ToList() is { Count: > 0 } big) fits = big;
                else if (rare < BigShare + SolidShare && fits.Where(i => Clutter.All[i].Solid).ToList() is { Count: > 0 } firm) fits = firm;
                // und Stücke aus der Zeit des Bauwerks: In einer Fabrik stehen eher Tanks und Rohre als Feuersteinhaufen
                if (Hashing.Unit(plan.Seed + 1416, x, p.Y, z) < OwnTimeShare && fits.Where(i => Clutter.All[i].Since >= plan.Def.Epoch - 1).ToList() is { Count: > 0 } own) fits = own;
                int index = fits[(int)(Hashing.Unit(plan.Seed + 1408, x, p.Y, z) * fits.Count)];
                used.Add(index);
                placed[p] = Clutter.Make(index, false, spot.Facing);
                foreach (var (dx, dy, dz) in Clutter.ReachOf(placed[p])) covered.Add(new BlockPos(p.X + dx, p.Y + dy, p.Z + dz));
                want--;
            }
        }
        Put(hang, ClutterSpot.Hang, Quota(HangShare, 1409));
        Put(wall, ClutterSpot.Wall, Quota(WallShare, 1410));
        Put(lean, ClutterSpot.Lean, Quota(LeanShare, 1411));
        Put(floor, ClutterSpot.Floor, count);
        // Vertrocknete Kadaver und altes Heu (Gruppe Natur), wenige und zusätzlich: Über einen Kadaver tritt man hinweg, ein Ballen liegt nur, wo er keinem im Weg ist
        int beasts = plan.Def.Calm ? 0 : Quota(CarcassShare, 1412), bales = Quota(HayShare, 1413);
        foreach (var spot in floor.OrderByDescending(s => s.Roll).ThenBy(s => plan.Local(s.Pos.X, s.Pos.Z)).ThenBy(s => s.Pos.Y))
        {
            if (beasts + bales <= 0) break;
            var p = spot.Pos;
            if (placed.ContainsKey(p) || covered.Contains(p) || Around.Any(d => d.Y == 0 && placed.ContainsKey(new BlockPos(p.X + d.X, p.Y, p.Z + d.Z)))) continue;
            var (x, z) = plan.Local(p.X, p.Z);
            double pick = Hashing.Unit(plan.Seed + 1414, x, p.Y, z);
            bool walled = Full(p.X + Back[spot.Facing].X, p.Y, p.Z + Back[spot.Facing].Z);
            if (bales > 0 && !spot.Passage && Spare(p))
            {
                placed[p] = Nature.HayPlaced(BlockIds.OldHay, pick < 0.4 ? 2 : (pick < 0.7) == ((plan.Rotation & 1) == 0) ? 0 : 4);
                bales--;
            }
            else if (beasts > 0)
            {
                placed[p] = Nature.Carcass(pick < 0.3 && walled ? 4 : (int)(pick * 97 % 5) is var kind && kind == 4 ? 5 : kind, spot.Facing);
                beasts--;
            }
        }
        PutFinds();
        return [.. placed.Select(kv => (kv.Key, kv.Value))];

        // Paket Furnish, ab der Eisenzeit: Schrotthaufen, und in jeder dritten größeren Ruine eine Gold- oder Eulentruhe an einer Wand
        void PutFinds()
        {
            if (plan.Def.Epoch < Items.Epoch.Iron) return;
            double Luck(int salt) => Hashing.Unit(plan.Seed + salt, count, 1, 0);
            bool Alone(BlockPos p) => !placed.ContainsKey(p) && !covered.Contains(p) && !Around.Any(d => d.Y == 0 && placed.ContainsKey(new BlockPos(p.X + d.X, p.Y, p.Z + d.Z)));
            // rückwärts gewürfelt: Sonst stritten sie mit dem Kram um dieselben Stellen
            if (plan.Def.Radius >= 9 && Luck(1420) < TreasureChance
                && lean.Where(s => !s.Passage && Alone(s.Pos) && Spare(s.Pos)).OrderByDescending(s => s.Roll).ThenBy(s => plan.Local(s.Pos.X, s.Pos.Z)).ThenBy(s => s.Pos.Y).ToList() is { Count: > 0 } nooks)
                placed[nooks[0].Pos] = Content.FurnishIds.TreasureId(Luck(1421) < 0.4 ? 0 : 1, Luck(1422) < 0.6, nooks[0].Facing);
            int heaps = (int)(Luck(1423) * (plan.Def.Radius >= 12 ? 5 : 3));
            foreach (var s in floor.Where(s => !s.Passage).OrderByDescending(s => s.Roll).ThenBy(s => plan.Local(s.Pos.X, s.Pos.Z)).ThenBy(s => s.Pos.Y).ToList())
            {
                if (heaps <= 0) return;
                if (!Alone(s.Pos)) continue;
                var (x, z) = plan.Local(s.Pos.X, s.Pos.Z);
                int kind = Hashing.Unit(plan.Seed + 1424, x, s.Pos.Y, z) switch { < 0.35 => 0, < 0.65 => 1, < 0.85 => 2, _ => 3 };
                bool wall = kind == 3 && lean.Any(w => w.Pos == s.Pos);
                placed[s.Pos] = (ushort)(Content.FurnishIds.Scrap + (wall ? 4 + s.Facing : kind));
                heaps--;
            }
        }
    }

    /// <summary>Anteil der größeren Ruinen ab der Eisenzeit, in denen eine Gold- oder Eulentruhe steht.</summary>
    private const double TreasureChance = 0.33;

    /// <summary>Wohin der Rücken eines Stücks je Blickrichtung zeigt (0 Norden).</summary>
    private static readonly (int X, int Z)[] Back = [(0, -1), (1, 0), (0, 1), (-1, 0)];

    /// <summary>Die acht Felder ringsum der Reihe nach; gerade Stellen sind die vier Nachbarn.</summary>
    private static readonly (int X, int Z)[] Ring = [(0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1)];

    private static readonly (int X, int Y, int Z)[] Around = [(1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1), (1, 1, 0), (-1, 1, 0), (0, 1, 1), (0, 1, -1)];
}
