using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Die Öfen, so dass man sieht, was sie sind: Sockel aus Bruchstein, Leib aus Lehm oder Ziegeln, Öffnungen mit Bogen und echter Tiefe,
/// eiserne Türen, Reifen und Anker, Schornsteine. Maße in Pixeln (0–16) wie im Block, vorn ist Süden (+Z), gedrehte Stücke mit
/// <see cref="TurnBoxes"/>. Was von den Nachbarn abhängt (Tür nach außen, Anker und Krone eines gemauerten Ofens, Windwand der Esse,
/// Kappe des obersten Kamins), wählt der Flächenbau über <see cref="OvenFacade"/>, <see cref="OvenDressing"/> und
/// <see cref="OvenContext"/>. Nur das Aussehen: Kollision, Auswahlkasten und Regeln bleiben die des Blocks.
/// </summary>
public static partial class Models
{
    private const int OvFoot = BlockRegistry.TileOvFoot, OvClay = BlockRegistry.TileOvClay, OvClaySoot = BlockRegistry.TileOvClaySoot,
        OvFire = BlockRegistry.TileOvFire, OvFireSoot = BlockRegistry.TileOvFireSoot, OvBrick = BlockRegistry.TileOvBrick,
        OvStone = BlockRegistry.TileOvStone, OvIron = BlockRegistry.TileOvIron, OvPlate = BlockRegistry.TileOvPlate,
        OvSoot = BlockRegistry.TileOvSoot, OvGlow = BlockRegistry.TileOvGlow, OvMolten = BlockRegistry.TileOvMolten,
        OvCoal = BlockRegistry.TileOvCoal, OvCopper = BlockRegistry.TileOvCopper, OvCopperDark = BlockRegistry.TileOvCopperDark,
        OvPebble = BlockRegistry.TileOvPebble, OvPebbleBrown = BlockRegistry.TileOvPebbleBrown, OvTerra = BlockRegistry.TileOvTerra,
        OvSlag = BlockRegistry.TileOvSlag, OvSand = BlockRegistry.TileOvSand, OvArch = BlockRegistry.TileOvArch, OvStreak = BlockRegistry.TileOvStreak;

    /// <summary>Diese Kacheln leuchten selbst (Glut, Schmelze), auch wo kein Licht hinfällt.</summary>
    public static bool TileGlows(int tile) => tile is BlockRegistry.TileOvGlow or BlockRegistry.TileOvMolten or BlockRegistry.TileForgeLit
        or BlockRegistry.TileTorch or BlockRegistry.TileTorchEmber
        or BlockRegistry.TileTorchFlame // Flamme und Glut der Fackel
        or BlockRegistry.TileLampFlame // Flamme einer Lampe in der Hand und am Boden
        || QuenchGlows(tile) // glühendes Metall (Models.Quench.cs)
        || Content.HousePack.Glows(tile) // Lampenschirme, Röhren, Skala (Paket House)
        || BlockRegistry.IsCaveGlow(tile) // Leuchtpilze und Glühwürmchen
        || Content.VariantTiles.Glows(tile) // Heizwendel, glühende Kohlen
        || Content.LateTiles.Glows(tile) // Leuchtfarbe, Massagebett, Schlafkapsel
        || Clutter.IsGlowTile(tile) // Zierat: erleuchtetes Laternenglas, Glut in der Feuerschale
        || ElectricLineGlows(tile) // Strom: Glaskolben, Lampenschirm, Ladelampen des Akkus
        || ControlsGlows(tile) // Steuerkasten: Lämpchen und Schauzeichen
        || CellsGlow(tile) // Denkendes Lager: Lämpchen und Anzeigen
        || Outfit.Glows(tile) // Ausrüstung: Stirnlampe, Schirm des Scanners, Leselampe
        || tile == Et(Content.EpochTiles.HobOn) || tile == Et(Content.EpochTiles.PanelOn) || tile == Et(Content.EpochTiles.Led) // späte Epochen
        || Content.SteelTiles.Glows(tile) // flüssiges Eisen
        || Content.GlassworksTiles.Glows(tile) // glühendes Glas
        || ElectricGlows(tile) // Heizdrähte, Kochplatten, Anzeige und Meldeglas der Strom-Geräte
        || ChipsGlows(tile) // Moderne: frisches Zinn, Arbeitslampe, Lötautomat
        || EstateGlows(tile) // Portal und Klimagerät
        || HarborGlows(tile) // Hafen
        || StainlessGlows(tile) // Lämpchen der Gefriertruhe
        || tile == Gt(WeaponBench.TileEmber) // Glut der Lunte
        || tile == Gt(WeaponBench.TileRedDot) || tile == Gt(WeaponBench.TileLampLit) // Rotpunkt und Waffenlampe
        || TextureAtlas.MachineToolGlows(tile) // Werkzeugmaschinen: Lampe und Schirm
        || tile == Sm(Larder.SmokeGlow) // Räucherpfanne
        || BoatTiles.Glows(tile) // Boote: Glut, Anzeige, Scheinwerfer
        || WagonTiles.Glows(tile); // Lorenbahn: Feuer und Laterne der Lok

    // ---------------- Bausteine ----------------

    /// <summary>Achteckige Scheibe um die Blockmitte: halbe Breite <paramref name="r"/>, an den Ecken um <paramref name="cut"/> abgeschrägt.</summary>
    private static void OvenOctagon(List<ModelBox> list, float r, float cut, float y0, float y1, int tile, int top = -1)
    {
        list.Add(new(8 - r, y0, 8 - r + cut, 8 + r, y1, 8 + r - cut, tile, TopTile: top));
        list.Add(new(8 - r + cut, y0, 8 - r, 8 + r - cut, y1, 8 + r, tile, TopTile: top));
    }

    /// <summary>Eiserner Reif um die vier Flächen eines Achtecks.</summary>
    private static void Hoop(List<ModelBox> list, float r, float cut, float y0, float y1)
    {
        float a = 8 - r + cut - 0.3f, b = 8 + r - cut + 0.3f, o = 0.4f;
        list.Add(new(a, y0, 8 + r, b, y1, 8 + r + o, OvIron));
        list.Add(new(a, y0, 8 - r - o, b, y1, 8 - r, OvIron));
        list.Add(new(8 - r - o, y0, a, 8 - r, y1, b, OvIron));
        list.Add(new(8 + r, y0, a, 8 + r + o, y1, b, OvIron));
    }

    /// <summary>
    /// Bogen aus Steinen um eine Öffnung der halben Breite <paramref name="hw"/> auf der Südseite (Ebene z0 bis z1): Pfosten bis
    /// <paramref name="spring"/>, Schultern über die Ecken der Öffnung, Scheitel mit vorstehendem Schlussstein.
    /// </summary>
    private static void Arch(List<ModelBox> list, float hw, float floor, float spring, float z0, float z1, int tile, int keystone, float w = 1.2f)
    {
        list.Add(new(8 - hw - w, floor, z0, 8 - hw, spring, z1, tile));
        list.Add(new(8 + hw, floor, z0, 8 + hw + w, spring, z1, tile));
        list.Add(new(8 - hw - w * 0.6f, spring, z0, 8 - hw + w, spring + w * 1.2f, z1, tile));
        list.Add(new(8 + hw - w, spring, z0, 8 + hw + w * 0.6f, spring + w * 1.2f, z1, tile));
        list.Add(new(8 - hw + w, spring + w * 0.5f, z0, 8 + hw - w, spring + w * 1.7f, z1, tile));
        list.Add(new(7.4f, spring + w * 0.6f, z0 + 0.2f, 8.6f, spring + w * 1.9f, z1 + 0.3f, keystone));
    }

    // ---------------- Feuerstelle ----------------

    /// <summary>Feuerstelle: ein Ring aus Feldsteinen um das Aschebett, darin die Scheite.</summary>
    private static IReadOnlyList<ModelBox> Campfire(ushort id)
    {
        bool lit = id is BlockIds.CampfireLit or BlockIds.PitFire, embers = id == BlockIds.CampfireEmbers;
        int bed = lit ? OvGlow : BlockRegistry.TileAsh;
        var list = new List<ModelBox>
        {
            new(3.5f, 0, 2.8f, 12.5f, 1, 13.2f, bed),
            new(2.8f, 0, 3.5f, 13.2f, 0.9f, 12.5f, bed),
        };
        (float X0, float Z0, float X1, float Z1, float H)[] stones =
        [
            (0.4f, 5.8f, 3.2f, 10.4f, 2.8f), (12.8f, 5.6f, 15.6f, 10, 2.3f),
            (5.8f, 0.4f, 10.4f, 3.2f, 2.5f), (5.6f, 12.8f, 10, 15.6f, 3),
            (1.8f, 1.8f, 5.4f, 5, 2.1f), (10.8f, 1.9f, 14.2f, 5.3f, 2.7f),
            (1.9f, 10.9f, 5.2f, 14.1f, 2.5f), (10.6f, 10.7f, 14.2f, 14.3f, 2),
        ];
        for (int i = 0; i < stones.Length; i++)
        {
            var s = stones[i];
            int tile = i % 3 == 1 ? OvPebbleBrown : OvPebble;
            list.Add(new(s.X0, 0, s.Z0, s.X1, s.H - 0.6f, s.Z1, tile));
            list.Add(new(s.X0 + 0.5f, s.H - 0.6f, s.Z0 + 0.5f, s.X1 - 0.6f, s.H, s.Z1 - 0.5f, tile));
        }
        if (embers)
        {
            list.Add(new(4.6f, 1, 4.8f, 11.4f, 1.4f, 11.2f, OvGlow));
            list.Add(new(4, 1.2f, 6.5f, 12, 3, 8.5f, BlockRegistry.TileCharred, OvGlow, RotY: 20, Ox: 8, Oz: 8));
            list.Add(new(5, 1.2f, 9, 11, 2.7f, 10.5f, BlockRegistry.TileCharred, OvGlow, RotY: -35, Ox: 8, Oz: 8));
            return list;
        }
        list.AddRange(Logs(4, lit ? BlockRegistry.TileCharred : BlockRegistry.TileLogSide, lit ? OvGlow : BlockRegistry.TileLogTop));
        if (lit)
        {
            list.Add(new(5.8f, 1, 6, 9.2f, 2.6f, 9.4f, OvGlow));
            list.Add(new(7, 1, 8.2f, 10.4f, 2, 11, OvGlow));
        }
        return list;
    }

    // ---------------- Schmelzofen ----------------

    /// <summary>
    /// Schmelzofen: bauchiger Lehmofen auf Bruchstein, vorn das tiefe Feuerloch mit Ziegelbogen, ein eiserner Reif, oben der offene
    /// Tiegel, seitlich eine Winddüse aus gebranntem Ton. Höchstens 15 Pixel hoch wie sein Auswahlkasten.
    /// </summary>
    private static IReadOnlyList<ModelBox> Smelter(bool lit)
    {
        var list = new List<ModelBox>();
        OvenOctagon(list, 7, 2, 0, 2.6f, OvFoot);
        // Leib mit Öffnung (x 5–11, y 3.2–8.6, Rückwand bei z 9.5)
        list.Add(new(3, 2.6f, 2, 13, 11.6f, 3, OvClay));
        list.Add(new(2, 2.6f, 3, 14, 11.6f, 9.5f, OvClay));
        list.Add(new(2, 2.6f, 9.5f, 5, 11.6f, 12.6f, OvClay));
        list.Add(new(3, 2.6f, 12.6f, 5, 11.6f, 13.6f, OvClay));
        list.Add(new(11, 2.6f, 9.5f, 14, 11.6f, 12.6f, OvClay));
        list.Add(new(11, 2.6f, 12.6f, 13, 11.6f, 13.6f, OvClay));
        list.Add(new(5, 8.6f, 9.5f, 11, 11.6f, 13.6f, OvClaySoot));
        list.Add(new(5, 2.6f, 9.5f, 11, 3.2f, 13.6f, OvSoot));
        list.Add(new(5, 3.2f, 9.5f, 11, 8.6f, 9.8f, OvSoot));
        list.Add(new(5, 3.2f, 9.8f, 5.2f, 8.6f, 13.4f, OvSoot));
        list.Add(new(10.8f, 3.2f, 9.8f, 11, 8.6f, 13.4f, OvSoot));
        list.Add(new(5.2f, 3.2f, 9.8f, 10.8f, 4.4f, 13.2f, lit ? OvGlow : OvCoal));
        list.Add(new(6, 4.4f, 10, 9, 5.3f, 11.6f, lit ? OvGlow : OvCoal));
        if (lit) list.Add(new(5.6f, 4.4f, 9.8f, 10.4f, 6.6f, 10, OvGlow));
        Arch(list, 3, 2.6f, 7, 13.6f, 14.4f, OvStone, OvPebbleBrown);
        list.Add(new(4, 1.8f, 13.8f, 12, 3, 15.2f, OvStone)); // Sims vor dem Loch
        // Reif mit Nieten
        list.Add(new(3, 10, 13.6f, 13, 11, 14, OvIron));
        list.Add(new(1.6f, 10, 3, 2, 11, 12.6f, OvIron));
        list.Add(new(14, 10, 3, 14.4f, 11, 12.6f, OvIron));
        list.Add(new(3, 10, 1.6f, 13, 11, 2, OvIron));
        foreach (float x in (float[])[3.8f, 11.6f]) list.Add(new(x, 10.2f, 14, x + 0.6f, 10.8f, 14.3f, OvPlate));
        // Schulter und Tiegelkranz
        OvenOctagon(list, 5.6f, 1.4f, 11.6f, 13, OvClay, OvClaySoot);
        // eingedrückte Steine halten den Lehm; rechts ein Schlackenloch mit Nase
        list.Add(new(14, 6.4f, 3.6f, 14.45f, 8.4f, 6.4f, OvPebble));
        list.Add(new(14, 3.6f, 4.6f, 14.35f, 5.4f, 6.8f, OvPebbleBrown));
        list.Add(new(1.55f, 3.4f, 4, 2, 5.6f, 6.6f, OvPebbleBrown));
        list.Add(new(14, 2.6f, 7.4f, 14.6f, 5.2f, 10, OvTerra));
        list.Add(new(14.6f, 3.2f, 8, 14.75f, 4.6f, 9.4f, OvSoot));
        list.Add(new(14, 2.6f, 8.2f, 15.4f, 3.1f, 9.2f, OvSlag));
        list.Add(new(4.4f, 3.4f, 1.55f, 7.4f, 5.4f, 2, OvPebble));
        list.Add(new(8.6f, 6, 1.6f, 11, 7.8f, 2, OvPebbleBrown));
        list.Add(new(3.8f, 13, 4.4f, 5.6f, 15, 11.6f, OvClaySoot));
        list.Add(new(10.4f, 13, 4.4f, 12.2f, 15, 11.6f, OvClaySoot));
        list.Add(new(5.6f, 13, 10.4f, 10.4f, 15, 12.2f, OvClaySoot));
        list.Add(new(5.6f, 13, 3.8f, 10.4f, 15, 5.6f, OvClaySoot));
        list.Add(new(5.6f, 13, 5.6f, 10.4f, 13.8f, 10.4f, lit ? OvMolten : OvCoal));
        // Winddüse an der linken Seite
        list.Add(new(0.4f, 4.4f, 7, 2, 6.4f, 9, OvTerra));
        list.Add(new(1.4f, 4, 6.6f, 2, 6.8f, 9.4f, OvIron));
        return list;
    }

    // ---------------- Rennofen ----------------

    /// <summary>
    /// Rennofen: Schacht aus Feuerziegeln, der sich nach oben verjüngt, mit eisernen Reifen auf einem Bruchsteinfuß; unten die mit Lehm
    /// verstrichene Arbeitsöffnung mit Glut, davor die erstarrte Schlacke, an den Seiten Düsen.
    /// </summary>
    private static IReadOnlyList<ModelBox> Bloomery(bool lit)
    {
        var list = new List<ModelBox>();
        OvenOctagon(list, 7.25f, 2.2f, 0, 2.4f, OvFoot);
        // unterste Lage mit Öffnung (x 5.6–10.4, y 2.4–7, Rückwand bei z 10)
        list.Add(new(3.5f, 2.4f, 1.5f, 12.5f, 7, 3, OvFire));
        list.Add(new(1.5f, 2.4f, 3, 14.5f, 7, 10, OvFire));
        list.Add(new(1.5f, 2.4f, 10, 5.6f, 7, 13, OvFire));
        list.Add(new(3.5f, 2.4f, 13, 5.6f, 7, 14.5f, OvFire));
        list.Add(new(10.4f, 2.4f, 10, 14.5f, 7, 13, OvFire));
        list.Add(new(10.4f, 2.4f, 13, 12.5f, 7, 14.5f, OvFire));
        list.Add(new(5.6f, 2.4f, 10, 10.4f, 7, 10.3f, OvSoot));
        list.Add(new(5.6f, 2.4f, 10.3f, 5.8f, 7, 14.3f, OvSoot));
        list.Add(new(10.2f, 2.4f, 10.3f, 10.4f, 7, 14.3f, OvSoot));
        list.Add(new(5.8f, 2.4f, 10.3f, 10.2f, lit ? 3.6f : ChargeFloor, 14, lit ? OvGlow : OvCoal)); // kalt nur ein dünnes Bett, darauf liegt die Ladung (Models.HandFed.cs)
        if (lit) list.Add(new(6.6f, 3.6f, 10.6f, 9.6f, 4.6f, 12.4f, OvGlow));
        if (lit) list.Add(new(6, 3.6f, 10.3f, 10, 5.8f, 10.5f, OvGlow));
        Arch(list, 2.4f, 2.4f, 5.2f, 14.5f, 15.2f, OvArch, OvStone);
        // Schacht darüber, in zwei Stufen verjüngt
        OvenOctagon(list, 5.7f, 1.8f, 7, 11.6f, OvFire);
        OvenOctagon(list, 4.7f, 1.4f, 11.6f, 16, OvFire, OvFireSoot);
        Hoop(list, 5.7f, 1.8f, 8.4f, 9.4f);
        Hoop(list, 4.7f, 1.4f, 12.4f, 13.4f);
        // Ruß über der Öffnung, in Zungen nach oben
        list.Add(new(5.2f, 7, 13.7f, 10.8f, 8.4f, 13.8f, OvStreak));
        list.Add(new(6, 9.4f, 13.7f, 10, 11.6f, 13.8f, OvStreak));
        list.Add(new(6.8f, 11.6f, 12.7f, 9.2f, 13.6f, 12.8f, OvStreak));
        // Lehmflicken
        list.Add(new(1.9f, 3, 13, 3.3f, 5.4f, 13.2f, OvClay));
        list.Add(new(12.8f, 4, 13, 14.1f, 6.6f, 13.2f, OvClay));
        // Schlacke vor dem Loch, glühend im Feuer
        list.Add(new(7.2f, 0.6f, 14.6f, 8.8f, 2.6f, 15.2f, OvSlag)); // Nase vom Loch herab
        list.Add(new(5.6f, 0, 14.6f, 10.4f, 0.7f, 16, OvSlag));
        list.Add(new(6.6f, 0.7f, 14.8f, 9.6f, 1.2f, 15.6f, OvSlag));
        list.Add(new(10.4f, 0, 15, 11.8f, 0.4f, 16, OvSlag));
        if (lit) list.Add(new(7.5f, 1.2f, 15.2f, 8.5f, 2.7f, 15.4f, OvMolten));
        // Düsen links und rechts
        list.Add(new(0.2f, 3.8f, 7, 1.6f, 5.8f, 9, OvTerra));
        list.Add(new(1.1f, 3.4f, 6.6f, 1.6f, 6.2f, 9.4f, OvIron));
        list.Add(new(14.4f, 3.8f, 7, 15.8f, 5.8f, 9, OvTerra));
        list.Add(new(14.4f, 3.4f, 6.6f, 14.9f, 6.2f, 9.4f, OvIron));
        return list;
    }

    /// <summary>
    /// Kamin aus Feuerziegeln mit Lehmfuge und Reif. Der oberste (und der Gegenstand) trägt eine rußige Krone mit offenem Zug; darunter
    /// läuft der Schacht durch.
    /// </summary>
    private static IReadOnlyList<ModelBox> Chimney(bool cap)
    {
        var list = new List<ModelBox>();
        OvenOctagon(list, 4, 1.2f, 0, cap ? 14 : 16, OvFire);
        OvenOctagon(list, 4.5f, 1.3f, 0, 1.3f, OvClay);
        Hoop(list, 4, 1.2f, 7.4f, 8.6f);
        if (!cap) return list;
        list.Add(new(3.4f, 13, 11, 12.6f, 16, 12.8f, OvFire, TopTile: OvClaySoot));
        list.Add(new(3.4f, 13, 3.2f, 12.6f, 16, 5, OvFire, TopTile: OvClaySoot));
        list.Add(new(3.2f, 13, 5, 5, 16, 11, OvFire, TopTile: OvClaySoot));
        list.Add(new(11, 13, 5, 12.8f, 16, 11, OvFire, TopTile: OvClaySoot));
        list.Add(new(5, 14, 5, 11, 14.3f, 11, OvSoot));
        return list;
    }

    // ---------------- Esse ----------------

    /// <summary>
    /// Esse: gemauerter Herd aus Ziegeln auf Bruchstein, vorn die Aschenöffnung mit Bogen, oben ein Ziegelrand mit Eisenkante um das
    /// Kohlenbett, an der Seite die Zange. Höchstens 12 Pixel hoch wie ihr Auswahlkasten.
    /// </summary>
    private static IReadOnlyList<ModelBox> Forge(bool lit)
    {
        var list = new List<ModelBox>
        {
            // das Bett zuerst, damit seine Oberkante beim Entflimmern genau auf ForgeBed bleibt
            new(2, 9, 2, 14, ForgeBed, 14, OvBrick, TopTile: lit ? BlockRegistry.TileForgeLit : BlockRegistry.TileForgeTop),
            new(0.5f, 0, 0.5f, 15.5f, 2.4f, 15.5f, OvFoot),
            // Leib mit Aschenöffnung (x 5–11, y 2.4–6.8, Rückwand bei z 11)
            new(1.5f, 2.4f, 1.5f, 14.5f, 9, 11, OvBrick),
            new(1.5f, 2.4f, 11, 5, 9, 14.5f, OvBrick),
            new(11, 2.4f, 11, 14.5f, 9, 14.5f, OvBrick),
            new(5, 6.8f, 11, 11, 9, 14.5f, OvBrick),
            new(5, 2.4f, 11, 11, 6.8f, 11.3f, OvSoot),
            new(5, 2.4f, 11.3f, 5.2f, 6.8f, 14.3f, OvSoot),
            new(10.8f, 2.4f, 11.3f, 11, 6.8f, 14.3f, OvSoot),
            new(5.2f, 2.4f, 11.3f, 10.8f, 3.4f, 14.2f, BlockRegistry.TileAsh),
            // Ziegelrand mit Eisenkante
            new(0.8f, 9, 0.8f, 15.2f, 11.2f, 2.4f, OvBrick),
            new(0.8f, 9, 13.6f, 15.2f, 11.2f, 15.2f, OvBrick),
            new(0.8f, 9, 2.4f, 2.4f, 11.2f, 13.6f, OvBrick),
            new(13.6f, 9, 2.4f, 15.2f, 11.2f, 13.6f, OvBrick),
            new(0.5f, 11.2f, 0.5f, 15.5f, 12, 2.6f, OvPlate),
            new(0.5f, 11.2f, 13.4f, 15.5f, 12, 15.5f, OvPlate),
            new(0.5f, 11.2f, 2.6f, 2.6f, 12, 13.4f, OvPlate),
            new(13.4f, 11.2f, 2.6f, 15.5f, 12, 13.4f, OvPlate),
            // Zange am rechten Rand
            new(15.3f, 4.4f, 5.6f, 15.9f, 11.2f, 6.4f, OvIron),
            new(15.3f, 4.4f, 7.6f, 15.9f, 11.2f, 8.4f, OvIron),
            new(15.4f, 7, 5.6f, 16, 7.8f, 8.4f, OvPlate),
        };
        if (lit) list.Add(new(6, 3.4f, 11.4f, 10, 4.2f, 13.6f, OvGlow));
        Arch(list, 3, 2.4f, 5.6f, 14.5f, 15.1f, OvArch, OvStone);
        list.Add(new(4.6f, 7.7f, 14.5f, 11.4f, 9, 14.6f, OvStreak)); // Ruß über der Öffnung
        // Kohlen auf dem Bett
        list.Add(new(4.2f, ForgeBed, 4.4f, 6.8f, 11.2f, 6.8f, lit ? OvGlow : OvCoal));
        list.Add(new(8.6f, ForgeBed, 5.2f, 11.4f, 11, 7.8f, OvCoal));
        list.Add(new(6, ForgeBed, 8.4f, 9.2f, 11.5f, 11.2f, lit ? OvGlow : OvCoal));
        list.Add(new(10, ForgeBed, 9.4f, 12.2f, 10.9f, 11.6f, lit ? OvGlow : OvCoal));
        list.Add(new(3.6f, ForgeBed, 9, 5.6f, 10.8f, 11, OvCoal));
        return list;
    }

    /// <summary>Windwand mit Düse auf der Seite des Blasebalgs (hier Süden, danach gedreht) und das Rohr, in das seine Düse bläst.</summary>
    private static ModelBox[] ForgeWindWall() =>
    [
        new(2.6f, 12, 13.2f, 13.4f, 14.2f, 15.4f, OvBrick),
        new(4.6f, 14.2f, 13.4f, 11.4f, 15.6f, 15.2f, OvBrick),
        new(4.2f, 15.6f, 13.2f, 11.8f, 16, 15.4f, OvPlate),
        new(6.8f, 10.2f, 11.2f, 9.2f, 11.8f, 13.2f, OvIron),
        new(6.4f, 0.6f, 14.4f, 9.6f, 3.4f, 16, OvIron),
    ];

    // ---------------- Zementierkiste ----------------

    /// <summary>
    /// Zementierkiste: eine Truhe aus Quadern mit schwerem Deckel, rundum mit Lehm verstrichen, von Eisenbändern gehalten. Glüht sie,
    /// leuchten Fuge und Risse.
    /// </summary>
    private static IReadOnlyList<ModelBox> CementChest(bool lit)
    {
        var list = new List<ModelBox>
        {
            new(0.4f, 0, 1, 15.6f, 2, 15, OvFoot),
            new(1.6f, 2, 2.4f, 14.4f, 10.4f, 13.6f, OvStone),
            new(0.9f, 2, 1.7f, 3, 10.4f, 3.8f, OvStone),
            new(13, 2, 1.7f, 15.1f, 10.4f, 3.8f, OvStone),
            new(0.9f, 2, 12.2f, 3, 10.4f, 14.3f, OvStone),
            new(13, 2, 12.2f, 15.1f, 10.4f, 14.3f, OvStone),
            new(1.2f, 10.4f, 2, 14.8f, 11.4f, 14, lit ? OvGlow : OvClay), // Lehmfuge
            new(0.6f, 11.4f, 1.4f, 15.4f, 13.6f, 14.6f, OvStone),
            new(2.6f, 13.6f, 3.2f, 13.4f, 14.6f, 12.8f, OvStone),
            // Ringgriff vorn
            new(6, 7.4f, 13.6f, 7.2f, 8.6f, 14.4f, OvPlate),
            new(8.8f, 7.4f, 13.6f, 10, 8.6f, 14.4f, OvPlate),
            new(6.2f, 5.4f, 14.2f, 7, 7.8f, 14.8f, OvIron),
            new(9, 5.4f, 14.2f, 9.8f, 7.8f, 14.8f, OvIron),
            new(6.2f, 4.6f, 14.2f, 9.8f, 5.4f, 14.8f, OvIron),
        };
        foreach (float x in (float[])[3.4f, 11])
        {
            list.Add(new(x, 13, 1.1f, x + 1.6f, 14, 14.9f, OvIron));
            list.Add(new(x, 14, 3, x + 1.6f, 15, 13, OvIron));
            list.Add(new(x, 8.4f, 14.6f, x + 1.6f, 13, 15, OvIron));
            list.Add(new(x, 8.4f, 1, x + 1.6f, 13, 1.4f, OvIron));
            list.Add(new(x + 0.4f, 9, 15, x + 1.2f, 9.8f, 15.3f, OvPlate));
        }
        if (!lit) return list;
        list.Add(new(4.6f, 2.6f, 13.6f, 5.1f, 7, 13.8f, OvGlow));
        list.Add(new(5.1f, 6.2f, 13.6f, 5.9f, 6.8f, 13.8f, OvGlow));
        list.Add(new(11.4f, 5.2f, 13.6f, 11.9f, 10.4f, 13.8f, OvGlow));
        list.Add(new(1.4f, 3.6f, 6.6f, 1.6f, 10.4f, 7.2f, OvGlow));
        list.Add(new(14.4f, 3, 8.8f, 14.6f, 8, 9.4f, OvGlow));
        list.Add(new(7.4f, 4, 2.2f, 8, 10.4f, 2.4f, OvGlow));
        return list;
    }

    // ---------------- Öfen mit Vertiefungen (volle Blöcke) ----------------

    /// <summary>Volle Blöcke, die der Flächenbau als eigenes Modell zeichnet: Türen, Abstich und Herde mit Vertiefungen.</summary>
    public static bool IsOvenFront(ushort id) => id is BlockIds.CokeOvenDoor or BlockIds.CokeOvenDoorLit or Content.OreIds.OpenHatch or Content.OreIds.OpenHatchLit or BlockIds.TapHole or BlockIds.FineryForge
        or BlockIds.FineryForgeLit or BlockIds.FurnaceHatch or BlockIds.BlastHearth or BlockIds.BlastHearthLit;

    /// <summary>Mauern, die als Teil eines Ofens Sockel, Anker und Krone bekommen.</summary>
    public static bool IsOvenMasonry(ushort id) => Content.OreIds.IsFurnaceWall(id);

    /// <summary>Modelle, die sich nach den Nachbarn richten (Windwand der Esse, Krone des obersten Kamins).</summary>
    public static bool HasOvenContext(ushort id) => id is BlockIds.Forge or BlockIds.ForgeLit or BlockIds.BloomeryChimney || IsStill(id);

    /// <summary>Was an den Nachbarn steht: so wählt der Flächenbau die Fassung eines Ofenblocks.</summary>
    [Flags]
    private enum Around
    {
        None = 0,
        /// <summary>der Herd oder die Kiste daneben brennt</summary>
        Lit = 1,
        /// <summary>Teil eines vollständigen Ofens: Reifen und Sockel laufen weiter</summary>
        Built = 2,
        /// <summary>vor dem Abstich ist Platz für die Rinne</summary>
        Channel = 4,
        /// <summary>ein Gebläse bläst hinein (an der Rückseite)</summary>
        Blower = 8,
    }

    private static readonly Dictionary<(ushort, int, Around), IReadOnlyList<ModelBox>> FacadeCache = new();

    private static readonly (int X, int Z)[] Sides = [(0, 1), (-1, 0), (0, -1), (1, 0)];

    /// <summary>Um wie viel ein nach Süden gebautes Stück zu drehen ist, damit es nach (x, z) zeigt (wie <see cref="TurnBoxes"/>).</summary>
    private static int FacingOf(int x, int z) => z == 1 ? 0 : x == -1 ? 1 : z == -1 ? 2 : 3;

    /// <summary>
    /// Modell eines Ofenblocks mit Vertiefungen, oder null. <paramref name="at"/> liest die Nachbarn (relativ zum Block); ohne sie (als
    /// Gegenstand) zeigt die Vorderseite nach Süden.
    /// </summary>
    public static IReadOnlyList<ModelBox>? OvenFacade(ushort id, Func<int, int, int, ushort>? at)
    {
        if (!IsOvenFront(id)) return null;
        var (facing, around) = at is null ? (0, Around.None) : FrontAround(id, at);
        lock (Lock)
        {
            if (FacadeCache.TryGetValue((id, facing, around), out var cached)) return cached;
            var built = Separate(TurnBoxes(facing, BuildFront(id, around)));
            FacadeCache[(id, facing, around)] = built;
            return built;
        }
    }

    private static (int Facing, Around Around) FrontAround(ushort id, Func<int, int, int, ushort> at)
    {
        switch (id)
        {
            case BlockIds.CokeOvenDoor or BlockIds.CokeOvenDoorLit or Content.OreIds.OpenHatch or Content.OreIds.OpenHatchLit:
            {
                // Klappe im Bienenkorbofen: Innen liegt darunter ein Bodenrost, die Klappe zeigt von ihm weg
                foreach (var (x, z) in Sides)
                    if (Gratings.Is(at(x, -1, z))) return (FacingOf(-x, -z), Around.Built);
                // die hohle Mitte hinter der Tür: die Tür zeigt von ihr weg
                foreach (var (x, z) in Sides)
                    if (at(x, 0, z) == BlockIds.Air && CokeCube(at, x, 0, z)) return (FacingOf(-x, -z), Around.Built);
                foreach (var (x, z) in Sides)
                    if (at(x, 0, z) == BlockIds.Air) return (FacingOf(x, z), Around.None);
                return (0, Around.None);
            }
            case BlockIds.TapHole:
                foreach (var (x, z) in Sides)
                {
                    ushort hearth = at(x, 0, z);
                    if (hearth is not (BlockIds.BlastHearth or BlockIds.BlastHearthLit)) continue;
                    var around = hearth == BlockIds.BlastHearthLit ? Around.Lit : Around.None;
                    if (BlastShaft(at, x, 0, z)) around |= Around.Built;
                    if (at(-x, 0, -z) == BlockIds.Air && BlockRegistry.Get(at(-x, -1, -z)).Solid) around |= Around.Channel;
                    return (FacingOf(-x, -z), around);
                }
                return (0, Around.None);
            case BlockIds.FurnaceHatch:
                foreach (var (x, z) in Sides)
                {
                    ushort core = at(x, 0, z);
                    if (core is not (BlockIds.CementationFurnace or BlockIds.CementationFurnaceLit)) continue;
                    var around = core == BlockIds.CementationFurnaceLit ? Around.Lit : Around.None;
                    if (CementClosed(at, x, 0, z)) around |= Around.Built;
                    return (FacingOf(-x, -z), around);
                }
                return (0, Around.None);
            default: // Herde: das Gebläse kommt an die Rückseite
            {
                var built = id is BlockIds.BlastHearth or BlockIds.BlastHearthLit && BlastShaft(at, 0, 0, 0) ? Around.Built : Around.None;
                foreach (var (x, z) in Sides)
                {
                    ushort blower = at(x, 0, z);
                    if (!Mechanics.IsBlower(blower)) continue;
                    var (dx, _, dz) = PowerNet.Dirs[PowerNet.FacingDir(Facings.Of(blower))];
                    if (dx == -x && dz == -z) return (FacingOf(-x, -z), built | Around.Blower);
                }
                return (0, built);
            }
        }
    }

    private static List<ModelBox> BuildFront(ushort id, Around around)
    {
        var list = new List<ModelBox>();
        switch (id)
        {
            case BlockIds.CokeOvenDoor or BlockIds.CokeOvenDoorLit or Content.OreIds.OpenHatch or Content.OreIds.OpenHatchLit:
                CokeDoor(list, id is BlockIds.CokeOvenDoorLit or Content.OreIds.OpenHatchLit, around, open: BeehiveKiln.IsOpenHatch(id));
                break;
            case BlockIds.TapHole:
                Tap(list, around);
                break;
            case BlockIds.FurnaceHatch:
                Hatch(list, around);
                break;
            case BlockIds.FineryForge or BlockIds.FineryForgeLit:
                Finery(list, id == BlockIds.FineryForgeLit, around);
                break;
            default:
                Hearth(list, id == BlockIds.BlastHearthLit, around);
                break;
        }
        return list;
    }

    /// <summary>Voller Block mit einer Nische in der Südseite, ihr Grund mit <paramref name="lining"/> ausgekleidet.</summary>
    private static void Niche(List<ModelBox> list, float x0, float x1, float y0, float y1, float depth, int tile, int lining, float height = 16)
    {
        list.Add(new(0, 0, 0, x0, height, 16, tile));
        list.Add(new(x1, 0, 0, 16, height, 16, tile));
        if (y0 > 0) list.Add(new(x0, 0, 0, x1, y0, 16, tile));
        if (y1 < height) list.Add(new(x0, y1, 0, x1, height, 16, tile));
        list.Add(new(x0, y0, 0, x1, y1, 16 - depth, tile));
        list.Add(new(x0, y0, 16 - depth, x1, y1, 16 - depth + 0.2f, lining));
    }

    /// <summary>Koksofentür: Bogen aus rußigen Feuerziegeln, darin zurückgesetzt die Eisentür mit Bändern, Riegel und Zugschlitzen.</summary>
    private static void CokeDoor(List<ModelBox> list, bool lit, Around around, bool open = false)
    {
        Niche(list, 3, 13, 1.5f, 13, 3, OvFire, lit ? OvGlow : OvSoot);
        list.Add(new(3, 11, 13.2f, 4.8f, 13, 16, OvFireSoot));
        list.Add(new(11.2f, 11, 13.2f, 13, 13, 16, OvFireSoot));
        list.Add(new(1.2f, 1.5f, 16, 3, 10, 17, OvArch));
        list.Add(new(13, 1.5f, 16, 14.8f, 10, 17, OvArch));
        list.Add(new(1.8f, 10, 16, 4.6f, 12.4f, 17, OvArch));
        list.Add(new(11.4f, 10, 16, 14.2f, 12.4f, 17, OvArch));
        list.Add(new(4.6f, 11.8f, 16, 11.4f, 14, 17, OvArch));
        list.Add(new(7, 11.4f, 16.2f, 9, 14.6f, 17.4f, OvStone));
        // Rußfahne über dem Bogen
        list.Add(new(2, 12.4f, 16, 4.6f, 16, 16.2f, OvStreak));
        list.Add(new(4.6f, 14, 16, 11.4f, 16, 16.2f, OvStreak));
        list.Add(new(11.4f, 12.4f, 16, 14, 15.4f, 16.2f, OvStreak));
        list.Add(new(2, 0.3f, 16, 14, 1.5f, 17.4f, OvPlate)); // Sims
        if (open) // die Eisentür steht an ihrer Angel nach vorn offen
        {
            list.Add(new(1.6f, 1.9f, 16, 2.8f, 11, 24.8f, OvPlate));
            list.Add(new(1.6f, 11, 17.3f, 2.8f, 12.4f, 23.5f, OvPlate));
            foreach (float y in (float[])[3.4f, 8.6f]) list.Add(new(1, y, 16, 1.6f, y + 1.3f, 23.6f, OvIron));
            return;
        }
        list.Add(new(3.6f, 1.9f, 13.4f, 12.4f, 11, 14.6f, OvPlate));
        list.Add(new(4.9f, 11, 13.4f, 11.1f, 12.4f, 14.6f, OvPlate));
        foreach (float y in (float[])[3.4f, 8.6f])
        {
            list.Add(new(3, y, 14.6f, 10.6f, y + 1.3f, 15.2f, OvIron));
            list.Add(new(2.2f, y - 0.5f, 14.6f, 3.4f, y + 1.8f, 15.9f, OvIron));
        }
        list.Add(new(9.4f, 6, 14.6f, 12.8f, 7.2f, 15.3f, OvIron));
        list.Add(new(10.2f, 5.2f, 15.3f, 11, 8, 16.1f, OvIron));
        for (int i = 0; i < 3; i++) list.Add(new(4.6f + i * 1.6f, 5.4f, 14.6f, 5.4f + i * 1.6f, 8, 14.75f, lit ? OvGlow : OvSoot));
        if ((around & Around.Built) != 0) list.Add(new(0, 14.4f, 16, 16, 15.8f, 16.6f, OvIron));
    }

    /// <summary>Abstich: niedriger Bogen mit Lehmpfropf; brennt der Herd, läuft das Eisen heraus in die Sandrinne.</summary>
    private static void Tap(List<ModelBox> list, Around around)
    {
        bool lit = (around & Around.Lit) != 0;
        Niche(list, 5, 11, 1.6f, 8.6f, 3.5f, OvFire, lit ? OvMolten : OvSoot);
        list.Add(new(5, 1.6f, 12.7f, 5.2f, 8.6f, 16, OvSoot));
        list.Add(new(10.8f, 1.6f, 12.7f, 11, 8.6f, 16, OvSoot));
        list.Add(new(5.2f, 6.8f, 13, 6.2f, 8.6f, 16, OvFireSoot));
        list.Add(new(9.8f, 6.8f, 13, 10.8f, 8.6f, 16, OvFireSoot));
        Arch(list, 3, 1.6f, 6.4f, 16, 17, OvArch, OvStone, 1.6f);
        list.Add(new(6, 0.9f, 14.5f, 10, 1.9f, 17.5f, OvPlate)); // Schnauze
        if (lit)
        {
            list.Add(new(6.6f, 1.9f, 12.7f, 9.4f, 2.9f, 16.2f, OvMolten));
            list.Add(new(7, 1.9f, 16.2f, 9, 2.4f, 17.6f, OvMolten));
        }
        else
        {
            list.Add(new(6.2f, 1.9f, 13, 9.8f, 5.6f, 15.2f, OvClay));
            list.Add(new(7, 5.6f, 13, 9, 6.4f, 14.8f, OvClay));
        }
        list.Add(new(4, 9.4f, 16, 12, 11.4f, 16.2f, OvStreak));
        list.Add(new(5.2f, 11.4f, 16, 10.8f, 13, 16.2f, OvStreak));
        if ((around & Around.Built) != 0)
        {
            list.Add(new(0, 0, 16, 3.2f, 3, 16.8f, OvFoot));
            list.Add(new(12.8f, 0, 16, 16, 3, 16.8f, OvFoot));
            list.Add(new(0, 13, 16, 16, 14.4f, 16.6f, OvIron));
        }
        if ((around & Around.Channel) == 0) return;
        list.Add(new(4.4f, 0, 16, 6, 1.7f, 28, OvSand));
        list.Add(new(10, 0, 16, 11.6f, 1.7f, 28, OvSand));
        list.Add(new(6, 0, 16, 10, 0.5f, 28, OvSand));
        list.Add(new(6, 0.5f, 26.8f, 10, 1.4f, 28, OvSand));
        if (!lit) return;
        list.Add(new(6.3f, 0.5f, 16, 9.7f, 1, 26.8f, OvMolten));
        list.Add(new(7.2f, 1, 17.2f, 8.8f, 2.2f, 18.2f, OvMolten));
    }

    /// <summary>Ofenklappe in der Feuerziegelmauer: Bogen, Eisentür mit Bändern, Griff und Guckloch.</summary>
    private static void Hatch(List<ModelBox> list, Around around)
    {
        bool lit = (around & Around.Lit) != 0;
        Niche(list, 3, 13, 2, 13, 2, BlockRegistry.TileFireBrickWall, lit ? OvGlow : OvSoot);
        list.Add(new(3, 11, 14.2f, 4.8f, 13, 16, OvFire));
        list.Add(new(11.2f, 11, 14.2f, 13, 13, 16, OvFire));
        Arch(list, 5, 2, 10.4f, 16, 16.5f, OvArch, OvStone, 1.4f);
        list.Add(new(3.4f, 12.8f, 16, 12.6f, 15.6f, 16.1f, OvStreak)); // Ruß über der Klappe
        list.Add(new(1.8f, 0.8f, 16, 14.2f, 2, 17, OvStone));
        list.Add(new(3.5f, 2.3f, 14.2f, 12.5f, 11, 15.2f, OvPlate));
        list.Add(new(4.9f, 11, 14.2f, 11.1f, 12.4f, 15.2f, OvPlate));
        foreach (float y in (float[])[3.8f, 9])
        {
            list.Add(new(3, y, 15.2f, 10.8f, y + 1.2f, 15.7f, OvIron));
            list.Add(new(2.4f, y - 0.5f, 15, 3.6f, y + 1.7f, 16.2f, OvIron));
        }
        list.Add(new(10.6f, 5.6f, 15.2f, 11.6f, 8.6f, 16.6f, OvIron));
        list.Add(new(5.8f, 6, 15.2f, 9.2f, 8.4f, 15.5f, OvIron));
        list.Add(new(6.4f, 6.6f, 15.5f, 8.6f, 7.8f, 15.65f, lit ? OvGlow : OvSoot));
        if ((around & Around.Built) != 0)
        {
            list.Add(new(0, 0, 16, 16, 2, 16.8f, OvFoot));
            list.Add(new(0, 13.6f, 16, 16, 15, 16.6f, OvIron));
        }
    }

    /// <summary>Frischherd: gemauerter Herd mit Eisenplatten und Winkeleisen, oben die Mulde mit Kohle und Luppe, vorn das Schlackenloch.</summary>
    private static void Finery(List<ModelBox> list, bool lit, Around around)
    {
        Niche(list, 5.6f, 10.4f, 1.8f, 6.2f, 2.5f, OvFire, lit ? OvGlow : OvSoot, height: 12);
        list.Add(new(5.6f, 5.2f, 13.5f, 6.6f, 6.2f, 16, OvFireSoot));
        list.Add(new(9.4f, 5.2f, 13.5f, 10.4f, 6.2f, 16, OvFireSoot));
        Arch(list, 2.4f, 1.4f, 4.6f, 16, 16.7f, OvArch, OvStone, 1.3f);
        // Zacken aus Gusseisen: genietete Platten auf den drei anderen Seiten
        list.Add(new(-0.3f, 3, 3, 0, 10.6f, 13, OvPlate));
        list.Add(new(16, 3, 3, 16.3f, 10.6f, 13, OvPlate));
        list.Add(new(3, 3, -0.3f, 13, 10.6f, 0, OvPlate));
        foreach (float y in (float[])[3.6f, 9.2f])
        foreach (float a in (float[])[3.6f, 7.6f, 11.6f])
        {
            list.Add(new(-0.55f, y, a, -0.3f, y + 0.8f, a + 0.8f, OvIron));
            list.Add(new(16.3f, y, a, 16.55f, y + 0.8f, a + 0.8f, OvIron));
        }
        list.Add(new(6.6f, 1.8f, 14, 9.4f, 2.6f, 16.8f, OvSlag));
        list.Add(new(7.2f, 0, 16, 8.8f, 2, 16.6f, OvSlag));
        list.Add(new(-0.4f, 0, -0.4f, 16.4f, 1.4f, 16.4f, OvFoot));
        list.Add(new(0, 12, 0, 2.6f, 15.2f, 16, OvFire));
        list.Add(new(13.4f, 12, 0, 16, 15.2f, 16, OvFire));
        list.Add(new(2.6f, 12, 0, 13.4f, 15.2f, 2.6f, OvFire));
        list.Add(new(2.6f, 12, 13.4f, 13.4f, 15.2f, 16, OvFire));
        list.Add(new(-0.4f, 15.2f, -0.4f, 3, 16.2f, 16.4f, OvPlate));
        list.Add(new(13, 15.2f, -0.4f, 16.4f, 16.2f, 16.4f, OvPlate));
        list.Add(new(3, 15.2f, -0.4f, 13, 16.2f, 3, OvPlate));
        list.Add(new(3, 15.2f, 13, 13, 16.2f, 16.4f, OvPlate));
        foreach (float x in (float[])[-0.4f, 14.8f])
        foreach (float z in (float[])[16, -0.4f])
            list.Add(new(x, 1.4f, z, x + 1.6f, 15.2f, z + 0.4f, OvIron));
        foreach (float x in (float[])[-0.4f, 16])
        foreach (float z in (float[])[14.8f, -0.4f])
            list.Add(new(x, 1.4f, z, x + 0.4f, 15.2f, z + 1.6f, OvIron));
        list.Add(new(2.6f, 12, 2.6f, 13.4f, 12.8f, 13.4f, OvFire, TopTile: lit ? BlockRegistry.TileForgeLit : BlockRegistry.TileForgeTop));
        list.Add(new(3.6f, 12.8f, 3.8f, 6.2f, 14, 6.4f, OvCoal));
        list.Add(new(9.4f, 12.8f, 9, 12.2f, 13.9f, 11.6f, lit ? OvGlow : OvCoal));
        list.Add(new(3.8f, 12.8f, 9.4f, 6, 13.6f, 12, lit ? OvGlow : OvCoal));
        list.Add(new(9.6f, 12.8f, 4, 11.8f, 13.4f, 6.2f, OvCoal));
        if (lit)
        {
            list.Add(new(6.4f, 12.8f, 6.4f, 9.8f, 14.4f, 9.6f, OvMolten));
            list.Add(new(7.2f, 14.4f, 7.2f, 9, 15, 8.8f, OvMolten));
        }
        else list.Add(new(6.4f, 12.8f, 6.4f, 9.8f, 14, 9.6f, OvSlag));
        if ((around & Around.Blower) == 0) return;
        list.Add(new(6.9f, 12.6f, 1.6f, 9.1f, 14.2f, 6, OvCopperDark));
        TuyereCollar(list);
    }

    /// <summary>Hochofen-Herd: dickwandiger Tiegel aus Feuerziegeln mit zwei Reifen, darin Erz und Koks, glühend die Schmelze.</summary>
    private static void Hearth(List<ModelBox> list, bool lit, Around around)
    {
        list.Add(new(0, 0, 0, 16, 10, 16, OvFire));
        list.Add(new(0, 10, 0, 3, 15.4f, 16, OvFire));
        list.Add(new(13, 10, 0, 16, 15.4f, 16, OvFire));
        list.Add(new(3, 10, 0, 13, 15.4f, 3, OvFire));
        list.Add(new(3, 10, 13, 13, 15.4f, 16, OvFire));
        list.Add(new(-0.2f, 15.4f, -0.2f, 3, 16.2f, 16.2f, OvPlate));
        list.Add(new(13, 15.4f, -0.2f, 16.2f, 16.2f, 16.2f, OvPlate));
        list.Add(new(3, 15.4f, -0.2f, 13, 16.2f, 3, OvPlate));
        list.Add(new(3, 15.4f, 13, 13, 16.2f, 16.2f, OvPlate));
        foreach (float y in (around & Around.Built) != 0 ? [] : (float[])[2, 11.6f])
        {
            list.Add(new(-0.4f, y, 16, 16.4f, y + 1.4f, 16.4f, OvIron));
            list.Add(new(-0.4f, y, -0.4f, 16.4f, y + 1.4f, 0, OvIron));
            list.Add(new(-0.4f, y, 0, 0, y + 1.4f, 16, OvIron));
            list.Add(new(16, y, 0, 16.4f, y + 1.4f, 16, OvIron));
        }
        list.Add(new(3, 10, 3, 13, 11, 13, OvFire, TopTile: lit ? OvMolten : OvCoal));
        list.Add(new(3.8f, 11, 4, 7, 12.6f, 7, lit ? OvGlow : OvCoal));
        list.Add(new(8.8f, 11, 8.4f, 12, 12.2f, 11.4f, lit ? OvGlow : OvSlag));
        list.Add(new(4.4f, 11, 9, 6.6f, 12, 12, OvCoal));
        list.Add(new(9.4f, 11, 4.2f, 11.6f, 11.8f, 6.2f, lit ? OvGlow : OvCoal));
        if ((around & Around.Blower) != 0) TuyereCollar(list);
    }

    /// <summary>Eisenring an der Rückseite, in den die Düse des Gebläses taucht.</summary>
    private static void TuyereCollar(List<ModelBox> list)
    {
        list.Add(new(5, 3.2f, -0.6f, 11, 4.4f, 0, OvIron));
        list.Add(new(5, 8, -0.6f, 11, 9.2f, 0, OvIron));
        list.Add(new(5, 4.4f, -0.6f, 6.2f, 8, 0, OvIron));
        list.Add(new(9.8f, 4.4f, -0.6f, 11, 8, 0, OvIron));
    }

    // ---------------- Modelle nach den Nachbarn ----------------

    /// <summary>Esse und Kamin in ihrer Umgebung, oder null, wenn das Grundmodell gilt.</summary>
    public static IReadOnlyList<ModelBox>? OvenContext(ushort id, Func<int, int, int, ushort> at)
    {
        if (id == BlockIds.BloomeryChimney)
            return at(0, 1, 0) == BlockIds.BloomeryChimney ? Separate(Chimney(cap: false)) : null;
        if (IsStill(id)) return StillOnRange(id, at(0, -1, 0)); // Destille auf dem Kochherd (Models.Drinks.cs)
        if (id is not (BlockIds.Forge or BlockIds.ForgeLit)) return null;
        foreach (var (x, z) in Sides)
        {
            ushort b = at(x, 0, z);
            if (!World.Metalwork.IsBellows(b)) continue;
            var (dx, _, dz) = PowerNet.Dirs[PowerNet.FacingDir(Facings.Of(b))];
            if (dx != -x || dz != -z) continue;
            return Separate([.. Forge(id == BlockIds.ForgeLit), .. TurnBoxes(FacingOf(x, z), ForgeWindWall())]);
        }
        return null;
    }

    // ---------------- Gemauerte Öfen ----------------

    /// <summary>
    /// Was eine Mauer als Teil eines Ofens zusätzlich trägt (Sockel, Winkeleisen, Zuganker, Gesims, Krone, Schornstein), oder null.
    /// Die Mauer selbst zeichnet der Flächenbau wie immer.
    /// </summary>
    public static IReadOnlyList<ModelBox>? OvenDressing(ushort id, Func<int, int, int, ushort> at)
    {
        List<ModelBox> list = [];
        if (IsOvenMasonry(id))
        {
            if (CokeOvenPart(at) is { } coke) DressCoke(list, coke, at);
            else if (BlastPart(at) is { } blast) DressBlast(list, blast, at);
            else if (CementPart(at) is { } part) DressCement(list, part, at);
        }
        return list.Count == 0 ? null : Separate(list);
    }

    private static bool CokeCube(Func<int, int, int, ushort> at, int cx, int cy, int cz)
    {
        int doors = 0;
        for (int dy = -1; dy <= 1; dy++)
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
        {
            if (dx == 0 && dy == 0 && dz == 0) continue;
            ushort b = at(cx + dx, cy + dy, cz + dz);
            if (Content.OreIds.IsFurnaceWall(b)) continue;
            if (b is BlockIds.CokeOvenDoor or BlockIds.CokeOvenDoorLit && dy == 0 && System.Math.Abs(dx) + System.Math.Abs(dz) == 1 && doors++ == 0)
                continue;
            return false;
        }
        return doors == 1;
    }

    /// <summary>Gehört die Mauer zu einem vollständigen Koksofen? Dann ihre Lage zur hohlen Mitte.</summary>
    private static (int X, int Y, int Z)? CokeOvenPart(Func<int, int, int, ushort> at)
    {
        for (int y = -1; y <= 1; y++)
        for (int z = -1; z <= 1; z++)
        for (int x = -1; x <= 1; x++)
            if ((x != 0 || y != 0 || z != 0) && at(x, y, z) == BlockIds.Air && CokeCube(at, x, y, z))
                return (-x, -y, -z);
        return null;
    }

    /// <summary>Steht über dem Herd bei (hx, hy, hz) der gemauerte Schacht? Die unterste Lage (Abstich, Gebläse) zählt hier nicht.</summary>
    private static bool BlastShaft(Func<int, int, int, ushort> at, int hx, int hy, int hz)
    {
        for (int dy = 1; dy <= 2; dy++)
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
        {
            ushort b = at(hx + dx, hy + dy, hz + dz);
            if (dx == 0 && dz == 0 ? b != BlockIds.Air : !Content.OreIds.IsFurnaceWall(b)) return false;
        }
        return true;
    }

    private static (int X, int Y, int Z)? BlastPart(Func<int, int, int, ushort> at)
    {
        for (int y = 0; y <= 2; y++)
        for (int z = -1; z <= 1; z++)
        for (int x = -1; x <= 1; x++)
            if ((x != 0 || z != 0) && at(-x, -y, -z) is BlockIds.BlastHearth or BlockIds.BlastHearthLit && BlastShaft(at, -x, -y, -z))
                return (x, y, z);
        return null;
    }

    private static bool CementClosed(Func<int, int, int, ushort> at, int cx, int cy, int cz)
    {
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
        {
            if (!Content.OreIds.IsFurnaceWall(at(cx + dx, cy + 1, cz + dz))) return false;
            if (dx == 0 && dz == 0) continue;
            ushort b = at(cx + dx, cy, cz + dz);
            if (!Content.OreIds.IsFurnaceWall(b) && !((dx == 0 || dz == 0) && b == BlockIds.FurnaceHatch)) return false;
        }
        return true;
    }

    private static (int X, int Y, int Z)? CementPart(Func<int, int, int, ushort> at)
    {
        for (int y = 0; y <= 1; y++)
        for (int z = -1; z <= 1; z++)
        for (int x = -1; x <= 1; x++)
            if ((x != 0 || y != 0 || z != 0) && at(-x, -y, -z) is BlockIds.CementationFurnace or BlockIds.CementationFurnaceLit
                && CementClosed(at, -x, -y, -z))
                return (x, y, z);
        return null;
    }

    /// <summary>
    /// Die freien Außenseiten einer Mauer an Stelle <paramref name="r"/> ihres Ofens: <paramref name="side"/> baut die Teile für eine
    /// Seite nach Süden (s = +1: die Ecke des Ofens liegt bei x 16, −1: bei x 0, 0: Seitenmitte), danach wird gedreht.
    /// </summary>
    private static void OuterSides(List<ModelBox> list, (int X, int Y, int Z) r, Func<int, int, int, ushort> at, Action<List<ModelBox>, int> side)
    {
        foreach (var (x, z) in Sides)
        {
            if (r.X * x + r.Z * z != 1 || BlockRegistry.Hides(at(x, 0, z))) continue;
            int facing = FacingOf(x, z);
            var (tx, tz) = facing switch { 0 => (1, 0), 1 => (0, 1), 2 => (-1, 0), _ => (0, -1) };
            var face = new List<ModelBox>();
            side(face, r.X * tx + r.Z * tz);
            list.AddRange(TurnBoxes(facing, face));
        }
    }

    /// <summary>Leiste quer über eine Außenseite, an den Ecken um den Ofen herumgeführt.</summary>
    private static ModelBox Girdle(int s, float y0, float y1, float out_, int tile) =>
        new(s == -1 ? -out_ : 0, y0, 16, s == 1 ? 16 + out_ : 16, y1, 16 + out_, tile);

    /// <summary>Rußfahnen, die unter dem Gesims die Mauer herunterziehen.</summary>
    private static void SootStreaks(List<ModelBox> face, int s, float top)
    {
        const float seam = 1.6f;
        face.Add(new(0, top - seam, 16, 16, top, 16.2f, OvStreak));
        (float X0, float X1, float Length)[] tongues = s == 0
            ? [(1.6f, 2.8f, 4.4f), (2.8f, 4.6f, 7.6f), (4.6f, 5.6f, 4.4f), (9, 10.4f, 3.6f), (10.4f, 12.2f, 6.4f), (12.2f, 13.6f, 3.6f)]
            : [(3, 4.2f, 3.4f), (4.2f, 5.8f, 6), (5.8f, 7.4f, 3.4f), (9.4f, 12.4f, 2.8f)];
        foreach (var (x0, x1, length) in tongues) face.Add(new(x0, top - length, 16, x1, top - seam, 16.2f, OvStreak));
    }

    /// <summary>Winkeleisen an der Ofenecke.</summary>
    private static void Stave(List<ModelBox> face, int s, float y1 = 16)
    {
        if (s != 0) face.Add(new(s == 1 ? 14 : -0.9f, 0, 16, s == 1 ? 16.9f : 2, y1, 16.9f, OvIron));
    }

    /// <summary>Stufe auf einem Randblock des Dachs, zur Mitte hin.</summary>
    private static ModelBox Step((int X, int Y, int Z) r, float height, int tile)
    {
        float x0 = r.X == -1 ? 8 : 0, x1 = r.X == 1 ? 8 : 16, z0 = r.Z == -1 ? 8 : 0, z1 = r.Z == 1 ? 8 : 16;
        return new(x0, 16, z0, x1, 16 + (r.X != 0 && r.Z != 0 ? height * 0.55f : height), z1, tile);
    }

    /// <summary>Schacht eines gemauerten Schornsteins auf der Dachmitte.</summary>
    private static void Flue(List<ModelBox> list, float y0, float y1, int tile)
    {
        list.Add(new(5, y0, 5, 11, y1, 6.4f, tile, TopTile: OvClaySoot));
        list.Add(new(5, y0, 9.6f, 11, y1, 11, tile, TopTile: OvClaySoot));
        list.Add(new(5, y0, 6.4f, 6.4f, y1, 9.6f, tile, TopTile: OvClaySoot));
        list.Add(new(9.6f, y0, 6.4f, 11, y1, 9.6f, tile, TopTile: OvClaySoot));
        list.Add(new(6.4f, y0, 6.4f, 9.6f, y0 + 0.4f, 9.6f, OvSoot));
        float mid = y1 - 2.2f;
        list.Add(new(4.6f, mid, 11, 11.4f, mid + 1, 11.4f, OvIron));
        list.Add(new(4.6f, mid, 4.6f, 11.4f, mid + 1, 5, OvIron));
        list.Add(new(4.6f, mid, 5, 5, mid + 1, 11, OvIron));
        list.Add(new(11, mid, 5, 11.4f, mid + 1, 11, OvIron));
    }

    /// <summary>Koksofen: Bruchsteinfuß, Winkeleisen und Zuganker, Gesims, gestufte Haube mit Schornstein.</summary>
    private static void DressCoke(List<ModelBox> list, (int X, int Y, int Z) r, Func<int, int, int, ushort> at)
    {
        OuterSides(list, r, at, (face, s) =>
        {
            if (r.Y == -1) face.Add(Girdle(s, 0, 3, 0.8f, OvFoot));
            if (r.Y == 0) face.Add(Girdle(s, 14.4f, 15.8f, 0.6f, OvIron));
            if (r.Y == 0 && s == 0) face.Add(new(7, 14, 16.6f, 9, 16.2f, 17, OvPlate));
            if (r.Y == 1)
            {
                face.Add(Girdle(s, 14.4f, 16, 1.1f, OvFireSoot));
                SootStreaks(face, s, 14.4f);
            }
            Stave(face, s);
        });
        if (r.Y != 1 || BlockRegistry.Hides(at(0, 1, 0))) return;
        if (r.X != 0 || r.Z != 0)
        {
            list.Add(Step(r, 1.6f, OvFire));
            return;
        }
        list.Add(new(1, 16, 1, 15, 17.8f, 15, OvFire));
        list.Add(new(3, 17.8f, 3, 13, 19.4f, 13, OvFire));
        Flue(list, 19.4f, 29, OvFire);
    }

    /// <summary>Hochofen: Bruchsteinfuß, Winkeleisen, drei Reifen und oben die Gicht mit gemauertem Kranz um den Schacht.</summary>
    private static void DressBlast(List<ModelBox> list, (int X, int Y, int Z) r, Func<int, int, int, ushort> at)
    {
        OuterSides(list, r, at, (face, s) =>
        {
            float y = r.Y == 0 ? 13 : r.Y == 1 ? 7 : 1.6f;
            if (r.Y == 0) face.Add(Girdle(s, 0, 3, 0.8f, OvFoot));
            face.Add(Girdle(s, y, y + 1.4f, 0.6f, OvIron));
            if (s == 0)
                for (int i = 0; i < 3; i++) face.Add(new(2 + i * 5.4f, y + 0.3f, 16.6f, 3.2f + i * 5.4f, y + 1.1f, 16.95f, OvPlate));
            if (r.Y == 2)
            {
                face.Add(Girdle(s, 13.6f, 16, 1.1f, OvFireSoot));
                SootStreaks(face, s, 13.6f);
            }
            Stave(face, s);
        });
        if (r.Y != 2 || BlockRegistry.Hides(at(0, 1, 0))) return;
        // Kranz an der Innenkante, zum Schacht hin
        if (r.X == 0 || r.Z == 0)
        {
            var (x0, z0, x1, z1) = r.X == 1 ? (0f, 0f, 3f, 16f) : r.X == -1 ? (13f, 0f, 16f, 16f) : r.Z == 1 ? (0f, 0f, 16f, 3f) : (0f, 13f, 16f, 16f);
            list.Add(new(x0, 16, z0, x1, 19, z1, OvFireSoot));
            list.Add(new(x0, 19, z0, x1, 19.8f, z1, OvPlate));
            return;
        }
        float cx = r.X == 1 ? 0 : 13, cz = r.Z == 1 ? 0 : 13;
        list.Add(new(cx, 16, cz, cx + 3, 19, cz + 3, OvFireSoot));
        list.Add(new(cx, 19, cz, cx + 3, 19.8f, cz + 3, OvPlate));
    }

    /// <summary>Zementationsofen: Fuß, Winkeleisen und Anker an den Mauern, Gesims und Schornstein auf dem Dach.</summary>
    private static void DressCement(List<ModelBox> list, (int X, int Y, int Z) r, Func<int, int, int, ushort> at)
    {
        OuterSides(list, r, at, (face, s) =>
        {
            if (r.Y == 0)
            {
                face.Add(Girdle(s, 0, 2, 0.8f, OvFoot));
                face.Add(Girdle(s, 13.6f, 15, 0.6f, OvIron));
            }
            else face.Add(Girdle(s, 14, 16, 1.1f, OvStone));
            Stave(face, s);
        });
        if (r.Y != 1 || BlockRegistry.Hides(at(0, 1, 0))) return;
        if (r.X != 0 || r.Z != 0)
        {
            list.Add(Step(r, 1.4f, OvFire));
            return;
        }
        list.Add(new(3, 16, 3, 13, 18, 13, OvStone));
        Flue(list, 18, 26, OvFire);
    }

    // ---------------- Symbole ----------------

    /// <summary>Die Quader, aus denen das Symbol eines Ofens gezeichnet wird.</summary>
    internal static IReadOnlyList<ModelBox> OvenIconShape(ushort block) =>
        block == BlockIds.Still ? StillItem() : OvenFacade(block, null) ?? Block(block)!;

    /// <summary>Eine Ecke eines Quaders nach seinen Drehungen (Pixel).</summary>
    internal static (float X, float Y, float Z) RotatePoint(in ModelBox p, float x, float y, float z) => Rotate(p, x, y, z, normal: false);

    /// <summary>
    /// Trifft der Strahl den Quader? Dann Abstand, Kachel, Bildpunkt (0 bis 1 je Kachel, wie <see cref="EmitBox"/>) und Richtung der Fläche.
    /// </summary>
    internal static (float Distance, int Tile, float U, float V, (float X, float Y, float Z) Normal)? Hit(in ModelBox p,
        (float X, float Y, float Z) origin, (float X, float Y, float Z) direction)
    {
        // in den Rahmen des Quaders zurückdrehen: erst Z, dann Y, dann X, jeweils andersherum
        static (float X, float Y, float Z) Back(in ModelBox p, float x, float y, float z)
        {
            var (s, c) = SinCos(-p.RotZ);
            (x, y) = (x * c - y * s, x * s + y * c);
            (s, c) = SinCos(-p.RotY);
            (x, z) = (x * c + z * s, -x * s + z * c);
            (s, c) = SinCos(-p.RotX);
            (y, z) = (y * c - z * s, y * s + z * c);
            return (x, y, z);
        }
        var o = Back(p, origin.X - p.Ox, origin.Y - p.Oy, origin.Z - p.Oz);
        o = (o.X + p.Ox, o.Y + p.Oy, o.Z + p.Oz);
        var d = Back(p, direction.X, direction.Y, direction.Z);
        Span<float> from = [o.X, o.Y, o.Z];
        Span<float> way = [d.X, d.Y, d.Z];
        Span<float> lo = [p.X0, p.Y0, p.Z0];
        Span<float> hi = [p.X1, p.Y1, p.Z1];
        float enter = float.MinValue, leave = float.MaxValue;
        int axis = 0;
        for (int i = 0; i < 3; i++)
        {
            if (System.MathF.Abs(way[i]) < 1e-6f)
            {
                if (from[i] < lo[i] || from[i] > hi[i]) return null;
                continue;
            }
            float a = (lo[i] - from[i]) / way[i], b = (hi[i] - from[i]) / way[i];
            if (a > b) (a, b) = (b, a);
            if (a > enter) (enter, axis) = (a, i);
            leave = System.MathF.Min(leave, b);
        }
        if (enter > leave || enter < 0) return null;
        float x = o.X + d.X * enter, y = o.Y + d.Y * enter, z = o.Z + d.Z * enter;
        float dx = p.X1 - p.X0, dy = p.Y1 - p.Y0, dz = p.Z1 - p.Z0;
        int longAxis = dx >= dy && dx >= dz ? 0 : dy >= dz ? 1 : 2;
        int tile = axis == 1 && p.TopTile >= 0 ? p.TopTile : axis == longAxis && p.EndTile >= 0 ? p.EndTile : p.Tile;
        var (u, v) = FaceUv(p, axis, x, y, z);
        float sign = way[axis] > 0 ? -1 : 1;
        var normal = Rotate(p, axis == 0 ? sign : 0, axis == 1 ? sign : 0, axis == 2 ? sign : 0, normal: true);
        return (enter, tile, u, v, normal);
    }
}
