using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Modelle der Gruppe „Chips und Sonne“ (<see cref="Chips"/>): in der Welt und als Gegenstand in der Hand. Blöcke sind im lokalen Rahmen
/// gebaut (Vorderseite Süden, +Z) und werden wie die Herde gedreht. Platine, Lötpunkte und Lötkolben auf dem Lötplatz und im Lötautomaten
/// baut das Spiel aus <see cref="SolderBoard"/> und <see cref="SolderIron"/> (SolderRenderer).
/// </summary>
public static partial class Models
{
    // Kacheln der Gruppe, gemalt in TextureAtlas.Chips.cs
    internal const int ChSilicon = 0, ChWafer = 1, ChGold = 2, ChEpoxy = 3, ChMark = 4, ChTin = 5, ChBoardItem = 6, ChBoardTable = 7, ChBoardEdge = 8,
        ChChipsItem = 9, ChChipsTable = 10, ChBlob = 11, ChPad = 12, ChHot = 13, ChMat = 14, ChLampOff = 15, ChLampOn = 16, ChCork = 17,
        ChCells = 18, ChCellsTurned = 19, ChFrame = 20, ChRobot = 21, ChRobotStripe = 22, ChRobotIn = 23, ChRobotInOn = 24,
        ChTank = 25, ChOil = 26, ChHighOff = 27, ChHighOn = 28, ChPlate = 29, ChWound = 30, ChGlare = 31;

    private static int ChTile(int k) => Modern.Tile(ModernGroup.Chips, k);

    /// <summary>Kacheln, die selbst leuchten: frisches Zinn, Arbeitslampe, Licht im Lötautomaten, Meldeglas des Umspanners.</summary>
    private static bool ChipsGlows(int tile) => (tile - ChTile(0)) is ChHot or ChLampOn or ChRobotInOn or ChHighOn;

    /// <summary>Form in der Welt; null zeichnet den Kasten des Blocks.</summary>
    private static IReadOnlyList<ModelBox>? ChipsBlock(ushort id)
    {
        if (Modern.KindAt(id) is not { } k) return null;
        var l = new List<ModelBox>();
        bool on = Modern.IsOn(id);
        switch (k.First)
        {
            case BlockIds.SolderTable: SolderTableBody(l, on, Chips.IronOut(id)); break;
            case BlockIds.SolderRobot: SolderRobotBody(l, on); break;
            case BlockIds.SolarPanel: SolarBody(l, Chips.IsSnowed(id), Modern.FacingOf(id)); break;
            case BlockIds.Transformer: TransformerBody(l, on); break;
            default: return null;
        }
        return StoveTurn(Modern.FacingOf(id), l);
    }

    /// <summary>Form in der Hand und im Symbol; null nimmt bei Blöcken die Form in der Welt, bei Gegenständen ein Klötzchen.</summary>
    private static IReadOnlyList<ModelBox>? ChipsItem(ushort id)
    {
        var l = new List<ModelBox>();
        switch (id)
        {
            case ItemIds.Silicon: SiliconLump(l); break;
            case ItemIds.SiliconWafer: SiliconWafer(l); break;
            case ItemIds.GoldWire: GoldReel(l); break;
            case ItemIds.Chip: BigChip(l); break;
            case ItemIds.CircuitBoard: SolderBoard(l, 2, 7.6f, 3.5f, 0, 0, [], onTable: false); break;
            case ItemIds.ControlBoard: SolderBoard(l, 2, 7.2f, 3.5f, Soldering.ChipsPerBoard, Soldering.AllPads, [], onTable: false); break;
            case BlockIds.SolderTable: // mit Zinn auf der Rolle
                SolderTableBody(l, false, false);
                SolderSpool(l, 1);
                break;
            case BlockIds.SolderRobot: // mit einer Platine darin
                SolderRobotBody(l, false);
                SolderBoard(l, RobotBoardX, RobotBoardY, RobotBoardZ, Soldering.ChipsPerBoard, Soldering.AllPads, [], onTable: false);
                RobotHead(l, 8, 7.6f, 8);
                break;
            default: return null;
        }
        return l;
    }

    // ---------------- Werkstoffe ----------------

    /// <summary>Silizium: ein Brocken aus schräg ineinander steckenden Kristallen.</summary>
    private static void SiliconLump(List<ModelBox> l)
    {
        int t = ChTile(ChSilicon);
        l.Add(new(3.2f, 3.4f, 4, 12.4f, 9, 12, t, RotY: 18, Ox: 8, Oy: 6, Oz: 8));
        l.Add(new(5, 4.6f, 4.6f, 11, 12.2f, 10.6f, t, RotX: 14, RotZ: -12, Ox: 8, Oy: 8, Oz: 8));
        l.Add(new(3.6f, 3.4f, 6.6f, 8.2f, 10.4f, 12.6f, t, RotX: -10, RotY: -24, RotZ: 16, Ox: 6, Oy: 6, Oz: 9.6f));
        l.Add(new(8.6f, 3.4f, 7, 13, 8, 12.2f, t, RotY: 38, RotZ: -10, Ox: 10.8f, Oy: 5.6f, Oz: 9.6f));
        l.Add(new(7.6f, 3.4f, 3.2f, 11.4f, 7.2f, 7, t, RotX: 12, RotY: 30, Ox: 9.6f, Oy: 5, Oz: 5));
    }

    /// <summary>Siliziumscheibe: rund aus Streifen, damit das Raster der Chips darauf gerade liegt, unten die Kerbe.</summary>
    private static void SiliconWafer(List<ModelBox> l)
    {
        const float r = 6.5f;
        for (float z = -r; z < r; z++)
        {
            float mid = z + 0.5f, w = MathF.Round(MathF.Sqrt(MathF.Max(0, r * r - mid * mid)) * 2) / 2;
            if (z >= r - 1) w = 2.5f; // abgeflachte Kante
            l.Add(new(8 - w, 7.7f, 8 + z, 8 + w, 8.3f, 8 + z + 1, ChTile(ChFrame), TopTile: ChTile(ChWafer)));
        }
    }

    /// <summary>Golddraht auf einer kleinen Spule, das lose Ende steht ab.</summary>
    private static void GoldReel(List<ModelBox> l)
    {
        int gold = ChTile(ChGold);
        SteamRound(l, 1, 3.4f, 4.6f, 8, 8, 5, StOak);
        SteamRound(l, 1, 4.6f, 11.4f, 8, 8, 3.7f, gold, top: gold);
        SteamRound(l, 1, 11.4f, 12.6f, 8, 8, 5, StOak);
        SteamRound(l, 1, 12.6f, 13, 8, 8, 1.4f, StIron);
        l.Add(new(11.2f, 9.6f, 8.8f, 14.4f, 10.2f, 9.4f, gold));
        l.Add(new(13.8f, 6.4f, 8.8f, 14.4f, 9.6f, 9.4f, gold));
    }

    /// <summary>Ein Chip groß: schwarzer Körper mit Schrift und Kerbe, an beiden Längsseiten Beinchen.</summary>
    private static void BigChip(List<ModelBox> l)
    {
        int body = ChTile(ChEpoxy), tin = ChTile(ChTin);
        l.Add(new(2, 6.4f, 4.6f, 14, 9.6f, 11.4f, body, TopTile: ChTile(ChMark)));
        l.Add(new(2.3f, 5.8f, 4.9f, 13.7f, 6.4f, 11.1f, body));
        for (int k = 0; k < 5; k++)
        {
            float x = 2.9f + k * 2.3f;
            foreach (int s in (int[])[-1, 1])
            {
                float z0 = s < 0 ? 3.4f : 11.4f;
                l.Add(new(x, 7.6f, z0, x + 1, 8.2f, z0 + 1.2f, tin));
                float o = s < 0 ? 3 : 12.4f;
                l.Add(new(x, 4.4f, o, x + 1, 8.2f, o + 0.6f, tin));
            }
        }
    }

    // ---------------- Platine ----------------

    /// <summary>
    /// Platine mit dem, was darauf ist, von der Ecke (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>) an:
    /// <paramref name="chips"/> Chips mit Beinchen, Lötpunkte je Bit in <paramref name="joints"/>, <paramref name="blobs"/> Kleckse,
    /// <paramref name="hot"/> die Stelle, an der das Zinn noch flüssig ist (−1 keine). Offene Lötstellen glänzen kupfern.
    /// </summary>
    public static void SolderBoard(List<ModelBox> l, float x, float y, float z, int chips, int joints, IReadOnlyList<int> blobs, bool onTable, int hot = -1)
    {
        int tin = ChTile(ChTin), gold = ChTile(ChGold);
        const float w = Soldering.Width / 4f, d = Soldering.Depth / 4f;
        float top = y + Soldering.BoardThick;
        l.Add(new(x, y, z, x + w, top, z + d, ChTile(ChBoardEdge), TopTile: ChTile(onTable ? ChBoardTable : ChBoardItem)));
        for (int k = 0; k < Soldering.Pads.Length; k++)
        {
            var (u, v) = Soldering.Pads[k];
            float px = x + u / 4f, pz = z + v / 4f;
            bool set = (joints >> k & 1) != 0;
            if (!set) l.Add(new(px, top, pz, px + 1, top + 0.12f, pz + 1, ChTile(ChPad)));
            else SolderDrop(l, px + 0.5f, top, pz + 0.5f, k == hot ? ChTile(ChHot) : tin);
            if (k >= 12) // Anschlüsse: Golddraht über die Vorderkante in den Stecker
            {
                if (chips == 0) continue;
                l.Add(new(px + 0.32f, top + 0.12f, pz + 0.3f, px + 0.68f, top + 0.42f, z + d + 0.3f, gold));
            }
        }
        if (chips > 0) // Stecker vorn an der Kante
        {
            l.Add(new(x + 1, y, z + d + 0.05f, x + 11, top + 0.28f, z + d + 0.95f, ChTile(ChEpoxy)));
            for (int k = 0; k < 9; k++) l.Add(new(x + 1.5f + k * 1.05f, y + 0.2f, z + d + 0.95f, x + 2 + k * 1.05f, top, z + d + 1.05f, gold));
        }
        for (int c = 0; c < chips && c < Soldering.Bodies.Length; c++)
        {
            var b = Soldering.Bodies[c];
            float bx = x + b.U / 4f, bz = z + b.V / 4f, bw = b.W / 4f, bd = b.D / 4f;
            l.Add(new(bx, top + 0.2f, bz, bx + bw, top + 0.95f, bz + bd, ChTile(ChEpoxy), TopTile: ChTile(onTable ? ChChipsTable : ChChipsItem)));
            for (int k = 0; k < 6; k++)
            {
                var (u, v) = Soldering.Pads[c * 6 + k];
                float cx = x + u / 4f + 0.5f, cz = z + v / 4f + 0.5f;
                bool back = k < 3;
                float z0 = back ? cz - 0.12f : bz + bd, z1 = back ? bz : cz + 0.12f;
                l.Add(new(cx - 0.22f, top + 0.45f, z0, cx + 0.22f, top + 0.66f, z1, tin)); // aus dem Körper heraus
                l.Add(new(cx - 0.22f, top + 0.12f, back ? z0 : z1 - 0.24f, cx + 0.22f, top + 0.45f, back ? z0 + 0.24f : z1, tin)); // hinunter auf die Stelle
            }
        }
        foreach (int spot in blobs)
        {
            var (u, v) = Soldering.At(spot);
            float bx = x + (u + 0.5f) / 4f, bz = z + (v + 0.5f) / 4f;
            int t = ChTile(ChBlob);
            l.Add(new(bx - 1.05f, top, bz - 0.8f, bx + 0.95f, top + 0.5f, bz + 0.85f, t));
            l.Add(new(bx - 0.75f, top, bz - 1.1f, bx + 0.7f, top + 0.62f, bz + 1.05f, t));
            l.Add(new(bx - 0.6f, top + 0.5f, bz - 0.55f, bx + 0.5f, top + 1.05f, bz + 0.6f, t, RotY: 24, Ox: bx, Oy: top, Oz: bz));
            l.Add(new(bx + 0.9f, top, bz + 0.2f, bx + 1.5f, top + 0.3f, bz + 0.75f, t)); // Spritzer
        }
    }

    /// <summary>Ein Lötpunkt: glänzende Kuppe aus drei Stufen, um die Mitte der Stelle.</summary>
    private static void SolderDrop(List<ModelBox> l, float cx, float y, float cz, int tile)
    {
        l.Add(new(cx - 0.62f, y, cz - 0.62f, cx + 0.62f, y + 0.26f, cz + 0.62f, tile));
        l.Add(new(cx - 0.45f, y + 0.26f, cz - 0.45f, cx + 0.45f, y + 0.55f, cz + 0.45f, tile));
        l.Add(new(cx - 0.26f, y + 0.55f, cz - 0.26f, cx + 0.26f, y + 0.82f, cz + 0.26f, tile));
    }

    // ---------------- Lötplatz ----------------

    /// <summary>
    /// Lötplatz: Holztisch mit Schublade und Ablage, darunter das Netzgerät mit Zeiger und Meldeglas. Auf der Platte eine dunkle Matte für die
    /// Platine, dahinter Zinnrolle, Arbeitslampe und der Ständer, in dem der Lötkolben steckt (außer jemand hat ihn in der Hand).
    /// </summary>
    private static void SolderTableBody(List<ModelBox> l, bool on, bool ironOut)
    {
        foreach (float x in (float[])[0.6f, 13.4f])
            foreach (float z in (float[])[0.6f, 13.4f])
                l.Add(new(x, 0, z, x + 2, 9.6f, z + 2, StOak));
        l.Add(new(1.1f, 2.2f, 1.1f, 14.9f, 3, 9.6f, StOak)); // Ablage
        l.Add(new(2.6f, 7.5f, 1, 13.4f, 9.6f, 1.8f, StOak));
        foreach (float x in (float[])[1, 14.2f]) l.Add(new(x, 7.5f, 2.6f, x + 0.8f, 9.6f, 13.4f, StOak));
        l.Add(new(2.6f, 7.5f, 14.2f, 13.4f, 9.6f, 15, StOak));
        l.Add(new(3.6f, 7.8f, 15, 12.4f, 9.3f, 15.4f, BlockRegistry.TilePlanks)); // Schublade
        l.Add(new(7.2f, 8.3f, 15.4f, 8.8f, 8.8f, 15.9f, StBrass));
        l.Add(new(0, 9.6f, 0, 16, Soldering.TableTop, 16, StOak, TopTile: ChTile(ChMat)));
        // Netzgerät: Kasten, Zeiger, Meldeglas, Kabel nach unten und durch die Platte zum Kolben
        l.Add(new(8, 3, 2.4f, 13.2f, 7, 7.8f, Electrics.TileHousing));
        l.Add(new(8.3f, 7, 2.8f, 12.9f, 7.4f, 7.4f, StIron));
        l.Add(new(8.5f, 4.2f, 7.8f, 10.9f, 6.4f, 8, StEnamel));
        l.Add(new(9.6f, 4.4f, 8, 9.85f, 6, 8.15f, StRed, RotZ: on ? -32 : 34, Ox: 9.7f, Oy: 4.4f, Oz: 8));
        DiscZ(l, 12.1f, 5.4f, 0.65f, 7.6f, 8.4f, ElTile(on ? ElLensOn : ElLensOff));
        l.Add(new(10.2f, 0, 0.7f, 11, 5, 1.5f, Electrics.TileRubber));
        l.Add(new(10.2f, 4.2f, 1.5f, 11, 5, 2.4f, Electrics.TileRubber));
        l.Add(new(12.2f, 7.4f, 3, 12.9f, 9.6f, 3.7f, Electrics.TileRubber));
        // Kästchen mit Kleinteilen auf der Ablage
        l.Add(new(2.4f, 3, 3.2f, 6.8f, 5.6f, 8, BlockRegistry.TilePlanks));
        l.Add(new(2.8f, 5.6f, 3.6f, 6.4f, 5.8f, 7.6f, ChTile(ChEpoxy)));
        foreach (var (x, z) in ((float, float)[])[(3.2f, 4), (5, 4.4f), (3.6f, 6), (5.2f, 6.3f)]) l.Add(new(x, 5.8f, z, x + 1, 6.2f, z + 0.8f, ChTile(ChTin)));
        // Zinnrolle: Ständer und Scheiben, das Zinn darauf zeichnet SolderSpool
        foreach (float x in (float[])[0.9f, 5.3f]) l.Add(new(x, Soldering.TableTop, 2.2f, x + 0.5f, SpoolY + 0.5f, 3.4f, StIron));
        l.Add(new(0.7f, SpoolY - 0.25f, 2.55f, 6, SpoolY + 0.25f, 3.05f, StNickel));
        foreach (float x in (float[])[1.6f, 4.6f]) SteamRound(l, 0, x, x + 0.45f, SpoolY, 2.8f, 1.95f, StOak);
        SteamRound(l, 0, 2.05f, 4.6f, SpoolY, 2.8f, 0.55f, StOak);
        // Arbeitslampe
        l.Add(new(6.9f, Soldering.TableTop, 0.5f, 9.1f, 11.6f, 2.3f, StCast));
        l.Add(new(7.65f, 11.6f, 1, 8.35f, 15.3f, 1.7f, StBrass));
        l.Add(new(7.65f, 14.7f, 1.7f, 8.35f, 15.3f, 4, StBrass));
        l.Add(new(6.2f, 14.2f, 3, 9.8f, 15.1f, 6.4f, Electrics.TileHousing));
        l.Add(new(6.9f, 15.1f, 3.6f, 9.1f, 15.8f, 5.8f, Electrics.TileHousing));
        l.Add(new(6.7f, 13.85f, 3.5f, 9.3f, 14.2f, 5.9f, ChTile(on ? ChLampOn : ChLampOff)));
        // Ständer: Platte, Stütze und eine Feder, in der der Kolben steckt
        l.Add(new(9.7f, Soldering.TableTop, 1.3f, 15.2f, 11.5f, 4.3f, StIron));
        l.Add(new(11.5f, 11.5f, 2.4f, 12.1f, 13.2f, 3.2f, StIron));
        var held = new List<ModelBox>();
        for (int k = 0; k < 5; k++) SteamRound(held, 1, IronY + 0.4f + k * 0.75f, IronY + 0.8f + k * 0.75f, IronX, IronZ, 0.95f, StNickel);
        if (!ironOut) SolderIron(held, IronX, IronY, IronZ, on);
        foreach (var b in held) l.Add(b with { RotZ = IronLean, Ox = IronX, Oy = IronY, Oz = IronZ });
    }

    /// <summary>Höhe der Zinnrolle; Spitze des Kolbens im Ständer und wie weit er sich neigt.</summary>
    private const float SpoolY = 13.1f, IronX = 8.6f, IronY = 12, IronZ = 2.8f, IronLean = -62;

    /// <summary>Zinndraht auf der Rolle, <paramref name="fill"/> 0–1.</summary>
    public static void SolderSpool(List<ModelBox> l, float fill)
    {
        if (fill <= 0) return;
        SteamRound(l, 0, 2.06f, 4.59f, SpoolY, 2.8f, 0.7f + 1 * MathF.Min(1, fill), ChTile(ChWound));
        l.Add(new(3.2f, Soldering.TableTop + 0.05f, 4.3f, 3.5f, Soldering.TableTop + 0.35f, 5.4f, ChTile(ChTin))); // das Ende liegt auf der Matte
        l.Add(new(3.2f, Soldering.TableTop + 0.05f, 4.2f, 3.5f, SpoolY - 0.6f, 4.5f, ChTile(ChTin)));
    }

    /// <summary>Lötkolben senkrecht über seiner Spitze: heiße Kupferspitze, Schaft, Messingring, Griff aus Kork, Kabel.</summary>
    public static void SolderIron(List<ModelBox> l, float x, float y, float z, bool hot)
    {
        SteamRound(l, 1, y, y + 0.9f, x, z, 0.2f, hot ? ChTile(ChHot) : StIron);
        SteamRound(l, 1, y + 0.9f, y + 1.5f, x, z, 0.36f, ChTile(ChPad));
        SteamRound(l, 1, y + 1.5f, y + 3.9f, x, z, 0.48f, StNickel);
        SteamRound(l, 1, y + 3.9f, y + 4.3f, x, z, 0.85f, StBrass);
        SteamRound(l, 1, y + 4.3f, y + 7.3f, x, z, 0.74f, ChTile(ChCork));
        SteamRound(l, 1, y + 7.3f, y + 8.1f, x, z, 0.42f, Electrics.TileRubber);
    }

    // ---------------- Lötautomat ----------------

    /// <summary>Wo die Platine im Lötautomaten liegt, die Schiene des Kopfs darüber und wie hoch er fährt.</summary>
    public const float RobotBoardX = 2, RobotBoardY = 6.4f, RobotBoardZ = 3.6f;
    public const float RobotRailZ = 2.6f;
    private const float RobotRailY = 12.2f;

    /// <summary>
    /// Lötautomat: Blechschrank auf Füßen, vorn offen hinter einer Scheibe. Darin das Bett mit der Platine und die Schiene, an der der Kopf
    /// fährt (<see cref="RobotHead"/>, ihn und die Platine zeichnet das Spiel). Unten Anzeige, Knöpfe und Meldeglas, oben der Einlauf.
    /// </summary>
    private static void SolderRobotBody(List<ModelBox> l, bool on)
    {
        int shell = ChTile(ChRobot), inside = ChTile(on ? ChRobotInOn : ChRobotIn);
        foreach (float x in (float[])[0.8f, 13]) // Füße
            foreach (float z in (float[])[0.8f, 13]) l.Add(new(x, 0, z, x + 2.2f, 1, z + 2.2f, Electrics.TileRubber));
        l.Add(new(0.3f, 1, 0.3f, 15.7f, 5.6f, 15.3f, shell));
        l.Add(new(0.1f, 1.6f, 0.1f, 15.9f, 2.4f, 15.5f, ChTile(ChRobotStripe)));
        l.Add(new(0.3f, 5.6f, 0.3f, 1.5f, 14, 15, shell));   // Seiten und Rückwand
        l.Add(new(14.5f, 5.6f, 0.3f, 15.7f, 14, 15, shell));
        l.Add(new(1.5f, 5.6f, 0.3f, 14.5f, 14, 1.5f, shell));
        l.Add(new(1.5f, 5.6f, 1.5f, 14.5f, 14, 1.7f, inside));
        l.Add(new(0.3f, 14, 0.3f, 15.7f, 15.4f, 15.3f, shell));
        l.Add(new(1.5f, 13.7f, 1.7f, 14.5f, 14, 14.6f, ChTile(on ? ChLampOn : ChLampOff))); // Licht unter der Decke
        l.Add(new(1.5f, 5.6f, 1.7f, 14.5f, RobotBoardY - 0.3f, 14.6f, StIron)); // Bett
        foreach (float x in (float[])[1.5f, 13.7f]) l.Add(new(x, RobotBoardY - 0.3f, 2.4f, x + 0.8f, RobotBoardY + 0.5f, 13.6f, StNickel));
        // Rahmen der Scheibe, auf ihr nur der Glanz
        l.Add(new(0.9f, 5.2f, 15, 15.1f, 6, 15.6f, StIron));
        l.Add(new(0.9f, 13.6f, 15, 15.1f, 14.4f, 15.6f, StIron));
        l.Add(new(0.9f, 6, 15, 1.7f, 13.6f, 15.6f, StIron));
        l.Add(new(14.3f, 6, 15, 15.1f, 13.6f, 15.6f, StIron));
        l.Add(new(1.7f, 6, 15.2f, 14.3f, 13.6f, 15.3f, ChTile(ChGlare)));
        // Schiene des Kopfs
        l.Add(new(1.5f, RobotRailY, RobotRailZ - 0.8f, 14.5f, RobotRailY + 0.5f, RobotRailZ, StNickel));
        l.Add(new(1.5f, RobotRailY - 1.1f, RobotRailZ - 0.8f, 14.5f, RobotRailY - 0.7f, RobotRailZ - 0.3f, StIron));
        // Bedienung unten
        l.Add(new(1.4f, 2.8f, 15.3f, 7.4f, 5, 15.7f, StIron));
        l.Add(new(1.8f, 3, 15.7f, 7, 4.8f, 15.8f, on ? Electrics.TileScreenOn : ElTile(21)));
        DiscZ(l, 9.2f, 3.8f, 0.7f, 15.2f, 16, ElTile(on ? ElLensOn : ElLensOff));
        DiscZ(l, 11.4f, 3.8f, 0.75f, 15.2f, 15.9f, StRed);
        DiscZ(l, 13.6f, 3.8f, 0.75f, 15.2f, 15.9f, StNickel);
        // Einlauf oben: ein Rahmen um den dunklen Schacht
        l.Add(new(4, 15.4f, 4, 12, 16, 5, StBrass));
        l.Add(new(4, 15.4f, 11, 12, 16, 12, StBrass));
        l.Add(new(4, 15.4f, 5, 5, 16, 11, StBrass));
        l.Add(new(11, 15.4f, 5, 12, 16, 11, StBrass));
        l.Add(new(5, 15.4f, 5, 11, 15.5f, 11, ChTile(ChEpoxy)));
        foreach (float x in (float[])[0.1f, 15.6f]) l.Add(new(x, 8, 4, x + 0.3f, 12.4f, 12, ElTile(ElGrille))); // Lüftung
        l.Add(new(7.2f, 2.6f, 0, 8.8f, 4.2f, 0.3f, Electrics.TileBrass)); // Anschluss hinten
    }

    /// <summary>Kopf des Lötautomaten: Schlitten an der Schiene, Arm nach vorn, darunter die Spitze genau über (x, z), <paramref name="y"/> ihr unteres Ende.</summary>
    public static void RobotHead(List<ModelBox> l, float x, float y, float z)
    {
        RobotSlide(l, x);
        RobotArm(l, x, z + 0.6f);
        RobotTip(l, x, y, z);
    }

    /// <summary>Der Schlitten, der an der Schiene hin und her fährt.</summary>
    public static void RobotSlide(List<ModelBox> l, float x) =>
        l.Add(new(x - 1.3f, RobotRailY - 1.5f, RobotRailZ - 0.2f, x + 1.3f, RobotRailY + 0.9f, RobotRailZ + 0.7f, Electrics.TileHousing));

    /// <summary>Der Arm vom Schlitten nach vorn bis <paramref name="end"/>.</summary>
    public static void RobotArm(List<ModelBox> l, float x, float end) =>
        l.Add(new(x - 0.5f, RobotRailY - 0.7f, RobotRailZ, x + 0.5f, RobotRailY + 0.2f, end, ChTile(ChRobotStripe)));

    /// <summary>Die Spitze an ihrer Stange, die durch den Arm nach oben gleitet.</summary>
    public static void RobotTip(List<ModelBox> l, float x, float y, float z)
    {
        SteamRound(l, 1, y + 1.6f, y + 5.4f, x, z, 0.4f, StNickel);
        SteamRound(l, 1, y + 1.2f, y + 1.6f, x, z, 0.8f, StBrass);
        SteamRound(l, 1, y, y + 1.2f, x, z, 0.24f, ChTile(ChPad));
    }

    // ---------------- Solarzelle ----------------

    private const float SolarTilt = 32;

    /// <summary>
    /// Solarzelle: Rahmen aus Stahl auf zwei Schienen, hinten hochgestellt, darin 4 × 4 Zellen; darunter der Klemmkasten mit dem Kabel.
    /// Verschneit liegt fast alles unter Schnee. Die Zellen brauchen für Osten und Westen die gedrehte Kachel, sonst lägen ihre Linien quer.
    /// </summary>
    private static void SolarBody(List<ModelBox> l, bool snowed, int facing)
    {
        const float z1 = 14.8f, y0 = 1.7f; // Vorderkante, um sie kippt die Platte
        int cells = ChTile((facing & 1) == 0 ? ChCells : ChCellsTurned), frame = ChTile(ChFrame);
        ModelBox Tilted(float x0, float lo, float z0, float x2, float hi, float z2, int tile, int top = -1) =>
            new(x0, lo, z0, x2, hi, z2, tile, RotX: SolarTilt, Oy: y0, Oz: z1, TopTile: top);
        foreach (float x in (float[])[1.6f, 13.2f])
        {
            l.Add(new(x, 0, 1.2f, x + 1.2f, 0.8f, 15, StSteel));
            l.Add(new(x + 0.2f, 0.8f, 4, x + 1, 7.8f, 4.8f, StSteel)); // hintere Stützen
            l.Add(new(x + 0.2f, 0.8f, 13.2f, x + 1, 2.4f, 14, StSteel));
            l.Add(new(x + 0.35f, 0.9f, 4.4f, x + 0.85f, 1.4f, 12.2f, StSteel, RotX: 28, Oy: 0.9f, Oz: 12.2f)); // Strebe
        }
        l.Add(new(2.8f, 0.9f, 4.1f, 13.2f, 1.5f, 4.7f, StSteel));
        l.Add(new(2.8f, 5.6f, 4.1f, 13.2f, 6.2f, 4.7f, StSteel));
        l.Add(Tilted(0.2f, y0, 1.2f, 15.8f, y0 + 0.7f, z1, frame));
        l.Add(Tilted(1, y0 + 0.7f, 2, 15, y0 + 0.8f, 14, frame, cells));
        l.Add(Tilted(0.2f, y0 + 0.7f, 1.2f, 15.8f, y0 + 1.05f, 2, frame)); // Rand steht etwas über
        l.Add(Tilted(0.2f, y0 + 0.7f, 14, 15.8f, y0 + 1.05f, z1, frame));
        l.Add(Tilted(0.2f, y0 + 0.7f, 2, 1, y0 + 1.05f, 14, frame));
        l.Add(Tilted(15, y0 + 0.7f, 2, 15.8f, y0 + 1.05f, 14, frame));
        l.Add(new(6.2f, 2.6f, 4.7f, 9.8f, 5.2f, 6.4f, Electrics.TileHousing));
        l.Add(new(6.8f, 3, 6.4f, 9.2f, 4.8f, 6.6f, Electrics.TileBrass));
        l.Add(new(7.6f, 0, 5, 8.4f, 2.6f, 5.8f, Electrics.TileRubber));
        if (!snowed) return;
        l.Add(Tilted(0.4f, y0 + 0.75f, 2.6f, 15.6f, y0 + 1.9f, 14.4f, BlockRegistry.TileSnow));
        l.Add(Tilted(1.4f, y0 + 1.9f, 4, 14.2f, y0 + 2.4f, 13.4f, BlockRegistry.TileSnow));
        l.Add(Tilted(0.9f, y0 + 0.75f, 14.4f, 14.9f, y0 + 1.5f, 15.2f, BlockRegistry.TileSnow));
    }

    // ---------------- Umspanner ----------------

    /// <summary>
    /// Umspanner: Kessel mit Öl und Kühlrippen ringsum, obenauf zwei hohe Isolatoren für die Freileitung und dahinter das Ausdehnungsgefäß mit
    /// Schauglas. Vorn das Schild mit dem Blitz und das Meldeglas, das leuchtet, wenn am anderen Ende der Leitung auch einer steht.
    /// </summary>
    private static void TransformerBody(List<ModelBox> l, bool on)
    {
        int tank = ChTile(ChTank);
        foreach (float z in (float[])[2.6f, 11.4f]) l.Add(new(0.6f, 0, z, 15.4f, 1.1f, z + 2, StCast));
        l.Add(new(2.6f, 1.1f, 3, 13.4f, 10, 13, tank));
        l.Add(new(2, 10, 2.4f, 14, 11, 13.6f, StCast));
        foreach (var (x, z) in ((float, float)[])[(2.4f, 2.8f), (12.8f, 2.8f), (2.4f, 12.4f), (12.8f, 12.4f)]) l.Add(new(x, 11, z, x + 0.8f, 11.4f, z + 0.8f, StBrass));
        for (int k = 0; k < 7; k++) // Rippen vorn und hinten; vorn ist in der Mitte Platz für das Schild
        {
            float x = 2.9f + k * 1.6f;
            l.Add(new(x, 1.8f, 1.2f, x + 0.6f, 9.4f, 3, tank));
            if (k is < 2 or > 4) l.Add(new(x, 1.8f, 13, x + 0.6f, 9.4f, 14.8f, tank));
        }
        for (int k = 0; k < 6; k++)
        {
            float z = 3.6f + k * 1.6f;
            l.Add(new(0.8f, 1.8f, z, 2.6f, 9.4f, z + 0.6f, tank));
            l.Add(new(13.4f, 1.8f, z, 15.2f, 9.4f, z + 0.6f, tank));
        }
        l.Add(new(5.8f, 3.4f, 13, 10.2f, 7.8f, 13.6f, StIron)); // Schild
        l.Add(new(6, 3.6f, 13.6f, 10, 7.6f, 13.8f, ChTile(ChPlate)));
        DiscZ(l, 8, 8.9f, 0.75f, 12.8f, 13.8f, ChTile(on ? ChHighOn : ChHighOff));
        foreach (float x in (float[])[5, 11]) // hohe Isolatoren
        {
            foreach (var (y0, y1, r) in ((float, float, float)[])[(11, 11.9f, 1.7f), (11.9f, 12.4f, 1.05f), (12.4f, 13.1f, 1.6f), (13.1f, 13.6f, 1), (13.6f, 14.3f, 1.4f), (14.3f, 15.1f, 0.9f)])
                SteamRound(l, 1, y0, y1, x, 9.4f, r, Electrics.TileCeramic);
            SteamRound(l, 1, 15.1f, 16, x, 9.4f, 0.55f, StBrass);
        }
        SteamRound(l, 0, 3.6f, 12.4f, 13.1f, 4.6f, 1.6f, tank); // Ausdehnungsgefäß
        foreach (float x in (float[])[3.3f, 12]) SteamRound(l, 0, x, x + 0.7f, 13.1f, 4.6f, 1.8f, StCast);
        l.Add(new(7.5f, 11, 4.2f, 8.5f, 11.8f, 5.2f, StIron));
        l.Add(new(12.7f, 12.2f, 4.2f, 12.95f, 14, 5, ChTile(ChOil)));
        foreach (float x in (float[])[6.6f, 8.6f]) l.Add(new(x, 1.9f, 13, x + 0.8f, 2.9f, 13.8f, Electrics.TileBrass)); // Klemmen für die Kabel
    }
}
