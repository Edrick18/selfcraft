using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using B = Selfcraft.Core.World.BlockIds;
using K = Selfcraft.Core.Gen.BronzeIronCanvas;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Bauwerke der Epoche Eisen (Mittelalter): behauener Stein, Ziegel, Eisen und Holz. Wachturm, Kapelle mit Friedhof und Gruft, Stollen,
/// verlassene Schmiede. Wie bei der Bronzezeit alles verfallen (Schäden in Flecken, Schutt, Ranken), dazu alte Fackelhalter an den Wegen.
/// Die Zahlen (Größen, Gewichte, Wahrscheinlichkeiten) sind vorläufig, von Claude gesetzt.
/// </summary>
public static class IronAgeStructures
{
    public static IEnumerable<StructureDef> Defs() =>
    [
        new("watchtower", "Wachturm-Ruine", Epoch.Iron, 8, Watchtower)
        {
            Weight = 1.2, MaxSlope = 2, Up = 17, Down = 2,
            About = "Die Ruine eines runden Wachturms aus behauenem Stein: durchgebrochene Holzböden, Leitern, alte Fackelhalter und oben, zwischen den Zinnen, eine Truhe.",
        },
        new("chapel", "Kapelle", Epoch.Iron, 13, Chapel)
        {
            Weight = 0.7, MaxSlope = 2, Up = 11, Down = 5,
            About = "Eine verfallene Kapelle mit Turmstumpf und Chor, davor ein überwachsener Friedhof; unter dem Chor liegt eine Gruft mit Särgen und Truhen.",
        },
        new("mine_entrance", "Stollen", Epoch.Iron, 10, MineEntrance)
        {
            Weight = 1.0, MaxSlope = 2, Up = 5, Down = 6,
            About = "Der Eingang eines alten Bergwerks: eine Rampe führt in einen Stollen mit Holzstützen, verrosteten Schienen und Erzbrocken, am Ende liegt eine Truhe.",
        },
        new("smithy_ruin", "Verlassene Schmiede", Epoch.Iron, 9, SmithyRuin)
        {
            Weight = 1.2, MaxSlope = 2, Up = 9, Down = 2,
            About = "Eine verfallene Schmiede aus Ziegeln: die gemauerte Esse mit ihrem Schornstein steht noch, kalt und leer, dazu ein Klotz ohne Amboss, etwas Kohle und morsche Fässer, in den Ecken Truhen.",
        },
    ];

    // ---------------- Wachturm ----------------

    private static void Watchtower(StructureContext c)
    {
        var v = new K(c, 17, 2);
        var (_, planks, _) = BronzeAgeStructures.Wood(c);
        v.Terrace(K.Round(0, 0, 6.6), 1);

        // Zwinger: niedriger Ring aus Trockenmauer, im Süden offen
        for (int z = -7; z <= 7; z++)
        for (int x = -7; x <= 7; x++)
        {
            if (!K.OnRing(x, z, 6) || z > 0 && System.Math.Abs(x) <= 2) continue;
            v.Found(x, z, B.Stone, 2);
            v.WallColumn(x, z, 1, 2, B.DryStoneWall, B.Stone, 0.95, 5, 0.3);
        }

        // der Turm: Granitsockel, Stein mit Ziegelbändern auf Höhe der Böden, Zinnen; nach Südosten abgebrochen; hinter der Leiter heil
        for (int z = -4; z <= 4; z++)
        for (int x = -4; x <= 4; x++)
        {
            if (!K.OnRing(x, z, 4)) continue;
            bool ladderWall = z == -4 && System.Math.Abs(x) <= 1, door = z == 4 && x <= 0 && x >= -1;
            double sector = System.Math.Max(0, System.Math.Cos(System.Math.Atan2(z, x) - 0.5));
            double ruin = ladderWall ? 0 : 0.2 + 0.55 * sector;
            v.Found(x, z, B.Granite, 2);
            if (!door)
            {
                v.Set(x, 1, z, B.Granite);
                v.Set(x, 2, z, v.Roll(x, 2, z, 3) < 0.7 ? B.Granite : B.Stone);
            }
            int keep = v.WallColumn(x, z, 3, 13, B.Stone, v.Pick(x, 0, z, 4, B.Limestone, B.Granite, B.Slate), ruin, 61, 0.22);
            foreach (int by in new[] { 5, 10 })
                if (keep > by - 3) v.Set(x, by, z, B.BrickWall);
            if (((x + z) & 1) != 0 && keep >= 13) v.Clear(x, 15, z, x, 15, z); // Zinnen mit Lücken
        }
        // Schießscharten und Fenster
        foreach (int wy in new[] { 3, 8, 13 })
        {
            v.Clear(4, wy, 0, 4, wy + 1, 0);
            v.Clear(-4, wy, 0, -4, wy + 1, 0);
            if (wy > 3)
            {
                v.Clear(3, wy, -3, 3, wy + 1, -3);
                v.Clear(-3, wy, -3, -3, wy + 1, -3);
            }
        }

        // Innenraum: Pflaster unten, Holzböden mit Löchern (die Nordseite hält, dort geht es zur Leiter), Leiter im Norden
        for (int z = -3; z <= 3; z++)
        for (int x = -3; x <= 3; x++)
        {
            if (!K.InDisc(x, z, 3)) continue;
            v.Set(x, 0, z, v.Pick(x, 0, z, 70, B.Stone, B.Stone, B.Gravel, B.Slate));
            foreach (int fy in new[] { 5, 10 })
            {
                if (x == 0 && z == -3) continue;
                if (z <= -1 || v.Wear(x, z, 71 + fy, 3) < 0.6) v.Set(x, fy, z, (x + z) % 2 == 0 ? planks : B.LogPlaced);
            }
        }
        v.Ladder(0, 1, 11, -3, 0, LadderKind.Stick);
        v.Reserve(-1, -3, 1, -1);

        // Halter an der Treppe der oberen Stockwerke (unten bleibt es dunkel), Truhen, Hausrat
        v.HolderOnWall(1, 7, -3);
        v.HolderOnWall(-1, 12, -3, lit: false);
        v.Chest(2, 11, -2, rich: true);
        v.Chest(-2, 6, -2);
        v.Set(-2, 1, 2, RuinWrecks.Barrel(c, -2, 1, 2));
        v.Set(2, 1, -1, B.Vessel);
        v.Set(-3, 5, 0, B.LogPlaced); // unter dem Fass hält der Boden
        v.Set(-3, 6, 0, RuinWrecks.Barrel(c, -3, 6, 0));
        for (int z = -3; z <= 3; z++)
        for (int x = -3; x <= 3; x++)
        {
            if (!K.InDisc(x, z, 3)) continue;
            v.Debris(x, 1, z, 0.1, planks, 11);
            v.Grow(x, 1, z, 0.1, 12);
        }
        v.Marker(-1, 1, 1, MarkerKind.Spawn);
        v.Marker(1, 1, 2, MarkerKind.Center);

        // Schutt: wo der Turm abgebrochen ist, liegen die Steine am Boden
        for (int z = -6; z <= 6; z++)
        for (int x = -6; x <= 6; x++)
        {
            if (K.InDisc(x, z, 4) || x * x + z * z > 40) continue;
            double sector = System.Math.Max(0, System.Math.Cos(System.Math.Atan2(z, x) - 0.5));
            v.Rubble(x, z, 0.05 + 0.4 * sector, v.Pick(x, 0, z, 13, B.Stone, B.Stone, B.BrickWall), 14);
        }
        v.GrowArea(-6, -6, 6, 6, 0.1, 51);
        v.Vines(74, 0.6);
        v.Tufts(83, B.Leaves, 0.75, 0.4);
        v.Flush();
    }

    // ---------------- Kapelle ----------------

    private static void Chapel(StructureContext c)
    {
        var v = new K(c, 11, 5);
        var (_, planks, _) = BronzeAgeStructures.Wood(c);
        v.Shift(3, -4);
        v.Terrace(K.Rect(-13, -5, 8, 13), 2);
        const ushort lime = B.Limestone, stone = B.Stone, sand = B.Sandstone;

        // Schiff: x −8..2, z −4..4, Mauern 6 hoch; die Ostwand trägt den Giebel über dem Chorbogen
        for (int z = -4; z <= 4; z++)
        for (int x = -8; x <= 2; x++)
        {
            if (!(x == -8 || x == 2 || z == -4 || z == 4) || x == -8 && System.Math.Abs(z) <= 2) continue;
            int h = x == 2 && System.Math.Abs(z) <= 3 ? 10 - System.Math.Abs(z) : 6;
            int y0 = z == 4 && (x == -5 || x == -4) ? 4 : x == 2 && System.Math.Abs(z) <= 1 ? 5 : 1;
            v.Found(x, z, stone, 5);
            v.WallColumn(x, z, y0, h - y0 + 1, lime, v.Chance(0.5, x, 8, z) ? sand : stone, 0.42 + 0.2 * v.Wear(x, z, 120), 121, 0.22);
        }
        // Turmstumpf im Westen: Mauern bis 9, stark abgebrochen; Durchgang ins Schiff und Portal nach Westen
        for (int z = -2; z <= 2; z++)
        for (int x = -12; x <= -8; x++)
        {
            if (!(x == -12 || x == -8 || z == -2 || z == 2)) continue;
            int y0 = x == -8 && System.Math.Abs(z) <= 1 ? 4 : x == -12 && z == 0 ? 3 : 1;
            v.Found(x, z, stone, 5);
            v.WallColumn(x, z, y0, 9 - y0 + 1, lime, stone, 0.68, 122, 0.25);
        }
        // Chor: x 3..7, z −3..3, Mauern 5 hoch, Ostgiebel
        for (int z = -3; z <= 3; z++)
        for (int x = 3; x <= 7; x++)
        {
            if (!(x == 7 || z == -3 || z == 3)) continue;
            int h = x == 7 && System.Math.Abs(z) <= 2 ? 8 - System.Math.Abs(z) : 5;
            v.Found(x, z, stone, 5);
            v.WallColumn(x, z, 1, h, lime, v.Chance(0.5, x, 9, z) ? sand : stone, 0.45 + 0.2 * v.Wear(x, z, 123), 124, 0.22);
        }
        // Fensteröffnungen
        foreach (int x in new[] { -6, -2, 0 }) v.Clear(x, 3, 4, x, 5, 4);
        foreach (int x in new[] { -6, -4, -2, 0 }) v.Clear(x, 3, -4, x, 5, -4);
        v.Clear(7, 3, -1, 7, 6, 1);
        v.Clear(5, 3, 3, 5, 4, 3);
        v.Clear(5, 3, -3, 5, 4, -3);
        v.Clear(-10, 5, -2, -10, 6, -2);
        v.Clear(-10, 5, 2, -10, 6, 2);

        // Boden: Schiff mit Mittelgang, Chor, Turm; Lücken, durch die das Gras kommt
        for (int z = -3; z <= 3; z++)
        for (int x = -7; x <= 1; x++)
            if (!(x >= -4 && x <= -1 && (z == 1 || z == 2)) && v.Wear(x, z, 125, 3) < 0.8)
                v.Set(x, 0, z, z == 0 ? B.Granite : v.Pick(x, 0, z, 126, stone, lime, B.Slate));
        for (int z = -2; z <= 2; z++)
        for (int x = 3; x <= 6; x++) v.Set(x, 0, z, v.Roll(x, 0, z, 127) < 0.8 ? sand : lime);
        for (int z = -1; z <= 1; z++)
        for (int x = -11; x <= -9; x++) v.Set(x, 0, z, stone);
        // Bänke, Altar, Fackelhalter
        foreach (int x in new[] { -6, -5, -3, -2 })
        foreach (int z in new[] { -2, 2 })
            if (!(x >= -4 && x <= -1 && z == 2)) v.SetChance(0.55, x, 1, z, planks);
        v.Fill(5, 1, -1, 5, 1, 1, lime);
        v.Set(5, 2, 0, B.Slate);
        v.Set(4, 1, 0, B.LooseStones);
        v.HolderOnWall(6, 3, -2);
        v.HolderOnWall(6, 3, 2, lit: false);
        v.HolderOnWall(-7, 3, -3);
        v.HolderOnWall(1, 3, 3, lit: false);
        v.HolderOnWall(-7, 3, 3);

        // Gebälk: ein paar Dachbalken ragen noch quer über das Schiff
        foreach (int x in new[] { -6, -2 })
        for (int z = -4; z <= 4; z++) v.SetChance(0.8, x, 7, z, B.LogPlaced);

        // Gruft: Treppe im Schiff (Stufen aus Stein) hinab, Halle unter dem Chor mit Särgen und Truhen
        for (int y = -5; y <= -1; y++)
        for (int z = -3; z <= 3; z++)
        for (int x = -1; x <= 7; x++) v.Set(x, y, z, v.Pick(x, y, z, 128, lime, stone, lime, sand));
        v.Clear(0, -4, -2, 6, -2, 2);
        for (int k = 1; k <= 4; k++)
        {
            int sx = -5 + k;
            for (int z = 1; z <= 2; z++)
            {
                v.Clear(sx, 1 - k, z, sx, 1, z);
                v.Set(sx, -k, z, stone);
            }
            for (int y = -k; y <= 0; y++)
            {
                v.Set(sx, y, 0, stone);
                v.Set(sx, y, 3, stone);
            }
        }
        foreach (int sx in new[] { 1, 4 })
        {
            v.Fill(sx, -4, -2, sx + 1, -4, -2, sand);
            v.Fill(sx, -3, -2, sx + 1, -3, -2, B.Slate);
        }
        v.Chest(6, -4, 0, rich: true);
        v.Chest(0, -4, -2);
        v.Chest(4, -4, 2);
        v.Set(6, -4, -2, B.Vessel);
        v.Set(3, -4, 2, B.LooseStones);
        v.Holder(-3, 0, 1, 0, lit: false);
        v.Holder(-2, -1, 2, 2, lit: false);
        v.Marker(3, -4, 0, MarkerKind.Spawn);
        v.Marker(-10, 1, 0, MarkerKind.Spawn);
        v.Marker(-4, 1, -1, MarkerKind.Center);

        // Friedhof: Mauer mit Tor, Gräber in Reihen, Wegkreuz, Weg vom Südportal
        for (int z = 5; z <= 12; z++)
        for (int x = -12; x <= 0; x++)
        {
            if (!(z == 12 || x == -12 || x == 0) || z == 12 && x >= -5 && x <= -4) continue;
            v.Found(x, z, stone, 2);
            bool gatePost = z == 12 && (x == -6 || x == -3);
            v.WallColumn(x, z, 1, gatePost ? 3 : 2, B.DryStoneWall, stone, gatePost ? 0.2 : 0.8, 131, 0.3);
        }
        for (int z = 5; z <= 12; z++)
        for (int x = -5; x <= -4; x++) if (v.Roll(x, 0, z, 132) < 0.85) v.Set(x, 0, z, B.Gravel);
        v.Reserve(-5, 5, -4, 13);
        for (int row = 0; row < 2; row++)
        {
            int gz = row == 0 ? 7 : 10;
            for (int gx = -11; gx <= -1; gx += 2)
            {
                if (gx == -5) continue;
                double r = v.Roll(gx, 0, gz, 133);
                v.Set(gx, 1, gz + 1, v.Roll(gx, 1, gz, 134) < 0.6 ? B.Dirt : B.Gravel);
                ushort sid = v.Pick(gx, 2, gz, 135, B.Slate, stone, B.Granite, lime);
                if (r < 0.12) continue;
                v.Set(gx, 1, gz, sid);
                if (r > 0.38) v.Set(gx, 2, gz, sid);
            }
        }
        v.Fill(-2, 1, 9, -2, 4, 9, B.LogPlaced);
        v.Set(-3, 3, 9, B.LogPlaced);
        v.Set(-1, 3, 9, B.LogPlaced);

        // Schutt der Mauern, Bewuchs, Ranken
        for (int z = -6; z <= 6; z++)
        for (int x = -14; x <= 9; x++)
            if (v.Chance(0.4, x, 3, z, 7)) v.Rubble(x, z, 0.12, lime, 15);
        for (int z = -3; z <= 3; z++)
        for (int x = -7; x <= 1; x++) v.Grow(x, 1, z, 0.12, 52);
        v.GrowArea(-13, -5, 8, 13, 0.14, 51);
        v.Vines(75, 0.55, 0.2, 0.8);
        v.Tufts(84, B.Leaves, 0.65, 0.45);
        v.Flush();
    }

    // ---------------- Stollen ----------------

    private static void MineEntrance(StructureContext c)
    {
        var v = new K(c, 5, 6);
        var (log, planks, _) = BronzeAgeStructures.Wood(c);
        v.Terrace(K.Rect(-5, -9, 5, 8), 1);

        // Rampe in Stufen von einem Block hinab (offener Graben mit Bretterwänden), ab z = 2 ein Stollen: drei Blöcke breit, drei hoch
        for (int k = 1; k <= 6; k++)
        {
            int z = 7 - k, feet = 1 - k;
            bool open = z >= 3;
            for (int x = -1; x <= 1; x++)
            {
                v.Clear(x, feet, z, x, open ? 2 : feet + 2, z); // im Stollen drei hoch: wer die Stufe hinabgeht, stößt sich sonst den Kopf
                v.Set(x, feet - 1, z, v.Roll(x, k, z, 3) < 0.5 ? B.Stone : B.Gravel);
            }
            for (int s = -1; s <= 1; s += 2)
                for (int y = feet - 1; y <= (open ? 0 : -3); y++) v.Set(2 * s, y, z, z % 3 == 0 ? log : planks);
        }
        v.Clear(-1, -5, -8, 1, -3, 1);
        v.Fill(-2, -5, -8, -2, -3, 1, planks);
        v.Fill(2, -5, -8, 2, -3, 1, planks);
        v.Fill(-2, -2, -8, 2, -2, 1, B.Stone);
        v.Fill(-1, -6, -9, 1, -6, 1, B.Gravel);
        for (int z = -8; z <= 1; z++) v.Set(0, -6, z, z % 2 == 0 ? planks : B.Gravel); // Gleisbett
        v.Fill(-2, -5, -9, 2, -3, -9, B.Stone);

        // Holzrahmen alle drei Blöcke: Pfosten und Kappbalken, hier und da gebrochen
        foreach (int fz in new[] { 1, -2, -5, -8 })
        {
            foreach (int fx in new[] { -2, 2 })
                for (int y = -5; y <= -3; y++) if (v.Chance(0.75, fx, y, fz)) v.Set(fx, y, fz, log);
            for (int x = -2; x <= 2; x++) if (v.Chance(0.85, x, -2, fz)) v.Set(x, -2, fz, log);
        }
        // Einsturz in der Mitte, Lorenrest, Erzbrocken
        foreach (var (rx, rz) in new[] { (0, -3), (1, -3), (-1, -4), (0, -5), (1, -6) })
            v.SetChance(0.8, rx, -5, rz, v.Pick(rx, -5, rz, 4, B.Gravel, B.Dirt, B.Stone));
        v.Fill(-1, -5, -6, -1, -4, -5, planks);
        v.Set(1, -5, -2, RuinWrecks.Barrel(c, 1, -5, -2));
        foreach (var (ox, oz) in new[] { (0, -2), (1, -4), (-1, -2), (0, -7), (1, 0) }) v.Set(ox, -5, oz, B.LooseIron);
        v.Set(-1, -5, -7, B.LooseStones);

        // Reste der Gleise: vorn liegt noch ein Stück Strecke, hinter dem ersten Einsturz ist eines quer gedrückt
        foreach (int gz in new[] { 1, 0, -1 }) v.SetChance(0.85, 0, -5, gz, RuinWrecks.Along(c, WreckKind.Rail, 1, RuinWrecks.Look(c, 0, -5, gz, 2)));
        v.Set(0, -5, -4, RuinWrecks.Along(c, WreckKind.Rail, 0, 1));

        // Stirnwand mit Erzadern, Truhe am Ende, Nische mit schlichter Truhe
        foreach (var (ox, oy) in new[] { (-1, -5), (-1, -4), (0, -4), (0, -3), (-1, -3) }) v.Set(ox, oy, -9, B.IronOre);
        v.Set(0, -5, -9, B.CoalOre);
        v.Set(1, -4, -9, B.CoalOre);
        v.Chest(1, -5, -8, rich: true);
        v.Clear(2, -5, -5, 3, -4, -5);
        v.Chest(3, -5, -5);
        v.Marker(0, -5, -6, MarkerKind.Spawn);
        v.Marker(0, 1, 4, MarkerKind.Center);

        // oben: Portalgerüst über der Rampe, Halter, Abraumhalde, Hüttenrest
        foreach (int s in new[] { -2, 2 }) v.WallColumn(s, 5, 1, 3, log, log, 0.15, 5, 0);
        for (int x = -2; x <= 2; x++) v.SetChance(0.85, x, 4, 5, log);
        v.HolderOnWall(-1, 2, 5);
        v.HolderOnWall(1, 2, 5, lit: false);
        for (int z = 0; z <= 6; z++)
        for (int x = 3; x <= 6; x++)
        {
            double d = System.Math.Sqrt((x - 4.5) * (x - 4.5) + (z - 3) * (z - 3));
            int hh = (int)System.Math.Round(3.2 - d * 0.9);
            for (int y = 1; y <= hh; y++) v.Set(x, y, z, v.Pick(x, y, z, 6, B.Gravel, B.Gravel, B.Dirt, B.Stone));
        }
        for (int z = 0; z <= 3; z++)
        for (int x = -5; x <= -3; x++)
        {
            v.Found(x, z, B.Stone, 1);
            if (x > -5 && z > 0 && z < 3) { v.SetChance(0.8, x, 0, z, planks); continue; }
            v.WallColumn(x, z, 1, 2, planks, log, 0.7, 7, 0.3);
        }
        v.Set(-4, 1, 1, RuinWrecks.Barrel(c, -4, 1, 1));
        v.Set(-4, 1, 2, B.LooseIron);
        v.Reserve(-2, 3, 2, 8);
        v.GrowArea(-5, -9, 5, 8, 0.1, 51);
        v.Vines(76, 0.75);
        v.Flush();
    }

    // ---------------- Schmiede ----------------

    private static void SmithyRuin(StructureContext c)
    {
        var v = new K(c, 9, 2);
        var (log, planks, _) = BronzeAgeStructures.Wood(c);
        v.Terrace(K.Rect(-6, -6, 6, 7), 2);

        // Mauern: Nord und Ost Ziegel, West Stein, Süden offen mit zwei Pfosten und niedriger Brüstung
        for (int z = -5; z <= 0; z++)
        for (int x = -5; x <= 3; x++)
        {
            if (!(x == -5 || x == 3 || z == -5 || z == 0)) continue;
            v.Found(x, z, B.Stone, 2);
            double ruin = z == -5 ? 0.4 : x == 3 ? 0.7 : 0.5;
            if (z == 0)
            {
                if (x == -2 || x == 1 || x == -5 || x == 3) v.WallColumn(x, z, 1, 5, log, B.PineLogPlaced, 0.3, 81, 0.2);
                else v.WallColumn(x, z, 1, 1, B.BrickWall, B.Stone, 0.5, 82, 0.3);
                continue;
            }
            if (x == 3 && (z == -3 || z == -2)) continue; // Tür nach Osten
            if (x == -5) v.WallColumn(x, z, 1, 5, B.Stone, B.Granite, ruin, 83, 0.2);
            else v.WallColumn(x, z, 1, 5, B.BrickWall, B.Stone, ruin, 84, 0.18);
        }
        // Esse: Herdnische, Haube und Schornstein aus gewöhnlichen Ziegeln (Feuerziegel gäben Schamotte)
        v.Fill(-3, 0, -4, 0, 0, -4, B.BrickWall);
        v.Fill(-3, 1, -4, -3, 2, -4, B.BrickWall);
        v.Fill(0, 1, -4, 0, 2, -4, B.BrickWall);
        v.Fill(-2, 2, -4, -1, 2, -4, B.BrickWall);
        v.Fill(-3, 3, -4, 0, 4, -4, B.BrickWall);
        v.Fill(-2, 1, -5, -1, 4, -5, B.BrickWall);
        v.WallColumn(-2, -5, 5, 5, B.BrickWall, B.Stone, 0.35, 85, 0.1);
        v.WallColumn(-1, -5, 5, 5, B.BrickWall, B.Stone, 0.55, 86, 0.1);
        v.WallColumn(-2, -4, 5, 4, B.BrickWall, B.Stone, 0.45, 87, 0.1);
        v.WallColumn(-1, -4, 5, 4, B.BrickWall, B.Stone, 0.3, 88, 0.1);
        // Boden: Pflaster mit Schlacke
        for (int z = -4; z <= -1; z++)
        for (int x = -4; x <= 2; x++)
            if (!(z == -4 && x >= -3 && x <= 0)) v.Set(x, 0, z, v.Pick(x, 0, z, 89, B.Stone, B.Stone, B.Slate, B.Basalt, B.Gravel));
        // Einrichtung: der Klotz ohne Amboss, morsche Fässer, ein Rest Kohle, Bank, Truhen
        v.Set(0, 1, -2, RuinWrecks.Along(c, WreckKind.AnvilBlock, 1));
        v.Set(2, 1, -3, RuinWrecks.Barrel(c, 2, 1, -3));
        v.Set(2, 1, -1, RuinWrecks.Barrel(c, 2, 1, -1));
        v.Set(1, 1, -4, RuinWrecks.Barrel(c, 1, 1, -4));
        foreach (var (kx, ky, kz) in new[] { (-4, 1, -4), (-4, 1, -3), (-4, 2, -4) }) v.Set(kx, ky, kz, ky == 2 ? B.CoalOre : B.Gravel);
        v.Fill(-4, 1, -1, -3, 1, -1, planks);
        v.Chest(-4, 1, -2);
        v.Chest(2, 1, -4, rich: true);
        v.Set(-1, 1, -1, B.LooseIron);
        v.Set(-3, 1, -2, B.LooseIron);
        v.Marker(-2, 1, -2, MarkerKind.Spawn);
        v.Marker(0, 1, 3, MarkerKind.Center);
        // Gebälk: ein paar Balken quer über dem Raum
        foreach (int x in new[] { -5, -2, 1, 3 })
        for (int z = -5; z <= 0; z++) v.SetChance(0.6, x, 6, z, log);

        // Hof: Kies, der Rest eines Kohlehaufens und ein Fass draußen, Zaunreste
        for (int z = 1; z <= 7; z++)
        for (int x = -3; x <= 2; x++)
            if (v.Roll(x, 0, z, 90) < 0.7) v.Set(x, 0, z, v.Roll(x, 1, z, 91) < 0.7 ? B.Gravel : B.Basalt);
        v.Reserve(-3, 1, 2, 7);
        v.Reserve(-4, -4, 2, -1);
        v.Reserve(3, -3, 5, -2);
        foreach (var (kx, kz) in new[] { (5, -4), (5, -3), (6, -3), (5, -2) }) v.Fill(kx, 1, kz, kx, v.Chance(0.5, kx, 3, kz) ? 2 : 1, kz, B.Gravel);
        foreach (int kz in new[] { -4, -3 }) v.Set(5, 1, kz, B.CoalOre);
        v.Set(4, 1, 0, RuinWrecks.Barrel(c, 4, 1, 0));
        for (int x = -6; x <= -3; x++) v.SetChance(0.6, x, 1, 4, B.WattleFence);
        v.Set(-2, 1, 5, B.LooseStones);
        v.Set(2, 1, 4, B.LooseIron);
        for (int z = -6; z <= 1; z++)
        for (int x = -6; x <= 5; x++)
            if (x > 3 || x < -5 || z < -5 || z > 0) v.Rubble(x, z, 0.12, v.Pick(x, 0, z, 92, B.BrickWall, B.Stone), 16);
        v.GrowArea(-6, -6, 6, 7, 0.1, 51);
        for (int z = -4; z <= -1; z++)
        for (int x = -4; x <= 2; x++) v.Grow(x, 1, z, 0.06, 53);
        v.Vines(77, 0.7);
        v.Tufts(85, B.BirchLeaves, 0.75, 0.35);
        v.Flush();
    }
}
