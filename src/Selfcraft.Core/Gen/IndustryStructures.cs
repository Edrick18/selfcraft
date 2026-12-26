using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Bauwerke der Epoche Industrie: die Fabrikruine (Ziegelhalle mit Schornstein) und der Wasserturm. Von den Maschinen darin
/// sind nur Trümmer übrig (<see cref="Wrecks"/>): Man sieht, was hier einmal lief, aber es arbeitet nicht, gibt kein Metall und lässt sich nicht herrichten.
/// Zahlen vorläufig, von Claude gesetzt.
/// </summary>
public static class IndustryStructures
{
    public static IEnumerable<StructureDef> Defs() => [Factory, Tower];

    private const ushort Stone = BlockIds.Stone, Limestone = BlockIds.Limestone, Gravel = BlockIds.Gravel, Brick = BlockIds.BrickWall;
    private const ushort Planks = BlockIds.Planks, Beam = BlockIds.LogPlaced, Air = BlockIds.Air;

    private static readonly ushort[] Boards = [Planks, Planks, BlockIds.PinePlanks];

    private static ushort Board(StructureContext c, int x, int y, int z) => LateRuin.Pick(c, x, y, z, Boards);

    // ---------------- Fabrikruine ----------------

    public static readonly StructureDef Factory = new("factory_ruin", "Fabrikruine", Epoch.Industry, 22, BuildFactory)
    {
        Weight = 0.6,
        MaxSlope = 3,
        Up = 18,
        Down = 6,
        About = "Eine verlassene Fabrikhalle aus Ziegeln mit hohem Schornstein: drinnen rosten und modern eine Dampfmaschine, ein Sägewerk, eine Drahtzieherei und ein Förderband vor sich hin, dazwischen ein kalter Brennofen; auf der Galerie, im Kontor und im Heizraum liegen noch Kisten.",
    };

    // Plan: die Halle liegt bei x −18 bis 6, z −8 bis 8 (Ladetor im Süden), der Schornstein bei x 8 bis 10, z −6 bis −4, das Kontor
    // in der Südwestecke der Halle, die Galerie an der Nordwand.
    private static void BuildFactory(StructureContext c)
    {
        c.Pad(-21, -21, 21, 21, clear: 16);
        Hall(c);
        Chimney(c);
        Gallery(c);
        Office(c);
        Machines(c);
        Yard(c);
        c.Marker(0, 1, 0, MarkerKind.Center);
    }

    private static int HallTop(StructureContext c, int x, int z) => System.Math.Max(5, LateRuin.Decayed(c, x, z, 9, 0.56, out _, 61));

    private static void Hall(StructureContext c)
    {
        for (int z = -8; z <= 8; z++)
        for (int x = -18; x <= 6; x++)
        {
            bool wall = x == -18 || x == 6 || z == -8 || z == 8;
            c.Foundation(x, z, Stone, 5);
            if (!wall)
            {
                double r = c.Roll(x, 0, z, 4);
                c.Set(x, 0, z, r < 0.50 ? Stone : r < 0.80 ? Gravel : Limestone);
                continue;
            }
            int top = HallTop(c, x, z);
            for (int y = 0; y <= top; y++) c.Set(x, y, z, y <= 1 ? LateRuin.Mix(c, x, y, z, Stone, Brick, BlockIds.Granite) : LateRuin.Mix(c, x, y, z, Brick, Stone, Limestone));
            // Ranken an den heilen Außenseiten
            if (top >= 7 && c.Chance(0.15, x, 12, z))
            {
                var (ox, oz) = x == -18 ? (-1, 0) : x == 6 ? (1, 0) : z == -8 ? (0, -1) : (0, 1);
                LateRuin.Vines(c, x + ox, top, z + oz, 2 + (int)(c.Roll(x, 13, z) * 4));
            }
        }
        c.Box(-10, 1, 8, -6, 4, 8, Air);   // das Ladetor im Süden
        c.Box(-18, 1, -1, -18, 3, 0, Air); // ein Durchbruch im Westen
        // Dachbinder: nur Stümpfe, die von der Wand ins Leere ragen, und nur dort, wo die Wand ganz steht
        foreach (int x in new[] { -15, -9, -3, 3 })
        foreach (int z in new[] { -8, 8 })
        {
            if (HallTop(c, x, z) != 9) continue;
            int len = 2 + (int)(c.Roll(x, 14, z) * 5);
            for (int k = 0; k < len; k++) c.Set(x, 10, z < 0 ? z + k : z - k, Beam);
        }
        // Fackelhalter an der Innenseite (die Wand steht überall mindestens bis Höhe 5)
        c.Holder(-6, 3, -7, 0, lit: true);
        c.Holder(2, 3, -7, 0, lit: false);
        c.Holder(1, 3, 7, 2, lit: true);
        c.Holder(-17, 3, 4, 3, lit: false);
    }

    private static void Chimney(StructureContext c)
    {
        for (int z = -6; z <= -4; z++)
        for (int x = 8; x <= 10; x++)
        {
            c.Foundation(x, z, Stone, 5);
            if (x == 9 && z == -5)
            {
                c.Set(x, 0, z, Stone);
                continue;
            }
            int top = x == 10 && z == -6 ? 16 : System.Math.Max(9, LateRuin.Decayed(c, x, z, 16, 0.30, out _, 51)); // die Nordostecke steht ganz
            for (int y = 0; y <= top; y++) c.Set(x, y, z, LateRuin.Mix(c, x, y, z, Brick, Stone, Limestone));
        }
        c.Box(9, 1, -5, 9, 18, -5, Air);    // innen hohl
        c.Box(9, 1, -4, 9, 2, -4, Air);     // die Tür zum Heizraum
        c.Chest(9, 1, -5, rich: false);
        c.Marker(9, 1, -3, MarkerKind.Spawn);
        LateRuin.Mound(c, 14, 1, 3, 3, BlockIds.Basalt, Gravel); // die Schlackenhalde des Heizraums
        foreach (var (x, z) in new[] { (11, 1), (14, 4), (16, 3) }) c.Set(x, 1, z, BlockIds.CoalOre); // am Rand ein Rest Steinkohle
    }

    private static void Gallery(StructureContext c)
    {
        // Laufsteg an der Nordwand auf Pfosten; an den Rändern liegen die Bretter immer, in der Mitte nur zum Teil
        foreach (int x in new[] { -12, -6, 0, 3 }) c.Box(x, 1, -3, x, 4, -3, Beam);
        LateRuin.Floor(c, -17, -7, 4, -3, 5, 2, 0.65, (_, _) => true, (x, z) => Board(c, x, 5, z), (x, z) => x == -17 && z == -3);
        LateRuin.Ladder(c, -17, 1, 6, -3, 3);
        c.Chest(-12, 6, -7, rich: false);
        c.Chest(-15, 1, -7, rich: false);
        c.Marker(-10, 6, -6, MarkerKind.Spawn);
    }

    private static void Office(StructureContext c)
    {
        // Kontor: Raum x −17 bis −13, z 2 bis 7, Trennwände bei x = −12 und z = 1
        for (int z = 1; z <= 7; z++)
        for (int x = -17; x <= -12; x++)
        {
            if (x != -12 && z != 1) continue;
            int top = System.Math.Max(2, LateRuin.Decayed(c, x, z, 4, 0.45, out _, 62));
            for (int y = 1; y <= top; y++) c.Set(x, y, z, LateRuin.Mix(c, x, y, z, Brick, Stone, Limestone));
        }
        c.Box(-12, 1, 4, -12, 2, 5, Air);   // die Tür
        c.Chest(-16, 1, 6, rich: true);
        c.Box(-16, 1, 3, -14, 1, 3, Planks);  // ein Schreibtisch
        c.Set(-14, 1, 6, BlockIds.Vessel);
        c.Marker(-14, 1, 5, MarkerKind.Spawn);
    }

    private static void Machines(StructureContext c)
    {
        // die Dampfmaschine auf ihrem Fundament, die Welle nach Westen mit zwei Lücken und abgebrochenen Enden, am Schluss das Sägewerk
        c.Box(3, 0, -1, 5, 0, 1, Stone);
        c.Set(4, 1, 0, RuinWrecks.Faced(c, WreckKind.SteamEngine, 3));
        foreach (int x in new[] { 3, 2 }) c.Set(x, 1, 0, RuinWrecks.Rod(c, WreckKind.Axle, 0, RuinWrecks.Look(c, x, 1, 0, 2)));
        foreach (var (x, held) in new[] { (1, 1), (-1, 3), (-2, 1), (-4, 3) }) c.Set(x, 1, 0, RuinWrecks.Stump(c, held));
        c.Set(-5, 1, 0, RuinWrecks.Faced(c, WreckKind.Sawmill, 1));
        // Speisewasserrohr bis zur Nordwand, einmal gebrochen: Zwischen zwei Brüchen hinge ein Stück in der Luft
        int leak = -2 - RuinWrecks.Look(c, 4, 1, -1, 5);
        for (int z = -1; z >= -7; z--) c.Set(4, 1, z, RuinWrecks.Rod(c, WreckKind.Pipe, 1, z == leak ? 1 : 0));
        // Drahtzieherei mit Wellenstummel, ein zerbrochenes Zahnrad und ein gerissenes Förderband
        c.Set(-10, 1, 4, RuinWrecks.Faced(c, WreckKind.WireDrawer, 0));
        c.Set(-10, 1, 3, RuinWrecks.Rod(c, WreckKind.Axle, 1));
        c.Set(-10, 1, 2, RuinWrecks.Stump(c, 2));
        c.Set(-9, 1, -1, Wrecks.Make(WreckKind.LargeGear));
        for (int x = -8; x <= -3; x++) c.Set(x, 1, 3, RuinWrecks.Along(c, WreckKind.Conveyor, 0, RuinWrecks.Look(c, x, 1, 3, 4)));
        // Brennofen aus gewöhnlichen Ziegeln (Feuerziegel gäben Schamotte) mit offener Kammer nach Norden
        c.Box(-3, 1, 5, -1, 3, 7, Brick);
        c.Box(-2, 1, 5, -2, 2, 6, Air);
        // morsche Fässer und ein Gefäß
        c.Set(5, 1, 3, RuinWrecks.Barrel(c, 5, 1, 3));
        c.Set(5, 1, 4, RuinWrecks.Barrel(c, 5, 1, 4));
        c.Set(1, 1, 5, BlockIds.Vessel);
        c.Chest(3, 1, 6, rich: false);
        c.Marker(-8, 1, 1, MarkerKind.Spawn);
        c.Marker(2, 1, -4, MarkerKind.Spawn);
    }

    private static void Yard(StructureContext c)
    {
        c.Set(-8, 1, 10, RuinWrecks.Barrel(c, -8, 1, 10));
        c.Set(-7, 1, 10, RuinWrecks.Barrel(c, -7, 1, 10));
        c.Box(-14, 1, 11, -11, 1, 11, Beam);
        LateRuin.Mound(c, -3, 12, 2, 2, Brick, Gravel);
        LateRuin.Mound(c, 10, 6, 2, 2, Stone, Gravel);
        LateRuin.Mound(c, -20, 3, 1, 2, Brick, Gravel);
        c.SetChance(0.8, 0, 1, 14, Beam);
    }

    // ---------------- Wasserturm ----------------

    public static readonly StructureDef Tower = new("water_tower", "Wasserturm", Epoch.Industry, 8, BuildTower)
    {
        Weight = 0.9,
        MaxSlope = 3,
        Up = 19,
        Down = 6,
        About = "Ein Wasserturm: ein hölzerner Tank auf vier gemauerten Beinen, halb zerfallen; ein verrostetes Rohr führt hinunter zu den Trümmern einer Dampfmaschine, und eine Leiter steigt zur Luke im Tank.",
    };

    // Plan: vier Beine bei (±3 bis ±4, ±3 bis ±4), der Tank bei y = 12 bis 17, die Leiter im Süden bei x = 3.
    private static void BuildTower(StructureContext c)
    {
        c.Pad(-7, -7, 7, 7, clear: 20);
        foreach (int sx in new[] { -1, 1 })
        foreach (int sz in new[] { -1, 1 })
        foreach (int dx in new[] { 3, 4 })
        foreach (int dz in new[] { 3, 4 })
        {
            int x = sx * dx, z = sz * dz;
            c.Foundation(x, z, Stone, 5);
            for (int y = 0; y <= 11; y++) c.Set(x, y, z, LateRuin.Mix(c, x, y, z, Brick, Stone, Limestone));
            if (dx == 4 && c.Chance(0.5, x, 12, z)) LateRuin.Vines(c, x + sx, 11, z, 3 + (int)(c.Roll(x, 13, z) * 5));
        }
        // Verstrebungen bei y = 4 und 8: von jedem Bein ein Stück entlang der Seite, dazwischen fehlt es
        foreach (int y in new[] { 4, 8 })
        foreach (int side in new[] { -1, 1 })
        foreach (int dir in new[] { -1, 1 })
        {
            int a = 1 + (int)(c.Roll(side, y, dir, 3) * 4), b = 1 + (int)(c.Roll(side, y + 1, dir, 3) * 4);
            for (int k = 0; k < a; k++) c.Set(dir * (2 - k), y, side * 3, Beam);       // entlang x an der Seite z = ±3
            for (int k = 0; k < b; k++) c.Set(side * 3, y, dir * (2 - k), Beam);       // entlang z an der Seite x = ±3
        }
        // Tankboden und Tankwand
        LateRuin.Floor(c, -4, -4, 4, 4, 12, 2, 0.70, (_, _) => true, (x, z) => Board(c, x, 12, z));
        for (int z = -4; z <= 4; z++)
        for (int x = -4; x <= 4; x++)
        {
            if (System.Math.Abs(x) != 4 && System.Math.Abs(z) != 4) continue;
            int h = System.Math.Max(1, LateRuin.Decayed(c, x, z, 5, 0.45, out _, 71));
            for (int y = 13; y <= 12 + h; y++) c.Set(x, y, z, Board(c, x, y, z));
        }
        c.Box(2, 13, 4, 3, 14, 4, Air); // die Luke an der Leiter
        LateRuin.Ladder(c, 3, 1, 13, 5, 0);
        // Fallrohr vom Tank zu dem, was von der Dampfmaschine übrig ist; das Brett darüber hält immer, daran hängt es
        c.Set(0, 12, 0, Board(c, 0, 12, 0));
        int leak = 3 + RuinWrecks.Look(c, 0, 1, 0, 7);
        for (int y = 1; y <= 11; y++) c.Set(0, y, 0, RuinWrecks.Upright(WreckKind.Pipe, y == leak ? 1 : 0));
        c.Set(-2, 1, 0, RuinWrecks.Rod(c, WreckKind.Pipe, 0)); // ein Stück sitzt noch an der Maschine, das bis zum Fallrohr fehlt
        c.Set(-3, 1, 0, RuinWrecks.Faced(c, WreckKind.SteamEngine, 0));
        // Einrichtung
        c.Chest(-3, 13, -3, rich: false);
        c.Set(-5, 1, 2, RuinWrecks.Barrel(c, -5, 1, 2));
        c.Set(-5, 1, 3, RuinWrecks.Barrel(c, -5, 1, 3));
        c.Set(5, 1, -3, BlockIds.Vessel);
        c.Marker(-3, 13, 3, MarkerKind.Spawn);
        c.Marker(1, 1, 3, MarkerKind.Spawn);
        c.Marker(0, 1, 0, MarkerKind.Center);
        LateRuin.Mound(c, 5, 5, 1, 2, Brick, Gravel);
        LateRuin.Mound(c, -6, -5, 1, 2, Stone, Gravel);
    }
}
