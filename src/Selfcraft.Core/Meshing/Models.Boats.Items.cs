using System.Numerics;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Gegenstände der Boote in der Hand, am Boden und im Symbol. Jeder Kiel zeigt sein Boot im Kleinen: dasselbe Holz oder Blech,
/// Spanten und das, woran man es erkennt (Rampe, Ballast, Ruder, Schraube, Flügel).
/// </summary>
public static partial class Models
{
    private static readonly Dictionary<ushort, IReadOnlyList<ModelBox>?> BoatsItemCache = new();

    /// <summary>Form in der Hand und im Symbol; null nimmt bei Blöcken die Form in der Welt, bei Gegenständen ein Klötzchen.</summary>
    private static IReadOnlyList<ModelBox>? BoatsItem(ushort id)
    {
        lock (Lock)
        {
            if (BoatsItemCache.TryGetValue(id, out var cached)) return cached;
            return BoatsItemCache[id] = id switch
            {
                ItemIds.Raft => Crafted(RaftItem),
                ItemIds.RowBoatKeel => Crafted(RowBoatKeelItem),
                ItemIds.BargeKeel => Crafted(BargeKeelItem),
                ItemIds.SailBoatKeel => Crafted(SailBoatKeelItem),
                ItemIds.TrawlerKeel => Crafted(TrawlerKeelItem),
                ItemIds.SteamerKeel => Crafted(SteamerKeelItem),
                ItemIds.ElectricKeel => Crafted(ElectricKeelItem),
                ItemIds.FoilKeel => Crafted(FoilKeelItem),
                ItemIds.Paddle => PaddleItem(),
                ItemIds.Sailcloth => Crafted(SailclothItem),
                ItemIds.TrawlNet => Crafted(TrawlNetItem),
                ItemIds.Propeller => Crafted(PropellerItem),
                _ => null,
            };
        }
    }

    /// <summary>In der Werft gebaut: Mitte im Ursprung, Bug nach +X; hier auf die Blockecke geschoben.</summary>
    private static List<ModelBox> Crafted(Action<Shipyard> build)
    {
        var yard = new Shipyard(BoatKind.Raft);
        build(yard);
        return [.. yard.Launch().Pieces.Select(p => ToCorner(p.Box))];
    }

    // ---------------- Floß ----------------

    /// <summary>Vier Stämme, zwei Querhölzer, an jeder Kreuzung mit Schnur gebunden.</summary>
    private static void RaftItem(Shipyard y)
    {
        for (int i = 0; i < 4; i++)
        {
            // entrindet, dazwischen dunkle Fugen: Platten und Moos der Rinde wären in dieser Größe nur Flecken
            float z = (i - 1.5f) * 4.1f, r = i % 2 == 0 ? 1.5f : 1.4f;
            y.Round(0, -7.4f + i * 3 % 5 * 0.22f, 7.5f - i * 2 % 5 * 0.24f, -1.4f, z, r, BoatTiles.Floor, BoatTiles.LogEnd);
            if (i > 0) y.Box(-7, -2.4f, z - 3, 7, -0.45f, z - 1.2f, BoatTiles.Tarred, grain: 0);
            foreach (float x in (float[])[-5, 5])
            {
                y.Box(x - 0.6f, -3.35f, z - r * 0.7f, x + 0.6f, 2.15f, z + r * 0.7f, BoatTiles.Cord, grain: 1);
            }
        }
        foreach (float x in (float[])[-5, 5]) y.Round(2, -7.8f, 7.8f, x, 0.75f, 1.2f, BoatTiles.Frame, BoatTiles.LogEnd);
    }

    // ---------------- Kiele ----------------

    /// <summary>Spant quer über dem Kiel: Bodenwrange und zwei Arme, nach außen geneigt.</summary>
    private static void Rib(Shipyard y, float x, float low, float half, float high, float wide, int tile)
    {
        y.Box(x - wide / 2, low, -half, x + wide / 2, low + wide, half, tile, grain: 2);
        foreach (int s in (int[])[1, -1])
            y.Spar(new Vector3(x, low + wide * 0.4f, s * (half - 0.3f)), new Vector3(x, high, s * (half + 1.3f)), wide * 0.96f, wide * 0.8f, tile);
    }

    /// <summary>Kiel mit gebogenem Vorsteven aus drei Stücken.</summary>
    private static void Backbone(Shipyard y, float low, float thick, float half, float bow, float high, int keel, int stem)
    {
        y.Box(-7.4f, low, -half, 4.2f, low + thick, half, keel, grain: 0);
        var from = new Vector3(3.9f, low + thick / 2, 0);
        foreach (var to in (Vector3[])[new(bow - 1.9f, low + thick * 0.5f + (high - low) * 0.12f, 0), new(bow - 0.6f, low + (high - low) * 0.5f, 0), new(bow, high, 0)])
        {
            var d = Vector3.Normalize(to - from) * 0.35f;
            y.Spar(from - d, to + d, half * 1.9f, thick * 0.95f, stem);
            from = to;
        }
    }

    private static void RowBoatKeelItem(Shipyard y)
    {
        Backbone(y, -4.4f, 1.7f, 0.85f, 7.6f, 4.4f, BoatTiles.Frame, BoatTiles.Frame);
        for (int i = 0; i < 4; i++) Rib(y, -5 + i * 2.9f, -2.8f, i == 0 ? 2.4f : i == 3 ? 2.2f : 3, 1.4f, 0.95f, BoatTiles.Ash);
        // Heckspiegel aus zwei Planken und der erste Plankengang mit Kupfernieten
        y.Box(-7.5f, -3.4f, -2.6f, -6.6f, -0.6f, 2.6f, BoatTiles.Clinker, grain: 2);
        y.Box(-7.4f, -0.6f, -3.2f, -6.5f, 2.2f, 3.2f, BoatTiles.Clinker, grain: 2);
        foreach (int s in (int[])[1, -1])
            y.Spar(new Vector3(-7, -2.3f, s * 2.2f), new Vector3(4.6f, -2.3f, s * 1.9f), 0.5f, 1.7f, BoatTiles.Clinker);
        y.Box(-5.5f, -1.85f, -0.6f, 4.6f, -1.2f, 0.6f, BoatTiles.Floor, grain: 0);
    }

    /// <summary>Flacher Boden aus schweren Bohlen, an beiden Enden eine Rampe.</summary>
    private static void BargeKeelItem(Shipyard y)
    {
        for (int i = 0; i < 3; i++)
        {
            float z = (i - 1) * 3.1f;
            y.Box(-5.4f, -3, z - 1.5f, 5.4f, -1.5f, z + 1.5f, BoatTiles.Tarred, grain: 0);
            foreach (int s in (int[])[1, -1]) // Rampen
                y.Spar(new Vector3(s * 5, -2.25f, z), new Vector3(s * 7.7f, 0.9f, z), 2.96f, 1.45f, BoatTiles.Tarred, BoatTiles.LogEnd);
        }
        foreach (float x in (float[])[-4.4f, 0, 4.4f]) // Querbalken mit Knien
        {
            y.Box(x - 0.8f, -1.5f, -5.3f, x + 0.8f, 0, 5.3f, BoatTiles.Frame, grain: 2);
            foreach (int s in (int[])[1, -1])
            {
                y.Box(x - 0.7f, -1.4f, s * 5 - 0.7f, x + 0.7f, 3, s * 5 + 0.7f, BoatTiles.Frame, BoatTiles.LogEnd, grain: 1);
                y.Box(x - 0.4f, -0.1f, s * 3 - 0.4f, x + 0.4f, 0.35f, s * 3 + 0.4f, BoatTiles.Riveted); // Bolzen
            }
        }
        y.Box(-5.2f, -0.15f, -1.5f, 5.2f, 0.75f, 1.5f, BoatTiles.Floor, grain: 0);
    }

    /// <summary>Tiefer Kiel mit Ballast, in der Mitte die Spur mit dem Fuß des Mastes.</summary>
    private static void SailBoatKeelItem(Shipyard y)
    {
        Backbone(y, -2.6f, 1.6f, 0.8f, 7.6f, 4.6f, BoatTiles.Frame, BoatTiles.Cream);
        y.Box(-4.2f, -5, -0.55f, 2.4f, -2.5f, 0.55f, BoatTiles.Bottom, grain: 0); // Flosse und Bleischuh
        y.Box(-4.6f, -6.6f, -1.05f, 1.8f, -5, 1.05f, BoatTiles.Riveted, grain: 0);
        y.Box(1.8f, -6.2f, -0.8f, 2.8f, -5.2f, 0.8f, BoatTiles.Riveted, grain: 0);
        for (int i = 0; i < 3; i++) Rib(y, -5.4f + i * 4.1f, -1.1f, 2.7f, 2.2f, 0.9f, BoatTiles.Ash);
        y.Box(-7.5f, -1.2f, -0.7f, -6.4f, 3.2f, 0.7f, BoatTiles.Cream, grain: 1); // Achtersteven
        y.Box(-0.4f, -1.1f, -1.5f, 2, -0.1f, 1.5f, BoatTiles.Frame, grain: 0);
        y.Round(1, -0.2f, 6.4f, 0.8f, 0, 1, BoatTiles.Ash, BoatTiles.LogEnd);
        y.Box(-0.35f, 4.4f, -1.15f, 1.95f, 5.2f, 1.15f, BoatTiles.Cord);
        y.Box(-0.3f, 0.8f, -1.1f, 1.9f, 1.4f, 1.1f, BoatTiles.Brass);
    }

    /// <summary>Schwerer Balkenkiel mit Eisenschuh und dem Ruder am Heck, die Spanten dicht an dicht.</summary>
    private static void TrawlerKeelItem(Shipyard y)
    {
        Backbone(y, -4.2f, 2.3f, 1.15f, 7.5f, 4.8f, BoatTiles.Frame, BoatTiles.Blue);
        y.Box(-7.5f, -5, -1.3f, 4.4f, -4.1f, 1.3f, BoatTiles.Riveted, grain: 0);
        for (int i = 0; i < 4; i++)
        {
            Rib(y, -4.4f + i * 2.55f, -1.95f, 3.1f, 2.9f, 1.2f, BoatTiles.Frame);
            y.Box(-4.8f + i * 2.55f, -0.85f, -0.35f, -4 + i * 2.55f, -0.45f, 0.35f, BoatTiles.Brass);
        }
        foreach (int s in (int[])[1, -1]) // Barkholz
            y.Spar(new Vector3(-6.6f, 2, s * 3.9f), new Vector3(4.6f, 2, s * 3.9f), 0.7f, 1.3f, BoatTiles.Blue);
        y.Box(-7, -2.2f, -0.9f, -5.9f, 3.8f, 0.9f, BoatTiles.Frame, grain: 1);
        y.Box(-8.4f, -4.4f, -0.45f, -7.2f, 2.4f, 0.45f, BoatTiles.Blue, grain: 1); // Ruder
        foreach (float h in (float[])[-3, 0.8f]) y.Box(-8.2f, h, -0.65f, -5.8f, h + 0.7f, 0.65f, BoatTiles.Riveted);
    }

    /// <summary>Doppel-T-Träger aus Stahl mit genieteten Spanten, unten Rostschutzrot, der Steven mit Messing.</summary>
    private static void SteamerKeelItem(Shipyard y)
    {
        y.Box(-7.5f, -4.4f, -1.8f, 5.4f, -3.4f, 1.8f, BoatTiles.RivetedRed, grain: 0);
        y.Box(-7.5f, -3.4f, -0.5f, 5.4f, -1.3f, 0.5f, BoatTiles.Riveted, grain: 0);
        y.Box(-7.5f, -1.3f, -1.4f, 5.4f, -0.5f, 1.4f, BoatTiles.Riveted, grain: 0);
        for (int i = 0; i < 4; i++) // Spanten aus Winkelstahl
        {
            float x = -5.8f + i * 3.3f;
            y.Box(x - 0.6f, -0.6f, -3.6f, x + 0.6f, 0.4f, 3.6f, BoatTiles.Riveted, grain: 2);
            foreach (int s in (int[])[1, -1])
            {
                y.Box(x - 0.6f, -0.5f, s * 3.6f - 0.6f, x + 0.6f, 4, s * 3.6f + 0.6f, BoatTiles.Riveted, grain: 1);
                y.Box(x - 0.75f, 3.5f, s * 3.6f - 0.75f, x + 0.75f, 4.3f, s * 3.6f + 0.75f, BoatTiles.Teak, grain: 0);
            }
        }
        foreach (int s in (int[])[1, -1]) y.Box(-7.2f, -0.45f, System.Math.Min(s * 3.8f, s * 4.4f), 4.8f, 1.7f, System.Math.Max(s * 3.8f, s * 4.4f), BoatTiles.RivetedRed, grain: 0);
        y.Box(5, -4.3f, -0.8f, 6.8f, 4.8f, 0.8f, BoatTiles.Riveted, grain: 1); // gerader Steven
        y.Box(6.5f, -3.6f, -0.5f, 7.4f, 4.6f, 0.5f, BoatTiles.Riveted, grain: 1);
        y.Box(4.8f, 4.6f, -1, 7.6f, 5.6f, 1, BoatTiles.Brass);
    }

    /// <summary>Glatter weißer Kiel mit türkisem Streifen, hinten Welle und Schraube.</summary>
    private static void ElectricKeelItem(Shipyard y)
    {
        Backbone(y, -3, 2, 1.3f, 7.7f, 3.8f, BoatTiles.White, BoatTiles.White);
        y.Box(-6.9f, -2.5f, -1.45f, 3.6f, -1.7f, 1.45f, BoatTiles.Turquoise, grain: 0);
        for (int i = 0; i < 3; i++) Rib(y, -4.6f + i * 3.5f, -1.1f, 2.9f, 2, 0.9f, BoatTiles.White);
        foreach (int s in (int[])[1, -1]) // Reling im Kleinen
            y.Spar(new Vector3(-5.2f, 1.9f, s * 4.1f), new Vector3(3.2f, 1.9f, s * 4.1f), 0.8f, 0.8f, BoatTiles.Turquoise);
        // Motor in der Gondel, Welle und Schraube
        y.Box(-6, -5, -0.55f, -4, -2.9f, 0.55f, BoatTiles.White);
        y.Round(0, -6.8f, -3, -5.5f, 0, 1.15f, BoatTiles.Riveted, BoatTiles.Riveted);
        y.Round(0, -7.6f, -6.7f, -5.5f, 0, 0.7f, BoatTiles.Brass, BoatTiles.Brass);
        for (int k = 0; k < 3; k++)
            y.Add(new(-7.5f, -4.95f, -0.75f, -7, -2.9f, 0.75f, BoatTiles.Of(BoatTiles.Brass), RotX: 60 + k * 120, Oy: -5.5f, Grain: 1));
    }

    /// <summary>Kiel aus Kohlefaser, darunter an Stielen die beiden Flügel mit hochgezogenen Spitzen.</summary>
    private static void FoilKeelItem(Shipyard y)
    {
        Backbone(y, 0.6f, 1.9f, 1.4f, 7.7f, 5, BoatTiles.Carbon, BoatTiles.Carbon);
        y.Box(-7.2f, 1.2f, -1.55f, 3.8f, 1.9f, 1.55f, BoatTiles.Orange, grain: 0);
        y.Box(-7.6f, 2.4f, -2.6f, -6.4f, 4.6f, 2.6f, BoatTiles.Carbon, grain: 2);
        y.Box(-7.75f, 4.5f, -2.8f, -6.2f, 5.1f, 2.8f, BoatTiles.Orange, grain: 2);
        foreach (var (x, half) in ((float, float)[])[(3.2f, 6), (-5, 4.6f)])
        {
            foreach (int s in (int[])[1, -1])
            {
                y.Spar(new Vector3(x, 1, s * 1), new Vector3(x - 0.3f, -4.2f, s * 2.6f), 0.7f, 1.7f, BoatTiles.Carbon);
                y.Box(x - 1.35f, -4.9f, s > 0 ? half - 0.5f : -half - 0.4f, x + 1.35f, -2.7f, s > 0 ? half + 0.4f : -half + 0.5f, BoatTiles.Orange, grain: 0);
            }
            y.Box(x - 1.5f, -4.9f, -half, x + 0.7f, -4.15f, half, BoatTiles.Carbon, grain: 2);
            y.Box(x + 0.6f, -4.8f, -half + 0.2f, x + 1.4f, -4.3f, half - 0.2f, BoatTiles.Orange, grain: 2);
        }
        y.Box(-2.6f, 2.4f, -1, 1.6f, 3.2f, 1, BoatTiles.Riveted, grain: 0);
        y.Box(-1.8f, 3.1f, -0.7f, 0.6f, 3.6f, 0.7f, BoatTiles.Display);
    }

    // ---------------- Paddel, Tuch, Netz, Schraube ----------------

    /// <summary>Das Paddel der Figur, etwas kürzer und kräftiger, schräg über das Feld.</summary>
    private static List<ModelBox> PaddleItem()
    {
        const float along = 0.76f, across = 1.2f, middle = BoatMotion.PaddleLength * 8;
        return [.. PaddleShape.Select(b => ToCorner(b with
        {
            X0 = b.X0 * across, X1 = b.X1 * across, Y0 = (b.Y0 + middle) * along, Y1 = (b.Y1 + middle) * along, Z0 = b.Z0 * across, Z1 = b.Z1 * across,
            RotZ = 138, // das Blatt oben rechts, wie der Kopf der Werkzeuge
        }))];
    }

    /// <summary>Gefaltetes Tuch, vorn die Bruchkanten, darüber eine umgeschlagene Ecke mit Ösen, kreuzweise verschnürt.</summary>
    private static void SailclothItem(Shipyard y)
    {
        for (int i = 0; i < 4; i++)
        {
            float low = -3.4f + i * 1.45f, slip = i * 7 % 3 * 0.3f;
            y.Box(-6.4f + slip, low, -4.6f, 6.2f + slip * 0.5f, low + 1.3f, 4.2f - slip * 0.6f, BoatTiles.Canvas, grain: 0);
            y.Box(-6.2f + slip, low + 0.25f, 4, 6 + slip * 0.5f, low + 1.05f, 4.75f - slip * 0.6f, BoatTiles.Canvas, grain: 0); // runder Bruch
        }
        y.Add(new(-5.4f, 2.4f, -3.4f, 0.4f, 2.95f, 1.6f, BoatTiles.Of(BoatTiles.Canvas), RotY: 24, Oy: 2, Ox: -2, Oz: -1, Grain: 0, Du: 0.4f));
        foreach (var (x, z) in ((float, float)[])[(-4.9f, 0.1f), (-3.1f, 1), (-1.3f, 1.8f)]) y.Box(x, 2.9f, z - 0.5f, x + 0.9f, 3.2f, z + 0.4f, BoatTiles.Brass);
        y.Box(2.2f, -3.65f, -4.95f, 3.1f, 2.8f, 5.05f, BoatTiles.Cord, grain: 1);
        y.Box(-6.75f, -3.6f, -2.9f, 6.75f, 2.75f, -2.1f, BoatTiles.Cord, grain: 0);
        y.Box(1.9f, 2.5f, -3.2f, 3.4f, 3.5f, -1.8f, BoatTiles.Cord); // Knoten
        y.Add(new(3.2f, 2.7f, -2.8f, 6.2f, 3.15f, -2.3f, BoatTiles.Of(BoatTiles.Cord), RotY: -28, Ox: 3.2f, Oz: -2.5f, Grain: 0));
    }

    /// <summary>Aufgerolltes Netz zwischen seinen beiden Scherbrettern, obenauf die Leine mit den Schwimmern.</summary>
    private static void TrawlNetItem(Shipyard y)
    {
        y.Round(0, -5.4f, 5.4f, -0.6f, 0, 3, BoatTiles.Frame);
        y.Round(0, -5.6f, 5.6f, -0.6f, 0, 3.5f, BoatTiles.Net);
        foreach (int s in (int[])[1, -1]) // Bretter mit eisernem Beschlag und Kettenauge
        {
            float x = s * 6.4f;
            y.Box(x - 0.65f, -4.6f, -4.6f, x + 0.65f, 4, 4.6f, BoatTiles.Frame, grain: 1);
            foreach (float z in (float[])[-3.6f, 2.5f]) y.Box(x - 0.85f, -4.75f, z, x + 0.85f, 4.15f, z + 1.1f, BoatTiles.Riveted, grain: 1);
            y.Box(x - 1, -0.9f, -1.1f, x + 1, 0.7f, 1.1f, BoatTiles.Brass);
        }
        foreach (float x in (float[])[-2.6f, 2.2f]) y.Round(0, x, x + 0.8f, -0.6f, 0, 3.8f, BoatTiles.Cord);
        y.Spar(new Vector3(-6, 3.6f, 2.4f), new Vector3(0, 3, 2.2f), 0.6f, 0.6f, BoatTiles.Cord);
        y.Spar(new Vector3(0, 3, 2.2f), new Vector3(6, 3.6f, 2.4f), 0.6f, 0.6f, BoatTiles.Cord);
        for (int i = 0; i < 4; i++) y.Round(0, -4.9f + i * 2.6f, -3 + i * 2.6f, 3.3f - (i is 1 or 2 ? 0.35f : 0), 2.3f, 1.05f, BoatTiles.Cork, BoatTiles.Cork);
    }

    /// <summary>Dreiflügelige Schraube aus Messing: Jeder Flügel ist in Stufen angestellt, vorn die Mutter auf dem Wellenstumpf.</summary>
    private static void PropellerItem(Shipyard y)
    {
        y.Round(2, -3.4f, 1.6f, 0, -0.9f, 1.9f, BoatTiles.Brass, BoatTiles.Brass);
        y.Round(2, -5, -3.2f, 0, -0.9f, 1, BoatTiles.Riveted, BoatTiles.Riveted);
        y.Round(2, 1.5f, 2.6f, 0, -0.9f, 1.25f, BoatTiles.Riveted, BoatTiles.Riveted);
        y.Round(2, 2.5f, 3.4f, 0, -0.9f, 0.7f, BoatTiles.Brass, BoatTiles.Brass);
        for (int k = 0; k < 3; k++)
            foreach (var (from, to, wide, back) in ((float, float, float, float)[])[(1.4f, 4, 3, 0), (3.7f, 6.4f, 4.8f, 0.12f), (6.1f, 7.8f, 3.6f, 0.24f)])
                for (int step = 0; step < 3; step++) // drei Stufen je Breite: die Steigung des Flügels
                {
                    float w = wide / 3, x = -wide / 2 + step * w, z = -1.4f + step * 0.75f - back;
                    y.Add(new(x, from - 0.9f, z - 0.45f, x + w, to - 0.9f - (step == 2 ? 0.5f : 0), z + 0.5f, BoatTiles.Of(BoatTiles.Brass),
                        RotZ: k * 120, Oy: -0.9f, Grain: 1, Du: step * 0.2f));
                }
    }

    /// <summary>Das Paddel aus einem Stück Esche: Knauf im Ursprung, das Blatt nach −Y, breit in X (Pixel).</summary>
    public static IReadOnlyList<ModelBox> PaddleShape => field ??= Separate(BuildPaddle());

    private static List<ModelBox> BuildPaddle()
    {
        const float length = BoatMotion.PaddleLength * 16, grip = BoatMotion.PaddleGrip * 16;
        int ash = BoatTiles.Of(BoatTiles.Ash), leather = BoatTiles.Of(BoatTiles.Leather), blade = BoatTiles.Of(BoatTiles.Blade), end = BoatTiles.Of(BoatTiles.LogEnd);
        return
        [
            new(-1.5f, -0.6f, -0.55f, 1.5f, 0.6f, 0.55f, ash, end, Grain: 0), // Knauf quer
            new(-0.5f, -length + 5, -0.5f, 0.5f, -0.4f, 0.5f, ash, Grain: 1),
            new(-0.68f, -grip - 1.6f, -0.68f, 0.68f, -grip + 1.6f, 0.68f, leather, Grain: 1),
            // Blatt: oben schmal, in der Mitte breit, unten gerundet, mit Rippe
            new(-1, -length + 7.4f, -0.3f, 1, -length + 9.2f, 0.3f, ash, Grain: 1),
            new(-1.7f, -length + 1, -0.27f, 1.7f, -length + 7.6f, 0.27f, blade, Grain: 1, Du: 0.1f),
            new(-1.15f, -length, -0.25f, 1.15f, -length + 1.4f, 0.25f, blade, Grain: 1, Du: 0.1f),
            new(-0.36f, -length + 2.4f, -0.5f, 0.36f, -length + 8.4f, 0.5f, ash, Grain: 1),
        ];
    }
}
