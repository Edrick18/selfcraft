using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Bauwerke der Epoche Kupfer: Lehm (Stampflehm, Lehmziegel, Flechtwerk mit Putz), einfache Bretter, Erz und das erste Metall. Wie in der Steinzeit
/// ist alles verfallen (siehe <see cref="RuinSite"/>). Die Zahlen (Wahrscheinlichkeiten, Höhen) sind vorläufig, von Claude gesetzt.
/// </summary>
public static class CopperAgeStructures
{
    public static IEnumerable<StructureDef> Defs() =>
    [
        new("wattle_hut", "Verfallene Hütte", Epoch.Copper, 8, Hut)
        {
            Weight = 1.5, MaxSlope = 3, Up = 9, Down = 5,
            About = "Eine Hütte aus Stampflehm und Flechtwerk mit eingestürztem Strohdach, Feuerstelle und Vorratsgefäßen; drinnen liegt ein eingestürzter Lehmofen, davor ein morsches Fass, und in der Ecke steht eine Truhe.",
        },
        new("smelting_site", "Alte Schmelzstelle", Epoch.Copper, 9, Smelting)
        {
            Weight = 0.7, MaxSlope = 3, Up = 8, Down = 5,
            About = "Zerfallene Lehmöfen mit Schlackehaufen, der Rest eines Kohlemeilers und ein Werkplatz, von dessen Amboss nur der Klotz geblieben ist; zwischen Ofen und Mauer steht eine reiche Truhe.",
        },
        new("ore_pit", "Schürfgrube", Epoch.Copper, 8, OrePit)
        {
            Weight = 0.7, MaxSlope = 3, Up = 8, Down = 5,
            About = "Eine offene Grube mit Rampe, Leiter und einem gestützten Stollen: am Boden liegen Kupfer- und Zinnerz, am Ende des Stollens eine Truhe.",
        },
        new("granary", "Alter Speicher", Epoch.Copper, 8, Granary)
        {
            Weight = 0.8, MaxSlope = 2, Up = 11, Down = 4,
            About = "Ein Speicher auf Pfählen mit Leiter, Vorratsgefäßen und morschen Fässern unter einem hohen Dach; Truhen mit Vorräten und Werkzeug stehen drinnen und darunter.",
        },
    ];

    private static bool Earthy(ushort id) => id is BlockIds.Dirt or BlockIds.Grass or BlockIds.Cob or BlockIds.MudBrick or BlockIds.BranchyLeaves;

    // ---------------- Verfallene Hütte ----------------

    private static void Hut(StructureContext c)
    {
        var s = new RuinSite(c);
        s.Level(6);
        // Markierungen zuerst: die Zellen bleiben frei von Schutt und Haufen
        s.Marker(1, 1, 1, MarkerKind.Spawn);
        s.Marker(0, 1, 5, MarkerKind.Spawn);
        s.Marker(0, 0, 0, MarkerKind.Center);

        // Wände: unten Stampflehm, darüber Flechtwerk mit Putz (zum Teil rissig), Eckpfosten aus Stämmen
        for (int z = -3; z <= 3; z++)
        for (int x = -3; x <= 3; x++)
        {
            if (System.Math.Abs(x) != 3 && System.Math.Abs(z) != 3) continue;
            s.Foundation(x, z, BlockIds.Stone, 4);
            s.Put(x, 1, z, BlockIds.Cob);
            for (int y = 2; y <= 3; y++) s.Put(x, y, z, c.Chance(0.3, x, y, z, 3) ? BlockIds.DaubWattleCracked : BlockIds.WattleDaub);
        }
        foreach (int sx in new[] { -3, 3 })
        foreach (int sz in new[] { -3, 3 }) s.Column(sx, sz, 1, 4, BlockIds.LogPlaced);
        // Tür im Süden mit Rahmen, ein Fenster im Osten
        s.Column(-1, 3, 1, 3, BlockIds.LogPlaced);
        s.Column(1, 3, 1, 3, BlockIds.LogPlaced);
        s.Open(0, 1, 3, 0, 2, 3);
        s.Put(0, 3, 3, BlockIds.LogPlaced);
        s.Open(3, 2, 0, 3, 2, 0);

        // Dach: ein Satteldach aus Zweigen und Stroh, ein Block über die Wände hinaus; der First ist ein Stamm
        for (int z = -4; z <= 4; z++)
        {
            int top = System.Math.Abs(z) >= 3 ? 4 : System.Math.Abs(z) == 2 ? 5 : System.Math.Abs(z) == 1 ? 6 : 7;
            for (int x = -4; x <= 4; x++)
            for (int y = 4; y <= top; y++) s.Put(x, y, z, y == 7 ? BlockIds.LogPlaced : BlockIds.BranchyLeaves);
        }

        // Innen: festgestampfter Boden, Feuerstelle, Truhe, Gefäße, Bank, der eingestürzte Backofen
        s.Box(-2, 0, -2, 2, 0, 2, BlockIds.Dirt);
        s.Box(-1, 0, -1, 1, 0, 1, BlockIds.Gravel);
        s.Put(0, 0, 0, BlockIds.CharcoalPile);
        s.Put(0, 1, 0, BlockIds.Campfire);
        s.Chest(-2, 1, -2);
        s.Put(-2, 1, 1, BlockIds.Vessel);
        s.Put(-2, 1, 2, BlockIds.Vessel);
        s.Box(2, 1, 1, 2, 1, 2, BlockIds.Planks);
        s.Put(2, 1, -2, RuinWrecks.Faced(c, WreckKind.ClayOven, 1));
        s.Reserve(-1, 1, -2, -1, 2, 2);
        s.Reserve(-2, 1, -1, -2, 2, -1);
        s.Reserve(0, 1, 2, 0, 2, 7);

        // Hürde im Osten: Flechtzaun, ein Trog
        s.Box(4, 1, -3, 6, 2, -3, BlockIds.WattleFence);
        s.Box(4, 1, 2, 6, 2, 2, BlockIds.WattleFence);
        s.Box(6, 1, -2, 6, 2, 1, BlockIds.WattleFence);
        s.Box(4, 1, -2, 4, 2, 1, BlockIds.WattleFence);
        s.Put(5, 1, 0, MachineFacings.Make(BlockIds.Trough, c.Rotation)); // der Trog dreht mit
        // vor der Tür: ein Weg aus Kies, ein morsches Regenfass, ein Gefäß
        for (int z = 4; z <= 7; z++) s.PutChance(0.85, 0, 0, z, BlockIds.Gravel, 4);
        s.Put(-3, 1, 5, RuinWrecks.Barrel(c, -3, 1, 5));
        s.Put(3, 1, 5, BlockIds.Vessel);

        s.Weather((x, y, z, id) =>
        {
            double n = s.Noise(x, z, 3.2, 8);
            return id switch
            {
                BlockIds.Cob => 0.06,
                BlockIds.WattleDaub or BlockIds.DaubWattleCracked => y == 2 ? 0.22 + 0.3 * n : 0.4 + 0.4 * n,
                BlockIds.LogPlaced => y >= 7 ? 0.5 : y >= 4 ? 0.25 : y == 3 ? 0.1 : 0,
                BlockIds.BranchyLeaves => 0.1 + 0.07 * (y - 4) + 0.6 * System.Math.Max(0, n - 0.3),
                BlockIds.WattleFence => 0.45,
                _ => 0,
            };
        });
        s.Collapse();
        s.Rubble(0.5, BlockIds.LooseSticks, 0.4);
        s.Scatter(-6, -6, 6, 6, BlockIds.LooseSticks, 0.03, 52);
        s.Scatter(-6, -6, 6, 6, BlockIds.LooseStones, 0.03, 53);
        s.Scatter(-6, -6, 6, 6, BlockIds.TallGrass, 0.16, 55);
        s.Overgrow(0.3, 0.22, Earthy);

        s.Commit();
    }

    // ---------------- Alte Schmelzstelle ----------------

    /// <summary>Ein Lehmofen: 3 × 3 Sockel mit hohlem Brennraum, der Mund zeigt nach <paramref name="mouth"/>, oben ein Schlot aus vier Steinen.</summary>
    private static void Furnace(RuinSite s, StructureContext c, int cx, int cz, int mouth, int height)
    {
        var (mx, mz) = Facings.Dir(mouth);
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
        {
            int x = cx + dx, z = cz + dz;
            if (dx == 0 && dz == 0)
            {
                s.Put(x, 0, z, BlockIds.Basalt); // Schlacke; die Kohle ist längst verbrannt
                s.Open(x, 1, z, x, height, z);
                continue;
            }
            s.Put(x, 1, z, dx != 0 && dz != 0 ? BlockIds.Cob : BlockIds.MudBrick);
            s.Put(x, 2, z, BlockIds.MudBrickDark);
            if (dx == 0 || dz == 0) // der Schlot ist ein Plus ohne Ecken
                for (int y = 3; y <= height; y++) s.Put(x, y, z, BlockIds.MudBrickDark);
        }
        s.Open(cx + mx, 1, cz + mz, cx + mx, 1, cz + mz); // der Mund
    }

    private static void Smelting(StructureContext c)
    {
        var s = new RuinSite(c);
        s.Level(7);
        // Markierungen zuerst: die Zellen bleiben frei von Schutt und Haufen
        s.Marker(0, 1, 3, MarkerKind.Spawn);
        s.Marker(-2, 1, 0, MarkerKind.Spawn);
        s.Marker(0, 0, 0, MarkerKind.Center);

        // Windwand im Norden und Westen aus Stampflehm; in der Ecke steht die reiche Truhe
        s.Box(-6, 1, -6, 3, 3, -6, BlockIds.Cob);
        s.Box(-6, 1, -5, -6, 2, -3, BlockIds.Cob);
        // zwei Öfen: der große mit dem Mund nach Süden, der kleine nach Westen
        Furnace(s, c, -3, -3, 2, 5);
        Furnace(s, c, 2, -3, 3, 3);
        s.Chest(-5, 1, -5, rich: true);
        s.Reserve(-5, 1, -5, 3, 2, -5);
        s.Reserve(-5, 1, -4, -5, 2, -4);

        // Schlackehaufen (dunkles Gestein) in der Mitte
        s.Heap(1, 1, 2.4, 3, (x, y, z) =>
        {
            double u = c.Roll(x, y, z, 14);
            return u < 0.5 ? BlockIds.Basalt : u < 0.9 ? BlockIds.Slate : BlockIds.Gravel;
        });
        // Reste eines Kohlemeilers im Südwesten: dunkler Boden, ein eingefallener Erdwall, darin ein kleiner Rest Kohle, verkohlte Scheite
        for (int z = 1; z <= 7; z++)
        for (int x = -7; x <= -1; x++)
        {
            double d = System.Math.Sqrt((x + 4) * (x + 4) + (z - 4) * (z - 4));
            if (d > 3.2) continue;
            s.Put(x, 0, z, c.Roll(x, 0, z, 19) < 0.6 ? BlockIds.Slate : BlockIds.Basalt);
            if (d > 2.0 && c.Chance(0.75, x, 1, z, 15)) s.Put(x, 1, z, BlockIds.Dirt);
            else if (d <= 1.6) s.Put(x, 1, z, d <= 1 ? BlockIds.CharcoalPile : BlockIds.Dirt);
        }
        s.Put(-4, 2, 4, BlockIds.Dirt);
        s.Column(-6, 4, 1, 2, BlockIds.LogPlaced);
        s.Put(-2, 1, 3, BlockIds.LogPlaced);
        s.Put(-4, 2, 6, BlockIds.LogPlaced);

        // Werkplatz im Südosten: ein Dach auf vier Pfosten, darunter der leere Ambossklotz, ein morsches Fass, Werkbank, Gefäß, die Truhe
        s.Box(2, 0, 2, 6, 0, 6, BlockIds.Gravel);
        foreach (int sx in new[] { 2, 6 })
        foreach (int sz in new[] { 2, 6 }) s.Column(sx, sz, 1, 3, BlockIds.LogPlaced);
        s.Box(2, 4, 2, 6, 4, 6, BlockIds.Planks);
        s.Put(4, 1, 3, RuinWrecks.Along(c, WreckKind.AnvilBlock, 0));
        s.Put(5, 1, 3, RuinWrecks.Barrel(c, 5, 1, 3));
        s.Box(3, 1, 5, 4, 1, 5, BlockIds.Planks);
        s.Put(3, 2, 5, BlockIds.Vessel);
        s.Chest(5, 1, 5);
        s.Reserve(3, 1, 2, 6, 2, 4);

        // Erzlager und Ton im Süden
        s.Heap(0.5, 6, 1.6, 2, (x, y, z) => c.Roll(x, y, z, 16) < 0.6 ? BlockIds.Stone : BlockIds.Granite);
        s.Heap(-1, -0.4, 1.2, 1, (x, y, z) => BlockIds.Clay);
        s.Put(-2, 1, 1, BlockIds.Vessel);

        s.Weather((x, y, z, id) =>
        {
            double n = s.Noise(x, z, 3.0, 8);
            return id switch
            {
                BlockIds.Cob => y == 1 ? 0.05 : y == 2 ? 0.3 + 0.3 * n : 0.5 + 0.3 * n,
                BlockIds.MudBrick => 0.08,
                BlockIds.MudBrickDark => y <= 2 ? 0.1 + 0.2 * n : 0.25 + 0.12 * (y - 3) + 0.2 * n,
                BlockIds.Planks => 0.45 + 0.3 * n,
                BlockIds.LogPlaced => y >= 3 ? 0.3 : 0.05,
                _ => 0,
            };
        });
        s.Collapse();
        s.Rubble(0.55, BlockIds.LooseStones, 0.4);
        s.Sprinkle(-1, 5, 3, 8, BlockIds.LooseCopper, 0.28, 72);
        s.Sprinkle(-1, 5, 3, 8, BlockIds.LooseTin, 0.15, 73);
        s.Scatter(-7, -7, 7, 7, BlockIds.LooseStones, 0.04, 53);
        s.Scatter(-7, -7, 7, 7, BlockIds.LooseCopper, 0.012, 56);
        s.Scatter(-7, -7, 7, 7, BlockIds.TallGrass, 0.1, 55);
        s.Overgrow(0.25, 0.14, Earthy);

        s.Commit();
    }

    // ---------------- Schürfgrube ----------------

    private static void OrePit(StructureContext c)
    {
        var s = new RuinSite(c);
        s.Level(6);
        // Markierungen zuerst: die Zellen bleiben frei von Schutt und Haufen
        s.Marker(-1, -3, 0, MarkerKind.Spawn);
        s.Marker(0, 1, 5, MarkerKind.Spawn);
        s.Marker(0, 0, 0, MarkerKind.Center);

        // die Grube: länglich, vier tief; nach Osten eine Rampe mit Stufen, an der Nordwand eine Leiter
        const int depth = 4;
        for (int z = -5; z <= 5; z++)
        for (int x = -6; x <= 7; x++)
        {
            double e = (x + 1) * (x + 1) / 11.56 + z * z / 10.89 + (s.Noise(x, z, 2.5, 9) - 0.5) * 0.3;
            int d = e < 1 ? depth : 0;
            if (x >= 3 && x <= 6 && System.Math.Abs(z) <= 1) d = System.Math.Max(d, 6 - x < depth ? 6 - x : depth); // Rampe: 3 → −3 … 6 → 0
            if (d <= 0) continue;
            s.Open(x, -d + 1, z, x, 0, z);
        }
        // Erz am Boden der Grube (Gestein ist sonst unberührt); die reichen Adern sind abgebaut
        for (int z = -3; z <= 3; z++)
        for (int x = -4; x <= 2; x++)
        {
            if (c.Roll(x, 5, z, 17) >= 0.16 || !s.Opaque(x, -depth, z) || s.Get(x, -depth + 1, z) != BlockIds.Air) continue;
            double u = c.Roll(x, 6, z, 17);
            s.Put(x, -depth, z, u < 0.45 ? BlockIds.CopperOre : u < 0.85 ? BlockIds.PoorCopperOre : BlockIds.TinOre);
        }
        s.Open(0, -3, -3, 0, 0, -3);
        for (int y = -3; y <= 0; y++) s.Put(0, y, -3, s.Ladder(LadderKind.Stick, 0));
        s.Keep(0, -3, -3, 0, 0, -3);
        s.Reserve(0, -3, -3, 0, 2, -3);

        // der Stollen nach Westen, gestützt mit Rahmen aus Stämmen, Erz in den Wänden, die reiche Truhe am Ende
        s.Open(-8, -3, 0, -5, -2, 0);
        s.Box(-8, -4, 0, -5, -4, 0, BlockIds.Stone);
        foreach (int fx in new[] { -5, -7 })
        {
            s.Column(fx, -1, -3, -2, BlockIds.LogPlaced);
            s.Column(fx, 1, -3, -2, BlockIds.LogPlaced);
            s.Box(fx, -1, -1, fx, -1, 1, BlockIds.LogPlaced);
        }
        foreach (int fx in new[] { -6, -8 })
        for (int y = -3; y <= -2; y++)
        foreach (int fz in new[] { -1, 1 })
        {
            double u = c.Roll(fx, y, fz, 18);
            if (u < 0.55) s.Put(fx, y, fz, u < 0.25 ? BlockIds.CopperOre : u < 0.5 ? BlockIds.PoorCopperOre : BlockIds.TinOre);
        }
        s.Chest(-8, -3, 0, rich: true);
        s.Chest(-3, -3, -2);
        s.Reserve(-8, -3, 0, -4, -2, 0);
        s.Reserve(3, -3, -1, 6, 2, 1);

        // Abraum rings um die Grube, Holzgestell am Rand
        s.Heap(-1, -6.2, 2.6, 3, (x, y, z) => c.Roll(x, y, z, 14) < 0.45 ? BlockIds.Dirt : c.Roll(x, y, z, 15) < 0.5 ? BlockIds.Gravel : BlockIds.Stone);
        s.Heap(2, 6, 2.2, 2, (x, y, z) => c.Roll(x, y, z, 16) < 0.5 ? BlockIds.Dirt : BlockIds.Gravel);
        foreach (int fx in new[] { 5, 7 }) s.Column(fx, -4, 1, 3, BlockIds.LogPlaced);
        s.Box(6, 3, -4, 6, 3, -4, BlockIds.WattleFence);
        s.Put(6, 1, -4, RuinWrecks.Barrel(c, 6, 1, -4));

        s.Weather((x, y, z, id) => id switch
        {
            BlockIds.LogPlaced => y >= 1 ? 0.3 : 0,
            BlockIds.WattleFence => 0.4,
            _ => 0,
        });
        s.Collapse();
        s.Rubble(0.5, BlockIds.LooseStones, 0.3);
        s.Scatter(-7, -7, 7, 7, BlockIds.LooseCopper, 0.05, 56);
        s.Scatter(-7, -7, 7, 7, BlockIds.LooseTin, 0.025, 57);
        s.Scatter(-7, -7, 7, 7, BlockIds.LooseStones, 0.05, 53);
        s.Scatter(-7, -7, 7, 7, BlockIds.TallGrass, 0.1, 55);
        s.Overgrow(0.2, 0.1, Earthy);

        s.Commit();
    }

    // ---------------- Alter Speicher ----------------

    private static void Granary(StructureContext c)
    {
        var s = new RuinSite(c);
        s.Level(6);
        // Markierungen zuerst: die Zellen bleiben frei von Schutt und Haufen
        s.Marker(0, 4, 1, MarkerKind.Spawn); // im Häuschen, über dem Brett, das stehen bleibt (Keep)
        s.Marker(2, 1, 4, MarkerKind.Spawn);
        s.Marker(0, 0, 0, MarkerKind.Center);

        // neun Pfähle tragen den Boden aus Brettern
        foreach (int px in new[] { -3, 0, 3 })
        foreach (int pz in new[] { -3, 0, 3 }) s.Column(px, pz, 1, 2, BlockIds.LogPlaced);
        s.Box(-3, 3, -3, 3, 3, 3, BlockIds.Planks);
        // das Häuschen darauf: Bretterwände, Ecken aus Stämmen, Tür nach Süden, Schlitz im Osten
        s.Walls(-2, -2, 2, 2, 4, 6, BlockIds.Planks);
        foreach (int sx in new[] { -2, 2 })
        foreach (int sz in new[] { -2, 2 }) s.Column(sx, sz, 4, 6, BlockIds.LogPlaced);
        s.Open(0, 4, 2, 0, 5, 2);
        s.Open(2, 5, 0, 2, 5, 0);
        // hohes Dach aus Zweigen und Stroh, eine Stufe weit über die Wände hinaus
        for (int i = 0; i < 4; i++)
        {
            int r = 3 - i;
            s.Box(-r, 7 + i, -r, r, 7 + i, r, i == 3 ? BlockIds.LogPlaced : BlockIds.BranchyLeaves);
        }
        // Geländer an der Außenkante, vorn eine Lücke für die Leiter
        for (int x = -3; x <= 3; x++)
        {
            if (x != 0) s.Put(x, 4, 3, BlockIds.WattleFence);
            s.Put(x, 4, -3, BlockIds.WattleFence);
        }
        for (int z = -2; z <= 2; z++)
        {
            s.Put(-3, 4, z, BlockIds.WattleFence);
            s.Put(3, 4, z, BlockIds.WattleFence);
        }
        // die Leiter vorn an der Mitte: unten auf dem Boden, oben bis zur Kante
        for (int y = 1; y <= 3; y++) s.Put(0, y, 4, s.Ladder(LadderKind.Stick, 0));
        s.Keep(0, 1, 4, 0, 3, 4);
        s.Keep(0, 1, 3, 0, 3, 3);
        s.Keep(0, 3, 1, 0, 3, 2);
        s.Keep(-1, 3, 0, 0, 3, 0); // bis zur Truhe trägt der Boden
        s.Reserve(0, 1, 4, 0, 3, 7);
        s.Reserve(0, 4, 0, 0, 6, 3);
        s.Reserve(-1, 4, 0, -1, 5, 0);
        // Inhalt: oben Truhe, Gefäße und ein morsches Fass, unten unter dem Boden eine zweite Truhe
        s.Chest(-1, 4, -1);
        s.Put(1, 4, -1, BlockIds.Vessel);
        s.Put(1, 4, 0, BlockIds.Vessel);
        s.Put(-1, 4, 1, RuinWrecks.Barrel(c, -1, 4, 1));
        s.Chest(-2, 1, 1);
        s.Put(2, 1, -1, RuinWrecks.Barrel(c, 2, 1, -1));
        s.Put(3, 1, 5, RuinWrecks.Barrel(c, 3, 1, 5));
        s.Put(-3, 1, 5, BlockIds.Vessel);
        for (int z = 4; z <= 7; z++) s.PutChance(0.85, 0, 0, z, BlockIds.Gravel, 4);

        s.Weather((x, y, z, id) =>
        {
            double n = s.Noise(x, z, 3.0, 8);
            return id switch
            {
                BlockIds.Planks => y == 3 ? 0.1 + 0.15 * n : y == 4 ? 0.2 + 0.2 * n : 0.3 + 0.35 * n,
                BlockIds.LogPlaced => y >= 10 ? 0.6 : y >= 4 ? 0.15 : 0.04,
                BlockIds.BranchyLeaves => 0.1 + 0.08 * (y - 7) + 0.55 * System.Math.Max(0, n - 0.3),
                BlockIds.WattleFence => 0.45,
                _ => 0,
            };
        });
        s.Collapse();
        s.Rubble(0.5, BlockIds.LooseSticks, 0.35);
        s.Scatter(-6, -6, 6, 6, BlockIds.LooseSticks, 0.03, 52);
        s.Scatter(-6, -6, 6, 6, BlockIds.LooseStones, 0.03, 53);
        s.Scatter(-6, -6, 6, 6, BlockIds.TallGrass, 0.16, 55);
        s.Overgrow(0.3, 0.2, Earthy);

        s.Commit();
    }
}
