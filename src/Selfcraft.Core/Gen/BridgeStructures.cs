using Selfcraft.Core.Content;
using Selfcraft.Core.World;
using K = Selfcraft.Core.Gen.BronzeIronCanvas;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Alte Brücke: Bögen aus Quadern oder ein Gerüst aus Holz, quer über einen Fluss oder eine Schlucht. Gut die Hälfte ist noch ganz, bei den anderen fehlt ein
/// Bogen. Gesucht wird entlang gerader Linien durch die Zelle: nasse Strecken mit trockenen Ufern auf gleicher Höhe, die der Fluss quer schneidet, oder tiefe,
/// trockene Einschnitte.
/// </summary>
internal static class BridgeStructures
{
    public const string Key = "old_bridge", Name = "Alte Brücke";

    public static readonly StructureDef Def = new(Key, Name, Items.Epoch.Iron, Arches.Radius, _ => { })
    {
        About = "Steinbogen oder Holzgerüst über Fluss oder Schlucht, manchmal noch begehbar, manchmal in der Mitte eingestürzt. Eine Truhe steht an einem der Enden.",
    };

    /// <summary>Abstand der Stichproben und Linien je Richtung.</summary>
    private const int Step = 4, Lines = 9;

    private const int MostWide = 62, GorgeDepth = 8;

    /// <summary>Holzbrücken sind seltener und nie sehr lang; so viele Brücken sind noch heil.</summary>
    private const double WoodShare = 0.34, SoundShare = 0.55;

    private readonly record struct Crossing(bool AlongX, int From, int To, int Across, int Deck, double Score);

    public static IReadOnlyList<StructurePlan>? Place(SiteSearch s)
    {
        Crossing? best = null;
        for (int line = 0; line < 2 * Lines; line++)
        {
            bool alongX = line < Lines;
            const int m = StructureSites.Margin + 26;
            int across = m + (int)((line % Lines + s.Roll(2000 + line)) * (StructureSites.CellSize - 2 * m) / Lines);
            foreach (var c in Along(s, alongX, across))
                if ((best is null || c.Score > best.Value.Score) && Sound(s, c)) best = c;
        }
        return best is { } found ? Build(s, found) : null;
    }

    private static (int X, int Z) At(SiteSearch s, bool alongX, int along, int across) => alongX ? (s.X0 + along, s.Z0 + across) : (s.X0 + across, s.Z0 + along);

    /// <summary>Alle Übergänge auf einer Linie: von Ufer zu Ufer, in Blöcken ab dem Rand der Zelle.</summary>
    private static List<Crossing> Along(SiteSearch s, bool alongX, int across)
    {
        const int from = StructureSites.Margin + 28, n = (StructureSites.CellSize - 2 * from) / Step;
        var g = new Ground[n];
        for (int i = 0; i < n; i++)
        {
            var (x, z) = At(s, alongX, from + i * Step, across);
            g[i] = s.Gen.GroundWithoutLakes(x, z);
        }
        var found = new List<Crossing>();
        for (int i = 2; i < n - 2; i++)
        {
            if (!g[i].Flooded || g[i - 1].Flooded) continue;
            int j = i;
            while (j < n - 1 && g[j + 1].Flooded) j++;
            int wide = (j - i + 2) * Step;
            if (j >= n - 2 || wide > MostWide) { i = j; continue; }
            int left = g[i - 1].Height, right = g[j + 1].Height, water = g[(i + j) / 2].Water;
            var (mx, mz) = At(s, alongX, from + (i + j) * Step / 2, across);
            var river = s.Gen.RiverAt(mx, mz);
            double along = System.Math.Abs(alongX ? river.DirX : river.DirZ);
            if (river.Edge < 0 && !river.Lake && along < 0.7 && System.Math.Abs(left - right) <= 4 && System.Math.Max(left, right) <= water + 9)
                found.Add(new(alongX, from + (i - 1) * Step, from + (j + 1) * Step, across, System.Math.Max(System.Math.Max(left, right) + 1, water + 6),
                    2 + System.Math.Min(wide, 40) / 20.0 - along - System.Math.Abs(left - right) * 0.2));
            i = j;
        }
        // Schluchten: zwei gleich hohe Kanten, dazwischen alles tiefer
        for (int i = 2; i < n - 6; i++)
        {
            int left = g[i].Height, low = left;
            if (g[i].Flooded || g[i + 1].Height > left - 2 || System.Math.Abs(g[i - 2].Height - left) > 3) continue;
            for (int j = i + 1; j < n - 2 && (j - i) * Step <= MostWide; j++)
            {
                if (g[j].Height > left + 2) break;
                if ((j - i) * Step >= 16 && System.Math.Abs(g[j].Height - left) <= 2 && System.Math.Abs(g[j + 2].Height - g[j].Height) <= 3 && low <= left - GorgeDepth && !g[j].Flooded)
                {
                    int depth = left - low;
                    if (depth <= 34)
                        found.Add(new(alongX, from + i * Step, from + j * Step, across, System.Math.Max(left, g[j].Height) + 1, 1 + System.Math.Min(depth, 24) / 12.0 - (j - i) * Step / 60.0));
                    break;
                }
                low = System.Math.Min(low, g[j].Height);
            }
        }
        return found;
    }

    /// <summary>Wo die Pfeiler stehen: der erste und der letzte am Ufer.</summary>
    private static (int Start, int Spans) Piers(Crossing c)
    {
        int wide = c.To - c.From, spans = System.Math.Max(1, (wide + 3 + Arches.Pitch - 1) / Arches.Pitch);
        return ((c.From + c.To) / 2 - spans * Arches.Pitch / 2, spans);
    }

    private static bool Sound(SiteSearch s, Crossing c)
    {
        var (start, spans) = Piers(c);
        var (x0, z0) = At(s, c.AlongX, start - Arches.Pitch - 7, c.Across - 7);
        var (x1, z1) = At(s, c.AlongX, start + (spans + 1) * Arches.Pitch + 7, c.Across + 7);
        if (!s.Free(x0, z0, x1, z1) || c.Deck > WorldConstants.WorldHeight - 12) return false;
        for (int i = -1; i <= spans + 1; i++)
        {
            bool land = i <= 0 || i >= spans;
            foreach (int side in new[] { -3, 3 })
            {
                var (x, z) = At(s, c.AlongX, start + i * Arches.Pitch, c.Across + side);
                var g = s.Gen.GroundAt(x, z);
                if (g.Height > c.Deck + (land ? 1 : -3) || g.Height < c.Deck - (land ? 9 : 40) || land && g.Flooded || g.Water - g.Height > 12) return false;
            }
        }
        foreach (int end in new[] { start - Arches.Pitch - 6, start + (spans + 1) * Arches.Pitch + 6 })
        {
            var (x, z) = At(s, c.AlongX, end, c.Across);
            var g = s.Gen.GroundAt(x, z);
            if (g.Flooded || g.Height < c.Deck - 9 || g.Height > c.Deck + 1) return false;
        }
        return true;
    }

    private static List<StructurePlan> Build(SiteSearch s, Crossing c)
    {
        var (start, spans) = Piers(c);
        int rotation = c.AlongX ? 0 : 1;
        var (mx, mz) = At(s, c.AlongX, start, c.Across);
        var stone = Stonework.Here(s.Gen, mx, mz);
        bool wood = s.Roll(2100) < WoodShare && spans <= 4, sound = s.Roll(2101) < SoundShare;
        int gap = sound ? -1 : s.Pick(2102, 0, spans - 1), chestEnd = s.Pick(2103, 0, 1);
        var parts = new List<StructurePlan>();
        for (int i = -1; i <= spans + 1; i++)
        {
            var (x, z) = At(s, c.AlongX, start + i * Arches.Pitch, c.Across);
            int ground = s.Gen.SurfaceHeight(x, z), deck = c.Deck - ground, k = i;
            var def = Def with { Epoch = s.Epoch, Up = System.Math.Max(4, deck + 6), Down = 10, Calm = true, Bare = true };
            if (i < 0 || i > spans)
            {
                bool chest = i < 0 == (chestEnd == 0);
                // die Rampe steigt im Plan nach Westen an: am westlichen Ende also umgedreht
                parts.Add(s.Part(def with { Build = p => Ramp(p, stone, deck, wood, chest) }, x, z, ground, i < 0 ? rotation + 2 : rotation, 2200 + i + 1));
                continue;
            }
            int left = i == 0 ? Solid : i - 1 == gap ? s.Pick(2120 + i, 0, 3) : 5, right = i == spans ? Solid : i == gap ? s.Pick(2140 + i, 0, 3) : 5;
            var span = new ArchSpan(stone, deck, left, right, 1, false, 3);
            parts.Add(s.Part(def with { Build = wood ? p => Trestle(p, span) : p => Pier(p, span) }, x, z, ground, rotation, 2200 + i + 1));
        }
        return parts;
    }

    /// <summary>Seite eines Pfeilers, die im Ufer steckt: kein Bogen, sondern gemauert bis hinunter.</summary>
    private const int Solid = -1;

    private static void Pier(StructureContext c, ArchSpan span) => Arches.Draw(c, span);

    /// <summary>Die Auffahrt: vom Pflaster der Brücke in Stufen hinab auf das Gelände.</summary>
    private static void Ramp(StructureContext c, Stonework stone, int deck, bool wood, bool chest)
    {
        var v = new K(c, System.Math.Max(4, deck + 6), 10);
        const int r = Arches.Radius;
        int w = wood ? 2 : 3, end = v.Natural(r, 0), before = deck;
        for (int x = -r; x <= r; x++)
        {
            int y = (int)System.Math.Round(deck + (end - deck) * (x + r + 0.5) / (2 * r + 0.5));
            y = System.Math.Max(System.Math.Min(y, before), before - 1);
            for (int z = -w; z <= w; z++)
            {
                int ground = v.Natural(x, z);
                for (int k = System.Math.Max(-10, System.Math.Min(ground, y) - 1); k <= y; k++)
                    v.Set(x, k, z, k == y ? v.Roll(x, 26, z, 8) < 0.6 ? Paths.Stone : stone.Cobble : stone.At(v, x, k, z));
                for (int k = y + 1; k <= System.Math.Max(ground, y) + 4; k++) v.Set(x, k, z, BlockIds.Air); // Einschnitt, wo das Ufer höher ist
                if (y < before && System.Math.Abs(z) < w) v.Set(x, y + 1, z, stone.Stair(c, 3));
                if (System.Math.Abs(z) == w && y > ground && v.Wear(x, z, 53, 3) < 0.7) v.Set(x, y + 1, z, stone.At(v, x, y + 1, z));
            }
            before = y;
        }
        foreach (int z in new[] { -w, w }) // Pfosten am Anfang der Brücke
        {
            int y = deck + 1;
            v.Set(-r, y, z, stone.Ashlar);
            v.Set(-r, y + 1, z, stone.Ashlar);
            if (v.Roll(0, 3, z, 5) < 0.6) v.Set(-r, y + 2, z, Graves.Urn);
        }
        if (chest)
        {
            int z = w + 2, x = 2, y = v.Natural(x, z);
            if (y > -10 && y < deck + 3)
            {
                for (int k = y + 1; k <= y + 3; k++) v.Set(x, k, z, BlockIds.Air);
                v.Chest(x, y + 1, z);
                v.Set(x - 1, v.Natural(x - 1, z) + 1, z, BlockIds.LooseStones);
            }
        }
        SiteKit.Ivy(v, r, -4, deck + 1, 43);
        v.Marker(0, System.Math.Max(1, deck), 0, MarkerKind.Center);
        v.Flush();
    }

    /// <summary>Holzbrücke: zwei Böcke je Stück, darauf Längsbalken, Bohlen und ein Geländer, das in Stücken fehlt.</summary>
    private static void Trestle(StructureContext c, ArchSpan span)
    {
        int h = span.Deck;
        var v = new K(c, System.Math.Max(4, h + 6), 10);
        var stone = span.Stone;
        var (log, planks, _) = BronzeAgeStructures.Wood(c);
        foreach (int x in new[] { -3, 3 })
        {
            int reach = x < 0 ? span.Left : span.Right;
            bool land = reach == Solid;
            foreach (int z in new[] { -2, 2 })
            {
                int ground = v.Natural(x, z), top = reach is >= 0 and < 3 ? ground + (int)((h - 1 - ground) * (0.35 + 0.4 * v.Roll(x, 5, z, 3))) : h - 2;
                for (int y = System.Math.Max(-10, ground - 1); y <= top; y++) v.Set(x, y, z, y <= ground + 1 ? stone.Cobble : log);
            }
            if (reach is >= 0 and < 3 && !land) continue;
            for (int z = -2; z <= 2; z++) v.Set(x, h - 2, z, log); // Querholz
            if (h > 9) for (int z = -1; z <= 1; z++) v.Set(x, h - 7, z, planks);
        }
        for (int x = -Arches.Radius; x <= Arches.Radius; x++)
        {
            int reach = x < 0 ? span.Left : x > 0 ? span.Right : 5, away = System.Math.Abs(x);
            bool land = reach == Solid;
            if (!land && reach < 5 && away > reach + 1) continue;
            foreach (int z in new[] { -2, 2 }) v.Set(x, h - 1, z, log);
            for (int z = -2; z <= 2; z++)
            {
                if (land) for (int y = System.Math.Max(-10, v.Natural(x, z) - 1); y < h - 1; y++) v.Set(x, y, z, stone.At(v, x, y, z));
                if (land && System.Math.Abs(z) < 2) v.Set(x, h - 1, z, stone.Cobble);
                double rot = v.Wear(x, z, 61, 2);
                if (rot > 0.9 && System.Math.Abs(z) < 2 && !land && (x & 1) == 0) continue; // fehlende Bohle
                v.Set(x, h, z, planks);
            }
            foreach (int z in new[] { -2, 2 })
                if (v.Wear(x, z, 62, 3) < 0.66) v.Set(x, h + 1, z, BlockIds.WattleFence);
        }
        SiteKit.Ivy(v, Arches.Radius, 1, h, 44, 0.75);
        v.Marker(0, 1, 5, MarkerKind.Center);
        v.Flush();
    }
}
