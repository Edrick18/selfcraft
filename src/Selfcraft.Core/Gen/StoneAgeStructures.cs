using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Bauwerke der Epoche Stein: nur Holz, Stein, Zweige, Gras und Erde. Alles ist verfallen (siehe <see cref="RuinSite"/>): zerfallene Wände mit Lücken,
/// Schutt, unterschiedliche Höhen, Gras und Ranken darüber. Die Zahlen (Wahrscheinlichkeiten, Höhen) sind vorläufig, von Claude gesetzt.
/// </summary>
public static class StoneAgeStructures
{
    public static IEnumerable<StructureDef> Defs() =>
    [
        new("abandoned_camp", "Verlassenes Lager", Epoch.Stone, 9, Camp)
        {
            Weight = 1.3, MaxSlope = 3, Up = 6, Down = 5,
            About = "Hier lagerte jemand vor langer Zeit: kalte Feuerstelle, Trockengestelle und ein Windschirm aus Flechtwerk; in der Hütte liegt oft eine Truhe mit Feuersteinwerkzeugen und Fellen.",
        },
        new("stone_circle", "Steinkreis", Epoch.Stone, 9, Circle)
        {
            Weight = 0.6, MaxSlope = 2, Up = 7, Down = 4,
            About = "Ein Kreis aufrechter Steine um einen Dolmen mit Altarstein; unter dem Deckstein steht eine reiche Truhe mit Opfergaben.",
        },
        new("stone_burial_mound", "Grabhügel", Epoch.Stone, 10, Mound)
        {
            Weight = 0.6, MaxSlope = 2, Up = 8, Down = 4,
            About = "Ein Erdhügel mit steinernem Eingang: durch den Gang erreicht man eine Kammer mit Grabbeigaben in mehreren Truhen.",
        },
        new("knapping_site", "Steinschlagplatz", Epoch.Stone, 8, Knapping)
        {
            Weight = 1.0, MaxSlope = 3, Up = 6, Down = 5,
            About = "Ein Kalksteinfelsen mit Feuersteinadern, die man mit der Hand abbauen kann, und viel Abschlag am Boden; in der Felshöhle liegt eine Truhe mit Steinwerkzeug.",
        },
    ];

    // ---------------- Verlassenes Lager ----------------

    private static void Camp(StructureContext c)
    {
        var s = new RuinSite(c);
        s.Level(7);
        // Markierungen zuerst: die Zellen bleiben frei von Schutt und Haufen
        s.Marker(0, 1, 3, MarkerKind.Spawn);
        s.Marker(4, 1, 2, MarkerKind.Spawn);
        s.Marker(0, 0, 0, MarkerKind.Center);

        // Feuerstelle: Boden aus Kies und Kohle, ein Ring aus Steinen, die kalte Feuerstelle selbst
        for (int z = -3; z <= 3; z++)
        for (int x = -3; x <= 3; x++)
        {
            int d2 = x * x + z * z;
            if (d2 > 8) continue;
            s.Put(x, 0, z, d2 <= 2 && !c.Chance(0.35, x, 0, z, 3) ? BlockIds.CharcoalPile : BlockIds.Gravel);
            if (d2 >= 4 && d2 <= 6) s.Put(x, 1, z, c.Chance(0.4, x, 1, z, 4) ? BlockIds.Granite : BlockIds.Stone);
        }
        s.Put(0, 0, 0, BlockIds.CharcoalPile);
        s.Put(0, 1, 0, BlockIds.Campfire);

        // Spieß über dem Feuer: zwei Pfosten und eine Stange aus Flechtzaun
        s.Column(-3, 0, 1, 2, BlockIds.LogPlaced);
        s.Column(3, 0, 1, 2, BlockIds.LogPlaced);
        s.Box(-2, 2, 0, 2, 2, 0, BlockIds.WattleFence);

        // Trockengestell im Westen: zwei Pfosten, oben eine Stange, darunter eine halbe
        s.Column(-6, -3, 1, 3, BlockIds.LogPlaced);
        s.Column(-6, 2, 1, 3, BlockIds.LogPlaced);
        s.Box(-6, 3, -2, -6, 3, 1, BlockIds.WattleFence);
        s.Box(-6, 2, -2, -6, 2, -1, BlockIds.WattleFence);

        // Windschirm im Norden: Rückwand drei hoch, Seiten zwei hoch, Dach aus Zweigen, vorn offen
        s.Box(-3, 1, -7, 3, 3, -7, BlockIds.WattleFence);
        s.Box(-3, 1, -6, -3, 2, -4, BlockIds.WattleFence);
        s.Box(3, 1, -6, 3, 2, -4, BlockIds.WattleFence);
        foreach (int px in new[] { -3, 3 })
        {
            s.Column(px, -7, 1, 3, BlockIds.LogPlaced);
            s.Column(px, -4, 1, 2, BlockIds.LogPlaced);
        }
        s.Box(-3, 3, -6, 3, 3, -4, BlockIds.BranchyLeaves);
        s.Box(-3, 4, -7, 3, 4, -6, BlockIds.BranchyLeaves);
        s.Box(-2, 0, -6, 2, 0, -4, BlockIds.Dirt);
        for (int z = -6; z <= -5; z++)
        for (int x = -2; x <= 0; x++) s.PutChance(0.8, x, 1, z, BlockIds.TallGrass, 12); // Lager aus Gras
        s.Chest(2, 1, -6);
        s.Reserve(-2, 1, -6, 2, 2, -4);

        // Holzstapel im Osten
        s.Box(5, 1, -3, 6, 1, -1, BlockIds.LogPlaced);
        s.Box(5, 2, -3, 5, 2, -2, BlockIds.LogPlaced);

        // Schutthaufen
        s.Heap(-5, 4.5, 1.9, 2, (x, y, z) => c.Roll(x, y, z, 14) < 0.5 ? BlockIds.Stone : c.Roll(x, y, z, 15) < 0.5 ? BlockIds.Gravel : BlockIds.Dirt);
        s.Heap(5, 5, 1.5, 1, (x, y, z) => c.Roll(x, y, z, 16) < 0.6 ? BlockIds.Dirt : BlockIds.Gravel);

        s.Weather((x, y, z, id) =>
        {
            double n = s.Noise(x, z, 3.0, 8);
            return id switch
            {
                BlockIds.BranchyLeaves => 0.2 + 0.5 * n,
                BlockIds.WattleFence => y >= 3 ? 0.4 : y == 2 ? 0.2 + 0.2 * n : 0.06,
                BlockIds.LogPlaced => y >= 3 ? 0.25 : 0.05,
                BlockIds.Stone or BlockIds.Granite => 0.12,
                _ => 0,
            };
        });
        s.Collapse();
        s.Rubble(0.55, BlockIds.LooseSticks, 0.15);
        s.Scatter(-7, -7, 7, 7, BlockIds.LooseSticks, 0.05, 52);
        s.Scatter(-7, -7, 7, 7, BlockIds.LooseStones, 0.04, 53);
        s.Scatter(-7, -7, 7, 7, BlockIds.LooseFlint, 0.015, 54);
        s.Scatter(-7, -7, 7, 7, BlockIds.TallGrass, 0.12, 55);
        s.Overgrow(0.35, 0.08, id => id is BlockIds.Dirt or BlockIds.Grass or BlockIds.BranchyLeaves);

        s.Commit();
    }

    // ---------------- Steinkreis ----------------

    private static void Circle(StructureContext c)
    {
        var s = new RuinSite(c);
        s.Level(8);
        // Markierungen zuerst: die Zellen bleiben frei von Schutt und Haufen
        s.Marker(0, 1, 4, MarkerKind.Spawn);
        s.Marker(1, 1, 6, MarkerKind.Spawn); // beide auf dem Weg zum Dolmen: der innere Rand und die Steine lassen ihn frei
        s.Marker(0, 0, 0, MarkerKind.Center);

        // Weg aus Kies von Süden zum Dolmen
        for (int z = 2; z <= 8; z++)
        {
            s.Put(0, 0, z, BlockIds.Gravel);
            if (c.Chance(0.6, 1, 0, z, 2)) s.Put(1, 0, z, BlockIds.Gravel);
            if (c.Chance(0.6, -1, 0, z, 3)) s.Put(-1, 0, z, BlockIds.Gravel);
        }

        // elf Steine im Kreis; die beiden ersten stehen im Süden als Tor und tragen einen Sturz
        const int n = 11;
        for (int i = 0; i < n; i++)
        {
            double a = System.Math.PI / 2 + (i + 0.5) * 2 * System.Math.PI / n;
            if (i > 0 && i < n - 1) a += (c.Roll(i, 1, 0, 6) - 0.5) * 0.12;
            double rr = i > 0 && i < n - 1 ? 7 + (c.Roll(i, 2, 0, 6) - 0.5) * 0.8 : 7;
            int px = i == 0 ? -2 : i == n - 1 ? 2 : (int)System.Math.Round(rr * System.Math.Cos(a));
            int pz = i == 0 || i == n - 1 ? 7 : (int)System.Math.Round(rr * System.Math.Sin(a));
            ushort stone = c.Roll(i, 4, 0, 6) < 0.7 ? BlockIds.Granite : BlockIds.Stone;
            double u = c.Roll(i, 3, 0, 6);
            int h = i == 0 || i == n - 1 ? 4 : 3 + (u > 0.55 ? 1 : 0) + (u > 0.85 ? 1 : 0);
            double tx = -System.Math.Sin(a), tz = System.Math.Cos(a);
            int sx = System.Math.Abs(tx) >= System.Math.Abs(tz) ? System.Math.Sign(tx) : 0, sz = sx == 0 ? System.Math.Sign(tz) : 0;
            if (i == 5)
            {
                // dieser Stein ist umgefallen: ein Stumpf am Platz, der Stein liegt vier Blöcke lang zur Mitte hin
                s.Put(px, 1, pz, stone);
                double cx = -System.Math.Cos(a), cz = -System.Math.Sin(a);
                int dx = System.Math.Abs(cx) >= System.Math.Abs(cz) ? System.Math.Sign(cx) : 0, dz = dx == 0 ? System.Math.Sign(cz) : 0;
                for (int k = 1; k <= 4; k++)
                {
                    s.Put(px + k * dx, 1, pz + k * dz, stone);
                    if (k is 2 or 3 && c.Chance(0.6, k, 1, i, 7)) s.Put(px + k * dx + sz, 1, pz + k * dz + sx, stone);
                }
                continue;
            }
            s.Column(px, pz, 1, h, stone);
            if (c.Chance(0.65, i, 5, 0, 6)) s.Column(px + sx, pz + sz, 1, System.Math.Max(1, h - 2), stone);
        }
        s.Box(-2, 5, 7, 2, 5, 7, BlockIds.Granite); // Sturz des Tores

        // innerer Rand: niedrige Randsteine, die Hälfte fehlt
        for (int k = 0; k < 16; k++)
        {
            double a = k * System.Math.PI / 8;
            int x = (int)System.Math.Round(4.2 * System.Math.Cos(a)), z = (int)System.Math.Round(4.2 * System.Math.Sin(a));
            if (z >= 2 && System.Math.Abs(x) <= 1) continue; // der Weg bleibt frei
            if (c.Chance(0.6, x, 1, z, 9)) s.Put(x, 1, z, BlockIds.Granite);
        }

        // Dolmen: zwei Stützen, ein Deckstein, davor die reiche Truhe, dahinter der Altarstein
        s.Box(-2, 1, -1, -2, 2, 1, BlockIds.Granite);
        s.Box(2, 1, -1, 2, 2, 1, BlockIds.Granite);
        for (int z = -1; z <= 1; z++)
        for (int x = -3; x <= 3; x++) s.Put(x, 3, z, c.Roll(x, 3, z, 10) < 0.8 ? BlockIds.Granite : BlockIds.Stone);
        s.Box(-1, 0, -1, 1, 0, 1, BlockIds.Gravel);
        s.Box(-1, 1, -1, 1, 1, -1, BlockIds.Basalt);
        s.Put(0, 2, -1, BlockIds.LooseFlint);
        s.Chest(0, 1, 0, rich: true);
        s.Reserve(-1, 1, 0, 1, 2, 1);
        s.Reserve(-1, 1, 2, 1, 4, 8);

        s.Weather((x, y, z, id) =>
        {
            if (id is not (BlockIds.Granite or BlockIds.Stone)) return 0;
            if (y == 3 && System.Math.Abs(z) <= 1 && System.Math.Abs(x) <= 3) return 0.08;
            return y >= 5 ? 0.35 : y == 4 ? 0.1 : 0;
        });
        s.Collapse();
        s.Rubble(0.7, BlockIds.LooseStones, 0.5);
        s.Scatter(-8, -8, 8, 8, BlockIds.LooseStones, 0.03, 53);
        s.Scatter(-8, -8, 8, 8, BlockIds.TallGrass, 0.18, 55);
        s.Overgrow(0, 0.18);

        s.Commit();
    }

    // ---------------- Grabhügel ----------------

    private static void Mound(StructureContext c)
    {
        var s = new RuinSite(c);
        s.Level(8);
        // Markierungen zuerst: die Zellen bleiben frei von Schutt und Haufen
        s.Marker(-1, 1, 1, MarkerKind.Spawn);
        s.Marker(0, 1, 9, MarkerKind.Spawn);
        s.Marker(0, 0, 0, MarkerKind.Center);

        // der Hügel: Erde, oben Gras, in der Mitte sechs Blöcke hoch
        const double radius = 7.2, peak = 6.4;
        for (int z = -8; z <= 8; z++)
        for (int x = -8; x <= 8; x++)
        {
            double r2 = x * x + z * z;
            if (r2 >= radius * radius) continue;
            int h = (int)System.Math.Round(peak * System.Math.Sqrt(1 - r2 / (radius * radius)) + (r2 > 20 ? s.Noise(x, z, 3, 9) - 0.5 : 0));
            if (h < 1) continue;
            for (int y = 1; y < h; y++) s.Put(x, y, z, BlockIds.Dirt);
            s.Put(x, h, z, BlockIds.Grass);
        }

        // Kammer: Trockenmauer ringsum, innen frei, Dach aus Stämmen und Steinen, vier Stützen
        s.Walls(-3, -3, 3, 3, 1, 3, BlockIds.DryStoneWall);
        s.Open(-2, 1, -2, 2, 3, 2);
        s.Box(-2, 0, -2, 2, 0, 2, BlockIds.Gravel);
        for (int z = -3; z <= 3; z++)
        for (int x = -3; x <= 3; x++)
            s.Put(x, 4, z, (z & 1) != 0 ? BlockIds.LogPlaced : c.Chance(0.5, x, 4, z, 7) ? BlockIds.Stone : BlockIds.Granite);
        foreach (int sx in new[] { -2, 2 })
        foreach (int sz in new[] { -2, 2 }) s.Column(sx, sz, 1, 3, BlockIds.LogPlaced);
        s.Open(0, 1, 3, 0, 2, 3);

        // Gang nach Süden: Trockenmauer links und rechts, Rahmen aus Stämmen, Dach
        s.Open(0, 1, 4, 0, 2, 7);
        for (int z = 4; z <= 7; z++)
        {
            s.Put(0, 0, z, BlockIds.Gravel);
            foreach (int sx in new[] { -1, 1 }) s.Column(sx, z, 1, 2, z is 4 or 6 ? BlockIds.LogPlaced : BlockIds.DryStoneWall);
            for (int x = -1; x <= 1; x++) s.Put(x, 3, z, z is 4 or 6 ? BlockIds.LogPlaced : BlockIds.Stone);
        }

        // Vorderseite: eine Mauer mit dem Eingang, davor ein kleiner Vorhof
        s.Box(-3, 1, 7, 3, 3, 7, BlockIds.DryStoneWall);
        s.Open(0, 1, 7, 0, 2, 7);
        s.Put(0, 3, 7, BlockIds.Granite);
        foreach (int sx in new[] { -3, 3 }) s.Box(sx, 1, 8, sx, 2, 9, BlockIds.DryStoneWall);
        for (int z = 8; z <= 10; z++)
        for (int x = -1; x <= 1; x++) s.PutChance(x == 0 ? 1.0 : 0.6, x, 0, z, BlockIds.Gravel, 8);

        // Randsteine am Fuß des Hügels
        for (int k = 0; k < 24; k++)
        {
            double a = k * System.Math.PI / 12;
            int x = (int)System.Math.Round(7.8 * System.Math.Cos(a)), z = (int)System.Math.Round(7.8 * System.Math.Sin(a));
            if (z > 3 && System.Math.Abs(x) <= 4) continue;
            if (!c.Chance(0.65, x, 1, z, 9)) continue;
            s.Put(x, 1, z, BlockIds.Granite);
            if (c.Chance(0.2, x, 2, z, 9)) s.Put(x, 2, z, BlockIds.Granite);
        }

        // Inhalt: Bahre aus Granit mit Beigaben, drei Truhen
        s.Box(0, 1, 0, 0, 1, 1, BlockIds.Granite);
        s.Put(0, 2, 0, BlockIds.LooseFlint);
        s.Put(0, 2, 1, BlockIds.LooseStones);
        s.Chest(0, 1, -2, rich: true);
        s.Chest(-2, 1, 0);
        s.Chest(2, 1, 0);
        s.Reserve(-2, 1, -2, 2, 3, 2);
        s.Reserve(0, 1, 3, 0, 3, 10);
        s.Reserve(-1, 1, 8, 1, 3, 10);

        // Verfall: innen sickert Erde nach, außen fällt die Vorderseite ein und die Randsteine stürzen
        s.Weather((x, y, z, id) =>
        {
            if (System.Math.Abs(x) > 3 || z < -3 || z > 6) return 0;
            return id switch
            {
                BlockIds.DryStoneWall => 0.12,
                BlockIds.LogPlaced => System.Math.Abs(x) == 2 && System.Math.Abs(z) == 2 || y < 3 ? 0 : 0.2,
                BlockIds.Stone or BlockIds.Granite => y >= 3 ? 0.2 : 0,
                _ => 0,
            };
        }, 11, BlockIds.Dirt);
        s.Weather((x, y, z, id) =>
        {
            if (id is not (BlockIds.DryStoneWall or BlockIds.Granite or BlockIds.Stone)) return 0;
            if (z >= 7 && System.Math.Abs(x) <= 3) return y >= 3 ? 0.35 : y == 2 ? 0.25 : 0.06;
            bool inside = System.Math.Abs(x) <= 3 && z >= -3 && z <= 6;
            return inside ? 0 : y >= 2 ? 0.3 : 0.12;
        }, 13);
        s.Collapse();
        s.Rubble(0.6, BlockIds.LooseStones, 0.45);
        s.Scatter(-8, -8, 8, 8, BlockIds.LooseStones, 0.04, 53);
        s.Scatter(-8, -8, 8, 8, BlockIds.TallGrass, 0.15, 55);
        s.Overgrow(0.3, 0.12);

        s.Commit();
    }

    // ---------------- Steinschlagplatz ----------------

    private static void Knapping(StructureContext c)
    {
        var s = new RuinSite(c);
        s.Level(6);
        // Markierungen zuerst: die Zellen bleiben frei von Schutt und Haufen
        s.Marker(0, 1, 3, MarkerKind.Spawn);
        s.Marker(-3, 1, 5, MarkerKind.Spawn);
        s.Marker(0, 0, -1, MarkerKind.Center);

        // Felsrücken aus Kalkstein; an den Flächen sitzen Feuersteinadern
        for (int z = -8; z <= 3; z++)
        for (int x = -8; x <= 8; x++)
        {
            double e = x * x / 30.25 + (z + 3) * (z + 3) / 12.96;
            int h = e >= 1 ? 0 : (int)System.Math.Round(4 * System.Math.Pow(1 - e, 0.65) + s.Noise(x, z, 3, 9) * 1.2 - 0.6);
            if (System.Math.Abs(x) <= 2 && z >= -4 && z <= 1) h = System.Math.Max(h, 3);
            for (int y = 1; y <= h; y++)
            {
                double u = c.Roll(x, y, z, 17);
                ushort id = y >= h - 1 && c.Roll(x, y, z, 18) < 0.16 ? BlockIds.FlintVein
                    : u < 0.72 ? BlockIds.Limestone : u < 0.87 ? BlockIds.Stone : BlockIds.Sandstone;
                s.Put(x, y, z, id);
            }
        }

        // Höhle nach Süden, innen Kies und Adern in den Wänden, hinten die Truhe
        s.Open(-1, 1, -3, 0, 2, 1);
        s.Box(-1, 0, -3, 0, 0, 1, BlockIds.Gravel);
        for (int z = -3; z <= 0; z++)
        for (int y = 1; y <= 2; y++)
        {
            s.PutChance(0.3, -2, y, z, BlockIds.FlintVein, 19);
            s.PutChance(0.3, 1, y, z, BlockIds.FlintVein, 20);
        }
        s.Chest(-1, 1, -3);
        s.Reserve(-1, 1, -3, 0, 2, 2);

        // Platz vor dem Felsen: Kies, Abschlag, zwei Schlagsteine, eine flache Grube, ein Windschirm
        for (int z = 2; z <= 5; z++)
        for (int x = -5; x <= 5; x++)
        {
            double e = x * x / 30.25 + (z - 3.5) * (z - 3.5) / 4.84;
            if (e < 1 && c.Chance(0.85, x, 0, z, 21)) s.Put(x, 0, z, BlockIds.Gravel);
        }
        s.Put(-2, 1, 3, BlockIds.Granite);
        s.Put(-2, 2, 3, BlockIds.LooseFlint);
        s.Put(3, 1, 4, BlockIds.Sandstone);
        s.Open(4, 0, 2, 5, 0, 3);
        s.Box(4, -1, 2, 5, -1, 3, BlockIds.Gravel);
        s.Column(-6, 2, 1, 2, BlockIds.LogPlaced);
        s.Column(-6, 5, 1, 2, BlockIds.LogPlaced);
        s.Box(-6, 1, 3, -6, 2, 4, BlockIds.WattleFence);

        s.Weather((x, y, z, id) => id switch
        {
            BlockIds.WattleFence => 0.3,
            BlockIds.LogPlaced => y >= 2 ? 0.3 : 0.05,
            _ => 0,
        });
        s.Collapse();
        s.Scatter(-5, 2, 5, 5, BlockIds.LooseFlint, 0.22, 52);
        s.Scatter(-5, 2, 5, 5, BlockIds.LooseStones, 0.1, 53);
        s.Scatter(-6, -7, 6, 6, BlockIds.TallGrass, 0.14, 55);
        s.Overgrow(0.1, 0.1);

        s.Commit();
    }
}
