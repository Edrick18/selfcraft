using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Modelle der Gruppe „Denkendes Lager“ (<see cref="Cells"/>): in der Welt und als Gegenstand in der Hand. Das Laufwerk zeigt seine
/// Zellen mit Füllstand (<see cref="DriveContents"/>, der Inhalt kommt wie bei jedem Behälter vom Server), der Fertiger hat ein Portal,
/// das über seiner Werkplatte fährt; dieses zeichnet das Spiel selbst (<see cref="CrafterParts"/>).
/// </summary>
public static partial class Models
{
    /// <summary>Oberflächen der Gruppe; 1 ist auch die Kachel der Seiten (Splitter beim Abbauen).</summary>
    public const int ClDark = 0, ClShell = 1, ClCell = 2, ClLabel = 3, ClContacts = 4, ClLampOff = 5, ClLampOn = 6, ClLampFull = 7, ClScreenOff = 8,
        ClScreenOn = 9, ClVent = 10, ClGrid = 11, ClHazard = 12, ClRack = 13, ClHead = 14, ClKeys = 15, ClGrip = 16;

    private static int ClTile(int k) => Modern.Tile(ModernGroup.Cells, k);

    /// <summary>Diese Kacheln leuchten selbst (siehe <see cref="TileGlows"/>).</summary>
    private static bool CellsGlow(int tile) => (tile - ClTile(0)) is ClLampOn or ClLampFull or ClScreenOn;

    /// <summary>Form in der Welt; null zeichnet den Kasten des Blocks.</summary>
    private static IReadOnlyList<ModelBox>? CellsBlock(ushort id)
    {
        var l = new List<ModelBox>();
        if (Cells.IsDrive(id)) DriveBody(l, Modern.IsOn(id));
        else if (Cells.IsCrafter(id)) CrafterBody(l, Modern.IsOn(id));
        else return null;
        return StoveTurn(Facings.Of(id), l);
    }

    /// <summary>Form in der Hand und im Symbol; null nimmt bei Blöcken die Form in der Welt, bei Gegenständen ein Klötzchen.</summary>
    private static IReadOnlyList<ModelBox>? CellsItem(ushort id)
    {
        var l = new List<ModelBox>();
        if (id == ItemIds.StorageCell) CellItem(l);
        else if (id == ItemIds.HandTerminal) HandTerminalItem(l);
        else if (Cells.IsCrafter(id)) // mit dem Portal in der Mitte
        {
            CrafterBody(l, Modern.IsOn(id));
            var (gantry, carriage, head) = CrafterRig();
            l.AddRange([.. gantry, .. carriage, .. head]);
        }
        else return null;
        return l;
    }

    // ---------------- Laufwerk ----------------

    /// <summary>Unterkante der untersten Reihe, Abstand der Reihen und linke Kante der beiden Spalten (Blockpixel).</summary>
    private const float BayY = 2.5f, BayStep = 2.5f, BayW = 5.2f;
    private static readonly float[] BayX = [2.2f, 8.6f];

    /// <summary>
    /// Laufwerk: ein Schrank aus Blech auf Gummifüßen, vorn acht Schächte in zwei Spalten mit Führungen und Goldkontakten an der Rückwand,
    /// darüber Anzeige und Meldeglas, an den Seiten Lüftungsschlitze, hinten der Kabelanschluss.
    /// </summary>
    private static void DriveBody(List<ModelBox> l, bool on)
    {
        int shell = ClTile(ClShell), dark = ClTile(ClDark), vent = ClTile(ClVent);
        foreach (var (x, z) in new[] { (1.2f, 1.6f), (12.4f, 1.6f), (1.2f, 11.8f), (12.4f, 11.8f) })
            l.Add(new(x, 0, z, x + 2.4f, 1, z + 2.4f, Electrics.TileRubber));
        l.Add(new(0.8f, 1, 1.2f, 15.2f, 15, 8.6f, shell)); // hinterer Teil mit der Elektronik
        // Vorderer Rahmen um die Schächte
        l.Add(new(0.8f, 1, 8.6f, 2.2f, 15, 14.4f, shell));
        l.Add(new(13.8f, 1, 8.6f, 15.2f, 15, 14.4f, shell));
        l.Add(new(2.2f, 1, 8.6f, 13.8f, BayY - 0.3f, 14.4f, shell));
        l.Add(new(2.2f, BayY + 4 * BayStep, 8.6f, 13.8f, 15, 14.4f, shell));
        l.Add(new(7.4f, BayY - 0.3f, 8.6f, 8.6f, BayY + 4 * BayStep, 14.2f, dark));
        foreach (float x in BayX)
        {
            l.Add(new(x, BayY - 0.3f, 8.6f, x + BayW, BayY + 4 * BayStep, 8.9f, dark)); // Rückwand der Schächte
            for (int row = 0; row < 4; row++)
            {
                float y = BayY + row * BayStep;
                l.Add(new(x + 0.9f, y + 0.5f, 8.9f, x + BayW - 0.9f, y + 1.5f, 9.2f, ClTile(ClContacts)));
                if (row > 0) l.Add(new(x, y - 0.35f, 8.9f, x + BayW, y, 14, dark)); // Führung
            }
        }
        // Kopf: Deckel, Anzeige, Meldeglas
        l.Add(new(0.4f, 15, 0.8f, 15.6f, 15.8f, 14.8f, dark));
        l.Add(new(2.2f, 13, 14.4f, 9.4f, 14.7f, 14.7f, dark));
        l.Add(new(2.5f, 13.25f, 14.7f, 9.1f, 14.45f, 14.85f, ClTile(on ? ClScreenOn : ClScreenOff)));
        l.Add(new(10.2f, 13.1f, 14.4f, 13.8f, 14.6f, 14.7f, vent));
        DiscZ(l, 14.5f, 13.85f, 0.55f, 14.4f, 14.95f, StNickel);
        l.Add(new(14.2f, 13.55f, 14.8f, 14.8f, 14.15f, 15.05f, ClTile(on ? ClLampOn : ClLampOff)));
        // Seiten: Lüftung zwischen zwei Leisten, Schrauben an den Ecken
        foreach (bool right in (bool[])[false, true])
        {
            float a = right ? 15.2f : 0.4f, b = right ? 15.6f : 0.8f;
            l.Add(new(a, 4, 2.6f, b, 12, 7.6f, vent));
            foreach (float z in (float[])[1.7f, 7.7f]) l.Add(new(a, 3.4f, z, b, 12.6f, z + 0.8f, dark));
            foreach (float y in (float[])[2, 13.2f])
                foreach (float z in (float[])[9.4f, 13])
                    l.Add(new(right ? 15.2f : 0.55f, y, z, right ? 15.45f : 0.8f, y + 0.7f, z + 0.7f, StNickel));
        }
        CableEntry(l, 1.2f);
    }

    /// <summary>Kabelanschluss an der Rückseite: Blechdose, Porzellanring und Kupferbolzen.</summary>
    private static void CableEntry(List<ModelBox> l, float back)
    {
        l.Add(new(6, 3, back - 0.5f, 10, 7, back, ClTile(ClDark)));
        l.Add(new(6.9f, 3.9f, back - 0.9f, 9.1f, 6.1f, back - 0.5f, StEnamel));
        l.Add(new(7.5f, 4.5f, back - 1.1f, 8.5f, 5.5f, back - 0.9f, BlockRegistry.TileWaterPipe));
    }

    /// <summary>Lämpchen einer Zelle: so viele leuchten, wie die Stufe ihres Füllstands (<see cref="Cells.LevelOf"/>), voll alle rot.</summary>
    private static int CellLamp(int level, int lamp, bool on) => ClTile(!on || lamp >= level ? ClLampOff : level == 3 ? ClLampFull : ClLampOn);

    /// <summary>Die Zellen im Laufwerk, je Schacht eine: unten links beginnt es, die linke Spalte zuerst.</summary>
    private static void DriveContents(List<ModelBox> list, ushort block, IReadOnlyList<ItemStack> items)
    {
        var l = new List<ModelBox>();
        bool on = Modern.IsOn(block);
        for (int i = 0; i < System.Math.Min(items.Count, Cells.DriveSlots); i++)
        {
            if (items[i].Id != ItemIds.StorageCell || items[i].IsEmpty) continue;
            // Feld 1 ist oben links wie im Fenster, darunter geht es weiter
            float x = BayX[i / 4], y = BayY + (3 - i % 4) * BayStep;
            l.Add(new(x + 0.25f, y + 0.05f, 9.3f, x + BayW - 0.25f, y + 1.95f, 14.2f, ClTile(ClCell)));
            l.Add(new(x + 0.05f, y + 0.02f, 14.2f, x + BayW - 0.05f, y + 2, 14.7f, ClTile(ClCell)));
            l.Add(new(x + 1.5f, y + 0.95f, 14.7f, x + 3.5f, y + 1.65f, 14.82f, ClTile(ClLabel)));
            // Griff rechts
            l.Add(new(x + 3.8f, y + 0.4f, 14.7f, x + 4.1f, y + 1.6f, 15.2f, StNickel));
            l.Add(new(x + 4.6f, y + 0.4f, 14.7f, x + 4.9f, y + 1.6f, 15.2f, StNickel));
            l.Add(new(x + 3.8f, y + 0.7f, 15.2f, x + 4.9f, y + 1.3f, 15.5f, StNickel));
            int level = Cells.LevelOf(items[i]);
            for (int lamp = 0; lamp < 3; lamp++)
                l.Add(new(x + 0.4f + lamp * 0.95f, y + 0.25f, 14.7f, x + 1.05f + lamp * 0.95f, y + 0.75f, 14.95f, CellLamp(level, lamp, on)));
        }
        list.AddRange(StoveTurn(Facings.Of(block), l));
    }

    // ---------------- Fertiger ----------------

    /// <summary>Oberkante der Werkplatte und Abstand der Felder ihres Rasters (Blockpixel, Mitte 8 | 8).</summary>
    public const float CrafterPlate = 7.5f, CrafterCell = 3.33f;

    /// <summary>So weit fährt das Portal in der Ruhe nach hinten.</summary>
    public const float CrafterRestZ = -4.4f;

    /// <summary>
    /// Fertiger: Unterschrank aus Blech mit Bedienfeld und einem Fenster auf das Getriebe, darauf der Tisch mit der Werkplatte (Raster 3 × 3)
    /// und an beiden Seiten die Schienen mit Zahnstange, auf denen das Portal fährt (<see cref="CrafterParts"/>).
    /// </summary>
    private static void CrafterBody(List<ModelBox> l, bool on)
    {
        int shell = ClTile(ClShell), dark = ClTile(ClDark), rack = ClTile(ClRack);
        l.Add(new(1, 0, 1.6f, 15, 0.9f, 14, Electrics.TileRubber));
        l.Add(new(0.8f, 0.9f, 1.4f, 15.2f, 6.2f, 14.2f, shell));
        l.Add(new(0.2f, 6.2f, 0.8f, 15.8f, 7.1f, 15.2f, dark));
        l.Add(new(3, 7.1f, 3, 13, CrafterPlate, 13, rack, TopTile: ClTile(ClGrid)));
        l.Add(new(3, 7.1f, 13.2f, 13, 7.35f, 14.8f, ClTile(ClHazard))); // Kante vorn: nicht hineingreifen
        // Schienen mit Zahnstange und Endböcken
        foreach (float x in (float[])[0.6f, 13.8f])
        {
            l.Add(new(x, 7.1f, 1.4f, x + 1.6f, 7.8f, 14.6f, dark));
            l.Add(new(x + 0.4f, 7.8f, 1.6f, x + 1.2f, 8.1f, 14.4f, rack));
            foreach (float z in (float[])[1, 14.2f]) l.Add(new(x, 7.1f, z, x + 1.6f, 8.5f, z + 0.8f, StNickel));
        }
        // Bedienfeld links: Anzeige, zwei Knöpfe, Meldeglas
        l.Add(new(1.6f, 1.6f, 14.2f, 8.2f, 5.6f, 14.5f, dark));
        l.Add(new(2, 3, 14.5f, 6, 5.2f, 14.65f, ClTile(on ? ClScreenOn : ClScreenOff)));
        l.Add(new(2.2f, 2, 14.5f, 3.2f, 2.6f, 14.9f, ClTile(ClHead)));
        l.Add(new(3.8f, 2, 14.5f, 4.8f, 2.6f, 14.9f, StNickel));
        l.Add(new(6.6f, 4.1f, 14.5f, 7.7f, 5.1f, 14.85f, ClTile(on ? ClLampOn : ClLampOff)));
        // Fenster rechts: Zahnrad und Ritzel vor dunklem Grund
        l.Add(new(9, 1.4f, 14.2f, 14.6f, 5.8f, 14.35f, StNickel));
        l.Add(new(9.4f, 1.8f, 14.35f, 14.2f, 5.4f, 14.45f, dark));
        Gear(l, 11.1f, 3.4f, 1.45f, 14.45f);
        Gear(l, 13.15f, 4.3f, 0.75f, 14.45f);
        // Seiten: Lüftung und Schrauben
        foreach (bool right in (bool[])[false, true])
        {
            l.Add(new(right ? 15.2f : 0.5f, 2, 4, right ? 15.5f : 0.8f, 5, 11.6f, ClTile(ClVent)));
            foreach (float z in (float[])[2.2f, 12.8f])
                l.Add(new(right ? 15.2f : 0.55f, 3.2f, z, right ? 15.45f : 0.8f, 3.9f, z + 0.7f, StNickel));
        }
        l.Add(new(6.4f, 2, 0.9f, 9.6f, 5.2f, 1.4f, dark));
        l.Add(new(7.2f, 2.8f, 0.4f, 8.8f, 4.4f, 0.9f, StEnamel));
    }

    /// <summary>Kleines Zahnrad vor der Front: Scheibe mit acht Zähnen und Nabe.</summary>
    private static void Gear(List<ModelBox> l, float x, float y, float r, float z)
    {
        float t = r * 0.2f;
        // Die Flächen sind um je 0,1 Pixel gestuft, damit nichts flimmert; die Rückseiten stecken im Schrank
        for (int k = 0; k < 4; k++)
            l.Add(new(x - r, y - t, z - 0.55f - k * 0.1f, x + r, y + t, z + 0.63f - k * 0.1f, StBrass, RotZ: k * 45, Ox: x, Oy: y));
        l.Add(new(x - r * 0.68f, y - r * 0.68f, z - 0.95f, x + r * 0.68f, y + r * 0.68f, z + 0.73f, StBrass));
        l.Add(new(x - r * 0.28f, y - r * 0.28f, z - 1.05f, x + r * 0.28f, y + r * 0.28f, z + 0.85f, StIron));
    }

    /// <summary>
    /// Die drei Teile des Portals über der Mitte der Werkplatte (Blockpixel, Front nach +Z): Portal (fährt vor und zurück), Schlitten (dazu
    /// links und rechts) und Werkzeug (dazu auf und ab, <see cref="CrafterDip"/>).
    /// </summary>
    private static (List<ModelBox> Gantry, List<ModelBox> Carriage, List<ModelBox> Head) CrafterRig()
    {
        int shell = ClTile(ClShell), dark = ClTile(ClDark), rack = ClTile(ClRack);
        var gantry = new List<ModelBox>();
        foreach (float x in (float[])[0.7f, 13.9f])
        {
            gantry.Add(new(x, 8.15f, 6.6f, x + 1.4f, 9.1f, 9.4f, dark));    // Wagen auf der Schiene
            gantry.Add(new(x + 0.1f, 9.1f, 7.1f, x + 1.3f, 13.4f, 8.9f, shell));
            gantry.Add(new(x + 0.35f, 9.6f, 8.9f, x + 1.05f, 10.3f, 9.15f, StNickel));
        }
        gantry.Add(new(0.6f, 13.4f, 6.8f, 15.4f, 14.9f, 8.6f, shell));      // Träger
        gantry.Add(new(1.6f, 13.75f, 8.6f, 14.4f, 14.55f, 8.9f, rack));
        gantry.Add(new(0.6f, 14.9f, 7.1f, 15.4f, 15.3f, 8.3f, ClTile(ClHazard)));

        List<ModelBox> carriage =
        [
            new(6.3f, 13, 8.95f, 9.7f, 15.2f, 10.2f, ClTile(ClHead)),       // Schlitten vor der Zahnstange
            new(6.8f, 15.2f, 7.4f, 9.2f, 15.7f, 10, dark),
            new(6.7f, 13.5f, 10.2f, 7.4f, 14.2f, 10.4f, StNickel),
            new(8.6f, 13.5f, 10.2f, 9.3f, 14.2f, 10.4f, StNickel),
            new(7.2f, 12.2f, 9.1f, 8.8f, 13, 10.1f, dark),
        ];
        // Das Werkzeug hängt vor dem Schlitten; seine Achse liegt über der Mitte, wenn das Portal in der Mitte steht
        List<ModelBox> head =
        [
            new(7.35f, 11.4f, 7.35f, 8.65f, 13.3f, 8.65f, StNickel),
            new(7.3f, 12.3f, 8.65f, 8.7f, 12.9f, 9.1f, dark),
            new(6.7f, 10.7f, 6.9f, 9.3f, 11.4f, 9.1f, ClTile(ClHead)),
            new(6.7f, 9.8f, 7.6f, 7.2f, 10.7f, 8.4f, StNickel),             // zwei Greiffinger
            new(8.8f, 9.8f, 7.6f, 9.3f, 10.7f, 8.4f, StNickel),
            new(7.75f, 10, 7.75f, 8.25f, 10.7f, 8.25f, StBrass),
        ];
        return (gantry, carriage, head);
    }

    /// <summary>So tief senkt sich das Werkzeug auf die Werkplatte (Blockpixel).</summary>
    public const float CrafterDip = 1.7f;

    /// <summary>Das Portal des Fertigers in dieser Richtung, jedes Teil um die Blockmitte und mit vollem Licht (das Spiel setzt es je Stück).</summary>
    public static (MeshData Gantry, MeshData Carriage, MeshData Head) CrafterParts(int facing)
    {
        var (gantry, carriage, head) = CrafterRig();
        MeshData Build(List<ModelBox> boxes)
        {
            var m = new MeshData();
            Emit(m, Separate(StoveTurn(facing, boxes)), -0.5f, -0.5f, -0.5f, 1, 0);
            return m;
        }
        return (Build(gantry), Build(carriage), Build(head));
    }

    // ---------------- Gegenstände ----------------

    /// <summary>Speicherzelle: Kassette mit Griff, Schild und drei Lämpchen, hinten die Goldkontakte.</summary>
    private static void CellItem(List<ModelBox> l)
    {
        int body = ClTile(ClCell), dark = ClTile(ClDark);
        l.Add(new(2.4f, 5, 2.6f, 13.6f, 10.6f, 12.4f, body));
        l.Add(new(2, 4.7f, 12.4f, 14, 10.9f, 13.6f, dark));                 // Frontblende
        l.Add(new(3.4f, 10.6f, 3.6f, 12.6f, 10.9f, 11.4f, dark));
        l.Add(new(4.4f, 10.9f, 7.6f, 11.6f, 11.1f, 10.4f, ClTile(ClLabel)));
        foreach (float x in (float[])[4, 11.2f]) l.Add(new(x, 10.9f, 4.4f, x + 0.8f, 11.1f, 5.2f, StNickel));
        l.Add(new(4, 5.8f, 1.8f, 12, 9.4f, 2.6f, ClTile(ClContacts)));
        foreach (float x in (float[])[2, 13.6f]) l.Add(new(x, 7.2f, 3.4f, x + 0.4f, 8.2f, 12.4f, StNickel)); // Führungsschienen
        // Griff und Lämpchen
        l.Add(new(8.4f, 7.4f, 13.6f, 9.1f, 9, 14.8f, StNickel));
        l.Add(new(12.4f, 7.4f, 13.6f, 13.1f, 9, 14.8f, StNickel));
        l.Add(new(8.4f, 7.7f, 14.8f, 13.1f, 8.7f, 15.4f, StNickel));
        for (int lamp = 0; lamp < 3; lamp++)
            l.Add(new(2.9f + lamp * 1.7f, 7.6f, 13.6f, 4 + lamp * 1.7f, 8.7f, 13.9f, ClTile(lamp == 0 ? ClLampOn : ClLampOff)));
        l.Add(new(2.9f, 5.5f, 13.6f, 7.5f, 6.8f, 13.75f, ClTile(ClLabel)));
    }

    /// <summary>
    /// Handterminal: Gerät mit Griffschalen aus gelbem Gummi, oben die Anzeige, darunter das Tastenfeld, obenauf die kurze Funkspule. Es
    /// steht aufrecht mit der Anzeige nach vorn.
    /// </summary>
    private static void HandTerminalItem(List<ModelBox> l)
    {
        int dark = ClTile(ClDark), grip = ClTile(ClGrip);
        l.Add(new(4, 1.4f, 6.8f, 12, 13, 9.2f, dark));
        foreach (float x in (float[])[3.3f, 11.3f])                          // Griffschalen an den Seiten
        {
            l.Add(new(x, 0.9f, 6.4f, x + 1.4f, 5.6f, 9.6f, grip));
            l.Add(new(x, 11, 6.4f, x + 1.4f, 13.4f, 9.6f, grip));
        }
        l.Add(new(4.7f, 0.9f, 6.6f, 11.3f, 1.8f, 9.4f, grip));
        l.Add(new(4.8f, 6.8f, 9.2f, 11.2f, 12.4f, 9.6f, ClTile(ClShell)));   // Rahmen der Anzeige
        l.Add(new(5.3f, 7.3f, 9.6f, 10.7f, 11.9f, 9.75f, ClTile(ClScreenOn)));
        l.Add(new(5, 2.4f, 9.2f, 11, 6.2f, 9.7f, ClTile(ClKeys)));
        l.Add(new(6.4f, 0.4f, 7.4f, 9.6f, 0.9f, 8.6f, ClTile(ClContacts)));  // Ladekontakte unten
        // Funkspule auf ihrem Sockel und Meldeglas
        l.Add(new(9, 13, 7.2f, 11.2f, 13.6f, 8.8f, StNickel));
        l.Add(new(9.5f, 13.6f, 7.5f, 10.7f, 15.2f, 8.5f, Electrics.TileCoil));
        l.Add(new(9.3f, 15.2f, 7.3f, 10.9f, 15.7f, 8.7f, grip));
        l.Add(new(5.2f, 13, 7.6f, 6.4f, 13.5f, 8.6f, ClTile(ClLampOn)));
        l.Add(new(6, 4, 6.4f, 10, 11, 6.8f, ClTile(ClShell)));               // Akkufach hinten
    }
}
