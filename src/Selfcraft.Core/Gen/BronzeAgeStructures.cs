using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using B = Selfcraft.Core.World.BlockIds;
using K = Selfcraft.Core.Gen.BronzeIronCanvas;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Bauwerke der Epoche Bronze: Holz, Erde, Lehm und rohe Steine. Gehöft, alter Brunnen, Wallburg, Grabhügel. Alles Verfallene: Mauern mit
/// Lücken (Schäden sitzen in Flecken, siehe <see cref="BronzeIronCanvas.WallColumn"/>), Schutt, Ranken, Bewuchs. Die Zahlen (Größen, Gewichte,
/// Wahrscheinlichkeiten) sind vorläufig, von Claude gesetzt.
/// </summary>
public static class BronzeAgeStructures
{
    public static IEnumerable<StructureDef> Defs() =>
    [
        new("homestead", "Gehöft", Epoch.Bronze, 14, Homestead)
        {
            Weight = 1.3, MaxSlope = 2, Up = 9, Down = 3,
            About = "Ein verlassenes Gehöft der Bronzezeit: Pfahlzaun mit Lücken, ein eingestürztes Langhaus, ein Speicher auf Stelzen und eine Vorratsgrube mit Truhen.",
        },
        new("old_well", "Alter Brunnen", Epoch.Bronze, 6, OldWell)
        {
            Weight = 1.1, MaxSlope = 1, Up = 5, Down = 9,
            About = "Ein trockener Brunnen aus Stein: eine Leiter führt tief hinab in eine Kammer, in der ein alter Vorrat liegt.",
        },
        new("hill_fort", "Wallburg", Epoch.Bronze, 20, HillFort)
        {
            Weight = 0.6, MaxSlope = 3, Up = 10, Down = 2,
            About = "Eine Wallburg der Bronzezeit: ein Erdwall mit morscher Palisade um den Platz, ein Tor, die Grundrisse der Hütten, eine Wachplattform und die Halle des Häuptlings.",
        },
        new("bronze_barrow", "Grabhügel", Epoch.Bronze, 11, BurialMound)
        {
            Weight = 0.9, MaxSlope = 2, Up = 7, Down = 2,
            About = "Ein Grabhügel mit Ring aus Menhiren: ein niedriger Gang aus Granit führt in die Kammer, in der die Toten und ihre Beigaben liegen.",
        },
    ];

    /// <summary>Holzart eines Bauwerks (Stämme, Bretter), nach Ort gewählt: meist Eiche.</summary>
    internal static (ushort Log, ushort Planks, ushort LogAlt) Wood(StructureContext c)
    {
        double r = c.Roll(0, 0, 0, 99);
        return r < 0.6 ? (B.LogPlaced, B.Planks, B.PineLogPlaced) : r < 0.8 ? (B.PineLogPlaced, B.PinePlanks, B.LogPlaced) : (B.BirchLogPlaced, B.BirchPlanks, B.LogPlaced);
    }

    // ---------------- Gehöft ----------------

    private static void Homestead(StructureContext c)
    {
        var v = new K(c, 9, 3);
        var (log, planks, logAlt) = Wood(c);
        v.Terrace(K.Rect(-11, -10, 11, 10), 3);

        // Pfad vom Tor zum Langhaus und über den Hof; Wege bleiben frei
        int PathX(int z) => (int)System.Math.Round(-2.5 * (9 - z) / 12.0);
        for (int z = -2; z <= 10; z++)
        for (int x = PathX(z) - 1; x <= PathX(z) + 1; x++)
        {
            v.Reserve(x, z, x, z);
            if (v.Roll(x, 0, z, 3) < 0.85) v.Set(x, 0, z, v.Roll(x, 1, z, 4) < 0.7 ? B.Gravel : B.Dirt);
        }
        v.Reserve(-4, -3, -2, -2);
        v.Reserve(1, -7, 3, -5); // zur Truhe im Langhaus

        // Pfahlzaun: Stämme, die in Flecken fehlen; einzelne höher; am Tor zwei hohe Pfosten mit Sturz
        for (int x = -10; x <= 10; x++) foreach (int z in new[] { -9, 9 }) Stake(x, z);
        for (int z = -8; z <= 8; z++) foreach (int x in new[] { -10, 10 }) Stake(x, z);
        void Stake(int x, int z)
        {
            if (z == 9 && x >= -1 && x <= 1) return;
            v.Found(x, z, B.Dirt);
            int h = v.Chance(0.22, x, 9, z) ? 5 : 4;
            v.WallColumn(x, z, 1, h, log, logAlt, 0.95, 11, 0.3);
        }
        foreach (int x in new[] { -2, 2 })
        {
            v.Found(x, 9, B.Stone);
            v.WallColumn(x, 9, 1, 6, log, log, 0.3, 12, 0);
        }
        for (int x = -2; x <= 2; x++) v.SetChance(0.8, x, 6, 9, log);

        // Langhaus: Steinsockel, Lehmflechtwerk, Pfosten; nach Osten immer mehr eingestürzt
        for (int x = -8; x <= 4; x++)
        for (int z = -8; z <= -3; z++)
        {
            bool edge = x == -8 || x == 4 || z == -8 || z == -3;
            if (!edge) continue;
            if (z == -3 && (x == -3 || x == -2)) continue; // Tür
            double ruin = 0.3 + 0.62 * (x + 8) / 12.0;
            bool post = (x == -8 || x == 4 || x == -5 || x == -1) && (z == -8 || z == -3);
            v.Found(x, z, B.Stone, 5);
            if (post) v.WallColumn(x, z, 1, 5, log, logAlt, ruin * 0.6, 21, 0.25);
            else
            {
                if (v.Chance(0.95 - 0.35 * ruin, x, 1, z)) v.Set(x, 1, z, B.DryStoneWall);
                v.WallColumn(x, z, 2, 3, B.WattleDaub, B.DaubWattleCracked, ruin, 22, 0.3);
            }
        }
        foreach (int x in new[] { -3, -2 }) v.SetChance(0.8, x, 4, -3, log); // Sturz über der Tür
        // Boden und Herd
        for (int x = -7; x <= 3; x++)
        for (int z = -7; z <= -4; z++)
            if (v.Wear(x, z, 31) < 0.7) v.Set(x, 0, z, B.Cob);
        v.Fill(-7, 0, -6, -6, 0, -5, B.Stone);
        v.Set(-7, 1, -7, B.Stone);
        v.Set(-5, 1, -6, B.Stone);
        v.Set(-5, 1, -5, B.LooseStones);
        foreach (int x in new[] { -6, -2, 2 }) v.WallColumn(x, -5, 1, 4, log, log, 0.35, 23, 0); // Dachstützen
        // Dach: im Westen noch da, nach Osten eingestürzt; First als Balken, der in die Luft ragt
        for (int x = -8; x <= 4; x++)
        for (int z = -8; z <= -3; z++)
        {
            double d = (x + 8) / 12.0, w = v.Wear(x, z, 41);
            bool edge = z == -8 || z == -3;
            if (d + 0.45 * w < 0.74 && !v.Chance(0.07, x, 5, z)) v.Set(x, 5, z, edge || x % 3 == 0 ? log : planks);
            if (x >= -7 && x <= 3 && z >= -7 && z <= -4 && d + 0.45 * w < 0.7 && !v.Chance(0.1, x, 6, z)) v.Set(x, 6, z, planks);
            if (x >= -6 && x <= 2 && (z == -6 || z == -5) && d + 0.45 * w < 0.98) v.Set(x, 7, z, log);
        }
        // eingestürztes Dach: Bretter und Balken liegen im Haus
        for (int x = -7; x <= 3; x++)
        for (int z = -7; z <= -4; z++)
        {
            double d = (x + 7) / 10.0;
            if (d > 0.3) v.Rubble(x, z, 0.3 * d + 0.05, planks, 61);
        }
        // Schutt der eingestürzten Ostwand draußen
        for (int x = 5; x <= 7; x++)
        for (int z = -8; z <= -3; z++) v.Rubble(x, z, 0.28, B.DaubWattleCracked, 62);
        // Vorräte
        v.Set(-7, 1, -4, B.Vessel);
        v.Set(-4, 1, -7, B.Vessel);
        v.Set(-3, 1, -7, RuinWrecks.Barrel(c, -3, 1, -7));
        v.Chest(2, 1, -7, rich: true);
        v.Marker(-4, 1, -5, MarkerKind.Spawn);

        // Speicher auf Stelzen mit Leiter
        foreach (var (px, pz) in new[] { (-9, 3), (-7, 3), (-5, 3), (-9, 5), (-5, 5), (-9, 7), (-7, 7), (-5, 7) })
        {
            v.Found(px, pz, B.Stone, 3);
            v.WallColumn(px, pz, 1, 3, log, logAlt, 0.25, 24, 0);
        }
        v.Fill(-9, 4, 3, -5, 4, 7, planks);
        for (int x = -9; x <= -5; x++)
        for (int z = 3; z <= 7; z++)
        {
            if (x > -9 && x < -5 && z > 3 && z < 7) continue;
            if (x == -5 && z == 5) continue; // Zugang von der Leiter
            v.WallColumn(x, z, 5, 2, B.WattleDaub, B.DaubWattleCracked, 0.65, 25, 0.3);
        }
        v.Chest(-8, 5, 5);
        v.Set(-7, 5, 6, B.Vessel);
        v.Ladder(-4, 1, 4, 5, 3, LadderKind.Stick);
        v.Reserve(-5, 5, -4, 5);

        // Vorratsgrube mit Lehmrand, Leiter, Deckel aus Brettern
        v.Clear(4, -2, 3, 6, 0, 5);
        v.Fill(4, -3, 3, 6, -3, 5, B.Clay);
        for (int y = -2; y <= 0; y++)
        {
            v.Fill(3, y, 2, 7, y, 2, B.Clay);
            v.Fill(3, y, 6, 7, y, 6, B.Clay);
            v.Fill(3, y, 3, 3, y, 5, B.Clay);
            v.Fill(7, y, 3, 7, y, 5, B.Clay);
        }
        v.Ladder(5, -2, 0, 3, 0, LadderKind.Stick);
        v.Reserve(3, 2, 7, 6);
        v.Fill(6, 0, 3, 6, 0, 5, planks);
        v.Chest(6, -2, 5);
        v.Set(4, -2, 5, B.Vessel);
        v.Set(4, -2, 4, B.LooseStones);

        // Feuerstelle im Hof
        v.Set(-4, 0, 2, B.Basalt);
        foreach (var (fx, fz) in new[] { (-5, 2), (-3, 2), (-4, 1), (-4, 3) }) v.Set(fx, 1, fz, B.Stone);
        v.Reserve(-5, 1, -3, 3);

        // Pferch aus Flechtzaun, Holzstapel
        for (int x = 6; x <= 9; x++)
        for (int z = -8; z <= -4; z++)
        {
            if (!(x == 6 || x == 9 || z == -8 || z == -4) || (z == -4 && (x == 7 || x == 8))) continue;
            v.SetChance(0.7, x, 1, z, B.WattleFence);
        }
        v.Fill(8, 1, 6, 9, 1, 7, log);
        v.Fill(8, 2, 6, 9, 2, 6, log);
        v.Set(7, 1, 7, RuinWrecks.Barrel(c, 7, 1, 7));

        v.Marker(0, 1, 0, MarkerKind.Center);
        v.GrowArea(-10, -9, 10, 9, 0.12, 51);
        for (int x = -7; x <= 3; x++)
        for (int z = -7; z <= -4; z++) v.Grow(x, 1, z, 0.12, 52);
        v.Vines(71);
        v.Tufts(81, B.Leaves, 0.72, 0.4);
        v.Flush();
    }

    // ---------------- Alter Brunnen ----------------

    private static void OldWell(StructureContext c)
    {
        var v = new K(c, 5, 9);
        var (log, _, _) = Wood(c);
        v.Terrace(K.Round(0, 0, 4.2), 1);
        (int, int)[] plus = [(0, 0), (1, 0), (-1, 0), (0, 1), (0, -1)];

        // Kammer unten: gemauerter Block, innen ausgehöhlt; Schacht darüber mit Leiter an der Nordwand
        for (int y = -9; y <= -5; y++)
        for (int z = -2; z <= 4; z++)
        for (int x = -4; x <= 4; x++) v.Set(x, y, z, v.Pick(x, y, z, 7, B.Limestone, B.Limestone, B.Stone, B.DryStoneWall));
        v.Clear(-3, -8, -1, 3, -6, 3);
        for (int y = -4; y <= 0; y++)
        for (int z = -2; z <= 2; z++)
        for (int x = -2; x <= 2; x++)
            if (K.OnRing(x, z, 2)) v.Set(x, y, z, v.Pick(x, y, z, 8, B.DryStoneWall, B.DryStoneWall, B.Stone));
        foreach (var (px, pz) in plus) v.Clear(px, -5, pz, px, 0, pz);
        v.Ladder(0, -8, 1, -1, 0, LadderKind.Stick);

        // Kranz über der Erde: niedrig und zerfallen, im Norden ganz flach (hier steigt man zur Leiter)
        for (int z = -2; z <= 2; z++)
        for (int x = -2; x <= 2; x++)
            if (K.OnRing(x, z, 2)) v.WallColumn(x, z, 1, 2, B.DryStoneWall, B.Stone, 0.8, 9, 0.3);
        v.Set(0, 1, -2, B.DryStoneWall);
        v.Clear(0, 2, -2, 0, 2, -2);
        v.Reserve(0, -4, 0, -1);

        // Pflaster ringsum, zwei Pfosten mit Balken für die Winde, Schutt unten
        for (int z = -4; z <= 4; z++)
        for (int x = -4; x <= 4; x++)
            if (K.InDisc(x, z, 3) && !K.OnRing(x, z, 2) && x * x + z * z > 1 && v.Roll(x, 0, z, 10) < 0.7) v.Set(x, 0, z, v.Pick(x, 0, z, 11, B.Gravel, B.Gravel, B.Stone, B.Cob));
        v.WallColumn(-3, 0, 1, 4, log, log, 0.15, 12, 0);
        v.WallColumn(3, 0, 1, 3, log, log, 0.4, 13, 0);
        for (int x = -3; x <= 3; x++) v.SetChance(0.8, x, 4, 0, log);
        v.Set(0, -8, 0, B.Gravel);
        v.Set(1, -8, 0, B.LooseStones);

        // Kammer: Vorrat
        v.Chest(3, -8, 1, rich: true);
        v.Chest(-3, -8, 3);
        v.Set(3, -8, 3, B.Vessel);
        v.Set(-3, -8, -1, RuinWrecks.Barrel(c, -3, -8, -1));
        v.Set(-2, -8, 3, B.LooseStones);
        v.Marker(1, -8, 2, MarkerKind.Spawn);
        v.Marker(0, 1, 0, MarkerKind.Center);
        v.GrowArea(-4, -4, 4, 4, 0.16, 51);
        v.Vines(71, 0.6);
        v.Flush();
    }

    // ---------------- Wallburg ----------------

    private static void HillFort(StructureContext c)
    {
        var v = new K(c, 10, 2);
        var (log, planks, logAlt) = Wood(c);
        const double crest = 14.5;
        v.Terrace(K.Round(0, 0, 16.5), 3);
        v.Reserve(-1, 0, 1, 19);

        // Erdwall mit Böschung, Palisade auf dem Kamm; im Süden das Tor
        for (int z = -19; z <= 19; z++)
        for (int x = -19; x <= 19; x++)
        {
            double d = System.Math.Sqrt(x * x + z * z), off = System.Math.Abs(d - crest);
            if (off > 3.4 || z > 0 && System.Math.Abs(x) <= 1) continue;
            int hh = System.Math.Max(1, 4 - (int)System.Math.Round(off));
            if (hh > 1) hh -= (int)(v.Wear(x, z, 91, 5) * 1.9);
            int g = v.Ground(x, z);
            for (int y = g + 1; y <= hh; y++)
                v.Set(x, y, z, y < hh ? B.Dirt : v.Wear(x, z, 93) > 0.78 ? B.Gravel : v.Wear(x, z, 94) > 0.9 ? B.Stone : B.Grass);
            if (off <= 0.6) v.WallColumn(x, z, System.Math.Max(hh, g) + 1, v.Chance(0.2, x, 9, z) ? 4 : 3, log, logAlt, 0.9, 95, 0.3);
        }
        // Tor: zwei Doppelpfosten mit Sturz
        foreach (int x in new[] { -2, 2 })
        foreach (int z in new[] { 13, 14 })
        {
            int top = v.TopY(x, z);
            v.WallColumn(x, z, top + 1, 5, log, log, 0.25, 96, 0);
        }
        for (int x = -2; x <= 2; x++) v.SetChance(0.75, x, 9, 14, log);
        // Weg vom Tor zur Mitte
        for (int z = 0; z <= 19; z++)
        for (int x = -1; x <= 1; x++)
            if (v.Roll(x, 0, z, 97) < 0.85) v.Set(x, v.Ground(x, z), z, v.Roll(x, 1, z, 98) < 0.7 ? B.Gravel : B.Dirt);

        // Wachplattform hinter dem Tor
        foreach (var (px, pz) in new[] { (4, 10), (6, 10), (4, 12), (6, 12), (4, 11) })
            v.WallColumn(px, pz, v.TopY(px, pz) + 1, 6 - v.TopY(px, pz), log, log, 0.15, 99, 0);
        v.Fill(4, 7, 10, 6, 7, 12, planks);
        for (int x = 4; x <= 6; x++)
        for (int z = 10; z <= 12; z++)
            if (!(x == 5 && z == 11) && !(x == 4 && z == 11)) v.SetChance(0.65, x, 8, z, log);
        v.Chest(5, 8, 11);
        int lb = v.TopY(3, 11) + 1;
        v.Ladder(3, lb, 7, 11, 1, LadderKind.Stick);
        v.Reserve(3, 10, 4, 12);

        // Mitte: Pflaster, Feuerring, Pfosten
        for (int z = -3; z <= 3; z++)
        for (int x = -3; x <= 3; x++)
            if (K.InDisc(x, z, 3)) v.Set(x, 0, z, v.Roll(x, 0, z, 14) < 0.7 ? B.Gravel : B.Dirt);
        for (int z = -2; z <= 2; z++)
        for (int x = -2; x <= 2; x++)
            if (K.OnRing(x, z, 2) && v.Roll(x, 1, z, 15) < 0.8) v.Set(x, 1, z, B.Stone);
        v.Set(0, 0, 0, B.Basalt);
        v.WallColumn(0, 0, 1, 6, log, logAlt, 0.5, 16, 0);
        v.Reserve(-3, -3, 3, 3);

        // Hütten: Fundamente und Stümpfe der Wände, Boden aus Bohlen oder Lehm
        (int, int)[] huts = [(-8, 2), (7, 3), (-3, 8), (8, -4)];
        for (int i = 0; i < huts.Length; i++)
        {
            var (hx, hz) = huts[i];
            int door = -1;
            double best = 1e9;
            for (int z = -2; z <= 2; z++)
            for (int x = -2; x <= 2; x++)
            {
                if (!K.OnRing(x, z, 2) || x != 0 && z != 0) continue; // die Tür sitzt an einer der vier Spitzen des Rings, nur die grenzen an den Innenraum
                double dist = (hx + x) * (hx + x) + (hz + z) * (hz + z);
                if (dist < best) { best = dist; door = z * 5 + x; }
            }
            for (int z = -2; z <= 2; z++)
            for (int x = -2; x <= 2; x++)
            {
                int wx = hx + x, wz = hz + z;
                if (K.OnRing(x, z, 2))
                {
                    if (z * 5 + x == door) continue;
                    v.Found(wx, wz, B.Stone, 2);
                    v.Set(wx, 1, wz, B.DryStoneWall);
                    v.WallColumn(wx, wz, 2, 2, B.WattleDaub, B.DaubWattleCracked, 0.8, 30 + i, 0.3);
                }
                else if (K.InDisc(x, z, 1)) v.SetChance(0.8, wx, 0, wz, i % 2 == 0 ? planks : B.Cob);
            }
            v.Set(hx, 1, hz + 1 - (i % 2), B.LooseStones);
            if (i != 0) v.Set(hx - 1, 1, hz - 1, i == 2 ? RuinWrecks.Barrel(c, hx - 1, 1, hz - 1) : B.Vessel);
        }
        v.Marker(-8, 1, 2, MarkerKind.Spawn);

        // Halle des Häuptlings: Pfosten, Wandstümpfe, Bohlenboden, die reiche Truhe
        for (int x = -4; x <= 4; x++)
        for (int z = -10; z <= -5; z++)
        {
            if (!(x == -4 || x == 4 || z == -10 || z == -5) || z == -5 && x >= -1 && x <= 1) continue;
            bool post = (x + 4) % 2 == 0 && (z == -10 || z == -5) || (z + 10) % 2 == 0 && (x == -4 || x == 4);
            v.Found(x, z, B.Stone, 2);
            if (post) v.WallColumn(x, z, 1, 4, log, logAlt, 0.55, 40, 0.2);
            else v.WallColumn(x, z, 1, 3, B.WattleDaub, B.DaubWattleCracked, 0.8, 41, 0.3);
        }
        for (int x = -3; x <= 3; x++)
        for (int z = -9; z <= -6; z++)
            if (v.Wear(x, z, 42) < 0.75) v.Set(x, 0, z, planks);
        v.Chest(3, 1, -9, rich: true);
        v.Set(-3, 1, -9, B.Vessel);
        v.Set(-3, 1, -8, RuinWrecks.Barrel(c, -3, 1, -8));
        for (int x = -2; x <= 0; x++) v.Set(x, 1, -8, B.Stone);
        v.Reserve(2, -9, 3, -6);
        v.Marker(0, 1, -7, MarkerKind.Spawn);

        // Getreidegrube mit Truhe
        v.Clear(5, 0, -9, 6, 0, -8);
        v.Fill(5, -1, -9, 6, -1, -8, B.Clay);
        v.Set(5, 0, -8, B.LooseStones);
        v.Chest(6, 0, -9);
        v.Fill(5, 0, -9, 5, 0, -9, planks);

        v.Marker(0, 1, 3, MarkerKind.Center);
        v.GrowArea(-19, -19, 19, 19, 0.2, 57);
        v.Vines(72, 0.72);
        v.Tufts(82, B.Leaves, 0.7, 0.4);
        v.Flush();
    }

    // ---------------- Grabhügel ----------------

    private static void BurialMound(StructureContext c)
    {
        var v = new K(c, 7, 2);
        v.Terrace(K.Round(0, 0, 8.2), 2);
        const double rm = 7.2;

        // der Hügel: Kuppe aus Erde, Gras obenauf, hier und da blanker Stein; im Nordwesten eingesackt
        for (int z = -8; z <= 8; z++)
        for (int x = -8; x <= 8; x++)
        {
            double d = System.Math.Sqrt(x * x + z * z);
            if (d >= rm) continue;
            int hh = (int)System.Math.Round(4.4 * System.Math.Sqrt(1 - d * d / (rm * rm)));
            double dd = System.Math.Sqrt((x + 2.5) * (x + 2.5) + (z + 3.5) * (z + 3.5));
            if (dd < 2.6) hh -= (int)System.Math.Round(1.6 * (1 - dd / 2.6));
            for (int y = 1; y <= hh; y++)
                v.Set(x, y, z, y < hh ? B.Dirt : v.Wear(x, z, 101, 3) > 0.84 ? B.Stone : v.Wear(x, z, 102, 3) > 0.88 ? B.Gravel : B.Grass);
        }

        // Kammer: Granitwände, Dach aus Schieferplatten, Boden aus Schiefer
        v.Fill(-3, 1, -3, 3, 2, 3, B.Granite);
        v.Clear(-2, 1, -2, 2, 2, 2);
        for (int z = -3; z <= 3; z++)
        for (int x = -3; x <= 3; x++) v.Set(x, 3, z, v.Pick(x, 3, z, 103, B.Slate, B.Slate, B.Granite));
        for (int z = -2; z <= 2; z++)
        for (int x = -2; x <= 2; x++) v.Set(x, 0, z, v.Roll(x, 0, z, 104) < 0.75 ? B.Slate : B.Gravel);
        // Gang nach Süden mit Tor aus zwei Pfeilern und Sturz
        v.Fill(-1, 1, 3, 1, 2, 8, B.Granite);
        v.Clear(0, 1, 3, 0, 2, 8);
        for (int z = 3; z <= 8; z++)
        {
            for (int x = -1; x <= 1; x++) v.Set(x, 3, z, B.Slate);
            v.Set(0, 0, z, v.Roll(0, 0, z, 105) < 0.6 ? B.Gravel : B.Slate);
        }
        v.Clear(0, 3, 6, 0, 3, 6);
        foreach (int x in new[] { -1, 1 }) v.Fill(x, 1, 9, x, 3, 9, B.Granite);
        for (int x = -2; x <= 2; x++) v.Set(x, 4, 9, B.Slate);
        v.Clear(0, 1, 9, 0, 3, 9);
        v.Set(0, 0, 9, B.Gravel);
        v.Set(0, 1, 5, B.LooseStones); // Schutt im Gang, aber nichts, was den Weg sperrt (der Gang ist nur zwei Blöcke hoch)
        v.SetChance(0.7, 0, 1, 7, B.LooseStones);
        v.Set(1, 1, 4, B.LooseStones);
        for (int z = 10; z <= 11; z++)
        for (int x = -1; x <= 1; x++) v.Set(x, 0, z, B.Gravel);
        v.Reserve(-1, 3, 1, 12);

        // Beigaben: die reiche Truhe an der Nordwand, die schlichte in einer Zist im Boden
        v.Chest(0, 1, -2, rich: true);
        v.Set(-1, 1, -2, B.Vessel);
        v.Set(-2, 0, 1, B.Slate);
        v.Chest(-2, 0, 1);
        v.Set(-2, -1, 1, B.Slate);
        v.Set(2, 1, 2, B.Vessel);
        v.Set(2, 1, -1, B.LooseStones);
        v.Marker(-1, 1, 0, MarkerKind.Spawn);
        v.Marker(0, 1, 1, MarkerKind.Center);

        // Ring aus aufrechten Steinen (Menhire): einige stehen, einige sind gebrochen oder umgefallen
        for (int k = 0; k < 10; k++)
        {
            double a = (k * 36 + 9) * System.Math.PI / 180.0;
            int sx = (int)System.Math.Round(9.2 * System.Math.Cos(a)), sz = (int)System.Math.Round(9.2 * System.Math.Sin(a));
            double r = v.Roll(sx, 0, sz, 106);
            int g = v.Ground(sx, sz);
            if (r < 0.15) continue;
            int h = r < 0.4 ? 1 : 2 + (r > 0.7 ? 1 : 0);
            for (int y = g + 1; y <= g + h; y++) v.Set(sx, y, sz, y == g + h && h > 1 && r > 0.85 ? B.Stone : B.Granite);
            if (r < 0.4) v.Set(sx + (sx > 0 ? -1 : 1), g + 1, sz, B.Granite);
        }
        v.GrowArea(-9, -9, 9, 9, 0.2, 51);
        v.Vines(73, 0.8, 0.08);
        v.Flush();
    }
}
