using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using S = Selfcraft.Core.Content.LeisureShapes;
using T = Selfcraft.Core.Content.LeisureTiles;

namespace Selfcraft.Core.Meshing;

/// <summary>Modelle des Pakets Leisure: Springbrunnen und Garten. Bei Blickrichtung 0 gebaut: vorn ist +Z, die Wand steht bei −Z; dann gedreht. Maße in Pixeln.</summary>
public static partial class Models
{
    private static int Ls(int k) => T.Tile(k);

    /// <summary>Roher und polierter Stein oder Metall; Metall sieht überall gleich aus.</summary>
    private static (int Raw, int Fine) LsStuff(int stuff)
    {
        if (stuff >= LeisureIds.StoneStuffs) return (Ls(T.Copper + stuff - LeisureIds.StoneStuffs), Ls(T.Copper + stuff - LeisureIds.StoneStuffs));
        int kind = LeisureIds.RockKinds[stuff];
        return (BlockRegistry.Get(StoneWalls.Kinds[kind]).TileSide, BlockRegistry.Get(Masonry.Polished(kind)).TileSide);
    }

    private static ModelBox LsBox(float x0, float y0, float z0, float x1, float y1, float z1, int tile, int hide = 0) =>
        new(x0, y0, z0, x1, y1, z1, tile, Hide: hide, Du: x0 * 0.031f + z0 * 0.017f, Dv: y0 * 0.027f);

    /// <summary>Ein Kasten um seine Mitte gedreht.</summary>
    private static ModelBox LsTurned(float cx, float cy, float cz, float hx, float hy, float hz, int tile, float rx = 0, float ry = 0, float rz = 0, int top = -1) =>
        new(cx - hx, cy - hy, cz - hz, cx + hx, cy + hy, cz + hz, tile, RotX: rx, RotY: ry, RotZ: rz, Ox: cx, Oy: cy, Oz: cz, TopTile: top, Du: cx * 0.03f, Dv: cy * 0.03f);

    /// <summary>Liegender Ring aus <paramref name="n"/> Stücken um die Blockmitte.</summary>
    private static void LsRing(List<ModelBox> l, float r, float thick, float y0, float y1, int n, int tile, float cx = 8, float cz = 8)
    {
        float half = r * MathF.Tan(MathF.PI / n) + 0.04f;
        for (int i = 0; i < n; i++)
            l.Add(new(cx - half, y0, cz + r - thick, cx + half, y1 + (i % 2) * 0.03f, cz + r, tile, RotY: i * 360f / n, Ox: cx, Oy: y0, Oz: cz, Du: i * 0.13f));
    }

    /// <summary>Runder Stein mit Achse in der Blockmitte.</summary>
    private static void LsDisc(List<ModelBox> l, float y0, float y1, float r, int tile, int top = -1) => SteamRound(l, 1, y0, y1, 8, 8, r, tile, top: top);

    /// <summary>Kugel aus Scheiben; die Lagen liegen dicht genug, dass der Umriss rund wirkt.</summary>
    private static void LsBall(List<ModelBox> l, float cx, float cy, float cz, float r, int tile, int layers = 7)
    {
        for (int i = 0; i < layers; i++)
        {
            float a = (i + 0.5f) / layers * 2 - 1, y0 = cy + r * (i / (float)layers * 2 - 1), y1 = cy + r * ((i + 1) / (float)layers * 2 - 1);
            float wide = r * MathF.Sqrt(1 - a * a);
            if (r < 3) SteamRound(l, 1, y0, y1, cx, cz, wide, tile);
            else
                for (int k = 0; k < 8; k++) // sechzehn Ecken
                    l.Add(new(cx - wide, y0, cz - wide * 0.199f, cx + wide, y1, cz + wide * 0.199f, tile, RotY: k * 22.5f, Ox: cx, Oy: y0, Oz: cz, Du: k * 0.17f));
        }
    }

    /// <summary>Wie weit die Lage einer solchen Kugel in der Höhe <paramref name="dy"/> über ihrer Mitte nach vorn reicht.</summary>
    private static float LsBallFront(float r, float dy, int layers)
    {
        float a = (System.Math.Clamp((int)((dy / r + 1) / 2 * layers), 0, layers - 1) + 0.5f) / layers * 2 - 1;
        return r * MathF.Sqrt(1 - a * a);
    }

    // ---------------- Übersicht ----------------

    /// <summary>Feste Form eines Blocks; null, wenn sie von den Nachbarn abhängt (<see cref="LeisureForm"/>).</summary>
    internal static IReadOnlyList<ModelBox>? LeisureBlock(ushort id)
    {
        if (!LeisureIds.Is(id) || LeisureIds.Joins(id)) return null;
        var l = new List<ModelBox>();
        if (LeisureIds.IsBall(id)) LsBall(l, 8, BallRadius(id - LeisureIds.Ball), 8, BallRadius(id - LeisureIds.Ball), Ls(T.Snow));
        else if (LeisureIds.IsSnowman(id)) return SeparateThin(WreckQuarter([.. SnowmanStandIn(LeisureIds.IsSnowmanTop(id))], LeisureIds.Facing(id)));
        else if (LeisureIds.IsIce(id)) IceFigure(l, LeisureIds.IceOf(id), LeisureIds.IceStage(id));
        else if (LeisureIds.IsFirework(id)) FireworkShape(l, id);
        else if (LeisureIds.IsSundial(id)) SundialShape(l, id - LeisureIds.Sundial);
        else if (LeisureIds.IsChime(id)) ChimeShape(l, (ChimeKind)(id - LeisureIds.Chime), false);
        else if (LeisureIds.IsBirdbath(id)) BirdbathShape(l, (id - LeisureIds.Birdbath) / 3, LeisureIds.BathState(id) == 2);
        else return null;
        return SeparateThin(WreckQuarter(l, LeisureIds.Facing(id)));
    }

    /// <summary>Form nach den Nachbarn (<see cref="S.Mask"/>).</summary>
    internal static IReadOnlyList<ModelBox> LeisureForm(ushort id, int mask)
    {
        var l = new List<ModelBox>();
        if (LeisureIds.IsTank(id)) TankShape(l, id - LeisureIds.Tank, mask);
        else if (LeisureIds.IsCord(id)) CordShape(l, mask, id == LeisureIds.CordLit);
        else if (LeisureIds.IsSpout(id))
        {
            FountainSpout(l, id);
            if ((mask & S.Up) != 0) l.Add(LsBox(0, 0, 0, 16, 16, 0.7f, LsStuff(LeisureIds.StuffOf(id)).Fine));
            return SeparateThin(WreckQuarter(l, LeisureIds.Facing(id)));
        }
        else
        {
            var state = LeisureIds.StateOf(id);
            if ((mask & S.InPool) != 0) PoolShape(l, LeisureIds.IsBasin(id) ? LeisureIds.StuffOf(id) : mask >> S.StuffShift, mask, state == FountainState.Frozen);
            if (LeisureIds.IsBowl(id)) FountainBowl(l, id, mask);
            else if (LeisureIds.IsColumn(id)) FountainColumn(l, LeisureIds.StuffOf(id), mask, state == FountainState.Frozen);
            else if (LeisureIds.IsNozzle(id)) FountainNozzle(l, LeisureIds.StuffOf(id), LeisureIds.JetOf(id), state == FountainState.Frozen);
        }
        return SeparateThin(l);
    }

    /// <summary>Form in Hand, Fach und am Boden; null nimmt die des Blocks.</summary>
    internal static IReadOnlyList<ModelBox>? LeisureItem(ushort id)
    {
        var l = new List<ModelBox>();
        if (LeisureIds.IsBasin(id)) PoolShape(l, LeisureIds.StuffOf(id), 0, false);
        else if (LeisureIds.IsColumn(id)) FountainColumn(l, LeisureIds.StuffOf(id), 0, false);
        else if (LeisureIds.IsBowl(id)) FountainBowl(l, id, 0);
        else if (LeisureIds.IsNozzle(id)) FountainNozzle(l, LeisureIds.StuffOf(id), LeisureIds.JetOf(id), false);
        else if (LeisureIds.IsSpout(id)) return LeisureForm(id, 0);
        else if (LeisureIds.IsTank(id)) TankShape(l, id - LeisureIds.Tank, 0);
        else if (LeisureIds.IsCord(id)) CordCoil(l);
        else if (LeisureIds.IsChime(id)) ChimeShape(l, (ChimeKind)(id - LeisureIds.Chime), true);
        else if (LeisureIds.IsSnowman(id)) Place(l, SnowmanShape(SnowmanLook.Plain), 4, 0, 4, 0.5f);
        else if (LeisureIds.IsWheel(id)) { WheelBoard(l); l.AddRange(FireWheel()); }
        else return LeisureBlock(id);
        return SeparateThin(l);
    }

    // ---------------- Springbrunnen ----------------

    /// <summary>Becken: Sockel, Mosaikboden und ein profilierter Rand, wo es nicht weitergeht.</summary>
    private static void PoolShape(List<ModelBox> l, int stuff, int mask, bool frozen)
    {
        var (raw, fine) = LsStuff(stuff);
        const float wall = 2.6f, top = S.BasinRim;
        bool e = (mask & S.East) != 0, w = (mask & S.West) != 0, s = (mask & S.South) != 0, n = (mask & S.North) != 0;
        // geschlossene Seiten nach außen zählen nicht, wenn dort dasselbe Becken weitergeht
        l.Add(LsBox(0, 0, 0, 16, 1.4f, 16, raw, (e ? 32 : 0) | (w ? 16 : 0) | (s ? 8 : 0) | (n ? 4 : 0)));
        l.Add(LsBox(e || w || s || n ? 0 : 0.1f, 1.4f, 0, 16, 1.6f, 16, Ls(T.Mosaic), 0b111110));
        void Side(bool open, int turns)
        {
            if (open) return;
            var part = new List<ModelBox>
            {
                LsBox(0, 1.4f, 0.5f, 16, top - 1.7f, wall - 0.3f, raw),           // Wand
                LsBox(0, 0, -0.05f, 16, 1.9f, 0.55f, fine),                        // Fußleiste
                LsBox(0, 4, 0.2f, 16, 4.7f, 0.55f, fine),                          // Zierleiste
                LsBox(0, top - 1.7f, 0, 16, top, wall, fine),                      // Deckplatte
                LsBox(0, top - 2.3f, 0.25f, 16, top - 1.7f, wall - 0.1f, fine),    // Kehle darunter
            };
            for (int i = 0; i < 4; i++) part.Add(LsBox(1.3f + i * 4, 2.2f, 0.3f, 2.7f + i * 4, 3.7f, 0.56f, fine)); // kleine Spiegel
            l.AddRange(WreckQuarter(part, turns));
        }
        Side(n, 0);
        Side(e, 1);
        Side(s, 2);
        Side(w, 3);
        for (int c = 0; c < 4; c++)
        {
            var (x, z, sides) = S.Corners[c];
            float x0 = x > 0 ? 16 - wall : 0, z0 = z > 0 ? 16 - wall : 0;
            if ((mask & S.Notch << c) != 0) // einspringende Ecke: ein Pfosten schließt den Rand
            {
                l.Add(LsBox(x0, 1.4f, z0, x0 + wall, top - 1.7f, z0 + wall, raw));
                l.Add(LsBox(x0 - 0.05f, top - 1.7f, z0 - 0.05f, x0 + wall + 0.05f, top + 0.03f, z0 + wall + 0.05f, fine));
            }
            else if ((mask & sides) == 0) // ausspringende Ecke: ein Pfeiler mit Kugel
            {
                float cx = x > 0 ? 14.5f : 1.5f, cz = z > 0 ? 14.5f : 1.5f;
                l.Add(LsBox(cx - 1.7f, 0, cz - 1.7f, cx + 1.7f, top - 0.6f, cz + 1.7f, raw));
                l.Add(LsBox(cx - 1.95f, top - 0.6f, cz - 1.95f, cx + 1.95f, top + 0.35f, cz + 1.95f, fine));
                LsBall(l, cx, top + 1.5f, cz, 1.3f, fine, 5);
            }
        }
        if (frozen) l.Add(LsBox(w ? 0 : 1, 1.6f, n ? 0 : 1, e ? 16 : 15, S.BasinWater + 0.1f, s ? 16 : 15, Ls(T.Ice), 0b111110)); // der Rand deckt seine Kante
    }

    /// <summary>Säule: Sockel, geriefter Schaft, Kopf; übereinander wächst sie zu einer.</summary>
    private static void FountainColumn(List<ModelBox> l, int stuff, int mask, bool frozen)
    {
        var (raw, fine) = LsStuff(stuff);
        bool up = (mask & S.Up) != 0, down = (mask & S.Down) != 0;
        float low = down ? 0 : 3.9f, high = up ? 16 : 12.6f;
        if (!down)
        {
            l.Add(LsBox(3.2f, 0, 3.2f, 12.8f, 1.7f, 12.8f, fine));
            LsDisc(l, 1.7f, 2.7f, 4.3f, raw);
            LsDisc(l, 2.7f, 3.3f, 3.7f, fine);
            LsDisc(l, 3.3f, 3.9f, 4f, raw);
        }
        LsDisc(l, low, high, 2.75f, raw);
        for (int i = 0; i < 8; i++) // Stege zwischen den Riefen
            l.Add(new(7.45f, low + (down ? 0 : 0.3f), 10.5f, 8.55f, high - (up ? 0 : 0.3f), 11.15f, fine, RotY: i * 45 + 22.5f, Ox: 8, Oy: 0, Oz: 8, Dv: i * 0.1f));
        if (up && !down) LsDisc(l, 14.6f, 15.3f, 3.5f, fine); // Bund
        if (!up)
        {
            LsDisc(l, 12.6f, 13.3f, 3.3f, fine);
            LsDisc(l, 13.3f, 14.4f, 3.9f, raw);
            for (int i = 0; i < 8; i++) l.Add(new(7.1f, 12.9f, 11.4f, 8.9f, 14.5f, 12.4f, fine, RotX: -14, RotY: i * 45, Ox: 8, Oy: 13, Oz: 8)); // Blattkranz
            l.Add(LsBox(3.3f, 14.5f, 3.3f, 12.7f, 16, 12.7f, fine));
        }
        if (!frozen) return;
        for (int i = 0; i < 7; i++) // Eis am Schaft und Zapfen am Kopf
        {
            float a = i * 51.4f, hang = 2.4f + i * 37 % 5 * 0.9f;
            l.Add(new(7.4f, high - hang, 10.9f, 8.6f, high + 0.4f, 12f, Ls(T.Ice), RotY: a, Ox: 8, Oy: 0, Oz: 8));
            l.Add(new(7.7f, high - hang - 1.8f, 11.2f, 8.3f, high - hang, 11.8f, Ls(T.Ice), RotY: a, Ox: 8, Oy: 0, Oz: 8));
        }
    }

    /// <summary>Schale: breiter als ein Block, damit sie über das Becken reicht. Ihr Wasser läuft ringsum über den Rand.</summary>
    private static void FountainBowl(List<ModelBox> l, ushort id, int mask)
    {
        float r = S.BowlReach(mask), more = r - S.BowlRadius;
        var (raw, fine) = LsStuff(LeisureIds.StuffOf(id));
        bool frozen = LeisureIds.StateOf(id) == FountainState.Frozen;
        LsDisc(l, 0, 1, 3.6f, fine);
        LsDisc(l, 1, 2.6f, 2.4f, raw);
        LsDisc(l, 2.6f, 3.4f, 3.4f, fine);
        LsDisc(l, 3.4f, 4.6f, 5.2f, raw);
        if (more > 0) LsDisc(l, 4.1f, 5.3f, 8.2f, fine);
        LsDisc(l, 4.6f + more * 0.1f, 6, 7.3f + more * 0.8f, raw);
        LsDisc(l, 6, 7.4f, r - 0.5f, raw, Ls(T.Mosaic));
        LsRing(l, r + 0.5f, 1.6f, 7.2f, 9, 8, raw);
        LsRing(l, r + 0.9f, 2, 9, 9.9f, 8, fine);
        int ribs = more > 0 ? 24 : 16;
        for (int i = 0; i < ribs; i++) // Kehlen unter dem Rand, wie eine Muschel
            l.Add(new(7.3f, 5.1f, 6.2f + r, 8.7f, 8.8f, 7.1f + r, fine, RotX: 22, RotY: i * 360f / ribs, Ox: 8, Oy: 7, Oz: 8));
        for (int i = 0; i < 8; i++) // Schnauzen, über die das Wasser läuft
        {
            l.Add(new(6.6f, 8.6f, 7.4f + r, 9.4f, 9.6f, 9.6f + r, raw, RotY: i * 45, Ox: 8, Oy: 0, Oz: 8));
            l.Add(new(6.1f, 8.4f, 7.2f + r, 6.9f, 10.5f, 9.3f + r, fine, RotY: i * 45, Ox: 8, Oy: 0, Oz: 8));
            l.Add(new(9.1f, 8.4f, 7.2f + r, 9.9f, 10.5f, 9.3f + r, fine, RotY: i * 45, Ox: 8, Oy: 0, Oz: 8));
        }
        if (more > 0) // ein Schaft trägt die nächste Säule
        {
            LsDisc(l, 7.4f, 8.6f, 3.9f, fine);
            LsDisc(l, 8.6f, 14.6f, 2.6f, raw);
            LsDisc(l, 14.6f, 16, 3.7f, fine);
        }
        else
        {
            LsDisc(l, 7.4f, 10.6f, 1.9f, fine); // Zapfen in der Mitte, dort kommt das Wasser
            LsDisc(l, 10.6f, 11.4f, 2.5f, raw);
        }
        if (!frozen) return;
        LsDisc(l, 7.5f, S.BowlWater + 0.2f, r - 0.9f, Ls(T.Ice));
        for (int i = 0; i < 16; i++)
        {
            float hang = 2.2f + i * 29 % 7 * 0.8f, a = i * 22.5f;
            l.Add(new(7.3f, 9 - hang, 8.1f + r, 8.7f, 9.7f, 9.9f + r, Ls(T.Ice), RotY: a, Ox: 8, Oy: 0, Oz: 8));
            l.Add(new(7.65f, 9 - hang - 2.3f, 8.6f + r, 8.35f, 9 - hang, 9.3f + r, Ls(T.Ice), RotY: a, Ox: 8, Oy: 0, Oz: 8));
        }
    }

    /// <summary>Wasserspeier an der Wand: in Stein ein Löwenkopf, in Metall ein Fisch.</summary>
    private static void FountainSpout(List<ModelBox> l, ushort id)
    {
        int stuff = LeisureIds.StuffOf(id);
        var (raw, fine) = LsStuff(stuff);
        int pipe = Ls(T.Copper), dark = Ck(Clutter.TileIron);
        // Platte mit Rahmen
        l.Add(LsBox(2, 1.5f, 0, 14, 13.5f, 1.1f, raw));
        l.Add(LsBox(3.5f, 0.4f, 0, 12.5f, 14.8f, 0.9f, raw));
        l.Add(LsBox(1.5f, 1, 0, 2.6f, 14, 1.6f, fine));
        l.Add(LsBox(13.4f, 1, 0, 14.5f, 14, 1.6f, fine));
        l.Add(LsBox(1.5f, 13.2f, 0, 14.5f, 14.2f, 1.7f, fine));
        l.Add(LsBox(1.5f, 0.8f, 0, 14.5f, 1.8f, 1.7f, fine));
        if (stuff < LeisureIds.StoneStuffs)
        {
            for (int i = 0; i < 14; i++) // Mähne: zwei Kränze aus Zotteln
            {
                float a = i * 25.7f;
                l.Add(new(7.1f, 12, 0.9f, 8.9f, 14.2f + i % 3 * 0.35f, 2.4f, raw, RotZ: a, Ox: 8, Oy: 8, Oz: 0));
                if (i % 2 == 0) l.Add(new(7, 11, 1.5f, 9, 13, 3.6f, fine, RotZ: a + 12, Ox: 8, Oy: 8, Oz: 0));
            }
            l.Add(LsBox(4.6f, 4.4f, 1, 11.4f, 11.6f, 4, fine));       // Kopf
            l.Add(LsBox(5.3f, 9.3f, 3.8f, 10.7f, 11, 4.9f, fine));    // Stirn
            l.Add(LsBox(7, 7.4f, 3.8f, 9, 10, 6.5f, fine));           // Nasenrücken
            l.Add(LsBox(6.6f, 7.6f, 6.1f, 9.4f, 8.7f, 7, raw));       // Nase
            foreach (float x in (float[])[5.1f, 9.4f])
            {
                l.Add(LsBox(x, 8.5f, 4, x + 1.5f, 9.3f, 4.6f, dark)); // Augen
                l.Add(LsBox(x - 0.2f, 9.2f, 3.9f, x + 1.7f, 9.8f, 5.2f, fine)); // Brauen
            }
            foreach (float x in (float[])[3.9f, 10.5f]) l.Add(LsBox(x, 10.8f, 1.8f, x + 1.6f, 12.6f, 3.2f, fine)); // Ohren
            l.Add(LsBox(5.4f, 6.5f, 3.8f, 7.7f, 8, 6.7f, fine));      // Lefzen
            l.Add(LsBox(8.3f, 6.5f, 3.8f, 10.6f, 8, 6.7f, fine));
            l.Add(LsBox(6, 3.9f, 3.8f, 10, 5.2f, 6, raw));            // Unterkiefer
            l.Add(LsBox(6.4f, 5.2f, 3.8f, 9.6f, 6.6f, 5.5f, dark));   // Rachen
        }
        else
        {
            SteamRound(l, 2, 1, 4.2f, 8, 7.6f, 4.1f, fine);           // Kopf
            SteamRound(l, 2, 4.2f, 6.2f, 8, 7.4f, 3.1f, fine);
            SteamRound(l, 2, 6.2f, 7, 8, 7.3f, 2.5f, fine, dark);     // Lippen
            foreach (int side in (int[])[-1, 1])
            {
                SteamRound(l, 2, 3.2f, 5.3f, 8 + side * 2.75f, 10.3f, 1.35f, fine); // Glotzaugen
                SteamRound(l, 2, 5.3f, 5.65f, 8 + side * 2.8f, 10.35f, 0.75f, dark);
                l.Add(LsTurned(8 + side * 2.9f, 11.75f, 4.3f, 1.5f, 0.35f, 1.1f, fine, rz: side * 16)); // Lid
                for (int i = 0; i < 6; i++) // Flossen: Strahlen wie ein Fächer, dazwischen Haut
                {
                    float a = 40 - i * 17;
                    l.Add(LsTurned(8 + side * (4.9f - MathF.Abs(i - 2.5f) * 0.12f), 8.4f - i * 0.85f, 1.7f + (i is 2 or 3 ? 0.4f : 0), 2.1f, i % 2 == 0 ? 0.32f : 0.42f, i % 2 == 0 ? 0.6f : 0.3f, fine, rz: side * a));
                }
                for (int i = 0; i < 3; i++) // Barteln hängen gebogen unter dem Maul
                    l.Add(LsTurned(8 + side * (1.9f + i * 0.35f), 5 - i * 1.05f, 5.2f - i * 0.5f, 0.3f, 0.65f, 0.3f, fine, rz: side * (14 + i * 8)));
            }
            for (int i = 0; i < 4; i++) l.Add(LsTurned(8, 11.9f + i * 0.35f, 1.6f + i * 0.9f, 0.45f, 1.5f - i * 0.25f, 0.5f, fine, rx: 24)); // Kamm
            for (int i = 0; i < 5; i++) LsScale(l, 5.6f + i * 1.2f, 3.1f - i % 2 * 0.5f, fine);
        }
        SteamRound(l, 2, 4.6f, S.SpoutOut, 8, S.SpoutHeight - 1.2f, 0.95f, pipe, dark); // das Rohr
        if (LeisureIds.StateOf(id) != FountainState.Frozen) return;
        l.Add(LsBox(7.1f, 1.8f, 6.8f, 8.9f, 6.3f, 8.7f, Ls(T.Ice))); // Eiszapfen
        l.Add(LsBox(7.45f, -2.2f, 7.2f, 8.55f, 1.8f, 8.3f, Ls(T.Ice)));
        foreach (float x in (float[])[4.4f, 10.4f]) l.Add(LsBox(x, 1.6f, 3, x + 0.9f, 4.6f, 3.9f, Ls(T.Ice)));
    }

    private static void LsScale(List<ModelBox> l, float x, float y, int tile) => l.Add(LsTurned(x, y, 1.5f, 0.65f, 0.65f, 0.5f, tile, rz: 45));

    /// <summary>Düse aus Metall: Fuß, Rohr und ein Kopf nach ihrem Bild.</summary>
    private static void FountainNozzle(List<ModelBox> l, int stuff, JetShape jet, bool frozen)
    {
        int tile = LsStuff(stuff).Fine, dark = Ck(Clutter.TileIron);
        LsDisc(l, 0, 1.7f, 3.1f, tile);
        for (int i = 0; i < 6; i++) l.Add(new(7.6f, 1.7f, 10, 8.4f, 2.2f, 10.8f, dark, RotY: i * 60, Ox: 8, Oy: 0, Oz: 8)); // Schrauben
        LsDisc(l, 1.7f, 2.5f, 2.2f, tile);
        LsDisc(l, 2.5f, 7, 1.15f, tile);
        LsDisc(l, 4.4f, 5.1f, 1.6f, tile);
        switch (jet)
        {
            case JetShape.Spear:
                LsDisc(l, 7, 8.2f, 1.75f, tile);
                LsDisc(l, 8.2f, S.NozzleHeight, 1.1f, tile, dark);
                break;
            case JetShape.Crown: // Ring mit acht kleinen Mündungen
                LsDisc(l, 7, 7.7f, 2.2f, tile);
                LsRing(l, 3.9f, 1.1f, 7.1f, 8, 8, tile);
                for (int i = 0; i < 4; i++) l.Add(new(7.6f, 7.2f, 8, 8.4f, 7.7f, 11.2f, tile, RotY: i * 90, Ox: 8, Oy: 0, Oz: 8));
                for (int i = 0; i < 8; i++) l.Add(new(7.6f, 7.9f, 10.9f, 8.4f, S.NozzleHeight, 11.7f, tile, RotX: 12, RotY: i * 45, Ox: 8, Oy: 8, Oz: 8, TopTile: dark));
                break;
            default: // Glocke: Das Wasser kommt als Haut zwischen zwei Tellern heraus
                LsDisc(l, 7, 7.8f, 2.6f, tile);
                LsDisc(l, 7.8f, 8.3f, 0.9f, dark);
                LsDisc(l, 8.3f, 9, 2.9f, tile);
                LsDisc(l, 9, S.NozzleHeight, 1.2f, tile);
                break;
        }
        if (!frozen) return;
        LsBall(l, 8, S.NozzleHeight + 0.4f, 8, 1.7f, Ls(T.Ice), 5); // ein Eispfropf und Zapfen daran
        for (int i = 0; i < 5; i++) l.Add(new(7.6f, 5.6f - i % 3, 9, 8.4f, 9, 9.8f, Ls(T.Ice), RotY: i * 72, Ox: 8, Oy: 0, Oz: 8));
    }

    // ---------------- Garten ----------------

    /// <summary>Sonnenuhr: ein Sockel, die Scheibe mit Stundenstrichen und der schräge Polstab. Den Schatten wirft das Spiel (TrinketRenderer). Norden ist −Z.</summary>
    private static void SundialShape(List<ModelBox> l, int stuff)
    {
        var (raw, fine) = LsStuff(stuff);
        int brass = Ls(T.Bronze);
        l.Add(LsBox(3.4f, 0, 3.4f, 12.6f, 1.4f, 12.6f, fine));
        LsDisc(l, 1.4f, 2.4f, 3.9f, raw);
        LsDisc(l, 2.4f, 8.2f, 2.3f, raw);
        for (int i = 0; i < 4; i++) l.Add(new(7.3f, 2.7f, 10, 8.7f, 7.9f, 10.7f, fine, RotY: i * 90 + 45, Ox: 8, Oy: 0, Oz: 8));
        LsDisc(l, 8.2f, 9, 3.3f, fine);
        LsDisc(l, 9, 9.7f, 4.6f, raw);
        LsDisc(l, 9.7f, 10.3f, 6.6f, fine);
        for (float z = -6.4f; z < 6.3f; z += 0.4f) // Streifen nebeneinander: eine ganz glatte Scheibe, der Reif deckt ihren Rand
        {
            float far = MathF.Min(MathF.Abs(z), MathF.Abs(z + 0.4f)), half = MathF.Sqrt(6.53f * 6.53f - far * far);
            l.Add(LsBox(8 - half, 10.28f, 8 + z, 8 + half, DialTop, 8 + z + 0.4f, Ls(T.Dial)));
        }
        LsRing(l, 6.9f, 0.5f, 9.9f, DialTop + 0.25f, 16, brass);
        for (int h = 5; h <= 19; h++) // Stundenstriche von fünf bis neunzehn Uhr, Mittag im Norden
        {
            bool big = h % 3 == 0;
            l.Add(new(7.85f - (big ? 0.12f : 0), DialTop, big ? 2.3f : 2.9f, 8.15f + (big ? 0.12f : 0), DialTop + 0.12f, 4.2f, brass, RotY: -(h - 12) * 15, Ox: 8, Oy: 0, Oz: 8));
        }
        // Polstab: steigt nach Norden an; darunter das Blech, das ihn hält
        l.Add(new(7.75f, DialTop, 4.4f, 8.25f, DialTop + 0.5f, 12, brass, RotX: 40, Ox: 8, Oy: DialTop, Oz: 11.4f));
        for (int i = 0; i < 5; i++) l.Add(LsBox(7.82f, DialTop, 6.2f + i, 8.18f, DialTop + 4.1f - i * 0.84f, 7.2f + i, brass));
    }

    /// <summary>Oberkante der Scheibe einer Sonnenuhr.</summary>
    public const float DialTop = 10.6f;

    /// <summary>Windspiel: Haken, Schnur und Scheibe; die Rohre hängen daran und schwingen (TrinketRenderer), nur im Fach gehören sie zum Körper.</summary>
    private static void ChimeShape(List<ModelBox> l, ChimeKind kind, bool whole)
    {
        int cord = Ck(Clutter.TileRope), wood = Ck(Clutter.TilePale), iron = Ck(Clutter.TileIron);
        l.Add(LsBox(7.3f, 15.5f, 7.3f, 8.7f, 16, 8.7f, iron));
        l.Add(LsBox(7.75f, 14.3f, 7.75f, 8.25f, 15.5f, 8.25f, iron));
        for (int i = 0; i < 3; i++) l.Add(new(7.85f, 12.9f, 7.9f, 8.15f, 15, 8.15f, cord, RotX: -42, RotY: i * 120, Ox: 8, Oy: 14.9f, Oz: 8));
        LsDisc(l, ChimeTop, ChimeTop + 0.8f, 3.4f, kind == ChimeKind.Copper ? TorchHolders.TileCopper : wood);
        if (!whole) return;
        foreach (var (tube, x, z) in ChimeParts(kind)) l.AddRange(tube.Select(b => b with { X0 = b.X0 + x, X1 = b.X1 + x, Ox = b.Ox + x, Y0 = b.Y0 + ChimeTop, Y1 = b.Y1 + ChimeTop, Oy = b.Oy + ChimeTop, Z0 = b.Z0 + z, Z1 = b.Z1 + z, Oz = b.Oz + z }));
    }

    /// <summary>Unterkante der Scheibe, an der die Rohre hängen.</summary>
    public const float ChimeTop = 12.6f;

    /// <summary>Was an der Scheibe hängt: jedes Teil um seinen Aufhängepunkt gebaut (nach unten), dazu dessen Stelle (Pixel im Block). Das letzte ist der Klöppel mit der Windfahne.</summary>
    public static IReadOnlyList<(IReadOnlyList<ModelBox> Boxes, float X, float Z)> ChimeParts(ChimeKind kind)
    {
        var all = new List<(IReadOnlyList<ModelBox>, float, float)>();
        int cord = Ck(Clutter.TileRope), wood = Ck(Clutter.TilePale);
        const int n = 6;
        for (int i = 0; i < n; i++)
        {
            float a = i * MathF.Tau / n, x = 8 + MathF.Cos(a) * 2.55f, z = 8 + MathF.Sin(a) * 2.55f, at = -1.1f;
            var l = new List<ModelBox> { LsBox(-0.1f, at, -0.1f, 0.1f, 0, 0.1f, cord) };
            switch (kind)
            {
                case ChimeKind.Bamboo:
                {
                    float deep = 5.6f + i * 0.75f;
                    SteamRound(l, 1, at - deep, at, 0, 0, 0.62f, Ck(Clutter.TileStraw), top: Ck(Clutter.TileDark));
                    SteamRound(l, 1, at - deep * 0.45f - 0.2f, at - deep * 0.45f, 0, 0, 0.74f, Ck(Clutter.TilePale)); // Knoten
                    break;
                }
                case ChimeKind.Copper:
                {
                    float deep = 6 + i * 0.8f;
                    SteamRound(l, 1, at - deep, at, 0, 0, 0.48f, TorchHolders.TileCopper, top: Ck(Clutter.TileDark));
                    SteamRound(l, 1, at - 0.7f, at - 0.35f, 0, 0, 0.56f, Ck(Clutter.TileBrass)); // Ring, durch den die Schnur geht
                    break;
                }
                default: // eine Kette aus Muscheln
                    l[0] = LsBox(-0.1f, -8.2f, -0.1f, 0.1f, 0, 0.1f, cord);
                    for (int k = 0; k < 4; k++)
                    {
                        float y = -1.7f - k * 1.9f, turn = i * 50 + k * 70;
                        // ein Fächer, oben das Schloss, unten der runde Rand
                        l.Add(new(-0.28f, y + 0.45f, -0.16f, 0.28f, y + 0.8f, 0.16f, Ls(T.Shell), RotX: 12, RotY: turn, Oy: y));
                        l.Add(new(-0.55f, y + 0.1f, -0.12f, 0.55f, y + 0.45f, 0.12f, Ls(T.Shell), RotX: 12, RotY: turn, Oy: y));
                        l.Add(new(-0.8f, y - 0.45f, -0.16f, 0.8f, y + 0.1f, 0.16f, Ls(T.Shell), RotX: 12, RotY: turn, Oy: y));
                        l.Add(new(-0.5f, y - 0.7f, -0.12f, 0.5f, y - 0.45f, 0.12f, Ls(T.Shell), RotX: 12, RotY: turn, Oy: y));
                    }
                    break;
            }
            all.Add((SeparateThin(l), x, z));
        }
        var clapper = new List<ModelBox> { LsBox(-0.1f, -9.4f, -0.1f, 0.1f, 0, 0.1f, cord) };
        SteamRound(clapper, 1, -4.3f, -3.5f, 0, 0, 1.35f, wood);
        clapper.Add(LsBox(-1.3f, -11.8f, -0.15f, 1.3f, -9.4f, 0.15f, kind == ChimeKind.Copper ? TorchHolders.TileCopper : kind == ChimeKind.Shell ? Ls(T.Shell) : wood)); // Windfahne
        all.Add((SeparateThin(clapper), 8, 8));
        return all;
    }

    /// <summary>Vogelbad: ein schlanker Fuß, darauf eine flache Schale mit Trittstein.</summary>
    private static void BirdbathShape(List<ModelBox> l, int stuff, bool frozen)
    {
        var (raw, fine) = LsStuff(stuff);
        LsDisc(l, 0, 1, 4, fine);
        LsDisc(l, 1, 2, 3.1f, raw);
        LsDisc(l, 2, 8.3f, 1.7f, raw);
        LsDisc(l, 4.7f, 5.5f, 2.3f, fine);
        LsDisc(l, 8.3f, 9.2f, 2.9f, fine);
        LsDisc(l, 9.2f, 10.2f, 4.6f, raw);
        LsDisc(l, 10.2f, 11.3f, 6.1f, raw);
        LsRing(l, 7, 1.3f, 10.9f, 12.9f, 8, raw);
        LsRing(l, 7.3f, 1.5f, 12.9f, 13.5f, 8, fine);
        l.Add(LsTurned(5.2f, 11.9f, 9.8f, 1.5f, 0.9f, 1.1f, raw, ry: 24)); // Trittstein
        l.Add(LsTurned(10.4f, 11.6f, 6.2f, 0.9f, 0.5f, 1, fine, ry: -30));
        if (frozen) LsDisc(l, 11.3f, S.BathWater + 0.1f, S.BathRadius, Ls(T.Ice));
    }
}
