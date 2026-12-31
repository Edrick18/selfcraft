using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using House = Selfcraft.Core.Content.HousePack;

namespace Selfcraft.Core.Meshing;

/// <summary>Elektrische Lampen des Pakets House: Leuchtröhre, Strahler, Bogenlampe, Tischlampe, Wegleuchte, Laternenmast, Lichterkette, Wandleuchte.</summary>
public static partial class Models
{
    private static List<ModelBox> HouseLampShape(HouseSpot s)
    {
        bool on = s.Phase == HouseIds.On;
        return s.Kind.Part switch
        {
            HousePart.Tube => TubeShape(s.Mount == Mount.Ceiling, on),
            HousePart.Spot => SpotShape(s.Style, s.Mount, on),
            HousePart.ArcLamp => ArcLampShape(s.Half, on),
            HousePart.TableLamp => TableLampShape(s.Style, on),
            HousePart.PathLight => PathLightShape(on),
            HousePart.LampPost => s.Style == 0 ? LampPostShape(s.Half, on) : StreetLightShape(s.Half, on),
            HousePart.Fairy => FairyShape(s.Style, s.Mount == Mount.Ceiling, on),
            _ => WallLightShape(s.Style, on),
        };
    }

    private static int Opal(bool on) => on ? Electrics.TileGlassOn : Hs(House.TileTubeOff);

    /// <summary>Leuchtröhre: Blechrinne mit schrägen Reflektoren, zwei Fassungen, dazwischen die Röhre. Reihen gehen ohne Lücke weiter.</summary>
    private static List<ModelBox> TubeShape(bool ceiling, bool on)
    {
        int white = Hs(House.TileLacquer), cap = Hs(House.TilePlastic), glow = Hs(on ? House.TileTubeOn : House.TileTubeOff);
        // gebaut an der Decke, längs X
        var l = new List<ModelBox>
        {
            new(0, 14.6f, 6.6f, 16, 16, 9.4f, white),
            new(0, 13.9f, 5.05f, 16, 14.25f, 7.05f, white, RotX: -32, Oy: 14.6f, Oz: 6.8f),
            new(0, 13.9f, 8.95f, 16, 14.25f, 10.95f, white, RotX: 32, Oy: 14.6f, Oz: 9.2f),
        };
        foreach (float x in (float[])[0.2f, 15])
        {
            l.Add(new(x, 12.1f, 7.3f, x + 0.8f, 14.7f, 8.7f, cap));
            float cap0 = x < 8 ? x + 0.8f : x - 0.5f;
            l.Add(new(cap0, 12.35f, 7.45f, cap0 + 0.5f, 13.45f, 8.55f, StNickel));
        }
        SteamRound(l, 0, 1.4f, 14.6f, 12.9f, 8, 0.55f, glow);
        l.Add(new(13.2f, 14, 7.6f, 14, 14.7f, 8.4f, Hs(House.TilePorcelain))); // Starter
        return ceiling ? l : Tipped(l, -90, 0, 0, 0, 16, 8, 0, -4, -8); // an der Wand: um die Längsachse gekippt
    }

    /// <summary>Strahler: runder Kopf mit Kühlrippen in einem Bügel; er hängt an der Decke, sitzt an der Wand oder steht am Boden und leuchtet nach vorn.</summary>
    private static List<ModelBox> SpotShape(int style, Mount mount, bool on)
    {
        int shell = Hs(style == 0 ? House.TilePlastic : House.TileLacquer), steel = Hs(House.TileSteel), glow = Hs(on ? House.TileTubeOn : House.TileBulbOff);
        // Kopf längs Z um den Ursprung, leuchtet nach +Z
        var head = new List<ModelBox>();
        SteamRound(head, 2, -2.6f, 2.2f, 0, 0, 2.5f, shell);
        SteamRound(head, 2, -3.4f, -2.5f, 0, 0, 1.6f, steel);
        for (int k = 0; k < 8; k++) head.Add(new(-0.16f, 1.4f, -3.3f, 0.16f, 2.5f, -2.5f, shell, RotZ: k * 45 + 22.5f)); // Rippen
        ElRing(head, 2.9f, 0.6f, 1.6f, 3.4f, shell);
        Round(head, true, 0, 0, 2.35f, 2.2f, 2.45f, glow);
        Round(head, true, 0, 0, 0.8f, 2.45f, 2.7f, on ? glow : steel);
        // Bügel
        foreach (float x in (float[])[-3.15f, 2.75f])
        {
            head.Add(new(x, -0.7f, -0.7f, x + 0.4f, 0.7f, 0.7f, steel));
        }
        List<ModelBox> l;
        void Yoke(float y0, float y1) // Arme von der Achse zum Sockel
        {
            foreach (float x in (float[])[4.45f, 11.15f]) l.Add(new(x, y0, 7.55f, x + 0.4f, y1, 8.45f, steel));
        }
        switch (mount)
        {
            case Mount.Ceiling:
                l = Tipped(head, 38, 0, 0, 0, 0, 0, 8, 10.2f, 8);
                Yoke(9.8f, 13.9f);
                l.Add(new(4.45f, 13.5f, 7.55f, 11.55f, 13.9f, 8.45f, steel));
                Round(l, 8, 8, 0.7f, 13.9f, 14.9f, steel);
                Octo(l, 8, 8, 2.4f, 14.9f, 16, shell);
                break;
            case Mount.Wall:
                l = Tipped(head, 28, 0, 0, 0, 0, 0, 8, 8.4f, 6.8f);
                foreach (float x in (float[])[4.45f, 11.15f]) l.Add(new(x, 7.95f, 1.5f, x + 0.4f, 8.85f, 7.2f, steel));
                l.Add(new(4.45f, 7.95f, 1.5f, 11.55f, 8.85f, 1.9f, steel));
                l.Add(new(5.4f, 5.9f, 0, 10.6f, 10.9f, 1, shell));
                l.Add(new(6.6f, 7.2f, 1, 9.4f, 9.6f, 1.5f, steel));
                break;
            default:
                l = Tipped(head, -34, 0, 0, 0, 0, 0, 8, 6, 7.4f);
                foreach (float x in (float[])[4.45f, 11.15f]) l.Add(new(x, 1.2f, 6.95f, x + 0.4f, 6.4f, 7.85f, steel));
                l.Add(new(4.45f, 1.2f, 6.95f, 11.55f, 1.6f, 7.85f, steel));
                Octo(l, 8, 7.4f, 3, 0, 1.2f, shell);
                break;
        }
        return l;
    }

    /// <summary>Bogenlampe, zwei Blöcke hoch: schwere Steinplatte, Stahlrohr, das oben in weitem Bogen nach vorn läuft, daran eine Halbkugel.</summary>
    private static List<ModelBox> ArcLampShape(int half, bool on)
    {
        int chrome = Hs(House.TileChrome), marble = Hs(House.TileMarble), brass = BlockRegistry.TileSteamBrass;
        var l = new List<ModelBox>();
        if (half == 0)
        {
            Octo(l, 8, 3.6f, 3.3f, 0, 1.4f, marble);
            Octo(l, 8, 3.6f, 1.1f, 1.3f, 2.3f, chrome);
            Round(l, 8, 3.6f, 0.5f, 2.2f, 16, chrome);
            l.Add(new(7.3f, 9, 3.2f, 8.7f, 9.7f, 4.6f, Hs(House.TilePlastic))); // Fußschalter am Rohr
            return l;
        }
        Round(l, 8, 3.6f, 0.5f, 0, 9.2f, chrome);
        // Bogen aus vier geraden Stücken
        float y = 9, z = 3.6f;
        foreach (var (turn, length) in ((float, float)[])[(-64, 2.6f), (-38, 2.9f), (-10, 3.1f), (18, 2.4f)])
        {
            l.Add(new(7.54f, y - 0.46f, z - 0.2f, 8.46f, y + 0.46f, z + length, chrome, RotX: turn, Ox: 8, Oy: y, Oz: z));
            float r = turn * MathF.PI / 180;
            y -= MathF.Sin(r) * length; z += MathF.Cos(r) * length;
        }
        y -= 0.2f;
        Round(l, 8, z, 0.7f, y - 0.9f, y + 0.4f, brass);
        // Halbkugel aus drei Ringen, innen die Birne
        Octo(l, 8, z, 1.7f, y - 1.7f, y - 0.8f, chrome);
        Octo(l, 8, z, 2.9f, y - 2.7f, y - 1.6f, chrome);
        Hoop8(l, 8, z, 3.7f, 1, y - 4.4f, y - 2.6f, chrome);
        Plate(l, 8, z, 3.3f, y - 2.9f, y - 2.7f, Hs(on ? House.TileBulbOn : House.TilePorcelain));
        Round(l, 8, z, 1.35f, y - 4.7f, y - 2.8f, on ? Electrics.TileGlassOn : Electrics.TileGlassOff);
        return l;
    }

    /// <summary>Tischlampe: bauchiger Keramikfuß, Messinghals, kegeliger Stoffschirm in Falten; ringsum gleich.</summary>
    private static List<ModelBox> TableLampShape(int style, bool on)
    {
        int shade = Hs((on ? House.TileShadeOn : House.TileShade) + style), brass = BlockRegistry.TileSteamBrass, foot = Hs(House.TilePorcelain);
        var l = new List<ModelBox>();
        Octo(l, 8, 8, 2.5f, 0, 0.8f, brass);
        Octo(l, 8, 8, 1.5f, 0.7f, 1.6f, foot);
        Octo(l, 8, 8, 2.3f, 1.5f, 2.6f, foot);
        Octo(l, 8, 8, 2.8f, 2.5f, 4.4f, foot);
        Octo(l, 8, 8, 2.2f, 4.3f, 5.4f, foot);
        Octo(l, 8, 8, 1.2f, 5.3f, 6.2f, foot);
        Round(l, 8, 8, 0.45f, 6.1f, 8.4f, brass);
        Round(l, 8, 8, 1.1f, 8.2f, 11, on ? Electrics.TileGlassOn : Electrics.TileGlassOff);
        // Schirm: vier Stufen, oben und unten eine Borte
        for (int i = 0; i < 4; i++)
        {
            float r = 4.9f - i * 0.55f, y = 7.2f + i * 1.65f;
            Hoop8(l, 8, 8, r, 0.85f, y, y + (i < 3 ? 1.85f : 1.65f), shade); // breiter als die Stufe, sonst sieht man hindurch
        }
        Hoop8(l, 8, 8, 5.05f, 0.5f, 6.9f, 7.4f, brass);
        Hoop8(l, 8, 8, 3.4f, 0.5f, 13.7f, 14.1f, brass);
        foreach (int turn in (int[])[0, 90]) l.Add(new(5, 13.2f, 7.85f, 11, 13.45f, 8.15f, brass, RotY: turn, Ox: 8, Oz: 8)); // Kreuz, das den Schirm hält
        Round(l, 8, 8, 0.3f, 10.9f, 14.2f, brass);
        Round(l, 8, 8, 0.55f, 14.1f, 14.9f, brass);
        l.Add(new(9.7f, 5.6f, 7.9f, 9.85f, 8.4f, 8.1f, brass)); // Zugkette
        return l;
    }

    /// <summary>Wegleuchte: niedriger Poller aus Edelstahl, oben ein Lichtring unter einem flachen Hut.</summary>
    private static List<ModelBox> PathLightShape(bool on)
    {
        int steel = Hs(House.TileSteel), dark = Hs(House.TilePlastic);
        var l = new List<ModelBox>();
        Octo(l, 8, 8, 2.7f, 0, 0.8f, dark);
        Octo(l, 8, 8, 1.7f, 0.7f, 8.4f, steel);
        Octo(l, 8, 8, 2, 8.3f, 9.1f, dark);
        Octo(l, 8, 8, 1.35f, 9, 11.6f, Opal(on));
        for (int k = 0; k < 4; k++) l.Add(Moved(new ModelBox(-0.2f, 9, 1.35f, 0.2f, 11.6f, 1.75f, dark, RotY: 45 + k * 90), 8, 0, 8));
        foreach (float y in (float[])[9.7f, 10.6f]) Hoop8(l, 8, 8, 1.95f, 0.45f, y, y + 0.22f, dark); // Lamellen, damit es nicht blendet
        Octo(l, 8, 8, 2.6f, 11.5f, 12.3f, dark);
        Octo(l, 8, 8, 1.7f, 12.2f, 13, dark);
        return l;
    }

    /// <summary>Laternenmast aus Gusseisen, drei Blöcke hoch: kannelierter Fuß, Rohr mit Ringen, oben eine sechseckig wirkende Laterne mit Dach und Spitze.</summary>
    private static List<ModelBox> LampPostShape(int half, bool on)
    {
        int cast = BlockRegistry.TileAnvilSide, brass = BlockRegistry.TileSteamBrass;
        var l = new List<ModelBox>();
        switch (half)
        {
            case 0:
                Octo(l, 8, 8, 4, 0, 1.2f, cast);
                Octo(l, 8, 8, 3.2f, 1.1f, 2.2f, cast);
                Octo(l, 8, 8, 2.4f, 2.1f, 8.2f, cast);
                for (int k = 0; k < 8; k++) l.Add(Moved(new(-0.35f, 2.6f, 2.2f, 0.35f, 7.8f, 2.7f, cast, RotY: k * 45), 8, 0, 8)); // Kanneluren
                Octo(l, 8, 8, 2.9f, 8.1f, 9, cast);
                Octo(l, 8, 8, 2, 8.9f, 10, cast);
                Octo(l, 8, 8, 1.3f, 9.9f, 16, cast);
                l.Add(new(7.2f, 4, 10.3f, 8.8f, 6.6f, 10.9f, cast)); // Klappe
                l.Add(new(7.75f, 5, 10.9f, 8.25f, 5.5f, 11, brass));
                return l;
            case 1:
                Octo(l, 8, 8, 1.3f, 0, 16, cast);
                Octo(l, 8, 8, 1.8f, 4.4f, 5.2f, cast);
                Octo(l, 8, 8, 1.8f, 11.6f, 12.4f, cast);
                l.Add(new(3.4f, 13.4f, 7.5f, 12.6f, 14.2f, 8.5f, cast)); // Querstange für die Leiter
                foreach (float x in (float[])[3.4f, 12.6f]) l.Add(new(x - 0.7f, 13.1f, 7.3f, x + 0.7f, 14.5f, 8.7f, cast));
                return l;
            default:
                Octo(l, 8, 8, 1.3f, 0, 2.4f, cast);
                Octo(l, 8, 8, 2.1f, 2.2f, 3, cast);
                Octo(l, 8, 8, 2.9f, 2.9f, 3.7f, cast);
                Octo(l, 8, 8, 2.3f, 3.7f, 5.8f, Opal(on));
                Octo(l, 8, 8, 2.8f, 5.7f, 9.6f, Opal(on));
                for (int k = 0; k < 8; k++) l.Add(Moved(new(-0.2f, 3.6f, 2.75f, 0.2f, 9.8f, 3.15f, cast, RotY: 22.5f + k * 45), 8, 0, 8)); // Streben
                Hoop8(l, 8, 8, 3.2f, 0.45f, 6.5f, 6.9f, cast);
                Octo(l, 8, 8, 4, 9.6f, 10.4f, cast);
                Octo(l, 8, 8, 3.1f, 10.3f, 11.3f, cast);
                Octo(l, 8, 8, 2, 11.2f, 12.3f, cast);
                Octo(l, 8, 8, 0.9f, 12.2f, 13.2f, cast);
                Round(l, 8, 8, 0.75f, 13.1f, 14.3f, brass);
                Round(l, 8, 8, 0.3f, 14.2f, 15.6f, brass);
                return l;
        }
    }

    /// <summary>Straßenleuchte der Moderne: konischer Stahlmast, oben ein Ausleger nach vorn mit flachem Leuchtkopf.</summary>
    private static List<ModelBox> StreetLightShape(int half, bool on)
    {
        int steel = Hs(House.TileSteel), dark = Hs(House.TilePlastic);
        var l = new List<ModelBox>();
        switch (half)
        {
            case 0:
                l.Add(new(4.6f, 0, 4.6f, 11.4f, 0.7f, 11.4f, steel));
                foreach (float x in (float[])[5, 10.2f])
                foreach (float z in (float[])[5, 10.2f]) l.Add(new(x, 0.7f, z, x + 0.8f, 1.3f, z + 0.8f, dark)); // Schrauben
                Octo(l, 8, 8, 1.9f, 0.6f, 16, steel);
                l.Add(new(7.1f, 5.4f, 9.8f, 8.9f, 9.4f, 10.05f, dark)); // Klappe
                return l;
            case 1:
                Octo(l, 8, 8, 1.55f, 0.35f, 16, steel);
                Octo(l, 8, 8, 1.9f, 0, 0.7f, dark);
                return l;
            default:
                Octo(l, 8, 8, 1.2f, 0.35f, 10.4f, steel);
                Octo(l, 8, 8, 1.55f, 0, 0.7f, dark);
                l.Add(new(7.2f, 9.2f, 7.6f, 8.8f, 10.6f, 13.6f, steel, RotX: -9, Oy: 10, Oz: 8));
                l.Add(new(5.6f, 10.6f, 9.4f, 10.4f, 11.8f, 18.8f, dark));
                l.Add(new(6.1f, 11.8f, 10, 9.9f, 12.4f, 17.6f, steel));
                for (int i = 0; i < 5; i++) l.Add(new(6.3f, 12.4f, 10.6f + i * 1.4f, 9.7f, 12.8f, 10.9f + i * 1.4f, steel)); // Kühlrippen
                l.Add(new(6.1f, 10.3f, 11.6f, 9.9f, 10.6f, 18.3f, Hs(on ? House.TileTubeOn : House.TileBulbOff)));
                return l;
        }
    }

    /// <summary>Lichterkette: ein durchhängendes Kabel mit acht kleinen Birnen; jeder Block endet auf derselben Höhe, eine Reihe hängt also in gleichmäßigen Bögen.</summary>
    private static List<ModelBox> FairyShape(int style, bool ceiling, bool on)
    {
        int wire = Hs(House.TilePlastic);
        float z = ceiling ? 8 : 0.9f, high = ceiling ? 15.2f : 13.4f;
        const float sag = 4.2f;
        float Y(float x) => high - sag * (1 - (x - 8) * (x - 8) / 64);
        var l = new List<ModelBox>();
        for (int i = 0; i < 8; i++)
        {
            float x0 = i * 2, x1 = x0 + 2, y0 = Y(x0), y1 = Y(x1), dx = x1 - x0, dy = y1 - y0, length = MathF.Sqrt(dx * dx + dy * dy), turn = MathF.Atan2(dy, dx) * 180 / MathF.PI;
            l.Add(new(x0 - 0.05f, y0 - 0.14f, z - 0.14f, x0 + length + 0.05f, y0 + 0.14f, z + 0.14f, wire, RotZ: turn, Ox: x0, Oy: y0, Oz: z));
            float x = x0 + 1, y = Y(x), out_ = i % 2 == 0 ? 0.25f : -0.25f;
            if (!ceiling) out_ = MathF.Abs(out_);
            int tile = on ? Hs(House.TileBulbOn + (style == 0 ? 0 : (i * 2 + 1) % 5)) : Hs(style == 0 ? House.TileBulbOff : House.TileBulbTinted + (i * 2 + 1) % 5);
            l.Add(new(x - 0.3f, y - 0.75f, z + out_ - 0.3f, x + 0.3f, y - 0.05f, z + out_ + 0.3f, wire));       // Fassung
            Round(l, x, z + out_, 0.62f, y - 1.9f, y - 0.75f, tile);
            l.Add(new(x - 0.3f, y - 2.3f, z + out_ - 0.3f, x + 0.3f, y - 1.9f, z + out_ + 0.3f, tile));
        }
        foreach (float x in (float[])[0, 15.4f]) // Haken an den Enden
        {
            if (ceiling) l.Add(new(x, high - 0.2f, z - 0.3f, x + 0.6f, 16, z + 0.3f, StNickel));
            else l.Add(new(x, high - 0.3f, 0, x + 0.6f, high + 0.3f, z + 0.3f, StNickel));
        }
        return l;
    }

    private static List<ModelBox> WallLightShape(int style, bool on)
    {
        var l = new List<ModelBox>();
        if (style == 0) // Messingarm mit Opalglas, Rosette an der Wand
        {
            int brass = BlockRegistry.TileSteamBrass;
            DiscZ(l, 8, 7, 2.6f, 0, 0.8f, brass);
            DiscZ(l, 8, 7, 1.5f, 0.7f, 1.5f, brass);
            l.Add(new(7.6f, 6.6f, 1.2f, 8.4f, 7.4f, 4.6f, brass));
            l.Add(new(7.6f, 6.6f, 3.9f, 8.4f, 9, 4.7f, brass));
            Octo(l, 8, 4.3f, 1.8f, 8.8f, 9.6f, brass);
            Octo(l, 8, 4.3f, 2.3f, 9.5f, 10.8f, Opal(on));
            Octo(l, 8, 4.3f, 2.9f, 10.7f, 13, Opal(on));
            Hoop8(l, 8, 4.3f, 3.1f, 0.5f, 12.9f, 13.4f, brass);
            Plate(l, 8, 4.3f, 2.6f, 13, 13.15f, Opal(on));
            return l;
        }
        // Fassadenleuchte: Edelstahlrohr, das nach oben und unten strahlt
        int steel = Hs(House.TileSteel), dark = Hs(House.TilePlastic), glow = Hs(on ? House.TileTubeOn : House.TileBulbOff);
        l.Add(new(6.4f, 6, 0, 9.6f, 10.4f, 0.8f, dark));
        l.Add(new(7.2f, 7.2f, 0.8f, 8.8f, 9.2f, 1.6f, dark));
        Octo(l, 8, 3.7f, 2.2f, 3, 13.4f, steel);
        Hoop8(l, 8, 3.7f, 2.4f, 0.4f, 13, 13.9f, dark);
        Hoop8(l, 8, 3.7f, 2.4f, 0.4f, 2.5f, 3.4f, dark);
        Plate(l, 8, 3.7f, 2, 13.4f, 13.6f, glow);
        Plate(l, 8, 3.7f, 2, 2.8f, 3, glow);
        Hoop8(l, 8, 3.7f, 2.3f, 0.3f, 7.8f, 8.6f, dark);
        return l;
    }
}
