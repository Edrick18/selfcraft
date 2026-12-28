using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Bauwerke der Epoche Mechanik: die Mühlenruine (Wasserrad) und die Windmühlen-Ruine. Beide zeigen, wie eine
/// Mühle gebaut war, aber nur noch als Trümmer (<see cref="Wrecks"/>): morsches Rad, morsche Wellen, zersprungener Mahlstein. Nichts davon lässt sich
/// herrichten oder mitnehmen. Zahlen vorläufig, von Claude gesetzt.
/// </summary>
public static class MechanicsStructures
{
    public static IEnumerable<StructureDef> Defs() => [Mill, Windmill];

    private const ushort Stone = BlockIds.Stone, Limestone = BlockIds.Limestone, Gravel = BlockIds.Gravel, Brick = BlockIds.BrickWall;
    private const ushort Planks = BlockIds.Planks, Beam = BlockIds.LogPlaced, Air = BlockIds.Air;

    private static readonly ushort[] Boards = [Planks, Planks, BlockIds.PinePlanks];

    private static ushort Board(StructureContext c, int x, int y, int z) => LateRuin.Pick(c, x, y, z, Boards);

    // ---------------- Mühlenruine ----------------

    public static readonly StructureDef Mill = new("mill_ruin", "Mühlenruine", Epoch.Mechanics, 14, BuildMill)
    {
        Weight = 1,
        MaxSlope = 3,
        Up = 10,
        Down = 6,
        About = "Eine verfallene Wassermühle: ein Mühlhaus aus Stein mit morschem Obergeschoss, daneben ein trockener Mühlgraben mit dem, was vom Wasserrad übrig ist; drinnen liegt ein zersprungener Mahlstein neben seinem morschen Getriebe.",
    };

    // Plan: das Mühlhaus liegt bei x −8 bis 3, z −5 bis 5 (Tür im Süden), der Graben bei x 4 bis 6, das Rad bei x = 5.
    private static void BuildMill(StructureContext c)
    {
        c.Pad(-13, -13, 13, 13, clear: 12);
        Leat(c);
        MillHouse(c);
        MillWorks(c);
        MillFurnish(c);
        c.Marker(0, 1, 0, MarkerKind.Center);
    }

    private static void Leat(StructureContext c)
    {
        c.Box(4, -1, -8, 6, 0, 8, Air);
        c.Box(3, -2, -9, 7, -2, 9, Stone);   // Boden und Ränder
        c.Box(3, -1, -9, 7, 0, -9, Stone);   // das Wehr im Norden
        c.Box(3, -1, 9, 7, 0, 9, Stone);     // und die Mauer im Süden
        c.Box(7, -1, -8, 7, 0, 8, Stone);
        c.Box(3, -1, -8, 3, 0, 8, Stone);
        for (int z = -8; z <= 8; z++)
        for (int x = 4; x <= 6; x++)
            if (System.Math.Abs(z) > 2 && c.Chance(0.30, x, -1, z)) c.Set(x, -1, z, Gravel); // Schlamm und Kies, nicht unter dem Rad
    }

    private static void MillHouse(StructureContext c)
    {
        for (int z = -5; z <= 5; z++)
        for (int x = -8; x <= 3; x++)
        {
            bool wall = x == -8 || x == 3 || z == -5 || z == 5;
            c.Foundation(x, z, Stone, 5);
            if (!wall)
            {
                c.Set(x, 0, z, c.Roll(x, 0, z, 4) < 0.6 ? Stone : c.Roll(x, 1, z, 4) < 0.5 ? Limestone : Gravel);
                continue;
            }
            int top = x == 3 && System.Math.Abs(z) <= 3 ? 8 : System.Math.Max(5, LateRuin.Decayed(c, x, z, 8, 0.50, out _, 31));
            for (int y = 0; y <= top; y++) c.Set(x, y, z, LateRuin.Mix(c, x, y, z, Stone, Brick, Limestone));
            // Ranken an den Außenseiten im Westen und Norden
            if (top >= 6 && (x == -8 || z == -5) && c.Chance(0.35, x, 12, z))
                LateRuin.Vines(c, x == -8 ? x - 1 : x, top, x == -8 ? z : z - 1, 2 + (int)(c.Roll(x, 13, z) * 3));
        }
        c.Box(-4, 1, 5, -3, 3, 5, Air);   // die Tür im Süden
        c.Box(-8, 1, 0, -8, 2, 1, Air);   // ein Durchbruch im Westen
        foreach (int x in new[] { -5, -1 }) c.Box(x, 2, -5, x, 3, -5, Air); // Fensterschlitze im Norden

        // Balken unter dem Obergeschoss, dann der Boden mit morschen Stellen
        foreach (int z in new[] { -3, 0, 3 }) c.Box(-7, 4, z, 2, 4, z, Beam);
        LateRuin.Floor(c, -7, -4, 2, 4, 5, 2, 0.55, (_, _) => true, (x, z) => Board(c, x, 5, z), (x, z) => x == -6 && z == -4);
        LateRuin.Ladder(c, -6, 1, 6, -4, 0);
        // Fackelhalter an der Innenseite (die Wand steht dort immer bis Höhe 5)
        c.Holder(-3, 2, -4, 0, lit: true);
        c.Holder(1, 3, 4, 2, lit: false);
        // Schutt vor den Breschen und vor dem Haus
        LateRuin.Mound(c, -11, 2, 2, 2, Stone, Gravel);
        LateRuin.Mound(c, -3, 8, 2, 2, Limestone, Gravel);
        LateRuin.Mound(c, 0, -8, 2, 2, Stone, Gravel);
    }

    private static void MillWorks(StructureContext c)
    {
        // der Rest des Rades an seiner Welle
        c.Set(5, 1, 0, RuinWrecks.Along(c, WreckKind.WaterWheel, 0));
        // die Welle vom Rad durch die Wand zum Getriebe; ein Stück (x = 1) fehlt, das davor ist abgebrochen
        c.Set(4, 1, 0, RuinWrecks.Rod(c, WreckKind.Axle, 0));
        c.Set(3, 1, 0, RuinWrecks.Rod(c, WreckKind.Axle, 0));
        c.Set(2, 1, 0, RuinWrecks.Stump(c, 1));
        c.Set(0, 1, 0, RuinWrecks.Gear(c, 1, up: true));
        c.Set(-1, 1, 0, RuinWrecks.Faced(c, WreckKind.Millstone, 0)); // saß einmal auf dem Getriebe und ist heruntergefallen
    }

    private static void MillFurnish(StructureContext c)
    {
        c.Chest(-7, 1, -3, rich: false);
        c.Chest(-7, 6, 1, rich: false);
        c.Set(-7, 1, 3, RuinWrecks.Barrel(c, -7, 1, 3));
        c.Set(-6, 1, 3, RuinWrecks.Barrel(c, -6, 1, 3));
        c.Set(-7, 1, 2, BlockIds.Vessel);
        c.Set(-3, 1, -4, MachineFacings.Make(BlockIds.Trough, c.Rotation));
        c.Marker(-3, 1, 2, MarkerKind.Spawn);
        c.Marker(-6, 6, 3, MarkerKind.Spawn);
        // Bruchstücke des Rades und der Schaufeln liegen im Hof
        c.Box(9, 1, -4, 11, 1, -4, Beam);
        c.Box(10, 1, 3, 10, 1, 6, Planks);
        c.SetChance(0.8, 11, 1, 5, Beam);
    }

    // ---------------- Windmühlen-Ruine ----------------

    public static readonly StructureDef Windmill = new("windmill_ruin", "Windmühlen-Ruine", Epoch.Mechanics, 9, BuildWindmill)
    {
        Weight = 0.8,
        MaxSlope = 3,
        Up = 16,
        Down = 6,
        About = "Ein runder Mühlenturm aus Ziegeln: die Segel sind abgefallen und liegen im Gras, nur die morsche Nabe sitzt noch oben; die alte Welle reicht durch drei Böden hinab bis zum zersprungenen Mahlstein im Erdgeschoss.",
    };

    private static bool Inner(int x, int z) => x * x + z * z <= 10;

    // Plan: der Turm hat Mitte (0, 0), Wand bei Abstand 3,3 bis 4,2, die Tür liegt im Norden, die Nabe sitzt im Süden bei (0, 12, 5).
    private static void BuildWindmill(StructureContext c)
    {
        c.Pad(-8, -8, 8, 8, clear: 17);
        const int full = 14;
        for (int dz = -4; dz <= 4; dz++)
        for (int dx = -4; dx <= 4; dx++)
        {
            int d = dx * dx + dz * dz;
            if (d > 18) continue;
            c.Foundation(dx, dz, Stone, 5);
            if (d <= 10)
            {
                c.Set(dx, 0, dz, c.Roll(dx, 0, dz, 4) < 0.65 ? Stone : Limestone);
                continue;
            }
            bool hubSide = dz >= 3 && System.Math.Abs(dx) <= 2;
            int top = hubSide ? full : System.Math.Max(9, LateRuin.Decayed(c, dx, dz, full, 0.62, out _, 41));
            for (int y = 0; y <= top; y++) c.Set(dx, y, dz, LateRuin.Mix(c, dx, y, dz, Brick, Stone, Limestone));
            // Ranken an den Außenseiten (nicht an der Nabenseite)
            if (!hubSide && top >= 10 && c.Chance(0.25, dx, 12, dz))
            {
                int ox = System.Math.Abs(dx) >= System.Math.Abs(dz) ? System.Math.Sign(dx) : 0, oz = ox == 0 ? System.Math.Sign(dz) : 0;
                if ((dx + ox) * (dx + ox) + (dz + oz) * (dz + oz) > 18)
                    LateRuin.Vines(c, dx + ox, top, dz + oz, 2 + (int)(c.Roll(dx, 13, dz) * 4));
            }
        }
        c.Box(-1, 1, -4, 0, 2, -4, Air); // die Tür im Norden
        foreach (int sx in new[] { -3, 3 })
        foreach (int sz in new[] { -3, 3 })
        foreach (int y in new[] { 3, 7 })
            c.Clear(sx, y, sz); // Schießscharten und Fensterschlitze in den Schrägen

        // Böden bei y = 5 und 9, mit Leitern; die zweite Leiter steht auf der anderen Seite
        LateRuin.Floor(c, -3, -3, 3, 3, 5, 2, 0.60, Inner, (x, z) => Board(c, x, 5, z), (x, z) => x == -3 && z == 0);
        LateRuin.Floor(c, -3, -3, 3, 3, 9, 2, 0.45, Inner, (x, z) => Board(c, x, 9, z), (x, z) => x == 3 && z == 0);
        LateRuin.Ladder(c, -3, 1, 6, 0, 3);
        LateRuin.Ladder(c, 3, 6, 10, 0, 1);

        // Der alte Kraftweg: Nabe, Welle durch die Südwand, Winkelgetriebe, senkrechte Welle zum Mahlstein im Erdgeschoss
        c.Set(0, 12, 5, RuinWrecks.Faced(c, WreckKind.WindHub, 0));
        for (int z = 1; z <= 4; z++) c.Set(0, 12, z, RuinWrecks.Rod(c, WreckKind.Axle, 1, RuinWrecks.Look(c, 0, 12, z, 2)));
        c.Set(0, 12, 0, RuinWrecks.Gear(c, 2, up: false));
        for (int y = 2; y <= 11; y++) c.Set(0, y, 0, RuinWrecks.Upright(WreckKind.Axle, RuinWrecks.Look(c, 0, y, 0, 2)));
        c.Set(0, 1, 0, RuinWrecks.Faced(c, WreckKind.Millstone, 2)); // der Tür zugewandt

        // Einrichtung
        c.Chest(2, 1, 2, rich: false);
        c.Chest(-2, 6, 2, rich: true);
        c.Chest(-2, 10, 2, rich: false);
        c.Set(2, 1, -2, RuinWrecks.Barrel(c, 2, 1, -2));
        c.Set(-2, 1, -2, RuinWrecks.Barrel(c, -2, 1, -2));
        c.Set(-2, 1, 2, BlockIds.Vessel);
        c.Holder(0, 3, -3, 0, lit: true);
        c.Holder(0, 7, 3, 2, lit: false);
        c.Marker(-1, 1, 2, MarkerKind.Spawn);
        c.Marker(1, 6, -2, MarkerKind.Spawn);
        c.Marker(2, 10, -2, MarkerKind.Spawn);
        c.Marker(0, 1, 0, MarkerKind.Center);

        // die abgefallenen Segel und Schutt
        c.Box(-6, 1, 6, -2, 1, 6, Beam);
        c.Box(2, 1, 7, 6, 1, 7, Planks);
        LateRuin.Mound(c, 5, -5, 2, 2, Stone, Gravel);
        LateRuin.Mound(c, -6, -2, 2, 2, Brick, Gravel);
    }
}
