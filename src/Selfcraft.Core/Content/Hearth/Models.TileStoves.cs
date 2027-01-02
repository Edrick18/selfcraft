using System.Collections.Concurrent;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Formen des Pakets Hearth: Kachelofen, Ofenbank, Rohr, dazu die Gegenstände. Ein Ofen ist gemauert und mit Kacheln verkleidet, je Blockseite vier mit abgesetztem Spiegel; wo zwei Teile
/// aneinanderstoßen, läuft die Wand durch, an freien Ecken steht eine Leiste, unten ein Sockel, oben ein Gesims. Darum richtet sich jedes Teil nach seinen Nachbarn. Die Kacheln sind
/// die der farbigen Keramik, es kommt keine dazu. Vorn ist +Z, die Richtung eines Blocks zeigt zur Rückseite.
/// </summary>
public static partial class Models
{
    /// <summary>Welche Nachbarn zum Ofen gehören, nach vorn (+Z) gedreht.</summary>
    [Flags]
    private enum StoveJoins { None = 0, Front = 1, Back = 2, Left = 4, Right = 8, Up = 16, Down = 32, Pipe = 64 }

    private static readonly ConcurrentDictionary<(ushort, StoveJoins), IReadOnlyList<ModelBox>> StoveShapes = new();

    /// <summary>Richtet sich die Form dieses Blocks nach den Nachbarn?</summary>
    public static bool HasStoveContext(ushort id) => HearthIds.IsStove(id);

    /// <summary>Das Teil, wie es zwischen seinen Nachbarn steht.</summary>
    public static IReadOnlyList<ModelBox> StoveContext(ushort id, Func<int, int, int, ushort> at)
    {
        var joins = StoveJoins.None;
        int facing = HearthIds.FacingOf(id);
        for (int f = 0; f < 4; f++)
        {
            var (dx, dz) = Facings.Dir(f);
            if (!StoveMeets(id, at(dx, 0, dz))) continue;
            joins |= (f - facing & 3) switch { 0 => StoveJoins.Back, 2 => StoveJoins.Front, 1 => StoveJoins.Right, _ => StoveJoins.Left };
        }
        ushort above = at(0, 1, 0), below = at(0, -1, 0);
        if (HearthIds.IsPipe(id) ? HearthIds.IsPipe(above) : HearthIds.IsMass(above)) joins |= StoveJoins.Up;
        if (HearthIds.IsPipe(id) ? HearthIds.IsPipe(below) : HearthIds.IsMass(below) && !HearthIds.IsBench(below)) joins |= StoveJoins.Down;
        if (HearthIds.IsPipe(above)) joins |= StoveJoins.Pipe;
        return StoveShapes.GetOrAdd((id, joins), static k => Separate(StoveShape(k.Item1, k.Item2)));
    }

    /// <summary>Stößt dieses Teil glatt an das nebenan? An der niedrigen Bank läuft die Wand des Ofens weiter, die Bank selbst endet an ihr.</summary>
    private static bool StoveMeets(ushort id, ushort beside) => HearthIds.IsBench(id) ? HearthIds.IsMass(beside) : !HearthIds.IsPipe(id) && HearthIds.IsMass(beside) && !HearthIds.IsBench(beside);

    /// <summary>Ein Teil für sich, ohne Nachbarn.</summary>
    public static ModelBox[] TileStove(ushort id) => StoveShape(id, StoveJoins.None);

    private static ModelBox[] StoveShape(ushort id, StoveJoins joins)
    {
        var l = new List<ModelBox>();
        int tile = HearthPack.TileOf(HearthIds.ColorOf(id));
        switch (HearthIds.PartOf(id))
        {
            case StovePart.Firebox: StoveMass(l, tile, joins, door: true, HearthIds.IsLit(id)); break;
            case StovePart.Top: StoveMass(l, tile, joins, door: false, false); break;
            case StovePart.Bench: StoveBench(l, tile, joins); break;
            case StovePart.Pipe: StovePipe(l, joins); break;
            default: StoveElbow(l, joins); break;
        }
        return KTurn(HearthIds.FacingOf(id), l);
    }

    // ---------------- Mauerwerk ----------------

    /// <summary>So weit liegt der Mörtel hinter der Blockkante, so weit die Platte der Kachel, so weit ihr Spiegel.</summary>
    private const float StoveWall = 0.95f, StoveTile = 0.5f, StoveMirror = 0.22f;

    private static int BenchOak => Fu(Furniture.TileOak);

    private static int StoveMortar => BlockRegistry.TileOvStone;

    /// <summary>Ein Quader vor einer der vier Seiten: <paramref name="u"/> nach rechts, wenn man davorsteht, <paramref name="d"/> der Abstand von der Blockkante nach innen.</summary>
    private static void OnSide(List<ModelBox> l, StoveJoins side, float u0, float y0, float u1, float y1, float d0, float d1, int tile, int end = -1) => l.Add(side switch
    {
        StoveJoins.Front => new(u0, y0, 16 - d1, u1, y1, 16 - d0, tile, end),
        StoveJoins.Back => new(16 - u1, y0, d0, 16 - u0, y1, d1, tile, end),
        StoveJoins.Right => new(16 - d1, y0, 16 - u1, 16 - d0, y1, 16 - u0, tile, end),
        _ => new(d0, y0, u0, d1, y1, u1, tile, end),
    });

    private static readonly (StoveJoins Side, StoveJoins Left, StoveJoins Right)[] StoveSides =
        [(StoveJoins.Front, StoveJoins.Left, StoveJoins.Right), (StoveJoins.Back, StoveJoins.Right, StoveJoins.Left), (StoveJoins.Right, StoveJoins.Front, StoveJoins.Back), (StoveJoins.Left, StoveJoins.Back, StoveJoins.Front)];

    /// <summary>Eine Ofenkachel: Platte, Rahmen und ein vertiefter Spiegel mit einem Buckel darin.</summary>
    private static void StovePlate(List<ModelBox> l, StoveJoins side, float u0, float y0, float u1, float y1, int tile)
    {
        float w = u1 - u0, h = y1 - y0, rim = System.Math.Min(w, h) > 4 ? 0.85f : 0.5f;
        OnSide(l, side, u0, y0, u1, y1, StoveTile, StoveWall + 0.3f, tile);
        // der Rahmen steht vor, dazwischen liegt der Spiegel
        OnSide(l, side, u0 + 0.12f, y0 + 0.12f, u1 - 0.12f, y0 + rim, StoveMirror, StoveTile, tile);
        OnSide(l, side, u0 + 0.12f, y1 - rim, u1 - 0.12f, y1 - 0.12f, StoveMirror, StoveTile, tile);
        OnSide(l, side, u0 + 0.12f, y0 + rim, u0 + rim, y1 - rim, StoveMirror, StoveTile, tile);
        OnSide(l, side, u1 - rim, y0 + rim, u1 - 0.12f, y1 - rim, StoveMirror, StoveTile, tile);
        if (w < 4 || h < 4) return;
        float cx = (u0 + u1) / 2, cy = (y0 + y1) / 2, big = System.Math.Min(w, h) / 2 - 1.9f;
        OnSide(l, side, cx - big, cy - big, cx + big, cy + big, StoveMirror + 0.1f, StoveTile, tile);
        OnSide(l, side, cx - big * 0.5f, cy - big * 0.5f, cx + big * 0.5f, cy + big * 0.5f, 0.1f, StoveMirror + 0.1f, tile);
    }

    private static void StoveMass(List<ModelBox> l, int tile, StoveJoins joins, bool door, bool lit)
    {
        bool cap = (joins & StoveJoins.Up) == 0, foot = (joins & StoveJoins.Down) == 0;
        float X(StoveJoins side, float at, float free) => (joins & side) != 0 ? at : free;
        float x0 = X(StoveJoins.Left, 0, StoveWall), x1 = X(StoveJoins.Right, 16, 16 - StoveWall), z0 = X(StoveJoins.Back, 0, StoveWall), z1 = X(StoveJoins.Front, 16, 16 - StoveWall);
        float top = cap ? 15.2f : 16, low = foot ? 1.5f : 0;
        if (!door || (joins & StoveJoins.Front) != 0) l.Add(new(x0, 0, z0, x1, top, z1, StoveMortar));
        else
        {
            // Mauerwerk um den Feuerraum
            l.Add(new(x0, 0, z0, x1, top, 9, StoveMortar));
            l.Add(new(x0, 0, 9, 4.2f, top, z1, StoveMortar));
            l.Add(new(11.8f, 0, 9, x1, top, z1, StoveMortar));
            l.Add(new(4.2f, 0, 9, 11.8f, 3.4f, z1, StoveMortar));
            l.Add(new(4.2f, 10.4f, 9, 11.8f, top, z1, StoveMortar));
            l.Add(new(4.2f, 3.4f, 9, 11.8f, 10.4f, 9.15f, lit ? OvGlow : OvSoot));
            l.Add(new(4.2f, 3.4f, 9.15f, 11.8f, 3.9f, 15, lit ? OvCoal : OvSoot));
            if (lit)
            {
                l.Add(new(5, 3.9f, 10.4f, 10.8f, 5.1f, 11.8f, BlockRegistry.TileCharred, OvGlow, RotY: 9, Ox: 8, Oy: 4, Oz: 11));
                l.Add(new(5.4f, 3.9f, 12.2f, 10.4f, 5, 13.3f, BlockRegistry.TileCharred, OvGlow, RotY: -7, Ox: 8, Oy: 4, Oz: 12.6f));
                l.Add(new(5.6f, 3.92f, 11.7f, 10, 4.5f, 12.4f, OvGlow));
            }
        }
        foreach (var (side, left, right) in StoveSides)
        {
            if ((joins & side) != 0) continue;
            bool cornerL = (joins & left) == 0, cornerR = (joins & right) == 0;
            float u0 = cornerL ? 1.5f : 0.2f, u1 = cornerR ? 14.5f : 15.8f;
            float y0 = low + 0.2f, y1 = cap ? 13.9f : 15.8f;
            if (side == StoveJoins.Front && door) StoveDoorSide(l, tile, u0, u1, y0, y1, lit);
            else
            {
                float mid = (u0 + u1) / 2, half = (y0 + y1) / 2;
                StovePlate(l, side, u0, y0, mid - 0.2f, half - 0.2f, tile);
                StovePlate(l, side, mid + 0.2f, y0, u1, half - 0.2f, tile);
                StovePlate(l, side, u0, half + 0.2f, mid - 0.2f, y1, tile);
                StovePlate(l, side, mid + 0.2f, half + 0.2f, u1, y1, tile);
            }
            // Sockel und Gesims, in zwei Stufen; an der freien Ecke laufen sie herum
            float a = cornerL ? 0.02f : 0, b = cornerR ? 15.98f : 16;
            if (foot)
            {
                OnSide(l, side, a, 0, b, 1, 0.02f, 1.2f, StRubble);
                OnSide(l, side, a + (cornerL ? 0.3f : 0), 1, b - (cornerR ? 0.3f : 0), 1.5f, 0.32f, 1.2f, StRubble);
            }
            if (cap)
            {
                OnSide(l, side, a + (cornerL ? 0.4f : 0), 14.1f, b - (cornerR ? 0.4f : 0), 14.6f, 0.42f, 1.2f, tile);
                OnSide(l, side, a + (cornerL ? 0.2f : 0), 14.6f, b - (cornerR ? 0.2f : 0), 15.2f, 0.22f, 1.2f, tile);
            }
        }
        // Leisten an den freien Ecken
        foreach (var (a, b, x, z) in new[] { (StoveJoins.Left, StoveJoins.Front, 0.3f, 14.5f), (StoveJoins.Right, StoveJoins.Front, 14.5f, 14.5f), (StoveJoins.Left, StoveJoins.Back, 0.3f, 0.3f), (StoveJoins.Right, StoveJoins.Back, 14.5f, 0.3f) })
        {
            if ((joins & (a | b)) != 0) continue;
            l.Add(new(x, low, z, x + 1.2f, cap ? 14.1f : 16, z + 1.2f, tile));
        }
        if (!cap) return;
        l.Add(new(X(StoveJoins.Left, 0, 0.04f), 15.2f, X(StoveJoins.Back, 0, 0.04f), X(StoveJoins.Right, 16, 15.96f), 15.96f, X(StoveJoins.Front, 16, 15.96f), tile));
    }

    /// <summary>Die Vorderseite des Feuerraums: eiserne Tür mit Scheiben aus Glimmer, darunter der Aschekasten, ringsum schmale Kacheln.</summary>
    private static void StoveDoorSide(List<ModelBox> l, int tile, float u0, float u1, float y0, float y1, bool lit)
    {
        const StoveJoins F = StoveJoins.Front;
        float half = (y0 + y1) / 2;
        StovePlate(l, F, u0, y0, 3.5f, half - 0.2f, tile);
        StovePlate(l, F, u0, half + 0.2f, 3.5f, y1, tile);
        StovePlate(l, F, 12.5f, y0, u1, half - 0.2f, tile);
        StovePlate(l, F, 12.5f, half + 0.2f, u1, y1, tile);
        StovePlate(l, F, 3.9f, 11.4f, 7.8f, y1, tile);
        StovePlate(l, F, 8.2f, 11.4f, 12.1f, y1, tile);
        // Zarge
        OnSide(l, F, 3.7f, 3, 4.5f, 11.1f, 0.35f, 1.4f, StIron);
        OnSide(l, F, 11.5f, 3, 12.3f, 11.1f, 0.35f, 1.4f, StIron);
        OnSide(l, F, 4.5f, 10.2f, 11.5f, 11.1f, 0.35f, 1.4f, StIron);
        OnSide(l, F, 4.5f, 3, 11.5f, 3.7f, 0.35f, 1.4f, StIron);
        // Türblatt: Rahmen und Sprossen, dahinter sieht man das Feuer
        OnSide(l, F, 4.6f, 3.8f, 5.5f, 10.1f, 0.55f, 1.15f, StCast);
        OnSide(l, F, 10.5f, 3.8f, 11.4f, 10.1f, 0.55f, 1.15f, StCast);
        OnSide(l, F, 5.5f, 9.2f, 10.5f, 10.1f, 0.55f, 1.15f, StCast);
        OnSide(l, F, 5.5f, 3.8f, 10.5f, 5.6f, 0.55f, 1.15f, StCast);
        OnSide(l, F, 7.75f, 5.6f, 8.25f, 9.2f, 0.65f, 1.1f, StCast);
        OnSide(l, F, 5.5f, 7.2f, 10.5f, 7.65f, 0.68f, 1.08f, StCast);
        if (lit) OnSide(l, F, 5.5f, 5.6f, 10.5f, 7.2f, 1.5f, 1.7f, OvGlow);
        foreach (float u in (float[])[6, 7.2f, 8.4f, 9.6f]) OnSide(l, F, u, 4.3f, u + 0.5f, 5, 0.45f, 0.55f, lit ? OvGlow : OvSoot); // Luftschlitze
        foreach (float y in (float[])[4.6f, 8.6f])
        {
            OnSide(l, F, 3.9f, y, 6.4f, y + 0.5f, 0.25f, 0.55f, StIron); // Bänder
            OnSide(l, F, 3.95f, y - 0.25f, 4.4f, y + 0.75f, 0.1f, 0.35f, StBrass);
        }
        OnSide(l, F, 10.7f, 6.5f, 11.3f, 7.1f, 0.1f, 0.55f, StBrass); // Griff
        OnSide(l, F, 10.3f, 6.6f, 11.7f, 7, 0, 0.14f, StBrass);
        // Aschekasten
        OnSide(l, F, 5, 1.75f, 11, 2.85f, 0.4f, 1.2f, StCast);
        OnSide(l, F, 7.4f, 2.1f, 8.6f, 2.5f, 0.1f, 0.4f, StBrass);
    }

    // ---------------- Ofenbank ----------------

    private static void StoveBench(List<ModelBox> l, int tile, StoveJoins joins)
    {
        float X(StoveJoins side, float at, float free) => (joins & side) != 0 ? at : free;
        float x0 = X(StoveJoins.Left, 0, 1.3f), x1 = X(StoveJoins.Right, 16, 14.7f), z0 = X(StoveJoins.Back, 0, 0.9f), z1 = X(StoveJoins.Front, 16, 14.1f);
        bool niche = (joins & StoveJoins.Front) == 0;
        if (!niche) l.Add(new(x0, 0, z0, x1, 6.5f, z1, tile)); // an der Ecke steht ein Pfeiler aus Kacheln
        else
        {
            l.Add(new(x0, 0, z0, x1, 6.5f, 6, StoveMortar));
            l.Add(new(x0, 0, 6, 3.9f, 6.5f, z1, StoveMortar));
            l.Add(new(12.1f, 0, 6, x1, 6.5f, z1, StoveMortar));
            l.Add(new(3.9f, 0, 6, 12.1f, 1.2f, z1, StoveMortar));
            l.Add(new(3.9f, 5.6f, 6, 12.1f, 6.5f, z1, StoveMortar));
            l.Add(new(3.9f, 1.2f, 6, 12.1f, 5.6f, 6.1f, OvSoot));
            // Feuerholz in der Nische
            float[] across = [4.1f, 6.1f, 8.05f, 10, 5.1f, 7.1f, 9.1f];
            for (int i = 0; i < across.Length; i++)
            {
                float y = i < 4 ? 1.2f : 3, x = across[i], deep = 13.4f - i * 5 % 3 * 0.35f, thick = 1.75f - i % 3 * 0.1f;
                l.Add(new(x, y, 6.2f, x + thick, y + thick, deep, BlockRegistry.TileLogSide, BlockRegistry.TileFirewoodTop, Grain: 1, Du: i * 3 / 32f));
            }
            // Bogen aus schmalen Kacheln um die Nische
            OnSide(l, StoveJoins.Front, 3.3f, 1, 4.1f, 5.9f, 1.3f, 2.2f, tile);
            OnSide(l, StoveJoins.Front, 11.9f, 1, 12.7f, 5.9f, 1.3f, 2.2f, tile);
            OnSide(l, StoveJoins.Front, 4.1f, 5.2f, 11.9f, 5.9f, 1.3f, 2.2f, tile);
            OnSide(l, StoveJoins.Front, 4.1f, 4.5f, 4.9f, 5.2f, 1.35f, 2.2f, tile);
            OnSide(l, StoveJoins.Front, 11.1f, 4.5f, 11.9f, 5.2f, 1.35f, 2.2f, tile);
        }
        // Kacheln an den freien Seiten: an der Stirn zwei, vorn je eine neben der Nische
        foreach (var (side, left, right) in StoveSides)
        {
            if ((joins & side) != 0) continue;
            float depth = side == StoveJoins.Front ? 1.9f : side is StoveJoins.Back ? 0.9f : 1.3f, a = (joins & left) != 0 ? 0 : 0.5f, b = (joins & right) != 0 ? 16 : 15.5f;
            OnSide(l, side, a, 0, b, 1, depth - 0.75f, depth + 0.3f, StRubble);
            if (side == StoveJoins.Front)
            {
                Small(side, (joins & left) != 0 ? 0.15f : 1.45f, 3.1f, depth);
                Small(side, 12.9f, (joins & right) != 0 ? 15.85f : 14.55f, depth);
            }
            else
            {
                float u0 = (joins & left) != 0 ? 0.15f : 2, u1 = (joins & right) != 0 ? 15.85f : 14, mid = (u0 + u1) / 2;
                Small(side, u0, mid - 0.15f, depth);
                Small(side, mid + 0.15f, u1, depth);
            }
        }
        // Sitz: vier Bretter aus Eiche auf zwei Querhölzern, vorn eine gerundete Kante
        float s0 = X(StoveJoins.Left, 0, 0.2f), s1 = X(StoveJoins.Right, 16, 15.8f), from = X(StoveJoins.Back, 0, 0.1f), to = X(StoveJoins.Front, 16, 15.5f);
        l.Add(new(s0 + 1.6f, 6.5f, from + 0.4f, s0 + 3, 7, to - 0.9f, BenchOak));
        l.Add(new(s1 - 3, 6.5f, from + 0.4f, s1 - 1.6f, 7, to - 0.9f, BenchOak));
        float step = (to - from) / 4;
        for (int i = 0; i < 4; i++)
        {
            float z = from + i * step;
            l.Add(new(s0, 7, z + (i == 0 ? 0 : 0.1f), s1, 8, z + step - (i == 3 ? 0.35f : 0.1f), BenchOak, Grain: 0, Dv: i * 0.23f, Du: i * 0.31f));
        }
        if (niche) l.Add(new(s0, 7.15f, to - 0.35f, s1, 7.85f, to, BenchOak, Grain: 0, Dv: 0.7f));

        void Small(StoveJoins side, float u0, float u1, float depth)
        {
            OnSide(l, side, u0, 1.15f, u1, 6.35f, depth - 0.4f, depth + 0.2f, tile);
            OnSide(l, side, u0 + 0.35f, 1.5f, u1 - 0.35f, 6, depth - 0.65f, depth - 0.4f, tile);
            if (u1 - u0 > 3) OnSide(l, side, u0 + 1.2f, 2.4f, u1 - 1.2f, 5.1f, depth - 0.85f, depth - 0.65f, tile);
        }
    }

    // ---------------- Rohr ----------------

    /// <summary>Rundes Rohr aus drei Lagen; die Nähte liegen dicht beieinander und lesen sich als Rundung.</summary>
    private static void StoveTube(List<ModelBox> l, float y0, float y1, float r, int tile, bool flat = false)
    {
        foreach (var (a, b) in new[] { (1f, 0.42f), (0.78f, 0.78f), (0.42f, 1f) })
            l.Add(flat ? new(8 - r * a, 8 - r * b, y0, 8 + r * a, 8 + r * b, y1, tile) : new(8 - r * a, y0, 8 - r * b, 8 + r * a, y1, 8 + r * b, tile));
    }

    private static int PipeTile => LeisureTiles.Tile(LeisureTiles.Iron);

    private static void StovePipe(List<ModelBox> l, StoveJoins joins)
    {
        StoveTube(l, (joins & StoveJoins.Down) == 0 ? 0.35f : 0, 16, 2.9f, PipeTile); // mit Rosette beginnt es erst darin
        StoveTube(l, 7.4f, 9, 3.2f, StCast);
        if ((joins & StoveJoins.Down) == 0)
        {
            StoveTube(l, 0, 0.6f, 4.6f, StCast); // Rosette auf dem Ofen oder unter der Decke
            StoveTube(l, 0.6f, 1.2f, 3.6f, StIron);
        }
        if ((joins & StoveJoins.Up) == 0) StoveTube(l, 14.9f, 16, 3.3f, StIron);
        // Drosselklappe: ein Griff an der Seite
        l.Add(new(10.6f, 4.2f, 7.7f, 12, 4.8f, 8.3f, StIron));
        l.Add(new(12, 3.5f, 7.6f, 12.5f, 5.5f, 8.4f, StBrass));
    }

    /// <summary>Knie: von unten herauf und nach hinten in die Wand, dort eine Rosette.</summary>
    private static void StoveElbow(List<ModelBox> l, StoveJoins joins)
    {
        StoveTube(l, (joins & StoveJoins.Down) == 0 ? 0.35f : 0, 7.2f, 2.9f, PipeTile);
        StoveTube(l, 0.35f, 6.4f, 2.9f, PipeTile, flat: true);
        // die Biegung: drei Schüsse, jeder etwas schräger
        foreach (var (angle, tile) in new[] { (22f, PipeTile), (45f, StCast), (68f, PipeTile) })
            l.Add(new(5.15f, 6.4f, 5.5f, 10.85f, 9.9f, 10.7f, tile, RotX: -angle, Ox: 8, Oy: 7.4f, Oz: 7.6f));
        StoveTube(l, 0, 0.7f, 4.6f, StCast, flat: true);
        StoveTube(l, 0.7f, 1.4f, 3.6f, StIron, flat: true);
        StoveTube(l, 2, 3, 3.2f, StIron);
        if ((joins & StoveJoins.Down) == 0) StoveTube(l, 0, 0.6f, 4.4f, StCast);
    }

    // ---------------- Feuer ----------------

    /// <summary>Flamme hinter der Tür; der Rauch kommt oben heraus, wenn kein Zug darübersteht.</summary>
    public static IReadOnlyList<FireSpot> StoveFire(ushort id)
    {
        var (x, z) = Anvils.Turn(HearthIds.FacingOf(id), 8, 12);
        return [new FireSpot(FireLook.Flame, x, 4.4f, z, 5, 4, false), new FireSpot(FireLook.Smoke, 8, 15.8f, 8, 2.4f, 0, true)];
    }

    // ---------------- Gegenstände ----------------

    /// <summary>Form eines Gegenstands des Pakets; null für alles, was aussieht wie sein Block.</summary>
    public static IReadOnlyList<ModelBox>? HearthForm(ushort id)
    {
        if (HearthIds.IsStove(id)) return TileStove(id);
        if (HearthIds.IsStone(id)) return StonePile(HearthIds.StoneColor(id));
        if (HearthIds.IsStaves(id)) return StaveBundle(id - HearthIds.Staves);
        if (id == HearthIds.RawTile) return LooseTile(BlockRegistry.TileClay);
        return HearthIds.IsTile(id) ? LooseTile(HearthPack.TileOf(id - HearthIds.Tile)) : null;
    }

    /// <summary>Eine Ofenkachel für sich, wie am Ofen, mit dem Steg hinten, an dem sie im Mörtel hält.</summary>
    private static IReadOnlyList<ModelBox> LooseTile(int tile)
    {
        var l = new List<ModelBox>();
        l.Add(new(2, 2, 7.4f, 14, 14, 8.4f, tile));
        foreach (var (x0, y0, x1, y1) in new[] { (2.2f, 2.2f, 13.8f, 3.7f), (2.2f, 12.3f, 13.8f, 13.8f), (2.2f, 3.7f, 3.7f, 12.3f), (12.3f, 3.7f, 13.8f, 12.3f) }) l.Add(new(x0, y0, 8.4f, x1, y1, 9.1f, tile));
        l.Add(new(5, 5, 8.4f, 11, 11, 8.9f, tile));
        l.Add(new(6.5f, 6.5f, 8.9f, 9.5f, 9.5f, 9.4f, tile));
        foreach (var (x0, y0, x1, y1) in new[] { (4f, 4f, 12f, 5f), (4f, 11f, 12f, 12f), (4f, 5f, 5f, 11f), (11f, 5f, 12f, 11f) }) l.Add(new(x0, y0, 5.6f, x1, y1, 7.4f, BlockRegistry.TileFiredClay));
        return l;
    }

    /// <summary>Legt das Muster auf die sechs Seiten eines Parkettblocks in der Hand: von großen Bildern das Feld links oben.</summary>
    private static void ParquetCovers(MeshData m, ushort id)
    {
        int code = ChunkMesher.ParquetCode(Parquet.FirstTile(HearthIds.PatternOf(id)), HearthIds.WoodOf(id), 0);
        for (int i = 0; i < m.VertexCount; i++) m.Covers.Add(code);
    }

    /// <summary>Ein Bündel Stäbe, mit Schnur gebunden.</summary>
    private static IReadOnlyList<ModelBox> StaveBundle(int wood)
    {
        var l = new List<ModelBox>();
        int side = WoodVariants.Tile(Shelves.Tile(Shelves.TileDark), wood);
        for (int row = 0; row < 2; row++)
        for (int i = 0; i < 4; i++)
        {
            float x = 3.2f + i * 2.45f, shift = ((i * 7 + row * 5) % 4 - 1.5f) * 0.3f;
            l.Add(new(x, 6.6f + row * 1.35f, 1.6f + shift, x + 2.3f, 7.8f + row * 1.35f, 14.4f + shift, side, Grain: 1, Du: i * 0.17f + row * 0.4f, Dv: i * 0.29f));
        }
        foreach (float z in (float[])[4.4f, 10.8f])
        {
            l.Add(new(3, 6.4f, z, 13, 6.6f, z + 0.7f, BlockRegistry.TileCordage));
            l.Add(new(3, 9.15f, z, 13, 9.4f, z + 0.7f, BlockRegistry.TileCordage));
            l.Add(new(2.9f, 6.5f, z, 3.15f, 9.3f, z + 0.7f, BlockRegistry.TileCordage));
            l.Add(new(12.85f, 6.5f, z, 13.1f, 9.3f, z + 0.7f, BlockRegistry.TileCordage));
        }
        return l;
    }

    /// <summary>Ein Häufchen Mosaiksteine auf einem Stück Leinen.</summary>
    private static IReadOnlyList<ModelBox> StonePile(int color)
    {
        var l = new List<ModelBox>();
        int tile = StoneTile(color);
        l.Add(new(2.6f, 5, 2.6f, 13.4f, 5.25f, 13.4f, BlockRegistry.TileClothLinen));
        (float X, float Y, float Z, float Turn)[] at =
        [
            (4, 5.25f, 4.4f, 8), (6.9f, 5.25f, 3.9f, -12), (9.7f, 5.25f, 4.6f, 21), (3.8f, 5.25f, 7.4f, -19), (6.6f, 5.25f, 7, 4), (9.6f, 5.25f, 7.5f, -7), (4.6f, 5.25f, 10, 15), (7.5f, 5.25f, 10.1f, -24), (10.2f, 5.25f, 10, 9),
            (5.4f, 6.85f, 5.8f, 30), (8.2f, 6.85f, 5.5f, -9), (5.7f, 6.85f, 8.5f, -3), (8.5f, 6.85f, 8.4f, 17), (7, 8.45f, 7, 38),
        ];
        foreach (var (x, y, z, turn) in at) l.Add(new(x, y, z, x + 2.1f, y + 1.55f, z + 2.1f, tile, RotY: turn, Ox: x + 1, Oy: y, Oz: z + 1));
        return l;
    }

    /// <summary>Woraus die Steine gemacht sind: Keramik und Glasur vom Ofen, Glas aus der Glasbläserei, Gestein poliert.</summary>
    private static int StoneTile(int color) => color < Mosaics.FirstGlass ? HearthPack.TileOf(color - 1)
        : color < Mosaics.FirstRock ? GlassworksTiles.RimOf(1 + color - Mosaics.FirstGlass) : HearthPack.RockTile(color - Mosaics.FirstRock);
}
