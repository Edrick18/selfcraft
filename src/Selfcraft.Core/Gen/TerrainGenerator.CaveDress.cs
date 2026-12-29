using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using static System.Math;

namespace Selfcraft.Core.Gen;

/// <summary>Was in den Höhlen wächst, hängt und liegt: Tropfsteine, Kristalle, Leuchtendes, Kies und Geröll auf dem Boden.</summary>
public sealed partial class TerrainGenerator
{
    /// <summary>
    /// Ein senkrechtes Stück Luft in einer Säule, vom untersten freien Block bis zum ersten festen darüber. Fehlt eines der Enden
    /// (außerhalb des Felds oder unter freiem Himmel), ist es −1.
    /// </summary>
    private readonly record struct AirRun(int Floor, int Ceiling, bool OnWater)
    {
        /// <summary>Höhe, höchstens <see cref="CaveFields.Sight"/>: weiter sieht nicht jeder Chunk, den ein Tropfstein berührt.</summary>
        public int High => Floor < 0 || Ceiling < 0 ? CaveFields.Sight : Min(CaveFields.Sight, Ceiling - Floor);
    }

    /// <summary>Schmückt die fertigen Hohlräume eines Chunks aus.</summary>
    private void DressCaves(Chunk chunk, int x0, int y0, int z0, in GroundPatch ground, CaveFields caves, ref RockColumns? rocks)
    {
        for (int lz = 0; lz < S; lz++)
        for (int lx = 0; lx < S; lx++)
        {
            int h = ground.Height(lx, lz);
            if (h + 1 >= y0 && h + 1 < y0 + S && caves.Kind[CaveFields.At(lx, h - caves.Bottom, lz)] == Hollow.Rim)
                ClearRim(chunk, lx, h + 1 - y0, lz, Hashing.Unit(Seed + 2523, x0 + lx, 0, z0 + lz) < RimStones ? LooseFrom(ref rocks, x0 + lx, z0 + lz, h, h) : BlockIds.Air);
            if (!caves.Touched[lz * S + lx]) continue;
            int caveTop = CaveTopAt(x0 + lx, z0 + lz, ground[lx, lz].Water), sealedFrom = caveTop == int.MaxValue ? caveTop : caveTop + 1; // an See und Bach bleibt darüber Fels stehen (GenerateTerrain)
            for (int k = 0; k < CaveFields.Height; k++)
            {
                if (caves.Kind[CaveFields.At(lx, k, lz)] != Hollow.Air) continue;
                int start = k;
                while (k < CaveFields.Height && caves.Kind[CaveFields.At(lx, k, lz)] == Hollow.Air) k++;
                int floor = caves.Bottom + start, ceiling = caves.Bottom + k;
                if (floor >= sealedFrom) continue;
                bool cut = ceiling > sealedFrom, sky = !cut && ceiling > h;
                if (cut) ceiling = sealedFrom;
                var run = new AirRun(start == 0 ? -1 : floor, sky || !cut && k == CaveFields.Height ? -1 : ceiling,
                    start > 0 && caves.Kind[CaveFields.At(lx, start - 1, lz)] == Hollow.Water);
                if (floor > y0 + S || ceiling <= y0) continue; // ganz im Rand
                if (sky) DressMouth(chunk, ref rocks, lx, lz, x0, y0, z0, floor, h, IsLedge(caves, lx, start, lz));
                else DressRun(chunk, caves, ref rocks, run, lx, lz, x0, y0, z0, h);
            }
        }
    }

    private void DressRun(Chunk chunk, CaveFields caves, ref RockColumns? rocks, in AirRun run, int lx, int lz, int x0, int y0, int z0, int h)
    {
        int x = x0 + lx, z = z0 + lz;
        bool standing = Dripstones(chunk, caves, ref rocks, run, lx, lz, x0, y0, z0, h);

        int f = run.Floor - y0, c = run.Ceiling - 1 - y0;
        if (run.Floor >= 0 && !run.OnWater)
        {
            if (!standing && f >= 1 && f <= S && IsOpenFloor(caves, lx, run.Floor - caves.Bottom, lz)
                && FloorPatch(x, run.Floor - 1, z, caves) is { } loose && BlockRegistry.IsRock(chunk.Get(lx, f - 1, lz))) chunk.Set(lx, f - 1, lz, loose);
            if (f >= 1 && f < S && run.High >= 2 && chunk.Get(lx, f, lz) == BlockIds.Air && BlockRegistry.IsOpaque(chunk.Get(lx, f - 1, lz)))
            {
                if (GlowsHere(caves, x, run.Floor, z, floor: true)) chunk.Set(lx, f, lz, BlockIds.GlowShroom);
                else if (Hashing.Unit(Seed + 2511, x, run.Floor, z) < CaveStones) chunk.Set(lx, f, lz, LooseFrom(ref rocks, x, z, h, run.Floor - 1));
            }
        }
        if (run.Ceiling >= 0 && c >= 0 && c < S - 1 && run.High >= 4 && chunk.Get(lx, c, lz) == BlockIds.Air
            && BlockRegistry.IsRock(chunk.Get(lx, c + 1, lz)) && GlowsHere(caves, x, run.Ceiling, z, floor: false)) chunk.Set(lx, c, lz, BlockIds.GlowThreads);

        if (run.Ceiling >= 0 && c >= 0 && c < S - 1 && run.High >= 3) Web(chunk, lx, c, lz, x, run.Ceiling - 1, z);

        if (run.Floor >= 0 && !run.OnWater) Crystal(chunk, lx, f, lz, x, run.Floor, z, h);
        if (run.Ceiling >= 0 && c != f) Crystal(chunk, lx, c, lz, x, run.Ceiling - 1, z, h);
    }

    /// <summary>
    /// Spinnennetze (Paket Joinery) unter der Höhlendecke, wo sie auf eine Wand stößt: in Nestern von 10 Blöcken, dort in jedem zweiten Winkel. Nur
    /// Nachbarn im selben Chunk zählen.
    /// </summary>
    private void Web(Chunk chunk, int lx, int c, int lz, int x, int y, int z)
    {
        if (chunk.Get(lx, c, lz) != BlockIds.Air || Hashing.Unit(Seed + 2541, FloorDiv(x, 10), FloorDiv(y, 10), FloorDiv(z, 10)) >= WebNests
            || Hashing.Unit(Seed + 2542, x, y, z) >= 0.55 || !BlockRegistry.IsRock(chunk.Get(lx, c + 1, lz))) return;
        bool Wall(int wx, int wz) => (uint)wx < S && (uint)wz < S && BlockRegistry.IsRock(chunk.Get(wx, c, wz));
        if (Wall(lx - 1, lz) || Wall(lx + 1, lz) || Wall(lx, lz - 1) || Wall(lx, lz + 1)) chunk.Set(lx, c, lz, Content.JoineryIds.Cobweb);
    }

    /// <summary>Anteil der 10er-Würfel mit Spinnennetzen.</summary>
    private const double WebNests = 0.07;

    /// <summary>Lose Steine auf Höhlenboden (Anteil der Felder).</summary>
    public const double CaveStones = 0.03;

    // ---------------- Boden ----------------

    /// <summary>
    /// Ist die Stelle an mindestens drei Seiten offen, und liegt fester Fels unter dem Boden? In den Nischen der Wände läge ein einzelner
    /// Kiesblock wie hingestellt, und auf einer dünnen Zwischendecke hinge er in der Decke der Höhle darunter.
    /// </summary>
    private static bool IsOpenFloor(CaveFields caves, int lx, int k, int lz)
    {
        if (k >= 2 && caves.Kind[CaveFields.At(lx, k - 2, lz)] is Hollow.Air or Hollow.Water) return false;
        bool Open(int x, int z) => (uint)x >= S || (uint)z >= S || caves.Kind[CaveFields.At(x, k, z)] == Hollow.Air;
        return (Open(lx - 1, lz) ? 1 : 0) + (Open(lx + 1, lz) ? 1 : 0) + (Open(lx, lz - 1) ? 1 : 0) + (Open(lx, lz + 1) ? 1 : 0) >= 3;
    }

    /// <summary>
    /// Boden aus Kies, Sand, Erde oder Ton in Nestern statt blankem Fels, sonst null. In Hallen liegt mehr Geröll, der Schuttkegel ist ganz
    /// aus Kies und Brocken; Ton und Sand vor allem am Rand der Seen. Blauen Ton gibt es wie an der Oberfläche nur bis zur Wasserlinie.
    /// </summary>
    private ushort? FloorPatch(int x, int y, int z, CaveFields caves)
    {
        double n = _cave2.Noise(x / 8.0 + 17, y / 8.0, z / 8.0) + 0.35 * _cave1.Noise(x / 2.7, y / 2.7, z / 2.7);
        double gravel = 0.3;
        ushort clay = y <= Sea + 1 ? BlockIds.Clay : BlockIds.Sand;
        foreach (var hall in caves.Halls)
        {
            if (!hall.Box.Touches(x, y, z, x, y, z)) continue;
            gravel = 0.12;
            if (hall.Water >= 0 && y <= hall.Water + 2) return n > 0.1 ? clay : n > -0.2 ? BlockIds.Sand : n > -0.35 ? BlockIds.Gravel : null;
            double dx = x + 0.5 - hall.Mound.X, dz = z + 0.5 - hall.Mound.Z;
            if (hall.Mound.High > 0 && dx * dx + dz * dz < hall.Mound.R * hall.Mound.R || OnRubble(hall, x, z)) gravel = -0.25;
        }
        if (n > gravel) return BlockIds.Gravel;
        if (n > -0.42) return null;
        return Hashing.Unit(Seed + 2512, x >> 4, y >> 3, z >> 4) switch { < 0.5 => BlockIds.Sand, < 0.85 => Soil.Dirt(0), _ => clay };
    }

    // ---------------- Eingänge ----------------

    /// <summary>Anteil der Felder auf dem Felssaum eines Eingangs, auf denen herabgefallene Steine liegen.</summary>
    private const double RimStones = 0.09;

    /// <summary>Auf dem Felssaum eines Eingangs wächst nichts: was die Oberfläche dort schon gesetzt hat, kommt weg, dafür liegen hier Steine (<paramref name="stones"/>, sonst Luft).</summary>
    private static void ClearRim(Chunk chunk, int lx, int ly, int lz, ushort stones)
    {
        ushort above = chunk.Get(lx, ly, lz);
        if (above != BlockIds.Air && BlockRegistry.Get(above).Material != BlockMaterial.Plant) return;
        chunk.Set(lx, ly, lz, stones);
    }

    /// <summary>Geht es neben dieser Stelle mindestens zwei Blöcke hinab? An steilen Wänden bleibt kein Kies liegen.</summary>
    private static bool IsLedge(CaveFields caves, int lx, int k, int lz)
    {
        bool Drops(int x, int z) => (uint)x < S && (uint)z < S && caves.Kind[CaveFields.At(x, k - 2, z)] == Hollow.Air;
        return k >= 2 && (Drops(lx - 1, lz) || Drops(lx + 1, lz) || Drops(lx, lz - 1) || Drops(lx, lz + 1));
    }

    /// <summary>
    /// Boden unter freiem Himmel (Trichter, Vorplatz eines Eingangs): oben Gras, weiter unten Kies und Fels, dazwischen Farn, hohes
    /// Gras und Steine.
    /// </summary>
    private void DressMouth(Chunk chunk, ref RockColumns? rocks, int lx, int lz, int x0, int y0, int z0, int floor, int h, bool ledge)
    {
        int x = x0 + lx, z = z0 + lz, f = floor - y0, deep = h + 1 - floor;
        if (f < 1 || f > S) return;
        ushort below = chunk.Get(lx, f - 1, lz);
        double r = Hashing.Unit(Seed + 2521, x, 0, z), n = _cave2.Noise(x / 5.0, 1.5, z / 5.0);
        if (Soil.IsDirt(below) && r > 0.12 * deep - 0.1)
        {
            // bewachsen wie das Land ringsum, auch in anderen Klimazonen
            ushort top = Soil.Grass(Soil.Tier(below)), under = below;
            int soil = 3;
            ClimateGround(x, z, h, 0, false, false, ref top, ref under, ref soil);
            below = top;
        }
        else if (BlockRegistry.IsRock(below) && n > 0.05 && !ledge) below = BlockIds.Gravel;
        chunk.Set(lx, f - 1, lz, below);
        if (f >= S || chunk.Get(lx, f, lz) != BlockIds.Air) return;
        double p = Hashing.Unit(Seed + 2522, x, 0, z);
        if (ClimatePlant(x, z, h, below) is { } plant) chunk.Set(lx, f, lz, plant);
        else if (Soil.IsGrass(below)) chunk.Set(lx, f, lz, p < 0.35 ? BlockIds.TallGrass : p < 0.35 + 0.04 * deep ? BlockIds.Fern : BlockIds.Air);
        else if (BlockRegistry.IsOpaque(below) && p < 0.07) chunk.Set(lx, f, lz, LooseFrom(ref rocks, x, z, h, floor - 1));
    }

    // ---------------- Leuchtendes ----------------

    /// <summary>Anteil der Nester (12er-Würfel) mit Leuchtendem in Gängen und in schimmernden Hallen, Anteil der Felder darin.</summary>
    public const double GlowNests = 0.03, HallGlowNests = 0.5, ShroomsInNest = 0.13, ThreadsInNest = 0.2;

    /// <summary>
    /// Wächst hier Leuchtendes: Pilze am Boden, Glühwürmchenfäden an der Decke? In Nestern, mehr in schimmernden Hallen. An Schachträndern
    /// immer Pilze: wo es am Boden blau leuchtet, geht es daneben hinunter.
    /// </summary>
    private bool GlowsHere(CaveFields caves, int x, int y, int z, bool floor)
    {
        double roll = Hashing.Unit(Seed + (floor ? 2531 : 2532), x, y, z);
        if (roll >= 0.45) return false;
        if (floor)
            foreach (var s in caves.Shafts)
            {
                double dx = x + 0.5 - s.X0, dz = z + 0.5 - s.Z0;
                if (Abs(y - s.Top) <= 5 && dx * dx + dz * dz < (s.R + 2.5) * (s.R + 2.5)) return true;
            }
        if (roll >= (floor ? ShroomsInNest : ThreadsInNest)) return false;
        double nests = GlowNests;
        foreach (var hall in caves.Halls)
            if (hall.Shimmers && hall.Box.Touches(x, y, z, x, y, z)) nests = HallGlowNests;
        return Hashing.Unit(Seed + 2533, FloorDiv(x, 12), FloorDiv(y, 12), FloorDiv(z, 12)) < nests;
    }

    // ---------------- Tropfsteine ----------------

    /// <summary>
    /// Tropfsteine: Anteil der Deckenfelder in Gängen und in Hallen; Faktor in Kalk, Kreide, Marmor und Sandstein (tropfendes Wasser löst Kalk),
    /// in Schiefer, Tonstein und Konglomerat und im harten Grundgestein; mehr in Nestern; nie dichter als der letzte Wert.
    /// </summary>
    public const double DripInTunnels = 0.02, DripInHalls = 0.055, DripLime = 2.2, DripSlate = 1.2, DripHard = 0.7, DripNest = 2.6, DripMost = 0.3;

    /// <summary>Ab dieser Tiefe hängen Tropfsteine: darüber kann Erde oder der Sand einer Düne liegen.</summary>
    private const int DripDepth = MaxDeep + 1;

    /// <summary>
    /// Setzt die Tropfsteine eines Hohlraums. Stalaktit und Stalagmit einer Säule hängen am selben Wurf, stehen also untereinander; wo es
    /// niedrig genug ist, wachsen sie manchmal zu einer Säule zusammen. Dicke Stücke sind fest und stehen nur im Innern von Hallen, damit
    /// sie keinen Gang versperren. Liefert, ob auf dem Boden etwas steht.
    /// </summary>
    private bool Dripstones(Chunk chunk, CaveFields caves, ref RockColumns? rocks, in AirRun run, int lx, int lz, int x0, int y0, int z0, int h)
    {
        int x = x0 + lx, z = z0 + lz;
        double roll = Hashing.Unit(Seed + 2541, x, 0, z);
        if (roll >= DripMost || run.High < 2) return false;
        ColumnsOf(ref rocks, x, z).Enter(x, z, h);
        double size = Hashing.Unit(Seed + 2542, x, 0, z);
        int hanging = 0, tall = 0;
        ushort above = 0, below = 0;
        bool roomy = false;
        if (run.Ceiling >= 0 && run.Ceiling <= h - DripDepth)
        {
            above = rocks!.At(run.Ceiling, out _);
            double density = DripDensity(caves, x, run.Ceiling, z, above, out roomy);
            if (roll < density) hanging = DripLength(size, roomy, run.High);
            // Säule vom Boden zur Decke
            if (hanging > 0) above = RockWithVents(x, run.Ceiling, z, above); // nur noch für die Farbe
            if (hanging > 0 && roomy && !run.OnWater && run.Floor >= 0 && run.Ceiling - run.Floor is >= 3 and < CaveFields.Sight && roll < density * 0.4)
            {
                for (int y = run.Floor; y < run.Ceiling; y++)
                    PutDrip(chunk, lx, y - y0, lz, above, y == run.Floor ? DripPart.Thick : y == run.Ceiling - 1 ? DripPart.Thick : DripPart.Pillar, hangs: y > run.Floor);
                return true;
            }
        }
        if (run.Floor >= 0 && !run.OnWater && run.Floor <= h - DripDepth)
        {
            below = rocks!.At(run.Floor - 1, out _);
            // Unter hoher Decke zählt nicht, was dort hängt: der Chunk darunter sieht sie vielleicht nicht, und beide müssen gleich rechnen
            if (roll < DripDensity(caves, x, run.Floor - 1, z, below, out bool wide) * 0.8)
                tall = DripLength(Hashing.Unit(Seed + 2543, x, 0, z), wide, run.High < CaveFields.Sight ? run.High - hanging : run.High);
            if (tall > 0) below = RockWithVents(x, run.Floor - 1, z, below);
        }
        for (int i = 0; i < hanging; i++) PutDrip(chunk, lx, run.Ceiling - 1 - i - y0, lz, above, PartOf(i, hanging, size), hangs: true);
        for (int i = 0; i < tall; i++) PutDrip(chunk, lx, run.Floor + i - y0, lz, below, PartOf(i, tall, size), hangs: false);
        return tall > 0;
    }

    /// <summary>Wie wahrscheinlich an dieser Stelle ein Tropfstein wächst; <paramref name="roomy"/>: mitten in einer Halle.</summary>
    private double DripDensity(CaveFields caves, int x, int y, int z, ushort rock, out bool roomy)
    {
        double share = DripInTunnels;
        roomy = false;
        foreach (var hall in caves.Halls)
        {
            if (!hall.Box.Touches(x, y, z, x, y, z)) continue;
            share = DripInHalls;
            var (wx, wz) = HallWarp(hall, x + 0.5, z + 0.5);
            roomy |= hall.Shape(wx, hall.Floor + 1.5, wz) < -3;
        }
        share *= rock switch { BlockIds.Limestone or BlockIds.Sandstone or Rocks.Chalk or Rocks.Marble => DripLime, BlockIds.Slate or Rocks.Claystone or Rocks.Conglomerate => DripSlate, _ => DripHard };
        if (_cave1.Noise(x / 11.0 - 51, y / 9.0, z / 11.0) > 0.08) share *= DripNest;
        return Min(share, DripMost);
    }

    /// <summary>Länge in Blöcken; es bleiben immer zwei Blöcke frei, außer unter ganz niedrigen Decken, wo nur Zäpfchen hängen.</summary>
    private static int DripLength(double size, bool roomy, int high)
    {
        int length = size < 0.42 ? 1 : size < 0.74 ? 2 : size < 0.92 ? 3 : 4;
        return Max(1, Min(length, Min(roomy ? 4 : 2, high - 3)));
    }

    /// <summary>Das Stück eines Tropfsteins, <paramref name="i"/> Blöcke von seiner Wurzel: außen die Spitze, zur Wurzel hin dicker.</summary>
    private static DripPart PartOf(int i, int length, double size) => (length - 1 - i) switch
    {
        0 => length == 1 && size < 0.3 ? DripPart.Cluster : DripPart.Tip,
        1 => DripPart.Middle,
        2 => i == 0 ? DripPart.Thick : DripPart.Pillar,
        _ => DripPart.Thick,
    };

    private static void PutDrip(Chunk chunk, int lx, int ly, int lz, ushort rock, DripPart part, bool hangs)
    {
        if ((uint)ly < S && chunk.Get(lx, ly, lz) == BlockIds.Air) chunk.Set(lx, ly, lz, BlockIds.Dripstone(rock, part, hangs));
    }

    // ---------------- Kristalle ----------------

    /// <summary>
    /// Grafik-Plan, Teil 33: Kristalle in Höhlen ab dieser Tiefe unter der Oberfläche; Anteil der Kristallnester (16er-Würfel), Anteil
    /// der Boden- und Deckenfelder mit Kristallen darin und außerhalb, Anteil der Amethystnester tief unter dem Meer (vorläufig von Claude).
    /// </summary>
    public const int CrystalDepth = 12;
    public const double CrystalNestShare = 0.1, CrystalInNest = 0.3, CrystalElsewhere = 0.004, AmethystNestShare = 0.3;

    /// <summary>Wurf für die Form eines Kristalls in einem Nest (<see cref="MoreCrystals.Grown"/>).</summary>
    private double CrystalForm(int x, int y, int z) => Hashing.Unit(Seed + 338, x, y, z);

    /// <summary>
    /// Grafik-Plan, Teil 33 (Vintage Story: Quarzkristalle in Höhlen): auf Höhlenboden über Fels stehen, unter Felsdecken hängen
    /// Kristallgruppen, in Nestern dicht, sonst vereinzelt; tief unter dem Meer sind manche Nester aus Amethyst.
    /// </summary>
    private void Crystal(Chunk chunk, int lx, int ly, int lz, int x, int y, int z, int h)
    {
        if (ly < 1 || ly >= S - 1 || y > h - CrystalDepth || chunk.Get(lx, ly, lz) != BlockIds.Air) return;
        bool floor = BlockRegistry.IsRock(chunk.Get(lx, ly - 1, lz)), ceiling = BlockRegistry.IsRock(chunk.Get(lx, ly + 1, lz));
        if (!floor && !ceiling) return;
        int nx = x >> 4, ny = y >> 4, nz = z >> 4;
        bool nest = Hashing.Unit(Seed + 331, nx, ny, nz) < CrystalNestShare;
        if (Hashing.Unit(Seed + 332, x, y, z) >= (nest ? CrystalInNest : CrystalElsewhere))
        {
            if (!nest) QuartzVug(chunk, lx, ly, lz, x, y, z, floor, ceiling); // Bauen und Deko: Rosen- und Rauchquarz (TerrainGenerator.Glaze.cs)
            return;
        }
        bool amethyst = nest && y < Sea - 16 && Hashing.Unit(Seed + 333, nx, ny, nz) < AmethystNestShare;
        bool hang = ceiling && (!floor || Hashing.Unit(Seed + 334, x, y, z) < 0.5);
        chunk.Set(lx, ly, lz, MoreCrystals.Grown(amethyst ? hang ? BlockIds.AmethystHanging : BlockIds.Amethyst : hang ? BlockIds.QuartzHanging : BlockIds.Quartz, hang, nest ? CrystalForm(x, y, z) : 1));
    }
}
